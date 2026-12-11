using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ViceCity
{
    public partial class WeeKOS
    {
        List<AppInfo> apps;
        List<AppInfo> Apps { get { if (apps == null) BuildAppList(); return apps; } }
        AppInfo App(string id) { foreach (AppInfo a in Apps) if (a.id == id) return a; return null; }

        void A(string id, string name, string glyph, Color c, string desc, Action<Win> build) { apps.Add(new AppInfo { id = id, name = name, glyph = glyph, color = c, desc = desc, build = build }); }

        void BuildAppList()
        {
            apps = new List<AppInfo>();
            A("browser", "WeeK Tarayıcı", "◎", new Color(0.2f, 0.55f, 1f), "Gerçek internette gez", BuildBrowser);
            A("files", "Dosyalar", "▣", new Color(1f, 0.7f, 0.25f), "Dosya gezgini", w => BuildFiles(w, "/Kullanıcı"));
            A("trash", "Çöp Kutusu", "♲", new Color(0.55f, 0.6f, 0.7f), "Silinen dosyalar", BuildTrash);
            A("notepad", "Not Defteri", "✎", new Color(0.95f, 0.9f, 0.5f), "Metin düzenleyici", w => BuildNotepad(w, null));
            A("terminal", "Terminal", ">_", new Color(0.15f, 0.2f, 0.25f), "Komut satırı (help)", w => BuildTerminal(w, false));
            A("settings", "Ayarlar", "⚙", new Color(0.55f, 0.58f, 0.65f), "Sistem ayarları", BuildSettings);
            A("store", "WeeK Store", "⬇", new Color(0.3f, 0.6f, 1f), "Uygulama mağazası", BuildStore);
            A("defender", "WeeK Defender", "✓", new Color(0.2f, 0.75f, 0.45f), "Virüs koruması", BuildDefender);
            A("taskmgr", "Görev Yöneticisi", "▤", new Color(0.35f, 0.75f, 0.9f), "İşlemler ve performans", BuildTaskManager);
            A("calc", "Hesap Makinesi", "±", new Color(0.95f, 0.55f, 0.2f), "Hesapla", BuildCalc);
            A("virus", "Virüs Laboratuvarı", "☣", new Color(0.85f, 0.15f, 0.25f), "Kendi virüsünü yap (dikkat!)", BuildVirusLab);
            A("sysinfo", "Bu Bilgisayar", "ⓘ", new Color(0.45f, 0.5f, 0.95f), "Sistem bilgisi", BuildSysInfo);
            A("devmgr", "Aygıt Yöneticisi", "⌁", new Color(0.6f, 0.55f, 0.75f), "Donanımlar", BuildDevMgr);
            A("regedit", "Kayıt Defteri", "⌸", new Color(0.4f, 0.45f, 0.55f), "Tüm gizli ayarlar", BuildRegedit);
            A("welcome", "Hoş Geldin", "★", new Color(1f, 0.4f, 0.6f), "Tanıtım", BuildWelcome);
            A("snake", "Yılan", "§", new Color(0.3f, 0.85f, 0.35f), "Klasik yılan oyunu", BuildSnake);
            A("mines", "Mayın Tarlası", "✹", new Color(0.6f, 0.6f, 0.65f), "Mayınlardan kaç", BuildMines);
            A("xox", "XOX", "#", new Color(0.9f, 0.35f, 0.6f), "Bilgisayara karşı", BuildXox);
            A("paint", "WeeK Paint", "✿", new Color(1f, 0.45f, 0.3f), "Çizim yap, kaydet", BuildPaint);
            A("photos", "Fotoğraflar", "▦", new Color(0.95f, 0.75f, 0.3f), "Resimlerin", BuildPhotos);
            A("weather", "Hava Durumu", "☀", new Color(0.35f, 0.7f, 1f), "Los Angeles havası", BuildWeather);
            A("clock", "Saat", "◷", new Color(0.3f, 0.3f, 0.35f), "Kronometre, zamanlayıcı", BuildClockApp);
            A("calendar", "Takvim", "▥", new Color(1f, 0.35f, 0.35f), "Bu ay", BuildCalendar);
            A("notes2", "Yapışkan Notlar", "▢", new Color(1f, 0.85f, 0.3f), "Hızlı notlar", BuildSticky);
            A("dice", "Zar & Yazı-Tura", "⚀", new Color(0.5f, 0.8f, 0.6f), "Şansını dene", BuildDice);
            A("piano", "Piyano", "♫", new Color(0.2f, 0.2f, 0.25f), "Çal", BuildPiano);
            A("stats", "Başarımlar", "★", new Color(1f, 0.75f, 0.2f), "İstatistik ve başarımlar", BuildStats);
            A("stocks", "Borsa Takip", "↗", new Color(0.3f, 0.85f, 0.6f), "L.A. Borsa", BuildStocks);
        }

        public void OpenFile(string path)
        {
            OSFile f = st.Find(path);
            if (f == null || f.trash) { Notify("Dosya bulunamadı."); return; }
            if (f.dir) { Win w = OpenApp("files"); if (w != null) BuildFiles(w, path); return; }
            string d = f.data ?? "";
            if (d.StartsWith("app:")) { OpenApp(d.Substring(4)); return; }
            if (d.StartsWith("VIRUS:"))
            {
                string type = d.Substring(6);
                if (Array.IndexOf(VirusTypes, type) >= 0) { if (Infect(type, OSState.Name(path).Replace(".exe", ""))) Notify("Bir şeyler ters gitti..."); }
                return;
            }
            if (path.EndsWith(".png")) { Win w = OpenApp("photos"); if (w != null) ShowPhoto(w, path); return; }
            if (path.EndsWith(".url")) { Win w = OpenApp("browser"); if (w != null) Navigate(d); return; }
            if (path.EndsWith(".exe") || path.EndsWith(".zip")) { Alert("Çalıştır", OSState.Name(path) + " çalıştırıldı.\nHiçbir şey olmadı. Belki de oldu?"); return; }
            Win nw = NewWindow("notepad:" + path, OSState.Name(path) + " — Not Defteri", "✎", new Color(0.95f, 0.9f, 0.5f), 900, 620);
            BuildNotepad(nw, path);
        }

        void BuildStats(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            CityLife cl = CityLife.I;
            RectTransform h = Row(content, 60); T(h, "<b>Başarımlar</b>  ·  " + (cl != null ? cl.UnlockedCount + " / " + cl.AchievementCount : "?"), 28, Fg, TextAnchor.MiddleLeft);
            if (cl == null) return;
            RectTransform s = Row(content, 330); Glass(s, "G", 0.7f, 16f); Text t = T(s, cl.StatsText(), 19, Fg); t.rectTransform.offsetMin = new Vector2(16, 10); t.rectTransform.offsetMax = new Vector2(-16, -10);
            foreach (string line in cl.AchievementLines()) { RectTransform r = Row(content, 44); T(r, line, 18, line.StartsWith("★") ? Fg : Sub, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(12, 0); }
        }

        // ------------------------------------------------------------------ welcome

        void BuildWelcome(Win w)
        {
            Text t = T(w.body, "<size=44><b>WeeKOS 2.1</b></size>\n\n" +
                "• Alttaki dock'tan uygulamaları aç, W menüsünde hepsini ara.\n" +
                "• Pencereleri başlığından sürükle; renkli noktalar: kapat / küçült / büyüt.\n" +
                "• <b>WeeK Tarayıcı</b> gerçek internete bağlanır.\n" +
                "• <b>Terminal</b>'de 'help' yaz: 60'tan fazla komut.\n" +
                "• <b>Ayarlar</b>'da 150'den fazla seçenek, <b>Kayıt Defteri</b>'nde hepsi ham hâliyle.\n" +
                "• <b>Virüs Laboratuvarı</b> ile kendi virüsünü yap (önce Defender'ı kapat!).\n" +
                "• Açılışta <b>DEL</b>: BIOS, <b>F8</b>: Kurtarma, <b>F12</b>: Önyükleme menüsü.\n" +
                "• Sistem dosyalarını silersen bilgisayar açılmaz — kurtarma menüsü seni kurtarır.\n\n" +
                "İyi eğlenceler, " + User + ".", 22, Fg);
            t.rectTransform.offsetMin = new Vector2(20, 20); t.rectTransform.offsetMax = new Vector2(-20, -10);
        }

        // ------------------------------------------------------------------ browser (real internet)

        Win browserWin;
        Text browserTitle, browserText;
        InputField browserUrl;
        RectTransform browserLinks;
        RawImage browserImage;
        ScrollRect browserScroll;
        readonly List<string> backStack = new List<string>(), fwdStack = new List<string>();
        string browserCur = "weekos://baslangic";
        Coroutine browserLoad;

        void BuildBrowser(Win w)
        {
            browserWin = w;
            w.onClose = () => { browserWin = null; if (browserLoad != null) StopCoroutine(browserLoad); };
            RectTransform bar = R(w.body, "Bar", 0, 1, 1, 1, 0, -56, 0, 0);
            float x = 0;
            Func<float, RectTransform> slot = width => { RectTransform r = R(bar, "S", 0, 0, 0, 1, x, 4, -(x + width), 4); x += width + 6; return r; };
            Btn(slot(52), "←", () => { if (backStack.Count > 0) { fwdStack.Add(browserCur); string u = backStack[backStack.Count - 1]; backStack.RemoveAt(backStack.Count - 1); Navigate(u, false); } }, null, 22);
            Btn(slot(52), "→", () => { if (fwdStack.Count > 0) { backStack.Add(browserCur); string u = fwdStack[fwdStack.Count - 1]; fwdStack.RemoveAt(fwdStack.Count - 1); Navigate(u, false); } }, null, 22);
            Btn(slot(52), "⟳", () => Navigate(browserCur, false), null, 22);
            Btn(slot(52), "⌂", () => Navigate(st.Get("browser.home", "weekos://baslangic")), null, 22);
            RectTransform ur = R(bar, "Url", 0, 0, 1, 1, x, 4, 250, 4);
            browserUrl = Field(ur, "Ara veya adres yaz", browserCur, 400, 20);
            browserUrl.onEndEdit.AddListener(v => { if (GInput.Mobile || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)) Navigate(v); });
            RectTransform go = R(bar, "Go", 1, 0, 1, 1, -244, 4, 186, 4); Btn(go, "Git", () => Navigate(browserUrl.text), Accent, 20, Color.white);
            RectTransform star = R(bar, "Star", 1, 0, 1, 1, -180, 4, 124, 4); Btn(star, "☆", () => { if (!st.D.bookmarks.Contains(browserCur)) { st.D.bookmarks.Add(browserCur); Notify("Yer imlerine eklendi."); } else { st.D.bookmarks.Remove(browserCur); Notify("Yer iminden çıkarıldı."); } }, null, 22);
            RectTransform ext = R(bar, "Ext", 1, 0, 1, 1, -118, 4, 0, 4); Btn(ext, "⇱ WeeK Browser", () => { if (browserCur.StartsWith("http")) WeekBrowser.Open(browserCur); }, null, 16);
            browserTitle = T(w.body, "", 18, Sub); SetA(browserTitle.rectTransform, 0, 1, 1, 1); browserTitle.rectTransform.offsetMin = new Vector2(8, -92); browserTitle.rectTransform.offsetMax = new Vector2(-8, -60);
            RectTransform page = R(w.body, "Page", 0, 0, 1, 1, 0, 0, 0, 96);
            Fill(page, "Bg", Dark ? new Color(0, 0, 0, 0.3f) : new Color(1, 1, 1, 0.75f), 14);
            browserLinks = Scroll(page, out browserScroll);
            Navigate(browserCur, false);
        }

        public void Navigate(string input, bool push = true)
        {
            if (browserWin == null) return;
            string url = (input ?? "").Trim();
            if (url.Length == 0) return;
            if (!url.StartsWith("weekos://") && !url.StartsWith("http://") && !url.StartsWith("https://"))
            {
                if (url.Contains(".") && !url.Contains(" ")) url = "https://" + url;
                else url = st.Get("browser.engine", "ddg") == "wiki" ? "https://tr.wikipedia.org/w/index.php?search=" + UnityWebRequest.EscapeURL(url) : "https://html.duckduckgo.com/html/?q=" + UnityWebRequest.EscapeURL(url);
            }
            if (push && browserCur != url) { backStack.Add(browserCur); fwdStack.Clear(); }
            browserCur = url;
            if (browserUrl != null) browserUrl.text = url;
            if (!st.GetB("browser.private")) { st.D.history.Add(DateTime.Now.ToString("HH:mm") + "  " + url); if (st.D.history.Count > 200) st.D.history.RemoveAt(0); }
            if (browserLoad != null) StopCoroutine(browserLoad);
            UIFactory.Clear(browserLinks);
            if (url.StartsWith("weekos://")) { InternalPage(url.Substring(9)); return; }
            if (!Online) { OfflinePage(); return; }
            browserLoad = StartCoroutine(Load(url));
        }

        void PageText(string text, int size = 19)
        {
            RectTransform r = UIFactory.Rect(browserLinks, "Txt", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text t = T(r, text, size, Fg);
            t.rectTransform.offsetMin = new Vector2(10, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
            // the label drives the row height
            VerticalLayoutGroup vl = r.gameObject.AddComponent<VerticalLayoutGroup>(); vl.childControlHeight = true; vl.childControlWidth = true; vl.padding = new RectOffset(10, 10, 4, 4);
            t.rectTransform.SetParent(r, false);
        }

        void PageLink(string label, string url)
        {
            RectTransform r = Row(browserLinks, 44);
            Button b = Btn(r, "", () => Navigate(url), new Color(Accent.r, Accent.g, Accent.b, 0.14f), 18);
            Text t = UIFactory.ButtonText(b); t.alignment = TextAnchor.MiddleLeft; t.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(Accent, Fg, Dark ? 0.35f : 0f)) + ">" + Esc(label) + "</color>";
        }

        static string Esc(string s) { return (s ?? "").Replace("<", "‹").Replace(">", "›"); }

        void InternalPage(string page)
        {
            browserTitle.text = "WeeK Tarayıcı";
            if (page == "gecmis")
            {
                PageText("<b><size=30>Geçmiş</size></b>");
                for (int i = st.D.history.Count - 1; i >= 0 && i > st.D.history.Count - 60; i--) { string h = st.D.history[i]; string u = h.Length > 7 ? h.Substring(7) : h; PageLink(h, u); }
                RectTransform r = Row(browserLinks, 48); Btn(r, "Geçmişi temizle", () => { st.D.history.Clear(); Navigate("weekos://gecmis", false); }, new Color(1, 0.3f, 0.3f, 0.4f));
                return;
            }
            if (page == "yerimleri") { PageText("<b><size=30>Yer imleri</size></b>"); foreach (string b in st.D.bookmarks) PageLink(b, b); return; }
            PageText("<size=44><b>WeeK</b> Tarayıcı</size>\n" + Clock() + "  ·  " + (Online ? "Çevrimiçi" : "Çevrimdışı") + "\nÜstteki çubuğa bir adres ya da aranacak bir şey yaz.");
            string[,] quick = { { "Wikipedia", "https://tr.m.wikipedia.org" }, { "DuckDuckGo", "https://html.duckduckgo.com/html/" }, { "Hacker News", "https://news.ycombinator.com" }, { "Saat (time.is)", "https://time.is" }, { "example.com", "https://example.com" }, { "Hava (wttr.in)", "https://wttr.in/Miami?format=4" }, { "Geçmiş", "weekos://gecmis" }, { "Yer imleri", "weekos://yerimleri" } };
            for (int i = 0; i < quick.GetLength(0); i++) PageLink("★  " + quick[i, 0], quick[i, 1]);
            foreach (string b in st.D.bookmarks) PageLink("☆  " + b, b);
        }

        void OfflinePage()
        {
            browserTitle.text = "Bağlantı yok";
            PageText("<size=60>🦖</size>\n<b><size=28>İnternet bağlantısı yok</size></b>\n\nŞunları kontrol et:\n• Ayarlar > Ağ > Wi-Fi açık mı, uçak modu kapalı mı?\n• Aygıt Yöneticisi'nde ağ kartı etkin mi?\n• BIOS > Gelişmiş > Dahili Ağ Kartı açık mı?\n• Telefonun/bilgisayarın gerçekten internete bağlı mı?");
            RectTransform r = Row(browserLinks, 50); Btn(r, "Beklerken Yılan oyna", () => { st.D.installed.Add("snake"); OpenApp("snake"); }, Accent, 20, Color.white);
        }

        IEnumerator Load(string url)
        {
            browserTitle.text = "Yükleniyor...  " + url;
            PageText("<color=#" + ColorUtility.ToHtmlStringRGB(Sub) + ">Yükleniyor...</color>");
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 20;
                req.SetRequestHeader("User-Agent", "Mozilla/5.0 (Linux; Android 13) WeeKOS/2.1 Mobile");
                yield return req.SendWebRequest();
                if (browserWin == null) yield break;
                UIFactory.Clear(browserLinks);
                if (req.result != UnityWebRequest.Result.Success)
                {
                    browserTitle.text = "Hata";
                    PageText("<b><size=28>Sayfa açılamadı</size></b>\n\n" + Esc(req.error) + "\n\n" + Esc(url));
                    yield break;
                }
                string type = req.GetResponseHeader("Content-Type") ?? "";
                byte[] data = req.downloadHandler.data;
                if (type.StartsWith("image/"))
                {
                    Texture2D tex = new Texture2D(2, 2);
                    if (tex.LoadImage(data))
                    {
                        browserTitle.text = "Resim · " + tex.width + "×" + tex.height;
                        RectTransform r = Row(browserLinks, Mathf.Min(560, tex.height));
                        RawImage ri = UIFactory.Raw(r, "Img", Color.white); ri.texture = tex;
                        AspectRatioFitter ar = ri.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
                        RectTransform s = Row(browserLinks, 48);
                        string nm = "resim_" + DateTime.Now.ToString("HHmmss") + ".png";
                        Btn(s, "İndirilenler'e kaydet", () => { st.AddFile("/Kullanıcı/İndirilenler/" + nm, false, Convert.ToBase64String(tex.EncodeToPNG())); Notify(nm + " indirildi."); });
                    }
                    yield break;
                }
                if (!type.Contains("html") && !type.Contains("text") && !type.Contains("json") && !type.Contains("xml"))
                {
                    string fname = OSState.Name(new Uri(url).AbsolutePath); if (string.IsNullOrEmpty(fname)) fname = "dosya.bin";
                    browserTitle.text = "İndirme";
                    PageText("<b>" + Esc(fname) + "</b>\n" + OSState.Bytes(data.Length) + "  ·  " + Esc(type));
                    RectTransform s = Row(browserLinks, 48);
                    Btn(s, "İndirilenler'e kaydet", () =>
                    {
                        st.AddFile("/Kullanıcı/İndirilenler/" + fname, false, "[ikili dosya, " + OSState.Bytes(data.Length) + "]");
                        Notify(fname + " indirildi.");
                        if ((fname.EndsWith(".exe") || fname.EndsWith(".apk")) && UnityEngine.Random.value < 0.35f) Infect(VirusTypes[UnityEngine.Random.Range(0, VirusTypes.Length)], "trojan_" + UnityEngine.Random.Range(10, 99), true);
                    }, Accent, 20, Color.white);
                    yield break;
                }
                string html = req.downloadHandler.text ?? "";
                RenderHtml(html, url);
            }
        }

        void RenderHtml(string html, string baseUrl)
        {
            Match tm = Regex.Match(html, "<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            string title = tm.Success ? Decode(tm.Groups[1].Value).Trim() : baseUrl;
            browserTitle.text = Esc(title) + "   ·   " + Esc(new Uri(baseUrl).Host);
            if (browserWin != null && browserWin.titleText != null) browserWin.titleText.text = "◎   <b>" + Esc(title.Length > 50 ? title.Substring(0, 50) + "…" : title) + "</b>";
            // links first collected, then the readable text
            List<KeyValuePair<string, string>> links = new List<KeyValuePair<string, string>>();
            HashSet<string> seen = new HashSet<string>();
            foreach (Match m in Regex.Matches(html, "<a\\s[^>]*href\\s*=\\s*[\"']([^\"'#]+)[\"'][^>]*>(.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                string href = Decode(m.Groups[1].Value.Trim());
                string label = Decode(Regex.Replace(m.Groups[2].Value, "<[^>]+>", " ")).Trim();
                label = Regex.Replace(label, "\\s+", " ");
                if (label.Length < 2 || href.StartsWith("javascript") || href.StartsWith("mailto")) continue;
                if (href.Contains("duckduckgo.com/l/?") && href.Contains("uddg="))
                {
                    Match u = Regex.Match(href, "uddg=([^&]+)");
                    if (u.Success) href = UnityWebRequest.UnEscapeURL(u.Groups[1].Value);
                }
                string abs;
                try { abs = new Uri(new Uri(baseUrl), href).ToString(); } catch (Exception) { continue; }
                if (seen.Contains(abs)) continue;
                seen.Add(abs);
                links.Add(new KeyValuePair<string, string>(label.Length > 90 ? label.Substring(0, 90) + "…" : label, abs));
                if (links.Count >= 70) break;
            }
            string body = html;
            body = Regex.Replace(body, "<(script|style|noscript|svg|head)[^>]*>.*?</\\1>", " ", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            body = Regex.Replace(body, "<(br|/p|/div|/h[1-6]|/li|/tr|/section|/article)[^>]*>", "\n", RegexOptions.IgnoreCase);
            body = Regex.Replace(body, "<h[1-3][^>]*>", "\n\n■ ", RegexOptions.IgnoreCase);
            body = Regex.Replace(body, "<li[^>]*>", "\n• ", RegexOptions.IgnoreCase);
            body = Regex.Replace(body, "<[^>]+>", " ");
            body = Decode(body);
            body = Regex.Replace(body, "[ \\t\\r]+", " ");
            body = Regex.Replace(body, "\\n\\s*\\n\\s*\\n+", "\n\n").Trim();
            body = Esc(body);
            // uGUI text has a vertex limit: split into chunks and cap the total
            if (body.Length > 14000) body = body.Substring(0, 14000) + "\n\n[...sayfa kısaltıldı...]";
            int textSize = Mathf.RoundToInt(st.GetF("browser.zoom", 1f) * 19);
            for (int i = 0; i < body.Length; i += 2500) PageText(body.Substring(i, Mathf.Min(2500, body.Length - i)), textSize);
            if (links.Count > 0)
            {
                PageText("<b>── Bağlantılar (" + links.Count + ") ──</b>");
                foreach (var kv in links) PageLink(kv.Key, kv.Value);
            }
            if (browserScroll != null) browserScroll.verticalNormalizedPosition = 1f;
        }

        static string Decode(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&apos;", "'");
            s = Regex.Replace(s, "&#(\\d+);", m => { int c; return int.TryParse(m.Groups[1].Value, out c) && c < 65536 ? ((char)c).ToString() : ""; });
            s = Regex.Replace(s, "&#x([0-9a-fA-F]+);", m => { try { int c = Convert.ToInt32(m.Groups[1].Value, 16); return c < 65536 ? ((char)c).ToString() : ""; } catch (Exception) { return ""; } });
            return s;
        }

        // ------------------------------------------------------------------ files

        string clipboardPath; bool clipboardCut;

        void BuildFiles(Win w, string dir)
        {
            UIFactory.Clear(w.body);
            w.titleText.text = "▣   <b>Dosyalar</b>  ·  " + dir;
            RectTransform side = R(w.body, "Side", 0, 0, 0, 1, 0, 0, -220, 0);
            Glass(side, "G", 0.6f, 16f);
            RectTransform sl = R(side, "L", 0, 0, 1, 1, 6, 6, 6, 6);
            VerticalLayoutGroup vl = sl.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 4; vl.childControlHeight = false; vl.childForceExpandHeight = false; vl.childControlWidth = true;
            string[,] places = { { "⌂ Kullanıcı", "/Kullanıcı" }, { "▭ Masaüstü", "/Kullanıcı/Masaüstü" }, { "≡ Belgeler", "/Kullanıcı/Belgeler" }, { "⬇ İndirilenler", "/Kullanıcı/İndirilenler" }, { "▦ Resimler", "/Kullanıcı/Resimler" }, { "♪ Müzik", "/Kullanıcı/Müzik" }, { "▶ Videolar", "/Kullanıcı/Videolar" }, { "◇ Programlar", "/Programlar" }, { "⚠ WeeKOS (sistem)", "/WeeKOS" }, { "◉ Kök (/)", "/" } };
            for (int i = 0; i < places.GetLength(0); i++)
            {
                string p = places[i, 1];
                RectTransform r = UIFactory.Rect(sl, "P", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); r.sizeDelta = new Vector2(0, 44);
                Btn(r, places[i, 0], () => BuildFiles(w, p), p == dir ? new Color(Accent.r, Accent.g, Accent.b, 0.4f) : new Color(1, 1, 1, 0.03f), 17);
            }
            RectTransform tr = UIFactory.Rect(sl, "P", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); tr.sizeDelta = new Vector2(0, 44);
            Btn(tr, "♲ Çöp Kutusu", () => OpenApp("trash"), new Color(1, 1, 1, 0.03f), 17);
            Text disk = T(side, "Disk: " + OSState.Bytes(st.UsedBytes) + " / " + OSState.Bytes(OSState.DiskBytes), 14, Sub, TextAnchor.LowerCenter); disk.rectTransform.offsetMin = new Vector2(4, 8);

            RectTransform tool = R(w.body, "Tool", 0, 1, 1, 1, 230, -52, 0, 0);
            HorizontalLayoutGroup hl = tool.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(tool, "↑ Üst", () => BuildFiles(w, OSState.Parent(dir)), null, 16);
            Btn(tool, "+ Klasör", () => Prompt("Yeni klasör", "Klasör adı", "Yeni Klasör", n => { if (n.Trim().Length > 0) st.AddFile(OSState.Join(dir, n.Trim()), true, ""); st.Save(); BuildFiles(w, dir); RefreshDesktopIcons(); }), null, 16);
            Btn(tool, "+ Metin", () => Prompt("Yeni dosya", "Dosya adı", "yeni.txt", n => { if (n.Trim().Length > 0) st.AddFile(OSState.Join(dir, n.Trim()), false, ""); st.Save(); BuildFiles(w, dir); RefreshDesktopIcons(); }), null, 16);
            Btn(tool, "⎘ Yapıştır", () =>
            {
                if (clipboardPath == null) { Notify("Pano boş."); return; }
                if (st.Copy(clipboardPath, dir)) { if (clipboardCut) st.Trash(clipboardPath); clipboardPath = null; st.Save(); BuildFiles(w, dir); RefreshDesktopIcons(); }
            }, null, 16);
            Btn(tool, "⟳", () => BuildFiles(w, dir), null, 16);
            RectTransform listRt = R(w.body, "List", 0, 0, 1, 1, 230, 0, 0, 58);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            List<OSFile> items = st.List(dir);
            if (items.Count == 0) { RectTransform r = Row(content, 60); T(r, "Bu klasör boş.", 18, Sub, TextAnchor.MiddleCenter); }
            foreach (OSFile f in items)
            {
                OSFile ff = f;
                RectTransform r = Row(content, 50);
                string name = OSState.Name(f.path);
                string icon = f.dir ? "<color=#FFB840>▣</color>" : f.data != null && f.data.StartsWith("VIRUS") ? "<color=#FF4040>☣</color>" : name.EndsWith(".png") ? "<color=#FFD050>▦</color>" : "≡";
                RectTransform main = R(r, "M", 0, 0, 1, 1, 0, 0, 330, 0);
                Button b = Btn(main, "", () => OpenFile(ff.path), new Color(1, 1, 1, 0.04f), 18);
                Text bt = UIFactory.ButtonText(b); bt.alignment = TextAnchor.MiddleLeft;
                bt.text = icon + "   " + Esc(name) + (f.sys ? "  <color=#FF9040>[sistem]</color>" : "") + "   <color=#" + ColorUtility.ToHtmlStringRGB(Sub) + "><size=14>" + OSState.Bytes(st.SizeOf(f)) + " · " + new DateTime(f.time).ToString("dd.MM HH:mm") + "</size></color>";
                RectTransform acts = R(r, "Acts", 1, 0, 1, 1, -326, 2, 0, 2);
                HorizontalLayoutGroup ah = acts.gameObject.AddComponent<HorizontalLayoutGroup>(); ah.spacing = 4; ah.childControlWidth = true; ah.childForceExpandWidth = true; ah.childControlHeight = true;
                Btn(acts, "Ad", () => Prompt("Yeniden adlandır", "Yeni ad", name, n => { if (!st.Rename(ff.path, n.Trim())) Notify("Ad değiştirilemedi."); st.Save(); BuildFiles(w, dir); RefreshDesktopIcons(); }), null, 14);
                Btn(acts, "Kopya", () => { clipboardPath = ff.path; clipboardCut = false; Notify("Kopyalandı: " + name); }, null, 14);
                Btn(acts, "Kes", () => { clipboardPath = ff.path; clipboardCut = true; Notify("Kesildi: " + name); }, null, 14);
                Btn(acts, "Sil", () =>
                {
                    Action del = () => { st.Trash(ff.path); st.Save(); BuildFiles(w, dir); RefreshDesktopIcons(); if (ff.sys) Notify("Sistem dosyası silindi. Yeniden başlatınca sorun çıkabilir..."); };
                    if (ff.sys || ff.path.StartsWith("/WeeKOS")) Confirm("Yönetici izni", "<b>" + name + "</b> bir sistem dosyası.\nSilersen WeeKOS açılmayabilir. Emin misin?", "Yine de sil", del, true);
                    else del();
                }, new Color(1, 0.3f, 0.3f, 0.35f), 14);
                Btn(acts, "ⓘ", () => Alert("Özellikler", "<b>" + Esc(name) + "</b>\nKonum: " + Esc(OSState.Parent(ff.path)) + "\nTür: " + (ff.dir ? "Klasör" : System.IO.Path.GetExtension(name)) + "\nBoyut: " + OSState.Bytes(st.SizeOf(ff)) + "\nDeğiştirilme: " + new DateTime(ff.time).ToString("dd.MM.yyyy HH:mm") + (ff.sys ? "\nÖznitelik: Sistem, salt okunur" : "")), null, 14);
            }
        }

        void BuildTrash(Win w)
        {
            UIFactory.Clear(w.body);
            RectTransform tool = R(w.body, "Tool", 0, 1, 1, 1, 0, -52, 0, 0);
            HorizontalLayoutGroup hl = tool.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(tool, "Çöpü boşalt", () => Confirm("Çöp Kutusu", "Tüm öğeler kalıcı olarak silinsin mi?", "Boşalt", () => { st.EmptyTrash(); st.Save(); BuildTrash(w); }, true), new Color(1, 0.3f, 0.3f, 0.4f), 18);
            Btn(tool, "Tümünü geri yükle", () => { foreach (OSFile f in st.List("/", true)) st.RestoreFromTrash(f); st.Save(); BuildTrash(w); RefreshDesktopIcons(); }, null, 18);
            RectTransform listRt = R(w.body, "List", 0, 0, 1, 1, 0, 0, 0, 58);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            List<OSFile> items = st.List("/", true);
            if (items.Count == 0) { RectTransform r = Row(content, 60); T(r, "Çöp kutusu boş.", 18, Sub, TextAnchor.MiddleCenter); }
            foreach (OSFile f in items)
            {
                OSFile ff = f;
                RectTransform r = Row(content, 50);
                Text t = T(r, (f.dir ? "▣  " : "≡  ") + Esc(OSState.Name(f.from ?? f.path)) + "   <size=14><color=#" + ColorUtility.ToHtmlStringRGB(Sub) + ">" + Esc(f.from) + "</color></size>", 18, Fg, TextAnchor.MiddleLeft);
                t.rectTransform.offsetMax = new Vector2(-260, 0);
                RectTransform b1 = R(r, "R", 1, 0, 1, 1, -250, 3, 130, 3); Btn(b1, "Geri yükle", () => { st.RestoreFromTrash(ff); st.Save(); BuildTrash(w); RefreshDesktopIcons(); }, null, 15);
                RectTransform b2 = R(r, "D", 1, 0, 1, 1, -124, 3, 0, 3); Btn(b2, "Kalıcı sil", () => { st.DeleteForever(ff.path); st.Save(); BuildTrash(w); }, new Color(1, 0.3f, 0.3f, 0.4f), 15);
            }
        }

        // ------------------------------------------------------------------ notepad

        void BuildNotepad(Win w, string path)
        {
            string text = path != null && st.Find(path) != null ? st.Find(path).data : "";
            RectTransform tool = R(w.body, "Tool", 0, 1, 1, 1, 0, -52, 0, 0);
            HorizontalLayoutGroup hl = tool.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            RectTransform er = R(w.body, "Ed", 0, 0, 1, 1, 0, 30, 0, 58);
            InputField f = Field(er, "Yazmaya başla...", text, 20000, Mathf.RoundToInt(st.GetF("notepad.size", 20)));
            f.lineType = InputField.LineType.MultiLineNewline;
            f.textComponent.alignment = TextAnchor.UpperLeft;
            f.textComponent.rectTransform.offsetMin = new Vector2(14, 10); f.textComponent.rectTransform.offsetMax = new Vector2(-14, -10);
            if (st.GetB("notepad.mono")) f.textComponent.font = mono;
            Text status = T(w.body, "", 15, Sub, TextAnchor.LowerLeft);
            Action upd = () => status.text = "  " + f.text.Length + " karakter · " + (f.text.Length == 0 ? 0 : f.text.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length) + " kelime · " + (path ?? "kaydedilmedi");
            f.onValueChanged.AddListener(_ => upd()); upd();
            string cur = path;
            Action save = () =>
            {
                if (cur == null) { Prompt("Farklı kaydet", "Dosya adı (Belgeler'e kaydedilir)", "not.txt", n => { if (n.Trim().Length == 0) return; cur = "/Kullanıcı/Belgeler/" + n.Trim(); st.AddFile(cur, false, f.text); st.Save(); Notify("Kaydedildi: " + n); upd(); }); return; }
                OSFile of = st.Find(cur);
                if (of != null && of.sys) { Notify("Sistem dosyası salt okunur."); return; }
                st.AddFile(cur, false, f.text); st.Save(); Notify("Kaydedildi."); upd();
            };
            Btn(tool, "Kaydet", save, Accent, 16, Color.white);
            Btn(tool, "Farklı kaydet", () => { cur = null; save(); }, null, 16);
            Btn(tool, "Tarih ekle", () => f.text += DateText() + " " + Clock(), null, 16);
            Btn(tool, "A+", () => { st.SetF("notepad.size", Mathf.Min(40, st.GetF("notepad.size", 20) + 2)); f.textComponent.fontSize += 2; }, null, 16);
            Btn(tool, "A-", () => { st.SetF("notepad.size", Mathf.Max(12, st.GetF("notepad.size", 20) - 2)); f.textComponent.fontSize -= 2; }, null, 16);
            Btn(tool, "Temizle", () => f.text = "", null, 16);
            if (st.GetB("notepad.autosave")) w.onClose = () => { if (cur != null) { st.AddFile(cur, false, f.text); st.Save(); } };
        }

        // ------------------------------------------------------------------ terminal

        void BuildTerminal(Win w, bool recovery)
        {
            string cwd = "/Kullanıcı";
            StringBuilder log = new StringBuilder();
            RectTransform bg = R(w.body, "Bg", 0, 0, 1, 1);
            Color tbg = TermColor(st.Get("term.color", "yeşil"));
            Fill(bg, "B", new Color(0, 0, 0, st.GetF("term.opacity", 0.85f)), 12);
            RectTransform outRt = R(w.body, "Out", 0, 0, 1, 1, 0, 56, 0, 0);
            ScrollRect sr; RectTransform content = Scroll(outRt, out sr);
            RectTransform tr = UIFactory.Rect(content, "T", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            VerticalLayoutGroup vl = tr.gameObject.AddComponent<VerticalLayoutGroup>(); vl.childControlHeight = true; vl.childControlWidth = true; vl.padding = new RectOffset(10, 10, 6, 6);
            Text outT = UIFactory.Label(tr, "Txt", "", Mathf.RoundToInt(st.GetF("term.size", 18) * TextScale), tbg, TextAnchor.UpperLeft, mono);
            outT.supportRichText = false; outT.GetComponent<Shadow>().enabled = false;
            RectTransform ir = R(w.body, "In", 0, 0, 1, 0, 0, 4, 0, -52);
            InputField input = Field(ir, "komut yaz (help)", "", 300, Mathf.RoundToInt(st.GetF("term.size", 18)));
            input.textComponent.font = mono; input.textComponent.color = tbg;
            input.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.06f, 0.95f);
            int histIdx = -1;
            Action<string> print = s => { log.AppendLine(s); string all = log.ToString(); if (all.Length > 9000) { all = all.Substring(all.Length - 9000); log.Length = 0; log.Append(all); } outT.text = all; Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; };
            print(recovery ? "WeeKOS Kurtarma Ortamı [Sürüm 2.1]\nKomutlar: sfc /scannow, bootrec /fixboot, chkdsk, restore, safemode, bios, reboot, exit" : "WeeKOS Terminal 2.1  —  'help' yaz\n");
            Action run = () =>
            {
                string line = input.text.Trim();
                input.text = "";
                if (line.Length == 0) return;
                st.D.termHistory.Add(line); if (st.D.termHistory.Count > 100) st.D.termHistory.RemoveAt(0); histIdx = -1;
                print((recovery ? "X:\\> " : User.ToLower() + "@weekos:" + cwd + "$ ") + line);
                try { cwd = Exec(line, cwd, print, w, recovery); } catch (Exception e) { print("hata: " + e.Message); }
                if (!GInput.Mobile) { input.Select(); input.ActivateInputField(); }
            };
            input.onEndEdit.AddListener(_ => { if (GInput.Mobile || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter)) run(); });
            w.tick = () =>
            {
                if (!input.isFocused || st.D.termHistory.Count == 0) return;
                if (Input.GetKeyDown(KeyCode.UpArrow)) { histIdx = histIdx < 0 ? st.D.termHistory.Count - 1 : Mathf.Max(0, histIdx - 1); input.text = st.D.termHistory[histIdx]; input.caretPosition = input.text.Length; }
                if (Input.GetKeyDown(KeyCode.DownArrow) && histIdx >= 0) { histIdx = Mathf.Min(st.D.termHistory.Count - 1, histIdx + 1); input.text = st.D.termHistory[histIdx]; input.caretPosition = input.text.Length; }
            };
            if (GInput.Mobile) { RectTransform go = R(w.body, "Go", 1, 0, 1, 0, -110, 4, 0, -52); Btn(go, "↵", run, Accent, 22, Color.white); ir.offsetMax = new Vector2(-116, ir.offsetMax.y); }
            else { input.Select(); input.ActivateInputField(); }
        }

        static Color TermColor(string n)
        {
            switch (n) { case "beyaz": return new Color(0.92f, 0.92f, 0.92f); case "amber": return new Color(1f, 0.75f, 0.2f); case "mavi": return new Color(0.4f, 0.75f, 1f); case "pembe": return new Color(1f, 0.5f, 0.8f); default: return new Color(0.35f, 1f, 0.45f); }
        }
    }
}
