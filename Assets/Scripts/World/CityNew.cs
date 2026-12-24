using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.15 "Yeni L.A.": the old 60 m grid is replaced by an original, organic street network — a coast boulevard, an
    /// outer loop, a big downtown ring with a park and a lake in the middle, radial avenues, wavy cross streets, a canal
    /// with bridges, two hills (one with the WEEK VII letters) and a reservoir with a dam. Every street is a curved
    /// polyline in CityGenerator.NorthRoads, so traffic (NorthTrafficRoute), pedestrians, GPS (RoadGraph) and spawning
    /// work exactly like in Kuzey Vice. Shops and landmarks are the same builders as before, built on plots that are
    /// turned to face their street. GameSettings.NewCity = false brings the classic grid back.
    /// </summary>
    public partial class CityGenerator
    {
        /// <summary>True when the world that was built uses the new street network.</summary>
        public static bool UsingNew;

        public static readonly Vector3 RingCenter = new Vector3(20f, 0f, 380f);
        const float RingR = 150f;

        struct Obstacle { public Vector2 c; public float r; }
        readonly List<Obstacle> newObstacles = new List<Obstacle>();
        readonly List<Seg> canalSegs = new List<Seg>();
        readonly List<int> segOwner = new List<int>();
        readonly Dictionary<long, List<int>> segHash = new Dictionary<long, List<int>>();
        const float HashCell = 45f;

        struct Plot { public Vector3 c; public float yaw; }
        readonly List<Plot> plots = new List<Plot>();
        int plotCount;

        static readonly Vector2 LakeC = new Vector2(-330f, 760f), HillSW = new Vector2(-330f, -330f), HillNE = new Vector2(350f, 760f);

        IEnumerator BuildNewCity(Action<float, string> progress)
        {
            NorthRoads.Clear(); northSegs.Clear(); northReserved.Clear(); segOwner.Clear(); segHash.Clear();
            newObstacles.Clear(); canalSegs.Clear(); plots.Clear(); plotCount = 0;
            nrng = new System.Random(20261211);

            // places that must stay free: the home's front door, the ring park, the reservoir, the hills
            northReserved.Add(new Rect(-8f, 3f, 38f, 30f));
            newObstacles.Add(new Obstacle { c = new Vector2(RingCenter.x, RingCenter.z), r = RingR - 12f });
            newObstacles.Add(new Obstacle { c = LakeC, r = 100f });
            newObstacles.Add(new Obstacle { c = HillSW, r = 92f });
            newObstacles.Add(new Obstacle { c = HillNE, r = 78f });

            progress?.Invoke(0.2f, "Yeni L.A.: yollar çiziliyor...");
            Transform roads = new GameObject("Roads").transform;
            roads.SetParent(StaticRoot, false);
            List<List<Vector3>> all = DesignRoads();
            SnapEnds(all);
            for (int i = 0; i < all.Count; i++)
            {
                int before = northSegs.Count;
                NewRoadRibbon(roads, "VR" + i, all[i], 14f, 0.045f + i * 0.0009f);
                for (int k = before; k < northSegs.Count; k++) segOwner.Add(i);
            }
            NorthRoads.AddRange(all);
            BuildSegHash();
            for (int i = 0; i < all.Count; i++) LaneDashes(roads, all[i], 0.075f + i * 0.0009f, i);
            yield return null;

            progress?.Invoke(0.28f, "Yeni L.A.: kanal, göl ve tepeler...");
            BuildCanal(roads, all);
            BuildRingPark();
            BuildReservoir();
            BuildHill(HillSW, 86f, 17f, "GüneyTepe", false);
            BuildHill(HillNE, 72f, 22f, "KuzeyTepe", true);
            yield return null;

            progress?.Invoke(0.34f, "Yeni L.A.: önemli yerler...");
            List<Plot> sites = CollectSites(all);
            Debug.Log("[NewCity] roads=" + all.Count + " segs=" + northSegs.Count + " candidate plots=" + sites.Count);
            yield return null;
            PlaceLandmarks(sites);
            yield return null;

            progress?.Invoke(0.42f, "Yeni L.A.: dükkanlar ve binalar...");
            yield return StartCoroutine(PlaceShopPlots(sites, progress));
            progress?.Invoke(0.8f, "Yeni L.A.: şehir dokusu...");
            yield return null;
            FillNewBuildings();
            yield return null;
            progress?.Invoke(0.84f, "Yeni L.A.: ağaçlar ve parklar...");
            PlantGreenery();
            // 5.0: a gang street in the south-west of the city
            GangStreet gs = GetComponent<GangStreet>() ?? gameObject.AddComponent<GangStreet>();
            gs.Setup(new Vector3(-380f, 0f, -260f));
            Debug.Log("[NewCity] gang street at " + gs.Center);
            Debug.Log("[NewCity] plots=" + plotCount + " shops=" + Shops.Count);
        }

        // ------------------------------------------------------------------ greenery

        /// <summary>
        /// Trees, bushes and flower beds on the empty ground between the streets and buildings, so the new city reads
        /// as a lived-in green city and not as boxes on a lawn. Only where nothing else stands (physics check).
        /// </summary>
        void PlantGreenery()
        {
            Physics.SyncTransforms();
            Transform root = new GameObject("Block_NewGreen").transform;
            root.SetParent(StaticRoot, false);
            Color[] leafTints = { new Color(0.22f, 0.45f, 0.16f), new Color(0.30f, 0.52f, 0.18f), new Color(0.16f, 0.38f, 0.20f), new Color(0.42f, 0.55f, 0.20f) };
            Material[] leaves = new Material[leafTints.Length];
            for (int i = 0; i < leaves.Length; i++) { if (MaterialLibrary.Fancy) { leaves[i] = MaterialLibrary.Leaves(leafTints[i]); continue; } leaves[i] = new Material(MaterialLibrary.PalmLeaf); leaves[i].SetColor("_BaseColor", leafTints[i]); leaves[i].name = "TreeLeaf" + i; MaterialLibrary.Snowy(leaves[i], 0.72f); }
            Material bark = MaterialLibrary.PalmTrunk;
            Color[] flowerTints = { new Color(0.95f, 0.3f, 0.55f), new Color(1f, 0.82f, 0.25f), new Color(0.75f, 0.35f, 0.95f), new Color(1f, 0.5f, 0.25f) };
            Material[] flowers = new Material[flowerTints.Length];
            for (int i = 0; i < flowers.Length; i++) { flowers[i] = new Material(MaterialLibrary.PalmLeaf); flowers[i].SetColor("_BaseColor", flowerTints[i]); flowers[i].name = "Flower" + i; }
            Material soil = new Material(MaterialLibrary.Wood); soil.SetColor("_BaseColor", new Color(0.24f, 0.17f, 0.11f)); soil.name = "Soil";
            int solid = ~((1 << 2) | (1 << 4));
            int trees = 0, bushes = 0, beds = 0;
            for (float z = -450f; z < 930f; z += 13f)
                for (float x = -450f; x < 485f; x += 13f)
                {
                    Vector2 p = new Vector2(x + (float)nrng.NextDouble() * 9f - 4.5f, z + (float)nrng.NextDouble() * 9f - 4.5f);
                    float clear = NewClear(p);
                    if (clear < 9f) continue;
                    if (CanalDist(p) < 7f) continue;
                    Vector3 w = new Vector3(p.x, 0f, p.y);
                    if (InsideReservedRoughly(w)) continue;
                    bool inObstacle = false;
                    for (int k = 0; k < newObstacles.Count && !inObstacle; k++) if (Vector2.Distance(p, newObstacles[k].c) < newObstacles[k].r + 2f) inObstacle = true;
                    if (inObstacle) continue;
                    // nothing built here: a wide check at body height (the lawn itself sits below it)
                    if (Physics.CheckSphere(w + Vector3.up * 4f, 3.6f, solid, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckBox(w + Vector3.up * 1.2f, new Vector3(3f, 0.9f, 3f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore)) continue;
                    double roll = nrng.NextDouble();
                    if (roll < 0.5)
                    {
                        RoundTree(root, w, 0.8f + (float)nrng.NextDouble() * 0.7f, bark, leaves[nrng.Next(leaves.Length)]);
                        trees++;
                    }
                    else if (roll < 0.72)
                    {
                        for (int b = 0; b < 3; b++)
                        {
                            Vector3 o = new Vector3((float)nrng.NextDouble() * 4f - 2f, 0f, (float)nrng.NextDouble() * 4f - 2f);
                            float s = 0.9f + (float)nrng.NextDouble() * 0.8f;
                            Leafy(root, "Bush", w + o + Vector3.up * s * 0.4f, new Vector3(s * 1.4f, s, s * 1.3f), leaves[nrng.Next(leaves.Length)]);
                        }
                        bushes++;
                    }
                    else if (roll < 0.8 && clear > 12f)
                    {
                        float yaw = NearestRoadYaw(p);
                        GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        bed.name = "FlowerBed"; bed.transform.SetParent(root, false);
                        bed.transform.position = w + Vector3.up * 0.15f; bed.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                        bed.transform.localScale = new Vector3(6f, 0.3f, 2.2f);
                        bed.GetComponent<Renderer>().sharedMaterial = soil;
                        Material fm = flowers[nrng.Next(flowers.Length)];
                        for (int f = 0; f < 5; f++)
                        {
                            Vector3 fp = bed.transform.TransformPoint(new Vector3(-0.4f + f * 0.2f, 0.9f, 0f));
                            Leafy(root, "Flowers", fp, new Vector3(0.9f, 0.45f, 0.9f), fm);
                        }
                        beds++;
                    }
                }
            Debug.Log("[NewCity] greenery: trees " + trees + ", bush groups " + bushes + ", flower beds " + beds);
        }

        static int leafy;
        static void Leafy(Transform root, string name, Vector3 pos, Vector3 scale, Material m)
        {
            if (MaterialLibrary.Fancy && m.name == "Yaprak")
            {
                GameObject t = new GameObject(name); t.transform.SetParent(root, false); t.transform.position = pos; t.transform.localScale = scale * 1.08f; t.transform.rotation = Quaternion.Euler(0f, leafy * 77f, 0f); t.AddComponent<MeshFilter>().sharedMesh = MaterialLibrary.CrownMesh(leafy++); t.AddComponent<MeshRenderer>().sharedMaterial = m; return;
            }
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = name; g.transform.SetParent(root, false);
            g.transform.position = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
        }

        /// <summary>A rounded broadleaf tree: a trunk (solid) and three overlapping crowns (walk-through).</summary>
        void RoundTree(Transform root, Vector3 pos, float s, Material bark, Material leaf)
        {
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "TreeTrunk"; trunk.transform.SetParent(root, false);
            trunk.transform.position = pos + Vector3.up * 2.2f * s;
            trunk.transform.localScale = new Vector3(0.45f * s, 2.2f * s, 0.45f * s);
            trunk.GetComponent<Renderer>().sharedMaterial = bark;
            float r = 2.6f * s;
            Leafy(root, "Crown", pos + Vector3.up * (4.6f * s + r * 0.5f), new Vector3(r * 2f, r * 1.7f, r * 2f), leaf);
            for (int k = 0; k < 2; k++)
            {
                float a = (float)nrng.NextDouble() * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * 0.6f;
                Leafy(root, "Crown", pos + o + Vector3.up * (4.2f * s + r * 0.3f), new Vector3(r * 1.4f, r * 1.2f, r * 1.4f), leaf);
            }
        }

        // ------------------------------------------------------------------ the street network

        static Vector3 RingPt(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector3(RingCenter.x + Mathf.Cos(a) * RingR, 0f, RingCenter.z + Mathf.Sin(a) * RingR); }
        static Vector2 R2(float deg) { Vector3 p = RingPt(deg); return new Vector2(p.x, p.z); }

        List<List<Vector3>> DesignRoads()
        {
            return new List<List<Vector3>>
            {
                // 0 coast boulevard (east), 1 north avenue (meets Kuzey Vice), 2 west road, 3 south road: the outer loop
                Spline(V2(500, -462), V2(488, -300), V2(508, -120), V2(494, 60), V2(506, 240), V2(492, 430), V2(506, 620), V2(494, 800), V2(500, 945)),
                Spline(V2(-462, 945), V2(-300, 953), V2(-150, 944), V2(0, 950), V2(150, 944), V2(300, 953), V2(500, 945)),
                Spline(V2(-462, -462), V2(-450, -300), V2(-468, -120), V2(-452, 60), V2(-466, 240), V2(-452, 430), V2(-468, 620), V2(-455, 800), V2(-462, 945)),
                Spline(V2(-462, -462), V2(-300, -450), V2(-120, -466), V2(40, -452), V2(200, -468), V2(360, -452), V2(500, -462)),
                // 4 the downtown ring
                Circle(RingCenter, RingR, 72),
                // 5-12 avenues out of the ring
                Spline(R2(90), V2(30, 640), V2(-10, 760), V2(0, 880), V2(0, 950)),
                Spline(R2(0), V2(260, 395), V2(370, 372), V2(492, 430)),
                Spline(R2(180), V2(-230, 362), V2(-340, 395), V2(-452, 430)),
                Spline(R2(270), V2(0, 130), V2(30, 40), V2(12, -60), V2(30, -170), V2(10, -300), V2(40, -452)),
                Spline(R2(315), V2(220, 170), V2(330, 60), V2(494, 60)),
                Spline(R2(225), V2(-200, 160), V2(-300, 40), V2(-468, -120)),
                Spline(R2(45), V2(200, 600), V2(230, 720), V2(300, 860), V2(300, 953)),
                Spline(R2(135), V2(-160, 600), V2(-200, 720), V2(-220, 850), V2(-150, 944)),
                // 13 Okyanus Caddesi past the home's front door
                Spline(V2(-452, -8), V2(-320, 8), V2(-180, -14), V2(-40, -6), V2(60, -6), V2(200, -22), V2(350, 6), V2(500, -8)),
                // 14-16 southern cross streets
                Spline(V2(-240, -455), V2(-220, -380), V2(-100, -310), V2(60, -330), V2(220, -310), V2(380, -330), V2(492, -310)),
                Spline(V2(-458, -90), V2(-300, -110), V2(-150, -85), V2(0, -105), V2(150, -95), V2(300, -115), V2(500, -95)),
                Spline(V2(-452, 150), V2(-320, 130), V2(-200, 160)),
                // 17 east cross street north of the canal district
                Spline(V2(0, 130), V2(100, 140), V2(250, 120), V2(380, 150), V2(500, 140)),
                // 18-21 northern cross streets
                Spline(V2(-466, 640), V2(-360, 620), V2(-250, 650), V2(-160, 600)),
                Spline(V2(30, 640), V2(120, 655), V2(240, 640), V2(380, 660), V2(500, 640)),
                Spline(V2(-458, 800), V2(-380, 880), V2(-280, 870), V2(-220, 850)),
                Spline(V2(0, 880), V2(120, 840), V2(230, 860), V2(300, 860)),
                Spline(V2(300, 860), V2(400, 880), V2(500, 860)),
                // 23-27 north-south streets
                Spline(V2(-320, 8), V2(-300, 120), V2(-335, 250), V2(-340, 395), V2(-360, 520), V2(-360, 620)),
                Spline(V2(360, -452), V2(345, -330), V2(365, -200), V2(350, -110), V2(350, 6), V2(335, 130), V2(360, 250), V2(370, 372)),
                Spline(V2(260, 395), V2(235, 520), V2(240, 640)),
                Spline(V2(-90, -10), V2(-100, -100), V2(-80, -200), V2(-100, -310)),
                Spline(V2(200, -22), V2(160, -100), V2(180, -200), V2(160, -320)),
                // 28 the spur to Starfish Island's bridge
                Spline(V2(500, 300), V2(530, 300), V2(552, 300)),
            };
        }

        /// <summary>Moves every street end that stops near another street exactly onto it, so traffic can turn there.</summary>
        static void SnapEnds(List<List<Vector3>> roads)
        {
            for (int r = 0; r < roads.Count; r++)
            {
                List<Vector3> pts = roads[r];
                if ((pts[0] - pts[pts.Count - 1]).sqrMagnitude < 4f) continue;   // the ring
                for (int e = 0; e < 2; e++)
                {
                    int ei = e == 0 ? 0 : pts.Count - 1;
                    Vector3 end = pts[ei];
                    float best = 30f * 30f; Vector3 bp = end; bool found = false;
                    for (int o = 0; o < roads.Count; o++)
                    {
                        if (o == r) continue;
                        List<Vector3> q = roads[o];
                        for (int i = 0; i < q.Count; i++)
                        {
                            float d = (q[i] - end).sqrMagnitude;
                            if (d < best) { best = d; bp = q[i]; found = true; }
                        }
                    }
                    if (found) pts[ei] = new Vector3(bp.x, 0f, bp.z);
                }
            }
        }

        void NewRoadRibbon(Transform parent, string name, List<Vector3> pts, float width, float y)
        {
            float half = width * 0.5f;
            for (int i = 0; i + 1 < pts.Count; i++)
                northSegs.Add(new Seg { a = new Vector2(pts[i].x, pts[i].z), b = new Vector2(pts[i + 1].x, pts[i + 1].z), half = half });
            Ribbon(parent, name, pts, -half, half, y, MaterialLibrary.Asphalt, true);
            float acc = 0f; int side = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                acc += Vector3.Distance(pts[i - 1], pts[i]);
                if (acc < 34f) continue;
                acc = 0f;
                Vector3 dir = (pts[i] - pts[i - 1]).normalized;
                Vector3 nrm = new Vector3(dir.z, 0f, -dir.x);
                float s = (side++ % 2 == 0) ? 1f : -1f;
                Vector3 lp = pts[i] + nrm * s * (half + 3.2f);
                if (InsideReservedRoughly(lp)) continue;
                float yaw = Mathf.Atan2(-nrm.x * s, -nrm.z * s) * Mathf.Rad2Deg;
                MeshFactory.StreetLight(propRoot, lp, yaw);
                if (nrng.NextDouble() < 0.45) MeshFactory.Palm(propRoot, pts[i] - nrm * s * (half + 2.6f), 0.85f + (float)nrng.NextDouble() * 0.35f, nrng.Next(9999));
            }
        }

        void BuildSegHash()
        {
            segHash.Clear();
            for (int i = 0; i < northSegs.Count; i++)
            {
                Seg s = northSegs[i];
                int x0 = Mathf.FloorToInt(Mathf.Min(s.a.x, s.b.x) / HashCell), x1 = Mathf.FloorToInt(Mathf.Max(s.a.x, s.b.x) / HashCell);
                int z0 = Mathf.FloorToInt(Mathf.Min(s.a.y, s.b.y) / HashCell), z1 = Mathf.FloorToInt(Mathf.Max(s.a.y, s.b.y) / HashCell);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                {
                    long k = ((long)x << 32) ^ (uint)z;
                    List<int> l; if (!segHash.TryGetValue(k, out l)) segHash[k] = l = new List<int>();
                    l.Add(i);
                }
            }
        }

        /// <summary>Distance to the nearest street edge, capped at ~45 m (fast, spatial hash). exceptRoad skips one street.</summary>
        float NewClear(Vector2 p, int exceptRoad = -1)
        {
            float best = HashCell;
            int cx = Mathf.FloorToInt(p.x / HashCell), cz = Mathf.FloorToInt(p.y / HashCell);
            for (int x = cx - 1; x <= cx + 1; x++) for (int z = cz - 1; z <= cz + 1; z++)
            {
                List<int> l; if (!segHash.TryGetValue(((long)x << 32) ^ (uint)z, out l)) continue;
                for (int j = 0; j < l.Count; j++)
                {
                    int i = l[j];
                    if (exceptRoad >= 0 && i < segOwner.Count && segOwner[i] == exceptRoad) continue;
                    Seg s = northSegs[i];
                    Vector2 ab = s.b - s.a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    float d = Vector2.Distance(p, s.a + ab * t) - s.half;
                    if (d < best) best = d;
                }
            }
            return best;
        }

        float CanalDist(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < canalSegs.Count; i++)
            {
                Seg s = canalSegs[i];
                Vector2 ab = s.b - s.a;
                float t = Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                float d = Vector2.Distance(p, s.a + ab * t) - s.half;
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>White dashed centre lines (skipped where another street crosses).</summary>
        void LaneDashes(Transform parent, List<Vector3> pts, float y, int self)
        {
            List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); List<Vector2> uv = new List<Vector2>();
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i];
                float len = Vector3.Distance(a, b);
                Vector3 d = (b - a) / Mathf.Max(0.001f, len);
                Vector3 n = new Vector3(d.z, 0f, -d.x) * 0.13f;
                for (float s = 0f; s < len; s += 1f)
                {
                    float phase = Mathf.Repeat(acc + s, 9f);
                    if (phase > 3f) continue;
                    Vector3 p0 = a + d * s;
                    if (NewClear(new Vector2(p0.x, p0.z), self) < 4f) continue;
                    Vector3 p1 = p0 + d * Mathf.Min(1f, len - s);
                    int k = v.Count;
                    v.Add(p0 - n + Vector3.up * y); v.Add(p0 + n + Vector3.up * y); v.Add(p1 - n + Vector3.up * y); v.Add(p1 + n + Vector3.up * y);
                    uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up); uv.Add(Vector2.one);
                    t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3);
                }
                acc += len;
            }
            if (v.Count == 0) return;
            Mesh m = new Mesh { name = "Dashes" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            if (m.normals.Length > 0 && m.normals[0].y < 0f) { for (int i = 0; i < t.Count; i += 3) { int q = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = q; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            GameObject go = new GameObject("LaneDashes");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.PaintWhite;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ water and hills

        void BuildCanal(Transform roads, List<List<Vector3>> all)
        {
            List<Vector3> c = Spline(V2(-560, -172), V2(-460, -170), V2(-300, -186), V2(-120, -160), V2(60, -182), V2(240, -160), V2(420, -180), V2(520, -172), V2(600, -170));
            for (int i = 0; i + 1 < c.Count; i++) canalSegs.Add(new Seg { a = new Vector2(c[i].x, c[i].z), b = new Vector2(c[i + 1].x, c[i + 1].z), half = 11f });
            Transform root = new GameObject("Block_Canal").transform;
            root.SetParent(StaticRoot, false);
            Ribbon(root, "CanalWater", c, -11f, 11f, 0.02f, MaterialLibrary.Water, true);
            Ribbon(root, "CanalBankL", c, -13f, -11f, 0.025f, MaterialLibrary.Concrete, false);
            Ribbon(root, "CanalBankR", c, 11f, 13f, 0.025f, MaterialLibrary.Concrete, false);
            // low walls with colliders along both banks, open where a street crosses
            for (int i = 1; i < c.Count; i++)
            {
                Vector3 a = c[i - 1], b = c[i], mid = (a + b) * 0.5f;
                if (NewClear(new Vector2(mid.x, mid.z)) < 6f) continue;
                Vector3 d = (b - a); float len = d.magnitude; d /= Mathf.Max(0.001f, len);
                Vector3 n = new Vector3(d.z, 0f, -d.x);
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                foreach (float s in new[] { -12f, 12f })
                {
                    GameObject w = MeshFactory.Box(root, "CanalWall", mid + n * s + Vector3.up * 0.35f, new Vector3(0.6f, 0.7f, len + 0.3f), MaterialLibrary.Concrete, true);
                    w.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            // bridge railings where streets cross the canal
            for (int r = 0; r < all.Count; r++)
            {
                List<Vector3> pts = all[r];
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector3 a = pts[i - 1], b = pts[i], mid = (a + b) * 0.5f;
                    if (CanalDist(new Vector2(mid.x, mid.z)) > 2.5f) continue;
                    Vector3 d = b - a; float len = d.magnitude; d /= Mathf.Max(0.001f, len);
                    Vector3 n = new Vector3(d.z, 0f, -d.x);
                    float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    foreach (float s in new[] { -11.4f, 11.4f })
                    {
                        GameObject rail = MeshFactory.Box(roads, "BridgeRail", mid + n * s + Vector3.up * 0.6f, new Vector3(0.35f, 1.1f, len + 0.2f), MaterialLibrary.Metal, true);
                        rail.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                }
            }
        }

        void BuildRingPark()
        {
            Transform root = new GameObject("Block_RingPark").transform;
            root.SetParent(StaticRoot, false);
            Vector3 c = RingCenter;
            MeshFactory.Cylinder(root, "ParkLawn", new Vector3(c.x, 0.02f, c.z), RingR - 11.5f, 0.04f, MaterialLibrary.Grass, 64);
            MeshFactory.Cylinder(root, "LakeEdge", new Vector3(c.x, 0.05f, c.z + 10f), 58f, 0.1f, MaterialLibrary.Concrete, 48);
            MeshFactory.Cylinder(root, "Lake", new Vector3(c.x, 0.07f, c.z + 10f), 55f, 0.1f, MaterialLibrary.Water, 48);
            // a ring path, benches and palms round the lake
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 72f + Vector3.forward * 10f;
                GameObject tile = MeshFactory.Box(root, "Path", p + Vector3.up * 0.06f, new Vector3(5f, 0.06f, 10f), MaterialLibrary.Sidewalk);
                tile.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                if (i % 4 == 0) MeshFactory.Bench(propRoot, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 66f + Vector3.forward * 10f, -a * Mathf.Rad2Deg - 90f);
                if (i % 3 == 1) MeshFactory.Palm(propRoot, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (84f + (float)nrng.NextDouble() * 30f) + Vector3.forward * 10f, 0.9f + (float)nrng.NextDouble() * 0.4f, nrng.Next(9999));
            }
            // a small island with a white pavilion in the lake
            MeshFactory.Cylinder(root, "Isle", new Vector3(c.x, 0.15f, c.z + 10f), 12f, 0.3f, MaterialLibrary.Grass, 24);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                MeshFactory.Cylinder(root, "Column", new Vector3(c.x + Mathf.Cos(a) * 6f, 2.3f, c.z + 10f + Mathf.Sin(a) * 6f), 0.35f, 4.2f, MaterialLibrary.Concrete, 10);
            }
            MeshFactory.Cylinder(root, "Dome", new Vector3(c.x, 4.6f, c.z + 10f), 7f, 0.6f, MaterialLibrary.Concrete, 24);
            // fountain jets
            for (int i = 0; i < 3; i++)
                MeshFactory.Cylinder(root, "Jet", new Vector3(c.x - 30f + i * 30f, 2.5f, c.z - 28f), 0.5f, 5f, MaterialLibrary.Water, 8);
            LandmarkPoints.Add(c);
        }

        void BuildReservoir()
        {
            Transform root = new GameObject("Block_Reservoir").transform;
            root.SetParent(StaticRoot, false);
            Vector3 c = new Vector3(LakeC.x, 0f, LakeC.y);
            MeshFactory.Cylinder(root, "ReservoirShore", c + Vector3.up * 0.04f, 76f, 0.08f, MaterialLibrary.Sand, 56);
            MeshFactory.Cylinder(root, "Reservoir", c + Vector3.up * 0.09f, 70f, 0.1f, MaterialLibrary.Water, 56);
            // the dam: a tall curved concrete wall along the south shore, with water pouring over the middle
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(205f, 335f, i / 14f) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 80f;
                float yaw = -a * Mathf.Rad2Deg;
                GameObject seg = MeshFactory.Box(root, "Dam", p + Vector3.up * 6f, new Vector3(6f, 12f, 19f), MaterialLibrary.Concrete, true);
                seg.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                GameObject top = MeshFactory.Box(root, "DamTop", p + Vector3.up * 12.3f, new Vector3(7f, 0.6f, 19.2f), MaterialLibrary.Asphalt);
                top.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (i >= 5 && i <= 9)
                {
                    Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    GameObject fall = MeshFactory.Box(root, "Spill", p + o * 3.2f + Vector3.up * 5.8f, new Vector3(0.3f, 11.6f, 17f), MaterialLibrary.Water);
                    fall.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }
            }
            Vector3 front = c + new Vector3(0f, 0f, -80f);
            MeshFactory.Cylinder(root, "SpillPool", front + new Vector3(0f, 0.06f, -14f), 16f, 0.08f, MaterialLibrary.Water, 28);
            MeshFactory.NeonSign(root, "DamSign", "WEEK BARAJI", new Color(0.4f, 0.85f, 1f), front + new Vector3(0f, 9f, -3.8f), 18f, 2.4f, 180f);
            LandmarkPoints.Add(c);
        }

        /// <summary>A grassy hill you can drive up (smooth bump with a mesh collider).</summary>
        void BuildHill(Vector2 c2, float radius, float height, string name, bool letters)
        {
            const int rings = 14, segs = 40;
            List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            v.Add(new Vector3(0f, height, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float f = r / (float)rings, rr = f * radius;
                float h = height * (0.5f + 0.5f * Mathf.Cos(f * Mathf.PI)) - 0.05f;
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    float wobble = 1f + 0.08f * Mathf.Sin(a * 3f + c2.x);
                    v.Add(new Vector3(Mathf.Cos(a) * rr * wobble, h, Mathf.Sin(a) * rr * wobble));
                    uv.Add(new Vector2(Mathf.Cos(a) * rr / 8f, Mathf.Sin(a) * rr / 8f));
                }
            }
            for (int s = 0; s < segs; s++) { t.Add(0); t.Add(1 + (s + 1) % segs); t.Add(1 + s); }
            for (int r = 1; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int a0 = 1 + (r - 1) * segs + s, a1 = 1 + (r - 1) * segs + (s + 1) % segs;
                    int b0 = a0 + segs, b1 = a1 + segs;
                    t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0);
                }
            Mesh m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            if (m.normals[0].y < 0f) { for (int i = 0; i < t.Count; i += 3) { int q = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = q; } m.SetTriangles(t, 0); m.RecalculateNormals(); }
            GameObject go = new GameObject("Block_" + name);
            go.transform.SetParent(StaticRoot, false);
            go.transform.position = new Vector3(c2.x, 0f, c2.y);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Grass;
            go.AddComponent<MeshCollider>().sharedMesh = m;
            // trees on the slopes
            for (int i = 0; i < 26; i++)
            {
                float a = (float)nrng.NextDouble() * Mathf.PI * 2f, f = 0.25f + (float)nrng.NextDouble() * 0.65f;
                float h = height * (0.5f + 0.5f * Mathf.Cos(f * Mathf.PI));
                MeshFactory.Palm(propRoot, new Vector3(c2.x + Mathf.Cos(a) * f * radius, h - 0.2f, c2.y + Mathf.Sin(a) * f * radius), 0.8f + (float)nrng.NextDouble() * 0.4f, nrng.Next(9999));
            }
            if (letters)
            {
                // the big white WEEK VII letters on the south slope, readable from downtown
                Vector3 p = new Vector3(c2.x, height * 0.62f, c2.y - radius * 0.38f);
                MeshFactory.NeonSign(go.transform.parent, "HillLetters", "WEEK VII", Color.white, p, 46f, 9f, 180f);
            }
            else
            {
                // a radio mast on top
                MeshFactory.Cylinder(go.transform.parent, "Mast", new Vector3(c2.x, height + 14f, c2.y), 0.5f, 28f, MaterialLibrary.Metal, 8);
                MeshFactory.Cylinder(go.transform.parent, "MastLight", new Vector3(c2.x, height + 28.3f, c2.y), 0.7f, 0.6f, MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f)), 8);
            }
            LandmarkPoints.Add(new Vector3(c2.x, 0f, c2.y));
        }

        // ------------------------------------------------------------------ plots (shops and landmarks)

        /// <summary>Candidate 46 m plots along every street, turned so their front faces the street.</summary>
        List<Plot> CollectSites(List<List<Vector3>> all)
        {
            List<Plot> o = new List<Plot>();
            for (int r = 0; r < all.Count; r++)
            {
                List<Vector3> pts = all[r];
                float acc = 0f;
                for (int i = 2; i < pts.Count - 2; i++)
                {
                    acc += Vector3.Distance(pts[i - 1], pts[i]);
                    if (acc < 8f) continue;
                    acc = 0f;
                    Vector3 d = pts[i + 1] - pts[i - 1]; d.y = 0f; d.Normalize();
                    Vector3 n = new Vector3(d.z, 0f, -d.x);
                    foreach (float s in new[] { 1f, -1f })
                    {
                        Vector3 outw = n * s;
                        Vector3 c = pts[i] + outw * 34.6f;
                        float yaw = Mathf.Atan2(outw.x, outw.z) * Mathf.Rad2Deg;
                        if (PlotFree(c, yaw)) o.Add(new Plot { c = new Vector3(c.x, 0.18f, c.z), yaw = yaw });
                    }
                }
            }
            return o;
        }

        bool PlotFree(Vector3 c, float yaw)
        {
            if (c.x < -440f || c.x > 470f || c.z < -440f || c.z > 912f) return false;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int u = -2; u <= 2; u++)
                for (int v = -2; v <= 2; v++)
                {
                    Vector3 w = c + q * new Vector3(u * 11.5f, 0f, v * 11.5f);
                    Vector2 p = new Vector2(w.x, w.z);
                    if (NewClear(p) < 3.8f) return false;
                    if (CanalDist(p) < 2f) return false;
                    if (InsideReservedRoughly(w)) return false;
                    for (int k = 0; k < newObstacles.Count; k++) if (Vector2.Distance(p, newObstacles[k].c) < newObstacles[k].r) return false;
                }
            return true;
        }

        bool PlotClash(Vector3 c)
        {
            for (int i = 0; i < plots.Count; i++)
                if (Vector2.Distance(new Vector2(c.x, c.z), new Vector2(plots[i].c.x, plots[i].c.z)) < 50f) return true;
            return false;
        }

        /// <summary>
        /// Builds one plot exactly like an old grid block (axis-aligned at c, front door on its -z side), then turns the
        /// whole plot by yaw round its centre and turns everything it registered (shop doors, parking, lamps, spawn).
        /// </summary>
        void BuildPlot(Plot site, Action<Transform, Vector3> fill)
        {
            Vector3 c = site.c;
            GameObject block = new GameObject("PlotBody");
            block.transform.SetParent(StaticRoot, false);
            block.transform.position = Vector3.zero;
            MeshFactory.Ground(block.transform, "Platform", new Vector3(c.x, 0.18f, c.z), 46f, 46f, 11.5f, 11.5f, MaterialLibrary.Sidewalk);
            AddPavementCollider(block.transform, c);

            int s0 = Shops.Count, p0 = ParkingSpots.Count, l0 = MeshFactory.StreetLamps.Count;
            Vector3 spawn0 = SpawnPoint;
            Transform savedProps = propRoot;
            propRoot = block.transform;
            try { fill(block.transform, c); }
            catch (Exception e) { Debug.LogWarning("[NewCity] plot failed: " + e.Message); }
            propRoot = savedProps;

            Quaternion q = Quaternion.Euler(0f, site.yaw, 0f);
            GameObject pivot = new GameObject("Block_P" + plotCount);
            pivot.transform.SetParent(StaticRoot, false);
            pivot.transform.position = new Vector3(c.x, 0f, c.z);
            block.transform.SetParent(pivot.transform, true);
            pivot.transform.rotation = q;
            Vector3 piv = new Vector3(c.x, 0f, c.z);
            Func<Vector3, Vector3> R = v => piv + q * (v - piv);
            for (int i = s0; i < Shops.Count; i++) { Vector3 e = R(Shops[i].entrance); Shops[i].entrance = new Vector3(e.x, Shops[i].entrance.y, e.z); }
            for (int i = p0; i < ParkingSpots.Count; i++) { ParkingSpots[i] = R(ParkingSpots[i]); ParkingRotations[i] += site.yaw; }
            for (int i = l0; i < MeshFactory.StreetLamps.Count; i++) MeshFactory.StreetLamps[i] = R(MeshFactory.StreetLamps[i]);
            if (SpawnPoint != spawn0)
            {
                // the player starts on the pavement right in front of the motel, facing the street
                SpawnPoint = R(SpawnPoint);
            }
            plots.Add(site);
            plotCount++;
        }

        Plot? TakeSite(List<Plot> sites, Vector2 near)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                if (PlotClash(sites[i].c)) continue;
                float d = Vector2.Distance(near, new Vector2(sites[i].c.x, sites[i].c.z));
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return null;
            Plot p = sites[best];
            sites.RemoveAt(best);
            return p;
        }

        void PlaceLandmarks(List<Plot> sites)
        {
            // (builder, where it would like to be): spread over the new map, each one on the nearest free street plot
            var list = new List<KeyValuePair<Action<Transform, Vector3>, Vector2>>
            {
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildMotel, V2(90, 40)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildApartment, V2(-60, 60)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildMarket, V2(160, 60)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildGunshop, V2(-200, -40)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildFoodStreet, V2(-120, -140)),   // 5.0: Restoran Caddesi (MFC + Tom Pearls)
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildGarage, V2(-300, -260)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildClub, V2(240, 300)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildBank, V2(-60, 560)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildRealEstate, V2(160, 520)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildClothing, V2(-220, 260)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildMarina, V2(420, 220)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildPort, V2(400, -400)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildHospital, V2(-380, 300)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildPolice, V2(260, -240)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildHotel, V2(420, 520)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildCasino, V2(120, 800)),
                new KeyValuePair<Action<Transform, Vector3>, Vector2>(BuildViceTower, V2(-140, 420)),
            };
            foreach (var kv in list)
            {
                Plot? s = TakeSite(sites, kv.Value);
                if (s == null) { Debug.LogWarning("[NewCity] no plot for a landmark near " + kv.Value); continue; }
                Action<Transform, Vector3> b = kv.Key;
                BuildPlot(s.Value, (t, c) => b(t, c));
            }
        }

        IEnumerator PlaceShopPlots(List<Plot> sites, Action<float, string> progress)
        {
            // every shop kind the classic city had must exist at least once (missions and jobs look them up)
            HashSet<ShopKind> have = new HashSet<ShopKind>();
            foreach (ShopInstance s in Shops) have.Add(s.kind);
            List<ShopKind> missing = new List<ShopKind>();
            foreach (ShopKind k in Enum.GetValues(typeof(ShopKind))) if (!have.Contains(k) && k != ShopKind.Airport) missing.Add(k);

            // walk the sites in a shuffled order so plots spread over the whole map
            for (int i = sites.Count - 1; i > 0; i--) { int j = nrng.Next(i + 1); Plot t = sites[i]; sites[i] = sites[j]; sites[j] = t; }
            int built = 0;
            for (int i = 0; i < sites.Count; i++)
            {
                if (PlotClash(sites[i].c)) continue;
                Plot site = sites[i];
                int gx = Mathf.RoundToInt((site.c.x - 30f) / 60f), gz = Mathf.RoundToInt((site.c.z - 30f) / 60f);
                if (missing.Count > 0)
                {
                    ShopKind k = missing[0]; missing.RemoveAt(0);
                    BuildPlot(site, (t, c) => ForcedShop(t, c, k));
                }
                else BuildPlot(site, (t, c) => BuildGenericBlock(gx, gz, c, t));
                built++;
                if (built % 6 == 0)
                {
                    progress?.Invoke(0.42f + 0.36f * Mathf.Min(1f, i / (float)sites.Count), "Yeni L.A.: dükkanlar ve binalar... " + built);
                    yield return null;
                }
            }
            Debug.Log("[NewCity] shop plots " + built + ", still missing kinds " + missing.Count);
        }

        void ForcedShop(Transform block, Vector3 c, ShopKind kind)
        {
            ZoneDef zone = GameData.ZoneAt(c);
            string arch = zone != null ? zone.architecture : "deco";
            if (arch == "island" || arch == "mansion") arch = "deco";
            Color col = GameData.ShopColors.ContainsKey(kind) ? GameData.ShopColors[kind] : Color.white;
            BuildBuilding(c, 30f + (float)rng.NextDouble() * 5f, 31f, HeightFor(arch), arch, block, kind, col);
        }

        // ------------------------------------------------------------------ filler buildings

        void FillNewBuildings()
        {
            Transform root = new GameObject("Block_NewFill").transform;
            root.SetParent(StaticRoot, false);
            string[] archs = { "deco", "glass", "latin", "glass", "suburban", "deco", "glass" };
            int placed = 0;
            List<Vector3> used = new List<Vector3>();
            for (float z = -440f; z < 915f; z += 27f)
                for (float x = -440f; x < 475f; x += 27f)
                {
                    Vector2 p = new Vector2(x + (float)nrng.NextDouble() * 14f - 7f, z + (float)nrng.NextDouble() * 14f - 7f);
                    float clear = NewClear(p);
                    if (clear < 10f) continue;
                    // closer to downtown (round the ring) and the north-east: taller and glassier
                    float core = Mathf.Clamp01(1f - Mathf.Abs(Vector2.Distance(p, new Vector2(RingCenter.x, RingCenter.z)) - 230f) / 260f);
                    int shape = nrng.Next(7);
                    float w = 14f + (float)nrng.NextDouble() * 14f, d = 12f + (float)nrng.NextDouble() * 14f;
                    if (shape == 5) { w = 30f + (float)nrng.NextDouble() * 12f; d = 24f + (float)nrng.NextDouble() * 10f; }
                    float rad = 0.5f * Mathf.Sqrt(w * w + d * d);
                    if (clear < rad + 5f) continue;
                    if (CanalDist(p) < rad + 4f) continue;
                    bool clash = InsideReservedRoughly(new Vector3(p.x, 0f, p.y));
                    for (int k = 0; k < newObstacles.Count && !clash; k++) if (Vector2.Distance(p, newObstacles[k].c) < newObstacles[k].r + rad) clash = true;
                    for (int k = 0; k < plots.Count && !clash; k++) if (Vector2.Distance(p, new Vector2(plots[k].c.x, plots[k].c.z)) < 33f + rad) clash = true;
                    for (int k = 0; k < used.Count && !clash; k++) if (Vector2.Distance(p, new Vector2(used[k].x, used[k].y)) < rad + used[k].z + 3f) clash = true;
                    if (clash) continue;
                    used.Add(new Vector3(p.x, p.y, rad));
                    float hgt = Mathf.Lerp(9f, 24f, (float)nrng.NextDouble()) + core * core * (float)nrng.NextDouble() * 120f;
                    if (core > 0.7f && nrng.NextDouble() < 0.25) hgt += 60f;   // a few real skyscrapers
                    Material fac = MaterialLibrary.Facade(core > 0.55f ? (nrng.NextDouble() < 0.7 ? "glass" : "deco") : archs[nrng.Next(archs.Length)]);
                    OddBuilding(root, "NF" + placed, new Vector3(p.x, 0.02f, p.y), NearestRoadYaw(p), shape, w, d, hgt, fac);
                    placed++;
                }
            Debug.Log("[NewCity] filler buildings: " + placed);
        }

        // ------------------------------------------------------------------ helpers for other systems

        /// <summary>Nearest point on any street centre line (road index, sample index, point, unit tangent).</summary>
        public static bool NearestRoadPoint(Vector3 p, out int road, out int idx, out Vector3 point, out Vector3 tangent)
        {
            road = -1; idx = 0; point = p; tangent = Vector3.forward;
            float bd = float.MaxValue;
            for (int r = 0; r < NorthRoads.Count; r++)
            {
                List<Vector3> q = NorthRoads[r];
                for (int i = 0; i < q.Count; i++)
                {
                    float dx = q[i].x - p.x, dz = q[i].z - p.z, d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; road = r; idx = i; }
                }
            }
            if (road < 0) return false;
            List<Vector3> pts = NorthRoads[road];
            point = pts[idx];
            Vector3 t = pts[Mathf.Min(idx + 1, pts.Count - 1)] - pts[Mathf.Max(idx - 1, 0)]; t.y = 0f;
            tangent = t.sqrMagnitude > 0.001f ? t.normalized : Vector3.forward;
            return true;
        }

        /// <summary>A point in the driving lane nearest to p, heading as close to `prefer` as possible (new city).</summary>
        public static bool LaneNear(Vector3 p, Vector3 prefer, out Vector3 lane, out Vector3 dir)
        {
            int r, i; Vector3 pt, t;
            lane = p; dir = Vector3.forward;
            if (!NearestRoadPoint(p, out r, out i, out pt, out t)) return false;
            int d = Vector3.Dot(t, prefer) >= 0f ? 1 : -1;
            lane = NorthTrafficRoute.LanePoint(r, i, d);
            dir = t * d;
            return true;
        }

        /// <summary>A kerb point (parking side) next to the nearest street.</summary>
        public static bool KerbNear(Vector3 p, out Vector3 kerb, out float yaw)
        {
            int r, i; Vector3 pt, t;
            kerb = p; yaw = 0f;
            if (!NearestRoadPoint(p, out r, out i, out pt, out t)) return false;
            Vector3 n = new Vector3(t.z, 0f, -t.x);
            float side = Vector3.Dot(p - pt, n) >= 0f ? 1f : -1f;
            kerb = pt + n * side * 5.4f; kerb.y = 0.3f;
            yaw = Mathf.Atan2(t.x * side, t.z * side) * Mathf.Rad2Deg;
            return true;
        }

        // ------------------------------------------------------------------ races on the new streets

        /// <summary>A race route that follows the streets: walks connected roads from a start for about `length` metres.</summary>
        public static List<Vector3> RouteAlongStreets(int seed, float length)
        {
            List<Vector3> o = new List<Vector3>();
            if (NorthRoads.Count == 0) return o;
            System.Random r = new System.Random(seed);
            int road = r.Next(NorthRoads.Count), idx = 0, dir = 1;
            float acc = 0f, step = 0f;
            Vector3 last = NorthRoads[road][0];
            o.Add(last);
            for (int guard = 0; guard < 4000 && acc < length; guard++)
            {
                List<Vector3> pts = NorthRoads[road];
                int next = idx + dir;
                if (next < 0 || next >= pts.Count)
                {
                    // hop to a road that touches this end
                    Vector3 end = pts[idx]; int nr = -1, ni = 0;
                    for (int k = 0; k < NorthRoads.Count && nr < 0; k++)
                    {
                        if (k == road) continue;
                        List<Vector3> q = NorthRoads[k];
                        for (int i = 0; i < q.Count; i++) if ((q[i] - end).sqrMagnitude < 25f) { nr = k; ni = i; break; }
                    }
                    if (nr < 0) break;
                    road = nr; idx = ni; dir = ni >= NorthRoads[nr].Count / 2 ? -1 : 1;
                    if (idx + dir < 0 || idx + dir >= NorthRoads[nr].Count) dir = -dir;
                    continue;
                }
                idx = next;
                Vector3 p = pts[idx];
                float d = Vector3.Distance(last, p);
                acc += d; step += d; last = p;
                if (step > 90f) { o.Add(p); step = 0f; }
            }
            if ((o[o.Count - 1] - last).sqrMagnitude > 400f) o.Add(last);
            return o;
        }
    }
}

