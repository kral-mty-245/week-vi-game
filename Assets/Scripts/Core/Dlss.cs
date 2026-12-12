using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ViceCity
{
    /// <summary>
    /// 5.0: NVIDIA DLSS Super Resolution through Unity's own upscaler framework (Windows + GeForce RTX only).
    /// DLSS 5 has no official Unity integration yet; this is the DLSS 4 generation that ships with the engine.
    /// </summary>
    public static class Dlss
    {
        static int supported = -1;
        public static bool Supported
        {
            get
            {
#if WEEK_DLSS && !UNITY_EDITOR
                if (supported < 0)
                {
                    supported = 0;
                    try
                    {
                        if (SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia") && (UnityEngine.NVIDIA.NVUnityPlugin.IsLoaded() || UnityEngine.NVIDIA.NVUnityPlugin.Load()))
                        {
                            UnityEngine.NVIDIA.GraphicsDevice d = UnityEngine.NVIDIA.GraphicsDevice.device;
                            // the engine looks next to the editor by default: name the folder that holds nvngx_dlss.dll
                            string id = string.IsNullOrEmpty(Application.cloudProjectId) ? "53a00fba-8406-484c-b896-1f9edd6ddbe2" : Application.cloudProjectId;
                            string exeDir = System.IO.Path.GetDirectoryName(Application.dataPath).Replace((char)47, (char)92);
                            if (d == null) d = UnityEngine.NVIDIA.GraphicsDevice.CreateGraphicsDevice(id, exeDir);
                            Debug.Log("[DLSS] device=" + (d != null) + " dir=" + exeDir);
                            if (d != null && d.IsFeatureAvailable(UnityEngine.NVIDIA.GraphicsDeviceFeature.DLSS)) supported = 1;
                        }
                    }
                    catch (System.Exception e) { Debug.LogWarning("[DLSS] " + e.Message); }
                    Debug.Log("[DLSS] supported=" + (supported == 1) + " gpu=" + SystemInfo.graphicsDeviceName);
                }
#else
                supported = 0;
#endif
                return supported == 1;
            }
        }

        /// <summary>QA: tries every way of opening the NVIDIA device and logs the outcome.</summary>
        public static void Diagnose()
        {
#if WEEK_DLSS && !UNITY_EDITOR
            Debug.Log("[DLSS] diag loaded=" + UnityEngine.NVIDIA.NVUnityPlugin.IsLoaded() + " load=" + UnityEngine.NVIDIA.NVUnityPlugin.Load() + " api=" + SystemInfo.graphicsDeviceType + " vendor=" + SystemInfo.graphicsDeviceVendor + " cloud=" + !string.IsNullOrEmpty(Application.cloudProjectId));
            string exe = System.IO.Path.GetDirectoryName(Application.dataPath);
            foreach (string dir in new[] { null, exe, Application.dataPath + "/Plugins/x86_64", Application.dataPath })
            {
                var d = dir == null ? UnityEngine.NVIDIA.GraphicsDevice.CreateGraphicsDevice() : UnityEngine.NVIDIA.GraphicsDevice.CreateGraphicsDevice("231313132", dir);
                Debug.Log("[DLSS] diag dir=" + dir + " device=" + (d != null) + (d != null ? " dlss=" + d.IsFeatureAvailable(UnityEngine.NVIDIA.GraphicsDeviceFeature.DLSS) : ""));
            }
#endif
        }

        /// <summary>0 off, 1 DLAA, 2 quality, 3 balanced, 4 performance, 5 ultra performance.</summary>
        public static int Mode { get { return Supported && GraphicsOptions.Has(GraphicsOptions.DlssMode) ? GraphicsOptions.Int(GraphicsOptions.DlssMode) : 0; } }
        public static bool On { get { return Mode > 0; } }
        static readonly float[] Scales = { 1f, 1f, 0.667f, 0.58f, 0.5f, 0.334f };
        public static float Scale { get { return Scales[Mathf.Clamp(Mode, 0, 5)]; } }
        public static string Label { get { return On ? "DLSS " + GraphicsOptions.DlssMode.names[GraphicsOptions.DlssMode.Index] : ""; } }

#if WEEK_DLSS && !UNITY_EDITOR
        static DLSSOptions options;
#endif
        /// <summary>Called before the runtime pipeline asset becomes active.</summary>
        public static void Apply(UniversalRenderPipelineAsset asset)
        {
#if WEEK_DLSS && !UNITY_EDITOR
            if (asset == null || !Supported) return;
            if (options == null)
            {
                options = ScriptableObject.CreateInstance<DLSSOptions>();
                options.upscalerName = DLSSIUpscaler.upscalerName;
                options.fixedResolutionMode = true;
            }
            if (!asset.upscalerOptions.Contains(options)) { asset.upscalerOptions.RemoveAll(o => o == null || o is DLSSOptions); asset.upscalerOptions.Add(options); }
            int m = Mode;
            options.dlssQualityMode = m == 1 ? UnityEngine.NVIDIA.DLSSQuality.DLAA : m == 2 ? UnityEngine.NVIDIA.DLSSQuality.MaximumQuality : m == 3 ? UnityEngine.NVIDIA.DLSSQuality.Balanced
                : m == 5 ? UnityEngine.NVIDIA.DLSSQuality.UltraPerformance : UnityEngine.NVIDIA.DLSSQuality.MaximumPerformance;
            asset.upscalerName = m > 0 ? DLSSIUpscaler.upscalerName : "Bilinear";
            if (m > 0) { asset.msaaSampleCount = 1; asset.renderScale = Scale; }
            UniversalRenderPipeline rp = RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
            Debug.Log("[DLSS] mode=" + m + " scale=" + asset.renderScale + " active=" + (rp != null ? rp.activeUpscalerName : "-"));
#endif
        }
    }
}
