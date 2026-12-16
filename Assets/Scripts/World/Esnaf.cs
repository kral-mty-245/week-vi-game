using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The small shops of Ortaköy: grocer, butcher, baker, nuts and spices, florist. One room, dressed per trade, with an old,
    /// friendly shopkeeper, a neighbour drinking tea and a glass of tea on the house. Also the warm "welcome" in every other shop.
    /// </summary>
    public class Esnaf : MonoBehaviour
    {
        public static Esnaf I;
        static readonly Vector3 Base = new Vector3(2400f, 0f, 1800f);
        const float W = 9f, D = 9f, H = 3.2f;

        class Good { public string name; public int price, heal, bread; public Good(string n, int p, int h, int b = 0) { name = n; price = p; heal = h; bread = b; } }

        readonly Dictionary<string, Transform> rooms = new Dictionary<string, Transform>();
        Transform root; GameObject folk; CharacterRig keeper, guest;
        ShopInstance current; string trade = "", who = ""; bool entered, wasInside; float chatAt; int chat;
        public bool Entered { get { return entered; } }
        /// <summary>6.0: a story scene brings its own people.</summary>
        public void StoryHide() { if (folk != null) folk.SetActive(false); }

        public static bool Handles(ShopKind k) { return k == ShopKind.Bakkal || k == ShopKind.Butcher || k == ShopKind.Bakery || k == ShopKind.Florist; }
        static bool Nuts(string n) { return n.Contains("Kuruyemiş") || n.Contains("Aktar") || n.Contains("Malatya"); }
        public static bool SellsBread(ShopInstance s) { return s.kind == ShopKind.Bakery || s.kind == ShopKind.Market || s.kind == ShopKind.Bakkal && !Nuts(s.name); }

        void Awake() { I = this; }

        static string TradeOf(ShopInstance s) { return s.kind == ShopKind.Butcher ? "kasap" : s.kind == ShopKind.Bakery ? "firin" : s.kind == ShopKind.Florist ? "cicek" : Nuts(s.name) ? "kuru" : "bakkal"; }

        static Good[] Goods(string t)
        {
            switch (t)
            {
                case "kasap": return new[] { new Good("Yarım kilo kıyma", 12, 15), new Good("Kuzu pirzola", 20, 25), new Good("Kangal sucuk", 9, 12) };
                case "firin": return new[] { new Good("2 ekmek", 4, 0, 2), new Good("Sıcak simit", 2, 8), new Good("Peynirli poğaça", 3, 10) };
                case "kuru": return new[] { new Good("Karışık kuruyemiş", 8, 12), new Good("Gün kurusu kayısı", 6, 10), new Good("Ihlamur ve adaçayı", 5, 15) };
                case "cicek": return new[] { new Good("Kırmızı gül", 8, 0), new Good("Papatya buketi", 12, 0), new Good("Saksıda menekşe", 10, 0) };
            }
            return new[] { new Good("2 ekmek", 4, 0, 2), new Good("Beyaz peynir ve zeytin", 9, 18), new Good("Soğuk gazoz", 3, 6) };
        }

        static string[] Hello(string t)
        {
            switch (t)
            {
                case "kasap": return new[] { "Ooo, hoş geldin aslanım! Bugün kıyma pamuk gibi.", "Buyur evladım, köftelik mi olsun, ızgaralık mı?" };
                case "firin": return new[] { "Hoş geldin yavrum! Fırından yeni çıktı, eline sıcak gelir.", "Gel evladım gel, mis gibi ekmek kokusu var." };
                case "kuru": return new[] { "Hoş geldin evladım, bir avuç fındık al, ikram!", "Buyur kuzum, kayısı Malatya'dan bu sabah geldi." };
                case "cicek": return new[] { "Hoş geldin canım! Kime çiçek alıyoruz bakayım?", "Buyur evladım, menekşeler bugün açtı." };
            }
            return new[] { "Hoş geldin evladım! Ne lazımsa söyle, yoksa da buluruz.", "Ooo mahallemizin yakışıklısı gelmiş, buyur!", "Gel yavrum gel, soluklan biraz." };
        }

        static readonly string[] Talk =
        {
            "Otuz beş yıldır buradayım evladım. Seni de torunum gibi severim.", "Bizim mahallede kimse kimseye yabancı değil, ihtiyacın olursa çekinme.", "Paran çıkışmazsa dert etme, deftere yazarız.",
            "Yukarıdaki teyzeler balkondan sepet sallar, biz de ekmeği koyarız. Güzel günler.", "Akşam maçı var, gel dükkânda beraber izleriz.", "Annene babana selam söyle, unutma ha!",
            "Çocuklar parkta top oynuyor. Biz de oynardık, dizler gitti tabii.", "Boğaz'ın havası başka evladım. Sabah erkenden in, bir çay iç orada."
        };

        // ------------------------------------------------------------------ enter / leave
        public bool Prepare(ShopInstance shop, out Vector3 b, out float w)
        {
            b = Base; w = W;
            if (entered || shop == null) return false;
            Release();
            current = shop; trade = TradeOf(shop);
            if (!rooms.TryGetValue(trade, out root)) { Build(trade); rooms[trade] = root; }
            root.gameObject.SetActive(true);
            folk = new GameObject("EsnafFolk"); folk.transform.SetParent(transform, false); folk.transform.position = Base;
            int sd = shop.seed; bool lady = trade == "cicek";
            Color apron = trade == "kasap" ? new Color(0.75f, 0.12f, 0.14f) : trade == "firin" ? new Color(0.95f, 0.94f, 0.9f) : new Color(0.2f, 0.34f, 0.5f);
            keeper = lady ? Folk.Teyze(folk.transform, sd) : Folk.Amca(folk.transform, sd, apron, trade != "firin" && (sd & 1) == 0);
            string[] men = { "Hasan", "Mehmet", "İsmail", "Kemal", "Osman", "Hüseyin", "Rıza" };
            who = lady ? "Nermin Teyze" : men[Mathf.Abs(sd) % men.Length] + (trade == "kasap" || trade == "firin" ? " Usta" : " Amca");
            keeper.transform.localPosition = new Vector3(0.3f, 0f, 7.35f); keeper.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            guest = Folk.Amca(folk.transform, sd + 77, Color.clear, true);
            guest.transform.localPosition = new Vector3(-3.35f, -0.06f, 3.2f); guest.transform.localRotation = Quaternion.Euler(0f, 100f, 0f); guest.anim.SetSeated(true);
            CubeAnimator ga = guest.GetComponent<CubeAnimator>(); if (ga != null) ga.BaseOverride = "sit_relax";
            return true;
        }

        public void Release()
        {
            if (entered) return;
            if (root != null) root.gameObject.SetActive(false);
            if (folk != null) Destroy(folk);
            folk = null; keeper = null; guest = null; current = null;
        }

        public void Enter(ShopInstance shop)
        {
            GameManager g = GameManager.I;
            if (entered || shop == null || g == null || g.Player == null || InteriorManager.I == null) return;
            Vector3 b; float w;
            if (current != shop || folk == null) Prepare(shop, out b, out w);
            entered = true;
            InteriorManager.I.BeginExternal(shop.entrance, Interact);
            if (!ShopPortals.Crossing) { g.Player.Teleport(Base + new Vector3(0f, 0.1f, 2.2f), 0f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); }
            g.Notify(shop.name, UITheme.Cyan);
            string[] h = Hello(trade); Say(h[UnityEngine.Random.Range(0, h.Length)]);
            if (keeper != null) keeper.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 2f);
        }

        public void Leave()
        {
            if (!entered) return;
            GameManager g = GameManager.I;
            Vector3 back = InteriorManager.I.ReturnPosition;
            entered = false;
            InteriorManager.I.EndExternal();
            Say(trade == "cicek" ? "Güle güle canım, yine gel!" : "Güle güle evladım, yine bekleriz!");
            if (!ShopPortals.Crossing && g != null && g.Player != null) { g.Player.Teleport(back, 180f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); }
            if (!ShopPortals.Live) Release();
        }

        void Say(string t) { Subtitles.Say(who, t, new Color(1f, 0.82f, 0.45f)); }

        string Interact(bool can, Vector3 pos)
        {
            if (!entered || !can || folk != null && !folk.activeSelf) return "";
            Vector3 l = pos - Base; bool e = GInput.GetKeyDown(KeyCode.E);
            if (l.z < 2.2f && Mathf.Abs(l.x) < 2f) { if (e) { Leave(); return ""; } return "[E]  Dışarı çık"; }
            if (l.z > 3.9f && Mathf.Abs(l.x) < 3.2f) { if (e) { Open(); return ""; } return "[E]  " + who + "  ·  alışveriş, sohbet"; }
            if ((new Vector2(l.x, l.z) - new Vector2(-3f, 3.2f)).magnitude < 1.9f)
            {
                if (e) { Subtitles.Say("Komşu", Talk[UnityEngine.Random.Range(0, Talk.Length)], new Color(0.7f, 0.9f, 1f)); if (guest != null) guest.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 2.5f); return ""; }
                return "[E]  Komşu amcayla sohbet et";
            }
            return "";
        }

        public void Open()
        {
            GameManager g = GameManager.I; List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            foreach (Good it in Goods(trade)) { Good k = it; o.Add(new InteriorManager.ChoiceOption(k.name + "  ·  $" + k.price, () => Buy(k), UITheme.Amber)); }
            o.Add(new InteriorManager.ChoiceOption("Çayını iç, sohbet et  ·  ikram", () => { InteriorManager.I.CloseChoice(); Tea(); }, UITheme.Good));
            o.Add(new InteriorManager.ChoiceOption("Hayırlı işler, kolay gelsin", InteriorManager.I.CloseChoice, UITheme.Muted));
            InteriorManager.I.ShowChoice(current.name.ToUpper(new System.Globalization.CultureInfo("tr-TR")), "<color=#FFD070>" + who + "</color>\n" + Talk[Mathf.Abs(chat++ + current.seed) % Talk.Length] + "\n\n<color=#4EE38E>NAKİT  " + UIFactory.Money(g.Money) + "</color>", o);
        }

        void Buy(Good k)
        {
            GameManager g = GameManager.I; InteriorManager.I.CloseChoice();
            if (g.Money < k.price)
            {
                // a neighbour is never sent away without bread
                if (k.bread > 0) { Neighbours.Bread += k.bread; Say("Paran çıkışmadı mı? Dert etme evladım, deftere yazarım. Al ekmeğini."); return; }
                Say("Canın sağ olsun evladım, sonra getirirsin."); return;
            }
            if (!g.SpendMoney(k.price)) return;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f);
            if (k.heal > 0) g.HealPlayer(k.heal);
            Neighbours.Bread += k.bread;
            g.Notify(k.name + (k.heal > 0 ? "  ·  can +" + k.heal : ""), UITheme.Good);
            Say(trade == "kasap" ? "Afiyet olsun aslanım, yağını da aldım." : trade == "cicek" ? "Verdiğin kişi çok sevinecek, göreceksin." : k.bread > 0 ? "Buyur yavrum, sıcak sıcak. Ucundan yersin artık!" : "Afiyet şeker olsun evladım.");
            if (keeper != null) keeper.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 2f);
        }

        void Tea()
        {
            Say(Talk[UnityEngine.Random.Range(0, Talk.Length)]);
            if (GameManager.I.Player.Avatar != null) GameManager.I.Player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Drink, 2.5f);
            if (Time.time > chatAt) { chatAt = Time.time + 45f; GameManager.I.HealPlayer(6); GameManager.I.Notify("Demli çay  ·  can +6", UITheme.Good); }
        }

        /// <summary>Opening words in the shops that have rooms of their own (pharmacy, market, barber…).</summary>
        void Update()
        {
            InteriorManager m = InteriorManager.I; GameManager g = GameManager.I;
            if (m == null || g == null || g.Player == null) return;
            if (entered && keeper != null) { CubeAnimator a = keeper.GetComponent<CubeAnimator>(); if (a != null) a.LookAt(g.Player.transform.position + Vector3.up * 1.5f, 0.5f); }
            bool now = m.Inside;
            if (now == wasInside) return;
            wasInside = now;
            if (!now || !OrtakoyMap.GameMode || entered || OrtakoyMap.I == null) return;
            ShopInstance s = OrtakoyMap.I.ShopAt(m.ReturnPosition);
            if (s == null) return;
            string n, t;
            switch (s.kind)
            {
                case ShopKind.Pharmacy: n = "Eczacı"; t = "Hoş geldiniz, geçmiş olsun! Oturun şöyle, tansiyonunuza da bakalım, ücretsiz."; break;
                case ShopKind.Market: n = "Kasiyer"; t = s.name + "'a hoş geldiniz! Kolay gelsin, aradığınızı bulamazsanız seslenin."; break;
                case ShopKind.Greengrocer: n = "Manav Dursun Amca"; t = "Buyur evladım, domates bahçe domatesi. Tadına bak, beğenmezsen alma!"; break;
                case ShopKind.Salon: n = "Berber"; t = "Sıhhatler olsun şimdiden abim, geç otur, çayın geliyor."; break;
                case ShopKind.Cafe: case ShopKind.Restaurant: case ShopKind.Burger: case ShopKind.Pizza: n = "Garson"; t = "Hoş geldiniz efendim, cam kenarı boş, buyurun!"; break;
                case ShopKind.Bank: n = "Banka görevlisi"; t = "Hoş geldiniz, hemen yardımcı olalım."; break;
                case ShopKind.Hotel: n = "Resepsiyon"; t = "Hoş geldiniz efendim, Ortaköy'de misafirimizsiniz."; break;
                case ShopKind.Library: n = "Kırtasiyeci"; t = "Hoş geldin evladım, defter kalem ne lazımsa buradayım."; break;
                default: n = s.name; t = "Hoş geldin komşum, buyur!"; break;
            }
            Subtitles.Say(n, t, new Color(1f, 0.82f, 0.45f));
        }

        // ------------------------------------------------------------------ the room
        GameObject B(string n, Vector3 c, Vector3 s, Color col, bool solid = false) { return MeshFactory.Box(root, n, c, s, MaterialLibrary.Cloth(col), solid); }
        void Bulb(Vector3 p, Color c)
        {
            GameObject g = new GameObject("EsnafLight"); g.transform.SetParent(root, false); g.transform.localPosition = p;
            Light l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 9f; l.intensity = 2.3f; l.color = c; l.shadows = LightShadows.None;
            MeshFactory.Box(root, "Lamp", p + Vector3.up * 0.3f, new Vector3(0.5f, 0.05f, 0.5f), MaterialLibrary.Neon(new Color(1f, 0.95f, 0.82f), "esnaflamp"));
        }

        void Build(string t)
        {
            root = new GameObject("Esnaf_" + t).transform; root.SetParent(transform, false); root.position = Base;
            System.Random r = new System.Random(t.GetHashCode());
            Color wall = new Color(0.94f, 0.88f, 0.75f), floor = new Color(0.55f, 0.42f, 0.3f), trim = new Color(0.45f, 0.28f, 0.16f), wood = new Color(0.5f, 0.32f, 0.18f), white = new Color(0.95f, 0.95f, 0.93f);
            if (t == "kasap") { wall = white; floor = new Color(0.8f, 0.78f, 0.75f); trim = new Color(0.72f, 0.1f, 0.12f); }
            if (t == "cicek") { wall = new Color(0.82f, 0.9f, 0.8f); trim = new Color(0.3f, 0.5f, 0.3f); }
            B("Floor", new Vector3(0f, -0.1f, D / 2f), new Vector3(W + 1f, 0.2f, D + 1f), floor, true);
            for (int x = 0; x < 9; x++) for (int z = 0; z < 9; z++) if (((x + z) & 1) == 0) B("Tile", new Vector3(-4f + x, 0.004f, 0.5f + z), new Vector3(0.98f, 0.008f, 0.98f), floor * 1.16f);
            B("Ceiling", new Vector3(0f, H + 0.1f, D / 2f), new Vector3(W + 1f, 0.2f, D + 1f), white, true);
            B("WallBack", new Vector3(0f, H / 2f, D + 0.15f), new Vector3(W + 0.6f, H, 0.3f), wall, true);
            B("WallL", new Vector3(-W / 2f - 0.15f, H / 2f, D / 2f), new Vector3(0.3f, H, D), wall, true); B("WallR", new Vector3(W / 2f + 0.15f, H / 2f, D / 2f), new Vector3(0.3f, H, D), wall, true);
            for (int s = -1; s <= 1; s += 2) B("Front", new Vector3(s * 3f, H / 2f, -0.15f), new Vector3(3f, H, 0.3f), wall, true);
            B("Header", new Vector3(0f, H - 0.35f, -0.15f), new Vector3(3f, 0.7f, 0.3f), wall);
            B("DoorStop", new Vector3(0f, 1.5f, -0.4f), new Vector3(3f, 3f, 0.2f), wall, true).GetComponent<MeshRenderer>().enabled = false;
            MeshFactory.ExitDoor(root, new Vector3(0f, 0f, -0.2f), 3f, H - 0.7f);
            B("Dado", new Vector3(0f, 0.5f, D - 0.01f), new Vector3(W, 1f, 0.02f), trim); for (int s = -1; s <= 1; s += 2) B("Dado", new Vector3(s * (W / 2f - 0.01f), 0.5f, D / 2f), new Vector3(0.02f, 1f, D), trim);

            // counter with a glass case, a scale and the till
            B("Counter", new Vector3(0.3f, 0.45f, 6.2f), new Vector3(5f, 0.9f, 0.8f), t == "kasap" ? white : wood, true); B("CounterTop", new Vector3(0.3f, 0.93f, 6.2f), new Vector3(5.1f, 0.06f, 0.9f), t == "kasap" ? new Color(0.75f, 0.75f, 0.78f) : wood * 1.25f);
            MeshFactory.Box(root, "Case", new Vector3(-0.8f, 1.2f, 6.2f), new Vector3(2.4f, 0.5f, 0.72f), MaterialLibrary.Glass("esnafcase", new Color(0.85f, 0.95f, 1f, 0.16f), 0.1f), false, false);
            B("CaseTop", new Vector3(-0.8f, 1.46f, 6.2f), new Vector3(2.44f, 0.03f, 0.76f), trim);
            B("Scale", new Vector3(1.2f, 1.04f, 6.25f), new Vector3(0.4f, 0.16f, 0.34f), new Color(0.7f, 0.72f, 0.75f)); B("ScalePan", new Vector3(1.2f, 1.15f, 6.2f), new Vector3(0.44f, 0.03f, 0.34f), new Color(0.85f, 0.86f, 0.88f));
            B("Till", new Vector3(2.2f, 1.1f, 6.25f), new Vector3(0.45f, 0.28f, 0.4f), new Color(0.18f, 0.18f, 0.2f)); B("TillKeys", new Vector3(2.2f, 1.2f, 6.02f), new Vector3(0.36f, 0.1f, 0.06f), white);
            Folk.TeaGlass(root, new Vector3(0.75f, 0.96f, 6f));
            // a stool, a low table and tea for the neighbour
            B("Stool", new Vector3(-3.35f, 0.22f, 3.2f), new Vector3(0.42f, 0.44f, 0.42f), wood, true); B("LowTable", new Vector3(-2.65f, 0.25f, 3.1f), new Vector3(0.5f, 0.5f, 0.5f), wood * 1.2f); Folk.TeaGlass(root, new Vector3(-2.65f, 0.5f, 3.1f));
            // blue glass bead against the evil eye
            for (int q = 0; q < 3; q++) { GameObject e = Folk.Cyl(root, new Vector3(0f, 2.75f, D - 0.04f - q * 0.02f), 0.2f - q * 0.06f, 0.012f, q == 0 ? new Color(0.05f, 0.15f, 0.65f) : q == 1 ? white : new Color(0.1f, 0.1f, 0.15f), "Nazar"); e.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); }

            Color[] pack = { new Color(0.85f, 0.2f, 0.2f), new Color(0.2f, 0.45f, 0.8f), new Color(0.95f, 0.78f, 0.2f), new Color(0.25f, 0.6f, 0.35f), new Color(0.95f, 0.55f, 0.2f), white, new Color(0.5f, 0.3f, 0.6f) };
            Color crust = new Color(0.78f, 0.5f, 0.22f);
            if (t == "bakkal" || t == "kuru")
            {
                for (int s = -1; s <= 1; s += 2) Shelf(new Vector3(s * 4.2f, 0f, 6f), 4.4f, true, s, pack, r);
                Shelf(new Vector3(0f, 0f, 8.72f), 6.4f, false, 1, pack, r);
            }
            if (t == "bakkal")
            {
                for (int q = 0; q < 9; q++) Folk.Ball(root, new Vector3(-1.75f + q * 0.24f, 1.06f + (q % 2) * 0.1f, 6.2f), new Vector3(0.2f, 0.14f, 0.5f), crust, "Loaf");
                Crates(new Vector3(3.2f, 0f, 2.6f), r); B("Fridge", new Vector3(-4f, 1f, 1.2f), new Vector3(0.8f, 2f, 1f), new Color(0.75f, 0.12f, 0.14f), true);
                for (int y = 0; y < 4; y++) for (int z = 0; z < 5; z++) Folk.Cyl(root, new Vector3(-3.56f, 0.4f + y * 0.42f, 0.84f + z * 0.18f), 0.035f, 0.12f, pack[(y + z) % 5], "Bottle");
            }
            else if (t == "kuru")
            {
                Color[] nut = { new Color(0.55f, 0.35f, 0.2f), new Color(0.92f, 0.6f, 0.2f), new Color(0.75f, 0.68f, 0.45f), new Color(0.4f, 0.22f, 0.14f), new Color(0.7f, 0.15f, 0.12f), new Color(0.5f, 0.55f, 0.25f), new Color(0.85f, 0.8f, 0.68f) };
                for (int q = 0; q < 6; q++) Sack(new Vector3(2.6f + (q % 2) * 0.95f, 0f, 1.6f + (q / 2) * 1f), nut[q]);
                for (int q = 0; q < 7; q++) B("Tray", new Vector3(-1.8f + q * 0.33f, 1.02f, 6.2f), new Vector3(0.28f, 0.1f, 0.6f), nut[q]);
            }
            else if (t == "kasap")
            {
                Color meat = new Color(0.7f, 0.14f, 0.15f), fat = new Color(0.95f, 0.82f, 0.78f);
                for (int q = 0; q < 8; q++) { B("Cut", new Vector3(-1.8f + q * 0.29f, 1.02f, 6.05f), new Vector3(0.22f, 0.1f, 0.26f), q % 3 == 1 ? new Color(0.85f, 0.4f, 0.38f) : meat); B("Fat", new Vector3(-1.8f + q * 0.29f, 1.05f, 6.18f), new Vector3(0.22f, 0.05f, 0.05f), fat); Folk.Ball(root, new Vector3(-1.8f + q * 0.29f, 1.04f, 6.4f), new Vector3(0.2f, 0.12f, 0.2f), q % 2 == 0 ? meat : fat, "Cut"); }
                B("Rail", new Vector3(0f, 2.5f, 8.4f), new Vector3(7f, 0.05f, 0.05f), new Color(0.7f, 0.7f, 0.72f));
                for (int q = 0; q < 6; q++) { B("Hook", new Vector3(-3f + q * 1.2f, 2.38f, 8.4f), new Vector3(0.02f, 0.22f, 0.02f), new Color(0.7f, 0.7f, 0.72f)); if (q % 2 == 0) Folk.Ball(root, new Vector3(-3f + q * 1.2f, 1.75f, 8.4f), new Vector3(0.42f, 1.15f, 0.3f), meat, "Side"); else for (int k = 0; k < 4; k++) Folk.Ball(root, new Vector3(-3.12f + q * 1.2f + k * 0.08f, 1.95f - (k % 2) * 0.1f, 8.4f), new Vector3(0.08f, 0.6f, 0.08f), new Color(0.55f, 0.12f, 0.1f), "Sucuk"); }
                for (int x = 0; x < 15; x++) for (int y = 0; y < 5; y++) if (((x + y) & 1) == 0) B("WallTile", new Vector3(-4.2f + x * 0.6f, 1.2f + y * 0.4f, D - 0.005f), new Vector3(0.58f, 0.38f, 0.02f), new Color(0.88f, 0.9f, 0.92f));
                B("Block", new Vector3(3.4f, 0.45f, 7.8f), new Vector3(0.8f, 0.9f, 0.8f), wood * 1.3f, true); B("Cleaver", new Vector3(3.4f, 0.96f, 7.7f), new Vector3(0.34f, 0.02f, 0.14f), new Color(0.8f, 0.82f, 0.85f));
            }
            else if (t == "firin")
            {
                // the stone oven with its fire
                B("Oven", new Vector3(0.6f, 1.2f, 8.75f), new Vector3(3.6f, 2.4f, 0.5f), new Color(0.6f, 0.32f, 0.22f), true); for (int y = 0; y < 8; y++) B("Joint", new Vector3(0.6f, 0.3f * y + 0.15f, 8.495f), new Vector3(3.6f, 0.02f, 0.01f), new Color(0.78f, 0.7f, 0.6f));
                B("Mouth", new Vector3(0.6f, 1.3f, 8.485f), new Vector3(1.5f, 0.6f, 0.02f), new Color(0.08f, 0.05f, 0.04f)); MeshFactory.Box(root, "Fire", new Vector3(0.6f, 1.12f, 8.47f), new Vector3(1.3f, 0.18f, 0.02f), MaterialLibrary.Neon(new Color(1f, 0.45f, 0.1f), "ovenfire"));
                for (int s = -1; s <= 1; s += 2) for (int y = 0; y < 4; y++)
                {
                    float bx = s * 4.15f; B("Rack", new Vector3(bx, 0.6f + y * 0.55f, 5.5f), new Vector3(0.6f, 0.04f, 4.2f), wood, y == 1);
                    for (int z = 0; z < 11; z++) Folk.Ball(root, new Vector3(bx, 0.71f + y * 0.55f, 3.6f + z * 0.38f), y % 2 == 0 ? new Vector3(0.5f, 0.17f, 0.24f) : new Vector3(0.3f, 0.2f, 0.3f), crust * (0.88f + 0.22f * (float)r.NextDouble()), "Loaf");
                }
                for (int q = 0; q < 12; q++) { float x = -1.8f + (q % 6) * 0.38f, z = 6.05f + (q / 6) * 0.3f; if (q < 6) for (int k = 0; k < 8; k++) Folk.Ball(root, new Vector3(x + Mathf.Cos(k * 0.785f) * 0.09f, 1f, z + Mathf.Sin(k * 0.785f) * 0.09f), Vector3.one * 0.075f, crust * 0.9f, "Simit"); else Folk.Ball(root, new Vector3(x, 1.01f, z), new Vector3(0.18f, 0.12f, 0.14f), crust * 1.15f, "Pogaca"); }
                Sack(new Vector3(3.4f, 0f, 1.6f), white); Sack(new Vector3(3.5f, 0f, 2.4f), white);
            }
            else if (t == "cicek")
            {
                Color[] fl = { new Color(0.88f, 0.12f, 0.2f), new Color(0.98f, 0.82f, 0.2f), new Color(0.95f, 0.55f, 0.75f), new Color(0.6f, 0.35f, 0.8f), white, new Color(0.98f, 0.5f, 0.2f) };
                for (int q = 0; q < 16; q++)
                {
                    bool left = q < 8; Vector3 p = new Vector3(left ? -3.9f + (q % 2) * 0.55f : 3.4f + (q % 2) * 0.6f, (q % 2 == 0) == left ? 0.5f : 0f, (left ? 4.4f : 1.4f) + ((q % 8) / 2) * 1.05f);
                    if (p.y > 0f) B("Step", new Vector3(p.x, 0.25f, p.z), new Vector3(0.6f, 0.5f, 1f), wood);
                    Folk.Cyl(root, p + Vector3.up * 0.2f, 0.19f, 0.2f, new Color(0.35f, 0.42f, 0.45f), "Bucket");
                    for (int k = 0; k < 9; k++) { float a = k * 0.7f, d = k == 0 ? 0f : 0.16f; Vector3 h = p + new Vector3(Mathf.Cos(a) * d, 0.75f + 0.12f * (float)r.NextDouble(), Mathf.Sin(a) * d); B("Stem", h - Vector3.up * 0.2f, new Vector3(0.015f, 0.4f, 0.015f), new Color(0.2f, 0.5f, 0.2f)); Folk.Ball(root, h, Vector3.one * 0.12f, fl[q % fl.Length], "Flower"); }
                }
                for (int q = 0; q < 7; q++) { Folk.Cyl(root, new Vector3(-1.7f + q * 0.3f, 1.02f, 6.2f), 0.08f, 0.07f, new Color(0.7f, 0.38f, 0.24f), "Pot"); Folk.Ball(root, new Vector3(-1.7f + q * 0.3f, 1.18f, 6.2f), Vector3.one * 0.2f, q % 2 == 0 ? new Color(0.25f, 0.55f, 0.28f) : fl[q % fl.Length], "Plant"); }
                Shelf(new Vector3(0f, 0f, 8.72f), 6.4f, false, 1, fl, r);
            }
            Bulb(new Vector3(-1.8f, H - 0.4f, 3f), new Color(1f, 0.93f, 0.8f)); Bulb(new Vector3(1.8f, H - 0.4f, 5.4f), new Color(1f, 0.93f, 0.8f)); Bulb(new Vector3(0f, H - 0.4f, 7.9f), new Color(1f, 0.9f, 0.75f));
            List<GameObject> l = new List<GameObject>();
            foreach (MeshRenderer m in root.GetComponentsInChildren<MeshRenderer>()) { MeshFilter f = m.GetComponent<MeshFilter>(); if (m.enabled && m.GetComponent<TextMesh>() == null && f != null && f.sharedMesh != null && f.sharedMesh.isReadable) l.Add(m.gameObject); }
            try { StaticBatchingUtility.Combine(l.ToArray(), root.gameObject); } catch (Exception) { }
        }

        void Shelf(Vector3 p, float len, bool side, int s, Color[] pack, System.Random r)
        {
            Color wood = new Color(0.48f, 0.31f, 0.18f);
            Vector3 S(float a, float h, float d) { return side ? new Vector3(d, h, a) : new Vector3(a, h, d); }
            for (int y = 0; y < 5; y++)
            {
                B("Board", p + Vector3.up * (0.35f + y * 0.5f), S(len, 0.04f, 0.42f), wood, y == 1);
                if (y == 4) break;
                for (float a = -len / 2f + 0.14f; a < len / 2f - 0.1f; a += 0.23f)
                {
                    if (r.Next(11) == 0) continue;
                    float h = 0.16f + (float)r.NextDouble() * 0.2f; Color c = pack[((int)((a + 9f) / 0.69f) + y * 2) % pack.Length];
                    Vector3 q = p + new Vector3(side ? -s * 0.05f : a, 0.37f + y * 0.5f + h * 0.5f, side ? a : -0.05f);
                    if (r.Next(3) == 0) Folk.Cyl(root, q, 0.07f, h * 0.5f, c, "Jar"); else B("Pack", q, S(0.17f, h, 0.2f), c);
                }
            }
            for (int e = -1; e <= 1; e += 2) B("Post", p + new Vector3(side ? 0f : e * len / 2f, 1.2f, side ? e * len / 2f : 0f), S(0.05f, 2.4f, 0.44f), wood);
        }
        void Crates(Vector3 p, System.Random r)
        {
            Color[] c = { new Color(0.85f, 0.15f, 0.1f), new Color(0.98f, 0.62f, 0.1f), new Color(0.4f, 0.65f, 0.2f), new Color(0.9f, 0.82f, 0.25f) };
            for (int q = 0; q < 4; q++)
            {
                Vector3 b = p + new Vector3((q % 2) * 0.75f, 0.3f, (q / 2) * 0.8f); B("Crate", b, new Vector3(0.68f, 0.6f, 0.7f), new Color(0.66f, 0.5f, 0.3f), true);
                for (int k = 0; k < 12; k++) Folk.Ball(root, b + new Vector3(-0.24f + (k % 4) * 0.16f, 0.34f, -0.22f + (k / 4) * 0.2f), Vector3.one * (0.15f + 0.03f * (float)r.NextDouble()), c[q], "Fruit");
            }
        }
        void Sack(Vector3 p, Color top)
        {
            Folk.Cyl(root, p + Vector3.up * 0.35f, 0.36f, 0.35f, new Color(0.72f, 0.6f, 0.42f), "Sack"); Folk.Cyl(root, p + Vector3.up * 0.7f, 0.38f, 0.04f, new Color(0.64f, 0.52f, 0.35f), "Rim"); Folk.Ball(root, p + Vector3.up * 0.7f, new Vector3(0.66f, 0.3f, 0.66f), top, "Heap");
        }
    }
}
