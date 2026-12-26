using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>Ortaköy's geometry: everything static is written into a few merged meshes per 260 m chunk and material.</summary>
    public partial class OrtakoyMap
    {
        class Part { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public void Free() { v = n = null; uv = null; t = null; } }
        readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        const float Chunk = 260f;
        System.Random rnd;
        float R(float a, float b) { return a + (b - a) * (float)rnd.NextDouble(); }

        /// <summary>The merged mesh of a material around a point. solid: it also gets a mesh collider.</summary>
        Part M(string mat, Vector3 at, bool solid)
        {
            string k = mat + "|" + (solid ? "1" : "0") + "|" + Mathf.FloorToInt(at.x / Chunk) + "|" + Mathf.FloorToInt(at.z / Chunk);
            Part p;
            if (!parts.TryGetValue(k, out p)) parts[k] = p = new Part();
            return p;
        }

        static void Tri(Part m, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) { Vector3 s = b; b = c; c = s; Vector2 q = ub; ub = uc; uc = q; n = -n; }
            n.Normalize();
            int i = m.v.Count; made += 3;
            m.v.Add(a); m.v.Add(b); m.v.Add(c); m.n.Add(n); m.n.Add(n); m.n.Add(n); m.uv.Add(ua); m.uv.Add(ub); m.uv.Add(uc);
            m.t.Add(i); m.t.Add(i + 1); m.t.Add(i + 2);
        }
        static void Quad(Part m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 u0, Vector2 u1, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a), k = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, k) > 0.9995f * n.magnitude * k.magnitude && n.sqrMagnitude > 1e-12f && k.sqrMagnitude > 1e-12f)   // flat: four corners do instead of six
            {
                bool turn = Vector3.Dot(n, outward) < 0f; if (turn) n = -n; n.Normalize(); int i = m.v.Count; made += 4;
                m.v.Add(a); m.v.Add(b); m.v.Add(c); m.v.Add(d); m.n.Add(n); m.n.Add(n); m.n.Add(n); m.n.Add(n); m.uv.Add(u0); m.uv.Add(new Vector2(u1.x, u0.y)); m.uv.Add(u1); m.uv.Add(new Vector2(u0.x, u1.y));
                m.t.Add(i); m.t.Add(turn ? i + 2 : i + 1); m.t.Add(turn ? i + 1 : i + 2); m.t.Add(i); m.t.Add(turn ? i + 3 : i + 2); m.t.Add(turn ? i + 2 : i + 3); return;
            }
            Tri(m, a, b, c, u0, new Vector2(u1.x, u0.y), u1, outward);
            Tri(m, a, c, d, u0, u1, new Vector2(u0.x, u1.y), outward);
        }
        /// <summary>Flat-ish triangle with world-planar texture.</summary>
        static void Flat(Part m, Vector3 a, Vector3 b, Vector3 c, float s)
        {
            Tri(m, a, b, c, new Vector2(a.x, a.z) / s, new Vector2(b.x, b.z) / s, new Vector2(c.x, c.z) / s, Vector3.up);
        }
        static void OBox(Part m, Vector3 c, Vector3 r, Vector3 u, Vector3 f)
        {
            Vector3[] ax = { r, u, f };
            for (int k = 0; k < 3; k++) for (int s = -1; s <= 1; s += 2)
            {
                Vector3 n = ax[k] * s, a = ax[(k + 1) % 3], b = ax[(k + 2) % 3];
                Quad(m, c + n - a - b, c + n + a - b, c + n + a + b, c + n - a + b, Vector2.zero, new Vector2(a.magnitude, b.magnitude), n);
            }
        }
        static void Box(Part m, Vector3 c, Vector3 size, float yaw = 0f)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            OBox(m, c, q * new Vector3(size.x * 0.5f, 0f, 0f), new Vector3(0f, size.y * 0.5f, 0f), q * new Vector3(0f, 0f, size.z * 0.5f));
        }
        /// <summary>Lathe: rings of (radius, height).</summary>
        static void Lathe(Part m, Vector3 b, Vector2[] prof, int seg, float yaw = 0f, float flip = 1f)
        {
            for (int i = 1; i < prof.Length; i++) for (int s = 0; s < seg; s++)
            {
                float a0 = (s / (float)seg) * Mathf.PI * 2f + yaw, a1 = ((s + 1) / (float)seg) * Mathf.PI * 2f + yaw;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 p0 = b + d0 * prof[i - 1].x + Vector3.up * prof[i - 1].y, p1 = b + d1 * prof[i - 1].x + Vector3.up * prof[i - 1].y;
                Vector3 p2 = b + d1 * prof[i].x + Vector3.up * prof[i].y, p3 = b + d0 * prof[i].x + Vector3.up * prof[i].y;
                Vector3 o = (d0 + d1) + Vector3.up * (prof[i - 1].x - prof[i].x) * 0.8f; o *= flip;   // flip -1: seen from inside
                if (prof[i - 1].x > 0.001f) Tri(m, p0, p1, p2, Vector2.zero, Vector2.right, Vector2.one, o);
                if (prof[i].x > 0.001f) Tri(m, p0, p2, p3, Vector2.zero, Vector2.one, Vector2.up, o);
            }
        }
        static Vector2[] Dome(float r, float h, float y)
        {
            Vector2[] p = new Vector2[8];
            for (int i = 0; i < 8; i++) { float a = i / 7f * Mathf.PI * 0.5f; p[i] = new Vector2(Mathf.Cos(a) * r, y + Mathf.Sin(a) * h); }
            return p;
        }

        static Vector3 V(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }

        // ---------------------------------------------------------------- build
        void BuildNow()
        {
            if (built) return;
            if (building == null) building = Steps();   // a build that was begun behind the loading screen is finished here
            while (building != null && building.MoveNext()) { }
            building = null;
        }

        /// <summary>7.7: behind the loading screen the district is built in small slices, so that the phone keeps breathing. In one piece it froze a Galaxy A32
        /// at 92 % for so long that Android closed the game.</summary>
        public static IEnumerator Prepare(System.Action<float, string> progress)
        {
            if (I == null) I = new GameObject("OrtakoyMap").AddComponent<OrtakoyMap>();
            if (I.built) yield break;
            if (I.building == null) I.building = I.Steps();
            float slice = GInput.Light ? 0.04f : 0.1f, t = Time.realtimeSinceStartup;
            while (I.building != null && I.building.MoveNext())
            {
                if (Time.realtimeSinceStartup - t < slice) continue;
                progress(I.stepAt / 30f, "Ortaköy kuruluyor: " + I.stepName); yield return null; t = Time.realtimeSinceStartup;
            }
            I.building = null;
        }
        /// <summary>Corners waiting in the lists. The whole district at once took 2 GB on the way: phones and boards turn every piece into its mesh as soon as it is big enough.</summary>
        static long made; bool Full { get { return GInput.Light && made > 900000; } }
        /// <summary>7.7: phones and boards get simple balconies, plain ledges and fewer, simpler trees (37 million corners were 1 GB of graphics memory).</summary>
        static bool Slim { get { return GInput.Light; } }
        IEnumerator building; int stepAt; string stepName = ""; float sliceAt, stepStart;
        /// <summary>True when the current slice has used its time.</summary>
        bool Rest { get { if (Time.realtimeSinceStartup - sliceAt < 0.03f) return false; sliceAt = Time.realtimeSinceStartup; return true; } }
        void Step(string n)
        {
            if (stepAt > 0) Debug.Log("[Ortakoy] " + stepName + " " + ((Time.realtimeSinceStartup - stepStart) * 1000f).ToString("0") + " ms, ayrilan " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + " MB, mono " + (System.GC.GetTotalMemory(false) >> 20) + " MB");
            stepName = n; stepAt++; stepStart = sliceAt = Time.realtimeSinceStartup;
        }

        IEnumerator Steps()
        {
            float t0 = Time.realtimeSinceStartup; stepAt = 0; IEnumerator e;
            rnd = new System.Random(1853);   // the year the mosque was started
            Step("harita"); yield return null; Load(); Step("arazi"); yield return null; Landscape(); Step("sokak ağı"); yield return null; Graph(); DeckGraph(); yield return null; TrafficGraph();
            Step("boyalar"); yield return null; Materials(); yield return null; AirportMaterials(); WinterMaterials();
            root = new GameObject("Ortakoy").transform;
            root.position = Offset;
            made = 0; corners = solids = 0; weight.Clear(); Step("zemin"); yield return null; e = Terrain(); while (e.MoveNext()) yield return null;
            Step("yollar"); yield return null; e = Roads(); while (e.MoveNext()) yield return null; Quay(); if (Full) { e = Flush(); while (e.MoveNext()) yield return null; }
            Step("evler"); yield return null; e = Houses(); while (e.MoveNext()) yield return null;
            if (Full) { e = Flush(); while (e.MoveNext()) yield return null; }
            Step("okullar"); yield return null; Schools(); Step("cami"); yield return null; Mosque(); Step("köprü"); yield return null; Bridge();
            Step("ağaçlar"); yield return null; e = Greenery(); while (e.MoveNext()) yield return null;
            if (Full) { e = Flush(); while (e.MoveNext()) yield return null; }
            Step("meydan"); yield return null; Square(); Step("parklar"); yield return null; Parks(); yield return null; Tesrifatci(); Step("çevre yolu"); yield return null; Decks(); yield return null; FarLand();
            Step("havalimanı"); yield return null; Airport();
            Step("parçalar birleşiyor"); yield return null; e = Flush(); while (e.MoveNext()) yield return null;
            Step("tekneler"); yield return null; Boats(); StreetPlates(); yield return null; Edges(); Roadworks(); yield return null; ParkProps(); RoadSigns(); yield return null; AirportStart();
            e = Flush(); while (e.MoveNext()) yield return null;   // the frames of the motorway signs
            Physics.SyncTransforms(); Step("dükkanlar"); yield return null;
            foreach (Spot s in spots) { AddSpot(s); if (Rest) yield return null; }
            Step("son"); yield return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) if (t.gameObject.layer == 0 && t.name != "Mesh" && t.GetComponent<Renderer>() != null) t.gameObject.layer = CityGenerator.SmallPropLayer;
            built = true;
            Debug.Log("[Ortakoy] built in " + (Time.realtimeSinceStartup - t0).ToString("0.0") + "s houses=" + houses.Count + " roads=" + roads.Count + " nodes=" + nodes.Count + " shops=" + spots.Count + " trees=" + trees.Length + " meshes=" + culls.Count);
            Weigh(); Step("");
        }

        static readonly string[] Floors = { "grass", "pave", "road", "cobble", "walk", "sand", "rubber", "rubber2", "soil", "apFloor", "apron" };
        long corners, solids; readonly Dictionary<string, long> weight = new Dictionary<string, long>();
        void Weigh() { List<KeyValuePair<string, long>> l = new List<KeyValuePair<string, long>>(weight); l.Sort((a, b) => b.Value.CompareTo(a.Value)); string s = ""; for (int i = 0; i < 9 && i < l.Count; i++) s += " " + l[i].Key + "=" + l[i].Value / 1000 + "k"; Debug.Log("[Ortakoy] kose " + corners + " carpisma ucgeni " + solids + " :" + s); }
        IEnumerator Flush()
        {
            int done = 0;
            foreach (KeyValuePair<string, Part> kv in parts)
            {
                if (kv.Value.t.Count == 0) continue;
                if (Rest) yield return null;
                corners += kv.Value.v.Count; if (kv.Key.Contains("|1|")) solids += kv.Value.t.Count / 3; string mk = kv.Key.Substring(0, kv.Key.IndexOf('|')); long mw; weight.TryGetValue(mk, out mw); weight[mk] = mw + kv.Value.v.Count;
                string[] k = kv.Key.Split('|');
                Mesh mesh = new Mesh { name = "Ortakoy_" + k[0], indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(kv.Value.v); mesh.SetNormals(kv.Value.n); mesh.SetUVs(0, kv.Value.uv); mesh.SetTriangles(kv.Value.t, 0);
                mesh.RecalculateBounds();
                GameObject g = new GameObject("Mesh");
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = mats[k[0]];
                if (k[0] == "grass" || k[0] == "pave" || k[0] == "road" || k[0] == "cobble" || k[0] == "walk" || k[0] == "line" || k[0] == "lamp" || k[0] == "glass" || k[0] == "gold" || k[0] == "plinth" || k[0] == "hill" || k[0] == "iron" || k[0] == "cgAmber" || k[0] == "cgClear" || k[0] == "cgStained") r.shadowCastingMode = ShadowCastingMode.Off;
                AddCull(r, k[0], new Vector3(float.Parse(k[2]) * Chunk, 0f, 0f));
                if (k[1] == "1") { MeshFilter mf = g.GetComponent<MeshFilter>(); mf.sharedMesh = null; MeshCollider mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = MeshFactory.Fine(mesh); mf.sharedMesh = mesh; if (System.Array.IndexOf(Floors, k[0]) >= 0) CarContacts.AddGround(mc); }
                // the building lists are let go one by one, and phones keep only the copy on the graphics chip of what nobody can touch
                kv.Value.Free(); if (GInput.Mobile && !SmartBoard.On && k[1] != "1") mesh.UploadMeshData(true);
                if (GInput.Light && ++done % 600 == 0) System.GC.Collect();
            }
            parts.Clear(); made = 0; if (GInput.Light) System.GC.Collect();
        }

        // ---------------------------------------------------------------- materials
        static readonly Color[] Pastel =
        {
            new Color(0.93f, 0.86f, 0.72f), new Color(0.90f, 0.72f, 0.62f), new Color(0.76f, 0.84f, 0.86f), new Color(0.94f, 0.91f, 0.84f), new Color(0.86f, 0.62f, 0.50f),
            new Color(0.80f, 0.82f, 0.68f), new Color(0.92f, 0.79f, 0.55f), new Color(0.82f, 0.74f, 0.78f), new Color(0.74f, 0.46f, 0.38f), new Color(0.78f, 0.78f, 0.76f)
        };

        void Materials()
        {
            if (mats.Count > 0) return;
            mats["grass"] = MaterialLibrary.Grass; mats["pave"] = MaterialLibrary.Textured("OrtPave", Stones(new Color(0.60f, 0.58f, 0.55f), 4, 4, false), 0.1f);
            mats["road"] = MaterialLibrary.AsphaltPlain; mats["cobble"] = MaterialLibrary.Textured("OrtCobble", Stones(new Color(0.42f, 0.41f, 0.40f), 8, 12, true), 0.18f);
            mats["walk"] = MaterialLibrary.Textured("OrtWalk", Stones(new Color(0.70f, 0.68f, 0.64f), 4, 8, true), 0.1f);
            mats["line"] = MaterialLibrary.PaintWhite; mats["stone"] = MaterialLibrary.Cloth(new Color(0.72f, 0.69f, 0.63f)); mats["plinth"] = MaterialLibrary.Cloth(new Color(0.5f, 0.48f, 0.45f));
            mats["cream"] = MaterialLibrary.Cloth(new Color(0.95f, 0.90f, 0.82f)); mats["pink"] = MaterialLibrary.Cloth(new Color(0.90f, 0.76f, 0.70f)); mats["lead"] = MaterialLibrary.Cloth(new Color(0.46f, 0.52f, 0.56f));
            mats["gold"] = MaterialLibrary.CarPaint(new Color(0.85f, 0.66f, 0.25f)); mats["glass"] = MaterialLibrary.DarkGlass; mats["iron"] = MaterialLibrary.Cloth(new Color(0.13f, 0.13f, 0.14f));
            mats["white"] = MaterialLibrary.Cloth(new Color(0.93f, 0.93f, 0.92f)); mats["tile"] = MaterialLibrary.Cloth(new Color(0.66f, 0.32f, 0.22f)); mats["flat"] = MaterialLibrary.Roof;
            mats["steel"] = MaterialLibrary.Cloth(new Color(0.58f, 0.60f, 0.62f)); mats["trunk"] = MaterialLibrary.Cloth(new Color(0.48f, 0.42f, 0.34f));
            mats["leaf0"] = MaterialLibrary.Cloth(new Color(0.26f, 0.46f, 0.20f)); mats["leaf1"] = MaterialLibrary.Cloth(new Color(0.36f, 0.54f, 0.22f)); mats["leaf2"] = MaterialLibrary.Cloth(new Color(0.16f, 0.36f, 0.20f));
            mats["hill"] = MaterialLibrary.Cloth(new Color(0.30f, 0.42f, 0.27f)); mats["red"] = MaterialLibrary.Cloth(new Color(0.78f, 0.18f, 0.16f)); mats["blue"] = MaterialLibrary.Cloth(new Color(0.16f, 0.35f, 0.66f));
            mats["yellow"] = MaterialLibrary.Cloth(new Color(0.95f, 0.75f, 0.12f)); mats["green"] = MaterialLibrary.Cloth(new Color(0.20f, 0.58f, 0.28f)); mats["turf"] = MaterialLibrary.Cloth(new Color(0.22f, 0.48f, 0.20f)); mats["rubber"] = MaterialLibrary.Cloth(new Color(0.72f, 0.30f, 0.22f)); mats["rubber2"] = MaterialLibrary.Cloth(new Color(0.20f, 0.42f, 0.62f));
            mats["wood"] = MaterialLibrary.Wood; mats["water"] = MaterialLibrary.Water; mats["flower"] = MaterialLibrary.Cloth(new Color(0.88f, 0.32f, 0.55f)); mats["soil"] = MaterialLibrary.Cloth(new Color(0.30f, 0.21f, 0.14f));
            mats["sand"] = MaterialLibrary.Cloth(new Color(0.71f, 0.63f, 0.58f)); mats["softblue"] = MaterialLibrary.Cloth(new Color(0.15f, 0.38f, 0.50f)); mats["purple"] = MaterialLibrary.Cloth(new Color(0.34f, 0.24f, 0.66f)); mats["ochre"] = MaterialLibrary.Cloth(new Color(0.84f, 0.66f, 0.24f));
            mats["oldwood"] = MaterialLibrary.Cloth(new Color(0.46f, 0.37f, 0.29f)); mats["brown"] = MaterialLibrary.Cloth(new Color(0.55f, 0.43f, 0.33f)); mats["beige"] = MaterialLibrary.Cloth(new Color(0.78f, 0.73f, 0.64f)); mats["curtain"] = MaterialLibrary.Cloth(new Color(0.82f, 0.83f, 0.82f));
            for (int i = 0; i < 2; i++) { Texture2D em; Texture2D tx = Wall(i == 0 ? new Color(0.62f, 0.49f, 0.37f) : new Color(0.80f, 0.75f, 0.66f), i, out em); Material al = MaterialLibrary.AddFacadeTexture("ortAlley" + i, tx, em, new Color(1f, 0.78f, 0.48f)); mats[i == 0 ? "wallBrown" : "wallBeige"] = al; RealWall(al); }
            FacadeMaterials(); CitySurfaces();
            mats["lamp"] = MaterialLibrary.Neon(new Color(1f, 0.86f, 0.6f), "ortlamp");
            for (int i = 0; i < Pastel.Length; i++)
            {
                Texture2D em; Texture2D tx = Wall(Pastel[i], i, out em);
                mats["wall" + i] = MaterialLibrary.AddFacadeTexture("ort" + i, tx, em, new Color(1f, 0.78f, 0.48f)); RealWall(mats["wall" + i]);
            }
        }

        /// <summary>Real computers: photo textures on stone, plaster, tiles and paving, and leaves instead of green lumps. Copies, because the same colours also dress people.</summary>
        void CitySurfaces()
        {
            if (!MaterialLibrary.Fancy) return;
            foreach (string k in new[] { "stone tas .45 .8 .5", "plinth tas .45 .85 .5", "cream siva .45 .7 .4", "pink siva .45 .7 .4", "tile kiremit .55 .9 .84", "wood ahsap .5 .8 .5", "oldwood ahsap .5 .9 .5", "brown ahsap .5 .8 .4", "beige siva .45 .7 .4", "trunk kabuk .7 .9 .25", "hill cim .12 .9 .85", "turf cim .5 .9 .8", "soil kum .4 .8 .8", "sand kum .3 .8 .8" })
            { string[] q = k.Split(' '); mats[q[0]] = MaterialLibrary.City(new Material(mats[q[0]]), q[1], F("0" + q[2]), F("0" + q[3]), F("0" + q[4])); }
            foreach (string k in new[] { "pave", "cobble", "walk" }) MaterialLibrary.City(mats[k], k == "cobble" ? "tas" : "beton", 0.4f, 0.6f, 0.6f);
            for (int i = 0; i < 3; i++) mats["leaf" + i] = MaterialLibrary.Leaves(mats["leaf" + i].GetColor("_BaseColor"));
        }
        void RealWall(Material m) { if (MaterialLibrary.Fancy && lastWall != null) MaterialLibrary.CityWall(m, lastWall, lastPane, 256, "siva", 0.45f, 0.75f); }
        static Color32[] lastWall; static bool[] lastPane;

        bool wintry;
        /// <summary>Snow on the streets, roofs, trees and lawns of Ortaköy while winter mode is on.</summary>
        void WinterMaterials()
        {
            if (wintry) return; wintry = true;
            MaterialLibrary.Snowy(mats["pave"], 1f, Stones(new Color(0.60f, 0.58f, 0.55f), 4, 4, false, 0.8f)); MaterialLibrary.Snowy(mats["cobble"], 1f, Stones(new Color(0.42f, 0.41f, 0.40f), 8, 12, true, 0.68f));
            MaterialLibrary.Snowy(mats["walk"], 1f, Stones(new Color(0.70f, 0.68f, 0.64f), 4, 8, true, 0.78f)); MaterialLibrary.Snowy(mats["apron"], 1f, Stones(new Color(0.6f, 0.6f, 0.58f), 2, 2, false, 0.75f));
            foreach (string k in new[] { "tile:0.86", "lead:0.5", "leaf0:0.74", "leaf1:0.7", "leaf2:0.66", "schedge:0.66", "hill:0.88", "turf:0.9", "soil:0.85", "sand:0.9", "rubber:0.8", "rubber2:0.8", "flower:0.6" })
            {
                string[] p = k.Split(':'); Material m; if (!mats.TryGetValue(p[0], out m)) continue;
                mats[p[0]] = MaterialLibrary.Snowy(new Material(m), F(p[1]));   // a copy: the same colour also dresses people
            }
        }

        static Texture2D Stones(Color c, int cols, int rows, bool stagger, float snow = 0f)
        {
            const int S = 256; Color32[] px = new Color32[S * S]; System.Random r = new System.Random(cols * 31 + rows);
            float[] tone = new float[cols * rows]; for (int i = 0; i < tone.Length; i++) tone[i] = 0.88f + 0.2f * (float)r.NextDouble();
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                int row = y * rows / S; float fy = (y * rows / (float)S) % 1f;
                float xx = x * cols / (float)S + (stagger && row % 2 == 1 ? 0.5f : 0f); int col = (int)xx % cols; float fx = xx % 1f;
                bool gap = fy < 0.05f * rows / 8f || fx < 0.04f * cols / 8f;
                Color q = c * (gap ? 0.68f : tone[row * cols + col] * (0.97f + 0.06f * (float)r.NextDouble())); if (snow > 0f) { float lie = snow * (gap ? 0.8f : 0.92f + 0.6f * (tone[row * cols + col] - 0.98f)); q = Color.Lerp(q, new Color(0.85f, 0.88f, 0.94f), lie); }
                q.a = 1f; px[y * S + x] = q;
            }
            return Tex(px, S);
        }
        static Texture2D Tex(Color32[] px, int s)
        {
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels32(px); t.Apply(true, true); return t;
        }

        /// <summary>2 x 2 windows (6.4 m x 6.2 m): frames, sills, wrought-iron grilles, curtains, a floor moulding.</summary>
        static Texture2D Wall(Color c, int seed, out Texture2D emit, bool grille = false)
        {
            const int S = 256; Color32[] a = new Color32[S * S], e = new Color32[S * S]; System.Random r = new System.Random(seed * 77 + 5); lastPane = new bool[S * S];
            Color frame = seed % 3 == 0 ? new Color(0.35f, 0.24f, 0.17f) : new Color(0.95f, 0.95f, 0.93f), trim = Color.Lerp(c, Color.white, 0.55f);
            Color32 black = new Color32(0, 0, 0, 255);
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                int ix = x / 128, iy = y / 128; int u = x % 128, v = y % 128;   // 3.2 m x 3.1 m, 40 px = 1 m
                Color q = c * (0.97f + 0.05f * (float)r.NextDouble() - (v < 6 ? 0.05f : 0f)); Color em = Color.black;
                if (v > 121) q = trim * 0.97f;
                int wx = u - 64, wy = v - 36;   // window 1.3 x 1.75 m
                if (Mathf.Abs(wx) < 33 && wy > -9 && wy < 79) q = trim;                      // surround
                if (Mathf.Abs(wx) < 37 && wy > -9 && wy < -3) q = trim * 0.86f;              // sill
                if (Mathf.Abs(wx) < 26 && wy >= 0 && wy < 70)
                {
                    bool fr = Mathf.Abs(wx) > 22 || wy < 4 || wy > 65 || Mathf.Abs(wx) < 2 || Mathf.Abs(wy - 46) < 2;
                    int k = ix + iy * 2 + seed;
                    Color gl = Color.Lerp(new Color(0.13f, 0.18f, 0.23f), new Color(0.30f, 0.38f, 0.45f), wy / 70f);
                    if (k % 3 != 0 && Mathf.Abs(wx) > 11) gl = Color.Lerp(gl, new Color(0.9f, 0.88f, 0.82f), 0.75f);   // curtains
                    if (k % 5 == 1 && wy > 34) gl = new Color(0.82f, 0.8f, 0.74f);                                      // blind half down
                    q = fr ? frame : gl;
                    lastPane[y * S + x] = !fr && gl.r < 0.5f; if (!fr && (k * 7) % 4 != 1) em = new Color(0.85f, 0.85f, 0.85f);
                    if (grille && (wx % 7 == 0 || wy % 23 == 2)) { q = new Color(0.08f, 0.08f, 0.09f); em = Color.black; }
                }
                q.a = 1f; em.a = 1f; a[y * S + x] = q; e[y * S + x] = em.r > 0f ? (Color32)em : black;
            }
            lastWall = a; emit = Tex(e, S); return Tex(a, S);
        }

        // ---------------------------------------------------------------- ground
        IEnumerator Terrain()
        {
            for (int j = 0; j < nz - 1; j++) for (int i = 0; i < nx - 1; i++)
            {
                int c = cls[j * (nx - 1) + i];
                if (i == 0 && Rest) yield return null;
                if (c == 2) continue;
                float x = gx0 + i * st, z = gz0 + j * st;
                Vector3 a = new Vector3(x, hgt[j * nx + i], z), b = new Vector3(x + st, hgt[j * nx + i + 1], z), d = new Vector3(x + st, hgt[(j + 1) * nx + i + 1], z + st), e = new Vector3(x, hgt[(j + 1) * nx + i], z + st);
                Part m = M(c == 1 ? "grass" : "pave", a, true); float s = c == 1 ? 8f : 2.5f;
                Flat(m, a, b, d, s); Flat(m, a, d, e, s);
            }
            // green hills beyond the edge of the data, so that the horizon is land and not a void
            Skirt(0, nz - 1, 1, 0, nx, new Vector3(0f, 0f, 1f)); Skirt(0, 0, 0, 1, nz, new Vector3(-1f, 0f, 0f)); Skirt(nx - 1, 0, 0, 1, nz, new Vector3(1f, 0f, 0f)); Skirt(0, 0, 1, 0, nx, new Vector3(0f, 0f, -1f));
            
        }
        void Skirt(int i, int j, int di, int dj, int n, Vector3 o)
        {
            Part m = M("hill", new Vector3(99999f, 0f, 0f), false);
            const int Step = 8;
            for (int k = 0; k + Step < n; k += Step)
            {
                int i0 = i + di * k, j0 = j + dj * k, i1 = i + di * (k + Step), j1 = j + dj * (k + Step);
                float h0 = hgt[j0 * nx + i0], h1 = hgt[j1 * nx + i1];
                if (h0 < 0f || h1 < 0f) continue;
                Vector3 a = new Vector3(gx0 + i0 * st, h0, gz0 + j0 * st), b = new Vector3(gx0 + i1 * st, h1, gz0 + j1 * st);
                for (int r = 0; r < 4; r++)
                {
                    float d = 180f + r * 120f;
                    Vector3 a2 = a + o * d, b2 = b + o * d;
                    a2.y = Mathf.Max(2f, h0 + Mathf.Sin(a2.x * 0.006f + a2.z * 0.004f) * 22f + r * 8f); b2.y = Mathf.Max(2f, h1 + Mathf.Sin(b2.x * 0.006f + b2.z * 0.004f) * 22f + r * 8f);
                    Flat(m, a, b, b2, 8f); Flat(m, a, b2, a2, 8f);
                    if (r < 3) for (int q = 0; q < 2; q++)
                    {
                        Vector3 c = Vector3.Lerp(Vector3.Lerp(a, b, R(0.1f, 0.9f)), Vector3.Lerp(a2, b2, 0.5f), R(0.3f, 0.9f)); float h = R(8f, 18f);
                        Box(M(rnd.Next(2) == 0 ? "cream" : "pink", new Vector3(99999f, 0f, 0f), false), c + Vector3.up * h * 0.3f, new Vector3(R(9f, 16f), h, R(9f, 16f)), R(0f, 90f));
                    }
                    a = a2; b = b2;
                }
            }
        }

        static readonly float[] Lift = { 0.2f, 0.17f, 0.14f, 0.11f, 0.08f, 0.09f };
        IEnumerator Roads()
        {
            foreach (Road r in roads)
            {
                if (r.hidden) continue; if (Rest) yield return null;
                string mat = r.kind <= 1 ? "road" : r.kind == 2 ? (r.w > 5f && !r.name.StartsWith("Çevirmeci") ? "road" : "cobble") : r.kind == 3 ? "cobble" : "walk";
                float lift = Lift[r.kind], hw = r.w * 0.5f; int across = Mathf.Max(1, Mathf.CeilToInt(r.w / 2.2f));
                List<Vector2> pts = new List<Vector2>();
                for (int i = 1; i < r.p.Length; i++)
                {
                    float l = (r.p[i] - r.p[i - 1]).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(l / 2.4f));
                    for (int k = i == 1 ? 0 : 1; k <= n; k++) pts.Add(Vector2.Lerp(r.p[i - 1], r.p[i], k / (float)n));
                }
                Vector2[] side = new Vector2[pts.Count];
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector2 d0 = i > 0 ? (pts[i] - pts[i - 1]).normalized : Vector2.zero, d1 = i < pts.Count - 1 ? (pts[i + 1] - pts[i]).normalized : Vector2.zero;
                    Vector2 d = (d0 + d1).normalized; if (d == Vector2.zero) d = d1;
                    side[i] = new Vector2(d.y, -d.x) / Mathf.Max(0.6f, d0 == Vector2.zero || d1 == Vector2.zero ? 1f : Mathf.Sqrt((1f + Vector2.Dot(d0, d1)) * 0.5f));
                }
                for (int i = 1; i < pts.Count; i++)
                {
                    Part m = M(mat, V(pts[i], 0f), true); float uv = r.kind <= 1 ? 6f : 2.6f;
                    for (int k = 0; k < across; k++)
                    {
                        float o0 = -hw + r.w * k / across, o1 = -hw + r.w * (k + 1) / across;
                        Vector3 a = On(pts[i - 1] + side[i - 1] * o0, lift), b = On(pts[i - 1] + side[i - 1] * o1, lift), c = On(pts[i] + side[i] * o1, lift), d = On(pts[i] + side[i] * o0, lift);
                        Flat(m, a, b, c, uv); Flat(m, a, c, d, uv);
                    }
                    if (r.kind == 1 && r.w > 6f && i % 3 == 0)   // dashed centre line
                    {
                        Vector3 a = On(pts[i - 1] - side[i - 1] * 0.07f, lift + 0.02f), b = On(pts[i - 1] + side[i - 1] * 0.07f, lift + 0.02f), c = On(pts[i] + side[i] * 0.07f, lift + 0.02f), d = On(pts[i] - side[i] * 0.07f, lift + 0.02f);
                        Part l = M("line", a, false); Flat(l, a, b, c, 1f); Flat(l, a, c, d, 1f);
                    }
                    if (r.kind == 1 || (r.kind == 2 && r.w > 5f)) for (int s = -1; s <= 1; s += 2)   // raised pavements
                    {
                        Vector2 p0 = pts[i - 1] + side[i - 1] * (s * hw), p1 = pts[i] + side[i] * (s * hw), q0 = pts[i - 1] + side[i - 1] * (s * (hw + 1.8f)), q1 = pts[i] + side[i] * (s * (hw + 1.8f));
                        if (OnRoad((p0 + q0) * 0.5f, r, 0.7f) || OnRoad((p1 + q1) * 0.5f, r, 0.7f)) continue;
                        float up = lift + 0.08f; Part w = M("walk", V(p0, 0f), true);
                        Vector3 a = On(p0, up), b = On(q0, up), c = On(q1, up), d = On(p1, up);
                        Flat(w, a, b, c, 1.6f); Flat(w, a, c, d, 1.6f);
                        Vector3 inw = V(-side[i] * s, 0f);
                        Quad(M("stone", a, false), a + Vector3.down * 0.3f, d + Vector3.down * 0.3f, d, a, Vector2.zero, Vector2.one, inw);   // the kerb is only looks: cars roll over it
                    }
                }
                // lamps on the lit streets
                if (r.kind >= 1 && r.kind <= 3 && !r.bridge)
                {
                    float acc = 8f;
                    for (int i = 1; i < pts.Count; i++)
                    {
                        acc += (pts[i] - pts[i - 1]).magnitude;
                        if (acc < 26f) continue;
                        Vector2 p = pts[i] + side[i] * (hw + 0.35f);
                        if (OnRoad(p, r, 0.4f)) continue;
                        acc = 0f; Lamp(p, -side[i].normalized);
                    }
                }
            }
        }
        Vector3 On(Vector2 p, float lift) { float oy; if (Over(p, out oy)) return new Vector3(p.x, oy + lift, p.y); return new Vector3(p.x, Land(p.x, p.y) + lift, p.y); }

        void Lamp(Vector2 p, Vector2 dir)
        {
            Vector3 b = On(p, 0f); Part m = M("iron", b, false);
            Box(m, b + Vector3.up * 2.2f, new Vector3(0.1f, 4.6f, 0.1f)); Box(m, b + Vector3.up * 0.3f, new Vector3(0.24f, 0.6f, 0.24f));
            Vector3 d = V(dir, 0f);
            lamps.Add(b + Vector3.up * 4f + d * 0.7f);
            OBox(m, b + Vector3.up * 4.45f + d * 0.35f, d * 0.4f, Vector3.up * 0.03f, Vector3.Cross(d, Vector3.up) * 0.03f);
            Box(M("lamp", b, false), b + Vector3.up * 4.25f + d * 0.7f, new Vector3(0.24f, 0.34f, 0.24f));
        }

        // ---------------------------------------------------------------- shore
        void Quay()
        {
            for (int i = 1; i < coast.Length; i++)
            {
                Vector2 a = coast[i - 1], b = coast[i], d = (b - a).normalized, n = new Vector2(-d.y, d.x), mid = (a + b) * 0.5f;
                if ((b - a).sqrMagnitude < 0.04f) continue;
                if (Height(mid.x + n.x * 14f, mid.y + n.y * 14f) < Height(mid.x - n.x * 14f, mid.y - n.y * 14f)) n = -n;   // n points inland
                const float Top = 1.42f;
                Vector3 a0 = V(a - d * 0.4f, Top), b0 = V(b + d * 0.4f, Top), a1 = V(a - d * 2f + n * 9f, Top), b1 = V(b + d * 2f + n * 9f, Top);
                Part m = M("walk", V(mid, 0f), true);
                Flat(m, a0, b0, b1, 1.6f); Flat(m, a0, b1, a1, 1.6f);
                Quad(M("stone", V(mid, 0f), true), a0 + Vector3.down * 6f, b0 + Vector3.down * 6f, b0, a0, Vector2.zero, Vector2.one, V(-n, 0f));
                float len = (b - a).magnitude;
                for (float t = 1f; t < len; t += 6f) Lathe(M("iron", V(mid, 0f), false), V(a + d * t + n * 0.5f, Top), new[] { new Vector2(0.16f, 0f), new Vector2(0.12f, 0.35f), new Vector2(0.22f, 0.4f), new Vector2(0.2f, 0.52f), new Vector2(0f, 0.55f) }, 8);
            }
            // the ferry pier (İskele)
            Vector3 p0 = new Vector3(334f, 1.3f, -392f), p1 = new Vector3(351f, 1.3f, -423f), dir = (p1 - p0).normalized, rt = Vector3.Cross(Vector3.up, dir);
            Vector3 c = (p0 + p1) * 0.5f;
            OBox(M("walk", c, true), c + Vector3.up * 0.0f, rt * 3f, Vector3.up * 0.2f, dir * (p1 - p0).magnitude * 0.5f);
            for (int i = 0; i < 6; i++) for (int s = -1; s <= 1; s += 2) Box(M("iron", c, false), Vector3.Lerp(p0, p1, 0.35f + i * 0.125f) + rt * s * 2.7f + Vector3.down * 1.6f, new Vector3(0.35f, 4f, 0.35f));
            Vector3 k = Vector3.Lerp(p0, p1, 0.45f) + rt * 0.9f;   // shelter
            OBox(M("tile", c, false), k + Vector3.up * 3.1f, rt * 2.2f, Vector3.up * 0.12f, dir * 4f);
            for (int i = -1; i <= 1; i += 2) for (int s = -1; s <= 1; s += 2) Box(M("white", c, true), k + rt * s * 1.9f + dir * i * 3.6f + Vector3.up * 1.6f, new Vector3(0.16f, 3f, 0.16f));
        }

        // ---------------------------------------------------------------- houses
        IEnumerator Houses()
        {
            int id = 0;
            List<House> all = houses; if (GInput.Light) { all = new List<House>(houses); all.Sort((a, b) => { int k = Mathf.FloorToInt(a.p[0].x / Chunk).CompareTo(Mathf.FloorToInt(b.p[0].x / Chunk)); if (k == 0) k = Mathf.FloorToInt(a.p[0].y / Chunk).CompareTo(Mathf.FloorToInt(b.p[0].y / Chunk)); if (k == 0) k = a.p[0].x.CompareTo(b.p[0].x); return k != 0 ? k : a.p[0].y.CompareTo(b.p[0].y); }); }
            foreach (House h in all)
            {
                id++; if (Rest) yield return null; if (Full) { IEnumerator e = Flush(); while (e.MoveNext()) yield return null; }
                if (h.kind == 1 || h.name == TesrifatciName || IsSchool(h)) continue;
                if (h.kind == 4) { Kosk(h); continue; }
                int n = h.p.Length; float lo = 1e9f, hi = -1e9f, sum = 0f; Vector2 cen = Vector2.zero;
                foreach (Vector2 q in h.p) { float y = Land(q.x, q.y); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); sum += y; cen += q; }
                cen /= n;
                float bas = Mathf.Max(sum / n, hi - 1.4f), top = bas + h.floors * 3.1f + 0.45f;
                Vector3 c = V(cen, 0f);
                string wall = h.kind == 2 ? "cream" : "wall" + ((id * 7 + (int)Mathf.Abs(cen.x)) % Pastel.Length);
                wall = AlleyWall(h.p) ?? wall;
                Part w = M(wall, c, true), pl = M("plinth", c, true);
                bool balc = rnd.NextDouble() < 0.4 && h.kind == 0 && AlleyWall(h.p) == null;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = h.p[i], b = h.p[(i + 1) % n]; float len = (b - a).magnitude;
                    if (len < 0.05f) continue;
                    Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); Vector3 on = V(o, 0f);
                    float bays = len < 2f ? 0f : Mathf.Max(1f, Mathf.Round(len / 3.2f));
                    bool street = (h.mask & (1 << Mathf.Min(i, 30))) != 0 && len >= 4f;
                    if (bays > 0f && Painted(wall)) Front(h, id, i, a, d, o, len, (int)bays, bas, top, wall, c, street, balc);
                    else Quad(w, V(a, bas), V(b, bas), V(b, top), V(a, top), bays > 0f ? Vector2.zero : new Vector2(0.01f, 0.02f), bays > 0f ? new Vector2(bays * 0.5f, (top - bas) / 6.2f) : new Vector2(0.02f, 0.06f), on);
                    if (lo - 0.8f < bas) Quad(pl, V(a, lo - 1f), V(b, lo - 1f), V(b, bas), V(a, bas), Vector2.zero, Vector2.one, on);
                    if ((h.mask & (1 << Mathf.Min(i, 30))) == 0 || len < 4f || h.kind == 2) continue;
                    // cornice, and iron balconies on some fronts
                    if (Slim) Quad(M("white", c, false), V(a + o * 0.1f, top - 0.24f), V(b + o * 0.1f, top - 0.24f), V(b + o * 0.1f, top + 0.03f), V(a + o * 0.1f, top + 0.03f), Vector2.zero, Vector2.one, on);
                    else OBox(M("white", c, false), V((a + b) * 0.5f + o * 0.12f, top - 0.1f), V(d * (len * 0.5f + 0.1f), 0f), Vector3.up * 0.13f, on * 0.16f);
                    // street door
                    if (len > 5f && i % 2 == id % 2 && AlleyWall(h.p) == null)
                    {
                        Vector2 m = a + d * (len * 0.5f / bays + (bays > 1f ? len / bays * 0.5f : 0f)); float gy = Land(m.x + o.x, m.y + o.y) + 0.12f;
                        if (!spots.Exists(s => (s.p - m).sqrMagnitude < (s.w * 0.5f + 1.2f) * (s.w * 0.5f + 1.2f)))
                        {
                            OBox(M("white", c, false), V(m + o * 0.03f, gy + 1.2f), V(d * 0.75f, 0f), Vector3.up * 1.3f, on * 0.05f);
                            OBox(M(id % 3 == 0 ? "blue" : "iron", c, false), V(m + o * 0.06f, gy + 1.1f), V(d * 0.58f, 0f), Vector3.up * 1.12f, on * 0.05f);
                        }
                    }
                }
                Roof(h, top, c, cen, id);
                if (h.kind == 2) Worship(h, top, cen, c);
            }
            PickBalconies();
        }

        void Roof(House h, float top, Vector3 c, Vector2 cen, int id)
        {
            if (h.p.Length == 4 && id % 5 != 0)
            {
                Vector2[] q = h.p; bool longA = (q[1] - q[0]).magnitude > (q[2] - q[1]).magnitude;
                Vector2 m0 = longA ? (q[1] + q[2]) * 0.5f : (q[0] + q[1]) * 0.5f, m1 = longA ? (q[3] + q[0]) * 0.5f : (q[2] + q[3]) * 0.5f;
                Vector3 r0 = V(Vector2.Lerp(m0, m1, 0.28f), top + 1.9f), r1 = V(Vector2.Lerp(m1, m0, 0.28f), top + 1.9f);
                Vector3[] e = new Vector3[4];
                for (int i = 0; i < 4; i++) e[i] = V(q[i] + (q[i] - cen).normalized * 0.45f, top - 0.02f);
                Part t = M("tile", c, true); Vector2 z = Vector2.zero; Vector3 u = Vector3.up;
                if (longA) { Tri(t, e[1], e[2], r0, z, z, z, u); Tri(t, e[3], e[0], r1, z, z, z, u); Tri(t, e[0], e[1], r0, z, z, z, u); Tri(t, e[0], r0, r1, z, z, z, u); Tri(t, e[2], e[3], r1, z, z, z, u); Tri(t, e[2], r1, r0, z, z, z, u); }
                else { Tri(t, e[0], e[1], r0, z, z, z, u); Tri(t, e[2], e[3], r1, z, z, z, u); Tri(t, e[1], e[2], r1, z, z, z, u); Tri(t, e[1], r1, r0, z, z, z, u); Tri(t, e[3], e[0], r0, z, z, z, u); Tri(t, e[3], r0, r1, z, z, z, u); }
                Box(M("pink", c, false), V(Vector2.Lerp(cen, q[0], 0.4f), top + 1.6f), new Vector3(0.7f, 1.8f, 0.7f));   // chimney
                return;
            }
            Part m = M(id % 3 == 0 ? "tile" : "flat", c, true);
            List<int> ix = new List<int>(); for (int i = 0; i < h.p.Length; i++) ix.Add(i);
            int guard = 0;
            while (ix.Count > 2 && guard++ < 600)   // ear clipping
            {
                bool cut = false;
                for (int i = 0; i < ix.Count && !cut; i++)
                {
                    Vector2 a = h.p[ix[(i + ix.Count - 1) % ix.Count]], b = h.p[ix[i]], d = h.p[ix[(i + 1) % ix.Count]];
                    if (Cross(b - a, d - b) < 0f && ix.Count > 3) continue;
                    bool ear = true;
                    foreach (int k in ix) { Vector2 p = h.p[k]; if (p != a && p != b && p != d && Cross(b - a, p - a) >= 0f && Cross(d - b, p - b) >= 0f && Cross(a - d, p - d) >= 0f) { ear = false; break; } }
                    if (!ear) continue;
                    Flat(m, V(a, top), V(b, top), V(d, top), 4f); ix.RemoveAt(i); cut = true;
                }
                if (!cut) break;
            }
            for (int i = 0; i < 2; i++) Box(M("white", c, false), V(Vector2.Lerp(cen, h.p[i], 0.3f), top + 0.5f), new Vector3(1.2f, 1f, 0.9f));
        }
        static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        void Worship(House h, float top, Vector2 cen, Vector3 c)
        {
            if (h.name.Contains("Cami")) { Lathe(M("lead", c, false), V(cen, 0f), Dome(4.5f, 4f, top), 20); Minaret(cen + new Vector2(6f, 4f), Land(cen.x, cen.y), 24f, c); }
            else if (h.name.Contains("Kilise"))
            {
                Box(M("cream", c, false), V(cen, top + 2f), new Vector3(3.4f, 5f, 3.4f));
                Lathe(M("lead", c, false), V(cen, 0f), new[] { new Vector2(2.6f, top + 4.5f), new Vector2(0f, top + 8f) }, 4, 0.785f);
                Box(M("gold", c, false), V(cen, top + 8.7f), new Vector3(0.12f, 1.5f, 0.12f)); Box(M("gold", c, false), V(cen, top + 8.9f), new Vector3(0.8f, 0.12f, 0.12f));
            }
        }

        // ---------------------------------------------------------------- Büyük Mecidiye Camii
        void Minaret(Vector2 p, float g, float h, Vector3 c)
        {
            Lathe(M("cream", c, true), V(p, g), new[] { new Vector2(1.5f, -1f), new Vector2(1.5f, h * 0.2f), new Vector2(0.95f, h * 0.26f), new Vector2(0.85f, h * 0.66f), new Vector2(1.5f, h * 0.69f), new Vector2(1.55f, h * 0.73f), new Vector2(0.75f, h * 0.73f), new Vector2(0.7f, h * 0.84f) }, 14);
            Lathe(M("lead", c, false), V(p, g), new[] { new Vector2(0.95f, h * 0.84f), new Vector2(0f, h) }, 14);
            Lathe(M("gold", c, false), V(p, g), new[] { new Vector2(0.09f, h - 0.2f), new Vector2(0.22f, h + 0.5f), new Vector2(0.05f, h + 0.9f), new Vector2(0.14f, h + 1.2f), new Vector2(0f, h + 1.8f) }, 8);
        }

        void Mosque()
        {
            Vector3 a = new Vector3(0.63f, 0f, -0.777f), b = new Vector3(0.777f, 0f, 0.63f), up = Vector3.up;   // a: to the sea, b: along the shore
            Vector3 c = new Vector3(453f, 1.4f, -419f), ck = c;
            Part cr = M("cream", ck, true), pk = M("pink", ck, false), gl = M("glass", ck, false), st2 = M("stone", ck, true), wh = M("white", ck, false), ld = M("lead", ck, false), gd = M("gold", ck, false);
            const float W = 10.5f, H = 17f;
            OBox(st2, c + up * 0.4f, a * (W + 2f), up * 0.9f, b * (W + 2f));
            OBox(cr, c + up * (H * 0.5f + 1f), a * W, up * H * 0.5f, b * W);
            Vector3[] f = { a, -a, b, -b };
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = f[i], t = Vector3.Cross(up, n);
                OBox(pk, c + n * (W + 0.1f) + up * 9.6f, t * W, up * 0.3f, n * 0.25f); OBox(wh, c + n * (W + 0.1f) + up * (H + 0.8f), t * (W + 0.5f), up * 0.45f, n * 0.5f);
                for (int k = -1; k <= 1; k++)   // three tall arched windows on two levels, the baroque columns between them
                {
                    Vector3 w = c + n * (W + 0.06f) + t * (k * 6f);
                    OBox(wh, w + up * 5.2f, t * 1.75f, up * 3.1f, n * 0.08f); OBox(gl, w + up * 5.1f, t * 1.35f, up * 2.7f, n * 0.16f); Arch(gl, w + up * 7.8f + n * 0.17f, t, up, n, 1.35f);
                    OBox(wh, w + up * 13f, t * 1.75f, up * 2.6f, n * 0.08f); OBox(gl, w + up * 12.6f, t * 1.35f, up * 1.9f, n * 0.16f); Arch(gl, w + up * 14.5f + n * 0.17f, t, up, n, 1.35f);
                    for (int s = -1; s <= 1; s += 2) OBox(wh, w + t * s * 2.4f + n * 0.2f + up * 5.4f, t * 0.28f, up * 4f, n * 0.28f);
                }
            }
            for (int i = 0; i < 4; i++)   // corner weight towers
            {
                Vector3 q = c + f[i / 2] * (W - 0.6f) + (i % 2 == 0 ? b : -b) * (W - 0.6f);
                OBox(cr, q + up * (H + 2.2f), a * 1.5f, up * 1.6f, b * 1.5f); Lathe(ld, q, Dome(1.7f, 1.8f, H + 3.8f), 12);
            }
            Lathe(cr, c, new[] { new Vector2(9.4f, H + 1f), new Vector2(9.4f, H + 3.6f), new Vector2(8.9f, H + 3.7f) }, 28);
            Lathe(ld, c, Dome(9f, 7.2f, H + 3.6f), 28);
            Lathe(gd, c, new[] { new Vector2(0.12f, H + 10.6f), new Vector2(0.45f, H + 11.4f), new Vector2(0.1f, H + 12f), new Vector2(0.28f, H + 12.6f), new Vector2(0f, H + 13.6f) }, 10);
            // the sultan's pavilion and the double stair on the landward side
            Vector3 h = c - a * 19f;
            OBox(cr, h + up * 5.5f, a * 8.6f, up * 5.5f, b * 13f); OBox(wh, h + up * 11.1f, a * 9f, up * 0.35f, b * 13.4f); OBox(ld, h + up * 11.8f, a * 7f, up * 0.5f, b * 11f);
            for (int s = -1; s <= 1; s += 2) for (int k = -3; k <= 3; k++)
            {
                for (int fl = 0; fl < 2; fl++) { Vector3 w = h - a * 8.65f + b * (k * 3.5f) + up * (3f + fl * 5f); if (k == 0 && fl == 0) continue; if (s < 0) { OBox(wh, w, b * 0.95f, up * 1.6f, a * 0.06f); OBox(gl, w, b * 0.7f, up * 1.35f, a * 0.12f); } }
                if (Mathf.Abs(k) < 3) for (int fl = 0; fl < 2; fl++) { Vector3 w = h + b * s * 13.05f + a * (k * 3.1f) + up * (3f + fl * 5f); OBox(wh, w, a * 0.95f, up * 1.6f, b * 0.06f); OBox(gl, w, a * 0.7f, up * 1.35f, b * 0.12f); }
            }
            OBox(M("trunk", ck, false), h - a * 8.7f + up * 2.4f, b * 1.1f, up * 1.9f, a * 0.14f); OBox(wh, h - a * 8.66f + up * 2.6f, b * 1.5f, up * 2.3f, a * 0.1f);
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 6; k++) OBox(wh, h - a * (9.4f + 0.0f) + b * s * (1.4f + k * 0.42f) + up * (0.35f + (5 - k) * 0.09f), b * 0.21f, up * (0.35f + (5 - k) * 0.09f), a * 0.8f);
            Minaret(new Vector2(h.x, h.z) + new Vector2(a.x, a.z) * 9.2f + new Vector2(b.x, b.z) * 11.5f, 1.4f, 37f, ck); Minaret(new Vector2(h.x, h.z) + new Vector2(a.x, a.z) * 9.2f - new Vector2(b.x, b.z) * 11.5f, 1.4f, 37f, ck);
            // white railing between the court and the square
            Vector3 r0 = h - a * 14f - b * 15f, r1 = h - a * 14f + b * 15f;
            for (int i = 0; i <= 30; i++) { if (i > 12 && i < 18) continue; Box(wh, Vector3.Lerp(r0, r1, i / 30f) + up * 0.6f, new Vector3(0.09f, 1.2f, 0.09f)); }
            for (int s = 0; s < 2; s++) OBox(M("white", ck, true), Vector3.Lerp(r0, r1, s == 0 ? 0.2f : 0.8f) + up * 1.15f, b * 6f, up * 0.05f, a * 0.05f);
        }
        static void Arch(Part m, Vector3 c, Vector3 t, Vector3 up, Vector3 n, float r)
        {
            for (int i = 0; i < 8; i++) { float a0 = i / 8f * Mathf.PI, a1 = (i + 1) / 8f * Mathf.PI; Tri(m, c, c + t * Mathf.Cos(a0) * r + up * Mathf.Sin(a0) * r, c + t * Mathf.Cos(a1) * r + up * Mathf.Sin(a1) * r, Vector2.zero, Vector2.zero, Vector2.zero, n); }
        }

        // ---------------------------------------------------------------- trees, square, opposite shore
        void Blob(string mat, Vector3 key, Vector3 c, float r)
        {
            Part m = M(mat, key, false); float y = R(0f, 6f); if (MaterialLibrary.Fancy && mats[mat].name == "Yaprak") { MaterialLibrary.Crown(rnd, c, new Vector3(r, r * 0.84f, r) * 1.1f, r > 1f ? 34 : 20, m.v, m.n, m.uv, m.t); return; }
            Lathe(m, c, new[] { new Vector2(0f, -r * 0.8f), new Vector2(r * 0.75f, -r * 0.5f), new Vector2(r, 0f), new Vector2(r * 0.72f, r * 0.55f), new Vector2(0f, r * 0.82f) }, 7, y);
        }
        IEnumerator Greenery()
        {
            int nth = 0; foreach (Vector2 t in trees)
            {
                if (Rest) yield return null; if (Full) { IEnumerator e = Flush(); while (e.MoveNext()) yield return null; } if (Slim && nth++ % 5 > 2) continue;
                if (Occupied(t, 0.9f)) continue;
                Vector3 g = On(t, 0f); float s = R(0.8f, 1.3f); int k = rnd.Next(10);
                if (k == 0)   // cypress
                {
                    Box(M("trunk", g, false), g + Vector3.up * 0.5f, new Vector3(0.25f, 1.2f, 0.25f));
                    if (MaterialLibrary.Fancy) { Part cy = M("leaf2", g, false); for (int q = 0; q < 5; q++) MaterialLibrary.Crown(rnd, g + Vector3.up * (1.6f + q * 1.75f) * s, new Vector3(1.15f - q * 0.19f, 1.35f, 1.15f - q * 0.19f) * s, 20, cy.v, cy.n, cy.uv, cy.t); continue; }
                    Lathe(M("leaf2", g, false), g, new[] { new Vector2(0.2f, 0.7f), new Vector2(1.1f * s, 2.4f * s), new Vector2(0.8f * s, 6f * s), new Vector2(0f, 10f * s) }, 7); continue;
                }
                Box(M("trunk", g, true), g + Vector3.up * 1.6f * s, new Vector3(0.36f * s, 3.6f * s, 0.36f * s), R(0f, 90f));
                string l = k < 5 ? "leaf0" : "leaf1"; if (Slim) { Blob(l, g, g + Vector3.up * 5f * s, 2.7f * s); continue; }
                Blob(l, g, g + Vector3.up * 4.9f * s, 2.3f * s); Blob(l, g, g + new Vector3(R(-1.4f, 1.4f), 4.1f * s, R(-1.4f, 1.4f)), 1.6f * s); Blob(l, g, g + new Vector3(R(-1.2f, 1.2f), 6.1f * s, R(-1.2f, 1.2f)), 1.5f * s);
            }
        }

        static readonly string[] StallSigns = { "KUMPİR", "WAFFLE", "KUMPİR", "GÖZLEME", "KUMPİR" };
        void Square()
        {
            Color[] cs = { UITheme.Amber, UITheme.Pink, new Color(0.3f, 0.75f, 0.4f), UITheme.Cyan, new Color(0.95f, 0.45f, 0.25f) };
            for (int i = 0; i < 5; i++)   // the kumpir row
            {
                Vector3 p = On(new Vector2(357.5f + i * 3.9f, -382.5f - i * 0.15f), 0.1f);
                GameObject k = CityProps.Kiosk(root, Vector3.zero, 0f, cs[i], StallSigns[i]);
                k.transform.localPosition = p; k.transform.localRotation = Quaternion.identity;
                stalls.Add(p + new Vector3(0f, 0f, -2.2f));
            }
            for (int i = 0; i < 6; i++)   // craft market tents on the square
            {
                Vector3 p = On(new Vector2(421f + (i % 3) * 4.2f, -388f - (i / 3) * 5f), 0.1f); Part w = M(i % 2 == 0 ? "white" : "blue", p, false);
                for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Box(M("iron", p, false), p + new Vector3(a * 1.3f, 1.2f, b * 1.3f), new Vector3(0.06f, 2.4f, 0.06f));
                Lathe(w, p, new[] { new Vector2(2.1f, 2.2f), new Vector2(2.1f, 2.5f), new Vector2(0f, 3.5f) }, 4, 0.785f);
                Box(M("trunk", p, true), p + Vector3.up * 0.45f, new Vector3(2.2f, 0.9f, 0.9f));
                for (int q = 0; q < 6; q++) Box(M(q % 3 == 0 ? "gold" : q % 3 == 1 ? "red" : "blue", p, false), p + new Vector3(-0.9f + q * 0.36f, 0.97f, R(-0.25f, 0.25f)), new Vector3(0.2f, 0.12f, 0.2f), R(0f, 90f));
            }
            for (int i = 0; i < 6; i++) MeshFactory.Bench(null, Offset + On(new Vector2(399.6f + i * 4.4f, -390.2f - i * 4.2f), 0.14f), 135f).transform.SetParent(root, true);
            for (int i = 0; i < 7; i++)   // cafe tables by the water
            {
                Vector2 p = new Vector2(352f + i * 5.2f, -390.5f + i * 0.35f);
                GameObject u = MeshFactory.Umbrella(root, Vector3.zero, i % 2 == 0 ? new Color(0.9f, 0.9f, 0.86f) : new Color(0.75f, 0.2f, 0.18f)); u.transform.localPosition = On(p, 0.1f);
                Vector3 g = On(p, 0.1f); Lathe(M("trunk", g, true), g, new[] { new Vector2(0.06f, 0f), new Vector2(0.06f, 0.7f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.77f), new Vector2(0f, 0.77f) }, 10);
                for (int s = -1; s <= 1; s += 2) Box(M("white", g, false), g + new Vector3(s * 0.95f, 0.24f, 0f), new Vector3(0.42f, 0.48f, 0.42f));
            }
        }

        // ---------------------------------------------------------------- separate objects
        void Boats()
        {
            GameObject w = new GameObject("Bogaz");   // its own water plane: the Los Angeles ocean ends far to the north
            w.transform.SetParent(root, false); w.transform.localPosition = new Vector3(1500f, Swimmers.SeaTop, -1700f);
            w.AddComponent<MeshFilter>().sharedMesh = MeshFactory.PlaneMesh(9600f, 9600f, 480f, 480f); w.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Water;
            // the ferry lies at the head of the pier, bow to the Bosphorus; the pier is on its right
            Vector3 d = (new Vector3(351f, 0f, -423f) - new Vector3(334f, 0f, -392f)).normalized, rt = Vector3.Cross(Vector3.up, d);
            Ferry.Create(root, Offset + new Vector3(351f, 0f, -423f) + d * (-1.6f - Ferry.DoorZ) - rt * 9.7f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, true);
            Vector2[] at = { new Vector2(318f, -424f), new Vector2(400f, -410f), new Vector2(420f, -432f), new Vector2(430f, -446f), new Vector2(508f, -440f) };
            for (int i = 0; i < at.Length; i++)
            {
                Transform b = new GameObject("Sandal").transform; b.SetParent(root, false); b.localPosition = new Vector3(at[i].x, -0.05f, at[i].y); b.localRotation = Quaternion.Euler(0f, 130f + i * 17f, 0f);
                MeshFactory.Box(b, "Hull", new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.9f, 7f), mats["white"]); MeshFactory.Box(b, "Stripe", new Vector3(0f, 0.6f, 0f), new Vector3(2.3f, 0.15f, 7.1f), mats[i % 2 == 0 ? "blue" : "red"]); MeshFactory.Box(b, "Cabin", new Vector3(0f, 1.2f, -0.6f), new Vector3(1.6f, 1.2f, 2.4f), mats["cream"]);
            }
        }

        void StreetPlates()
        {
            HashSet<string> done = new HashSet<string>(); Material blue = MaterialLibrary.Cloth(new Color(0.07f, 0.2f, 0.5f));
            foreach (Road r in roads)
            {
                if (r.hidden || r.name == "" || r.kind == 0 || r.kind > 3 || !done.Add(r.name)) continue;
                int m = r.p.Length / 2; Vector2 a = r.p[Mathf.Max(0, m - 1)], b = r.p[m], d = (b - a).normalized, n = new Vector2(d.y, -d.x), p = Vector2.Lerp(a, b, 0.5f) + n * (r.w * 0.5f + 0.5f);
                Transform t = new GameObject("StreetPlate").transform; t.SetParent(root, false); t.localPosition = On(p, 0f); t.localRotation = Quaternion.LookRotation(V(d, 0f));
                MeshFactory.Box(t, "Pole", new Vector3(0f, 1.4f, 0f), new Vector3(0.07f, 2.9f, 0.07f), mats["steel"]); MeshFactory.Box(t, "Plate", new Vector3(0f, 2.75f, 0f), new Vector3(1.7f, 0.42f, 0.05f), blue);
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject g = new GameObject("Text"); g.transform.SetParent(t, false); g.transform.localPosition = new Vector3(0f, 2.75f, -s * 0.04f); g.transform.localRotation = Quaternion.Euler(0f, s > 0 ? 0f : 180f, 0f);
                    TextMesh tm = g.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = Color.white; tm.text = r.name;
                    g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(tm.font); g.AddComponent<WorldTextFit>().Target = new Vector2(1.55f, 0.26f);
                }
            }
        }

        /// <summary>A real walk-in shop: the glass bay of ShopPortals, with an awning and a sign above it.</summary>
        void AddSpot(Spot s)
        {
            float yaw = Mathf.Atan2(-s.n.x, -s.n.y) * Mathf.Rad2Deg;
            GameObject g = new GameObject("OrtShop"); g.transform.SetParent(root, false);
            g.transform.localPosition = On(s.p, 0f); g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ShopInstance shop = new ShopInstance { kind = s.kind, name = s.name, zone = "Ortaköy", center = g.transform.position, entrance = g.transform.position + V(s.n, 0f) * 1.6f, seed = (int)(s.p.x * 7f + s.p.y * 13f), building = g, tint = s.c };
            shops.Add(shop);
            if (ShopPortals.I != null) ShopPortals.I.AddShop(g.transform, Vector3.zero, s.w / 0.8f, s.c, 0f, shop);
            if (s.kind == ShopKind.School || Chain(g.transform, s)) return;
            MeshFactory.NeonSign(g.transform, "Sign", s.name.ToUpper(new System.Globalization.CultureInfo("tr-TR")), s.c, new Vector3(0f, 4.05f, -0.75f), Mathf.Min(s.w, 5.5f), 0.7f, 0f).transform.localRotation = Quaternion.identity;
            GameObject aw = MeshFactory.Box(g.transform, "Awning", new Vector3(0f, 3.5f, -1.5f), new Vector3(s.w, 0.06f, 1.7f), MaterialLibrary.Cloth(Color.Lerp(s.c, Color.white, 0.25f)));
            aw.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
        }

        /// <summary>The supermarkets everybody knows: a full-width board in the chain's colours with its name in plain letters.</summary>
        bool Chain(Transform g, Spot s)
        {
            Color ink, frame, strip;
            switch (s.name)
            {
                case "MMM Migros": ink = Color.white; frame = new Color(0.55f, 0.52f, 0.48f); strip = Color.white; break;
                case "ŞOK": ink = new Color(0.01f, 0.05f, 0.35f); frame = new Color(0.82f, 0.08f, 0.1f); strip = new Color(0.82f, 0.08f, 0.1f); break;
                case "A101": ink = Color.white; frame = new Color(0.05f, 0.45f, 0.52f); strip = new Color(0.9f, 0.15f, 0.2f); break;
                case "BİM": ink = Color.white; frame = new Color(0.22f, 0.22f, 0.24f); strip = new Color(0.12f, 0.2f, 0.5f); break;
                default: return false;
            }
            MeshFactory.Box(g, "Fascia", new Vector3(0f, 3.95f, -0.72f), new Vector3(s.w + 0.6f, 1.15f, 0.24f), MaterialLibrary.Cloth(s.c));
            MeshFactory.Box(g, "FasciaStrip", new Vector3(0f, 3.34f, -0.73f), new Vector3(s.w + 0.6f, 0.1f, 0.26f), MaterialLibrary.Cloth(strip));
            for (int q = -1; q <= 1; q += 2) MeshFactory.Box(g, "Pilaster", new Vector3(q * (s.w * 0.5f + 0.18f), 1.7f, -0.66f), new Vector3(0.28f, 3.4f, 0.2f), MaterialLibrary.Cloth(frame));
            GameObject t = new GameObject("Name"); t.transform.SetParent(g, false); t.transform.localPosition = new Vector3(0f, 3.98f, -0.86f);
            TextMesh m = t.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 128; m.characterSize = 1f; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = ink; m.text = s.name;
            t.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(m.font); t.AddComponent<WorldTextFit>().Target = new Vector2(Mathf.Min(s.w * 0.8f, 5.4f), 0.86f);
            return true;
        }

        /// <summary>Where a street leaves the map it is closed with red and white boards, so nobody drives into thin air.</summary>
        void Roadworks()
        {
            float x0 = gx0 + 30f, x1 = gx0 + (nx - 1) * st - 30f, z0 = gz0 + 30f, z1 = gz0 + (nz - 1) * st - 30f;
            foreach (KeyValuePair<Vector2, Vector2> e in ends)
            {
                Vector2 p = e.Key; if (p.x > x0 && p.x < x1 && p.y > z0 && p.y < z1) continue;
                float w = e.Value.magnitude; Vector2 d = e.Value / w, s = new Vector2(d.y, -d.x); p -= d * 1.5f; float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                GameObject g = new GameObject("YolKapali"); g.transform.SetParent(root, false); g.transform.localPosition = On(p, 0.15f); g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                int n = Mathf.Max(4, Mathf.RoundToInt((w + 1.6f) / 0.7f)); float bw = (w + 1.6f) / n;
                for (int i = 0; i < n; i++) for (int k = 0; k < 2; k++) MeshFactory.Box(g.transform, "Board", new Vector3((i + 0.5f) * bw - n * bw * 0.5f, 0.55f + k * 0.45f, 0f), new Vector3(bw, 0.28f, 0.06f), mats[(i + k) % 2 == 0 ? "red" : "white"], false, false);
                for (int q = -1; q <= 1; q++) MeshFactory.Box(g.transform, "Leg", new Vector3(q * (w * 0.5f + 0.6f), 0.5f, 0.06f), new Vector3(0.1f, 1.2f, 0.1f), mats["iron"], false, false);
                g.AddComponent<BoxCollider>().size = new Vector3(w + 1.6f, 3f, 0.4f);
            }
        }

        /// <summary>Invisible walls at the edge of the quarter.</summary>
        void Edges()
        {
            float x0 = gx0 + 4f, x1 = 5000f, z0 = -5600f, z1 = gz0 + (nz - 1) * st - 4f;
            Wall(new Vector3(x0, 60f, (z0 + z1) * 0.5f), new Vector3(2f, 300f, z1 - z0)); Wall(new Vector3(x1, 60f, (z0 + z1) * 0.5f), new Vector3(2f, 300f, z1 - z0));
            Wall(new Vector3((x0 + x1) * 0.5f, 60f, z0), new Vector3(x1 - x0, 300f, 2f)); Wall(new Vector3((x0 + x1) * 0.5f, 60f, z1), new Vector3(x1 - x0, 300f, 2f));
        }
        void Wall(Vector3 c, Vector3 s) { GameObject g = new GameObject("Edge"); g.transform.SetParent(root, false); g.transform.localPosition = c; BoxCollider b = g.AddComponent<BoxCollider>(); b.size = s; edges.Add(b); g.layer = 2; }
    }
}
