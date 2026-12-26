using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: who may use the online panel. The owner's PC holds a private key outside the project
    /// (made once by the owner with build/panel-anahtari.ps1); the game only carries the public half
    /// (Resources/panel_acik). Every command is signed for one session, one receiver and one running number, so nobody can make
    /// one up or play an old one again. The owner's phone makes a key of its own, and the PC signs its public half.
    /// Until 7.6 the right was worked out from a formula that stood in the open code: anybody could have done that.
    /// </summary>
    public static class AdminAccess
    {
        const string DeviceKey = "vc_panel_cihaz", DeviceCert = "vc_panel_belge", Purpose = "WEEK7-PANEL-CIHAZ|";

        static bool loaded; static RSACryptoServiceProvider root, mine; static string minePub = "-", mineCert = "-"; static bool main;
        static readonly Dictionary<string, long> last = new Dictionary<string, long>();
        static readonly Dictionary<ulong, float> invited = new Dictionary<ulong, float>();
        static long counter;

        static string Arg(string k) { foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith(k + "=")) return a.Substring(k.Length + 1); return null; }
        static string PrivatePath { get { string q = Arg("-vcPanelOzel"); return q ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "WeeK VII Panel", "ozel-anahtar.xml"); } }

        static void Load()
        {
            if (loaded) return; loaded = true;
            try
            {
                string q = Arg("-vcPanelAcik"); TextAsset t = q == null ? Resources.Load<TextAsset>("panel_acik") : null; string pub = q != null ? File.ReadAllText(q) : t != null ? t.text : null;
                if (string.IsNullOrEmpty(pub)) { Debug.LogWarning("[Panel] açık anahtar yok, panel kapalı"); return; }
                root = FromPublic(pub.Trim());
                if (!Application.isMobilePlatform && File.Exists(PrivatePath))
                {
                    RSACryptoServiceProvider k = New(); k.FromXmlString(File.ReadAllText(PrivatePath));
                    if (Public(k) == pub.Trim()) { mine = k; main = true; minePub = mineCert = "-"; return; }
                    Debug.LogWarning("[Panel] özel anahtar bu oyuna ait değil");
                }
                string xml = PlayerPrefs.GetString(DeviceKey, ""), cert = PlayerPrefs.GetString(DeviceCert, "");
                if (xml.Length > 0 && cert.Length > 0) { RSACryptoServiceProvider k = New(); k.FromXmlString(xml); string p = Public(k); if (Check(root, Purpose + p, cert)) { mine = k; minePub = p; mineCert = cert; } }
            }
            catch (Exception e) { Debug.LogWarning("[Panel] " + e.GetType().Name); mine = null; main = false; }
        }

        static RSACryptoServiceProvider New(int bits = 2048) { return new RSACryptoServiceProvider(bits) { PersistKeyInCsp = false }; }
        static string Public(RSA k) { return Convert.ToBase64String(k.ExportParameters(false).Modulus); }
        static RSACryptoServiceProvider FromPublic(string modulus) { RSACryptoServiceProvider k = New(); k.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(modulus), Exponent = new byte[] { 1, 0, 1 } }); return k; }
        static string Sign(RSACryptoServiceProvider k, string s) { return Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(s), "SHA256")); }
        static bool Check(RSACryptoServiceProvider k, string s, string sig) { try { return k != null && k.VerifyData(Encoding.UTF8.GetBytes(s), "SHA256", Convert.FromBase64String(sig)); } catch (Exception) { return false; } }

        /// <summary>True on the owner's devices.</summary>
        public static bool IsMe { get { Load(); return mine != null; } }
        /// <summary>The PC with the main key: only this one can give the right to another device.</summary>
        public static bool IsMain { get { Load(); return main; } }

        static string Body(string session, ulong from, ulong to, long n, string cmd) { return "WEEK7-PANEL-KOMUT|" + session + "|" + from + "|" + to + "|" + n + "|" + cmd; }

        /// <summary>The command, signed for this session and this receiver.</summary>
        public static string Seal(string session, ulong from, ulong to, string cmd)
        {
            if (!IsMe) return null;
            counter = Math.Max(counter + 1, DateTime.UtcNow.Ticks);
            return "7\n" + counter + "\n" + minePub + "\n" + mineCert + "\n" + Sign(mine, Body(session, from, to, counter, cmd)) + "\n" + Convert.ToBase64String(Encoding.UTF8.GetBytes(cmd));
        }

        /// <summary>The command inside, or null when it is not from the owner. take: false = only look (the host, before it passes it on).</summary>
        public static string Open(string session, ulong from, ulong to, string text, bool take)
        {
            Load(); if (root == null || text == null) return null;
            try
            {
                string[] p = text.Split('\n'); long n; if (p.Length != 6 || p[0] != "7" || !long.TryParse(p[1], out n)) return null;
                RSACryptoServiceProvider k = root; if (p[2] != "-") { if (!Check(root, Purpose + p[2], p[3])) return null; k = FromPublic(p[2]); }
                string cmd = Encoding.UTF8.GetString(Convert.FromBase64String(p[5])); if (!Check(k, Body(session, from, to, n, cmd), p[4])) return null;
                if (!take) return cmd; string who = session + p[2]; long l; if (last.TryGetValue(who, out l) && n <= l) return null; last[who] = n; return cmd;
            }
            catch (Exception) { return null; }
        }

        // ---- the phone gets the right: PC sends "owner", the phone answers with its public key, the PC signs that

        public static void Invite(ulong client) { if (IsMain) invited[client] = Time.realtimeSinceStartup + 90f; }

        /// <summary>On the invited device: makes its key (a second or so, beside the game) and hands over the public half.</summary>
        public static async void MakeDeviceKey(Action<string> send)
        {
            try
            {
                string xml = null, pub = null; await Task.Run(() => { using (RSACryptoServiceProvider k = New()) { xml = k.ToXmlString(true); pub = Public(k); } });
                PlayerPrefs.SetString(DeviceKey, xml); PlayerPrefs.DeleteKey(DeviceCert); PlayerPrefs.Save(); send(pub);
            }
            catch (Exception e) { Debug.LogWarning("[Panel] cihaz anahtarı: " + e.GetType().Name); }
        }

        /// <summary>On the PC: the paper for the device that was invited just now, otherwise null.</summary>
        public static string Certify(ulong client, string pub)
        {
            float until; if (!IsMain || !invited.TryGetValue(client, out until) || Time.realtimeSinceStartup > until) return null; invited.Remove(client);
            return Sign(mine, Purpose + pub);
        }

        /// <summary>On the invited device: keeps the paper. True when the panel is open now.</summary>
        public static bool TakeCertificate(string cert)
        {
            Load(); if (main) return true; PlayerPrefs.SetString(DeviceCert, cert); PlayerPrefs.Save(); loaded = false; mine = null; Load(); return mine != null;
        }

        public static void RevokeThisDevice() { if (IsMain) return; PlayerPrefs.DeleteKey(DeviceKey); PlayerPrefs.DeleteKey(DeviceCert); PlayerPrefs.Save(); loaded = false; mine = null; }
        public static void Forget() { last.Clear(); invited.Clear(); }
    }
}
