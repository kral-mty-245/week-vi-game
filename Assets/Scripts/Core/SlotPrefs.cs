using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: progress that belongs to one save slot (bought shops, golden simits, ramps, the other character's money ...).
    /// Used like PlayerPrefs, but it is written into the save file. PlayerPrefs is one place for all 40 slots,
    /// so everything kept there leaked from one game into the next.
    /// </summary>
    public static class SlotPrefs
    {
        static readonly Dictionary<string, string> all = new Dictionary<string, string>();

        /// <summary>Goes up when another game was loaded or a new one began: systems that keep a copy read it again.</summary>
        public static int Version { get; private set; }

        public static bool HasKey(string k) { return all.ContainsKey(k); }
        public static void DeleteKey(string k) { all.Remove(k); }
        public static string GetString(string k, string d = "") { string v; return all.TryGetValue(k, out v) ? v : d; }
        public static void SetString(string k, string v) { all[k] = v ?? ""; }
        public static int GetInt(string k, int d = 0) { string v; int i; return all.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : d; }
        public static void SetInt(string k, int v) { all[k] = v.ToString(CultureInfo.InvariantCulture); }
        public static float GetFloat(string k, float d = 0f) { string v; float f; return all.TryGetValue(k, out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : d; }
        public static void SetFloat(string k, float v) { all[k] = v.ToString("R", CultureInfo.InvariantCulture); }

        public static void Write(GameSave s)
        {
            s.progressKeys = new List<string>(all.Keys); s.progressValues = new List<string>(all.Values); s.progressOwn = true;
        }

        /// <summary>Before the world is built: null = a new game (or an online one), empty.</summary>
        public static void Begin(GameSave s)
        {
            all.Clear();
            if (s != null && s.progressOwn && s.progressKeys != null && s.progressValues != null)
                for (int i = 0; i < s.progressKeys.Count && i < s.progressValues.Count; i++) all[s.progressKeys[i]] = s.progressValues[i];
            else if (s != null) FromOldSave();
            Version++;
        }

        /// <summary>A save from before 7.7: what the shared place holds is taken over once, so nobody loses anything.</summary>
        static void FromOldSave()
        {
            Str("vc_biz"); Str("vcSwWantedT0"); Str("vcSwWantedT1");
            for (int i = 0; i < 2; i++) { Flt("vcSwMoney" + i); Int("vcSwWanted" + i); Flt("vcProf" + i); Int("vcArrests" + i); Int("vcProvoke" + i); Int("vcVibeF" + i); }
            Int("vcSwActive"); Flt("vcSwX"); Flt("vcSwY"); Flt("vcSwZ"); Flt("vcSwYaw");
            for (int i = 0; i < 10; i++) Int("life.simit." + i);
            Int("life.simits");
            for (int i = 0; i < 5; i++) Int("vc_stunt_" + i);
            Flt("nomikart_bakiye");
        }
        static void Str(string k) { if (PlayerPrefs.HasKey(k)) SetString(k, PlayerPrefs.GetString(k)); }
        static void Int(string k) { if (PlayerPrefs.HasKey(k)) SetInt(k, PlayerPrefs.GetInt(k)); }
        static void Flt(string k) { if (PlayerPrefs.HasKey(k)) SetFloat(k, PlayerPrefs.GetFloat(k)); }
    }
}
