using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    public partial class MainMenuUI : MonoBehaviour
    {
        public Action<bool> OnStart;
        /// <summary>Starts a new story in the Ortaköy map.</summary>
        public Action OnOrtakoy, OnNomi;
        /// <summary>6.0: starts a new story.</summary>
        public Action OnStoryStart;
        private GameObject playModal;
        private Text confirmTitle, confirmBody, confirmYes; private Action confirmAct;
        private GameObject cityModal;
        private CanvasGroup group;
        private GameObject profileModal;
        private GameObject settingsModal;
        private GameObject creditsModal;
        private GameObject confirmModal;
        private InputField nameInput;
        private Text profileLabel;
        private Text continueLabel;
        private Text saveInfo;
        private Button continueButton;
        private GameObject firstRunBadge;
        private Text fullscreenLabel;
        private Text qualityLabel;
        private Text subtitleLabel;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "MainMenu");
            group = root.gameObject.AddComponent<CanvasGroup>(); menuRoot = root;
            if (Tabela.On) { BuildTabela(root); BuildModals(root); return; }
            Texture2D bgTex = Resources.Load<Texture2D>("menu_bg");
            if (bgTex != null)
            {
                GameObject bgGo = new GameObject("MenuBackground", typeof(RectTransform), typeof(RawImage));
                bgGo.transform.SetParent(root, false);
                RectTransform bgRt = (RectTransform)bgGo.transform;
                bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
                RawImage bgRaw = bgGo.GetComponent<RawImage>(); bgRaw.texture = bgTex; bgRaw.raycastTarget = false;
                bgGo.AddComponent<EnvelopeRawImage>();
            }
            Image shade = UIFactory.Img(root, "Shade", UIFactory.Gradient(new Color(0.01f, 0.015f, 0.03f, 0.94f), new Color(0.01f, 0.015f, 0.03f, 0f), true), Color.white);
            shade.rectTransform.anchorMin = new Vector2(0, 0);
            shade.rectTransform.anchorMax = new Vector2(0.55f, 1);
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = Vector2.zero;
            Image bottom = UIFactory.Img(root, "Bottom", UIFactory.Gradient(new Color(0.01f, 0.01f, 0.02f, 0.95f), new Color(0.01f, 0.01f, 0.02f, 0f)), Color.white);
            bottom.rectTransform.anchorMin = new Vector2(0, 0);
            bottom.rectTransform.anchorMax = new Vector2(1, 0.22f);
            bottom.rectTransform.offsetMin = Vector2.zero;
            bottom.rectTransform.offsetMax = Vector2.zero;

            Image sunset = UIFactory.Img(root, "Sunset", UIFactory.Gradient(new Color(0.55f, 0.12f, 0.55f, 0.55f), new Color(0.9f, 0.2f, 0.5f, 0f)), Color.white);
            sunset.raycastTarget = false;
            SetRect(sunset.rectTransform, new Vector2(0, 0), new Vector2(1, 0.45f), Vector2.zero, Vector2.zero);
            BuildLogo(root);
            BuildMenu(root);
            BuildSidePanel(root);
            BuildBottom(root);
            BuildModals(root);
        }

        void BuildModals(RectTransform root)
        {
            BuildProfileModal(root);
            BuildSettingsModal(root);
            BuildCreditsModal(root);
            BuildConfirmModal(root);
            GameObject lobbyGo = new GameObject("OnlineLobbyHost", typeof(RectTransform));
            lobbyGo.transform.SetParent(root, false);
            RectTransform lr = lobbyGo.GetComponent<RectTransform>();
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            Lobby = lobbyGo.AddComponent<OnlineLobbyUI>();
            Lobby.Build(lobbyGo.transform);
            if (Tabela.On) { Tabela.Keep(lobbyGo); Tabela.Keep(confirmModal); confirmModal.transform.SetAsLastSibling(); }
            group.alpha = 0;
            gameObject.SetActive(false);
        }

        void BuildLogo(Transform root)
        {
            Text logo = UIFactory.Label(root, "Logo", "<color=#00E5FF>WeeK</color> <color=#FF2B80>VII</color>", 92, Color.white, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(logo.rectTransform, new Vector2(0, 1), new Vector2(0.75f, 1), new Vector2(82, -190), new Vector2(0, -65));
            Image line = UIFactory.Img(root, "Line", UIFactory.White, UITheme.Cyan);
            SetRect(line.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(92, -212), new Vector2(420, -210));
        }

        void BuildMenu(Transform root)
        {
            RectTransform menu = UIFactory.Rect(root, "Menu", new Vector2(0, 1), new Vector2(0, 1), new Vector2(82, -800), new Vector2(560, -340));
            float y = 0f;
            Row(menu, "Play", "OYNA", OnPlay, ref y);
            continueButton = Row(menu, "Continue", "DEVAM ET", OnContinue, ref y);
            Row(menu, "Saves", "KAYITLAR", OnSaves, ref y);
            Row(menu, "Online", "ONLINE", OnOnline, ref y);
            y -= 14f;
            Row(menu, "Profile", "PROFİL", OnProfile, ref y);
            Row(menu, "Settings", "AYARLAR", OnSettings, ref y);
            Row(menu, "Credits", "KREDİLER", OnCredits, ref y);
            Row(menu, "Quit", "ÇIKIŞ", OnQuit, ref y);
            continueLabel = UIFactory.ButtonText(continueButton);
        }

        /// <summary>A clean menu row: plain white text; hover/selection fills it white with dark text.</summary>
        Button Row(Transform menu, string name, string label, Action click, ref float y)
        {
            Button b = UIFactory.Button(menu, name, label, click, Color.white, 26);
            Place(b, 440, 52, y);
            y -= 58f;
            Image bg = b.GetComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0f);
            Transform acc = b.transform.Find("Accent");
            if (acc != null) acc.gameObject.SetActive(false);
            Text t = UIFactory.ButtonText(b);
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.offsetMin = new Vector2(22, t.rectTransform.offsetMin.y);
            ColorBlock cb = b.colors; cb.highlightedColor = Color.white; cb.selectedColor = Color.white; cb.normalColor = Color.white; cb.pressedColor = new Color(0.85f, 0.85f, 0.85f); cb.disabledColor = Color.white; b.colors = cb;
            MenuRow r = b.gameObject.AddComponent<MenuRow>(); r.bg = bg; r.text = t; r.button = b;
            return b;
        }

        void Place(Button b, float w, float h, float y)
        {
            RectTransform rt = b.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(0, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        void BuildSidePanel(Transform root)
        {
            RectTransform panel = UIFactory.Panel(root, "SidePanel", new Color(0.02f, 0.03f, 0.05f, 0.72f), 18f);
            panel.anchorMin = new Vector2(1, 0.5f);
            panel.anchorMax = new Vector2(1, 0.5f);
            panel.pivot = new Vector2(1, 0.5f);
            panel.anchoredPosition = new Vector2(-64, 24);
            panel.sizeDelta = new Vector2(430, 290);

            Text header = UIFactory.Label(panel, "Header", "WeeK VII AĞI", 24, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(header.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -62), new Vector2(-24, -22));
            Image line = UIFactory.Img(panel, "Line", UIFactory.White, new Color(1, 1, 1, 0.14f));
            SetRect(line.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -72), new Vector2(-26, -70));

            profileLabel = UIFactory.Label(panel, "Profile", "PROFİL · MİSAFİR", 22, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(profileLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -120), new Vector2(-26, -82));
            saveInfo = UIFactory.Label(panel, "SaveInfo", "KAYIT YOK\nLos Angeles seni bekliyor.", 18, UITheme.Muted, TextAnchor.UpperLeft);
            SetRect(saveInfo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -218), new Vector2(-26, -128));

            firstRunBadge = new GameObject("FirstRun");
            firstRunBadge.transform.SetParent(panel, false);
            RectTransform fr = firstRunBadge.AddComponent<RectTransform>();
            fr.anchorMin = new Vector2(0, 0); fr.anchorMax = new Vector2(1, 0);
            fr.offsetMin = new Vector2(26, 22); fr.offsetMax = new Vector2(-26, 70);
            Text b = UIFactory.Label(firstRunBadge.transform, "Text", "İLK KEZ Mİ?  OYNA  ►  HİKÂYE MODU", 15, UITheme.Amber, TextAnchor.MiddleLeft);
            SetRect(b.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        void BuildBottom(Transform root)
        {
            Text version = UIFactory.Label(root, "Version", GameData.GameTitle + "  ·  v" + GameData.Version, 15, new Color(1, 1, 1, 0.42f), TextAnchor.LowerLeft);
            SetRect(version.rectTransform, new Vector2(0, 0), new Vector2(0.7f, 0), new Vector2(82, 28), new Vector2(0, 62));
        }

        Text resetText; string resetNote;
        void BuildProfileModal(Transform root)
        {
            profileModal = UIFactory.Full(root, "ProfileModal").gameObject;
            UIFactory.Panel(profileModal.transform, "Dim", new Color(0, 0, 0, 0.72f), 0f);
            RectTransform card = UIFactory.Panel(profileModal.transform, "Card", new Color(0.025f, 0.035f, 0.055f, 0.98f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(700, 520);
            Text title = UIFactory.Label(card, "Title", "WeeK VII GİRİŞ", 32, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -90), new Vector2(-42, -40));
            Text sub = UIFactory.Label(card, "Sub", "Bu profil yalnızca bu cihazda saklanır. Gerçek bir çevrimiçi hesap oluşturulmaz.", 17, UITheme.Muted, TextAnchor.UpperLeft);
            SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -132), new Vector2(-42, -94));
            nameInput = UIFactory.Input(card, "Name", "Oyuncu adı (Leo)", GameSettings.ProfileName, 18);
            SetRect(nameInput.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -224), new Vector2(-42, -164));
            Button login = UIFactory.Button(card, "Login", "GİRİŞ YAP", OnLogin, UITheme.Cyan, 26);
            SetRect(login.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(42, 44), new Vector2(-12, 108));
            Button guest = UIFactory.Button(card, "Guest", "MİSAFİR OLARAK DEVAM", OnGuest, UITheme.Muted, 20);
            SetRect(guest.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(12, 44), new Vector2(-42, 108));
            Button resetP = UIFactory.Button(card, "ResetProfile", "↺ KİŞİLİĞİ SIFIRLA (psikopat / saygın → NORMAL)", () => { Justice.ResetProfile(); if (profileLabel != null) profileLabel.text = profileLabel.text; resetNote = "Kişilik sıfırlandı: NORMAL"; if (resetText != null) resetText.text = resetNote; }, UITheme.Amber, 18);
            SetRect(resetP.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(42, 124), new Vector2(-42, 176));
            resetText = UIFactory.Label(card, "ResetNote", "", 15, UITheme.Good, TextAnchor.MiddleLeft);
            SetRect(resetText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -262), new Vector2(-42, -230));
            Text note = UIFactory.Label(card, "Note", "Profil adı diyaloglarda ve kayıt dosyasında görünür.", 14, UITheme.Dim, TextAnchor.MiddleLeft);
            SetRect(note.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(42, 12), new Vector2(-42, 40));
            profileModal.SetActive(false);
        }

        void BuildSettingsModal(Transform root)
        {
            settingsModal = UIFactory.Full(root, "SettingsModal").gameObject;
            UIFactory.Panel(settingsModal.transform, "Dim", new Color(0, 0, 0, 0.78f), 0f);
            RectTransform card = UIFactory.Panel(settingsModal.transform, "Card", new Color(0.025f, 0.035f, 0.055f, 0.99f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(900, 650);
            Text title = UIFactory.Label(card, "Title", "AYARLAR", 34, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -82), new Vector2(-44, -36));

            AddSlider(card, "MASTER SES", 0.45f, GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });
            AddSlider(card, "MÜZİK", 0.25f, GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; if (AudioManager.I != null) AudioManager.I.SetVolumes(); });
            AddSlider(card, "SFX", 0.05f, GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; if (AudioManager.I != null) AudioManager.I.SetVolumes(); });
            AddSlider(card, GInput.Mobile ? "KAMERA HASSASİYETİ" : "FARE HASSASİYETİ", 0.85f, GameSettings.Sensitivity / 4f, v => GameSettings.Sensitivity = v * 4f);

            fullscreenLabel = AddSettingButton(card, GInput.Mobile ? "FPS" : "TAM EKRAN", 0.02f, GInput.Mobile ? (Action)ToggleFps : ToggleFullscreen);
            qualityLabel = AddSettingButton(card, "KALİTE", 0.13f, CycleQuality);
            if (GInput.Linux) controlsLabel = AddSettingButton(card, "KONTROL", 0.35f, () => { settingsModal.SetActive(false); AskControls(true); });
            subtitleLabel = AddSettingButton(card, "ALTYAZILAR", 0.24f, ToggleSubtitles);
            Button gfx = UIFactory.Button(card, "Gfx", "GRAFİK AYARLARI ►", GraphicsMenu.Show, UITheme.Pink, 20);
            SetRect(gfx.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -330 - 0.02f * 400), new Vector2(-44, -280 - 0.02f * 400));
            Button city = UIFactory.Button(card, "City", "ŞEHİR", ToggleCity, UITheme.Amber, 20);
            SetRect(city.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -330 - 0.13f * 400), new Vector2(-44, -280 - 0.13f * 400));
            cityLabel = UIFactory.ButtonText(city);
            if (!GInput.Mobile)
            {
                Button whl = UIFactory.Button(card, "Wheel", "DİREKSİYON ►", WheelSupport.OpenWheel, UITheme.Violet, 20);
                SetRect(whl.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -330 - 0.24f * 400), new Vector2(-44, -280 - 0.24f * 400));
            }
            if (Mods.Supported)
            {
                Button mod = UIFactory.Button(card, "Mods", "MODLAR ►", ModMenu.Show, UITheme.Good, 20);
                SetRect(mod.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -330 - 0.35f * 400), new Vector2(-44, -280 - 0.35f * 400));
            }
            Button look = UIFactory.Button(card, "Look", "YENİ MENÜ TASARIMI ►", () => ViceCityBootstrap.I.RestyleMenu(true), UITheme.Cyan, 20);
            SetRect(look.GetComponent<RectTransform>(), new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -330 - 0.46f * 400), new Vector2(-44, -280 - 0.46f * 400));
            RefreshSettingsLabels();

            Button close = UIFactory.Button(card, "Close", "KAPAT", () => settingsModal.SetActive(false), UITheme.Cyan, 24);
            SetRect(close.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(1, 0), new Vector2(44, 36), new Vector2(-44, 96));
            settingsModal.SetActive(false);
        }

        void AddSlider(Transform card, string label, float y, float value, Action<float> onChange)
        {
            Text l = UIFactory.Label(card, "L" + label, label, 15, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
            SetRect(l.rectTransform, new Vector2(0, 1), new Vector2(0.3f, 1), new Vector2(44, -220 - y * 400), new Vector2(0, -190 - y * 400));
            Slider s = UIFactory.Slider(card, "S" + label, 0, 1, Mathf.Clamp01(value), onChange, UITheme.Cyan);
            SetRect(s.GetComponent<RectTransform>(), new Vector2(0.3f, 1), new Vector2(0.85f, 1), new Vector2(0, -218 - y * 400), new Vector2(0, -192 - y * 400));
        }

        Text cityLabel, controlsLabel; GameObject controlsModal;

        /// <summary>7.2, Linux only (smart boards have no keyboard): play with touch buttons like on Android, or keyboard + mouse.</summary>
        void AskControls(bool fromSettings)
        {
            if (!GInput.Linux || controlsModal != null && controlsModal.activeSelf) return;
            if (controlsModal == null)
            {
                Transform root = settingsModal.transform.parent;
                controlsModal = UIFactory.Full(root, "ControlsModal").gameObject;
                UIFactory.Panel(controlsModal.transform, "Dim", new Color(0, 0, 0, 0.85f), 0f);
                RectTransform card = UIFactory.Panel(controlsModal.transform, "Card", new Color(0.025f, 0.035f, 0.055f, 0.99f), 20f);
                card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f); card.sizeDelta = new Vector2(1000, 520);
                Text title = UIFactory.Label(card, "Title", "NASIL OYNAMAK İSTERSİN?", 36, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
                SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -100), new Vector2(-30, -40));
                Text sub = UIFactory.Label(card, "Sub", "Sonra ana menüde AYARLAR → KONTROL'den değiştirebilirsin.", 19, UITheme.Muted, TextAnchor.UpperCenter);
                SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -140), new Vector2(-30, -106));
                System.Action<float, float, string, string, Color, bool> opt = (x0, x1, head, body, c, touch) =>
                {
                    Button b = UIFactory.Button(card, head, head + "\n\n<size=19><color=#A3A9B9>" + body + "</color></size>", () => { controlsModal.SetActive(false); GInput.SetTouch(touch); RefreshSettingsLabels(); }, c, 34);
                    SetRect(b.GetComponent<RectTransform>(), new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(0, 50), new Vector2(0, 330));
                };
                opt(0.05f, 0.48f, "DOKUNMATİK", "Ekranda Android'deki gibi düğmeler.\nAkıllı tahta için.", UITheme.Pink, true);
                opt(0.52f, 0.95f, "KLAVYE + FARE", "Windows'taki gibi.\nKlavye ve fare takılıysa.", UITheme.Cyan, false);
            }
            controlsModal.transform.SetAsLastSibling(); controlsModal.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        /// <summary>QA (-vcOsk): the login box with the on-screen keyboard, then the controls question.</summary>
        public void QaKeyboard() { ShowProfile(true); UIFactory.Focus(nameInput); }
        /// <summary>QA: opens a page of the new menu by name.</summary>
        public void QaPage(string p)
        {
            ClosePage(); SaveSlotsUI.Hide(); if (Lobby != null) Lobby.Close();
            switch (p) { case "oyna": PagePlay(); break; case "sehir": PageCity(); break; case "promo": PagePromo(); break; case "kredi": PageCredits(); break; case "yenilik": PageNews(); break; case "gunluk": PageDaily(); break; case "ayar": PageSettings(); break; case "ayar2": settingsAt = 0f; PageSettings(); break; case "profil": PageProfile(false); break; case "profil1": PageProfile(true); break; case "foto": PagePhoto(false); break; case "kayit": OnSaves(); break; case "online": OnOnline(); break; case "cikis": AskQuit(); break; }
        }
        public void QaControls() { TouchKeyboard.Close(); profileModal.SetActive(false); AskControls(true); }
        public string QaName { get { return nameInput != null ? nameInput.text : ""; } }

        void AskControlsFirstTime() { if (GInput.Linux && !GInput.ControlsChosen) AskControls(false); }

        /// <summary>4.15: one click between the new curved city and the classic grid (applies when the world is built).</summary>
        void ToggleCity()
        {
            GameSettings.NewCity = !GameSettings.NewCity;
            RefreshSettingsLabels();
            bool built = CityGenerator.I != null && CityGenerator.I.Built;
            if (built && GameManager.I != null) GameManager.I.Notify("Şehir değişikliği oyunu yeniden başlatınca geçerli olur.", UITheme.Amber);
        }

        Text AddSettingButton(Transform card, string label, float y, Action action)
        {
            Button b = UIFactory.Button(card, "Btn" + label, label, action, UITheme.Violet, 20);
            SetRect(b.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0.41f, 1), new Vector2(44, -330 - y * 400), new Vector2(0, -280 - y * 400));
            return UIFactory.ButtonText(b);
        }

        void RefreshSettingsLabels()
        {
            if (fullscreenLabel != null) fullscreenLabel.text = GInput.Mobile ? "FPS · " + Application.targetFrameRate : "TAM EKRAN · " + (GameSettings.Fullscreen ? "AÇIK" : "KAPALI");
            if (qualityLabel != null) qualityLabel.text = "KALİTE · " + GameSettings.QualityLabel;
            if (subtitleLabel != null) subtitleLabel.text = "ALTYAZILAR · " + (GameSettings.Subtitles ? "AÇIK" : "KAPALI");
            if (controlsLabel != null) controlsLabel.text = "KONTROL · " + (GInput.Mobile ? "DOKUNMATİK" : "KLAVYE + FARE");
            if (cityLabel != null) cityLabel.text = "ŞEHİR · " + (GameSettings.NewCity ? "YENİ L.A." : "KLASİK");
        }

        string QualityName(int q)
        {
            string[] names = { "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" };
            return names[Mathf.Clamp(q, 0, 3)];
        }

        void BuildCreditsModal(Transform root)
        {
            creditsModal = UIFactory.Full(root, "CreditsModal").gameObject;
            UIFactory.Panel(creditsModal.transform, "Dim", new Color(0, 0, 0, 0.8f), 0f);
            RectTransform card = UIFactory.Panel(creditsModal.transform, "Card", new Color(0.025f, 0.035f, 0.055f, 0.99f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(800, 560);
            Text title = UIFactory.Label(card, "Title", "WeeK VII", 36, UITheme.Cyan, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -100), new Vector2(-40, -40));
            Text body = UIFactory.Label(card, "Body",
                "Tasarım, kod, prosedürel şehir, karakterler, araçlar ve sinematikler.\n\n" +
                "Unity 6 · C# · URP\n\n" +
                "Müzik ve sesler tamamen prosedürel olarak üretildi.\n\n" +
                "Ortaköy haritası: © OpenStreetMap katkıda bulunanlar (ODbL). Yükseklik: Mapzen / AWS Terrain Tiles. Bu ürün NVIDIA DLSS teknolojisi içerir.\n\n" +
                "Bu oyun bir hayran projesidir. GTA veya Rockstar Games ile bağlantılı değildir.",
                19, UITheme.White, TextAnchor.UpperCenter);
            SetRect(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(80, 130), new Vector2(-80, -120));
            Button close = UIFactory.Button(card, "Close", "KAPAT", () => creditsModal.SetActive(false), UITheme.Cyan, 24);
            SetRect(close.GetComponent<RectTransform>(), new Vector2(0.3f, 0), new Vector2(0.7f, 0), new Vector2(0, 42), new Vector2(0, 102));
            creditsModal.SetActive(false);
        }

        void BuildConfirmModal(Transform root)
        {
            confirmModal = UIFactory.Full(root, "ConfirmModal").gameObject;
            UIFactory.Panel(confirmModal.transform, "Dim", new Color(0, 0, 0, 0.8f), 0f);
            RectTransform card = UIFactory.Panel(confirmModal.transform, "Card", new Color(0.025f, 0.035f, 0.055f, 0.99f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(680, 300);
            Text title = confirmTitle = UIFactory.Label(card, "Title", "EMİN MİSİN?", 28, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -100), new Vector2(-34, -44));
            Text body = confirmBody = UIFactory.Label(card, "Body", "", 18, UITheme.Muted, TextAnchor.MiddleCenter);
            SetRect(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(44, 110), new Vector2(-44, -110));
            Button yes = UIFactory.Button(card, "Yes", "EVET, BAŞLA", () => { confirmModal.SetActive(false); if (confirmAct != null) confirmAct(); }, UITheme.Pink, 24);
            confirmYes = UIFactory.ButtonText(yes);
            SetRect(yes.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(36, 40), new Vector2(-8, 98));
            Button no = UIFactory.Button(card, "No", "VAZGEÇ", () => confirmModal.SetActive(false), UITheme.Muted, 24);
            SetRect(no.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(8, 40), new Vector2(-36, 98));
            confirmModal.SetActive(false);
            BuildPlayModal(root);
            BuildCityModal(root);
            confirmModal.transform.SetAsLastSibling();   // asks over the cards
        }

        void Confirm(string title, string body, string yes, Action act)
        {
            confirmTitle.text = title; confirmBody.text = body; confirmYes.text = yes; confirmAct = act;
            confirmModal.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(confirmYes.transform.parent.gameObject);
        }

        /// <summary>6.0: OYNA asks what to play: the sandbox or the story.</summary>
        void BuildPlayModal(Transform root)
        {
            playModal = UIFactory.Full(root, "PlayModal").gameObject;
            UIFactory.Panel(playModal.transform, "Dim", new Color(0, 0, 0, 0.86f), 0f);
            Text head = UIFactory.Label(playModal.transform, "Head", "NE OYNAMAK İSTERSİN?", 34, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(0, -90));
            Text note = UIFactory.Label(playModal.transform, "Note", "Bir hikâye ve bir sandbox kaydın olur. Yeni oyun aynı türdeki eski oyunun yerine geçer.", 17, UITheme.Muted, TextAnchor.UpperCenter);
            SetRect(note.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -190), new Vector2(0, -152));
            CityCard(playModal.transform, 0.06f, 0.49f, "SANDBOX", "Serbest oyun. Los Angeles ya da Ortaköy'de istediğini yap: işler, yarışlar, soygunlar, gezinti.", UITheme.Cyan, () => { playModal.SetActive(false); OpenCityChoice(); });
            CityCard(playModal.transform, 0.51f, 0.94f, "HİKÂYE MODU", "Kaan ve Nomi. Büyük bir soygun, beklenmedik bir ortaklık, Ortaköy'de yeni bir hayat.", UITheme.Pink, () =>
                Confirm("YENİ HİKÂYE", "Yeni hikâye oluşturmak ister misin?\nŞu anki hikâye kaydın kenara konur.", "EVET", () => { playModal.SetActive(false); if (Lobby != null) Lobby.Close(); Close(); if (OnStoryStart != null) OnStoryStart(); }));
            Button back = UIFactory.Button(playModal.transform, "Back", "VAZGEÇ", () => playModal.SetActive(false), UITheme.Muted, 22);
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-140, 50), new Vector2(140, 110));
            playModal.SetActive(false);
        }

        /// <summary>New story: two big cards, Vice City or Ortaköy.</summary>
        void BuildCityModal(Transform root)
        {
            cityModal = UIFactory.Full(root, "CityModal").gameObject;
            UIFactory.Panel(cityModal.transform, "Dim", new Color(0, 0, 0, 0.86f), 0f);
            Text head = UIFactory.Label(cityModal.transform, "Head", "HANGİ ŞEHİRDE BAŞLAYACAKSIN?", 34, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(0, -90));
            Text note = UIFactory.Label(cityModal.transform, "Note", "Kayıt bu şehre bağlı kalır. Devam Et seni hep seçtiğin şehre götürür.", 17, UITheme.Muted, TextAnchor.UpperCenter);
            SetRect(note.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -190), new Vector2(0, -152));
            bool nomi = NomiCity.Available;
            if (nomi) CityCard(cityModal.transform, 0.68f, 0.96f, "NOMI CITY", "Yepyeni kurgusal şehir. Merkez, Eski Şehir, liman, sahil, lunapark ve havalimanı. NOMI ile oynanır.", UITheme.Pink, () => Confirm("NOMI CITY", "Emin misin? Şu anki sandbox kaydın kenara konur.", "EVET, BAŞLA", () => { cityModal.SetActive(false); if (Lobby != null) Lobby.Close(); Close(); if (OnNomi != null) OnNomi(); }));
            CityCard(cityModal.transform, nomi ? 0.04f : 0.06f, nomi ? 0.32f : 0.49f, "LOS ANGELES", "Neon, sahil ve gökdelenler. Büyük serbest şehir, işler, yarışlar, soygunlar.", UITheme.Cyan, () => Confirm("LOS ANGELES", "Emin misin? Şu anki sandbox kaydın kenara konur.", "EVET, BAŞLA", () => { cityModal.SetActive(false); StartGame(false); }));
            CityCard(cityModal.transform, nomi ? 0.36f : 0.51f, nomi ? 0.64f : 0.94f, "ORTAKÖY", "İstanbul, Beşiktaş. Mecidiye Mahallesi: gerçek sokaklar, cami, köprü, Boğaz ve kapısından girilen dükkânlar.", UITheme.Amber, () => Confirm("ORTAKÖY", "Emin misin? Şu anki sandbox kaydın kenara konur.", "EVET, BAŞLA", () => { cityModal.SetActive(false); if (Lobby != null) Lobby.Close(); Close(); if (OnOrtakoy != null) OnOrtakoy(); }));
            Button back = UIFactory.Button(cityModal.transform, "Back", "VAZGEÇ", () => cityModal.SetActive(false), UITheme.Muted, 22);
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-140, 50), new Vector2(140, 110));
            cityModal.SetActive(false);
        }

        void CityCard(Transform parent, float x0, float x1, string title, string body, Color color, Action pick)
        {
            Button card = UIFactory.Button(parent, "City" + title, "", pick, color, 20);
            SetRect(card.GetComponent<RectTransform>(), new Vector2(x0, 0.24f), new Vector2(x1, 0.76f), Vector2.zero, Vector2.zero);
            Text t = UIFactory.Label(card.transform, "Title", title, 64, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(t.rectTransform, new Vector2(0, 0.45f), new Vector2(1, 0.8f), Vector2.zero, Vector2.zero); t.resizeTextForBestFit = true; t.resizeTextMinSize = 24; t.resizeTextMaxSize = 64;
            Text b = UIFactory.Label(card.transform, "Body", body, 19, UITheme.White, TextAnchor.UpperCenter);
            SetRect(b.rectTransform, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.42f), Vector2.zero, Vector2.zero);
        }

        void OpenCityChoice()
        {
            cityModal.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            group.alpha = 1;
            group.interactable = true;
            group.blocksRaycasts = true;
            if (Tabela.On) { OpenTabela(); return; }
            bool has = SaveSystem.HasSave;
            GameSave save = has ? SaveSystem.Peek(SaveSystem.Latest()) : null;
            if (continueLabel != null) continueLabel.color = has ? UITheme.White : UITheme.Dim;
            if (continueButton != null) continueButton.interactable = has;
            profileLabel.text = "PROFİL · " + (string.IsNullOrEmpty(GameSettings.ProfileName) ? "MİSAFİR" : GameSettings.ProfileName.ToUpperInvariant());
            if (has && save != null)
            {
                string mission = SaveSlotsUI.Title(save);
                saveInfo.text = "SON KAYIT\n<color=#F5F8FF>" + mission + "</color>\n<color=#54657A>" + UIFactory.Money(save.money) + "  ·  Seviye " + save.level + "  ·  " + save.totalMissions + " görev</color>";
            }
            else
            {
                saveInfo.text = "KAYIT YOK\n<color=#A3A9B9>Los Angeles seni bekliyor.</color>";
            }
            if (firstRunBadge != null) firstRunBadge.SetActive(!has);
            if (string.IsNullOrEmpty(GameSettings.ProfileName)) ShowProfile(true); else AskControlsFirstTime();
            if (AudioManager.I != null) AudioManager.I.StartMusic(3, 0.55f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcCityChoice") >= 0) OpenCityChoice();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcPlayChoice") >= 0) OnPlay();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcSlots") >= 0) OnSaves();   // QA
        }

        public void Close()
        {
            group.alpha = 0;
            group.interactable = false;
            group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        void OnPlay() { if (Tabela.On) { PagePlay(); return; } playModal.SetActive(true); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); }
        void OnSaves() { SaveSlotsUI.Show(false, n => { SaveSystem.Slot = n; StartGame(true); }, Open); }
        public void GoOn() { OnContinue(); }
        void OnContinue() { if (SaveSystem.HasSave) { SaveSystem.Slot = SaveSystem.Latest(); StartGame(true); } }
        public OnlineLobbyUI Lobby;
        void OnOnline() { if (Lobby != null) Lobby.Open(); }
        void OnProfile() { ShowProfile(false); }
        void OnSettings() { settingsModal.SetActive(true); RefreshSettingsLabels(); }
        void OnCredits() { creditsModal.SetActive(true); }
        void OnQuit() { Application.Quit(); }

        void StartGame(bool load)
        {
            if (Lobby != null) Lobby.Close();
            Close();
            if (OnStart != null) OnStart(load);
        }

        void ShowProfile(bool firstRun)
        {
            profileModal.SetActive(true);
            nameInput.text = GameSettings.ProfileName;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(nameInput.gameObject);
        }

        void OnLogin()
        {
            string n = nameInput != null ? nameInput.text.Trim() : "";
            if (string.IsNullOrEmpty(n)) n = "Leo";
            if (n.Length > 18) n = n.Substring(0, 18);
            GameSettings.ProfileName = n;
            profileLabel.text = "PROFİL · " + n.ToUpperInvariant();
            profileModal.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            AskControlsFirstTime();
        }

        /// <summary>The invite link created the profile: update the label and drop the first-run login card.</summary>
        public void ProfileSetExternally(string n)
        {
            if (Tabela.On && pageName == "profil") ClosePage();
            if (profileLabel != null) profileLabel.text = "PROFİL · " + n.ToUpperInvariant();
            if (nameInput != null) nameInput.text = n;
            if (profileModal != null) profileModal.SetActive(false);
        }

        void OnGuest()
        {
            if (string.IsNullOrEmpty(GameSettings.ProfileName)) GameSettings.ProfileName = "Leo";
            profileLabel.text = "PROFİL · " + GameSettings.ProfileName.ToUpperInvariant();
            profileModal.SetActive(false);
            AskControlsFirstTime();
        }

        void ToggleFps()
        {
            Application.targetFrameRate = Application.targetFrameRate >= 60 ? 30 : 60;
            RefreshSettingsLabels();
        }

        void ToggleFullscreen()
        {
            GameSettings.Fullscreen = !GameSettings.Fullscreen;
            Screen.fullScreen = GameSettings.Fullscreen;
            RefreshSettingsLabels();
        }

        void CycleQuality()
        {
            GameSettings.CycleQuality();
            RefreshSettingsLabels();
        }

        void ToggleSubtitles()
        {
            GameSettings.Subtitles = !GameSettings.Subtitles;
            RefreshSettingsLabels();
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}

