using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Walk-in interiors. Each interior is a real 3D room built far outside the city (the player is teleported in),
    /// so shops have shelves, customers, queues and a till you can pay, rob or steal from.
    /// </summary>
    public class InteriorManager : MonoBehaviour
    {
        public static InteriorManager I;
        public bool Inside { get; private set; }
        private Func<bool, Vector3, string> handler;   // set while another system (the home) owns the interior
        public void BeginExternal(Vector3 returnPos, Func<bool, Vector3, string> h) { Inside = true; ReturnPosition = returnPos; handler = h; }
        public void EndExternal() { Inside = false; handler = null; }
        public Vector3 ReturnPosition { get; private set; }
        public Action ExtraClose;   // lets other shop UIs hook Esc / close
        public bool Handles(ShopKind k) { return WalkIns.Handles(k) || Esnaf.Handles(k) || k == ShopKind.Market || k == ShopKind.Salon || k == ShopKind.Greengrocer || k == ShopKind.RealEstate || k == ShopKind.Restaurant || k == ShopKind.Cafe; }
        public void EnterAny(ShopInstance shop)
        {
            if (CityPlus.Closed(shop)) { GameManager.I.Notify(CityPlus.ClosedText(shop), UITheme.Muted); return; }
            CityPlus.Visit(shop);
            if (WalkIns.Handles(shop.kind)) { if (WalkIns.I != null) WalkIns.I.Enter(shop); }
            else if (Esnaf.Handles(shop.kind)) { if (Esnaf.I != null) Esnaf.I.Enter(shop); }
            else if (shop.kind == ShopKind.Market) Enter(shop);
            else if (shop.kind == ShopKind.RealEstate || shop.kind == ShopKind.Restaurant || shop.kind == ShopKind.Cafe) { if (VenueShops.I != null) VenueShops.I.Enter(shop); }
            else if (ServiceShops.I != null) ServiceShops.I.Enter(shop);
        }

        static readonly Vector3 MarketBase = new Vector3(2400f, 0f, 2400f);

        struct Product { public string name; public int price; public int heal; public Color color; public Product(string n, int p, int h, Color c) { name = n; price = p; heal = h; color = c; } }
        struct Pick { public Vector3 pos; public Product product; }

        static readonly Product[] Catalog =
        {
            new Product("Su", 2, 0, new Color(0.35f, 0.7f, 0.95f)), new Product("Süt", 3, 4, new Color(0.95f, 0.95f, 0.98f)),
            new Product("Ekmek", 2, 6, new Color(0.85f, 0.62f, 0.3f)), new Product("Çikolata", 3, 3, new Color(0.45f, 0.24f, 0.16f)),
            new Product("Cips", 4, 3, new Color(0.95f, 0.75f, 0.15f)), new Product("Kola", 3, 2, new Color(0.75f, 0.1f, 0.12f)),
            new Product("Enerji İçeceği", 5, 5, new Color(0.2f, 0.9f, 0.55f)), new Product("Sandviç", 6, 12, new Color(0.9f, 0.8f, 0.55f)),
            new Product("Elma", 2, 4, new Color(0.8f, 0.15f, 0.12f)), new Product("Muz", 2, 4, new Color(0.95f, 0.85f, 0.2f)),
            new Product("Dondurma", 5, 4, new Color(0.95f, 0.6f, 0.75f)), new Product("Pizza", 9, 20, new Color(0.9f, 0.5f, 0.2f)),
            new Product("Konserve", 4, 6, new Color(0.6f, 0.62f, 0.66f)), new Product("Makarna", 3, 5, new Color(0.95f, 0.88f, 0.55f)),
            new Product("Peynir", 6, 8, new Color(0.98f, 0.85f, 0.4f)), new Product("Yumurta", 4, 6, new Color(0.92f, 0.86f, 0.75f)),
            new Product("Şampuan", 7, 0, new Color(0.55f, 0.35f, 0.9f)), new Product("Diş Macunu", 4, 0, new Color(0.3f, 0.8f, 0.9f)),
            new Product("Kahve", 5, 3, new Color(0.3f, 0.2f, 0.14f)), new Product("Çay", 3, 2, new Color(0.55f, 0.25f, 0.2f)),
            new Product("Portakal Suyu", 4, 5, new Color(0.98f, 0.6f, 0.1f)), new Product("Enerji Barı", 3, 6, new Color(0.4f, 0.65f, 0.3f)),
        };

        // ------------------------------------------------------------------ state
        private GameObject marketRoot;
        private readonly List<Pick> picks = new List<Pick>();
        private readonly List<Product> basket = new List<Product>();
        private readonly List<InteriorNpc> shoppers = new List<InteriorNpc>();
        private readonly List<InteriorNpc> queue = new List<InteriorNpc>();
        private InteriorNpc cashier;
        private float queueTimer = 4f;
        private bool robbed;
        private float robberyCall = -1f;
        private System.Random rng = new System.Random(4242);

        // local coordinates inside the market (origin = entrance, +z into the shop)
        static readonly Vector3 CashierSpot = new Vector3(-10f, 0f, 8.4f);
        static readonly Vector3 TillSpot = new Vector3(-10f, 0f, 5.4f);
        static readonly Vector3[] QueueSpots = { new Vector3(-10f, 0f, 4.6f), new Vector3(-10f, 0f, 3.5f), new Vector3(-10f, 0f, 2.4f) };

        void Awake() { I = this; }

        public Vector3 World(Vector3 local) { return MarketBase + local; }

        // ------------------------------------------------------------------ enter / exit

        ShopInstance prepared;

        /// <summary>5.0: gets the shop's room ready to be seen through its glass. False when there is no such room.</summary>
        public bool Prepare(ShopInstance shop, out Vector3 b, out float w)
        {
            b = MarketBase; w = 30f;
            if (Inside || shop == null) return false;
            if (WalkIns.Handles(shop.kind)) return WalkIns.I != null && WalkIns.I.Prepare(shop, out b, out w);
            if (Esnaf.Handles(shop.kind)) return Esnaf.I != null && Esnaf.I.Prepare(shop, out b, out w);
            if (shop.kind == ShopKind.Market)
            {
                if (marketRoot == null) BuildMarket();
                Brand(shop);
                ResetPeople();
                prepared = shop;
                return true;
            }
            if (shop.kind == ShopKind.RealEstate || shop.kind == ShopKind.Restaurant || shop.kind == ShopKind.Cafe) return VenueShops.I != null && VenueShops.I.Prepare(shop, out b, out w);
            return ServiceShops.I != null && ServiceShops.I.Prepare(shop, out b, out w);
        }

        public void Release(ShopInstance shop)
        {
            if (shop == prepared) prepared = null;
            if (WalkIns.I != null) WalkIns.I.Release();
            if (Esnaf.I != null) Esnaf.I.Release();
            if (VenueShops.I != null) VenueShops.I.Release();
            if (ServiceShops.I != null) ServiceShops.I.Release();
        }

        /// <summary>Out of whatever shop the player is in (walked out, arrested…), with its usual consequences.</summary>
        public void ForceLeave()
        {
            if (!Inside) return;
            if (BigHome.In) BigHome.I.Leave();
            else if (WalkIns.I != null && WalkIns.I.Entered) WalkIns.I.Leave();
            else if (Esnaf.I != null && Esnaf.I.Entered) Esnaf.I.Leave();
            else if (VenueShops.I != null && VenueShops.I.Entered) VenueShops.I.Leave();
            else if (ServiceShops.I != null && ServiceShops.I.Entered) ServiceShops.I.Leave();
            else if (HomeManager.I != null && HomeManager.I.Current != HomeManager.Space.None) HomeManager.I.LeaveByDoor();
            else if (Neighbours.I != null && Neighbours.I.InFlat) Neighbours.I.LeaveFlat(true);
            else if (CityPlus.I != null && CityPlus.I.InHome) CityPlus.I.LeaveHome();
            else if (ContainerGarage.I != null && ContainerGarage.I.Inside) ContainerGarage.I.Leave();
            else if (handler == null) TryExit();
        }

        public void Enter(ShopInstance shop)
        {
            if (Inside || handler != null || GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 pb; float pw;
            if (prepared != shop) Prepare(shop, out pb, out pw);
            ReturnPosition = shop.entrance;
            Inside = true;
            robbed = false; robberyCall = -1f; basket.Clear();
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(World(new Vector3(0f, 0.1f, 2.4f)), 0f);
            GameManager.I.Notify(brandName, UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        void TryExit()
        {
            if (basket.Count > 0)
            {
                // walking out with unpaid goods
                int heal = 0;
                for (int i = 0; i < basket.Count; i++) heal += basket[i].heal;
                if (heal > 0) GameManager.I.HealPlayer(heal);
                basket.Clear();
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Fail, 0.8f);
                GameManager.I.ReportCrime(2, "Ödemeden çıktın! Kasiyer polisi arıyor.");
            }
            else if (robbed)
            {
                GameManager.I.ReportCrime(2, "Kasiyer polisi aradı!");
            }
            Inside = false;
            if (!ShopPortals.Live) prepared = null;
            if (GameManager.I.Player != null && !ShopPortals.Crossing) GameManager.I.Player.Teleport(ReturnPosition, 180f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        // ------------------------------------------------------------------ per-frame interaction (prompt for the HUD)

        public string Interact(bool can, Vector3 playerPos)
        {
            if (!Inside) return "";
            if (handler != null) return handler(can, playerPos);
            Vector3 l = playerPos - MarketBase;
            bool e = can && GInput.GetKeyDown(KeyCode.E);

            if (Mathf.Abs(l.x) < 3.2f && l.z < 3.4f)
            {
                if (e) { TryExit(); return ""; }
                return "[E]  Dışarı çık" + (basket.Count > 0 ? "   <color=#FF4A5C>(sepetin ödenmedi!)</color>" : "");
            }
            if (Vector3.Distance(new Vector3(l.x, 0, l.z), TillSpot) < 3.4f)
            {
                if (e) { OpenCheckout(); return ""; }
                return "[E]  Kasa" + (queue.Count > 0 ? "  ·  sırada " + queue.Count + " kişi var" : "");
            }
            int best = -1; float bd = 2.5f;
            for (int i = 0; i < picks.Count; i++)
            {
                float d = Vector3.Distance(new Vector3(l.x, 0, l.z), new Vector3(picks[i].pos.x, 0, picks[i].pos.z));
                if (d < bd) { bd = d; best = i; }
            }
            if (best >= 0)
            {
                Product p = picks[best].product;
                if (e)
                {
                    basket.Add(p);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.5f, UnityEngine.Random.Range(0.9f, 1.2f));
                    GameManager.I.Notify(p.name + " sepete eklendi  ·  toplam " + UIFactory.Money(BasketTotal()), UITheme.Cyan);
                }
                return "[E]  " + p.name + "  ·  <color=#4EE38E>$" + p.price + "</color>   (sepet: " + basket.Count + ")";
            }
            return "";
        }

        /// <summary>QA helper: fills the basket and opens the till dialog.</summary>
        public void QaCheckout() { for (int i = 0; i < 4; i++) basket.Add(Catalog[i * 3]); OpenCheckout(); }

        int BasketTotal() { int t = 0; for (int i = 0; i < basket.Count; i++) t += basket[i].price; return t; }

        // ------------------------------------------------------------------ checkout

        void OpenCheckout()
        {
            int total = BasketTotal();
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < basket.Count; i++) { int c; counts.TryGetValue(basket[i].name, out c); counts[basket[i].name] = c + 1; }
            string body = "";
            foreach (KeyValuePair<string, int> kv in counts) body += kv.Value + " x " + kv.Key + "\n";
            if (basket.Count == 0) body = "Sepetin boş.\n";
            body += "\n<color=#FFBB40>TOPLAM  " + UIFactory.Money(total) + "</color>      NAKİT  " + UIFactory.Money(GameManager.I.Money);

            List<ChoiceOption> opts = new List<ChoiceOption>();
            bool canAfford = GameManager.I.Money >= total;
            if (basket.Count > 0 && canAfford) opts.Add(new ChoiceOption("Öde  (" + UIFactory.Money(total) + ")", Pay, UITheme.Good));
            if (basket.Count > 0 && !canAfford)
            {
                body += "\n\n<color=#FF4A5C>Paran yetmiyor.</color>";
                if (!Calm.On) opts.Add(new ChoiceOption("Eşyaları al ve kaç (çal)", Steal, UITheme.Bad));
                opts.Add(new ChoiceOption("Eşyaları bırak ve git", Abandon, UITheme.Muted));
            }
            WeaponDef w = GameManager.I.Player != null && GameManager.I.Player.Combat != null ? GameManager.I.Player.Combat.Equipped : null;
            if (w != null && w.cls != WeaponClass.Melee && !robbed)
                opts.Add(new ChoiceOption("Silah çek: \"Kasayı boşalt!\"", Rob, UITheme.Pink));
            opts.Add(new ChoiceOption("Vazgeç", CloseChoice, UITheme.Muted));
            ShowChoice(brandName + "  ·  KASA", body, opts);
            if (cashier != null) cashier.Gesture(CharacterAnimator.Gesture.Talk, 2f);
        }

        void Pay()
        {
            int total = BasketTotal();
            if (!GameManager.I.SpendMoney(total)) return;
            foreach (Product q in basket) if (q.name == "Ekmek") Neighbours.Bread++;
            int heal = 0;
            for (int i = 0; i < basket.Count; i++) heal += basket[i].heal;
            if (heal > 0) GameManager.I.HealPlayer(heal);
            basket.Clear();
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            GameManager.I.Notify("Ödeme alındı. İyi günler!", UITheme.Good);
            CloseChoice();
        }

        void Steal()
        {
            // take the goods without paying: the till clerk raises the alarm
            int heal = 0;
            for (int i = 0; i < basket.Count; i++) heal += basket[i].heal;
            if (heal > 0) GameManager.I.HealPlayer(heal);
            basket.Clear();
            CloseChoice();
            GameManager.I.Notify("Eşyaları kaptın! Kaç!", UITheme.Bad);
            GameManager.I.ReportCrime(2, "Kasiyer bağırıyor: HIRSIZ!");
            if (cashier != null) cashier.Gesture(CharacterAnimator.Gesture.Point, 3f);
        }

        void Abandon()
        {
            basket.Clear();
            CloseChoice();
            GameManager.I.Notify("Eşyaları bıraktın.", UITheme.Muted);
        }

        void Rob()
        {
            if (Justice.I != null) Justice.I.Witnessed();
            robbed = true;
            int loot = UnityEngine.Random.Range(300, 900);
            GameManager.I.AddMoney(loot);
            CloseChoice();
            GameManager.I.Notify("Kasiyer kasayı boşalttı: +" + UIFactory.Money(loot), UITheme.Amber);
            GameManager.I.ReportCrime(2, "Silahlı soygun!");
            robberyCall = Time.time + 4f;     // the clerk phones the police once you are out of sight
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f);
            if (cashier != null) cashier.Gesture(CharacterAnimator.Gesture.Shrug, 10f);
            for (int i = 0; i < shoppers.Count; i++) if (shoppers[i] != null) shoppers[i].Panic();
            for (int i = 0; i < queue.Count; i++) if (queue[i] != null) queue[i].Panic();
        }

        // ------------------------------------------------------------------ generic choice dialog

        public class ChoiceOption
        {
            public string label; public Action action; public Color color;
            public ChoiceOption(string l, Action a, Color c) { label = l; action = a; color = c; }
        }

        private RectTransform choiceRoot;
        private Text choiceTitle, choiceBody;
        private RectTransform buttonHost;

        void EnsureChoiceUI()
        {
            if (choiceRoot != null) return;
            Transform canvas = GameManager.I.UI.ModalCanvas.transform;
            choiceRoot = UIFactory.Full(canvas, "MarketChoice");
            Image dim = choiceRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.5f);
            RectTransform panel = UIFactory.Panel(choiceRoot, "Panel", UITheme.Panel, 18f);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(700f, 640f);
            choiceTitle = UIFactory.Label(panel, "Title", "", 28, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            choiceTitle.rectTransform.anchorMin = new Vector2(0, 1); choiceTitle.rectTransform.anchorMax = new Vector2(1, 1);
            choiceTitle.rectTransform.offsetMin = new Vector2(30, -70); choiceTitle.rectTransform.offsetMax = new Vector2(-30, -22);
            choiceBody = UIFactory.Label(panel, "Body", "", 20, UITheme.White, TextAnchor.UpperLeft);
            choiceBody.rectTransform.anchorMin = new Vector2(0, 0.42f); choiceBody.rectTransform.anchorMax = new Vector2(1, 1);
            choiceBody.rectTransform.offsetMin = new Vector2(30, 0); choiceBody.rectTransform.offsetMax = new Vector2(-30, -80);
            buttonHost = UIFactory.Rect(panel, "Buttons", new Vector2(0, 0), new Vector2(1, 0.42f), new Vector2(30, 24), new Vector2(-30, -6));
            VerticalLayoutGroup v = buttonHost.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            v.childAlignment = TextAnchor.LowerCenter;
            choiceRoot.gameObject.SetActive(false);
        }

        public void ShowChoice(string title, string body, List<ChoiceOption> options)
        {
            EnsureChoiceUI();
            choiceTitle.text = title;
            choiceBody.text = body;
            UIFactory.Clear(buttonHost);
            for (int i = 0; i < options.Count; i++)
            {
                ChoiceOption o = options[i];
                Button b = UIFactory.Button(buttonHost, "Opt" + i, o.label, o.action, o.color, 22);
                LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = options.Count > 4 ? 46 : 56; le.minHeight = le.preferredHeight;
            }
            // long lists: the window grows, nothing runs out of it
            float need = options.Count * (options.Count > 4 ? 56f : 66f) + 34f, tall = Mathf.Clamp(need + 300f, 640f, 1000f), part = Mathf.Clamp(need / tall, 0.42f, 0.78f); RectTransform pr = (RectTransform)buttonHost.parent; pr.sizeDelta = new Vector2(700f, tall); buttonHost.anchorMax = new Vector2(1f, part); choiceBody.rectTransform.anchorMin = new Vector2(0f, part);
            choiceRoot.gameObject.SetActive(true);
            GameManager.I.OpenModal("choice");
        }

        public void CloseChoice()
        {
            if (choiceRoot != null) choiceRoot.gameObject.SetActive(false);
            if (ExtraClose != null) { Action a = ExtraClose; ExtraClose = null; a(); }
            if (GameManager.I != null) GameManager.I.CloseModal();
        }

        // ------------------------------------------------------------------ people

        void ResetPeople()
        {
            for (int i = 0; i < shoppers.Count; i++) if (shoppers[i] != null) Destroy(shoppers[i].gameObject);
            for (int i = 0; i < queue.Count; i++) if (queue[i] != null) Destroy(queue[i].gameObject);
            shoppers.Clear(); queue.Clear();
            if (cashier != null) Destroy(cashier.gameObject);
            cashier = InteriorNpc.Create(World(CashierSpot), rng, InteriorNpc.Role.Cashier, this, true);
            cashier.SnapFacing(Vector3.back);
            for (int i = 0; i < 7; i++) shoppers.Add(InteriorNpc.Create(World(RandomAisleSpot()), rng, InteriorNpc.Role.Shopper, this, false));
            for (int i = 0; i < 2; i++)
            {
                InteriorNpc q = InteriorNpc.Create(World(QueueSpots[1 + i] + Vector3.forward * 0f), rng, InteriorNpc.Role.Queue, this, false);
                queue.Add(q);
            }
            RefreshQueueTargets(true);
        }

        public Vector3 RandomAisleSpot()
        {
            float[] xs = { -7f, -1f, 5f, 11f };
            return new Vector3(xs[rng.Next(xs.Length)] + (float)rng.NextDouble() * 0.8f, 0f, 10f + (float)rng.NextDouble() * 13f);
        }

        public Vector3 ExitSpot { get { return World(new Vector3(0f, 0f, 0.6f)); } }

        void RefreshQueueTargets(bool snap)
        {
            for (int i = 0; i < queue.Count; i++)
            {
                Vector3 spot = World(QueueSpots[Mathf.Min(i, QueueSpots.Length - 1)]);
                queue[i].SetTarget(spot, Vector3.forward * 1f, snap);
            }
        }

        void Update()
        {
            if (!Inside) return;
            if (handler != null) return;
            if (robberyCall > 0f && Time.time > robberyCall) robberyCall = -1f;

            // the queue moves: the front customer pays, leaves, someone from the aisles joins the back
            queueTimer -= Time.deltaTime;
            if (queueTimer <= 0f && !robbed)
            {
                queueTimer = UnityEngine.Random.Range(5f, 8f);
                if (queue.Count > 0)
                {
                    InteriorNpc front = queue[0];
                    queue.RemoveAt(0);
                    if (cashier != null) cashier.Gesture(CharacterAnimator.Gesture.Talk, 2.5f);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Cash, World(TillSpot), 0.5f);
                    front.Leave(ExitSpot);
                    RefreshQueueTargets(false);
                }
                if (queue.Count < 3 && shoppers.Count > 0)
                {
                    InteriorNpc s = shoppers[0];
                    shoppers.RemoveAt(0);
                    s.Role_ = InteriorNpc.Role.Queue;
                    queue.Add(s);
                    RefreshQueueTargets(false);
                    shoppers.Add(InteriorNpc.Create(ExitSpot + Vector3.forward * 1.5f, rng, InteriorNpc.Role.Shopper, this, false));
                }
            }
        }

        // ------------------------------------------------------------------ building the market

        GameObject B(string name, Vector3 local, Vector3 size, Material m, bool collider = false)
        {
            GameObject go = MeshFactory.Box(marketRoot.transform, name, MarketBase + local, size, m, collider);
            return go;
        }

        GameObject Prim(PrimitiveType t, Vector3 local, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(marketRoot.transform, false);
            go.transform.position = MarketBase + local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        // the same hall serves every supermarket: name, sign and colours are changed at the door
        Material band; GameObject brandSign; string brandName = "ÇOK MARKET"; Color brandColor = new Color(0.12f, 0.55f, 0.28f);
        void Brand(ShopInstance s)
        {
            bool real = s.tint.a > 0.5f;
            brandName = real ? s.name : "ÇOK MARKET"; brandColor = real ? s.tint : new Color(0.12f, 0.55f, 0.28f);
            if (band != null) { band.color = brandColor; if (band.HasProperty("_BaseColor")) band.SetColor("_BaseColor", brandColor); }
            if (brandSign != null) Destroy(brandSign);
            brandSign = MeshFactory.NeonSign(marketRoot.transform, "MarketSign", brandName, real ? brandColor : new Color(0.25f, 1f, 0.5f), MarketBase + new Vector3(0f, 3.85f, 25.8f), 14f, 1.7f);
            InteriorNpc.CashierColor = brandColor;
        }

        void BuildMarket()
        {
            marketRoot = new GameObject("COK_MARKET_Interior");
            marketRoot.transform.SetParent(transform, false);
            picks.Clear();

            const float W = 30f, D = 26f, H = 4.6f;
            Material white = MaterialLibrary.Cloth(new Color(0.93f, 0.93f, 0.9f));
            Material tileA = MaterialLibrary.Cloth(new Color(0.86f, 0.87f, 0.85f));
            Material tileB = MaterialLibrary.Cloth(new Color(0.62f, 0.66f, 0.64f));
            Material green = band = new Material(MaterialLibrary.Cloth(new Color(0.12f, 0.55f, 0.28f))) { name = "MarketBand" };
            Material orange = MaterialLibrary.Cloth(new Color(0.95f, 0.5f, 0.12f));
            Material metal = MaterialLibrary.Metal;
            Material dark = MaterialLibrary.Plastic;
            Material wood = MaterialLibrary.Wood;

            // floor: checkerboard of tiles on one solid collider
            B("FloorCollider", new Vector3(0, -0.15f, D / 2f), new Vector3(W + 2f, 0.3f, D + 2f), tileA, true).GetComponent<MeshRenderer>().enabled = false;
            for (int x = 0; x < 15; x++)
                for (int z = 0; z < 13; z++)
                    B("Tile", new Vector3(-W / 2f + 1f + x * 2f, 0.005f, 1f + z * 2f), new Vector3(2f, 0.01f, 2f), ((x + z) & 1) == 0 ? tileA : tileB);
            // ceiling and walls
            B("Ceiling", new Vector3(0, H + 0.1f, D / 2f), new Vector3(W + 1f, 0.2f, D + 1f), white, true);
            B("WallBack", new Vector3(0, H / 2f, D + 0.15f), new Vector3(W + 1f, H, 0.3f), white, true);
            B("WallLeft", new Vector3(-W / 2f - 0.15f, H / 2f, D / 2f), new Vector3(0.3f, H, D), white, true);
            B("WallRight", new Vector3(W / 2f + 0.15f, H / 2f, D / 2f), new Vector3(0.3f, H, D), white, true);
            B("WallFrontL", new Vector3(-8.5f, H / 2f, -0.15f), new Vector3(13f, H, 0.3f), white, true);
            B("WallFrontR", new Vector3(8.5f, H / 2f, -0.15f), new Vector3(13f, H, 0.3f), white, true);
            B("DoorHeader", new Vector3(0, H - 0.6f, -0.15f), new Vector3(4f, 1.2f, 0.3f), green);
            B("InvisibleDoorStop", new Vector3(0, 1.5f, -0.4f), new Vector3(4f, 3f, 0.2f), white, true).GetComponent<MeshRenderer>().enabled = false;
            // brand colour bands
            B("BandL", new Vector3(-W / 2f + 0.02f, 3.4f, D / 2f), new Vector3(0.05f, 0.5f, D), green);
            B("BandR", new Vector3(W / 2f - 0.02f, 3.4f, D / 2f), new Vector3(0.05f, 0.5f, D), green);
            B("BandBack", new Vector3(0, 3.4f, D - 0.02f), new Vector3(W, 0.5f, 0.05f), green);
            B("BandBackO", new Vector3(0, 2.95f, D - 0.02f), new Vector3(W, 0.12f, 0.05f), orange);
            // front shop-window strip (glass) beside the door
            Material glass = MaterialLibrary.Cloth(new Color(0.78f, 0.9f, 0.93f));   // frosted front panels (real glass showed the empty sky)
            B("WindowL", new Vector3(-8.5f, 1.8f, -0.32f), new Vector3(12f, 2.4f, 0.05f), glass);
            B("WindowR", new Vector3(8.5f, 1.8f, -0.32f), new Vector3(12f, 2.4f, 0.05f), glass);

            // signage
            MeshFactory.NeonSign(marketRoot.transform, "ExitSign", "ÇIKIŞ", new Color(0.3f, 1f, 0.4f), MarketBase + new Vector3(0, H - 0.5f, 0.1f), 2.6f, 0.7f, 180f);
            MeshFactory.ExitDoor(marketRoot.transform, MarketBase + new Vector3(0f, 0f, -0.2f), 4f, H - 1.2f);
            B("DoorMat", new Vector3(0, 0.02f, 1.2f), new Vector3(3.4f, 0.03f, 1.6f), dark);

            // ceiling light panels + real lights
            Material lamp = MaterialLibrary.Neon(new Color(1f, 0.97f, 0.88f), "marketlamp");
            for (int x = -2; x <= 2; x++)
                for (int z = 0; z < 5; z++)
                {
                    Vector3 p = new Vector3(x * 6f, H - 0.02f, 3f + z * 5f);
                    B("LampPanel", p, new Vector3(2.6f, 0.05f, 0.7f), lamp);
                }
            for (int x = -1; x <= 1; x++)
                for (int z = 0; z < 3; z++)
                {
                    GameObject lg = new GameObject("MarketLight");
                    lg.transform.SetParent(marketRoot.transform, false);
                    lg.transform.position = MarketBase + new Vector3(x * 9f, H - 0.6f, 4f + z * 8.5f);
                    Light l = lg.AddComponent<Light>();
                    l.type = LightType.Point; l.range = 15f; l.intensity = 2.2f; l.color = new Color(1f, 0.96f, 0.86f); l.shadows = LightShadows.None;
                }

            // shelving rows (double-sided) and wall units
            float[] rowX = { -4f, 2f, 8f };
            string[] rowSign = { "İÇECEK & ATIŞTIRMALIK", "GIDA & KONSERVE", "KİŞİSEL BAKIM" };
            for (int r = 0; r < rowX.Length; r++)
            {
                BuildShelfRow(rowX[r], 10f, 14f, r * 6);
                MeshFactory.NeonSign(marketRoot.transform, "AisleSign" + r, rowSign[r], r == 2 ? new Color(0.7f, 0.4f, 1f) : orange.color, MarketBase + new Vector3(rowX[r], 3.7f, 9.6f), 5.2f, 0.7f, 0);
            }
            BuildWallShelves(W, D);
            BuildFridges(D);
            BuildProduceBins();
            BuildCheckout(metal, dark, green);
            BuildCarts();

            // batch everything static for rendering performance
            StaticBatchMarket();

            // sparkle: a "WET FLOOR" sign
            B("WetFloorSign", new Vector3(-12f, 0.35f, 14f), new Vector3(0.4f, 0.7f, 0.3f), MaterialLibrary.Cloth(new Color(0.98f, 0.85f, 0.1f)));
        }

        void StaticBatchMarket()
        {
            List<GameObject> list = new List<GameObject>();
            MeshRenderer[] rs = marketRoot.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                MeshFilter mf = rs[i].GetComponent<MeshFilter>();
                if (rs[i].sharedMaterial == null || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (rs[i].GetComponent<TextMesh>() != null) continue;
                list.Add(rs[i].gameObject);
            }
            try { if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), marketRoot); }
            catch (Exception e) { Debug.LogWarning("[Interior] batching skipped: " + e.Message); }
        }

        Color ProductColor(int i)
        {
            Color[] pal = { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.15f), new Color(0.2f, 0.75f, 0.4f),
                            new Color(0.95f, 0.55f, 0.15f), new Color(0.7f, 0.35f, 0.85f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.15f, 0.2f),
                            new Color(0.9f, 0.45f, 0.6f), new Color(0.4f, 0.8f, 0.85f) };
            return pal[Mathf.Abs(i) % pal.Length];
        }

        // one shelving unit: frame, five boards, rows of boxes and cans on both sides
        void BuildShelfRow(float x, float z0, float length, int productOffset)
        {
            Material metal = MaterialLibrary.Metal;
            Material board = MaterialLibrary.Cloth(new Color(0.8f, 0.82f, 0.85f));
            B("ShelfBody", new Vector3(x, 1.1f, z0 + length / 2f), new Vector3(1.1f, 2.2f, length), metal, true);
            // visible boards (slightly proud of the body) + end caps
            for (int t = 0; t < 5; t++)
                B("Board", new Vector3(x, 0.12f + t * 0.5f, z0 + length / 2f), new Vector3(1.16f, 0.05f, length + 0.04f), board);
            B("CapN", new Vector3(x, 1.1f, z0 - 0.02f), new Vector3(1.16f, 2.2f, 0.06f), MaterialLibrary.Cloth(new Color(0.12f, 0.55f, 0.28f)));
            B("CapS", new Vector3(x, 1.1f, z0 + length + 0.02f), new Vector3(1.16f, 2.2f, 0.06f), MaterialLibrary.Cloth(new Color(0.12f, 0.55f, 0.28f)));
            int sections = 4;
            for (int side = 0; side < 2; side++)
            {
                float sx = x + (side == 0 ? -0.5f : 0.5f);
                for (int s = 0; s < sections; s++)
                {
                    int pIdx = (productOffset + s * 2 + side * 5) % Catalog.Length;
                    Product prod = Catalog[pIdx];
                    float sz0 = z0 + s * (length / sections);
                    float secLen = length / sections;
                    // pickable point in front of this section
                    Pick pk = new Pick();
                    pk.pos = new Vector3(x + (side == 0 ? -1.6f : 1.6f), 0f, sz0 + secLen / 2f);
                    pk.product = prod;
                    picks.Add(pk);
                    for (int t = 0; t < 5; t++)
                    {
                        float y = 0.17f + t * 0.5f;
                        int n = Mathf.FloorToInt(secLen / 0.34f);
                        for (int k = 0; k < n; k++)
                        {
                            float pz = sz0 + 0.2f + k * 0.34f;
                            bool can = ((k + t + s) & 3) == 0;
                            Color c = (k % 3 == 0) ? prod.color : ProductColor(k * 3 + t + s + pIdx);
                            Material m = MaterialLibrary.Cloth(c);
                            if (can) Prim(PrimitiveType.Cylinder, new Vector3(sx, y + 0.1f, pz), new Vector3(0.14f, 0.1f, 0.14f), m);
                            else Prim(PrimitiveType.Cube, new Vector3(sx, y + 0.11f, pz), new Vector3(0.22f, 0.2f + 0.07f * ((k + t) % 3), 0.2f), m);
                        }
                    }
                }
            }
        }

        void BuildWallShelves(float W, float D)
        {
            // right wall: tall shelves facing into the shop
            Material metal = MaterialLibrary.Metal;
            Material board = MaterialLibrary.Cloth(new Color(0.8f, 0.82f, 0.85f));
            float x = W / 2f - 0.5f;
            B("WallShelfBody", new Vector3(x, 1.2f, 17f), new Vector3(0.9f, 2.4f, 16f), metal, true);
            for (int t = 0; t < 5; t++) B("Board", new Vector3(x - 0.02f, 0.2f + t * 0.5f, 17f), new Vector3(0.98f, 0.05f, 16f), board);
            for (int s = 0; s < 5; s++)
            {
                Product prod = Catalog[(s * 4 + 3) % Catalog.Length];
                Pick pk = new Pick(); pk.pos = new Vector3(x - 1.9f, 0, 10.5f + s * 3.1f); pk.product = prod; picks.Add(pk);
                for (int t = 0; t < 5; t++)
                    for (int k = 0; k < 9; k++)
                        Prim(PrimitiveType.Cube, new Vector3(x - 0.38f, 0.3f + t * 0.5f, 9.4f + s * 3.1f + k * 0.34f), new Vector3(0.2f, 0.24f, 0.22f), MaterialLibrary.Cloth(k % 2 == 0 ? prod.color : ProductColor(k + t + s)));
            }
        }

        void BuildFridges(float D)
        {
            Material fridge = MaterialLibrary.Cloth(new Color(0.8f, 0.86f, 0.9f));
            Material glass = MaterialLibrary.Glass("FridgeGlass", new Color(0.6f, 0.85f, 1f, 0.28f), 0.95f);
            Material lampBlue = MaterialLibrary.Neon(new Color(0.4f, 0.85f, 1f), "fridgelight");
            for (int i = 0; i < 6; i++)
            {
                float x = -12.5f + i * 4.2f;
                B("FridgeBody", new Vector3(x, 1.2f, D - 0.7f), new Vector3(3.8f, 2.4f, 1.2f), fridge, true);
                B("FridgeGlass", new Vector3(x, 1.2f, D - 1.32f), new Vector3(3.6f, 2.2f, 0.05f), glass);
                B("FridgeLight", new Vector3(x, 2.35f, D - 1.28f), new Vector3(3.6f, 0.06f, 0.05f), lampBlue);
                Product prod = Catalog[(i * 3 + 1) % Catalog.Length];
                Pick pk = new Pick(); pk.pos = new Vector3(x, 0, D - 2.8f); pk.product = prod; picks.Add(pk);
                for (int t = 0; t < 4; t++)
                    for (int k = 0; k < 11; k++)
                        Prim(PrimitiveType.Cylinder, new Vector3(x - 1.65f + k * 0.33f, 0.45f + t * 0.5f, D - 1.0f), new Vector3(0.14f, 0.13f, 0.14f), MaterialLibrary.Cloth(k % 2 == 0 ? prod.color : ProductColor(k + t + i)));
            }
        }

        void BuildProduceBins()
        {
            Material crate = MaterialLibrary.Wood;
            Color[] fruit = { new Color(0.85f, 0.12f, 0.1f), new Color(0.98f, 0.85f, 0.15f), new Color(0.4f, 0.75f, 0.2f), new Color(0.98f, 0.55f, 0.1f), new Color(0.6f, 0.15f, 0.4f) };
            string[] names = { "Elma", "Muz", "Salatalık", "Portakal", "Patlıcan" };
            int[] price = { 2, 2, 2, 3, 3 };
            for (int i = 0; i < 5; i++)
            {
                float z = 10.5f + i * 2.6f;
                B("Crate", new Vector3(-13.3f, 0.35f, z), new Vector3(1.5f, 0.7f, 2.0f), crate, true);
                Material fm = MaterialLibrary.Cloth(fruit[i]);
                for (int a = 0; a < 5; a++)
                    for (int b = 0; b < 7; b++)
                        Prim(PrimitiveType.Sphere, new Vector3(-13.3f + (a - 2) * 0.27f, 0.78f + ((a + b) & 1) * 0.05f, z - 0.85f + b * 0.28f), Vector3.one * 0.22f, fm);
                Pick pk = new Pick(); pk.pos = new Vector3(-11.6f, 0, z); pk.product = new Product(names[i], price[i], 5, fruit[i]); picks.Add(pk);
            }
        }

        void BuildCheckout(Material metal, Material dark, Material green)
        {
            // main till: counter, conveyor belt, register, card reader, sweets rack, queue rails
            B("Counter", new Vector3(-10f, 0.5f, 6.9f), new Vector3(6f, 1.0f, 1.2f), MaterialLibrary.Cloth(new Color(0.12f, 0.55f, 0.28f)), true);
            B("CounterTop", new Vector3(-10f, 1.02f, 6.9f), new Vector3(6.2f, 0.06f, 1.35f), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.88f)));
            B("Belt", new Vector3(-11.6f, 1.07f, 6.6f), new Vector3(2.4f, 0.04f, 0.7f), dark);
            B("Register", new Vector3(-8.3f, 1.3f, 7.1f), new Vector3(0.55f, 0.4f, 0.45f), dark);
            B("RegisterScreen", new Vector3(-8.3f, 1.55f, 7.0f), new Vector3(0.45f, 0.25f, 0.04f), MaterialLibrary.Neon(new Color(0.3f, 1f, 0.5f), "regscreen"));
            B("CardReader", new Vector3(-8.9f, 1.1f, 6.5f), new Vector3(0.18f, 0.08f, 0.12f), metal);
            B("TillSign", new Vector3(-10f, 3.1f, 7.2f), new Vector3(2.2f, 0.5f, 0.1f), MaterialLibrary.Neon(new Color(1f, 0.6f, 0.15f), "tillsign"));
            for (int i = 0; i < 8; i++)   // impulse-buy sweets
                B("Sweet", new Vector3(-13f + i * 0.28f, 1.35f, 6.6f), new Vector3(0.2f, 0.25f, 0.12f), MaterialLibrary.Cloth(ProductColor(i + 2)));
            // queue rail
            for (int i = 0; i < 3; i++) B("RailPost", new Vector3(-8.2f, 0.5f, 2f + i * 1.6f), new Vector3(0.06f, 1f, 0.06f), metal);
            B("RailBar", new Vector3(-8.2f, 0.95f, 3.6f), new Vector3(0.04f, 0.04f, 3.4f), MaterialLibrary.Cloth(new Color(0.9f, 0.2f, 0.2f)));
            // a second (closed) till
            B("Counter2", new Vector3(-3.5f, 0.5f, 6.9f), new Vector3(3.5f, 1.0f, 1.2f), MaterialLibrary.Cloth(new Color(0.5f, 0.5f, 0.52f)), true);
            B("Closed", new Vector3(-3.5f, 1.6f, 6.4f), new Vector3(1.0f, 0.35f, 0.05f), MaterialLibrary.Neon(new Color(1f, 0.25f, 0.25f), "closedsign"));
        }

        void BuildCarts()
        {
            Material metal = MaterialLibrary.Metal;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = new Vector3(5f + i * 0.0f, 0f, 2.2f + i * 1.3f);
                B("CartBasket", p + new Vector3(0, 0.7f, 0), new Vector3(0.6f, 0.4f, 0.9f), metal);
                B("CartBase", p + new Vector3(0, 0.25f, 0), new Vector3(0.5f, 0.05f, 0.8f), metal);
                B("CartHandle", p + new Vector3(0, 1.0f, -0.45f), new Vector3(0.6f, 0.04f, 0.04f), metal);
            }
        }
    }

    /// <summary>People inside an interior: shoppers browsing the aisles, customers in the queue and the cashier.</summary>
    public class InteriorNpc : MonoBehaviour
    {
        public enum Role { Shopper, Queue, Cashier, Leaving }
        public Role Role_;
        private CharacterRig rig;
        private Vector3 target;
        private Vector3 facing;
        private float wait;
        private bool panic;
        private InteriorManager owner;
        private bool atTarget;
        public Func<Vector3> Wander;   // custom waypoint source (other interiors)
        public static Action<CharacterStyle> Dress;   // school uniforms and the like
        public static Color CashierColor = new Color(0.12f, 0.55f, 0.28f);

        public static InteriorNpc Create(Vector3 pos, System.Random rng, Role role, InteriorManager owner, bool cashier)
        {
            GameObject go = new GameObject(cashier ? "Cashier" : "Customer");
            go.transform.position = pos;
            InteriorNpc n = go.AddComponent<InteriorNpc>();
            n.owner = owner;
            n.Role_ = role;
            CharacterStyle style = CharacterBuilder.RandomStyle(rng);
            if (cashier) { style.shirt = CashierColor; style.hatOn = true; style.hat = CashierColor; style.sunglasses = false; }
            if (Dress != null) Dress(style);
            n.rig = CharacterBuilder.Build(go.transform, style, false, cashier ? "Cashier" : "Customer");
            n.target = pos;
            n.wait = (float)rng.NextDouble() * 3f;
            return n;
        }

        public CharacterRig Rig { get { return rig; } }
        public void SnapFacing(Vector3 dir) { facing = dir; transform.rotation = Quaternion.LookRotation(dir); }
        public void Gesture(CharacterAnimator.Gesture g, float seconds) { if (rig != null) rig.anim.PlayGesture(g, seconds); }
        public void Panic() { panic = true; }

        public void SetTarget(Vector3 t, Vector3 faceDir, bool snap)
        {
            target = t; facing = faceDir; atTarget = false;
            if (snap) { transform.position = t; atTarget = true; transform.rotation = Quaternion.LookRotation(faceDir); }
        }

        public void Leave(Vector3 exit)
        {
            Role_ = Role.Leaving; target = exit; atTarget = false;
        }

        void Update()
        {
            if (owner == null || !(owner.Inside || ShopPortals.Live) || rig == null) return;
            if (Role_ == Role.Cashier) { if (panic) rig.anim.PlayGesture(CharacterAnimator.Gesture.Shrug, 0.5f); return; }

            Vector3 to = target - transform.position; to.y = 0;
            float dist = to.magnitude;
            if (Role_ == Role.Shopper && panic) { rig.anim.SetMove(0f, true); return; }   // frozen with fear

            if (dist > 0.3f)
            {
                float speed = Role_ == Role.Leaving ? 1.6f : 1.35f;
                Vector3 dir = to.normalized;
                transform.position += dir * speed * Time.deltaTime;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 7f);
                rig.anim.SetMove(speed, true);
                atTarget = false;
                return;
            }
            rig.anim.SetMove(0f, true);
            if (Role_ == Role.Leaving) { Destroy(gameObject); return; }
            if (Role_ == Role.Queue)
            {
                if (facing.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), Time.deltaTime * 6f);
                return;
            }
            // shopper: look at the shelf, grab something, move on
            wait -= Time.deltaTime;
            if (!atTarget)
            {
                atTarget = true;
                wait = UnityEngine.Random.Range(2f, 5f);
                rig.anim.PlayGesture(UnityEngine.Random.value < 0.6f ? CharacterAnimator.Gesture.Point : CharacterAnimator.Gesture.Drink, wait);
            }
            if (wait <= 0f) { target = Wander != null ? Wander() : owner.World(owner.RandomAisleSpot()); atTarget = false; }
        }
    }
}
