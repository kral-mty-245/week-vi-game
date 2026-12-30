using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ViceCity
{
    public class VideoScreen : MonoBehaviour
    {
        private CanvasGroup group;
        private RawImage image;
        private VideoPlayer player;
        private AudioSource audioSource;
        private Text hint;
        private Text status;
        private AspectRatioFitter fitter;
        private RenderTexture rt;
        private string error;
        private bool stopRequested;

        public bool IsPlaying { get { return player != null && player.isPlaying; } }

        /// <summary>True when the last Play() call could not open or decode the file.</summary>
        public bool LastFailed { get; private set; }

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "VideoScreen");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = Color.black;
            image = UIFactory.Raw(root, "Video", Color.white);
            RectTransform ir = image.rectTransform;
            ir.anchorMin = new Vector2(0, 0);
            ir.anchorMax = new Vector2(1, 1);
            ir.offsetMin = Vector2.zero;
            ir.offsetMax = Vector2.zero;
            fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            hint = UIFactory.Label(root, "Hint", "ESC  ·  GEÇ", 24, new Color(1, 1, 1, 0.78f), TextAnchor.LowerRight);
            hint.rectTransform.anchorMin = new Vector2(1, 0);
            hint.rectTransform.anchorMax = new Vector2(1, 0);
            hint.rectTransform.pivot = new Vector2(1, 0);
            hint.rectTransform.anchoredPosition = new Vector2(-42, 28);
            hint.rectTransform.sizeDelta = new Vector2(260, 44);

            skipBox = UIFactory.Img(root, "Skip", UIFactory.Rounded, SkipIdle);
            skipBox.type = Image.Type.Sliced;
            RectTransform sb = skipBox.rectTransform;
            sb.anchorMin = sb.anchorMax = sb.pivot = new Vector2(1f, 0f);
            sb.anchoredPosition = new Vector2(-40f, 34f);
            sb.sizeDelta = new Vector2(170f, 56f);
            skipText = UIFactory.Label(sb, "Text", "ATLA", 24, Color.white, TextAnchor.MiddleCenter);
            skipText.rectTransform.anchorMin = Vector2.zero;
            skipText.rectTransform.anchorMax = Vector2.one;
            skipText.rectTransform.offsetMin = skipText.rectTransform.offsetMax = Vector2.zero;
            skipBox.gameObject.SetActive(false);

            status = UIFactory.Label(root, "Status", "", 22, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter);
            status.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            status.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            status.rectTransform.sizeDelta = new Vector2(600, 40);

            player = root.gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.errorReceived += (vp, msg) => { error = msg; Debug.LogWarning("[Video] " + msg); };
            rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
            rt.name = "VideoRT";
            rt.Create();
            player.targetTexture = rt;
            image.texture = rt;

            audioSource = root.gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.volume = 0.9f;
            player.SetTargetAudioSource(0, audioSource);
            root.gameObject.SetActive(false);
            UIFactory.SetActive(group, false);
        }

        /// <summary>True while a clip is actually on screen.</summary>
        public bool IsShowing { get { return group != null && group.alpha > 0.01f && image != null && image.enabled; } }

        private bool prepared;
        private bool ended;
        private bool backgroundActive;

        /// <summary>Prefers an H.264 transcode (X_h264.mp4) when present: old HEVC clips need it on Windows.</summary>
        string Resolve(string file)
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "Videos");
            string alt = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + "_h264.mp4");
#if UNITY_ANDROID
            // inside the APK there is no real file system path: use the H.264 clips directly
            return Path.Combine(dir, file);
#else
            // Linux can only decode WebM (VP8): the MP4 clips never played on the smart boards
            string web = Path.Combine(dir, Path.GetFileNameWithoutExtension(file) + ".webm");
            if (GInput.Linux && File.Exists(web)) return web;
            return File.Exists(alt) ? alt : Path.Combine(dir, file);
