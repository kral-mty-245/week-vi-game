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
        Transform root;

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
            g.Player.ForceExitVehicle();
            Leave();
            g.Player.Teleport(g.City.SpawnPoint, 0f);
            g.LastSafePosition = g.City.SpawnPoint;
            g.Notify("Los Angeles", UITheme.Cyan);
        }

        /// <summary>Switches the maps back to Los Angeles; the caller moves the player.</summary>
        public static void Leave()
        {
            GameManager g = GameManager.I;
            GameMode = false;
            Waypoint.Clear();
            if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave();
            if (g != null && g.City != null) g.City.RenderMapFor(CityGenerator.MapCenter, CityGenerator.MapHalfExtent);
            if (I != null && I.root != null) I.root.gameObject.SetActive(false);
        }

        /// <summary>Character switch: make sure the city around this point is the one that is switched on.</summary>
        public static void Follow(Vector3 p)
        {
            bool there = p.z < -3000f;
            if (there && !(GameMode && I != null && I.built && I.root.gameObject.activeSelf)) Activate(false);
            else if (!there && GameMode) Leave();
        }

        public void WorldEdges(out float x0, out float x1, out float z0, out float z1)
        {
            x0 = Offset.x + gx0 + 4f; x1 = Offset.x + gx0 + (nx - 1) * st - 4f; z0 = Offset.z + gz0 - 60f; z1 = Offset.z + gz0 + (nz - 1) * st - 4f;
        }

        /// <summary>The real shops of the quarter, in the order of the map data.</summary>
        public readonly List<ShopInstance> shops = new List<ShopInstance>();
        public ShopInstance ShopAt(Vector3 door)
        {
            ShopInstance best = null; float bd = 16f;
            foreach (ShopInstance s in shops) { float d = (s.entrance - door).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }

        public void PitchFrame(out Vector3 c, out Vector3 u, out Vector3 v) { c = Offset + V(PitchC, Land(PitchC.x, PitchC.y) + 0.11f); u = V(PitchU, 0f); v = V(PitchV, 0f); }
        public Vector3 PitchMiddle { get { return Offset + V(PitchC, Land(PitchC.x, PitchC.y)); } }

        // the invisible walls at the edge would stop the ferry's passengers
        readonly List<Collider> edges = new List<Collider>();
        public void OpenSea(bool open) { foreach (Collider c in edges) if (c != null) c.enabled = !open; }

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
            Read("ortakoy_data"); Read("ortakoy_north"); Read("ortakoy_park");
            SchoolPlots();
            // trees never stand in a house or on a street of the added northern part
            trees = Array.FindAll(trees, t => !houses.Exists(h => (h.p[0] - t).sqrMagnitude < 2500f && (Inside(t, h.p) || EdgeDist(t, h.p) < 1.2f)) && !Inside(t, GopYard) && !Inside(t, ReisYard));
        }

        void Read(string file)
        {
            TextAsset ta = Resources.Load<TextAsset>(file);
            if (ta == null) { Debug.LogWarning("[Ortakoy] missing " + file); return; }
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
                    case "V": greens.Add(new KeyValuePair<string, Vector2[]>(p[1], Open(Pts(p[2])))); break;
                    case "W": ponds.Add(Open(Pts(p[2]))); break;
                    case "Y": plays.Add(new Vector3(F(p[1]), F(p[2]), F(p[3]))); break;
                    case "Z": yildiz.Add(Open(Pts(p[1]))); break;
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
        // Pavements run beside the carriageways (kind 1 and 2); on pedestrian streets, park paths and stairs people use the full width.
        static bool Carriageway(Road r) { return r.kind == 1 || r.kind == 2 || (r.kind == 0 && !r.bridge); }
        bool OnCarriageway(Vector2 p, float pad)
        {
            List<Seg> l;
            if (!cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out l)) return false;
            foreach (Seg s in l) if (Carriageway(s.r) && Dist(p, s.a, s.b) < s.r.w * 0.5f + pad) return true;
            return false;
        }

        /// <summary>QA: 0 pavement or square, 1 on a carriageway, 2 inside a house.</summary>
        public int QaWhere(Vector3 w) { Vector2 p = Loc(w); return InHouse(p) ? 2 : OnCarriageway(p, -0.3f) ? 1 : 0; }

        Vector2 Walkway(Seg s, float t, System.Random rng)
        {
            Vector2 d = (s.b - s.a).normalized, n = new Vector2(d.y, -d.x) * (rng.NextDouble() < 0.5 ? -1f : 1f);
            float off = s.r.kind <= 2 ? s.r.w * 0.5f + 0.7f + 0.6f * (float)rng.NextDouble() : s.r.w * 0.36f * (float)rng.NextDouble();
            return Vector2.Lerp(s.a, s.b, t) + n * off;
        }

        // buildings in grid cells: nobody is sent through a house
        Dictionary<long, List<Vector2[]>> blocked;
        bool InHouse(Vector2 p)
        {
            if (blocked == null)
            {
                blocked = new Dictionary<long, List<Vector2[]>>();
                foreach (House h in houses)
                {
                    Vector2 lo = h.p[0], hi = h.p[0]; foreach (Vector2 q in h.p) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                    for (int x = Mathf.FloorToInt(lo.x / Cell); x <= Mathf.FloorToInt(hi.x / Cell); x++) for (int z = Mathf.FloorToInt(lo.y / Cell); z <= Mathf.FloorToInt(hi.y / Cell); z++)
                    {
                        List<Vector2[]> l; if (!blocked.TryGetValue(Key(x, z), out l)) blocked[Key(x, z)] = l = new List<Vector2[]>(); l.Add(h.p);
                    }
                }
            }
            List<Vector2[]> b;
            if (blocked.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out b)) foreach (Vector2[] q in b) if (Inside(p, q)) return true;
            foreach (Vector2[] q in ponds) if (Inside(p, q)) return true;
            return false;
        }

        public bool TryPedSpawn(Vector3 around, System.Random rng, out Vector3 pos)
        {
            pos = around;
            Vector2 c = Loc(around);
            for (int t = 0; t < 90; t++)
            {
                Seg s = segs[rng.Next(segs.Count)];
                if (s.r.kind == 0 || s.r.kind == 5) continue;
                Vector2 p = Walkway(s, (float)rng.NextDouble(), rng);
                float d = (p - c).magnitude;
                if (d < 18f || d > 95f || OnCarriageway(p, 0.3f) || InHouse(p)) continue;
                pos = Ground(p.x, p.y, 0.25f);
                return true;
            }
            return false;
        }

        /// <summary>The next point of a stroll: along the pavement, straight on if possible; a carriageway is only crossed now and then at a corner.</summary>
        public Vector3 PedTarget(Vector3 from, System.Random rng, Vector3 facing)
        {
            Vector2 p = Loc(from), f = new Vector2(facing.x, facing.z).normalized;
            bool lost = OnCarriageway(p, 0f), cross = rng.NextDouble() < 0.12;
            Vector2 best = p; float score = 1e9f;
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.y / Cell);
            for (int t = 0; t < 26; t++)
            {
                List<Seg> l;
                if (!cells.TryGetValue(Key(cx + rng.Next(-1, 2), cz + rng.Next(-1, 2)), out l)) continue;
                Seg s = l[rng.Next(l.Count)];
                if (s.r.kind == 0) continue;
                Vector2 q = Walkway(s, (float)rng.NextDouble(), rng), d = q - p; float len = d.magnitude;
                if (len < (lost ? 0.5f : 5f) || len > 34f || OnCarriageway(q, 0.3f) || InHouse(q)) continue;
                int road = 0; bool wall = false; int n = Mathf.CeilToInt(len);
                for (int i = 1; i < n && !wall; i++) { Vector2 m = p + d * (i / (float)n); if (OnCarriageway(m, 0f)) road++; wall = InHouse(m); }
                if (wall) continue;
                float sc = lost ? len + road * 3f : road * (cross && road < 10 ? 0.4f : 12f) + (1f - Vector2.Dot(d / len, f)) * 6f + (float)rng.NextDouble() * 4f;
                if (sc < score) { score = sc; best = q; }
            }
            // boxed in: stay here for a moment instead of cutting across the street
            if (score > 60f && !lost) return from;
            return Ground(best.x, best.y, 0.1f);
        }

        // ---------------------------------------------------------------- every frame
        float nameAt; string street = "";
        public static string StreetName { get { return I != null ? I.street : ""; } }
        readonly List<Vector3> stalls = new List<Vector3>();
        float ate = -99f; bool prompted;

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            Vector3 w = g.Player.transform.position;
            if (!PlayerInside) return;
            Glow(w); DuckTick(w);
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
            if (prompt == null && StreetFootball.I != null) prompt = StreetFootball.I.Tick(w);
            if (prompt == null && Neighbours.I != null) prompt = Neighbours.I.Tick(w);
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
