using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: settings that make the game easier to read and to hold: text size, colour-blind marks, steering by tilting the
    /// phone, battery saver, quick start. They live next to the graphics options but no preset resets them.
    /// </summary>
    public static class Comfort
    {
        /// <summary>Subtitles, notices and the phone: 1 = as drawn.</summary>
        public static float Text { get { int i = GraphicsOptions.TextSize.Index; return i == 1 ? 0.85f : i == 2 ? 1.25f : i == 3 ? 1.55f : 1f; } }
        public static bool ColorBlind { get { return GraphicsOptions.ColorBlind.Index == 1; } }
        public static bool Saver { get { return GInput.Mobile && GraphicsOptions.Battery.Index > 0; } }
        /// <summary>The opening film is left out: straight to the menu.</summary>
        public static bool QuickStart { get { return GraphicsOptions.Quick.Index == 1; } }

        /// <summary>-1..1 from holding the phone like a wheel; 0 when the option is off.</summary>
        public static float Tilt()
        {
            int i = GraphicsOptions.Tilt.Index; if (i == 0 || !GInput.Mobile) return 0f;
            float x = Input.acceleration.x, a = Mathf.Abs(x); if (a < 0.06f) return 0f;
            return Mathf.Clamp(Mathf.Sign(x) * (a - 0.06f) * (i == 1 ? 1.5f : i == 2 ? 2.4f : 3.6f), -1f, 1f);
        }

        // ---- marks for the map that differ in shape too
        static readonly Dictionary<string, Sprite> shapes = new Dictionary<string, Sprite>();
        /// <summary>"ucgen", "elmas", "arti", "halka", "kare", each with a dark edge.</summary>
        public static Sprite Shape(string n)
        {
            Sprite s; if (shapes.TryGetValue(n, out s) && s != null) return s;
            const int S = 64; Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f, d;   // d < 0: inside
                    switch (n)
                    {
                        case "ucgen": d = Mathf.Max(-v - 0.72f, Mathf.Abs(u) * 0.88f + v * 0.48f - 0.42f); break;
                        case "elmas": d = (Mathf.Abs(u) + Mathf.Abs(v) - 0.92f) * 0.71f; break;
                        case "arti": d = Mathf.Min(Mathf.Max(Mathf.Abs(u) - 0.27f, Mathf.Abs(v) - 0.86f), Mathf.Max(Mathf.Abs(v) - 0.27f, Mathf.Abs(u) - 0.86f)); break;
                        case "halka": d = Mathf.Abs(Mathf.Sqrt(u * u + v * v) - 0.6f) - 0.24f; break;
                        default: d = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) - 0.74f; break;
                    }
                    float a = Mathf.Clamp01(0.5f - d * S * 0.5f), body = Mathf.Clamp01(0.5f - (d + 0.13f) * S * 0.5f);
                    byte c = (byte)(255f * body); px[y * S + x] = new Color32(c, c, c, (byte)(255f * a));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return shapes[n] = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>Phones: when the device gets hot the picture is drawn smaller until it has cooled down.</summary>
    public class HeatGuard : MonoBehaviour
    {
        /// <summary>1 = nothing cut. DeviceProfile multiplies the render scale with it.</summary>
        public static float Scale = 1f;
        public static int Heat;   // Android's own scale: 0 none .. 3 severe .. 6 shutdown
        float next = 20f, calm;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.platform != RuntimePlatform.Android) return;
            DontDestroyOnLoad(new GameObject("HeatGuard", typeof(HeatGuard)));
        }

        void Update()
        {
            next -= Time.unscaledDeltaTime; if (next > 0f) return; next = 10f;
            Heat = Read(); float want = !Comfort.Saver ? 1f : Heat >= 4 ? 0.6f : Heat >= 3 ? 0.72f : Heat >= 2 ? 0.86f : 1f;
            if (want >= Scale && Scale < 1f) { calm += 10f; if (calm < 60f) return; }   // cooled down: wait a minute, or it would go up and down
            calm = 0f; if (Mathf.Approximately(want, Scale)) return;
            bool down = want < Scale; Scale = want; GameSettings.Apply(); Debug.Log("[Isi] " + Heat + " olcek " + Scale);
            if (down && GameManager.I != null && GameManager.I.Phase == GamePhase.Playing) GameManager.I.Notify("Telefon ısındı: görüntü biraz hafifletildi.", UITheme.Amber);
        }

        static int Read()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass v = new AndroidJavaClass("android.os.Build$VERSION")) if (v.GetStatic<int>("SDK_INT") < 29) return 0;
                using (AndroidJavaClass u = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject a = u.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject p = a.Call<AndroidJavaObject>("getSystemService", "power")) return p.Call<int>("getCurrentThermalStatus");
            }
            catch (System.Exception) { return 0; }
#else
            return 0;
#endif
        }
    }
}
