using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.9, the non-violent mode (MODLAR, or phone > Hileler > OYUNCU). Off by default. No punches, no weapons, no gun shop, no robberies, nobody is hurt.
    /// Being rude still works. Weapons that are owned stay in the save and are back when it is switched off.
    /// </summary>
    public static class Calm
    {
        static int on = -1; static float said = -99f;
        public static bool On { get { if (on < 0) on = Array.IndexOf(Environment.GetCommandLineArgs(), "-vcSakin") >= 0 ? 1 : PlayerPrefs.GetInt("vcSiddetsiz", 0); return on == 1; } }
        public static bool InStory { get { return StoryMode.Locked && GameManager.I != null && GameManager.I.Phase != GamePhase.Menu; } }
        /// <summary>Returns null, or why it cannot be switched on now.</summary>
        public static string Set(bool v)
        {
            if (v && InStory) return "Hikâyenin içindeyken açılamaz: hikâyede kavga ve soygun var.";
            on = v ? 1 : 0; PlayerPrefs.SetInt("vcSiddetsiz", on); PlayerPrefs.Save(); GameManager g = GameManager.I;
            if (v && g != null && g.Player != null && g.Phase != GamePhase.Menu) { if (g.Player.Combat != null) g.Player.Combat.Equip("fist"); if (g.Wanted > 1) g.SetWanted(1); if (g.Npcs != null) g.Npcs.ClearHostiles(); }
            return null;
        }
        /// <summary>Says once in a while why nothing happens.</summary>
        public static void Tell(string s) { if (Time.unscaledTime - said < 3f || GameManager.I == null) return; said = Time.unscaledTime; GameManager.I.Notify("Şiddetsiz mod: " + s, UITheme.Cyan); }
        /// <summary>Asked before a story is started.</summary>
        public static bool StoryBlocked()
        {
            if (!On) return false; OverlayDialog.Show("ŞİDDETSİZ MOD AÇIK", "Hikâyede kavga ve soygun olduğu için şiddetsiz modda oynanamaz.\nSerbest oyunda dilediğin gibi gezebilirsin.", null, null, new OverlayDialog.Choice("TAMAM", UITheme.Cyan, () => OverlayDialog.Close()), new OverlayDialog.Choice("MODU KAPAT", UITheme.Muted, () => { Set(false); OverlayDialog.Close(); })); return true;
        }
    }
}
