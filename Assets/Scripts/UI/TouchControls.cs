using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Android controls: a floating joystick on the left, camera drag on the right, context buttons for walking
    /// and for driving. Only exists on mobile (or with -vcTouch). Everything is injected through GInput.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public static TouchControls I;

        private Canvas canvas;
        private RectTransform safe;
        private GameObject footRoot, carRoot, topRoot, backBtn, skipBtn, deathBtn;
        private StickArea stick;
        private TButton sprintBtn, crouchBtn, aimBtn, carAimBtn;
        private Text actionLabel, carActionLabel;
        private bool flying;
        private TButton liftLabel, sinkLabel;
        private bool sprintOn, crouchOn, aimOn, carAimOn;
        private int lastMode = -1;

        public static void Create(Transform parent)
        {
            if (!GInput.Mobile || I != null) return;
            GameObject go = new GameObject("TouchControls");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<TouchControls>();
            I.Build();
        }

        /// <summary>True when this screen point is on a button, an answer or the on-screen keyboard.</summary>
        public static bool OverButton(Vector2 screen) { return StickArea.OverButton(screen); }

        // ------------------------------------------------------------------ widgets

        class TButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action down, up;
            public Image fill;
            public Color idle, active;
            public bool latched;
            int pointers;   // fingers currently on this button
            public void OnPointerDown(PointerEventData e) { pointers++; if (pointers == 1 && down != null) down(); if (fill != null) fill.color = active; }
            public void OnPointerUp(PointerEventData e) { if (pointers <= 0) return; pointers--; if (pointers > 0) return; Release(); }
            void Release() { if (up != null) up(); if (fill != null && !latched) fill.color = idle; }
            // hidden while held (got in/out of a car, opened the map...): let go, so GAZ / ATEŞ never stay stuck on
            void OnDisable() { if (pointers > 0) { pointers = 0; Release(); } }
            public void SetLatched(bool on) { latched = on; if (fill != null) fill.color = on ? active : idle; }
        }

        /// <summary>
        /// The movement stick reads the raw touches itself instead of waiting for UI events: no other canvas,
        /// panel or safe-area quirk can swallow it. Any finger that lands in the lower-left zone (and not on a
        /// button) grabs the stick; the pad jumps under the thumb and returns home when it is let go.
        /// </summary>
        class StickArea : MonoBehaviour
        {
            public const int MouseFinger = 1000;
            public static int Finger = -1;              // finger currently driving the stick (-1: none)

            public RectTransform area, basePad, knob, ring;
            public float radius = 120f;
            private Vector2 center, home;
            private Image baseImg, knobImg, ringImg;
            private static readonly System.Collections.Generic.List<RaycastResult> hits = new System.Collections.Generic.List<RaycastResult>();
            private static PointerEventData probe;
            private static EventSystem probeOwner;

            public void Init()
            {
                baseImg = basePad.GetComponent<Image>();
                knobImg = knob.GetComponent<Image>();
                ringImg = ring.GetComponent<Image>();
                Idle();
            }

            Vector2 Home()
            {
                Rect r = area.rect;
                // a comfortable thumb spot, kept clear of the screen edges on small and large phones
                return new Vector2(Mathf.Clamp(r.width * 0.15f, 210f, 360f), Mathf.Clamp(r.height * 0.27f, 200f, 300f));
            }

            void Idle()
            {
                home = Home();
                center = home;
                basePad.anchoredPosition = home; ring.anchoredPosition = home; knob.anchoredPosition = home;
                baseImg.color = new Color(0f, 0f, 0f, 0.28f);
                ringImg.color = new Color(1f, 1f, 1f, 0.35f);
                knobImg.color = new Color(1f, 1f, 1f, 0.55f);
            }

            static bool InZone(Vector2 screen)
            {
                return screen.x < Screen.width * 0.46f && screen.y < Screen.height * 0.72f;
            }

            /// <summary>True when the touch starts on a real button (those keep the touch, the stick ignores it).</summary>
            public static bool OverButton(Vector2 screen)
            {
                if (TouchKeyboard.IsOpen || ReplyPrompt.Hit(screen)) return true;
                if (EventSystem.current == null) return false;
                if (probe == null || probeOwner != EventSystem.current) { probeOwner = EventSystem.current; probe = new PointerEventData(probeOwner); }
                probe.position = screen;
                hits.Clear();
                EventSystem.current.RaycastAll(probe, hits);
                for (int i = 0; i < hits.Count; i++)
                {
                    GameObject h = hits[i].gameObject;
                    if (h == null) continue;
                    if (h.GetComponentInParent<TButton>() != null) return true;
                    if (h.GetComponentInParent<Selectable>() != null) return true;
                }
                return false;
            }

            Vector2 Local(Vector2 screen)
            {
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out local);
                // area pivot is bottom-left, children are anchored bottom-left
                return local;
            }

            void Begin(int finger, Vector2 screen)
            {
                Finger = finger;
                center = Local(screen);
                basePad.anchoredPosition = center; ring.anchoredPosition = center; knob.anchoredPosition = center;
                baseImg.color = new Color(0f, 0f, 0f, 0.38f);
                ringImg.color = new Color(1f, 1f, 1f, 0.6f);
                knobImg.color = new Color(1f, 1f, 1f, 0.85f);
                Apply(screen);
            }

            void Apply(Vector2 screen)
            {
                Vector2 d = Local(screen) - center;
                float m = d.magnitude;
                if (m > radius) d = d / m * radius;
                knob.anchoredPosition = center + d;
                Vector2 v = d / radius;
                // small dead zone, then a slightly eased response
                float len = v.magnitude;
                if (len < 0.12f) v = Vector2.zero; else v = v.normalized * Mathf.Clamp01((len - 0.12f) / 0.88f);
                GInput.Stick = v;
            }

            public void ResetStick()
            {
                Finger = -1;
                GInput.Stick = Vector2.zero;
                if (baseImg != null) Idle();
            }

            void OnDisable() { ResetStick(); }

            /// <summary>QA (-vcStickSim): a virtual finger that goes through the same zone/button/stick code as a real touch.</summary>
            public static bool SimDown;
            public static Vector2 SimPos;
            const int SimFinger = 2000;

            void Update()
            {
                if ((home - Home()).sqrMagnitude > 4f && Finger < 0) Idle();   // screen rotated / resized

                if (SimDown || Finger == SimFinger)
                {
                    if (Finger == SimFinger) { if (SimDown) Apply(SimPos); else ResetStick(); }
                    else if (Finger < 0 && InZone(SimPos) && !OverButton(SimPos)) Begin(SimFinger, SimPos);
                    else Debug.Log("[Stick] sim rejected zone=" + InZone(SimPos) + " button=" + OverButton(SimPos));
                    return;
                }

                int count = Input.touchCount;
                bool seen = false;
                for (int i = 0; i < count; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.fingerId == Finger)
                    {
                        seen = true;
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) ResetStick();
                        else Apply(t.position);
                    }
                    else if (Finger < 0 && t.phase == TouchPhase.Began && InZone(t.position) && !OverButton(t.position))
                    {
                        Begin(t.fingerId, t.position);
                        seen = true;
                    }
                }
                if (count > 0 || Application.isMobilePlatform)
                {
                    if (Finger >= 0 && Finger != MouseFinger && !seen) ResetStick();   // finger vanished (app switch, etc.)
                    return;
                }

                // PC with -vcTouch: the mouse plays the finger
                Vector2 mp = Input.mousePosition;
                if (Finger == MouseFinger)
                {
                    if (Input.GetMouseButton(0)) Apply(mp); else ResetStick();
                }
                else if (Finger < 0 && Input.GetMouseButtonDown(0) && InZone(mp) && !OverButton(mp))
                {
                    Begin(MouseFinger, mp);
                }
            }
        }

        /// <summary>
        /// Camera drag, read from the raw touches like the stick (UI drag events only follow one pointer well and
        /// mixed up the fingers). Every finger is tracked on its own: the one on the stick moves, fingers that
        /// start on a button only press it, and the first other finger turns the camera. So walking + looking +
        /// aiming + firing all work at once. Runs after StickArea so a new finger the stick grabs is never a look finger.
        /// </summary>
        [DefaultExecutionOrder(50)]
        class LookTracker : MonoBehaviour
        {
            const int MouseId = 1000;
            int lookFinger = -1;
            Vector2 last;
            readonly System.Collections.Generic.HashSet<int> ignored = new System.Collections.Generic.HashSet<int>();

            void Update()
            {
                int count = Input.touchCount;
                if (count > 0 || Application.isMobilePlatform)
                {
                    bool seen = false;
                    for (int i = 0; i < count; i++)
                    {
                        Touch t = Input.GetTouch(i);
                        int id = t.fingerId;
                        bool end = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                        if (id == lookFinger)
                        {
                            seen = true;
                            if (end) { lookFinger = -1; continue; }
                            Vector2 d = t.position - last;
                            last = t.position;
                            if (d.sqrMagnitude > 0f && d.sqrMagnitude < 400f * 400f) GInput.AddLook(d);   // ignore teleport jumps
                            continue;
                        }
                        if (t.phase == TouchPhase.Began)
                        {
                            // decided once, when the finger lands
                            if (id == StickArea.Finger || StickArea.OverButton(t.position)) { ignored.Add(id); continue; }
                            ignored.Remove(id);
                            if (lookFinger < 0) { lookFinger = id; last = t.position; seen = true; }
                        }
                        else if (end) ignored.Remove(id);
                        else if (lookFinger < 0 && !ignored.Contains(id) && id != StickArea.Finger)
                        {
                            // the camera finger was lifted while another free finger is still down: that one takes over
                            lookFinger = id; last = t.position; seen = true;
                        }
                    }
                    if (!seen) lookFinger = -1;
                    if (count == 0) ignored.Clear();
                    return;
                }

                // PC with -vcTouch: dragging the mouse outside the stick and the buttons turns the camera
                Vector2 mp = Input.mousePosition;
                if (Input.GetMouseButtonDown(0))
                    lookFinger = (StickArea.Finger == StickArea.MouseFinger || StickArea.OverButton(mp)) ? -1 : MouseId;
                if (lookFinger == MouseId)
                {
                    if (!Input.GetMouseButton(0)) lookFinger = -1;
                    else if (!Input.GetMouseButtonDown(0)) GInput.AddLook(mp - last);
                }
                last = mp;
            }

            void OnDisable() { lookFinger = -1; ignored.Clear(); }
        }

        // ------------------------------------------------------------------ build

        /// <summary>QA hook for the bootstrap: press / move / release the simulated finger (screen pixels).</summary>
        public static void SimTouch(bool down, Vector2 screen) { StickArea.SimDown = down; StickArea.SimPos = screen; }

        void Build()
        {
            canvas = UIFactory.CreateCanvas("Canvas_Touch", 15);   // always above the HUD (0); modals (20) stay on top
            canvas.transform.SetParent(transform, false);
            GameObject sg = new GameObject("Safe", typeof(RectTransform));
            safe = sg.GetComponent<RectTransform>();
            safe.SetParent(canvas.transform, false);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = safe.offsetMax = Vector2.zero;
            ApplySafeArea();

            // every finger counts (walk + look + aim + fire together)
            Input.multiTouchEnabled = true;

            // camera drag: raw touches anywhere that is not the stick or a button (see LookTracker)
            GameObject look = new GameObject("Look", typeof(RectTransform), typeof(LookTracker));
            look.transform.SetParent(canvas.transform, false);
            RectTransform lr = look.GetComponent<RectTransform>();
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            look.transform.SetAsFirstSibling();

            BuildStick();

            footRoot = Group("Foot");
            carRoot = Group("Car");
            topRoot = Group("Top");

            // ---- on foot
            TButton fire = Btn(footRoot.transform, "ATEŞ", new Vector2(-215, 205), 220, new Color(1f, 0.25f, 0.3f), () => GInput.SetFire(true), () => GInput.SetFire(false), 30);
            aimBtn = Btn(footRoot.transform, "NİŞAN", new Vector2(-440, 150), 124, UITheme.Cyan, () => { aimOn = !aimOn; GInput.SetAim(aimOn); aimBtn.SetLatched(aimOn); }, null, 20);
            Btn(footRoot.transform, "ŞARJÖR", new Vector2(-455, 292), 104, UITheme.Amber, () => GInput.Tap(KeyCode.R), null, 17);
            Btn(footRoot.transform, "ZIPLA", new Vector2(-130, 432), 128, UITheme.Good, () => { GInput.SetHeld(KeyCode.Space, true); GInput.Tap(KeyCode.Space); }, () => GInput.SetHeld(KeyCode.Space, false), 21);
            TButton act = Btn(footRoot.transform, "EYLEM", new Vector2(-312, 440), 140, UITheme.Pink, () => { GInput.SetHeld(KeyCode.E, true); GInput.Tap(KeyCode.E); }, () => GInput.SetHeld(KeyCode.E, false), 22);
            actionLabel = act.GetComponentInChildren<Text>();
            Btn(footRoot.transform, "SİLAH", new Vector2(-500, 432), 96, UITheme.Violet, () => GInput.Tap(KeyCode.Tab), null, 16);
            sprintBtn = Btn(footRoot.transform, "KOŞ", new Vector2(-600, 250), 104, UITheme.Cyan, () => { sprintOn = !sprintOn; GInput.SetHeld(KeyCode.LeftShift, sprintOn); sprintBtn.SetLatched(sprintOn); }, null, 20);
            Btn(footRoot.transform, "SİPER", new Vector2(-700, 450), 90, UITheme.Amber, () => GInput.Tap(KeyCode.Q), null, 16);
            crouchBtn = Btn(footRoot.transform, "EĞİL", new Vector2(-600, 360), 90, UITheme.Muted, () => { crouchOn = !crouchOn; GInput.SetHeld(KeyCode.C, crouchOn); GInput.Tap(KeyCode.C); crouchBtn.SetLatched(crouchOn); }, null, 17);

            // ---- driving
            Btn(carRoot.transform, "GAZ", new Vector2(-215, 215), 220, UITheme.Good, () => GInput.Gas = true, () => GInput.Gas = false, 34);
            Btn(carRoot.transform, "FREN", new Vector2(-450, 150), 150, UITheme.Bad, () => GInput.Brake = true, () => GInput.Brake = false, 24);
            liftLabel = Btn(carRoot.transform, "EL FRENİ", new Vector2(-135, 470), 120, UITheme.Amber, () => GInput.SetHeld(KeyCode.Space, true), () => GInput.SetHeld(KeyCode.Space, false), 17);
            sinkLabel = Btn(carRoot.transform, "NİTRO", new Vector2(-330, 470), 120, UITheme.Violet, () => GInput.SetHeld(KeyCode.LeftShift, true), () => GInput.SetHeld(KeyCode.LeftShift, false), 19);
            Btn(carRoot.transform, "KORNA", new Vector2(-500, 330), 100, UITheme.Cyan, () => GInput.Tap(KeyCode.H), null, 17);
            TButton exit = Btn(carRoot.transform, "İN", new Vector2(-560, 470), 110, UITheme.Pink, () => GInput.Tap(KeyCode.E), null, 24);
            carActionLabel = exit.GetComponentInChildren<Text>();
            Btn(carRoot.transform, "RADYO", new Vector2(-650, 230), 96, UITheme.Muted, () => GInput.Tap(KeyCode.Q), null, 15);
            // shooting from the window: NİŞAN leans the driver out, ATEŞ shoots (bare hands: the rude gesture)
            carAimBtn = Btn(carRoot.transform, "NİŞAN", new Vector2(-790, 170), 110, UITheme.Cyan, () => { carAimOn = !carAimOn; GInput.SetAim(carAimOn); carAimBtn.SetLatched(carAimOn); }, null, 17);
            Btn(carRoot.transform, "ATEŞ", new Vector2(-790, 320), 130, new Color(1f, 0.25f, 0.3f), () => GInput.SetFire(true), () => GInput.SetFire(false), 21);

            // ---- top bar (always while playing)
            TopBtn("II", -250, () => GInput.Tap(KeyCode.Escape));
            TopBtn("HARİTA", -150, () => GInput.Tap(KeyCode.M));
            TopBtn("TELEFON", -50, () => GInput.TapPhone());
            TopBtn("KAMERA", 50, () => GInput.Tap(KeyCode.B));
            chatLabel = TopBtn("SOHBET", 150, () => { if (ChatUI.I != null) ChatUI.I.Open(); });
            micTop = TopBtn("MİK", 250, () => OnlineService.Ensure().ToggleMic());
            TopBtn("ALT", 350, () => CharacterSwitch.TogglePanel());
            TopBtn("MASKE", 450, () => { if (Justice.I != null) Justice.I.ToggleMask(); }); TopBtn("KAR TOPU", 550, () => { if (WinterFun.I != null) WinterFun.I.TryThrow(); });
            onlineButtons = new[] { chatLabel.transform.parent.gameObject, micTop.transform.parent.gameObject };

            // ---- context pills
            backBtn = Pill("◄  GERİ", () => GInput.Tap(KeyCode.Escape), UITheme.Muted);
            skipBtn = Pill("GEÇ  ►", () => GInput.Tap(KeyCode.Escape), UITheme.Cyan);
            deathBtn = Pill("YENİDEN DOĞ", () => { GInput.Tap(KeyCode.Space); GInput.Tap(KeyCode.Return); }, UITheme.Bad);
            backBtn.SetActive(false); skipBtn.SetActive(false); deathBtn.SetActive(false);
            footRoot.SetActive(false); carRoot.SetActive(false); topRoot.SetActive(false);
        }

        private Rect lastSafe;
        private Vector2Int lastScreen;

        /// <summary>
        /// Keeps the buttons inside the notch-free area. Re-run whenever the screen or the safe area changes:
        /// at start-up Android can still report the portrait size, which pushed the old layout half off screen.
        /// </summary>
        void ApplySafeArea()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Rect sa = Screen.safeArea;
            lastSafe = sa;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            Vector2 min = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            Vector2 max = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            // a safe area that does not fit the current orientation is garbage: use the full screen
            if (sa.width <= 1f || sa.height <= 1f || max.x > 1.001f || max.y > 1.001f || min.x < 0f || min.y < 0f)
            {
                min = Vector2.zero; max = Vector2.one;
            }
            safe.anchorMin = min;
            safe.anchorMax = max;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        GameObject Group(string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            RectTransform r = g.GetComponent<RectTransform>();
            r.SetParent(safe, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return g;
        }

        void BuildStick()
        {
            // a full-screen, input-transparent layer: the stick reads raw touches (see StickArea)
            GameObject a = new GameObject("StickArea", typeof(RectTransform), typeof(StickArea));
            RectTransform ar = a.GetComponent<RectTransform>();
            ar.SetParent(canvas.transform, false);
            ar.anchorMin = Vector2.zero; ar.anchorMax = Vector2.one;
            ar.pivot = Vector2.zero;
            ar.offsetMin = ar.offsetMax = Vector2.zero;
            ar.SetSiblingIndex(1);   // above the camera-drag layer, below every button

            RectTransform ring = Circle(ar, "Ring", 262, new Color(1, 1, 1, 0.35f));
            RectTransform basePad = Circle(ar, "Base", 248, new Color(0, 0, 0, 0.28f));
            RectTransform knob = Circle(ar, "Knob", 112, new Color(1, 1, 1, 0.55f));
            foreach (RectTransform r in new[] { ring, basePad, knob })
            {
                r.anchorMin = r.anchorMax = Vector2.zero;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.GetComponent<Image>().raycastTarget = false;
            }
            stick = a.GetComponent<StickArea>();
            stick.area = ar; stick.basePad = basePad; stick.knob = knob; stick.ring = ring;
            stick.Init();
        }

        static RectTransform Circle(RectTransform parent, string name, float size, Color c)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform r = g.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(size, size);
            Image im = g.GetComponent<Image>();
            im.sprite = UIFactory.Circle;
            im.color = c;
            return r;
        }

        TButton Btn(Transform parent, string label, Vector2 posFromBottomRight, float size, Color accent, Action down, Action up, int fontSize)
        {
            GameObject g = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(TButton));
            RectTransform r = g.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(1, 0);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = posFromBottomRight;
            r.sizeDelta = new Vector2(size, size);
            Image ring = g.GetComponent<Image>();
            ring.sprite = UIFactory.Circle;
            ring.color = new Color(accent.r, accent.g, accent.b, 0.8f);
            TButton tb = g.GetComponent<TButton>();
            RectTransform fr = Circle(r, "Fill", size - 10, new Color(0.04f, 0.06f, 0.09f, 0.62f));
            fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.5f);
            fr.anchoredPosition = Vector2.zero;
            fr.GetComponent<Image>().raycastTarget = false;
            tb.fill = fr.GetComponent<Image>();
            tb.idle = new Color(0.04f, 0.06f, 0.09f, 0.62f);
            tb.active = new Color(accent.r * 0.6f, accent.g * 0.6f, accent.b * 0.6f, 0.9f);
            tb.down = down; tb.up = up;
            Text t = UIFactory.Label(fr, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(2, 0); t.rectTransform.offsetMax = new Vector2(-2, 0);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return tb;
        }

        private Text chatLabel, micTop;
        private GameObject[] onlineButtons;

        /// <summary>Unread chat messages on the SOHBET button.</summary>
        public void SetChatBadge(int unread)
        {
            if (chatLabel != null) chatLabel.text = unread > 0 ? "SOHBET <color=#FF2B80>" + (unread > 99 ? "99+" : unread.ToString()) + "</color>" : "SOHBET";
        }

        Text TopBtn(string label, float x, Action tap)
        {
            GameObject g = new GameObject("Top_" + label, typeof(RectTransform), typeof(Image), typeof(TButton));
            RectTransform r = g.GetComponent<RectTransform>();
            r.SetParent(topRoot.transform, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(x * 1.35f, -14);
            r.sizeDelta = new Vector2(126, 64);
            Image im = g.GetComponent<Image>();
            im.sprite = UIFactory.Rounded; im.type = Image.Type.Sliced;
            im.color = new Color(0.04f, 0.06f, 0.09f, 0.6f);
            TButton tb = g.GetComponent<TButton>();
            tb.fill = im; tb.idle = im.color; tb.active = new Color(0.1f, 0.3f, 0.4f, 0.9f);
            tb.down = tap;
            Text t = UIFactory.Label(r, "Label", label, 17, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        GameObject Pill(string label, Action tap, Color accent)
        {
            GameObject g = new GameObject("Pill_" + label, typeof(RectTransform), typeof(Image), typeof(TButton));
            RectTransform r = g.GetComponent<RectTransform>();
            r.SetParent(safe, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(0, 90);
            r.sizeDelta = new Vector2(420, 96);
            Image im = g.GetComponent<Image>();
            im.sprite = UIFactory.Rounded; im.type = Image.Type.Sliced;
            im.color = new Color(accent.r * 0.5f, accent.g * 0.5f, accent.b * 0.5f, 0.92f);
            TButton tb = g.GetComponent<TButton>();
            tb.fill = im; tb.idle = im.color; tb.active = accent; tb.down = tap;
            Text t = UIFactory.Label(r, "Label", label, 30, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return g;
        }

        // ------------------------------------------------------------------ state

        void Update()
        {
            if (canvas == null) return;
            // PC test mode (-vcTouch): the mouse is the finger, so it must not be locked to the screen centre
            if (!Application.isMobilePlatform && Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Screen.width != lastScreen.x || Screen.height != lastScreen.y || Screen.safeArea != lastSafe) ApplySafeArea();
            GameManager g = GameManager.I;
            if (g == null) return;
            bool video = g.UI != null && g.UI.Video != null && g.UI.Video.IsShowing;
            bool playing = g.Phase == GamePhase.Playing;
            bool modal = g.IsModalOpen || g.PhotoModeOpen;
            bool cine = g.InCutscene;
            bool play = playing && !modal && !cine && !g.InMenu;
            bool car = g.InVehicle;

            if (car && g.Player.CurrentVehicle != null && liftLabel != null)
            {
                bool fly = g.Player.CurrentVehicle.air != null;
                if (fly != flying) { flying = fly; liftLabel.GetComponentInChildren<Text>().text = fly ? "YÜKSEL" : "EL FRENİ"; sinkLabel.GetComponentInChildren<Text>().text = fly ? "ALÇAL" : "NİTRO"; }
            }

            int mode = (play ? 1 : 0) | (play && car ? 2 : 0) | (playing && modal ? 4 : 0) | (cine || video ? 8 : 0) | (g.Phase == GamePhase.Dead ? 16 : 0);
            if (mode != lastMode)
            {
                lastMode = mode;
                footRoot.SetActive(play && !car);
                carRoot.SetActive(play && car);
                topRoot.SetActive(play);
                stick.gameObject.SetActive(play);
                backBtn.SetActive(playing && modal);
                skipBtn.SetActive(cine || video);
                deathBtn.SetActive(g.Phase == GamePhase.Dead);
                // any context switch (in/out of a car, menu, cutscene, death) drops every held / latched input:
                // a GAZ held while getting out used to keep the player walking forward
                if (!play) stick.ResetStick();
                Vector2 keepStick = GInput.Stick;
                GInput.ResetTouch();
                if (play) GInput.Stick = keepStick;   // the thumb may stay on the stick through the switch
                sprintOn = crouchOn = aimOn = carAimOn = false;
                if (sprintBtn != null) { sprintBtn.SetLatched(false); crouchBtn.SetLatched(false); aimBtn.SetLatched(false); carAimBtn.SetLatched(false); }
            }

            // SOHBET / MİK only in an online game
            if (onlineButtons != null)
            {
                bool on = g.OnlineMode;
                foreach (GameObject b in onlineButtons) if (b != null && b.activeSelf != on) b.SetActive(on);
            }

            // the MİK button shows the live microphone state
            if (micTop != null)
            {
                bool mic = OnlineService.I != null && OnlineService.I.MicOn;
                string want = mic ? "<color=#FF4A5C>● MİK</color>" : "MİK";
                if (micTop.text != want) micTop.text = want;
            }

            // sprint is latched, but it releases when the stick is let go
            if (sprintOn && GInput.Stick.sqrMagnitude < 0.01f && !car)
            {
                sprintOn = false; GInput.SetHeld(KeyCode.LeftShift, false); sprintBtn.SetLatched(false);
            }
        }
    }

    /// <summary>
    /// 7.2.1 (Linux touch boards): a text box that opens the game's own keyboard when it is tapped. Linux has no
    /// system touch keyboard Unity could ask for, and a smart board usually has no real one either.
    /// </summary>
    public class TouchField : InputField
    {
        public override void OnPointerDown(PointerEventData e) { }
        public override void OnPointerClick(PointerEventData e) { if (IsActive() && IsInteractable()) TouchKeyboard.Open(this); }
        public override void OnSelect(BaseEventData e) { }
        public override void OnBeginDrag(PointerEventData e) { }
        public override void OnDrag(PointerEventData e) { }
        public override void OnEndDrag(PointerEventData e) { }
    }

    /// <summary>Turkish on-screen keyboard. Writes straight into the text box; a real keyboard works at the same time.</summary>
    public class TouchKeyboard : MonoBehaviour
    {
        static TouchKeyboard I;

        /// <summary>Touch mode on Linux, or the controls were not chosen yet (the very first login).</summary>
        public static bool Needed { get { return GInput.Linux && (GInput.Mobile || !GInput.ControlsChosen); } }
        public static bool IsOpen { get { return I != null && I.canvas != null && I.canvas.gameObject.activeSelf; } }
        /// <summary>True while TAMAM ends the editing: the same as pressing Enter.</summary>
        public static bool Submitting;

        static readonly string[] Letters = { "1234567890", "qwertyuıopğü", "asdfghjklşi", "zxcvbnmöç" };
        static readonly string[] Symbols = { "1234567890", "!?@#$%&*()+=", "/\\:;'\"_-<>|", "[]{}~^€₺°" };

        Canvas canvas;
        Text preview, shiftText, pageText;
        RectTransform lineKey;
        readonly List<Key> keys = new List<Key>();
        InputField target;
        bool free;                      // no InputField: the text goes to onChange
        string freeText = ""; int freeLimit; Action<string> onChange;
        bool shift, symbols, erasing;
        float eraseAt;

        class Key : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action down, up;
            public Image bg; public Color idle;
            public Text label; public int row, col;
            public void OnPointerDown(PointerEventData e) { bg.color = new Color(0.1f, 0.45f, 0.6f, 1f); if (down != null) down(); }
            public void OnPointerUp(PointerEventData e) { Release(); }
            void OnDisable() { Release(); }
            void Release() { if (bg != null) bg.color = idle; if (up != null) up(); }
        }

        public static void Open(InputField f)
        {
            if (f == null) return;
            TouchKeyboard k = Get();
            if (IsOpen && k.target != f) k.Finish(false);
            k.target = f; k.free = false; k.onChange = null;
            k.ShowUp(f.contentType == InputField.ContentType.IntegerNumber || f.contentType == InputField.ContentType.Pin);
        }

        /// <summary>For screens that draw their own text (the console's account name, the character cards).</summary>
        public static void OpenText(string value, int limit, Action<string> changed)
        {
            TouchKeyboard k = Get();
            if (IsOpen) k.Finish(false);
            k.target = null; k.free = true; k.freeText = value ?? ""; k.freeLimit = limit; k.onChange = changed;
            k.ShowUp(false);
        }

        public static void Close() { if (IsOpen) I.Hide(); }

        static TouchKeyboard Get()
        {
            if (I == null)
            {
                GameObject go = new GameObject("TouchKeyboard");
                DontDestroyOnLoad(go);
                I = go.AddComponent<TouchKeyboard>();
                I.Build();
            }
            return I;
        }

        void ShowUp(bool numbers)
        {
            symbols = false; shift = !numbers && Value.Length == 0; erasing = false;
            lineKey.gameObject.SetActive(target != null && target.multiLine);
            canvas.gameObject.SetActive(true);
            Labels(); Draw();
        }
        void Hide() { canvas.gameObject.SetActive(false); target = null; free = false; onChange = null; erasing = false; }

        string Value
        {
            get { return free ? freeText : target != null ? target.text : ""; }
            set
            {
                if (free) { freeText = freeLimit > 0 && value.Length > freeLimit ? value.Substring(0, freeLimit) : value; if (onChange != null) onChange(freeText); }
                else if (target != null) target.text = value;   // the box applies its own limit and its digits-only rule
                Draw();
            }
        }

        void Finish(bool submit)
        {
            InputField f = target;
            Hide();
            if (f == null) return;
            Submitting = submit;
            try { f.onEndEdit.Invoke(f.text); }
            finally { Submitting = false; }
        }

        static string Upper(char c) { return c == 'i' ? "İ" : c == 'ı' ? "I" : char.ToUpperInvariant(c).ToString(); }

        void Type(string s)
        {
            if (s.Length == 0) return;
            Value += s;
            if (shift) { shift = false; Labels(); }
        }
        void Erase()
        {
            string v = Value;
            if (v.Length == 0) return;
            int n = v.Length > 1 && char.IsLowSurrogate(v[v.Length - 1]) ? 2 : 1;
            Value = v.Substring(0, v.Length - n);
        }

        string CharOf(Key k)
        {
            string row = (symbols ? Symbols : Letters)[k.row];
            if (k.col >= row.Length) return "";
            return shift && !symbols ? Upper(row[k.col]) : row[k.col].ToString();
        }
        void Labels()
        {
            foreach (Key k in keys) { string c = CharOf(k); k.label.text = c; k.gameObject.SetActive(c.Length > 0); }
            shiftText.text = shift ? "<color=#00E5FF>BÜYÜK</color>" : "BÜYÜK";
            pageText.text = symbols ? "ABC" : "!?#";
        }
        void Draw()
        {
            string v = Value;
            if (target != null && target.contentType == InputField.ContentType.Pin) v = new string('*', v.Length);
            v = v.Replace("\n", " ");
            if (v.Length > 60) v = "…" + v.Substring(v.Length - 60);
            preview.text = v + "|";
        }

        void Update()
        {
            if (!IsOpen) return;
            if (!free && (target == null || !target.isActiveAndEnabled)) { Hide(); return; }
            if (erasing && Time.unscaledTime > eraseAt) { eraseAt = Time.unscaledTime + 0.07f; Erase(); }
            foreach (char c in Input.inputString)
            {
                if (c == '\b') Erase();
                else if (c == '\n' || c == '\r') { if (target != null && target.multiLine) Type("\n"); else { Finish(true); return; } }
                else if (c >= ' ' && c != 127) Type(c.ToString());
            }
        }

        void Build()
        {
            canvas = UIFactory.CreateCanvas("TouchKeyboardCanvas", 32000);
            canvas.transform.SetParent(transform, false);
            RectTransform panel = UIFactory.Rect(canvas.transform, "Panel", new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 560));
            Image bg = panel.gameObject.AddComponent<Image>(); bg.color = new Color(0.03f, 0.04f, 0.07f, 0.97f);   // also stops taps from reaching the screen below
            RectTransform line = UIFactory.Rect(panel, "Preview", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-860, -84), new Vector2(860, -14));
            Image li = line.gameObject.AddComponent<Image>(); li.sprite = UIFactory.Rounded; li.type = Image.Type.Sliced; li.color = new Color(1, 1, 1, 0.08f); li.raycastTarget = false;
            preview = UIFactory.Label(line, "Text", "", 34, Color.white, TextAnchor.MiddleLeft);
            preview.supportRichText = false; preview.horizontalOverflow = HorizontalWrapMode.Overflow;
            preview.rectTransform.offsetMin = new Vector2(24, 0); preview.rectTransform.offsetMax = new Vector2(-24, 0);

            const float W = 130f, H = 82f, G = 10f;
            float[] left = { -(10 * (W + G) - G) * 0.5f, -(12 * (W + G) - G) * 0.5f, -(11 * (W + G) - G) * 0.5f, -(9 * (W + G) - G) * 0.5f };
            int[] count = { 10, 12, 11, 9 };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < count[r]; c++)
                {
                    Key k = Make(panel, left[r] + c * (W + G), r, W, H, "", 36, new Color(0.13f, 0.16f, 0.24f, 1f));
                    k.row = r; k.col = c; k.down = () => Type(CharOf(k)); keys.Add(k);
                }
            float l3 = left[3];
            Key sh = Make(panel, l3 - 190f - G, 3, 190f, H, "BÜYÜK", 24, new Color(0.2f, 0.24f, 0.35f, 1f)); shiftText = sh.label; sh.down = () => { shift = !shift; Labels(); };
            Key er = Make(panel, -l3 + G, 3, 190f, H, "SİL", 28, new Color(0.45f, 0.14f, 0.2f, 1f)); er.down = () => { erasing = true; eraseAt = Time.unscaledTime + 0.45f; Erase(); }; er.up = () => erasing = false;
            Key pg = Make(panel, -835f, 4, 190f, H, "!?#", 28, new Color(0.2f, 0.24f, 0.35f, 1f)); pageText = pg.label; pg.down = () => { symbols = !symbols; Labels(); };
            Make(panel, -635f, 4, W, H, ",", 36, new Color(0.13f, 0.16f, 0.24f, 1f)).down = () => Type(",");
            Make(panel, -495f, 4, 640f, H, "BOŞLUK", 24, new Color(0.13f, 0.16f, 0.24f, 1f)).down = () => Type(" ");
            Make(panel, 155f, 4, W, H, ".", 36, new Color(0.13f, 0.16f, 0.24f, 1f)).down = () => Type(".");
            Key nl = Make(panel, 295f, 4, 210f, H, "ALT SATIR", 24, new Color(0.2f, 0.24f, 0.35f, 1f)); nl.down = () => Type("\n"); lineKey = nl.GetComponent<RectTransform>();
            Make(panel, 515f, 4, 320f, H, "TAMAM", 32, new Color(0.1f, 0.5f, 0.3f, 1f)).down = () => Finish(true);
            canvas.gameObject.SetActive(false);
        }

        Key Make(RectTransform panel, float x, int row, float w, float h, string text, int size, Color color)
        {
            float top = -98f - row * (h + 10f);
            RectTransform r = UIFactory.Rect(panel, "Key", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, top - h), new Vector2(x + w, top));
            Image im = r.gameObject.AddComponent<Image>(); im.sprite = UIFactory.Rounded; im.type = Image.Type.Sliced; im.color = color;
            Key k = r.gameObject.AddComponent<Key>(); k.bg = im; k.idle = color;
            k.label = UIFactory.Label(r, "L", text, size, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            return k;
        }
    }
}
