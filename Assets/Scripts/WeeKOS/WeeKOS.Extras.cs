using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    public partial class WeeKOS
    {
        // ------------------------------------------------------------------ expression evaluator (calculator / terminal)

        static bool TryEvalExpr(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Replace("×", "*").Replace("÷", "/").Replace(",", ".").Replace(" ", "");
            int i = 0;
            try { v = ParseSum(s, ref i); return i == s.Length && !double.IsNaN(v) && !double.IsInfinity(v); }
            catch (Exception) { return false; }
        }
        static double ParseSum(string s, ref int i)
        {
            double v = ParseProd(s, ref i);
            while (i < s.Length && (s[i] == '+' || s[i] == '-')) { char o = s[i++]; double r = ParseProd(s, ref i); v = o == '+' ? v + r : v - r; }
            return v;
        }
        static double ParseProd(string s, ref int i)
        {
            double v = ParsePow(s, ref i);
            while (i < s.Length && (s[i] == '*' || s[i] == '/' || s[i] == '%')) { char o = s[i++]; double r = ParsePow(s, ref i); v = o == '*' ? v * r : o == '/' ? v / r : v % r; }
            return v;
        }
        static double ParsePow(string s, ref int i)
        {
            double v = ParseUnary(s, ref i);
            if (i < s.Length && s[i] == '^') { i++; v = Math.Pow(v, ParsePow(s, ref i)); }
            return v;
        }
        static double ParseUnary(string s, ref int i)
        {
            if (i < s.Length && s[i] == '-') { i++; return -ParseUnary(s, ref i); }
            if (i < s.Length && s[i] == '+') { i++; return ParseUnary(s, ref i); }
            if (i < s.Length && s[i] == '(') { i++; double v = ParseSum(s, ref i); if (i < s.Length && s[i] == ')') i++; return v; }
            int st0 = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            if (st0 == i) throw new FormatException();
            return double.Parse(s.Substring(st0, i - st0), System.Globalization.CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ virus lab

        void BuildVirusLab(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            RectTransform h = Row(content, 110);
            T(h, "<b>☣ Virüs Laboratuvarı</b>\n<size=16>Kendi virüsünü yaz ve çalıştır. Sadece bu bilgisayarı etkiler (oyunun kendisine dokunmaz).\nÖnce WeeK Defender'da gerçek zamanlı korumayı kapat. Temizlemek: Defender taraması, 'cure' komutu veya Kurtarma > Sistem Geri Yükleme.</size>", 28, Fg, TextAnchor.MiddleLeft);
            RectTransform nr = Row(content, 56);
            InputField name = Field(nr, "Virüs adı", "virus_" + UnityEngine.Random.Range(100, 999), 24, 20);
            for (int i = 0; i < VirusTypes.Length; i++)
            {
                string type = VirusTypes[i];
                bool running = VirusRunning(type);
                RectTransform r = Row(content, 76);
                Glass(r, "G", 0.7f, 16f);
                T(r, "<b>" + VirusTypeNames[i] + "</b>" + (running ? "  <color=#FF5050>● çalışıyor</color>" : "") + "\n<size=15>" + VirusTypeDesc[i] + "</size>", 19, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(16, 0);
                RectTransform b = R(r, "B", 1, 0.5f, 1, 0.5f, -330, -24, 170, -24);
                Btn(b, "Çalıştır", () => { if (Infect(type, string.IsNullOrEmpty(name.text) ? type : name.text.Trim())) Notify("☣ " + name.text + " serbest bırakıldı."); BuildVirusLab(w); }, new Color(0.85f, 0.15f, 0.25f), 17, Color.white);
                RectTransform b2 = R(r, "F", 1, 0.5f, 1, 0.5f, -164, -24, 12, -24);
                Btn(b2, "Dosya yap", () => { st.AddFile("/Kullanıcı/Masaüstü/" + (string.IsNullOrEmpty(name.text) ? type : name.text.Trim()) + ".exe", false, "VIRUS:" + type); st.Save(); RefreshDesktopIcons(); Notify("Masaüstüne bir .exe bırakıldı. Açan yanar."); }, null, 16);
            }
            RectTransform cr = Row(content, 56);
            Btn(cr, "Hepsini temizle (antidot)", () => { CureAll(); BuildVirusLab(w); Notify("Tüm virüsler temizlendi."); }, new Color(0.2f, 0.7f, 0.4f), 20, Color.white);
        }

        // ------------------------------------------------------------------ system info / device manager / registry

        void BuildSysInfo(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            RectTransform h = Row(content, 150);
            Glass(h, "G", 0.9f, 22f);
            T(h, "<size=56><b>WeeK</b>OS</size>\nWeeKOS 2.1 Liquid · build 2611.15", 22, Fg, TextAnchor.MiddleCenter);
            string[,] rows =
            {
                { "Cihaz adı", "WEEK-PC-" + (flat + 1) }, { "Kullanıcı", User }, { "İşlemci", "WeeK Q1 Octa-Core @ " + (BiosInt("cpu.mult", 42) / 10f).ToString("0.0") + " GHz (" + (st.Bios("ht", "Açık") == "Açık" ? "16" : "8") + " iş parçacığı)" },
                { "Bellek", (st.Bios("xmp", "Kapalı") == "Kapalı" ? "16 GB DDR5-4800" : "32 GB DDR5-6400 (XMP)") }, { "Ekran kartı", "WeeK Radeon VX 7800 · 12 GB" + (st.Bios("gpu.oc", "Kapalı") != "Kapalı" ? " (" + st.Bios("gpu.oc", "") + ")" : "") },
                { "Depolama", "WeeK NVMe SSD 1 TB · " + OSState.Bytes(st.UsedBytes) + " dolu" }, { "Anakart", "WeeK VII-Z790 GAMING" }, { "BIOS", "WeeK UEFI 2.1.1 · Secure Boot " + st.Bios("secure", "Açık") },
                { "Ağ", Online ? "Wi-Fi 6E · " + st.Get("net.ssid", "Sahil_Apt_5G") : "Bağlı değil" }, { "Sıcaklık", CpuTemp().ToString("0") + " °C · Fan " + FanRpm() + " RPM" },
                { "Kurulum tarihi", new DateTime(st.D.created).ToString("dd.MM.yyyy HH:mm") }, { "Açılış sayısı", st.D.boots.ToString() }, { "Toplam açık kalma", (st.D.uptimeTotal / 60) + " dk" },
                { "Dosya", st.D.files.Count + " öğe" }, { "Virüs", ActiveVirusCount == 0 ? "yok ✓" : ActiveVirusCount + " aktif ⚠" }, { "Daire", "Sahil Apartmanı · Daire " + (flat + 1) },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                RectTransform r = Row(content, 48);
                T(r, rows[i, 0], 18, Sub, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(16, 0);
                T(r, rows[i, 1], 18, Fg, TextAnchor.MiddleRight).rectTransform.offsetMax = new Vector2(-16, 0);
            }
        }

        static readonly string[,] Devices = { { "dev.ekran", "Ekran bağdaştırıcısı", "WeeK Radeon VX 7800" }, { "dev.ses", "Ses kartı", "WeeK HD Audio" }, { "dev.ag", "Ağ bağdaştırıcısı", "WeeK Wi-Fi 6E AX211" }, { "dev.bt", "Bluetooth", "WeeK BT 5.3" }, { "dev.cam", "Kamera", "WeeK Webcam 1080p" }, { "dev.usb", "USB denetleyici", "WeeK xHCI 3.2" }, { "dev.kb", "Klavye", "WeeK Mekanik Klavye" }, { "dev.mouse", "Fare", "WeeK Oyuncu Faresi" }, { "dev.disk", "Disk", "WeeK NVMe SSD 1TB" }, { "dev.cpu", "İşlemci", "WeeK Q1 Octa-Core" }, { "dev.mic", "Mikrofon", "Dahili dizi mikrofon" }, { "dev.print", "Yazıcı", "WeeK LaserJet" } };

        void BuildDevMgr(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            RectTransform h = Row(content, 60); T(h, "<b>WEEK-PC-" + (flat + 1) + "</b>  ·  aygıtlar", 26, Fg, TextAnchor.MiddleLeft);
            for (int i = 0; i < Devices.GetLength(0); i++)
            {
                string key = Devices[i, 0], nm = Devices[i, 1];
                bool on = st.GetB(key, true);
                bool critical = key == "dev.kb" || key == "dev.mouse" || key == "dev.disk" || key == "dev.cpu" || key == "dev.ekran";
                RectTransform r = Row(content, 60);
                Glass(r, "G", 0.6f, 14f);
                T(r, (on ? "⌁ " : "<color=#FF6060>⊘ </color>") + "<b>" + nm + "</b>\n<size=15>" + Devices[i, 2] + " · sürücü 2.1." + (i * 7 % 30) + (on ? " · çalışıyor" : " · devre dışı") + "</size>", 18, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(14, 0);
                RectTransform b = R(r, "B", 1, 0.5f, 1, 0.5f, -330, -22, 170, -22);
                Btn(b, on ? "Devre dışı bırak" : "Etkinleştir", () =>
                {
                    if (critical && on) { Alert("Aygıt Yöneticisi", nm + " devre dışı bırakılamaz: sistem bu aygıt olmadan çalışamaz."); return; }
                    st.SetB(key, !on); st.Save(); TickSecond(); BuildDevMgr(w);
                }, on ? null : (Color?)Accent, 15);
                RectTransform b2 = R(r, "U", 1, 0.5f, 1, 0.5f, -164, -22, 12, -22);
                Btn(b2, "Sürücü güncelle", () => { Notify(nm + ": en iyi sürücü zaten yüklü."); }, null, 15);
            }
        }

        void BuildRegedit(Win w)
        {
            UIFactory.Clear(w.body);
            RectTransform top = R(w.body, "Top", 0, 1, 1, 1, 0, -56, 0, 0);
            InputField filter = Field(R(top, "F", 0, 0, 0.6f, 1, 0, 4, 6, 4), "Ara (anahtar)", "", 40, 18);
            Btn(R(top, "N", 0.6f, 0, 0.8f, 1, 6, 4, 6, 4), "+ Yeni değer", () => Prompt("Yeni değer", "anahtar=değer", "ozel.ayar=1", v => { int e = v.IndexOf('='); if (e > 0) { st.Set(v.Substring(0, e).Trim(), v.Substring(e + 1).Trim()); st.Save(); BuildRegedit(w); } }), null, 16);
            Btn(R(top, "B", 0.8f, 0, 1, 1, 6, 4, 0, 4), "BIOS (salt okunur)", () => { string s = ""; foreach (var kv in st.BiosCopy()) s += kv.Key + " = " + kv.Value + "\n"; Alert("HKEY_FIRMWARE", s.Length == 0 ? "(varsayılanlar)" : s); }, null, 16);
            RectTransform listRt = R(w.body, "L", 0, 0, 1, 1, 0, 0, 0, 62);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            Action fill = () =>
            {
                UIFactory.Clear(content);
                List<string> keys = new List<string>();
                foreach (SettingDef d in SettingDefs) if (d.key != null && !keys.Contains(d.key)) keys.Add(d.key);
                foreach (var kv in st.AllSettings) if (!keys.Contains(kv.Key)) keys.Add(kv.Key);
                keys.Sort();
                string q = filter.text.Trim().ToLowerInvariant();
                foreach (string k in keys)
                {
                    if (q.Length > 0 && !k.ToLowerInvariant().Contains(q)) continue;
                    if (k == "pin") continue;
                    string kk = k;
                    RectTransform r = Row(content, 48);
                    T(r, "HKEY_WEEK\\" + k, 16, Sub, TextAnchor.MiddleLeft, true).rectTransform.offsetMax = new Vector2(-420, 0);
                    InputField f = Field(R(r, "V", 1, 0, 1, 1, -410, 4, 0, 4), "(varsayılan)", st.Get(k, ""), 60, 16);
                    f.onEndEdit.AddListener(v => { st.Set(kk, v); st.Save(); ApplyLook(); });
                }
            };
            filter.onValueChanged.AddListener(_ => fill());
            fill();
        }

        // ------------------------------------------------------------------ snake

        void BuildSnake(Win w)
        {
            UIFactory.Clear(w.body);
            const int W = 24, H = 16;
            RectTransform board = R(w.body, "Board", 0, 0, 1, 1, 0, GInput.Mobile ? 170 : 40, 0, 0);
            Fill(board, "Bg", new Color(0.05f, 0.1f, 0.05f, 0.9f), 10);
            AspectRatioFitter ar = board.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = W / (float)H;
            Image[] cells = new Image[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    Image c = UIFactory.Img(board, "C", UIFactory.White, new Color(0, 0, 0, 0));
                    SetA(c.rectTransform, x / (float)W, y / (float)H, (x + 1) / (float)W, (y + 1) / (float)H);
                    c.rectTransform.offsetMin = new Vector2(1, 1); c.rectTransform.offsetMax = new Vector2(-1, -1);
                    cells[y * W + x] = c;
                }
            Text score = T(w.body, "", 20, Fg, TextAnchor.LowerLeft); score.rectTransform.offsetMin = new Vector2(8, GInput.Mobile ? 130 : 4);
            List<Vector2Int> snake = new List<Vector2Int> { new Vector2Int(5, 8), new Vector2Int(4, 8), new Vector2Int(3, 8) };
            Vector2Int dir = Vector2Int.right, next = dir;
            Vector2Int food = new Vector2Int(14, 8);
            bool dead = false; float t = 0; int pts = 0;
            int best = st.GetI("snake.best", 0);
            Action place = () => { do food = new Vector2Int(UnityEngine.Random.Range(0, W), UnityEngine.Random.Range(0, H)); while (snake.Contains(food)); };
            Action reset = () => { snake = new List<Vector2Int> { new Vector2Int(5, 8), new Vector2Int(4, 8), new Vector2Int(3, 8) }; dir = next = Vector2Int.right; dead = false; pts = 0; place(); };
            Action<Vector2Int> turn = d => { if (d + dir != Vector2Int.zero) next = d; if (dead) reset(); };
            if (GInput.Mobile)
            {
                RectTransform pad = R(w.body, "Pad", 0.3f, 0, 0.7f, 0, 0, 4, 0, -124);
                Btn(R(pad, "L", 0, 0, 0.25f, 1), "◄", () => turn(Vector2Int.left), null, 30);
                Btn(R(pad, "U", 0.25f, 0.5f, 0.75f, 1, 4, 2, 4, 0), "▲", () => turn(Vector2Int.up), null, 26);
                Btn(R(pad, "D", 0.25f, 0, 0.75f, 0.5f, 4, 0, 4, 2), "▼", () => turn(Vector2Int.down), null, 26);
                Btn(R(pad, "R", 0.75f, 0, 1, 1), "►", () => turn(Vector2Int.right), null, 30);
            }
            w.tick = () =>
            {
                if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) turn(Vector2Int.up);
                if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) turn(Vector2Int.down);
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) turn(Vector2Int.left);
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) turn(Vector2Int.right);
                t += Time.unscaledDeltaTime;
                float speed = Mathf.Max(0.055f, 0.13f - pts * 0.002f);
                if (t < speed) return;
                t = 0;
                if (!dead)
                {
                    dir = next;
                    Vector2Int head = snake[0] + dir;
                    if (head.x < 0 || head.y < 0 || head.x >= W || head.y >= H || snake.Contains(head)) { dead = true; Sfx2(global::ViceCity.Sfx.Fail, 0.5f); if (pts > best) { best = pts; st.SetI("snake.best", best); st.Save(); } }
                    else
                    {
                        snake.Insert(0, head);
                        if (head == food) { pts++; place(); Sfx2(global::ViceCity.Sfx.Pickup, 0.4f, 1.3f); } else snake.RemoveAt(snake.Count - 1);
                    }
                }
                for (int i = 0; i < cells.Length; i++) cells[i].color = new Color(0, 0, 0, 0);
                foreach (Vector2Int s in snake) cells[s.y * W + s.x].color = dead ? new Color(0.8f, 0.2f, 0.2f) : new Color(0.3f, 0.95f, 0.4f);
                cells[snake[0].y * W + snake[0].x].color = dead ? Color.red : new Color(0.7f, 1f, 0.6f);
                cells[food.y * W + food.x].color = new Color(1f, 0.3f, 0.3f);
                score.text = "Puan: " + pts + "    Rekor: " + best + (dead ? "    — Öldün! Bir yöne bas." : "");
            };
        }

        // ------------------------------------------------------------------ minesweeper

        void BuildMines(Win w)
        {
            UIFactory.Clear(w.body);
            const int N = 9, M = 10;
            bool[] mine = new bool[N * N]; bool[] open = new bool[N * N]; bool[] flag = new bool[N * N];
            bool over = false, flagMode = false, first = true;
            Button[] btns = new Button[N * N];
            RectTransform board = R(w.body, "B", 0, 0, 1, 1, 0, 0, 0, 60);
            AspectRatioFitter ar = board.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = 1;
            Text status = T(w.body, "", 20, Fg, TextAnchor.UpperLeft); status.rectTransform.offsetMin = new Vector2(10, 0);
            Button fm = null;
            Func<int, int> count = idx => { int x = idx % N, y = idx / N, c = 0; for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int nx = x + dx, ny = y + dy; if (nx >= 0 && ny >= 0 && nx < N && ny < N && mine[ny * N + nx]) c++; } return c; };
            Action redraw = null;
            Action<int> reveal = null;
            reveal = idx =>
            {
                if (open[idx] || flag[idx]) return;
                open[idx] = true;
                if (!mine[idx] && count(idx) == 0) { int x = idx % N, y = idx / N; for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { int nx = x + dx, ny = y + dy; if (nx >= 0 && ny >= 0 && nx < N && ny < N) reveal(ny * N + nx); } }
            };
            redraw = () =>
            {
                int closed = 0;
                for (int i = 0; i < N * N; i++)
                {
                    Text t = UIFactory.ButtonText(btns[i]);
                    Image img = btns[i].GetComponent<Image>();
                    if (!open[i]) closed++;
                    if (open[i] || (over && mine[i]))
                    {
                        int c = count(i);
                        t.text = mine[i] ? "✹" : c == 0 ? "" : "<color=#" + (c == 1 ? "4FA3FF" : c == 2 ? "4EE38E" : c == 3 ? "FF5A5A" : "C080FF") + ">" + c + "</color>";
                        img.color = mine[i] ? new Color(0.9f, 0.2f, 0.2f, 0.8f) : new Color(1, 1, 1, Dark ? 0.04f : 0.3f);
                    }
                    else { t.text = flag[i] ? "⚑" : ""; img.color = Dark ? new Color(1, 1, 1, 0.16f) : new Color(1, 1, 1, 0.8f); }
                }
                bool won = !over && closed == M;
                status.text = over ? "BOOM! Kaybettin — yeni oyun için tıkla." : won ? "Kazandın! 🎉" : "Mayın: " + M + "   " + (flagMode ? "[Bayrak modu]" : "");
                if (won) over = true;
            };
            RectTransform tools = R(w.body, "T", 1, 1, 1, 1, -400, -54, 0, 0);
            fm = Btn(R(tools, "F", 0, 0, 0.5f, 1, 0, 4, 4, 4), "⚑ Bayrak", () => { flagMode = !flagMode; redraw(); }, null, 18);
            GridLayoutGroup gl = board.gameObject.AddComponent<GridLayoutGroup>(); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = N; gl.spacing = new Vector2(3, 3);
            for (int i = 0; i < N * N; i++)
            {
                int ii = i;
                btns[i] = Btn(board, "", () =>
                {
                    if (over) { BuildMines(w); return; }
                    if (flagMode) { if (!open[ii]) flag[ii] = !flag[ii]; redraw(); return; }
                    if (first)
                    {
                        first = false; int placed = 0;
                        while (placed < M) { int r = UnityEngine.Random.Range(0, N * N); if (r != ii && !mine[r]) { mine[r] = true; placed++; } }
                    }
                    if (mine[ii]) { over = true; Sfx2(global::ViceCity.Sfx.Explosion, 0.4f); } else reveal(ii);
                    redraw();
                }, null, 24);
            }
            Btn(R(tools, "N", 0.5f, 0, 1, 1, 4, 4, 0, 4), "Yeni oyun", () => BuildMines(w), null, 18);
            w.tick = () => { Rect r = board.rect; float c = (Mathf.Min(r.width, r.height) - 3 * (N - 1)) / N; gl.cellSize = new Vector2(c, c); };
            redraw();
        }

        // ------------------------------------------------------------------ XOX

        void BuildXox(Win w)
        {
            UIFactory.Clear(w.body);
            int[] b = new int[9];
            bool over = false;
            int wins2 = st.GetI("xox.win", 0), loss = st.GetI("xox.loss", 0);
            Text status = T(w.body, "", 22, Fg, TextAnchor.UpperCenter);
            RectTransform board = R(w.body, "B", 0, 0, 1, 1, 0, 0, 0, 50);
            AspectRatioFitter ar = board.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = 1;
            GridLayoutGroup gl = board.gameObject.AddComponent<GridLayoutGroup>(); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3; gl.spacing = new Vector2(8, 8);
            Button[] bs = new Button[9];
            int[][] lines = { new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 }, new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 }, new[] { 0, 4, 8 }, new[] { 2, 4, 6 } };
            Func<int> winner = () => { foreach (int[] l in lines) if (b[l[0]] != 0 && b[l[0]] == b[l[1]] && b[l[1]] == b[l[2]]) return b[l[0]]; foreach (int v in b) if (v == 0) return 0; return 3; };
            Action draw = () =>
            {
                for (int i = 0; i < 9; i++) UIFactory.ButtonText(bs[i]).text = b[i] == 1 ? "<color=#4FA3FF>X</color>" : b[i] == 2 ? "<color=#FF4F8B>O</color>" : "";
                int wv = winner();
                status.text = wv == 1 ? "Kazandın! (tıkla: yeni)" : wv == 2 ? "Bilgisayar kazandı. (tıkla: yeni)" : wv == 3 ? "Berabere. (tıkla: yeni)" : "Sıra sende (X)   ·   " + wins2 + " G / " + loss + " M";
            };
            Func<int> ai = () =>
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    int who = pass == 0 ? 2 : 1;
                    foreach (int[] l in lines) { int e = -1, c = 0; foreach (int x in l) { if (b[x] == who) c++; else if (b[x] == 0) e = x; } if (c == 2 && e >= 0) return e; }
                }
                if (b[4] == 0) return 4;
                List<int> free = new List<int>(); for (int i = 0; i < 9; i++) if (b[i] == 0) free.Add(i);
                return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : -1;
            };
            for (int i = 0; i < 9; i++)
            {
                int ii = i;
                bs[i] = Btn(board, "", () =>
                {
                    if (over || winner() != 0) { BuildXox(w); return; }
                    if (b[ii] != 0) return;
                    b[ii] = 1;
                    if (winner() == 0) { int m = ai(); if (m >= 0) b[m] = 2; }
                    int wv = winner();
                    if (wv == 1) { wins2++; st.SetI("xox.win", wins2); } else if (wv == 2) { loss++; st.SetI("xox.loss", loss); }
                    if (wv != 0) { over = true; st.Save(); }
                    draw();
                }, null, 80);
            }
            w.tick = () => { Rect r = board.rect; float c = (Mathf.Min(r.width, r.height) - 16) / 3f; gl.cellSize = new Vector2(c, c); };
            draw();
        }

        // ------------------------------------------------------------------ paint / photos

        void BuildPaint(Win w)
        {
            UIFactory.Clear(w.body);
            Texture2D tex = new Texture2D(480, 300, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color[] px = new Color[480 * 300]; for (int i = 0; i < px.Length; i++) px[i] = Color.white; tex.SetPixels(px); tex.Apply();
            RectTransform canvasRt = R(w.body, "C", 0, 0, 1, 1, 0, 0, 0, 60);
            RawImage ri = UIFactory.Raw(canvasRt, "Img", Color.white); ri.texture = tex; ri.raycastTarget = true;
            AspectRatioFitter ar = ri.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = 480f / 300f;
            OSPaint pt = ri.gameObject.AddComponent<OSPaint>(); pt.tex = tex; pt.color = Color.black; pt.size = 4;
            RectTransform tools = R(w.body, "T", 0, 1, 1, 1, 0, -54, 0, 0);
            HorizontalLayoutGroup hl = tools.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Color[] cols = { Color.black, Color.white, new Color(0.95f, 0.2f, 0.2f), new Color(1f, 0.6f, 0.1f), new Color(1f, 0.9f, 0.2f), new Color(0.2f, 0.8f, 0.3f), new Color(0.2f, 0.5f, 1f), new Color(0.6f, 0.3f, 0.9f), new Color(1f, 0.4f, 0.7f), new Color(0.5f, 0.3f, 0.15f) };
            foreach (Color c in cols) { Color cc = c; Image img = Fill(tools, "Col", c, 10f); Button b = img.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => pt.color = cc); }
            Btn(tools, "İnce", () => pt.size = 2, null, 15);
            Btn(tools, "Kalın", () => pt.size = 9, null, 15);
            Btn(tools, "Silgi", () => { pt.color = Color.white; pt.size = 12; }, null, 15);
            Btn(tools, "Temizle", () => { tex.SetPixels(px); tex.Apply(); }, null, 15);
            Btn(tools, "Kaydet", () =>
            {
                string name = "resim_" + DateTime.Now.ToString("ddMM_HHmmss") + ".png";
                st.AddFile("/Kullanıcı/Resimler/" + name, false, Convert.ToBase64String(tex.EncodeToPNG())); st.Save();
                Notify("Kaydedildi: Resimler/" + name);
            }, Accent, 15, Color.white);
        }

        void BuildPhotos(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            List<OSFile> pics = st.D.files.FindAll(f => !f.trash && !f.dir && f.path.EndsWith(".png"));
            RectTransform h = Row(content, 50); T(h, "<b>Fotoğraflar</b>  ·  " + pics.Count + " resim", 24, Fg, TextAnchor.MiddleLeft);
            if (pics.Count == 0) { RectTransform r = Row(content, 60); T(r, "Henüz resim yok. WeeK Paint ile çiz ya da tarayıcıdan resim kaydet.", 18, Sub, TextAnchor.MiddleCenter); }
            foreach (OSFile f in pics) { string p = f.path; RectTransform r = Row(content, 48); Btn(r, "▦  " + p, () => ShowPhoto(w, p), null, 17); }
        }

        void ShowPhoto(Win w, string path)
        {
            UIFactory.Clear(w.body);
            OSFile f = st.Find(path);
            Texture2D tex = new Texture2D(2, 2);
            bool ok = false;
            try { ok = f != null && tex.LoadImage(Convert.FromBase64String(f.data)); } catch (Exception) { }
            RectTransform img = R(w.body, "I", 0, 0, 1, 1, 0, 0, 0, 60);
            if (ok) { RawImage ri = UIFactory.Raw(img, "R", Color.white); ri.texture = tex; AspectRatioFitter ar = ri.gameObject.AddComponent<AspectRatioFitter>(); ar.aspectMode = AspectRatioFitter.AspectMode.FitInParent; ar.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height); }
            else T(img, "Resim açılamadı.", 22, Sub, TextAnchor.MiddleCenter);
            RectTransform tools = R(w.body, "T", 0, 1, 1, 1, 0, -54, 0, 0);
            HorizontalLayoutGroup hl = tools.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(tools, "← Tüm resimler", () => BuildPhotos(w), null, 16);
            Btn(tools, "Duvar kağıdı yap (renk)", () => { if (ok) { Color c = tex.GetPixel(tex.width / 2, tex.height / 2); Notify("Duvar kağıdı rengine en yakın tema seçildi."); int best = 0; float bd = 9; for (int i = 0; i < Walls.Length; i++) { float d = Vector3.Distance(new Vector3(c.r, c.g, c.b), new Vector3(Walls[i][0].r, Walls[i][0].g, Walls[i][0].b)); if (d < bd) { bd = d; best = i; } } st.SetI("wall", best); RebuildDesktop(); } }, null, 16);
            Btn(tools, "Sil", () => { st.Trash(path); st.Save(); BuildPhotos(w); }, new Color(1, 0.3f, 0.3f, 0.35f), 16);
            Text info = T(w.body, ok ? tex.width + "×" + tex.height + " · " + OSState.Name(path) : "", 15, Sub, TextAnchor.LowerLeft);
        }

        // ------------------------------------------------------------------ small apps

        void BuildWeather(Win w)
        {
            UIFactory.Clear(w.body);
            WeatherType cur = GameManager.I != null && GameManager.I.Weather != null ? GameManager.I.Weather.Current : WeatherType.Clear;
            float h = GameManager.I != null && GameManager.I.DayNight != null ? GameManager.I.DayNight.TimeOfDay : 12f;
            int temp = Mathf.RoundToInt((WeatherSystem.Winter ? -2 : 27) + Mathf.Sin((h - 9) / 24f * Mathf.PI * 2) * 5 - (cur == WeatherType.Rain || cur == WeatherType.Storm ? 4 : 0));
            Glass(w.body, "G", 0.8f, 22f);
            T(w.body, "<size=30>Los Angeles</size>\n<size=110><b>" + temp + "°</b></size>\n<size=34>" + WeatherName(cur) + "</size>\nNem %" + (cur == WeatherType.Rain ? 88 : 64) + "  ·  Rüzgâr " + (cur == WeatherType.Storm ? 42 : 12) + " km/s  ·  UV " + (h > 10 && h < 16 && cur == WeatherType.Clear ? 9 : 2) + "\n\n" +
                "Sonraki saatler:  " + (Mathf.FloorToInt(h + 1) % 24) + ":00 " + (temp) + "°   " + (Mathf.FloorToInt(h + 3) % 24) + ":00 " + (temp - 1) + "°   " + (Mathf.FloorToInt(h + 6) % 24) + ":00 " + (temp - 3) + "°", 22, Fg, TextAnchor.MiddleCenter);
            RectTransform b = R(w.body, "Real", 0.3f, 0.03f, 0.7f, 0.12f);
            Btn(b, "Gerçek hava (internet)", () => { Win bw = OpenApp("browser"); if (bw != null) Navigate("https://wttr.in/?format=4"); }, null, 17);
        }

        void BuildClockApp(Win w)
        {
            UIFactory.Clear(w.body);
            Text big = T(w.body, "", 90, Fg, TextAnchor.UpperCenter); big.rectTransform.offsetMax = new Vector2(0, -20);
            Text sw = T(w.body, "", 46, Accent, TextAnchor.MiddleCenter, true);
            float swStart = -1, swAcc = 0; float timerEnd = -1;
            RectTransform tools = R(w.body, "T", 0, 0, 1, 0, 0, 10, 0, -64);
            HorizontalLayoutGroup hl = tools.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Btn(tools, "▶/❚❚ Kronometre", () => { if (swStart < 0) swStart = Time.unscaledTime; else { swAcc += Time.unscaledTime - swStart; swStart = -1; } }, Accent, 17, Color.white);
            Btn(tools, "Sıfırla", () => { swStart = -1; swAcc = 0; timerEnd = -1; }, null, 17);
            Btn(tools, "1 dk zamanlayıcı", () => timerEnd = Time.unscaledTime + 60, null, 17);
            Btn(tools, "5 dk zamanlayıcı", () => timerEnd = Time.unscaledTime + 300, null, 17);
            w.tick = () =>
            {
                big.text = Clock(true) + "\n<size=24>" + DateText() + "  ·  oyun saati</size>";
                float s = swAcc + (swStart >= 0 ? Time.unscaledTime - swStart : 0);
                string txt = "⏱ " + ((int)(s / 60)).ToString("00") + ":" + (s % 60).ToString("00.00");
                if (timerEnd > 0) { float left = timerEnd - Time.unscaledTime; if (left <= 0) { timerEnd = -1; Notify("⏰ Zamanlayıcı bitti!"); Sfx2(global::ViceCity.Sfx.Phone, 0.7f); } else txt += "\n⏳ " + ((int)(left / 60)).ToString("00") + ":" + ((int)(left % 60)).ToString("00"); }
                sw.text = txt;
            };
        }

        void BuildCalendar(Win w)
        {
            UIFactory.Clear(w.body);
            DateTime now = DateTime.Now; DateTime first = new DateTime(now.Year, now.Month, 1);
            T(w.body, "<b>" + Months[now.Month - 1] + " " + now.Year + "</b>", 32, Fg, TextAnchor.UpperCenter);
            RectTransform grid = R(w.body, "G", 0, 0, 1, 1, 0, 0, 0, 60);
            GridLayoutGroup gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 7; gl.spacing = new Vector2(6, 6);
            string[] dn = { "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt", "Paz" };
            foreach (string d in dn) { RectTransform c = UIFactory.Rect(grid, "D", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); T(c, d, 18, Sub, TextAnchor.MiddleCenter); }
            int offset = ((int)first.DayOfWeek + 6) % 7;
            for (int i = 0; i < offset; i++) UIFactory.Rect(grid, "E", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int days = DateTime.DaysInMonth(now.Year, now.Month);
            for (int d = 1; d <= days; d++)
            {
                int dd = d;
                string note = st.Get("cal." + now.Year + "." + now.Month + "." + d);
                Btn(grid, d + (note.Length > 0 ? "\n<size=12>•" + (note.Length > 8 ? note.Substring(0, 8) : note) + "</size>" : ""), () => Prompt("Not: " + dd + " " + Months[now.Month - 1], "Bu güne not ekle", st.Get("cal." + now.Year + "." + now.Month + "." + dd), v => { st.Set("cal." + now.Year + "." + now.Month + "." + dd, v); st.Save(); BuildCalendar(w); }), d == now.Day ? Accent : null, 20, d == now.Day ? Color.white : (Color?)null);
            }
            w.tick = () => { Rect r = grid.rect; gl.cellSize = new Vector2((r.width - 36) / 7f, Mathf.Min(90, (r.height - 40) / 7f)); };
        }

        void BuildSticky(Win w)
        {
            UIFactory.Clear(w.body);
            RectTransform grid = R(w.body, "G", 0, 0, 1, 1);
            GridLayoutGroup gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(320, 260); gl.spacing = new Vector2(14, 14);
            Color[] cols = { new Color(1f, 0.9f, 0.45f), new Color(0.6f, 0.9f, 1f), new Color(1f, 0.7f, 0.8f), new Color(0.7f, 1f, 0.7f), new Color(0.85f, 0.75f, 1f), new Color(1f, 0.8f, 0.55f) };
            for (int i = 0; i < 6; i++)
            {
                int ii = i;
                RectTransform c = UIFactory.Rect(grid, "N", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Fill(c, "Bg", cols[i], 10f);
                InputField f = UIFactory.Input(c, "F", "Not " + (i + 1) + "...", st.Get("sticky." + i), 400);
                f.lineType = InputField.LineType.MultiLineNewline; f.GetComponent<Image>().color = new Color(0, 0, 0, 0);
                f.textComponent.color = new Color(0.15f, 0.12f, 0.05f); f.textComponent.fontSize = 20; f.textComponent.alignment = TextAnchor.UpperLeft;
                f.textComponent.rectTransform.offsetMin = new Vector2(14, 10); f.textComponent.rectTransform.offsetMax = new Vector2(-14, -10);
                ((Text)f.placeholder).fontSize = 20; ((Text)f.placeholder).alignment = TextAnchor.UpperLeft;
                f.onEndEdit.AddListener(v => { st.Set("sticky." + ii, v); st.Save(); });
            }
        }

        void BuildDice(Win w)
        {
            UIFactory.Clear(w.body);
            Text res = T(w.body, "?", 120, Fg, TextAnchor.MiddleCenter);
            RectTransform tools = R(w.body, "T", 0, 0, 1, 0, 0, 10, 0, -70);
            HorizontalLayoutGroup hl = tools.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            string[] faces = { "⚀", "⚁", "⚂", "⚃", "⚄", "⚅" };
            Btn(tools, "Zar at", () => { int a = UnityEngine.Random.Range(0, 6); res.text = faces[a] + "\n<size=40>" + (a + 1) + "</size>"; }, Accent, 20, Color.white);
            Btn(tools, "İki zar", () => { int a = UnityEngine.Random.Range(0, 6), b = UnityEngine.Random.Range(0, 6); res.text = faces[a] + " " + faces[b] + "\n<size=40>" + (a + b + 2) + "</size>"; }, null, 20);
            Btn(tools, "Yazı-tura", () => res.text = UnityEngine.Random.value < 0.5f ? "YAZI" : "TURA", null, 20);
            Btn(tools, "1-100", () => res.text = UnityEngine.Random.Range(1, 101).ToString(), null, 20);
        }

        AudioSource pianoSrc;
        readonly Dictionary<int, AudioClip> pianoClips = new Dictionary<int, AudioClip>();

        void BuildPiano(Win w)
        {
            UIFactory.Clear(w.body);
            if (pianoSrc == null) { pianoSrc = gameObject.AddComponent<AudioSource>(); pianoSrc.playOnAwake = false; pianoSrc.spatialBlend = 0f; pianoSrc.ignoreListenerPause = true; }
            string[] names = { "Do", "Re", "Mi", "Fa", "Sol", "La", "Si", "Do²", "Re²", "Mi²", "Fa²", "Sol²" };
            int[] semis = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16, 17, 19 };
            KeyCode[] keys = { KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.F, KeyCode.G, KeyCode.H, KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.Semicolon, KeyCode.Quote, KeyCode.Backslash };
            RectTransform kb = R(w.body, "K", 0, 0, 1, 1, 0, 0, 0, 40);
            HorizontalLayoutGroup hl = kb.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            T(w.body, "Tuşlara dokun veya klavyede A S D F G H J K L ile çal", 17, Sub, TextAnchor.UpperCenter);
            Action<int> play = semi =>
            {
                if (!SoundOn) return;
                AudioClip c;
                if (!pianoClips.TryGetValue(semi, out c))
                {
                    int rate = 44100, len = rate * 1;
                    float f = 261.63f * Mathf.Pow(2f, semi / 12f);
                    float[] d = new float[len];
                    for (int i = 0; i < len; i++) { float t = i / (float)rate; d[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(4 * Mathf.PI * f * t) * 0.25f + Mathf.Sin(6 * Mathf.PI * f * t) * 0.1f) * Mathf.Exp(-t * 3.2f) * 0.5f; }
                    c = AudioClip.Create("note" + semi, len, 1, rate, false); c.SetData(d, 0); pianoClips[semi] = c;
                }
                pianoSrc.PlayOneShot(c, st.GetF("snd.sys", 0.8f));
            };
            for (int i = 0; i < names.Length; i++) { int s = semis[i]; Btn(kb, names[i], () => play(s), Color.white, 18, new Color(0.1f, 0.1f, 0.12f)); }
            w.tick = () => { for (int i = 0; i < keys.Length; i++) if (Input.GetKeyDown(keys[i])) play(semis[i]); };
        }

        void BuildStocks(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            RectTransform h = Row(content, 60); T(h, "<b>L.A. Borsa</b>  ·  canlı (oyun içi)", 26, Fg, TextAnchor.MiddleLeft);
            List<Text> labels = new List<Text>();
            if (GameData.Stocks != null)
                foreach (StockDef s in GameData.Stocks) { RectTransform r = Row(content, 52); Glass(r, "G", 0.6f, 12f); Text t = T(r, "", 19, Fg, TextAnchor.MiddleLeft); t.rectTransform.offsetMin = new Vector2(14, 0); labels.Add(t); }
            float next = 0;
            w.tick = () =>
            {
                if (Time.unscaledTime < next || GameData.Stocks == null) return;
                next = Time.unscaledTime + 1f;
                EconomySystem e = GameManager.I != null ? GameManager.I.Economy : null;
                for (int i = 0; i < labels.Count && i < GameData.Stocks.Count; i++)
                {
                    StockDef s = GameData.Stocks[i];
                    float p = e != null ? e.StockPrice(s.id) : 0; int own = e != null ? e.SharesOf(s.id) : 0;
                    labels[i].text = "<b>" + s.name + "</b>    " + UIFactory.Money(p) + "    <color=#" + ColorUtility.ToHtmlStringRGB(Sub) + ">" + own + " pay</color>";
                }
            };
        }
    }

    /// <summary>Draws on a texture (WeeK Paint).</summary>
    public class OSPaint : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public Texture2D tex; public Color color; public int size;
        Vector2? last;
        public void OnPointerDown(PointerEventData e) { last = null; Paint(e); }
        public void OnDrag(PointerEventData e) { Paint(e); }
        void Paint(PointerEventData e)
        {
            RectTransform rt = (RectTransform)transform;
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out lp)) return;
            Rect r = rt.rect;
            Vector2 p = new Vector2((lp.x - r.x) / r.width * tex.width, (lp.y - r.y) / r.height * tex.height);
            Vector2 from = last ?? p;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, p) / Mathf.Max(1, size * 0.5f)));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 q = Vector2.Lerp(from, p, s / (float)steps);
                for (int x = -size; x <= size; x++) for (int y = -size; y <= size; y++)
                    {
                        if (x * x + y * y > size * size) continue;
                        int px = Mathf.RoundToInt(q.x) + x, py = Mathf.RoundToInt(q.y) + y;
                        if (px >= 0 && py >= 0 && px < tex.width && py < tex.height) tex.SetPixel(px, py, color);
                    }
            }
            tex.Apply();
            last = p;
        }
    }
}

