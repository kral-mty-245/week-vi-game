using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Shops the player bought. Each one pays a cut into the player's account every 5 minutes of play.</summary>
    public class Business : MonoBehaviour
    {
        static HashSet<string> owned; static int seen = -1;
        static Business I;
        float timer = 300f;

        static string Id(ShopInstance s) { return s.kind + "_" + s.seed; }

        static void Load()
        {
            if (owned != null && seen == SlotPrefs.Version) return;
            seen = SlotPrefs.Version;
            owned = new HashSet<string>();
            string raw = SlotPrefs.GetString("vc_biz", "");
            foreach (string k in raw.Split(',')) if (k.Length > 0) owned.Add(k);
        }

        static void Save() { SlotPrefs.SetString("vc_biz", string.Join(",", owned)); }

        public static int Count { get { Load(); return owned.Count; } }
        public static bool Owns(ShopInstance s) { Load(); return s != null && owned.Contains(Id(s)); }

        public static int Price(ShopInstance s)
        {
            int lvl = WalkIns.Security(s);
            int p = 30000 + lvl * 40000;
            if (s.kind == ShopKind.Bank) p = 450000;
            if (s.landmark) p = Mathf.RoundToInt(p * 1.5f);
            return p;
        }

        /// <summary>Pays back the price in about 4 hours of play.</summary>
        public static int Income(ShopInstance s) { return Mathf.RoundToInt(Price(s) / 48f / 10f) * 10; }

        public static void Buy(ShopInstance s) { Load(); owned.Add(Id(s)); SlotPrefs.SetInt("biz." + Id(s), Income(s)); Save(); Ensure(); }

        public static void Ensure() { if (I == null) I = new GameObject("Business").AddComponent<Business>(); }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Phase != GamePhase.Playing || g.OnlineMode) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 300f;
            Load();
            if (owned.Count == 0) return;
            int total = 0, n = 0;
            // 7.7: the shops earn in every city; what each one pays is remembered, because in NOMI City and Ortaköy Los Angeles is not loaded
            if (g.City != null) foreach (ShopInstance s in g.City.Shops) if (owned.Contains(Id(s))) SlotPrefs.SetInt("biz." + Id(s), Income(s));
            foreach (string k in owned) { total += SlotPrefs.GetInt("biz." + k, 1450); n++; }
            if (total <= 0) return;
            g.AddMoney(total, true);
            g.Notify("İŞLETME GELİRİ: +" + UIFactory.Money(total) + "  ·  " + n + " işletme", UITheme.Good);
        }
    }
}
