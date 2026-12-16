using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// A compass strip across the top of the screen: K / D / G / B (Turkish N/E/S/W) and ticks slide with the camera,
    /// the waypoint shows as a purple pin with its distance, the mission marker as a pink one. Hidden in menus.
    /// </summary>
    public class CompassBar : MonoBehaviour
    {
        public static CompassBar I;
        const float Width = 620f, Fov = 150f;   // degrees shown across the strip
        RectTransform strip, pinWay, pinMission;
        Text wayDist;
        readonly List<RectTransform> marks = new List<RectTransform>();
        readonly List<float> markYaw = new List<float>();
        CanvasGroup group;

        public static void Ensure()
        {
            if (I != null) return;
            GameObject go = new GameObject("CompassBar");
            DontDestroyOnLoad(go);
            I = go.AddComponent<CompassBar>();
        }

        void Awake()
        {
            Canvas c = gameObject.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 4;
            CanvasScaler sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1600, 900);
            sc.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;

            strip = new GameObject("Strip", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(transform, false);
            strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 1f);
            strip.pivot = new Vector2(0.5f, 1f);
            strip.anchoredPosition = new Vector2(0, -18);
            strip.sizeDelta = new Vector2(Width, 44);
            strip.gameObject.AddComponent<RectMask2D>();
            Image line = UIFactory.Img(strip, "Line", UIFactory.White, new Color(1f, 1f, 1f, 0.75f));
            RectTransform lr = line.rectTransform; lr.anchorMin = new Vector2(0, 1); lr.anchorMax = new Vector2(1, 1); lr.pivot = new Vector2(0.5f, 1); lr.sizeDelta = new Vector2(0, 2); lr.anchoredPosition = new Vector2(0, -6);
            Image center = UIFactory.Img(strip, "Center", UIFactory.White, Color.white);
            RectTransform cr = center.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 1); cr.pivot = new Vector2(0.5f, 1); cr.sizeDelta = new Vector2(3, 14); cr.anchoredPosition = new Vector2(0, 0);

            string[] names = { "K", "KD", "D", "GD", "G", "GB", "B", "KB" };
            for (int i = 0; i < 8; i++) Mark(names[i], i * 45f, i % 2 == 0 ? 20 : 13);
            for (int i = 0; i < 24; i++) if (i % 3 != 0) Mark("|", i * 15f, 10);

            pinWay = Pin(new Color(0.72f, 0.35f, 1f), out wayDist);
            Text dummy; pinMission = Pin(new Color(1f, 0.25f, 0.55f), out dummy);
            dummy.gameObject.SetActive(false);
        }

        void Mark(string text, float yaw, int size)
        {
            Text t = UIFactory.Label(strip, "M" + text, text, size, Color.white, TextAnchor.UpperCenter, UITheme.Display);
            t.raycastTarget = false;
            RectTransform r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(40, 26);
            marks.Add(r); markYaw.Add(yaw);
        }

        RectTransform Pin(Color c, out Text label)
        {
            Image i = UIFactory.Img(strip, "Pin", UIFactory.Circle, c);
            i.raycastTarget = false;
            RectTransform r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 1); r.sizeDelta = new Vector2(14, 14);
            label = UIFactory.Label(transform, "PinDist", "", 15, Color.white, TextAnchor.UpperCenter, UITheme.Display);
            label.raycastTarget = false;
            RectTransform lr = label.rectTransform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1); lr.pivot = new Vector2(0.5f, 1); lr.sizeDelta = new Vector2(120, 20);
            return r;
        }

        static float Rel(float yaw, float cam) { return Mathf.DeltaAngle(cam, yaw); }

        void LateUpdate()
        {
            GameManager g = GameManager.I;
            bool show = g != null && g.Player != null && g.Phase == GamePhase.Playing && !g.IsModalOpen && Camera.main != null;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (!show) return;
            float cam = Camera.main.transform.eulerAngles.y;
            for (int i = 0; i < marks.Count; i++)
            {
                float d = Rel(markYaw[i], cam);
                bool vis = Mathf.Abs(d) < Fov * 0.5f;
                marks[i].gameObject.SetActive(vis);
                if (vis) marks[i].anchoredPosition = new Vector2(d / Fov * Width, -12);
            }
            Vector3 pp = g.Player.transform.position;
            PlacePin(pinWay, Waypoint.Has, Waypoint.Target, pp, cam, wayDist);
            MissionSystem ms = g.Missions;
            Vector3 mt = ms != null && ms.HasObjectiveMarker ? ms.ObjectiveMarker : ms != null && ms.HasStartMarker ? ms.StartMarker : Vector3.zero;
            Vector3 st;
            if (StoryMode.On) PlacePin(pinMission, StoryMode.MarkerPos(out st), st, pp, cam, null);
            else PlacePin(pinMission, ms != null && (ms.HasObjectiveMarker || ms.HasStartMarker) && !OrtakoyMap.PlayerInside, mt, pp, cam, null);
        }

        void PlacePin(RectTransform pin, bool on, Vector3 target, Vector3 pp, float cam, Text label)
        {
            pin.gameObject.SetActive(on);
            if (label != null) label.gameObject.SetActive(on);
            if (!on) return;
            Vector3 d = target - pp; d.y = 0f;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float rel = Mathf.Clamp(Rel(yaw, cam), -Fov * 0.5f + 4f, Fov * 0.5f - 4f);
            pin.anchoredPosition = new Vector2(rel / Fov * Width, -2);
            if (label != null)
            {
                float m = d.magnitude;
                label.text = m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m) + " m";
                label.rectTransform.anchoredPosition = new Vector2(rel / Fov * Width, -64);
            }
        }
    }
}