namespace ViceCity
{
    /// <summary>QA: -vcPc=&lt;folder&gt; walks through WeeKOS (POST, BIOS, recovery, desktop, apps) and screenshots each step.</summary>
    public class WeeKOSQa : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            foreach (string s in a)
                if (s.StartsWith("-vcPc="))
                {
                    GameObject go = new GameObject("WeeKOSQa");
                    DontDestroyOnLoad(go);
                    go.AddComponent<WeeKOSQa>().dir = s.Substring(6);
                }
        }

        System.Collections.IEnumerator Start()
        {
            while (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            WeeKOS os = WeeKOS.Ensure();
            os.Open(4);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcPcOs") >= 0)
            {
                for (int k = 1; k < 5; k++) { os.QaStep("os:" + k); yield return Shot("os" + k, 1.5f); os.QaStep("app:settings"); yield return Shot("os" + k + "_win", 1.5f); os.QaStep("start"); yield return Shot("os" + k + "_menu", 1.2f); }
                os.QaStep("os:0"); Application.Quit(); yield break;
            }
            yield return Shot("1_post", 1.2f);
            os.QaStep("bios"); yield return Shot("2_bios", 1f);
            os.QaStep("bios.tab1"); yield return Shot("3_bios_oc", 0.6f);
            os.QaStep("recovery"); yield return Shot("4_recovery", 1f);
            os.QaStep("desktop"); yield return Shot("5_desktop", 2f);
            os.QaStep("app:settings"); yield return Shot("6_settings", 1.5f);
            os.QaStep("app:terminal"); os.QaStep("term:neofetch"); yield return Shot("7_terminal", 1.5f);
            os.QaStep("app:browser"); os.QaStep("nav:https://example.com"); yield return Shot("8_browser", 5f);
            os.QaStep("app:files"); yield return Shot("9_files", 1.5f);
            os.QaStep("app:taskmgr"); yield return Shot("10_taskmgr", 2f);
            os.QaStep("virus"); yield return Shot("11_virus", 7f);
            os.QaStep("start"); yield return Shot("12_start", 1.5f);
            os.QaStep("lock"); yield return Shot("13_lock", 1.5f);
            os.QaStep("light"); yield return Shot("14_light", 2f);
            Debug.Log("[WeeKOS QA] done");
            Application.Quit();
        }

        System.Collections.IEnumerator Shot(string name, float wait)
        {
            yield return new WaitForSecondsRealtime(wait);
            string p = System.IO.Path.Combine(dir, name + ".png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[WeeKOS QA] " + p);
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }

    public partial class WeeKOS
    {
        /// <summary>QA driver steps (see WeeKOSQa).</summary>
        public void QaStep(string s)
        {
            if (s == "bios") OpenBiosUi();
            else if (s == "bios.tab1") { biosTab = 1; biosSel = 0; DrawBios(); }
            else if (s.StartsWith("os:")) { st.SetBios("os.index", s.Substring(3)); st.SetI("accent", UsbSystems[int.Parse(s.Substring(3))].accent); skinCache = -1; st.D.setupDone = true; st.Set("pin", ""); screen = OSScreen.Desktop; ShowDesktop(); }
            else if (s == "recovery") ShowRecovery(false);
            else if (s == "desktop") { st.D.setupDone = true; st.Set("pin", ""); ShowDesktop(); }
            else if (s.StartsWith("app:")) OpenApp(s.Substring(4));
            else if (s.StartsWith("nav:")) Navigate(s.Substring(4));
            else if (s.StartsWith("term:")) { Win w = wins.Find(x => x.id == "terminal"); if (w != null) { InputField f = w.body.GetComponentInChildren<InputField>(); f.text = s.Substring(5); string cwd = "/Kullanıcı"; Text o = null; foreach (Text t in w.body.GetComponentsInChildren<Text>()) if (t.name == "Txt") o = t; Exec(s.Substring(5), cwd, line => { if (o != null) o.text += line + "\n"; }, w, false); } }
            else if (s == "virus") { st.SetB("def.realtime", false); Infect("popup", "qa_popup"); Infect("glitch", "qa_glitch"); }
            else if (s == "start") { CureAll(); CloseAllWindows(); ToggleStart(); }
            else if (s == "lock") ShowLock();
            else if (s == "light") { st.Set("theme", "acik"); st.SetI("wall", 5); ShowDesktop(); OpenApp("settings"); }
        }
    }
}
