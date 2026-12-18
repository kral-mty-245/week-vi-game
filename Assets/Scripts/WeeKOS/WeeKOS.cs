using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// WeeKOS: the personal computer in every Sahil Apartmanı flat (story and online). A full screen, code-built
    /// "operating system": POST + detailed BIOS, recovery menu, boot logo, first-run setup, lock screen, a liquid-glass
    /// desktop with draggable windows and many apps (browser with the real internet, files, terminal, settings, ...).
    /// Each flat's computer keeps its own files/settings/viruses in a JSON file (see OSState).
    /// </summary>
    public partial class WeeKOS : MonoBehaviour
    {
        public static WeeKOS I;
        public static bool IsOpen { get { return I != null && I.open; } }

        enum OSScreen { Off, Post, Bios, Recovery, Boot, Setup, Lock, Desktop, Bsod, NoBoot, Sleep, Message }

        Canvas canvas;
        RectTransform rootRt, screenRt;
        OSState st;
        readonly Dictionary<int, OSState> states = new Dictionary<int, OSState>();
        readonly Dictionary<int, bool> poweredOn = new Dictionary<int, bool>();
        bool open;
        OSScreen screen = OSScreen.Off;
        int flat;
        bool safeMode;
        float sessionStart;
        Font mono;
        Action screenTick;

        // ------------------------------------------------------------------ public

        public static WeeKOS Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("WeeKOS");
            DontDestroyOnLoad(go);
            I = go.AddComponent<WeeKOS>();
            return I;
        }

        public void Open(int flatIndex)
        {
            if (open) return;
            flat = flatIndex;
            if (!states.TryGetValue(flat, out st)) { st = new OSState(flat); states[flat] = st; }
            BuildCanvas();
            open = true;
            canvas.gameObject.SetActive(true);
            if (GameManager.I != null) GameManager.I.OpenModal("pc");
            PlayerPrefs.SetInt("life.pc", 1);
            bool on;
            if (poweredOn.TryGetValue(flat, out on) && on && st.SystemIntact) ShowLock();
            else ShowPost();
        }

        /// <summary>Stands up from the desk; the computer keeps running (state stays) unless it was shut down.</summary>
        public void Leave()
        {
            if (!open) return;
            st.Save();
            open = false;
            CloseAllWindows();
            stopAllTimers();
            canvas.gameObject.SetActive(false);
            if (GameManager.I != null) GameManager.I.CloseModal();
        }

        public void Escape()
        {
            if (screen == OSScreen.Desktop && startMenu != null && startMenu.activeSelf) { startMenu.SetActive(false); return; }
            if (screen == OSScreen.Bios) { BiosExit(false); return; }
            Leave();
        }

        void Awake() { I = this; mono = LoadMono(); }

        static Font LoadMono()
        {
            try { if (GInput.Linux) return Resources.Load<Font>("Fonts/DejaVuSansMono") ?? UITheme.Body; return Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Courier New", "Droid Sans Mono", "monospace" }, 20); }
            catch (Exception) { return UITheme.Body; }
        }

        // ------------------------------------------------------------------ UI kit

        void BuildCanvas()
        {
            if (canvas != null) return;
            canvas = UIFactory.CreateCanvas("WeeKOSCanvas", 900);
            DontDestroyOnLoad(canvas.gameObject);
            UIFactory.EnsureEventSystem();
            rootRt = UIFactory.Full(canvas.transform, "Root");
            Image bg = rootRt.gameObject.AddComponent<Image>(); bg.color = Color.black;   // blocks the game behind
            screenRt = UIFactory.Full(rootRt, "Screen");
        }

        void ClearScreen()
        {
            CloseAllWindows();
            stopAllTimers();
            UIFactory.Clear(screenRt);
            screenTick = null;
            startMenu = null; notifCenter = null; overlayNight = null; overlayDim = null; glitchOverlay = null; ransomOverlay = null;
        }

        public static RectTransform R(Transform p, string n, float x0, float y0, float x1, float y1, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            return UIFactory.Rect(p, n, new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(l, b), new Vector2(-r, -t));
        }

        Text T(Transform p, string text, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, bool monoFont = false)
        {
            Text t = UIFactory.Label(p, "T", Named(text), Mathf.RoundToInt(size * TextScale), c, a, monoFont ? mono : UITheme.Body);
            Shadow sh = t.GetComponent<Shadow>(); if (sh != null) sh.enabled = monoFont || Skin == 3 ? false : Dark;
            return t;
        }

        Image Fill(Transform p, string n, Color c, float radius = 0f)
        {
            if (Skin == 3) radius = 0f; else if (Skin == 4 || Skin == 2) radius = Mathf.Min(radius, 8f); else if (Skin == 1) radius = Mathf.Min(radius, 12f);
            RectTransform rt = UIFactory.Panel(p, n, c, radius);
            Image i = rt.GetComponent<Image>();
            if (radius > 0) i.pixelsPerUnitMultiplier = Mathf.Max(0.3f, 12f / radius);
            return i;
        }

        /// <summary>A liquid-glass panel: translucent tint, bright rim, a soft highlight on the upper half.</summary>
        Image Glass(Transform p, string n, float strength = 1f, float radius = 22f, float shineFrom = 0.45f)
        {
            float a = Mathf.Clamp01((Dark ? 0.16f : 0.52f) * strength * GlassMul);
            Color tint = Dark ? new Color(0.75f, 0.82f, 1f, a) : new Color(1f, 1f, 1f, a);
            if (HighContrast) tint = Dark ? new Color(0.05f, 0.05f, 0.08f, 0.97f) : new Color(1f, 1f, 1f, 0.98f);
            if (Skin == 3) { Image g95 = Fill(p, n, new Color(Grey95.r, Grey95.g, Grey95.b, strength < 0.85f ? 0.5f : 1f), 0f); Bevel(g95.rectTransform); return g95; }
            if (Skin == 4) tint = new Color(0.06f, 0f, 0.12f, Mathf.Clamp01(0.75f * strength)); else if (Skin == 2) tint = Dark ? new Color(0.14f, 0.17f, 0.24f, Mathf.Clamp01(0.8f * strength)) : new Color(0.96f, 0.98f, 1f, Mathf.Clamp01(0.85f * strength)); else if (Skin == 1) tint = new Color(0.17f, 0.15f, 0.18f, Mathf.Clamp01(0.85f * strength));
            Image img = Fill(p, n, tint, radius);
            Outline o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(1f, 1f, 1f, HighContrast ? 0.9f : (Dark ? 0.28f : 0.7f));
            o.effectDistance = new Vector2(1.2f, -1.2f);
            if (Skin == 4) o.effectColor = new Color(0f, 0.95f, 1f, 0.8f); else if (Skin != 0) o.effectColor = new Color(0f, 0f, 0f, 0.25f);
            if (Skin == 0 && !HighContrast && st.GetB("glass.shine", true))
            {
                Image hi = UIFactory.Img(img.transform, "Shine", UIFactory.Gradient(new Color(1, 1, 1, Dark ? 0.16f : 0.35f), new Color(1, 1, 1, 0f)), Color.white);
                RectTransform hr = hi.rectTransform; hr.anchorMin = new Vector2(0, shineFrom); hr.anchorMax = Vector2.one; hr.offsetMin = new Vector2(3, 0); hr.offsetMax = new Vector2(-3, -2);
            }
            return img;
        }

        Button Btn(Transform p, string label, Action a, Color? bg = null, int size = 20, Color? fg = null)
        {
            Color c = bg ?? (Dark ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.7f));
            Image img = Fill(p, "Btn", c, 14f);
            Button b = img.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cb.pressedColor = new Color(0.75f, 0.75f, 0.75f); b.colors = cb;
            b.targetGraphic = img;
            b.onClick.AddListener(() => { Click(); if (a != null) { try { a(); } catch (Exception e) { Debug.LogWarning("[WeeKOS] " + e); } } });
            Text t = T(img.transform, label, size, fg ?? Fg, TextAnchor.MiddleCenter);
            t.rectTransform.offsetMin = new Vector2(6, 0); t.rectTransform.offsetMax = new Vector2(-6, 0);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return b;
        }

        InputField Field(Transform p, string placeholder, string value, int limit = 120, int size = 20)
        {
            InputField f = UIFactory.Input(p, "Field", placeholder, value, limit);
            f.textComponent.fontSize = Mathf.RoundToInt(size * TextScale); ((Text)f.placeholder).fontSize = Mathf.RoundToInt(size * TextScale);
            f.textComponent.color = Fg;
            f.GetComponent<Image>().color = Dark ? new Color(0, 0, 0, 0.35f) : new Color(1, 1, 1, 0.85f);
            f.textComponent.rectTransform.offsetMin = new Vector2(12, 0); ((Text)f.placeholder).rectTransform.offsetMin = new Vector2(12, 0);
            return f;
        }

        RectTransform Scroll(Transform p, out ScrollRect sr)
        {
            RectTransform c = UIFactory.ScrollList(p, "List", out sr);
            c.GetComponent<VerticalLayoutGroup>().spacing = 6;
            return c;
        }

        RectTransform Row(Transform content, float h)
        {
            RectTransform r = UIFactory.Rect(content, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h * TextScale; le.minHeight = h * TextScale;
            return r;
        }

        void Click() { if (st != null && st.GetB("snd.click", true) && SoundOn && AudioManager.I != null) AudioManager.I.UiClick(); }
        void Sfx2(Sfx s, float v = 0.6f, float p = 1f) { if (SoundOn && AudioManager.I != null) AudioManager.I.PlaySfx2D(s, v * st.GetF("snd.sys", 0.8f), p); }
        bool SoundOn { get { return st.GetB("snd.on", true) && st.Bios("audio", "Açık") == "Açık" && st.GetB("dev.ses", true); } }

        // theme
        public bool Dark { get { return st == null || Skin != 3 && (Skin == 1 || Skin == 4 || st.Get("theme", Skin == 2 ? "acik" : "koyu") == "koyu"); } }
        bool HighContrast { get { return st.GetB("a11y.contrast"); } }
        float GlassMul { get { return st.GetF("glass.amount", 1f); } }
        float TextScale { get { return st == null ? 1f : st.GetF("a11y.text", 1f) * (GInput.Mobile ? 1.12f : 1f); } }
        public Color Fg { get { return Dark ? new Color(0.96f, 0.97f, 1f) : new Color(0.08f, 0.09f, 0.12f); } }
        Color Sub { get { return Dark ? new Color(0.75f, 0.79f, 0.88f) : new Color(0.3f, 0.33f, 0.4f); } }
        static readonly Color[] Accents = { new Color(0.25f, 0.6f, 1f), new Color(1f, 0.3f, 0.55f), new Color(0.3f, 0.85f, 0.5f), new Color(1f, 0.65f, 0.2f), new Color(0.65f, 0.4f, 1f), new Color(0.1f, 0.85f, 0.9f), new Color(1f, 0.85f, 0.2f), new Color(0.95f, 0.3f, 0.25f) };
        static readonly string[] AccentNames = { "Mavi", "Pembe", "Yeşil", "Turuncu", "Mor", "Turkuaz", "Sarı", "Kırmızı" };
        public Color Accent { get { return Accents[Mathf.Clamp(st.GetI("accent", 0), 0, Accents.Length - 1)]; } }

        string Clock(bool seconds = false)
        {
            float h = GameManager.I != null && GameManager.I.DayNight != null ? GameManager.I.DayNight.TimeOfDay : DateTime.Now.Hour + DateTime.Now.Minute / 60f;
            int hh = Mathf.FloorToInt(h) % 24, mm = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f), ss = Mathf.FloorToInt(Time.unscaledTime) % 60;
            bool h24 = st.GetB("clock.24", true);
            string s = h24 ? hh.ToString("00") + ":" + mm.ToString("00") : ((hh + 11) % 12 + 1) + ":" + mm.ToString("00");
            if (seconds || st.GetB("clock.sec")) s += ":" + ss.ToString("00");
            if (!h24) s += hh < 12 ? " ÖÖ" : " ÖS";
            return s;
        }

        static readonly string[] Days = { "Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi" };
        static readonly string[] Months = { "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık" };
        string DateText() { DateTime d = DateTime.Now; return d.Day + " " + Months[d.Month - 1] + " " + d.Year + ", " + Days[(int)d.DayOfWeek]; }

        // ------------------------------------------------------------------ timers (unscaled, the game is paused)

        class Timer { public float at, every; public Action a; public bool dead; }
        readonly List<Timer> timers = new List<Timer>();
        Timer After(float s, Action a) { Timer t = new Timer { at = Time.unscaledTime + s, a = a }; timers.Add(t); return t; }
        Timer Every(float s, Action a) { Timer t = new Timer { at = Time.unscaledTime + s, every = s, a = a }; timers.Add(t); return t; }
        void stopAllTimers() { timers.Clear(); }

        void Update()
        {
            if (!open) return;
            if (GameManager.I != null && !GameManager.I.PcOpen) { Leave(); return; }   // someone else closed the modal
            for (int i = 0; i < timers.Count; i++)
            {
                Timer t = timers[i];
                if (t.dead || Time.unscaledTime < t.at) continue;
                if (t.every > 0) t.at += t.every; else t.dead = true;
                try { t.a(); } catch (Exception e) { Debug.LogWarning("[WeeKOS] timer: " + e.Message); t.dead = true; }
                if (!open) return;
            }
            timers.RemoveAll(x => x.dead);
            if (screenTick != null) screenTick();
        }

        bool Key(KeyCode k) { return !GInput.Mobile && Input.GetKeyDown(k); }

        // ------------------------------------------------------------------ POST

        void ShowPost()
        {
            ClearScreen();
            screen = OSScreen.Post;
            Fill(screenRt, "Black", Color.black);
            bool fast = st.Bios("fastboot", "Kapalı") == "Açık";
            bool logo = st.Bios("logo", "Açık") == "Açık";
            Text log = T(screenRt, "", 22, new Color(0.8f, 0.82f, 0.85f), TextAnchor.UpperLeft, true);
            log.rectTransform.offsetMin = new Vector2(60, 140); log.rectTransform.offsetMax = new Vector2(-60, -50);
            if (logo)
            {
                Text big = T(screenRt, "<b>WeeK</b>", 120, Color.white, TextAnchor.MiddleCenter);
                big.rectTransform.anchorMin = new Vector2(0.5f, 0.55f); big.rectTransform.anchorMax = new Vector2(1f, 0.95f);
                Text sub = T(screenRt, "MEGATRENDS  ·  UEFI", 22, new Color(1f, 0.5f, 0.2f), TextAnchor.MiddleCenter);
                sub.rectTransform.anchorMin = new Vector2(0.5f, 0.5f); sub.rectTransform.anchorMax = new Vector2(1f, 0.6f);
            }
            RectTransform bar = R(screenRt, "Keys", 0, 0, 1, 0, 40, 30, 40, -110);
            HorizontalLayoutGroup hl = bar.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 16; hl.childForceExpandWidth = true; hl.childControlWidth = true; hl.childControlHeight = true;
            Color kb = new Color(1f, 1f, 1f, 0.1f);
            Btn(bar, "DEL  ·  BIOS Ayarları", ShowBios, kb, 22, Color.white);
            Btn(bar, "F8  ·  Kurtarma Menüsü", ShowRecovery, kb, 22, Color.white);
            Btn(bar, "F12  ·  Önyükleme Menüsü", ShowBootMenu, kb, 22, Color.white);

            int mult = BiosInt("cpu.mult", 42);
            string[] lines =
            {
                "WeeK Megatrends UEFI BIOS  v2.1.1   (C) 2026 WeeK Technologies",
                "Anakart: WeeK VII-Z790 GAMING   Seri: WK" + (1000 + flat * 137),
                "İşlemci: WeeK Q1 Octa-Core @ " + (mult / 10f).ToString("0.0") + " GHz" + (st.Bios("ht", "Açık") == "Açık" ? "  (16 iş parçacığı)" : "  (8 iş parçacığı)"),
                "MEMTEST",
                "USB: 3 aygıt bulundu (Klavye, Fare, WeeK Webcam)",
                "SATA Modu: " + st.Bios("sata", "AHCI") + "   Port 0: WeeK NVMe SSD 1TB",
                "Secure Boot: " + st.Bios("secure", "Açık") + "    TPM 2.0: " + st.Bios("tpm", "Açık"),
                "Önyükleme aygıtı: " + st.Bios("boot1", "WeeK SSD"),
            };
            int i = 0; float mem = 0; int memTarget = st.Bios("xmp", "Kapalı") == "Kapalı" ? 16384 : 32768;
            float step = fast ? 0.08f : 0.42f;
            string text = "";
            Timer tm = null;
            tm = Every(step, () =>
            {
                if (i < lines.Length)
                {
                    if (lines[i] == "MEMTEST") { mem = memTarget; text += "Bellek testi: " + memTarget + " MB  " + (st.Bios("xmp", "Kapalı") == "Kapalı" ? "DDR5-4800" : "DDR5-6400 (XMP)") + "  OK\n"; }
                    else text += lines[i] + "\n";
                    log.text = text; i++;
                }
                else { tm.dead = true; After(fast ? 0.3f : 1.4f, TryBoot); }
            });
            screenTick = () =>
            {
                if (Key(KeyCode.Delete) || Key(KeyCode.F2)) ShowBios();
                else if (Key(KeyCode.F8)) ShowRecovery();
                else if (Key(KeyCode.F12)) ShowBootMenu();
            };
        }

        int BiosInt(string k, int def) { int v; return int.TryParse(st.Bios(k, def.ToString()), out v) ? v : def; }

        void ShowBootMenu()
        {
            ClearScreen();
            screen = OSScreen.Message;
            Fill(screenRt, "Bg", new Color(0.02f, 0.03f, 0.08f));
            RectTransform box = R(screenRt, "Box", 0.3f, 0.25f, 0.7f, 0.8f);
            Fill(box, "B", new Color(0.1f, 0.12f, 0.2f), 8);
            Text h = T(box, "Önyükleme aygıtını seç", 28, Color.white, TextAnchor.UpperCenter, true); h.rectTransform.offsetMax = new Vector2(0, -20);
            string[] devs = { "WeeK SSD", "USB Bellek", "Ağ (PXE)", "DVD Sürücü" };
            for (int i = 0; i < devs.Length; i++)
            {
                string d = devs[i];
                RectTransform r = R(box, "D", 0.08f, 0.7f - i * 0.15f, 0.92f, 0.82f - i * 0.15f);
                Btn(r, d, () => BootFrom(d), new Color(1, 1, 1, 0.08f), 24, Color.white);
            }
            RectTransform back = R(box, "Back", 0.08f, 0.05f, 0.92f, 0.15f);
            Btn(back, "BIOS'a gir", ShowBios, new Color(1, 0.5f, 0.2f, 0.3f), 22, Color.white);
        }

        void BootFrom(string dev)
        {
            if (dev == "WeeK SSD") { ShowBoot(); return; }
            if (dev == "USB Bellek") { ShowUsbInstaller(); return; }   // 5.0: OS installer on the stick
            ShowNoBoot(dev == "USB Bellek" ? "USB bellekte önyüklenebilir bir sistem yok." : dev == "Ağ (PXE)" ? "PXE-E61: Ağ önyükleme sunucusu bulunamadı. Kablo bağlı mı?" : "Sürücüde disk yok.");
        }

        void TryBoot()
        {
            string boot1 = st.Bios("boot1", "WeeK SSD");
            if (boot1 != "WeeK SSD") { BootFrom(boot1); return; }
            if (st.Bios("sata", "AHCI") != "AHCI") { Bsod("INACCESSIBLE_BOOT_DEVICE", "Disk denetleyici modu değişti (BIOS > Gelişmiş > SATA Modu)."); return; }
            if (!st.SystemIntact) { Bsod("CRITICAL_SYSTEM_FILE_MISSING", st.MissingSystem + " sistem dosyası eksik: kernel.wk / sürücüler."); return; }
            if (Unstable) { Bsod("CLOCK_WATCHDOG_TIMEOUT", "İşlemci hız aşırtması kararsız. Çarpanı düşür veya voltajı artır."); return; }
            ShowBoot();
        }

        bool Unstable
        {
            get
            {
                int m = BiosInt("cpu.mult", 42);
                string v = st.Bios("cpu.volt", "Otomatik");
                int limit = v == "1.50 V" ? 60 : v == "1.40 V" ? 56 : v == "1.30 V" ? 52 : 50;
                return m > limit;
            }
        }

        void ShowNoBoot(string why)
        {
            ClearScreen();
            screen = OSScreen.NoBoot;
            Fill(screenRt, "Black", Color.black);
            Text t = T(screenRt, "Önyüklenebilir aygıt bulunamadı.\n\n" + why + "\n\nÖnyükleme aygıtını BIOS > Önyükleme menüsünden \"WeeK SSD\" yap.", 26, Color.white, TextAnchor.MiddleCenter, true);
            t.rectTransform.offsetMin = new Vector2(100, 200);
            RectTransform b1 = R(screenRt, "B1", 0.25f, 0.08f, 0.49f, 0.16f); Btn(b1, "BIOS'a gir", ShowBios, new Color(1, 1, 1, 0.12f), 22, Color.white);
            RectTransform b2 = R(screenRt, "B2", 0.51f, 0.08f, 0.75f, 0.16f); Btn(b2, "Yeniden dene", ShowPost, new Color(1, 1, 1, 0.12f), 22, Color.white);
        }

        // ------------------------------------------------------------------ boot / BSOD

        void ShowBoot()
        {
            ClearScreen();
            screen = OSScreen.Boot;
            OsInfo os = UsbSystems[InstalledOs];   // 5.0: whatever was installed from USB
            Fill(screenRt, "Black", os.bg);
            Text logo = T(screenRt, os.logo, 110, Color.white, TextAnchor.MiddleCenter);
            logo.rectTransform.anchorMin = new Vector2(0, 0.45f); logo.rectTransform.anchorMax = new Vector2(1, 0.75f);
            Text ver = T(screenRt, os.ver, 22, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleCenter);
            ver.rectTransform.anchorMin = new Vector2(0, 0.38f); ver.rectTransform.anchorMax = new Vector2(1, 0.46f);
            Text dots = T(screenRt, "", 46, Color.white, TextAnchor.MiddleCenter);
            dots.rectTransform.anchorMin = new Vector2(0, 0.2f); dots.rectTransform.anchorMax = new Vector2(1, 0.32f);
            Text info = T(screenRt, safeMode ? "Güvenli Mod" : "", 22, Color.white, TextAnchor.LowerCenter);
            info.rectTransform.offsetMin = new Vector2(0, 40);
            int n = 0;
            Every(0.18f, () => { n++; string s = ""; for (int k = 0; k < 6; k++) s += (k == n % 6) ? "<color=#FFFFFF>●</color> " : "<color=#555555>●</color> "; dots.text = s; });
            float wait = st.Bios("fastboot", "Kapalı") == "Açık" ? 1.2f : 2.6f;
            After(wait, () =>
            {
                st.D.boots++; st.D.bootFails = 0; st.Save();
                poweredOn[flat] = true;
                sessionStart = Time.unscaledTime;
                Sfx2(Sfx.Success, 0.5f, 1.3f);
                if (!st.D.setupDone) ShowSetup(); else ShowLock();
            });
        }

        void Bsod(string code, string detail)
        {
            ClearScreen();
            screen = OSScreen.Bsod;
            poweredOn[flat] = false;
            st.D.bootFails++; st.Save();
            Fill(screenRt, "Blue", new Color(0.0f, 0.36f, 0.7f));
            Text face = T(screenRt, ":(", 160, Color.white, TextAnchor.UpperLeft);
            face.rectTransform.offsetMin = new Vector2(160, 0); face.rectTransform.offsetMax = new Vector2(0, -120);
            Text msg = T(screenRt, "WeeKOS bir sorunla karşılaştı ve yeniden başlatılması gerekiyor.\nBazı hata bilgilerini topluyoruz, ardından yeniden başlatacağız.\n\n%0 tamamlandı", 32, Color.white);
            msg.rectTransform.offsetMin = new Vector2(160, 0); msg.rectTransform.offsetMax = new Vector2(-160, -360);
            Text stop = T(screenRt, "Durdurma kodu: " + code + "\n" + detail, 22, new Color(1, 1, 1, 0.85f), TextAnchor.LowerLeft);
            stop.rectTransform.offsetMin = new Vector2(160, 120);
            int p = 0;
            Timer tm = null;
            tm = Every(0.08f, () =>
            {
                p = Mathf.Min(100, p + UnityEngine.Random.Range(2, 9));
                msg.text = OsName + " bir sorunla karşılaştı ve yeniden başlatılması gerekiyor.\nBazı hata bilgilerini topluyoruz, ardından yeniden başlatacağız.\n\n%" + p + " tamamlandı";
                if (p >= 100) { tm.dead = true; After(0.8f, () => { if (st.D.bootFails >= 2) ShowRecovery(true); else ShowPost(); }); }
            });
        }

        // ------------------------------------------------------------------ first run

        void ShowSetup()
        {
            ClearScreen();
            screen = OSScreen.Setup;
            Wallpaper(screenRt);
            RectTransform card = R(screenRt, "Card", 0.3f, 0.18f, 0.7f, 0.85f);
            if (GInput.Mobile) { card.anchorMin = new Vector2(0.18f, 0.08f); card.anchorMax = new Vector2(0.82f, 0.92f); }
            Glass(card, "G", 1.3f, 36f);
            Text h = T(card, "<b>Merhaba.</b>\nWeeKOS'a hoş geldin", 40, Fg, TextAnchor.UpperCenter); h.rectTransform.offsetMax = new Vector2(0, -40);
            Text l1 = T(card, "Kullanıcı adın", 20, Sub); SetA(l1.rectTransform, 0.1f, 0.58f, 0.9f, 0.64f);
            string defName = OnlineService.I != null && !string.IsNullOrEmpty(OnlineService.I.MyName) ? OnlineService.I.MyName : "Leo";
            RectTransform nf = R(card, "NF", 0.1f, 0.5f, 0.9f, 0.58f); InputField name = Field(nf, "Adın", defName, 20, 24);
            Text l2 = T(card, "PIN (isteğe bağlı, 4 rakam)", 20, Sub); SetA(l2.rectTransform, 0.1f, 0.4f, 0.9f, 0.46f);
            RectTransform pf = R(card, "PF", 0.1f, 0.32f, 0.9f, 0.4f); InputField pin = Field(pf, "boş bırakabilirsin", "", 4, 24); pin.contentType = InputField.ContentType.Pin;
            RectTransform th = R(card, "Theme", 0.1f, 0.2f, 0.9f, 0.29f);
            HorizontalLayoutGroup hl = th.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 12; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(th, "Koyu tema", () => { st.Set("theme", "koyu"); ShowSetupKeep(name.text, pin.text); });
            Btn(th, "Açık tema", () => { st.Set("theme", "acik"); ShowSetupKeep(name.text, pin.text); });
            RectTransform go = R(card, "Go", 0.25f, 0.05f, 0.75f, 0.15f);
            Btn(go, "Başla  →", () =>
            {
                st.Set("user", string.IsNullOrEmpty(name.text.Trim()) ? defName : name.text.Trim());
                if (pin.text.Length == 4) st.Set("pin", pin.text);
                st.D.setupDone = true; st.Save();
                ShowDesktop();
            }, Accent, 24, Color.white);
        }

        void ShowSetupKeep(string n, string p) { ShowSetup(); }

        static void SetA(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }

        // ------------------------------------------------------------------ lock screen

        void ShowLock()
        {
            ClearScreen();
            screen = OSScreen.Lock;
            Wallpaper(screenRt);
            Text clock = T(screenRt, Clock(), 150, Color.white, TextAnchor.MiddleCenter);
            SetA(clock.rectTransform, 0, 0.6f, 1, 0.85f);
            Text date = T(screenRt, DateText(), 30, new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter);
            SetA(date.rectTransform, 0, 0.53f, 1, 0.61f);
            screenTick = () => { clock.text = Clock(); };
            RectTransform card = R(screenRt, "Card", 0.36f, 0.12f, 0.64f, 0.46f);
            if (GInput.Mobile) { card.anchorMin = new Vector2(0.25f, 0.06f); card.anchorMax = new Vector2(0.75f, 0.5f); }
            Glass(card, "G", 1.1f, 34f);
            Image av = Fill(card, "Avatar", Accent, 60f); SetA(av.rectTransform, 0.4f, 0.62f, 0.6f, 0.92f);
            av.preserveAspect = true;
            Text ini = T(av.transform, User.Substring(0, 1).ToUpper(), 44, Color.white, TextAnchor.MiddleCenter);
            Text nm = T(card, "<b>" + User + "</b>", 28, Fg, TextAnchor.MiddleCenter); SetA(nm.rectTransform, 0, 0.48f, 1, 0.6f);
            string pin = st.Get("pin");
            if (!string.IsNullOrEmpty(pin) && !st.GetB("auto.login"))
            {
                RectTransform pf = R(card, "Pin", 0.15f, 0.27f, 0.85f, 0.42f);
                InputField f = Field(pf, "PIN", "", 4, 26); f.contentType = InputField.ContentType.Pin;
                Text err = T(card, "", 18, new Color(1, 0.4f, 0.4f), TextAnchor.MiddleCenter); SetA(err.rectTransform, 0, 0.2f, 1, 0.27f);
                RectTransform go = R(card, "Go", 0.25f, 0.05f, 0.75f, 0.19f);
                Action tryIt = () => { if (f.text == pin) { Sfx2(Sfx.Success, 0.4f, 1.5f); ShowDesktop(); } else { err.text = "Yanlış PIN"; f.text = ""; Sfx2(Sfx.Fail, 0.4f); } };
                Btn(go, "Giriş", tryIt, Accent, 22, Color.white);
                f.onEndEdit.AddListener(_ => { if (TouchKeyboard.Submitting || Input.GetKey(KeyCode.Return)) tryIt(); });
                RectTransform forgot = R(card, "F", 0.6f, 0.02f, 0.98f, 0.06f);
            }
            else
            {
                RectTransform go = R(card, "Go", 0.2f, 0.15f, 0.8f, 0.35f);
                Btn(go, "Giriş yap", ShowDesktop, Accent, 24, Color.white);
            }
            PowerCorner(screenRt);
        }

        string User { get { string u = st.Get("user", "Leo"); return string.IsNullOrEmpty(u) ? "Leo" : u; } }

        void PowerCorner(RectTransform p)
        {
            RectTransform r = R(p, "Power", 1, 0, 1, 0, -300, 30, 30, -90);
            HorizontalLayoutGroup hl = r.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(r, "⏻ Kapat", Shutdown, new Color(0, 0, 0, 0.35f), 18, Color.white);
            Btn(r, "↺ Yeniden", Restart, new Color(0, 0, 0, 0.35f), 18, Color.white);
            RectTransform leave = R(p, "Leave", 0, 1, 0, 1, 30, -80, -260, 24);
            Btn(leave, "← Bilgisayardan kalk", Leave, new Color(0, 0, 0, 0.4f), 18, Color.white);
        }

        public void Shutdown()
        {
            st.Save();
            ClearScreen();
            screen = OSScreen.Off;
            poweredOn[flat] = false;
            safeMode = false;
            Fill(screenRt, "Black", Color.black);
            Text t = T(screenRt, "Kapatılıyor...", 34, Color.white, TextAnchor.MiddleCenter);
            After(1.4f, () =>
            {
                t.text = "";
                RectTransform pb = R(screenRt, "On", 0.42f, 0.42f, 0.58f, 0.58f);
                Btn(pb, "⏻\nAÇ", ShowPost, new Color(1, 1, 1, 0.08f), 34, Color.white);
                RectTransform lv = R(screenRt, "Lv", 0.4f, 0.25f, 0.6f, 0.32f);
                Btn(lv, "Masadan kalk", Leave, new Color(1, 1, 1, 0.08f), 22, Color.white);
            });
        }

        public void Restart()
        {
            st.Save();
            poweredOn[flat] = false;
            ClearScreen();
            Fill(screenRt, "Black", Color.black);
            T(screenRt, "Yeniden başlatılıyor...", 34, Color.white, TextAnchor.MiddleCenter);
            After(1.4f, ShowPost);
        }

        void Sleep()
        {
            ClearScreen();
            screen = OSScreen.Sleep;
            Image b = Fill(screenRt, "Black", Color.black);
            Button wake = b.gameObject.AddComponent<Button>();
            wake.onClick.AddListener(ShowLock);
            T(screenRt, "Uyku modu · uyandırmak için dokun", 18, new Color(1, 1, 1, 0.15f), TextAnchor.LowerCenter).rectTransform.offsetMin = new Vector2(0, 30);
        }

        // ------------------------------------------------------------------ wallpaper

        static readonly string[] WallNames = { "Okyanus Camı", "Gün Batımı", "L.A. Neon", "Aurora", "Gece Yarısı", "Pastel", "Orman", "Lav" };
        static readonly Color[][] Walls =
        {
            new[] { new Color(0.1f, 0.45f, 0.95f), new Color(0.02f, 0.12f, 0.35f), new Color(0.3f, 0.9f, 1f), new Color(0.5f, 0.3f, 1f) },
            new[] { new Color(1f, 0.55f, 0.3f), new Color(0.45f, 0.1f, 0.4f), new Color(1f, 0.85f, 0.4f), new Color(1f, 0.3f, 0.5f) },
            new[] { new Color(0.9f, 0.1f, 0.6f), new Color(0.05f, 0.02f, 0.2f), new Color(0f, 0.9f, 1f), new Color(1f, 0.4f, 0.8f) },
            new[] { new Color(0.1f, 0.8f, 0.6f), new Color(0.03f, 0.05f, 0.2f), new Color(0.4f, 1f, 0.6f), new Color(0.5f, 0.3f, 1f) },
            new[] { new Color(0.12f, 0.12f, 0.25f), new Color(0.01f, 0.01f, 0.04f), new Color(0.3f, 0.3f, 0.7f), new Color(0.2f, 0.1f, 0.4f) },
            new[] { new Color(1f, 0.8f, 0.9f), new Color(0.7f, 0.8f, 1f), new Color(1f, 1f, 0.8f), new Color(0.8f, 0.7f, 1f) },
            new[] { new Color(0.2f, 0.6f, 0.3f), new Color(0.02f, 0.15f, 0.08f), new Color(0.6f, 0.9f, 0.4f), new Color(0.1f, 0.4f, 0.3f) },
            new[] { new Color(1f, 0.3f, 0.05f), new Color(0.2f, 0.02f, 0.02f), new Color(1f, 0.7f, 0.1f), new Color(0.6f, 0.05f, 0.1f) },
        };
        RectTransform wallRt;

        void Wallpaper(RectTransform p)
        {
            int w = Mathf.Clamp(st.GetI("wall", 0), 0, Walls.Length - 1);
            if (safeMode) { Fill(p, "Wall", Color.black); return; }
            if (SkinWallpaper(p)) return;
            Color[] c = Walls[w];
            wallRt = UIFactory.Full(p, "Wall");
            Image g = UIFactory.Img(wallRt, "Grad", UIFactory.Gradient(c[0], c[1]), Color.white);
            // soft "liquid" blobs
            if (st.GetB("wall.blobs", true))
            {
                Image b1 = UIFactory.Img(wallRt, "Blob1", UIFactory.Circle, new Color(c[2].r, c[2].g, c[2].b, 0.45f)); SetA(b1.rectTransform, -0.15f, 0.35f, 0.45f, 1.25f);
                Image b2 = UIFactory.Img(wallRt, "Blob2", UIFactory.Circle, new Color(c[3].r, c[3].g, c[3].b, 0.4f)); SetA(b2.rectTransform, 0.55f, -0.3f, 1.2f, 0.6f);
                Image b3 = UIFactory.Img(wallRt, "Blob3", UIFactory.Circle, new Color(1, 1, 1, 0.08f)); SetA(b3.rectTransform, 0.3f, 0.1f, 0.75f, 0.75f);
                if (st.GetB("wall.anim", true) && !st.GetB("a11y.motion"))
                {
                    RectTransform r1 = b1.rectTransform, r2 = b2.rectTransform;
                    Action prev = screenTick;
                    screenTick = () =>
                    {
                        if (prev != null) prev();
                        float t = Time.unscaledTime * 0.15f;
                        if (r1 != null) r1.anchoredPosition = new Vector2(Mathf.Sin(t) * 60f, Mathf.Cos(t * 0.8f) * 40f);
                        if (r2 != null) r2.anchoredPosition = new Vector2(Mathf.Cos(t * 0.7f) * 70f, Mathf.Sin(t * 1.1f) * 50f);
                    };
                }
            }
            if (!string.IsNullOrEmpty(st.Get("wall.text")))
            {
                Text t = T(wallRt, st.Get("wall.text"), 90, new Color(1, 1, 1, 0.25f), TextAnchor.MiddleCenter);
            }
        }
    }

    /// <summary>Drag handle for WeeKOS windows (title bar).</summary>
    public class OSDrag : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public RectTransform target;
        public Action onDown;
        public Canvas canvas;
        public void OnPointerDown(PointerEventData e) { if (onDown != null) onDown(); }
        public void OnDrag(PointerEventData e)
        {
            if (target == null) return;
            float s = canvas != null ? canvas.scaleFactor : 1f;
            target.anchoredPosition += e.delta / Mathf.Max(0.01f, s);
        }
    }
}
