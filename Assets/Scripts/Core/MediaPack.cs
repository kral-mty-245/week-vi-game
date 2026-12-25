using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// 4.12: the radio songs and the TV videos are no longer inside the game (smaller download). The first time the
    /// player turns on the radio or a TV, the game pauses and asks whether to download that pack; the files go to
    /// persistentDataPath/Media and are used from there afterwards. Builds that still ship the files in
    /// StreamingAssets keep working (that copy is used when present).
    /// </summary>
    public class MediaPack : MonoBehaviour
    {
        public enum Pack { Radio, Tv }
        public const string BaseUrl = "https://github.com/kral-mty-245/week-vi/releases/download/media-1/";
        static readonly string[] RadioFiles = { "verity.mp3", "manifest.mp3", "basayim.mp3" };
        /// <summary>The TV channels. Linux can only decode WebM (VP8), everything else gets the MP4 clips.</summary>
        public static readonly string[] TvFiles = GInput.Linux ? new[] { "tv_verity.webm", "tv_apoya.webm", "tv_cokhaber.webm" } : new[] { "tv_verity.mp4", "tv_apoya.mp4", "tv_cokhaber.mp4" };
        static readonly string[] SizeText = { "≈ 63 MB", "≈ 32 MB" };

        static MediaPack inst;
        static bool asking;
        static readonly bool[] declined = new bool[2];

        static string[] Files(Pack p) { return p == Pack.Radio ? RadioFiles : TvFiles; }
        static string Sub(Pack p) { return p == Pack.Radio ? "Radio" : "Videos"; }
        static string LocalDir(Pack p) { return Path.Combine(Path.Combine(Application.persistentDataPath, "Media"), Sub(p)); }

        // an older download may miss a file that was added later
        static bool All(Pack p) { foreach (string f in Files(p)) if (!File.Exists(Path.Combine(LocalDir(p), f)) && !(f == "basayim.mp3" && File.Exists(Path.Combine(LocalDir(p), "apoya.mp3")))) return false; return true; }
        /// <summary>The file of a station; the older song stands in while the newer one is not there.</summary>
        public static string Song(string f) { return f == "basayim.mp3" && !File.Exists(Path.Combine(LocalDir(Pack.Radio), f)) ? "apoya.mp3" : f; }

        /// <summary>True when the pack can play (downloaded, or still shipped inside this build).</summary>
        public static bool Ready(Pack p)
        {
            if (File.Exists(Path.Combine(LocalDir(p), ".done")) && All(p)) return true;
#if !UNITY_ANDROID || UNITY_EDITOR
            string shipped = Path.Combine(Path.Combine(Application.streamingAssetsPath, Sub(p)), Files(p)[0]);
            if (File.Exists(shipped)) return true;
#endif
            return false;
        }

        /// <summary>URL to load a pack file from: the downloaded copy, else the copy shipped in StreamingAssets.</summary>
        public static string Url(Pack p, string file)
        {
            string local = Path.Combine(LocalDir(p), file);
            if (File.Exists(local)) return new Uri(local).AbsoluteUri;
            string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, Sub(p)), file);
#if UNITY_ANDROID && !UNITY_EDITOR
            return path;   // jar:file://... inside the APK
#else
            try { return new Uri(Path.GetFullPath(path)).AbsoluteUri; } catch (Exception) { return path; }
#endif
        }

        /// <summary>Asks (once per session per pack) whether to download; onReady runs after a successful download.</summary>
        public static void Ask(Pack p, Action onReady)
        {
            if (Ready(p)) { if (onReady != null) onReady(); return; }
            if (asking || declined[(int)p]) return;
            if (inst == null) inst = new GameObject("MediaPack").AddComponent<MediaPack>();
            inst.Show(p, onReady);
        }

        // ------------------------------------------------------------------ the big "game paused" dialog

        GameObject canvasGo;
        Text title, body, status;
        Image bar;
        GameObject buttons;
        float prevScale = 1f;

        void Show(Pack p, Action onReady)
        {
            asking = true;
            prevScale = Time.timeScale;
            Time.timeScale = 0f;
            if (AudioManager.I != null) AudioListener.pause = true;
            Build();
            title.text = "OYUN DURDU";
            body.text = p == Pack.Radio
                ? "Radyo şarkıları oyunla birlikte gelmiyor (oyun daha az yer kaplasın diye).\n\nRadyoları indirmek ister misin?  (" + SizeText[0] + ")"
                : "Televizyon videoları oyunla birlikte gelmiyor (oyun daha az yer kaplasın diye).\n\nTelevizyon videolarını indirmek ister misin?  (" + SizeText[1] + ")";
            status.text = "Wi-Fi önerilir. İndirdikten sonra bir daha sorulmaz.";
            bar.fillAmount = 0f;
            buttons.SetActive(true);
            foreach (Transform c in buttons.transform) Destroy(c.gameObject);
            UIFactory.Button(buttons.transform, "Yes", "İNDİR", () => StartCoroutine(Download(p, onReady)), UITheme.Good, 30);
            UIFactory.Button(buttons.transform, "No", "ŞİMDİ DEĞİL", () => { declined[(int)p] = true; Close(); }, UITheme.Bad, 30);
            // QA: -vcMediaYes presses İNDİR by itself (headless download test)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcMediaYes") >= 0) StartCoroutine(Download(p, onReady));
        }

        void Build()
        {
            if (canvasGo != null) { canvasGo.SetActive(true); return; }
            canvasGo = new GameObject("MediaPrompt");
            canvasGo.transform.SetParent(transform, false);
            Canvas cv = canvasGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 900;
            CanvasScaler sc = canvasGo.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            Transform root = canvasGo.transform;
            RectTransform dim = UIFactory.Rect(root, "Dim", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.82f);
            RectTransform box = UIFactory.Panel(root, "Box", new Color(0.05f, 0.07f, 0.12f, 0.98f), 18f);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(1180f, 640f);
            box.anchoredPosition = Vector2.zero;
            title = UIFactory.Label(box, "Title", "", 76, UITheme.Amber, TextAnchor.UpperCenter, UITheme.Display);
            Place(title.rectTransform, 30f, 110f);
            body = UIFactory.Label(box, "Body", "", 36, Color.white, TextAnchor.UpperCenter);
            Place(body.rectTransform, 150f, 230f);
            RectTransform back = UIFactory.Rect(box, "BarBack", new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0f, -420f), new Vector2(0f, -396f));
            back.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
            RectTransform fill = UIFactory.Rect(back, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bar = fill.gameObject.AddComponent<Image>();
            bar.color = UITheme.Cyan;
            bar.type = Image.Type.Filled; bar.fillMethod = Image.FillMethod.Horizontal; bar.fillAmount = 0f;
            bar.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            status = UIFactory.Label(box, "Status", "", 28, UITheme.Muted, TextAnchor.UpperCenter);
            Place(status.rectTransform, 432f, 40f);
            RectTransform br = UIFactory.Rect(box, "Buttons", new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 40f), new Vector2(0f, 130f));
            HorizontalLayoutGroup h = br.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 40f; h.childForceExpandWidth = true; h.childForceExpandHeight = true; h.childControlWidth = true; h.childControlHeight = true;
            buttons = br.gameObject;
        }

        static void Place(RectTransform r, float top, float height)
        {
            r.anchorMin = new Vector2(0.05f, 1f); r.anchorMax = new Vector2(0.95f, 1f);
            r.offsetMin = new Vector2(0f, -top - height); r.offsetMax = new Vector2(0f, -top);
        }

        IEnumerator Download(Pack p, Action onReady)
        {
            buttons.SetActive(false);
            string dir = LocalDir(p);
            Directory.CreateDirectory(dir);
            string[] files = Files(p);
            for (int i = 0; i < files.Length; i++)
            {
                string dst = Path.Combine(dir, files[i]), tmp = dst + ".part";
                // UnityWebRequest only: a background HttpClient hung the whole game (4.12.0 zip)
                if (File.Exists(dst)) continue;   // a file of an earlier download
                string url = BaseUrl + files[i];
                using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    req.downloadHandler = new DownloadHandlerFile(tmp) { removeFileOnAbort = true };
                    UnityWebRequestAsyncOperation op = req.SendWebRequest();
                    float t0 = Time.realtimeSinceStartup, nextLog = t0 + 2f;
                    int f0 = Time.frameCount;
                    while (!op.isDone)
                    {
                        bar.fillAmount = (i + req.downloadProgress) / files.Length;
                        status.text = "İndiriliyor... " + Mathf.RoundToInt(bar.fillAmount * 100f) + "%  (" + (i + 1) + "/" + files.Length + ")  "
                                      + (req.downloadedBytes / 1048576f).ToString("0.0") + " MB";
                        if (Time.realtimeSinceStartup > nextLog)
                        {
                            nextLog += 2f;
                            float el = Time.realtimeSinceStartup - t0;
                            Debug.Log("[MediaPack] " + files[i] + " " + (req.downloadedBytes / 1048576f).ToString("0.0") + " MB in " + el.ToString("0.0")
                                      + " s, fps " + ((Time.frameCount - f0) / el).ToString("0"));
                        }
                        yield return null;
                    }
                    Debug.Log("[MediaPack] " + files[i] + " done: " + req.result + " " + (req.downloadedBytes / 1048576f).ToString("0.0") + " MB in "
                              + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
                    if (req.responseCode == 404 && files[i] == "basayim.mp3") { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } files = (string[])files.Clone(); files[i--] = "apoya.mp3"; continue; }
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        status.text = "İndirilemedi: " + req.error + ". İnternet bağlantını kontrol et.";
                        try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                        buttons.SetActive(true);
                        foreach (Transform c in buttons.transform) Destroy(c.gameObject);
                        UIFactory.Button(buttons.transform, "Retry", "TEKRAR DENE", () => StartCoroutine(Download(p, onReady)), UITheme.Good, 30);
                        UIFactory.Button(buttons.transform, "No", "VAZGEÇ", () => { declined[(int)p] = true; Close(); }, UITheme.Bad, 30);
                        yield break;
                    }
                }
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(tmp, dst);
            }
            File.WriteAllText(Path.Combine(dir, ".done"), DateTime.UtcNow.ToString("o"));
            bar.fillAmount = 1f;
            status.text = "Hazır!";
            yield return new WaitForSecondsRealtime(0.6f);
            Close();
            if (onReady != null) onReady();
        }

        void Close()
        {
            asking = false;
            if (canvasGo != null) canvasGo.SetActive(false);
            Time.timeScale = prevScale <= 0f ? 1f : prevScale;
            AudioListener.pause = false;
        }
    }
}

