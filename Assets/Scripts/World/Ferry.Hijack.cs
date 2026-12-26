using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>The captain can be hit like anybody else.</summary>
    public class FerryCaptain : MonoBehaviour, IDamageable
    {
        public Ferry ferry; float hp = 55f; public bool IsDead { get { return hp <= 0f; } }
        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (IsDead || source == null || source.GetComponentInParent<PlayerController>() == null || GameManager.I.OnlineMode) return;
            hp -= amount; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, point, 0.8f); if (IsDead && ferry != null) ferry.CaptainDown();
        }
    }
    /// <summary>A police launch: can be shot to pieces.</summary>
    public class SeaCop : MonoBehaviour, IDamageable
    {
        public float hp = 130f, yaw, shot, born; public Vector3 vel; public int slot; public Transform[] men; public bool IsDead { get { return hp <= 0f; } }
        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source) { if (source != null && source.GetComponentInParent<PlayerController>() == null) return; Hurt(amount); }
        public void Hurt(float amount)
        {
            if (IsDead) return; hp -= amount; if (!IsDead) return; VFX.Explosion(transform.position + Vector3.up, 6f, 0f, false); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Explosion, transform.position, 1f); GameManager.I.Notify("Polis botu battı!", UITheme.Good); foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false; Destroy(gameObject, 5f);
        }
    }

    /// <summary>7.6: the ferry can be stolen. Without a captain the player takes the wheel, police launches give chase, block the ship and
    /// put officers on the upper deck; whoever reaches the other city alive is no longer wanted.</summary>
    public partial class Ferry
    {
        public static bool Stolen { get { return riding != null && riding.state == State.Stolen; } }
        Transform helm; Vector3 goal; Quaternion homeRot; bool hooked; float beside, hookAt, bootAt, keepAt, bumpAt, turn, thrust, stoleAt; int waves; bool captainDead;
        readonly List<SeaCop> cops = new List<SeaCop>(); readonly List<Pedestrian> boarders = new List<Pedestrian>();
        public static float QaGas, QaRudder; static bool QaOn;

        internal void CaptainDown()
        {
            if (captainDead) return; captainDead = true; GameManager g = GameManager.I;
            foreach (Person p in people) if (p.cube == captain && captain != null)
            { p.cube.BaseOverride = null; p.rig.anim.SetMove(0f, true); p.t.localRotation = Quaternion.Euler(-88f, p.t.localEulerAngles.y, 0f); p.t.localPosition = new Vector3(1.5f, TopY + 0.18f, 10.4f); CapsuleCollider c = p.t.GetComponent<CapsuleCollider>(); if (c != null) c.enabled = false; }
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Scream, transform.position + Vector3.up * 5f, 0.9f);
            g.SetWanted(Mathf.Max(g.Wanted, 2)); g.Notify("Kaptan etkisiz. Dümen boş: [E] ile geç!", UITheme.Bad); Debug.Log("[Ferry] captain down");
        }

        void TakeHelm(PlayerController pl)
        {
            GameManager g = GameManager.I;
            if (state != State.Stolen)
            {
                state = State.Stolen; riding = this; stoleAt = Time.time; hooked = false; beside = 0f; waves = 0; bootAt = Time.time + 7f; hookAt = Time.time + 32f; Open(false); homeRot = Quaternion.LookRotation(fwd);
                if (toLa && OrtakoyMap.I != null) OrtakoyMap.I.OpenSea(true); Physics.SyncTransforms(); goal = Course(); Waypoint.Set(goal); Waypoint.Straight = true;
                g.SetWanted(4); g.PoliceEta = Time.time; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, transform.position + Vector3.up * 8f, 1f, 0.42f);
                Subtitles.Say("Telsiz", "Vapur kaçırıldı! Bütün deniz polisi botları Boğaz'a! " + Dest + " yolunu kesin!", new Color(1f, 0.6f, 0.3f), 6f); g.Notify("Vapuru kaçırdın! " + Dest + " tarafına kaç.", UITheme.Bad);
                Debug.Log("[Ferry] stolen goal=" + goal + " dist=" + Flat(goal, transform.position));
            }
            if (helm == null) { helm = new GameObject("Dumen").transform; helm.SetParent(transform, false); }
            helm.localPosition = new Vector3(0f, TopY + 0.05f, 10.6f); helm.localRotation = Quaternion.identity; pl.FunSeat = helm; pl.FunTilt = false; pl.FunWalk = 0f; CameraRig.RideEye = 1.6f; CameraRig.Ride(helm, transform, 44f, 13f);
        }
        void LeaveHelm(PlayerController pl, bool stay)
        {
            if (helm == null || pl.FunSeat != helm) return; CameraRig.Ride(null, null, 0f, 0f); CameraRig.RideEye = 1.27f; pl.FunWalk = -1f; pl.RidePrompt = ""; if (stay) pl.EndRide(transform.TransformPoint(new Vector3(0f, TopY + 0.1f, 9.7f)), transform.eulerAngles.y); else { pl.FunSeat = null; if (pl.Avatar != null) pl.Avatar.anim.SetSeated(false); }
        }
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }

        /// <summary>The open water ahead that leads furthest; the other city lies behind its horizon.</summary>
        Vector3 Course()
        {
            Vector3 best = home + fwd * 300f; float far = 0f;
            for (int k = 0; k < 13; k++) { Vector3 d = Quaternion.Euler(0f, (k + 1) / 2 * (k % 2 == 0 ? 10f : -10f), 0f) * fwd; float s = 40f; for (; s < 1150f; s += 25f) if (Land(home + d * s, 12f)) break; s = Mathf.Min(1100f, s - 90f); if (s > far + 60f) { far = s; best = home + d * s; } if (far >= 1050f) break; }
            return best;
        }
        bool Land(Vector3 p, float r)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 q = p + Vector3.Cross(Vector3.up, fwd) * ((i - 1) * r); q.y = 3f; foreach (RaycastHit h in Physics.RaycastAll(q, Vector3.down, 3.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (h.point.y > 0.3f && !h.collider.transform.IsChildOf(transform) && h.collider.GetComponentInParent<SeaCop>() == null && h.collider.GetComponentInParent<PlayerController>() == null && h.collider.attachedRigidbody == null) return true;
            }
            return false;
        }
        bool Blocked(Vector3 pos, Quaternion rot, float dir) { float z = dir >= 0f ? 27.5f : -25.5f; for (int i = -1; i <= 1; i++) { Vector3 q = pos + rot * new Vector3(i * 4f, 0f, i == 0 ? z : z - Mathf.Sign(z) * 7f); if (LandAt(q)) return true; } return false; }
        bool LandAt(Vector3 q) { q.y = 3f; foreach (RaycastHit h in Physics.RaycastAll(q, Vector3.down, 3.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (h.point.y > 0.3f && h.collider.attachedRigidbody == null && !h.collider.transform.IsChildOf(transform)) return true; return false; }

        void Pirate(GameManager g, PlayerController pl, Vector3 lp, bool aboard, float dt)
        {
            if (busy) return;
            if (g.Phase == GamePhase.Dead) { LeaveHelm(pl, false); return; }
            bool wheel = helm != null && pl.FunSeat == helm; float dist = Flat(goal, transform.position), gas = 0f, rud = 0f;
            if (!wheel && !aboard) { if ((pl.transform.position - transform.position).magnitude > 60f) { Dock(); return; } pl.Teleport(transform.TransformPoint(AboardSpot), transform.eulerAngles.y); g.Notify("Can simidine tutunup güverteye çıktın.", UITheme.Cyan); }
            if (wheel)
            {
                if (g.CanControl) { gas = GInput.GetAxisRaw("Vertical"); rud = GInput.GetAxisRaw("Horizontal"); } if (QaOn) { gas = QaGas; Vector3 to = transform.InverseTransformPoint(goal); rud = QaRudder != 0f ? QaRudder : Mathf.Clamp(Mathf.Atan2(to.x, to.z) * 3f, -1f, 1f); }
                pl.RidePrompt = (hooked ? "POLİS GÜVERTEDE!  [E] Dümeni bırak ve savaş" : "[W/S] Gaz   ·   [A/D] Dümen   ·   [E] Dümeni bırak") + "   ·   " + Dest.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + "  " + Mathf.RoundToInt(dist) + " m";
                if (g.CanControl && !g.IsModalOpen && GInput.GetKeyDown(KeyCode.E) && Time.time > stoleAt + 1f) { LeaveHelm(pl, true); wheel = false; }
            }
            // a launch right across the bow holds the ship back; at full speed it is rammed
            float cap = 13f; foreach (SeaCop c in cops) if (c != null && !c.IsDead) { Vector3 q = transform.InverseTransformPoint(c.transform.position); if (Mathf.Abs(q.x) < 8f && q.z > 20f && q.z < 34f) { if (speed > 9.5f) { c.Hurt(999f); speed *= 0.55f; if (CameraRig.Main != null) CameraRig.Main.Shake(0.35f); } else cap = Mathf.Min(cap, 7f); } }
            float want = hooked || !wheel ? 0f : gas > 0.05f ? cap * gas : gas < -0.05f ? 4.5f * gas : Mathf.Max(0f, speed - 0.4f);
            speed = Mathf.MoveTowards(speed, want, dt * (hooked ? 6f : want < speed ? 2.2f : 1.7f)); turn = Mathf.MoveTowards(turn, wheel && !hooked ? rud * 13f * Mathf.Clamp(speed / 6f, -0.6f, 1f) : 0f, dt * 9f);
            Quaternion rot = transform.rotation * Quaternion.Euler(0f, turn * dt, 0f); Vector3 step = rot * Vector3.forward * speed * dt; bool leaving = Flat(transform.position, home) < 45f;
            if (!leaving && Mathf.Abs(speed) > 0.2f && Blocked(transform.position + step * 3f, rot, speed)) { if (Time.time > bumpAt) { bumpAt = Time.time + 1.5f; if (CameraRig.Main != null) CameraRig.Main.Shake(0.3f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Explosion, transform.position, 0.7f); } speed *= -0.35f; turn = 0f; rot = transform.rotation; step = Vector3.zero; }
            if (wheel) { transform.SetPositionAndRotation(transform.position + step, rot); Physics.SyncTransforms(); } else { if (step.sqrMagnitude > 0f) Carry(pl, step); turn = 0f; }
            if (Time.time > keepAt) { keepAt = Time.time + 1f; if (g.Wanted < 4) g.SetWanted(4, false); g.KeepWanted(); if (Waypoint.I != null && !Waypoint.Straight) { Waypoint.Set(goal); Waypoint.Straight = true; } }
            Launches(g, pl, dt);
            if (dist < 65f) { Debug.Log("[Ferry] escaped"); StartCoroutine(Escape(g, pl)); }
        }
        IEnumerator Escape(GameManager g, PlayerController pl)
        {
            LeaveHelm(pl, true); string to = Dest; Sweep(); g.ClearWanted(); yield return Arrive(g); g.ClearWanted(); g.AddXp(150); g.AddMoney(750f); g.Notify(to + "'" + (toLa ? "a" : "e") + " kaçtın! Aranman silindi  ·  +$750", UITheme.Good);
        }

        // ---------------------------------------------------------------- the police at sea
        void Launches(GameManager g, PlayerController pl, float dt)
        {
            cops.RemoveAll(c => c == null || c.IsDead); if (cops.Count < 4 && Time.time > bootAt) { bootAt = Time.time + (cops.Count < 2 ? 4f : 11f); Launch(); }
            int close = 0; bool boats = false;
            for (int i = 0; i < cops.Count; i++)
            {
                SeaCop c = cops[i]; Transform t = c.transform; Vector3 spot = c.slot == 0 ? new Vector3(-13f, 0f, -6f) : c.slot == 1 ? new Vector3(13f, 0f, -6f) : c.slot == 2 ? new Vector3(Mathf.Sin(Time.time * 0.35f) * 9f, 0f, 38f) : new Vector3(-15f, 0f, 16f);
                Vector3 to = transform.TransformPoint(spot); to.y = 0.3f; Vector3 lp = transform.InverseTransformPoint(t.position); if (Mathf.Abs(lp.x) < 11f && Mathf.Abs(lp.z) < 34f && c.slot != 2) to = t.position + transform.right * Mathf.Sign(lp.x == 0f ? 1f : lp.x) * 14f; else if (c.slot != 0 && c.slot != 3 && lp.x < -9f && Mathf.Abs(lp.z) < 36f || (c.slot == 0 || c.slot == 3) && lp.x > 9f && Mathf.Abs(lp.z) < 36f) to = transform.TransformPoint(new Vector3(lp.x, 0f, -52f));
                Vector3 d = to - t.position; d.y = 0f; Vector3 v = d.normalized * Mathf.Min(19f, d.magnitude * 0.9f); c.vel = Vector3.MoveTowards(c.vel, v, dt * 11f); Vector3 p = t.position + c.vel * dt; p.y = 0.25f + 0.12f * Mathf.Sin(Time.time * 2.1f + c.slot); if (!LandAt(p + c.vel.normalized * 4f)) t.position = p; else c.vel *= 0.5f;
                Vector3 face = c.vel.magnitude > 2f ? c.vel : transform.forward; float y = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg; c.yaw = Mathf.MoveTowardsAngle(c.yaw, y, dt * 110f); t.rotation = Quaternion.Euler(-Mathf.Min(6f, c.vel.magnitude * 0.35f), c.yaw, 0f);
                float dp = Vector3.Distance(t.position, pl.transform.position); if (Flat(t.position, transform.position) < 30f || c.slot == 2 && Flat(t.position, transform.position) < 46f) close++; boats = true;
                if (dp < 62f && Time.time > c.shot && g.Phase == GamePhase.Playing) { c.shot = Time.time + Random.Range(1.3f, 2.9f); Vector3 a = t.position + Vector3.up * 2f, aim = pl.transform.position + Vector3.up * 1.1f; bool hit = Random.value < 0.13f; if (!hit) aim += Random.onUnitSphere * 2f; VFX.Tracer(a, aim, new Color(1f, 0.7f, 0.3f)); VFX.Muzzle(a, (aim - a).normalized, new Color(1f, 0.65f, 0.3f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, a, 0.6f); if (hit) { g.DamagePlayer(6f, "polis"); if (g.Hud != null) g.Hud.FlashDamage(); } }
            }
            if (AudioManager.I != null) AudioManager.I.SetSiren(boats, 0.7f);
            if (!hooked)
            {
                beside = close >= 1 && Mathf.Abs(speed) < 2.5f || close >= 2 ? beside + dt * (Mathf.Abs(speed) < 2.5f ? 2f : 1f) : Mathf.Max(0f, beside - dt);
                if (beside > 9f && Time.time > hookAt) { hooked = true; beside = 0f; waves++; g.Notify("Polis botları kanca attı, gemi duruyor! Güverteye çıkıyorlar.", UITheme.Bad); Subtitles.Say("Deniz Polisi", "Motorları durdurun! Gemiye çıkıyoruz!", new Color(0.5f, 0.75f, 1f)); StartCoroutine(Board(g)); }
            }
            else if (boarded) { boarders.RemoveAll(p => p == null || p.IsDead); if (boarders.Count == 0) { hooked = boarded = false; hookAt = Time.time + 40f; g.Notify("Güverte temiz, kancaları kestin. Dümene geç ve kaç!", UITheme.Good); } }
        }
        bool boarded;
        void Launch()
        {
            int slot = 0; for (; slot < 4; slot++) if (!cops.Exists(c => c.slot == slot)) break; Vector3 at = Vector3.zero; bool ok = false; for (int k = 0; k < 14 && !ok; k++) { at = transform.position + Quaternion.Euler(0f, (slot == 2 ? 0f : 180f) + Random.Range(-60f, 60f), 0f) * transform.forward * Random.Range(95f, 150f); at.y = 0.3f; ok = !LandAt(at) && !LandAt(at + Vector3.right * 6f) && !LandAt(at - Vector3.right * 6f); } if (!ok) { bootAt = Time.time + 2f; return; }
            cops.Add(Boat(at, transform.rotation, slot));
        }
        public static SeaCop Boat(Vector3 at, Quaternion rot, int slot)
        {
            GameObject o = new GameObject("DenizPolisi"); o.transform.SetPositionAndRotation(at, rot); VehicleDef def = GameData.Vehicle("boat"); VehicleFactory.BuildVisual(o.transform, def); ModelLibrary.DressVehicle(o.transform, def); foreach (Collider q in o.GetComponentsInChildren<Collider>()) Destroy(q);
            BoxCollider b = o.AddComponent<BoxCollider>(); b.center = Vector3.up * 0.8f; b.size = new Vector3(def.width, 1.7f, def.length); Rigidbody rb = o.AddComponent<Rigidbody>(); rb.isKinematic = true; SeaCop c = o.AddComponent<SeaCop>(); c.slot = slot; c.yaw = rot.eulerAngles.y; c.shot = Time.time + 3f;
            MeshFactory.Box(o.transform, "BarR", new Vector3(-0.4f, 2.2f, 0f), new Vector3(0.6f, 0.22f, 0.3f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.1f), "barR"), false, false); MeshFactory.Box(o.transform, "BarB", new Vector3(0.4f, 2.2f, 0f), new Vector3(0.6f, 0.22f, 0.3f), MaterialLibrary.Neon(new Color(0.15f, 0.35f, 1f), "barB"), false, false); MeshFactory.Box(o.transform, "BarP", new Vector3(0f, 1.6f, 0f), new Vector3(0.08f, 1.2f, 0.08f), MaterialLibrary.Metal, false, false);
            for (int i = 0; i < 2; i++) { GameObject m = new GameObject("Polis"); m.transform.SetParent(o.transform, false); m.transform.localPosition = new Vector3(i == 0 ? -0.5f : 0.5f, 0.55f, i == 0 ? 0.4f : -1.2f); CharacterRig r = CharacterBuilder.Build(m.transform, new CharacterStyle { shirt = new Color(0.08f, 0.13f, 0.3f), pants = new Color(0.05f, 0.06f, 0.12f), hatOn = true, hat = new Color(0.05f, 0.08f, 0.2f), mouth = 1 }, false, "Rig"); if (r != null && r.anim != null) r.anim.SetMove(0f, true); }
            return c;
        }
        /// <summary>Officers climb over the rail of the upper deck and open fire.</summary>
        IEnumerator Board(GameManager g)
        {
            boarded = false; int n = Mathf.Min(6, 3 + waves); Vector3[] at = { new Vector3(4.7f, TopY, 5f), new Vector3(-4.7f, TopY, 5f), new Vector3(4.7f, TopY, -6f), new Vector3(-4.7f, TopY, -6f), new Vector3(4.7f, TopY, 11f), new Vector3(-4.7f, TopY, 11f) }; yield return new WaitForSeconds(2.2f);
            for (int i = 0; i < n && state == State.Stolen; i++)
            {
                Vector3 top = transform.TransformPoint(at[i]), low = transform.TransformPoint(new Vector3(Mathf.Sign(at[i].x) * 6.5f, 0.6f, at[i].z)), rail = transform.TransformPoint(new Vector3(Mathf.Sign(at[i].x) * 6.2f, TopY + 1.2f, at[i].z)); Pedestrian p = g.Npcs != null ? g.Npcs.SpawnPoliceAt(top + Vector3.up * 0.3f) : null; if (p == null) continue; boarders.Add(p); StartCoroutine(Climb(p, low, rail, top + Vector3.up * 0.1f)); yield return new WaitForSeconds(0.55f);
            }
            yield return new WaitForSeconds(0.5f); boarded = true;
        }
        IEnumerator Climb(Pedestrian p, Vector3 low, Vector3 rail, Vector3 top)
        {
            CharacterController cc = p.GetComponent<CharacterController>(); p.enabled = false; if (cc != null) cc.enabled = false; Vector3 f = top - low; f.y = 0f; p.transform.rotation = Quaternion.LookRotation(f);
            for (float k = 0f; k < 1f && p != null; k += Time.deltaTime / 1.7f) { p.transform.position = Vector3.Lerp(low, rail, k); yield return null; }
            for (float k = 0f; k < 1f && p != null; k += Time.deltaTime / 0.35f) { p.transform.position = Vector3.Lerp(rail, top, k); yield return null; }
            if (p == null) yield break; p.transform.position = top; if (cc != null) cc.enabled = true; p.enabled = true;
        }
        /// <summary>The sea is empty again and the crew is back.</summary>
        void Sweep()
        {
            foreach (SeaCop c in cops) if (c != null) Destroy(c.gameObject); cops.Clear(); foreach (Pedestrian p in boarders) if (p != null) p.Despawn(); boarders.Clear(); hooked = boarded = false; Waypoint.Straight = false; Waypoint.Clear(); if (AudioManager.I != null) AudioManager.I.SetSiren(false);
        }
        void Restore()
        {
            if (state == State.Stolen) { Sweep(); PlayerController pl = GameManager.I != null ? GameManager.I.Player : null; if (pl != null) LeaveHelm(pl, false); transform.rotation = homeRot; }
            if (!captainDead) return; captainDead = false; for (int i = people.Count - 1; i >= 0; i--) if (people[i].cube == captain) { Destroy(people[i].t.gameObject); people.RemoveAt(i); } captain = null; if (made > 1) AddPerson(1);
        }
        public void QaPirate(string what)
        {
            PlayerController pl = GameManager.I.Player; if (what == "oldur") { FerryCaptain c = GetComponentInChildren<FerryCaptain>(); Debug.Log("[Ferry] captain " + (c != null)); if (c != null) c.TakeDamage(999f, c.transform.position + Vector3.up, Vector3.forward, false, pl.gameObject); }
            else if (what == "dumen") TakeHelm(pl); else if (what == "gaz") { QaOn = true; QaGas = 1f; } else if (what == "dur") { QaOn = true; QaGas = 0f; hookAt = 0f; } else if (what == "birak") LeaveHelm(pl, true); else if (what == "temizle") { foreach (Pedestrian p in boarders) if (p != null) p.TakeDamage(9999f, p.transform.position, Vector3.up, false, pl.gameObject); } else if (what == "yakin") { transform.position = goal - (goal - transform.position).normalized * 130f; }
            Debug.Log("[Ferry] QA " + what + " " + state + " hiz " + speed.ToString("0.0") + " kalan " + Mathf.RoundToInt(Flat(goal, transform.position)) + " bot " + cops.Count + " cikan " + boarders.Count + " kanca " + hooked + " yildiz " + GameManager.I.Wanted + " can " + GameManager.I.Health + " kaptan oldu " + captainDead);
        }
    }
}
