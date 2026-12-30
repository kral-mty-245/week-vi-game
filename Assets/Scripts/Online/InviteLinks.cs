using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Online invite links: https://week-vi.vercel.app/online/ODAKODU (the site page opens the game through
    /// weekvi://join/ODAKODU, or Android opens the app straight from the https link when it is installed).
    /// On arrival: no profile yet → "create account" first, then "join this room?" → online sign-in → JoinCode.
    /// Windows: registers the weekvi:// protocol for the current user; a second copy started by a link hands the
    /// code to the running game through a small file and quits.
    /// </summary>
    public class InviteLinks : MonoBehaviour
    {
        public const string SiteBase = "https://week-vi.vercel.app/online/";
        public static InviteLinks I;

        string pending;
        bool handling;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        float pollTimer;
        static System.Threading.Mutex mutex;
#endif

        static string RequestFile { get { return Path.Combine(Application.persistentDataPath, "join_request.txt"); } }

        public static string LinkFor(string code) { return SiteBase + (code ?? "").Trim().ToUpperInvariant(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("InviteLinks");
            DontDestroyOnLoad(go);
            I = go.AddComponent<InviteLinks>();
        }

        void Awake()
        {
            string link = null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("weekvi:", StringComparison.OrdinalIgnoreCase)) link = a;
            bool first;
            try { mutex = new System.Threading.Mutex(true, "WeeKVI_Game_Instance", out first); } catch (Exception) { first = true; }
            if (!first && link != null)
            {
                // the game is already open: hand the code over and close this copy
                try { File.WriteAllText(RequestFile, link); } catch (Exception) { }
                Application.Quit();
                return;
            }
            RegisterProtocol();
#endif
            if (string.IsNullOrEmpty(link)) link = Application.absoluteURL;   // Android cold start from a link
            Application.deepLinkActivated += OnLink;                         // Android/iOS while running
            OnLink(link);
            // QA: -vcBrowse=<url> opens WeeK Browser a few seconds after start
            foreach (string a in Environment.GetCommandLineArgs())
                if (a.StartsWith("-vcBrowse=")) { string bu = a.Substring(10); Invoke2(6f, () => WeekBrowser.Open(bu)); }
        }

        void Invoke2(float t, Action a) { StartCoroutine(After(t, a)); }
        static IEnumerator After(float t, Action a) { yield return new WaitForSecondsRealtime(t); a(); }

        void OnDestroy() { Application.deepLinkActivated -= OnLink; }
        void OnLinkFromBrowser(string url) { OnLink(url); }   // weekvi:// link clicked inside WeeK Browser

        void OnLink(string url)
        {
            string code = CodeFrom(url);
            if (code == null) return;
            Debug.Log("[Invite] link " + url + " -> " + code);
            pending = code;
        }

        /// <summary>The room code out of weekvi://join/CODE or https://week-vi.vercel.app/online/CODE (null if none).</summary>
        public static string CodeFrom(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            string u = url.Trim();
            int q = u.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) u = u.Substring(0, q);
            u = u.TrimEnd('/');
            string low = u.ToLowerInvariant();
            int k = low.IndexOf("/online/");
            string tail = null;
            if (k >= 0 && (low.StartsWith("https://week-vi.vercel.app") || low.StartsWith("http://week-vi.vercel.app"))) tail = u.Substring(k + 8);
            else if (low.StartsWith("weekvi://join/")) tail = u.Substring(14);
            else if (low.StartsWith("weekvi:join/")) tail = u.Substring(12);
            if (tail == null) return null;
            var sb = new System.Text.StringBuilder();
            foreach (char c in tail) { if (char.IsLetterOrDigit(c) && c < 128) sb.Append(char.ToUpperInvariant(c)); else break; }
            return sb.Length >= 4 && sb.Length <= 12 ? sb.ToString() : null;
        }

        void Update()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            pollTimer -= Time.unscaledDeltaTime;
            if (pollTimer <= 0f)
            {
                pollTimer = 1f;
                try
                {
                    if (File.Exists(RequestFile))
                    {
                        string link = File.ReadAllText(RequestFile);
                        File.Delete(RequestFile);
                        OnLink(link);
                    }
                }
                catch (Exception) { }
            }
