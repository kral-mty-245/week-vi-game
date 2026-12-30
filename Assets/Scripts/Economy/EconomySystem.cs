using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class EconomySystem : MonoBehaviour
    {
        public static EconomySystem I;
        public float BankBalance;
        public float Debt;
        public readonly List<PropertyState> properties = new List<PropertyState>();
        public readonly List<StockHolding> holdings = new List<StockHolding>();
        public float PortfolioProfit { get; private set; }
        public int TotalShares { get; private set; }
        public float PortfolioValue { get; private set; }

        private readonly Dictionary<string, float> prices = new Dictionary<string, float>();
        private float priceTimer;
        private float incomeTimer;
        private System.Random rng = new System.Random();   // 7.7: a fixed seed gave the same prices at every start
        public const float Day = 900f;   // one day in the game lasts 15 minutes

        void Awake() { I = this; }

        public void Initialize()
        {
            prices.Clear();
            for (int i = 0; i < GameData.Stocks.Count; i++)
            {
                StockDef s = GameData.Stocks[i];
                prices[s.id] = s.basePrice * (0.9f + (float)rng.NextDouble() * 0.2f);
            }
            if (properties.Count == 0)
            {
                for (int i = 0; i < GameData.Properties.Count; i++)
                {
                    PropertyState ps = new PropertyState();
                    ps.id = GameData.Properties[i].id;
                    ps.owned = GameData.Properties[i].price == 0;
                    properties.Add(ps);
                }
            }
            RecalcPortfolio();
        }

        void Update()
        {
            if (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) return;
            priceTimer += Time.deltaTime;
            if (priceTimer > 22f)
            {
                priceTimer = 0;
                TickPrices();
            }
            incomeTimer += Time.deltaTime;
            if (incomeTimer > Day)
            {
                incomeTimer = 0;
                float income = 0;
                for (int i = 0; i < properties.Count; i++)
                {
                    if (!properties[i].owned) continue;
                    PropertyDef def = GameData.Properties.Find(p => p.id == properties[i].id);
                    if (def != null) income += def.dailyIncome;
                }
                if (income > 0)
                {
                    BankBalance += income;
                    GameManager.I.Notify("Günlük mülk geliri: " + UIFactory.Money(income) + " banka hesabına eklendi.", UITheme.Good);
                }
                if (BankBalance > 0)
                {
                    float interest = BankBalance * 0.005f;
                    BankBalance += interest;
                }
                if (Debt > 0) Debt *= 1.02f;
                Collectors.NewDay(this);
            }
        }

        /// <summary>7.7: the prices go into the save, so closing the game does not reset the market.</summary>
        public void KeepPrices() { foreach (KeyValuePair<string, float> p in prices) SlotPrefs.SetFloat("borsa." + p.Key, p.Value); SlotPrefs.SetFloat("gelir.sayac", incomeTimer); }

        void TickPrices()
        {
            for (int i = 0; i < GameData.Stocks.Count; i++)
            {
                StockDef s = GameData.Stocks[i];
                float current = prices.ContainsKey(s.id) ? prices[s.id] : s.basePrice;
                float drift = (s.basePrice - current) * 0.015f;
                float shock = ((float)rng.NextDouble() * 2f - 1f) * s.volatility * current;
                float next = Mathf.Max(1f, current + drift + shock);
                prices[s.id] = next;
            }
            RecalcPortfolio();
        }

        public void RecalcPortfolio()
        {
            float value = 0, cost = 0;
            int shares = 0;
            for (int i = 0; i < holdings.Count; i++)
            {
                StockHolding h = holdings[i];
                float p = StockPrice(h.id);
                value += p * h.shares;
                cost += h.averageCost * h.shares;
                shares += h.shares;
            }
            PortfolioValue = value;
            PortfolioProfit = value - cost;
            TotalShares = shares;
        }

        public float StockPrice(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            float p;
            if (prices.TryGetValue(id, out p)) return p;
            StockDef s = GameData.Stocks.Find(x => x.id == id);
            return s != null ? s.basePrice : 0;
        }

        public StockHolding GetHolding(string id)
        {
            return holdings.Find(h => h.id == id);
        }

        public int SharesOf(string id)
        {
            StockHolding h = GetHolding(id);
            return h != null ? h.shares : 0;
        }

        public bool BuyStock(string id, int shares)
        {
            StockDef def = GameData.Stocks.Find(s => s.id == id);
            if (def == null || shares <= 0) return false;
            float cost = StockPrice(id) * shares;
            if (!GameManager.I.SpendMoney(cost)) return false;
            StockHolding h = GetHolding(id);
            if (h == null)
            {
                h = new StockHolding { id = id, shares = 0, averageCost = 0 };
                holdings.Add(h);
            }
            float totalCost = h.averageCost * h.shares + cost;
            h.shares += shares;
            h.averageCost = totalCost / h.shares;
            RecalcPortfolio();
            GameManager.I.Notify(shares + " adet " + def.ticker + " alındı.", UITheme.Good);
            return true;
        }

        public bool SellStock(string id, int shares)
        {
            StockHolding h = GetHolding(id);
            if (h == null || h.shares < shares || shares <= 0) return false;
            float value = StockPrice(id) * shares;
            h.shares -= shares;
            GameManager.I.AddMoney(value);
            if (h.shares <= 0) holdings.Remove(h);
            RecalcPortfolio();
            GameManager.I.Notify("Hisse satıldı: " + UIFactory.Money(value), UITheme.Amber);
            return true;
        }

        public bool Deposit(float amount)
        {
            if (amount <= 0 || GameManager.I.Money < amount) return false;
            GameManager.I.Money -= amount;
            BankBalance += amount;
            GameManager.I.AddMoney(0, false);
            GameManager.I.Notify(UIFactory.Money(amount) + " bankaya yatırıldı.", UITheme.Cyan);
            return true;
        }

        public bool Withdraw(float amount)
        {
            if (amount <= 0 || BankBalance < amount) return false;
            BankBalance -= amount;
            GameManager.I.AddMoney(amount);
            GameManager.I.Notify(UIFactory.Money(amount) + " bankadan çekildi.", UITheme.Cyan);
            return true;
        }

        public bool TakeLoan(float amount)
        {
            if (Debt > 300000f) { GameManager.I.Notify("Kredi limitin doldu.", UITheme.Bad); return false; }
            BankBalance += amount;
            Debt += amount * 1.08f;
            GameManager.I.Notify("Kredi onaylandı: " + UIFactory.Money(amount), UITheme.Amber);
            return true;
        }

        // 7.7: what the bailiffs do
        public void Seize(float a) { a = Mathf.Min(a, Mathf.Min(BankBalance, Debt)); BankBalance -= a; Debt -= a; }
        public void Cut(float a) { Debt = Mathf.Max(0f, Debt - a); }
        public void PayIn(float a) { BankBalance += a; }
        /// <summary>QA: a day passes.</summary>
        public void QaDay() { incomeTimer = Day + 1f; }

        public bool Repay(float amount)
        {
            if (Debt <= 0) return false;
            amount = Mathf.Min(amount, Debt);
            if (BankBalance >= amount) BankBalance -= amount;
            else if (GameManager.I.Money >= amount) GameManager.I.Money -= amount;
            else return false;
            Collectors.Paid(amount, Debt); Debt -= amount;
            GameManager.I.AddMoney(0, false);
            GameManager.I.Notify("Borç ödendi: " + UIFactory.Money(amount), UITheme.Good);
            return true;
        }

        public PropertyState GetPropertyState(string id)
        {
            return properties.Find(p => p.id == id);
        }

        public bool OwnsProperty(string id)
        {
            PropertyState p = GetPropertyState(id);
            return p != null && p.owned;
        }

        public bool OwnsAnyProperty()
        {
            for (int i = 0; i < properties.Count; i++) if (properties[i].owned && GameData.Properties.Find(x => x.id == properties[i].id).price > 0) return true;
            return false;
        }

        public List<string> OwnedPropertyIds()
        {
            List<string> ids = new List<string>();
            for (int i = 0; i < properties.Count; i++) if (properties[i].owned) ids.Add(properties[i].id);
            return ids;
        }

        public bool BuyProperty(string id)
        {
            PropertyDef def = GameData.Properties.Find(p => p.id == id);
            PropertyState state = GetPropertyState(id);
            if (def == null || state == null || state.owned) return false;
            float available = GameManager.I.Money + BankBalance;
            if (available < def.price) { GameManager.I.Notify("Yetersiz bakiye. Gerekli: " + UIFactory.Money(def.price), UITheme.Bad); return false; }
            float fromCash = Mathf.Min(GameManager.I.Money, def.price);
            GameManager.I.Money -= fromCash;
            BankBalance -= (def.price - fromCash);
            state.owned = true;
            GameManager.I.AddMoney(0, false);
            GameManager.I.Notify(def.name + " satın alındı! Günlük gelir: " + UIFactory.Money(def.dailyIncome), UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            return true;
        }

        public List<PropertyDef> PropertiesForSale()
        {
            List<PropertyDef> list = new List<PropertyDef>();
            for (int i = 0; i < GameData.Properties.Count; i++)
            {
                PropertyDef d = GameData.Properties[i];
                PropertyState s = GetPropertyState(d.id);
                if (d.price > 0 && (s == null || !s.owned)) list.Add(d);
            }
            return list;
        }

        public void Restore(float bank, float debt, List<string> ownedProps, List<StockHolding> stockHoldings)
        {
            BankBalance = bank;
            Debt = debt;
            properties.Clear();
            for (int i = 0; i < GameData.Properties.Count; i++)
            {
                PropertyState ps = new PropertyState();
                ps.id = GameData.Properties[i].id;
                ps.owned = GameData.Properties[i].price == 0;
                if (ownedProps != null && ownedProps.Contains(ps.id)) ps.owned = true;
                properties.Add(ps);
            }
            holdings.Clear();
            if (stockHoldings != null) holdings.AddRange(stockHoldings);
            foreach (StockDef s in GameData.Stocks) prices[s.id] = SlotPrefs.GetFloat("borsa." + s.id, s.basePrice * (0.9f + (float)rng.NextDouble() * 0.2f));
            incomeTimer = SlotPrefs.GetFloat("gelir.sayac", 0f);
            RecalcPortfolio();
        }

        public List<StockHolding> CopyHoldings()
        {
            List<StockHolding> list = new List<StockHolding>();
            for (int i = 0; i < holdings.Count; i++)
                list.Add(new StockHolding { id = holdings[i].id, shares = holdings[i].shares, averageCost = holdings[i].averageCost });
            return list;
        }

        public List<ShopItemDef> GetShopItems(ShopInstance shop)
        {
            List<ShopItemDef> list = new List<ShopItemDef>();
            if (CityGenerator.FastFoodMenu(shop, list)) return list;   // 5.0: MFC / Tom Pearls
            switch (shop.kind)
            {
                case ShopKind.Market:
                    list.Add(new ShopItemDef("medkit", "İlk Yardım Çantası (+60 HP)", 150, "heal", 60));
                    list.Add(new ShopItemDef("armor", "Zırh Plakası (+50)", 350, "armor", 50));
                    list.Add(new ShopItemDef("sandwich", "Sandviç (+25 HP)", 40, "heal", 25));
                    list.Add(new ShopItemDef("energy", "Enerji İçeceği (+15)", 25, "heal", 15));
                    break;
                case ShopKind.Gunshop:
                    for (int i = 0; i < GameData.Weapons.Count; i++)
                    {
                        WeaponDef w = GameData.Weapons[i];
                        if (w.cls == WeaponClass.Melee || w.price <= 0) continue;
                        ShopItemDef item = new ShopItemDef("w_" + w.id, w.name + "  ·  " + w.price.ToString("N0") + "$", w.price, "weapon", 0, w.id);
                        list.Add(item);
                    }
                    list.Add(new ShopItemDef("ammo_pistol", "Tabanca Mermisi x50", 120, "ammo", 50, "pistol"));
                    list.Add(new ShopItemDef("ammo_rifle", "Tüfek Mermisi x90", 280, "ammo", 90, "rifle"));
                    list.Add(new ShopItemDef("armor", "Ağır Zırh", 800, "armor", 100));
                    list.Add(new ShopItemDef("parasut", Parachute.Owned ? "Paraşüt (sırtında var)" : "Paraşüt (yüksekten atlarken SPACE)", Parachute.Owned ? 0 : 500, "parachute", 1));
                    break;
                case ShopKind.Restaurant:
                    list.Add(new ShopItemDef("burger", "Hamburger (+35 HP)", 60, "heal", 35));
                    list.Add(new ShopItemDef("steak", "Biftek (+60 HP)", 120, "heal", 60));
                    list.Add(new ShopItemDef("pizza", "Pizza (+45 HP)", 80, "heal", 45));
                    break;
                case ShopKind.Cafe:
                    list.Add(new ShopItemDef("coffee", "Espresso (+10 HP, enerji)", 25, "heal", 10));
                    list.Add(new ShopItemDef("cheesecake", "Cheesecake (+20 HP)", 45, "heal", 20));
                    break;
                case ShopKind.Burger:
                    list.Add(new ShopItemDef("burger", "Double Cheeseburger (+35 HP)", 14, "heal", 35));
                    list.Add(new ShopItemDef("fries", "Patates + Ayran (+15 HP)", 7, "heal", 15));
                    list.Add(new ShopItemDef("menu", "Büyük Menü (+60 HP)", 22, "heal", 60));
                    break;
                case ShopKind.Pizza:
                    list.Add(new ShopItemDef("slice", "Dilim Pizza (+20 HP)", 6, "heal", 20));
                    list.Add(new ShopItemDef("pizza_big", "Büyük Boy Karışık (+70 HP)", 24, "heal", 70));
                    break;
                case ShopKind.Bar:
                    list.Add(new ShopItemDef("lemonade", "Limonata (+10 HP)", 25, "heal", 10));
                    list.Add(new ShopItemDef("smoothie", "Tropik Smoothie (+25 HP)", 60, "heal", 25));
                    break;
                case ShopKind.Pharmacy:
                    list.Add(new ShopItemDef("medkit", "Tam Tedavi", 500, "heal", 100));
                    list.Add(new ShopItemDef("painkiller", "Ağrı Kesici (+35 HP)", 120, "heal", 35));
                    break;
                case ShopKind.Hospital:
                    list.Add(new ShopItemDef("hospital", "Acil Tedavi", 250, "heal", 100));
                    list.Add(new ShopItemDef("checkup", "Check-up (+40 HP)", 90, "heal", 40));
                    break;
                case ShopKind.Clothing:
                    list.Add(new ShopItemDef("shirt_red", "Kırmızı Gömlek", 250, "shirt", 0));
                    list.Add(new ShopItemDef("shirt_white", "Beyaz Gömlek", 250, "shirt", 1));
                    list.Add(new ShopItemDef("shirt_black", "Siyah Gömlek", 350, "shirt", 2));
                    list.Add(new ShopItemDef("shirt_cyan", "Neon Cyan Gömlek", 500, "shirt", 3));
                    list.Add(new ShopItemDef("pants_black", "Siyah Pantolon", 300, "pants", 0));
                    list.Add(new ShopItemDef("pants_white", "Beyaz Pantolon", 350, "pants", 1));
                    foreach (ShopItemDef d in list) d.cat = d.kind == "pants" ? "PANTOLON" : "GÖMLEK";
                    for (int i = 0; i < Outfit.All.Count; i++) { Outfit.Item o = Outfit.All[i]; bool has = Outfit.Owned(o), worn = Outfit.Worn(CharacterSwitch.ActiveIndex, o.slot) == o.value; list.Add(new ShopItemDef(o.id, o.name, has ? 0 : o.price, "outfit", i) { cat = o.cat, button = worn ? "ÇIKAR" : has ? "GİY" : null, description = worn ? "Üstünde" : has ? "Dolabında" : "" }); }
                    break;
                case ShopKind.Mechanic:
                    list.Add(new ShopItemDef("repair", "Araç Tamiri", 300, "repair", 100));
                    list.Add(new ShopItemDef("repair_full", "Tam Restorasyon", 900, "repair", 200));
                    list.Add(new ShopItemDef("paint_red", "Boya · Ateş Kırmızısı", 400, "paint", 0));
                    list.Add(new ShopItemDef("paint_cyan", "Boya · Neon Turkuaz", 400, "paint", 1));
                    list.Add(new ShopItemDef("paint_black", "Boya · Mat Siyah", 400, "paint", 2));
                    list.Add(new ShopItemDef("paint_pink", "Boya · L.A. Pembe", 400, "paint", 3));
                    list.Add(new ShopItemDef("tune1", "Motor Tuning Sv.1 (+%12)", 2500, "tune", 112));
                    list.Add(new ShopItemDef("paint_white", "Boya · İnci Beyazı", 450, "paint", 4));
                    list.Add(new ShopItemDef("paint_gold", "Boya · Altın", 900, "paint", 5));
                    list.Add(new ShopItemDef("paint_purple", "Boya · Gece Moru", 450, "paint", 6));
                    list.Add(new ShopItemDef("tune2", "Motor Tuning Sv.2 (+%25)", 6000, "tune", 125));
                    list.Add(new ShopItemDef("tune3", "Motor Tuning Sv.3 (+%40)", 14000, "tune", 140));
                    list.Add(new ShopItemDef("neon_pink", "Alt Neon · Pembe", 1500, "neon", 0));
                    list.Add(new ShopItemDef("neon_cyan", "Alt Neon · Turkuaz", 1500, "neon", 1));
                    list.Add(new ShopItemDef("neon_green", "Alt Neon · Yeşil", 1500, "neon", 2));
                    list.Add(new ShopItemDef("neon_off", "Alt Neonu Sök", 100, "neon", -1));
                    for (int i = 1; i < 5; i++) list.Add(new ShopItemDef("rim" + i, "Jant · " + CarExtras.RimNames[i], 900 + i * 350, "rim", i)); list.Add(new ShopItemDef("rim0", "Jant · Orijinal", 100, "rim", 0));
                    for (int i = 1; i < 4; i++) list.Add(new ShopItemDef("film" + i, "Cam filmi · " + CarExtras.FilmNames[i], 250 + i * 150, "film", i)); list.Add(new ShopItemDef("film0", "Cam filmini sök", 50, "film", 0));
                    for (int i = 1; i < 4; i++) list.Add(new ShopItemDef("wing" + i, "Kanat · " + CarExtras.WingNames[i], 500 + i * 600, "wing", i)); list.Add(new ShopItemDef("wing0", "Kanadı sök", 50, "wing", 0));
                    for (int i = 1; i < 4; i++) list.Add(new ShopItemDef("pipe" + i, "Egzoz · " + CarExtras.PipeNames[i], 600 + i * 500, "pipe", i)); list.Add(new ShopItemDef("pipe0", "Egzoz · Orijinal", 100, "pipe", 0));
                    list.Add(new ShopItemDef("plate", "Özel plaka (yazıyı sen seç)", 750, "plate", 0)); list.Add(new ShopItemDef("spare", "Yedek lastik", 180, "spare", 1)); list.Add(new ShopItemDef("drift1", "Drift ayarı tak", 2200, "drift", 1)); list.Add(new ShopItemDef("drift0", "Drift ayarını sök", 100, "drift", 0));
                    for (int i = 0; i < CarMore.HornNames.Length; i++) list.Add(new ShopItemDef("horn" + i, "Korna · " + CarMore.HornNames[i], i == 0 ? 50 : 200 + i * 150, "horn", i));
                    foreach (ShopItemDef d in list) d.cat = d.kind == "repair" ? "TAMİR" : d.kind == "paint" ? "BOYA" : d.kind == "tune" ? "MOTOR" : d.kind == "neon" ? "NEON" : d.kind == "rim" ? "JANT" : d.kind == "film" ? "CAM" : d.kind == "wing" ? "KANAT" : d.kind == "pipe" ? "EGZOZ" : d.kind == "horn" ? "KORNA" : "DİĞER";
                    break;
                case ShopKind.CarDealer: CarShop.List(list); break;
                case ShopKind.Gym:
                    list.Add(new ShopItemDef("gym", "Antrenman (+40 HP, +stamina)", 80, "heal", 40));
                    break;
                case ShopKind.Hotel:
                    list.Add(new ShopItemDef("rest", "Gece Konaklaması (tam iyileşme)", 250, "rest", 100));
                    break;
                case ShopKind.Casino:
                    list.Add(new ShopItemDef("bet_small", "Küçük Bahis · $500", 500, "gamble", 500));
                    list.Add(new ShopItemDef("bet_big", "Büyük Bahis · $5.000", 5000, "gamble", 5000));
                    break;
                case ShopKind.Marina:
                    list.Add(new ShopItemDef("jetski_rent", "Jet Ski Kirala · Wave Rider", 300, "boat", 0, "jetski"));
                    list.Add(new ShopItemDef("boat_rent", "Tekne Kirala · Marina Runner", 800, "boat", 0, "boat"));
                    list.Add(new ShopItemDef("fastboat_rent", "Sürat Teknesi Kirala · Wave Cutter", 1600, "boat", 0, "fastboat"));
                    list.Add(new ShopItemDef("yacht_rent", "Yat Kirala · Lüks Yat", 5000, "boat", 0, "yacht"));
                    break;
                case ShopKind.Tech:
                    if (SlotPrefs.GetInt("phone.pro") == 1) list.Add(new ShopItemDef("phonecase", "Telefonun zaten Pro", 0, "phonepro", 1));
                    else list.Add(new ShopItemDef("phone", "WeeK Telefon Pro (vale bedava, meslek maaşı +%10)", 1000, "phonepro", 0));
                    break;
                default:
                    list.Add(new ShopItemDef("snack", "Atıştırmalık (+10 HP)", 20, "heal", 10));
                    break;
            }
            return list;
        }

        public bool BuyShopItem(ShopInstance shop, ShopItemDef item)
        {
            if (item == null) return false;
            if (item.price > 0 && !GameManager.I.SpendMoney(item.price)) return false;
            switch (item.kind)
            {
                case "heal":
                    GameManager.I.HealPlayer(Mathf.RoundToInt(item.value));
                    break;
                case "armor":
                    GameManager.I.HealPlayer(Mathf.RoundToInt(item.value), true);
                    break;
                case "weapon":
                    if (GameManager.I.Player != null && GameManager.I.Player.Combat != null)
                        GameManager.I.Player.Combat.AddWeapon(item.weaponId);
                    break;
                case "ammo":
                    if (GameManager.I.Player != null && GameManager.I.Player.Combat != null)
                        GameManager.I.Player.Combat.AddAmmo(item.weaponId, Mathf.RoundToInt(item.value));
                    break;
                case "repair":
                    if (GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle != null)
                        GameManager.I.Player.CurrentVehicle.Repair(item.value);
                    else GameManager.I.Notify("Tamir için bir aracın içinde olmalısın.", UITheme.Bad);
                    break;
                case "rest":
                    GameManager.I.HealPlayer(100);
                    GameManager.I.HealPlayer(100, true);
                    if (GameManager.I.DayNight != null) GameManager.I.DayNight.SetTime(GameManager.I.DayNight.TimeOfDay + 8f);
                    break;
                case "shirt":
                    if (GameManager.I.Player != null)
                    {
                        Color[] shirts = { new Color(0.75f, 0.15f, 0.2f), new Color(0.92f, 0.92f, 0.9f), new Color(0.08f, 0.08f, 0.1f), new Color(0.1f, 0.85f, 0.95f) };
                        GameManager.I.Player.SetOutfit(shirts[Mathf.Clamp((int)item.value, 0, shirts.Length - 1)], new Color(0.1f, 0.12f, 0.18f));
                    }
                    break;
                case "pants":
                    if (GameManager.I.Player != null)
                    {
                        GameManager.I.HealPlayer(0);
                        Color pants = item.value < 0.5f ? new Color(0.08f, 0.08f, 0.1f) : new Color(0.85f, 0.85f, 0.82f);
                        CharacterRig rig = GameManager.I.Player.Avatar;
                        if (rig != null) { rig.SetPants(pants); Wardrobe.Keep(Color.clear, pants); }
                    }
                    break;
                case "phonepro":
                    if (item.value > 0.5f) GameManager.I.Notify("Telefonun zaten Pro.", UITheme.Muted);
                    else { SlotPrefs.SetInt("phone.pro", 1); GameManager.I.Notify("WeeK Telefon Pro: vale artık bedava, meslek maaşların %10 fazla.", UITheme.Good); }
                    break;
                case "gamble":
                    if (UnityEngine.Random.value < 0.45f)
                    {
                        float win = item.value * (1.6f + UnityEngine.Random.value);
                        GameManager.I.AddMoney(win);
                        GameManager.I.Notify("Kazandın! +" + UIFactory.Money(win), UITheme.Good);
                    }
                    else GameManager.I.Notify("Kaybettin. Kumar bazen acımasızdır.", UITheme.Bad);
                    break;
                case "paint":
                case "tune":
                case "neon":
                    {
                        Vehicle cv = GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
                        if (cv == null) { GameManager.I.Money += item.price; GameManager.I.Notify("Modifiye için aracınla garaja gel.", UITheme.Bad); break; }
                        if (item.kind == "paint")
                        {
                            Color[] pc = { new Color(0.85f, 0.05f, 0.08f), new Color(0.05f, 0.85f, 0.85f), new Color(0.04f, 0.04f, 0.05f), new Color(1f, 0.3f, 0.65f), new Color(0.95f, 0.95f, 0.92f), new Color(0.85f, 0.65f, 0.15f), new Color(0.3f, 0.1f, 0.5f) };
                            cv.Repaint(pc[Mathf.Clamp(Mathf.RoundToInt(item.value), 0, pc.Length - 1)]);
                            GameManager.I.Notify("Araç boyandı. Yepyeni görünüyor!", UITheme.Good);
                        }
                        else if (item.kind == "neon")
                        {
                            Color[] nc = { new Color(1f, 0.2f, 0.7f), new Color(0.1f, 0.95f, 1f), new Color(0.3f, 1f, 0.35f) };
                            int ni = Mathf.RoundToInt(item.value);
                            cv.SetNeon(ni < 0 ? Color.clear : nc[Mathf.Clamp(ni, 0, nc.Length - 1)]);
                            GameManager.I.Notify(ni < 0 ? "Neon söküldü." : "Alt neon takıldı. Gece çok iyi görünecek!", UITheme.Good);
                        }
                        else { cv.tune = Mathf.Max(cv.tune, item.value / 100f); GameManager.I.Notify("Motor tuning yapıldı: +%" + Mathf.RoundToInt((cv.tune - 1f) * 100f) + " güç", UITheme.Good); }
                        break;
                    }
                case "parachute": SlotPrefs.SetInt("parasut", 1); break;
                case "outfit": { Outfit.Item o = Outfit.All[(int)item.value]; Outfit.Put(o.slot, Outfit.Worn(CharacterSwitch.ActiveIndex, o.slot) == o.value ? 0 : o.value); break; }
                case "rim": case "film": case "wing": case "pipe": case "plate": case "drift": case "spare": case "horn":
                    {
                        Vehicle cv = GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null; bool needs = item.kind != "pipe" && item.kind != "drift" && item.kind != "spare" && item.kind != "horn";
                        if (cv == null || cv.def.boat || cv.air != null || SmallRides.Is(cv.def.id) || needs && !CarExtras.Tunable(cv)) { GameManager.I.Money += item.price; GameManager.I.Notify(cv == null ? "Modifiye için aracınla garaja gel." : "Bu araca takılamıyor.", UITheme.Bad); break; }
                        CarExtras x = CarExtras.Of(cv); int k = (int)item.value;
                        if (item.kind == "rim") x.rim = k; else if (item.kind == "film") x.film = k; else if (item.kind == "wing") x.wing = k; else if (item.kind == "pipe") x.pipe = k; else if (item.kind == "drift") x.drift = k == 1; else if (item.kind == "spare") x.spare = 1; else if (item.kind == "horn") { x.horn = k; cv.Horn(); }
                        else { PlaceBox.Ask("PLAKA YAZISI", x.plate, s => { string t = CarExtras.CleanPlate(s); x.plate = t; x.Dress(); GameManager.I.Notify(t.Length > 0 ? "Yeni plakan: " + t : "Özel plaka söküldü.", UITheme.Good); }); break; }
                        x.Dress(); GameManager.I.Notify("Takıldı: " + item.name, UITheme.Good); break;
                    }
                case "boat":
                    if (CityGenerator.I != null && CityGenerator.I.SpawnRental(string.IsNullOrEmpty(item.weaponId) ? "boat" : item.weaponId))
                    {
                        GameManager.I.Notify("Kiralandı! Denizin tadını çıkar. Uzaktaki adayı gör.", UITheme.Cyan);
                    }
                    else
                    {
                        GameManager.I.Money += item.price;   // refund
                        GameManager.I.Notify("Kiralama yapılamadı.", UITheme.Bad);
                    }
                    break;
                default:
                    GameManager.I.Notify("Satın alındı.", UITheme.Muted);
                    break;
            }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.5f);
            return true;
        }

        public void BuyAllPropertyIncome() { }

        void OnDestroy() { if (I == this) I = null; }
    }
}
