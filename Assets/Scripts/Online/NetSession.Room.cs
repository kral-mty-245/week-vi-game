using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: the rules the founder picks, watching without playing, inviting a friend home, the look of the own car, and coming back after a short loss of the internet.</summary>
    public partial class NetSession
    {
        // ------------------------------------------------------------------ rules of the room
        public static readonly string[] RuleNames = { "Silah yok", "Oyuncu arabaları çarpışmaz", "Hasar kapalı" };
        int rules; float ruleAt; public int Rules { get { return rules; } }
        /// <summary>What the founder ticked last time, kept on this device.</summary>
        public static int RulePick { get { return PlayerPrefs.GetInt("vc_oda_kural", 0) & 7; } set { PlayerPrefs.SetInt("vc_oda_kural", value & 7); PlayerPrefs.Save(); if (I != null && I.Live && I.nm.IsServer) { I.rules = value & 7; I.TellRules(); I.RuleNote(); } } }
        static bool Rule(int i) { return Playing && (I.rules & 1 << i) != 0; }
        public static bool NoGuns { get { return Rule(0); } }
        public static bool NoRam { get { return Rule(1); } }
        public static bool NoDamage { get { return Rule(2); } }
        public static string RuleText(int r) { string s = ""; for (int i = 0; i < RuleNames.Length; i++) if ((r & 1 << i) != 0) s += (s.Length > 0 ? ", " : "") + RuleNames[i].ToLower(SaveSlotsUI.Tr); return s.Length > 0 ? s : "kural yok"; }
        void TellRules() { ruleAt = Time.unscaledTime + 6f; SendFun(Everyone, "$R|" + rules, true); }
        void RuleNote() { if (GameManager.I != null && GameManager.I.OnlineMode) GameManager.I.Notify("Oda kuralları: " + RuleText(rules) + ".", UITheme.Cyan); }

        void TickRoom()
        {
            if (nm.IsServer) { if (carry >= 0) { PlayerPrefs.SetInt("vc_oda_kural", carry); carry = -1; } if (rules != RulePick) rules = RulePick; if (Time.unscaledTime > ruleAt) TellRules(); }
            TickWatch(); TickCar(); Garage.TickOnline();
        }

        void RoomGot(ulong from, bool host, string[] q)
        {
            RemotePlayer rp = Find(from);
            switch (q[0])
            {
                case "$R": { int r; if (host && !nm.IsServer && q.Length > 1 && int.TryParse(q[1], out r) && (r & 7) != rules) { rules = r & 7; RuleNote(); } break; }
                case "$W": if (rp != null && q.Length > 1) { bool on = q[1] == "1"; if (rp.Watching != on) { rp.SetWatching(on); if (GameManager.I != null) GameManager.I.Notify(Friends.Short(rp.DisplayName) + (on ? " şimdi izleyici." : " oyuna girdi."), UITheme.Muted); } } break;
                case "$E": if (q.Length > 2 && rp != null) HomeInvite(from, rp, (int)D(q[1]), q[2]); break;
                case "$C": if (rp != null) rp.SetLook(q); break;
                case "$Q": if (host) hostLeft = true; break;
                case "$F": if (GameManager.I != null && q.Length > 1) GameManager.I.Notify(Friends.Short(NameOf(from)) + " davetini kabul etmedi.", UITheme.Muted); break;
            }
        }
        bool hostLeft; int carry = -1; void ForgetRoom() { Garage.LeaveOnline(); hostLeft = false; rules = 0; ruleAt = 0f; carSent = ""; StopWatch(true); }

        // ------------------------------------------------------------------ the first look for a game: people with the same version come first
        async Task<ISession> Quick()
        {
            try
            {
                QuickJoinOptions same = new QuickJoinOptions { CreateSession = false, Timeout = TimeSpan.FromSeconds(4) }; same.Filters.Add(new FilterOption(FilterField.StringIndex1, GameData.Version, FilterOperation.Equal));
                ISession s = await MultiplayerService.Instance.MatchmakeSessionAsync(same, Options()); if (s != null) return s;
            }
            catch (Exception e) { Debug.Log("[Net] ayni surumde acik oyun yok: " + e.Message); }
            return await MultiplayerService.Instance.MatchmakeSessionAsync(new QuickJoinOptions { CreateSession = true, Timeout = TimeSpan.FromSeconds(4) }, Options());
        }

        // ------------------------------------------------------------------ the internet was gone for a moment
        /// <summary>For 30 seconds the same game is tried again; only then it counts as lost.</summary>
        async void Retry(string why, int order, int others, bool priv, int flat)
        {
            moving = true; int no = ++moveNo; string id = SessionId; ISession old = session; session = null; StopMessaging(); ClearRemotes(); ClearProxies(); if (OnlineService.I != null) OnlineService.I.LeaveGameVoice(); SetStatus(State.Busy, "Bağlantı koptu, yeniden deneniyor…");
            if (GameManager.I != null) GameManager.I.NotifyMust("Bağlantı koptu. 30 saniye boyunca yeniden deniyorum…", UITheme.Amber); float till = Time.realtimeSinceStartup + 30f; ISession got = null; bool gone = false; int left = 30;
            for (int i = 0; i < 80 && nm != null && (nm.IsListening || nm.ShutdownInProgress); i++) { if (nm.IsListening && !nm.ShutdownInProgress) nm.Shutdown(); await Task.Delay(100); }
            while (got == null && !gone && no == moveNo && Time.realtimeSinceStartup < till)
            {
                left = Mathf.CeilToInt(till - Time.realtimeSinceStartup); SetStatus(State.Busy, "Bağlantı koptu, yeniden deneniyor… " + left); if (Application.internetReachability == NetworkReachability.NotReachable) { await Task.Delay(1000); continue; }
                try { EnsureNetworkManager(); got = await MultiplayerService.Instance.ReconnectToSessionAsync(id, new ReconnectSessionOptions()); if (got != null && (nm == null || !nm.IsListening)) { try { await got.LeaveAsync(); } catch (Exception) { } got = null; gone = true; } }
                catch (Exception e) { string t = e.ToString(); Debug.LogWarning("[Net] yeniden: " + e.Message); if (t.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("NotFound", StringComparison.Ordinal) >= 0) gone = true; else await Task.Delay(1800); }
            }
            if (no != moveNo) { try { if (got != null) await got.LeaveAsync(); } catch (Exception) { } return; }
            if (got != null)
            {
                session = got; Hook(session); keepFlat = flat; StartMessaging(); GameStarted = true; cardSent = ""; moving = false; SetStatus(State.InSession, "Yeniden bağlandın  ·  KOD: " + session.Code); if (OnlineService.I != null) OnlineService.I.JoinGameVoice(session.Id); else OnlineService.Ensure().Connect();
                if (GameManager.I != null) GameManager.I.NotifyMust("Yeniden bağlandın, oyun devam ediyor.", UITheme.Good); return;
            }
            moving = false; if (others > 0) { session = old; Migrate(NextId(id), order, priv, flat); return; }
            try { if (old != null) await old.LeaveAsync(); } catch (Exception) { }
            SetStatus(State.None, why); if (GameManager.I != null) GameManager.I.NotifyMust("ONLINE  bağlantı geri gelmedi.", UITheme.Amber);
        }

        // ------------------------------------------------------------------ watching
        /// <summary>Ticked in the lobby: comes in only to watch.</summary>
        public static bool WatchPick; public static bool Watching { get { return I != null && I.watching; } }
        bool watching; ulong watchId; Transform wSeat, wBody; float watchAt, hideAt;
        static PlayerController Pl { get { return GameManager.I != null ? GameManager.I.Player : null; } }
        RemotePlayer NextToWatch(ulong after)
        {
            List<RemotePlayer> l = new List<RemotePlayer>(); foreach (RemotePlayer r in remotes.Values) if (r != null && r.HasState && !r.Watching) l.Add(r); if (l.Count == 0) return null; l.Sort((a, b) => a.Id.CompareTo(b.Id)); foreach (RemotePlayer r in l) if (r.Id > after) return r; return l[0];
        }
        public void StartWatch()
        {
            GameManager g = GameManager.I; if (watching || !Playing || Pl == null) return; if (OnlineFun.Busy) { g.Notify("Önce bu turu bitir.", UITheme.Amber); return; } RemotePlayer r = NextToWatch(0); if (r == null) { g.Notify("Şu an izlenecek kimse yok.", UITheme.Amber); return; }
            if (g.PhoneOpen) g.Phone.Close(); if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave(); if (Pl.RideWith != null) Pl.StopRide(); Pl.ForceExitVehicle(); if (Pl.FunSeat != null) { g.Notify("Önce buradan in.", UITheme.Amber); return; }
            if (wSeat == null) { wSeat = new GameObject("IzleyiciYeri").transform; wBody = new GameObject("IzleyiciBakis").transform; }
            watching = true; watchId = r.Id; wSeat.position = wBody.position = r.transform.position; wBody.rotation = wSeat.rotation = r.transform.rotation; if (CameraRig.Instance != null) CameraRig.Instance.FirstPerson = false; Pl.FunSeat = wSeat; Pl.FunTilt = false; Pl.FunWalk = 0f; CameraRig.Ride(wSeat, wBody, 6.5f, 2.2f); SendFun(Everyone, "$W|1", true); g.Notify("İzleyicisin. Kimse seni görmez, sana bir şey olmaz.", UITheme.Cyan);
        }
        public void StopWatch(bool quiet = false)
        {
            if (!watching) return; watching = false; WatchPick = false; CameraRig.Ride(null, null, 0f, 0f); PlayerController p = Pl; if (!quiet) SendFun(Everyone, "$W|0", true); if (p == null) return; p.RidePrompt = ""; p.FunWalk = -1f; if (p.Avatar != null) p.Avatar.SetVisible(true); p.EndRide(WorldGuard.SafeSpot(wSeat != null ? wSeat.position + wSeat.right * 2f : p.transform.position), p.transform.eulerAngles.y);
        }
        void TickWatch()
        {
            if (!watching) { if (WatchPick && Ready && Time.unscaledTime > watchAt) { watchAt = Time.unscaledTime + 2f; if (NextToWatch(0) != null && !GameManager.I.InCutscene) { WatchPick = false; StartWatch(); } } return; }
            PlayerController p = Pl; if (p == null) { watching = false; return; } if (p.FunSeat != wSeat) { p.FunSeat = wSeat; CameraRig.Ride(wSeat, wBody, 6.5f, 2.2f); }
            RemotePlayer r = Find(watchId); if (r == null || !r.HasState || r.Watching) { r = NextToWatch(watchId); if (r == null) { StopWatch(); GameManager.I.Notify("İzlenecek kimse kalmadı, oyuna girdin.", UITheme.Amber); return; } watchId = r.Id; }
            if (Time.unscaledTime > watchAt) { watchAt = Time.unscaledTime + 5f; SendFun(Everyone, "$W|1", true); } wSeat.position = wBody.position = r.transform.position; wSeat.rotation = wBody.rotation = Quaternion.Euler(0f, r.transform.eulerAngles.y, 0f); if (Time.unscaledTime > hideAt) { hideAt = Time.unscaledTime + 0.4f; if (p.Avatar != null) p.Avatar.SetVisible(false); }
            p.RidePrompt = "İzlenen: " + Friends.Short(r.DisplayName) + "   ·   [E]  Sıradaki   ·   [F]  Oyuna gir"; if (!GameManager.I.CanControl) return;
            if (GInput.GetKeyDown(KeyCode.E)) { RemotePlayer n = NextToWatch(watchId); if (n != null) watchId = n.Id; } else if (GInput.GetKeyDown(KeyCode.F)) StopWatch();
        }

        // ------------------------------------------------------------------ come to my home
        /// <summary>Everybody stands in the same home of the city, so friends see each other in it.</summary>
        public void InviteHome(ulong to) { int p = CityPlus.Place; if (!Playing || p != 0 && p != 2) return; SendFun(to, "$E|" + p + "|ev", true); GameManager.I.Notify("Eve davet gönderildi.", UITheme.Cyan); }
        void HomeInvite(ulong from, RemotePlayer rp, int place, string what)
        {
            if (GameManager.I == null || place != 0 && place != 2 || Friends.Blocked.Exists(b => b.name == rp.DisplayName)) return; string who = Friends.Short(rp.DisplayName);
            InviteCard.Show("ev" + from, who + " seni evine çağırıyor", place == 2 ? "4+1 ev, NOMI City" : "3+1 ev, Los Angeles", () => { string no = CityPlus.Place != place ? "O şu an başka şehirde." : BigHome.Visit(); if (no != null) GameManager.I.Notify(no, UITheme.Amber); }, () => SendFun(from, "$F|ev", true));
        }

        // ------------------------------------------------------------------ the others see the paint, the light under the car and the number plate
        string carSent = ""; float carAt;
        void TickCar()
        {
            if (Time.unscaledTime < carAt || Pl == null) return; carAt = Time.unscaledTime + 1.2f; Vehicle v = Pl.CurrentVehicle; if (v == null || v.def == null) { carSent = ""; return; } CarExtras x = v.extras;
            string t = "$C|" + v.def.id + "|" + Hex(v.CurrentPaint) + "|" + Hex(v.NeonColor) + "|" + (x != null ? x.film : 0) + "|" + (x != null ? CarExtras.CleanPlate(x.plate) : ""); if (t == carSent && Time.unscaledTime < carAgain) return; carSent = t; carAgain = Time.unscaledTime + 9f; SendFun(Everyone, t, true);
        }
        float carAgain; static string Hex(Color c) { return c.a <= 0f ? "" : ColorUtility.ToHtmlStringRGB(c); }
    }
}
