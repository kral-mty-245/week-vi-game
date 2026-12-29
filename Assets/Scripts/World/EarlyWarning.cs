using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.9, NOMI City: the disaster centre. The weather follows the clock, so the next slot is known: before an earthquake, a flood, a tornado,
    /// a meteor shower or a heavy storm the sirens on the squares go off and the centre says what to do. About one time in three the system fails.
    /// </summary>
    public class EarlyWarning : MonoBehaviour
    {
        static EarlyWarning I; readonly Transform[] pole = new Transform[5]; readonly Renderer[] lamp = new Renderer[5]; Material red, off; AudioSource horn; AudioClip clip;
        long asked = -1; float left = -1f, sayAt, failAt = -1f; WeatherType what; bool works; static readonly Color Alarm = new Color(1f, 0.35f, 0.25f);
        static readonly float[] At = { 14f, -34f, 482f, 300f, 330f, -414f, -410f, 367f, -424f, -200f };

        public static void Attach(NomiCity city)
        {
            GameObject g = new GameObject("ErkenUyari"); g.transform.SetParent(city.transform, false); I = g.AddComponent<EarlyWarning>(); I.red = MaterialLibrary.Neon(new Color(1f, 0.12f, 0.08f), "siren_kirmizi"); I.off = MaterialLibrary.Cloth(new Color(0.25f, 0.05f, 0.05f)); Material grey = MaterialLibrary.Cloth(new Color(0.55f, 0.58f, 0.62f)), yellow = MaterialLibrary.Cloth(new Color(0.95f, 0.72f, 0.08f));
            for (int i = 0; i < I.pole.Length; i++)
            {
                Vector3 c = NomiCity.W(At[i * 2], At[i * 2 + 1], 0f), p = c; for (int k = 0; k < 90; k++) { float a = k * 2.4f, r = 1.5f * Mathf.Sqrt(k); p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); if (!Physics.CheckCapsule(p + Vector3.up * 0.9f, p + Vector3.up * 8f, 0.6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) break; }
                p = NomiDoors.Kerbside(c, p);
                RaycastHit h; if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out h, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p = h.point; Transform t = new GameObject("Siren").transform; t.SetParent(g.transform, false); t.position = p; I.pole[i] = t;
                MeshFactory.Cylinder(t, "Direk", new Vector3(0f, 4f, 0f), 0.11f, 8f, grey, 12, true); MeshFactory.Box(t, "Kutu", new Vector3(0f, 1.5f, 0.2f), new Vector3(0.5f, 0.7f, 0.25f), yellow, false); for (int k = 0; k < 4; k++) { GameObject b = MeshFactory.Box(t, "Hoparlor", Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(0f, 0f, 0.42f) + Vector3.up * 7.4f, new Vector3(0.55f, 0.42f, 0.5f), yellow, false); b.transform.localRotation = Quaternion.Euler(0f, k * 90f, 0f); }
                I.lamp[i] = MeshFactory.Box(t, "Lamba", new Vector3(0f, 8.15f, 0f), new Vector3(0.28f, 0.3f, 0.28f), I.off, false).GetComponent<Renderer>();
            }
            Debug.Log("[Uyari] siren " + I.pole.Length);
        }
        static bool Danger(WeatherType w) { return w == WeatherType.Quake || w == WeatherType.Flood || w == WeatherType.Tornado || w == WeatherType.Meteor || w == WeatherType.Storm || w == WeatherType.Blizzard; }
        static string Name(WeatherType w) { return w == WeatherType.Quake ? "DEPREM" : w == WeatherType.Flood ? "SEL" : w == WeatherType.Tornado ? "HORTUM" : w == WeatherType.Meteor ? "GÖKTAŞI YAĞMURU" : w == WeatherType.Storm ? "KUVVETLİ FIRTINA" : "TİPİ"; }
        static string Advice(WeatherType w)
        {
            switch (w)
            {
                case WeatherType.Quake: return "Binalardan ve köprülerden uzak dur, açık bir alana çık. İçerideysen çök, kapan, tutun!";
                case WeatherType.Flood: return "Alçak yerlerden ve sahilden uzaklaş, yüksek bir yere çık. Arabanla suya girme!";
                case WeatherType.Tornado: return "Sağlam bir binaya gir, camlardan uzak dur!";
                case WeatherType.Meteor: return "Kapalı bir yere gir, dışarıda bekleme!";
                case WeatherType.Storm: return "Ağaçların altında durma, sahilden uzaklaş!";
                default: return "Yollar kapanabilir, yavaş sür ya da içeride bekle!";
            }
        }
        // 7.10: every siren can be repaired once; the more of them work, the more often the warning comes (never always)
        static int Mask { get { return SlotPrefs.GetInt("siren.tamir"); } }
        public static bool IsFixed(int i) { return (Mask & 1 << i) != 0; }
        public static void Fix(int i) { SlotPrefs.SetInt("siren.tamir", Mask | 1 << i); }
        public static int Chance { get { int n = 0; for (int i = 0; i < 5; i++) if (IsFixed(i)) n++; return 66 + n * 6; } }
        /// <summary>The foot of the box on the pole.</summary>
        public static Vector3 Box(int i) { return I == null || I.pole[i] == null ? Vector3.zero : I.pole[i].position + new Vector3(0f, 0.1f, 1f); }
        /// <summary>A disaster is announced or going on.</summary>
        public static bool Danger7 { get { return I != null && I.left >= 0f && I.works || WeatherSystem.I != null && Danger(WeatherSystem.I.Current); } }
        /// <summary>Tests: a warning for this kind now, with or without the system working.</summary>
        public static void Qa(WeatherType w, bool ok, float seconds) { if (I == null) return; I.Start7(w, ok, seconds); I.force = true; }
        bool force;
        void Start7(WeatherType w, bool ok, float seconds) { what = w; works = ok; left = seconds; sayAt = 0f; failAt = -1f; force = false; Debug.Log("[Uyari] " + w + " " + seconds.ToString("0") + " sn, sistem " + (ok ? "calisiyor" : "bozuk")); }

        void Update()
        {
            GameManager g = GameManager.I; if (!NomiCity.On || g == null || g.Phase != GamePhase.Playing || WeatherSystem.I == null) { Quiet(); return; }
            float to; WeatherType next = WeatherSystem.I.NextNomi(out to); long slot = WeatherSystem.Slot;
            if (left < 0f && failAt < 0f && asked != slot && to < 45f)
            {
                asked = slot; uint h = (uint)((slot + 1) * 2246822519L); h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                if (!FilmSet.Active && Danger(next) && next != WeatherSystem.I.Current) Start7(next, h % 100 < Chance, Mathf.Min(to, 25f + h / 100 % 20));
            }
            if (left >= 0f)
            {
                left -= Time.deltaTime;
                if (works)
                {
                    Ring(); if (left < sayAt || sayAt == 0f) { bool first = sayAt == 0f; sayAt = left - 13f; g.Notify("ERKEN UYARI: " + Name(what) + " geliyor!  " + Mathf.Max(1, Mathf.CeilToInt(left)) + " saniye", Alarm); Subtitles.Say("Afet Merkezi", (first ? "Dikkat! Dikkat! " + Name(what) + " bekleniyor. " : "Tekrar ediyorum. ") + Advice(what), Alarm, 8f); }
                }
                if (left < 0f) { if (force) { force = false; WeatherSystem.I.Force(what); } if (!works) failAt = 9f; }
            }
            else { Quiet(); if (failAt >= 0f && (failAt -= Time.deltaTime) < 0f) { failAt = -1f; if (WeatherSystem.I.Current == what) { g.Notify("Erken uyarı sistemi bu sefer çalışmadı!", UITheme.Amber); Subtitles.Say("Afet Merkezi", "Özür dileriz, sensörlerden sinyal gelmedi. " + Name(what) + " başladı! " + Advice(what), UITheme.Amber, 8f); } } }
        }
        void Ring()
        {
            if (clip == null) { const int R = 22050; float[] s = new float[R * 6]; float ph = 0f; for (int i = 0; i < s.Length; i++) { float t = i / (float)R, f = Mathf.Lerp(280f, 560f, 0.5f - 0.5f * Mathf.Cos(t / 6f * Mathf.PI * 2f)); ph += f / R; float w = Mathf.Repeat(ph, 1f) * 2f - 1f; s[i] = (0.6f * Mathf.Sin(ph * Mathf.PI * 2f) + 0.25f * w) * 0.55f; } clip = AudioClip.Create("Siren", s.Length, 1, R, false); clip.SetData(s, 0); }
            if (horn == null) { horn = gameObject.AddComponent<AudioSource>(); horn.clip = clip; horn.loop = true; horn.spatialBlend = 0f; horn.playOnAwake = false; }
            Vector3 me = GameManager.I.Player.transform.position; float near = 1e9f; foreach (Transform p in pole) near = Mathf.Min(near, (p.position - me).magnitude); float v = Mathf.Lerp(0.34f, 0.10f, Mathf.InverseLerp(20f, 500f, near)); if (WeatherSystem.PlayerIndoors) v *= 0.35f; horn.volume = Mathf.MoveTowards(horn.volume, v * GameSettings.SfxVolume, Time.deltaTime * 0.4f); if (!horn.isPlaying) { horn.volume = 0f; horn.Play(); }
            bool blink = Mathf.Repeat(Time.time, 0.8f) < 0.4f; foreach (Renderer r in lamp) if (r != null) r.sharedMaterial = blink ? red : off;
        }
        void Quiet() { if (horn != null && horn.isPlaying) { horn.volume = Mathf.MoveTowards(horn.volume, 0f, Time.deltaTime * 0.25f); if (horn.volume <= 0f) { horn.Stop(); foreach (Renderer r in lamp) if (r != null) r.sharedMaterial = off; } } }
    }
}
