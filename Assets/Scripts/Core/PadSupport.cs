using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace ViceCity
{
    /// <summary>
    /// Controller support on PC: PlayStation, Xbox and Switch pads.
    /// Asks once per connection whether to switch to that pad's button style, then shows its button names in prompts,
    /// drives rumble, the DualShock light bar, and a stick-driven cursor in menus / the phone.
    /// </summary>
    public class PadSupport : MonoBehaviour
    {
        public enum Style { None = 0, PS = 1, Xbox = 2, Switch = 3 }

        public static PadSupport I;
        public static Style Current
        {
            get { return (Style)PlayerPrefs.GetInt("vc_padstyle", PlayerPrefs.GetInt("vc_psmode", 0)); }
            set { PlayerPrefs.SetInt("vc_padstyle", (int)value); PlayerPrefs.Save(); }
        }
        /// <summary>Kept for older callers: true while any pad style is on.</summary>
        public static bool PsMode { get { return Current != Style.None; } set { Current = value ? Detect(Gamepad.current) : Style.None; } }
        /// <summary>Pad button names are shown while a style is on and a gamepad is connected.</summary>
        public static bool ShowPs { get { return Current != Style.None && Gamepad.current != null && !GInput.Mobile; } }

        public static Style Detect(Gamepad g)
        {
            if (g == null) return Style.None;
            if (g is DualShockGamepad) return Style.PS;
            string n = ((g.layout ?? "") + " " + (g.name ?? "") + " " + (g.description.product ?? "")).ToLowerInvariant();
            if (n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("playstation")) return Style.PS;
            if (n.Contains("switch") || n.Contains("nintendo") || n.Contains("joy-con") || n.Contains("joycon")) return Style.Switch;
            return Style.Xbox;   // XInput (Xbox 360 / One / Series) and every other generic pad
        }

        public static string StyleName(Style s)
        {
            switch (s) { case Style.PS: return "PLAYSTATION"; case Style.Xbox: return "XBOX"; case Style.Switch: return "NINTENDO SWITCH"; }
            return "KLAVYE";
        }

        float rumbleEnd, lowM, highM;
        Gamepad lastPad;
        bool asking;
        Style askStyle;
        float askStart;

        // stick cursor
        Vector2 cursorPos;
        bool cursorOn;
        Vector3 lastMouse;
        Texture2D ring;

        public static void Ensure()
        {
            if (I != null || GInput.Mobile) return;
            GameObject go = new GameObject("PadSupport");
            DontDestroyOnLoad(go);
            I = go.AddComponent<PadSupport>();
        }

        /// <summary>Rumble the pad: low = big motor, high = small motor, both 0..1.</summary>
        public static void Rumble(float low, float high, float seconds)
        {
            if (I == null || Gamepad.current == null || GInput.Mobile) return;
            if (!GameSettings.Vibration) return;
            float k = Mathf.Clamp01(GameSettings.PadVibe);
            I.lowM = Mathf.Max(I.lowM, Mathf.Clamp01(low) * k);
            I.highM = Mathf.Max(I.highM, Mathf.Clamp01(high) * k);
            I.rumbleEnd = Mathf.Max(I.rumbleEnd, Time.unscaledTime + seconds);
            try { Gamepad.current.SetMotorSpeeds(I.lowM, I.highM); } catch (System.Exception) { }
        }

        /// <summary>The "confirm" button: A sits on the east face on Nintendo pads, south everywhere else.</summary>
        static UnityEngine.InputSystem.Controls.ButtonControl Confirm(Gamepad g, Style s) { return s == Style.Switch ? g.buttonEast : g.buttonSouth; }
        static UnityEngine.InputSystem.Controls.ButtonControl Cancel(Gamepad g, Style s) { return s == Style.Switch ? g.buttonSouth : g.buttonEast; }

        void Update()
        {
            Gamepad g = Gamepad.current;
            if (g != lastPad)
            {
                lastPad = g;
                Style d = Detect(g);
                if (g != null && d != Current) { asking = true; askStyle = d; askStart = Time.unscaledTime; }
            }
            if (asking && g != null)
            {
                if (Time.unscaledTime - askStart > 0.4f)
                {
                    if (Confirm(g, askStyle).wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame))
                    { Current = askStyle; asking = false; Rumble(0.4f, 0.6f, 0.25f); }
                    else if (Cancel(g, askStyle).wasPressedThisFrame || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
                        asking = false;
                }
            }
            else if (g == null) asking = false;

            UpdateCursor(g);

            if (rumbleEnd > 0f && Time.unscaledTime >= rumbleEnd)
            {
                rumbleEnd = 0f; lowM = highM = 0f;
                if (g != null) { try { g.SetMotorSpeeds(0f, 0f); } catch (System.Exception) { } }
            }

            // light bar: police blink when wanted, orange on low health, cyan otherwise
            DualShockGamepad ds = g as DualShockGamepad;
            if (ds != null && Current == Style.PS && GameSettings.PadLightBar && Time.frameCount % 6 == 0)
            {
                Color c = new Color(0f, 0.9f, 1f);
                GameManager gm = GameManager.I;
                if (gm != null)
                {
                    if (gm.Wanted > 0) c = Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f ? Color.red : new Color(0.1f, 0.3f, 1f);
                    else if (gm.Health < 30f) c = new Color(1f, 0.35f, 0f);
                }
                try { ds.SetLightBarColor(c); } catch (System.Exception) { }
            }
        }

        // ------------------------------------------------------------------ stick cursor (menus, phone, dialogs)

        static readonly List<RaycastResult> hits = new List<RaycastResult>();

        void UpdateCursor(Gamepad g)
        {
            bool menu = g != null && Current != Style.None && !asking && Cursor.lockState != CursorLockMode.Locked;
            if (!menu) { cursorOn = false; return; }
            Vector2 st = g.leftStick.ReadValue() + g.rightStick.ReadValue();
            if (st.magnitude < 0.18f) st = Vector2.zero;
            if (!cursorOn && st != Vector2.zero) { cursorOn = true; cursorPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f); }
            // the real mouse moved: hand control back to it
            if (cursorOn && (Input.mousePosition - lastMouse).sqrMagnitude > 4f) cursorOn = false;
            lastMouse = Input.mousePosition;
            if (!cursorOn) return;

            float speed = Screen.height * 1.1f * GameSettings.PadCursor * (g.rightShoulder.isPressed ? 1.8f : 1f);
            cursorPos += st * speed * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            cursorPos.x = Mathf.Clamp(cursorPos.x, 0f, Screen.width);
            cursorPos.y = Mathf.Clamp(cursorPos.y, 0f, Screen.height);

            EventSystem es = EventSystem.current;
            if (es == null) return;
            es.SetSelectedGameObject(null);   // the cursor clicks, so the d-pad selection must not also submit
            PointerEventData pe = new PointerEventData(es) { position = cursorPos, button = PointerEventData.InputButton.Left };
            hits.Clear();
            es.RaycastAll(pe, hits);
            GameObject target = hits.Count > 0 ? hits[0].gameObject : null;

            var click = Confirm(g, Current);
            if (target != null && click.wasPressedThisFrame)
            {
                pe.pointerCurrentRaycast = hits[0];
                pe.pointerPressRaycast = hits[0];
                GameObject down = ExecuteEvents.ExecuteHierarchy(target, pe, ExecuteEvents.pointerDownHandler);
                GameObject clickGo = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                pe.pointerPress = down != null ? down : clickGo;
                pe.rawPointerPress = target;
                if (pe.pointerPress != null) ExecuteEvents.Execute(pe.pointerPress, pe, ExecuteEvents.pointerUpHandler);
                if (clickGo != null) ExecuteEvents.Execute(clickGo, pe, ExecuteEvents.pointerClickHandler);
                Rumble(0.1f, 0.25f, 0.05f);
            }
        }

        /// <summary>Back / cancel in menus: circle on PlayStation, B on Xbox and Nintendo (B sits south on Nintendo pads).</summary>
        public static bool ConfirmPressed() { Gamepad g = Gamepad.current; return g != null && Confirm(g, Current == Style.None ? Detect(g) : Current).wasPressedThisFrame; }
        public static bool CancelPressed() { Gamepad g = Gamepad.current; return g != null && Cancel(g, Current == Style.None ? Detect(g) : Current).wasPressedThisFrame; }
        public static bool BackPressed(Gamepad g) { return g != null && Cancel(g, Current == Style.None ? Detect(g) : Current).wasPressedThisFrame; }

        void OnApplicationQuit() { Gamepad g = Gamepad.current; if (g != null) { try { g.SetMotorSpeeds(0f, 0f); } catch (System.Exception) { } } }

        // ------------------------------------------------------------------ drawing

        GUIStyle box, title, body;
        void OnGUI()
        {
            UITheme.GuiFont();
            if (cursorOn)
            {
                if (ring == null) ring = MakeRing();
                GUI.depth = -1000;
                float r = Mathf.Max(28f, Screen.height * 0.032f);
                GUI.DrawTexture(new Rect(cursorPos.x - r * 0.5f, Screen.height - cursorPos.y - r * 0.5f, r, r), ring);
            }
            if (!asking) return;
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box);
                Texture2D t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.06f, 0.94f)); t.Apply();
                box.normal.background = t;
                title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                title.normal.textColor = new Color(0f, 0.9f, 1f);
                body = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                body.normal.textColor = Color.white;
            }
            float s = Screen.height / 1080f;
            Matrix4x4 m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = 780f, h = 260f, x = (Screen.width / s - w) * 0.5f, y = 120f;
            string nm = askStyle == Style.PS ? "PLAYSTATION 4" : StyleName(askStyle);
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, box);
            GUI.Label(new Rect(x, y + 24, w, 44), nm + " KOLU BAĞLI", title);
            GUI.Label(new Rect(x + 30, y + 78, w - 60, 70), nm + " sistemine geçilsin mi? Ekrandaki tuşlar " + StyleName(askStyle) + " tuşlarına döner, menülerde ve telefonda çubukla imleç kullanırsın.", body);
            string yes = askStyle == Style.PS ? "<color=#7FB2FF>✕</color>" : "<color=#5BE36B>A</color>";
            string no = askStyle == Style.PS ? "<color=#FF6A6A>○</color>" : "<color=#FF6A6A>B</color>";
            GUI.Label(new Rect(x, y + 170, w, 50), yes + "  EVET          " + no + "  HAYIR", new GUIStyle(body) { fontSize = 28 });
            GUI.matrix = m;
        }

        static Texture2D MakeRing()
        {
            const int N = 64;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(N * 0.5f - 0.5f, N * 0.5f - 0.5f);
            for (int yy = 0; yy < N; yy++)
                for (int xx = 0; xx < N; xx++)
                {
                    float d = Vector2.Distance(new Vector2(xx, yy), c);
                    Color col = new Color(0, 0, 0, 0);
                    if (d < 7f) col = Color.white;
                    else if (d > 22f && d < 29f) col = new Color(0f, 0.9f, 1f, 1f);
                    else if (d >= 29f && d < 31f) col = new Color(0f, 0f, 0f, 0.6f);
                    t.SetPixel(xx, yy, col);
                }
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ labels

        /// <summary>Swaps keyboard key names in a prompt for the pad's button names.</summary>
        public static string Label(string s)
        {
            if (!string.IsNullOrEmpty(s) && GInput.Mobile)
            {
                // touch: name the round button on the screen, not a key
                for (int i = 0; i < TouchNames.GetLength(0); i++) s = s.Replace(TouchNames[i, 0], TouchNames[i, 1]);
                return s;
            }
            if (string.IsNullOrEmpty(s) || !ShowPs) return s;
            string[,] map = Map(Current);
            for (int i = 0; i < map.GetLength(0); i++) s = s.Replace(map[i, 0], map[i, 1]);
            return s;
        }

        static readonly string[,] TouchNames = {
            { "[E]", "[EYLEM]" }, { "[BOŞLUK]", "[ZIPLA]" }, { "[Boşluk]", "[ZIPLA]" }, { "[H]", "[KORNA]" }, { "[Q]", "[RADYO]" }, { "[C]", "[EĞİL]" },
            { "[B]", "[KAMERA]" }, { "[Sağ tık]", "[NİŞAN]" }, { "tuşuna bas", "düğmesine dokun" } };

        static string[,] Map(Style st)
        {
            // keyboard key -> (PS, Xbox, Switch); positions follow GInput.PadButton
            string[,] k = {
                { "E", "□", "X", "Y" }, { "SPACE", "✕", "A", "B" }, { "Space", "✕", "A", "B" }, { "Boşluk", "✕", "A", "B" },
                { "C", "○", "B", "A" }, { "Q", "△", "Y", "X" }, { "R", "L1", "LB", "L" }, { "SHIFT", "R1", "RB", "R" }, { "Shift", "R1", "RB", "R" },
                { "ESC", "OPTIONS", "MENU", "+" }, { "Esc", "OPTIONS", "MENU", "+" }, { "M", "SHARE", "VIEW", "−" },
                { "TAB", "R3", "RS", "R3" }, { "Tab", "R3", "RS", "R3" }, { "B", "L3", "LS", "L3" }, { "H", "↑", "↑", "↑" },
                { "Sağ tık", "L2", "LT", "ZL" }, { "SAĞ TIK", "L2", "LT", "ZL" }, { "Sol tık", "R2", "RT", "ZR" }, { "SOL TIK", "R2", "RT", "ZR" } };
            int col = st == Style.PS ? 1 : st == Style.Xbox ? 2 : 3;
            string[,] r = new string[k.GetLength(0), 2];
            for (int i = 0; i < k.GetLength(0); i++) { r[i, 0] = "[" + k[i, 0] + "]"; r[i, 1] = "[" + k[i, col] + "]"; }
            return r;
        }

        /// <summary>The settings help text for the current pad style.</summary>
        public static string HelpText()
        {
            switch (Current)
            {
                case Style.Xbox:
                    return "XBOX KOLU\nSol çubuk hareket / direksiyon · Sağ çubuk kamera · RS silah çarkı · LS birinci/üçüncü şahıs\nRT ateş / gaz · LT nişan / fren · RB koş / nitro · LB şarjör\nA zıpla / el freni · X etkileşim / araca bin-in · B eğil · Y siper / radyo\nARAÇTA: LB pencereden nişan · B pencereden ateş   ·   MENÜ: çubuk imleç · A tıkla · B geri\nMENU duraklat · VIEW harita · ↑ korna · ↓ telefon · ← → radyo";
                case Style.Switch:
                    return "SWITCH KOLU\nSol çubuk hareket / direksiyon · Sağ çubuk kamera · R3 silah çarkı · L3 birinci/üçüncü şahıs\nZR ateş / gaz · ZL nişan / fren · R koş / nitro · L şarjör\nB zıpla / el freni · Y etkileşim / araca bin-in · A eğil · X siper / radyo\nARAÇTA: L pencereden nişan · A pencereden ateş   ·   MENÜ: çubuk imleç · A tıkla · B geri\n+ duraklat · − harita · ↑ korna · ↓ telefon · ← → radyo";
                default:
                    return "PS4 KOLU\nSol çubuk hareket / direksiyon · Sağ çubuk kamera · R3 silah çarkı · L3 birinci/üçüncü şahıs\nR2 ateş / gaz · L2 nişan / fren · R1 koş / nitro · L1 şarjör\n✕ zıpla / el freni · □ etkileşim / araca bin-in · ○ eğil · △ siper / radyo\nARAÇTA: L1 pencereden nişan · ○ pencereden ateş   ·   MENÜ: çubuk imleç · ✕ tıkla · ○ geri\nOPTIONS duraklat · SHARE harita · ↑ korna · ↓ telefon · ← → radyo";
            }
        }
    }
}
