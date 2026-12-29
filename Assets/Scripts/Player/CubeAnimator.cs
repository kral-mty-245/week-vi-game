using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Plays the Blender-made animations (Tools/blender/cube_anims.py → Resources/Anim/cube_anims.json) on the cube rig.
    /// Runs after CharacterAnimator and blends over it: a base loop picked from the character's state (idle, walk, jog,
    /// run, sprint, crouch, cover, sit, fall) plus one-shots (punches, throw, gestures, get-up, jump/land…).
    /// While aiming / gesturing procedurally only the legs follow the clip.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class CubeAnimator : MonoBehaviour
    {
#pragma warning disable 0649   // filled by JsonUtility
        [Serializable] class ClipData { public string name; public bool loop; public int frames; public float[] rot; public float[] hips; }
        [Serializable] class LibData { public int fps; public string[] bones; public ClipData[] clips; }
#pragma warning restore 0649

        static Dictionary<string, ClipData> lib;
        static int fps = 30;
        static string[] boneNames;
        static bool loadFailed;

        CharacterRig rig;
        Transform[] bones;
        Vector3 hipsRest;
        bool isNpc;

        ClipData baseClip, prevBase;
        float baseTime, prevTime, baseFade = 1f, baseRate = 1f;
        ClipData shot;
        float shotTime, shotRate = 1f;
        CharacterAnimator.Gesture lastGesture;
        bool wasGrounded = true;
        float airTime, idleTimer, nextIdleShot;

        /// <summary>4.10: an activity loop (phone, lean on a wall, bus-stop wait, fight stance...) that replaces the idle while standing.</summary>
        public string BaseOverride;
        public float BaseOverrideRate = 1f;
        Transform lookT; Vector3 lookP; float lookUntil, lookW;

        /// <summary>Turn the head (and a little of the chest) towards a moving target for a while.</summary>
        public void LookAt(Transform t, float secs) { lookT = t; lookUntil = Time.time + secs; }
        /// <summary>Turn the head towards a point for a while.</summary>
        public void LookAt(Vector3 p, float secs) { lookT = null; lookP = p; lookUntil = Time.time + secs; }
        public void StopLook() { lookUntil = 0f; }
        public bool Looking { get { return Time.time < lookUntil; } }

        static readonly string[] NpcIdles = { "look_around", "stretch", "check_watch", "phone_call", "shrug", "drink_coffee", "laugh" };
        static readonly string[] Punches = { "punch_jab", "punch_cross", "punch_hook", "uppercut" };

        public static CubeAnimator Attach(CharacterRig rig)
        {
            if (rig == null || !Load()) return null;
            CubeAnimator c = rig.GetComponent<CubeAnimator>();
            if (c == null) { c = rig.gameObject.AddComponent<CubeAnimator>(); c.Setup(rig); }
            return c;
        }

        static bool Load()
        {
            if (lib != null) return true;
            if (loadFailed) return false;
            TextAsset ta = Resources.Load<TextAsset>("Anim/cube_anims");
            if (ta == null) { loadFailed = true; Debug.LogWarning("[CubeAnim] cube_anims.json missing"); return false; }
            LibData d = JsonUtility.FromJson<LibData>(ta.text);
            if (d == null || d.clips == null) { loadFailed = true; return false; }
            lib = new Dictionary<string, ClipData>();
            for (int i = 0; i < d.clips.Length; i++) lib[d.clips[i].name] = d.clips[i];
            fps = Mathf.Max(1, d.fps);
            boneNames = d.bones;
            Debug.Log("[CubeAnim] " + lib.Count + " Blender clips loaded");
            return true;
        }

        public static bool Has(string clip) { return Load() && lib.ContainsKey(clip); }

        void Setup(CharacterRig r)
        {
            rig = r;
            bones = new Transform[boneNames.Length];
            for (int i = 0; i < boneNames.Length; i++)
            {
                switch (boneNames[i])
                {
                    case "hips": bones[i] = r.hips; break;
                    case "torso": bones[i] = r.torso; break;
                    case "head": bones[i] = r.head; break;
                    case "armL": bones[i] = r.armL; break;
                    case "elbowL": bones[i] = r.elbowL; break;
                    case "armR": bones[i] = r.armR; break;
                    case "elbowR": bones[i] = r.elbowR; break;
                    case "legL": bones[i] = r.legL; break;
                    case "kneeL": bones[i] = r.kneeL; break;
                    case "legR": bones[i] = r.legR; break;
                    case "kneeR": bones[i] = r.kneeR; break;
                }
            }
            hipsRest = r.hips != null ? r.hips.localPosition : new Vector3(0f, 0.98f, 0f);
            isNpc = GetComponentInParent<PlayerController>() == null;
            nextIdleShot = UnityEngine.Random.Range(5f, 14f);
        }

        /// <summary>Plays a one-shot clip over everything (punch, throw, get-up…).</summary>
        public void Play(string clip, float rate = 1f)
        {
            ClipData c;
            if (lib == null || !lib.TryGetValue(clip, out c)) return;
            shot = c; shotTime = 0f; shotRate = rate;
        }

        /// <summary>For tests: the clips that play now.</summary>
        public string Now { get { string b = "", o = ""; foreach (var e in lib) { if (e.Value == baseClip) b = e.Key; if (shot != null && e.Value == shot) o = e.Key; } return b + "/" + o; } }
        public void PlayPunch() { Play(Punches[UnityEngine.Random.Range(0, Punches.Length)], 1.15f); }
        public bool Busy { get { return shot != null; } }

        void SetBase(string clip, float rate)
        {
            ClipData c;
            if (!lib.TryGetValue(clip, out c)) return;
            baseRate = rate;
            if (c == baseClip) return;
            prevBase = baseClip; prevTime = baseTime;
            baseClip = c;
            // keep the stride phase when switching between gaits
            baseTime = prevBase != null && prevBase.loop && c.loop ? baseTime / Mathf.Max(1, prevBase.frames - 1) * (c.frames - 1) : 0f;
            baseFade = prevBase != null ? 0f : 1f;
        }

        /// <summary>How far the head is turned towards something right now (0-1).</summary>
        public float LookWeight { get { return lookW; } }
        public void Rest() { if (rig != null && rig.hips != null) hipsRest = rig.hips.localPosition; }

        void LateUpdate() { Step(); if (rig == null) return; SmallRides.Pose(rig); if (rig.human != null) rig.human.Pose(this); else if (rig.doll != null) rig.doll.Pose(); }

        void Step()
        {
            if (rig == null || rig.anim == null || !rig.anim.enabled) return;
            Ragdoll rd = rig.GetComponent<Ragdoll>();
            if (rd != null && rd.Active) return;
            CharacterAnimator a = rig.anim;
            if (a.Dead) return;
            float dt = Time.deltaTime;

            // ---- pick the base loop from the character's state
            float sp = a.Speed;
            bool ov = !string.IsNullOrEmpty(BaseOverride) && sp < 0.6f && a.Grounded && lib.ContainsKey(BaseOverride);
            if (ov) SetBase(BaseOverride, BaseOverrideRate);
            else if (a.Seated) SetBase("sit_idle", 1f);
            else if (!a.Grounded && airTime > 0.45f) SetBase("fall_loop", 1f);
            else if (a.Crouching) { if (sp > 0.3f) SetBase("crouch_walk", Mathf.Clamp(sp / 1.4f, 0.6f, 1.6f)); else SetBase("cover_idle", 1f); }
            else if (sp < 0.25f) SetBase("idle", 1f);
            else if (sp < 2.3f) SetBase("walk", Mathf.Clamp(sp / 1.5f, 0.6f, 1.5f));
            else if (sp < 4.3f) SetBase("jog", Mathf.Clamp(sp / 3.2f, 0.8f, 1.35f));
            else if (sp < 6.2f) SetBase("run", Mathf.Clamp(sp / 5.2f, 0.85f, 1.3f));
            else SetBase("sprint", Mathf.Clamp(sp / 7f, 0.9f, 1.35f));

            // ---- jump / land
            if (!a.Grounded) airTime += dt;
            else { if (airTime > 1.15f && lib.ContainsKey("land_hard")) Play("land_hard"); else if (airTime > 0.5f) Play("land"); airTime = 0f; }
            if (wasGrounded && !a.Grounded && !isNpc) Play("jump_start");
            wasGrounded = a.Grounded;

            // ---- procedural gestures become Blender clips
            CharacterAnimator.Gesture g = a.CurrentGesture;
            if (g != lastGesture && g != CharacterAnimator.Gesture.None)
            {
                string m = null;
                switch (g)
                {
                    case CharacterAnimator.Gesture.Wave: m = "wave"; break;
                    case CharacterAnimator.Gesture.Point: m = "point"; break;
                    case CharacterAnimator.Gesture.Drink: m = "drink_coffee"; break;
                    case CharacterAnimator.Gesture.Shrug: m = "shrug"; break;
                    case CharacterAnimator.Gesture.Shove: m = "push"; break;
                    case CharacterAnimator.Gesture.Panic: m = "hands_up"; break;
                    case CharacterAnimator.Gesture.Hurt: m = "hit_react"; break;
                    case CharacterAnimator.Gesture.RifleReload: m = "reload"; break;
                }
                if (m != null) Play(m);
            }
            lastGesture = g;

            // ---- idle variety for people standing around
            if (isNpc && sp < 0.2f && a.Grounded && !a.Aiming && shot == null && string.IsNullOrEmpty(BaseOverride) && !a.Seated)
            {
                idleTimer += dt;
                if (idleTimer > nextIdleShot) { idleTimer = 0f; nextIdleShot = UnityEngine.Random.Range(8f, 20f); if (GetComponentInParent<PlayerController>() == null) Play(NpcIdles[UnityEngine.Random.Range(0, NpcIdles.Length)]); }
            }
            else idleTimer = 0f;

            // ---- advance clocks
            baseTime += dt * fps * baseRate;
            if (prevBase != null) prevTime += dt * fps * baseRate;
            baseFade = Mathf.MoveTowards(baseFade, 1f, dt * 6f);
            if (baseFade >= 1f) prevBase = null;
            float shotW = 0f;
            if (shot != null)
            {
                shotTime += dt * fps * shotRate;
                float len = shot.frames - 1;
                if (shotTime >= len) shot = null;
                else shotW = Mathf.Clamp01(Mathf.Min(shotTime, len - shotTime) / 3f);   // 3-frame blend in and out
            }

            bool upperProcedural = a.Aiming || (a.Riding && shot == null) || a.Flipping || (a.CurrentGesture != CharacterAnimator.Gesture.None && shot == null) || a.Talking;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i];
                if (b == null) continue;
                bool legBone = i == 0 || i >= 7;
                Quaternion cur = b.localRotation;
                if (!upperProcedural || legBone)
                {
                    Quaternion q = Sample(baseClip, baseTime, i);
                    if (prevBase != null) q = Quaternion.Slerp(Sample(prevBase, prevTime, i), q, baseFade);
                    cur = q;
                }
                if (shot != null) cur = Quaternion.Slerp(cur, Sample(shot, shotTime, i), shotW);
                b.localRotation = cur;
            }
            if (rig.hips != null)
            {
                Vector3 off = SampleHips(baseClip, baseTime);
                if (prevBase != null) off = Vector3.Lerp(SampleHips(prevBase, prevTime), off, baseFade);
                if (shot != null) off = Vector3.Lerp(off, SampleHips(shot, shotTime), shotW);
                rig.hips.localPosition = hipsRest + off;
            }
            HeadLook(a, dt);
            GunArms(a, dt);
            if (a.Swimming) SwimPose(a);
        }


        // ------------------------------------------------------------------ 7.9: holding a gun with bent arms
        Transform gunOf; bool gunLong, handTurned; string gunId; Vector3 gunLeft; float gunW;
        void FindGun()
        {
            Transform h = rig.handR, w = null; if (h != null) for (int i = 0; i < h.childCount; i++) { Transform c = h.GetChild(i); if (c.gameObject.activeSelf && c.name.StartsWith("Weapon_")) w = c; }
            if (w == gunOf) return; gunOf = w; gunId = w != null ? w.name.Substring(7) : null; gunLong = FpView.LongGun(gunId, out gunLeft);
        }
        void GunArms(CharacterAnimator a, float dt)
        {
            if (rig.armR == null || rig.armL == null || rig.elbowR == null || rig.elbowL == null || rig.handR == null) return;
            bool aim = a.Aiming && a.AimDir.sqrMagnitude > 0.5f && shot == null; PlayerController p = GameManager.I != null ? GameManager.I.Player : null; bool mine = p != null && p.Avatar == rig;
            if (rig.doll != null || mine && (p.CurrentVehicle != null || p.FunSeat != null)) { if (aim) AimArms(a.AimDir.normalized); return; }
            FindGun(); bool carry = !aim && mine && gunLong && shot == null && !a.Swimming && !p.Scripted && !p.Flying && !p.IsSwimming && !p.IsSprinting;
            gunW = Mathf.MoveTowards(gunW, (aim || carry) && gunOf != null ? 1f : 0f, dt * 7f);
            if (gunOf == null) { if (handTurned) { rig.handR.localRotation = Quaternion.identity; handTurned = false; } if (aim) AimArms(a.AimDir.normalized); return; }
            if (gunW <= 0f || !aim && !carry) { if (handTurned) { rig.handR.localRotation = Quaternion.Slerp(rig.handR.localRotation, Quaternion.identity, 1f - Mathf.Exp(-12f * dt)); if (gunW <= 0f) { rig.handR.localRotation = Quaternion.identity; handTurned = false; } } return; }
            Transform b = rig.torso != null ? rig.torso : rig.transform; float k = rig.transform.lossyScale.y, w = gunW * gunW * (3f - 2f * gunW); Vector3 r0 = rig.transform.right, f0 = rig.transform.forward, dir, up, hand;
            if (aim)
            {
                dir = a.AimDir.normalized; up = Vector3.ProjectOnPlane(Vector3.up, dir); if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(f0, dir); up.Normalize(); Vector3 side = Vector3.Cross(up, dir);
                if (gunId == "minigun") hand = rig.armR.position + (dir * 0.30f - up * 0.42f - side * 0.02f) * k;                                       // from the hip
                else if (gunId == "rpg") hand = rig.armR.position + (dir * 0.26f + up * 0.10f - side * 0.10f) * k;                                       // the tube lies on the shoulder
                else if (gunLong) hand = rig.armR.position + (dir * 0.27f + up * 0.03f - side * 0.15f) * k;                                             // the stock against the shoulder
                else hand = (rig.armR.position + rig.armL.position) * 0.5f + (dir * 0.60f + up * 0.10f + side * 0.03f) * k;                              // both arms in front of the chest
            }
            else { dir = (f0 * 0.62f - r0 * 0.60f - Vector3.up * 0.42f).normalized; up = Vector3.ProjectOnPlane(Vector3.up, dir).normalized; hand = rig.armR.position + (f0 * 0.22f - Vector3.up * 0.40f - r0 * 0.09f) * k; }
            Reach(rig.armR, rig.elbowR, hand, (r0 * 0.55f - Vector3.up).normalized, k, w);
            Quaternion q = Quaternion.LookRotation(up, -dir); rig.handR.rotation = Quaternion.Slerp(rig.handR.rotation, q, handTurned ? 1f : w); handTurned = true;
            Vector3 left = gunLong ? gunOf.TransformPoint(gunLeft) - up * 0.05f * k : rig.handR.position - up * 0.045f * k - Vector3.Cross(up, dir) * 0.05f * k;
            Reach(rig.armL, rig.elbowL, left, (-r0 * 0.45f - Vector3.up).normalized, k, w);
        }
        /// <summary>Upper arm and forearm so that the wrist comes to this place; the elbow goes to the pole side.</summary>
        static void Reach(Transform shoulder, Transform elbow, Vector3 at, Vector3 pole, float k, float w)
        {
            float a = 0.38f * k, b = 0.39f * k; Vector3 d = at - shoulder.position; float l = Mathf.Clamp(d.magnitude, 0.12f * k, (a + b) * 0.995f); d = d.normalized;
            Vector3 n = Vector3.ProjectOnPlane(pole, d).normalized; float c = Mathf.Clamp((a * a + l * l - b * b) / (2f * a * l), -1f, 1f); Vector3 e = shoulder.position + d * (a * c) + n * (a * Mathf.Sqrt(1f - c * c)), t = shoulder.position + d * l;
            Vector3 u = (e - shoulder.position).normalized, v = (t - e).normalized; Quaternion q0 = Quaternion.LookRotation(Vector3.ProjectOnPlane(-n, u).normalized, -u), q1 = Quaternion.LookRotation(Vector3.ProjectOnPlane(-n, v).normalized, -v);
            shoulder.rotation = Quaternion.Slerp(shoulder.rotation, q0, w); elbow.rotation = Quaternion.Slerp(elbow.rotation, q1, w);
        }

        /// <summary>Both arms straight at the target, so the gun really points where the crosshair is (on foot, on a bike, out of a car).</summary>
        void AimArms(Vector3 dir)
        {
            if (rig.armR == null || rig.armL == null || rig.elbowR == null || rig.elbowL == null) return;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, dir);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(rig.transform.forward, dir);
            rig.armR.rotation = Quaternion.LookRotation(up.normalized, -dir);   // an arm's length runs along its -Y
            rig.elbowR.localRotation = Quaternion.identity;
            Vector3 grip = rig.elbowR.position + dir * 0.46f - up.normalized * 0.05f;
            Vector3 d = (grip - rig.armL.position).normalized;
            Vector3 u2 = Vector3.ProjectOnPlane(Vector3.up, d);
            if (u2.sqrMagnitude < 0.01f) return;
            rig.armL.rotation = Quaternion.LookRotation(u2.normalized, -d);
            rig.elbowL.localRotation = Quaternion.identity;
        }

        void HeadLook(CharacterAnimator a, float dt)
        {
            if (rig.head == null || rig.torso == null) return;
            bool on = Time.time < lookUntil && (lookT == null || lookT.gameObject.activeInHierarchy);
            Vector3 p = lookT != null ? lookT.position : lookP;
            if (!on && a.LookTarget != null) { on = true; p = a.LookTarget.position; }
            lookW = Mathf.MoveTowards(lookW, on ? 1f : 0f, dt * (on ? 3.5f : 2.5f));
            if (on) lookP = p;
            if (lookW <= 0.001f) return;
            Vector3 d = rig.torso.InverseTransformDirection((lookP - rig.head.position).normalized);
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) > 150f) return;   // straight behind: do not snap the neck around
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float hy = Mathf.Clamp(yaw, -70f, 70f), hp = Mathf.Clamp(pitch, -30f, 35f);
            rig.head.localRotation = Quaternion.Slerp(rig.head.localRotation, Quaternion.Euler(hp, hy, 0f), lookW);
            // past 50 degrees the chest helps
            float extra = Mathf.Clamp(yaw - hy, -35f, 35f);
            if (Mathf.Abs(extra) > 0.5f) rig.torso.localRotation = Quaternion.Slerp(rig.torso.localRotation, rig.torso.localRotation * Quaternion.Euler(0f, extra, 0f), lookW);
        }

        float swimT;
        /// <summary>Front crawl: body tipped forward, arms windmill, legs flutter. Faster strokes when moving faster.</summary>
        void SwimPose(CharacterAnimator a)
        {
            swimT += Time.deltaTime * (1.2f + Mathf.Clamp(a.Speed, 0f, 5f) * 0.45f);
            float ang = swimT * 360f * 0.5f;
            if (rig.hips != null) { rig.hips.localRotation = Quaternion.Euler(72f, 0f, Mathf.Sin(swimT * Mathf.PI) * 8f); rig.hips.localPosition = hipsRest + new Vector3(0f, -0.15f, 0f); }
            if (rig.torso != null) rig.torso.localRotation = Quaternion.Euler(0f, Mathf.Sin(swimT * Mathf.PI) * 10f, 0f);
            if (rig.head != null) rig.head.localRotation = Quaternion.Euler(-55f, Mathf.Sin(swimT * Mathf.PI) * 20f, 0f);
            if (rig.armL != null) rig.armL.localRotation = Quaternion.Euler(-ang, 0f, -12f);
            if (rig.armR != null) rig.armR.localRotation = Quaternion.Euler(-ang - 180f, 0f, 12f);
            if (rig.elbowL != null) rig.elbowL.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            if (rig.elbowR != null) rig.elbowR.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            float kick = Mathf.Sin(swimT * Mathf.PI * 4f) * 22f;
            if (rig.legL != null) rig.legL.localRotation = Quaternion.Euler(kick, 0f, 0f);
            if (rig.legR != null) rig.legR.localRotation = Quaternion.Euler(-kick, 0f, 0f);
            if (rig.kneeL != null) rig.kneeL.localRotation = Quaternion.Euler(8f, 0f, 0f);
            if (rig.kneeR != null) rig.kneeR.localRotation = Quaternion.Euler(8f, 0f, 0f);
        }

        static float Frame(ClipData c, float t, out int f0, out int f1)
        {
            int n = c.frames;
            if (c.loop)
            {
                float lt = Mathf.Repeat(t, n - 1);
                f0 = Mathf.FloorToInt(lt); f1 = (f0 + 1) % n;
                return lt - f0;
            }
            float ct = Mathf.Clamp(t, 0f, n - 1);
            f0 = Mathf.FloorToInt(ct); f1 = Mathf.Min(f0 + 1, n - 1);
            return ct - f0;
        }

        Quaternion Sample(ClipData c, float t, int bone)
        {
            if (c == null) return bones[bone].localRotation;
            int f0, f1;
            float k = Frame(c, t, out f0, out f1);
            int nb = bones.Length;
            int i0 = (f0 * nb + bone) * 4, i1 = (f1 * nb + bone) * 4;
            Quaternion a = new Quaternion(c.rot[i0], c.rot[i0 + 1], c.rot[i0 + 2], c.rot[i0 + 3]);
            Quaternion b = new Quaternion(c.rot[i1], c.rot[i1 + 1], c.rot[i1 + 2], c.rot[i1 + 3]);
            return Quaternion.Slerp(a, b, k);
        }

        static Vector3 SampleHips(ClipData c, float t)
        {
            if (c == null || c.hips == null || c.hips.Length < 3) return Vector3.zero;
            int f0, f1;
            float k = Frame(c, t, out f0, out f1);
            Vector3 a = new Vector3(c.hips[f0 * 3], c.hips[f0 * 3 + 1], c.hips[f0 * 3 + 2]);
            Vector3 b = new Vector3(c.hips[f1 * 3], c.hips[f1 * 3 + 1], c.hips[f1 * 3 + 2]);
            return Vector3.Lerp(a, b, k);
        }
    }
}
