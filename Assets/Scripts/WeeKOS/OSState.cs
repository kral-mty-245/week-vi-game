using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ViceCity
{
    [Serializable] public class OSFile { public string path; public bool dir; public string data = ""; public long time; public bool sys; public bool trash; public string from; }
    [Serializable] public class OSKV { public string k, v; }
    [Serializable] public class OSVirus { public string name, type; public bool active = true; public long made; }

    /// <summary>Everything one flat's WeeKOS computer remembers: files, settings, BIOS, viruses. Saved as JSON per flat.</summary>
    [Serializable]
    public class OSData
    {
        public List<OSFile> files = new List<OSFile>();
        public List<OSKV> set = new List<OSKV>();
        public List<OSKV> bios = new List<OSKV>();
        public List<OSVirus> viruses = new List<OSVirus>();
        public List<string> installed = new List<string>();
        public List<string> history = new List<string>();
        public List<string> bookmarks = new List<string>();
        public List<string> termHistory = new List<string>();
        public int bootFails;
        public int boots;
        public long created;
        public bool setupDone;
        public long uptimeTotal;
    }

    public class OSState
    {
        public const string Kernel = "/WeeKOS/Çekirdek/kernel.wk";
        public static readonly string[] SystemFiles =
        {
            "/WeeKOS/Çekirdek/kernel.wk", "/WeeKOS/Çekirdek/boot.cfg", "/WeeKOS/Çekirdek/wkload.sys", "/WeeKOS/Çekirdek/hal.dll",
            "/WeeKOS/Sürücüler/ekran.drv", "/WeeKOS/Sürücüler/ses.drv", "/WeeKOS/Sürücüler/ag.drv", "/WeeKOS/Sürücüler/usb.drv",
            "/WeeKOS/Sistem/masaustu.wkx", "/WeeKOS/Sistem/cam.shader", "/WeeKOS/Sistem/defender.wkx", "/WeeKOS/Sistem/kayit.db",
        };
        public static readonly string[] OptionalApps = { "snake", "mines", "xox", "paint", "photos", "weather", "clock", "calendar", "notes2", "dice", "piano", "stocks" };

        public readonly int Flat;
        public OSData D;
        readonly Dictionary<string, string> set = new Dictionary<string, string>();
        readonly Dictionary<string, string> bios = new Dictionary<string, string>();

        public OSState(int flat) { Flat = flat; Load(); }

        string FilePath { get { return Path.Combine(Application.persistentDataPath, "weekos_flat" + Flat + ".json"); } }

        public void Load()
        {
            D = null;
            try { if (File.Exists(FilePath)) D = JsonUtility.FromJson<OSData>(File.ReadAllText(FilePath)); }
            catch (Exception e) { Debug.LogWarning("[WeeKOS] load: " + e.Message); }
            if (D == null) { D = new OSData(); D.created = Now; Seed(); }
            set.Clear(); foreach (OSKV kv in D.set) set[kv.k] = kv.v;
            bios.Clear(); foreach (OSKV kv in D.bios) bios[kv.k] = kv.v;
        }

        public void Save()
        {
            D.set.Clear(); foreach (var kv in set) D.set.Add(new OSKV { k = kv.Key, v = kv.Value });
            D.bios.Clear(); foreach (var kv in bios) D.bios.Add(new OSKV { k = kv.Key, v = kv.Value });
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(D)); }
            catch (Exception e) { Debug.LogWarning("[WeeKOS] save: " + e.Message); }
        }

        public static long Now { get { return DateTime.Now.Ticks; } }

        // ------------------------------------------------------------------ settings

        public string Get(string k, string def = "") { string v; return set.TryGetValue(k, out v) ? v : def; }
        public bool GetB(string k, bool def = false) { string v; return set.TryGetValue(k, out v) ? v == "1" : def; }
        public int GetI(string k, int def = 0) { string v; int i; return set.TryGetValue(k, out v) && int.TryParse(v, out i) ? i : def; }
        public float GetF(string k, float def = 0f) { string v; float f; return set.TryGetValue(k, out v) && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) ? f : def; }
        public void Set(string k, string v) { set[k] = v; }
        public void SetB(string k, bool v) { set[k] = v ? "1" : "0"; }
        public void SetI(string k, int v) { set[k] = v.ToString(); }
        public void SetF(string k, float v) { set[k] = v.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        public IEnumerable<KeyValuePair<string, string>> AllSettings { get { return set; } }
        public void ClearSettings() { set.Clear(); }

        public string Bios(string k, string def) { string v; return bios.TryGetValue(k, out v) ? v : def; }
        public void SetBios(string k, string v) { bios[k] = v; }
        public void ClearBios() { bios.Clear(); }
        public Dictionary<string, string> BiosCopy() { return new Dictionary<string, string>(bios); }
        public void BiosRestore(Dictionary<string, string> b) { bios.Clear(); foreach (var kv in b) bios[kv.Key] = kv.Value; }

        // ------------------------------------------------------------------ files

        public void Seed()
        {
            D.files.Clear();
            foreach (string d in new[] { "/WeeKOS", "/WeeKOS/Çekirdek", "/WeeKOS/Sürücüler", "/WeeKOS/Sistem", "/Kullanıcı", "/Kullanıcı/Masaüstü", "/Kullanıcı/Belgeler", "/Kullanıcı/İndirilenler", "/Kullanıcı/Resimler", "/Kullanıcı/Müzik", "/Kullanıcı/Videolar", "/Programlar" })
                AddFile(d, true, "", d.StartsWith("/WeeKOS"));
            RestoreSystemFiles();
            AddFile("/Kullanıcı/Belgeler/beni_oku.txt", false, "WeeKOS'a hoş geldin!\n\n- Uygulamalar alttaki dock'ta ve W menüsünde.\n- Dosyalarını burada sakla.\n- Terminal'de 'help' yaz.\n- Açılışta DEL: BIOS, F8: Kurtarma.\n\nİyi eğlenceler.", false);
            AddFile("/Kullanıcı/Belgeler/alisveris.txt", false, "- ekmek\n- süt\n- yumurta\n- yeni araba (?)", false);
            AddFile("/Kullanıcı/Masaüstü/notlar.txt", false, "Masaüstü notu.", false);
            AddFile("/Programlar/WeeK Tarayıcı.app", false, "app:browser", true);
            AddFile("/Programlar/Terminal.app", false, "app:terminal", true);
        }

        public void RestoreSystemFiles()
        {
            foreach (string f in SystemFiles)
            {
                OSFile x = Find(f);
                if (x == null) AddFile(f, false, "WEEKOS SYSTEM FILE  " + Path.GetFileName(f) + "  build 2.1", true);
                else x.trash = false;
            }
        }

        public bool SystemIntact
        {
            get { foreach (string f in SystemFiles) { OSFile x = Find(f); if (x == null || x.trash) return false; } return true; }
        }

        public int MissingSystem { get { int n = 0; foreach (string f in SystemFiles) { OSFile x = Find(f); if (x == null || x.trash) n++; } return n; } }

        public OSFile Find(string path) { for (int i = 0; i < D.files.Count; i++) if (D.files[i].path == path) return D.files[i]; return null; }
        public bool Exists(string path) { OSFile f = Find(path); return f != null && !f.trash; }
        public bool IsDir(string path) { if (path == "/") return true; OSFile f = Find(path); return f != null && f.dir && !f.trash; }

        public OSFile AddFile(string path, bool dir, string data, bool sys = false)
        {
            OSFile f = Find(path);
            if (f == null) { f = new OSFile { path = path }; D.files.Add(f); }
            f.dir = dir; f.data = data ?? ""; f.time = Now; f.sys = sys; f.trash = false;
            string parent = Parent(path);
            if (parent != "/" && !IsDir(parent)) AddFile(parent, true, "", sys);
            return f;
        }

        public static string Parent(string p) { int i = p.LastIndexOf('/'); return i <= 0 ? "/" : p.Substring(0, i); }
        public static string Name(string p) { int i = p.LastIndexOf('/'); return i < 0 ? p : p.Substring(i + 1); }
        public static string Join(string dir, string name) { return (dir == "/" ? "" : dir) + "/" + name; }

        public List<OSFile> List(string dir, bool trash = false)
        {
            List<OSFile> r = new List<OSFile>();
            foreach (OSFile f in D.files)
            {
                if (trash) { if (f.trash && (f.from == null || !f.from.StartsWith("/") || true) && Parent(f.path) == "/.Çöp") r.Add(f); continue; }
                if (!f.trash && Parent(f.path) == dir) r.Add(f);
            }
            r.Sort((a, b) => a.dir != b.dir ? (a.dir ? -1 : 1) : string.Compare(Name(a.path), Name(b.path), StringComparison.OrdinalIgnoreCase));
            return r;
        }

        /// <summary>Moves a file (and its children) to the trash. Returns false for a missing path.</summary>
        public bool Trash(string path)
        {
            OSFile f = Find(path);
            if (f == null || f.trash) return false;
            string stamp = DateTime.Now.Ticks.ToString().Substring(10);
            string nb = "/.Çöp/" + Name(path) + "~" + stamp;
            List<OSFile> kids = new List<OSFile>();
            foreach (OSFile c in D.files) if (c.path.StartsWith(path + "/")) kids.Add(c);
            foreach (OSFile c in kids) { c.from = c.path; c.path = nb + c.path.Substring(path.Length); c.trash = true; }
            f.from = f.path; f.path = nb; f.trash = true;
            return true;
        }

        public void RestoreFromTrash(OSFile f)
        {
            if (f == null || !f.trash || string.IsNullOrEmpty(f.from)) return;
            string oldRoot = f.path, newRoot = f.from;
            foreach (OSFile c in D.files)
                if (c.path.StartsWith(oldRoot + "/")) { c.path = newRoot + c.path.Substring(oldRoot.Length); c.trash = false; }
            f.path = newRoot; f.trash = false;
            if (Parent(newRoot) != "/" && !IsDir(Parent(newRoot))) AddFile(Parent(newRoot), true, "");
        }

        public void EmptyTrash() { D.files.RemoveAll(f => f.trash); }
        public void DeleteForever(string path) { D.files.RemoveAll(f => f.path == path || f.path.StartsWith(path + "/")); }

        public bool Rename(string path, string newName)
        {
            if (string.IsNullOrEmpty(newName) || newName.Contains("/")) return false;
            string np = Join(Parent(path), newName);
            if (Exists(np)) return false;
            foreach (OSFile c in D.files)
            {
                if (c.path == path) c.path = np;
                else if (c.path.StartsWith(path + "/")) c.path = np + c.path.Substring(path.Length);
            }
            return true;
        }

        public bool Copy(string src, string dstDir)
        {
            OSFile f = Find(src);
            if (f == null || f.trash || !IsDir(dstDir)) return false;
            string name = Name(src), dst = Join(dstDir, name);
            int n = 2;
            while (Exists(dst)) dst = Join(dstDir, Path.GetFileNameWithoutExtension(name) + " (" + (n++) + ")" + Path.GetExtension(name));
            List<OSFile> add = new List<OSFile>();
            foreach (OSFile c in D.files)
                if (!c.trash && (c.path == src || c.path.StartsWith(src + "/")))
                    add.Add(new OSFile { path = dst + c.path.Substring(src.Length), dir = c.dir, data = c.data, time = Now });
            D.files.AddRange(add);
            return true;
        }

        public long SizeOf(OSFile f)
        {
            if (!f.dir) return (f.data ?? "").Length + 64;
            long s = 0;
            foreach (OSFile c in D.files) if (!c.trash && c.path.StartsWith(f.path + "/") && !c.dir) s += (c.data ?? "").Length + 64;
            return s;
        }

        public long UsedBytes { get { long s = 0; foreach (OSFile f in D.files) if (!f.dir) s += (f.data ?? "").Length + 64; return s + 18L * 1024 * 1024 * 1024; } }
        public const long DiskBytes = 1000L * 1024 * 1024 * 1024;

        public static string Bytes(long b)
        {
            if (b < 1024) return b + " B";
            if (b < 1024 * 1024) return (b / 1024f).ToString("0.0") + " KB";
            if (b < 1024L * 1024 * 1024) return (b / 1048576f).ToString("0.0") + " MB";
            return (b / 1073741824f).ToString("0.0") + " GB";
        }

        public string Resolve(string cwd, string p)
        {
            if (string.IsNullOrEmpty(p)) return cwd;
            string full = p.StartsWith("/") ? p : Join(cwd, p);
            List<string> parts = new List<string>();
            foreach (string s in full.Split('/'))
            {
                if (s == "" || s == ".") continue;
                if (s == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
                parts.Add(s);
            }
            return "/" + string.Join("/", parts.ToArray());
        }

        // ------------------------------------------------------------------ apps

        public bool Installed(string id) { return Array.IndexOf(OptionalApps, id) < 0 || D.installed.Contains(id); }
    }
}
