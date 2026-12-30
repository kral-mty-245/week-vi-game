using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>Death / arrest screen: red wash over the world, the reason, automatic respawn at the hospital (or police station).</summary>
    public class DeathUI : MonoBehaviour
    {
        private CanvasGroup group;
        private Text title;
        private Text sub;
        private Text costText;
        private Button respawnButton;
        private bool visible;
        private float t;

        public bool Visible { get { return visible; } }

        public void Build(Transform canvas)
        {
            // minimal: the world stays visible under a red wash, one big word and the reason underneath
            RectTransform root = UIFactory.Full(canvas, "DeathScreen");
            group = root.gameObject.AddComponent<CanvasGroup>();

            Image dim = UIFactory.Img(root, "Wash", UIFactory.White, new Color(0.55f, 0.02f, 0.04f, 0.42f));
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = Vector2.zero;
            dim.rectTransform.offsetMax = Vector2.zero;

            Image band = UIFactory.Img(root, "Band", UIFactory.White, new Color(0f, 0f, 0f, 0.35f));
            band.rectTransform.anchorMin = new Vector2(0, 0.5f);
            band.rectTransform.anchorMax = new Vector2(1, 0.5f);
            band.rectTransform.offsetMin = new Vector2(0, -40);
            band.rectTransform.offsetMax = new Vector2(0, 120);
            band.raycastTarget = false;

            title = UIFactory.Label(root, "Title", "ÖLDÜN", 120, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            title.rectTransform.anchorMin = new Vector2(0, 0.5f);
            title.rectTransform.anchorMax = new Vector2(1, 0.5f);
            title.rectTransform.offsetMin = new Vector2(0, -10);
            title.rectTransform.offsetMax = new Vector2(0, 130);
            Shadow sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(4f, -4f);

            sub = UIFactory.Label(root, "Sub", "", 26, new Color(1, 1, 1, 0.9f), TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = new Vector2(0, 0.5f);
            sub.rectTransform.anchorMax = new Vector2(1, 0.5f);
            sub.rectTransform.offsetMin = new Vector2(0, -40);
            sub.rectTransform.offsetMax = new Vector2(0, 0);

            costText = UIFactory.Label(root, "Cost", "", 18, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleCenter);
            costText.rectTransform.anchorMin = new Vector2(0, 0f);
            costText.rectTransform.anchorMax = new Vector2(1, 0f);
            costText.rectTransform.offsetMin = new Vector2(0, 40);
            costText.rectTransform.offsetMax = new Vector2(0, 70);

            // touch players can tap anywhere to skip the wait
            respawnButton = root.gameObject.AddComponent<Button>();
            respawnButton.onClick.AddListener(() => { if (t > 1.2f) OnRespawn(); });

            UIFactory.SetActive(group, false);
        }

        void OnRespawn()
        {
            if (GameManager.I == null) return;
            Hide();
            GameManager.I.Respawn();
        }

        private bool busted;

        public void Show() { Show(false); }

        /// <summary>WASTED (red, hospital) or BUSTED (blue, police station).</summary>
        public void Show(bool arrest)
        {
            busted = arrest;
            if (title != null) title.text = arrest ? "YAKALANDIN" : "ÖLDÜN";
            if (sub != null) sub.text = GameManager.I != null ? GameManager.I.DeathReason : "";
            visible = true;
            t = 0f;
            gameObject.SetActive(true);
            UIFactory.SetActive(group, true);
            group.alpha = 0f;
            group.interactable = true;
            group.blocksRaycasts = true;
            int lost = GameManager.I != null ? Mathf.RoundToInt(GameManager.I.Money * 0.1f) : 0;
            if (costText != null) costText.text = (busted ? "Kefalet  -" : "Hastane  -") + UIFactory.Money(lost);
            if (!arrest && AudioManager.I != null) AudioManager.I.Died();
            StartCoroutine(FadeIn());
        }

        IEnumerator FadeIn()
        {
            float a = 0f;
            while (a < 1f)
            {
                a += Time.unscaledDeltaTime * 1.8f;
                group.alpha = Mathf.Clamp01(a);
                yield return null;
            }
        }

        public void Hide()
        {
            visible = false;
            StopAllCoroutines();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!visible) return;
            t += Time.unscaledDeltaTime;
            if (title != null)
            {
                float sc = 1.25f - 0.25f * Mathf.Clamp01(t * 2.5f);   // the word lands, then stays still
                title.rectTransform.localScale = new Vector3(sc, sc, 1f);
            }
            if (t > 5f) { OnRespawn(); return; }
            if (t > 1.2f && (GInput.GetKeyDown(KeyCode.Space) || GInput.GetKeyDown(KeyCode.Return)))
            {
                OnRespawn();
            }
        }
    }
}
