using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>The vocabulary missions are written with: people, places, goals, talk, fights, chases. Also free roam between missions.</summary>
    public partial class StoryMode
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const float StoryLineSecs = 0f;   // 0: as long as the length of the line asks for
        static readonly Color CKaan = new Color(0.35f, 0.95f, 0.55f), CNomi = new Color(0.45f, 0.75f, 1f), CFoe = new Color(1f, 0.45f, 0.4f), CWarm = new Color(1f, 0.78f, 0.4f);
        static readonly StoryActor Kaan = new StoryActor(0, "Kaan", CKaan), Nomi = new StoryActor(1, "Nomi", CNomi);
        public static StoryActor Mate { get { return CharacterSwitch.ActiveIndex == 0 ? Nomi : Kaan; } }
        static StoryActor Me { get { return CharacterSwitch.ActiveIndex == 0 ? Kaan : Nomi; } }
        readonly List<StoryActor> actors = new List<StoryActor>();
        readonly List<StoryFoe> foes = new List<StoryFoe>();
        readonly List<StoryChaser> chasers = new List<StoryChaser>();
        public List<StoryFoe> Foes { get { return foes; } }
        int ownStars; bool limitOn; float limit; Vehicle mustLive; bool mustOn; string mustText = "";
        bool choiceOpen;

        // ---------------------------------------------------------------- people
        GameObject Body(string name, Vector3 p, float yaw)
        {
            GameObject go = new GameObject("Story_" + name); go.transform.position = p; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CapsuleCollider cc = go.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0f, 0.9f, 0f); cc.height = 1.8f; cc.radius = 0.28f; go.layer = Pedestrian.PedestrianLayer;
            return go;
        }
        StoryActor Add(string name, GameObject go, CharacterRig r, Color? c) { StoryActor a = new StoryActor(name, c ?? CWarm, r, go); actors.Add(a); return a; }
        StoryActor Person(string name, Vector3 p, float yaw, CharacterStyle st = null, Color? c = null)
        {
            GameObject go = Body(name, p, yaw);
            return Add(name, go, CharacterBuilder.Build(go.transform, st ?? CharacterBuilder.RandomStyle(new System.Random((int)(p.x * 70f) ^ (int)(p.z * 130f))), false, name), c);
        }
        StoryActor Amca(string name, Vector3 p, float yaw, int seed, Color? apron = null, bool cap = true) { GameObject go = Body(name, p, yaw); return Add(name, go, Folk.Amca(go.transform, seed, apron ?? Color.clear, cap), null); }
        StoryActor Teyze(string name, Vector3 p, float yaw, int seed) { GameObject go = Body(name, p, yaw); return Add(name, go, Folk.Teyze(go.transform, seed), null); }
        StoryActor Child(string name, Vector3 p, float yaw, int seed) { GameObject go = Body(name, p, yaw); return Add(name, go, Folk.Child(go.transform, seed, Color.HSVToRGB((seed * 0.37f) % 1f, 0.7f, 0.85f)), null); }
        static CharacterStyle Suit(Color skin, Color jacket, Color hair, int hairStyle, bool beard = false, bool glasses = false, bool female = false)
        {
            return new CharacterStyle { skin = skin, shirt = new Color(0.94f, 0.94f, 0.96f), pants = jacket * 0.9f, shoes = new Color(0.05f, 0.05f, 0.06f), hair = hair, jacket = true, jacketColor = jacket, hairStyle = hairStyle, beard = beard, sunglasses = glasses, brows = 1, height = 1f, female = female };
        }
        /// <summary>Viktor Karan, the boss of the harbour; Komiser Selma of Ortaköy.</summary>
        static CharacterStyle KaranLook { get { return Suit(new Color(0.86f, 0.68f, 0.55f), new Color(0.35f, 0.07f, 0.09f), new Color(0.75f, 0.75f, 0.78f), 4, true); } }
        static CharacterStyle SelmaLook { get { return Suit(new Color(0.9f, 0.72f, 0.6f), new Color(0.13f, 0.17f, 0.3f), new Color(0.2f, 0.1f, 0.06f), 1, false, false, true); } }

        StoryFoe Foe(Vector3 p, bool police, string weapon = "pistol", float hp = 100f) { StoryFoe f = StoryFoe.Create(Land(p), police, weapon); f.hp = hp; foes.Add(f); return f; }
        int Alive { get { int n = 0; foreach (StoryFoe f in foes) if (f != null && !f.IsDead) n++; return n; } }

        // ---------------------------------------------------------------- places
        static int Solid { get { return ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); } }
        /// <summary>Puts a point on the ground below it (streets, floors, sand).</summary>
        static Vector3 Land(Vector3 p, float above = 2.2f)
        {
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * above, Vector3.down, out h, 60f, Solid, QueryTriggerInteraction.Ignore)) p.y = h.point.y + 0.04f;
            return p;
        }
        static float YawTo(Vector3 a, Vector3 b) { Vector3 d = b - a; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        static Vector3 Fwd(float yaw) { return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; }
        static Vector3 Right(float yaw) { return Quaternion.Euler(0f, yaw, 0f) * Vector3.right; }
        static Vector3 Kerb(Vector3 near, out float yaw)
        {
            Vector3 k;
            if (near.z < -3000f)
            {
                List<Vector3> r = new List<Vector3>(); yaw = 0f; Vector3 n = near;
                if (OrtakoyMap.I.FindRoute(near, near + new Vector3(60f, 0f, 60f), r) && r.Count > 2) { n = r[0]; yaw = YawTo(r[0], r[1]); }
                return Land(n, 4f) + Vector3.up * 0.4f;
            }
            CityGenerator.KerbNear(near, out k, out yaw); return Land(k) + Vector3.up * 0.4f;
        }
        static ShopInstance ShopNear(ShopKind k, Vector3 near, bool big = false)
        {
            ShopInstance best = null; float bd = 1e9f;
            foreach (ShopInstance s in G.City.Shops) if (s.kind == k && s.landmark == big && s.entrance != Vector3.zero) { float d = (s.entrance - near).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }
        static Vector3 ShopDoor(ShopKind k, Vector3 near) { ShopInstance s = ShopNear(k, near) ?? ShopNear(k, near, true); return s != null ? s.entrance : near; }
        static ShopInstance Yer(ShopKind k, int nth = 0)
        {
            List<ShopInstance> l = new List<ShopInstance>();
            foreach (ShopInstance s in OrtakoyMap.I.MapPlaces) if (s.kind == k) l.Add(s);
            Vector3 c = OrtakoyMap.SpawnPoint; l.Sort((a, b) => (a.entrance - c).sqrMagnitude.CompareTo((b.entrance - c).sqrMagnitude));
            return l.Count == 0 ? OrtakoyMap.I.MapPlaces[0] : l[Mathf.Min(nth, l.Count - 1)];
        }
        /// <summary>A point of Ortaköy in map coordinates, on the ground.</summary>
        static Vector3 O(float x, float z) { Vector3 p = OrtakoyMap.Offset + new Vector3(x, 0f, z); p.y = OrtakoyMap.I != null ? OrtakoyMap.I.WorldHeight(p) + 0.15f : 0f; return p; }
        static HomeManager Home { get { return ViceCityBootstrap.I.Home; } }
        static Vector3 HomeDoor { get { Vector3 p; float y; Home.StoryDoor(out p, out y); return p; } }
        static float HomeYaw { get { Vector3 p; float y; Home.StoryDoor(out p, out y); return y; } }
        /// <summary>NOMI's old flat: a house a few streets away from Kaan.</summary>
        static Vector3 NomiDoor
        {
            get
            {
                if (nomiDoor != Vector3.zero) return nomiDoor;
                Vector3 h = HomeDoor; float best = 1e9f;
                foreach (ShopInstance s in G.City.Shops)
                {
                    float m = FlatDist(s.entrance, h); if (m < 60f || s.entrance == Vector3.zero) continue;
                    float d = Mathf.Abs(m - 190f) + (s.kind == ShopKind.Apartment ? 0f : s.kind == ShopKind.Office || s.kind == ShopKind.Library ? 150f : 400f);
                    if (d < best) { best = d; nomiDoor = s.entrance; }
                }
                return nomiDoor;
            }
        }
        static Vector3 nomiDoor;

        // ---------------------------------------------------------------- goals
        string goalText = ""; Vector3 goalPos; bool goalOn; MissionMarker marker; string progress = "";
        public static bool MarkerPos(out Vector3 p)
        {
            p = Vector3.zero;
            if (!On || I == null) return false;
            if (I.cur != null) { p = I.goalPos; return I.goalOn; }
            p = I.startAt; return I.startMark != null;
        }
        void Text(string t, string prog = "") { goalText = t; progress = prog; ShowGoal(); if (G.Hud != null) G.Hud.PulseObjective(); }
        void ShowGoal()
        {
            if (G.Hud == null || cur == null) return;
            string p = progress;
            if (limitOn) p = (p == "" ? "" : p + "    ") + "<color=#FF7050>" + Mathf.Max(0, Mathf.CeilToInt(limit)) + " sn</color>";
            G.Hud.SetObjective(cur.title.ToUpper(Tr), goalText, p);
        }
        void Goal(Vector3 p, string label = "HEDEF", bool route = true)
        {
            goalPos = p; goalOn = true;
            if (marker == null) marker = MissionMarker.Create(transform, p, label, UITheme.Amber);
            marker.gameObject.SetActive(true); marker.SetPosition(p); marker.SetText(label);
            if (route && FlatDist(p, At) > 45f) Waypoint.Set(p); else Waypoint.Clear();
        }
        void HideGoal() { goalOn = false; if (marker != null) marker.gameObject.SetActive(false); }
        static object Until(Func<bool> f) { return f; }
        static float FlatDist(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
        static Vector3 At { get { Vehicle v = Pl.CurrentVehicle; return v != null ? v.transform.position : Pl.transform.position; } }

        /// <summary>Go there. car: 0 any way, 1 must arrive in a car, -1 must arrive on foot.</summary>
        IEnumerator Reach(Vector3 p, float r, string text, string label = "HEDEF", int car = 0, Vehicle with = null)
        {
            Text(text); Goal(p, label);
            float autoAt = Time.time + 3f;
            while (true)
            {
                if (FlatDist(At, p) < r && Mathf.Abs(At.y - p.y) < 8f && (car == 0 || car == 1 && G.InVehicle || car < 0 && !G.InVehicle) && (with == null || Pl.CurrentVehicle == with)) break;
                if (chasers.Count > 0) CatchCheck();
                if (auto && Time.time > autoAt) { QaGo(p, with, car); autoAt = Time.time + 2f; }
                yield return null;
            }
            HideGoal(); Waypoint.Clear();
        }
        void QaGo(Vector3 p, Vehicle with, int car)
        {
            if (with != null && Pl.CurrentVehicle != with) { Pl.ForceExitVehicle(); Pl.EnterVehicle(with); return; }
            Vehicle v = Pl.CurrentVehicle;
            if (v != null && car < 0) { Pl.ForceExitVehicle(); v = null; }
            if (v == null && car == 1) { Vehicle n = G.Traffic.SpawnMissionVehicle("sedan", Land(p) + Vector3.up * 0.6f, 0f); Pl.EnterVehicle(n); return; }
            if (v != null) { Vector3 q = v.def.boat ? p : Land(p) + Vector3.up * 0.6f; v.rb.position = q; v.transform.position = q; v.rb.linearVelocity = Vector3.zero; }
            else Pl.Teleport(Land(p) + Vector3.up * 0.1f, Pl.transform.eulerAngles.y);
        }

        /// <summary>Press (or hold) E at a spot.</summary>
        IEnumerator Use(Vector3 p, string prompt, string text, float hold = 0f, float radius = 2.4f, string label = "HEDEF")
        {
            if (text != null) Text(text);
            Goal(p, label);
            bool ok = false;
            Interactions.Spot s = Interactions.Add(p, () => prompt, () => ok = true, hold, radius); spots.Add(s);
            float autoAt = Time.time + 2.5f;
            while (!ok) { if (auto && Time.time > autoAt) { Pl.ForceExitVehicle(); Pl.Teleport(p + Vector3.up * 0.1f, 0f); ok = true; } Lead(p, radius); yield return null; }
            Interactions.Spots.Remove(s); spots.Remove(s); G.Hud.SetPrompt("");
            HideGoal(); Waypoint.Clear();
        }

        /// <summary>Tests: the player goes near the goal of the moment.</summary>
        public void QaNear(float d) { if (goalOn) { Pl.ForceExitVehicle(); Vector3 p = goalPos + (At - goalPos).normalized * d; Pl.Teleport(p + Vector3.up * 0.15f, YawTo(p, goalPos)); if (CameraRig.Instance != null) CameraRig.Instance.Yaw = YawTo(p, goalPos); } Debug.Log("[Senaryo] hedef " + goalOn + " " + goalPos); }
        /// <summary>Close to a spot but not at it: says what to do first.</summary>
        void Lead(Vector3 p, float radius)
        {
            float d = FlatDist(At, p); if (scene || d > 16f || Mathf.Abs(At.y - p.y) > 3.5f) return;
            if (G.InVehicle) { if (G.CanControl) StoryGuide.Tell("ARAÇTAN İN", "Sonra sarı işaretin yanına yürü"); } else if (d > radius) StoryGuide.Tell("SARI İŞARETE YÜRÜ", "Yanına gelince ne yapacağın yazacak  ·  " + Mathf.CeilToInt(d - radius) + " m");
        }
        /// <summary>Several spots in any order.</summary>
        IEnumerator UseAll(List<Vector3> ps, string prompt, string text, float hold, Action<int> on = null, string label = "HEDEF", float radius = 2.4f)
        {
            // looks at the key itself (not through Interactions): nothing else in the city can get in the way
            int left = ps.Count, total = ps.Count, shown = -1, last = -1; bool[] got = new bool[ps.Count]; float held = 0f, autoAt = Time.time + 2f;
            while (left > 0)
            {
                if (shown != left) { shown = left; Text(text, (total - left) + " / " + total); last = -1; }
                int n = -1; float bd = 1e9f; Vector3 me = At;
                for (int i = 0; i < ps.Count; i++) if (!got[i]) { float d = FlatDist(me, ps[i]); if (d < bd) { bd = d; n = i; } }
                if (n != last) { last = n; held = 0f; Goal(ps[n], label); }
                bool near = bd < radius && Mathf.Abs(me.y - ps[n].y) < 3.5f && !G.InVehicle && G.CanControl, take = false;
                if (near)
                {
                    if (hold <= 0f) take = GInput.GetKeyDown(KeyCode.E) || ReplyPrompt.PadPressed(0) || auto;
                    else { held = GInput.GetKey(KeyCode.E) || auto ? held + Time.deltaTime : Mathf.Max(0f, held - Time.deltaTime * 2f); take = held >= hold; }
                }
                else held = 0f;
                if (near) StoryGuide.Show(prompt, hold > 0f ? held / hold : -1f); else { G.Hud.SetPrompt(""); if (n >= 0) Lead(ps[n], radius); }
                if (take) { got[n] = true; left--; held = 0f; if (on != null) on(n); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f); }
                else if (auto && !near && Time.time > autoAt) { autoAt = Time.time + 1f; Pl.ForceExitVehicle(); Pl.Teleport(ps[n] + Vector3.up * 0.1f, 0f); }
                yield return null;
            }
            G.Hud.SetPrompt(""); HideGoal(); Waypoint.Clear();
        }

        IEnumerator GetIn(Vehicle v, string text)
        {
            Text(text); Goal(v.transform.position, "ARAÇ", false);
            float autoAt = Time.time + 2f;
            while (Pl.CurrentVehicle != v)
            {
                if (v == null || !v.IsAlive) throw new StoryFail("Araç parçalandı.");
                goalPos = v.transform.position; marker.SetPosition(goalPos);
                if (auto && Time.time > autoAt) { Pl.ForceExitVehicle(); Pl.EnterVehicle(v); }
                yield return null;
            }
            HideGoal();
        }
        IEnumerator GetOut(string text) { Text(text); float autoAt = Time.time + 1f; while (G.InVehicle) { if (auto && Time.time > autoAt) Pl.ForceExitVehicle(); yield return null; } }

        IEnumerator KillAll(string text)
        {
            int total = foes.Count, shown = -1; float autoAt = Time.time + 4f, lost = 0f;
            while (Alive > 0)
            {
                int a = Alive; total = Mathf.Max(total, foes.Count);
                if (a != shown) { shown = a; Text(text, (total - a) + " / " + total); lost = 0f; }
                StoryFoe n = null; float bd = 1e9f;
                foreach (StoryFoe f in foes) if (f != null && !f.IsDead) { float d = (f.transform.position - At).sqrMagnitude; if (d < bd) { bd = d; n = f; } if (f.transform.position.y < -25f) f.TakeDamage(999f, Vector3.zero, Vector3.up, false, null); }
                if (n != null && a <= 3)
                {
                    goalPos = n.transform.position; if (!goalOn) Goal(goalPos, "DÜŞMAN", false); else marker.SetPosition(goalPos);
                    lost += Time.deltaTime; if (lost > (bd > 900f ? 20f : 40f)) { n.TakeDamage(999f, n.transform.position, Vector3.up, false, null); lost = 0f; }   // stuck somewhere far off
                }
                if (auto && Time.time > autoAt) { autoAt = Time.time + 0.4f; if (n != null) n.TakeDamage(999f, n.transform.position, Vector3.up, false, null); }
                yield return null;
            }
            HideGoal();
        }

        /// <summary>Real police with that many stars until they are lost.</summary>
        IEnumerator Evade(int stars, string text = "Polisi atlat")
        {
            G.SetWanted(stars); Text(text); HideGoal(); float autoAt = Time.time + 4f;
            while (G.Wanted > 0) { if (auto && Time.time > autoAt) G.ClearWanted(); progress = new string('★', G.Wanted); ShowGoal(); yield return null; }
            progress = "";
        }

        /// <summary>The scripted chase: stars are shown, the pursuers are the mission's own.</summary>
        void Stars(int n) { ownStars = n; if (n > 0) G.SetWanted(n, false); else { G.ClearWanted(); } }

        IEnumerator Choice(string title, string body, string[] options, Action<int> pick)
        {
            int got = -1;
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            for (int i = 0; i < options.Length; i++) { int k = i; o.Add(new InteriorManager.ChoiceOption(options[i], () => { got = k; InteriorManager.I.CloseChoice(); }, i == 0 ? UITheme.Good : i == 1 ? UITheme.Cyan : i == 2 ? UITheme.Amber : UITheme.Pink)); }
            if (auto) { pick(0); yield break; }
            choiceOpen = true; InteriorManager.I.ShowChoice(title, body, o);
            while (got < 0) { if (!G.ChoiceOpen) InteriorManager.I.ShowChoice(title, body, o); yield return null; }
            choiceOpen = false;
            if (scene) G.SetPhase(GamePhase.Cutscene);
            pick(got);
        }

        void Limit(float secs) { limit = auto ? 9999f : secs; limitOn = true; }
        void NoLimit() { limitOn = false; }
        void MustLive(Vehicle v, string text) { mustLive = v; mustOn = v != null; mustText = text; }

        // ---------------------------------------------------------------- talk
        /// <summary>A line in a scene. The camera goes to the speaker by itself unless the line starts with '~'.</summary>
        IEnumerator Say(StoryActor a, string text, StoryActor to = null)
        {
            if (Skipping) yield break;
            bool keep = text[0] == '~'; if (keep) text = text.Substring(1);
            if (!keep) Shoulder(a, to);
            if (a != lastSpeaker) { lastSpeaker2 = lastSpeaker; lastSpeaker = a; }
            a.Say(true); if (to != null && NearBy(a, to) && a.Arrived && !a.Riding && !a.Seated) a.Turn(to.Pos);
            TalkLog.Add(a.name, text); StoryUI.Get.Sub = "<size=24><color=#" + ColorUtility.ToHtmlStringRGB(TalkLog.Of(a.name)) + ">" + a.name.ToUpper(Tr) + "</color></size>\n" + text;
            nextLine = false;
            float t = auto ? 0.9f : 2.1f + text.Length * 0.078f; QaShot(text);
            while (t > 0f && !nextLine && !Skipping) { t -= Time.deltaTime; yield return null; }
            nextLine = false; a.Say(false);
            StoryUI.Get.Sub = "";
            yield return 0.12f;
        }
        StoryActor lastSpeaker, lastSpeaker2; int side = 1;
        static bool NearBy(StoryActor a, StoryActor b) { return b != null && b != a && b.T != null && a.T != null && (b.Pos - a.Pos).magnitude < 14f; }
        void Shoulder(StoryActor a, StoryActor to)
        {
            if (a == null || a.T == null) return;
            if (!NearBy(a, to)) to = NearBy(a, lastSpeaker) ? lastSpeaker : NearBy(a, lastSpeaker2) ? lastSpeaker2 : null;
            Vector3 f = to != null ? to.Pos - a.Pos : a.T.forward * 2f; f.y = 0f; if (f.sqrMagnitude < 0.05f) f = a.T.forward;
            float m = Mathf.Clamp(f.magnitude, 1.5f, 3.2f); f.Normalize();
            side = -side; Vector3 cam = Vector3.zero; float worst = 1e9f;
            foreach (float s in new[] { side, -side, side * 1.5f, -side * 1.5f })   // the first of these places with nobody in front of the lens
            {
                Vector3 c = a.Pos + f * ((a == Nomi ? Mathf.Clamp(m * 0.95f, 2.3f, 2.8f) : Mathf.Min(m * 0.8f, 2.1f)) - (Mathf.Abs(s) - 1f) * 0.5f) + Vector3.Cross(Vector3.up, f) * ((to != null && to == Nomi ? 1.15f : 0.85f) * s);
                float bad = InWay(c, a); if (bad < worst - 0.01f) { worst = bad; cam = c; }
            }
            float hy = a.Head.y; Vector3 at = a.Head - a.Pos;
            StoryCam.Set(() => new Vector3(cam.x, hy + 0.04f, cam.z), () => a.Pos + at + Vector3.down * (a == Nomi ? 0.12f : 0.2f), 40f, 0.55f, true, a.T);
        }
        /// <summary>How much the other people of the scene stand between this camera place and the speaker.</summary>
        float InWay(Vector3 c, StoryActor a)
        {
            float bad = 0f; Vector3 d = a.Pos - c; d.y = 0f; float len = d.magnitude; d.Normalize();
            List<StoryActor> all = new List<StoryActor>(actors); all.Add(Kaan); all.Add(Nomi);
            foreach (StoryActor o in all)
            {
                if (o == null || o == a || o.T == null) continue;
                Vector3 q = o.Pos - c; q.y = 0f; float on = Vector3.Dot(q, d), off = (q - d * on).magnitude, need = o == Nomi ? 0.75f : 0.6f;
                if (on > -0.4f && on < len - 0.2f && off < need) bad += need - off;
            }
            Vector3 h = a.Pos + Vector3.up * 1.5f, e = new Vector3(c.x, h.y, c.z) - h; RaycastHit hit;
            if (Physics.Raycast(h, e.normalized, out hit, e.magnitude, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<PlayerController>() == null) bad += 1f - hit.distance / e.magnitude;
            return bad;
        }
        /// <summary>A line while playing: the game goes on.</summary>
        IEnumerator Talk(StoryActor a, string text, float pause = 0.4f)
        {
            float t = Mathf.Clamp(2.2f + text.Length * 0.075f, 3f, 11f);
            if (auto) yield break;
            Subtitles.Say(a.name, text, a.color, t);
            yield return t + pause;
        }
        /// <summary>Talk that runs beside the goal of the moment: actor, line, actor, line…</summary>
        void Chat(params object[] lines) { if (!auto) StartCoroutine(ChatRoutine(run, lines)); }
        IEnumerator ChatRoutine(int id, object[] lines)
        {
            yield return new WaitForSeconds(2f);
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                while (scene || G.Phase != GamePhase.Playing) { if (id != run) yield break; yield return null; }
                if (id != run) yield break;
                StoryActor a = (StoryActor)lines[i]; string s = (string)lines[i + 1]; float t = Mathf.Clamp(2.2f + s.Length * 0.075f, 3f, 11f);
                Subtitles.Say(a.name, s, a.color, t);
                yield return new WaitForSeconds(t + 0.5f);
            }
        }
        IEnumerator Walk(StoryActor a, Vector3 p, float sp = 1.6f) { a.Go(p, sp); while (!a.Arrived) { if (Skipping) a.Warp(); yield return null; } }
        IEnumerator FadeOut(float s = 0.5f)
        {
            StoryUI.Get.Fade(1f, Skipping ? 0f : s);
            while (StoryUI.Get.Black < 0.99f) { if (Skipping) StoryUI.Get.Fade(1f, 0f); yield return null; }
        }
        void FadeIn(float s = 0.6f) { StoryUI.Get.Fade(0f, s); }

        /// <summary>The character switch from the sky; afterwards the player is the other one.</summary>
        IEnumerator FlyTo(int who)
        {
            if (CharacterSwitch.ActiveIndex == who) yield break;
            Mate.Free();
            if (auto) { CharacterSwitch.StorySet(who); yield break; }
            CharacterSwitch.StoryFly();
            yield return null;
            while (CharacterSwitch.Busy) yield return null;
        }

        // ---------------------------------------------------------------- pursuit
        readonly List<Vector3> trail = new List<Vector3>();
        void Trail()
        {
            Vector3 p = At;
            if (trail.Count > 0 && (trail[trail.Count - 1] - p).magnitude > 60f) trail.Clear();
            if (trail.Count == 0 || (trail[trail.Count - 1] - p).magnitude > 4f) { trail.Add(p); if (trail.Count > 260) trail.RemoveAt(0); }
        }
        public Vector3 TrailAhead(Vector3 from, float ahead)
        {
            if (trail.Count == 0) return At;
            int best = trail.Count - 1; float bd = 1e9f;
            for (int i = trail.Count - 1; i >= 0; i--) { float d = (trail[i] - from).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            int k = best; while (k < trail.Count - 1 && (trail[k] - from).magnitude < ahead) k++;
            return trail[k];
        }
        public bool TrailBehind(float dist, out Vector3 p, out float yaw, bool boat)
        {
            p = Vector3.zero; yaw = 0f; float acc = 0f;
            for (int i = trail.Count - 1; i > 0; i--)
            {
                acc += (trail[i] - trail[i - 1]).magnitude;
                if (acc < dist) continue;
                yaw = YawTo(trail[i - 1], trail[i]);
                p = boat ? new Vector3(trail[i - 1].x, 0.3f, trail[i - 1].z) + Right(yaw) * UnityEngine.Random.Range(-14f, 14f) : Land(trail[i - 1]) + Vector3.up * 0.4f;
                return !Physics.CheckSphere(p + Vector3.up * 1.2f, 1.1f, 1 << Pedestrian.VehicleLayer);
            }
            return false;
        }
        StoryChaser Chaser(string id, Vector3 p, float yaw, bool police = true) { StoryChaser c = StoryChaser.Create(id, p, yaw, police); chasers.Add(c); return c; }
        void DropChasers() { foreach (StoryChaser c in chasers) if (c != null) { temp.Add(c.v); c.stopped = true; } chasers.Clear(); }
        float boxed;
        /// <summary>Caught when the car stands still with them around it.</summary>
        void CatchCheck()
        {
            float n = 1e9f; foreach (StoryChaser c in chasers) if (c != null && !c.stopped && c.police) n = Mathf.Min(n, c.Dist);
            Vehicle v = Pl.CurrentVehicle;
            boxed = n < 10f && (v == null || v.SpeedKmh < 7f) ? boxed + Time.deltaTime : 0f;
            if (boxed > 4.5f && !auto) { boxed = 0f; throw new StoryFail("Etrafını sardılar, yakalandın."); }
        }

        /// <summary>A street route with a point every few metres.</summary>
        static List<Vector3> Streets(Vector3 a, Vector3 b)
        {
            List<Vector3> r = new List<Vector3>(), o = new List<Vector3>();
            bool ok = a.z < -3000f ? OrtakoyMap.I.FindRoute(a, b, r) : RoadGraph.Route(a, b, r);
            if (!ok || r.Count < 2) { r.Clear(); r.Add(a); r.Add(b); }
            for (int i = 1; i < r.Count; i++) { float m = FlatDist(r[i - 1], r[i]); int n = Mathf.Max(1, Mathf.CeilToInt(m / 6f)); for (int k = 0; k < n; k++) o.Add(Vector3.Lerp(r[i - 1], r[i], k / (float)n)); }
            o.Add(r[r.Count - 1]);
            return o;
        }
        /// <summary>The point so many metres along a route, and the direction there.</summary>
        static Vector3 Along(List<Vector3> r, float m, out float yaw)
        {
            yaw = 0f; float acc = 0f;
            for (int i = 1; i < r.Count; i++)
            {
                float d = FlatDist(r[i - 1], r[i]);
                if (acc + d >= m || i == r.Count - 1) { yaw = YawTo(r[Mathf.Max(0, i - 2)], r[Mathf.Min(r.Count - 1, i + 1)]); return Vector3.Lerp(r[i - 1], r[i], d > 0.01f ? Mathf.Clamp01((m - acc) / d) : 0f); }
                acc += d;
            }
            return r[0];
        }
        static float Length(List<Vector3> r) { float m = 0f; for (int i = 1; i < r.Count; i++) m += FlatDist(r[i - 1], r[i]); return m; }
        static void ClearTraffic(Vector3 p, float r)
        {
            for (int i = G.Traffic.traffic.Count - 1; i >= 0; i--) { Vehicle v = G.Traffic.traffic[i]; if (v != null && v != Pl.CurrentVehicle && !v.missionTarget && FlatDist(v.transform.position, p) < r) { G.Traffic.traffic.RemoveAt(i); Destroy(v.gameObject); } }
        }
        Vehicle Car(string id, Vector3 p, float yaw, Color? paint = null)
        {
            Vehicle v = Keep(G.Traffic.SpawnMissionVehicle(id, p, yaw)); v.claimed = true;
            if (paint.HasValue) { Material m = MaterialLibrary.CarPaint(paint.Value); string[] parts = { "Body", "Hood", "Trunk", "Roof", "Frame", "Tank", "Hull", "Cargo" }; foreach (Renderer r in v.GetComponentsInChildren<Renderer>()) if (Array.IndexOf(parts, r.gameObject.name) >= 0) r.sharedMaterial = m; }
            return v;
        }
        GameObject Box(Vector3 p, Vector3 size, Color c, float yaw = 0f, bool solid = true, bool glow = false)
        {
            GameObject b = MeshFactory.Box(transform, "StoryBox", p, size, glow ? MaterialLibrary.Neon(c, "story" + ColorUtility.ToHtmlStringRGB(c)) : MaterialLibrary.Cloth(c), solid);
            b.transform.position = p; b.transform.rotation = Quaternion.Euler(0f, yaw, 0f); return Keep(b);
        }

        // ---------------------------------------------------------------- free roam: where missions start
        class Mark { public StoryMission m; public MissionMarker mk; public Vector3 p; }
        readonly List<Mark> marks = new List<Mark>(); Mark startMark; Vector3 startAt; float freeAt, freshAt; string hudFor = ""; bool prompted;
        public static readonly List<Vector3> SideSpots = new List<Vector3>();
        void ClearFree() { foreach (Mark k in marks) if (k.mk != null) Destroy(k.mk.gameObject); marks.Clear(); SideSpots.Clear(); startMark = null; hudFor = ""; if (prompted && G.Hud != null) G.Hud.SetPrompt(""); prompted = false; }

        void FreeTick(GameManager g)
        {
            if (Time.time < freeAt || g.Phase != GamePhase.Playing) return;
            if (Time.time > freshAt)
            {
                freshAt = Time.time + 1f;
                if (NomiGone && CharacterSwitch.Twin != null) CharacterSwitch.StoryHideTwin = true;
                foreach (StoryMission m in Missions)
                {
                    Mark k = marks.Find(q => q.m == m); bool open = Open(m) && m.city == (OrtakoyMap.PlayerInside ? 2 : 1) && m.at != null;
                    if (open && k == null)
                    {
                        Vector3 p; try { p = m.at(); } catch (Exception e) { Debug.LogException(e); continue; }
                        k = new Mark { m = m, p = p, mk = MissionMarker.Create(transform, p, m.title.ToUpper(Tr), m.kind == "YAN" ? UITheme.Cyan : UITheme.Amber) }; marks.Add(k);
                        if (m.kind == "YAN") SideSpots.Add(p); else { startMark = k; startAt = p; }
                    }
                    else if (!open && k != null) { if (k.mk != null) Destroy(k.mk.gameObject); SideSpots.Remove(k.p); marks.Remove(k); if (startMark == k) startMark = null; }
                }
                StoryMission n = NextMain; string key = n != null ? n.id + OrtakoyMap.PlayerInside : "-";
                if (key != hudFor && g.Hud != null)
                {
                    hudFor = key;
                    if (n != null) g.Hud.SetObjective("SIRADAKİ GÖREV  ·  %" + Percent, n.title, n.brief); else g.Hud.SetObjective("", "", "");
                }
            }
            if (!g.CanControl || g.Player == null) return;
            foreach (Mark k in marks)
            {
                if (FlatDist(At, k.p) > (g.InVehicle ? 7f : 3.2f) || Mathf.Abs(At.y - k.p.y) > 4f) continue;
                prompted = true;
                if (g.Wanted > 0) { g.Hud.SetPrompt("Önce polisi atlat"); return; }
                string who = k.m.who >= 0 && k.m.who != CharacterSwitch.ActiveIndex ? "  ·  " + (k.m.who == 0 ? "Kaan" : "Nomi") + " ile" : "";
                g.Hud.SetPrompt("[E]  " + (k.m.kind == "YAN" ? "Yan görev" : "Görev") + ":  " + k.m.title + who);
                if (GInput.GetKeyDown(KeyCode.E)) StartMission(k.m);
                return;
            }
            if (prompted) { prompted = false; g.Hud.SetPrompt(""); }
        }

        /// <summary>The story text of the phone and the pause screen.</summary>
        public static string Diary()
        {
            if (I == null) return "";
            StoryMission n = I.NextMain; string s = "<b>HİKÂYE  ·  %" + I.Percent + "</b>\n\n";
            if (I.cur != null) s += "Şu an: <color=#FFBB40>" + I.cur.title + "</color>\n" + I.goalText + "\n\n";
            else if (n != null) s += "Sıradaki: <color=#FFBB40>" + n.title + "</color>\n" + n.brief + "\n\n";
            else s += "Hikâye tamamlandı. Hileler açık, şehir senin.\n\n";
            int sd = 0, st = 0; foreach (StoryMission m in Missions) if (m.kind == "YAN") { st++; if (I.Done(m.id)) sd++; }
            return s + "Yan görevler: " + sd + " / " + st;
        }
    }
}

namespace ViceCity
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// 7.1: what happens between two missions. A little after a mission ends the game asks whether the next one should
    /// start; with "keyif yapacağım" a reminder stays at the right of the screen and F4 starts the mission at any time.
    /// When automatic saving is off, the same window first recommends turning it on.
    /// </summary>
    public partial class StoryMode
    {
        float askNextAt = -1f; bool chilling; GameObject nextHint; Text nextHintText;

        void PlanNext() { askNextAt = NextMain != null && !auto ? Time.unscaledTime + 5.5f : -1f; chilling = NextMain != null && !auto; }

        /// <summary>Every frame while no mission runs.</summary>
        void NextTick(GameManager g)
        {
            bool free = g.Phase == GamePhase.Playing && !g.IsModalOpen && !g.InCutscene && g.CanControl;
            StoryMission n = NextMain;
            if (n == null) { chilling = false; askNextAt = -1f; }
            if (askNextAt > 0f && Time.unscaledTime > askNextAt && free && g.Wanted == 0)
            {
                askNextAt = -1f;
                if (!GameSettings.AutoSave) AskAutoSave(); else AskNext();
                return;
            }
            Hint(chilling && free && askNextAt < 0f, n);
            if (chilling && free && GInput.GetKeyDown(KeyCode.F4)) GoNext();
        }

        void AskAutoSave()
        {
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            o.Add(new InteriorManager.ChoiceOption("OTOMATİK KAYDI AÇ  ·  önerilir", () => { GameSettings.AutoSave = true; InteriorManager.I.CloseChoice(); G.SaveGame(true); AskNext(); }, UITheme.Good));
            o.Add(new InteriorManager.ChoiceOption("KAPALI KALSIN", () => { InteriorManager.I.CloseChoice(); AskNext(); }, UITheme.Muted));
            InteriorManager.I.ShowChoice("OTOMATİK KAYIT KAPALI", "Bitirdiğin görevler kaydedilmiyor.\n\nOyun kapanırsa ilerlemen gider. Otomatik kaydı açmanı öneririz.", o);
        }

        void AskNext()
        {
            StoryMission n = NextMain; if (n == null) return;
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            o.Add(new InteriorManager.ChoiceOption("SIRADAKİ GÖREVE GEÇ", () => { InteriorManager.I.CloseChoice(); GoNext(); }, UITheme.Good));
            o.Add(new InteriorManager.ChoiceOption("BİRAZ KEYİF YAPACAĞIM", () => { InteriorManager.I.CloseChoice(); chilling = true; }, UITheme.Cyan));
            InteriorManager.I.ShowChoice("DİĞER GÖREVE GEÇİLSİN Mİ?", "Sıradaki görev:  <b>" + n.title + "</b>\n" + n.brief + "\n\nYoksa birazcık keyif mi yapacaksın?", o);
        }

        /// <summary>Takes the player to the start of the next main mission and begins it.</summary>
        public void GoNext()
        {
            StoryMission n = NextMain; if (n == null || cur != null) return;
            if (G.Wanted > 0) { G.Notify("Önce polisi atlat.", UITheme.Bad); return; }
            chilling = false; askNextAt = -1f; Hint(false, null);
            StoryUI.Get.Fade(1f, 0f);
            try
            {
                Pl.ForceExitVehicle();
                City(n.city);
                if (n.steps.Count > 0 && n.steps[0].place == null && n.at != null) Pl.Teleport(WorldGuard.SafeSpot(n.at()) + Vector3.up * 0.1f, Pl.transform.eulerAngles.y);
            }
            catch (System.Exception e) { Debug.LogException(e); }
            StartMission(n, 0, true);
            StoryUI.Get.Fade(0f, 0.9f);
            StoryUI.Get.Card(n.title.ToUpper(Tr), n.kind == "ANA" ? "ANA GÖREV" : "GÖREV", 3.2f);
        }

        void Hint(bool on, StoryMission n)
        {
            if (!on) { if (nextHint != null && nextHint.activeSelf) nextHint.SetActive(false); return; }
            if (nextHint == null)
            {
                Button b = UIFactory.Button(StoryUI.Get.transform, "NextHint", "", GoNext, UITheme.Amber, 20);
                RectTransform r = b.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0.5f); r.anchoredPosition = new Vector2(-26f, 0f); r.sizeDelta = new Vector2(390f, 84f);
                nextHint = b.gameObject; nextHintText = UIFactory.ButtonText(b); nextHintText.supportRichText = true;
            }
            nextHint.SetActive(true);
            string s = (GInput.Mobile ? "SIRADAKİ GÖREVE GEÇ" : "<b>[F4]</b>  Sıradaki göreve geç") + "\n<size=16>" + n.title + "</size>";
            if (nextHintText.text != s) nextHintText.text = s;
        }
    }
}
