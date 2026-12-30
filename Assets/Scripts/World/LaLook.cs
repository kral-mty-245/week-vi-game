using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 7.7: the Los Angeles look on strong PCs. Buildings near the camera get real depth: pillars, ledges, window sills, balconies,
    /// a cornice, glass fins and things on the roof. The people get the real bodies of NOMI City, lit by the sun of Los Angeles.
    /// </summary>
    public class LaLook : MonoBehaviour
    {
        public class Shell { public Transform t; public float w, d, h; public Material m; public GameObject detail; public bool plain; }
        static readonly List<Shell> all = new List<Shell>();
        /// <summary>Wall colour and "all glass" of each facade material.</summary>
        public static readonly Dictionary<Material, KeyValuePair<Color, bool>> Info = new Dictionary<Material, KeyValuePair<Color, bool>>();
        public static void Reg(GameObject g, float w, float d, float h, Material m) { if (GInput.Light) return; all.Add(new Shell { t = g.transform, w = w, d = d, h = h, m = m }); }
        /// <summary>Houses that may get a street door: the filler buildings of the new city.</summary>
        public static IEnumerable<Shell> Houses() { foreach (Shell s in all) if (s.t != null && s.t.parent != null && s.t.parent.name.StartsWith("NF") && s.h > 9f && (s.t.name == "A" || s.t.name == "S0")) yield return s; }

        const float Near = 210f, Far = 260f; int cursor; Material dark, glassFin; readonly Dictionary<Material, Material> trims = new Dictionary<Material, Material>();
        public static int Made;

        void Update()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.Phase != GamePhase.Playing || NomiCity.On || OrtakoyMap.PlayerInside || !MaterialLibrary.Fancy) return; Vector3 me = g.Player.transform.position; int n = all.Count; if (n == 0) return;
            for (int i = 0; i < 24; i++)
            {
                cursor = (cursor + 1) % all.Count; Shell s = all[cursor]; if (s.t == null) { all.RemoveAt(cursor); if (all.Count == 0) return; cursor %= all.Count; continue; } if (s.plain) continue; Vector3 d = s.t.position - me; d.y = 0f; float far = d.magnitude - Mathf.Max(s.w, s.d) * 0.5f;
                if (s.detail != null && far > 520f) { MeshFilter old = s.detail.GetComponent<MeshFilter>(); if (old != null) Destroy(old.sharedMesh); Destroy(s.detail); s.detail = null; } else if (s.detail != null) { bool on = far < Far; if (s.detail.activeSelf != on) s.detail.SetActive(on); } else if (far < Near) { if (Dressed(s)) { s.plain = true; continue; } Make(s); return; }   // one house a frame
            }
        }
        static bool Dressed(Shell s) { foreach (Transform c in s.t) if (c.name.StartsWith("Model_")) return true; MeshRenderer r = s.t.GetComponent<MeshRenderer>(); return r == null || !Info.ContainsKey(s.m); }

        readonly List<Vector3> v = new List<Vector3>(), nn = new List<Vector3>(); readonly List<int>[] tri = { new List<int>(), new List<int>(), new List<int>() };
        void Quad(int m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); nn.Add(n); nn.Add(n); nn.Add(n); nn.Add(n); bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f; List<int> t = tri[m]; if (ok) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); } else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); } }
        /// <summary>A bar on a wall: o = middle on the wall, r right, n out; no back side.</summary>
        void Bar(int m, Vector3 o, Vector3 r, Vector3 n, float w, float h, float deep, bool ends = true)
        {
            Vector3 x = r * (w * 0.5f), y = Vector3.up * (h * 0.5f), z = n * deep; Quad(m, o - x - y + z, o + x - y + z, o + x + y + z, o - x + y + z, n); Quad(m, o - x + y, o - x + y + z, o + x + y + z, o + x + y, Vector3.up); Quad(m, o - x - y, o - x - y + z, o + x - y + z, o + x - y, Vector3.down); if (!ends) return; Quad(m, o - x - y, o - x - y + z, o - x + y + z, o - x + y, -r); Quad(m, o + x - y, o + x - y + z, o + x + y + z, o + x + y, r);
        }
        void Make(Shell s)
        {
            v.Clear(); nn.Clear(); foreach (List<int> t in tri) t.Clear(); KeyValuePair<Color, bool> inf = Info[s.m]; bool glass = inf.Value; Vector3 c0 = s.t.position; System.Random rnd = new System.Random((int)(c0.x * 7f) * 31 + (int)(c0.z * 3f)); float ground = s.t.position.y < 1f ? 4.3f : 0.2f; int style = rnd.Next(3); bool balcony = !glass && s.h > 9f && rnd.Next(4) > 0;
            for (int f = 0; f < 4; f++)
            {
                Vector3 n = f == 0 ? Vector3.back : f == 1 ? Vector3.forward : f == 2 ? Vector3.left : Vector3.right, r = Vector3.Cross(Vector3.up, n); float W = f < 2 ? s.w : s.d, D = (f < 2 ? s.d : s.w) * 0.5f; Vector3 wall = n * D; float cw = W / (6f * Mathf.Max(1f, W / 12f)), ch = s.h / (4f * Mathf.Max(1f, s.h / 14f)); int nx = Mathf.FloorToInt(W / cw + 0.01f), ny = Mathf.FloorToInt(s.h / ch + 0.01f);
                // the picture starts on the left of the first corner: columns are counted from there
                System.Func<float, Vector3> X = u => wall + r * (u - W * 0.5f);
                float top = s.h - 0.15f; if (glass) { for (int i = 0; i <= nx; i++) { float x = Mathf.Min(W, i * cw); Bar(2, X(x) + Vector3.up * ((top + ground) * 0.5f), r, n, 0.09f, top - ground, 0.24f); } for (int j = 1; j <= ny; j++) { float y = j * ch; if (y < ground || y > top) continue; Bar(1, wall + Vector3.up * y, r, n, W, 0.16f, 0.12f, false); } }
                else
                {
                    if (style < 2) for (int i = 0; i <= nx; i += style == 0 ? 1 : 2) { float x = Mathf.Clamp(i * cw, 0.12f, W - 0.12f); Bar(0, X(x) + Vector3.up * ((top + ground) * 0.5f), r, n, style == 0 ? 0.26f : 0.4f, top - ground, 0.16f); }
                    for (int j = 1; j <= ny; j++) { float y = j * ch; if (y < ground || y > top) continue; Bar(0, wall + Vector3.up * (y + 0.02f), r, n, W, style == 2 ? 0.3f : 0.18f, style == 2 ? 0.26f : 0.2f, false); }
                    for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
                        {
                            float y0 = j * ch; if (y0 < ground - 0.4f) continue; float x = (i + 0.5f) * cw; Bar(0, X(x) + Vector3.up * (y0 + ch * 0.215f), r, n, cw * 0.7f, 0.1f, 0.22f); if (style == 2) Bar(0, X(x) + Vector3.up * (y0 + ch * 0.86f), r, n, cw * 0.72f, 0.12f, 0.14f, false); if (!balcony || i % 3 != 1 || i >= nx - 1 && nx > 3) continue; Vector3 o = X(x) + Vector3.up * (y0 + 0.1f); float bw = cw * 0.94f; Bar(0, o, r, n, bw, 0.16f, 1.15f); Bar(1, o + n * 1.08f + Vector3.up * 1.05f, r, n, bw, 0.06f, 0.06f); Bar(1, o + n * 1.09f + Vector3.up * 0.2f, r, n, bw, 0.04f, 0.04f, false); int bars = Mathf.Max(4, (int)(bw / 0.3f)); for (int k = 0; k <= bars; k++) Quad(1, o + n * 1.11f + r * (-bw * 0.5f + bw * k / bars - 0.015f) + Vector3.up * 0.1f, o + n * 1.11f + r * (-bw * 0.5f + bw * k / bars + 0.015f) + Vector3.up * 0.1f, o + n * 1.11f + r * (-bw * 0.5f + bw * k / bars + 0.015f) + Vector3.up * 1.05f, o + n * 1.11f + r * (-bw * 0.5f + bw * k / bars - 0.015f) + Vector3.up * 1.05f, n); foreach (float e in new[] { -1f, 1f }) { Vector3 q = o + r * (bw * 0.5f * e); Quad(1, q + Vector3.up * 0.98f, q + n * 1.1f + Vector3.up * 0.98f, q + n * 1.1f + Vector3.up * 1.06f, q + Vector3.up * 1.06f, r * e); }
                        }
                }
                Bar(glass ? 1 : 0, wall + Vector3.up * (s.h + 0.16f), r, n, W + (glass ? 0.4f : 0.7f), 0.55f, glass ? 0.2f : 0.35f); if (!glass) Bar(0, wall + Vector3.up * (s.h - 0.35f), r, n, W + 0.3f, 0.16f, 0.2f);
            }
            Mesh m = new Mesh { name = "LaDetay", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(nn); m.subMeshCount = 3; for (int i = 0; i < 3; i++) m.SetTriangles(tri[i], i); m.RecalculateBounds();
            GameObject g = new GameObject("LaDetay"); g.transform.SetParent(s.t, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer mr = g.AddComponent<MeshRenderer>(); if (dark == null) { dark = MaterialLibrary.CarPaint(new Color(0.13f, 0.14f, 0.16f)); glassFin = MaterialLibrary.CarPaint(new Color(0.45f, 0.48f, 0.52f)); }
            Material tr; if (!trims.TryGetValue(s.m, out tr)) trims[s.m] = tr = MaterialLibrary.Cloth(Color.Lerp(inf.Key, Color.white, 0.45f)); mr.sharedMaterials = new[] { tr, dark, glassFin }; mr.shadowCastingMode = ShadowCastingMode.On; s.detail = g; Made++;
            if (s.t.parent != null && s.t.parent.name.StartsWith("NF") && s.t.name != "S0" && s.t.name != "S1" && s.t.name != "Podium" && s.t.name != "Base") Roof(g.transform, s, rnd);
        }
        static void Roof(Transform p, Shell s, System.Random r)
        {
            float w = s.w * 0.5f - 1.6f, d = s.d * 0.5f - 1.6f; if (w < 1f || d < 1f) return; System.Func<float, float, Vector3> P = (x, z) => new Vector3(x * w, s.h, z * d); Material con = MaterialLibrary.Concrete, met = MaterialLibrary.Metal;
            MeshFactory.Box(p, "Kule", P(0.45f, 0.4f) + Vector3.up * 1.3f, new Vector3(2.6f, 2.6f, 2.4f), con); MeshFactory.Box(p, "Kapi", P(0.45f, 0.4f) + new Vector3(0f, 1f, -1.22f), new Vector3(0.9f, 2f, 0.05f), met); for (int i = 0; i < 3 + r.Next(3); i++) MeshFactory.RooftopAC(p, P((float)r.NextDouble() * 1.6f - 0.8f, -0.2f - (float)r.NextDouble() * 0.7f)); if (s.h < 45f && r.Next(2) == 0) MeshFactory.WaterTank(p, P(-0.6f, 0.5f)); else { MeshFactory.Box(p, "Direk", P(-0.5f, 0.3f) + Vector3.up * 2.4f, new Vector3(0.09f, 4.8f, 0.09f), met); MeshFactory.Box(p, "Canak", P(-0.5f, 0.3f) + Vector3.up * 3.6f, new Vector3(0.9f, 0.9f, 0.12f), met); }
        }

        // ------------------------------------------------------------------ 48 the people
        /// <summary>The people models are in memory and may be used outside NOMI City.</summary>
        public static bool People { get { return models != null && Wanted; } } public static Transform Models { get { return models; } }
        static Transform models; static Cubemap sky; float light;
        /// <summary>Everybody gets a real body, also the player, the story and the old neighbours; only the little men in the games of the console stay blocky.</summary>
        public static bool Fits(CharacterRig r) { return People && r.name != "Man"; }
        static bool Wanted { get { return GraphicsOptions.LaPeople.Index == 0; } }
        static bool Able { get { return !GInput.Light && !GInput.Mobile && !SmartBoard.On && (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12) && SystemInfo.graphicsMemorySize > 2500 && MaterialLibrary.Fancy; } }
        IEnumerator Start()
        {
            while (CityPlus.Place < 0) yield return new WaitForSeconds(1f); if (GInput.Light) { while (!Wanted) yield return new WaitForSeconds(3f); yield return LoadLight(); if (models != null) NomiInsan.UpgradeAll(); yield break; } if (!Able) yield break; while (!Wanted) yield return new WaitForSeconds(3f);
            ResourceRequest q = Resources.LoadAsync<GameObject>("NomiInsan/Insanlar"); yield return q; GameObject src = q.asset as GameObject; if (src == null) { Debug.Log("[LA] insan modelleri yok"); yield break; } GameObject g = Instantiate(src); g.name = "InsanModelleri"; DontDestroyOnLoad(g); g.transform.position = new Vector3(0f, -900f, 0f); Sky(); Light7(); models = g.transform; if (!NomiCity.On) NomiInsan.UpgradeAll(); Debug.Log("[LA] gercekci insanlar hazir: " + g.transform.childCount);
        }
        /// <summary>Phones and smart boards: the same people with the two simple levels of detail and a cheap material (Resources/NomiInsan/Hafif, made by NomiBuild.Hafif).</summary>
        public static IEnumerator LoadLight()
        {
            if (models != null || !GInput.Light || !Wanted) yield break; ResourceRequest q = Resources.LoadAsync<GameObject>("NomiInsan/Hafif"); yield return q; GameObject src = q.asset as GameObject; if (models != null) yield break; Shader sh = Resources.Load<Shader>("Fx/InsanHafif");
            if (src == null || sh == null || !sh.isSupported) { Debug.LogWarning("[LA] hafif insanlar yok"); yield break; } GameObject g = Instantiate(src); g.name = "InsanModelleri"; DontDestroyOnLoad(g); g.transform.position = new Vector3(0f, -900f, 0f); if (!NomiCity.On) Shader.SetGlobalVector("_NomiFogPar", Vector4.zero); models = g.transform; Debug.Log("[LA] hafif insanlar hazir: " + g.transform.childCount);
        }
        void LateUpdate() { if (GInput.Light) { if (!NomiCity.On && Time.frameCount % 20 == 0) Shader.SetGlobalVector("_NomiFogPar", Vector4.zero); return; } if (models == null || NomiCity.On || (light -= Time.unscaledDeltaTime) > 0f) return; light = 0.3f; Light7(); }
        static Vector4 L(Color c, float k = 1f) { c = c.linear; return new Vector4(c.r * k, c.g * k, c.b * k, 1f); }
        static void Light7()
        {
            Light s = GameManager.I != null && GameManager.I.City != null && !OrtakoyMap.PlayerInside ? GameManager.I.City.Sun : RenderSettings.sun; if (s == null) s = RenderSettings.sun; if (s != null) { Shader.SetGlobalVector("_NomiSunCol", s.isActiveAndEnabled ? L(s.color, s.intensity) : Vector4.zero); Shader.SetGlobalVector("_NomiSunDir", -s.transform.forward); }
            bool tri = RenderSettings.ambientMode == AmbientMode.Trilight; float k = RenderSettings.ambientMode == AmbientMode.Skybox ? RenderSettings.ambientIntensity : 1f; Color a = RenderSettings.ambientSkyColor; Shader.SetGlobalVector("_NomiAmbUp", L(a, k)); Shader.SetGlobalVector("_NomiAmbSide", L(tri ? RenderSettings.ambientEquatorColor : a * 0.85f, k)); Shader.SetGlobalVector("_NomiAmbDown", L(tri ? RenderSettings.ambientGroundColor : a * 0.45f, k));
            Shader.SetGlobalVector("_NomiFogPar", Vector4.zero); Shader.SetGlobalVector("_NomiVisMin", Vector4.zero); Shader.SetGlobalVector("_NomiTopPar", new Vector4(0f, 0f, 1000f, 0f)); Shader.SetGlobalVector("_NomiWet", new Vector4(0f, 0f, 0f, 12f)); if (sky != null) { Shader.SetGlobalTexture("_NomiSky", sky); Shader.SetGlobalTexture("_NomiCube", sky); } if (sky != null && Time.frameCount % 30 == 0) Sky();
        }
        static void Sky()
        {
            const int N = 8; if (sky == null) sky = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "LaGok" }; Color up = RenderSettings.ambientSkyColor.linear, side = Color.Lerp(up, RenderSettings.fogColor.linear, 0.5f), down = up * 0.25f; for (int f = 0; f < 6; f++) { Color[] c = new Color[N * N]; for (int i = 0; i < c.Length; i++) { float y = 1f - (i / N + 0.5f) / N * 2f; c[i] = f == 2 ? up : f == 3 ? down : y > 0f ? Color.Lerp(side, up, y) : Color.Lerp(side, down, -y); } sky.SetPixels(c, (CubemapFace)f); } sky.Apply(true);
        }
    }
}