#endif
            if (pending == null || handling) return;
            GameManager gm = GameManager.I;
            if (gm == null || OverlayDialog.IsOpen || MediaPackBusy()) return;
            if (gm.Phase != GamePhase.Menu && gm.Phase != GamePhase.Playing && gm.Phase != GamePhase.Paused) return;
            if (gm.Phase == GamePhase.Menu && (gm.UI == null || gm.UI.Menu == null || !gm.UI.Menu.gameObject.activeInHierarchy)) return;   // intro video still on
            string code = pending; pending = null;
            Handle(code);
        }

        static bool MediaPackBusy() { return GameObject.Find("MediaPrompt") != null && GameObject.Find("MediaPrompt").activeInHierarchy; }

        void Handle(string code)
        {
            if (string.IsNullOrEmpty(GameSettings.ProfileName)) { AskAccount(code); return; }
            AskJoin(code);
        }

        void AskAccount(string code)
        {
            OverlayDialog.Show("HESAP AÇ",
                "Arkadaşın seni online odaya davet etti (kod " + code + ").\n\nKatılmadan önce bir hesap açman lazım.\nOyunda görünecek adını yaz:",
                "Adın (ör. Taha)", "",
                new OverlayDialog.Choice("HESABI AÇ", UITheme.Good, () =>
                {
                    string n = OverlayDialog.InputText;
                    if (n.Length < 2) { AskAccountError(code); return; }
                    GameSettings.ProfileName = n;
                    if (GameManager.I != null) { GameManager.I.ProfileName = n; if (GameManager.I.UI != null && GameManager.I.UI.Menu != null) GameManager.I.UI.Menu.ProfileSetExternally(n); }
                    OverlayDialog.Close();
                    AskJoin(code);
                }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Bad, OverlayDialog.Close));
        }

        void AskAccountError(string code)
        {
            OverlayDialog.Show("HESAP AÇ", "Adın en az 2 harf olmalı.\n\nOyunda görünecek adını yaz:", "Adın (ör. Taha)", OverlayDialog.InputText,
                new OverlayDialog.Choice("HESABI AÇ", UITheme.Good, () =>
                {
                    string n = OverlayDialog.InputText;
                    if (n.Length < 2) return;
                    GameSettings.ProfileName = n;
                    if (GameManager.I != null) { GameManager.I.ProfileName = n; if (GameManager.I.UI != null && GameManager.I.UI.Menu != null) GameManager.I.UI.Menu.ProfileSetExternally(n); }
                    OverlayDialog.Close();
                    AskJoin(code);
                }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Bad, OverlayDialog.Close));
        }

        void AskJoin(string code)
        {
            NetSession net = NetSession.Ensure();
            if (net.Status == NetSession.State.InSession && net.Code == code)
            {
                if (GameManager.I != null) GameManager.I.Notify("Zaten bu odadasın: " + code, UITheme.Cyan);
                return;
            }
            OverlayDialog.Show("ONLINE DAVET",
                "Oda kodu:  " + code + "\n\nBu online odaya katılmak ister misin?" +
                (net.Status == NetSession.State.InSession ? "\n\n(Şu anki online oyundan çıkman gerekecek.)" : ""),
                null, null,
                new OverlayDialog.Choice("KATIL", UITheme.Good, () => { OverlayDialog.Close(); StartCoroutine(Join(code)); }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Bad, OverlayDialog.Close));
        }

        /// <summary>7.11: KABUL ET on the card: out of the game that is running (saved first) and into the friend's room, without a second question.</summary>
        public static void Accept(string code)
        {
            if (I == null || string.IsNullOrEmpty(code)) return; GameManager g = GameManager.I; if (g == null) return; if (string.IsNullOrEmpty(GameSettings.ProfileName)) { I.AskAccount(code); return; }
            if (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Paused || g.Phase == GamePhase.Dead) { if (!g.OnlineMode && !g.SaveGame(true)) { OverlayDialog.Show("OYUN KAYDEDİLEMEDİ", "Şu an kayıt yapılamıyor. Arkadaşına gidersen son kaydından sonrası kaybolur.", null, null, new OverlayDialog.Choice("YİNE DE GİT", UITheme.Amber, () => { OverlayDialog.Close(); I.StartCoroutine(I.Leave(code)); }), new OverlayDialog.Choice("OYUNDA KAL", UITheme.Good, OverlayDialog.Close)); return; } }
            else if (g.Phase != GamePhase.Menu) { g.Notify("Şu an gidilemiyor. Biraz sonra kodla katıl: " + code, UITheme.Amber); return; }
            I.StartCoroutine(I.Leave(code));
        }
        IEnumerator Leave(string code)
        {
            GameManager g = GameManager.I; handling = true; if (NetSession.I != null && NetSession.I.Status != NetSession.State.None) NetSession.I.Leave(); if (g.Phase != GamePhase.Menu && ViceCityBootstrap.I != null) ViceCityBootstrap.I.ReturnToMenu();
            for (float t = 0f; t < 6f && (t < 1.5f || Unity.Netcode.NetworkManager.Singleton != null && (Unity.Netcode.NetworkManager.Singleton.IsListening || Unity.Netcode.NetworkManager.Singleton.ShutdownInProgress)); t += Time.unscaledDeltaTime) yield return null; yield return Join(code);
        }

        IEnumerator Join(string code)
        {
            handling = true;
            GameManager gm = GameManager.I;
            if (gm != null && gm.Phase == GamePhase.Menu && gm.UI != null && gm.UI.Menu != null && gm.UI.Menu.Lobby != null) gm.UI.Menu.Lobby.Open();
            OnlineService svc = OnlineService.Ensure();
            if (svc.Status != OnlineService.State.Online) svc.Connect();
            float t = 0f;
            while (svc.Status != OnlineService.State.Online && t < 25f)
            {
                if (svc.Status == OnlineService.State.Failed && t > 3f) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            handling = false;
            if (svc.Status != OnlineService.State.Online)
            {
                OverlayDialog.Show("BAĞLANILAMADI", "Online'a bağlanılamadı. İnternetini kontrol edip linke tekrar tıkla.\n\nYa da ONLINE menüsünde kodu elle yaz: " + code, null, null,
                    new OverlayDialog.Choice("TAMAM", UITheme.Amber, OverlayDialog.Close));
                yield break;
            }
            NetSession.Ensure().JoinCode(code);
        }

        // ------------------------------------------------------------------ sharing an invite

        /// <summary>Copies the invite link and, on Android, opens the share sheet (WhatsApp, Telegram...).</summary>
        public static void Share(string code)
        {
            string link = LinkFor(code);
            GUIUtility.systemCopyBuffer = link;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
                using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent"))
                using (AndroidJavaClass up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND"));
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), "WeeK VII'de online odama gel! " + link);
                    using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Daveti gönder"))
                        activity.Call("startActivity", chooser);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Invite] share failed: " + e.Message); }
