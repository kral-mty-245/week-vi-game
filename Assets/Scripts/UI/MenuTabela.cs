using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: the new main menu: the hanging sign, thick buttons on the left, the last story's day and money on the right, the three cities from above behind it.</summary>
    public partial class MainMenuUI
    {
        RectTransform menuRoot, left, right, bottom, page; Text tContinue, tDay, tCash, tStory, tName, tMood, tBadge, tDaily; RawImage avatar, bobber; string pageName = ""; Action pageTick; Button bContinue; GameObject badge, dailyDot;

        void BuildTabela(RectTransform root)
        {
            MenuFilm.Build(root);
            Image shade = UIFactory.Img(root, "Golge", UIFactory.Gradient(new Color(0.02f, 0.04f, 0.08f, 0.62f), new Color(0.02f, 0.04f, 0.08f, 0f), false), Color.white); SetRect(shade.rectTransform, Vector2.zero, new Vector2(0.55f, 1f), Vector2.zero, Vector2.zero);

            // ---- left: the sign and the buttons
            left = Tabela.At(root, "Sol", 0f, 0f, 760f, 1000f);
            RawImage sign = UIFactory.Raw(Tabela.At(left, "Tabela", 40f, -6f, 700f, 262f), "Resim", Color.white); sign.texture = Tabela.Pic("tabela");
            bContinue = Tabela.Btn(Tabela.At(left, "Devam", 52f, 292f, 668f, 150f), "B", -1, "", Tabela.Tone.Yellow, () => { if (SaveSystem.HasSave) OnContinue(); else PagePlay(); });
            RawImage play = Tabela.Icon(bContinue.transform, 21, Tabela.Ink); SetRect(play.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, -44f), new Vector2(114f, 44f));
            Text big = Tabela.Txt(bContinue.transform, "DEVAM ET", 64, Tabela.Ink, TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(big), 126f, 44f, 150f, 8f); tBig = big;
            tContinue = Tabela.Txt(bContinue.transform, "", 25, new Color(0.24f, 0.17f, 0.05f), TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(tContinue), 128f, 14f, 150f, 98f);
            bobber = UIFactory.Raw(bContinue.transform, "Nomi", Color.white); bobber.texture = Tabela.Pic("nomi"); SetRect(bobber.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-176f, -2f), new Vector2(-6f, 168f));

            Tabela.Btn(Tabela.At(left, "Online", 52f, 464f, 668f, 96f), "B", 0, "ONLINE", Tabela.Tone.Red, OnOnline, 46);
            Tabela.Btn(Tabela.At(left, "Yeni", 52f, 582f, 324f, 84f), "B", 1, "YENİ OYUN", Tabela.Tone.Cream, PagePlay, 34, TextAnchor.MiddleLeft);
            Tabela.Btn(Tabela.At(left, "Promo", 396f, 582f, 324f, 84f), "B", 2, "PROMO KOD", Tabela.Tone.Slate, PagePromo, 32, TextAnchor.MiddleLeft);
            Tabela.Btn(Tabela.At(left, "Kayit", 52f, 686f, 324f, 84f), "B", 4, "KAYITLAR", Tabela.Tone.Slate, OnSaves, 32, TextAnchor.MiddleLeft);
            Tabela.Btn(Tabela.At(left, "Kredi", 396f, 686f, 324f, 84f), "B", 3, "KREDİLER", Tabela.Tone.Slate, PageCredits, 32, TextAnchor.MiddleLeft);
            Tabela.Btn(Tabela.At(left, "Ayar", 52f, 790f, 324f, 84f), "B", 5, "AYARLAR", Tabela.Tone.Slate, PageSettings, 32, TextAnchor.MiddleLeft);
            Button daily = Tabela.Btn(Tabela.At(left, "Gunluk", 396f, 790f, 324f, 84f), "B", 6, "GÜNLÜK", Tabela.Tone.Slate, PageDaily, 32, TextAnchor.MiddleLeft); dailyDot = Dot(daily.transform, out tDaily, "!");
            Text ver = Tabela.Txt(Tabela.At(left, "Surum", 56f, 890f, 660f, 34f), GameData.GameTitle + "  ·  v" + GameData.Version, 20, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, false); ver.raycastTarget = false;

            // ---- right: day and money of the last story, and the player
            right = Tabela.Corner(root, "Sag", Vector2.one, 0f, 0f, 820f, 320f);
            RectTransform card = Tabela.Board(Tabela.Corner(right, "Para", Vector2.one, -36f, -36f, 420f, 240f), "Kart", Tabela.Navy);
            tDay = Tabela.Txt(card, "GÜN 1", 54, Color.white); Tabela.Fit(Tabela.Box(tDay), 16f, 156f, 16f, 10f);
            RectTransform cash = Tabela.Board(card, "Kasa", Tabela.CreamC, false); Tabela.Fit(cash, 22f, 66f, 22f, 90f); RawImage coin = Tabela.Icon(cash, 13, Color.white); SetRect(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, -28f), new Vector2(70f, 28f));
            tCash = Tabela.Txt(cash, "", 50, Tabela.Ink); Tabela.Fit(Tabela.Box(tCash), 74f, 0f, 14f, 0f); tCash.resizeTextForBestFit = true; tCash.resizeTextMinSize = 20; tCash.resizeTextMaxSize = 50;
            tStory = Tabela.Txt(card, "", 24, new Color(0.45f, 0.93f, 0.58f)); Tabela.Fit(Tabela.Box(tStory), 14f, 10f, 14f, 178f);

            RectTransform prof = Tabela.Corner(right, "Profil", Vector2.one, -472f, -36f, 340f, 104f); Button pb = Tabela.Btn(prof, "B", -1, "", Tabela.Tone.Slate, () => PageProfile(false));
            avatar = AvatarImage(pb.transform, 84f); SetRect((RectTransform)avatar.transform.parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, -42f), new Vector2(94f, 42f));
            tName = Tabela.Txt(pb.transform, "", 34, Color.white, TextAnchor.LowerLeft); Tabela.Fit(Tabela.Box(tName), 110f, 46f, 14f, 8f); tName.resizeTextForBestFit = true; tName.resizeTextMinSize = 16; tName.resizeTextMaxSize = 34;
            tMood = Tabela.Txt(pb.transform, "", 21, Tabela.Soft, TextAnchor.UpperLeft); Tabela.Fit(Tabela.Box(tMood), 110f, 10f, 14f, 58f); badge = Dot(pb.transform, out tBadge, "");

            // ---- bottom right
            bottom = Tabela.Corner(root, "Alt", new Vector2(1f, 0f), 0f, 0f, 520f, 300f); Vector2 br = new Vector2(1f, 0f);
            Button news = Tabela.Btn(Tabela.Corner(bottom, "Yenilik", br, -36f, 134f, 420f, 92f), "B", 7, "YENİLİKLER", Tabela.Tone.Cream, PageNews, 34, TextAnchor.MiddleLeft); Text nv = Tabela.Txt(news.transform, "v" + ShortVersion, 24, new Color(0.42f, 0.3f, 0.12f), TextAnchor.MiddleRight); Tabela.Fit(Tabela.Box(nv), 240f, 0f, 22f, 0f);
            Tabela.Btn(Tabela.Corner(bottom, "Krediler", br, -256f, 38f, 200f, 78f), "B", 3, "KREDİLER", Tabela.Tone.Slate, PageCredits, 25, TextAnchor.MiddleLeft);
            Tabela.Btn(Tabela.Corner(bottom, "Cikis", br, -36f, 38f, 200f, 78f), "B", 8, "ÇIKIŞ", Tabela.Tone.Red, AskQuit, 28, TextAnchor.MiddleLeft);
        }
        Text tBig;
        static string ShortVersion { get { string[] p = GameData.Version.Split('.'); return p.Length > 1 ? p[0] + "." + p[1] : GameData.Version; } }
        static GameObject Dot(Transform on, out Text t, string s)
        {
            Image i = UIFactory.Img(on, "Nokta", UIFactory.Circle, Tabela.RedC); SetRect(i.rectTransform, Vector2.one, Vector2.one, new Vector2(-24f, -22f), new Vector2(14f, 16f)); t = Tabela.Txt(i.transform, s, 24, Color.white); return i.gameObject;
        }
        void OpenTabela()
        {
            confirmModal.SetActive(false); RefreshTabela(); if (string.IsNullOrEmpty(GameSettings.ProfileName)) PageProfile(true); else AskControlsFirstTime(); if (AudioManager.I != null) AudioManager.I.StartMusic(3, 0.55f);
            string[] a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "-vcCityChoice") >= 0) PageCity(); if (Array.IndexOf(a, "-vcPlayChoice") >= 0) PagePlay(); if (Array.IndexOf(a, "-vcSlots") >= 0) OnSaves();
        }
        void AskQuit() { Ask("ÇIKIŞ", "Oyundan çıkmak istiyor musun?", "ÇIK", Tabela.Tone.Red, OnQuit); }
        void Ask(string title, string text, string yes, Tabela.Tone tone, Action act) { Confirm(title, text, yes, act); }

        /// <summary>What the menu shows of the saves; called every time it opens.</summary>
        void RefreshTabela()
        {
            if (left == null) return; bool has = SaveSystem.HasSave; GameSave last = has ? SaveSystem.Peek(SaveSystem.Latest()) : null, story = SaveSystem.Exists(SaveSystem.StorySlot) ? SaveSystem.Peek(SaveSystem.StorySlot) : null;
            tBig.text = has ? "DEVAM ET" : "OYNA"; tContinue.text = last != null ? SaveSlotsUI.Title(last) + "  ·  GÜN " + last.Day : "Hikâye ya da sandbox seç"; bobber.texture = Tabela.Pic(last != null && last.map != 3 && !(last.storyMode && last.activeChar == 1) ? "kaan" : "nomi");
            tDay.text = story != null ? "GÜN " + story.Day : "HİKÂYE"; tCash.text = story != null ? UIFactory.Money(story.money) : "—"; tStory.text = story == null ? "Henüz başlamadın" : story.storyDone ? "Hikâye tamamlandı!" : "Hikâyen %" + Progress.Percent(story) + " tamam";
            tName.text = string.IsNullOrEmpty(GameSettings.ProfileName) ? "MİSAFİR" : GameSettings.ProfileName.ToUpper(SaveSlotsUI.Tr); tMood.text = Mood(last); MenuAvatar.Put(avatar); RefreshDots();
        }
        void RefreshDots() { int n = Friends.Unread(null); badge.SetActive(n > 0); tBadge.text = n > 9 ? "9+" : n.ToString(); dailyDot.SetActive(Promo.Ready); }
        static string Read(GameSave s, string key) { if (s != null && s.progressKeys != null) { int i = s.progressKeys.IndexOf(key); if (i >= 0 && i < s.progressValues.Count) return s.progressValues[i]; } return ""; }
        /// <summary>The personality of the character of that save.</summary>
        static string Mood(GameSave s)
        {
            float v; float.TryParse(Read(s, "vcProf" + (s != null ? s.activeChar : 0)), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v); return new[] { "Psikopat", "Tehlikeli", "Normal", "Saygın", "Örnek vatandaş" }[v <= -60f ? 0 : v <= -20f ? 1 : v < 10f ? 2 : v < 40f ? 3 : 4];
        }

        void Update()
        {
            if (left == null) return; Rect r = menuRoot.rect; if (r.height < 1f) return; float k = Mathf.Min(1f, r.height / 960f, r.width / 1640f); Vector3 s = Vector3.one * k; left.localScale = right.localScale = bottom.localScale = s; if (page != null) page.GetChild(1).localScale = Vector3.one * Mathf.Min(1f, r.height / 1010f, r.width / 1560f);
            if (bobber != null) { float t = Time.unscaledTime; bobber.rectTransform.anchoredPosition = new Vector2(-91f, 83f + Mathf.Abs(Mathf.Sin(t * 2.1f)) * 7f); bobber.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.4f) * 2.5f); }
            if (page != null) { if (pageTick != null) pageTick(); if ((GInput.GetKeyDown(KeyCode.Escape) || PadSupport.CancelPressed()) && !OverlayDialog.IsOpen && !confirmModal.activeSelf && !GraphicsMenu.IsOpen && !ModMenu.IsOpen && pageBack != null) pageBack(); }
        }

        // ------------------------------------------------------------------ pages
        Action pageBack;
        /// <summary>A board over the menu with its own title and a way back.</summary>
        RectTransform Page(string name, int icon, string title, float w, float h, Action back = null)
        {
            ClosePage(); pageName = name; page = UIFactory.Full(menuRoot, "Sayfa"); Image dim = UIFactory.Panel(page, "Karart", new Color(0.02f, 0.04f, 0.08f, 0.72f), 0f).GetComponent<Image>(); dim.raycastTarget = true; pageBack = back ?? ClosePage;
            RectTransform b = Tabela.Board(page, "Pano", Tabela.Navy); b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f); b.sizeDelta = new Vector2(w, h); b.GetComponent<Image>().raycastTarget = true;
            RectTransform band = Tabela.Corner(b, "Bant", new Vector2(0f, 1f), 34f, -26f, w - 68f, 74f); RawImage i = Tabela.Icon(band, icon, Tabela.YellowC); SetRect(i.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -33f), new Vector2(66f, 33f));
            Text t = Tabela.Txt(band, title, 50, Color.white, TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(t), 82f, 0f, 200f, 0f); Tabela.Btn(Tabela.Corner(b, "Geri", Vector2.one, -30f, -30f, 176f, 64f), "B", 16, "GERİ", Tabela.Tone.Red, () => pageBack(), 28, TextAnchor.MiddleLeft);
            RectTransform body = UIFactory.Full(b, "Govde"); Tabela.Fit(body, 36f, 32f, 36f, 118f); confirmModal.transform.SetAsLastSibling(); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); return body;
        }
        void ClosePage() { if (page != null) Destroy(page.gameObject); page = null; pageTick = null; pageName = ""; if (gameObject.activeInHierarchy) RefreshTabela(); }

        static Text Para(Transform p, string s, int size, Color c, TextAnchor a = TextAnchor.UpperLeft) { Text t = UIFactory.Label(p, "Metin", s, size, c, a); t.lineSpacing = 1.15f; return t; }
        /// <summary>A line of a scroll list, with a height.</summary>
        static RectTransform Line(Transform list, float h) { RectTransform r = UIFactory.Rect(list, "Satir", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); LayoutElement e = r.gameObject.AddComponent<LayoutElement>(); e.minHeight = e.preferredHeight = h; return r; }

        // ---- new game
        void PagePlay()
        {
            RectTransform b = Page("oyna", 1, "NE OYNAMAK İSTERSİN?", 1500f, 800f); Picture(b, 0f, 0.49f, "hikaye", "HİKÂYE MODU", "Kaan ve Nomi. Büyük bir soygun, beklenmedik bir ortaklık, Ortaköy'de yeni bir hayat.", Tabela.Tone.Red, () => Fresh(SaveSystem.StorySlot, "YENİ HİKÂYE", () => { if (OnStoryStart != null) OnStoryStart(); }));
            Picture(b, 0.51f, 1f, "sandbox", "SANDBOX", "Serbest oyun. Şehrini seç, istediğini yap: işler, yarışlar, arabalar, gezinti.", Tabela.Tone.Yellow, PageCity);
        }
        void PageCity()
        {
            RectTransform b = Page("sehir", 14, "HANGİ ŞEHİR?", 1560f, 800f, PagePlay); bool n = NomiCity.Available; float w = n ? 0.32f : 0.49f, step = n ? 0.34f : 0.51f;
            Picture(b, 0f, w, "sehir_la", "LOS ANGELES", "Neon, sahil ve gökdelenler. Büyük serbest şehir.", Tabela.Tone.Yellow, () => Fresh(SaveSystem.SandboxSlot, "LOS ANGELES", () => { if (OnStart != null) OnStart(false); }));
            Picture(b, step, step + w, "sehir_ortakoy", "ORTAKÖY", "İstanbul: gerçek sokaklar, cami, köprü ve Boğaz.", Tabela.Tone.Yellow, () => Fresh(SaveSystem.SandboxSlot, "ORTAKÖY", () => { if (OnOrtakoy != null) OnOrtakoy(); }));
            if (n) Picture(b, 0.68f, 1f, "sehir_nomi", "NOMI CITY", "Yepyeni şehir: liman, sahil, lunapark, metro.", Tabela.Tone.Yellow, () => Fresh(SaveSystem.SandboxSlot, "NOMI CITY", () => { if (OnNomi != null) OnNomi(); }));
        }
        void Picture(Transform p, float x0, float x1, string pic, string title, string text, Tabela.Tone tone, Action act)
        {
            RectTransform c = UIFactory.Rect(p, "Secim", new Vector2(x0, 0f), new Vector2(x1, 1f), Vector2.zero, Vector2.zero); RectTransform frame = Tabela.Board(c, "Cerceve", Tabela.Deep); Texture2D t = Tabela.Pic(pic);
            RectTransform hold = UIFactory.Rect(frame, "Resim", new Vector2(0f, 0.38f), Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, -8f)); if (t != null) { RawImage r = UIFactory.Raw(hold, "R", Color.white); r.texture = t; r.gameObject.AddComponent<TabelaCover>(); } else { Image g = UIFactory.Img(hold, "R", UIFactory.Gradient(new Color(0.15f, 0.4f, 0.55f), new Color(0.05f, 0.1f, 0.2f)), Color.white); g.raycastTarget = false; }
            Text h = Tabela.Txt(frame, title, 50, Color.white); SetRect(Tabela.Box(h), new Vector2(0f, 0.27f), new Vector2(1f, 0.38f), new Vector2(12f, 0f), new Vector2(-12f, 0f)); h.resizeTextForBestFit = true; h.resizeTextMinSize = 24; h.resizeTextMaxSize = 50;
            Text d = Para(frame, text, 23, Tabela.Soft, TextAnchor.UpperCenter); SetRect(d.rectTransform, new Vector2(0f, 0.14f), new Vector2(1f, 0.27f), new Vector2(26f, 0f), new Vector2(-26f, 0f));
            RectTransform go = UIFactory.Rect(frame, "Git", new Vector2(0f, 0f), new Vector2(1f, 0.13f), new Vector2(24f, 22f), new Vector2(-24f, 0f)); Tabela.Btn(go, "B", 21, "BAŞLA", tone, act, 34); Button all = frame.gameObject.AddComponent<Button>(); all.transition = Selectable.Transition.None; all.navigation = new Navigation { mode = Navigation.Mode.None }; all.onClick.AddListener(() => act()); frame.GetComponent<Image>().raycastTarget = true;
        }
        void Fresh(int slot, string title, Action go)
        {
            Action run = () => { ClosePage(); if (Lobby != null) Lobby.Close(); Close(); go(); };
            if (!SaveSystem.Exists(slot)) { run(); return; } string w = slot == SaveSystem.StorySlot ? "hikâye" : "sandbox"; Ask(title, "Şu anki " + w + " oyununun yerine sıfırdan yenisi başlayacak.\nEski oyunun durur: KAYITLAR'da GERİ GETİR ile dönebilirsin.", "BAŞLA", Tabela.Tone.Yellow, run);
        }

        // ---- promo code
        void PagePromo()
        {
            RectTransform b = Page("promo", 2, "PROMO KOD", 900f, 520f); Text d = Para(b, "Elindeki kodu yaz, hediyen hikâye oyununa eklensin.", 26, Tabela.Soft, TextAnchor.UpperCenter); SetRect(d.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -50f), Vector2.zero);
            RectTransform ib = UIFactory.Rect(b, "Kutu", new Vector2(0.12f, 1f), new Vector2(0.88f, 1f), new Vector2(0f, -164f), new Vector2(0f, -74f)); InputField f = UIFactory.Input(ib, "Kod", "KODU YAZ", "", 16); f.textComponent.fontSize = 44; f.textComponent.alignment = TextAnchor.MiddleCenter; ((Text)f.placeholder).alignment = TextAnchor.MiddleCenter; f.onValidateInput = (s, i, c) => char.ToUpper(c, System.Globalization.CultureInfo.InvariantCulture);
            Text say = Tabela.Txt(b, "", 27, Color.white); SetRect(Tabela.Box(say), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 108f), new Vector2(0f, 186f)); Action use = () => { string a; bool ok = Promo.Use(f.text, out a); say.text = a; say.color = ok ? new Color(0.45f, 0.95f, 0.58f) : new Color(1f, 0.5f, 0.42f); if (ok) { f.text = ""; RefreshTabela(); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f); } };
            RectTransform go = UIFactory.Rect(b, "Git", new Vector2(0.24f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 8f), new Vector2(0f, 92f)); Tabela.Btn(go, "B", 18, "KODU KULLAN", Tabela.Tone.Yellow, use, 36); if (!GInput.Mobile) UIFactory.Focus(f); pageTick = () => { if (GInput.GetKeyDown(KeyCode.Return)) use(); };
        }

        // ---- credits, news
        void PageCredits()
        {
            RectTransform b = Page("kredi", 3, "KREDİLER", 1180f, 800f); ScrollRect sr; RectTransform l = UIFactory.ScrollList(b, "Liste", out sr);
            Action<string, string> part = (h, t) => { Text a = Tabela.Txt(Line(l, 44f), h, 32, Tabela.YellowC, TextAnchor.MiddleLeft); a.raycastTarget = false; Text d = UIFactory.Label(l, "Metin", t, 25, Color.white); d.lineSpacing = 1.15f; Text sp = UIFactory.Label(l, "Bos", " ", 8, Color.clear); sp.raycastTarget = false; };
            part("YAPAN", "Taha\nFikirler, tasarım kararları, hikâye, denemeler ve görev sesleri."); part("OYUN", "Unity 6  ·  C#  ·  URP\nŞehirler, karakterler, araçlar ve sinematikler bu oyun için yapıldı."); part("MÜZİK VE SES", "Ana menü ve sahne müzikleri oyun için bestelendi. Bazı ses efektleri CC0 kaynaklardan.");
            part("HARİTA", "Ortaköy: © OpenStreetMap katkıda bulunanlar (ODbL). Yükseklik: Mapzen / AWS Terrain Tiles."); part("KARAKTERLER VE DOKULAR", "İnsan modelleri MakeHuman (CC0) ile başladı. Bazı yüzey dokuları CC0 kaynaklardan."); part("TEKNOLOJİ", "Bu ürün NVIDIA DLSS teknolojisi içerir."); part("NOT", "Bu oyun bir hayran projesidir. GTA ya da Rockstar Games ile bağlantılı değildir.");
        }
        void PageNews()
        {
            RectTransform b = Page("yenilik", 7, "YENİLİKLER  ·  " + ShortVersion, 1180f, 800f); ScrollRect sr; RectTransform l = UIFactory.ScrollList(b, "Liste", out sr);
            foreach (KeyValuePair<string, string> n in MenuNews.Now) { Tabela.Txt(Line(l, 46f), n.Key, 31, Tabela.YellowC, TextAnchor.MiddleLeft); Text d = UIFactory.Label(l, "Metin", n.Value, 25, Color.white); d.lineSpacing = 1.15f; UIFactory.Label(l, "Bos", " ", 8, Color.clear); }
        }

        // ---- the present of the day
        void PageDaily()
        {
            RectTransform b = Page("gunluk", 6, "GÜNLÜK HEDİYE", 1240f, 560f); int have = Promo.Streak; bool ready = Promo.Ready;
            for (int i = 0; i < Promo.Gifts.Length; i++)
            {
                bool got = i < have, now = ready && i == have; float x = i / (float)Promo.Gifts.Length, x1 = (i + 1) / (float)Promo.Gifts.Length; RectTransform c = UIFactory.Rect(b, "Gun", new Vector2(x, 0.36f), new Vector2(x1, 0.94f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
                RectTransform bd = Tabela.Board(c, "B", now ? Tabela.YellowC : got ? new Color(0.1f, 0.3f, 0.2f) : Tabela.Deep); Color ink = now ? Tabela.Ink : Color.white; Text d = Tabela.Txt(bd, (i + 1) + ". GÜN", 25, ink); SetRect(Tabela.Box(d), new Vector2(0f, 0.74f), Vector2.one, Vector2.zero, Vector2.zero);
                RawImage ic = Tabela.Icon(bd, got ? 20 : 18, Color.white); SetRect(ic.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(-42f, -42f), new Vector2(42f, 42f)); Text m = Tabela.Txt(bd, UIFactory.Money(Promo.Gifts[i]), 27, ink); SetRect(Tabela.Box(m), Vector2.zero, new Vector2(1f, 0.28f), new Vector2(4f, 4f), new Vector2(-4f, 0f));
            }
            Text say = Tabela.Txt(b, ready ? "Her gün gel, hediye büyüsün." : "Bugünkü hediyeni aldın. Yarın yine gel.", 26, Tabela.Soft); SetRect(Tabela.Box(say), new Vector2(0f, 0.22f), new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero);
            RectTransform go = UIFactory.Rect(b, "Git", new Vector2(0.3f, 0f), new Vector2(0.7f, 0f), new Vector2(0f, 8f), new Vector2(0f, 84f)); Button g = Tabela.Btn(go, "B", 18, "HEDİYEYİ AL", Tabela.Tone.Yellow, () => { string s = Promo.Collect(); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f); PageDaily(); if (Confirmed != null) Confirmed(s); RefreshTabela(); }, 34); g.interactable = ready; Confirmed = s => { say.text = s; say.color = new Color(0.45f, 0.95f, 0.58f); };
        }
        Action<string> Confirmed;
    }

    /// <summary>A picture that fills its frame without being stretched.</summary>
    public class TabelaCover : MonoBehaviour
    {
        RawImage r; float last = -1f; Texture seen;
        void LateUpdate()
        {
            if (r == null) r = GetComponent<RawImage>(); if (r == null || r.texture == null) return; Rect q = r.rectTransform.rect; if (q.height < 1f) return; float a = q.width / q.height; if (a == last && seen == r.texture) return; last = a; seen = r.texture; float t = r.texture.width / (float)r.texture.height;
            r.uvRect = a > t ? new Rect(0f, (1f - t / a) * 0.5f, 1f, t / a) : new Rect((1f - a / t) * 0.5f, 0f, a / t, 1f);
        }
    }

    public static class MenuNews
    {
        public static readonly KeyValuePair<string, string>[] Now =
        {
            new KeyValuePair<string, string>("YEPYENİ ANA MENÜ", "Arkada üç şehrin kuş bakışı görüntüsü var. Eski menüyü istersen AYARLAR'dan geri açabilirsin."),
            new KeyValuePair<string, string>("ARABA GALERİSİ", "Her şehirde galeri var. Arabanı al, modifiye et, haritada aracım diye gör."),
            new KeyValuePair<string, string>("ORTAK ONLINE", "Para, yıldız, kişilik ve saat odadaki herkes için ortak."),
            new KeyValuePair<string, string>("ŞEHİRDE YENİ OYUNLAR", "Mini golf, okçuluk, karaoke, müzayede ve daha fazlası."),
            new KeyValuePair<string, string>("İKİ KAYIT", "Artık bir hikâye, bir sandbox kaydın var. Eski kayıtların silinmedi, KAYITLAR'dan geri alabilirsin."),
            new KeyValuePair<string, string>("PROMO KOD", "Menüden kodunu yaz, hediyen hikâye parana eklensin."),
            new KeyValuePair<string, string>("PROFİL", "Profil fotoğrafı, arkadaş listesi ve arkadaşlarına mesaj."),
            new KeyValuePair<string, string>("YENİ SESLER", "Görev bitince ve ölünce yeni sesler çalıyor. Ana menünün kendi tema müziği var."),
        };
    }
}