// ====================================================================================================================
//  Mods, part 1: a small, closed script language (a subset of JavaScript). A mod can only reach what the game hands to it
//  (the object `oyun`): no files, no network, no other programs, a limited number of steps per frame.
// ====================================================================================================================
namespace ViceCity
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    public class ModError : Exception { public ModError(string m) : base(m) { } }
    public class ModObj : Dictionary<string, object> { public ModObj() : base(StringComparer.Ordinal) { } }
    public delegate object ModFn(object[] a);

    /// <summary>JSON for mod.json and glTF files: objects → ModObj, arrays → List, numbers → double.</summary>
    public static class ModJson
    {
        public static object Parse(string s) { int i = 0; object o = Val(s, ref i, 0); Ws(s, ref i); if (i < s.Length) throw new ModError("JSON: fazladan yazı (satır " + Line(s, i) + ")"); return o; }
        static int Line(string s, int i) { int n = 1; for (int k = 0; k < i && k < s.Length; k++) if (s[k] == '\n') n++; return n; }
        static void Ws(string s, ref int i)
        {
            while (i < s.Length) { char c = s[i]; if (char.IsWhiteSpace(c) || c == '\uFEFF') i++; else if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; } else break; }
        }
        static object Val(string s, ref int i, int depth)
        {
            Ws(s, ref i); if (i >= s.Length || depth > 60) throw new ModError("JSON yarım kalmış"); char c = s[i];
            if (c == '{')
            {
                ModObj o = new ModObj(); i++;
                while (true)
                {
                    Ws(s, ref i); if (i < s.Length && s[i] == '}') { i++; return o; } if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i >= s.Length || s[i] != '"') throw new ModError("JSON: satır " + Line(s, i) + " tırnaklı isim bekleniyor"); string k = Str(s, ref i); Ws(s, ref i); if (i >= s.Length || s[i] != ':') throw new ModError("JSON: satır " + Line(s, i) + " ':' eksik"); i++; o[k] = Val(s, ref i, depth + 1);
                }
            }
            if (c == '[') { List<object> l = new List<object>(); i++; while (true) { Ws(s, ref i); if (i < s.Length && s[i] == ']') { i++; return l; } if (i < s.Length && s[i] == ',') { i++; continue; } l.Add(Val(s, ref i, depth + 1)); } }
            if (c == '"') return Str(s, ref i);
            int b = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.')) i++; string w = s.Substring(b, i - b); double d;
            if (w == "true") return true; if (w == "false") return false; if (w == "null") return null; if (double.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d; throw new ModError("JSON: satır " + Line(s, b) + " anlaşılmadı: " + (w == "" ? c.ToString() : w));
        }
        static string Str(string s, ref int i)
        {
            StringBuilder b = null; int from = ++i;
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    if (b == null) b = new StringBuilder(); b.Append(s, from, i - from); i++; char c = s[i]; if (c == 'n') b.Append('\n'); else if (c == 't') b.Append('\t'); else if (c == 'u' && i + 4 < s.Length) { b.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; } else if (c != 'r' && c != 'b' && c != 'f') b.Append(c); i++; from = i;
                }
                else i++;
            }
            if (i >= s.Length) throw new ModError("JSON: kapanmayan tırnak"); string r = b == null ? s.Substring(from, i - from) : b.Append(s, from, i - from).ToString(); i++; return r;
        }
        public static object Get(object o, string k) { ModObj m = o as ModObj; object v; return m != null && m.TryGetValue(k, out v) ? v : null; }
        public static string S(object o, string k, string d = "") { object v = Get(o, k); return v == null ? d : v is double ? ((double)v).ToString(CultureInfo.InvariantCulture) : v.ToString(); }
        public static float F(object o, string k, float d) { object v = Get(o, k); return v is double ? (float)(double)v : d; }
        public static int I(object o, string k, int d) { object v = Get(o, k); return v is double ? (int)(double)v : d; }
        public static bool B(object o, string k, bool d) { object v = Get(o, k); return v is bool ? (bool)v : d; }
        public static List<object> L(object o, string k) { return Get(o, k) as List<object> ?? new List<object>(); }
        public static Vector3 V(object o, string k, Vector3 d) { List<object> l = Get(o, k) as List<object>; if (l == null || l.Count < 3) return d; return new Vector3(N(l[0]), N(l[1]), N(l[2])); }
        public static float N(object v) { return v is double ? (float)(double)v : 0f; }
    }

    /// <summary>Runs one script file. Every entry (start, frame, timer) has its own allowance of steps; too much work stops the script.</summary>
    public class ModScript
    {
        const int Allowance = 600000, MaxText = 200000, MaxList = 200000;
        class Env { public readonly Dictionary<string, object[]> v = new Dictionary<string, object[]>(); public Env up; public object[] Find(string n) { for (Env e = this; e != null; e = e.up) { object[] c; if (e.v.TryGetValue(n, out c)) return c; } return null; } }
        delegate object Ex(Env e); delegate int St(Env e);   // statements: 0 go on, 1 break, 2 continue, 3 return
        struct Tok { public int k; public string s; public double n; public int line; }   // 0 end, 1 name, 2 number, 3 text, 4 sign, 5 template

        readonly List<Tok> t = new List<Tok>(); int p, steps, depth, parse; object ret; readonly Env globals = new Env();
        static readonly string[] Signs = { "===", "!==", "...", "**=", "=>", "==", "!=", "<=", ">=", "&&", "||", "??", "++", "--", "+=", "-=", "*=", "/=", "%=", "**" };
        static readonly HashSet<string> Words = new HashSet<string> { "let", "var", "const", "function", "if", "else", "while", "for", "return", "break", "continue", "true", "false", "null", "undefined", "of", "in", "typeof", "do", "switch", "case", "default", "try", "catch", "finally", "throw", "new" };

        public ModScript(string src, ModObj api)
        {
            Lex(src, 1); foreach (KeyValuePair<string, object> k in api) globals.v[k.Key] = new[] { k.Value }; Library();
            List<St> body = new List<St>(); while (t[p].k != 0) body.Add(Statement()); main = body;
        }
        readonly List<St> main; Env top;
        public void Start() { Enter(() => { top = new Env { up = globals }; foreach (St s in main) if (s(top) != 0) break; return null; }); }
        public object Call(object f, params object[] a) { return Enter(() => Invoke(f, a)); }
        object Enter(Func<object> f) { if (depth > 0) return f(); steps = Allowance; try { return f(); } finally { depth = 0; } }

        // ---- words
        void Lex(string s, int ln)
        {
            int i = 0;
            while (true)
            {
                while (i < s.Length) { char c0 = s[i]; if (c0 == '\n') { ln++; i++; } else if (char.IsWhiteSpace(c0) || c0 == '\uFEFF') i++; else if (c0 == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; } else if (c0 == '/' && i + 1 < s.Length && s[i + 1] == '*') { i += 2; while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) { if (s[i] == '\n') ln++; i++; } i += 2; } else break; }
                if (i >= s.Length) { t.Add(new Tok { line = ln }); return; }
                char c = s[i]; int b = i;
                if (char.IsLetter(c) || c == '_' || c == '$') { while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '$')) i++; t.Add(new Tok { k = 1, s = s.Substring(b, i - b), line = ln }); continue; }
                if (char.IsDigit(c) || c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1]))
                {
                    if (c == '0' && i + 1 < s.Length && (s[i + 1] == 'x' || s[i + 1] == 'X')) { i += 2; while (i < s.Length && Uri.IsHexDigit(s[i])) i++; t.Add(new Tok { k = 2, n = Convert.ToInt64(s.Substring(b + 2, i - b - 2), 16), line = ln }); continue; }
                    while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || (s[i] == 'e' || s[i] == 'E') || (s[i] == '-' || s[i] == '+') && (s[i - 1] == 'e' || s[i - 1] == 'E'))) i++; double d; if (!double.TryParse(s.Substring(b, i - b), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw new ModError("satır " + ln + ": sayı anlaşılmadı"); t.Add(new Tok { k = 2, n = d, line = ln }); continue;
                }
                if (c == '"' || c == '\'' || c == '`')
                {
                    StringBuilder q = new StringBuilder(); i++; int l0 = ln;
                    while (i < s.Length && s[i] != c)
                    {
                        if (s[i] == '\n') { ln++; if (c != '`') throw new ModError("satır " + l0 + ": kapanmayan tırnak"); }
                        if (s[i] == '\\' && i + 1 < s.Length) { i++; char e = s[i]; q.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == '$' ? '\u0001' : e); i++; } else q.Append(s[i++]);
                    }
                    if (i >= s.Length) throw new ModError("satır " + l0 + ": kapanmayan tırnak"); i++; t.Add(new Tok { k = c == '`' ? 5 : 3, s = q.ToString(), line = l0 }); continue;
                }
                string sg = null; foreach (string z in Signs) if (string.CompareOrdinal(s, i, z, 0, z.Length) == 0) { sg = z; break; } if (sg == null) sg = c.ToString(); i += sg.Length; t.Add(new Tok { k = 4, s = sg, line = ln });
            }
        }
        bool Is(string s) { return (t[p].k == 4 || t[p].k == 1) && t[p].s == s; }
        bool Take(string s) { if (!Is(s)) return false; p++; return true; }
        void Need(string s) { if (!Take(s)) throw new ModError("satır " + t[p].line + ": '" + s + "' bekleniyordu, '" + (t[p].s ?? t[p].n.ToString(CultureInfo.InvariantCulture)) + "' geldi"); }
        string Name() { if (t[p].k != 1 || Words.Contains(t[p].s)) throw new ModError("satır " + t[p].line + ": isim bekleniyordu"); return t[p++].s; }
        void Spend(int n, int ln) { steps -= n; if (steps < 0) throw new ModError("satır " + ln + ": çok fazla işlem (sonsuz döngü olabilir)"); }
        void Deep() { if (++parse > 220) throw new ModError("satır " + t[p].line + ": çok iç içe"); }

        // ---- statements
        St Block() { Need("{"); List<St> l = new List<St>(); while (!Is("}")) { if (t[p].k == 0) throw new ModError("dosya bitti, '}' eksik"); l.Add(Statement()); } p++; St[] a = l.ToArray(); return e => { Env n = new Env { up = e }; for (int i = 0; i < a.Length; i++) { int r = a[i](n); if (r != 0) return r; } return 0; }; }
        St Statement()
        {
            Deep(); try { return Statement0(); } finally { parse--; }
        }
        St Statement0()
        {
            int ln = t[p].line; if (Take(";")) return e => 0; if (Is("{")) return Block();
            if (Is("let") || Is("var") || Is("const")) { St s = Declare(); Take(";"); return s; }
            if (Is("function") && t[p + 1].k == 1) { p++; string n = Name(); Func<Env, object> f = Function(n); return e => { object[] c = new object[1]; e.v[n] = c; c[0] = f(e); return 0; }; }
            if (Take("if")) { Need("("); Ex c = Expr(); Need(")"); St a = Statement(), b = Take("else") ? Statement() : null; return e => Truth(c(e)) ? a(e) : b != null ? b(e) : 0; }
            if (Take("while")) { Need("("); Ex c = Expr(); Need(")"); St a = Statement(); return e => { while (Truth(c(e))) { Spend(3, ln); int r = a(e); if (r == 1) break; if (r == 3) return 3; } return 0; }; }
            if (Take("do")) { St a = Statement(); Need("while"); Need("("); Ex c = Expr(); Need(")"); Take(";"); return e => { do { Spend(3, ln); int r = a(e); if (r == 1) break; if (r == 3) return 3; } while (Truth(c(e))); return 0; }; }
            if (Take("for"))
            {
                Need("(");
                if ((Is("let") || Is("var") || Is("const")) && t[p + 1].k == 1 && t[p + 2].k == 1 && (t[p + 2].s == "of" || t[p + 2].s == "in"))
                {
                    p++; string n = Name(); bool keys = t[p++].s == "in"; Ex c = Expr(); Need(")"); St a = Statement();
                    return e =>
                    {
                        object o = c(e); List<object> l = new List<object>(); if (o is ModObj) foreach (string k in ((ModObj)o).Keys) l.Add(keys ? k : ((ModObj)o)[k]); else if (o is List<object>) { List<object> q = (List<object>)o; for (int i = 0; i < q.Count; i++) l.Add(keys ? (object)i.ToString() : q[i]); } else if (o is string) foreach (char ch in (string)o) l.Add(ch.ToString()); Spend(l.Count, ln);
                        foreach (object x in l) { Spend(3, ln); Env n2 = new Env { up = e }; n2.v[n] = new[] { x }; int r = a(n2); if (r == 1) break; if (r == 3) return 3; } return 0;
                    };
                }
                St init = null; if (!Is(";")) { if (Is("let") || Is("var") || Is("const")) init = Declare(); else { Ex x = Expr(); init = e => { x(e); return 0; }; } } Need(";"); Ex cond = Is(";") ? null : Expr(); Need(";"); Ex step = Is(")") ? null : Expr(); Need(")"); St body = Statement();
                return e =>
                {
                    Env n = new Env { up = e }; if (init != null) init(n);
                    while (cond == null || Truth(cond(n))) { Spend(3, ln); Env each = new Env { up = e }; foreach (KeyValuePair<string, object[]> k in n.v) each.v[k.Key] = new[] { k.Value[0] }; int r = body(each); if (r == 1) break; if (r == 3) return 3; foreach (KeyValuePair<string, object[]> k in each.v) { object[] c; if (n.v.TryGetValue(k.Key, out c)) c[0] = k.Value[0]; } if (step != null) step(n); }
                    return 0;
                };
            }
            if (Take("return")) { Ex x = Is(";") || Is("}") || t[p].k == 0 || t[p].line != ln ? null : Expr(); Take(";"); return e => { ret = x != null ? x(e) : null; return 3; }; }
            if (Take("break")) { Take(";"); return e => 1; } if (Take("continue")) { Take(";"); return e => 2; }
            if (Take("throw")) { Ex x = Expr(); Take(";"); return e => { throw new ModError(Text(x(e))); }; }
            if (Take("try"))
            {
                St a = Block(), b = null, f = null; string n = null; if (Take("catch")) { if (Take("(")) { n = Name(); Need(")"); } b = Block(); } if (Take("finally")) f = Block();
                return e => { int r = 0; try { r = a(e); } catch (ModError x) { if (steps < 0) throw; if (b != null) { Env n2 = new Env { up = e }; if (n != null) n2.v[n] = new object[] { x.Message }; r = b(n2); } } if (f != null) { int q = f(e); if (q != 0) return q; } return r; };
            }
            if (Take("switch"))
            {
                Need("("); Ex c = Expr(); Need(")"); Need("{"); List<Ex> ks = new List<Ex>(); List<int> at = new List<int>(); List<St> l = new List<St>(); int def = -1;
                while (!Take("}")) { if (Take("case")) { ks.Add(Expr()); at.Add(l.Count); Need(":"); } else if (Take("default")) { Need(":"); def = l.Count; } else l.Add(Statement()); }
                return e => { object v = c(e); int i = def; for (int k = 0; k < ks.Count; k++) if (Same(v, ks[k](e))) { i = at[k]; break; } if (i < 0) return 0; Env n = new Env { up = e }; for (; i < l.Count; i++) { int r = l[i](n); if (r == 1) return 0; if (r != 0) return r; } return 0; };
            }
            { Ex x = Expr(); Take(";"); return e => { Spend(1, ln); x(e); return 0; }; }
        }
        St Declare()
        {
            p++; List<string> n = new List<string>(); List<Ex> x = new List<Ex>(); do { n.Add(Name()); x.Add(Take("=") ? Assign() : null); } while (Take(","));
            return e => { for (int i = 0; i < n.Count; i++) e.v[n[i]] = new[] { x[i] != null ? x[i](e) : null }; return 0; };
        }
        Func<Env, object> Function(string name)
        {
            Need("("); List<string> a = new List<string>(); List<Ex> d = new List<Ex>(); while (!Take(")")) { a.Add(Name()); d.Add(Take("=") ? Assign() : null); Take(","); } return Lambda(a, d, Block(), null);
        }
        Func<Env, object> Lambda(List<string> a, List<Ex> d, St body, Ex value)
        {
            int ln = t[p > 0 ? p - 1 : 0].line; string[] n = a.ToArray(); Ex[] df = d.ToArray();
            return e => (ModFn)(args =>
            {
                Spend(5, ln); if (++depth > 120) { depth = 0; throw new ModError("satır " + ln + ": fonksiyon kendini çok fazla çağırıyor"); }
                Env x = new Env { up = e }; for (int i = 0; i < n.Length; i++) { object v = i < args.Length ? args[i] : null; if (v == null && df[i] != null) v = df[i](x); x.v[n[i]] = new[] { v }; }
                object r; if (value != null) r = value(x); else { ret = null; r = body(x) == 3 ? ret : null; ret = null; } depth--; return r;
            });
        }

        // ---- expressions
        Ex Expr() { Ex a = Assign(); while (Take(",")) { Ex l = a, r = Assign(); a = e => { l(e); return r(e); }; } return a; }
        class Place { public string name; public Ex obj, key; }
        Place last;   // the place the expression just read stands for
        bool Arrow()
        {
            if (t[p].k == 1 && !Words.Contains(t[p].s) && t[p + 1].k == 4 && t[p + 1].s == "=>") return true; if (!Is("(")) return false; int d = 0, i = p;
            for (; i < t.Count; i++) { if (t[i].k == 0) return false; if (t[i].k == 4) { if (t[i].s == "(") d++; else if (t[i].s == ")" && --d == 0) break; } } return i + 1 < t.Count && t[i + 1].k == 4 && t[i + 1].s == "=>";
        }
        Ex Assign()
        {
            Deep(); try
            {
                if (Arrow())
                {
                    List<string> a = new List<string>(); List<Ex> d = new List<Ex>(); if (Take("(")) while (!Take(")")) { a.Add(Name()); d.Add(Take("=") ? Assign() : null); Take(","); } else { a.Add(Name()); d.Add(null); } Need("=>");
                    Func<Env, object> f; if (Is("{")) f = Lambda(a, d, Block(), null); else f = Lambda(a, d, null, Assign()); return e => f(e);
                }
                last = null; Ex c = Cond(); Place q = last; int ln = t[p].line;
                foreach (string op in new[] { "=", "+=", "-=", "*=", "/=", "%=" })
                    if (Is(op) && t[p].k == 4)
                    {
                        if (q == null) throw new ModError("satır " + ln + ": buraya değer atanamaz"); p++; Ex v = Assign(); last = null; if (op == "=") return e => Store(q, e, null, v, ln); string o = op.Substring(0, 1); return e => Store(q, e, o, v, ln);
                    }
                return c;
            }
            finally { parse--; }
        }
        object Store(Place q, Env e, string op, Ex v, int ln)
        {
            Spend(1, ln);
            if (q.name != null) { object[] c = e.Find(q.name); if (c == null) throw new ModError("satır " + ln + ": '" + q.name + "' tanımlı değil (önce let ile yaz)"); object r = v(e); if (op != null) r = Math2(op, c[0], r, ln); c[0] = r; return r; }
            object o = q.obj(e), k = q.key(e); object x = v(e); if (op != null) x = Math2(op, Read(o, k, ln), x, ln); Write(o, k, x, ln); return x;
        }
        Ex Cond() { Ex c = Bin(0); if (!Take("?")) return c; Ex a = Assign(); Need(":"); Ex b = Assign(); last = null; return e => Truth(c(e)) ? a(e) : b(e); }
        static readonly string[][] Levels = { new[] { "??" }, new[] { "||" }, new[] { "&&" }, new[] { "===", "!==", "==", "!=" }, new[] { "<", ">", "<=", ">=" }, new[] { "+", "-" }, new[] { "*", "/", "%" }, new[] { "**" } };
        Ex Bin(int lv)
        {
            if (lv >= Levels.Length) return Unary(); Ex a = Bin(lv + 1);
            while (t[p].k == 4 && Array.IndexOf(Levels[lv], t[p].s) >= 0)
            {
                string op = t[p].s; int ln = t[p].line; p++; Ex l = a, r = Bin(lv == 7 ? 7 : lv + 1); last = null;
                if (op == "&&") a = e => { object x = l(e); return Truth(x) ? r(e) : x; }; else if (op == "||") a = e => { object x = l(e); return Truth(x) ? x : r(e); }; else if (op == "??") a = e => l(e) ?? r(e); else a = e => { object x = l(e); return Math2(op, x, r(e), ln); };
            }
            return a;
        }
        Ex Unary()
        {
            int ln = t[p].line;
            if (t[p].k == 4)
            {
                if (Take("!")) { Ex a = Unary(); last = null; return e => !Truth(a(e)); } if (Take("-")) { Ex a = Unary(); last = null; return e => -Num(a(e), ln); } if (Take("+")) { Ex a = Unary(); last = null; return e => Num(a(e), ln); }
                if (Is("++") || Is("--")) { double d = t[p++].s == "++" ? 1 : -1; Unary(); Place q = last; last = null; if (q == null) throw new ModError("satır " + ln + ": ++ burada kullanılamaz"); return e => Store(q, e, "+", x => d, ln); }
            }
            if (Take("typeof")) { Ex a = Unary(); last = null; return e => { object v = a(e); return v == null ? "undefined" : v is double ? "number" : v is string ? "string" : v is bool ? "boolean" : v is ModFn ? "function" : "object"; }; }
            Ex b = Postfix(); if ((Is("++") || Is("--")) && last != null && t[p].line == ln) { double d = t[p++].s == "++" ? 1 : -1; Place q = last; last = null; return e => { double v = Num(Store(q, e, "+", x => d, ln), ln); return v - d; }; } return b;
        }
        Ex Postfix()
        {
            if (Take("new")) { }   // "new X(...)" is read as X(...)
            Ex a = Primary();
            while (true)
            {
                int ln = t[p].line;
                if (Is("?") && t[p + 1].k == 4 && t[p + 1].s == "." ) { p += 2; string k0 = t[p++].s; Ex o0 = a; last = null; a = e => { object o = o0(e); return o == null ? null : Read(o, k0, ln); }; continue; }
                if (Take(".")) { string k = t[p].k == 1 ? t[p++].s : throw new ModError("satır " + ln + ": '.' sonrası isim eksik"); Ex o = a, key = e => k; last = new Place { obj = o, key = key }; a = e => Read(o(e), k, ln); continue; }
                if (Is("[")) { p++; Ex key = Expr(); Need("]"); Ex o = a; last = new Place { obj = o, key = key }; a = e => { object x = o(e); return Read(x, key(e), ln); }; continue; }
                if (Is("("))
                {
                    p++; Place q = last; List<Ex> l = new List<Ex>(); while (!Take(")")) { l.Add(Assign()); if (!Take(",")) { Need(")"); break; } } Ex[] args = l.ToArray(); Ex f = a; last = null;
                    if (q != null && q.obj != null) { Ex o = q.obj, k = q.key; a = e => { Spend(2, ln); object x = o(e), n = k(e); object[] v = new object[args.Length]; for (int i = 0; i < v.Length; i++) v[i] = args[i](e); return Method(x, n, v, ln); }; }
                    else a = e => { Spend(2, ln); object g = f(e); object[] v = new object[args.Length]; for (int i = 0; i < v.Length; i++) v[i] = args[i](e); if (!(g is ModFn)) throw new ModError("satır " + ln + ": bu bir fonksiyon değil"); return ((ModFn)g)(v); };
                    continue;
                }
                return a;
            }
        }
        Ex Primary()
        {
            Tok k = t[p]; int ln = k.line; last = null;
            if (k.k == 2) { p++; object n = k.n; return e => n; } if (k.k == 3) { p++; string s = k.s.Replace('\u0001', '$'); return e => s; }
            if (k.k == 5)
            {
                p++; List<Ex> parts = new List<Ex>(); string s = k.s; int i = 0;
                while (i < s.Length) { int j = s.IndexOf("${", i, StringComparison.Ordinal); if (j < 0) { string z = s.Substring(i).Replace('\u0001', '$'); parts.Add(e => z); break; } if (j > i) { string z = s.Substring(i, j - i).Replace('\u0001', '$'); parts.Add(e => z); } int d = 1, q = j + 2; while (q < s.Length && d > 0) { if (s[q] == '{') d++; else if (s[q] == '}') d--; q++; } int keep = p, cut = t.Count; p = cut; Lex(s.Substring(j + 2, q - j - 3), ln); Ex x = Expr(); p = keep; t.RemoveRange(cut, t.Count - cut); parts.Add(x); i = q; }
                last = null; return e => { StringBuilder b = new StringBuilder(); foreach (Ex x in parts) b.Append(Text(x(e))); return Cap(b.ToString(), ln); };
            }
            if (k.k == 1)
            {
                if (Take("true")) return e => true; if (Take("false")) return e => false; if (Take("null") || Take("undefined")) return e => null;
                if (Take("function")) { if (t[p].k == 1) p++; Func<Env, object> f = Function(null); last = null; return e => f(e); }
                string n = Name(); last = new Place { name = n }; return e => { object[] c = e.Find(n); if (c == null) throw new ModError("satır " + ln + ": '" + n + "' tanımlı değil"); return c[0]; };
            }
            if (Take("(")) { Ex x = Expr(); Need(")"); last = null; return x; }
            if (Take("[")) { List<Ex> l = new List<Ex>(); while (!Take("]")) { l.Add(Assign()); if (!Take(",")) { Need("]"); break; } } last = null; return e => { List<object> r = new List<object>(l.Count); foreach (Ex x in l) r.Add(x(e)); Spend(l.Count, ln); return r; }; }
            if (Take("{"))
            {
                List<string> n = new List<string>(); List<Ex> l = new List<Ex>();
                while (!Take("}")) { string key = t[p].k == 2 ? t[p].n.ToString(CultureInfo.InvariantCulture) : t[p].s; p++; if (Take(":")) l.Add(Assign()); else if (Is("(")) { Func<Env, object> f = Function(key); l.Add(e => f(e)); } else { string v = key; l.Add(e => { object[] c = e.Find(v); return c != null ? c[0] : null; }); } n.Add(key); if (!Take(",")) { Need("}"); break; } }
                last = null; return e => { ModObj o = new ModObj(); for (int i = 0; i < n.Count; i++) o[n[i]] = l[i](e); Spend(n.Count, ln); return o; };
            }
            throw new ModError("satır " + ln + ": '" + (k.s ?? "dosya sonu") + "' beklenmiyordu");
        }

        // ---- values
        public static bool Truth(object o) { return !(o == null || o is bool && !(bool)o || o is double && ((double)o == 0 || double.IsNaN((double)o)) || o is string && ((string)o).Length == 0); }
        public static double Num(object o, int ln = 0) { if (o is double) return (double)o; if (o is bool) return (bool)o ? 1 : 0; double d; if (o is string && double.TryParse((string)o, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d; return o == null ? 0 : double.NaN; }
        public static string Text(object o)
        {
            if (o == null) return "yok"; if (o is string) return (string)o; if (o is double) return Math.Round((double)o, 6).ToString(CultureInfo.InvariantCulture); if (o is bool) return (bool)o ? "true" : "false"; if (o is ModFn) return "[fonksiyon]";
            if (o is List<object>) { List<object> l = (List<object>)o; StringBuilder b = new StringBuilder(); for (int i = 0; i < l.Count && b.Length < 2000; i++) { if (i > 0) b.Append(','); b.Append(l[i] is List<object> || l[i] is ModObj ? "[..]" : Text(l[i])); } return b.ToString(); } return "[nesne]";
        }
        static bool Same(object a, object b) { if (a == null || b == null) return a == null && b == null; if (a is double && b is double) return (double)a == (double)b; return a.Equals(b); }
        string Cap(string s, int ln) { if (s.Length > MaxText) throw new ModError("satır " + ln + ": yazı çok uzun"); Spend(s.Length / 40, ln); return s; }
        object Math2(string op, object a, object b, int ln)
        {
            Spend(1, ln);
            switch (op)
            {
                case "+": if (a is double && b is double) return (double)a + (double)b; if (a is string || b is string) return Cap(Text(a) + Text(b), ln); return Num(a) + Num(b);
                case "-": return Num(a) - Num(b); case "*": return Num(a) * Num(b); case "/": return Num(a) / Num(b); case "%": return Num(a) % Num(b); case "**": return Math.Pow(Num(a), Num(b));
                case "==": case "===": return Same(a, b); case "!=": case "!==": return !Same(a, b);
            }
            if (a is string && b is string) { int c = string.CompareOrdinal((string)a, (string)b); return op == "<" ? c < 0 : op == ">" ? c > 0 : op == "<=" ? c <= 0 : c >= 0; }
            double x = Num(a), y = Num(b); return op == "<" ? x < y : op == ">" ? x > y : op == "<=" ? x <= y : x >= y;
        }
        object Read(object o, object k, int ln)
        {
            Spend(1, ln); if (o == null) throw new ModError("satır " + ln + ": boş (yok) bir şeyin '" + Text(k) + "' değeri okunamaz"); List<object> l = o as List<object>; ModObj m = o as ModObj; string s = o as string;
            if (m != null) { object v; return m.TryGetValue(Text(k), out v) ? v : null; } if (l != null) { if (k is double) { int i = (int)(double)k; return i >= 0 && i < l.Count ? l[i] : null; } if (Text(k) == "length") return (double)l.Count; int j; if (int.TryParse(Text(k), out j)) return j >= 0 && j < l.Count ? l[j] : null; }
            if (s != null) { if (k is double) { int i = (int)(double)k; return i >= 0 && i < s.Length ? s[i].ToString() : null; } if (Text(k) == "length") return (double)s.Length; } return null;
        }
        void Write(object o, object k, object v, int ln)
        {
            if (o is ModObj) { ModObj m = (ModObj)o; if (m.Count > MaxList) throw new ModError("satır " + ln + ": nesne çok büyük"); m[Text(k)] = v; return; }
            List<object> l = o as List<object>; if (l == null) throw new ModError("satır " + ln + ": '" + Text(k) + "' buraya yazılamaz"); int i = (int)Num(k); if (i < 0 || i > MaxList) throw new ModError("satır " + ln + ": liste sırası geçersiz"); while (l.Count <= i) { Spend(1, ln); l.Add(null); } l[i] = v;
        }
        object Invoke(object f, object[] a) { ModFn g = f as ModFn; if (g == null) throw new ModError("fonksiyon bekleniyordu"); return g(a); }
        object Method(object o, object key, object[] a, int ln)
        {
            string k = Text(key); object A = a.Length > 0 ? a[0] : null, B = a.Length > 1 ? a[1] : null; if (o == null) throw new ModError("satır " + ln + ": boş (yok) bir şeyin '" + k + "' işi çağrılamaz");
            if (o is ModObj) { object f; if (((ModObj)o).TryGetValue(k, out f) && f is ModFn) return ((ModFn)f)(a); throw new ModError("satır " + ln + ": '" + k + "' diye bir iş yok"); }
            List<object> l = o as List<object>; string s = o as string;
            if (l != null)
            {
                Spend(l.Count / 8, ln);
                switch (k)
                {
                    case "push": foreach (object x in a) { if (l.Count > MaxList) throw new ModError("satır " + ln + ": liste çok büyük"); l.Add(x); } return (double)l.Count;
                    case "pop": { if (l.Count == 0) return null; object x = l[l.Count - 1]; l.RemoveAt(l.Count - 1); return x; } case "shift": { if (l.Count == 0) return null; object x = l[0]; l.RemoveAt(0); return x; } case "unshift": if (l.Count > MaxList) throw new ModError("satır " + ln + ": liste çok büyük"); l.Insert(0, A); return (double)l.Count;
                    case "includes": foreach (object x in l) if (Same(x, A)) return true; return false; case "indexOf": for (int i = 0; i < l.Count; i++) if (Same(l[i], A)) return (double)i; return -1d;
                    case "slice": { int i = At(A, 0, l.Count), j = At(B, l.Count, l.Count); return j > i ? l.GetRange(i, j - i) : new List<object>(); }
                    case "splice": { int i = At(A, 0, l.Count), n = a.Length > 1 ? Mathf.Clamp((int)Num(B), 0, l.Count - i) : l.Count - i; List<object> r = l.GetRange(i, n); l.RemoveRange(i, n); for (int q = 2; q < a.Length; q++) l.Insert(i + q - 2, a[q]); return r; }
                    case "join": { StringBuilder b = new StringBuilder(); string sep = A == null ? "," : Text(A); for (int i = 0; i < l.Count; i++) { if (i > 0) b.Append(sep); b.Append(Text(l[i])); if (b.Length > MaxText) break; } return Cap(b.ToString(), ln); }
                    case "reverse": l.Reverse(); return l; case "concat": { List<object> r = new List<object>(l); foreach (object x in a) if (x is List<object>) r.AddRange((List<object>)x); else r.Add(x); if (r.Count > MaxList) throw new ModError("satır " + ln + ": liste çok büyük"); Spend(r.Count, ln); return r; }
                    case "forEach": for (int i = 0; i < l.Count; i++) Invoke(A, new[] { l[i], (double)i }); return null; case "map": { List<object> r = new List<object>(); for (int i = 0; i < l.Count; i++) r.Add(Invoke(A, new[] { l[i], (double)i })); return r; }
                    case "filter": { List<object> r = new List<object>(); for (int i = 0; i < l.Count; i++) if (Truth(Invoke(A, new[] { l[i], (double)i }))) r.Add(l[i]); return r; }
                    case "find": for (int i = 0; i < l.Count; i++) if (Truth(Invoke(A, new[] { l[i], (double)i }))) return l[i]; return null; case "some": for (int i = 0; i < l.Count; i++) if (Truth(Invoke(A, new[] { l[i], (double)i }))) return true; return false; case "every": for (int i = 0; i < l.Count; i++) if (!Truth(Invoke(A, new[] { l[i], (double)i }))) return false; return true;
                    case "reduce": { object r = B; int i = 0; if (a.Length < 2 && l.Count > 0) { r = l[0]; i = 1; } for (; i < l.Count; i++) r = Invoke(A, new[] { r, l[i], (double)i }); return r; }
                    case "sort": { for (int i = 1; i < l.Count; i++) { object x = l[i]; int j = i - 1; while (j >= 0 && (A != null ? Num(Invoke(A, new[] { l[j], x })) > 0 : string.CompareOrdinal(Text(l[j]), Text(x)) > 0)) { Spend(2, ln); l[j + 1] = l[j]; j--; } l[j + 1] = x; } return l; }
                }
            }
            if (s != null)
            {
                Spend(s.Length / 40, ln);
                switch (k)
                {
                    case "toUpperCase": return s.ToUpper(CultureInfo.GetCultureInfo("tr-TR")); case "toLowerCase": return s.ToLower(CultureInfo.GetCultureInfo("tr-TR")); case "trim": return s.Trim(); case "includes": return s.Contains(Text(A)); case "indexOf": return (double)s.IndexOf(Text(A), StringComparison.Ordinal); case "startsWith": return s.StartsWith(Text(A), StringComparison.Ordinal); case "endsWith": return s.EndsWith(Text(A), StringComparison.Ordinal);
                    case "slice": case "substring": { int i = At(A, 0, s.Length), j = At(B, s.Length, s.Length); return j > i ? s.Substring(i, j - i) : ""; } case "split": { List<object> r = new List<object>(); if (Text(A) == "") foreach (char c in s) r.Add(c.ToString()); else foreach (string x in s.Split(new[] { Text(A) }, StringSplitOptions.None)) r.Add(x); Spend(r.Count, ln); return r; }
                    case "replace": case "replaceAll": return A == null || Text(A) == "" ? s : Cap(s.Replace(Text(A), Text(B)), ln); case "repeat": { int n = Mathf.Clamp((int)Num(A), 0, MaxText); if ((long)n * s.Length > MaxText) throw new ModError("satır " + ln + ": yazı çok uzun"); StringBuilder b = new StringBuilder(); for (int i = 0; i < n; i++) b.Append(s); return b.ToString(); } case "padStart": return s.PadLeft(Mathf.Clamp((int)Num(A), 0, 999), B == null || Text(B) == "" ? ' ' : Text(B)[0]);
                }
            }
            if (o is double && k == "toFixed") return ((double)o).ToString("F" + Mathf.Clamp((int)Num(A), 0, 8), CultureInfo.InvariantCulture); if (k == "toString") return Text(o); throw new ModError("satır " + ln + ": '" + k + "' diye bir iş yok");
        }
        static int At(object v, int d, int n) { if (v == null) return d; int i = (int)Num(v); if (i < 0) i += n; return Mathf.Clamp(i, 0, n); }
        void Library()
        {
            ModObj m = new ModObj { { "PI", Math.PI }, { "E", Math.E } }; Func<Func<double, double>, ModFn> f = g => a => g(Num(a.Length > 0 ? a[0] : null));
            m["floor"] = f(Math.Floor); m["ceil"] = f(Math.Ceiling); m["round"] = f(x => Math.Floor(x + 0.5)); m["abs"] = f(Math.Abs); m["sqrt"] = f(Math.Sqrt); m["sin"] = f(Math.Sin); m["cos"] = f(Math.Cos); m["tan"] = f(Math.Tan); m["asin"] = f(Math.Asin); m["acos"] = f(Math.Acos); m["atan"] = f(Math.Atan); m["log"] = f(Math.Log); m["exp"] = f(Math.Exp); m["sign"] = f(x => x > 0 ? 1 : x < 0 ? -1 : 0);
            m["atan2"] = (ModFn)(a => Math.Atan2(Num(a[0]), Num(a[1]))); m["pow"] = (ModFn)(a => Math.Pow(Num(a[0]), Num(a[1]))); m["hypot"] = (ModFn)(a => { double s = 0; foreach (object x in a) s += Num(x) * Num(x); return Math.Sqrt(s); }); m["random"] = (ModFn)(a => (double)UnityEngine.Random.value);
            m["min"] = (ModFn)(a => { double r = double.PositiveInfinity; foreach (object x in a) r = Math.Min(r, Num(x)); return r; }); m["max"] = (ModFn)(a => { double r = double.NegativeInfinity; foreach (object x in a) r = Math.Max(r, Num(x)); return r; });
            globals.v["Math"] = new object[] { m }; globals.v["Number"] = new object[] { (ModFn)(a => Num(a.Length > 0 ? a[0] : null)) }; globals.v["String"] = new object[] { (ModFn)(a => Text(a.Length > 0 ? a[0] : null)) }; globals.v["parseInt"] = new object[] { (ModFn)(a => Math.Floor(Num(a.Length > 0 ? a[0] : null))) }; globals.v["parseFloat"] = globals.v["Number"]; globals.v["Infinity"] = new object[] { double.PositiveInfinity }; globals.v["NaN"] = new object[] { double.NaN };
            globals.v["isNaN"] = new object[] { (ModFn)(a => double.IsNaN(Num(a.Length > 0 ? a[0] : null))) }; ModObj ob = new ModObj(); ob["keys"] = (ModFn)(a => { List<object> r = new List<object>(); if (a.Length > 0 && a[0] is ModObj) foreach (string k in ((ModObj)a[0]).Keys) r.Add(k); return r; }); ob["values"] = (ModFn)(a => { List<object> r = new List<object>(); if (a.Length > 0 && a[0] is ModObj) r.AddRange(((ModObj)a[0]).Values); return r; }); globals.v["Object"] = new object[] { ob };
        }
    }
}

