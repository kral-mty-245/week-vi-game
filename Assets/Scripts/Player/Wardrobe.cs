using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: the clothes each of the two wears are part of the save.</summary>
    public static class Wardrobe
    {
        static string Key { get { return "kiyafet" + CharacterSwitch.ActiveIndex; } }

        public static void Keep(Color shirt, Color pants)
        {
            if (shirt.a > 0f) SlotPrefs.SetString(Key + ".ust", ColorUtility.ToHtmlStringRGB(shirt));
            if (pants.a > 0f) SlotPrefs.SetString(Key + ".alt", ColorUtility.ToHtmlStringRGB(pants));
        }

        static void Dress(CharacterRig r, int ch)
        {
            if (r == null) return; Color c;
            if (ColorUtility.TryParseHtmlString("#" + SlotPrefs.GetString("kiyafet" + ch + ".ust"), out c)) r.SetShirt(c);
            if (ColorUtility.TryParseHtmlString("#" + SlotPrefs.GetString("kiyafet" + ch + ".alt"), out c)) r.SetPants(c);
            Outfit.Item coat = r.human != null ? Outfit.Of(2, Outfit.Worn(ch, 2)) : null; if (coat != null) r.human.Tint("_Ust", coat.c);
        }

        /// <summary>Puts the saved clothes on both of them.</summary>
        public static void Wear()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || StoryMode.On || !CharacterSwitch.Bound) return;
            Outfit.Dress(g.Player.Avatar, Outfit.Saved(CharacterSwitch.ActiveIndex)); Outfit.Dress(CharacterSwitch.OtherRig, Outfit.Saved(1 - CharacterSwitch.ActiveIndex)); Dress(g.Player.Avatar, CharacterSwitch.ActiveIndex); Dress(CharacterSwitch.OtherRig, 1 - CharacterSwitch.ActiveIndex);
        }
    }
}
