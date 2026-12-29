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
        /// <summary>Trailer shoot: a place in map coordinates, the airport door and the beginning of the bridge.</summary>
        public static Vector3 At(float x, float z) { return I == null ? Offset : I.Ground(x, z, 0.4f); }
        public static Vector3 AirportDoor(out float yaw) { yaw = Mathf.Atan2(BrD.x, BrD.z) * Mathf.Rad2Deg; return Offset + FP(1176f, 0f, Plain + 0.8f); }
        public bool BridgeStart(out Vector3 p, out float yaw)
        {
            p = Offset; yaw = 0f; Deck d = decks.Find(q => q.kind == 'M'); if (d == null) return false;
            int b = 1; float bd = 1e9f; for (int i = 1; i < d.p.Length - 3; i++) { float k = (d.p[i] - BrA).sqrMagnitude; if (k < bd) { bd = k; b = i; } }
            Vector3 t = d.p[b + 2] - d.p[b]; p = Offset + d.p[b]; yaw = Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; return true;
        }
        public static Vector3 SpawnPoint { get { return I == null ? Offset : I.Ground(SpawnXZ.x, SpawnXZ.y, 0.4f); } }
        public const float SpawnYaw = 126f;

        class Road { public int kind; public float w; public bool bridge, hidden; public string name; public Vector2[] p; }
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
            if (StoryMode.On) I.StoryHouse();
            GameManager g = GameManager.I;
            if (g == null) return;
            Waypoint.Clear();
            I.mapFar = false; if (g.City != null) { if (!g.City.HasPicture(CityMap, CityHalf)) I.CullAll(true); g.City.RenderMapFor(CityMap, CityHalf); } I.CullNow(SpawnPoint);
            if (toSpawn && g.Player != null)
            {
                g.Player.ForceExitVehicle();
                g.Player.Teleport(SpawnPoint, SpawnYaw);
                g.LastSafePosition = SpawnPoint;
                if (g.Player.Cam != null) g.Player.Cam.SnapBehind();
                g.Notify("Ortaköy  ·  Mecidiye Mahallesi", UITheme.Amber);
            }
            I.FillStreets();
            if (g.City != null && !g.OnlineMode && !StoryMode.On) g.City.ShowCity(false);
        }

        public static void ToLosAngeles()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.City == null) return;
            if (NomiCity.On) { g.Notify("NOMI City'den Los Angeles'a ana menüden geçebilirsin.", UITheme.Muted); return; }
            if (!g.City.Built) { ViceCityBootstrap.I.BringLosAngeles(ToLosAngeles); return; }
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
            if (g != null && g.City != null) g.City.ShowCity(true);
            if (I != null) I.CarsOff(); if (I != null && I.root != null) I.root.gameObject.SetActive(false);
        }

        /// <summary>Character switch: make sure the city around this point is the one that is switched on.</summary>
        public static void Follow(Vector3 p)
        {
            bool there = p.z < -3000f;
            if (!there && GameManager.I != null && GameManager.I.City != null && !GameManager.I.City.Built) return;   // no Los Angeles in this game
            if (there && !(GameMode && I != null && I.built && I.root.gameObject.activeSelf)) Activate(false);
            else if (!there && GameMode) Leave();
        }

        public void WorldEdges(out float x0, out float x1, out float z0, out float z1)
        {
            x0 = Offset.x + gx0 + 4f; x1 = Offset.x + 5000f; z0 = Offset.z - 5600f; z1 = Offset.z + gz0 + (nz - 1) * st - 4f;
        }

        /// <summary>The real shops of the quarter, in the order of the map data.</summary>
        public readonly List<ShopInstance> shops = new List<ShopInstance>();
        /// <summary>What the map shows in Ortaköy: every shop, the mosques and the parks.</summary>
        public const ShopKind MosqueKind = (ShopKind)1000, ParkKind = (ShopKind)1001;
        List<ShopInstance> places;
        public List<ShopInstance> MapPlaces
        {
            get
            {
                if (places != null && places.Count > 0) return places;
                places = new List<ShopInstance>(shops);
                foreach (ShopInstance s in places) s.landmark = s.kind == ShopKind.School || s.name == "MMM Migros" || s.name == "A101" || s.name == "ŞOK" || s.name == "BİM";
                Place(MosqueKind, "Büyük Mecidiye Camii", new Vector2(420f, -378f)); Place(MosqueKind, TesrifatciName, MosqueDoor);
                foreach (House h in houses) if (h.kind == 2 && h.name.Contains("Cami") && h.name != TesrifatciName) Place(MosqueKind, h.name, Centre(h.p));
                Place(ShopKind.Airport, "İstanbul Havalimanı", F2(1188f, 0f)); Place(ShopKind.Airport, "15 Temmuz Köprüsü · rampa", new Vector2(-1081f, -39f));
                Place(ParkKind, "Fındık Fatma Parkı", new Vector2(54f, 90f)); Place(ParkKind, "Yıldız Parkı", new Vector2(-202f, -163f));
                return places;
            }
        }
        void Place(ShopKind k, string n, Vector2 p) { Vector3 w = Ground(p.x, p.y, 0f); places.Add(new ShopInstance { kind = k, name = n, zone = "Ortaköy", center = w, entrance = w, landmark = true }); }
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

        bool storyHouse;
        /// <summary>6.0: the house door of Kaan and NOMI near the square (the story lives there; Ortaköy had no home before).</summary>
        public void StoryHouse()
        {
            if (storyHouse || HomeManager.I == null) return;
            storyHouse = true;
            Vector2 want = new Vector2(372f, -322f), bp = want, bn = Vector2.up; float best = 1e9f;
            foreach (House h in houses)
            {
                if (h.kind == 2) continue;
                for (int i = 0; i < h.p.Length; i++)
                {
                    Vector2 a = h.p[i], b = h.p[(i + 1) % h.p.Length], m = (a + b) * 0.5f, d = b - a; float len = d.magnitude;
                    if (len < 5f || (m - want).sqrMagnitude > 90f * 90f) continue;
                    d /= len; Vector2 n = new Vector2(d.y, -d.x);
                    if (InHouse(m + n * 0.6f)) n = -n;
                    if (InHouse(m + n * 0.6f) || InHouse(m + n * 2.2f) || InHouse(m + n * 4f) || OnCarriageway(m + n * 1.4f, 0.2f) || Mathf.Abs(Land(m.x, m.y) - Land(m.x + n.x * 3f, m.y + n.y * 3f)) > 0.5f) continue;
                    float s = (m - want).magnitude; bool shop = false;
                    foreach (ShopInstance q in shops) if (((Vector2)Loc(q.entrance) - m).magnitude < 6.5f) shop = true;
                    if (!shop && s < best) { best = s; bp = m; bn = n; }
                }
            }
            if (best > 1e8f) { Debug.LogWarning("[Ortakoy] no story house"); return; }
            Vector3 at = Ground(bp.x + bn.x, bp.y + bn.y, 0.12f) - new Vector3(bn.x, 0f, bn.y), o = new Vector3(bn.x, 0f, bn.y);
            GameObject g = new GameObject("StoryHouse"); g.transform.SetParent(root, false); g.transform.position = at; Transform t = g.transform;
            Material wood = MaterialLibrary.Cloth(new Color(0.16f, 0.36f, 0.42f)), frame = MaterialLibrary.Cloth(new Color(0.93f, 0.9f, 0.84f)), brass = MaterialLibrary.Cloth(new Color(0.85f, 0.65f, 0.25f)), dark = MaterialLibrary.Cloth(new Color(0.1f, 0.24f, 0.28f));
            MeshFactory.Box(t, "Frame", new Vector3(0f, 1.25f, 0.04f), new Vector3(1.7f, 2.6f, 0.16f), frame); MeshFactory.Box(t, "Door", new Vector3(0f, 1.15f, 0.12f), new Vector3(1.3f, 2.3f, 0.1f), wood);
            for (int i = 0; i < 4; i++) MeshFactory.Box(t, "Panel", new Vector3(i % 2 == 0 ? -0.32f : 0.32f, i < 2 ? 0.6f : 1.65f, 0.18f), new Vector3(0.46f, 0.8f, 0.03f), dark);
            MeshFactory.Box(t, "Knob", new Vector3(0.52f, 1.1f, 0.2f), new Vector3(0.07f, 0.16f, 0.07f), brass); MeshFactory.Box(t, "Step", new Vector3(0f, 0.02f, 0.5f), new Vector3(1.9f, 0.14f, 0.8f), MaterialLibrary.Concrete, true);
            MeshFactory.Box(t, "Awning", new Vector3(0f, 2.72f, 0.45f), new Vector3(2f, 0.08f, 0.9f), wood);
            for (int s = -1; s <= 1; s += 2) { MeshFactory.Box(t, "Pot", new Vector3(s * 1.15f, 0.22f, 0.4f), new Vector3(0.36f, 0.36f, 0.36f), MaterialLibrary.Cloth(new Color(0.7f, 0.36f, 0.22f))); MeshFactory.Box(t, "Plant", new Vector3(s * 1.15f, 0.6f, 0.4f), new Vector3(0.42f, 0.5f, 0.42f), MaterialLibrary.Cloth(new Color(0.2f, 0.5f, 0.22f))); MeshFactory.Box(t, "Bloom", new Vector3(s * 1.15f, 0.88f, 0.42f), new Vector3(0.3f, 0.12f, 0.3f), MaterialLibrary.Cloth(new Color(0.95f, 0.35f, 0.45f))); }
            t.rotation = Quaternion.LookRotation(o);
            HomeManager.I.SetAltEntrance(at + o * 0.9f, o);
            Debug.Log("[Ortakoy] story house at " + (at - Offset));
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

        readonly List<Vector2> gone = new List<Vector2>();   // houses that stood in the middle of a street
        void Load()
        {
            Read("ortakoy_data"); Read("ortakoy_north"); Read("ortakoy_park"); Read("ortakoy_fill"); Read("ortakoy_wide"); PrepareDecks();
            houses.RemoveAll(h => gone.Exists(g => (g - h.p[0]).sqrMagnitude < 0.01f));
            FreeStreets();
            SchoolPlots();
            // trees never stand in a house or on a street of the added northern part
            int hn = houses.Count; houses.RemoveAll(h => HouseOnDeck(h.p)); Debug.Log("[Ortakoy] houses on the motorway removed " + (hn - houses.Count));
            trees = Array.FindAll(trees, t => !DeckHere(t, 2.2f, 9f) && !houses.Exists(h => (h.p[0] - t).sqrMagnitude < 2500f && (Inside(t, h.p) || EdgeDist(t, h.p) < 1.2f)) && !Inside(t, GopYard) && !Inside(t, ReisYard));
        }

        static float Area(List<Vector2> p) { float s = 0f; for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; s += a.x * b.y - b.x * a.y; } return Mathf.Abs(s) * 0.5f; }

        /// <summary>House corners that stick out into a carriageway are cut back to its edge; shop fronts move back with their wall.</summary>
        void FreeStreets()
        {
            int cut = 0, dropped = 0;
            for (int hi = houses.Count - 1; hi >= 0; hi--)
            {
                House h = houses[hi]; if (h.kind == 1 || h.kind == 4 || h.name == TesrifatciName) continue;
                Vector2 lo = h.p[0], up = h.p[0]; foreach (Vector2 q in h.p) { lo = Vector2.Min(lo, q); up = Vector2.Max(up, q); }
                List<Vector2> poly = new List<Vector2>(h.p); List<bool> face = new List<bool>(); for (int i = 0; i < h.p.Length; i++) face.Add((h.mask & (1 << Mathf.Min(i, 30))) != 0);
                float full = Area(poly); bool changed = false;
                foreach (Road r in roads)
                {
                    if (r.kind < 1 || r.kind > 3 || r.w < 3f || r.bridge) continue;
                    float w = r.w * 0.5f + 0.3f;
                    for (int s = 1; s < r.p.Length; s++)
                    {
                        Vector2 a = r.p[s - 1], b = r.p[s]; if (Mathf.Max(a.x, b.x) + w < lo.x || Mathf.Min(a.x, b.x) - w > up.x || Mathf.Max(a.y, b.y) + w < lo.y || Mathf.Min(a.y, b.y) - w > up.y) continue;
                        float len = (b - a).magnitude; if (len < 0.5f) continue;
                        Vector2 d = (b - a) / len, n = new Vector2(-d.y, d.x); bool hit = false;
                        for (int t = Mathf.CeilToInt(len / 0.5f); t >= 0 && !hit; t--) { Vector2 m = a + d * Mathf.Min(len, t * 0.5f); Vector2[] now = poly.ToArray(); hit = Inside(m, now) || Inside(m + n * (w - 0.1f), now) || Inside(m - n * (w - 0.1f), now); }
                        if (!hit) continue;
                        // keep the bigger side of the street
                        List<bool> f0, f1; List<Vector2> p0 = Keep(poly, face, a + n * w, n, out f0), p1 = Keep(poly, face, a - n * w, -n, out f1);
                        bool first = (p0.Count > 2 ? Area(p0) : 0f) >= (p1.Count > 2 ? Area(p1) : 0f); poly = first ? p0 : p1; face = first ? f0 : f1; changed = true;
                        if (poly.Count < 3) break;
                    }
                    if (poly.Count < 3) break;
                }
                // at bends and crossings the corner of the house is bevelled, so a car can take the turn
                if (poly.Count > 2) foreach (Road r in roads)
                {
                    if (r.kind < 1 || r.kind > 3 || r.w < 4f || r.bridge) continue; float R = r.w * 0.707f + 1.5f;
                    foreach (Vector2 m in r.p)
                    {
                        if (m.x + R < lo.x || m.x - R > up.x || m.y + R < lo.y || m.y - R > up.y) continue;
                        int v = -1; float vd = R; for (int i = 0; i < poly.Count; i++) { float e = (poly[i] - m).magnitude; if (e < vd) { vd = e; v = i; } }
                        if (v < 0 || vd < 0.5f || EdgeDist(m, poly.ToArray()) < vd - 0.05f) continue;
                        Vector2 n = (poly[v] - m) / vd; List<bool> fc; List<Vector2> np = Keep(poly, face, m + n * R, n, out fc);
                        if (np.Count > 2 && Area(poly) - Area(np) < 7f) { poly = np; face = fc; changed = true; }
                    }
                }
                if (!changed) continue;
                if (poly.Count < 3 || Area(poly) < 24f || (Area(poly) < full * 0.3f && h.name == "")) { if (h.name == "") { houses.RemoveAt(hi); dropped++; } continue; }
                cut++; Vector2[] old = h.p; h.p = poly.ToArray(); h.mask = 0; for (int i = 0; i < face.Count; i++) if (face[i]) h.mask |= 1 << Mathf.Min(i, 30);
                foreach (Spot sp in spots)
                {
                    if (sp.p.x < lo.x - 1f || sp.p.x > up.x + 1f || sp.p.y < lo.y - 1f || sp.p.y > up.y + 1f || EdgeDist(sp.p, old) > 1f || EdgeDist(sp.p, h.p) < 0.25f) continue;
                    float best = 1e9f; Vector2 np = sp.p, nn = sp.n;
                    for (int i = 0; i < h.p.Length; i++)
                    {
                        Vector2 a = h.p[i], b = h.p[(i + 1) % h.p.Length]; float len = (b - a).magnitude; if (len < sp.w + 0.4f) continue;
                        Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); if (Vector2.Dot(o, sp.n) < 0.6f) continue;
                        Vector2 q = a + d * Mathf.Clamp(Vector2.Dot(sp.p - a, d), sp.w * 0.5f + 0.2f, len - sp.w * 0.5f - 0.2f); float e = (q - sp.p).sqrMagnitude; if (e < best) { best = e; np = q; nn = o; }
                    }
                    if (best < 1e8f) { sp.p = np; sp.n = nn; } else Debug.Log("[Ortakoy] shop without a wall: " + sp.name);
                }
            }
            Debug.Log("[Ortakoy] houses cut back=" + cut + " removed=" + dropped);
        }
        /// <summary>The part of a polygon on the n side of the line through o; the new edge counts as a street front.</summary>
        static List<Vector2> Keep(List<Vector2> p, List<bool> f, Vector2 o, Vector2 n, out List<bool> face)
        {
            List<Vector2> r = new List<Vector2>(); face = new List<bool>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count]; float da = Vector2.Dot(a - o, n), db = Vector2.Dot(b - o, n);
                if (da >= 0f) { r.Add(a); face.Add(f[i]); if (db < 0f) { r.Add(a + (b - a) * (da / (da - db))); face.Add(true); } }
                else if (db >= 0f) { r.Add(a + (b - a) * (da / (da - db))); face.Add(f[i]); }
            }
            for (int i = r.Count - 1; i >= 0 && r.Count > 3; i--) if ((r[i] - r[(i + 1) % r.Count]).sqrMagnitude < 0.01f) { r.RemoveAt(i); face.RemoveAt(i); }
            return r;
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
                    case "X": gone.AddRange(Pts(p[1])); break;
                    case "T": { Vector2[] more = Pts(p[1]); int n0 = trees.Length; Array.Resize(ref trees, n0 + more.Length); more.CopyTo(trees, n0); break; }
                    case "D": ReadDeck(p); break;
                    case "N": { Vector2[] q = Pts(p[1]); for (int i = 1; i < q.Length; i++) oneway.Add(new KeyValuePair<Vector2, Vector2>(q[i - 1], q[i])); break; }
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
        float Land(float x, float z) { return Far(x, z) ? FarH(FS(x, z), FT(x, z)) : Mathf.Max(1.3f, Height(x, z)); }
        /// <summary>Is there land under this point, and how high? The sea between the shores is none.</summary>
        public bool Dry(Vector3 w, out float top)
        {
            float x = w.x - Offset.x, z = w.z - Offset.z; top = 0f;
            if (Far(x, z)) { top = FarH(FS(x, z), FT(x, z)); return top > 1f; }
            if (x < gx0 || z < gz0 || x > gx0 + (nx - 1) * st || z > gz0 + (nz - 1) * st) return false;
            float h = Height(x, z); top = Mathf.Max(1.3f, h); return h > 1f;
        }
        Vector3 Ground(float x, float z, float up) { return Offset + new Vector3(x, Land(x, z) + up, z); }
        public float WorldHeight(Vector3 w) { return Land(w.x - Offset.x, w.z - Offset.z); }

        // ---------------------------------------------------------------- roads as a graph
        class Seg { public Vector2 a, b; public Road r; public int na, nb, one; }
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
            // a street that ends in the side of another one joins it there
            foreach (Road r in roads) if (r.kind != 0) for (int e = 0; e < 2; e++)
            {
                Vector2 q = e == 0 ? r.p[0] : r.p[r.p.Length - 1]; int me = node(q); List<Seg> l;
                if (links[me].Count != 1 || !cells.TryGetValue(Key(Mathf.FloorToInt(q.x / Cell), Mathf.FloorToInt(q.y / Cell)), out l)) continue;
                Seg best = null; float bd = 5f;
                foreach (Seg s in l) if (s.r != r && s.na >= 0) { float d = Dist(q, s.a, s.b); if (d < bd) { bd = d; best = s; } }
                if (best == null) { Vector2 b = e == 0 ? r.p[1] : r.p[r.p.Length - 2]; ends.Add(new KeyValuePair<Vector2, Vector2>(q, (q - b).normalized * r.w)); continue; }
                foreach (int o in new[] { best.na, best.nb }) if (o != me && !links[me].Contains(o)) { links[me].Add(o); links[o].Add(me); }
            }
        }
        readonly List<KeyValuePair<Vector2, Vector2>> ends = new List<KeyValuePair<Vector2, Vector2>>();   // where a street stops: the place, the direction times its width

        static float Dist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a; float l = d.sqrMagnitude;
            return (p - a - d * (l > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, d) / l) : 0f)).magnitude;
        }
        public static bool OnStreet(Vector3 w, float pad) { return I != null && I.OnRoad(Loc(w), null, pad); }
        bool OnRoad(Vector2 p, Road except, float pad)
        {
            List<Seg> l;
            if (!cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out l)) return false;
            foreach (Seg s in l) if (s.r != except && s.r.kind != 0 && s.r.kind < 4 && Dist(p, s.a, s.b) < s.r.w * 0.5f + pad) return true;
            return false;
        }
        static Vector2 Loc(Vector3 w) { return new Vector2(w.x - Offset.x, w.z - Offset.z); }

        int NearestNode(Vector2 p, float y)
        {
            int best = -1; float bd = 1e9f;
            for (int i = 0; i < nodes.Count; i++) { float d = (nodes[i] - p).sqrMagnitude; float ny; if (nodeY.TryGetValue(i, out ny)) { if (Mathf.Abs(ny - y) > 4f) continue; } else if (y > Land(p.x, p.y) + 9f) d += 250000f; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        public bool FindRoute(Vector3 from, Vector3 to, List<Vector3> outPts)
        {
            if (!built || nodes.Count == 0) return false;
            int a = NearestNode(Loc(from), from.y), b = NearestNode(Loc(to), to.y);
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
            for (int i = b; i >= 0; i = prev[i]) { float ny; outPts.Add(nodeY.TryGetValue(i, out ny) ? Offset + new Vector3(nodes[i].x, ny + 0.3f, nodes[i].y) : Ground(nodes[i].x, nodes[i].y, 0.3f)); }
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

        /// <summary>7.7: the side of the street nearest to a world point (forCar: parked at the kerb, otherwise on the pavement).</summary>
        public bool StreetSide(Vector3 near, bool forCar, out Vector3 pos, out float yaw)
        {
            pos = near; yaw = 0f; Vector2 c = Loc(near); float best = 1e9f; Seg to = null; Vector2 at = c;
            foreach (Seg s in segs)
            {
                if (s.r.bridge || s.r.hidden || !(s.r.kind == 1 || s.r.kind == 2 && s.r.w > 5f)) continue;
                Vector2 d = s.b - s.a; float l = d.sqrMagnitude; if (l < 16f) continue; Vector2 q = s.a + d * Mathf.Clamp(Vector2.Dot(c - s.a, d) / l, 0.1f, 0.9f); float m = (q - c).sqrMagnitude; if (m < best) { best = m; to = s; at = q; }
            }
            if (to == null) return false; Vector2 f = (to.b - to.a).normalized, n = new Vector2(f.y, -f.x); if (Vector2.Dot(c - at, n) < 0f) { n = -n; f = -f; }
            at += n * (forCar ? Mathf.Max(0.6f, to.r.w * 0.5f - 1.2f) : to.r.w * 0.5f + 0.9f); if (InHouse(at)) return false; pos = Ground(at.x, at.y, 0.25f); yaw = Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg; return true;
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

        /// <summary>QA: everything solid that a car could run into on a carriageway.</summary>
        public void ScanRoads()
        {
            Dictionary<string, int> sum = new Dictionary<string, int>(); Collider[] buf = new Collider[32]; HashSet<string> told = new HashSet<string>(); int n = 0, bad = 0;
            foreach (Seg s in segs)
            {
                if (s.r.kind < 1 || s.r.kind > 3 || s.r.w < 3f) continue;
                Vector2 d = (s.b - s.a).normalized, o = new Vector2(d.y, -d.x); float len = (s.b - s.a).magnitude;
                for (float t = 1.5f; t < len; t += 3f) for (int q = -1; q <= 1; q += 2)
                {
                    if (s.r.w < 5f && q > 0) continue;
                    Vector2 p = s.a + d * t + (s.r.w < 5f ? Vector2.zero : o * q * s.r.w * 0.25f), f = p + d * 1.8f, b = p - d * 1.8f; n++;
                    Vector3 c = Ground(p.x, p.y, 0f); c.y = Mathf.Max(c.y, (Land(f.x, f.y) + Land(b.x, b.y)) * 0.5f) + 1.15f;
                    int k = Physics.OverlapBoxNonAlloc(c, new Vector3(0.85f, 0.5f, 1.8f), buf, Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)), ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < k; i++)
                    {
                        Collider h = buf[i]; if (CarContacts.IsGround(h) || h.GetComponentInParent<Vehicle>() != null || h.GetComponentInParent<Pedestrian>() != null || h is CharacterController) continue;
                        MeshRenderer r = h.GetComponent<MeshRenderer>(); string name = h.name + (h.name == "Mesh" && r != null ? ":" + r.sharedMaterial.name : ""); int v; sum.TryGetValue(name, out v); sum[name] = v + 1; bad++;
                        if (told.Add(name + s.r.name + Mathf.RoundToInt(p.x / 8f) + "," + Mathf.RoundToInt(p.y / 8f))) Debug.Log("[scan] " + name + " at " + p.x.ToString("0.0") + "," + p.y.ToString("0.0") + " road=" + s.r.name + " w=" + s.r.w);
                    }
                }
            }
            foreach (KeyValuePair<string, int> kv in sum) Debug.Log("[scan sum] " + kv.Key + " = " + kv.Value);
            Debug.Log("[scan sum] samples=" + n + " hits=" + bad);
        }

        // ---------------------------------------------------------------- every frame
        float nameAt; string street = "";
        public static string StreetName { get { return I != null ? I.street : ""; } }
        readonly List<Vector3> stalls = new List<Vector3>(); public IList<Vector3> StallSpots { get { return stalls; } }
        float ate = -99f; bool prompted;

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            Vector3 w = g.Player.transform.position;
            if (!PlayerInside) return;
            Glow(w); DuckTick(w); CarTick(w); SkyTick(); CullTick(w); MoreTick(w);
            Vector2 p = Loc(w); MapTick(g, p);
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
            if (prompt == null) prompt = AirportPrompt(g, p);
            if (prompt == null && StreetFootball.I != null) prompt = StreetFootball.I.Tick(w);
            if (prompt == null && Neighbours.I != null) prompt = Neighbours.I.Tick(w);
            if (prompt != null && g.Hud != null) { g.Hud.SetPrompt(prompt); prompted = true; }
            else if (prompted && g.Hud != null) { g.Hud.SetPrompt(""); prompted = false; }
        }

        // the satnav map shows the city or, over on the other side, the airport
        static readonly Vector2 CityMap = new Vector2(-60f, -6000f + 130f); const float CityHalf = 1430f; bool mapFar;
        void MapTick(GameManager g, Vector2 p)
        {
            bool far = FS(p.x, p.y) > (mapFar ? -900f : -700f); if (far == mapFar || g.City == null) return; mapFar = far; Vector3 c = FP(1250f, 0f, 0f); if (!g.City.HasPicture(far ? new Vector2(Offset.x + c.x, Offset.z + c.z) : CityMap, far ? 2150f : CityHalf)) CullAll(true);
             if (far) g.City.RenderMapFor(new Vector2(Offset.x + c.x, Offset.z + c.z), 2150f); else g.City.RenderMapFor(CityMap, CityHalf);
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
                glow = new Light[GInput.Light ? 3 : 8];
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
            int max = GInput.Light ? 12 : 28;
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
