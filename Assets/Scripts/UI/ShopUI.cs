using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public class ShopUI : MonoBehaviour
    {
        private CanvasGroup group;
        private ShopInstance shop;
        private Text title;
        private Text subtitle;
        private Text money;
        private Text footer;
        private RectTransform list, tabs, frame; string cat = "";

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Shop");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.6f);

            RectTransform panel = UIFactory.Panel(root, "Panel", new Color(0.015f, 0.025f, 0.04f, 0.98f), 22f);
            panel.anchorMin = new Vector2(0.5f, 0.5f); panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(980, 760);

            Text kicker = UIFactory.Label(panel, "Kicker", "WeeK VII  ·  ALIŞVERİŞ", 14, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(kicker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(42, -60), new Vector2(-42, -34));
            title = UIFactory.Label(panel, "Title", "MARKET", 36, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(40, -112), new Vector2(0, -62));
            subtitle = UIFactory.Label(panel, "Sub", "", 16, UITheme.Muted, TextAnchor.UpperLeft);
            SetRect(subtitle.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(42, -142), new Vector2(0, -114));
            money = UIFactory.Label(panel, "Money", "$0", 28, UITheme.Good, TextAnchor.UpperRight, UITheme.Display);
            SetRect(money.rectTransform, new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -104), new Vector2(-160, -66));
            Button close = UIFactory.Button(panel, "Close", "✕", Close, UITheme.Bad, 24);
            SetRect(close.GetComponent<RectTransform>(), new Vector2(0.9f, 1), new Vector2(0.97f, 1), new Vector2(0, -100), new Vector2(0, -64));

            Image line = UIFactory.Img(panel, "Line", UIFactory.White, new Color(1, 1, 1, 0.12f));
            SetRect(line.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -156), new Vector2(-40, -154));

            RectTransform scrollRoot = UIFactory.Rect(panel, "List", new Vector2(0, 0.08f), new Vector2(1, 1), new Vector2(40, 0), new Vector2(-40, -172));
            ScrollRect scroll; frame = scrollRoot; tabs = UIFactory.Rect(panel, "Tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -208), new Vector2(-40, -166));
            list = UIFactory.ScrollList(scrollRoot, "Scroll", out scroll);

            footer = UIFactory.Label(panel, "Footer", "", 14, UITheme.Dim, TextAnchor.MiddleLeft);
            SetRect(footer.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(42, 18), new Vector2(-42, 50));
            gameObject.SetActive(false);
        }

        public void Open(ShopInstance s)
        {
            shop = s; cat = "";
            if (GameManager.I != null) GameManager.I.OpenModal("shop");
            gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            title.text = s != null ? s.name : "DÜKKÂN";
            subtitle.text = s != null ? ShopKindName(s.kind) + "  ·  " + (string.IsNullOrEmpty(s.zone) ? "LOS ANGELES" : s.zone) : "";
            footer.text = "E / ESC  kapat     ·     Tüm alışverişler anında hesabına işlenir.";
            Refresh();
        }

        public void Close()
        {
            if (GameManager.I != null) GameManager.I.CloseModal();
            gameObject.SetActive(false);
        }

        public void QaTab(string c) { cat = c; Refresh(); }
        void Refresh()
        {
            UIFactory.Clear(list);
            if (GameManager.I != null) money.text = UIFactory.Money(GameManager.I.Money);
            if (shop == null || GameManager.I == null || GameManager.I.Economy == null) return;
            List<ShopItemDef> items = GameManager.I.Economy.GetShopItems(shop);
            List<string> cats = new List<string>(); foreach (ShopItemDef d in items) if (d.cat.Length > 0 && !cats.Contains(d.cat)) cats.Add(d.cat); UIFactory.Clear(tabs); if (cats.Count > 0 && !cats.Contains(cat)) cat = cats[0]; frame.offsetMax = new Vector2(-40, cats.Count > 1 ? -220 : -172);
            for (int i = 0; cats.Count > 1 && i < cats.Count; i++) { string c = cats[i]; Button b = UIFactory.Button(tabs, "Tab", c, () => { cat = c; Refresh(); }, c == cat ? UITheme.Pink : UITheme.Muted, 12); SetRect(b.GetComponent<RectTransform>(), new Vector2(i / (float)cats.Count, 0), new Vector2((i + 1f) / cats.Count, 1), new Vector2(2, 0), new Vector2(-2, 0)); }
            for (int i = 0; i < items.Count; i++)
            {
                ShopItemDef item = items[i]; if (cats.Count > 1 && item.cat != cat) continue;
                RectTransform row = UIFactory.Panel(list, "Item", new Color(0.05f, 0.07f, 0.1f, 0.95f), 12f);
                LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 78; le.minHeight = 78;
                Text name = UIFactory.Label(row, "Name", item.name, 18, item.color == default(Color) ? UITheme.White : item.color, TextAnchor.UpperLeft, UITheme.Display);
                SetRect(name.rectTransform, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(18, -38), new Vector2(0, -10));
                Text desc = UIFactory.Label(row, "Desc", item.description, 13, UITheme.Muted, TextAnchor.UpperLeft);
                SetRect(desc.rectTransform, new Vector2(0, 0), new Vector2(0.68f, 1), new Vector2(18, 8), new Vector2(0, -38));
                Text price = UIFactory.Label(row, "Price", UIFactory.Money(item.price), 18, UITheme.Amber, TextAnchor.MiddleRight, UITheme.Display);
                SetRect(price.rectTransform, new Vector2(0.62f, 0), new Vector2(0.8f, 1), new Vector2(0, 0), new Vector2(-8, 0));
                ShopItemDef it = item;
                Button buy = UIFactory.Button(row, "Buy", item.button ?? "SATIN AL", () =>
                {
                    if (GameManager.I == null || GameManager.I.Economy == null) return; if (it.kind == "car") { CarShop.Pick(shop, it); return; }
                    if (GameManager.I.Economy.BuyShopItem(shop, it))
                    {
                        if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f);
                        Refresh();
                    }
                    else if (GameManager.I != null) GameManager.I.Notify("Satın alınamadı: yetersiz para.", UITheme.Bad);
                }, UITheme.Cyan, 14);
                SetRect(buy.GetComponent<RectTransform>(), new Vector2(0.81f, 0.2f), new Vector2(0.97f, 0.8f), Vector2.zero, Vector2.zero);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        }

        string ShopKindName(ShopKind k)
        {
            switch (k)
            {
                case ShopKind.Market: return "24 SAAT MARKET";
                case ShopKind.Gunshop: return "SİLAH DÜKKÂNI";
                case ShopKind.Restaurant: return "RESTORAN";
                case ShopKind.Pharmacy: return "ECZANE";
                case ShopKind.Clothing: return "BUTİK";
                case ShopKind.Mechanic: return "TAMİRCİ";
                case ShopKind.CarDealer: return "OTO GALERİ";
                case ShopKind.Bar: return "BAR";
                case ShopKind.Cafe: return "KAFE";
                case ShopKind.Hospital: return "HASTANE";
                case ShopKind.Bank: return "BANKA";
                case ShopKind.Gym: return "SPOR SALONU";
                case ShopKind.Airport: return "HAVALİMANI";
                default: return k.ToString().ToUpperInvariant();
            }
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
