using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Walk-in interaction points inside the big buildings (elevators, desks, the vault, airport gates). The nearest
    /// one in range shows its prompt; E uses it (or holding E for "hold" spots).
    /// </summary>
    public class Interactions : MonoBehaviour
    {
        public class Spot { public Vector3 pos; public float radius = 2.2f; public Func<string> prompt; public Action act; public float hold; }
        public static readonly List<Spot> Spots = new List<Spot>();
        static Interactions inst;
        bool showing; float held; Spot heldSpot;

        public static Spot Add(Vector3 pos, Func<string> prompt, Action act, float hold = 0f, float radius = 2.2f)
        {
            if (inst == null) inst = new GameObject("Interactions").AddComponent<Interactions>();
            Spot s = new Spot { pos = pos, prompt = prompt, act = act, hold = hold, radius = radius };
            Spots.Add(s);
            return s;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            Spot best = null; float bd = float.MaxValue;
            if (g != null && g.Player != null && g.Phase == GamePhase.Playing && !g.InVehicle && g.CanControl)
            {
                Vector3 pp = g.Player.transform.position;
                for (int i = 0; i < Spots.Count; i++)
                {
                    Spot s = Spots[i];
                    if (StoryMode.InMission && !StoryMode.Mine(s)) continue;   // only what the mission needs
                    if (Mathf.Abs(s.pos.y - pp.y) > 2.6f) continue;
                    float d = Vector2.Distance(new Vector2(s.pos.x, s.pos.z), new Vector2(pp.x, pp.z));
                    if (d < s.radius && d < bd) { bd = d; best = s; }
                }
            }
            if (best == null)
            {
                if (showing && g != null && g.Hud != null) g.Hud.SetPrompt("");
                showing = false; held = 0f; heldSpot = null;
                return;
            }
            string p = best.prompt != null ? best.prompt() : ""; bool story = StoryMode.Mine(best);
            if (best.hold > 0f)
            {
                if (heldSpot != best) { heldSpot = best; held = 0f; }
                if (GInput.GetKeyDown(KeyCode.E)) held += best.hold * 0.12f; if (GInput.GetKey(KeyCode.E)) held += Time.deltaTime; else held = Mathf.Max(0f, held - Time.deltaTime * 0.25f);
                if (held > 0f && !story) p += "  " + Mathf.RoundToInt(Mathf.Clamp01(held / best.hold) * 100f) + "%";
                if (held >= best.hold) { held = 0f; if (best.act != null) best.act(); }
            }
            else if (GInput.GetKeyDown(KeyCode.E) && best.act != null) best.act();
            if (story) StoryGuide.Show(p, best.hold > 0f ? held / best.hold : -1f); else if (g.Hud != null) g.Hud.SetPrompt(p);
            showing = true;
        }
    }

    /// <summary>Bounds of the walk-in buildings: no rain or snow inside them.</summary>
    public static class BigBuildingZones
    {
        public static readonly List<Bounds> Zones = new List<Bounds>();
        public static int ZoneAt(Vector3 p)
        {
            Vector3 q = p + Vector3.up;
            for (int i = 0; i < Zones.Count; i++) if (Zones[i].Contains(q)) return i;
            return -1;
        }
        static int frame = -1; static bool inside;
        public static bool PlayerInside
        {
            get
            {
                if (frame == Time.frameCount) return inside;
                frame = Time.frameCount;
                inside = false;
                GameManager g = GameManager.I;
                if (g == null || g.Player == null) return false;
                Vector3 p = g.Player.transform.position + Vector3.up;
                for (int i = 0; i < Zones.Count; i++) if (Zones[i].Contains(p)) { inside = true; break; }
                return inside;
            }
        }
    }

    public partial class CityGenerator
    {
        // landmark footprints (centre x, centre z, width, depth)
        static readonly Vector4 HospitalRect = new Vector4(-440f, 1450f, 100f, 64f);
        static readonly Vector4 PoliceRect = new Vector4(440f, 1450f, 96f, 60f);
        static readonly Vector4 BankRect = new Vector4(165f, 1372f, 64f, 48f);
        static readonly Vector4 HotelRect = new Vector4(-165f, 1372f, 52f, 44f);
        static readonly Vector4 Hotel2Rect = new Vector4(0f, 1726f, 84f, 44f);
        static readonly Vector4 TerminalRect = new Vector4(-150f, 1880f, 240f, 56f); public static readonly Vector3 LaxDoor = new Vector3(-150f, 0.5f, 1846f);

        void ReserveBigLandmarks()
        {
            foreach (Vector4 r in new[] { HospitalRect, PoliceRect, BankRect, HotelRect, Hotel2Rect })
                northReserved.Add(new Rect(r.x - r.z * 0.5f - 6f, r.y - r.w * 0.5f - 6f, r.z + 12f, r.w + 12f));
            northReserved.Add(new Rect(-NorthX, 1826f, NorthX * 2f, NorthZ1 - 1826f));   // the whole airport
        }

        void BuildBigLandmarks()
        {
            BuildHospital();
            BuildPoliceHQ();
            BuildBankHQ();
            BuildHotel("Grand L.A. Otel", HotelRect, 10, new Color(1f, 0.75f, 0.3f));
            BuildHotel("Ocean Palm Otel", Hotel2Rect, 7, new Color(0.3f, 0.95f, 1f));
            BuildAirport();
        }

        void Register(ShopKind kind, string name, Vector3 entrance, Vector3 center)
        {
            BigPlaces.Add(new ShopInstance { kind = kind, name = name, entrance = entrance, center = center, landmark = true });
        }

        // ------------------------------------------------------------------ generic multi-storey shell

        class Big { public Transform root; public Vector3 c; public float w, d, fh; public int floors; public float[] y; }

        /// <summary>
        /// A hollow building you walk into: a slab per floor, outer walls with a glass band, the main door on the
        /// south side, a lift at the east end of the corridor and (optionally) rooms either side of the corridor.
        /// </summary>
        Big Shell(string name, Vector4 rect, int floors, float fh, Material fac, Color accent, int roomFrom, float roomW, float groundH = 0f)
        {
            Big b = new Big { c = new Vector3(rect.x, 0f, rect.y), w = rect.z, d = rect.w, fh = fh, floors = floors, y = new float[floors] };
            GameObject go = new GameObject("Block_Big_" + name);
            go.transform.SetParent(StaticRoot, false);
            go.transform.localPosition = b.c;
            b.root = go.transform;
            Transform t = b.root;
            float w = b.w, d = b.d;
            Material inner = MaterialLibrary.Concrete, glass = MaterialLibrary.Glass("bigglass", new Color(0.55f, 0.78f, 0.92f, 0.45f)), floorMat = MaterialLibrary.Sidewalk;
            float y0 = 0f;
            for (int f = 0; f < floors; f++)
            {
                float h = f == 0 && groundH > 0f ? groundH : fh;
                b.y[f] = y0 + 0.2f;
                MeshFactory.Box(t, "Floor" + f, new Vector3(0f, y0 + 0.1f, 0f), new Vector3(w, 0.2f, d), floorMat, true);
                // outer walls: a solid sill, a glass band, a solid head
                bool door = f == 0;
                WallX(t, -d * 0.5f, w, y0, h, fac, glass, door ? 9f : 0f);
                WallX(t, d * 0.5f, w, y0, h, fac, glass, 0f);
                WallZ(t, -w * 0.5f, d, y0, h, fac, glass);
                WallZ(t, w * 0.5f, d, y0, h, fac, glass);
                // ceiling lights
                for (float lx = -w * 0.5f + 6f; lx < w * 0.5f - 4f; lx += 10f)
                    MeshFactory.Box(t, "Light", new Vector3(lx, y0 + h - 0.08f, 0f), new Vector3(2.4f, 0.06f, 0.8f), MaterialLibrary.Neon(new Color(1f, 0.97f, 0.9f), "ceiling"), false, false);
                // rooms either side of a 4.4 m corridor
                if (f >= roomFrom && roomW > 0f) Rooms(t, w, d, y0, h, roomW, inner);
                // the lift at the east end of the corridor
                MeshFactory.Box(t, "LiftDoor" + f, new Vector3(w * 0.5f - 0.35f, y0 + 1.3f, 0f), new Vector3(0.12f, 2.6f, 2.2f), MaterialLibrary.Metal);
                MeshFactory.Box(t, "LiftSign" + f, new Vector3(w * 0.5f - 0.32f, y0 + 2.9f, 0f), new Vector3(0.05f, 0.4f, 1.2f), MaterialLibrary.Neon(accent, "lift"));
                y0 += h;
            }
            MeshFactory.Box(t, "Roof", new Vector3(0f, y0 + 0.2f, 0f), new Vector3(w + 0.6f, 0.4f, d + 0.6f), MaterialLibrary.Roof, true);
            for (int i = 0; i < 4; i++) MeshFactory.RooftopAC(t, new Vector3(-w * 0.3f + i * w * 0.2f, y0 + 0.4f, d * 0.2f));
            BigBuildingZones.Zones.Add(new Bounds(b.c + Vector3.up * y0 * 0.5f, new Vector3(w - 0.6f, y0, d - 0.6f)));

            // lift: E goes one floor up (from the top floor back to the lobby)
            for (int f = 0; f < floors; f++)
            {
                int ff = f;
                Vector3 spot = b.c + new Vector3(w * 0.5f - 2.2f, b.y[f], 0f);
                Interactions.Add(spot, () => "[E] Asansör  ·  Kat " + ff + " → " + ((ff + 1) % b.floors == 0 ? "Lobi" : "Kat " + ((ff + 1) % b.floors)), () =>
                {
                    int to = (ff + 1) % b.floors;
                    GameManager.I.Player.TeleportTo(b.c + new Vector3(w * 0.5f - 3.4f, b.y[to] + 0.1f, 0f), -90f);
                    if (AudioManager.I != null) AudioManager.I.UiClick();
                }, 0f, 2f);
            }
            return b;
        }

        static void WallX(Transform t, float z, float w, float y0, float h, Material fac, Material glass, float doorW)
        {
            float sill = 1.1f, head = 0.9f;
            if (doorW <= 0f)
            {
                MeshFactory.Box(t, "WSill", new Vector3(0f, y0 + sill * 0.5f, z), new Vector3(w, sill, 0.5f), fac, true);
                MeshFactory.Box(t, "WGlass", new Vector3(0f, y0 + sill + (h - sill - head) * 0.5f, z), new Vector3(w, h - sill - head, 0.2f), glass, true);
                MeshFactory.Box(t, "WHead", new Vector3(0f, y0 + h - head * 0.5f, z), new Vector3(w, head, 0.5f), fac, true);
                return;
            }
            // two side pieces and a lintel above the doorway
            float side = (w - doorW) * 0.5f, cx = doorW * 0.5f + side * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                MeshFactory.Box(t, "WSill", new Vector3(s * cx, y0 + sill * 0.5f, z), new Vector3(side, sill, 0.5f), fac, true);
                MeshFactory.Box(t, "WGlass", new Vector3(s * cx, y0 + sill + (h - sill - head) * 0.5f, z), new Vector3(side, h - sill - head, 0.2f), glass, true);
                MeshFactory.Box(t, "WHead", new Vector3(s * cx, y0 + h - head * 0.5f, z), new Vector3(side, head, 0.5f), fac, true);
            }
            MeshFactory.Box(t, "Lintel", new Vector3(0f, y0 + 3.6f + (h - 3.6f) * 0.5f, z), new Vector3(doorW, h - 3.6f, 0.5f), fac, true);
            MeshFactory.Box(t, "DoorCanopy", new Vector3(0f, y0 + 3.7f, z - 2f), new Vector3(doorW + 3f, 0.25f, 4f), MaterialLibrary.Metal);
        }

        static void WallZ(Transform t, float x, float d, float y0, float h, Material fac, Material glass)
        {
            float sill = 1.1f, head = 0.9f;
            MeshFactory.Box(t, "WSill", new Vector3(x, y0 + sill * 0.5f, 0f), new Vector3(0.5f, sill, d), fac, true);
            MeshFactory.Box(t, "WGlass", new Vector3(x, y0 + sill + (h - sill - head) * 0.5f, 0f), new Vector3(0.2f, h - sill - head, d), glass, true);
            MeshFactory.Box(t, "WHead", new Vector3(x, y0 + h - head * 0.5f, 0f), new Vector3(0.5f, head, d), fac, true);
        }

        /// <summary>Rooms on both sides of a corridor along x, each with a doorway onto the corridor.</summary>
        static void Rooms(Transform t, float w, float d, float y0, float h, float roomW, Material inner)
        {
            const float cor = 2.2f, doorW = 1.6f;
            float x0 = -w * 0.5f + 0.3f, x1 = w * 0.5f - 5f;   // keep the lift lobby at the east end open
            int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / roomW));
            float rw = (x1 - x0) / n;
            float wallH = h - 0.2f, wy = y0 + 0.2f + wallH * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                float zc = s * cor, zo = s * (d * 0.5f - 0.3f);
                for (int i = 0; i < n; i++)
                {
                    float a = x0 + i * rw, b2 = a + rw, mid = (a + b2) * 0.5f;
                    // corridor wall with a door gap in the middle of the room
                    float l1 = mid - doorW * 0.5f - a, l2 = b2 - (mid + doorW * 0.5f);
                    MeshFactory.Box(t, "CorWall", new Vector3(a + l1 * 0.5f, wy, zc), new Vector3(l1, wallH, 0.2f), inner, true);
                    MeshFactory.Box(t, "CorWall", new Vector3(b2 - l2 * 0.5f, wy, zc), new Vector3(l2, wallH, 0.2f), inner, true);
                    MeshFactory.Box(t, "CorHead", new Vector3(mid, y0 + 2.4f + (h - 2.6f) * 0.5f, zc), new Vector3(doorW, h - 2.6f, 0.2f), inner, true);
                    // partition to the next room
                    MeshFactory.Box(t, "Partition", new Vector3(b2, wy, (zc + zo) * 0.5f), new Vector3(0.2f, wallH, Mathf.Abs(zo - zc)), inner, true);
                }
                MeshFactory.Box(t, "CorEnd", new Vector3(x1, wy, (zc + zo) * 0.5f), new Vector3(0.2f, wallH, Mathf.Abs(zo - zc)), inner, true);
            }
        }

        /// <summary>Furniture helper: a box with a collider.</summary>
        static GameObject Prop(Transform t, string n, Vector3 p, Vector3 s, Material m, bool col = true) { return MeshFactory.Box(t, n, p, s, m, col); }

        /// <summary>A bed in every room of the floors that have rooms.</summary>
        static void Beds(Big b, int fromFloor, float roomW, Material sheet)
        {
            float x0 = -b.w * 0.5f + 0.3f, x1 = b.w * 0.5f - 5f;
            int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / roomW));
            float rw = (x1 - x0) / n;
            for (int f = fromFloor; f < b.floors; f++)
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < n; i++)
                    {
                        float mid = x0 + (i + 0.5f) * rw, zb = s * (b.d * 0.5f - 2.2f);
                        Prop(b.root, "Bed", new Vector3(mid - rw * 0.2f, b.y[f] + 0.3f, zb), new Vector3(1.6f, 0.5f, 2.2f), sheet);
                        Prop(b.root, "Pillow", new Vector3(mid - rw * 0.2f, b.y[f] + 0.6f, zb + s * 0.8f), new Vector3(1.2f, 0.15f, 0.4f), MaterialLibrary.Cloth(Color.white), false);
                        Prop(b.root, "Table", new Vector3(mid + rw * 0.25f, b.y[f] + 0.4f, zb), new Vector3(0.8f, 0.8f, 0.8f), MaterialLibrary.Wood);
                    }
        }

        static void Sign(Transform t, string text, Color c, Vector3 pos, float w)
        {
            MeshFactory.NeonSign(t, "Sign_" + text, text, c, pos, w, w * 0.16f, 0f);   // 0 = readable from the south (the street side)
        }

        // ------------------------------------------------------------------ the landmarks

        void BuildHospital()
        {
            Big b = Shell("Hospital", HospitalRect, 4, 5f, MaterialLibrary.Facade("suburban"), new Color(1f, 0.2f, 0.25f), 1, 9f, 6f);
            Transform t = b.root;
            Sign(t, "L.A. GENEL HASTANESİ", new Color(1f, 0.25f, 0.3f), new Vector3(0f, b.y[b.floors - 1] + 5.4f, -b.d * 0.5f - 0.6f), 30f);
            MeshFactory.Box(t, "CrossV", new Vector3(-b.w * 0.5f + 8f, b.y[b.floors - 1] + 7f, -b.d * 0.5f - 0.6f), new Vector3(1.4f, 4.4f, 0.3f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f), "cross"));
            MeshFactory.Box(t, "CrossH", new Vector3(-b.w * 0.5f + 8f, b.y[b.floors - 1] + 7f, -b.d * 0.5f - 0.6f), new Vector3(4.4f, 1.4f, 0.3f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f), "cross"));
            // lobby: reception, waiting chairs; wards upstairs
            Prop(t, "Reception", new Vector3(0f, 0.75f, -b.d * 0.5f + 12f), new Vector3(10f, 1.1f, 1.4f), MaterialLibrary.Cloth(new Color(0.9f, 0.92f, 0.95f)));
            for (int r = 0; r < 3; r++) for (int i = 0; i < 8; i++)
                Prop(t, "Chair", new Vector3(-28f + i * 2.2f, 0.45f, -b.d * 0.5f + 8f + r * 3f), new Vector3(1.2f, 0.9f, 1.2f), MaterialLibrary.Cloth(new Color(0.3f, 0.55f, 0.9f)));
            Beds(b, 1, 9f, MaterialLibrary.Cloth(new Color(0.85f, 0.92f, 1f)));
            MeshFactory.Box(t, "Helipad", new Vector3(0f, b.y[b.floors - 1] + 5.45f, 0f), new Vector3(18f, 0.1f, 18f), MaterialLibrary.PaintWhite);
            Vector3 desk = b.c + new Vector3(0f, b.y[0], -b.d * 0.5f + 10.6f);
            Interactions.Add(desk, () => "[E] Tedavi ol  ·  $150", () =>
            {
                GameManager g = GameManager.I;
                if (!g.SpendMoney(150f)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; }
                g.HealPlayer(100);
                g.Notify("Doktor seni iyileştirdi.", UITheme.Good);
            }, 0f, 3f);
            Register(ShopKind.Hospital, "L.A. Genel Hastanesi", b.c + new Vector3(0f, 0.2f, -b.d * 0.5f - 3f), b.c);
            // ambulance bay
            for (int i = 0; i < 2; i++) VehicleFactory.Spawn("sedan", b.c + new Vector3(30f + i * 6f, 0.5f, -b.d * 0.5f - 10f), 0f, true, false);
        }

        void BuildPoliceHQ()
        {
            Big b = Shell("PoliceHQ", PoliceRect, 3, 5f, MaterialLibrary.Facade("glass"), new Color(0.3f, 0.5f, 1f), 1, 8f, 6f);
            Transform t = b.root;
            Sign(t, "L.A. EMNİYET MÜDÜRLÜĞÜ", new Color(0.3f, 0.55f, 1f), new Vector3(0f, b.y[b.floors - 1] + 5.4f, -b.d * 0.5f - 0.6f), 30f);
            Prop(t, "FrontDesk", new Vector3(0f, 0.75f, -b.d * 0.5f + 12f), new Vector3(12f, 1.2f, 1.4f), MaterialLibrary.Wood);
            // holding cells along the back of the lobby: bars you can see through
            for (int c = 0; c < 5; c++)
            {
                float cx = -30f + c * 8f, cz = b.d * 0.5f - 5f;
                Prop(t, "CellWall", new Vector3(cx - 4f, 2.9f, cz), new Vector3(0.3f, 5.4f, 9f), MaterialLibrary.Concrete);
                for (int k = 0; k < 14; k++) Prop(t, "Bar", new Vector3(cx - 3.5f + k * 0.5f, 2.9f, cz - 4.4f), new Vector3(0.08f, 5.4f, 0.08f), MaterialLibrary.Metal);
                Prop(t, "Bunk", new Vector3(cx, 0.5f, cz + 2.8f), new Vector3(3f, 0.5f, 1.2f), MaterialLibrary.Metal);
            }
            // offices upstairs: desks with screens
            for (int f = 1; f < b.floors; f++)
                for (int i = 0; i < 6; i++)
                {
                    Prop(t, "Desk", new Vector3(-36f + i * 12f, b.y[f] + 0.4f, -b.d * 0.5f + 4f), new Vector3(2.4f, 0.8f, 1.2f), MaterialLibrary.Wood);
                    Prop(t, "Screen", new Vector3(-36f + i * 12f, b.y[f] + 1.1f, -b.d * 0.5f + 4.2f), new Vector3(1f, 0.6f, 0.08f), MaterialLibrary.Neon(new Color(0.3f, 0.6f, 1f), "screen"), false);
                }
            Vector3 desk = b.c + new Vector3(0f, b.y[0], -b.d * 0.5f + 10.4f);
            Interactions.Add(desk, () => GameManager.I.Wanted > 0 ? "[E] Teslim ol" : "[E] Polis kaydını sor", () =>
            {
                GameManager g = GameManager.I;
                if (g.Wanted > 0 && Justice.I != null) { Justice.I.BeginArrest(Justice.I.ShouldJail(g.Wanted)); return; }
                g.Notify("Memur: \"Kaydına göre profilin " + Justice.ProfileName + ". Temiz kal.\"", UITheme.Cyan);
            }, 0f, 3f);
            Register(ShopKind.Police, "L.A. Emniyet Müdürlüğü", b.c + new Vector3(0f, 0.2f, -b.d * 0.5f - 3f), b.c);
            for (int i = 0; i < 4; i++) VehicleFactory.Spawn("police", b.c + new Vector3(-30f + i * 7f, 0.5f, -b.d * 0.5f - 11f), 0f, true, false);
        }

        void BuildBankHQ()
        {
            Big b = Shell("BankHQ", BankRect, 3, 5f, MaterialLibrary.Facade("deco"), new Color(0.2f, 1f, 0.7f), 1, 10f, 7f);
            Transform t = b.root;
            Sign(t, "L.A. MERKEZ BANKASI", new Color(0.25f, 1f, 0.75f), new Vector3(0f, b.y[b.floors - 1] + 5.4f, -b.d * 0.5f - 0.6f), 26f);
            for (int i = 0; i < 6; i++)
            {
                Prop(t, "Counter", new Vector3(-15f + i * 6f, 0.7f, 2f), new Vector3(4.6f, 1.2f, 1.2f), MaterialLibrary.Wood);
                Prop(t, "CounterGlass", new Vector3(-15f + i * 6f, 1.9f, 2f), new Vector3(4.6f, 1.2f, 0.05f), MaterialLibrary.Glass("bankglass", new Color(0.7f, 0.9f, 1f, 0.3f)), false);
            }
            // the vault: a thick room at the back with a big round door
            float vz = b.d * 0.5f - 7f;
            Prop(t, "VaultL", new Vector3(-9f, 3.5f, vz), new Vector3(0.8f, 7f, 12f), MaterialLibrary.Metal);
            Prop(t, "VaultR", new Vector3(9f, 3.5f, vz), new Vector3(0.8f, 7f, 12f), MaterialLibrary.Metal);
            Prop(t, "VaultFrontL", new Vector3(-6f, 3.5f, vz - 6f), new Vector3(6f, 7f, 0.8f), MaterialLibrary.Metal);
            Prop(t, "VaultFrontR", new Vector3(6f, 3.5f, vz - 6f), new Vector3(6f, 7f, 0.8f), MaterialLibrary.Metal);
            GameObject door = MeshFactory.Cylinder(t, "VaultDoor", new Vector3(-2.6f, 2.2f, vz - 6.6f), 2f, 0.5f, MaterialLibrary.Metal, 24);
            door.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 10; i++) Prop(t, "GoldBar", new Vector3(-5f + i, 0.6f, vz + 3f), new Vector3(0.8f, 0.4f, 1.6f), MaterialLibrary.Neon(new Color(1f, 0.8f, 0.2f), "gold"), false);
            Vector3 counter = b.c + new Vector3(0f, b.y[0], 0.4f);
            Interactions.Add(counter, () => "[E] Nakitini hesaba yatır", () =>
            {
                GameManager g = GameManager.I;
                float cash = g.Money;
                if (cash < 1f || g.Economy == null) { g.Notify("Yatıracak nakdin yok.", UITheme.Muted); return; }
                if (g.Economy.Deposit(cash)) g.Notify(UIFactory.Money(cash) + " hesabına yatırıldı.", UITheme.Good);
            }, 0f, 3.2f);
            float robbedUntil = -1f;
            Vector3 vault = b.c + new Vector3(0f, b.y[0], vz - 1f);
            Interactions.Add(vault, () => Time.time < robbedUntil ? "Kasa boş." : "[E] basılı tut: kasayı soy", () =>
            {
                if (Time.time < robbedUntil) return;
                robbedUntil = Time.time + 900f;
                GameManager g = GameManager.I;
                int loot = UnityEngine.Random.Range(18000, 42000);
                if (Justice.I != null) Justice.I.Witnessed();
                g.AddMoney(loot);
                g.Notify("MERKEZ BANKASI SOYGUNU: +" + UIFactory.Money(loot) + "  ·  Kaç!", UITheme.Good);
                g.SetWanted(Mathf.Max(g.Wanted, 4));
            }, 7f, 3f);
            Register(ShopKind.Bank, "L.A. Merkez Bankası", b.c + new Vector3(0f, 0.2f, -b.d * 0.5f - 3f), b.c);
        }

        void BuildHotel(string name, Vector4 rect, int floors, Color accent)
        {
            Big b = Shell(name.Replace(" ", ""), rect, floors, 4f, MaterialLibrary.Facade(floors > 8 ? "glass" : "deco"), accent, 1, 7f, 6f);
            Transform t = b.root;
            Sign(t, name.ToUpperInvariant(), accent, new Vector3(0f, b.y[b.floors - 1] + 4.4f, -b.d * 0.5f - 0.6f), Mathf.Min(b.w * 0.8f, 32f));
            Prop(t, "Reception", new Vector3(-b.w * 0.25f, 0.7f, -b.d * 0.5f + 9f), new Vector3(8f, 1.1f, 1.4f), MaterialLibrary.Wood);
            for (int i = 0; i < 4; i++) Prop(t, "Sofa", new Vector3(b.w * 0.1f + i * 4f, 0.45f, -b.d * 0.5f + 6f), new Vector3(3f, 0.9f, 1.2f), MaterialLibrary.Cloth(accent * 0.6f));
            MeshFactory.Palm(t, new Vector3(-b.w * 0.45f + 3f, 0.2f, -b.d * 0.5f + 3f), 0.7f, 33);
            Beds(b, 1, 7f, MaterialLibrary.Cloth(new Color(0.96f, 0.94f, 0.9f)));
            Vector3 desk = b.c + new Vector3(-b.w * 0.25f, b.y[0], -b.d * 0.5f + 7.6f);
            Interactions.Add(desk, () => "[E] Oda tut ve dinlen  ·  $250", () =>
            {
                GameManager g = GameManager.I;
                if (!g.SpendMoney(250f)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; }
                g.HealPlayer(100);
                g.HealPlayer(100, true);
                if (g.DayNight != null) g.DayNight.TimeOfDay = (g.DayNight.TimeOfDay + 8f) % 24f;
                g.Notify("İyi uyudun. 8 saat geçti, canın ve zırhın doldu.", UITheme.Good);
            }, 0f, 3f);
            Register(ShopKind.Hotel, name, b.c + new Vector3(0f, 0.2f, -b.d * 0.5f - 3f), b.c);
        }

        void BuildAirport()
        {
            Transform root = new GameObject("Block_Big_Airport").transform;
            root.SetParent(StaticRoot, false);
            // runway, taxiway and apron
            MeshFactory.Box(root, "Runway", new Vector3(0f, 0.05f, 2040f), new Vector3(1440f, 0.1f, 52f), MaterialLibrary.AsphaltPlain);
            for (float x = -680f; x < 680f; x += 40f) MeshFactory.Box(root, "RunwayDash", new Vector3(x, 0.11f, 2040f), new Vector3(22f, 0.02f, 1.2f), MaterialLibrary.PaintWhite, false, false);
            for (int i = 0; i < 8; i++)
            {
                MeshFactory.Box(root, "Threshold", new Vector3(-700f, 0.11f, 2022f + i * 4.6f), new Vector3(12f, 0.02f, 2f), MaterialLibrary.PaintWhite, false, false);
                MeshFactory.Box(root, "Threshold", new Vector3(700f, 0.11f, 2022f + i * 4.6f), new Vector3(12f, 0.02f, 2f), MaterialLibrary.PaintWhite, false, false);
            }
            MeshFactory.Box(root, "Taxiway", new Vector3(0f, 0.045f, 1990f), new Vector3(1300f, 0.09f, 22f), MaterialLibrary.AsphaltPlain);
            MeshFactory.Box(root, "Apron", new Vector3(-150f, 0.04f, 1945f), new Vector3(420f, 0.08f, 70f), MaterialLibrary.Concrete);
            // the fence between the coast road and the airfield, with a gate in front of the terminal
            MeshFactory.Box(root, "FenceW", new Vector3(-480f, 1.4f, 1832f), new Vector3(560f, 2.8f, 0.2f), MaterialLibrary.Metal, true);
            MeshFactory.Box(root, "FenceE", new Vector3(300f, 1.4f, 1832f), new Vector3(840f, 2.8f, 0.2f), MaterialLibrary.Metal, true);

            // terminal: one huge hall (14 m) with a mezzanine
            Vector4 r = TerminalRect;
            Big b = Shell("Terminal", r, 2, 7f, MaterialLibrary.Facade("glass"), new Color(0.3f, 0.9f, 1f), 99, 0f, 9f);
            Transform t = b.root;
            Sign(t, "L.A. ULUSLARARASI HAVALİMANI", new Color(0.3f, 0.9f, 1f), new Vector3(0f, b.y[1] + 7.4f, -b.d * 0.5f - 0.6f), 60f);
            for (int i = 0; i < 10; i++)
            {
                Prop(t, "CheckIn", new Vector3(-100f + i * 22f, 0.7f, -4f), new Vector3(8f, 1.2f, 1.6f), MaterialLibrary.Cloth(new Color(0.2f, 0.25f, 0.3f)));
                Prop(t, "Belt", new Vector3(-100f + i * 22f, 0.45f, -1.6f), new Vector3(8f, 0.5f, 1.2f), MaterialLibrary.Rubber);
                Prop(t, "Board", new Vector3(-100f + i * 22f, 4.2f, 0.2f), new Vector3(6f, 1.6f, 0.2f), MaterialLibrary.Neon(new Color(0.2f, 0.5f, 1f), "board"), false);
            }
            for (int row = 0; row < 3; row++) for (int i = 0; i < 24; i++)
                Prop(t, "Seat", new Vector3(-100f + i * 8.5f, 0.45f, 9f + row * 3f), new Vector3(5f, 0.9f, 1f), MaterialLibrary.Cloth(new Color(0.2f, 0.6f, 0.8f)));
            // gates on the airside wall: E flies you somewhere
            string[] dest = { "Uzak Ada", "Catalina Island" };
            Vector3[] to = { FarIslandCenter + new Vector3(0f, 0.6f, -60f), IslandCenter + new Vector3(0f, 0.6f, -40f) };
            int[] price = { 400, 250 };
            for (int g = 0; g < dest.Length; g++)
            {
                int gi = g;
                Vector3 gate = b.c + new Vector3(-60f + g * 120f, b.y[0], b.d * 0.5f - 3f);
                Prop(t, "Gate" + g, gate - b.c + new Vector3(0f, 0.6f, 0.6f), new Vector3(3f, 1.2f, 0.8f), MaterialLibrary.Metal);
                Sign(t, "KAPI " + (g + 1) + " · " + dest[g].ToUpperInvariant(), new Color(1f, 0.8f, 0.2f), gate - b.c + new Vector3(0f, 4f, 2.2f), 12f);
                Interactions.Add(gate, () => "[E] Uçuş: " + dest[gi] + "  ·  $" + price[gi], () =>
                {
                    GameManager gm = GameManager.I;
                    if (gm.Wanted > 0) { gm.Notify("Aranırken uçağa binemezsin!", UITheme.Bad); return; }
                    if (!gm.SpendMoney(price[gi])) { gm.Notify("Bilet için paran yetmiyor.", UITheme.Bad); return; }
                    Cheats.TeleportTo(to[gi]);
                    gm.Notify("İyi uçuşlar! " + dest[gi] + "'ya indin.", UITheme.Cyan);
                }, 0f, 3f);
            }
            // a return kiosk on the far island
            Vector3 kiosk = FarIslandCenter + new Vector3(8f, 0.3f, -60f);
            MeshFactory.Box(root, "IslandKiosk", kiosk + new Vector3(0f, 1f, 0f), new Vector3(3f, 2f, 1.5f), MaterialLibrary.Neon(new Color(0.3f, 0.9f, 1f), "kiosk"), true);
            Interactions.Add(kiosk, () => "[E] LAX Havalimanı'na uç  ·  $400", () =>
            {
                GameManager gm = GameManager.I;
                if (!gm.SpendMoney(400f)) { gm.Notify("Bilet için paran yetmiyor.", UITheme.Bad); return; }
                Cheats.TeleportTo(b.c + new Vector3(0f, 0.6f, 6f));
                gm.Notify("LAX Havalimanı'na indin.", UITheme.Cyan);
            }, 0f, 3f);

            // control tower and parked airliners
            MeshFactory.Cylinder(root, "Tower", new Vector3(150f, 22f, 1890f), 4.5f, 44f, MaterialLibrary.Concrete, 16, true);
            MeshFactory.Cylinder(root, "TowerCab", new Vector3(150f, 47f, 1890f), 8f, 6f, MaterialLibrary.DarkGlass, 16);
            for (int i = 0; i < 3; i++) Airliner(root, new Vector3(-280f + i * 110f, 0f, 1950f), 180f);
            Airliner(root, new Vector3(380f, 0f, 2040f), 90f);
            Register(ShopKind.Airport, "Los Angeles Uluslararası Havalimanı (LAX)", b.c + new Vector3(0f, 0.2f, -b.d * 0.5f - 3f), b.c);
        }

        static void Airliner(Transform root, Vector3 p, float yaw)
        {
            GameObject a = new GameObject("Airliner");
            a.transform.SetParent(root, false);
            a.transform.localPosition = p;
            a.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = a.transform;
            Material body = MaterialLibrary.CarPaint(new Color(0.95f, 0.96f, 0.98f));
            GameObject f = MeshFactory.Cylinder(t, "Fuselage", new Vector3(0f, 4.2f, 0f), 2.6f, 44f, body, 16);
            f.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            BoxCollider bc = f.AddComponent<BoxCollider>(); bc.size = new Vector3(4.4f, 44f, 4.4f);
            MeshFactory.Box(t, "Wing", new Vector3(0f, 3.4f, 2f), new Vector3(38f, 0.5f, 6f), body, true);
            MeshFactory.Box(t, "Tail", new Vector3(0f, 9f, -19f), new Vector3(0.5f, 8f, 5f), MaterialLibrary.CarPaint(new Color(0.1f, 0.6f, 0.9f)), true);
            MeshFactory.Box(t, "Stab", new Vector3(0f, 5f, -20f), new Vector3(14f, 0.4f, 3.4f), body, true);
            MeshFactory.Box(t, "Stripe", new Vector3(0f, 4.3f, 0f), new Vector3(5.25f, 0.6f, 40f), MaterialLibrary.CarPaint(new Color(1f, 0.3f, 0.6f)), false);
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject e = MeshFactory.Cylinder(t, "Engine", new Vector3(s * 8f, 2.2f, 3.5f), 1.3f, 4.6f, MaterialLibrary.Metal, 12);
                e.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MeshFactory.Box(t, "Gear", new Vector3(s * 3f, 0.9f, 2f), new Vector3(0.6f, 1.8f, 0.6f), MaterialLibrary.Rubber, true);
            }
            MeshFactory.Box(t, "NoseGear", new Vector3(0f, 0.9f, 17f), new Vector3(0.5f, 1.8f, 0.5f), MaterialLibrary.Rubber, true);
        }
    }
}

namespace ViceCity
{
    public partial class CityGenerator
    {
        List<ShopInstance> mapPlaces; int mapPlacesN = -1;
        /// <summary>The shops plus the big walk-in landmarks of Kuzey Vice: everything the map legend lists.</summary>
        public List<ShopInstance> MapPlaces
        {
            get
            {
                int n = Shops.Count + BigPlaces.Count;
                if (mapPlaces == null || mapPlacesN != n)
                {
                    mapPlaces = new List<ShopInstance>(Shops);
                    mapPlaces.AddRange(BigPlaces);
                    mapPlacesN = n;
                }
                return mapPlaces;
            }
        }
    }
}
