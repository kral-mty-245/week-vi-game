using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: how much of the whole game is done in a save: packages, simits, ramps, races, houses, shops, cars, level, story.</summary>
    public static class Progress
    {
        public class Part { public string name; public int have, all; public float weight; public float Done { get { return all <= 0 ? 0f : Mathf.Clamp01(have / (float)all); } } }

        static string Get(GameSave s, string k)
        {
            if (s == null) return SlotPrefs.GetString(k, "");
            int i = s.progressKeys != null ? s.progressKeys.IndexOf(k) : -1; return i >= 0 && s.progressValues != null && i < s.progressValues.Count ? s.progressValues[i] : "";
        }
        static int Num(GameSave s, string k) { int i; return int.TryParse(Get(s, k), NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : 0; }
        static int Count(string list) { int n = 0; foreach (string p in list.Split(',')) if (p.Trim().Length > 0) n++; return n; }

        /// <summary>null = the game that runs now.</summary>
        public static List<Part> Parts(GameSave s)
        {
            GameManager g = GameManager.I; List<Part> r = new List<Part>();
            int ramps = 0; for (int i = 0; i < 5; i++) ramps += Num(s, "vc_stunt_" + i);
            int races = Count(Get(s, "yaris")), houses = 0, homes = 0; List<string> own = s != null ? s.properties : g != null && g.Economy != null ? g.Economy.OwnedPropertyIds() : null;
            foreach (PropertyDef d in GameData.Properties) if (d.price > 0) { homes++; if (own != null && own.Contains(d.id)) houses++; }
            Add(r, "Gizli paket", Count(Get(s, "paket")), 40, 20f);
            Add(r, "Altın simit", Num(s, "life.simits"), 10, 10f);
            Add(r, "Atlama rampası", ramps, 5, 10f);
            Add(r, "Kazanılan yarış", races, StreetRaceSystem.I != null && StreetRaceSystem.I.Races.Count > 0 ? StreetRaceSystem.I.Races.Count : 6, 15f);
            Add(r, "Mülk", houses, homes, 15f);
            Add(r, "Dükkân", Count(Get(s, "vc_biz")), 5, 10f);
            Add(r, "Garajdaki araba", s != null ? s.cars != null ? s.cars.Count : 0 : Garage.Cars.Count, 6, 10f);
            Add(r, "Seviye", s != null ? s.level : g != null ? g.Level : 1, 20, 10f);
            bool story = s != null ? s.storyMode : StoryMode.On;
            if (story) Add(r, "Hikâye", s != null ? StoryMode.PercentOf(s) : StoryMode.PercentNow, 100, 100f);
            return r;
        }
        static void Add(List<Part> r, string n, int have, int all, float w) { r.Add(new Part { name = n, have = Mathf.Min(have, all), all = all, weight = w }); }

        public static int Percent(GameSave s)
        {
            float a = 0f, b = 0f; foreach (Part p in Parts(s)) { a += p.Done * p.weight; b += p.weight; }
            return b > 0f ? Mathf.FloorToInt(a / b * 100f + 0.001f) : 0;
        }
    }
}
