using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace ViceCity
{
    /// <summary>
    /// Checks the game's GitHub releases at start. When a newer version is out it asks "GÜNCELLEME VAR".
    /// Windows: downloads the zip, closes the game, a small script swaps the files in and starts the new version.
    /// Android: opens the new APK's download (the phone then asks to install it).
    /// </summary>
    public class AutoUpdater : MonoBehaviour
    {
        const string Api = "https://api.github.com/repos/kral-mty-245/week-vi/releases/latest";
        static AutoUpdater I;

        enum Stage { Idle, Asking, Downloading, Installing, Failed }
        Stage stage;
        string newVersion, zipUrl, zipHash, apkUrl, linuxUrl, error; long have;
        long sizeBytes;
        float progress;
        UnityWebRequest dl;
        GUIStyle box, title, body, btn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null || Application.isEditor) return;
            if (System.Environment.CommandLine.Contains("-vcQuit") || System.Environment.CommandLine.Contains("-vcNoUpdate")) return;   // QA runs
            GameObject go = new GameObject("AutoUpdater");
            DontDestroyOnLoad(go);
            I = go.AddComponent<AutoUpdater>();
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4f);
            using (UnityWebRequest r = UnityWebRequest.Get(Api))
            {
                r.SetRequestHeader("Accept", "application/vnd.github+json");
                try { r.SetRequestHeader("User-Agent", "WeeK-VI-Game"); } catch { }
                r.timeout = 15;
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) { UnityEngine.Debug.Log("[Update] check failed: " + r.error); yield break; }
                string json = r.downloadHandler.text;
                Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
                if (!tag.Success) yield break;
                newVersion = tag.Groups[1].Value;
                if (System.Environment.CommandLine.Contains("-vcGuncelleDene")) qa = true;
                else if (!Newer(newVersion, GameData.Version)) { UnityEngine.Debug.Log("[Update] up to date (" + GameData.Version + ", latest " + newVersion + ")"); yield break; }
                foreach (Match a in Regex.Matches(json, "\"size\"\\s*:\\s*(\\d+)[^{}]*?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                {
                    string url = a.Groups[2].Value;
                    if (url.EndsWith(".zip") && url.ToLower().Contains("windows")) { zipUrl = url; long.TryParse(a.Groups[1].Value, out sizeBytes); Match d = Regex.Match(a.Value, "\"digest\"\\s*:\\s*\"sha256:([0-9a-fA-F]{64})\""); zipHash = d.Success ? d.Groups[1].Value.ToLowerInvariant() : null; }
                    else if (url.EndsWith(".apk")) apkUrl = url;
                    else if (url.EndsWith(".tar.gz") && url.ToLower().Contains("linux")) linuxUrl = url;
                }
                bool can = Application.platform == RuntimePlatform.LinuxPlayer ? linuxUrl != null : Application.platform == RuntimePlatform.Android ? apkUrl != null : Application.platform == RuntimePlatform.WindowsPlayer && zipUrl != null;
                UnityEngine.Debug.Log("[Update] new version " + newVersion + " zip=" + zipUrl + " apk=" + apkUrl);
                if (can) stage = Stage.Asking;
                if (qa) Accept();
            }
        }

        static bool Newer(string a, string b)
        {
            string[] x = a.Split('.'), y = b.Split('.');
            for (int i = 0; i < 3; i++)
            {
                int xi = 0, yi = 0;
                if (i < x.Length) int.TryParse(x[i], out xi);
                if (i < y.Length) int.TryParse(y[i], out yi);
                if (xi != yi) return xi > yi;
            }
            return false;
        }

        void Update()
        {
            if (stage == Stage.Asking)
            {
                if (GInput.GetKeyDown(KeyCode.Return) || PadSupport.ConfirmPressed()) Accept();
                else if (GInput.GetKeyDown(KeyCode.Escape) || PadSupport.CancelPressed()) stage = Stage.Idle;
            }
            else if (stage == Stage.Failed)
            {
                if (GInput.GetKeyDown(KeyCode.Return) || GInput.GetKeyDown(KeyCode.Escape) || PadSupport.ConfirmPressed() || PadSupport.CancelPressed()) stage = Stage.Idle;
            }
            if (dl != null) progress = sizeBytes > 0 ? Mathf.Clamp01((have + (long)dl.downloadedBytes) / (float)sizeBytes) : dl.downloadProgress;
        }

        void Accept()
        {
            if (GInput.UsbEdition) { stage = Stage.Idle; return; }   // 7.10: the stick is renewed on a computer, never by the game itself
            if (Application.platform == RuntimePlatform.LinuxPlayer) { Application.OpenURL("https://week-vi.vercel.app/#indir"); stage = Stage.Idle; return; }   // Linux: the site, the new package is unpacked by hand
            if (Application.platform == RuntimePlatform.Android)
            {
                WeekBrowser.Open(apkUrl);
                stage = Stage.Idle;
                return;
            }
            StartCoroutine(DownloadAndInstall());
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool GetDiskFreeSpaceEx(string dir, out ulong mine, out ulong total, out ulong free);
        static long Free(string dir) { ulong a, b, c; return GetDiskFreeSpaceEx(dir, out a, out b, out c) ? (long)System.Math.Min(a, (ulong)long.MaxValue) : -1; }
#else
        static long Free(string dir) { return -1; }
#endif
        /// <summary>7.11: is there room for the package, for what comes out of it and for the copy? Null = yes (or it cannot be known).</summary>
        string Room(long already)
        {
            if (sizeBytes <= 0) return null; string game = Directory.GetParent(Application.dataPath).FullName; bool one = Path.GetPathRoot(game).ToLowerInvariant() == Path.GetPathRoot(Work).ToLowerInvariant();
            long unpack = System.Math.Max(0, sizeBytes - already) + (long)(sizeBytes * 2.4), copy = 400L << 20, a = Free(Work), b = Free(game); if (one) unpack += copy;
            UnityEngine.Debug.Log("[Update] bos yer: " + (a >> 20) + " MB, gereken " + (unpack >> 20) + " MB");
            if (a >= 0 && a < unpack) return "Diskte yer yok: " + Path.GetPathRoot(Work) + " sürücüsünde " + Gb(unpack) + " boş yer lazım, sende " + Gb(a) + " var. Biraz yer açıp tekrar dene.";
            if (!one && b >= 0 && b < copy) return "Oyunun olduğu " + Path.GetPathRoot(game) + " sürücüsünde yer kalmamış. En az " + Gb(copy) + " aç, tekrar dene.";
            return null;
        }
        static string Gb(long v) { return (v / 1073741824f).ToString("0.0") + " GB"; }

        string Work { get { return Path.Combine(Path.GetTempPath(), "WeeKVI_update"); } }

        IEnumerator DownloadAndInstall()
        {
            stage = Stage.Downloading; progress = 0f;
            // 7.7: what is already there stays: an update that broke off goes on where it stopped, also after the game was closed
            string zip = Path.Combine(Work, "guncelleme-" + newVersion + ".zip");
            try
            {
                Directory.CreateDirectory(Work); if (Directory.Exists(Path.Combine(Work, "x"))) Directory.Delete(Path.Combine(Work, "x"), true);
                foreach (string f in Directory.GetFiles(Work)) if (f != zip) File.Delete(f);
                if (sizeBytes > 0 && File.Exists(zip) && new FileInfo(zip).Length > sizeBytes) File.Delete(zip);
            }
            catch (System.Exception e) { Fail("Geçici klasör açılamadı: " + e.Message); yield break; }
            string full = Room(File.Exists(zip) ? new FileInfo(zip).Length : 0); if (full != null) { Fail(full); yield break; }
            string err = null;
            for (int dry = 0; ; )
            {
                have = File.Exists(zip) ? new FileInfo(zip).Length : 0; if (sizeBytes > 0 && have == sizeBytes) break;
                dl = new UnityWebRequest(zipUrl, UnityWebRequest.kHttpVerbGET); if (have > 0) dl.SetRequestHeader("Range", "bytes=" + have + "-");
                dl.downloadHandler = new DownloadHandlerFile(zip, have > 0) { removeFileOnAbort = false };
                yield return dl.SendWebRequest();
                bool ok = dl.result == UnityWebRequest.Result.Success; long code = dl.responseCode; err = dl.error; dl.Dispose(); dl = null;
                if (code >= 400 || have > 0 && code != 206 && code != 0)   // not the rest of the file but something else: that is cut off again (200 = the server cannot go on in the middle, from the start)
                {
                    try { using (FileStream f = File.OpenWrite(zip)) f.SetLength(code >= 400 && code != 416 ? have : 0); } catch (System.Exception) { }
                    if (++dry > 6) break; yield return new WaitForSecondsRealtime(3f); continue;
                }
                if (ok && sizeBytes <= 0) { err = null; break; }
                long now = File.Exists(zip) ? new FileInfo(zip).Length : 0; dry = now > have ? 0 : dry + 1; if (now == sizeBytes) { err = null; break; }
                if (dry > 6) break;
                note = "Bağlantı koptu, kaldığı yerden devam edecek…"; yield return new WaitForSecondsRealtime(Mathf.Min(20f, 3f * (dry + 1))); note = null;
            }
            if (!File.Exists(zip) || sizeBytes > 0 && new FileInfo(zip).Length != sizeBytes) { Fail("İnternet kesildi" + (err != null ? " (" + err + ")" : "") + ". İnen kısım duruyor: tekrar GÜNCELLE dersen kaldığı yerden devam eder."); yield break; }

            stage = Stage.Installing;
            yield return null;
            if (zipHash != null)
            {
                System.Threading.Tasks.Task<string> t = System.Threading.Tasks.Task.Run(() => { using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create()) using (FileStream f = File.OpenRead(zip)) return System.BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); });
                while (!t.IsCompleted) yield return null;
                if (t.IsFaulted || t.Result != zipHash) { try { File.Delete(zip); } catch (System.Exception) { } Fail("İnen dosya bozuk çıktı, silindi. Tekrar GÜNCELLE de, baştan insin."); yield break; }
                UnityEngine.Debug.Log("[Update] dosya sağlam");
            }
            if (qa) { UnityEngine.Debug.Log("[Update] deneme bitti"); stage = Stage.Idle; yield break; }
            string gameDir = Directory.GetParent(Application.dataPath).FullName;
            string exeName = Path.GetFileName(Application.dataPath);
            exeName = exeName.EndsWith("_Data") ? exeName.Substring(0, exeName.Length - 5) + ".exe" : "WeeK VI.exe";
            string bat = Path.Combine(Work, "install.bat");
            int pid = Process.GetCurrentProcess().Id;
            StringBuilder s = new StringBuilder();
            s.AppendLine("@echo off");
            s.AppendLine("chcp 65001 >nul");
            s.AppendLine("title WeeK VII guncelleniyor");
            s.AppendLine("echo WeeK VII " + newVersion + " kuruluyor, lutfen bekle...");
            s.AppendLine("set \"SYS=%SystemRoot%\\System32\"");
            s.AppendLine(":wait");
            s.AppendLine("\"%SYS%\\tasklist.exe\" /FI \"PID eq " + pid + "\" 2>nul | \"%SYS%\\find.exe\" \"" + pid + "\" >nul && (\"%SYS%\\timeout.exe\" /t 1 /nobreak >nul & goto wait)");
            s.AppendLine("mkdir \"" + Work + "\\x\" 2>nul");
            s.AppendLine("\"%SYS%\\tar.exe\" -xf \"" + zip + "\" -C \"" + Work + "\\x\"");
            s.AppendLine("if errorlevel 1 goto bad");
            s.AppendLine("set SRC=");
            s.AppendLine("for /f \"delims=\" %%F in ('dir /s /b \"" + Work + "\\x\\" + exeName + "\"') do if not defined SRC set \"SRC=%%~dpF\"");
            s.AppendLine("if not defined SRC goto bad");
            s.AppendLine("set TRY=0");
            s.AppendLine(":copy");
            s.AppendLine("\"%SYS%\\robocopy.exe\" \"%SRC%.\" \"" + gameDir + "\" /E /R:3 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
            s.AppendLine("if not errorlevel 8 goto done");
            s.AppendLine("set /a TRY+=1");
            s.AppendLine("if %TRY% LSS 3 (\"%SYS%\\timeout.exe\" /t 3 /nobreak >nul & goto copy)");
            s.AppendLine("color 4F");
            s.AppendLine("echo.");
            s.AppendLine("echo Bazi dosyalar kopyalanamadi. Disk dolu olabilir ya da bir program dosyayi tutuyor.");
            s.AppendLine("echo Oyunu ve acik klasorlerini kapat, sonra bir tusa bas: tekrar denenecek.");
            s.AppendLine("start \"\" /wait cmd /c \"echo WeeK VII kurulamadi: dosyalar kopyalanamadi. Yer ac ya da acik programlari kapat, sonra bir tusa bas. & pause >nul\"");
            s.AppendLine("color 07");
            s.AppendLine("set TRY=0");
            s.AppendLine("goto copy");
            s.AppendLine(":done");
            s.AppendLine("start \"\" \"" + Path.Combine(gameDir, exeName) + "\"");
            s.AppendLine("rmdir /s /q \"" + Work + "\\x\"");
            s.AppendLine("del \"" + zip + "\"");
            s.AppendLine("exit");
            s.AppendLine(":bad");
            s.AppendLine("start \"\" cmd /c \"echo Guncelleme dosyasi acilamadi, eski surum duruyor. Disk dolu olabilir. Oyunu acip tekrar dene ya da siteden indir. & pause\"");
            s.AppendLine("rmdir /s /q \"" + Work + "\\x\"");
            s.AppendLine("start \"\" \"" + Path.Combine(gameDir, exeName) + "\"");
            s.AppendLine("exit");
            try
            {
                File.WriteAllText(bat, s.ToString(), new UTF8Encoding(false));
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"\"" + bat + "\"\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized };
                Process.Start(psi);
            }
            catch (System.Exception e) { Fail("Kurulum başlatılamadı: " + e.Message); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        string note; bool qa;
        void Fail(string why) { error = why; stage = Stage.Failed; UnityEngine.Debug.LogWarning("[Update] " + why); }

        void OnGUI()
        {
            UITheme.GuiFont();
            if (stage == Stage.Idle) return;
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box);
                Texture2D t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.06f, 0.95f)); t.Apply();
                box.normal.background = t;
                title = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                title.normal.textColor = new Color(0.35f, 1f, 0.55f);
                body = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true, richText = true };
                body.normal.textColor = Color.white;
                btn = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold };
            }
            GUI.depth = -2000;
            float s = Screen.height / 1080f;
            Matrix4x4 m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = 820f, h = 300f, x = (Screen.width / s - w) * 0.5f, y = 140f;
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, box);
            bool android = Application.platform == RuntimePlatform.Android;
            switch (stage)
            {
                case Stage.Asking:
                    GUI.Label(new Rect(x, y + 22, w, 46), "GÜNCELLEME VAR!", title);
                    GUI.Label(new Rect(x + 30, y + 80, w - 60, 90), "WeeK VII <b>" + newVersion + "</b> çıktı (sende " + GameData.Version + ").\n" +
                        (GInput.UsbEdition ? "Bellekteki oyun kendini güncelleyemez. Belleği bir bilgisayara tak, yeni USB paketini üstüne kopyala. Kayıtların silinmez." : android ? "Yeni APK iner, telefon kurmak ister misin diye sorar." : "İndirip kendisi kurar, oyun kapanıp yeni sürümle açılır" + (sizeBytes > 0 ? "  (" + (sizeBytes / 1048576) + " MB)" : "") + "."), body);
                    if (GInput.UsbEdition) { if (ReplyPrompt.TapButton(new Rect(x + (w - 300) * 0.5f, y + 200, 300, 64), new GUIContent("TAMAM"), btn)) stage = Stage.Idle; break; }
                    if (ReplyPrompt.TapButton(new Rect(x + 90, y + 200, 300, 64), new GUIContent("GÜNCELLE"), btn)) Accept();
                    if (ReplyPrompt.TapButton(new Rect(x + w - 390, y + 200, 300, 64), new GUIContent("SONRA"), btn)) stage = Stage.Idle;
                    break;
                case Stage.Downloading:
                    GUI.Label(new Rect(x, y + 22, w, 46), "GÜNCELLEME İNİYOR", title);
                    GUI.Label(new Rect(x + 30, y + 90, w - 60, 40), "%" + Mathf.RoundToInt(progress * 100f) + (sizeBytes > 0 ? "  ·  " + Mathf.RoundToInt(progress * sizeBytes / 1048576f) + " / " + (sizeBytes / 1048576) + " MB" : ""), body);
                    GUI.Box(new Rect(x + 60, y + 160, w - 120, 26), GUIContent.none);
                    GUI.Box(new Rect(x + 60, y + 160, (w - 120) * progress, 26), GUIContent.none, btn);
                    GUI.Label(new Rect(x + 30, y + 210, w - 60, 60), note ?? "Oynamaya devam edebilirsin, bitince oyun kapanıp yeni sürüm açılacak.", body);
                    break;
                case Stage.Installing:
                    GUI.Label(new Rect(x, y + 100, w, 46), "KURULUYOR…", title);
                    break;
                case Stage.Failed:
                    GUI.Label(new Rect(x, y + 22, w, 46), "GÜNCELLENEMEDİ", title);
                    GUI.Label(new Rect(x + 30, y + 80, w - 60, 100), error ?? "", body);
                    if (ReplyPrompt.TapButton(new Rect(x + (w - 300) * 0.5f, y + 200, 300, 64), new GUIContent("TAMAM"), btn)) stage = Stage.Idle;
                    break;
            }
            GUI.matrix = m;
        }
    }
}
