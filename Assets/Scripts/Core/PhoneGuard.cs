using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 7.8: weak phones. Watches the start of the game: when loading never came to an end, or the picture stayed black, the next start uses the
    /// other graphics driver (OpenGL instead of Vulkan), which old Mali chips take better. No sound while the game is in the background.
    /// </summary>
    public class PhoneGuard : MonoBehaviour
    {
        const string LoadKey = "pg_yuk", GlKey = "pg_gl", WhereKey = "pg_yer", TriedKey = "pg_dene";
        static PhoneGuard inst; static int weak = -1; static string told;
        /// <summary>The weakest class of phone (Galaxy A32 and the like).</summary>
        public static bool Weak { get { if (weak < 0) weak = GInput.Mobile && DeviceProfile.Detected == 0 ? 1 : 0; return weak == 1; } }
        static bool Phone { get { return Application.platform == RuntimePlatform.Android; } }

        public static void Begin(GameObject host)
        {
            if (inst != null) return; inst = host.AddComponent<PhoneGuard>();
            Application.lowMemory += () => { Debug.Log("[Telefon] bellek azaldi"); Resources.UnloadUnusedAssets(); System.GC.Collect(); };
            if (!Phone) return;
            bool vulkan = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan;
            if (PlayerPrefs.GetInt(LoadKey, 0) == 1)
            {
                // the last start broke off while loading: change sides, but only twice in all
                int n = PlayerPrefs.GetInt(TriedKey, 0); PlayerPrefs.SetInt(LoadKey, 0);
                if (n < 2 && (Weak || n > 0)) PlayerPrefs.SetInt(GlKey, vulkan ? 1 : 0);
                PlayerPrefs.SetInt(TriedKey, n + 1); PlayerPrefs.Save();
                told = "Geçen açılış yarıda kaldı: " + PlayerPrefs.GetString(WhereKey, "?");
            }
            if (PlayerPrefs.GetInt(GlKey, 0) == 1 && vulkan) Restart();
        }

        /// <summary>Where loading is; the phone's memory is written next to it, so a picture of the screen tells what happened.</summary>
        public static string Mark(string label)
        {
            if (!GInput.Mobile) return label;
            string s = label + "  ·  " + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20) + " MB " + (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan ? "V" : "G");
            Debug.Log("[Telefon] " + s); return s;
        }
        public static void LoadBegins() { if (!Phone) return; PlayerPrefs.SetInt(LoadKey, 1); PlayerPrefs.SetString(WhereKey, "başlangıç"); PlayerPrefs.Save(); }
        public static void At(string label) { if (Phone) { PlayerPrefs.SetString(WhereKey, label); PlayerPrefs.Save(); } }
        public static void LoadBroke() { if (Phone) { PlayerPrefs.SetInt(LoadKey, 0); PlayerPrefs.Save(); } }
        public static void WorldOpen() { if (inst != null && GInput.Mobile) inst.StartCoroutine(inst.Watch()); }

        IEnumerator Watch()
        {
            At("oyun açıldı, ilk resimler"); int dark = 0;
            if (told != null && GameManager.I != null) { GameManager.I.Notify(told, UITheme.Amber); told = null; }
            for (int k = 0; k < 4; k++)
            {
                yield return new WaitForSecondsRealtime(3f); yield return new WaitForEndOfFrame();
                GameManager g = GameManager.I; if (g == null || g.Phase != GamePhase.Playing || g.InCutscene) continue;
                Texture2D t = ScreenCapture.CaptureScreenshotAsTexture(); int max = 0; if (t == null) continue;
                Color32[] px = t.GetPixels32(); for (int i = 0; i < px.Length; i += 97) max = Mathf.Max(max, Mathf.Max(px[i].r, Mathf.Max(px[i].g, px[i].b)));
                Destroy(t); Debug.Log("[Telefon] resim parlakligi " + max); if (max < 14) dark++; else { dark = 0; break; }
            }
            if (!Phone) yield break;
            PlayerPrefs.SetInt(LoadKey, 0);
            if (dark >= 2 && PlayerPrefs.GetInt(TriedKey, 0) < 2)
            {
                PlayerPrefs.SetInt(TriedKey, PlayerPrefs.GetInt(TriedKey, 0) + 1); bool v = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan; PlayerPrefs.SetInt(GlKey, v ? 1 : 0); PlayerPrefs.Save();
                if (v) Restart(); yield break;
            }
            if (dark == 0) PlayerPrefs.SetInt(TriedKey, 0); PlayerPrefs.Save();
        }

        /// <summary>Starts the game again with OpenGL. Once per start: the new one carries the wish in its intent.</summary>
        static void Restart()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject act = up.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject old = act.Call<AndroidJavaObject>("getIntent"))
                {
                    string had = old.Call<string>("getStringExtra", "unity"); if (!string.IsNullOrEmpty(had) && had.Contains("force-gles")) return;
                    using (AndroidJavaObject pm = act.Call<AndroidJavaObject>("getPackageManager"))
                    using (AndroidJavaObject go = pm.Call<AndroidJavaObject>("getLaunchIntentForPackage", act.Call<string>("getPackageName")))
                    {
                        go.Call<AndroidJavaObject>("putExtra", "unity", "-force-gles"); go.Call<AndroidJavaObject>("addFlags", 0x10000000 | 0x8000);
                        PlayerPrefs.Save(); act.Call("startActivity", go);
                    }
                }
                using (AndroidJavaClass rt = new AndroidJavaClass("java.lang.Runtime")) using (AndroidJavaObject r = rt.CallStatic<AndroidJavaObject>("getRuntime")) r.Call("exit", 0);
            }
            catch (System.Exception e) { Debug.LogWarning("[Telefon] yeniden acilamadi: " + e.Message); }
#endif
        }

        static float tidyAt;
        /// <summary>7.11: memory that nothing uses any more is given back while the game is paused, at most every four minutes.</summary>
        public static void Tidy() { if (Time.realtimeSinceStartup - tidyAt < 240f) return; tidyAt = Time.realtimeSinceStartup; Resources.UnloadUnusedAssets(); }

        bool away, was;
        void OnApplicationPause(bool p) { if (!Phone || p == away) return; away = p; if (p) { was = AudioListener.pause; AudioListener.pause = true; } else AudioListener.pause = was; }
    }
}
