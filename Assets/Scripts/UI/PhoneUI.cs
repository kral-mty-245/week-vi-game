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
    public partial class PhoneUI : MonoBehaviour
    {
        public string LastOpenedApp { get; private set; }
        public string ActiveCareerId { get; private set; }

        class AppDef
        {
            public string id, glyph, label, title;
            public Color color;
            public AppDef(string id, string glyph, string label, string title, Color color) { this.id = id; this.glyph = glyph; this.label = label; this.title = title; this.color = color; }
        }

        private static readonly Color Shell = new Color(0.60f, 0.61f, 0.64f, 1f);
        private static readonly Color ShellDark = new Color(0.015f, 0.017f, 0.022f, 1f);

        private readonly AppDef[] apps =
        {
            new AppDef("messages", "MSJ", "Mesajlar", "Mesajlar", new Color(0.25f, 0.85f, 0.4f)),
            new AppDef("friends", "ARK", "Arkadaşlar", "Arkadaşlar", new Color(0.35f, 0.7f, 1f)),
            new AppDef("map", "HRT", "Harita", "Harita", new Color(0.2f, 0.75f, 0.95f)),
            new AppDef("camera", "◉", "Kamera", "Kamera", new Color(0.55f, 0.57f, 0.62f)),
            new AppDef("social", "♥", "Vibe", "Vibe", new Color(1f, 0.3f, 0.6f)),
            new AppDef("bank", "$", "Banka", "Bank of L.A.", new Color(0.2f, 0.7f, 0.6f)),
            new AppDef("stocks", "%", "Borsa", "L.A. Borsa", new Color(0.3f, 0.5f, 1f)),
            new AppDef("garage", "ARÇ", "Garajım", "Garajım", new Color(0.95f, 0.45f, 0.25f)),
            new AppDef("careers", "KRY", "Kariyer", "Kariyer Merkezi", new Color(1f, 0.6f, 0.2f)),
            new AppDef("missions", "GRV", "Görevler", "Görevler", new Color(1f, 0.35f, 0.3f)),
            new AppDef("weather", "HVA", "Hava Durumu", "Hava Durumu", new Color(0.35f, 0.65f, 1f)),
            new AppDef("save", "KYT", "Kaydet", "Kaydet", new Color(0.3f, 0.8f, 0.55f)),
            new AppDef("cheats", "★", "Hileler", "Hileler", new Color(0.7f, 0.4f, 1f)),
            new AppDef("kart", "KRT", "NomiKart", "NomiKart · Ulaşım", new Color(0.15f, 0.75f, 0.85f)),
            new AppDef("bilet", "UÇK", "Uçak Bileti", "Uçak Bileti", new Color(1f, 0.62f, 0.15f)),
            new AppDef("bag", "ÇNT", "Çantam", "Çantam", new Color(0.45f, 0.75f, 0.35f)),
            new AppDef("crazy", "☄", "Çılgın Modlar", "Çılgın Modlar", new Color(1f, 0.25f, 0.75f)),
            new AppDef("news", "HBR", "Haberler", "Haberler", new Color(0.9f, 0.25f, 0.25f)),
            new AppDef("notes", "NOT", "Notlar", "Notlar", new Color(1f, 0.82f, 0.3f)),
            new AppDef("who", "KİM", "Kim Kimdir", "Kim Kimdir", new Color(0.5f, 0.8f, 0.95f)),
            new AppDef("fun", "EĞL", "Eğlence", "Şehirde Eğlence", new Color(1f, 0.5f, 0.35f)),
            new AppDef("settings", "AYR", "Ayarlar", "Ayarlar", new Color(0.62f, 0.64f, 0.7f)),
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
            dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.08f);
            dim.raycastTarget = true;

            // 7.1: a tall grey handset. On foot it is held in front of the eyes, in a car it rises from the bottom-right corner
            holder = UIFactory.Rect(root, "Holder", new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero);
            holder.pivot = new Vector2(0.5f, 0.5f); holder.sizeDelta = new Vector2(450, 930);
            Image shadow = UIFactory.Img(holder, "Shadow", Round(64, 30), new Color(0, 0, 0, 0.35f)); shadow.type = Image.Type.Sliced; shadow.pixelsPerUnitMultiplier = 0.42f;
            SetRect(shadow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-9, -16), new Vector2(13, 4));
            body = Slab(holder, "PhoneBody", Shell, 0.5f, Vector2.zero, Vector2.zero); shellImg = body.GetComponent<Image>(); shellImg.raycastTarget = true;
            Slab(body, "Rim", new Color(1, 1, 1, 0.22f), 0.5f, new Vector2(2, 2), new Vector2(-2, -2));
            RectTransform inner = Slab(body, "Inner", ShellDark, 0.54f, new Vector2(5, 5), new Vector2(-5, -5)); innerImg = inner.GetComponent<Image>();
            for (int i = 0; i < 3; i++)
            {
                // the keys on the side
                RectTransform k = UIFactory.Panel(holder, "Side" + i, new Color(0.35f, 0.36f, 0.38f), 4f); k.SetAsFirstSibling();
                k.anchorMin = k.anchorMax = new Vector2(i == 2 ? 1f : 0f, 1f); k.sizeDelta = new Vector2(8, i == 2 ? 92 : 58); k.anchoredPosition = new Vector2(i == 2 ? 1 : -1, i == 0 ? -190 : i == 1 ? -264 : -230);
            }
            screen = Slab(inner, "Screen", Color.white, 0.6f, new Vector2(9, 9), new Vector2(-9, -9));
            screen.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            wall = UIFactory.Raw(screen, "Wall", Color.white); wall.texture = Resources.Load<Texture2D>("phone_wall1"); wall.uvRect = new Rect(0.02f, 0f, 0.96f, 1f);
            glow = UIFactory.Img(screen, "Shade", UIFactory.Gradient(new Color(0f, 0f, 0f, 0.42f), new Color(0f, 0f, 0f, 0f)), Color.white);
            SetRect(glow.rectTransform, new Vector2(0, 0.6f), Vector2.one, Vector2.zero, Vector2.zero);
            veil = UIFactory.Img(screen, "Veil", UIFactory.White, new Color(0.03f, 0.04f, 0.07f, 0.9f)); veil.gameObject.SetActive(false);

            // status bar
            statusClock = UIFactory.Label(screen, "Small", "12:18", 17, UITheme.White, TextAnchor.MiddleLeft, UITheme.Display); SetRect(statusClock.rectTransform, new Vector2(0, 1), new Vector2(0.4f, 1), new Vector2(34, -44), new Vector2(0, -14));
            Image isle = UIFactory.Img(screen, "Lens", UIFactory.Circle, new Color(0.01f, 0.01f, 0.015f)); isle.rectTransform.anchorMin = isle.rectTransform.anchorMax = new Vector2(0.5f, 1f); isle.rectTransform.sizeDelta = new Vector2(20, 20); isle.rectTransform.anchoredPosition = new Vector2(0, -28);
            for (int i = 0; i < 4; i++)
            {
                Image s = UIFactory.Img(screen, "Sig" + i, UIFactory.White, UITheme.White); RectTransform q = s.rectTransform; q.anchorMin = q.anchorMax = new Vector2(1, 1); q.pivot = new Vector2(0, 0); q.sizeDelta = new Vector2(4, 5 + i * 3); q.anchoredPosition = new Vector2(-104 + i * 6, -36);
            }
            RectTransform bat = UIFactory.Panel(screen, "Battery", new Color(1, 1, 1, 0.4f), 5f); bat.anchorMin = bat.anchorMax = new Vector2(1, 1); bat.sizeDelta = new Vector2(34, 17); bat.anchoredPosition = new Vector2(-52, -28); bat.GetComponent<Image>().pixelsPerUnitMultiplier = 3f;
            Image fill = UIFactory.Img(bat, "Fill", UIFactory.White, UITheme.White); SetRect(fill.rectTransform, Vector2.zero, new Vector2(0.8f, 1), new Vector2(3, 3), new Vector2(0, -3));

            // home: big clock, the weather, what is new, round icons and the name of the chosen one
            homeRoot = UIFactory.Full(screen, "HomeRoot");
            clock = UIFactory.Label(homeRoot, "Clock", "12:18", 92, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display); SetRect(clock.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -186), new Vector2(0, -74));
            weatherIcon = UIFactory.Img(homeRoot, "WeatherIcon", Ico("weather"), UITheme.White); Pin(weatherIcon.rectTransform, new Vector2(0.5f, 1), new Vector2(-92, -206), new Vector2(40, 40));
            counters = UIFactory.Label(homeRoot, "Counters", "", 20, UITheme.White, TextAnchor.MiddleLeft); SetRect(counters.rectTransform, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(-64, -226), new Vector2(0, -186));
            note = Slab(homeRoot, "Note", new Color(0.08f, 0.08f, 0.11f, 0.62f), 1.3f, Vector2.zero, Vector2.zero); note.anchorMin = new Vector2(0, 1); note.anchorMax = new Vector2(1, 1); note.offsetMin = new Vector2(18, -404); note.offsetMax = new Vector2(-18, -250);
            Button nb = note.gameObject.AddComponent<Button>(); note.GetComponent<Image>().raycastTarget = true; nb.targetGraphic = note.GetComponent<Image>(); nb.onClick.AddListener(() => { Click(); SetApp("messages"); });
            Image bell = UIFactory.Img(note, "Bell", Ico("bell"), UITheme.White); Pin(bell.rectTransform, new Vector2(0, 1), new Vector2(30, -26), new Vector2(26, 26));
            Text nt = UIFactory.Label(note, "Head", "BİLDİRİMLER", 15, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleLeft, UITheme.Display); SetRect(nt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(50, -42), new Vector2(-60, -10));
            noteCount = UIFactory.Label(note, "Count", "0", 15, UITheme.White, TextAnchor.MiddleRight, UITheme.Display); SetRect(noteCount.rectTransform, new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -42), new Vector2(-18, -10));
            noteText = UIFactory.Label(note, "Text", "", 16, UITheme.White, TextAnchor.UpperLeft); SetRect(noteText.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 10), new Vector2(-16, -48)); noteText.verticalOverflow = VerticalWrapMode.Truncate;

            homeGrid = UIFactory.Rect(homeRoot, "Home", new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 112), new Vector2(-14, 500));
            GridLayoutGroup grid = homeGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(76, 76); grid.spacing = new Vector2(20, 18); grid.childAlignment = TextAnchor.LowerCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 4;
            for (int i = 0; i < apps.Length; i++) BuildTile(i);
            RectTransform pill = Slab(homeRoot, "Name", new Color(0.05f, 0.05f, 0.08f, 0.6f), 1.15f, Vector2.zero, Vector2.zero); pill.anchorMin = new Vector2(0.5f, 0); pill.anchorMax = new Vector2(0.5f, 0); pill.sizeDelta = new Vector2(250, 46); pill.anchoredPosition = new Vector2(0, 74);
            nameText = UIFactory.Label(pill, "Label", "", 21, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);

            // an open app: title with the way back, the money, the list
            appRoot = UIFactory.Full(screen, "AppRoot");
            Button back = RoundKey(appRoot, "back", new Color(1, 1, 1, 0.14f), Back); Pin(back.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(40, -86), new Vector2(46, 46));
            titleText = UIFactory.Label(appRoot, "Title", "", 25, UITheme.White, TextAnchor.MiddleLeft, UITheme.Display); SetRect(titleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(76, -108), new Vector2(-14, -64));
            moneyLabel = UIFactory.Label(appRoot, "Money", "", 14, UITheme.Good, TextAnchor.MiddleLeft, UITheme.Display); SetRect(moneyLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -142), new Vector2(-14, -114));
            content = UIFactory.ScrollList(appRoot, "Content", out scroll); if (scroll.viewport != null) { RectMask2D cut = scroll.viewport.GetComponent<RectMask2D>(); if (cut != null) cut.padding = new Vector4(-90f, 0f, -90f, 0f); }   // the phone lies askew in a car
            scrollRoot = scroll.gameObject;
            SetRect(scrollRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(6, 40), new Vector2(-6, -148));

            // the bar at the bottom: home, and from home it puts the phone away
            RectTransform bar = UIFactory.Panel(screen, "HomeBar", new Color(1, 1, 1, 0.01f), 0f); bar.anchorMin = new Vector2(0.2f, 0); bar.anchorMax = new Vector2(0.8f, 0); bar.offsetMin = Vector2.zero; bar.offsetMax = new Vector2(0, 36);
            Button hb = bar.gameObject.AddComponent<Button>(); hb.onClick.AddListener(() => { Click(); if (app == "home") Close(); else SetApp("home"); });
            Image stripe = UIFactory.Img(bar, "Stripe", UIFactory.Rounded, new Color(1, 1, 1, 0.85f)); stripe.type = Image.Type.Sliced; stripe.pixelsPerUnitMultiplier = 6f; Pin(stripe.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 15), new Vector2(150, 6));

            BuildStickers(inner);
            BuildHand(holder);
            seedMessages();
            gameObject.SetActive(false);
        }

        Image dim, weatherIcon, hand; RawImage wall; Image veil; RectTransform holder, homeRoot, appRoot, note; Text statusClock, noteText, noteCount, nameText;
        static void Click() { if (AudioManager.I != null) AudioManager.I.UiClick(); }
        static void Pin(RectTransform r, Vector2 a, Vector2 p, Vector2 s) { r.anchorMin = r.anchorMax = a; r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = s; r.anchoredPosition = p; }
        static readonly Dictionary<int, Sprite> rounds = new Dictionary<int, Sprite>();
        /// <summary>A smooth rounded square with big corners (the shared one is made for small panels).</summary>
        static Sprite Round(int size, int radius)
        {
            Sprite s; if (rounds.TryGetValue(size * 1000 + radius, out s) && s != null) return s;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - size + radius)), dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - size + radius));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
            }
            t.SetPixels32(px); t.Apply(); s = Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * (radius + 1));
            return rounds[size * 1000 + radius] = s;
        }
        static RectTransform Slab(Transform parent, string name, Color c, float tight, Vector2 lo, Vector2 hi)
        {
            Image im = UIFactory.Img(parent, name, Round(96, 30), c); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = tight; SetRect(im.rectTransform, Vector2.zero, Vector2.one, lo, hi); return im.rectTransform;
        }
        static readonly string[] iconOrder = { "messages", "map", "camera", "social", "bank", "stocks", "careers", "missions", "weather", "save", "cheats", "settings", "bell", "back" };
        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        static Sprite Ico(string id)
        {
            Sprite s; if (icons.TryGetValue(id, out s) && s != null) return s;
            Texture2D t = Resources.Load<Texture2D>("phone_icons"); int i = Array.IndexOf(iconOrder, id); if (t == null || i < 0) return UIFactory.Circle;
            float c = t.width / 4f; return icons[id] = Sprite.Create(t, new Rect(i % 4 * c, t.height - (i / 4 + 1) * c, c, c), new Vector2(0.5f, 0.5f), 100f);
        }

        Button RoundKey(RectTransform parent, string icon, Color c, Action act)
        {
            Image im = UIFactory.Img(parent, "Key_" + icon, UIFactory.Circle, c); im.raycastTarget = true; Button b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(() => { Click(); act(); });
            Image g = UIFactory.Img(im.transform, "Glyph", Ico(icon), UITheme.White); SetRect(g.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -8)); return b;
        }

        void BuildTile(int i)
        {
            AppDef a = apps[i];
            RectTransform tile = UIFactory.Rect(homeGrid, "Tile_" + a.id, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image ring = UIFactory.Img(tile, "Ring", UIFactory.Circle, Color.white); SetRect(ring.rectTransform, Vector2.zero, Vector2.one, new Vector2(-5, -5), new Vector2(5, 5)); tileBg.Add(ring);
            Color.RGBToHSV(a.color, out float h, out float s, out float v);
            Image bg = UIFactory.Img(tile, "Bg", UIFactory.Circle, Color.HSVToRGB(h, Mathf.Min(1f, s * 1.25f), v * 0.72f)); bg.raycastTarget = true;
            if (Array.IndexOf(iconOrder, a.id) < 0) { Text w = UIFactory.Label(tile, "Word", a.glyph, 24, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display); w.raycastTarget = false; SetRect(w.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); }
            Image g = UIFactory.Img(tile, "Glyph", Ico(a.id), Array.IndexOf(iconOrder, a.id) < 0 ? Color.clear : UITheme.White); SetRect(g.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -14));
            Button b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = bg; int idx = i;
            b.onClick.AddListener(() => { selected = idx; HighlightTiles(); Click(); OpenSelected(); });
            UnityEngine.EventSystems.EventTrigger t = bg.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            UnityEngine.EventSystems.EventTrigger.Entry e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => { selected = idx; HighlightTiles(); }); t.triggers.Add(e);
        }

        void HighlightTiles()
        {
            for (int i = 0; i < tileBg.Count; i++) { tileBg[i].color = i == selected ? Color.white : new Color(1, 1, 1, 0f); tileBg[i].transform.parent.localScale = Vector3.one * (i == selected ? 1.06f : 1f); }
            if (nameText != null) nameText.text = apps[Mathf.Clamp(selected, 0, apps.Length - 1)].label;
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
        Image shellImg, innerImg, glow; RectTransform screen; GameObject stickers; int lookFor = -1;
        void BuildStickers(RectTransform inner)
        {
            stickers = new GameObject("Stickers", typeof(RectTransform)); RectTransform r = (RectTransform)stickers.transform; r.SetParent(inner, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            string[] g = { "★", "♥", "♪", "★" }; Color[] c = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.5f), new Color(0.35f, 0.9f, 1f), new Color(0.7f, 0.45f, 1f) }; Vector2[] p = { new Vector2(0.12f, 0.86f), new Vector2(0.88f, 0.855f), new Vector2(0.89f, 0.775f), new Vector2(0.11f, 0.775f) };
            for (int i = 0; i < 4; i++) { Text t = UIFactory.Label(r, "S" + i, g[i], 30 - i % 2 * 6, c[i], TextAnchor.MiddleCenter); t.raycastTarget = false; RectTransform q = t.rectTransform; q.anchorMin = q.anchorMax = p[i]; q.sizeDelta = new Vector2(50, 50); q.anchoredPosition = Vector2.zero; q.localRotation = Quaternion.Euler(0, 0, i * 17f - 22f); }
        }
        bool NomiPhone { get { return CharacterSwitch.ActiveIndex == 1 && !OnlineSession; } }
        void ApplyLook()
        {
            int a = NomiPhone ? 1 : 0;
            PlayerController pc = GameManager.I != null ? GameManager.I.Player : null; Color skin = pc != null && pc.Avatar != null && pc.Avatar.style != null ? pc.Avatar.style.skin : new Color(0.72f, 0.52f, 0.38f);
            bool blueHand = pc != null && NomiSkin.Is(pc.Avatar); if (hand != null && blueHand != handNomi) { Texture2D ht = Resources.Load<Texture2D>(blueHand ? "phone_hand_nomi" : "phone_hand"); if (ht != null) { hand.sprite = Sprite.Create(ht, new Rect(0, 0, ht.width, ht.height), new Vector2(0.5f, 0.5f), 100f); handNomi = blueHand; } }
            if (hand != null && handNomi) hand.color = Color.white; else if (hand != null) { float m = 1.35f; hand.color = new Color(Mathf.Min(1f, skin.r / 0.80f * m * 0.85f), Mathf.Min(1f, skin.g / 0.60f * m * 0.85f), Mathf.Min(1f, skin.b / 0.47f * m * 0.85f)); }
            if (a == lookFor || shellImg == null) return; lookFor = a; bool n = a == 1;
            shellImg.color = n ? new Color(0.78f, 0.42f, 0.62f) : Shell; wall.texture = Resources.Load<Texture2D>(n ? "phone_wall2" : "phone_wall1");
            stickers.SetActive(n);
            HighlightTiles();
        }
        bool handNomi;
        private bool slideOpen;
        private float slide;   // 0 hidden .. 1 shown
        bool carHold; Vector2 lag;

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
            if (id == "save") { if (GameManager.I != null) GameManager.I.SaveGame(true); return; }
            SetApp(id);
        }

        void Update()
        {
            if (GameManager.I != null && GameManager.I.DayNight != null && clock != null) statusClock.text = clock.text = UIFactory.Clock(GameManager.I.DayNight.TimeOfDay);
            if (holder == null) return;
            if (slideOpen && app == "careers" && shiftCareer != null) { int sec = Mathf.CeilToInt(nextCustomer - Time.time); if (sec != shiftSec && sec >= 0) { shiftSec = sec; Rebuild(); } }
            if (slideOpen) carHold = GameManager.I != null && GameManager.I.InVehicle;
            slide = Mathf.MoveTowards(slide, slideOpen ? 1f : 0f, Time.unscaledDeltaTime * (carHold ? 3.2f : 2.7f));
            float e = 1f - Mathf.Pow(1f - slide, 3f), w = ((RectTransform)transform).rect.width, h = ((RectTransform)transform).rect.height, now = Time.unscaledTime;
            float fit = Mathf.Min(1f, (h - 60f) / 1010f);
            if (carHold)
            {
                holder.localScale = Vector3.one * 0.84f * fit;
                holder.anchoredPosition = new Vector2(w * 0.5f - (36f + 225f * 0.84f) * fit, Mathf.Lerp(-520f, 24f + 465f * 0.84f * fit, e)); holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 3f, e));
            }
            else
            {
                // in the hand, in front of the eyes: it breathes a little and lags behind the mouse
                Vector2 m = new Vector2(Mathf.Clamp(Input.mousePosition.x / Mathf.Max(1, Screen.width) - 0.5f, -0.5f, 0.5f), Mathf.Clamp(Input.mousePosition.y / Mathf.Max(1, Screen.height) - 0.5f, -0.5f, 0.5f));
                lag = Vector2.Lerp(lag, m, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
                holder.localScale = Vector3.one * fit * Mathf.Lerp(0.9f, 1f, e);
                holder.anchoredPosition = new Vector2(Mathf.Lerp(260f, 20f, e) - lag.x * 16f, Mathf.Lerp(-900f, h * 0.5f + 44f * fit, e) + Mathf.Sin(now * 1.3f) * 3f - lag.y * 10f);
                holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-26f, -2.2f, e) + Mathf.Sin(now * 0.9f) * 0.25f);
            }
            dim.color = new Color(0, 0, 0, (carHold ? 0.08f : 0.3f) * e);
            if (hand != null && hand.gameObject.activeSelf == carHold) hand.gameObject.SetActive(!carHold);
            // first person while the phone is out (on foot)
            CameraRig.PhoneView = slideOpen && GameManager.I != null && !GameManager.I.InVehicle;
            if (slideOpen && app == "home" && slide > 0.5f)
            {
                int d = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.DownArrow) ? 4 : Input.GetKeyDown(KeyCode.UpArrow) ? -4 : 0;
                if (d != 0) { selected = (selected + d + apps.Length) % apps.Length; HighlightTiles(); Click(); }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { Click(); OpenSelected(); }
            }
            if (!slideOpen && slide <= 0f && gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>The hand that holds the phone: one picture drawn over the handset, with the part behind it left out.</summary>
        void BuildHand(RectTransform phone)
        {
            Texture2D t = Resources.Load<Texture2D>("phone_hand"); if (t == null) return;
            hand = UIFactory.Img(phone, "Hand", Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f), Color.white);
            Pin(hand.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -547f), new Vector2(1094.6f, 1459.5f));
        }

        void BuildWeather()
        {
            WeatherSystem w = WeatherSystem.I; if (w == null) { AddInfo("Hava durumu alınamadı."); return; }
            AddInfo("<size=24><b><color=#FFFFFF>" + w.CurrentName + "</color></b></size>\n\n" + (NomiCity.On ? "NOMI City" : OrtakoyMap.GameMode ? "İstanbul · Ortaköy" : "Los Angeles") + "\nBulut: %" + Mathf.RoundToInt(w.CloudAmount * 100f) + "\nYağmur: %" + Mathf.RoundToInt(w.RainIntensity * 100f));
            Forecast(w); AddInfo(w.RainIntensity > 0.2f ? "Yollar ıslak, frene erken bas." : w.Icy > 0.1f ? "Yollarda buz var, yavaş sür." : "Yollar kuru. Gezmek için güzel bir gün.");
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

        public void SetApp(string id)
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
            homeRoot.gameObject.SetActive(home); appRoot.gameObject.SetActive(!home); veil.gameObject.SetActive(!home);
            if (home) HighlightTiles();
            int unread = 0;
            for (int i = 0; i < messages.Count; i++) if (!messages[i].read) unread++;
            WeatherSystem ws = WeatherSystem.I; counters.text = (ws != null ? ws.CurrentName : "Açık") + "   <color=#FFFFFFB0>" + (NomiCity.On ? "NOMI City" : OrtakoyMap.GameMode ? "İstanbul" : "L.A.") + "</color>";
            noteCount.text = unread.ToString(); string nw = "";
            for (int i = messages.Count - 1, k = 0; i >= 0 && k < 2; i--) if (!messages[i].read) { k++; string bd = messages[i].body; nw += (k > 1 ? "\n" : "") + "<b>" + messages[i].from + "</b>  " + (bd.Length > 44 ? bd.Substring(0, 42) + "…" : bd); }
            noteText.text = nw.Length > 0 ? nw : "Yeni bildirim yok.";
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
            else if (app == "garage") BuildGarage();
            else if (app == "camera") BuildCamera();
            else if (app == "social") BuildSocial();
            else if (app == "weather") BuildWeather();
            else if (app == "kart") BuildCard();
            else if (app == "bilet") BuildTickets();
            else if (app == "bag") BuildBag();
            else if (app == "friends") BuildFriends();
            else if (app == "crazy") BuildCrazy();
            else if (app == "news") BuildNews();
            else if (app == "notes") BuildNotes();
            else if (app == "who") BuildWho();
            else if (app == "fun") BuildFunPlaces();
            else BuildSettings();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        // ------------------------------------------------------------------ Vibe (social feed)

        void BuildSocial()
        {
            Color pc = Justice.ProfileColor;
            AddInfo("<b>" + CharacterSwitch.ActiveName + "</b>   <color=#" + ColorUtility.ToHtmlStringRGB(pc) + ">" + Justice.ProfileName + "</color>\n<color=#8A97AB>" + SocialFeed.Followers.ToString("N0") + " takipçi</color>"); AddInfo("<color=#4EE38E>İyilik: " + Kindness.Points + "</color>  ·  " + Kindness.Rank + "\nBahşiş ver, tamir et, komşuna yardım et."); AddInfo(Skills.Text());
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
            Chapters(); if (StoryMode.On) return;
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
            if (code.Replace(" ", "") == Director.Code)
            {
                if (Cheats.Blocked) { mimbusReply = Cheats.BlockedWhy; Rebuild(); return; }
                Director.Unlocked = true;
                mimbusReply = "Direktör Modu açıldı, patron. Paneli açmak için bana yine " + Director.Code + " yaz" + (GInput.Mobile ? "." : " ya da F8'e bas.");
                Close();
                DirectorPanel.Ensure().Open();
                return;
            }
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

        bool withFriend;
        /// <summary>Flights: the tours and the way to the other cities.</summary>
        void BuildTickets()
        {
            GameManager g = GameManager.I; if (g == null) return; if (g.OnlineMode && !NomiCity.On || StoryMode.On) { AddInfo("Uçak bileti burada yalnızca tek kişilik serbest oyunda alınır."); return; }
            if (!NomiCity.On)
            {
                AddInfo("<size=24><b><color=#FFB347>BAŞKA ŞEHRE UÇ</color></b></size>\nServis seni havalimanına götürür, oyunun orada devam eder."); System.Action<string, int, float> go = (name, map, cost) => AddAction(name.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + "  ·  $" + cost.ToString("0"), () => { if (g.Wanted > 0) { g.Notify("Aranırken uçağa binemezsin!", UITheme.Bad); return; } if (!g.SpendMoney(cost)) { g.Notify("Bilet için paran yetmiyor.", UITheme.Bad); return; } Close(); NomiAir.Travel(map, name); }, UITheme.Cyan);
                if (NomiCity.Available) go("NOMI City", 3, 300f); if (OrtakoyMap.GameMode) go("Los Angeles", 0, 350f); else go("İstanbul (Ortaköy)", 2, 350f); return;
            }
            if (NomiAir.I == null) { AddInfo("Havalimanı kapalı."); return; } if (NomiAir.Status != "") { AddInfo(NomiAir.Status); if (!NomiAir.OnBoard) AddAction("BİLETİ İPTAL ET", () => { NomiAir.Cancel(); Rebuild(); }, UITheme.Bad); return; }
            AddInfo("<size=24><b><color=#FFB347>NOMI CITY HAVALİMANI</color></b></size>\nBiletini al, check-in yap, güvenlikten geç, kapıda sıraya gir."); AddAction(withFriend ? "ARKADAŞINLA: EVET (iki bilet)" : "ARKADAŞINLA: HAYIR", () => { withFriend = !withFriend; Rebuild(); }, UITheme.Violet);
            if (g.OnlineMode) FriendFlight(); foreach (NomiAir.Flight f in NomiAir.flights) { if (g.OnlineMode && f.kind != 0) continue; AddInfo("<b>" + f.no + "   " + f.to + "</b>   KAPI " + f.gate + "\n<color=#8FA0B8>" + f.about + "</color>"); for (int i = 0; i < 3; i++) { if (f.price[i] <= 0f) continue; int k = i; NomiAir.Flight h = f; AddAction(NomiAir.Classes[i] + "  ·  $" + (f.price[i] * (withFriend ? 2f : 1f)).ToString("0"), () => { if (NomiAir.Buy(h, k, withFriend)) Rebuild(); }, i == 0 ? UITheme.Cyan : i == 1 ? UITheme.Good : UITheme.Amber); } }
        }

        /// <summary>The card for the buses of NOMI City: balance, top up, lines, the way to the next stop.</summary>
        void BuildCard()
        {
            if (!NomiCity.On) { AddInfo("NomiKart yalnızca NOMI City otobüslerinde geçer."); return; }
            AddInfo("<size=26><b><color=#00E5FF>NomiKart</color>   $" + NomiCity.Card.ToString("0.#") + "</b></size>\nOtobüse binerken makineye okutulur. Dolmuşta kart geçmez, para uzatılır.");
            foreach (float f in new[] { 10f, 20f, 50f }) { float v = f; AddAction("$" + v.ToString("0") + " YÜKLE", () => { if (GameManager.I != null && GameManager.I.SpendMoney(v)) { NomiCity.Card += v; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f); } Rebuild(); }, UITheme.Good); }
            string s; Vector3 at; if (NomiCity.NearestStop(out s, out at)) AddAction("EN YAKIN DURAK: " + s, () => { Waypoint.Set(at); Close(); }, UITheme.Cyan); AddInfo(NomiCity.TransitLines());
        }

        void BuildBank()
        {
            if (GameManager.I == null || GameManager.I.Economy == null) { AddInfo("Banka şu anda kapalı."); return; }
            EconomySystem e = GameManager.I.Economy;
            AddInfo("<color=#00E5FF>HESAP</color>   " + UIFactory.Money(e.BankBalance) + "\n<color=#FF4A5C>BORÇ</color>   " + UIFactory.Money(e.Debt) + "\n\nFaiz: günde %0,5  ·  borç günde %2 büyür\nKredi limiti: 300.000$  ·  bir gün 15 dakika");
            AddAction("500$ YATIR", () => { if (e.Deposit(500f)) Rebuild(); }, UITheme.Good);
            if (GameManager.I.Money >= 1f) AddAction("HEPSİNİ YATIR", () => { if (e.Deposit(Mathf.Floor(GameManager.I.Money))) Rebuild(); }, UITheme.Good);
            AddAction("500$ ÇEK", () => { if (e.Withdraw(500f)) Rebuild(); }, UITheme.Cyan);
            if (e.BankBalance >= 1f) AddAction("HEPSİNİ ÇEK", () => { if (e.Withdraw(Mathf.Floor(e.BankBalance))) Rebuild(); }, UITheme.Cyan);
            AddAction("1.000$ KREDİ AL", () => { if (e.TakeLoan(1000f)) Rebuild(); }, UITheme.Amber);
            AddAction("500$ BORÇ ÖDE", () => { if (e.Repay(500f)) Rebuild(); }, UITheme.Violet);
            if (e.Debt > 500f) AddAction("BORCUN TAMAMINI ÖDE", () => { if (e.Repay(e.Debt)) Rebuild(); else GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); }, UITheme.Violet);
            if (!GameManager.I.OnlineMode)
            {
                AddInfo("<color=#FFFFFF>AVUKAT</color>   " + (Justice.Lawyer > 0 ? "hazır, sıradaki tutuklanmanda gelir" : "yok") + "\nCezanı yarıya indirir, geceyi hapiste geçirmezsin.");
                if (Justice.Lawyer == 0) AddAction("AVUKAT TUT  ·  " + UIFactory.Money(Justice.LawyerPrice), () => { if (GameManager.I.SpendMoney(Justice.LawyerPrice)) { Justice.Lawyer = 1; Rebuild(); } else GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); }, UITheme.Good);
            }
            else BuildSend();
        }

        ulong sendTo = ulong.MaxValue; int sendAmount = 1000;
        /// <summary>Online: money for a friend.</summary>
        void BuildSend()
        {
            NetSession net = NetSession.I; if (net == null) return; int n = 0; RemotePlayer to = null; foreach (RemotePlayer r in net.Remotes) if (r != null) { n++; if (to == null || r.Id == sendTo) to = r; }
            if (n == 0) { AddInfo("<color=#FFFFFF>PARA GÖNDER</color>\nŞu an oyunda başka oyuncu yok."); return; } sendTo = to.Id; string who = to.DisplayName.Split('#')[0];
            AddInfo("<color=#FFFFFF>PARA GÖNDER</color>\nBir seferde en fazla " + UIFactory.Money(NetSession.MoneyMax) + ", bu oyunda toplam " + UIFactory.Money(NetSession.MoneyDay) + ".");
            AddAction("KİME:  " + who, () => { bool take = false; ulong first = ulong.MaxValue; foreach (RemotePlayer r in net.Remotes) if (r != null) { if (first == ulong.MaxValue) first = r.Id; if (take) { first = r.Id; break; } if (r.Id == sendTo) take = true; } sendTo = first; Rebuild(); }, UITheme.Cyan);
            int[] steps = { 100, 500, 1000, 5000, 10000, 50000 }; AddAction("NE KADAR:  " + UIFactory.Money(sendAmount), () => { sendAmount = steps[(Array.IndexOf(steps, sendAmount) + 1) % steps.Length]; Rebuild(); }, UITheme.Cyan);
            RemotePlayer k = to; AddAction("GÖNDER", () => { string no = NetSession.SendMoney(k, sendAmount); if (no != null) GameManager.I.Notify(no, UITheme.Bad); Rebuild(); }, UITheme.Good);
        }

        /// <summary>What is in the pockets: for phones, and for whoever does not know the keys.</summary>
        void BuildBag()
        {
            string k = GInput.Mobile ? "" : "\nKısa yol: L fener, N dürbün, X (basılı tut) hareketler, araçta Y hız sabitleyici"; AddInfo("<color=#FFFFFF>Cebindekiler</color>\nYayayken kullanılır." + k); if (FieldKit.I == null) return;
            AddAction("EL FENERİ: " + (FieldKit.Torch ? "AÇIK" : "KAPALI"), () => { Close(); StartCoroutineSafe(() => FieldKit.I.ToggleTorch()); }, UITheme.Amber);
            AddAction("DÜRBÜN", () => { Close(); StartCoroutineSafe(() => FieldKit.I.ToggleBinoculars()); }, UITheme.Cyan);
            Vehicle near = Vehicle.LastPlayerCar; if (GameManager.I.InVehicle) { AddAction(CarMore.High ? "KISA FARA GEÇ" : "UZUN FAR YAK", () => { CarMore.Beam(); Rebuild(); }, UITheme.Cyan); AddAction("HIZ SABİTLEYİCİ: " + (RoadCare.Cruise > 0f ? "AÇIK" : "KAPALI"), () => { Close(); RoadCare.Toggle(); }, UITheme.Cyan); if (!GameManager.I.OnlineMode) AddAction("DRİFT YARIŞI  ·  90 SN", () => { Close(); DriftEvent.Begin(); }, UITheme.Pink); }
            else { AddAction("SCOOTER KİRALA  ·  $15", () => { Close(); SmallRides.Rent("escooter", 15f); }, UITheme.Good); AddAction("BİSİKLET KİRALA  ·  $10", () => { Close(); SmallRides.Rent("bicycle", 10f); }, UITheme.Good); AddAction("KAYKAY", () => { Close(); SmallRides.Rent("skate", 0f); }, UITheme.Violet); if (near != null && near.FlatTyres > 0) AddAction("YEDEK LASTİK TAK", () => { Close(); RoadCare.Ask = true; }, UITheme.Amber); }
            AddAction("YOL YARDIM  ·  $250", () => { Close(); RoadCare.Service(); }, UITheme.Amber); if (Parachute.Owned && !GameManager.I.InVehicle) AddInfo("Paraşütün sırtında: yüksekten atlarken " + (GInput.Mobile ? "ZIPLA" : "SPACE") + " ile aç.");
            AddAction("EL HAREKETLERİ", () => { Close(); StartCoroutineSafe(() => FieldKit.I.OpenWheel(true)); }, UITheme.Pink);
        }
        /// <summary>A moment later, when the phone is down and the player can act again.</summary>
        void StartCoroutineSafe(Action a) { FieldKit.I.StartCoroutine(Later(a)); }
        static System.Collections.IEnumerator Later(Action a) { yield return new WaitForSecondsRealtime(0.45f); a(); }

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
            if (RealJobs.Busy) AddAction("İŞİ BIRAK: " + RealJobs.Now, () => { RealJobs.Quit("bıraktın"); Rebuild(); }, UITheme.Bad);
            AddInfo("Bir iş seç, şehirde gerçekten yap. Seviye atladıkça kazancın artar.");
            AddAction("HAFTANIN BÜYÜK İŞİ", () => { Close(); Weekly.Show(); }, UITheme.Pink); AddAction("SOYGUN PLANI", () => { Close(); HeistPlan.Show(); }, UITheme.Violet);
            AddAction("ÇEKİCİ  ·  araba çek", () => { Close(); RealJobs.Begin("tow"); }, UITheme.Amber); AddAction("OTOBÜS ŞOFÖRÜ  ·  7 durak", () => { Close(); RealJobs.Begin("bus"); }, UITheme.Amber); AddAction("PİLOT  ·  havalimanından uçuş", () => { Close(); RealJobs.Begin("pilot"); }, UITheme.Amber);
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
                Button b = UIFactory.Button(row, "Start", "BAŞLA", () => StartShift(cc), UITheme.Cyan, 14);
                SetRect(b.GetComponent<RectTransform>(), new Vector2(0.66f, 0.14f), new Vector2(0.96f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        void BuildShift()
        {
            bool cashier = shiftCareer.id == "cashier";
            float wait = nextCustomer - Time.time;
            if (wait > 0f) { AddInfo("<color=#00E5FF>" + shiftCareer.name.ToUpperInvariant() + "</color>   kalan müşteri: " + shiftActionsLeft + "\n\nSıradaki müşteri geliyor…  " + Mathf.CeilToInt(wait) + " sn"); return; }
            string customer = cashier ? "\n<color=#FFFFFF>Müşteri:</color> " + CashierLines[Mathf.Clamp(customerNeeds, 0, CashierLines.Length - 1)] : "\n<color=#FFFFFF>İstenen:</color> " + shiftCareer.actions[Mathf.Clamp(customerNeeds, 0, shiftCareer.actions.Count - 1)].name;
            float left = GameManager.I != null && GameManager.I.Careers != null ? GameManager.I.Careers.ShiftTime : 0f;
            AddInfo("<color=#00E5FF>" + shiftCareer.name.ToUpperInvariant() + "</color>   kalan müşteri: " + shiftActionsLeft + "   süre: " + Mathf.CeilToInt(left) + " sn" + customer);
            for (int k = 0; k < shiftCareer.actions.Count; k++)
            {
                int i = (k + shuffle) % shiftCareer.actions.Count;   // the buttons change places: it has to be read
                CareerAction a = shiftCareer.actions[i];
                int idx = i;
                AddAction(a.name + "   <color=#54657A>$" + a.money + " · " + a.xp + " XP</color>", () => Serve(idx), UITheme.Cyan);
            }
        }

        void StartShift(CareerDef career)
        {
            if (career == null || GameManager.I == null || GameManager.I.Careers == null) return; if (!GameManager.I.OnlineMode) { Close(); RealJobs.Begin(career.id); return; }
            if (!GameManager.I.Careers.StartShift(career.id)) return;
            shiftCareer = career;
            shiftActionsLeft = 5; NextCustomer(3f);
            ActiveCareerId = career.id;
            Rebuild();
        }

        float nextCustomer; int shuffle, shiftSec = -1;
        /// <summary>7.7: five quick taps were 1.400$; now every customer has to arrive first and wants one certain thing.</summary>
        void NextCustomer(float after)
        {
            nextCustomer = Time.time + after; int n = Mathf.Max(1, shiftCareer != null && shiftCareer.id != "cashier" ? shiftCareer.actions.Count : CashierLines.Length);
            customerNeeds = UnityEngine.Random.Range(0, n); shuffle = UnityEngine.Random.Range(0, n);
        }

        void Serve(int index)
        {
            if (shiftCareer == null || shiftActionsLeft <= 0) return;
            if (GameManager.I == null || GameManager.I.Careers == null || !GameManager.I.Careers.ShiftActive) { shiftCareer = null; Rebuild(); return; }
            if (Time.time < nextCustomer) return;
            if (index != customerNeeds)
            {
                // wrong service for what the customer asked: nothing is counted, and the next one takes a while
                NextCustomer(5f); Rebuild();
                GameManager.I.Notify("Müşteri istediği bu değildi!", UITheme.Bad);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Fail, 0.6f);
                return;
            }
            NextCustomer(UnityEngine.Random.Range(6f, 11f));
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
            AddInfo((NomiCity.On ? "NOMI City'yi" : OrtakoyMap.GameMode ? "İstanbul'u" : "Los Angeles'ı") + " yakala.\n" + (PhotoDir.StartsWith(Application.persistentDataPath) ? "Fotoğraflar oyunun klasöründe saklanır." : "Fotoğraflar Resimler\\WeeK VII klasörüne kaydedilir."));
            RectTransform view = UIFactory.Panel(content, "View", new Color(0.02f, 0.05f, 0.07f, 1f), 14f);
            LayoutElement le = view.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 240; le.minHeight = 240;
            Text v = UIFactory.Label(view, "ViewText", "◉\n\n" + (NomiCity.On ? "NOMI CITY" : OrtakoyMap.GameMode ? "İSTANBUL" : "LOS ANGELES") + "\n\n1/125  ·  f/2.8  ·  ISO 100", 18, UITheme.Cyan, TextAnchor.MiddleCenter);
            SetRect(v.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddAction("FOTOĞRAF ÇEK", TakePhoto, UITheme.Pink);
        }

        /// <summary>On a computer the pictures go where the player finds them; on a phone into the game's own folder.</summary>
        public static string PhotoDir
        {
            get
            {
                string p = Application.isMobilePlatform ? "" : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                return string.IsNullOrEmpty(p) ? System.IO.Path.Combine(Application.persistentDataPath, "Photos") : System.IO.Path.Combine(p, "WeeK VII");
            }
        }

        // ------------------------------------------------------------------ 7.7: the player's own cars

        void BuildGarage()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null) return;
            if (StoryMode.InMission) { AddInfo("Görev sürüyor. Garajın görevden sonra açılır."); return; }
            Vector3 dl; string dn; if (CityPlus.DealerNow(out dl, out dn)) AddAction("GALERİYE GİT: " + dn + "  ·  haritada göster", () => { Waypoint.Set(dl); Close(); }, UITheme.Amber);
            if (StoryMode.On && !StoryMode.Did("araba") && Garage.Cars.Count == 0) { AddInfo("Kendi arabanı <color=#FFFFFF>Kendi Araban</color> görevinde alacaksın. Sonra garajın burada açılır."); return; }
            ContainerGarage kg = ContainerGarage.I;
            if (kg != null && !NomiCity.On && !g.OnlineMode)
            {
                if (ContainerGarage.Owned)
                {
                    AddInfo("<color=#FFFFFF>" + ContainerGarage.Now.name + "</color>\nİçinde " + ContainerGarage.CarsIn + " / " + ContainerGarage.Now.cars + " araba. Kendi arabanla kapısına yanaş, içeri sok.");
                    if (kg.Standing) AddAction("KONTEYNERİMİ HARİTADA GÖSTER", () => { Waypoint.Set(kg.Front); Close(); }, UITheme.Cyan); AddAction("KONTEYNERİ BURAYA GETİR", () => { if (kg.MoveHere()) Close(); }, UITheme.Violet);
                }
                else if (!StoryMode.On || StoryMode.Did("konteyner")) { AddInfo("Konteyner garaj: evinin önüne konur, içine arabanı ve eşyanı koyarsın."); for (int i = 1; i <= ContainerGarage.Sizes.Length; i++) { int q = i; ContainerGarage.Size z = ContainerGarage.Sizes[i - 1]; AddAction(z.name + "  ·  " + UIFactory.Money(z.price), () => { if (kg.BuyByPhone(q)) Close(); else Rebuild(); }, UITheme.Good); } }
            }
            Vehicle now = g.Player.CurrentVehicle;
            if (now != null)
            {
                string no = Garage.WhyNot(now);
                if (no == null) AddAction("BU ARABAYI GARAJA AL  ·  " + UIFactory.Money(Garage.RegisterFee(now)), () => { Garage.Register(now); Rebuild(); }, UITheme.Good);
                else if (Garage.Of(now) == null) AddInfo(no);
            }
            if (Garage.Cars.Count == 0) { AddInfo("Garajın boş.\nGaleriden araba al ya da bindiğin bir arabayı buradan garaja kat."); return; }
            AddInfo("<color=#FFFFFF>" + Garage.Cars.Count + " / " + Garage.Max + " araba</color>\nVale ücreti: " + (Garage.CallPrice > 0f ? UIFactory.Money(Garage.CallPrice) : "bedava (Telefon Pro)"));
            foreach (OwnedCar c in Garage.Cars)
            {
                OwnedCar k = c; VehicleDef d = c.Def; if (d == null) continue;
                RectTransform row = UIFactory.Panel(content, "Car", new Color(0.06f, 0.08f, 0.115f, 0.95f), 12f); LayoutElement le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 118; le.minHeight = 118; if (!c.wrecked && !SmallRides.Is(c.id) && d.cls != VehicleClass.Bike) { Button pl = UIFactory.Button(row, "Plate", c.plate != null && c.plate.Length > 0 ? c.plate : "PLAKA YAZ", () => { Close(); PlaceBox.Ask("PLAKA YAZISI", k.plate ?? "", q => { k.plate = CarExtras.CleanPlate(q); if (k.live != null) { CarExtras x = CarExtras.Of(k.live); x.plate = k.plate; x.Dress(); } GameManager.I.Notify(k.plate.Length > 0 ? "Yeni plakan: " + k.plate : "Özel plaka söküldü.", UITheme.Good); }); }, UITheme.Muted, 11); SetRect(pl.GetComponent<RectTransform>(), new Vector2(0.68f, 0.72f), new Vector2(0.96f, 0.93f), Vector2.zero, Vector2.zero); }
                Color pc; if (!ColorUtility.TryParseHtmlString("#" + c.paint, out pc)) pc = d.color;
                Image dot = UIFactory.Img(row, "Paint", UIFactory.Circle, pc); Pin(dot.rectTransform, new Vector2(0, 1), new Vector2(26, -26), new Vector2(24, 24));
                Text name = UIFactory.Label(row, "Name", d.name, 16, UITheme.White, TextAnchor.UpperLeft, UITheme.Display); SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(48, -38), new Vector2(-10, -12));
                bool mine = now != null && c.live == now; string st = c.wrecked ? "<color=#FF4A5C>hurda</color>" : mine ? "<color=#4EE38E>içindesin</color>" : c.box > 0 ? "konteynerde" : c.live != null ? "sokakta, " + Mathf.RoundToInt((c.live.transform.position - g.Player.transform.position).magnitude) + " m" : "garajda";
                Text desc = UIFactory.Label(row, "Desc", st + "   ·   motor +%" + Mathf.RoundToInt((c.tune - 1f) * 100f) + (c.neon.Length > 0 ? "   ·   neon" : ""), 12, UITheme.Muted, TextAnchor.UpperLeft); SetRect(desc.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(48, -60), new Vector2(-10, -40));
                Button a = UIFactory.Button(row, "Call", c.wrecked ? "YENİLE  " + UIFactory.Money(Garage.FixPrice(c)) : "ÇAĞIR", () => { if (k.wrecked) { Garage.Fix(k); Rebuild(); } else if (Garage.Call(k)) Close(); else Rebuild(); }, c.wrecked ? UITheme.Amber : UITheme.Cyan, 14); SetRect(a.GetComponent<RectTransform>(), new Vector2(0.04f, 0.08f), new Vector2(0.56f, 0.44f), Vector2.zero, Vector2.zero);
                bool sure = sellAsk == k; Button b = UIFactory.Button(row, "Sell", sure ? "EMİN MİSİN?" : "SAT  " + UIFactory.Money(Garage.SellPrice(c)), () => { if (sellAsk != k) sellAsk = k; else { sellAsk = null; Garage.Sell(k); } Rebuild(); }, sure ? UITheme.Bad : UITheme.Violet, 14); SetRect(b.GetComponent<RectTransform>(), new Vector2(0.58f, 0.08f), new Vector2(0.96f, 0.44f), Vector2.zero, Vector2.zero);
            }
        }
        OwnedCar sellAsk;

        void FriendFlight() { string gate, who; Vector3 at; if (NomiCity.On && !NomiAir.OnBoard && OnlineFun.FriendFlight(out gate, out who, out at)) AddAction(who.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " UÇAKTA (KAPI " + gate + ")  ·  yanına bin", () => { Close(); NomiAir.JoinFriend(); }, UITheme.Good); }
        /// <summary>7.7: what can be played together in an online game.</summary>
        void BuildOnline()
        {
            if (!NetSession.Playing) { AddInfo(NetSession.Moving ? "Kurucu çıktı, oyun taşınıyor…" : "Bağlantı yok."); return; }
            if (OnlineFun.Busy) { AddInfo("Şu an bir oyun oynanıyor."); AddAction("OYUNDAN ÇIK", () => { OnlineFun.Quit(); Close(); }, UITheme.Bad); return; }
            AddInfo("<color=#FFFFFF>Birlikte oynayın.</color>\nBiri başlatınca herkes katılır, 9 saniye sonra başlar."); FriendFlight();
            AddAction("SAKLAMBAÇ", () => { Close(); OnlineFun.Begin(OnlineFun.Mode.Hide); }, UITheme.Violet); AddAction("HIRSIZ POLİS", () => { Close(); OnlineFun.Begin(OnlineFun.Mode.Cops); }, UITheme.Violet); AddAction("BAYRAK KAPMACA", () => { Close(); OnlineFun.Begin(OnlineFun.Mode.Flag); }, UITheme.Violet);
            if (OnlineService.I != null) foreach (RemotePlayer r in NetSession.I.Remotes) if (r != null) { OnlinePlayer who = OnlineService.I.Players.Find(x => x.Name == r.DisplayName); if (who == null || Friends.Is(who.Id)) continue; AddAction("ARKADAŞ EKLE  ·  " + Friends.Short(who.Name), () => { Friends.Add(who.Id, who.Name); GameManager.I.Notify(Friends.Short(who.Name) + " arkadaş listende.", UITheme.Good); Rebuild(); }, UITheme.Good); }
            int hp = CityPlus.Place; if (hp == 0 || hp == 2) { AddInfo("<color=#FFFFFF>Ev</color>\nBu şehirdeki ev ortak: içerideyken birbirinizi görürsünüz."); AddAction("EVİME GİT", () => { string no = BigHome.Visit(); if (no != null) GameManager.I.Notify(no, UITheme.Amber); else Close(); }, UITheme.Good); foreach (RemotePlayer r in NetSession.I.Remotes) if (r != null && !r.Watching) { ulong id = r.Id; AddAction("EVİNE ÇAĞIR  ·  " + Friends.Short(r.DisplayName), () => { NetSession.I.InviteHome(id); Close(); }, UITheme.Pink); } }
            AddInfo("Oda kuralları: " + NetSession.RuleText(NetSession.I.Rules)); if (NetSession.I.IsHost) for (int i = 0; i < NetSession.RuleNames.Length; i++) { int k = i; bool on = (NetSession.RulePick & 1 << i) != 0; AddAction((on ? "✓  " : "") + NetSession.RuleNames[i].ToUpper(SaveSlotsUI.Tr) + (on ? "  ·  AÇIK" : "  ·  KAPALI"), () => { NetSession.RulePick ^= 1 << k; Rebuild(); }, on ? UITheme.Good : UITheme.Muted); }
            AddAction(NetSession.Watching ? "OYUNA GİR" : "İZLEYİCİ OL  ·  arkadaşlarını izle", () => { Close(); if (NetSession.Watching) NetSession.I.StopWatch(); else NetSession.I.StartWatch(); }, UITheme.Violet);
            foreach (StreetRaceDef r in OnlineFun.RaceList()) { string id = r.id; AddAction("YARIŞ  ·  " + r.name, () => { Close(); OnlineFun.Begin(OnlineFun.Mode.Race, id); }, UITheme.Cyan); }
            AddInfo("<color=#FFFFFF>Soygun ekibi</color>\n" + OnlineFun.Crew()); AddAction("ŞOFÖR OL  ·  polis 15 sn geç gelir", () => { OnlineFun.Role(1); Rebuild(); }, UITheme.Amber); AddAction("KAMERACI OL  ·  dışarıdan kameraları kapat", () => { OnlineFun.Role(2); Rebuild(); }, UITheme.Amber); AddAction("KASACI OL  ·  kasa daha çabuk açılır", () => { OnlineFun.Role(3); Rebuild(); }, UITheme.Amber);
            if (OnlineFun.MyRole == 2) AddAction("KAMERALARI KAPAT  ·  90 sn", () => { Close(); OnlineFun.Cut(); }, UITheme.Good); if (OnlineFun.MyRole > 0) AddAction("EKİPTEN ÇIK", () => { OnlineFun.Role(0); Rebuild(); }, UITheme.Muted);
            AddAction("SESLİ SOHBET: " + (OnlineService.NearVoice ? "YAKINDAKİLER" : "HERKES"), () => { OnlineService.NearVoice = !OnlineService.NearVoice; Rebuild(); }, UITheme.Pink);
        }

        void BuildFriends()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null) return; if (g.OnlineMode) { BuildOnline(); return; } if (StoryMode.On) { AddInfo("Arkadaşlarını serbest oyunda çağırabilirsin."); return; }
            AddInfo("<color=#FFFFFF>Birini ara, yanına gelsin.</color>\nBirlikte yemek ye, sinemaya git, yarış. Arabana da biner."); string now = Companions.FriendState;
            foreach (string f in Companions.Friends) { string n = f; if (n == now) AddAction(n.ToUpperInvariant() + "  ·  YANINDA  ·  gönder", () => { Companions.Bye(); Rebuild(); }, UITheme.Muted); else AddAction("ARA  ·  " + n, () => { Companions.Call(n); Close(); }, UITheme.Cyan); }
            if (Companions.HasPet) { AddInfo("Evcil hayvanın: <color=#FFFFFF>" + Companions.PetName + "</color>"); AddAction("YENİ YUVA BUL  ·  " + Companions.PetName, () => { Companions.Release(); Rebuild(); }, UITheme.Bad); } else AddInfo("Evcil hayvanın yok. Sokakta bir kedi ya da köpeğin yanına yavaşça git, sahiplen.");
        }

        void TakePhoto()
        {
            string file = "WeeK VII " + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            string dir = PhotoDir; try { System.IO.Directory.CreateDirectory(dir); } catch (Exception) { dir = System.IO.Path.Combine(Application.persistentDataPath, "Photos"); System.IO.Directory.CreateDirectory(dir); }
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, file));
            if (GameManager.I != null) GameManager.I.Notify("Fotoğraf kaydedildi: " + file, UITheme.Cyan);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.8f);
        }

        void BuildSettings()
        {
            AddInfo(GameData.GameTitle + "  ·  v" + GameData.Version + "\n\n" + GInput.HelpText() + "\n\n" + WeaponModels.Credit);
            AddAction("MÜZİK: " + (GameSettings.MusicVolume > 0.4f ? "AÇIK" : "KISIK"), () => { GameSettings.MusicVolume = GameSettings.MusicVolume > 0.4f ? 0.15f : 0.7f; if (AudioManager.I != null) AudioManager.I.SetVolumes(); Rebuild(); }, UITheme.Violet);
            AddAction("YAZI BOYUTU: " + GraphicsOptions.TextSize.names[GraphicsOptions.TextSize.Index], () => { GraphicsOptions.TextSize.Index = (GraphicsOptions.TextSize.Index + 1) % 4; PlayerPrefs.Save(); Rebuild(); if (GameManager.I != null) GameManager.I.Notify("Yazılar artık bu boyda.", UITheme.Cyan); }, UITheme.Cyan);
            AddAction("RENK KÖRÜ MODU: " + (Comfort.ColorBlind ? "AÇIK" : "KAPALI"), () => { GraphicsOptions.ColorBlind.Index = 1 - GraphicsOptions.ColorBlind.Index; PlayerPrefs.Save(); Rebuild(); }, UITheme.Cyan);
            if (GInput.Mobile)
            {
                AddAction("EĞEREK SÜRÜŞ: " + GraphicsOptions.Tilt.names[GraphicsOptions.Tilt.Index], () => { GraphicsOptions.Tilt.Index = (GraphicsOptions.Tilt.Index + 1) % 4; PlayerPrefs.Save(); Rebuild(); }, UITheme.Cyan);
                AddAction("PİL TASARRUFU: " + (Comfort.Saver ? "AÇIK" : "KAPALI"), () => { GraphicsOptions.Battery.Index = 1 - GraphicsOptions.Battery.Index; PlayerPrefs.Save(); GameSettings.Apply(); Rebuild(); }, UITheme.Cyan);
            }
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

        public void Fresh() { seedMessages(); }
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
