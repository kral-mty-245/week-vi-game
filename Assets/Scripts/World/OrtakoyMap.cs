using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: Ortaköy, Mecidiye Mahallesi. Streets, building footprints, shop positions, parks and the shore come from
    /// OpenStreetMap ((c) OpenStreetMap contributors, ODbL), heights from open terrain tiles; both are baked into
    /// Resources/ortakoy_data.txt. This file loads them and builds the quarter far south of Los Angeles on first visit.
    /// </summary>
    public partial class OrtakoyMap : MonoBehaviour
    {
        public static OrtakoyMap I;
        public static readonly Vector3 Offset = new Vector3(0f, 0f, -6000f);
        public static bool GameMode;
        public static bool Starting;   // a new game that opens here: no waking up in the Los Angeles flat
        public static bool PlayerInside { get { return I != null && I.built && ShopPortals.StreetPlayerPos.z < -3000f; } }
        static readonly Vector2 SpawnXZ = new Vector2(404f, -383f);
        public static Vector3 SpawnPoint { get { return I == null ? Offset : I.Ground(SpawnXZ.x, SpawnXZ.y, 0.4f); } }
        const float SpawnYaw = 126f;

        class Road { public int kind; public float w; public bool bridge; public string name; public Vector2[] p; }
        class House { public int floors, kind, mask; public string name; public Vector2[] p; }
        class Spot { public ShopKind kind; public string name; public Vector2 p, n; public float w; public Color c; }

        bool built;
        float gx0, gz0, st; int nx, nz;
        float[] hgt; byte[] cls;
        readonly List<Road> roads = new List<Road>();
        readonly List<House> houses = new List<House>();
        readonly List<Spot> spots = new List<Spot>();
        Vector2[] trees = new Vector2[0], coast = new Vector2[0];
        readonly List<Vehicle> parked = new List<Vehicle>();
        Transform root, ferry;

        // ---------------------------------------------------------------- travel
        public static void Activate(bool toSpawn)
        {
            if (I == null) I = new GameObject("OrtakoyMap").AddComponent<OrtakoyMap>();
            GameMode = true;
            if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave();
            I.BuildNow();
            I.root.gameObject.SetActive(true);
            GameManager g = GameManager.I;
            if (g == null) return;
            Waypoint.Clear();
            if (g.City != null) g.City.RenderMapFor(new Vector2(Offset.x - 130f, Offset.z + 100f), 910f);
            if (toSpawn && g.Player != null)
            {
                g.Player.ForceExitVehicle();
                g.Player.Teleport(SpawnPoint, SpawnYaw);
                g.LastSafePosition = SpawnPoint;
                if (g.Player.Cam != null) g.Player.Cam.SnapBehind();
                g.Notify("Ortaköy  ·  Mecidiye Mahallesi", UITheme.Amber);
            }
            I.FillStreets();
        }

        public static void ToLosAngeles()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.City == null) return;
            GameMode = false;
            Waypoint.Clear();
            if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave();
            g.Player.ForceExitVehicle();
            g.Player.Teleport(g.City.SpawnPoint, 0f);
            g.LastSafePosition = g.City.SpawnPoint;
            g.City.RenderMapFor(CityGenerator.MapCenter, CityGenerator.MapHalfExtent);
            if (I != null && I.root != null) I.root.gameObject.SetActive(false);
            g.Notify("Los Angeles", UITheme.Cyan);
        }

        // ---------------------------------------------------------------- data
        static Vector2[] Pts(string s)
        {
            string[] a = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Vector2[] r = new Vector2[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                int c = a[i].IndexOf(',');
                r[i] = new Vector2(F(a[i].Substring(0, c)), F(a[i].Substring(c + 1)));
            }
            return r;
        }
        static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        void Load()
        {
            TextAsset ta = Resources.Load<TextAsset>("ortakoy_data");
            foreach (string line in ta.text.Split('\n'))
            {
                string[] p = line.TrimEnd('\r').Split('|');
                switch (p[0])
                {
                    case "G": gx0 = F(p[1]); gz0 = F(p[2]); st = F(p[3]); nx = int.Parse(p[4]); nz = int.Parse(p[5]); break;
                    case "H":
                        byte[] b = Convert.FromBase64String(p[1]);
                        hgt = new float[nx * nz];
                        for (int i = 0; i < hgt.Length; i++) hgt[i] = BitConverter.ToInt16(b, i * 2) * 0.01f;
                        break;
                    case "C": cls = Convert.FromBase64String(p[1]); break;
                    case "R": roads.Add(new Road { kind = int.Parse(p[1]), w = F(p[2]), bridge = p[3] == "1", name = p[4], p = Pts(p[5]) }); break;
                    case "B": houses.Add(new House { floors = int.Parse(p[1]), kind = int.Parse(p[2]), mask = int.Parse(p[3]), name = p[4], p = Pts(p[5]) }); break;
                    case "S":
                        Color c; ColorUtility.TryParseHtmlString("#" + p[8], out c);
                        spots.Add(new Spot { kind = (ShopKind)Enum.Parse(typeof(ShopKind), p[1]), name = p[2], p = new Vector2(F(p[3]), F(p[4])), n = new Vector2(F(p[5]), F(p[6])), w = F(p[7]), c = c });
                        break;
                    case "T": trees = Pts(p[1]); break;
                    case "Q": coast = Pts(p[1]); break;
                }
            }
            Resources.UnloadAsset(ta);
        }

        /// <summary>Height of the ground mesh (same triangles) in local coordinates.</summary>
        public float Height(float x, float z)
        {
            float fx = Mathf.Clamp((x - gx0) / st, 0f, nx - 1.001f), fz = Mathf.Clamp((z - gz0) / st, 0f, nz - 1.001f);
            int i = (int)fx, j = (int)fz; fx -= i; fz -= j;
            float a = hgt[j * nx + i], b = hgt[j * nx + i + 1], c = hgt[(j + 1) * nx + i], d = hgt[(j + 1) * nx + i + 1];
            return fx > fz ? a + fx * (b - a) + fz * (d - b) : a + fz * (c - a) + fx * (d - c);
        }
        /// <summary>Land height: the shore cells slope down under the quay, people never stand below it.</summary>
        float Land(float x, float z) { return Mathf.Max(1.3f, Height(x, z)); }
        Vector3 Ground(float x, float z, float up) { return Offset + new Vector3(x, Land(x, z) + up, z); }
        public float WorldHeight(Vector3 w) { return Land(w.x - Offset.x, w.z - Offset.z); }

        // ---------------------------------------------------------------- roads as a graph
        class Seg { public Vector2 a, b; public Road r; public int na, nb; }
        readonly List<Seg> segs = new List<Seg>();
        readonly Dictionary<long, List<Seg>> cells = new Dictionary<long, List<Seg>>();
        readonly List<Vector2> nodes = new List<Vector2>();
        readonly List<List<int>> links = new List<List<int>>();
        const float Cell = 24f;
        static long Key(int x, int z) { return ((long)x << 32) ^ (uint)z; }

        void Graph()
        {
            Dictionary<long, int> ids = new Dictionary<long, int>();
            Func<Vector2, int> node = v =>
            {
                long k = Key(Mathf.RoundToInt(v.x * 5f), Mathf.RoundToInt(v.y * 5f)); int id;
                if (!ids.TryGetValue(k, out id)) { id = nodes.Count; ids[k] = id; nodes.Add(v); links.Add(new List<int>()); }
                return id;
            };
            foreach (Road r in roads)
            {
                for (int i = 1; i < r.p.Length; i++)
                {
                    Seg s = new Seg { a = r.p[i - 1], b = r.p[i], r = r, na = -1, nb = -1 };
                    if (r.kind != 0)
                    {
                        s.na = node(s.a); s.nb = node(s.b);
                        links[s.na].Add(s.nb); links[s.nb].Add(s.na);
                    }
                    segs.Add(s);
                    int x0 = Mathf.FloorToInt((Mathf.Min(s.a.x, s.b.x) - 8f) / Cell), x1 = Mathf.FloorToInt((Mathf.Max(s.a.x, s.b.x) + 8f) / Cell);
                    int z0 = Mathf.FloorToInt((Mathf.Min(s.a.y, s.b.y) - 8f) / Cell), z1 = Mathf.FloorToInt((Mathf.Max(s.a.y, s.b.y) + 8f) / Cell);
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                    {
                        List<Seg> l; long k = Key(x, z);
                        if (!cells.TryGetValue(k, out l)) cells[k] = l = new List<Seg>();
                        l.Add(s);
                    }
                }
            }
        }

        static float Dist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a; float l = d.sqrMagnitude;
            return (p - a - d * (l > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l) : 0f)).magnitude;
        }
        bool OnRoad(Vector2 p, Road except, float pad)
        {
            List<Seg> l;
            if (!cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out l)) return false;
            foreach (Seg s in l) if (s.r != except && s.r.kind != 0 && s.r.kind < 4 && Dist(p, s.a, s.b) < s.r.w * 0.5f + pad) return true;
            return false;
        }
        static Vector2 Loc(Vector3 w) { return new Vector2(w.x - Offset.x, w.z - Offset.z); }

        int NearestNode(Vector2 p)
        {
            int best = -1; float bd = 1e9f;
            for (int i = 0; i < nodes.Count; i++) { float d = (nodes[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        public bool FindRoute(Vector3 from, Vector3 to, List<Vector3> outPts)
        {
            if (!built || nodes.Count == 0) return false;
            int a = NearestNode(Loc(from)), b = NearestNode(Loc(to));
            float[] d = new float[nodes.Count]; int[] prev = new int[nodes.Count];
            for (int i = 0; i < d.Length; i++) { d[i] = 1e9f; prev[i] = -1; }
            SortedSet<KeyValuePair<float, int>> open = new SortedSet<KeyValuePair<float, int>>(Comparer<KeyValuePair<float, int>>.Create((x, y) => x.Key != y.Key ? x.Key.CompareTo(y.Key) : x.Value.CompareTo(y.Value)));
            d[a] = 0f; open.Add(new KeyValuePair<float, int>(0f, a));
            while (open.Count > 0)
            {
                KeyValuePair<float, int> m = open.Min; open.Remove(m);
                if (m.Value == b) break;
                foreach (int n in links[m.Value])
                {
                    float nd = d[m.Value] + (nodes[n] - nodes[m.Value]).magnitude;
                    if (nd >= d[n]) continue;
                    if (d[n] < 1e8f) open.Remove(new KeyValuePair<float, int>(d[n], n));
                    d[n] = nd; prev[n] = m.Value; open.Add(new KeyValuePair<float, int>(nd, n));
                }
            }
            if (d[b] > 1e8f) return false;
            outPts.Clear();
            for (int i = b; i >= 0; i = prev[i]) outPts.Add(Ground(nodes[i].x, nodes[i].y, 0.3f));
            outPts.Reverse();
            outPts.Add(to);
            return true;
        }

        // ---------------------------------------------------------------- people
        Vector2 Walkway(Seg s, float t, System.Random rng)
        {
            Vector2 d = (s.b - s.a).normalized, n = new Vector2(d.y, -d.x) * (rng.NextDouble() < 0.5 ? -1f : 1f);
            float off = s.r.kind <= 2 ? s.r.w * 0.5f + 0.8f : s.r.w * 0.3f * (float)rng.NextDouble();
            return Vector2.Lerp(s.a, s.b, t) + n * off;
        }

        public bool TryPedSpawn(Vector3 around, System.Random rng, out Vector3 pos)
        {
            pos = around;
            Vector2 c = Loc(around);
            for (int t = 0; t < 60; t++)
            {
                Seg s = segs[rng.Next(segs.Count)];
                if (s.r.kind == 0 || s.r.kind == 5) continue;
                Vector2 p = Walkway(s, (float)rng.NextDouble(), rng);
                float d = (p - c).magnitude;
                if (d < 18f || d > 95f) continue;
                pos = Ground(p.x, p.y, 0.25f);
                return true;
            }
            return false;
        }

        public Vector3 PedTarget(Vector3 from, System.Random rng, float y)
        {
            Vector2 p = Loc(from); int n = NearestNode(p);
            if (n < 0 || links[n].Count == 0) return from;
            int m = (nodes[n] - p).magnitude > 5f ? n : links[n][rng.Next(links[n].Count)];
            Vector2 q = nodes[m] + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 3f;
            return Ground(q.x, q.y, 0.1f);
        }

        // ---------------------------------------------------------------- every frame
        float nameAt; string street = "";
        public static string StreetName { get { return I != null ? I.street : ""; } }
        readonly List<Vector3> stalls = new List<Vector3>();
        float ferryT, ate = -99f; bool prompted;
        static readonly Vector3 PierXZ = new Vector3(348f, 0f, -417f);

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            Vector3 w = g.Player.transform.position;
            if (!PlayerInside) return;
            if (ferry != null)
            {
                ferryT += Time.deltaTime;
                float m = Mathf.PingPong(ferryT * 5.5f, 1300f); bool back = Mathf.Repeat(ferryT * 5.5f, 2600f) > 1300f;
                Vector3 a = Offset + new Vector3(120f, 0f, -900f), dir = new Vector3(0.8f, 0f, 0.6f);
                ferry.position = a + dir * m + Vector3.up * (Mathf.Sin(ferryT * 0.8f) * 0.12f - 0.1f);
                ferry.rotation = Quaternion.LookRotation(back ? -dir : dir);
            }
            Glow(w);
            Vector2 p = Loc(w);
            if (Time.time > nameAt)
            {
                nameAt = Time.time + 0.5f;
                float bd = 30f; string n = "";
                List<Seg> l;
                if (cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out l))
                    foreach (Seg s in l) if (s.r.name != "") { float d = Dist(p, s.a, s.b); if (d < bd) { bd = d; n = s.r.name; } }
                street = n;
            }
            if (g.InVehicle || (InteriorManager.I != null && InteriorManager.I.Inside)) return;
            string prompt = null;
            if (g.Player.IsSwimming && NearQuay(p, 7f))
            {
                prompt = "[E]  Rıhtıma çık";
                if (GInput.GetKeyDown(KeyCode.E)) ClimbOut(g, p);
            }
            else if ((p - new Vector2(PierXZ.x, PierXZ.z)).sqrMagnitude < 12f && w.y < 5f)
            {
                prompt = "[E]  Vapura bin  ·  Los Angeles";
                if (GInput.GetKeyDown(KeyCode.E)) { ToLosAngeles(); g.Hud.SetPrompt(""); return; }
            }
            else foreach (Vector3 k in stalls)
            {
                if ((new Vector2(k.x, k.z) - p).sqrMagnitude > 6f) continue;
                prompt = "[E]  Kumpir ye  ·  $25";
                if (GInput.GetKeyDown(KeyCode.E) && Time.time - ate > 1f)
                {
                    ate = Time.time;
                    if (g.SpendMoney(25f)) { g.Health = Mathf.Min(100, g.Health + 35); g.Notify("Ortaköy kumpiri  ·  can +35", UITheme.Amber); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f); }
                    else g.Notify("Paran yetmiyor", UITheme.Pink);
                }
                break;
            }
            if (prompt != null && g.Hud != null) { g.Hud.SetPrompt(prompt); prompted = true; }
            else if (prompted && g.Hud != null) { g.Hud.SetPrompt(""); prompted = false; }
        }

        // a handful of real lights that sit in the street lamps nearest to the player at night
        readonly List<Vector3> lamps = new List<Vector3>();
        Light[] glow; float glowAt;
        void Glow(Vector3 w)
        {
            if (Time.time < glowAt) return;
            glowAt = Time.time + 0.4f;
            if (glow == null)
            {
                glow = new Light[GInput.Mobile ? 3 : 8];
                for (int i = 0; i < glow.Length; i++)
                {
                    GameObject g = new GameObject("LampGlow"); g.transform.SetParent(root, false);
                    glow[i] = g.AddComponent<Light>(); glow[i].type = LightType.Point; glow[i].range = 15f; glow[i].color = new Color(1f, 0.8f, 0.52f); glow[i].shadows = LightShadows.None;
                }
            }
            float n = MaterialLibrary.Night; Vector3 p = w - Offset;
            if (n > 0.2f) lamps.Sort((a, b) => (a - p).sqrMagnitude.CompareTo((b - p).sqrMagnitude));
            for (int i = 0; i < glow.Length; i++)
            {
                bool on = n > 0.2f && i < lamps.Count;
                if (glow[i].enabled != on) glow[i].enabled = on;
                if (on) { glow[i].transform.localPosition = lamps[i]; glow[i].intensity = 14f * n; }
            }
        }

        bool NearQuay(Vector2 p, float r)
        {
            for (int i = 1; i < coast.Length; i++) if (Dist(p, coast[i - 1], coast[i]) < r) return true;
            return false;
        }
        void ClimbOut(GameManager g, Vector2 p)
        {
            for (float r = 2f; r < 24f; r += 1.5f) for (int a = 0; a < 16; a++)
            {
                Vector2 q = p + new Vector2(Mathf.Cos(a * 0.3927f), Mathf.Sin(a * 0.3927f)) * r;
                RaycastHit hit;
                if (!Physics.Raycast(Offset + new Vector3(q.x, 3.5f, q.y), Vector3.down, out hit, 3.2f, ~(1 << 2), QueryTriggerInteraction.Ignore) || hit.point.y < 1.2f) continue;
                g.Player.Teleport(hit.point + Vector3.up * 0.15f, g.Player.transform.eulerAngles.y);
                return;
            }
        }

        /// <summary>A few real, drivable cars along the kerbs near the player's arrival point.</summary>
        void FillStreets()
        {
            parked.RemoveAll(v => v == null);
            if (parked.Count > 10) return;
            System.Random rng = new System.Random(41);
            string[] ids = { "sedan", "suv", "sedan", "pickup", "sport", "sedan" };
            int max = GInput.Mobile ? 12 : 28;
            List<Vector2> used = new List<Vector2>();
            foreach (Vehicle v in parked) used.Add(Loc(v.transform.position));
            for (int t = 0; t < 900 && parked.Count < max; t++)
            {
                Seg s = segs[rng.Next(segs.Count)];
                if (s.r.kind < 1 || s.r.kind > 2 || s.r.bridge || s.r.w < 5f) continue;
                Vector2 d = s.b - s.a; float len = d.magnitude;
                if (len < 10f) continue;
                d /= len;
                Vector2 p = Vector2.Lerp(s.a, s.b, 0.3f + 0.4f * (float)rng.NextDouble()) + new Vector2(d.y, -d.x) * (s.r.w * 0.5f - 1f);
                if ((p - SpawnXZ).magnitude > 480f || used.Exists(u => (u - p).sqrMagnitude < 80f) || OnRoad(p, s.r, 1f)) continue;
                used.Add(p);
                Vehicle car = VehicleFactory.Spawn(ids[rng.Next(ids.Length)], Ground(p.x, p.y, 0.6f), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, true, false);
                if (car != null) parked.Add(car);
            }
            Debug.Log("[Ortakoy] parked cars=" + parked.Count + " first=" + (parked.Count > 0 ? (parked[0].transform.position - Offset).ToString() : "-"));
        }
    }
}