// ====================================================================================================================
//  Mods, part 2: 3D models from a mod folder (.glb / .gltf / .obj) turned into Unity objects while the game runs.
// ====================================================================================================================
namespace ViceCity
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    public static class ModModel
    {
        public static int Triangles;
        /// <summary>Loads a model file; the result is an inactive object, +Z forward, metres.</summary>
        public static GameObject Load(string file, Transform parent)
        {
            FileInfo fi = new FileInfo(file); if (!fi.Exists) throw new ModError("model bulunamadı: " + Path.GetFileName(file)); if (fi.Length > 400L << 20) throw new ModError("model çok büyük (en fazla 400 MB): " + fi.Name);
            GameObject g = new GameObject(Path.GetFileNameWithoutExtension(file)); g.SetActive(false); g.transform.SetParent(parent, false); Triangles = 0;
            try { string x = Path.GetExtension(file).ToLowerInvariant(); if (x == ".obj") Obj(file, g.transform); else if (x == ".glb" || x == ".gltf") Gltf(file, g.transform); else throw new ModError("bu model türü okunmuyor: " + x + " (glb, gltf ya da obj olmalı)"); }
            catch (Exception e) { UnityEngine.Object.Destroy(g); if (e is ModError) throw; throw new ModError(Path.GetFileName(file) + " bozuk ya da okunamadı (" + e.Message + ")"); }
            return g;
        }
        public static Texture2D Picture(byte[] data, string name, bool srgb = true)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true, !srgb); if (data == null || !t.LoadImage(data, false)) throw new ModError("resim okunamadı: " + name + " (png ya da jpg olmalı)"); t.name = name; t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4; if (t.width % 4 == 0 && t.height % 4 == 0 && t.width >= 64) t.Compress(true); t.Apply(true, true); return t;
        }
        public static Material Mat(string name, Color c, float smooth, float metal, Texture2D tex, bool clear = false, bool cut = false, Color glow = default(Color), Texture2D glowTex = null)
        {
            Material m = clear ? new Material(MaterialLibrary.Glass("mod", c, smooth)) : new Material(MaterialLibrary.LitShader); m.name = name; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); if (tex != null) m.SetTexture("_BaseMap", tex); m.enableInstancing = true;
            if (cut) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; } if (glow.maxColorComponent > 0.001f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow); if (glowTex != null) m.SetTexture("_EmissionMap", glowTex); } return m;
        }

        // ---- glTF 2.0
        class Acc { public float[] f; public int n, w; }
        static void Gltf(string file, Transform root)
        {
            byte[] all = File.ReadAllBytes(file), bin = null; string js;
            if (all.Length > 20 && all[0] == 'g' && all[1] == 'l' && all[2] == 'T' && all[3] == 'F') { int jl = BitConverter.ToInt32(all, 12); js = Encoding.UTF8.GetString(all, 20, jl); int b = 20 + jl; if (b + 8 <= all.Length) { int bl = BitConverter.ToInt32(all, b); bin = new byte[bl]; Buffer.BlockCopy(all, b + 8, bin, 0, bl); } }
            else js = Encoding.UTF8.GetString(all);
            object g = ModJson.Parse(js.TrimEnd('\0', ' ')); foreach (object x in ModJson.L(g, "extensionsRequired")) { string s = "" + x; if (s.Contains("draco") || s.Contains("meshopt") || s.Contains("basisu")) throw new ModError(Path.GetFileName(file) + ": sıkıştırılmış glTF (" + s + ") okunmuyor, sıkıştırmadan dışa aktar"); }
            string dir = Path.GetDirectoryName(file); List<byte[]> buf = new List<byte[]>(); foreach (object b in ModJson.L(g, "buffers")) { string u = ModJson.S(b, "uri"); buf.Add(u == "" ? bin : Data(u, dir)); }
            List<object> views = ModJson.L(g, "bufferViews"), accs = ModJson.L(g, "accessors"), nodes = ModJson.L(g, "nodes"), meshes = ModJson.L(g, "meshes");
            Func<int, Acc> read = i =>
            {
                object a = accs[i], v = views[ModJson.I(a, "bufferView", 0)]; byte[] d = buf[ModJson.I(v, "buffer", 0)]; int n = ModJson.I(a, "count", 0), ct = ModJson.I(a, "componentType", 5126); string ty = ModJson.S(a, "type"); int w = ty == "SCALAR" ? 1 : ty == "VEC2" ? 2 : ty == "VEC3" ? 3 : ty == "MAT4" ? 16 : 4, sz = ct == 5126 || ct == 5125 ? 4 : ct == 5122 || ct == 5123 ? 2 : 1;
                int o = ModJson.I(v, "byteOffset", 0) + ModJson.I(a, "byteOffset", 0), st = ModJson.I(v, "byteStride", 0); if (st == 0) st = w * sz; bool nm = ModJson.B(a, "normalized", false); float[] r = new float[n * w];
                for (int k = 0; k < n; k++) for (int c = 0; c < w; c++) { int q = o + k * st + c * sz; float x = ct == 5126 ? BitConverter.ToSingle(d, q) : ct == 5125 ? BitConverter.ToUInt32(d, q) : ct == 5123 ? BitConverter.ToUInt16(d, q) : ct == 5122 ? BitConverter.ToInt16(d, q) : ct == 5121 ? d[q] : (sbyte)d[q]; if (nm) x /= ct == 5123 ? 65535f : ct == 5122 ? 32767f : ct == 5121 ? 255f : 127f; r[k * w + c] = x; }
                return new Acc { f = r, n = n, w = w };
            };
            Dictionary<int, Texture2D> pics = new Dictionary<int, Texture2D>(); List<object> texs = ModJson.L(g, "textures"), imgs = ModJson.L(g, "images");
            Func<object, Texture2D> tex = o =>
            {
                if (o == null) return null; int im = ModJson.I(texs[ModJson.I(o, "index", 0)], "source", -1); if (im < 0) return null; Texture2D t; if (pics.TryGetValue(im, out t)) return t; object p = imgs[im]; byte[] d; string u = ModJson.S(p, "uri");
                if (u != "") d = Data(u, dir); else { object v = views[ModJson.I(p, "bufferView", 0)]; d = new byte[ModJson.I(v, "byteLength", 0)]; Buffer.BlockCopy(buf[ModJson.I(v, "buffer", 0)], ModJson.I(v, "byteOffset", 0), d, 0, d.Length); } return pics[im] = Picture(d, ModJson.S(p, "name", "resim" + im));
            };
            List<Material> mats = new List<Material>();
            foreach (object m in ModJson.L(g, "materials"))
            {
                object pb = ModJson.Get(m, "pbrMetallicRoughness"); Color c = Col(ModJson.L(pb, "baseColorFactor"), Color.white), e = Col(ModJson.L(m, "emissiveFactor"), Color.black); float str = ModJson.F(ModJson.Get(ModJson.Get(m, "extensions"), "KHR_materials_emissive_strength"), "emissiveStrength", 1f); string am = ModJson.S(m, "alphaMode"); bool blend = am == "BLEND" && c.a < 0.98f;
                Material q = Mat(ModJson.S(m, "name", "malzeme"), c, Mathf.Clamp(1f - ModJson.F(pb, "roughnessFactor", 1f), 0.05f, 0.95f), ModJson.Get(pb, "metallicRoughnessTexture") != null ? 0f : ModJson.F(pb, "metallicFactor", 1f), tex(ModJson.Get(pb, "baseColorTexture")), blend, am == "MASK" || am == "BLEND" && !blend, e * str, tex(ModJson.Get(m, "emissiveTexture"))); if (ModJson.B(m, "doubleSided", false) && q.HasProperty("_Cull")) q.SetFloat("_Cull", 0f); mats.Add(q);
            }
            Material plain = Mat("duz", new Color(0.7f, 0.7f, 0.72f), 0.3f, 0f, null);
            // nodes; glTF is right-handed: x is mirrored
            Transform[] tr = new Transform[nodes.Count]; for (int i = 0; i < tr.Length; i++) { tr[i] = new GameObject(ModJson.S(nodes[i], "name", "parca" + i)).transform; tr[i].SetParent(root, false); }
            for (int i = 0; i < tr.Length; i++)
            {
                foreach (object c in ModJson.L(nodes[i], "children")) tr[(int)ModJson.N(c)].SetParent(tr[i], false); List<object> mx = ModJson.Get(nodes[i], "matrix") as List<object>;
                if (mx != null && mx.Count == 16) { Matrix4x4 m = Flip(mx.ConvertAll(ModJson.N).ToArray(), 0); tr[i].localPosition = m.GetColumn(3); tr[i].localRotation = m.rotation; tr[i].localScale = m.lossyScale; }
                else { Vector3 p = ModJson.V(nodes[i], "translation", Vector3.zero); tr[i].localPosition = new Vector3(-p.x, p.y, p.z); List<object> q = ModJson.L(nodes[i], "rotation"); if (q.Count == 4) tr[i].localRotation = new Quaternion(ModJson.N(q[0]), -ModJson.N(q[1]), -ModJson.N(q[2]), ModJson.N(q[3])); tr[i].localScale = ModJson.V(nodes[i], "scale", Vector3.one); }
            }
            Dictionary<int, List<KeyValuePair<Mesh, Material>>> made = new Dictionary<int, List<KeyValuePair<Mesh, Material>>>(); List<object> skins = ModJson.L(g, "skins");
            for (int i = 0; i < tr.Length; i++)
            {
                int mi = ModJson.I(nodes[i], "mesh", -1), sk = ModJson.I(nodes[i], "skin", -1); if (mi < 0) continue; List<KeyValuePair<Mesh, Material>> parts;
                if (!made.TryGetValue(mi, out parts))
                {
                    made[mi] = parts = new List<KeyValuePair<Mesh, Material>>();
                    foreach (object pr in ModJson.L(meshes[mi], "primitives"))
                    {
                        if (ModJson.I(pr, "mode", 4) != 4) continue; object at = ModJson.Get(pr, "attributes"); int ps = ModJson.I(at, "POSITION", -1); if (ps < 0) continue; Mesh m = new Mesh { name = ModJson.S(meshes[mi], "name", "mesh") }; Acc p = read(ps); if (p.n > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        Vector3[] v = new Vector3[p.n]; for (int k = 0; k < p.n; k++) v[k] = new Vector3(-p.f[k * 3], p.f[k * 3 + 1], p.f[k * 3 + 2]); m.vertices = v; int q = ModJson.I(at, "NORMAL", -1); if (q >= 0) { Acc n = read(q); Vector3[] nn = new Vector3[n.n]; for (int k = 0; k < n.n; k++) nn[k] = new Vector3(-n.f[k * 3], n.f[k * 3 + 1], n.f[k * 3 + 2]); m.normals = nn; }
                        int u = ModJson.I(at, "TEXCOORD_0", -1); if (u >= 0) { Acc n = read(u); Vector2[] nn = new Vector2[n.n]; for (int k = 0; k < n.n; k++) nn[k] = new Vector2(n.f[k * 2], 1f - n.f[k * 2 + 1]); m.uv = nn; }
                        int ii = ModJson.I(pr, "indices", -1); int[] t; if (ii >= 0) { Acc x = read(ii); t = new int[x.n]; for (int k = 0; k + 2 < x.n; k += 3) { t[k] = (int)x.f[k]; t[k + 1] = (int)x.f[k + 2]; t[k + 2] = (int)x.f[k + 1]; } if (p.n > 16000000) throw new ModError("çok fazla köşe"); } else { t = new int[p.n / 3 * 3]; for (int k = 0; k + 2 < t.Length; k += 3) { t[k] = k; t[k + 1] = k + 2; t[k + 2] = k + 1; } }
                        Triangles += t.Length / 3; if (Triangles > 4000000) throw new ModError("model çok ayrıntılı (en fazla 4 milyon üçgen)"); m.triangles = t; if (q < 0) m.RecalculateNormals();
                        int jn = ModJson.I(at, "JOINTS_0", -1), wn = ModJson.I(at, "WEIGHTS_0", -1); if (sk >= 0 && jn >= 0 && wn >= 0) { Acc j = read(jn), w = read(wn); BoneWeight[] bw = new BoneWeight[p.n]; for (int k = 0; k < p.n; k++) bw[k] = new BoneWeight { boneIndex0 = (int)j.f[k * 4], boneIndex1 = (int)j.f[k * 4 + 1], boneIndex2 = (int)j.f[k * 4 + 2], boneIndex3 = (int)j.f[k * 4 + 3], weight0 = w.f[k * 4], weight1 = w.f[k * 4 + 1], weight2 = w.f[k * 4 + 2], weight3 = w.f[k * 4 + 3] }; m.boneWeights = bw; }
                        m.RecalculateBounds(); int mt = ModJson.I(pr, "material", -1); parts.Add(new KeyValuePair<Mesh, Material>(m, mt >= 0 && mt < mats.Count ? mats[mt] : plain));
                    }
                }
                for (int k = 0; k < parts.Count; k++)
                {
                    Transform h = tr[i]; if (parts.Count > 1) { h = new GameObject(tr[i].name + "_" + k).transform; h.SetParent(tr[i], false); }
                    if (sk >= 0 && parts[k].Key.boneWeights.Length > 0)
                    {
                        object s = skins[sk]; List<object> jo = ModJson.L(s, "joints"); Transform[] bones = new Transform[jo.Count]; Matrix4x4[] bind = new Matrix4x4[jo.Count]; int ib = ModJson.I(s, "inverseBindMatrices", -1); Acc im = ib >= 0 ? read(ib) : null; for (int b = 0; b < bones.Length; b++) { bones[b] = tr[(int)ModJson.N(jo[b])]; bind[b] = im != null ? Flip(im.f, b * 16) : Matrix4x4.identity; }
                        if (parts[k].Key.bindposes.Length == 0) parts[k].Key.bindposes = bind; SkinnedMeshRenderer r = h.gameObject.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = parts[k].Key; r.bones = bones; r.rootBone = bones[0]; r.sharedMaterial = parts[k].Value; r.updateWhenOffscreen = true;
                    }
                    else { h.gameObject.AddComponent<MeshFilter>().sharedMesh = parts[k].Key; h.gameObject.AddComponent<MeshRenderer>().sharedMaterial = parts[k].Value; }
                }
            }
        }
        static Matrix4x4 Flip(float[] f, int o) { Matrix4x4 m = new Matrix4x4(); for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) m[r, c] = f[o + c * 4 + r] * (r == 0 ? -1f : 1f) * (c == 0 ? -1f : 1f); return m; }
        static Color Col(List<object> l, Color d) { return l.Count < 3 ? d : new Color(ModJson.N(l[0]), ModJson.N(l[1]), ModJson.N(l[2]), l.Count > 3 ? ModJson.N(l[3]) : 1f).gamma; }
        static byte[] Data(string uri, string dir) { if (uri.StartsWith("data:")) return Convert.FromBase64String(uri.Substring(uri.IndexOf(',') + 1)); return File.ReadAllBytes(Mods.Inside(dir, Uri.UnescapeDataString(uri))); }

        // ---- Wavefront OBJ + MTL
        static void Obj(string file, Transform root)
        {
            string dir = Path.GetDirectoryName(file); List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> u = new List<Vector2>(); Dictionary<string, Material> mats = new Dictionary<string, Material>(); string name = "parca", mat = "";
            List<Vector3> ov = new List<Vector3>(), on = new List<Vector3>(); List<Vector2> ou = new List<Vector2>(); List<int> ot = new List<int>(); Dictionary<string, int> seen = new Dictionary<string, int>(); bool hasN = false; Func<string, float> F = s => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
            Action flush = () =>
            {
                if (ot.Count > 0)
                {
                    Mesh m = new Mesh { name = name }; if (ov.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetVertices(ov); m.SetUVs(0, ou); m.SetTriangles(ot, 0); if (hasN) m.SetNormals(on); else m.RecalculateNormals(); m.RecalculateBounds(); Triangles += ot.Count / 3; Material q; if (!mats.TryGetValue(mat, out q)) q = Mat("duz", new Color(0.7f, 0.7f, 0.72f), 0.3f, 0f, null);
                    GameObject g = new GameObject(name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = q; if (Triangles > 4000000) throw new ModError("model çok ayrıntılı (en fazla 4 milyon üçgen)");
                }
                ov.Clear(); on.Clear(); ou.Clear(); ot.Clear(); seen.Clear(); hasN = false;
            };
            foreach (string raw in File.ReadLines(file))
            {
                string[] q = raw.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries); if (q.Length < 2) continue;
                switch (q[0])
                {
                    case "v": v.Add(new Vector3(-F(q[1]), F(q[2]), F(q[3]))); break; case "vn": n.Add(new Vector3(-F(q[1]), F(q[2]), F(q[3]))); break; case "vt": u.Add(new Vector2(F(q[1]), q.Length > 2 ? F(q[2]) : 0f)); break;
                    case "o": case "g": flush(); name = q[1]; break; case "usemtl": if (ot.Count > 0) flush(); mat = raw.Trim().Substring(7).Trim(); break; case "mtllib": try { Mtl(Mods.Inside(dir, raw.Trim().Substring(7).Trim()), dir, mats); } catch (IOException) { } break;
                    case "f":
                    {
                        int[] id = new int[q.Length - 1];
                        for (int i = 1; i < q.Length; i++)
                        {
                            int k; if (seen.TryGetValue(q[i], out k)) { id[i - 1] = k; continue; } string[] p = q[i].Split('/'); int a = int.Parse(p[0]), b = p.Length > 1 && p[1] != "" ? int.Parse(p[1]) : 0, c = p.Length > 2 && p[2] != "" ? int.Parse(p[2]) : 0; if (a < 0) a += v.Count + 1; if (b < 0) b += u.Count + 1; if (c < 0) c += n.Count + 1;
                            k = ov.Count; ov.Add(v[a - 1]); ou.Add(b > 0 ? u[b - 1] : Vector2.zero); on.Add(c > 0 ? n[c - 1] : Vector3.up); if (c > 0) hasN = true; seen[q[i]] = k; id[i - 1] = k;
                        }
                        for (int i = 1; i + 1 < id.Length; i++) { ot.Add(id[0]); ot.Add(id[i + 1]); ot.Add(id[i]); } break;
                    }
                }
            }
            flush();
        }
        static void Mtl(string file, string dir, Dictionary<string, Material> mats)
        {
            if (!File.Exists(file)) return; Material m = null; Func<string, float> F = s => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
            foreach (string raw in File.ReadAllLines(file))
            {
                string l = raw.Trim(); string[] q = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (q.Length < 2) continue;
                if (q[0] == "newmtl") { m = Mat(l.Substring(6).Trim(), Color.white, 0.3f, 0f, null); mats[m.name] = m; } else if (m == null) continue; else if (q[0] == "Kd" && q.Length > 3) m.SetColor("_BaseColor", new Color(F(q[1]), F(q[2]), F(q[3]))); else if (q[0] == "Ns") m.SetFloat("_Smoothness", Mathf.Clamp(F(q[1]) / 1000f, 0.05f, 0.95f)); else if (q[0] == "map_Kd") m.SetTexture("_BaseMap", Picture(File.ReadAllBytes(Mods.Inside(dir, l.Substring(6).Trim())), q[1]));
            }
        }
    }
}

