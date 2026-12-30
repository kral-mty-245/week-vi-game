using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Quads, boxes and tubes with the vertex data of the NOMI City surface shader (uv in metres), one mesh per material.</summary>
    public class NomiMesh
    {
        class Buf { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector4> t = new List<Vector4>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> i = new List<int>(); }
        readonly Dictionary<string, Buf> all = new Dictionary<string, Buf>(); Matrix4x4 m = Matrix4x4.identity;
        public NomiMesh At(Vector3 p, float yaw) { m = Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one); return this; }
        public NomiMesh At(Vector3 p, Quaternion q) { m = Matrix4x4.TRS(p, q, Vector3.one); return this; }
        /// <summary>a-b is the u direction, a-e the v direction; the face looks to the side of "to".</summary>
        public NomiMesh Quad(string mat, Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 to, float u0 = 0f, float v0 = 0f)
        {
            Buf q; if (!all.TryGetValue(mat, out q)) all[mat] = q = new Buf(); a = m.MultiplyPoint3x4(a); b = m.MultiplyPoint3x4(b); d = m.MultiplyPoint3x4(d); e = m.MultiplyPoint3x4(e); to = m.MultiplyVector(to);
            Vector3 n = Vector3.Cross(b - a, d - a); if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(d - a, e - a); if (n.sqrMagnitude < 1e-12f) return this; n.Normalize(); bool turn = Vector3.Dot(n, to) < 0f; if (turn) n = -n;
            Vector3 u = b - a; if (u.sqrMagnitude < 1e-8f) u = d - e; u = (u - n * Vector3.Dot(u, n)).normalized; Vector3 w = Vector3.Cross(n, u); float s = Vector3.Dot(w, e - a) < 0f ? -1f : 1f; int k = q.v.Count;
            foreach (Vector3 p in new[] { a, b, d, e }) { q.v.Add(p); q.n.Add(n); q.t.Add(new Vector4(u.x, u.y, u.z, s)); q.uv.Add(new Vector2(u0 + Vector3.Dot(p - a, u), v0 + Vector3.Dot(p - a, w) * s)); }
            foreach (int x in turn ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }) q.i.Add(k + x); return this;
        }
        public NomiMesh Box(string mat, Vector3 c, Vector3 s, Quaternion r)
        {
            Vector3 x = r * Vector3.right * s.x * 0.5f, y = r * Vector3.up * s.y * 0.5f, z = r * Vector3.forward * s.z * 0.5f;
            Quad(mat, c - x - y + z, c + x - y + z, c + x + y + z, c - x + y + z, z); Quad(mat, c + x - y - z, c - x - y - z, c - x + y - z, c + x + y - z, -z); Quad(mat, c + x - y + z, c + x - y - z, c + x + y - z, c + x + y + z, x); Quad(mat, c - x - y - z, c - x - y + z, c - x + y + z, c - x + y - z, -x); Quad(mat, c - x + y + z, c + x + y + z, c + x + y - z, c - x + y - z, y); return Quad(mat, c - x - y - z, c + x - y - z, c + x - y + z, c - x - y + z, -y);
        }
        public NomiMesh Box(string mat, Vector3 c, Vector3 s) { return Box(mat, c, s, Quaternion.identity); }
        /// <summary>A square bar from a to b.</summary>
        public NomiMesh Bar(string mat, Vector3 a, Vector3 b, float w) { Vector3 d = b - a; return d.sqrMagnitude < 1e-6f ? this : Box(mat, (a + b) * 0.5f, new Vector3(w, w, d.magnitude), Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.right : Vector3.up)); }
        /// <summary>Rings around the y axis: radius, height, radius, height ...</summary>
        public NomiMesh Lathe(string mat, Vector3 c, int seg, params float[] rh)
        {
            for (int k = 0; k + 3 < rh.Length; k += 2) for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, b = (i + 1) * Mathf.PI * 2f / seg; Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)), up = Vector3.up; float dr = rh[k + 2] - rh[k], dh = rh[k + 3] - rh[k + 1]; Vector3 o = (p + q) * dh - up * dr * 2f; if (o.sqrMagnitude < 1e-9f) o = up;
                Quad(mat, c + p * rh[k] + up * rh[k + 1], c + q * rh[k] + up * rh[k + 1], c + q * rh[k + 2] + up * rh[k + 3], c + p * rh[k + 2] + up * rh[k + 3], o);
            }
            return this;
        }
        /// <summary>Makes the object: one renderer with all materials; solid = a collider from every material not named in soft.</summary>
        public GameObject Make(Transform parent, string name, bool solid = true, params string[] soft)
        {
            GameObject g = new GameObject(name); g.transform.SetParent(parent, false); Mesh all1 = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector4> t = new List<Vector4>(); List<Vector2> uv = new List<Vector2>(), u2 = new List<Vector2>(), u3 = new List<Vector2>(); List<Material> mats = new List<Material>(); List<List<int>> sub = new List<List<int>>(); List<int> hard = new List<int>();
            foreach (KeyValuePair<string, Buf> e in all) { int k = v.Count; v.AddRange(e.Value.v); n.AddRange(e.Value.n); t.AddRange(e.Value.t); uv.AddRange(e.Value.uv); List<int> i = new List<int>(e.Value.i.Count); foreach (int x in e.Value.i) i.Add(x + k); sub.Add(i); mats.Add(NomiCity.Mat(e.Key)); if (System.Array.IndexOf(soft, e.Key) < 0) hard.AddRange(i); }
            for (int i = 0; i < v.Count; i++) { u2.Add(Vector2.one); u3.Add(new Vector2(1f, 0f)); } all1.SetVertices(v); all1.SetNormals(n); all1.SetTangents(t); all1.SetUVs(0, uv); all1.SetUVs(1, u2); all1.SetUVs(2, u3); all1.subMeshCount = sub.Count; for (int i = 0; i < sub.Count; i++) all1.SetTriangles(sub[i], i); all1.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = all1; g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray(); if (solid && hard.Count > 0) { Mesh c = new Mesh { name = name + "_COL", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; c.SetVertices(v); c.SetTriangles(hard, 0); g.AddComponent<MeshCollider>().sharedMesh = c; } return g;
        }
    }

    /// <summary>7.7: the roads outside the city: ring motorway with the suspension bridge, the mountain road and the village road. They join the street net, so traffic and the route on the map know them.</summary>
    public partial class NomiCity
    {
        static int cityRoads = 0; static HashSet<long> busy7; static readonly List<Vector3> plots = new List<Vector3>();   // plots: x, radius, y (map) that must be free of trees
        static void Extend(Ag g)
        {
            cityRoads = g.yol.Length; TextAsset t = Resources.Load<TextAsset>("NomiSehir/ek"); if (t == null) return; Ag e = JsonUtility.FromJson<Ag>(t.text); List<Dug> d = new List<Dug>(g.dugum); d.AddRange(e.dugum); g.dugum = d.ToArray(); List<Sok> s = new List<Sok>(g.yol); s.AddRange(e.yol); g.yol = s.ToArray();
            busy7 = new HashSet<long>(); foreach (Sok r in e.yol) for (int i = 0; i + 1 < r.p.Length; i += 2) Take(r.p[i], r.p[i + 1], r.w + 6.5f); roads7 = new HashSet<long>(busy7);
        }
        static long Key7(float x, float y) { return (long)Mathf.FloorToInt(x / 4f) * 100000L + Mathf.FloorToInt(y / 4f); }
        static void Take(float x, float y, float r) { for (float a = -r; a <= r; a += 3.5f) for (float b = -r; b <= r; b += 3.5f) if (a * a + b * b <= r * r) busy7.Add(Key7(x + a, y + b)); }
        static bool cleared; static void Clear7() { if (cleared || busy7 == null) return; cleared = true; foreach (Vector3 p in NomiPlus.Plots) Take(p.x, p.z, p.y); }
        /// <summary>Is this place (local) taken by a new road or a new building? Trees and lamps of the old map stay away.</summary>
        static bool Taken(Vector3 p) { Net(); Clear7(); return busy7 != null && busy7.Contains(Key7(-p.x, -p.z)); }

        static readonly Dictionary<string, Material> mats7 = new Dictionary<string, Material>();
        public static Material Mat(string n)
        {
            Material m; if (mats7.TryGetValue(n, out m) && m != null) return m; if (mats7.Count < 5 && I != null) foreach (Renderer r in I.GetComponentsInChildren<Renderer>(true)) foreach (Material q in r.sharedMaterials) if (q != null) mats7[q.name.Replace(" (Instance)", "")] = q;
            if (mats7.TryGetValue(n, out m) && m != null) return m; Debug.Log("[Nomi+] malzeme yok: " + n); m = n.Contains("Celik") || n.Contains("Demir") ? MaterialLibrary.Metal : n.Contains("Ahsap") ? MaterialLibrary.Wood : MaterialLibrary.Concrete; mats7[n] = m; return m;
        }
        static Transform groundRoot; static readonly RaycastHit[] hits7 = new RaycastHit[24];
        /// <summary>Height of the ground (map metres), of the old terrain only. Open sea: -14.</summary>
        public static float Ground(float x, float y)
        {
            if (groundRoot == null && I != null) groundRoot = I.transform.Find("Zemin"); int n = Physics.RaycastNonAlloc(Offset + new Vector3(-x, 600f, -y), Vector3.down, hits7, 700f, ~(1 << 2), QueryTriggerInteraction.Ignore); float h = -14f; for (int i = 0; i < n; i++) if (hits7[i].point.y > h && hits7[i].transform.IsChildOf(groundRoot)) h = hits7[i].point.y; return h;
        }
        /// <summary>A sign, a tree, a stall ... from the stock of the city.</summary>
        public static GameObject Stock(string n, Transform parent, Vector3 at, float yaw, float s = 1f)
        {
            Transform d = I != null ? I.transform.Find("Depo") : null, t = d != null ? d.Find(n) : null; if (t == null) return null; GameObject g = Instantiate(t.gameObject, parent); g.name = n; g.SetActive(true); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); g.transform.localScale = Vector3.one * s; return g;
        }
        public static Vector3 W(float x, float y, float h = 0f) { return Offset + new Vector3(-x, h, -y); }
        public static bool NewRoad(Vector2 m) { return OnNewRoad(m.x, m.y); }
        public static Vector2 M(Vector3 w) { w -= Offset; return new Vector2(-w.x, -w.z); }

        static float[] Lift7(Sok s, float grade)
        {
            int n = s.p.Length / 2; float[] t = new float[n]; for (int i = 0; i < n; i++) { Vector2 a = At(s, Mathf.Max(0, i - 1)), b = At(s, Mathf.Min(n - 1, i + 1)), d = (b - a).normalized, q = new Vector2(d.y, -d.x), p = At(s, i); float h = s.h != null && s.h.Length == n ? s.h[i] : 0f; if (h < 5f) for (int k = -2; k <= 2; k++) { Vector2 o = p + q * (k * 0.5f * (s.w + 0.9f)); h = Mathf.Max(h, Ground(o.x, o.y) + 0.06f); } t[i] = h; } return t;
        }
        static void Smooth7(Sok s, float[] low, float[] h, float grade)
        {
            int n = h.Length; for (int i = 1; i < n; i++) h[i] = Mathf.Max(h[i], h[i - 1] - grade * Vector2.Distance(At(s, i), At(s, i - 1))); for (int i = n - 2; i >= 0; i--) h[i] = Mathf.Max(h[i], h[i + 1] - grade * Vector2.Distance(At(s, i), At(s, i + 1)));
            for (int k = 0; k < 10; k++) for (int i = 1; i < n - 1; i++) h[i] = Mathf.Max(low[i], (h[i - 1] + h[i] * 2f + h[i + 1]) * 0.25f);
        }
        /// <summary>Heights, meshes, limits. Before the traffic is made.</summary>
        public void Outside()
        {
            Ag g = Net(); if (g.yol.Length <= cityRoads) return; Physics.SyncTransforms(); mats7.Clear(); groundRoot = null; float t0 = Time.realtimeSinceStartup;
            foreach (BoxCollider b in transform.Find("Zemin").GetComponentsInChildren<BoxCollider>()) if (b.name == "Sinir") { Vector2 c = M(b.transform.TransformPoint(b.center)); if (Mathf.Abs(c.x) > 545f && Mathf.Abs(c.x) < 850f && c.y < 420f && c.y > -660f && b.size.z < 5f) b.enabled = false; }
            foreach (float[] q in new[] { new[] { -1260f, -330f, 4f, 1960f }, new[] { 1000f, 0f, 4f, 1300f }, new[] { -880f, 640f, 780f, 4f }, new[] { 860f, 650f, 300f, 4f }, new[] { -1130f, -1310f, 270f, 4f } }) { BoxCollider w = new GameObject("Sinir").AddComponent<BoxCollider>(); w.transform.SetParent(transform, false); w.center = new Vector3(-q[0], 150f, -q[1]); w.size = new Vector3(q[2], 400f, q[3]); w.gameObject.layer = 2; }
            Dictionary<int, float> node = new Dictionary<int, float>(); int m = g.yol.Length - cityRoads; float[][] low = new float[m][], h = new float[m][]; for (int e = 0; e < m; e++) { Sok s = g.yol[cityRoads + e]; low[e] = Lift7(s, 0f); h[e] = (float[])low[e].Clone(); }
            for (int round = 0; round < 5; round++) for (int e = 0; e < m; e++)
            {
                Sok s = g.yol[cityRoads + e]; int n = h[e].Length; foreach (bool end in new[] { false, true }) { int d = end ? s.b : s.a, i = end ? n - 1 : 0; float v; if (d < g.dugum.Length - NewNodes(g)) { h[e][i] = low[e][i]; continue; } if (!node.TryGetValue(d, out v) || h[e][i] > v) node[d] = h[e][i]; h[e][i] = node[d]; }
                Smooth7(s, low[e], h[e], s.k == "o" ? 0.055f : s.k == "d" ? 0.15f : 0.08f);
            }
            Transform root = new GameObject("CevreYollari").transform; root.SetParent(transform, false); List<Vector4> lamp = new List<Vector4>(lamps); for (int e = 0; e < m; e++) { Sok s = g.yol[cityRoads + e]; s.h = h[e]; Pave(s, root, lamp, 0.012f * e); } lamps = lamp.ToArray(); places = null; Physics.SyncTransforms();
            Debug.Log("[Nomi+] cevre yollari " + m + " parca, " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
        }
        static int NewNodes(Ag g) { int k = 0; foreach (Dug d in g.dugum) k++; return k - 154; }
        static Vector3 V7(Sok s, int i) { return new Vector3(-s.p[i * 2], s.h[i], -s.p[i * 2 + 1]); }

        void Pave(Sok s, Transform root, List<Vector4> lamp, float up)
        {
            int n = s.h.Length; bool big = s.k == "o", bridge = s.n.Contains("KÖPRÜ"); float w = s.w, edge = w + 0.9f; Vector3[] p = new Vector3[n], r = new Vector3[n]; float[] c = new float[n], gl = new float[n], gr = new float[n]; for (int i = 0; i < n; i++) { p[i] = V7(s, i) + Vector3.up * up; if (i > 0) c[i] = c[i - 1] + (p[i] - p[i - 1]).magnitude; }
            for (int i = 0; i < n; i++) { Vector3 d = p[Mathf.Min(n - 1, i + 1)] - p[Mathf.Max(0, i - 1)]; d.y = 0f; d.Normalize(); r[i] = new Vector3(d.z, 0f, -d.x); Vector3 a = p[i] - r[i] * edge, b = p[i] + r[i] * edge; gl[i] = Ground(-a.x, -a.z); gr[i] = Ground(-b.x, -b.z); }
            float len = c[n - 1], from = s.a < 154 ? s.da * 0.8f : 0f, to = len - (s.b < 154 ? s.db * 0.8f : 0f); Vector3 U = Vector3.up; float pier = 0f; int ta = -1, tb = -1; if (bridge) for (int i = 1; i < n; i++) { if (ta < 0 && -p[i].x > -290f && -p[i].z < -1200f) ta = i; if (tb < 0 && -p[i].x > 330f && -p[i].z < -1200f) tb = i; }
            for (int part = 0; part < n - 1; part += 48)
            {
                NomiMesh k = new NomiMesh(), rail = new NomiMesh(); int last = Mathf.Min(n - 1, part + 48); bool rails = false;
                for (int i = part; i < last; i++)
                {
                    if (c[i] < from || c[i + 1] > to) continue; Vector3 a = p[i], b = p[i + 1], ra = r[i], rb = r[i + 1]; float v0 = c[i]; bool calm = c[i] > from + 20f && c[i + 1] < to - 20f; int odd = i & 1;
                    k.Quad("Yol", a - ra * w, a + ra * w, b + rb * w, b - rb * w, U, 0f, v0); foreach (float q in new[] { -1f, 1f }) k.Quad("Beton", a + ra * (q * w), a + ra * (q * edge), b + rb * (q * edge), b + rb * (q * w), U, 0f, v0);
                    System.Action<string, float, float, float, float> line = (mt, x, wd, s0, s1) => { Vector3 e0 = Vector3.Lerp(a, b, s0) + U * 0.014f, e1 = Vector3.Lerp(a, b, s1) + U * 0.014f, r0 = Vector3.Lerp(ra, rb, s0), r1 = Vector3.Lerp(ra, rb, s1); k.Quad(mt, e0 + r0 * (x - wd), e0 + r0 * (x + wd), e1 + r1 * (x + wd), e1 + r1 * (x - wd), U, 0f, v0); };
                    line("Boya", w - 0.35f, 0.07f, 0f, 1f); line("Boya", 0.35f - w, 0.07f, 0f, 1f); if (big) { if (odd == 0) { line("Boya", 5f, 0.07f, 0f, 0.6f); line("Boya", -5f, 0.07f, 0f, 0.6f); } if (!calm) { line("BoyaSari", 0.12f, 0.06f, 0f, 1f); line("BoyaSari", -0.12f, 0.06f, 0f, 1f); } } else if (odd == 0) line("BoyaSari", 0f, 0.07f, 0f, 0.7f);
                    if (big && calm) { Vector3 h0 = U * 0.85f; k.Quad("Beton", a - ra * 0.3f, b - rb * 0.3f, b - rb * 0.12f + h0, a - ra * 0.12f + h0, -ra); k.Quad("Beton", a + ra * 0.3f, b + rb * 0.3f, b + rb * 0.12f + h0, a + ra * 0.12f + h0, ra); k.Quad("Beton", a - ra * 0.12f + h0, a + ra * 0.12f + h0, b + rb * 0.12f + h0, b - rb * 0.12f + h0, U); }
                    float drop = Mathf.Max(Mathf.Max(a.y - gl[i], a.y - gr[i]), Mathf.Max(b.y - gl[i + 1], b.y - gr[i + 1])); bool air = drop > 8f || bridge && a.y > 7f;
                    foreach (float q in new[] { -1f, 1f })
                    {
                        Vector3 e0 = a + ra * (q * edge), e1 = b + rb * (q * edge); float g0 = q < 0f ? gl[i] : gr[i], g1 = q < 0f ? gl[i + 1] : gr[i + 1];
                        if (air) k.Quad("Beton", e0, e1, e1 - U * 1.5f, e0 - U * 1.5f, ra * q, v0); else { float d0 = Mathf.Max(0.3f, e0.y - g0), d1 = Mathf.Max(0.3f, e1.y - g1); k.Quad("Cim", e0, e1, e1 + rb * (q * d1 * 1.35f) - U * (d1 + 0.7f), e0 + ra * (q * d0 * 1.35f) - U * (d0 + 0.7f), ra * q + U, v0); }
                        if (calm && (big || drop > 1.6f)) { rails = true; Vector3 f0 = a + ra * (q * (w + 0.55f)), f1 = b + rb * (q * (w + 0.55f)); foreach (float z in new[] { -0.04f, 0.04f }) rail.Quad("Celik", f0 + ra * z + U * 0.42f, f1 + rb * z + U * 0.42f, f1 + rb * z + U * 0.80f, f0 + ra * z + U * 0.80f, ra * z, v0); rail.Quad("Celik", f0 - ra * 0.04f + U * 0.8f, f0 + ra * 0.04f + U * 0.8f, f1 + rb * 0.04f + U * 0.8f, f1 - rb * 0.04f + U * 0.8f, U); if (odd == 0) rail.Box("DemirKoyu", f0 + U * 0.35f, new Vector3(0.1f, 0.9f, 0.1f)); if (bridge && air) { rail.Quad("BoyaMavi", f0 + U * 1.15f - ra * 0.03f, f1 + U * 1.15f - rb * 0.03f, f1 + U * 1.22f - rb * 0.03f, f0 + U * 1.22f - ra * 0.03f, -ra * q); rail.Quad("BoyaMavi", f0 + U * 1.15f, f1 + U * 1.15f, f1 + U * 1.22f, f0 + U * 1.22f, ra * q); } }
                    }
                    if (air)
                    {
                        k.Quad("Beton", a - ra * edge - U * 1.5f, a + ra * edge - U * 1.5f, b + rb * edge - U * 1.5f, b - rb * edge - U * 1.5f, -U); bool span = ta > 0 && i > ta - 44 && i < tb + 44;
                        if (!span && c[i] > pier) { pier = c[i] + 36f; float lo = Mathf.Min(gl[i], gr[i]) - 1.5f, hh = a.y - 1.4f - lo; Quaternion q = Quaternion.LookRotation(Vector3.Cross(ra, U)); foreach (float x in big ? new[] { -0.55f, 0.55f } : new[] { 0f }) k.Box("Beton", a + ra * (x * w) - U * (1.4f + hh * 0.5f), new Vector3(1.9f, hh, 1.5f), q); k.Box("Beton", a - U * 2.1f, new Vector3(edge * 1.8f, 1.3f, 1.7f), q); }
                    }
                    if (big && i % 7 == 3 && calm) { float q = (i / 7) % 2 == 0 ? 1f : -1f; Vector3 f = a + ra * (q * (w + 0.75f)), top = f + U * 8.6f, arm = top - ra * (q * 2.4f) + U * 0.25f; rail.Bar("DemirKoyu", f, top, 0.16f).Bar("DemirKoyu", top, arm, 0.1f).Box("LambaIsik", arm - U * 0.06f, new Vector3(0.7f, 0.08f, 0.28f), Quaternion.LookRotation(Vector3.Cross(ra, U))); rails = true; lamp.Add(new Vector4(arm.x, arm.y - 0.2f, arm.z, 1f)); }
                }
                GameObject o = k.Make(root, "EkYol " + s.n, true, "Boya", "BoyaSari"); o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided; if (rails) rail.Make(root, "Korkuluk");
            }
            if (ta > 0 && tb > 0) Towers(p, r, ta, tb, edge, root);
        }
        /// <summary>Two blue towers, two cables, hangers and a string of lights.</summary>
        void Towers(Vector3[] p, Vector3[] r, int ta, int tb, float edge, Transform root)
        {
            int b0 = Mathf.Max(0, ta - 36), b1 = Mathf.Min(p.Length, tb + 37); bridge7 = new Vector3[b1 - b0]; System.Array.Copy(p, b0, bridge7, 0, b1 - b0);
            Vector3 U = Vector3.up; const float H = 78f; NomiMesh k = new NomiMesh(); float x = edge + 1.3f;
            foreach (int t in new[] { ta, tb })
            {
                Quaternion q = Quaternion.LookRotation(Vector3.Cross(r[t], U)); foreach (float s in new[] { -1f, 1f }) { Vector3 f = p[t] + r[t] * (s * x), lo = new Vector3(f.x, -16f, f.z); k.Box("Beton", new Vector3(f.x, -6f, f.z), new Vector3(7f, 14f, 10f), q); k.Box("BoyaMavi", (lo + f + U * H) * 0.5f, new Vector3(2.6f, H + p[t].y + 16f, 3.6f), q); k.Box("NeonMavi", f + U * (H + 0.4f), new Vector3(1.8f, 0.8f, 2.4f), q); }
                foreach (float y in new[] { -2.6f, 34f, 56f, H - 3f }) k.Box("BoyaMavi", p[t] + U * y, new Vector3(x * 2f, y < 0f ? 2.2f : 3.2f, 2.6f), q);
            }
            int side = 42; for (int i = ta - side; i < tb + side; i++)
            {
                System.Func<int, float> y = j => { if (j >= ta && j <= tb) { float u = (j - ta) / (float)(tb - ta) * 2f - 1f, a = p[ta].y + H, b = p[tb].y + H, m = p[(ta + tb) / 2].y + 5f; return Mathf.Lerp(m, u < 0f ? a : b, u * u); } float v = j < ta ? (j - (ta - side)) / (float)side : (tb + side - j) / (float)side, tp = j < ta ? p[ta].y + H : p[tb].y + H, end = p[Mathf.Clamp(j < ta ? ta - side : tb + side, 0, p.Length - 1)].y + 0.6f; return Mathf.Lerp(end, tp, v * v * 0.35f + v * 0.65f); };
                if (i < 0 || i + 1 >= p.Length) continue; foreach (float s in new[] { -1f, 1f }) { Vector3 a = p[i] + r[i] * (s * x), b = p[i + 1] + r[i + 1] * (s * x); a.y = y(i); b.y = y(i + 1); k.Bar("BoyaMavi", a, b, 0.55f); if (i % 2 == 0 && a.y > p[i].y + 2f) { k.Bar("Celik", new Vector3(a.x, p[i].y - 0.6f, a.z), a, 0.1f); k.Box("LambaIsik", a + U * 0.42f, Vector3.one * 0.3f); k.Bar("Beton", p[i] + r[i] * (s * (edge - 0.2f)) - U * 0.7f, new Vector3(a.x, p[i].y - 0.7f, a.z), 0.4f); } }
            }
            k.Make(root, "Asma kopru", true, "Celik", "LambaIsik");
        }
    }
}
