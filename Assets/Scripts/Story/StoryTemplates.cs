using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>A car, quad or boat that drives along a list of points by itself: rivals, the armoured truck, people to follow.</summary>
    public class StoryRunner : MonoBehaviour
    {
        public Vehicle v; public List<Vector3> pts; public int i; public float speed = 14f; public bool loop, done, stop; float slow;
        public static StoryRunner Create(Vehicle v, List<Vector3> pts, float speed)
        {
            StoryRunner r = v.gameObject.AddComponent<StoryRunner>(); r.v = v; r.pts = pts; r.speed = speed;
            v.isAI = true; v.cruise = true; v.missionTarget = true; v.hold = false; v.aiTarget = pts[0];
            return r;
        }
        void Update()
        {
            if (v == null || !v.IsAlive || pts == null || v.driver != null) return;
            if (stop || done || StoryMode.InScene || GameManager.I.Phase != GamePhase.Playing) { v.hold = true; return; }
            v.hold = false; v.isAI = true; v.cruise = true; v.roadChase = false;
            float sp = v.rb.linearVelocity.magnitude;
            while (i < pts.Count - 1 && Flat(pts[i] - transform.position) < (v.def.boat ? 16f : 6f) + sp * 0.28f) i++;
            if (i >= pts.Count - 1 && Flat(pts[i] - transform.position) < 12f) { if (loop) i = 0; else { done = true; return; } }
            v.aiTarget = pts[i]; v.aiSpeed = speed;
            // never hangs on a corner for long
            slow = sp < 1.8f ? slow + Time.deltaTime : 0f;
            if (slow > 2.6f)
            {
                slow = 0f; int n = Mathf.Min(pts.Count - 1, i + 1); Vector3 p = pts[n]; RaycastHit h;
                if (!v.def.boat && Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out h, 30f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.5f;
                Vector3 d = pts[Mathf.Min(pts.Count - 1, n + 1)] - pts[n]; d.y = 0f; Quaternion q = d.sqrMagnitude > 0.1f ? Quaternion.LookRotation(d) : transform.rotation;
                v.rb.position = p; v.rb.rotation = q; v.transform.position = p; v.transform.rotation = q; v.rb.linearVelocity = q * Vector3.forward * speed * 0.6f; v.rb.angularVelocity = Vector3.zero; i = n;
            }
        }
        static float Flat(Vector3 a) { a.y = 0f; return a.magnitude; }
    }

    /// <summary>A guard who walks between two points and looks ahead: step into the light and the job is over.</summary>
    public class StoryWatcher : MonoBehaviour
    {
        [System.NonSerialized] public StoryActor a; public Vector3 p, q; public float range = 10f, eye = 1.5f; float seen, turn; bool back; GameObject cone;
        public float Seen { get { return seen; } }
        public void Forget() { seen = 0f; }
        void OnDestroy() { if (cone != null) Destroy(cone); }
        void Start()
        {
            cone = MeshFactory.Box(transform, "Look", new Vector3(0f, 0.05f, range * 0.5f), new Vector3(range * 0.55f, 0.02f, range), MaterialLibrary.Glass("storylook", new Color(1f, 0.25f, 0.2f, 0.22f), 0.1f), false, false);
        }
        void Update()
        {
            GameManager g = GameManager.I;
            if (a == null || g == null || g.Player == null || g.Phase != GamePhase.Playing || StoryMode.InScene) return;
            if (a.Arrived) { turn += Time.deltaTime; if (turn > 1.6f) { turn = 0f; back = !back; a.Go(back ? q : p, 1.3f); } }
            Vector3 d = g.Player.transform.position - transform.position; float m = d.magnitude; d.y = 0f;
            float r = range * (g.Player.IsCrouching ? 0.75f : g.Player.IsSprinting ? 1.35f : 1f);
            bool see = m < r && Vector3.Angle(transform.forward, d) < 32f && StoryFoe.Clear(transform.position + Vector3.up * 1.6f, g.Player.transform.position + Vector3.up * 1.2f, g.Player.transform) || m < 1.5f;
            seen = Mathf.Clamp01(seen + (see ? Time.deltaTime * eye : -Time.deltaTime * 0.6f));
        }
    }

    public partial class StoryMode
    {
        // ---------------------------------------------------------------- races
        static List<Vector3> Dense(List<Vector3> c, bool loop = false, float step = 9f)
        {
            List<Vector3> o = new List<Vector3>(); int n = loop ? c.Count : c.Count - 1;
            for (int i = 0; i < n; i++) { Vector3 a = c[i], b = c[(i + 1) % c.Count]; int k = Mathf.Max(1, Mathf.CeilToInt(FlatDist(a, b) / step)); for (int j = 0; j < k; j++) o.Add(Vector3.Lerp(a, b, j / (float)k)); }
            o.Add(loop ? c[0] : c[c.Count - 1]);
            return o;
        }

        /// <summary>A race through gates. place: the worst place that still wins.</summary>
        IEnumerator Race(List<Vector3> gates, string mine, string[] rivals, string[] names, float speed, int place, float radius = 11f)
        {
            float yaw = YawTo(gates[0], gates[1]); bool sea = GameData.Vehicle(mine).boat;
            Func<Vector3, Vector3> put = p => sea ? new Vector3(p.x, 0.3f, p.z) : Land(p, 6f) + Vector3.up * 0.5f;
            ClearTraffic(gates[0], 50f);
            Vehicle me = Car(mine, put(gates[0]), yaw); Pl.ForceExitVehicle(); Pl.EnterVehicle(me);
            MustLive(me, "Araç parçalandı.");
            List<StoryRunner> rs = new List<StoryRunner>(); List<Vector3> path = Dense(gates);
            for (int i = 0; i < rivals.Length; i++)
            {
                Vector3 p = put(gates[0] + Right(yaw) * ((i % 2 == 0 ? 1f : -1f) * (sea ? 9f : 3.2f)) - Fwd(yaw) * (i / 2 * 7f + 1f));
                Vehicle v = Keep(VehicleFactory.Spawn(rivals[i], p, yaw, false, true)); StoryRunner r = StoryRunner.Create(v, path, speed * (1f - i * 0.05f)); r.stop = true; rs.Add(r);
            }
            // countdown
            me.hold = true; me.rb.linearVelocity = Vector3.zero;
            for (int n = 3; n > 0; n--) { Text("Hazırlan...", n.ToString()); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.8f); float t = auto ? 0.1f : 0.9f; while (t > 0f) { t -= Time.deltaTime; me.rb.linearVelocity = new Vector3(0f, me.rb.linearVelocity.y, 0f); yield return null; } }
            me.hold = false; foreach (StoryRunner r in rs) r.stop = false;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Horn, 0.8f);
            StoryUI.Get.Card("BAŞLA!", "", 1f);
            int at = 1, shown = -1, pos = 1; float autoAt = Time.time + 1f;
            while (at < gates.Count)
            {
                pos = 1; float my = Progress(path, At);
                foreach (StoryRunner r in rs) if (r != null && (r.done || r.i > my)) pos++;
                foreach (StoryRunner r in rs) if (r != null) { float gap = r.i - my; r.speed = speed * Mathf.Clamp(1f - gap * 0.012f, 0.72f, 1.22f); }   // nobody runs away
                if (shown != at) { shown = at; Goal(gates[at], at == gates.Count - 1 ? "BİTİŞ" : at + " / " + (gates.Count - 1), false); Waypoint.Clear(); if (at > 1 && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.5f); }
                Text2("İşaretlerden geç, öne geç", pos + ". sıra");
                if (FlatDist(At, gates[at]) < radius) at++;
                else if (auto && Time.time > autoAt) { autoAt = Time.time + 0.4f; me.rb.position = put(gates[at]); me.transform.position = me.rb.position; }
                if (!G.InVehicle) { yield return GetIn(me, "Aracına geri bin"); shown = -1; }
                yield return null;
            }
            HideGoal(); MustLive(null, "");
            foreach (StoryRunner r in rs) if (r != null) r.stop = true;
            if (pos > place && !auto) throw new StoryFail("Yarışı " + pos + ". bitirdin. En az " + place + ". olman lazım.");
            StoryUI.Get.Card(pos + ". OLDUN", place == 1 ? "ZAFER" : "", 2.5f);
            yield return 1.5f;
        }
        void Text2(string t, string p) { if (goalText == t && progress == p) return; goalText = t; progress = p; ShowGoal(); }
        static int Progress(List<Vector3> path, Vector3 p) { int b = 0; float bd = 1e9f; for (int i = 0; i < path.Count; i++) { float d = (path[i] - p).sqrMagnitude; if (d < bd) { bd = d; b = i; } } return b; }

        // ---------------------------------------------------------------- following somebody
        IEnumerator Tail(StoryRunner r, string text, float near, float far)
        {
            float lost = 0f, seen = 0f; float autoAt = Time.time + 5f; Text(text);
            while (!r.done)
            {
                if (r.v == null || !r.v.IsAlive) throw new StoryFail("Hedefin aracı parçalandı.");
                float d = FlatDist(At, r.transform.position);
                goalPos = r.transform.position; if (!goalOn) Goal(goalPos, "HEDEF", false); else marker.SetPosition(goalPos);
                lost = d > far ? lost + Time.deltaTime : Mathf.Max(0f, lost - Time.deltaTime); seen = d < near ? seen + Time.deltaTime : Mathf.Max(0f, seen - Time.deltaTime * 0.5f);
                Text2(d > far ? "Uzaklaşıyor, yaklaş!" : d < near ? "Çok yakınsın, seni görecek!" : text, Mathf.RoundToInt(d) + " m");
                if (!auto) { if (lost > 9f) throw new StoryFail("Hedefi kaybettin."); if (seen > 5f) throw new StoryFail("Seni fark etti."); }
                else if (Time.time > autoAt) r.done = true;
                yield return null;
            }
            HideGoal();
        }

        // ---------------------------------------------------------------- sneaking
        readonly List<StoryWatcher> watchers = new List<StoryWatcher>();
        StoryWatcher Guard(Vector3 p, Vector3 q, bool police = false)
        {
            StoryActor a = Person("Gardiyan", Land(p), YawTo(p, q), CharacterBuilder.RandomStyle(new System.Random(watchers.Count * 31 + 5), !police, police), CFoe);
            a.Prop("pistol"); StoryWatcher w = a.T.gameObject.AddComponent<StoryWatcher>(); w.a = a; w.p = Land(p); w.q = Land(q); a.Go(w.q, 1.3f); watchers.Add(w); return w;
        }
        void SneakCheck()
        {
            watchers.RemoveAll(w => w == null); float m = 0f; foreach (StoryWatcher w in watchers) m = Mathf.Max(m, w.Seen);
            progress = m > 0.05f ? "<color=#FF7050>Fark ediliyorsun %" + Mathf.RoundToInt(m * 100f) + "</color>" : "";
            if (m >= 1f && !auto) throw new StoryFail("Gardiyan seni gördü.");
        }
        /// <summary>Runs another goal while the guards watch.</summary>
        IEnumerator Sneak(IEnumerator goal)
        {
            G.TipOnce("storysneak", "Gardiyanların baktığı kırmızı alana girme. Eğilerek [CTRL] daha zor görünürsün.", "Gardiyanların baktığı kırmızı alana girme. Eğilince daha zor görünürsün.");
            Stack<IEnumerator> st = new Stack<IEnumerator>(); st.Push(goal);
            while (st.Count > 0)
            {
                SneakCheck(); ShowGoal();
                if (!st.Peek().MoveNext()) { st.Pop(); continue; }
                if (st.Peek().Current is IEnumerator) { st.Push((IEnumerator)st.Peek().Current); continue; }
                yield return st.Peek().Current;
            }
            progress = "";
        }

        /// <summary>Sneaking inside a building: being seen costs the way, not the mission. The guard walks you back to the door and you try again.</summary>
        IEnumerator Quiet(Func<IEnumerator> goal, Vector3 back, float yaw, string scold)
        {
            G.TipOnce("storysneak", "Gardiyanların baktığı kırmızı alana girme. Eğilerek [CTRL] daha zor görünürsün.", "Gardiyanların baktığı kırmızı alana girme. Eğilince daha zor görünürsün.");
            while (true)
            {
                Stack<IEnumerator> st = new Stack<IEnumerator>(); st.Push(goal()); bool caught = false;
                while (st.Count > 0)
                {
                    float m = 0f; foreach (StoryWatcher w in watchers) if (w != null) m = Mathf.Max(m, w.Seen);
                    progress = m > 0.05f ? "<color=#FF7050>Fark ediliyorsun %" + Mathf.RoundToInt(m * 100f) + "</color>" : ""; ShowGoal(); if (m >= 1f && !auto) { caught = true; break; }
                    if (!st.Peek().MoveNext()) { st.Pop(); continue; }
                    if (st.Peek().Current is IEnumerator) { st.Push((IEnumerator)st.Peek().Current); continue; }
                    yield return st.Peek().Current;
                }
                progress = ""; if (!caught) yield break;
                foreach (Interactions.Spot s in spots) Interactions.Spots.Remove(s); spots.Clear(); HideGoal();
                yield return FadeOut(0.35f); Pl.Teleport(back, yaw); foreach (StoryWatcher w in watchers) if (w != null) w.Forget(); yield return 0.5f; FadeIn(); Subtitles.Say("Gardiyan", scold, CFoe, 5f);
            }
        }

        // ---------------------------------------------------------------- deliveries
        IEnumerator Deliver(List<Vector3> to, string text, string prompt, string[] thanks, float secs, int look)
        {
            List<StoryActor> who = new List<StoryActor>();
            for (int i = 0; i < to.Count; i++)
            {
                Vector3 p = Land(to[i], 3f); float yaw = (i * 83f) % 360f;
                StoryActor a = look == 1 ? (i % 2 == 0 ? Teyze("Teyze", p, yaw, i * 7 + 3) : Amca("Amca", p, yaw, i * 11 + 2)) : Person("Müşteri", p, yaw); who.Add(a); to[i] = p;
            }
            if (secs > 0f) Limit(secs);
            yield return UseAll(to, prompt, text, 0f, i => { who[i].Turn(At); who[i].Prop("paket").Play("wave"); if (!auto) Subtitles.Say(who[i].name, thanks[i % thanks.Length], CWarm, StoryLineSecs); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.5f); }, "TESLİMAT", 3.4f);
            NoLimit();
        }

        /// <summary>Points beside the streets, spread around a place.</summary>
        static List<Vector3> Around(Vector3 c, int n, float r0, float r1, int seed)
        {
            List<Vector3> o = new List<Vector3>(); System.Random rng = new System.Random(seed);
            for (int t = 0; t < 400 && o.Count < n; t++)
            {
                float a = (float)rng.NextDouble() * 6.283f, r = Mathf.Lerp(r0, r1, (float)rng.NextDouble()); Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), q;
                if (c.z < -3000f)
                {
                    if (!OrtakoyMap.I.TryPedSpawn(p, rng, out q)) continue;
                }
                else { Vector3 k; float y; if (!CityGenerator.KerbNear(p, out k, out y)) continue; q = k + (k - CenterOfRoad(k)).normalized * 2.4f; q = Land(q, 6f); if (q.y > 2.5f) continue; }
                bool far = FlatDist(q, c) > r0 * 0.6f && FlatDist(q, c) < r1 * 1.4f; foreach (Vector3 e in o) if (FlatDist(e, q) < (r1 - r0) * 0.35f + 12f) far = false;
                if (far) o.Add(q);
            }
            return o;
        }
        static Vector3 CenterOfRoad(Vector3 p) { int r, i; Vector3 pt, t; return CityGenerator.NearestRoadPoint(p, out r, out i, out pt, out t) ? pt : p - Vector3.forward; }

        // ---------------------------------------------------------------- small stage helpers
        /// <summary>Two people standing in front of each other at a place, the camera ready; the player first.</summary>
        void Meet(Vector3 at, float yaw, StoryActor other)
        {
            Me.At(Land(at, 3f), yaw); if (other != null) { other.At(Land(at + Fwd(yaw) * 1.7f, 3f), yaw + 180f); }
            Mate.At(Land(at - Right(yaw) * 1.3f + Fwd(yaw) * 0.1f, 3f), yaw + 18f);
        }
        void Wide(Vector3 at, float yaw, float dist = 5.5f, float high = 2.2f)
        {
            Vector3 c = at + Vector3.up * 1.1f;
            // parked cars do not stand in the middle of the stage
            foreach (Vehicle v in FindObjectsByType<Vehicle>())
            {
                if (v == null || v.def == null || v.def.boat || v == Pl.CurrentVehicle || FlatDist(v.transform.position, at) > 6.5f) continue;
                float ky; Vector3 k = Kerb(at + Right(yaw) * 17f, out ky); if (FlatDist(k, at) < 9f) k = Kerb(at - Right(yaw) * 19f, out ky);
                if (v.rb != null) { v.rb.position = k + Vector3.up * 0.4f; v.rb.linearVelocity = Vector3.zero; } v.transform.SetPositionAndRotation(k + Vector3.up * 0.4f, Quaternion.Euler(0f, ky, 0f));
            }
            StoryCam.Move(at - Fwd(yaw) * dist + Right(yaw) * 3.4f + Vector3.up * high, at - Fwd(yaw) * (dist - 1f) + Right(yaw) * 1.6f + Vector3.up * (high - 0.4f), () => c + Fwd(yaw) * 0.8f, 6f, 50f, 0.8f);
        }
        /// <summary>The nearest flat and empty place of that radius.</summary>
        static Vector3 Open(Vector3 near, float r)
        {
            Vector3 best = Land(near, 3f); float bestBad = 1e9f;
            for (int ring = 0; ring < 9; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 10); i++)
                {
                    Vector3 c = Land(near + Quaternion.Euler(0f, i * 36f + ring * 13f, 0f) * Vector3.forward * ring * 4f, 4f); float lo = c.y, hi = c.y, bad = ring * 0.04f;
                    for (int k = 0; k < 8; k++) { float y = Land(c + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * r * 0.85f, 4f).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    bad += Mathf.Max(0f, hi - lo - 0.12f) * 6f + Physics.OverlapCapsule(c + Vector3.up * (r + 0.5f), c + Vector3.up * (r + 2f), r, Solid, QueryTriggerInteraction.Ignore).Length;
                    if (bad < bestBad) { bestBad = bad; best = c; if (bad < 0.5f) return best; }
                }
            Debug.Log("[Story] open place " + best + " bad " + bestBad);
            return best;
        }
        IEnumerator Lines(params object[] l) { for (int i = 0; i + 1 < l.Length; i += 2) yield return Say((StoryActor)l[i], (string)l[i + 1]); }
        /// <summary>Puts the pair in front of Kaan's house (the usual start of a day).</summary>
        void AtHome() { Home.StoryExit(); Vector3 d = HomeDoor; float y = HomeYaw; Me.At(Land(d + Fwd(y) * 4.6f, 1.5f), y); Mate.At(Land(d + Fwd(y) * 4.2f + Right(y) * 1.6f, 1.5f), y); }
        Vehicle HomeCar(string id = "sedan") { float y; Vector3 k = Kerb(HomeDoor + Fwd(HomeYaw) * 6f, out y); return Car(id, k, y, new Color(0.12f, 0.2f, 0.32f)); }
    }
}
