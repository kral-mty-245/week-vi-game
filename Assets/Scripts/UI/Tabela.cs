using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ViceCity
{
    /// <summary>7.11: the look of the new menus: navy boards with a thin teal rim, thick yellow, cream, red and slate buttons, narrow bold letters.
    /// It can be switched off in the settings, then the menus of 7.10 come back.</summary>
    public static class Tabela
    {
        static int on = -1;
        public static bool On { get { if (on < 0) on = PlayerPrefs.GetInt("vc_menu_style", 1); return on == 1; } set { on = value ? 1 : 0; PlayerPrefs.SetInt("vc_menu_style", on); PlayerPrefs.Save(); } }

        public static readonly Color Navy = new Color32(12, 20, 35, 247), Deep = new Color32(7, 12, 22, 235), Rim = new Color32(39, 96, 116, 255);
        public static readonly Color YellowC = new Color32(255, 194, 26, 255), CreamC = new Color32(255, 243, 220, 255), RedC = new Color32(226, 57, 46, 255), SlateC = new Color32(36, 53, 80, 255), GreenC = new Color32(47, 168, 92, 255);
        public static readonly Color Ink = new Color32(24, 17, 8, 255), Soft = new Color32(173, 188, 211, 255);
        public enum Tone { Yellow, Cream, Red, Slate, Green }
        static Color Fill(Tone t) { return t == Tone.Yellow ? YellowC : t == Tone.Cream ? CreamC : t == Tone.Red ? RedC : t == Tone.Green ? GreenC : SlateC; }
        static Color Edge(Tone t) { Color c = Fill(t); return t == Tone.Cream ? (Color)new Color32(196, 172, 128, 255) : new Color(c.r * 0.56f, c.g * 0.52f, c.b * 0.5f, 1f); }
        public static Color TextOn(Tone t) { return t == Tone.Yellow || t == Tone.Cream ? Ink : Color.white; }

        // ------------------------------------------------------------------ pictures
        static Texture2D icons; static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        public static Texture2D Pic(string name) { Texture2D t; if (!pics.TryGetValue(name, out t) || t == null) pics[name] = t = Resources.Load<Texture2D>("Menu/" + name); return t; }
        /// <summary>0 globe, 1 star burst, 2 ticket, 3 film, 4 disk, 5 gear, 6 calendar, 7 news, 8 exit, 9 star, 10 person, 11 people, 12 message, 13 money, 14 city, 15 book, 16 back, 17 again, 18 gift, 19 car, 20 tick, 21 play, 22 speaker, 23 warning.</summary>
        public static RawImage Icon(Transform parent, int i, Color tint)
        {
            RawImage r = UIFactory.Raw(parent, "Icon", tint); if (icons == null) icons = Pic("ikonlar"); r.texture = icons; r.uvRect = new Rect(i % 8 / 8f, 1f - (i / 8 + 1) / 4f, 1f / 8f, 1f / 4f); return r;
        }

        // ------------------------------------------------------------------ places: design pixels of a 1920 x 1080 picture, from a corner
        public static RectTransform At(Transform p, string name, float x, float y, float w, float h) { return Corner(p, name, new Vector2(0f, 1f), x, -y, w, h); }
        public static RectTransform Corner(Transform p, string name, Vector2 corner, float x, float y, float w, float h)
        {
            RectTransform r = UIFactory.Rect(p, name, corner, corner, Vector2.zero, Vector2.zero); r.pivot = corner; r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, y); return r;
        }
        public static void Fit(RectTransform r, float l, float b, float rt, float t) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t); }

        // ------------------------------------------------------------------ parts
        const float Narrow = 0.84f;
        /// <summary>Narrow bold letters that fill the given frame.</summary>
        public static Text Txt(Transform parent, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool heavy = true)
        {
            RectTransform box = UIFactory.Full(parent, "Yazi"); Text t = UIFactory.Label(box, "T", text, size, c, align, heavy ? UITheme.Display : UITheme.Body);
            if (heavy) { float k = (1f / Narrow - 1f) * 0.5f; t.rectTransform.anchorMin = new Vector2(-k, 0f); t.rectTransform.anchorMax = new Vector2(1f + k, 1f); t.rectTransform.localScale = new Vector3(Narrow, 1f, 1f); }
            if (c.grayscale < 0.3f) { Shadow s = t.GetComponent<Shadow>(); if (s != null) s.enabled = false; } return t;
        }
        public static RectTransform Box(Text t) { return (RectTransform)t.transform.parent; }

        public static RectTransform Board(Transform parent, string name, Color fill, bool rim = true)
        {
            RectTransform r = UIFactory.Full(parent, name); Image a = r.gameObject.AddComponent<Image>(); a.sprite = UIFactory.Rounded; a.type = Image.Type.Sliced; a.pixelsPerUnitMultiplier = 0.75f; a.color = rim ? Rim : fill;
            if (rim) { Image f = UIFactory.Img(r, "Ic", UIFactory.Rounded, new Color(fill.r, fill.g, fill.b, 1f)); f.type = Image.Type.Sliced; f.pixelsPerUnitMultiplier = 0.8f; Fit(f.rectTransform, 3f, 3f, 3f, 3f); } return r;
        }

        public static Button Btn(Transform parent, string name, int icon, string label, Tone tone, Action click, int size = 34, TextAnchor align = TextAnchor.MiddleCenter)
        {
            RectTransform r = UIFactory.Full(parent, name); Image bg = r.gameObject.AddComponent<Image>(); bg.sprite = UIFactory.Rounded; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 0.8f; bg.color = Fill(tone);
            Shadow e = r.gameObject.AddComponent<Shadow>(); e.effectColor = Edge(tone); e.effectDistance = new Vector2(0f, -7f); e.useGraphicAlpha = true;
            Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = bg; Tint(b); b.onClick.AddListener(() => { if (AudioManager.I != null) AudioManager.I.UiClick(); if (click != null) click(); }); r.gameObject.AddComponent<TabelaMark>();
            Color ink = TextOn(tone); float left = 18f;
            if (icon >= 0)
            {
                float s = size * 1.32f; RawImage i = Icon(r, icon, ink); RectTransform ir = i.rectTransform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0f, 0.5f); ir.sizeDelta = new Vector2(s, s); ir.anchoredPosition = new Vector2(label.Length == 0 ? 0f : 20f, 0f); left = 20f + s + 10f;
                if (label.Length == 0) { ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 0.5f); }
            }
            Text t = Txt(r, label, size, ink, align); Fit(Box(t), left, 2f, 16f, 2f); t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size; t.verticalOverflow = VerticalWrapMode.Truncate; return b;
        }
        static void Tint(Button b)
        {
            ColorBlock c = b.colors; c.normalColor = Color.white; c.highlightedColor = Color.white; c.selectedColor = Color.white; c.pressedColor = new Color(0.86f, 0.86f, 0.86f); c.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f); c.colorMultiplier = 1f; b.colors = c;
        }

        // ------------------------------------------------------------------ older screens get the same clothes
        static bool Near(Color a, Color b) { return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.03f; }
        public static void Dress(Transform root)
        {
            if (!On || root == null) return;
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                if (b.GetComponent<TabelaMark>() != null) continue; b.gameObject.AddComponent<TabelaMark>(); Transform acc = b.transform.Find("Accent"); Image bg = b.targetGraphic as Image; if (acc == null || bg == null) continue;
                Image ai = acc.GetComponent<Image>(); Color a = ai != null ? ai.color : Color.white; acc.gameObject.SetActive(false); Text t = b.GetComponentInChildren<Text>(true); bool rich = t != null && t.text.Contains("<color");
                Tone tone = rich ? Tone.Slate : Near(a, UITheme.Bad) || Near(a, UITheme.Pink) ? Tone.Red : Near(a, UITheme.Good) || Near(a, UITheme.Amber) ? Tone.Yellow : Near(a, UITheme.Cyan) ? Tone.Cream : Tone.Slate;
                bg.sprite = UIFactory.Rounded; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 0.85f; bg.color = Fill(tone); Shadow e = b.gameObject.AddComponent<Shadow>(); e.effectColor = Edge(tone); e.effectDistance = new Vector2(0f, -5f); Tint(b);
                if (t != null) { t.color = TextOn(tone); t.alignment = t.alignment == TextAnchor.MiddleLeft ? TextAnchor.MiddleCenter : t.alignment; if (t.rectTransform.offsetMin.x == 22f) { t.rectTransform.offsetMin = new Vector2(10f, 2f); t.rectTransform.offsetMax = new Vector2(-10f, -2f); } Shadow s = t.GetComponent<Shadow>(); if (s != null) s.enabled = TextOn(tone) != Ink; }
            }
            foreach (Image i in root.GetComponentsInChildren<Image>(true))
            {
                if (i.name != "Card" && i.name != "Box" && i.name != "Players" && i.name != "Friends" || i.GetComponent<TabelaMark>() != null) continue; i.gameObject.AddComponent<TabelaMark>();
                i.color = new Color(Navy.r, Navy.g, Navy.b, 0.98f); Outline o = i.gameObject.AddComponent<Outline>(); o.effectColor = Rim; o.effectDistance = new Vector2(3f, 3f);
            }
            foreach (Text t in root.GetComponentsInChildren<Text>(true)) if ((t.name == "Title" || t.name == "Head") && Near(t.color, UITheme.Cyan)) t.color = YellowC;
        }
        /// <summary>Keeps dressing: rows of these screens are made again and again.</summary>
        public static void Keep(GameObject root) { if (On && root != null && root.GetComponent<TabelaKeeper>() == null) root.AddComponent<TabelaKeeper>(); }
    }

    public class TabelaKeeper : MonoBehaviour
    {
        float at;
        void OnEnable() { at = 0f; }
        void LateUpdate() { if (Time.unscaledTime < at) return; at = Time.unscaledTime + 0.15f; Tabela.Dress(transform); }
    }

    /// <summary>A dressed button: it grows a little under the mouse or the pad's choice.</summary>
    public class TabelaMark : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        bool over; float k; Button b;
        void Awake() { b = GetComponent<Button>(); }
        public void OnPointerEnter(PointerEventData e) { if (!over && b != null && b.interactable && AudioManager.I != null) AudioManager.I.UiHover(); over = true; }
        public void OnPointerExit(PointerEventData e) { over = false; }
        public void OnSelect(BaseEventData e) { over = true; }
        public void OnDeselect(BaseEventData e) { over = false; }
        void OnDisable() { over = false; k = 0f; if (b != null) transform.localScale = Vector3.one; }
        void Update()
        {
            if (b == null) return; float want = over && b.interactable ? 1f : 0f; if (k == want) return; k = Mathf.MoveTowards(k, want, Time.unscaledDeltaTime * 9f); transform.localScale = Vector3.one * (1f + 0.025f * k);
        }
    }

    /// <summary>Behind the new menu: the three cities from above, one after another. A film where the device can play it, otherwise pictures that move slowly.</summary>
    public class MenuFilm : MonoBehaviour
    {
        static readonly string[] Stills = { "sehir_la", "sehir_ortakoy", "sehir_nomi" };
        RawImage a, b, film; VideoPlayer vp; RenderTexture rt; float t; int at; bool ready, failed; static bool Pictures { get { return GInput.Light || GInput.Linux || PhoneGuard.Weak; } }

        public static MenuFilm Build(Transform parent)
        {
            RectTransform r = UIFactory.Full(parent, "Film"); Image black = r.gameObject.AddComponent<Image>(); black.color = new Color(0.05f, 0.09f, 0.15f); black.raycastTarget = false; r.gameObject.AddComponent<RectMask2D>(); MenuFilm m = r.gameObject.AddComponent<MenuFilm>();
            m.a = UIFactory.Raw(r, "A", Color.white); m.b = UIFactory.Raw(r, "B", new Color(1f, 1f, 1f, 0f)); m.film = UIFactory.Raw(r, "V", new Color(1f, 1f, 1f, 0f)); return m;
        }
        void OnEnable() { t = 0f; ready = false; if (a != null) StartCoroutine(Begin()); }
        void OnDisable() { StopAllCoroutines(); ready = false; if (film != null) film.color = new Color(1f, 1f, 1f, 0f); if (vp != null) { vp.Stop(); Destroy(vp); vp = null; } if (rt != null) { rt.Release(); Destroy(rt); rt = null; } }

        IEnumerator Begin()
        {
            Put(a, at); yield return null; if (Pictures || failed) yield break;
            string p = System.IO.Path.Combine(System.IO.Path.Combine(Application.streamingAssetsPath, "Videos"), GInput.Linux && Application.platform == RuntimePlatform.LinuxPlayer ? "menu_sehirler.webm" : "menu_sehirler.mp4");
            if (Application.platform != RuntimePlatform.Android && !System.IO.File.Exists(p)) yield break;
            rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32); rt.Create(); film.texture = rt; vp = gameObject.AddComponent<VideoPlayer>(); vp.playOnAwake = false; vp.source = VideoSource.Url; vp.url = VideoScreen.LocalUrl(p); vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rt; vp.audioOutputMode = VideoAudioOutputMode.None; vp.isLooping = true; vp.skipOnDrop = true; vp.errorReceived += (v, m) => { failed = true; Debug.LogWarning("[Menu] film: " + m); }; vp.Prepare();
            float w = 0f; while (vp != null && !vp.isPrepared && !failed && w < 12f) { w += Time.unscaledDeltaTime; yield return null; } if (vp == null || failed || !vp.isPrepared) yield break;
            vp.Play(); while (vp != null && vp.frame < 2 && !failed) yield return null; ready = !failed;
        }
        void Put(RawImage r, int i) { r.texture = Tabela.Pic(Stills[i % Stills.Length]); r.enabled = r.texture != null; }
        void Cover(RawImage r, float tex, float zoom, float drift)
        {
            Rect s = ((RectTransform)transform).rect; if (s.height < 1f) return; float k = s.width / s.height / tex, w = 1f / zoom, h = 1f / zoom; if (k > 1f) h /= k; else w *= k; r.uvRect = new Rect((1f - w) * (0.5f + drift), (1f - h) * 0.5f, w, h);
        }
        void Update()
        {
            float dt = Time.unscaledDeltaTime; if (ready) { Color c = film.color; c.a = Mathf.MoveTowards(c.a, 1f, dt * 1.2f); film.color = c; Cover(film, 16f / 9f, 1f, 0f); if (c.a >= 1f) { a.enabled = b.enabled = false; return; } }
            t += dt; const float Len = 11f, Fade = 1.6f; if (t >= Len) { t -= Len; at = (at + 1) % Stills.Length; Put(a, at); b.color = new Color(1f, 1f, 1f, 0f); }
            Cover(a, 16f / 9f, 1.08f + t * 0.008f, -0.3f + t * 0.03f); float f = Mathf.Clamp01((t - (Len - Fade)) / Fade); if (f > 0f) { if (b.color.a == 0f) Put(b, at + 1); b.color = new Color(1f, 1f, 1f, f); Cover(b, 16f / 9f, 1.08f, -0.3f); }
        }
    }
}
