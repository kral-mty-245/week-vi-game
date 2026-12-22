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
                if (g != null && d != Current && !WheelSupport.IsWheel(g)) { asking = true; askStyle = d; askStart = Time.unscaledTime; }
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

        /// <summary>The pointer stands on something that can be clicked.</summary>
        public static bool OverButton;
        public static Vector2 QaPointer { get { return I != null && I.cursorOn ? I.cursorPos : new Vector2(-1f, -1f); } }
        void UpdateCursor(Gamepad g)
        {
            bool pad = g != null && Current != Style.None && !asking && Cursor.lockState != CursorLockMode.Locked && !WheelSupport.Owns(g), whl = WheelSupport.Menu;
            OverButton = false;
            if (!pad && !whl) { cursorOn = false; return; }
            Vector2 st = pad ? g.leftStick.ReadValue() + g.rightStick.ReadValue() : Vector2.zero;
            if (st.magnitude < 0.18f) st = Vector2.zero;
            if (whl) st += WheelSupport.Cross * 0.7f;
            if (!cursorOn && st != Vector2.zero) { cursorOn = true; cursorPos = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f); }
            // the real mouse moved: hand control back to it
            if (cursorOn && !WheelQa.On && st == Vector2.zero && (Input.mousePosition - lastMouse).sqrMagnitude > (whl ? 36f : 4f)) cursorOn = false;      // (a shaking desk nudges the mouse)
            lastMouse = Input.mousePosition;
            if (!cursorOn) return;

            float speed = Screen.height * 1.1f * GameSettings.PadCursor * (pad && g.rightShoulder.isPressed ? 1.8f : 1f);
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

            OverButton = target != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) != null;
            float roll = whl ? WheelSupport.Scroll : 0f;
            if (roll != 0f && target != null) { pe.scrollDelta = new Vector2(0f, roll * Time.unscaledDeltaTime * 14f); ExecuteEvents.ExecuteHierarchy(target, pe, ExecuteEvents.scrollHandler); }
            if (target != null && (pad && Confirm(g, Current).wasPressedThisFrame || whl && WheelSupport.OkDown))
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
        public static bool ConfirmPressed() { if (WheelSupport.OkDown && !OverButton) return true; Gamepad g = Gamepad.current; return g != null && Confirm(g, Current == Style.None ? Detect(g) : Current).wasPressedThisFrame; }
        public static bool CancelPressed() { if (WheelSupport.BackDown) return true; Gamepad g = Gamepad.current; return g != null && Cancel(g, Current == Style.None ? Detect(g) : Current).wasPressedThisFrame; }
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
            if (WheelSupport.On) return WheelSupport.Label(s);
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

    /// <summary>
    /// Racing wheels of every make, with their pedals, shifters and handbrakes (also as separate USB devices).
    /// Axis and button numbers differ from make to make (and with the maker's driver), so nothing is taken for granted:
    /// the first time the game asks for each part ("press the gas...") and remembers the answer for that wheel.
    /// </summary>
    public class WheelSupport : MonoBehaviour
    {
        public static WheelSupport I;

        [System.Serializable]
        class Map
        {
            public bool taught, on;
            public string steer = "", gas = "", brake = "", clutch = "", hand = "", up = "", down = "";
            public float steerSign = 1f, gas0, gas1 = 1f, brake0, brake1 = 1f, clutch0, clutch1 = 1f, hand0, hand1 = 1f;
            public string[] gears = new string[7];      // 1..6, reverse
            public string[] act = new string[0];        // same order as Acts
            public int box;                             // 0 finds out by itself, 1 automatic, 2 paddles, 3 H shifter
            public float sens = 2.2f;
            public string[] spot = new string[0];       // the wheel's buttons as pictured, same order as Spots
            public int mended;
        }
        class Act { public string name; public KeyCode key; }
        static readonly Act[] Acts = {
            new Act { name = "Araca bin / in", key = KeyCode.E }, new Act { name = "El freni", key = KeyCode.Space }, new Act { name = "Nitro", key = KeyCode.LeftShift },
            new Act { name = "Kamera", key = KeyCode.B }, new Act { name = "Korna", key = KeyCode.H }, new Act { name = "Radyo", key = KeyCode.Q },
            new Act { name = "Harita", key = KeyCode.M }, new Act { name = "Duraklat", key = KeyCode.Escape }, new Act { name = "Telefon", key = PhoneKey },
            new Act { name = "Nişan", key = KeyCode.Mouse1 }, new Act { name = "Ateş", key = KeyCode.Mouse0 } };
        const KeyCode PhoneKey = KeyCode.F15;
        static readonly string[] BoxNames = { "KENDİ ANLASIN", "OTOMATİK", "YAN KOLLAR (MANUEL)", "H VİTES (MANUEL)" };

        // ------------------------------------------------------------------ devices

        class Ctl { public InputDevice dev; public UnityEngine.InputSystem.Controls.AxisControl c; public string id; public bool button, live; public float first, lo, hi; }
        readonly List<Ctl> ctls = new List<Ctl>();
        readonly Dictionary<string, Ctl> byId = new Dictionary<string, Ctl>();
        readonly List<InputDevice> rig = new List<InputDevice>();
        InputDevice wheel;
        Map map = new Map();
        bool dirty = true;
        static readonly HashSet<string> patched = new HashSet<string>();

        static readonly string[] WheelWords = { "wheel", "racing", "driving force", "g25", "g27", "g29", "g920", "g923", "rs50", "momo", "t80", "t128", "t150", "t248", "t300", "t500", "t598", "t818", "tmx", "t-gt", "ts-pc", "ts-xw", "ferrari",
            "fanatec", "csl", "clubsport", "podium", "moza", "simucube", "simagic", "cammus", "asetek", "vrs", "pxn", "v9gen2", "direksiyon" };

        static string FullName(InputDevice d) { return ((d.description.product ?? "") + " " + (d.description.manufacturer ?? "") + " " + (d.displayName ?? "")).ToLowerInvariant(); }
        public static bool IsWheel(InputDevice d)
        {
            if (d == null) return false;
            string caps = d.description.capabilities ?? "";
            if (d is Gamepad) return caps.Contains("\"subType\":2,") || caps.Contains("\"subType\":2}");   // an XInput device that calls itself a wheel
            if (!IsStick(d)) return false;
            string n = FullName(d);
            if (n == PlayerPrefs.GetString("wk_wheel_own", "-")) return true;
            if (n.Contains("pedal") || n.Contains("shifter") || n.Contains("handbrake")) return false;
            foreach (string w in WheelWords) if (n.Contains(w)) return true;
            return caps.Contains("\"usage\":200,\"usagePage\":2,");   // it has a "steering" control
        }
        static bool IsStick(InputDevice d) { return d is Joystick || d is UnityEngine.InputSystem.HID.HID; }
        static string NameOf(InputDevice d) { string p = d.description.product; return string.IsNullOrEmpty(p) ? d.displayName : p.Trim(); }

        /// <summary>Accepted, plugged in and nothing is being asked: the wheel drives.</summary>
        public static bool On { get { return I != null && I.wheel != null && I.map.on && I.mode == Mode.Play; } }
        /// <summary>A wheel or its parts are plugged in: the old joystick axes must not leak in (a resting pedal reads as "full").</summary>
        public static bool Present { get { return I != null && I.rig.Count > 0; } }
        public static bool Owns(InputDevice d) { return On && I.rig.Contains(d); }
        /// <summary>Teaching or settings on screen: the keys belong to them, not to the game.</summary>
        public static bool Busy { get { return I != null && (I.mode == Mode.Teach || I.mode == Mode.Panel || I.mode == Mode.Map || Time.unscaledTime < I.quietUntil); } }
        public static bool Asking { get { return I != null && I.mode == Mode.Ask; } }
        float quietUntil;

        public static void Ensure()
        {
            if (I != null || GInput.Mobile) return;
            GameObject go = new GameObject("WheelSupport");
            DontDestroyOnLoad(go);
            I = go.AddComponent<WheelSupport>();
        }

        void Awake()
        {
            try
            {
                // wheels that announce themselves as "automobile simulation device" are ignored by Unity unless told otherwise
                var use = new List<UnityEngine.InputSystem.HID.HIDSupport.HIDPageUsage>(UnityEngine.InputSystem.HID.HIDSupport.supportedHIDUsages);
                foreach (int u in new[] { 1, 2, 4, 5, 12 }) use.Add(new UnityEngine.InputSystem.HID.HIDSupport.HIDPageUsage(UnityEngine.InputSystem.HID.HID.UsagePage.Simulation, u));
                UnityEngine.InputSystem.HID.HIDSupport.supportedHIDUsages = new UnityEngine.InputSystem.Utilities.ReadOnlyArray<UnityEngine.InputSystem.HID.HIDSupport.HIDPageUsage>(use.ToArray());
            }
            catch (System.Exception e) { Debug.LogWarning("[Wheel] " + e.Message); }
            InputSystem.onDeviceChange += Changed;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcWheel") >= 0) StartCoroutine(WheelQa.Run(this));
        }
        void OnDestroy() { InputSystem.onDeviceChange -= Changed; }
        void Changed(InputDevice d, InputDeviceChange c)
        {
            if (c == InputDeviceChange.Added || c == InputDeviceChange.Removed || c == InputDeviceChange.Disconnected || c == InputDeviceChange.Reconnected) dirty = true;
        }

        /// <summary>Pedals on the HID "simulation" page (accelerator, brake, clutch, steering) get no control from Unity: adds them.</summary>
        static bool Patch(InputDevice d)
        {
            if (d.description.interfaceName != "HID" || !patched.Add(d.layout)) return false;
            try
            {
                var h = UnityEngine.InputSystem.HID.HID.HIDDeviceDescriptor.FromJson(d.description.capabilities);
                if (h.elements == null) return false;
                string items = "";
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var e in h.elements)
                {
                    if (e.usagePage != UnityEngine.InputSystem.HID.HID.UsagePage.Simulation || e.reportType != UnityEngine.InputSystem.HID.HID.HIDReportType.Input) continue;
                    if (e.reportSizeInBits < 6 || e.reportSizeInBits > 32 || e.isConstant || d.TryGetChildControl("sim" + e.usage) != null) continue;
                    bool signed = e.logicalMin < 0; int bits = e.reportSizeInBits;
                    string f = bits == 8 ? (signed ? "SBYT" : "BYTE") : bits == 16 ? (signed ? "SHRT" : "USHT") : bits == 32 ? (signed ? "INT" : "UINT") : "BIT";
                    double full = System.Math.Pow(2, bits) - 1, half = System.Math.Pow(2, bits - 1);
                    double lo = signed ? (e.logicalMin + half) / full * 2 - 1 : e.logicalMin / full, hi = signed ? (e.logicalMax + half) / full * 2 - 1 : e.logicalMax / full;
                    if (e.logicalMax <= e.logicalMin) { lo = signed ? -1 : 0; hi = 1; }
                    string par = string.Format(ci, "normalize,normalizeMin={0:0.######},normalizeMax={1:0.######},normalizeZero={2:0.######}", lo, hi, (lo + hi) * 0.5);
                    items += (items == "" ? "" : ",") + "{\"name\":\"sim" + e.usage + "\",\"layout\":\"Axis\",\"offset\":" + e.reportOffsetInBits / 8 + ",\"bit\":" + e.reportOffsetInBits % 8
                        + ",\"sizeInBits\":" + bits + ",\"format\":\"" + f + "\",\"parameters\":\"" + par + "\"}";
                }
                if (items == "") return false;
                InputSystem.RegisterLayoutOverride("{\"name\":\"WkSim" + patched.Count + "\",\"extend\":\"" + d.layout.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\",\"controls\":[" + items + "]}");
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[Wheel] sim axes: " + e.Message); return false; }
        }

        /// <summary>The self test looks only at its own pretended devices.</summary>
        static bool Foreign(InputDevice d) { return WheelQa.On && !(d.description.product ?? "").Contains("QA"); }

        void Scan()
        {
            dirty = false;
            InputDevice was = wheel, found = null;
            foreach (InputDevice d in InputSystem.devices) if (IsWheel(d) && !Foreign(d)) { found = d; break; }
            if (found != null)
                foreach (InputDevice d in new List<InputDevice>(InputSystem.devices))
                    if (IsStick(d) && Patch(d)) dirty = true;
            if (dirty) return;     // the devices were just rebuilt with their new axes: look again next frame
            string before = was != null ? NameOf(was) : "";
            rig.Clear(); ctls.Clear(); byId.Clear();
            wheel = found;
            if (wheel != null)
            {
                rig.Add(wheel);
                foreach (InputDevice d in InputSystem.devices) if (d != wheel && IsStick(d) && !Foreign(d)) rig.Add(d);
                foreach (InputDevice d in rig)
                {
                    string dev = NameOf(d); int twin = 0;
                    foreach (InputDevice q in rig) { if (q == d) break; if (NameOf(q) == dev) twin++; }
                    foreach (InputControl c in d.allControls)
                    {
                        var a = c as UnityEngine.InputSystem.Controls.AxisControl;
                        if (a == null || c.synthetic) continue;
                        bool btn = c is UnityEngine.InputSystem.Controls.ButtonControl && !(d is Gamepad && c.name.EndsWith("Trigger"));
                        if (c.parent is UnityEngine.InputSystem.Controls.DpadControl && !btn) continue;
                        Ctl k = new Ctl { dev = d, c = a, id = dev + (twin > 0 ? "#" + twin : "") + "|" + c.path.Substring(d.path.Length), button = btn, first = a.ReadUnprocessedValue() }; k.lo = k.hi = k.first;
                        ctls.Add(k); byId[k.id] = k;
                    }
                }
            }
            MenuAxes();
            low = new float[0]; based = false;                       // a part was plugged in or pulled while teaching: measure again
            if (was == wheel) return;
            if (wheel == null)
            {
                Close(); gear = 0; box = 1;
                if (was != null && map.on) Say("Direksiyon çıkarıldı", UITheme.Amber);
                return;
            }
            if (was != null && before == NameOf(wheel)) return;       // the same wheel, rebuilt
            string json = PlayerPrefs.GetString(Slot, "");
            map = new Map();
            if (json != "") { try { JsonUtility.FromJsonOverwrite(json, map); } catch (System.Exception) { map = new Map(); } }
            if (map.gears == null || map.gears.Length != 7) map.gears = new string[7];
            if (map.act == null || map.act.Length != Acts.Length) map.act = new string[Acts.Length];
            if (map.spot == null || map.spot.Length != Spots.Length) map.spot = new string[Spots.Length];
            bool mended = Mend();
            gear = 0; box = map.box == 0 ? 1 : map.box;
            Debug.Log("[Wheel] " + NameOf(wheel) + " parts=" + rig.Count + " controls=" + ctls.Count + " taught=" + map.taught + " on=" + map.on);
            if (map.on && map.taught) { Close(); Say(mended ? "Direksiyon ayarı düzeltildi: geri vites artık tanınıyor" : "Direksiyon modu açık  ·  " + Title(), UITheme.Cyan); }
            else { map.on = false; Ask(); }
        }

        string Slot { get { return "wk_wheel_" + NameOf(wheel); } }
        void Save() { if (wheel == null) return; PlayerPrefs.SetString(Slot, JsonUtility.ToJson(map)); PlayerPrefs.Save(); }
        static void Say(string s, Color c) { if (GameManager.I != null) GameManager.I.Notify(s, c); }

        /// <summary>Menus: a resting pedal looks like a stick pushed all the way, the selection would run away.</summary>
        void MenuAxes()
        {
            menuFor = EventSystem.current;
            if (menuFor == null) return;
            var m = menuFor.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (m != null && m.move != null && m.move.action != null)
            {
                InputAction a = m.move.action;
                for (int i = 0; i < a.bindings.Count; i++)
                    if ((a.bindings[i].path ?? "").StartsWith("<Joystick>")) { if (rig.Count > 0) a.ApplyBindingOverride(i, ""); else a.RemoveBindingOverride(i); }
            }
            var s = menuFor.GetComponent<StandaloneInputModule>();
            if (s != null && s.inputOverride == null) s.inputOverride = menuFor.gameObject.AddComponent<KeysOnlyInput>();
        }
        EventSystem menuFor;

        /// <summary>The keyboard part of an axis.</summary>
        public static float Keys(string axis)
        {
            bool h = axis == "Horizontal";
            float v = 0f;
            if (Input.GetKey(h ? KeyCode.D : KeyCode.W) || Input.GetKey(h ? KeyCode.RightArrow : KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(h ? KeyCode.A : KeyCode.S) || Input.GetKey(h ? KeyCode.LeftArrow : KeyCode.DownArrow)) v -= 1f;
            return v;
        }

        // ------------------------------------------------------------------ reading

        /// <summary>Pedals often report a made-up middle value until they are touched once: that counts as "not pressed".</summary>
        float Value(Ctl k)
        {
            if (!k.dev.added) return 0f;      // pulled out a moment ago
            float v = k.c.ReadUnprocessedValue();
            if (!k.live && (Mathf.Abs(v - k.first) > 0.02f || Mathf.Abs(v) > 0.05f && k.dev.lastUpdateTime > 0)) k.live = true;
            return v;
        }
        float Pedal(string id, float rest, float full)
        {
            Ctl k;
            if (string.IsNullOrEmpty(id) || !byId.TryGetValue(id, out k)) return 0f;
            float v = Value(k);
            if (!k.live && !k.button) return 0f;
            return Mathf.Clamp01((Mathf.InverseLerp(rest, full, v) - 0.04f) / 0.92f);
        }
        bool Has(string id) { return !string.IsNullOrEmpty(id) && byId.ContainsKey(id); }
        bool Held(string id) { Ctl k; return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out k) && k.dev.added && k.c.ReadUnprocessedValue() > 0.5f; }
        bool Down(string id)
        {
            Ctl k; if (string.IsNullOrEmpty(id) || !byId.TryGetValue(id, out k) || !k.dev.added) return false;
            var b = k.c as UnityEngine.InputSystem.Controls.ButtonControl;
            return b != null && b.wasPressedThisFrame;
        }

        float SteerNow()
        {
            Ctl k; if (!byId.TryGetValue(map.steer ?? "", out k)) return 0f;
            float v = Value(k) * map.steerSign * map.sens;
            return Mathf.Abs(v) < 0.012f ? 0f : Mathf.Clamp(v, -1f, 1f);
        }
        public static float Steer { get { return On ? I.SteerNow() : 0f; } }
        public static float Gas { get { return On ? I.Pedal(I.map.gas, I.map.gas0, I.map.gas1) : 0f; } }
        public static float Brake { get { return On ? I.Pedal(I.map.brake, I.map.brake0, I.map.brake1) : 0f; } }
        public static float Clutch { get { return On ? I.Pedal(I.map.clutch, I.map.clutch0, I.map.clutch1) : 0f; } }
        public static float Hand { get { return On ? I.Pedal(I.map.hand, I.map.hand0, I.map.hand1) : 0f; } }
        /// <summary>The wheel's little cross: turns the camera on foot, moves the pointer in menus. Slow at first, so small steps stay possible.</summary>
        public static Vector2 Cross
        {
            get
            {
                if (!On) return Vector2.zero;
                if (I.crossFrame == Time.frameCount) return I.cross;
                I.crossFrame = Time.frameCount;
                Vector2 v = new Vector2((I.HatKey("right", false) ? 1f : 0f) - (I.HatKey("left", false) ? 1f : 0f), (I.HatKey("up", false) ? 1f : 0f) - (I.HatKey("down", false) ? 1f : 0f));
                if (v == Vector2.zero) I.crossAt = Time.unscaledTime;
                return I.cross = v.normalized * Mathf.Lerp(0.35f, 1f, (Time.unscaledTime - I.crossAt) / 0.45f);
            }
        }
        Vector2 cross; int crossFrame = -1, eatFrame = -1; float crossAt;
        /// <summary>A menu, the phone or a panel is open (the mouse pointer is free).</summary>
        public static bool Menu
        {
            get
            {
                if (!On) return false;
                GameManager g = GameManager.I;                                                      // (not the pointer lock: Windows can drop that while driving)
                return g == null || g.Phase != GamePhase.Playing || g.IsModalOpen || g.InCutscene || g.InMenu;
            }
        }
        static bool Scene { get { return GameManager.I != null && GameManager.I.InCutscene; } }
        string OkId { get { return Has(map.spot[0]) ? map.spot[0] : map.act[1]; } }
        string BackId { get { return Has(map.spot[1]) ? map.spot[1] : map.act[4]; } }
        public static bool OkDown { get { return On && I.Down(I.OkId); } }
        public static bool BackDown { get { return On && I.Down(I.BackId); } }
        /// <summary>The paddles scroll lists: right = down.</summary>
        public static float Scroll { get { return !Menu ? 0f : (I.Held(I.map.down) ? 1f : 0f) - (I.Held(I.map.up) ? 1f : 0f); } }
        /// <summary>Answers to people: 0 square, 1 triangle, 2 circle.</summary>
        string AnswerId(int i) { int s = i == 0 ? 2 : i == 1 ? 3 : 1; return Has(map.spot[s]) ? map.spot[s] : map.act[i == 0 ? 0 : i == 1 ? 5 : 4]; }
        public static bool Answer(int i)
        {
            if (!On || !I.Down(I.AnswerId(i))) return false;
            if (ReplyPrompt.Open) I.eatFrame = Time.frameCount;
            return true;
        }
        bool HatKey(string dir, bool down)
        {
            foreach (Ctl k in ctls)
            {
                if (!k.button || !k.dev.added || !(k.c.parent is UnityEngine.InputSystem.Controls.DpadControl) || k.c.name != dir) continue;
                if (!(k.dev is Gamepad) && !(k.c is UnityEngine.InputSystem.Controls.DiscreteButtonControl)) continue;      // a cross that never told what "not pressed" looks like reads as always pressed
                var b = k.c as UnityEngine.InputSystem.Controls.ButtonControl;
                if (b != null && (down ? b.wasPressedThisFrame : b.isPressed)) return true;
            }
            return false;
        }

        static bool InCar { get { return GameManager.I != null && GameManager.I.InVehicle; } }
        public static bool PhoneDown { get { return Key(PhoneKey, true) || On && InCar && !Menu && I.HatKey("down", true); } }
        public static bool Key(KeyCode k, bool down)
        {
            if (!On) return false;
            if (Menu)
            {
                if (Scene && k == KeyCode.E && down && OkDown) return true;                         // next line; Return would skip the whole scene
                if (k == KeyCode.Return) return down && !Scene && OkDown && !PadSupport.OverButton;           // on a button the pointer clicks instead
                if (k == KeyCode.Escape && down && BackDown) return true;
            }
            else if (InCar && (k == KeyCode.H && I.HatKey("up", down) || k == KeyCode.Comma && I.HatKey("left", down) || k == KeyCode.Period && I.HatKey("right", down))) return true;
            if (k == KeyCode.Space && (down ? I.Down(I.map.spot[HandSwitch]) : I.Held(I.map.spot[HandSwitch]))) return true;
            for (int i = 0; i < Acts.Length; i++)
                if (Acts[i].key == k)
                {
                    string id = I.map.act[i];
                    if (Menu && (id == I.OkId || id == I.BackId)) return false;
                    if (ReplyPrompt.Open || I.eatFrame == Time.frameCount) for (int q = 0; q < 3; q++) if (id == I.AnswerId(q)) return false;      // that press is an answer
                }
            for (int i = 0; i < Acts.Length; i++) if (Acts[i].key == k) return down ? I.Down(I.map.act[i]) : I.Held(I.map.act[i]);
            return false;
        }

        /// <summary>"[E]" in a prompt also names the wheel's button.</summary>
        public static string Label(string s)
        {
            if (!On || string.IsNullOrEmpty(s) || s.IndexOf('[') < 0) return s;
            for (int i = 0; i < Shown.Length; i++) if (!string.IsNullOrEmpty(I.map.act[i])) s = s.Replace("[" + Shown[i] + "]", "[" + Shown[i] + " / " + Short(I.map.act[i]) + "]");
            return s;
        }
        static readonly string[] Shown = { "E", "SPACE", "SHIFT", "B", "H", "Q", "M", "ESC", "\0", "Sağ tık", "Sol tık" };
        static string Short(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            if (I != null && I.map.spot != null) for (int i = 0; i < I.map.spot.Length && i < Spots.Length; i++) if (I.map.spot[i] == id) return SpotName(i);
            string c = id.Substring(id.LastIndexOf('|') + 1).Trim('/');
            if (c == "trigger") return "TUŞ 1";
            int n; if (c.StartsWith("button") && int.TryParse(c.Substring(6), out n)) return "TUŞ " + n;
            return c.ToUpperInvariant();
        }

        // ------------------------------------------------------------------ gearbox

        float strangeAt; int slot; bool lowSix;
        static readonly float[] Tops = { 0.28f, 0.44f, 0.6f, 0.74f, 0.87f, 1f };      // where each gear ends, as a part of the car's top speed
        static float Top(int g, float maxMs) { return maxMs * (g < 0 ? 0.35f : Tops[Mathf.Clamp(g, 1, 6) - 1]); }
        int gear, box = 1;      // gear: -1 reverse, 0 neutral, 1..6; box: what is in use now (1 automatic, 2 paddles, 3 H)
        public static bool Manual { get { return On && InCar && I.box >= 2; } }
        public static int GearNow { get { return I != null ? I.gear : 0; } }
        bool HasH { get { return Has(map.gears[0]); } }

        void Gearbox()
        {
            if (!On || !InCar) { if (box == 2) gear = 1; slot = 0; strangeAt = Time.unscaledTime; return; }
            int lever = 0;
            for (int i = 0; i < 7; i++) if (Held(map.gears[i])) lever = i == 6 ? -1 : i + 1;
            if (lever == 0 && altR != "" && Held(altR) && !Used(altR)) lever = -1;
            // PXN: reverse sits behind the sixth gear and needs the lever pushed DOWN; without the push it says "sixth". Nobody pulls away in sixth, so slow = reverse.
            Vehicle mine = GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
            if (lever != slot) { lowSix = lever == 6 && IsPxn(wheel) && mine != null && mine.SpeedKmh < 40f; slot = lever; }
            if (lever == 6 && lowSix) lever = -1;
            else if (lever == -1 && IsPxn(wheel) && mine != null && mine.SpeedKmh > 40f && Vector3.Dot(mine.transform.forward, mine.GetComponent<Rigidbody>().linearVelocity) > 0f) lever = 6;   // same slot, pushed down by mistake at speed
            // reverse was never shown: the button right after the sixth gear's, held for a moment, is it
            Ctl r = null; if (lever == 0 && HasH && !Has(map.gears[6]) && Has(map.gears[5])) foreach (Ctl k in ctls) if (k.button && k.dev.added && Number(k.id) > Number(map.gears[5]) && Number(k.id) <= Number(map.gears[5]) + 2 && Held(k.id) && !Used(k.id)) r = k;
            if (r == null) strangeAt = Time.unscaledTime;
            else if (Time.unscaledTime - strangeAt > 0.4f) { map.gears[6] = r.id; lever = -1; Save(); Debug.Log("[Wheel] reverse learned " + r.id); Say("Geri vites öğrenildi", UITheme.Cyan); }
            bool up = Down(map.up) && !Menu, down = Down(map.down) && !Menu;                          // (in menus the paddles scroll)
            if (map.box == 1) box = 1;
            else if (lever != 0) { if (box != 3) { box = 3; Say("Vites kolu algılandı  ·  manuel", UITheme.Cyan); } }          // the lever always wins
            else if ((up || down) && box != 2 && map.box != 3)
            {
                box = 2; Vehicle v = GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
                gear = v != null ? v.AutoGear : 0;
                Say(map.box == 0 ? "Yan kollarla manuel vites  ·  otomatik için iki kolu birlikte çek" : "Yan kollarla manuel vites", UITheme.Cyan);
            }
            else if (box == 2 && map.box == 0 && Held(map.up) && Held(map.down)) { box = 1; Say("Otomatik vites", UITheme.Cyan); return; }
            int was = gear;
            if (box == 3) gear = lever;
            else if (box == 2) { if (up) gear = Mathf.Min(6, gear + 1); if (down) gear = Mathf.Max(-1, gear - 1); }
            if (gear != was && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.16f, 1.7f);
        }

        /// <summary>Engine speed 0..1 of the chosen gear.</summary>
        public static float Rev(float forward, float maxMs, float gas)
        {
            int g = GearNow;
            if (g == 0 || Clutch > 0.85f) return 0.14f + gas * 0.82f;
            float top = Top(g, maxMs);
            return Mathf.Clamp(Mathf.Abs(forward) / Mathf.Max(1f, top), 0.14f + gas * 0.1f, 1.05f);
        }
        /// <summary>How hard the chosen gear pulls at this speed (measured in the gear's own direction): a high gear is weak from low speed, every gear ends at its top speed.</summary>
        public static float Pull(float speed, float maxMs, out float top)
        {
            int g = GearNow; top = Top(g, maxMs);
            if (g == 0 || Clutch > 0.85f || speed >= top) return 0f;
            float bite = 1f - Mathf.InverseLerp(0.35f, 0.85f, Clutch);                              // a foot resting on the clutch must not stop the car
            if (g <= 1) return (g < 0 ? 0.6f : 1f) * bite;
            return Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(speed / (Top(g - 1, maxMs) * 0.75f))) * bite;
        }

        // ------------------------------------------------------------------ a set that is known by heart

        /// <summary>PXN V9 Gen2 (it calls itself "V9GEN2"): pedals, paddles and lever as measured on a real one; button numbers as printed on its buttons (the four signs follow the usual order).</summary>
        static bool IsPxn(InputDevice d) { return d != null && FullName(d).Contains("v9gen2"); }
        static readonly int[] PxnSpots = { 2, 3, 1, 4, 5, 7, 11, 6, 8, 12, 9, 10, 0, 0 };      // same order as Spots
        string Btn(int n) { foreach (Ctl k in ctls) if (k.dev == wheel && k.button && (k.id.EndsWith("|/button" + n) || n == 1 && k.id.EndsWith("|/trigger"))) return k.id; return ""; }
        string Axis(string n) { Ctl k = Find(n); return k != null && k.dev == wheel ? k.id : ""; }
        void Known()
        {
            map = new Map { sens = map.sens, act = new string[Acts.Length], spot = new string[Spots.Length], mended = 1, taught = true, on = true };
            map.steer = Axis("/stick/x"); map.gas = Axis("/z"); map.brake = Axis("/rz"); map.clutch = Axis("/slider");
            map.gas0 = map.brake0 = map.clutch0 = -1f; map.up = Btn(15); map.down = Btn(14);
            for (int i = 0; i < 6; i++) map.gears[i] = Btn(17 + i);
            map.gears[6] = Btn(24); map.mended = 2;
            for (int i = 0; i < Spots.Length; i++) map.spot[i] = PxnSpots[i] > 0 ? Btn(PxnSpots[i]) : "";
            Layout();
        }
        /// <summary>Sets taught before the clutch and the lever were understood: puts them right without asking everything again.</summary>
        bool Mend()
        {
            bool old = MendOld(); altR = IsPxn(wheel) ? Btn(23) : "";
            if (!map.taught || map.mended > 1 || !IsPxn(wheel)) return old;
            string r = Btn(24);                                                                    // seen on the real lever: reverse is 24, not the 23 that follows the sixth gear
            if (!Has(map.gears[6]) && !Used(r)) { Forget(r); map.gears[6] = r; }
            map.mended = 2; Save(); Debug.Log("[Wheel] reverse = " + map.gears[6]);
            return true;
        }
        string altR = "";
        bool MendOld()
        {
            if (!map.taught || map.mended > 0 || !IsPxn(wheel)) return false;
            string slider = Axis("/slider"); bool handWas = Has(map.hand);
            string[] old = (string[])map.act.Clone(); bool[] own = new bool[old.Length]; List<string> free = FreeButtons();
            for (int i = 0, n = 0; i < old.Length; i++) { if (i == 1 && handWas) { own[i] = Has(old[i]); continue; } own[i] = Has(old[i]) && (n >= free.Count || old[i] != free[n]); n++; }
            if (!Has(map.clutch) && slider != "")
            {
                if (map.hand == slider) { map.clutch = slider; map.clutch0 = map.hand0; map.clutch1 = map.hand1; map.hand = ""; }
                else if (!Used(slider)) { map.clutch = slider; map.clutch0 = -1f; map.clutch1 = 1f; }
            }
            if (!HasH) for (int i = 0; i < 6; i++) if (!Used(Btn(17 + i))) map.gears[i] = Btn(17 + i);
            if (HasH && map.box == 2) map.box = 0;
            for (int i = 0; i < Spots.Length; i++) map.spot[i] = PxnSpots[i] > 0 && !Used(Btn(PxnSpots[i])) ? Btn(PxnSpots[i]) : "";
            Layout();
            for (int i = 0; i < old.Length; i++) if (own[i]) SetAct(old[i], i);                     // what was chosen by hand stays
            map.mended = 1; Save(); Debug.Log("[Wheel] mended " + JsonUtility.ToJson(map));
            return true;
        }
        /// <summary>The recommended jobs for the pictured buttons; jobs without a pictured button keep the one they had.</summary>
        void Layout()
        {
            string[] old = (string[])map.act.Clone(); map.act = new string[Acts.Length];
            for (int i = 0; i < Spots.Length; i++) if (Spots[i].act >= 0 && Has(map.spot[i])) map.act[Spots[i].act] = map.spot[i];
            for (int i = 0; i < old.Length; i++) if (!Has(map.act[i]) && Has(old[i]) && ActOf(old[i]) < 0) map.act[i] = old[i];
        }
        List<string> FreeButtons()
        {
            var r = new List<string>();
            foreach (Ctl k in ctls)                                                     // the wheel comes first in this list
                if (k.button && !(k.c.parent is UnityEngine.InputSystem.Controls.DpadControl) && !(k.c.parent is UnityEngine.InputSystem.Controls.StickControl) && !Used(k.id)) r.Add(k.id);
            return r;
        }

        // ------------------------------------------------------------------ questions

        enum Mode { Play, Ask, Teach, Panel, Map }
        Mode mode = Mode.Play;
        float since, hold; int holdSide; float centre; bool armed;
        string guessGas, guessBrake; float gg0, gg1, gb0, gb1;

        static bool Pressed(System.Func<Keyboard, UnityEngine.InputSystem.Controls.KeyControl> k) { return Keyboard.current != null && k(Keyboard.current).wasPressedThisFrame; }

        void Close() { if (mode != Mode.Play) quietUntil = Time.unscaledTime + 0.25f; mode = Mode.Play; bind = -1; pick = -1; askSpot = -1; solo = false; }
        void Ask() { mode = Mode.Ask; since = Time.unscaledTime; hold = 0f; holdSide = 0; armed = false; centre = 0f; guessGas = null; guessBrake = null; }

        Ctl SteerGuess()
        {
            Ctl k;
            if (!string.IsNullOrEmpty(map.steer) && byId.TryGetValue(map.steer, out k)) return k;
            foreach (string n in new[] { "/sim200", "/x", "/stick/x", "/leftStick/x", "/wheel" }) foreach (Ctl q in ctls) if (q.dev == wheel && q.id.EndsWith("|" + n)) return q;
            return null;     // ("x" first: a set without a y axis keeps Unity's empty "stick" next to its real "x")
        }
        Ctl Find(params string[] names) { foreach (string n in names) foreach (Ctl q in ctls) if (!q.button && q.id.EndsWith("|" + n)) return q; return null; }

        /// <summary>First meeting: which pedal is probably which. Only good enough for yes / no; teaching follows.</summary>
        void GuessPedals()
        {
            if (map.taught)
            {
                if (Has(map.gas) && Has(map.brake)) { guessGas = map.gas; guessBrake = map.brake; gg0 = map.gas0; gg1 = map.gas1; gb0 = map.brake0; gb1 = map.brake1; }
                return;
            }
            string n = FullName(wheel);
            Ctl g = Find("/sim196", "/rightTrigger"), b = Find("/sim197", "/leftTrigger");
            if (IsPxn(wheel)) { g = Find("/z"); b = Find("/rz"); }
            if (g == null || b == null)
            {
                if (n.Contains("logi") || n.Contains("g29") || n.Contains("g27") || n.Contains("g25") || n.Contains("g92") || n.Contains("driving force"))
                { g = Find("/slider") != null ? Find("/stick/y") : Find("/z"); b = Find("/rz"); }
                else if (n.Contains("thrust") || n.Contains("t150") || n.Contains("t300") || n.Contains("t248") || n.Contains("tmx")) { g = Find("/rz"); b = Find("/stick/y"); }
            }
            if (g == null || b == null || g == b) return;
            bool pad = g.dev is Gamepad; float vg = Value(g), vb = Value(b);
            if (!pad && (Mathf.Abs(vg) < 0.8f || Mathf.Abs(vb) < 0.8f)) return;   // a pedal at rest stands at one end
            guessGas = g.id; guessBrake = b.id;
            gg0 = pad ? 0f : Mathf.Sign(vg); gg1 = pad ? 1f : -gg0; gb0 = pad ? 0f : Mathf.Sign(vb); gb1 = pad ? 1f : -gb0;
        }

        void AskTick()
        {
            Ctl st = SteerGuess(); float v = st != null ? Value(st) : 0f, t = Time.unscaledTime - since;
            if (!armed)
            {
                // wheels turn by themselves while they calibrate: wait until this one has been still for a moment
                if (Mathf.Abs(v - centre) > 0.02f) { centre = v; since = Time.unscaledTime; }
                else if (t > 1.2f) { armed = true; GuessPedals(); }
            }
            else if (guessGas == null) GuessPedals();
            int side = 0;
            if (armed && guessGas != null)
            {
                float g = Pedal(guessGas, gg0, gg1), b = Pedal(guessBrake, gb0, gb1);
                side = g > 0.45f && g > b + 0.2f ? 1 : b > 0.45f && b > g + 0.2f ? -1 : 0;
            }
            else if (armed) { float turn = (v - centre) * (map.taught ? map.steerSign : 1f); side = turn > 0.2f ? 1 : turn < -0.2f ? -1 : 0; }
            if (side != holdSide) { holdSide = side; hold = 0f; }
            if (side != 0) hold += Mathf.Min(0.1f, Time.unscaledDeltaTime);
            bool yes = Pressed(k => k.enterKey) || Pressed(k => k.numpadEnterKey), no = Pressed(k => k.escapeKey);
            if (hold > 0.7f) { if (side > 0) yes = true; else no = true; }
            if (yes)
            {
                bool turned = hold > 0.7f && side > 0 && guessGas == null && !map.taught && st != null;
                Accept();
                if (turned) { map.steer = st.id; map.steerSign = 1f; Next(st.id); }      // "turn right" was the answer: the wheel is known already
            }
            else if (no) { Close(); map.on = false; Save(); Debug.Log("[Wheel] answer=no"); Say("Direksiyon kapalı  ·  AYARLAR → DİREKSİYON'dan açabilirsin", UITheme.Muted); }
        }
        void Accept()
        {
            Debug.Log("[Wheel] answer=yes taught=" + map.taught);
            if (!map.taught && IsPxn(wheel)) { Known(); box = 1; gear = 0; Save(); Debug.Log("[Wheel] known " + JsonUtility.ToJson(map)); OpenMap(0); return; }
            if (!map.taught) { Teach(); return; }
            map.on = true; Save(); Close(); Say("Direksiyon modu açık", UITheme.Cyan);
        }

        // ------------------------------------------------------------------ teaching

        struct Step { public string title, hint; public bool optional; }   // 0 steer, 1 gas, 2 brake, 3 clutch, 4 hand, 5 up, 6 down, 7..12 gears, 13 reverse
        static Step StepOf(int i)
        {
            switch (i)
            {
                case 0: return new Step { title = "DİREKSİYONU SAĞA ÇEVİR", hint = "Önce ortada durduğundan emin ol, sonra sağa çevirip tut." };
                case 1: return new Step { title = "GAZA BAS VE BIRAK", hint = "Sonuna kadar bas, sonra ayağını tamamen çek. Pedalın yoksa gaz olarak kullanacağın tuşa bas.", optional = true };
                case 2: return new Step { title = "FRENE BAS VE BIRAK", hint = "Sonuna kadar bas, sonra ayağını tamamen çek. Pedalın yoksa fren olarak kullanacağın tuşa bas.", optional = true };
                case 3: return new Step { title = "DEBRİYAJA BAS VE BIRAK", hint = "Üç pedal varsa en soldaki. Sonuna kadar bas, sonra ayağını çek. Debriyajın yoksa BOŞLUK'a bas.", optional = true };
                case 4: return new Step { title = "EL FRENİNİ ÇEK VE BIRAK", hint = "Ayrı bir el frenin yoksa bekle, kendiliğinden geçer.", optional = true };
                case 5: return new Step { title = "VİTES ARTIRMA KOLUNA BAS", hint = "Direksiyonun arkasındaki sağ kol. Yoksa bekle.", optional = true };
                case 6: return new Step { title = "VİTES DÜŞÜRME KOLUNA BAS", hint = "Direksiyonun arkasındaki sol kol. Yoksa bekle.", optional = true };
                case 13: return new Step { title = "GERİ VİTESE TAK", hint = "Vitesi R'ye al. Bazı kollarda önce aşağı bastırmak gerekir.", optional = true };
            }
            return new Step { title = (i - 6) + ". VİTESE TAK", hint = i == 7 ? "H vites kolun yoksa bekle, kendiliğinden geçer." : "Vitesi " + (i - 6) + " konumuna al. O vites yoksa bekle.", optional = true };
        }
        int step; float stepAt, moved; bool based; int btnWait = -1;
        float[] low = new float[0], high = new float[0], prev = new float[0], start = new float[0]; bool[] heldAtStart = new bool[0];

        public void Teach()
        {
            if (wheel == null) return;
            map = new Map { sens = map.sens, act = new string[Acts.Length], spot = new string[Spots.Length], mended = 1 };
            mode = Mode.Teach; solo = false; Begin(0);
        }
        bool solo, waited;
        /// <summary>Shows only one part again: 1 gas, 2 brake, 3 clutch, 5 / 6 paddles, 7 the whole lever.</summary>
        void TeachOne(int i)
        {
            if (i == 1) map.gas = ""; else if (i == 2) map.brake = ""; else if (i == 3) map.clutch = ""; else if (i == 5) map.up = ""; else if (i == 6) map.down = ""; else if (i == 7) map.gears = new string[7];
            mode = Mode.Teach; solo = true; pick = askSpot = -1; Begin(i);
        }
        void Reload()
        {
            string old = PlayerPrefs.GetString(Slot, ""); map = new Map();                         // back to what was known before
            if (old != "") JsonUtility.FromJsonOverwrite(old, map);
            if (map.gears == null || map.gears.Length != 7) map.gears = new string[7];
            if (map.act == null || map.act.Length != Acts.Length) map.act = new string[Acts.Length];
            if (map.spot == null || map.spot.Length != Spots.Length) map.spot = new string[Spots.Length];
        }
        void Begin(int i) { step = i; stepAt = Time.unscaledTime; moved = -1f; based = false; btnWait = -1; }
        void Next(string what)
        {
            Debug.Log("[Wheel] step " + step + " = " + (what ?? "skipped"));
            if (solo && (step < 7 || step == 13 || what == null && step == 7))
            {
                if (what == null && step <= 7) Reload();
                else
                {
                    foreach (string id in new[] { map.gas, map.brake, map.clutch, map.up, map.down }) Forget(id);
                    foreach (string id in map.gears) Forget(id);
                    if (step == 13 && map.box == 2) map.box = 0;
                    Save();
                }
                solo = false; OpenMap(0); return;
            }
            if (step == 7 && what == null || step == 13) { Finish(); return; }
            Begin(step + 1);
        }
        /// <summary>A button that became a gear or a paddle has no other job any more.</summary>
        void Forget(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = 0; i < map.act.Length; i++) if (map.act[i] == id) map.act[i] = "";
            for (int i = 0; i < map.spot.Length; i++) if (map.spot[i] == id) map.spot[i] = "";
        }
        bool Used(string id)
        {
            foreach (string a in new[] { map.steer, map.gas, map.brake, map.clutch, map.hand, map.up, map.down }) if (a == id) return true;
            foreach (string g in map.gears) if (g == id) return true;
            return false;
        }

        void TeachTick()
        {
            Step s = StepOf(step); float now = Time.unscaledTime, t = now - stepAt; int n = ctls.Count;
            if (Pressed(k => k.backspaceKey))
            {
                bool one = solo; Reload(); if (one) { solo = false; OpenMap(0); return; }
                Close(); Say("Direksiyon tanıtma iptal edildi", UITheme.Muted); Debug.Log("[Wheel] teach cancelled"); return;
            }
            if (!based || low.Length != n)
            {
                if (t < 0.35f) return;
                based = true; low = new float[n]; high = new float[n]; prev = new float[n]; start = new float[n]; heldAtStart = new bool[n];
                for (int i = 0; i < n; i++) { low[i] = high[i] = prev[i] = start[i] = Value(ctls[i]); heldAtStart[i] = ctls[i].button && start[i] > 0.5f; }
            }
            bool skip = Pressed(k => k.spaceKey);
            if (s.optional && (skip || moved < 0f && t > (solo || step <= 2 || step == 3 && byId.ContainsKey(map.gas) && !byId[map.gas].button || step == 13 ? 25f : 10f))) { if (step == 3) waited = !skip; Next(null); return; }

            float most = 0f; int best = -1, bestBtn = -1;
            for (int i = 0; i < n; i++)
            {
                float v = Value(ctls[i]); bool taken = Used(ctls[i].id);
                if (ctls[i].button)
                {
                    if (taken) continue;
                    if (heldAtStart[i]) { if (v < 0.5f) heldAtStart[i] = false; }
                    else if (v > 0.5f && bestBtn < 0 && !(ctls[i].c.parent is UnityEngine.InputSystem.Controls.DpadControl)) { bestBtn = i; moved = now; }
                    continue;
                }
                if (taken && !(step == 2 && ctls[i].id == map.gas)) continue;                    // (old sets: gas and brake share one axis)
                if (Mathf.Abs(v - prev[i]) > 0.03f) { moved = now; prev[i] = v; }
                low[i] = Mathf.Min(low[i], v); high[i] = Mathf.Max(high[i], v);
                if (high[i] - low[i] > most) { most = high[i] - low[i]; best = i; }
            }

            if (step == 0)
            {
                // the first report of a pedal jumps from the made-up middle to its end; the wheel is called x on nearly all sets
                Ctl g = SteerGuess(); int gi = g != null ? ctls.IndexOf(g) : -1;
                if (gi >= 0 && Mathf.Abs(Value(g) - start[gi]) > 0.2f) best = gi;
                else if (t < 6f || most < 0.5f || best < 0) return;
                float at = Value(ctls[best]), by = at - start[best];
                if (Mathf.Abs(at) < 0.1f) start[best] = at;                                      // back in the middle: count from here
                if (Mathf.Abs(by) < 0.2f || Mathf.Abs(at) < 0.2f || by * at < 0f) return;        // only moving away from the middle tells which way is right
                map.steer = ctls[best].id; map.steerSign = Mathf.Sign(by); Next(map.steer); return;
            }
            if (step <= 4)
            {
                if (bestBtn >= 0) btnWait = bestBtn;
                if (moved < 0f || now - moved < 0.45f) return;                                  // wait until it stands still again
                if (best >= 0 && most > 0.4f)
                {
                    float rest = Value(ctls[best]), full = Mathf.Abs(high[best] - rest) > Mathf.Abs(rest - low[best]) ? high[best] : low[best];
                    if (Mathf.Abs(full - rest) < 0.35f) return;                                  // still pressed down: wait for the foot to come off
                    if (Mathf.Abs(start[best]) > 0.5f && Mathf.Abs(rest - start[best]) > 0.5f) return;   // held at the far end
                    bool firstReport = Mathf.Abs(start[best]) < 0.05f && Mathf.Abs(full) < 0.05f && Mathf.Abs(rest) > 0.8f;
                    bool gasAgain = step == 2 && ctls[best].id == map.gas && (full - rest) * (map.gas1 - map.gas0) > 0f;
                    if (firstReport || gasAgain) { low[best] = high[best] = start[best] = rest; return; }
                    if (step == 4 && waited && map.clutch == "" && byId.ContainsKey(map.gas) && byId[map.gas].dev == ctls[best].dev)
                    {   // the clutch question ran out and now a third pedal of the same set moves: that is the clutch, not a handbrake
                        map.clutch = ctls[best].id; map.clutch0 = rest; map.clutch1 = full; Debug.Log("[Wheel] late clutch " + map.clutch); Begin(4); return;
                    }
                    SetPedal(ctls[best].id, rest, full); Next(ctls[best].id); return;
                }
                if (btnWait >= 0 && btnWait < n && Value(ctls[btnWait]) < 0.5f) { string id = ctls[btnWait].id; SetPedal(id, 0f, 1f); Next(id); }
                return;
            }
            if (bestBtn < 0) return;
            string b = ctls[bestBtn].id;
            if (step == 5) map.up = b; else if (step == 6) map.down = b; else map.gears[step - 7] = b;
            Next(b);
        }
        void SetPedal(string id, float rest, float full)
        {
            if (step == 1) { map.gas = id; map.gas0 = rest; map.gas1 = full; }
            else if (step == 2) { map.brake = id; map.brake0 = rest; map.brake1 = full; }
            else if (step == 3) { map.clutch = id; map.clutch0 = rest; map.clutch1 = full; }
            else { map.hand = id; map.hand0 = rest; map.hand1 = full; }
        }
        /// <summary>Hands the buttons that are still free to the game's actions, in the wheel's own order.</summary>
        void Finish()
        {
            int a = 0;
            foreach (string id in FreeButtons())
            {
                if (a == 1 && Has(map.hand)) a++;                                       // a real handbrake needs no button
                if (a >= Acts.Length) break;
                map.act[a++] = id;
            }
            map.taught = true; map.on = true; box = 1; gear = 0; Save();
            Debug.Log("[Wheel] taught " + JsonUtility.ToJson(map));
            OpenMap(0); if (FreeButtons().Count > 0) StartSpots();
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (dirty) Scan();
            if (menuFor != EventSystem.current) MenuAxes();
            if (wheel != null && mode == Mode.Ask) AskTick();
            else if (wheel != null && mode == Mode.Teach) TeachTick();
            else if (mode == Mode.Panel) PanelTick();
            else if (mode == Mode.Map) MapTick();
            if (wheel != null)
            {
                foreach (Ctl k in ctls) if (k.dev.added) { float v = k.c.ReadUnprocessedValue(); if (v < k.lo) k.lo = v; else if (v > k.hi) k.hi = v; }
                Gearbox();
                foreach (Ctl k in ctls)
                {
                    var b = k.c as UnityEngine.InputSystem.Controls.ButtonControl;
                    if (!k.button || !k.dev.added || b == null || !b.wasPressedThisFrame || story.Count > 400) continue;
                    Vehicle v = InCar && GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
                    story.Add(Time.unscaledTime.ToString("0.0") + " " + k.id.Substring(k.id.LastIndexOf('|') + 1) + (v != null ? " gear=" + gear + " box=" + box + " kmh=" + v.SpeedKmh.ToString("0") : ReplyPrompt.Open ? " answer" : Menu ? " menu" : ""));
                }
                QuickTick();
            }
            Hints();
            Shield(mode == Mode.Panel || mode == Mode.Map);
        }

        GameObject shield;
        /// <summary>Clicks on the settings panel must not reach the menu buttons behind it.</summary>
        void Shield(bool on)
        {
            if (shield == null)
            {
                if (!on) return;
                shield = new GameObject("WheelShield", typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster), typeof(UnityEngine.UI.Image));
                shield.transform.SetParent(transform, false);
                Canvas c = shield.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32000;
                shield.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0.55f);
            }
            if (shield.activeSelf != on) shield.SetActive(on);
            if (on && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // ------------------------------------------------------------------ settings panel

        int bind = -1; float opened, boundAt; bool sensDirty;
        public static void OpenPanel()
        {
            Ensure();
            if (I == null) return;
            I.mode = Mode.Panel; I.bind = -1; I.backHeld = 0f; I.opened = Time.unscaledTime;
        }
        void PanelTick()
        {
            if (bind < 0)
            {
                backHeld = wheel != null && Held(BackId) ? backHeld + Time.unscaledDeltaTime : 0f;
                if (Time.unscaledTime - opened > 0.3f && (Pressed(k => k.escapeKey) || Pressed(k => k.enterKey) || backHeld > 1f)) { Save(); Close(); }
                return;
            }
            if (Pressed(k => k.escapeKey)) { bind = -1; return; }
            if (Time.unscaledTime - boundAt < 0.15f) return;
            foreach (Ctl k in ctls)
            {
                var b = k.c as UnityEngine.InputSystem.Controls.ButtonControl;
                if (!k.button || !k.dev.added || b == null || !b.wasPressedThisFrame || k.c.parent is UnityEngine.InputSystem.Controls.DpadControl) continue;
                for (int i = 0; i < map.act.Length; i++) if (map.act[i] == k.id) map.act[i] = "";
                map.act[bind] = k.id; bind = -1; Save(); return;
            }
        }

        // ------------------------------------------------------------------ the key map: a picture with arrows

        /// <summary>A button on the pictured wheel: its name, where it is on the picture, and what it does unless told otherwise (index in Acts, -1 = nothing).</summary>
        class Spot { public string name; public float x, y; public int act; }
        static readonly Spot[] Spots = {
            new Spot { name = "✕", x = 720, y = 498, act = 1 }, new Spot { name = "○", x = 760, y = 458, act = 4 }, new Spot { name = "□", x = 680, y = 458, act = 0 }, new Spot { name = "△", x = 720, y = 418, act = 5 },
            new Spot { name = "L1", x = 205, y = 562, act = 9 }, new Spot { name = "L2", x = 260, y = 580, act = 8 }, new Spot { name = "L3", x = 312, y = 608, act = 3 },
            new Spot { name = "R1", x = 795, y = 562, act = 2 }, new Spot { name = "R2", x = 740, y = 580, act = 10 }, new Spot { name = "R3", x = 688, y = 608, act = -1 },
            new Spot { name = "SHARE", x = 500, y = 694, act = 6 }, new Spot { name = "OPTIONS", x = 500, y = 731, act = 7 },
            new Spot { name = "P", x = 233, y = 130, act = -1 }, new Spot { name = "H/L", x = 167, y = 130, act = -1 } };      // the last two sit on the shifter
        const int HandSwitch = 12, HighLow = 13;
        /// <summary>Does this wheel carry the PlayStation signs? Otherwise A B X Y.</summary>
        public static bool Signs
        {
            get
            {
                if (I == null || I.wheel == null) return false; string n = FullName(I.wheel).ToLowerInvariant();
                foreach (string q in new[] { "g29", "g27", "g25", "driving force", "playstation", "t150", "t300", "t248", "t80", "t-gt" }) if (n.Contains(q)) return true;
                return false;
            }
        }
        static readonly string[] Abxy = { "A", "B", "X", "Y" };
        static string SpotName(int i) { return i < 4 && !Signs ? Abxy[i] : Spots[i].name; }
        static readonly Color[] AbxyC = { new Color(0.65f, 1f, 0.68f), new Color(1f, 0.7f, 0.68f), new Color(0.72f, 0.87f, 1f), new Color(1f, 0.94f, 0.62f) };
        GUIStyle signS;
        void DrawLetters(Rect w, float s)
        {
            if (Signs) return;
            if (signS == null) signS = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 19, padding = new RectOffset(0, 0, 0, 0) };
            for (int i = 0; i < 4; i++) { float x = w.x + Spots[i].x * s, y = w.y + Spots[i].y * s; Ball(x, y, 12f, new Color(0.13f, 0.14f, 0.17f)); signS.normal.textColor = AbxyC[i]; GUI.Label(new Rect(x - 20f, y - 15f, 40f, 30f), Abxy[i], signS); }
        }

        int mapTab, pick = -1, askSpot = -1; float askAt, backHeld; bool askOne; static Texture2D dotTex;
        static readonly Dictionary<string, Texture2D> pics = new Dictionary<string, Texture2D>();
        static Texture2D Pic(string n) { Texture2D t; if (!pics.TryGetValue(n, out t) || t == null) pics[n] = t = Resources.Load<Texture2D>("Controls/" + n); return t; }

        /// <summary>tab: 0 wheel, 1 PlayStation pad, 2 Xbox pad.</summary>
        public static void OpenMap(int tab)
        {
            Ensure();
            if (I == null) return;
            I.mode = Mode.Map; I.mapTab = tab; I.pick = I.askSpot = -1; I.bind = -1; I.opened = Time.unscaledTime; I.backHeld = 0f;
        }
        /// <summary>The settings button: the picture when a wheel is known, else the page that finds one.</summary>
        public static void OpenWheel() { Ensure(); if (I != null && I.wheel != null && I.map.taught) OpenMap(0); else OpenPanel(); }

        /// <summary>"Press the button that lights up in the picture", one after the other.</summary>
        void StartSpots() { map.spot = new string[Spots.Length]; askOne = false; AskSpot(0); }
        void AskSpot(int i) { askSpot = i; askAt = Time.unscaledTime; pick = -1; }
        /// <summary>The numbers behind A B X Y are not printed anywhere: asked once, four presses.</summary>
        bool quick; float quickAt; string[] quickOld;
        void QuickTick()
        {
            GameManager g = GameManager.I;
            bool due = map.on && map.taught && map.mended < 3 && IsPxn(wheel) && mode == Mode.Play && g != null && (g.Phase == GamePhase.Menu || g.Phase == GamePhase.Playing && g.CanControl) && !WheelQa.NoQuick;
            if (!due || quickOld != null) { quickAt = Time.unscaledTime; return; }
            if (Time.unscaledTime - quickAt < 1.5f) return;
            quickOld = (string[])map.spot.Clone(); for (int i = 0; i < 4; i++) map.spot[i] = "";
            OpenMap(0); quick = true; askOne = false; AskSpot(0);
        }
        void EndQuick()
        {
            quick = false; askSpot = -1; int got = 0; for (int i = 0; i < 4; i++) if (Has(map.spot[i])) got++;
            if (got == 4) { Layout(); map.mended = 3; Say("Tuşlar tanındı", UITheme.Cyan); } else map.spot = quickOld;           // not finished: ask again next time
            Save(); Debug.Log("[Wheel] four buttons " + got + " " + string.Join(" ", map.spot)); Close();
        }
        void NextSpot()
        {
            if (quick) { if (askSpot >= 3) EndQuick(); else AskSpot(askSpot + 1); return; }
            int i = askSpot + 1; if (i == HandSwitch && !HasH) i++;
            if (askOne || i >= HighLow) EndSpots(); else AskSpot(i);
        }
        void EndSpots() { if (!askOne) Layout(); askSpot = -1; Save(); }
        void MapTick()
        {
            if (Time.unscaledTime - opened < 0.3f) return;
            if (askSpot >= 0)
            {
                if (Pressed(k => k.escapeKey)) { if (quick) EndQuick(); else EndSpots(); return; }
                if (Pressed(k => k.spaceKey) || Time.unscaledTime - askAt > 20f) { NextSpot(); return; }
                foreach (Ctl k in ctls)
                {
                    var b = k.c as UnityEngine.InputSystem.Controls.ButtonControl;
                    if (!k.button || !k.dev.added || b == null || !b.wasPressedThisFrame || k.c.parent is UnityEngine.InputSystem.Controls.DpadControl || k.c.parent is UnityEngine.InputSystem.Controls.StickControl || Used(k.id)) continue;
                    if (!askOne && System.Array.IndexOf(map.spot, k.id) >= 0) continue;                     // that one has its place already
                    for (int i = 0; i < map.spot.Length; i++) if (map.spot[i] == k.id) map.spot[i] = "";
                    map.spot[askSpot] = k.id; NextSpot(); return;
                }
                return;
            }
            Gamepad g = Gamepad.current; backHeld = mapTab > 0 && g != null && g.buttonEast.isPressed || mapTab == 0 && wheel != null && Held(BackId) ? backHeld + Time.unscaledDeltaTime : 0f;
            if (Pressed(k => k.escapeKey) && pick >= 0) { pick = -1; return; }
            if (Pressed(k => k.escapeKey) || Pressed(k => k.enterKey) || backHeld > 1f) { Save(); Close(); }
        }

        int ActOf(string id) { if (!string.IsNullOrEmpty(id)) for (int i = 0; i < map.act.Length; i++) if (map.act[i] == id) return i; return -1; }
        /// <summary>Gives a button another job; the button that had it takes over this one's old job.</summary>
        void SetAct(string id, int act)
        {
            int old = ActOf(id); if (old == act) return;
            string other = act >= 0 ? map.act[act] : "";
            if (old >= 0) map.act[old] = act >= 0 ? other : "";
            if (act >= 0) map.act[act] = id;
            Save();
        }

        static Texture2D Dot32()
        {
            if (dotTex != null) return dotTex;
            dotTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)); dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(15.5f - d))); }
            dotTex.Apply(); return dotTex;
        }
        static void Ball(float x, float y, float r, Color c) { Color was = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x - r, y - r, r * 2f, r * 2f), Dot32()); GUI.color = was; }
        static void Line(float x0, float y0, float x1, float y1, float w, Color c)
        {
            Vector2 d = new Vector2(x1 - x0, y1 - y0); Matrix4x4 m = GUI.matrix; Color was = GUI.color;
            GUI.matrix = m * Matrix4x4.TRS(new Vector3(x0, y0, 0f), Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
            GUI.color = c; GUI.DrawTexture(new Rect(0f, -w * 0.5f, d.magnitude, w), Texture2D.whiteTexture); GUI.color = was; GUI.matrix = m;
        }
        static readonly Color ArrowC = new Color(1f, 0.55f, 0.16f), LiveC = new Color(0.3f, 1f, 0.45f);

        /// <summary>One label with its arrow. True when it was clicked.</summary>
        bool Tag(float cx, bool left, float y, string key, string what, float px, float py, bool live, bool can, float h = 56f, float gap = 0f)
        {
            const float w = 420f; float x = left ? cx - 910f : cx + 490f, edge = left ? x + w : x, my = y + h * 0.5f; Color c = live ? LiveC : ArrowC;
            float bend = left ? edge + 26f : edge - 26f;
            Vector2 d = new Vector2(bend - px, my - py).normalized * gap;                                    // stop at the button's edge: its sign stays readable
            Line(edge, my, bend, my, 3.5f, c); Line(bend, my, px + d.x, py + d.y, 3.5f, c); Ball(px + d.x, py + d.y, gap > 0f ? 6f : 8f, c);
            if (live) Ball(px, py, gap > 0f ? gap + 5f : 15f, new Color(c.r, c.g, c.b, 0.6f));
            Rect r = new Rect(x, y, w, h); Color was = GUI.color; GUI.color = live ? new Color(0.1f, 0.42f, 0.18f, 0.95f) : new Color(0.09f, 0.11f, 0.16f, 0.95f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c; GUI.DrawTexture(new Rect(left ? x + w - 5f : x, y, 5f, h), Texture2D.whiteTexture); GUI.color = was;
            GUI.Label(new Rect(x + 12f, y, 118f, h), "<color=#7FE0FF><b>" + Big(key, 40) + "</b></color>", keyS); GUI.Label(new Rect(x + 134f, y, w - 146f, h), what, whatS);
            return can && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        GUIStyle keyS, whatS, tabS;
        /// <summary>These signs are drawn small by the font.</summary>
        static string Big(string s, int size) { return s == "△" || s == "○" || s == "□" ? "<size=" + size + ">" + s + "</size>" : s; }

        void DrawMap(float W)
        {
            if (keyS == null)
            {
                keyS = new GUIStyle(bodyS) { fontSize = 21, wordWrap = true }; whatS = new GUIStyle(bodyS) { fontSize = 20, alignment = TextAnchor.MiddleLeft, wordWrap = true }; tabS = new GUIStyle(btnS) { fontSize = 20 };
            }
            Matrix4x4 m = GUI.matrix; float k = Mathf.Min(1f, W / 1860f); GUI.matrix = m * Matrix4x4.Scale(new Vector3(k, k, 1f)); W /= k; float cx = W * 0.5f;
            GUI.Box(new Rect(-10f, -10f, W + 20f, 1080f / k + 20f), GUIContent.none, boxS);
            string[] tabs = { "DİREKSİYON", "PLAYSTATION KOLU", "XBOX KOLU" };
            for (int i = 0; i < 3; i++)
            {
                Color was = GUI.backgroundColor; if (i == mapTab) GUI.backgroundColor = new Color(0.1f, 0.85f, 1f);
                if (GUI.Button(new Rect(cx - 465f + i * 312f, 22f, 304f, 46f), tabs[i], tabS)) { if (askSpot >= 0) EndSpots(); mapTab = i; pick = -1; }
                GUI.backgroundColor = was;
            }
            if (mapTab == 0) DrawWheelMap(cx); else DrawPadMap(cx, mapTab == 1);
            float by = 1014f; bool wheelTab = mapTab == 0 && askSpot < 0;
            if (wheelTab && GUI.Button(new Rect(cx - 470f, by, 300f, 48f), "DİREKSİYON AYARLARI", btnS)) OpenPanel();
            if (wheelTab && GUI.Button(new Rect(cx + 170f, by, 300f, 48f), "TUŞLAR YANLIŞSA TANIT", btnS)) { if (wheel == null) OpenPanel(); else if (!map.taught) Teach(); else StartSpots(); }
            if (GUI.Button(new Rect(cx - 150f, by, 300f, 48f), "TAMAM  (ENTER)", btnS)) { Save(); Close(); }
            GUI.matrix = m;
        }

        void DrawWheelMap(float cx)
        {
            bool have = wheel != null && map.taught;
            bool can = have && pick < 0 && askSpot < 0;
            if (askSpot >= 0) GUI.Label(new Rect(cx - 480f, 72f, 960f, 40f), "<color=#FFC46B><b>" + (quick ? "DİREKSİYONDAKİ TUŞA BAS:  <size=44>" + SpotName(askSpot) + "</size>   (" + (askSpot + 1) + " / 4)" : "RESİMDE YANAN TUŞA BAS:  " + SpotName(askSpot)) + "</b></color>   <size=17><color=#A3A9B9>" + (quick ? "geç ESC" : "sende yoksa BOŞLUK  ·  bitir ESC") + "</color></size>", bodyS);
            else GUI.Label(new Rect(cx - 480f, 74f, 960f, 30f), wheel == null ? "Direksiyon takılı değil. Takınca oyun kendisi sorar." : !have ? NameOf(wheel) + "  ·  henüz tanıtılmadı" : Title() + "  ·  bir tuşa bas, resimde yeşil yansın. Değiştirmek için yazısına tıkla. Çıkmak için " + SpotName(1) + " basılı tut.", smallS);
            Rect w = new Rect(cx - 300f, 116f, 600f, 600f), p = new Rect(cx - 410f, 752f, 372f, 248f), g = new Rect(cx + 150f, 742f, 208f, 260f);
            Draw("direksiyon", w); Draw("pedallar", p); Draw("vites", g);
            const float s = 0.6f, ps = 0.62f, gs = 0.52f;
            bool hat = HatKey("up", false) || HatKey("down", false) || HatKey("left", false) || HatKey("right", false);
            if (Tag(cx, true, 124f, "SOL KOL", "Vites düşür\n<size=16>menüde yukarı kaydır</size>", w.x + 260f * s, w.y + 330f * s, Held(map.down), can)) TeachOne(6);
            Tag(cx, true, 206f, "YÖN\nTUŞLARI", "▲ korna  ▼ telefon  ◄► radyo\n<size=16><color=#A3A9B9>yayayken kamera, menüde imleç</color></size>", w.x + 235f * s, w.y + 458f * s, hat, false, 76f);
            for (int i = 4; i <= 6; i++) SpotTag(cx, true, 288f + (i - 4) * 82f, i, w, s);
            SpotTag(cx, true, 534f, 10, w, s);
            if (Tag(cx, true, 690f, "GAZ", "Gaz" + Percent(map.gas, Raw(1)) + "\n<size=16>yayayken yürü</size>", p.x + 460f * ps, p.y + 60f * ps, Raw(1) > 0.05f, can)) TeachOne(1);
            if (Tag(cx, true, 772f, "FREN", "Fren" + Percent(map.brake, Raw(2)) + "\n<size=16>yayayken geri yürü</size>", p.x + 300f * ps, p.y + 95f * ps, Raw(2) > 0.05f, can)) TeachOne(2);
            if (Tag(cx, true, 854f, "DEBRİYAJ", "Debriyaj" + Percent(map.clutch, Raw(3)), p.x + 140f * ps, p.y + 95f * ps, Raw(3) > 0.05f, can)) TeachOne(3);

            if (Tag(cx, false, 124f, "SAĞ KOL", "Vites artır\n<size=16>menüde aşağı kaydır</size>", w.x + 740f * s, w.y + 330f * s, Held(map.up), can)) TeachOne(5);
            int[] right = { 3, 1, 2, 0, 7, 8, 9, 11 };
            for (int i = 0; i < right.Length; i++) SpotTag(cx, false, 194f + i * 68f, right[i], w, s);
            string lever = "boşta"; for (int i = 0; i < 7; i++) if (Held(map.gears[i])) lever = i == 6 ? "GERİ" : (i + 1) + ". vites";
            if (Tag(cx, false, 888f, "VİTES", have && !HasH ? "Vites kolu tanıtılmadı" : "1-6 ileri, R geri" + (HasH ? "  ·  <color=#5BE36B>" + lever + "</color>" : ""), g.x + 200f * gs, g.y + 325f * gs, lever != "boşta", can)) TeachOne(7);
            if (Tag(cx, false, 752f, "P", have && !Has(map.spot[HandSwitch]) ? "El freni  <color=#D0D6E0>(tıkla, tanıt)</color>" : "El freni", g.x + Spots[HandSwitch].x * gs, g.y + Spots[HandSwitch].y * gs, Held(map.spot[HandSwitch]), can)) { askOne = true; AskSpot(HandSwitch); }
            Tag(cx, false, 820f, "H/L", "Kullanılmıyor", g.x + Spots[HighLow].x * gs, g.y + Spots[HighLow].y * gs, Held(map.spot[HighLow]), false);

            if (askSpot >= 0)
            {
                bool lv = askSpot >= HandSwitch; float ax = lv ? g.x + Spots[askSpot].x * gs : w.x + Spots[askSpot].x * s, ay = lv ? g.y + Spots[askSpot].y * gs : w.y + Spots[askSpot].y * s, pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                Ball(ax, ay, 24f + pulse * 12f, new Color(1f, 0.8f, 0.1f, 0.35f + pulse * 0.4f));
            }
            DrawLetters(w, s);      // over the light and the ends of the lines
            if (pick < 0 || !have) return;
            GUI.Box(new Rect(cx - 260f, 130f, 520f, 700f), GUIContent.none, boxS); GUI.Box(new Rect(cx - 260f, 130f, 520f, 700f), GUIContent.none, boxS);
            GUI.Label(new Rect(cx - 250f, 142f, 500f, 44f), SpotName(pick) + " NE YAPSIN?", titleS);
            int now = ActOf(map.spot[pick]);
            for (int i = 0; i <= Acts.Length; i++)
            {
                int a = i == Acts.Length ? -1 : i; Color was = GUI.backgroundColor; if (a == now) GUI.backgroundColor = LiveC;
                if (GUI.Button(new Rect(cx - 220f, 196f + i * 51f, 440f, 45f), a < 0 ? "Hiçbir şey" : Acts[a].name, btnS)) { SetAct(map.spot[pick], a); pick = -1; GUI.backgroundColor = was; return; }
                GUI.backgroundColor = was;
            }
        }
        string Title() { return IsPxn(wheel) ? "PXN V9 GEN2" : NameOf(wheel); }
        static void Draw(string n, Rect r) { Texture2D t = Pic(n); if (t != null) GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); }
        float Raw(int i) { return i == 1 ? Pedal(map.gas, map.gas0, map.gas1) : i == 2 ? Pedal(map.brake, map.brake0, map.brake1) : Pedal(map.clutch, map.clutch0, map.clutch1); }
        string Percent(string id, float v) { return wheel == null ? "" : !Has(id) ? "  <color=#FF6A6A>bulunamadı</color>" : "  <color=#5BE36B>%" + Mathf.RoundToInt(v * 100f) + "</color>"; }
        void SpotTag(float cx, bool left, float y, int i, Rect w, float s)
        {
            string id = map.spot[i]; bool known = Has(id); int a = known || wheel != null && map.taught ? ActOf(id) : Spots[i].act;
            string what = wheel != null && map.taught && !known ? "<color=#D0D6E0>tıkla, tanıt</color>" : a < 0 ? "<color=#D0D6E0>boş</color>" : Acts[a].name;
            if (i < 2) what += i == 0 ? "\n<size=16>menüde: seç</size>" : "\n<size=16>menüde: geri</size>";
            if (Tag(cx, left, y, SpotName(i), what, w.x + Spots[i].x * s, w.y + Spots[i].y * s, Held(id), wheel != null && map.taught && pick < 0 && askSpot < 0, 56f, 14f)) { if (known) pick = i; else { askOne = true; AskSpot(i); } }
        }

        void DrawPadMap(float cx, bool ps)
        {
            GUI.Label(new Rect(cx - 480f, 74f, 960f, 30f), "Beyaz yazı yayayken, <color=#FFC46B>turuncu yazı arabadayken</color>. Bir tuşa bas, resimde yeşil yansın. Kapatmak için " + (ps ? "○" : "B") + " tuşunu basılı tut.", smallS);
            Rect r = new Rect(cx - 400f, 240f, 800f, 560f); Draw(ps ? "ps" : "xbox", r); Gamepad g = Gamepad.current;
            PadTag(cx, r, true, 0, ps ? "L2" : "LT", "Nişan al", "Fren / geri", ps ? 225 : 235, ps ? 95 : 90, g != null && g.leftTrigger.ReadValue() > 0.2f);
            PadTag(cx, r, true, 1, ps ? "L1" : "LB", "Şarjör değiştir", "Pencereden nişan", ps ? 225 : 255, ps ? 135 : 138, g != null && g.leftShoulder.isPressed);
            PadTag(cx, r, true, 2, ps ? "SHARE" : "VIEW", "Harita", "Harita", ps ? 328 : 438, ps ? 188 : 265, g != null && g.selectButton.isPressed);
            bool dp = g != null && g.dpad.ReadValue().sqrMagnitude > 0.1f, ls = g != null && (g.leftStick.ReadValue().magnitude > 0.25f || g.leftStickButton.isPressed);
            string d1 = "▼ telefon   ◄► radyo", d2 = "▲ korna  ▼ telefon  ◄► radyo", l1 = "Yürü  ·  içine bas: kamera", l2 = "Direksiyon";
            if (ps) { PadTag(cx, r, true, 3, "YÖN\nTUŞLARI", d1, d2, 205, 255, dp); PadTag(cx, r, true, 4, "SOL\nÇUBUK", l1, l2, 355, 395, ls); }
            else { PadTag(cx, r, true, 3, "SOL\nÇUBUK", l1, l2, 235, 255, ls); PadTag(cx, r, true, 4, "YÖN\nTUŞLARI", d1, d2, 365, 390, dp); }
            PadTag(cx, r, false, 0, ps ? "R2" : "RT", "Ateş et", "Gaz", ps ? 775 : 765, ps ? 95 : 90, g != null && g.rightTrigger.ReadValue() > 0.2f);
            PadTag(cx, r, false, 1, ps ? "R1" : "RB", "Koş", "Nitro", ps ? 775 : 745, ps ? 135 : 138, g != null && g.rightShoulder.isPressed);
            PadTag(cx, r, false, 2, ps ? "OPTIONS" : "MENU", "Duraklat", "Duraklat", ps ? 672 : 562, ps ? 188 : 265, g != null && g.startButton.isPressed);
            PadTag(cx, r, false, 3, ps ? "△" : "Y", "Siper al", "Radyo", ps ? 795 : 765, ps ? 200 : 203, g != null && g.buttonNorth.isPressed);
            PadTag(cx, r, false, 4, ps ? "○" : "B", "Eğil", "Pencereden ateş", ps ? 850 : 817, 255, g != null && g.buttonEast.isPressed);
            PadTag(cx, r, false, 5, ps ? "□" : "X", "Kullan / arabaya bin", "Arabadan in", ps ? 740 : 713, 255, g != null && g.buttonWest.isPressed);
            PadTag(cx, r, false, 6, ps ? "✕" : "A", "Zıpla", "El freni", ps ? 795 : 765, ps ? 310 : 307, g != null && g.buttonSouth.isPressed);
            PadTag(cx, r, false, 7, "SAĞ\nÇUBUK", "Kamera  ·  içine bas: silahlar", "Kamera", ps ? 645 : 635, ps ? 395 : 390, g != null && (g.rightStick.ReadValue().magnitude > 0.25f || g.rightStickButton.isPressed));
        }
        void PadTag(float cx, Rect r, bool left, int row, string key, string foot, string car, float x, float y, bool live)
        {
            Tag(cx, left, left ? 180f + row * 128f : 130f + row * 98f, key, foot + (foot == car ? "" : "\n<color=#FFC46B>" + car + "</color>"), r.x + x * 0.8f, r.y + y * 0.8f, live, false, left && row >= 3 ? 82f : 60f, left && row >= 3 || !left && row == 7 ? 0f : !left && row >= 3 ? 23f : 1f);
        }

        // ------------------------------------------------------------------ hints while driving, and a note for finding faults

        string hint = ""; float hintUntil, idleSince, revSince, oddSince;
        void Hint(string s) { hint = s; hintUntil = Time.unscaledTime + 1.5f; }
        void Hints()
        {
            float now = Time.unscaledTime; Vehicle v = Manual && GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
            if (v == null) { idleSince = revSince = oddSince = now; return; }
            if (gear != 0 || Gas < 0.4f) idleSince = now;
            if (gear < 1 || gear > 5 || Gas < 0.5f || v.ManualRev < 0.97f) revSince = now;
            Ctl odd = null;
            if (box == 3 && gear == 0 && Gas > 0.2f) foreach (Ctl k in ctls) if (k.button && k.dev.added && !(k.c.parent is UnityEngine.InputSystem.Controls.DpadControl) && k.c.ReadUnprocessedValue() > 0.5f && !Used(k.id) && ActOf(k.id) < 0 && System.Array.IndexOf(map.spot, k.id) < 0) { odd = k; break; }
            if (odd == null) oddSince = now;
            if (odd != null && now - oddSince > 0.5f)
            {
                Hint(Has(map.gears[6]) ? "BU VİTESİ TANIMIYORUM\nKoldaki H/L düğmesine bas" : "BU VİTESİ TANIMIYORUM\nAYARLAR → DİREKSİYON → VİTES");
            }
            else if (now - idleSince > 0.5f) Hint(box == 3 ? "VİTES BOŞTA\nKolu 1'e tak" : "VİTES BOŞTA\nSağ kolu çek");
            else if (now - revSince > 0.35f) Hint("VİTES YÜKSELT  ▲");
        }
        static int Number(string id) { if (string.IsNullOrEmpty(id)) return 0; int i = id.LastIndexOf("button"), n; return i >= 0 && int.TryParse(id.Substring(i + 6), out n) ? n : 0; }
        void DrawHint(float W)
        {
            if (hint == "" || Time.unscaledTime > hintUntil) return;
            GUI.Box(new Rect(W - 460f, 830f, 420f, 84f), GUIContent.none, boxS); GUI.Label(new Rect(W - 460f, 830f, 420f, 84f), "<color=#FFC46B><b>" + hint + "</b></color>", new GUIStyle(bodyS) { fontSize = 24 });
        }

        /// <summary>What the wheel sent and what was learned from it, next to the saves on this computer only: makes a wrong axis easy to find.</summary>
        void WriteNote()
        {
            if (wheel == null || WheelQa.On) return;
            try
            {
                var s = new System.Text.StringBuilder(); s.AppendLine(NameOf(wheel) + "  " + System.DateTime.Now.ToString("s") + "  box=" + box); s.AppendLine(JsonUtility.ToJson(map));
                foreach (Ctl k in ctls) if (k.hi - k.lo > 0.02f) s.AppendLine(k.id + "  " + k.lo.ToString("0.00") + " .. " + k.hi.ToString("0.00") + "  first " + k.first.ToString("0.00"));
                foreach (string q in story) s.AppendLine(q);
                System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "direksiyon-notu.txt"), s.ToString());
            }
            catch (System.Exception) { }
        }
        readonly List<string> story = new List<string>();
        void OnApplicationQuit() { WriteNote(); }

        /// <summary>Teaching: a picture of the part that is meant, with a light on it.</summary>
        void DrawPart(float cx, float y)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f); Color c = new Color(1f, 0.8f, 0.1f, 0.35f + pulse * 0.4f);
            if (step >= 1 && step <= 3) { Draw("pedallar", new Rect(cx - 240f, y, 480f, 320f)); Ball(cx - 240f + (step == 1 ? 460f : step == 2 ? 300f : 140f) * 0.8f, y + (step == 1 ? 130f : 145f) * 0.8f, 30f + pulse * 14f, c); }
            else if (step >= 7)
            {
                Texture2D t = Pic("vites"); int g = step - 7; const float k = 2.5f;                                       // only the knob, enlarged
                if (t != null) GUI.DrawTextureWithTexCoords(new Rect(cx - 160f, y, 320f, 320f), t, new Rect(136f / 400f, 1f - (261f + 128f) / 500f, 128f / 400f, 128f / 500f));
                float px = g == 6 ? 238f : 173f + g / 2 * 22f, py = g == 6 || g % 2 == 1 ? 350f : 300f; Ball(cx - 160f + (px - 136f) * k, y + (py - 261f) * k, 14f + pulse * 7f, c);
            }
            else if (step == 4) { Draw("vites", new Rect(cx - 128f, y, 256f, 320f)); }
            else { Draw("direksiyon", new Rect(cx - 160f, y, 320f, 320f)); if (step > 0) Ball(cx - 160f + (step == 5 ? 740f : 260f) * 0.32f, y + 340f * 0.32f, 18f + pulse * 9f, c); }
        }

        // ------------------------------------------------------------------ drawing

        GUIStyle boxS, titleS, bodyS, leftS, btnS, smallS;
        void Styles()
        {
            UITheme.GuiFont();
            if (boxS != null) return;
            Texture2D t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.06f, 0.96f)); t.Apply();
            boxS = new GUIStyle(GUI.skin.box); boxS.normal.background = t;
            titleS = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; titleS.normal.textColor = new Color(0f, 0.9f, 1f);
            bodyS = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true }; bodyS.normal.textColor = Color.white;
            smallS = new GUIStyle(bodyS) { fontSize = 17 };
            leftS = new GUIStyle(bodyS) { alignment = TextAnchor.MiddleLeft, fontSize = 19, wordWrap = false };
            btnS = new GUIStyle(GUI.skin.button) { fontSize = 18, richText = true };
        }
        static void Bar(Rect r, float v, Color c, bool centred = false)
        {
            Texture2D white = Texture2D.whiteTexture;
            Color was = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.12f); GUI.DrawTexture(r, white); GUI.color = c;
            if (centred) { float m = r.x + r.width * 0.5f, e = m + r.width * 0.5f * Mathf.Clamp(v, -1f, 1f); GUI.DrawTexture(new Rect(Mathf.Min(m, e) - 1.5f, r.y, Mathf.Abs(e - m) + 3f, r.height), white); }
            else GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v), r.height), white);
            GUI.color = was;
        }
        static string Dot(bool ok, string name, string extra = "") { return (ok ? "<color=#5BE36B>●</color>  " : "<color=#7A8494>○</color>  ") + name + (extra == "" ? "" : "  <color=#A3A9B9>" + extra + "</color>"); }
        string Extras() { string s = ""; foreach (InputDevice d in rig) if (d != wheel) s += (s == "" ? "" : ", ") + NameOf(d); return s; }

        void OnGUI()
        {
            bool tip = mode == Mode.Play && hint != "" && Time.unscaledTime < hintUntil;
            if (mode == Mode.Play && !tip || wheel == null && mode != Mode.Panel && mode != Mode.Map) return;
            Styles();
            GUI.depth = -900;
            float s = Screen.height / 1080f; Matrix4x4 m = GUI.matrix; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float W = Screen.width / s;
            if (mode == Mode.Ask) DrawAsk((W - 860f) * 0.5f); else if (mode == Mode.Teach) DrawTeach((W - 860f) * 0.5f); else if (mode == Mode.Map) DrawMap(W); else if (tip) DrawHint(W); else DrawPanel((W - 1100f) * 0.5f);
            GUI.matrix = m;
        }

        void DrawAsk(float x)
        {
            bool pedals = guessGas != null; float y = 110f; string extra = Extras();
            GUI.Box(new Rect(x, y, 860, 350), GUIContent.none, boxS);
            GUI.Label(new Rect(x, y + 20, 860, 44), "DİREKSİYON BAĞLI", titleS);
            GUI.Label(new Rect(x + 30, y + 66, 800, 34), Title(), bodyS);
            GUI.Label(new Rect(x + 20, y + 104, 820, 34), Dot(true, "Direksiyon") + "      " + Dot(pedals, "Pedallar", pedals ? "" : armed ? "henüz tanınmadı" : "bakılıyor") + (extra == "" ? "" : "      " + Dot(true, "Ek", extra)), extra.Length > 30 ? smallS : bodyS);
            GUI.Label(new Rect(x + 30, y + 146, 800, 62), "Direksiyon moduna geçilsin mi?" + (map.taught || IsPxn(wheel) ? "" : " Geçersen pedalları, vitesi ve tuşları birer kez tanıtacaksın."), bodyS);
            GUI.Label(new Rect(x, y + 214, 430, 40), "<color=#5BE36B>" + (pedals ? "GAZA BAS" : "SAĞA ÇEVİR") + "</color>  EVET", bodyS);
            GUI.Label(new Rect(x + 430, y + 214, 430, 40), "<color=#FF6A6A>" + (pedals ? "FRENE BAS" : "SOLA ÇEVİR") + "</color>  HAYIR", bodyS);
            Bar(new Rect(x + 90, y + 260, 250, 12), holdSide > 0 ? hold / 0.7f : 0f, new Color(0.36f, 0.89f, 0.42f)); Bar(new Rect(x + 520, y + 260, 250, 12), holdSide < 0 ? hold / 0.7f : 0f, new Color(1f, 0.42f, 0.42f));
            GUI.Label(new Rect(x, y + 296, 860, 30), "<color=#A3A9B9>Klavyeden: ENTER evet  ·  ESC hayır</color>", smallS);
        }

        void DrawTeach(float x)
        {
            Step s = StepOf(step); float y = 110f;
            GUI.Box(new Rect(x, y, 860, 620), GUIContent.none, boxS); DrawPart(x + 430f, y + 280f);
            GUI.Label(new Rect(x, y + 16, 860, 30), "<color=#A3A9B9>DİREKSİYONU TANITMA  ·  " + (solo ? "TEK PARÇA" : step < 7 ? (step + 1) + " / 8" : "VİTES KOLU") + "</color>", smallS);
            GUI.Label(new Rect(x, y + 52, 860, 48), s.title, titleS);
            GUI.Label(new Rect(x + 40, y + 106, 780, 62), s.hint, bodyS);
            float most = 0f;
            if (based) for (int i = 0; i < ctls.Count && i < low.Length; i++) if (!ctls[i].button && (step > 0 || ctls[i] == SteerGuess())) most = Mathf.Max(most, high[i] - low[i]);
            if (step <= 4) Bar(new Rect(x + 130, y + 186, 600, 16), most * (step == 0 ? 2.5f : 0.5f), new Color(0f, 0.9f, 1f));
            GUI.Label(new Rect(x, y + 230, 860, 34), "<color=#A3A9B9>" + (s.optional ? "BOŞLUK  atla      " : "") + "GERİ SİLME  vazgeç</color>", bodyS);
        }

        void DrawPanel(float x)
        {
            float y = 60f; GUI.Box(new Rect(x, y, 1100, 950), GUIContent.none, boxS);
            GUI.Label(new Rect(x, y + 18, 1100, 44), "DİREKSİYON", titleS);
            if (wheel == null)
            {
                GUI.Label(new Rect(x + 60, y + 80, 980, 90), "Takılı direksiyon bulunamadı. USB'den takınca oyun kendisi soracak. Aşağıda görünüyorsa adına tıkla.", bodyS);
                float q = y + 190f;
                foreach (InputDevice d in InputSystem.devices)
                {
                    if (!IsStick(d)) continue;
                    if (GUI.Button(new Rect(x + 200, q, 700, 46), NameOf(d) + "   ·   BU BENİM DİREKSİYONUM", btnS)) { PlayerPrefs.SetString("wk_wheel_own", FullName(d)); PlayerPrefs.Save(); dirty = true; return; }
                    q += 54f;
                }
                if (GUI.Button(new Rect(x + 400, y + 880, 300, 50), "KAPAT", btnS)) Close();
                return;
            }
            string extra = Extras();
            string[] part = { "Direksiyon", "Gaz", "Fren", "Debriyaj", "El freni" }; string[] ids = { map.steer, map.gas, map.brake, map.clutch, map.hand };
            float[] val = { SteerNow(), Pedal(map.gas, map.gas0, map.gas1), Pedal(map.brake, map.brake0, map.brake1), Pedal(map.clutch, map.clutch0, map.clutch1), Pedal(map.hand, map.hand0, map.hand1) };
            GUI.Label(new Rect(x + 40, y + 64, 1020, 32), "<color=#A3A9B9>" + Title() + (extra == "" ? "" : "   +   " + extra) + "</color>", smallS);
            for (int i = 0; i < 5; i++)
            {
                float r = y + 112 + i * 38; bool ok = Has(ids[i]);
                GUI.Label(new Rect(x + 40, r, 250, 32), Dot(ok, part[i], ok ? "" : "yok"), leftS); Bar(new Rect(x + 260, r + 10, 270, 12), val[i], new Color(0f, 0.9f, 1f), i == 0);
            }
            bool paddles = Has(map.up) && Has(map.down);
            GUI.Label(new Rect(x + 40, y + 302, 500, 32), Dot(paddles, "Yan kollar", paddles ? "" : "yok"), leftS);
            string lever = "boşta"; for (int i = 0; i < 7; i++) if (Held(map.gears[i])) lever = i == 6 ? "R" : (i + 1).ToString();
            GUI.Label(new Rect(x + 40, y + 340, 500, 32), Dot(HasH, "H vites kolu", HasH ? lever : "yok"), leftS);

            if (GUI.Button(new Rect(x + 40, y + 396, 490, 48), "DİREKSİYON MODU  ·  " + (map.on ? "AÇIK" : "KAPALI"), btnS)) { if (!map.taught) { Teach(); return; } map.on = !map.on; Save(); }
            if (GUI.Button(new Rect(x + 40, y + 452, 490, 48), "VİTES  ·  " + BoxNames[map.box], btnS))
            {
                map.box = (map.box + 1) % 4; if (map.box == 2 && !paddles) map.box = 3; if (map.box == 3 && !HasH) map.box = 0;
                box = map.box == 0 ? 1 : map.box; Save();
            }
            GUI.Label(new Rect(x + 40, y + 512, 490, 30), "Hassasiyet  " + map.sens.ToString("0.0") + "   <color=#A3A9B9>(yüksek = az çevirince çok döner)</color>", leftS);
            float ns = GUI.HorizontalSlider(new Rect(x + 40, y + 550, 490, 24), map.sens, 1f, 5f); if (Mathf.Abs(ns - map.sens) > 0.01f) { map.sens = ns; sensDirty = true; }
            if (sensDirty && Event.current.rawType == EventType.MouseUp) { sensDirty = false; Save(); }
            if (GUI.Button(new Rect(x + 40, y + 590, 490, 48), "TUŞ HARİTASI  (RESİMLİ)", btnS)) { OpenMap(0); return; }
            if (GUI.Button(new Rect(x + 40, y + 646, 490, 48), "TUŞLARI RESME TANIT", btnS)) { if (!map.taught) Teach(); else { OpenMap(0); StartSpots(); } return; }
            if (GUI.Button(new Rect(x + 40, y + 702, 490, 48), "ÖNERİLEN TUŞ DÜZENİNE DÖN", btnS)) { Layout(); Save(); }
            if (GUI.Button(new Rect(x + 40, y + 758, 490, 48), "HER ŞEYİ BAŞTAN TANIT", btnS)) { Teach(); return; }
            GUI.Label(new Rect(x + 40, y + 812, 490, 56), "<color=#A3A9B9>Direksiyondaki yön tuşları: arabada korna, telefon ve radyo; yayayken kamera; menülerde imleç (" + SpotName(0) + " seç, " + SpotName(1) + " geri).</color>", smallS);

            GUI.Label(new Rect(x + 590, y + 112, 460, 32), "TUŞLAR  <color=#A3A9B9>(değiştirmek için tıkla)</color>", leftS);
            for (int i = 0; i < Acts.Length; i++)
            {
                Rect r = new Rect(x + 590, y + 152 + i * 52, 470, 46);
                Color was = GUI.backgroundColor; if (Held(map.act[i])) GUI.backgroundColor = new Color(0.2f, 1f, 0.5f); else if (bind == i) GUI.backgroundColor = new Color(1f, 0.8f, 0.2f);
                if (GUI.Button(r, Acts[i].name + "   ·   " + (bind == i ? "DİREKSİYONDA BİR TUŞA BAS" : "<color=#7FE0FF>" + Big(Short(map.act[i]), 32) + "</color>"), btnS)) { bind = i; boundAt = Time.unscaledTime; }
                GUI.backgroundColor = was;
            }
            if (GUI.Button(new Rect(x + 400, y + 880, 300, 50), "TAMAM  (ENTER)", btnS)) { Save(); Close(); }
        }

        // ------------------------------------------------------------------ QA (WheelQa below)
        public string QaState { get { return "mode=" + mode + " on=" + On + " wheel=" + (wheel != null ? NameOf(wheel) : "-") + " step=" + step + " box=" + box + " gear=" + gear + " steer=" + Steer.ToString("0.00") + " gas=" + Gas.ToString("0.00") + " brake=" + Brake.ToString("0.00") + " clutch=" + Clutch.ToString("0.00") + " hand=" + Hand.ToString("0.00"); } }
        public int QaStep { get { return mode == Mode.Teach ? step : mode == Mode.Ask ? -1 : mode == Mode.Panel || mode == Mode.Map ? 99 : 100; } }
        public bool QaReady { get { return mode == Mode.Ask ? armed : based; } }
        public void QaClose() { Close(); }
        public int QaSpot { get { return mode == Mode.Map ? askSpot : -1; } }
        public string QaHat { get { string s = ""; foreach (string d in new[] { "up", "down", "left", "right" }) if (HatKey(d, false)) s += d + " "; return s == "" ? "-" : s; } }
        public void QaPick(int i) { pick = i; }
        public void QaEndSpots() { EndSpots(); }
        /// <summary>The number of a button of the wheel that has no place on the picture yet.</summary>
        public int QaFree() { foreach (string id in FreeButtons()) if (System.Array.IndexOf(map.spot, id) < 0) return id.EndsWith("/trigger") ? 1 : Number(id); return 1; }
        public void QaForget() { if (wheel != null) PlayerPrefs.DeleteKey(Slot); PlayerPrefs.Save(); }
    }

    /// <summary>Old menu module (phones, Linux): only the keyboard moves the selection while a wheel is plugged in.</summary>
    public class KeysOnlyInput : BaseInput
    {
        public override float GetAxisRaw(string axis) { return WheelSupport.Present ? WheelSupport.Keys(axis) : base.GetAxisRaw(axis); }
    }

    /// <summary>QA: -vcWheel logi|thrust|parts|nopedal [-vcWheelNo] [-vcWheelShots prefix]: pretends that such a set is plugged in (real HID descriptions and reports), answers the questions and drives.</summary>
    static class WheelQa
    {
        public static readonly bool On = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcWheel") >= 0;
        public static readonly bool NoQuick = On && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "v9walk") < 0;
        struct Report : UnityEngine.InputSystem.LowLevel.IInputStateTypeInfo
        {
            public ulong a, b, c;
            public UnityEngine.InputSystem.Utilities.FourCC format { get { return new UnityEngine.InputSystem.Utilities.FourCC('H', 'I', 'D'); } }
        }
        class Fake
        {
            public string name, maker; public UnityEngine.InputSystem.HID.HID.HIDDeviceDescriptor h; public readonly Dictionary<int, int> v = new Dictionary<int, int>();   // page * 1000 + usage -> raw value
            public InputDevice Dev { get { foreach (InputDevice q in InputSystem.devices) if (q.description.product == name) return q; return null; } }
            public void Plug() { InputSystem.AddDevice(new UnityEngine.InputSystem.Layouts.InputDeviceDescription { interfaceName = "HID", product = name, manufacturer = maker, capabilities = h.ToJson() }); }
            public void Pull() { InputDevice d = Dev; if (d != null) InputSystem.RemoveDevice(d); }
            public void Set(int page, int usage, int raw) { v[page * 1000 + usage] = raw; Send(); }
            public void Send()
            {
                Report r = new Report(); InputDevice d = Dev; if (d == null) return;
                foreach (var e in h.elements)
                {
                    int raw; if (!v.TryGetValue((int)e.usagePage * 1000 + e.usage, out raw)) raw = 0;
                    for (int i = 0; i < e.reportSizeInBits; i++) if ((raw >> i & 1) != 0) { int at = e.reportOffsetInBits + i; if (at < 64) r.a |= 1UL << at; else if (at < 128) r.b |= 1UL << (at - 64); else r.c |= 1UL << (at - 128); }
                }
                InputSystem.QueueStateEvent(d, r);
            }
        }
        static Fake Make(string name, string maker, int buttons, params int[] el)      // page, usage, bits, max ...
        {
            var b = new UnityEngine.InputSystem.HID.HID.HIDDeviceDescriptorBuilder(UnityEngine.InputSystem.HID.HID.GenericDesktop.Joystick).StartReport(UnityEngine.InputSystem.HID.HID.HIDReportType.Input);
            for (int i = 0; i < el.Length; i += 4) b = b.AddElement((UnityEngine.InputSystem.HID.HID.UsagePage)el[i], el[i + 1], el[i + 2]).WithLogicalMinMax(0, el[i + 3]);
            for (int i = 1; i <= buttons; i++) b = b.AddElement(UnityEngine.InputSystem.HID.HID.UsagePage.Button, i, 1).WithLogicalMinMax(0, 1);
            Fake f = new Fake { name = name, maker = maker, h = b.Finish() };
            if (name.Contains("V9GEN2")) for (int i = 0; i < f.h.elements.Length; i++) if (f.h.elements[i].usage == 57) { f.h.elements[i].logicalMin = 1; f.h.elements[i].flags |= UnityEngine.InputSystem.HID.HID.HIDElementFlags.NullState; } f.h.vendorId = 0x1234; f.h.productId = name.Length;
            return f;
        }
        static System.Collections.IEnumerator Wait(float s) { float t = Time.unscaledTime + s; while (Time.unscaledTime < t) yield return null; }
        static System.Collections.IEnumerator Slide(Fake f, int[] c, int from, int to, float s) { for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / s) { f.Set(c[0], c[1], (int)Mathf.Lerp(from, to, t)); yield return null; } f.Set(c[0], c[1], to); }
        static System.Collections.IEnumerator Tap(Fake f, int button) { f.Set(9, button, 1); yield return Wait(0.2f); f.Set(9, button, 0); yield return Wait(0.2f); }
        static void Shot(string n) { string[] a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-vcWheelShots"); if (i >= 0) ScreenCapture.CaptureScreenshot(a[i + 1] + "_" + n + ".png"); }

        /// <summary>On foot, answers, phone and pause menu with the wheel only.</summary>
        static System.Collections.IEnumerator Walk(Fake b, WheelSupport w)
        {
            while (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing || GameManager.I.Player == null || !GameManager.I.CanControl) yield return null;
            for (float t = Time.unscaledTime + 6f; w.QaSpot < 0 && Time.unscaledTime < t;) yield return null;
            yield return Wait(0.5f); Shot("dort"); yield return Wait(0.3f); foreach (int q in new[] { 1, 2, 3, 4 }) { Debug.Log("[QA] wheel four spot=" + w.QaSpot); yield return Tap(b, q); yield return Wait(0.2f); }
            yield return Wait(0.6f); GameManager g = GameManager.I; Transform pl = g.Player.transform, cam = Camera.main.transform; Vector3 at = pl.position; float yaw = cam.eulerAngles.y;
            System.Func<string> lockS = () => " lock=" + Cursor.lockState + " menu=" + WheelSupport.Menu;
            b.Set(1, 48, 60000); yield return Wait(1f); Debug.Log("[QA] wheel turned on foot: moved=" + (pl.position - at).magnitude.ToString("0.00") + lockS()); b.Set(1, 48, 32767);
            b.Set(1, 50, 65535); yield return Wait(1f); Debug.Log("[QA] wheel gas walks: " + Vector3.Dot(pl.position - at, Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized).ToString("0.00")); b.Set(1, 50, 0); yield return Wait(0.4f); at = pl.position;
            b.Set(1, 53, 65535); yield return Wait(1f); Debug.Log("[QA] wheel brake walks: " + Vector3.Dot(pl.position - at, Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized).ToString("0.00")); b.Set(1, 53, 0); yield return Wait(0.4f); at = pl.position; yaw = cam.eulerAngles.y;
            b.Set(1, 57, 3); yield return Wait(0.8f); b.Set(1, 57, 0); Debug.Log("[QA] wheel cross looks: yaw=" + Mathf.DeltaAngle(yaw, cam.eulerAngles.y).ToString("0") + " moved=" + (pl.position - at).magnitude.ToString("0.00"));
            for (int i = 0; i < 3; i++)
            {
                int got = -1; ReplyPrompt.Offer(g.Player, "Geliyorum teyzem", "Acelem var", "Umursama", q => got = q, 6f); yield return Wait(0.6f); if (i == 0) { Shot("cevap"); yield return Wait(0.3f); }
                yield return Tap(b, i == 0 ? 3 : i == 1 ? 4 : 2); Debug.Log("[QA] wheel answer " + i + " -> " + got + " car=" + g.InVehicle + " cover=" + g.Player.IsCrouching);
            }
            yield return Tap(b, 7); yield return Wait(1.2f); Debug.Log("[QA] wheel phone" + lockS()); b.Set(1, 57, 3); yield return Wait(0.5f); b.Set(1, 57, 0); yield return Wait(0.2f); Debug.Log("[QA] wheel pointer " + PadSupport.QaPointer); Shot("telefon"); yield return Wait(0.3f);
            yield return Tap(b, 2); yield return Wait(1.2f); Debug.Log("[QA] wheel phone closed" + lockS());
            yield return Tap(b, 10); yield return Wait(0.8f); Debug.Log("[QA] wheel pause" + lockS() + " time=" + Time.timeScale);
            UnityEngine.UI.Button aim = null; foreach (UnityEngine.UI.Button q in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)) if (q.isActiveAndEnabled && q.interactable) { var tx = q.GetComponentInChildren<UnityEngine.UI.Text>(); if (tx != null && tx.text.Contains("AYARLAR")) aim = q; }
            if (aim == null) { string all = ""; foreach (UnityEngine.UI.Text q in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) if (q.isActiveAndEnabled && q.text.Length < 24) all += q.text + "|"; Debug.Log("[QA] wheel no settings button: " + all); Shot("menu"); }
            else
            {
                bool hit = false; aim.onClick.AddListener(() => hit = true); RectTransform rt = (RectTransform)aim.transform; Vector2 to = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                b.Set(1, 57, 1); yield return Wait(0.1f); b.Set(1, 57, 0); yield return null; yield return null;
                for (float t = Time.unscaledTime + 8f; Time.unscaledTime < t;)
                {
                    Vector2 d = to - PadSupport.QaPointer; if (d.magnitude < 12f) break;
                    b.Set(1, 57, Mathf.Abs(d.x) > 9f ? d.x > 0f ? 3 : 7 : d.y > 0f ? 1 : 5); yield return null; b.Set(1, 57, Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) > 60f ? Mathf.Abs(d.x) > 9f ? d.x > 0f ? 3 : 7 : d.y > 0f ? 1 : 5 : 0); yield return null;
                }
                b.Set(1, 57, 0); yield return Wait(0.2f); Debug.Log("[QA] wheel pointer at " + PadSupport.QaPointer + " button " + to + " over=" + PadSupport.OverButton); Shot("menu"); yield return Wait(0.3f);
                yield return Tap(b, 1); yield return Wait(0.4f); Debug.Log("[QA] wheel clicked=" + hit); Shot("ayar"); yield return Wait(0.3f);
            }
        }

        public static System.Collections.IEnumerator Run(WheelSupport w)
        {
            string[] args = System.Environment.GetCommandLineArgs(); string kind = args[System.Array.IndexOf(args, "-vcWheel") + 1]; bool refuse = System.Array.IndexOf(args, "-vcWheelNo") >= 0;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true;      // the test window is often not in front
            yield return Wait(2f);
            const int mid = 32767, full = 65535; int[] wh = { 1, 48 }, gas = null, brake = null, clutch = null; int off = 255, press = 0, upB = 5, downB = 6, g1 = 0;
            Fake b, p, shift, hb = null;
            if (kind == "logi")          // pedals rest at 255
            {
                b = p = shift = Make("QA G29 Driving Force Racing Wheel", "Logitech", 25, 1, 48, 16, 65535, 1, 50, 8, 255, 1, 53, 8, 255, 1, 49, 8, 255, 1, 57, 4, 7);
                gas = new[] { 1, 50 }; brake = new[] { 1, 53 }; clutch = new[] { 1, 49 }; g1 = 13; b.v[1057] = 8;
            }
            else if (kind == "thrust")   // 10 bits, rest at 1023
            {
                b = p = shift = Make("QA T300RS Racing wheel", "Thrustmaster", 13, 1, 48, 16, 65535, 1, 49, 10, 1023, 1, 53, 10, 1023, 1, 54, 10, 1023, 1, 57, 4, 7);
                gas = new[] { 1, 53 }; brake = new[] { 1, 49 }; clutch = new[] { 1, 54 }; off = 1023; upB = 2; downB = 1; b.v[1057] = 8;
            }
            else if (kind.StartsWith("v9"))
            {
                b = p = shift = Make("V9GEN2 QA", "LiteStar", 54, 1, 48, 16, 65535, 1, 49, 16, 65535, 1, 50, 16, 65535, 1, 51, 16, 65535, 1, 52, 16, 65535, 1, 53, 16, 65535, 1, 54, 16, 65535, 1, 57, 4, 8);
                gas = new[] { 1, 50 }; brake = new[] { 1, 53 }; clutch = new[] { 1, 54 }; off = 0; press = full; upB = 15; downB = 14; g1 = 17; b.v[1049] = b.v[1051] = b.v[1052] = mid;
            }
            else if (kind == "nopedal") b = p = shift = Make("QA Unknown Racing Wheel", "Nobody", 12, 1, 48, 16, 65535);
            else                         // everything on its own plug: pedals on the simulation page (rest at 0), a shifter and a handbrake
            {
                p = Make("QA USB Pedals", "Maker", 1, 2, 196, 12, 4095, 2, 197, 12, 4095, 2, 198, 12, 4095);
                shift = Make("QA USB Shifter", "Maker", 8); hb = Make("QA USB Handbrake", "Maker", 1, 1, 50, 16, 65535);
                b = Make("QA Direct Drive Racing Wheel", "Maker", 20, 1, 48, 16, 65535);
                gas = new[] { 2, 196 }; brake = new[] { 2, 197 }; clutch = new[] { 2, 198 }; off = 0; press = 4095; g1 = 1;
            }
            PlayerPrefs.DeleteKey("wk_wheel_" + b.name);
            if (kind == "v9old" || kind == "v9walk")
            {
                string q = "V9GEN2 QA|/"; var o = new System.Text.StringBuilder("{'taught':true,'on':true,'steer':'@stick/x','gas':'@z','brake':'@rz','clutch':'','hand':'@slider','up':'@button15','down':'@button14','steerSign':1,'gas0':-1,'gas1':1,'brake0':-1,'brake1':1,'clutch0':0,'clutch1':1,'hand0':-1,'hand1':1,'gears':['@button17','@button18','@button19','@button20','@button21','@button22',''],'act':['@trigger','@button12','@button2','@button3','@button4','@button5','@button6','@button7','@button8','@button9','@button10'],'box':2,'sens':2.2}");
                PlayerPrefs.SetString("wk_wheel_" + b.name, o.Replace('\'', '"').Replace("@", q).ToString());
            }
            List<Fake> all = new List<Fake>(); foreach (Fake f in new[] { p, shift, hb, b }) if (f != null && !all.Contains(f)) all.Add(f);
            foreach (Fake f in all) f.Plug();
            b.v[1048] = mid; if (gas != null) foreach (int[] q in new[] { gas, brake, clutch }) p.v[q[0] * 1000 + q[1]] = off;
            yield return null; yield return null; yield return null; foreach (Fake f in all) f.Send();
            if (kind == "v9walk") { yield return Walk(b, w); w.QaForget(); Debug.Log("[QA] wheel done"); yield break; }
            if (kind == "v9old") { yield return Wait(1f); Debug.Log("[QA] wheel mended " + w.QaState + " " + PlayerPrefs.GetString("wk_wheel_" + b.name)); goto drive; }
            for (float t = Time.unscaledTime + 10f; w.QaStep != -1 || !w.QaReady;) { if (Time.unscaledTime > t) { Debug.Log("[QA] wheel NOT ASKED " + w.QaState); yield break; } yield return null; }
            yield return Wait(0.6f); Debug.Log("[QA] wheel asked " + w.QaState); Shot("sor"); yield return Wait(0.3f);
            if (gas != null) { int[] q = refuse ? brake : gas; yield return Slide(p, q, off, press, 0.3f); yield return Wait(1.1f); yield return Slide(p, q, press, off, 0.3f); }
            else { int to = refuse ? 0 : full; yield return Slide(b, wh, mid, to, 0.4f); yield return Wait(1f); yield return Slide(b, wh, to, mid, 0.2f); }
            yield return Wait(0.2f); Debug.Log("[QA] wheel answered " + w.QaState);
            if (refuse) { Debug.Log("[QA] wheel done"); yield break; }
            for (int st = w.QaStep; st <= 13 && w.QaStep == st; st++)
            {
                while (!w.QaReady && w.QaStep == st) yield return null;
                yield return Wait(0.15f);
                if (st == 0) { yield return Slide(b, wh, mid, 52000, 0.8f); yield return Wait(0.3f); yield return Slide(b, wh, 52000, mid, 0.4f); }
                else if (st <= 3 && gas != null) { int[] q = st == 1 ? gas : st == 2 ? brake : clutch; yield return Slide(p, q, off, press, 0.4f); if (st == 1) Shot("tanit"); yield return Wait(0.7f); yield return Slide(p, q, press, off, 0.4f); }
                else if (st <= 2) yield return Tap(b, st);
                else if (st == 4 && hb != null) { yield return Slide(hb, new[] { 1, 50 }, 0, full, 0.3f); yield return Wait(0.3f); yield return Slide(hb, new[] { 1, 50 }, full, 0, 0.3f); }
                else if (st == 5) yield return Tap(b, upB);
                else if (st == 6) yield return Tap(b, downB);
                else if (st >= 7 && g1 > 0) yield return Tap(shift, g1 + st - 7);
                for (float t = Time.unscaledTime + 14f; w.QaStep == st;) { if (Time.unscaledTime > t) { Debug.Log("[QA] wheel STUCK at step " + st); yield break; } yield return null; }
            }
            yield return Wait(0.6f); Debug.Log("[QA] wheel taught " + w.QaState + " spot=" + w.QaSpot); Shot("tuslar"); yield return Wait(0.4f);
            for (int n = 0, s0 = w.QaSpot; w.QaSpot >= 0 && n < 14; n++) { int s1 = w.QaSpot; yield return Tap(b, w.QaFree()); if (w.QaSpot == s1) { Debug.Log("[QA] wheel spot " + s1 + " not taken"); w.QaEndSpots(); } }
            Debug.Log("[QA] wheel spots " + PlayerPrefs.GetString("wk_wheel_" + b.name));
            if (kind == "v9") { b.Set(9, 5, 1); p.Set(clutch[0], clutch[1], press / 2); b.Set(9, 19, 1); }
            yield return Wait(0.3f); Shot("harita"); yield return Wait(0.5f);
            if (kind == "v9") { b.Set(9, 5, 0); p.Set(clutch[0], clutch[1], off); b.Set(9, 19, 0); w.QaPick(4); yield return Wait(0.3f); Shot("sec"); yield return Wait(0.4f); b.Set(1, 57, 1); yield return Wait(0.2f); Debug.Log("[QA] wheel cross up " + w.QaHat); b.Set(1, 57, 7); yield return Wait(0.2f); Debug.Log("[QA] wheel cross left " + w.QaHat); b.Set(1, 57, 0); yield return Wait(0.2f); Debug.Log("[QA] wheel cross free " + w.QaHat); WheelSupport.OpenMap(1); yield return Wait(0.3f); Shot("ps"); yield return Wait(0.4f); WheelSupport.OpenMap(2); yield return Wait(0.3f); Shot("xbox"); yield return Wait(0.4f); }
            WheelSupport.OpenPanel(); yield return Wait(0.3f); Shot("panel"); yield return Wait(0.6f); w.QaClose();
            if (kind == "v9") { w.QaForget(); Debug.Log("[QA] wheel done"); yield break; }      // (v9old does the driving)
            drive:
            while (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing || GameManager.I.Player == null || !GameManager.I.CanControl) yield return null;
            yield return Wait(2f);
            PlayerController pl = GameManager.I.Player;
            Vehicle car = VehicleFactory.Spawn("sport", new Vector3(pl.transform.position.x - 15f, 0.3f, -3f), 90f, false, false);
            for (int i = 0; car == null && i < GameData.Vehicles.Count; i++) if (GameData.Vehicles[i].cls == VehicleClass.Sport) car = VehicleFactory.Spawn(GameData.Vehicles[i].id, new Vector3(pl.transform.position.x - 15f, 0.3f, -3f), 90f, false, false);
            if (car == null) { Debug.Log("[QA] wheel no car"); yield break; }
            pl.EnterVehicle(car); yield return Wait(1f); Rigidbody body = car.GetComponent<Rigidbody>(); Vector3 home = car.transform.position;
            System.Action<string> tell = t => Debug.Log("[QA] wheel " + t + ": fwd=" + (Vector3.Dot(body.linearVelocity, car.transform.forward) * 3.6f).ToString("0.0") + " max=" + car.def.maxSpeed + " yaw=" + car.transform.eulerAngles.y.ToString("0") + " shown=" + car.Gear + " " + w.QaState);
            System.Action again = () => { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.position = home; body.rotation = Quaternion.Euler(0f, 90f, 0f); car.transform.SetPositionAndRotation(home, Quaternion.Euler(0f, 90f, 0f)); car.health = car.maxHealth; };
            yield return Wait(1.5f); tell("untouched");
            if (gas == null)
            {
                b.Set(9, 1, 1); yield return Wait(2.5f); tell("button gas"); b.Set(1, 48, 40000); yield return Wait(0.6f); tell("right"); b.Set(1, 48, mid); b.Set(9, 1, 0);
                b.Set(9, 2, 1); yield return Wait(1.5f); tell("button brake"); b.Set(9, 2, 0); Debug.Log("[QA] wheel done"); yield break;
            }
            p.Set(gas[0], gas[1], (off + press) / 2); yield return Wait(1.2f); tell("half gas"); p.Set(gas[0], gas[1], press); yield return Wait(1.2f); tell("full gas"); Shot("surus");
            b.Set(1, 48, 40000); yield return Wait(0.6f); tell("right"); b.Set(1, 48, 25500); yield return Wait(0.6f); tell("left"); b.Set(1, 48, mid);
            p.Set(gas[0], gas[1], off); p.Set(brake[0], brake[1], press); yield return Wait(1f); tell("brake"); yield return Wait(2.5f); tell("auto reverse"); p.Set(brake[0], brake[1], off); again(); yield return Wait(0.5f);
            yield return Tap(b, upB); tell("paddle up"); while (WheelSupport.GearNow < 1) yield return Tap(b, upB);
            p.Set(gas[0], gas[1], press); yield return Wait(3f); tell("gear 1 full"); yield return Tap(b, upB); yield return Wait(2f); tell("gear 2 full"); Shot("ipucu"); yield return Wait(0.2f); p.Set(gas[0], gas[1], off);
            yield return Tap(b, downB); yield return Wait(0.8f); tell("engine brake in 1"); p.Set(brake[0], brake[1], press); yield return Wait(3f); tell("manual brake, must not reverse"); p.Set(brake[0], brake[1], off); again(); yield return Wait(0.3f);
            b.Set(9, upB, 1); b.Set(9, downB, 1); yield return Wait(0.3f); b.Set(9, upB, 0); b.Set(9, downB, 0); yield return Wait(0.2f); tell("both paddles = automatic");
            if (g1 > 0)
            {
                shift.Set(9, g1, 1); yield return Wait(0.3f); tell("H first"); p.Set(gas[0], gas[1], press); yield return Wait(2f); tell("H first gas");
                p.Set(clutch[0], clutch[1], press); shift.Set(9, g1, 0); yield return Wait(0.3f); tell("H clutch"); shift.Set(9, g1 + 1, 1); p.Set(clutch[0], clutch[1], off); yield return Wait(1.5f); tell("H second"); shift.Set(9, g1 + 1, 0); yield return Wait(0.5f); tell("H neutral"); p.Set(gas[0], gas[1], off);
                again(); yield return Wait(0.3f); shift.Set(9, kind == "v9old" ? 24 : g1 + 6, 1); yield return Wait(0.6f); p.Set(gas[0], gas[1], press); yield return Wait(1.5f); tell("H reverse"); p.Set(gas[0], gas[1], off);
                if (kind == "v9old")
                {
                    shift.Set(9, 24, 0); again(); yield return Wait(0.6f); shift.Set(9, 22, 1); yield return Wait(0.3f); p.Set(gas[0], gas[1], press); yield return Wait(1.5f); tell("lever in six from standing = reverse"); p.Set(gas[0], gas[1], off); shift.Set(9, 22, 0);
                    again(); for (int i = 0; i < 12; i++) { body.linearVelocity = car.transform.forward * 30f; yield return null; if (i == 6) shift.Set(9, 22, 1); } tell("lever in six at speed = sixth"); shift.Set(9, 22, 0);
                }
                if (hb != null) { hb.Set(1, 50, full); yield return Wait(1.5f); tell("handbrake"); hb.Set(1, 50, 0); }
                shift.Set(9, kind == "v9old" ? 24 : g1 + 6, 0);
            }
            b.Pull(); yield return Wait(0.5f); Debug.Log("[QA] wheel unplugged " + w.QaState + " v=" + GInput.GetAxisRaw("Vertical") + " h=" + GInput.GetAxisRaw("Horizontal"));
            b.Plug(); yield return Wait(0.3f); b.Send(); yield return Wait(0.5f); Debug.Log("[QA] wheel back " + w.QaState); w.QaForget(); Debug.Log("[QA] wheel done");
        }
    }
}
