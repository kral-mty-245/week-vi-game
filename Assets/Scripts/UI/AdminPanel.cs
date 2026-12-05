using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Online-only management panel (PC: hold Ctrl + A + Q + O; phone: Mimbus 7777 → PANEL).
    /// Shows every player in the session with live details (place, health, money, car, speed, wanted, platform...)
    /// and a log of who used which cheat, and runs any of the 250+ cheats or panel actions on a chosen player or on everyone.
    /// Traffic goes over NetSession's admin channel: kind 1 = cheat log, 2 = player info, 3 = command.
    /// </summary>
    public class AdminPanel : MonoBehaviour
    {
        public static AdminPanel I;
        public static bool IsOpen { get { return I != null && I.root != null && I.root.activeSelf; } }

        class Info { public string name = "Oyuncu"; public Dictionary<string, string> f = new Dictionary<string, string>(); public float seen; public readonly List<string> cheats = new List<string>(); }
        readonly Dictionary<ulong, Info> infos = new Dictionary<ulong, Info>();
        readonly List<string> log = new List<string>();
        bool hooked;
        float infoTimer;
        public static bool Frozen;
        float frozenUntil;

        GameObject root;
        RectTransform listRt, detailRt, cheatRt;
        Text detailText;
        ulong selected = ulong.MaxValue;   // MaxValue = nobody yet
        string cheatCat;
        string tab = "oyuncular";
        float refreshAt;

        public static AdminPanel Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("AdminPanel");
            DontDestroyOnLoad(go);
            I = go.AddComponent<AdminPanel>();
            return I;
        }

        static bool OnlineLive { get { return GameManager.I != null && GameManager.I.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession; } }
        static ulong Me { get { return NetSession.I != null ? NetSession.I.MyId : 0; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Ensure(); }

        void Awake() { I = this; Cheats.Used += OnLocalCheat; }

        System.Collections.IEnumerator Start()
        {
            // QA: -vcAdmin=<png> opens the panel in an online game and runs commands on the first other player
            string shot = null;
            foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("-vcAdmin=")) shot = a.Substring(9);
            if (shot == null) yield break;
            while (!OnlineLive || NetSession.I.PlayerCount < 2) yield return new WaitForSecondsRealtime(1f);
            yield return new WaitForSecondsRealtime(6f);
            Open();
            ulong other = Me; foreach (RemotePlayer rp in NetSession.I.Remotes) if (rp != null) other = rp.Id;
            selected = other; Redraw();
            Send(other, "money:777");
            int idx = Cheats.All.FindIndex(c => c.name.Contains("Asla aranma"));
            if (idx >= 0) Send(other, "c:" + idx);
            yield return new WaitForSecondsRealtime(5f);
            Redraw();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(shot);
            Debug.Log("[Admin QA] shot " + shot + " infos=" + infos.Count + " log=" + log.Count);
            yield return new WaitForSecondsRealtime(1f);
            tab = "kayit"; Redraw();
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot(shot.Replace(".png", "_log.png"));
        }
        void OnDestroy() { Cheats.Used -= OnLocalCheat; if (NetSession.I != null) NetSession.I.AdminReceived -= OnAdmin; }

        void Update()
        {
            if (!hooked && NetSession.I != null) { NetSession.I.AdminReceived += OnAdmin; hooked = true; }
            if (Frozen && Time.unscaledTime > frozenUntil) Frozen = false;
            if (!OnlineLive || !NetSession.I.IsHost) { if (IsOpen) Close(); if (!OnlineLive) return; }
            infoTimer -= Time.unscaledDeltaTime;
            if (infoTimer <= 0f) { infoTimer = 2f; BroadcastInfo(); }
            if (IsOpen && Time.unscaledTime > refreshAt) { refreshAt = Time.unscaledTime + 1f; RefreshDetail(); if (tab == "kayit") DrawLog(); }
        }

        // ------------------------------------------------------------------ network

        void BroadcastInfo()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) return;
            Vector3 p = g.Player.transform.position;
            Vehicle v = g.Player.CurrentVehicle;
            ZoneDef z = GameData.ZoneAt(MapBlips.MapPos(p, true));
            var d = new Dictionary<string, string>
            {
                { "ad", OnlineService.I != null ? OnlineService.I.MyName : "Oyuncu" },
                { "konum", z != null ? z.name : "?" },
                { "pos", p.x.ToString("0", CultureInfo.InvariantCulture) + "," + p.y.ToString("0", CultureInfo.InvariantCulture) + "," + p.z.ToString("0", CultureInfo.InvariantCulture) },
                { "can", g.Health.ToString() }, { "zirh", g.Armor.ToString() }, { "para", Mathf.RoundToInt(g.Money).ToString() },
                { "yildiz", g.Wanted.ToString() }, { "seviye", g.Level.ToString() },
                { "arac", v != null && v.def != null ? v.def.name : "yaya" }, { "hiz", v != null ? Mathf.RoundToInt(v.SpeedKmh).ToString() : "0" },
                { "olumsuz", g.GodMode ? "1" : "0" }, { "platform", Application.isMobilePlatform ? "Telefon (" + SystemInfo.deviceModel + ")" : "PC" },
                { "surum", GameData.Version }, { "fps", Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)).ToString() },
                { "bilgisayar", WeeKOS.IsOpen ? "1" : "0" }, { "donmus", Frozen ? "1" : "0" },
                { "hile", myCheats.Count.ToString() }, { "durum", g.Phase.ToString() },
            };
            List<string> parts = new List<string>();
            foreach (var kv in d) parts.Add(kv.Key + "=" + kv.Value.Replace("|", "/").Replace("=", "-"));
            string text = string.Join("|", parts.ToArray());
            NetSession.I.SendAdmin(NetSession.Everyone, 2, text);
            Store(Me, text);
        }

        void Store(ulong id, string text)
        {
            Info inf;
            if (!infos.TryGetValue(id, out inf)) { inf = new Info(); infos[id] = inf; }
            foreach (string part in text.Split('|')) { int e = part.IndexOf('='); if (e > 0) inf.f[part.Substring(0, e)] = part.Substring(e + 1); }
            string n; if (inf.f.TryGetValue("ad", out n)) inf.name = n;
            inf.seen = Time.unscaledTime;
        }

        readonly List<string> myCheats = new List<string>();

        void OnLocalCheat(string name, string by)
        {
            string entry = DateTime.Now.ToString("HH:mm") + "  " + name + (by != null ? "  (" + by + " uyguladı)" : "");
            myCheats.Add(entry);
            AddLog(MyName() + ": " + name + (by != null ? "  ← " + by : ""), Me, entry);
            if (OnlineLive) NetSession.I.SendAdmin(NetSession.Everyone, 1, name + (by != null ? "\n" + by : ""));
        }

        static string MyName() { return OnlineService.I != null ? OnlineService.I.MyName : "Sen"; }

        void AddLog(string line, ulong who, string entry)
        {
            log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + line);
            if (log.Count > 300) log.RemoveAt(0);
            Info inf;
            if (who != ulong.MaxValue && entry != null) { if (!infos.TryGetValue(who, out inf)) { inf = new Info(); infos[who] = inf; } if (who != Me) inf.cheats.Add(entry); }
        }

        string NameOf(ulong id) { Info inf; if (infos.TryGetValue(id, out inf)) return inf.name; return NetSession.I != null ? NetSession.I.NameOf(id) : "Oyuncu"; }

        void OnAdmin(ulong from, ulong to, byte kind, string text)
        {
            if (from == Me) return;
            switch (kind)
            {
                case 1:
                    {
                        string[] p = text.Split('\n');
                        string entry = DateTime.Now.ToString("HH:mm") + "  " + p[0] + (p.Length > 1 ? "  (" + p[1] + " uyguladı)" : "");
                        AddLog(NameOf(from) + ": " + p[0] + (p.Length > 1 ? "  ← " + p[1] : ""), from, entry);
                    }
                    break;
                case 2: Store(from, text); break;
                case 3: if (from == 0) RunCommand(text, NameOf(from)); break;   // host's client id is always 0
            }
        }

        /// <summary>Sends a command to a player (or Everyone); runs it locally when it targets me.</summary>
        void Send(ulong target, string cmd)
        {
            if (!OnlineLive || !NetSession.I.IsHost) return;
            if (target == Me) { RunCommand(cmd, MyName()); return; }
            NetSession.I.SendAdmin(target, 3, cmd);
            if (target == NetSession.Everyone) RunCommand(cmd, MyName());
            string label = cmd.StartsWith("c:") ? CheatName(cmd) : cmd;
            AddLog(MyName() + " → " + (target == NetSession.Everyone ? "HERKES" : NameOf(target)) + ": " + label, ulong.MaxValue, null);
            GameManager.I.Notify("Gönderildi: " + label + " → " + (target == NetSession.Everyone ? "herkes" : NameOf(target)), UITheme.Violet);
        }

        static string CheatName(string cmd)
        {
            int i; if (int.TryParse(cmd.Substring(2), out i) && i >= 0 && i < Cheats.All.Count) return Cheats.All[i].name;
            return cmd;
        }

        /// <summary>Executes a panel command on this machine (sent by `by`).</summary>
        void RunCommand(string cmd, string by)
        {
            Debug.Log("[Admin] command '" + cmd + "' from " + by);
            GameManager g = GameManager.I;
            if (g == null) return;
            if (cmd.StartsWith("c:"))
            {
                int i;
                if (int.TryParse(cmd.Substring(2), out i) && i >= 0 && i < Cheats.All.Count) Cheats.Run(Cheats.All[i], by);
                if (by != MyName()) g.Notify(by + " sana hile uyguladı: " + CheatName(cmd), UITheme.Violet);
                return;
            }
            string a = cmd, arg = "";
            int c = cmd.IndexOf(':'); if (c > 0) { a = cmd.Substring(0, c); arg = cmd.Substring(c + 1); }
            PlayerController pl = g.Player;
            string label = a;
            switch (a)
            {
                case "heal": g.HealPlayer(100); g.HealPlayer(100, true); label = "Can + zırh doldu"; break;
                case "kill": g.Health = 0; g.Die(); label = "Öldürüldün"; break;
                case "freeze": Frozen = true; frozenUntil = Time.unscaledTime + 15f; label = "15 saniye donduruldun"; break;
                case "unfreeze": Frozen = false; label = "Çözüldün"; break;
                case "tp": { Vector3 p; if (ParseVec(arg, out p)) Cheats.TeleportTo(p); label = "Işınlandın"; } break;
                case "money": { int m; if (int.TryParse(arg, out m)) { if (m >= 0) g.AddMoney(m, true); else g.SpendMoney(Mathf.Min(-m, g.Money)); } label = "Para: " + arg + "$"; } break;
                case "wanted": { int s; if (int.TryParse(arg, out s)) { if (s <= 0) g.ClearWanted(); else g.SetWanted(s); } label = arg + " yıldız"; } break;
                case "exitcar": if (pl != null) pl.ForceExitVehicle(); label = "Araçtan indirildin"; break;
                case "explode": if (pl != null && pl.CurrentVehicle != null) pl.CurrentVehicle.TakeDamage(99999f); label = "Aracın patlatıldı"; break;
                case "slap": if (pl != null) { if (pl.CurrentVehicle != null && pl.CurrentVehicle.rb != null) pl.CurrentVehicle.rb.AddForce(Vector3.up * pl.CurrentVehicle.rb.mass * 14f, ForceMode.Impulse); else Cheats.TeleportTo(pl.transform.position + Vector3.up * 25f); } label = "Havaya fırlatıldın!"; break;
                case "god": g.GodMode = !g.GodMode; label = "Ölümsüzlük " + (g.GodMode ? "açık" : "kapalı"); break;
                case "msg": label = "MESAJ: " + arg; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.6f); break;
                case "kick": label = "Oyundan atıldın"; g.Notify(by + " seni oyundan attı.", UITheme.Bad); if (NetSession.I != null) NetSession.I.Leave(); return;
                case "pc": if (WeeKOS.IsOpen) WeeKOS.I.Leave(); label = "Bilgisayardan kaldırıldın"; break;
                case "radio": if (AudioManager.I != null) AudioManager.I.RadioOff(); label = "Radyon kapatıldı"; break;
                case "car": Cheats.SpawnVehicle(arg, true); label = "Araç verildi: " + arg; break;
                case "sound": if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Horn, 1f); label = "Korna!"; break;
                default: return;
            }
            g.Notify(by + ": " + label, UITheme.Violet);
            OnLocalCheat("Panel: " + label, by != MyName() ? by : null);
        }

        static bool ParseVec(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = s.Split(',');
            if (p.Length < 3) return false;
            float x, y, z;
            if (!float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3(x, y, z); return true;
        }

        static string Vec(Vector3 p) { return p.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + p.y.ToString("0.0", CultureInfo.InvariantCulture) + "," + p.z.ToString("0.0", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ UI

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (!OnlineLive) { if (GameManager.I != null) GameManager.I.Notify("Panel sadece online oyunda açılır.", UITheme.Muted); return; }
            if (!NetSession.I.IsHost) { GameManager.I.Notify("Paneli sadece oyunu kuran kişi (host) açabilir.", UITheme.Muted); return; }
            if (GameManager.I.Phone != null && GameManager.I.PhoneOpen) GameManager.I.Phone.Close();
            if (root == null) Build();
            root.SetActive(true);
            GameManager.I.OpenModal("admin");
            if (selected == ulong.MaxValue) selected = Me;
            Redraw();
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            if (GameManager.I != null && GameManager.I.AdminOpen) GameManager.I.CloseModal();
        }

        void Build()
        {
            Canvas c = UIFactory.CreateCanvas("AdminCanvas", 950);
            DontDestroyOnLoad(c.gameObject);
            UIFactory.EnsureEventSystem();
            root = c.gameObject;
            RectTransform r = UIFactory.Full(c.transform, "Root");
            Image bg = r.gameObject.AddComponent<Image>(); bg.color = new Color(0.02f, 0.03f, 0.06f, 0.985f);
            RectTransform head = UIFactory.Rect(r, "Head", new Vector2(0, 1), Vector2.one, new Vector2(0, -80), Vector2.zero);
            UIFactory.Panel(head, "H", new Color(0.35f, 0.1f, 0.6f, 0.95f), 0);
            Text t = UIFactory.Label(head, "T", "  ⚡ <b>WeeK YÖNETİM PANELİ</b>   <size=20>online oturum</size>", 32, Color.white, TextAnchor.MiddleLeft, UITheme.Display);
            RectTransform tabs = UIFactory.Rect(head, "Tabs", new Vector2(0.45f, 0), new Vector2(1, 1), new Vector2(0, 12), new Vector2(-12, -12));
            HorizontalLayoutGroup hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            UIFactory.Button(tabs, "Oyuncular", "OYUNCULAR", () => { tab = "oyuncular"; Redraw(); }, UITheme.Cyan, 20);
            UIFactory.Button(tabs, "Log", "HİLE KAYITLARI", () => { tab = "kayit"; Redraw(); }, UITheme.Amber, 20);
            UIFactory.Button(tabs, "All", "HERKESE", () => { selected = NetSession.Everyone; tab = "oyuncular"; Redraw(); }, UITheme.Pink, 20);
            UIFactory.Button(tabs, "Close", "KAPAT ✕", Close, UITheme.Bad, 20);
            listRt = UIFactory.Rect(r, "List", Vector2.zero, new Vector2(0.24f, 1), new Vector2(12, 12), new Vector2(-6, -92));
            detailRt = UIFactory.Rect(r, "Detail", new Vector2(0.24f, 0), new Vector2(0.58f, 1), new Vector2(6, 12), new Vector2(-6, -92));
            cheatRt = UIFactory.Rect(r, "Cheats", new Vector2(0.58f, 0), Vector2.one, new Vector2(6, 12), new Vector2(-12, -92));
            if (GInput.Mobile) { listRt.anchorMax = new Vector2(0.26f, 1); detailRt.anchorMin = new Vector2(0.26f, 0); }
        }

        void Redraw()
        {
            if (root == null) return;
            UIFactory.Clear(listRt); UIFactory.Clear(detailRt); UIFactory.Clear(cheatRt);
            detailText = null;
            if (tab == "kayit") { DrawLog(); return; }
            detailRt.anchorMin = new Vector2(GInput.Mobile ? 0.26f : 0.24f, 0); detailRt.anchorMax = new Vector2(0.58f, 1); detailRt.offsetMin = new Vector2(6, 12); detailRt.offsetMax = new Vector2(-6, -92);
            DrawList(); DrawDetail(); DrawCheats();
        }

        RectTransform Row(RectTransform content, float h)
        {
            RectTransform r = UIFactory.Rect(content, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h;
            return r;
        }

        void DrawList()
        {
            UIFactory.Panel(listRt, "Bg", new Color(1, 1, 1, 0.04f), 12);
            ScrollRect sr; RectTransform content = UIFactory.ScrollList(listRt, "L", out sr);
            List<ulong> ids = new List<ulong> { Me };
            if (NetSession.I != null) foreach (RemotePlayer rp in NetSession.I.Remotes) if (rp != null && !ids.Contains(rp.Id)) ids.Add(rp.Id);
            RectTransform h = Row(content, 44);
            UIFactory.Label(h, "H", "OYUNCULAR · " + ids.Count, 20, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
            foreach (ulong id in ids)
            {
                ulong ii = id;
                Info inf; infos.TryGetValue(id, out inf);
                string sub = inf != null && inf.f.ContainsKey("konum") ? inf.f["konum"] + " · " + Get(inf, "arac") : "bilgi bekleniyor...";
                RectTransform r = Row(content, 78);
                Button b = UIFactory.Button(r, "P", "<b>" + NameOf(id) + (id == Me ? " (sen)" : "") + "</b>\n<size=16>" + sub + "  ·  " + (inf != null ? inf.cheats.Count + (id == Me ? myCheats.Count : 0) : 0) + " hile</size>", () => { selected = ii; Redraw(); }, id == selected ? UITheme.Pink : UITheme.Cyan, 20);
            }
            RectTransform all = Row(content, 60);
            UIFactory.Button(all, "All", "★ HERKES (toplu işlem)", () => { selected = NetSession.Everyone; Redraw(); }, selected == NetSession.Everyone ? UITheme.Pink : UITheme.Amber, 20);
        }

        static string Get(Info inf, string k, string def = "?") { string v; return inf != null && inf.f.TryGetValue(k, out v) ? v : def; }

        void DrawDetail()
        {
            UIFactory.Panel(detailRt, "Bg", new Color(1, 1, 1, 0.04f), 12);
            RectTransform top = UIFactory.Rect(detailRt, "Top", new Vector2(0, 0.52f), Vector2.one, new Vector2(16, 0), new Vector2(-16, -12));
            detailText = UIFactory.Label(top, "D", "", 19, UITheme.White, TextAnchor.UpperLeft);
            RefreshDetail();
            RectTransform acts = UIFactory.Rect(detailRt, "Acts", Vector2.zero, new Vector2(1, 0.52f), new Vector2(10, 10), new Vector2(-10, -4));
            GridLayoutGroup gl = acts.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(GInput.Mobile ? 200 : 196, 56); gl.spacing = new Vector2(8, 8);
            ulong t = selected;
            Action<string, string, Color> A = (label, cmd, col) => UIFactory.Button(acts, "A", label, () => Send(t, cmd), col, 17);
            A("❤ İyileştir", "heal", UITheme.Good);
            A("☠ Öldür", "kill", UITheme.Bad);
            A("❄ Dondur 15 sn", "freeze", UITheme.Cyan);
            A("☀ Çöz", "unfreeze", UITheme.Cyan);
            A("↑ Havaya fırlat", "slap", UITheme.Amber);
            A("⇩ Araçtan indir", "exitcar", UITheme.Amber);
            A("✹ Aracını patlat", "explode", UITheme.Bad);
            A("∞ Ölümsüzlük aç/kapa", "god", UITheme.Violet);
            A("+10.000$ ver", "money:10000", UITheme.Good);
            A("-5.000$ al", "money:-5000", UITheme.Bad);
            A("★★★ 3 yıldız", "wanted:3", UITheme.Amber);
            A("Aranmayı sil", "wanted:0", UITheme.Good);
            A("Radyosunu kapat", "radio", UITheme.Muted);
            A("Bilgisayardan kaldır", "pc", UITheme.Muted);
            A("Tank ver", "car:tank", UITheme.Violet);
            A("Korna çal", "sound", UITheme.Muted);
            if (t != NetSession.Everyone && t != Me)
            {
                UIFactory.Button(acts, "A", "➜ Yanına ışınlan", () => { Info inf; if (infos.TryGetValue(t, out inf)) { Vector3 p; if (ParseVec(Get(inf, "pos", ""), out p)) Cheats.TeleportTo(p + Vector3.right * 3f); } }, UITheme.Cyan, 17);
                UIFactory.Button(acts, "A", "⇦ Yanıma getir", () => { if (GameManager.I.Player != null) Send(t, "tp:" + Vec(GameManager.I.Player.transform.position + Vector3.right * 3f)); }, UITheme.Cyan, 17);
                UIFactory.Button(acts, "A", "✉ Mesaj gönder", () => Send(t, "msg:Panelden selam! 👋"), UITheme.Violet, 17);
                UIFactory.Button(acts, "A", "⛔ Oyundan at", () => Send(t, "kick"), UITheme.Bad, 17);
            }
            else if (t == NetSession.Everyone)
            {
                UIFactory.Button(acts, "A", "⇦ Herkesi yanıma getir", () => { if (GameManager.I.Player != null) Send(t, "tp:" + Vec(GameManager.I.Player.transform.position + Vector3.right * 4f)); }, UITheme.Cyan, 17);
                UIFactory.Button(acts, "A", "✉ Herkese mesaj", () => Send(t, "msg:Herkese selam! 👋"), UITheme.Violet, 17);
            }
        }

        void RefreshDetail()
        {
            if (detailText == null) return;
            if (selected == NetSession.Everyone)
            {
                detailText.text = "<size=30><b>HERKES</b></size>\n\nSeçtiğin işlem ve hileler oturumdaki <b>tüm oyunculara</b> (sana da) aynı anda uygulanır.\n\nOyuncu sayısı: " + (NetSession.I != null ? NetSession.I.PlayerCount : 1);
                return;
            }
            Info inf; infos.TryGetValue(selected, out inf);
            List<string> cl = selected == Me ? myCheats : inf != null ? inf.cheats : new List<string>();
            string last = "";
            for (int i = cl.Count - 1; i >= 0 && i >= cl.Count - 6; i--) last += "\n   • " + cl[i];
            float ago = inf != null ? Time.unscaledTime - inf.seen : 999f;
            detailText.text = "<size=30><b>" + NameOf(selected) + "</b></size>" + (selected == Me ? "  (sen)" : "") + "   <size=16><color=#" + (ago < 5 ? "4EE38E>● bağlı" : "FF4A5C>● bilgi gelmiyor") + "</color></size>\n" +
                "📍 Konum: <b>" + Get(inf, "konum") + "</b>   <size=15>(" + Get(inf, "pos") + ")</size>\n" +
                "❤ Can " + Get(inf, "can") + "   🛡 Zırh " + Get(inf, "zirh") + "   $ " + Get(inf, "para") + "   ★ " + Get(inf, "yildiz") + "   Sv " + Get(inf, "seviye") + "\n" +
                "🚗 " + Get(inf, "arac") + "  ·  " + Get(inf, "hiz") + " km/s   " + (Get(inf, "olumsuz") == "1" ? "<color=#C080FF>∞ ölümsüz</color>   " : "") + (Get(inf, "donmus") == "1" ? "<color=#58B8FF>❄ donmuş</color>   " : "") + (Get(inf, "bilgisayar") == "1" ? "💻 bilgisayarda" : "") + "\n" +
                "📱 " + Get(inf, "platform") + "  ·  sürüm " + Get(inf, "surum") + "  ·  " + Get(inf, "fps") + " FPS\n" +
                "<color=#FFBB40>Kullandığı hileler: " + cl.Count + "</color>" + (last.Length > 0 ? last : "\n   (henüz yok)");
        }

        void DrawCheats()
        {
            UIFactory.Panel(cheatRt, "Bg", new Color(1, 1, 1, 0.04f), 12);
            ScrollRect sr; RectTransform content = UIFactory.ScrollList(cheatRt, "C", out sr);
            List<Cheats.Cheat> all = Cheats.All;
            string target = selected == NetSession.Everyone ? "HERKESE" : NameOf(selected).ToUpperInvariant();
            RectTransform h = Row(content, 54);
            UIFactory.Label(h, "H", "<b>" + all.Count + " HİLE</b> → " + target + (cheatCat != null ? "   <size=16>(" + cheatCat + ")</size>" : ""), 20, UITheme.Amber, TextAnchor.MiddleLeft, UITheme.Display);
            if (cheatCat == null)
            {
                foreach (string cat in Cheats.Categories)
                {
                    string cc = cat; int n = 0; foreach (var ch in all) if (ch.cat == cat) n++;
                    RectTransform r = Row(content, 56);
                    UIFactory.Button(r, "Cat", cat + "   <color=#54657A>" + n + "</color>", () => { cheatCat = cc; UIFactory.Clear(cheatRt); DrawCheats(); }, UITheme.Violet, 19);
                }
                return;
            }
            RectTransform back = Row(content, 52);
            UIFactory.Button(back, "Back", "◄ Kategoriler", () => { cheatCat = null; UIFactory.Clear(cheatRt); DrawCheats(); }, UITheme.Muted, 18);
            ulong t = selected;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].cat != cheatCat) continue;
                int idx = i;
                RectTransform r = Row(content, 52);
                UIFactory.Button(r, "Ch", all[i].name, () => Send(t, "c:" + idx), all[i].state != null ? UITheme.Amber : UITheme.Violet, 18);
            }
        }

        void DrawLog()
        {
            UIFactory.Clear(listRt); UIFactory.Clear(detailRt); UIFactory.Clear(cheatRt);
            RectTransform area = detailRt;
            detailRt.anchorMin = Vector2.zero; detailRt.anchorMax = Vector2.one; detailRt.offsetMin = new Vector2(12, 12); detailRt.offsetMax = new Vector2(-12, -92);
            UIFactory.Panel(area, "Bg", new Color(1, 1, 1, 0.04f), 12);
            ScrollRect sr; RectTransform content = UIFactory.ScrollList(area, "L", out sr);
            RectTransform h = Row(content, 50);
            UIFactory.Label(h, "H", "<b>HİLE KAYITLARI</b>  ·  " + log.Count + " olay   <size=16>(kim, ne zaman, hangi hileyi kullandı / kime uyguladı)</size>", 22, UITheme.Amber, TextAnchor.MiddleLeft, UITheme.Display);
            if (log.Count == 0) { RectTransform r = Row(content, 44); UIFactory.Label(r, "E", "Henüz kayıt yok.", 18, UITheme.Muted, TextAnchor.MiddleLeft); }
            for (int i = log.Count - 1; i >= 0 && i >= log.Count - 120; i--) { RectTransform r = Row(content, 36); UIFactory.Label(r, "L", log[i], 18, UITheme.White, TextAnchor.MiddleLeft); }
            RectTransform back = Row(content, 54);
            UIFactory.Button(back, "Back", "◄ Oyunculara dön", () => { tab = "oyuncular"; Redraw(); }, UITheme.Cyan, 18);
        }
    }
}
