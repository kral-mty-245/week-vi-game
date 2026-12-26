using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Shops the player bought. Each one pays a cut into the player's account every 5 minutes of play.</summary>
    public class Business : MonoBehaviour
    {
        static HashSet<string> owned; static int seen = -1;
        static Business I;
        float timer = 300f;

        static string Id(ShopInstance s) { return s.kind + "_" + s.seed; }

        static void Load()
        {
            if (owned != null && seen == SlotPrefs.Version) return;
            seen = SlotPrefs.Version;
            owned = new HashSet<string>();
            string raw = SlotPrefs.GetString("vc_biz", "");
            foreach (string k in raw.Split(',')) if (k.Length > 0) owned.Add(k);
        }

        static void Save() { SlotPrefs.SetString("vc_biz", string.Join(",", owned)); }

        public static int Count { get { Load(); return owned.Count; } }
        public static bool Owns(ShopInstance s) { Load(); return s != null && owned.Contains(Id(s)); }

        public static int Price(ShopInstance s)
        {
            int lvl = WalkIns.Security(s);
            int p = 30000 + lvl * 40000;
            if (s.kind == ShopKind.Bank) p = 450000;
            if (s.landmark) p = Mathf.RoundToInt(p * 1.5f);
            return p;
        }

        /// <summary>Pays back the price in about 4 hours of play.</summary>
        public static int Income(ShopInstance s) { return Mathf.RoundToInt(Price(s) / 48f / 10f) * 10; }

        public static void Buy(ShopInstance s) { Load(); owned.Add(Id(s)); SlotPrefs.SetInt("biz." + Id(s), Income(s)); Save(); Ensure(); }

        // ---- 7.7: running the place: workers, the shop window and a guard
        static readonly string[] Look = { "sade", "çiçekli", "ışıklı" }; static int trouble = 3;
        static float Boost(string k) { return 1f + SlotPrefs.GetInt("biz.isci." + k) * 0.15f + SlotPrefs.GetInt("biz.vitrin." + k) * 0.1f - (SlotPrefs.GetInt("biz.guv." + k) == 1 ? 0.05f : 0f); }
        public static void Manage(ShopInstance s)
        {
            GameManager g = GameManager.I; InteriorManager im = InteriorManager.I; string k = Id(s); int w = SlotPrefs.GetInt("biz.isci." + k), d = SlotPrefs.GetInt("biz.vitrin." + k); bool guard = SlotPrefs.GetInt("biz.guv." + k) == 1; List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            System.Action<string, int, System.Action, Color> add = (t, p, a, c) => o.Add(new InteriorManager.ChoiceOption(t + "  ·  " + UIFactory.Money(p), () => { im.CloseChoice(); if (!g.SpendMoney(p)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; } a(); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f); Manage(s); }, c));
            if (w < 3) add("Çalışan al  (+%15 gelir)", 4000 + w * 3000, () => SlotPrefs.SetInt("biz.isci." + k, w + 1), UITheme.Cyan); if (d < 2) add("Vitrini yenile: " + Look[d + 1] + "  (+%10 gelir)", 3500 + d * 4000, () => { SlotPrefs.SetInt("biz.vitrin." + k, d + 1); if (I != null) I.Undress(); }, UITheme.Pink); if (!guard) add("Güvenlik tut  (soygunu savuşturur)", 9000, () => SlotPrefs.SetInt("biz.guv." + k, 1), UITheme.Violet);
            o.Add(new InteriorManager.ChoiceOption("KAPAT", im.CloseChoice, UITheme.Muted)); im.ShowChoice("İŞLETMEN: " + s.name, "Çalışan: " + w + " / 3   ·   vitrin: " + Look[d] + "   ·   güvenlik: " + (guard ? "var" : "yok") + "\n\n5 dakikada bir gelir: " + UIFactory.Money(Mathf.RoundToInt(Income(s) * Boost(k))) + "\nToplam " + Count + " işletmen var.", o);
        }
        /// <summary>Every third or fourth pay day somebody tries to rob one of the shops of this city.</summary>
        static void Trouble(GameManager g)
        {
            if (--trouble > 0 || StoryMode.InMission || g.City == null || NomiCity.On || OrtakoyMap.PlayerInside || RealJobs.Busy) return; trouble = 3 + Random.Range(0, 2); List<ShopInstance> l = new List<ShopInstance>(); foreach (ShopInstance s in g.City.Shops) if (owned.Contains(Id(s))) l.Add(s); if (l.Count == 0) return; ShopInstance t = l[Random.Range(0, l.Count)];
            if (SlotPrefs.GetInt("biz.guv." + Id(t)) == 1 && Random.value < 0.75f) { g.Notify(t.name + ": güvenlik bir soygunu savuşturdu.", UITheme.Good); return; } g.Notify("İŞLETMEN SOYULUYOR: " + t.name + "! Yetiş!", UITheme.Bad); RealJobs.Defend(t);
        }
        // the shop window in the street, only near the player
        GameObject dress; ShopInstance dressed; float dressT;
        void Undress() { if (dress != null) Destroy(dress); dress = null; dressed = null; }
        void Shine(GameManager g)
        {
            if (Time.time < dressT) return; dressT = Time.time + 1.5f; if (g == null || g.Player == null || g.City == null || NomiCity.On || OrtakoyMap.PlayerInside) { Undress(); return; } Load(); if (owned.Count == 0) return; Vector3 me = g.Player.transform.position; ShopInstance b = null; float best = 80f * 80f;
            foreach (ShopInstance s in g.City.Shops) { float d = (s.entrance - me).sqrMagnitude; if (d < best && owned.Contains(Id(s)) && SlotPrefs.GetInt("biz.vitrin." + Id(s)) > 0) { best = d; b = s; } } if (b == dressed) return; Undress(); if (b == null) return; dressed = b; int lv = SlotPrefs.GetInt("biz.vitrin." + Id(b)); Vector3 f = b.entrance - b.center; f.y = 0f; f = Mathf.Abs(f.x) > Mathf.Abs(f.z) ? new Vector3(Mathf.Sign(f.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(f.z));
            dress = new GameObject("Vitrin"); dress.transform.SetPositionAndRotation(b.entrance, Quaternion.LookRotation(f)); Transform t = dress.transform; foreach (float x in new[] { -2.1f, 2.1f }) { MeshFactory.Box(t, "Saksi", new Vector3(x, 0.25f, -0.4f), new Vector3(0.5f, 0.5f, 0.5f), MaterialLibrary.Wood); for (int i = 0; i < 5; i++) MeshFactory.Sphere(t, "Cicek", new Vector3(x + Mathf.Cos(i * 1.26f) * 0.16f, 0.62f + (i % 2) * 0.1f, -0.4f + Mathf.Sin(i * 1.26f) * 0.16f), Vector3.one * 0.2f, MaterialLibrary.CarPaint(i % 2 == 0 ? new Color(0.95f, 0.25f, 0.4f) : new Color(1f, 0.8f, 0.2f))); }
            if (lv > 1) for (int i = 0; i < 13; i++) { float x = -2.4f + i * 0.4f; MeshFactory.Sphere(t, "Isik", new Vector3(x, 2.75f - 0.25f * Mathf.Sin(i * Mathf.PI / 12f), -0.3f), Vector3.one * 0.13f, MaterialLibrary.Neon(i % 3 == 0 ? UITheme.Pink : i % 3 == 1 ? UITheme.Cyan : UITheme.Amber)); }
        }

        public static void Ensure() { if (I == null) I = new GameObject("Business").AddComponent<Business>(); }

        void Update()
        {
            GameManager g = GameManager.I; Shine(g);
            if (g == null || g.Phase != GamePhase.Playing || g.OnlineMode) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 300f;
            Load();
            if (owned.Count == 0) return;
            int total = 0, n = 0;
            // 7.7: the shops earn in every city; what each one pays is remembered, because in NOMI City and Ortaköy Los Angeles is not loaded
            if (g.City != null) foreach (ShopInstance s in g.City.Shops) if (owned.Contains(Id(s))) SlotPrefs.SetInt("biz." + Id(s), Income(s));
            foreach (string k in owned) { total += Mathf.RoundToInt(SlotPrefs.GetInt("biz." + k, 1450) * Boost(k)); n++; } Trouble(g);
            if (total <= 0) return;
            g.AddMoney(total, true);
            g.Notify("İŞLETME GELİRİ: +" + UIFactory.Money(total) + "  ·  " + n + " işletme", UITheme.Good);
        }
    }
}
