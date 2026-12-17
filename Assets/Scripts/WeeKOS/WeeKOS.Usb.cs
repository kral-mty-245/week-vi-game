using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// 5.0: installing another operating system from the USB stick. Boot menu (F12) → "USB Bellek" now shows an
    /// installer with several systems. Installing one wipes the disk (files, apps, settings, viruses) and from then on
    /// the computer always starts the new system; the boot order goes back to the SSD.
    /// </summary>
    public partial class WeeKOS
    {
        struct OsInfo { public string name, logo, ver; public int accent; public Color bg; }

        static readonly OsInfo[] UsbSystems =
        {
            new OsInfo { name = "WeeKOS 2.1", logo = "<b>WeeK</b>OS", ver = "WeeKOS 2.1  ·  Liquid", accent = 0, bg = Color.black },
            new OsInfo { name = "Pinguin Linux 24", logo = "pinguin<b>linux</b>", ver = "Pinguin Linux 24.04 LTS", accent = 3, bg = new Color(0.17f, 0.05f, 0.12f) },
            new OsInfo { name = "Pencere 11", logo = "<b>Pencere</b> 11", ver = "Pencere 11 Ev Sürümü", accent = 5, bg = new Color(0.02f, 0.06f, 0.16f) },
            new OsInfo { name = "Retro 95", logo = "Retro<b>95</b>", ver = "Retro 95  ·  Nostalji Sürümü", accent = 2, bg = new Color(0f, 0.32f, 0.32f) },
            new OsInfo { name = "NeonOS X", logo = "<b>NEON</b>os", ver = "NeonOS X  ·  Gece Sürümü", accent = 1, bg = new Color(0.08f, 0.0f, 0.12f) },
        };

        /// <summary>The installed system (index into UsbSystems); WeeKOS when nothing else was installed.</summary>
        int InstalledOs { get { int i; return int.TryParse(st.Bios("os.index", "0"), out i) ? Mathf.Clamp(i, 0, UsbSystems.Length - 1) : 0; } }
        public string InstalledOsName => UsbSystems[InstalledOs].name;

        void ShowUsbInstaller()
        {
            ClearScreen();
            screen = OSScreen.Message;
            Fill(screenRt, "Bg", new Color(0.03f, 0.05f, 0.1f));
            RectTransform box = R(screenRt, "Box", 0.2f, 0.12f, 0.8f, 0.9f);
            Fill(box, "B", new Color(0.1f, 0.12f, 0.2f), 8);
            Text h = T(box, "USB Kurulum Medyası\n<size=20>Kurmak istediğin işletim sistemini seç. Şu an kurulu: " + InstalledOsName + "</size>", 30, Color.white, TextAnchor.UpperCenter, true);
            h.rectTransform.offsetMax = new Vector2(0, -18);
            for (int i = 0; i < UsbSystems.Length; i++)
            {
                int k = i;
                OsInfo o = UsbSystems[i];
                RectTransform r = R(box, "Os" + i, 0.08f, 0.7f - i * 0.12f, 0.92f, 0.8f - i * 0.12f);
                string label = o.name + (k == InstalledOs ? "   <size=16>(kurulu)</size>" : "");
                Btn(r, label, () => ConfirmInstall(k), new Color(Accents[o.accent].r, Accents[o.accent].g, Accents[o.accent].b, 0.25f), 24, Color.white);
            }
            RectTransform back = R(box, "Back", 0.08f, 0.04f, 0.92f, 0.12f);
            Btn(back, "Vazgeç (önyükleme menüsü)", ShowBootMenu, new Color(1, 1, 1, 0.1f), 20, Color.white);
        }

        void ConfirmInstall(int k)
        {
            ClearScreen();
            screen = OSScreen.Message;
            Fill(screenRt, "Bg", new Color(0.03f, 0.05f, 0.1f));
            Text t = T(screenRt, "<b>" + UsbSystems[k].name + "</b> kurulacak.\n\nDiskteki her şey silinecek: dosyaların, uygulamaların, ayarların.\nEski sistem (" + InstalledOsName + ") kaldırılacak ve bilgisayar artık hep yeni sistemle açılacak.", 26, Color.white, TextAnchor.MiddleCenter, true);
            t.rectTransform.offsetMin = new Vector2(120, 200); t.rectTransform.offsetMax = new Vector2(-120, -80);
            RectTransform b1 = R(screenRt, "Yes", 0.25f, 0.1f, 0.49f, 0.18f);
            Btn(b1, "Diski sil ve kur", () => InstallOs(k), new Color(0.9f, 0.25f, 0.2f, 0.85f), 22, Color.white);
            RectTransform b2 = R(screenRt, "No", 0.51f, 0.1f, 0.75f, 0.18f);
            Btn(b2, "Geri", ShowUsbInstaller, new Color(1, 1, 1, 0.12f), 22, Color.white);
        }

        void InstallOs(int k)
        {
            Progress(UsbSystems[k].name + " kuruluyor", 7f, () =>
            {
                // a clean disk: nothing of the old system survives
                CureAll();
                st.ClearSettings();
                st.D.installed.Clear();
                st.D.history.Clear();
                st.D.bookmarks.Clear();
                st.D.termHistory.Clear();
                st.Seed();
                st.D.setupDone = false;
                st.D.bootFails = 0;
                st.SetBios("os.index", k.ToString());
                st.SetBios("boot1", "WeeK SSD");          // from now on the disk boots (the new system), not the USB
                st.SetI("accent", UsbSystems[k].accent); skinCache = -1;
                st.Save();
                Sfx2(Sfx.Success, 0.6f, 1.1f);
                ShowPost();
            });
        }
    }
}

