using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ViceCity
{
    public partial class WeeKOS
    {
        // ------------------------------------------------------------------ terminal commands

        static readonly string[] Fortunes = { "Bugün şanslı günün. Belki.", "Kod derlenirse mutlu ol.", "Los Angeles'ta güneş hep doğar.", "Mimbus seni izliyor.", "Yedek almayan ağlar.", "rm -rf / yazma. Ciddiyim." };

        string Exec(string line, string cwd, Action<string> p, Win w, bool rec)
        {
            string[] a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = a[0].ToLowerInvariant();
            string arg = a.Length > 1 ? line.Substring(line.IndexOf(' ') + 1).Trim() : "";
            string a1 = a.Length > 1 ? a[1] : "";
            if (rec)
            {
                switch (cmd)
                {
                    case "sfc": p("Sistem taraması başlıyor... %100"); int m = st.MissingSystem; st.RestoreSystemFiles(); st.Save(); p(m > 0 ? m + " bozuk/eksik dosya onarıldı." : "Bütünlük ihlali bulunamadı."); return cwd;
                    case "bootrec": p("İşlem başarıyla tamamlandı."); st.D.bootFails = 0; st.Save(); return cwd;
                    case "chkdsk": p("Disk denetleniyor...\n1.000 GB toplam, " + OSState.Bytes(st.UsedBytes) + " kullanılıyor.\nHata bulunamadı."); return cwd;
                    case "restore": CureAll(); p("Virüsler temizlendi, sistem geri yüklendi."); return cwd;
                    case "safemode": safeMode = true; ShowBoot(); return cwd;
                    case "bios": ShowBios(); return cwd;
                    case "reboot": case "exit": ShowRecovery(false); return cwd;
                    case "help": p("sfc /scannow · bootrec /fixboot · chkdsk · restore · safemode · bios · reboot · exit"); return cwd;
                }
            }
            switch (cmd)
            {
                case "help": case "?":
                    p("DOSYA:   ls dir cd pwd mkdir touch rm rmdir cat type echo mv cp tree find edit open du\n" +
                      "SİSTEM:  whoami hostname date time uptime neofetch ver ps tasklist kill top df free sysinfo\n" +
                      "AĞ:      ipconfig ping curl wget nslookup wifi\n" +
                      "GÜVENLİK: scan virus cure defender firewall sfc\n" +
                      "GÖRÜNÜM: theme wallpaper accent color clear cls brightness nightlight\n" +
                      "GÜÇ:     shutdown reboot sleep lock logout bios recovery\n" +
                      "DİĞER:   apps run calc fortune cowsay matrix money weather set get history sudo exit format");
                    break;
                case "clear": case "cls": UIFactory.Clear(w.body); BuildTerminal(w, false); break;
                case "pwd": p(cwd); break;
                case "ls": case "dir":
                    {
                        string d = st.Resolve(cwd, a1 == "-l" || a1 == "-a" ? "" : a1);
                        if (!st.IsDir(d)) { p("böyle bir klasör yok: " + d); break; }
                        List<OSFile> l = st.List(d);
                        if (l.Count == 0) p("(boş)");
                        foreach (OSFile f in l) p((f.dir ? "d " : "- ") + (f.sys ? "S " : "  ") + OSState.Bytes(st.SizeOf(f)).PadLeft(10) + "  " + OSState.Name(f.path) + (f.dir ? "/" : ""));
                    }
                    break;
                case "cd":
                    {
                        string d = st.Resolve(cwd, string.IsNullOrEmpty(arg) ? "/Kullanıcı" : arg);
                        if (st.IsDir(d)) return d;
                        p("cd: böyle bir klasör yok: " + arg);
                    }
                    break;
                case "mkdir": if (arg.Length == 0) p("kullanım: mkdir <ad>"); else { st.AddFile(st.Resolve(cwd, arg), true, ""); st.Save(); RefreshDesktopIcons(); } break;
                case "touch": if (arg.Length == 0) p("kullanım: touch <ad>"); else { string fp = st.Resolve(cwd, arg); if (!st.Exists(fp)) st.AddFile(fp, false, ""); st.Save(); RefreshDesktopIcons(); } break;
                case "rm": case "del": case "rmdir":
                    {
                        if (arg == "-rf /" || arg == "-rf /*" || arg == "/s /q c:\\")
                        {
                            p("Her şey siliniyor... çekirdek... sürücüler... (neden?)");
                            foreach (OSFile f in st.D.files.ToArray()) if (!f.trash) st.Trash(f.path);
                            st.Save();
                            After(2f, () => Bsod("SYSTEM_ROOT_DELETED", "Kök dizin silindi. Kurtarma > Başlangıç Onarımı / Sıfırla."));
                            break;
                        }
                        string fp = st.Resolve(cwd, arg.Replace("-rf ", "").Replace("-r ", ""));
                        OSFile ff = st.Find(fp);
                        if (ff == null || ff.trash) { p("rm: bulunamadı: " + arg); break; }
                        st.Trash(fp); st.Save(); RefreshDesktopIcons();
                        p(ff.sys ? "UYARI: sistem dosyası silindi. Yeniden başlatınca açılmayabilir." : "silindi (çöp kutusunda).");
                    }
                    break;
                case "cat": case "type":
                    {
                        OSFile f = st.Find(st.Resolve(cwd, arg));
                        if (f == null || f.trash || f.dir) p("cat: okunamadı: " + arg);
                        else p(f.path.EndsWith(".png") ? "[resim, " + OSState.Bytes(st.SizeOf(f)) + "]" : f.data);
                    }
                    break;
                case "echo":
                    {
                        int gt = arg.IndexOf('>');
                        if (gt > 0)
                        {
                            bool app = arg.Contains(">>");
                            string txt = arg.Substring(0, gt).Trim().Trim('"');
                            string fn = arg.Substring(arg.LastIndexOf('>') + 1).Trim();
                            string fp = st.Resolve(cwd, fn);
                            OSFile ex = st.Find(fp);
                            st.AddFile(fp, false, (app && ex != null ? ex.data + "\n" : "") + txt); st.Save();
                        }
                        else p(arg.Trim('"'));
                    }
                    break;
                case "mv": case "move": case "ren":
                    if (a.Length < 3) { p("kullanım: mv <kaynak> <yeni ad | klasör>"); break; }
                    {
                        string src = st.Resolve(cwd, a[1]), dst = st.Resolve(cwd, a[2]);
                        if (st.IsDir(dst)) { if (st.Copy(src, dst)) { st.Trash(src); p("taşındı."); } else p("taşınamadı."); }
                        else if (st.Rename(src, OSState.Name(dst))) p("yeniden adlandırıldı."); else p("başarısız.");
                        st.Save(); RefreshDesktopIcons();
                    }
                    break;
                case "cp": case "copy":
                    if (a.Length < 3) { p("kullanım: cp <kaynak> <klasör>"); break; }
                    p(st.Copy(st.Resolve(cwd, a[1]), st.Resolve(cwd, a[2])) ? "kopyalandı." : "kopyalanamadı."); st.Save(); break;
                case "tree": Tree(st.Resolve(cwd, a1), "", p, 0); break;
                case "find": foreach (OSFile f in st.D.files) if (!f.trash && OSState.Name(f.path).ToLowerInvariant().Contains(arg.ToLowerInvariant())) p(f.path); break;
                case "du": { OSFile f = st.Find(st.Resolve(cwd, a1)); p(f != null ? OSState.Bytes(st.SizeOf(f)) + "  " + f.path : OSState.Bytes(st.UsedBytes) + " toplam"); } break;
                case "edit": case "nano": case "notepad": if (arg.Length == 0) OpenApp("notepad"); else { string fp = st.Resolve(cwd, arg); if (!st.Exists(fp)) st.AddFile(fp, false, ""); OpenFile(fp); } break;
                case "open": case "start": case "run":
                    {
                        string fp = st.Resolve(cwd, arg);
                        if (st.Exists(fp)) OpenFile(fp);
                        else if (App(arg) != null) OpenApp(arg);
                        else p("açılamadı: " + arg + "  (uygulamalar için 'apps')");
                    }
                    break;
                case "apps": foreach (AppInfo ap in Apps) p(ap.id.PadRight(10) + ap.name + (st.Installed(ap.id) ? "" : "  (yüklü değil)")); break;
                case "whoami": p(User.ToLower()); break;
                case "hostname": p("WEEK-PC-" + (flat + 1)); break;
                case "date": p(DateText()); break;
                case "time": p(Clock(true)); break;
                case "uptime": { int s = Mathf.RoundToInt(Time.unscaledTime - sessionStart); p("açık kalma: " + (s / 3600) + " sa " + (s / 60 % 60) + " dk " + (s % 60) + " sn · toplam açılış: " + st.D.boots); } break;
                case "ver": case "version": p("WeeKOS 2.1 Liquid (build 2611.15) · çekirdek wk-6.2"); break;
                case "neofetch": case "sysinfo":
                    p("   __        __        " + User.ToLower() + "@WEEK-PC-" + (flat + 1) + "\n" +
                      "   \\ \\  /\\  / /       -----------------\n" +
                      "    \\ \\/  \\/ /        OS: WeeKOS 2.1 Liquid\n" +
                      "     \\  /\\  /         Çekirdek: wk-6.2\n" +
                      "      \\/  \\/          CPU: WeeK Q1 Octa @ " + (BiosInt("cpu.mult", 42) / 10f).ToString("0.0") + " GHz\n" +
                      "     WeeKOS           RAM: " + (st.Bios("xmp", "Kapalı") == "Kapalı" ? "16" : "32") + " GB · Disk: " + OSState.Bytes(st.UsedBytes) + "/1 TB\n" +
                      "                      Tema: " + (Dark ? "Koyu" : "Açık") + " · Vurgu: " + AccentNames[st.GetI("accent", 0)] + "\n" +
                      "                      Virüs: " + ActiveVirusCount + " · Güvenli mod: " + (safeMode ? "evet" : "hayır"));
                    break;
                case "ps": case "tasklist": case "top": foreach (string pr in Processes()) p(pr); break;
                case "kill": case "taskkill":
                    {
                        Win kw = wins.Find(x => x.id == arg);
                        if (kw != null) { CloseWindow(kw); p(arg + " sonlandırıldı."); break; }
                        OSVirus v = st.D.viruses.Find(x => x.name == arg);
                        if (v != null) { KillVirusProcess(v.name); p(arg + " durduruldu (yeniden başlatınca geri gelebilir — 'cure' kullan)."); }
                        else p("işlem bulunamadı: " + arg);
                    }
                    break;
                case "df": p("Disk  Boyut   Dolu    Boş\nC:    1.0 TB  " + OSState.Bytes(st.UsedBytes) + "  " + OSState.Bytes(OSState.DiskBytes - st.UsedBytes)); break;
                case "free": p("Bellek: " + (st.Bios("xmp", "Kapalı") == "Kapalı" ? "16384" : "32768") + " MB toplam, " + (2400 + wins.Count * 180 + ActiveVirusCount * 900) + " MB kullanımda"); break;
                case "ipconfig": case "ifconfig":
                    p(Online ? "Wi-Fi bağdaştırıcısı:\n  IPv4: 192.168.1." + (20 + flat) + "\n  Alt ağ maskesi: 255.255.255.0\n  Ağ geçidi: 192.168.1.1\n  DNS: " + st.Get("net.dns", "1.1.1.1") + "\n  SSID: " + st.Get("net.ssid", "Sahil_Apt_5G") : "Bağlantı yok (Wi-Fi kapalı / uçak modu / ağ kartı devre dışı)."); break;
                case "wifi": st.SetB("net.wifi", a1 != "off" && a1 != "kapat"); p("Wi-Fi " + (st.GetB("net.wifi", true) ? "açık" : "kapalı")); TickSecond(); break;
                case "ping":
                    if (arg.Length == 0) { p("kullanım: ping <adres>"); break; }
                    if (!Online) { p("Ping isteği bulunamadı: bağlantı yok."); break; }
                    StartCoroutine(Ping(arg, p)); break;
                case "curl": case "wget":
                    if (arg.Length == 0) { p("kullanım: curl <url>"); break; }
                    if (!Online) { p("curl: (6) bağlantı yok"); break; }
                    StartCoroutine(Curl(arg, p, cmd == "wget" ? cwd : null)); break;
                case "nslookup": p(Online ? "Sunucu: " + st.Get("net.dns", "1.1.1.1") + "\nAd: " + arg + "\nAdres: " + (Math.Abs((arg ?? "").GetHashCode()) % 223 + 1) + "." + (Math.Abs((arg ?? "x").GetHashCode() / 7) % 255) + ".12.34" : "DNS sunucusuna ulaşılamıyor."); break;
                case "scan": { int n = ActiveVirusCount; p(n == 0 ? "Tehdit bulunamadı." : n + " tehdit bulundu! 'cure' ile temizle."); foreach (OSVirus v in st.D.viruses) p("  ☣ " + v.name + "  (" + VirusName(v.type) + ")"); } break;
                case "cure": { int n = ActiveVirusCount; CureAll(); p(n + " tehdit temizlendi."); } break;
                case "virus":
                    if (a1 == "list" || a1 == "") { p("virüs türleri: " + string.Join(", ", VirusTypes)); p("kullanım: virus <tür> [ad]"); break; }
                    if (Array.IndexOf(VirusTypes, a1) < 0) { p("bilinmeyen tür: " + a1); break; }
                    p(Infect(a1, a.Length > 2 ? a[2] : a1 + "_" + UnityEngine.Random.Range(100, 999)) ? "çalıştırıldı... 😈" : "WeeK Defender engelledi. (defender off)"); break;
                case "defender": if (a1 == "off" || a1 == "on") { st.SetB("def.realtime", a1 == "on"); p("Gerçek zamanlı koruma " + (a1 == "on" ? "açık" : "kapalı")); } else p("gerçek zamanlı koruma: " + (st.GetB("def.realtime", true) ? "açık" : "kapalı") + "  (defender on|off)"); break;
                case "firewall": if (a1 == "off" || a1 == "on") st.SetB("def.firewall", a1 == "on"); p("güvenlik duvarı: " + (st.GetB("def.firewall", true) ? "açık" : "kapalı")); break;
                case "sfc": { int m = st.MissingSystem; st.RestoreSystemFiles(); st.Save(); p(m > 0 ? m + " sistem dosyası onarıldı." : "Bütünlük ihlali yok."); } break;
                case "theme": st.Set("theme", a1 == "light" || a1 == "acik" || a1 == "açık" ? "acik" : "koyu"); RebuildDesktop(); break;
                case "wallpaper": { int n; if (int.TryParse(a1, out n)) { st.SetB("wall.custom", true); st.SetI("wall", Mathf.Clamp(n - 1, 0, Walls.Length - 1)); RebuildDesktop(); } else for (int i = 0; i < WallNames.Length; i++) p((i + 1) + ". " + WallNames[i]); } break;
                case "accent": { int n; if (int.TryParse(a1, out n)) { st.SetI("accent", Mathf.Clamp(n - 1, 0, Accents.Length - 1)); RebuildDesktop(); } else for (int i = 0; i < AccentNames.Length; i++) p((i + 1) + ". " + AccentNames[i]); } break;
                case "color": st.Set("term.color", a1.Length > 0 ? a1 : "yeşil"); p("renk: yeşil, beyaz, amber, mavi, pembe (pencereyi yeniden aç)"); break;
                case "brightness": { float v; if (float.TryParse(a1, out v)) { st.SetF("bright", Mathf.Clamp(v / 100f, 0.25f, 1f)); ApplyLook(); } p("parlaklık: " + Mathf.RoundToInt(st.GetF("bright", 1f) * 100) + "%"); } break;
                case "nightlight": st.SetB("night.light", !st.GetB("night.light")); ApplyLook(); p("gece ışığı " + (st.GetB("night.light") ? "açık" : "kapalı")); break;
                case "shutdown": if (a1 == "/r" || a1 == "-r") Restart(); else Shutdown(); break;
                case "reboot": case "restart": Restart(); break;
                case "sleep": Sleep(); break;
                case "lock": case "logout": ShowLock(); break;
                case "bios": Restart(); After(1.5f, ShowBios); break;
                case "recovery": Restart(); After(1.5f, () => ShowRecovery(false)); break;
                case "calc": case "=":
                    { double r; p(TryEval(arg, out r) ? arg + " = " + r.ToString("0.########") : "hesaplanamadı: " + arg); }
                    break;
                case "fortune": p(Fortunes[UnityEngine.Random.Range(0, Fortunes.Length)]); break;
                case "cowsay": { string s = arg.Length > 0 ? arg : "Muu."; p(" " + new string('_', s.Length + 2) + "\n< " + s + " >\n " + new string('-', s.Length + 2) + "\n        \\   ^__^\n         \\  (oo)\\_______\n            (__)\\       )\\/\\\n                ||----w |\n                ||     ||"); } break;
                case "matrix": { StringBuilder sb = new StringBuilder(); for (int r = 0; r < 14; r++) { for (int c = 0; c < 60; c++) sb.Append(UnityEngine.Random.value < 0.5f ? (char)UnityEngine.Random.Range(0x30, 0x5A) : ' '); sb.Append('\n'); } p(sb.ToString() + "Uyan, " + User + "..."); } break;
                case "money": p(GameManager.I != null ? "Nakit: " + UIFactory.Money(GameManager.I.Money) : "?"); break;
                case "weather": p(GameManager.I != null && GameManager.I.Weather != null ? "Los Angeles: " + WeatherName(GameManager.I.Weather.Current) + ", " + Clock() : "?"); break;
                case "set": if (a.Length < 3) p("kullanım: set <anahtar> <değer>"); else { st.Set(a[1], line.Substring(line.IndexOf(a[1]) + a[1].Length).Trim()); st.Save(); p(a[1] + " = " + st.Get(a[1])); } break;
                case "get": if (a1.Length == 0) { foreach (var kv in st.AllSettings) p(kv.Key + " = " + kv.Value); } else p(a1 + " = " + st.Get(a1, "(yok)")); break;
                case "history": for (int i = 0; i < st.D.termHistory.Count; i++) p((i + 1).ToString().PadLeft(3) + "  " + st.D.termHistory[i]); break;
                case "sudo": p(arg.Length == 0 ? "sudo: ne yapayım?" : "[sudo] " + User.ToLower() + " için parola: ****\n" + User.ToLower() + " sudoers dosyasında değil. Bu olay rapor edilecek. 👀"); break;
                case "format":
                    if (arg.ToLowerInvariant().Contains("/y")) { foreach (OSFile f in st.D.files.ToArray()) if (f.path.StartsWith("/Kullanıcı/") && !f.dir) st.DeleteForever(f.path); st.Save(); RefreshDesktopIcons(); p("Kullanıcı dosyaları biçimlendirildi."); }
                    else p("format C: /y  → tüm kullanıcı dosyalarını siler. Emin olmak için /y ekle.");
                    break;
                case "exit": CloseWindow(w); break;
                default: p("'" + cmd + "' tanınmıyor. 'help' yaz."); break;
            }
            return cwd;
        }

        void Tree(string d, string pre, Action<string> p, int depth)
        {
            if (depth > 4) return;
            List<OSFile> l = st.List(d);
            for (int i = 0; i < l.Count; i++)
            {
                bool last = i == l.Count - 1;
                p(pre + (last ? "└─ " : "├─ ") + OSState.Name(l[i].path));
                if (l[i].dir) Tree(l[i].path, pre + (last ? "   " : "│  "), p, depth + 1);
            }
        }

        IEnumerator Ping(string host, Action<string> p)
        {
            string url = host.StartsWith("http") ? host : "https://" + host;
            p("Pinging " + host + " ...");
            for (int i = 0; i < 4; i++)
            {
                float t0 = Time.realtimeSinceStartup;
                using (UnityWebRequest r = UnityWebRequest.Head(url))
                {
                    r.timeout = 6;
                    yield return r.SendWebRequest();
                    int ms = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f);
                    p(r.result == UnityWebRequest.Result.Success || r.responseCode > 0 ? "Yanıt: " + host + "  süre=" + ms + "ms" : "İstek zaman aşımına uğradı.");
                }
            }
        }

        IEnumerator Curl(string url, Action<string> p, string saveDir)
        {
            if (!url.StartsWith("http")) url = "https://" + url;
            using (UnityWebRequest r = UnityWebRequest.Get(url))
            {
                r.timeout = 15;
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) { p("hata: " + r.error); yield break; }
                string t = r.downloadHandler.text ?? "";
                if (saveDir != null)
                {
                    string name = OSState.Name(new Uri(url).AbsolutePath); if (string.IsNullOrEmpty(name)) name = "index.html";
                    st.AddFile(OSState.Join(saveDir, name), false, t.Length > 50000 ? t.Substring(0, 50000) : t); st.Save();
                    p("kaydedildi: " + name + " (" + OSState.Bytes(t.Length) + ")");
                }
                else p(t.Length > 1500 ? t.Substring(0, 1500) + "\n...(" + OSState.Bytes(t.Length) + ")" : t);
            }
        }

        static bool TryEval(string expr, out double result)
        {
            return TryEvalExpr(expr, out result);
        }

        static string WeatherName(WeatherType w)
        {
            switch (w) { case WeatherType.Clear: return "Açık ☀"; case WeatherType.Cloudy: return "Bulutlu ☁"; case WeatherType.Rain: return "Yağmurlu ☂"; case WeatherType.Storm: return "Fırtına ⚡"; case WeatherType.Snow: return "Karlı ❄"; case WeatherType.Blizzard: return "Kar fırtınası ❄"; case WeatherType.Lodos: return "Lodos"; case WeatherType.Hail: return "Dolu"; case WeatherType.Dust: return "Toz fırtınası"; case WeatherType.Tornado: return "Hortum"; case WeatherType.Quake: return "Deprem"; case WeatherType.Flood: return "Sel"; case WeatherType.Meteor: return "Göktaşı yağmuru"; default: return "Sisli ≋"; }
        }

        static string VirusName(string type) { int i = Array.IndexOf(VirusTypes, type); return i >= 0 ? VirusTypeNames[i] : type; }

        List<string> Processes()
        {
            List<string> l = new List<string>();
            l.Add("PID   İŞLEM                CPU   BELLEK");
            string[] sys = { "wk-kernel", "wk-masaustu", "wk-cam", "wk-ses", "wk-ag", "wk-giris", "wk-bildirim" };
            for (int i = 0; i < sys.Length; i++) l.Add((100 + i * 7).ToString().PadRight(6) + sys[i].PadRight(21) + (UnityEngine.Random.Range(0, 3)) + "%".PadRight(4) + (40 + i * 13) + " MB");
            if (st.GetB("def.realtime", true)) l.Add("188   wk-defender          " + UnityEngine.Random.Range(0, 4) + "%   120 MB");
            foreach (Win w in wins) l.Add((300 + Math.Abs(w.id.GetHashCode()) % 600).ToString().PadRight(6) + w.id.PadRight(21) + UnityEngine.Random.Range(0, 8) + "%   " + (80 + Math.Abs(w.id.GetHashCode()) % 300) + " MB");
            foreach (OSVirus v in st.D.viruses) if (v.active) l.Add((900 + Math.Abs(v.name.GetHashCode()) % 99).ToString().PadRight(6) + v.name.PadRight(21) + (v.type == "miner" ? 97 : UnityEngine.Random.Range(5, 30)) + "%  " + (300 + Math.Abs(v.name.GetHashCode()) % 900) + " MB" + (killedUntilReboot.Contains(v.name) ? " (durduruldu)" : ""));
            return l;
        }

        // ------------------------------------------------------------------ settings

        public class SettingDef { public string cat, key, label, type; public string[] opts; public string def; public float min, max; public Action act; public bool rebuild; }
        List<SettingDef> settingDefs;
        string settingsCat;
        List<SettingDef> SettingDefs { get { if (settingDefs == null) BuildSettingDefs(); return settingDefs; } }

        void Tg(string cat, string key, string label, bool def, bool rebuild = false) { settingDefs.Add(new SettingDef { cat = cat, key = key, label = label, type = "toggle", def = def ? "1" : "0", rebuild = rebuild }); }
        void Ch(string cat, string key, string label, string[] opts, string def, bool rebuild = false) { settingDefs.Add(new SettingDef { cat = cat, key = key, label = label, type = "choice", opts = opts, def = def, rebuild = rebuild }); }
        void Sl(string cat, string key, string label, float min, float max, float def, bool rebuild = false) { settingDefs.Add(new SettingDef { cat = cat, key = key, label = label, type = "slider", min = min, max = max, def = def.ToString(System.Globalization.CultureInfo.InvariantCulture), rebuild = rebuild }); }
        void Ac(string cat, string label, Action a) { settingDefs.Add(new SettingDef { cat = cat, label = label, type = "action", act = a }); }
        void Info(string cat, string label, Func<string> f) { settingDefs.Add(new SettingDef { cat = cat, label = label, type = "info", act = null, def = null, key = null, opts = null }); infoFns[cat + "|" + label] = f; }
        readonly Dictionary<string, Func<string>> infoFns = new Dictionary<string, Func<string>>();

        static readonly string[] SettingCats = { "Sistem", "Ekran", "Kişiselleştirme", "Masaüstü & Dock", "Ses", "Ağ & İnternet", "Bluetooth & Aygıtlar", "Hesaplar", "Gizlilik", "Güvenlik", "Uygulamalar", "Tarayıcı", "Terminal", "Bildirimler", "Güç & Pil", "Depolama", "Tarih & Saat", "Dil & Bölge", "Erişilebilirlik", "Oyun", "Güncelleme", "Geliştirici", "Hakkında" };

        void BuildSettingDefs()
        {
            settingDefs = new List<SettingDef>();
            string c = "Sistem";
            Info(c, "Bilgisayar adı", () => "WEEK-PC-" + (flat + 1));
            Tg(c, "focus", "Odak modu (bildirimleri sustur)", false);
            Tg(c, "start.terminal", "Açılışta Terminal'i aç", false);
            Tg(c, "win.max", "Pencereleri tam ekran aç", false);
            Tg(c, "clipboard.history", "Pano geçmişi", true);
            Tg(c, "multitask.snap", "Pencere yapıştırma", true);
            Ch(c, "perf", "Performans modu", new[] { "Dengeli", "Yüksek performans", "Pil tasarrufu" }, "Dengeli");
            Ac(c, "Sistem dosyalarını onar (sfc)", () => { int m = st.MissingSystem; st.RestoreSystemFiles(); st.Save(); Notify(m + " dosya onarıldı."); });
            Ac(c, "Kurtarma menüsüne yeniden başlat", () => { Restart(); After(1.5f, () => ShowRecovery(false)); });
            Ac(c, "BIOS'a yeniden başlat", () => { Restart(); After(1.5f, ShowBios); });
            c = "Ekran";
            Sl(c, "bright", "Parlaklık", 0.25f, 1f, 1f);
            Tg(c, "night.light", "Gece ışığı", false);
            Sl(c, "night.amount", "Gece ışığı gücü", 0.05f, 0.4f, 0.18f);
            Ch(c, "res", "Çözünürlük", new[] { "3840×2160", "2560×1440", "1920×1080", "1280×720" }, "2560×1440");
            Ch(c, "hz", "Yenileme hızı", new[] { "60 Hz", "120 Hz", "144 Hz", "240 Hz" }, "144 Hz");
            Tg(c, "hdr", "HDR", false);
            Ch(c, "scale", "Ölçek", new[] { "%100", "%125", "%150" }, "%100");
            Ch(c, "orient", "Yönlendirme", new[] { "Yatay", "Dikey" }, "Yatay");
            Tg(c, "multi.mon", "İkinci monitör (yansıt)", false);
            c = "Kişiselleştirme";
            Ch(c, "theme", "Tema", new[] { "koyu", "acik" }, "koyu", true);
            settingDefs.Add(new SettingDef { cat = c, key = "accent", label = "Vurgu rengi", type = "accent", rebuild = true });
            settingDefs.Add(new SettingDef { cat = c, key = "wall", label = "Duvar kağıdı", type = "wall", rebuild = true });
            Sl(c, "glass.amount", "Cam (liquid glass) yoğunluğu", 0.3f, 2f, 1f, true);
            Tg(c, "glass.shine", "Cam parlaması", true, true);
            Tg(c, "wall.blobs", "Sıvı baloncuklar", true, true);
            Tg(c, "wall.anim", "Hareketli duvar kağıdı", true, true);
            settingDefs.Add(new SettingDef { cat = c, key = "wall.text", label = "Duvar kağıdı yazısı", type = "text", rebuild = true });
            Tg(c, "a11y.contrast", "Yüksek karşıtlık", false, true);
            c = "Masaüstü & Dock";
            Tg(c, "desk.icons", "Masaüstü simgeleri", true, true);
            Sl(c, "desk.iconSize", "Simge boyutu", 0.7f, 1.4f, 1f, true);
            Sl(c, "dock.size", "Dock boyutu", 0.7f, 1.3f, 1f, true);
            Tg(c, "dock.hide", "Dock'u soluklaştır", false, true);
            Ac(c, "Dock'u varsayılana döndür", () => { st.Set("dock.apps", "browser,files,terminal,settings,store,defender,taskmgr,notepad,calc"); RebuildDesktop(); });
            Ac(c, "Tüm yüklü oyunları dock'a ekle", () => { string s = st.Get("dock.apps", "browser,files,terminal,settings,store,defender,taskmgr,notepad,calc"); foreach (string id in OSState.OptionalApps) if (st.D.installed.Contains(id) && !s.Contains(id)) s += "," + id; st.Set("dock.apps", s); RebuildDesktop(); });
            Tg(c, "clock.sec", "Saatte saniyeyi göster", false);
            c = "Ses";
            Tg(c, "snd.on", "Sistem sesleri", true);
            Sl(c, "snd.sys", "Sistem ses seviyesi", 0f, 1f, 0.8f);
            Tg(c, "snd.click", "Tıklama sesi", true);
            Tg(c, "snd.notif", "Bildirim sesi", true);
            Tg(c, "snd.open", "Pencere açılış sesi", true);
            Ch(c, "snd.out", "Çıkış aygıtı", new[] { "Hoparlör", "Kulaklık", "Monitör (HDMI)" }, "Hoparlör");
            Ch(c, "snd.in", "Giriş aygıtı", new[] { "Dahili mikrofon", "Webcam mikrofonu", "Yok" }, "Dahili mikrofon");
            Tg(c, "snd.spatial", "Uzamsal ses", false);
            Tg(c, "snd.mono", "Mono ses", false);
            c = "Ağ & İnternet";
            Tg(c, "net.wifi", "Wi-Fi", true);
            Tg(c, "net.airplane", "Uçak modu", false);
            Ch(c, "net.ssid", "Bağlı ağ", new[] { "Sahil_Apt_5G", "Sahil_Apt_2.4G", "VICE_FREE_WIFI", "Komşu_Wifi" }, "Sahil_Apt_5G");
            Tg(c, "net.vpn", "VPN", false);
            Ch(c, "net.vpnloc", "VPN konumu", new[] { "Türkiye", "Almanya", "ABD", "Japonya" }, "Almanya");
            Ch(c, "net.dns", "DNS sunucusu", new[] { "1.1.1.1", "8.8.8.8", "9.9.9.9", "Otomatik" }, "1.1.1.1");
            Tg(c, "net.proxy", "Proxy kullan", false);
            Tg(c, "net.metered", "Ölçülü bağlantı", false);
            Tg(c, "net.hotspot", "Mobil erişim noktası", false);
            Info(c, "Gerçek internet", () => Application.internetReachability == NetworkReachability.NotReachable ? "yok" : Application.internetReachability == NetworkReachability.ReachableViaLocalAreaNetwork ? "Wi-Fi/Ethernet" : "Mobil veri");
            c = "Bluetooth & Aygıtlar";
            Tg(c, "bt.on", "Bluetooth", true);
            Tg(c, "bt.disc", "Keşfedilebilir", false);
            Ch(c, "mouse.speed", "Fare hızı", new[] { "Yavaş", "Orta", "Hızlı" }, "Orta");
            Tg(c, "mouse.swap", "Fare tuşlarını değiştir", false);
            Ch(c, "kb.layout", "Klavye düzeni", new[] { "Türkçe Q", "Türkçe F", "İngilizce (ABD)" }, "Türkçe Q");
            Tg(c, "printer", "Yazıcı (WeeK LaserJet)", false);
            Tg(c, "usb.auto", "USB otomatik oynatma", true);
            c = "Hesaplar";
            settingDefs.Add(new SettingDef { cat = c, key = "user", label = "Kullanıcı adı", type = "text" });
            Ac(c, "PIN belirle / değiştir", () => Prompt("PIN", "4 haneli PIN (boş = kaldır)", "", v => { v = v.Trim(); if (v.Length == 0) st.Set("pin", ""); else if (v.Length == 4) st.Set("pin", v); else Notify("PIN 4 rakam olmalı."); st.Save(); }));
            Tg(c, "auto.login", "Otomatik oturum aç", false);
            Tg(c, "parental", "Ebeveyn denetimi", false);
            Ch(c, "acct.type", "Hesap türü", new[] { "Yönetici", "Standart" }, "Yönetici");
            Tg(c, "sync", "Ayarları eşitle", true);
            c = "Gizlilik";
            Tg(c, "priv.loc", "Konum erişimi", true);
            Tg(c, "priv.cam", "Kamera erişimi", true);
            Tg(c, "priv.mic", "Mikrofon erişimi", true);
            Tg(c, "priv.telemetry", "Tanılama verisi gönder", false);
            Tg(c, "priv.ads", "Kişisel reklam kimliği", false);
            Tg(c, "browser.private", "Tarayıcı geçmişi tutma (gizli mod)", false);
            Ac(c, "Tarayıcı geçmişini temizle", () => { st.D.history.Clear(); Notify("Geçmiş temizlendi."); });
            Ac(c, "Terminal geçmişini temizle", () => { st.D.termHistory.Clear(); Notify("Terminal geçmişi temizlendi."); });
            c = "Güvenlik";
            Tg(c, "def.realtime", "Gerçek zamanlı koruma", true);
            Tg(c, "def.firewall", "Güvenlik duvarı", true);
            Tg(c, "def.cloud", "Bulut koruması", true);
            Tg(c, "def.autoscan", "Açılışta otomatik tarama", false);
            Tg(c, "def.ransom", "Fidye yazılımı koruması", true);
            Ac(c, "Hızlı tarama", () => OpenApp("defender"));
            c = "Uygulamalar";
            Ac(c, "WeeK Store'u aç", () => OpenApp("store"));
            Ac(c, "Tüm isteğe bağlı uygulamaları yükle", () => { foreach (string id in OSState.OptionalApps) if (!st.D.installed.Contains(id)) st.D.installed.Add(id); st.Save(); Notify("Hepsi yüklendi."); });
            Ac(c, "İsteğe bağlı uygulamaları kaldır", () => { st.D.installed.Clear(); st.Save(); RebuildDesktop(); });
            Ch(c, "app.default.browser", "Varsayılan tarayıcı", new[] { "WeeK Tarayıcı", "Sistem tarayıcısı" }, "WeeK Tarayıcı");
            c = "Tarayıcı";
            Ch(c, "browser.engine", "Arama motoru", new[] { "ddg", "wiki" }, "ddg");
            settingDefs.Add(new SettingDef { cat = c, key = "browser.home", label = "Ana sayfa", type = "text" });
            Sl(c, "browser.zoom", "Yazı boyutu (yakınlaştırma)", 0.7f, 1.6f, 1f);
            Tg(c, "browser.js", "JavaScript (sadece görünüş)", true);
            Tg(c, "browser.dnt", "Takip etme isteği gönder", true);
            Tg(c, "browser.cookies", "Üçüncü taraf çerezleri engelle", true);
            Ac(c, "Yer imlerini temizle", () => { st.D.bookmarks.Clear(); Notify("Yer imleri silindi."); });
            c = "Terminal";
            Ch(c, "term.color", "Yazı rengi", new[] { "yeşil", "beyaz", "amber", "mavi", "pembe" }, "yeşil");
            Sl(c, "term.size", "Yazı boyutu", 12f, 28f, 18f);
            Sl(c, "term.opacity", "Arka plan opaklığı", 0.3f, 1f, 0.85f);
            c = "Bildirimler";
            Tg(c, "notif.on", "Bildirimleri göster", true);
            Sl(c, "notif.time", "Bildirim süresi (sn)", 2f, 10f, 4f);
            Tg(c, "notif.lock", "Kilit ekranında göster", true);
            Ac(c, "Bildirim geçmişini temizle", () => notifications.Clear());
            c = "Güç & Pil";
            Tg(c, "power.saver", "Pil tasarrufu", false);
            Ch(c, "power.sleep", "Uyku zamanlayıcı", new[] { "Asla", "5 dk", "15 dk", "1 sa" }, "Asla");
            Ch(c, "power.button", "Güç tuşu", new[] { "Kapat", "Uyku", "Hiçbir şey" }, "Kapat");
            Tg(c, "power.fastStart", "Hızlı başlangıç", true);
            c = "Depolama";
            Info(c, "Kullanılan", () => OSState.Bytes(st.UsedBytes) + " / " + OSState.Bytes(OSState.DiskBytes));
            Info(c, "Dosya sayısı", () => st.D.files.Count.ToString());
            Tg(c, "storage.sense", "Depolama algısı (çöpü 30 günde boşalt)", false);
            Ac(c, "Çöp kutusunu boşalt", () => { st.EmptyTrash(); st.Save(); Notify("Çöp boşaltıldı."); });
            Ac(c, "İndirilenler'i temizle", () => { foreach (OSFile f in st.List("/Kullanıcı/İndirilenler")) st.Trash(f.path); st.Save(); Notify("İndirilenler temizlendi."); });
            c = "Tarih & Saat";
            Tg(c, "clock.24", "24 saat biçimi", true);
            Tg(c, "clock.sync", "Oyun saatiyle senkron", true);
            Ch(c, "tz", "Saat dilimi", new[] { "UTC-8 Los Angeles", "UTC+3 İstanbul", "UTC+0 Londra", "UTC+9 Tokyo" }, "UTC-8 Los Angeles");
            Ch(c, "week.start", "Haftanın ilk günü", new[] { "Pazartesi", "Pazar" }, "Pazartesi");
            c = "Dil & Bölge";
            Ch(c, "lang", "Görüntüleme dili", new[] { "Türkçe", "English" }, "Türkçe");
            Ch(c, "region", "Bölge", new[] { "Türkiye", "ABD", "Los Angeles" }, "Türkiye");
            Ch(c, "currency", "Para birimi", new[] { "$", "₺", "€" }, "$");
            c = "Erişilebilirlik";
            Sl(c, "a11y.text", "Yazı boyutu", 0.8f, 1.5f, 1f, true);
            Tg(c, "a11y.motion", "Hareketi azalt", false, true);
            Tg(c, "a11y.contrast", "Yüksek karşıtlık", false, true);
            Tg(c, "a11y.narrator", "Ekran okuyucu (bildirim)", false);
            Tg(c, "a11y.sticky", "Yapışkan tuşlar", false);
            Tg(c, "a11y.cursor", "Büyük imleç", false);
            c = "Oyun";
            Tg(c, "game.mode", "Oyun modu", true);
            Tg(c, "game.bar", "WeeK Game Bar", true);
            Tg(c, "game.fps", "FPS sayacı", false);
            Ch(c, "game.gpu", "Grafik tercihi", new[] { "Yüksek performans", "Güç tasarrufu" }, "Yüksek performans");
            c = "Güncelleme";
            Info(c, "Sürüm", () => "WeeKOS 2.1 (build 2611.15)");
            Ac(c, "Güncellemeleri denetle", CheckUpdates);
            Tg(c, "upd.auto", "Otomatik güncelle", true);
            Tg(c, "upd.insider", "WeeK Insider programı", false);
            c = "Geliştirici";
            Tg(c, "dev.mode", "Geliştirici modu", false);
            Tg(c, "dev.ext", "Dosya uzantılarını göster", true);
            Tg(c, "dev.hidden", "Gizli dosyaları göster", false);
            Tg(c, "notepad.mono", "Not Defteri'nde sabit genişlikli yazı", false);
            Tg(c, "notepad.autosave", "Not Defteri otomatik kaydet", false);
            Ac(c, "Kayıt Defteri'ni aç", () => OpenApp("regedit"));
            Ac(c, "Aygıt Yöneticisi'ni aç", () => OpenApp("devmgr"));
            c = "Hakkında";
            Info(c, "İşletim sistemi", () => "WeeKOS 2.1 Liquid");
            Info(c, "İşlemci", () => "WeeK Q1 Octa @ " + (BiosInt("cpu.mult", 42) / 10f).ToString("0.0") + " GHz");
            Info(c, "Bellek", () => (st.Bios("xmp", "Kapalı") == "Kapalı" ? "16" : "32") + " GB");
            Info(c, "Kurulum", () => new DateTime(st.D.created).ToString("dd.MM.yyyy"));
            Info(c, "Açılış sayısı", () => st.D.boots.ToString());
            Info(c, "Ayar sayısı", () => settingDefs.Count + " ayar · " + Apps.Count + " uygulama");
        }

        void CheckUpdates()
        {
            Notify("Güncellemeler denetleniyor...");
            After(2.5f, () => Notify(UnityEngine.Random.value < 0.5f ? "WeeKOS güncel." : "Güvenlik güncellemesi KB2611 yüklendi. Yeniden başlatma gerekmez."));
        }

        void BuildSettings(Win w)
        {
            UIFactory.Clear(w.body);
            if (string.IsNullOrEmpty(settingsCat)) settingsCat = SettingCats[0];
            RectTransform side = R(w.body, "Side", 0, 0, 0, 1, 0, 0, -260, 0);
            Glass(side, "G", 0.6f, 16f);
            ScrollRect ss; RectTransform sc = Scroll(side, out ss);
            RectTransform uh = Row(sc, 70);
            T(uh, "<b>" + User + "</b>\n<size=14>Yerel hesap · Yönetici</size>", 19, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(12, 0);
            foreach (string cat in SettingCats)
            {
                string cc = cat;
                RectTransform r = Row(sc, 44);
                Btn(r, cat, () => { settingsCat = cc; BuildSettings(w); }, cat == settingsCat ? new Color(Accent.r, Accent.g, Accent.b, 0.45f) : new Color(1, 1, 1, 0.03f), 17);
            }
            RectTransform main = R(w.body, "Main", 0, 0, 1, 1, 270, 0, 0, 0);
            ScrollRect ms; RectTransform content = Scroll(main, out ms);
            RectTransform h = Row(content, 60);
            T(h, "<b>" + settingsCat + "</b>", 32, Fg, TextAnchor.MiddleLeft);
            foreach (SettingDef d in SettingDefs)
            {
                if (d.cat != settingsCat) continue;
                SettingDef sd = d;
                float rh = d.type == "wall" ? 150 : d.type == "accent" ? 90 : 62;
                RectTransform r = Row(content, rh);
                Glass(r, "G", 0.7f, 16f);
                Text lab = T(r, d.label, 19, Fg, d.type == "wall" || d.type == "accent" ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft);
                lab.rectTransform.offsetMin = new Vector2(18, 0); lab.rectTransform.offsetMax = new Vector2(-10, d.type == "wall" || d.type == "accent" ? -10 : 0);
                Action changed = () => { st.Save(); ApplyLook(); TickSecond(); if (sd.rebuild) { settingsCat = sd.cat; RebuildDesktop(); } };
                switch (d.type)
                {
                    case "toggle":
                        {
                            bool on = st.GetB(d.key, d.def == "1");
                            RectTransform br = R(r, "T", 1, 0.5f, 1, 0.5f, -130, -22, 16, -22);
                            Btn(br, on ? "Açık" : "Kapalı", () => { st.SetB(sd.key, !st.GetB(sd.key, sd.def == "1")); changed(); if (!sd.rebuild) BuildSettings(w); }, on ? Accent : null, 17, on ? Color.white : (Color?)null);
                        }
                        break;
                    case "choice":
                        {
                            string cur = st.Get(d.key, d.def);
                            RectTransform br = R(r, "C", 1, 0.5f, 1, 0.5f, -300, -22, 16, -22);
                            Btn(br, (cur == "koyu" ? "Koyu" : cur == "acik" ? "Açık" : cur) + "  ▾", () => { int i = Array.IndexOf(sd.opts, st.Get(sd.key, sd.def)); st.Set(sd.key, sd.opts[(i + 1) % sd.opts.Length]); changed(); if (!sd.rebuild) BuildSettings(w); }, null, 17);
                        }
                        break;
                    case "slider":
                        {
                            float min = d.min, max = d.max;
                            RectTransform br = R(r, "S", 1, 0.5f, 1, 0.5f, -360, -18, 16, -18);
                            float val = st.GetF(d.key, float.Parse(d.def, System.Globalization.CultureInfo.InvariantCulture));
                            Slider s = UIFactory.Slider(br, "Sl", min, max, val, v => { st.SetF(sd.key, v); st.Save(); ApplyLook(); }, Accent);
                            if (d.rebuild)
                            {
                                RectTransform ap = R(r, "Ap", 1, 0.5f, 1, 0.5f, -470, -20, 370, -20);
                                Btn(ap, "Uygula", () => changed(), null, 15);
                            }
                        }
                        break;
                    case "text":
                        {
                            RectTransform br = R(r, "F", 1, 0.5f, 1, 0.5f, -360, -22, 16, -22);
                            InputField f = Field(br, "", st.Get(d.key, d.key == "user" ? User : ""), 40, 18);
                            f.onEndEdit.AddListener(v => { st.Set(sd.key, v); changed(); });
                        }
                        break;
                    case "action":
                        {
                            RectTransform br = R(r, "A", 1, 0.5f, 1, 0.5f, -200, -22, 16, -22);
                            Btn(br, "Çalıştır", () => { sd.act(); BuildSettings(w); }, null, 17);
                        }
                        break;
                    case "info":
                        {
                            Func<string> fn; string v = infoFns.TryGetValue(d.cat + "|" + d.label, out fn) ? fn() : "";
                            Text t = T(r, v, 18, Sub, TextAnchor.MiddleRight); t.rectTransform.offsetMax = new Vector2(-18, 0);
                        }
                        break;
                    case "accent":
                        {
                            RectTransform row = R(r, "Acc", 0, 0, 1, 0, 18, 10, 18, -50);
                            HorizontalLayoutGroup hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = false; hl.childControlHeight = false;
                            for (int i = 0; i < Accents.Length; i++)
                            {
                                int ii = i;
                                RectTransform cell = UIFactory.Rect(row, "C", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); cell.sizeDelta = new Vector2(40, 40);
                                Image img = Fill(cell, "D", Accents[i], 20f);
                                if (st.GetI("accent", 0) == i) { Outline o = img.gameObject.AddComponent<Outline>(); o.effectColor = Fg; o.effectDistance = new Vector2(3, -3); }
                                Button b = img.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => { st.SetI("accent", ii); changed(); });
                            }
                        }
                        break;
                    case "wall":
                        {
                            RectTransform row = R(r, "Walls", 0, 0, 1, 0, 18, 10, 18, -105);
                            HorizontalLayoutGroup hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = false; hl.childControlHeight = false;
                            for (int i = 0; i < Walls.Length; i++)
                            {
                                int ii = i;
                                RectTransform cell = UIFactory.Rect(row, "W", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero); cell.sizeDelta = new Vector2(110, 90);
                                Image img = UIFactory.Img(cell, "G", UIFactory.Gradient(Walls[i][0], Walls[i][1]), Color.white); img.raycastTarget = true;
                                if (st.GetI("wall", 0) == i) { Outline o = img.gameObject.AddComponent<Outline>(); o.effectColor = Accent; o.effectDistance = new Vector2(4, -4); }
                                Button b = img.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => { st.SetB("wall.custom", true); st.SetI("wall", ii); st.Set("wall.text", VirusRunning("wallpaper") ? "HACKED" : st.Get("wall.text")); changed(); });
                                Text t = UIFactory.Label(cell, "N", WallNames[i], 12, Color.white, TextAnchor.LowerCenter);
                            }
                        }
                        break;
                }
            }
        }

        // ------------------------------------------------------------------ store

        static readonly string[] StoreDesc = { "Klasik yılan oyunu", "Mayın tarlası, 9×9", "Bilgisayara karşı XOX", "Çiz, kaydet", "Resim görüntüleyici", "Los Angeles hava durumu", "Kronometre ve zamanlayıcı", "Aylık takvim", "Yapışkan notlar", "Zar at, yazı-tura", "Sanal piyano", "Borsa takibi" };

        void BuildStore(Win w)
        {
            UIFactory.Clear(w.body);
            ScrollRect sr; RectTransform content = Scroll(w.body, out sr);
            RectTransform h = Row(content, 90);
            T(h, "<b>WeeK Store</b>\n<size=16>Ücretsiz uygulamalar · yüklemek için dokun</size>", 30, Fg, TextAnchor.MiddleLeft);
            for (int i = 0; i < OSState.OptionalApps.Length; i++)
            {
                string id = OSState.OptionalApps[i];
                AppInfo a = App(id); if (a == null) continue;
                bool inst = st.D.installed.Contains(id);
                RectTransform r = Row(content, 84);
                Glass(r, "G", 0.7f, 18f);
                RectTransform ic = R(r, "Ic", 0, 0, 0, 1, 10, 10, -74, 10);
                AppIcon(ic, a, () => { if (inst) OpenApp(id); }, 28);
                Text t = T(r, "<b>" + a.name + "</b>\n<size=15>" + StoreDesc[i] + "  ·  " + (1 + i % 5) + "," + (i * 3 % 10) + " MB  ·  ★ " + (4 + (i % 10) / 10f).ToString("0.0") + "</size>", 19, Fg, TextAnchor.MiddleLeft);
                t.rectTransform.offsetMin = new Vector2(94, 0); t.rectTransform.offsetMax = new Vector2(-300, 0);
                RectTransform b1 = R(r, "B", 1, 0.5f, 1, 0.5f, -290, -24, 150, -24);
                if (inst) Btn(b1, "Aç", () => OpenApp(id), Accent, 18, Color.white); else Btn(b1, "Yükle", () => InstallApp(w, id), Accent, 18, Color.white);
                RectTransform b2 = R(r, "U", 1, 0.5f, 1, 0.5f, -144, -24, 12, -24);
                if (inst) Btn(b2, "Kaldır", () => { st.D.installed.Remove(id); CloseWindow(id); st.Save(); BuildStore(w); }, new Color(1, 0.3f, 0.3f, 0.35f), 16);
            }
        }

        void InstallApp(Win w, string id)
        {
            if (!Online) { Notify("Yüklemek için internet gerekli (Wi-Fi?)."); return; }
            Notify(App(id).name + " indiriliyor...");
            After(1.6f, () => { if (!st.D.installed.Contains(id)) st.D.installed.Add(id); st.AddFile("/Programlar/" + App(id).name + ".app", false, "app:" + id, true); st.Save(); Notify(App(id).name + " yüklendi."); if (w.root != null) BuildStore(w); });
        }

        // ------------------------------------------------------------------ defender

        void BuildDefender(Win w)
        {
            UIFactory.Clear(w.body);
            int n = ActiveVirusCount;
            bool rt = st.GetB("def.realtime", true);
            RectTransform head = R(w.body, "H", 0, 1, 1, 1, 0, -170, 0, 0);
            Glass(head, "G", 0.9f, 20f);
            T(head, (n == 0 ? "<color=#4EE38E>✓</color>" : "<color=#FF4A5C>⚠</color>") + "  <b>" + (n == 0 ? (rt ? "Cihazın korunuyor" : "Koruma kapalı!") : n + " tehdit bulundu") + "</b>\n<size=17>Gerçek zamanlı koruma: " + (rt ? "açık" : "<color=#FF6060>kapalı</color>") + " · Güvenlik duvarı: " + (st.GetB("def.firewall", true) ? "açık" : "kapalı") + " · Son tarama: " + st.Get("def.last", "hiç") + "</size>", 28, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMin = new Vector2(24, 0);
            RectTransform tools = R(w.body, "Tools", 0, 1, 1, 1, 0, -240, 0, 180);
            HorizontalLayoutGroup hl = tools.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 8; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            Text prog = T(w.body, "", 20, Fg, TextAnchor.UpperLeft); SetA(prog.rectTransform, 0, 0, 1, 1); prog.rectTransform.offsetMin = new Vector2(10, 10); prog.rectTransform.offsetMax = new Vector2(-10, -256);
            Action<float> scan = secs =>
            {
                float start = Time.unscaledTime; int files = st.D.files.Count;
                w.tick = () =>
                {
                    float p = Mathf.Clamp01((Time.unscaledTime - start) / secs);
                    int idx = Mathf.Min(files - 1, Mathf.FloorToInt(p * files));
                    prog.text = "Taranıyor... %" + Mathf.RoundToInt(p * 100) + "\n" + (idx >= 0 && idx < st.D.files.Count ? st.D.files[idx].path : "");
                    if (p >= 1f)
                    {
                        w.tick = null;
                        st.Set("def.last", Clock());
                        int found = ActiveVirusCount + st.D.files.FindAll(f => !f.trash && f.data != null && f.data.StartsWith("VIRUS")).Count;
                        if (found == 0) { prog.text = "Tarama bitti. Tehdit yok. ✓"; return; }
                        prog.text = found + " tehdit bulundu ve karantinaya alındı:\n";
                        foreach (OSVirus v in st.D.viruses) prog.text += "  ☣ " + v.name + " — " + VirusName(v.type) + "\n";
                        CureAll();
                        foreach (OSFile f in st.D.files.ToArray()) if (!f.trash && f.data != null && f.data.StartsWith("VIRUS")) st.DeleteForever(f.path);
                        st.Save(); RefreshDesktopIcons();
                        Notify("WeeK Defender " + found + " tehdidi temizledi.");
                    }
                };
            };
            Btn(tools, "Hızlı tarama", () => scan(4f), Accent, 18, Color.white);
            Btn(tools, "Tam tarama", () => scan(10f), null, 18);
            Btn(tools, rt ? "Korumayı kapat" : "Korumayı aç", () => { st.SetB("def.realtime", !rt); st.Save(); BuildDefender(w); }, rt ? new Color(1, 0.3f, 0.3f, 0.35f) : new Color(0.3f, 0.8f, 0.4f, 0.5f), 18);
            Btn(tools, "Duvar: " + (st.GetB("def.firewall", true) ? "açık" : "kapalı"), () => { st.SetB("def.firewall", !st.GetB("def.firewall", true)); st.Save(); BuildDefender(w); }, null, 18);
        }

        // ------------------------------------------------------------------ task manager

        void BuildTaskManager(Win w)
        {
            UIFactory.Clear(w.body);
            Text perf = T(w.body, "", 19, Fg, TextAnchor.UpperLeft, true); SetA(perf.rectTransform, 0, 0.62f, 1, 1); perf.rectTransform.offsetMin = new Vector2(10, 0);
            RectTransform listRt = R(w.body, "L", 0, 0, 1, 0.62f);
            ScrollRect sr; RectTransform content = Scroll(listRt, out sr);
            float next = 0;
            List<float> cpuHist = new List<float>();
            Action fill = () =>
            {
                UIFactory.Clear(content);
                foreach (Win ow in wins.ToArray())
                {
                    if (ow == w) continue;
                    Win oo = ow;
                    RectTransform r = Row(content, 46);
                    T(r, "▣  " + ow.title, 18, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMax = new Vector2(-170, 0);
                    RectTransform b = R(r, "K", 1, 0, 1, 1, -160, 3, 0, 3); Btn(b, "Görevi sonlandır", () => CloseWindow(oo), new Color(1, 0.3f, 0.3f, 0.35f), 14);
                }
                foreach (OSVirus v in st.D.viruses)
                {
                    if (!v.active) continue;
                    OSVirus vv = v;
                    RectTransform r = Row(content, 46);
                    T(r, "<color=#FF6060>⚙  " + v.name + ".exe</color>  " + (killedUntilReboot.Contains(v.name) ? "(durduruldu)" : "(arka plan)"), 18, Fg, TextAnchor.MiddleLeft).rectTransform.offsetMax = new Vector2(-170, 0);
                    RectTransform b = R(r, "K", 1, 0, 1, 1, -160, 3, 0, 3); Btn(b, "Görevi sonlandır", () => KillVirusProcess(vv.name), new Color(1, 0.3f, 0.3f, 0.35f), 14);
                }
                foreach (string s in new[] { "wk-kernel", "wk-masaustu", "wk-cam", "wk-ses", "wk-ag" }) { RectTransform r = Row(content, 40); T(r, "◇  " + s + "  (sistem)", 16, Sub, TextAnchor.MiddleLeft); }
            };
            fill();
            w.tick = () =>
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 1f;
                bool miner = VirusRunning("miner");
                float cpu = miner ? UnityEngine.Random.Range(94f, 100f) : Mathf.Clamp(6 + wins.Count * 4 + UnityEngine.Random.Range(-3f, 6f) + ActiveVirusCount * 8, 1, 100);
                cpuHist.Add(cpu); if (cpuHist.Count > 40) cpuHist.RemoveAt(0);
                StringBuilder g = new StringBuilder();
                foreach (float c in cpuHist) g.Append(c > 87 ? '█' : c > 62 ? '▆' : c > 37 ? '▄' : c > 12 ? '▂' : '▁');
                int ram = 2400 + wins.Count * 180 + ActiveVirusCount * 900, tot = st.Bios("xmp", "Kapalı") == "Kapalı" ? 16384 : 32768;
                perf.text = "CPU  %" + cpu.ToString("0").PadLeft(3) + "  " + g + "\nRAM  " + ram + " / " + tot + " MB  [" + new string('█', ram * 20 / tot) + new string('·', 20 - ram * 20 / tot) + "]\nGPU  %" + UnityEngine.Random.Range(2, 12) + "     Disk %" + UnityEngine.Random.Range(0, 5) + "     Ağ " + (Online ? UnityEngine.Random.Range(0, 300) + " Kbps" : "kapalı") + "\nSıcaklık " + CpuTemp().ToString("0") + "°C   Fan " + FanRpm() + " RPM   İşlem: " + (7 + wins.Count + ActiveVirusCount) + "   Açık kalma: " + Mathf.RoundToInt(Time.unscaledTime - sessionStart) + " sn" + (miner ? "\n<color=#FF6060>⚠ Bilinmeyen bir işlem işlemciyi %100 kullanıyor!</color>" : "");
                perf.supportRichText = true;
                if (cpuHist.Count % 3 == 0) fill();
            };
        }

        // ------------------------------------------------------------------ calculator

        void BuildCalc(Win w)
        {
            if (!w.max) w.root.sizeDelta = new Vector2(460, 680);
            Text disp = T(w.body, "0", 52, Fg, TextAnchor.MiddleRight); SetA(disp.rectTransform, 0, 0.8f, 1, 1); disp.rectTransform.offsetMax = new Vector2(-14, 0);
            Text expr = T(w.body, "", 18, Sub, TextAnchor.UpperRight); SetA(expr.rectTransform, 0, 0.92f, 1, 1); expr.rectTransform.offsetMax = new Vector2(-14, 0);
            RectTransform grid = R(w.body, "G", 0, 0, 1, 0.78f);
            GridLayoutGroup gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.spacing = new Vector2(8, 8); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
            string cur = "";
            string[] keys = { "C", "(", ")", "÷", "7", "8", "9", "×", "4", "5", "6", "-", "1", "2", "3", "+", "±", "0", ".", "=", "√", "x²", "%", "⌫" };
            Action resize = () => { Rect rr = grid.rect; gl.cellSize = new Vector2((rr.width - 24) / 4f, (rr.height - 40) / 6f); };
            foreach (string k in keys)
            {
                string kk = k;
                bool op = "÷×-+=".Contains(k);
                Btn(grid, k, () =>
                {
                    double r;
                    switch (kk)
                    {
                        case "C": cur = ""; expr.text = ""; break;
                        case "⌫": if (cur.Length > 0) cur = cur.Substring(0, cur.Length - 1); break;
                        case "=": if (TryEval(cur, out r)) { expr.text = cur + " ="; cur = r.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); } else expr.text = "Hata"; break;
                        case "±": cur = cur.StartsWith("-") ? cur.Substring(1) : "-" + cur; break;
                        case "√": if (TryEval(cur, out r)) { expr.text = "√(" + cur + ")"; cur = Math.Sqrt(r).ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); } break;
                        case "x²": if (TryEval(cur, out r)) { expr.text = "(" + cur + ")²"; cur = (r * r).ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); } break;
                        case "%": if (TryEval(cur, out r)) cur = (r / 100).ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); break;
                        default: cur += kk; break;
                    }
                    disp.text = cur.Length == 0 ? "0" : cur;
                }, op ? Accent : null, 28, op ? Color.white : (Color?)null);
            }
            w.tick = resize;
        }
    }
}
