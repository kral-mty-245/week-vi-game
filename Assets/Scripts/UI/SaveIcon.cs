using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: a small turning ring in the corner while the game saves by itself.</summary>
    public class SaveIcon : MonoBehaviour
    {
        static SaveIcon I; CanvasGroup g; RectTransform ring; float until;

        public static void Show()
        {
            if (I == null)
            {
                Canvas c = UIFactory.CreateCanvas("SaveIcon", 380); DontDestroyOnLoad(c.gameObject); I = c.gameObject.AddComponent<SaveIcon>();
                I.g = c.gameObject.AddComponent<CanvasGroup>(); I.g.blocksRaycasts = false; I.g.interactable = false; I.g.alpha = 0f;
                RectTransform box = UIFactory.Place(c.transform, "Box", new Vector2(1f, 0f), new Vector2(-34f, 34f), new Vector2(210f, 46f));
                I.ring = UIFactory.Place(box, "Ring", new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(34f, 34f)); I.ring.pivot = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < 8; i++) { Image d = UIFactory.Img(I.ring, "D" + i, UIFactory.Circle, new Color(1f, 0.8f, 0.25f, 0.15f + i * 0.12f)); RectTransform r = d.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(7f, 7f); float a = -i * Mathf.PI / 4f; r.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f; }
                Text t = UIFactory.Label(box, "T", "Kaydediliyor", 20, Color.white, TextAnchor.MiddleLeft); t.rectTransform.offsetMin = new Vector2(50f, 0f);
            }
            I.until = Time.unscaledTime + 1.6f;
        }

        void Update()
        {
            float want = Time.unscaledTime < until ? 0.9f : 0f; g.alpha = Mathf.MoveTowards(g.alpha, want, Time.unscaledDeltaTime * 4f);
            if (g.alpha > 0f) ring.Rotate(0f, 0f, -300f * Time.unscaledDeltaTime);
        }
    }
}
