using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: four skills that grow by doing (0..100), kept with the save.</summary>
    public static class Skills
    {
        public static readonly string[] Names = { "Kondisyon", "Sürüş", "Nişancılık", "Güç" };
        public static float Level(int k) { return Mathf.Clamp(SlotPrefs.GetFloat("yetenek" + k), 0f, 100f); }
        public static void Add(int k, float xp)
        {
            float a = Level(k); if (a >= 100f || xp <= 0f) return; float b = Mathf.Min(100f, a + xp * Mathf.Lerp(1f, 0.25f, a / 100f)); SlotPrefs.SetFloat("yetenek" + k, b);
            if (Mathf.FloorToInt(b / 10f) > Mathf.FloorToInt(a / 10f) && GameManager.I != null) GameManager.I.Notify(Names[k] + " gelişti: %" + Mathf.FloorToInt(b), UITheme.Good);
        }
        public static float Steer { get { return 1f + Level(1) * 0.0012f; } }
        public static float Tire { get { return 1f - Level(0) * 0.005f; } }
        public static float Spread { get { return 1f - Level(2) * 0.004f; } }
        public static float Punch { get { return 1f + Level(3) * 0.008f; } }
        public static string Text()
        {
            string s = "<color=#FFFFFF>YETENEKLER</color>"; for (int i = 0; i < Names.Length; i++) { int n = Mathf.RoundToInt(Level(i) / 10f); s += "\n" + Names[i] + "   <color=#00E5FF>" + new string('■', n) + "</color><color=#3A4658>" + new string('■', 10 - n) + "</color>  %" + Mathf.FloorToInt(Level(i)); } return s;
        }
    }
}
