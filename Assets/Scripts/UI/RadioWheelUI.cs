using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The radio station wheel. Hold Q in a vehicle (Y on a gamepad), move the mouse / right stick towards a station and
    /// release to tune in. On touch the RADYO button opens it and a tap on a station picks it.
    /// Slot 0 is "radio off", slots 1..7 are the stations.
    /// </summary>
    public class RadioWheelUI : MonoBehaviour
    {
        private GameObject panel;
        private readonly Image[] slotBg = new Image[AudioManager.StationCount + 1];
        private readonly Text[] slotText = new Text[AudioManager.StationCount + 1];
        private RectTransform dot;
        private Text title;
        private Text sub;
        private bool open;
        private bool touchMode;
        private Vector2 cursor;
        private int selected;
        private const int Slots = AudioManager.StationCount + 1;
        private int shown = Slots;   // slots in use right now
        private System.Collections.Generic.List<int> stations = new System.Collections.Generic.List<int>();   // the station of slot 1, 2, ...

        public bool IsOpen { get { return open; } }

        /// <summary>QA only: open the wheel without a key press.</summary>
        public void QaOpen() { if (!open) Open(); }
        public static bool QaHold;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "RadioWheel");
            panel = root.gameObject;
            Image dim = root.gameObject.AddComponent<Image>();
            dim.sprite = UIFactory.White;
            dim.color = new Color(0f, 0f, 0f, 0.42f);
            dim.raycastTarget = false;

            title = UIFactory.Label(root, "Title", "RADYO", 54, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(520, 70);
            title.rectTransform.anchoredPosition = new Vector2(0, 22);
            sub = UIFactory.Label(root, "Sub", "", 22, UITheme.Muted, TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            sub.rectTransform.sizeDelta = new Vector2(520, 36);
            sub.rectTransform.anchoredPosition = new Vector2(0, -28);

            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                RectTransform r = UIFactory.Panel(root, "Slot" + i, new Color(0.05f, 0.07f, 0.11f, 0.9f), 14f);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(300, 74);
                r.anchoredPosition = Place(i, Slots);
                slotBg[i] = r.GetComponent<Image>();
                Button b = r.gameObject.AddComponent<Button>();
                b.targetGraphic = slotBg[i];
                b.onClick.AddListener(() => { if (open && touchMode) Commit(idx); });
                string name = i == 0 ? "RADYO KAPALI" : "";
                Text t = UIFactory.Label(r, "Name", name, 22, UITheme.Muted, TextAnchor.MiddleCenter, UITheme.Display);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = new Vector2(8, 0); t.rectTransform.offsetMax = new Vector2(-8, 0);
                t.raycastTarget = false;
                slotText[i] = t;
            }

            dot = UIFactory.Img(root, "Cursor", UIFactory.Circle, UITheme.White).rectTransform;
            dot.anchorMin = dot.anchorMax = new Vector2(0.5f, 0.5f);
            dot.sizeDelta = new Vector2(16, 16);
            dot.GetComponent<Image>().raycastTarget = false;
            panel.SetActive(false);
        }

        static Vector2 Place(int i, int n) { float a = (90f - i * (360f / n)) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a) * 400f, Mathf.Sin(a) * 250f); }

        int CurrentSlot()
        {
            return AudioManager.I != null && AudioManager.I.MusicRequested ? stations.IndexOf(AudioManager.I.CurrentStation) + 1 : 0;
        }

        void Open()
        {
            open = true;
            touchMode = GInput.Mobile && !GInput.PadConnected;
            cursor = Vector2.zero;
            stations = AudioManager.Stations; shown = stations.Count + 1;
            selected = CurrentSlot();
            for (int i = 0; i < Slots; i++) { slotBg[i].gameObject.SetActive(i < shown); slotBg[i].rectTransform.anchoredPosition = Place(i, shown); }
            panel.SetActive(true);
            GInput.LookBlocked = !touchMode;
            Refresh();
        }

        void Close(bool apply)
        {
            if (!open) return;
            open = false;
            GInput.LookBlocked = false;
            panel.SetActive(false);
            if (apply) Commit(selected);
        }

        void Commit(int slot)
        {
            open = false;
            GInput.LookBlocked = false;
            panel.SetActive(false);
            if (AudioManager.I == null) return;
            if (slot == CurrentSlot()) return;
            AudioManager.I.PlaySfx2D(Sfx.RadioTune, 0.5f);
            if (slot == 0)
            {
                AudioManager.I.ChooseStation(-1);
                if (GameManager.I != null) GameManager.I.Notify("Radyo kapalı", UITheme.Muted);
            }
            else
            {
                int st = stations[slot - 1]; AudioManager.I.ChooseStation(st);
                if (GameManager.I != null) GameManager.I.Notify(AudioManager.StationNames[st] + " · " + AudioManager.StationGenres[st], AudioManager.StationColors[st]);
            }
        }

        void Refresh()
        {
            int current = CurrentSlot();
            for (int i = 0; i < shown; i++)
            {
                Color accent = i == 0 ? UITheme.Muted : AudioManager.StationColors[stations[i - 1]];
                bool sel = i == selected;
                slotBg[i].color = sel ? new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 0.97f) : new Color(0.05f, 0.07f, 0.11f, 0.88f);
                slotBg[i].rectTransform.localScale = Vector3.one * (sel ? 1.12f : 1f);
                slotText[i].color = accent; slotText[i].text = (i == 0 ? "RADYO KAPALI" : AudioManager.StationNames[stations[i - 1]]) + (i == current ? "  ♪" : "");
            }
            if (selected == 0) { title.text = "KAPALI"; sub.text = "Radyoyu sustur"; title.color = UITheme.Muted; }
            else
            {
                int st = stations[selected - 1]; title.text = AudioManager.StationNames[st];
                sub.text = AudioManager.StationGenres[st];
                title.color = AudioManager.StationColors[st];
            }
        }

        void Update()
        {
            GameManager g = GameManager.I;
            bool inCar = g != null && g.InVehicle && g.CanControl && g.Phase == GamePhase.Playing;
            if (!open)
            {
                if (inCar && GInput.GetKeyDown(KeyCode.Q)) Open();
                return;
            }
            if (QaHold) return;
            if (!inCar) { Close(false); return; }
            if (touchMode)
            {
                if (GInput.GetKeyDown(KeyCode.Q) || GInput.GetKeyDown(KeyCode.Escape)) Close(false);
                return;
            }
            // hold-to-select: the mouse / stick moves a virtual cursor inside the wheel
            cursor += GInput.LookDelta() * 0.045f;
            if (cursor.magnitude > 1.4f) cursor = cursor.normalized * 1.4f;
            if (cursor.magnitude > 0.38f)
            {
                float angle = Mathf.Atan2(cursor.x, cursor.y) * Mathf.Rad2Deg;   // 0 = up, clockwise
                if (angle < 0f) angle += 360f;
                int s = Mathf.RoundToInt(angle / (360f / shown)) % shown;
                if (s != selected) { selected = s; Refresh(); if (AudioManager.I != null) AudioManager.I.UiHover(); }
            }
            dot.anchoredPosition = new Vector2(cursor.x * 120f, cursor.y * 80f);
            if (!GInput.GetKey(KeyCode.Q)) Close(true);
            else if (GInput.GetKeyDown(KeyCode.Escape)) Close(false);
        }
    }
}
