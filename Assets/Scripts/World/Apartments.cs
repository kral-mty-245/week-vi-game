using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 7.8: ten apartment houses from the inside. Street door, letter boxes, staircase from floor to floor, some with a lift, the tallest with 24 floors.
    /// The flats themselves stay closed. A floor is built when the player comes near it. Local axes: street door at z = 0, z into the house, y up.
    /// </summary>
    public class ApartmentHouse : MonoBehaviour
    {
        public class Look
        {
            public string name; public int floors, kind; public float X, D, hall = 5f, gap = 0.24f; public bool lift;
            public string wall, low, floor, step, door, rail; public Color lamp = new Color(1f, 0.9f, 0.74f);
        }
        // kind 0 staircase, 1 long corridor, 2 galleries round an open court, 3 round staircase
        public static readonly Look[] Looks =
        {
            new Look { name = "Eski apartman", floors = 4, X = 2.9f, D = 2.5f, wall = "cream", low = "oilgreen", floor = "terrazzo", step = "terrazzo", door = "oak", rail = "iron" },
            new Look { name = "Taş han", floors = 5, X = 4.8f, D = 2.8f, gap = 2.4f, hall = 6f, wall = "ochre", low = "marble", floor = "checker", step = "marble", door = "walnut", rail = "iron" },
            new Look { name = "Yetmişler", floors = 6, X = 4.8f, D = 2.6f, lift = true, wall = "sand", low = "mosaic", floor = "terrazzo2", step = "terrazzo2", door = "teak", rail = "steel", lamp = new Color(1f, 0.85f, 0.62f) },
            new Look { name = "Rezidans", floors = 9, kind = 1, X = 11f, D = 2.6f, hall = 7f, lift = true, wall = "grey", low = "plank", floor = "carpetgrey", step = "concrete", door = "darkwood", rail = "steel", lamp = new Color(1f, 0.95f, 0.88f) },
            new Look { name = "Gökdelen", floors = 24, kind = 1, X = 7.4f, D = 2.8f, hall = 9f, lift = true, wall = "white", low = "blackmarble", floor = "marble", step = "concrete", door = "walnut", rail = "gold", lamp = new Color(1f, 0.93f, 0.82f) },
            new Look { name = "Yuvarlak merdiven", floors = 5, kind = 3, X = 3.4f, D = 2.4f, wall = "rose", low = "cream", floor = "checker2", step = "marble", door = "oak", rail = "iron" },
            new Look { name = "Avlulu ev", floors = 3, kind = 2, X = 9f, D = 1.9f, hall = 11f, wall = "stucco", low = "terracotta", floor = "terracotta", step = "concrete", door = "turquoise", rail = "iron" },
            new Look { name = "Tuğla loft", floors = 6, X = 5f, D = 3f, gap = 1.3f, hall = 6f, lift = true, wall = "brick", low = "brick", floor = "concrete", step = "grating", door = "steeldoor", rail = "steel", lamp = new Color(1f, 0.8f, 0.55f) },
            new Look { name = "Deco apartman", floors = 8, X = 5.4f, D = 3f, gap = 1.9f, hall = 7f, lift = true, wall = "teal", low = "marble", floor = "checker", step = "blackmarble", door = "walnut", rail = "gold" },
            new Look { name = "Aile apartmanı", floors = 3, X = 3.8f, D = 2.6f, wall = "stripes", low = "plank", floor = "wood", step = "carpetred", door = "whitedoor", rail = "oakrail" },
        };

        const float H = 3f, FW = 1.45f, RUN = 2.6f, MID = 1.5f, R0 = 0.8f, R1 = 3.3f;
        Look k; float sw, z0, za, zb, liftX; int seed; GameObject[] floors; public Lift lift;
        public int Floors { get { return k.floors; } } public Look Style { get { return k; } }
        public struct Flat { public Vector3 at, n; public int floor, no; }
        public readonly List<Flat> flats = new List<Flat>();
        readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>(); readonly List<Vector3> cv = new List<Vector3>(); readonly List<int> ct = new List<int>();
        class Part { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> u = new List<Vector2>(); public readonly List<int> t = new List<int>(); }

        public static ApartmentHouse Create(Vector3 at, int look, int seed)
        {
            GameObject g = new GameObject("ApartmanIci"); g.transform.position = at; ApartmentHouse h = g.AddComponent<ApartmentHouse>(); h.k = Looks[look]; h.seed = seed; h.Plan(); h.Near(0f); return h;
        }

        void Plan()
        {
            sw = k.kind == 3 ? R1 : FW + k.gap * 0.5f; z0 = k.hall; za = z0 - k.D; zb = k.kind == 3 ? z0 + 2f * R1 + 0.4f : z0 + RUN + MID; liftX = sw + 1.45f; floors = new GameObject[k.floors];
            for (int f = 0; f < k.floors; f++)
            {
                float y = f * H; int no = 0; Action<float, float, Vector3> door = (x, z, n) => { flats.Add(new Flat { at = new Vector3(x, y, z), n = n, floor = f, no = ++no }); };
                if (f == 0 && k.kind != 2) { if (k.X > sw + 1.6f && !k.lift) door(-(sw + k.X) * 0.5f, z0, Vector3.back); continue; }
                if (k.kind == 1) { for (float x = -k.X + 1.6f; x < k.X - 1f; x += 3.4f) if (f > 0) door(x, za, Vector3.forward); for (float x = -k.X + 1.4f; x < -sw - 0.8f; x += 3.2f) door(x, z0, Vector3.back); for (float x = k.X - 1.4f; x > liftX + 1.7f; x -= 3.2f) door(x, z0, Vector3.back); }
                else if (k.kind == 2) { for (float x = sw + 1.4f; x < k.X - 0.7f; x += 2.9f) { door(-x, z0, Vector3.back); door(x, z0, Vector3.back); } }
                else { float m = za + k.D * 0.45f; door(-k.X, m, Vector3.right); door(k.X, m, Vector3.left); if (k.X > 3.6f) door(-(sw + k.X) * 0.5f - 0.1f, z0, Vector3.back); if (k.X > 4.4f) { door(-k.X * 0.55f, za, Vector3.forward); door(k.X * 0.55f, za, Vector3.forward); } }
            }
            if (k.lift) { lift = new GameObject("Asansor").AddComponent<Lift>(); lift.transform.SetParent(transform, false); lift.Build(new Vector3(liftX, 0f, z0), k.floors, H, k.rail == "gold", k.kind == 0 && k.wall == "brick"); }
        }

        /// <summary>Builds and shows the floors round this height, hides the others.</summary>
        public void Near(float y)
        {
            int at = Mathf.Clamp(Mathf.FloorToInt((y + 0.4f) / H), 0, k.floors - 1), r = k.gap > 1f || k.kind == 2 ? 3 : 2;
            for (int f = 0; f < k.floors; f++)
            {
                bool on = Mathf.Abs(f - at) <= r; if (on && floors[f] == null) floors[f] = Floor(f); if (floors[f] != null && floors[f].activeSelf != on) floors[f].SetActive(on);
                if (on) foreach (Light l in floors[f].GetComponentsInChildren<Light>(true)) l.enabled = Mathf.Abs(f - at) <= 1;
            }
        }

        // ------------------------------------------------------------------ one floor
        System.Random rnd; GameObject cur;
        GameObject Floor(int f)
        {
            float y = f * H; rnd = new System.Random(seed * 31 + f * 977); cur = new GameObject("Kat" + f); cur.transform.SetParent(transform, false); parts.Clear(); cv.Clear(); ct.Clear();
            bool top = f == k.floors - 1; float X = k.X, front = f == 0 ? 0f : za; Material wall = Mat(k.wall), low = Mat(k.low), fl = Mat(k.floor), white = Mat("ceiling"), trim = Mat(k.rail == "gold" ? "gold" : "trim");
            bool court = k.kind == 2;
            // floor and ceiling of the hall / landing
            Slab(fl, white, -X, X, front, z0, y, f > 0);
            if (top || court && !top) Slab(top ? Mat("roof") : fl, white, -X, X, court || f > 0 ? za : 0f, z0, y + H, true);
            if (f == 0 && !court && !top) Slab(fl, white, -X, X, 0f, za, y + H, true);   // the hall in front of the first landing
            // side walls
            for (int s = -1; s <= 1; s += 2) Wall(new Vector3(X * s, y, front), new Vector3(X * s, y, z0), new Vector3(-s, 0f, 0f), wall, low);
            // front: street door below, wall or railing above
            if (f == 0) { Wall(new Vector3(-X, y, 0f), new Vector3(-0.95f, y, 0f), Vector3.forward, wall, low); Wall(new Vector3(0.95f, y, 0f), new Vector3(X, y, 0f), Vector3.forward, wall, low); Quad(wall, new Vector3(-0.95f, 2.5f, 0f), new Vector3(0.95f, 2.5f, 0f), new Vector3(0.95f, H, 0f), new Vector3(-0.95f, H, 0f), Vector3.forward); StreetDoor(); }
            else if (court) Rail(new Vector3(-X, y, za), new Vector3(X, y, za), true);
            else { Wall(new Vector3(-X, y, za), new Vector3(X, y, za), Vector3.forward, wall, low); if (k.kind != 1) Window(new Vector3(0f, y + 1.65f, za), Vector3.forward, 1.3f, 1.3f); }
            // back wall beside the stairs
            Wall(new Vector3(-X, y, z0), new Vector3(-sw, y, z0), Vector3.back, wall, low);
            if (k.lift) { float a = liftX - Lift.DoorW * 0.5f, b = liftX + Lift.DoorW * 0.5f; Wall(new Vector3(sw, y, z0), new Vector3(a, y, z0), Vector3.back, wall, low); if (X > b + 0.02f) Wall(new Vector3(b, y, z0), new Vector3(X, y, z0), Vector3.back, wall, low); Box(wall, new Vector3(liftX, y + (Lift.DoorH + H) * 0.5f, z0 + 0.02f), new Vector3(Lift.DoorW, H - Lift.DoorH, 0.04f)); lift.Landing(cur.transform, f); }
            else Wall(new Vector3(sw, y, z0), new Vector3(X, y, z0), Vector3.back, wall, low);
            if (k.kind == 3) Round(f, y, top, wall, low); else Straight(f, y, top, wall, low);
            if (court && f == 0) Court();
            // skirting, lamps
            for (int s = -1; s <= 1; s += 2) Box(trim, new Vector3(s * (X - 0.015f), y + 0.06f, (front + z0) * 0.5f), new Vector3(0.03f, 0.12f, z0 - front));
            float lz = f == 0 && !court ? z0 * 0.4f : (za + z0) * 0.5f; Lamp(new Vector3(0f, y + H - 0.24f, lz), 9f); if (f == 0 && !court) Lamp(new Vector3(0f, y + H - 0.24f, z0 - 1.2f), 7f);
            if (k.kind == 1) for (float x = 3.6f; x < X; x += 3.6f) { Lamp(new Vector3(x, y + H - 0.24f, lz), 7f, x < 5f); Lamp(new Vector3(-x, y + H - 0.24f, lz), 7f, x < 5f); }
            if (k.kind == 1 && f > 0) Box(Mat("runner"), new Vector3(0f, y + 0.012f, (za + z0) * 0.5f), new Vector3(X * 2f - 0.8f, 0.02f, 1.2f));
            foreach (Flat d in flats) if (d.floor == f) Door(d);
            if (f == 0) Hall(); else Things(f, y);
            Text(cur.transform, f == 0 ? "ZEMİN" : f + ". KAT", new Vector3(-(sw + Mathf.Min(X, sw + 2f)) * 0.5f, y + 2.52f, z0 - 0.03f), 0f, 0.24f, k.rail == "gold" ? new Color(0.75f, 0.55f, 0.2f) : new Color(0.12f, 0.14f, 0.2f));
            Finish(); return cur;
        }

        // ------------------------------------------------------------------ straight stairs, two flights to a floor
        void Straight(int f, float y, bool top, Material wall, Material low)
        {
            float g = k.gap * 0.5f, z1 = z0 + RUN, ym = y + H * 0.5f; Material step = Mat(k.step), white = Mat("ceiling");
            // the well: walls to the left, right and behind, from floor to floor
            for (int s = -1; s <= 1; s += 2) { Tall(new Vector3(sw * s, y, z0), new Vector3(sw * s, y, zb), new Vector3(-s, 0f, 0f), wall, y, y + H); }
            Tall(new Vector3(-sw, y, zb), new Vector3(sw, y, zb), Vector3.back, wall, y, y + H); if (!top) Window(new Vector3(0f, ym + 1.35f, zb), Vector3.back, Mathf.Min(1.5f, sw), 1.2f);
            if (f == 0) { Quad(Mat(k.floor), new Vector3(-sw, 0f, z0), new Vector3(sw, 0f, z0), new Vector3(sw, 0f, zb), new Vector3(-sw, 0f, zb), Vector3.up, true); Box(wall, new Vector3(-g - FW * 0.5f, 1.32f, z0 + 0.03f), new Vector3(FW, 2.64f, 0.06f), true); Box(Mat("steeldoor"), new Vector3(-g - FW * 0.5f, 1f, z0 - 0.02f), new Vector3(0.9f, 2f, 0.05f)); Text(cur.transform, "BODRUM", new Vector3(-g - FW * 0.5f, 1.55f, z0 - 0.05f), 0f, 0.13f, new Color(0.9f, 0.85f, 0.7f)); }
            if (top)
            {
                Quad(white, new Vector3(-sw, y + H, z0), new Vector3(sw, y + H, z0), new Vector3(sw, y + H, zb), new Vector3(-sw, y + H, zb), Vector3.down);
                Rail(new Vector3(-g, y, z0 + 0.04f), new Vector3(sw, y, z0 + 0.04f), true); if (k.gap > 1f) Quad(Mat("sky"), new Vector3(-g, y + H - 0.02f, z0 + 0.4f), new Vector3(g, y + H - 0.02f, z0 + 0.4f), new Vector3(g, y + H - 0.02f, z1), new Vector3(-g, y + H - 0.02f, z1), Vector3.down); return;
            }
            const int N = 8; float rise = H * 0.5f / N, run = RUN / N;
            for (int i = 0; i < N; i++)
            {
                for (int s = 0; s < 2; s++)   // 0: right, away from the landing; 1: left, back to the next landing
                {
                    float x0 = s == 0 ? g : -sw, x1 = s == 0 ? sw : -g, yb = s == 0 ? y + i * rise : ym + i * rise, za0 = s == 0 ? z0 + i * run : z1 - i * run, za1 = s == 0 ? za0 + run : za0 - run, yt = yb + rise; Vector3 face = s == 0 ? Vector3.back : Vector3.forward;
                    Quad(step, new Vector3(x0, yt, za0), new Vector3(x1, yt, za0), new Vector3(x1, yt, za1), new Vector3(x0, yt, za1), Vector3.up); Quad(step, new Vector3(x0, yb, za0), new Vector3(x1, yb, za0), new Vector3(x1, yt, za0), new Vector3(x0, yt, za0), face); Box(Mat("nose"), new Vector3((x0 + x1) * 0.5f, yt + 0.003f, za0 + (s == 0 ? 0.03f : -0.03f)), new Vector3(x1 - x0, 0.012f, 0.05f));
                    float xi = s == 0 ? x0 : x1; Quad(step, new Vector3(xi, yb - 0.16f, za0), new Vector3(xi, yb - 0.16f + rise, za1), new Vector3(xi, yt, za1), new Vector3(xi, yt, za0), s == 0 ? Vector3.left : Vector3.right);
                }
            }
            for (int s = 0; s < 2; s++)
            {
                float x0 = s == 0 ? g : -sw, x1 = s == 0 ? sw : -g, a = s == 0 ? z0 : z1, b = s == 0 ? z1 : z0, y0 = s == 0 ? y : ym, y1 = y0 + H * 0.5f;
                Solid(new Vector3(x0, y0, a), new Vector3(x1, y0, a), new Vector3(x1, y1, b), new Vector3(x0, y1, b)); Quad(white, new Vector3(x0, y0 - 0.18f, a), new Vector3(x1, y0 - 0.18f, a), new Vector3(x1, y1 - 0.18f, b), new Vector3(x0, y1 - 0.18f, b), Vector3.down, true);
                float xr = s == 0 ? g + 0.05f : -g - 0.05f; Rail(new Vector3(xr, y0 + 0.08f, a), new Vector3(xr, y1 + 0.08f, b), true); Bar(Mat(k.rail == "iron" ? "oak" : k.rail), new Vector3(s == 0 ? sw - 0.07f : -sw + 0.07f, y0 + 0.95f, a), new Vector3(s == 0 ? sw - 0.07f : -sw + 0.07f, y1 + 0.95f, b), 0.045f);
            }
            Slab(Mat(k.floor), white, -sw, sw, z1, zb, ym, true); if (k.gap > 0.6f) { Rail(new Vector3(-g, ym, z1 + 0.05f), new Vector3(g, ym, z1 + 0.05f), true); Rail(new Vector3(-g, y, z0 - 0.05f), new Vector3(g, y, z0 - 0.05f), true); }
            if (f % 2 == 0) Lamp(new Vector3(0f, ym + H * 0.5f + 1f, zb - 0.2f), 6f); if (rnd.Next(3) == 0) Plant(new Vector3(sw - 0.35f, ym, zb - 0.35f));
        }

        // ------------------------------------------------------------------ the round staircase
        void Round(int f, float y, bool top, Material wall, Material low)
        {
            float zc = z0 + R1; Vector3 c = new Vector3(0f, 0f, zc); Func<float, float, float, Vector3> P = (a, r, h) => c + new Vector3(Mathf.Sin(a) * r, h, -Mathf.Cos(a) * r); Material step = Mat(k.step), white = Mat("ceiling"), fl = Mat(k.floor);
            const int W = 32; float open = 0.72f, D2 = Mathf.PI * 2f;   // the opening towards the landing, in radians to each side
            for (int i = 0; i < W; i++)
            {
                float a0 = i * D2 / W, a1 = (i + 1) * D2 / W, m = (a0 + a1) * 0.5f; if (m > Mathf.PI) m -= D2;
                if (f == 0) Quad(fl, P(a0, 0f, 0f), P(a0, R1, 0f), P(a1, R1, 0f), P(a1, 0f, 0f), Vector3.up, true); if (top) Quad(white, P(a0, 0f, y + H), P(a0, R1, y + H), P(a1, R1, y + H), P(a1, 0f, y + H), Vector3.down);
                if (Mathf.Abs(m) < open) continue; Vector3 n = (c - P(m, R1, 0f)); n.y = 0f; Quad(wall, P(a0, R1, y + 1.1f), P(a1, R1, y + 1.1f), P(a1, R1, y + H), P(a0, R1, y + H), n, true); Quad(low, P(a0, R1, y), P(a1, R1, y), P(a1, R1, y + 1.1f), P(a0, R1, y + 1.1f), n, true);
            }
            for (int s = -1; s <= 1; s += 2) { Vector3 e = P(open * s, R1, 0f); Wall(new Vector3(sw * s, y, z0), new Vector3(e.x, y, e.z), new Vector3(-s, 0f, -0.4f), wall, low); }
            Rail(new Vector3(0f, y, zc), new Vector3(0f, y + 0.01f, zc), false);
            // landing: the sector towards the door
            const int L = 8; for (int i = 0; i < L; i++) { float a0 = Mathf.Lerp(-open, open, i / (float)L), a1 = Mathf.Lerp(-open, open, (i + 1) / (float)L); if (f > 0) { Quad(fl, P(a0, R0, y), P(a0, R1, y), P(a1, R1, y), P(a1, R0, y), Vector3.up, true); Quad(white, P(a0, R0, y - 0.18f), P(a0, R1, y - 0.18f), P(a1, R1, y - 0.18f), P(a1, R0, y - 0.18f), Vector3.down, true); Vector3 b0 = P(a0, R1, y), b1 = P(a1, R1, y); if (b0.z > z0 && b1.z > z0) { Vector3 q0 = new Vector3(b0.x, y, z0), q1 = new Vector3(b1.x, y, z0); Quad(fl, b0, b1, q1, q0, Vector3.up, true); Quad(white, b0 + Vector3.down * 0.18f, b1 + Vector3.down * 0.18f, q1 + Vector3.down * 0.18f, q0 + Vector3.down * 0.18f, Vector3.down, true); } } if (f > 0) Rail(P(a0, R0, y), P(a1, R0, y), true); }
            if (top) { Rail(P(open, R0, y), P(open, R1, y), true); return; }
            const int N = 18; for (int i = 0; i < N; i++)
            {
                float a0 = Mathf.Lerp(open, D2 - open, i / (float)N), a1 = Mathf.Lerp(open, D2 - open, (i + 1) / (float)N), yb = y + H * i / N, yt = y + H * (i + 1) / N; Vector3 face = P(a0 - 0.1f, 2f, 0f) - P(a0, 2f, 0f);
                Quad(step, P(a0, R0, yt), P(a0, R1, yt), P(a1, R1, yt), P(a1, R0, yt), Vector3.up); Quad(step, P(a0, R0, yb), P(a0, R1, yb), P(a0, R1, yt), P(a0, R0, yt), face); Solid(P(a0, R0, yb), P(a0, R1, yb), P(a1, R1, yt), P(a1, R0, yt));
                Quad(white, P(a0, R0, yb - 0.18f), P(a0, R1, yb - 0.18f), P(a1, R1, yt - 0.18f), P(a1, R0, yt - 0.18f), Vector3.down, true); Vector3 inn = c - P(a0, R0, 0f); inn.y = 0f; Quad(step, P(a0, R0, yb - 0.18f), P(a1, R0, yt - 0.18f), P(a1, R0, yt), P(a0, R0, yt), inn);
                Rail(P(a0, R0 + 0.04f, yb + 0.1f), P(a1, R0 + 0.04f, yt + 0.1f), true, 1); Bar(Mat("oak"), P(a0, R1 - 0.06f, yb + 0.95f), P(a1, R1 - 0.06f, yt + 0.95f), 0.045f);
            }
            for (int i = 1; i < 4; i += 2) { float a = Mathf.PI * 0.5f * (i == 1 ? 1.1f : 2.9f); Vector3 at = P(a, R1 - 0.02f, y + H * (i == 1 ? 0.12f : 0.72f) + 1.75f), n = c - at; n.y = 0f; Window(at, n.normalized, 0.8f, 1.2f); }
            Lamp(new Vector3(0f, y + H + 0.6f, zc), 6f);
        }

        // ------------------------------------------------------------------ the open court
        void Court()
        {
            Material wall = Mat(k.wall), low = Mat(k.low); float h = k.floors * H; float X = k.X;
            for (int s = -1; s <= 1; s += 2) { Tall(new Vector3(X * s, 0f, 0f), new Vector3(X * s, 0f, za), new Vector3(-s, 0f, 0f), wall, H, h + 0.6f); for (int f = 1; f < k.floors; f++) for (int i = 0; i < 3; i++) Shutters(new Vector3(X * s, f * H + 1.5f, 1.6f + i * 2.9f), new Vector3(-s, 0f, 0f)); }
            Tall(new Vector3(-X, 0f, 0f), new Vector3(X, 0f, 0f), Vector3.forward, wall, H, h + 0.6f); for (int f = 1; f < k.floors; f++) for (int i = -2; i <= 2; i++) Shutters(new Vector3(i * 3.2f, f * H + 1.5f, 0f), Vector3.forward);
            // a tiled fountain, orange trees, a clothes line
            Vector3 c = new Vector3(0f, 0f, 4.6f); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f, b = a + Mathf.PI / 4f; Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.3f, q = c + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * 1.3f, m = (p + q) * 0.5f - c; Oriented(Mat("mosaicblue"), (p + q) * 0.5f + Vector3.up * 0.25f, (q - p) * 0.52f, Vector3.up * 0.25f, m.normalized * 0.12f, true); }
            Quad(Mat("water"), c + new Vector3(-1f, 0.4f, -1f), c + new Vector3(1f, 0.4f, -1f), c + new Vector3(1f, 0.4f, 1f), c + new Vector3(-1f, 0.4f, 1f), Vector3.up); Box(Mat("marble"), c + Vector3.up * 0.55f, new Vector3(0.3f, 1.1f, 0.3f), true); Box(Mat("marble"), c + Vector3.up * 1.12f, new Vector3(0.9f, 0.08f, 0.9f));
            foreach (float x in new[] { -6.6f, 6.6f }) { Box(Mat("terracotta"), new Vector3(x, 0.3f, 4.6f), new Vector3(1f, 0.6f, 1f), true); Box(Mat("oak"), new Vector3(x, 1.4f, 4.6f), new Vector3(0.16f, 1.8f, 0.16f)); for (int i = 0; i < 7; i++) { Vector3 o = new Vector3(Mathf.Sin(i * 2.4f), 0.4f * Mathf.Cos(i * 1.7f), Mathf.Cos(i * 2.4f)) * 0.55f; Ball(Mat("leaf"), new Vector3(x, 2.7f, 4.6f) + o, 0.62f); Ball(Mat("orange"), new Vector3(x, 2.6f, 4.6f) + o * 1.75f, 0.09f); } }
            Bar(Mat("trim"), new Vector3(-X, 4.9f, 2.4f), new Vector3(X, 4.9f, 2.4f), 0.01f); string[] cl = { "runner", "oilgreen", "whitedoor", "turquoise", "ochre", "carpetred" }; for (int i = 0; i < 9; i++) Box(Mat(cl[rnd.Next(cl.Length)]), new Vector3(-6f + i * 1.4f, 4.45f, 2.4f), new Vector3(0.7f, 0.85f, 0.015f));
        }
        void Shutters(Vector3 at, Vector3 n) { Window(at, n, 0.95f, 1.25f); Vector3 r = Vector3.Cross(Vector3.up, n); for (int s = -1; s <= 1; s += 2) Oriented(Mat("turquoise"), at + r * s * 0.78f + n * 0.04f, r * 0.25f, Vector3.up * 0.66f, n * 0.025f); }

        // ------------------------------------------------------------------ what stands about
        void StreetDoor()
        {
            Material fr = Mat(k.rail == "gold" ? "gold" : "darkwood"); for (int s = -1; s <= 1; s += 2) Box(fr, new Vector3(s * 0.9f, 1.25f, 0.02f), new Vector3(0.12f, 2.5f, 0.14f)); Box(fr, new Vector3(0f, 2.45f, 0.02f), new Vector3(1.9f, 0.12f, 0.14f)); Box(fr, new Vector3(0f, 1.2f, 0.02f), new Vector3(0.08f, 2.4f, 0.1f)); Box(Mat("daylight"), new Vector3(0f, 1.2f, -0.02f), new Vector3(1.8f, 2.4f, 0.03f), true);
            for (int s = -1; s <= 1; s += 2) { Box(fr, new Vector3(s * 0.45f, 0.35f, 0.02f), new Vector3(0.8f, 0.5f, 0.07f)); Box(Mat("brass"), new Vector3(s * 0.14f, 1.15f, 0.1f), new Vector3(0.04f, 0.45f, 0.05f)); } Box(Mat("doormat"), new Vector3(0f, 0.015f, 0.9f), new Vector3(1.7f, 0.03f, 1f)); Text(cur.transform, "ÇIKIŞ", new Vector3(0f, 2.72f, 0.05f), 180f, 0.24f, new Color(0.1f, 0.6f, 0.25f));
        }
        void Hall()
        {
            float X = k.X; Material box = Mat(k.rail == "gold" ? "brass" : "steel"); int cols = Mathf.Min(6, 2 + k.floors), rows = k.floors > 6 ? 5 : 3; float zz = k.kind == 2 ? za + 0.5f : 1.5f;
            for (int r = 0; r < rows; r++) for (int i = 0; i < cols; i++) { Vector3 c = new Vector3(-X + 0.1f, 0.95f + r * 0.27f, zz + i * 0.34f); if (k.kind == 2) c = new Vector3(-sw - 0.35f - i * 0.34f, 0.95f + r * 0.27f, z0 - 0.1f); Vector3 s = k.kind == 2 ? new Vector3(0.31f, 0.24f, 0.18f) : new Vector3(0.18f, 0.24f, 0.31f); if (k.kind == 2 && c.x < -sw - 1f) continue; Box(box, c, s); Box(Mat("nose"), c + (k.kind == 2 ? new Vector3(0f, 0.05f, -0.092f) : new Vector3(0.092f, 0.05f, 0f)), k.kind == 2 ? new Vector3(0.2f, 0.025f, 0.004f) : new Vector3(0.004f, 0.025f, 0.2f)); }
            // notice board
            Oriented(Mat("cork"), new Vector3(X - 0.03f, 1.6f, 2.2f), Vector3.forward * 0.6f, Vector3.up * 0.42f, Vector3.right * 0.02f); string[] pap = { "whitedoor", "ochre", "rose", "cream" }; for (int i = 0; i < 5; i++) Oriented(Mat(pap[i % 4]), new Vector3(X - 0.06f, 1.45f + (i % 2) * 0.36f, 1.78f + i * 0.2f), Quaternion.Euler(i * 7f - 14f, 0f, 0f) * Vector3.forward * 0.09f, Quaternion.Euler(i * 7f - 14f, 0f, 0f) * Vector3.up * 0.12f, Vector3.right * 0.004f);
            Text(cur.transform, "DUYURU", new Vector3(X - 0.06f, 2.14f, 2.2f), 90f, 0.24f, new Color(0.15f, 0.15f, 0.18f));
            if (k.kind == 1)
            {
                // reception desk, sofas, a rug
                Box(Mat(k.low), new Vector3(-X + 2.4f, 0.55f, 3.4f), new Vector3(0.7f, 1.1f, 2.6f), true); Box(Mat("marble"), new Vector3(-X + 2.4f, 1.13f, 3.4f), new Vector3(0.9f, 0.06f, 2.8f)); Box(Mat("nose"), new Vector3(-X + 2.3f, 1.35f, 3.1f), new Vector3(0.05f, 0.36f, 0.55f));
                Box(Mat("runner"), new Vector3(X - 2.6f, 0.012f, 3.4f), new Vector3(3.6f, 0.02f, 2.8f)); for (int s = -1; s <= 1; s += 2) { Vector3 c = new Vector3(X - 2.6f, 0f, 3.4f + s * 1.35f); Box(Mat("sofa"), c + Vector3.up * 0.25f, new Vector3(2.2f, 0.4f, 0.85f), true); Box(Mat("sofa"), c + new Vector3(0f, 0.62f, s * 0.35f), new Vector3(2.2f, 0.55f, 0.18f)); for (int q = -1; q <= 1; q += 2) Box(Mat("sofa"), c + new Vector3(q * 1.05f, 0.45f, 0f), new Vector3(0.14f, 0.35f, 0.85f)); } Box(Mat("darkwood"), new Vector3(X - 2.6f, 0.36f, 3.4f), new Vector3(1.1f, 0.06f, 0.6f)); Box(Mat("darkwood"), new Vector3(X - 2.6f, 0.17f, 3.4f), new Vector3(0.2f, 0.34f, 0.2f));
                Plant(new Vector3(-X + 0.6f, 0f, 0.7f)); Plant(new Vector3(X - 0.6f, 0f, 0.7f)); Text(cur.transform, k.name.ToUpper(new System.Globalization.CultureInfo("tr-TR")), new Vector3(-X + 0.05f, 2.35f, 3.4f), 270f, 0.42f, new Color(0.75f, 0.55f, 0.2f));
            }
            else { Plant(new Vector3(X - 0.5f, 0f, 0.6f)); if (k.kind != 2) { if (rnd.Next(2) == 0) Bike(new Vector3(X - 0.4f, 0f, 3.6f)); else Pram(new Vector3(X - 0.6f, 0f, 3.6f)); Radiator(new Vector3(-X + 0.08f, 0.45f, z0 - 1.1f)); } }
            if (k.name == "Taş han" || k.kind == 3) for (int s = -1; s <= 1; s += 2) { Box(Mat("marble"), new Vector3(s * (sw + 0.12f), 1.5f, z0 - 0.12f), new Vector3(0.3f, 3f, 0.3f), true); Box(Mat("gold"), new Vector3(s * (sw + 0.12f), 2.75f, z0 - 0.12f), new Vector3(0.38f, 0.12f, 0.38f)); }
        }
        void Things(int f, float y)
        {
            int n = 0; foreach (Flat d in flats)
            {
                if (d.floor != f) continue; n++; Vector3 r = Vector3.Cross(Vector3.up, d.n), p = d.at + d.n * 0.32f; int q = rnd.Next(9);
                if (q < 3) { string[] sc = { "nose", "carpetred", "turquoise", "oak" }; for (int i = 0; i < 2 + rnd.Next(3); i++) for (int e = 0; e < 2; e++) Oriented(Mat(sc[(i + n) % 4]), p + r * (0.72f + i * 0.28f + e * 0.11f) + Vector3.up * 0.045f - d.n * 0.12f, r * 0.045f, Vector3.up * 0.045f, d.n * 0.13f); }
                else if (q == 3) Plant(p + r * 0.85f); else if (q == 4 && k.kind == 0) Box(Mat("nose"), p + r * 0.85f + Vector3.up * 0.2f, new Vector3(0.34f, 0.4f, 0.34f)); else if (q == 5) { Oriented(Mat("steel"), p + r * 0.8f + Vector3.up * 0.3f, r * 0.13f, Vector3.up * 0.3f, d.n * 0.13f); Oriented(Mat("carpetred"), p + r * 0.8f + Vector3.up * 0.55f, r * 0.03f, Vector3.up * 0.35f, d.n * 0.03f); }
            }
            if (k.kind != 2 && f % 2 == 1) { Vector3 e = new Vector3(-sw - 0.18f, y + 0.95f, z0 - 0.1f); Box(Mat("red"), e, new Vector3(0.16f, 0.45f, 0.16f)); Box(Mat("nose"), e + Vector3.up * 0.27f, new Vector3(0.08f, 0.1f, 0.1f)); }
            if (k.kind != 2 && k.kind != 1) for (int s = -1; s <= 1; s += 2) if (rnd.Next(2) == 0) { Vector3 p = new Vector3(s * k.X * 0.86f, y + 1.7f, za + 0.03f); if (k.X > 4.4f) continue; Box(Mat("gold"), p, new Vector3(0.62f, 0.46f, 0.03f)); Box(Mat(new[] { "turquoise", "ochre", "oilgreen", "rose" }[rnd.Next(4)]), p + Vector3.forward * 0.02f, new Vector3(0.52f, 0.36f, 0.01f)); }
        }
        void Door(Flat d)
        {
            Vector3 r = Vector3.Cross(Vector3.up, d.n), o = d.at, u = Vector3.up; Material leaf = Mat(k.door), fr = Mat(k.rail == "gold" ? "gold" : k.door == "whitedoor" || k.door == "turquoise" ? "trim" : "darkwood");
            Oriented(leaf, o + u * 1.05f + d.n * 0.02f, r * 0.47f, u * 1.05f, d.n * 0.03f); for (int s = -1; s <= 1; s += 2) Oriented(fr, o + r * s * 0.52f + u * 1.09f + d.n * 0.03f, r * 0.05f, u * 1.09f, d.n * 0.05f); Oriented(fr, o + u * 2.14f + d.n * 0.03f, r * 0.57f, u * 0.05f, d.n * 0.05f);
            if (k.door != "steeldoor") for (int i = 0; i < 4; i++) Oriented(fr, o + r * (i % 2 == 0 ? -0.21f : 0.21f) + u * (i < 2 ? 0.55f : 1.5f) + d.n * 0.052f, r * 0.15f, u * (i < 2 ? 0.33f : 0.4f), d.n * 0.006f);
            Oriented(Mat("brass"), o + r * 0.38f + u * 1.02f + d.n * 0.09f, r * 0.06f, u * 0.015f, d.n * 0.015f); Oriented(Mat("brass"), o + u * 1.62f + d.n * 0.06f, r * 0.02f, u * 0.02f, d.n * 0.01f); Oriented(Mat("bell"), o + r * 0.7f + u * 1.25f + d.n * 0.02f, r * 0.035f, u * 0.05f, d.n * 0.015f);
            Oriented(Mat(new[] { "doormat", "carpetred", "runner", "oilgreen" }[(d.no + d.floor + seed) & 3]), o + u * 0.012f + d.n * 0.45f, r * 0.42f, u * 0.012f, d.n * 0.26f); Text(cur.transform, (d.floor * 10 + d.no).ToString(), o + u * 1.86f + d.n * 0.065f, Mathf.Atan2(-d.n.x, -d.n.z) * Mathf.Rad2Deg, 0.16f, new Color(0.9f, 0.75f, 0.35f));
        }
        void Plant(Vector3 p) { Box(Mat("terracotta"), p + Vector3.up * 0.18f, new Vector3(0.36f, 0.36f, 0.36f), true); for (int i = 0; i < 9; i++) { float a = i * 2.4f; Vector3 d = new Vector3(Mathf.Sin(a) * 0.24f, 0.36f + (i % 3) * 0.11f, Mathf.Cos(a) * 0.24f); Oriented(Mat("leaf"), p + Vector3.up * 0.34f + d * 0.6f, Vector3.Cross(Vector3.up, d).normalized * 0.05f, d * 0.6f, Vector3.Cross(d, Vector3.Cross(Vector3.up, d)).normalized * 0.008f); } }
        void Bike(Vector3 p)
        {
            Material m = Mat("carpetred"), t = Mat("nose"); for (int w = -1; w <= 1; w += 2) for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, b = a + Mathf.PI / 6f; Vector3 c = p + new Vector3(0f, 0.34f, w * 0.52f); Bar(t, c + new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * 0.32f, c + new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b)) * 0.32f, 0.025f); }
            Vector3 seat = p + new Vector3(0f, 0.86f, -0.2f), head = p + new Vector3(0f, 0.9f, 0.36f), bb = p + new Vector3(0f, 0.32f, 0f); Bar(m, bb, seat, 0.02f); Bar(m, bb, head, 0.02f); Bar(m, seat, head, 0.018f); Bar(m, bb, p + new Vector3(0f, 0.34f, -0.52f), 0.015f); Bar(m, seat, p + new Vector3(0f, 0.34f, -0.52f), 0.015f); Bar(m, head, p + new Vector3(0f, 0.34f, 0.52f), 0.018f); Bar(t, head + new Vector3(-0.24f, 0.1f, 0f), head + new Vector3(0.24f, 0.1f, 0f), 0.018f); Box(t, seat + Vector3.up * 0.05f, new Vector3(0.13f, 0.05f, 0.25f));
        }
        void Pram(Vector3 p) { Box(Mat("turquoise"), p + Vector3.up * 0.68f, new Vector3(0.44f, 0.26f, 0.72f)); Box(Mat("turquoise"), p + new Vector3(0f, 0.92f, -0.2f), new Vector3(0.44f, 0.24f, 0.32f)); for (int i = 0; i < 4; i++) { Vector3 w = p + new Vector3(i % 2 == 0 ? -0.22f : 0.22f, 0.12f, i < 2 ? -0.3f : 0.3f); Ball(Mat("nose"), w, 0.12f); Bar(Mat("steel"), w, p + new Vector3(i % 2 == 0 ? -0.2f : 0.2f, 0.56f, i < 2 ? 0.2f : -0.2f), 0.012f); } Bar(Mat("steel"), p + new Vector3(-0.2f, 1.05f, 0.55f), p + new Vector3(0.2f, 1.05f, 0.55f), 0.015f); }
        void Radiator(Vector3 p) { for (int i = 0; i < 9; i++) Box(Mat("trim"), p + new Vector3(0.03f, 0f, -0.44f + i * 0.11f), new Vector3(0.1f, 0.6f, 0.08f)); }
        void Lamp(Vector3 p, float range, bool light = true)
        {
            Box(Mat("lamp"), p + Vector3.up * 0.14f, new Vector3(0.42f, 0.07f, 0.42f)); Box(Mat(k.rail == "gold" ? "gold" : "steel"), p + Vector3.up * 0.19f, new Vector3(0.48f, 0.05f, 0.48f)); if (!light) return;
            Light l = new GameObject("Isik").AddComponent<Light>(); l.transform.SetParent(cur.transform, false); l.transform.localPosition = p - Vector3.up * 0.35f; l.type = LightType.Point; l.range = range; l.intensity = range * 1.1f; l.color = k.lamp; l.shadows = LightShadows.None;
        }
        void Window(Vector3 at, Vector3 n, float w, float h)
        {
            Vector3 r = Vector3.Cross(Vector3.up, n), u = Vector3.up; Oriented(Mat("daylight"), at + n * 0.02f, r * w * 0.5f, u * h * 0.5f, n * 0.01f); Material f = Mat("trim"); for (int s = -1; s <= 1; s += 2) { Oriented(f, at + r * s * w * 0.5f + n * 0.03f, r * 0.045f, u * (h * 0.5f + 0.045f), n * 0.035f); Oriented(f, at + u * s * h * 0.5f + n * 0.03f, r * w * 0.5f, u * 0.045f, n * 0.035f); }
            Oriented(f, at + n * 0.03f, r * 0.025f, u * h * 0.5f, n * 0.025f); Oriented(f, at + n * 0.03f + u * h * 0.18f, r * w * 0.5f, u * 0.02f, n * 0.025f); Oriented(Mat("marble"), at - u * (h * 0.5f + 0.06f) + n * 0.08f, r * (w * 0.5f + 0.1f), u * 0.025f, n * 0.09f);
        }

        // ------------------------------------------------------------------ building blocks
        void Slab(Material topM, Material under, float x0, float x1, float a, float b, float y, bool both) { Quad(topM, new Vector3(x0, y, a), new Vector3(x1, y, a), new Vector3(x1, y, b), new Vector3(x0, y, b), Vector3.up, true); if (!both) return; Quad(under, new Vector3(x0, y - 0.18f, a), new Vector3(x1, y - 0.18f, a), new Vector3(x1, y - 0.18f, b), new Vector3(x0, y - 0.18f, b), Vector3.down, true); Quad(Mat("trim"), new Vector3(x0, y - 0.18f, b), new Vector3(x1, y - 0.18f, b), new Vector3(x1, y, b), new Vector3(x0, y, b), Vector3.forward); Quad(Mat("trim"), new Vector3(x0, y - 0.18f, a), new Vector3(x1, y - 0.18f, a), new Vector3(x1, y, a), new Vector3(x0, y, a), Vector3.back); }
        void Wall(Vector3 a, Vector3 b, Vector3 n, Material wall, Material low)
        {
            Vector3 u = Vector3.up; const float L = 1.15f; Quad(low, a, b, b + u * L, a + u * L, n); Quad(wall, a + u * L, b + u * L, b + u * H, a + u * H, n); Solid(a, b, b + u * H, a + u * H); if (low == wall) return; n.Normalize(); Quad(Mat(k.rail == "gold" ? "gold" : "trim"), a + u * (L - 0.03f) + n * 0.012f, b + u * (L - 0.03f) + n * 0.012f, b + u * (L + 0.03f) + n * 0.012f, a + u * (L + 0.03f) + n * 0.012f, n);
        }
        void Tall(Vector3 a, Vector3 b, Vector3 n, Material wall, float y0, float y1) { a.y = b.y = y0; Vector3 u = Vector3.up * (y1 - y0); Quad(wall, a, b, b + u, a + u, n, true); }
        /// <summary>A banister: hand rail, foot rail, bars; solid so that nobody falls into the well.</summary>
        void Rail(Vector3 a, Vector3 b, bool solid, int bars = 0)
        {
            Material m = Mat(k.rail == "oakrail" ? "trim" : k.rail), hand = Mat(k.rail == "iron" || k.rail == "oakrail" ? "oak" : k.rail); Vector3 u = Vector3.up; float len = (b - a).magnitude; if (len < 0.05f) return; Bar(hand, a + u * 0.95f, b + u * 0.95f, 0.035f); Bar(m, a + u * 0.1f, b + u * 0.1f, 0.014f);
            int n = bars > 0 ? bars : Mathf.Max(1, Mathf.RoundToInt(len / 0.16f)); for (int i = 0; i <= n; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)n); Box(m, p + u * 0.5f, new Vector3(0.022f, 0.9f, 0.022f)); if (k.rail == "gold" && i < n && i % 2 == 0) Box(m, Vector3.Lerp(a, b, (i + 0.5f) / n) + u * 0.72f, new Vector3(0.07f, 0.07f, 0.03f)); }
            if (solid) Solid(a - u * 0.15f, b - u * 0.15f, b + u * 1.25f, a + u * 1.25f);
        }
        void Bar(Material m, Vector3 a, Vector3 b, float r) { Vector3 d = (b - a) * 0.5f; if (d.sqrMagnitude < 1e-6f) return; Vector3 s = Vector3.Cross(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.right : Vector3.up).normalized; Oriented(m, (a + b) * 0.5f, s * r, Vector3.Cross(s, d).normalized * r, d); }
        void Box(Material m, Vector3 c, Vector3 s, bool solid = false) { Oriented(m, c, Vector3.right * s.x * 0.5f, Vector3.up * s.y * 0.5f, Vector3.forward * s.z * 0.5f, solid); }
        void Oriented(Material m, Vector3 c, Vector3 x, Vector3 y, Vector3 z, bool solid = false)
        {
            Quad(m, c + x - y - z, c + x + y - z, c + x + y + z, c + x - y + z, x, solid); Quad(m, c - x - y - z, c - x + y - z, c - x + y + z, c - x - y + z, -x, solid); Quad(m, c + y - x - z, c + y + x - z, c + y + x + z, c + y - x + z, y, solid);
            Quad(m, c - y - x - z, c - y + x - z, c - y + x + z, c - y - x + z, -y, solid); Quad(m, c + z - x - y, c + z + x - y, c + z + x + y, c + z - x + y, z, solid); Quad(m, c - z - x - y, c - z + x - y, c - z + x + y, c - z - x + y, -z, solid);
        }
        void Ball(Material m, Vector3 c, float r) { const int A = 7, B = 5; for (int i = 0; i < B; i++) for (int j = 0; j < A; j++) { Func<int, int, Vector3> P = (p, q) => { float t = Mathf.PI * p / B, f = Mathf.PI * 2f * q / A; return new Vector3(Mathf.Sin(t) * Mathf.Cos(f), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(f)); }; Vector3 a = P(i, j), b = P(i, j + 1), d = P(i + 1, j + 1), e = P(i + 1, j); Quad(m, c + a * r, c + b * r, c + d * r, c + e * r, a + b + d + e); } }
        void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, bool solid = false)
        {
            Part p; if (!parts.TryGetValue(m, out p)) parts[m] = p = new Part(); n.Normalize(); int i = p.v.Count; p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d); bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), n) < 0f;
            Vector3 w = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)); float s = Tile(m); for (int q = 0; q < 4; q++) { p.n.Add(n); Vector3 v = p.v[i + q]; p.u.Add((w.y >= w.x && w.y >= w.z ? new Vector2(v.x, v.z) : w.x > w.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) * s); }
            if (flip) { p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 1); p.t.Add(i); p.t.Add(i + 3); p.t.Add(i + 2); } else { p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3); }
            if (solid) Solid(a, b, c, d);
        }
        /// <summary>Something to stand on or to bump into, from both sides.</summary>
        void Solid(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int i = cv.Count; cv.Add(a); cv.Add(b); cv.Add(c); cv.Add(d); foreach (int q in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) ct.Add(i + q); }
        void Finish()
        {
            foreach (KeyValuePair<Material, Part> kv in parts)
            {
                Mesh m = new Mesh { name = "Apt_" + kv.Key.name, indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(kv.Value.v); m.SetNormals(kv.Value.n); m.SetUVs(0, kv.Value.u); m.SetTriangles(kv.Value.t, 0); m.RecalculateBounds(); m.RecalculateTangents();
                GameObject g = new GameObject(kv.Key.name); g.transform.SetParent(cur.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key; r.shadowCastingMode = GInput.Light ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided; made.Add(m);
            }
            Mesh cm = new Mesh { name = "AptCarpisma", indexFormat = cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; cm.SetVertices(cv); cm.SetTriangles(ct, 0); made.Add(cm); GameObject cg = new GameObject("Carpisma"); cg.transform.SetParent(cur.transform, false); cg.AddComponent<MeshCollider>().sharedMesh = cm; parts.Clear(); cv.Clear(); ct.Clear();
        }
        readonly List<Mesh> made = new List<Mesh>(); void OnDestroy() { foreach (Mesh m in made) if (m != null) Destroy(m); }

        public static TextMesh Text(Transform p, string s, Vector3 at, float yaw, float h, Color c)
        {
            GameObject g = new GameObject("Yazi"); g.transform.SetParent(p, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); TextMesh t = g.AddComponent<TextMesh>(); t.font = UITheme.Display; t.fontSize = 64; t.characterSize = h * 0.16f; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c; t.text = s; g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(t.font); return t;
        }

        // ------------------------------------------------------------------ materials
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>(); static readonly Dictionary<Material, float> tiles = new Dictionary<Material, float>();
        public static float Tile(Material m) { float t; return tiles.TryGetValue(m, out t) ? t : 1f; }
        static Color C(float r, float g, float b) { return new Color(r, g, b); }
        static Material Tex(string n, float metres, float smooth, Func<int, int, Color> f)
        {
            const int S = 256; Color32[] px = new Color32[S * S]; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color c = f(x, y); c.a = 1f; px[y * S + x] = c; }
            Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 }; t.SetPixels32(px); t.Apply(true, true); Material m = MaterialLibrary.Textured("Apt_" + n, t, smooth); tiles[m] = 1f / metres; return m;
        }
        static float Noise(int x, int y, float s, float o = 0f) { return Mathf.PerlinNoise(x * s + 31f + o, y * s + 17f + o); }
        static float Speck(int x, int y) { return Mathf.Repeat(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f, 1f); }
        static Material Plaster(string n, Color c) { return Tex(n, 2.2f, 0.12f, (x, y) => c * (0.95f + 0.06f * Noise(x, y, 0.06f) + 0.035f * Speck(x, y))); }
        static Material Marble(string n, Color a, Color v, float smooth) { return Tex(n, 1.6f, smooth, (x, y) => { float q = Noise(x, y, 0.02f) * 3f + Noise(x, y, 0.07f), w = Mathf.Abs(Mathf.Sin((x * 0.7f + y) * 0.0245f + q * 2.2f)); Color c = Color.Lerp(v, a, Mathf.Clamp01(w * 4.5f)); return x % 128 < 1 || y % 128 < 1 ? c * 0.75f : c; }); }
        static Material Planks(string n, Color c, bool up) { return Tex(n, 1.4f, 0.42f, (x, y) => { int a = up ? x : y, b = up ? y : x, i = a / 43; float g = Mathf.PerlinNoise(b * 0.015f + i * 9f, a * 0.22f); return a % 43 < 2 ? c * 0.4f : (b + i * 97) % 256 < 2 && !up ? c * 0.5f : c * (0.8f + 0.12f * (i * 7 % 3) + 0.22f * (g - 0.5f)); }); }
        static Material Checker(string n, Color a, Color b) { return Tex(n, 1.2f, 0.62f, (x, y) => { bool q = x / 64 % 2 == y / 64 % 2; Color c = q ? a : b; return x % 64 < 1 || y % 64 < 1 ? Color.gray * 0.8f : c * (0.94f + 0.1f * Noise(x, y, 0.05f, q ? 0f : 50f)); }); }
        static Material Terrazzo(string n, Color ground, Color[] chips) { return Tex(n, 1.1f, 0.5f, (x, y) => { int gx = x / 9, gy = y / 9; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { int ax = (gx + i + 28) % 28, ay = (gy + j + 28) % 28; float px = (gx + i) * 9 + 9f * Speck(ax, ay * 3), py = (gy + j) * 9 + 9f * Speck(ay + 7, ax * 5), r = 1.4f + 2.6f * Speck(ax * 3, ay + 11); if (Mathf.Abs(x - px) + Mathf.Abs(y - py) * 0.8f < r) return chips[(ax * 5 + ay * 3) % chips.Length]; } return ground; }); }
        static Material Mosaic(string n, Color a, Color b, Color c) { return Tex(n, 0.8f, 0.6f, (x, y) => { if (x % 16 < 2 || y % 16 < 2) return C(0.8f, 0.78f, 0.74f); float s = Speck(x / 16, y / 16); return (s < 0.4f ? a : s < 0.8f ? b : c) * (0.9f + 0.12f * Speck(x / 16 + 5, y / 16)); }); }
        static Material Carpet(string n, Color a, Color b) { return Tex(n, 0.9f, 0.03f, (x, y) => { float u = Mathf.Abs(x % 64 - 32), v = Mathf.Abs(y % 64 - 32); return (u + v < 13f || u + v > 27f && u + v < 31f ? b : a) * (0.86f + 0.2f * Speck(x, y)); }); }
        public static Material Mat(string n)
        {
            Material m; if (mats.TryGetValue(n, out m) && m != null) return m; Color w = C(0.93f, 0.92f, 0.89f);
            switch (n)
            {
                case "cream": m = Plaster(n, C(0.93f, 0.88f, 0.76f)); break; case "ochre": m = Plaster(n, C(0.87f, 0.7f, 0.42f)); break; case "sand": m = Plaster(n, C(0.88f, 0.8f, 0.66f)); break; case "grey": m = Plaster(n, C(0.78f, 0.79f, 0.8f)); break; case "white": m = Plaster(n, C(0.92f, 0.92f, 0.91f)); break;
                case "rose": m = Plaster(n, C(0.88f, 0.66f, 0.6f)); break; case "stucco": m = Plaster(n, C(0.95f, 0.82f, 0.62f)); break; case "teal": m = Plaster(n, C(0.2f, 0.45f, 0.46f)); break; case "ceiling": m = Plaster(n, w); break; case "oilgreen": m = MaterialLibrary.Textured("Apt_oil", Texture2D.whiteTexture, 0.6f); m.SetColor("_BaseColor", C(0.36f, 0.52f, 0.44f)); break;
                case "stripes": m = Tex(n, 0.9f, 0.1f, (x, y) => { int q = x % 64; Color c = q < 30 ? C(0.9f, 0.86f, 0.76f) : C(0.7f, 0.78f, 0.72f); float fx = q - 47, fy = y % 64 - 32; return q >= 30 && fx * fx + fy * fy < 22f ? C(0.72f, 0.4f, 0.4f) : q == 30 || q == 63 ? C(0.6f, 0.55f, 0.4f) : c; }); break;
                case "marble": m = Marble(n, C(0.91f, 0.9f, 0.88f), C(0.62f, 0.63f, 0.66f), 0.7f); break; case "blackmarble": m = Marble(n, C(0.075f, 0.075f, 0.085f), C(0.5f, 0.46f, 0.38f), 0.82f); break;
                case "checker": m = Checker(n, C(0.9f, 0.88f, 0.84f), C(0.1f, 0.1f, 0.11f)); break; case "checker2": m = Checker(n, C(0.92f, 0.88f, 0.8f), C(0.55f, 0.2f, 0.17f)); break; case "terracotta": m = Tex(n, 0.9f, 0.25f, (x, y) => x % 64 < 3 || y % 64 < 3 ? C(0.6f, 0.52f, 0.44f) : C(0.74f, 0.38f, 0.24f) * (0.84f + 0.28f * Speck(x / 64, y / 64) + 0.08f * Speck(x, y))); break;
                case "terrazzo": m = Terrazzo(n, C(0.72f, 0.7f, 0.65f), new[] { C(0.35f, 0.34f, 0.33f), w, C(0.55f, 0.42f, 0.32f), C(0.45f, 0.5f, 0.45f) }); break; case "terrazzo2": m = Terrazzo(n, C(0.62f, 0.5f, 0.4f), new[] { C(0.3f, 0.2f, 0.15f), C(0.9f, 0.82f, 0.7f), C(0.75f, 0.4f, 0.22f) }); break;
                case "mosaic": m = Mosaic(n, C(0.72f, 0.36f, 0.16f), C(0.85f, 0.6f, 0.28f), C(0.4f, 0.22f, 0.14f)); break; case "mosaicblue": m = Mosaic(n, C(0.12f, 0.36f, 0.66f), C(0.2f, 0.62f, 0.7f), C(0.92f, 0.9f, 0.82f)); break;
                case "brick": m = Tex(n, 1.1f, 0.1f, (x, y) => { int r = y / 16, q = (x + r % 2 * 21) % 256; return y % 16 < 2 || q % 43 < 2 ? C(0.6f, 0.57f, 0.52f) : C(0.58f, 0.26f, 0.18f) * (0.75f + 0.4f * Speck(q / 43, r) + 0.12f * Speck(x, y)); }); break;
                case "concrete": m = Tex(n, 2.4f, 0.3f, (x, y) => C(0.56f, 0.56f, 0.55f) * (0.84f + 0.24f * Noise(x, y, 0.03f) + 0.06f * Speck(x, y))); break; case "roof": m = Mat("concrete"); break;
                case "grating": m = Tex(n, 0.4f, 0.55f, (x, y) => x % 32 < 6 || y % 64 < 6 ? C(0.5f, 0.52f, 0.54f) : C(0.07f, 0.07f, 0.08f)); break;
                case "plank": m = Planks(n, C(0.5f, 0.34f, 0.2f), true); break; case "wood": m = Planks(n, C(0.56f, 0.38f, 0.22f), false); break; case "oak": m = Planks(n, C(0.52f, 0.34f, 0.18f), true); break; case "walnut": m = Planks(n, C(0.3f, 0.18f, 0.11f), true); break; case "teak": m = Planks(n, C(0.62f, 0.36f, 0.16f), true); break; case "darkwood": m = Planks(n, C(0.2f, 0.14f, 0.1f), true); break;
                case "carpetgrey": m = Carpet(n, C(0.24f, 0.26f, 0.3f), C(0.36f, 0.38f, 0.42f)); break; case "carpetred": m = Carpet(n, C(0.46f, 0.1f, 0.11f), C(0.66f, 0.45f, 0.2f)); break; case "runner": m = Carpet(n, C(0.14f, 0.2f, 0.36f), C(0.7f, 0.58f, 0.34f)); break; case "doormat": m = Carpet(n, C(0.32f, 0.22f, 0.13f), C(0.24f, 0.16f, 0.1f)); break; case "cork": m = Plaster(n, C(0.7f, 0.5f, 0.3f)); break;
                case "gold": m = MaterialLibrary.CarPaint(C(0.78f, 0.58f, 0.24f)); break; case "brass": m = MaterialLibrary.CarPaint(C(0.76f, 0.6f, 0.3f)); break; case "steel": m = MaterialLibrary.CarPaint(C(0.6f, 0.62f, 0.65f)); break; case "iron": m = MaterialLibrary.CarPaint(C(0.07f, 0.07f, 0.08f)); break; case "steeldoor": m = MaterialLibrary.CarPaint(C(0.3f, 0.34f, 0.36f)); break; case "red": m = MaterialLibrary.CarPaint(C(0.75f, 0.08f, 0.07f)); break;
                case "whitedoor": m = MaterialLibrary.Cloth(C(0.94f, 0.93f, 0.9f)); break; case "turquoise": m = MaterialLibrary.Cloth(C(0.14f, 0.5f, 0.54f)); break; case "sofa": m = MaterialLibrary.Cloth(C(0.2f, 0.24f, 0.32f)); break; case "leaf": m = MaterialLibrary.Cloth(C(0.16f, 0.4f, 0.17f)); break; case "orange": m = MaterialLibrary.Cloth(C(0.95f, 0.5f, 0.08f)); break; case "nose": m = MaterialLibrary.Cloth(C(0.1f, 0.1f, 0.11f)); break; case "oakrail": m = Planks(n, C(0.52f, 0.34f, 0.18f), false); break; case "trim": m = MaterialLibrary.Cloth(C(0.86f, 0.85f, 0.82f)); break; case "water": m = MaterialLibrary.Glass("AptSu", new Color(0.2f, 0.6f, 0.7f, 0.7f), 0.95f); break;
                case "evparke": m = Tex(n, 1.9f, 0.5f, (x, y) => { int i = y / 32; float off = Speck(i, 3) * 256f, bx = Mathf.Repeat(x + off, 256f); int j = (int)(bx / 128f); if (y % 32 < 1 || bx % 128f < 1f) return C(0.4f, 0.3f, 0.21f); float g = Mathf.PerlinNoise(x * 0.02f + i * 7f + j * 13f, y * 0.35f); return C(0.72f, 0.56f, 0.39f) * (0.86f + 0.16f * Speck(i * 3 + 1, j + 5) + 0.16f * (g - 0.5f)); }); break;
                case "evfayans": m = Tex(n, 1.2f, 0.75f, (x, y) => x % 128 < 2 || y % 64 < 2 ? C(0.72f, 0.73f, 0.73f) : C(0.92f, 0.93f, 0.93f) * (0.965f + 0.03f * Speck(x / 128, y / 64) + 0.02f * Noise(x, y, 0.03f))); break;
                case "evzemin": m = Tex(n, 1.2f, 0.55f, (x, y) => x % 128 < 2 || y % 128 < 2 ? C(0.45f, 0.45f, 0.46f) : C(0.66f, 0.66f, 0.66f) * (0.88f + 0.05f * Speck(x / 128, y / 128) + 0.16f * Noise(x, y, 0.035f))); break;
                case "evdolap": m = Plaster(n, C(0.55f, 0.62f, 0.62f)); break;
                case "evkilim": m = Tex(n, 1.3f, 0.02f, (x, y) => { float u = Mathf.Abs(x % 128 - 64), v = Mathf.Abs(y % 128 - 64); Color c = u + v < 20f ? C(0.75f, 0.32f, 0.2f) : u + v < 28f ? C(0.93f, 0.88f, 0.78f) : u + v < 50f ? C(0.2f, 0.29f, 0.38f) : u + v < 56f ? C(0.85f, 0.68f, 0.4f) : C(0.88f, 0.84f, 0.75f); return c * (0.86f + 0.2f * Speck(x, y)); }); break;
                case "daylight": m = MaterialLibrary.Neon(C(0.36f, 0.43f, 0.5f), "apt_gun"); break; case "sky": m = MaterialLibrary.Neon(C(0.4f, 0.5f, 0.6f), "apt_gok"); break; case "lamp": m = MaterialLibrary.Neon(C(0.95f, 0.86f, 0.7f), "apt_lamba"); break; case "bell": m = MaterialLibrary.Neon(C(0.9f, 0.55f, 0.2f), "apt_zil"); break;
                default: Debug.LogWarning("[Apartman] renk yok " + n); m = MaterialLibrary.Concrete; break;
            }
            mats[n] = m; return m;
        }

        // ==================================================================== the lift
        public class Lift : MonoBehaviour
        {
            public const float DoorW = 1.5f, DoorH = 2.2f; const float W = 2f, D = 1.9f, CH = 2.4f;
            Transform cabin; Transform[] cab = new Transform[2]; Transform[][] gate; TextMesh show; readonly List<TextMesh> outside = new List<TextMesh>(); int n, floor, target; float rise, open, hold, t, ride; bool moving; Vector3 o; Material steel;
            public int Now { get { return Mathf.RoundToInt(cabin.localPosition.y / rise); } } public bool Moving { get { return moving; } }
            static GameObject Bx(Transform p, string nm, Vector3 c, Vector3 s, Material m, bool solid = false) { return MeshFactory.Box(p, nm, c, s, m, solid); }
            public void Build(Vector3 at, int floors, float h, bool gold, bool freight)
            {
                o = at; n = floors; rise = h; gate = new Transform[n][]; steel = MaterialLibrary.CarPaint(gold ? C(0.7f, 0.52f, 0.24f) : freight ? C(0.36f, 0.38f, 0.36f) : C(0.62f, 0.64f, 0.67f)); Material side = Mat(gold ? "walnut" : freight ? "steeldoor" : "plank");
                cabin = new GameObject("Kabin").transform; cabin.SetParent(transform, false); cabin.localPosition = o + new Vector3(0f, 0f, 0.26f); cabin.gameObject.AddComponent<Rigidbody>().isKinematic = true;
                Bx(cabin, "Zemin", new Vector3(0f, -0.05f, D * 0.5f), new Vector3(W, 0.1f, D), Mat(gold ? "marble" : freight ? "grating" : "nose"), true); Bx(cabin, "Tavan", new Vector3(0f, CH + 0.05f, D * 0.5f), new Vector3(W, 0.1f, D), steel, true); Bx(cabin, "Arka", new Vector3(0f, CH * 0.5f, D), new Vector3(W, CH, 0.08f), side, true); if (!freight) Bx(cabin, "Ayna", new Vector3(0f, 1.5f, D - 0.05f), new Vector3(W - 0.5f, 1.3f, 0.02f), MaterialLibrary.CarPaint(C(0.78f, 0.82f, 0.86f)));
                for (int s = -1; s <= 1; s += 2) { Bx(cabin, "Yan", new Vector3(s * W * 0.5f, CH * 0.5f, D * 0.5f), new Vector3(0.08f, CH, D), side, true); Bx(cabin, "Tutamak", new Vector3(s * (W * 0.5f - 0.1f), 0.95f, D * 0.5f), new Vector3(0.04f, 0.05f, D - 0.5f), steel); Bx(cabin, "Direk", new Vector3(s * (DoorW * 0.5f + 0.12f), CH * 0.5f, 0.04f), new Vector3(0.24f, CH, 0.07f), steel, true); }
                Bx(cabin, "Ust", new Vector3(0f, (DoorH + CH) * 0.5f, 0.04f), new Vector3(DoorW, CH - DoorH, 0.07f), steel); Bx(cabin, "Isik", new Vector3(0f, CH - 0.01f, D * 0.5f), new Vector3(0.9f, 0.03f, 0.9f), Mat("lamp")); Bx(cabin, "Pano", new Vector3(W * 0.5f - 0.05f, 1.25f, 0.42f), new Vector3(0.03f, 0.75f, 0.28f), steel);
                for (int i = 0; i < 12; i++) Bx(cabin, "Tus", new Vector3(W * 0.5f - 0.07f, 0.97f + i / 2 * 0.1f, 0.36f + i % 2 * 0.12f), new Vector3(0.02f, 0.06f, 0.06f), Mat("lamp")); for (int i = 0; i < 2; i++) cab[i] = Leaf(cabin, Vector3.zero, i);
                show = Text(cabin, "Z", new Vector3(0f, DoorH + 0.1f, 0.09f), 180f, 0.18f, new Color(1f, 0.45f, 0.1f)); Light l = new GameObject("KabinIsik").AddComponent<Light>(); l.transform.SetParent(cabin, false); l.transform.localPosition = new Vector3(0f, CH - 0.5f, D * 0.5f); l.type = LightType.Point; l.range = 4f; l.intensity = 3f; l.color = new Color(1f, 0.95f, 0.85f);
            }
            Transform Leaf(Transform p, Vector3 at, int i) { Transform h = new GameObject("Kanat").transform; h.SetParent(p, false); h.localPosition = at; float s = i == 0 ? -1f : 1f; Bx(h, "Levha", new Vector3(s * DoorW * 0.25f, DoorH * 0.5f, 0f), new Vector3(DoorW * 0.5f - 0.006f, DoorH, 0.045f), steel, true); return h; }
            /// <summary>The doors on one floor; they belong to the floor and are hidden with it.</summary>
            public void Landing(Transform under, int f)
            {
                Vector3 p = o + Vector3.up * f * rise; Transform[] g = gate[f] = new Transform[2]; for (int i = 0; i < 2; i++) { g[i] = Leaf(under, p + Vector3.forward * 0.1f, i); g[i].name = "Dis"; } for (int s = -1; s <= 1; s += 2) Bx(under, "Soveler", p + new Vector3(s * (DoorW * 0.5f + 0.05f), DoorH * 0.5f, 0.04f), new Vector3(0.1f, DoorH, 0.3f), steel, true); Bx(under, "Lento", p + new Vector3(0f, DoorH + 0.05f, 0.04f), new Vector3(DoorW + 0.2f, 0.1f, 0.3f), steel); Bx(under, "Esik", p + new Vector3(0f, -0.03f, 0.13f), new Vector3(DoorW, 0.06f, 0.34f), steel, true);
                Bx(under, "Cagri", p + new Vector3(-DoorW * 0.5f - 0.24f, 1.15f, -0.02f), new Vector3(0.13f, 0.26f, 0.03f), steel); Bx(under, "CagriTus", p + new Vector3(-DoorW * 0.5f - 0.24f, 1.17f, -0.04f), new Vector3(0.05f, 0.05f, 0.02f), Mat("bell")); outside.Add(Text(under, "Z", p + new Vector3(0f, DoorH + 0.28f, -0.04f), 0f, 0.2f, new Color(1f, 0.45f, 0.1f)));
            }
            public bool InCabin(Vector3 l) { l -= cabin.localPosition; return Mathf.Abs(l.x) < W * 0.5f && l.z > 0.04f && l.z < D && l.y > -0.6f && l.y < 1.6f; }
            int At(Vector3 l) { l -= o; int f = Mathf.RoundToInt(l.y / rise); return f >= 0 && f < n && Mathf.Abs(l.x) < 1.3f && l.z < 0.35f && l.z > -1.7f && Mathf.Abs(l.y - f * rise) < 1f ? f : -1; }
            public string Prompt(Vector3 l, bool e)
            {
                if (InCabin(l)) { if (moving) return "Asansör  ·  " + Name(target); if (e) Choose(); return "[E]  Kat seç"; }
                int f = At(l); if (f < 0) return null; if (f == floor && !moving) return "Asansör burada  ·  bin"; if (moving) return "Asansör geliyor..."; if (e) Go(f); return "[E]  Asansörü çağır";
            }
            public static string Name(int f) { return f == 0 ? "Zemin kat" : f + ". kat"; }
            void Choose()
            {
                List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); List<int> to = new List<int>(); if (n <= 8) for (int i = n - 1; i >= 0; i--) to.Add(i); else for (int i = 7; i >= 0; i--) { int f = Mathf.RoundToInt((n - 1) * i / 7f); if (!to.Contains(f)) to.Add(f); }
                foreach (int f in to) { int q = f; if (q != floor) l.Add(new InteriorManager.ChoiceOption(Name(q), () => { InteriorManager.I.CloseChoice(); Go(q); }, q == 0 ? UITheme.Good : UITheme.Cyan)); } InteriorManager.I.ShowChoice("ASANSÖR", "Şu an: " + Name(floor), l);
            }
            public void Go(int f) { if (moving || f == floor || f < 0 || f >= n) return; target = f; moving = true; t = 0f; ride = Mathf.Clamp(1.5f + Mathf.Abs(f - floor) * rise / 6f, 2.5f, 12f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.6f); }
            /// <summary>Puts the cabin at a floor at once (the player came in elsewhere).</summary>
            public void Set(int f) { floor = target = f; moving = false; open = 0f; cabin.localPosition = o + new Vector3(0f, f * rise, 0.26f); }
            void Update()
            {
                PlayerController pl = GameManager.I != null ? GameManager.I.Player : null; if (pl == null) return; Vector3 l = transform.InverseTransformPoint(pl.transform.position); bool riding = InCabin(l); hold = !moving && (riding || At(l) == floor) ? 1.2f : hold - Time.deltaTime; float was = open;
                open = Mathf.MoveTowards(open, !moving && hold > 0f ? 1f : 0f, Time.deltaTime * 1.5f); if (was <= 0f && open > 0f && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.35f, 0.75f);
                for (int i = 0; i < 2; i++) { float x = (i == 0 ? -1f : 1f) * Mathf.SmoothStep(0f, 1f, open) * DoorW * 0.49f; cab[i].localPosition = new Vector3(x, 0f, 0f); for (int f = 0; f < n; f++) if (gate[f] != null && gate[f][i] != null) { Vector3 p = gate[f][i].localPosition; p.x = o.x + (f == floor ? x : 0f); gate[f][i].localPosition = p; } }
                string s = (moving ? target > floor ? "▲ " : "▼ " : "") + (Now == 0 ? "Z" : Now.ToString()); if (show.text != s) { show.text = s; foreach (TextMesh m in outside) if (m != null) m.text = s; }
                if (!moving || open > 0f) return; t = Mathf.Min(1f, t + Time.deltaTime / ride); float y = Mathf.Lerp(floor * rise, target * rise, Mathf.SmoothStep(0f, 1f, t)), dy = y - cabin.localPosition.y; cabin.localPosition += Vector3.up * dy;
                if (riding) { CharacterController cc = pl.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; Vector3 np = pl.transform.position + Vector3.up * dy; float fy = cabin.position.y + 0.02f; if (np.y < fy) np.y = fy; pl.transform.position = np; if (cc != null) cc.enabled = true; if (pl.Cam != null) pl.Cam.PortalShift(Matrix4x4.Translate(new Vector3(0f, dy, 0f))); }
                Physics.SyncTransforms(); if (t >= 1f) { floor = target; moving = false; hold = 1.5f; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.35f, 1.8f); }
            }
        }
    }

    // ==================================================================== doors of the city and what one can do inside
    public partial class CityPlus
    {
        struct HomeDoor { public Vector3 p, n; public int id, floors; }
        readonly Dictionary<long, List<HomeDoor>> homeDoors = new Dictionary<long, List<HomeDoor>>(); int doors; Vector3 LobbyAt = new Vector3(3600f, 0f, 3500f);   // each kind of house has its own place, so online players in different houses do not meet inside a wall
        ApartmentHouse lobby; int lobbyLook = -1, lobbySeed; Vector3 from; float fromYaw; int house; readonly HashSet<int> rung = new HashSet<int>(); bool eyes; float bellAt = -1f; int bellDoor; Man neighbour; int neighbourFloor = -1;
        // an auntie who expects us
        string guestOf; bool mine; int guestFlat = -1; Action guestRing; Vector3 guestSpot; float guestYaw;
        static long Cell(Vector3 p, int dx = 0, int dz = 0) { return ((long)(Mathf.FloorToInt(p.x / 6f) + dx) << 32) ^ (uint)(Mathf.FloorToInt(p.z / 6f) + dz); }
        void Doors()
        {
            homeDoors.Clear(); doors = 0;
            if (place == 0)
            {
                int shut = 0, moved = 0; foreach (CityGenerator.StreetEntry s in CityGenerator.Entries) if (s.t != null)
                {
                    // something in front of the door (a tree, a kiosk, another house): stand a little to the side or closer
                    Vector3 at = Vector3.zero, side = Vector3.Cross(Vector3.up, s.n); bool ok = false; foreach (float a in new[] { 0f, 0.8f, -0.8f, 1.5f, -1.5f }) { foreach (float o in new[] { 0f, 1f, -0.4f }) { Vector3 q = Feet(s.p + side * a + s.n * o + Vector3.up); if (Mathf.Abs(q.y - s.p.y) < 1.2f && !Physics.CheckCapsule(q + Vector3.up * 0.55f, q + Vector3.up * 1.4f, 0.36f, GroundMask, QueryTriggerInteraction.Ignore)) { at = q; ok = true; break; } } if (ok) { if (a != 0f) moved++; break; } }
                    if (ok) Door(at, s.n, Mathf.Max(1, Mathf.RoundToInt(s.h / 3.2f))); else { shut++; if (shut < 6) Debug.Log("[Apartman] onu kapali " + s.p + " " + s.n); }
                }
                Debug.Log("[Apartman] LA kapi " + doors + " yana " + moved + " kapali " + shut);
            }
            else if (place == 1) foreach (OrtakoyMap.HouseDoor d in OrtakoyMap.I.HouseDoors) Door(OrtakoyMap.Offset + d.p, d.n, d.floors);
        }
        void Door(Vector3 p, Vector3 n, int floors) { doors++; long c = Cell(p); List<HomeDoor> l; if (!homeDoors.TryGetValue(c, out l)) homeDoors[c] = l = new List<HomeDoor>(); l.Add(new HomeDoor { p = p, n = n, floors = floors, id = Mathf.Abs(Mathf.RoundToInt(p.x * 13f) * 31 + Mathf.RoundToInt(p.z * 7f)) }); }
        public void AddDoor(Vector3 p, Vector3 n, int floors) { Door(p, n, floors); }
        /// <summary>A shop is built over a house door: that door is gone.</summary>
        public void DropDoors(Vector3 at, float r) { foreach (List<HomeDoor> l in homeDoors.Values) l.RemoveAll(d => (d.p - at).sqrMagnitude < r * r); }
        public void EachDoor(Action<Vector3, Vector3, int> f) { foreach (List<HomeDoor> l in homeDoors.Values) foreach (HomeDoor d in l) f(d.p, d.n, d.floors); }
        /// <summary>The apartment door in reach, if any: prompt and entering.</summary>
        void HomeTick()
        {
            Vector3 me = Me; float best = 1.9f * 1.9f; HomeDoor b = new HomeDoor(); bool any = false; List<HomeDoor> l;
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (homeDoors.TryGetValue(Cell(me, x, z), out l)) foreach (HomeDoor d in l) { Vector3 v = d.p - me; if (Mathf.Abs(v.y) > 2.2f) continue; v.y = 0f; if (v.sqrMagnitude < best) { best = v.sqrMagnitude; b = d; any = true; } }
            if (!any) return; if (G.Hud != null) G.Hud.SetPrompt(BigHome.IsDoor(b.p) ? "[E]  Evine gir" : "[E]  Apartmana gir"); if (GInput.GetKeyDown(KeyCode.E)) EnterLobby(b.p, Mathf.Atan2(b.n.x, b.n.z) * Mathf.Rad2Deg, b.id, b.floors);
        }
        /// <summary>Which of the ten interiors a house has: by its height and the city, always the same for one door.</summary>
        static int LookFor(int id, int floors, int city)
        {
            int[] s = city == 1 ? floors <= 3 ? new[] { 0, 9, 0, 5 } : floors <= 5 ? new[] { 0, 1, 5, 2 } : new[] { 2, 1, 7, 8, 3 } : floors <= 4 ? new[] { 6, 9, 7, 6 } : floors <= 8 ? new[] { 7, 8, 5, 2, 6 } : floors <= 15 ? new[] { 3, 8, 3, 7 } : new[] { 4, 4, 3 }; uint q = (uint)id * 2654435761u; return s[(int)((q >> 16) % (uint)s.Length)];
        }
        public void EnterLobby(Vector3 back, float yaw, int id, int floors, int look = -1)
        {
            mine = guestOf == null && BigHome.IsDoor(back); if (mine) { look = BigHome.Look; BigHome.Goal = CityPlus.Place; }
            if (G.Wanted > 1 && guestOf == null) { G.Notify("Kapıcı kapıyı açmıyor: polis peşinde!", UITheme.Bad); return; }
            int k = look >= 0 ? look : LookFor(id, floors, place); LobbyAt = new Vector3(3600f + k * 60f, 0f, 3500f); if (lobby == null || lobbyLook != k || lobbySeed != id) { float t = Time.realtimeSinceStartup; if (lobby != null) Destroy(lobby.gameObject); lobbyLook = k; lobbySeed = id; lobby = ApartmentHouse.Create(LobbyAt, k, id); neighbour = null; neighbourFloor = -1; Debug.Log("[Apartman] " + lobby.Style.name + " kat " + lobby.Floors + " daire " + lobby.flats.Count + " " + ((Time.realtimeSinceStartup - t) * 1000f).ToString("0") + " ms"); }
            lobby.gameObject.SetActive(true); lobby.Near(0f); if (lobby.lift != null) lobby.lift.Set(0); house = id; from = back; fromYaw = yaw; rung.Clear(); bellAt = -1f; guestFlat = -1; InteriorManager.I.BeginExternal(back, LobbyTick); Pl.Teleport(LobbyAt + new Vector3(0f, 0.08f, 1.3f), 0f); Eyes(true); Sound(Sfx.Door);
            if (mine) { guestOf = "Evin"; guestRing = BigHome.Up; }
            if (guestOf != null) { for (int i = 0; i < lobby.flats.Count && guestFlat < 0; i++) if (lobby.flats[i].floor == (mine ? lobby.Floors - 1 : Mathf.Min(2, lobby.Floors - 1))) guestFlat = i; ApartmentHouse.Flat f = lobby.flats[guestFlat]; G.Notify(guestOf + "  ·  " + f.floor + ". kat, daire " + (f.floor * 10 + f.no), UITheme.Cyan); }
            else G.Notify(lobby.Style.name + "  ·  " + (lobby.Floors - 1) + " kat" + (lobby.lift != null ? "  ·  asansörlü" : ""), UITheme.Cyan);
        }
        /// <summary>Somebody is expected upstairs: the bell at her flat calls ring.</summary>
        public void Visit(string who, Vector3 back, float yaw, int id, int floors, Action ring) { guestOf = who; guestRing = ring; EnterLobby(back, yaw, id, floors); }
        /// <summary>Out of her flat, back on the landing in front of her door.</summary>
        public bool BackOnLanding() { if (lobby == null || guestFlat < 0) return false; if (mine) guestRing = BigHome.Up; else { guestOf = null; guestFlat = -1; } lobby.gameObject.SetActive(true); lobby.Near(guestSpot.y - LobbyAt.y); InteriorManager.I.BeginExternal(from, LobbyTick); Pl.Teleport(guestSpot, guestYaw); Eyes(true); return true; }
        public bool InHome { get { return lobby != null && lobby.gameObject.activeSelf; } }
        public void LeaveHome() { if (!InHome) return; InteriorManager.I.CloseChoice(); InteriorManager.I.EndExternal(); Eyes(false); Pl.Teleport(from + Vector3.up * 0.1f, fromYaw); lobby.gameObject.SetActive(false); guestOf = null; guestFlat = -1; Sound(Sfx.Door); }
        void Eyes(bool on) { CameraRig c = CameraRig.Instance; if (c == null) return; if (on) { eyes = c.FirstPerson; c.FirstPerson = true; c.Yaw = Pl.transform.eulerAngles.y; } else if (!eyes) { c.FirstPerson = false; if (Pl.Avatar != null) Pl.Avatar.SetFirstPerson(false); } }
        static readonly string[] Names = { "AYDIN", "YILMAZ", "DEMİR", "KAYA", "ŞAHİN", "ÇELİK", "KOÇ", "ARSLAN", "SMITH", "GARCIA", "MILLER", "JONES", "LOPEZ", "TAŞ", "ÖZ", "ACAR" };
        string Flat(int i) { return Names[(house / 7 + i * 5) % Names.Length]; }
        string LobbyTick(bool can, Vector3 w)
        {
            Vector3 p = w - LobbyAt; bool e = can && GInput.GetKeyDown(KeyCode.E); if (bellAt > 0f && Time.time > bellAt) { bellAt = -1f; Answer(bellDoor); } lobby.Near(p.y); if (p.y < -4f) { Pl.Teleport(LobbyAt + new Vector3(0f, 0.1f, 1.3f), 0f); return ""; }
            int fl = Mathf.Clamp(Mathf.FloorToInt((p.y + 0.4f) / 3f), 0, lobby.Floors - 1); Resident(fl);
            if (lobby.lift != null) { string s = lobby.lift.Prompt(p, e); if (s != null) return s; }
            if (p.y < 1f && p.z < 1.7f && Mathf.Abs(p.x) < 1.4f) { if (e) { LeaveHome(); return ""; } return "[E]  Sokağa çık"; }
            int best = -1; float bd = 1.15f; for (int i = 0; i < lobby.flats.Count; i++) { ApartmentHouse.Flat f = lobby.flats[i]; if (Mathf.Abs(f.at.y - p.y) > 1f) continue; Vector3 d = f.at + f.n * 0.6f - p; d.y = 0f; if (d.magnitude < bd) { bd = d.magnitude; best = i; } }
            if (best >= 0)
            {
                ApartmentHouse.Flat f = lobby.flats[best]; string no = "DAİRE " + (f.floor * 10 + f.no);
                if (best == guestFlat) { if (e) { guestSpot = LobbyAt + f.at + f.n * 0.9f + Vector3.up * 0.06f; guestYaw = Mathf.Atan2(f.n.x, f.n.z) * Mathf.Rad2Deg; Sound(Sfx.Phone, 0.5f, 1.5f); Action a = guestRing; guestRing = null; lobby.gameObject.SetActive(false); InteriorManager.I.EndExternal(); Eyes(false); if (a != null) a(); return ""; } return mine ? "[E]  Kapını aç  ·  evin" : "[E]  " + guestOf + "'nin zilini çal"; }
                if (rung.Contains(best)) return no + "  ·  " + Flat(best); if (e && bellAt < 0f) { rung.Add(best); bellDoor = best; bellAt = Time.time + 1.6f; Sound(Sfx.Phone, 0.5f, 1.5f); } return "[E]  Zile bas  ·  " + no + "  ·  " + Flat(best);
            }
            if (neighbour != null && neighbour.t != null && (neighbour.t.position - w).magnitude < 1.8f) { if (e) { neighbour.r.anim.SetTalking(true); Say("Komşu", One(new[] { "Merhaba! Yeni mi taşındın?", "Aidatı ödedin mi? Yönetici soruyor da.", "Yukarıdaki matkap sabahtan beri susmadı.", "Ayakkabılar kapıda durmasın dedik, dinleyen yok.", "Kedi gördün mü? Turuncu, adı Şımarık." })); } return "[E]  Komşuya selam ver"; }
            if (p.y < 1f && p.x < -lobby.Style.X + 1.3f && p.z < 4f && p.z > 1f) { if (e) { int k = (house + (int)Hour) % 5; G.Notify(k == 0 ? "Posta kutusunda bir pizza broşürü var: BÜYÜK BOY $9" : k == 1 ? "Kutu boş, içinde sadece bir örümcek var." : k == 2 ? "Elektrik faturası gelmiş. Üç katı!" : "Kutular kilitli. Başkasının mektubu okunmaz.", UITheme.Muted); } return "[E]  Posta kutularına bak"; }
            if (p.y < 1f && p.x > lobby.Style.X - 1.2f && Mathf.Abs(p.z - 2.2f) < 0.9f) { if (e) G.Notify(One(new[] { "DUYURU: Merdivenler cumartesi yıkanacak.", "DUYURU: Asansöre bisiklet bindirmek yasaktır.", "DUYURU: Pazar 14.00'te apartman toplantısı.", "DUYURU: Kayıp kedi. Turuncu. Bulan 3. kata." }), UITheme.Amber); return "[E]  Duyuru panosu"; }
            return fl == 0 ? "Apartman girişi" : fl + ". KAT";
        }
        // ---- tests: komut sehirarti apt <look> | kat <floor> | yer x y z yaw | asansor <floor> | kapi <n> | tirman | cik
        bool AptQa(string a, string rest)
        {
            string[] q = rest.Split(' '); Func<int, float> F = i => float.Parse(q[i], System.Globalization.CultureInfo.InvariantCulture);
            if (a == "apt") { if (InHome) LeaveHome(); EnterLobby(Me, 0f, 40 + (int)F(0), 5, (int)F(0)); }
            else if (a == "kat") { int f = (int)F(0); lobby.Near(f * 3f); Physics.SyncTransforms(); Pl.Teleport(LobbyAt + new Vector3(0f, f * 3f + 0.1f, lobby.Style.hall - 0.7f), F(1)); }
            else if (a == "yer") { lobby.Near(F(1)); Physics.SyncTransforms(); Pl.Teleport(LobbyAt + new Vector3(F(0), F(1), F(2)), F(3)); }
            else if (a == "asansor") lobby.lift.Go((int)F(0)); else if (a == "kabin") Pl.Teleport(LobbyAt + new Vector3(lobby.lift.transform.GetChild(0).localPosition.x, Me.y + 0.1f, lobby.Style.hall + 1.2f), 180f); else if (a == "cik") LeaveHome(); else if (a == "tirman") StartCoroutine(Climb());
            else if (a == "cami") Pl.Teleport(OrtakoyMap.I.MosqueFront(F(0), F(1)), OrtakoyMap.I.MosqueYaw); else if (a == "havalimani") Pl.Teleport(OrtakoyMap.I.FarSide + Vector3.up * 40f, 0f);
            else if (a == "kapi") { if (InHome) LeaveHome(); int n = (int)F(0) % Mathf.Max(1, doors); foreach (List<HomeDoor> l in homeDoors.Values) foreach (HomeDoor d in l) if (n-- == 0) { Pl.Teleport(d.p + d.n * 3.5f + Vector3.up * 0.5f, Mathf.Atan2(-d.n.x, -d.n.z) * Mathf.Rad2Deg); Debug.Log("[Apartman] sokak kapisi " + d.p + " kat " + d.floors + " toplam " + doors + " ic " + ApartmentHouse.Looks[LookFor(d.id, d.floors, place)].name); return true; } }
            else return false; return true;
        }
        /// <summary>Walks up from the hall to the top floor and says how far it came.</summary>
        System.Collections.IEnumerator Climb()
        {
            CharacterController cc = Pl.GetComponent<CharacterController>(); ApartmentHouse.Look k = lobby.Style; float g = k.gap * 0.5f + 0.72f, z0 = k.hall; List<Vector3> way = new List<Vector3>();
            for (int f = 0; f < lobby.Floors - 1; f++)
            {
                if (k.kind == 3) for (int i = 0; i <= 14; i++) { float an = Mathf.Lerp(0f, Mathf.PI * 2f, i / 14f); way.Add(new Vector3(Mathf.Sin(an) * 2f, 0f, z0 + 3.3f - Mathf.Cos(an) * 2f)); }
                else { way.Add(new Vector3(g, 0f, z0 - 0.5f)); way.Add(new Vector3(g, 0f, z0 + 3.2f)); way.Add(new Vector3(-g, 0f, z0 + 3.2f)); way.Add(new Vector3(-g, 0f, z0 - 0.5f)); }
            }
            float t0 = Time.time; foreach (Vector3 w in way) { float till = Time.time + 6f; while (Time.time < till && InHome) { Vector3 d = LobbyAt + w - Me; d.y = 0f; if (d.magnitude < 0.12f) break; cc.Move((d.normalized * 6f + Vector3.down * 4f) * Time.deltaTime); yield return null; } }
            Debug.Log("[Apartman] tirmanis " + k.name + " y=" + (Me.y - LobbyAt.y).ToString("0.00") + " / " + (lobby.Floors - 1) * 3 + " sure " + (Time.time - t0).ToString("0.0"));
        }
        public void QaDoor() { ApartmentHouse.Flat f = lobby.flats[guestFlat]; lobby.Near(f.at.y); Physics.SyncTransforms(); Pl.Teleport(LobbyAt + f.at + f.n * 0.9f + Vector3.up * 0.1f, Mathf.Atan2(-f.n.x, -f.n.z) * Mathf.Rad2Deg); }
        public System.Collections.IEnumerator QaRing() { ApartmentHouse.Flat f = lobby.flats[guestFlat]; lobby.Near(f.at.y); Physics.SyncTransforms(); Pl.Teleport(LobbyAt + f.at + f.n * 0.9f + Vector3.up * 0.1f, Mathf.Atan2(-f.n.x, -f.n.z) * Mathf.Rad2Deg); yield return new WaitForSeconds(2.5f); guestSpot = LobbyAt + f.at + f.n * 0.9f + Vector3.up * 0.06f; guestYaw = Mathf.Atan2(f.n.x, f.n.z) * Mathf.Rad2Deg; Action a = guestRing; guestRing = null; lobby.gameObject.SetActive(false); InteriorManager.I.EndExternal(); Eyes(false); if (a != null) a(); }
        /// <summary>One neighbour on a landing somewhere in the house.</summary>
        void Resident(int fl)
        {
            int f = 1 + house % Mathf.Max(1, Mathf.Min(3, lobby.Floors - 1)); if (neighbour != null || fl < f - 1 || fl > f || neighbourFloor == lobbySeed || GInput.Light && house % 2 == 0) return; neighbourFloor = lobbySeed; float z = lobby.Style.hall - lobby.Style.D + 0.55f; neighbour = Person(LobbyAt + new Vector3(lobby.Style.X > 4f ? -1.6f : 0.9f, f * 3f + 0.01f, z), 20f, null, lobby.transform);
        }
        void Answer(int i)
        {
            ApartmentHouse.Flat f = lobby.flats[i]; int k = (house / 3 + i * 7) % 12; string who = "DAİRE " + (f.floor * 10 + f.no); Sound(k == 0 || k == 5 ? Sfx.DogBark : Sfx.Click, 0.6f);
            if (k == 0) G.Notify("Ses yok, sadece bir köpek havlıyor. Evde kimse yok.", UITheme.Muted);
            else if (k == 1) { Say(who, "Kim o? Ha sen misin! Kapı kilitli, al şu kurabiyeyi aralıktan uzatayım."); G.HealPlayer(15); G.Notify("Kurabiye  ·  can +15", UITheme.Good); }
            else if (k == 2) Say(who, "Broşür istemiyoruz, süpürge de istemiyoruz. İyi günler!");
            else if (k == 3) { if (G.Player == null) return; Ask(who, "Ah iyi ki geldin! Koridorun ampulü patladı, boyum yetişmiyor. Değiştirir misin?", O("Tabii, hemen", () => { Say(who, "Allah razı olsun! Al şu harçlığı."); G.AddMoney(40); G.AddXp(10); G.Notify("Ampul takıldı  ·  +$40", UITheme.Good); Sound(Sfx.Cash); }, UITheme.Good), O("Acelem var", () => Say(who, "Neyse, komşuyu beklerim artık."), UITheme.Muted)); }
            else if (k == 4) Say(who, "Şşşt! Bebek yeni uyudu, zile basma lütfen.");
            else if (k == 5) Say(who, "Fındık, dur! Korkma, ısırmaz o. Kime bakmıştın?");
            else if (k == 6) Say(who, "Üst kattakiler sensen söyle, gece on ikide matkap çalıştırılmaz!");
            else if (k == 7) Say(who, "Kargocu musun? Değil misin? O zaman yanlış geldin canım.");
            else if (k == 8) Say(who, "Kapıyı açamam, annem evde yok. Tanımadıklarla da konuşmuyorum!");
            else if (k == 9) Say(who, "Sipariş mi? Hayır biz lahmacun söylemedik... Dur, yoksa söyledik mi?");
            else if (k == 10) G.Notify("İçeriden televizyon sesi geliyor ama kimse kapıya bakmıyor.", UITheme.Muted);
            else { Say(who, "Fırında kek var, kapıyı uzun açamam. Bir dilim al bakalım!"); G.HealPlayer(20); G.Notify("Sıcak kek  ·  can +20", UITheme.Good); }
        }
    }
}
