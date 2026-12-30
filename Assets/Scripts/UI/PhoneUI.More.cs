using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.10: the phone pages for the crazy modes, the news and the notes.</summary>
    public partial class PhoneUI
    {
        void Mode(string name, bool on, Action act, bool close) { AddAction(name + "   " + (on ? "<color=#4EE38E>AÇIK</color>" : "<color=#8A97AB>KAPALI</color>"), () => { if (close) Close(); act(); if (!close) Rebuild(); }, on ? UITheme.Good : UITheme.Violet); }
        void BuildCrazy()
        {
            string no = FunModes.Closed; if (no != null && GameManager.I != null && (GameManager.I.OnlineMode || StoryMode.On)) { AddInfo("<color=#FFBB40>" + no + "</color>\nÇılgın modlar tek kişilik serbest oyunda açılır."); return; }
            AddInfo("<b><color=#FFFFFF>Şehri tersine çevir!</color></b>\nBirkaçını aynı anda açabilirsin."); Mode("AY YER ÇEKİMİ", FunModes.Moon, () => FunModes.SetMoon(!FunModes.Moon), true); Mode("DEV OL", FunModes.Giant, () => FunModes.SetSize(FunModes.Giant ? 1f : 9f), true); Mode("MİNİK OL", FunModes.Tiny, () => FunModes.SetSize(FunModes.Tiny ? 1f : 0.22f), true); Mode("AYNA ŞEHİR", FunModes.Mirror, () => FunModes.SetMirror(!FunModes.Mirror), true); Mode("ZİHİN OKUMA", FunModes.Minds, () => FunModes.SetMinds(!FunModes.Minds), true); Mode("BOYALI TOP", FunModes.Paint, () => FunModes.SetPaint(!FunModes.Paint), true);
            foreach (FunModes.Beast b0 in new[] { FunModes.Beast.Dog, FunModes.Beast.Cat, FunModes.Beast.Gull }) { FunModes.Beast b = b0; Mode(b == FunModes.Beast.Dog ? "KÖPEK OL" : b == FunModes.Beast.Cat ? "KEDİ OL" : "MARTI OL (uçar)", FunModes.Animal7 == b, () => FunModes.SetBeast(FunModes.Animal7 == b ? FunModes.Beast.None : b), true); }
            AddAction("HEPSİNİ KAPAT", () => { Close(); FunModes.AllOff(); }, UITheme.Bad);
        }
        void BuildNews()
        {
            AddInfo("<b><color=#FFFFFF>" + (NomiCity.On ? "NOMI HABER" : OrtakoyMap.GameMode ? "ORTAKÖY POSTASI" : "L.A. HABER") + "</color></b>\nŞehirde olan biten"); if (News.All.Count == 0) { AddInfo("Henüz haber yok. Biraz dolaş, sonra tekrar bak."); return; } for (int i = 0; i < News.All.Count; i++) { News.Item n = News.All[i]; AddInfo((n.hot ? "<color=#FF4A5C>SON DAKİKA</color>  " : "") + "<color=#54657A>" + (Time.unscaledTime - n.at < 60f ? "az önce" : Mathf.FloorToInt((Time.unscaledTime - n.at) / 60f) + " dk önce") + "</color>\n" + Fold(n.text)); }
        }
        /// <summary>Line breaks by hand: the row's height is counted from them.</summary>
        static string Fold(string s) { System.Text.StringBuilder b = new System.Text.StringBuilder(); int n = 0; foreach (string w in s.Split(' ')) { if (n + w.Length > 42) { b.Append('\n'); n = 0; } else if (n > 0) { b.Append(' '); n++; } b.Append(w); n += w.Length; } return b.ToString(); }
        static List<string> Notes { get { List<string> l = new List<string>(); foreach (string s in SlotPrefs.GetString("notlar").Split('\u0001')) if (s.Length > 0) l.Add(s); return l; } set { SlotPrefs.SetString("notlar", string.Join("\u0001", value.ToArray())); } }
        void BuildNotes()
        {
            List<string> l = Notes; AddAction("+ YENİ NOT", () => OverlayDialog.Show("YENİ NOT", "Aklında kalması gerekeni yaz. Notlar oyun kaydıyla saklanır.", "Not...", "", new OverlayDialog.Choice("KAYDET", UITheme.Good, () => { string s = OverlayDialog.InputText.Replace('<', '‹').Replace('>', '›').Replace('\u0001', ' '); OverlayDialog.Close(); if (s.Length > 160) s = s.Substring(0, 160); if (s.Length > 0) { List<string> n = Notes; n.Add(s); if (n.Count > 30) n.RemoveAt(0); Notes = n; } if (gameObject.activeSelf) Rebuild(); }), new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, () => OverlayDialog.Close())), UITheme.Good);
            if (l.Count == 0) AddInfo("Henüz not yok."); for (int i = l.Count - 1; i >= 0; i--) { int k = i; AddInfo("<color=#FFFFFF>" + Fold(l[i]) + "</color>"); AddAction("SİL", () => { List<string> n = Notes; if (k < n.Count) n.RemoveAt(k); Notes = n; Rebuild(); }, UITheme.Muted); }
        }
        static string Weather(WeatherType w) { switch (w) { case WeatherType.Clear: return "Açık"; case WeatherType.Cloudy: return "Bulutlu"; case WeatherType.Rain: return "Yağmurlu"; case WeatherType.Storm: return "Fırtına"; case WeatherType.Fog: return "Sisli"; case WeatherType.Snow: return "Karlı"; case WeatherType.Blizzard: return "Tipi"; case WeatherType.Lodos: return "Lodos"; case WeatherType.Hail: return "Dolu"; case WeatherType.Dust: return "Toz bulutu"; case WeatherType.Tornado: return "Hortum uyarısı"; case WeatherType.Flood: return "Sel uyarısı"; case WeatherType.Meteor: return "Göktaşı uyarısı"; default: return "Deprem riski"; } }
        /// <summary>The next hours in NOMI City. Like a real forecast it is wrong now and then (about one in six).</summary>
        void Forecast(WeatherSystem w)
        {
            if (!NomiCity.On) return; string s = "<b><color=#FFFFFF>TAHMİN</color></b>"; for (int k = 1; k <= 5; k++) { float sec; WeatherType t = w.NomiAhead(k, out sec); s += "\n" + Mathf.Max(1, Mathf.RoundToInt(sec / 60f)) + " dk sonra:  <color=#7FD4FF>" + Weather(t) + "</color>"; } AddInfo(s + "\n<color=#54657A>Tahmin her zaman tutmaz.</color>");
        }
        bool talks;
        void BuildWho()
        {
            AddAction(talks ? "KİM KİMDİR" : "KONUŞMA GEÇMİŞİ", () => { talks = !talks; Rebuild(); }, UITheme.Cyan);
            if (talks) { if (TalkLog.Lines.Count == 0) AddInfo("Henüz kimseyle konuşmadın."); for (int i = TalkLog.Lines.Count - 1; i >= 0 && i > TalkLog.Lines.Count - 61; i--) { TalkLog.Line l = TalkLog.Lines[i]; AddInfo("<color=#54657A>" + l.at + "</color>  <color=#" + ColorUtility.ToHtmlStringRGB(l.color) + ">" + l.who + "</color>\n<color=#FFFFFF>" + Wrap(l.text, 46) + "</color>"); } return; }
            AddInfo("<color=#FFFFFF>Tanıştıkların</color>  " + TalkLog.Known + " / " + TalkLog.Total + "\nBiriyle konuştukça sayfası açılır."); foreach (string[] p in TalkLog.WhoIsWho()) AddInfo(p[0] == null ? "<color=#54657A>" + p[1] + "</color>" : "<color=#" + ColorUtility.ToHtmlStringRGB(TalkLog.Of(p[0])) + ">" + p[0] + "</color>\n<color=#FFFFFF>" + Wrap(p[1], 46) + "</color>");
        }
        static string Wrap(string s, int n) { string o = ""; int k = 0; foreach (string w in s.Split(' ')) { if (k > 0 && k + w.Length > n) { o += "\n"; k = 0; } else if (k > 0) { o += " "; k++; } o += w; k += w.Length; } return o; }
        /// <summary>What there is to do in this city, with the way there.</summary>
        void BuildFunPlaces()
        {
            if (StoryMode.InMission) { if (!GameManager.I.InCutscene) AddAction("NOMI'DEN İPUCU AL", () => { Close(); StoryMode.Help(); }, UITheme.Good); AddInfo("Görev sırasında eğlence yerleri kapalı."); return; }
            List<KeyValuePair<string, Vector3>> l = CityPlus.FunPlaces; if (l == null || l.Count == 0) { AddInfo("Bu şehirde liste henüz hazır değil."); return; } Vector3 me = GameManager.I.Player.transform.position; List<KeyValuePair<string, Vector3>> s = new List<KeyValuePair<string, Vector3>>(l); s.Sort((a, b) => (a.Value - me).sqrMagnitude.CompareTo((b.Value - me).sqrMagnitude));
            AddInfo("<color=#FFFFFF>Birini seç, yolu haritada çıksın.</color>"); foreach (KeyValuePair<string, Vector3> k in s) { Vector3 at = k.Value; string n = k.Key; AddAction(n + "  ·  " + Mathf.RoundToInt((at - me).magnitude) + " m", () => { Waypoint.Set(at); GameManager.I.Notify(n + " haritada işaretlendi.", UITheme.Cyan); Close(); }, UITheme.Amber); }
            CityPlus.PhoneExtras((t, a) => AddAction(t, () => { Close(); a(); }, UITheme.Violet));
        }

        void Chapters()
        {
            if (!StoryMode.On || StoryMode.I == null) return; if (StoryMode.InMission) AddAction("NOMI'DEN İPUCU AL", () => { Close(); StoryMode.Help(); }, UITheme.Good); if (!StoryMode.I.Finished) { AddInfo("<b><color=#FFFFFF>BÖLÜMLER</color></b>\nHikâyeyi bitirince oynadığın bölümleri\nburadan tekrar oynayabilirsin."); return; } AddInfo("<b><color=#FFFFFF>BÖLÜMÜ TEKRAR OYNA</color></b>\nPara tekrar verilmez, bitince buraya dönersin."); AddInfo(StoryMode.MedalHow); foreach (StoryMission m0 in StoryMode.Chapters()) { StoryMission m = m0; AddAction("↺  " + m.title + StoryMode.MedalText(m), () => { Close(); string no = StoryMode.I.Replay(m); if (no != null && GameManager.I != null) GameManager.I.Notify(no, UITheme.Muted); }, UITheme.Cyan); }
        }
    }
}
