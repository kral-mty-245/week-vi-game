using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7, life of the cities: kumpir and waffle counter, a school day, a film set, apartment lobbies with bells, playgrounds, seasonal
    /// events, street weddings, match nights and street markets, shutters at night and the sounds of the quarters.
    /// </summary>
    public partial class CityPlus : MonoBehaviour
    {
        public static CityPlus I;
        class Spot { public Vector3 p; public float r; public Func<string> say; public Action act; }
        class Man { public CharacterRig r; public Transform t; public Vector3 to; public float v; public bool there; }
        readonly List<Spot> spots = new List<Spot>(); static readonly System.Random dice = new System.Random();
        static GameManager G { get { return GameManager.I; } } static PlayerController Pl { get { return GameManager.I.Player; } } static Vector3 Me { get { return GameManager.I.Player.transform.position; } }
        static float Hour { get { return G != null && G.DayNight != null ? G.DayNight.TimeOfDay : 12f; } }
        static InteriorManager.ChoiceOption O(string s, Action a, Color c) { return new InteriorManager.ChoiceOption(s, () => { InteriorManager.I.CloseChoice(); if (a != null) a(); }, c); }
        static void Ask(string title, string body, params InteriorManager.ChoiceOption[] o) { InteriorManager.I.ShowChoice(title, body, new List<InteriorManager.ChoiceOption>(o)); }
        static void Sound(Sfx s, float v = 0.7f, float pitch = 1f) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(s, v, pitch); }
        static void Sound(Sfx s, Vector3 at, float v = 0.7f, float pitch = 1f) { if (AudioManager.I != null) AudioManager.I.PlaySfx(s, at, v, pitch); }
        static void Say(string who, string s, float sec = 4f) { Subtitles.Say(who, s, UITheme.Amber, sec); }
        static T One<T>(T[] a) { return a[dice.Next(a.Length)]; }
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static Material M(Color c) { return MaterialLibrary.Cloth(c); }
        const int GroundMask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer));
        static Vector3 Feet(Vector3 p, float up = 3f) { RaycastHit h; return Physics.Raycast(p + Vector3.up * up, Vector3.down, out h, up + 9f, GroundMask, QueryTriggerInteraction.Ignore) ? h.point : p; }
        void Add(Vector3 p, float r, Func<string> say, Action act) { spots.Add(new Spot { p = p, r = r, say = say, act = act }); }

        // ------------------------------------------------------------------ which city
        /// <summary>0 Los Angeles, 1 Ortaköy, 2 NOMI City, -1 nowhere yet.</summary>
        public static int Place { get { if (NomiCity.On) return NomiCity.I != null ? 2 : -1; if (OrtakoyMap.PlayerInside) return 1; return G != null && G.City != null && G.City.Built ? 0 : -1; } }
        int place = -1; float settle; Transform root;
        void Awake() { I = this; }
        bool Calm { get { return G != null && G.Player != null && G.Phase == GamePhase.Playing && !StoryMode.InMission && !G.OnlineMode; } }

        void Update()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) return; float dt = Time.deltaTime; int now = Place;
            if (now != place) { settle += dt; if (settle > 1.2f) { settle = 0f; Leave(); place = now; if (now >= 0) Build(); } return; } settle = 0f; if (place < 0) return;
            TickKids(dt); TickEvent(dt); TickShutters(dt); TickSounds(dt); TickSet(dt); TickSeason(dt);
        }
        void Leave() { EndEvent(); spots.Clear(); kids.Clear(); swings.Clear(); horns.Clear(); foreach (Shutter s in shutters) if (s.g != null) Destroy(s.g); shutters.Clear(); if (root != null) Destroy(root.gameObject); root = null; airbag = null; crane = null; kite = null; }
        void Build()
        {
            float t = Time.realtimeSinceStartup; root = new GameObject("SehirArti").transform; Physics.SyncTransforms();
            foreach (Action a in new Action[] { Doors, Playground, Kumpir, School, FilmPlace, Season, Horns }) { try { a(); } catch (Exception e) { Debug.LogError("[Sehir+] " + a.Method.Name + ": " + e); } }
            nextEvent = Time.time + 80f; Debug.Log("[Sehir+] yer " + place + " nokta " + spots.Count + " kapi " + doors + " " + ((Time.realtimeSinceStartup - t) * 1000f).ToString("0") + " ms");
        }

        bool Free { get { return G != null && G.Phase == GamePhase.Playing && G.CanControl && !G.IsModalOpen && !G.InVehicle && Pl != null && Pl.FunSeat == null && !InteriorManager.I.Inside; } }
        void LateUpdate()
        {
            if (G == null || place < 0 || !Free) return; Spot b = null; float best = 1e9f; Vector3 me = Me; for (int i = 0; i < spots.Count; i++) { float d = (spots[i].p - me).sqrMagnitude; if (d < spots[i].r * spots[i].r && d < best) { best = d; b = spots[i]; } }
            if (b == null) return; string t = b.say(); if (string.IsNullOrEmpty(t)) return; if (G.Hud != null) G.Hud.SetPrompt(t); if (GInput.GetKeyDown(KeyCode.E)) b.act();
        }

        /// <summary>A free, flat piece of ground near a point.</summary>
        bool Plot(Vector3 near, float r0, float r1, float hw, float hd, out Vector3 at, out float yaw, int tries = 260)
        {
            System.Random r = new System.Random(77 + (int)(near.x + near.z) + place * 31); at = near; yaw = 0f; for (int i = 0; i < tries; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Lerp(r0, r1, (i + (float)r.NextDouble()) / tries); Vector3 p = near + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d); RaycastHit h; if (!Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out h, 90f, GroundMask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.97f) continue; p = h.point; if (Mathf.Abs(p.y - Feet(near).y) > 14f) continue;
                if (Road(p, Mathf.Max(hw, hd) + 2f)) continue; Quaternion q = Quaternion.Euler(0f, yaw = r.Next(4) * 90f, 0f); bool ok = true; for (int k = 0; k < 9 && ok; k++) { Vector3 c = p + q * new Vector3((k % 3 - 1) * hw, 0f, (k / 3 - 1) * hd); RaycastHit g; ok = Physics.Raycast(c + Vector3.up * 40f, Vector3.down, out g, 60f, GroundMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(g.point.y - p.y) < 0.35f && !Swimmers.OverWater(c + Vector3.up * 0.2f); }
                if (!ok || Physics.CheckBox(p + Vector3.up * 2.6f, new Vector3(hw, 2f, hd), q, GroundMask, QueryTriggerInteraction.Ignore)) continue; at = p; return true;
            }
            return false;
        }
        bool Road(Vector3 p, float pad)
        {
            if (place == 1) return OrtakoyMap.OnStreet(p, pad); if (place == 2) { Vector3 l; float y; return NomiCity.LaneNear(p, out l, out y) && (l - p).magnitude < pad + 5f; }
            int a, b; Vector3 c, t; return CityGenerator.NearestRoadPoint(p, out a, out b, out c, out t) && (new Vector2(c.x - p.x, c.z - p.z)).magnitude < pad + 7f;
        }
        Transform Group(string n, Vector3 at, float yaw) { Transform t = new GameObject(n).transform; t.SetParent(root, false); t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); return t; }
        static GameObject B(Transform p, string n, float x, float y, float z, float w, float h, float d, Material m, bool solid = false) { return MeshFactory.Box(p, n, new Vector3(x, y, z), new Vector3(w, h, d), m, solid); }
        Man Person(Vector3 at, float yaw, CharacterStyle st = null, Transform under = null)
        {
            GameObject g = new GameObject("SokakKisi"); g.transform.SetParent(under != null ? under : root, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); CharacterRig r = CharacterBuilder.Build(g.transform, st ?? CharacterBuilder.RandomStyle(new System.Random(dice.Next())), false, "IsKisi"); r.transform.localPosition = Vector3.zero; r.anim.SetMove(0f, true); return new Man { r = r, t = g.transform, to = at, there = true };
        }
        Man Child(Vector3 at, float yaw, int seed, Transform under) { GameObject g = new GameObject("Cocuk"); g.transform.SetParent(under, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); CharacterRig r = Folk.Child(g.transform, seed, Color.HSVToRGB((seed * 0.37f) % 1f, 0.65f, 0.85f)); r.transform.localPosition = Vector3.zero; r.anim.SetMove(0f, true); return new Man { r = r, t = g.transform, to = at, there = true }; }
        static void Walk(Man m, float speed, float dt)
        {
            Vector3 d = m.to - m.t.position; d.y = 0f; if (d.magnitude < 0.25f) { if (!m.there) { m.there = true; m.r.anim.SetMove(0f, true); } return; } m.there = false; float s = Mathf.Min(speed * dt, d.magnitude); Vector3 p = m.t.position + d.normalized * s; if (Time.frameCount % 4 == (m.t.GetHashCode() & 3)) p.y = Feet(p, 1.2f).y; m.t.position = p; m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(d), dt * 8f); m.r.anim.SetMove(speed, true);
        }

        // ------------------------------------------------------------------ 50 every apartment house: door, bells, lobby, stairs, one floor
        int doors; static readonly Vector3 LobbyAt = new Vector3(3400f, 0f, 3500f); GameObject lobby; Vector3 from; float fromYaw; int house; readonly Light[] lobbyLamp = new Light[2]; readonly bool[] rung = new bool[4]; bool eyes; float bellAt = -1f; int bellDoor;
        void Doors()
        {
            doors = 0; Material dark = MaterialLibrary.CarPaint(C(0.14f, 0.11f, 0.1f)), glass = MaterialLibrary.DarkGlass, brass = MaterialLibrary.Metal;
            if (place == 0) foreach (LaLook.Shell sh in LaLook.Houses())
            {
                Transform t = sh.t; Vector3 n = -t.forward; Vector3 at = t.TransformPoint(new Vector3(0f, 0.02f, -sh.d * 0.5f)), o = Feet(at + n * 1.3f); if (Mathf.Abs(o.y - at.y) > 0.8f || Physics.CheckSphere(o + Vector3.up * 1.3f + n * 0.3f, 0.45f, GroundMask, QueryTriggerInteraction.Ignore) || Swimmers.OverWater(o + Vector3.up * 0.3f)) continue;
                Transform d = Group("ApartmanKapisi", new Vector3(at.x, o.y, at.z), Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg); B(d, "Kasa", 0f, 1.35f, -0.05f, 1.9f, 2.7f, 0.12f, dark); B(d, "Cam", 0f, 1.25f, -0.12f, 1.5f, 2.3f, 0.04f, glass); B(d, "Kol", 0.1f, 1.1f, -0.17f, 0.04f, 0.5f, 0.05f, brass); B(d, "Sundurma", 0f, 2.85f, -0.55f, 2.5f, 0.12f, 1.1f, dark); B(d, "Ziller", 1.25f, 1.4f, -0.06f, 0.24f, 0.42f, 0.05f, brass); B(d, "Isik", 0f, 2.76f, -0.6f, 0.7f, 0.04f, 0.2f, MaterialLibrary.Neon(C(1f, 0.85f, 0.6f), "apt_isik")); Door(o, n);
            }
            else if (place == 1) foreach (OrtakoyMap.Balcony b in OrtakoyMap.I.balconies) { Vector3 n = b.outward; n.y = 0f; Vector3 w = OrtakoyMap.Offset + b.door; if (b.door.z < -3000f) w = b.door; Door(Feet(w + n.normalized * 0.7f), n.normalized); }
            else if (place == 2) { int k = 0; foreach (KeyValuePair<Vector3, Vector3> f in NomiCity.Fronts(70f, 620f, 60)) { if (++k <= 12) continue; Door(Feet(f.Key + f.Value * 0.9f), f.Value); } }
        }
        void Door(Vector3 p, Vector3 n) { doors++; int id = Mathf.Abs(Mathf.RoundToInt(p.x * 13f) * 31 + Mathf.RoundToInt(p.z * 7f)); float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg; Add(p, 1.7f, () => "[E]  Apartmana gir", () => EnterLobby(p, yaw, id)); }
        void EnterLobby(Vector3 back, float yaw, int id)
        {
            if (G.Wanted > 1) { G.Notify("Kapıcı kapıyı açmıyor: polis peşinde!", UITheme.Bad); return; }
            if (lobby == null) LobbyRoom(); lobby.SetActive(true); house = id; from = back; fromYaw = yaw; for (int i = 0; i < 4; i++) rung[i] = false; bellAt = -1f; InteriorManager.I.BeginExternal(back, LobbyTick); Pl.Teleport(LobbyAt + new Vector3(0f, 0.08f, -3.4f), 0f); Eyes(true); Sound(Sfx.Door);
        }
        void Eyes(bool on) { CameraRig c = CameraRig.Instance; if (c == null) return; if (on) { eyes = c.FirstPerson; c.FirstPerson = true; c.Yaw = 0f; } else if (!eyes) { c.FirstPerson = false; if (Pl.Avatar != null) Pl.Avatar.SetFirstPerson(false); } }
        static readonly string[] Names = { "AYDIN", "YILMAZ", "DEMİR", "KAYA", "ŞAHİN", "ÇELİK", "KOÇ", "ARSLAN", "SMITH", "GARCIA", "MILLER", "JONES", "LOPEZ", "TAŞ", "ÖZ", "ACAR" };
        string Flat(int i) { return Names[(house / 7 + i * 5) % Names.Length]; }
        string LobbyTick(bool can, Vector3 p)
        {
            p -= LobbyAt; bool e = can && GInput.GetKeyDown(KeyCode.E); if (bellAt > 0f && Time.time > bellAt) { bellAt = -1f; Answer(bellDoor); }
            if (p.y < 1f && p.z < -2.7f) { if (e) { InteriorManager.I.EndExternal(); Eyes(false); Pl.Teleport(from + Vector3.up * 0.1f, fromYaw); lobby.SetActive(false); Sound(Sfx.Door); } return "[E]  Sokağa çık"; }
            if (p.y < 1f && p.x < -1.3f && p.z < 0.5f) { if (e) { int k = (house + G.DayNight.GetHashCode()) % 5; G.Notify(k == 0 ? "Posta kutusunda bir pizza broşürü var: BÜYÜK BOY $9" : k == 1 ? "Kutu boş, içinde sadece bir örümcek var." : "Kutular kilitli. Başkasının mektubu okunmaz.", UITheme.Muted); } return "[E]  Posta kutularına bak"; }
            if (p.y > 2.4f) for (int i = 0; i < 4; i++) { Vector3 d = Bell(i); if ((new Vector2(p.x - d.x, p.z - d.z)).magnitude > 1.25f) continue; if (rung[i]) return "DAİRE " + (i + 1) + "  ·  " + Flat(i); if (e && bellAt < 0f) { rung[i] = true; bellDoor = i; bellAt = Time.time + 1.6f; Sound(Sfx.Phone, 0.5f, 1.5f); } return "[E]  Zile bas  ·  DAİRE " + (i + 1) + "  ·  " + Flat(i); }
            return p.y > 2.4f ? "1. KAT" : "Apartman girişi   ·   merdivenden yukarı çık";
        }
        static Vector3 Bell(int i) { return new Vector3(i % 2 == 0 ? -1.9f : 1.9f, 3f, i < 2 ? 5.2f : 8.4f); }
        void Answer(int i)
        {
            int k = (house / 3 + i * 7) % 9; string who = "DAİRE " + (i + 1); Sound(k == 0 || k == 5 ? Sfx.DogBark : Sfx.Door, 0.6f);
            if (k == 0) G.Notify("Ses yok, sadece bir köpek havlıyor. Evde kimse yok.", UITheme.Muted);
            else if (k == 1) { Say(who, "Hoş geldin evladım! Çay yeni demlendi, al bir bardak iç de öyle git."); G.HealPlayer(15); G.Notify("Bir bardak çay  ·  can +15", UITheme.Good); }
            else if (k == 2) Say(who, "Broşür istemiyoruz, süpürge de istemiyoruz. İyi günler!");
            else if (k == 3) { if (G.Player == null) return; Ask(who, "Ah iyi ki geldin! Ampulüm patladı, boyum yetişmiyor. Değiştirir misin?", O("Tabii, hemen", () => { Say(who, "Allah razı olsun! Al şu harçlığı."); G.AddMoney(40); G.AddXp(10); G.Notify("Ampul takıldı  ·  +$40", UITheme.Good); Sound(Sfx.Cash); }, UITheme.Good), O("Acelem var", () => Say(who, "Neyse, komşuyu beklerim artık."), UITheme.Muted)); }
            else if (k == 4) Say(who, "Şşşt! Bebek yeni uyudu, zile basma lütfen.");
            else if (k == 5) Say(who, "Fındık, dur! Korkma, ısırmaz o. Kime bakmıştın?");
            else if (k == 6) Say(who, "Üst kattakiler sensen söyle, gece on ikide matkap çalıştırılmaz!");
            else if (k == 7) { Say(who, "Kargocu musun? Değil misin? O zaman yanlış geldin canım."); }
            else { Say(who, "Aaa, ben de tam kek çıkarmıştım. Bir dilim al bakalım!"); G.HealPlayer(20); G.Notify("Sıcak kek  ·  can +20", UITheme.Good); }
        }
        void LobbyRoom()
        {
            lobby = new GameObject("Apartman"); lobby.transform.position = LobbyAt; Transform r = lobby.transform; Material wall = M(C(0.86f, 0.82f, 0.74f)), low = M(C(0.45f, 0.52f, 0.5f)), floor = MaterialLibrary.Concrete, white = M(C(0.93f, 0.92f, 0.9f)), wood = MaterialLibrary.Wood, met = MaterialLibrary.Metal; const float L = 10f;
            B(r, "Zemin", 0f, -0.05f, 3f, 6f, 0.1f, 14f, floor, true); foreach (float s in new[] { -1f, 1f }) { B(r, "Duvar", 3f * s, 3f, 3f, 0.1f, 6.2f, 14f, wall, true); B(r, "Lambri", 2.94f * s, 0.6f, -1f, 0.04f, 1.2f, 6f, low); } B(r, "Duvar", 0f, 3f, -4f, 6f, 6.2f, 0.1f, wall, true); B(r, "Duvar", 0f, 3f, L, 6f, 6.2f, 0.1f, wall, true); B(r, "Tavan", 0f, 6f, 3f, 6f, 0.1f, 14f, white, true);
            B(r, "Kapi", 0f, 1.2f, -3.92f, 1.7f, 2.4f, 0.06f, MaterialLibrary.CarPaint(C(0.14f, 0.11f, 0.1f))); B(r, "KapiCam", 0f, 1.3f, -3.87f, 1.3f, 1.9f, 0.03f, MaterialLibrary.Neon(C(0.75f, 0.85f, 0.95f), "lobi_gun")); B(r, "Paspas", 0f, 0.02f, -3f, 1.6f, 0.03f, 0.9f, M(C(0.3f, 0.2f, 0.15f)));
            for (int i = 0; i < 12; i++) { float y = 1.15f + (i / 4) * 0.32f, z = -2.3f + (i % 4) * 0.42f; B(r, "Posta", -2.86f, y, z, 0.2f, 0.28f, 0.38f, met); B(r, "Yarik", -2.75f, y + 0.07f, z, 0.02f, 0.03f, 0.24f, MaterialLibrary.Plastic); }
            // the first floor starts at z 3.6; stairs along the right half from z 0.2 to 3.6
            B(r, "Kat", 0f, 2.92f, 6.8f, 6f, 0.16f, 6.4f, floor, true); for (int i = 0; i < 12; i++) B(r, "Basamak", 1.5f, 0.125f + i * 0.25f, 0.35f + i * 0.28f, 2.8f, 0.25f, 0.3f, white); GameObject ramp = new GameObject("Rampa"); ramp.transform.SetParent(r, false); Vector3 a = new Vector3(1.5f, 0f, 0f), z1 = new Vector3(1.5f, 3f, 3.62f); ramp.transform.localPosition = (a + z1) * 0.5f; ramp.transform.localRotation = Quaternion.LookRotation(z1 - a); BoxCollider bc = ramp.AddComponent<BoxCollider>(); bc.size = new Vector3(2.8f, 0.1f, (z1 - a).magnitude); bc.center = new Vector3(0f, -0.05f, 0f);
            for (int i = 0; i < 6; i++) B(r, "Korkuluk", 0.08f, 1.4f + i * 0.5f, 0.4f + i * 0.56f, 0.05f, 1f, 0.05f, met); GameObject rail = B(r, "Tutamak", 0.08f, 2.45f, 1.9f, 0.07f, 0.07f, 4.3f, wood); rail.transform.localRotation = Quaternion.LookRotation(z1 - a); B(r, "KatKorkuluk", -1.45f, 3.5f, 3.65f, 3f, 1f, 0.06f, met, true); B(r, "KatAlt", -1.5f, 1.4f, 3.7f, 3f, 2.9f, 0.1f, wall, true);
            for (int i = 0; i < 4; i++) { Vector3 d = Bell(i); float s = Mathf.Sign(d.x); B(r, "Daire", 2.92f * s, 4.1f, d.z, 0.08f, 2.1f, 1f, wood); B(r, "Kol", 2.85f * s, 4f, d.z + 0.36f, 0.06f, 0.05f, 0.14f, met); B(r, "Zil", 2.9f * s, 4.3f, d.z - 0.72f, 0.05f, 0.14f, 0.1f, MaterialLibrary.Neon(C(1f, 0.7f, 0.3f), "lobi_zil")); B(r, "Paspas", 2.4f * s, 3.02f, d.z, 0.6f, 0.03f, 0.9f, M(C(0.4f, 0.16f, 0.14f))); B(r, "Ayakkabi", 2.55f * s, 3.06f, d.z + 0.7f, 0.3f, 0.1f, 0.12f, M(C(0.1f, 0.1f, 0.12f))); }
            B(r, "Pencere", 0f, 4.4f, L - 0.08f, 1.6f, 1.3f, 0.04f, MaterialLibrary.Neon(C(0.7f, 0.85f, 1f), "lobi_gun2")); B(r, "Saksi", -2.4f, 0.3f, 2.9f, 0.5f, 0.6f, 0.5f, M(C(0.6f, 0.3f, 0.2f)), true); MeshFactory.Sphere(r, "Bitki", new Vector3(-2.4f, 1f, 2.9f), new Vector3(0.9f, 1f, 0.9f), M(C(0.2f, 0.45f, 0.2f)));
            for (int i = 0; i < 2; i++) { Light l = new GameObject("Isik").AddComponent<Light>(); l.transform.SetParent(r, false); l.transform.localPosition = new Vector3(0f, i == 0 ? 4.6f : 5.5f, i == 0 ? -1f : 6.6f); l.type = LightType.Point; l.range = 12f; l.intensity = 16f; l.color = new Color(1f, 0.92f, 0.8f); lobbyLamp[i] = l; }
        }

        // ------------------------------------------------------------------ 96 playground and school exit
        class Swing { public Transform t; public float off; public Man kid; public bool slide; } readonly List<Swing> swings = new List<Swing>(); readonly List<Man> kids = new List<Man>(); Vector3 park; float parkYaw; bool parkOk; float kidThink; Transform kidRoot; Vector3 schoolDoor, schoolOut; bool schoolOk; int belled = -1; readonly List<Man> pupils = new List<Man>(); float pupilUntil;
        void Playground()
        {
            Vector3 c = place == 0 ? new Vector3(40f, 0f, 120f) : place == 1 ? OrtakoyMap.I.PitchMiddle : NomiCity.Spawn; parkOk = Plot(c, 25f, place == 0 ? 420f : 260f, 7f, 5.5f, out park, out parkYaw); if (!parkOk) { Debug.Log("[Sehir+] cocuk parki icin yer yok"); return; }
            Transform t = Group("CocukParki", park, parkYaw); Material red = MaterialLibrary.CarPaint(C(0.85f, 0.16f, 0.14f)), blue = MaterialLibrary.CarPaint(C(0.12f, 0.38f, 0.85f)), yel = MaterialLibrary.CarPaint(C(0.97f, 0.75f, 0.1f)), rub = M(C(0.32f, 0.42f, 0.3f)), met = MaterialLibrary.Metal; B(t, "Zemin", 0f, 0.03f, 0f, 14f, 0.06f, 11f, rub);
            // slide
            B(t, "Kule", -4.6f, 1.5f, -2.6f, 1.6f, 0.1f, 1.6f, yel, true); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) B(t, "Direk", -4.6f + x * 0.75f, 1.4f, -2.6f + z * 0.75f, 0.1f, 2.8f, 0.1f, blue, true); B(t, "Cati", -4.6f, 2.85f, -2.6f, 2f, 0.1f, 2f, red); GameObject s = B(t, "Kaydirak", -4.6f, 0.82f, -0.2f, 0.8f, 0.06f, 3.5f, red, true); s.transform.localRotation = Quaternion.Euler(24f, 0f, 0f); for (int i = 0; i < 5; i++) B(t, "Merdiven", -4.6f, 0.25f + i * 0.28f, -3.9f + i * 0.1f, 0.8f, 0.06f, 0.12f, met);
            // swings
            foreach (float x in new[] { -1.9f, 1.9f }) foreach (float z in new[] { -0.7f, 0.7f }) { GameObject p = B(t, "Ayak", 1.2f + x, 1.25f, -2.4f + z * 0.55f, 0.09f, 2.6f, 0.09f, blue, true); p.transform.localRotation = Quaternion.Euler(z > 0f ? -14f : 14f, 0f, 0f); } B(t, "Kiris", 1.2f, 2.5f, -2.4f, 4f, 0.1f, 0.1f, blue);
            for (int i = 0; i < 2; i++) { Transform w = new GameObject("Salincak").transform; w.SetParent(t, false); w.localPosition = new Vector3(0.35f + i * 1.7f, 2.46f, -2.4f); foreach (float x in new[] { -0.25f, 0.25f }) B(w, "Zincir", x, -0.95f, 0f, 0.03f, 1.9f, 0.03f, met); B(w, "Oturak", 0f, -1.92f, 0f, 0.6f, 0.05f, 0.28f, yel); swings.Add(new Swing { t = w, off = i * 1.3f }); }
            // seesaw, sand pit, benches
            B(t, "TahteraAyak", 4.9f, 0.3f, 2f, 0.3f, 0.6f, 0.3f, blue, true); Transform see = new GameObject("Tahterevalli").transform; see.SetParent(t, false); see.localPosition = new Vector3(4.9f, 0.62f, 2f); B(see, "Kalas", 0f, 0f, 0f, 0.3f, 0.07f, 3.4f, red); swings.Add(new Swing { t = see, off = 0f, slide = true });
            B(t, "Kum", -2.6f, 0.08f, 3f, 3.4f, 0.08f, 3f, M(C(0.85f, 0.74f, 0.52f))); foreach (float z in new[] { 1.45f, 4.55f }) B(t, "KumKenar", -2.6f, 0.14f, z, 3.6f, 0.22f, 0.14f, MaterialLibrary.Wood); foreach (float x in new[] { -4.35f, -0.85f }) B(t, "KumKenar", x, 0.14f, 3f, 0.14f, 0.22f, 3.2f, MaterialLibrary.Wood); MeshFactory.Bench(t, new Vector3(2f, 0.05f, 4.7f), 0f); MeshFactory.StreetLight(t, new Vector3(6.6f, 0f, -5f), 0f);
            Add(t.TransformPoint(new Vector3(0.35f, 0.1f, -1.5f)), 1.5f, () => Hour > 8f && Hour < 21f ? "[E]  Salıncağı salla" : null, () => { pushed = Time.time + 6f; Say("Çocuk", One(new[] { "Daha yükseğe! Daha yükseğe!", "Vuuuuh! Uçuyorum!", "Abi çok hızlı, dur dur! Yok yok, devam et!" })); });
        }
        float pushed;
        void TickKids(float dt)
        {
            bool day = Hour > 9f && Hour < 19.5f && !NearWar; float dist = parkOk ? (park - Me).magnitude : 1e9f; bool want = parkOk && day && dist < 130f; if (want && kidRoot == null)
            {
                kidRoot = new GameObject("ParkCocuklari").transform; kidRoot.SetParent(root, false); Quaternion q = Quaternion.Euler(0f, parkYaw, 0f); for (int i = 0; i < 7; i++) kids.Add(Child(Feet(park + q * new Vector3((float)dice.NextDouble() * 11f - 5.5f, 0f, (float)dice.NextDouble() * 4f + 0.5f)), dice.Next(360), 300 + i * 13, kidRoot));
                for (int i = 0; i < 2; i++) { Swing s = swings[i]; Man k = Child(s.t.position, parkYaw, 500 + i * 7, s.t); k.t.localPosition = new Vector3(0f, -2.28f, 0.05f); k.t.localRotation = Quaternion.identity; k.r.anim.SetSeated(true); s.kid = k; } Man mum = Person(Feet(park + q * new Vector3(2f, 0f, 3.6f)), parkYaw + 180f, null, kidRoot); mum.r.anim.SetTalking(true);
            }
            else if (!want && kidRoot != null && (dist > 150f || !day)) { Destroy(kidRoot.gameObject); kidRoot = null; kids.Clear(); foreach (Swing s in swings) if (s.kid != null) { Destroy(s.kid.t.gameObject); s.kid = null; } }
            if (dist < 90f) foreach (Swing s in swings) { if (s.slide) s.t.localRotation = Quaternion.Euler(kidRoot != null ? Mathf.Sin(Time.time * 1.6f) * 15f : 15f, 0f, 0f); else s.t.localRotation = Quaternion.Euler(kidRoot != null || Time.time < pushed ? Mathf.Sin(Time.time * 2.1f + s.off) * (Time.time < pushed ? 52f : 27f) : 0f, 0f, 0f); }
            if (kidRoot != null) { kidThink -= dt; if (kidThink < 0f) { kidThink = 0.8f; Man k = kids[dice.Next(kids.Count)]; k.to = park + Quaternion.Euler(0f, parkYaw, 0f) * new Vector3((float)dice.NextDouble() * 12f - 6f, 0f, (float)dice.NextDouble() * 9f - 3.5f); k.v = dice.Next(3) == 0 ? 3.6f : 1.8f; if (dice.Next(9) == 0 && dist < 35f) Sound(Sfx.Scream, k.t.position, 0.14f, 1.7f); } foreach (Man k in kids) Walk(k, Mathf.Max(1.4f, k.v), dt); }
            // the bell and the children coming out of school
            if (schoolOk)
            {
                float h = Hour; int b = h > 8.5f && h < 8.7f ? 1 : h > 12f && h < 12.2f ? 2 : h > 13f && h < 13.2f ? 3 : h > 15f && h < 15.2f ? 4 : 0; float sd = (schoolDoor - Me).magnitude; if (b != belled) { belled = b; if (b > 0 && sd < 110f && !InteriorManager.I.Inside) { StartCoroutine(Bell7(schoolDoor)); if (b == 4 && pupils.Count == 0) StartCoroutine(Exit7()); } }
                for (int i = pupils.Count - 1; i >= 0; i--) { Man k = pupils[i]; if (k.t == null) { pupils.RemoveAt(i); continue; } Walk(k, k.v, dt); if (k.there || (k.t.position - Me).magnitude > 140f || Time.time > pupilUntil) { Destroy(k.t.gameObject); pupils.RemoveAt(i); } }
            }
        }
        IEnumerator Bell7(Vector3 at) { for (int i = 0; i < 9; i++) { Sound(Sfx.MetalPing, at + Vector3.up * 4f, 0.9f, i % 2 == 0 ? 1.5f : 1.26f); yield return new WaitForSeconds(0.17f); } }
        IEnumerator Exit7()
        {
            pupilUntil = Time.time + 60f; Say("Müdür", "Koşmayın çocuklar, yavaş! Yarın ödevler kontrol edilecek!"); for (int i = 0; i < 14 && root != null; i++) { Man k = Child(schoolOut, dice.Next(360), 700 + i * 11, root); B(k.r.torso, "Canta", 0f, 0.25f, -0.2f, 0.26f, 0.32f, 0.14f, M(Color.HSVToRGB((i * 0.29f) % 1f, 0.7f, 0.8f))); Vector3 a; float y; k.to = StreetSpot.Find(schoolOut, 25f, 80f, false, out a, out y) ? a : schoolOut + Quaternion.Euler(0f, i * 26f, 0f) * Vector3.forward * 40f; k.v = dice.Next(2) == 0 ? 3.4f : 1.9f; k.there = false; pupils.Add(k); if (i % 4 == 1) Sound(Sfx.Scream, schoolOut, 0.12f, 1.8f); yield return new WaitForSeconds(0.55f); }
        }
        bool NearWar { get { return G.Wanted >= 2; } }

        // ------------------------------------------------------------------ 51 kumpir and waffle
        bool cooking;
        void Kumpir()
        {
            if (place != 1) return; IList<Vector3> st = OrtakoyMap.I.StallSpots; for (int i = 0; i < st.Count && i < 5; i++) { bool w = i == 1; if (i == 3) continue; Vector3 at = Feet(st[i] + OrtakoyMap.Offset); Man u = Person(Feet(at + new Vector3(-0.9f, 0f, 1.1f)), 180f); u.r.anim.SetTalking(i % 2 == 0); Add(at, 2.3f, () => cooking ? null : w ? "[E]  Waffle yaptır  ·  $9" : "[E]  Kumpir yaptır  ·  $12", () => StartCoroutine(Cook(w, u))); }
        }
        static readonly string[] KTop = { "Kaşar + tereyağı", "Mısır", "Rus salatası", "Sosis", "Zeytin", "Turşu", "Mor lahana", "Mantar" }, WTop = { "Çikolata sosu", "Muz", "Çilek", "Fındık", "Fıstık kreması", "Kivi", "Hindistan cevizi", "Renkli şeker" };
        static readonly string[] KSay = { "Önce kaşarı bir güzel erittim, sünüyor bak!", "Mısır tam tatlı mısır, Adapazarı'ndan.", "Rus salatasını kendi elimle yaptım.", "Sosisi de bol koyuyorum, genç adamsın.", "Zeytin Gemlik zeytini abi!", "Turşusuz kumpir mi olur, aferin sana.", "Mor lahana rengini verir, gözün de doysun.", "Mantar taze, bu sabah geldi." }, WSay = { "Çikolatayı kenarlarına kadar yaydım.", "Muz bir numara, klasik!", "Çilekler mis gibi kokuyor.", "Fındık Giresun fındığı, çıtır çıtır.", "Fıstık kremasını duyan geliyor.", "Kivi ekşisini verir, iyi seçim.", "Hindistan cevizi... Tatil gibi oldu bu.", "Şekerleri de serptim, bayram yeri!" };
        IEnumerator Cook(bool waffle, Man usta)
        {
            if (!G.SpendMoney(waffle ? 9 : 12)) { G.Notify("Paran yetmiyor.", UITheme.Bad); yield break; } cooking = true; string[] top = waffle ? WTop : KTop, say = waffle ? WSay : KSay; List<int> on = new List<int>(); Say("Usta", waffle ? "Hoş geldin! Hamur döküldü, iki dakikaya çıtır çıtır. Üstüne ne koyalım?" : "Hoş geldin! Patates fırından yeni çıktı, ortadan yardım. İçine ne koyalım?"); bool done = false; int page = 0;
            while (!done && on.Count < 6)
            {
                int pick = -9; List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); for (int i = page * 4; i < page * 4 + 4; i++) { int k = i; if (!on.Contains(k)) l.Add(O("+  " + top[k], () => pick = k, UITheme.Cyan)); } l.Add(O(page == 0 ? "DİĞER MALZEMELER  →" : "←  İLK MALZEMELER", () => pick = -2, UITheme.Violet)); l.Add(O(on.Count == 0 ? "SADE OLSUN" : "TAMAM, BU KADAR", () => pick = -1, UITheme.Good));
                string have = on.Count == 0 ? "Henüz boş." : "İçinde: " + string.Join(", ", on.ConvertAll(x => top[x]).ToArray()); InteriorManager.I.ShowChoice(waffle ? "WAFFLE USTASI" : "KUMPİR USTASI", have + "\nEn fazla 6 malzeme.", l); yield return null; while (pick == -9 && G.ChoiceOpen) yield return null; if (pick == -9 || pick == -1) done = true; else if (pick == -2) page = 1 - page; else { on.Add(pick); Say("Usta", say[pick], 3f); usta.r.anim.PlayGesture(CharacterAnimator.Gesture.Point, 0.8f); Sound(Sfx.Pickup, 0.4f); }
            }
            Say("Usta", on.Count >= 6 ? "Maşallah, bunu iki kişi yer! Afiyet olsun." : on.Count == 0 ? "Sade ha? Sen bilirsin, sadesi de güzel. Afiyet olsun!" : waffle && on.Contains(0) && on.Contains(1) && on.Contains(2) ? "Çikolata, muz, çilek. İşte altın üçlü! Afiyet olsun." : "Hazır! Denize karşı ye, tadı iki kat olur.");
            CharacterRig a = Pl.Avatar; GameObject food = null; if (a != null && a.handR != null) { food = new GameObject("Yemek"); food.transform.SetParent(a.handR, false); food.transform.localPosition = new Vector3(0f, 0.02f, 0.12f); Transform f = food.transform; B(f, "Kap", 0f, 0f, 0f, 0.2f, 0.05f, 0.26f, M(C(0.95f, 0.95f, 0.92f))); if (waffle) B(f, "Waffle", 0f, 0.045f, 0f, 0.18f, 0.04f, 0.2f, M(C(0.82f, 0.55f, 0.25f))); else MeshFactory.Sphere(f, "Patates", new Vector3(0f, 0.05f, 0f), new Vector3(0.17f, 0.1f, 0.23f), M(C(0.78f, 0.58f, 0.3f))); Color[] cs = waffle ? new[] { C(0.25f, 0.12f, 0.06f), C(0.98f, 0.9f, 0.55f), C(0.9f, 0.12f, 0.15f), C(0.6f, 0.4f, 0.2f), C(0.75f, 0.52f, 0.28f), C(0.45f, 0.75f, 0.2f), C(0.97f, 0.97f, 0.95f), C(0.95f, 0.3f, 0.75f) } : new[] { C(1f, 0.85f, 0.35f), C(1f, 0.8f, 0.1f), C(0.95f, 0.85f, 0.75f), C(0.8f, 0.3f, 0.2f), C(0.15f, 0.2f, 0.1f), C(0.4f, 0.55f, 0.2f), C(0.5f, 0.15f, 0.45f), C(0.75f, 0.65f, 0.55f) }; for (int i = 0; i < on.Count; i++) for (int k = 0; k < 3; k++) MeshFactory.Sphere(f, "Malzeme", new Vector3((float)dice.NextDouble() * 0.12f - 0.06f, 0.1f, (float)dice.NextDouble() * 0.16f - 0.08f), Vector3.one * 0.035f, M(cs[on[i]])); }
            G.Notify("Yürüyerek ye: denize karşı durursan tadı artar.", UITheme.Cyan); float eat = 0f; int bites = 0; while (bites < 5 && G != null && G.Player != null && !InteriorManager.I.Inside) { eat += Time.deltaTime; if (eat > 2.2f) { eat = 0f; bites++; if (a != null) a.anim.PlayGesture(CharacterAnimator.Gesture.Drink, 1f); G.HealPlayer(4 + on.Count * 2); } yield return null; }
            if (food != null) Destroy(food); bool sea = false; for (int i = 0; i < 12 && !sea; i++) sea = Swimmers.OverWater(Me + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 22f); G.HealPlayer(sea ? 30 : 10); G.AddXp(sea ? 20 : 8); G.Notify((waffle ? "Waffle" : "Kumpir") + " bitti, afiyet olsun!" + (sea ? "  ·  deniz manzarası bonusu" : ""), UITheme.Good); cooking = false;
        }

        // ------------------------------------------------------------------ 53 a day at school
        static readonly Vector3 SchoolAt = new Vector3(3400f, 0f, 3400f); GameObject school; readonly List<Man> mates = new List<Man>(); Man teacher; int sStage, sRight; float sWait, seenBy; Vector3 sBack; float sYaw; bool asking; string sMsg = "";
        void School()
        {
            schoolOk = false; ShopInstance s = null; List<ShopInstance> all = place == 1 ? OrtakoyMap.I.shops : place == 0 ? G.City.Shops : NomiCity.MapPlaces; foreach (ShopInstance q in all) if (q.kind == ShopKind.School) { s = q; break; } if (s == null) return; schoolDoor = s.entrance; schoolOut = Feet(s.entrance); schoolOk = true; Vector3 c = s.center, at = schoolOut; float yaw = Mathf.Atan2(at.x - c.x, at.z - c.z) * Mathf.Rad2Deg; Vector3 side = Feet(at + Quaternion.Euler(0f, yaw + 90f, 0f) * Vector3.forward * 3.2f + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.2f);
            if (Physics.CheckSphere(side + Vector3.up * 1.2f, 0.4f, GroundMask, QueryTriggerInteraction.Ignore)) side = at; Transform t = Group("OkulTabela", side + Quaternion.Euler(0f, yaw + 90f, 0f) * Vector3.forward * 0.9f, yaw + 180f); B(t, "Direk", 0f, 1f, 0f, 0.08f, 2f, 0.08f, MaterialLibrary.Metal); MeshFactory.NeonSign(t, "OkulYazi", "DERS ZİLİ", C(0.95f, 0.8f, 0.3f), new Vector3(0f, 2f, -0.06f), 1.6f, 0.4f); sBack = side; sYaw = yaw;
            Add(side, 2.4f, () => Hour > 8f && Hour < 15f ? "[E]  Okul günü: derse gir" : "Okul kapalı  ·  dersler 08:00 - 15:00", () => { if (Hour > 8f && Hour < 15f) EnterSchool(); });
        }
        void EnterSchool()
        {
            if (G.Wanted > 0) { G.Notify("Polis peşindeyken okula giremezsin.", UITheme.Bad); return; } if (school == null) SchoolRooms(); school.SetActive(true); sStage = 0; sRight = 0; seenBy = 0f; sWait = Time.time + 5f; asking = false; InteriorManager.I.BeginExternal(sBack, SchoolTick); Pl.Teleport(SchoolAt + new Vector3(-6.5f, 0.08f, 5.2f), 0f); Eyes(true); StartCoroutine(Bell7(SchoolAt + new Vector3(0f, 0f, 0f))); Say("Öğretmen", "Günaydın çocuklar! Aramıza yeni biri katıldı. Otur bakalım, seni bir deneyelim."); teacher.t.position = SchoolAt + new Vector3(-6.5f, 0f, 9.6f); teacher.t.rotation = Quaternion.Euler(0f, 180f, 0f);
        }
        void LeaveSchool(bool caught) { InteriorManager.I.EndExternal(); Eyes(false); Pl.Teleport(sBack + Vector3.up * 0.1f, sYaw); school.SetActive(false); }
        static readonly string[][] Quiz = { new[] { "Türkiye'nin başkenti neresi?", "Ankara", "İstanbul", "İzmir" }, new[] { "7 x 8 kaç eder?", "56", "54", "64" }, new[] { "Boğaz hangi iki denizi bağlar?", "Karadeniz - Marmara", "Ege - Akdeniz", "Marmara - Ege" }, new[] { "Dünya Güneş'in etrafını kaç günde döner?", "365", "30", "24" }, new[] { "\"Kedi\" kelimesinde kaç sesli harf var?", "2", "3", "1" }, new[] { "Suyun kimyasal formülü nedir?", "H2O", "CO2", "O2" }, new[] { "Çeyreklerden kaçı bir bütün eder?", "4", "2", "3" }, new[] { "En büyük gezegen hangisi?", "Jüpiter", "Mars", "Dünya" }, new[] { "144'ün karekökü kaç?", "12", "14", "11" } };
        IEnumerator Lesson()
        {
            asking = true; int start = dice.Next(Quiz.Length); for (int n = 0; n < 3 && InteriorManager.I.Inside; n++)
            {
                string[] q = Quiz[(start + n * 2) % Quiz.Length]; int rot = dice.Next(3), got = -9; List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); for (int i = 0; i < 3; i++) { int k = (i + rot) % 3; l.Add(O(q[1 + k], () => got = k, i == 0 ? UITheme.Cyan : i == 1 ? UITheme.Violet : UITheme.Amber)); } InteriorManager.I.ShowChoice("DERS  ·  SORU " + (n + 1) + " / 3", q[0], l); yield return null; while (got == -9 && G.ChoiceOpen) yield return null; if (got == 0) sRight++; Sound(got == 0 ? Sfx.Success : Sfx.Fail, 0.5f); Say("Öğretmen", got == 0 ? One(new[] { "Aferin, tam isabet!", "Çok güzel, evde çalışmışsın belli.", "Doğru! Hepiniz alkışlayın." }) : "Olmadı. Doğrusu: " + q[1] + ". Bir daha unutmazsın.", 3f); yield return new WaitForSeconds(1.8f);
            }
            sStage = 1; asking = false; G.AddXp(15 * sRight); StartCoroutine(Bell7(SchoolAt)); Say("Öğretmen", sRight == 3 ? "Yıldızlı pekiyi! Hadi teneffüse." : "Teneffüs! Koridorda koşmak yok.");
        }
        string SchoolTick(bool can, Vector3 p)
        {
            p -= SchoolAt; bool e = can && GInput.GetKeyDown(KeyCode.E); float dt = Time.deltaTime; if (sStage == 0) { if (!asking && Time.time > sWait) StartCoroutine(Lesson()); if (p.z < 2.4f && !asking) { Pl.Teleport(SchoolAt + new Vector3(-6.5f, 0.08f, 5.2f), 0f); Say("Öğretmen", "Ders bitmeden nereye? Otur yerine!"); } return "Ders başlıyor, öğretmeni dinle"; }
            if (sStage == 1) { if (p.x > 2.5f && p.z > 3f) { if (sMsg.Length == 0) { sMsg = "sira"; sWait = Time.time + 9f; } float left = sWait - Time.time; if (left > 0f) return "Kantin sırası  ·  önünde " + Mathf.CeilToInt(left / 3f) + " kişi var"; if (e) { if (G.SpendMoney(3)) { G.HealPlayer(25); G.Notify("Kaşarlı tost ve ayran  ·  can +25", UITheme.Good); Say("Kantinci", "Afiyet olsun! Yalnız dikkat et, müdür yardımcısı koridorda nöbette."); } sMsg = ""; sStage = 2; Post(); } return "[E]  Tost ve ayran al  ·  $3"; } sMsg = ""; return "Teneffüs   ·   kantin sağdaki kapıda   ·   ders notun " + sRight + " / 3"; }
            // sneak out: do not cross the view of the man on duty
            Transform t = teacher.t; Vector3 l = t.position - SchoolAt; float target = (beat ? 9.2f : -9.2f); teacher.to = SchoolAt + new Vector3(target, 0f, 0f); Vector3 dir = teacher.to - t.position; dir.y = 0f; if (turnWait > 0f) { turnWait -= dt; teacher.r.anim.SetMove(0f, true); if (turnWait <= 0f) beat = !beat; } else if (dir.magnitude < 0.3f) turnWait = 2.6f; else { t.position += dir.normalized * 1.7f * dt; t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir), dt * 5f); teacher.r.anim.SetMove(1.7f, true); }
            Vector3 d = p - l; d.y = 0f; bool open = p.z < 2.1f, sees = open && d.magnitude < 9f && Vector3.Angle(t.forward, d) < 38f || open && d.magnitude < (Pl.IsSprinting ? 6f : 1.8f); seenBy = Mathf.Clamp01(seenBy + (sees ? dt * (Pl.IsSprinting ? 2.4f : 1.3f) : -dt * 0.6f));
            if (seenBy >= 1f) { seenBy = 0f; Say("Nöbetçi öğretmen", "Nereye böyle? Doğru sınıfa! Bir de tutanak tutuyorum."); Sound(Sfx.Fail); G.Notify("Yakalandın! Sınıfa geri döndün, tekrar dene.", UITheme.Bad); Pl.Teleport(SchoolAt + new Vector3(-6.5f, 0.08f, 5.2f), 180f); return ""; }
            if (p.x > 10.6f && open) { if (e) { G.AddMoney(60 + sRight * 40); G.AddXp(40); G.Notify("Okuldan yakalanmadan çıktın  ·  +$" + (60 + sRight * 40), UITheme.Good); Sound(Sfx.Success); LeaveSchool(false); } return "[E]  Kapıdan sıvış"; }
            return seenBy > 0.05f ? "SENİ GÖRÜYOR!  " + new string('█', Mathf.CeilToInt(seenBy * 10f)) : "Nöbetçiye görünmeden koridorun sonundaki kapıya git (koşma, sesi duyar)";
        }
        bool beat; float turnWait; void Post() { beat = false; turnWait = 0f; teacher.t.position = SchoolAt + new Vector3(2f, 0f, 0f); }
        void SchoolRooms()
        {
            school = new GameObject("Okul"); school.transform.position = SchoolAt; Transform r = school.transform; Material wall = M(C(0.92f, 0.9f, 0.82f)), low = M(C(0.35f, 0.55f, 0.62f)), fl = MaterialLibrary.Concrete, white = M(C(0.94f, 0.94f, 0.92f)), wood = MaterialLibrary.Wood, met = MaterialLibrary.Metal, green = M(C(0.1f, 0.28f, 0.2f)), day = MaterialLibrary.Neon(C(0.75f, 0.87f, 1f), "okul_gun");
            B(r, "Zemin", 0f, -0.05f, 4.2f, 24f, 0.1f, 13f, fl, true); B(r, "Tavan", 0f, 3.2f, 4.2f, 24f, 0.1f, 13f, white, true); B(r, "D", 0f, 1.6f, -2.2f, 24f, 3.2f, 0.12f, wall, true); B(r, "D", 0f, 1.6f, 10.6f, 24f, 3.2f, 0.12f, wall, true); B(r, "D", -12f, 1.6f, 4.2f, 0.12f, 3.2f, 13f, wall, true); B(r, "D", 12f, 1.6f, 4.2f, 0.12f, 3.2f, 13f, wall, true); B(r, "D", 0f, 1.6f, 6.4f, 0.12f, 3.2f, 8.4f, wall, true);
            foreach (float[] q in new[] { new[] { -9.6f, 4.8f }, new[] { -2.9f, 5.8f }, new[] { 2.4f, 4.8f }, new[] { 9.3f, 5.4f } }) { B(r, "D", q[0], 1.6f, 2.2f, q[1], 3.2f, 0.12f, wall, true); B(r, "Lambri", q[0], 0.55f, 2.12f, q[1], 1.1f, 0.04f, low); } foreach (float x in new[] { -6.5f, 5.7f }) B(r, "KapiUst", x, 2.8f, 2.2f, 1.8f, 0.8f, 0.12f, wall); B(r, "Lambri", 0f, 0.55f, -2.12f, 24f, 1.1f, 0.04f, low); B(r, "Cikis", 11.92f, 1.2f, 0f, 0.06f, 2.4f, 1.8f, MaterialLibrary.Neon(C(0.3f, 0.95f, 0.5f), "okul_cikis"));
            for (int i = 0; i < 7; i++) { B(r, "Dolap", -10.5f + i * 0.9f, 0.95f, -1.95f, 0.8f, 1.9f, 0.4f, MaterialLibrary.CarPaint(i % 2 == 0 ? C(0.2f, 0.4f, 0.7f) : C(0.75f, 0.6f, 0.2f)), true); B(r, "Pencere", 1.5f + i * 1.5f, 1.9f, -2.1f, 1.1f, 1.3f, 0.04f, day); }
            B(r, "Tahta", -6.5f, 1.7f, 10.5f, 4.2f, 1.5f, 0.06f, green); B(r, "Masa", -8.8f, 0.4f, 9.2f, 1.6f, 0.8f, 0.7f, wood, true); for (int i = 0; i < 4; i++) B(r, "Pencere", -11.92f, 1.9f, 3.8f + i * 1.7f, 0.04f, 1.4f, 1.2f, day);
            for (int i = 0; i < 9; i++) { float x = -9.4f + (i % 3) * 2.9f, z = 4f + (i / 3) * 1.6f; if (i % 3 == 1 && i / 3 == 0) continue; B(r, "Sira", x, 0.7f, z, 1.3f, 0.06f, 0.5f, wood, true); B(r, "SiraAyak", x, 0.35f, z, 0.08f, 0.7f, 0.4f, met); B(r, "Bank", x, 0.42f, z - 0.55f, 1.3f, 0.06f, 0.32f, wood); if (i != 4) { Man k = Child(SchoolAt + new Vector3(x, -0.12f, z - 0.55f), 0f, 900 + i * 17, r); k.r.anim.SetSeated(true); mates.Add(k); } }
            B(r, "Tezgah", 6f, 0.5f, 9.2f, 7f, 1f, 0.8f, white, true); B(r, "Vitrin", 6f, 1.25f, 9.3f, 6.6f, 0.5f, 0.5f, MaterialLibrary.DarkGlass); for (int i = 0; i < 6; i++) B(r, "Simit", 3.6f + i * 0.9f, 1.55f, 9.3f, 0.4f, 0.1f, 0.3f, M(C(0.8f, 0.5f, 0.2f))); MeshFactory.NeonSign(r, "KantinYazi", "KANTİN", C(1f, 0.75f, 0.3f), new Vector3(6f, 2.6f, 10.5f), 3f, 0.6f); for (int i = 0; i < 3; i++) { Man k = Child(SchoolAt + new Vector3(5.2f + i * 0.8f, 0f, 7.9f), 0f, 1100 + i * 13, r); mates.Add(k); } Person(SchoolAt + new Vector3(6f, 0f, 10f), 180f, null, r).r.anim.SetTalking(true);
            foreach (Vector3 q in new[] { new Vector3(-6.5f, 2.9f, 6.5f), new Vector3(6f, 2.9f, 6.5f), new Vector3(-6f, 2.9f, 0f), new Vector3(6f, 2.9f, 0f) }) { Light l = new GameObject("Isik").AddComponent<Light>(); l.transform.SetParent(r, false); l.transform.localPosition = q; l.type = LightType.Point; l.range = 11f; l.intensity = 15f; l.color = new Color(1f, 0.96f, 0.88f); }
            teacher = Person(SchoolAt + new Vector3(-6.5f, 0f, 9.6f), 180f, null, r); teacher.r.anim.SetTalking(true);
        }

        // ------------------------------------------------------------------ 54 the film set
        Vector3 set; float setYaw; bool setOk, filming; Transform airbag, crane, setT; Man director;
        Vector3 S(float x, float y, float z) { return set + Quaternion.Euler(0f, setYaw, 0f) * new Vector3(x, y, z); }
        void FilmPlace()
        {
            if (place != 0) return; setOk = Plot(new Vector3(20f, 0f, 380f), 60f, 620f, 13f, 10f, out set, out setYaw, 700); if (!setOk) setOk = Plot(new Vector3(600f, 0f, 100f), 0f, 420f, 13f, 10f, out set, out setYaw, 500); if (!setOk) { Debug.Log("[Sehir+] film seti icin yer yok"); return; }
            Transform t = setT = Group("FilmSeti", set, setYaw); Material blk = MaterialLibrary.Plastic, met = MaterialLibrary.Metal, wood = MaterialLibrary.Wood, wh = M(C(0.92f, 0.92f, 0.9f)); B(t, "Zemin", 0f, 0.03f, 0f, 25f, 0.06f, 19f, MaterialLibrary.Concrete);
            B(t, "YesilPerde", -6f, 2.6f, 8.6f, 11f, 5.2f, 0.15f, M(C(0.08f, 0.75f, 0.2f)), true); B(t, "YesilYer", -6f, 0.07f, 6.2f, 11f, 0.03f, 4.8f, M(C(0.08f, 0.75f, 0.2f))); for (int i = 0; i < 2; i++) { B(t, "IsikAyak", -11.5f + i * 11f, 1.6f, 4f, 0.08f, 3.2f, 0.08f, met); B(t, "Isik", -11.5f + i * 11f, 3.3f, 4.1f, 0.9f, 0.7f, 0.3f, MaterialLibrary.Neon(C(1f, 0.95f, 0.8f), "set_isik")); }
            // stunt tower with a ramp, airbag below
            B(t, "Kule", 9f, 2.4f, 5f, 3f, 0.2f, 3f, wood, true); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) B(t, "KuleAyak", 9f + x * 1.4f, 1.2f, 5f + z * 1.4f, 0.14f, 2.4f, 0.14f, met, true); GameObject ramp = B(t, "Rampa", 9f, 1.2f, -0.35f, 1.6f, 0.12f, 8.2f, wood, true); ramp.transform.localRotation = Quaternion.Euler(-17.2f, 0f, 0f); foreach (int x in new[] { -1, 1 }) B(t, "Korkuluk", 9f + x * 1.45f, 3f, 5f, 0.06f, 1f, 2.9f, met, x > 0); airbag = B(t, "HavaYastigi", 4.6f, 0.55f, 5f, 4.6f, 1.1f, 5f, M(C(0.95f, 0.75f, 0.1f)), true).transform; B(t, "YastikIsaret", 4.6f, 1.12f, 5f, 2f, 0.03f, 2f, M(C(0.9f, 0.1f, 0.1f)));
            // camera crane, trailer, chairs
            crane = new GameObject("Vinc").transform; crane.SetParent(t, false); crane.localPosition = new Vector3(-6f, 1.4f, -3f); B(t, "VincAyak", -6f, 0.7f, -3f, 0.8f, 1.4f, 0.8f, met, true); B(crane, "Kol", 0f, 0.2f, 2.4f, 0.16f, 0.16f, 6.4f, met); B(crane, "Kamera", 0f, 0.2f, 5.8f, 0.45f, 0.45f, 0.8f, blk); B(crane, "Agirlik", 0f, 0.1f, -0.9f, 0.6f, 0.6f, 0.6f, blk); B(t, "Karavan", -2f, 1.5f, -7.6f, 7f, 2.6f, 2.4f, wh, true); B(t, "KaravanSerit", -2f, 1.5f, -6.38f, 7f, 0.4f, 0.03f, MaterialLibrary.CarPaint(C(0.9f, 0.5f, 0.1f))); MeshFactory.NeonSign(t, "SetYazi", "SES SAHNESİ 7", C(1f, 0.8f, 0.3f), new Vector3(-2f, 3.4f, -6.4f), 4.6f, 0.8f, 180f); for (int i = 0; i < 3; i++) { B(t, "Sandalye", -9.5f + i * 1.1f, 0.5f, -1f, 0.6f, 0.06f, 0.5f, blk); B(t, "SandalyeSirt", -9.5f + i * 1.1f, 0.9f, -1.25f, 0.6f, 0.4f, 0.04f, blk); }
            director = Person(Feet(S(-4f, 0f, -1.2f)), setYaw, null, t); director.r.anim.SetTalking(true); foreach (float[] q in new[] { new[] { -7.6f, -4.4f, 20f }, new[] { 1f, -4f, 40f }, new[] { -11f, 1.4f, 60f } }) Person(Feet(S(q[0], 0f, q[1])), setYaw + q[2], null, t);
            Add(S(-4f, 0.1f, 0.2f), 2.6f, () => filming ? null : "[E]  Yönetmenle konuş: rol al", () => Ask("YÖNETMEN", "Bugün iki sahne çekiyoruz. Hangisini istersin?", O("FİGÜRAN  ·  $300", () => StartCoroutine(Extra()), UITheme.Cyan), O("DUBLÖR: kuleden atla  ·  $650", () => StartCoroutine(Stunt()), UITheme.Amber), O("SADECE BAKIYORUM", null, UITheme.Muted))); Debug.Log("[Sehir+] film seti " + set);
        }
        void TickSet(float dt) { if (crane != null && (set - Me).sqrMagnitude < 8100f) crane.localRotation = Quaternion.Euler(-8f + Mathf.Sin(Time.time * 0.5f) * 8f, Mathf.Sin(Time.time * 0.23f) * 22f, 0f); }
        IEnumerator Goto(Vector3 at, float r, float limit, Func<bool> bad, Action<bool> done)
        {
            Waypoint.Set(at); GameObject b = MeshFactory.Beacon(null, "Isaret", UITheme.Amber, 0.8f, 3f); b.transform.position = at; foreach (Collider c in b.GetComponentsInChildren<Collider>()) Destroy(c); float t = 0f; bool ok = false; while (t < limit && G != null && G.Player != null) { t += Time.deltaTime; if (bad != null && bad()) break; Vector3 d = Me - at; if (new Vector2(d.x, d.z).magnitude < r && Mathf.Abs(d.y) < 1.6f) { ok = true; break; } yield return null; }
            Destroy(b); Waypoint.Clear(); done(ok);
        }
        IEnumerator Extra()
        {
            filming = true; bool ok = false; Say("Yönetmen", "Yeşil perdenin sol ucuna geç. \"Motor\" deyince karşıya YÜRÜYECEKSİN. Koşma, kameraya bakma!"); yield return Goto(S(-10.6f, 0.1f, 6f), 1.2f, 45f, null, x => ok = x); if (!ok) { Say("Yönetmen", "Nerede bu figüran?! Başkasını bulun!"); filming = false; yield break; }
            Say("Yönetmen", "Sessizlik... Kamera... MOTOR!"); Sound(Sfx.MetalPing, 0.8f, 0.8f); bool ran = false; float still = 0f; Vector3 last = Me; yield return Goto(S(-1.4f, 0.1f, 6f), 1.2f, 16f, () => { if (Pl.IsSprinting) ran = true; still = (Me - last).magnitude < 0.01f ? still + Time.deltaTime : 0f; last = Me; return ran || still > 4f; }, x => ok = x);
            Sound(Sfx.MetalPing, 0.8f, 0.8f); if (ok) { Say("Yönetmen", "KESTİK! Harika, tam istediğim gibi doğal!"); G.AddMoney(300); G.AddXp(30); G.Notify("Figüranlık ücreti  ·  +$300", UITheme.Good); Sound(Sfx.Cash); } else Say("Yönetmen", ran ? "KESTİK! Koşma dedim, bu bir aşk filmi!" : "KESTİK! Sahnenin ortasında uyuyup kaldın!"); filming = false;
        }
        IEnumerator Stunt()
        {
            filming = true; bool ok = false; Say("Yönetmen", "Rampadan kuleye çık. \"Motor\" deyince sarı yastığın ortasına atla!"); yield return Goto(S(9f, 2.5f, 5f), 1.4f, 60f, null, x => ok = x); if (!ok) { filming = false; Say("Yönetmen", "Dublör de korktu. Mola veriyoruz!"); yield break; }
            Say("Yönetmen", "Kamera hazır... MOTOR! ATLA!"); Sound(Sfx.MetalPing, 0.8f, 0.8f); float hp = G.Health, t = 0f; ok = false; bool miss = false; while (t < 14f && !ok && !miss) { t += Time.deltaTime; Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, setYaw, 0f)) * (Me - set); if (l.y < 1.45f && Mathf.Abs(l.x - 4.6f) < 2.3f && Mathf.Abs(l.z - 5f) < 2.5f) ok = true; else if (l.y < 0.6f) miss = true; if (ok) { float c = new Vector2(l.x - 4.6f, l.z - 5f).magnitude; int pay = c < 1.1f ? 650 : 450; Sound(Sfx.Land, 1f, 0.6f); if (G.Health < hp) G.HealPlayer((int)(hp - G.Health)); StartCoroutine(Puff()); Say("Yönetmen", c < 1.1f ? "KESTİK! Tam ortası! Sen doğuştan dublörsün!" : "KESTİK! Biraz kenardan ama kullanırız."); G.AddMoney(pay); G.AddXp(45); G.Notify("Dublör ücreti  ·  +$" + pay, UITheme.Good); Sound(Sfx.Cash); } yield return null; }
            if (!ok) Say("Yönetmen", miss ? "KESTİK! Yastık öbür taraftaydı! Doktor!" : "KESTİK! Güneş battı, atlayamadın."); filming = false;
        }
        IEnumerator Puff() { for (float t = 0f; t < 1f; t += Time.deltaTime * 1.6f) { if (airbag == null) yield break; float k = 1f - 0.45f * Mathf.Sin(t * Mathf.PI); airbag.localScale = new Vector3(airbag.localScale.x, 1.1f * k, airbag.localScale.z); airbag.localPosition = new Vector3(4.6f, 0.55f * k, 5f); yield return null; } }

        // ------------------------------------------------------------------ 56 the seasons
        public static DateTime Today { get { foreach (string a in Environment.GetCommandLineArgs()) { DateTime d; if (a.StartsWith("-vcTarih=") && DateTime.TryParse(a.Substring(9), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) return d; } return DateTime.Now; } }
        static readonly string[] Feast = { "2027-03-09", "2027-05-16", "2028-02-26", "2028-05-04", "2029-02-14", "2029-04-23", "2030-02-04", "2030-04-13" };
        public static bool Bayram { get { DateTime n = Today.Date; for (int i = 0; i < Feast.Length; i++) { double d = (n - DateTime.Parse(Feast[i], System.Globalization.CultureInfo.InvariantCulture)).TotalDays; if (d >= 0 && d < (i % 2 == 0 ? 3 : 4)) return true; } return n.Month == 4 && n.Day == 23; } }
        Transform kite, stage7; LineRenderer line7; bool flying; Vector3 kiteV; int sweets; readonly List<Man> band = new List<Man>(); AudioSource bandSnd;
        void Season()
        {
            int m = Today.Month; if (Bayram) { sweets = 0; int n = 0; List<Spot> l = new List<Spot>(spots); foreach (Spot s in l) { if (s.r != 1.7f || n >= 25) continue; n++; Spot q = s; bool got = false; Func<string> was = q.say; Action go = q.act; q.say = () => got ? was() : "[E]  Kapıyı çal: bayramın kutlu olsun!"; q.act = () => { if (got) { go(); return; } got = true; sweets++; Sound(Sfx.Phone, 0.4f, 1.5f); Say("Komşu", One(new[] { "İyi bayramlar yavrum! Al bakalım, çikolatalısından.", "Bayramın kutlu olsun! Bir avuç al, bir avuç!", "El öpenlerin çok olsun, şu harçlığı da al." })); int cash = dice.Next(3) == 0 ? 50 : 10; G.AddMoney(cash); G.HealPlayer(5); G.Notify("Bayram şekeri " + sweets + "  ·  +$" + cash, UITheme.Good); if (sweets == 10) { G.AddMoney(500); G.Notify("10 şeker topladın! Bayram bonusu +$500", UITheme.Good); Sound(Sfx.Success); } }; } G.Notify("BUGÜN BAYRAM! Apartman kapılarını çal, şeker topla.", UITheme.Amber); }
            Vector3 at; float yaw; if (m >= 3 && m <= 5 && parkOk) { Vector3 p = Feet(park + Quaternion.Euler(0f, parkYaw, 0f) * new Vector3(-7.6f, 0f, -4f)); Transform t = Group("UcurtmaTezgahi", p, parkYaw); B(t, "Tezgah", 0f, 0.5f, 0f, 1.6f, 1f, 0.7f, MaterialLibrary.Wood); for (int i = 0; i < 3; i++) { GameObject k = B(t, "Ucurtma", -0.5f + i * 0.5f, 1.3f, 0f, 0.4f, 0.4f, 0.02f, M(Color.HSVToRGB(i * 0.3f, 0.8f, 0.95f))); k.transform.localRotation = Quaternion.Euler(0f, 0f, 45f); } Add(p, 2.6f, () => flying ? "[E]  Uçurtmayı indir" : "[E]  Uçurtma uçur  ·  $5", Kite); }
            if (m >= 6 && m <= 8 && place != 2 && Plot(place == 0 ? new Vector3(640f, 0f, 60f) : OrtakoyMap.SpawnPoint, place == 0 ? 0f : 15f, 330f, 7f, 7f, out at, out yaw, 400))
            {
                Transform t = stage7 = Group("SahilKonseri", at, yaw); B(t, "Sahne", 0f, 0.5f, 3f, 11f, 1f, 5f, MaterialLibrary.Plastic, true); B(t, "Arka", 0f, 3.2f, 5.4f, 11f, 4.6f, 0.15f, MaterialLibrary.Neon(C(0.25f, 0.35f, 1f), "konser_ekran")); foreach (float x in new[] { -5f, 5f }) { B(t, "Kolon", x, 2.4f, 0.9f, 1f, 2.8f, 0.9f, MaterialLibrary.Plastic, true); B(t, "Direk", x, 3f, 5f, 0.2f, 6f, 0.2f, MaterialLibrary.Metal); } B(t, "Kiris", 0f, 5.8f, 5f, 10.4f, 0.2f, 0.2f, MaterialLibrary.Metal); for (int i = 0; i < 6; i++) B(t, "Spot", -4f + i * 1.6f, 5.6f, 4.8f, 0.3f, 0.3f, 0.3f, MaterialLibrary.Neon(Color.HSVToRGB(i / 6f, 0.8f, 1f), "konser" + i)); MeshFactory.NeonSign(t, "KonserYazi", "SAHİL KONSERİ", C(1f, 0.5f, 0.7f), new Vector3(0f, 6.6f, 4.9f), 7f, 1.1f); AddWaypointNote("Yaz konserleri başladı: her akşam 20:00 - 24:00", at);
            }
        }
        void AddWaypointNote(string s, Vector3 at) { G.Notify(s, UITheme.Amber); concertAt = at; }
        Vector3 concertAt;
        void Kite()
        {
            if (flying) { flying = false; if (kite != null) Destroy(kite.gameObject); kite = null; G.Notify("Uçurtmayı topladın.", UITheme.Muted); return; } if (!G.SpendMoney(5)) return; flying = true; kite = new GameObject("Ucurtma").transform; kite.SetParent(root, false); kite.position = Me + Vector3.up * 3f; GameObject k = B(kite, "Bez", 0f, 0f, 0f, 1.1f, 1.1f, 0.03f, M(Color.HSVToRGB((float)dice.NextDouble(), 0.85f, 0.95f))); k.transform.localRotation = Quaternion.Euler(0f, 0f, 45f); for (int i = 0; i < 6; i++) B(kite, "Kuyruk", 0f, -1f - i * 0.35f, 0f, 0.16f, 0.1f, 0.02f, M(i % 2 == 0 ? Color.white : C(0.9f, 0.2f, 0.2f)));
            line7 = kite.gameObject.AddComponent<LineRenderer>(); line7.sharedMaterial = M(Color.white); line7.startWidth = line7.endWidth = 0.02f; line7.positionCount = 2; kiteV = Vector3.zero; G.Notify("Koşarsan uçurtma yükselir!", UITheme.Cyan);
        }
        void TickSeason(float dt)
        {
            if (flying && kite != null) { Vector3 hand = Me + Vector3.up * 1.3f, wind = new Vector3(Mathf.Sin(Time.time * 0.13f), 0f, Mathf.Cos(Time.time * 0.13f)); float up = Pl.IsSprinting ? 34f : 22f; Vector3 goal = hand + wind * 14f + Vector3.up * (up + Mathf.Sin(Time.time * 1.4f) * 1.6f) + Vector3.Cross(wind, Vector3.up) * Mathf.Sin(Time.time * 0.9f) * 3f; kite.position = Vector3.SmoothDamp(kite.position, goal, ref kiteV, 1.6f, 14f); kite.rotation = Quaternion.LookRotation(kite.position - hand) * Quaternion.Euler(-25f, 0f, Mathf.Sin(Time.time * 2f) * 9f); line7.SetPosition(0, hand); line7.SetPosition(1, kite.position); if (G.InVehicle || InteriorManager.I.Inside) Kite(); }
            if (stage7 != null)
            {
                bool on = (Hour > 20f || Hour < 0.2f) && (stage7.position - Me).magnitude < 130f; if (on && band.Count == 0) { for (int i = 0; i < 3; i++) { Man k = Person(stage7.TransformPoint(new Vector3(-2.4f + i * 2.4f, 1f, 2.4f)), stage7.eulerAngles.y + 180f, null, stage7); band.Add(k); } for (int i = 0; i < 16; i++) band.Add(Person(Feet(stage7.TransformPoint(new Vector3((i % 6) * 1.5f - 3.8f, 0f, -1.6f - (i / 6) * 1.5f))), stage7.eulerAngles.y + (float)dice.NextDouble() * 30f - 15f, null, stage7)); bandSnd = Music(stage7, Tune7.Concert, 0.9f, 60f); }
                else if (!on && band.Count > 0) { foreach (Man k in band) if (k.t != null) Destroy(k.t.gameObject); band.Clear(); if (bandSnd != null) Destroy(bandSnd.gameObject); }
                for (int i = 0; i < band.Count; i++) { Transform b = band[i].r.transform; b.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 4f + i * 0.7f)) * (i < 3 ? 0.05f : 0.16f); if (Time.frameCount % 90 == i * 5) band[i].r.anim.PlayGesture(i < 3 ? CharacterAnimator.Gesture.Point : CharacterAnimator.Gesture.Wave, 1.2f); }
            }
        }
        static AudioSource Music(Transform at, Tune7 t, float vol, float far) { AudioSource s = new GameObject("Muzik").AddComponent<AudioSource>(); s.transform.SetParent(at, false); s.transform.localPosition = Vector3.up * 1.6f; s.clip = StreetTunes.Get(t); s.loop = true; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 4f; s.maxDistance = far; s.volume = vol; s.Play(); return s; }
    }
}
