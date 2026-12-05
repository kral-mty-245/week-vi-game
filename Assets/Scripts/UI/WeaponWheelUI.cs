using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Weapon wheel: hold Tab on foot (the SİLAH button on touch), point the mouse / stick at a slot, release to equip.
    /// Time slows down while it is open. Slots are the weapon groups (fists, melee, pistol, SMG, rifle, shotgun, sniper,
    /// heavy, thrown); a slot holding several weapons shows the best one, pressing the slot again cycles inside it.
    /// </summary>
    public class WeaponWheelUI : MonoBehaviour
    {
        const int Slots = 8;
        static readonly string[] SlotNames = { "YUMRUK", "YAKIN DÖVÜŞ", "TABANCA", "HAFİF MAKİNELİ", "TÜFEK", "POMPALI", "AĞIR SİLAH", "FIRLATILAN" };

        GameObject panel;
        readonly Image[] slotBg = new Image[Slots];
        readonly Text[] slotName = new Text[Slots];
        readonly Text[] slotAmmo = new Text[Slots];
        readonly List<string>[] slotWeapons = new List<string>[Slots];
        readonly int[] slotPick = new int[Slots];
        Text title, sub;
        RectTransform dot;
        bool open, touchMode;
        Vector2 cursor;
        int selected = -1;
        float prevScale = 1f;

        public bool IsOpen { get { return open; } }

        static int SlotOf(WeaponDef d)
        {
            if (d == null) return -1;
            if (d.id == "fist") return 0;
            switch (d.cls)
            {
                case WeaponClass.Melee: return 1;
                case WeaponClass.Pistol: case WeaponClass.Taser: return 2;
                case WeaponClass.SMG: return 3;
                case WeaponClass.Rifle: return 4;
                case WeaponClass.Shotgun: return 5;
                case WeaponClass.Sniper: case WeaponClass.Heavy: return 6;
                case WeaponClass.Thrown: return 7;
            }
            return 6;
        }

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "WeaponWheel");
            panel = root.gameObject;
            Image dim = root.gameObject.AddComponent<Image>();
            dim.sprite = UIFactory.White;
            dim.color = new Color(0f, 0f, 0f, 0.5f);
            dim.raycastTarget = false;

            title = UIFactory.Label(root, "Title", "", 40, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(420, 56);
            title.rectTransform.anchoredPosition = new Vector2(0, 16);
            sub = UIFactory.Label(root, "Sub", "", 20, UITheme.Muted, TextAnchor.MiddleCenter);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            sub.rectTransform.sizeDelta = new Vector2(420, 30);
            sub.rectTransform.anchoredPosition = new Vector2(0, -24);

            for (int i = 0; i < Slots; i++)
            {
                int idx = i;
                slotWeapons[i] = new List<string>();
                float ang = (90f - i * (360f / Slots)) * Mathf.Deg2Rad;
                RectTransform r = UIFactory.Panel(root, "Slot" + i, new Color(0.08f, 0.09f, 0.1f, 0.85f), 10f);
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(210, 120);
                r.anchoredPosition = new Vector2(Mathf.Cos(ang) * 330f, Mathf.Sin(ang) * 240f);
                slotBg[i] = r.GetComponent<Image>();
                Button b = r.gameObject.AddComponent<Button>();
                b.targetGraphic = slotBg[i];
                b.onClick.AddListener(() => { if (open && touchMode) { selected = idx; Commit(); } });
                Text n = UIFactory.Label(r, "Name", "", 22, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
                n.rectTransform.anchorMin = new Vector2(0f, 0.38f); n.rectTransform.anchorMax = Vector2.one;
                n.rectTransform.offsetMin = new Vector2(8, 0); n.rectTransform.offsetMax = new Vector2(-8, -6);
                n.raycastTarget = false;
                slotName[i] = n;
                Text a = UIFactory.Label(r, "Ammo", "", 20, UITheme.Muted, TextAnchor.MiddleCenter);
                a.rectTransform.anchorMin = Vector2.zero; a.rectTransform.anchorMax = new Vector2(1f, 0.38f);
                a.rectTransform.offsetMin = new Vector2(8, 6); a.rectTransform.offsetMax = new Vector2(-8, 0);
                a.raycastTarget = false;
                slotAmmo[i] = a;
            }

            dot = UIFactory.Img(root, "Cursor", UIFactory.Circle, UITheme.White).rectTransform;
            dot.anchorMin = dot.anchorMax = new Vector2(0.5f, 0.5f);
            dot.sizeDelta = new Vector2(14, 14);
            dot.GetComponent<Image>().raycastTarget = false;
            panel.SetActive(false);
        }

        void Collect()
        {
            for (int i = 0; i < Slots; i++) slotWeapons[i].Clear();
            PlayerCombat c = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.Combat : null;
            if (c == null) return;
            IList<string> owned = c.Owned;
            for (int i = 0; i < owned.Count; i++)
            {
                int s = SlotOf(GameData.Weapon(owned[i]));
                if (s >= 0) slotWeapons[s].Add(owned[i]);
            }
            if (slotWeapons[0].Count == 0) slotWeapons[0].Add("fist");
            for (int i = 0; i < Slots; i++)
            {
                int k = slotWeapons[i].IndexOf(c.EquippedId);
                if (k >= 0) slotPick[i] = k;
                slotPick[i] = Mathf.Clamp(slotPick[i], 0, Mathf.Max(0, slotWeapons[i].Count - 1));
            }
        }

        void Open()
        {
            open = true;
            touchMode = GInput.Mobile && !GInput.PadConnected;
            cursor = Vector2.zero;
            Collect();
            PlayerCombat c = GameManager.I.Player.Combat;
            selected = SlotOf(c != null ? c.Equipped : null);
            panel.SetActive(true);
            GInput.LookBlocked = !touchMode;
            prevScale = Time.timeScale;
            if (!GameManager.I.OnlineMode) Time.timeScale = Mathf.Min(prevScale, 0.3f);
            Refresh();
            UI3D.Play(panel, new Vector3(18f, 0f, 0f), 0.18f, 0f);
        }

        void Close()
        {
            if (!open) return;
            open = false;
            GInput.LookBlocked = false;
            panel.SetActive(false);
            if (!GameManager.I.OnlineMode) Time.timeScale = prevScale <= 0.01f ? 1f : prevScale;
        }

        void Commit()
        {
            int s = selected;
            Close();
            if (s < 0 || slotWeapons[s].Count == 0) return;
            PlayerCombat c = GameManager.I.Player.Combat;
            if (c == null) return;
            string id = slotWeapons[s][slotPick[s]];
            if (id == c.EquippedId && slotWeapons[s].Count > 1)
            {
                slotPick[s] = (slotPick[s] + 1) % slotWeapons[s].Count;   // same slot again: next weapon in the group
                id = slotWeapons[s][slotPick[s]];
            }
            if (id == "fist" && !c.Has("fist")) c.AddWeapon("fist", 0, false);
            c.Equip(id);
            if (AudioManager.I != null) AudioManager.I.UiHover();
        }

        void Refresh()
        {
            PlayerCombat c = GameManager.I.Player.Combat;
            for (int i = 0; i < Slots; i++)
            {
                bool has = slotWeapons[i].Count > 0;
                bool sel = i == selected;
                WeaponDef d = has ? GameData.Weapon(slotWeapons[i][slotPick[i]]) : null;
                slotBg[i].color = sel ? new Color(0.92f, 0.92f, 0.94f, 0.95f) : new Color(0.08f, 0.09f, 0.1f, has ? 0.85f : 0.45f);
                slotBg[i].rectTransform.localScale = Vector3.one * (sel ? 1.1f : 1f);
                slotName[i].text = d != null ? d.name.ToUpperInvariant() : "";
                slotName[i].color = sel ? new Color(0.08f, 0.08f, 0.1f) : UITheme.White;
                string ammo = "";
                if (d != null && d.cls != WeaponClass.Melee && c != null) ammo = c.TotalAmmo(d.id).ToString();
                if (slotWeapons[i].Count > 1) ammo += (ammo.Length > 0 ? "  ·  " : "") + slotWeapons[i].Count + " silah";
                slotAmmo[i].text = ammo;
                slotAmmo[i].color = sel ? new Color(0.25f, 0.25f, 0.3f) : UITheme.Muted;
            }
            if (selected >= 0 && slotWeapons[selected].Count > 0)
            {
                WeaponDef d = GameData.Weapon(slotWeapons[selected][slotPick[selected]]);
                title.text = d != null ? d.name.ToUpperInvariant() : "";
                sub.text = SlotNames[selected];
            }
            else { title.text = ""; sub.text = selected >= 0 ? SlotNames[selected] : ""; }
        }

        void Update()
        {
            GameManager g = GameManager.I;
            bool onFoot = g != null && g.Player != null && !g.InVehicle && g.CanControl && g.Phase == GamePhase.Playing;
            if (!open)
            {
                if (onFoot && GInput.GetKeyDown(KeyCode.Tab)) Open();
                return;
            }
            if (!onFoot) { Close(); return; }
            if (touchMode)
            {
                if (GInput.GetKeyDown(KeyCode.Tab) || GInput.GetKeyDown(KeyCode.Escape)) Close();
                return;
            }
            cursor += GInput.LookDelta() * 0.045f;
            if (cursor.magnitude > 1.4f) cursor = cursor.normalized * 1.4f;
            if (cursor.magnitude > 0.38f)
            {
                float angle = Mathf.Atan2(cursor.x, cursor.y) * Mathf.Rad2Deg;
                if (angle < 0f) angle += 360f;
                int s = Mathf.RoundToInt(angle / (360f / Slots)) % Slots;
                if (s != selected) { selected = s; Refresh(); if (AudioManager.I != null) AudioManager.I.UiHover(); }
            }
            dot.anchoredPosition = new Vector2(cursor.x * 110f, cursor.y * 80f);
            if (!GInput.GetKey(KeyCode.Tab)) Commit();
            else if (GInput.GetKeyDown(KeyCode.Escape)) Close();
        }
    }
}
