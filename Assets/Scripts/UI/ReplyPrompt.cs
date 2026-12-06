using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.10: when someone in the street talks to the player, three small optional answers appear at the bottom right
    /// (Y / U / I on the keyboard, tap on a phone). Ignoring them is fine: they fade out after a few seconds.
    /// </summary>
    public class ReplyPrompt : MonoBehaviour
    {
        static ReplyPrompt I;
        static readonly KeyCode[] Keys = { KeyCode.Y, KeyCode.U, KeyCode.I };
        static readonly string[] KeyNames = { "Y", "U", "I" };
        static readonly Color[] Tints = { new Color32(0, 229, 255, 255), new Color32(255, 70, 90, 255), new Color32(150, 163, 186, 255) };

        string[] labels;
        Action<int> onPick;
        UnityEngine.Object owner;
        float until, shownAt;
        GUIStyle box, keyStyle;
        Texture2D bg;

        public static bool Open { get { return I != null && I.labels != null && Time.unscaledTime < I.until; } }

        /// <summary>Offers three answers; onPick(0..2) runs when the player picks one. owner: the speaker (the offer dies with it).</summary>
        public static void Offer(UnityEngine.Object owner, string a, string b, string c, Action<int> onPick, float seconds = 6f)
        {
            if (I == null)
            {
                GameObject go = new GameObject("ReplyPrompt");
                DontDestroyOnLoad(go);
                I = go.AddComponent<ReplyPrompt>();
            }
            I.labels = new[] { a, b, c };
            I.onPick = onPick;
            I.owner = owner;
            I.shownAt = Time.unscaledTime;
            I.until = Time.unscaledTime + seconds;
        }

        /// <summary>QA: picks an answer as if the player pressed its key.</summary>
        public static void QaPick(int i) { if (Open) I.Pick(i); }

        public static void Close(UnityEngine.Object owner = null)
        {
            if (I == null || (owner != null && I.owner != owner)) return;
            I.labels = null; I.onPick = null;
        }

        void Pick(int i)
        {
            Action<int> cb = onPick;
            labels = null; onPick = null;
            if (cb != null) cb(i);
        }

        void Update()
        {
            if (labels == null) return;
            if (Time.unscaledTime > until || owner == null || GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) { labels = null; onPick = null; return; }
            if (Time.unscaledTime - shownAt < 0.15f) return;
            for (int i = 0; i < 3; i++) if (GInput.GetKeyDown(Keys[i])) { Pick(i); return; }
        }

        void OnGUI()
        {
            if (labels == null || Time.unscaledTime > until) return;
            if (box == null)
            {
                bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.05f, 0.07f, 0.11f, 0.78f)); bg.Apply();
                box = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false };
                box.normal.background = bg; box.normal.textColor = Color.white;
                box.padding = new RectOffset(8, 8, 2, 2);
                keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            bool touch = GInput.Mobile;
            int fs = Mathf.Max(touch ? 15 : 12, Mathf.RoundToInt(Screen.height * (touch ? 0.026f : 0.019f)));
            box.fontSize = keyStyle.fontSize = fs;
            float h = fs * 1.9f, w = Mathf.Max(fs * 13f, Screen.width * 0.17f), gap = fs * 0.3f;
            float x = Screen.width - w - Screen.width * 0.015f;
            float y0 = Screen.height * 0.86f - 3f * (h + gap);
            float a = Mathf.Clamp01((until - Time.unscaledTime) * 2f) * Mathf.Clamp01((Time.unscaledTime - shownAt) * 6f);
            Color old = GUI.color;
            for (int i = 0; i < 3; i++)
            {
                Rect r = new Rect(x, y0 + i * (h + gap), w, h);
                GUI.color = new Color(1f, 1f, 1f, a);
                string text = (touch ? "" : "      ") + labels[i];
                if (GUI.Button(r, touch ? "  " + labels[i] : text, box)) { GUI.color = old; Pick(i); return; }
                if (!touch)
                {
                    Color t = Tints[i]; t.a = a;
                    GUI.color = t;
                    GUI.Label(new Rect(r.x + 4f, r.y, fs * 1.6f, h), "[" + KeyNames[i] + "]", keyStyle);
                }
                // colour bar on the left edge
                Color bar = Tints[i]; bar.a = a;
                GUI.color = bar;
                GUI.DrawTexture(new Rect(r.x, r.y, 3f, h), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
    }
}
