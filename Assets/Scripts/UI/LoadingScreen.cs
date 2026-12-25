using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public class LoadingScreen : MonoBehaviour
    {
        private CanvasGroup group;
        private Image backdrop;
        private Image bottomGradient;
        private Image fill;
        private Image spinner;
        private RawImage art;
        private Text title;
        private Text sub;
        private Text percent;
        private RectTransform fillRect;
        private bool visible;
        private float progress;
        private bool simpleMode;
        private bool bare;

        /// <summary>Only the video is on screen: no title, no bar, no percent.</summary>
        public void SetBare(bool on) { bare = on; if (visible && group != null) group.alpha = on ? 0f : 1f; }

        /// <summary>The video was skipped while the city still loads: cover art, bar and percent.</summary>
        public void ShowBar()
        {
            if (!visible) return;
            bare = false; simpleMode = true; group.alpha = 1f; backdrop.color = new Color(0.005f, 0.008f, 0.015f, 0.94f); spinner.gameObject.SetActive(true); if (art != null) art.gameObject.SetActive(true);
        }

        // when loading breaks off, the reason must be on the screen: a picture of it is all a player can send
        string error, label; float movedAt; bool listening;
        void OnLog(string text, string stack, LogType type) { if (type == LogType.Exception && error == null) { string[] at = (stack ?? "").Split('\n'); error = text + (at.Length > 0 ? "\n" + at[0] : ""); } }
        void Listen(bool on) { if (on == listening) return; listening = on; if (on) { error = null; Application.logMessageReceived += OnLog; } else Application.logMessageReceived -= OnLog; }
        void OnDisable() { Listen(false); }

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "LoadingScreen");
            group = root.gameObject.AddComponent<CanvasGroup>();
            backdrop = root.gameObject.AddComponent<Image>();
            backdrop.color = new Color(0.01f, 0.015f, 0.025f, 0.92f);
            // the WeeK VII cover art drifts slowly behind the bar (Ken Burns zoom with a light 3D tilt)
            Texture2D artTex = Resources.Load<Texture2D>("loading_art");
            if (artTex != null)
            {
                GameObject ag = new GameObject("Art", typeof(RectTransform));
                ag.transform.SetParent(root, false);
                art = ag.AddComponent<RawImage>();
                art.texture = artTex;
                art.color = new Color(1f, 1f, 1f, 0.55f);
                art.raycastTarget = false;
                AspectRatioFitter fit = ag.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)artTex.width / Mathf.Max(1, artTex.height);
            }
            bottomGradient = UIFactory.Img(root, "Gradient", UIFactory.Gradient(new Color(0.01f, 0.02f, 0.04f, 0.98f), new Color(0.01f, 0.02f, 0.04f, 0f)), Color.white);
            SetAnchors(bottomGradient.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f));

            title = UIFactory.Label(root, "Title", "WeeK VII", 64, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(70, -150), new Vector2(0, -60));
            sub = UIFactory.Label(root, "Sub", "YÜKLENİYOR", 23, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(72, -198), new Vector2(0, -160));

            spinner = UIFactory.Img(root, "Spinner", UIFactory.Circle, new Color(0.1f, 0.85f, 1f, 0.9f));
            SetRect(spinner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-28, -28), new Vector2(28, 28));

            percent = UIFactory.Label(root, "Percent", "0%", 22, UITheme.White, TextAnchor.MiddleRight, UITheme.Display);
            SetRect(percent.rectTransform, new Vector2(0.7f, 0f), new Vector2(0.95f, 0f), new Vector2(0, 100), new Vector2(0, 130));

            Image barBg = UIFactory.Img(root, "BarBg", UIFactory.Rounded, new Color(1, 1, 1, 0.12f));
            barBg.type = Image.Type.Sliced;
            SetRect(barBg.rectTransform, new Vector2(0.18f, 0.12f), new Vector2(0.82f, 0.12f), new Vector2(0, -5), new Vector2(0, 5));
            Image barFill = UIFactory.Img(barBg.rectTransform, "Fill", UIFactory.Rounded, UITheme.Cyan);
            barFill.type = Image.Type.Sliced;
            fillRect = barFill.rectTransform;
            fillRect.anchorMin = new Vector2(0, 0);
            fillRect.anchorMax = new Vector2(0, 1);
            fillRect.pivot = new Vector2(0, 0.5f);
            fillRect.offsetMin = new Vector2(0, 0);
            fillRect.offsetMax = new Vector2(0, 0);
            group.alpha = 0;
            group.interactable = false;
            group.blocksRaycasts = false;
            root.gameObject.SetActive(false);
        }

        public void Show(string titleText, string subtitle, bool overVideo = false)
        {
            visible = true;
            simpleMode = !overVideo;
            gameObject.SetActive(true);
            group.gameObject.SetActive(true);
            bare = false;
            group.alpha = 1;
            group.interactable = false;
            group.blocksRaycasts = false;
            Listen(true); error = null;
            title.text = titleText;
            sub.text = subtitle;
            progress = 0f;
            backdrop.color = overVideo ? new Color(0.005f, 0.008f, 0.015f, 0.12f) : new Color(0.005f, 0.008f, 0.015f, 0.94f);
            spinner.gameObject.SetActive(overVideo);
            if (art != null) art.gameObject.SetActive(!overVideo);
            percent.text = "0%";
            SetProgress(0f, subtitle);
        }

        public void SetProgress(float p, string subtitle = null)
        {
            progress = Mathf.Clamp01(p); movedAt = Time.realtimeSinceStartup;
            if (fillRect != null)
            {
                fillRect.anchorMax = new Vector2(progress, 1);
                fillRect.offsetMax = Vector2.zero;
            }
            if (percent != null) percent.text = Mathf.RoundToInt(progress * 100f) + "%";
            if (!string.IsNullOrEmpty(subtitle) && sub != null) { sub.text = subtitle; label = subtitle; }
        }

        public void Hide()
        {
            if (!visible) return;
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            visible = false;
            float t = bare ? 1f : 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = 1f - t / 0.35f;
                yield return null;
            }
            group.alpha = 0;
            gameObject.SetActive(false);
        }

        public void HideImmediate()
        {
            visible = false;
            group.alpha = 0;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!visible) return;
            if (art != null && art.gameObject.activeSelf)
            {
                float s = Time.unscaledTime;
                art.rectTransform.localScale = Vector3.one * (1.06f + Mathf.Sin(s * 0.11f) * 0.04f);
                art.rectTransform.localRotation = Quaternion.Euler(Mathf.Sin(s * 0.23f) * 2.5f, Mathf.Sin(s * 0.17f) * 3.5f, 0f);
            }
            float still = Time.realtimeSinceStartup - movedAt;
            if (still > 15f && sub != null && GInput.Mobile)
            {
                if (error != null) { if (bare) { GameManager g = GameManager.I; if (g != null && g.UI != null && g.UI.Video != null) g.UI.Video.StopBackground(); ShowBar(); } sub.text = "Yükleme durdu. Bu ekranın fotoğrafını çekip bize gönder:\n" + label + " · " + error; }
                else sub.text = label + "  (" + Mathf.RoundToInt(still) + " sn)";
            }
            if (spinner != null && spinner.gameObject.activeSelf)
                spinner.rectTransform.Rotate(0, 0, -220f * Time.unscaledDeltaTime);
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }

        static void SetAnchors(RectTransform rt, Vector2 amin, Vector2 amax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
