using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// "Kuzey L.A." (4.12): a new district north of the old grid with GTA-style streets: curved avenues, diagonals,
    /// a roundabout, a fork, a coastal ring road, an airport and irregular buildings (L shapes, stepped towers,
    /// round and hexagonal towers, wide malls) instead of square blocks. The whole area sits on one thick ground
    /// collider, so nothing can fall through between road pieces.
    /// </summary>
    public partial class CityGenerator
    {
        public const float NorthZ0 = 960f, NorthZ1 = 2120f, NorthX = 780f;

        /// <summary>Big enterable places (airport, hospital, police HQ, bank, hotels) for the map list.</summary>
        public static readonly List<ShopInstance> BigPlaces = new List<ShopInstance>();
        /// <summary>Centre lines of the new district's streets (for traffic, pedestrians and spawning).</summary>
        public static readonly List<List<Vector3>> NorthRoads = new List<List<Vector3>>();

        struct Seg { public Vector2 a, b; public float half; }
        readonly List<Seg> northSegs = new List<Seg>();
        readonly List<Rect> northReserved = new List<Rect>();
        Transform northRoot;
        System.Random nrng;

        public static readonly Vector3 Roundabout = new Vector3(0f, 0f, 1250f);
        const float RoundR = 38f;

        public static bool InNorth(Vector3 p)
        {
            // 4.15: in the new city every street is a curved one, so the whole mainland counts
            if (UsingNew) return p.z > -560f && p.z < NorthZ1 && p.x > -NorthX && p.x < (p.z < NorthZ0 ? 560f : NorthX);
            return p.z > NorthZ0 && p.z < NorthZ1 && Mathf.Abs(p.x) < NorthX;
        }

        void BuildNorth()
        {
            BigPlaces.Clear();
            if (!UsingNew) { NorthRoads.Clear(); northSegs.Clear(); northReserved.Clear(); }   // the new city already put its streets in
            nrng = new System.Random(20261208);
            northRoot = new GameObject("Block_North").transform;
            northRoot.SetParent(StaticRoot, false);

            // one continuous ground with a thick collider: no gaps anywhere in the new district
            float depth = NorthZ1 - NorthZ0 + 30f, midZ = (NorthZ0 + NorthZ1) * 0.5f + 5f;
            GameObject ground = MeshFactory.Ground(northRoot, "NorthGround", new Vector3(0f, 0f, midZ), NorthX * 2f + 40f, depth, 110f, depth / 14f, MaterialLibrary.Grass);
            AddBoxCollider(ground, new Vector3(NorthX * 2f + 40f, 4f, depth), new Vector3(0f, -2f, 0f));
            // the seam with the old city: a strip of pavement over both grounds
            MeshFactory.Ground(northRoot, "Seam", new Vector3(0f, 0.025f, 966f), 1120f, 26f, 90f, 2f, MaterialLibrary.Sidewalk);

            ReserveBigLandmarks();   // keep roads/lamps/fillers out of the big plots
            BuildNorthRoads();
            BuildNorthBoundary();
            BuildBigLandmarks();   // BigBuildings.cs
            FillNorthBuildings();
        }

        // ------------------------------------------------------------------ streets

        static List<Vector3> Spline(params Vector2[] pts)
        {
            // Catmull-Rom through the control points, sampled every ~6 m
            List<Vector3> o = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2) / 6f));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    Vector2 q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    o.Add(new Vector3(q.x, 0f, q.y));
                }
            }
            Vector2 last = pts[pts.Length - 1];
            o.Add(new Vector3(last.x, 0f, last.y));
            return o;
        }

        static List<Vector3> Circle(Vector3 c, float r, int n)
        {
            List<Vector3> o = new List<Vector3>();
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; o.Add(c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
            return o;
        }

        static Vector2 V2(float x, float z) { return new Vector2(x, z); }

        void BuildNorthRoads()
        {
            Transform roads = new GameObject("NorthRoads").transform;
            roads.SetParent(northRoot, false);
            float R = RoundR;
            List<List<Vector3>> all = new List<List<Vector3>>
            {
                // the boulevard north out of the old Ocean grid into the roundabout
                Spline(V2(0, 955), V2(0, 1040), V2(-30, 1130), V2(-8, 1200), V2(0, 1250 - R)),
                // two diagonal avenues from the grid corners
                Spline(V2(-420, 955), V2(-405, 1030), V2(-310, 1110), V2(-170, 1185), V2(-R * 0.72f, 1250 - R * 0.7f)),
                Spline(V2(420, 955), V2(405, 1030), V2(310, 1110), V2(170, 1185), V2(R * 0.72f, 1250 - R * 0.7f)),
                // side streets that T into the diagonals
                Spline(V2(-180, 955), V2(-190, 1030), V2(-250, 1080), V2(-275, 1128)),
                Spline(V2(180, 955), V2(190, 1030), V2(250, 1080), V2(275, 1128)),
                // north out of the roundabout up to the fork
                Spline(V2(0, 1250 + R), V2(14, 1330), V2(0, 1400), V2(0, 1450)),
                // the fork: north-west to the airport, north-east to the marina side
                Spline(V2(0, 1450), V2(-70, 1505), V2(-180, 1560), V2(-330, 1640), V2(-420, 1720), V2(-440, 1800)),
                Spline(V2(0, 1450), V2(70, 1505), V2(180, 1565), V2(330, 1640), V2(420, 1720), V2(440, 1800)),
                // west and east avenues out of the roundabout, curving round to the coast road
                Spline(V2(-R, 1250), V2(-140, 1262), V2(-300, 1290), V2(-480, 1318), V2(-640, 1360), V2(-690, 1500), V2(-660, 1660), V2(-690, 1800)),
                Spline(V2(R, 1250), V2(140, 1262), V2(300, 1290), V2(480, 1318), V2(640, 1360), V2(690, 1500), V2(660, 1660), V2(690, 1800)),
                // the coast road along the airport fence
                Spline(V2(-740, 1800), V2(-440, 1806), V2(-150, 1812), V2(150, 1812), V2(440, 1806), V2(740, 1800)),
                // a cross street between the fork branches
                Spline(V2(-260, 1600), V2(-120, 1640), V2(0, 1650), V2(120, 1640), V2(260, 1602)),
            };
            List<Vector3> ring = Circle(Roundabout, R, 40);
            for (int i = 0; i < all.Count; i++) RoadRibbon(roads, "NorthRoad" + i, all[i], 14f, 0.04f + i * 0.0015f, true);
            RoadRibbon(roads, "Roundabout", ring, 14f, 0.062f, true);
            NorthRoads.AddRange(all);
            NorthRoads.Add(ring);

            // roundabout island with a fountain
            MeshFactory.Cylinder(roads, "RoundIsland", new Vector3(Roundabout.x, 0.1f, Roundabout.z), R - 8f, 0.2f, MaterialLibrary.Grass, 40);
            MeshFactory.Cylinder(roads, "RoundKerb", new Vector3(Roundabout.x, 0.08f, Roundabout.z), R - 7f, 0.16f, MaterialLibrary.Concrete, 40);
            GameObject f = MeshFactory.Cylinder(roads, "Fountain", new Vector3(Roundabout.x, 1.2f, Roundabout.z), 6f, 2.4f, MaterialLibrary.Concrete, 24, true);
            MeshFactory.Cylinder(f.transform, "FountainWater", new Vector3(0f, 1.22f, 0f), 5.2f, 0.1f, MaterialLibrary.Water, 24);
            MeshFactory.Cylinder(roads, "Obelisk", new Vector3(Roundabout.x, 7f, Roundabout.z), 0.9f, 11f, MaterialLibrary.Concrete, 8);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                MeshFactory.Palm(roads, Roundabout + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 18f, 1f, 700 + i);
            }
        }

        /// <summary>A street along a polyline: asphalt ribbon, pavements on both sides, lamps and a few palms.</summary>
        void RoadRibbon(Transform parent, string name, List<Vector3> pts, float width, float y, bool lamps)
        {
            float half = width * 0.5f;
            for (int i = 0; i + 1 < pts.Count; i++)
                northSegs.Add(new Seg { a = new Vector2(pts[i].x, pts[i].z), b = new Vector2(pts[i + 1].x, pts[i + 1].z), half = half });
            Ribbon(parent, name, pts, -half, half, y, MaterialLibrary.Asphalt, true);
            if (!lamps) return;
            float acc = 0f; int side = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                acc += Vector3.Distance(pts[i - 1], pts[i]);
                if (acc < 38f) continue;
                acc = 0f;
                Vector3 dir = (pts[i] - pts[i - 1]).normalized;
                Vector3 nrm = new Vector3(dir.z, 0f, -dir.x);
                float s = (side++ % 2 == 0) ? 1f : -1f;
                Vector3 lp = pts[i] + nrm * s * (half + 3.2f);
                if (InsideReservedRoughly(lp)) continue;
                float yaw = Mathf.Atan2(-nrm.x * s, -nrm.z * s) * Mathf.Rad2Deg;
                MeshFactory.StreetLight(parent, lp, yaw);
                if (nrng.NextDouble() < 0.35) MeshFactory.Palm(parent, pts[i] - nrm * s * (half + 3.0f), 0.9f + (float)nrng.NextDouble() * 0.3f, nrng.Next(9999));
            }
        }

        bool InsideReservedRoughly(Vector3 p)
        {
            for (int i = 0; i < northReserved.Count; i++) if (northReserved[i].Contains(new Vector2(p.x, p.z))) return true;
            return false;
        }

        /// <summary>Builds a flat strip between two signed offsets from the centre line (u runs across, v along).</summary>
        static void Ribbon(Transform parent, string name, List<Vector3> pts, float off0, float off1, float y, Material mat, bool asphaltUv)
        {
            int n = pts.Count;
            Vector3[] v = new Vector3[n * 2];
            Vector2[] uv = new Vector2[n * 2];
            int[] tri = new int[(n - 1) * 6];
            float dist = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1];
                d.y = 0f; d.Normalize();
                Vector3 nrm = new Vector3(d.z, 0f, -d.x);   // right of travel
                if (i > 0) dist += Vector3.Distance(pts[i - 1], pts[i]);
                v[i * 2] = pts[i] + nrm * off0 + Vector3.up * y;
                v[i * 2 + 1] = pts[i] + nrm * off1 + Vector3.up * y;
                float vv = dist / (asphaltUv ? 12f : 4f);
                uv[i * 2] = new Vector2(asphaltUv ? 0f : off0 / 4f, vv);
                uv[i * 2 + 1] = new Vector2(asphaltUv ? 1f : off1 / 4f, vv);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = i * 2;
                tri[i * 6] = a; tri[i * 6 + 1] = a + 2; tri[i * 6 + 2] = a + 1;
                tri[i * 6 + 3] = a + 1; tri[i * 6 + 4] = a + 2; tri[i * 6 + 5] = a + 3;
            }
            Mesh m = new Mesh { name = name };
            m.vertices = v; m.uv = uv; m.triangles = tri;
            m.RecalculateNormals();
            // a strip built right-to-left faces down: flip it up
            if (m.normals.Length > 0 && m.normals[0].y < 0f)
            {
                for (int i = 0; i < tri.Length; i += 3) { int t = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = t; }
                m.triangles = tri; m.RecalculateNormals();
            }
            m.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Distance from a point to the nearest street edge-centre line (minus its half width).</summary>
        float RoadClearance(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < northSegs.Count; i++)
            {
                Seg s = northSegs[i];
                Vector2 ab = s.b - s.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                float d = Vector2.Distance(p, s.a + ab * t) - s.half;
                if (d < best) best = d;
            }
            float dr = Mathf.Abs(Vector2.Distance(p, new Vector2(Roundabout.x, Roundabout.z)) - RoundR) - 7f;
            return Mathf.Min(best, dr);
        }

        float NearestRoadYaw(Vector2 p)
        {
            float best = float.MaxValue; Vector2 dir = Vector2.up;
            for (int i = 0; i < northSegs.Count; i++)
            {
                Seg s = northSegs[i];
                Vector2 ab = s.b - s.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                float d = Vector2.Distance(p, s.a + ab * t);
                if (d < best) { best = d; dir = ab; }
            }
            return Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        }

        // ------------------------------------------------------------------ boundary

        void BuildNorthBoundary()
        {
            Transform b = new GameObject("NorthBoundary").transform;
            b.SetParent(northRoot, false);
            // a low sea wall look along the far north edge
            MeshFactory.Box(b, "SeaWall", new Vector3(0f, 0.6f, NorthZ1 - 1f), new Vector3(NorthX * 2f + 40f, 1.2f, 1.6f), MaterialLibrary.Concrete);
        }

        // ------------------------------------------------------------------ irregular buildings

        void FillNorthBuildings()
        {
            Transform root = new GameObject("NorthBuildings").transform;
            root.SetParent(northRoot, false);
            string[] archs = { "deco", "glass", "latin", "glass", "suburban", "deco" };
            int placed = 0;
            List<Vector3> used = new List<Vector3>();   // x, z, radius
            for (float z = NorthZ0 + 28f; z < 1780f; z += 30f)
                for (float x = -NorthX + 26f; x < NorthX - 26f; x += 30f)
                {
                    Vector2 p = new Vector2(x + (float)nrng.NextDouble() * 16f - 8f, z + (float)nrng.NextDouble() * 16f - 8f);
                    int shape = nrng.Next(7);
                    float w = 14f + (float)nrng.NextDouble() * 16f, d = 12f + (float)nrng.NextDouble() * 14f;
                    if (shape == 5) { w = 34f + (float)nrng.NextDouble() * 14f; d = 26f + (float)nrng.NextDouble() * 10f; }
                    float rad = 0.5f * Mathf.Sqrt(w * w + d * d);
                    if (RoadClearance(p) < rad + 5.5f) continue;
                    bool clash = false;
                    for (int i = 0; i < northReserved.Count && !clash; i++)
                    {
                        Rect r = northReserved[i];
                        Rect grown = new Rect(r.xMin - rad - 4f, r.yMin - rad - 4f, r.width + rad * 2f + 8f, r.height + rad * 2f + 8f);
                        if (grown.Contains(p)) clash = true;
                    }
                    for (int i = 0; i < used.Count && !clash; i++)
                        if (Vector2.Distance(p, new Vector2(used[i].x, used[i].y)) < rad + used[i].z + 3f) clash = true;
                    if (clash) continue;
                    used.Add(new Vector3(p.x, p.y, rad));
                    // taller towards the roundabout ("downtown"), lower at the edges
                    float core = Mathf.Clamp01(1f - Vector2.Distance(p, new Vector2(0f, 1300f)) / 650f);
                    float hgt = Mathf.Lerp(10f, 26f, (float)nrng.NextDouble()) + core * core * (float)nrng.NextDouble() * 90f;
                    float yaw = NearestRoadYaw(p);
                    Material fac = MaterialLibrary.Facade(archs[nrng.Next(archs.Length)]);
                    OddBuilding(root, "NB" + placed, new Vector3(p.x, 0f, p.y), yaw, shape, w, d, hgt, fac);
                    placed++;
                }
            Debug.Log("[North] irregular buildings: " + placed);
        }

        void OddBuilding(Transform root, string name, Vector3 c, float yaw, int shape, float w, float d, float h, Material fac)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(root, false);
            holder.transform.localPosition = c;
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = holder.transform;
            Material roof = MaterialLibrary.Roof;
            switch (shape)
            {
                case 0:   // L shape
                    MeshFactory.Building(t, "A", new Vector3(-w * 0.25f, 0f, 0f), w * 0.5f, d, h, fac, roof);
                    MeshFactory.Building(t, "B", new Vector3(w * 0.25f, 0f, -d * 0.25f), w * 0.5f, d * 0.5f, h * 0.6f, fac, roof);
                    break;
                case 1:   // stepped tower
                    MeshFactory.Building(t, "S0", Vector3.zero, w, d, h * 0.45f, fac, roof);
                    MeshFactory.Building(t, "S1", new Vector3(0f, h * 0.45f, 0f), w * 0.75f, d * 0.75f, h * 0.35f, fac, roof);
                    MeshFactory.Building(t, "S2", new Vector3(0f, h * 0.8f, 0f), w * 0.48f, d * 0.48f, h * 0.2f, fac, roof);
                    break;
                case 2:   // round tower
                    MeshFactory.BuildingCylindrical(t, "Round", Vector3.zero, Mathf.Min(w, d) * 0.55f, h, fac, roof);
                    break;
                case 3:   // hexagon / octagon tower
                    {
                        float r = Mathf.Min(w, d) * 0.55f;
                        GameObject hx = MeshFactory.Cylinder(t, "Hex", new Vector3(0f, h * 0.5f, 0f), r, h, fac, nrng.NextDouble() < 0.5 ? 6 : 8);
                        BoxCollider bc = hx.AddComponent<BoxCollider>(); bc.size = new Vector3(r * 1.7f, h, r * 1.7f);
                        MeshFactory.Cylinder(t, "HexRoof", new Vector3(0f, h + 0.05f, 0f), r * 1.02f, 0.1f, roof, 8);
                        break;
                    }
                case 4:   // slab with a podium
                    MeshFactory.Building(t, "Podium", Vector3.zero, w, d, 6f, fac, roof);
                    MeshFactory.Building(t, "Slab", new Vector3(0f, 6f, d * 0.15f), w * 0.9f, d * 0.4f, Mathf.Max(8f, h - 6f), fac, roof);
                    break;
                case 5:   // wide low mall / warehouse with an awning
                    MeshFactory.Building(t, "Mall", Vector3.zero, w, d, Mathf.Min(h, 11f), fac, roof);
                    MeshFactory.Box(t, "Canopy", new Vector3(0f, 3.6f, -d * 0.5f - 1.6f), new Vector3(w * 0.7f, 0.3f, 3.2f), MaterialLibrary.Metal);
                    break;
                default:  // twin towers on one base
                    MeshFactory.Building(t, "Base", Vector3.zero, w, d, 5f, fac, roof);
                    MeshFactory.Building(t, "T1", new Vector3(-w * 0.25f, 5f, 0f), w * 0.38f, d * 0.7f, h, fac, roof);
                    MeshFactory.Building(t, "T2", new Vector3(w * 0.25f, 5f, 0f), w * 0.38f, d * 0.7f, h * 0.8f, fac, roof);
                    break;
            }
            OddDoor(t, shape, w, d, h);
        }

        /// <summary>The street door of a free-standing building, on the side that looks at the nearest street.</summary>
        void OddDoor(Transform t, int shape, float w, float d, float h)
        {
            Vector3 best = Vector3.zero, bn = Vector3.back; float bd = 1e9f; float r = Mathf.Min(w, d) * 0.55f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = i == 0 ? Vector3.back : i == 1 ? Vector3.left : i == 2 ? Vector3.right : Vector3.forward, p = shape == 2 || shape == 3 ? n * r : new Vector3(n.x * w * 0.5f, 0f, n.z * d * 0.5f);
                if (shape == 0) { if (i == 0 || i == 3) p.x = -w * 0.25f; else if (i == 2) p.z = -d * 0.25f; }
                Vector3 q = t.TransformPoint(p + n * 3f); int a, b; Vector3 road, tan; if (!NearestRoadPoint(q, out a, out b, out road, out tan)) road = Vector3.zero; road.y = q.y = 0f; float e = (road - q).sqrMagnitude; if (e < bd) { bd = e; best = p; bn = n; }
            }
            Transform g = new GameObject("ApartmanKapisi").transform; g.SetParent(t, false); g.localPosition = best; g.localRotation = Quaternion.LookRotation(-bn); Porch(g, shape == 2 || shape == 3 ? 0.2f : 0.06f, h);
        }
        /// <summary>The front door of an apartment house; local -z looks at the street, deep = how far it stands out.</summary>
        static void Porch(Transform g, float deep, float h)
        {
            Material dark = MaterialLibrary.CarPaint(new Color(0.14f, 0.11f, 0.1f));
            MeshFactory.Box(g, "Kasa", new Vector3(0f, 1.4f, 0.55f - deep * 0.5f), new Vector3(2.1f, 2.8f, 1.1f + deep), dark, true); float z = -deep - 0.02f; MeshFactory.Box(g, "Cam", new Vector3(0f, 1.25f, z - 0.02f), new Vector3(1.6f, 2.4f, 0.05f), MaterialLibrary.DarkGlass); MeshFactory.Box(g, "Orta", new Vector3(0f, 1.25f, z - 0.05f), new Vector3(0.07f, 2.4f, 0.05f), dark);
            for (int s = -1; s <= 1; s += 2) MeshFactory.Box(g, "Kol", new Vector3(s * 0.12f, 1.15f, z - 0.1f), new Vector3(0.04f, 0.5f, 0.05f), MaterialLibrary.Metal); MeshFactory.Box(g, "Sundurma", new Vector3(0f, 2.92f, z - 0.55f), new Vector3(2.6f, 0.12f, 1.2f), dark); MeshFactory.Box(g, "Isik", new Vector3(0f, 2.83f, z - 0.55f), new Vector3(0.8f, 0.05f, 0.25f), MaterialLibrary.Neon(new Color(1f, 0.85f, 0.6f), "apt_isik")); MeshFactory.Box(g, "Ziller", new Vector3(1.25f, 1.45f, z + 0.02f), new Vector3(0.22f, 0.4f, 0.08f), MaterialLibrary.Metal); MeshFactory.Box(g, "Basamak", new Vector3(0f, 0.05f, z - 0.45f), new Vector3(2.4f, 0.12f, 0.9f), MaterialLibrary.Concrete);
            Entry(g, new Vector3(0f, 0.25f, z - 1.3f), Vector3.back, h);
        }
    }
}

namespace ViceCity
{
    public partial class CityGenerator
    {
        /// <summary>A pavement point on a Kuzey Vice street 26..135 m from the player (for the crowd spawner).</summary>
        public bool TryNorthPoint(Vector3 playerPos, System.Random r, out Vector3 point)
        {
            point = Vector3.zero;
            if (UsingNew) { if (NorthRoads.Count == 0 || !InNorth(playerPos)) return false; }
            else if (NorthRoads.Count == 0 || playerPos.z < NorthZ0 - 120f || playerPos.z > NorthZ1 || Mathf.Abs(playerPos.x) > NorthX + 40f) return false;
            if (!UsingNew && playerPos.z < NorthZ0 && r.NextDouble() < 0.5) return false;   // at the seam: half the crowd from the old grid
            for (int t = 0; t < (UsingNew ? 60 : 24); t++)
            {
                int road = r.Next(NorthRoads.Count);
                int idx = r.Next(NorthRoads[road].Count);
                Vector3 p = Pedestrian.NorthSidewalkPoint(road, idx, r.Next(2) == 0 ? 1f : -1f, 0.25f);
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(playerPos.x, playerPos.z));
                if (d > 26f && d < 135f) { point = p; return true; }
            }
            return false;
        }
    }
}
