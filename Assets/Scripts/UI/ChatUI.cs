using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// Online chat panel: the city channel, private messages and the online player list, plus the microphone
    /// switch. Opens with T (PC) or the SOHBET button (phone); Escape / GERİ closes it. New messages show as HUD
    /// notices and an unread counter while the panel is closed; a small HUD line names whoever is talking.
    /// </summary>
    public class ChatUI : MonoBehaviour
    {
        public static ChatUI I;

        enum Tab { City, Private, Players, Game }

        GameObject root;
        Text statusText, peerText, micLabel, speakText, tabCity, tabPriv, tabPlayers, tabGame;
        Text inputPlaceholder;
        Image micBg;
        RectTransform list;
        ScrollRect scroll;
        InputField input;
        GameObject retryBtn, adminBtn;
        Tab tab = Tab.City;
        string peerId, peerName;
        bool dirty, autoTried, scrollToEnd;
        int unreadCity, unreadPriv;
        bool qaOpened, qaQuick; float qaAt, gameRefresh, qaLog;

        public bool IsOpen { get { return root != null && root.activeSelf; } }
        public int Unread { get { return unreadCity + unreadPriv; } }

        public void Build(Transform canvas)
        {
            I = this;
            OnlineService svc = OnlineService.Ensure();
            svc.LineAdded += OnLine;
            svc.Changed += () => dirty = true;
            NetSession.Ensure().Changed += () => dirty = true;

            bool mobile = GInput.Mobile;
            root = UIFactory.Full(canvas, "ChatRoot").gameObject;

            // dim the world behind, tap outside to close
            Image dim = root.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);
            Button outside = root.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(Close);

            // square, fully opaque background: the rounded sprite is see-through in the middle and the HUD showed through
            RectTransform panel = UIFactory.Panel(root.transform, "Panel", new Color(0.035f, 0.045f, 0.075f, 0.985f), 0f);
            if (mobile) { panel.anchorMin = new Vector2(0.08f, 0.04f); panel.anchorMax = new Vector2(0.92f, 0.86f); }
            else { panel.anchorMin = new Vector2(0.58f, 0.08f); panel.anchorMax = new Vector2(0.98f, 0.92f); }
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // eats taps so they don't close

            Text title = UIFactory.Label(panel, "Title", "ŞEHİR SOHBETİ", 30, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display);
            Stretch(title.rectTransform, 0, 1, 1, 1, new Vector2(24, -64), new Vector2(-150, -16));
            statusText = UIFactory.Label(panel, "Status", "", 18, UITheme.Muted, TextAnchor.UpperLeft);
            Stretch(statusText.rectTransform, 0, 1, 1, 1, new Vector2(24, -96), new Vector2(-150, -64));

            RectTransform close = UIFactory.Place(panel, "CloseBox", new Vector2(1, 1), new Vector2(-14, -14), new Vector2(120, 56));
            UIFactory.Button(close, "Close", "KAPAT", Close, UITheme.Bad, 20);

            RectTransform retry = UIFactory.Place(panel, "RetryBox", new Vector2(1, 1), new Vector2(-144, -14), new Vector2(170, 56));
            UIFactory.Button(retry, "Retry", "TEKRAR DENE", () => OnlineService.Ensure().Connect(), UITheme.Amber, 18);
            retryBtn = retry.gameObject;

            // only on the owner's own accounts, in an online game: the panel without the four-key shortcut (many keyboards cannot report four keys at once)
            RectTransform admin = UIFactory.Place(panel, "AdminBox", new Vector2(1, 1), new Vector2(-144, -14), new Vector2(230, 56));
            UIFactory.Button(admin, "Admin", "KONTROL PANELİ", () => { Close(); AdminPanel.Ensure().Open(); }, UITheme.Pink, 18);
            adminBtn = admin.gameObject; adminBtn.SetActive(false);

            // tabs
            float tabY = -106;
            tabCity = TabBtn(panel, "ŞEHİR", 0, tabY, () => SetTab(Tab.City));
            tabPriv = TabBtn(panel, "ÖZEL", 1, tabY, () => SetTab(Tab.Private));
            tabPlayers = TabBtn(panel, "OYUNCULAR", 2, tabY, () => SetTab(Tab.Players));
            tabGame = TabBtn(panel, "OYUN", 3, tabY, () => SetTab(Tab.Game));

            peerText = UIFactory.Label(panel, "Peer", "", 18, UITheme.Pink, TextAnchor.MiddleLeft);
            Stretch(peerText.rectTransform, 0, 1, 1, 1, new Vector2(24, -200), new Vector2(-24, -170));

            // message list
            RectTransform listBox = UIFactory.Rect(panel, "ListBox", new Vector2(0, 0), new Vector2(1, 1), new Vector2(16, 96), new Vector2(-16, -204));
            Image lb = listBox.gameObject.AddComponent<Image>();
            lb.color = new Color(0, 0, 0, 0.25f); lb.sprite = UIFactory.Rounded; lb.type = Image.Type.Sliced;
            list = UIFactory.ScrollList(listBox, "List", out scroll);
            list.GetComponent<VerticalLayoutGroup>().spacing = 4;

            // input row: [text field][GÖNDER][MİK]
            RectTransform inBox = UIFactory.Rect(panel, "InputBox", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 16), new Vector2(-330, 80));
            input = UIFactory.Input(inBox, "Input", "Mesaj yaz...", "", 200);
            inputPlaceholder = input.placeholder as Text;
            input.onEndEdit.AddListener(s =>
            {
                // Enter sends on PC; on phones the keyboard's done key sends too
                if (TouchKeyboard.Submitting || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || (input.touchScreenKeyboard != null && input.touchScreenKeyboard.status == TouchScreenKeyboard.Status.Done))
                    Send();
            });
            RectTransform sendBox = UIFactory.Rect(panel, "SendBox", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-318, 16), new Vector2(-148, 80));
            UIFactory.Button(sendBox, "Send", "GÖNDER", Send, UITheme.Good, 20);
            RectTransform micBox = UIFactory.Rect(panel, "MicBox", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-136, 16), new Vector2(-16, 80));
            Button mic = UIFactory.Button(micBox, "Mic", "MİK", () => OnlineService.Ensure().ToggleMic(), UITheme.Pink, 20);
            micLabel = UIFactory.ButtonText(mic);
            micBg = mic.GetComponent<Image>();

            // HUD line: who is talking / mic state (outside the panel, visible while playing)
            speakText = UIFactory.Label(canvas, "Speaking", "", 18, UITheme.Good, TextAnchor.UpperCenter, UITheme.Display);
            Stretch(speakText.rectTransform, 0.25f, 1, 0.75f, 1, new Vector2(0, -122), new Vector2(0, -92));

            root.SetActive(false);
            dirty = true;
        }

        // ------------------------------------------------------------------ open / close

        public void Open()
        {
            if (IsOpen) return;
            root.SetActive(true);
            if (GameManager.I != null) GameManager.I.OpenModal("chat");
            OnlineService svc = OnlineService.Ensure();
            if (svc.Status == OnlineService.State.Off || svc.Status == OnlineService.State.Failed) svc.Connect();
            ClearUnread();
            dirty = true; scrollToEnd = true;
            if (!GInput.Mobile) { input.Select(); input.ActivateInputField(); }
        }

        public void Close()
        {
            if (!IsOpen) return;
            input.DeactivateInputField();
            root.SetActive(false);
            if (GameManager.I != null) GameManager.I.CloseModal();
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        /// <summary>Opens the private tab with this player selected.</summary>
        public void StartPrivate(string id, string name)
        {
            peerId = id; peerName = name;
            if (!IsOpen) Open();
            SetTab(Tab.Private);
        }

        void SetTab(Tab t)
        {
            tab = t;
            ClearUnread();
            dirty = true; scrollToEnd = true;
        }

        void ClearUnread()
        {
            if (tab == Tab.City) unreadCity = 0;
            if (tab == Tab.Private) unreadPriv = 0;
            UpdateBadge();
        }

        void UpdateBadge()
        {
            if (TouchControls.I != null) TouchControls.I.SetChatBadge(Unread);
        }

        // ------------------------------------------------------------------ sending / receiving

        void Send()
        {
            string text = input.text;
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) { Refocus(); return; }
            if (tab == Tab.Game) { NetSession.Ensure().JoinCode(text); input.text = ""; return; }
            OnlineService svc = OnlineService.Ensure();
            if (svc.Status != OnlineService.State.Online) { svc.AddSystem("Önce bağlanman gerekiyor."); return; }
            if (tab == Tab.Private)
            {
                if (string.IsNullOrEmpty(peerId)) { svc.AddSystem("Özel mesaj için OYUNCULAR sekmesinden birini seç."); return; }
                svc.SendPrivate(peerId, peerName, text);
            }
            else svc.SendCity(text);
            input.text = "";
            scrollToEnd = true;
            Refocus();
        }

        void Refocus()
        {
            if (!GInput.Mobile && IsOpen) { input.Select(); input.ActivateInputField(); }
        }

        void OnLine(ChatLine l)
        {
            dirty = true;
            bool system = string.IsNullOrEmpty(l.FromId);
            if (l.Mine || system) { if (IsOpen) scrollToEnd = true; return; }

            bool seen = IsOpen && ((l.Private && tab == Tab.Private) || (!l.Private && tab == Tab.City));
            if (seen) { scrollToEnd = true; return; }

            if (l.Private)
            {
                unreadPriv++;
                // a reply goes back to whoever wrote last
                if (string.IsNullOrEmpty(peerId)) { peerId = l.PeerId; peerName = l.PeerName; }
            }
            else unreadCity++;
            UpdateBadge();

            if (GameManager.I != null && !IsOpen)
            {
                string body = l.Text.Length > 60 ? l.Text.Substring(0, 60) + "..." : l.Text;
                GameManager.I.Notify((l.Private ? "ÖZEL MESAJ  " : "SOHBET  ") + Esc(l.From) + ": " + Esc(body), l.Private ? UITheme.Pink : UITheme.Cyan);
                if (AudioManager.I != null) AudioManager.I.UiClick();
            }
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            GameManager g = GameManager.I;
            OnlineService svc = OnlineService.I;
            if (svc == null) return;
            // chat / voice exist only in an online game (story mode and continue have none)
            if (g == null || !g.OnlineMode)
            {
                if (IsOpen) Close();
                if (speakText.text.Length > 0) speakText.text = "";
                return;
            }

            // connect on its own the first time the city is playable
            if (!autoTried && g != null && g.Phase == GamePhase.Playing && !g.InMenu && !HasFlag("-vcNoOnline"))
            {
                autoTried = true;
                if (svc.Status == OnlineService.State.Off) svc.Connect();
            }

            // QA (-vcChat): open the panel a few seconds into play, for screenshots
            if (g != null && g.Phase == GamePhase.Playing && !qaOpened && HasFlag("-vcChat"))
            {
                if (qaAt == 0f) qaAt = Time.unscaledTime + 8f;
                else if (Time.unscaledTime > qaAt) { qaOpened = true; Open(); Debug.Log("[Chat] QA open, status=" + svc.Status + " " + svc.StatusText); }
            }

            // QA (-vcQuick): join or host an online game as soon as the chat is connected; log who is in
            if (HasFlag("-vcQuick") && svc.Status == OnlineService.State.Online)
            {
                NetSession net = NetSession.Ensure();
                // test windows never join a public game (real players): one hosts a PRIVATE game and writes its code
                // to -vcCodeOut=file, the other reads -vcCodeIn=file and joins by code
                string codeOut = Arg("-vcCodeOut="), codeIn = Arg("-vcCodeIn=");
                if (!qaQuick && net.Status == NetSession.State.None)
                {
                    if (codeOut != null) { qaQuick = true; tab = Tab.Game; net.HostPrivate(); }
                    else if (codeIn != null && System.IO.File.Exists(codeIn)) { qaQuick = true; tab = Tab.Game; net.JoinCode(System.IO.File.ReadAllText(codeIn).Trim()); }
                }
                if (codeOut != null && net.Status == NetSession.State.InSession && !string.IsNullOrEmpty(net.Code) && !qaWrote) { qaWrote = true; System.IO.File.WriteAllText(codeOut, net.Code); }
                if (Time.unscaledTime > qaLog) { qaLog = Time.unscaledTime + 5f; foreach (RemotePlayer rp in net.Remotes) if (rp != null) Debug.Log("[Net] remote " + rp.DisplayName + " at " + rp.transform.position.ToString("0") + " car=" + rp.InCar); }
            }

            // QA (-vcPassenger): ride along in the first other player's car that shows up
            if (HasFlag("-vcPassenger") && g != null && g.Player != null && g.Player.RideWith == null && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession)
            {
                RemotePlayer rc = NetSession.I.NearestRideable(g.Player.transform.position, 2000f);
                int seat = rc != null ? NetSession.I.FreeSeat(rc) : -1;
                if (seat > 0) { g.Player.StartRide(rc, seat); Debug.Log("[Net] QA riding with " + rc.DisplayName + " seat " + seat); }
            }
            if (HasFlag("-vcPassenger") && g != null && g.Player != null && g.Player.RideWith != null && Time.unscaledTime > qaLog - 0.1f && Time.unscaledTime < qaLog) { }

            // T opens the chat on PC
            if (!IsOpen && g != null && g.Phase == GamePhase.Playing && !g.IsModalOpen && !g.InCutscene && !g.PhotoModeOpen && GInput.GetKeyDown(KeyCode.T))
                Open();
            // V toggles the microphone on PC while playing (not while typing)
            if (!IsOpen && g != null && g.Phase == GamePhase.Playing && !g.PcOpen && GInput.GetKeyDown(KeyCode.V)) svc.ToggleMic();

            if (IsOpen && g != null && g.Phase != GamePhase.Playing) Close();
            if (IsOpen && g != null && !g.ChatOpen) { input.DeactivateInputField(); root.SetActive(false); }   // another screen closed the modal

            UpdateSpeak(svc, g);
            if (!IsOpen) return;
            if (tab == Tab.Game && Time.unscaledTime > gameRefresh) { gameRefresh = Time.unscaledTime + 1f; dirty = true; }
            if (dirty) { dirty = false; Rebuild(svc); }
            if (scrollToEnd)
            {
                scrollToEnd = false;
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 0f;
            }
        }

        void UpdateSpeak(OnlineService svc, GameManager g)
        {
            bool show = g != null && (g.Phase == GamePhase.Playing) && svc.Status == OnlineService.State.Online;
            string s = "";
            if (show)
            {
                string who = svc.SpeakingNames();
                if (!string.IsNullOrEmpty(who)) s = "KONUŞUYOR: " + Esc(who);
                if (svc.MicOn) s = (s.Length > 0 ? s + "     " : "") + "<color=#FF4A5C>● MİKROFON AÇIK</color>";
            }
            if (speakText.text != s) speakText.text = s;
        }

        void Rebuild(OnlineService svc)
        {
            bool online = svc.Status == OnlineService.State.Online;
            statusText.text = svc.StatusText + (online ? "  ·  " + (svc.Players.Count + 1) + " kişi şehirde  ·  sen: " + Esc(svc.MyName) : "");
            statusText.color = online ? UITheme.Good : svc.Status == OnlineService.State.Failed ? UITheme.Bad : UITheme.Muted;
            bool again = svc.Status == OnlineService.State.Failed || svc.Status == OnlineService.State.Off; retryBtn.SetActive(again); adminBtn.SetActive(!again && GameManager.I != null && GameManager.I.OnlineMode && AdminAccess.IsMe);
            micLabel.text = svc.MicOn ? "MİK AÇIK" : "MİK";
            micBg.color = svc.MicOn ? new Color(0.55f, 0.1f, 0.2f, 0.95f) : new Color(0.06f, 0.08f, 0.12f, 0.92f);

            tabCity.text = "ŞEHİR" + (unreadCity > 0 ? " (" + unreadCity + ")" : "");
            tabPriv.text = "ÖZEL" + (unreadPriv > 0 ? " (" + unreadPriv + ")" : "");
            tabPlayers.text = "OYUNCULAR (" + svc.Players.Count + ")";
            tabCity.color = tab == Tab.City ? UITheme.Cyan : UITheme.Muted;
            tabPriv.color = tab == Tab.Private ? UITheme.Cyan : UITheme.Muted;
            tabPlayers.color = tab == Tab.Players ? UITheme.Cyan : UITheme.Muted;

            peerText.color = UITheme.Pink;
            peerText.text = tab == Tab.Private
                ? (string.IsNullOrEmpty(peerId) ? "Kime: (OYUNCULAR sekmesinden birini seç)" : "Kime: " + Esc(peerName))
                : tab == Tab.Players ? "Birine dokun: özel mesaj gönder" : "";
            input.gameObject.SetActive(tab != Tab.Players);
            if (inputPlaceholder != null) inputPlaceholder.text = tab == Tab.Game ? "Oyun kodu (ör. ABC123)" : "Mesaj yaz...";
            NetSession net = NetSession.Ensure();
            tabGame.text = net.Status == NetSession.State.InSession ? "OYUN (" + net.PlayerCount + ")" : "OYUN";
            tabGame.color = tab == Tab.Game ? UITheme.Cyan : (net.Status == NetSession.State.InSession ? UITheme.Good : UITheme.Muted);
            if (tab == Tab.Game) { UIFactory.Clear(list); BuildGame(net, online); return; }

            UIFactory.Clear(list);
            if (tab == Tab.Players)
            {
                if (svc.Players.Count == 0) Row(online ? "Şu an şehirde senden başka kimse yok." : "Bağlı değilsin.", UITheme.Muted, null);
                foreach (OnlinePlayer p in svc.Players)
                {
                    OnlinePlayer pp = p;
                    Row((p.Speaking ? "<color=#4EE38E>● </color>" : "○ ") + Esc(p.Name) + "     <color=#FF2B80>MESAJ ►</color>", UITheme.White, () => StartPrivate(pp.Id, pp.Name));
                }
                return;
            }

            List<ChatLine> lines = tab == Tab.City ? svc.CityLines : svc.PrivateLines;
            int shown = 0;
            foreach (ChatLine l in lines)
            {
                if (l.Private && tab == Tab.Private && !string.IsNullOrEmpty(peerId) && l.PeerId != peerId) continue;
                shown++;
                string time = "<color=#535F73>" + l.Time.ToString("HH:mm") + "</color>  ";
                if (string.IsNullOrEmpty(l.FromId) && !l.Mine) { Row(time + "<i>" + Esc(l.Text) + "</i>", UITheme.Amber, null); continue; }
                string who = l.Mine ? "<color=#00E5FF>Sen</color>" : "<color=#FFBB40>" + Esc(l.From) + "</color>";
                if (l.Private && !l.Mine && tab == Tab.Private && string.IsNullOrEmpty(peerId))
                {
                    ChatLine ll = l;
                    Row(time + who + ": " + Esc(l.Text), UITheme.White, () => StartPrivate(ll.PeerId, ll.PeerName));
                }
                else Row(time + who + ": " + Esc(l.Text), UITheme.White, null);
            }
            if (shown == 0)
                Row(tab == Tab.City ? (online ? "Henüz mesaj yok. İlk yazan sen ol!" : svc.StatusText) : "Özel mesaj yok.", UITheme.Muted, null);
        }

        /// <summary>The OYUN tab: online game lobby (quick play, host, join by code, leave, who is in).</summary>
        void BuildGame(NetSession net, bool online)
        {
            peerText.text = "Aynı şehirde birlikte gezin, araba sürün, çatışın · en fazla " + NetSession.MaxPlayers + " kişi";
            peerText.color = UITheme.Muted;
            Row("<b>" + Esc(net.StatusText) + "</b>", net.Status == NetSession.State.InSession ? UITheme.Good : UITheme.Amber, null);
            if (!online)
            {
                Row("Online oyun için önce bağlanman gerekiyor. Yukarıdan TEKRAR DENE'ye bas.", UITheme.Muted, null);
                return;
            }
            if (net.Status == NetSession.State.Busy) { Row("Lütfen bekle...", UITheme.Muted, null); return; }

            if (net.Status != NetSession.State.InSession)
            {
                Row("<color=#4EE38E>►  HIZLI OYUN</color>   <color=#535F73>açık bir oyuna katıl, yoksa yenisini kur</color>", UITheme.White, () => net.QuickPlay());
                Row("<color=#00E5FF>►  YENİ OYUN KUR</color>   <color=#535F73>arkadaşına vereceğin bir kod alırsın</color>", UITheme.White, () => net.Host());
                Row("<color=#FFBB40>►  KODLA KATIL</color>   <color=#535F73>kodu aşağıya yaz, GÖNDER'e bas</color>", UITheme.White, () => { if (input.text.Trim().Length > 0) Send(); else if (!GInput.Mobile) { input.Select(); input.ActivateInputField(); } });
                Row("Not: her telefonda trafik, yayalar ve polis ayrı çalışır; oyuncular, araçları, ateş ve hasar paylaşılır.", UITheme.Dim, null);
                return;
            }

            Row("OYUN KODU:  <color=#00E5FF><size=34><b>" + Esc(net.Code) + "</b></size></color>   <color=#535F73>(arkadaşın OYUN > kodu yazıp katılır)</color>", UITheme.White, null);
            Row((net.IsHost ? "Kurucu sensin" : "Katılımcısın") + "  ·  " + net.PlayerCount + "/" + NetSession.MaxPlayers + " oyuncu", UITheme.Muted, null);
            Row("○ " + Esc(OnlineService.I != null ? OnlineService.I.MyName : "Sen") + "  <color=#535F73>(sen)</color>", UITheme.White, null);
            foreach (RemotePlayer rp in net.Remotes)
            {
                if (rp == null) continue;
                string where = "";
                if (GameManager.I != null && GameManager.I.Player != null)
                    where = "   <color=#535F73>" + Mathf.RoundToInt(Vector3.Distance(GameManager.I.Player.transform.position, rp.transform.position)) + " m" + (rp.InCar ? " · araçta" : "") + "</color>";
                Row("● " + Esc(rp.DisplayName) + where, UITheme.White, null);
            }
            Row("Yakınlık sesli sohbet: MİK'i aç, yanındaki oyuncular seni duyar.", UITheme.Dim, null);
            Row("<color=#FF4A5C>►  OYUNDAN AYRIL</color>", UITheme.White, () => net.Leave());
        }

        void Row(string text, Color color, Action tap)
        {
            RectTransform r = UIFactory.Rect(list, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Text t = r.gameObject.AddComponent<Text>();
            t.font = UITheme.Body; t.fontSize = GInput.Mobile ? 24 : 21; t.color = color; t.text = text;
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = tap != null;
            ContentSizeFitter f = r.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            LayoutElement le = r.gameObject.AddComponent<LayoutElement>();
            le.minHeight = tap != null ? 56 : 26;
            if (tap != null)
            {
                Button b = r.gameObject.AddComponent<Button>();
                b.targetGraphic = t;
                b.onClick.AddListener(() => tap());
            }
        }

        Text TabBtn(RectTransform panel, string label, int i, float y, Action onClick)
        {
            RectTransform box = UIFactory.Rect(panel, "Tab" + i, new Vector2(i / 4f, 1), new Vector2((i + 1) / 4f, 1), new Vector2(i == 0 ? 16 : 6, y - 56), new Vector2(i == 3 ? -16 : -6, y));
            Button b = UIFactory.Button(box, "Btn", label, onClick, UITheme.Cyan, 20);
            return UIFactory.ButtonText(b);
        }

        static void Stretch(RectTransform r, float minX, float minY, float maxX, float maxY, Vector2 offMin, Vector2 offMax)
        {
            r.anchorMin = new Vector2(minX, minY); r.anchorMax = new Vector2(maxX, maxY);
            r.offsetMin = offMin; r.offsetMax = offMax;
        }

        /// <summary>Player text is shown in a rich-text label: neutralise tags so nobody can inject colours / sizes.</summary>
        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("<", "‹").Replace(">", "›");
        }

        static bool HasFlag(string f) { return Array.IndexOf(Environment.GetCommandLineArgs(), f) >= 0; }
        static string Arg(string prefix) { foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith(prefix)) return a.Substring(prefix.Length); return null; }
        bool qaWrote;
    }
}
