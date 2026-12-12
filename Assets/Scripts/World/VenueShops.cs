using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Walk-in real-estate office (browse and buy properties) and restaurant (order real dishes, eat, pay).</summary>
    public class VenueShops : MonoBehaviour
    {
        public static VenueShops I;
        static readonly Vector3 RealtyBase = new Vector3(2400f, 0f, 2200f);
        static readonly Vector3 DinerBase = new Vector3(2400f, 0f, 2000f);

        enum Where { None, Realty, Diner }
        private Where where;
        private Transform root;
        private bool realtyBuilt, dinerBuilt;
        private ShopInstance current;
        private bool busy;
        private System.Random rng = new System.Random(909);
        private readonly List<InteriorNpc> people = new List<InteriorNpc>();
        private InteriorNpc agent, waiter;
        private readonly List<Vector3> tables = new List<Vector3>();
        private float dinerTimer = 3f;

        struct Dish { public string name; public int price; public int heal; public string desc; public Dish(string n, int p, int h, string d) { name = n; price = p; heal = h; desc = d; } }
        static readonly Dish[] Menu =
        {
            new Dish("Adana Kebap", 18, 35, "Acılı, közde, lavaş ve soğan salatasıyla"),
            new Dish("Margarita Pizza", 14, 30, "Taş fırında, bol mozzarella"),
            new Dish("Cheeseburger", 12, 28, "Dana köfte, cheddar, turşu"),
            new Dish("Spagetti Napoliten", 13, 26, "Domates sosu ve fesleğen"),
            new Dish("Izgara Levrek", 22, 38, "Limon ve roka ile"),
            new Dish("Mercimek Çorbası", 6, 14, "Sıcak, limonlu"),
            new Dish("Baklava", 8, 12, "Antep fıstıklı, 4 dilim"),
            new Dish("Türk Kahvesi", 4, 4, "Lokumla birlikte"),
        };

        void Awake() { I = this; }

        // ------------------------------------------------------------------ enter / leave

        bool entered; Vector3 roomAt;
        public bool Entered { get { return entered; } }

        /// <summary>5.0: builds and fills the room without going in (it is seen through the shop's glass first).</summary>
        public bool Prepare(ShopInstance shop, out Vector3 b, out float w)
        {
            b = Vector3.zero; w = 14f;
            if (entered || busy || shop == null) return false;
            Release();
            current = shop;
            if (shop.kind == ShopKind.RealEstate) { if (!realtyBuilt) BuildRealty(); where = Where.Realty; b = RealtyBase; w = 16f; }
            else { if (!dinerBuilt) BuildDiner(shop.name); where = Where.Diner; b = DinerBase; w = 22f; }
            SpawnPeople(b);
            roomAt = b;
            return true;
        }

        public void Release()
        {
            if (entered) return;
            where = Where.None;
            for (int i = 0; i < people.Count; i++) if (people[i] != null) Destroy(people[i].gameObject);
            people.Clear(); agent = null; waiter = null;
        }

        public void Enter(ShopInstance shop)
        {
            if (entered || busy || GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 b = roomAt; float pw;
            if ((where == Where.None || current != shop) && !Prepare(shop, out b, out pw)) return;
            entered = true;
            InteriorManager.I.BeginExternal(shop.entrance, Interact);
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(b + new Vector3(0f, 0.1f, 2.2f), 0f);
            GameManager.I.Notify(shop.name, UITheme.Cyan);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        public void Leave()
        {
            if (!entered) return;
            entered = false;
            InteriorManager.I.EndExternal();
            if (!ShopPortals.Live) Release();
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(current.entrance, 180f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        void SpawnPeople(Vector3 b)
        {
            for (int i = 0; i < people.Count; i++) if (people[i] != null) Destroy(people[i].gameObject);
            people.Clear();
            if (where == Where.Realty)
            {
                agent = InteriorNpc.Create(b + new Vector3(0f, 0f, 8.6f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                agent.SnapFacing(Vector3.back);
                people.Add(agent);
                InteriorNpc client = InteriorNpc.Create(b + new Vector3(-4.5f, 0f, 5f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                client.SnapFacing(Vector3.forward); people.Add(client);
            }
            else
            {
                waiter = InteriorNpc.Create(b + new Vector3(6.5f, 0f, 11f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                waiter.SnapFacing(Vector3.back); people.Add(waiter);
                InteriorNpc chef = InteriorNpc.Create(b + new Vector3(8.5f, 0f, 14.2f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                chef.SnapFacing(Vector3.back); people.Add(chef);
                // diners at tables 1, 4 and 5
                int[] seats = { 1, 4, 5 };
                for (int s = 0; s < seats.Length; s++)
                {
                    Vector3 t = tables[seats[s]];
                    InteriorNpc d = InteriorNpc.Create(b + t + new Vector3(0f, 0f, -0.95f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                    d.SnapFacing(Vector3.forward); people.Add(d);
                    InteriorNpc d2 = InteriorNpc.Create(b + t + new Vector3(0f, 0f, 0.95f), rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                    d2.SnapFacing(Vector3.back); people.Add(d2);
                }
            }
        }

        void Update()
        {
            if (!entered || where != Where.Diner || busy) return;
            dinerTimer -= Time.deltaTime;
            if (dinerTimer <= 0f)
            {
                dinerTimer = UnityEngine.Random.Range(2f, 4f);
                if (people.Count > 2)
                {
                    InteriorNpc d = people[UnityEngine.Random.Range(2, people.Count)];
                    if (d != null) d.Gesture(UnityEngine.Random.value < 0.6f ? CharacterAnimator.Gesture.Drink : CharacterAnimator.Gesture.Talk, 2f);
                }
            }
        }

        // ------------------------------------------------------------------ interaction

        string Interact(bool can, Vector3 pos)
        {
            if (!can || busy || where == Where.None) return "";
            bool e = GInput.GetKeyDown(KeyCode.E);
            Vector3 b = where == Where.Realty ? RealtyBase : DinerBase;
            Vector3 l = pos - b;
            if (l.z < 3.4f && Mathf.Abs(l.x) < 3.2f) { if (e) { Leave(); return ""; } return "[E]  Dışarı çık"; }
            if (where == Where.Realty)
            {
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(0f, 5.6f)) < 2.6f)
                {
                    if (e) { ShowListings(0); return ""; }
                    return "[E]  Emlakçı  ·  satılık mülkler";
                }
            }
            else
            {
                int t = NearestTable(l);
                if (t >= 0)
                {
                    if (e) { ShowMenu(t, 0); return ""; }
                    return "[E]  Masa " + (t + 1) + "  ·  sipariş ver";
                }
            }
            return "";
        }

        int NearestTable(Vector3 local)
        {
            for (int i = 0; i < tables.Count; i++)
                if (Vector2.Distance(new Vector2(local.x, local.z), new Vector2(tables[i].x, tables[i].z)) < 2.0f)
                {
                    bool taken = false;   // occupied by an NPC diner?
                    for (int p = 2; p < people.Count; p++)
                        if (people[p] != null && Vector3.Distance(people[p].transform.position - DinerBase, tables[i]) < 1.3f) taken = true;
                    if (!taken) return i;
                }
            return -1;
        }

        // ------------------------------------------------------------------ real estate

        void ShowListings(int page)
        {
            EconomySystem eco = GameManager.I.Economy;
            List<PropertyDef> all = GameData.Properties.FindAll(p => p.price > 0);
            const int per = 3;
            int pages = Mathf.CeilToInt(all.Count / (float)per);
            page = (page % pages + pages) % pages;
            int pg = page;
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            for (int i = pg * per; i < Mathf.Min(all.Count, pg * per + per); i++)
            {
                PropertyDef d = all[i];
                bool owned = eco != null && eco.OwnsProperty(d.id);
                string label = owned ? d.name + "  ·  SAHİPSİN" : d.name + "  ·  " + UIFactory.Money(d.price);
                Action act = owned ? (Action)(() => ShowListings(pg)) : (() => ShowProperty(d, pg));
                opts.Add(new InteriorManager.ChoiceOption(label, act, owned ? UITheme.Good : UITheme.Cyan));
            }
            opts.Add(new InteriorManager.ChoiceOption("Sonraki sayfa  ▶  (" + (pg + 1) + "/" + pages + ")", () => ShowListings(pg + 1), UITheme.Muted));
            opts.Add(new InteriorManager.ChoiceOption("Kapat", InteriorManager.I.CloseChoice, UITheme.Muted));
            string body = "Hoş geldin! Satılık portföyümüz:\n\n<color=#4EE38E>NAKİT " + UIFactory.Money(GameManager.I.Money) + "</color>   <color=#54657A>BANKA " + UIFactory.Money(eco != null ? eco.BankBalance : 0) + "</color>";
            InteriorManager.I.ShowChoice(current != null ? current.name.ToUpperInvariant() : "EMLAK", body, opts);
            if (agent != null) agent.Gesture(CharacterAnimator.Gesture.Talk, 2f);
        }

        void ShowProperty(PropertyDef d, int page)
        {
            string body = "<color=#00E5FF>" + d.name + "</color>\n" + d.description + "\n\nFiyat:  <color=#FFBB40>" + UIFactory.Money(d.price) + "</color>\nGünlük gelir:  <color=#4EE38E>" + UIFactory.Money(d.dailyIncome) + "</color>";
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            opts.Add(new InteriorManager.ChoiceOption("Satın al  (" + UIFactory.Money(d.price) + ")", () =>
            {
                if (GameManager.I.Economy != null && GameManager.I.Economy.BuyProperty(d.id))
                {
                    if (agent != null) agent.Gesture(CharacterAnimator.Gesture.Wave, 3f);
                    GameManager.I.Notify("Tapu devri tamamlandı. Tebrikler!", UITheme.Good);
                    InteriorManager.I.CloseChoice();
                }
                else ShowListings(page);
            }, UITheme.Good));
            opts.Add(new InteriorManager.ChoiceOption("Geri", () => ShowListings(page), UITheme.Muted));
            InteriorManager.I.ShowChoice("MÜLK  ·  DETAY", body, opts);
        }

        // ------------------------------------------------------------------ restaurant

        void ShowMenu(int table, int page)
        {
            const int per = 3;
            int pages = Mathf.CeilToInt(Menu.Length / (float)per);
            page = (page % pages + pages) % pages;
            int pg = page;
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            for (int i = pg * per; i < Mathf.Min(Menu.Length, pg * per + per); i++)
            {
                int idx = i;
                opts.Add(new InteriorManager.ChoiceOption(Menu[i].name + "  ·  $" + Menu[i].price, () => Order(table, idx), UITheme.Amber));
            }
            opts.Add(new InteriorManager.ChoiceOption("Sonraki sayfa  ▶  (" + (pg + 1) + "/" + pages + ")", () => ShowMenu(table, pg + 1), UITheme.Muted));
            opts.Add(new InteriorManager.ChoiceOption("Kapat", InteriorManager.I.CloseChoice, UITheme.Muted));
            string body = "Hoş geldiniz! Bugün ne alırsınız?\n";
            for (int i = pg * per; i < Mathf.Min(Menu.Length, pg * per + per); i++) body += "\n<color=#00E5FF>" + Menu[i].name + "</color>  " + Menu[i].desc;
            body += "\n\nNAKİT  " + UIFactory.Money(GameManager.I.Money);
            InteriorManager.I.ShowChoice((current != null ? current.name.ToUpperInvariant() : "RESTORAN") + "  ·  MENÜ", body, opts);
            if (waiter != null) waiter.Gesture(CharacterAnimator.Gesture.Wave, 1.5f);
        }

        void Order(int table, int dish)
        {
            InteriorManager.I.CloseChoice();
            StartCoroutine(DineRoutine(table, dish));
        }

        IEnumerator DineRoutine(int table, int dishIdx)
        {
            busy = true;
            Dish dish = Menu[dishIdx];
            PlayerController pl = GameManager.I.Player;
            Vector3 tp = DinerBase + tables[table];
            Vector3 seat = tp + new Vector3(0f, 0f, -0.95f);
            pl.SetScripted(true);
            if (pl.Combat != null) pl.Combat.SetVisible(false);
            // walk to the chair and sit (crouch pose)
            Vector3 from = pl.transform.position;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime * 0.9f)
            {
                pl.transform.position = Vector3.Lerp(from, seat + Vector3.up * 0.1f, t);
                pl.transform.rotation = Quaternion.Slerp(pl.transform.rotation, Quaternion.identity, Time.unscaledDeltaTime * 8f);
                pl.Avatar.anim.SetMove(2.0f, true);
                yield return null;
            }
            pl.transform.rotation = Quaternion.identity;
            pl.Avatar.anim.SetMove(0f, true, true);
            GameManager.I.Notify("Siparişin mutfağa iletildi: " + dish.name, UITheme.Amber);

            // camera: over the shoulder at the table
            CameraRig cam = CameraRig.Instance;
            if (cam != null) cam.SetCinematic(true);
            Camera.main.transform.position = tp + new Vector3(2.2f, 1.9f, -2.0f);
            Camera.main.transform.LookAt(tp + Vector3.up * 0.9f);

            // the waiter fetches the plate and walks it over
            GameObject plate = BuildDish(dishIdx, waiter.Rig.handR);
            plate.transform.localPosition = new Vector3(0, -0.1f, 0.08f);
            plate.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Vector3 kitchen = waiter.transform.position;
            float wait = 2.5f;
            while (wait > 0f) { wait -= Time.unscaledDeltaTime; pl.Avatar.anim.SetMove(0f, true, true); yield return null; }
            Vector3 stand = tp + new Vector3(1.0f, 0f, -0.2f);
            yield return WalkNpc(waiter, stand, 2.2f, pl);
            waiter.SnapFacing(Vector3.left);
            // serve
            plate.transform.SetParent(null, true);
            plate.transform.position = tp + new Vector3(0f, 0.8f, -0.35f);
            plate.transform.rotation = Quaternion.identity;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Pickup, tp, 0.6f, 0.7f);
            waiter.Gesture(CharacterAnimator.Gesture.Point, 1.5f);
            GameManager.I.Notify("Afiyet olsun!", UITheme.Good);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return WalkNpc(waiter, kitchen, 2.2f, pl);
            waiter.SnapFacing(Vector3.back);

            // eat
            for (int i = 0; i < 6; i++)
            {
                pl.Avatar.anim.SetMove(0f, true, true);
                pl.Avatar.anim.PlayGesture(i % 2 == 0 ? CharacterAnimator.Gesture.Drink : CharacterAnimator.Gesture.Point, 0.9f);
                if (AudioManager.I != null && i % 2 == 0) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.25f, UnityEngine.Random.Range(0.6f, 0.9f));
                plate.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.35f, i / 5f);   // the dish shrinks as you eat
                yield return new WaitForSecondsRealtime(1.1f);
            }
            Destroy(plate);
            GameManager.I.HealPlayer(dish.heal);
            GameManager.I.Notify("Karnın doydu: +" + dish.heal + " can", UITheme.Good);

            // stand up and give control back
            pl.Avatar.anim.SetMove(0f, true, false);
            pl.transform.position = seat + new Vector3(-0.2f, 0.1f, -0.8f);
            pl.SetScripted(false);
            if (pl.Combat != null) pl.Combat.SetVisible(true);
            if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); cam.SnapBehind(); }
            busy = false;

            // the bill
            int price = dish.price;
            List<InteriorManager.ChoiceOption> opts = new List<InteriorManager.ChoiceOption>();
            string body = dish.name + "\n\nHesap:  <color=#FFBB40>" + UIFactory.Money(price) + "</color>      NAKİT  " + UIFactory.Money(GameManager.I.Money);
            if (GameManager.I.Money >= price)
            {
                opts.Add(new InteriorManager.ChoiceOption("Öde  (" + UIFactory.Money(price) + ")", () => PayBill(price, 0), UITheme.Good));
                int tip = Mathf.Max(2, Mathf.RoundToInt(price * 0.15f));
                if (GameManager.I.Money >= price + tip) opts.Add(new InteriorManager.ChoiceOption("Bahşişle öde  (" + UIFactory.Money(price + tip) + ")", () => PayBill(price, tip), UITheme.Cyan));
            }
            else body += "\n\n<color=#FF4A5C>Paran yetmiyor.</color>";
            opts.Add(new InteriorManager.ChoiceOption("Hesabı ödemeden kaç!", RunFromBill, UITheme.Bad));
            InteriorManager.I.ShowChoice("HESAP", body, opts);
            if (waiter != null) waiter.Gesture(CharacterAnimator.Gesture.Talk, 2f);
        }

        void PayBill(int price, int tip)
        {
            if (!GameManager.I.SpendMoney(price + tip)) return;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            GameManager.I.Notify(tip > 0 ? "Teşekkürler, bahşiş için sağ olun!" : "Yine bekleriz!", UITheme.Good);
            InteriorManager.I.CloseChoice();
        }

        void RunFromBill()
        {
            InteriorManager.I.CloseChoice();
            GameManager.I.ReportCrime(1, "Garson bağırıyor: HESABI ÖDEMEDEN KAÇTI!");
            if (waiter != null) waiter.Gesture(CharacterAnimator.Gesture.Point, 3f);
        }

        IEnumerator WalkNpc(InteriorNpc n, Vector3 dest, float speed, PlayerController pl)
        {
            dest.y = n.transform.position.y;
            while (Vector3.Distance(n.transform.position, dest) > 0.15f)
            {
                Vector3 dir = dest - n.transform.position; dir.y = 0;
                n.transform.position += dir.normalized * speed * Time.unscaledDeltaTime;
                n.transform.rotation = Quaternion.Slerp(n.transform.rotation, Quaternion.LookRotation(dir), Time.unscaledDeltaTime * 9f);
                n.Rig.anim.SetMove(speed, true);
                pl.Avatar.anim.SetMove(0f, true, true);
                Camera.main.transform.LookAt(Vector3.Lerp(pl.transform.position + Vector3.up * 1f, n.transform.position + Vector3.up, 0.5f));
                yield return null;
            }
            n.Rig.anim.SetMove(0f, true);
        }

        // plate with a recognisable dish built from primitives
        GameObject BuildDish(int idx, Transform parent)
        {
            GameObject dishRoot = new GameObject("Dish");
            dishRoot.transform.SetParent(parent, false);
            Transform r = dishRoot.transform;
            Material white = MaterialLibrary.Cloth(Color.white);
            Make(r, PrimitiveType.Cylinder, "Plate", Vector3.zero, new Vector3(0.42f, 0.015f, 0.42f), white);
            switch (idx)
            {
                case 0: // kebab on lavash with onion and pepper
                    Make(r, PrimitiveType.Cube, "Lavash", new Vector3(0, 0.02f, 0), new Vector3(0.34f, 0.015f, 0.3f), Col(0.9f, 0.8f, 0.55f));
                    Make(r, PrimitiveType.Cylinder, "Meat1", new Vector3(0, 0.06f, -0.06f), new Vector3(0.07f, 0.2f, 0.07f), Col(0.55f, 0.28f, 0.15f)).transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Make(r, PrimitiveType.Cylinder, "Meat2", new Vector3(0, 0.06f, 0.06f), new Vector3(0.07f, 0.2f, 0.07f), Col(0.5f, 0.25f, 0.13f)).transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Make(r, PrimitiveType.Sphere, "Onion", new Vector3(-0.14f, 0.04f, 0.12f), Vector3.one * 0.08f, Col(0.75f, 0.3f, 0.55f));
                    Make(r, PrimitiveType.Sphere, "Pepper", new Vector3(0.14f, 0.04f, -0.12f), Vector3.one * 0.07f, Col(0.8f, 0.15f, 0.1f));
                    break;
                case 1: // pizza with pepperoni
                    Make(r, PrimitiveType.Cylinder, "Dough", new Vector3(0, 0.03f, 0), new Vector3(0.38f, 0.02f, 0.38f), Col(0.9f, 0.7f, 0.35f));
                    Make(r, PrimitiveType.Cylinder, "Sauce", new Vector3(0, 0.045f, 0), new Vector3(0.33f, 0.01f, 0.33f), Col(0.85f, 0.2f, 0.12f));
                    Make(r, PrimitiveType.Cylinder, "Cheese", new Vector3(0, 0.055f, 0), new Vector3(0.3f, 0.01f, 0.3f), Col(0.98f, 0.9f, 0.5f));
                    for (int i = 0; i < 6; i++) Make(r, PrimitiveType.Cylinder, "Pep", new Vector3(Mathf.Cos(i) * 0.09f, 0.065f, Mathf.Sin(i) * 0.09f), new Vector3(0.05f, 0.008f, 0.05f), Col(0.7f, 0.12f, 0.1f));
                    break;
                case 2: // burger and fries
                    Make(r, PrimitiveType.Cylinder, "BunLow", new Vector3(0, 0.04f, 0), new Vector3(0.22f, 0.04f, 0.22f), Col(0.85f, 0.6f, 0.3f));
                    Make(r, PrimitiveType.Cylinder, "Patty", new Vector3(0, 0.07f, 0), new Vector3(0.21f, 0.03f, 0.21f), Col(0.3f, 0.15f, 0.08f));
                    Make(r, PrimitiveType.Cylinder, "Cheese", new Vector3(0, 0.09f, 0), new Vector3(0.22f, 0.012f, 0.22f), Col(0.98f, 0.8f, 0.2f));
                    Make(r, PrimitiveType.Cylinder, "Lettuce", new Vector3(0, 0.1f, 0), new Vector3(0.23f, 0.012f, 0.23f), Col(0.3f, 0.7f, 0.2f));
                    Make(r, PrimitiveType.Sphere, "BunTop", new Vector3(0, 0.14f, 0), new Vector3(0.23f, 0.1f, 0.23f), Col(0.85f, 0.55f, 0.25f));
                    Make(r, PrimitiveType.Cube, "Fry1", new Vector3(0.2f, 0.04f, 0.05f), new Vector3(0.02f, 0.02f, 0.14f), Col(0.95f, 0.8f, 0.3f));
                    Make(r, PrimitiveType.Cube, "Fry2", new Vector3(0.22f, 0.04f, 0f), new Vector3(0.02f, 0.02f, 0.14f), Col(0.95f, 0.8f, 0.3f));
                    break;
                case 3: // spaghetti
                    for (int i = 0; i < 9; i++) Make(r, PrimitiveType.Sphere, "Pasta", new Vector3(Mathf.Cos(i * 0.9f) * 0.07f, 0.04f + (i % 3) * 0.02f, Mathf.Sin(i * 0.9f) * 0.07f), Vector3.one * 0.1f, Col(0.95f, 0.85f, 0.45f));
                    Make(r, PrimitiveType.Sphere, "Sauce", new Vector3(0, 0.1f, 0), new Vector3(0.14f, 0.06f, 0.14f), Col(0.8f, 0.15f, 0.1f));
                    Make(r, PrimitiveType.Sphere, "Basil", new Vector3(0.02f, 0.13f, 0), Vector3.one * 0.04f, Col(0.2f, 0.65f, 0.2f));
                    break;
                case 4: // grilled fish with lemon
                    Make(r, PrimitiveType.Sphere, "Fish", new Vector3(0, 0.05f, 0), new Vector3(0.36f, 0.07f, 0.14f), Col(0.6f, 0.65f, 0.7f));
                    Make(r, PrimitiveType.Cube, "Tail", new Vector3(0.2f, 0.05f, 0), new Vector3(0.07f, 0.03f, 0.1f), Col(0.5f, 0.55f, 0.6f));
                    Make(r, PrimitiveType.Cylinder, "Lemon", new Vector3(-0.15f, 0.04f, 0.14f), new Vector3(0.08f, 0.02f, 0.08f), Col(0.98f, 0.9f, 0.2f));
                    Make(r, PrimitiveType.Sphere, "Rocket", new Vector3(0.05f, 0.06f, -0.13f), Vector3.one * 0.09f, Col(0.25f, 0.65f, 0.2f));
                    break;
                case 5: // lentil soup
                    Make(r, PrimitiveType.Cylinder, "Bowl", new Vector3(0, 0.06f, 0), new Vector3(0.28f, 0.06f, 0.28f), Col(0.9f, 0.9f, 0.9f));
                    Make(r, PrimitiveType.Cylinder, "Soup", new Vector3(0, 0.115f, 0), new Vector3(0.24f, 0.01f, 0.24f), Col(0.85f, 0.5f, 0.15f));
                    Make(r, PrimitiveType.Cube, "Bread", new Vector3(0.22f, 0.04f, 0.1f), new Vector3(0.14f, 0.05f, 0.08f), Col(0.85f, 0.6f, 0.3f));
                    break;
                case 6: // baklava
                    for (int i = 0; i < 4; i++) Make(r, PrimitiveType.Cube, "Piece", new Vector3(-0.12f + i * 0.08f, 0.04f, (i % 2) * 0.05f), new Vector3(0.07f, 0.04f, 0.07f), Col(0.9f, 0.65f, 0.2f));
                    Make(r, PrimitiveType.Sphere, "Nut", new Vector3(0, 0.075f, 0.03f), Vector3.one * 0.03f, Col(0.5f, 0.75f, 0.3f));
                    break;
                default: // coffee and delight
                    Make(r, PrimitiveType.Cylinder, "Saucer", new Vector3(0, 0.025f, 0), new Vector3(0.22f, 0.01f, 0.22f), white);
                    Make(r, PrimitiveType.Cylinder, "Cup", new Vector3(0, 0.06f, 0), new Vector3(0.1f, 0.05f, 0.1f), Col(0.9f, 0.3f, 0.25f));
                    Make(r, PrimitiveType.Cylinder, "Coffee", new Vector3(0, 0.1f, 0), new Vector3(0.085f, 0.005f, 0.085f), Col(0.2f, 0.1f, 0.05f));
                    Make(r, PrimitiveType.Cube, "Delight", new Vector3(0.17f, 0.04f, 0.05f), new Vector3(0.05f, 0.04f, 0.05f), Col(0.95f, 0.5f, 0.6f));
                    break;
            }
            return dishRoot;
        }

        static Material Col(float r, float g, float b) { return MaterialLibrary.Cloth(new Color(r, g, b)); }

        static GameObject Make(Transform parent, PrimitiveType t, string name, Vector3 pos, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        // ------------------------------------------------------------------ building

        GameObject B(Vector3 b, string name, Vector3 local, Vector3 size, Material m, bool collider = false)
        {
            return MeshFactory.Box(root, name, b + local, size, m, collider);
        }

        GameObject W(string name, PrimitiveType t, Vector3 worldPos, Vector3 scale, Material m)
        {
            GameObject go = Make(root, t, name, Vector3.zero, scale, m);
            go.transform.position = worldPos;
            return go;
        }

        void Lamp(Vector3 pos, float range, float intensity, Color c)
        {
            GameObject g = new GameObject("VenueLight");
            g.transform.SetParent(root, false); g.transform.position = pos;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
        }

        void Shell(Vector3 b, float w, float d, float h, Material wall, Material floor, Material ceil)
        {
            float cz = d / 2f;
            B(b, "Floor", new Vector3(0, -0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), floor, true);
            B(b, "Ceiling", new Vector3(0, h + 0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), ceil, true);
            B(b, "WallBack", new Vector3(0, h / 2f, d + 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall, true);
            B(b, "WallL", new Vector3(-w / 2f - 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            B(b, "WallR", new Vector3(w / 2f + 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            float seg = w / 2f - 1.5f;
            B(b, "FrontL", new Vector3(-(1.5f + seg / 2f), h / 2f, -0.15f), new Vector3(seg, h, 0.3f), wall, true);
            B(b, "FrontR", new Vector3(1.5f + seg / 2f, h / 2f, -0.15f), new Vector3(seg, h, 0.3f), wall, true);
            B(b, "DoorHeader", new Vector3(0, h - 0.5f, -0.15f), new Vector3(3f, 1f, 0.3f), wall);
            B(b, "DoorStop", new Vector3(0, 1.5f, -0.4f), new Vector3(3f, 3f, 0.2f), wall, true).GetComponent<MeshRenderer>().enabled = false;
            MeshFactory.ExitDoor(root, b + new Vector3(0f, 0f, -0.2f), 3f, h - 1f);
            B(b, "DoorMat", new Vector3(0, 0.02f, 1.1f), new Vector3(2.6f, 0.03f, 1.4f), MaterialLibrary.Plastic);
            MeshFactory.NeonSign(root, "ExitSign", "ÇIKIŞ", new Color(0.3f, 1f, 0.4f), b + new Vector3(0, h - 0.4f, 0.1f), 2.2f, 0.55f, 180f);
        }

        void Batch()
        {
            List<GameObject> list = new List<GameObject>();
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                MeshFilter mf = rs[i].GetComponent<MeshFilter>();
                if (rs[i].sharedMaterial == null || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || rs[i].GetComponent<TextMesh>() != null) continue;
                list.Add(rs[i].gameObject);
            }
            try { if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), root.gameObject); } catch (Exception) { }
        }

        void BuildRealty()
        {
            realtyBuilt = true;
            root = new GameObject("RealtyInterior").transform; root.SetParent(transform, false);
            Vector3 b = RealtyBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.9f));
            Material floor = MaterialLibrary.Cloth(new Color(0.3f, 0.3f, 0.34f));
            Shell(b, 16f, 12f, 3.5f, wall, floor, MaterialLibrary.Cloth(new Color(0.97f, 0.97f, 0.95f)));
            Material wood = MaterialLibrary.Wood;
            B(b, "Desk", new Vector3(0, 0.45f, 7.0f), new Vector3(3.6f, 0.9f, 1.2f), wood, true);
            B(b, "DeskTop", new Vector3(0, 0.92f, 7.0f), new Vector3(3.8f, 0.06f, 1.35f), MaterialLibrary.Cloth(new Color(0.15f, 0.15f, 0.18f)));
            B(b, "Monitor", new Vector3(0.8f, 1.25f, 7.3f), new Vector3(0.7f, 0.45f, 0.05f), MaterialLibrary.Neon(new Color(0.4f, 0.8f, 1f), "realtymonitor"));
            B(b, "Keys", new Vector3(-0.8f, 0.97f, 6.7f), new Vector3(0.2f, 0.03f, 0.1f), MaterialLibrary.Neon(new Color(1f, 0.8f, 0.2f), "realtykeys"));
            B(b, "ClientChairA", new Vector3(-0.8f, 0.45f, 5.4f), new Vector3(0.6f, 0.08f, 0.6f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)), true);
            B(b, "ClientChairB", new Vector3(0.8f, 0.45f, 5.4f), new Vector3(0.6f, 0.08f, 0.6f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)), true);
            string[] names = { "VILLA VEGA", "L.A. TOWER", "MARINA", "BEACH HOUSE" };
            for (int i = 0; i < 4; i++)
            {
                float x = -6f + i * 4f;
                B(b, "Board", new Vector3(x, 2.0f, 11.85f), new Vector3(3.2f, 1.7f, 0.08f), MaterialLibrary.Cloth(new Color(0.12f, 0.14f, 0.2f)));
                B(b, "Photo", new Vector3(x, 2.2f, 11.78f), new Vector3(2.8f, 1.0f, 0.04f), MaterialLibrary.Neon(Color.HSVToRGB(0.55f + i * 0.1f, 0.5f, 0.9f), "listing" + i));
                MeshFactory.NeonSign(root, "ListingName", names[i], new Color(1f, 0.8f, 0.3f), b + new Vector3(x, 1.4f, 11.7f), 2.6f, 0.4f);
            }
            MeshFactory.NeonSign(root, "RealtySign", "EMLAK", new Color(0.5f, 1f, 0.4f), b + new Vector3(0, 3.0f, 11.6f), 4f, 0.7f);
            // scale model of the city on a table
            B(b, "ModelTable", new Vector3(-5.5f, 0.45f, 4.5f), new Vector3(3f, 0.9f, 2f), wood, true);
            System.Random rr = new System.Random(3);
            for (int i = 0; i < 18; i++)
                B(b, "ModelBlock", new Vector3(-6.7f + (i % 6) * 0.45f, 1.0f + (float)rr.NextDouble() * 0.35f, 3.9f + (i / 6) * 0.55f), new Vector3(0.3f, 0.2f + (float)rr.NextDouble() * 0.7f, 0.3f), MaterialLibrary.Cloth(new Color(0.7f, 0.75f, 0.85f)));
            B(b, "Sofa", new Vector3(6.5f, 0.35f, 4f), new Vector3(0.9f, 0.7f, 2.6f), MaterialLibrary.Cloth(new Color(0.15f, 0.4f, 0.35f)), true);
            B(b, "SofaBack", new Vector3(6.95f, 0.8f, 4f), new Vector3(0.2f, 0.6f, 2.6f), MaterialLibrary.Cloth(new Color(0.15f, 0.4f, 0.35f)));
            W("Plant", PrimitiveType.Sphere, b + new Vector3(7f, 1.0f, 9f), Vector3.one * 0.9f, MaterialLibrary.Cloth(new Color(0.15f, 0.55f, 0.2f)));
            W("Pot", PrimitiveType.Cylinder, b + new Vector3(7f, 0.3f, 9f), new Vector3(0.5f, 0.3f, 0.5f), wood);
            Lamp(b + new Vector3(-3f, 3.1f, 5f), 12f, 2.6f, new Color(1f, 0.97f, 0.9f));
            Lamp(b + new Vector3(3f, 3.1f, 5f), 12f, 2.6f, new Color(1f, 0.97f, 0.9f));
            Lamp(b + new Vector3(0f, 3.1f, 10f), 10f, 2.2f, new Color(1f, 0.95f, 0.85f));
            Batch();
        }

        void BuildDiner(string title)
        {
            dinerBuilt = true;
            root = new GameObject("DinerInterior").transform; root.SetParent(transform, false);
            Vector3 b = DinerBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.5f, 0.2f, 0.18f));
            Material floor = MaterialLibrary.Cloth(new Color(0.78f, 0.7f, 0.58f));
            Shell(b, 22f, 16f, 3.6f, wall, floor, MaterialLibrary.Cloth(new Color(0.96f, 0.94f, 0.88f)));
            Material wood = MaterialLibrary.Wood;
            Material cloth = MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.92f));
            Material redCloth = MaterialLibrary.Cloth(new Color(0.8f, 0.15f, 0.15f));
            tables.Clear();
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 3; col++)
                {
                    Vector3 t = new Vector3(-6f + col * 5.5f, 0f, 5.5f + row * 4.2f);
                    tables.Add(t);
                    B(b, "TableTop", t + new Vector3(0, 0.76f, 0), new Vector3(1.3f, 0.06f, 1.3f), (row + col) % 2 == 0 ? cloth : redCloth, true);
                    B(b, "TableLeg", t + new Vector3(0, 0.38f, 0), new Vector3(0.14f, 0.76f, 0.14f), wood);
                    B(b, "TableBase", t + new Vector3(0, 0.03f, 0), new Vector3(0.7f, 0.06f, 0.7f), wood);
                    B(b, "Chair", t + new Vector3(0, 0.45f, -0.95f), new Vector3(0.5f, 0.07f, 0.5f), wood);
                    B(b, "ChairBack", t + new Vector3(0, 0.8f, -1.18f), new Vector3(0.5f, 0.6f, 0.06f), wood);
                    B(b, "Chair", t + new Vector3(0, 0.45f, 0.95f), new Vector3(0.5f, 0.07f, 0.5f), wood);
                    B(b, "ChairBack", t + new Vector3(0, 0.8f, 1.18f), new Vector3(0.5f, 0.6f, 0.06f), wood);
                    W("Candle", PrimitiveType.Cylinder, b + t + new Vector3(0.3f, 0.85f, 0.25f), new Vector3(0.06f, 0.07f, 0.06f), MaterialLibrary.Cloth(new Color(0.98f, 0.9f, 0.7f)));
                    W("Flame", PrimitiveType.Sphere, b + t + new Vector3(0.3f, 0.95f, 0.25f), Vector3.one * 0.05f, MaterialLibrary.Neon(new Color(1f, 0.7f, 0.2f), "candle"));
                    W("Glass", PrimitiveType.Cylinder, b + t + new Vector3(-0.3f, 0.84f, 0.2f), new Vector3(0.08f, 0.06f, 0.08f), MaterialLibrary.Cloth(new Color(0.8f, 0.9f, 1f)));
                    Lamp(b + t + new Vector3(0, 2.6f, 0), 6f, 1.3f, new Color(1f, 0.85f, 0.65f));
                }
            B(b, "Pass", new Vector3(8f, 0.55f, 11.3f), new Vector3(6f, 1.1f, 1.0f), MaterialLibrary.Cloth(new Color(0.75f, 0.75f, 0.78f)), true);
            B(b, "PassTop", new Vector3(8f, 1.12f, 11.3f), new Vector3(6.2f, 0.06f, 1.2f), MaterialLibrary.Metal);
            B(b, "Grill", new Vector3(8.5f, 0.55f, 14.4f), new Vector3(2.5f, 1.1f, 1.0f), MaterialLibrary.Plastic, true);
            B(b, "Hood", new Vector3(8.5f, 2.6f, 14.4f), new Vector3(2.8f, 0.8f, 1.2f), MaterialLibrary.Metal);
            B(b, "KitchenGlow", new Vector3(8.5f, 1.3f, 14.9f), new Vector3(2.4f, 0.4f, 0.04f), MaterialLibrary.Neon(new Color(1f, 0.55f, 0.15f), "kitchenglow"));
            B(b, "Bar", new Vector3(-10f, 0.55f, 9f), new Vector3(1.0f, 1.1f, 7f), wood, true);
            B(b, "BarTop", new Vector3(-10f, 1.12f, 9f), new Vector3(1.2f, 0.06f, 7.2f), MaterialLibrary.Cloth(new Color(0.15f, 0.1f, 0.08f)));
            for (int i = 0; i < 6; i++)
            {
                B(b, "Stool", new Vector3(-8.9f, 0.4f, 6.3f + i * 1.1f), new Vector3(0.4f, 0.8f, 0.4f), MaterialLibrary.Cloth(new Color(0.6f, 0.15f, 0.12f)));
                W("Bottle", PrimitiveType.Cylinder, b + new Vector3(-10.3f, 1.35f, 6.3f + i * 1.1f), new Vector3(0.12f, 0.2f, 0.12f), MaterialLibrary.Cloth(Color.HSVToRGB(i * 0.15f, 0.6f, 0.8f)));
            }
            MeshFactory.NeonSign(root, "DinerSign", title.ToUpperInvariant(), new Color(1f, 0.75f, 0.3f), b + new Vector3(-3f, 3.0f, 15.8f), 7f, 0.9f);
            MeshFactory.NeonSign(root, "MenuSign", "MENÜ", new Color(0.4f, 1f, 0.6f), b + new Vector3(9.9f, 2.4f, 6f), 2f, 0.6f, 270f);
            Lamp(b + new Vector3(-8f, 3.2f, 12f), 10f, 1.8f, new Color(1f, 0.85f, 0.7f));
            Lamp(b + new Vector3(8f, 3.2f, 8f), 10f, 1.8f, new Color(1f, 0.85f, 0.7f));
            Batch();
        }

        // ------------------------------------------------------------------ QA

        public void QaOpen(bool diner) { if (diner) ShowMenu(0, 0); else ShowListings(0); }
    }
}
