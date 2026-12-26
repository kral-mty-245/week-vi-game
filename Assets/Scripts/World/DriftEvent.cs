using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: 90 seconds of drifting for points, with a table of rivals at the end.</summary>
    public class DriftEvent : MonoBehaviour
    {
        static DriftEvent on; float left = 90f, score; Vehicle car; public static bool On { get { return on != null; } }
        public static void Begin()
        {
            GameManager g = GameManager.I; Vehicle v = g.Player.CurrentVehicle; if (on != null) return; if (v == null || v.def.boat || v.air != null || SmallRides.Is(v.def.id)) { g.Notify("Drift için bir arabaya bin.", UITheme.Muted); return; }
            on = new GameObject("DriftEvent").AddComponent<DriftEvent>(); on.car = v; g.Notify("90 saniye! Kay, puan topla. El freni SPACE. Tamircideki drift ayarı çok yardım eder.", UITheme.Pink);
        }
        public static void Add(float pts) { if (on != null) on.score += pts; }
        void LateUpdate()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.Phase != GamePhase.Playing || g.Player.CurrentVehicle != car) { if (g != null) g.Notify("Drift yarışı iptal oldu.", UITheme.Muted); Stop(); return; }
            left -= Time.deltaTime; if (g.Hud != null) g.Hud.SetPrompt("DRİFT   " + Mathf.CeilToInt(Mathf.Max(0f, left)) + " sn   ·   " + Mathf.RoundToInt(score) + " puan"); if (left <= 0f && !g.IsModalOpen) Finish(g);
        }
        void Stop() { on = null; Destroy(gameObject); }
        void Finish(GameManager g)
        {
            int me = Mathf.RoundToInt(score), best = SlotPrefs.GetInt("drift.en"); bool rec = me > best; if (rec) SlotPrefs.SetInt("drift.en", me); List<KeyValuePair<string, int>> t = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("Kaya", 2600), new KeyValuePair<string, int>("Mira", 1900), new KeyValuePair<string, int>("Deniz", 1250), new KeyValuePair<string, int>("Rocco", 700), new KeyValuePair<string, int>("Efe", 300), new KeyValuePair<string, int>("SEN", me) };
            t.Sort((a, b) => b.Value.CompareTo(a.Value)); int place = t.FindIndex(k => k.Key == "SEN") + 1; string s = ""; for (int i = 0; i < t.Count; i++) s += (i + 1) + ".  " + t[i].Key + "   " + t[i].Value + "\n"; int cash = place == 1 ? 3000 : place == 2 ? 1500 : place == 3 ? 750 : 0; if (cash > 0) g.AddMoney(cash); s += (rec ? "\nYeni rekorun!" : "\nRekorun: " + best) + (cash > 0 ? "   Ödül: $" + cash : ""); Stop();
            if (InteriorManager.I != null) InteriorManager.I.ShowChoice("DRİFT SONUCU", s, new List<InteriorManager.ChoiceOption> { new InteriorManager.ChoiceOption("TAMAM", () => InteriorManager.I.CloseChoice(), UITheme.Good) }); else g.Notify("Drift: " + place + ". oldun, " + me + " puan", UITheme.Pink);
        }
    }
}
