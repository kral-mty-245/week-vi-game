using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.14: who may use the online panel. Only the owner's own accounts: the PC account is listed by its sign-in id,
    /// other devices (the phone) get the right once from the owner's panel ("PANEL YETKİSİ VER"), stored as a key
    /// tied to that device's sign-in id. Every player broadcasts (id, key); commands are obeyed only from a player
    /// whose key checks out, so nobody else's panel (or a host that is not the owner) can control anyone.
    /// </summary>
    public static class AdminAccess
    {
        // sign-in ids of the owner's accounts (PC; the PC's QA test window)
        static readonly string[] OwnerIds = { "ITZ3dQbuKW7GfTFV37s9XrGLcXza", "GzyzJtjhiCzfqAyVTwsvcu2GueH8" };
        const string Salt = "WeeK-VI·panel·4.14·k7Q2";
        const string GrantKey = "vc_panel_key";

        static readonly Dictionary<ulong, bool> trusted = new Dictionary<ulong, bool>();

        static string MyId { get { return OnlineService.I != null ? OnlineService.I.MyId : null; } }

        /// <summary>The proof for a sign-in id (what a granted device stores and every client checks).</summary>
        public static string KeyFor(string playerId)
        {
            if (string.IsNullOrEmpty(playerId)) return "";
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(Salt + "|" + playerId));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 12; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static bool Listed(string id) { if (string.IsNullOrEmpty(id)) return false; foreach (string o in OwnerIds) if (o == id) return true; return false; }

        /// <summary>True on the owner's devices.</summary>
        public static bool IsMe
        {
            get
            {
                string id = MyId;
                if (string.IsNullOrEmpty(id)) return false;
                return Listed(id) || PlayerPrefs.GetString(GrantKey, "") == KeyFor(id);
            }
        }

        /// <summary>The key this device broadcasts ("" if it is not an owner device).</summary>
        public static string MyKey { get { return IsMe ? KeyFor(MyId) : ""; } }

        /// <summary>Called on the device the owner granted the panel to.</summary>
        public static void GrantThisDevice()
        {
            string id = MyId;
            if (string.IsNullOrEmpty(id)) return;
            PlayerPrefs.SetString(GrantKey, KeyFor(id));
            PlayerPrefs.Save();
        }

        public static void RevokeThisDevice() { PlayerPrefs.DeleteKey(GrantKey); PlayerPrefs.Save(); }

        /// <summary>Records what a player broadcast (their sign-in id and key).</summary>
        public static void Report(ulong client, string playerId, string key)
        {
            trusted[client] = !string.IsNullOrEmpty(playerId) && !string.IsNullOrEmpty(key) && key == KeyFor(playerId);
        }

        /// <summary>May this network client send panel commands?</summary>
        public static bool IsTrusted(ulong client) { bool t; return trusted.TryGetValue(client, out t) && t; }

        public static void Forget() { trusted.Clear(); }
    }
}