// ====================================================================================================================
//  Mods, part 3: finds, installs, switches and runs the mods of the folder "Games/WeeK/modlar".
//  Never in story mode, never online, never on phones and on the USB edition.
// ====================================================================================================================
namespace ViceCity
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO.Compression;
    using System.Text;

    public class ModInfo
    {
        public string id, dir, zip, name, author = "", version = "", about = "", error = ""; public object json; public bool broken;
        public bool Installed { get { return dir != null && PlayerPrefs.GetInt("mod.kurulu." + id, 0) == 1; } set { PlayerPrefs.SetInt("mod.kurulu." + id, value ? 1 : 0); } }
        public bool On { get { return Installed && !broken && PlayerPrefs.GetInt("mod.acik." + id, 0) == 1; } set { PlayerPrefs.SetInt("mod.acik." + id, value ? 1 : 0); PlayerPrefs.Save(); } }
        public readonly List<string> cars = new List<string>(); public Vector3? place; public string holds = "";
    }

    [DefaultExecutionOrder(4000)]
    public class Mods : MonoBehaviour
    {
        public static Mods I; public static readonly List<ModInfo> All = new List<ModInfo>();
        public static bool Supported { get { return !GInput.Mobile && !GInput.UsbEdition; } }
        static string root;
        /// <summary>…/WeeK/modlar next to the installed game, else in the player's own Games folder.</summary>
        public static string Root
        {
            get
            {
                if (root != null) return root; string game = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)), up = Path.GetDirectoryName(game);
                if (Directory.Exists(Path.Combine(game, "modlar"))) root = Path.Combine(game, "modlar"); else if (up != null && Directory.Exists(Path.Combine(up, "modlar"))) root = Path.Combine(up, "modlar"); else root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", "WeeK", "modlar"); return root;
            }
        }
        /// <summary>A path a mod names, but never one outside of its own folder.</summary>
        public static string Inside(string dir, string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.IndexOf(':') >= 0 || rel.StartsWith("/") || rel.StartsWith("\\") || rel.StartsWith("~")) throw new ModError("dosya yolu geçersiz: " + rel);
            string f = Path.GetFullPath(Path.Combine(dir, rel.Replace('\\', '/'))), d = Path.GetFullPath(dir).TrimEnd('/', '\\') + Path.DirectorySeparatorChar; if (!f.StartsWith(d, StringComparison.OrdinalIgnoreCase)) throw new ModError("mod kendi klasörünün dışına çıkamaz: " + rel); return f;
        }
        public static bool AnyOn { get { if (!Supported) return false; if (All.Count == 0) Scan(); foreach (ModInfo m in All) if (m.On) return true; return false; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (!Supported || I != null) return; GameObject g = new GameObject("Mods"); DontDestroyOnLoad(g); I = g.AddComponent<Mods>(); try { Scan(); } catch (Exception e) { Debug.LogWarning("[Mod] " + e.Message); } }

        // ---- the folder
        public static void Scan()
        {
            Dictionary<string, ModInfo> was = new Dictionary<string, ModInfo>(); foreach (ModInfo m in All) was[m.id] = m; All.Clear(); if (!Supported) return; try { Directory.CreateDirectory(Root); } catch (Exception) { return; }
            string note = Path.Combine(Root, "MOD-BILGISI.txt"); try { if (!File.Exists(note) || File.ReadAllText(note) != Guide) File.WriteAllText(note, Guide); } catch (Exception) { }
            // the first time: three small examples to look at (zips, nothing is switched on)
            if (PlayerPrefs.GetInt("mod.ornek", 0) == 0) { try { foreach (TextAsset t in Resources.LoadAll<TextAsset>("Mods")) { string f = Path.Combine(Root, t.name + ".zip"); if (!File.Exists(f) && !Directory.Exists(Path.Combine(Root, t.name))) File.WriteAllBytes(f, t.bytes); } PlayerPrefs.SetInt("mod.ornek", 1); } catch (Exception) { } }
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string d in Directory.GetDirectories(Root)) { string b = Path.GetFileName(d); if (b.StartsWith(".") || b.StartsWith("_")) continue; ModInfo m = Look(d); have.Add(b); All.Add(m); }
            foreach (string z in Directory.GetFiles(Root, "*.zip")) { string b = Path.GetFileNameWithoutExtension(z); if (!have.Contains(b)) All.Add(new ModInfo { id = b, zip = z, name = b, about = "Zip dosyası. YÜKLE'ye basınca açılır." }); }
            foreach (ModInfo m in All) { ModInfo o; if (!was.TryGetValue(m.id, out o)) continue; m.cars.AddRange(o.cars); m.place = o.place; if (!m.broken && o.On) m.error = o.error; }   // what runs stays known
        }
        static ModInfo Look(string d)
        {
            ModInfo m = new ModInfo { id = Path.GetFileName(d), name = Path.GetFileName(d) };
            for (int k = 0; k < 3 && !File.Exists(Path.Combine(d, "mod.json")); k++) { string[] s = Directory.GetDirectories(d); if (s.Length != 1 || Directory.GetFiles(d).Length > 0) break; d = s[0]; }   // a folder in the folder (usual with zips)
            m.dir = d; string f = Path.Combine(d, "mod.json");
            try
            {
                if (File.Exists(f)) m.json = ModJson.Parse(File.ReadAllText(f));
                else
                {
                    // no mod.json: what lies there says it
                    List<object> sc = new List<object>(); foreach (string j in Directory.GetFiles(d, "*.js")) sc.Add(Path.GetFileName(j)); if (sc.Count == 0) throw new ModError("mod.json bulunamadı"); m.json = new ModObj { { "ad", m.name }, { "scriptler", sc } };
                }
                m.name = Short(ModJson.S(m.json, "ad", m.name), 60); m.author = Short(ModJson.S(m.json, "yapan"), 40); m.version = Short(ModJson.S(m.json, "surum"), 16); m.about = Short(ModJson.S(m.json, "aciklama"), 220);
                foreach (string k in new[] { "scriptler:script", "arabalar:araba", "haritalar:harita", "karakterler:karakter", "dokular:doku", "sesler:ses" }) { string[] q = k.Split(':'); int n = ModJson.L(m.json, q[0]).Count; if (n > 0) m.holds += (m.holds == "" ? "" : " · ") + n + " " + q[1]; }
            }
            catch (Exception e) { m.broken = true; m.error = e.Message; }
            return m;
        }
        static string Short(string s, int n) { s = s.Replace("<", "‹").Replace(">", "›"); return s.Length > n ? s.Substring(0, n) + "…" : s; }

        /// <summary>YÜKLE: unpacks a zip (into its own folder only) and marks the mod as installed.</summary>
        public static string Install(ModInfo m)
        {
            try
            {
                if (m.zip != null)
                {
                    string to = Path.Combine(Root, m.id), tmp = Path.Combine(Root, "_yukleniyor"); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp); long total = 0; int count = 0;
                    using (FileStream fs = File.OpenRead(m.zip)) using (ZipArchive z = new ZipArchive(fs, ZipArchiveMode.Read))
                        foreach (ZipArchiveEntry e in z.Entries)
                        {
                            if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) continue; string x = Path.GetExtension(e.FullName).ToLowerInvariant(); if (Array.IndexOf(Allowed, x) < 0) continue;   // programs are not unpacked at all
                            if (++count > 5000) throw new ModError("zip içinde çok fazla dosya var"); string f = Inside(tmp, e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(f)); using (Stream s = e.Open()) using (FileStream o = File.Create(f)) { byte[] b = new byte[81920]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { total += n; if (total > 3L << 30) throw new ModError("zip açılınca 3 GB'ı geçiyor"); o.Write(b, 0, n); } }
                        }
                    if (count == 0) throw new ModError("zip içinde mod dosyası yok"); if (Directory.Exists(to)) throw new ModError("bu isimde bir klasör zaten var"); Directory.Move(tmp, to);
                }
                PlayerPrefs.SetInt("mod.kurulu." + m.id, 1); PlayerPrefs.SetInt("mod.acik." + m.id, 0); PlayerPrefs.Save(); Scan(); return null;
            }
            catch (Exception e) { return e.Message; }
        }
        static readonly string[] Allowed = { ".json", ".js", ".txt", ".md", ".glb", ".gltf", ".bin", ".obj", ".mtl", ".png", ".jpg", ".jpeg", ".wav", ".ogg", ".mp3" };

        // ---- switching on and off
        Transform stage, store; bool applied; readonly List<ModApi> running = new List<ModApi>(); readonly Dictionary<string, GameObject> cars = new Dictionary<string, GameObject>(); readonly List<VehicleDef> added = new List<VehicleDef>(); readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>(); readonly List<KeyValuePair<Material, Texture>> painted = new List<KeyValuePair<Material, Texture>>();
        class Person { public GameObject model; public string who; public float share, height; } readonly List<Person> people = new List<Person>(); readonly List<KeyValuePair<string, Texture2D>> paints = new List<KeyValuePair<string, Texture2D>>(); float peopleAt, paintAt; readonly Dictionary<string, AudioClip> loaded = new Dictionary<string, AudioClip>();
        public static bool Busy { get; private set; }
        static bool Allowed0 { get { GameManager g = GameManager.I; return g != null && (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Paused) && g.Player != null && !g.OnlineMode && !StoryMode.On && !StoryMode.InMission; } }
        void Update()
        {
            GameManager g = GameManager.I; if (g == null) return;
            if (applied && (g.Phase == GamePhase.Menu || g.OnlineMode || StoryMode.On)) Clear(); else if (!applied && Allowed0 && g.Phase == GamePhase.Playing) { applied = true; StartCoroutine(ApplyAll()); }
            if (!applied || g.Phase != GamePhase.Playing) return;
            for (int i = 0; i < running.Count; i++) running[i].Tick(Time.deltaTime);
            if (people.Count > 0 && Time.time > peopleAt) { peopleAt = Time.time + 0.7f; Dress(); } if (paints.Count > 0 && Time.time > paintAt) { paintAt = Time.time + 6f; Paint(); }
        }
        void OnGUI() { if (!applied) return; for (int i = 0; i < running.Count; i++) running[i].Gui(); }
        /// <summary>After a switch in the menu: everything off, then the wanted ones again.</summary>
        public static void Refresh() { if (I == null || !I.applied) return; I.Clear(); }

        void Clear()
        {
            StopAllCoroutines(); Busy = false; applied = false; foreach (ModApi a in running) a.Stop(); running.Clear(); GameManager g = GameManager.I;
            foreach (ModCar c in FindObjectsByType<ModCar>(FindObjectsInactive.Include)) { Vehicle v = c.GetComponent<Vehicle>(); if (v == null) continue; if (g != null && g.Player != null && g.Player.CurrentVehicle == v) g.Player.ForceExitVehicle(); Destroy(v.gameObject); }
            foreach (ModBody b in FindObjectsByType<ModBody>(FindObjectsInactive.Include)) b.Remove(); foreach (VehicleDef d in added) GameData.Vehicles.Remove(d); added.Clear(); cars.Clear(); clips.Clear(); people.Clear(); paints.Clear();
            foreach (KeyValuePair<Material, Texture> p in painted) if (p.Key != null) p.Key.mainTexture = p.Value; painted.Clear(); foreach (ModInfo m in All) { m.cars.Clear(); m.place = null; } if (stage != null) Destroy(stage.gameObject); if (store != null) Destroy(store.gameObject); Physics.gravity = new Vector3(0f, -9.81f, 0f);
        }

        /// <summary>The city's own corner of the world: mods count metres from there.</summary>
        public static Vector3 Origin { get { return NomiCity.On ? NomiCity.Offset : OrtakoyMap.GameMode || OrtakoyMap.PlayerInside ? OrtakoyMap.Offset : Vector3.zero; } }
        static string City { get { return NomiCity.On ? "nomi" : OrtakoyMap.GameMode || OrtakoyMap.PlayerInside ? "ortakoy" : "losangeles"; } }

        IEnumerator ApplyAll()
        {
            stage = new GameObject("Modlar").transform; store = new GameObject("ModDeposu").transform; store.gameObject.SetActive(false); Busy = true; Scan(); int n = 0; yield return null; int far = 0;
            foreach (ModInfo m in All)
            {
                if (!m.On) continue; n++; string bad = ""; Action<Action, string> run = (a, what) => { try { a(); } catch (Exception e) { bad += (bad == "" ? "" : "\n") + what + ": " + e.Message; Debug.LogWarning("[Mod] " + m.id + " " + what + ": " + e.Message); } };
                foreach (object o in ModJson.L(m.json, "dokular")) { object q = o; run(() => paints.Add(new KeyValuePair<string, Texture2D>(ModJson.S(q, "yerine"), ModModel.Picture(File.ReadAllBytes(Inside(m.dir, ModJson.S(q, "dosya"))), "mod"))), "doku"); yield return null; }
                foreach (object o in ModJson.L(m.json, "sesler")) { object q = o; string f = null; Sfx s = Sfx.Horn; bool ok = false; run(() => { f = Inside(m.dir, ModJson.S(q, "dosya")); if (!Enum.TryParse(ModJson.S(q, "yerine"), true, out s)) throw new ModError("ses adı bilinmiyor: " + ModJson.S(q, "yerine")); ok = true; }, "ses"); if (ok) yield return Sound(f, c => { if (c != null) clips[s] = c; else bad += "ses okunamadı: " + Path.GetFileName(f) + "\n"; }); }
                foreach (object o in ModJson.L(m.json, "arabalar")) { object q = o; run(() => AddCar(m, q), "araba"); yield return null; }
                foreach (object o in ModJson.L(m.json, "karakterler")) { object q = o; run(() => { GameObject g = ModModel.Load(Inside(m.dir, ModJson.S(q, "model")), store); people.Add(new Person { model = g, who = ModJson.S(q, "yerine", "yaya").ToLowerInvariant(), share = Mathf.Clamp01(ModJson.F(q, "oran", 0.3f)), height = ModJson.F(q, "boy", 0f) }); }, "karakter"); yield return null; }
                foreach (object o in ModJson.L(m.json, "haritalar")) { object q = o; int k = far; run(() => AddMap(m, q, ref k), "harita"); far = k; yield return null; }
                foreach (object o in ModJson.L(m.json, "scriptler")) { string f = "" + o; run(() => { string p = Inside(m.dir, f); if (new FileInfo(p).Length > 2 << 20) throw new ModError("script 2 MB'tan büyük"); ModApi a = new ModApi(m, stage); running.Add(a); a.Run(File.ReadAllText(p), f); }, f); yield return null; }
                m.error = bad.Trim();
            }
            Busy = false; if (n > 0 && GameManager.I != null) GameManager.I.Notify(n + " mod açık", UITheme.Violet); Debug.Log("[Mod] acik=" + n + " araba=" + cars.Count + " karakter=" + people.Count + " script=" + running.Count);
        }
        public static IEnumerator Sound(string file, Action<AudioClip> done)
        {
            string x = Path.GetExtension(file).ToLowerInvariant(); AudioType t = x == ".wav" ? AudioType.WAV : x == ".ogg" ? AudioType.OGGVORBIS : AudioType.MPEG; if (!File.Exists(file)) { done(null); yield break; }
            using (UnityWebRequest r = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, t)) { yield return r.SendWebRequest(); AudioClip c = null; try { if (r.result == UnityWebRequest.Result.Success) c = DownloadHandlerAudioClip.GetContent(r); } catch (Exception) { } done(c); }
        }
        public static AudioClip Clip(Sfx s) { AudioClip c; return I != null && I.clips.Count > 0 && I.clips.TryGetValue(s, out c) ? c : null; }

        // ---- cars
        static readonly string[] WheelWords = { "teker", "wheel", "tire", "tyre", "lastik" };
        void AddCar(ModInfo m, object q)
        {
            string id = ModJson.S(q, "id", ModJson.S(q, "ad", "araba")), old = ModJson.S(q, "yerine"); GameObject g = ModModel.Load(Inside(m.dir, ModJson.S(q, "model")), store); g.SetActive(true); g.transform.localRotation = Quaternion.Euler(0f, ModJson.F(q, "don", 0f), 0f); Bounds b = Size(g); float len = ModJson.F(q, "uzunluk", 0f); if (len > 0.3f && b.size.z > 0.01f) { g.transform.localScale *= len / b.size.z; b = Size(g); }
            if (b.size.magnitude > 80f || b.size.magnitude < 0.3f) throw new ModError(id + ": model boyu garip (" + b.size.z.ToString("0.0") + " m). \"uzunluk\" yaz."); g.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z); GameObject holder = new GameObject("mod_" + id); holder.transform.SetParent(store, false); g.transform.SetParent(holder.transform, true);
            VehicleDef d = old != "" ? GameData.Vehicle(old) : null; if (old != "" && d == null) throw new ModError("oyunda böyle bir araç yok: " + old);
            if (d == null)
            {
                VehicleClass cls; if (!Enum.TryParse(ModJson.S(q, "sinif", "Sport"), true, out cls)) cls = VehicleClass.Sport; string full = "mod:" + m.id + ":" + id;
                d = new VehicleDef { id = full, name = Short(ModJson.S(q, "ad", id), 24), description = "Mod arabası (" + m.name + ")", cls = cls, price = Mathf.Clamp(ModJson.I(q, "fiyat", 20000), 0, 100000000), maxSpeed = Mathf.Clamp(ModJson.F(q, "hiz", 180f), 10f, 500f), acceleration = Mathf.Clamp(ModJson.F(q, "ivme", 10f), 1f, 40f), handling = Mathf.Clamp(ModJson.F(q, "yol_tutus", 1.1f), 0.3f, 2.5f), mass = Mathf.Clamp(ModJson.F(q, "agirlik", 1400f), 100f, 40000f), width = Mathf.Clamp(b.size.x, 0.4f, 6f), height = Mathf.Clamp(b.size.y, 0.4f, 6f), length = Mathf.Clamp(b.size.z, 0.8f, 24f), color = Color.white, seats = Mathf.Clamp(ModJson.I(q, "koltuk", 2), 1, 8), siren = ModJson.B(q, "siren", false), boat = false };
                GameData.Vehicles.Add(d); added.Add(d); m.cars.Add(full);
            }
            cars[d.id] = holder;
        }
        public static bool BuildCar(Transform root, VehicleDef def)
        {
            GameObject t; if (I == null || I.cars.Count == 0 || !I.cars.TryGetValue(def.id, out t) || t == null) return false; GameObject g = Instantiate(t, root, false); g.SetActive(true); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; root.gameObject.AddComponent<ModCar>(); List<WheelVisual> wheels = new List<WheelVisual>(); List<Transform> found = new List<Transform>(); Wheels(g.transform, found);
            foreach (Transform w in found)
            {
                Renderer[] rs = w.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue; Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds); Transform piv = new GameObject("WheelPivot").transform; piv.SetParent(root, false); piv.position = b.center; Transform spin = new GameObject("Wheel").transform; spin.SetParent(piv, false); spin.localRotation = Quaternion.Euler(0f, 0f, 90f); w.SetParent(spin, true);
                wheels.Add(new WheelVisual { pivot = piv, spin = spin, front = piv.localPosition.z > 0f });
            }
            root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = wheels; return true;
        }
        static void Wheels(Transform t, List<Transform> l) { string n = t.name.ToLowerInvariant(); if (!n.Contains("steering") && !n.Contains("direksiyon")) foreach (string w in WheelWords) if (n.Contains(w) && t.GetComponentInChildren<Renderer>(true) != null) { l.Add(t); return; } foreach (Transform c in t) Wheels(c, l); }
        public static Bounds Size(GameObject g) { Renderer[] rs = g.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) throw new ModError("modelin içi boş"); Bounds b = new Bounds(); bool any = false; foreach (Renderer r in rs) { MeshFilter f = r.GetComponent<MeshFilter>(); SkinnedMeshRenderer s = r as SkinnedMeshRenderer; Mesh m = s != null ? s.sharedMesh : f != null ? f.sharedMesh : null; if (m == null) continue; Bounds l = m.bounds; Transform t = r.transform; for (int i = 0; i < 8; i++) { Vector3 p = t.TransformPoint(l.center + Vector3.Scale(l.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1))); if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; } } } return b; }
        public static void Call(string carId)
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.OnlineMode || StoryMode.On) return; Transform p = g.Player.transform; VehicleDef d = GameData.Vehicle(carId); if (d == null) return; Vector3 at = p.position + p.forward * (d.length * 0.5f + 3.5f); RaycastHit h; if (Physics.Raycast(at + Vector3.up * 6f, Vector3.down, out h, 20f, ~(1 << 2), QueryTriggerInteraction.Ignore)) at.y = h.point.y; VehicleFactory.Spawn(carId, at + Vector3.up * 0.4f, p.eulerAngles.y + 90f);
        }

        // ---- maps
        void AddMap(ModInfo m, object q, ref int far)
        {
            string city = ModJson.S(q, "sehir", "hepsi").ToLowerInvariant(); bool own = city == "kendi"; if (!own && city != "hepsi" && city != City) return; Vector3 org = Origin; Transform holder = new GameObject("harita").transform; holder.SetParent(stage, false);
            if (own) { org = Origin + new Vector3(0f, 1500f + 600f * far++, 0f); m.place = org + ModJson.V(q, "dogus", Vector3.up); } holder.position = org; bool solid = ModJson.B(q, "carpisma", true);
            if (ModJson.S(q, "model") != "")
            {
                GameObject g = ModModel.Load(Inside(m.dir, ModJson.S(q, "model")), holder); g.transform.localPosition = ModJson.V(q, "yer", Vector3.zero); Vector3 r = ModJson.V(q, "don", Vector3.zero); g.transform.localRotation = Quaternion.Euler(r); g.transform.localScale *= ModJson.F(q, "boyut", 1f); if (solid) foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true)) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; g.SetActive(true);
            }
            if (own && ModJson.F(q, "zemin", 0f) > 0f) { float s = Mathf.Min(ModJson.F(q, "zemin", 0f), 4000f); Shape("kutu", new Vector3(0f, -0.5f, 0f), Vector3.zero, new Vector3(s, 1f, s), Hex(ModJson.S(q, "zemin_renk", "#6f8f55")), holder, true); }
            int n = 0; foreach (object o in ModJson.L(q, "parcalar")) { if (++n > 5000) break; Shape(ModJson.S(o, "tur", "kutu"), ModJson.V(o, "yer", Vector3.zero), ModJson.V(o, "don", Vector3.zero), ModJson.V(o, "boyut", Vector3.one), Hex(ModJson.S(o, "renk", "#b0b0b0")), holder, ModJson.B(o, "carpisma", true)); }
        }
        static readonly Dictionary<Color, Material> colours = new Dictionary<Color, Material>();
        public static Material Colour(Color c) { Material m; if (!colours.TryGetValue(c, out m) || m == null) { if (colours.Count > 400) colours.Clear(); colours[c] = m = ModModel.Mat("mod", c, 0.35f, 0f, null); } return m; }
        public static Color Hex(string s) { Color c; return ColorUtility.TryParseHtmlString(s, out c) ? c : Color.gray; }
        public static GameObject Shape(string kind, Vector3 at, Vector3 turn, Vector3 size, Color c, Transform parent, bool solid)
        {
            GameObject g = GameObject.CreatePrimitive(kind == "kure" ? PrimitiveType.Sphere : kind == "silindir" ? PrimitiveType.Cylinder : kind == "kapsul" ? PrimitiveType.Capsule : PrimitiveType.Cube); g.name = kind; g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(turn); g.transform.localScale = kind == "silindir" || kind == "kapsul" ? new Vector3(size.x, size.y * 0.5f, size.z) : size; g.GetComponent<Renderer>().sharedMaterial = Colour(c); if (!solid) Destroy(g.GetComponent<Collider>()); return g;
        }
        public static void Go(ModInfo m) { GameManager g = GameManager.I; if (m.place == null || g == null || g.Player == null) return; g.Player.ForceExitVehicle(); g.LastSafePosition = m.place.Value; g.Player.Teleport(m.place.Value, 0f); }

        // ---- textures and people
        void Paint()
        {
            foreach (Material mt in Resources.FindObjectsOfTypeAll<Material>()) { if (mt == null || !mt.HasProperty("_BaseMap") && !mt.HasProperty("_MainTex")) continue; Texture t = mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : mt.mainTexture; string n = t != null ? t.name : ""; foreach (KeyValuePair<string, Texture2D> p in paints) if (p.Key == n && n != "" || p.Key == mt.name && t != p.Value) { painted.Add(new KeyValuePair<Material, Texture>(mt, t)); if (mt.HasProperty("_BaseMap")) mt.SetTexture("_BaseMap", p.Value); else mt.mainTexture = p.Value; break; } }
        }
        /// <summary>Writes the names every texture mod needs into the mods folder.</summary>
        public static string ListTextures() { SortedSet<string> s = new SortedSet<string>(); foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) { Texture t = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null; if (t != null && t.name != "") s.Add(t.name + "   (" + t.width + "x" + t.height + ")"); } string f = Path.Combine(Root, "DOKU-ADLARI-" + City + ".txt"); File.WriteAllText(f, string.Join("\r\n", s)); return Path.GetFileName(f); }
        void Dress()
        {
            GameManager g = GameManager.I; NpcManager np = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.Npcs : null; int made = 0;
            foreach (Person p in people)
            {
                if (p.who == "yaya" || p.who == "polis") { if (np != null) for (int i = 0; i < np.pedestrians.Count && made < 6; i++) { Pedestrian d = np.pedestrians[i]; if (d == null || (p.who == "polis") != np.police.Contains(d)) continue; CharacterRig r = d.GetComponentInChildren<CharacterRig>(); if (r == null || r.GetComponent<ModBody>() != null || Mathf.Repeat(Mathf.Abs(d.GetHashCode()) * 0.6180339f + p.model.GetHashCode() * 0.37f, 1f) > p.share) continue; ModBody.Put(r, p.model, p.height); made++; } }
                else if (g.Player != null) { CharacterRig r = g.Player.Avatar; if (r != null && r.GetComponent<ModBody>() == null && (p.who == "oyuncu" || p.who == "nomi" == NomiSkin.Is(r))) ModBody.Put(r, p.model, p.height); }
            }
        }

        public const string Guide = @"WeeK VII - MOD BİLGİSİ (bu yazıyı bir yapay zekâya ver, sana mod yapsın)

