using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: half a minute of flying through the city by itself; afterwards the frames per second and the setting that fits this machine.</summary>
    public class SpeedTour : MonoBehaviour
    {
        public static bool On; public static float Last; static bool wanted; static SpeedTour inst; bool quit;

        /// <summary>From the menu: opens the last game first. From the pause screen: starts at once.</summary>
        public static void Ask()
        {
            GameManager g = GameManager.I; bool inside = g != null && (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Paused);
            if (!inside && !SaveSystem.HasSave) { OverlayDialog.Show("EN UYGUN AYAR", "Önce bir oyun başlat, bir kere şehre gir.\nSonra buradan 30 saniyelik geziyi açabilirsin.", null, null, new OverlayDialog.Choice("TAMAM", UITheme.Cyan, OverlayDialog.Close)); return; }
            OverlayDialog.Show("EN UYGUN AYAR", "Kamera şehirde 30 saniye kendi kendine gezer. Bitince bu cihazda kaç FPS aldığını ve hangi kalitenin uygun olduğunu söyler.\nGezi boyunca sana bir şey olmaz.", null, null,
                new OverlayDialog.Choice("GEZİYİ BAŞLAT", UITheme.Good, () => { OverlayDialog.Close(); wanted = true; Make(); if (inside) { UIManager u = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.UI : null; if (u != null && u.Pause != null) u.Pause.Hide(); if (g.Phase == GamePhase.Paused) g.ResumeGame(); } else if (ViceCityBootstrap.I != null && ViceCityBootstrap.I.UI != null) ViceCityBootstrap.I.UI.Menu.GoOn(); }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, OverlayDialog.Close));
        }
        public static void Qa() { wanted = true; Make(); }
        static void Make() { if (inst != null) return; GameObject o = new GameObject("HizTuru"); DontDestroyOnLoad(o); inst = o.AddComponent<SpeedTour>(); }

        void Update()
        {
            if (On) { if (GInput.GetKeyDown(KeyCode.Escape) || GInput.Mobile && Input.touchCount >= 3) quit = true; return; }
            if (!wanted) return; GameManager g = GameManager.I; if (g == null || g.Phase != GamePhase.Playing || g.InCutscene || g.Player == null || Camera.main == null) return;
            wanted = false; MissionSystem ms = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.Missions : null;
            if (StoryMode.InMission || StoryMode.InScene || ms != null && ms.Active || g.Wanted > 0) { g.Notify("Görevdeyken ya da polis peşindeyken gezi açılmıyor. İş bitince Ayarlar'dan tekrar dene.", UITheme.Amber); return; }
            StartCoroutine(Go(g));
        }

        IEnumerator Go(GameManager g)
        {
            On = true; quit = false; PlayerController p = g.Player; CameraRig rig = CameraRig.Instance; bool god = g.GodMode, scripted = p.Scripted; g.GodMode = true; p.Scripted = true; if (rig != null) rig.SetCinematic(true);
            Camera c = Camera.main; Vector3 from = c.transform.position; Quaternion look = c.transform.rotation; int fps = Application.targetFrameRate, vs = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; Application.targetFrameRate = GInput.Mobile ? 120 : -1;
            Vector3 me = p.transform.position; Vector3 f = Quaternion.Euler(0f, c.transform.eulerAngles.y, 0f) * Vector3.forward; List<float> ms = new List<float>(4000); float t = 0f, say = -1f; const float Long = 30f;
            while (t < Long && !quit && g.Phase == GamePhase.Playing && c != null)
            {
                float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime); t += dt; if (t > 1.5f) ms.Add(Time.unscaledDeltaTime * 1000f); Vector3 at, to; float a;
                if (t < 9f) { a = t / 9f * 360f; at = me + Vector3.up * 2.2f; to = at + Quaternion.Euler(4f, a, 0f) * f * 10f; }                                   // looking round in the street
                else if (t < 19f) { a = (t - 9f) / 10f * 300f; at = me + Quaternion.Euler(0f, a, 0f) * f * -26f + Vector3.up * 16f; to = me + Vector3.up * 3f; }      // round the player
                else { a = (t - 19f) / 11f; at = me + Quaternion.Euler(0f, a * 200f, 0f) * f * -70f + Vector3.up * Mathf.Lerp(30f, 95f, a); to = me + f * 60f; }        // over the roofs
                RaycastHit h; Vector3 eye = me + Vector3.up * 2.2f, d = at - eye; if (t < 19f && d.sqrMagnitude > 1f && Physics.SphereCast(eye, 0.3f, d.normalized, out h, d.magnitude, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) at = eye + d.normalized * Mathf.Max(0.5f, h.distance - 0.3f);
                Quaternion q = Quaternion.LookRotation(to - at); float k = t < 0.05f ? 1f : 1f - Mathf.Exp(-6f * dt); c.transform.position = Vector3.Lerp(c.transform.position, at, k); c.transform.rotation = Quaternion.Slerp(c.transform.rotation, q, k);
                if (t > say) { say = t + 5f; g.Notify("Ölçüm gezisi: " + Mathf.CeilToInt(Long - t) + " saniye kaldı" + (GInput.Mobile ? "  ·  üç parmakla dokun: çık" : "  ·  Esc: çık"), UITheme.Cyan); }
                yield return null;
            }
            QualitySettings.vSyncCount = vs; Application.targetFrameRate = fps; if (c != null) { c.transform.position = from; c.transform.rotation = look; } if (rig != null) rig.SetCinematic(false); if (p != null) p.Scripted = scripted; g.GodMode = god; On = false;
            if (quit || ms.Count < 60) yield break;
            ms.Sort(); float sum = 0f; foreach (float m in ms) sum += m; float avg = 1000f * ms.Count / sum, low = 1000f / ms[Mathf.Min(ms.Count - 1, (int)(ms.Count * 0.97f))]; Last = avg; int was = GameSettings.Quality, best = Best(was, avg, low, GInput.Light ? 30f : 60f);
            Debug.Log("[Gezi] " + avg.ToString("0.0") + " FPS, en dusuk " + low.ToString("0.0") + ", kalite " + was + " -> " + best + ", " + ms.Count + " kare");
            string s = "Ortalama " + avg.ToString("0") + " FPS, en ağır yerlerde " + low.ToString("0") + " FPS.\nŞu anki kalite: " + DeviceProfile.Names[was] + ".\n\n" + (best == was ? "Bu ayar cihazına uygun, böyle kalsın." : best < was ? "Daha akıcı olması için " + DeviceProfile.Names[best] + " öneriyorum." : "Cihazın rahat, " + DeviceProfile.Names[best] + " deneyebilirsin. Ağır gelirse geri alırsın.");
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (best == was) OverlayDialog.Show("GEZİ BİTTİ", s, null, null, new OverlayDialog.Choice("TAMAM", UITheme.Good, OverlayDialog.Close));
            else OverlayDialog.Show("GEZİ BİTTİ", s, null, null, new OverlayDialog.Choice(DeviceProfile.Names[best] + " YAP", UITheme.Good, () => { GameSettings.QualityChoice = best; GameSettings.Apply(); OverlayDialog.Close(); }), new OverlayDialog.Choice("BÖYLE KALSIN", UITheme.Muted, OverlayDialog.Close));
        }

        /// <summary>One step up when there is a lot of room, one or two down when it is too slow.</summary>
        public static int Best(int now, float avg, float low, float want)
        {
            if (low < want * 0.45f || avg < want * 0.55f) return Mathf.Max(0, now - 2); if (low < want * 0.75f || avg < want * 0.95f) return Mathf.Max(0, now - 1);
            return low > want * 1.5f && avg > want * 2f ? Mathf.Min(3, now + 1) : now;
        }
    }

    /// <summary>7.11: "Sorun bildir". Puts what the player writes, the machine and the last errors into one text for the clipboard. Nothing is sent by the game.</summary>
    public static class ProblemReport
    {
        static readonly List<string> lines = new List<string>(); static readonly object gate = new object(); static bool on;
        public static void Begin() { if (on) return; on = true; Application.logMessageReceivedThreaded += Got; }
        static void Got(string s, string stack, LogType t)
        {
            if (string.IsNullOrEmpty(s) || t == LogType.Log && !s.StartsWith("[")) return; string l = s.Length > 220 ? s.Substring(0, 220) : s; l = l.Replace('\n', ' ').Replace("\r", "");
            if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) { l = "! " + l; if (!string.IsNullOrEmpty(stack)) { string[] q = stack.Split('\n'); for (int i = 0; i < 2 && i < q.Length; i++) l += " < " + (q[i].Length > 110 ? q[i].Substring(0, 110) : q[i]).Trim(); } }
            lock (gate) { if (lines.Count > 0 && lines[lines.Count - 1] == l) return; lines.Add(l); if (lines.Count > 160) { int k = lines.FindIndex(x => !x.StartsWith("! ")); lines.RemoveAt(k < 0 ? 0 : k); } }
        }

        /// <summary>No names of folders, accounts, rooms or addresses.</summary>
        public static string Clean(string s)
        {
            s = Regex.Replace(s, @"([A-Za-z]:[\\/]+Users[\\/]+|/home/|/Users/)[^\\/\r\n]+", "$1***"); s = Regex.Replace(s, @"[\w.+-]+@[\w-]+\.[\w.]+", "***"); s = Regex.Replace(s, @"\b\d{1,3}(\.\d{1,3}){3}\b", "***"); s = Regex.Replace(s, @"\b(?=\w*\d)[A-Za-z0-9_-]{18,}\b", "***");
            foreach (string n in new[] { System.Environment.UserName, System.Environment.MachineName, GameSettings.ProfileName }) if (!string.IsNullOrEmpty(n) && n.Length > 2) s = Regex.Replace(s, Regex.Escape(n), "***", RegexOptions.IgnoreCase);
            return s;
        }
        static bool Private(string l) { string k = l.ToLowerInvariant(); return k.Contains("kod") || k.Contains("code") || k.Contains("davet") || k.Contains("token") || k.Contains("mesaj"); }

        public static string Text(string what)
        {
            StringBuilder b = new StringBuilder(); GameManager g = GameManager.I; b.Append("WeeK VII ").Append(GameData.Version).Append(" - sorun bildirimi\n").Append(System.DateTime.Now.ToString("dd.MM.yyyy HH:mm")).Append("\n\nNE OLDU: ").Append(string.IsNullOrEmpty(what) ? "(yazılmadı)" : what);
            b.Append("\n\nNEREDE: ").Append(g != null && (g.Phase == GamePhase.Playing || g.Phase == GamePhase.Paused) ? GameManager.CityName : "ana menü"); b.Append("\nCİHAZ: ").Append(SystemInfo.operatingSystem).Append("\n  ").Append(SystemInfo.processorType).Append(", ").Append(SystemInfo.systemMemorySize / 1024f > 1f ? (SystemInfo.systemMemorySize / 1024f).ToString("0") + " GB" : SystemInfo.systemMemorySize + " MB").Append("\n  ").Append(SystemInfo.graphicsDeviceName).Append(", ").Append(SystemInfo.graphicsMemorySize).Append(" MB, ").Append(SystemInfo.graphicsDeviceType);
            if (Application.isMobilePlatform) b.Append("\n  ").Append(SystemInfo.deviceModel); b.Append("\nAYAR: ").Append(GameSettings.QualityLabel).Append(", ").Append(Screen.width).Append("x").Append(Screen.height).Append(", çizim ").Append(DeviceProfile.RenderResolutionText); if (SpeedTour.Last > 0f) b.Append(", gezi ").Append(SpeedTour.Last.ToString("0")).Append(" FPS");
            List<string> l; lock (gate) l = new List<string>(lines); l.RemoveAll(Private); List<string> bad = l.FindAll(x => x.StartsWith("! ")); if (bad.Count > 12) bad = bad.GetRange(bad.Count - 12, 12); if (l.Count > 25) l = l.GetRange(l.Count - 25, 25);
            b.Append("\n\nHATALAR (").Append(bad.Count).Append(")\n"); foreach (string x in bad) b.Append(x).Append('\n'); b.Append("\nSON KAYITLAR\n"); foreach (string x in l) if (!x.StartsWith("! ")) b.Append(x).Append('\n');
            return Clean(b.ToString());
        }

        public static void Open()
        {
            OverlayDialog.Show("SORUN BİLDİR", "Ne olduğunu kısaca yaz. Oyun buna cihaz bilgini ve son hataları ekleyip kopyalar; adın ve klasörlerin yazılmaz.\nOyun hiçbir yere göndermez: sonra istediğin mesaja yapıştırırsın.", "Örnek: vapura binince ekran dondu", "",
                new OverlayDialog.Choice("KOPYALA", UITheme.Good, () => { string s = Text(OverlayDialog.InputText); GUIUtility.systemCopyBuffer = s; OverlayDialog.Show("KOPYALANDI", "Yazı hazır (" + s.Length + " harf). WhatsApp'ı ya da mesajını aç, yapıştır ve gönder.", null, null, new OverlayDialog.Choice("TAMAM", UITheme.Good, OverlayDialog.Close)); }),
                new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, OverlayDialog.Close));
        }
    }
}
