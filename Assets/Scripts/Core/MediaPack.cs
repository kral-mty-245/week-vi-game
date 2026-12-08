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
        static readonly string[] RadioFiles = { "verity.mp3", "manifest.mp3", "apoya.mp3" };
        static readonly string[] TvFiles = { "tv_verity.mp4", "tv_apoya.mp4", "tv_cokhaber.mp4" };
        static readonly string[] SizeText = { "≈ 47 MB", "≈ 32 MB" };

        static MediaPack inst;
        static bool asking;
        static readonly bool[] declined = new bool[2];

        static string[] Files(Pack p) { return p == Pack.Radio ? RadioFiles : TvFiles; }
        static string Sub(Pack p) { return p == Pack.Radio ? "Radio" : "Videos"; }
        static string LocalDir(Pack p) { return Path.Combine(Path.Combine(Application.persistentDataPath, "Media"), Sub(p)); }

        /// <summary>True when the pack can play (downloaded, or still shipped inside this build).</summary>
        public static bool Ready(Pack p)
        {
            if (File.Exists(Path.Combine(LocalDir(p), ".done"))) return true;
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
                // fast path: a background HttpClient (UnityWebRequest crawled at ~50 KB/s in-game while curl got 4 MB/s)
                BgJob job = new BgJob();
                string url = BaseUrl + files[i];
                System.Threading.Tasks.Task.Run(() => job.Run(url, tmp));
                while (!job.done)
                {
                    float frac = job.total > 0 ? (float)((double)job.got / job.total) : 0f;
                    bar.fillAmount = (i + frac) / files.Length;
                    status.text = "İndiriliyor... " + Mathf.RoundToInt(bar.fillAmount * 100f) + "%  (" + (i + 1) + "/" + files.Length + ")";
                    yield return null;
                }
                if (job.error == null)
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(tmp, dst);
                    continue;
                }
                Debug.LogWarning("[MediaPack] HttpClient failed (" + job.error + "), trying UnityWebRequest");
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { }
                using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
                {
                    req.downloadHandler = new DownloadHandlerFile(tmp) { removeFileOnAbort = true };
                    UnityWebRequestAsyncOperation op = req.SendWebRequest();
                    while (!op.isDone)
                    {
                        bar.fillAmount = (i + req.downloadProgress) / files.Length;
                        status.text = "İndiriliyor... " + Mathf.RoundToInt(bar.fillAmount * 100f) + "%  (" + (i + 1) + "/" + files.Length + ")";
                        yield return null;
                    }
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

        /// <summary>One file download on a worker thread; the dialog polls got/total/done.</summary>
        sealed class BgJob
        {
            public volatile bool done;
            public long got, total;
            public string error;

            public void Run(string url, string path)
            {
                try
                {
                    using (var http = new System.Net.Http.HttpClient())
                    {
                        http.Timeout = TimeSpan.FromMinutes(10);
                        http.DefaultRequestHeaders.UserAgent.ParseAdd("WeeK-VI-Game");
                        using (var resp = http.GetAsync(url, System.Net.Http.HttpCompletionOption.ResponseHeadersRead).Result)
                        {
                            resp.EnsureSuccessStatusCode();
                            total = resp.Content.Headers.ContentLength ?? 0;
                            using (Stream src = resp.Content.ReadAsStreamAsync().Result)
                            using (FileStream dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                            {
                                byte[] buf = new byte[1 << 16];
                                int n;
                                while ((n = src.Read(buf, 0, buf.Length)) > 0) { dst.Write(buf, 0, n); got += n; }
                            }
                        }
                    }
                    if (total > 0 && got != total) error = "eksik indi (" + got + "/" + total + ")";
                }
                catch (Exception e) { error = e.GetBaseException().Message; }
                done = true;
            }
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
