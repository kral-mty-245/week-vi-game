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
                runtimeAsset.renderScale = scale;
                runtimeAsset.shadowDistance = t.shadowDistance;
                runtimeAsset.shadowCascadeCount = t.cascades;
                runtimeAsset.mainLightShadowmapResolution = t.shadowRes;
                runtimeAsset.msaaSampleCount = t.msaa;
                runtimeAsset.supportsHDR = t.hdr;
                runtimeAsset.maxAdditionalLightsCount = t.maxLights;
                Dlss.Apply(runtimeAsset);
                QualitySettings.renderPipeline = runtimeAsset;
            }

            if (GraphicsOptions.Has(GraphicsOptions.Fps)) Application.targetFrameRate = GraphicsOptions.Int(GraphicsOptions.Fps);
            else if (mobile) Application.targetFrameRate = t.fps;
            else Application.targetFrameRate = 120;
            if (!mobile) QualitySettings.vSyncCount = GraphicsOptions.Has(GraphicsOptions.VSync) ? GraphicsOptions.Int(GraphicsOptions.VSync) : 1;
            QualitySettings.globalTextureMipmapLimit = GraphicsOptions.Has(GraphicsOptions.Textures) ? GraphicsOptions.Int(GraphicsOptions.Textures) : (mobile && q == 0 ? 1 : 0);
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
                if (Dlss.On) data.antialiasing = AntialiasingMode.TemporalAntiAliasing;   // DLSS needs the temporal path (motion vectors, jitter)
                data.renderPostProcessing = Dlss.On ? true : GraphicsOptions.Has(GraphicsOptions.Post) ? GraphicsOptions.Int(GraphicsOptions.Post) == 1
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
        }
    }
}
