using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Bottom-of-screen dialogue subtitles: "Speaker: line". Used for NPC speech, shop staff, heist guards, cops.
    /// Respects the ALTYAZILAR setting. A new line replaces the old one.
    /// </summary>
    public class Subtitles : MonoBehaviour
    {
        static Subtitles I;
        string who, line;
        Color whoColor = new Color(1f, 0.75f, 0.25f);
        float until;
        GUIStyle style, shadow;

        static void Ensure()
        {
            if (I != null) return;
            GameObject go = new GameObject("Subtitles");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Subtitles>();
        }

        /// <summary>Shows "who: text" at the bottom for a time based on its length.</summary>
        public static void Say(string speaker, string text, Color? color = null, float seconds = 0f)
        {
            if (!string.IsNullOrEmpty(text) && !StoryMode.InScene) TalkLog.Add(speaker, text);
            if (string.IsNullOrEmpty(text) || !GameSettings.Subtitles || StoryMode.InScene) return;   // a film scene has its own subtitles
            Ensure();
            I.who = speaker;
            I.line = text;
            I.whoColor = TalkLog.Of(speaker);
            I.until = Time.unscaledTime + (seconds > 0f ? seconds : Mathf.Clamp(2.2f + text.Length * 0.075f, 3f, 11f));
        }

        void OnGUI()
        {
            UITheme.GuiFont();
            if (line == null || Time.unscaledTime > until || StoryMode.InScene) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, wordWrap = true, richText = true, fontStyle = FontStyle.Bold };
                style.normal.textColor = Color.white;
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            }
            int fs = Mathf.Max(16, Mathf.RoundToInt(Screen.height * 0.028f * Comfort.Text));
            style.fontSize = shadow.fontSize = fs;
            float w = Screen.width * 0.7f, h = fs * 4.6f;
            // sits above the interaction prompt pill
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.84f - h, w, h);
            string hex = ColorUtility.ToHtmlStringRGB(whoColor);
            string plain = (string.IsNullOrEmpty(who) ? "" : who + ": ") + line;
            string rich = (string.IsNullOrEmpty(who) ? "" : "<color=#" + hex + ">" + who + ":</color> ") + line;
            float a = Mathf.Clamp01((until - Time.unscaledTime) * 3f);
            Color old = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), plain, shadow);
            GUI.Label(r, rich, style);
            GUI.color = old;
        }
    }
}
