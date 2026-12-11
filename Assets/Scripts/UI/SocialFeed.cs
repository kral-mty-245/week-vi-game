using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// "Vibe", the city's social feed on the phone: people post what they saw you do (chases, robberies, good deeds,
    /// arrests), mixed with everyday city chatter. Your follower count grows with how talked-about you are.
    /// </summary>
    public static class SocialFeed
    {
        public class Post { public string author, text, time; public int likes; public bool aboutYou; }

        public static readonly List<Post> Posts = new List<Post>();
        static float lastChatter = -999f;
        static readonly System.Random rng = new System.Random();

        static readonly string[] Users = { "@vicegunluk", "@palm_kizi", "@sahilci_mert", "@neonbeach", "@okyanus_haber", "@gece_kusu", "@taksici_rifat", "@little_havana", "@kahve_bagimlisi", "@surfcu_deniz" };
        static readonly string[] Chatter =
        {
            "Bugün sahil çok kalabalık, park yeri yok", "Ocean Avenue'da yeni burgerci açılmış, efsane!", "Bu kar Los Angeles'ta normal mi ya?",
            "Trafik yine kilit. Taksi 40 dakikadır gelmedi.", "Gün batımı manzarası bugün bambaşka", "Bowling'de rekor kırdım, kimse inanmıyor.",
            "Marinada biri yeni tekne almış, kıskandım.", "Kaldırımda kayan adamı izlerken çayımı döktüm", "Atari salonunda turnuva var, gelen?",
            "Polis yine her köşede, bir şey mi oldu?", "Kuaför bu sefer güzel kesti sonunda.", "Gece kulübünde müzik harikaydı",
        };

        public static int Followers
        {
            get
            {
                int n = PlayerPrefs.GetInt("vcVibeF" + CharacterSwitch.ActiveIndex, 120);
                return n;
            }
        }

        static void Grow(int n) { PlayerPrefs.SetInt("vcVibeF" + CharacterSwitch.ActiveIndex, Mathf.Max(0, Followers + n)); }

        public static void Add(string author, string text, bool aboutYou)
        {
            string clock = GameManager.I != null && GameManager.I.DayNight != null ? UIFactory.Clock(GameManager.I.DayNight.TimeOfDay) : "--:--";
            Posts.Insert(0, new Post { author = author, text = text, time = clock, likes = rng.Next(3, aboutYou ? 900 : 120), aboutYou = aboutYou });
            if (Posts.Count > 40) Posts.RemoveAt(Posts.Count - 1);
            if (aboutYou) Grow(rng.Next(15, 140));
        }

        /// <summary>Something the player did was seen: a witness posts about it.</summary>
        public static void AboutPlayer(string text)
        {
            Add(Users[rng.Next(Users.Length)], text.Replace("{N}", CharacterSwitch.ActiveName), true);
        }

        /// <summary>Called from the game loop: everyday posts now and then.</summary>
        public static void Tick()
        {
            if (Time.time - lastChatter < 50f) return;
            lastChatter = Time.time;
            if (Posts.Count == 0) for (int i = 0; i < 4; i++) Add(Users[rng.Next(Users.Length)], Chatter[rng.Next(Chatter.Length)], false);
            else Add(Users[rng.Next(Users.Length)], Chatter[rng.Next(Chatter.Length)], false);
        }
    }
}
