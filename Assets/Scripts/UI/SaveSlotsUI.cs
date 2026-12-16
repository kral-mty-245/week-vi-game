using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>6.0: the save slot screen. In bed: open a new slot, write over an old one or go back to it.
    /// In the main menu: load or delete. Every row shows day, hour, place and how much of the story is done.</summary>
    public class SaveSlotsUI : MonoBehaviour
    {
        static SaveSlotsUI I;
        bool saving; Action<int> onLoad; Action onClose;
        RectTransform list; int armed = -1; string armedWhat = "";
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        public static bool IsOpen { get { return I != null; } }
        public static void Hide() { if (I != null) { Destroy(I.gameObject); I = null; } }

        /// <summary>"Hikâye · Haciz" or "Sandbox · Los Angeles".</summary>
        public static string Title(GameSave s)
        {
            if (s == null) return "Bozuk kayıt";
            string city = s.map == 2 ? "Ortaköy" : "Los Angeles";
            if (!s.storyMode) return "Sandbox  ·  " + city;
            return (s.storyDone ? "Hikâye tamamlandı" : "Hikâye") + "  ·  " + city;
        }

        public static void Show(bool saving, Action<int> onLoad, Action onClose)
        {
            if (I != null) Destroy(I.gameObject);
            Canvas c = UIFactory.CreateCanvas("SaveSlots", 420);
            I = c.gameObject.AddComponent<SaveSlotsUI>();
            I.saving = saving; I.onLoad = onLoad; I.onClose = onClose;
            I.Build();
        }

        void Build()
        {
            RectTransform root = UIFactory.Full(transform, "Root");
            UIFactory.Panel(root, "Dim", new Color(0.01f, 0.01f, 0.03f, 0.9f), 0f);
            RectTransform card = UIFactory.Panel(root, "Card", new Color(0.03f, 0.04f, 0.07f, 0.99f), 22f);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f); card.sizeDelta = new Vector2(1320, 900);
            Text head = UIFactory.Label(card, "Head", saving ? "UYKU VAKTİ  ·  OYUNU KAYDET" : "KAYITLAR", 38, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            Set(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -92), new Vector2(-44, -34));
            Text sub = UIFactory.Label(card, "Sub", saving ? "Yeni bir slot aç, eski bir kaydın üzerine yaz ya da eski bir kayda dön." : "Devam etmek istediğin kaydı seç.", 18, UITheme.Muted, TextAnchor.UpperLeft);
            Set(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(46, -122), new Vector2(-44, -92));
            if (saving)
            {
                Button n = UIFactory.Button(card, "New", "+  YENİ KAYIT SLOTU AÇ", () => SaveTo(SaveSystem.FreeSlot()), UITheme.Good, 26);
                Set(n.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(1, 1), new Vector2(44, -204), new Vector2(-44, -138));
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(n.gameObject);
            }
            ScrollRect sr;
            RectTransform host = UIFactory.Rect(card, "Host", Vector2.zero, Vector2.one, new Vector2(36, 116), new Vector2(-36, saving ? -220 : -140));
            list = UIFactory.ScrollList(host, "List", out sr);
            Button back = UIFactory.Button(card, "Back", saving ? "KAYDETMEDEN UYAN" : "GERİ", Close, UITheme.Muted, 22);
            Set(back.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 34), new Vector2(190, 94));
            Fill();
        }

        void Fill()
        {
            UIFactory.Clear(list);
            List<int> slots = SaveSystem.Slots();
            if (slots.Count == 0) { Text t = UIFactory.Label(list, "None", "Henüz kayıt yok.", 22, UITheme.Muted, TextAnchor.MiddleCenter); t.gameObject.AddComponent<LayoutElement>().preferredHeight = 120; }
            foreach (int slot in slots) Row(slot);
        }

        void Row(int slot)
        {
            GameSave s = SaveSystem.Peek(slot);
            bool current = slot == SaveSystem.Slot && saving;
            RectTransform row = UIFactory.Panel(list, "Slot" + slot, current ? new Color(0.07f, 0.16f, 0.2f, 0.97f) : new Color(0.06f, 0.08f, 0.12f, 0.97f), 14f);
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = le.minHeight = 118;
            string when = s != null && s.savedAtTicks > 0 ? new DateTime(s.savedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMMM yyyy, dddd  ·  HH:mm", Tr) : "tarih yok";
            Text no = UIFactory.Label(row, "No", "SLOT " + slot + (current ? "\n<size=14><color=#4EE38E>şu anki</color></size>" : ""), 26, UITheme.Cyan, TextAnchor.MiddleLeft, UITheme.Display);
            Set(no.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(24, 0), new Vector2(170, 0));
            int pct = s != null && s.storyMode ? StoryMode.PercentOf(s) : -1;
            string play = s != null && s.playTime > 0f ? "  ·  " + Mathf.FloorToInt(s.playTime / 3600f) + " sa " + (Mathf.FloorToInt(s.playTime / 60f) % 60) + " dk" : "";
            Text body = UIFactory.Label(row, "Body", "<size=24>" + Title(s) + (pct >= 0 ? "   <color=#FFBB40>%" + pct + " tamamlandı</color>" : "") + "</size>\n<color=#A3A9B9>" + when + "</color>\n<color=#77839A>" +
                (s == null ? "" : UIFactory.Money(s.money) + "  ·  Oyunda saat " + UIFactory.Clock(s.timeOfDay) + play) + "</color>", 17, UITheme.White, TextAnchor.MiddleLeft);
            Set(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(180, 0), new Vector2(saving ? -500 : -340, 0));
            body.lineSpacing = 1.12f;
            float x = -16f;
            Btn(row, slot, "sil", "SİL", 120f, UITheme.Bad, ref x, () => { SaveSystem.Delete(slot); Fill(); });
            if (s != null) Btn(row, slot, "yukle", saving ? "BURAYA DÖN" : "YÜKLE", 170f, UITheme.Cyan, ref x, () => { Action<int> a = onLoad; Finish(); if (a != null) a(slot); });
            if (saving) Btn(row, slot, "yaz", "ÜZERİNE YAZ", 180f, UITheme.Amber, ref x, () => SaveTo(slot));
        }

        // deleting, writing over and leaving an unsaved game ask once more on the same button
        void Btn(Transform row, int slot, string what, string label, float w, Color c, ref float x, Action act)
        {
            bool ask = what != "yukle" || saving;
            bool hot = armed == slot && armedWhat == what;
            Button b = UIFactory.Button(row, what, hot ? "EMİN MİSİN?" : label, () =>
            {
                if (ask && !(armed == slot && armedWhat == what)) { armed = slot; armedWhat = what; Fill(); return; }
                armed = -1; act();
            }, hot ? UITheme.Pink : c, 17);
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f); r.pivot = new Vector2(1f, 0.5f); r.sizeDelta = new Vector2(w - 8f, 66f); r.anchoredPosition = new Vector2(x, 0f);
            Text t = UIFactory.ButtonText(b); if (t != null) { t.alignment = TextAnchor.MiddleCenter; t.rectTransform.offsetMin = new Vector2(6, 0); t.rectTransform.offsetMax = new Vector2(-6, 0); }
            x -= w;
        }

        void SaveTo(int slot)
        {
            SaveSystem.Slot = slot;
            Finish();
            if (GameManager.I != null) GameManager.I.SaveGame(true);
        }

        void Finish()
        {
            Action c = saving ? onClose : null;
            I = null; Destroy(gameObject);
            if (c != null) c();
        }

        void Close() { Action c = onClose; I = null; Destroy(gameObject); if (c != null) c(); }

        void Update() { if (GInput.GetKeyDown(KeyCode.Escape)) Close(); }

        static void Set(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax) { rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax; }
    }
}
