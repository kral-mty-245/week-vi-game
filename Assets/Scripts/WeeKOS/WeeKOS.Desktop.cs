using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public partial class WeeKOS
    {
        public class Win
        {
            public string id, title;
            public RectTransform root, body;
            public Text titleText;
            public bool max;
            public Vector2 pos, size;
            public Action onClose;
            public Action tick;
        }

        public class AppInfo
        {
            public string id, name, glyph, desc; public Color color; public Action<Win> build; public bool optional;
        }

        readonly List<Win> wins = new List<Win>();
        RectTransform winLayer, dockRt, iconLayer, topBar, toastLayer;
        GameObject startMenu, notifCenter;
        Image overlayNight, overlayDim, glitchOverlay;
        GameObject ransomOverlay;
        readonly List<string> notifications = new List<string>();

        // ------------------------------------------------------------------ desktop

        void ShowDesktop()
        {
            ClearScreen();
            screen = OSScreen.Desktop;
            Wallpaper(screenRt);
            iconLayer = UIFactory.Full(screenRt, "Icons");
            BuildDesktopIcons();
            winLayer = UIFactory.Full(screenRt, "Windows");
            if (!SkinPanels()) { BuildTopBar(); BuildDock(); }
            toastLayer = R(screenRt, "Toasts", 1, 1, 1, 1, -460, -600, 20, 70);
            VerticalLayoutGroup vl = toastLayer.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 10; vl.childControlHeight = false; vl.childForceExpandHeight = false; vl.childControlWidth = true;
            overlayNight = Fill(screenRt, "Night", new Color(1f, 0.55f, 0.15f, 0f)); overlayNight.raycastTarget = false;
            overlayDim = Fill(screenRt, "Dim", new Color(0, 0, 0, 0f)); overlayDim.raycastTarget = false;
            ApplyLook();
            if (safeMode)
            {
                for (int i = 0; i < 4; i++)
                {
                    Text s = T(screenRt, "Güvenli Mod", 22, Color.white, i % 2 == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight);
                    s.rectTransform.offsetMin = new Vector2(20, i < 2 ? 60 : 0); s.rectTransform.offsetMax = new Vector2(-20, i < 2 ? -60 : -120);
                    s.raycastTarget = false;
                }
                Notify("Güvenli Mod: virüsler ve başlangıç uygulamaları çalışmıyor.");
            }
            Every(1f, TickSecond);
            StartViruses();
            if (st.GetB("start.terminal")) OpenApp("terminal");
            if (st.D.boots <= 1 && !st.GetB("welcome.shown")) { st.SetB("welcome.shown", true); OpenApp("welcome"); }
            screenTick = DesktopTick;
            Notify("Hoş geldin, " + User + ".");
        }

        void DesktopTick()
        {
            for (int i = 0; i < wins.Count; i++) if (wins[i].tick != null) { try { wins[i].tick(); } catch (Exception e) { Debug.LogWarning("[WeeKOS] " + wins[i].id + ": " + e.Message); wins[i].tick = null; } }
            if (wallRt != null && st.GetB("wall.anim", true)) { }
            VirusFrame();
            if (Key(KeyCode.LeftWindows) || Key(KeyCode.RightWindows) || Key(KeyCode.F1)) ToggleStart();
        }

        Text topClock, topStatus;

        void BuildTopBar()
        {
            topBar = R(screenRt, "Top", 0, 1, 1, 1, 12, -58, 12, 8);
            Glass(topBar, "G", 1f, 18f);
            RectTransform w = R(topBar, "W", 0, 0, 0, 1, 8, 6, -150, 6);
            Btn(w, "<b>W</b>eeKOS", ToggleStart, new Color(1, 1, 1, 0f), 22);
            topStatus = T(topBar, "", 18, Fg, TextAnchor.MiddleRight);
            topStatus.rectTransform.offsetMax = new Vector2(-260, 0);
            topClock = T(topBar, "", 20, Fg, TextAnchor.MiddleRight);
            topClock.rectTransform.offsetMax = new Vector2(-70, 0);
            RectTransform nb = R(topBar, "N", 1, 0, 1, 1, -62, 6, 8, 6);
            Btn(nb, "☰", ToggleNotifications, new Color(1, 1, 1, 0f), 22);
            Text apps = T(topBar, "", 18, Sub, TextAnchor.MiddleLeft); apps.rectTransform.offsetMin = new Vector2(170, 0);
            RectTransform lv = R(topBar, "Leave", 0.5f, 0, 0.5f, 1, -120, 6, -120, 6);
            Btn(lv, "← Masadan kalk", Leave, new Color(1, 1, 1, 0.08f), 16);
            TickSecond();
        }

        void TickSecond()
        {
            if (topClock != null) topClock.text = Clock();
            if (topStatus != null)
            {
                string s = "";
                s += Online ? "Wi-Fi ▲" : "<color=#FF6060>Bağlantı yok</color>";
                s += "    ♪ " + Mathf.RoundToInt(st.GetF("snd.sys", 0.8f) * 100) + "%";
                s += "    🔋 " + (st.GetB("power.saver") ? "Tasarruf" : "100%");
                if (st.GetB("focus")) s += "    ☾ Odak";
                topStatus.text = s;
            }
            st.D.uptimeTotal++;
        }

        public bool Online
        {
            get
            {
                return st.GetB("net.wifi", true) && !st.GetB("net.airplane") && st.Bios("lan", "Açık") == "Açık" && st.GetB("dev.ag", true)
                    && Application.internetReachability != NetworkReachability.NotReachable;
            }
        }

        void BuildDock()
        {
            float size = st.GetF("dock.size", 1f);
            dockRt = R(screenRt, "Dock", 0.5f, 0, 0.5f, 0, -520, 16, -520, -16 - 96 * size);
            Glass(dockRt, "G", 1.15f, 30f);
            HorizontalLayoutGroup hl = dockRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(14, 14, 10, 10); hl.spacing = 10; hl.childControlWidth = false; hl.childControlHeight = false; hl.childAlignment = TextAnchor.MiddleCenter;
            List<string> pinned = new List<string>(st.Get("dock.apps", "browser,files,terminal,settings,store,defender,taskmgr,notepad,calc").Split(','));
            int n = 0;
            foreach (string id in pinned)
            {
                AppInfo a = App(id);
                if (a == null || !st.Installed(id)) continue;
                n++;
                RectTransform cell = UIFactory.Rect(dockRt, "App_" + id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                cell.sizeDelta = new Vector2(76 * size, 76 * size);
                AppIcon(cell, a, () => OpenApp(a.id), 30 * size);
            }
            dockRt.offsetMin = new Vector2(-(n * 86 * size + 30) / 2f, 16);
            dockRt.offsetMax = new Vector2((n * 86 * size + 30) / 2f, 16 + 96 * size);
            if (st.GetB("dock.hide")) dockRt.gameObject.AddComponent<CanvasGroup>().alpha = 0.25f;
        }

        void AppIcon(RectTransform cell, AppInfo a, Action click, float glyphSize)
        {
            Image bg = UIFactory.Img(cell, "Bg", UIFactory.Gradient(Color.Lerp(a.color, Color.white, 0.25f), Color.Lerp(a.color, Color.black, 0.25f)), Color.white);
            bg.sprite = UIFactory.Rounded; bg.type = Image.Type.Sliced; bg.color = a.color; bg.raycastTarget = true; bg.pixelsPerUnitMultiplier = 0.6f;
            Image shine = UIFactory.Img(bg.transform, "Shine", UIFactory.Gradient(new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0f)), Color.white);
            SetA(shine.rectTransform, 0.06f, 0.5f, 0.94f, 0.96f);
            Button b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
            b.onClick.AddListener(() => { Click(); click(); });
            Text g = UIFactory.Label(bg.transform, "G", a.glyph, Mathf.RoundToInt(glyphSize), Color.white, TextAnchor.MiddleCenter, UITheme.Display);
        }

        void BuildDesktopIcons()
        {
            if (!st.GetB("desk.icons", true)) return;
            RectTransform grid = R(iconLayer, "Grid", 0, 0, 0, 1, Skin == 1 ? 100 : 24, 140, Skin == 1 ? -226 : -150, Skin == 1 || Skin == 4 ? 80 : 24);
            GridLayoutGroup gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            float s = st.GetF("desk.iconSize", 1f);
            gl.cellSize = new Vector2(120 * s, 120 * s); gl.spacing = new Vector2(8, 14); gl.startAxis = GridLayoutGroup.Axis.Vertical;
            string[] ids = { "files", "browser", "trash", "virus", "store", "sysinfo", "stats" };
            foreach (string id in ids)
            {
                AppInfo a = App(id); if (a == null) continue;
                RectTransform cell = UIFactory.Rect(grid, "I", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                RectTransform ic = R(cell, "Ic", 0.2f, 0.32f, 0.8f, 0.98f);
                AppIcon(ic, a, () => OpenApp(a.id), 30 * s);
                Text t = UIFactory.Label(cell, "L", a.name, Mathf.RoundToInt(16 * TextScale), Color.white, TextAnchor.UpperCenter);
                SetA(t.rectTransform, 0, 0, 1, 0.3f);
            }
            // user files on the desktop folder
            foreach (OSFile f in st.List("/Kullanıcı/Masaüstü"))
            {
                OSFile ff = f;
                RectTransform cell = UIFactory.Rect(grid, "F", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                RectTransform ic = R(cell, "Ic", 0.2f, 0.32f, 0.8f, 0.98f);
                AppIcon(ic, new AppInfo { glyph = ff.dir ? "▣" : "≡", color = ff.dir ? new Color(1f, 0.75f, 0.3f) : new Color(0.85f, 0.88f, 0.95f) }, () => OpenFile(ff.path), 34 * s);
                Text t = UIFactory.Label(cell, "L", OSState.Name(ff.path), Mathf.RoundToInt(15 * TextScale), Color.white, TextAnchor.UpperCenter);
                SetA(t.rectTransform, 0, 0, 1, 0.3f);
            }
        }

        public void RefreshDesktopIcons()
        {
            if (iconLayer == null) return;
            UIFactory.Clear(iconLayer);
            BuildDesktopIcons();
        }

        // ------------------------------------------------------------------ look (settings with a visible effect)

        public void ApplyLook()
        {
            if (overlayNight != null) overlayNight.color = new Color(1f, 0.55f, 0.15f, st.GetB("night.light") ? st.GetF("night.amount", 0.18f) : 0f);
            if (overlayDim != null) overlayDim.color = new Color(0, 0, 0, 1f - Mathf.Clamp(st.GetF("bright", 1f), 0.25f, 1f) + (st.GetB("power.saver") ? 0.12f : 0f));
            if (overlayNight != null) overlayNight.transform.SetAsLastSibling();
            if (overlayDim != null) overlayDim.transform.SetAsLastSibling();
        }

        /// <summary>Rebuilds the desktop (theme / glass / dock changes) and reopens the windows that were open.</summary>
        public void RebuildDesktop()
        {
            List<string> open = new List<string>();
            foreach (Win w in wins) if (w.id != null && !w.id.StartsWith("popup")) open.Add(w.id);
            ShowDesktop();
            foreach (string id in open) OpenApp(id);
        }

        // ------------------------------------------------------------------ start menu

        void ToggleStart()
        {
            if (startMenu != null) { startMenu.SetActive(!startMenu.activeSelf); if (startMenu.activeSelf) startMenu.transform.SetAsLastSibling(); return; }
            RectTransform m = StartPlace();
            if (GInput.Mobile) { m.anchorMin = new Vector2(0.1f, 0.08f); m.anchorMax = new Vector2(0.9f, 0.92f); m.offsetMin = Vector2.zero; m.offsetMax = Vector2.zero; }
            startMenu = m.gameObject;
            Glass(m, "G", 1.4f, 30f);
            Text who = T(m, "<b>" + User + "</b>   <color=#" + ColorUtility.ToHtmlStringRGB(Sub) + ">WeeKOS 2.1</color>", 24, Fg); who.rectTransform.offsetMin = new Vector2(24, 0); who.rectTransform.offsetMax = new Vector2(0, -20);
            RectTransform sf = R(m, "Search", 0, 1, 1, 1, 20, -120, 20, 66);
            InputField search = Field(sf, "Uygulama, ayar veya dosya ara...", "", 40, 20);
            RectTransform listRt = R(m, "List", 0, 0, 1, 1, 14, 90, 14, 130);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            Action fill = null;
            fill = () =>
            {
                UIFactory.Clear(content);
                string q = search.text.Trim().ToLowerInvariant();
                foreach (AppInfo a in Apps)
                {
                    if (!st.Installed(a.id) || a.id == "welcome") continue;
                    if (q.Length > 0 && !a.name.ToLowerInvariant().Contains(q) && !(a.desc ?? "").ToLowerInvariant().Contains(q)) continue;
                    AppInfo aa = a;
                    RectTransform r = Row(content, 62);
                    RectTransform ic = R(r, "Ic", 0, 0, 0, 1, 4, 4, -58, 4);
                    AppIcon(ic, a, () => { startMenu.SetActive(false); OpenApp(aa.id); }, 24);
                    RectTransform br = R(r, "B", 0, 0, 1, 1, 66, 2, 2, 2);
                    Button b = Btn(br, "", () => { startMenu.SetActive(false); OpenApp(aa.id); }, new Color(1, 1, 1, 0.04f));
                    Text t = UIFactory.ButtonText(b); t.alignment = TextAnchor.MiddleLeft; t.text = "<b>" + a.name + "</b>   <color=#" + ColorUtility.ToHtmlStringRGB(Sub) + ">" + a.desc + "</color>";
                }
                if (q.Length > 0)
                    foreach (SettingDef sd in SettingDefs)
                        if (sd.label.ToLowerInvariant().Contains(q))
                        {
                            SettingDef s2 = sd;
                            RectTransform r = Row(content, 52);
                            Btn(r, "⚙  " + sd.cat + " › " + sd.label, () => { startMenu.SetActive(false); settingsCat = s2.cat; OpenApp("settings"); }, new Color(1, 1, 1, 0.05f), 18);
                        }
                if (q.Length > 1)
                    foreach (OSFile f in st.D.files)
                        if (!f.trash && OSState.Name(f.path).ToLowerInvariant().Contains(q))
                        {
                            OSFile ff = f;
                            RectTransform r = Row(content, 52);
                            Btn(r, (f.dir ? "▣  " : "≡  ") + f.path, () => { startMenu.SetActive(false); OpenFile(ff.path); }, new Color(1, 1, 1, 0.05f), 17);
                        }
            };
            search.onValueChanged.AddListener(_ => fill());
            fill();
            RectTransform pw = R(m, "Power", 0, 0, 1, 0, 14, 14, 14, -76);
            HorizontalLayoutGroup hl = pw.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(pw, "⏻ Kapat", Shutdown, new Color(1, 0.3f, 0.3f, 0.35f), 18);
            Btn(pw, "↺ Yeniden", Restart, null, 18);
            Btn(pw, "☾ Uyku", Sleep, null, 18);
            Btn(pw, "⇥ Kilitle", ShowLock, null, 18);
            Btn(pw, "← Kalk", Leave, null, 18);
        }

        void ToggleNotifications()
        {
            if (notifCenter != null) { notifCenter.SetActive(!notifCenter.activeSelf); if (notifCenter.activeSelf) { notifCenter.transform.SetAsLastSibling(); FillNotif(); } return; }
            RectTransform m = R(screenRt, "Notif", 1, 1, 1, 1, -480, -900, 14, 70);
            notifCenter = m.gameObject;
            Glass(m, "G", 1.4f, 30f);
            FillNotif();
        }

        void FillNotif()
        {
            RectTransform m = (RectTransform)notifCenter.transform;
            for (int i = m.childCount - 1; i >= 1; i--) Destroy(m.GetChild(i).gameObject);
            Text h = T(m, "<b>" + Clock() + "</b>\n" + DateText(), 26, Fg); h.rectTransform.offsetMin = new Vector2(22, 0); h.rectTransform.offsetMax = new Vector2(0, -18);
            RectTransform q = R(m, "Quick", 0, 1, 1, 1, 16, -330, 16, 110);
            GridLayoutGroup g = q.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(140, 90); g.spacing = new Vector2(8, 8);
            QuickToggle(q, "Wi-Fi", "net.wifi", true);
            QuickToggle(q, "Uçak", "net.airplane", false);
            QuickToggle(q, "Bluetooth", "bt.on", true);
            QuickToggle(q, "Gece ışığı", "night.light", false);
            QuickToggle(q, "Odak", "focus", false);
            QuickToggle(q, "Tasarruf", "power.saver", false);
            RectTransform sl = R(m, "Bright", 0, 1, 1, 1, 20, -390, 20, 340);
            Text bl = T(sl, "Parlaklık", 16, Sub, TextAnchor.UpperLeft);
            RectTransform sr2 = R(sl, "S", 0, 0, 1, 0.6f);
            UIFactory.Slider(sr2, "Sl", 0.25f, 1f, st.GetF("bright", 1f), v => { st.SetF("bright", v); ApplyLook(); }, Accent);
            RectTransform listRt = R(m, "List", 0, 0, 1, 1, 14, 70, 14, 400);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            if (notifications.Count == 0) { RectTransform r = Row(content, 50); T(r, "Bildirim yok", 18, Sub, TextAnchor.MiddleCenter); }
            for (int i = notifications.Count - 1; i >= 0; i--) { RectTransform r = Row(content, 64); Glass(r, "G", 0.8f, 14f); Text t = T(r, notifications[i], 17, Fg, TextAnchor.MiddleLeft); t.rectTransform.offsetMin = new Vector2(14, 0); }
            RectTransform clr = R(m, "Clr", 0, 0, 1, 0, 16, 14, 16, -58);
            Btn(clr, "Tümünü temizle", () => { notifications.Clear(); FillNotif(); }, null, 18);
        }

        void QuickToggle(RectTransform p, string label, string key, bool def)
        {
            bool on = st.GetB(key, def);
            Btn(p, label + "\n<size=14>" + (on ? "Açık" : "Kapalı") + "</size>", () => { st.SetB(key, !st.GetB(key, def)); ApplyLook(); TickSecond(); FillNotif(); }, on ? Accent : null, 18, on ? Color.white : (Color?)null);
        }

        public void Notify(string text)
        {
            notifications.Add(Clock() + "  ·  " + text);
            if (notifications.Count > 40) notifications.RemoveAt(0);
            if (toastLayer == null || st.GetB("focus") || !st.GetB("notif.on", true)) return;
            RectTransform t = UIFactory.Rect(toastLayer, "Toast", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.sizeDelta = new Vector2(0, 86);
            Glass(t, "G", 1.3f, 20f);
            Text tx = T(t, "<b>" + OsName + "</b>\n" + text, 17, Fg, TextAnchor.MiddleLeft); tx.rectTransform.offsetMin = new Vector2(18, 0); tx.rectTransform.offsetMax = new Vector2(-12, 0);
            GameObject go = t.gameObject;
            After(st.GetF("notif.time", 4f), () => { if (go != null) Destroy(go); });
            if (st.GetB("snd.notif", true)) Sfx2(global::ViceCity.Sfx.Phone, 0.25f, 1.4f);
        }

        // ------------------------------------------------------------------ windows

        public Win OpenApp(string id)
        {
            AppInfo a = App(id);
            if (a == null) { Notify("Uygulama bulunamadı: " + id); return null; }
            if (!st.Installed(id)) { Notify(a.name + " yüklü değil. WeeK Store'dan yükle."); return null; }
            foreach (Win w in wins) if (w.id == id) { Focus(w); return w; }
            if (st.GetB("parental") && (id == "virus" || id == "browser")) { Notify("Ebeveyn denetimi bu uygulamayı engelliyor."); return null; }
            Win win = NewWindow(id, a.name, a.glyph, a.color);
            try { a.build(win); } catch (Exception e) { Debug.LogWarning("[WeeKOS] " + id + ": " + e); T(win.body, "Uygulama çöktü:\n" + e.Message, 18, new Color(1, 0.4f, 0.4f)); }
            return win;
        }

        Win NewWindow(string id, string title, string glyph, Color color, float w = 1080, float h = 680)
        {
            Win win = new Win { id = id, title = title };
            RectTransform root = UIFactory.Rect(winLayer, "Win_" + id, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            int k = wins.Count % 6;
            root.sizeDelta = new Vector2(w, h);
            root.anchoredPosition = new Vector2(-120 + k * 40, 40 - k * 34);
            win.root = root;
            // windows need a fairly solid body under the glass, otherwise stacked windows' text mixes
            float back = Mathf.Lerp(0.9f, 0.99f, Mathf.InverseLerp(2f, 0.3f, GlassMul));
            Fill(root, "Back", Dark ? new Color(0.08f, 0.1f, 0.16f, back) : new Color(0.97f, 0.97f, 0.99f, back), 26f);
            Glass(root, "Frame", 0.9f, 26f, 0.9f);
            Image shadow = Fill(root, "Shadow", new Color(0, 0, 0, 0.35f), 30f); shadow.raycastTarget = false;
            shadow.rectTransform.offsetMin = new Vector2(-10, -16); shadow.rectTransform.offsetMax = new Vector2(10, 4); shadow.transform.SetAsFirstSibling();
            RectTransform bar = R(root, "Bar", 0, 1, 1, 1, 0, -54, 0, 0);
            Image barImg = bar.gameObject.AddComponent<Image>(); barImg.color = new Color(0, 0, 0, 0.001f);
            OSDrag drag = bar.gameObject.AddComponent<OSDrag>(); drag.target = root; drag.canvas = canvas; drag.onDown = () => Focus(win);
            Text tt = T(bar, "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + glyph + "</color>   <b>" + title + "</b>", 19, Fg, TextAnchor.MiddleLeft);
            tt.rectTransform.offsetMin = new Vector2(150, 0);
            win.titleText = tt;
            if (!SkinFrame(win, root, bar, tt, () => root.gameObject.SetActive(false)))
            {
            Dot(bar, 22, new Color(1f, 0.37f, 0.34f), "×", () => CloseWindow(win));
            Dot(bar, 60, new Color(1f, 0.74f, 0.2f), "–", () => root.gameObject.SetActive(false));
            Dot(bar, 98, new Color(0.25f, 0.8f, 0.35f), "+", () => ToggleMax(win));
            }
            win.body = R(root, "Body", 0, 0, 1, 1, 12, 12, 12, 58);
            wins.Add(win);
            if (GInput.Mobile || st.GetB("win.max")) ToggleMax(win);
            Focus(win);
            if (st.GetB("snd.open", true)) Sfx2(global::ViceCity.Sfx.Click, 0.3f, 1.4f);
            return win;
        }

        void Dot(RectTransform bar, float x, Color c, string sym, Action a)
        {
            RectTransform r = R(bar, "Dot", 0, 0.5f, 0, 0.5f, x - 15, -15, -(x + 15), -15);
            Image img = Fill(r, "D", c, 15f);
            Button b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            b.onClick.AddListener(() => { Click(); a(); });
            Text t = UIFactory.Label(img.transform, "S", sym, 20, new Color(0, 0, 0, 0.55f), TextAnchor.MiddleCenter);
            t.GetComponent<Shadow>().enabled = false;
        }

        void ToggleMax(Win w)
        {
            if (!w.max)
            {
                w.pos = w.root.anchoredPosition; w.size = w.root.sizeDelta;
                w.root.anchorMin = Vector2.zero; w.root.anchorMax = Vector2.one;
                w.root.offsetMin = new Vector2(Skin == 1 ? 92 : 8, GInput.Mobile ? 8 : Skin == 1 ? 8 : Skin == 2 || Skin == 3 ? 78 : 130); w.root.offsetMax = new Vector2(-8, Skin == 2 || Skin == 3 ? -8 : -64);
                w.max = true;
            }
            else
            {
                w.root.anchorMin = w.root.anchorMax = new Vector2(0.5f, 0.5f);
                w.root.sizeDelta = w.size; w.root.anchoredPosition = w.pos;
                w.max = false;
            }
        }

        void Focus(Win w) { if (w.root == null) return; w.root.gameObject.SetActive(true); w.root.SetAsLastSibling(); }

        public void CloseWindow(Win w)
        {
            if (w == null) return;
            wins.Remove(w);
            if (w.onClose != null) { try { w.onClose(); } catch (Exception) { } }
            if (w.root != null) Destroy(w.root.gameObject);
        }

        public void CloseWindow(string id) { Win w = wins.Find(x => x.id == id); if (w != null) CloseWindow(w); }

        void CloseAllWindows()
        {
            foreach (Win w in wins.ToArray()) CloseWindow(w);
            wins.Clear();
        }

        // ------------------------------------------------------------------ dialogs

        public void Confirm(string title, string text, string ok, Action yes, bool danger = false)
        {
            Win w = NewWindow("popup" + UnityEngine.Random.Range(0, 99999), title, "!", danger ? new Color(1, 0.35f, 0.35f) : Accent, 640, 320);
            if (w.max) ToggleMax(w);
            Text t = T(w.body, text, 20, Fg, TextAnchor.UpperLeft); t.rectTransform.offsetMin = new Vector2(10, 80); t.rectTransform.offsetMax = new Vector2(-10, -10);
            RectTransform b1 = R(w.body, "Ok", 0.52f, 0, 0.98f, 0, 0, 6, 0, -66); Btn(b1, ok, () => { CloseWindow(w); yes(); }, danger ? new Color(0.9f, 0.25f, 0.25f) : Accent, 20, Color.white);
            RectTransform b2 = R(w.body, "No", 0.02f, 0, 0.48f, 0, 0, 6, 0, -66); Btn(b2, "Vazgeç", () => CloseWindow(w));
        }

        public void Prompt(string title, string label, string value, Action<string> done)
        {
            Win w = NewWindow("popup" + UnityEngine.Random.Range(0, 99999), title, "✎", Accent, 640, 300);
            if (w.max) ToggleMax(w);
            Text t = T(w.body, label, 19, Sub); t.rectTransform.offsetMax = new Vector2(0, -6);
            RectTransform fr = R(w.body, "F", 0, 0.45f, 1, 0.75f); InputField f = Field(fr, "", value, 80, 22);
            RectTransform b1 = R(w.body, "Ok", 0.52f, 0, 0.98f, 0, 0, 6, 0, -66); Btn(b1, "Tamam", () => { CloseWindow(w); done(f.text); }, Accent, 20, Color.white);
            RectTransform b2 = R(w.body, "No", 0.02f, 0, 0.48f, 0, 0, 6, 0, -66); Btn(b2, "Vazgeç", () => CloseWindow(w));
            if (!GInput.Mobile) { f.Select(); f.ActivateInputField(); }
        }

        public void Alert(string title, string text)
        {
            Win w = NewWindow("popup" + UnityEngine.Random.Range(0, 99999), title, "i", Accent, 620, 300);
            if (w.max) ToggleMax(w);
            Text t = T(w.body, text, 20, Fg); t.rectTransform.offsetMin = new Vector2(10, 74);
            RectTransform b1 = R(w.body, "Ok", 0.3f, 0, 0.7f, 0, 0, 6, 0, -62); Btn(b1, "Tamam", () => CloseWindow(w), Accent, 20, Color.white);
        }

        // ------------------------------------------------------------------ viruses

        public static readonly string[] VirusTypes = { "popup", "glitch", "eater", "ransom", "mover", "wallpaper", "bsod", "miner", "worm", "typer" };
        public static readonly string[] VirusTypeNames = { "Reklam yağmuru", "Ekran bozucu", "Dosya yiyici", "Fidye yazılımı", "Pencere kaçıran", "Duvar kağıdı korsanı", "Mavi ekran bombası", "Kripto madenci", "Solucan", "Hayalet klavye" };
        public static readonly string[] VirusTypeDesc =
        {
            "Birkaç saniyede bir sahte reklam pencereleri açar.", "Ekranı titretir, renkleri bozar.", "Kullanıcı dosyalarını yavaş yavaş siler.",
            "Masaüstünü kilitler, fidye ister.", "Pencereleri rastgele kaydırır.", "Duvar kağıdını 'HACKED' yapar.",
            "Bir süre sonra bilgisayarı mavi ekrana düşürür.", "İşlemciyi %100 kullanır, sistem yavaşlar.", "Kendini klasörlere kopyalar.", "Bildirimlerle saçma yazılar yazar."
        };
        float virusClock;
        readonly Dictionary<string, float> virusNext = new Dictionary<string, float>();
        readonly HashSet<string> killedUntilReboot = new HashSet<string>();

        public bool VirusRunning(string type)
        {
            if (safeMode) return false;
            foreach (OSVirus v in st.D.viruses) if (v.active && v.type == type && !killedUntilReboot.Contains(v.name)) return true;
            return false;
        }

        public int ActiveVirusCount { get { int n = 0; foreach (OSVirus v in st.D.viruses) if (v.active) n++; return n; } }

        void StartViruses() { virusNext.Clear(); killedUntilReboot.Clear(); virusClock = Time.unscaledTime; }

        /// <summary>Infects the computer (blocked by real-time protection unless it is off).</summary>
        public bool Infect(string type, string name, bool fromDownload = false)
        {
            if (st.GetB("def.realtime", true) && !safeMode)
            {
                Notify("WeeK Defender bir tehdidi engelledi: " + name);
                Sfx2(global::ViceCity.Sfx.Fail, 0.5f);
                return false;
            }
            if (st.GetB("def.firewall", true) && fromDownload && UnityEngine.Random.value < 0.5f) { Notify("Güvenlik duvarı şüpheli bağlantıyı kesti."); return false; }
            st.D.viruses.Add(new OSVirus { name = name, type = type, made = OSState.Now });
            st.AddFile("/WeeKOS/Sistem/" + name + ".exe", false, "VIRUS:" + type);
            st.Save();
            virusNext[type] = Time.unscaledTime + 2f;
            return true;
        }

        public void CureAll()
        {
            foreach (OSVirus v in st.D.viruses) { v.active = false; st.DeleteForever("/WeeKOS/Sistem/" + v.name + ".exe"); }
            st.D.viruses.Clear();
            st.Set("wall.text", "");
            if (ransomOverlay != null) { Destroy(ransomOverlay); ransomOverlay = null; }
            if (glitchOverlay != null) { Destroy(glitchOverlay.gameObject); glitchOverlay = null; }
            if (screenRt != null) screenRt.anchoredPosition = Vector2.zero;
            st.Save();
        }

        bool Due(string type, float min, float max)
        {
            float t;
            if (!virusNext.TryGetValue(type, out t)) { virusNext[type] = Time.unscaledTime + UnityEngine.Random.Range(min, max); return false; }
            if (Time.unscaledTime < t) return false;
            virusNext[type] = Time.unscaledTime + UnityEngine.Random.Range(min, max);
            return true;
        }

        static readonly string[] Ads = { "TEBRİKLER! 1.000.000. ziyaretçisin! Ödülünü al!", "Bilgisayarında 37 virüs bulundu! HEMEN TEMİZLE", "Sıcak bekarlar... değil, sıcak simitler bölgende!", "Ücretsiz V-Bucks!!! Tıkla", "WeeKOS lisansın sona erdi (değil)", "Bu reklamı kapatırsan bir tane daha açılacak", "Araba garantin hakkında aradık", "RAM indir — %100 hız" };
        static readonly string[] Ghost = { "selam ben bilgisayarının içindeyim", "dosyalarına bakıyorum", "neden o klasörü sakladın?", "ben gidiyorum... şaka", "kırmızı kabloyu kes", "tarayıcı geçmişin ilginç", "mimbus seni selamlıyor" };

        void VirusFrame()
        {
            if (screen != OSScreen.Desktop || safeMode) return;
            if (VirusRunning("popup") && Due("popup", 3f, 6f) && wins.Count < 14)
            {
                Win w = NewWindow("popupAd" + UnityEngine.Random.Range(0, 99999), "!!! REKLAM !!!", "$", new Color(1, 0.2f, 0.6f), 520, 260);
                if (w.max) ToggleMax(w);
                w.root.anchoredPosition = new Vector2(UnityEngine.Random.Range(-600, 600), UnityEngine.Random.Range(-300, 300));
                Text t = T(w.body, "<b>" + Ads[UnityEngine.Random.Range(0, Ads.Length)] + "</b>", 24, new Color(1f, 0.9f, 0.2f), TextAnchor.MiddleCenter);
                Image bg = Fill(w.body, "B", new Color(0.5f, 0, 0.3f, 0.6f), 10); bg.transform.SetAsFirstSibling();
            }
            if (VirusRunning("glitch"))
            {
                if (glitchOverlay == null) { glitchOverlay = Fill(screenRt, "Glitch", new Color(1, 0, 0, 0)); glitchOverlay.raycastTarget = false; }
                glitchOverlay.transform.SetAsLastSibling();
                float r = UnityEngine.Random.value;
                glitchOverlay.color = r < 0.06f ? new Color(UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value, 0.35f) : new Color(0, 0, 0, 0);
                screenRt.anchoredPosition = r < 0.08f ? new Vector2(UnityEngine.Random.Range(-14, 14), UnityEngine.Random.Range(-8, 8)) : Vector2.zero;
            }
            if (VirusRunning("eater") && Due("eater", 7f, 12f))
            {
                List<OSFile> user = st.D.files.FindAll(f => !f.trash && !f.dir && !f.sys && f.path.StartsWith("/Kullanıcı"));
                if (user.Count > 0) { OSFile f = user[UnityEngine.Random.Range(0, user.Count)]; st.DeleteForever(f.path); Notify("Bir dosya kayboldu: " + OSState.Name(f.path)); RefreshDesktopIcons(); }
            }
            if (VirusRunning("ransom") && ransomOverlay == null) ShowRansom();
            if (VirusRunning("mover") && Due("mover", 1.5f, 3f))
                foreach (Win w in wins) if (!w.max && w.root != null) w.root.anchoredPosition += new Vector2(UnityEngine.Random.Range(-160, 160), UnityEngine.Random.Range(-100, 100));
            if (VirusRunning("wallpaper") && Due("wallpaper", 5f, 9f))
            {
                st.Set("wall.text", "HACKED");
                st.SetI("wall", UnityEngine.Random.Range(0, Walls.Length));
                RebuildDesktop();
                return;
            }
            if (VirusRunning("bsod") && Due("bsod", 25f, 45f)) { if (virusNext.Count > 0 && Time.unscaledTime - virusClock > 20f) { Bsod("VIRUS_PAYLOAD_TRIGGERED", "Kötü amaçlı yazılım çekirdeği çökertti. Kurtarma > Sistem Geri Yükleme ile temizle."); return; } }
            if (VirusRunning("worm") && Due("worm", 6f, 10f))
            {
                string[] dirs = { "/Kullanıcı/Belgeler", "/Kullanıcı/İndirilenler", "/Kullanıcı/Resimler", "/Kullanıcı/Masaüstü", "/Programlar" };
                string d = dirs[UnityEngine.Random.Range(0, dirs.Length)];
                st.AddFile(d + "/solucan_" + UnityEngine.Random.Range(100, 999) + ".exe", false, "VIRUS:worm");
                if (d.EndsWith("Masaüstü")) RefreshDesktopIcons();
            }
            if (VirusRunning("typer") && Due("typer", 6f, 11f)) Notify(Ghost[UnityEngine.Random.Range(0, Ghost.Length)]);
        }

        void ShowRansom()
        {
            RectTransform r = UIFactory.Full(screenRt, "Ransom");
            ransomOverlay = r.gameObject;
            Fill(r, "Bg", new Color(0.35f, 0f, 0f, 0.96f));
            Text t = T(r, "<b>☠  DOSYALARIN ŞİFRELENDİ  ☠</b>\n\nTüm belgelerin, resimlerin ve oyun kayıtların (şaka) kilitlendi.\nAnahtar için 5.000$ öde. Süre doluyor...\n\n<size=22>İpucu: Ödemek istemiyorsan bilgisayarı yeniden başlat → F8 → Sistem Geri Yükleme.</size>", 34, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.offsetMin = new Vector2(80, 220); t.rectTransform.offsetMax = new Vector2(-80, -80);
            RectTransform b1 = R(r, "Pay", 0.2f, 0.1f, 0.48f, 0.2f);
            Btn(b1, "5.000$ ÖDE (oyun parası)", () =>
            {
                if (GameManager.I != null && GameManager.I.SpendMoney(5000)) { CureType("ransom"); Notify("Fidye ödendi. Dosyalar açıldı... bu sefer."); }
                else Notify("Yeterli paran yok.");
            }, new Color(0.1f, 0.6f, 0.2f), 22, Color.white);
            RectTransform b2 = R(r, "Rb", 0.52f, 0.1f, 0.8f, 0.2f);
            Btn(b2, "Yeniden başlat", Restart, new Color(0.2f, 0.2f, 0.2f), 22, Color.white);
        }

        public void CureType(string type)
        {
            foreach (OSVirus v in st.D.viruses) if (v.type == type) { v.active = false; st.DeleteForever("/WeeKOS/Sistem/" + v.name + ".exe"); }
            st.D.viruses.RemoveAll(v => !v.active);
            if (type == "ransom" && ransomOverlay != null) { Destroy(ransomOverlay); ransomOverlay = null; }
            if (type == "glitch" && glitchOverlay != null) { Destroy(glitchOverlay.gameObject); glitchOverlay = null; screenRt.anchoredPosition = Vector2.zero; }
            if (type == "wallpaper") st.Set("wall.text", "");
            st.Save();
        }

        public void KillVirusProcess(string name) { killedUntilReboot.Add(name); }

        // ------------------------------------------------------------------ BIOS

        class BiosItem { public string key, label, help; public string[] options; public string def; public Func<string> live; public Action act; }
        static readonly string[] BiosTabs = { "Ana", "Ai Tweaker", "Gelişmiş", "Önyükleme", "Güvenlik", "İzleme", "Çıkış" };
        int biosTab, biosSel;
        Dictionary<string, string> biosBackup;
        List<BiosItem>[] biosItems;

        void BuildBiosItems()
        {
            biosItems = new List<BiosItem>[BiosTabs.Length];
            for (int i = 0; i < biosItems.Length; i++) biosItems[i] = new List<BiosItem>();
            var A = biosItems[0];
            A.Add(new BiosItem { label = "Sistem Saati", live = () => Clock(true), help = "Oyun saatiyle senkron." });
            A.Add(new BiosItem { label = "Sistem Tarihi", live = () => DateTime.Now.ToString("dd.MM.yyyy"), help = "Gerçek tarih." });
            A.Add(new BiosItem { label = "BIOS Sürümü", live = () => "WeeK UEFI 2.1.1 (2026)" });
            A.Add(new BiosItem { label = "İşlemci", live = () => "WeeK Q1 Octa @ " + (BiosInt("cpu.mult", 42) / 10f).ToString("0.0") + " GHz" });
            A.Add(new BiosItem { label = "Toplam Bellek", live = () => (st.Bios("xmp", "Kapalı") == "Kapalı" ? "16384 MB DDR5-4800" : "32768 MB DDR5-6400") });
            A.Add(new BiosItem { label = "Depolama", live = () => "WeeK NVMe SSD 1TB  (" + OSState.Bytes(st.UsedBytes) + " dolu)" });
            A.Add(new BiosItem { key = "lang", label = "BIOS Dili", options = new[] { "Türkçe", "English", "Deutsch" }, def = "Türkçe", help = "Sadece görünüm." });
            A.Add(new BiosItem { label = "Anakart", live = () => "WeeK VII-Z790 GAMING · Seri WK" + (1000 + flat * 137) });
            var B = biosItems[1];
            B.Add(new BiosItem { key = "cpu.mult", label = "CPU Çarpanı", options = new[] { "36", "40", "42", "46", "48", "50", "52", "54", "56", "58", "60" }, def = "42", help = "Hız aşırtma. Voltaj yetmezse sistem açılmaz (mavi ekran)." });
            B.Add(new BiosItem { key = "cpu.volt", label = "CPU Çekirdek Voltajı", options = new[] { "Otomatik", "1.30 V", "1.40 V", "1.50 V" }, def = "Otomatik", help = "Yüksek voltaj daha yüksek çarpanı kaldırır ama ısıtır." });
            B.Add(new BiosItem { key = "xmp", label = "XMP Bellek Profili", options = new[] { "Kapalı", "Profil 1", "Profil 2" }, def = "Kapalı", help = "Belleği DDR5-6400'e çıkarır." });
            B.Add(new BiosItem { key = "turbo", label = "Turbo Boost", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            B.Add(new BiosItem { key = "cstate", label = "C-States (enerji tasarrufu)", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            B.Add(new BiosItem { key = "llc", label = "Load-Line Calibration", options = new[] { "Otomatik", "Seviye 1", "Seviye 4", "Seviye 7" }, def = "Otomatik" });
            B.Add(new BiosItem { key = "gpu.oc", label = "GPU Hız Aşırtma", options = new[] { "Kapalı", "+100 MHz", "+200 MHz" }, def = "Kapalı" });
            var C = biosItems[2];
            C.Add(new BiosItem { key = "ht", label = "Hyper-Threading", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            C.Add(new BiosItem { key = "vtx", label = "Sanallaştırma (VT-x)", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            C.Add(new BiosItem { key = "sata", label = "SATA Modu", options = new[] { "AHCI", "RAID", "IDE" }, def = "AHCI", help = "Değiştirirsen WeeKOS açılmaz (INACCESSIBLE_BOOT_DEVICE)." });
            C.Add(new BiosItem { key = "audio", label = "Dahili Ses Kartı", options = new[] { "Açık", "Kapalı" }, def = "Açık", help = "Kapalıysa WeeKOS ses çıkarmaz." });
            C.Add(new BiosItem { key = "lan", label = "Dahili Ağ Kartı", options = new[] { "Açık", "Kapalı" }, def = "Açık", help = "Kapalıysa internet yok." });
            C.Add(new BiosItem { key = "usb.legacy", label = "USB Legacy Desteği", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            C.Add(new BiosItem { key = "igpu", label = "Dahili Grafik", options = new[] { "Otomatik", "Açık", "Kapalı" }, def = "Otomatik" });
            C.Add(new BiosItem { key = "fan", label = "Fan Profili", options = new[] { "Sessiz", "Standart", "Turbo", "Tam Hız" }, def = "Standart" });
            C.Add(new BiosItem { key = "rgb", label = "RGB Aydınlatma", options = new[] { "Kapalı", "Statik", "Nefes", "Gökkuşağı" }, def = "Gökkuşağı" });
            C.Add(new BiosItem { key = "wol", label = "Ağdan Uyandırma (WoL)", options = new[] { "Kapalı", "Açık" }, def = "Kapalı" });
            C.Add(new BiosItem { key = "acpower", label = "Elektrik gelince", options = new[] { "Kapalı kal", "Aç", "Son durum" }, def = "Kapalı kal" });
            var D = biosItems[3];
            D.Add(new BiosItem { key = "boot1", label = "1. Önyükleme Aygıtı", options = new[] { "WeeK SSD", "USB Bellek", "Ağ (PXE)", "DVD Sürücü" }, def = "WeeK SSD", help = "WeeK SSD dışında bir şey seçersen sistem açılmaz." });
            D.Add(new BiosItem { key = "fastboot", label = "Hızlı Önyükleme", options = new[] { "Kapalı", "Açık" }, def = "Kapalı", help = "POST ekranını kısaltır." });
            D.Add(new BiosItem { key = "logo", label = "Açılış Logosu", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            D.Add(new BiosItem { key = "numlock", label = "Açılışta NumLock", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            D.Add(new BiosItem { key = "secure", label = "Secure Boot", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            D.Add(new BiosItem { key = "csm", label = "CSM (eski BIOS uyumluluğu)", options = new[] { "Kapalı", "Açık" }, def = "Kapalı" });
            var E = biosItems[4];
            E.Add(new BiosItem { label = "Yönetici Şifresi", live = () => string.IsNullOrEmpty(st.Bios("pass", "")) ? "Ayarlanmadı" : "Ayarlandı", act = () => Prompt("BIOS Şifresi", "Yeni şifre (boş = kaldır)", "", v => { st.SetBios("pass", v.Trim()); DrawBios(); }), help = "BIOS'a girerken sorulur." });
            E.Add(new BiosItem { key = "tpm", label = "TPM 2.0", options = new[] { "Açık", "Kapalı" }, def = "Açık" });
            E.Add(new BiosItem { key = "intrusion", label = "Kasa Açılma Uyarısı", options = new[] { "Kapalı", "Açık" }, def = "Kapalı" });
            E.Add(new BiosItem { key = "drivelock", label = "Disk Kilidi", options = new[] { "Kapalı", "Açık" }, def = "Kapalı" });
            var F = biosItems[5];
            F.Add(new BiosItem { label = "CPU Sıcaklığı", live = () => CpuTemp().ToString("0") + " °C" });
            F.Add(new BiosItem { label = "Anakart Sıcaklığı", live = () => (CpuTemp() * 0.62f).ToString("0") + " °C" });
            F.Add(new BiosItem { label = "CPU Fanı", live = () => FanRpm() + " RPM" });
            F.Add(new BiosItem { label = "Kasa Fanı", live = () => (FanRpm() * 0.7f).ToString("0") + " RPM" });
            F.Add(new BiosItem { label = "CPU Voltajı", live = () => (st.Bios("cpu.volt", "Otomatik") == "Otomatik" ? 1.18f + Mathf.Sin(Time.unscaledTime) * 0.01f : float.Parse(st.Bios("cpu.volt", "1.30 V").Substring(0, 4), System.Globalization.CultureInfo.InvariantCulture)).ToString("0.000") + " V" });
            F.Add(new BiosItem { label = "+12V", live = () => (12.1f + Mathf.Sin(Time.unscaledTime * 2f) * 0.04f).ToString("0.00") + " V" });
            F.Add(new BiosItem { label = "+5V", live = () => (5.02f + Mathf.Cos(Time.unscaledTime * 1.6f) * 0.02f).ToString("0.00") + " V" });
            var G = biosItems[6];
            G.Add(new BiosItem { label = "Kaydet ve Yeniden Başlat (F10)", act = () => BiosExit(true) });
            G.Add(new BiosItem { label = "Kaydetmeden Çık", act = () => BiosExit(false) });
            G.Add(new BiosItem { label = "Varsayılan Ayarları Yükle (F9)", act = () => { st.ClearBios(); DrawBios(); } });
            G.Add(new BiosItem { label = "Kurtarma Menüsüne Git", act = () => { st.Save(); ShowRecovery(); } });
            G.Add(new BiosItem { label = "Bilgisayarı Kapat", act = Shutdown });
        }

        float CpuTemp()
        {
            int m = BiosInt("cpu.mult", 42);
            string v = st.Bios("cpu.volt", "Otomatik");
            float t = 34f + (m - 36) * 1.1f + (v == "1.50 V" ? 18 : v == "1.40 V" ? 10 : v == "1.30 V" ? 5 : 0);
            string fan = st.Bios("fan", "Standart");
            t -= fan == "Tam Hız" ? 9 : fan == "Turbo" ? 5 : fan == "Sessiz" ? -4 : 0;
            if (VirusRunning("miner")) t += 25;
            return t + Mathf.Sin(Time.unscaledTime * 0.7f) * 1.5f;
        }

        int FanRpm()
        {
            string fan = st.Bios("fan", "Standart");
            int b = fan == "Tam Hız" ? 2600 : fan == "Turbo" ? 1900 : fan == "Sessiz" ? 700 : 1200;
            return b + Mathf.RoundToInt(Mathf.Max(0, CpuTemp() - 50) * 25 + Mathf.Sin(Time.unscaledTime * 3f) * 30);
        }

        RectTransform biosBody;
        Text biosHelp;

        void ShowBios()
        {
            string pass = st.Bios("pass", "");
            if (!string.IsNullOrEmpty(pass) && screen != OSScreen.Bios)
            {
                ClearScreen();
                screen = OSScreen.Message;
                Fill(screenRt, "Bg", new Color(0.05f, 0.08f, 0.2f));
                RectTransform box = R(screenRt, "Box", 0.33f, 0.4f, 0.67f, 0.6f);
                Fill(box, "B", new Color(0.15f, 0.18f, 0.35f), 6);
                T(box, "BIOS şifresini gir", 22, Color.white, TextAnchor.UpperCenter, true).rectTransform.offsetMax = new Vector2(0, -10);
                RectTransform fr = R(box, "F", 0.1f, 0.15f, 0.9f, 0.55f);
                InputField f = Field(fr, "", "", 20, 24); f.contentType = InputField.ContentType.Password;
                f.onEndEdit.AddListener(v => { if (v == pass) OpenBiosUi(); else { f.text = ""; Sfx2(global::ViceCity.Sfx.Fail, 0.5f); } });
                RectTransform ok = R(screenRt, "Ok", 0.42f, 0.32f, 0.58f, 0.38f);
                Btn(ok, "Tamam", () => { if (f.text == pass) OpenBiosUi(); else f.text = ""; }, new Color(1, 1, 1, 0.15f), 20, Color.white);
                return;
            }
            OpenBiosUi();
        }

        void OpenBiosUi()
        {
            ClearScreen();
            screen = OSScreen.Bios;
            biosBackup = st.BiosCopy();
            BuildBiosItems();
            biosTab = 0; biosSel = 0;
            DrawBios();
            screenTick = () =>
            {
                if (Key(KeyCode.RightArrow)) { biosTab = (biosTab + 1) % BiosTabs.Length; biosSel = 0; DrawBios(); }
                if (Key(KeyCode.LeftArrow)) { biosTab = (biosTab + BiosTabs.Length - 1) % BiosTabs.Length; biosSel = 0; DrawBios(); }
                if (Key(KeyCode.DownArrow)) { biosSel = Mathf.Min(biosSel + 1, biosItems[biosTab].Count - 1); DrawBios(); }
                if (Key(KeyCode.UpArrow)) { biosSel = Mathf.Max(biosSel - 1, 0); DrawBios(); }
                if (Key(KeyCode.Return)) ActivateBios(biosItems[biosTab][biosSel]);
                if (Key(KeyCode.F10)) BiosExit(true);
                if (Key(KeyCode.F9)) { st.ClearBios(); DrawBios(); }
                if (biosTab == 5 || biosTab == 0) RefreshBiosLive();
            };
        }

        readonly List<KeyValuePair<Text, BiosItem>> biosLive = new List<KeyValuePair<Text, BiosItem>>();
        float biosLiveAt;
        void RefreshBiosLive()
        {
            if (Time.unscaledTime < biosLiveAt) return;
            biosLiveAt = Time.unscaledTime + 0.5f;
            foreach (var kv in biosLive) if (kv.Key != null) kv.Key.text = kv.Value.live();
        }

        void DrawBios()
        {
            UIFactory.Clear(screenRt);
            biosLive.Clear();
            Color blue = new Color(0.1f, 0.2f, 0.55f), grey = new Color(0.82f, 0.84f, 0.88f), sel = new Color(1f, 0.85f, 0.3f);
            Fill(screenRt, "Bg", new Color(0.04f, 0.07f, 0.18f));
            RectTransform head = R(screenRt, "Head", 0, 1, 1, 1, 0, -70, 0, 0);
            Fill(head, "H", new Color(0.7f, 0.25f, 0.05f));
            T(head, "  WeeK UEFI BIOS Utility  ·  Gelişmiş Mod", 26, Color.white, TextAnchor.MiddleLeft, true);
            T(head, Clock(true) + "   " + DateTime.Now.ToString("dd.MM.yyyy") + "  ", 22, Color.white, TextAnchor.MiddleRight, true);
            RectTransform tabs = R(screenRt, "Tabs", 0, 1, 1, 1, 10, -130, 10, 76);
            HorizontalLayoutGroup hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            for (int i = 0; i < BiosTabs.Length; i++)
            {
                int ti = i;
                Btn(tabs, BiosTabs[i], () => { biosTab = ti; biosSel = 0; DrawBios(); }, i == biosTab ? new Color(0.2f, 0.45f, 0.9f) : new Color(1, 1, 1, 0.06f), 20, Color.white);
            }
            RectTransform listRt = R(screenRt, "List", 0, 0, 0.66f, 1, 14, 70, 8, 140);
            Fill(listRt, "B", new Color(0, 0, 0, 0.3f), 4);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            List<BiosItem> items = biosItems[biosTab];
            for (int i = 0; i < items.Count; i++)
            {
                BiosItem it = items[i]; int ii = i;
                RectTransform r = Row(content, 52);
                Image bg = Fill(r, "Sel", i == biosSel ? new Color(0.2f, 0.4f, 0.85f, 0.6f) : new Color(1, 1, 1, 0.02f), 4);
                Button b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg;
                b.onClick.AddListener(() => { biosSel = ii; Click(); ActivateBios(it); });
                Text l = T(r, "  " + it.label, 21, it.options != null || it.act != null ? Color.white : grey, TextAnchor.MiddleLeft, true);
                string val = it.live != null ? it.live() : it.options != null ? "[" + st.Bios(it.key, it.def) + "]" : "›";
                Text v = T(r, val + "  ", 21, it.options != null ? sel : grey, TextAnchor.MiddleRight, true);
                if (it.live != null) biosLive.Add(new KeyValuePair<Text, BiosItem>(v, it));
            }
            RectTransform side = R(screenRt, "Side", 0.66f, 0, 1, 1, 8, 70, 14, 140);
            Fill(side, "B", new Color(0, 0, 0, 0.3f), 4);
            BiosItem cur = items.Count > 0 ? items[Mathf.Clamp(biosSel, 0, items.Count - 1)] : null;
            string help = cur == null ? "" : "<b>" + cur.label + "</b>\n\n" + (cur.help ?? (cur.options != null ? "Değiştirmek için tıkla / Enter." : ""));
            help += "\n\n────────────\nCPU  " + CpuTemp().ToString("0") + " °C   Fan " + FanRpm() + " RPM\n" + (Unstable ? "<color=#FF6060>Uyarı: hız aşırtma kararsız!</color>" : "<color=#7CFC8A>Sistem kararlı</color>");
            biosHelp = T(side, help, 20, grey, TextAnchor.UpperLeft, true); biosHelp.rectTransform.offsetMin = new Vector2(16, 16); biosHelp.rectTransform.offsetMax = new Vector2(-16, -16);
            RectTransform foot = R(screenRt, "Foot", 0, 0, 1, 0, 0, 0, 0, -62);
            Fill(foot, "F", new Color(0, 0, 0, 0.5f));
            RectTransform fb = R(foot, "Btns", 0, 0, 1, 1, 10, 8, 10, 8);
            HorizontalLayoutGroup fh = fb.gameObject.AddComponent<HorizontalLayoutGroup>(); fh.spacing = 8; fh.childControlWidth = true; fh.childForceExpandWidth = true; fh.childControlHeight = true;
            Btn(fb, "F9 Varsayılanlar", () => { st.ClearBios(); DrawBios(); }, new Color(1, 1, 1, 0.08f), 18, Color.white);
            Btn(fb, "F10 Kaydet & Çık", () => BiosExit(true), new Color(0.2f, 0.6f, 0.3f), 18, Color.white);
            Btn(fb, "ESC Kaydetmeden Çık", () => BiosExit(false), new Color(0.6f, 0.2f, 0.2f), 18, Color.white);
        }

        void ActivateBios(BiosItem it)
        {
            if (it.act != null) { it.act(); return; }
            if (it.options == null) return;
            string cur = st.Bios(it.key, it.def);
            int i = Array.IndexOf(it.options, cur);
            st.SetBios(it.key, it.options[(i + 1) % it.options.Length]);
            DrawBios();
        }

        void BiosExit(bool save)
        {
            if (!save && biosBackup != null) st.BiosRestore(biosBackup);
            st.Save();
            ShowPost();
        }

        // ------------------------------------------------------------------ recovery

        void ShowRecovery() { ShowRecovery(false); }

        void ShowRecovery(bool automatic)
        {
            ClearScreen();
            screen = OSScreen.Recovery;
            Fill(screenRt, "Bg", new Color(0.0f, 0.3f, 0.55f));
            Text h = T(screenRt, automatic ? "<b>Otomatik Onarım</b>\nWeeKOS düzgün başlatılamadı. Bir seçenek belirle." : "<b>Kurtarma Ortamı</b>\nBir seçenek belirle", 34, Color.white);
            h.rectTransform.offsetMin = new Vector2(120, 0); h.rectTransform.offsetMax = new Vector2(-120, -70);
            RectTransform grid = R(screenRt, "Grid", 0.08f, 0.1f, 0.92f, 0.75f);
            GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(500, 130); g.spacing = new Vector2(24, 20); g.childAlignment = TextAnchor.UpperCenter;
            RecBtn(grid, "⟳  Devam et", "Bilgisayarı normal başlat", () => { safeMode = false; ShowPost(); });
            RecBtn(grid, "🛠  Başlangıç Onarımı", "Eksik sistem dosyalarını geri yükler", StartupRepair);
            RecBtn(grid, "⟲  Sistem Geri Yükleme", "Virüsleri ve sistem ayarlarını temizler (dosyalar kalır)", () => Progress("Sistem geri yükleniyor", 5f, () => { CureAll(); st.RestoreSystemFiles(); st.D.bootFails = 0; st.Save(); Done("Sistem geri yüklendi. Virüsler temizlendi."); }));
            RecBtn(grid, "🛡  Güvenli Mod", "Virüsler çalışmadan masaüstünü aç", () => { safeMode = true; ShowBoot(); });
            RecBtn(grid, ">_  Komut İstemi", "sfc, bootrec, chkdsk...", () => { ClearScreen(); screen = OSScreen.Message; winLayer = UIFactory.Full(screenRt, "W"); Fill(winLayer, "Bg", Color.black); Win w = NewWindow("terminal", "Kurtarma Komut İstemi", ">_", Color.green); if (!w.max) ToggleMax(w); BuildTerminal(w, true); });
            RecBtn(grid, "⚠  Bu Bilgisayarı Sıfırla", "WeeKOS'u yeniden kur", ResetChoice);
            RecBtn(grid, "⚙  UEFI/BIOS Ayarları", "BIOS menüsüne git", ShowBios);
            RecBtn(grid, "⏻  Kapat", "Bilgisayarı kapat", Shutdown);
        }

        void RecBtn(RectTransform p, string title, string sub, Action a)
        {
            Button b = Btn(p, "", a, new Color(1, 1, 1, 0.1f), 24, Color.white);
            Text t = UIFactory.ButtonText(b); t.alignment = TextAnchor.MiddleLeft; t.text = "<b>" + title + "</b>\n<size=18>" + sub + "</size>";
            t.rectTransform.offsetMin = new Vector2(26, 0);
        }

        void StartupRepair()
        {
            Progress("Bilgisayarınız onarılıyor", 4f, () =>
            {
                int missing = st.MissingSystem;
                st.RestoreSystemFiles(); st.D.bootFails = 0; st.Save();
                string extra = st.Bios("sata", "AHCI") != "AHCI" || Unstable || st.Bios("boot1", "WeeK SSD") != "WeeK SSD" ? "\n\nSorun BIOS ayarlarında görünüyor (SATA modu, hız aşırtma veya önyükleme sırası). BIOS'tan F9 ile varsayılanları yükle." : "";
                Done((missing > 0 ? missing + " sistem dosyası onarıldı." : "Dosya sorunu bulunamadı.") + extra);
            });
        }

        void ResetChoice()
        {
            ClearScreen();
            screen = OSScreen.Recovery;
            Fill(screenRt, "Bg", new Color(0.0f, 0.3f, 0.55f));
            T(screenRt, "<b>Bu bilgisayarı sıfırla</b>", 34, Color.white).rectTransform.offsetMin = new Vector2(120, 0);
            RectTransform grid = R(screenRt, "Grid", 0.2f, 0.25f, 0.8f, 0.75f);
            GridLayoutGroup g = grid.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(700, 130); g.spacing = new Vector2(20, 20);
            RecBtn(grid, "Dosyalarımı koru", "Uygulamaları ve ayarları kaldırır, kişisel dosyaları korur", () => Progress("WeeKOS sıfırlanıyor", 6f, () => { CureAll(); st.ClearSettings(); st.D.installed.Clear(); st.RestoreSystemFiles(); st.D.setupDone = false; st.D.bootFails = 0; st.Save(); ShowBoot(); }));
            RecBtn(grid, "Her şeyi kaldır", "Tüm dosyalar, ayarlar ve uygulamalar silinir", () => Progress("Her şey kaldırılıyor", 7f, () => { st.D = new OSData(); st.D.created = OSState.Now; st.Seed(); st.ClearSettings(); st.Save(); st.Load(); ShowBoot(); }));
            RecBtn(grid, "← Geri", "", () => ShowRecovery(false));
        }

        void Progress(string title, float seconds, Action done)
        {
            ClearScreen();
            screen = OSScreen.Message;
            Fill(screenRt, "Bg", new Color(0.0f, 0.3f, 0.55f));
            Text t = T(screenRt, title + "\n\n%0", 36, Color.white, TextAnchor.MiddleCenter);
            float start = Time.unscaledTime;
            screenTick = () =>
            {
                float p = Mathf.Clamp01((Time.unscaledTime - start) / seconds);
                t.text = title + "\n\n%" + Mathf.RoundToInt(p * 100) + "\n<size=20>Bilgisayarı kapatma.</size>";
                if (p >= 1f) { screenTick = null; done(); }
            };
        }

        void Done(string text)
        {
            ClearScreen();
            screen = OSScreen.Recovery;
            Fill(screenRt, "Bg", new Color(0.0f, 0.3f, 0.55f));
            Text t = T(screenRt, text, 30, Color.white, TextAnchor.MiddleCenter); t.rectTransform.offsetMin = new Vector2(160, 200); t.rectTransform.offsetMax = new Vector2(-160, -100);
            RectTransform b1 = R(screenRt, "B1", 0.3f, 0.12f, 0.49f, 0.2f); Btn(b1, "Yeniden başlat", () => { safeMode = false; ShowPost(); }, new Color(1, 1, 1, 0.15f), 22, Color.white);
            RectTransform b2 = R(screenRt, "B2", 0.51f, 0.12f, 0.7f, 0.2f); Btn(b2, "Kurtarma menüsü", () => ShowRecovery(false), new Color(1, 1, 1, 0.15f), 22, Color.white);
        }
    }
}
