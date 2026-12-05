using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>Letterboxed dialogue, subtitles, fades and title cards used by cinematic sequences.</summary>
    public class CutsceneUI : MonoBehaviour
    {
        public event Action OnIntroFinished;

        public bool SkipRequested { get; private set; }

        private CanvasGroup group;
        private Image topBar;
        private Image bottomBar;
        private Image fade;
        private Image flash;
        private GameObject dialogue;
        private Text speaker;
        private Text body;
        private Text hint;
        private Text subtitle;
        private Text titleMain;
        private Text titleSub;
        private GameObject titleCard;
        private float targetBar = 120f;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Cutscene");
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            topBar = UIFactory.Img(root, "TopBar", UIFactory.White, Color.black);
            topBar.rectTransform.anchorMin = new Vector2(0, 1); topBar.rectTransform.anchorMax = new Vector2(1, 1);
            topBar.rectTransform.pivot = new Vector2(0.5f, 1);
            topBar.rectTransform.sizeDelta = new Vector2(0, 0);

            bottomBar = UIFactory.Img(root, "BottomBar", UIFactory.White, Color.black);
            bottomBar.rectTransform.anchorMin = new Vector2(0, 0); bottomBar.rectTransform.anchorMax = new Vector2(1, 0);
            bottomBar.rectTransform.pivot = new Vector2(0.5f, 0);
            bottomBar.rectTransform.sizeDelta = new Vector2(0, 0);

            RectTransform dlg = UIFactory.Panel(root, "Dialogue", new Color(0.02f, 0.03f, 0.05f, 0.88f), 14f);
            dlg.anchorMin = new Vector2(0.08f, 0); dlg.anchorMax = new Vector2(0.92f, 0);
            dlg.pivot = new Vector2(0.5f, 0);
            dlg.anchoredPosition = new Vector2(0, 150);
            dlg.sizeDelta = new Vector2(0, 180);
            dialogue = dlg.gameObject;
            speaker = UIFactory.Label(dlg, "Speaker", "", 22, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(speaker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -52), new Vector2(-28, -16));
            body = UIFactory.Label(dlg, "Body", "", 24, UITheme.White, TextAnchor.UpperLeft);
            SetRect(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(28, 22), new Vector2(-28, -58));
            body.lineSpacing = 1.12f;
            hint = UIFactory.Label(root, "SkipHint", "ESC  ·  SİNEMATİĞİ GEÇ", 14, new Color(1, 1, 1, 0.45f), TextAnchor.LowerRight, UITheme.Display);
            SetRect(hint.rectTransform, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(0, 96), new Vector2(-48, 130));

            subtitle = UIFactory.Label(root, "Subtitle", "", 22, UITheme.White, TextAnchor.LowerCenter);
            SetRect(subtitle.rectTransform, new Vector2(0.12f, 0), new Vector2(0.88f, 0), new Vector2(0, 158), new Vector2(0, 210));
            subtitle.gameObject.SetActive(false);

            RectTransform card = UIFactory.Rect(root, "TitleCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-700, -160), new Vector2(700, 160));
            titleCard = card.gameObject;
            titleMain = UIFactory.Label(card, "Main", "", 86, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(titleMain.rectTransform, new Vector2(0, 0.4f), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, 0));
            titleSub = UIFactory.Label(card, "Sub", "", 20, UITheme.Cyan, TextAnchor.UpperCenter, UITheme.Display);
            SetRect(titleSub.rectTransform, new Vector2(0, 0), new Vector2(1, 0.4f), new Vector2(0, 0), new Vector2(0, 0));
            titleCard.SetActive(false);

            fade = UIFactory.Img(root, "Fade", UIFactory.White, new Color(0, 0, 0, 0));
            fade.rectTransform.anchorMin = Vector2.zero; fade.rectTransform.anchorMax = Vector2.one;
            fade.rectTransform.offsetMin = Vector2.zero; fade.rectTransform.offsetMax = Vector2.zero;

            flash = UIFactory.Img(root, "Flash", UIFactory.White, new Color(1, 1, 1, 0));
            flash.rectTransform.anchorMin = Vector2.zero; flash.rectTransform.anchorMax = Vector2.one;
            flash.rectTransform.offsetMin = Vector2.zero; flash.rectTransform.offsetMax = Vector2.zero;

            dialogue.SetActive(false);
            hint.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            group.gameObject.SetActive(true);
            group.alpha = 1f;
            SkipRequested = false;
        }

        public void Hide()
        {
            group.alpha = 0f;
            gameObject.SetActive(false);
        }

        public void SetLetterbox(bool on, bool instant = false)
        {
            targetBar = on ? 120f : 0f;
            if (instant)
            {
                topBar.rectTransform.sizeDelta = new Vector2(0, targetBar);
                bottomBar.rectTransform.sizeDelta = new Vector2(0, targetBar);
            }
        }

        public void RequestSkip()
        {
            SkipRequested = true;
        }

        public IEnumerator FadeTo(float alpha, float duration)
        {
            float start = fade.color.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                fade.color = new Color(0, 0, 0, Mathf.Lerp(start, alpha, t / duration));
                yield return null;
            }
            fade.color = new Color(0, 0, 0, alpha);
        }

        public IEnumerator Flash(float duration = 0.35f)
        {
            flash.color = new Color(1, 1, 1, 0.85f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                flash.color = new Color(1, 1, 1, Mathf.Lerp(0.85f, 0f, t / duration));
                yield return null;
            }
        }

        public IEnumerator TitleCard(string main, string sub, float hold)
        {
            titleMain.text = main;
            titleSub.text = sub;
            titleCard.SetActive(true);
            float t = 0f;
            while (t < 0.5f) { t += Time.deltaTime; titleMain.color = new Color(1, 1, 1, t / 0.5f); titleSub.color = new Color(0, 0.9f, 1, t / 0.5f); yield return null; }
            yield return new WaitForSeconds(hold);
            t = 0f;
            while (t < 0.4f) { t += Time.deltaTime; titleMain.color = new Color(1, 1, 1, 1f - t / 0.4f); titleSub.color = new Color(0, 0.9f, 1, 1f - t / 0.4f); yield return null; }
            titleCard.SetActive(false);
        }

        public IEnumerator Say(string who, string text, Color color, float hold = 2.4f)
        {
            dialogue.SetActive(true);
            speaker.text = who.ToUpperInvariant();
            speaker.color = color;
            body.text = "";
            hint.gameObject.SetActive(true);
            int chars = 0;
            float acc = 0f;
            float speed = 58f;
            while (chars < text.Length)
            {
                if (SkipRequested) { body.text = text; break; }
                acc += Time.deltaTime * speed;
                int target = Mathf.Min(text.Length, Mathf.FloorToInt(acc));
                if (target > chars) { chars = target; body.text = text.Substring(0, chars); }
                yield return null;
            }
            body.text = text;
            float wait = 0f;
            while (wait < hold)
            {
                if (SkipRequested) break;
                wait += Time.deltaTime;
                yield return null;
            }
            dialogue.SetActive(false);
        }

        public void SetSubtitle(string text)
        {
            subtitle.gameObject.SetActive(!string.IsNullOrEmpty(text));
            subtitle.text = text ?? "";
        }

        public void HideDialogue()
        {
            dialogue.SetActive(false);
            subtitle.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
        }

        public void FinishIntro()
        {
            if (OnIntroFinished != null) OnIntroFinished();
        }

        void Update()
        {
            if (topBar == null) return;
            float h = topBar.rectTransform.sizeDelta.y;
            if (Mathf.Abs(h - targetBar) > 0.1f)
            {
                float nh = Mathf.MoveTowards(h, targetBar, Time.unscaledDeltaTime * 520f);
                topBar.rectTransform.sizeDelta = new Vector2(0, nh);
                bottomBar.rectTransform.sizeDelta = new Vector2(0, nh);
            }
            if (subtitle != null && subtitle.gameObject.activeSelf && GameManager.I != null)
                subtitle.color = new Color(1, 1, 1, 0.92f);
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
