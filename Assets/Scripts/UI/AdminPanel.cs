using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Online-only management panel (PC: hold Ctrl + A + Q + O; phone: the HİLELER tile).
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
            if (!OnlineLive || !AdminAccess.IsMe) { if (IsOpen) Close(); if (!OnlineLive) { AdminAccess.Forget(); return; } }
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
                { "yetki", AdminAccess.IsMe ? "1" : "0" },
                { "silah", g.Player.Combat != null ? g.Player.Combat.Owned.Count.ToString() : "0" },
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
                case 3:   // only the owner's devices: the signature decides
                    {
                        string cmd = AdminAccess.Open(NetSession.I.SessionId, from, to, text, true); if (cmd == null) { Debug.LogWarning("[Admin] imzasız komut atıldı: " + from); break; }
                        if (cmd == "owner") AdminAccess.MakeDeviceKey(pub => { if (NetSession.I != null) NetSession.I.SendAdmin(from, 4, pub); }); else RunCommand(cmd, NameOf(from));
                    }
                    break;
                case 4: { string cert = AdminAccess.Certify(from, text); if (cert != null) NetSession.I.SendAdmin(from, 5, cert); } break;
                case 5: if (AdminAccess.TakeCertificate(text)) GameManager.I.Notify("Bu cihaza PANEL yetkisi verildi.", UITheme.Good); break;
            }
        }

        /// <summary>Sends a command to a player (or Everyone); runs it locally when it targets me.</summary>
        void Send(ulong target, string cmd)
        {
            if (!OnlineLive || !AdminAccess.IsMe) return;
            if (target == Me) { RunCommand(cmd, MyName()); return; }
            if (cmd == "owner") { if (!AdminAccess.IsMain) { GameManager.I.Notify("Yetkiyi yalnız ana bilgisayar verebilir.", UITheme.Muted); return; } if (target == NetSession.Everyone) { GameManager.I.Notify("Yetki tek bir oyuncuya verilir.", UITheme.Muted); return; } AdminAccess.Invite(target); }
            NetSession.I.SendAdmin(target, 3, AdminAccess.Seal(NetSession.I.SessionId, Me, target, cmd));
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
                case "weapons": if (pl != null && pl.Combat != null) foreach (WeaponDef w in GameData.Weapons) pl.Combat.AddWeapon(w.id, 300, false); label = "Tüm silahlar verildi"; break;
                case "disarm": if (pl != null && pl.Combat != null) pl.Combat.TakeAll(); label = "Silahların alındı"; break;
                case "ammo": if (pl != null && pl.Combat != null) foreach (WeaponDef w in GameData.Weapons) if (w.cls != WeaponClass.Melee && pl.Combat.Owned.Contains(w.id)) pl.Combat.AddAmmo(w.id, 500); label = "+500 mermi"; break;
                case "repair": if (pl != null && pl.CurrentVehicle != null) pl.CurrentVehicle.Repair(9999f); label = "Aracın onarıldı"; break;
                case "nitro": if (pl != null && pl.CurrentVehicle != null) pl.CurrentVehicle.Nitro = pl.CurrentVehicle.NitroMax; label = "Nitro doldu"; break;
                case "boost": if (pl != null && pl.CurrentVehicle != null && pl.CurrentVehicle.rb != null) pl.CurrentVehicle.rb.AddForce(pl.CurrentVehicle.transform.forward * pl.CurrentVehicle.rb.mass * 25f, ForceMode.Impulse); label = "Aracın ileri fırlatıldı"; break;
                case "stop": if (pl != null && pl.CurrentVehicle != null && pl.CurrentVehicle.rb != null) pl.CurrentVehicle.rb.linearVelocity = Vector3.zero; label = "Aracın durduruldu"; break;
                case "flip": if (pl != null && pl.CurrentVehicle != null) pl.CurrentVehicle.transform.rotation = Quaternion.Euler(0, pl.CurrentVehicle.transform.eulerAngles.y, 180f); label = "Aracın ters çevrildi"; break;
                case "carrain": { string[] land = { "sedan", "sport", "super", "suv", "taxi", "minivan", "pickup" }; Vehicle v = Cheats.SpawnVehicle(land[UnityEngine.Random.Range(0, land.Length)], false); if (v != null && pl != null) { v.transform.position = pl.transform.position + Vector3.up * 18f + pl.transform.forward * 4f; if (v.rb != null) v.rb.linearVelocity = Vector3.down * 5f; } label = "Gökten araba düştü!"; } break;
                case "weather": { WeatherType w; if (System.Enum.TryParse(arg, out w) && g.Weather != null) g.Weather.SetWeather(w); label = "Hava: " + arg; } break;
                case "time": { int h; if (int.TryParse(arg, out h) && g.DayNight != null) g.DayNight.SetTime(h); label = "Saat " + arg + ":00"; } break;
                case "map": if (ViceCityBootstrap.I == null || !ViceCityBootstrap.I.SwitchOnline(arg == "nomi")) return; label = arg == "nomi" ? "NOMI City'ye geçiliyor" : "Los Angeles'a dönülüyor"; break;
                case "winter": WeatherSystem.Winter = !WeatherSystem.Winter; label = WeatherSystem.Winter ? "Kar yağıyor" : "Kar bitti"; break;
                case "jump": Cheats.JumpMul = Cheats.JumpMul > 1.5f ? 1f : 3f; label = "Süper zıplama " + (Cheats.JumpMul > 1.5f ? "açık" : "kapalı"); break;
                case "fast": Cheats.SpeedMul = Cheats.SpeedMul > 1.5f ? 1f : 2.5f; label = "Hızlı koşu " + (Cheats.SpeedMul > 1.5f ? "açık" : "kapalı"); break;
                case "slow": Cheats.SpeedMul = Cheats.SpeedMul < 0.9f ? 1f : 0.4f; label = "Yavaşlatma " + (Cheats.SpeedMul < 0.9f ? "açık" : "kapalı"); break;
                case "moon": Cheats.Gravity = Cheats.Gravity < 0.9f ? 1f : 0.3f; label = "Ay yerçekimi " + (Cheats.Gravity < 0.9f ? "açık" : "kapalı"); break;
                case "reset": Cheats.SpeedMul = Cheats.JumpMul = Cheats.Gravity = Cheats.CarSpeed = 1f; g.GodMode = false; Frozen = false; label = "Her şey normale döndü"; break;
                case "xp": { int x; if (int.TryParse(arg, out x)) g.AddXp(x); label = "+" + arg + " XP"; } break;
                case "spin": if (pl != null) pl.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0); label = "Döndürüldün"; break;
                case "owner": label = "Bu cihazın yetkisi zaten var"; break;
                case "unowner": AdminAccess.RevokeThisDevice(); label = "Panel yetkin kaldırıldı"; break;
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
            if (!AdminAccess.IsMe) { GameManager.I.Notify("Panel bu hesapta kapalı.", UITheme.Muted); return; }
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
            RectTransform top = UIFactory.Rect(detailRt, "Top", new Vector2(0, 0.56f), Vector2.one, new Vector2(16, 0), new Vector2(-16, -12));
            detailText = UIFactory.Label(top, "D", "", 19, UITheme.White, TextAnchor.UpperLeft);
            RefreshDetail();
            RectTransform area = UIFactory.Rect(detailRt, "Acts", Vector2.zero, new Vector2(1, 0.56f), new Vector2(6, 6), new Vector2(-6, -2));
            ScrollRect sr; RectTransform content = UIFactory.ScrollList(area, "S", out sr);
            sr.horizontal = false; sr.scrollSensitivity = 30f;
            ulong t = selected;
            bool other = t != NetSession.Everyone && t != Me;
            RectTransform grid = null;
            Action<string> Head = title =>
            {
                RectTransform h = Row(content, 30);
                UIFactory.Label(h, "H", "<b>" + title + "</b>", 16, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
                grid = UIFactory.Rect(content, "G", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                GridLayoutGroup gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(GInput.Mobile ? 200 : 190, 52); gl.spacing = new Vector2(8, 8);
                ContentSizeFitter cf = grid.gameObject.AddComponent<ContentSizeFitter>(); cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                LayoutElement le = grid.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1;
            };
            Action<string, string, Color> A = (label, cmd, col) => UIFactory.Button(grid, "A", label, () => Send(t, cmd), col, 16);
            Action<string, Action, Color> B = (label, act, col) => UIFactory.Button(grid, "A", label, () => act(), col, 16);

            Head("CAN & KONTROL");
            A("❤ İyileştir", "heal", UITheme.Good);
            A("☠ Öldür", "kill", UITheme.Bad);
            A("∞ Ölümsüzlük aç/kapa", "god", UITheme.Violet);
            A("❄ Dondur 15 sn", "freeze", UITheme.Cyan);
            A("☀ Çöz", "unfreeze", UITheme.Cyan);
            A("↑ Havaya fırlat", "slap", UITheme.Amber);
            A("↻ Döndür", "spin", UITheme.Amber);
            A("↺ Her şeyi normale al", "reset", UITheme.Muted);

            Head("HAREKET");
            A("⇑ Süper zıplama aç/kapa", "jump", UITheme.Violet);
            A("» Hızlı koşu aç/kapa", "fast", UITheme.Violet);
            A("« Yavaşlat aç/kapa", "slow", UITheme.Amber);
            A("☾ Ay yerçekimi aç/kapa", "moon", UITheme.Violet);
            if (other)
            {
                B("➜ Yanına ışınlan", () => { Info inf; if (infos.TryGetValue(t, out inf)) { Vector3 p; if (ParseVec(Get(inf, "pos", ""), out p)) Cheats.TeleportTo(p + Vector3.right * 3f); } }, UITheme.Cyan);
                B("⇦ Yanıma getir", () => { if (GameManager.I.Player != null) Send(t, "tp:" + Vec(GameManager.I.Player.transform.position + Vector3.right * 3f)); }, UITheme.Cyan);
            }
            else if (t == NetSession.Everyone)
                B("⇦ Herkesi yanıma getir", () => { if (GameManager.I.Player != null) Send(t, "tp:" + Vec(GameManager.I.Player.transform.position + Vector3.right * 4f)); }, UITheme.Cyan);

            Head("SİLAH");
            A("🔫 Tüm silahları ver", "weapons", UITheme.Good);
            A("+500 mermi", "ammo", UITheme.Good);
            A("✋ Silahlarını al", "disarm", UITheme.Bad);

            Head("ARAÇ");
            A("Tank ver", "car:tank", UITheme.Violet);
            A("Süper araba ver", "car:super", UITheme.Violet);
            A("Helikopter ver", "car:helicopter", UITheme.Violet);
            A("🔧 Aracını onar", "repair", UITheme.Good);
            A("Nitro doldur", "nitro", UITheme.Good);
            A("⇒ İleri fırlat", "boost", UITheme.Amber);
            A("■ Aracını durdur", "stop", UITheme.Amber);
            A("⇩ Araçtan indir", "exitcar", UITheme.Amber);
            A("⟲ Aracını ters çevir", "flip", UITheme.Amber);
            A("✹ Aracını patlat", "explode", UITheme.Bad);
            A("☄ Gökten araba düşür", "carrain", UITheme.Bad);

            Head("PARA, SEVİYE, ARANMA");
            A("+10.000$ ver", "money:10000", UITheme.Good);
            A("+100.000$ ver", "money:100000", UITheme.Good);
            A("-5.000$ al", "money:-5000", UITheme.Bad);
            A("+1.000 XP", "xp:1000", UITheme.Good);
            A("★★★ 3 yıldız", "wanted:3", UITheme.Amber);
            A("★★★★★ 5 yıldız", "wanted:5", UITheme.Bad);
            A("Aranmayı sil", "wanted:0", UITheme.Good);

            Head("ŞEHİR");
            A("NOMI CITY'ye götür", "map:nomi", UITheme.Violet);
            A("LOS ANGELES'a döndür", "map:la", UITheme.Cyan);

            Head("HAVA & SAAT");
            A("☀ Açık hava", "weather:Clear", UITheme.Cyan);
            A("☂ Yağmur", "weather:Rain", UITheme.Cyan);
            A("⚡ Fırtına", "weather:Storm", UITheme.Cyan);
            A("▒ Sis", "weather:Fog", UITheme.Cyan);
            A("❄ Kar aç/kapa", "winter", UITheme.Cyan);
            A("Saat 12:00 (öğle)", "time:12", UITheme.Amber);
            A("Saat 19:00 (akşam)", "time:19", UITheme.Amber);
            A("Saat 00:00 (gece)", "time:0", UITheme.Amber);

            Head("DİĞER");
            A("Radyosunu kapat", "radio", UITheme.Muted);
            A("Bilgisayardan kaldır", "pc", UITheme.Muted);
            A("Korna çal", "sound", UITheme.Muted);
            if (other)
            {
                A("⛔ Oyundan at", "kick", UITheme.Bad);
                A("👑 Panel yetkisi ver", "owner", UITheme.Pink);
                A("Panel yetkisini al", "unowner", UITheme.Muted);
            }

            // custom message and money amount
            Head(t == NetSession.Everyone ? "HERKESE MESAJ / PARA" : "MESAJ / PARA");
            RectTransform mr = Row(content, 56);
            InputField msg = UIFactory.Input(mr, "Msg", "Mesajını yaz...", "", 80);
            SetR(msg.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0.72f, 1), new Vector2(0, 0), new Vector2(-4, 0));
            SetR(UIFactory.Button(mr, "Go", "✉ GÖNDER", () => { string s = (msg.text ?? "").Trim(); if (s.Length > 0) { Send(t, "msg:" + s); msg.text = ""; } }, UITheme.Violet, 16).GetComponent<RectTransform>(),
                new Vector2(0.72f, 0), Vector2.one, new Vector2(4, 0), Vector2.zero);
            RectTransform pr = Row(content, 56);
            InputField amt = UIFactory.Input(pr, "Amt", "Tutar (ör. 25000 ya da -1000)", "", 9);
            amt.contentType = InputField.ContentType.IntegerNumber;
            SetR(amt.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0.72f, 1), new Vector2(0, 0), new Vector2(-4, 0));
            SetR(UIFactory.Button(pr, "Pay", "$ PARA", () => { int m; if (int.TryParse(amt.text, out m) && m != 0) { Send(t, "money:" + m); amt.text = ""; } }, UITheme.Good, 16).GetComponent<RectTransform>(),
                new Vector2(0.72f, 0), Vector2.one, new Vector2(4, 0), Vector2.zero);
        }

        static void SetR(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax) { rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax; }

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
                "❤ Can " + Get(inf, "can") + "   🛡 Zırh " + Get(inf, "zirh") + "   $ " + Get(inf, "para") + "   ★ " + Get(inf, "yildiz") + "   Sv " + Get(inf, "seviye") + "   🔫 " + Get(inf, "silah") + " silah" +
                (Get(inf, "yetki") == "1" ? "   <color=#FF6EC7>👑 panel yetkili</color>" : "") + "\n" +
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

    /// <summary>
    /// Director Mode: the owner's big test panel (offline Sandbox only; 676767 to Mimbus, then F8 or the code again).
    /// Left: quick switches, character, time, weather, teleports. Right: every cheat by category.
    /// </summary>
    public class DirectorPanel : MonoBehaviour
    {
        static DirectorPanel I;
        GameObject root; RectTransform left, right; string cat; float keep; ScrollRect leftScroll;
        public static bool IsOpen { get { return I != null && I.root != null && I.root.activeSelf; } }

        public static DirectorPanel Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("DirectorPanel"); DontDestroyOnLoad(go); I = go.AddComponent<DirectorPanel>(); return I;
        }

        public static void TryToggle()
        {
            if (!Director.Unlocked || GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) return;
            if (IsOpen) { I.Close(); return; }
            if (Cheats.Blocked) { GameManager.I.Notify(Cheats.BlockedWhy, UITheme.Muted); return; }
            if (GameManager.I.IsModalOpen) return;
            Ensure().Open();
        }

        public void Open()
        {
            GameManager g = GameManager.I; if (g == null || Cheats.Blocked) return;
            if (root == null) Build();
            root.SetActive(true); g.OpenModal("admin"); Redraw();
        }

        public void Close()
        {
            if (root != null) root.SetActive(false);
            if (GameManager.I != null && GameManager.I.AdminOpen) GameManager.I.CloseModal();
        }

        void Build()
        {
            Canvas c = UIFactory.CreateCanvas("DirectorCanvas", 940); DontDestroyOnLoad(c.gameObject); UIFactory.EnsureEventSystem(); root = c.gameObject;
            RectTransform r = UIFactory.Full(c.transform, "Root"); Image bg = r.gameObject.AddComponent<Image>(); bg.color = new Color(0.03f, 0.025f, 0.02f, 0.94f);
            RectTransform head = UIFactory.Rect(r, "Head", new Vector2(0, 1), Vector2.one, new Vector2(0, -80), Vector2.zero);
            UIFactory.Panel(head, "H", new Color(0.62f, 0.3f, 0.04f, 0.96f), 0);
            UIFactory.Label(head, "T", "  <b>DİREKTÖR MODU</b>   <size=20>test paneli" + (GInput.Mobile ? "" : " · F8 aç / kapat") + "</size>", 32, Color.white, TextAnchor.MiddleLeft, UITheme.Display);
            RectTransform x = UIFactory.Rect(head, "X", new Vector2(0.84f, 0), Vector2.one, new Vector2(0, 12), new Vector2(-12, -12));
            UIFactory.Button(x, "Close", "KAPAT ✕", Close, UITheme.Bad, 20);
            left = UIFactory.Rect(r, "Left", Vector2.zero, new Vector2(0.5f, 1), new Vector2(12, 12), new Vector2(-6, -92));
            right = UIFactory.Rect(r, "Right", new Vector2(0.5f, 0), Vector2.one, new Vector2(6, 12), new Vector2(-12, -92));
        }

        RectTransform Row(RectTransform content, float h)
        {
            RectTransform r = UIFactory.Rect(content, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h; return r;
        }
        void Title(RectTransform content, string t) { UIFactory.Label(Row(content, 40), "T", "<b>" + t + "</b>", 19, UITheme.Amber, TextAnchor.LowerLeft, UITheme.Display); }
        void Wide(RectTransform content, string label, Action a, Color col, float h = 56) { UIFactory.Button(Row(content, h), "B", label, a, col, 19); }
        void Line(RectTransform content, Color col, params object[] pairs)
        {
            RectTransform r = Row(content, 50); int n = pairs.Length / 2;
            for (int i = 0; i < n; i++)
            {
                RectTransform q = UIFactory.Rect(r, "C" + i, new Vector2(i / (float)n, 0), new Vector2((i + 1) / (float)n, 1), new Vector2(i == 0 ? 0 : 3, 0), new Vector2(i == n - 1 ? 0 : -3, 0));
                UIFactory.Button(q, "B", (string)pairs[i * 2], (Action)pairs[i * 2 + 1], col, 16);
            }
        }
        static Action Do(Action a) { return a; }
        static string OnOff(bool b) { return b ? "<color=#4EE38E>AÇIK</color>" : "<color=#FF6A6A>KAPALI</color>"; }
        Action Go(Vector3 p, float yaw = 0f) { return () => { Close(); Cheats.TeleportTo(p, yaw); }; }
        Action Time_(float h) { return () => { if (GameManager.I.DayNight != null) GameManager.I.DayNight.SetTime(h); Redraw(); }; }
        Action Sky(WeatherType w) { return () => { if (GameManager.I.Weather != null) GameManager.I.Weather.SetWeather(w); Redraw(); }; }
        Action Spawn(string id) { return () => { Close(); Cheats.SpawnVehicle(id, true); }; }

        void Redraw()
        {
            if (root == null) return;
            keep = leftScroll != null ? leftScroll.verticalNormalizedPosition : 1f;
            UIFactory.Clear(left); UIFactory.Clear(right); DrawLeft(); DrawCheats();
        }

        void DrawLeft()
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; Vehicle cur = pl != null ? pl.CurrentVehicle : null;
            UIFactory.Panel(left, "Bg", new Color(1, 1, 1, 0.04f), 12); RectTransform c = UIFactory.ScrollList(left, "L", out leftScroll);
            Title(c, "ARAÇ TESTİ");
            Wide(c, "Araç testi: " + OnOff(Director.CarTest) + (Director.CarTest ? "   <size=15>yeni araçlar</size>" : "   <size=15>eski araçlar</size>"), () => { Director.CarTest = !Director.CarTest; Redraw(); }, UITheme.Pink, 64);
            Wide(c, "L.A. GT çağır ve bin", Spawn("sport"), UITheme.Pink);
            Line(c, UITheme.Violet, "Sedan", Spawn("sedan"), "Taksi", Spawn("taxi"), "Polis", Spawn("police"), "Lüks", Spawn("luxury"), "Coupe", Spawn("coupe"));
            Line(c, UITheme.Violet, "Süper", Spawn("super"), "Arazi", Spawn("suv"), "Minivan", Spawn("minivan"), "Pikap", Spawn("pickup"), "Kamyon", Spawn("truck"));
            Line(c, UITheme.Violet, "Ambulans", Spawn("ambulance"), "İtfaiye", Spawn("firetruck"), "Kart", Spawn("kart"), "Tank", Spawn("tank"), "ATV", Spawn("atv"));
            Line(c, UITheme.Violet, "Motor", Spawn("motorcycle"), "Yarış motoru", Spawn("sportbike"), "Chopper", Spawn("chopper"), "Helikopter", Spawn("helicopter"), "Jet", Spawn("jet"));
            Line(c, UITheme.Violet, "Tekne", Spawn("boat"), "Sürat teknesi", Spawn("fastboat"), "Jet ski", Spawn("jetski"), "Yat", Spawn("yacht"));
            Line(c, UITheme.Cyan, "Aracı onar", Do(() => { if (cur != null) cur.Repair(9999f); Redraw(); }), "Camları kır", Do(() => { if (cur != null && cur.body != null) { cur.body.HitGlass(cur.transform.position + cur.transform.forward * 2f, 26f, cur.transform.forward * 5f); Close(); } else g.Notify("Önce araç testi açıkken bir arabaya bin.", UITheme.Muted); }),
                "Dışarı fırlat", Do(() => { if (cur != null && pl != null) { Close(); pl.ThrownFrom(cur, cur.transform.forward * 12f + Vector3.up * 4.5f, 5f); } }));
            Title(c, "KARAKTER");
            Wide(c, "Karakter değiştir   <size=15>(şu an: " + CharacterSwitch.ActiveName + ")</size>", () => { Close(); CharacterSwitch.TogglePanel(); }, UITheme.Cyan);
            Line(c, UITheme.Cyan, "Ölümsüzlük: " + OnOff(g.GodMode), Do(() => { g.GodMode = !g.GodMode; Redraw(); }), "Can + zırh doldur", Do(() => { g.HealPlayer(100); g.HealPlayer(100, true); Redraw(); }), "Aranmayı sil", Do(() => { g.ClearWanted(); Redraw(); }));
            Title(c, "ZAMAN   <size=15>" + (g.DayNight != null ? UIFactory.Clock(g.DayNight.TimeOfDay) : "") + "</size>");
            Line(c, UITheme.Amber, "Sabah 07", Time_(7f), "Öğle 12", Time_(12f), "Akşam 19:30", Time_(19.5f), "Gece 00", Time_(0f));
            Line(c, UITheme.Amber, "Saat -1", Do(() => { if (g.DayNight != null) g.DayNight.SetTime(Mathf.Repeat(g.DayNight.TimeOfDay - 1f, 24f)); Redraw(); }), "Saat +1", Do(() => { if (g.DayNight != null) g.DayNight.SetTime(Mathf.Repeat(g.DayNight.TimeOfDay + 1f, 24f)); Redraw(); }),
                "Zaman: " + (g.DayNight != null && g.DayNight.Running ? "akıyor" : "donuk"), Do(() => { if (g.DayNight != null) g.DayNight.Running = !g.DayNight.Running; Redraw(); }));
            Line(c, UITheme.Amber, "Ağır çekim", Do(() => { Time.timeScale = 0.25f; Close(); Time.timeScale = 0.25f; }), "Normal hız", Do(() => { Close(); Time.timeScale = 1f; }), "2 kat hız", Do(() => { Close(); Time.timeScale = 2f; }));
            Title(c, "HAVA");
            List<object> w = new List<object>();
            foreach (WeatherType t in Enum.GetValues(typeof(WeatherType)))
            {
                if (t > WeatherType.Blizzard && !NomiCity.On) continue;   // these exist only in NOMI City
                string nm = t == WeatherType.Lodos ? "Lodos" : t == WeatherType.Hail ? "Dolu" : t == WeatherType.Dust ? "Toz" : t == WeatherType.Tornado ? "Hortum" : t == WeatherType.Quake ? "Deprem" : t == WeatherType.Flood ? "Sel" : t == WeatherType.Meteor ? "Göktaşı" : t == WeatherType.Clear ? "Açık" : t == WeatherType.Cloudy ? "Bulutlu" : t == WeatherType.Rain ? "Yağmur" : t == WeatherType.Storm ? "Fırtına" : t == WeatherType.Fog ? "Sis" : t == WeatherType.Snow ? "Kar" : "Tipi";
                w.Add(nm); w.Add(Sky(t)); if (w.Count == 8) { Line(c, UITheme.Violet, w.ToArray()); w.Clear(); }
            }
            if (w.Count > 0) Line(c, UITheme.Violet, w.ToArray());
            Title(c, "IŞINLAN");
            Line(c, UITheme.Cyan, "Los Angeles", Do(() => { Close(); OrtakoyMap.ToLosAngeles(); }), "İstanbul: Ortaköy", Do(() => { Close(); OrtakoyMap.Activate(true); }));
            Line(c, UITheme.Cyan, "Şehir merkezi", Go(new Vector3(30f, 0f, 30f)), "Büyük sahil", Go(new Vector3(615f, 0f, -200f)), "Tekne iskelesi", Go(new Vector3(660f, 0f, -200f)));
            if (g.City != null) Line(c, UITheme.Cyan, "Villa", Go(g.City.VillaPosition + new Vector3(0f, 0f, -12f)), "Catalina", Go(g.City.IslandCenter), "Uzak ada", Go(g.City.FarIslandCenter + new Vector3(0f, 0f, 20f)));
            Line(c, UITheme.Cyan, "Haritada işaretli yer", Do(() => { if (!Waypoint.Has) { g.Notify("Önce haritada bir yere işaret koy.", UITheme.Muted); return; } Vector3 p = Waypoint.Target; Close(); Cheats.TeleportTo(p); }), "50 m ileri", Do(() => { if (pl == null) return; Vector3 p = pl.transform.position + pl.transform.forward * 50f; Close(); Cheats.TeleportTo(p, pl.transform.eulerAngles.y); }));
            Line(c, UITheme.Cyan, "Bölgeler ►", Do(() => { cat = Cheats.Categories[8]; Redraw(); }), "Dükkânlar ►", Do(() => { cat = Cheats.Categories[9]; Redraw(); }), "Özel yerler ►", Do(() => { cat = Cheats.Categories[11]; Redraw(); }));
            Title(c, "ŞEHİR");
            Line(c, UITheme.Muted, "Trafik yok", Do(() => { if (g.Traffic != null) { g.Traffic.maxTraffic = 0; g.Traffic.ClearAll(); } }), "Trafik normal", Do(() => { if (g.Traffic != null) g.Traffic.maxTraffic = 70; }), "Yaya yok", Do(() => { if (g.Npcs != null) { g.Npcs.maxPedestrians = 0; g.Npcs.ClearAll(); } }), "Yaya normal", Do(() => { if (g.Npcs != null) g.Npcs.maxPedestrians = 90; }));
            Line(c, UITheme.Muted, "FPS göstergesi", Do(() => { GraphicsOptions.ShowFps.Index = GraphicsOptions.ShowFps.Index == 0 ? 1 : 0; Redraw(); }), "Fotoğraf modu", Do(() => { Close(); if (g.Photos != null) g.Photos.Open(); }), "Grafik ayarları", Do(() => { Close(); GraphicsMenu.Show(); }));
            Wide(c, "Direktör Modunu kapat (kod yeniden gerekir)", () => { Director.Unlocked = false; Close(); g.Notify("Direktör Modu kapandı.", UITheme.Muted); }, UITheme.Bad);
            Canvas.ForceUpdateCanvases(); leftScroll.verticalNormalizedPosition = keep;
        }

        void DrawCheats()
        {
            UIFactory.Panel(right, "Bg", new Color(1, 1, 1, 0.04f), 12); ScrollRect sr; RectTransform c = UIFactory.ScrollList(right, "C", out sr); List<Cheats.Cheat> all = Cheats.All;
            UIFactory.Label(Row(c, 50), "H", "<b>TÜM HİLELER</b>  ·  " + all.Count + (cat != null ? "   <size=16>(" + cat + ")</size>" : ""), 20, UITheme.Amber, TextAnchor.MiddleLeft, UITheme.Display);
            if (cat == null)
            {
                foreach (string k in Cheats.Categories) { string kk = k; int n = 0; foreach (Cheats.Cheat ch in all) if (ch.cat == k) n++; Wide(c, k + "   <color=#54657A>" + n + "</color>", () => { cat = kk; Redraw(); }, UITheme.Violet); }
                return;
            }
            Wide(c, "◄ Kategoriler", () => { cat = null; Redraw(); }, UITheme.Muted, 52);
            foreach (Cheats.Cheat ch in all)
            {
                if (ch.cat != cat) continue;
                Cheats.Cheat q = ch; bool away = ch.cat.StartsWith("IŞINLAN") || ch.cat == Cheats.Categories[3];
                Wide(c, ch.name + (ch.state != null ? "   " + OnOff(ch.state()) : ""), () => { if (away) Close(); Cheats.Run(q); if (!away && q.state != null) Redraw(); }, ch.state != null ? UITheme.Amber : UITheme.Violet, 50);
            }
        }
    }
}
