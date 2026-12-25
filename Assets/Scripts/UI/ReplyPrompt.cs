using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// When someone in the street talks back, the game slows down and three answers appear in the middle of the screen
    /// (Y / U / I on the keyboard, X-Y-B / square-triangle-circle on a pad, tap on a phone). Ignoring them is fine.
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

        float prevScale = 1f;
        bool slowed;

        // ------------------------------------------------------------------ gamepad glyphs (shared with CharacterSwitch)
        /// <summary>Choice i on a pad: 0 = west (X / square), 1 = north (Y / triangle), 2 = east (B / circle).</summary>
        public static string PadGlyph(int i)
        {
            PadSupport.Style st = WheelSupport.On ? (WheelSupport.Signs ? PadSupport.Style.PS : PadSupport.Style.Xbox) : PadSupport.Current;
            if (st == PadSupport.Style.PS) return i == 0 ? "□" : i == 1 ? "△" : "○";
            if (st == PadSupport.Style.Switch) return i == 0 ? "Y" : i == 1 ? "X" : "A";
            return i == 0 ? "X" : i == 1 ? "Y" : "B";
        }
        public static Color PadColor(int i)
        {
            if (WheelSupport.On ? WheelSupport.Signs : PadSupport.Current == PadSupport.Style.PS) return i == 0 ? new Color(0.95f, 0.5f, 0.8f) : i == 1 ? new Color(0.3f, 0.9f, 0.75f) : new Color(1f, 0.35f, 0.35f);
            return i == 0 ? new Color(0.68f, 0.85f, 1f) : i == 1 ? new Color(1f, 0.93f, 0.55f) : new Color(1f, 0.66f, 0.64f);
        }
        public static bool PadPressed(int i)
        {
            if (WheelSupport.Answer(i)) return true;
            UnityEngine.InputSystem.Gamepad g = GInput.Mobile ? null : UnityEngine.InputSystem.Gamepad.current;
            if (g == null) return false;
            return (i == 0 ? g.buttonWest : i == 1 ? g.buttonNorth : g.buttonEast).wasPressedThisFrame;
        }

        void SlowDown()
        {
            if (slowed || GameManager.I == null || GameManager.I.OnlineMode || Time.timeScale <= 0.01f) return;
            prevScale = Time.timeScale; slowed = true;
            Time.timeScale = Mathf.Min(prevScale, 0.3f);
        }
        void Restore()
        {
            if (!slowed) return;
            slowed = false;
            if (GameManager.I != null && GameManager.I.Phase == GamePhase.Playing && !GameManager.I.IsModalOpen && Time.timeScale > 0.01f) Time.timeScale = prevScale < 0.31f ? 1f : prevScale;
        }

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
            I.labels = c == null ? new[] { a, b } : new[] { a, b, c };
            I.onPick = onPick;
            I.owner = owner;
            I.shownAt = Time.unscaledTime;
            I.until = Time.unscaledTime + seconds * (GInput.Mobile ? 1.5f : 1f);   // a finger needs longer than a key
            I.SlowDown();
        }

        // ------------------------------------------------------------------ taps (7.5.1)
        // Drawn buttons (GUI.Button) wait for mouse events. A smart board on Linux sends real touches and no mouse, so nothing
        // happened there. This reads every finger itself: also the second one while the first holds the stick.
        static int tapFrame = -1;
        /// <summary>A drawn button that also answers to a finger.</summary>
        public static bool TapButton(Rect r, GUIContent c, GUIStyle s) { bool hit = GUI.Button(r, c, s); return Tapped(r) || hit; }
        public static bool Tapped(Rect r)
        {
            if (Event.current.type != EventType.Repaint || tapFrame == Time.frameCount) return false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i); if (t.phase != TouchPhase.Began) continue;
                Vector2 p = GUI.matrix.inverse.MultiplyPoint3x4(new Vector3(t.position.x, Screen.height - t.position.y, 0f));
                if (r.Contains(p)) { tapFrame = Time.frameCount; Debug.Log("[Dokunma] " + t.position + " -> " + p + " kutu " + r); return true; }
            }
            return false;
        }

        /// <summary>QA: picks an answer as if the player pressed its key.</summary>
        public static void QaPick(int i) { if (Open) I.Pick(i); }

        public static void Close(UnityEngine.Object owner = null)
        {
            if (I == null || (owner != null && I.owner != owner)) return;
            I.labels = null; I.onPick = null;
            I.Restore();
        }

        void Pick(int i)
        {
            Action<int> cb = onPick; Debug.Log("[Cevap] " + i + " " + (labels != null && i < labels.Length ? labels[i] : ""));
            labels = null; onPick = null;
            Restore();
            if (cb != null) cb(i);
        }

        void Update()
        {
            if (labels == null) return;
            if (Time.unscaledTime > until || owner == null || GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) { labels = null; onPick = null; Restore(); return; }
            if (Time.unscaledTime - shownAt < 0.15f) return;
            for (int i = 0; i < labels.Length; i++) if (GInput.GetKeyDown(Keys[i]) || PadPressed(i)) { Pick(i); return; }
        }

        Rect area;
        /// <summary>Touch: is this screen point (origin bottom left) on an answer? The stick and the camera leave it alone.</summary>
        public static bool Hit(Vector2 screen) { return Open && I.area.Contains(new Vector2(screen.x, Screen.height - screen.y)); }

        void OnGUI()
        {
            UITheme.GuiFont();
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
            int fs = Mathf.Max(touch ? 16 : 14, Mathf.RoundToInt(Screen.height * (touch ? 0.03f : 0.024f)));
            box.fontSize = keyStyle.fontSize = fs;
            // three answers side by side, low in the middle of the screen
            float h = fs * (touch ? 3.2f : 2.4f), gap = fs * 0.6f, w = Mathf.Min(Mathf.Max(fs * 11f, Screen.width * 0.2f), (Screen.width * 0.92f - 2f * gap) / 3f);
            int n = labels.Length;
            float x0 = (Screen.width - (n * w + (n - 1) * gap)) * 0.5f;
            float y = Screen.height * (touch ? 0.4f : 0.7f);   // touch: above the round buttons, or the third answer also pressed KOŞ / ŞARJÖR
            area = new Rect(x0, y, n * w + (n - 1) * gap, h);
            bool pad = !touch && (GInput.PadConnected || WheelSupport.On);
            float a = Mathf.Clamp01((until - Time.unscaledTime) * 2f) * Mathf.Clamp01((Time.unscaledTime - shownAt) * 6f);
            Color old = GUI.color;
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(x0 + i * (w + gap), y, w, h);
                GUI.color = new Color(1f, 1f, 1f, a);
                string text = (touch ? "" : pad ? "         " : "      ") + labels[i];
                if (TapButton(r, new GUIContent(touch ? "  " + labels[i] : text), box)) { GUI.color = old; Pick(i); return; }
                if (!touch)
                {
                    Color t = pad ? PadColor(i) : Tints[i]; t.a = a;
                    GUI.color = t;
                    GUI.Label(new Rect(r.x + 4f, r.y, fs * (pad ? 2.6f : 1.6f), h), pad ? "<size=" + Mathf.RoundToInt(fs * ("□△○".Contains(PadGlyph(i)) ? 1.7f : 1f)) + ">" + PadGlyph(i) + "</size>" : "[" + KeyNames[i] + "]", keyStyle);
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
