using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.11: the picture of the player: Nomi, Kaan, a drawn sign, or a photo taken in the game.</summary>
    public static class MenuAvatar
    {
        public static readonly int[] Signs = { 9, 19, 14, 21, 13, 0 }; static Texture2D photo; static string photoOf = "";
        static readonly Color[] Grounds = { new Color(0.13f, 0.42f, 0.62f), new Color(0.75f, 0.25f, 0.2f), new Color(0.2f, 0.5f, 0.35f), new Color(0.52f, 0.3f, 0.66f), new Color(0.72f, 0.5f, 0.12f), new Color(0.2f, 0.24f, 0.4f) };
        public static string Mine { get { return PlayerPrefs.GetString("vc_avatar", "nomi"); } set { PlayerPrefs.SetString("vc_avatar", value); PlayerPrefs.Save(); } }
        public static void Put(RawImage r) { Put(r, Mine); }
        public static void Put(RawImage r, string what)
        {
            if (r == null) return; Image g = r.transform.parent.GetComponent<Image>(); Color ground = Grounds[0]; r.color = Color.white; r.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (what.StartsWith("isaret:")) { int k; int.TryParse(what.Substring(7), out k); k = Mathf.Clamp(k, 0, Signs.Length - 1); r.texture = Tabela.Pic("ikonlar"); int i = Signs[k]; r.uvRect = new Rect(i % 8 / 8f, 1f - (i / 8 + 1) / 4f, 1f / 8f, 1f / 4f); ground = Grounds[k]; }
            else if (what.StartsWith("foto:") && Photo(what.Substring(5)) != null) { r.texture = photo; float a = photo.width / (float)photo.height; r.uvRect = a > 1f ? new Rect((1f - 1f / a) * 0.5f, 0f, 1f / a, 1f) : new Rect(0f, (1f - a) * 0.5f, 1f, a); }
            else r.texture = Tabela.Pic(what == "kaan" ? "kaan" : "nomi"); if (g != null) g.color = ground;
        }
        static Texture2D Photo(string path)
        {
            if (photoOf == path && photo != null) return photo; try { if (!File.Exists(path)) return null; Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, false); if (!t.LoadImage(File.ReadAllBytes(path))) return null; if (photo != null) UnityEngine.Object.Destroy(photo); photo = t; photoOf = path; return t; } catch (Exception) { return null; }
        }
        /// <summary>The newest pictures taken with the photo mode.</summary>
        public static List<string> Photos(int max)
        {
            List<string> l = new List<string>(); try { string d = PhotoMode.PhotosFolder(); if (Directory.Exists(d)) l.AddRange(Directory.GetFiles(d, "*.png")); l.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a))); if (l.Count > max) l.RemoveRange(max, l.Count - max); } catch (Exception) { } return l;
        }
    }

    public partial class MainMenuUI
    {
        /// <summary>A rounded frame with the player's picture in it.</summary>
        static RawImage AvatarImage(Transform p, float size)
        {
            Image g = UIFactory.Img(p, "Cerceve", UIFactory.Rounded, Color.gray); g.type = Image.Type.Sliced; RawImage r = UIFactory.Raw(g.transform, "Foto", Color.white); Tabela.Fit(r.rectTransform, 5f, 5f, 5f, 5f); return r;
        }

        string talkId, talkName; int tab; Text friendState; float friendAt; int friendSeen = -1;
        /// <summary>Profile: photo, name, personality on the left; friends and messages on the right.</summary>
        void PageProfile(bool first)
        {
            RectTransform b = Page("profil", 10, first ? "HOŞ GELDİN!" : "PROFİL", 1500f, 860f); RectTransform l = UIFactory.Rect(b, "Sol", Vector2.zero, new Vector2(0.36f, 1f), Vector2.zero, Vector2.zero);
            RawImage big = AvatarImage(l, 220f); SetRect((RectTransform)big.transform.parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-105f, -214f), new Vector2(105f, -4f)); MenuAvatar.Put(big);
            Tabela.Btn(UIFactory.Rect(l, "Degistir", new Vector2(0f, 1f), Vector2.one, new Vector2(70f, -290f), new Vector2(-70f, -232f)), "B", -1, "FOTOĞRAFI DEĞİŞTİR", Tabela.Tone.Slate, () => PagePhoto(first), 24);
            Text nl = Tabela.Txt(l, "ADIN", 22, Tabela.Soft, TextAnchor.MiddleLeft); SetRect(Tabela.Box(nl), new Vector2(0f, 1f), Vector2.one, new Vector2(4f, -340f), new Vector2(0f, -308f)); InputField f = UIFactory.Input(UIFactory.Rect(l, "Ad", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -412f), new Vector2(0f, -344f)), "Ad", "Adını yaz", GameSettings.ProfileName, 18);
            Text note = UIFactory.Label(l, "Not", "", 21, new Color(0.45f, 0.95f, 0.58f), TextAnchor.MiddleCenter); SetRect(note.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -526f), new Vector2(0f, -494f));
            Action save = () => { string n = f.text.Trim(); if (n.Length < 2) { note.text = "Ad en az 2 harf olsun."; note.color = new Color(1f, 0.5f, 0.42f); return; } GameSettings.ProfileName = n; if (GameManager.I != null) GameManager.I.ProfileName = n; note.text = "Adın kaydedildi."; note.color = new Color(0.45f, 0.95f, 0.58f); RefreshTabela(); if (first) { ClosePage(); AskControlsFirstTime(); } };
            Tabela.Btn(UIFactory.Rect(l, "Kaydet", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -490f), new Vector2(0f, -426f)), "B", 20, first ? "BAŞLA" : "ADI KAYDET", Tabela.Tone.Yellow, save, 28);
            GameSave last = SaveSystem.HasSave ? SaveSystem.Peek(SaveSystem.Latest()) : null; Text mood = Tabela.Txt(l, "KİŞİLİK:  " + Mood(last).ToUpper(SaveSlotsUI.Tr), 28, Color.white); SetRect(Tabela.Box(mood), new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -578f), new Vector2(0f, -532f));
            Tabela.Btn(UIFactory.Rect(l, "Sifirla", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -650f), new Vector2(0f, -588f)), "B", 17, "KİŞİLİĞİ SIFIRLA", Tabela.Tone.Red, () => Ask("KİŞİLİK SIFIRLAMA", "Hikâye ve sandbox oyunlarında kişiliğin NORMAL'e döner.\nPara ve görevlerin değişmez.", "SIFIRLA", Tabela.Tone.Red, () => { ResetMood(); PageProfile(false); }), 26);
            if (first) { Text d = Para(b, "Adını yaz, fotoğrafını seç, oyuna başla.\n\nAdın arkadaşlarına online oyunda ve mesajlarda görünür. Gerçek soyadını, adresini ya da şifreni yazma.\n\nArkadaşların ve mesajların sonra burada duracak.", 28, Tabela.Soft); SetRect(d.rectTransform, new Vector2(0.42f, 0f), Vector2.one, new Vector2(0f, 0f), new Vector2(-10f, -20f)); pageBack = () => { if (string.IsNullOrEmpty(GameSettings.ProfileName)) GameSettings.ProfileName = "Leo"; ClosePage(); AskControlsFirstTime(); }; return; }

            RectTransform r = UIFactory.Rect(b, "Sag", new Vector2(0.39f, 0f), Vector2.one, Vector2.zero, Vector2.zero); Tabela.Board(r, "Zemin", Tabela.Deep); string[] tabs = { "ARKADAŞLAR", "ÇEVRİMİÇİ", "ENGELLİ" };
            for (int i = 0; i < 3; i++) { int k = i; Tabela.Btn(UIFactory.Rect(r, "Sekme", new Vector2(i / 3f, 1f), new Vector2((i + 1) / 3f, 1f), new Vector2(i == 0 ? 14f : 6f, -74f), new Vector2(i == 2 ? -14f : -6f, -14f)), "B", -1, tabs[i], tab == i && talkId == null ? Tabela.Tone.Yellow : Tabela.Tone.Slate, () => { tab = k; talkId = null; PageProfile(false); }, 26); }
            RectTransform host = UIFactory.Rect(r, "Liste", Vector2.zero, Vector2.one, new Vector2(12f, 54f), new Vector2(-12f, -88f)); friendState = UIFactory.Label(r, "Durum", "", 20, Tabela.Soft, TextAnchor.MiddleLeft); SetRect(friendState.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(24f, 10f), new Vector2(-20f, 46f));
            OnlineService svc = OnlineService.Ensure(); if (svc.Status == OnlineService.State.Off || svc.Status == OnlineService.State.Failed) svc.Connect();
            ScrollRect sr; if (talkId != null) { Talk(host); } else { RectTransform list = UIFactory.ScrollList(host, "L", out sr); People(list); }
            friendSeen = Stamp(); friendAt = 0f; pageTick = () =>
            {
                if (Time.unscaledTime < friendAt) return; friendAt = Time.unscaledTime + 0.5f; friendState.text = svc.Status == OnlineService.State.Online ? "Bağlı: " + svc.MyName + "  ·  " + svc.Players.Count + " kişi çevrimiçi" : svc.StatusText; if (Stamp() == friendSeen || typing != null && typing.isFocused && talkId == null) return;
                string keep = typing != null && talkId != null ? typing.text : null; PageProfile(false); if (keep != null && typing != null) { typing.text = keep; UIFactory.Focus(typing); }
            };
        }
        InputField typing;
        /// <summary>Changes when the list on the screen has to be drawn again.</summary>
        int Stamp() { OnlineService s = OnlineService.I; if (talkId != null) return Friends.With(talkId).Count * 3 + 1; int h = Friends.All.Count * 31 + Friends.Blocked.Count * 977 + Friends.Unread(null) * 7919; if (s != null) { h += (int)s.Status * 5; foreach (OnlinePlayer p in s.Players) h = h * 17 + (p.Id ?? "").GetHashCode(); } return h; }

        void People(RectTransform list)
        {
            OnlineService svc = OnlineService.I;
            if (tab == 0)
            {
                if (Friends.All.Count == 0) Empty(list, "Henüz arkadaşın yok.\nÇEVRİMİÇİ sekmesinden ya da online oyundayken oyuncu listesinden ekleyebilirsin.");
                List<Friends.Person> l = new List<Friends.Person>(Friends.All); l.Sort((a, c) => { int o = Friends.Online(c.id).CompareTo(Friends.Online(a.id)); return o != 0 ? o : string.Compare(a.name, c.name, StringComparison.OrdinalIgnoreCase); });
                foreach (Friends.Person p in l) { Friends.Person q = p; bool o = Friends.Online(p.id); int n = Friends.Unread(p.id); Person(list, p.name, o ? "çevrimiçi" : "çevrimdışı", o, n > 0 ? "MESAJ (" + n + ")" : "MESAJ", Tabela.Tone.Yellow, () => { talkId = q.id; talkName = q.name; PageProfile(false); }, o ? "YANINA GİT" : "SİL", () => { if (o) { GoTo(q); return; } Ask("ARKADAŞI SİL", Friends.Short(q.name) + " arkadaş listenden çıkacak.", "SİL", Tabela.Tone.Red, () => { Friends.Remove(q.id); PageProfile(false); }); }); }
            }
            else if (tab == 1)
            {
                if (svc == null || svc.Status != OnlineService.State.Online) { Empty(list, "Bağlanıyor..."); return; } if (svc.Players.Count == 0) Empty(list, "Şu an senden başka kimse yok. Arkadaşın oyunu açınca burada görünür.");
                foreach (OnlinePlayer p in svc.Players) { if (Friends.IsBlocked(p.Id)) continue; OnlinePlayer q = p; bool fr = Friends.Is(p.Id); Person(list, p.Name, fr ? "arkadaşın" : "çevrimiçi", true, fr ? "MESAJ" : "EKLE", fr ? Tabela.Tone.Yellow : Tabela.Tone.Green, () => { if (fr) { talkId = q.Id; talkName = q.Name; } else Friends.Add(q.Id, q.Name); PageProfile(false); }, "ENGELLE", () => Ask("ENGELLE", Friends.Short(q.Name) + " sana mesaj ve davet gönderemez, sesini de duymazsın.", "ENGELLE", Tabela.Tone.Red, () => { Friends.Block(q.Id, q.Name, true); PageProfile(false); })); }
            }
            else
            {
                if (Friends.Blocked.Count == 0) Empty(list, "Engellediğin kimse yok."); foreach (Friends.Person p in new List<Friends.Person>(Friends.Blocked)) { Friends.Person q = p; Person(list, p.name, "engelli", false, "ENGELİ KALDIR", Tabela.Tone.Cream, () => { Friends.Block(q.id, q.name, false); PageProfile(false); }, null, null); }
            }
        }
        /// <summary>Into the open game the friend is in; a private room or none: a word to the friend instead.</summary>
        void GoTo(Friends.Person p)
        {
            string who = Friends.Short(p.name); GameManager.I.Notify(who + " aranıyor...", UITheme.Cyan); NetSession.Ensure().FindGames((l, why) =>
            {
                if (l == null) { GameManager.I.NotifyMust(why, UITheme.Amber); return; } NetSession.OpenGame g = l.Find(x => System.Array.Exists((x.who ?? "").Split(','), y => y.Trim() == who)); if (g != null) { GameManager.I.Notify(who + " bulundu, yanına gidiliyor.", UITheme.Good); ClosePage(); OnOnline(); NetSession.I.JoinId(g.id, who); return; }
                Ask("YANINA GİT", who + " şu an açık bir oyunda değil ya da odası gizli.\nOndan davet isteyebilirsin.", "DAVET İSTE", Tabela.Tone.Yellow, () => { OnlineService.I.SendPrivate(p.id, p.name, "Beni oyununa davet eder misin?"); GameManager.I.Notify("Mesaj gönderildi: " + who, UITheme.Good); });
            });
        }
        static void Empty(RectTransform list, string s) { Text t = Para(Line(list, 130f), s, 25, Tabela.Soft, TextAnchor.MiddleCenter); t.raycastTarget = false; }
        static void Person(RectTransform list, string name, string sub, bool online, string act, Tabela.Tone tone, Action go, string second, Action go2)
        {
            RectTransform r = Line(list, 88f); Tabela.Board(r, "Z", Tabela.Navy, false); Image d = UIFactory.Img(r, "N", UIFactory.Circle, online ? new Color(0.35f, 0.92f, 0.5f) : new Color(0.4f, 0.46f, 0.56f)); SetRect(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, -9f), new Vector2(36f, 9f));
            Text n = Tabela.Txt(r, Friends.Short(name), 31, Color.white, TextAnchor.LowerLeft); Tabela.Fit(Tabela.Box(n), 52f, 38f, 390f, 8f); Text s = UIFactory.Label(r, "S", sub, 20, Tabela.Soft); Tabela.Fit(s.rectTransform, 52f, 8f, 390f, 52f);
            Vector2 c = new Vector2(1f, 0.5f); float w = second == null ? 260f : 190f; Tabela.Btn(UIFactory.Rect(r, "A", c, c, new Vector2(-14f - w - (second == null ? 0f : 176f), -28f), new Vector2(-14f - (second == null ? 0f : 176f), 32f)), "B", -1, act, tone, go, 24); if (second != null) Tabela.Btn(UIFactory.Rect(r, "C", c, c, new Vector2(-174f, -28f), new Vector2(-14f, 32f)), "B", -1, second, Tabela.Tone.Slate, go2, 22);
        }

        void Talk(RectTransform host)
        {
            Friends.Read(talkId); pageBack = () => { talkId = null; typing = null; PageProfile(false); }; Text h = Tabela.Txt(host, Friends.Short(talkName) + (Friends.Online(talkId) ? "  ·  çevrimiçi" : "  ·  çevrimdışı"), 28, Tabela.YellowC, TextAnchor.MiddleLeft); SetRect(Tabela.Box(h), new Vector2(0f, 1f), Vector2.one, new Vector2(14f, -44f), new Vector2(0f, 0f));
            ScrollRect sr; RectTransform mid = UIFactory.Rect(host, "Orta", Vector2.zero, Vector2.one, new Vector2(0f, 84f), new Vector2(0f, -50f)); RectTransform list = UIFactory.ScrollList(mid, "L", out sr); List<Friends.Line> l = Friends.With(talkId); if (l.Count == 0) Empty(list, "Henüz mesaj yok. İlk mesajı sen yaz.");
            foreach (Friends.Line m in l) { Text t = UIFactory.Label(list, "M", (m.mine ? "<color=#FFC21A>Sen</color>" : "<color=#6FE3F5>" + Friends.Short(talkName) + "</color>") + "  <color=#7D8BA3><size=18>" + new DateTime(m.at, DateTimeKind.Utc).ToLocalTime().ToString("d MMM HH:mm", SaveSlotsUI.Tr) + "</size></color>\n" + m.text.Replace("<", "‹"), 24, Color.white); t.lineSpacing = 1.1f; }
            typing = UIFactory.Input(UIFactory.Rect(host, "Yaz", Vector2.zero, new Vector2(1f, 0f), new Vector2(6f, 8f), new Vector2(-196f, 74f)), "Yaz", "Mesaj yaz", "", 200); InputField f = typing; string id = talkId, name = talkName; Action send = () => { string s = f.text.Trim(); if (s.Length == 0) return; if (OnlineService.I == null || OnlineService.I.Status != OnlineService.State.Online) { friendState.text = "Önce bağlanman lazım, birazdan dene."; return; } f.text = ""; OnlineService.I.SendPrivate(id, name, s); UIFactory.Focus(f); };
            f.onEndEdit.AddListener(s => { if (GInput.GetKeyDown(KeyCode.Return)) send(); }); Tabela.Btn(UIFactory.Rect(host, "Gonder", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-184f, 10f), new Vector2(-6f, 72f)), "B", -1, "GÖNDER", Tabela.Tone.Yellow, send, 26); Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f;
        }

        static void ResetMood()
        {
            Justice.ResetProfile(); int k = SaveSystem.Slot; foreach (int slot in new[] { SaveSystem.StorySlot, SaveSystem.SandboxSlot })
            {
                GameSave s = SaveSystem.Exists(slot) ? SaveSystem.Peek(slot) : null; if (s == null || s.progressKeys == null) continue;
                for (int i = s.progressKeys.Count - 1; i >= 0; i--) { string q = s.progressKeys[i]; if (q.StartsWith("vcProf") || q.StartsWith("vcArrests") || q.StartsWith("vcProvoke")) { s.progressKeys.RemoveAt(i); s.progressValues.RemoveAt(i); } } SaveSystem.Slot = slot; SaveSystem.Save(s);
            }
            SaveSystem.Slot = k;
        }

        void PagePhoto(bool first)
        {
            RectTransform b = Page("foto", 10, "PROFİL FOTOĞRAFI", 1240f, 760f, () => PageProfile(first)); List<string> all = new List<string> { "nomi", "kaan" }; for (int i = 0; i < MenuAvatar.Signs.Length; i++) all.Add("isaret:" + i);
            const float S = 176f; for (int i = 0; i < all.Count; i++) { string w = all[i]; Pick(b, w, i % 6 * (S + 18f), i / 6 * (S + 18f), S, first); }
            Text t = Tabela.Txt(b, "OYUNDA ÇEKTİKLERİN", 27, Tabela.YellowC, TextAnchor.MiddleLeft); SetRect(Tabela.Box(t), new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -436f), new Vector2(0f, -398f)); List<string> ph = MenuAvatar.Photos(6);
            if (ph.Count == 0) { Text n = Para(b, "Oyunda P'ye basıp fotoğraf çekince burada çıkar.", 24, Tabela.Soft); SetRect(n.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -500f), new Vector2(0f, -450f)); }
            for (int i = 0; i < ph.Count; i++) { int k = i; string p = ph[i]; Tabela.Btn(Tabela.At(b, "F", i % 3 * 392f, 446f + i / 3 * 76f, 380f, 62f), "B", -1, File.GetLastWriteTime(p).ToString("d MMMM  HH:mm", SaveSlotsUI.Tr), Tabela.Tone.Slate, () => { MenuAvatar.Mine = "foto:" + p; PageProfile(first); }, 24); }
        }
        void Pick(RectTransform b, string what, float x, float y, float s, bool first)
        {
            RectTransform c = Tabela.At(b, "Sec", x, y, s, s); if (MenuAvatar.Mine == what) { RectTransform on = Tabela.Board(c, "On", Tabela.YellowC, false); on.offsetMin = new Vector2(-6f, -6f); on.offsetMax = new Vector2(6f, 6f); }
            RawImage r = AvatarImage(c, s); MenuAvatar.Put(r, what); Image g = r.transform.parent.GetComponent<Image>(); g.raycastTarget = true; Button u = g.gameObject.AddComponent<Button>(); u.targetGraphic = g; u.onClick.AddListener(() => { if (AudioManager.I != null) AudioManager.I.UiClick(); MenuAvatar.Mine = what; PageProfile(first); }); g.gameObject.AddComponent<TabelaMark>();
        }
    }
}
