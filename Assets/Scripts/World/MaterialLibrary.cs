using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    public static class MaterialLibrary
    {
        public static bool Ready { get; private set; }
        public static Shader LitShader { get; private set; }
        public static Shader UnlitShader { get; private set; }

        public static Material AsphaltPlain, Asphalt, Sidewalk, Sand, Grass, Concrete, Roof, Metal, DarkGlass, Water, Foam, PalmTrunk, PalmLeaf, Wood, Plastic, Rubber, PaintWhite, PaintYellow;
        public static Material LampWarm, LampRed, LampBlue, LampWhite;
        public static Material Skybox;

        private static readonly Dictionary<string, Material> facades = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Color> facadeEmissive = new Dictionary<string, Color>();
        private static readonly Dictionary<string, Material> neon = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Color> neonBase = new Dictionary<string, Color>();
        private static readonly Dictionary<int, Material> carPaint = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> cloth = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material> skin = new Dictionary<int, Material>();
        private static readonly Dictionary<string, Material> glassTints = new Dictionary<string, Material>();
        private static float night = 0.5f;

        public static void Initialize()
        {
            if (Ready) return;
            LitShader = SmartBoard.On && SmartBoard.Cheap != null ? SmartBoard.Cheap : FindShader("Universal Render Pipeline/Lit", "Standard", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Unlit", "Sprites/Default");
            UnlitShader = FindShader("Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default", "Universal Render Pipeline/Lit");
            if (LitShader == null || UnlitShader == null)
            {
                Debug.LogError("[MaterialLibrary] Lit/Unlit shader bulunamadı; şehir çizilemez. Shader'ları Graphics > Always Included Shaders listesine ekleyin.");
                Ready = false;
                return;
            }

            Texture2D asphaltTex = MakeAsphaltTexture();
            Asphalt = Lit("Asphalt", new Color(0.2f, 0.21f, 0.23f), 0.24f, 0f, asphaltTex);
            AsphaltPlain = Lit("AsphaltPlain", new Color(0.2f, 0.21f, 0.23f), 0.24f, 0f, MakeAsphaltTexture(false));
            Sidewalk = Lit("Sidewalk", new Color(0.58f, 0.56f, 0.53f), 0.2f, 0f, MakeSidewalkTexture());
            Sand = Lit("Sand", new Color(0.92f, 0.77f, 0.53f), 0.12f, 0f, MakeNoiseTexture(256, new Color(0.86f, 0.7f, 0.46f), 0.24f, 38));
            Grass = Lit("Grass", new Color(0.36f, 0.62f, 0.30f), 0.08f, 0f, MakeNoiseTexture(256, new Color(0.13f, 0.3f, 0.16f), 0.32f, 23));
            Concrete = Lit("Concrete", new Color(0.38f, 0.39f, 0.42f), 0.15f, 0f, MakeNoiseTexture(256, new Color(0.4f, 0.4f, 0.42f), 0.18f, 71));
            PaintWhite = Lit("PaintWhite", new Color(0.78f, 0.78f, 0.74f), 0.28f, 0f);
            PaintYellow = Lit("PaintYellow", new Color(0.78f, 0.62f, 0.16f), 0.3f, 0f);
            Roof = Lit("Roof", new Color(0.3f, 0.3f, 0.32f), 0.12f, 0f, MakeNoiseTexture(256, new Color(0.31f, 0.3f, 0.31f), 0.2f, 17));
            Metal = Lit("Metal", new Color(0.55f, 0.57f, 0.6f), 0.72f, 0.85f, MakeNoiseTexture(128, new Color(0.55f, 0.57f, 0.6f), 0.1f, 5));
            Wood = Lit("Wood", new Color(0.35f, 0.22f, 0.12f), 0.22f, 0f, MakeNoiseTexture(128, new Color(0.33f, 0.21f, 0.12f), 0.16f, 12));
            Plastic = Lit("Plastic", new Color(0.08f, 0.08f, 0.09f), 0.55f, 0f);
            Rubber = Lit("Rubber", new Color(0.035f, 0.035f, 0.04f), 0.12f, 0f);
            DarkGlass = Glass("GlassDark", new Color(0.02f, 0.05f, 0.08f, 0.78f), 0.96f);
            Water = MakeWater();
            Foam = TransparentLit("Foam", new Color(0.93f, 0.98f, 1f, 0.75f), 0.05f); Foam.SetTexture("_BaseMap", FoamTexture()); Foam.SetFloat("_SpecularHighlights", 0f); Foam.SetFloat("_EnvironmentReflections", 0f); Foam.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); Foam.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            PalmTrunk = Lit("PalmTrunk", new Color(0.34f, 0.24f, 0.14f), 0.15f, 0f, MakeNoiseTexture(128, new Color(0.35f, 0.25f, 0.15f), 0.2f, 9));
            PalmLeaf = Lit("PalmLeaf", new Color(0.1f, 0.4f, 0.18f), 0.2f, 0f);

            LampWarm = Emissive("LampWarm", new Color(1f, 0.7f, 0.32f) * 2.4f);
            LampRed = Emissive("LampRed", new Color(1f, 0.08f, 0.06f) * 3f);
            LampBlue = Emissive("LampBlue", new Color(0.08f, 0.35f, 1f) * 3f);
            LampWhite = Emissive("LampWhite", new Color(1f, 0.97f, 0.9f) * 2.6f);

            City(Asphalt, "asfalt", 0.30f, 0.85f, 0.46f, 2); City(AsphaltPlain, "asfalt", 0.30f, 0.85f, 0.46f); City(Sidewalk, "beton", 0.40f, 0.7f, 0.60f); City(Sand, "kum", 0.30f, 0.8f, 0.72f); City(Grass, "cim", 0.45f, 0.95f, 0.74f); City(Concrete, "beton", 0.35f, 0.9f, 0.62f); City(Roof, "cati", 0.35f, 0.8f, 0.80f); City(Wood, "ahsap", 0.55f, 0.8f, 0f); City(PalmTrunk, "kabuk", 0.8f, 0.9f, 0.2f);
            MakeFacadeSet(); ApplySurfaces();
            Skybox = MakeSky();
            Ready = true;
        }

        // ---------------------------------------------------------------- real surfaces (computers only)
        static Shader citySh; static bool cityAsked; static readonly Dictionary<string, Material> photo = new Dictionary<string, Material>();
        /// <summary>Photo textures, mirroring windows, snow in patches and leafy trees in Los Angeles and Ortaköy: not on phones, the smart board or very weak computers.</summary>
        public static bool Fancy { get { if (!cityAsked) { cityAsked = true; if (!GInput.Light && !SmartBoard.On && DeviceProfile.Detected > 0 && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcEskiYuzey") < 0) { citySh = Resources.Load<Shader>("Fx/SehirYuzey"); Material g = Photo("gurultu"), k = Photo("yaprak"); if (g == null || k == null || citySh != null && !citySh.isSupported) citySh = null; if (citySh != null) { Shader.SetGlobalTexture("_VcNoise", g.GetTexture("_DetailAlbedoMap")); Shader.SetGlobalTexture("_VcSnowN", k.GetTexture("_DetailNormalMap")); } } } return citySh != null; } }
        static Material Photo(string n) { Material m; if (!photo.TryGetValue(n, out m)) photo[n] = m = Resources.Load<Material>("Fx/Doku/" + n); return m; }
        /// <summary>Lays a photo texture (tile = tiles per metre) over a painted material. kind: 0 plain, 1 facade with glass, 2 road with lanes. snow: how much of it stays here.</summary>
        public static Material City(Material m, string tex, float tile, float strength, float snow, int kind = 0)
        {
            if (!Fancy || m == null) return m; Material f = Photo(tex); if (f == null) return m; int q = m.renderQueue; m.shader = citySh; m.renderQueue = q; m.SetTexture("_DetailAlbedoMap", f.GetTexture("_DetailAlbedoMap")); m.SetTexture("_DetailNormalMap", f.GetTexture("_DetailNormalMap"));
            m.SetFloat("_DetailNormalMapScale", tile); m.SetFloat("_ClearCoatMask", strength); m.SetFloat("_ClearCoatSmoothness", kind); m.SetFloat("_Parallax", snow); m.SetFloat("_BumpScale", kind == 1 && m.GetTexture("_BumpMap") != null ? 1f : 0f); m.enableInstancing = true; return m;
        }
        /// <summary>The leaves of a tree in this colour (cards made by Crown).</summary>
        public static Material Leaves(Color c, float snow = 0.62f)
        {
            Material f = Photo("yaprak"); Material m = new Material(citySh) { name = "Yaprak" }; m.SetTexture("_BaseMap", f.GetTexture("_DetailAlbedoMap")); m.SetColor("_BaseColor", new Color(c.r * 1.9f + 0.18f, c.g * 1.25f + 0.18f, c.b * 1.5f + 0.16f)); m.SetFloat("_ClearCoatSmoothness", 3f); m.SetFloat("_Parallax", snow); m.SetFloat("_Cull", 0f); m.SetFloat("_Cutoff", 0.38f); m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Smoothness", 0.22f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; m.enableInstancing = true; return m;
        }
        /// <summary>Twigs of leaves around a middle point, all turned outwards: the cards of one crown.</summary>
        public static void Crown(System.Random r, Vector3 c, Vector3 rad, int cards, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            float turn = (float)r.NextDouble() * 6f;
            for (int i = 0; i < cards; i++)
            {
                float y = 1f - (i + 0.5f) / cards * 1.86f, q = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), an = i * 2.39996f + turn; Vector3 d = new Vector3(Mathf.Cos(an) * q, y, Mathf.Sin(an) * q); float deep = i % 4 == 3 ? 0.42f : 0.66f + 0.22f * (float)r.NextDouble();
                Vector3 side = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, d); float roll = (float)r.NextDouble() * 6.28f; Vector3 a = side * Mathf.Cos(roll) + up * Mathf.Sin(roll), b = -side * Mathf.Sin(roll) + up * Mathf.Cos(roll); b = (b + d * (0.25f + 0.9f * (float)r.NextDouble())).normalized; a = Vector3.Cross(b, Vector3.Cross(a, b)).normalized;
                float s = 0.44f + 0.16f * (float)r.NextDouble(); int u0 = r.Next(2), v0 = r.Next(2), at = v.Count; for (int k = 0; k < 4; k++) { float x = k == 0 || k == 3 ? -1f : 1f, z = k < 2 ? -1f : 1f; Vector3 p = d * deep + (a * x + b * z) * s; v.Add(c + Vector3.Scale(p, rad)); n.Add((Vector3.Scale(p, rad).normalized * 0.8f + d * 0.35f + Vector3.up * 0.12f).normalized); uv.Add(new Vector2((u0 + (x + 1f) * 0.5f) * 0.5f, (v0 + (z + 1f) * 0.5f) * 0.5f)); }
                t.Add(at); t.Add(at + 2); t.Add(at + 1); t.Add(at); t.Add(at + 3); t.Add(at + 2);
            }
        }
        static readonly Mesh[] crowns = new Mesh[4];
        /// <summary>A ready crown of diameter 1 around the origin (four different ones).</summary>
        public static Mesh CrownMesh(int k)
        {
            k = ((k % 4) + 4) % 4; if (crowns[k] != null) return crowns[k]; List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>(); Crown(new System.Random(k * 31 + 7), Vector3.zero, Vector3.one * 0.5f, 44, v, n, uv, t);
            Mesh m = new Mesh { name = "Tac" + k }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return crowns[k] = m;
        }
        /// <summary>A normal map from heights (0..1), seamless.</summary>
        static Texture2D Relief(float[] h, int S, float power)
        {
            Color32[] px = new Color32[S * S]; System.Threading.Tasks.Parallel.For(0, S, y => { for (int x = 0; x < S; x++) { float dx = h[y * S + (x + 1) % S] - h[y * S + (x + S - 1) % S], dy = h[(y + 1) % S * S + x] - h[(y + S - 1) % S * S + x]; Vector3 n = new Vector3(-dx * power, -dy * power, 1f); n /= Mathf.Sqrt(n.x * n.x + n.y * n.y + 1f); px[y * S + x] = new Color32((byte)(n.x * 127.5f + 127.5f), (byte)(n.y * 127.5f + 127.5f), (byte)(n.z * 127.5f + 127.5f), 255); } });
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; t.SetPixels32(px); t.Apply(true, true); return t;
        }
        /// <summary>Turns a painted wall into a real one: the darker panes lie deeper and mirror. glass: which pixels are panes.</summary>
        public static Material CityWall(Material m, Color32[] px, bool[] glass, int S, string tex, float tile, float strength)
        {
            if (!Fancy) return m; float[] h = new float[S * S]; for (int i = 0; i < h.Length; i++) { Color32 c = px[i]; h[i] = glass[i] ? 0f : 0.62f + 0.38f * ((c.r * 0.3f + c.g * 0.59f + c.b * 0.11f) / 255f); px[i].a = (byte)(glass[i] ? 255 : 0); }
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 12 }; t.SetPixels32(px); t.Apply(true, true); m.SetTexture("_BaseMap", t); m.SetTexture("_BumpMap", Relief(h, S, 2.2f)); return City(m, tex, tile, strength, 0.5f, 1);
        }
        static float H(int a, int b) { uint x = (uint)(a * 374761393 + b * 668265263); x = (x ^ (x >> 13)) * 1274126177u; return ((x ^ (x >> 16)) & 0xffffff) / 16777215f; }
        /// <summary>The fine version of a facade: frames, sills, blinds, curtains and rooms that are lit differently.</summary>
        static void FineFacade(Material m, Color wall, Color window, bool curtainWall, int seed)
        {
            const int S = 1024; const int cols = 6, rows = 4; Color32[] px = new Color32[S * S], em = new Color32[S * S]; bool[] gl = new bool[S * S]; float[] h = new float[S * S];
            float x0 = curtainWall ? 0.03f : 0.20f, x1 = 1f - x0, y0 = curtainWall ? 0.06f : 0.24f, y1 = curtainWall ? 0.95f : 0.84f; Color trim = Color.Lerp(wall, Color.white, 0.45f), frame = curtainWall ? new Color(0.10f, 0.11f, 0.13f) : seed % 2 == 0 ? new Color(0.88f, 0.87f, 0.84f) : new Color(0.16f, 0.15f, 0.15f);
            System.Threading.Tasks.Parallel.For(0, S, y =>
            {
                for (int x = 0; x < S; x++)
                {
                    float gx = x / (float)S * cols, gy = y / (float)S * rows; int cx = (int)gx, cy = (int)gy, id = cy * cols + cx; float fx = gx - cx, fy = gy - cy, r1 = H(id, seed), r2 = H(id, seed + 7), r3 = H(id, seed + 13); int at = y * S + x; Color c = wall * (0.97f + 0.05f * H(x, y + 3)); float ht = 0.8f; Color e = Color.black; bool g = false; const float E = 0.028f;
                    if (fy > 0.955f || fy < 0.012f) { c = Color.Lerp(wall, trim, 0.6f); ht = 0.95f; }                                             // band between the floors
                    if (!curtainWall && fx > x0 - 0.055f && fx < x1 + 0.055f && fy > y0 - 0.02f && fy < y1 + 0.055f) { c = trim; ht = 1f; }         // surround
                    if (!curtainWall && fx > x0 - 0.075f && fx < x1 + 0.075f && fy > y0 - 0.06f && fy < y0 - 0.012f) { c = trim * 0.92f; ht = 1.15f; }  // sill
                    if (!curtainWall && fy <= y0 - 0.06f && fy > y0 - 0.16f && fx > x0 - 0.05f && fx < x1 + 0.05f) c *= 0.90f + 0.10f * Mathf.Clamp01((y0 - 0.06f - fy) * 10f);   // dirt under it
                    if (fx > x0 && fx < x1 && fy > y0 && fy < y1)
                    {
                        float wx = (fx - x0) / (x1 - x0), wy = (fy - y0) / (y1 - y0), mid = Mathf.Abs(wx - 0.5f), ex = E / (x1 - x0), ey = E / (y1 - y0) * 1.1f; bool fr = wx < ex || wx > 1f - ex || wy < ey || wy > 1f - ey || mid < ex * 0.55f || !curtainWall && Mathf.Abs(wy - 0.68f) < ey * 0.5f;
                        if (fr) { c = frame * (0.95f + 0.05f * H(x, y)); ht = 0.35f; }
                        else
                        {
                            g = true; ht = 0f; bool lit = r1 < (curtainWall ? 0.34f : 0.40f); Color room = Color.Lerp(new Color(0.05f, 0.06f, 0.075f), new Color(0.15f, 0.17f, 0.20f), wy); Color warm = r2 < 0.2f ? new Color(0.62f, 0.78f, 1f) : Color.Lerp(new Color(1f, 0.74f, 0.42f), Color.Lerp(new Color(1f, 0.88f, 0.68f), window, 0.25f), r3); float light = (0.32f + 0.55f * r3) * (0.55f + 0.6f * wy) * (1f - 0.35f * mid * 2f);
                            float curt = 0.5f - 0.5f * r2 * 0.75f, fold = 0.82f + 0.18f * Mathf.Sin(wx * 90f + r1 * 9f);
                            if (!curtainWall && r3 > 0.35f && mid > 0.5f - curt * 0.42f) { room = new Color(0.62f, 0.59f, 0.53f) * fold * (0.8f + 0.2f * r1); light *= 0.55f * fold; g = false; ht = 0.02f; }
                            else if (r2 > 0.62f && wy > 0.25f + r3 * 0.6f) { float slat = Mathf.Repeat(wy * 22f, 1f); room = new Color(0.60f, 0.59f, 0.56f) * (0.72f + 0.28f * slat); light *= 0.45f + 0.3f * slat; g = false; ht = 0.02f; }
                            else if (wy < 0.30f + 0.2f * r2 && Mathf.Abs(wx - 0.25f - 0.5f * r3) < 0.16f) { room *= 0.6f; light *= 0.35f; }   // something stands in the room
                            c = room; if (lit) e = warm * light;
                        }
                    }
                    c.a = g ? 1f : 0f; px[at] = c; gl[at] = g; em[at] = e; h[at] = ht;
                }
            });
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 12 }; t.SetPixels32(px); t.Apply(true, true); m.SetTexture("_BaseMap", t);
            Texture2D q = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; q.SetPixels32(em); q.Apply(true, true); m.SetTexture("_EmissionMap", q); m.SetTexture("_BumpMap", Relief(h, S, 1.6f)); m.SetFloat("_Smoothness", 0.16f); m.SetFloat("_Metallic", 0f);
            City(m, curtainWall ? "beton" : "siva", 0.42f, 0.75f, 0.5f, 1);
        }

        private static float wetness = -1f;

        /// <summary>Rain makes roads and pavements glossy: smoothness up, albedo darker (reflects the sky and neon).</summary>
        public static void SetWetness(float w)
        {
            w = Mathf.Clamp01(w);
            if (Mathf.Abs(w - wetness) < 0.01f || Asphalt == null) return;
            wetness = w;
            ApplySurfaces();
        }

        private static float snowCover = 0f;
        public static float Snow { get { return snowCover; } }
        /// <summary>Hides the snow of the city surfaces for one camera (the small map) and brings it back.</summary>
        public static void SnowLook(bool on) { if (!Fancy || snowCover < 0.01f) return; Vector4 v = Shader.GetGlobalVector("_VcSnow"); v.w = on ? snowCover : 0f; Shader.SetGlobalVector("_VcSnow", v); }
        /// <summary>Winter: 0 = no snow, 1 = everything white (roads packed grey-white and icy-glossy).</summary>
        public static void SetSnow(float s)
        {
            s = Mathf.Clamp01(s);
            if (Mathf.Abs(s - snowCover) < 0.01f || Asphalt == null) return;
            snowCover = s;
            ApplySurfaces();
        }

        // the ground textures are tinted (green grass, grey asphalt), so a colour tint alone can't make them white:
        // from half cover on, every ground material swaps to a white snow texture (and back when it melts)
        static Texture2D snowTex, slushTex;
        static readonly System.Collections.Generic.Dictionary<Material, Texture> origTex = new System.Collections.Generic.Dictionary<Material, Texture>();
        static bool snowSwapped; 
        static void SwapSnowTextures(bool on)
        {
            if (on == snowSwapped) return;
            snowSwapped = on; if (Fancy) return;   // the city surface lays its own snow
            if (snowTex == null) { snowTex = MakeSnowTexture(new Color(0.84f, 0.87f, 0.91f), 0.06f, 91); slushTex = MakeSnowTexture(new Color(0.62f, 0.64f, 0.66f), 0.13f, 92); }
            Material[] ground = { Grass, Sand, Roof, Concrete, Sidewalk, Asphalt, AsphaltPlain };
            foreach (Material m in ground)
            {
                if (m == null) continue;
                if (on)
                {
                    if (!origTex.ContainsKey(m)) origTex[m] = m.GetTexture("_BaseMap");
                    m.SetTexture("_BaseMap", m == Asphalt || m == AsphaltPlain ? slushTex : snowTex);
                }
                else if (origTex.ContainsKey(m)) m.SetTexture("_BaseMap", origTex[m]);
            }
        }

        // other materials that whiten in winter (Ortaköy, tree crowns): a snowy texture of their own, or their colour turned white
        class Snowed { public Material m; public Color c, to; public Texture t, snow; }
        static readonly System.Collections.Generic.List<Snowed> snowed = new System.Collections.Generic.List<Snowed>();
        public static Material Snowy(Material m, float amount, Texture2D snow = null)
        {
            if (Fancy && m.shader == citySh) { m.SetFloat("_Parallax", snow != null ? 0.60f : Mathf.Max(0.5f, amount * 0.88f)); return m; }
            Color c = m.GetColor("_BaseColor");
            Snowed s = new Snowed { m = m, c = c, t = m.GetTexture("_BaseMap"), snow = snow, to = snow != null ? Color.white : Color.Lerp(c, new Color(0.86f, 0.89f, 0.94f), amount) };
            snowed.Add(s); Whiten(s, snowSwapped); return m;
        }
        static float snowNightAt = -1f;
        /// <summary>White snow would glow in the dark: after sunset it turns a deep blue-grey.</summary>
        static Color SnowNight { get { return Color.Lerp(Color.white, new Color(0.40f, 0.46f, 0.60f), night); } }
        static void Whiten(Snowed s, bool on) { if (s.m == null) return; s.m.SetColor("_BaseColor", on ? s.to * SnowNight : s.c); if (s.snow != null) s.m.SetTexture("_BaseMap", on ? s.snow : s.t); }

        /// <summary>Trodden snow: soft, seamless light and dark patches with fine grain.</summary>
        static Texture2D MakeSnowTexture(Color c, float depth, int seed)
        {
            const int S = 256; System.Random r = new System.Random(seed); Color[] px = new Color[S * S]; float[][] g = new float[3][]; int[] cells = { 5, 13, 37 }; float[] k = { 0.5f, 0.3f, 0.2f };
            for (int o = 0; o < 3; o++) { g[o] = new float[cells[o] * cells[o]]; for (int i = 0; i < g[o].Length; i++) g[o][i] = (float)r.NextDouble() - 0.5f; }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float n = 0f;
                for (int o = 0; o < 3; o++)
                {
                    int q = cells[o]; float fx = x * q / (float)S, fy = y * q / (float)S; int x0 = (int)fx, y0 = (int)fy, x1 = (x0 + 1) % q, y1 = (y0 + 1) % q; fx = Mathf.SmoothStep(0f, 1f, fx - x0); fy = Mathf.SmoothStep(0f, 1f, fy - y0);
                    n += k[o] * Mathf.Lerp(Mathf.Lerp(g[o][y0 * q + x0], g[o][y0 * q + x1], fx), Mathf.Lerp(g[o][y1 * q + x0], g[o][y1 * q + x1], fx), fy);
                }
                n = n * 2f * depth + ((float)r.NextDouble() - 0.5f) * 0.03f; px[y * S + x] = new Color(c.r + n, c.g + n, c.b + n, 1f);
            }
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            t.SetPixels(px); t.Apply(true, true); return t;
        }

        static void ApplySurfaces()
        {
            Color sc = Color.Lerp(new Color(0.80f, 0.83f, 0.88f), new Color(0.27f, 0.31f, 0.43f), night); Shader.SetGlobalVector("_VcSnow", new Vector4(sc.r, sc.g, sc.b, snowCover)); Shader.SetGlobalVector("_VcWet", new Vector4(snowCover > 0.2f ? 0f : Mathf.Max(0f, wetness), 0f, 0f, 0f));
            bool was = snowSwapped;
            SwapSnowTextures(snowCover >= 0.5f);
            if (was != snowSwapped) foreach (Snowed q in snowed) Whiten(q, snowSwapped);
            if (snowSwapped && Fancy) { if (Mathf.Abs(night - snowNightAt) > 0.02f) { snowNightAt = night; foreach (Snowed q in snowed) Whiten(q, true); } if (PalmLeaf != null) PalmLeaf.SetColor("_BaseColor", new Color(0.66f, 0.75f, 0.74f) * SnowNight); }
            else if (snowSwapped)
            {
                // snow textures carry the colour; the tint only fades it in a little and adds the icy gloss on roads
                float k = Mathf.InverseLerp(0.5f, 1f, snowCover);
                Color white = Color.Lerp(new Color(0.8f, 0.82f, 0.85f), Color.white, k) * SnowNight;
                foreach (Material m in new[] { Grass, Sand, Roof, Concrete, Sidewalk }) if (m != null) m.SetColor("_BaseColor", white);
                if (PalmLeaf != null) PalmLeaf.SetColor("_BaseColor", new Color(0.66f, 0.75f, 0.74f) * SnowNight);
                if (Mathf.Abs(night - snowNightAt) > 0.02f) { snowNightAt = night; foreach (Snowed q in snowed) Whiten(q, true); }
                foreach (Material m in new[] { Asphalt, AsphaltPlain }) if (m != null) { m.SetColor("_BaseColor", white); m.SetFloat("_Smoothness", 0.34f); }
                return;
            }
            float w = Mathf.Max(0f, wetness), s = Fancy ? 0f : snowCover; if (Fancy && snowCover > 0.2f) w = 0f;
            Color road = Color.Lerp(Color.Lerp(new Color(0.2f, 0.21f, 0.23f), new Color(0.09f, 0.1f, 0.12f), w), new Color(0.72f, 0.75f, 0.8f), s * 0.85f);
            float roadSmooth = Mathf.Max(Mathf.Lerp(0.24f, 0.92f, w), s * 0.7f);
            Asphalt.SetFloat("_Smoothness", roadSmooth); Asphalt.SetColor("_BaseColor", road);
            if (AsphaltPlain != null) { AsphaltPlain.SetFloat("_Smoothness", roadSmooth); AsphaltPlain.SetColor("_BaseColor", road); }
            Sidewalk.SetFloat("_Smoothness", Mathf.Lerp(Mathf.Lerp(0.2f, 0.78f, w), 0.35f, s));
            Sidewalk.SetColor("_BaseColor", Color.Lerp(Color.Lerp(new Color(0.58f, 0.56f, 0.53f), new Color(0.32f, 0.31f, 0.31f), w), new Color(0.93f, 0.95f, 1f), s));
            Concrete.SetFloat("_Smoothness", Mathf.Lerp(0.15f, 0.6f, w));
            Concrete.SetColor("_BaseColor", Color.Lerp(new Color(0.38f, 0.39f, 0.42f), new Color(0.85f, 0.87f, 0.9f), s * 0.8f));
            if (Grass != null) Grass.SetColor("_BaseColor", Color.Lerp(new Color(0.36f, 0.62f, 0.30f), new Color(0.95f, 0.97f, 1f), s));
            if (Sand != null) Sand.SetColor("_BaseColor", Color.Lerp(new Color(0.92f, 0.77f, 0.53f), new Color(0.96f, 0.97f, 1f), s * 0.9f));
            if (Roof != null) Roof.SetColor("_BaseColor", Color.Lerp(new Color(0.3f, 0.3f, 0.32f), new Color(0.95f, 0.96f, 1f), s));
            if (PalmLeaf != null && !(Fancy && snowSwapped)) PalmLeaf.SetColor("_BaseColor", Color.Lerp(new Color(0.1f, 0.4f, 0.18f), new Color(0.75f, 0.82f, 0.8f), s * 0.6f));
        }

        static Shader FindShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader s = Shader.Find(names[i]);
                if (s != null) return s;
            }
            return null;
        }

        static Material Lit(string name, Color color, float smooth, float metal, Texture2D tex = null)
        {
            Material m = new Material(LitShader);
            m.name = name;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one);
            }
            m.enableInstancing = true;
            return m;
        }

        public static Material CarPaint(Color c)
        {
            int key = ColorKey(c);
            Material m;
            if (carPaint.TryGetValue(key, out m)) return m;
            m = Lit("CarPaint_" + key, c, 0.82f, 0.55f);
            carPaint[key] = m;
            return m;
        }

        public static Material Cloth(Color c)
        {
            int key = ColorKey(c);
            Material m;
            if (cloth.TryGetValue(key, out m)) return m;
            m = Lit("Cloth_" + key, c, 0.16f, 0f);
            cloth[key] = m;
            return m;
        }

        public static Material Skin(Color c)
        {
            int key = ColorKey(c);
            Material m;
            if (skin.TryGetValue(key, out m)) return m;
            m = Lit("Skin_" + key, c, 0.32f, 0f);
            skin[key] = m;
            return m;
        }

        public static Material Glass(string key, Color tint, float smooth = 0.92f)
        {
            Material m;
            if (glassTints.TryGetValue(key, out m)) return m;
            m = TransparentLit(key, tint, smooth);
            m.SetFloat("_Metallic", 0.25f);
            glassTints[key] = m;
            return m;
        }

        /// <summary>Broken, lacy foam: thick at the sand, torn into threads towards the open sea.</summary>
        static Texture2D FoamTexture()
        {
            const int W = 64, H = 256; Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "Foam", wrapMode = TextureWrapMode.Repeat };
            Color32[] c = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H, a = v * Mathf.PI * 2f, n = Mathf.PerlinNoise(Mathf.Cos(a) * 5f + 9f + u * 3f, Mathf.Sin(a) * 5f + 9f), f = Mathf.PerlinNoise(Mathf.Cos(a) * 22f + 40f + u * 9f, Mathf.Sin(a) * 22f + 40f);
                float edge = 0.35f + n * 0.5f, k = Mathf.Clamp01((edge - u) * 5f) * Mathf.Clamp01(0.35f + f) * Mathf.Clamp01(u * 9f), lace = Mathf.Abs(f - 0.5f) < 0.06f ? 0.35f * (1f - u) : 0f;
                c[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(Mathf.Max(k, lace)) * 255f));
            }
            t.SetPixels32(c); t.Apply(true); return t;
        }

        static Material TransparentLit(string name, Color color, float smooth)
        {
            Material m = new Material(LitShader);
            m.name = name;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.enableInstancing = true;
            return m;
        }

        static Material Emissive(string name, Color color)
        {
            Material m = new Material(UnlitShader);
            m.name = name;
            m.SetColor("_BaseColor", color);
            return m;
        }

        static Material MakeWater()
        {
            Material m = TransparentLit("Water", new Color(0.015f, 0.14f, 0.2f, 0.78f), 0.95f);
            Texture2D n = MakeWaterNormal();
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", 0.55f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0.15f);
            return m;
        }

        static Material MakeSky()
        {
            Shader s = Shader.Find("ViceCity/Sky");
            if (s == null) s = Shader.Find("Skybox/Procedural");
            Material m = new Material(s);
            m.name = "ViceSky";
            return m;
        }

        static void MakeFacadeSet()
        {
            AddFacade("deco", new Color(0.92f, 0.68f, 0.55f), new Color(1f, 0.42f, 0.65f), false);
            AddFacade("deco2", new Color(0.55f, 0.86f, 0.86f), new Color(0.2f, 0.95f, 1f), false);
            AddFacade("glass", new Color(0.06f, 0.13f, 0.24f), new Color(0.25f, 0.65f, 1f), true);
            AddFacade("latin", new Color(0.9f, 0.55f, 0.36f), new Color(1f, 0.6f, 0.2f), false);
            AddFacade("suburban", new Color(0.78f, 0.8f, 0.72f), new Color(1f, 0.82f, 0.52f), false);
            AddFacade("industrial", new Color(0.45f, 0.47f, 0.48f), new Color(0.85f, 0.9f, 0.75f), false);
            AddFacade("luxury", new Color(0.24f, 0.26f, 0.34f), new Color(1f, 0.7f, 0.35f), true);
            AddFacade("island", new Color(0.86f, 0.84f, 0.74f), new Color(1f, 0.78f, 0.45f), false);
        }

        public static Material Textured(string name, Texture2D tex, float smooth) { return Lit(name, Color.white, smooth, 0f, tex); }

        /// <summary>A facade with its own textures whose windows light up at night like the others.</summary>
        public static Material AddFacadeTexture(string id, Texture2D tex, Texture2D emit, Color window)
        {
            Material m = Lit("Facade_" + id, Color.white, 0.18f, 0f, tex);
            m.SetTexture("_EmissionMap", emit);
            m.SetColor("_EmissionColor", window * Mathf.Lerp(0.02f, 2.2f, night));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            facades[id] = m; facadeEmissive[id] = window;
            return m;
        }

        static void AddFacade(string id, Color baseColor, Color windowColor, bool glass)
        {
            if (Fancy) { Material fm = Lit("Facade_" + id, Color.white, 0.2f, 0f); fm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; FineFacade(fm, baseColor, windowColor, glass, id.Length * 7 + id[0] + id[id.Length - 1]); fm.SetColor("_EmissionColor", Color.black); facades[id] = fm; facadeEmissive[id] = Color.white; LaLook.Info[fm] = new System.Collections.Generic.KeyValuePair<Color, bool>(baseColor, glass); return; }
            Texture2D baseTex = MakeFacadeTexture(baseColor, windowColor, glass, false);
            Texture2D emitTex = MakeFacadeTexture(baseColor, windowColor, glass, true);
            Material m = Lit("Facade_" + id, Color.white, glass ? 0.8f : 0.22f, glass ? 0.3f : 0f, baseTex);
            m.SetTexture("_EmissionMap", emitTex);
            m.SetColor("_EmissionColor", Color.black);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            facades[id] = m;
            facadeEmissive[id] = windowColor;
        }

        public static Material Facade(string architecture)
        {
            if (architecture == "deco") return facades[UnityEngine.Random.value > 0.5f ? "deco" : "deco2"];
            if (architecture == "glass") return facades["glass"];
            if (architecture == "latin") return facades["latin"];
            if (architecture == "suburban") return facades["suburban"];
            if (architecture == "industrial") return facades["industrial"];
            if (architecture == "mansion") return facades["luxury"];
            if (architecture == "island") return facades["island"];
            return facades["deco"];
        }

        public static Material Neon(Color color, string key = null)
        {
            if (key == null) key = ColorKey(color).ToString();
            Material m;
            if (neon.TryGetValue(key, out m)) return m;
            m = Emissive("Neon_" + key, color * 2.2f);
            neon[key] = m;
            neonBase[key] = color;
            return m;
        }

        public static void SetNight(float night01)
        {
            rawNight = night01; night = Mathf.Clamp01(night01) * Lights; if (snowSwapped) ApplySurfaces();
            foreach (var kv in facades)
            {
                Color c = facadeEmissive[kv.Key];
                kv.Value.SetColor("_EmissionColor", c * Mathf.Lerp(0.02f, 2.2f, night));
            }
            foreach (var kv in neon)
            {
                Color c = neonBase[kv.Key];
                kv.Value.SetColor("_BaseColor", c * Mathf.Lerp(1.05f, 2.7f, night));
            }
        }

        public static float Night { get { return night; } } static float rawNight;
        /// <summary>7.11: the power of the city: 0 = a black-out, 1 = as always.</summary>
        public static float Lights = 1f; public static void SetLights(float k) { Lights = k; SetNight(rawNight); }

        static int ColorKey(Color c)
        {
            Color32 c32 = c;
            return (c32.r << 24) | (c32.g << 16) | (c32.b << 8) | c32.a;
        }

        static Texture2D MakeAsphaltTexture(bool markings = true)
        {
            int s = 512;
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 12;
            System.Random r = new System.Random(44);
            Color[] px = new Color[s * s];
            float seed = 3.7f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s;
                    float v = (float)y / s;
                    // Aggregate grain plus large patched repairs.
                    float grain = ((float)r.NextDouble() - 0.5f) * 0.045f;
                    float patch = Mathf.PerlinNoise(u * 4.1f + seed, v * 3.3f) - 0.5f;
                    float polish = Mathf.PerlinNoise(u * 1.7f + 9.3f, v * 1.9f + 2.1f) - 0.5f;
                    float baseC = 0.118f + grain + patch * 0.06f + polish * 0.03f;
                    Color c = new Color(baseC, baseC * 1.03f, baseC * 1.10f);

                    // Tyre tracks polish the two lanes each side of the centre.
                    float[] tracks = { 0.135f, 0.345f, 0.655f, 0.865f };
                    for (int k = 0; k < tracks.Length; k++)
                    {
                        float d = Mathf.Abs(u - tracks[k]);
                        if (d < 0.05f) c *= 1f - (1f - d / 0.05f) * 0.10f;
                    }

                    // Tar seams along the kerb and across the tile.
                    if (Mathf.Abs(u - 0.5f) < 0.0035f && Mathf.Abs(v - 0.5f) > 0.16f) c *= 0.72f;
                    if (Mathf.Abs(v - 0.5f) < 0.003f && Mathf.Abs(u - 0.5f) > 0.2f) c *= 0.78f;

                    float edge = Mathf.SmoothStep(0f, 1f, (0.038f - u) / 0.038f) + Mathf.SmoothStep(0f, 1f, (u - 0.962f) / 0.038f);
                    if (!markings) { px[y * s + x] = c; continue; }
                    bool centre = u > 0.478f && u < 0.522f;
                    bool lane = (u > 0.247f && u < 0.259f) || (u > 0.741f && u < 0.753f);
                    bool dash = (v % 0.5f) < 0.26f;
                    if (edge > 0f) c = Color.Lerp(c, new Color(0.82f, 0.8f, 0.72f), Mathf.Clamp01(edge) * (0.82f - grain));
                    if (centre) c = Color.Lerp(c, new Color(0.85f, 0.66f, 0.17f), 0.88f - grain);
                    if (lane && dash) c = Color.Lerp(c, new Color(0.84f, 0.82f, 0.74f), 0.78f - grain);
                    px[y * s + x] = c;
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D MakeSidewalkTexture()
        {
            int s = 512;
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            Color[] px = new Color[s * s];
            System.Random r = new System.Random(19);
            // Per-slab tint so the pavement does not read as one flat colour.
            float[] slabTint = new float[16];
            for (int i = 0; i < slabTint.Length; i++) slabTint[i] = 0.94f + (float)r.NextDouble() * 0.1f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float n = ((float)r.NextDouble() - 0.5f) * 0.035f;
                    float stain = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) - 0.5f;
                    int sx = (x / 128) % 4, sy = (y / 128) % 4;
                    int slab = sy * 4 + sx;
                    int gx = x % 128, gy = y % 128;
                    float grout = (gx < 3 || gy < 3) ? -0.12f : 0f;
                    float c = 0.5f * slabTint[slab] + n + grout + stain * 0.05f;
                    px[y * s + x] = new Color(c, c * 0.985f, c * 0.94f);
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D MakeNoiseTexture(int s, Color baseColor, float variance, int seed)
        {
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            Color[] px = new Color[s * s];
            System.Random r = new System.Random(seed);
            for (int i = 0; i < px.Length; i++)
            {
                float n = ((float)r.NextDouble() - 0.5f) * variance;
                px[i] = new Color(baseColor.r + n, baseColor.g + n, baseColor.b + n);
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        /// <summary>
        /// One tile = 12 m wide x 14 m tall (6 windows across, 4 floors). Windows have a
        /// recessed frame, a sill, a glass gradient and a reflection streak, which reads
        /// far better than flat black rectangles at street level.
        /// </summary>
        static Texture2D MakeFacadeTexture(Color baseColor, Color windowColor, bool glass, bool emissionOnly)
        {
            int s = 512;
            int cols = 6, rows = 4;
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            Color[] px = new Color[s * s];
            System.Random r = new System.Random(glass ? 8 : 81);

            int cells = cols * rows;
            float[] litChance = new float[cells];
            Color[] litTint = new Color[cells];
            for (int i = 0; i < cells; i++)
            {
                litChance[i] = (float)r.NextDouble();
                float w = 0.55f + (float)r.NextDouble() * 0.45f;
                // Mostly warm bulbs, a few cool televisions.
                litTint[i] = r.NextDouble() < 0.22f
                    ? Color.Lerp(windowColor, new Color(0.55f, 0.75f, 1f), 0.6f) * w
                    : Color.Lerp(windowColor, new Color(1f, 0.9f, 0.72f), 0.45f) * w;
            }

            float wallNoiseSeed = (float)r.NextDouble() * 10f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float gx = (x / (float)s) * cols;
                    float gy = (y / (float)s) * rows;
                    int cx = Mathf.FloorToInt(gx);
                    int cy = Mathf.FloorToInt(gy);
                    int cell = cy * cols + cx;
                    float fx = gx - cx;
                    float fy = gy - cy;

                    float x0 = glass ? 0.035f : 0.19f;
                    float x1 = glass ? 0.965f : 0.81f;
                    float y0 = glass ? 0.07f : 0.24f;
                    float y1 = glass ? 0.93f : 0.845f;
                    bool window = fx > x0 && fx < x1 && fy > y0 && fy < y1;
                    bool frame = !window && fx > x0 - 0.045f && fx < x1 + 0.045f && fy > y0 - 0.035f && fy < y1 + 0.035f;

                    // Wall: mottled plaster plus faint vertical weathering.
                    float grain = ((float)r.NextDouble() - 0.5f) * 0.055f;
                    float streak = Mathf.PerlinNoise(x * 0.07f + wallNoiseSeed, y * 0.008f) - 0.5f;
                    Color wall = baseColor * (0.94f + grain + streak * 0.09f);

                    if (emissionOnly)
                    {
                        if (window && litChance[cell] < (glass ? 0.3f : 0.16f))
                            px[y * s + x] = litTint[cell];
                        else
                            px[y * s + x] = Color.black;
                        continue;
                    }

                    Color c = wall;
                    if (frame)
                    {
                        c = wall * 0.78f;
                        c += new Color(0.02f, 0.02f, 0.025f);
                    }
                    if (window)
                    {
                        // Recessed glass: darker at the top, sky reflection in the middle.
                        Color glassCol = Color.Lerp(new Color(0.022f, 0.032f, 0.05f), new Color(0.10f, 0.14f, 0.20f), fy * 0.9f + 0.1f);
                        float reflect = Mathf.Clamp01(1f - Mathf.Abs((fx - 0.32f) - (fy - 0.5f) * 0.55f) * 5.5f);
                        glassCol += new Color(0.10f, 0.13f, 0.17f) * reflect * 0.55f;
                        if (litChance[cell] < (glass ? 0.26f : 0.13f))
                        {
                            glassCol = Color.Lerp(glassCol, litTint[cell], 0.62f);
                        }
                        // mullions
                        if (Mathf.Abs(fx - (x0 + x1) * 0.5f) < 0.008f || Mathf.Abs(fy - (y0 + y1) * 0.5f) < 0.007f)
                            glassCol = wall * 0.72f;
                        c = glassCol;
                    }
                    else
                    {
                        // Floor slab band and a shadow line under the sill.
                        if (fy > 0.955f) c = wall * 0.86f;
                        else if (fy > y0 - 0.035f && fy <= y0 && fx > x0 && fx < x1) c = wall * 0.62f;
                    }
                    px[y * s + x] = c;
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D MakeWaterNormal()
        {
            int s = 256;
            Texture2D t = new Texture2D(s, s, TextureFormat.RGBA32, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / s * Mathf.PI * 2f;
                    float v = (float)y / s * Mathf.PI * 2f;
                    float dx = Mathf.Cos(u * 5f) * 0.08f + Mathf.Cos(v * 3f + u * 2f) * 0.06f;
                    float dy = Mathf.Sin(v * 6f) * 0.08f + Mathf.Sin(u * 2f + v * 3f) * 0.06f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * s + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
                }
            }
            t.SetPixels(px); t.Apply();
            return t;
        }
    }
}
