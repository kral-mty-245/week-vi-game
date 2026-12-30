using System;
using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: an invitation that comes as a private message becomes a card with KABUL ET / REDDET, in the menu and while playing.</summary>
    public static class Invites
    {
        const string No = "[DAVET-RED]"; const string Seen = "vc_online_once";
        /// <summary>The code in "[DAVET] Online oyuna gel! KOD: ABC123  link" (null = no invitation).</summary>
        public static string CodeIn(string t)
        {
            if (t == null || !t.StartsWith("[DAVET]")) return null; int k = t.IndexOf("KOD: "); if (k < 0) return null; string s = ""; foreach (char c in t.Substring(k + 5).Trim()) { if (c < 128 && char.IsLetterOrDigit(c)) s += char.ToUpperInvariant(c); else break; } return s.Length >= 4 && s.Length <= 12 ? s : null;
        }
        /// <summary>Looks at every private message; true = it was only a signal and does not belong in the chat.</summary>
        public static bool Got(ChatLine l)
        {
            if (l == null || !l.Private || l.Mine || l.Text == null) return false; if (Friends.IsBlocked(l.FromId)) return true; string who = Friends.Short(l.From);
            if (l.Text.StartsWith(No)) { if (GameManager.I != null) GameManager.I.Notify(who + " davetini kabul etmedi.", UITheme.Muted); return true; }
            string code = CodeIn(l.Text); if (code == null || (DateTime.Now - l.Time).TotalMinutes > 10) return false; NetSession n = NetSession.I; if (n != null && n.Status == NetSession.State.InSession && n.Code == code) return false;
            string id = l.FromId, name = l.From; InviteCard.Show("davet" + id, who + " seni online oyuna çağırıyor", "Oda kodu: " + code, () => InviteLinks.Accept(code), () => { if (OnlineService.I != null) OnlineService.I.SendSignal(id, No + " Şu an gelemiyorum."); }); return false;
        }
        /// <summary>Whoever has played online before is reachable for invitations while playing alone too.</summary>
        public static void Remember() { if (PlayerPrefs.GetInt(Seen, 0) == 0) { PlayerPrefs.SetInt(Seen, 1); PlayerPrefs.Save(); } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (PlayerPrefs.GetInt(Seen, 0) == 0) return; foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("-vc")) return;
            GameObject g = new GameObject("DavetBekle"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<InviteWait>();
        }
    }
    public class InviteWait : MonoBehaviour
    {
        IEnumerator Start() { yield return new WaitForSecondsRealtime(12f); if (OnlineService.Ensure().Status == OnlineService.State.Off) OnlineService.I.Listen(); Destroy(gameObject); }
    }
}
