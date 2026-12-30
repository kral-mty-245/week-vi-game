using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: codes typed in the main menu, and the present of the day. The money goes into the save; without a save it waits for the next new game.</summary>
    public static class Promo
    {
        /// <summary>The tests keep their own.</summary>
        static string Key(string k) { return SaveSystem.Qa ? "qa_" + k : k; }
        static bool Used(string c) { return PlayerPrefs.GetInt(Key("vc_promo_" + c), 0) == 1; }

        /// <summary>True = accepted.</summary>
        public static bool Use(string typed, out string answer)
        {
            string c = (typed ?? "").Trim().ToUpper(System.Globalization.CultureInfo.InvariantCulture).Replace("İ", "I").Replace(" ", ""); if (c.Length == 0) { answer = "Önce kodu yaz."; return false; }
            if (c != "NOMI10") { answer = "Böyle bir kod yok. Harfleri kontrol et."; return false; } if (Used(c)) { answer = "Bu kodu daha önce kullandın."; return false; }
            bool now = Give(SaveSystem.StorySlot, 10000f); PlayerPrefs.SetInt(Key("vc_promo_" + c), 1); PlayerPrefs.Save(); answer = now ? "10.000 TL hikâye parana eklendi!" : "Kod tamam! Yeni hikâyeye başlayınca 10.000 TL cebinde olacak."; return true;
        }

        /// <summary>Into a save on the disk, or kept for the next new game of that kind.</summary>
        public static bool Give(int slot, float money)
        {
            GameSave s = SaveSystem.Exists(slot) ? SaveSystem.Peek(slot) : null; if (s != null) { s.money += money; int k = SaveSystem.Slot; SaveSystem.Slot = slot; bool ok = SaveSystem.Save(s); SaveSystem.Slot = k; if (ok) return true; }
            PlayerPrefs.SetFloat(Wait(slot), PlayerPrefs.GetFloat(Wait(slot), 0f) + money); PlayerPrefs.Save(); return false;
        }
        static string Wait(int slot) { return Key(slot == SaveSystem.StorySlot ? "vc_promo_bekleyen_h" : "vc_promo_bekleyen_s"); }
        /// <summary>A game started: what was waiting is paid.</summary>
        public static void PayWaiting()
        {
            GameManager g = GameManager.I; if (g == null || g.OnlineMode || SaveSystem.Slot < SaveSystem.StorySlot) return; string k = Wait(SaveSystem.Slot); float m = PlayerPrefs.GetFloat(k, 0f); if (m <= 0f) return; PlayerPrefs.DeleteKey(k); PlayerPrefs.Save(); g.AddMoney(m, true); g.Notify("Hediyen geldi: +" + UIFactory.Money(m), UITheme.Good);
        }

        // ------------------------------------------------------------------ the present of the day
        public static readonly int[] Gifts = { 500, 750, 1000, 1500, 2000, 3000, 5000 };
        static int Today { get { return (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays; } }
        /// <summary>How many days in a row were collected so far (0..7, starts again after seven).</summary>
        public static int Streak { get { int last = PlayerPrefs.GetInt(Key("vc_gunluk_gun"), -9), n = PlayerPrefs.GetInt(Key("vc_gunluk_seri"), 0); return last == Today || last == Today - 1 && n < Gifts.Length ? n : 0; } }
        public static bool Ready { get { return PlayerPrefs.GetInt(Key("vc_gunluk_gun"), -9) != Today; } }
        public static string Collect()
        {
            if (!Ready) return "Bugünkü hediyeni aldın. Yarın yine gel."; int n = Streak, m = Gifts[Mathf.Clamp(n, 0, Gifts.Length - 1)], slot = SaveSystem.HasSave ? SaveSystem.Latest() : SaveSystem.SandboxSlot; bool now = Give(slot, m);
            PlayerPrefs.SetInt(Key("vc_gunluk_seri"), n + 1); PlayerPrefs.SetInt(Key("vc_gunluk_gun"), Today); PlayerPrefs.Save(); return UIFactory.Money(m) + (now ? (slot == SaveSystem.StorySlot ? " hikâye parana eklendi." : " sandbox parana eklendi.") : " yeni oyununa eklenecek.");
        }
    }
}