namespace ViceCity
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// 7.1: every installed system has its own face: other wallpaper, panel, menu button, window frames, colours and name.
    /// 0 WeeKOS (liquid glass) · 1 Pinguin Linux (top bar + dock at the left) · 2 Pencere 11 (light taskbar, centred icons)
    /// · 3 Retro 95 (grey bevels, "Başlat") · 4 NeonOS (black, neon lines).
    /// </summary>
    public partial class WeeKOS
    {
        int skinCache = -1; float skinAt;
        /// <summary>The look in use (the BIOS and the installer keep the plain one).</summary>
        int Skin
        {
            get
            {
                if (st == null) return 0;
                if (skinCache < 0 || Time.unscaledTime > skinAt) { skinCache = InstalledOs; skinAt = Time.unscaledTime + 0.5f; }
                return skinCache;
            }
        }
        static readonly string[] OsShort = { "WeeKOS", "Pinguin Linux", "Pencere 11", "Retro 95", "NeonOS" };
        static readonly string[] OsTerminal = { "WeeKOS", "bash", "PencereShell", "RETRO-DOS", "neonsh" };
        public string OsName { get { return OsShort[Skin]; } }

        /// <summary>The same programs run on every system, under that system's name.</summary>
        string Named(string s)
        {
            if (Skin == 0 || string.IsNullOrEmpty(s) || screen == OSScreen.Bios || screen == OSScreen.Message || screen == OSScreen.Post) return s;
            return s.Replace("<b>W</b>eeKOS", OsName).Replace("WeeKOS 2.1", UsbSystems[Skin].name).Replace("WeeKOS'a", OsName + " sistemine").Replace("WeeKOS'u", OsName + " sistemini").Replace("WeeKOS", OsName);
        }

        static readonly Color Grey95 = new Color(0.753f, 0.753f, 0.753f), Navy95 = new Color(0f, 0f, 0.5f);

        /// <summary>The raised (or sunken) grey edge of the old days.</summary>
        void Bevel(RectTransform r, bool down = false)
        {
            Color a = down ? new Color(0.35f, 0.35f, 0.35f) : Color.white, b = down ? Color.white : new Color(0.3f, 0.3f, 0.3f);
            for (int i = 0; i < 4; i++)
            {
                Image e = UIFactory.Img(r, "E", UIFactory.White, i < 2 ? a : b); e.raycastTarget = false; RectTransform q = e.rectTransform;
                q.anchorMin = new Vector2(i == 3 ? 1 : 0, i == 0 ? 1 : 0); q.anchorMax = new Vector2(i == 1 ? 0 : 1, i == 2 ? 0 : 1);
                q.offsetMin = new Vector2(i == 3 ? -2 : 0, i == 0 ? -2 : 0); q.offsetMax = new Vector2(i == 1 ? 2 : 0, i == 2 ? 2 : 0);
            }
        }

        // ------------------------------------------------------------------ wallpapers
        bool SkinWallpaper(RectTransform p)
        {
            if (Skin == 0) return false;
            if (safeMode || st.GetB("wall.custom")) return false;
            wallRt = UIFactory.Full(p, "Wall");
            if (Skin == 1)
            {
                UIFactory.Img(wallRt, "Grad", UIFactory.Gradient(new Color(0.55f, 0.16f, 0.32f), new Color(0.16f, 0.03f, 0.14f)), Color.white);
                // an own penguin, built from circles
                Circle(wallRt, 0.5f, 0.52f, 330f, 430f, new Color(0f, 0f, 0f, 0.34f)); Circle(wallRt, 0.5f, 0.49f, 220f, 320f, new Color(1f, 1f, 1f, 0.16f));
                for (int s = -1; s <= 1; s += 2) { Circle(wallRt, 0.5f, 0.65f, 44f, 54f, new Color(1f, 1f, 1f, 0.5f), s * 44f); Circle(wallRt, 0.5f, 0.645f, 18f, 24f, new Color(0f, 0f, 0f, 0.8f), s * 40f); }
                Circle(wallRt, 0.5f, 0.6f, 70f, 34f, new Color(1f, 0.6f, 0.15f, 0.8f));
            }
            else if (Skin == 2)
            {
                UIFactory.Img(wallRt, "Grad", UIFactory.Gradient(new Color(0.72f, 0.87f, 1f), new Color(0.35f, 0.62f, 0.95f)), Color.white);
                // a sunlit window pane with its light on the floor
                RectTransform w = R(wallRt, "Pane", 0.5f, 0.5f, 0.5f, 0.5f, -230, -170, -230, -290);
                for (int i = 0; i < 4; i++) { Image q = Fill(w, "Q", new Color(1f, 1f, 1f, 0.3f + i * 0.09f), 10f); SetA(q.rectTransform, i % 2 * 0.51f, i / 2 * 0.51f, i % 2 * 0.51f + 0.49f, i / 2 * 0.51f + 0.49f); }
                Image beam = UIFactory.Img(wallRt, "Beam", UIFactory.Gradient(new Color(1, 1, 1, 0.35f), new Color(1, 1, 1, 0f)), Color.white); SetA(beam.rectTransform, 0.3f, 0f, 0.7f, 0.34f);
            }
            else if (Skin == 3) UIFactory.Img(wallRt, "Teal", UIFactory.White, new Color(0f, 0.5f, 0.5f));
            else
            {
                UIFactory.Img(wallRt, "Grad", UIFactory.Gradient(new Color(0.03f, 0f, 0.08f), new Color(0.22f, 0f, 0.28f)), Color.white);
                Circle(wallRt, 0.5f, 0.55f, 420f, 420f, new Color(1f, 0.25f, 0.6f, 0.85f));
                for (int i = 0; i < 7; i++) { Image l = UIFactory.Img(wallRt, "Cut", UIFactory.White, new Color(0.1f, 0f, 0.16f)); SetA(l.rectTransform, 0.25f, 0.37f + i * 0.026f, 0.75f, 0.371f + i * 0.026f + 0.012f * (7 - i) / 7f); }
                Image floor = UIFactory.Img(wallRt, "Floor", UIFactory.White, new Color(0.05f, 0f, 0.1f)); SetA(floor.rectTransform, 0, 0, 1, 0.37f);
                for (int i = 0; i < 9; i++) { float y = 0.37f * (1f - Mathf.Pow(i / 8f, 1.8f)); Image l = UIFactory.Img(wallRt, "H", UIFactory.White, new Color(0f, 0.95f, 1f, 0.55f)); RectTransform r = l.rectTransform; r.anchorMin = new Vector2(0, y); r.anchorMax = new Vector2(1, y); r.offsetMin = Vector2.zero; r.offsetMax = new Vector2(0, 2.5f); }
                for (int i = -8; i <= 8; i++) { Image l = UIFactory.Img(wallRt, "V", UIFactory.White, new Color(1f, 0.2f, 0.8f, 0.5f)); RectTransform r = l.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.37f); r.pivot = new Vector2(0.5f, 1f); r.sizeDelta = new Vector2(2.5f, 1500f); r.anchoredPosition = new Vector2(i * 55f, 0f); r.localRotation = Quaternion.Euler(0, 0, i * 9f); }
            }
            foreach (Image i in wallRt.GetComponentsInChildren<Image>()) { i.raycastTarget = false; if (i.name == "Grad" || i.name == "Teal") SetA(i.rectTransform, 0, 0, 1, 1); }
            return true;
        }
        void Circle(RectTransform p, float x, float y, float w, float h, Color c, float dx = 0f)
        {
            Image i = UIFactory.Img(p, "C", UIFactory.Circle, c); RectTransform r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(x, y); r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(dx, 0f);
        }

        // ------------------------------------------------------------------ panels
        /// <summary>The bars of the other systems; false: WeeKOS draws its own.</summary>
        bool SkinPanels()
        {
            if (Skin == 0) return false;
            string[] pinned = st.Get("dock.apps", "browser,files,terminal,settings,store,defender,taskmgr,notepad,calc").Split(',');
            List<AppInfo> apps = new List<AppInfo>(); foreach (string id in pinned) { AppInfo a = App(id); if (a != null && st.Installed(id)) apps.Add(a); }
            if (Skin == 1)
            {
                topBar = R(screenRt, "Top", 0, 1, 1, 1, 0, -44, 0, 0); Fill(topBar, "B", new Color(0.07f, 0.06f, 0.08f, 0.96f));
                Btn(R(topBar, "W", 0, 0, 0, 1, 6, 3, -150, 3), "Etkinlikler", ToggleStart, new Color(1, 1, 1, 0f), 19, Color.white);
                topClock = T(topBar, "", 19, Color.white, TextAnchor.MiddleCenter);
                topStatus = T(topBar, "", 16, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleRight); topStatus.rectTransform.offsetMax = new Vector2(-240, 0);
                Btn(R(topBar, "Leave", 1, 0, 1, 1, -230, 4, 60, 4), "← Masadan kalk", Leave, new Color(1, 1, 1, 0.1f), 15, Color.white);
                Btn(R(topBar, "N", 1, 0, 1, 1, -54, 4, 6, 4), "☰", ToggleNotifications, new Color(1, 1, 1, 0f), 20, Color.white);
                dockRt = R(screenRt, "Dock", 0, 0, 0, 1, 0, 0, -84, 44); Fill(dockRt, "B", new Color(0.08f, 0.05f, 0.09f, 0.82f));
                RectTransform col = UIFactory.Full(dockRt, "Col"); VerticalLayoutGroup v = col.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(10, 10, 12, 10); v.spacing = 10; v.childControlHeight = v.childControlWidth = false; v.childAlignment = TextAnchor.UpperCenter;
                foreach (AppInfo a in apps) Cell(col, a, 64f, 28f);
            }
            else if (Skin == 2)
            {
                topBar = R(screenRt, "Bar", 0, 0, 1, 0, 0, 0, 0, -72); Fill(topBar, "B", Dark ? new Color(0.1f, 0.12f, 0.17f, 0.97f) : new Color(0.93f, 0.96f, 1f, 0.97f));
                dockRt = R(topBar, "Dock", 0.5f, 0, 0.5f, 1, -420, 0, -420, 0);
                HorizontalLayoutGroup h = dockRt.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 10; h.childControlHeight = h.childControlWidth = false; h.childAlignment = TextAnchor.MiddleCenter;
                RectTransform sb = UIFactory.Rect(dockRt, "Start", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); sb.sizeDelta = new Vector2(54, 54);
                Btn(sb, "", ToggleStart, new Color(0.3f, 0.6f, 1f, 0.14f), 20);
                for (int i = 0; i < 4; i++) { Image q = Fill(sb, "Q", new Color(0.1f, 0.5f, 0.95f), 3f); q.raycastTarget = false; SetA(q.rectTransform, 0.2f + i % 2 * 0.32f, 0.2f + i / 2 * 0.32f, 0.48f + i % 2 * 0.32f, 0.48f + i / 2 * 0.32f); }
                foreach (AppInfo a in apps) Cell(dockRt, a, 54f, 24f);
                topClock = T(topBar, "", 18, Fg, TextAnchor.MiddleRight); topClock.rectTransform.offsetMax = new Vector2(-66, 0);
                topStatus = T(topBar, "", 14, Sub, TextAnchor.MiddleRight); topStatus.rectTransform.offsetMax = new Vector2(-140, 0);
                Btn(R(topBar, "N", 1, 0, 1, 1, -58, 10, 8, 10), "☰", ToggleNotifications, new Color(1, 1, 1, 0.06f), 20);
                Btn(R(topBar, "Leave", 0, 0, 0, 1, 14, 14, -190, 14), "← Masadan kalk", Leave, new Color(0.4f, 0.5f, 0.7f, 0.2f), 15);
            }
            else if (Skin == 3)
            {
                topBar = R(screenRt, "Bar", 0, 0, 1, 0, 0, 0, 0, -58); Fill(topBar, "B", Grey95); Bevel(topBar);
                RectTransform sb = R(topBar, "Start", 0, 0, 0, 1, 6, 6, -136, 6); Btn(sb, "<b>▤ Başlat</b>", ToggleStart, Grey95, 20, Color.black); Bevel(sb);
                dockRt = R(topBar, "Dock", 0, 0, 1, 1, 150, 0, 470, 0);
                HorizontalLayoutGroup h = dockRt.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 8; h.childControlHeight = h.childControlWidth = false; h.childAlignment = TextAnchor.MiddleLeft;
                foreach (AppInfo a in apps) Cell(dockRt, a, 42f, 20f);
                RectTransform tray = R(topBar, "Tray", 1, 0, 1, 1, -120, 8, 8, 8); Bevel(tray, true); topClock = T(tray, "", 18, Color.black, TextAnchor.MiddleCenter);
                topStatus = T(topBar, "", 14, Color.black, TextAnchor.MiddleRight); topStatus.rectTransform.offsetMax = new Vector2(-300, 0); topStatus.gameObject.SetActive(false);
                RectTransform lv = R(topBar, "Leave", 1, 0, 1, 1, -290, 8, 130, 8); Btn(lv, "Masadan kalk", Leave, Grey95, 15, Color.black); Bevel(lv);
                RectTransform nb = R(topBar, "N", 1, 0, 1, 1, -340, 8, 296, 8); Btn(nb, "☰", ToggleNotifications, Grey95, 18, Color.black); Bevel(nb);
            }
            else
            {
                topBar = R(screenRt, "Top", 0, 1, 1, 1, 0, -50, 0, 0); Fill(topBar, "B", new Color(0.02f, 0f, 0.05f, 0.92f));
                Image ln = UIFactory.Img(topBar, "L", UIFactory.White, new Color(0f, 0.95f, 1f)); SetA(ln.rectTransform, 0, 0, 1, 0); ln.rectTransform.offsetMax = new Vector2(0, 3);
                Btn(R(topBar, "W", 0, 0, 0, 1, 8, 5, -170, 5), "<color=#FF38C8><b>NEON</b></color><color=#00F0FF>os</color>", ToggleStart, new Color(1, 1, 1, 0f), 24);
                topClock = T(topBar, "", 24, new Color(1f, 0.25f, 0.8f), TextAnchor.MiddleRight); topClock.rectTransform.offsetMax = new Vector2(-70, 0);
                topStatus = T(topBar, "", 16, new Color(0f, 0.95f, 1f), TextAnchor.MiddleRight); topStatus.rectTransform.offsetMax = new Vector2(-170, 0);
                Btn(R(topBar, "N", 1, 0, 1, 1, -60, 5, 8, 5), "☰", ToggleNotifications, new Color(1, 1, 1, 0f), 22);
                Btn(R(topBar, "Leave", 0.5f, 0, 0.5f, 1, -100, 7, -100, 7), "← Masadan kalk", Leave, new Color(1f, 0.2f, 0.8f, 0.2f), 15);
                dockRt = R(screenRt, "Dock", 0.5f, 0, 0.5f, 0, -(apps.Count * 80 + 24) / 2f, 14, -(apps.Count * 80 + 24) / 2f, -102); Fill(dockRt, "B", new Color(0.02f, 0f, 0.05f, 0.9f), 4f).gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.2f, 0.8f);
                RectTransform row = UIFactory.Full(dockRt, "Row"); HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 12; h.childControlHeight = h.childControlWidth = false; h.childAlignment = TextAnchor.MiddleCenter;
                foreach (AppInfo a in apps) Cell(row, a, 66f, 28f);
            }
            TickSecond();
            return true;
        }
        void Cell(RectTransform p, AppInfo a, float s, float g)
        {
            RectTransform c = UIFactory.Rect(p, "App_" + a.id, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); c.sizeDelta = new Vector2(s, s); AppIcon(c, a, () => OpenApp(a.id), g);
        }

        /// <summary>Where the menu opens: by the button of that system.</summary>
        RectTransform StartPlace()
        {
            if (Skin == 2) return R(screenRt, "Start", 0.5f, 0, 0.5f, 0, -330, 84, -330, -850);
            if (Skin == 3) return R(screenRt, "Start", 0, 0, 0, 0, 4, 58, -560, -820);
            if (Skin == 1) return R(screenRt, "Start", 0, 1, 0, 1, 92, -850, -740, 52);
            return R(screenRt, "Start", 0, 1, 0, 1, 14, -820, -640, 70);
        }

        // ------------------------------------------------------------------ windows
        /// <summary>Frame and title bar of the other systems; false: WeeKOS style.</summary>
        bool SkinFrame(Win win, RectTransform root, RectTransform bar, Text title, Action min)
        {
            if (Skin == 0) return false;
            Color c = Skin == 1 ? new Color(0.19f, 0.17f, 0.2f) : Skin == 2 ? (Dark ? new Color(0.13f, 0.15f, 0.2f) : new Color(0.9f, 0.94f, 0.99f)) : Skin == 3 ? Navy95 : new Color(0.03f, 0f, 0.08f);
            Image b = Fill(bar, "Title", c, Skin == 3 ? 0f : 8f); b.raycastTarget = false; b.transform.SetAsFirstSibling();
            if (Skin == 3) { b.rectTransform.offsetMin = new Vector2(5, 6); b.rectTransform.offsetMax = new Vector2(-5, -5); Bevel(root); }
            if (Skin == 4) { Outline o = root.gameObject.AddComponent<Outline>(); Image l = UIFactory.Img(bar, "L", UIFactory.White, new Color(1f, 0.2f, 0.8f)); SetA(l.rectTransform, 0, 0, 1, 0); l.rectTransform.offsetMax = new Vector2(0, 3); }
            title.alignment = Skin == 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft; title.rectTransform.offsetMin = new Vector2(Skin == 1 ? 0 : 18, 0);
            title.text = "<b>" + win.title + "</b>"; title.color = Skin == 2 ? Fg : Skin == 4 ? new Color(0f, 0.95f, 1f) : Color.white;
            string[] sym = { "—", "□", "×" }; Action[] act = { min, () => ToggleMax(win), () => CloseWindow(win) };
            for (int i = 0; i < 3; i++)
            {
                float x = Skin == 3 ? 34f : 50f, w = Skin == 3 ? 30f : 44f; RectTransform r = R(bar, "Wb" + i, 1, 0, 1, 1, -(3 - i) * x - 6, Skin == 3 ? 12 : 6, (3 - i) * x + 6 - w, Skin == 3 ? 11 : 6);
                Color bg = Skin == 3 ? Grey95 : Skin == 1 ? (i == 2 ? new Color(0.9f, 0.35f, 0.15f) : new Color(1, 1, 1, 0.12f)) : Skin == 2 ? (i == 2 ? new Color(0.9f, 0.2f, 0.2f, 0.85f) : new Color(0.5f, 0.6f, 0.8f, 0.18f)) : new Color(1f, 0.2f, 0.8f, 0.2f);
                Btn(r, sym[i], act[i], bg, 18, Skin == 3 ? Color.black : Skin == 2 && i < 2 ? Fg : Color.white); if (Skin == 3) Bevel(r);
            }
            return true;
        }
    }
}
