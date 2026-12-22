using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// One-click / batch-mode player builds for WeeK VI.
    ///   Windows: -executeMethod ViceCity.EditorTools.BuildGame.BuildWindowsBatch   -> Build/Windows/WeeK VI/WeeK VI.exe
    ///   Android: -executeMethod ViceCity.EditorTools.BuildGame.BuildAndroidBatch   -> Build/Android/WeeK VI.apk
    /// </summary>
    public static class BuildGame
    {
        public const string ProductName = "WeeK VI";
        const string IconPath = "Assets/Icons/weekvi_512.png";

        [MenuItem("WeeK VI/Build Windows Player")]
        public static void BuildWindowsMenu() { BuildWindows(false); }

        [MenuItem("WeeK VI/Build Android APK")]
        public static void BuildAndroidMenu() { BuildAndroid(false); }

        public static void BuildWindowsBatch() { BuildWindows(true); }
        public static void BuildAndroidBatch() { BuildAndroid(true); }
        public static void BuildLinuxBatch() { BuildLinux(true); }
        /// <summary>GitHub Actions (GameCI, StandaloneLinux64).</summary>
        public static void BuildLinuxCI() { BuildLinux(true, Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "Linux", ProductName)); }

        /// <summary>
        /// GitHub Actions (GameCI): signs with the project's fixed keystore so every APK installs over the last one.
        /// GameCI writes the keystore file into the project root; the passwords come in as -wkKeystorePass / -wkKeyaliasPass.
        /// </summary>
        public static void BuildAndroidCI()
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string ks = CliArg("-wkKeystore") ?? Path.Combine(root, "week-vi.keystore");
            string ksPass = CliArg("-wkKeystorePass"), aliasPass = CliArg("-wkKeyaliasPass");
            // local builds: read the password from a file so it never appears on a command line
            string passFile = CliArg("-wkKeystorePassFile");
            if (string.IsNullOrEmpty(ksPass) && !string.IsNullOrEmpty(passFile) && File.Exists(passFile)) ksPass = File.ReadAllText(passFile).Trim();
            if (File.Exists(ks) && !string.IsNullOrEmpty(ksPass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = CliArg("-wkKeyalias") ?? "week-vi";
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
                Debug.Log("[Build] signing with week-vi.keystore");
            }
            else Debug.LogWarning("[Build] no keystore: debug-signed APK (will not install over earlier versions)");
            BuildAndroid(true);
        }

        static string CliArg(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>Unity Build Automation: set this as the "Pre-export method". It applies the Android settings and stages the radio tracks; the cloud then builds the APK itself.</summary>
        public static void PreExportAndroid() { BuildAndroid(false, false); }

        static string WorkspaceRoot()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetParent(projectRoot).FullName;
        }

        // ------------------------------------------------------------------ shared

        static Texture2D PrepareIcon()
        {
            TextureImporter ti = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Build] icon not found: " + IconPath); return null; }
            ti.textureType = TextureImporterType.Default;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 512;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        }

        static void SetIcons(NamedBuildTarget target, Texture2D tex)
        {
            try
            {
                int[] sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
                int n = Mathf.Max(1, sizes.Length);
                Texture2D[] arr = new Texture2D[n];
                for (int i = 0; i < n; i++) arr[i] = tex;
                PlayerSettings.SetIcons(target, arr, IconKind.Application);
            }
            catch (Exception e) { Debug.LogWarning("[Build] icons " + target.TargetName + ": " + e.Message); }
        }

        static void ApplyBranding()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = "WeeK";
            PlayerSettings.bundleVersion = "7.4.0";
            Texture2D icon = PrepareIcon();
            // The Windows exe is NOT patched with an icon: patching changes the file hash and Windows Smart App Control
            // then refuses to start it. The Windows icon is applied through the shortcut instead (see WeeK VI.lnk).
            SetIcons(NamedBuildTarget.Unknown, null);
            SetIcons(NamedBuildTarget.Standalone, null);
            if (icon != null) SetIcons(NamedBuildTarget.Android, icon);      // launcher icon
        }

        /// <summary>Points every quality level and the graphics settings at one URP asset (PC: SSAO + big shadows, Mobile: light).</summary>
        static void UseRenderPipeline(string assetPath)
        {
            UnityEngine.Rendering.RenderPipelineAsset rp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(assetPath);
            if (rp == null) { Debug.LogWarning("[Build] render pipeline asset missing: " + assetPath); return; }
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
            }
            QualitySettings.SetQualityLevel(current, false);
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = rp;
            AssetDatabase.SaveAssets();
            Debug.Log("[Build] render pipeline -> " + assetPath);
        }

        static void Finish(BuildReport report, bool quit)
        {
            BuildSummary s = report.summary;
            Debug.Log("[Build] result=" + s.result + " size=" + (s.totalSize / (1024 * 1024)) + "MB errors=" + s.totalErrors + " warnings=" + s.totalWarnings + " output=" + s.outputPath);
            if (quit) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        // ------------------------------------------------------------------ Windows

        /// <summary>
        /// GitHub Actions (GameCI): the browser version (lite mode). Mobile render tables at low/medium, single-player,
        /// gzip with a JS fallback so any static host (Vercel, GitHub Pages) can serve it without special headers.
        /// </summary>
        public static void BuildWebGLCI()
        {
            ProjectSetup.Apply();
            ApplyBranding();
            UseRenderPipeline("Assets/Settings/PC_RPAsset.asset");
            string outDir = Path.Combine(WorkspaceRoot(), "Build", "WebGL");
            Directory.CreateDirectory(outDir);
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.maximumMemorySize = 4096;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            PlayerSettings.runInBackground = true;
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            };
            Debug.Log("[Build] WebGL " + outDir);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Finish(report, true);
        }

        static void BuildWindows(bool quit)
        {
            ProjectSetup.Apply();
            ApplyBranding();
            UseRenderPipeline("Assets/Settings/PC_RPAsset.asset");

            string outDir = Path.Combine(WorkspaceRoot(), "Build", "Windows", ProductName);
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, ProductName + ".exe");

            // Mono keeps the build self-contained (no IL2CPP C++ toolchain needed): the folder is portable.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.week.vi");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity", "Assets/NOMI City/NOMI City.unity" },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            Debug.Log("[Build] " + exePath);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            // The radio tracks live in ExternalAssets/Radio (a change inside Assets/StreamingAssets forces the whole player
            // build graph to be regenerated); they are copied next to the game after the build.
            if (report.summary.result == BuildResult.Succeeded) CopyRadio(Path.Combine(outDir, ProductName + "_Data"));
            Finish(report, quit);
        }

        /// <summary>Linux: the shipped fonts take the letters and symbols they lack from each other, then from the system.</summary>
        static void LinkFonts()
        {
            string[] names = { "Roboto-Regular.ttf", "Roboto-Bold.ttf", "Inter-Regular.otf", "DejaVuSans.ttf", "DejaVuSansMono.ttf", "Symbola.ttf" };
            foreach (string n in names)
            {
                TrueTypeFontImporter ti = AssetImporter.GetAtPath("Assets/Resources/Fonts/" + n) as TrueTypeFontImporter;
                if (ti == null) { Debug.LogWarning("[Build] font not there: " + n); continue; }
                System.Collections.Generic.List<Font> other = new System.Collections.Generic.List<Font>();
                foreach (string m in new[] { "Inter-Regular.otf", "DejaVuSans.ttf", "Symbola.ttf" })
                {
                    Font f = m != n ? AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/" + m) : null;
                    if (f != null) other.Add(f);
                }
                ti.includeFontData = true;
                ti.fontReferences = other.ToArray();
                ti.SaveAndReimport();
                Debug.Log("[Build] font " + n + " + " + other.Count);
            }
        }

        /// <summary>7.2: Linux x86_64 for Pardus smart boards. OpenGL first (old Intel graphics), Vulkan as the second choice.</summary>
        static void BuildLinux(bool quit, string outDir = null)
        {
            ProjectSetup.Apply();
            ApplyBranding();
            UseRenderPipeline("Assets/Settings/PC_RPAsset.asset");
            LinkFonts();
            if (outDir == null) outDir = Path.Combine(WorkspaceRoot(), "Build", "Linux", ProductName);
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            string bin = Path.Combine(outDir, "WeeK-VI.x86_64");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.week.vi");
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = bin,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            Debug.Log("[Build] " + bin);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Finish(report, quit);
        }

        /// <summary>Copies ExternalAssets/Radio (verity.mp3, manifest.mp3) to the player's StreamingAssets/Radio.</summary>
        public static void CopyRadio(string dataFolder)
        {
            return;   // 4.12: radio songs are an optional in-game download (MediaPack), not shipped with the game
            try
            {
                string src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ExternalAssets", "Radio");
                if (!Directory.Exists(src)) { Debug.LogWarning("[Build] radio source folder missing: " + src); return; }
                string dst = Path.Combine(dataFolder, "StreamingAssets", "Radio");
                Directory.CreateDirectory(dst);
                foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
                Debug.Log("[Build] radio copied to " + dst);
            }
            catch (Exception e) { Debug.LogWarning("[Build] radio copy failed: " + e.Message); }
        }

        /// <summary>Android: the tracks must be inside the APK, so they are staged into Assets/StreamingAssets/Radio for the build only.</summary>
        static void StageRadioForAndroid(bool stage)
        {
            if (stage) return;   // 4.12: not shipped any more (MediaPack downloads them); only clean up old staging
            string src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ExternalAssets", "Radio");
            string dst = Path.Combine(Application.dataPath, "StreamingAssets", "Radio");
            try
            {
                if (stage)
                {
                    if (!Directory.Exists(src)) return;
                    Directory.CreateDirectory(dst);
                    foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
                    AssetDatabase.Refresh();
                }
                else if (Directory.Exists(dst))
                {
                    AssetDatabase.DeleteAsset("Assets/StreamingAssets/Radio");
                    AssetDatabase.Refresh();
                }
            }
            catch (Exception e) { Debug.LogWarning("[Build] radio staging failed: " + e.Message); }
        }
        // ------------------------------------------------------------------ Android

        static void BuildAndroid(bool quit, bool buildPlayer = true)
        {
            ProjectSetup.EnsureAlwaysIncludedShaders();
            ApplyBranding();
            UseRenderPipeline("Assets/Settings/Mobile_RPAsset.asset");

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            bool ascii = System.Text.RegularExpressions.Regex.IsMatch(projectRoot, "^[\x00-\x7F]*$");
            // Android tools reject non-ASCII paths (local builds use C:/WeeKVI_out, CI builds inside the project)
            string outDir = ascii ? Path.Combine(projectRoot, "Build", "Android") : "C:/WeeKVI_out/Android";
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, ProductName + ".apk");

            EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Android.ToBuildTargetGroup(), BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.development = false;

            // IL2CPP + ARM64: the code builds menus through reflection, so stripping is disabled to keep every method.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Disabled);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.week.vi");
            PlayerSettings.Android.bundleVersionCode = 39;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.startInFullscreen = true;
            // 4.10: some budget phones (Unisoc T616 / Mali, e.g. Reeder S23 Pro Max) drew the landscape frame into a
            // portrait-sized corner with Vulkan pre-transform on: let the compositor rotate instead
            PlayerSettings.vulkanEnablePreTransform = false;
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.MTRendering = true;
            if (!buildPlayer) { StageRadioForAndroid(true); Debug.Log("[Build] Android settings applied (cloud pre-export)"); return; }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            Debug.Log("[Build] " + apkPath);
            StageRadioForAndroid(true);
            BuildReport androidReport = BuildPipeline.BuildPlayer(options);
            StageRadioForAndroid(false);
            Finish(androidReport, quit);
        }
    }
}
