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
        // 7.10: the parental lock: a code of four digits is asked before the mode can be switched off
        const string LockKey = "vcEbeveyn"; public static bool HasLock { get { return PlayerPrefs.GetString(LockKey, "") != ""; } }
        static string Hash(string s) { uint h = 2166136261u; foreach (char c in "WeeK" + s) { h ^= c; h *= 16777619u; } return h.ToString("X8"); }
        static bool Code(string s) { if (s.Length != 4) return false; foreach (char c in s) if (c < '0' || c > '9') return false; return true; }
        static void AskCode(string title, string text, Action<string> done) { OverlayDialog.Show(title, text, "4 rakam", "", new OverlayDialog.Choice("TAMAM", UITheme.Good, () => { string s = OverlayDialog.InputText; OverlayDialog.Close(); done(s); }), new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, () => OverlayDialog.Close())); }
        /// <summary>Switches the mode; done gets null or why it did not work. Asks for the code first when it is locked.</summary>
        public static void Toggle(Action<string> done)
        {
            if (!On || !HasLock) { done(Set(!On)); return; } AskCode("EBEVEYN KİLİDİ", "Şiddetsiz modu kapatmak için 4 rakamlı kodu yaz.", s => { if (Hash(s) != PlayerPrefs.GetString(LockKey, "")) { done("Kod yanlış, mod açık kaldı."); return; } done(Set(false)); });
        }
        public static void Lock(Action<string> done)
        {
            if (HasLock) { AskCode("KİLİDİ KALDIR", "Kilidi kaldırmak için kodu yaz.", s => { if (Hash(s) != PlayerPrefs.GetString(LockKey, "")) { done("Kod yanlış."); return; } PlayerPrefs.DeleteKey(LockKey); PlayerPrefs.Save(); done(null); }); return; }
            AskCode("EBEVEYN KİLİDİ KUR", "4 rakamlı bir kod seç. Kodu bilmeyen şiddetsiz modu kapatamaz. Kodu bir yere yaz, unutma!", s => { if (!Code(s)) { done("Kod tam 4 rakam olmalı."); return; } PlayerPrefs.SetString(LockKey, Hash(s)); PlayerPrefs.Save(); done(null); });
        }
        /// <summary>Says once in a while why nothing happens.</summary>
        public static void Tell(string s) { if (Time.unscaledTime - said < 3f || GameManager.I == null) return; said = Time.unscaledTime; GameManager.I.Notify("Şiddetsiz mod: " + s, UITheme.Cyan); }
        /// <summary>Asked before a story is started.</summary>
        public static bool StoryBlocked()
        {
            if (!On) return false; OverlayDialog.Show("ŞİDDETSİZ MOD AÇIK", "Hikâyede kavga ve soygun olduğu için şiddetsiz modda oynanamaz.\nSerbest oyunda dilediğin gibi gezebilirsin.", null, null, new OverlayDialog.Choice("TAMAM", UITheme.Cyan, () => OverlayDialog.Close()), new OverlayDialog.Choice("MODU KAPAT", UITheme.Muted, () => { OverlayDialog.Close(); Toggle(s => { if (s != null && GameManager.I != null) GameManager.I.Notify(s, UITheme.Bad); }); })); return true;
        }
    }
}
