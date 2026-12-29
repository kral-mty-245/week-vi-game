using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// The whole city is generated at runtime and looks shaders up with Shader.Find,
    /// so the build must be told to keep them. Without this the player renders
    /// nothing (Material ctor throws: "shader is null").
    /// </summary>
    public static class ProjectSetup
    {
        static readonly string[] RequiredShaders =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Terrain/Lit",
            "ViceCity/Sky",
            "Skybox/Procedural",
            "Sprites/Default"
        };

        [MenuItem("Vice City/Apply Project Setup")]
        public static void Apply()
        {
            EnsureAlwaysIncludedShaders();
            EnsureUrpAssets();
            EnsureSsao();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Proje ayarları uygulandı.");
        }

        public static void EnsureAlwaysIncludedShaders()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject so = new SerializedObject(gs);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null)
            {
                Debug.LogWarning("[Setup] m_AlwaysIncludedShaders bulunamadı.");
                return;
            }

            List<Object> found = new List<Object>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                Object o = arr.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null) found.Add(o);
            }

            int added = 0;
            foreach (string name in RequiredShaders)
            {
                Shader shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning("[Setup] Shader bulunamadı: " + name);
                    continue;
                }
                if (found.Contains(shader)) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
                found.Add(shader);
                added++;
            }
            so.ApplyModifiedProperties();
            Debug.Log("[Setup] Always included shaders: +" + added + " (toplam " + arr.arraySize + ")");
        }

        /// <summary>Adds URP's Screen Space Ambient Occlusion to the PC renderer (contact shadows in corners, under cars and eaves).</summary>
        static void EnsureSsao()
        {
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (data == null) return;
            foreach (var f in data.rendererFeatures)
                if (f is UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion) return;

            var ssao = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion>();
            ssao.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(ssao, data);
            string guid; long id;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out guid, out id);
            SerializedObject so = new SerializedObject(data);
            SerializedProperty feats = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            int n = feats.arraySize;
            feats.arraySize = n + 1;
            feats.GetArrayElementAtIndex(n).objectReferenceValue = ssao;
            map.arraySize = n + 1;
            map.GetArrayElementAtIndex(n).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] SSAO render feature added.");
        }

        static void EnsureUrpAssets()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            SerializedObject so = new SerializedObject(gs);
            SerializedProperty rp = so.FindProperty("m_CustomRenderPipeline");
            if (rp == null || rp.objectReferenceValue == null)
            {
                Object urp = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/PC_RPAsset.asset");
                if (urp != null && rp != null)
                {
                    rp.objectReferenceValue = urp;
                    so.ApplyModifiedProperties();
                    Debug.Log("[Setup] URP asset atandı.");
                }
            }

            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (QualitySettings.renderPipeline == null)
                {
                    Object urp = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/PC_RPAsset.asset");
                    if (urp != null) QualitySettings.renderPipeline = urp as UnityEngine.Rendering.RenderPipelineAsset;
                }
            }
            QualitySettings.SetQualityLevel(current, false);
        }
    }
}

namespace ViceCity.EditorTools
{
    /// <summary>NOMI City: imports the Blender kit, makes the materials, builds the scene and takes pictures. Batch: -executeMethod ViceCity.EditorTools.NomiBuild.All / .Shots</summary>
    public static class NomiBuild
    {
        const string Dir = "Assets/NOMI City/", Mat = Dir + "Materials/", Tex = Dir + "Textures/", Mod = Dir + "Models/", Scn = Dir + "NOMI City.unity";
        [System.Serializable] class Item { public string m = "", c = ""; public float x = 0, y = 0, z = 0, r = 0, s = 1, h = 80; public int d = 0; }
        [System.Serializable] class Plan { public Item[] items = null; }
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Vector3> mean = new Dictionary<string, Vector3>();

        public static void All() { Run(() => { Textures(); Materials(); Models(); Feature(); Scene(); }); }
        public static void Look() { Run(() => { Textures(); Materials(); }); }        // only pictures and materials changed
        public static void Insanlar() { Run(() => { Textures(); Materials(); People(); Scene(); FineColliders(); }); }
        public static void Map() { Run(() => { Textures(); Materials(); Models(); People(); Scene(); FineColliders(); }); }
        static void Run(System.Action a) { try { a(); AssetDatabase.SaveAssets(); Debug.Log("[NOMI] bitti"); if (Application.isBatchMode) EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogError("[NOMI] HATA " + e); if (Application.isBatchMode) EditorApplication.Exit(1); } }

