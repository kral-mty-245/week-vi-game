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
                st.SetI("accent", UsbSystems[k].accent);
                st.Save();
                Sfx2(Sfx.Success, 0.6f, 1.1f);
                ShowPost();
            });
        }
    }
}
