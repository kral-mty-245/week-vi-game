using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Detailed graphics options. Every option is "OTO" (follow the quality tier) or a fixed value; stored in PlayerPrefs
    /// and applied on top of the tier by DeviceProfile.
    /// </summary>
    public static class GraphicsOptions
    {
        public class Opt
        {
            public string key, label, help; public string[] names; public float[] values; public bool pcOnly, mobileOnly;
            public int Index { get { return Mathf.Clamp(PlayerPrefs.GetInt("gfx." + key, 0), 0, names.Length - 1); } set { PlayerPrefs.SetInt("gfx." + key, Mathf.Clamp(value, 0, names.Length - 1)); } }
            /// <summary>NaN when on OTO.</summary>
            public float Value { get { int i = Index; return i == 0 ? float.NaN : values[i]; } }
        }

        public static readonly List<Opt> All = new List<Opt>();
        static Opt O(string key, string label, string help, string[] names, float[] values) { Opt o = new Opt { key = key, label = label, help = help, names = names, values = values }; All.Add(o); return o; }

        public static readonly Opt DlssMode = O("dlss", "NVIDIA DLSS", "Yapay zekâ ile daha akıcı ve net görüntü. GeForce RTX ekran kartı ister. DLAA = en net, PERFORMANS = en akıcı.",
            new[] { "KAPALI", "DLAA", "KALİTE", "DENGELİ", "PERFORMANS", "ULTRA PERFORMANS" }, new[] { 0f, 1f, 2f, 3f, 4f, 5f });
        public static readonly Opt RenderScale = O("scale", "Çözünürlük ölçeği", "Oyunun çizildiği çözünürlük. Düşük = çok daha akıcı ama bulanık.",
            new[] { "OTO", "%40", "%50", "%60", "%70", "%80", "%90", "%100", "%125" }, new[] { 0, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f, 1.25f });
        public static readonly Opt Fps = O("fps", "FPS sınırı", "Saniyedeki kare sınırı. Telefonda düşük değer pili ve ısınmayı azaltır.",
            new[] { "OTO", "24", "30", "45", "60", "90", "120", "144", "SINIRSIZ" }, new[] { 0f, 24f, 30f, 45f, 60f, 90f, 120f, 144f, -1f });
        public static readonly Opt VSync = O("vsync", "Dikey senkron (V-Sync)", "Ekran yırtılmasını önler, biraz gecikme ekler (PC).",
            new[] { "OTO", "KAPALI", "AÇIK" }, new[] { 0, 0f, 1f });
        public static readonly Opt Shadows = O("shadows", "Gölge kalitesi", "Gölge haritası çözünürlüğü ve katman sayısı.",
            new[] { "OTO", "KAPALI", "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" }, new[] { 0, 0f, 1f, 2f, 3f, 4f });
        public static readonly Opt ShadowDist = O("shadowdist", "Gölge mesafesi", "Gölgelerin görüldüğü en uzak mesafe (metre).",
            new[] { "OTO", "20 m", "40 m", "70 m", "110 m", "150 m", "200 m", "300 m" }, new[] { 0, 20f, 40f, 70f, 110f, 150f, 200f, 300f });
        public static readonly Opt ViewDist = O("view", "Görüş mesafesi", "Şehrin ne kadar uzağının çizildiği (metre).",
            new[] { "OTO", "500 m", "800 m", "1200 m", "1800 m", "2600 m", "3500 m" }, new[] { 0, 500f, 800f, 1200f, 1800f, 2600f, 3500f });
        public static readonly Opt Lod = O("lod", "Nesne detayı (LOD)", "Uzaktaki nesnelerin ne zaman sadeleşeceği.",
            new[] { "OTO", "ÇOK DÜŞÜK", "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" }, new[] { 0, 0.3f, 0.6f, 1f, 1.5f, 2.2f });
        public static readonly Opt Aa = O("aa", "Kenar yumuşatma", "Tırtıklı kenarları düzeltir. MSAA en pahalısı.",
            new[] { "OTO", "KAPALI", "FXAA", "SMAA DÜŞÜK", "SMAA ORTA", "SMAA YÜKSEK", "MSAA 2x", "MSAA 4x" }, new[] { 0, 0f, 1f, 2f, 3f, 4f, 5f, 6f });
        public static readonly Opt Hdr = O("hdr", "HDR", "Daha zengin ışık ve parlaklık.",
            new[] { "OTO", "KAPALI", "AÇIK" }, new[] { 0, 0f, 1f });
        public static readonly Opt Post = O("post", "Görüntü efektleri", "Bloom, renk düzenleme, vinyet (post-processing).",
            new[] { "OTO", "KAPALI", "AÇIK" }, new[] { 0, 0f, 1f });
        public static readonly Opt Lights = O("lights", "Ek ışık sayısı", "Lamba, far, neon gibi nokta ışıkların sayısı.",
            new[] { "OTO", "0", "1", "2", "4", "8" }, new[] { 0, 0f, 1f, 2f, 4f, 8f });
        public static readonly Opt Textures = O("tex", "Doku kalitesi", "Yüzey kaplamalarının çözünürlüğü. Düşük = daha az bellek.",
            new[] { "OTO", "TAM", "YARIM", "ÇEYREK" }, new[] { 0, 0f, 1f, 2f });
        public static readonly Opt Aniso = O("aniso", "Anizotropik filtre", "Yere bakarken yol çizgilerinin netliği.",
            new[] { "OTO", "KAPALI", "AÇIK", "ZORLA" }, new[] { 0, 0f, 1f, 2f });
        public static readonly Opt Peds = O("peds", "Yaya sayısı", "Şehirdeki en fazla yaya sayısı. İşlemciyi en çok yoran ayarlardan.",
            new[] { "OTO", "0", "15", "30", "50", "80", "120", "180" }, new[] { 0, 0f, 15f, 30f, 50f, 80f, 120f, 180f });
        public static readonly Opt Cars = O("cars", "Trafik yoğunluğu", "Yoldaki en fazla araç sayısı.",
            new[] { "OTO", "0", "8", "15", "25", "40", "56", "80" }, new[] { 0, 0f, 8f, 15f, 25f, 40f, 56f, 80f });
        public static readonly Opt Fov = O("fov", "Görüş açısı (FOV)", "Kameranın ne kadar geniş gördüğü.",
            new[] { "OTO", "55°", "60°", "65°", "70°", "75°", "80°", "90°" }, new[] { 0, 55f, 60f, 65f, 70f, 75f, 80f, 90f });
        public static readonly Opt Models = O("models", "3D modeller", "Araç ve eşyalarda gerçek 3D modeller. KUTU = eski basit görünüm (en hızlı). Yeni çıkan araçlara uygulanır.",
            new[] { "OTO", "KUTU", "3D MODEL" }, new[] { 0, 0f, 1f });
        public static readonly Opt ShowFps = O("showfps", "FPS göstergesi", "Sol üstte anlık FPS ve çözünürlük.",
            new[] { "KAPALI", "AÇIK" }, new[] { 0f, 1f });

        public static void ResetAll() { foreach (Opt o in All) PlayerPrefs.DeleteKey("gfx." + o.key); PlayerPrefs.Save(); }
        public static bool Has(Opt o) { return o.Index != 0; }
        public static int Int(Opt o) { return Mathf.RoundToInt(o.values[o.Index]); }
    }

    /// <summary>Full-screen detailed graphics menu (from the main menu and the pause menu).</summary>
    public class GraphicsMenu : MonoBehaviour
    {
        public static GraphicsMenu I;
        GameObject root;
        RectTransform content;
        Text info;

        public static void Show()
        {
            if (I == null) { GameObject go = new GameObject("GraphicsMenu"); DontDestroyOnLoad(go); I = go.AddComponent<GraphicsMenu>(); }
            I.Open();
        }

        void Open()
        {
            if (root == null) Build();
            root.SetActive(true);
            Fill();
        }

        void Build()
        {
            Canvas c = UIFactory.CreateCanvas("GraphicsCanvas", 980);
            DontDestroyOnLoad(c.gameObject);
            UIFactory.EnsureEventSystem();
            root = c.gameObject;
            RectTransform r = UIFactory.Full(c.transform, "Root");
            Image bg = r.gameObject.AddComponent<Image>(); bg.color = new Color(0.02f, 0.03f, 0.05f, 0.98f);
            Text title = UIFactory.Label(r, "Title", "GRAFİK AYARLARI", 38, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            title.rectTransform.offsetMin = new Vector2(48, 0); title.rectTransform.offsetMax = new Vector2(0, -28);
            info = UIFactory.Label(r, "Info", "", 18, UITheme.Cyan, TextAnchor.UpperRight);
            info.rectTransform.offsetMax = new Vector2(-48, -36);
            RectTransform presets = UIFactory.Rect(r, "Presets", new Vector2(0, 1), Vector2.one, new Vector2(48, -160), new Vector2(-48, -96));
            HorizontalLayoutGroup hl = presets.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            string[] pn = { "OTO", "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" };
            for (int i = 0; i < pn.Length; i++)
            {
                int q = i - 1;
                UIFactory.Button(presets, "P", "HAZIR: " + pn[i], () => { GameSettings.QualityChoice = q; GraphicsOptions.ResetAll(); GameSettings.Apply(); Fill(); }, UITheme.Violet, 18);
            }
            RectTransform listRt = UIFactory.Rect(r, "List", Vector2.zero, Vector2.one, new Vector2(48, 120), new Vector2(-48, -176));
            ScrollRect sr; content = UIFactory.ScrollList(listRt, "L", out sr);
            RectTransform bottom = UIFactory.Rect(r, "Bottom", Vector2.zero, new Vector2(1, 0), new Vector2(48, 30), new Vector2(-48, 100));
            HorizontalLayoutGroup bh = bottom.gameObject.AddComponent<HorizontalLayoutGroup>(); bh.spacing = 12; bh.childControlWidth = true; bh.childForceExpandWidth = true; bh.childControlHeight = true;
            UIFactory.Button(bottom, "Reset", "TÜMÜNÜ OTO YAP", () => { GraphicsOptions.ResetAll(); GameSettings.Apply(); Fill(); }, UITheme.Amber, 20);
            UIFactory.Button(bottom, "Close", "KAPAT", Close, UITheme.Cyan, 22);
        }

        void Fill()
        {
            UIFactory.Clear(content);
            RectTransform h = Row(56);
            UIFactory.Label(h, "Tier", "Kalite seviyesi: <b>" + GameSettings.QualityLabel + "</b>   <size=16><color=#96A3BA>Aşağıdaki ayarlardan \"OTO\" olanlar bu seviyeyi izler.</color></size>", 20, UITheme.White, TextAnchor.MiddleLeft);
            foreach (GraphicsOptions.Opt o in GraphicsOptions.All)
            {
                if (o == GraphicsOptions.VSync && GInput.Mobile) continue;
                if (o == GraphicsOptions.DlssMode && !Dlss.Supported) continue;   // no RTX card: nothing to choose
                if (Dlss.On && (o == GraphicsOptions.RenderScale || o == GraphicsOptions.Aa)) continue;   // DLSS decides both
                GraphicsOptions.Opt oo = o;
                RectTransform r = Row(78);
                UIFactory.Panel(r, "Bg", new Color(1, 1, 1, 0.04f), 12);
                Text l = UIFactory.Label(r, "L", "<b>" + o.label + "</b>\n<size=15><color=#96A3BA>" + o.help + "</color></size>", 20, UITheme.White, TextAnchor.MiddleLeft);
                l.rectTransform.offsetMin = new Vector2(18, 0); l.rectTransform.offsetMax = new Vector2(-470, 0);
                RectTransform minus = UIFactory.Rect(r, "M", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-460, -26), new Vector2(-390, 26));
                RectTransform val = UIFactory.Rect(r, "V", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-382, -26), new Vector2(-90, 26));
                RectTransform plus = UIFactory.Rect(r, "P", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-82, -26), new Vector2(-12, 26));
                Button vb = UIFactory.Button(val, "Val", o.names[o.Index], () => Step(oo, 1), o.Index == 0 ? UITheme.Muted : UITheme.Pink, 20);
                Text vt = UIFactory.ButtonText(vb); vt.alignment = TextAnchor.MiddleCenter;
                UIFactory.Button(minus, "Minus", "◄", () => Step(oo, -1), UITheme.Cyan, 22);
                UIFactory.Button(plus, "Plus", "►", () => Step(oo, 1), UITheme.Cyan, 22);
            }
            UpdateInfo();
        }

        void Step(GraphicsOptions.Opt o, int d)
        {
            int n = o.names.Length;
            o.Index = (o.Index + d + n) % n;
            PlayerPrefs.Save();
            GameSettings.Apply();
            Fill();
        }

        RectTransform Row(float h)
        {
            RectTransform r = UIFactory.Rect(content, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h;
            return r;
        }

        void UpdateInfo()
        {
            if (info == null) return;
            info.text = Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)) + " FPS  ·  " + DeviceProfile.RenderResolutionText;
        }

        float next;
        void Update()
        {
            if (root != null && root.activeSelf && Time.unscaledTime > next) { next = Time.unscaledTime + 0.5f; UpdateInfo(); }
            if (root != null && root.activeSelf && GInput.GetKeyDown(KeyCode.Escape) && Application.isFocused) Close();
        }

        public void Close() { if (root != null) root.SetActive(false); }

        public static bool IsOpen { get { return I != null && I.root != null && I.root.activeSelf; } }
    }

    /// <summary>Small FPS overlay (Grafik ayarları > FPS göstergesi).</summary>
    public class FpsOverlay : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject go = new GameObject("FpsOverlay"); DontDestroyOnLoad(go); go.AddComponent<FpsOverlay>(); }
        float fps, t; GUIStyle style;
        System.Collections.IEnumerator Start()
        {
            // QA: -vcGfx opens the graphics menu after the game started
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcGfx") < 0) yield break;
            while (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            GraphicsOptions.ShowFps.Index = 1;
            GraphicsMenu.Show(); Debug.Log("[Gfx] QA menu opened");
        }
        void Update() { fps = Mathf.Lerp(fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.08f); }
        void OnGUI()
        {
            UITheme.GuiFont();
            if (GraphicsOptions.ShowFps.Index == 0) return;
            if (style == null) { style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 40f), fontStyle = FontStyle.Bold }; style.normal.textColor = Color.green; }
            GUI.Label(new Rect(Screen.width * 0.5f - 200, 6, 600, 60), Mathf.RoundToInt(fps) + " FPS  ·  " + DeviceProfile.RenderResolutionText, style);
        }
    }
}
