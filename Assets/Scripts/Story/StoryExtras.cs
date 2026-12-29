using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.10: "previously", playing finished chapters again, and phone calls between Kaan and NOMI after some missions.</summary>
    public partial class StoryMode
    {
        // ---------------------------------------------------------------- 41 previously
        void Recap()
        {
            if (finished) return; List<StoryMission> l = new List<StoryMission>(); foreach (StoryMission m in Missions) if (m.kind != "YAN" && done.Contains(m.id)) l.Add(m); if (l.Count == 0) return; string s = ""; for (int i = Mathf.Max(0, l.Count - 2); i < l.Count; i++) s += (s == "" ? "" : "  ") + l[i].title + ": " + l[i].brief.Trim() + (l[i].brief.EndsWith(".") || l[i].brief.EndsWith("!") || l[i].brief.EndsWith("?") ? "" : "."); StoryUI.Get.Card("ÖNCEKİ BÖLÜMLERDE", l[l.Count - 1].title, 4f); Subtitles.Say("Önceki bölümlerde", s, UITheme.Amber, Mathf.Clamp(5f + s.Length * 0.06f, 8f, 15f));
        }

        // ---------------------------------------------------------------- 42 chapters again
        bool again; Vector3 backAt; float backYaw; int backCity = 1, backWho;
        public static List<StoryMission> Chapters() { List<StoryMission> l = new List<StoryMission>(); if (I != null) foreach (StoryMission m in Missions) if (I.done.Contains(m.id)) l.Add(m); return l; }
        /// <summary>Null, or why it cannot start.</summary>
        public string Replay(StoryMission m)
        {
            if (!finished) return "Bölümler, hikâye bitince tekrar oynanabilir."; if (cur != null) return "Önce şu anki görevi bitir."; if (G.InVehicle) return "Önce araçtan in."; if (InteriorManager.I != null && InteriorManager.I.Inside) return "Önce dışarı çık."; if (G.Wanted > 0) return "Polis peşindeyken olmaz.";
            again = true; backAt = Pl.transform.position; backYaw = Pl.transform.eulerAngles.y; backCity = OrtakoyMap.PlayerInside ? 2 : 1; backWho = CharacterSwitch.ActiveIndex; StartMission(m, 0, true); return null;
        }
        void ReplayOver() { again = false; if (G.InVehicle) Pl.ForceExitVehicle(); if (CharacterSwitch.ActiveIndex != backWho) CharacterSwitch.StorySet(backWho); City(backCity); Pl.Teleport(backAt + Vector3.up * 0.2f, backYaw); G.Notify("Bölüm tekrarı bitti, kaldığın yere döndün.", UITheme.Cyan); }

        // ---------------------------------------------------------------- 49 calls: N = NOMI, K = Kaan
        static readonly Dictionary<string, string[]> Calls = new Dictionary<string, string[]>
        {
            { "haciz", new[] { "N:Alo, Kaan? Uyuyor muydun?", "K:Yok, tavanı seyrediyordum. Sen?", "N:Ben de. Senin tavan daha güzel ama, çatlağı var.", "K:Yarın yeni bir iş bakarız. Bu sefer acele etmeden." } },
            { "kuyumcu", new[] { "N:Haberleri açtın mı? Bizi anlatıyorlar!", "K:Bağırma, telefondayız.", "N:Mağdurlar teşekkür etmiş. İlk defa biri bana teşekkür etti.", "K:Sahte pırlantaymış hepsi. Dürüst hırsız olduk oğlum." } },
            { "kum", new[] { "N:Ayakkabımın içinden hâlâ kum çıkıyor.", "K:Bende de var. Yatağın içi plaj oldu.", "N:Havlu getireyim mi?", "K:Getir. Yanına da çay." } },
            { "liman", new[] { "N:Kaan, o adam V.K. bizi gerçekten bulur mu?", "K:Bulur. Ama önce biz defteri okuruz.", "N:Korkuyor musun?", "K:Biraz. Sen yanımdayken daha az." } },
            { "daire6", new[] { "N:Duvara üç kere vurdum, duydun mu?", "K:Duydum. Neden telefon ettin o zaman?", "N:Emin olmak için.", "K:Oğlum aramızda yirmi santim var. Gel çay koydum." } },
            { "karaya", new[] { "N:Burada martılar simidi elimden aldı!", "K:Hoş geldin Ortaköy'e.", "N:Kızmadım. Çok hızlılar, saygı duydum.", "K:Yarın iki tane alırız, biri onlara." } },
            { "kasap", new[] { "N:Hasan Usta bugün ne dedi sana?", "K:Bıçağı ters tutuyormuşum, on kere söyledi.", "N:Bana aferin dedi.", "K:Sen sadece köfte yedin!", "N:Güzel yedim demek ki." } },
            { "mahalle", new[] { "N:Çocuklar bana takım kaptanı dedi.", "K:Boyun yetmiyor diye kaleye koymuşlar sandım.", "N:Hem kaptan hem kaleci. Çok yönlüyüm." } },
            { "harac", new[] { "N:Elin nasıl oldu?", "K:Sızlıyor ama geçecek. Bütün sokak çorba getirdi.", "N:Bana da üç tencere geldi. Kaan, burayı seviyorum.", "K:Ben de. O yüzden kaybetmeyeceğiz." } },
            { "hesap", new[] { "N:Bitti mi şimdi? Gerçekten bitti mi?", "K:Karan konuşuyor. Bundan sonrası bizim elimizde değil.", "N:İlk defa elimizde olmaması güzel geldi.", "K:Uyu artık. Yarın kahvaltı benden." } },
        };
        float callAt = -1f; string callId; bool calling;
        void PlanCall(string id) { if (Calls.ContainsKey(id) && SlotPrefs.GetInt("arama." + id) == 0) { callId = id; callAt = Time.time + 50f; } }
        void CallTick(GameManager g)
        {
            if (callAt < 0f || calling || Time.time < callAt) return; if (NomiGone) { callAt = -1f; return; } if (g.Phase != GamePhase.Playing || g.IsModalOpen || g.InCutscene || !g.CanControl || g.Wanted > 0 || !GameSettings.Subtitles) { callAt = Time.time + 6f; return; } callAt = -1f; StartCoroutine(Ring(callId));
        }
        IEnumerator Ring(string id)
        {
            calling = true; bool kaan = CharacterSwitch.ActiveIndex == 0; G.Notify((kaan ? "NOMI" : "KAAN") + " arıyor…", UITheme.Cyan); for (int i = 0; i < 2; i++) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.7f); yield return new WaitForSeconds(1.5f); }
            foreach (string s in Calls[id]) { if (cur != null || G.Phase == GamePhase.Menu) break; string t = s.Substring(2); float d = Mathf.Clamp(2.6f + t.Length * 0.075f, 3.6f, 8f); Subtitles.Say(s[0] == 'N' ? "NOMI" : "KAAN", t, s[0] == 'N' ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.75f, 0.25f), d); yield return new WaitForSeconds(d + 0.2f); }
            if (cur == null) SlotPrefs.SetInt("arama." + id, 1); calling = false;
        }
        public string Qa7(string[] q)
        {
            if (q[2] == "ara") { callId = q[3]; StartCoroutine(Ring(callId)); return "ariyor"; } if (q[2] == "ozet") { bool f = finished; finished = false; Recap(); finished = f; return "ozet"; } if (q[2] == "tekrar") { finished = true; foreach (StoryMission m in Missions) done.Add(m.id); return "tekrar " + (Replay(Find(q[3])) ?? "basladi"); } if (q[2] == "tekrarbitir") { stack.Clear(); Complete(); return "bitti yer=" + Pl.transform.position + " para=" + G.Money; } return "?";
        }
    }
}