Mod = 'modlar' klasörünün içinde bir klasör ya da zip. İçinde mod.json olmalı. Dosyalar: json, js, glb/gltf/obj, png/jpg, wav/ogg/mp3.
Ölçü: 1 birim = 1 metre, y yukarı. Modellerin önü +Z (Blender'da -Y), sıkıştırmasız glb. Renk '#rrggbb'.

mod.json:
{ ""ad"":""Modum"", ""yapan"":""Ben"", ""surum"":""1.0"", ""aciklama"":""Ne yapar"",
  ""scriptler"":[""ana.js""],
  ""arabalar"":[{""id"":""buggy"",""ad"":""Buggy"",""model"":""buggy.glb"",""uzunluk"":4,""hiz"":200,""ivme"":12,""yol_tutus"":1.2,""agirlik"":900,""sinif"":""Sport""}],
     tekerlek parçalarının adında 'teker' geçsin (teker_on_sol...). ""yerine"":""sport"" yazarsan oyundaki aracın yerine geçer. ""don"":180 ters duran modeli çevirir.
  ""haritalar"":[{""sehir"":""nomi"",""model"":""ev.glb"",""yer"":[10,0,20],""don"":[0,90,0],""boyut"":1,""carpisma"":true,
     ""parcalar"":[{""tur"":""kutu"",""yer"":[0,1,0],""boyut"":[2,2,2],""don"":[0,0,0],""renk"":""#ff0000""}]}],
     sehir: nomi, ortakoy, losangeles, hepsi ya da kendi (ayrı dünya: ""zemin"":500, ""zemin_renk"", ""dogus"":[0,1,0]). tur: kutu, kure, silindir, kapsul.
  ""karakterler"":[{""model"":""adam.glb"",""yerine"":""yaya"",""oran"":0.3,""boy"":1.8}],
     yerine: yaya, polis, oyuncu, nomi, kaan. İskelet: Mixamo adları (Hips, Spine, Head, LeftArm, LeftForeArm, LeftUpLeg, LeftLeg...).
  ""dokular"":[{""yerine"":""oyundaki doku adı"",""dosya"":""yeni.png""}],
  ""sesler"":[{""yerine"":""Horn"",""dosya"":""korna.wav""}] }   (Horn, Siren, GunPistol, GunRifle, Explosion, CarCrash, CarDoor, Phone...)

Script = sade JavaScript (let, function, =>, if, for, while, liste, nesne, Math). class, import, async, dosya ve internet YOK. Oyun 'oyun' nesnesiyle yönetilir:
oyun.mesaj(yazi)  oyun.yaz(ad, yazi, x, y, boy, renk) ekrana yazı (x,y 0-1; yazi '' = sil)  oyun.soru(yazi, ['A','B'], sira => {})
oyun.oyuncu() → {x,y,z,yon,can,para,aranma,aracta,hiz}  oyun.isinla(x,y,z)  oyun.para(+/-)  oyun.can(+/-)  oyun.aranma(0-5)
oyun.kare(dt => {})  oyun.her(saniye, () => {})  oyun.sonra(saniye, () => {})  oyun.tus('K', () => {})  oyun.basili('K')
oyun.nesne('kutu' ya da 'model.glb', x,y,z, {boyut:[1,1,1], don:[0,0,0], renk:'#f00', carpisma:true, fizik:true, agirlik:20}) → n
  n.yer() n.tasi(x,y,z) n.dondur(x,y,z) n.boyut(x,y,z) n.renk('#0f0') n.it(x,y,z) n.sil()
oyun.arac(id, x,y,z, yon) → a   a.yer() a.hiz(kmh) a.bin() a.it(x,y,z) a.tamir() a.sil()   (id: sedan, sport, suv, bike... ya da mod arabası)
oyun.insan(x,y,z, 'yaya'|'dusman'|'polis') → i   i.yer() i.canli() i.vur(guc) i.dusur(x,y,z) i.sil()
oyun.alan(x,y,z, yaricap, () => {girince}, () => {cikinca})  oyun.isaret(x,z) haritada rota  oyun.zemin(x,z) yer yüksekliği  oyun.uzaklik(x,y,z)
oyun.hava('Clear'|'Rain'|'Snow'|'Storm'|'Fog')  oyun.saat() / oyun.saat(18.5)  oyun.ses('x.wav', ses)  oyun.yercekimi(9.81)  oyun.silah('ak47', 90)
oyun.patlat(x,y,z)  oyun.rastgele(a,b)  oyun.sehir  oyun.kaydet('ad', deger)  oyun.oku('ad')

Kurallar: mod açıkken hikâye oynanmaz, online'da modlar kapalıdır. Kendi yaptığın ya da kullanma iznin olan modelleri koy.";
    }

    public class ModCar : MonoBehaviour { }

    /// <summary>A mod's figure on one of the game's skeletons: follows it bone by bone, whatever pose the file was made in.</summary>
    [DefaultExecutionOrder(9000)]
    public class ModBody : MonoBehaviour
    {
        class Bone { public Transform from, to; public Quaternion rest; public bool loose; } readonly List<Bone> bones = new List<Bone>(); readonly List<Renderer> hidden = new List<Renderer>(); CharacterRig rig; Transform model, hips; float ratio = 1f; float look;
        static string Norm(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) b.Append(c); return b.ToString().Replace("mixamorig", "").Replace("bip01", "").Replace("bip001", "").Replace("def", ""); }
        static Transform Find(Transform[] all, params string[] names) { foreach (string n in names) foreach (Transform t in all) if (Norm(t.name) == n) return t; return null; }
        public static ModBody Put(CharacterRig rig, GameObject model, float height)
        {
            GameObject g = Instantiate(model); g.name = "ModBody"; g.SetActive(true); ModBody b = rig.gameObject.AddComponent<ModBody>(); b.rig = rig; b.model = g.transform; g.transform.position = Vector3.zero; g.transform.rotation = Quaternion.identity; Bounds s = Mods.Size(g); float h = height > 0.2f ? height : 1.8f; if (s.size.y > 0.01f) g.transform.localScale *= h / s.size.y; s = Mods.Size(g); Transform[] all = g.GetComponentsInChildren<Transform>(true); float foot = s.min.y;
            Transform hip = Find(all, "hips", "pelvis", "hip", "kalca"), torso = Find(all, "spine1", "spine01", "chest", "spine2", "spine", "torso", "govde", "gövde"), head = Find(all, "head", "kafa", "bas", "baş"), ulL = Find(all, "leftupleg", "leftupperleg", "thighl", "upperlegl", "leftthigh", "lthigh", "bacaksol", "solbacak"), ulR = Find(all, "rightupleg", "rightupperleg", "thighr", "upperlegr", "rightthigh", "rthigh", "bacaksag", "sagbacak");
            Transform[] to = { hip, torso, head, Find(all, "leftarm", "leftupperarm", "upperarml", "arml", "lupperarm", "kolsol", "solkol"), Find(all, "rightarm", "rightupperarm", "upperarmr", "armr", "rupperarm", "kolsag", "sagkol"), Find(all, "leftforearm", "leftlowerarm", "forearml", "lowerarml", "lforearm", "dirseksol", "soldirsek"), Find(all, "rightforearm", "rightlowerarm", "forearmr", "lowerarmr", "rforearm", "dirseksag", "sagdirsek"), ulL ?? Find(all, "leftleg", "legl"), ulR ?? Find(all, "rightleg", "legr"), ulL != null ? Find(all, "leftleg", "leftlowerleg", "shinl", "calfl", "lowerlegl", "lcalf", "dizsol", "soldiz") : null, ulR != null ? Find(all, "rightleg", "rightlowerleg", "shinr", "calfr", "lowerlegr", "rcalf", "dizsag", "sagdiz") : null };
            Transform[] from = { rig.hips, rig.torso, rig.head, rig.armL, rig.armR, rig.elbowL, rig.elbowR, rig.legL, rig.legR, rig.kneeL, rig.kneeR }; int[] child = { -1, -1, -1, 5, 6, -2, -2, 9, 10, -2, -2 };
            for (int i = 0; i < to.Length; i++)
            {
                if (to[i] == null || from[i] == null) continue; Quaternion align = Quaternion.identity; Vector3 dir = Vector3.zero;
                if (child[i] >= 0 && to[child[i]] != null) dir = to[child[i]].position - to[i].position; else if (child[i] == -2) { int upper = Array.IndexOf(child, i); if (upper >= 0 && to[upper] != null) dir = to[i].position - to[upper].position; Transform end = to[i].childCount > 0 ? to[i].GetChild(0) : null; if (end != null && (end.position - to[i].position).magnitude > 0.08f) dir = end.position - to[i].position; }
                if (dir.sqrMagnitude > 0.0001f) align = Quaternion.FromToRotation(dir.normalized, Vector3.down); b.bones.Add(new Bone { from = from[i], to = to[i], rest = align * to[i].rotation, loose = i > 0 && hip != null && !to[i].IsChildOf(hip) || hip == null && to[i].parent == g.transform });
            }
            b.hips = hip; float rh = rig.hips != null ? rig.hips.position.y - rig.transform.position.y : 0.9f; if (hip != null && rh > 0.1f) b.ratio = (hip.position.y - foot) / rh; g.transform.SetParent(rig.transform, true);
            foreach (Renderer r in rig.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(g.transform) && (rig.handR == null || !r.transform.IsChildOf(rig.handR) || r.transform.parent == rig.handR && rig.renderers.Contains(r))) { r.forceRenderingOff = true; b.hidden.Add(r); } if (b.bones.Count == 0) { g.transform.SetParent(rig.transform, false); g.transform.localPosition = new Vector3(0f, -foot, 0f); g.transform.localRotation = Quaternion.identity; } return b;
        }
        void LateUpdate()
        {
            if (rig == null || model == null) return; Quaternion q = rig.transform.rotation; if (bones.Count == 0) return; model.rotation = q; model.position = rig.transform.position;
            if (hips != null && rig.hips != null) { Vector3 p = rig.hips.position - rig.transform.position; hips.position = rig.transform.position + new Vector3(p.x, p.y * ratio, p.z); } for (int i = 0; i < bones.Count; i++) { Bone b = bones[i]; if (b.from == null || b.to == null) continue; b.to.rotation = b.from.rotation * b.rest; if (b.loose) b.to.position = b.from.position; }
            if (GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.Avatar == rig && Time.time > look) { look = Time.time + 0.2f; bool own = CameraRig.Instance != null && CameraRig.Instance.FirstPerson; foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = own ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On; }
        }
        public void Remove() { foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false; if (model != null) Destroy(model.gameObject); Destroy(this); }
    }

    /// <summary>What a script can reach: the object `oyun`.</summary>
    public class ModApi
    {
        readonly ModInfo mod; readonly Transform stage; ModScript js; string file; bool dead; readonly List<object> frames = new List<object>(); class Timer { public float every, left; public object fn; public bool once; } readonly List<Timer> timers = new List<Timer>(); class Key { public KeyCode k; public object fn; } readonly List<Key> keys = new List<Key>();
        class Area { public Vector3 at; public float r; public object enter, leave; public bool inside; } readonly List<Area> areas = new List<Area>(); class Line { public string id, text; public float x, y; public int size; public Color c; } readonly List<Line> lines = new List<Line>(); readonly List<GameObject> made = new List<GameObject>(); readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>(); readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();
        string ask; List<string> answers; object askFn; AudioSource voice;
        public ModApi(ModInfo m, Transform s) { mod = m; stage = new GameObject("mod_" + m.id).transform; stage.SetParent(s, false); }
        static float F(object[] a, int i, float d = 0f) { if (i >= a.Length || a[i] == null) return d; double v = ModScript.Num(a[i]); return double.IsNaN(v) || double.IsInfinity(v) ? d : Mathf.Clamp((float)v, -1e6f, 1e6f); }
        static string S(object[] a, int i, string d = "") { return i < a.Length && a[i] != null ? ModScript.Text(a[i]) : d; }
        static object O(object[] a, int i) { return i < a.Length ? a[i] : null; }
        static Vector3 P(object[] a, int i) { return Mods.Origin + new Vector3(F(a, i), F(a, i + 1), F(a, i + 2)); }
        static ModObj At(Vector3 p) { p -= Mods.Origin; return new ModObj { { "x", (double)p.x }, { "y", (double)p.y }, { "z", (double)p.z } }; }
        static Vector3 V3(object o, Vector3 d) { List<object> l = o as List<object>; if (l != null && l.Count > 2) return new Vector3((float)ModScript.Num(l[0]), (float)ModScript.Num(l[1]), (float)ModScript.Num(l[2])); if (o is double) return Vector3.one * (float)(double)o; return d; }
        static GameManager G { get { return GameManager.I; } }

        public void Run(string src, string name)
        {
            file = name; ModObj o = new ModObj(), con = new ModObj(); Action<string, Func<object[], object>> f = (n, d) => o[n] = (ModFn)(a => d(a)); con["log"] = (ModFn)(a => { Debug.Log("[Mod] " + mod.id + ": " + S(a, 0)); return null; });
            f("mesaj", a => { G.Notify(S(a, 0), UITheme.Violet); return null; }); f("yaz", a => { string id = S(a, 0); lines.RemoveAll(l => l.id == id); if (S(a, 1) != "" && lines.Count < 60) lines.Add(new Line { id = id, text = S(a, 1), x = F(a, 2, 0.5f), y = F(a, 3, 0.1f), size = (int)Mathf.Clamp(F(a, 4, 24f), 8f, 120f), c = Mods.Hex(S(a, 5, "#ffffff")) }); return null; });
            f("soru", a => { ask = S(a, 0); answers = new List<string>(); foreach (object x in O(a, 1) as List<object> ?? new List<object> { "TAMAM" }) if (answers.Count < 6) answers.Add(ModScript.Text(x)); askFn = O(a, 2); return null; });
            f("oyuncu", a => { PlayerController p = G.Player; ModObj r = At(p.transform.position); Vehicle v = p.CurrentVehicle; r["yon"] = (double)p.transform.eulerAngles.y; r["can"] = (double)G.Health; r["para"] = (double)G.Money; r["aranma"] = (double)G.Wanted; r["aracta"] = v != null; r["hiz"] = v != null ? (double)v.SpeedKmh : 0d; return r; });
            f("isinla", a => { Vector3 p = P(a, 0); G.Player.ForceExitVehicle(); G.LastSafePosition = p; G.Player.Teleport(p, F(a, 3, G.Player.transform.eulerAngles.y)); return null; }); f("para", a => { float n = F(a, 0); if (n >= 0f) G.AddMoney(n); else G.SpendMoney(Mathf.Min(-n, G.Money)); return (double)G.Money; }); f("can", a => { float n = F(a, 0); if (n >= 0f) G.HealPlayer((int)n); else G.DamagePlayer(-n, mod.name); return (double)G.Health; }); f("aranma", a => { G.SetWanted(Mathf.Clamp((int)F(a, 0), 0, 5)); return null; });
            f("kare", a => { if (frames.Count < 50) frames.Add(O(a, 0)); return null; }); f("her", a => { if (timers.Count < 500) timers.Add(new Timer { every = Mathf.Max(0.02f, F(a, 0, 1f)), left = Mathf.Max(0.02f, F(a, 0, 1f)), fn = O(a, 1) }); return null; }); f("sonra", a => { if (timers.Count < 500) timers.Add(new Timer { left = F(a, 0), fn = O(a, 1), once = true }); return null; });
            f("tus", a => { KeyCode k = Code(S(a, 0)); if (keys.Count < 60) keys.Add(new Key { k = k, fn = O(a, 1) }); return null; }); f("basili", a => GInput.GetKey(Code(S(a, 0))));
            f("nesne", a => Thing(a)); f("arac", a => Car(a)); f("insan", a => Human(a)); f("alan", a => { if (areas.Count < 300) areas.Add(new Area { at = P(a, 0), r = F(a, 3, 3f), enter = O(a, 4), leave = O(a, 5) }); return null; }); f("isaret", a => { Waypoint.Set(P(new object[] { O(a, 0), 0d, O(a, 1) }, 0)); return null; });
            f("zemin", a => { RaycastHit h; Vector3 p = P(new object[] { O(a, 0), 0d, O(a, 1) }, 0); return Physics.Raycast(new Vector3(p.x, 400f, p.z), Vector3.down, out h, 900f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? (double)(h.point.y - Mods.Origin.y) : 0d; }); f("uzaklik", a => (double)Vector3.Distance(G.Player.transform.position, P(a, 0)));
            f("hava", a => { WeatherType w; if (!Enum.TryParse(S(a, 0), true, out w)) throw new ModError("hava bilinmiyor: " + S(a, 0)); if (WeatherSystem.I != null) WeatherSystem.I.Force(w); return null; }); f("saat", a => { if (a.Length > 0) G.DayNight.SetTime(Mathf.Repeat(F(a, 0), 24f)); return (double)G.DayNight.TimeOfDay; });
            f("ses", a => { Play(S(a, 0), Mathf.Clamp01(F(a, 1, 1f))); return null; }); f("yercekimi", a => { Physics.gravity = new Vector3(0f, -Mathf.Clamp(F(a, 0, 9.81f), -30f, 60f), 0f); return null; }); f("silah", a => { if (GameData.Weapon(S(a, 0)) == null) throw new ModError("silah bilinmiyor: " + S(a, 0)); G.Player.Combat.AddWeapon(S(a, 0), (int)Mathf.Clamp(F(a, 1, 60f), 0f, 999f), true); return null; });
            f("patlat", a => { VFX.Explosion(P(a, 0), Mathf.Clamp(F(a, 3, 6f), 1f, 20f), 120f, true); return null; }); f("rastgele", a => a.Length > 1 ? (double)UnityEngine.Random.Range(F(a, 0), F(a, 1)) : (double)UnityEngine.Random.value); o["sehir"] = GameManager.CityName;
            f("kaydet", a => { string s = ModScript.Text(O(a, 1)); PlayerPrefs.SetString("modveri." + mod.id + "." + Cut(S(a, 0), 40), (O(a, 1) is double ? "n" : "s") + Cut(s, 2000)); return null; }); f("oku", a => { string s = PlayerPrefs.GetString("modveri." + mod.id + "." + Cut(S(a, 0), 40), ""); if (s == "") return O(a, 1); return s[0] == 'n' ? (object)ModScript.Num(s.Substring(1)) : s.Substring(1); });
            js = new ModScript(src, new ModObj { { "oyun", o }, { "console", con } }); js.Start();
        }
        static string Cut(string s, int n) { return s.Length > n ? s.Substring(0, n) : s; }
        static KeyCode Code(string s) { KeyCode k; if (s.Length == 1 && char.IsDigit(s[0])) return KeyCode.Alpha0 + (s[0] - '0'); if (!Enum.TryParse(s.Length == 1 ? s.ToUpperInvariant() : s, true, out k)) throw new ModError("tuş bilinmiyor: " + s); return k; }
        void Play(string n, float vol)
        {
            AudioClip c; if (voice == null) { voice = stage.gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; } if (sounds.TryGetValue(n, out c)) { if (c != null) voice.PlayOneShot(c, vol * GameSettings.SfxVolume); return; } if (sounds.Count > 60) return; string f = Mods.Inside(mod.dir, n); sounds[n] = null; Mods.I.StartCoroutine(Mods.Sound(f, x => { sounds[n] = x; if (x != null && voice != null) voice.PlayOneShot(x, vol * GameSettings.SfxVolume); }));
        }
        void Room() { made.RemoveAll(x => x == null); if (made.Count >= 1500) throw new ModError("çok fazla nesne (en fazla 1500)"); }
        object Thing(object[] a)
        {
            Room(); string k = S(a, 0, "kutu"); object op = O(a, 4); Vector3 at = P(a, 1), turn = V3(ModJson.Get(op, "don"), Vector3.zero), size = V3(ModJson.Get(op, "boyut"), Vector3.one); bool solid = ModJson.B(op, "carpisma", true), move = ModJson.B(op, "fizik", false); GameObject g;
            if (k.Contains(".")) { GameObject t; if (!models.TryGetValue(k, out t)) models[k] = t = ModModel.Load(Mods.Inside(mod.dir, k), stage); g = UnityEngine.Object.Instantiate(t, stage); g.transform.localScale = Vector3.Scale(g.transform.localScale, size); if (solid) foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true)) { MeshCollider c = f.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; if (move) c.convex = true; } g.SetActive(true); }
            else g = Mods.Shape(k, Vector3.zero, Vector3.zero, size, Mods.Hex(ModJson.S(op, "renk", "#c0c0c0")), stage, solid || move);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(turn)); if (move) { Rigidbody r = g.AddComponent<Rigidbody>(); r.mass = Mathf.Clamp(ModJson.F(op, "agirlik", 20f), 0.1f, 20000f); } made.Add(g); ModObj n = Handle(g);
            n["dondur"] = (ModFn)(x => { if (g != null) g.transform.rotation = Quaternion.Euler(F(x, 0), F(x, 1), F(x, 2)); return null; }); n["boyut"] = (ModFn)(x => { if (g != null) g.transform.localScale = new Vector3(F(x, 0, 1f), F(x, 1, F(x, 0, 1f)), F(x, 2, F(x, 0, 1f))); return null; }); n["renk"] = (ModFn)(x => { if (g != null) { Material m = Mods.Colour(Mods.Hex(S(x, 0))); foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m; } return null; }); return n;
        }
        ModObj Handle(GameObject g)
        {
            ModObj n = new ModObj(); n["yer"] = (ModFn)(x => g != null ? At(g.transform.position) : null); n["var"] = (ModFn)(x => g != null); n["sil"] = (ModFn)(x => { if (g != null) { Vehicle v = g.GetComponent<Vehicle>(); if (v != null && G.Player.CurrentVehicle == v) G.Player.ForceExitVehicle(); UnityEngine.Object.Destroy(g); } return null; });
            n["tasi"] = (ModFn)(x => { if (g != null) { Rigidbody r = g.GetComponent<Rigidbody>(); if (r != null) r.position = P(x, 0); g.transform.position = P(x, 0); } return null; }); n["it"] = (ModFn)(x => { Rigidbody r = g != null ? g.GetComponent<Rigidbody>() : null; if (r != null && !r.isKinematic) r.linearVelocity += new Vector3(F(x, 0), F(x, 1), F(x, 2)); return null; }); return n;
        }
        object Car(object[] a)
        {
            Room(); string id = S(a, 0, "sedan"); if (GameData.Vehicle(id) == null) { string own = "mod:" + mod.id + ":" + id; if (GameData.Vehicle(own) == null) throw new ModError("araç bilinmiyor: " + id); id = own; } Vehicle v = VehicleFactory.Spawn(id, P(a, 1) + Vector3.up * 0.3f, F(a, 4)); if (v == null) return null; made.Add(v.gameObject); ModObj n = Handle(v.gameObject);
            n["hiz"] = (ModFn)(x => { if (v == null) return 0d; if (x.Length > 0) v.rb.linearVelocity = v.transform.forward * (F(x, 0) / 3.6f) + Vector3.up * v.rb.linearVelocity.y; return (double)v.SpeedKmh; }); n["bin"] = (ModFn)(x => { if (v != null) G.Player.EnterVehicle(v); return null; }); n["tamir"] = (ModFn)(x => { if (v != null) v.Repair(9999f); return null; }); return n;
        }
        object Human(object[] a)
        {
            Room(); NpcManager np = ViceCityBootstrap.I.Npcs; string k = S(a, 3, "yaya"); Pedestrian p = k == "dusman" ? np.SpawnHostile(P(a, 0)) : k == "polis" ? np.SpawnPoliceAt(P(a, 0)) : np.SpawnCivilian(P(a, 0)); if (p == null) return null; made.Add(p.gameObject); ModObj n = Handle(p.gameObject);
            n["canli"] = (ModFn)(x => p != null && !p.IsDead); n["vur"] = (ModFn)(x => { if (p != null) p.TakeDamage(Mathf.Max(0f, F(x, 0, 20f)), p.transform.position + Vector3.up, Vector3.up, false, null); return null; }); n["dusur"] = (ModFn)(x => { if (p != null) p.Knockdown(new Vector3(F(x, 0), F(x, 1), F(x, 2)), Vector3.zero); return null; }); return n;
        }
        void Safe(object f, params object[] a) { if (dead || f == null) return; try { js.Call(f, a); } catch (Exception e) { dead = true; mod.error = file + ": " + e.Message; foreach (ModInfo m in Mods.All) if (m.id == mod.id) m.error = mod.error; Debug.LogWarning("[Mod] " + mod.id + " durdu: " + mod.error); G.Notify(mod.name + " modu hata verdi ve durdu: " + e.Message, UITheme.Bad); } }
        public void Tick(float dt)
        {
            if (dead || js == null) return; for (int i = 0; i < frames.Count; i++) Safe(frames[i], (double)dt);
            for (int i = timers.Count - 1; i >= 0 && i < timers.Count; i--) { Timer t = timers[i]; t.left -= dt; if (t.left > 0f) continue; if (t.once) timers.RemoveAt(i); else t.left = Mathf.Max(0.001f, t.left + t.every); Safe(t.fn); } if (G.CanControl) for (int i = 0; i < keys.Count; i++) if (GInput.GetKeyDown(keys[i].k)) Safe(keys[i].fn);
            Vector3 p = G.Player.transform.position; for (int i = 0; i < areas.Count; i++) { Area r = areas[i]; bool on = (p - r.at).sqrMagnitude < r.r * r.r; if (on == r.inside) continue; r.inside = on; Safe(on ? r.enter : r.leave); }
            if (ask != null && G.CanControl) for (int i = 0; i < answers.Count; i++) if (GInput.GetKeyDown(KeyCode.Alpha1 + i)) { object f = askFn; ask = null; Safe(f, (double)i); break; }
        }
        static GUIStyle st;
        public void Gui()
        {
            if (dead || lines.Count == 0 && ask == null || Event.current.type != EventType.Repaint || G == null || G.Phase != GamePhase.Playing) return; if (st == null) st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = false, wordWrap = true, fontStyle = FontStyle.Bold }; float k = Screen.height / 1080f;
            foreach (Line l in lines) Put(l.text, new Rect(l.x * Screen.width - 600f * k, l.y * Screen.height - 60f * k, 1200f * k, 120f * k), (int)(l.size * k), l.c);
            if (ask != null) { float h = (90f + answers.Count * 44f) * k; Rect r = new Rect(Screen.width * 0.5f - 420f * k, Screen.height * 0.68f - h * 0.5f, 840f * k, h); GUI.color = new Color(0f, 0f, 0f, 0.72f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; Put(ask, new Rect(r.x, r.y + 8f * k, r.width, 70f * k), (int)(26 * k), Color.white); for (int i = 0; i < answers.Count; i++) Put((i + 1) + "   " + answers[i], new Rect(r.x, r.y + (82f + i * 44f) * k, r.width, 40f * k), (int)(23 * k), UITheme.Cyan); }
        }
        static void Put(string s, Rect r, int size, Color c) { st.fontSize = Mathf.Max(8, size); st.normal.textColor = new Color(0f, 0f, 0f, 0.85f); GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), s, st); st.normal.textColor = c; GUI.Label(r, s, st); }
        public void Stop() { dead = true; foreach (GameObject g in made) if (g != null) { Vehicle v = g.GetComponent<Vehicle>(); if (v != null && G != null && G.Player != null && G.Player.CurrentVehicle == v) G.Player.ForceExitVehicle(); UnityEngine.Object.Destroy(g); } made.Clear(); if (stage != null) UnityEngine.Object.Destroy(stage.gameObject); }
    }
}
