using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: the settings of the new menu, one long list.</summary>
    public partial class MainMenuUI
    {
        float settingsAt = 1f;
        void PageSettings()
        {
            RectTransform b = Page("ayar", 5, "AYARLAR", 1320f, 860f); ScrollRect sr; RectTransform l = UIFactory.ScrollList(b, "Liste", out sr); string on = "AÇIK", off = "KAPALI"; Action again = () => { settingsAt = sr.verticalNormalizedPosition; PageSettings(); };
            Head(l, "SES");
            Bar(l, "ANA SES", GameSettings.MasterVolume, v => { GameSettings.MasterVolume = v; AudioListener.volume = v; }); Bar(l, "MÜZİK", GameSettings.MusicVolume, v => { GameSettings.MusicVolume = v; Loud(); }); Bar(l, "EFEKTLER", GameSettings.SfxVolume, v => { GameSettings.SfxVolume = v; Loud(); });
            Bar(l, "KONUŞMA", GameSettings.VoiceVolume, v => { GameSettings.VoiceVolume = v; OnlineService.HearLevel(); Loud(); }); Bar(l, "RADYO", GameSettings.RadioVolume, v => { GameSettings.RadioVolume = v; Loud(); });
            Head(l, "KONTROL");
            Bar(l, GInput.Mobile ? "KAMERA HIZI" : "FARE HIZI", GameSettings.Sensitivity / 4f, v => GameSettings.Sensitivity = v * 4f); Bar(l, "NİŞAN ALIRKEN HIZ", GameSettings.AimSpeed, v => GameSettings.AimSpeed = Mathf.Max(0.05f, v));
            if (GInput.Linux) Pick(l, "OYNAMA ŞEKLİ", GInput.Mobile ? "DOKUNMATİK" : "KLAVYE + FARE", () => { ClosePage(); AskControls(true); }); if (!GInput.Mobile) Pick(l, "DİREKSİYON VE PEDAL", "AYARLA", WheelSupport.OpenWheel);
            Head(l, "GÖRÜNTÜ");
            Pick(l, "KALİTE", GameSettings.QualityLabel, () => { GameSettings.CycleQuality(); again(); }); Pick(l, "AYRINTILI GRAFİK", "AÇ", GraphicsMenu.Show);
            if (GInput.Mobile) Pick(l, "FPS SINIRI", Application.targetFrameRate.ToString(), () => { ToggleFps(); again(); }); else Pick(l, "TAM EKRAN", GameSettings.Fullscreen ? on : off, () => { ToggleFullscreen(); again(); });
            Pick(l, "EN UYGUN AYARI BUL (30 SN GEZİ)", "AÇ", SpeedTour.Ask);
            Head(l, "OYUN");
            Pick(l, "ALTYAZILAR", GameSettings.Subtitles ? on : off, () => { ToggleSubtitles(); again(); }); Pick(l, "OTOMATİK KAYIT", GameSettings.AutoSave ? on : off, () => { GameSettings.AutoSave = !GameSettings.AutoSave; again(); }); Pick(l, "ÜST BİLDİRİMLER", GameSettings.Notifications ? on : off, () => { GameSettings.Notifications = !GameSettings.Notifications; again(); });
            Pick(l, "LOS ANGELES", GameSettings.NewCity ? "YENİ ŞEHİR" : "KLASİK ŞEHİR", () => { ToggleCity(); again(); }); if (Mods.Supported) Pick(l, "MODLAR", "AÇ", ModMenu.Show);
            Pick(l, "SORUN BİLDİR", "AÇ", ProblemReport.Open);
            Head(l, "MENÜ");
            Pick(l, "ANA MENÜ TASARIMI", "YENİ", () => Ask("ESKİ MENÜ", "Ana menü eski tasarımına dönecek.\nEski menüde de AYARLAR'dan yeni tasarıma geri geçebilirsin.", "ESKİSİNE DÖN", Tabela.Tone.Yellow, () => ViceCityBootstrap.I.RestyleMenu(false)));
            Pick(l, "AYARLARI SIFIRLA", "SIFIRLA", () => Ask("AYARLARI SIFIRLA", "Ses, kontrol, görüntü ve oyun ayarları ilk hâline döner.\nKayıtların, adın ve arkadaşların durur.", "SIFIRLA", Tabela.Tone.Red, () => { GameSettings.ResetAll(); PageSettings(); }));
            Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = settingsAt; settingsAt = 1f;
        }
        static void Loud() { if (AudioManager.I != null) AudioManager.I.SetVolumes(); }
        static void Head(Transform l, string s) { Text t = Tabela.Txt(Line(l, 52f), s, 30, Tabela.YellowC, TextAnchor.LowerLeft); Tabela.Box(t).offsetMin = new Vector2(6f, 4f); }
        static RectTransform Strip(Transform l, string s) { RectTransform r = Line(l, 70f); Tabela.Board(r, "Z", new Color(0.07f, 0.115f, 0.19f, 1f), false); Text t = Tabela.Txt(r, s, 28, Color.white, TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(t), 24f, 0f, 560f, 0f); return r; }
        static void Bar(Transform l, string s, float v, Action<float> set)
        {
            RectTransform r = Strip(l, s); Text n = Tabela.Txt(r, Mathf.RoundToInt(Mathf.Clamp01(v) * 100f).ToString(), 28, Tabela.YellowC, TextAnchor.MiddleRight); SetRect(Tabela.Box(n), new Vector2(1f, 0f), Vector2.one, new Vector2(-110f, 0f), new Vector2(-22f, 0f));
            Slider g = UIFactory.Slider(r, "Cubuk", 0f, 1f, Mathf.Clamp01(v), x => { set(x); n.text = Mathf.RoundToInt(x * 100f).ToString(); }, Tabela.YellowC); SetRect(g.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-560f, -15f), new Vector2(-120f, 15f));
        }
        static void Pick(Transform l, string s, string v, Action act) { RectTransform r = Strip(l, s); Tabela.Btn(UIFactory.Rect(r, "Sec", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-400f, -23f), new Vector2(-18f, 27f)), "B", -1, v, v == "KAPALI" || v == "AÇ" || v == "AYARLA" ? Tabela.Tone.Slate : v == "SIFIRLA" ? Tabela.Tone.Red : Tabela.Tone.Cream, act, 25); }

        /// <summary>Takes everything down and builds the menu again, after the design was changed.</summary>
        public void Rebuild() { left = right = bottom = page = null; controlsModal = null; pageTick = null; for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject); Build(transform); }
    }
}
