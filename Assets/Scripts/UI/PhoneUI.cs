using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The "bitterSweet" phone: green shell, big clock, a 3x3 grid of app icons on the home screen, a green "+" (open) and a
    /// red back key. Apps: messages, missions, cheats (250+), bank, stocks, careers, camera, map, settings.
    /// </summary>
    public class PhoneUI : MonoBehaviour
    {
        public string LastOpenedApp { get; private set; }
        public string ActiveCareerId { get; private set; }

        class AppDef
        {
            public string id, glyph, label, title;
            public Color color;
            public AppDef(string id, string glyph, string label, string title, Color color) { this.id = id; this.glyph = glyph; this.label = label; this.title = title; this.color = color; }
        }

        private static readonly Color Shell = new Color(0.22f, 0.66f, 0.24f, 1f);
        private static readonly Color ShellDark = new Color(0.03f, 0.05f, 0.04f, 1f);

        private readonly AppDef[] apps =
        {
            new AppDef("messages", "MSJ", "Mesajlar", "MESAJLAR", new Color(0.7f, 0.75f, 0.8f)),
            new AppDef("bank", "$", "Banka", "BANK OF L.A.", new Color(0.35f, 0.9f, 0.5f)),
            new AppDef("stocks", "%", "Borsa", "L.A. BORSA", new Color(0.35f, 0.75f, 1f)),
            new AppDef("careers", "KRY", "Kariyer", "KARİYER MERKEZİ", new Color(1f, 0.7f, 0.25f)),
            new AppDef("social", "♥", "Vibe", "VIBE", new Color(1f, 0.3f, 0.65f)),
            new AppDef("camera", "◉", "Kamera", "KAMERA", new Color(1f, 0.85f, 0.2f)),
            new AppDef("map", "HRT", "Harita", "HARİTA", new Color(0.3f, 0.9f, 0.9f)),
            new AppDef("cheats", "★", "Hileler", "HİLELER", new Color(0.75f, 0.45f, 1f)),
            new AppDef("settings", "AYR", "Ayarlar", "AYARLAR", new Color(0.85f, 0.85f, 0.88f)),
        };

        private CanvasGroup group;
        private RectTransform content;
        private RectTransform homeGrid;
        private GameObject scrollRoot;
        private ScrollRect scroll;
        private Text titleText;
        private Text moneyLabel;
        private Text clock;
        private Text counters;
        private string app = "home";
        private string cheatCat;
        private int selected;
        private readonly List<Image> tileBg = new List<Image>();
        private List<MessageEntry> messages = new List<MessageEntry>();
        private int shiftActionsLeft;
        private CareerDef shiftCareer;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Phone");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.08f);
            dim.raycastTarget = true;

            // the phone rises from the bottom-right corner (Ctrl+O): green shell, black inner body
            RectTransform phone = UIFactory.Panel(root, "PhoneBody", Shell, 46f);
            phone.anchorMin = new Vector2(1, 0); phone.anchorMax = new Vector2(1, 0);
            phone.pivot = new Vector2(1, 0);
            phone.anchoredPosition = new Vector2(-36, -820);
            phone.sizeDelta = new Vector2(450, 800);
            body = phone; shellImg = phone.GetComponent<Image>();
            BuildHand(phone);
            RectTransform inner = UIFactory.Panel(phone, "Inner", ShellDark, 38f);
            SetRect(inner, Vector2.zero, Vector2.one, new Vector2(9, 9), new Vector2(-9, -9));

            innerImg = inner.GetComponent<Image>();
            brand = UIFactory.Label(inner, "Brand", "bitterSweet", 17, new Color(0.55f, 0.85f, 1f), TextAnchor.UpperCenter, UITheme.Display);
            brand.fontStyle = FontStyle.BoldAndItalic;
            SetRect(brand.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -42), new Vector2(0, -16));

            Text battery = UIFactory.Label(inner, "Battery", "▮▮▮▮", 13, UITheme.White, TextAnchor.UpperLeft);
            SetRect(battery.rectTransform, new Vector2(0, 1), new Vector2(0.4f, 1), new Vector2(26, -70), new Vector2(0, -48));
            Text signal = UIFactory.Label(inner, "Signal", "((•))  ▮▮▮", 13, UITheme.White, TextAnchor.UpperRight);
            SetRect(signal.rectTransform, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(-26, -48));
            clock = UIFactory.Label(inner, "Clock", "12:18", 44, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(clock.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -122), new Vector2(0, -56));
            counters = UIFactory.Label(inner, "Counters", "", 15, UITheme.White, TextAnchor.UpperCenter);
            SetRect(counters.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -150), new Vector2(0, -124));
            moneyLabel = UIFactory.Label(inner, "Money", "", 13, UITheme.Good, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(moneyLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -172), new Vector2(0, -150));
            titleText = UIFactory.Label(inner, "Title", "Ana Ekran", 28, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(titleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -212), new Vector2(0, -174));

            BuildStickers(inner);
            screen = UIFactory.Panel(inner, "Screen", new Color(0.03f, 0.2f, 0.07f, 0.98f), 18f);
            SetRect(screen, new Vector2(0.03f, 0.16f), new Vector2(0.97f, 0.725f), Vector2.zero, Vector2.zero);
            glow = UIFactory.Img(screen, "Glow", UIFactory.Gradient(new Color(0.2f, 0.75f, 0.3f, 0.55f), new Color(0f, 0.12f, 0.03f, 0f)), Color.white);
            glow.raycastTarget = false;
            SetRect(glow.rectTransform, new Vector2(0.1f, 0.25f), new Vector2(0.9f, 1f), Vector2.zero, Vector2.zero);

            // home grid
            homeGrid = UIFactory.Rect(screen, "Home", Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
            GridLayoutGroup grid = homeGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(112, 122);
            grid.spacing = new Vector2(16, 12);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.padding = new RectOffset(6, 6, 10, 0);
            for (int i = 0; i < apps.Length; i++) BuildTile(i);

            // app content
            content = UIFactory.ScrollList(screen, "Content", out scroll);
            scrollRoot = scroll.gameObject;
            SetRect(scrollRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));

            // bottom keys: green "+" (open) and red back arrow, like the handset
            RectTransform bar = UIFactory.Panel(inner, "Keys", new Color(0.1f, 0.11f, 0.12f, 1f), 14f);
            SetRect(bar, new Vector2(0.03f, 0.085f), new Vector2(0.97f, 0.155f), Vector2.zero, Vector2.zero);
            Button plus = KeyButton(bar, "+", new Color(0.35f, 1f, 0.4f), OpenSelected, 0f, 0.5f);
            Button back = KeyButton(bar, "◄", new Color(1f, 0.3f, 0.3f), Back, 0.5f, 1f);

            string[] navLabels = { "ANA", "HARİTA", "MESAJ", "KAYDET", "KAPAT" };
            Action[] navActions = { () => SetApp("home"), () => SetApp("map"), () => SetApp("messages"), () => { if (GameManager.I != null) GameManager.I.SaveGame(true); }, Close };
            for (int i = 0; i < navLabels.Length; i++)
            {
                Action act = navActions[i];
                Button nb = UIFactory.Button(inner, "Nav" + i, navLabels[i], () => act(), i == 3 ? UITheme.Good : UITheme.Muted, 12);
                RectTransform rt = nb.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.03f + i * 0.1884f, 0.015f);
                rt.anchorMax = new Vector2(0.03f + (i + 1) * 0.1884f - 0.008f, 0.075f);
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                Text tl = nb.GetComponentInChildren<Text>();
                if (tl != null) { tl.alignment = TextAnchor.MiddleCenter; tl.rectTransform.offsetMin = new Vector2(2, 0); tl.rectTransform.offsetMax = new Vector2(-2, 0); }
            }

            seedMessages();
            gameObject.SetActive(false);
        }

        Button KeyButton(RectTransform parent, string label, Color color, Action onClick, float x0, float x1)
        {
            Button b = UIFactory.Button(parent, "Key" + label, "", onClick, color, 20);
            RectTransform rt = b.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(x0, 0); rt.anchorMax = new Vector2(x1, 1);
            rt.offsetMin = new Vector2(3, 3); rt.offsetMax = new Vector2(-3, -3);
            Text t = b.GetComponentInChildren<Text>();
            t.text = label; t.fontSize = 34; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.rectTransform.offsetMin = Vector2.zero; t.rectTransform.offsetMax = Vector2.zero;
            return b;
        }

        void BuildTile(int i)
        {
            AppDef a = apps[i];
            RectTransform tile = UIFactory.Panel(homeGrid, "Tile_" + a.id, new Color(0.08f, 0.1f, 0.12f, 0.9f), 20f);
            Image bg = tile.GetComponent<Image>();
            tileBg.Add(bg);
            Button b = tile.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            int idx = i;
            b.onClick.AddListener(() => { selected = idx; if (AudioManager.I != null) AudioManager.I.UiClick(); OpenSelected(); });
            Text glyph = UIFactory.Label(tile, "Glyph", a.glyph, a.glyph.Length > 2 ? 30 : 44, a.color, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(glyph.rectTransform, new Vector2(0, 0.3f), Vector2.one, Vector2.zero, Vector2.zero);
            glyph.raycastTarget = false;
            Text cap = UIFactory.Label(tile, "Cap", a.label, 13, UITheme.White, TextAnchor.LowerCenter);
            SetRect(cap.rectTransform, Vector2.zero, new Vector2(1, 0.3f), new Vector2(2, 4), new Vector2(-2, 0));
            cap.raycastTarget = false;
        }

        void HighlightTiles()
        {
            for (int i = 0; i < tileBg.Count; i++)
                tileBg[i].color = i == selected ? (lookFor == 1 ? new Color(0.85f, 0.4f, 0.12f, 0.95f) : new Color(0.18f, 0.55f, 0.22f, 0.95f)) : lookFor == 1 ? new Color(0.13f, 0.08f, 0.2f, 0.92f) : new Color(0.08f, 0.1f, 0.12f, 0.9f);
        }

        void seedMessages()
        {
            messages.Clear();
            messages.Add(new MessageEntry("VEGA", "Hoş geldin Leo. Ocean Avenue'daki kulüpte Marco'yu bul. Bu şehirde ilk kural: kimseye sırtını dönme.", "23:48"));
            messages.Add(new MessageEntry("MARCO", "Kulübün arkasındayım. Gelirken gözünü dört aç; Vega'nın adamları her yerde.", "23:51"));
            messages.Add(new MessageEntry("BANKA", "Hesabına 5.000$ hoş geldin bonusu tanımlandı. Krediler 24 saat içinde onaylanır.", "09:00"));
            messages.Add(new MessageEntry("BORSA", "L.A. endeksi %2,4 yükseldi. Vega Holdings yatırımcıların gözdesi.", "17:20"));
        }

        private RectTransform body;
        // 6.0: the two do not carry the same phone. Kaan: green rubber shell. NOMI: orange and violet, stickers, its own colours.
        Image shellImg, innerImg, glow; Text brand; RectTransform screen; GameObject stickers; int lookFor = -1;
        void BuildStickers(RectTransform inner)
        {
            stickers = new GameObject("Stickers", typeof(RectTransform)); RectTransform r = (RectTransform)stickers.transform; r.SetParent(inner, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            string[] g = { "★", "♥", "♪", "★" }; Color[] c = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.5f), new Color(0.35f, 0.9f, 1f), new Color(0.7f, 0.45f, 1f) }; Vector2[] p = { new Vector2(0.12f, 0.86f), new Vector2(0.88f, 0.855f), new Vector2(0.89f, 0.775f), new Vector2(0.11f, 0.775f) };
            for (int i = 0; i < 4; i++) { Text t = UIFactory.Label(r, "S" + i, g[i], 30 - i % 2 * 6, c[i], TextAnchor.MiddleCenter); t.raycastTarget = false; RectTransform q = t.rectTransform; q.anchorMin = q.anchorMax = p[i]; q.sizeDelta = new Vector2(50, 50); q.anchoredPosition = Vector2.zero; q.localRotation = Quaternion.Euler(0, 0, i * 17f - 22f); }
        }
        bool NomiPhone { get { return CharacterSwitch.ActiveIndex == 1 && !OnlineSession; } }
        void ApplyLook()
        {
            int a = NomiPhone ? 1 : 0; if (a == lookFor || shellImg == null) return; lookFor = a; bool n = a == 1;
            shellImg.color = n ? new Color(1f, 0.48f, 0.14f) : Shell; innerImg.color = n ? new Color(0.07f, 0.04f, 0.12f) : ShellDark;
            brand.text = n ? "nomiPhone" : "bitterSweet"; brand.color = n ? new Color(1f, 0.7f, 0.35f) : new Color(0.55f, 0.85f, 1f);
            screen.GetComponent<Image>().color = n ? new Color(0.16f, 0.07f, 0.28f, 0.98f) : new Color(0.03f, 0.2f, 0.07f, 0.98f); glow.color = n ? new Color(1.6f, 0.55f, 1.7f) : Color.white;
            stickers.SetActive(n); clock.alignment = TextAnchor.UpperCenter; clock.color = n ? new Color(1f, 0.8f, 0.55f) : UITheme.White;
            HighlightTiles();
        }
        private bool slideOpen;
        private float slide;   // 0 hidden .. 1 shown

        public void Open()
        {
            gameObject.SetActive(true);
            ApplyLook();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            slideOpen = true;
            if (GameManager.I != null) GameManager.I.OpenModal("phone");
            cheatCat = null;
            SetApp("home");
        }

        public void Close()
        {
            if (GameManager.I != null) GameManager.I.CloseModal();
            slideOpen = false;   // Update() slides it down and then hides it
        }

        void Back()
        {
            if (app == "cheats" && cheatCat != null) { cheatCat = null; Rebuild(); return; }
            if (app != "home") { SetApp("home"); return; }
            Close();
        }

        void OpenSelected()
        {
            if (app != "home") return;
            string id = apps[Mathf.Clamp(selected, 0, apps.Length - 1)].id;
            if (id == "map")
            {
                Close();
                if (GameManager.I != null && GameManager.I.UI != null && GameManager.I.UI.Map != null) GameManager.I.UI.Map.Open();
                return;
            }
            SetApp(id);
        }

        void Update()
        {
            if (GameManager.I != null && GameManager.I.DayNight != null && clock != null)
                clock.text = UIFactory.Clock(GameManager.I.DayNight.TimeOfDay);
            if (body == null) return;
            slide = Mathf.MoveTowards(slide, slideOpen ? 1f : 0f, Time.unscaledDeltaTime * 3.2f);
            float e = 1f - Mathf.Pow(1f - slide, 3f);
            body.anchoredPosition = new Vector2(-36f, Mathf.Lerp(-840f, 24f, e));
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 4f, e));
            // first person while the phone is out (on foot)
            CameraRig.PhoneView = slideOpen && GameManager.I != null && !GameManager.I.InVehicle;
            if (!slideOpen && slide <= 0f && gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>A hand holding the phone: palm under it, thumb over the left edge, fingers round the right edge.</summary>
        void BuildHand(RectTransform phone)
        {
            Color skin = new Color(0.78f, 0.56f, 0.42f), shade = new Color(0.66f, 0.45f, 0.33f);
            RectTransform palm = UIFactory.Panel(phone, "Palm", skin, 110f);
            palm.anchorMin = palm.anchorMax = new Vector2(0.5f, 0f); palm.pivot = new Vector2(0.5f, 1f);
            palm.sizeDelta = new Vector2(520, 560); palm.anchoredPosition = new Vector2(40, 170);
            palm.SetAsFirstSibling();
            for (int i = 0; i < 4; i++)
            {
                RectTransform f = UIFactory.Panel(phone, "Finger" + i, i % 2 == 0 ? skin : shade, 34f);
                f.anchorMin = f.anchorMax = new Vector2(1f, 0f); f.pivot = new Vector2(0.5f, 0.5f);
                f.sizeDelta = new Vector2(92, 64); f.anchoredPosition = new Vector2(8, 470 - i * 82);
            }
            RectTransform thumb = UIFactory.Panel(phone, "Thumb", skin, 46f);
            thumb.anchorMin = thumb.anchorMax = new Vector2(0f, 0f); thumb.pivot = new Vector2(0.5f, 0f);
            thumb.sizeDelta = new Vector2(96, 300); thumb.anchoredPosition = new Vector2(10, -120);
            thumb.localRotation = Quaternion.Euler(0, 0, -24f);
            foreach (Image im in new[] { palm.GetComponent<Image>(), thumb.GetComponent<Image>() }) if (im != null) im.raycastTarget = false;
        }

        /// <summary>QA helper: opens the phone straight on an app.</summary>
        public void QaOpen(string appId)
        {
            Open();
            SetApp(appId);
        }

        public void OpenCareerShift(string careerId)
        {
            Open();
            SetApp("careers");
            if (GameManager.I != null && GameManager.I.Careers != null && GameManager.I.Careers.CanWork(careerId))
            {
                StartShift(GameData.Career(careerId));
            }
        }

        void SetApp(string id)
        {
            // in an online session there are no cheats; on the owner's own accounts the tile opens the panel instead
            if (id == "cheats" && OnlineSession && AdminAccess.IsMe) { Close(); AdminPanel.Ensure().Open(); return; }
            if (id == "cheats" && Cheats.Blocked) { if (GameManager.I != null) GameManager.I.Notify(Cheats.BlockedWhy, UITheme.Muted); id = "home"; }
            app = id;
            if (id != "home") LastOpenedApp = id;
            if (id != "cheats") cheatCat = null;
            string title = "Ana Ekran";
            for (int i = 0; i < apps.Length; i++) if (apps[i].id == id) title = apps[i].title;
            titleText.text = title;
            Rebuild();
        }

        void Rebuild()
        {
            UIFactory.Clear(content);
            bool home = app == "home";
            homeGrid.gameObject.SetActive(home);
            scrollRoot.SetActive(!home);
            if (home) HighlightTiles();
            int unread = 0;
            for (int i = 0; i < messages.Count; i++) if (!messages[i].read) unread++;
            if (counters != null) counters.text = "<color=#FFD54A>" + unread + " ✉</color>     <color=#58B8FF>" + (GameManager.I != null && GameManager.I.Missions != null && GameManager.I.Missions.Active ? 1 : 0) + " ●</color>";
            if (GameManager.I != null)
            {
                moneyLabel.text = "NAKİT  " + UIFactory.Money(GameManager.I.Money);
                if (GameManager.I.Economy != null)
                    moneyLabel.text += "    <color=#54657A>BANKA " + UIFactory.Money(GameManager.I.Economy.BankBalance) + "</color>";
            }
            if (home) return;
            if (app == "messages") BuildMessages();
            else if (app == "missions") BuildMissions();
            else if (app == "cheats") BuildCheats();
            else if (app == "stocks") BuildStocks();
            else if (app == "bank") BuildBank();
            else if (app == "careers") BuildCareers();
            else if (app == "camera") BuildCamera();
            else if (app == "social") BuildSocial();
            else BuildSettings();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        // ------------------------------------------------------------------ Vibe (social feed)

        void BuildSocial()
        {
            Color pc = Justice.ProfileColor;
            AddInfo("<b>" + CharacterSwitch.ActiveName + "</b>   <color=#" + ColorUtility.ToHtmlStringRGB(pc) + ">" + Justice.ProfileName + "</color>\n<color=#8A97AB>" + SocialFeed.Followers.ToString("N0") + " takipçi</color>");
            AddAction("↺ KİŞİLİĞİ SIFIRLA (NORMAL'e dön)", () => { Justice.ResetProfile(CharacterSwitch.ActiveIndex); if (GameManager.I != null) GameManager.I.Notify(CharacterSwitch.ActiveName + " profili sıfırlandı: " + Justice.ProfileName, Justice.ProfileColor); Rebuild(); }, UITheme.Amber);
            if (SocialFeed.Posts.Count == 0) { AddInfo("Akış henüz boş. Şehirde biraz dolaş."); return; }
            for (int i = 0; i < SocialFeed.Posts.Count; i++)
            {
                SocialFeed.Post p = SocialFeed.Posts[i];
                AddInfo("<color=" + (p.aboutYou ? "#FF4DA6" : "#58B8FF") + ">" + p.author + "</color>  <color=#54657A>" + p.time + "</color>\n" + p.text + "\n<color=#FF4DA6>♥</color> <color=#8A97AB>" + p.likes + "</color>");
            }
        }

        // ------------------------------------------------------------------ missions

        void BuildMissions()
        {
            MissionSystem ms = GameManager.I != null ? GameManager.I.Missions : null;
            if (ms == null) { AddInfo("Görevler şu anda yok."); return; }
            int cur = ms.CurrentMissionIndex;
            if (ms.Active && ms.CurrentMission != null)
            {
                MissionDef m = ms.CurrentMission;
                string obj = ms.CurrentObjective != null ? ms.CurrentObjective.text : "";
                AddInfo("<color=#FF2B80>AKTİF GÖREV</color>\n<b>" + m.title + "</b>\n" + m.subtitle + "\n\n<color=#00E5FF>Hedef:</color> " + obj + "\nAdım " + (ms.CurrentObjectiveIndex + 1) + " / " + m.objectives.Count);
                AddAction("HEDEFE IŞINLAN", () => { if (ms.HasObjectiveMarker) { Close(); Cheats.TeleportTo(ms.ObjectiveMarker + new Vector3(0f, 0f, -4f)); } }, UITheme.Pink);
            }
            else if (cur < GameData.Missions.Count)
            {
                MissionDef m = GameData.Missions[cur];
                AddInfo("<color=#00E5FF>SIRADAKİ GÖREV</color>\n<b>" + m.title + "</b>\n" + m.subtitle + "\n\n" + m.description + "\nÖdül: " + UIFactory.Money(m.rewardMoney) + "  ·  " + m.rewardXp + " XP\nSarı/mavi işaretli noktada E'ye bas.");
                AddAction("GÖREV NOKTASINA IŞINLAN", () => { if (ms.HasStartMarker) { Close(); Cheats.TeleportTo(ms.StartMarker + new Vector3(0f, 0f, -4f)); } }, UITheme.Cyan);
            }
            else AddInfo("Tüm görevler tamamlandı.");
            for (int i = 0; i < GameData.Missions.Count; i++)
            {
                MissionDef m = GameData.Missions[i];
                string tag = i < cur ? "<color=#4EE38E>[TAMAM]</color>" : (i == cur ? "<color=#FFBB40>[" + (ms.Active ? "AKTİF" : "SIRADA") + "]</color>" : "<color=#54657A>[KİLİTLİ]</color>");
                AddInfo(tag + "  Bölüm " + m.act + " · <b>" + m.title + "</b>\n<color=#8A97AB>" + m.subtitle + "  ·  " + UIFactory.Money(m.rewardMoney) + "</color>");
            }
        }

        // ------------------------------------------------------------------ cheats

        void BuildCheats()
        {
            List<Cheats.Cheat> all = Cheats.All;
            if (cheatCat == null)
            {
                AddInfo("<color=#B97BFF>" + all.Count + " hile</color> hazır. Bir kategori seç. Hileler oyunu kolaylaştırır; sorumluluk sende.");
                for (int c = 0; c < Cheats.Categories.Length; c++)
                {
                    string cat = Cheats.Categories[c];
                    int n = 0;
                    for (int i = 0; i < all.Count; i++) if (all[i].cat == cat) n++;
                    AddAction(cat + "   <color=#54657A>" + n + "</color>", () => { cheatCat = cat; Rebuild(); }, UITheme.Violet);
                }
                return;
            }
            AddInfo("<color=#B97BFF>" + cheatCat + "</color>   (geri tuşu: kategoriler)");
            for (int i = 0; i < all.Count; i++)
            {
                Cheats.Cheat ch = all[i];
                if (ch.cat != cheatCat) continue;
                bool toggle = ch.state != null;
                string label = ch.name + (toggle ? "   " + (ch.state() ? "<color=#4EE38E>AÇIK</color>" : "<color=#FF4A5C>KAPALI</color>") : "");
                Button b = AddActionReturn(label, () =>
                {
                    Cheats.Run(ch);
                    if (toggle) Rebuild();
                }, toggle ? UITheme.Amber : UITheme.Violet);
            }
        }

        // ------------------------------------------------------------------ other apps

        /// <summary>Opens the cheat screen directly (Ctrl+M+B on PC).</summary>
        public void OpenCheats()
        {
            if (!gameObject.activeSelf || !slideOpen) Open();
            SetApp("cheats");
        }

        string mimbusReply = "...";
        static bool OnlineSession { get { return GameManager.I != null && GameManager.I.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession; } }

        void SendMimbus(string code)
        {
            code = (code ?? "").Trim();
            if (code.Length == 0) return;
            mimbusReply = "Artık hileler ana menüde evlat! bana artık yazmayacaksın :(";
            Rebuild();
        }

        void BuildMessages()
        {
            if (StoryMode.On)
            {
                AddInfo(StoryMode.Diary());
                foreach (string[] m in StoryMode.PhoneLines()) AddInfo("<color=#00E5FF>" + m[0] + "</color>\n" + m[1]);
                return;
            }
            // MIMBUS: a mysterious contact. The cheats used to be behind him (7777); now they have their own tile
            {
                RectTransform row = UIFactory.Panel(content, "Mimbus", new Color(0.09f, 0.05f, 0.14f, 0.97f), 12f);
                LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 150; le.minHeight = 150;
                Text from = UIFactory.Label(row, "From", "MIMBUS", 17, new Color(0.75f, 0.5f, 1f), TextAnchor.UpperLeft, UITheme.Display);
                SetRect(from.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(18, -34), new Vector2(0, -12));
                Text body = UIFactory.Label(row, "Body", mimbusReply, 15, UITheme.White, TextAnchor.UpperLeft);
                SetRect(body.rectTransform, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(18, 0), new Vector2(-18, -40));
                InputField f = UIFactory.Input(row, "Code", "Mesaj yaz...", "", 8);
                f.contentType = InputField.ContentType.IntegerNumber;
                f.textComponent.fontSize = 18; ((Text)f.placeholder).fontSize = 18;
                SetRect(f.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0.68f, 0.42f), new Vector2(12, 10), new Vector2(-4, 0));
                Button send = UIFactory.Button(row, "Send", "GÖNDER", () => SendMimbus(f.text), UITheme.Violet, 14);
                SetRect(send.GetComponent<RectTransform>(), new Vector2(0.7f, 0), new Vector2(1, 0.42f), new Vector2(0, 10), new Vector2(-12, 0));
                f.onEndEdit.AddListener(t => { if (!GInput.Mobile && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter))) SendMimbus(t); });
            }
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                MessageEntry m = messages[i];
                RectTransform row = UIFactory.Panel(content, "Msg", new Color(0.06f, 0.08f, 0.115f, 0.95f), 12f);
                LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 118; le.minHeight = 118;
                Text from = UIFactory.Label(row, "From", m.from, 17, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
                SetRect(from.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(18, -34), new Vector2(0, -12));
                Text time = UIFactory.Label(row, "Time", m.read ? m.time : "YENİ · " + m.time, 12, UITheme.Muted, TextAnchor.UpperRight);
                SetRect(time.rectTransform, new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(-18, -12));
                Text body = UIFactory.Label(row, "Body", m.body, 15, UITheme.White, TextAnchor.UpperLeft);
                SetRect(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 10), new Vector2(-18, -40));
                body.lineSpacing = 1.08f;
            }
        }

        void BuildStocks()
        {
            if (GameManager.I == null || GameManager.I.Economy == null) { AddInfo("Borsa şu anda kapalı."); return; }
            AddInfo("Fiyatlar her 30 saniyede güncellenir. Al/Sat işlemleri anında gerçekleşir.");
            for (int i = 0; i < GameData.Stocks.Count; i++)
            {
                StockDef s = GameData.Stocks[i];
                float price = GameManager.I.Economy.StockPrice(s.id);
                int owned = GameManager.I.Economy.SharesOf(s.id);
                RectTransform row = UIFactory.Panel(content, "Stock", new Color(0.06f, 0.08f, 0.115f, 0.95f), 12f);
                LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 82; le.minHeight = 82;
                Text name = UIFactory.Label(row, "Name", s.name, 16, s.color, TextAnchor.UpperLeft, UITheme.Display);
                SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(0.65f, 1), new Vector2(16, -36), new Vector2(0, -10));
                Text priceText = UIFactory.Label(row, "Price", UIFactory.Money(price) + "   <color=#54657A>" + owned + " pay</color>", 15, UITheme.White, TextAnchor.MiddleRight);
                SetRect(priceText.rectTransform, new Vector2(0.45f, 1), new Vector2(1, 1), new Vector2(0, -40), new Vector2(-16, -8));
                string sid = s.id;
                Button buy = UIFactory.Button(row, "Buy", "AL 10", () => { if (GameManager.I.Economy.BuyStock(sid, 10)) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.5f); Rebuild(); } }, UITheme.Good, 14);
                SetRect(buy.GetComponent<RectTransform>(), new Vector2(0.04f, 0.08f), new Vector2(0.47f, 0.42f), Vector2.zero, Vector2.zero);
                Button sell = UIFactory.Button(row, "Sell", "SAT 10", () => { if (GameManager.I.Economy.SellStock(sid, 10)) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.5f); Rebuild(); } }, UITheme.Amber, 14);
                SetRect(sell.GetComponent<RectTransform>(), new Vector2(0.53f, 0.08f), new Vector2(0.96f, 0.42f), Vector2.zero, Vector2.zero);
            }
        }

        void BuildBank()
        {
            if (GameManager.I == null || GameManager.I.Economy == null) { AddInfo("Banka şu anda kapalı."); return; }
            EconomySystem e = GameManager.I.Economy;
            AddInfo("<color=#00E5FF>HESAP</color>   " + UIFactory.Money(e.BankBalance) + "\n<color=#FF4A5C>BORÇ</color>   " + UIFactory.Money(e.Debt) + "\n\nFaiz: %4 / gün · Kredi limiti: $50.000");
            AddAction("500$ YATIR", () => { if (e.Deposit(500f)) Rebuild(); }, UITheme.Good);
            AddAction("500$ ÇEK", () => { if (e.Withdraw(500f)) Rebuild(); }, UITheme.Cyan);
            AddAction("1.000$ KREDİ AL", () => { if (e.TakeLoan(1000f)) Rebuild(); }, UITheme.Amber);
            AddAction("500$ BORÇ ÖDE", () => { if (e.Repay(500f)) Rebuild(); }, UITheme.Violet);
        }

        // what the customer says at the till, per cashier action (index-aligned with the career actions)
        static readonly string[] CashierLines =
        {
            "\"Bunları alacağım, ödemeyi yapalım.\"",
            "\"Günaydın! Nasılsınız?\"",
            "\"Poşet alabilir miyim? Elim dolu.\""
        };
        private int customerNeeds;

        void BuildCareers()
        {
            // the shift may have ended by itself (time ran out): drop the stale shift screen
            if (shiftCareer != null && (GameManager.I == null || GameManager.I.Careers == null || !GameManager.I.Careers.ShiftActive))
            {
                shiftCareer = null; shiftActionsLeft = 0; ActiveCareerId = null;
            }
            if (shiftCareer != null && shiftActionsLeft > 0)
            {
                BuildShift();
                return;
            }
            AddInfo("Bir kariyer seç ve vardiyaya başla. Seviye atladıkça maaşın ve XP kazancın artar.");
            for (int i = 0; i < GameData.Careers.Count; i++)
            {
                CareerDef c = GameData.Careers[i];
                if (GameManager.I != null && GameManager.I.Level < c.requiredLevel) continue;
                RectTransform row = UIFactory.Panel(content, "Career", new Color(0.06f, 0.08f, 0.115f, 0.95f), 12f);
                LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 88; le.minHeight = 88;
                Text name = UIFactory.Label(row, "Name", c.name, 16, c.color, TextAnchor.UpperLeft, UITheme.Display);
                SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(0.65f, 1), new Vector2(16, -36), new Vector2(0, -10));
                Text desc = UIFactory.Label(row, "Desc", c.place + "  ·  $" + c.salary + "/vardiya", 12, UITheme.Muted, TextAnchor.UpperLeft);
                SetRect(desc.rectTransform, new Vector2(0, 0), new Vector2(0.64f, 0.5f), new Vector2(16, 8), new Vector2(0, 0));
                CareerDef cc = c;
                Button b = UIFactory.Button(row, "Start", "VARDİYA", () => StartShift(cc), UITheme.Cyan, 14);
                SetRect(b.GetComponent<RectTransform>(), new Vector2(0.66f, 0.14f), new Vector2(0.96f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        void BuildShift()
        {
            bool cashier = shiftCareer.id == "cashier";
            string customer = cashier ? "\n<color=#FFFFFF>Müşteri:</color> " + CashierLines[Mathf.Clamp(customerNeeds, 0, CashierLines.Length - 1)] : "\nMüşteriye doğru hizmeti seç.";
            float left = GameManager.I != null && GameManager.I.Careers != null ? GameManager.I.Careers.ShiftTime : 0f;
            AddInfo("<color=#00E5FF>" + shiftCareer.name.ToUpperInvariant() + "</color>   kalan müşteri: " + shiftActionsLeft + "   süre: " + Mathf.CeilToInt(left) + " sn" + customer);
            for (int i = 0; i < shiftCareer.actions.Count; i++)
            {
                CareerAction a = shiftCareer.actions[i];
                int idx = i;
                AddAction(a.name + "   <color=#54657A>$" + a.money + " · " + a.xp + " XP</color>", () => Serve(idx), UITheme.Cyan);
            }
        }

        void StartShift(CareerDef career)
        {
            if (career == null || GameManager.I == null || GameManager.I.Careers == null) return;
            if (!GameManager.I.Careers.StartShift(career.id)) return;
            shiftCareer = career;
            shiftActionsLeft = 5;
            customerNeeds = UnityEngine.Random.Range(0, CashierLines.Length);
            ActiveCareerId = career.id;
            Rebuild();
        }

        void Serve(int index)
        {
            if (shiftCareer == null || shiftActionsLeft <= 0) return;
            if (GameManager.I == null || GameManager.I.Careers == null || !GameManager.I.Careers.ShiftActive) { shiftCareer = null; Rebuild(); return; }
            if (shiftCareer.id == "cashier" && index != customerNeeds)
            {
                // wrong service for what the customer asked: nothing is counted
                GameManager.I.Notify("Müşteri istediği bu değildi!", UITheme.Bad);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Fail, 0.6f);
                return;
            }
            customerNeeds = UnityEngine.Random.Range(0, CashierLines.Length);
            GameManager.I.Careers.Serve(index);
            shiftActionsLeft--;
            if (shiftActionsLeft <= 0)
            {
                if (GameManager.I != null && GameManager.I.Careers != null) GameManager.I.Careers.EndShift(true);
                shiftCareer = null;
                ActiveCareerId = null;
                Rebuild();
            }
            else Rebuild();
        }

        void BuildCamera()
        {
            AddInfo("Los Angeles'ı yakala. Fotoğraflar Belgeler\\ViceCity klasörüne kaydedilir.");
            RectTransform view = UIFactory.Panel(content, "View", new Color(0.02f, 0.05f, 0.07f, 1f), 14f);
            LayoutElement le = view.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 240; le.minHeight = 240;
            Text v = UIFactory.Label(view, "ViewText", "◉\n\nLOS ANGELES\n\n1/125  ·  f/2.8  ·  ISO 100", 18, UITheme.Cyan, TextAnchor.MiddleCenter);
            SetRect(v.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddAction("FOTOĞRAF ÇEK", TakePhoto, UITheme.Pink);
        }

        void TakePhoto()
        {
            string file = "vice_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            string dir = System.IO.Path.Combine(Application.persistentDataPath, "Photos");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, file));
            if (GameManager.I != null) GameManager.I.Notify("Fotoğraf kaydedildi: " + file, UITheme.Cyan);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.8f);
        }

        void BuildSettings()
        {
            AddInfo(GameData.GameTitle + "  ·  v" + GameData.Version + "\n\n" + GInput.HelpText() + "\n\n" + WeaponModels.Credit);
            AddAction("MÜZİK: " + (GameSettings.MusicVolume > 0.4f ? "AÇIK" : "KISIK"), () => { GameSettings.MusicVolume = GameSettings.MusicVolume > 0.4f ? 0.15f : 0.7f; if (AudioManager.I != null) AudioManager.I.SetVolumes(); Rebuild(); }, UITheme.Violet);
            AddAction("ALTYAZI: " + (GameSettings.Subtitles ? "AÇIK" : "KAPALI"), () => { GameSettings.Subtitles = !GameSettings.Subtitles; Rebuild(); }, UITheme.Cyan);
        }

        void AddInfo(string text)
        {
            RectTransform row = UIFactory.Panel(content, "Info", new Color(0.03f, 0.05f, 0.08f, 0.7f), 12f);
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            int lines = 1;
            foreach (char c in text) if (c == '\n') lines++;
            le.preferredHeight = 34 + lines * 22; le.minHeight = 34 + lines * 22;
            Text t = UIFactory.Label(row, "Text", text, 15, UITheme.Muted, TextAnchor.UpperLeft);
            t.rectTransform.offsetMin = new Vector2(16, 10); t.rectTransform.offsetMax = new Vector2(-16, -10);
        }

        void AddAction(string label, Action action, Color accent) { AddActionReturn(label, action, accent); }

        Button AddActionReturn(string label, Action action, Color accent)
        {
            Button b = UIFactory.Button(content, "Action", label, action, accent, 16);
            LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 54; le.minHeight = 54;
            return b;
        }

        /// <summary>A new incoming text (shows as unread).</summary>
        public void AddMessage(string from, string body)
        {
            messages.Add(new MessageEntry(from, body, GameManager.I != null && GameManager.I.DayNight != null ? UIFactory.Clock(GameManager.I.DayNight.TimeOfDay) : "", false));
            if (messages.Count > 60) messages.RemoveAt(0);
            if (gameObject.activeSelf && app == "messages") Rebuild();
        }

        public List<MessageEntry> CopyMessages()
        {
            List<MessageEntry> copy = new List<MessageEntry>();
            for (int i = 0; i < messages.Count; i++)
                copy.Add(new MessageEntry(messages[i].from, messages[i].body, messages[i].time, messages[i].read));
            return copy;
        }

        public void RestoreMessages(List<MessageEntry> list)
        {
            if (list != null && list.Count > 0) messages = new List<MessageEntry>(list);
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
