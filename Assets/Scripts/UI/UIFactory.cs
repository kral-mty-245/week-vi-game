using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ViceCity
{
    public static class UITheme
    {
        public static readonly Color Ink = new Color32(6, 8, 14, 255);
        public static readonly Color Panel = new Color32(12, 16, 26, 242);
        public static readonly Color PanelSoft = new Color32(18, 23, 36, 225);
        public static readonly Color PanelLite = new Color32(28, 36, 54, 235);
        public static readonly Color Cyan = new Color32(0, 229, 255, 255);
        public static readonly Color Pink = new Color32(255, 43, 128, 255);
        public static readonly Color Amber = new Color32(255, 187, 64, 255);
        public static readonly Color Violet = new Color32(169, 72, 255, 255);
        public static readonly Color White = new Color32(245, 248, 255, 255);
        public static readonly Color Muted = new Color32(150, 163, 186, 255);
        public static readonly Color Dim = new Color32(83, 95, 115, 255);
        public static readonly Color Good = new Color32(78, 227, 142, 255);
        public static readonly Color Bad = new Color32(255, 74, 92, 255);

        private static Font body;
        private static Font display;

        public static Font Body
        {
            get
            {
                if (body == null) body = LoadFont(false);
                return body;
            }
        }

        public static Font Display
        {
            get
            {
                if (display == null) display = LoadFont(true);
                return display;
            }
        }

        /// <summary>The OnGUI screens (answers, subtitles...) use Unity's own font by default; on Linux give them the shipped one.</summary>
        public static void GuiFont() { if (GInput.Linux && GUI.skin.font != Body) GUI.skin.font = Body; }

        static Font LoadFont(bool heavy)
        {
            // Linux has none of the Windows fonts below: use the ones shipped with the game, or the texts may stay empty
            if (GInput.Linux)
            {
                Font own = Resources.Load<Font>(heavy ? "Fonts/Roboto-Bold" : "Fonts/Roboto-Regular");
                if (own != null) return own;
                Debug.LogWarning("[Font] shipped font missing");
            }
            string[] names = heavy
                ? new[] { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Semibold", "Arial" }
                : new[] { "Segoe UI", "Bahnschrift", "Tahoma", "Arial" };
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(names, 32);
                if (f != null) return f;
            }
            catch { }
            try
            {
                Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (f != null) return f;
            }
            catch { }
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }

    public static class UIFactory
    {
        private static Sprite rounded;
        private static Sprite circle;
        private static Sprite white;

        public static Canvas CreateCanvas(string name, int sortingOrder = 0)
        {
            GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortingOrder;
            CanvasScaler s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            // desktop: the Input System module also drives menus with a gamepad (d-pad / stick to move, cross to press)
            GameObject es = GInput.Mobile || GInput.Linux ? new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule))
                                          : new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            // phones: a finger wobbles more than a mouse, so a swipe must not count as a tap on whatever it started on
            if (GInput.Mobile || TouchKeyboard.Needed) es.GetComponent<EventSystem>().pixelDragThreshold = Mathf.Max(12, Mathf.RoundToInt((Screen.dpi > 0 ? Screen.dpi : 320f) * 0.06f));
        }

        public static Sprite Rounded
        {
            get
            {
                if (rounded == null) rounded = MakeRoundedSprite(64, 16, 20);
                return rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null) circle = MakeCircleSprite(64);
                return circle;
            }
        }

        public static Sprite White
        {
            get
            {
                if (white == null)
                {
                    Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    Color[] px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    t.SetPixels(px); t.Apply();
                    white = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                }
                return white;
            }
        }

        static Sprite MakeRoundedSprite(int size, int radius, int border)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = 0, dy = 0;
                    if (x < radius) dx = radius - x;
                    else if (x >= size - radius) dx = x - (size - radius - 1);
                    if (y < radius) dy = radius - y;
                    else if (y >= size - radius) dy = y - (size - radius - 1);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        static Sprite MakeCircleSprite(int size)
        {
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            float r = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size * 0.5f + 0.5f;
                    float dy = y - size * 0.5f + 0.5f;
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 1f);
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Gradient(Color top, Color bottom, bool vertical = true)
        {
            int w = vertical ? 4 : 256;
            int h = vertical ? 256 : 4;
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float f = h <= 1 ? 0 : (float)y / (h - 1);
                if (vertical) f = 1f - f;
                for (int x = 0; x < w; x++) px[y * w + x] = Color.Lerp(bottom, top, vertical ? f : 1f - (float)x / (w - 1));
            }
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Full(Transform parent, string name)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static RectTransform Place(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rt = Rect(parent, name, anchor, anchor, Vector2.zero, Vector2.zero);
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Panel(Transform parent, string name, Color color, float radius = 12f, bool sliced = true)
        {
            RectTransform rt = Full(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (radius > 0)
            {
                img.sprite = Rounded;
                img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            }
            else
            {
                img.sprite = White;
            }
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            RectTransform rt = Full(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static RawImage Raw(Transform parent, string name, Color color)
        {
            RectTransform rt = Full(parent, name);
            RawImage img = rt.gameObject.AddComponent<RawImage>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align = TextAnchor.UpperLeft, Font font = null)
        {
            RectTransform rt = Full(parent, name);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = font != null ? font : UITheme.Body;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.65f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public static Text LocalizedLabel(Transform parent, string name, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            return Label(parent, name, text, size, color, align, UITheme.Display);
        }

        public static Button Button(Transform parent, string name, string label, Action onClick, Color accent = default(Color), int size = 26)
        {
            if (accent == default(Color)) accent = UITheme.Cyan;
            RectTransform rt = Full(parent, name);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.92f);
            Button b = rt.gameObject.AddComponent<Button>();
            ColorBlock colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            colors.colorMultiplier = 1f;
            b.colors = colors;
            b.targetGraphic = bg;
            b.onClick.AddListener(() =>
            {
                if (AudioManager.I != null) AudioManager.I.UiClick();
                if (onClick != null) onClick();
            });

            Image stripe = Img(rt, "Accent", White, accent);
            RectTransform sr = stripe.rectTransform;
            sr.anchorMin = new Vector2(0, 0.18f);
            sr.anchorMax = new Vector2(0, 0.82f);
            sr.offsetMin = new Vector2(0, 0);
            sr.offsetMax = new Vector2(4, 0);
            stripe.color = accent;

            Text t = Label(rt, "Label", label, size, UITheme.White, TextAnchor.MiddleLeft, UITheme.Display);
            t.rectTransform.offsetMin = new Vector2(22, 0);
            t.rectTransform.offsetMax = new Vector2(-12, 0);
            return b;
        }

        public static Text ButtonText(Button b)
        {
            return b.GetComponentInChildren<Text>();
        }

        public static Slider Slider(Transform parent, string name, float min, float max, float value, Action<float> onChange, Color accent = default(Color))
        {
            if (accent == default(Color)) accent = UITheme.Cyan;
            RectTransform root = Full(parent, name);
            Slider s = root.gameObject.AddComponent<Slider>();
            RectTransform bg = Rect(root, "Background", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -3), new Vector2(0, 3));
            Image bgi = bg.gameObject.AddComponent<Image>();
            bgi.sprite = Rounded; bgi.type = Image.Type.Sliced; bgi.color = new Color(1, 1, 1, 0.1f);
            RectTransform fillArea = Rect(root, "Fill Area", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -3), new Vector2(0, 3));
            RectTransform fill = Full(fillArea, "Fill");
            Image fi = fill.gameObject.AddComponent<Image>();
            fi.sprite = Rounded; fi.type = Image.Type.Sliced; fi.color = accent;
            RectTransform handleArea = Rect(root, "Handle Slide Area", Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            RectTransform handle = Full(handleArea, "Handle");
            handle.sizeDelta = new Vector2(20, 20);
            Image hi = handle.gameObject.AddComponent<Image>();
            hi.sprite = Circle; hi.color = UITheme.White;
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.value = value;
            if (onChange != null) s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        /// <summary>Puts the cursor in a text box (on a touch board: opens the on-screen keyboard for it).</summary>
        public static void Focus(InputField f)
        {
            if (f is TouchField) { TouchKeyboard.Open(f); return; }
            f.Select(); f.ActivateInputField();
        }

        public static InputField Input(Transform parent, string name, string placeholderText, string value, int limit = 18)
        {
            RectTransform root = Full(parent, name);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.sprite = Rounded; bg.type = Image.Type.Sliced; bg.color = Tabela.On ? new Color(0.10f, 0.15f, 0.27f, 1f) : new Color(1, 1, 1, 0.08f);
            InputField f = TouchKeyboard.Needed ? root.gameObject.AddComponent<TouchField>() : root.gameObject.AddComponent<InputField>();

            Text text = Label(root, "Text", value, 26, UITheme.White, TextAnchor.MiddleLeft);
            text.rectTransform.offsetMin = new Vector2(18, 0);
            text.rectTransform.offsetMax = new Vector2(-18, 0);
            text.supportRichText = false;

            Text ph = Label(root, "Placeholder", placeholderText, 26, UITheme.Dim, TextAnchor.MiddleLeft);
            ph.rectTransform.offsetMin = new Vector2(18, 0);
            ph.rectTransform.offsetMax = new Vector2(-18, 0);
            ph.fontStyle = FontStyle.Italic;

            f.textComponent = text;
            f.placeholder = ph;
            f.targetGraphic = bg;
            f.characterLimit = limit;
            f.lineType = InputField.LineType.SingleLine;
            f.contentType = InputField.ContentType.Standard;
            f.caretColor = UITheme.Cyan;
            f.customCaretColor = true;
            f.text = value;
            return f;
        }

        public static RectTransform ScrollList(Transform parent, string name, out ScrollRect scroll)
        {
            RectTransform root = Full(parent, name);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Full(root, "Viewport");
            Image vp = viewport.gameObject.AddComponent<Image>();
            vp.color = new Color(0, 0, 0, 0.01f);
            // A stencil Mask with a ~transparent graphic clips everything (the alpha is quantised to 0 and discarded),
            // which is why the phone and shop lists were empty. RectMask2D has no such problem.
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Rect(viewport, "Content", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0, 0);
            VerticalLayoutGroup vl = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.childAlignment = TextAnchor.UpperLeft;
            vl.spacing = 10;
            vl.padding = new RectOffset(8, 8, 8, 8);
            // Rows size themselves through their LayoutElement; with childControlHeight=false every row collapsed to
            // height 0 and the phone/shop lists looked empty.
            vl.childControlHeight = true;
            vl.childControlWidth = true;
            vl.childForceExpandHeight = false;
            vl.childForceExpandWidth = true;
            ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 34f;
            return content;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
            }
        }

        public static CanvasGroup Group(GameObject go)
        {
            CanvasGroup g = go.GetComponent<CanvasGroup>();
            if (g == null) g = go.AddComponent<CanvasGroup>();
            return g;
        }

        public static void SetActive(CanvasGroup g, bool active)
        {
            g.alpha = active ? 1 : 0;
            g.interactable = active;
            g.blocksRaycasts = active;
            g.gameObject.SetActive(active);
        }

        public static string Money(float value)
        {
            return "$" + Mathf.FloorToInt(value).ToString("N0");
        }

        public static string Clock(float hour)
        {
            int h = Mathf.FloorToInt(hour) % 24;
            int m = Mathf.FloorToInt((hour - Mathf.Floor(hour)) * 60f);
            return h.ToString("00") + ":" + m.ToString("00");
        }

        public static string Stars(int count)
        {
            if (count <= 0) return "";
            return new string('★', Mathf.Clamp(count, 0, 5));
        }
    }
}
