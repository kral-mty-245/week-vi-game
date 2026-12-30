using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public class PauseUI : MonoBehaviour
    {
        private CanvasGroup group;
        private GameObject settingsPanel;
        private Text stats;
        private Text saveFeedback;
        private Text qualityLabel;
        private Text subtitleLabel;

        // ------------------------------------------------------------------ the new pause screen: tabs (HARİTA · ÖZET · İSTATİSTİK · AYARLAR · OYUN)

        static readonly string[] TabNames = { "HARİTA", "ÖZET", "İSTATİSTİK", "AYARLAR", "OYUN" };
        readonly System.Collections.Generic.List<RectTransform> tabButtons = new System.Collections.Generic.List<RectTransform>();
        readonly System.Collections.Generic.List<GameObject> tabPages = new System.Collections.Generic.List<GameObject>();
        int tab;
        Text headerRight, briefTitle, briefBody, statsGrid, statsVals;
        RawImage pauseMap;
        RectTransform pauseMapPlayer, pauseMapWaypoint;
        static readonly Color Ink = new Color(0.04f, 0.04f, 0.07f, 1f);

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Pause");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image dim = root.gameObject.AddComponent<Image>();
            dim.sprite = UIFactory.Gradient(new Color(0.16f, 0.06f, 0.24f, 0.93f), new Color(0.03f, 0.02f, 0.08f, 0.96f));
            dim.color = Color.white;

            // header: game name on the left, profile / time / cash on the right
            Text title = UIFactory.Label(root, "Title", "WeeK VII", 46, UITheme.White, TextAnchor.LowerLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0.12f, 1), new Vector2(0.6f, 1), new Vector2(0, -150), new Vector2(0, -80));
            headerRight = UIFactory.Label(root, "HeaderRight", "", 22, UITheme.White, TextAnchor.LowerRight);
            SetRect(headerRight.rectTransform, new Vector2(0.5f, 1), new Vector2(0.88f, 1), new Vector2(0, -150), new Vector2(-92, -70));
            headerRight.lineSpacing = 0.95f;
            Image avatar = UIFactory.Img(root, "Avatar", UIFactory.White, new Color(1f, 0.3f, 0.55f));
            SetRect(avatar.rectTransform, new Vector2(0.88f, 1), new Vector2(0.88f, 1), new Vector2(-80, -150), new Vector2(0, -70));
            Text initial = UIFactory.Label(avatar.transform, "Initial", "", 40, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(initial.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            avatarInitial = initial;

            // tab bar
            RectTransform bar = UIFactory.Rect(root, "Tabs", new Vector2(0.12f, 1), new Vector2(0.88f, 1), new Vector2(0, -222), new Vector2(0, -170));
            Button prev = UIFactory.Button(root, "Prev", "◄", () => SelectTab(tab - 1), UITheme.White, 26);
            SetRect(prev.GetComponent<RectTransform>(), new Vector2(0.12f, 1), new Vector2(0.12f, 1), new Vector2(-60, -222), new Vector2(-8, -170));
            Button next = UIFactory.Button(root, "Next", "►", () => SelectTab(tab + 1), UITheme.White, 26);
            SetRect(next.GetComponent<RectTransform>(), new Vector2(0.88f, 1), new Vector2(0.88f, 1), new Vector2(8, -222), new Vector2(60, -170));
            for (int i = 0; i < TabNames.Length; i++)
            {
                int k = i;
                Button b = UIFactory.Button(bar, "Tab" + i, TabNames[i], () => SelectTab(k), UITheme.White, 24);
                RectTransform rt = b.GetComponent<RectTransform>();
                SetRect(rt, new Vector2(i / (float)TabNames.Length, 0), new Vector2((i + 1) / (float)TabNames.Length, 1), new Vector2(3, 0), new Vector2(-3, 0));
                tabButtons.Add(rt);
            }

            // pages
            RectTransform content = UIFactory.Rect(root, "Content", new Vector2(0.12f, 0), new Vector2(0.88f, 1), new Vector2(0, 120), new Vector2(0, -246));
            tabPages.Add(BuildMapPage(content));
            tabPages.Add(BuildBriefPage(content));
            tabPages.Add(BuildStatsPage(content));
            tabPages.Add(BuildSettingsPage(content));
            tabPages.Add(BuildGamePage(content));

            // footer hints
            RectTransform hints = UIFactory.Panel(root, "Hints", new Color(0.02f, 0.02f, 0.05f, 0.8f), 10f);
            SetRect(hints, new Vector2(0.88f, 0), new Vector2(0.88f, 0), new Vector2(-560, 40), new Vector2(0, 84));
            saveFeedback = UIFactory.Label(hints, "Hints", GInput.Mobile ? "Sekmeye dokun  ·  GERİ  ile devam" : "Q / E  Sekme     Enter  Seç     ESC  Devam", 17, UITheme.White, TextAnchor.MiddleCenter);
            SetRect(saveFeedback.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            stats = briefBody;

            BuildSettings(root);
            gameObject.SetActive(false);
        }

        Text avatarInitial;

        GameObject Page(RectTransform content, string name)
        {
            RectTransform p = UIFactory.Panel(content, name, new Color(0.02f, 0.02f, 0.05f, 0.72f), 6f);
            SetRect(p, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return p.gameObject;
        }

        GameObject BuildMapPage(RectTransform content)
        {
            GameObject page = Page(content, "MapPage");
            RectTransform v = UIFactory.Rect(page.transform, "MapView", Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -8));
            pauseMap = v.gameObject.AddComponent<RawImage>();
            pauseMap.color = Color.white;
            v.gameObject.AddComponent<RectMask2D>();
            Button open = v.gameObject.AddComponent<Button>();
            open.onClick.AddListener(() => { Hide(); if (GameManager.I != null) { GameManager.I.ResumeGame(); if (GameManager.I.UI != null && GameManager.I.UI.Map != null) GameManager.I.UI.Map.Open(); } });
            pauseMapWaypoint = MapDot(v, new Color(0.72f, 0.35f, 1f), 18f);
            pauseMapPlayer = MapDot(v, UITheme.Cyan, 18f);
            Text tip = UIFactory.Label(page.transform, "Tip", "Haritaya tıkla: tam ekran harita, hedef koy, rota çiz", 16, UITheme.White, TextAnchor.LowerLeft);
            SetRect(tip.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 18), new Vector2(-24, 48));
            return page;
        }

        static RectTransform MapDot(RectTransform parent, Color c, float size)
        {
            Image i = UIFactory.Img(parent, "Dot", UIFactory.Circle, c);
            i.raycastTarget = false;
            RectTransform r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(size, size);
            return r;
        }

        GameObject BuildBriefPage(RectTransform content)
        {
            GameObject page = Page(content, "BriefPage");
            briefTitle = UIFactory.Label(page.transform, "BriefTitle", "", 34, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(briefTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -96), new Vector2(-40, -36));
            briefBody = UIFactory.Label(page.transform, "BriefBody", "", 21, new Color(0.92f, 0.9f, 1f), TextAnchor.UpperLeft);
            SetRect(briefBody.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(40, 40), new Vector2(-40, -120));
            briefBody.lineSpacing = 1.2f;
            return page;
        }

        GameObject BuildStatsPage(RectTransform content)
        {
            GameObject page = Page(content, "StatsPage");
            statsGrid = UIFactory.Label(page.transform, "Stats", "", 24, UITheme.White, TextAnchor.UpperLeft);
            SetRect(statsGrid.rectTransform, new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(48, 40), new Vector2(0, -40));
            statsVals = UIFactory.Label(page.transform, "Vals", "", 24, new Color(0.75f, 0.9f, 1f), TextAnchor.UpperRight, UITheme.Display);
            SetRect(statsVals.rectTransform, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(0, 40), new Vector2(-48, -40));
            statsVals.lineSpacing = 1.35f;
            statsGrid.lineSpacing = 1.35f;
            return page;
        }

        GameObject BuildSettingsPage(RectTransform content)
        {
            GameObject page = Page(content, "SettingsPage");
            BigButton(page.transform, 0, "SES · KONTROL · ALTYAZI", () => settingsPanel.SetActive(true));
            BigButton(page.transform, 1, "GRAFİK AYARLARI", GraphicsMenu.Show);
            BigButton(page.transform, 2, "TAM EKRAN AÇ / KAPAT", () => { GameSettings.Fullscreen = !GameSettings.Fullscreen; Screen.fullScreen = GameSettings.Fullscreen; });
            if (Mods.Supported) BigButton(page.transform, 3, "MODLAR", ModMenu.Show);
            return page;
        }

        GameObject BuildGamePage(RectTransform content)
        {
            GameObject page = Page(content, "GamePage");
            BigButton(page.transform, 0, "DEVAM ET", () => { Hide(); if (GameManager.I != null) GameManager.I.ResumeGame(); });
            BigButton(page.transform, 1, "OYUNU KAYDET", () => { if (GameManager.I == null) return; bool ok = GameManager.I.SaveGame(true); if (saveFeedback != null) saveFeedback.text = ok ? "KAYIT TAMAMLANDI  ·  " + System.DateTime.Now.ToString("HH:mm") : GameManager.I.SaveNote; });
            BigButton(page.transform, 2, "ANA MENÜYE DÖN", () => { if (GameManager.I != null) GameManager.I.SaveGame(false); Hide(); if (ViceCityBootstrap.I != null) ViceCityBootstrap.I.ReturnToMenu(); });
            BigButton(page.transform, 3, "OYUNDAN ÇIK", Application.Quit);
            return page;
        }

        void BigButton(Transform page, int row, string label, System.Action action)
        {
            Button b = UIFactory.Button(page, "B" + row, label, action, row == 0 ? UITheme.Cyan : UITheme.White, 26);
            SetRect(b.GetComponent<RectTransform>(), new Vector2(0.06f, 1), new Vector2(0.6f, 1), new Vector2(0, -40 - row * 84 - 70), new Vector2(0, -40 - row * 84));
        }

        public void QaTab(int i) { if (i == 99) { settingsPanel.SetActive(true); return; } SelectTab(i); }

        void SelectTab(int i)
        {
            tab = (i + TabNames.Length) % TabNames.Length;
            for (int k = 0; k < tabPages.Count; k++) tabPages[k].SetActive(k == tab);
            for (int k = 0; k < tabButtons.Count; k++)
            {
                Image img = tabButtons[k].GetComponent<Image>();
                Text t = UIFactory.ButtonText(tabButtons[k].GetComponent<Button>());
                bool on = k == tab;
                if (img != null) img.color = on ? Color.white : new Color(0.02f, 0.02f, 0.05f, 0.55f);
                if (t != null) t.color = on ? Ink : Color.white;
            }
            Refresh();
        }

        void Refresh()
        {
            GameManager g = GameManager.I;
            if (g == null) return;
            string name = string.IsNullOrEmpty(g.ProfileName) ? "Leo" : g.ProfileName;
            if (avatarInitial != null) avatarInitial.text = name.Substring(0, 1).ToUpperInvariant();
            string day = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(System.DateTime.Now.DayOfWeek);
            headerRight.text = name + "\n" + char.ToUpper(day[0]) + day.Substring(1) + "  " + (g.DayNight != null ? UIFactory.Clock(g.DayNight.TimeOfDay) : "") + "\n" + UIFactory.Money(g.Money);

            bool ortakoy = OrtakoyMap.PlayerInside;
            if (StoryMode.On)
            {
                briefTitle.text = "KAAN ve NOMI"; briefBody.text = StoryMode.Diary();
            }
            else if (ortakoy)
            {
                briefTitle.text = "ORTAKÖY · İSTANBUL";
                briefBody.text = "Meydanın çevresindeki ışıklı işaretlerde iş var:\n\n•  KUMPİR TESLİMATI  ·  motora bin, siparişleri sıcak götür\n•  TAKSİ  ·  yolcuları Ortaköy sokaklarında taşı\n•  BOĞAZ YARIŞI  ·  sahil yolunda kontrol noktaları\n\nEvin: meydana yakın Sahil Apartmanı, Daire 5.\nHaritaya tıklayıp hedef koyabilirsin, rota sokakları izler.";
            }
            else if (g.Missions != null && g.Missions.CurrentMissionIndex >= 0 && g.Missions.CurrentMissionIndex < GameData.Missions.Count)
            {
                MissionDef m = GameData.Missions[g.Missions.CurrentMissionIndex];
                briefTitle.text = "BÖLÜM " + m.act + "  ·  " + m.title.ToUpperInvariant();
                briefBody.text = m.subtitle + "\n\n" + GameData.Named(m.description) + "\n\nGörev işaretine git ve E'ye bas.";
            }
            else { briefTitle.text = "HİKÂYE TAMAM"; briefBody.text = "Bütün görevleri bitirdin. Şehir senin."; }

            statsGrid.text = "SEVİYE\nNAKİT\nTAMAMLANAN GÖREV\nETKİSİZ HALE GETİRİLEN\nOYUN SÜRESİ\nARANMA\nŞEHİR\n\nTOPLAM İLERLEME"; foreach (Progress.Part pp0 in Progress.Parts(null)) statsGrid.text += "\n" + pp0.name;
            statsVals.text = g.Level + "  (" + g.Xp + " XP)\n" + UIFactory.Money(g.Money) + "\n" + g.TotalMissions + "\n" + g.TotalKills + "\n" +
                Mathf.FloorToInt(g.PlayTime / 3600f) + " sa " + (Mathf.FloorToInt(g.PlayTime / 60f) % 60) + " dk\n" +
                (g.Wanted > 0 ? UIFactory.Stars(g.Wanted) : "—") + "\n" + GameManager.CityName + "\n\n%" + Progress.Percent(null); foreach (Progress.Part pp1 in Progress.Parts(null)) statsVals.text += "\n" + pp1.have + " / " + pp1.all;

            if (pauseMap != null && g.City != null)
            {
                pauseMap.texture = g.City.MapTex;
                Vector2 c = CityGenerator.MapCenterNow; float half = CityGenerator.MapHalfNow;
                Vector3 pp = g.Player != null ? g.Player.transform.position : Vector3.zero;
                Vector2 n = new Vector2(Mathf.InverseLerp(c.x - half, c.x + half, pp.x), Mathf.InverseLerp(c.y - half, c.y + half, pp.z));
                float zoomHalf = 0.16f;
                RectTransform vr = pauseMap.rectTransform;
                float aspect = vr.rect.height > 1f ? vr.rect.width / vr.rect.height : 2f;
                Rect uv = new Rect(n.x - zoomHalf * aspect, n.y - zoomHalf, zoomHalf * 2f * aspect, zoomHalf * 2f);
                pauseMap.uvRect = uv;
                pauseMapPlayer.anchoredPosition = Vector2.zero;
                pauseMapWaypoint.gameObject.SetActive(Waypoint.Has);
                if (Waypoint.Has)
                {
                    Vector3 w = Waypoint.Target;
                    Vector2 wn = new Vector2(Mathf.InverseLerp(c.x - half, c.x + half, w.x), Mathf.InverseLerp(c.y - half, c.y + half, w.z));
                    pauseMapWaypoint.anchoredPosition = new Vector2((wn.x - n.x) / uv.width * vr.rect.width, (wn.y - n.y) / uv.height * vr.rect.height);
                }
            }
        }

        void Update()
        {
            if (group == null || group.alpha < 0.5f) return;
            if (settingsPanel != null && settingsPanel.activeSelf) return;
            if (padPanel != null && padPanel.activeSelf) return;
            if (GInput.GetKeyDown(KeyCode.Q) || GInput.GetKeyDown(KeyCode.LeftArrow)) SelectTab(tab - 1);
            if (GInput.GetKeyDown(KeyCode.E) || GInput.GetKeyDown(KeyCode.RightArrow)) SelectTab(tab + 1);
        }

        void BuildSettings(Transform root)
        {
            settingsPanel = UIFactory.Full(root, "SettingsPanel").gameObject;
            UIFactory.Panel(settingsPanel.transform, "Dim", new Color(0, 0, 0, 0.82f), 0f);
            RectTransform card = UIFactory.Panel(settingsPanel.transform, "Card", new Color(0.02f, 0.03f, 0.05f, 0.99f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(780, 760);
            Text title = UIFactory.Label(card, "Title", "AYARLAR", 30, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -80), new Vector2(-40, -36));

            AddSlider(card, "MASTER SES", -120, GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; });
            AddSlider(card, "MÜZİK", -180, GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; if (AudioManager.I != null) AudioManager.I.SetVolumes(); });
            AddSlider(card, "SFX", -240, GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; if (AudioManager.I != null) AudioManager.I.SetVolumes(); });
            AddSlider(card, "FARE HASSASİYETİ", -300, GameSettings.Sensitivity / 4f, v => GameSettings.Sensitivity = v * 4f);

            qualityLabel = MakeToggle(card, "KALİTE", -378, () =>
            {
                GameSettings.CycleQuality();
                qualityLabel.text = "KALİTE · " + GameSettings.QualityLabel;
            });
            qualityLabel.text = "KALİTE · " + GameSettings.QualityLabel;
            subtitleLabel = MakeToggle(card, "ALTYAZILAR", -438, () =>
            {
                GameSettings.Subtitles = !GameSettings.Subtitles;
                subtitleLabel.text = "ALTYAZILAR · " + (GameSettings.Subtitles ? "AÇIK" : "KAPALI");
            });
            Text notifyLabel = null;
            notifyLabel = MakeToggle(card, "BİLDİRİMLER", -498, () =>
            {
                GameSettings.Notifications = !GameSettings.Notifications;
                notifyLabel.text = "ÜST BİLDİRİMLER · " + (GameSettings.Notifications ? "AÇIK" : "KAPALI");
            });
            notifyLabel.text = "ÜST BİLDİRİMLER · " + (GameSettings.Notifications ? "AÇIK" : "KAPALI");
            Text autoLabel = null;
            autoLabel = MakeToggle(card, "OTOKAYIT", -558, () =>
            {
                GameSettings.AutoSave = !GameSettings.AutoSave;
                autoLabel.text = "OTOMATİK KAYIT · " + (GameSettings.AutoSave ? "AÇIK" : "KAPALI");
            });
            autoLabel.text = "OTOMATİK KAYIT · " + (GameSettings.AutoSave ? "AÇIK" : "KAPALI");
            Button full = UIFactory.Button(card, "Full", "TAM EKRAN", () =>
            {
                GameSettings.Fullscreen = !GameSettings.Fullscreen;
                Screen.fullScreen = GameSettings.Fullscreen;
            }, UITheme.Cyan, 16);
            SetRect(full.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -444), new Vector2(0, -396));
            Button gfx = UIFactory.Button(card, "Gfx", "GRAFİK AYARLARI ►", GraphicsMenu.Show, UITheme.Pink, 16);
            SetRect(gfx.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -384), new Vector2(0, -336));
            Button padBtn = UIFactory.Button(card, "Pad", "KOL AYARLARI ►", () => padPanel.SetActive(true), UITheme.Violet, 16);
            SetRect(padBtn.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -504), new Vector2(0, -456));
            if (!GInput.Mobile)
            {
                Button wheelBtn = UIFactory.Button(card, "Wheel", "DİREKSİYON ►", WheelSupport.OpenWheel, UITheme.Violet, 16);
                SetRect(wheelBtn.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -564), new Vector2(0, -516));
            }
            Button tour = UIFactory.Button(card, "Gezi", "EN UYGUN AYARI BUL ►", () => { settingsPanel.SetActive(false); SpeedTour.Ask(); }, UITheme.Good, 16);
            SetRect(tour.GetComponent<RectTransform>(), new Vector2(0.08f, 1), new Vector2(0.48f, 1), new Vector2(0, -640), new Vector2(0, -592));
            Button bad = UIFactory.Button(card, "Sorun", "SORUN BİLDİR ►", ProblemReport.Open, UITheme.Amber, 16);
            SetRect(bad.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -640), new Vector2(0, -592));
            Button close = UIFactory.Button(card, "Close", "GERİ", () => settingsPanel.SetActive(false), UITheme.Muted, 20);
            SetRect(close.GetComponent<RectTransform>(), new Vector2(0.3f, 0), new Vector2(0.7f, 0), new Vector2(0, 30), new Vector2(0, 86));
            BuildPadSettings(root);
            settingsPanel.SetActive(false);
        }

        GameObject padPanel;

        /// <summary>Controller settings: rumble strength, stick camera speed, menu cursor speed, invert Y, light bar, button style.</summary>
        void BuildPadSettings(Transform root)
        {
            padPanel = UIFactory.Full(root, "PadPanel").gameObject;
            UIFactory.Panel(padPanel.transform, "Dim", new Color(0, 0, 0, 0.82f), 0f);
            RectTransform card = UIFactory.Panel(padPanel.transform, "Card", new Color(0.02f, 0.03f, 0.05f, 0.99f), 20f);
            card.anchorMin = new Vector2(0.5f, 0.5f); card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(780, 640);
            Text title = UIFactory.Label(card, "Title", "KOL AYARLARI  ·  PS · XBOX · SWITCH", 28, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -80), new Vector2(-40, -36));

            AddSlider(card, "TİTREŞİM GÜCÜ", -120, GameSettings.PadVibe, v => { GameSettings.PadVibe = v; GameSettings.Vibration = v > 0.02f; });
            AddSlider(card, "KAMERA HASSASİYETİ", -180, (GameSettings.PadLook - 0.3f) / 2.7f, v => GameSettings.PadLook = 0.3f + v * 2.7f);
            AddSlider(card, "İMLEÇ HIZI", -240, (GameSettings.PadCursor - 0.4f) / 2.1f, v => GameSettings.PadCursor = 0.4f + v * 2.1f);

            Text styleL = null, invL = null, lightL = null;
            styleL = MakeToggle(card, "KOLTUS", -318, () => { PadSupport.Current = (PadSupport.Style)(((int)PadSupport.Current + 1) % 4); styleL.text = "KOL TUŞLARI · " + PadSupport.StyleName(PadSupport.Current); });
            styleL.text = "KOL TUŞLARI · " + PadSupport.StyleName(PadSupport.Current);
            invL = MakeToggle(card, "TERSY", -378, () => { GameSettings.PadInvertY = !GameSettings.PadInvertY; invL.text = "TERS Y EKSENİ · " + (GameSettings.PadInvertY ? "AÇIK" : "KAPALI"); });
            invL.text = "TERS Y EKSENİ · " + (GameSettings.PadInvertY ? "AÇIK" : "KAPALI");
            lightL = MakeToggle(card, "ISIK", -438, () => { GameSettings.PadLightBar = !GameSettings.PadLightBar; lightL.text = "IŞIK ÇUBUĞU (PS) · " + (GameSettings.PadLightBar ? "AÇIK" : "KAPALI"); });
            lightL.text = "IŞIK ÇUBUĞU (PS) · " + (GameSettings.PadLightBar ? "AÇIK" : "KAPALI");

            Button test = UIFactory.Button(card, "Test", "TİTREŞİMİ DENE", () => PadSupport.Rumble(0.7f, 0.7f, 0.35f), UITheme.Pink, 16);
            SetRect(test.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -366), new Vector2(0, -318));
            Button reset = UIFactory.Button(card, "Reset", "VARSAYILANA DÖN", () =>
            {
                GameSettings.PadVibe = 1f; GameSettings.Vibration = true; GameSettings.PadLook = 1f; GameSettings.PadCursor = 1f;
                GameSettings.PadInvertY = false; GameSettings.PadLightBar = true;
                Destroy(padPanel); BuildPadSettings(root); padPanel.SetActive(true);
            }, UITheme.Muted, 16);
            SetRect(reset.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -426), new Vector2(0, -378));

            if (!GInput.Mobile)
            {
                Button keys = UIFactory.Button(card, "Map", "TUŞ HARİTASI ►", () => WheelSupport.OpenMap(PadSupport.Current == PadSupport.Style.Xbox ? 2 : 1), UITheme.Violet, 16);
                SetRect(keys.GetComponent<RectTransform>(), new Vector2(0.56f, 1), new Vector2(0.92f, 1), new Vector2(0, -486), new Vector2(0, -438));
            }
            Text hint = UIFactory.Label(card, "Hint", "Kol bağlı değilken de ayarlanır; ayarlar kaydedilir.", 14, UITheme.Muted, TextAnchor.MiddleLeft);
            SetRect(hint.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -520), new Vector2(-40, -490));
            Button close = UIFactory.Button(card, "Close", "GERİ", () => padPanel.SetActive(false), UITheme.Muted, 20);
            SetRect(close.GetComponent<RectTransform>(), new Vector2(0.3f, 0), new Vector2(0.7f, 0), new Vector2(0, 30), new Vector2(0, 86));
            padPanel.SetActive(false);
        }

        void AddSlider(Transform card, string label, float y, float value, System.Action<float> onChange)
        {
            Text l = UIFactory.Label(card, "L" + label, label, 14, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
            SetRect(l.rectTransform, new Vector2(0, 1), new Vector2(0.35f, 1), new Vector2(40, y - 26), new Vector2(0, y));
            Slider s = UIFactory.Slider(card, "S" + label, 0f, 1f, Mathf.Clamp01(value), onChange, UITheme.Cyan);
            SetRect(s.GetComponent<RectTransform>(), new Vector2(0.36f, 1), new Vector2(0.92f, 1), new Vector2(0, y - 26), new Vector2(0, y));
        }

        Text MakeToggle(Transform card, string label, float y, System.Action action)
        {
            Button b = UIFactory.Button(card, "T" + label, label, action, UITheme.Violet, 16);
            SetRect(b.GetComponent<RectTransform>(), new Vector2(0.04f, 1), new Vector2(0.52f, 1), new Vector2(0, y - 48), new Vector2(0, y));
            return UIFactory.ButtonText(b);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            settingsPanel.SetActive(false);
            saveFeedback.text = GInput.Mobile ? "Sekmeye dokun  ·  GERİ  ile devam" : "Q / E  Sekme     Enter  Seç     ESC  Devam";
            SelectTab(tab);
        }

        public void Hide()
        {
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
