using System;
using System.IO;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// WeeK Browser: every external link in the game opens here instead of the system browser.
    /// Safety check first: only https (http is upgraded); other schemes (file:, javascript:, intent:, data:...) are
    /// refused; sites outside the WeeK VII list get a warning with the real domain before anything loads.
    /// Android: full-screen in-game WebView (Plugins/Android/WeekBrowser.java: no file access, no JS bridge,
    /// Safe Browsing). Windows: a chromeless Edge app window (no address bar tricks, separate profile-less window).
    /// </summary>
    public class WeekBrowser : MonoBehaviour
    {
        static WeekBrowser inst;

        /// <summary>Sites that open without a warning (the game's own pages and downloads).</summary>
        static readonly string[] Trusted =
        {
            "week-vi.vercel.app", "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com",
        };

        public static void Open(string url)
        {
            if (inst == null)
            {
                GameObject go = new GameObject("WeekBrowser");
                DontDestroyOnLoad(go);
                inst = go.AddComponent<WeekBrowser>();
            }
            inst.Check(url);
        }

        public static bool IsTrusted(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            foreach (string t in Trusted) if (host == t || host.EndsWith("." + t)) return true;
            return false;
        }

        void Check(string url)
        {
            url = (url ?? "").Trim();
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url.Substring(7);
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || string.IsNullOrEmpty(u.Host))
            {
                OverlayDialog.Show("WeeK Browser", "Bu bağlantı güvenli değil, açılmadı.\n\n" + Short(url) + "\n\nWeeK Browser yalnızca güvenli (https) sayfaları açar.", null, null,
                    new OverlayDialog.Choice("TAMAM", UITheme.Amber, OverlayDialog.Close));
                return;
            }
            if (u.AbsoluteUri.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) { AskApk(u.AbsoluteUri); return; }
            if (IsTrusted(u.Host)) { Launch(u.AbsoluteUri); return; }
            Debug.Log("[WeekBrowser] warning shown for " + u.Host);
            OverlayDialog.Show("WeeK Browser · DİKKAT",
                "Bu site WeeK VII'ye ait değil:\n\n<color=#FFBB40><b>" + u.Host + "</b></color>\n\nŞifre, kart bilgisi ya da kişisel bilgi girme. Açmak istiyor musun?",
                null, null,
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Good, OverlayDialog.Close),   // first = default: a stray Enter never opens a stranger's site
                new OverlayDialog.Choice("YİNE DE AÇ", UITheme.Bad, () => { OverlayDialog.Close(); Launch(u.AbsoluteUri); }));
        }

        static string Short(string s) { return s.Length > 90 ? s.Substring(0, 87) + "..." : s; }

        void AskApk(string url)
        {
            Uri u = new Uri(url);
            if (!IsTrusted(u.Host))
            {
                OverlayDialog.Show("WeeK Browser", "Tanımadığımız bir siteden uygulama (APK) indirilmek istendi, engellendi:\n\n" + u.Host, null, null,
                    new OverlayDialog.Choice("TAMAM", UITheme.Amber, OverlayDialog.Close));
                return;
            }
            OverlayDialog.Show("GÜNCELLEME İNDİR", "WeeK VII'nin APK dosyası telefonun indirme yöneticisiyle indirilecek.\nBitince dosyaya dokunup kur.", null, null,
                new OverlayDialog.Choice("İNDİR", UITheme.Good, () => { OverlayDialog.Close(); Application.OpenURL(url); }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Bad, OverlayDialog.Close));
        }

        void Launch(string url)
        {
            Debug.Log("[WeekBrowser] open " + url);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass b = new AndroidJavaClass("com.week.vi.browser.WeekBrowser"))
                    b.CallStatic("open", url, gameObject.name);
                return;
            }
            catch (Exception e) { Debug.LogWarning("[WeekBrowser] web view failed: " + e.Message); }
#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (OpenEdgeApp(url)) return;
#endif
            Application.OpenURL(url);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        static bool OpenEdgeApp(string url)
        {
            string[] roots = { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                               Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) };
            foreach (string r in roots)
            {
                if (string.IsNullOrEmpty(r)) continue;
                string edge = Path.Combine(r, "Microsoft", "Edge", "Application", "msedge.exe");
                if (!File.Exists(edge)) continue;
                try
                {
                    string data = Path.Combine(Application.persistentDataPath, "WeekBrowser");
                    var psi = new System.Diagnostics.ProcessStartInfo(edge,
                        "--app=\"" + url + "\" --window-size=1280,800 --user-data-dir=\"" + data + "\" --no-first-run --disable-extensions")
                    { UseShellExecute = false };
                    System.Diagnostics.Process.Start(psi);
                    return true;
                }
                catch (Exception e) { Debug.LogWarning("[WeekBrowser] edge failed: " + e.Message); }
            }
            return false;
        }
#endif

        // ------------------------------------------------------------------ messages from WeekBrowser.java

        void OnBrowserClosed(string _) { }
        void OnBrowserError(string e) { Debug.LogWarning("[WeekBrowser] " + e); }
        void OnBrowserDownload(string url) { Check(url); }
        void OnBrowserGameLink(string url)
        {
            string code = InviteLinks.CodeFrom(url);
            if (code != null && InviteLinks.I != null) InviteLinks.I.SendMessage("OnLinkFromBrowser", url, SendMessageOptions.DontRequireReceiver);
        }
        void OnBrowserBlocked(string url)
        {
            OverlayDialog.Show("WeeK Browser", "Güvenlik için bu bağlantı engellendi:\n\n" + Short(url), null, null,
                new OverlayDialog.Choice("TAMAM", UITheme.Amber, OverlayDialog.Close));
        }
    }
}