#endif
        }

        static string SeenKey(string file) { return "vc_video_seen_" + file; }

        /// <summary>A clip becomes skippable only after the player has watched it to the end once.</summary>
        public static bool HasSeen(string file) { return PlayerPrefs.GetInt(SeenKey(file), 0) == 1; }

        void HookEvents()
        {
            player.prepareCompleted -= OnPrepared;
            player.prepareCompleted += OnPrepared;
            player.loopPointReached -= OnLoopPoint;
            player.loopPointReached += OnLoopPoint;
        }

        void OnPrepared(VideoPlayer vp) { prepared = true; }
        void OnLoopPoint(VideoPlayer vp) { ended = true; }

        /// <summary>Opens, prepares and starts a clip. Returns false (and logs why) when it cannot be played.</summary>
        IEnumerator Open(string file, bool loop)
        {
            string path = Resolve(file);
            stopRequested = false;
            error = null;
            prepared = false;
            ended = false;
            LastFailed = false;
            gameObject.SetActive(true);
            UIFactory.SetActive(group, true);
            group.alpha = 1f;
            image.enabled = true;
            status.text = "";
#if UNITY_ANDROID
            bool exists = true;   // StreamingAssets live inside the APK; File.Exists cannot see them
#else
            bool exists = File.Exists(path);
#endif
            if (!exists)
            {
                Debug.LogWarning("[Video] Missing: " + path);
                LastFailed = true;
                HideNow();
                yield break;
            }

            HookEvents();
            player.Stop();
            player.isLooping = loop;
            player.url = LocalUrl(path);
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.SetTargetAudioSource(0, audioSource);
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = rt;
            player.Prepare();

            float wait = 0f;
            const float prepareTimeout = 40f;
            while (!prepared && string.IsNullOrEmpty(error) && wait < prepareTimeout)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!prepared)
            {
                Debug.LogWarning("[Video] Could not prepare " + file + " (" + (error ?? "timeout") + ")");
                LastFailed = true;
                HideNow();
                yield break;
            }
            if (player.width > 0 && player.height > 0) fitter.aspectRatio = (float)player.width / player.height;
            audioSource.volume = Mathf.Clamp01(GameSettings.MasterVolume * 0.95f);
            player.Play();
            Debug.Log("[Video] Playing " + file + " (" + player.width + "x" + player.height + ", " + player.length.ToString("0.0") + "s)");
        }

        /// <summary>A finger that came down on this box in this frame (boards send touches without a mouse).</summary>
        static bool TapOn(RectTransform r)
        {
            for (int i = 0; i < Input.touchCount; i++) { Touch t = Input.GetTouch(i); if (t.phase == TouchPhase.Began && RectTransformUtility.RectangleContainsScreenPoint(r, t.position, null)) return true; }
            return false;
        }

        // phones: a new finger anywhere. Not only "Began": while the city loads a frame can last seconds and that phase is lost
        bool fingerFree;
        bool NewFinger()
        {
            bool down = Input.touchCount > 0; UnityEngine.InputSystem.Touchscreen ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed) down = true;
            if (!down) { fingerFree = true; return false; }
            bool hit = fingerFree; if (introTime > 0.6f) fingerFree = false; return hit;
        }

        static bool TapBegan()
        {
            for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) return true;
            return GInput.Mobile && !Application.isMobilePlatform && Input.GetMouseButtonDown(0);   // -vcTouch on PC
        }

        /// <summary>Plays a clip to its end (skippable with ESC only if it was watched completely before).</summary>
        public IEnumerator Play(string file, bool skippable)
        {
            yield return Open(file, false);
            if (LastFailed) yield break;
            // phones: the touch layer's GEÇ pill sits under the video, so a tap anywhere skips (and the "seen once" rule
            // is relaxed there: the end-of-clip detection that marks a clip as seen was unreliable on Android)
            bool canSkip = skippable && file != "1.mp4" && (HasSeen(file) || GInput.Mobile);
            hint.text = GInput.Mobile ? "DOKUN  ·  GEÇ" : "ESC  ·  GEÇ";
            hint.gameObject.SetActive(canSkip);
            float tapGuard = 0.6f;   // ignore the tap that started the game
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;

            bool finished = false;
            float guard = 0f;
            float maxSeconds = Mathf.Max(30f, (float)player.length + 10f);
            while (guard < maxSeconds)
            {
                guard += Time.unscaledDeltaTime;
                if (stopRequested) break;
                if (canSkip && GInput.GetKeyDown(KeyCode.Escape)) break;
                tapGuard -= Time.unscaledDeltaTime;
                if (canSkip && tapGuard <= 0f && TapBegan()) break;
                if (ended || (!player.isPlaying && player.frame > 0 && player.frame >= (long)player.frameCount - 2)) { finished = true; break; }
                yield return null;
            }
            if (finished) { PlayerPrefs.SetInt(SeenKey(file), 1); PlayerPrefs.Save(); }
            player.Stop();
            HideNow();
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>
        /// Starts a looping clip behind the loading screen and returns as soon as it is playing.
        /// Call StopBackground() when loading is done.
        /// </summary>
        public IEnumerator StartBackground(string file)
        {
            yield return Open(file, true);
            if (LastFailed) yield break;
            hint.gameObject.SetActive(false);
            backgroundActive = true;
        }

        // ---- the intro (Taha's own video) in front of the loading: it runs to its end even when the world is ready sooner.
        // ATLA (click, tap, ESC, SPACE, ENTER, gamepad A / Start) leaves at once when the world is ready, otherwise as soon as it is.
        public const string IntroFile = "intro.mp4";
        static readonly Color SkipIdle = new Color(0.20f, 0.20f, 0.23f, 0.88f), SkipOver = new Color(0.93f, 0.18f, 0.55f, 0.95f);
        Image skipBox; Text skipText; bool intro, skipAsked, worldReady; float introTime; string after;

        /// <summary>Starts the intro; the old clip follows when the world needs longer than the intro.</summary>
        public IEnumerator StartIntro(string then)
        {
            yield return Open(IntroFile, false);
            if (LastFailed) { yield return StartBackground(then); yield break; }
            audioSource.ignoreListenerPause = true;
            hint.gameObject.SetActive(false);
            fingerFree = false; after = then; skipAsked = worldReady = false; introTime = 0f; intro = backgroundActive = true;
            skipText.text = "ATLA"; skipBox.rectTransform.sizeDelta = new Vector2(170f, 56f); skipBox.gameObject.SetActive(true);
        }

        /// <summary>The world is ready: waits for the end of the intro or for ATLA. Time and the sounds of the city stand still meanwhile.</summary>
        public IEnumerator FinishIntro(bool freeze)
        {
            if (!intro) yield break;
            worldReady = true; float scale = Time.timeScale; AudioListener.pause = true;
            while (intro && !skipAsked && !IntroOver) { if (freeze) Time.timeScale = 0f; yield return null; }
            Debug.Log("[Video] intro " + (skipAsked ? "skipped" : "finished") + " at " + introTime.ToString("0.0"));
            EndIntro();
            if (freeze) Time.timeScale = scale > 0.01f ? scale : 1f;
            AudioListener.pause = false;
        }

        bool IntroOver { get { return ended || introTime > (float)player.length + 6f || GInput.Mobile && introTime > 75f || (!player.isPlaying && player.frame > 0 && player.frame >= (long)player.frameCount - 2); } }
        void EndIntro() { intro = false; if (skipBox != null) skipBox.gameObject.SetActive(false); if (player != null) player.Pause(); }

        void Update()
        {
            if (!intro) return;
            introTime += Mathf.Min(Time.unscaledDeltaTime, 1f);
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(skipBox.rectTransform, Input.mousePosition, null);
            skipBox.color = over ? SkipOver : SkipIdle;
            UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
            if (!skipAsked && introTime > 0.6f && ((over && Input.GetMouseButtonDown(0)) || TapOn(skipBox.rectTransform) || GInput.Mobile && NewFinger() || GInput.GetKeyDown(KeyCode.Escape) || GInput.GetKeyDown(KeyCode.Space) || GInput.GetKeyDown(KeyCode.Return)
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) || (QaSkip > 0f && introTime > QaSkip)))
            {
                skipAsked = true; Debug.Log("[Video] ATLA, hazir=" + worldReady);
                if (GInput.Mobile && !worldReady) { ShowProgress(); return; }
                skipText.text = "Oyun yüklenince atlanacak"; skipBox.rectTransform.sizeDelta = new Vector2(380f, 56f);
            }
            if (QaShot != null && introTime > qaNext) { ScreenCapture.CaptureScreenshot(QaShot + "/intro_" + Mathf.RoundToInt(introTime) + ".png"); qaNext += 12f; }
            // the video is over but the city is not ready: the old loading clip goes on
            if (IntroOver && !worldReady && GInput.Mobile) { ShowProgress(); return; }
            if (IntroOver && !worldReady) { EndIntro(); StartCoroutine(StartBackground(after)); }
        }
        /// <summary>Phones: the video goes at once and the bar with the percent is seen until the city is ready (one 7.5.0 player saw only ATLA and thought it hung).</summary>
        void ShowProgress()
        {
            EndIntro(); backgroundActive = false; Cursor.visible = true;
            if (GameManager.I != null && GameManager.I.UI != null && GameManager.I.UI.Loading != null) GameManager.I.UI.Loading.ShowBar();
            if (player != null) player.Stop(); HideNow();
        }
        public static float QaSkip = 0f; public static string QaShot = null; float qaNext = 3f;   // QA: -vcIntroAtla=seconds, -vcIntroShot=folder

        public void StopBackground()
        {
            intro = false; if (skipBox != null) skipBox.gameObject.SetActive(false);
            if (!backgroundActive) return;
            backgroundActive = false;
            if (player != null) player.Stop();
            HideNow();
        }

        /// <summary>Local paths with spaces or non-ASCII characters must become file:// URIs for the player.</summary>
        public static string LocalUrl(string path)
        {
#if UNITY_ANDROID
            return path;   // already a jar:file:// URL
#else
            try
            {
                return new System.Uri(Path.GetFullPath(path)).AbsoluteUri;
            }
            catch
            {
                return path;
            }
#endif
        }

        public void StopImmediate()
        {
            stopRequested = true;
            if (player != null) player.Stop();
            HideNow();
        }

        void HideNow()
        {
            if (group != null) UIFactory.SetActive(group, false);
            if (image != null) image.enabled = false;
            if (gameObject != null) gameObject.SetActive(false);
        }
    }
}
