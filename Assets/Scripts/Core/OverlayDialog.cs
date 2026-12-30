using System;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// A big modal box on its own top canvas (works in the menu and in game): title, text, an optional text field and
    /// up to three buttons. Used by invite links (account creation, "join this room?") and WeeK Browser's safety check.
    /// </summary>
    public class OverlayDialog : MonoBehaviour
    {
        static OverlayDialog inst;
        GameObject canvasGo;
        Text title, body;
        InputField input;
        GameObject inputBox, buttons;

        public static bool IsOpen { get { return inst != null && inst.canvasGo != null && inst.canvasGo.activeSelf; } }

        public struct Choice
        {
            public string label; public Color color; public Action run;
            public Choice(string l, Color c, Action r) { label = l; color = c; run = r; }
        }

        /// <summary>Shows the box. inputValue != null adds a text field; read it with <see cref="InputText"/> inside a choice.</summary>
        public static void Show(string heading, string text, string inputPlaceholder, string inputValue, params Choice[] choices)
        {
            if (inst == null)
            {
                GameObject go = new GameObject("OverlayDialog");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<OverlayDialog>();
            }
            inst.Open(heading, text, inputPlaceholder, inputValue, choices);
        }

        public static string InputText { get { return inst != null && inst.input != null ? inst.input.text.Trim() : ""; } }

        public static void Close() { if (inst != null && inst.canvasGo != null) inst.canvasGo.SetActive(false); }

        void Open(string heading, string text, string ph, string value, Choice[] choices)
        {
            Build();
            canvasGo.SetActive(true);
            title.text = heading;
            body.text = text;
            inputBox.SetActive(value != null);
            if (value != null)
            {
                input.text = value;
                ((Text)input.placeholder).text = ph ?? "";
                UIFactory.Focus(input);
            }
            foreach (Transform c in buttons.transform) Destroy(c.gameObject);
            foreach (Choice ch in choices)
            {
                Choice cc = ch;
                UIFactory.Button(buttons.transform, "B", cc.label, () => { if (cc.run != null) cc.run(); }, cc.color, 28);
            }
        }

        void Build()
        {
            if (canvasGo != null) return;
            canvasGo = new GameObject("OverlayCanvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas cv = canvasGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 950;
            CanvasScaler sc = canvasGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;
            RectTransform dim = UIFactory.Rect(root, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            RectTransform box = UIFactory.Panel(root, "Box", new Color(0.05f, 0.07f, 0.12f, 0.98f), 18f);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(1200f, 660f);
            box.anchoredPosition = Vector2.zero;
            title = UIFactory.Label(box, "Title", "", 64, UITheme.Amber, TextAnchor.UpperCenter, UITheme.Display);
            Place(title.rectTransform, 30f, 90f);
            body = UIFactory.Label(box, "Body", "", 32, Color.white, TextAnchor.UpperCenter);
            Place(body.rectTransform, 130f, 250f);
            RectTransform ib = UIFactory.Rect(box, "InputBox", new Vector2(0.2f, 1f), new Vector2(0.8f, 1f), new Vector2(0f, -470f), new Vector2(0f, -396f));
            input = UIFactory.Input(ib, "Input", "", "", 16);
            inputBox = ib.gameObject;
            RectTransform br = UIFactory.Rect(box, "Buttons", new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Vector2(0f, 40f), new Vector2(0f, 130f));
            HorizontalLayoutGroup h = br.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 30f; h.childForceExpandWidth = true; h.childForceExpandHeight = true; h.childControlWidth = true; h.childControlHeight = true;
            buttons = br.gameObject; Tabela.Keep(box.gameObject);
        }

        static void Place(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(0.05f, 1f); r.anchorMax = new Vector2(0.95f, 1f);
            r.offsetMin = new Vector2(0f, -top - height); r.offsetMax = new Vector2(0f, -top);
        }
    }
}
