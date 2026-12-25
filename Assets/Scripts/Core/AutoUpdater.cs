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
        string newVersion, zipUrl, apkUrl, linuxUrl, error;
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
                if (!Newer(newVersion, GameData.Version)) { UnityEngine.Debug.Log("[Update] up to date (" + GameData.Version + ", latest " + newVersion + ")"); yield break; }
                foreach (Match a in Regex.Matches(json, "\"size\"\\s*:\\s*(\\d+)[^{}]*?\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                {
                    string url = a.Groups[2].Value;
                    if (url.EndsWith(".zip") && url.ToLower().Contains("windows")) { zipUrl = url; long.TryParse(a.Groups[1].Value, out sizeBytes); }
                    else if (url.EndsWith(".apk")) apkUrl = url;
                    else if (url.EndsWith(".tar.gz") && url.ToLower().Contains("linux")) linuxUrl = url;
                }
                bool can = Application.platform == RuntimePlatform.LinuxPlayer ? linuxUrl != null : Application.platform == RuntimePlatform.Android ? apkUrl != null : Application.platform == RuntimePlatform.WindowsPlayer && zipUrl != null;
                UnityEngine.Debug.Log("[Update] new version " + newVersion + " zip=" + zipUrl + " apk=" + apkUrl);
                if (can) stage = Stage.Asking;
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
            if (dl != null) progress = dl.downloadProgress;
        }

        void Accept()
        {
            if (Application.platform == RuntimePlatform.LinuxPlayer) { Application.OpenURL("https://week-vi.vercel.app/#indir"); stage = Stage.Idle; return; }   // Linux: the site, the new package is unpacked by hand
            if (Application.platform == RuntimePlatform.Android)
            {
                WeekBrowser.Open(apkUrl);
                stage = Stage.Idle;
                return;
            }
            StartCoroutine(DownloadAndInstall());
        }

        string Work { get { return Path.Combine(Path.GetTempPath(), "WeeKVI_update"); } }

        IEnumerator DownloadAndInstall()
        {
            stage = Stage.Downloading; progress = 0f;
            try { if (Directory.Exists(Work)) Directory.Delete(Work, true); Directory.CreateDirectory(Work); }
            catch (System.Exception e) { Fail("Geçici klasör açılamadı: " + e.Message); yield break; }
            string zip = Path.Combine(Work, "update.zip");
            dl = new UnityWebRequest(zipUrl, UnityWebRequest.kHttpVerbGET);
            dl.downloadHandler = new DownloadHandlerFile(zip) { removeFileOnAbort = true };
            yield return dl.SendWebRequest();
            bool ok = dl.result == UnityWebRequest.Result.Success;
            string err = dl.error;
            dl.Dispose(); dl = null;
            if (!ok) { Fail("İndirme başarısız: " + err); yield break; }

            stage = Stage.Installing;
            yield return null;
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
            s.AppendLine("set SRC=");
            s.AppendLine("for /f \"delims=\" %%F in ('dir /s /b \"" + Work + "\\x\\" + exeName + "\"') do if not defined SRC set \"SRC=%%~dpF\"");
            s.AppendLine("if not defined SRC goto bad");
            s.AppendLine("\"%SYS%\\robocopy.exe\" \"%SRC%.\" \"" + gameDir + "\" /E /R:3 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
            s.AppendLine("start \"\" \"" + Path.Combine(gameDir, exeName) + "\"");
            s.AppendLine("rmdir /s /q \"" + Work + "\\x\"");
            s.AppendLine("del \"" + zip + "\"");
            s.AppendLine("exit");
            s.AppendLine(":bad");
            s.AppendLine("echo Guncelleme dosyasi bozuk. Oyunu siteden indir.");
            s.AppendLine("pause");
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
                        (android ? "Yeni APK iner, telefon kurmak ister misin diye sorar." : "İndirip kendisi kurar, oyun kapanıp yeni sürümle açılır" + (sizeBytes > 0 ? "  (" + (sizeBytes / 1048576) + " MB)" : "") + "."), body);
                    if (ReplyPrompt.TapButton(new Rect(x + 90, y + 200, 300, 64), new GUIContent("GÜNCELLE"), btn)) Accept();
                    if (ReplyPrompt.TapButton(new Rect(x + w - 390, y + 200, 300, 64), new GUIContent("SONRA"), btn)) stage = Stage.Idle;
                    break;
                case Stage.Downloading:
                    GUI.Label(new Rect(x, y + 22, w, 46), "GÜNCELLEME İNİYOR", title);
                    GUI.Label(new Rect(x + 30, y + 90, w - 60, 40), "%" + Mathf.RoundToInt(progress * 100f) + (sizeBytes > 0 ? "  ·  " + Mathf.RoundToInt(progress * sizeBytes / 1048576f) + " / " + (sizeBytes / 1048576) + " MB" : ""), body);
                    GUI.Box(new Rect(x + 60, y + 160, w - 120, 26), GUIContent.none);
                    GUI.Box(new Rect(x + 60, y + 160, (w - 120) * progress, 26), GUIContent.none, btn);
                    GUI.Label(new Rect(x + 30, y + 210, w - 60, 60), "Oynamaya devam edebilirsin, bitince oyun kapanıp yeni sürüm açılacak.", body);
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
