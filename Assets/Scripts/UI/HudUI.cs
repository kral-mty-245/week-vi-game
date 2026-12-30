using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public class HudUI : MonoBehaviour
    {
        private class Notice
        {
            public GameObject go;
            public CanvasGroup group;
            public Text text;
            public float life;
            public float y;
            public float h = 50f, total = 4f;
        }

        private CanvasGroup group;
        private Text moneyText;
        private Text footAmmo;
        private Text levelText;
        private Text xpText;
        private RectTransform xpFill;
        private RectTransform healthFill;
        private RectTransform armorFill;
        private Text healthText;
        private Text armorText;
        private Text starsText;
        private Text clockText;
        private Text dayText;
        private Text weatherText;
        private Text zoneText;
        private Text weaponText;
        private Text ammoText;
        private RectTransform nitroFill;
        private Text nitroLabel;
        private RectTransform objectiveGroup;
        private Text objectiveKicker;
        private Text objectiveTitle;
        private Text objectiveProgress;
        private RawImage minimap; public static Texture MiniTex;
        private RectTransform minimapArrow;
        private BlipPool minimapBlips;
        private RectTransform minimapRect;
        private float blipTick;
        private GameObject speedPanel;
        private Text speedText;
        private Text gearText;
        private GameObject promptPanel;
        private Text promptText;
        private GameObject crosshair;
        private Text missionTitle;
        private Text missionSub;
        private GameObject missionPanel;
        private Image damageImage;
        private Image lightningImage;
        private float damageAlpha;
        private float lightningAlpha;
        private float moneyPulse;
        private float objectivePulse;
        private float missionTimer;
        private bool vehicleMode;
        private readonly List<Notice> notices = new List<Notice>();
        private RectTransform noticeRoot;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "HUD");
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            BuildTopLeft(root);
            BuildTopRight(root);
            BuildMinimap(root);
            BuildObjective(root);
            BuildPrompt(root);
            BuildVehicle(root);
            BuildCrosshair(root);
            BuildNotices(root);
            BuildMissionOverlay(root);

            damageImage = UIFactory.Img(root, "Damage", UIFactory.Gradient(new Color(0.8f, 0.02f, 0.05f, 0.85f), new Color(0.8f, 0.02f, 0.05f, 0f)), Color.white);
            damageImage.rectTransform.anchorMin = new Vector2(0, 0); damageImage.rectTransform.anchorMax = new Vector2(1, 1);
            damageImage.rectTransform.offsetMin = Vector2.zero; damageImage.rectTransform.offsetMax = Vector2.zero;
            damageImage.color = new Color(1, 1, 1, 0);
            lightningImage = UIFactory.Img(root, "Lightning", UIFactory.White, Color.white);
            lightningImage.rectTransform.anchorMin = new Vector2(0, 0); lightningImage.rectTransform.anchorMax = new Vector2(1, 1);
            lightningImage.rectTransform.offsetMin = Vector2.zero; lightningImage.rectTransform.offsetMax = Vector2.zero;
            lightningImage.color = new Color(1, 1, 1, 0);
            root.gameObject.SetActive(false);
        }

        void BuildTopLeft(Transform root)
        {
            // plain, box-less top-left block: money, then the equipped weapon's ammo, then thin health/armour bars
            RectTransform panel = UIFactory.Panel(root, "Stats", new Color(0f, 0f, 0f, 0f), 0f);
            panel.anchorMin = new Vector2(0, 1); panel.anchorMax = new Vector2(0, 1);
            panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(26, -22);
            panel.sizeDelta = new Vector2(380, 150);

            moneyText = UIFactory.Label(panel, "Money", "$5.000", 36, UITheme.Good, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(moneyText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -78), new Vector2(0, -30));
            footAmmo = UIFactory.Label(panel, "Ammo", "", 22, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(footAmmo.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -112), new Vector2(0, -80));

            levelText = UIFactory.Label(panel, "Level", "SV 1", 18, UITheme.Cyan, TextAnchor.UpperRight, UITheme.Display);
            SetRect(levelText.rectTransform, new Vector2(0.62f, 1), new Vector2(1, 1), new Vector2(0, -64), new Vector2(-22, -38));
            xpText = UIFactory.Label(panel, "Xp", "0 / 500 XP", 12, UITheme.Muted, TextAnchor.UpperRight);
            SetRect(xpText.rectTransform, new Vector2(0.45f, 1), new Vector2(1, 1), new Vector2(0, -86), new Vector2(-22, -66));
            Image xpBg = UIFactory.Img(panel, "XpBg", UIFactory.Rounded, new Color(1, 1, 1, 0.12f));
            xpBg.type = Image.Type.Sliced;
            SetRect(xpBg.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -96), new Vector2(-22, -90));
            Image xp = UIFactory.Img(xpBg.rectTransform, "XpFill", UIFactory.Rounded, UITheme.Cyan);
            xp.type = Image.Type.Sliced;
            xpFill = xp.rectTransform;
            xpFill.anchorMin = Vector2.zero; xpFill.anchorMax = new Vector2(0, 1);
            xpFill.offsetMin = Vector2.zero; xpFill.offsetMax = Vector2.zero;

            // level / xp are no longer shown on the HUD (kept as hidden objects so Tick() stays simple)
            levelText.gameObject.SetActive(false); xpText.gameObject.SetActive(false); xpBg.gameObject.SetActive(false);

            BuildBar(panel, "Sağlık", 0, UITheme.Good, out healthFill, out healthText);
            BuildBar(panel, "Zırh", 14, UITheme.Cyan, out armorFill, out armorText);

            // wanted stars live in the top-right corner
            starsText = UIFactory.Label(root, "Wanted", "", 34, UITheme.Amber, TextAnchor.UpperRight, UITheme.Display);
            SetRect(starsText.rectTransform, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -62), new Vector2(-28, -18));
        }

        void BuildBar(Transform parent, string label, float top, Color color, out RectTransform fill, out Text value)
        {
            Text l = UIFactory.Label(parent, "L" + label, label, 11, UITheme.Muted, TextAnchor.MiddleLeft, UITheme.Display);
            SetRect(l.rectTransform, new Vector2(0, 1), new Vector2(0.18f, 1), new Vector2(22, -top - 16), new Vector2(0, -top));
            Image bg = UIFactory.Img(parent, "Bg" + label, UIFactory.Rounded, new Color(1, 1, 1, 0.12f));
            bg.type = Image.Type.Sliced;
            SetRect(bg.rectTransform, new Vector2(0.18f, 1), new Vector2(0.85f, 1), new Vector2(0, -top - 15), new Vector2(0, -top - 3));
            Image f = UIFactory.Img(bg.rectTransform, "Fill", UIFactory.Rounded, color);
            f.type = Image.Type.Sliced;
            fill = f.rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(1, 1);
            fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            value = UIFactory.Label(parent, "V" + label, "100", 12, UITheme.White, TextAnchor.MiddleRight, UITheme.Display);
            SetRect(value.rectTransform, new Vector2(0.85f, 1), new Vector2(1, 1), new Vector2(0, -top - 16), new Vector2(-22, -top));
            // just the thin coloured bar: no label or number
            l.gameObject.SetActive(false);
            value.gameObject.SetActive(false);
            SetRect(bg.rectTransform, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(2, -top - 12), new Vector2(0, -top - 6));
        }

        Text modeText;   // 7.10: the modes that are on
        Image profileIcon; Text profileText; Image[] memIcons;
        RectTransform minimapNorth; Text minimapDist;
        public const float MiniAhead = 24f, MiniRange = 78f;

        Image Icon(Transform parent, string name, string sprite, Vector2 pos, float size)
        {
            Image im = UIFactory.Img(parent, name, PixelIcons.Get(sprite), Color.white);
            im.raycastTarget = false;
            RectTransform r = im.rectTransform;
            r.anchorMin = new Vector2(1, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(1, 1);
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(size, size * 12f / 14f);
            return im;
        }

        void BuildTopRight(Transform root)
        {
            // GTA-VI-style column: stars → profile (face + title) → three police-memory icons
            profileIcon = Icon(root, "Profile", "neutral", new Vector2(-28, -70), 34);
            profileText = UIFactory.Label(root, "ProfileName", "NORMAL", 15, UITheme.White, TextAnchor.MiddleRight, UITheme.Display);
            SetRect(profileText.rectTransform, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -100), new Vector2(-70, -70));
            memIcons = new[]
            {
                Icon(root, "MemFace", "face", new Vector2(-28, -112), 28),
                Icon(root, "MemCar", "car", new Vector2(-66, -112), 28),
                Icon(root, "MemClothes", "shirt", new Vector2(-104, -112), 28),
            };

            clockText = UIFactory.Label(root, "Clock", "17:30", 26, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(clockText.rectTransform, new Vector2(0, 1), new Vector2(0.4f, 1), new Vector2(28, -172), new Vector2(0, -140));
            dayText = UIFactory.Label(root, "Day", "CUMA", 13, UITheme.Cyan, TextAnchor.UpperRight, UITheme.Display);
            SetRect(dayText.rectTransform, new Vector2(0.72f, 1), new Vector2(1, 1), new Vector2(0, -134), new Vector2(-28, -114));
            weatherText = UIFactory.Label(root, "Weather", "AÇIK  ·  27°C", 13, UITheme.Muted, TextAnchor.UpperRight);
            SetRect(weatherText.rectTransform, new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -154), new Vector2(-28, -136));
            zoneText = UIFactory.Label(root, "Zone", "VENICE BEACH", 13, UITheme.Muted, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(zoneText.rectTransform, new Vector2(0, 1), new Vector2(0.4f, 1), new Vector2(28, -192), new Vector2(0, -174));
            modeText = UIFactory.Label(root, "Modes", "", 15, UITheme.Cyan, TextAnchor.UpperRight, UITheme.Display);
            SetRect(modeText.rectTransform, new Vector2(0.4f, 1), new Vector2(1, 1), new Vector2(0, -166), new Vector2(-28, -144));
            // clean screen: only the clock and the area name stay; day part and weather are in the phone
            dayText.gameObject.SetActive(false);
            weatherText.gameObject.SetActive(false);
        }

        void BuildMinimap(Transform root)
        {
            RectTransform frame = UIFactory.Panel(root, "MinimapFrame", new Color(0.01f, 0.02f, 0.035f, 0.88f), 16f);
            frame.anchorMin = new Vector2(0, 0); frame.anchorMax = new Vector2(0, 0);
            frame.pivot = new Vector2(0, 0);
            frame.anchoredPosition = new Vector2(26, 26);
            frame.sizeDelta = new Vector2(292, 292);

            RectTransform map = UIFactory.Rect(frame, "Map", new Vector2(0, 0), new Vector2(1, 1), new Vector2(8, 8), new Vector2(-8, -8));
            minimap = map.gameObject.AddComponent<RawImage>();
            minimap.color = Color.white;
            minimap.raycastTarget = false;
            RectMask2D mask = map.gameObject.AddComponent<RectMask2D>();
            minimapRect = map;
            minimapBlips = new BlipPool(map);

            Image border = UIFactory.Img(frame, "Border", UIFactory.Rounded, new Color(1, 1, 1, 0.16f));
            border.type = Image.Type.Sliced;
            border.rectTransform.anchorMin = Vector2.zero; border.rectTransform.anchorMax = Vector2.one;
            border.rectTransform.offsetMin = Vector2.zero; border.rectTransform.offsetMax = Vector2.zero;
            border.color = new Color(1, 1, 1, 0.03f);

            minimap.color = new Color(0.78f, 0.8f, 0.84f);   // greyed GPS look; the pink route still pops
            minimapArrow = UIFactory.Img(map, "Arrow", PixelIcons.Get("arrow"), new Color(1f, 0.3f, 0.68f)).rectTransform;
            minimapArrow.anchorMin = new Vector2(0.5f, 0.5f); minimapArrow.anchorMax = new Vector2(0.5f, 0.5f);
            minimapArrow.sizeDelta = new Vector2(20, 18);
            Image nBg = UIFactory.Img(map, "NorthBg", UIFactory.Circle, new Color(0.05f, 0.06f, 0.08f, 0.9f));
            minimapNorth = nBg.rectTransform;
            minimapNorth.anchorMin = new Vector2(0.5f, 0.5f); minimapNorth.anchorMax = new Vector2(0.5f, 0.5f);
            minimapNorth.sizeDelta = new Vector2(22, 22);
            Text n = UIFactory.Label(minimapNorth, "N", "N", 13, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(n.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            minimapDist = UIFactory.Label(map, "Dist", "", 16, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(minimapDist.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -30), new Vector2(0, -6));
            frame.sizeDelta = new Vector2(300, 250);
            minimap.uvRect = new Rect(0f, 0.5f - 0.5f * 234f / 284f, 1f, 234f / 284f);   // square render, wide frame: crop top/bottom

            // phones: the bottom-left corner belongs to the joystick, so there is no minimap (HARİTA opens the full map)
            if (GInput.Mobile)
            {
                // phones: the joystick owns the bottom-left, so a smaller map sits top-left under the clock
                frame.anchorMin = frame.anchorMax = new Vector2(0, 1); frame.pivot = new Vector2(0, 1);
                frame.anchoredPosition = new Vector2(26, -200);
                frame.sizeDelta = new Vector2(230, 190);
                minimap.uvRect = new Rect(0f, 0.5f - 0.5f * 174f / 214f, 1f, 174f / 214f);
            }
        }

        void BuildObjective(Transform root)
        {
            RectTransform panel = UIFactory.Panel(root, "Objective", new Color(0.015f, 0.025f, 0.045f, 0.88f), 14f);
            panel.anchorMin = new Vector2(1, 0.5f); panel.anchorMax = new Vector2(1, 0.5f);
            panel.pivot = new Vector2(1, 0.5f);
            panel.anchoredPosition = new Vector2(-28, 65);
            panel.sizeDelta = new Vector2(430, 130);
            if (GInput.Mobile)
            {
                // the right side is full of touch buttons: the objective sits under the money/health block instead
                panel.anchorMin = panel.anchorMax = new Vector2(0, 1);
                panel.pivot = new Vector2(0, 1);
                panel.anchoredPosition = new Vector2(26, -170);
                panel.sizeDelta = new Vector2(420, 118);
            }
            objectiveGroup = panel;
            objectiveKicker = UIFactory.Label(panel, "Kicker", "HİKÂYE", 13, UITheme.Pink, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(objectiveKicker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -34), new Vector2(-20, -14));
            objectiveTitle = UIFactory.Label(panel, "Title", "", 21, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(objectiveTitle.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(22, 18), new Vector2(-20, -38));
            objectiveProgress = UIFactory.Label(panel, "Progress", "", 13, UITheme.Muted, TextAnchor.LowerLeft);
            SetRect(objectiveProgress.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(22, 10), new Vector2(-20, 32));
            panel.gameObject.SetActive(false);
        }

        void BuildPrompt(Transform root)
        {
            RectTransform panel = UIFactory.Panel(root, "Prompt", new Color(0.01f, 0.02f, 0.035f, 0.8f), 12f);
            panel.anchorMin = new Vector2(0.5f, 0); panel.anchorMax = new Vector2(0.5f, 0);
            panel.pivot = new Vector2(0.5f, 0);
            panel.anchoredPosition = new Vector2(0, 58);
            panel.sizeDelta = new Vector2(620, 48);
            if (GInput.Mobile) { panel.anchoredPosition = new Vector2(0, 150); panel.sizeDelta = new Vector2(560, 48); }
            promptPanel = panel.gameObject;
            promptText = UIFactory.Label(panel, "Text", "", 18, UITheme.White, TextAnchor.MiddleCenter);
            promptText.rectTransform.offsetMin = new Vector2(12, 0); promptText.rectTransform.offsetMax = new Vector2(-12, 0);
            promptPanel.SetActive(false);
        }

        void BuildVehicle(Transform root)
        {
            RectTransform panel = UIFactory.Panel(root, "Speed", new Color(0.01f, 0.02f, 0.035f, 0.82f), 14f);
            panel.anchorMin = new Vector2(1, 0); panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(1, 0);
            panel.anchoredPosition = new Vector2(-28, 26);
            panel.sizeDelta = new Vector2(260, 112);
            if (GInput.Mobile)
            {
                // GAZ lives in the bottom-right corner on phones: the speedometer moves to the bottom centre
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0);
                panel.pivot = new Vector2(0.5f, 0);
                panel.anchoredPosition = new Vector2(0, 22);
            }
            speedPanel = panel.gameObject;
            speedText = UIFactory.Label(panel, "SpeedText", "0", 52, UITheme.White, TextAnchor.MiddleRight, UITheme.Display);
            SetRect(speedText.rectTransform, new Vector2(0, 0), new Vector2(0.68f, 1), new Vector2(8, 16), new Vector2(0, -8));
            // gear indicator: the Tick() code writes to it, but it was never created (NullReferenceException every frame in a car)
            gearText = UIFactory.Label(panel, "GearText", "N", 26, UITheme.Amber, TextAnchor.MiddleLeft, UITheme.Display);
            SetRect(gearText.rectTransform, new Vector2(0, 0.3f), new Vector2(0.2f, 0.78f), new Vector2(14, 0), new Vector2(0, 0));
            Text unit = UIFactory.Label(panel, "Unit", "KM/H", 13, UITheme.Cyan, TextAnchor.LowerRight, UITheme.Display);
            SetRect(unit.rectTransform, new Vector2(0.62f, 0), new Vector2(0.98f, 0.55f), new Vector2(0, 0), new Vector2(0, 0));
            weaponText = UIFactory.Label(panel, "VehicleName", "", 15, UITheme.Muted, TextAnchor.LowerRight, UITheme.Display);
            SetRect(weaponText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -36), new Vector2(-14, -12));
            ammoText = UIFactory.Label(panel, "VehicleHealth", "", 12, UITheme.Good, TextAnchor.LowerRight);
            SetRect(ammoText.rectTransform, new Vector2(0, 0), new Vector2(0.62f, 0.3f), new Vector2(14, 4), new Vector2(0, 0));

            nitroLabel = UIFactory.Label(panel, "NitroLabel", "NITRO", 11, UITheme.Violet, TextAnchor.MiddleLeft, UITheme.Display);
            SetRect(nitroLabel.rectTransform, new Vector2(0, 0), new Vector2(0.3f, 0), new Vector2(14, -18), new Vector2(0, -6));
            Image nb = UIFactory.Img(panel, "NitroBg", UIFactory.Rounded, new Color(1, 1, 1, 0.12f));
            nb.type = Image.Type.Sliced;
            SetRect(nb.rectTransform, new Vector2(0.3f, 0), new Vector2(1, 0), new Vector2(0, -17), new Vector2(-14, -7));
            Image nfill = UIFactory.Img(nb.rectTransform, "NitroFill", UIFactory.Rounded, UITheme.Violet);
            nfill.type = Image.Type.Sliced;
            nitroFill = nfill.rectTransform;
            nitroFill.anchorMin = Vector2.zero; nitroFill.anchorMax = new Vector2(1, 1);
            nitroFill.offsetMin = Vector2.zero; nitroFill.offsetMax = Vector2.zero;
            panel.gameObject.SetActive(false);
        }

        void BuildCrosshair(Transform root)
        {
            crosshair = new GameObject("Crosshair");
            crosshair.transform.SetParent(root, false);
            RectTransform cr = crosshair.AddComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.5f, 0.5f); cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(26, 26);
            // one small white dot with a thin dark edge, so it also shows on a white wall
            foreach (float d in new[] { 7f, 4.5f })
            {
                Image dot = UIFactory.Img(cr, "Dot", UIFactory.Circle, d > 5f ? new Color(0f, 0f, 0f, 0.45f) : new Color(1f, 1f, 1f, 0.95f)); RectTransform r = dot.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(d, d);
            }
        }

        void BuildNotices(Transform root)
        {
            RectTransform nroot = UIFactory.Rect(root, "Notices", new Vector2(0f, 1), new Vector2(0f, 1), new Vector2(40, -560), new Vector2(620, -200));   // top-left, under money / clock / zone
            noticeRoot = nroot;
        }

        void BuildMissionOverlay(Transform root)
        {
            RectTransform panel = UIFactory.Panel(root, "MissionOverlay", new Color(0f, 0f, 0f, 0f), 0f);
            panel.anchorMin = new Vector2(0.5f, 0.5f); panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(0, 120);
            panel.sizeDelta = new Vector2(900, 200);
            missionPanel = panel.gameObject;
            for (int i = 0; i < 2; i++)
            {
                Image line = UIFactory.Img(panel, "Line" + i, UIFactory.White, new Color(1f, 1f, 1f, 0.55f));
                SetRect(line.rectTransform, new Vector2(0.2f, i == 0 ? 1 : 0), new Vector2(0.8f, i == 0 ? 1 : 0), new Vector2(0, i == 0 ? -2 : 0), new Vector2(0, i == 0 ? 0 : 2));
            }
            missionTitle = UIFactory.Label(panel, "Title", "", 56, UITheme.Good, TextAnchor.UpperCenter, UITheme.Display);
            Shadow sh = missionTitle.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.7f); sh.effectDistance = new Vector2(3, -3);
            SetRect(missionTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -98), new Vector2(-30, -24));
            missionSub = UIFactory.Label(panel, "Sub", "", 22, UITheme.White, TextAnchor.MiddleCenter);
            SetRect(missionSub.rectTransform, new Vector2(0, 0), new Vector2(1, 0.65f), new Vector2(30, 8), new Vector2(-30, 0));
            panel.gameObject.SetActive(false);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            if (group != null) group.gameObject.SetActive(true);
            group.alpha = 1f;
        }

        public void Hide()
        {
            group.alpha = 0f;
        }

        public void Tick()
        {
            if (GameManager.I == null) return;
            GameManager g = GameManager.I;
            moneyText.text = UIFactory.Money(g.Money);
            levelText.text = "SV " + g.Level;
            int need = g.XpForNextLevel(g.Level);
            xpText.text = g.Xp + " / " + need + " XP";
            xpFill.anchorMax = new Vector2(Mathf.Clamp01((float)g.Xp / Mathf.Max(1, need)), 1f);
            healthFill.anchorMax = new Vector2(Mathf.Clamp01(g.Health / 100f), 1f);
            armorFill.anchorMax = new Vector2(Mathf.Clamp01(g.Armor / 100f), 1f);
            healthText.text = g.Health.ToString();
            armorText.text = g.Armor.ToString();
            starsText.text = UIFactory.Stars(g.Wanted);
            if (profileIcon != null)
            {
                int lv = Justice.ProfileLevel;
                profileIcon.sprite = PixelIcons.Get(lv == 0 ? "devil" : lv == 1 ? "frown" : lv == 2 ? "neutral" : "smile");
                profileIcon.color = Justice.ProfileColor;
                profileText.text = Justice.ProfileName;
                profileText.color = Justice.ProfileColor;
                Justice j = Justice.I;
                bool[] on = { j != null && j.MemFace && !Justice.Masked, j != null && j.MemCar, j != null && j.MemClothes };
                memIcons[0].sprite = PixelIcons.Get(Justice.Masked ? "mask" : "face");
                for (int k = 0; k < 3; k++)
                    memIcons[k].color = on[k] ? new Color(1f, 0.25f, 0.25f, 1f) : new Color(1f, 1f, 1f, 0.28f);
            }
            RefreshWanted();

            if (g.DayNight != null)
            {
                clockText.text = UIFactory.Clock(g.DayNight.TimeOfDay);
                float h = g.DayNight.TimeOfDay;
                string day = h < 6f ? "GECE" : h < 11f ? "SABAH" : h < 16f ? "ÖĞLE" : h < 20f ? "AKŞAM" : "GECE";
                dayText.text = day + "  ·  " + UIFactory.Clock(g.DayNight.TimeOfDay);
            }
            if (WeatherSystem.I != null)
            {
                WeatherType wt = WeatherSystem.I.Current;
                string emoji = wt switch
                {
                    WeatherType.Clear => "☀️",
                    WeatherType.Cloudy => "⛅",
                    WeatherType.Rain => "🌧️",
                    WeatherType.Storm => "⛈️",
                    WeatherType.Fog => "🌫️",
                    WeatherType.Snow => "❄️",
                    WeatherType.Blizzard => "🌨️",
                    WeatherType.Lodos => "💨",
                    WeatherType.Hail => "🌨️",
                    WeatherType.Dust => "🌫️",
                    WeatherType.Tornado => "🌪️",
                    WeatherType.Flood => "🌊",
                    WeatherType.Meteor => "☄️",
                    _ => "☀️"
                };
                weatherText.text = emoji + " " + WeatherSystem.I.CurrentName.ToUpperInvariant() + (WeatherSystem.Winter ? "  ·  -3°C" : "  ·  27°C");
            }
            if (modeText != null) { string mode = FunModes.Line(); if (modeText.text != mode) modeText.text = mode; }
            if (g.Player != null)
            {
                ZoneDef z = GameData.ZoneAt(MapBlips.MapPos(g.Player.transform.position, true));   // "Catalina Island" was shown inside flats
                if (OrtakoyMap.PlayerInside) zoneText.text = OrtakoyMap.StreetName == "" ? "ORTAKÖY · İSTANBUL" : OrtakoyMap.StreetName.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " · ORTAKÖY";
                else if (NomiCity.On) zoneText.text = NomiCity.Zone(g.Player.transform.position);
                else if (z != null) zoneText.text = z.name.ToUpperInvariant();
                if (g.Player.CurrentVehicle != null)
                {
                    Vehicle v = g.Player.CurrentVehicle;
                    speedPanel.SetActive(true);
                    if (footAmmo != null) footAmmo.text = "";
                    speedText.text = Mathf.RoundToInt(v.SpeedKmh).ToString("0");
                    gearText.text = v.Gear > 0 ? v.Gear.ToString("0") : (v.Gear < 0 ? "R" : "N");
                    if (crosshair != null) crosshair.SetActive(g.Player.VehicleAim);
                    weaponText.text = v.def != null ? v.def.name.ToUpperInvariant() : "ARAÇ";
                    float hp = v.maxHealth > 0f ? v.health / v.maxHealth * 100f : v.health;
                    ammoText.text = v.Burning ? "<color=#FF5030>ALEV ALDI · İN!</color>" : "KAPORTA  " + Mathf.CeilToInt(hp) + "%";
                    ammoText.color = hp > 55f ? UITheme.Good : hp > 25f ? UITheme.Amber : UITheme.Bad;
                    if (nitroFill != null)
                    {
                        nitroFill.anchorMax = new Vector2(v.Nitro01, 1f);
                        nitroFill.GetComponent<Image>().color = v.NitroActive ? UITheme.Cyan : UITheme.Violet;
                    }
                    if (nitroLabel != null) nitroLabel.color = v.NitroActive ? UITheme.Cyan : UITheme.Dim;
                }
                else
                {
                    speedPanel.SetActive(false);
                    crosshair.SetActive(!FpView.Scoped);
                    if (g.Player.Combat != null)
                    {
                        WeaponDef w = g.Player.Combat.Equipped;
                        // ammo is only shown while a gun is in hand
                        if (footAmmo != null)
                            footAmmo.text = w != null && w.cls != WeaponClass.Melee
                                ? w.name.ToUpperInvariant() + "   <color=#FFBB40>" + g.Player.Combat.MagazineAmmo + "</color> / " + g.Player.Combat.ReserveAmmo
                                : "";
                    }
                }
                MiniTex = minimap.texture;
                if (minimap.texture == null)
                {
                    if (g.City != null && g.City.MinimapRT != null) minimap.texture = g.City.MinimapRT;
                    else if (g.City != null && g.City.MapRT != null) minimap.texture = g.City.MapRT;
                }
            }
        }

        public void SetObjective(string kicker, string title, string progress)
        {
            if (objectiveGroup == null) return;
            objectiveGroup.gameObject.SetActive(!string.IsNullOrEmpty(title));
            objectiveKicker.text = kicker;
            objectiveTitle.text = title;
            objectiveProgress.text = progress;
            objectivePulse = 1f;
        }

        public void PulseObjective()
        {
            objectivePulse = 1.35f;
        }

        public void SetPrompt(string text)
        {
            if (promptPanel == null) return; if (StoryGuide.Asking) text = "";
            promptPanel.SetActive(!string.IsNullOrEmpty(text));
            promptText.text = PadSupport.Label(text ?? "");
        }

        public void SetVehicleMode(bool vehicle)
        {
            vehicleMode = vehicle;
            if (crosshair != null) crosshair.SetActive(false);
            if (!vehicle && speedPanel != null) speedPanel.SetActive(false);
        }

        public void RefreshWanted()
        {
            if (starsText == null || GameManager.I == null) return;
            int w = GameManager.I.Wanted;
            starsText.text = UIFactory.Stars(w);
            starsText.color = w >= 3 ? UITheme.Bad : w > 0 ? UITheme.Amber : new Color(1, 1, 1, 0.2f);
            // search mode: the police lost sight of you, the stars blink (faster as they are about to clear)
            if (w > 0 && GameManager.I.PoliceSearching)
            {
                float rate = Mathf.Lerp(1.5f, 5f, GameManager.I.SearchProgress);
                Color c = starsText.color;
                c.a = Mathf.Repeat(Time.unscaledTime * rate, 1f) < 0.5f ? 1f : 0.25f;
                starsText.color = c;
            }
        }

        /// <summary>
        /// Top-left help box (4.14): a dark see-through box with plain white text that grows with the text; the newest
        /// box sits on top, older ones slide down. Keys written as [E] / [Sağ tık] get a bright key highlight.
        /// </summary>
        public void Notify(string text, Color color)
        {
            if (noticeRoot == null || string.IsNullOrEmpty(text)) return;
            const float padX = 20f, padY = 14f; float W = 540f * Mathf.Clamp(Comfort.Text, 1f, 1.35f);
            RectTransform panel = UIFactory.Panel(noticeRoot, "Notice", new Color(0f, 0f, 0f, 0.74f), 4f);
            panel.anchorMin = new Vector2(0, 1); panel.anchorMax = new Vector2(0, 1);
            panel.pivot = new Vector2(0, 1);
            string rich = KeyCaps(text);
            Text t = UIFactory.Label(panel, "Text", rich, Mathf.RoundToInt(22 * Comfort.Text), Color.white, TextAnchor.UpperLeft);
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(padX, padY); t.rectTransform.offsetMax = new Vector2(-padX, -padY);
            TextGenerationSettings gs = t.GetGenerationSettings(new Vector2(W - padX * 2f, 0f));
            float textW = Mathf.Min(W - padX * 2f, t.cachedTextGeneratorForLayout.GetPreferredWidth(rich, t.GetGenerationSettings(Vector2.zero)) / t.pixelsPerUnit + 2f);
            gs = t.GetGenerationSettings(new Vector2(textW, 0f));
            float textH = t.cachedTextGeneratorForLayout.GetPreferredHeight(rich, gs) / t.pixelsPerUnit;
            float h = Mathf.Max(48f, textH + padY * 2f);
            panel.sizeDelta = new Vector2(textW + padX * 2f, h);
            float life = Mathf.Clamp(3.6f + text.Length * 0.035f, 4f, 8f);
            Notice n = new Notice { go = panel.gameObject, group = UIFactory.Group(panel.gameObject), text = t, life = life, total = life, y = 12f, h = h };
            panel.anchoredPosition = new Vector2(0, n.y);
            n.group.alpha = 0f;
            notices.Add(n);
            if (notices.Count > 4)
            {
                Notice old = notices[0];
                notices.RemoveAt(0);
                if (old.go != null) Destroy(old.go);
            }
        }

        static readonly System.Text.RegularExpressions.Regex KeyToken = new System.Text.RegularExpressions.Regex(@"\[([^\[\]<>]{1,14})\]");

        /// <summary>[E] → a bright key cap; everything else stays plain white.</summary>
        static string KeyCaps(string s)
        {
            return KeyToken.Replace(s, m => "<b><color=#FFD84A>[" + m.Groups[1].Value + "]</color></b>");
        }

        public void PulseMoney(bool gain)
        {
            moneyPulse = 1f;
            if (moneyText != null) moneyText.color = gain ? UITheme.Good : UITheme.Amber;
        }

        public void FlashDamage()
        {
            damageAlpha = 0.55f;
        }

        public void FlashLightning()
        {
            lightningAlpha = 0.6f;
        }

        public void ShowMissionComplete(string title, int money, int xp)
        {
            missionPanel.SetActive(true);
            missionTitle.text = "GÖREV TAMAMLANDI";
            missionTitle.color = UITheme.Good;
            missionSub.text = title.ToUpperInvariant() + "\n<color=#4EE38E>+" + UIFactory.Money(money) + "</color>    <color=#00E5FF>+" + xp + " XP</color>";
            missionTimer = 4.5f;
            UI3D.Play(missionPanel, new Vector3(85f, 0f, 0f), 0.6f, 1.5f);
            if (AudioManager.I != null) AudioManager.I.MissionDone();
        }

        public void ShowMissionFailed(string reason)
        {
            missionPanel.SetActive(true);
            missionTitle.text = "GÖREV BAŞARISIZ";
            missionTitle.color = UITheme.Bad;
            missionSub.text = reason;
            missionTimer = 4.5f;
            UI3D.Play(missionPanel, new Vector3(-85f, 0f, 0f), 0.6f, 1.5f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (modeText != null && modeText.text.Length > 0 && FunModes.Line().Length == 0) modeText.text = "";   // also while the phone is open
            if (damageImage != null)
            {
                damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, dt * 1.6f);
                damageImage.color = new Color(1, 1, 1, damageAlpha);
            }
            if (lightningImage != null)
            {
                lightningAlpha = Mathf.MoveTowards(lightningAlpha, 0f, dt * 3.5f);
                lightningImage.color = new Color(1, 1, 1, lightningAlpha);
            }
            if (moneyText != null)
            {
                moneyPulse = Mathf.MoveTowards(moneyPulse, 0f, dt * 2.4f);
                moneyText.rectTransform.localScale = Vector3.one * (1f + moneyPulse * 0.08f);
            }
            if (objectiveGroup != null)
            {
                objectivePulse = Mathf.MoveTowards(objectivePulse, 1f, dt * 3.5f);
                objectiveGroup.localScale = Vector3.one * (1f + (objectivePulse - 1f) * 0.12f);
            }
            if (missionPanel != null && missionPanel.activeSelf)
            {
                missionTimer -= dt;
                if (missionTimer <= 0f) missionPanel.SetActive(false);
            }
            UpdateNotices(dt);
            UpdateMinimapBlips(dt);
        }

        /// <summary>Police (blinking red/blue), helicopters and gang members on the minimap; off-range ones stick to its edge.</summary>
        void UpdateMinimapBlips(float dt)
        {
            if (minimapBlips == null || GameManager.I == null || GameManager.I.Player == null) return;
            float yaw = MiniYaw;
            float scale = minimapRect.rect.width * 0.5f / MiniRange;   // px per metre
            float hw = minimapRect.rect.width * 0.5f - 8f, hh = minimapRect.rect.height * 0.5f - 8f;
            Quaternion inv = Quaternion.Euler(0f, -yaw, 0f);
            // player arrow: sits below centre, points where the player/car faces relative to the view
            Transform pt = GameManager.I.Player.CurrentVehicle != null ? GameManager.I.Player.CurrentVehicle.transform : GameManager.I.Player.transform;
            minimapArrow.anchoredPosition = new Vector2(0f, -MiniAhead * scale);
            minimapArrow.localEulerAngles = new Vector3(0f, 0f, -(pt.eulerAngles.y - yaw));
            // north marker orbits the edge
            Vector3 nd = inv * Vector3.forward;
            Vector2 nv = new Vector2(nd.x, nd.z);
            nv *= Mathf.Min(hw / Mathf.Max(0.001f, Mathf.Abs(nv.x)), hh / Mathf.Max(0.001f, Mathf.Abs(nv.y)));
            minimapNorth.anchoredPosition = nv;
            if (minimapDist != null)
            {
                float km = Waypoint.Remaining / 1000f;
                minimapDist.text = Waypoint.HasTarget ? (km >= 1f ? km.ToString("0.0") + " km" : Mathf.RoundToInt(Waypoint.Remaining) + " m") : "";
            }
            blipTick -= dt;
            if (blipTick > 0f) return;
            blipTick = 0.1f;
            Vector3 pp = MapBlips.MapPos(GameManager.I.Player.transform.position, true);
            minimapBlips.Update(MapBlips.Gather(MiniRange * 0.7f), wp =>
            {
                Vector3 d = inv * new Vector3(wp.x - pp.x, 0f, wp.z - pp.z);
                Vector2 v = new Vector2(d.x, d.z - MiniAhead) * scale;
                float m = Mathf.Max(Mathf.Abs(v.x) / hw, Mathf.Abs(v.y) / hh);
                if (m > 2.4f) return null;   // far away: not shown
                if (m > 1f) v /= m;
                return (Vector2?)v;
            }, 11f);
        }

        /// <summary>View yaw the minimap follows (the gameplay camera's heading).</summary>
        public static float MiniYaw
        {
            get { Camera c = Camera.main; return c != null ? c.transform.eulerAngles.y : 0f; }
        }

        void UpdateNotices(float dt)
        {
            for (int i = notices.Count - 1; i >= 0; i--)
            {
                Notice n = notices[i];
                if (n.go == null) { notices.RemoveAt(i); continue; }
                n.life -= dt;
                if (n.life <= 0f) { Destroy(n.go); notices.RemoveAt(i); }
            }
            // newest on top: walk from the newest down, stacking by each box's own height
            float y = 0f;
            for (int i = notices.Count - 1; i >= 0; i--)
            {
                Notice n = notices[i];
                n.y = Mathf.Lerp(n.y, -y, 1f - Mathf.Exp(-12f * dt));
                RectTransform rt = n.go.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0, n.y);
                float fadeIn = Mathf.Clamp01((n.total - n.life) / 0.18f);
                n.group.alpha = Mathf.Min(fadeIn, Mathf.Clamp01(n.life / 0.4f));
                y += n.h + 8f;
            }
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
