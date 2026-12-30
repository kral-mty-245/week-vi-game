using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Main menu > ONLINE: a small lobby before the online game. HIZLI OYUN joins an open game (or opens one) but stays
    /// here; friends can be invited (private message + phone notification) or join with the code; the host presses
    /// BAŞLAT and everyone (and anyone joining later) starts at home with the same money, health and no stars.
    /// </summary>
    public class OnlineLobbyUI : MonoBehaviour
    {
        GameObject root;
        Text status, players, codeText, inviteText;
        Button linkBtn;
        InputField codeInput;
        Button startBtn, inviteJoinBtn, modeBtn; readonly Button[] ruleBtn = new Button[4];
        RectTransform friendsList;
        GameObject friendsPanel;
        string inviteCode;
        float refresh;
        bool qaHosted, qaJoined, qaWrote, qaBegun;

        public bool IsOpen { get { return root != null && root.activeSelf; } }

        public void Build(Transform parent)
        {
            root = UIFactory.Full(parent, "OnlineLobby").gameObject;
            Image dim = root.AddComponent<Image>();
            dim.color = Tabela.On ? new Color(0.045f, 0.075f, 0.135f, 1f) : new Color(0.01f, 0.02f, 0.04f, 0.94f);

            Text title = UIFactory.Label(root.transform, "Title", "ONLINE LOBİ", 46, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            Rect(title.rectTransform, 0, 1, 1, 1, new Vector2(80, -110), new Vector2(-80, -40));
            status = UIFactory.Label(root.transform, "Status", "", 22, UITheme.Muted, TextAnchor.UpperLeft);
            Rect(status.rectTransform, 0, 1, 1, 1, new Vector2(82, -160), new Vector2(-80, -112));
            codeText = UIFactory.Label(root.transform, "Code", "", 30, UITheme.Amber, TextAnchor.UpperLeft, UITheme.Display);
            Rect(codeText.rectTransform, 0, 1, 1, 1, new Vector2(82, -210), new Vector2(-80, -165));

            // left column: actions
            float y = -250;
            Btn("HIZLI OYUN  ·  açık oyuna katıl, yoksa kur", () => NetSession.Ensure().QuickPlay(), UITheme.Good, y); y -= 67;
            Btn("YENİ OYUN KUR  ·  arkadaşlarına kod ver", () => NetSession.Ensure().Host(), UITheme.Cyan, y); y -= 67;
            RectTransform inBox = UIFactory.Rect(root.transform, "CodeBox", new Vector2(0, 1), new Vector2(0, 1), new Vector2(80, y - 60), new Vector2(380, y));
            codeInput = UIFactory.Input(inBox, "CodeInput", "KOD", "", 8);
            codeInput.characterValidation = InputField.CharacterValidation.Alphanumeric;
            RectTransform joinBox = UIFactory.Rect(root.transform, "JoinBox", new Vector2(0, 1), new Vector2(0, 1), new Vector2(392, y - 60), new Vector2(700, y));
            UIFactory.Button(joinBox, "Join", "KODLA KATIL", () => NetSession.Ensure().JoinCode(codeInput.text), UITheme.Amber, 22);
            y -= 67;
            Btn("AÇIK OYUNLAR  ·  kodsuz katıl", ShowGames, UITheme.Good, y); y -= 67;
            linkBtn = Btn("DAVET LİNKİ  ·  kopyala / paylaş", () => { NetSession n = NetSession.Ensure(); if (n.Status == NetSession.State.InSession) InviteLinks.Share(n.Code); }, UITheme.Pink, y); y -= 67;
            Btn("ARKADAŞINI DAVET ET", ToggleFriends, UITheme.Pink, y); y -= 67;
            modeBtn = Btn("OYUN TÜRÜ: SERBEST", () => { OnlineFun.LobbyPick = (OnlineFun.LobbyPick + 1) % OnlineFun.LobbyNames.Length; refresh = 0f; }, UITheme.Violet, y); y -= 67;
            startBtn = Btn("BAŞLAT", () => NetSession.Ensure().BeginGame(), UITheme.Good, y); y -= 67;
            Btn("OYUNDAN AYRIL", () => NetSession.Ensure().Leave(), UITheme.Bad, y); y -= 67;
            Btn("GERİ", Close, UITheme.Muted, y);

            inviteText = UIFactory.Label(root.transform, "Invite", "", 22, UITheme.Pink, TextAnchor.MiddleLeft, UITheme.Display);
            Rect(inviteText.rectTransform, 0, 0, 0, 0, new Vector2(80, 40), new Vector2(760, 100));
            RectTransform ij = UIFactory.Rect(root.transform, "InviteJoin", new Vector2(0, 0), new Vector2(0, 0), new Vector2(780, 40), new Vector2(1000, 100));
            inviteJoinBtn = UIFactory.Button(ij, "InviteJoin", "KATIL", () => { if (!string.IsNullOrEmpty(inviteCode)) NetSession.Ensure().JoinCode(inviteCode); }, UITheme.Pink, 22);

            // right column: players in this game
            RectTransform pp = UIFactory.Panel(root.transform, "Players", new Color(0.05f, 0.07f, 0.1f, 0.95f), 14f);
            pp.anchorMin = new Vector2(0.5f, 0.12f); pp.anchorMax = new Vector2(0.95f, 0.78f); pp.offsetMin = pp.offsetMax = Vector2.zero;
            players = UIFactory.Label(pp, "List", "", 24, UITheme.White, TextAnchor.UpperLeft);
            players.rectTransform.offsetMin = new Vector2(26, 20); players.rectTransform.offsetMax = new Vector2(-26, -20);

            // 7.11: the rules of the room (only the founder changes them) and coming in to watch
            for (int i = 0; i < 4; i++) { int k = i; float w = 0.45f / 4f; RectTransform rb = UIFactory.Rect(root.transform, "Kural", new Vector2(0.5f + w * i, 0.795f), new Vector2(0.5f + w * (i + 1), 0.855f), new Vector2(3, 0), new Vector2(-3, 0)); ruleBtn[i] = UIFactory.Button(rb, "K", "", () => { if (k == 3) NetSession.WatchPick = !NetSession.WatchPick; else NetSession.RulePick ^= 1 << k; refresh = 0f; }, UITheme.Violet, 17); }

            // invite list (online friends in the city chat)
            RectTransform fp = UIFactory.Panel(root.transform, "Friends", new Color(0.07f, 0.04f, 0.08f, 0.98f), 14f);
            fp.anchorMin = new Vector2(0.5f, 0.12f); fp.anchorMax = new Vector2(0.95f, 0.78f); fp.offsetMin = fp.offsetMax = Vector2.zero;
            ScrollRect sr;
            friendsList = UIFactory.ScrollList(fp, "FriendList", out sr);
            friendsPanel = fp.gameObject;
            friendsPanel.SetActive(false);

            root.SetActive(false);
        }

        Button Btn(string label, Action a, Color c, float y)
        {
            RectTransform box = UIFactory.Rect(root.transform, "Btn", new Vector2(0, 1), new Vector2(0, 1), new Vector2(80, y - 60), new Vector2(700, y));
            return UIFactory.Button(box, "B", label, a, c, 22);
        }

        static void Rect(RectTransform r, float a, float b, float c, float d, Vector2 omin, Vector2 omax)
        {
            r.anchorMin = new Vector2(a, b); r.anchorMax = new Vector2(c, d); r.offsetMin = omin; r.offsetMax = omax;
        }

        public void Open()
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling(); if (Tabela.On) transform.SetAsLastSibling();
            OnlineService svc = OnlineService.Ensure();
            if (svc.Status == OnlineService.State.Off || svc.Status == OnlineService.State.Failed) svc.Connect();
            refresh = 0f;
        }

        public void Close()
        {
            friendsPanel.SetActive(false);
            root.SetActive(false);
        }

        /// <summary>7.7: every open game with the people in it; a tap joins without a code.</summary>
        void ShowGames()
        {
            if (friendsPanel.activeSelf) { friendsPanel.SetActive(false); return; } friendsPanel.SetActive(true); UIFactory.Clear(friendsList); Row("Açık oyunlar aranıyor…", null);
            NetSession.Ensure().FindGames((l, why) =>
            {
                if (friendsPanel == null || !friendsPanel.activeSelf) return; UIFactory.Clear(friendsList); if (l == null) { Row(why, null); return; } if (l.Count == 0) { Row("Şu an açık oyun yok. YENİ OYUN KUR'a bas, arkadaşların burada görür.", null); return; }
                Row("Katılmak için birine dokun:", null); foreach (NetSession.OpenGame g in l) { NetSession.OpenGame o = g; string v = NetSession.CompareVersion(o.ver) == 0 ? "" : "  <color=#FFB020>sürüm " + (o.ver.Length > 0 ? o.ver : "eski") + "</color>"; Row("►  " + o.name + "   " + o.count + "/" + o.max + (o.city.Length > 0 ? "   " + o.city : "") + v + (o.who.Length > 0 ? "\n<color=#8FA0B8>" + o.who + "</color>" : ""), () => { friendsPanel.SetActive(false); NetSession.Ensure().JoinId(o.id, o.name); }); }
            });
        }

        void ToggleFriends()
        {
            friendsPanel.SetActive(!friendsPanel.activeSelf);
            if (friendsPanel.activeSelf) BuildFriends();
        }

        void BuildFriends()
        {
            UIFactory.Clear(friendsList); List<Friends.Person> away = new List<Friends.Person>();
            OnlineService svc = OnlineService.I;
            NetSession net = NetSession.Ensure();
            if (net.Status != NetSession.State.InSession) { Row("Önce bir oyun kur ya da HIZLI OYUN'a bas, sonra davet et.", null); return; }
            foreach (Friends.Person fr in Friends.All) if (!Friends.Online(fr.id)) { Friends.Person q = fr; away.Add(q); }
            if (away.Count == 0 && (svc == null || svc.Players.Count == 0)) { Row("Şu an çevrimiçi kimse yok. Arkadaşın oyunu açınca burada görünür.\nYa da kodu söyle: " + net.Code, null); return; }
            Row("Davet etmek için birine dokun (mesaj + telefon bildirimi gider):", null);
            foreach (OnlinePlayer p in svc.Players)
            {
                OnlinePlayer pp = p;
                Row("►  " + p.Name, () =>
                {
                    svc.SendPrivate(pp.Id, pp.Name, "[DAVET] Online oyuna gel! KOD: " + net.Code + "  " + InviteLinks.LinkFor(net.Code));
                    svc.AddSystem(pp.Name + " davet edildi.");
                    friendsPanel.SetActive(false);
                });
            }
            if (away.Count > 0) Row("Lobide olmayan arkadaşların (tek başına oynuyorsa davet yine çıkar):", null);
            foreach (Friends.Person f in away) { Friends.Person q = f; Row("►  " + Friends.Short(f.name), () => { svc.SendPrivate(q.id, q.name, "[DAVET] Online oyuna gel! KOD: " + net.Code + "  " + InviteLinks.LinkFor(net.Code)); svc.AddSystem(Friends.Short(q.name) + " davet edildi."); friendsPanel.SetActive(false); }); }
        }

        void Row(string text, Action tap)
        {
            RectTransform r = UIFactory.Rect(friendsList, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text t = r.gameObject.AddComponent<Text>();
            t.font = UITheme.Body; t.fontSize = 24; t.color = tap != null ? UITheme.White : UITheme.Muted; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = tap != null;
            r.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            r.gameObject.AddComponent<LayoutElement>().minHeight = tap != null ? 58 : 30;
            if (tap != null) { Button b = r.gameObject.AddComponent<Button>(); b.targetGraphic = t; b.onClick.AddListener(() => tap()); }
        }

        void Update()
        {
            if (!IsOpen) return;
            QaDrive();
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = 0.4f;
            OnlineService svc = OnlineService.Ensure();
            NetSession net = NetSession.Ensure();
            bool online = svc.Status == OnlineService.State.Online;
            bool inGame = net.Status == NetSession.State.InSession;
            status.text = online ? (inGame ? net.StatusText : "Bağlı · " + svc.MyName + "  ·  bir oyun kur ya da katıl") : svc.StatusText;
            codeText.text = inGame ? "OYUN KODU:  " + net.Code + (net.IsHost ? "   (kurucu sensin)" : "") : "";
            startBtn.interactable = inGame && net.IsHost; modeBtn.interactable = !inGame || net.IsHost; UIFactory.ButtonText(modeBtn).text = "OYUN TÜRÜ:  " + OnlineFun.LobbyNames[OnlineFun.LobbyPick];
            if (linkBtn != null) linkBtn.interactable = inGame; int rl = inGame && !net.IsHost ? net.Rules : NetSession.RulePick; for (int i = 0; i < 4; i++) { bool on = i == 3 ? NetSession.WatchPick : (rl & 1 << i) != 0; ruleBtn[i].interactable = i == 3 || !inGame || net.IsHost; UIFactory.ButtonText(ruleBtn[i]).text = (on ? "✓ " : "") + (i == 3 ? "İZLEYİCİ GİR" : i == 1 ? "ÇARPMA YOK" : NetSession.RuleNames[i].ToUpper(SaveSlotsUI.Tr)); }
            UIFactory.ButtonText(startBtn).text = !inGame ? "BAŞLAT" : net.IsHost ? "BAŞLAT  ·  herkes evde başlar" : "BAŞLAT  ·  kurucu başlatacak";

            string list = "<color=#00E5FF>OYUNCULAR</color>  " + (inGame ? net.PlayerCount + "/" + NetSession.MaxPlayers : "") + "\n\n";
            if (inGame)
            {
                list += "●  " + svc.MyName + "  <color=#535F73>(sen" + (net.MyFlat >= 0 ? " · daire " + (net.MyFlat + 1) : "") + ")</color>\n";
                foreach (RemotePlayer rp in net.Remotes)
                    if (rp != null) { int fl = net.FlatOf(rp.Id); list += "●  " + rp.DisplayName + (NetSession.CompareVersion(net.VersionOf(rp.Id)) < 0 ? "  <color=#FFB020>sürümü eski" + (net.VersionOf(rp.Id).Length > 0 ? " (" + net.VersionOf(rp.Id) + ")" : "") + ", güncellesin</color>" : "") + (fl >= 0 ? "  <color=#535F73>daire " + (fl + 1) + "</color>" : "") + "\n"; }
                list += "\n<color=#535F73>Biri katılınca lobide kalırsınız. Kurucu BAŞLAT'a basınca herkes kendi dairesinde aynı para ve canla, yıldızsız başlar.</color>";
            }
            else list += "<color=#535F73>Henüz bir oyunda değilsin.</color>";
            players.text = list;

            // latest invite from a friend (private message starting with [DAVET])
            inviteCode = null;
            for (int i = svc.PrivateLines.Count - 1; i >= 0; i--)
            {
                ChatLine l = svc.PrivateLines[i];
                if (l.Mine || l.Text == null || !l.Text.StartsWith("[DAVET]")) continue;
                int k = l.Text.IndexOf("KOD: ");
                if (k >= 0) { string c = l.Text.Substring(k + 5).Trim(); int sp = c.IndexOf(' '); inviteCode = sp > 0 ? c.Substring(0, sp) : c; }
                inviteText.text = l.From + " seni oyununa davet etti  ·  " + inviteCode;
                break;
            }
            bool showInvite = !string.IsNullOrEmpty(inviteCode) && (!inGame || net.Code != inviteCode);
            inviteText.gameObject.SetActive(showInvite);
            inviteJoinBtn.gameObject.SetActive(showInvite);
        }

        /// <summary>QA: -vcCodeOut=file hosts a private game and starts it once someone joined; -vcCodeIn=file joins it.</summary>
        void QaDrive()
        {
            string codeOut = Arg("-vcCodeOut="), codeIn = Arg("-vcCodeIn=");
            if (codeOut == null && codeIn == null) return;
            OnlineService svc = OnlineService.Ensure();
            NetSession net = NetSession.Ensure();
            if (svc.Status != OnlineService.State.Online) return;
            if (codeOut != null)
            {
                if (!qaHosted && net.Status == NetSession.State.None) { qaHosted = true; net.HostPrivate(); }
                if (!qaWrote && net.Status == NetSession.State.InSession && !string.IsNullOrEmpty(net.Code)) { qaWrote = true; System.IO.File.WriteAllText(codeOut, net.Code); }
                int count = 0; foreach (RemotePlayer rp in net.Remotes) if (rp != null) count++;
                if (!qaBegun && (count > 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-vcSolo") >= 0)) { net.BeginGame(); qaBegun = net.GameStarted; }
            }
            else if (!qaJoined && net.Status == NetSession.State.None && System.IO.File.Exists(codeIn))
            {
                qaJoined = true; net.JoinCode(System.IO.File.ReadAllText(codeIn).Trim());
            }
        }

        static string Arg(string prefix) { foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith(prefix)) return a.Substring(prefix.Length); return null; }
    }
}
