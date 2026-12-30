using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// 7.7: what friends do together online: a race, hide-and-seek, cops and robbers, a robbery with roles, and riding the same
    /// roller coaster, bus and aircraft. Everything travels as short texts through NetSession.SendFun; the clock is NetSession.Now.
    /// </summary>
    public partial class OnlineFun : MonoBehaviour
    {
        public enum Mode { None, Race, Hide, Cops, Flag }
        public static OnlineFun I;
        public static Mode Now0 { get { return I != null ? I.mode : Mode.None; } }
        /// <summary>Players do not hurt each other during a round.</summary>
        public static bool NoHarm { get { return Now0 != Mode.None; } }
        static readonly CultureInfo C = CultureInfo.InvariantCulture; static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static GameManager G { get { return GameManager.I; } }
        static PlayerController P { get { return G != null ? G.Player : null; } }
        static NetSession N { get { return NetSession.I; } }
        static ulong Me { get { return N.MyId; } }
        public static string F(float v) { return v.ToString("0.##", C); }
        public static float N0(string s) { float v; return float.TryParse(s, NumberStyles.Float, C, out v) && !float.IsNaN(v) && !float.IsInfinity(v) ? v : 0f; }
        static string V(Vector3 v) { return F(v.x) + "," + F(v.y) + "," + F(v.z); }
        static Vector3 V(string s) { string[] q = s.Split(','); return q.Length < 3 ? Vector3.zero : new Vector3(N0(q[0]), N0(q[1]), N0(q[2])); }
        public static string Name(ulong id) { return N.NameOf(id).Split('#')[0]; }
        static void Note(string t, Color c) { G.Notify(t, c); }
        static void Send(string t, bool sure = true) { if (N != null) N.SendFun(NetSession.Everyone, t, sure); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject g = new GameObject("OnlineFun"); DontDestroyOnLoad(g); I = g.AddComponent<OnlineFun>(); }

        // ================================================================== a round
        class Man { public ulong id; public int role, order, cp; public float frac, time = -1f; public bool gone; public Vector3 seen; public bool pinged; }
        Mode mode; readonly List<Man> men = new List<Man>(); double start; float limit; StreetRaceDef race; Vector3 centre; readonly List<Vector3> drops = new List<Vector3>(); readonly HashSet<int> done = new HashSet<int>();
        float sendAt, pingAt, outside, touch, endAt = -1f, firstDone = -1f, lastBeep = -1f; ulong touching; Vehicle car; readonly HashSet<ulong> told = new HashSet<ulong>(); GameObject ring; readonly List<GameObject> marks = new List<GameObject>(); Vector3 holdAt; string over = "";
        const float Area = 120f, HideTime = 30f;
        Man Mine { get { return men.Find(m => m.id == Me); } }
        Man Get(ulong id) { return men.Find(m => m.id == id); }
        float T { get { return (float)(N.Now - start); } }
        public static bool Busy { get { return Now0 != Mode.None; } }

        /// <summary>Who may not be seen by name or on the map right now.</summary>
        public static bool Hidden(ulong id)
        {
            if (!Busy || I.mode == Mode.Race || I.mode == Mode.Flag || I.endAt > 0f) return false; Man a = I.Mine, b = I.Get(id); if (a == null || b == null || a.role != 1) return false;
            return b.role == 0;
        }
        /// <summary>Robbers show up on the police map only every now and then.</summary>
        public static bool Ping(ulong id, out Vector3 at) { at = Vector3.zero; if (Now0 != Mode.Cops) return false; Man m = I.Get(id); if (m == null || !m.pinged) return false; at = m.seen; return true; }

        public static string Cannot()
        {
            if (!NetSession.Playing) return "Bunun için online oyunda olman lazım."; if (Busy) return "Şu an zaten bir oyun oynanıyor.";
            int n = 1; foreach (RemotePlayer r in N.Remotes) if (r != null && r.HasState) n++; if (n < 2 && !Solo) return "En az 2 kişi lazım. Önce bir arkadaşın gelsin."; return null;
        }
        static bool Solo { get { return Array.IndexOf(Environment.GetCommandLineArgs(), "-vcSolo") >= 0; } }

        /// <summary>One player starts a round for everybody: who plays what, where and when stands in one message.</summary>
        public static void Begin(Mode m, string raceId = "")
        {
            string no = Cannot(); if (no != null) { Note(no, UITheme.Amber); return; } if (P == null) return;
            List<ulong> ids = new List<ulong> { Me }; foreach (RemotePlayer r in N.Remotes) if (r != null && r.HasState) ids.Add(r.Id);
            System.Random d = new System.Random(); for (int i = ids.Count - 1; i > 0; i--) { int k = d.Next(i + 1); ulong t = ids[i]; ids[i] = ids[k]; ids[k] = t; }
            int special = m == Mode.Hide ? ids.Count >= 6 ? 2 : 1 : m == Mode.Cops ? Mathf.Max(1, ids.Count - Mathf.Max(1, ids.Count / 3)) : m == Mode.Flag ? ids.Count / 2 : 0;   // seekers / cops
            string who = ""; for (int i = 0; i < ids.Count; i++) who += (i > 0 ? ";" : "") + ids[i] + ":" + (i < special ? 1 : 0);
            Vector3 c = ShopPortals.StreetPlayerPos; string pts = "";
            if (m == Mode.Cops)
            {
                Vector3 at; float yaw; if (StreetSpot.Find(c, 0f, 90f, true, out at, out yaw)) c = at; Vector3 from = c;
                for (int i = 0; i < 3; i++) { if (!StreetSpot.Find(from, 170f, 420f, true, out at, out yaw)) { Note("Burada yol yok, caddeye çıkıp yeniden dene.", UITheme.Amber); return; } pts += (i > 0 ? ";" : "") + V(at); from = at; }
            }
            if (m == Mode.Flag)
            {
                Vector3 a, b; float yaw; if (!StreetSpot.Find(c, 0f, 110f, true, out a, out yaw)) { Note("Burada yol yok, caddeye çıkıp yeniden dene.", UITheme.Amber); return; } bool ok = false; b = a; for (int i = 0; i < 6 && !ok; i++) ok = StreetSpot.Find(a, 170f, 380f, true, out b, out yaw) && FlatD(a, b) > 130f; if (!ok) { Note("Burada iki üs için yer yok, daha açık bir yerde dene.", UITheme.Amber); return; } pts = V(a) + ";" + V(b);
            }
            string msg = "S|" + (int)m + "|" + raceId + "|" + (N.Now + 9.0).ToString("0.000", C) + "|" + who + "|" + V(c) + "|" + pts; Send(msg); I.Start0(msg.Split('|'));
        }

        void Start0(string[] q)
        {
            if (mode != Mode.None || !NetSession.Playing || P == null || q.Length < 7) return; Mode m = (Mode)(int)N0(q[1]); double at; if (!double.TryParse(q[3], NumberStyles.Float, C, out at)) return;
            race = null; if (m == Mode.Race) { race = StreetRaceSystem.I != null ? StreetRaceSystem.I.Races.Find(r => r.id == q[2]) : null; if (race == null) return; } else if (m != Mode.Hide && m != Mode.Cops && m != Mode.Flag) return; if (m == Mode.Flag && q[6].Split(';').Length != 2) return; if (NetSession.Watching) return;
            men.Clear(); foreach (string s in q[4].Split(';')) { string[] k = s.Split(':'); ulong id; if (k.Length == 2 && ulong.TryParse(k[0], out id)) men.Add(new Man { id = id, role = k[1] == "1" ? 1 : 0, order = men.Count }); }
            Man me = Mine; if (me == null) { men.Clear(); return; }
            mode = m; start = Math.Max(at, N.Now); centre = V(q[5]); drops.Clear(); done.Clear(); if (q[6].Length > 0) foreach (string s in q[6].Split(';')) drops.Add(V(s));
            told.Clear(); endAt = firstDone = lastBeep = -1f; outside = touch = 0f; over = ""; sendAt = pingAt = 0f; limit = m == Mode.Race ? 420f : m == Mode.Hide ? HideTime + 240f : m == Mode.Flag ? 480f : 300f;
            if (G.PhoneOpen) G.Phone.Close(); if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave(); if (P.RideWith != null) P.StopRide(); P.ForceExitVehicle(); if (P.FunSeat != null) { P.FunTilt = false; CameraRig.Ride(null, null, 0f, 0f); P.EndRide(centre, 0f); }
            G.HealPlayer(999); G.SetWanted(0);
            if (m == Mode.Race)
            {
                Quaternion r = Quaternion.Euler(0f, race.startYaw, 0f); Vector3 p = race.start + r * new Vector3(me.order % 2 == 0 ? -2.6f : 2.6f, 0.35f, -5f - me.order / 2 * 7f); Drive(race.id == "kart" ? "kart" : "super", p, race.startYaw); G.RaceLock = true;
            }
            else if (m == Mode.Flag) FlagSetup(me);
            else if (m == Mode.Hide) { float a = me.order * Mathf.PI * 2f / Mathf.Max(1, men.Count); P.Teleport(WorldGuard.SafeSpot(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f), a * Mathf.Rad2Deg); }
            else
            {
                Vector3 at0; float yaw; Vector3 want = centre; if (!StreetSpot.Find(centre, me.role == 1 ? 4f + me.order * 6f : 45f + me.order * 6f, me.role == 1 ? 40f + me.order * 6f : 110f + me.order * 6f, true, out at0, out yaw)) { at0 = want; yaw = 0f; }
                Drive(me.role == 1 ? "police" : "sport", at0 + Vector3.up * 0.35f, yaw); G.RaceLock = true;
            }
            holdAt = P.transform.position; Marks(); if (CameraRig.Instance != null) CameraRig.Instance.SnapBehind(); Ui().SetActive(true); black.color = Color.clear;
            string t = m == Mode.Race ? "YARIŞ: " + race.name : m == Mode.Flag ? TeamName[me.role] + " TAKIMDASIN! Rakip bayrağı kap, üssüne getir. 3 sayı kazanır." : m == Mode.Hide ? me.role == 1 ? "EBE SENSİN! Herkes saklanırken gözlerin kapalı." : "SAKLAN! 30 saniyen var, daireden çıkma." : me.role == 1 ? "POLİSSİN! Hırsızları yakala, yanlarında 3 saniye dur." : "HIRSIZSIN! 3 noktaya uğra ya da 5 dakika kaçmayı başar.";
            Big(t, 6f); Note(t, UITheme.Cyan); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f); Debug.Log("[Eglence] basladi " + m + " " + (race != null ? race.id : "") + " oyuncu=" + men.Count + " rolum=" + me.role + " sira=" + me.order);
        }
        void Drive(string id, Vector3 p, float yaw) { car = VehicleFactory.Spawn(id, p, yaw, false, false); if (car == null) { P.Teleport(p, yaw); return; } P.Teleport(p + Quaternion.Euler(0f, yaw, 0f) * Vector3.left * 2f, yaw); P.EnterVehicle(car); }

        void Marks()
        {
            foreach (GameObject g in marks) if (g != null) Destroy(g); marks.Clear();
            if (mode == Mode.Race) { ring = Pillar(race.route[0], new Color(0.2f, 1f, 0.65f), 6f); marks.Add(ring); }
            else if (mode == Mode.Flag) FlagMarks();
            else if (mode == Mode.Cops && Mine.role == 0) foreach (Vector3 d in drops) marks.Add(Pillar(d, new Color(1f, 0.75f, 0.2f), 4f));
            else if (mode == Mode.Hide) for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20f; Vector3 p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Area; RaycastHit h; if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out h, 160f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = h.point.y; else p.y = centre.y; GameObject g = new GameObject("Sinir"); g.transform.position = p; MeshFactory.Cylinder(g.transform, "Isik", new Vector3(0f, 3f, 0f), 0.16f, 6f, MaterialLibrary.Neon(new Color(1f, 0.35f, 0.3f), "fun_sinir"), 6); Clean(g); marks.Add(g); }
        }
        static void Clean(GameObject g) { foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c); }
        static GameObject Pillar(Vector3 p, Color c, float r)
        {
            GameObject g = new GameObject("Hedef"); g.transform.position = p; Material m = MaterialLibrary.Neon(c, "fun_" + ColorUtility.ToHtmlStringRGB(c)); MeshFactory.Cylinder(g.transform, "Halka", new Vector3(0f, 0.08f, 0f), r, 0.08f, m, 32); MeshFactory.Cylinder(g.transform, "Isik", new Vector3(0f, 7f, 0f), 0.6f, 14f, m, 10); Clean(g); return g;
        }

        void Finish(string text, bool won, int money)
        {
            if (endAt > 0f) return; endAt = Time.unscaledTime + 9f; over = text; G.RaceLock = false; black.color = Color.clear; Big(text, 8f); if (money > 0) { G.AddMoney(money, true); G.AddXp(won ? 250 : 80); } Note(text + (money > 0 ? "  ·  +" + UIFactory.Money(money) : ""), won ? UITheme.Good : UITheme.Amber);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(won ? Sfx.Success : Sfx.Pickup, 0.8f); foreach (GameObject g in marks) if (g != null) Destroy(g); marks.Clear(); Waypoint.Clear(); Debug.Log("[Eglence] bitti: " + text + " odul=" + money);
        }
        void Close()
        {
            mode = Mode.None; men.Clear(); foreach (GameObject g in marks) if (g != null) Destroy(g); marks.Clear(); if (G != null) G.RaceLock = false; if (ui != null) ui.SetActive(false); endAt = -1f; race = null; car = null;
        }
        /// <summary>Leaves the running round.</summary>
        public static void Quit() { if (!Busy) return; Send("X|" + Me); I.Close(); Waypoint.Clear(); Note("Oyundan çıktın.", UITheme.Muted); }

        static float FlatD(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

        void Update()
        {
            if (N == null || G == null) return; Hook(); if (!NetSession.Playing) { if (mode != Mode.None) Close(); riders.Clear(); return; }
            Shared(); LobbyStart(); Heist(); if (mode == Mode.None || P == null) return; Man me = Mine; if (me == null) { Close(); return; }
            foreach (Man m in men) if (m.id != Me && !m.gone && N.Find(m.id) == null) m.gone = true;
            float t = T; Texts(t, me); if (endAt > 0f) { if (Time.unscaledTime > endAt) Close(); return; } Count(t);
            if (mode == Mode.Race) Racing(t, me); else if (mode == Mode.Hide) Hiding(t, me); else if (mode == Mode.Flag) Flagging(t, me); else Chasing(t, me);
        }
        void Count(float t) { int n = Mathf.CeilToInt(-t); if (t < 0f && n <= 3 && n != (int)lastBeep) { lastBeep = n; Big(n.ToString(), 1f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Hover, 0.8f); } if (t >= 0f && lastBeep != 0f) { lastBeep = 0f; if (mode != Mode.Hide) Big("BAŞLA!", 1.4f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Horn, 0.5f, 1.4f); if (mode != Mode.Cops || Mine.role == 0) G.RaceLock = false; } }

        // ---- the race
        void Racing(float t, Man me)
        {
            if (t < 0f) return; Vector3 pos = P.CurrentVehicle != null ? P.CurrentVehicle.transform.position : P.transform.position;
            if (me.time < 0f)
            {
                Vector3 goal = race.route[Mathf.Min(me.cp, race.route.Length - 1)]; float d = FlatD(goal, pos); me.frac = Mathf.Clamp01(1f - d / 260f);
                if (d < 24f && P.CurrentVehicle != null) { me.cp++; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.4f); if (me.cp >= race.route.Length) { me.time = t; Send("F|" + F(t)); if (firstDone < 0f) firstDone = t; if (ring != null) ring.SetActive(false); Waypoint.Clear(); Big(Place(me) + ". BİTİRDİN!", 3f); } else { ring.transform.position = race.route[me.cp]; Waypoint.Set(race.route[me.cp]); } }
                if (Time.unscaledTime > sendAt) { sendAt = Time.unscaledTime + 0.5f; Send("P|" + me.cp + "|" + F(me.frac), false); }
            }
            bool all = true; foreach (Man m in men) if (!m.gone && m.time < 0f) all = false; if (!all && t < limit && !(firstDone > 0f && t > firstDone + 60f)) return;
            int p = Place(me); bool fin = me.time > 0f; float share = !fin ? 0.1f : p == 1 ? 1f : p == 2 ? 0.6f : p == 3 ? 0.4f : 0.2f; Finish(fin ? p == 1 ? "KAZANDIN! Birincisin." : p + ". oldun. Birinci: " + Name(Order()[0].id) : "Yarış bitti. Birinci: " + Name(Order()[0].id), fin && p == 1, Mathf.RoundToInt(race.prize * share));
        }
        List<Man> Order() { List<Man> l = new List<Man>(men); l.Sort((a, b) => { bool x = a.time > 0f, y = b.time > 0f; if (x != y) return x ? -1 : 1; if (x) return a.time.CompareTo(b.time); int k = (b.cp + b.frac).CompareTo(a.cp + a.frac); return k != 0 ? k : a.order.CompareTo(b.order); }); return l; }
        int Place(Man m) { return Order().IndexOf(m) + 1; }

        // ---- hide-and-seek: role 1 seeks, role 0 hides, whoever is caught seeks as well
        void Hiding(float t, Man me)
        {
            bool blind = me.role == 1 && t < HideTime && !told.Contains(Me); black.color = new Color(0f, 0f, 0f, blind && t > -8f ? 0.985f : 0f); if (blind) { if (FlatD(P.transform.position, holdAt) > 0.6f) P.Teleport(holdAt, P.transform.eulerAngles.y); return; }
            if (t < HideTime) { Fence(me); return; } if (told.Add(ulong.MaxValue)) { Big(me.role == 1 ? "ARAMAYA BAŞLA!" : "EBE GELİYOR!", 2f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.3f); }
            if (me.role == 1) foreach (Man m in men) if (m.role == 0 && !m.gone && Near(m, 2.4f)) { Send("C|" + m.id); Caught(m.id, Me); break; }
            Fence(me); int left = 0; foreach (Man m in men) if (m.role == 0 && !m.gone) left++;
            if (left == 0) { bool first = !told.Contains(Me); Finish("Herkes bulundu! Ebe kazandı.", first, first ? 1500 : 300); } else if (t > limit) { bool ok = me.role == 0; Finish(ok ? "BULUNAMADIN! Saklananlar kazandı." : "Süre doldu, " + left + " kişi bulunamadı.", ok, ok ? 1500 : 300); }
        }
        bool Near(Man m, float r) { RemotePlayer p = N.Find(m.id); return p != null && p.HasState && !p.IsDead && Vector3.Distance(p.transform.position, P.transform.position) < r; }
        void Fence(Man me)
        {
            if (me.role != 0) return; bool far = FlatD(P.transform.position, centre) > Area || InteriorManager.I != null && InteriorManager.I.Inside; if (!far) { outside = 0f; return; } outside += Time.deltaTime; line.text = "<color=#FF4A5C>DAİREYE DÖN!  " + Mathf.CeilToInt(10f - outside) + "</color>"; if (outside > 10f) { outside = 0f; Send("C|" + Me); Caught(Me, Me); }
        }
        void Caught(ulong id, ulong by)
        {
            Man m = Get(id); if (m == null || m.role != 0 || endAt > 0f) return; m.pinged = false; if (id == Me) told.Add(Me);
            if (mode == Mode.Hide) { m.role = 1; string s = id == Me ? by == Me ? "Daireden çıktın, artık sen de ebesin!" : Name(by) + " seni buldu! Artık sen de ebesin." : Name(id) + (by == Me ? " yakalandı, buldun!" : " yakalandı."); Big(s, 3f); Note(s, UITheme.Amber); }
            else { m.role = 2; string s = id == Me ? "YAKALANDIN! " + Name(by) + " seni tuttu." : Name(id) + " yakalandı!"; Big(s, 3f); Note(s, UITheme.Amber); if (id == Me) { G.RaceLock = true; Invoke("Unlock", 4f); foreach (GameObject g in marks) if (g != null) Destroy(g); marks.Clear(); Waypoint.Clear(); } }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pump, 0.8f); Debug.Log("[Eglence] yakalandi " + id + " / " + by);
        }
        void Unlock() { if (G != null) G.RaceLock = false; }

        // ---- cops (role 1) and robbers (role 0)
        const float Head = 12f;
        void Chasing(float t, Man me)
        {
            if (t < 0f) return; if (me.role == 1 && t > Head && told.Add(ulong.MaxValue)) { G.RaceLock = false; Big("PEŞLERİNE DÜŞ!", 2f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.5f); }
            Vector3 pos = P.CurrentVehicle != null ? P.CurrentVehicle.transform.position : P.transform.position;
            if (me.role == 0)
            {
                if (Time.unscaledTime > pingAt) { pingAt = Time.unscaledTime + 15f; Send("G|" + V(pos)); }
                int best = -1; float bd = 1e9f; for (int i = 0; i < drops.Count; i++) if (!done.Contains(i)) { float d = FlatD(drops[i], pos); if (d < bd) { bd = d; best = i; } }
                if (best >= 0) { if (bd < 9f) { Send("D|" + best); Dropped(best, Me); } else if (!Waypoint.HasTarget) Waypoint.Set(drops[best]); }
            }
            else if (me.role == 1 && t > Head)
            {
                Man hit = null; foreach (Man m in men) if (m.role == 0 && !m.gone && Near(m, P.CurrentVehicle != null ? 7.5f : 4.5f)) hit = m; if (hit == null || touching != hit.id) { touch = 0f; touching = hit != null ? hit.id : ulong.MaxValue; }
                if (hit != null) { touch += Time.deltaTime; line.text = "TUTUKLANIYOR  %" + Mathf.RoundToInt(Mathf.Clamp01(touch / 3f) * 100f); if (touch > 3f) { touch = 0f; Send("C|" + hit.id); Caught(hit.id, Me); } }
            }
            int left = 0; foreach (Man m in men) if (m.role == 0 && !m.gone) left++; bool cop = me.role == 1;
            if (left == 0) Finish("Bütün hırsızlar yakalandı! Polis kazandı.", cop, cop ? 3000 : 500); else if (done.Count >= drops.Count) Finish("Malların hepsi teslim edildi! Hırsızlar kazandı.", !cop, me.role == 0 ? 4000 : 500); else if (t > limit) Finish("Süre doldu, hırsızlar kaçmayı başardı!", !cop, me.role == 0 ? 2500 : 500);
        }
        void Dropped(int k, ulong by) { if (mode != Mode.Cops || k < 0 || k >= drops.Count || !done.Add(k)) return; if (k < marks.Count && marks[k] != null) marks[k].SetActive(false); Waypoint.Clear(); string s = (by == Me ? "Teslim ettin!" : Name(by) + " bir teslimat yaptı!") + "  " + done.Count + "/" + drops.Count; Big(s, 2f); Note(s, UITheme.Amber); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f); }

        // ================================================================== messages
        NetSession hookedTo;
        void Hook() { if (hookedTo == N) return; hookedTo = N; N.FunReceived += Got; }
        void Got(ulong from, string text)
        {
            if (P == null || string.IsNullOrEmpty(text) || !NetSession.Playing) return; string[] q = text.Split('|'); Man m = Get(from);
            switch (q[0])
            {
                case "S": Start0(q); break;
                case "X": if (m != null) m.gone = true; break;
                case "P": if (mode == Mode.Race && m != null && q.Length > 2 && m.time < 0f) { m.cp = Mathf.Clamp((int)N0(q[1]), 0, race.route.Length); m.frac = Mathf.Clamp01(N0(q[2])); } break;
                case "F": if (mode == Mode.Race && m != null && m.time < 0f && q.Length > 1) { m.time = Mathf.Max(5f, N0(q[1])); m.cp = race.route.Length; if (firstDone < 0f) { firstDone = T; Big(Name(from) + " bitirdi! 60 saniyen var.", 3f); } } break;
                case "C": { ulong id; if (m != null && q.Length > 1 && ulong.TryParse(q[1], out id) && (id == from || m.role == 1)) Caught(id, from); break; }
                case "D": if (m != null && m.role == 0 && q.Length > 1) Dropped((int)N0(q[1]), from); break;
                case "G": if (m != null && m.role == 0 && q.Length > 1) { m.seen = V(q[1]); m.pinged = true; if (Mine != null && Mine.role == 1 && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Hover, 0.6f); } break;
                case "M": if (q.Length > 2) CityPlus.Told(NetSession.I.NameOf(from), q[1], N0(q[2])); break;
                case "Y": if (q.Length > 3 && q[2].Length > 0) FlagGot(from, (int)N0(q[1]), q[2][0], V(q[3])); break;
                case "R": Rides(from, q); break;
                case "V": if (q.Length > 2 && LeaderOf(q[1]) != Me) Shared0(q[1], q, from); break;
                case "K": if (q.Length > 1) { NomiNorth.NetPick(from, (int)N0(q[1]), q.Length > 2 ? (int)N0(q[2]) : -1); } break;
                case "T": if (q.Length > 1) claims[q[1]] = new KeyValuePair<ulong, float>(from, Time.unscaledTime + 60f); break;
                case "B": if (q.Length > 1 && LeaderOf(q[1]) == Me) NomiCity.NetPull(q[1], true); break;
                case "H": HeistGot(from, q); break;
            }
        }

        // ================================================================== the same train, bus and aircraft
        class Rider { public string key; public Vector3 at; public float yaw, walk; public bool sit; public float when; }
        readonly Dictionary<ulong, Rider> riders = new Dictionary<ulong, Rider>(); float rideAt, stateAt, allAt; string myKey = ""; Transform myRoot;
        /// <summary>The thing with this name in this player's city (null = not here).</summary>
        static Transform Find(string key) { return key.StartsWith("otb") ? NomiCity.NetBus(key) : key.StartsWith("uck") ? NomiAir.NetPlane(key) : NomiNorth.NetRide(key); }
        static string KeyOf(Transform seat, out Transform root) { string k = NomiCity.NetBusKey(seat, out root); if (k == null) k = NomiAir.NetPlaneKey(seat, out root); if (k == null) k = NomiNorth.NetRideKey(seat, out root); return k; }
        /// <summary>tren:2 (a carriage) belongs to tren.</summary>
        static string Whole(string key) { int i = key.IndexOf('/'); return i < 0 ? key : key.Substring(0, i); }
        void Shared()
        {
            if (!NomiCity.On || P == null) { myKey = ""; return; } float now = Time.unscaledTime;
            if (now > rideAt)
            {
                rideAt = now + 0.2f; Transform root = null; string k = P.FunSeat != null ? KeyOf(P.FunSeat, out root) : null; myRoot = root; if (k != null) { Vector3 l = root.InverseTransformPoint(P.FunSeat.position); float yaw = (Quaternion.Inverse(root.rotation) * P.FunSeat.rotation).eulerAngles.y; Send("R|" + k + "|" + V(l) + "|" + F(yaw) + "|" + F(P.FunWalk), false); if (myKey != k) Debug.Log("[Eglence] biniyorum " + k); }
                else if (myKey.Length > 0) Send("R|"); myKey = k ?? "";
            }
            if (now < stateAt) return; stateAt = now + 0.3f; HashSet<string> sent = new HashSet<string>();
            if (myKey.Length > 0) { string w = Whole(myKey); if (LeaderOf(w) == Me) { State(w); sent.Add(w); } else if (w.StartsWith("otb")) { bool p = NomiCity.NetPull(w, false); if (p && !pulled) Send("B|" + w); pulled = p; } } foreach (KeyValuePair<string, KeyValuePair<ulong, float>> c in claims) if (c.Value.Key == Me && now < c.Value.Value && LeaderOf(c.Key) == Me && sent.Add(c.Key)) State(c.Key);
            if (N.IsHost && now > allAt) { allAt = now + 3f; foreach (string b in NomiCity.NetBuses()) if (!sent.Contains(b) && LeaderOf(b) == Me) State(b); }
        }
        void State(string key) { string s = key.StartsWith("otb") ? NomiCity.NetBusState(key) : key.StartsWith("uck") ? NomiAir.NetState(key) : NomiNorth.NetState(key); if (s != null) Send("V|" + key + "|" + s, false); }
        void Shared0(string key, string[] q, ulong from) { if (!NomiCity.On) return; try { if (key.StartsWith("otb")) NomiCity.NetBusApply(key, q); else if (key.StartsWith("uck")) NomiAir.NetApply(key, q); else NomiNorth.NetApply(key, q, from); } catch (Exception e) { Debug.LogWarning("[Eglence] " + key + ": " + e.Message); } }
        /// <summary>The rider with the smallest number steers; an empty bus is steered by the founder of the game.</summary>
        readonly Dictionary<string, KeyValuePair<ulong, float>> claims = new Dictionary<string, KeyValuePair<ulong, float>>(); bool pulled;
        /// <summary>This player's city sent for a bus: for a minute it is the one that says where the bus is.</summary>
        public static void Claim(string key) { if (!NetSession.Playing || I == null) return; I.claims[key] = new KeyValuePair<ulong, float>(Me, Time.unscaledTime + 60f); Send("T|" + key); }
        public static void Kick() { if (I != null) I.stateAt = 0f; }
        public static void Pick(int k, int at) { Send("K|" + k + "|" + at); }
        public static bool Sits(string key) { if (I == null) return false; foreach (Rider r in I.riders.Values) if (r.key == key && Time.unscaledTime - r.when < 2.5f) return true; return false; }
        public static bool Car(string key, out Vector3 at, out float yaw) { at = Vector3.zero; yaw = 0f; if (I != null) foreach (Rider r in I.riders.Values) if (r.key == key && Time.unscaledTime - r.when < 2.5f) { at = r.at; yaw = r.yaw; return true; } return false; }
        ulong LeaderOf(string key)
        {
            ulong best = ulong.MaxValue; if (myKey.Length > 0 && Whole(myKey) == key) best = Me; foreach (KeyValuePair<ulong, Rider> r in riders) if (Time.unscaledTime - r.Value.when < 2.5f && Whole(r.Value.key) == key && r.Key < best) best = r.Key; if (best != ulong.MaxValue) return best; KeyValuePair<ulong, float> c; if (claims.TryGetValue(key, out c) && Time.unscaledTime < c.Value && (c.Key == Me || N.Find(c.Key) != null)) return c.Key; return N.IsHost ? Me : 0;
        }
        public static bool Leading(string key) { return !NetSession.Playing || I == null || I.LeaderOf(key) == Me; }
        /// <summary>Friends on board of this thing right now.</summary>
        public static List<ulong> With(string key) { List<ulong> l = new List<ulong>(); if (I != null && NetSession.Playing) foreach (KeyValuePair<ulong, Rider> r in I.riders) if (Time.unscaledTime - r.Value.when < 2.5f && Whole(r.Value.key) == key) l.Add(r.Key); return l; }
        /// <summary>Is a friend sitting or standing here (local place in the bus, aircraft or carriage)?</summary>
        public static bool Taken(string key, Vector3 at, float r = 0.45f) { if (I == null || I.riders.Count == 0) return false; foreach (Rider q in I.riders.Values) if (Time.unscaledTime - q.when < 2.5f && q.key == key && FlatD(q.at, at) < r && Mathf.Abs(q.at.y - at.y) < 1.2f) return true; return false; }
        void Rides(ulong from, string[] q)
        {
            if (q.Length < 5 || q[1].Length == 0) { riders.Remove(from); return; } Rider r; if (!riders.TryGetValue(from, out r)) riders[from] = r = new Rider(); if (r.key != q[1]) { r.key = q[1]; r.at = V(q[2]); if (Vector3.Distance(P.transform.position, N.Find(from) != null ? N.Find(from).transform.position : P.transform.position) < 80f) Note(Name(from) + (r.key.StartsWith("tren") ? " trene bindi" : r.key.StartsWith("otb") ? " otobüse bindi" : r.key.StartsWith("uck") ? " uçağa bindi" : " oyuncağa bindi"), UITheme.Cyan); }
            r.at = V(q[2]); r.yaw = N0(q[3]); r.walk = N0(q[4]); r.sit = r.walk < 0f; r.when = Time.unscaledTime;
        }
        /// <summary>Where a friend who rides something stands in this player's city.</summary>
        public static bool Seat(ulong id, out Transform root, out Vector3 at, out float yaw, out float walk)
        {
            root = null; at = Vector3.zero; yaw = 0f; walk = -1f; Rider r; if (I == null || !I.riders.TryGetValue(id, out r) || Time.unscaledTime - r.when > 2.5f) return false; root = Find(r.key); if (root == null) return false; at = r.at; yaw = r.yaw; walk = r.walk; return true;
        }
        /// <summary>A friend's flight that can still be joined: gate and friend.</summary>
        public static bool FriendFlight(out string gate, out string name, out Vector3 seat) { gate = name = null; seat = Vector3.zero; if (I == null) return false; foreach (KeyValuePair<ulong, Rider> r in I.riders) if (Time.unscaledTime - r.Value.when < 2.5f && r.Value.key.StartsWith("uck:")) { gate = r.Value.key.Substring(4); name = Name(r.Key); seat = r.Value.at; return true; } return false; }

        // ================================================================== the robbery with friends
        public static int MyRole; /* 0 none, 1 driver, 2 cameras, 3 vault */ static readonly string[] Roles = { "yok", "ŞOFÖR", "KAMERA", "KASA" };
        readonly Dictionary<ulong, int> role = new Dictionary<ulong, int>(); static float camsUntil = -99f, camUsed = -999f; string target = ""; Vector3 targetAt; float targetTill;
        public static void Role(int r) { MyRole = r; Send("H|rol|" + r); Note("Soygundaki işin: " + Roles[r], UITheme.Cyan); }
        public static string Crew() { string s = "Sen: " + Roles[MyRole]; if (I != null) foreach (KeyValuePair<ulong, int> r in I.role) if (r.Value > 0 && N.Find(r.Key) != null) s += "\n" + Name(r.Key) + ": " + Roles[r.Value]; return s; }
        static int Count0(int r) { int n = 0; if (I != null) foreach (KeyValuePair<ulong, int> q in I.role) if (q.Value == r && N.Find(q.Key) != null) n++; return n; }
        /// <summary>A friend at the cameras makes the alarm quiet, two at the vault drill faster.</summary>
        public static bool CamsOff { get { return NetSession.Playing && Time.unscaledTime < camsUntil; } }
        public static float Drill { get { return NetSession.Playing && (MyRole == 3 || MyRole == 0) ? Count0(3) > 0 ? 0.6f : Count0(1) + Count0(2) > 0 ? 0.8f : 1f : 1f; } }
        public static float PoliceDelay { get { return NetSession.Playing && Count0(1) > 0 ? 15f : 0f; } }
        /// <summary>The bag is shared in equal parts by everybody of the crew who is near; together there is half as much again.</summary>
        public static int Share(int loot, Vector3 at)
        {
            if (!NetSession.Playing || I == null) return loot; int n = 1; foreach (KeyValuePair<ulong, int> r in I.role) { RemotePlayer p = N.Find(r.Key); if (r.Value > 0 && p != null && Vector3.Distance(p.transform.position, at) < 260f) n++; } if (n == 1) return loot; int part = Mathf.RoundToInt(loot * 1.5f / n);
            foreach (KeyValuePair<ulong, int> r in I.role) { RemotePlayer p = N.Find(r.Key); if (r.Value > 0 && p != null && Vector3.Distance(p.transform.position, at) < 260f) N.SendFun(r.Key, "H|pay|" + part + "|" + n, true); } Note("Çanta " + n + " kişiye bölündü: herkese " + UIFactory.Money(part), UITheme.Good); return part;
        }
        /// <summary>Inside a bank or a jeweller's: the others learn where the job is.</summary>
        public static void AtJob(string name, Vector3 at) { if (NetSession.Playing && I != null && (MyRole > 0 || Count0(1) + Count0(2) + Count0(3) > 0)) Send("H|is|" + name.Replace('|', ' ') + "|" + V(at)); }
        public static bool CanCut(out string why) { why = null; if (I == null || Time.unscaledTime > I.targetTill) { why = "Önce kasacı arkadaşın bankaya ya da kuyumcuya girsin."; return false; } if (FlatD(P.transform.position, I.targetAt) > 70f) { why = I.target + " yakınına git (70 m)."; return false; } if (Time.unscaledTime - camUsed < 150f) { why = "Kesici soğuyor: " + Mathf.CeilToInt(150f - Time.unscaledTime + camUsed) + " sn"; return false; } return true; }
        public static void Cut() { string w; if (!CanCut(out w)) { Note(w, UITheme.Amber); return; } camUsed = Time.unscaledTime; Send("H|kam"); Note("Kameralar 90 saniye karanlık!", UITheme.Good); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Impact, 0.5f, 0.7f); }
        float paidAt = -99f;
        void HeistGot(ulong from, string[] q)
        {
            if (q.Length < 2) return; if (q[1] == "rol" && q.Length > 2) { int r = Mathf.Clamp((int)N0(q[2]), 0, 3), old; role.TryGetValue(from, out old); role[from] = r; if (r != old) Note("Soygun ekibi: " + Name(from) + " = " + Roles[r], UITheme.Cyan); }
            else if (q[1] == "is" && q.Length > 3) { target = q[2]; targetAt = V(q[3]); targetTill = Time.unscaledTime + 300f; if (MyRole > 0) { Note(Name(from) + " içeride: " + target + (MyRole == 2 ? "  ·  telefondan kameraları kapat" : MyRole == 1 ? "  ·  arabayı kapıya çek" : ""), UITheme.Amber); Waypoint.Set(targetAt); } }
            else if (q[1] == "kam") { camsUntil = Time.unscaledTime + 90f; Note(Name(from) + " kameraları kapattı: 90 saniyen var!", UITheme.Good); }
            else if (q[1] == "pay" && q.Length > 3 && MyRole > 0 && Time.unscaledTime - paidAt > 60f) { paidAt = Time.unscaledTime; int m = Mathf.Clamp((int)N0(q[2]), 0, 350000); G.AddMoney(m, true); Note("SOYGUN PAYIN: +" + UIFactory.Money(m), UITheme.Good); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f); Debug.Log("[Eglence] pay " + m); }
        }
        int known; void Heist() { int n = 0; foreach (RemotePlayer r in N.Remotes) if (r != null) n++; if (n != known) { known = n; if (MyRole > 0) Send("H|rol|" + MyRole); } }

        // ================================================================== picked in the lobby
        public static int LobbyPick; public static readonly string[] LobbyNames = { "SERBEST", "YARIŞ", "SAKLAMBAÇ", "HIRSIZ POLİS", "BAYRAK KAPMACA" }; float lobbyAt = -1f; bool lobbyDone;
        public static void LobbyReset() { if (I != null) { I.lobbyDone = false; I.lobbyAt = -1f; } }
        void LobbyStart()
        {
            if (lobbyDone || LobbyPick == 0 || !N.IsHost || !N.GameStarted || G.Phase != GamePhase.Playing || G.InCutscene) return; if (lobbyAt < 0f) lobbyAt = Time.unscaledTime + 12f; if (Time.unscaledTime < lobbyAt) return; if (Cannot() != null) { lobbyAt = Time.unscaledTime + 5f; return; }
            lobbyDone = true; Begin((Mode)LobbyPick, LobbyPick == 1 ? FirstRace() : "");
        }
        /// <summary>The races of the city the player is in.</summary>
        public static List<StreetRaceDef> RaceList() { List<StreetRaceDef> l = new List<StreetRaceDef>(); if (StreetRaceSystem.I != null && P != null) foreach (StreetRaceDef r in StreetRaceSystem.I.Races) if (r.route != null && r.route.Length > 1 && FlatD(r.start, P.transform.position) < 3200f) l.Add(r); return l; }
        public static string FirstRace() { List<StreetRaceDef> l = RaceList(); StreetRaceDef d = l.Find(r => r.id != "kart"); return d != null ? d.id : ""; }

        // ================================================================== on the screen
        GameObject ui; Image black; Text title, clock, line, list, big; float bigTill;
        GameObject Ui()
        {
            if (ui != null) return ui; ui = new GameObject("OnlineFunUI"); DontDestroyOnLoad(ui); Canvas c = ui.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 45; CanvasScaler s = ui.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920f, 1080f); s.matchWidthOrHeight = 0.5f;
            black = UIFactory.Img(ui.transform, "Karanlik", UIFactory.White, Color.clear); RectTransform p = UIFactory.Panel(UIFactory.Place(ui.transform, "Yer", new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(560f, 96f)), "Kart", new Color(0.02f, 0.03f, 0.05f, 0.82f), 14f);
            title = UIFactory.Label(p, "Ad", "", 20, UITheme.Cyan, TextAnchor.UpperLeft, UITheme.Display); Pad(title, 20, 12); clock = UIFactory.Label(p, "Sure", "", 34, UITheme.White, TextAnchor.UpperRight, UITheme.Display); Pad(clock, 20, 8); line = UIFactory.Label(p, "Satir", "", 20, UITheme.White, TextAnchor.LowerLeft); Pad(line, 20, 14);
            RectTransform q = UIFactory.Place(ui.transform, "Liste", new Vector2(1f, 0.5f), new Vector2(-36f, 60f), new Vector2(330f, 330f)); list = UIFactory.Label(q, "Metin", "", 21, UITheme.White, TextAnchor.UpperRight); big = UIFactory.Label(UIFactory.Place(ui.transform, "Buyuk", new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(1500f, 130f)), "Yazi", "", 54, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display); return ui;
        }
        static void Pad(Text t, float x, float y) { t.rectTransform.offsetMin = new Vector2(x, y); t.rectTransform.offsetMax = new Vector2(-x, -y); }
        void Big(string t, float s) { Ui(); big.text = t; bigTill = Time.unscaledTime + s; }
        void Texts(float t, Man me)
        {
            if (Time.unscaledTime > bigTill) big.text = ""; float left = t < 0f ? -t : mode == Mode.Hide && t < HideTime ? HideTime - t : mode == Mode.Race ? t : limit - t; clock.text = (int)(Mathf.Max(0f, left) / 60f) + ":" + ((int)Mathf.Max(0f, left) % 60).ToString("00");
            title.text = mode == Mode.Race ? race.name : mode == Mode.Flag ? FlagTitle(me) : mode == Mode.Hide ? "SAKLAMBAÇ  ·  " + (me.role == 1 ? "EBE" : "SAKLANAN") : "HIRSIZ POLİS  ·  " + (me.role == 1 ? "POLİS" : me.role == 0 ? "HIRSIZ" : "YAKALANDIN");
            if (outside <= 0f && touch <= 0f && (mode != Mode.Flag || t < 0f)) line.text = t < 0f ? "Hazırlan…" : mode == Mode.Race ? "Nokta " + Mathf.Min(me.cp, race.route.Length) + "/" + race.route.Length + "   ·   " + Place(me) + ". sıra" : mode == Mode.Hide ? t < HideTime ? me.role == 1 ? "Gözler kapalı, say!" : "Saklan!" : me.role == 1 ? "Dokunacak kadar yaklaş" : "Kıpırdama, bulunma!" : me.role == 1 ? t < Head ? "Hırsızlar kaçıyor…" : "Yanında 3 saniye dur" : me.role == 0 ? "Teslimat " + done.Count + "/" + drops.Count : "Tur bitene kadar izle";
            string s = ""; if (mode == Mode.Race) { int i = 1; foreach (Man m in Order()) { s += i++ + ".  " + (m.id == Me ? "<color=#00E5FF>SEN</color>" : Name(m.id)) + (m.time > 0f ? "  " + (int)(m.time / 60f) + ":" + (m.time % 60f).ToString("00.0", C) : m.gone ? "  çıktı" : "") + "\n"; } }
            else foreach (Man m in men) s += (m.id == Me ? "<color=#00E5FF>SEN</color>" : Name(m.id)) + "  " + (m.gone ? "çıktı" : mode == Mode.Flag ? FlagRow(m) : mode == Mode.Hide ? m.role == 1 ? "<color=#FF4A5C>ebe</color>" : "<color=#5BE08A>saklı</color>" : m.role == 1 ? "<color=#4C9BFF>polis</color>" : m.role == 0 ? "<color=#FFB020>hırsız</color>" : "<color=#8FA0B8>yakalandı</color>") + "\n"; list.text = s;
        }
        /// <summary>For the tests.</summary>
        public static void Qa(string[] q)
        {
            string a = q.Length > 2 ? q[2] : ""; float v = q.Length > 3 ? N0(q[3]) : 0f; string s = "";
            switch (a)
            {
                case "yaris": Begin(Mode.Race, q.Length > 3 ? q[3] : FirstRace()); break; case "sakla": Begin(Mode.Hide); break; case "polis": Begin(Mode.Cops); break; case "bayrak": Begin(Mode.Flag); break; case "cik": Quit(); break;
                case "git": { Vector3 t = QaGoal(); if (t != Vector3.zero) { Vehicle c = P.CurrentVehicle; if (c != null) { c.transform.position = t + Vector3.up * 0.5f; if (c.rb != null) { c.rb.position = c.transform.position; c.rb.linearVelocity = Vector3.zero; } } else P.Teleport(t, 0f); } break; }
                case "bin": NomiNorth.I.QaRide(q[3]); break; case "rol": Role((int)v); break; case "is": AtJob("Deneme Bankası", P.transform.position); break; case "kes": Cut(); break; case "pay": G.AddMoney(Share((int)v, P.transform.position), true); break; case "ucak": NomiAir.JoinFriend(); break;
                case "acik": N.FindGames((l, why) => Debug.Log("[Eglence] acik oyun " + (l != null ? l.Count.ToString() : why))); break; case "yanina": foreach (RemotePlayer r in N.Remotes) if (r != null) P.Teleport(r.transform.position + Vector3.right * 1.6f, 0f); break;
            }
            foreach (RemotePlayer r in N.Remotes) if (r != null) s += " | " + r.DisplayName + " " + Vector3.Distance(r.transform.position, P.transform.position).ToString("0.0", C) + "m"; Debug.Log("[Eglence] " + a + " " + QaState() + s + " tren=" + NomiNorth.QaNet() + " para=" + G.Money + " oturum=" + N.Status + " kurucu=" + N.IsHost);
        }
        public static string QaState() { return Now0 + " t=" + (Busy ? I.T.ToString("0.0", C) : "-") + " adam=" + (I != null ? I.men.Count : 0) + " rol=" + (Busy && I.Mine != null ? I.Mine.role : -1) + " cp=" + (Busy && I.Mine != null ? I.Mine.cp : -1) + " binen=" + (I != null ? I.riders.Count : 0) + " ben=" + (I != null ? I.myKey : ""); }
        public static Vector3 QaGoal() { if (I == null || !Busy) return Vector3.zero; if (I.mode == Mode.Race) return I.race.route[Mathf.Min(I.Mine.cp, I.race.route.Length - 1)]; if (I.mode == Mode.Flag) { int k = I.Mine.role & 1; return I.flags[1 - k].by == Me ? I.drops[k] : I.flags[1 - k].at; } if (I.mode == Mode.Cops && I.Mine.role == 0) for (int i = 0; i < I.drops.Count; i++) if (!I.done.Contains(i)) return I.drops[i]; foreach (RemotePlayer r in N.Remotes) if (r != null && I.Mine.role == 1) return r.transform.position + Vector3.right * 1.5f; return Vector3.zero; }
    }
}
