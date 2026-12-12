using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>5.0: black fade and "skip" button shared by the two openings (waking up in Los Angeles, the bench in Ortaköy).</summary>
    public class IntroSkip : MonoBehaviour
    {
        Image black; GameObject button; float shownAt; bool pressed;

        public static IntroSkip Show(float startBlack)
        {
            RectTransform r = UIFactory.Full(GameManager.I.UI.ScreenCanvas.transform, "IntroSkip");
            IntroSkip s = r.gameObject.AddComponent<IntroSkip>();
            s.black = r.gameObject.AddComponent<Image>();
            s.black.color = new Color(0f, 0f, 0f, startBlack); s.black.raycastTarget = false;
            Button b = UIFactory.Button(r, "Skip", GInput.Mobile ? "ATLA  ▶▶" : "[ENTER]  ATLA", () => s.pressed = true, UITheme.Cyan, 20);
            RectTransform br = b.GetComponent<RectTransform>();
            br.anchorMin = br.anchorMax = new Vector2(1f, 0f); br.pivot = new Vector2(1f, 0f);
            br.anchoredPosition = new Vector2(-36f, 36f); br.sizeDelta = new Vector2(230f, 58f);
            s.button = b.gameObject;
            s.button.SetActive(!GInput.Mobile);   // phones already have the GEÇ button of the touch controls (Escape)
            s.shownAt = Time.unscaledTime;
            return s;
        }

        public float Black { set { black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(value)); } }

        /// <summary>True once the player asked to skip (keys are ignored for a moment: the menu click must not count).</summary>
        public bool Pressed
        {
            get
            {
                if (Time.unscaledTime - shownAt > 0.5f && (GInput.GetKeyDown(KeyCode.Return) || GInput.GetKeyDown(KeyCode.KeypadEnter) || GInput.GetKeyDown(KeyCode.Space)
                    || GInput.GetKeyDown(KeyCode.Escape) || GInput.GetKeyDown(KeyCode.E) || ReplyPrompt.PadPressed(0))) pressed = true;
                return pressed;
            }
        }
        public void HideButton() { if (button != null) button.SetActive(false); }
        public void Press() { pressed = true; }   // QA
        public void Close() { if (this != null) Destroy(gameObject); }
    }
}
