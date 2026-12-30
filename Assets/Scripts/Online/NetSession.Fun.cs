using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: short text messages of the games between friends, the list of open games, and going on when the founder leaves.</summary>
    public partial class NetSession
    {
        const string MsgFun = "vc.fn", MsgFunFwd = "vc.fn2";
        public event Action<ulong, string> FunReceived;
        static NetworkDelivery FunWay(bool sure, string t) { return sure || t.Length > 480 ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.Unreliable; }

        public void SendFun(ulong to, string t, bool sure)
        {
            if (!Live || string.IsNullOrEmpty(t) || t.Length > 1500) return; if (nm.IsServer) { RouteFun(Me, to, t, sure); return; }
            using (var w = new FastBufferWriter(48 + t.Length * 4, Allocator.Temp)) { w.WriteValueSafe(to); w.WriteValueSafe(sure); w.WriteValueSafe(t); nm.CustomMessagingManager.SendNamedMessage(MsgFun, NetworkManager.ServerClientId, w, FunWay(sure, t)); }
        }
        void OnFun(ulong sender, FastBufferReader r) { if (!nm.IsServer) return; r.ReadValueSafe(out ulong to); r.ReadValueSafe(out bool sure); r.ReadValueSafe(out string t); if (t.Length <= 1500) RouteFun(sender, to, t, sure); }
        void RouteFun(ulong from, ulong to, string t, bool sure)
        {
            if (from != Me && (to == Everyone || to == Me)) Fun(from, t);
            foreach (ulong c in nm.ConnectedClientsIds)
            {
                if (c == Me || c == from || to != Everyone && to != c) continue;
                using (var w = new FastBufferWriter(48 + t.Length * 4, Allocator.Temp)) { w.WriteValueSafe(from); w.WriteValueSafe(t); nm.CustomMessagingManager.SendNamedMessage(MsgFunFwd, c, w, FunWay(sure, t)); }
            }
        }
        void OnFunFwd(ulong sender, FastBufferReader r) { if (sender != NetworkManager.ServerClientId) return; r.ReadValueSafe(out ulong from); r.ReadValueSafe(out string t); Fun(from, t); }
        void Fun(ulong from, string t) { try { if (SharedGot(from, t)) return; FunReceived?.Invoke(from, t); } catch (Exception e) { Debug.LogWarning("[Net] oyun mesaji: " + e); } }

        // ------------------------------------------------------------------ open games: joining without a code
        public class OpenGame { public string id, name, who, city, ver; public int count, max; }
        Dictionary<string, SessionProperty> Card() { return new Dictionary<string, SessionProperty> { { "who", new SessionProperty(Who()) }, { "city", new SessionProperty(NomiCity.On ? "NOMI City" : "Los Angeles") }, { "ver", new SessionProperty(GameData.Version, VisibilityPropertyOptions.Public, PropertyIndex.String1) } }; }
        string Who() { string s = OnlineService.I != null ? (OnlineService.I.MyName ?? "").Split('#')[0] : ""; foreach (RemotePlayer r in remotes.Values) if (r != null) s += ", " + r.DisplayName.Split('#')[0]; return s.Length > 160 ? s.Substring(0, 160) : s; }
        float cardAt; string cardSent = "";
        async void TickCard()
        {
            if (Time.unscaledTime < cardAt || session == null || !session.IsHost) return; cardAt = Time.unscaledTime + 8f; string now = Who() + NomiCity.On; if (now == cardSent) return; cardSent = now;
            try { IHostSession h = session.AsHost(); foreach (KeyValuePair<string, SessionProperty> k in Card()) h.SetProperty(k.Key, k.Value); await h.SavePropertiesAsync(); } catch (Exception e) { Debug.LogWarning("[Net] kart: " + e.Message); }
        }
        public async void FindGames(Action<List<OpenGame>, string> done)
        {
            OnlineService svc = OnlineService.Ensure(); if (svc.Status != OnlineService.State.Online) { done(null, "Önce bağlanman lazım, birazdan yeniden dene."); return; }
            try
            {
                QuerySessionsResults q = await MultiplayerService.Instance.QuerySessionsAsync(new QuerySessionsOptions { Count = 30 }); List<OpenGame> l = new List<OpenGame>();
                foreach (ISessionInfo s in q.Sessions)
                {
                    if (s.AvailableSlots <= 0 || s.IsLocked || s.HasPassword || s.Id == SessionId) continue; Func<string, string> p = k => { SessionProperty v; return s.Properties != null && s.Properties.TryGetValue(k, out v) && v != null ? v.Value ?? "" : ""; };
                    l.Add(new OpenGame { id = s.Id, name = s.Name ?? "Oyun", who = p("who"), city = p("city"), ver = p("ver"), max = s.MaxPlayers, count = s.MaxPlayers - s.AvailableSlots });
                }
                done(l, null);
            }
            catch (Exception e) { Debug.LogWarning("[Net] liste: " + e.Message); done(null, "Liste alınamadı: " + Friendly(e)); }
        }
        public void JoinId(string id, string name) { Run("Katılınıyor: " + name, async () => await MultiplayerService.Instance.JoinSessionByIdAsync(id)); }

        // ------------------------------------------------------------------ the founder left: the others go on
        bool moving, quitting; int moveNo, keepFlat = -1; readonly Dictionary<string, int> oldFlats = new Dictionary<string, int>(); public static bool Moving { get { return I != null && I.moving; } }
        /// <summary>The same new address for everybody who was in the old game.</summary>
        static string NextId(string id) { ulong h = 14695981039346656037UL; foreach (char c in id) { h ^= c; h *= 1099511628211UL; } return "w7" + h.ToString("x16"); }
        int FlatFor(string name) { int f; if (oldFlats.TryGetValue(name ?? "", out f) && !flatOf.ContainsValue(f)) return f; return FreeFlat(); }

        void Lost(string why)
        {
            if (moving || session == null && Status != State.InSession) return; GameManager g = GameManager.I; int order = 0, others = 0; foreach (ulong id in remotes.Keys) if (id != NetworkManager.ServerClientId) { others++; if (id < Me) order++; }
            string old = SessionId; if (quitting || !GameStarted || others == 0 && hostLeft || old.Length == 0 || IsHost && nm != null && nm.IsServer || g == null || !g.OnlineMode || g.Phase == GamePhase.Menu) { Ended(why); return; }
            oldFlats.Clear(); foreach (KeyValuePair<ulong, int> f in flatOf) if (f.Key != NetworkManager.ServerClientId) { RemotePlayer r = Find(f.Key); if (r != null) oldFlats[r.DisplayName] = f.Value; } bool priv = false; try { priv = session.IsPrivate; } catch (Exception) { }
            carry = rules; bool mine = Application.internetReachability == NetworkReachability.NotReachable; if (!hostLeft && (mine || others == 0 && !why.StartsWith("Oyun kapandı"))) { Retry(why, order, others, priv, MyFlat); return; } if (others == 0) { Ended(why); return; }
            Migrate(NextId(old), order, priv, MyFlat);
        }

        async void Migrate(string id, int order, bool priv, int flat)
        {
            moving = true; int no = ++moveNo; ISession old = session; session = null; StopMessaging(); ClearRemotes(); ClearProxies(); if (OnlineService.I != null) OnlineService.I.LeaveGameVoice(); SetStatus(State.Busy, "Kurucu çıktı, oyun taşınıyor..."); Debug.Log("[Net] tasiniyor " + id + " sira " + order);
            if (GameManager.I != null) GameManager.I.Notify("Kurucu çıktı. Oyun kapanmıyor, birazdan devam ediyoruz…", UITheme.Amber); Exception last = null;
            try { if (old != null) await old.LeaveAsync(); } catch (Exception) { }
            for (int i = 0; i < 80 && nm != null && (nm.IsListening || nm.ShutdownInProgress); i++) { if (nm.IsListening && !nm.ShutdownInProgress) nm.Shutdown(); await Task.Delay(100); }
            for (int i = 0; i < 60 && Application.internetReachability == NetworkReachability.NotReachable && no == moveNo; i++) await Task.Delay(500);
            await Task.Delay(order == 0 ? 300 : 3500 + order * 1200); ISession got = null;
            for (int t = 0; t < 4 && got == null && no == moveNo; t++) { try { EnsureNetworkManager(); got = await MultiplayerService.Instance.CreateOrJoinSessionAsync(id, Options(priv)); } catch (Exception e) { last = e; Debug.LogWarning("[Net] tasima: " + e.Message); await Task.Delay(2200); } }
            if (no != moveNo) { try { if (got != null) await got.LeaveAsync(); } catch (Exception) { } return; }
            if (got == null) { moving = false; SetStatus(State.None, "Oyun taşınamadı: " + (last != null ? Friendly(last) : "bağlantı yok")); if (GameManager.I != null) GameManager.I.Notify("ONLINE  bağlantı koptu", UITheme.Amber); return; }
            session = got; Hook(session); keepFlat = flat; StartMessaging(); GameStarted = true; cardSent = ""; moving = false; SetStatus(State.InSession, (session.IsHost ? "Oyunun yeni kurucusu sensin" : "Oyuna devam ediyorsun") + "  ·  KOD: " + session.Code);
            if (OnlineService.I != null) OnlineService.I.JoinGameVoice(session.Id); if (GameManager.I != null) GameManager.I.Notify("Oyun devam ediyor!  Yeni kod: " + session.Code, UITheme.Good);
        }
    }
}
