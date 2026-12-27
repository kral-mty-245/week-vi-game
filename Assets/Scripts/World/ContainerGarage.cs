using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.9: the player's own garage, a sea container in front of the apartment (bought from Rıza Usta in the story, or by phone).
    /// Inside it is a hall that grows with money: own cars stand in it, and armchairs, pictures, lamps... are bought and put where the player stands.
    /// Everything is kept in the save slot under "konteyner.*". Single player only.
    /// </summary>
    public class ContainerGarage : MonoBehaviour
    {
        public static ContainerGarage I;
        // ------------------------------------------------------------------ what is owned
        public class Size { public string name, note; public float price, w, l, outer; public int cars; public bool twin; }
        public static readonly Size[] Sizes =
        {
            new Size { name = "KÜÇÜK KONTEYNER", note = "1 arabalık", price = 4000f, w = 8f, l = 11f, outer = 5.2f, cars = 1 },
            new Size { name = "UZUN KONTEYNER", note = "2 arabalık, geniş salon", price = 9000f, w = 11f, l = 15f, outer = 6.4f, cars = 2 },
            new Size { name = "ÇİFT KATLI KONTEYNER", note = "4 arabalık, kocaman", price = 15000f, w = 15f, l = 19f, outer = 6.4f, cars = 4, twin = true },
        };
        const float H = 3.5f; static readonly Vector3 Room = new Vector3(3600f, 0f, 3800f);
        public static int Level { get { return Mathf.Clamp(SlotPrefs.GetInt("konteyner.boy"), 0, Sizes.Length); } }
        public static bool Owned { get { return Level > 0; } }
        public static Size Now { get { return Sizes[Mathf.Max(0, Level - 1)]; } }
        /// <summary>The story lets the player use it during a mission.</summary>
        public static bool StoryOpen { get { return StoryMode.Doing("konteyner"); } }
        public bool Inside { get { return room != null && inside; } }
        public int ItemCount { get { return items.Count; } }
        public static int CarsIn { get { int n = 0; foreach (OwnedCar c in Garage.Cars) if (c.box > 0) n++; return n; } }

        public class Kind { public string id, name; public float price; public Vector3 size; public int group; public bool wall, flat; }
        static Kind K(int g, string id, string name, float price, float w, float h, float d, bool wall = false, bool flat = false) { return new Kind { group = g, id = id, name = name, price = price, size = new Vector3(w, h, d), wall = wall, flat = flat }; }
        static readonly string[] Groups = { "OTURMA", "DUVAR: TABLO VE NEON", "MASA VE DOLAP", "IŞIK, HALI, BİTKİ", "SPOR VE GARAJ" };
        public static readonly Kind[] Kinds =
        {
            K(0, "armchair", "Koltuk", 350, 0.95f, 1f, 0.95f), K(0, "sofa", "Kanepe", 800, 2.4f, 1.05f, 1f), K(0, "chair", "Sandalye", 90, 0.55f, 0.95f, 0.55f), K(0, "officechair", "Patron koltuğu", 420, 0.75f, 1.15f, 0.75f), K(0, "bed", "Yatak", 900, 1.7f, 0.9f, 2.1f),
            K(1, "t0", "Tablo: gün batımı", 250, 1.7f, 1.15f, 0.06f, true), K(1, "t1", "Tablo: Boğaz köprüsü", 400, 2.1f, 1.2f, 0.06f, true), K(1, "t2", "Tablo: kırmızı spor araba", 350, 1.7f, 1.15f, 0.06f, true), K(1, "t3", "Tablo: modern sanat", 1200, 1.3f, 1.3f, 0.06f, true), K(1, "t4", "Tablo: gece şehri", 500, 2.1f, 1.2f, 0.06f, true), K(1, "neon0", "Neon: GARAJ", 600, 2.2f, 0.7f, 0.1f, true), K(1, "neon1", "Neon: WeeK VII", 900, 2.6f, 0.7f, 0.1f, true),
            K(2, "table", "Masa", 260, 1.5f, 0.78f, 0.9f), K(2, "coffeetable", "Sehpa", 180, 1.1f, 0.45f, 0.65f), K(2, "tvstand", "Televizyon", 1500, 1.7f, 1.5f, 0.5f), K(2, "bookshelf", "Kitaplık", 380, 1f, 2f, 0.4f), K(2, "wardrobe", "Dolap", 520, 1.4f, 2.1f, 0.65f), K(2, "fridge", "Buzdolabı", 700, 0.8f, 1.8f, 0.75f),
            K(3, "floorlamp", "Ayaklı lamba", 150, 0.45f, 1.75f, 0.45f), K(3, "hali0", "Kırmızı halı", 300, 2.6f, 0.03f, 1.8f, false, true), K(3, "hali1", "Damalı halı", 300, 2.2f, 0.03f, 2.2f, false, true), K(3, "plant", "Bitki", 80, 0.9f, 1.5f, 0.9f), K(3, "top", "Disko topu", 750, 0.5f, 0.5f, 0.5f),
            K(4, "torba", "Boks torbası", 300, 0.5f, 1.9f, 0.5f), K(4, "tezgah", "Tamir tezgâhı", 650, 1.9f, 1.7f, 0.7f), K(4, "lastik", "Lastik yığını", 120, 0.75f, 0.9f, 0.75f), K(4, "langirt", "Langırt", 950, 1.4f, 0.95f, 0.8f), K(4, "varil", "Varil masa", 90, 0.6f, 0.9f, 0.6f),
        };
        static Kind Find(string id) { foreach (Kind k in Kinds) if (k.id == id) return k; return null; }
        class Item { public Kind k; public float x, z, yaw; public GameObject go; }
        readonly List<Item> items = new List<Item>(); Item carry; float carryAt;

        static readonly string[] WallNames = { "Metal gri", "Krem", "Lacivert", "Bordo", "Yeşil", "Siyah" };
        static readonly Color[] WallCols = { new Color(0.62f, 0.65f, 0.68f), new Color(0.9f, 0.85f, 0.74f), new Color(0.13f, 0.2f, 0.36f), new Color(0.42f, 0.1f, 0.13f), new Color(0.2f, 0.38f, 0.28f), new Color(0.09f, 0.09f, 0.1f) };
        static readonly string[] FloorNames = { "Beton", "Ahşap", "Damalı", "Mermer", "Gri halı" }, FloorMats = { "concrete", "wood", "checker", "blackmarble", "carpetgrey" };
        public static readonly string[] PaintNames = { "Mavi", "Kırmızı", "Sarı", "Yeşil", "Siyah" };
        public static readonly Color[] Paints = { new Color(0.1f, 0.32f, 0.62f), new Color(0.7f, 0.12f, 0.1f), new Color(0.9f, 0.62f, 0.08f), new Color(0.12f, 0.42f, 0.24f), new Color(0.08f, 0.08f, 0.09f) };

        static GameManager G { get { return GameManager.I; } }
        static PlayerController Pl { get { return G.Player; } }
        static int Map { get { int p = CityPlus.Place; return p == 0 ? 0 : p == 1 ? 2 : 3; } }   // 3: no container here (NOMI City, or the city is not built yet)
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
        static int Hard { get { return ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); } }

        // ------------------------------------------------------------------ outside
        Transform shell; int shellMap = -1, seen = -1; Vector3 door; float doorYaw, tick; Transform room; bool inside, busy; readonly List<GameObject> show = new List<GameObject>();
        Vehicle fresh; void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }
        /// <summary>In front of its roller door, on the street side.</summary>
        public Vector3 Front { get { return door; } }
        public float FrontYaw { get { return doorYaw; } }
        public bool Standing { get { return shell != null; } }
        public Transform Body { get { return shell; } }
        public bool Carrying { get { return carry != null; } }

        void Update()
        {
            if (G == null || Pl == null || G.Phase == GamePhase.Menu || G.OnlineMode) { if (shell != null) Clear(); return; }
            if (seen != SlotPrefs.Version) { seen = SlotPrefs.Version; Clear(); }
            if (inside && !InteriorManager.I.Inside) Close();   // arrested, died, story moved him
            if (inside) { if (carry != null) Carry(); return; }
            if (!Owned || busy) return;
            tick -= Time.deltaTime; if (tick <= 0f) { tick = 1f; Stand(); }
            if (shell == null || G.Phase != GamePhase.Playing || !G.CanControl || G.IsModalOpen || InteriorManager.I.Inside || StoryMode.InMission && !StoryOpen) return;
            Vector3 me = Pl.transform.position; if (Flat(me, door) > 12f) fresh = null; if (Mathf.Abs(me.y - door.y) > 3f) return; Vehicle v = Pl.CurrentVehicle;
            if (v == null)
            {
                if (Flat(me, door) > 2.4f) return;
                StoryGuide.Show(G.Wanted > 0 ? "[E]  Önce polisi atlat" : "[E]  Konteynerine gir", -1f); if (G.Wanted <= 0 && GInput.GetKeyDown(KeyCode.E)) StartCoroutine(Go(null));
                return;
            }
            OwnedCar c = Garage.Of(v); if (c == null || G.Wanted > 0 || v.SpeedKmh > 12f || Flat(me, door) > 9f) return;
            if (v == fresh) return;   // it has only just come out
            if (FreeSlot() == 0) { StoryGuide.Tell("KONTEYNER DOLU", "İçeri girip büyütebilir ya da bir araba çıkarabilirsin"); return; }
            StoryGuide.Show("[E]  Arabanı konteynere sok", -1f); if (GInput.GetKeyDown(KeyCode.E)) StartCoroutine(Go(v));
        }
        public void Clear() { if (inside) { inside = false; } if (shell != null) Destroy(shell.gameObject); shell = null; shellMap = -1; if (room != null) Destroy(room.gameObject); room = null; Unshow(); items.Clear(); carry = null; }
        void Unshow() { foreach (GameObject g in show) if (g != null) Destroy(g); show.Clear(); }

        static Color Paint { get { return Paints[Mathf.Clamp(SlotPrefs.GetInt("konteyner.renk"), 0, Paints.Length - 1)]; } }
        /// <summary>Puts the container down in front of the home of this city (once found, the place stays).</summary>
        public void Stand(bool again = false)
        {
            int map = Map; if (map == 3 || !Owned) { if (shell != null) { Destroy(shell.gameObject); shell = null; shellMap = -1; } return; }
            if (!again && shell != null && shellMap == map) return;
            string key = "konteyner.yer" + map; Vector3 p; float yaw; string[] s = SlotPrefs.GetString(key).Split(' ');
            if (s.Length == 4) { p = new Vector3(F(s[0]), F(s[1]), F(s[2])); yaw = F(s[3]); }
            else
            {
                Vector3 d; float hy; if (!HomeSpot(out d, out hy)) return;
                if (d == Vector3.zero || Flat(d, Pl.transform.position) > 260f && !Physics.Raycast(d + Vector3.up * 2f, Vector3.down, 12f, Hard)) return;   // that part of the city is not there yet
                if (!FindPlace(d, hy, out p, out yaw)) { Debug.LogWarning("[Konteyner] yer yok " + d); tick = 20f; return; }
                SetPlace(map, p, yaw);
            }
            if (shell != null) Destroy(shell.gameObject); shell = Shell(null, Level, Paint).transform; shell.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f)); shellMap = map; doorYaw = yaw; door = p + shell.forward * 2.5f; door.y = Ground(door, p.y);
            foreach (Vehicle v in Vehicle.All.ToArray()) if (v != null && !v.claimed && v != Pl.CurrentVehicle && !v.missionTarget && Flat(v.transform.position, p) < 5.5f) Destroy(v.gameObject);
        }
        /// <summary>The door of the home in this city. Free play has no home in Ortaköy: there it is the square where he arrives.</summary>
        static bool HomeSpot(out Vector3 d, out float yaw)
        {
            d = Vector3.zero; yaw = 0f; HomeManager h = ViceCityBootstrap.I.Home; if (h == null) return false;
            if (Map == 2 && h.AltEntrance == Vector3.zero) { d = OrtakoyMap.SpawnPoint; yaw = OrtakoyMap.SpawnYaw; return true; }
            try { h.StoryDoor(out d, out yaw); } catch (Exception) { return false; }
            return true;
        }
        static void SetPlace(int map, Vector3 p, float yaw) { SlotPrefs.SetString("konteyner.yer" + map, S(p.x) + " " + S(p.y) + " " + S(p.z) + " " + S(yaw)); }
        static string S(float f) { return f.ToString("0.###", CultureInfo.InvariantCulture); }
        static float F(string s) { float f; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : 0f; }
        static float Ground(Vector3 p, float y) { RaycastHit h; return Physics.Raycast(new Vector3(p.x, y + 2f, p.z), Vector3.down, out h, 8f, Hard, QueryTriggerInteraction.Ignore) ? h.point.y : y; }

        static bool doorClear = true;
        static bool Fits(Vector3 c, float yaw, float len, Vector3 homeDoor, out Vector3 at)
        {
            at = c; Quaternion q = Quaternion.Euler(0f, yaw, 0f); Vector3 f = q * Vector3.forward, r = q * Vector3.right; float lo = 1e9f, hi = -1e9f;
            foreach (Vector3 o in new[] { Vector3.zero, r * len * 0.48f + f * 1.2f, r * len * 0.48f - f * 1.2f, -r * len * 0.48f + f * 1.2f, -r * len * 0.48f - f * 1.2f, f * 2.6f }) { float y = Ground(c + o, homeDoor.y); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            if (hi - lo > 0.42f || Mathf.Abs(hi - homeDoor.y) > 2.2f) return false; at.y = hi + 0.01f;
            Bounds me = new Bounds(at + Vector3.up * 1.5f, Vector3.zero); for (int i = 0; i < 4; i++) me.Encapsulate(at + Vector3.up * (i < 2 ? 0.5f : 2.8f) + r * (i % 2 == 0 ? 1f : -1f) * len * 0.5f + f * (i % 2 == 0 ? 1.3f : -1.3f)); me.Encapsulate(at + Vector3.up + r * len * 0.5f - f * 1.3f); me.Encapsulate(at + Vector3.up - r * len * 0.5f + f * 1.3f);
            foreach (Bounds b in around) if (b.Intersects(me)) return false;   // posts and awnings that have no collider
            if (Physics.CheckBox(at + Vector3.up * 1.75f, new Vector3(len * 0.5f + 0.1f, 1.2f, 1.35f), q, Hard, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.CheckBox(at + Vector3.up * 1.6f + f * 2.3f, new Vector3(1.2f, 0.8f, 0.9f), q, Hard, QueryTriggerInteraction.Ignore)) return false;   // room to stand at its door
            if (doorClear && Flat(at, homeDoor) < len * 0.5f + 6.5f) return false;   // clear of the entrance and its awning
            Vector3 lane; float ly; for (float x = -1f; x <= 1f; x++) if (StreetSpot.Lane(at + r * x * len * 0.45f + f * 1.3f, out lane, out ly) && Flat(lane, at + r * x * len * 0.45f + f * 1.3f) < 1.9f) return false;   // never on the road
            if (Map == 0) { foreach (ShopInstance s in G.City.Shops) if (s.entrance != Vector3.zero && Flat(s.entrance, at) < len * 0.5f + 1f) return false; }
            else if (OrtakoyMap.I != null) foreach (ShopInstance s in OrtakoyMap.I.MapPlaces) if (Flat(s.entrance, at) < len * 0.5f + 1f) return false;
            return true;
        }
        static readonly List<Bounds> around = new List<Bounds>();
        static void LookAround(Vector3 d, float r)
        {
            around.Clear(); foreach (MeshRenderer m in FindObjectsByType<MeshRenderer>()) { if (!m.enabled || m.GetComponentInParent<Vehicle>() != null || m.GetComponentInParent<CharacterRig>() != null) continue; Bounds b = m.bounds; if (b.max.y < d.y + 0.35f || b.min.y > d.y + 2.7f || b.size.x > 16f || b.size.z > 16f || Flat(b.center, d) > r) continue; b.Expand(-0.06f); around.Add(b); }
        }
        static bool FindPlace(Vector3 d, float yaw, out Vector3 p, out float py)
        {
            Physics.SyncTransforms(); LookAround(d, 60f); float len = Now.outer, best = 1e9f; p = d; py = yaw; Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (float s = 0f; s <= 46f; s += 1f) for (int sd = -1; sd <= 1; sd += 2) for (float o = -1f; o <= 24f; o += 0.8f) for (int t = 0; t < 4; t++)
            {
                float score = s + o * 1.1f + (s < len * 0.5f + 3f ? 14f : 0f) + (t == 0 ? 0f : t == 2 ? 6f : 4f); if (score >= best) continue; Vector3 at;
                if (!Fits(d + q * new Vector3(s * sd, 0f, o), yaw + t * 90f, len, d, out at)) continue; best = score; p = at; py = yaw + t * 90f;
            }
            Debug.Log("[Konteyner] yer " + p + " yon " + py + " puan " + best.ToString("0.0")); return best < 1e8f;
        }
        /// <summary>Phone: the container moves to where the player stands (in front of him).</summary>
        public bool MoveHere()
        {
            if (Map == 3 || InteriorManager.I.Inside || G.InVehicle || StoryMode.InMission) { G.Notify("Önce sokakta, yaya olarak dur.", UITheme.Bad); return false; }
            float y = Pl.transform.eulerAngles.y + 180f; Vector3 at, me = Pl.transform.position; bool ok = false; at = me; if (shell != null) shell.gameObject.SetActive(false); Physics.SyncTransforms();
            LookAround(me, 16f); doorClear = false; for (float d = 4f; d < 8f && !ok; d += 0.5f) for (int a = -2; a <= 2 && !ok; a++) ok = Fits(me + Quaternion.Euler(0f, a * 12f, 0f) * Pl.transform.forward * d, y, Now.outer, me, out at);
            doorClear = true; if (shell != null) shell.gameObject.SetActive(true); if (!ok) { G.Notify("Buraya sığmaz. Yoldan uzak, düz ve boş bir yer bul.", UITheme.Bad); return false; }
            SetPlace(Map, at, y); Stand(true); G.Notify("Konteynerin artık burada.", UITheme.Good); return true;
        }

        /// <summary>The steel box as seen from the street; its roller door looks along +z.</summary>
        public static GameObject Shell(Transform parent, int level, Color c)
        {
            Size k = Sizes[Mathf.Clamp(level - 1, 0, Sizes.Length - 1)]; GameObject g = new GameObject("Konteyner"); if (parent != null) g.transform.SetParent(parent, false); float l = k.outer;
            for (int f = 0; f < (k.twin ? 2 : 1); f++)
            {
                Transform t = new GameObject("Kat" + f).transform; t.SetParent(g.transform, false); t.localPosition = new Vector3(0f, f * 2.62f, 0f); Color p = f == 0 ? c : Color.Lerp(c, new Color(0.9f, 0.9f, 0.88f), 0.72f);
                Material m = MaterialLibrary.CarPaint(p), dark = MaterialLibrary.CarPaint(p * 0.62f); MeshFactory.Box(t, "Govde", new Vector3(0f, 1.3f, 0f), new Vector3(l, 2.5f, 2.4f), m, true);
                for (float x = -l * 0.5f + 0.3f; x < l * 0.5f - 0.2f; x += 0.36f) { MeshFactory.Box(t, "Oluk", new Vector3(x, 1.3f, -1.2f), new Vector3(0.18f, 2.3f, 0.07f), m); if (f > 0 || Mathf.Abs(x) > 1.62f) MeshFactory.Box(t, "Oluk", new Vector3(x, 1.3f, 1.2f), new Vector3(0.18f, 2.3f, 0.07f), m); }
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int z = -1; z <= 1; z += 2) MeshFactory.Box(t, "Kose", new Vector3(s * l * 0.5f, 1.3f, z * 1.2f), new Vector3(0.16f, 2.6f, 0.16f), dark); MeshFactory.Box(t, "Kiris", new Vector3(0f, 2.54f, s * 1.2f), new Vector3(l, 0.14f, 0.14f), dark); MeshFactory.Box(t, "Kiris", new Vector3(0f, 0.08f, s * 1.2f), new Vector3(l, 0.14f, 0.14f), dark);
                    for (float z = -0.9f; z < 1f; z += 0.36f) MeshFactory.Box(t, "Oluk", new Vector3(s * l * 0.5f, 1.3f, z), new Vector3(0.07f, 2.3f, 0.18f), m);
                }
                if (f > 0) { for (int s = -1; s <= 1; s += 2) MeshFactory.Box(t, "Pencere", new Vector3(s * 1.5f, 1.45f, 1.25f), new Vector3(1.3f, 0.9f, 0.05f), MaterialLibrary.Neon(new Color(0.9f, 0.72f, 0.4f), "kont_pencere")); continue; }
                Material roll = MaterialLibrary.CarPaint(new Color(0.72f, 0.74f, 0.76f)); for (int i = 0; i < 11; i++) MeshFactory.Box(t, "Kepenk", new Vector3(0f, 0.2f + i * 0.2f, 1.22f + (i % 2) * 0.015f), new Vector3(3f, 0.19f, 0.05f), roll);
                for (int s = -1; s <= 1; s += 2) { MeshFactory.Box(t, "Kasa", new Vector3(s * 1.55f, 1.2f, 1.25f), new Vector3(0.1f, 2.4f, 0.12f), dark); MeshFactory.Box(t, "Lamba", new Vector3(s * 1.3f, 2.42f, 1.33f), new Vector3(0.3f, 0.08f, 0.12f), MaterialLibrary.Neon(new Color(1f, 0.85f, 0.6f), "kont_lamba")); }
            }
            GameObject n = MeshFactory.NeonSign(g.transform, "Tabela", "GARAJ", new Color(1f, 0.55f, 0.15f), Vector3.zero, 1.9f, 0.46f); n.transform.localPosition = new Vector3(0f, k.twin ? 2.86f : 2.92f, k.twin ? 1.34f : 1.15f); n.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return g;
        }

        // ------------------------------------------------------------------ in and out
        static int FreeSlot() { for (int i = 1; i <= Now.cars; i++) { bool used = false; foreach (OwnedCar c in Garage.Cars) if (c.box == i) used = true; if (!used) return i; } return 0; }
        static OwnedCar InSlot(int i) { foreach (OwnedCar c in Garage.Cars) if (c.box == i) return c; return null; }
        Vector3 Slot(int i) { Size k = Now; i--; return Room + new Vector3(-k.w * 0.5f + 2f + i % 2 * 3.3f, 0f, 4.4f + i / 2 * 6.6f); }
        static Vector3 Entry { get { return Room + new Vector3(Now.w * 0.5f - 1.7f, 0.1f, 3.4f); } }

        /// <summary>On foot (null) or with his own car.</summary>
        public IEnumerator Go(Vehicle v)
        {
            if (busy || inside) yield break; busy = true; StoryUI.Get.Fade(1f, 0.25f); Sound(Sfx.Door, 0.7f, 0.6f); yield return new WaitForSeconds(0.35f);
            OwnedCar c = Garage.Of(v); int slot = FreeSlot(); Pl.ForceExitVehicle(); if (c != null && slot > 0) Garage.Stash(c, slot);
            Build(); inside = true; InteriorManager.I.BeginExternal(door + Vector3.up * 0.1f, Tick); Pl.Teleport(c != null && slot > 0 ? Slot(slot) + new Vector3(1.75f, 0.1f, 0f) : Entry, 0f); if (CameraRig.Instance != null) CameraRig.Instance.Yaw = 0f;
            Debug.Log("[Konteyner] girdi boy " + Level + " araba " + CarsIn + " esya " + items.Count); yield return null; StoryUI.Get.Fade(0f, 0.4f); busy = false;
        }
        public IEnumerator Out(OwnedCar c)
        {
            if (busy || !inside) yield break; busy = true; Drop(true); StoryUI.Get.Fade(1f, 0.25f); Sound(Sfx.Door, 0.7f, 0.6f); yield return new WaitForSeconds(0.35f);
            Vector3 at = door; float y = doorYaw; InteriorManager.I.CloseChoice(); InteriorManager.I.EndExternal(); Close(); Pl.Teleport(door + Vector3.up * 0.1f, doorYaw);
            if (c != null)
            {
                Vector3 lane; float ly; if (StreetSpot.Lane(door, out lane, out ly) && Flat(lane, door) < 16f) { at = lane; at.y = Ground(lane, door.y); y = ly; } else at = door + Quaternion.Euler(0f, doorYaw, 0f) * Vector3.forward * 4f; fresh = null;
                foreach (Vehicle o in Vehicle.All.ToArray()) if (o != null && !o.claimed && !o.missionTarget && Flat(o.transform.position, at) < 6f) Destroy(o.gameObject); yield return null;
                c.box = 0; Vehicle v = Garage.Make(c, at + Vector3.up * 0.35f, y); if (v != null) { Vehicle.LastPlayerCar = v; Pl.EnterVehicle(v); fresh = v; }
            }
            yield return null; StoryUI.Get.Fade(0f, 0.4f); busy = false;
        }
        /// <summary>Everybody else who throws the player out of an interior.</summary>
        public void Leave() { if (!inside) return; InteriorManager.I.CloseChoice(); InteriorManager.I.EndExternal(); Close(); Pl.Teleport(door + Vector3.up * 0.1f, doorYaw); }
        void Close() { inside = false; Drop(true); Unshow(); if (room != null) Destroy(room.gameObject); room = null; items.Clear(); }
        static void Sound(Sfx s, float v = 0.6f, float p = 1f) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(s, v, p); }

        // ------------------------------------------------------------------ the room
        static Mesh Cube(Vector3 s, float tile)
        {
            Vector3[] n = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }; List<Vector3> v = new List<Vector3>(), nn = new List<Vector3>(); List<Vector2> u = new List<Vector2>(); List<int> t = new List<int>(); Vector3 h = s * 0.5f;
            foreach (Vector3 a in n)
            {
                Vector3 b = Mathf.Abs(a.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, a), c = Vector3.Cross(a, b); int k = v.Count;
                foreach (Vector2 q in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }) { Vector3 p = Vector3.Scale(a + b * q.x + c * q.y, h); v.Add(p); nn.Add(a); u.Add(new Vector2(Vector3.Dot(p, b), Vector3.Dot(p, c)) * tile); }
                bool cw = Vector3.Dot(Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]), a) > 0f; t.AddRange(cw ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
            }
            Mesh m = new Mesh(); m.SetVertices(v); m.SetNormals(nn); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateTangents(); return m;
        }
        GameObject Slab(string n, Vector3 p, Vector3 s, Material m, float tile, bool solid = true)
        {
            GameObject g = new GameObject(n); g.transform.SetParent(room, false); g.transform.localPosition = p; g.AddComponent<MeshFilter>().sharedMesh = Cube(s, tile); g.AddComponent<MeshRenderer>().sharedMaterial = m; if (solid) g.AddComponent<BoxCollider>().size = s; return g;
        }
        void Build()
        {
            if (room != null) Destroy(room.gameObject); Unshow(); items.Clear(); carry = null; Size k = Now; float w = k.w, l = k.l; room = new GameObject("KonteynerIci").transform; room.position = Room;
            int fl = Mathf.Clamp(SlotPrefs.GetInt("konteyner.zemin"), 0, FloorMats.Length - 1); Color wc = WallCols[Mathf.Clamp(SlotPrefs.GetInt("konteyner.duvar"), 0, WallCols.Length - 1)]; Material fm = ApartmentHouse.Mat(FloorMats[fl]), wm = MaterialLibrary.Cloth(wc), rib = MaterialLibrary.Cloth(wc * 0.86f), dark = MaterialLibrary.CarPaint(new Color(0.14f, 0.15f, 0.17f)), glow = MaterialLibrary.Neon(new Color(1f, 0.95f, 0.85f), "kont_tavan");
            Slab("Zemin", new Vector3(0f, -0.15f, l * 0.5f), new Vector3(w, 0.3f, l), fm, ApartmentHouse.Tile(fm)); Slab("Tavan", new Vector3(0f, H + 0.1f, l * 0.5f), new Vector3(w, 0.2f, l), MaterialLibrary.Cloth(new Color(0.78f, 0.79f, 0.8f)), 1f);
            Slab("Sol", new Vector3(-w * 0.5f - 0.1f, H * 0.5f, l * 0.5f), new Vector3(0.2f, H, l), wm, 1f); Slab("Sag", new Vector3(w * 0.5f + 0.1f, H * 0.5f, l * 0.5f), new Vector3(0.2f, H, l), wm, 1f); Slab("Arka", new Vector3(0f, H * 0.5f, l + 0.1f), new Vector3(w, H, 0.2f), wm, 1f); Slab("On", new Vector3(0f, H * 0.5f, -0.1f), new Vector3(w, H, 0.2f), wm, 1f);
            // the corrugation of a container, above and below the band where pictures hang
            foreach (float y in new[] { 0.45f, H - 0.35f }) { float h = y < 1f ? 0.9f : 0.7f; for (float z = 0.3f; z < l; z += 0.5f) for (int s = -1; s <= 1; s += 2) MeshFactory.Box(room, "Oluk", new Vector3(s * (w * 0.5f - 0.02f), y, z), new Vector3(0.05f, h, 0.24f), rib, false, false); for (float x = -w * 0.5f + 0.3f; x < w * 0.5f; x += 0.5f) MeshFactory.Box(room, "Oluk", new Vector3(x, y, l - 0.02f), new Vector3(0.24f, h, 0.05f), rib, false, false); }
            for (float z = 2.5f; z < l; z += 4f) MeshFactory.Box(room, "Kiris", new Vector3(0f, H - 0.08f, z), new Vector3(w, 0.16f, 0.12f), dark, false, false);
            // the roller door (for the car) and the small one (for people)
            float gx = -w * 0.5f + 2.1f; for (int i = 0; i < 13; i++) MeshFactory.Box(room, "Kepenk", new Vector3(gx, 0.12f + i * 0.21f, 0.05f + i % 2 * 0.02f), new Vector3(3.2f, 0.2f, 0.06f), MaterialLibrary.CarPaint(new Color(0.7f, 0.72f, 0.75f)), false, false);
            float dx = w * 0.5f - 1.7f; MeshFactory.Box(room, "Kapi", new Vector3(dx, 1.05f, 0.03f), new Vector3(1f, 2.1f, 0.08f), dark, false, false); MeshFactory.Box(room, "Kol", new Vector3(dx + 0.38f, 1.02f, 0.1f), new Vector3(0.16f, 0.04f, 0.06f), MaterialLibrary.CarPaint(new Color(0.8f, 0.8f, 0.82f)), false, false);
            GameObject ex = MeshFactory.NeonSign(room, "Cikis", "ÇIKIŞ", new Color(0.2f, 1f, 0.5f), Vector3.zero, 0.9f, 0.32f); ex.transform.localPosition = new Vector3(dx, 2.42f, 0.14f); ex.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            int nx = w > 12f ? 2 : 1; for (int ix = 0; ix < nx; ix++) for (float z = 2.6f; z < l; z += GInput.Light ? 7f : 4.6f)
            {
                float x = nx == 1 ? 0f : (ix - 0.5f) * w * 0.5f; MeshFactory.Box(room, "Tup", new Vector3(x, H - 0.2f, z), new Vector3(0.22f, 0.06f, 2f), glow, false, false); Light li = new GameObject("Isik").AddComponent<Light>(); li.transform.SetParent(room, false); li.transform.localPosition = new Vector3(x, H - 0.7f, z); li.type = LightType.Point; li.range = 10f; li.intensity = 9f; li.color = new Color(1f, 0.94f, 0.84f); li.shadows = LightShadows.None;
            }
            // parking places
            for (int i = 1; i <= k.cars; i++) { Vector3 p = Slot(i) - Room; for (int s = -1; s <= 1; s += 2) MeshFactory.Box(room, "Cizgi", p + new Vector3(s * 1.4f, 0.006f, 0f), new Vector3(0.08f, 0.012f, 5.2f), MaterialLibrary.Cloth(new Color(0.95f, 0.8f, 0.15f)), false, false); OwnedCar c = InSlot(i); if (c != null) ShowCar(c, i); }
            foreach (string s in SlotPrefs.GetString("konteyner.esya").Split(';')) { string[] q = s.Split(':'); Kind kd = q.Length == 4 ? Find(q[0]) : null; if (kd != null) { Item it = new Item { k = kd, x = F(q[1]), z = F(q[2]), yaw = F(q[3]) }; items.Add(it); Snap(it); Make(it); } }
        }
        void ShowCar(OwnedCar c, int slot)
        {
            Vehicle v = Garage.Make(c, Slot(slot) + Vector3.up * 0.02f, 180f); c.live = null; c.outside = false; c.box = slot; if (v == null) return; show.Add(v.gameObject); v.missionTarget = true; if (v.rb != null) { v.rb.linearVelocity = Vector3.zero; v.rb.isKinematic = true; }
        }
        void Save() { List<string> l = new List<string>(); foreach (Item i in items) l.Add(i.k.id + ":" + S(i.x) + ":" + S(i.z) + ":" + S(i.yaw)); SlotPrefs.SetString("konteyner.esya", string.Join(";", l.ToArray())); }

        // ------------------------------------------------------------------ things in it
        /// <summary>Wall pieces stick to the wall they look away from; the rest stays inside the room.</summary>
        void Snap(Item i)
        {
            Size k = Now; float w = k.w * 0.5f, l = k.l; i.yaw = Mathf.Round(Mathf.Repeat(i.yaw, 360f) / 45f) * 45f % 360f; float e = i.k.size.x * 0.5f + 0.15f;
            if (i.k.wall)
            {
                i.yaw = Mathf.Round(i.yaw / 90f) * 90f % 360f; if (i.yaw == 90f || i.yaw == 270f) { i.x = i.yaw == 90f ? -w + 0.05f : w - 0.05f; i.z = Mathf.Clamp(i.z, e, l - e); } else { i.z = i.yaw == 180f ? l - 0.05f : 0.05f; i.x = Mathf.Clamp(i.x, -w + e, w - e); } return;
            }
            bool turned = i.yaw == 90f || i.yaw == 270f; float hx = (turned ? i.k.size.z : i.k.size.x) * 0.5f + 0.08f, hz = (turned ? i.k.size.x : i.k.size.z) * 0.5f + 0.08f; i.x = Mathf.Clamp(i.x, -w + hx, w - hx); i.z = Mathf.Clamp(i.z, hz, l - hz);
        }
        void Pose(Item i) { float y = i.k.wall ? 1.75f : i.k.id == "top" ? H - 0.75f : 0f; if (i.go != null) { i.go.transform.localPosition = new Vector3(i.x, y, i.z); i.go.transform.localRotation = Quaternion.Euler(0f, i.yaw, 0f); } }
        void Make(Item i)
        {
            Kind k = i.k; GameObject g = new GameObject("Esya_" + k.id); g.transform.SetParent(room, false); i.go = g; Transform t = g.transform; Vector3 s = k.size;
            Func<Vector3, Vector3, Color, GameObject> B = (p, z, c) => MeshFactory.Box(t, "P", p, z, MaterialLibrary.Cloth(c), false);
            Func<Vector3, float, float, Color, GameObject> C = (p, r, h, c) => { GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(t, false); o.transform.localPosition = p; o.transform.localScale = new Vector3(r * 2f, h * 0.5f, r * 2f); o.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Cloth(c); return o; };
            Color wood = new Color(0.45f, 0.29f, 0.16f), black = new Color(0.05f, 0.05f, 0.06f), steel = new Color(0.6f, 0.62f, 0.65f);
            if (k.id.StartsWith("neon")) { string w = k.id == "neon0" ? "GARAJ" : "WeeK VII"; Color c = k.id == "neon0" ? new Color(1f, 0.45f, 0.1f) : new Color(1f, 0.2f, 0.65f); GameObject n = MeshFactory.NeonSign(t, "Neon", w, c, Vector3.zero, s.x, s.y); n.transform.localPosition = new Vector3(0f, 0.45f, 0.12f); n.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); Lamp(t, new Vector3(0f, 0.4f, 0.7f), c, 4f); }
            else if (k.wall)
            {
                B(new Vector3(0f, 0f, 0.02f), new Vector3(s.x, s.y, 0.06f), k.id == "t3" ? black : new Color(0.5f, 0.36f, 0.13f)); GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(t, false); q.transform.localPosition = new Vector3(0f, 0f, 0.056f); q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); q.transform.localScale = new Vector3(s.x - 0.14f, s.y - 0.14f, 1f); q.GetComponent<Renderer>().sharedMaterial = Art(k.id[1] - '0');
            }
            else if (k.flat) { Material m = ApartmentHouse.Mat(k.id == "hali0" ? "carpetred" : "checker2"); GameObject r = new GameObject("Hali"); r.transform.SetParent(t, false); r.transform.localPosition = Vector3.up * 0.014f; r.AddComponent<MeshFilter>().sharedMesh = Cube(new Vector3(s.x, 0.02f, s.z), ApartmentHouse.Tile(m)); r.AddComponent<MeshRenderer>().sharedMaterial = m; }
            else if (k.id == "torba") { B(new Vector3(0f, 2.6f, 0f), new Vector3(0.03f, 1.5f, 0.03f), steel); C(new Vector3(0f, 1.25f, 0f), 0.2f, 1.15f, new Color(0.6f, 0.08f, 0.08f)); C(new Vector3(0f, 1.5f, 0f), 0.205f, 0.12f, black); C(new Vector3(0f, 0.95f, 0f), 0.205f, 0.12f, black); }
            else if (k.id == "tezgah")
            {
                B(new Vector3(0f, 0.9f, 0f), new Vector3(1.9f, 0.08f, 0.7f), wood); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) B(new Vector3(x * 0.88f, 0.44f, z * 0.28f), new Vector3(0.09f, 0.88f, 0.09f), steel); B(new Vector3(0f, 0.3f, 0f), new Vector3(1.75f, 0.05f, 0.6f), steel); B(new Vector3(0f, 1.36f, -0.32f), new Vector3(1.9f, 0.8f, 0.04f), new Color(0.2f, 0.24f, 0.3f));
                for (int n = 0; n < 7; n++) B(new Vector3(-0.75f + n * 0.25f, 1.42f - n % 3 * 0.06f, -0.28f), new Vector3(0.05f, 0.32f + n % 2 * 0.12f, 0.03f), n % 2 == 0 ? steel : new Color(0.8f, 0.15f, 0.1f)); B(new Vector3(0.55f, 1.06f, 0.02f), new Vector3(0.5f, 0.24f, 0.28f), new Color(0.75f, 0.1f, 0.08f));
            }
            else if (k.id == "lastik") for (int n = 0; n < 4; n++) { C(new Vector3(0f, 0.12f + n * 0.225f, 0f), 0.35f, 0.2f, black); C(new Vector3(0f, 0.12f + n * 0.225f, 0f), 0.2f, 0.215f, steel); }
            else if (k.id == "varil") { C(new Vector3(0f, 0.45f, 0f), 0.29f, 0.88f, new Color(0.1f, 0.3f, 0.6f)); foreach (float y in new[] { 0.05f, 0.3f, 0.6f, 0.87f }) C(new Vector3(0f, y, 0f), 0.305f, 0.04f, steel); }
            else if (k.id == "langirt")
            {
                B(new Vector3(0f, 0.72f, 0f), new Vector3(1.4f, 0.24f, 0.8f), wood); B(new Vector3(0f, 0.8f, 0f), new Vector3(1.26f, 0.1f, 0.66f), new Color(0.1f, 0.5f, 0.2f)); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) B(new Vector3(x * 0.62f, 0.3f, z * 0.32f), new Vector3(0.09f, 0.6f, 0.09f), black);
                for (int n = 0; n < 6; n++) { float x = -0.5f + n * 0.2f; B(new Vector3(x, 0.92f, 0f), new Vector3(0.02f, 0.02f, 1.15f), steel); for (int z = -1; z <= 1; z++) B(new Vector3(x, 0.89f, z * 0.2f), new Vector3(0.04f, 0.12f, 0.05f), n % 2 == 0 ? new Color(0.8f, 0.1f, 0.1f) : new Color(0.1f, 0.2f, 0.75f)); }
            }
            else if (k.id == "top") { B(new Vector3(0f, 0.5f, 0f), new Vector3(0.02f, 0.6f, 0.02f), steel); GameObject o = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(t, false); o.transform.localScale = Vector3.one * 0.46f; o.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.CarPaint(new Color(0.85f, 0.86f, 0.9f)); Lamp(t, new Vector3(0f, -0.5f, 0f), new Color(0.75f, 0.35f, 1f), 6f); }
            else
            {
                GameObject f = ModelLibrary.Furnish(t, k.id, t.position, s, 0f); if (f == null) B(new Vector3(0f, s.y * 0.5f, 0f), s, wood); if (k.id == "floorlamp") Lamp(t, new Vector3(0f, 1.7f, 0f), new Color(1f, 0.82f, 0.55f), 5f);
                if (k.id == "tvstand") ModelLibrary.Furnish(t, "tv", t.position + Vector3.up * 0.5f, new Vector3(1.4f, 0.85f, 0.3f), 0f);
            }
            if (!k.wall && !k.flat && k.id != "top") { BoxCollider bc = g.AddComponent<BoxCollider>(); bc.center = Vector3.up * s.y * 0.5f; bc.size = new Vector3(s.x * 0.9f, s.y, s.z * 0.9f); }
            Pose(i);
        }
        static void Lamp(Transform t, Vector3 p, Color c, float range) { if (GInput.Light) return; Light l = new GameObject("Isik").AddComponent<Light>(); l.transform.SetParent(t, false); l.transform.localPosition = p; l.type = LightType.Point; l.range = range; l.intensity = range; l.color = c; l.shadows = LightShadows.None; }

        static readonly Material[] arts = new Material[5];
        /// <summary>The pictures, painted by code.</summary>
        static Material Art(int n)
        {
            n = Mathf.Clamp(n, 0, 4); if (arts[n] != null) return arts[n]; const int W = 320, Hh = 200; Color32[] px = new Color32[W * Hh]; System.Random rn = new System.Random(77); float[] tall = new float[40]; for (int i = 0; i < 40; i++) tall[i] = 0.25f + (float)rn.NextDouble() * 0.4f;
            Vector4[] rc = new Vector4[14]; Color[] cc = { new Color(0.9f, 0.2f, 0.15f), new Color(0.98f, 0.8f, 0.1f), new Color(0.1f, 0.25f, 0.65f), new Color(0.95f, 0.94f, 0.9f), new Color(0.06f, 0.06f, 0.07f) }; for (int i = 0; i < 14; i++) rc[i] = new Vector4((float)rn.NextDouble(), (float)rn.NextDouble(), 0.05f + (float)rn.NextDouble() * 0.2f, 0.05f + (float)rn.NextDouble() * 0.25f);
            for (int yy = 0; yy < Hh; yy++) for (int xx = 0; xx < W; xx++)
            {
                float x = xx / (float)W, y = yy / (float)Hh; Color c; float brush = 0.94f + 0.12f * Mathf.PerlinNoise(xx * 0.05f, yy * 0.35f);
                if (n == 0)
                {
                    c = y > 0.4f ? Color.Lerp(new Color(1f, 0.62f, 0.25f), new Color(0.45f, 0.2f, 0.5f), (y - 0.4f) / 0.6f) : Color.Lerp(new Color(0.1f, 0.12f, 0.3f), new Color(0.75f, 0.35f, 0.3f), y / 0.4f * 0.8f); float d = Mathf.Sqrt((x - 0.6f) * (x - 0.6f) * 2.56f + (y - 0.46f) * (y - 0.46f)); if (d < 0.13f && y > 0.4f) c = new Color(1f, 0.93f, 0.6f); if (y < 0.4f && Mathf.Abs(x - 0.6f) < 0.05f + (0.4f - y) * 0.16f && Mathf.Sin(y * 160f) > -0.2f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.5f), 0.7f);
                    float tr = 0.2f + 0.03f * Mathf.Sin(y * 5f); if (Mathf.Abs(x - tr) < 0.008f && y < 0.76f) c = new Color(0.05f, 0.04f, 0.06f); float dx = (x - 0.215f) * 1.6f, dy = y - 0.76f, a = Mathf.Atan2(dy, dx), r = Mathf.Sqrt(dx * dx + dy * dy); if (r < 0.2f * Mathf.Abs(Mathf.Sin(a * 3.5f)) + 0.015f && a > -1.2f || r < 0.02f) c = new Color(0.05f, 0.05f, 0.06f);
                }
                else if (n == 1)
                {
                    c = y > 0.34f ? Color.Lerp(new Color(0.95f, 0.85f, 0.72f), new Color(0.35f, 0.6f, 0.85f), (y - 0.34f) / 0.66f) : Color.Lerp(new Color(0.05f, 0.22f, 0.36f), new Color(0.2f, 0.5f, 0.62f), y / 0.34f + 0.15f * Mathf.Sin(xx * 0.3f + yy * 1.7f)); float hill = 0.4f + 0.05f * Mathf.Sin(x * 9f) + 0.03f * Mathf.Sin(x * 23f); if (y > 0.34f && y < hill) c = new Color(0.3f, 0.42f, 0.36f);
                    bool deck = Mathf.Abs(y - 0.53f) < 0.011f, tower = (Mathf.Abs(x - 0.24f) < 0.011f || Mathf.Abs(x - 0.76f) < 0.011f) && y > 0.33f && y < 0.86f; float u = (x - 0.5f) / 0.26f, cab = 0.56f + 0.29f * u * u; if (Mathf.Abs(u) > 1f) cab = 0.85f - (Mathf.Abs(u) - 1f) * 0.36f; bool cable = Mathf.Abs(y - cab) < 0.007f, hang = xx % 11 == 0 && y > 0.53f && y < cab; if (deck || tower || cable) c = new Color(0.32f, 0.34f, 0.4f); else if (hang) c = Color.Lerp(c, new Color(0.32f, 0.34f, 0.4f), 0.6f);
                }
                else if (n == 2)
                {
                    c = y > 0.3f ? Color.Lerp(new Color(0.2f, 0.22f, 0.27f), new Color(0.05f, 0.06f, 0.09f), y) : new Color(0.13f, 0.13f, 0.15f); float roof = 0.36f + 0.2f * Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(x - 0.47f) / 0.24f, 2.4f)), body = 0.42f - 0.05f * Mathf.Pow(Mathf.Abs(x - 0.45f) / 0.38f, 3f); bool inBody = x > 0.1f && x < 0.9f && y > 0.23f && y < Mathf.Max(roof, body); if (inBody) c = Color.Lerp(new Color(0.55f, 0.03f, 0.03f), new Color(1f, 0.16f, 0.1f), (y - 0.23f) * 4f); if (y > 0.43f && y < roof - 0.02f && Mathf.Abs(x - 0.47f) < 0.17f && Mathf.Abs(x - 0.47f) > 0.006f) c = new Color(0.45f, 0.6f, 0.72f);
                    foreach (float wx in new[] { 0.26f, 0.73f }) { float d = Mathf.Sqrt((x - wx) * (x - wx) * 2.56f + (y - 0.25f) * (y - 0.25f)); if (d < 0.1f) c = d < 0.06f ? new Color(0.75f, 0.76f, 0.78f) * (Mathf.Sin(Mathf.Atan2(y - 0.25f, (x - wx) * 1.6f) * 5f) > 0f ? 1f : 0.4f) : new Color(0.03f, 0.03f, 0.03f); } if (x > 0.86f && x < 0.9f && y > 0.34f && y < 0.375f) c = new Color(1f, 0.95f, 0.7f);
                }
                else if (n == 3) { c = new Color(0.93f, 0.91f, 0.86f); for (int i = 0; i < 14; i++) if (Mathf.Abs(x - rc[i].x) < rc[i].z && Mathf.Abs(y - rc[i].y) < rc[i].w) c = cc[i % 5]; if (xx % 64 < 3 || yy % 50 < 3) c = new Color(0.05f, 0.05f, 0.06f); }
                else { int b = (int)(x * 26f); float h = tall[b]; c = y < h ? new Color(0.05f, 0.06f, 0.12f) : Color.Lerp(new Color(0.35f, 0.12f, 0.4f), new Color(0.03f, 0.04f, 0.14f), y); if (y < h - 0.02f && y > 0.06f && xx * 26 % W > 60 && xx % 5 < 2 && yy % 8 < 4 && Mathf.Repeat(Mathf.Sin(xx / 5 * 12.9f + yy / 8 * 78.2f) * 43758f, 1f) > 0.45f) c = new Color(1f, 0.85f, 0.45f); float d = Mathf.Sqrt((x - 0.82f) * (x - 0.82f) * 2.56f + (y - 0.82f) * (y - 0.82f)); if (d < 0.07f) c = new Color(0.95f, 0.95f, 0.88f); }
                c *= brush; c.a = 1f; px[yy * W + xx] = c;
            }
            Texture2D t = new Texture2D(W, Hh, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 6 }; t.SetPixels32(px); t.Apply(true, true); return arts[n] = MaterialLibrary.Textured("KonteynerTablo" + n, t, 0.25f);
        }

        // ------------------------------------------------------------------ carrying and placing
        void Aim(Item i)
        {
            Vector3 p = Pl.transform.position - Room; float y = CameraRig.Instance != null ? CameraRig.Instance.Yaw : Pl.transform.eulerAngles.y; Vector3 f = Quaternion.Euler(0f, y, 0f) * Vector3.forward; Size k = Now;
            if (i.k.wall)
            {
                float tx = Mathf.Abs(f.x) < 0.01f ? 99f : ((f.x > 0f ? 1f : -1f) * k.w * 0.5f - p.x) / f.x, tz = Mathf.Abs(f.z) < 0.01f ? 99f : ((f.z > 0f ? k.l : 0f) - p.z) / f.z; bool side = tx < tz; Vector3 h = p + f * Mathf.Min(tx, tz); i.x = h.x; i.z = h.z; i.yaw = side ? (f.x > 0f ? 270f : 90f) : f.z > 0f ? 180f : 0f;
            }
            else { Vector3 h = p + f * (1.1f + Mathf.Max(i.k.size.x, i.k.size.z) * 0.5f); i.x = h.x; i.z = h.z; i.yaw = y + 180f; }
            Snap(i);
        }
        bool Clash(Item i)
        {
            if (i.k.flat || i.k.id == "top") return false; float r = Mathf.Min(i.k.size.x, i.k.size.z) * 0.5f;
            if (!i.k.wall) { for (int s = 1; s <= Now.cars; s++) { Vector3 q = Slot(s) - Room; if (Mathf.Abs(i.x - q.x) < 1.3f + r && Mathf.Abs(i.z - q.z) < 2.6f + r) return true; } if (Flat(new Vector3(i.x, 0f, i.z), Entry - Room) < 0.9f + r) return true; }
            foreach (Item o in items) { if (o == i || o.k.flat || o.k.id == "top" || o.k.wall != i.k.wall) continue; float d = Flat(new Vector3(i.x, 0f, i.z), new Vector3(o.x, 0f, o.z)); if (i.k.wall ? o.yaw == i.yaw && d < (o.k.size.x + i.k.size.x) * 0.5f : d < (Mathf.Min(o.k.size.x, o.k.size.z) * 0.5f + r) * 0.95f) return true; }
            return false;
        }
        void Carry() { Aim(carry); Pose(carry); }
        void Take(Item i) { carry = i; carryAt = Time.time; if (i.go == null) Make(i); foreach (Collider c in i.go.GetComponents<Collider>()) c.enabled = false; }
        /// <summary>Leaves the thing where it is held; a leave while the place is taken puts it somewhere anyway.</summary>
        void Drop(bool force) { if (carry == null) return; if (!force && Clash(carry)) { G.Notify("Burası dolu. Biraz yana dön.", UITheme.Bad); return; } if (carry.go != null) foreach (Collider c in carry.go.GetComponents<Collider>()) c.enabled = true; carry = null; Save(); Sound(Sfx.Impact, 0.5f, 0.8f); }

        string Tick(bool can, Vector3 w)
        {
            Vector3 p = w - Room; Size k = Now; bool e = can && !busy && GInput.GetKeyDown(KeyCode.E); if (p.y < -3f || p.y > 6f) { Pl.Teleport(Entry, 0f); return ""; } if (busy) return "";
            if (carry != null) { if (e && Time.time > carryAt + 0.25f) Drop(false); return carry == null ? "" : Clash(carry) ? "Burası dolu, etrafına bak" : "[E]  Buraya koy  ·  " + carry.k.name + (carry.k.wall ? "  (duvara bak)" : "  (yürü ve dön)"); }
            if (Mathf.Abs(p.x - (k.w * 0.5f - 1.7f)) < 1.2f && p.z < 1.15f) { if (e) StartCoroutine(Out(null)); return "[E]  Dışarı çık"; }
            for (int i = 1; i <= k.cars; i++) { OwnedCar c = InSlot(i); if (c == null) continue; Vector3 q = Slot(i) - Room; if (Mathf.Abs(p.x - q.x) < 2.1f && Mathf.Abs(p.z - q.z) < 2.9f) { if (e) StartCoroutine(Out(c)); return "[E]  Arabanla çık  ·  " + c.Def.name; } }
            Item n = Nearest(p); if (e) { if (n != null) ItemMenu(n); else Menu(); } return n != null ? "[E]  " + n.k.name + ": taşı ya da sat" : "[E]  Konteynerini özelleştir";
        }
        Item Nearest(Vector3 p) { Item b = null; float bd = 1e9f; foreach (Item i in items) { float d = Flat(p, new Vector3(i.x, 0f, i.z)) - (i.k.flat ? 0f : Mathf.Min(i.k.size.x, i.k.size.z) * 0.5f), lim = i.k.wall ? 1.3f : i.k.flat ? 0.4f : 0.85f; if (d < lim && d < bd) { bd = d; b = i; } } return b; }

        // ------------------------------------------------------------------ menus
        static InteriorManager.ChoiceOption O(string l, Action a, Color c) { return new InteriorManager.ChoiceOption(l, () => { InteriorManager.I.CloseChoice(); if (a != null) a(); }, c); }
        static void Ask(string t, string b, List<InteriorManager.ChoiceOption> o) { InteriorManager.I.ShowChoice(t, b, o); }
        public void Menu()
        {
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption> { O("EŞYA AL  ·  koltuk, tablo, neon...", ShopMenu, UITheme.Good), O("DUVAR RENGİ", () => Colours(0), UITheme.Cyan), O("ZEMİN", () => Colours(1), UITheme.Cyan), O("DIŞ RENK", () => Colours(2), UITheme.Cyan) };
            if (Level < Sizes.Length) { Size n = Sizes[Level]; float f = n.price - Now.price; o.Add(O("BÜYÜT  ·  " + n.note + "  ·  " + UIFactory.Money(f), () => { if (!G.SpendMoney(f)) return; Grow(); }, UITheme.Amber)); } o.Add(O("KAPAT", null, UITheme.Muted));
            Ask("KONTEYNERİM", Now.name + "  ·  " + CarsIn + " / " + Now.cars + " araba  ·  " + items.Count + " eşya\nNakit: " + UIFactory.Money(G.Money) + "\n\nAldığın eşya eline gelir: yürü, dön, beğendiğin yere bırak. Sonra yanına gidip yine taşıyabilirsin.", o);
        }
        void Grow() { SlotPrefs.SetInt("konteyner.boy", Level + 1); SlotPrefs.SetString("konteyner.yer0", ""); SlotPrefs.SetString("konteyner.yer2", ""); Stand(true); InteriorManager.I.BeginExternal(door + Vector3.up * 0.1f, Tick); Build(); Pl.Teleport(Entry, 0f); Sound(Sfx.Success, 0.7f); G.Notify("Konteyner büyüdü: " + Now.note + ".", UITheme.Good); }
        void ShopMenu() { List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>(); for (int g = 0; g < Groups.Length; g++) { int q = g; o.Add(O(Groups[g], () => GroupMenu(q), UITheme.Cyan)); } o.Add(O("GERİ", Menu, UITheme.Muted)); Ask("EŞYA AL", "Nakit: " + UIFactory.Money(G.Money), o); }
        void GroupMenu(int g)
        {
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>(); foreach (Kind k in Kinds) if (k.group == g) { Kind q = k; o.Add(O(k.name + "  ·  " + UIFactory.Money(k.price), () => Buy(q), k.price <= G.Money ? UITheme.Good : UITheme.Muted)); } o.Add(O("GERİ", ShopMenu, UITheme.Muted)); Ask(Groups[g], "Nakit: " + UIFactory.Money(G.Money), o);
        }
        void Buy(Kind k)
        {
            if (items.Count >= 60) { G.Notify("Konteyner tıka basa dolu. Önce bir şey sat.", UITheme.Bad); return; } if (!G.SpendMoney(k.price)) return; Item i = new Item { k = k }; Aim(i); items.Add(i); Take(i); Sound(Sfx.Cash, 0.7f);
        }
        void ItemMenu(Item i)
        {
            float back = Mathf.Round(i.k.price * 0.5f); Ask(i.k.name.ToUpper(new CultureInfo("tr-TR")), "Ne yapalım?", new List<InteriorManager.ChoiceOption> { O("TAŞI", () => Take(i), UITheme.Good), O("SAT  ·  +" + UIFactory.Money(back), () => { items.Remove(i); if (i.go != null) Destroy(i.go); Save(); G.AddMoney(back, true); }, UITheme.Amber), O("KONTEYNER MENÜSÜ", Menu, UITheme.Cyan), O("KAPAT", null, UITheme.Muted) });
        }
        void Colours(int what)
        {
            string[] n = what == 0 ? WallNames : what == 1 ? FloorNames : PaintNames; string key = what == 0 ? "konteyner.duvar" : what == 1 ? "konteyner.zemin" : "konteyner.renk"; List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            for (int i = 0; i < n.Length; i++) { int q = i; o.Add(O(n[i] + (SlotPrefs.GetInt(key) == i ? "  ·  şimdiki" : ""), () => { SlotPrefs.SetInt(key, q); if (what == 2) { Stand(true); G.Notify("Dışarısı boyandı.", UITheme.Good); } else Build(); Sound(Sfx.Success, 0.5f); }, UITheme.Cyan)); } o.Add(O("GERİ", Menu, UITheme.Muted)); Ask(what == 0 ? "DUVAR RENGİ" : what == 1 ? "ZEMİN" : "DIŞ RENK", "Boya bizden, ücretsiz.", o);
        }

        // ------------------------------------------------------------------ buying it
        /// <summary>The papers: size 1-3 and colour. The place is found at the next moment.</summary>
        public void Own(int level, int paint) { SlotPrefs.SetInt("konteyner.boy", level); SlotPrefs.SetInt("konteyner.renk", paint); SlotPrefs.SetString("konteyner.yer0", ""); SlotPrefs.SetString("konteyner.yer2", ""); Stand(true); }
        public bool BuyByPhone(int level) { Size k = Sizes[level - 1]; if (!G.SpendMoney(k.price)) return false; Own(level, 0); if (shell != null) Waypoint.Set(door); G.Notify("Konteynerin evinin önüne bırakıldı. Kendi arabanla yanına gel.", UITheme.Good); return true; }
        /// <summary>A present: put down by itself (story and tests).</summary>
        public void Gift(string id, float x, float z, float yaw) { Kind k = Find(id); if (k == null) return; Item i = new Item { k = k, x = x, z = z, yaw = yaw }; Snap(i); items.Add(i); if (room != null) Make(i); Save(); }
        /// <summary>Tests: "komut konteyner al 2 1 | gir | cik | hepsi | menu | esya sofa 1 5 180".</summary>
        public string Qa(string[] a)
        {
            string c = a.Length > 1 ? a[1] : ""; if (c == "al") Own(int.Parse(a[2]), int.Parse(a[3])); else if (c == "gir") StartCoroutine(Go(Pl.CurrentVehicle)); else if (c == "cik") StartCoroutine(Out(a.Length > 2 ? InSlot(int.Parse(a[2])) : null)); else if (c == "menu") Menu(); else if (c == "arabam") Garage.Add(Pl.CurrentVehicle, 100f); else if (c == "bak") { Pl.Teleport(Room + new Vector3(F(a[2]), 0.1f, F(a[3])), F(a[4])); if (CameraRig.Instance != null) CameraRig.Instance.Yaw = F(a[4]); } else if (c == "eve") { Vector3 hd; float hy; HomeSpot(out hd, out hy); Pl.Teleport(hd + Vector3.up * 0.3f, hy); } else if (c == "git" && shell != null) { Pl.Teleport(door + Quaternion.Euler(0f, doorYaw + 20f, 0f) * Vector3.forward * 5f + Vector3.up * 0.4f, doorYaw + 200f); if (CameraRig.Instance != null) CameraRig.Instance.Yaw = doorYaw + 200f; } else if (c == "esya") Gift(a[2], F(a[3]), F(a[4]), F(a[5]));
            else if (c == "hepsi") { float z = 1.2f; int i = 0; foreach (Kind k in Kinds) { if (k.wall) Gift(k.id, 0f, 1.6f + i++ * 2.7f % (Now.l - 2f), i % 2 == 0 ? 90f : 270f); else { Gift(k.id, Now.w * 0.5f - 1.2f - (i % 2) * 2.6f, z += 0.9f, 270f); i++; } } } return "konteyner " + c + " boy " + Level + " kapi " + door + " esya " + items.Count + " araba " + CarsIn;
        }
    }
}
