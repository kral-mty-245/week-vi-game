using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: an invitation on the screen, over everything, with KABUL ET and REDDET. Works while playing (keys F1 / F3), in the menus and by touch.</summary>
    public class InviteCard : MonoBehaviour
    {
        class Ask { public string key, title, text; public Action yes, no; public float till, all; }
        static InviteCard I; readonly List<Ask> asks = new List<Ask>(); RectTransform card; Text title, text, more; Image bar; Button yesB, noB; Ask shown; CanvasGroup group; float slide;
        public static bool Open { get { return I != null && I.asks.Count > 0; } }

        /// <summary>key: a newer invitation of the same kind from the same person takes the place of the old one.</summary>
        public static void Show(string key, string title, string text, Action yes, Action no, float seconds = 30f)
        {
            if (I == null) { GameObject g = new GameObject("InviteCard"); DontDestroyOnLoad(g); I = g.AddComponent<InviteCard>(); I.Build(); }
            I.asks.RemoveAll(a => a.key == key); I.asks.Add(new Ask { key = key, title = title, text = text, yes = yes, no = no, till = Time.unscaledTime + seconds, all = seconds }); I.gameObject.SetActive(true); I.shown = null;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.7f); Debug.Log("[Davet] kart: " + title);
        }
        public static void Drop(string key) { if (I != null) I.asks.RemoveAll(a => a.key == key); }

        void Build()
        {
            Canvas c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 960; CanvasScaler s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920f, 1080f); s.matchWidthOrHeight = 0.5f; gameObject.AddComponent<GraphicRaycaster>();
            card = UIFactory.Rect(transform, "Kart", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-330f, -236f), new Vector2(330f, -24f)); group = card.gameObject.AddComponent<CanvasGroup>(); Tabela.Board(card, "Zemin", Tabela.Navy);
            title = Tabela.Txt(card, "", 30, Tabela.YellowC, TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(title), 26f, 148f, 26f, 14f); text = UIFactory.Label(card, "Yazi", "", 24, Color.white, TextAnchor.MiddleLeft); Tabela.Fit(text.rectTransform, 28f, 100f, 26f, 66f); more = UIFactory.Label(card, "Daha", "", 18, Tabela.Soft, TextAnchor.UpperRight); Tabela.Fit(more.rectTransform, 400f, 160f, 22f, 12f);
            yesB = Tabela.Btn(UIFactory.Rect(card, "Evet", Vector2.zero, new Vector2(0.5f, 0f), new Vector2(24f, 26f), new Vector2(-8f, 92f)), "B", -1, GInput.Mobile ? "KABUL ET" : "KABUL ET  (F1)", Tabela.Tone.Green, () => Answer(true), 26); noB = Tabela.Btn(UIFactory.Rect(card, "Hayir", new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(8f, 26f), new Vector2(-24f, 92f)), "B", -1, GInput.Mobile ? "REDDET" : "REDDET  (F3)", Tabela.Tone.Red, () => Answer(false), 26);
            bar = UIFactory.Img(card, "Sure", UIFactory.White, Tabela.YellowC); bar.raycastTarget = false; bar.rectTransform.anchorMin = Vector2.zero; bar.rectTransform.anchorMax = new Vector2(1f, 0f); bar.rectTransform.offsetMin = new Vector2(14f, 10f); bar.rectTransform.offsetMax = new Vector2(-14f, 15f);
        }

        void Answer(bool yes) { if (asks.Count == 0) return; Ask a = asks[asks.Count - 1]; asks.Remove(a); shown = null; Debug.Log("[Davet] " + (yes ? "kabul" : "ret") + ": " + a.key); try { if (yes) { if (a.yes != null) a.yes(); } else if (a.no != null) a.no(); } catch (Exception e) { Debug.LogException(e); } }

        void Update()
        {
            asks.RemoveAll(a => Time.unscaledTime > a.till); if (asks.Count == 0) { slide = 0f; gameObject.SetActive(false); return; } Ask n = asks[asks.Count - 1];
            if (n != shown) { shown = n; title.text = n.title; text.text = n.text; slide = 0f; } more.text = asks.Count > 1 ? "+" + (asks.Count - 1) + " davet daha" : "";
            slide = Mathf.MoveTowards(slide, 1f, Time.unscaledDeltaTime * 5f); float k = 1f - (1f - slide) * (1f - slide); group.alpha = k; card.anchoredPosition = new Vector2(0f, Mathf.Lerp(120f, -130f, k)); bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((n.till - Time.unscaledTime) / n.all), 0f);
            if (TouchKeyboard.IsOpen) return; if (Input.GetKeyDown(KeyCode.F1)) Answer(true); else if (Input.GetKeyDown(KeyCode.F3)) Answer(false);
        }
    }
}
