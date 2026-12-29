using UnityEngine;

namespace ViceCity
{
    /// <summary>7.10: points for good deeds (tips, repairs, feeding animals ...), kept in the save, with a small present every 25 points.</summary>
    public static class Kindness
    {
        public static int Points { get { return SlotPrefs.GetInt("iyilik"); } }
        static readonly string[] Names = { "Yeni Komşu", "Güler Yüzlü", "Yardımsever", "Mahallenin Gururu", "Şehrin Kahramanı", "İyilik Efsanesi" };
        public static string Rank { get { return Names[Mathf.Min(Names.Length - 1, Points / 25)]; } }
        public static void Add(int n, string why, bool quiet = false)
        {
            GameManager g = GameManager.I; if (g == null || g.OnlineMode) return; int a = Points, b = a + n; SlotPrefs.SetInt("iyilik", b); if (!quiet) g.Notify("İyilik +" + n + "  ·  " + why, UITheme.Good); if (b / 25 <= a / 25) return;
            g.AddMoney(300f, true); g.AddXp(60); g.Notify("İYİLİK SEVİYESİ: " + Rank + "  ·  +$300", UITheme.Amber); News.Now("Mahalleli onu konuşuyor: \"" + Rank + "\" unvanı bu hafta Nomi'nin!");
        }
    }
}