namespace ViceCity
{
    public partial class CityGenerator
    {
        /// <summary>
        /// 7.1: real pavements along every curved street: a sloped kerb, a raised slab of 4.2 m and a soft edge to the lawn,
        /// cut cleanly where another street comes in, with zebra crossings and stop lines at the mouths.
        /// </summary>
        void BuildPavements()
        {
            NorthNet.Reset(); NorthNet.Ready();
            Transform root = new GameObject("Roads").transform; root.SetParent(StaticRoot, false);
            float[] off = { 7f, 7.35f, 11.6f, 12.1f }, hy = { 0.05f, 0.16f, 0.16f, -0.02f }, cut = { 0f, 0.35f, 0.35f };
            for (int r = 0; r < NorthRoads.Count; r++)
                for (int side = -1; side <= 1; side += 2)
                {
                    bool ring = NorthNet.IsRing(r); if (ring && side < 0 && (NorthRoads[r][0] - Roundabout).sqrMagnitude < 60f * 60f) continue;   // the roundabout island has its own kerb
                    float len = NorthNet.Len(r); int n = Mathf.Max(2, Mathf.CeilToInt(len / 2f));
                    List<Vector3> slab = new List<Vector3>(), kerb = new List<Vector3>();
                    Vector3[] pa = new Vector3[4], pb = new Vector3[4]; float[] fa = new float[4], fb = new float[4];
                    for (int i = 0; i <= n; i++)
                    {
                        float s = len * i / n; if (ring && i == n) s = 0f; Vector3 m = NorthNet.Mid(r, s), t = NorthNet.Dir(r, s), nr = new Vector3(t.z, 0f, -t.x) * side;
                        for (int k = 0; k < 4; k++) { pb[k] = m + nr * off[k]; fb[k] = NorthNet.Clear(pb[k], r); pb[k].y = hy[k]; }
                        if (i > 0)
                            for (int k = 0; k < 3; k++)
                            {
                                List<Vector3> o = k == 1 ? slab : kerb;
                                Cut(o, pa[k], pb[k], pa[k + 1], fa[k] - cut[k], fb[k] - cut[k], fa[k + 1] - cut[k]); Cut(o, pa[k + 1], pb[k], pb[k + 1], fa[k + 1] - cut[k], fb[k] - cut[k], fb[k + 1] - cut[k]);
                            }
                        for (int k = 0; k < 4; k++) { pa[k] = pb[k]; fa[k] = fb[k]; }
                    }
                    Flat(root, "Pavement", slab, MaterialLibrary.Sidewalk, 4f, true); Flat(root, "Kerb", kerb, MaterialLibrary.Concrete, 3f, true);
                }
            // lamps and palms that another street runs over
            List<GameObject> off2 = new List<GameObject>();
            foreach (Transform t in StaticRoot.GetComponentsInChildren<Transform>(true)) if ((t.name == "Palm" || t.name == "StreetLight") && InNorth(t.position) && NorthNet.Clear(t.position, -1) < 0.4f) off2.Add(t.gameObject);
            foreach (GameObject g in off2) DestroyImmediate(g);
            List<Vector3> paint = new List<Vector3>(); int zebras = 0;
            foreach (NorthNet.J j in NorthNet.Junctions)
                foreach (NorthNet.Arm a in j.arms)
                {
                    if (a.mouth <= 0f || a.e < a.mouth + 3.5f) continue;
                    float s = a.s + a.d * (a.mouth + 1.9f); Vector3 m = NorthNet.Mid(a.road, s), t = NorthNet.Dir(a.road, s), x = new Vector3(t.z, 0f, -t.x); m.y = 0.112f; zebras++;
                    for (float o = -6.2f; o < 6.3f; o += 1.13f) Quad(paint, m + x * o, x * 0.29f, t * 1.45f);
                    Vector3 l = m + t * a.d * 2.25f - x * a.d * 3.4f; Quad(paint, l, x * 3.1f, t * 0.16f);
                }
            Flat(root, "Zebra", paint, MaterialLibrary.PaintWhite, 1f, false);
            Debug.Log("[Pavement] streets " + NorthRoads.Count + " zebras " + zebras);
        }
        static void Quad(List<Vector3> o, Vector3 c, Vector3 x, Vector3 z) { Vector3 a = c - x - z, b = c - x + z, d = c + x + z, e = c + x - z; o.Add(a); o.Add(b); o.Add(d); o.Add(a); o.Add(d); o.Add(e); }

