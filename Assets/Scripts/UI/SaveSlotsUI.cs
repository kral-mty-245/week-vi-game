using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: the two saves, story and sandbox: go on, start from zero, take the last reset back; the numbered saves of older versions can be brought over.</summary>
    public class SaveSlotsUI : MonoBehaviour
    {
        static SaveSlotsUI I;
        Action<int> onLoad; Action onClose; RectTransform board, body; bool old;
        public static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        public static bool IsOpen { get { return I != null; } }
        public static void Hide() { if (I != null) { Destroy(I.gameObject); I = null; } }

        static string City(GameSave s) { return s.map == 2 ? "Ortaköy" : s.map == 3 ? "NOMI City" : "Los Angeles"; }
        /// <summary>"Hikâye · Ortaköy" or "Sandbox · Los Angeles".</summary>
        public static string Title(GameSave s) { return s == null ? "Bozuk kayıt" : (!s.storyMode ? "Sandbox" : s.storyDone ? "Hikâye tamamlandı" : "Hikâye") + "  ·  " + City(s); }

        public static void Show(bool saving, Action<int> onLoad, Action onClose)
        {
            if (saving) { if (GameManager.I != null) GameManager.I.SaveGame(true); if (onClose != null) onClose(); return; }   // there is nothing to choose any more
            Hide(); Canvas c = UIFactory.CreateCanvas("SaveSlots", 420); I = c.gameObject.AddComponent<SaveSlotsUI>(); I.onLoad = onLoad; I.onClose = onClose; I.Build();
        }

        void Build()
        {
            RectTransform root = UIFactory.Full(transform, "Root"); UIFactory.Panel(root, "Karart", new Color(0.02f, 0.04f, 0.08f, 0.8f), 0f).GetComponent<Image>().raycastTarget = true;
            board = Tabela.Board(root, "Pano", Tabela.Navy); board.anchorMin = board.anchorMax = new Vector2(0.5f, 0.5f); board.sizeDelta = new Vector2(1500f, 880f); Fill();
        }

        void Fill()
        {
            for (int i = board.childCount - 1; i >= 1; i--) Destroy(board.GetChild(i).gameObject);   // child 0 is the board's own ground
            RectTransform band = Tabela.Corner(board, "Bant", new Vector2(0f, 1f), 34f, -26f, 1200f, 74f); RawImage ic = Tabela.Icon(band, 4, Tabela.YellowC); Set(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, -33f), new Vector2(66f, 33f));
            Text t = Tabela.Txt(band, old ? "ESKİ KAYITLAR" : "KAYITLAR", 50, Color.white, TextAnchor.MiddleLeft); Tabela.Fit(Tabela.Box(t), 82f, 0f, 0f, 0f);
            Tabela.Btn(Tabela.Corner(board, "Geri", Vector2.one, -30f, -30f, 176f, 64f), "B", 16, "GERİ", Tabela.Tone.Red, Back, 28, TextAnchor.MiddleLeft); body = UIFactory.Full(board, "Govde"); Tabela.Fit(body, 36f, 32f, 36f, 118f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); if (old) Olds(); else Two();
        }

        void Two()
        {
            bool any = SaveSystem.HasSave; List<int> olds = SaveSystem.OldSlots(); Card(0f, 0.49f, SaveSystem.StorySlot, "HİKÂYE", "hikaye"); Card(0.51f, 1f, SaveSystem.SandboxSlot, "SANDBOX", "sandbox");
            if (olds.Count > 0) Tabela.Btn(UIFactory.Rect(body, "Eski", new Vector2(0.28f, 0f), new Vector2(0.72f, 0f), new Vector2(0f, 6f), new Vector2(0f, 68f)), "B", 15, "ESKİ KAYITLAR (" + olds.Count + ")", Tabela.Tone.Slate, () => { old = true; Fill(); }, 28);
            else { Text n = UIFactory.Label(body, "Not", any ? "Oyun kendi kendine kaydedilir." : "Yeni bir oyuna başlayınca kaydın burada görünür.", 23, Tabela.Soft, TextAnchor.MiddleCenter); Set(n.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 68f)); }
        }

        void Card(float x0, float x1, int slot, string name, string pic)
        {
            RectTransform c = Tabela.Board(UIFactory.Rect(body, name, new Vector2(x0, 0f), new Vector2(x1, 1f), new Vector2(0f, 92f), Vector2.zero), "B", Tabela.Deep); bool story = slot == SaveSystem.StorySlot, has = SaveSystem.Exists(slot); GameSave s = has ? SaveSystem.Peek(slot) : null;
            string city = s == null ? pic : s.map == 2 ? "sehir_ortakoy" : s.map == 3 ? "sehir_nomi" : "sehir_la"; Texture2D tex = Tabela.Pic(city); RectTransform hold = UIFactory.Rect(c, "Resim", new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -210f), new Vector2(-8f, -8f)); if (tex != null) { RawImage r = UIFactory.Raw(hold, "R", has ? Color.white : new Color(0.45f, 0.45f, 0.5f)); r.texture = tex; r.gameObject.AddComponent<TabelaCover>(); }
            Text h = Tabela.Txt(c, name, 50, Color.white, TextAnchor.MiddleLeft); Set(Tabela.Box(h), new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -280f), new Vector2(-24f, -214f));
            if (s == null)
            {
                Text n = UIFactory.Label(c, "Yok", has ? "Bu kayıt okunamadı." : "Henüz kayıt yok. Ana menüden YENİ OYUN'a bas.", 25, Tabela.Soft); Set(n.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(30f, -370f), new Vector2(-24f, -290f));
            }
            else
            {
                Text d = Tabela.Txt(c, "GÜN " + s.Day, 38, Tabela.YellowC, TextAnchor.MiddleRight); Set(Tabela.Box(d), new Vector2(0f, 1f), Vector2.one, new Vector2(300f, -280f), new Vector2(-28f, -214f)); string play = s.playTime > 0f ? "  ·  " + Mathf.FloorToInt(s.playTime / 3600f) + " sa " + Mathf.FloorToInt(s.playTime / 60f) % 60 + " dk oynandı" : "";
                Text m = Tabela.Txt(c, UIFactory.Money(s.money) + "     %" + Progress.Percent(s), 38, Color.white, TextAnchor.MiddleLeft); Set(Tabela.Box(m), new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -334f), new Vector2(-24f, -284f));
                Text w = UIFactory.Label(c, "Bilgi", City(s) + "  ·  oyunda saat " + UIFactory.Clock(s.timeOfDay) + play + "\n" + (s.savedAtTicks > 0 ? new DateTime(s.savedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMMM yyyy, dddd  HH:mm", Tr) : "") + (s.storyDone ? "\n<color=#6EEB92>Hikâye bitti! Sıfırlayıp baştan oynayabilirsin.</color>" : ""), 23, Tabela.Soft); w.lineSpacing = 1.15f; Set(w.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(30f, -440f), new Vector2(-24f, -340f));
                Tabela.Btn(UIFactory.Rect(c, "Devam", Vector2.zero, new Vector2(1f, 0f), new Vector2(24f, 104f), new Vector2(-24f, 186f)), "B", 21, "DEVAM ET", s.storyDone && story ? Tabela.Tone.Cream : Tabela.Tone.Yellow, () => { Action<int> a = onLoad; Hide(); if (a != null) a(slot); }, 40);
            }
            bool back = SaveSystem.HasPrevious(slot);
            if (has) Tabela.Btn(UIFactory.Rect(c, "Sifir", Vector2.zero, new Vector2(back ? 0.5f : 1f, 0f), new Vector2(24f, 22f), new Vector2(back ? -8f : -24f, 86f)), "B", 17, "SIFIRLA", s != null && s.storyDone && story ? Tabela.Tone.Yellow : Tabela.Tone.Red, () => Ask(name + " SIFIRLANSIN MI?", "Bu oyun baştan başlar.\nFikrin değişirse GERİ GETİR ile son hâline dönebilirsin.", "SIFIRLA", UITheme.Pink, () => SaveSystem.Reset(slot)), 27);
            if (back) Tabela.Btn(UIFactory.Rect(c, "Geri", new Vector2(has ? 0.5f : 0f, 0f), new Vector2(1f, 0f), new Vector2(has ? 8f : 24f, 22f), new Vector2(-24f, 86f)), "B", 16, "GERİ GETİR", Tabela.Tone.Slate, () => Ask("ÖNCEKİ " + name, "Sıfırlamadan önceki oyun geri gelir." + (has ? "\nŞu anki oyunun kenarda durur, tekrar GERİ GETİR ile ona dönebilirsin." : ""), "GERİ GETİR", UITheme.Amber, () => SaveSystem.BringBack(slot)), 27);
        }

        void Olds()
        {
            ScrollRect sr; RectTransform l = UIFactory.ScrollList(body, "Liste", out sr); Text t = UIFactory.Label(l, "Acik", "Eski sürümlerdeki kayıtların burada duruyor, silinmedi. AL dersen o kayıt hikâye ya da sandbox oyunun olur.", 23, Tabela.Soft); t.raycastTarget = false;
            foreach (int k in SaveSystem.OldSlots())
            {
                int slot = k; GameSave s = SaveSystem.Peek(slot); RectTransform r = UIFactory.Rect(l, "Satir", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); LayoutElement e = r.gameObject.AddComponent<LayoutElement>(); e.minHeight = e.preferredHeight = 92f; Tabela.Board(r, "Z", new Color(0.07f, 0.115f, 0.19f, 1f), false);
                Text a = Tabela.Txt(r, Title(s) + (s != null ? "     " + UIFactory.Money(s.money) + "     %" + Progress.Percent(s) : ""), 29, Color.white, TextAnchor.LowerLeft); Tabela.Fit(Tabela.Box(a), 24f, 42f, 240f, 8f);
                Text d = UIFactory.Label(r, "Tarih", "Eski slot " + slot + (s != null && s.savedAtTicks > 0 ? "  ·  " + new DateTime(s.savedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMMM yyyy HH:mm", Tr) : ""), 21, Tabela.Soft); Tabela.Fit(d.rectTransform, 24f, 8f, 240f, 54f); if (s == null) continue; int to = s.storyMode ? SaveSystem.StorySlot : SaveSystem.SandboxSlot;
                Tabela.Btn(UIFactory.Rect(r, "Al", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-206f, -28f), new Vector2(-18f, 32f)), "B", -1, "AL", Tabela.Tone.Yellow, () => Ask("BU KAYDI AL", "Bu eski kayıt " + (to == SaveSystem.StorySlot ? "HİKÂYE" : "SANDBOX") + " oyunun olacak.\nŞu anki oyunun kenarda durur, GERİ GETİR ile dönebilirsin.", "AL", UITheme.Amber, () => { SaveSystem.CopySlot(slot, to); old = false; }), 28);
            }
        }

        void Ask(string title, string text, string yes, Color c, Action act) { OverlayDialog.Show(title, text, null, null, new OverlayDialog.Choice(yes, c, () => { OverlayDialog.Close(); act(); if (I == this) Fill(); }), new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, OverlayDialog.Close)); }
        void Back() { if (old) { old = false; Fill(); return; } Action c = onClose; Hide(); if (c != null) c(); }
        void Update() { if (!OverlayDialog.IsOpen && (GInput.GetKeyDown(KeyCode.Escape) || PadSupport.CancelPressed())) Back(); }
        static void Set(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax) { rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax; }
    }
}
