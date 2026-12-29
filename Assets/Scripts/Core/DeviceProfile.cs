using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceCity
{
    /// <summary>
    /// Graphics tiers (0 DÜŞÜK, 1 ORTA, 2 YÜKSEK, 3 ULTRA) and the automatic choice on phones.
    /// The phone is scored from its GPU family/model, RAM, CPU cores, Vulkan support and screen size;
    /// the weakest of those decides the tier. The tier then drives the URP asset (render scale, shadows,
    /// MSAA, HDR), the camera (anti-aliasing, draw distance), the frame rate and the crowd/traffic size.
    /// </summary>
    public static class DeviceProfile
    {
        public static readonly string[] Names = { "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" };

        static int detected = -1;
        static string reason = "";
        static UniversalRenderPipelineAsset runtimeAsset, originalAsset;

        /// <summary>The tier this device should run at (PC: always ULTRA).</summary>
        public static int Detected
        {
            get
            {
                if (detected < 0) detected = Detect(out reason);
                return detected;
            }
        }

        public static string Reason { get { int d = Detected; return reason; } }

        // ------------------------------------------------------------------ detection

        static int Detect(out string why)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) { why = "Tarayıcı (kısıtlı mod)"; return 0; }
            foreach (string arg in System.Environment.GetCommandLineArgs()) if (arg.StartsWith("-vcTier=")) { why = "QA"; return Mathf.Clamp(arg[8] - (char)48, 0, 3); }
            string gpu = SystemInfo.graphicsDeviceName ?? "";
            int ramMb = SystemInfo.systemMemorySize;
            int vramMb = SystemInfo.graphicsMemorySize;
            int cores = SystemInfo.processorCount;
            int mhz = SystemInfo.processorFrequency;
            bool vulkan = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan;
            int px = Mathf.Max(Screen.width, Screen.height) * Mathf.Min(Screen.width, Screen.height);

            if (GInput.Linux && !Application.isMobilePlatform)
            {
                // smart boards (Pardus, FATİH faz 2): mostly Intel graphics with little memory
                string g = gpu.ToLowerInvariant(); bool weak = g.Contains("intel") || g.Contains("llvmpipe") || g.Contains("mesa") || g.Contains("softpipe") || g.Contains("mali");
                int lt = weak || ramMb < 6000 || cores < 4 ? 0 : ramMb < 12000 ? 1 : 2;
                why = gpu + " · Linux · " + (ramMb / 1024f).ToString("0.0") + " GB RAM · " + cores + " çekirdek · " + Screen.width + "x" + Screen.height;
                return lt;
            }
            if (!GInput.Mobile)
            {
                why = gpu + " · PC";
                return 3;
            }

            int gpuTier = GpuTier(gpu);
            float ramGb = ramMb / 1024f;
            int ramCap = ramGb < 3.3f ? 0 : ramGb < 5.3f ? 1 : ramGb < 7.3f ? 2 : 3;
            int coreCap = cores < 4 ? 0 : cores < 6 ? 1 : 3;
            int apiCap = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 ? 2 : 3;   // GLES-only phones are older designs
            int shaderCap = SystemInfo.graphicsShaderLevel < 45 ? 1 : 3;
            if (gpuTier < 0) gpuTier = Mathf.Clamp(ramCap - 1, 0, 2);    // unknown GPU: be careful, go by RAM

            int tier = Mathf.Min(gpuTier, Mathf.Min(ramCap, Mathf.Min(coreCap, Mathf.Min(apiCap, shaderCap))));
            // a very slow clock (when reported) also caps it
            if (mhz > 0 && mhz < 1800) tier = Mathf.Min(tier, 1);
            tier = Mathf.Clamp(tier, 0, 3);

            why = gpu + " · " + ramGb.ToString("0.0") + " GB RAM · " + cores + " çekirdek"
                + (mhz > 0 ? " @" + mhz + " MHz" : "") + " · " + (vulkan ? "Vulkan" : SystemInfo.graphicsDeviceType.ToString())
                + " · VRAM " + vramMb + " MB · " + Screen.width + "x" + Screen.height + " (" + (px / 1000) + "K px)"
                + " → GPU " + gpuTier + ", RAM " + ramCap + ", CPU " + coreCap;
            return tier;
        }

        static int Num(string s, string pattern)
        {
            Match m = Regex.Match(s, pattern, RegexOptions.IgnoreCase);
            int n;
            return m.Success && int.TryParse(m.Groups[1].Value, out n) ? n : -1;
        }

        /// <summary>0..3 from the GPU name, -1 when the family is unknown.</summary>
        static int GpuTier(string gpu)
        {
            string g = gpu.ToLowerInvariant();

            if (g.Contains("adreno"))
            {
                int n = Num(g, @"adreno[^0-9]*([0-9]{3})");
                if (n < 0) return -1;
                if (n >= 730) return 3;                     // Snapdragon 8 Gen 1 and newer
                if (n >= 700) return 2;                     // 710 / 720 / 725
                if (n >= 640) return n >= 660 ? 3 : 2;      // 640/642/643/650 high-mid, 660 (SD 888) high
                if (n >= 616) return 1;                     // 616 / 618 / 619 / 620
                return 0;                                   // 6xx entry level, 5xx and older
            }

            if (g.Contains("immortalis")) return 3;
            if (g.Contains("xclipse")) return 3;            // Exynos 2200 and newer
            if (g.Contains("maleoon")) return 2;

            if (g.Contains("mali"))
            {
                int cores = Num(g, @"mc\s*([0-9]+)");
                int n = Num(g, @"g\s*([0-9]{2,3})");
                if (n < 0) return 0;                        // Mali-T / Mali-4xx: very old
                if (n >= 700)                               // G710 / G715 / G720 / G925 ...
                    return cores < 0 || cores >= 7 ? 3 : 2;
                if (n >= 610 && n < 700) return n >= 615 ? 2 : 1;   // G610 / G615 / G620
                if (n >= 76 && n <= 78) return cores < 0 || cores >= 10 ? 3 : 2;  // G76 / G77 / G78
                if (n == 68 || n == 72 || n == 57) return 1;
                return 0;                                   // G31 / G51 / G52 ...
            }

            if (g.Contains("powervr"))
            {
                if (g.Contains("bxm") || g.Contains("dxt")) return 1;
                return 0;
            }

            if (g.Contains("apple")) return 3;
            if (g.Contains("nvidia") || g.Contains("geforce") || g.Contains("radeon") || g.Contains("intel")) return 3;
            return -1;
        }

        // ------------------------------------------------------------------ apply

        struct Tier
        {
            public float targetHeight;    // rendered vertical resolution (phones), 0 = native
            public float shadowDistance;
            public int cascades, shadowRes, msaa, maxLights;
            public bool hdr;
            public float farClip, lodBias;
            public int fps, peds, cars;
            public AntialiasingMode aa;
            public AntialiasingQuality aaQuality;
        }

        static Tier Settings(int q, bool mobile)
        {
            Tier t = new Tier();
            if (GInput.Linux && q == 0)
            {
                SmartBoard.Table b = SmartBoard.Now;   // smart boards: their own table, and it follows the measured speed
                t.targetHeight = b.height; t.shadowDistance = 0; t.cascades = 1; t.shadowRes = 512; t.msaa = 1; t.maxLights = 0;
                t.hdr = false; t.farClip = b.far; t.lodBias = 0.3f; t.fps = 30; t.peds = b.peds; t.cars = b.cars;
                t.aa = AntialiasingMode.None; t.aaQuality = AntialiasingQuality.Low; return t;
            }
            // browser (lite mode): the phone tables, at most medium, so it runs smooth in a browser tab
            if (Application.platform == RuntimePlatform.WebGLPlayer) { mobile = true; q = Mathf.Min(q, 1); }
            if (mobile)
            {
                switch (q)
                {
                    case 0:
                        // weakest phones (e.g. GM 23): still stuttered at 600p, so lower resolution, view distance and crowd
                        t.targetHeight = 480; t.shadowDistance = 0; t.cascades = 1; t.shadowRes = 512; t.msaa = 1; t.maxLights = 0;
                        t.hdr = false; t.farClip = 850; t.lodBias = 0.4f; t.fps = 30; t.peds = 26; t.cars = 16;
                        t.aa = AntialiasingMode.None; t.aaQuality = AntialiasingQuality.Low; break;
                    case 1:
                        t.targetHeight = 720; t.shadowDistance = 40; t.cascades = 1; t.shadowRes = 1024; t.msaa = 1; t.maxLights = 2;
                        t.hdr = false; t.farClip = 1800; t.lodBias = 0.8f; t.fps = 30; t.peds = 80; t.cars = 40;
                        t.aa = AntialiasingMode.FastApproximateAntialiasing; t.aaQuality = AntialiasingQuality.Low; break;
                    case 2:
                        t.targetHeight = 900; t.shadowDistance = 70; t.cascades = 2; t.shadowRes = 1024; t.msaa = 1; t.maxLights = 4;
                        t.hdr = true; t.farClip = 2600; t.lodBias = 1f; t.fps = 45; t.peds = 110; t.cars = 55;
                        t.aa = AntialiasingMode.SubpixelMorphologicalAntiAliasing; t.aaQuality = AntialiasingQuality.Medium; break;
                    default:
                        t.targetHeight = 1080; t.shadowDistance = 110; t.cascades = 2; t.shadowRes = 2048; t.msaa = 1; t.maxLights = 4;
                        t.hdr = true; t.farClip = 3200; t.lodBias = 1.5f; t.fps = 60; t.peds = 140; t.cars = 75;
                        t.aa = AntialiasingMode.SubpixelMorphologicalAntiAliasing; t.aaQuality = AntialiasingQuality.High; break;
                }
            }
            else
            {
                switch (q)
                {
                    case 0:
                        t.targetHeight = 0; t.shadowDistance = 60; t.cascades = 1; t.shadowRes = 1024; t.msaa = 1; t.maxLights = 2;
                        t.hdr = true; t.farClip = 2000; t.lodBias = 1f;
                        t.aa = AntialiasingMode.FastApproximateAntialiasing; t.aaQuality = AntialiasingQuality.Low; break;
                    case 1:
                        t.shadowDistance = 100; t.cascades = 2; t.shadowRes = 2048; t.msaa = 1; t.maxLights = 4;
                        t.hdr = true; t.farClip = 2600; t.lodBias = 1.5f;
                        t.aa = AntialiasingMode.SubpixelMorphologicalAntiAliasing; t.aaQuality = AntialiasingQuality.Medium; break;
                    case 2:
                        t.shadowDistance = 170; t.cascades = 4; t.shadowRes = 2048; t.msaa = 1; t.maxLights = 8;
                        t.hdr = true; t.farClip = 3200; t.lodBias = 2f;
                        t.aa = AntialiasingMode.SubpixelMorphologicalAntiAliasing; t.aaQuality = AntialiasingQuality.High; break;
                    default:   // the original PC look
                        t.shadowDistance = 230; t.cascades = 4; t.shadowRes = 4096; t.msaa = 1; t.maxLights = 8;
                        t.hdr = true; t.farClip = 3200; t.lodBias = 2f;
                        t.aa = AntialiasingMode.SubpixelMorphologicalAntiAliasing; t.aaQuality = AntialiasingQuality.High; break;
                }
            }
            return t;
        }

        static int current = -1;

        /// <summary>The tier's settings with the player's detailed overrides (Grafik ayarları) on top.</summary>
        static Tier Effective(int q, bool mobile)
        {
            Tier t = Settings(q, mobile);
            bool ultra = mobile && NomiCity.Ultra;   // NOMI City with the PC materials on a phone
            if (ultra) { t.shadowDistance = Mathf.Max(t.shadowDistance, 80f); t.shadowRes = Mathf.Max(t.shadowRes, 2048); t.peds = Mathf.Min(t.peds, 45); t.cars = Mathf.Min(t.cars, 35); }
            if (GraphicsOptions.Has(GraphicsOptions.Shadows))
            {
                int s = GraphicsOptions.Int(GraphicsOptions.Shadows);
                if (s == 0) t.shadowDistance = 0;
                else
                {
                    if (t.shadowDistance <= 0) t.shadowDistance = 40;
                    t.shadowRes = s == 1 ? 512 : s == 2 ? 1024 : s == 3 ? 2048 : 4096;
                    t.cascades = s <= 2 ? 1 : s == 3 ? 2 : 4;
                }
            }
            if (GraphicsOptions.Has(GraphicsOptions.ShadowDist) && t.shadowDistance > 0) t.shadowDistance = GraphicsOptions.ShadowDist.Value;
            if (GraphicsOptions.Has(GraphicsOptions.ViewDist)) t.farClip = GraphicsOptions.ViewDist.Value;
            if (GraphicsOptions.Has(GraphicsOptions.Lod)) t.lodBias = GraphicsOptions.Lod.Value;
            if (GraphicsOptions.Has(GraphicsOptions.Hdr)) t.hdr = GraphicsOptions.Int(GraphicsOptions.Hdr) == 1;
            if (GraphicsOptions.Has(GraphicsOptions.Lights)) t.maxLights = GraphicsOptions.Int(GraphicsOptions.Lights);
            if (GraphicsOptions.Has(GraphicsOptions.Peds)) t.peds = GraphicsOptions.Int(GraphicsOptions.Peds);
            if (GraphicsOptions.Has(GraphicsOptions.Cars)) t.cars = GraphicsOptions.Int(GraphicsOptions.Cars);
            if (GraphicsOptions.Has(GraphicsOptions.Aa))
            {
                int a = GraphicsOptions.Int(GraphicsOptions.Aa);
                t.msaa = a == 5 ? 2 : a == 6 ? 4 : 1;
                t.aa = a == 1 ? AntialiasingMode.FastApproximateAntialiasing : a >= 2 && a <= 4 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
                t.aaQuality = a == 2 ? AntialiasingQuality.Low : a == 3 ? AntialiasingQuality.Medium : AntialiasingQuality.High;
            }
            if (ultra) { t.hdr = true; t.cascades = Mathf.Max(2, t.cascades); }   // its materials need both
            return t;
        }

        /// <summary>"1280×720 (%67)" — the resolution the 3D world is drawn at.</summary>
        public static string RenderResolutionText
        {
            get
            {
                float s = runtimeAsset != null ? runtimeAsset.renderScale : 1f;
                return Mathf.RoundToInt(Screen.width * s) + "×" + Mathf.RoundToInt(Screen.height * s) + " (%" + Mathf.RoundToInt(s * 100) + ")" + (Dlss.On ? "  ·  " + Dlss.Label : "");
            }
        }

        /// <summary>7.10, the graphics that tune themselves: 1 = as chosen, less = drawn smaller.</summary>
        public static float Auto = 1f; static float full = 1f;
        public static void Tune(float k) { if (Mathf.Approximately(k, Auto) || runtimeAsset == null || Dlss.On) return; Auto = k; runtimeAsset.renderScale = Mathf.Max(0.35f, full * k); }

        /// <summary>Applies a tier to the render pipeline, camera, frame rate and world density.</summary>
        public static void Apply(int q)
        {
            q = Mathf.Clamp(q, 0, 3);
            current = q;
            bool mobile = GInput.Light;
            Tier t = Effective(q, mobile);

            QualitySettings.SetQualityLevel(q == 0 ? 0 : Mathf.Min(1, QualitySettings.names.Length - 1), true);
            QualitySettings.lodBias = t.lodBias;

            // a private copy of the URP asset: changing the project asset itself would leak into the editor
            UniversalRenderPipelineAsset src = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (src == null) src = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (src != null && src != runtimeAsset && (runtimeAsset == null || src != originalAsset))
            {
                originalAsset = src;
                runtimeAsset = Object.Instantiate(src);
                runtimeAsset.name = src.name + " (runtime)";
            }
            if (runtimeAsset != null)
            {
                float scale = 1f;
                if (mobile && t.targetHeight > 0)
                {
                    float h = Mathf.Min(Screen.width, Screen.height);
                    if (h > 1) scale = Mathf.Clamp(t.targetHeight / h, GInput.Linux ? 0.3f : 0.5f, 1f);
                }
                if (GraphicsOptions.Has(GraphicsOptions.RenderScale)) scale = GraphicsOptions.RenderScale.Value;
                if (Comfort.Saver) scale = Mathf.Max(0.35f, Mathf.Min(scale, 0.62f) * HeatGuard.Scale);
                full = scale; runtimeAsset.renderScale = scale * Auto;
                runtimeAsset.shadowDistance = t.shadowDistance;
                runtimeAsset.shadowCascadeCount = t.cascades;
                runtimeAsset.mainLightShadowmapResolution = t.shadowRes;
                runtimeAsset.msaaSampleCount = t.msaa;
                runtimeAsset.supportsHDR = t.hdr;
                runtimeAsset.maxAdditionalLightsCount = t.maxLights;
                if (SmartBoard.On) SmartBoard.Pipeline(runtimeAsset);
                Dlss.Apply(runtimeAsset);
                QualitySettings.renderPipeline = runtimeAsset;
            }

            if (Comfort.Saver) Application.targetFrameRate = 30;
            else if (GraphicsOptions.Has(GraphicsOptions.Fps)) Application.targetFrameRate = GraphicsOptions.Int(GraphicsOptions.Fps);
            else if (mobile) Application.targetFrameRate = t.fps;
            else Application.targetFrameRate = 120;
            if (!mobile) QualitySettings.vSyncCount = GraphicsOptions.Has(GraphicsOptions.VSync) ? GraphicsOptions.Int(GraphicsOptions.VSync) : 1;
            QualitySettings.globalTextureMipmapLimit = GraphicsOptions.Has(GraphicsOptions.Textures) ? GraphicsOptions.Int(GraphicsOptions.Textures) : (mobile && q == 0 ? (SmartBoard.On && !NomiCity.On ? 2 : 1) : 0);
            CameraRig.FovOffset = GraphicsOptions.Has(GraphicsOptions.Fov) ? GraphicsOptions.Fov.Value - 62f : 0f;
            ApplyCamera(Camera.main);
            ApplyDensity();
            Debug.Log("[Grafik] kalite " + Names[q] + (mobile ? " (telefon, " + t.fps + " FPS)" : "")
                      + " · render ölçeği " + (runtimeAsset != null ? runtimeAsset.renderScale.ToString("0.00") : "?")
                      + " · gölge " + t.shadowDistance + " m");
        }

        /// <summary>Camera-side settings of the current tier (anti-aliasing, draw distance).</summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            Tier t = Effective(current < 0 ? GameSettings.Quality : current, GInput.Light);
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.antialiasing = t.aa;
                data.antialiasingQuality = t.aaQuality;
                data.renderShadows = t.shadowDistance > 0;
                if (GInput.Mobile && originalAsset != null && originalAsset.rendererDataList.Length > 1) { data.SetRenderer(NomiCity.Ultra ? 1 : 0); data.requiresDepthTexture = NomiCity.Ultra; }
                if (Dlss.On) data.antialiasing = AntialiasingMode.TemporalAntiAliasing;   // DLSS needs the temporal path (motion vectors, jitter)
                data.renderPostProcessing = Dlss.On || GInput.Mobile && NomiCity.Ultra ? true : GraphicsOptions.Has(GraphicsOptions.Post) ? GraphicsOptions.Int(GraphicsOptions.Post) == 1
                    : !(GInput.Light && (current < 0 ? GameSettings.Quality : current) == 0);   // no bloom/grading on the lowest tier
            }
            cam.allowHDR = t.hdr;
            cam.farClipPlane = t.farClip;
            CityGenerator.ApplyCullDistances(cam, GInput.Light, current < 0 ? GameSettings.Quality : current);
        }

        /// <summary>Phones: pedestrians and traffic follow the tier.</summary>
        public static void ApplyDensity()
        {
            if (!GInput.Light || ViceCityBootstrap.I == null) return;
            Tier t = Effective(current < 0 ? GameSettings.Quality : current, true);
            if (ViceCityBootstrap.I.Npcs != null) ViceCityBootstrap.I.Npcs.maxPedestrians = t.peds;
            if (ViceCityBootstrap.I.Traffic != null) ViceCityBootstrap.I.Traffic.maxTraffic = t.cars;
            if (SmartBoard.On && ViceCityBootstrap.I.Animals != null) { AnimalManager a = ViceCityBootstrap.I.Animals; a.maxDogs = 2; a.maxCats = 2; a.maxPigeons = 4; a.maxGulls = 3; }
        }
    }

    /// <summary>
    /// 7.5: the smart board mode (Pardus on FATİH boards: an old dual core with Intel graphics). Everything that costs time
    /// there is gone: ambient occlusion, depth and colour copies, reflections, shadows, tree sway and thousands of single
    /// boxes (they are merged into big pieces that are switched off when far). Then the game measures itself while it runs
    /// and lowers or raises resolution, view distance and crowd until it runs at a steady 30 FPS.
    /// </summary>
    public class SmartBoard : MonoBehaviour
    {
        public struct Table { public float height, far; public int peds, cars; }
        static readonly Table[] tables =
        {
            new Table { height = 720, far = 520, peds = 16, cars = 11 }, new Table { height = 600, far = 450, peds = 13, cars = 9 },
            new Table { height = 504, far = 380, peds = 10, cars = 7 }, new Table { height = 432, far = 310, peds = 8, cars = 6 },
            new Table { height = 360, far = 250, peds = 6, cars = 4 }, new Table { height = 300, far = 190, peds = 4, cars = 3 }
        };
        const string LevelKey = "wk_board_level";
        static int level = -1, on = -1; static float burn = -1f;
        public static SmartBoard I;

        /// <summary>Linux at the lowest tier. Fixed at the start of the game (materials and city are built for it).</summary>
        public static bool On
        {
            get
            {
                if (on < 0)
                {
                    if (Real && PlayerPrefs.GetInt("wk_board_v1", 0) == 0) { PlayerPrefs.SetInt("wk_board_v1", 1); GameSettings.QualityChoice = -1; }   // older versions may have left a higher quality on the stick
                    on = GInput.Linux && GameSettings.Quality == 0 ? 1 : 0;
                }
                return on == 1;
            }
        }
        public static int Level { get { if (level < 0) level = Mathf.Clamp(Real ? PlayerPrefs.GetInt(LevelKey, 2) : 2, 0, tables.Length - 1); return level; } }
        public static Table Now { get { return tables[Level]; } }
        /// <summary>The fog hides the edge of the shorter view.</summary>
        public static float Fog { get { return 1.6f / Now.far; } }

        static bool Real { get { return Application.platform == RuntimePlatform.LinuxPlayer; } }   // -vcLinux on the owner's PC must not touch his settings
        static Shader cheap; static bool looked;
        public static Shader Cheap { get { if (!looked) { looked = true; cheap = Resources.Load<Shader>("Fx/Tahta"); if (cheap == null || !cheap.isSupported) { Debug.LogWarning("[Tahta] hafif shader yok"); cheap = null; } } return cheap; } }

        public static void Pipeline(UniversalRenderPipelineAsset a)
        {
            a.supportsCameraDepthTexture = false; a.supportsCameraOpaqueTexture = false;
            foreach (ScriptableRendererData d in a.rendererDataList) if (d != null) foreach (ScriptableRendererFeature f in d.rendererFeatures) if (f != null && f.isActive) f.SetActive(false);
        }

        /// <summary>Imported models and effects still carry URP/Lit: switch them to the cheap shader too.</summary>
        public static int Lighten()
        {
            if (!On || Cheap == null) return 0; int n = 0;
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) if (m.shader != null && (m.shader.name == "Universal Render Pipeline/Lit" || m.shader.name == "Universal Render Pipeline/Simple Lit")) { int q = m.renderQueue; m.shader = Cheap; m.renderQueue = q; n++; }
            return n;
        }

        // ---------------------------------------------------------------- NOMI City: 3000 draw calls a frame became a few hundred
        class Tile { public Vector3 c; public float half; public bool small; public readonly List<Renderer> near = new List<Renderer>(), far = new List<Renderer>(), both = new List<Renderer>(); public int now = -1; }
        class Pile { public Material m; public int layer; public Tile tile; public bool far; public readonly List<CombineInstance> l = new List<CombineInstance>(); }
        static readonly List<Tile> tiles = new List<Tile>(); static int tileAt;

        /// <summary>Houses, street furniture and ground of NOMI City: one mesh per material and square. Every square has a middle picture for close by and a simple one for far away.</summary>
        public static IEnumerator MergeNomi(Transform city)
        {
            tiles.Clear(); if (!On || city == null) yield break; float t0 = Time.realtimeSinceStartup; Dictionary<string, Tile> at7 = new Dictionary<string, Tile>(); Dictionary<string, Pile> piles = new Dictionary<string, Pile>(); int took = 0, left = 0; float turn0 = t0;
            Transform home = new GameObject("TahtaSehir").transform; home.SetParent(city, false); home.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Dictionary<Mesh, Mesh[]> parts7 = new Dictionary<Mesh, Mesh[]>();   // every material of a house as its own small mesh (joining copies all points of a mesh, also the unused ones)
            System.Func<Mesh, Mesh[]> split = m =>
            {
                Mesh[] o; if (parts7.TryGetValue(m, out o)) return o; o = parts7[m] = new Mesh[m.subMeshCount]; Vector3[] v = m.vertices, n = m.normals; Vector2[][] uv = { m.uv, m.uv2, m.uv3 }; int[] map = new int[v.Length];
                for (int i = 0; i < o.Length; i++)
                {
                    if (m.GetTopology(i) != MeshTopology.Triangles) continue; int[] t = m.GetTriangles(i); if (t.Length == 0) continue; for (int j = 0; j < map.Length; j++) map[j] = -1; List<int> use = new List<int>(); for (int j = 0; j < t.Length; j++) { int q = t[j]; if (map[q] < 0) { map[q] = use.Count; use.Add(q); } t[j] = map[q]; }
                    Mesh x = new Mesh { indexFormat = use.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; Vector3[] a = new Vector3[use.Count]; for (int j = 0; j < a.Length; j++) a[j] = v[use[j]]; x.vertices = a; a = new Vector3[use.Count]; for (int j = 0; j < a.Length; j++) a[j] = n.Length > 0 ? n[use[j]] : Vector3.up; x.normals = a;
                    for (int c = 0; c < 3; c++) { Vector2[] b = new Vector2[use.Count]; if (uv[c] != null && uv[c].Length > 0) for (int j = 0; j < b.Length; j++) b[j] = uv[c][use[j]]; if (c == 0) x.uv = b; else if (c == 1) x.uv2 = b; else x.uv3 = b; } x.triangles = t; o[i] = x;
                }
                return o;
            };
            System.Action<Renderer, Tile, bool> put = (r, tile, far) =>
            {
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh; Material[] ms = r.sharedMaterials; Matrix4x4 w = r.transform.localToWorldMatrix; Mesh[] cut = split(m);
                for (int i = 0; i < m.subMeshCount && i < ms.Length; i++)
                {
                    if (ms[i] == null || cut[i] == null) continue; string key = tile.GetHashCode() + "|" + ms[i].GetEntityId() + "|" + r.gameObject.layer + (far ? "f" : "n"); Pile p; if (!piles.TryGetValue(key, out p)) piles[key] = p = new Pile { m = ms[i], layer = r.gameObject.layer, tile = tile, far = far };
                    p.l.Add(new CombineInstance { mesh = cut[i], transform = w });
                }
            };
            System.Func<Renderer, bool> fit = r => { MeshFilter f = r != null ? r.GetComponent<MeshFilter>() : null; return f != null && f.sharedMesh != null && f.sharedMesh.isReadable && r.enabled && r is MeshRenderer; };
            System.Func<Bounds, Tile> tileOf = b => { bool small = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) < 9f; float cell = small ? 80f : 120f; int x = Mathf.FloorToInt(b.center.x / cell), z = Mathf.FloorToInt(b.center.z / cell); string key = (small ? "s" : "b") + x + "," + z; Tile t; if (!at7.TryGetValue(key, out t)) { at7[key] = t = new Tile { c = new Vector3((x + 0.5f) * cell, 0f, (z + 0.5f) * cell), half = cell * 0.5f, small = small }; tiles.Add(t); } return t; };
            foreach (string part in new[] { "Binalar", "Sokak", "Zemin" })
            {
                Transform g = city.Find(part); if (g == null) continue; List<Transform> kids = new List<Transform>(); foreach (Transform t in g) kids.Add(t);
                foreach (Transform t in kids)
                {
                    if (Time.realtimeSinceStartup - turn0 > 0.25f) { yield return null; turn0 = Time.realtimeSinceStartup; } if (t == null || !t.gameObject.activeSelf || t.GetComponentInChildren<MonoBehaviour>(true) != null || t.GetComponentInChildren<Animator>(true) != null || t.GetComponentInChildren<Rigidbody>(true) != null) { left++; continue; }
                    HashSet<Renderer> done = new HashSet<Renderer>();
                    foreach (LODGroup x in t.GetComponentsInChildren<LODGroup>())
                    {
                        LOD[] l = x.GetLODs(); bool ok = l.Length > 0; foreach (LOD q in l) foreach (Renderer r in q.renderers) if (!fit(r)) ok = false; foreach (LOD q in l) foreach (Renderer r in q.renderers) if (r != null) done.Add(r); if (!ok) { left++; continue; }
                        LOD low = l[l.Length - 1], mid = l[Mathf.Min(1, l.Length - 1)]; if (low.renderers.Length == 0) { left++; continue; } Tile tile = tileOf(low.renderers[0].bounds); took++; Renderer[] finest = l[0].renderers;
                        if (tile.small) { foreach (Renderer r in mid.renderers) put(r, tile, false); foreach (LOD q in l) foreach (Renderer r in q.renderers) r.enabled = false; Object.Destroy(x); }
                        else
                        {
                            // a house: joined and simple from far away, itself (middle picture) when the player stands next to it
                            foreach (Renderer r in low.renderers) put(r, tile, true); foreach (LOD q in l) foreach (Renderer r in q.renderers) { r.enabled = false; if (l.Length < 3 || q.renderers != finest) tile.near.Add(r); }
                            if (l.Length > 2) { LOD[] rest = new LOD[l.Length - 1]; for (int i = 1; i < l.Length; i++) rest[i - 1] = l[i]; rest[0].screenRelativeTransitionHeight *= 0.3f; x.SetLODs(rest); }
                        }
                        if (l.Length > 2) foreach (Renderer r in finest) { MeshFilter f = r.GetComponent<MeshFilter>(); Object.Destroy(r); Object.Destroy(f); }   // the finest pictures are never shown here: give their memory back
                    }
                    foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>()) { if (done.Contains(r)) continue; if (!fit(r)) { left++; continue; } Tile tile = tileOf(r.bounds); put(r, tile, false); r.enabled = false; took++; }
                }
            }
            long verts = 0, vFar = 0, vSmall = 0; float turn = Time.realtimeSinceStartup;
            foreach (Pile p in piles.Values)
            {
                if (Time.realtimeSinceStartup - turn > 0.25f) { yield return null; turn = Time.realtimeSinceStartup; } Mesh m = new Mesh { name = p.far ? "TahtaUzak" : p.tile.small ? "TahtaKucuk" : "TahtaZemin", indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(p.l.ToArray(), true, true); verts += m.vertexCount; m.UploadMeshData(true);
                GameObject g = new GameObject("Kare"); g.layer = p.layer; g.transform.SetParent(home, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = p.m; Plain(r); r.enabled = false; (p.far ? p.tile.far : p.tile.both).Add(r); if (p.far) vFar += m.vertexCount; else if (p.tile.small) vSmall += m.vertexCount;
            }
            foreach (Mesh[] o in parts7.Values) foreach (Mesh x in o) if (x != null) Object.Destroy(x); parts7.Clear(); all = false;
            yield return null; yield return Resources.UnloadUnusedAssets(); Debug.Log("[Tahta] NOMI birlesti: " + took + " parca -> " + piles.Count + " (" + tiles.Count + " kare), kalan " + left + ", " + verts / 1000 + "K nokta (uzak " + vFar / 1000 + "K, kucuk " + vSmall / 1000 + "K), " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
        }
        static void ShowTile(Tile t, int s) { if (t.now == s) return; t.now = s; foreach (Renderer r in t.both) if (r != null) r.enabled = s > 0; foreach (Renderer r in t.near) if (r != null) r.enabled = s == 1; foreach (Renderer r in t.far) if (r != null) r.enabled = s == 2; }
        static void Tiles(Vector3 eye, float far, int n)
        {
            for (; n > 0; n--)
            {
                tileAt = tileAt + 1 < tiles.Count ? tileAt + 1 : 0; Tile t = tiles[tileAt]; float dx = Mathf.Max(0f, Mathf.Abs(eye.x - t.c.x) - t.half), dz = Mathf.Max(0f, Mathf.Abs(eye.z - t.c.z) - t.half), d = Mathf.Sqrt(dx * dx + dz * dz + Mathf.Max(0f, eye.y - 40f) * Mathf.Max(0f, eye.y - 40f));
                if (t.small) ShowTile(t, d < Mathf.Min(85f, far * 0.24f) ? 1 : 0); else ShowTile(t, d > far ? 0 : d < (t.now == 1 ? 30f : 22f) ? 1 : 2);
            }
        }

        // ---------------------------------------------------------------- people, cars and rooms far away are not drawn (the engine's own test, no script)
        public static void Cull(GameObject g, float reach)
        {
            if (!On || g == null || g.GetComponentInChildren<LODGroup>(true) != null) return; Renderer[] rs = g.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return;
            LODGroup l = g.AddComponent<LODGroup>(); l.SetLODs(new[] { new LOD(0.5f, rs) }); l.RecalculateBounds(); float size = l.size * Mathf.Max(g.transform.lossyScale.x, g.transform.lossyScale.y); l.SetLODs(new[] { new LOD(Mathf.Clamp(size * 0.3f / (2f * reach * 0.577f), 0.0005f, 0.9f), rs) });
        }

        // ---------------------------------------------------------------- box cars: one mesh per paint instead of about 25 boxes
        static readonly Dictionary<string, Mesh> carMesh = new Dictionary<string, Mesh>();
        public static void MergeCar(Transform lean, string id)
        {
            if (!On || lean == null) return; Dictionary<Material, List<MeshFilter>> by = new Dictionary<Material, List<MeshFilter>>();
            foreach (MeshRenderer r in lean.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter f = r.GetComponent<MeshFilter>(); if (!r.enabled || r.name.StartsWith("Siren") || r.transform.parent != lean || r.transform.childCount > 0 || r.sharedMaterials.Length != 1 || r.sharedMaterial == null || f == null || f.sharedMesh == null || !f.sharedMesh.isReadable || f.sharedMesh.subMeshCount != 1 || r.GetComponent<MonoBehaviour>() != null || r.GetComponent<Collider>() != null) continue;
                List<MeshFilter> l; if (!by.TryGetValue(r.sharedMaterial, out l)) by[r.sharedMaterial] = l = new List<MeshFilter>(); l.Add(f);
            }
            foreach (KeyValuePair<Material, List<MeshFilter>> k in by)
            {
                if (k.Value.Count < 2) continue; string key = id + "|" + k.Value.Count; foreach (MeshFilter f in k.Value) key += "|" + f.name; Mesh m;
                if (!carMesh.TryGetValue(key, out m) || m == null)
                {
                    CombineInstance[] c = new CombineInstance[k.Value.Count]; for (int i = 0; i < c.Length; i++) { Transform t = k.Value[i].transform; c[i] = new CombineInstance { mesh = k.Value[i].sharedMesh, transform = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) }; }
                    m = new Mesh { name = "BoardCar" }; m.CombineMeshes(c, true, true); m.UploadMeshData(false); carMesh[key] = m;
                }
                string n = k.Value[0].name; foreach (MeshFilter f in k.Value) if (f.name == "Body" || f.name == "Hull" || f.name == "Frame") n = f.name;   // repainting looks the parts up by name
                GameObject g = new GameObject(n); g.layer = k.Value[0].gameObject.layer; g.transform.SetParent(lean, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = k.Key; Plain(q); foreach (MeshFilter f in k.Value) Object.DestroyImmediate(f.gameObject);
            }
        }

        // ---------------------------------------------------------------- the merged city
        class Chunk { public Renderer r; public Vector3 c; public float reach, size; }
        static readonly List<Chunk> chunks = new List<Chunk>(); static int at; static bool all = true;
        class Bin { public Material m; public int layer; public ShadowCastingMode cast; public bool take; public float size; public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); }
        class Src { public Vector3[] v, n; public Vector2[] uv; public int[][] t; }

        /// <summary>Everything still under root that no script moves becomes a few big meshes per material and square.</summary>
        public static IEnumerator Merge(Transform root, bool board = true)
        {
            float t0 = Time.realtimeSinceStartup; Dictionary<string, Bin> bins = new Dictionary<string, Bin>(); Dictionary<Mesh, Src> srcs = new Dictionary<Mesh, Src>(); Dictionary<Transform, bool> still = new Dictionary<Transform, bool>();
            if (board) foreach (Sway s in root.GetComponentsInChildren<Sway>(true)) DestroyImmediate(s);
            Shader city = Shader.Find("ViceCity/Yuzey"); Dictionary<Material, bool> fits = new Dictionary<Material, bool>();
            Transform home = new GameObject("BoardMesh").transform; home.SetParent(root, false); int took = 0, left = 0, k = 0; MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(false);
            foreach (MeshRenderer r in rs)
            {
                if (++k % 1500 == 0) yield return null;
                if (r == null || !r.enabled || r.isPartOfStaticBatch || r.HasPropertyBlock() || !Still(r.transform, root, still)) { left++; continue; }
                MeshFilter f = r.GetComponent<MeshFilter>(); Mesh mesh = f != null ? f.sharedMesh : null; Material[] ms = r.sharedMaterials;
                if (mesh == null || !mesh.isReadable || ms.Length == 0 || r.GetComponent<TextMesh>() != null) { left++; continue; }
                Src src; if (!srcs.TryGetValue(mesh, out src)) { src = new Src { v = mesh.vertices, n = mesh.normals, uv = mesh.uv, t = new int[mesh.subMeshCount][] }; for (int i = 0; i < src.t.Length; i++) src.t[i] = mesh.GetTopology(i) == MeshTopology.Triangles ? mesh.GetTriangles(i) : null; srcs[mesh] = src; }
                if (src.n.Length != src.v.Length) { left++; continue; }
                bool ok = true; foreach (Material m in ms) { if (m == null) { ok = false; break; } bool fit; if (!fits.TryGetValue(m, out fit)) fits[m] = fit = m.shader == MaterialLibrary.UnlitShader || (board ? m.shader == Cheap : m.renderQueue < 2900 && (m.shader == city || m.shader == MaterialLibrary.LitShader && !m.IsKeywordEnabled("_NORMALMAP"))); if (!fit) { ok = false; break; } } if (!ok) { left++; continue; }   // vertex colours and own shaders stay as they are
                Bounds b = r.bounds; float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), cell = (size < 7f ? 48f : size < 28f ? 96f : 190f) * (board ? 1f : 1.5f); int cls = size < 7f ? 0 : size < 28f ? 1 : 2;
                Matrix4x4 w = r.transform.localToWorldMatrix, wn = w.inverse.transpose; bool flip = w.determinant < 0f;
                for (int sm = 0; sm < src.t.Length && sm < ms.Length; sm++)
                {
                    int[] st = src.t[sm]; if (st == null || st.Length == 0) continue;
                    string key = ms[sm].GetEntityId() + "|" + r.gameObject.layer + "|" + cls + (board ? "|" : "|" + (int)r.shadowCastingMode + (r.receiveShadows ? "a" : "b")) + Mathf.FloorToInt(b.center.x / cell) + "|" + Mathf.FloorToInt(b.center.z / cell);
                    Bin bin; if (!bins.TryGetValue(key, out bin)) bins[key] = bin = new Bin { m = ms[sm], layer = r.gameObject.layer, size = cls, cast = r.shadowCastingMode, take = r.receiveShadows };
                    int o = bin.v.Count;
                    if (src.t.Length == 1 || st.Length > src.v.Length) { for (int i = 0; i < src.v.Length; i++) { bin.v.Add(w.MultiplyPoint3x4(src.v[i])); bin.n.Add(wn.MultiplyVector(src.n[i]).normalized); bin.uv.Add(src.uv.Length > i ? src.uv[i] : Vector2.zero); } for (int i = 0; i < st.Length; i += 3) { bin.t.Add(o + st[i]); bin.t.Add(o + st[flip ? i + 2 : i + 1]); bin.t.Add(o + st[flip ? i + 1 : i + 2]); } }
                    else for (int i = 0; i < st.Length; i += 3) for (int c = 0; c < 3; c++) { int id = st[i + (flip && c > 0 ? 3 - c : c)]; bin.t.Add(bin.v.Count); bin.v.Add(w.MultiplyPoint3x4(src.v[id])); bin.n.Add(wn.MultiplyVector(src.n[id]).normalized); bin.uv.Add(src.uv.Length > id ? src.uv[id] : Vector2.zero); }
                }
                r.enabled = false; took++;
            }
            long verts = 0; k = 0;
            foreach (Bin b in bins.Values)
            {
                if (++k % 150 == 0) yield return null; verts += b.v.Count;
                Mesh m = new Mesh { name = "Board", indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv); m.SetTriangles(b.t, 0); m.UploadMeshData(true);
                GameObject g = new GameObject("BoardMesh"); g.layer = b.layer; g.transform.SetParent(home, true); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = b.m; if (board) { Plain(r); Track(r, b.size); } else { r.shadowCastingMode = b.cast; r.receiveShadows = b.take; r.lightProbeUsage = LightProbeUsage.Off; }
            }
            Debug.Log((board ? "[Tahta]" : "[City]") + " birlesti: " + took + " parca -> " + bins.Count + ", kalan " + left + ", " + (verts / 1000) + "K nokta, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
        }
        static bool Still(Transform t, Transform root, Dictionary<Transform, bool> seen)
        {
            if (t == null || t == root) return true; bool s; if (seen.TryGetValue(t, out s)) return s;
            s = t.name != "DoorHinge" && t.name != "ShopBay" && t.GetComponent<Rigidbody>() == null && t.GetComponent<Animator>() == null && t.GetComponent<LODGroup>() == null && t.GetComponent<MonoBehaviour>() == null && Still(t.parent, root, seen); seen[t] = s; return s;
        }
        public static void Plain(Renderer r) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
        /// <summary>size 0 small things, 1 middle, 2 houses and ground: how far away a piece is still drawn.</summary>
        static void Track(Renderer r, float size) { chunks.Add(new Chunk { r = r, c = r.bounds.center, reach = new Vector2(r.bounds.extents.x, r.bounds.extents.z).magnitude, size = size }); }
        /// <summary>The map picture needs the whole city.</summary>
        public static void ShowAll(bool v) { all = v; if (v) foreach (Tile t in tiles) ShowTile(t, t.small ? 0 : 2); if (v) foreach (Chunk c in chunks) if (c.r != null) c.r.enabled = true; }

        // ---------------------------------------------------------------- measuring and adjusting
        float sum, slow, calm, saveAt, hold, roomAt = 3f; Transform rooms; int frames, steps; int[] tried = new int[tables.Length]; Camera cam;
        public static void Begin(GameObject host)
        {
            if (!On || I != null) return; I = host.AddComponent<SmartBoard>(); Time.maximumDeltaTime = 0.1f; Physics.defaultSolverIterations = 4; QualitySettings.skinWeights = SkinWeights.TwoBones; QualitySettings.realtimeReflectionProbes = false; QualitySettings.softParticles = false; QualitySettings.billboardsFaceCameraPosition = false;
            AudioConfiguration ac = AudioSettings.GetConfiguration(); if (ac.numRealVoices > 14) QualitySettings.asyncUploadTimeSlice = 1;
            foreach (string s in System.Environment.GetCommandLineArgs()) if (s.StartsWith("-vcYavas=")) burn = float.Parse(s.Substring(9), System.Globalization.CultureInfo.InvariantCulture);
            Debug.Log("[Tahta] acik, seviye " + Level + " | " + DeviceProfile.Reason + " | " + SystemInfo.graphicsDeviceVersion + " | " + SystemInfo.processorType + " | " + SystemInfo.operatingSystem);
        }
        void Set(int l)
        {
            l = Mathf.Clamp(l, 0, tables.Length - 1); if (l == level) return; level = l; tried[l]++; steps++; if (Real) PlayerPrefs.SetInt(LevelKey, l); DeviceProfile.Apply(GameSettings.Quality);
            Debug.Log("[Tahta] seviye " + l + " (" + Now.height + "p, " + Now.far + " m, " + Now.peds + " kisi, " + Now.cars + " araba)");
        }
        void Update()
        {
            if (burn > 0f) { float e = Time.realtimeSinceStartup + burn * (0.25f + 0.75f * (tables.Length - Level) / tables.Length) / 1000f; while (Time.realtimeSinceStartup < e) { } }   // QA: a slow machine
            if (cam == null) cam = Camera.main; if (cam == null) return; Vector3 eye = cam.transform.position; float far = Now.far;
            if (!all && tiles.Count > 0 && NomiCity.On) Tiles(eye, far, tiles.Count / 10 + 1);
            if ((roomAt -= Time.unscaledDeltaTime) < 0f) { roomAt = 2f; if (rooms == null) { GameObject o = GameObject.Find("Interiors"); rooms = o != null ? o.transform : null; } if (rooms != null) foreach (Transform t in rooms) if (t.name.StartsWith("WalkIn_") && t.gameObject.activeInHierarchy) Cull(t.gameObject, 60f); }
            if (!all && chunks.Count > 0) for (int i = chunks.Count / 12 + 1; i > 0; i--)
            {
                at = at + 1 < chunks.Count ? at + 1 : 0; Chunk c = chunks[at]; if (c.r == null) continue; float dx = c.c.x - eye.x, dz = c.c.z - eye.z, reach = (c.size < 0.5f ? Mathf.Min(75f, far * 0.2f) : c.size < 1.5f ? far * 0.5f : far) + c.reach; bool v = dx * dx + dz * dz < reach * reach; if (c.r.enabled != v) c.r.enabled = v;
            }
            GameManager g = GameManager.I; if (g == null || g.Phase != GamePhase.Playing || !Application.isFocused && burn <= 0f) { sum = 0f; frames = 0; hold = 6f; return; }
            float dt = Time.unscaledDeltaTime; if (hold > 0f) { hold -= dt; return; }   // the first seconds after loading say nothing
            if (dt > 0.5f) return; sum += dt; frames++; if (sum < 2f) return;
            float ms = sum * 1000f / frames; sum = 0f; frames = 0;
            if (ms > 36.5f) { calm = 0f; slow++; if (slow >= 2f || ms > 50f) { slow = 0f; hold = 2f; Set(Level + (ms > 62f ? 2 : 1)); } }
            else { slow = 0f; calm += 2f; if (ms < 34.2f && calm > 40f && Level > 0 && tried[Level - 1] < 2) { calm = 0f; hold = 2f; Set(Level - 1); } }
            if (Time.unscaledTime > saveAt) { saveAt = Time.unscaledTime + 30f; Report(ms); }
        }
        /// <summary>A small text file next to the saves (on the USB stick for the USB edition): how fast it ran on that machine.</summary>
        void Report(float ms)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.persistentDataPath, "tahta-hiz.txt"), System.DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + "  " + (1000f / ms).ToString("0.0") + " FPS  seviye " + Level + "  " + DeviceProfile.RenderResolutionText + "  " + (NomiCity.On ? "NOMI" : OrtakoyMap.GameMode ? "Ortakoy" : "LA") + "  " + DeviceProfile.Reason + "\n"); } catch (System.Exception) { }
        }
    }
}
