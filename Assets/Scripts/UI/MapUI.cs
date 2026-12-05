using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The full map: the whole world (city, big beach, far island, the gang base in the west) with real zoom and panning.
    /// Zoom: mouse wheel, + / -, pinch or the on-screen buttons. Pan: drag, WASD / arrows or the left stick. C or the
    /// centre button jumps back to the player. Police, helicopters and gang members are live markers.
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
        private RawImage mapImage;
        private RectTransform view;      // the square viewport (masked)
        private RectTransform overlay;   // markers live here, positioned in viewport pixels
        private RectTransform playerMarker;
        private RectTransform missionMarker;
        private RectTransform objectiveMarker;
        private RectTransform gangMarker;
        private Text info;
        private Text zoneLabel;
        private Text zoomLabel;
        private BlipPool blips;
        private readonly List<RectTransform> zoneRects = new List<RectTransform>();
        private readonly List<Vector2> zoneNorm = new List<Vector2>();

        private const float ViewSize = 780f;
        private float zoom = 3f;
        private Vector2 focus = new Vector2(0.5f, 0.5f);
        private float pinchPrev;
        private const float MinZoom = 1f, MaxZoom = 12f;

        public void Build(Transform canvas)
        {
            RectTransform root = UIFactory.Full(canvas, "Map");
            group = root.gameObject.AddComponent<CanvasGroup>();
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.005f, 0.008f, 0.015f, 0.97f);

            Text title = UIFactory.Label(root, "Title", "WeeK VI  ·  HARİTA", 38, UITheme.White, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(56, -106), new Vector2(0, -44));
            Text sub = UIFactory.Label(root, "Sub", GInput.Mobile
                ? "yakınlaştır: iki parmak / + -     ·     kaydır: sürükle     ·     ● merkez"
                : "M / ESC  kapat   ·   tekerlek / + -  yakınlaştır   ·   sürükle / WASD  kaydır   ·   C  merkez", 14, UITheme.Muted, TextAnchor.UpperLeft);
            SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(0.8f, 1), new Vector2(58, -132), new Vector2(0, -108));

            RectTransform frame = UIFactory.Panel(root, "Frame", new Color(0.02f, 0.03f, 0.05f, 1f), 10f);
            frame.anchorMin = new Vector2(0.5f, 0.5f); frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(ViewSize + 20f, ViewSize + 20f);
            frame.anchoredPosition = new Vector2(-130, -40);

            view = UIFactory.Rect(frame, "View", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            view.sizeDelta = new Vector2(ViewSize, ViewSize);
            view.anchoredPosition = Vector2.zero;
            mapImage = view.gameObject.AddComponent<RawImage>();
            mapImage.color = Color.white;
            view.gameObject.AddComponent<RectMask2D>();
            MapPointer mp = view.gameObject.AddComponent<MapPointer>();
            mp.map = this;

            overlay = UIFactory.Rect(view, "Overlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            overlay.sizeDelta = new Vector2(ViewSize, ViewSize);

            for (int i = 0; i < GameData.Zones.Count; i++)
            {
                ZoneDef z = GameData.Zones[i];
                Text l = UIFactory.Label(overlay, "Zone", z.name.ToUpperInvariant(), 12, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter, UITheme.Display);
                l.raycastTarget = false;
                RectTransform lr = l.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(220, 22);
                zoneRects.Add(lr);
                zoneNorm.Add(WorldToMap(new Vector3(z.center.x, 0, z.center.y)));
            }

            // fixed landmarks and live markers
            gangMarker = MakeMarker("Gang", UIFactory.White, new Color(1f, 0.1f, 0.12f), 15f);
            blips = new BlipPool(overlay);
            objectiveMarker = MakeMarker("Objective", UIFactory.Circle, UITheme.Amber, 16f);
            missionMarker = MakeMarker("Mission", UIFactory.Circle, UITheme.Pink, 18f);
            waypointMarker = MakeMarker("Waypoint", UIFactory.Circle, new Color(0.72f, 0.35f, 1f), 20f);
            playerMarker = MakeMarker("Player", UIFactory.Circle, UITheme.Cyan, 17f);

            // zoom buttons
            Button plus = UIFactory.Button(root, "ZoomIn", "+", () => ZoomBy(1.5f), UITheme.Cyan, 34);
            PlaceButton(plus, new Vector2(-48, 250));
            Button minus = UIFactory.Button(root, "ZoomOut", "-", () => ZoomBy(1f / 1.5f), UITheme.Cyan, 34);
            PlaceButton(minus, new Vector2(-48, 170));
            Button center = UIFactory.Button(root, "Center", "●", CenterOnPlayer, UITheme.Pink, 30);
            PlaceButton(center, new Vector2(-48, 90));
            // a real close button: on phones the touch layer's GERİ pill sits under this full-screen map, so the map
            // could only be left by restarting the game
            Button close = UIFactory.Button(root, "Close", "KAPAT", Close, UITheme.Bad, 24);
            RectTransform cr = close.GetComponent<RectTransform>();
            cr.anchorMin = cr.anchorMax = new Vector2(1, 1); cr.pivot = new Vector2(1, 1);
            cr.sizeDelta = new Vector2(170, 76); cr.anchoredPosition = new Vector2(-24, -24);
            zoomLabel = UIFactory.Label(root, "ZoomLabel", "", 14, UITheme.Muted, TextAnchor.MiddleCenter);
            zoomLabel.rectTransform.anchorMin = zoomLabel.rectTransform.anchorMax = new Vector2(1, 0.5f);
            zoomLabel.rectTransform.sizeDelta = new Vector2(110, 24);
            zoomLabel.rectTransform.anchoredPosition = new Vector2(-48, 30);

            RectTransform legend = UIFactory.Panel(root, "Legend", new Color(0.02f, 0.03f, 0.05f, 0.9f), 12f);
            legend.anchorMin = new Vector2(1, 0.5f); legend.anchorMax = new Vector2(1, 0.5f);
            legend.pivot = new Vector2(1, 0.5f);
            legend.anchoredPosition = new Vector2(-150, -40);
            legend.sizeDelta = new Vector2(300, 600);
            Text lt = UIFactory.Label(legend, "T", "HARİTA", 20, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(lt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -56), new Vector2(-24, -22));
            Text body = UIFactory.Label(legend, "Body",
                "<color=#00E5FF>●</color>  Sen\n\n<color=#4DFF73>●</color>  Arkadaş (online)\n\n<color=#FF2B80>●</color>  Görev\n\n<color=#FFBB40>●</color>  Hedef noktası\n\n" +
                "<color=#FF2020>●</color><color=#2A66FF>●</color>  Polis arabası (yanıp söner)\n\n<color=#FF2020>▬</color><color=#2A66FF>▬</color>  Polis helikopteri\n\n" +
                "<color=#FF1A1A>●</color>  Çete üyesi\n\n<color=#FF1A1A>■</color>  Kızıl Köpekler karargâhı",
                15, UITheme.White, TextAnchor.UpperLeft);
            SetRect(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(24, 150), new Vector2(-24, -70));
            body.lineSpacing = 1.15f;
            info = UIFactory.Label(legend, "Info", "", 14, UITheme.Muted, TextAnchor.LowerLeft);
            SetRect(info.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 18), new Vector2(-24, 130));
            zoneLabel = UIFactory.Label(root, "Zone", "VICE BEACH", 22, UITheme.White, TextAnchor.LowerLeft, UITheme.Display);
            SetRect(zoneLabel.rectTransform, new Vector2(0, 0), new Vector2(0.6f, 0), new Vector2(58, 44), new Vector2(0, 84));

            BuildVenuePicker(root);
            gameObject.SetActive(false);
        }

        // ---- venues: a marker per shop on the map + a "find a venue" picker that sets the waypoint
        readonly List<Image> shopDots = new List<Image>();
        readonly List<ShopKind> venueKinds = new List<ShopKind>();
        int venueIdx;
        Text venueKindLabel, venueResult;

        void BuildVenuePicker(RectTransform root)
        {
            RectTransform p = UIFactory.Panel(root, "VenuePicker", new Color(0.02f, 0.03f, 0.05f, 0.92f), 12f);
            p.anchorMin = p.anchorMax = new Vector2(0, 0.5f); p.pivot = new Vector2(0, 0.5f);
            p.anchoredPosition = new Vector2(40, -40); p.sizeDelta = new Vector2(330, 330);
            Text t = UIFactory.Label(p, "T", "MEKAN BUL", 20, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -52), new Vector2(-20, -18));
            venueKindLabel = UIFactory.Label(p, "Kind", "", 22, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            SetRect(venueKindLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(70, -130), new Vector2(-70, -70));
            Button prev = UIFactory.Button(p, "Prev", "◄", () => StepVenue(-1), UITheme.Cyan, 26);
            RectTransform pr = prev.GetComponent<RectTransform>();
            pr.anchorMin = pr.anchorMax = new Vector2(0, 1); pr.pivot = new Vector2(0, 1); pr.sizeDelta = new Vector2(56, 60); pr.anchoredPosition = new Vector2(12, -70);
            Button next = UIFactory.Button(p, "Next", "►", () => StepVenue(1), UITheme.Cyan, 26);
            RectTransform nr = next.GetComponent<RectTransform>();
            nr.anchorMin = nr.anchorMax = new Vector2(1, 1); nr.pivot = new Vector2(1, 1); nr.sizeDelta = new Vector2(56, 60); nr.anchoredPosition = new Vector2(-12, -70);
            Button go = UIFactory.Button(p, "Go", "EN YAKININA GİT", GoNearestVenue, UITheme.Pink, 20);
            RectTransform gr = go.GetComponent<RectTransform>();
            gr.anchorMin = gr.anchorMax = new Vector2(0.5f, 1); gr.pivot = new Vector2(0.5f, 1); gr.sizeDelta = new Vector2(290, 66); gr.anchoredPosition = new Vector2(0, -146);
            venueResult = UIFactory.Label(p, "Res", "Haritadaki küçük kareler mekan. Birine dokun, rota çizilsin.", 14, UITheme.Muted, TextAnchor.UpperLeft);
            SetRect(venueResult.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 14), new Vector2(-20, -224));
        }

        void RefreshVenueKinds()
        {
            if (venueKinds.Count > 0 || GameManager.I == null || GameManager.I.City == null) return;
            foreach (ShopInstance s in GameManager.I.City.Shops) if (!venueKinds.Contains(s.kind)) venueKinds.Add(s.kind);
            venueKinds.Sort((a, b) => string.Compare(KindName(a), KindName(b), System.StringComparison.CurrentCulture));
            StepVenue(0);
        }

        static string KindName(ShopKind k) { string n; return GameData.ShopNames != null && GameData.ShopNames.TryGetValue(k, out n) ? n : k.ToString(); }
        static Color KindColor(ShopKind k) { Color c; return GameData.ShopColors != null && GameData.ShopColors.TryGetValue(k, out c) ? c : Color.white; }

        void StepVenue(int d)
        {
            if (venueKinds.Count == 0) return;
            venueIdx = (venueIdx + d + venueKinds.Count) % venueKinds.Count;
            venueKindLabel.text = KindName(venueKinds[venueIdx]).ToUpperInvariant();
            venueKindLabel.color = KindColor(venueKinds[venueIdx]);
        }

        void GoNearestVenue()
        {
            if (venueKinds.Count == 0 || GameManager.I.Player == null) return;
            ShopKind k = venueKinds[venueIdx];
            Vector3 pp = GameManager.I.Player.transform.position;
            ShopInstance best = null; float bd = float.MaxValue;
            foreach (ShopInstance s in GameManager.I.City.Shops)
            {
                if (s.kind != k) continue;
                float d = (s.entrance - pp).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            if (best != null) PickShop(best);
        }

        void PickShop(ShopInstance s)
        {
            Waypoint.Set(s.entrance);
            float m = Vector3.Distance(GameManager.I.Player.transform.position, s.entrance);
            venueResult.text = "<color=#FFFFFF>" + s.name + "</color>\n" + KindName(s.kind) + "  ·  " + Mathf.RoundToInt(m) + " m\nRota çizildi.";
            focus = WorldToMap(s.entrance); ClampFocus();
        }

        void UpdateShopDots()
        {
            if (GameManager.I == null || GameManager.I.City == null) return;
            List<ShopInstance> shops = GameManager.I.City.Shops;
            bool hide = OrtakoyMap.PlayerInside;
            float lim = ViewSize * 0.5f;
            for (int i = 0; i < shops.Count; i++)
            {
                while (shopDots.Count <= i)
                {
                    Image img = UIFactory.Img(overlay, "Shop", UIFactory.White, Color.white);
                    img.raycastTarget = false;
                    img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    img.rectTransform.sizeDelta = new Vector2(9, 9);
                    img.transform.SetSiblingIndex(0);
                    shopDots.Add(img);
                }
                Vector2 v = ToView(WorldToMap(shops[i].entrance));
                bool on = !hide && Mathf.Abs(v.x) < lim && Mathf.Abs(v.y) < lim;
                shopDots[i].gameObject.SetActive(on);
                if (!on) continue;
                shopDots[i].rectTransform.anchoredPosition = v;
                shopDots[i].color = KindColor(shops[i].kind);
                float sz = zoom >= 4f ? 11f : 8f;
                shopDots[i].rectTransform.sizeDelta = new Vector2(sz, sz);
            }
        }

        /// <summary>A tap close to a venue's square picks that venue.</summary>
        bool TryPickShopAt(Vector2 lp)
        {
            if (GameManager.I == null || GameManager.I.City == null || OrtakoyMap.PlayerInside) return false;
            ShopInstance best = null; float bd = 14f;
            foreach (ShopInstance s in GameManager.I.City.Shops)
            {
                float d = Vector2.Distance(ToView(WorldToMap(s.entrance)), lp);
                if (d < bd) { bd = d; best = s; }
            }
            if (best == null) return false;
            PickShop(best);
            return true;
        }

        RectTransform waypointMarker;
        readonly List<RectTransform> routeSegs = new List<RectTransform>();

        /// <summary>A click on the map sets the waypoint there (a click on the waypoint removes it).</summary>
        public void ClickAt(PointerEventData e)
        {
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, e.pressEventCamera, out lp)) return;
            Vector2 norm = focus + lp / (ViewSize * zoom);
            if (Waypoint.Has && Vector2.Distance(ToView(WorldToMap(Waypoint.Target)), lp) < 16f) { Waypoint.Clear(); return; }
            if (TryPickShopAt(lp)) return;
            float half = CityGenerator.MapHalfNow;
            Vector3 w = new Vector3(Mathf.Lerp(CityGenerator.MapCenterNow.x - half, CityGenerator.MapCenterNow.x + half, norm.x), 0f,
                                    Mathf.Lerp(CityGenerator.MapCenterNow.y - half, CityGenerator.MapCenterNow.y + half, norm.y));
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null) w.y = OrtakoyMap.I.WorldHeight(w);
            Waypoint.Set(w);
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
                        Image img = UIFactory.Img(overlay, "RouteSeg", UIFactory.White, new Color(0.72f, 0.35f, 1f, 0.95f));
                        img.raycastTarget = false;
                        RectTransform rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
                        rt.SetSiblingIndex(0);
                        routeSegs.Add(rt);
                    }
                    RectTransform s = routeSegs[used++];
                    s.gameObject.SetActive(true);
                    s.anchoredPosition = a;
                    s.sizeDelta = new Vector2(len, Mathf.Clamp(3f * zoom, 3f, 7f));
                    s.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                }
            for (int i = used; i < routeSegs.Count; i++) if (routeSegs[i].gameObject.activeSelf) routeSegs[i].gameObject.SetActive(false);
            waypointMarker.gameObject.SetActive(Waypoint.Has);
            if (Waypoint.Has) waypointMarker.anchoredPosition = ToView(WorldToMap(Waypoint.Target));
        }

        RectTransform MakeMarker(string name, Sprite sprite, Color color, float size)
        {
            Image img = UIFactory.Img(overlay, name, sprite, color);
            img.raycastTarget = false;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        static void PlaceButton(Button b, Vector2 pos)
        {
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(1, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(78, 66);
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
                mapImage.texture = GameManager.I.City.MapRT;
            zoom = 3f;
            CenterOnPlayer();
            Update();
        }

        public void Close()
        {
            if (GameManager.I != null) GameManager.I.CloseModal();
            gameObject.SetActive(false);
        }

        private readonly System.Collections.Generic.List<Text> friendNames = new System.Collections.Generic.List<Text>();

        /// <summary>Online: each friend's name next to their green dot.</summary>
        void UpdateFriendNames()
        {
            int used = 0;
            GameManager g = GameManager.I;
            if (g != null && g.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession)
            {
                foreach (RemotePlayer rp in NetSession.I.Remotes)
                {
                    if (rp == null || !rp.HasState) continue;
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
                    label.text = rp.DisplayName.Split('#')[0];
                    label.rectTransform.anchoredPosition = ToView(WorldToMap(rp.transform.position)) + new Vector2(14f, 0f);
                }
            }
            for (int i = used; i < friendNames.Count; i++) if (friendNames[i].gameObject.activeSelf) friendNames[i].gameObject.SetActive(false);
        }

        Vector2 WorldToMap(Vector3 p)
        {
            // must match the area the map camera captures (CityGenerator.MapCenter / MapHalfExtent)
            p = MapBlips.MapPos(p, GameManager.I != null && GameManager.I.Player != null && (p - GameManager.I.Player.transform.position).sqrMagnitude < 0.01f);
            float half = CityGenerator.MapHalfNow;
            float x = Mathf.InverseLerp(CityGenerator.MapCenterNow.x - half, CityGenerator.MapCenterNow.x + half, p.x);
            float y = Mathf.InverseLerp(CityGenerator.MapCenterNow.y - half, CityGenerator.MapCenterNow.y + half, p.z);
            return new Vector2(x, y);
        }

        // ------------------------------------------------------------------ zoom / pan

        public void ZoomBy(float factor)
        {
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            ClampFocus();
        }

        /// <summary>QA only: show a given world position at a given zoom.</summary>
        public void QaView(float z, Vector3 world)
        {
            zoom = Mathf.Clamp(z, MinZoom, MaxZoom);
            focus = WorldToMap(world);
            ClampFocus();
        }

        public void PanPixels(Vector2 delta)
        {
            focus -= delta / (ViewSize * zoom);
            ClampFocus();
        }

        public void CenterOnPlayer()
        {
            if (GameManager.I != null && GameManager.I.Player != null) focus = WorldToMap(GameManager.I.Player.transform.position);
            ClampFocus();
        }

        void ClampFocus()
        {
            float h = 0.5f / zoom;
            focus.x = Mathf.Clamp(focus.x, h, 1f - h);
            focus.y = Mathf.Clamp(focus.y, h, 1f - h);
        }

        Vector2 ToView(Vector2 norm) { return (norm - focus) * (ViewSize * zoom); }

        void HandleInput()
        {
            float dt = Time.unscaledDeltaTime;
            if (GInput.GetKey(KeyCode.Equals) || GInput.GetKey(KeyCode.KeypadPlus)) ZoomBy(Mathf.Pow(2.2f, dt));
            if (GInput.GetKey(KeyCode.Minus) || GInput.GetKey(KeyCode.KeypadMinus)) ZoomBy(Mathf.Pow(2.2f, -dt));
            float scroll = GInput.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) ZoomBy(1f + scroll * 0.12f);
            Vector2 pan = new Vector2(GInput.GetAxisRaw("Horizontal"), GInput.GetAxisRaw("Vertical"));
            if (pan.sqrMagnitude > 0.01f)
            {
                focus += pan * dt * 0.42f / zoom;
                ClampFocus();
            }
            if (GInput.GetKeyDown(KeyCode.C)) CenterOnPlayer();
            if (Input.touchCount == 2)
            {
                float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
                if (pinchPrev > 1f) ZoomBy(d / pinchPrev);
                pinchPrev = d;
            }
            else pinchPrev = 0f;
        }

        void Update()
        {
            if (GameManager.I == null) return;
            HandleInput();

            float h = 0.5f / zoom;
            mapImage.uvRect = new Rect(focus.x - h, focus.y - h, 2f * h, 2f * h);
            if (zoomLabel != null) zoomLabel.text = "×" + zoom.ToString("0.0");

            bool ortakoy = OrtakoyMap.PlayerInside;
            for (int i = 0; i < zoneRects.Count; i++) { zoneRects[i].gameObject.SetActive(!ortakoy); zoneRects[i].anchoredPosition = ToView(zoneNorm[i]); }
            gangMarker.gameObject.SetActive(!ortakoy);
            gangMarker.anchoredPosition = ToView(WorldToMap(CityGenerator.GangCenter));
            DrawRoute();

            if (GameManager.I.Player != null)
            {
                Vector2 p = WorldToMap(GameManager.I.Player.transform.position);
                playerMarker.anchoredPosition = ToView(p);
                playerMarker.localRotation = Quaternion.Euler(0, 0, -GameManager.I.Player.transform.eulerAngles.y);
                ZoneDef z = GameData.ZoneAt(MapBlips.MapPos(GameManager.I.Player.transform.position, true));
                if (ortakoy) zoneLabel.text = "ORTAKÖY  ·  İSTANBUL";
                else if (z != null) zoneLabel.text = z.name.ToUpperInvariant() + "  ·  " + (z.danger > 0.6f ? "TEHLİKELİ" : "SAKİN");
            }
            MissionSystem ms = GameManager.I.Missions;
            if (ms != null && ms.HasStartMarker)
            {
                missionMarker.gameObject.SetActive(true);
                missionMarker.anchoredPosition = ToView(WorldToMap(ms.StartMarker));
            }
            else missionMarker.gameObject.SetActive(false);
            if (ms != null && ms.HasObjectiveMarker)
            {
                objectiveMarker.gameObject.SetActive(true);
                objectiveMarker.anchoredPosition = ToView(WorldToMap(ms.ObjectiveMarker));
            }
            else objectiveMarker.gameObject.SetActive(false);

            RefreshVenueKinds();
            UpdateShopDots();
            blips.Update(MapBlips.Gather(), wp => (Vector2?)ToView(WorldToMap(wp)), 13f);
            UpdateFriendNames();

            if (info != null)
            {
                info.text = "GÜN  ·  " + (GameManager.I.DayNight != null ? UIFactory.Clock(GameManager.I.DayNight.TimeOfDay) : "--:--") +
                    "\nNAKİT  ·  " + UIFactory.Money(GameManager.I.Money) +
                    "\nARANMA  ·  " + UIFactory.Stars(GameManager.I.Wanted);
            }
        }

        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
        {
            rt.anchorMin = amin; rt.anchorMax = amax;
            rt.offsetMin = omin; rt.offsetMax = omax;
        }
    }
}