namespace ViceCity
{
    /// <summary>Fills its rect with the RawImage texture without stretching it: the overflow is cropped (like CSS cover).</summary>
    public class EnvelopeRawImage : UnityEngine.MonoBehaviour
    {
        /// <summary>The picture's real aspect (Unity rescales non-power-of-two textures, so the texture size can lie).</summary>
        public static float SourceAspect = 1365f / 768f;
        UnityEngine.UI.RawImage img; UnityEngine.RectTransform rt; float lastAspect = -1f;
        void Awake() { img = GetComponent<UnityEngine.UI.RawImage>(); rt = (UnityEngine.RectTransform)transform; }
        void LateUpdate()
        {
            if (img == null || img.texture == null) return;
            UnityEngine.Rect r = rt.rect;
            if (r.width < 1f || r.height < 1f) return;
            float a = r.width / r.height;
            if (UnityEngine.Mathf.Abs(a - lastAspect) < 0.0005f) return;
            lastAspect = a;
            float t = SourceAspect > 0f ? SourceAspect : img.texture.width / (float)img.texture.height;
            if (a > t) { float h = t / a; img.uvRect = new UnityEngine.Rect(0f, (1f - h) * 0.5f, 1f, h); }
            else { float w = a / t; img.uvRect = new UnityEngine.Rect((1f - w) * 0.5f, 0f, w, 1f); }
        }
    }
}

