using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: everything that was said: the last lines, a colour for every speaker, and the people the player has met.</summary>
    public static class TalkLog
    {
        public class Line { public string who, text; public Color color; public string at; }
        public static readonly List<Line> Lines = new List<Line>(); const int Max = 120;
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static readonly Dictionary<string, Color> fixedColors = new Dictionary<string, Color> {
            { "kaan", new Color(0.35f, 0.95f, 0.55f) }, { "nomi", new Color(0.45f, 0.75f, 1f) }, { "viktor karan", new Color(1f, 0.45f, 0.4f) }, { "komiser selma", new Color(0.95f, 0.6f, 0.95f) }, { "hasan usta", new Color(1f, 0.6f, 0.35f) }, { "cemal usta", new Color(1f, 0.85f, 0.3f) }, { "nermin teyze", new Color(1f, 0.55f, 0.75f) }, { "rıza usta", new Color(0.65f, 0.9f, 0.4f) },
            { "galerici orhan", new Color(0.4f, 0.9f, 0.85f) }, { "emir", new Color(0.8f, 0.7f, 1f) }, { "polis", new Color(0.4f, 0.6f, 1f) } };
        static readonly Color[] pool = { new Color(1f, 0.72f, 0.35f), new Color(0.55f, 0.9f, 0.95f), new Color(1f, 0.65f, 0.7f), new Color(0.75f, 0.95f, 0.5f), new Color(0.85f, 0.75f, 1f), new Color(1f, 0.9f, 0.55f), new Color(0.6f, 0.85f, 0.7f), new Color(1f, 0.6f, 0.95f) };
        /// <summary>One colour for one person, everywhere in the game.</summary>
        public static Color Of(string who)
        {
            string k = (who ?? "").Trim().ToLower(Tr); Color c; if (fixedColors.TryGetValue(k, out c)) return c; int h = 17; foreach (char x in k) h = h * 31 + x; return pool[(h & 0x7fffffff) % pool.Length];
        }
        public static void Add(string who, string text)
        {
            if (string.IsNullOrEmpty(text)) return; Line l = Lines.Count > 0 ? Lines[Lines.Count - 1] : null; if (l != null && l.text == text && l.who == who) return; GameManager g = GameManager.I; float h = g != null && g.DayNight != null ? g.DayNight.TimeOfDay : 0f;
            Lines.Add(new Line { who = who ?? "", text = text, color = Of(who), at = ((int)h).ToString("00") + ":" + ((int)(h % 1f * 60f)).ToString("00") }); if (Lines.Count > Max) Lines.RemoveAt(0); Meet(who);
        }

        // ---- who is who
        static readonly string[][] People = {
            new[] { "Kaan", "Los Angeles'ta büyüdü, hızlı düşünür, daha hızlı sürer. NOMI'nin en yakın dostu." }, new[] { "Nomi", "Mavi gömleğiyle tanınır. Sakin, inatçı, arkadaşını yarı yolda bırakmaz." },
            new[] { "Viktor Karan", "Limanın karanlık adamı. Plakasında tek bir harf var. Gülümsediğinde dikkat et." }, new[] { "Karan'ın adamı", "Karan ne derse onu yapar, soru sormaz." }, new[] { "Komiser Selma", "Ortaköy'ün komiseri. Az konuşur, çok dinler, kolay kanmaz." }, new[] { "Rauf", "Çantaları satan adam. Son zamanlarda çok terliyor." }, new[] { "Deniz", "ATV yarışlarının gülen yüzü." }, new[] { "Ece", "Su motorunda Boğaz'ın en hızlısı olduğunu söyler." },
            new[] { "Emir", "Mahallenin çocuğu. Top oynar, bazen de kediyi boyar." }, new[] { "Nermin Teyze", "Mahallenin çiçekçisi. Kırmızının tonunu gözünden kaçırmaz." }, new[] { "Sevim Abla", "Kapısı herkese açık, sofrası da." }, new[] { "Rıfat Efendi", "Apartmanın kapıcısı. Hangi daire boş, ona sor." }, new[] { "Hasan Usta", "Ortaköy'ün kasabı. Eli bıçakta, kalbi mahallede." }, new[] { "Cemal Usta", "Los Angeles'taki tamirci. Sesinden motorun derdini anlar." }, new[] { "Rıza Usta", "Konteyner satar, çay ısmarlar, pazarlığı sever." }, new[] { "Galerici Orhan", "Her arabanın bir hikâyesi var, hepsini de o uydurur." },
            new[] { "Balıkçı Temel", "Denizle konuşur, deniz de ona cevap verir." }, new[] { "Gardiyan", "Anahtar onda, sabır da onda." }, new[] { "Komşu", "Duvarlar ince, o yüzden her şeyi bilir." }, new[] { "Usta", "Ocağın başındaki adam." }, new[] { "Pazarcı", "Sesi üç sokak öteden duyulur." }, new[] { "Öğretmen", "Ders zili onunla başlar, onunla biter." }, new[] { "Satıcı", "Galerinin gülen yüzü." },
            new[] { "Eskici", "Sen eski dersin, o hazine der." }, new[] { "Yönetici", "Apartmanın aidat defteri, dert defteri, her şey onda." }, new[] { "Ayşe Teyze", "Halıyı köpürtür, mahalleyi toparlar." }, new[] { "Yönetmen", "Tiyatroda sözler ondan sorulur." }, new[] { "Ağaç Dayı", "Labirenti her hafta yeniden budar." }, new[] { "Garson NM-7", "Robot garson. Siparişi doğru, masayı bazen yanlış bulur." }, new[] { "Cambaz Lale", "Sirkin ipte yürüyeni. Düşmekten değil, bakmamaktan korkar." } };
        static HashSet<string> met; static int metFor = -1;
        static HashSet<string> Met { get { if (met == null || metFor != SlotPrefs.Version) { metFor = SlotPrefs.Version; met = new HashSet<string>(SlotPrefs.GetString("tanidik").Split('|')); met.Remove(""); } return met; } }
        static void Meet(string who)
        {
            if (string.IsNullOrEmpty(who)) return; string id = null; foreach (string[] p in People) if (string.Compare(p[0], who.Trim(), true, Tr) == 0) id = p[0]; if (id == null || !Met.Add(id)) return; string all = ""; foreach (string s in Met) all += (all.Length > 0 ? "|" : "") + s; SlotPrefs.SetString("tanidik", all);
            if (Met.Count > 2 && GameManager.I != null && !StoryMode.InScene) GameManager.I.Notify("Kim kimdir: " + id + " telefonuna eklendi", TalkLog.Of(id));
        }
        public static int Known { get { return Met.Count; } } public static int Total { get { return People.Length; } }
        /// <summary>name, text (null = not met yet)</summary>
        public static IEnumerable<string[]> WhoIsWho() { foreach (string[] p in People) if (Met.Contains(p[0])) yield return p; int left = People.Length - Met.Count; if (left > 0) yield return new[] { null, left + " kişiyle daha tanışmadın." }; }
    }

    public partial class StoryMode
    {
        // ---------------------------------------------------------------- 98 the same place three times
        static readonly Dictionary<string, int> fails = new Dictionary<string, int>(); string PartKey { get { return cur != null ? cur.id + step : ""; } }
        int FailsHere { get { int n; fails.TryGetValue(PartKey, out n); return n; } }
        void CountFail() { fails[PartKey] = FailsHere + 1; medFails++; }
        /// <summary>On to the next checkpoint; behind the last one the mission counts as finished.</summary>
        void SkipPart()
        {
            asking = false; failText = null; StoryMission m = cur; fails.Remove(PartKey); medSkipped = true; int j = step + 1; while (j < m.steps.Count && m.steps[j].place == null) j++; Debug.Log("[Story] atla " + m.id + " " + step + " > " + j);
            if (j < m.steps.Count) StartMission(m, j, true); else { G.HealPlayer(999); Complete(); }
        }

        // ---------------------------------------------------------------- 103 bronze, silver, gold
        float medTime; int medFails, medHurt, medHealth; bool medSeen, medSkipped; static readonly string[] MedalNames = { "", "BRONZ", "GÜMÜŞ", "ALTIN" }; public static readonly Color[] MedalColors = { Color.gray, new Color(0.85f, 0.55f, 0.3f), new Color(0.82f, 0.87f, 0.93f), new Color(1f, 0.8f, 0.2f) };
        void MedalStart() { medTime = 0f; medFails = medHurt = 0; medHealth = G.Health; medSeen = medSkipped = false; hintAt = 0f; hintGoal = ""; }
        void MedalTick() { if (scene) { medHealth = G.Health; return; } medTime += Time.deltaTime; if (G.Health < medHealth) medHurt += medHealth - G.Health; medHealth = G.Health; if (G.Wanted > 0 && ownStars == 0) medSeen = true; HintTick(); }
        float Par(StoryMission m) { return 90f + m.steps.Count * 80f; }
        void MedalGive(StoryMission m)
        {
            int p = 0; if (medTime < Par(m)) p++; if (medHurt < 60) p++; if (!medSeen && medFails == 0) p++; int k = medSkipped ? 1 : p >= 3 ? 3 : p == 2 ? 2 : 1, old = MedalOf(m.id); if (k > old) SlotPrefs.SetInt("madalya." + m.id, k);
            G.Notify(MedalNames[k] + " MADALYA  ·  " + (int)(medTime / 60f) + ":" + ((int)medTime % 60).ToString("00") + "  ·  hasar " + medHurt + (medSeen || medFails > 0 ? "" : "  ·  temiz iş"), MedalColors[k]); if (k == 3 && old < 3) G.AddXp(120);
            Debug.Log("[Story] madalya " + m.id + " " + k + " sure " + medTime.ToString("0") + "/" + Par(m).ToString("0") + " hasar " + medHurt + " hata " + medFails);
        }
        public static int MedalOf(string id) { return SlotPrefs.GetInt("madalya." + id); }
        public static string MedalText(StoryMission m) { int k = MedalOf(m.id); return k == 0 ? "" : "  ·  " + MedalNames[k]; }
        public static string MedalHow { get { return "Altın madalya: süreyi aşma, az hasar al,\nyakalanmadan ve polise görünmeden bitir."; } }

        // ---------------------------------------------------------------- 99 a hint from NOMI
        float hintAt; string hintGoal = "";
        void HintTick() { if (goalText != hintGoal) { hintGoal = goalText; hintAt = 0f; } hintAt += Time.deltaTime; if (hintAt > 100f && hintAt - Time.deltaTime <= 100f && !GInput.Mobile) G.Notify("Takıldın mı? [F7] Nomi'den ipucu al", UITheme.Cyan); if (GInput.GetKeyDown(KeyCode.F7) && !FilmSet.Active) Help(); }
        static readonly string[][] Tips = { new[] { "takip", "Çok yaklaşırsan fark eder, çok uzaklaşırsan kaybedersin. İki araba boyu iyi." }, new[] { "kaç", "Düz yolda onlar hızlı. Ara sokaklara gir, köşeyi dön, gözden kaybol." }, new[] { "gizl", "Eğil, arkalarından dolaş. Bekçi sana sırtını dönünce geç." }, new[] { "görünme", "Acele etme, yürüyüşlerini izle, sonra geç." }, new[] { "vur", "Açıkta durma, bir duvarın ya da arabanın arkasına geç." }, new[] { "etkisiz", "Hepsine birden girme, teker teker çek." }, new[] { "sür", "Virajdan önce fren, virajdan sonra gaz. Araba sağlam kalsın." }, new[] { "bul", "Haritayı aç, işaretli yere bak. Yaklaşınca ekranda yazı çıkar." }, new[] { "konuş", "Yanına git, ekranda [E] yazınca bas." }, new[] { "bekle", "Bir şey yapmana gerek yok, biraz sabır." } };
        /// <summary>A short hint about the goal of the moment.</summary>
        public static bool Help()
        {
            if (!InMission || I.scene) return false; string t = (I.goalText ?? "").ToLower(Tr), s = null; foreach (string[] k in Tips) if (s == null && t.Contains(k[0])) s = k[1]; hintsUsed++;
            if (I.goalOn) { Vector3 d = I.goalPos - Pl.transform.position; float up = d.y; d.y = 0f; string[] w = { "kuzeyde", "kuzeydoğuda", "doğuda", "güneydoğuda", "güneyde", "güneybatıda", "batıda", "kuzeybatıda" }; int k = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f) / 45f) % 8; s = "Hedef " + w[k] + ", " + Mathf.RoundToInt(d.magnitude) + " metre" + (up > 3f ? ", üst katta" : up < -3f ? ", aşağıda" : "") + ". " + (s ?? "Haritadaki çizgiyi takip et."); }
            if (s == null) s = "Yapman gereken şu: " + I.goalText; Subtitles.Say("Nomi", s, TalkLog.Of("Nomi"), 7f); I.hintAt = 0f; return true;
        }
        static int hintsUsed;
    }
}
