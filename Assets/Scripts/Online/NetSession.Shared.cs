using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.11: money, personality, level, stars and clock are the same for everybody in an online game.
    /// The founder's game holds the purse. Everybody tells it how much they have added or taken since they came in (a running sum, so
    /// nothing is counted twice or lost), and gets back the total together with the part of their own sum that is already in it.
    /// Stars: everybody says how hard the police are after them; the highest number counts for all, so all of them have to get away.
    /// </summary>
    public partial class NetSession
    {
        const int Vals = 3; static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly double[] shown = new double[Vals], cum = new double[Vals]; readonly Dictionary<ulong, double[]> acked = new Dictionary<ulong, double[]>(); readonly Dictionary<ulong, int> votes = new Dictionary<ulong, int>();
        bool joined, sharedDirty; int vote, stars, lastStars; float shareAt, tellAt, lastTod = -1f, yearAt; static bool applyingShared; double tell;

        /// <summary>The purse and the stars are common right now.</summary>
        public static bool Common { get { return I != null && I.joined && Playing; } }
        /// <summary>The stars this player alone would have.</summary>
        public static int MyStars { get { return I != null ? I.vote : 0; } }

        static double ReadVal(int i)
        {
            GameManager g = GameManager.I; if (i == 0) return g.Money; if (i == 1) return Justice.ProfileValue; double n = g.Level - 1; return 500.0 * n + 175.0 * n * (n - 1) + g.Xp;
        }
        static void WriteVal(int i, double v)
        {
            GameManager g = GameManager.I;
            if (i == 0) { float d = (float)(v - g.Money); if (Mathf.Abs(d) > 0.001f) g.AddMoney(d, false); }
            else if (i == 1) Justice.SetShared((float)v);
            else { int lv = 1, x = Mathf.Max(0, (int)Math.Round(v)); while (x >= g.XpForNextLevel(lv) && lv < 500) { x -= g.XpForNextLevel(lv); lv++; } g.SetLevel(lv, x); }
        }

        void ForgetShared() { joined = false; sharedDirty = false; acked.Clear(); votes.Clear(); stars = lastStars = 0; lastTod = -1f; tell = 0; for (int i = 0; i < Vals; i++) cum[i] = 0; }
        static bool Ready { get { GameManager g = GameManager.I; return Playing && g.Player != null && (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Paused || g.Phase == GamePhase.Dead); } }

        /// <summary>What this player earned or spent since the last look.</summary>
        void Absorb()
        {
            for (int i = 0; i < Vals; i++) { double now = ReadVal(i), d = now - shown[i]; if (Math.Abs(d) < 0.0005) continue; cum[i] += d; shown[i] = now; sharedDirty = true; if (i == 0) tell += d; }
        }

        void TickShared()
        {
            if (!Ready) { if (joined && !Playing) { joined = false; vote = 0; stars = lastStars = 0; } return; }
            if (nm.IsServer && !joined) { for (int i = 0; i < Vals; i++) shown[i] = ReadVal(i); joined = true; vote = GameManager.I.Wanted; sharedDirty = true; Welcome(); }
            if (!joined) return; Absorb(); Clock(); shareAt -= Time.unscaledDeltaTime;
            if (nm.IsServer)
            {
                if (Math.Abs(tell) >= 100 && Time.unscaledTime > tellAt) { tellAt = Time.unscaledTime + 1.2f; SendFun(Everyone, "$N|" + tell.ToString("0", Inv), true); tell = 0; }
                if (sharedDirty || shareAt <= 0f) { if (shareAt > 1.85f) return; sharedDirty = false; shareAt = 2f; Count(); foreach (ulong c in nm.ConnectedClientsIds) if (c != Me) SendPurse(c); }
            }
            else
            {
                if (Math.Abs(tell) >= 100 && Time.unscaledTime > tellAt) { tellAt = Time.unscaledTime + 1.2f; SendFun(Everyone, "$N|" + tell.ToString("0", Inv), true); tell = 0; }
                if (sharedDirty && shareAt < 1.85f || shareAt <= 0f) { sharedDirty = false; shareAt = 2f; SendFun(NetworkManager.ServerClientId, "$D|" + S(cum[0]) + "|" + S(cum[1]) + "|" + S(cum[2]) + "|" + vote, true); }
            }
        }
        static string S(double v) { return v.ToString("0.###", Inv); }
        static double D(string s) { double v; return double.TryParse(s, NumberStyles.Float, Inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : 0; }

        void SendPurse(ulong to)
        {
            double[] a; if (!acked.TryGetValue(to, out a)) acked[to] = a = new double[Vals]; string t = "$M"; for (int i = 0; i < Vals; i++) t += "|" + S(shown[i]); for (int i = 0; i < Vals; i++) t += "|" + S(a[i]); SendFun(to, t + "|" + stars, true);
        }
        void Welcome() { Debug.Log("[Ortak] para, kişilik, seviye, yıldız ve saat ortak"); GameManager.I.Notify("Bu oyunda para, yıldız, kişilik ve saat herkes için ortak.", UITheme.Cyan); }

        /// <summary>True = the message was one of ours.</summary>
        bool SharedGot(ulong from, string t)
        {
            if (t.Length < 2 || t[0] != '$') return false; string[] q = t.Split('|'); bool host = from == NetworkManager.ServerClientId;
            if (q[0] == "$D" && nm.IsServer && q.Length >= 5 && joined && Ready)
            {
                double[] a; if (!acked.TryGetValue(from, out a)) acked[from] = a = new double[Vals]; Absorb();
                for (int i = 0; i < Vals; i++) { double c = D(q[1 + i]), d = c - a[i]; a[i] = c; if (Math.Abs(d) < 0.0005) continue; double cap = i == 0 ? 2000000 : i == 1 ? 60 : 20000; WriteVal(i, ReadVal(i) + Math.Max(-cap, Math.Min(cap, d))); shown[i] = ReadVal(i); sharedDirty = true; }
                int v = Mathf.Clamp((int)D(q[4]), 0, 5), old; votes.TryGetValue(from, out old); votes[from] = v; if (old != v) sharedDirty = true; return true;
            }
            if (q[0] == "$M" && host && !nm.IsServer && q.Length >= 8)
            {
                if (!Ready) return true; if (!joined) { for (int i = 0; i < Vals; i++) { cum[i] = D(q[4 + i]); shown[i] = ReadVal(i); } joined = true; vote = 0; Welcome(); }
                Absorb(); for (int i = 0; i < Vals; i++) { WriteVal(i, D(q[1 + i]) + cum[i] - D(q[4 + i])); shown[i] = ReadVal(i); } stars = Mathf.Clamp((int)D(q[7]), 0, 5); PutStars(); return true;
            }
            if (q[0] == "$N" && q.Length > 1) { if (Common) { double d = D(q[1]); if (Math.Abs(d) >= 100 && Math.Abs(d) < 1e8) GameManager.I.Notify(NameOf(from).Split('#')[0] + (d > 0 ? " kasaya " + UIFactory.Money((float)d) + " kattı." : " kasadan " + UIFactory.Money((float)-d) + " harcadı."), d > 0 ? UITheme.Good : UITheme.Muted); } return true; }
            if (q[0] == "$T" && nm.IsServer && q.Length > 1) { DayNightCycle dn = GameManager.I != null ? GameManager.I.DayNight : null; if (dn != null && Ready) { dn.TimeOfDay = Mathf.Repeat((float)D(q[1]), 24f); lastTod = dn.TimeOfDay; TodToAll(); GameManager.I.Notify(NameOf(from).Split('#')[0] + " zamanı ilerletti.", UITheme.Muted); } return true; }
            if (q[0] == "$Y" && host) { if (WinterFun.I != null && q.Length > 1) WinterFun.I.NewYearAt(D(q[1])); return true; }
            RoomGot(from, host, q); return true;
        }

        // ------------------------------------------------------------------ stars
        void Count() { int m = vote; foreach (KeyValuePair<ulong, int> v in votes) if (v.Value > m && nm.ConnectedClientsIds.ContainsId(v.Key)) m = v.Value; stars = m; PutStars(); }
        void PutStars()
        {
            int n = Mathf.Max(stars, vote); if (n == lastStars) return; bool free = n == 0 && lastStars > 0; lastStars = n; applyingShared = true; try { GameManager.I.SetWanted(n, true); } finally { applyingShared = false; } if (free) GameManager.I.Notify("Hepiniz polisi atlattınız!", UITheme.Good);
        }
        /// <summary>Every change of the stars comes through here: this player's own number is told to the others, and the highest of all is what counts.</summary>
        public static int Stars(int want)
        {
            if (applyingShared || !Common) return want; NetSession n = I; if (n.vote != want) { n.vote = want; n.sharedDirty = true; } int m = want;
            if (n.nm.IsServer) { foreach (KeyValuePair<ulong, int> v in n.votes) if (v.Value > m) m = v.Value; n.stars = m; } else if (want < n.stars) m = n.stars;
            n.lastStars = m; return m;
        }
        /// <summary>The police see this player too: now they are after them as well.</summary>
        public static void SeenByPolice() { if (!Common) return; int w = GameManager.I.Wanted; if (I.vote >= w) return; I.vote = w; I.sharedDirty = true; }

        // ------------------------------------------------------------------ the clock (the weather already follows the world clock)
        void TodToAll() { foreach (ulong c in nm.ConnectedClientsIds) if (c != Me) SendTodTo(c); todTimer = 3f; }
        void Clock()
        {
            DayNightCycle dn = GameManager.I.DayNight; if (dn != null)
            {
                float t = dn.TimeOfDay, jump = lastTod < 0f ? 0f : Mathf.Abs(Mathf.DeltaAngle(t * 15f, lastTod * 15f)) / 15f; lastTod = t; if (jump > 0.3f) { if (nm.IsServer) TodToAll(); else SendFun(NetworkManager.ServerClientId, "$T|" + S(t), true); }   // somebody slept
            }
            // New Year: the founder's midnight counts for everybody, on the common clock
            DateTime n = DateTime.Now; if (!nm.IsServer || n.Month != 12 || n.Day != 31 || n.Hour < 22 || Time.unscaledTime < yearAt) return; yearAt = Time.unscaledTime + 20f; SendFun(Everyone, "$Y|" + S(Now + (new DateTime(n.Year + 1, 1, 1) - n).TotalSeconds), true);
        }
    }

    static class NetIds { public static bool ContainsId(this IReadOnlyList<ulong> l, ulong id) { for (int i = 0; i < l.Count; i++) if (l[i] == id) return true; return false; } }
}
