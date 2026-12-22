using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// NOMI: the second playable character (replaces Elif). The model is Taha's own NOMI.blend, exported part by part
    /// (head, body, two hands, two feet - it has floating hands and feet and no skeleton). Each part is hung on the
    /// matching joint of a normal character rig, so NOMI walks, runs, sits in cars and fights with the existing
    /// animations while the model itself stays exactly as designed. The human meshes of that rig are hidden.
    /// </summary>
    public static class NomiSkin
    {
        public const string Name = "NOMI";
        static GameObject source;
        static Material blue, eye, earIn;

        /// <summary>Puts NOMI on the rig (no-op if the model is missing, the rig then stays a normal person).</summary>
        public static bool Apply(CharacterRig rig)
        {
            if (rig == null) return false;
            if (source == null) source = Resources.Load<GameObject>("Models/NOMI");
            if (source == null) { Debug.LogWarning("[NOMI] Models/NOMI missing"); return false; }
            if (blue == null)
            {
                blue = MaterialLibrary.CarPaint(new Color(0.16f, 0.40f, 0.86f)); blue = new Material(blue) { name = "NOMI_Mavi" };
                eye = new Material(MaterialLibrary.CarPaint(new Color(0.02f, 0.025f, 0.05f))) { name = "NOMI_Goz" };
                earIn = new Material(MaterialLibrary.CarPaint(new Color(0.10f, 0.28f, 0.66f))) { name = "NOMI_KulakIci" };
            }

            if (rig.human != null) { Object.Destroy(rig.human.gameObject); rig.human = null; }
            // hide the human body (the rig keeps working as the skeleton)
            foreach (Renderer r in rig.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            rig.renderers.Clear();
            rig.headRenderers.Clear();
            rig.shirtRenderer = null;
            rig.pantsRenderer = null;

            Transform root = rig.transform;
            Transform foot = rig.kneeL != null ? rig.kneeL : rig.legL;
            Transform footR = rig.kneeR != null ? rig.kneeR : rig.legR;
            Attach(rig, root, "NOMI_Head", rig.head != null ? rig.head : rig.torso, true);
            Attach(rig, root, "NOMI_Body", rig.torso != null ? rig.torso : rig.hips, false);
            Attach(rig, root, "NOMI_HandL", rig.handL != null ? rig.handL : rig.elbowL, false, rig.handR != null ? rig.handR : rig.elbowR);
            Attach(rig, root, "NOMI_HandR", rig.handR != null ? rig.handR : rig.elbowR, false, rig.handL != null ? rig.handL : rig.elbowL);
            Attach(rig, root, "NOMI_FootL", foot, false, footR);
            Attach(rig, root, "NOMI_FootR", footR, false, foot);
            // NOMI's hands float further out than a person's: weapons go into the visible hand
            if (rig.handR != null)
            {
                Renderer hand = null;
                foreach (Renderer r in rig.handR.GetComponentsInChildren<Renderer>()) if (r.enabled) hand = r;
                if (hand != null)
                {
                    Transform grip = new GameObject("NOMI_Grip").transform;
                    grip.SetParent(rig.handR, false);
                    grip.position = hand.bounds.center;
                    grip.localScale = Vector3.one * 1.6f;   // or the gun disappears inside the big round hand
                    rig.handR = grip;
                }
            }
            rig.gameObject.name = rig.gameObject.name + "_NOMI";
            return true;
        }

        static void Attach(CharacterRig rig, Transform root, string part, Transform bone, bool head, Transform alt = null)
        {
            if (bone == null) return;
            Transform src = FindDeep(source.transform, part);
            if (src == null) { Debug.LogWarning("[NOMI] part missing: " + part); return; }
            GameObject g = Object.Instantiate(src.gameObject);
            g.name = part;
            // the designed position relative to the character's feet (rig in its rest pose right after building)
            g.transform.SetParent(root, false);
            g.transform.localPosition = src.localPosition;
            g.transform.localRotation = src.localRotation;   // the eyes are already on the +Z side (it was the guns that pointed backwards)
            g.transform.localScale = src.localScale;
            // the model's "L" parts can sit on the rig's right side: hang each on the nearer joint
            if (alt != null && (alt.position - g.transform.position).sqrMagnitude < (bone.position - g.transform.position).sqrMagnitude) bone = alt;
            g.transform.SetParent(bone, true);
            g.layer = rig.gameObject.layer;
            if (head) Debug.Log("[NOMI] head src=" + src.localRotation.eulerAngles + " world=" + g.transform.rotation.eulerAngles + " rig=" + root.rotation.eulerAngles + " bone=" + bone.name);
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name : "";
                    ms[i] = n.Contains("Goz") ? eye : n.Contains("KulakIci") ? earIn : blue;
                }
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.enabled = true;
                rig.renderers.Add(r);
                if (head) rig.headRenderers.Add(r);
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { Transform f = FindDeep(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }
    }

    /// <summary>
    /// Realistic people for NOMI City (made with MakeHuman from CC0 parts, see Kaynak/insan.py): a skinned body on 22 bones that follows the box rig.
    /// Walking, running, standing and talking use real motion clips (Quaternius, CC0, Resources/NomiInsan/hareket.bytes); everything else (aiming,
    /// gestures, driving, ragdoll...) is copied from the rig's joints. All rotations are "against the pose standing with hanging arms", so clips and rig fit every body.
    /// </summary>
    public class NomiInsan : MonoBehaviour
    {
        class Clip { public int n; public bool loop; public float speed; public Quaternion[] rot; public Vector3[] hip; }
        public static readonly string[] Bones = { "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "thigh_l", "calf_l", "foot_l", "ball_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "thigh_r", "calf_r", "foot_r", "ball_r" };
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 0, 10, 11, 12, 3, 14, 15, 16, 0, 18, 19, 20 };
        static readonly string[] Men = { "e1", "e2", "e4", "e5", "e6", "e8" }, MenDark = { "e3", "e7" }, Women = { "k1", "k3", "k4", "k5", "k6", "k8" }, WomenDark = { "k2", "k7" };
        static System.Collections.Generic.Dictionary<string, Clip> clips;

        CharacterRig rig; Transform[] b; Vector3 pelvis; float leg, k = 1f, wU, wL, air, t, tp, fade = 1f, rate = 1f, own; Clip cur, prev; string curName; bool formal; Material mat; SkinnedMeshRenderer[] sk; int skip; bool still;
        readonly Quaternion[] W = new Quaternion[22], Q = new Quaternion[22];

        static bool Load()
        {
            if (clips != null) return clips.Count > 0; clips = new System.Collections.Generic.Dictionary<string, Clip>(); TextAsset ta = Resources.Load<TextAsset>("NomiInsan/hareket"); if (ta == null) return false;
            System.IO.BinaryReader r = new System.IO.BinaryReader(new System.IO.MemoryStream(ta.bytes)); r.ReadInt32(); int nb = r.ReadInt32(), nc = r.ReadInt32();
            for (int c = 0; c < nc; c++)
            {
                string n = System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32())); Clip q = new Clip { n = r.ReadInt32(), loop = r.ReadInt32() == 1, speed = r.ReadSingle() }; q.rot = new Quaternion[q.n * nb]; q.hip = new Vector3[q.n];
                for (int i = 0; i < q.rot.Length; i++) { float x = r.ReadInt16() / 32767f, y = r.ReadInt16() / 32767f, z = r.ReadInt16() / 32767f, w = r.ReadInt16() / 32767f; q.rot[i] = new Quaternion(x, y, z, w).normalized; }
                for (int i = 0; i < q.n; i++) q.hip[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); clips[n] = q;
            }
            return clips.Count > 0;
        }

        static Transform Templates() { return NomiCity.I != null ? NomiCity.I.transform.Find("Insanlar") : null; }

        /// <summary>Everybody who was built before the city was there (the player) gets a real body too.</summary>
        public static void UpgradeAll()
        {
            foreach (CharacterRig r in FindObjectsByType<CharacterRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.human == null && !r.name.EndsWith("_NOMI") && Apply(r) && r.anim != null) { r.anim.Init(r); if (r.Cube != null) r.Cube.Rest(); }
        }

        public static bool Apply(CharacterRig rig)
        {
            if (!NomiCity.On || GInput.Light || rig == null || rig.style == null || rig.name == "Bake" || rig.name.StartsWith("NOMI") || !Load()) return false; Transform all = Templates(); if (all == null) return false;
            CharacterStyle s = rig.style; System.Random r = new System.Random((int)(s.skin.r * 9973f) ^ (int)(s.shirt.g * 7919f) * 31 ^ (int)(s.hair.r * 104729f) ^ (int)(s.height * 100003f)); float tone = s.skin.maxColorComponent; bool police = s.hatOn && s.hat.b < 0.2f && s.shirt.b < 0.4f && s.shirt.r < 0.15f && !s.stripe, me = rig.name == "Leo";
            string id = me ? "e1" : police ? (s.female ? "p2" : "p1") : s.female ? (tone < 0.55f ? WomenDark : Women)[r.Next(tone < 0.55f ? 2 : 6)] : (tone < 0.55f ? MenDark : Men)[r.Next(tone < 0.55f ? 2 : 6)]; Transform src = all.Find(id); if (src == null) return false;
            GameObject g = Instantiate(src.gameObject, rig.transform, false); g.name = "Insan"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.SetActive(true); NomiInsan h = g.AddComponent<NomiInsan>(); h.rig = rig; h.Bind();
            float tall = h.P(5).y + 0.17f, want = s.height < 0.8f ? tall * s.height : s.female ? Mathf.Lerp(1.60f, 1.74f, (float)r.NextDouble()) : me ? 1.82f : Mathf.Lerp(1.70f, 1.87f, (float)r.NextDouble()); h.k = want / tall / Mathf.Max(0.2f, rig.transform.localScale.y); 
            // the joints of the rig move to the real body, so guns, the camera and the ragdoll fit
            Set(rig.hips, h.P(0) * h.k); Set(rig.torso, (h.P(2) - h.P(0)) * h.k); Set(rig.head, (h.P(5) - h.P(2)) * h.k); Set(rig.armL, (h.P(7) - h.P(2)) * h.k); Set(rig.armR, (h.P(15) - h.P(2)) * h.k); Set(rig.elbowL, (h.P(8) - h.P(7)) * h.k); Set(rig.elbowR, (h.P(16) - h.P(15)) * h.k);
            Set(rig.handL, (h.P(9) - h.P(8)) * h.k); Set(rig.handR, (h.P(17) - h.P(16)) * h.k); Set(rig.legL, (h.P(10) - h.P(0)) * h.k); Set(rig.legR, (h.P(18) - h.P(0)) * h.k); Set(rig.kneeL, (h.P(11) - h.P(10)) * h.k); Set(rig.kneeR, (h.P(19) - h.P(18)) * h.k);
            g.transform.localScale = Vector3.one * h.k;
            foreach (Renderer q in rig.GetComponentsInChildren<Renderer>(true)) if (!q.transform.IsChildOf(g.transform)) q.enabled = false; rig.renderers.Clear(); rig.headRenderers.Clear();
            h.mat = new Material(h.sk[0].sharedMaterial); foreach (SkinnedMeshRenderer q in h.sk) { q.sharedMaterial = h.mat; rig.renderers.Add(q); }
            bool suit = id == "e2" || id == "e7" || id == "k3" || id == "k7"; h.formal = suit || r.NextDouble() < 0.5;
            if (!me && !police)
            {
                if (s.jacketColor.r < 0f || r.NextDouble() < (suit ? 0.6 : 0.75)) { Color u = suit ? Color.HSVToRGB((float)r.NextDouble(), 0.18f, 0.10f + 0.22f * (float)r.NextDouble()) : Color.Lerp(s.shirt, Color.grey * s.shirt.grayscale * 2f, 0.35f) * 0.86f; h.Tint("_Ust", u); if (suit) h.Tint("_Alt", u); }
                if (!suit && r.NextDouble() < 0.6) h.Tint("_Alt", s.pants * 0.95f); bool old = id == "e4" || id == "k5"; Color hc = old ? Color.Lerp(new Color(0.42f, 0.41f, 0.40f), new Color(0.72f, 0.71f, 0.69f), (float)r.NextDouble()) : s.hair; if (old || id == "k4" || r.NextDouble() < 0.7) h.Tint("_Sac", hc);
            }
            h.own = (float)r.NextDouble(); h.t = h.own * 60f; rig.human = h; return true;
        }
        static void Set(Transform t, Vector3 p) { if (t != null) t.localPosition = p; }
        public void Tint(string what, Color c) { if (mat != null) { c.a = 1f; mat.SetColor(what, c); } }
        void OnDestroy() { if (mat != null) Destroy(mat); }

        void Bind()
        {
            b = new Transform[22]; sk = GetComponentsInChildren<SkinnedMeshRenderer>(true); System.Collections.Generic.Dictionary<string, Transform> d = new System.Collections.Generic.Dictionary<string, Transform>(); foreach (Transform q in GetComponentsInChildren<Transform>(true)) d[q.name] = q;
            for (int i = 0; i < 22; i++) b[i] = d[Bones[i]]; pelvis = P(0); leg = P(10).y; for (int i = 0; i < 22; i++) W[i] = Q[i] = Quaternion.identity;
        }
        Vector3 P(int i) { return transform.InverseTransformPoint(b[i].position); }

        static void Sample(Clip c, float f, Quaternion[] o, float w, ref Vector3 hip)
        {
            float x = c.loop ? Mathf.Repeat(f, c.n - 1) : Mathf.Clamp(f, 0f, c.n - 1); int i = Mathf.Min((int)x, c.n - 2), j = i + 1; float u = x - i;
            for (int n = 0; n < 22; n++) { Quaternion q = Quaternion.Slerp(c.rot[i * 22 + n], c.rot[j * 22 + n], u); o[n] = w >= 1f ? q : Quaternion.Slerp(o[n], q, w); } Vector3 h = Vector3.Lerp(c.hip[i], c.hip[j], u); hip = w >= 1f ? h : Vector3.Lerp(hip, h, w);
        }
        /// <summary>People in the clips stand like a fighter with bent knees: on the street they stand upright.</summary>
        static void Relax(Quaternion[] o, ref Vector3 hip, float w)
        {
            if (w <= 0f) return; float a = 1f - 0.72f * w, c = 1f - 0.35f * w; for (int n = 0; n < 22; n++) { bool l = n >= 10 && n <= 13 || n >= 18; o[n] = Quaternion.Slerp(Quaternion.identity, o[n], l || n == 0 ? a : n == 7 || n == 15 ? c : 1f); } hip *= a;
        }
        /// <summary>The clips were made for a broad figure: arms a little closer to the body.</summary>
        static void ArmsIn(Quaternion[] o) { Quaternion l = Quaternion.Euler(0f, 0f, 7f), r = Quaternion.Euler(0f, 0f, -7f); for (int n = 7; n < 10; n++) { o[n] = l * o[n]; o[n + 8] = r * o[n + 8]; } }

        void Go(string n, float r) { Clip c; if (!clips.TryGetValue(n, out c)) return; rate = r; if (n == curName) return; if (cur != null) { prev = cur; tp = t; t = cur.loop && c.loop ? t / (cur.n - 1) * (c.n - 1) : 0f; fade = 0f; } cur = c; curName = n; }

        public void Pose(CubeAnimator c)
        {
            if (b == null || rig.anim == null) return; float dt = Time.deltaTime; CharacterAnimator a = rig.anim; bool limp = !a.enabled || a.Dead;
            // far away or behind the camera: a few updates a second are enough
            bool seen = false; for (int i = 0; i < sk.Length; i++) if (sk[i].isVisible) seen = true; if (!seen && !limp && ++skip % 12 != 0) { t += dt * 30f * rate; return; }
            float sp = a.Speed; air = a.Grounded || a.Seated ? 0f : air + dt; string ov = c != null && sp < 0.6f && a.Grounded ? c.BaseOverride : null; bool q = !limp && !a.Swimming && !a.Seated && !a.Flipping;
            float need = leg * k * rig.transform.lossyScale.y; string n = "idle"; float rt = 1f;
            if (!string.IsNullOrEmpty(ov)) { if (ov == "talk_loop") n = "talk"; else if (ov == "listen_loop" || ov == "wait_idle") n = "idle"; else q = false; }
            else if (air > 0.35f) n = "fall"; else if (a.Crouching) { n = sp > 0.3f ? "crouch_walk" : "crouch"; if (sp > 0.3f) rt = Rate(n, sp, need); }
            else if (sp < 0.2f) n = a.Talking ? "talk" : "idle"; else if (sp < 2.4f) { n = formal ? "walk2" : "walk"; rt = Rate(n, sp, need); } else if (sp < 5.2f) { n = "jog"; rt = Rate(n, sp, need); } else { n = "sprint"; rt = Rate(n, sp, need); }
            Go(n, rt); t += dt * 30f * rate; if (prev != null) { tp += dt * 30f * rate; fade += dt * 5f; if (fade >= 1f) prev = null; }
            bool act = c != null && c.Busy, hands = a.Aiming || a.CurrentGesture != CharacterAnimator.Gesture.None || act; float m = dt * 7f; if (limp) { wU = wL = 0f; } else { wU = Mathf.MoveTowards(wU, q && !hands ? 1f : 0f, m); wL = Mathf.MoveTowards(wL, q && !(act && sp < 0.6f) ? 1f : 0f, m); }

            Vector3 hip = Vector3.zero; if (wU > 0f || wL > 0f)
            {
                float calm = curName == "idle" || curName == "talk" ? 1f : 0f; if (prev != null) { Sample(prev, tp, Q, 1f, ref hip); Sample(cur, t, Q, Mathf.SmoothStep(0f, 1f, fade), ref hip); still = calm > 0f; Relax(Q, ref hip, calm * Mathf.SmoothStep(0f, 1f, fade)); } else { Sample(cur, t, Q, 1f, ref hip); Relax(Q, ref hip, calm); } ArmsIn(Q);
            }
            Quaternion inv = Quaternion.Inverse(rig.transform.rotation), H = inv * rig.hips.rotation, T = inv * rig.torso.rotation, D = inv * rig.head.rotation;
            for (int s = 0; s < 2; s++)
            {
                int o = s * 8; Quaternion up = inv * (s == 0 ? rig.armL : rig.armR).rotation, lo = inv * (s == 0 ? rig.elbowL : rig.elbowR).rotation, th = inv * (s == 0 ? rig.legL : rig.legR).rotation, ca = inv * (s == 0 ? rig.kneeL : rig.kneeR).rotation;
                W[6 + o] = T; W[7 + o] = up; W[8 + o] = lo; W[9 + o] = lo; W[10 + o] = th; W[11 + o] = ca; W[12 + o] = W[13 + o] = limp || a.Swimming ? ca : Quaternion.Slerp(ca, Quaternion.Euler(0f, H.eulerAngles.y, 0f), 0.85f);
            }
            W[0] = H; W[1] = Quaternion.Slerp(H, T, 0.4f); W[2] = Quaternion.Slerp(H, T, 0.75f); W[3] = T; W[4] = Quaternion.Slerp(T, D, 0.45f); W[5] = D; float look = c != null ? c.LookWeight : 0f;
            for (int i = 0; i < 22; i++) { bool l = i == 0 || i >= 10 && i <= 13 || i >= 18; float w = l ? wL : wU; if (i == 5) w *= 1f - look; else if (i == 4) w *= 1f - look * 0.5f; if (w > 0f) W[i] = w >= 1f ? Q[i] : Quaternion.Slerp(W[i], Q[i], w); }
            Put(Vector3.Lerp(transform.InverseTransformPoint(rig.hips.position), pelvis + hip * leg, wL));
            // what people hold follows the real hands
            if (!limp) { Hold(rig.handR, 17, 16); Hold(rig.handL, 9, 8); }
        }
        void Hold(Transform h, int hand, int arm) { if (h == null) return; h.SetPositionAndRotation(b[hand].position + b[hand].rotation * Vector3.down * (0.075f * transform.lossyScale.y), b[arm].rotation); }
        float Rate(string n, float sp, float need) { float v = clips[n].speed * need; return v > 0.2f ? Mathf.Clamp(sp / v, 0.55f, 1.7f) : 1f; }
        void Put(Vector3 hip) { b[0].localPosition = hip; b[0].localRotation = W[0]; for (int i = 1; i < 22; i++) b[i].localRotation = Quaternion.Inverse(W[Parent[i]]) * W[i]; }

        /// <summary>For pictures from the editor: a row of all people, everyone in the middle of some movement.</summary>
        public static GameObject Row(Transform city, Transform cam, float dist, float step)
        {
            clips = null; if (!Load()) return null; GameObject g = new GameObject("Sira"); Transform all = city.Find("Insanlar"); string[] what = { "walk", "idle", "walk2", "talk", "jog", "idle", "walk2", "idle", "walk" }; int i = 0, n = all.childCount; Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            foreach (Transform s in all)
            {
                GameObject o = Instantiate(s.gameObject, g.transform, false); o.SetActive(true); NomiInsan h = o.AddComponent<NomiInsan>(); Vector3 p = cam.position + f * (dist + (i % 2) * 1.3f) + r * ((i - (n - 1) * 0.5f) * step); RaycastHit hit; if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 12f)) p = hit.point; else p.y = city.position.y + 0.15f;
                o.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-f) * Quaternion.Euler(0f, (i * 47) % 70 - 35, 0f)); h.Bind(); Vector3 hip = Vector3.zero; string w = what[i % what.Length]; Sample(clips[w], i * 7.3f, h.W, 1f, ref hip); Relax(h.W, ref hip, w == "idle" || w == "talk" ? 1f : 0f); ArmsIn(h.W); h.Put(h.pelvis + hip * h.leg); i++;
            }
            return g;
        }
    }
}
