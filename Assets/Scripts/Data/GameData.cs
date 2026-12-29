using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public enum WeaponClass { Melee, Pistol, SMG, Rifle, Shotgun, Sniper, Heavy, Thrown, Taser }
    public enum VehicleClass { Sedan, Sport, Super, SUV, Truck, Bike, Boat, Service, Emergency }
    public enum ShopKind
    {
        Market, Gunshop, Restaurant, Pharmacy, Clothing, Mechanic, Bar, Cafe, Airport,
        Hospital, School, Bank, Gym, Salon, Gas, Library, Cinema, Museum, Hotel, Marina,
        RealEstate, Tech, Music, Casino, Greengrocer,
        Jeweler, Police, Office, Apartment, Arcade, Bowling, Tattoo, Burger, Pizza, CarDealer,
        Bakkal, Butcher, Bakery, Florist
    }
    public enum ObjectiveType { Goto, Interact, Kill, StealVehicle, EscapeWanted, BuyProperty, BuyStock, PhoneApp, CareerShift, WaitProfit, Evade, Destroy }
    public enum PropertyKind { Safehouse, Club, Business, Villa, Warehouse, Marina, Casino, Office }

    [Serializable]
    public class WeaponDef
    {
        public string id;
        public string name;
        public string description;
        public WeaponClass cls;
        public int price;
        public float damage;
        public float range;
        public float fireRate;      // shots per second
        public float spread;        // radians
        public bool automatic;
        public int magazine;
        public int reserve;
        public int pellets = 1;
        public float recoil = 1f;
        public Color tracer = new Color(1f, 0.78f, 0.35f);
    }

    [Serializable]
    public class VehicleDef
    {
        public string id;
        public string name;
        public string description;
        public VehicleClass cls;
        public int price;
        public float maxSpeed = 160f;      // km/h
        public float acceleration = 9f;    // m/s^2
        public float handling = 1f;
        public float mass = 1500f;
        public float width = 2.0f;
        public float height = 1.4f;
        public float length = 4.4f;
        public Color color = Color.white;
        public int seats = 2;
        public bool siren;
        public bool boat;
    }

    [Serializable]
    public class CareerAction
    {
        public string id;
        public string name;
        public int money;
        public int xp;
        public CareerAction(string id, string name, int money, int xp)
        {
            this.id = id; this.name = name; this.money = money; this.xp = xp;
        }
    }

    [Serializable]
    public class CareerDef
    {
        public string id;
        public string name;
        public string description;
        public string place;
        public int salary;
        public int xp;
        public int requiredLevel;
        public int maxLevel = 10;
        public Color color = Color.cyan;
        public List<CareerAction> actions = new List<CareerAction>();
    }

    [Serializable]
    public class ZoneDef
    {
        public string id;
        public string name;
        public Vector2 center;
        public float radius;
        public string description;
        public float danger;
        public float wealth;
        public Color color;
        public string architecture; // deco, glass, latin, luxury, industrial, island
    }

    [Serializable]
    public class ShopItemDef
    {
        public string id;
        public string name;
        public string description;
        public int price;
        public string kind; // heal, armor, weapon, ammo, clothing, repair, property, item, boost
        public float value;
        public string weaponId;
        public Color color = Color.white;
        public string cat = "", button;   // 7.7: tab in the shop, text of the button

        public ShopItemDef(string id, string name, int price, string kind, float value = 0f, string weaponId = null)
        {
            this.id = id; this.name = name; this.price = price; this.kind = kind; this.value = value; this.weaponId = weaponId;
            description = "";
        }
    }

    [Serializable]
    public class PropertyDef
    {
        public string id;
        public string name;
        public string description;
        public int price;
        public int dailyIncome;
        public PropertyKind kind;
        public Vector3 position;
        public Color color = Color.cyan;
    }

    [Serializable]
    public class StockDef
    {
        public string id;
        public string name;
        public string ticker;
        public float basePrice;
        public float volatility;
        public string sector;
        public Color color = Color.cyan;
    }

    [Serializable]
    public class DialogueLine
    {
        public string speaker;
        public string text;
        public float hold = 3.2f;
        public DialogueLine(string speaker, string text, float hold = 3.2f)
        {
            this.speaker = speaker; this.text = text; this.hold = hold;
        }
    }

    [Serializable]
    public class ObjectiveDef
    {
        public ObjectiveType type;
        public string text;
        public Vector3 target;
        public float radius = 4f;
        public int count = 1;
        public float timeLimit;
        public string targetId;
        public string appId;
        public string vehicle;   // a vehicle that appears next to the player (or as the target, for Destroy) when the objective starts
        public int wanted;       // wanted level set when the objective starts (0 = unchanged)

        public ObjectiveDef(ObjectiveType type, string text, Vector3 target, float radius = 4f, int count = 1)
        {
            this.type = type; this.text = text; this.target = target; this.radius = radius; this.count = count;
        }
    }

    [Serializable]
    public class MissionDef
    {
        public string id;
        public int act;
        public string title;
        public string subtitle;
        public string description;
        public int rewardMoney;
        public int rewardXp;
        public string unlockCareer;
        public string rewardWeapon;
        public Vector3 start;
        public List<ObjectiveDef> objectives = new List<ObjectiveDef>();
        public List<DialogueLine> intro = new List<DialogueLine>();
        public List<DialogueLine> outro = new List<DialogueLine>();
        public bool setsWanted;
        public int wantedLevel;
        public bool finale;
    }

    public static partial class GameData
    {
        public const string GameTitle = "WeeK VII";
        public const string Version = "7.10.0";
        public const int CityCells = 17;          // 17 x 17 blocks
        public const float CellSize = 60f;        // 46 m block + 14 m road
        /// <summary>The street grid runs -8..8 east-west and -8..GridMaxZ north-south (the city grew north in 3.5.0).</summary>
        public const int GridMaxZ = 15;
        /// <summary>Northernmost east-west street (z).</summary>
        public const float CityMaxZ = GridMaxZ * 60f;
        public const float RoadWidth = 14f;
        public const float SidewalkWidth = 3.2f;
        public const float BuildStart = 9.6f;

        public static readonly Color NeonCyan = new Color(0.05f, 0.92f, 1f);
        public static readonly Color NeonPink = new Color(1f, 0.18f, 0.52f);
        public static readonly Color NeonAmber = new Color(1f, 0.62f, 0.16f);
        public static readonly Color NeonViolet = new Color(0.66f, 0.28f, 1f);

        public static List<WeaponDef> Weapons;
        public static List<VehicleDef> Vehicles;
        public static List<CareerDef> Careers;
        public static List<ZoneDef> Zones;
        public static List<PropertyDef> Properties;
        public static List<StockDef> Stocks;
        public const bool StoryEnabled = false;
        public static List<MissionDef> Missions;
        public static Dictionary<ShopKind, string> ShopNames;
        public static Dictionary<ShopKind, Color> ShopColors;

        static GameData()
        {
            BuildWeapons();
            BuildVehicles();
            BuildCareers();
            BuildZones();
            BuildProperties();
            BuildStocks();
            BuildMissions();
            BuildShops();
        }

        public static Vector3 V(float x, float z, float y = 0f)
        {
            return new Vector3(x, y, z);
        }

        public static ZoneDef ZoneAt(Vector3 p)
        {
            ZoneDef best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < Zones.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), Zones[i].center);
                if (d < Zones[i].radius && d < bd) { bd = d; best = Zones[i]; }
            }
            if (best != null) return best;
            // Starfish Island is intentionally outside the main grid.
            if (p.x > 520f) return Zones.Find(z => z.id == "starfish_island");
            return Zones.Find(z => z.id == "vice_beach");
        }

        public static WeaponDef Weapon(string id)
        {
            return Weapons.Find(w => w.id == id);
        }

        public static VehicleDef Vehicle(string id)
        {
            return NomiCity.BusId(id) ? NomiCity.BusDef(id) : NomiAir.Liner(id) ? NomiAir.Def(id) : Vehicles.Find(v => v.id == id);
        }

        public static CareerDef Career(string id)
        {
            return Careers.Find(c => c.id == id);
        }

        public static MissionDef Mission(string id)
        {
            return Missions.Find(m => m.id == id);
        }

        static void BuildWeapons()
        {
            Weapons = new List<WeaponDef>
            {
                W("fist", "Yumruk", WeaponClass.Melee, 0, 22, 2.4f, 2.2f, 0f, false, 0, 0, 1, "Sokak dövüşü. Sessiz ve bedava."),
                W("knife", "Sustalı", WeaponClass.Melee, 250, 42, 2.8f, 1.8f, 0f, false, 0, 0, 1, "Yakın mesafe için ölümcül."),
                W("bat", "Beyzbol Sopası", WeaponClass.Melee, 350, 55, 3.1f, 1.5f, 0f, false, 0, 0, 1, "Ağır ve yavaş, ama ikna edici."),
                W("pistol", "Tabanca", WeaponClass.Pistol, 700, 26, 90f, 2.1f, 0.018f, false, 12, 96, 1, "Los Angeles'ın klasiği. Her zaman işe yarar."),
                W("glock", "Glock 17", WeaponClass.Pistol, 950, 23, 85f, 2.8f, 0.014f, false, 17, 102, 1, "Hızlı, hafif ve güvenilir."),
                W("smg", "SMG", WeaponClass.SMG, 1800, 15, 75f, 11.5f, 0.036f, true, 30, 210, 1, "Yakın mesafe temizliği."),
                W("uzi", "Uzi", WeaponClass.SMG, 1500, 13, 68f, 14f, 0.045f, true, 25, 200, 1, "Sokakların en gürültülü dostu."),
                W("rifle", "Hizmet Tüfeği", WeaponClass.Rifle, 2600, 38, 160f, 2.4f, 0.009f, false, 20, 120, 1, "Dengeli, isabetli, ölümcül."),
                W("ak47", "AK-47", WeaponClass.Rifle, 3200, 33, 145f, 8.5f, 0.028f, true, 30, 240, 1, "Güç ve kaos."),
                W("m4", "M4A1", WeaponClass.Rifle, 3600, 30, 165f, 10f, 0.021f, true, 30, 240, 1, "Modern ve kontrollü."),
                W("shotgun", "Pompalı", WeaponClass.Shotgun, 2400, 11, 30f, 0.95f, 0.11f, false, 6, 48, 9, "Tek hamlede yakın mesafe çözümü."),
                W("sniper", "Keskin Nişancı", WeaponClass.Sniper, 4800, 125, 380f, 0.72f, 0.0015f, false, 5, 25, 1, "Uzaktan, tek nefeste."),
                W("minigun", "Minigun", WeaponClass.Heavy, 12000, 17, 110f, 20f, 0.055f, true, 100, 400, 1, "Şehri yeniden şekillendirir."),
                W("rpg", "Roketatar", WeaponClass.Heavy, 9000, 220, 60f, 0.65f, 0.01f, false, 1, 5, 1, "Kapı zili gibi."),
                W("grenade", "El Bombası", WeaponClass.Thrown, 1200, 160, 24f, 0.8f, 0.02f, false, 1, 6, 1, "Mekânı boşaltmanın hızlı yolu."),
                W("taser", "Taser", WeaponClass.Taser, 900, 8, 16f, 0.9f, 0.02f, false, 4, 12, 1, "Polis alternatifi: uyuştur, sorun çıkarma."),
            };
            Weapons[0].tracer = new Color(1f, 1f, 1f);
            Weapons[3].tracer = new Color(1f, 0.75f, 0.3f);
            Weapons[10].tracer = new Color(1f, 0.5f, 0.15f);
            Weapons[12].tracer = new Color(1f, 0.25f, 0.1f);
            Weapons[13].tracer = new Color(1f, 0.3f, 0.05f);
        }

        static WeaponDef W(string id, string name, WeaponClass cls, int price, float dmg, float range, float rate, float spread,
            bool auto, int mag, int reserve, int pellets, string desc)
        {
            return new WeaponDef
            {
                id = id, name = name, cls = cls, price = price, damage = dmg, range = range, fireRate = rate,
                spread = spread, automatic = auto, magazine = mag, reserve = reserve, pellets = pellets,
                description = desc, recoil = Mathf.Lerp(0.5f, 2.2f, Mathf.InverseLerp(10, 120, dmg))
            };
        }

        static void BuildVehicles()
        {
            Vehicles = new List<VehicleDef>
            {
                V("sedan", "Ocean Sedan", VehicleClass.Sedan, 18000, 165, 8.5f, 1.0f, 1500, 2.0f, 1.4f, 4.5f, new Color(0.82f, 0.84f, 0.86f), 4),
                V("sport", "L.A. GT", VehicleClass.Sport, 68000, 232, 12.5f, 1.25f, 1280, 2.0f, 1.1f, 4.3f, new Color(0.95f, 0.15f, 0.2f), 2),
                V("super", "Lamborghini Huracán", VehicleClass.Super, 145000, 295, 15.5f, 1.38f, 1180, 2.05f, 1.0f, 4.5f, new Color(1f, 0.55f, 0.08f), 2),
                V("suv", "Beach Rover", VehicleClass.SUV, 32000, 148, 7.2f, 0.82f, 2150, 2.15f, 1.85f, 4.9f, new Color(0.2f, 0.42f, 0.32f), 4),
                V("pickup", "Ford F-150", VehicleClass.SUV, 26000, 140, 6.8f, 0.78f, 2300, 2.2f, 1.8f, 5.2f, new Color(0.36f, 0.3f, 0.24f), 2),
                V("truck", "Hauler", VehicleClass.Truck, 44000, 112, 4.5f, 0.55f, 5200, 2.5f, 2.4f, 6.6f, new Color(0.28f, 0.32f, 0.36f), 2),
                V("taxi", "Toyota Camry Taksi", VehicleClass.Service, 20000, 170, 8.8f, 1.0f, 1550, 2.0f, 1.45f, 4.5f, new Color(1f, 0.76f, 0.1f), 4),
                V("police", "WLPD Cruiser", VehicleClass.Emergency, 0, 205, 11.5f, 1.15f, 1800, 2.1f, 1.5f, 4.7f, new Color(0.06f, 0.1f, 0.18f), 4, true),
                V("ambulance", "Ford E-450 Ambulans", VehicleClass.Service, 0, 145, 5.8f, 0.7f, 3100, 2.2f, 2.0f, 5.5f, new Color(0.92f, 0.94f, 0.95f), 4, true),
                V("firetruck", "Pierce İtfaiye", VehicleClass.Service, 0, 125, 4.2f, 0.6f, 4300, 2.45f, 2.2f, 6.1f, new Color(0.78f, 0.06f, 0.05f), 4, true),
                V("luxury", "Mercedes-Benz S-Class", VehicleClass.Sedan, 92000, 205, 11f, 1.18f, 1760, 2.1f, 1.5f, 5.0f, new Color(0.13f, 0.13f, 0.16f), 4),
                V("coupe", "BMW M4", VehicleClass.Sport, 54000, 210, 11.8f, 1.2f, 1390, 1.95f, 1.2f, 4.35f, new Color(0.25f, 0.5f, 0.95f), 2),
                V("minivan", "Honda Odyssey", VehicleClass.Sedan, 21000, 140, 6.4f, 0.72f, 1950, 2.1f, 1.8f, 4.9f, new Color(0.55f, 0.58f, 0.6f), 5),
                V("motorcycle", "Nightblade", VehicleClass.Bike, 24000, 195, 14f, 1.3f, 290, 0.8f, 1.15f, 2.2f, new Color(0.1f, 0.1f, 0.12f), 1),
                V("sportbike", "Neon Fang", VehicleClass.Bike, 58000, 255, 17f, 1.42f, 215, 0.75f, 1.1f, 2.05f, new Color(0.1f, 0.85f, 0.9f), 1),
                V("chopper", "Coast Chopper", VehicleClass.Bike, 31000, 175, 11f, 1.05f, 340, 0.9f, 1.25f, 2.45f, new Color(0.35f, 0.12f, 0.08f), 1),
                V("atv", "Dune ATV", VehicleClass.Bike, 12000, 105, 10f, 1.5f, 420, 1.3f, 1.2f, 2.4f, new Color(0.75f, 0.55f, 0.1f), 1),
                V("boat", "Marina Runner", VehicleClass.Boat, 35000, 95, 6f, 0.9f, 850, 2.5f, 1.4f, 6.8f, new Color(0.94f, 0.96f, 0.98f), 3, false, true),
                V("fastboat", "Wave Cutter", VehicleClass.Boat, 72000, 135, 9f, 1.1f, 560, 2.1f, 1.2f, 6.2f, new Color(0.05f, 0.7f, 0.95f), 2, false, true),
                V("helicopter", "Sky Shark Helikopter", VehicleClass.Service, 220000, 210, 8f, 1f, 2900, 3f, 2.4f, 5f, new Color(0.15f, 0.18f, 0.2f), 2),
                V("kart", "Beach Kart", VehicleClass.Sport, 0, 95, 10f, 1.6f, 260, 1.3f, 0.75f, 2.2f, new Color(1f, 0.45f, 0.05f), 1),
                V("jetski", "Wave Rider", VehicleClass.Boat, 9000, 120, 11f, 1.5f, 320, 1.2f, 1.0f, 3.0f, new Color(1f, 0.85f, 0.1f), 1, false, true),
                V("yacht", "Lüks Yat", VehicleClass.Boat, 250000, 72, 3.6f, 0.55f, 7500, 4.4f, 2.2f, 15f, new Color(0.97f, 0.97f, 0.99f), 6, false, true),
                V("tank", "WLPD Zırhlı Tank", VehicleClass.Emergency, 0, 58, 4.2f, 0.6f, 9500, 3.4f, 2.3f, 7.2f, new Color(0.22f, 0.27f, 0.2f), 1),
                V("jet", "Bosphorus Falcon Jet", VehicleClass.Service, 950000, 430, 24f, 1f, 6200, 2.6f, 2.3f, 11f, new Color(0.62f, 0.66f, 0.7f), 1),
                V("bicycle", "Sahil Bisikleti", VehicleClass.Bike, 300, 36, 4.2f, 1.5f, 95, 0.5f, 1.05f, 1.75f, new Color(0.1f, 0.6f, 0.85f), 1),
                V("escooter", "Elektrikli Scooter", VehicleClass.Bike, 600, 28, 4f, 1.7f, 90, 0.5f, 1.05f, 1.2f, new Color(0.2f, 0.85f, 0.4f), 1),
                V("skate", "Kaykay", VehicleClass.Bike, 120, 27, 4.5f, 1.8f, 80, 0.45f, 1f, 1.1f, new Color(0.85f, 0.25f, 0.5f), 1),
                V("tractor", "Köy Traktörü", VehicleClass.Truck, 12000, 42, 3.5f, 0.9f, 2600, 2.1f, 2.6f, 3.6f, new Color(0.12f, 0.5f, 0.2f), 1),
                V("caravan", "Karavan", VehicleClass.Truck, 48000, 120, 5f, 0.8f, 3200, 2.3f, 2.8f, 6.3f, new Color(0.9f, 0.45f, 0.1f), 2),
            };
        }

        static VehicleDef V(string id, string name, VehicleClass cls, int price, float speed, float accel, float handling,
            float mass, float width, float height, float length, Color color, int seats, bool siren = false, bool boat = false)
        {
            return new VehicleDef
            {
                id = id, name = name, cls = cls, price = price, maxSpeed = speed, acceleration = accel,
                handling = handling, mass = mass, width = width, height = height, length = length,
                color = color, seats = seats, siren = siren, boat = boat,
                description = "Los Angeles sokaklarında adı olan bir makine."
            };
        }

        static void BuildCareers()
        {
            Careers = new List<CareerDef>
            {
                C("cashier", "Kasiyer", "Market tezgahında ödeme al, müşteriyi memnun et.", "Market", 25, 15, 1, new Color(0.2f, 0.8f, 0.5f),
                    new CareerAction("process", "Ödeme İşle", 25, 15), new CareerAction("greet", "Selamla", 8, 5), new CareerAction("bag", "Poşetle", 12, 7)),
                C("waiter", "Garson", "Restoranda sipariş al, servis yap, bahşiş topla.", "Restoran", 32, 20, 1, new Color(1f, 0.6f, 0.2f),
                    new CareerAction("order", "Sipariş Al", 15, 10), new CareerAction("serve", "Servis Yap", 22, 15), new CareerAction("tip", "Bahşiş Al", 30, 12)),
                C("mechanic", "Oto Tamirci", "Motor, kaporta, boya. Şehrin araçlarını hayata döndür.", "Garaj", 38, 22, 2, new Color(0.55f, 0.58f, 0.62f),
                    new CareerAction("repair", "Tamir Et", 40, 22), new CareerAction("paint", "Boya Yap", 32, 16), new CareerAction("tune", "Modifiye", 60, 28)),
                C("delivery", "Kurye", "Paketleri zamanında teslim et. Dikkat çekme.", "Liman", 30, 25, 2, new Color(0.2f, 0.65f, 0.95f),
                    new CareerAction("pickup", "Paketi Al", 18, 10), new CareerAction("drive", "Teslim Et", 45, 25), new CareerAction("rush", "Acil Teslim", 75, 40)),
                C("taxi_driver", "Taksi Şoförü", "Turistleri ve gece kuşlarını istedikleri yere götür.", "Taksi Durağı", 42, 26, 2, new Color(1f, 0.78f, 0.1f),
                    new CareerAction("pickup", "Müşteri Al", 15, 10), new CareerAction("drive", "Sür", 50, 24), new CareerAction("vip", "VIP Yolculuk", 95, 45)),
                C("security", "Gece Güvenliği", "Kulüplerde ve otellerde gölge ol. Kavga çıkarma.", "Sunset Club", 48, 28, 3, new Color(0.5f, 0.4f, 0.9f),
                    new CareerAction("patrol", "Devriye", 35, 20), new CareerAction("check", "Kimlik Kontrol", 28, 14), new CareerAction("eject", "Kapı Dışarı", 55, 32)),
                C("chef", "Şef", "Mutfağın patronu ol. Menüyü sen yaz.", "Restoran", 55, 30, 3, new Color(0.9f, 0.35f, 0.2f),
                    new CareerAction("cook", "Yemek Pişir", 45, 26), new CareerAction("plate", "Tabakla", 30, 18), new CareerAction("special", "Özel Menü", 80, 38)),
                C("paramedic", "Paramedik", "Sahilde ve sokakta hayat kurtar.", "Hastane", 60, 32, 4, new Color(0.95f, 0.25f, 0.3f),
                    new CareerAction("treat", "Tedavi Et", 45, 25), new CareerAction("stabilize", "Stabilize", 60, 32), new CareerAction("rescue", "Kurtar", 85, 45)),
                C("firefighter", "İtfaiyeci", "Alevlerin arasına gir, şehri koru.", "İtfaiye", 58, 34, 4, new Color(0.85f, 0.18f, 0.12f),
                    new CareerAction("extinguish", "Söndür", 55, 30), new CareerAction("rescue", "Kurtar", 70, 40), new CareerAction("inspect", "Denetle", 30, 18)),
                C("programmer", "Yazılımcı", "Los Angeles'ın dijital altyapısını hackle.", "Tech Hub", 75, 38, 5, new Color(0.1f, 0.9f, 0.8f),
                    new CareerAction("code", "Kod Yaz", 60, 35), new CareerAction("debug", "Hata Ayıkla", 50, 28), new CareerAction("hack", "Sız", 110, 55)),
                C("lawyer", "Avukat", "Mahkemede, sokakta kazandığını savun.", "Adliye", 85, 42, 5, new Color(0.75f, 0.62f, 0.35f),
                    new CareerAction("defend", "Savun", 90, 45), new CareerAction("negotiate", "Anlaş", 65, 30), new CareerAction("research", "Araştır", 40, 22)),
                C("banker", "Bankacı", "Paranın aktığı yerde otur. Faizi sen belirle.", "Banka", 100, 48, 6, new Color(0.18f, 0.72f, 0.62f),
                    new CareerAction("invest", "Yatırım", 80, 42), new CareerAction("advise", "Danışmanlık", 65, 32), new CareerAction("audit", "Denetim", 120, 60)),
                C("police_officer", "Polis Memuru", "Devriye, tutuklama, kovalamaca. Rozet ağır.", "Emniyet", 95, 46, 6, new Color(0.15f, 0.35f, 0.8f),
                    new CareerAction("patrol", "Devriye", 50, 28), new CareerAction("arrest", "Tutukla", 90, 45), new CareerAction("chase", "Kovala", 80, 40)),
                C("promoter", "Kulüp Promotörü", "VIP listesi, sahneler, gece hayatı.", "Sunset Club", 110, 52, 7, new Color(1f, 0.2f, 0.65f),
                    new CareerAction("guestlist", "Liste Yap", 70, 35), new CareerAction("vip", "VIP Ağırla", 100, 50), new CareerAction("afterparty", "After Party", 160, 80)),
                C("fixer", "Fixer", "Kimsenin konuşmadığı işleri ayarla. En karanlık kariyer.", "Liman", 150, 65, 8, new Color(0.1f, 0.1f, 0.12f),
                    new CareerAction("arrange", "İş Ayarla", 120, 55), new CareerAction("cleanup", "Temizlik", 180, 90), new CareerAction("broker", "Aracılık", 250, 120)),
            };
        }

        static CareerDef C(string id, string name, string desc, string place, int salary, int xp, int req, Color color, params CareerAction[] actions)
        {
            var c = new CareerDef
            {
                id = id, name = name, description = desc, place = place, salary = salary, xp = xp,
                requiredLevel = req, color = color
            };
            c.actions.AddRange(actions);
            return c;
        }

        static void BuildZones()
        {
            Zones = new List<ZoneDef>
            {
                Z("vice_beach", "Venice Beach", 0, 60, 150, "Palmiyeler, neon oteller ve sonsuz yaz. Şehrin kalbi.", 0.2f, 0.7f, new Color(0.2f, 0.85f, 1f), "deco"),
                Z("downtown", "Downtown", 0, -180, 190, "Cam kuleler, bankalar ve gece boyunca sönmeyen ofisler.", 0.3f, 0.9f, new Color(0.25f, 0.35f, 0.95f), "glass"),
                Z("little_havana", "Koreatown", -260, -20, 145, "Gece pazarı, neon tabelalar ve arka sokaklarda dönen para.", 0.45f, 0.35f, new Color(1f, 0.38f, 0.2f), "latin"),
                Z("washington_beach", "Marina del Rey", -220, 200, 150, "Daha sakin bir sahil. Aileler, koşucular ve küçük kafeler.", 0.12f, 0.5f, new Color(0.35f, 0.85f, 0.55f), "suburban"),
                Z("escobar_hills", "Hollywood Hills", -380, 320, 130, "Tepenin üstünde malikaneler. Zenginlerin sessiz savaşı.", 0.28f, 0.95f, new Color(0.7f, 0.3f, 0.95f), "mansion"),
                Z("little_haiti", "Boyle Heights", -380, -300, 135, "Fabrikalar, terk edilmiş evler ve kimsenin karışmadığı sokaklar.", 0.72f, 0.15f, new Color(0.9f, 0.2f, 0.25f), "latin"),
                Z("ocean_beach", "Santa Monica", 260, -70, 140, "Sörfçüler, plaj büfeleri ve gün batımının en iyi manzarası.", 0.18f, 0.45f, new Color(0.25f, 0.85f, 0.9f), "suburban"),
                Z("vice_port", "San Pedro Limanı", 330, -280, 160, "Konteynerler, vinçler ve gece vardiyasında kaybolan kargolar.", 0.55f, 0.2f, new Color(0.45f, 0.55f, 0.6f), "industrial"),
                Z("industrial", "Industrial Zone", 350, -430, 145, "Baca dumanı, pas ve ucuz iş gücü.", 0.48f, 0.2f, new Color(0.5f, 0.5f, 0.5f), "industrial"),
                Z("starfish_island", "Catalina Island", 700, 320, 150, "Özel iskeleler, villalar ve şehrin en pahalı sessizliği.", 0.12f, 1f, new Color(0.2f, 0.9f, 0.8f), "island"),
                Z("red_dogs", "Kızıl Köpekler Kampı", -860, 0, 210, "Şehrin batısında, çitlerle çevrili çete karargâhı. İçeri girenin vay haline.", 0.98f, 0.1f, new Color(1f, 0.15f, 0.2f), "industrial"),
                Z("grand_beach", "Büyük Sahil", 615, -210, 280, "Kilometrelerce kum, tekne kiralama iskelesi ve gün batımı.", 0.1f, 0.5f, new Color(1f, 0.8f, 0.4f), "suburban"),
                Z("far_island", "Ada Kasabası", 1500, -200, 220, "Denizin ortasında küçük, sakin bir kasaba.", 0.1f, 0.6f, new Color(0.3f, 0.9f, 0.7f), "island"),
                // the northern districts added in 3.5.0 (the city grew seven blocks north)
                Z("neon_strip", "Neon Bulvarı", 0, 620, 190, "Kulüpler, kumarhaneler ve sabaha kadar yanan tabelalar. Şehrin yeni gece kalbi.", 0.35f, 0.75f, new Color(1f, 0.25f, 0.7f), "deco"),
                Z("vice_heights", "Beverly Hills", 300, 760, 200, "Yeni gökdelenler, çatı havuzları ve şehrin yeni zenginleri.", 0.2f, 0.95f, new Color(0.4f, 0.6f, 1f), "glass"),
                Z("north_point", "Kuzey Burnu", -300, 740, 200, "Sessiz sokaklar, bahçeli evler ve deniz kenarında koşu yolu.", 0.15f, 0.55f, new Color(0.4f, 0.9f, 0.5f), "suburban"),
                Z("old_docks", "Eski Rıhtım", 0, 860, 160, "Terk edilmiş depolar, gece yarısı buluşmaları ve kimsenin sormadığı sorular.", 0.6f, 0.2f, new Color(0.6f, 0.55f, 0.5f), "industrial"),
                // 4.12: Kuzey Vice, the big new district north of the old grid (CityNorth.cs)
                Z("north_gate", "Kuzey Kapısı", 0, 1080, 190, "Eski şehirden kuzeye kıvrılan bulvarlar ve yeni yükselen kuleler.", 0.25f, 0.65f, new Color(0.35f, 0.8f, 1f), "glass"),
                Z("roundabout", "Çeşme Meydanı", 0, 1250, 110, "Şehrin yeni göbeği: fıskiye, dikilitaş ve hiç bitmeyen trafik.", 0.2f, 0.75f, new Color(0.5f, 0.9f, 1f), "deco"),
                Z("health_side", "Şifa Yakası", -470, 1440, 260, "Dev hastane, sakin sokaklar ve gece boyu ambulans sirenleri.", 0.15f, 0.6f, new Color(1f, 0.35f, 0.4f), "suburban"),
                Z("justice_side", "Adalet Yakası", 470, 1440, 260, "Emniyet Müdürlüğü burada. Akıllı olan burada suç işlemez.", 0.1f, 0.6f, new Color(0.35f, 0.5f, 1f), "glass"),
                Z("finance", "Finans Merkezi", 0, 1400, 170, "Merkez Bankası, lüks oteller ve takım elbiseli kalabalık.", 0.2f, 1f, new Color(0.3f, 1f, 0.7f), "glass"),
                Z("harbor_road", "Sahil Yolu", 0, 1700, 260, "Okyanusa bakan oteller ve havalimanına uzanan sahil yolu.", 0.15f, 0.8f, new Color(0.3f, 0.9f, 1f), "deco"),
                Z("airport", "LAX Havalimanı", 0, 1990, 760, "Pist, terminal ve adalara kalkan uçaklar.", 0.1f, 0.7f, new Color(0.6f, 0.85f, 1f), "glass"),
            };
        }

        static ZoneDef Z(string id, string name, float x, float z, float radius, string desc, float danger, float wealth, Color color, string arch)
        {
            return new ZoneDef { id = id, name = name, center = new Vector2(x, z), radius = radius, description = desc, danger = danger, wealth = wealth, color = color, architecture = arch };
        }

        static void BuildProperties()
        {
            Properties = new List<PropertyDef>
            {
                P("motel_room", "Ocean View Motel · 12 Numara", "Küçük ama deniz manzaralı. Hikâyenin başladığı yer.", 0, 0, PropertyKind.Safehouse, V(30, 30), new Color(1f, 0.5f, 0.65f)),
                P("malibu_club", "Sunset Club", "Sahilde ikonik bir gece kulübü. Nakit akışı yüksek.", 35000, 850, PropertyKind.Club, V(30, 90), new Color(1f, 0.2f, 0.65f)),
                P("havana_bar", "El Dorado Meyve Evi", "Koreatown'un en eski meyve suyu dükkânı. Müşterisi sadık.", 45000, 700, PropertyKind.Business, V(-260, -20), new Color(1f, 0.45f, 0.15f)),
                P("port_warehouse", "Liman Deposu 7", "Konteyner sahasının kalbinde bir depo. Kirli işler için ideal.", 65000, 1200, PropertyKind.Warehouse, V(330, -270), new Color(0.5f, 0.6f, 0.65f)),
                P("sunset_strip", "Sunset Strip Dükkanları", "Turistlerin cüzdanına açılan üç vitrin.", 80000, 1350, PropertyKind.Business, V(260, -70), new Color(1f, 0.65f, 0.2f)),
                P("beach_house", "Marina del Rey Evi", "Küçük bir bahçe, büyük bir huzur.", 150000, 1600, PropertyKind.Safehouse, V(-220, 200), new Color(0.4f, 0.9f, 0.6f)),
                P("marina", "Catalina Marina", "Yatlar, tekneler ve sessiz ortaklar.", 180000, 2200, PropertyKind.Marina, V(700, 250), new Color(0.2f, 0.8f, 0.95f)),
                P("downtown_office", "L.A. Tower · 41. Kat", "Şehrin en yüksek katında bir ofis. Oradan her şey küçük görünür.", 200000, 2600, PropertyKind.Office, V(0, -180), new Color(0.35f, 0.45f, 1f)),
                P("starfish_villa", "Villa Vega", "Vega'nın malikanesi. Bir gün kapısı sana açılacak.", 500000, 4200, PropertyKind.Villa, V(700, 320), new Color(0.75f, 0.35f, 1f)),
                P("casino", "The Golden Palm", "Kumar, şans ve şehrin en pahalı akşam yemekleri.", 750000, 6500, PropertyKind.Casino, V(-380, 320), new Color(1f, 0.78f, 0.2f)),
                P("port_terminal", "San Pedro Liman Terminali", "Şehrin denize açılan kapısı. Gerçek güç burada tartılır.", 1200000, 9000, PropertyKind.Warehouse, V(330, -430), new Color(0.65f, 0.7f, 0.75f)),
            };
        }

        static PropertyDef P(string id, string name, string desc, int price, int income, PropertyKind kind, Vector3 pos, Color color)
        {
            return new PropertyDef { id = id, name = name, description = desc, price = price, dailyIncome = income, kind = kind, position = pos, color = color };
        }

        static void BuildStocks()
        {
            Stocks = new List<StockDef>
            {
                S("vice_tech", "L.A. Tech", "VTC", 42f, 0.035f, "Teknoloji", new Color(0.1f, 0.85f, 0.9f)),
                S("ocean_bank", "Ocean Bank", "OBN", 88f, 0.018f, "Finans", new Color(0.2f, 0.6f, 0.95f)),
                S("sunset_media", "Sunset Media", "SUN", 31f, 0.045f, "Medya", new Color(1f, 0.45f, 0.2f)),
                S("palm_hotels", "Palm Hotels", "PLM", 67f, 0.026f, "Turizm", new Color(1f, 0.7f, 0.2f)),
                S("neon_motors", "Neon Motors", "NEO", 154f, 0.032f, "Otomotiv", new Color(1f, 0.2f, 0.5f)),
                S("starfish_realty", "Starfish Realty", "SFR", 212f, 0.022f, "Gayrimenkul", new Color(0.7f, 0.3f, 1f)),
                S("portline", "PortLine Logistics", "PRT", 58f, 0.028f, "Lojistik", new Color(0.5f, 0.7f, 0.75f)),
                S("havana_sugar", "Havana Sugar Co.", "HSC", 17f, 0.055f, "Tarım", new Color(0.9f, 0.5f, 0.2f)),
                S("vice_energy", "L.A. Energy", "VCE", 96f, 0.024f, "Enerji", new Color(0.95f, 0.8f, 0.2f)),
                S("club_royale", "Club Royale", "CLR", 74f, 0.04f, "Eğlence", new Color(1f, 0.25f, 0.7f)),
                S("beachwear", "Beachwear Intl.", "BWI", 23f, 0.03f, "Perakende", new Color(0.3f, 0.85f, 0.6f)),
                S("vega_holdings", "Vega Holdings", "VGA", 310f, 0.015f, "Holding", new Color(0.6f, 0.6f, 0.65f)),
            };
        }

        static StockDef S(string id, string name, string ticker, float basePrice, float vol, string sector, Color color)
        {
            return new StockDef { id = id, name = name, ticker = ticker, basePrice = basePrice, volatility = vol, sector = sector, color = color };
        }

        static void BuildShops()
        {
            ShopNames = new Dictionary<ShopKind, string>
            {
                { ShopKind.Market, "Market" }, { ShopKind.Gunshop, "Silah Dükkânı" }, { ShopKind.Restaurant, "Restoran" },
                { ShopKind.Pharmacy, "Eczane" }, { ShopKind.Clothing, "Giyim" }, { ShopKind.Mechanic, "Oto Tamir" },
                { ShopKind.Bar, "Meyve Barı" }, { ShopKind.Cafe, "Kafe" }, { ShopKind.Airport, "Havalimanı" },
                { ShopKind.Hospital, "Hastane" }, { ShopKind.School, "Okul" }, { ShopKind.Bank, "Banka" },
                { ShopKind.Gym, "Spor Salonu" }, { ShopKind.Salon, "Kuaför" }, { ShopKind.Gas, "Benzinlik" },
                { ShopKind.Library, "Kütüphane" }, { ShopKind.Cinema, "Sinema" }, { ShopKind.Museum, "Müze" },
                { ShopKind.Hotel, "Otel" }, { ShopKind.Marina, "Marina" }, { ShopKind.RealEstate, "Emlak" },
                { ShopKind.Tech, "Teknoloji" }, { ShopKind.Music, "Müzik" }, { ShopKind.Casino, "Dans Kulübü" }, { ShopKind.Greengrocer, "Manav" },
                { ShopKind.Jeweler, "Kuyumcu" }, { ShopKind.Police, "Karakol" }, { ShopKind.Office, "Ofis Kulesi" }, { ShopKind.Apartment, "Apartman" },
                { ShopKind.Arcade, "Atari Salonu" }, { ShopKind.Bowling, "Bowling" }, { ShopKind.Tattoo, "Dövme Salonu" }, { ShopKind.Burger, "Burgerci" },
                { ShopKind.Pizza, "Pizzacı" }, { ShopKind.CarDealer, "Oto Galeri" },
                { ShopKind.Bakkal, "Bakkal" }, { ShopKind.Butcher, "Kasap" }, { ShopKind.Bakery, "Fırın" }, { ShopKind.Florist, "Çiçekçi" }
            };
            ShopColors = new Dictionary<ShopKind, Color>
            {
                { ShopKind.Market, new Color(0.2f, 0.8f, 0.45f) }, { ShopKind.Gunshop, new Color(0.95f, 0.2f, 0.2f) },
                { ShopKind.Restaurant, new Color(1f, 0.6f, 0.18f) }, { ShopKind.Pharmacy, new Color(0.2f, 0.7f, 0.95f) },
                { ShopKind.Clothing, new Color(0.7f, 0.3f, 0.95f) }, { ShopKind.Mechanic, new Color(0.55f, 0.6f, 0.65f) },
                { ShopKind.Bar, new Color(1f, 0.25f, 0.35f) }, { ShopKind.Cafe, new Color(0.9f, 0.55f, 0.25f) },
                { ShopKind.Airport, new Color(0.3f, 0.4f, 0.6f) }, { ShopKind.Hospital, new Color(0.9f, 0.92f, 0.95f) },
                { ShopKind.School, new Color(1f, 0.72f, 0.2f) }, { ShopKind.Bank, new Color(0.15f, 0.8f, 0.7f) },
                { ShopKind.Gym, new Color(0.3f, 0.9f, 0.5f) }, { ShopKind.Salon, new Color(1f, 0.35f, 0.75f) },
                { ShopKind.Gas, new Color(1f, 0.6f, 0.1f) }, { ShopKind.Library, new Color(0.6f, 0.45f, 0.3f) },
                { ShopKind.Cinema, new Color(0.5f, 0.55f, 0.7f) }, { ShopKind.Museum, new Color(0.3f, 0.8f, 0.75f) },
                { ShopKind.Hotel, new Color(0.4f, 0.5f, 1f) }, { ShopKind.Marina, new Color(0.15f, 0.65f, 0.9f) },
                { ShopKind.RealEstate, new Color(0.55f, 0.85f, 0.35f) }, { ShopKind.Tech, new Color(0.1f, 0.85f, 0.9f) },
                { ShopKind.Music, new Color(1f, 0.4f, 0.15f) }, { ShopKind.Casino, new Color(1f, 0.78f, 0.15f) }, { ShopKind.Greengrocer, new Color(0.45f, 0.9f, 0.25f) },
                { ShopKind.Jeweler, new Color(1f, 0.85f, 0.35f) }, { ShopKind.Police, new Color(0.25f, 0.45f, 1f) }, { ShopKind.Office, new Color(0.5f, 0.75f, 1f) },
                { ShopKind.Apartment, new Color(0.85f, 0.75f, 0.55f) }, { ShopKind.Arcade, new Color(1f, 0.3f, 0.9f) }, { ShopKind.Bowling, new Color(0.5f, 0.8f, 1f) },
                { ShopKind.Tattoo, new Color(1f, 0.3f, 0.35f) }, { ShopKind.Burger, new Color(1f, 0.75f, 0.2f) }, { ShopKind.Pizza, new Color(1f, 0.4f, 0.25f) },
                { ShopKind.CarDealer, new Color(1f, 0.25f, 0.3f) },
                { ShopKind.Bakkal, new Color(0.9f, 0.35f, 0.22f) }, { ShopKind.Butcher, new Color(0.8f, 0.18f, 0.2f) }, { ShopKind.Bakery, new Color(0.9f, 0.65f, 0.28f) }, { ShopKind.Florist, new Color(0.95f, 0.45f, 0.7f) }
            };
        }

        static void BuildMissions()
        {
            Missions = new List<MissionDef>();
            const string P = "{AD}";

            // ================= BÖLÜM 1 · EVE DÖNÜŞ =================
            var m1 = M("m01_arrival", 1, "Gece Otobüsü", "Dört yıl sonra Los Angeles", 500, 100, V(30, 11));
            m1.description = "Dört yıl sonra cezaevinden çıktın ve tek bilet aldın: Los Angeles. Seni bekleyen tek kişi Mira.";
            m1.objectives.Add(O(ObjectiveType.Goto, "Ramos Market'e git, Mira orada", V(90, 11), 4.5f));
            m1.objectives.Add(O(ObjectiveType.Interact, "Mira ile konuş", V(90, 11), 4f));
            m1.objectives.Add(O(ObjectiveType.Goto, "Silah dükkânına uğra", V(-30, 11), 4.5f));
            m1.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 4.5f));
            m1.intro.Add(new DialogueLine("ŞOFÖR", "Son durak, Los Angeles. Güneş, kum, borç. Hepsi bir arada."));
            m1.intro.Add(new DialogueLine(P, "Dört yıl... Şehir hâlâ aynı kokuyor. Benzin ve hindistan cevizi."));
            m1.intro.Add(new DialogueLine("MİRA", "Hâlâ o ucuz ceketi giyiyorsun. Gel buraya, " + P + "."));
            m1.intro.Add(new DialogueLine(P, "Mira. Gelmeyeceğini sanmıştım."));
            m1.intro.Add(new DialogueLine("MİRA", "Ben hep gelirim. Sorun şu: bu şehirde kimse bedavaya gelmez. Konuşacağımız çok şey var."));
            m1.outro.Add(new DialogueLine("MİRA", "Motelde bir oda tuttum. Yarın Teo'nun marketinde iş var. Temiz iş. Bir süre temiz kalalım, tamam mı?"));
            m1.outro.Add(new DialogueLine(P, "Bir süre."));
            Missions.Add(m1);

            var m2 = M("m02_first_shift", 1, "Temiz Sayfa", "Tezgâhın arkasında dürüst bir gün", 850, 180, V(90, 11));
            m2.description = "Teo Ramos'un marketinde ilk vardiyan. Yaşlı adam fazla soru soruyor. Ve fazla şey biliyor.";
            m2.unlockCareer = "cashier";
            m2.objectives.Add(O(ObjectiveType.Interact, "Teo Ramos ile konuş", V(90, 11), 4f));
            m2.objectives.Add(O(ObjectiveType.CareerShift, "Kasiyerlik vardiyasını tamamla (5 müşteri)", V(90, 11), 4.5f, 5));
            m2.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 4.5f));
            m2.intro.Add(new DialogueLine("TEO", "Demek Mira'nın meşhur " + P + "'i sensin. Ellerin kasiyer eli değil evlat."));
            m2.intro.Add(new DialogueLine(P, "Ellerim ne yaparsa onu yapar. Bugün para üstü verecekler."));
            m2.intro.Add(new DialogueLine("TEO", "Güzel cevap. Kasaya geç. Ve ben bakmıyorken çekmeceyi sayma, ben her zaman bakarım."));
            m2.outro.Add(new DialogueLine("TEO", "Kuruşu kuruşuna. Otuz yıl önce senin gibi birini tanırdım... Neyse. Yarın yine gel."));
            m2.outro.Add(new DialogueLine("MİRA", "Gördün mü? Sıradan bir hayat. Belki bize de olur."));
            Missions.Add(m2);

            var m3 = M("m03_courier", 1, "Küçük Bir İş", "Mira'nın borcu, senin motorun", 1500, 240, V(90, 11));
            m3.description = "Mira'nın Vega'nın adamlarına borcu var. Bir paket marinaya gidecek ve borç silinecek. Kolay iş. Öyle söylediler.";
            m3.objectives.Add(O(ObjectiveType.Goto, "Paketi marketin arkasından al", V(90, 11), 4.5f));
            m3.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Motora bin", V(90, 11), 40f, 1) { vehicle = "sportbike" });
            m3.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Paketi marina deposuna yetiştir (süre var!)", V(270, 11), 6f) { timeLimit = 140f });
            m3.objectives.Add(O(ObjectiveType.Interact, "Paketi teslim et", V(270, 11), 4f));
            m3.objectives.Add(new ObjectiveDef(ObjectiveType.Evade, "Pusu! Peşindekilerden kurtul", V(270, 11), 0f, 2) { vehicle = "sedan" });
            m3.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 4.5f));
            m3.intro.Add(new DialogueLine("MİRA", "Sana söylemediğim bir şey var. Vega'nın yeğeni Rico'ya borcum var. Kulübün borcu, benim değil ama artık benim."));
            m3.intro.Add(new DialogueLine(P, "Ne kadar?"));
            m3.intro.Add(new DialogueLine("MİRA", "Bir paket kadar. Marinaya götürürsek sıfırlanıyor. Lütfen, sadece bir kez."));
            m3.intro.Add(new DialogueLine(P, "Temiz kalacaktık hani."));
            m3.intro.Add(new DialogueLine("MİRA", "Temiz kalmak da para ister, " + P + "."));
            m3.outro.Add(new DialogueLine("RICO", "Paketi getirdin ama arkanda kuyruk vardı. Bu sefer affediyorum. Bir dahaki sefere faiz işler."));
            m3.outro.Add(new DialogueLine(P, "Bir dahaki sefer olmayacak."));
            m3.outro.Add(new DialogueLine("RICO", "Bu şehirde herkes öyle der. Sonra hepsi geri gelir."));
            Missions.Add(m3);

            var m4 = M("m04_neon_nights", 1, "Neon ve Kurşun", "Sunset Club'da bir gece", 2600, 400, V(30, 71));
            m4.description = "Rico faizi istedi: kulübün önündeki L.A. GT. Mira içeride bekliyor ve içeride biri seni tanıyor.";
            m4.objectives.Add(O(ObjectiveType.Goto, "Sunset Club'a git", V(30, 71), 4.5f));
            m4.objectives.Add(O(ObjectiveType.Interact, "Barda Mira'yı bul", V(30, 71), 3.5f));
            m4.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Kulüp önündeki L.A. GT'yi al", V(30, 66), 5f, 1) { vehicle = "sport" });
            m4.objectives.Add(O(ObjectiveType.Goto, "Arabayı garaja bırak", V(-90, 11), 5f));
            m4.intro.Add(new DialogueLine("MİRA", "Bara yaslan, gülümse, kimseye bakma. Arabanın sahibi Vega'nın muhasebecisi."));
            m4.intro.Add(new DialogueLine("NİA", "Pardon, ateşin var mı? Yok mu? O zaman sana bedava bir bilgi: o arabanın alarmı ben istemedikçe çalmaz."));
            m4.intro.Add(new DialogueLine(P, "Sen de kimsin?"));
            m4.intro.Add(new DialogueLine("NİA", "Nia. Kameralar, kilitler, banka hesapları. Mira'nın tek akıllı arkadaşı."));
            m4.outro.Add(new DialogueLine("NİA", "Temiz. Ama dikkat et: Vega'nın arabalarını çalan herkes bir listeye girer. Ben o listeyi okuyabiliyorum."));
            m4.outro.Add(new DialogueLine("MİRA", "Hey. Bu geceyi hatırla. Yirmi yaşındaymışız gibi hissettim."));
            Missions.Add(m4);

            var m5 = M("m05_garage_heist", 1, "Yanlış Gece", "Üç araba, tek kaçış", 5200, 700, V(-90, 11));
            m5.description = "Rico son bir iş istiyor: Vega'nın VIP garajından üç araba. Sonra borç kapanacak. Ama bu gece başka biri de izliyor.";
            m5.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Garajdaki arabaları al", V(-90, 11), 6f, 3) { vehicle = "super" });
            m5.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Alarm çaldı! Arabayı limana götür", V(330, -289), 6f) { wanted = 2 });
            m5.objectives.Add(new ObjectiveDef(ObjectiveType.EscapeWanted, "Polis limanı sardı! Kurtul", V(330, -289), 0f, 0) { wanted = 3 });
            m5.objectives.Add(O(ObjectiveType.Goto, "Motel'e saklan", V(30, 11), 5f));
            m5.intro.Add(new DialogueLine("RICO", "Üç araba, liman, sonra özgürsün. Mira da özgür. Herkes mutlu."));
            m5.intro.Add(new DialogueLine("MİRA", "Ben de geliyorum. Hayır deme. Seni bir daha dört yıl beklemeyeceğim."));
            m5.intro.Add(new DialogueLine(P, "O zaman sıkı tutun."));
            m5.outro.Add(new DialogueLine("???", "Güzel sürüş. Gerçekten. Kameralara el sallamanız da hoştu."));
            m5.outro.Add(new DialogueLine("SALGADO", "Komiser Salgado, liman polisi. Elimde ikinizin de yirmi yıllık hapsi var. Ya da bir teklifim."));
            m5.outro.Add(new DialogueLine(P, "Ne istiyorsun?"));
            m5.outro.Add(new DialogueLine("SALGADO", "Vega'yı. Parça parça. Ve siz o parçaları bana getireceksiniz."));
            Missions.Add(m5);

            // ================= BÖLÜM 2 · EKİP =================
            var m6 = M("m06_getaway", 2, "Komiserin Defteri", "Salgado'nun ilk siparişi", 6500, 900, V(-90, 11));
            m6.description = "Salgado, Vega'nın muhasebecisinin defterlerini istiyor. Adam limuzinle şehri terk ediyor.";
            m6.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Garajdaki spor arabaya bin", V(-90, 11), 40f, 1) { vehicle = "sport" });
            m6.objectives.Add(new ObjectiveDef(ObjectiveType.Destroy, "Kaçan limuzini durdur (çarp ya da ateş et)", V(-90, 101), 0f, 1) { vehicle = "luxury", timeLimit = 210f });
            m6.objectives.Add(O(ObjectiveType.Goto, "Garaja dön", V(-90, 11), 6f));
            m6.intro.Add(new DialogueLine("SALGADO", "Muhasebeci bu gece kaçıyor. Defterler bagajda. Getirin, yoksa liman kayıtları savcıya gider."));
            m6.intro.Add(new DialogueLine("MİRA", "Polis için çalışmak. Annem duysa mezarında döner."));
            m6.intro.Add(new DialogueLine(P, "Polis için değil. Kendimiz için. Sadece biraz yol arkadaşlığı."));
            m6.outro.Add(new DialogueLine("NİA", "Defterlerin fotoğrafını çektim, Salgado'ya vermeden önce. Bunlarda sadece Vega'nın değil... Salgado'nun da adı var."));
            m6.outro.Add(new DialogueLine(P, "Kopyası sende kalsın. Bir gün lazım olacak."));
            Missions.Add(m6);

            var m7 = M("m07_old_master", 2, "Teo'nun Sırrı", "Otuz yıl önceki en büyük soygun", 3000, 800, V(90, 11));
            m7.description = "Teo Ramos seni arka odaya çağırıyor. Duvarda eski bir gazete: 'L.A. Bank soygunu çözülemedi.'";
            m7.objectives.Add(O(ObjectiveType.Goto, "Ramos Market'e git", V(90, 11), 4.5f));
            m7.objectives.Add(O(ObjectiveType.Interact, "Teo ile arka odada konuş", V(90, 11), 4f));
            m7.objectives.Add(O(ObjectiveType.Goto, "Nia'yı almak için Sunset Club'a git", V(30, 71), 5f));
            m7.objectives.Add(O(ObjectiveType.Interact, "Nia'yı ekibe kat", V(30, 71), 3.5f));
            m7.objectives.Add(O(ObjectiveType.Goto, "Ekiple markete dön", V(90, 11), 4.5f));
            m7.intro.Add(new DialogueLine("TEO", "Seksen dokuzda bu şehrin en büyük bankası soyuldu. Kimse yakalanmadı. Çünkü planı ben yaptım."));
            m7.intro.Add(new DialogueLine(P, "Sen bir market işletiyorsun."));
            m7.intro.Add(new DialogueLine("TEO", "Emekli bir adam ne yapar? Domates satar. Ama Salgado'nun sizi sıktığını biliyorum. Ondan kurtulmanın tek yolu var: herkesten zengin olmak."));
            m7.intro.Add(new DialogueLine("TEO", "Bir ekip lazım. Bir şoför, bir silah, bir beyin. Şoför Mira. Silah sensin. Beyni getir."));
            m7.outro.Add(new DialogueLine("NİA", "Yani... gerçek bir soygun ekibi? Kod adlarımız olacak mı?"));
            m7.outro.Add(new DialogueLine("TEO", "Kod adı yok. Plan var. Sabır var. Ve bir kural: kimse kahraman olmaya çalışmaz."));
            Missions.Add(m7);

            var m8 = M("m08_red_dogs", 2, "Hazırlık: Kızıl Köpekler", "Ekibe silah lazım", 12000, 1500, V(30, 11));
            m8.description = "Teo'nun planı için ağır silah gerekiyor. Batıdaki Kızıl Köpekler kampı Vega'nın cephaneliği.";
            m8.rewardWeapon = "ak47";
            m8.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Ekibin SUV'una bin", V(30, 11), 40f, 1) { vehicle = "suv" });
            m8.objectives.Add(O(ObjectiveType.Goto, "Batıdaki Kızıl Köpekler kampına git", V(-805, 0), 28f));
            m8.objectives.Add(new ObjectiveDef(ObjectiveType.Kill, "Kampın korumalarını etkisiz hale getir", V(-860, 0), 0f, 8) { targetId = "gangbase" });
            m8.objectives.Add(O(ObjectiveType.Interact, "Cephaneliğin kasasını boşalt", V(-884, 22), 4.5f));
            m8.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 5f));
            m8.intro.Add(new DialogueLine("TEO", "Plan basit: içeri sessiz girersen sessiz çıkarsın. Gürültü yaparsan da çıkarsın, ama eksik çıkarsın."));
            m8.intro.Add(new DialogueLine("MİRA", "Ben arabada bekliyorum. Motor çalışır durumda. On dakika, " + P + ". On bir olursa giriyorum."));
            m8.outro.Add(new DialogueLine("NİA", "Kasada silahtan fazlası vardı: Vega'nın sevkiyat takvimi. Bir sonraki hedefimiz belli oldu."));
            Missions.Add(m8);

            var m9 = M("m09_jewel_job", 2, "Pırlanta İşi", "Ekibin ilk büyük vurgunu", 25000, 2000, V(30, -169));
            m9.description = "Vega'nın kara parasını aklayan kuyumcu banka bloğunda. Teo'nun planı: dört dakika, sıfır kahraman.";
            m9.objectives.Add(O(ObjectiveType.Goto, "Banka bloğundaki kuyumcuya git", V(30, -169), 5f));
            m9.objectives.Add(O(ObjectiveType.Interact, "Vitrinleri boşalt", V(30, -169), 4f));
            m9.objectives.Add(new ObjectiveDef(ObjectiveType.Kill, "Vega'nın korumaları geldi! Etkisiz hale getir", V(30, -160), 0f, 6));
            m9.objectives.Add(new ObjectiveDef(ObjectiveType.EscapeWanted, "Polisten kurtul", V(30, -160), 0f, 0) { wanted = 3 });
            m9.objectives.Add(O(ObjectiveType.Goto, "Ganimeti garaja götür", V(-90, 11), 6f));
            m9.intro.Add(new DialogueLine("TEO", "Saat on ikide kameralar Nia'nın. On ikiyi dört geçe artık sizin değil. Dört dakika."));
            m9.intro.Add(new DialogueLine("NİA", "Kameralar döngüde. Vitrin kilitleri açık. Şu an dünyanın en pahalı hırdavatçısındasınız."));
            m9.intro.Add(new DialogueLine(P, "Mira, motor?"));
            m9.intro.Add(new DialogueLine("MİRA", "Motor çalışıyor, radyo açık, kalbim yerinden çıkacak. Hadi."));
            m9.outro.Add(new DialogueLine("TEO", "Otuz yıl sonra ilk kez yine uyuyamayacağım. Güzel bir his."));
            m9.outro.Add(new DialogueLine("MİRA", "Bunu kimse bizden alamaz. Değil mi?"));
            m9.outro.Add(new DialogueLine(P, "Kimse."));
            Missions.Add(m9);

            var m10 = M("m10_rival_gang", 2, "Liman Savaşı", "Vega cevap veriyor", 8500, 1200, V(330, -289));
            m10.description = "Vega kuyumcuyu kimin soyduğunu öğrendi. Adamları limandaki depoyu basıyor; ekibin her şeyi o depoda.";
            m10.objectives.Add(O(ObjectiveType.Goto, "Limandaki depoya git", V(330, -270), 7f));
            m10.objectives.Add(O(ObjectiveType.Kill, "Vega'nın askerlerini etkisiz hale getir", V(330, -270), 0f, 6));
            m10.objectives.Add(O(ObjectiveType.Goto, "Depoyu geri al", V(330, -270), 5f));
            m10.intro.Add(new DialogueLine("NİA", "Depo kameralarında altı silahlı adam var. Biri Rico."));
            m10.intro.Add(new DialogueLine("RICO", "Hey " + P + "! Amcam selam söyledi. Pırlantaları geri istiyor. Bir de seni. Parça parça."));
            m10.intro.Add(new DialogueLine(P, "Gel de al o zaman."));
            m10.outro.Add(new DialogueLine("RICO", "Bu daha bitmedi! Amcam seni bu şehirden silecek!"));
            m10.outro.Add(new DialogueLine("TEO", "Rico'yu bıraktın. İyi. Ölü bir yeğen savaş demek. Kaçan bir yeğen ise korku."));
            Missions.Add(m10);

            var m11 = M("m11_empire", 2, "Kara Para, Beyaz Kulüp", "Parayı temize çıkar", 0, 900, V(30, -169));
            m11.description = "Pırlanta parasını harcayamazsın. Teo'nun önerisi: Sunset Club'ı satın al ve parayı kulüpten geçir.";
            m11.objectives.Add(O(ObjectiveType.Goto, "Bankaya git", V(30, -169), 4.5f));
            m11.objectives.Add(O(ObjectiveType.Interact, "Bankacıyla konuş", V(30, -169), 3.5f));
            m11.objectives.Add(new ObjectiveDef(ObjectiveType.PhoneApp, "Bankadan kredi al (Telefon > Banka)", V(30, -169), 0f) { appId = "bank" });
            m11.objectives.Add(O(ObjectiveType.BuyProperty, "Sunset Club'ı satın al (Telefon > Emlak)", V(30, 71), 6f));
            m11.objectives.Add(O(ObjectiveType.Goto, "Kulübünün önüne git", V(30, 71), 5f));
            m11.intro.Add(new DialogueLine("BANKACI", "Kredi notunuz... ilginç. Sıfırın altında bir sayı görmemiştim. Ama kefiliniz Bay Ramos. Eski bir müşterimiz."));
            m11.intro.Add(new DialogueLine(P, "Ne kadar alabilirim?"));
            m11.intro.Add(new DialogueLine("BANKACI", "Elli bin. Los Angeles'ta her şeyin bir faizi var, " + P + " Bey."));
            m11.outro.Add(new DialogueLine("MİRA", "Yıllarca bu barda bardak sildim. Şimdi bar benim. Yani... bizim."));
            m11.outro.Add(new DialogueLine(P, "Bardakları yine sen silersin ama."));
            m11.outro.Add(new DialogueLine("MİRA", "Rüyanda!"));
            Missions.Add(m11);

            var m12 = M("m12_stock_market", 2, "Borsa Oyunu", "Vega'yı cüzdanından vur", 0, 950, V(30, 11));
            m12.description = "Nia, Vega Holdings'in yarın çökeceğini biliyor, çünkü çökertecek olan kendisi. Önce al, sonra izle.";
            m12.objectives.Add(new ObjectiveDef(ObjectiveType.PhoneApp, "Telefondan borsa uygulamasını aç", V(30, 11), 0f) { appId = "stocks" });
            m12.objectives.Add(O(ObjectiveType.BuyStock, "Vega Holdings'ten 10 hisse al", V(30, 11), 0f, 10));
            m12.objectives.Add(O(ObjectiveType.WaitProfit, "$100 kâr elde et", V(30, 11), 0f, 100));
            m12.intro.Add(new DialogueLine("NİA", "Vega Holdings bugün düşecek, sonra benim yaydığım bir haberle uçacak. Al, bekle, sat."));
            m12.intro.Add(new DialogueLine(P, "Bu yasal mı?"));
            m12.intro.Add(new DialogueLine("NİA", "Biz pırlanta çaldık, " + P + ". Bunun yanında bu maydanoz kalır."));
            m12.outro.Add(new DialogueLine("NİA", "Kâr cebinde. Ama bir şey daha gördüm: Salgado'nun hesabına her ay Vega Holdings'ten para yatıyor."));
            m12.outro.Add(new DialogueLine(P, "Yani komiserimiz iki tarafa da oynuyor."));
            Missions.Add(m12);

            // ================= BÖLÜM 3 · BÜYÜK VURGUN =================
            var m13 = M("m13_betrayal", 3, "İhanet", "Açılış gecesi", 20000, 2200, V(30, 71));
            m13.description = "Sunset Club'ın açılış gecesi. Salgado davetsiz geliyor. Yanında Vega'nın adamları var.";
            m13.objectives.Add(O(ObjectiveType.Goto, "Sunset Club'a git", V(30, 71), 4.5f));
            m13.objectives.Add(O(ObjectiveType.Interact, "Salgado ile konuş", V(30, 71), 3.5f));
            m13.objectives.Add(O(ObjectiveType.Kill, "Pusu kuranları etkisiz hale getir", V(30, 90), 0f, 8));
            m13.objectives.Add(new ObjectiveDef(ObjectiveType.EscapeWanted, "Polisten kurtul", V(30, 90), 0f, 0) { wanted = 3 });
            m13.objectives.Add(O(ObjectiveType.Goto, "Teo'nun marketine kaç", V(90, 11), 4.5f));
            m13.intro.Add(new DialogueLine("SALGADO", "Güzel kulüp. Benim emeklilik planıma çok yakışacak."));
            m13.intro.Add(new DialogueLine(P, "Bize Vega'yı istediğini söylemiştin."));
            m13.intro.Add(new DialogueLine("SALGADO", "Vega'yı değil, Vega'nın yerini istedim. Bunun için de sizin hikâyeniz burada bitmeli."));
            m13.intro.Add(new DialogueLine("MİRA", P + "... arkanda!"));
            m13.outro.Add(new DialogueLine("TEO", "Mira yaralı ama yaşıyor. Nia onu benim eski evime götürdü. Salgado ile Vega şimdi aynı masada."));
            m13.outro.Add(new DialogueLine(P, "O zaman masayı devireceğiz."));
            m13.outro.Add(new DialogueLine("TEO", "Hayır evlat. Masayı soyacağız. Otuz yıldır beklediğim iş bu."));
            Missions.Add(m13);

            var m14 = M("m14_blood_beach", 3, "Kanlı Sahil", "Villa Vega'ya baskın", 30000, 3200, V(270, 11));
            m14.description = "Vega'nın villası Catalina Island'da. Salgado'nun ona sattığı defter kopyası villadaki kasada.";
            m14.objectives.Add(O(ObjectiveType.Goto, "Catalina Island'a git", V(700, 300), 7f));
            m14.objectives.Add(O(ObjectiveType.Kill, "Villanın korumalarını etkisiz hale getir", V(700, 320), 0f, 10));
            m14.objectives.Add(O(ObjectiveType.Interact, "Vega ile yüzleş", V(700, 320), 5f));
            m14.intro.Add(new DialogueLine("NİA", "Köprüyü geçince sinyal kesilecek. Benden sonrası sende."));
            m14.intro.Add(new DialogueLine("MİRA", "Ben de geliyorum. Bandaj tutuyor. Tartışma, " + P + ". Dört yıl yetti."));
            m14.outro.Add(new DialogueLine("VEGA", "Bir kasiyer ve bir barmen. Bütün imparatorluğumu bir kasiyerle bir barmen mi yıktı?"));
            m14.outro.Add(new DialogueLine(P, "Bir de domates satan bir adam."));
            m14.outro.Add(new DialogueLine("VEGA", "Teo Ramos mu? Seksen dokuz... Demek oymuş. Salgado yatımda, paramla birlikte. Gidin, birbirinizi yiyin."));
            Missions.Add(m14);

            var m15 = M("m15_last_wave", 3, "Son Dalga", "Los Angeles'ta gün batımı", 120000, 5000, V(700, 300));
            m15.description = "Salgado, Vega'nın yatıyla bütün parayı alıp kaçıyor. Bu ekibin son işi.";
            m15.finale = true;
            m15.rewardWeapon = "super";
            m15.objectives.Add(O(ObjectiveType.Goto, "İskeledeki yata git", V(790, 320), 7f));
            m15.objectives.Add(O(ObjectiveType.Kill, "Salgado'nun adamlarını etkisiz hale getir", V(790, 320), 0f, 6));
            m15.objectives.Add(O(ObjectiveType.Interact, "Salgado ile son kez yüzleş", V(790, 320), 5f));
            m15.objectives.Add(O(ObjectiveType.Goto, "İskeleden ayrıl", V(700, 300), 6f));
            m15.intro.Add(new DialogueLine("TEO", "Yat kalkmadan kasa güvertede. Nia kilidi açar, Mira yatı çalar, sen de herkesi hayatta tutarsın."));
            m15.intro.Add(new DialogueLine(P, "Bir zamanlar sadece temiz bir sayfa istiyordum."));
            m15.intro.Add(new DialogueLine("MİRA", "Sayfa temiz olmaz, " + P + ". Ama hikâye güzel olabilir."));
            m15.outro.Add(new DialogueLine("SALGADO", "Beni öldürürsen bu şehir yine birini bulur. Hep biri olur."));
            m15.outro.Add(new DialogueLine(P, "Biliyorum. Bu sefer o biri biziz."));
            m15.outro.Add(new DialogueLine("NİA", "Para hesaplarda, defterler savcıda, Salgado da kelepçede. Bir de... yat artık bizim."));
            m15.outro.Add(new DialogueLine("TEO", "Otuz yıl sonra ikinci kusursuz iş. Bu sefer emekli olmayacağım."));
            m15.outro.Add(new DialogueLine("MİRA", "Gün batıyor. Hadi kaptan. Nereye?"));
            m15.outro.Add(new DialogueLine(P, "Nereye istersen. Bu şehir artık bizi bekleyebilir."));
            Missions.Add(m15);
            AddStoryExpansion();
            if (!StoryEnabled) Missions.Clear();   // 4.0: free-roam sandbox, the story is switched off (code kept)
        }

        /// <summary>Story text with the player's chosen name in place of {AD}.</summary>
        public static string Named(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf("{AD}") < 0) return s;
            string n = GameManager.I != null && !string.IsNullOrEmpty(GameManager.I.ProfileName) ? GameManager.I.ProfileName : "Leo";
            return s == "{AD}" ? n.ToUpperInvariant() : s.Replace("{AD}", n);
        }

        static MissionDef M(string id, int act, string title, string subtitle, int money, int xp, Vector3 start)
        {
            return new MissionDef
            {
                id = id, act = act, title = title, subtitle = subtitle, rewardMoney = money, rewardXp = xp, start = start
            };
        }

        static ObjectiveDef O(ObjectiveType type, string text, Vector3 target, float radius = 4f, int count = 1, string id = null)
        {
            return new ObjectiveDef(type, text, target, radius, count) { targetId = id };
        }

        public static int MissionIndex(string id)
        {
            for (int i = 0; i < Missions.Count; i++) if (Missions[i].id == id) return i;
            return -1;
        }
    }
}