        static void Textures()
        {
            AssetDatabase.Refresh(); AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string f in System.IO.Directory.GetFiles(Tex))
                {
                    if (!f.EndsWith(".png") && !f.EndsWith(".jpg")) continue; string n = System.IO.Path.GetFileNameWithoutExtension(f); TextureImporter ti = AssetImporter.GetAtPath(f.Replace('\\', '/')) as TextureImporter; if (ti == null || ti.userData == "nomi3") continue;
                    bool nm = n.EndsWith("_N"), data = n.EndsWith("_M") || n == "oda_D" || n == "kir" || n == "gurultu", leaf = n == "yaprak_A" || n == "palmdal_A";
                    ti.textureType = nm ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !nm && !data; ti.maxTextureSize = n == "oda_A" ? 4096 : 2048; if (n.StartsWith("oda_")) ti.npotScale = TextureImporterNPOTScale.None; ti.mipmapEnabled = n != "oda_D"; ti.anisoLevel = nm ? 8 : 12; ti.filterMode = FilterMode.Trilinear; ti.wrapMode = leaf || n.StartsWith("oda_") || n == "hasar_A" || n == "catlak_A" || n == "leke_A" || n == "yeryaprak_A" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    ti.alphaIsTransparency = n.EndsWith("_A") && !n.StartsWith("oda_") && ti.DoesSourceTextureHaveAlpha(); ti.mipMapsPreserveCoverage = leaf; ti.alphaTestReferenceValue = 0.42f; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.userData = "nomi3"; ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }
        static Texture2D T(string n) { Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + n + ".jpg"); return t != null ? t : AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + n + ".png"); }
        static Material M(string n, string shader)
        {
            Shader s = AssetDatabase.LoadAssetAtPath<Shader>(Dir + "Shaders/" + shader + ".shader"); if (s == null) throw new System.Exception("shader " + shader); Material m = AssetDatabase.LoadAssetAtPath<Material>(Mat + n + ".mat");
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, Mat + n + ".mat"); } else if (m.shader != s) m.shader = s; m.enableInstancing = true; mats[n] = m; EditorUtility.SetDirty(m); return m;
        }
        static Color G(float r, float g, float b, float a = 1f) { Color c = new Color(r, g, b, 1f).gamma; c.a = a; return c; }
        /// <summary>A surface: picture set, wanted average colour (linear, or null to keep the photograph), repeats per metre.</summary>
        static Material Y(string n, string tex, Vector3? want, float tile, float smooth = 1f, float dirt = 0.5f, float streak = 0.5f, bool rnd = false, float det = 0.6f, float nk = 1f, float coat = 0f, bool ground = false)
        {
            Material m = M(n, "Yuzey"); m.SetTexture("_A", T(tex + "_A")); m.SetTexture("_N", T(tex + "_N")); m.SetTexture("_M", T(tex + "_M")); Vector3 a; if (!mean.TryGetValue(tex, out a)) a = Vector3.one * 0.5f; Vector3 w = want ?? a; m.SetColor("_Tint", G(w.x / a.x, w.y / a.y, w.z / a.z));
            m.SetVector("_Tile", new Vector4(tile, tile)); m.SetFloat("_Smooth", smooth); m.SetFloat("_Dirt", dirt); m.SetFloat("_Streak", streak); m.SetFloat("_Rand", rnd ? 1f : 0f); m.SetFloat("_Det", det); m.SetFloat("_NK", nk); m.SetFloat("_Coat", coat); m.SetFloat("_Ground", ground ? 1f : 0f); m.SetFloat("_Mix", 0f); m.SetColor("_Emit", Color.black); return m;
        }
        /// <summary>Tileable 3D noise for the clouds: r = billows (gradient noise swollen by cells), g = fine cells.</summary>
        static Texture3D Volume()
        {
            const string at = "Assets/NOMI City/Textures/hacim.asset"; Texture3D t = AssetDatabase.LoadAssetAtPath<Texture3D>(at); if (t != null) return t; const int n = 96; float[] a = new float[n * n * n], b = new float[n * n * n]; System.Func<int, int, int, int, int, float> H = (x, y, z, per, s) => { unchecked { uint h = (uint)(((x % per + per) % per) * 374761393 + ((y % per + per) % per) * 668265263 + ((z % per + per) % per) * 1274126177 + s * 974711); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; h *= 2246822519u; h ^= h >> 13; return (h & 0xffffff) / 16777216f; } };
            System.Func<float, float, float, int, int, float> cell = (x, y, z, per, s) => { x *= per; y *= per; z *= per; int i = (int)x, j = (int)y, k = (int)z; float m = 9f; for (int c = -1; c < 2; c++) for (int d = -1; d < 2; d++) for (int e = -1; e < 2; e++) { float dx = i + c + H(i + c, j + d, k + e, per, s) - x, dy = j + d + H(i + c, j + d, k + e, per, s + 1) - y, dz = k + e + H(i + c, j + d, k + e, per, s + 2) - z; m = Mathf.Min(m, dx * dx + dy * dy + dz * dz); } return 1f - Mathf.Min(1f, Mathf.Sqrt(m)); };
            System.Func<float, float, float, int, int, float> grad = (x, y, z, per, s) => { x *= per; y *= per; z *= per; int i = (int)x, j = (int)y, k = (int)z; x -= i; y -= j; z -= k; float r = 0f; for (int c = 0; c < 8; c++) { int dx = c & 1, dy = c >> 1 & 1, dz = c >> 2; float u = H(i + dx, j + dy, k + dz, per, s) * 2f - 1f, w = H(i + dx, j + dy, k + dz, per, s + 1) * 6.2832f, q = Mathf.Sqrt(1f - u * u), fx = x - dx, fy = y - dy, fz = z - dz; System.Func<float, float> f = v => { v = 1f - Mathf.Abs(v); return v * v * v * (v * (v * 6f - 15f) + 10f); }; r += f(fx) * f(fy) * f(fz) * (fx * q * Mathf.Cos(w) + fy * q * Mathf.Sin(w) + fz * u); } return r; };
            System.Threading.Tasks.Parallel.For(0, n, k => { for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float x = i / (float)n, y = j / (float)n, z = k / (float)n; int o = (k * n + j) * n + i; float p = Mathf.Clamp01(0.5f + 0.95f * (grad(x, y, z, 4, 1) + 0.5f * grad(x, y, z, 8, 5) + 0.25f * grad(x, y, z, 16, 9))), w = cell(x, y, z, 5, 20) * 0.6f + cell(x, y, z, 10, 30) * 0.27f + cell(x, y, z, 20, 40) * 0.13f; a[o] = w + p * (1f - w); b[o] = cell(x, y, z, 6, 50) * 0.55f + cell(x, y, z, 12, 60) * 0.3f + cell(x, y, z, 24, 70) * 0.15f; } });
            // spread both evenly over 0..1 (rank), so the cover of the sky follows the weather value
            foreach (float[] q in new[] { a, b }) { float[] s = (float[])q.Clone(); System.Array.Sort(s); float lo = s[s.Length / 200], hi = s[s.Length - s.Length / 200]; for (int i = 0; i < q.Length; i++) q[i] = Mathf.Clamp01((q[i] - lo) / (hi - lo)); }
            t = new Texture3D(n, n, n, TextureFormat.RG16, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; byte[] raw = new byte[n * n * n * 2]; for (int i = 0; i < a.Length; i++) { raw[i * 2] = (byte)(a[i] * 255f); raw[i * 2 + 1] = (byte)(b[i] * 255f); } t.SetPixelData(raw, 0); t.Apply(false); AssetDatabase.CreateAsset(t, at); return t;
        }
        static void Second(Material m, string tex, Vector3? want, float tile, float amount) { m.SetTexture("_A2", T(tex + "_A")); m.SetTexture("_N2", T(tex + "_N")); m.SetTexture("_M2", T(tex + "_M")); Vector3 a = mean[tex], w = want ?? a; m.SetColor("_Tint2", G(w.x / a.x, w.y / a.y, w.z / a.z)); m.SetVector("_Tile2", new Vector4(tile, tile)); m.SetFloat("_Mix", amount); }
        static void E(string n, float r, float g, float b, float day) { Material m = Y(n, "metal", new Vector3(Mathf.Min(r, 0.8f), Mathf.Min(g, 0.8f), Mathf.Min(b, 0.8f)) * 0.7f, 1f, 1f, 0f, 0f); m.SetColor("_Emit", new Color(r, g, b)); m.SetFloat("_EmitDay", day); }
        static void L(string n, string tex, Color tint, float smooth, float grain, string normal = null) { Material m = M(n, "Leke"); m.SetTexture("_A", tex == null ? Texture2D.whiteTexture : T(tex)); m.SetColor("_Tint", tint); m.SetFloat("_Smooth", smooth); m.SetFloat("_Grain", grain); if (normal != null) m.SetTexture("_N", T(normal)); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static void Materials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/NOMI City/Materials")) AssetDatabase.CreateFolder("Assets/NOMI City", "Materials"); mats.Clear(); mean.Clear();
            foreach (System.Text.RegularExpressions.Match k in System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(Tex + "ort.json"), "\"(\\w+)\":\\s*\\[\\s*([\\d.e-]+),\\s*([\\d.e-]+),\\s*([\\d.e-]+)")) mean[k.Groups[1].Value] = V(F(k.Groups[2].Value), F(k.Groups[3].Value), F(k.Groups[4].Value));
            // walls
            Y("Tugla", "tugla", null, 0.667f, 1f, 0.6f, 0.6f); Y("Tugla2", "tugla2", null, 0.667f, 1f, 0.6f, 0.6f); Y("Tugla3", "tugla3", null, 0.667f, 1f, 0.5f, 0.6f); Y("Tas", "tas", V(.36f, .30f, .22f), 0.208f, 1f, 0.6f, 0.75f); Y("TasAcik", "tas", V(.50f, .455f, .375f), 0.208f, 1f, 0.55f, 0.7f);
            Y("Beton", "beton", V(.30f, .285f, .255f), 0.46f, 1f, 0.6f, 0.9f, true); Material x = Y("SivaBeyaz", "siva", V(.60f, .585f, .55f), 0.5f, 1f, 0.45f, 0.7f, true); Second(x, "siva2", V(.52f, .505f, .47f), 0.8f, 0.24f); x = Y("SivaKrem", "siva", V(.56f, .47f, .34f), 0.5f, 1f, 0.45f, 0.7f, true); Second(x, "siva2", V(.50f, .43f, .33f), 0.8f, 0.26f);
            Y("SivaGri", "siva", V(.27f, .27f, .265f), 0.5f, 1f, 0.4f, 0.6f, true); x = Y("SivaTurkuaz", "siva", V(.17f, .36f, .35f), 0.5f, 1f, 0.5f, 0.75f, true); Second(x, "siva2", V(.27f, .40f, .37f), 0.8f, 0.34f); x = Y("SivaKiremit", "siva", V(.44f, .20f, .12f), 0.5f, 1f, 0.5f, 0.75f, true); Second(x, "siva2", V(.44f, .30f, .22f), 0.8f, 0.32f);
            Y("Granit", "granit", V(.17f, .16f, .15f), 0.333f, 1.1f, 0.35f, 0.3f, false, 0.3f); Y("GranitKoyu", "granit", V(.055f, .055f, .058f), 0.333f, 1.25f, 0.3f, 0.2f, false, 0.3f); Y("Panel", "metal", V(.42f, .44f, .45f), 0.31f, 1.1f, 0.3f, 0.35f, true, 0.2f, 0.4f); Y("PanelKoyu", "metal", V(.045f, .05f, .055f), 0.31f, 1.2f, 0.3f, 0.3f, true, 0.2f, 0.4f);
            Y("TuglaBeyaz", "tugla3", V(.47f, .44f, .39f), 0.667f, 1f, 0.6f, 0.7f); Y("TasKoyu", "tas", V(.125f, .115f, .105f), 0.208f, 1f, 0.5f, 0.5f); Y("PanelBeyaz", "metal", V(.62f, .62f, .60f), 0.31f, 1.1f, 0.4f, 0.55f, true, 0.2f, 0.4f); foreach (KeyValuePair<string, Vector3> k in new Dictionary<string, Vector3> { { "SivaPembe", V(.52f, .27f, .22f) }, { "SivaSari", V(.56f, .40f, .16f) }, { "SivaMavi", V(.20f, .32f, .42f) }, { "SivaSomon", V(.60f, .36f, .24f) }, { "SivaNane", V(.38f, .55f, .44f) }, { "SivaLila", V(.44f, .37f, .52f) } }) { x = Y(k.Key, "siva", k.Value, 0.5f, 1f, 0.5f, 0.8f, true); Second(x, "siva2", k.Value * 1.12f, 0.8f, 0.36f); }
            Y("CatiAcik", "betonzemin", V(.30f, .29f, .27f), 0.4f, 1f, 0.8f, 0f, true, 0.6f, 1f, 0f, true); Y("CatiCakil", "toprak", V(.20f, .185f, .16f), 1.4f, 0.6f, 0.6f, 0f, true, 0.6f, 0.8f, 0f, true); x = Y("GunesPaneli", "metal", V(.012f, .02f, .055f), 1f, 1.5f, 0.3f, 0f, true, 0f, 0.3f, 0.8f); Y("BoyaDuz", "metal", V(.55f, .55f, .52f), 1f, 0.5f, 0.8f, 0f, true, 0.5f, 0.5f, 0f, true); Y("SahaMavi", "asfalt", V(.035f, .11f, .20f), 0.6f, 0.9f, 0.6f, 0f, true, 0.3f, 0.6f, 0f, true); Y("SahaKirmizi", "asfalt", V(.22f, .055f, .035f), 0.6f, 0.9f, 0.6f, 0f, true, 0.3f, 0.6f, 0f, true); Y("SahaYesil", "asfalt", V(.03f, .12f, .06f), 0.6f, 0.9f, 0.6f, 0f, true, 0.3f, 0.6f, 0f, true);
            // metal, paint, wood
            Y("Celik", "celik", null, 1f, 1f, 0.3f, 0.2f, true, 0.2f); Y("Bronz", "celik", V(.16f, .105f, .06f), 1f, 0.85f, 0.4f, 0.4f, true, 0.2f); x = Y("Bakir", "celik", V(.13f, .27f, .22f), 1f, 0.6f, 0.6f, 0.8f, true); Y("Siyah", "metal", V(.018f, .018f, .02f), 1f, 1f, 0.3f, 0.2f, true, 0.2f, 0.6f); Y("DemirKoyu", "metal", V(.025f, .028f, .028f), 1f, 0.95f, 0.4f, 0.2f, true, 0.3f, 0.8f); Y("CerceveYesil", "metal", V(.03f, .075f, .05f), 1f, 1f, 0.35f, 0.2f, true, 0.2f, 0.8f);
            foreach (KeyValuePair<string, Vector3> k in new Dictionary<string, Vector3> { { "BoyaKirmizi", V(.42f, .035f, .02f) }, { "BoyaMavi", V(.03f, .085f, .25f) }, { "BoyaYesil", V(.025f, .11f, .065f) }, { "BoyaGri", V(.26f, .28f, .27f) }, { "TrafikSari", V(.55f, .30f, .02f) }, { "TabelaYesil", V(.01f, .15f, .07f) } }) { x = Y(k.Key, "metal", k.Value, 0.8f, 1f, 0.6f, 0.3f, true, 0.3f, 0.8f); Second(x, "pasboya", null, 0.5f, k.Key.StartsWith("Boya") ? 0.20f : 0.05f); }
            Y("Pas", "pas", null, 0.45f, 1f, 0.5f, 0.3f, true); Y("Oluklu", "oluklu", V(.30f, .32f, .33f), 0.7f, 1f, 0.6f, 0.6f, false); Y("Kiremit", "kiremit", V(.40f, .165f, .085f), 0.42f, 1f, 0.5f, 0f, false, 0.4f); Y("LambriBeyaz", "lambri", V(.56f, .545f, .50f), 0.55f, 1f, 0.45f, 0.5f, false, 0.4f); Y("LambriMavi", "lambri", V(.17f, .29f, .36f), 0.55f, 1f, 0.45f, 0.5f, false, 0.4f); Y("LambriYesil", "lambri", V(.24f, .33f, .22f), 0.55f, 1f, 0.45f, 0.5f, false, 0.4f); Y("LambriKiremit", "lambri", V(.42f, .15f, .09f), 0.55f, 1f, 0.45f, 0.5f, false, 0.4f); Y("Klima", "metal", V(.46f, .46f, .43f), 0.8f, 0.7f, 0.8f, 0.9f, true); Y("KlimaKoyu", "metal", V(.03f, .03f, .03f), 1f, 0.6f, 0.5f, 0f, true); Y("Ahsap", "ahsap", V(.15f, .083f, .045f), 0.83f, 1f, 0.4f, 0.2f); Y("Saksi", "siva", V(.34f, .13f, .06f), 1f, 1f, 0.6f, 0.5f, true); Y("Cati", "cati", V(.13f, .125f, .12f), 0.333f, 1f, 0.8f, 0.3f, false, 0.6f, 1f, 0f, true);
            foreach (KeyValuePair<string, Vector3> k in new Dictionary<string, Vector3> { { "TenteKirmizi", V(.38f, .03f, .025f) }, { "TenteYesil", V(.025f, .13f, .07f) }, { "TenteLacivert", V(.02f, .045f, .14f) }, { "TenteKrem", V(.60f, .52f, .38f) }, { "TenteTuruncu", V(.55f, .19f, .03f) }, { "BayrakMavi", V(.02f, .12f, .20f) } }) Y(k.Key, "siva", k.Value, 2.2f, 0.7f, 0.5f, 0.5f, true, 0.4f);
            Vector3[] tb = { V(.02f, .02f, .024f), V(.16f, .02f, .018f), V(.015f, .06f, .045f), V(.02f, .035f, .09f), V(.12f, .07f, .035f) }; for (int i = 0; i < 5; i++) Y("Tabela" + i, i == 4 ? "ahsap" : "metal", tb[i], 0.9f, 1f, 0.3f, 0.3f, i != 4, 0.2f, 0.6f); Y("TabelaOtel", "metal", V(.13f, .018f, .02f), 0.9f, 1f, 0.3f, 0.4f, true);
            // light
            E("Isik0", 1.0f, 0.93f, 0.80f, 0.35f); E("Isik1", 1.0f, 0.66f, 0.30f, 0.35f); E("Isik2", 0.45f, 0.85f, 1.0f, 0.35f); E("Isik3", 1.0f, 0.38f, 0.36f, 0.35f); E("IsikSicak", 1.6f, 0.85f, 0.38f, 0.4f); E("IsikKirmizi", 3.5f, 0.12f, 0.06f, 1f); E("SinyalSonuk", 0.012f, 0.014f, 0.012f, 1f); E("SinyalYaya", 1.6f, 0.55f, 0.12f, 1f); E("LambaIsik", 6f, 4.1f, 2.1f, 0.02f); E("Lamba", 4f, 2.8f, 1.5f, 0.02f); E("Ekran", 0.10f, 0.22f, 0.16f, 0.5f); E("Afis", 0.10f, 0.20f, 0.26f, 0.25f);
            // glass
            Material g = M("Cam", "Cam"); g.SetColor("_Tint", new Color(.80f, .89f, .89f)); g.SetFloat("_Refl", 0.17f); g.SetTexture("_Oda", T("oda_A")); g.SetTexture("_OdaD", T("oda_D")); g.SetFloat("_Lit", 0.42f); foreach (KeyValuePair<string, Color> k in new Dictionary<string, Color> { { "CamYesil", new Color(.62f, .86f, .74f) }, { "CamBronz", new Color(.90f, .72f, .52f) }, { "CamMavi", new Color(.58f, .78f, .95f) } }) { g = M(k.Key, "Cam"); g.SetColor("_Tint", k.Value); g.SetFloat("_Refl", 0.30f); g.SetFloat("_Lit", 0.45f); } g = M("CamKorkuluk", "CamSeffaf"); g.SetColor("_Tint", new Color(.62f, .80f, .78f, .14f));
            // ground
            x = Y("Yol", "asfalt", V(.066f, .066f, .066f), 0.48f, 1f, 0.7f, 0f, true, 0.5f, 1f, 0f, true); Second(x, "asfalt2", V(.092f, .090f, .084f), 0.333f, 0.40f); Y("Yama", "asfalt", V(.034f, .034f, .036f), 1f, 1.1f, 0.4f, 0f, true, 0.6f, 1f, 0f, true); Y("Kaldirim", "kaldirim", V(.25f, .238f, .215f), 0.1667f, 1f, 0.75f, 0f, false, 0.6f, 1f, 0f, true);
            foreach (KeyValuePair<string, Vector3> k in new Dictionary<string, Vector3> { { "IcBeyaz", V(.60f, .59f, .56f) }, { "IcTavan", V(.70f, .69f, .67f) }, { "IcGri", V(.36f, .36f, .37f) }, { "IcLila", V(.40f, .31f, .50f) }, { "IcNane", V(.36f, .54f, .46f) }, { "IcMavi", V(.24f, .38f, .50f) }, { "IcKrem", V(.60f, .50f, .36f) }, { "IcSari", V(.62f, .46f, .18f) } }) Y(k.Key, "siva", k.Value, 0.35f, 1.1f, 0f, 0f, false, 0.12f, 0.18f);
            Y("IcZemin", "siva", V(.44f, .425f, .40f), 0.22f, 2.4f, 0f, 0f, false, 0.10f, 0.06f, 0f, true); Y("IcBoya", "siva", V(1f, 1f, 1f), 0.35f, 1.2f, 0f, 0f, false, 0.06f, 0.10f).SetFloat("_Pal", 1f); x = Y("Trapez", "siva", V(.44f, .46f, .47f), 0.6f, 1.6f, 0.5f, 0.5f, false, 0.2f, 1.3f); x.SetTexture("_N", T("oluklu_N")); x = Y("BetonZemin", "betonzemin", V(.19f, .182f, .165f), 0.5f, 1f, 0.8f, 0f, true, 0.6f, 1f, 0f, true); Second(x, "asfalt2", V(.09f, .09f, .085f), 0.333f, 0.35f); Y("Bordur", "granit", V(.23f, .22f, .205f), 0.333f, 0.7f, 0.8f, 0.2f, false, 0.6f, 1f, 0f, true); Y("Oluk", "betonzemin", V(.14f, .135f, .125f), 0.5f, 1f, 0.9f, 0f, true, 0.6f, 1f, 0f, true); Y("Parke", "parke", V(.115f, .105f, .094f), 0.5f, 1f, 0.6f, 0f, false, 0.4f, 1f, 0f, true); Y("GranitZemin", "granit", V(.22f, .205f, .185f), 0.333f, 1f, 0.6f, 0f, false, 0.4f, 1f, 0f, true);
            x = Y("Cim", "cim", V(.066f, .105f, .026f), 0.71f, 0.7f, 0.5f, 0f, true, 0.3f, 1.2f, 0f, false); Second(x, "toprak", null, 0.77f, 0.24f); Y("Toprak", "toprak", V(.095f, .066f, .042f), 0.77f, 1f, 0.3f, 0f, true, 0.5f, 1.2f, 0f, true); x = Y("Kabartma", "metal", V(.50f, .30f, .035f), 2f, 0.5f, 0.8f, 0f, true, 0.6f, 1f, 0f, true); Second(x, "betonzemin", null, 0.5f, 0.3f); x = Y("Dag", "cim", V(.040f, .054f, .026f), 0.09f, 0.3f, 0.8f, 0f, true, 0f); Second(x, "kaya", V(.075f, .072f, .055f), 0.05f, 0.22f); x.SetFloat("_Kiyi", 2f);
            Color white = new Color(.80f, .80f, .77f, 0.92f), yel = new Color(.86f, .60f, .10f, 0.92f); L("Boya", null, white, 0.32f, 0.62f); L("BoyaSari", null, yel, 0.32f, 0.60f); L("Zift", null, new Color(.06f, .06f, .065f, 0.9f), 0.45f, 0.4f); L("Catlak", "catlak_A", Color.white, 0.12f, 0f); L("Hasar", "hasar_A", new Color(.62f, .62f, .62f, 1f), 0.15f, 0f, "hasar_N"); L("Leke", "leke_A", new Color(1f, 1f, 1f, .62f), 0.4f, 0.25f); L("YerYaprak", "yeryaprak_A", new Color(.85f, .85f, .85f, 1f), 0.25f, 0f); L("SuDusen", null, new Color(.86f, .93f, .97f, .30f), 0.9f, 0.5f);
            // plants, rocks, water
            Y("Kabuk", "kabuk", V(.115f, .095f, .068f), 1f, 1f, 0.3f, 0.3f, false, 0.4f, 1.3f); Y("Palmiye", "palmiye", V(.25f, .21f, .165f), 0.77f, 1f, 0.3f, 0.2f, false, 0.4f, 1.2f); Y("PalmiyeYesil", "siva", V(.075f, .13f, .035f), 1f, 1.5f, 0.2f, 0f, true); mats["Kabuk"].SetFloat("_Sway", 0.34f); mats["Palmiye"].SetFloat("_Sway", 1f); mats["PalmiyeYesil"].SetFloat("_Sway", 1f); g = M("Yaprak", "Yaprak"); g.SetFloat("_Sway", 0.34f); g.SetTexture("_A", T("yaprak_A")); g.SetColor("_Tint", new Color(.74f, .68f, .70f)); g = M("PalmDal", "Yaprak"); g.SetFloat("_Sway", 1f); g.SetFloat("_Palm", 1f); g.SetTexture("_A", T("palmdal_A")); g.SetColor("_Tint", new Color(1.05f, .95f, 1f)); g.SetFloat("_Cut", 0.4f);
            foreach (string k in new[] { "kaya_a", "kaya_b" }) { x = Y(k, "kaya", V(.19f, .18f, .165f), 2.2f, 1f, 0.5f, 0.3f, true, 0.7f, 0.8f); x.SetTexture("_N", T(k + "_N")); x.SetFloat("_Rand", 0f); x.SetVector("_Tile", new Vector4(1f, 1f)); x.SetTexture("_A", T("kaya_A")); }
            x = Y("Su", "metal", V(.012f, .035f, .036f), 0.35f, 2.2f, 0f, 0f, false, 0f, 0.35f); x.SetTexture("_N", T("su_N")); g = M("Sis", "Sis"); M("Yagis", "Yagis"); M("Dolu", "Yagis").SetFloat("_Mode", 1f); M("Sicrama", "Sicrama"); M("Ucusan", "Ucusan"); M("Sel", "Sel").SetTexture("_N", T("su_N")); M("Hortum", "Hortum"); Y("Karton", "siva", V(.33f, .21f, .11f), 1f, 0.4f, 0.5f, 0f, true, 0.2f, 0.2f); Y("PlastikBeyaz", "metal", V(.66f, .66f, .63f), 0.5f, 0.4f, 0.3f, 0f, true, 0f, 0.6f); Y("PlastikMavi", "metal", V(.03f, .11f, .30f), 0.5f, 0.4f, 0.3f, 0f, true, 0f, 0.7f); Y("KumasKirmizi", "siva", V(.40f, .03f, .03f), 1f, 0.3f, 0.1f, 0f, true, 0f, 0.4f); Y("KumasSari", "siva", V(.60f, .36f, .03f), 1f, 0.3f, 0.1f, 0f, true, 0f, 0.4f); Y("PosetSiyah", "siva", V(.012f, .012f, .014f), 1f, 1.6f, 0.1f, 0f, true, 0.2f, 2.2f);
            // harbour: one paint for hundreds of colours, the sea, the beam of the light house
            x = Y("RenkOluklu", "siva", V(1f, 1f, 1f), 0.6f, 1.7f, 0.9f, 0.9f, false, 0.3f, 1.5f); x.SetTexture("_N", T("oluklu_N")); Second(x, "pas", null, 0.45f, 0.2f); x.SetFloat("_Pal", 1f); x = Y("RenkBoya", "siva", V(1f, 1f, 1f), 0.8f, 1.9f, 0.6f, 0.7f, true, 0.3f, 0.35f); Second(x, "pas", null, 0.45f, 0.2f); x.SetFloat("_Pal", 1f); x = Y("RenkMat", "siva", V(1f, 1f, 1f), 1.4f, 0.8f, 0.5f, 0.4f, true, 0.4f, 0.7f); Second(x, "siva2", V(.30f, .29f, .27f), 0.8f, 0.2f); x.SetFloat("_Pal", 1f);
            x = Y("RenkTemiz", "siva", V(1f, 1f, 1f), 0.35f, 2.3f, 0f, 0f, false, 0.04f, 0.08f); x.SetFloat("_Pal", 1f);   // shining paint of the vehicles
            x = Y("RenkBez", "siva", V(1f, 1f, 1f), 2.2f, 0.5f, 0.12f, 0f, true, 0.25f, 0.4f); x.SetFloat("_Pal", 1f); E("NeonPembe", 2.2f, 0.07f, 0.6f, 0.3f); E("NeonMavi", 0.05f, 0.5f, 2.2f, 0.3f); E("NeonSari", 2.2f, 0.85f, 0.07f, 0.3f); x = Y("RenkAg", "ag", null, 0.9f, 1f, 0.3f, 0f, true, 0.2f, 1.3f); x.SetFloat("_Pal", 1f); M("Deniz", "Deniz").SetTexture("_N", T("su_N")); x = Y("Kum", "kum", null, 0.36f, 1f, 0.25f, 0f, true, 0.5f, 1f); x.SetFloat("_Kiyi", 1f); x = Y("HavuzSu", "metal", V(.035f, .30f, .34f), 0.5f, 2.2f, 0f, 0f, false, 0f, 0.30f); x.SetTexture("_N", T("su_N")); M("Huzme", "Huzme"); Y("DenizDibi", "toprak", V(.018f, .034f, .034f), 0.3f, 0.5f, 0.3f, 0f, true);
            g = M("Gok", "Gok"); g.SetTexture("_NomiNoise", T("gurultu")); g.SetTexture("_Hacim", Volume()); g.SetTexture("_Kir", T("kir")); g.SetTexture("_Detay", T("betonzemin_N"));
            foreach (string c in new[] { "CamOn", "CamFar", "CamStop" }) { g = M(c, "CamSeffaf"); g.SetColor("_Tint", c == "CamOn" ? new Color(.02f, .03f, .03f, .62f) : c == "CamFar" ? new Color(.7f, .75f, .8f, .05f) : new Color(.5f, .01f, .01f, .35f)); }
        }
        static float F(string s) { return float.Parse(s, System.Globalization.CultureInfo.InvariantCulture); }

        static void Models()
        {
            string[] files = System.IO.Directory.GetFiles(Mod, "*.fbx", System.IO.SearchOption.AllDirectories); AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string f in files)
                {
                    ModelImporter mi = AssetImporter.GetAtPath(f.Replace('\\', '/')) as ModelImporter; if (mi == null || f.Replace('\\', '/').Contains("/Insan/") || (mi.userData == "nomi4" && (System.IO.File.GetLastWriteTimeUtc(f) <= System.IO.File.GetLastWriteTimeUtc(f + ".meta") || mi.GetExternalObjectMap().Count >= mats.Count))) continue; mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.importCameras = false; mi.importLights = false; mi.isReadable = false; mi.useFileScale = true; mi.indexFormat = ModelImporterIndexFormat.Auto;
                    foreach (KeyValuePair<string, Material> k in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), k.Key), k.Value); mi.userData = "nomi4"; mi.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        /// <summary>The fog pass, added to the PC renderer but switched off: only NomiCity wakes it.</summary>
        static void Feature()
        {
            UnityEngine.Rendering.Universal.ScriptableRendererData rd = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>("Assets/Settings/PC_Renderer.asset"); foreach (UnityEngine.Rendering.Universal.ScriptableRendererFeature f in rd.rendererFeatures) if (f != null && f.name == "NomiSis") return;
            UnityEngine.Rendering.Universal.FullScreenPassRendererFeature n = ScriptableObject.CreateInstance<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>(); n.name = "NomiSis"; n.injectionPoint = UnityEngine.Rendering.Universal.FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing; n.fetchColorBuffer = true; n.requirements = UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Depth; n.passMaterial = mats["Sis"]; n.SetActive(false); AssetDatabase.AddObjectToAsset(n, rd);
            SerializedObject so = new SerializedObject(rd); SerializedProperty fs = so.FindProperty("m_RendererFeatures"), mp = so.FindProperty("m_RendererFeatureMap"); string guid; long id; AssetDatabase.TryGetGUIDAndLocalFileIdentifier(n, out guid, out id); fs.arraySize++; fs.GetArrayElementAtIndex(fs.arraySize - 1).objectReferenceValue = n; mp.arraySize++; mp.GetArrayElementAtIndex(mp.arraySize - 1).longValue = id; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(rd); AssetDatabase.SaveAssets();
        }

        /// <summary>All people in one prefab, so Los Angeles can load them without the NOMI City scene.</summary>
        public static void InsanPaketi()
        {
            Run(() =>
            {
                GameObject R = new GameObject("Insanlar"); foreach (string f in System.IO.Directory.GetFiles(Mod + "Insan", "*.prefab")) { string n = System.IO.Path.GetFileNameWithoutExtension(f); GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/')), R.transform); g.name = n; g.SetActive(false); }
                PrefabUtility.SaveAsPrefabAsset(R, Dir + "Resources/NomiInsan/Insanlar.prefab"); Debug.Log("[NOMI] insan paketi " + R.transform.childCount); Object.DestroyImmediate(R);
            });
        }
        // ---------------------------------------------------------------- the light people of phones and smart boards, and the people who sit in cars
        /// <summary>Resources/NomiInsan/Hafif.prefab: the two simple levels of detail with a cheap material. Resources/NomiInsan/Surucu: everybody who can sit in a car, posed and painted.</summary>
        public static void Hafif()
        {
            Run(() =>
            {
                Shader sh = Shader.Find("ViceCity/InsanHafif"); if (sh == null) throw new System.Exception("InsanHafif yok"); GameObject R = new GameObject("Hafif"); Dictionary<string, GameObject> pf = new Dictionary<string, GameObject>();
                foreach (string f in System.IO.Directory.GetFiles(Mod + "Insan", "*.prefab"))
                {
                    string n = System.IO.Path.GetFileNameWithoutExtension(f), mp = Mat + "InsanHafif_" + n + ".mat"; GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/')); pf[n] = src; Material m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, mp); } m.shader = sh; m.SetTexture("_A", AssetDatabase.LoadAssetAtPath<Texture2D>(Mod + "Insan/" + n + "_A.png")); EditorUtility.SetDirty(m);
                    GameObject g = Object.Instantiate(src, R.transform); g.name = n; g.SetActive(false); LODGroup lg = g.GetComponent<LODGroup>(); Renderer[] keep = new Renderer[2]; foreach (SkinnedMeshRenderer q in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (q.name == "LOD1") keep[0] = q; else if (q.name == "LOD2") keep[1] = q; else { q.sharedMesh = null; continue; } q.sharedMaterial = m; }
                    lg.SetLODs(new[] { new LOD(0.055f, new[] { keep[0] }), new LOD(0.0076f, new[] { keep[1] }) }); lg.size = 1.9f; lg.localReferencePoint = Vector3.up * 0.9f; foreach (SkinnedMeshRenderer q in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (q != keep[0] && q != keep[1]) Object.DestroyImmediate(q.gameObject);
                }
                PrefabUtility.SaveAsPrefabAsset(R, Dir + "Resources/NomiInsan/Hafif.prefab"); Debug.Log("[NOMI] hafif insan " + R.transform.childCount); Object.DestroyImmediate(R);

                string dir = Dir + "Resources/NomiInsan/Surucu"; System.IO.Directory.CreateDirectory(dir); AssetDatabase.Refresh(); Dictionary<string, Color32[]> pics = new Dictionary<string, Color32[]>(); Dictionary<string, int> wide = new Dictionary<string, int>(); int made = 0, verts = 0;
                foreach (int id in CrewLook.Ids())
                {
                    NomiInsan.Kit k = NomiInsan.Choose(CrewLook.Make(id), "Crew"); GameObject g = Object.Instantiate(pf[k.id]); g.SetActive(true); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); SkinnedMeshRenderer sr = null; Transform[] b = new Transform[22]; foreach (Transform q in g.GetComponentsInChildren<Transform>(true)) { int x = System.Array.IndexOf(NomiInsan.Bones, q.name); if (x >= 0) b[x] = q; if (q.name == "LOD2") sr = q.GetComponent<SkinnedMeshRenderer>(); }
                    Mesh open = Object.Instantiate(sr.sharedMesh); SerializedObject so = new SerializedObject(open); so.FindProperty("m_IsReadable").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); sr.sharedMesh = open; float tall = b[5].position.y + 0.17f, size = k.want / tall * CrewLook.BodySize;
                    if (!pics.ContainsKey(k.id)) { Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(System.IO.File.ReadAllBytes(Mod + "Insan/" + k.id + "_A.png")); pics[k.id] = t.GetPixels32(); wide[k.id] = t.width; Object.DestroyImmediate(t); }
                    Color32[] px = pics[k.id]; int w = wide[k.id], h = px.Length / w; Vector2[] uv = open.uv, u2 = open.uv2; Color[] vc = open.colors; int nv = open.vertexCount; Color32[] paint = new Color32[nv]; Color32[] gloss = new Color32[nv]; bool[] hole = new bool[nv];
                    for (int i = 0; i < nv; i++)
                    {
                        Vector4 s = Vector4.zero; int cx = Mathf.Clamp((int)(uv[i].x * w), 0, w - 1), cy = Mathf.Clamp((int)(uv[i].y * h), 0, h - 1); for (int y = -3; y <= 3; y++) for (int x = -3; x <= 3; x++) { Color32 p = px[Mathf.Clamp(cy + y, 0, h - 1) * w + Mathf.Clamp(cx + x, 0, w - 1)]; s += new Vector4(p.r, p.g, p.b, p.a) / 255f; } s /= 49f;
                        Color c = new Color(s.x, s.y, s.z).linear; float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f, r = Mathf.Min(2.4f, lum / Mathf.Max(Mathf.Pow(Mathf.Abs(u2[i].x), 2.2f), 0.004f)), m = Mathf.Clamp01((s.w - 0.62f) * 2.8f), skin = Mathf.SmoothStep(0f, 1f, (vc[i].a - 0.72f) / 0.08f);
                        c = Color.Lerp(c, new Color(c.r * 0.74f, c.g * 0.67f, c.b * 0.62f), skin); if (k.ust.a > 0f) c = Color.Lerp(c, k.ust.linear * r, vc[i].r * m); if (k.alt.a > 0f) c = Color.Lerp(c, k.alt.linear * r, vc[i].g * m); if (k.sac.a > 0f) c = Color.Lerp(c, k.sac.linear * r, vc[i].b * 0.85f); c = c.gamma; c.a = 0f; paint[i] = c; gloss[i] = new Color32(0, (byte)(skin > 0.5f ? 70 : 34), 0, 235); hole[i] = s.w < 0.36f;
                    }
                    for (int p = 0; p < 4; p++)
                    {
                        Quaternion[] W = Seat(p); b[0].localPosition = new Vector3(0f, 0.111f / size, 0f); b[0].localRotation = W[0]; for (int i = 1; i < 22; i++) b[i].localRotation = Quaternion.Inverse(W[NomiInsan.Parent[i]]) * W[i];
                        Mesh o = new Mesh(); sr.BakeMesh(o); Vector3[] v = o.vertices, nr = o.normals; int[] tr = o.triangles; if (v.Length != nv) throw new System.Exception("surucu " + id + ": " + v.Length + " / " + nv); List<int> t2 = new List<int>();
                        for (int i = 0; i < tr.Length; i += 3) { int q = (hole[tr[i]] ? 1 : 0) + (hole[tr[i + 1]] ? 1 : 0) + (hole[tr[i + 2]] ? 1 : 0); if (q > 1) continue; t2.Add(tr[i]); t2.Add(tr[i + 1]); t2.Add(tr[i + 2]); if (vc[tr[i]].b > 0.5f) { t2.Add(tr[i]); t2.Add(tr[i + 2]); t2.Add(tr[i + 1]); } }
                        for (int i = 0; i < nv; i++) v[i] *= size; Mesh z = new Mesh { name = "s" + id + "_" + p }; z.SetVertices(v); z.SetNormals(nr); z.SetColors(paint); Vector4[] g4 = new Vector4[nv]; for (int i = 0; i < nv; i++) g4[i] = new Vector4(0f, gloss[i].g / 255f, 0f, 0.92f); z.SetUVs(0, g4); z.SetTriangles(t2, 0); z.RecalculateBounds(); MeshUtility.Optimize(z); MeshUtility.SetMeshCompression(z, ModelImporterMeshCompression.Medium); z.UploadMeshData(true); string ap = dir + "/" + z.name + ".asset"; AssetDatabase.DeleteAsset(ap); AssetDatabase.CreateAsset(z, ap); made++; verts += nv; Object.DestroyImmediate(o);
                        if (p == 0) Debug.Log("[NOMI] surucu " + id + " = " + k.id + ", " + nv + " nokta, ust " + z.bounds.max.y.ToString("0.00") + " on " + z.bounds.max.z.ToString("0.00"));
                    }
                    Object.DestroyImmediate(g); Object.DestroyImmediate(open);
                }
                Debug.Log("[NOMI] surucu " + made + ", ortalama " + verts / Mathf.Max(1, made) + " nokta");
            });
        }
        /// <summary>0 at the wheel, 1 beside, 2 slumped over the wheel, 3 slumped to the side (directions like NomiInsan.Pose at the wheel).</summary>
        static Quaternion[] Seat(int p)
        {
            Quaternion[] W = new Quaternion[22]; bool dead = p > 1; System.Func<float, float, float, Quaternion> E = (x, y, z) => Quaternion.Euler(x, y, z);
            if (p == 2) { W[0] = E(-8f, 0f, 0f); W[1] = E(6f, 0f, 2f); W[2] = E(18f, 0f, 5f); W[3] = E(28f, 0f, 7f); W[4] = E(42f, 5f, 9f); W[5] = E(56f, 10f, 12f); } else if (p == 3) { W[0] = E(-12f, 0f, 2f); W[1] = E(-8f, 0f, 6f); W[2] = E(-4f, 0f, 10f); W[3] = E(0f, 0f, 13f); W[4] = E(12f, 0f, 21f); W[5] = E(28f, 0f, 28f); } else { W[0] = E(-16f, 0f, 0f); W[1] = E(-15f, 0f, 0f); W[2] = E(-12f, 0f, 0f); W[3] = E(-9f, 0f, 0f); W[4] = E(-5f, 0f, 0f); W[5] = E(0f, p == 1 ? 12f : 0f, 0f); }
            for (int s = 0; s < 2; s++)
            {
                int o = s * 8; float m = s == 0 ? -1f : 1f; W[6 + o] = W[3]; if (p == 0) { W[7 + o] = E(-44f, 0f, 5f * m); W[8 + o] = E(-88f, -10f * m, 0f); W[9 + o] = E(-78f, -12f * m, 0f); } else if (dead) { W[7 + o] = E(p == 2 ? -34f : -8f, 0f, 6f * m); W[8 + o] = E(p == 2 ? -52f : -20f, 0f, 3f * m); W[9 + o] = E(p == 2 ? -30f : -10f, 0f, 0f); } else { W[7 + o] = E(-8f, 0f, 9f * m); W[8 + o] = E(-62f, -14f * m, 0f); W[9 + o] = E(-76f, -14f * m, 0f); }
                W[10 + o] = E(-80f, 6f * m, 0f); W[11 + o] = E(-36f, 4f * m, 0f); W[12 + o] = W[13 + o] = E(-22f, 4f * m, 0f);
            }
            return W;
        }
        static readonly Dictionary<string, GameObject> people = new Dictionary<string, GameObject>();
        /// <summary>People: the skeleton is rebuilt so that 'no rotation' means standing with hanging arms (see NomiInsan), three levels of detail, one material each.</summary>
        /// <summary>Only these people are made again (their .fbx and pictures changed), then the packages.</summary>
        public static void Birkac() { Run(() => { People("kaan", "e1"); }); }
        static void People(params string[] only)
        {
            string dir = Mod + "Insan/"; string[] fbx = System.IO.Directory.GetFiles(dir, "*.fbx"); if (only.Length > 0) fbx = System.Array.FindAll(fbx, f => System.Array.IndexOf(only, System.IO.Path.GetFileNameWithoutExtension(f)) >= 0); AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string f in System.IO.Directory.GetFiles(dir, "*.png")) { TextureImporter ti = AssetImporter.GetAtPath(f) as TextureImporter; if (ti == null || ti.userData == "insan3") continue; bool nm = f.EndsWith("_N.png"); ti.textureType = nm ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.sRGBTexture = !nm; ti.maxTextureSize = nm ? 512 : 2048; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4; ti.alphaIsTransparency = false; ti.mipMapsPreserveCoverage = !nm; ti.alphaTestReferenceValue = 0.36f; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.userData = "insan3"; ti.SaveAndReimport(); }
                foreach (string f in fbx) { ModelImporter mi = AssetImporter.GetAtPath(f) as ModelImporter; if (mi == null || mi.userData == "insan3") continue; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.Generic; mi.optimizeGameObjects = false; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.importBlendShapes = true; mi.importBlendShapeNormals = ModelImporterNormals.None; mi.importCameras = false; mi.importLights = false; mi.isReadable = true; mi.userData = "insan3"; mi.SaveAndReimport(); }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            foreach (string f in fbx)
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(f); Material m = M("Insan_" + n, "Insan"); m.SetTexture("_A", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_A.png")); m.SetTexture("_N", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_N.png"));
                GameObject g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(f)); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); Dictionary<string, Transform> t = new Dictionary<string, Transform>(); foreach (Transform q in g.GetComponentsInChildren<Transform>(true)) t[q.name] = q;
                string[] B = NomiInsan.Bones; int[] par = NomiInsan.Parent; Vector3[] p = new Vector3[22]; Quaternion[] r0 = new Quaternion[22]; for (int i = 0; i < 22; i++) p[i] = t[B[i]].position;
                for (int i = 0; i < 22; i++) { string s = B[i].Substring(0, B[i].Length - 2), e = B[i].Substring(B[i].Length - 2); string to = s == "upperarm" ? "lowerarm" : s == "lowerarm" ? "hand" : s == "hand" ? "handtip" : s == "thigh" ? "calf" : s == "calf" ? "foot" : null; r0[i] = to == null ? Quaternion.identity : Quaternion.FromToRotation(Vector3.down, t[to + e].position - p[i]); }
                foreach (int i in new[] { 9, 17 }) { string e = i == 9 ? "_l" : "_r"; Vector3 v = Quaternion.Inverse(r0[i]) * (t["handside" + e].position - t["handback" + e].position); float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; r0[i] *= Quaternion.Euler(0f, yaw, 0f); r0[i - 1] *= Quaternion.Euler(0f, yaw * 0.5f, 0f); if (n == "e1") Debug.Log("[NOMI] avuc " + yaw.ToString("0")); }
                GameObject o = new GameObject(n); Transform[] b = new Transform[22]; for (int i = 0; i < 22; i++) { b[i] = new GameObject(B[i]).transform; b[i].SetParent(par[i] < 0 ? o.transform : b[par[i]], false); b[i].localPosition = par[i] < 0 ? p[i] : Quaternion.Inverse(r0[par[i]]) * (p[i] - p[par[i]]); }
                string ap = dir + n + ".asset"; AssetDatabase.DeleteAsset(ap); LOD[] lods = new LOD[3]; Mesh first = null; string info = "";
                for (int L = 0; L < 3; L++)
                {
                    SkinnedMeshRenderer sr = null; foreach (SkinnedMeshRenderer q in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (q.name.EndsWith("LOD" + L)) sr = q; if (sr == null) throw new System.Exception("insan " + n + " LOD" + L); Mesh sm = sr.sharedMesh, me = Object.Instantiate(sm); me.name = n + "_" + L; Matrix4x4 mx = sr.bones[0].localToWorldMatrix * sm.bindposes[0];
                    Vector3[] v = me.vertices, nr = me.normals; Vector4[] tn = me.tangents; for (int i = 0; i < v.Length; i++) { v[i] = mx.MultiplyPoint3x4(v[i]); nr[i] = mx.MultiplyVector(nr[i]).normalized; Vector3 q = mx.MultiplyVector(tn[i]).normalized; tn[i] = new Vector4(q.x, q.y, q.z, tn[i].w); } me.vertices = v; me.normals = nr; me.tangents = tn;
                    Matrix4x4[] bp = new Matrix4x4[sr.bones.Length]; Transform[] sb = new Transform[bp.Length]; for (int i = 0; i < bp.Length; i++) { int q = System.Array.IndexOf(B, sr.bones[i].name); if (q < 0) q = sr.bones[i].name.EndsWith("_l") ? 9 : sr.bones[i].name.EndsWith("_r") ? 17 : 0; sb[i] = b[q]; bp[i] = Matrix4x4.TRS(p[q], r0[q], Vector3.one).inverse; }
                    if (me.blendShapeCount > 0)
                    {
                        int bn = me.blendShapeCount; string[] nm2 = new string[bn]; Vector3[][] dv = new Vector3[bn][]; Vector3[] dz = new Vector3[v.Length]; for (int q = 0; q < bn; q++) { nm2[q] = me.GetBlendShapeName(q); nm2[q] = nm2[q].Substring(nm2[q].LastIndexOf('.') + 1); dv[q] = new Vector3[v.Length]; me.GetBlendShapeFrameVertices(q, me.GetBlendShapeFrameCount(q) - 1, dv[q], null, null); for (int x = 0; x < v.Length; x++) dv[q][x] = mx.MultiplyVector(dv[q][x]); }
                        me.ClearBlendShapes(); if (L == 0) for (int q = 0; q < bn; q++) me.AddBlendShapeFrame(nm2[q], 100f, dv[q], null, null); if (n == "e1") Debug.Log("[NOMI] ifadeler " + string.Join(" ", nm2));
                    }
                    me.bindposes = bp; me.RecalculateBounds(); me.UploadMeshData(true); if (L == 0) { AssetDatabase.CreateAsset(me, ap); first = me; } else AssetDatabase.AddObjectToAsset(me, first); SkinnedMeshRenderer nw = new GameObject("LOD" + L).AddComponent<SkinnedMeshRenderer>(); nw.transform.SetParent(o.transform, false); nw.sharedMesh = me; nw.bones = sb; nw.rootBone = b[0]; nw.sharedMaterial = m; nw.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.1f); nw.skinnedMotionVectors = false; nw.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; nw.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    lods[L] = new LOD(L == 0 ? 0.30f : L == 1 ? 0.10f : 0.012f, new Renderer[] { nw }); info += me.vertexCount + (L < 2 ? "/" : " kose, boy " + me.bounds.max.y.ToString("0.00"));
                }
                LODGroup lg = o.AddComponent<LODGroup>(); lg.SetLODs(lods); lg.size = 1.9f; lg.localReferencePoint = Vector3.up * 0.9f; Object.DestroyImmediate(g); o.SetActive(false); people[n] = PrefabUtility.SaveAsPrefabAsset(o, dir + n + ".prefab"); Object.DestroyImmediate(o); Debug.Log("[NOMI] insan " + n + ": " + info);
            }
            AssetDatabase.SaveAssets();
        }

        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static GameObject Load(string n)
        {
            GameObject g; if (prefabs.TryGetValue(n, out g)) return g; foreach (string d in new[] { "Binalar/", "Sokak/", "Doga/", "Harita/", "Liman/", "Sahil/", "Kuzey/" }) { g = AssetDatabase.LoadAssetAtPath<GameObject>(Mod + d + n + ".fbx"); if (g != null) break; }
            if (g == null) throw new System.Exception("model yok: " + n); prefabs[n] = g; return g;
        }
        static Transform Group(Transform r, string n) { Transform t = new GameObject(n).transform; t.SetParent(r, false); return t; }

        /// <summary>One thing of a kind, ready with levels of detail and collider.</summary>
        static GameObject Prop(string n, Transform par) { GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), par); g.name = n; bool tree = n.StartsWith("agac") || n.StartsWith("palmiye") || n == "cali" || n.StartsWith("kaya"); if (tree) foreach (Transform q in g.GetComponentsInChildren<Transform>(true)) q.gameObject.layer = NomiCity.PlantLayer; Dress(g, n, false, false, false, tree); return g; }
        static void Dress(GameObject g, string n, bool lb, bool air, bool b, bool tree)
        {
                LODGroup lg = g.GetComponent<LODGroup>(); if (lg != null) { LOD[] l = lg.GetLODs(); if (n.StartsWith("tir_")) for (int q = 0; q < 2; q++) { List<Renderer> w = new List<Renderer>(l[q].renderers); foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("teker")) w.Add(r); l[q].renderers = w.ToArray(); } float[] h = lb ? new[] { n == "lb_gemi" ? 0.55f : 0.34f, 0.13f, 0.012f } : air ? new[] { 0.12f, 0.03f, 0.006f } : n.StartsWith("tir_") ? new[] { 0.20f, 0.07f, 0.012f } : n == "ls_direk" ? new[] { 0.3f, 0.1f, 0.01f } : b ? new[] { Mathf.Clamp(lg.size / 95f, 0.42f, 0.95f), Mathf.Clamp(lg.size / 270f, 0.16f, 0.5f), 0f } : tree ? new[] { 0.34f, 0.12f, 0.012f } : new[] { 0.16f, 0.05f, 0.008f }; for (int q = 0; q < l.Length; q++) l[q].screenRelativeTransitionHeight = h[Mathf.Min(q, 2)]; if (l.Length == 2) l[1].screenRelativeTransitionHeight = 0.01f; lg.SetLODs(l); lg.fadeMode = LODFadeMode.None; }
                foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool l0 = r.name.EndsWith("LOD0"), l2 = r.name.EndsWith("LOD2"); if (b && l2 || !b && n.StartsWith("kaya") && r.name.EndsWith("LOD1")) r.gameObject.AddComponent<MeshCollider>();
                }
                if (!b && !air && !n.StartsWith("kaya") && n != "menhol" && n != "ls_voleybol" && n != "ls_havlu" && n != "ls_kumkale" && n != "ls_dus") { Bounds bb = new Bounds(); bool f = true; foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true)) { if (f) bb = r.localBounds; f = false; } if (tree || n == "lamba" || n == "fener" || n == "trafik" || n == "ls_direk" || n == "ls_bayrak") { CapsuleCollider cc = g.AddComponent<CapsuleCollider>(); cc.radius = tree ? 0.24f : 0.13f; cc.height = 6f; cc.center = Vector3.up * 3f; if (n == "cali") Object.DestroyImmediate(cc); } else { Bounds w = g.GetComponentInChildren<MeshRenderer>(true).bounds; BoxCollider bc = g.AddComponent<BoxCollider>(); Vector3 lc = g.transform.InverseTransformPoint(w.center); bc.center = lc; Vector3 sz = Quaternion.Inverse(g.transform.rotation) * w.size; bc.size = new Vector3(Mathf.Abs(sz.x), w.size.y, Mathf.Abs(sz.z)) * (n == "masa" ? 0.4f : 0.9f); } }
        }

        /// <summary>Colliders of the city with triangles longer than 440 m get a finer copy (PhysX warns about them and is inexact there).</summary>
        public static void Colliders() { Run(FineColliders); }
        static void FineColliders()
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/NOMI City/NOMI City.unity", UnityEditor.SceneManagement.OpenSceneMode.Single); const string dir = "Assets/NOMI City/Carpisma"; if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/NOMI City", "Carpisma"); int n = 0;
            foreach (GameObject g in sc.GetRootGameObjects()) foreach (MeshCollider c in g.GetComponentsInChildren<MeshCollider>(true)) { if (c.sharedMesh == null) continue; Mesh f = MeshFactory.Fine(c.sharedMesh); if (f == c.sharedMesh) continue; string p = dir + "/" + c.name + ".asset"; AssetDatabase.CreateAsset(f, p); c.sharedMesh = f; n++; Debug.Log("[NOMI] ince carpisma " + c.name + " " + f.vertexCount); }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc); AssetDatabase.SaveAssets(); Debug.Log("[NOMI] carpisma " + n);
        }

        static void Scene()
        {
            UnityEngine.SceneManagement.Scene sc = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single); GameObject root = new GameObject("NOMI City"); root.transform.position = NomiCity.Offset; Transform R = root.transform;
            Transform zemin = Group(R, "Zemin"), bina = Group(R, "Binalar"), uzak = Group(R, "Uzak"), sokak = Group(R, "Sokak"), doga = Group(R, "Doga"), arac = Group(R, "Araclar"), depo = Group(R, "Depo"), liman = Group(R, "Liman"), kisiler = Group(R, "Kisiler"), kuzey = Group(R, "Kuzey"); Rails(kuzey);
            foreach (string n in new[] { "zemin", "decal", "daglar", "liman_zemin", "liman_decal", "liman_kenar", "sahil_zemin", "sahil_decal", "sahil_kenar", "sahil_kum", "deniz", "kuzey_zemin", "kuzey_decal", "kuzey_kenar", "kuzey_dag", "kuzey_carp" }) { GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), zemin); g.name = n; foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>()) { if (n != "zemin" && n != "liman_kenar" && n != "sahil_kenar") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (n == "zemin" || n == "daglar" || n == "liman_zemin" || n == "liman_kenar" || n == "sahil_zemin" || n == "sahil_kenar" || n == "sahil_kum" || n == "kuzey_zemin" || n == "kuzey_kenar" || n == "kuzey_dag" || n == "kuzey_carp") r.gameObject.AddComponent<MeshCollider>(); if (n == "kuzey_carp") r.enabled = false; } }
            Plan plan = JsonUtility.FromJson<Plan>(System.IO.File.ReadAllText(Mod + "Harita/yerlesim.json")); int k = 0; System.Random rnd = new System.Random(5);
            // small things, trees and parked cars go into a list the game reads (NomiCity.Decor); the scene only keeps one of each kind
            List<string> kinds = new List<string>(); System.IO.MemoryStream ms = new System.IO.MemoryStream(); System.IO.BinaryWriter bw = new System.IO.BinaryWriter(ms); int count = 0; HashSet<string> street = new HashSet<string> { "lamba", "fener", "trafik", "hidrant", "cop", "bank", "posta", "parkometre", "baba", "durak", "saksi", "konteyner", "masa", "bufe", "reklam", "bisiklet", "dolap", "cicek", "saat", "heykel", "havuz", "cesme", "tezgah", "pota", "oyunpark" };
            foreach (Item i in plan.items)
            {
                Vector3 p = new Vector3(-i.x, i.z, -i.y); k++;
                if (i.m.StartsWith("kisi:")) { Transform w = new GameObject("kisi_" + i.m.Substring(5)).transform; w.SetParent(kisiler, false); w.localPosition = p; w.localRotation = Quaternion.Euler(0f, -i.r, 0f); continue; }
                if (i.m.StartsWith("duvar")) { BoxCollider w = new GameObject("Sinir").AddComponent<BoxCollider>(); w.transform.SetParent(zemin, false); w.transform.localPosition = p; w.transform.localRotation = Quaternion.Euler(0f, -i.r, 0f); w.center = Vector3.up * 30f; w.size = new Vector3(i.s, i.h, 3f); w.center = Vector3.up * (i.h * 0.5f - 10f); w.gameObject.layer = 2; continue; }
                { string n0 = i.m.StartsWith("uzak:") ? i.m.Substring(5) : i.m; bool plant = n0.StartsWith("agac") || n0.StartsWith("palmiye") || n0 == "cali" || n0.StartsWith("kaya"), auto = n0.StartsWith("car:") && i.d == 0;
                  if (plant || auto || street.Contains(n0))
                  {
                      string key = auto ? n0 + ":" + i.c : n0; int kx = kinds.IndexOf(key); if (kx < 0) { kx = kinds.Count; kinds.Add(key); if (auto) { Car(n0.Substring(4), i.c, depo, Vector3.zero, 0f, 0); depo.GetChild(depo.childCount - 1).name = key; } else Prop(n0, depo).name = key; }
                      bw.Write((short)kx); bw.Write(p.x); bw.Write(p.y); bw.Write(p.z); bw.Write(auto ? 180f - i.r : -i.r); bw.Write(i.s); count++; continue;
                  } }
                if (i.m.StartsWith("kz_")) { North(i.m, kuzey, p, -i.r); continue; }
                if (i.m.StartsWith("ucar:")) { FarCar(i.m.Substring(5), i.c, uzak, p, 180f - i.r); continue; }
                if (i.m.StartsWith("car:")) { Car(i.m.Substring(4), i.c, arac, p, 180f - i.r, i.d); continue; }
                bool far = i.m.StartsWith("uzak:"); bool land = i.m.StartsWith("kara:"); string n = far || land ? i.m.Substring(5) : i.m; bool lb = n.StartsWith("lb_") || n.StartsWith("yuz_"), air = n.StartsWith("vinc_") || n.StartsWith("dnm_"), b = n.StartsWith("bina_") || lb, tree = n.StartsWith("agac") || n.StartsWith("palmiye") || n == "cali" || n.StartsWith("kaya"); Transform par = far ? uzak : lb || air || n.StartsWith("tir_") ? liman : b ? bina : tree ? doga : sokak; GameObject src = Load(n), g;
                if (far)
                {
                    MeshFilter mf = null; foreach (MeshFilter q in src.GetComponentsInChildren<MeshFilter>(true)) if (q.name.EndsWith("LOD2")) mf = q; g = new GameObject(n); g.transform.SetParent(par, false); g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (b) g.AddComponent<BoxCollider>(); if (tree) g.layer = NomiCity.PlantLayer; g.transform.localRotation = Quaternion.Euler(0f, -i.r, 0f) * mf.transform.localRotation;
                }
                else { g = (GameObject)PrefabUtility.InstantiatePrefab(src, par); g.transform.localRotation = Quaternion.Euler(0f, -i.r, 0f); }
                g.name = land ? "kara" : n; g.transform.localPosition = p; g.transform.localScale = Vector3.one * i.s; if (tree && !far) foreach (Transform q in g.GetComponentsInChildren<Transform>(true)) q.gameObject.layer = NomiCity.PlantLayer; if (far) continue;
                Dress(g, n, lb, air, b, tree);
            }
            { Transform parca = Group(R, "Parca"); foreach (string f in System.IO.Directory.GetFiles(Mod + "Kuzey", "kzm_*.fbx")) { string n = System.IO.Path.GetFileNameWithoutExtension(f); GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), parca); g.name = n; Steps(g, 0.10f, 0.006f); } parca.gameObject.SetActive(false); System.IO.Directory.CreateDirectory("Assets/NOMI City/Resources/NomiSehir"); System.IO.File.Copy(Mod + "Harita/kuzey.json", "Assets/NOMI City/Resources/NomiSehir/kuzey.json", true); }
            depo.gameObject.SetActive(false); { string dir = "Assets/NOMI City/Resources/NomiSehir"; System.IO.Directory.CreateDirectory(dir); System.IO.MemoryStream o = new System.IO.MemoryStream(); System.IO.BinaryWriter w = new System.IO.BinaryWriter(o); w.Write(kinds.Count); foreach (string q in kinds) w.Write(q); w.Write(count); w.Write(ms.ToArray()); System.IO.File.WriteAllBytes(dir + "/esya.bytes", o.ToArray()); System.IO.File.Copy(Mod + "Harita/ag.json", dir + "/ag.json", true); AssetDatabase.ImportAsset(dir + "/esya.bytes"); AssetDatabase.ImportAsset(dir + "/ag.json"); Debug.Log("[NOMI] sokak esyasi: " + count + ", cesit " + kinds.Count); }
            // the edge of the world: city on three sides, the bay to the south
            foreach (float[] q in new[] { new[] { 806f, 652f, 388f, 4f }, new[] { -816f, 651f, 372f, 4f }, new[] { 1000f, 1130f, 4f, 960f }, new[] { -1000f, 1130f, 4f, 960f }, new[] { 0f, 1610f, 2004f, 4f } }) { BoxCollider w = new GameObject("Sinir").AddComponent<BoxCollider>(); w.transform.SetParent(zemin, false); w.center = new Vector3(q[0], 30f, q[1]); w.size = new Vector3(q[2], 80f, q[3]); w.gameObject.layer = 2; }
            // sun, effects, settings carrier
            Light sun = new GameObject("Gunes").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.SetParent(R, false); sun.shadows = LightShadows.Soft; sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.4f;
            GameObject ay = GameObject.CreatePrimitive(PrimitiveType.Cube); ay.name = "Ayar"; ay.transform.SetParent(R, false); Object.DestroyImmediate(ay.GetComponent<Collider>()); ay.GetComponent<MeshRenderer>().sharedMaterials = new[] { mats["Gok"], mats["Yagis"], mats["Dolu"], mats["Sicrama"], mats["Ucusan"], mats["Sel"], mats["Hortum"] };
            Transform hp = Group(R, "Insanlar"); foreach (KeyValuePair<string, GameObject> h in people) { GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(h.Value, hp); g.name = h.Key; g.SetActive(false); }
            Transform uc = Group(R, "Ucan"); foreach (string n in new[] { "esya_kutu", "esya_sandalye", "esya_semsiye", "esya_bardak", "esya_poset", "esya_kasa", "esya_kutu2" }) { GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), uc); g.name = n; MeshRenderer mr = g.GetComponentInChildren<MeshRenderer>(true); BoxCollider bc = g.AddComponent<BoxCollider>(); Vector3 lc = g.transform.InverseTransformPoint(mr.bounds.center); bc.center = lc; bc.size = mr.bounds.size * 0.92f; g.SetActive(false); } foreach (string n in new[] { "marti", "huzme" }) { GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), liman); g.name = n; g.SetActive(false); foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } ay.GetComponent<MeshRenderer>().enabled = false; Effects(R); Openness(R);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc, Scn); Debug.Log("[NOMI] sahne: " + k + " parca");
        }

        static void Effects(Transform R)
        {
            string path = Dir + "NomiEfekt.asset"; UnityEngine.Rendering.VolumeProfile p = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path); if (p == null) { p = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            UnityEngine.Rendering.Volume v = new GameObject("Efekt").AddComponent<UnityEngine.Rendering.Volume>(); v.transform.SetParent(R, false); v.isGlobal = true; v.priority = 50f; v.sharedProfile = p;
            UnityEngine.Rendering.Universal.Tonemapping t = Fx<UnityEngine.Rendering.Universal.Tonemapping>(p); t.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES); UnityEngine.Rendering.Universal.Bloom b = Fx<UnityEngine.Rendering.Universal.Bloom>(p); b.threshold.Override(1.6f); b.intensity.Override(0.38f); b.scatter.Override(0.68f); b.highQualityFiltering.Override(true); b.tint.Override(Color.white);
            UnityEngine.Rendering.Universal.ColorAdjustments c = Fx<UnityEngine.Rendering.Universal.ColorAdjustments>(p); c.postExposure.Override(-1.4f); c.contrast.Override(2f); c.saturation.Override(4f); UnityEngine.Rendering.Universal.Vignette g = Fx<UnityEngine.Rendering.Universal.Vignette>(p); g.intensity.Override(0.20f); g.smoothness.Override(0.5f); UnityEngine.Rendering.Universal.FilmGrain f = Fx<UnityEngine.Rendering.Universal.FilmGrain>(p); f.type.Override(UnityEngine.Rendering.Universal.FilmGrainLookup.Thin1); f.intensity.Override(0.10f); Fx<UnityEngine.Rendering.Universal.ChromaticAberration>(p).intensity.Override(0.02f); UnityEngine.Rendering.Universal.SplitToning st = Fx<UnityEngine.Rendering.Universal.SplitToning>(p); st.shadows.Override(Color.grey); st.highlights.Override(Color.grey); UnityEngine.Rendering.Universal.WhiteBalance wb = Fx<UnityEngine.Rendering.Universal.WhiteBalance>(p); wb.temperature.Override(0f); wb.tint.Override(0f); c.colorFilter.Override(Color.white); EditorUtility.SetDirty(p);
        }
        static TV Fx<TV>(UnityEngine.Rendering.VolumeProfile p) where TV : UnityEngine.Rendering.VolumeComponent { TV c; if (!p.TryGet(out c)) { c = p.Add<TV>(false); c.name = typeof(TV).Name; AssetDatabase.AddObjectToAsset(c, p); } return c; }

        /// <summary>How much of the sky every place in the streets can see (3 m grid), from 40 rays each: soft, correct shade in alleys and under awnings.</summary>
        // ---- the north: houses you can walk into (shell, inside, collision) and the rails of the roller coaster
        static void Steps(GameObject g, float near, float far) { LODGroup lg = g.GetComponent<LODGroup>(); if (lg == null) return; LOD[] l = lg.GetLODs(); for (int q = 0; q < l.Length; q++) l[q].screenRelativeTransitionHeight = q == 0 ? near : far; lg.SetLODs(l); lg.fadeMode = LODFadeMode.None; }
        static void Cull(GameObject g, Renderer near, Renderer far, float dist, float end)
        {
            LODGroup lg = g.AddComponent<LODGroup>(); Bounds b = near.bounds; float size = Mathf.Max(b.size.x, b.size.y, b.size.z), h = Mathf.Clamp(size / (dist * 1.155f), 0.02f, 0.98f);
            lg.SetLODs(far == null ? new[] { new LOD(h, new[] { near }) } : new[] { new LOD(h, new[] { near }), new LOD(Mathf.Min(h * 0.5f, end), new[] { far }) }); lg.RecalculateBounds(); lg.fadeMode = LODFadeMode.None;
        }
        static void North(string n, Transform par, Vector3 p, float yaw)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load(n), par); g.name = n; g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); Steps(g, n.StartsWith("kz_stant") ? 0.10f : 0.16f, 0.004f);
            foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.EndsWith("_COL")) { r.gameObject.AddComponent<MeshCollider>(); r.enabled = false; }
                else if (r.name.Contains("_IC")) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Cull(r.gameObject, r, null, n == "kz_avm" || n == "kz_hastane" || n == "kz_terminal" ? 95f : 160f, 0f); }
            }
        }
        static void Rails(Transform par)
        {
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(Load("kz_ray"), par); g.name = "kz_ray"; Dictionary<string, Transform> t = new Dictionary<string, Transform>(); foreach (Transform q in g.transform) t[q.name] = q;
            foreach (KeyValuePair<string, Transform> k in t)
            {
                if (k.Key[0] == 'T') { Cull(k.Value.gameObject, k.Value.GetComponent<MeshRenderer>(), null, 700f, 0f); k.Value.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; continue; }
                Transform far; if (k.Key[0] != 'Y' || !t.TryGetValue("U" + k.Key.Substring(1), out far)) continue; Cull(k.Value.gameObject, k.Value.GetComponent<MeshRenderer>(), far.GetComponent<MeshRenderer>(), 170f, 0.012f);
            }
        }
        static void Openness(Transform R)
        {
            const int NX = 320, NY = 20, NZ = 320, RAYS = 30; Vector3 min = new Vector3(-640f, 0.3f, -640f), size = new Vector3(1280f, 104f, 1280f); System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); Physics.SyncTransforms(); Vector3[] dirs = new Vector3[RAYS]; for (int i = 0; i < RAYS; i++) { float y = (i + 0.5f) / RAYS, q = Mathf.Sqrt(1f - y * y), a = i * 2.399963f; dirs[i] = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); }
            Color[] px = new Color[NX * NY * NZ];
            for (int z = 0; z < NZ; z++)
            {
                int n = NX * NY; Unity.Collections.NativeArray<RaycastCommand> cmd = new Unity.Collections.NativeArray<RaycastCommand>(n * RAYS, Unity.Collections.Allocator.TempJob); Unity.Collections.NativeArray<RaycastHit> hit = new Unity.Collections.NativeArray<RaycastHit>(n * RAYS, Unity.Collections.Allocator.TempJob); QueryParameters qp = new QueryParameters(-1, false, QueryTriggerInteraction.Ignore, true);
                for (int y = 0; y < NY; y++) for (int x = 0; x < NX; x++) { Vector3 o = NomiCity.Offset + min + new Vector3((x + 0.5f) / NX * size.x, Mathf.Pow((y + 0.5f) / NY, 1f) * size.y, (z + 0.5f) / NZ * size.z); for (int i = 0; i < RAYS; i++) cmd[(y * NX + x) * RAYS + i] = new RaycastCommand(o, dirs[i], qp, 260f); }
                RaycastCommand.ScheduleBatch(cmd, hit, 256, default(Unity.Jobs.JobHandle)).Complete();
                for (int c = 0; c < n; c++) { Vector3 d = Vector3.zero; float w = 0f, tot = 0f; for (int i = 0; i < RAYS; i++) { float k = 0.35f + 0.65f * dirs[i].y; tot += k; if (hit[c * RAYS + i].distance <= 0f) { w += k; d += dirs[i] * k; } } d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.up; px[z * n + c] = new Color(d.x * 0.5f + 0.5f, d.y * 0.5f + 0.5f, d.z * 0.5f + 0.5f, w / tot); }
                cmd.Dispose(); hit.Dispose();
            }
            // places inside a house see nothing: they borrow from their neighbours so that no dark halo shows on the walls
            for (int pass = 0; pass < 2; pass++) { Color[] o = (Color[])px.Clone(); for (int z = 1; z < NZ - 1; z++) for (int y = 0; y < NY; y++) for (int x = 1; x < NX - 1; x++) { int c = (z * NY + y) * NX + x; if (o[c].a > 0.02f) continue; Color s = Color.clear; float w = 0f; foreach (int q in new[] { c - 1, c + 1, c - NX * NY, c + NX * NY }) if (o[q].a > 0.02f) { s += o[q]; w += 1f; } if (w > 0f) px[c] = s / w; } }
            Texture3D t = new Texture3D(NX, NY, NZ, TextureFormat.RGBA32, false) { name = "aciklik", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; t.SetPixels(px); t.Apply(false, false); string path = Dir + "aciklik.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(t, path);
            Material g = mats["Gok"]; g.SetTexture("_Acik", t); g.SetVector("_AcikMin", min); g.SetVector("_AcikBoy", size); EditorUtility.SetDirty(g); Debug.Log("[NOMI] aciklik " + sw.Elapsed.TotalSeconds.ToString("0") + " sn");
        }

        // ---- vehicles: our own Blender cars, saved as mesh assets with the new paint
        static readonly Dictionary<string, CarModels.Data> cars = new Dictionary<string, CarModels.Data>(); static readonly Dictionary<string, string> carFile = new Dictionary<string, string> { { "sport", "gt" } };
        static void Car(string id, string col, Transform par, Vector3 p, float yaw, int drive)
        {
            CarModels.Data d; if (!cars.TryGetValue(id, out d))
            {
                string f = carFile.ContainsKey(id) ? carFile[id] : id; TextAsset ta = Resources.Load<TextAsset>("Cars/" + f); d = (CarModels.Data)typeof(CarModels).GetMethod("Read", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { ta.bytes }); cars[id] = d; string path = Mod + "Araclar"; if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder("Assets/NOMI City/Models", "Araclar"); path += "/" + id + ".asset"; AssetDatabase.DeleteAsset(path); bool first = true;
                foreach (CarModels.Part q in d.parts) { q.mesh.name = id + "_" + q.name + "_" + q.lod; if (first) AssetDatabase.CreateAsset(q.mesh, path); else AssetDatabase.AddObjectToAsset(q.mesh, path); first = false; }
            }
            Material paint; string mn = "Araba_" + col; if (!mats.TryGetValue(mn, out paint)) { paint = M(mn, "Arac"); Color c; ColorUtility.TryParseHtmlString("#" + col, out c); paint.SetColor("_BaseColor", c); }
            Transform car = new GameObject(drive == 1 ? "*" + id : id).transform; car.SetParent(par, false); car.localPosition = p; car.localRotation = Quaternion.Euler(0f, yaw, 0f); List<Renderer>[] lod = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            foreach (CarModels.Part q in d.parts)
            {
                if (q.name == "motor") continue; Material m = q.kind == 0 || q.kind == 2 ? paint : mats[q.kind == 1 ? "CamOn" : q.kind == 3 ? "CamFar" : "CamStop"];
                if (q.name.StartsWith("teker")) { bool mid = Mathf.Abs(q.pivot.x) < 0.05f; for (int s = -1; s <= (mid ? -1 : 1); s += 2) { MeshRenderer r = Part(car, q, new Vector3(mid ? 0f : Mathf.Abs(q.pivot.x) * s, q.pivot.y, q.pivot.z), m); r.transform.localRotation = Quaternion.Euler(0f, s > 0 ? 180f : 0f, 0f); lod[Mathf.Min(q.lod, 1)].Add(r); } }
                else lod[q.lod].Add(Part(car, q, q.pivot, m));
            }
            LODGroup g = car.gameObject.AddComponent<LODGroup>(); g.SetLODs(new[] { new LOD(0.14f, lod[0].ToArray()), new LOD(0.045f, lod[1].ToArray()), new LOD(0.012f, lod[2].ToArray()) }); g.RecalculateBounds(); BoxCollider b = car.gameObject.AddComponent<BoxCollider>(); b.center = new Vector3(0f, 0.8f, 0f); b.size = new Vector3(1.85f, 1.3f, 4.5f);
        }
        /// <summary>A car in a far yard: only its smallest body mesh.</summary>
        static void FarCar(string id, string col, Transform par, Vector3 p, float yaw)
        {
            if (!cars.ContainsKey(id)) { Transform tmp = new GameObject("tmp").transform; Car(id, col, tmp, Vector3.zero, 0f, 0); Object.DestroyImmediate(tmp.gameObject); }
            Material paint; string mn = "Araba_" + col; if (!mats.TryGetValue(mn, out paint)) { paint = M(mn, "Arac"); Color c; ColorUtility.TryParseHtmlString("#" + col, out c); paint.SetColor("_BaseColor", c); }
            foreach (CarModels.Part q in cars[id].parts) if (q.lod == 2 && q.kind == 0) { GameObject g = new GameObject("ucar"); g.transform.SetParent(par, false); g.transform.localPosition = p + Quaternion.Euler(0f, yaw, 0f) * q.pivot; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); g.AddComponent<MeshFilter>().sharedMesh = q.mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = paint; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
        static MeshRenderer Part(Transform car, CarModels.Part q, Vector3 at, Material m) { GameObject g = new GameObject(q.name); g.transform.SetParent(car, false); g.transform.localPosition = at; g.AddComponent<MeshFilter>().sharedMesh = q.mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = q.kind == 0 && q.name != "direksiyon" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return r; }

        // ---- pictures: name|hour|cloud|rain|fog|x y z|yaw pitch|fov   (map coordinates: x east, y north as in harita.py)
        public static void Shots()
        {
            Run(() =>
            {
                string[] a = System.Environment.GetCommandLineArgs(); string outDir = a[System.Array.IndexOf(a, "-nomiOut") + 1]; string[] list = System.IO.File.ReadAllLines(a[System.Array.IndexOf(a, "-nomiList") + 1]);
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Scn); GameObject root = GameObject.Find("NOMI City"); UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset rp = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; float sd = rp.shadowDistance; int sr = rp.mainLightShadowmapResolution; rp.shadowDistance = 230f; rp.mainLightShadowmapResolution = 4096; float lb = QualitySettings.lodBias; QualitySettings.lodBias = 1.6f;
                NomiCity n = NomiCity.Attach(root); GameObject cg = new GameObject("Kamera"); Camera cam = cg.AddComponent<Camera>(); cam.nearClipPlane = 0.1f; cam.farClipPlane = 4000f; cam.allowHDR = true; UnityEngine.Rendering.Universal.UniversalAdditionalCameraData cd = cg.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High; cd.dithering = true; ShaderUtil.allowAsyncCompilation = false;
                RenderTexture rt = new RenderTexture(2880, 1620, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear), small = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Texture2D tx = new Texture2D(1920, 1080, TextureFormat.RGB24, false); cam.targetTexture = rt;
                GameObject sira = null; foreach (string s in list)
                {
                    string[] f = s.Split('|'); if (f.Length < 8) continue; string[] p = f[5].Split(' '), r = f[6].Split(' '); n.hour = F(f[1]); n.cloud = F(f[2]); n.rain = F(f[3]); n.fog = F(f[4]); n.fall = n.rain; WeatherType wt = f.Length > 8 && f[8].Trim() != "" ? (WeatherType)System.Enum.Parse(typeof(WeatherType), f[8].Trim()) : n.rain > 0.1f ? WeatherType.Rain : WeatherType.Clear; n.bow = f.Length > 9 ? F(f[9]) : 0f; cam.transform.position = NomiCity.Offset + new Vector3(-F(p[0]), F(p[2]), -F(p[1])); float yaw = F(r[0]) * Mathf.Deg2Rad; cam.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(yaw), Mathf.Tan(F(r[1]) * Mathf.Deg2Rad), -Mathf.Cos(yaw))); cam.fieldOfView = F(f[7]);
                    if (sira != null) Object.DestroyImmediate(sira); if (f[0].StartsWith("insan")) { Physics.SyncTransforms(); sira = NomiInsan.Row(root.transform, cam.transform, f[0].EndsWith("y") ? 1.6f : 6.5f, f[0].EndsWith("y") ? 0.62f : f[0].StartsWith("insanfilm") ? 0.95f : 0.72f, f[0].StartsWith("insanfilm") ? f[0].Substring(10) : null); }
                    cam.tag = "MainCamera"; n.Kind(wt); n.Nature(0f, true); n.Apply(); n.Decor(cam, true); n.HeightMap(cam.transform.position, 0f); n.Lamps(cam.transform.position); n.Reflect(NomiCity.Eye(cam), 63); n.Reflect(NomiCity.Eye(cam), 63); n.Measure(true); n.Apply(); for (int i = 0; i < 2; i++) { n.Decor(cam, false); cam.Render(); } Graphics.Blit(rt, small); RenderTexture.active = small; tx.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tx.Apply(); System.IO.File.WriteAllBytes(outDir + "/" + f[0] + ".png", tx.EncodeToPNG()); Debug.Log("[NOMI] resim " + f[0] + " poz " + n.Exposure.ToString("0.00") + " gunes " + n.sun.intensity.ToString("0.0") + " gok " + RenderSettings.ambientSkyColor + " yan " + RenderSettings.ambientEquatorColor);
                }
                QualitySettings.lodBias = lb; rp.shadowDistance = sd; rp.mainLightShadowmapResolution = sr; EditorUtility.ClearDirty(rp); Object.DestroyImmediate(n);
            });
        }
    }
}