#endif
            if (GameManager.I != null) GameManager.I.Notify("Davet linki kopyalandı: " + link, UITheme.Cyan);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        /// <summary>HKCU\Software\Classes\weekvi → this exe (per user, no admin). Rewritten when the game moved.</summary>
        static void RegisterProtocol()
        {
            try
            {
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Path.GetFileNameWithoutExtension(Application.dataPath).Replace("_Data", "") + ".exe"));
                if (!File.Exists(exe)) return;
                string cmd = "\"" + exe + "\" \"%1\"";
                if (PlayerPrefs.GetString("vc_protocol_cmd", "") == cmd) return;
                Reg("add \"HKCU\\Software\\Classes\\weekvi\" /ve /d \"URL:WeeK VII\" /f");
                Reg("add \"HKCU\\Software\\Classes\\weekvi\" /v \"URL Protocol\" /d \"\" /f");
                Reg("add \"HKCU\\Software\\Classes\\weekvi\\DefaultIcon\" /ve /d \"\\\"" + exe + "\\\",0\" /f");
                Reg("add \"HKCU\\Software\\Classes\\weekvi\\shell\\open\\command\" /ve /d \"\\\"" + exe + "\\\" \\\"%1\\\"\" /f");
                PlayerPrefs.SetString("vc_protocol_cmd", cmd);
                Debug.Log("[Invite] weekvi:// registered for " + exe);
            }
            catch (Exception e) { Debug.LogWarning("[Invite] protocol registration failed: " + e.Message); }
        }

        static void Reg(string args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"), args)
            { CreateNoWindow = true, UseShellExecute = false };
            using (var p = System.Diagnostics.Process.Start(psi)) p.WaitForExit(3000);
        }
#endif
    }
}
