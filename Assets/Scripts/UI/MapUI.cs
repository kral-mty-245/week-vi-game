using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The full-screen pause map: a dark GPS-atlas render of the whole world with white place icons, and a legend in the
    /// top-right (player, home, then one row per kind of place). The selected row turns white and shows ‹ 1/3 › to step
    /// through every place of that kind; the map flies to it and Enter / a second click sets the route there.
    /// Zoom: wheel, + / -, PageUp/Down, pinch. Pan: drag or WASD. C centres on the player.
    /// </summary>
    public class MapUI : MonoBehaviour
    {
        class MapPointer : MonoBehaviour, IDragHandler, IScrollHandler, IPointerClickHandler
        {
            public MapUI map;
            public void OnDrag(PointerEventData e) { if (map != null && Input.touchCount < 2) map.PanPixels(e.delta); }
            public void OnScroll(PointerEventData e) { if (map != null) map.ZoomBy(1f + e.scrollDelta.y * 0.12f); }
            public void OnPointerClick(PointerEventData e) { if (map != null && !e.dragging) map.ClickAt(e); }
        }

        private CanvasGroup group;
        private RawImage mapImage, sea;
        readonly List<RectTransform> quarterRects = new List<RectTransform>();
        private RectTransform view;
        private RectTransform overlay;
        private RectTransform playerMarker, homeMarker, missionMarker, objectiveMarker, gangMarker, selRing;
        private Text zoneLabel, scaleText;
        private RectTransform scaleBar;
        private BlipPool blips;
        private readonly List<RectTransform> zoneRects = new List<RectTransform>();
        private readonly List<Vector2> zoneNorm = new List<Vector2>();

        private const float ViewSize = 1080f;   // pixels the whole map spans at zoom 1
        private float zoom = 3f;
        private Vector2 focus = new Vector2(0.5f, 0.5f);
        private Vector2 focusGoal; private bool flying;
        private float pinchPrev;
        private const float MinZoom = 0.9f, MaxZoom = 14f;

        static readonly Color Ink = new Color(0.04f, 0.045f, 0.05f, 1f);

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Map");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(13f / 255f, 16f / 255f, 20f / 255f, 1f);

            view = UIFactory.Rect(root, "View", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            sea = view.gameObject.AddComponent<RawImage>(); sea.color = new Color(0.10f, 0.20f, 0.27f, 1f);   // around the picture; also catches the mouse
            view.gameObject.AddComponent<RectMask2D>();
            MapPointer mp = view.gameObject.AddComponent<MapPointer>();
            mp.map = this;

            RectTransform paper = UIFactory.Rect(view, "Paper", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            mapImage = paper.gameObject.AddComponent<RawImage>(); mapImage.color = Color.white; mapImage.raycastTarget = false;
            overlay = UIFactory.Rect(view, "Overlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            for (int i = 0; i < GameData.Zones.Count; i++)
            {
                ZoneDef z = GameData.Zones[i];
                Text l = UIFactory.Label(overlay, "Zone", z.name.ToUpperInvariant(), 13, new Color(1, 1, 1, 0.38f), TextAnchor.MiddleCenter, UITheme.Display);
                l.raycastTarget = false;
                RectTransform lr = l.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(240, 22);
                zoneRects.Add(lr);
                zoneNorm.Add(WorldToMap(new Vector3(z.center.x, 0, z.center.y)));
            }

            for (int i = 0; i < NomiCity.QuarterNames.Length; i++)
            {
                Text l = UIFactory.Label(overlay, "Quarter", NomiCity.QuarterNames[i], 17, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, UITheme.Display); l.raycastTarget = false; l.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
                RectTransform lr = l.rectTransform; lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f); lr.sizeDelta = new Vector2(300, 26); l.gameObject.SetActive(false); quarterRects.Add(lr);
            }

            gangMarker = MakeIcon("Gang", "star", new Color(1f, 0.2f, 0.2f), 22f);
            blips = new BlipPool(overlay);
            objectiveMarker = MakeIcon("Objective", "dot", UITheme.Amber, 18f);
            missionMarker = MakeIcon("Mission", "star", UITheme.Pink, 24f);
            waypointMarker = MakeIcon("Waypoint", "dot", new Color(1f, 0.3f, 0.68f), 20f);
            homeMarker = MakeIcon("Home", "house", new Color(0.45f, 1f, 0.55f), 26f);
            Image ring = UIFactory.Img(overlay, "Sel", UIFactory.Circle, new Color(1f, 1f, 1f, 0.22f));
            ring.raycastTarget = false;
            selRing = ring.rectTransform;
            selRing.anchorMin = selRing.anchorMax = new Vector2(0.5f, 0.5f);
            playerMarker = MakeIcon("Player", "arrow", new Color(0.55f, 1f, 0.6f), 28f);

            Button close = UIFactory.Button(root, "Close", "KAPAT", Close, UITheme.Bad, 22);
            RectTransform cr = close.GetComponent<RectTransform>();
            cr.anchorMin = cr.anchorMax = new Vector2(0, 1); cr.pivot = new Vector2(0, 1);
            cr.sizeDelta = new Vector2(150, 62); cr.anchoredPosition = new Vector2(24, -24);

            RectTransform sr = UIFactory.Button(root, "Search", "YER ARA", Search, UITheme.Cyan, 22).GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = new Vector2(0, 1); sr.pivot = new Vector2(0, 1); sr.sizeDelta = new Vector2(170, 62); sr.anchoredPosition = new Vector2(188, -24);

            scaleBar = UIFactory.Img(root, "Scale", UIFactory.White, Color.white).rectTransform;
            scaleBar.anchorMin = scaleBar.anchorMax = new Vector2(0, 0); scaleBar.pivot = new Vector2(0, 0);
            scaleBar.anchoredPosition = new Vector2(30, 112); scaleBar.sizeDelta = new Vector2(200, 3);
            scaleText = UIFactory.Label(root, "ScaleT", "", 16, UITheme.White, TextAnchor.LowerLeft);
            SetRect(scaleText.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 118), new Vector2(330, 142));
            RectTransform zb = UIFactory.Panel(root, "ZoneBox", new Color(0, 0, 0, 0.72f), 4f);
            zb.anchorMin = zb.anchorMax = new Vector2(0, 0); zb.pivot = new Vector2(0, 0);
            zb.anchoredPosition = new Vector2(30, 52); zb.sizeDelta = new Vector2(300, 44);
            zoneLabel = UIFactory.Label(zb, "Zone", "", 20, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(zoneLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));

            RectTransform hb = UIFactory.Panel(root, "Hints", new Color(0, 0, 0, 0.72f), 4f);
            hb.anchorMin = hb.anchorMax = new Vector2(1, 0); hb.pivot = new Vector2(1, 0);
            hb.anchoredPosition = new Vector2(-30, 40); hb.sizeDelta = new Vector2(GInput.Mobile ? 560 : 1000, 44);
            Text ht = UIFactory.Label(hb, "T", GInput.Mobile
                ? "Yakınlaştır: iki parmak   ·   Kaydır: sürükle   ·   Listeye dokun"
                : "Yakınlaştır  <b>Tekerlek</b>     Seç  <b>↑ ↓</b>     Değiştir  <b>← →</b>     Rota  <b>Enter</b>     Merkez  <b>C</b>     İşaret kaydet  <b>F</b>     Kapat  <b>M</b>",
                16, UITheme.White, TextAnchor.MiddleCenter);
            SetRect(ht.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            if (GInput.Mobile)
            {
                Button plus = UIFactory.Button(root, "ZoomIn", "+", () => ZoomBy(1.5f), UITheme.Cyan, 34);
                PlaceButton(plus, new Vector2(-70, 250));
                Button minus = UIFactory.Button(root, "ZoomOut", "-", () => ZoomBy(1f / 1.5f), UITheme.Cyan, 34);
                PlaceButton(minus, new Vector2(-70, 172));
                Button center = UIFactory.Button(root, "Center", "●", CenterOnPlayer, UITheme.Pink, 30);
                PlaceButton(center, new Vector2(-70, 94));
                Button go = UIFactory.Button(root, "Go", "ROTA", () => RouteToSelection(), UITheme.Pink, 24);
                PlaceButton(go, new Vector2(-170, 94));
                PlaceButton(UIFactory.Button(root, "Mark", "İŞARET", MarkPlace, UITheme.Good, 20), new Vector2(-270, 94));
            }

            legendRoot = UIFactory.Rect(root, "Legend", new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            legendRoot.pivot = new Vector2(1, 1);
            legendRoot.anchoredPosition = new Vector2(-28, -24);
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ legend (places list)

        class Entry { public string label; public string icon; public Color color; public ShopKind kind; public int type; public List<Vector3> pos = new List<Vector3>(); public List<string> names = new List<string>(); public int idx; public List<MyPlaces.Place> own; }
        class Row { public RectTransform rt; public Image bg; public Text text; public Text pager; public Image icon; public Button prev, next; }

        RectTransform legendRoot;
        readonly List<Entry> entries = new List<Entry>();
        readonly List<Row> rows = new List<Row>();
        int sel;
        const int RowsShown = 18;
        const float RowH = 40f, RowGap = 4f;

        public static string KindIcon(ShopKind k)
        {
            switch (k)
            {
                case OrtakoyMap.MosqueKind: return "moon";
                case OrtakoyMap.ParkKind: return "tree"; case NomiCity.TransitKind: return "arrow";
                case NomiCity.SquareKind: return "dot";
                case ShopKind.Gunshop: return "gun";
                case ShopKind.Clothing: return "shirt";
                case ShopKind.Bank: case ShopKind.RealEstate: return "dollar";
                case ShopKind.Restaurant: case ShopKind.Cafe: case ShopKind.Burger: case ShopKind.Pizza: case ShopKind.Bar: case ShopKind.Market: case ShopKind.Greengrocer: case ShopKind.Bakkal: case ShopKind.Butcher: case ShopKind.Bakery: return "fork";
                case ShopKind.Hospital: case ShopKind.Pharmacy: return "cross";
                case ShopKind.Police: return "badge";
                case ShopKind.Apartment: return "house";
                case ShopKind.Salon: return "scissors";
                case ShopKind.Gas: return "fuel";
                case ShopKind.Airport: return "plane";
                case ShopKind.Marina: return "anchor";
                case ShopKind.Mechanic: return "wrench";
                case ShopKind.CarDealer: return "car";
                case ShopKind.Jeweler: return "diamond";
                case ShopKind.Music: case ShopKind.Casino: return "note";
                case ShopKind.Gym: return "dumbbell";
                case ShopKind.Hotel: return "bed";
                case ShopKind.Library: case ShopKind.School: return "book";
                case ShopKind.Tattoo: return "mask";
                default: return "star";
            }
        }

        public static Color KindColor(ShopKind k)
        {
            switch (k)
            {
                case OrtakoyMap.MosqueKind: return new Color(0.35f, 1f, 0.75f);
                case OrtakoyMap.ParkKind: return new Color(0.5f, 1f, 0.4f); case NomiCity.TransitKind: return new Color(0.25f, 0.65f, 1f);
                case NomiCity.SightKind: return new Color(1f, 0.85f, 0.3f); case NomiCity.SquareKind: return new Color(0.6f, 0.85f, 1f); case ShopKind.Marina: return new Color(0.45f, 0.8f, 1f);
                case ShopKind.Restaurant: case ShopKind.Cafe: case ShopKind.Burger: case ShopKind.Pizza: case ShopKind.Bar: case ShopKind.Bakery: return new Color(1f, 0.72f, 0.25f);
                case ShopKind.Market: case ShopKind.Bakkal: case ShopKind.Greengrocer: case ShopKind.Butcher: return new Color(0.45f, 0.95f, 0.5f);
                case ShopKind.Hospital: case ShopKind.Pharmacy: return new Color(1f, 0.4f, 0.4f);
                case ShopKind.Clothing: case ShopKind.Salon: case ShopKind.Florist: return new Color(1f, 0.6f, 0.85f);
                case ShopKind.Bank: case ShopKind.RealEstate: case ShopKind.Jeweler: return new Color(1f, 0.92f, 0.4f);
                case ShopKind.School: case ShopKind.Library: return new Color(0.5f, 0.8f, 1f);
                default: return Color.white;
            }
        }

        static string KindName(ShopKind k) { if (k == OrtakoyMap.MosqueKind) return "Camiler"; if (k == OrtakoyMap.ParkKind) return "Parklar"; if (k == NomiCity.SightKind) return "Görülecek yerler"; if (k == NomiCity.SquareKind) return "Meydanlar"; if (k == NomiCity.TransitKind) return "Metro ve teleferik"; string n; return GameData.ShopNames != null && GameData.ShopNames.TryGetValue(k, out n) ? n : k.ToString(); }

        void RebuildEntries()
        {
            entries.Clear();
            GameManager g = GameManager.I;
            Vector3 pp = g != null && g.Player != null ? g.Player.transform.position : Vector3.zero;
            Entry pl = new Entry { label = CharacterSwitch.ActiveName, icon = "arrow", color = new Color(0.55f, 1f, 0.6f), type = 0 };
            pl.pos.Add(pp); pl.names.Add(CharacterSwitch.ActiveName);
            entries.Add(pl);
            if (HomeManager.I != null && HomeManager.I.EntrancePos != Vector3.zero && OnMap(HomeManager.I.EntrancePos))
            {
                Entry h = new Entry { label = "Evim", icon = "house", color = new Color(0.45f, 1f, 0.55f), type = 1 };
                h.pos.Add(HomeManager.I.EntrancePos); h.names.Add("Evim");
                entries.Add(h);
            }
            Entry mine = null;
            foreach (MyPlaces.Place mp in MyPlaces.Here())
            {
                if (mine == null) { mine = new Entry { label = "İşaretlerim", icon = "star", color = new Color(1f, 0.85f, 0.25f), type = 4, own = new List<MyPlaces.Place>() }; entries.Add(mine); }
                mine.pos.Add(mp.pos); mine.names.Add(mp.name + (mp.by.Length > 0 ? " (" + mp.by + ")" : "")); mine.own.Add(mp);
            }
            Vector3 other;
            if (CharacterSwitch.OtherVisible(out other) && OnMap(other))
            {
                string on = CharacterSwitch.NameAt(1 - CharacterSwitch.ActiveIndex);
                Entry o = new Entry { label = on, icon = "arrow", color = new Color(1f, 0.45f, 0.8f), type = 3 };
                o.pos.Add(other); o.names.Add(on);
                entries.Add(o);
            }
            if (g != null && g.City != null)
            {
                Dictionary<ShopKind, Entry> byKind = new Dictionary<ShopKind, Entry>();
                foreach (ShopInstance s in Places)
                {
                    Entry e;
                    if (!byKind.TryGetValue(s.kind, out e))
                    {
                        e = new Entry { label = KindName(s.kind), icon = KindIcon(s.kind), color = Color.white, kind = s.kind, type = 2 };
                        byKind[s.kind] = e;
                    }
                    e.pos.Add(s.entrance); e.names.Add(s.name);
                }
                List<Entry> list = new List<Entry>(byKind.Values);
                list.Sort((a, b) => a.kind == NomiCity.TransitKind != (b.kind == NomiCity.TransitKind) ? (a.kind == NomiCity.TransitKind ? -1 : 1) : string.Compare(a.label, b.label, System.StringComparison.CurrentCulture));
                foreach (Entry e in list)
                {
                    // nearest first, so "1/n" is always the closest one
                    int[] order = new int[e.pos.Count];
                    for (int i = 0; i < order.Length; i++) order[i] = i;
                    Entry ce = e;
                    System.Array.Sort(order, (a, b) => (ce.pos[a] - pp).sqrMagnitude.CompareTo((ce.pos[b] - pp).sqrMagnitude));
                    List<Vector3> p2 = new List<Vector3>(); List<string> n2 = new List<string>();
                    foreach (int i in order) { p2.Add(e.pos[i]); n2.Add(e.names[i]); }
                    e.pos = p2; e.names = n2;
                    entries.Add(e);
                }
            }
            sel = Mathf.Clamp(sel, 0, entries.Count - 1);
        }

        Row MakeRow(int i)
        {
            Row r = new Row();
            r.rt = UIFactory.Rect(legendRoot, "Row" + i, new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            r.rt.pivot = new Vector2(1, 1);
            r.bg = r.rt.gameObject.AddComponent<Image>();
            r.bg.sprite = UIFactory.White;
            Button b = r.rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            int captured = i;
            b.onClick.AddListener(() => ClickRow(captured));
            r.icon = UIFactory.Img(r.rt, "Icon", PixelIcons.Get("dot"), Color.white);
            r.icon.raycastTarget = false;
            RectTransform ir = r.icon.rectTransform;
            ir.anchorMin = ir.anchorMax = new Vector2(1, 0.5f); ir.pivot = new Vector2(1, 0.5f);
            ir.sizeDelta = new Vector2(26, 22); ir.anchoredPosition = new Vector2(-10, 0);
            r.text = UIFactory.Label(r.rt, "T", "", 20, Color.white, TextAnchor.MiddleRight);
            r.text.raycastTarget = false;
            r.text.horizontalOverflow = HorizontalWrapMode.Overflow;
            r.text.rectTransform.anchorMin = new Vector2(0, 0); r.text.rectTransform.anchorMax = new Vector2(1, 1);
            r.pager = UIFactory.Label(r.rt, "P", "", 20, Ink, TextAnchor.MiddleCenter);
            r.pager.raycastTarget = false;
            r.pager.rectTransform.anchorMin = r.pager.rectTransform.anchorMax = new Vector2(1, 0.5f);
            r.pager.rectTransform.pivot = new Vector2(1, 0.5f);
            r.pager.rectTransform.sizeDelta = new Vector2(52, 30);
            r.prev = ArrowBtn(r.rt, "‹", () => Step(-1));
            r.next = ArrowBtn(r.rt, "›", () => Step(1));
            return r;
        }

        Button ArrowBtn(RectTransform parent, string s, System.Action a)
        {
            RectTransform br = UIFactory.Rect(parent, "Arrow" + s, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
            br.pivot = new Vector2(1, 0.5f); br.sizeDelta = new Vector2(26, 36);
            Image hit = br.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            Button b = br.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => a());
            Text t = UIFactory.Label(br, "T", s, 30, Ink, TextAnchor.MiddleCenter, UITheme.Display);
            t.raycastTarget = false;
            SetRect(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 2), Vector2.zero);
            return b;
        }

        int FirstShown() { return Mathf.Clamp(sel - RowsShown / 2, 0, Mathf.Max(0, entries.Count - RowsShown)); }

        void LayoutRows()
        {
            int first = FirstShown();
            int shown = Mathf.Min(RowsShown, entries.Count);
            while (rows.Count < shown) rows.Add(MakeRow(rows.Count));
            for (int k = 0; k < rows.Count; k++)
            {
                Row r = rows[k];
                int ei = first + k;
                bool on = k < shown && ei < entries.Count;
                r.rt.gameObject.SetActive(on);
                if (!on) continue;
                Entry e = entries[ei];
                bool s = ei == sel;
                r.text.text = s && e.own != null ? e.names[Mathf.Clamp(e.idx, 0, e.names.Count - 1)] : e.label;
                r.text.color = s ? Ink : new Color(0.93f, 0.94f, 0.95f);
                r.icon.sprite = PixelIcons.Get(e.icon);
                r.icon.color = s ? Ink : e.color;
                r.bg.color = s ? new Color(0.95f, 0.95f, 0.96f, 0.98f) : new Color(0.02f, 0.025f, 0.03f, 0.78f);
                bool pager = s && e.pos.Count > 1;
                r.pager.gameObject.SetActive(pager);
                r.prev.gameObject.SetActive(pager);
                r.next.gameObject.SetActive(pager);
                float right = 46f;
                if (pager)
                {
                    r.pager.text = (e.idx + 1) + "/" + e.pos.Count;
                    r.next.GetComponent<RectTransform>().anchoredPosition = new Vector2(-right, 0); right += 26f;
                    r.pager.rectTransform.anchoredPosition = new Vector2(-right, 0); right += 52f;
                    r.prev.GetComponent<RectTransform>().anchoredPosition = new Vector2(-right, 0); right += 30f;
                }
                r.text.rectTransform.offsetMin = new Vector2(14, 0);
                r.text.rectTransform.offsetMax = new Vector2(-right, 0);
                float w = r.text.preferredWidth + right + 24f;
                r.rt.sizeDelta = new Vector2(w, RowH);
                r.rt.anchoredPosition = new Vector2(0, -k * (RowH + RowGap));
            }
        }

        void ClickRow(int rowIndex)
        {
            int ei = FirstShown() + rowIndex;
            if (ei == sel) { RouteToSelection(); return; }
            Select(ei);
        }

        // 7.10: a place by its name
        static string Plain(string s) { System.Text.StringBuilder b = new System.Text.StringBuilder(); foreach (char c in (s ?? "").ToLower(new System.Globalization.CultureInfo("tr-TR"))) b.Append(c == 'ı' ? 'i' : c == 'ş' ? 's' : c == 'ğ' ? 'g' : c == 'ü' || c == 'û' ? 'u' : c == 'ö' ? 'o' : c == 'ç' ? 'c' : c == 'â' ? 'a' : c == 'î' ? 'i' : c); return b.ToString(); }
        void Search() { OverlayDialog.Show("YER ARA", "Gitmek istediğin yerin adını yaz (örnek: hastane, market, metro).", "Yer adı...", "", new OverlayDialog.Choice("BUL", UITheme.Good, () => { string s = OverlayDialog.InputText; OverlayDialog.Close(); Find(s); }), new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, () => OverlayDialog.Close())); }
        public bool Find(string what)
        {
            string s = Plain(what.Trim()); if (s.Length == 0) return false; Vector3 me = GameManager.I.Player.transform.position; int best = -1, at = 0, hits = 0; float bd = 1e9f; for (int i = 0; i < entries.Count; i++) { Entry e = entries[i]; if (e.type == 0) continue; bool kind = Plain(e.label).Contains(s); for (int k = 0; k < e.pos.Count; k++) { bool name = k < e.names.Count && Plain(e.names[k]).Contains(s); if (!kind && !name) continue; hits++; float d = (e.pos[k] - me).magnitude + (name ? 0f : 400f); if (d < bd) { bd = d; best = i; at = k; } } }
            if (best < 0) { GameManager.I.Notify("\"" + what.Trim() + "\" bulunamadı.", UITheme.Bad); return false; } entries[best].idx = at; Select(best); RouteToSelection(); if (hits > 1) GameManager.I.Notify(hits + " sonuç var, en yakını seçildi.", UITheme.Muted); return true;
        }

        void Select(int i)
        {
            if (entries.Count == 0) return;
            sel = (i + entries.Count) % entries.Count;
            FlyToSelection();
        }

        void Step(int d)
        {
            if (entries.Count == 0) return;
            Entry e = entries[sel];
            if (e.pos.Count < 2) return;
            e.idx = (e.idx + d + e.pos.Count) % e.pos.Count;
            FlyToSelection();
        }

        Vector3 SelectedPos()
        {
            Entry e = entries[sel];
            if (e.type == 0 && GameManager.I != null && GameManager.I.Player != null) return GameManager.I.Player.transform.position;
            return e.pos[Mathf.Clamp(e.idx, 0, e.pos.Count - 1)];
        }

        void FlyToSelection()
        {
            if (entries.Count == 0) return;
            focusGoal = WorldToMap(SelectedPos());
            flying = true;
            if (zoom < 3f) zoom = 3f;
        }

        void RouteToSelection()
        {
            if (entries.Count == 0) return;
            Entry e = entries[sel];
            if (e.type == 0) { CenterOnPlayer(); return; }
            Vector3 target = SelectedPos();
            Waypoint.Set(target);
            if (GameManager.I != null)
            {
                float m = GameManager.I.Player != null ? Vector3.Distance(GameManager.I.Player.transform.position, target) : 0f;
                GameManager.I.Notify("Rota: " + e.names[Mathf.Clamp(e.idx, 0, e.names.Count - 1)] + "  ·  " + (m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m) + " m"), new Color(1f, 0.3f, 0.68f));
            }
        }

        // ------------------------------------------------------------------ place icons on the map

        readonly List<Image> shopIcons = new List<Image>();
        readonly List<Text> shopNames = new List<Text>();
        static List<ShopInstance> Places { get { return NomiCity.On ? NomiCity.MapPlaces : OrtakoyMap.PlayerInside ? OrtakoyMap.I.MapPlaces : GameManager.I.City.MapPlaces; } }

        /// <summary>Ortaköy and NOMI City: coloured icons with names.</summary>
        static bool Named { get { return NomiCity.On || OrtakoyMap.PlayerInside; } }
        /// <summary>Is this place on the map that is open now? (the cities lie far apart in the same world)</summary>
        static bool OnMap(Vector3 p) { p = MapBlips.MapPos(p); float h = CityGenerator.MapHalfNow * 1.02f; return Mathf.Abs(p.x - CityGenerator.MapCenterNow.x) < h && Mathf.Abs(p.z - CityGenerator.MapCenterNow.y) < h; }

        void UpdateShopIcons()
        {
            if (GameManager.I == null || GameManager.I.City == null) return;
            List<ShopInstance> shops = Places;
            for (int i = shops.Count; i < shopIcons.Count; i++) shopIcons[i].gameObject.SetActive(false);
            bool names = NomiCity.On && zoom >= 2f || OrtakoyMap.PlayerInside && zoom >= 6.5f;
            float limX = view.rect.width * 0.5f + 20f, limY = view.rect.height * 0.5f + 20f;
            float sz = Mathf.Lerp(16f, 26f, Mathf.InverseLerp(1.5f, 8f, zoom));
            bool hasKind = entries.Count > 0 && entries[sel].type == 2;
            ShopKind selKind = hasKind ? entries[sel].kind : ShopKind.Market;
            for (int i = 0; i < shops.Count; i++)
            {
                while (shopIcons.Count <= i)
                {
                    Image img = UIFactory.Img(overlay, "Shop", PixelIcons.Get("dot"), Color.white);
                    img.raycastTarget = false;
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    Outline o = img.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(1.5f, -1.5f);
                    img.transform.SetSiblingIndex(0);
                    shopIcons.Add(img);
                    Text nt = UIFactory.Label(img.rectTransform, "Name", "", 18, UITheme.White, TextAnchor.UpperCenter);
                    nt.raycastTarget = false; nt.horizontalOverflow = HorizontalWrapMode.Overflow; nt.verticalOverflow = VerticalWrapMode.Overflow;
                    nt.rectTransform.anchorMin = nt.rectTransform.anchorMax = new Vector2(0.5f, 0f); nt.rectTransform.pivot = new Vector2(0.5f, 1f); nt.rectTransform.anchoredPosition = new Vector2(0f, -1f); nt.rectTransform.sizeDelta = new Vector2(200f, 18f);
                    nt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f); nt.gameObject.SetActive(false); shopNames.Add(nt);
                }
                Vector2 v = ToView(WorldToMap(shops[i].entrance));
                bool hl = hasKind && shops[i].kind == selKind;
                // far out, only landmarks and the selected kind keep their icon so the city doesn't drown in symbols
                bool show = zoom >= (OrtakoyMap.PlayerInside ? 1.6f : 2.2f) || shops[i].landmark || hl;
                bool on = show && Mathf.Abs(v.x) < limX && Mathf.Abs(v.y) < limY;
                shopIcons[i].gameObject.SetActive(on);
                if (!on) continue;
                shopIcons[i].sprite = PixelIcons.Get(KindIcon(shops[i].kind));
                shopIcons[i].rectTransform.anchoredPosition = v;
                if (Named) { Color kc = KindColor(shops[i].kind); kc.a = hasKind && !hl ? 0.55f : 1f; shopIcons[i].color = kc; }
                else shopIcons[i].color = hl ? Color.white : new Color(0.92f, 0.93f, 0.95f, hasKind ? 0.5f : 1f);
                float s = (hl ? sz * 1.2f : sz) * (Named ? 1.3f : 1f);
                shopIcons[i].rectTransform.sizeDelta = new Vector2(s, s * 12f / 14f);
                Text nm = shopNames[i]; bool say = names || (Named && hl && zoom >= 2.5f) || shops[i].kind == NomiCity.TransitKind;
                if (nm.gameObject.activeSelf != say) nm.gameObject.SetActive(say);
                if (say && nm.text != shops[i].name) nm.text = shops[i].name;
            }
        }

        RectTransform waypointMarker;
        readonly List<RectTransform> routeSegs = new List<RectTransform>();

        /// <summary>A click on the map sets the waypoint there (on the waypoint: removes it; on an icon: picks that place).</summary>
        public void ClickAt(PointerEventData e)
        {
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, e.pressEventCamera, out lp)) return;
            lp -= view.rect.center;
            if (Waypoint.Has && Vector2.Distance(ToView(WorldToMap(Waypoint.Target)), lp) < 16f) { Waypoint.Clear(); return; }
            if (TryPickShopAt(lp)) return;
            Vector2 norm = focus + lp / (ViewSize * zoom);
            float half = CityGenerator.MapHalfNow;
            Vector3 w = new Vector3(Mathf.LerpUnclamped(CityGenerator.MapCenterNow.x - half, CityGenerator.MapCenterNow.x + half, norm.x), 0f,
                                    Mathf.LerpUnclamped(CityGenerator.MapCenterNow.y - half, CityGenerator.MapCenterNow.y + half, norm.y));
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null) w.y = OrtakoyMap.I.WorldHeight(w);
            Waypoint.Set(w);
        }

        bool TryPickShopAt(Vector2 lp)
        {
            if (GameManager.I == null || GameManager.I.City == null) return false;
            ShopInstance best = null; float bd = 16f;
            foreach (ShopInstance s in Places)
            {
                float d = Vector2.Distance(ToView(WorldToMap(s.entrance)), lp);
                if (d < bd) { bd = d; best = s; }
            }
            if (best == null) return false;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].type == 2 && entries[i].kind == best.kind)
                {
                    sel = i;
                    entries[i].idx = Mathf.Max(0, entries[i].names.IndexOf(best.name));
                    RouteToSelection();
                    return true;
                }
            Waypoint.Set(best.entrance);
            return true;
        }

        void DrawRoute()
        {
            List<Vector3> r = Waypoint.Has ? Waypoint.Route : null;
            int used = 0;
            if (r != null)
                for (int i = 0; i + 1 < r.Count; i++)
                {
                    Vector2 a = ToView(WorldToMap(r[i])), b = ToView(WorldToMap(r[i + 1]));
                    float len = Vector2.Distance(a, b); if (len < 0.5f) continue;
                    while (routeSegs.Count <= used)
                    {
                        Image img = UIFactory.Img(overlay, "RouteSeg", UIFactory.White, new Color(1f, 0.3f, 0.68f, 0.95f));
                        img.raycastTarget = false;
                        RectTransform rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
                        rt.SetSiblingIndex(0);
                        routeSegs.Add(rt);
                    }
                    RectTransform s = routeSegs[used++];
                    s.gameObject.SetActive(true);
                    s.anchoredPosition = a;
                    s.sizeDelta = new Vector2(len + 2f, Mathf.Clamp(2.4f * zoom, 3f, 9f));
                    s.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                }
            for (int i = used; i < routeSegs.Count; i++) if (routeSegs[i].gameObject.activeSelf) routeSegs[i].gameObject.SetActive(false);
            waypointMarker.gameObject.SetActive(Waypoint.Has);
            if (Waypoint.Has) waypointMarker.anchoredPosition = ToView(WorldToMap(Waypoint.Target));
        }

        RectTransform MakeIcon(string name, string icon, Color color, float size)
        {
            Image img = UIFactory.Img(overlay, name, PixelIcons.Get(icon), color);
            img.raycastTarget = false;
            Outline o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(1.5f, -1.5f);
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size * 12f / 14f);
            return rt;
        }

        static void PlaceButton(Button b, Vector2 pos)
        {
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(1, 0);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(84, 66);
            r.anchoredPosition = pos;
        }

        public void Open()
        {
            if (GameManager.I != null) GameManager.I.OpenModal("map");
            gameObject.SetActive(true);
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            if (GameManager.I != null && GameManager.I.City != null)
                mapImage.texture = GameManager.I.City.MapTex;
            zoom = 3f;
            sel = 0;
            RebuildEntries();
            CenterOnPlayer();
            Update();
        }

        public void Close()
        {
            PlaceBox.Hide();
            if (GameManager.I != null) GameManager.I.CloseModal();
            gameObject.SetActive(false);
        }

        private readonly List<Text> friendNames = new List<Text>();

        void UpdateFriendNames()
        {
            int used = 0;
            GameManager g = GameManager.I;
            if (g != null && g.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession)
            {
                foreach (RemotePlayer rp in NetSession.I.Remotes)
                {
                    if (rp == null || !rp.HasState || rp.Watching || OnlineFun.Hidden(rp.Id)) continue;
                    while (friendNames.Count <= used)
                    {
                        Text t = UIFactory.Label(overlay, "FriendName", "", 16, new Color(0.45f, 1f, 0.55f), TextAnchor.MiddleLeft, UITheme.Display);
                        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        t.rectTransform.pivot = new Vector2(0f, 0.5f);
                        t.rectTransform.sizeDelta = new Vector2(240, 26);
                        friendNames.Add(t);
                    }
                    Text label = friendNames[used++];
                    label.gameObject.SetActive(true);
                    label.color = new Color(0.45f, 1f, 0.55f); label.text = rp.DisplayName.Split('#')[0];
                    label.rectTransform.anchoredPosition = ToView(WorldToMap(rp.transform.position)) + new Vector2(14f, 0f);
                }
            }
            foreach (MyPlaces.Place mp in MyPlaces.Here())
            {
                if (mp.car == 0) continue; while (friendNames.Count <= used) { Text t = UIFactory.Label(overlay, "FriendName", "", 16, Color.white, TextAnchor.MiddleLeft, UITheme.Display); t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); t.rectTransform.pivot = new Vector2(0f, 0.5f); t.rectTransform.sizeDelta = new Vector2(420, 26); friendNames.Add(t); }
                Text l = friendNames[used++]; l.gameObject.SetActive(true); l.text = mp.name; l.color = mp.car == 1 ? new Color(0.45f, 0.93f, 1f) : new Color(1f, 0.7f, 0.35f); l.rectTransform.sizeDelta = new Vector2(420, 26); l.rectTransform.anchoredPosition = ToView(WorldToMap(mp.pos)) + new Vector2(16f, 0f);
            }
            for (int i = used; i < friendNames.Count; i++) if (friendNames[i].gameObject.activeSelf) friendNames[i].gameObject.SetActive(false);
        }

        Vector2 WorldToMap(Vector3 p)
        {
            p = MapBlips.MapPos(p, GameManager.I != null && GameManager.I.Player != null && (p - GameManager.I.Player.transform.position).sqrMagnitude < 0.01f);
            float half = CityGenerator.MapHalfNow;
            float x = (p.x - CityGenerator.MapCenterNow.x) / (2f * half) + 0.5f;   // not clamped: what is off the map must not line up along its edge
            float y = (p.z - CityGenerator.MapCenterNow.y) / (2f * half) + 0.5f;
            return new Vector2(x, y);
        }

        // ------------------------------------------------------------------ zoom / pan

        public void ZoomBy(float factor) { zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom); ClampFocus(); }

        /// <summary>QA only: show a given world position at a given zoom.</summary>
        public void QaView(float z, Vector3 world)
        {
            zoom = Mathf.Clamp(z, MinZoom, MaxZoom);
            focus = WorldToMap(world);
            flying = false;
            ClampFocus();
        }

        /// <summary>QA only: select a legend row and step its pager.</summary>
        public void QaSelect(int row, int step)
        {
            Select(row);
            for (int i = 0; i < step; i++) Step(1);
        }

        public void PanPixels(Vector2 delta)
        {
            flying = false;
            focus -= delta / (ViewSize * zoom);
            ClampFocus();
        }

        public void CenterOnPlayer()
        {
            if (GameManager.I != null && GameManager.I.Player != null) focus = WorldToMap(GameManager.I.Player.transform.position);
            flying = false;
            ClampFocus();
        }

        void ClampFocus() { focus.x = Mathf.Clamp01(focus.x); focus.y = Mathf.Clamp01(focus.y); }

        Vector2 ToView(Vector2 norm) { return (norm - focus) * (ViewSize * zoom); }

        /// <summary>F / the button: the chosen own place is changed, otherwise a new one where the waypoint (or the player) is.</summary>
        public void MarkPlace()
        {
            Entry e = entries.Count > 0 ? entries[sel] : null; MyPlaces.Place p = e != null && e.own != null ? e.own[Mathf.Clamp(e.idx, 0, e.own.Count - 1)] : null;
            PlaceBox.Show(transform, Waypoint.Has && (p == null || (Waypoint.Target - p.pos).sqrMagnitude > 4f) ? null : p, Waypoint.Has ? Waypoint.Target : MapBlips.MapPos(GameManager.I.Player.transform.position, true));
        }
        public void PlacesChanged() { sel = 0; RebuildEntries(); for (int i = 0; i < entries.Count; i++) if (entries[i].own != null) { sel = i; entries[i].idx = entries[i].pos.Count - 1; } }

        void HandleInput()
        {
            if (PlaceBox.Open || OverlayDialog.IsOpen) return;
            float dt = Time.unscaledDeltaTime;
            if (GInput.GetKey(KeyCode.Equals) || GInput.GetKey(KeyCode.KeypadPlus) || GInput.GetKey(KeyCode.PageUp)) ZoomBy(Mathf.Pow(2.2f, dt));
            if (GInput.GetKey(KeyCode.Minus) || GInput.GetKey(KeyCode.KeypadMinus) || GInput.GetKey(KeyCode.PageDown)) ZoomBy(Mathf.Pow(2.2f, -dt));
            float scroll = GInput.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) ZoomBy(1f + scroll * 0.12f);
            Vector2 pan = Vector2.zero;
            if (GInput.GetKey(KeyCode.A)) pan.x -= 1f;
            if (GInput.GetKey(KeyCode.D)) pan.x += 1f;
            if (GInput.GetKey(KeyCode.W)) pan.y += 1f;
            if (GInput.GetKey(KeyCode.S)) pan.y -= 1f;
            if (pan.sqrMagnitude > 0.01f)
            {
                flying = false;
                focus += pan.normalized * dt * 0.42f / zoom;
                ClampFocus();
            }
            if (GInput.GetKeyDown(KeyCode.UpArrow)) Select(sel - 1);
            if (GInput.GetKeyDown(KeyCode.DownArrow)) Select(sel + 1);
            if (GInput.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
            if (GInput.GetKeyDown(KeyCode.RightArrow)) Step(1);
            if (GInput.GetKeyDown(KeyCode.Return) || GInput.GetKeyDown(KeyCode.KeypadEnter)) RouteToSelection();
            if (GInput.GetKeyDown(KeyCode.C)) CenterOnPlayer();
            if (GInput.GetKeyDown(KeyCode.F)) MarkPlace();
            if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (pinchPrev > 1f) ZoomBy(d / pinchPrev);
                pinchPrev = d;
            }
            else pinchPrev = 0f;
        }

        static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");
        static Vector2 Clamp01(Vector2 v) { return new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y)); }
        void Update()
        {
            if (GameManager.I == null) return;
            HandleInput();
            float dt = Time.unscaledDeltaTime;
            if (flying)
            {
                focus = Vector2.Lerp(focus, focusGoal, 1f - Mathf.Exp(-9f * dt));
                if ((focus - focusGoal).sqrMagnitude < 1e-8f) flying = false;
            }

            float S = ViewSize * zoom;
            mapImage.rectTransform.anchoredPosition = ToView(new Vector2(0.5f, 0.5f)); mapImage.rectTransform.sizeDelta = new Vector2(S, S);

            bool ortakoy = Named, nomi = NomiCity.On;
            for (int i = 0; i < quarterRects.Count; i++) { if (quarterRects[i].gameObject.activeSelf != (nomi && zoom < 6f)) quarterRects[i].gameObject.SetActive(nomi && zoom < 6f); if (nomi) quarterRects[i].anchoredPosition = ToView(WorldToMap(NomiCity.QuarterAt(i))); }
            for (int i = 0; i < zoneRects.Count; i++) { zoneRects[i].gameObject.SetActive(!ortakoy && zoom < 6f); zoneRects[i].anchoredPosition = ToView(zoneNorm[i]); }
            gangMarker.gameObject.SetActive(!ortakoy);
            gangMarker.anchoredPosition = ToView(WorldToMap(CityGenerator.GangCenter));
            DrawRoute();

            GameManager g = GameManager.I;
            if (g.Player != null)
            {
                playerMarker.anchoredPosition = ToView(Clamp01(WorldToMap(g.Player.transform.position)));
                Transform pt = g.Player.CurrentVehicle != null ? g.Player.CurrentVehicle.transform : g.Player.transform;
                playerMarker.localRotation = Quaternion.Euler(0, 0, -pt.eulerAngles.y);
                ZoneDef z = GameData.ZoneAt(MapBlips.MapPos(g.Player.transform.position, true));
                if (nomi) zoneLabel.text = NomiCity.Zone(g.Player.transform.position).ToUpper(Tr); else if (ortakoy) zoneLabel.text = "ORTAKÖY  ·  İSTANBUL";
                else if (z != null) zoneLabel.text = z.name.ToUpperInvariant();
            }
            bool home = HomeManager.I != null && HomeManager.I.EntrancePos != Vector3.zero && !ortakoy;
            homeMarker.gameObject.SetActive(home);
            if (home) homeMarker.anchoredPosition = ToView(WorldToMap(HomeManager.I.EntrancePos));
            MissionSystem ms = g.Missions;
            missionMarker.gameObject.SetActive(ms != null && ms.HasStartMarker && OnMap(ms.StartMarker));
            if (ms != null && ms.HasStartMarker) missionMarker.anchoredPosition = ToView(WorldToMap(ms.StartMarker));
            objectiveMarker.gameObject.SetActive(ms != null && ms.HasObjectiveMarker && OnMap(ms.ObjectiveMarker));
            if (ms != null && ms.HasObjectiveMarker) objectiveMarker.anchoredPosition = ToView(WorldToMap(ms.ObjectiveMarker));

            if (entries.Count == 0) RebuildEntries();
            UpdateShopIcons();
            blips.Update(MapBlips.Gather(), wp => OnMap(wp) ? (Vector2?)ToView(WorldToMap(wp)) : null, 13f);
            UpdateFriendNames();
            LayoutRows();

            if (entries.Count > 0 && entries[sel].type != 0)
            {
                selRing.gameObject.SetActive(true);
                selRing.anchoredPosition = ToView(WorldToMap(SelectedPos()));
                float s = 34f + Mathf.Sin(Time.unscaledTime * 5f) * 5f;
                selRing.sizeDelta = new Vector2(s, s);
            }
            else selRing.gameObject.SetActive(false);

            float mPerPx = CityGenerator.MapHalfNow * 2f / S;
            float metres = 200f * mPerPx;
            scaleText.text = "0" + new string(' ', 50) + (metres >= 1000f ? (metres / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(metres) + " m");
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