namespace ViceCity
{
    /// <summary>Main menu row highlight: fades a white fill in on hover/selection and turns the text dark.</summary>
    public class MenuRow : UnityEngine.MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler, UnityEngine.EventSystems.ISelectHandler, UnityEngine.EventSystems.IDeselectHandler
    {
        public UnityEngine.UI.Image bg; public UnityEngine.UI.Text text; public UnityEngine.UI.Button button;
        bool on; float k; float baseX = float.NaN;
        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { on = true; }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { on = false; }
        public void OnSelect(UnityEngine.EventSystems.BaseEventData e) { on = true; }
        public void OnDeselect(UnityEngine.EventSystems.BaseEventData e) { on = false; }
        void OnDisable() { on = false; k = 0f; Apply(); }
        void Update()
        {
            bool live = button == null || button.interactable;
            k = UnityEngine.Mathf.MoveTowards(k, on && live ? 1f : 0f, UnityEngine.Time.unscaledDeltaTime * 8f);
            Apply();
        }
        void Apply()
        {
            if (bg != null) bg.color = new UnityEngine.Color(1f, 1f, 1f, 0.95f * k);
            // the hovered row tips toward the viewer in 3D and slides out a little
            float e = k * k * (3f - 2f * k);
            transform.localRotation = UnityEngine.Quaternion.Euler(0f, -14f * e, 0f);
            transform.localScale = UnityEngine.Vector3.one * (1f + 0.04f * e);
            if (text == null) return;
            if (float.IsNaN(baseX)) baseX = text.rectTransform.anchoredPosition.x;
            text.rectTransform.anchoredPosition = new UnityEngine.Vector2(baseX + 10f * e, text.rectTransform.anchoredPosition.y);
            UnityEngine.Color c = UnityEngine.Color.Lerp(UnityEngine.Color.white, new UnityEngine.Color(0.08f, 0.05f, 0.14f), k);
            if (button != null && !button.interactable) c.a = 0.35f;
            text.color = c;
        }
    }
}