        /// <summary>The part of a triangle where the field is above zero.</summary>
        static void Cut(List<Vector3> o, Vector3 a, Vector3 b, Vector3 c, float fa, float fb, float fc)
        {
            if (fa <= 0f && fb <= 0f && fc <= 0f) return;
            if (fa >= 0f && fb >= 0f && fc >= 0f) { o.Add(a); o.Add(b); o.Add(c); return; }
            Vector3[] p = { a, b, c }, q = new Vector3[4]; float[] f = { fa, fb, fc }; int n = 0;
            for (int i = 0; i < 3; i++)
            {
                int k = (i + 1) % 3; if (f[i] >= 0f) q[n++] = p[i];
                if (f[i] >= 0f != f[k] >= 0f) q[n++] = Vector3.Lerp(p[i], p[k], f[i] / (f[i] - f[k]));
            }
            for (int i = 1; i + 1 < n; i++) { o.Add(q[0]); o.Add(q[i]); o.Add(q[i + 1]); }
        }

        /// <summary>A mesh from loose triangles, all facing up, with the texture laid over the world so neighbours match.</summary>
        static void Flat(Transform root, string name, List<Vector3> v, Material mat, float tile, bool solid)
        {
            if (v.Count == 0) return;
            Dictionary<Vector3, int> at = new Dictionary<Vector3, int>(); List<Vector3> p = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            for (int i = 0; i + 2 < v.Count; i += 3)
            {
                bool up = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).y >= 0f;
                for (int k = 0; k < 3; k++) { Vector3 q = v[i + (up ? k : 2 - k)]; int id; if (!at.TryGetValue(q, out id)) { id = p.Count; at[q] = id; p.Add(q); uv.Add(new Vector2(q.x / tile, q.z / tile)); } t.Add(id); }
            }
            Mesh m = new Mesh { name = name }; if (p.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(p); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            GameObject g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (solid) g.AddComponent<MeshCollider>().sharedMesh = m;
        }
    }
}
