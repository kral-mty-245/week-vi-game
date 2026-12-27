using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// House fronts of Ortaköy: burglar bars on the ground floor, air-conditioner units, curtains, windows that stand open
    /// with a furnished room behind them, and balconies, some of which have an auntie sitting on them (see Neighbours).
    /// </summary>
    public partial class OrtakoyMap
    {
        /// <summary>A balcony on the first or second floor over open ground. Positions are local to the map.</summary>
        public class Balcony
        {
            public Vector3 floor;     // middle of the slab, top side
            public Vector3 outward;   // away from the house
            public Vector3 ground;    // on the street below, a step in front of the railing
            public Vector3 door;      // street level at the wall
            public int hid; public Vector3 doorOut; public int floors = 4;   // the house and its street door
        }
        public readonly List<Balcony> balconies = new List<Balcony>();
        int openRooms;
        /// <summary>The street doors of the apartment houses (7.8): a step outside, the way out, how many floors.</summary>
        public class HouseDoor { public Vector3 p, n; public int hid, floors; }
        public readonly List<HouseDoor> HouseDoors = new List<HouseDoor>();

        int asked, shed, noWay;
        bool HasShop(House h)
        {
            Vector2 lo = h.p[0], up = h.p[0]; foreach (Vector2 q in h.p) { lo = Vector2.Min(lo, q); up = Vector2.Max(up, q); }
            foreach (Spot s in spots) if (s.p.x > lo.x - 1.2f && s.p.x < up.x + 1.2f && s.p.y > lo.y - 1.2f && s.p.y < up.y + 1.2f && (EdgeDist(s.p, h.p) < 1.2f || Inside(s.p, h.p))) return true;
            return false;
        }

        /// <summary>One real street door for a house, on its best front: step, frame, canopy, lamp and bells.</summary>
        void Entrance(House h, int id, Vector3 c)
        {
            asked++; if (Area(new List<Vector2>(h.p)) < 24f) { shed++; return; } int n = h.p.Length; List<KeyValuePair<float, int>> way = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < n; i++) { float len = (h.p[(i + 1) % n] - h.p[i]).magnitude; if (len < 1.9f) continue; way.Add(new KeyValuePair<float, int>(((h.mask & (1 << Mathf.Min(i, 30))) != 0 ? 1000f : 0f) + Mathf.Min(len, 14f), i)); }
            way.Sort((x, y) => y.Key.CompareTo(x.Key));
            for (int pass = 0; pass < 3; pass++) foreach (KeyValuePair<float, int> w in way)
            {
                Vector2 a = h.p[w.Value], b = h.p[(w.Value + 1) % n]; float len = (b - a).magnitude; Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); int bays = Mathf.Max(1, Mathf.RoundToInt(len / 3.2f));
                for (int k = 0; k < bays; k++)
                {
                    int kk = (bays / 2 + (k % 2 == 0 ? k / 2 : -(k + 1) / 2) + bays) % bays; Vector2 m = a + d * ((kk + 0.5f) * len / bays), q = m + o * (pass == 2 ? 0.75f : 1.15f);   // the last round takes the narrowest alley and the steepest slope
                    if (spots.Exists(s => (s.p - m).sqrMagnitude < (s.w * 0.5f + 1.2f) * (s.w * 0.5f + 1.2f)) || pass == 0 && OnCarriageway(q, 0f) || InHouse(q) || InHouse(m + o * 0.5f) || Mathf.Abs(Land(q.x, q.y) - Land(m.x, m.y)) > (pass == 2 ? 3f : 1f)) continue;
                    float gy = Land(m.x + o.x * 0.5f, m.y + o.y * 0.5f) + 0.04f; Vector3 on = V(o, 0f), dv = V(d, 0f), u = Vector3.up; string leaf = new[] { "iron", "oldwood", "blue", "brown", "green" }[id % 5];
                    if (Slim) { Vector3 f = V(m + o * 0.06f, gy); Quad(M("white", c, false), f - dv * 0.85f, f + dv * 0.85f, f + dv * 0.85f + u * 2.6f, f - dv * 0.85f + u * 2.6f, Vector2.zero, Vector2.one, on); f += on * 0.03f; Quad(M(leaf, c, false), f - dv * 0.62f, f + dv * 0.62f, f + dv * 0.62f + u * 2.3f, f - dv * 0.62f + u * 2.3f, Vector2.zero, Vector2.one, on); }
                    else
                    {
                        Part wh = M("white", c, false), lf = M(leaf, c, false);
                        OBox(wh, V(m + o * 0.03f, gy + 1.3f), dv * 0.85f, u * 1.3f, on * 0.08f); OBox(lf, V(m + o * 0.09f, gy + 1.12f), dv * 0.64f, u * 1.12f, on * 0.05f); OBox(M("stone", c, false), V(m + o * 0.3f, gy + 0.02f), dv * 1f, u * 0.07f, on * 0.3f);
                        for (int s = -1; s <= 1; s += 2) { OBox(M("glass", c, false), V(m + o * 0.145f + d * s * 0.3f, gy + 1.45f), dv * 0.21f, u * 0.55f, on * 0.008f); OBox(M("iron", c, false), V(m + o * 0.16f + d * s * 0.3f, gy + 1.45f), dv * 0.012f, u * 0.55f, on * 0.01f); OBox(M("gold", c, false), V(m + o * 0.18f + d * s * 0.06f, gy + 1.05f), dv * 0.018f, u * 0.16f, on * 0.03f); }
                        OBox(M(id % 2 == 0 ? "iron" : "white", c, false), V(m + o * 0.45f, gy + 2.72f), dv * 1.05f, u * 0.05f, on * 0.48f); OBox(M("lamp", c, false), V(m + o * 0.4f, gy + 2.62f), dv * 0.18f, u * 0.05f, on * 0.1f); OBox(M("steel", c, false), V(m + o * 0.1f + d * 1.05f, gy + 1.4f), dv * 0.1f, u * 0.2f, on * 0.03f); for (int s = 0; s < 4; s++) OBox(M("white", c, false), V(m + o * 0.135f + d * 1.05f, gy + 1.27f + s * 0.09f), dv * 0.03f, u * 0.02f, on * 0.008f);
                    }
                    HouseDoors.Add(new HouseDoor { p = V(q, Land(q.x, q.y) + 0.1f), n = on, hid = id, floors = h.floors }); return;
                }
            }
            noWay++;
        }

        static bool Painted(string wall) { return wall.Length == 5 && wall.StartsWith("wall") && char.IsDigit(wall[4]); }

        void FacadeMaterials()
        {
            for (int i = 0; i < Pastel.Length; i++)
            {
                Texture2D em; Texture2D tx = Wall(Pastel[i], i, out em, true);
                mats["wall" + i + "g"] = MaterialLibrary.AddFacadeTexture("ortg" + i, tx, em, new Color(1f, 0.78f, 0.48f)); RealWall(mats["wall" + i + "g"]);
            }
            Color[] paint = { new Color(0.95f, 0.88f, 0.74f), new Color(0.78f, 0.86f, 0.80f), new Color(0.93f, 0.78f, 0.70f), new Color(0.80f, 0.84f, 0.92f) };
            for (int i = 0; i < paint.Length; i++)
            {
                const int S = 64; Color32[] a = new Color32[S * S], e = new Color32[S * S];
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    Color q = paint[i] * (x % 16 < 2 ? 0.94f : 1f); if (y < 4) q *= 0.8f; q.a = 1f;      // striped wallpaper
                    a[y * S + x] = q; e[y * S + x] = new Color(0.62f, 0.56f, 0.46f, 1f);
                }
                mats["room" + i] = MaterialLibrary.AddFacadeTexture("ortroom" + i, Tex(a, S), Tex(e, S), new Color(1f, 0.8f, 0.5f));
            }
        }

        /// <summary>One wall of a house with everything that hangs on it. s runs along the wall, y is a height, z goes into the house.</summary>
        void Front(House h, int id, int wi, Vector2 a, Vector2 d, Vector2 o, float len, int bays, float bas, float top, string wall, Vector3 c, bool street, bool balc)
        {
            Vector3 on = V(o, 0f), dv = V(d, 0f), up = Vector3.up; float bw = len / bays;
            System.Func<float, float, float, Vector3> At = (s, y, z) => V(a + d * s - o * z, y);
            System.Action<string, float, float, float, float> Rect = (mat, s0, s1, y0, y1) =>
            {
                if (s1 - s0 < 0.01f || y1 - y0 < 0.01f) return;
                Quad(M(mat, c, true), At(s0, y0, 0f), At(s1, y0, 0f), At(s1, y1, 0f), At(s0, y1, 0f), new Vector2(s0 / bw * 0.5f, (y0 - bas) / 6.2f), new Vector2(s1 / bw * 0.5f, (y1 - bas) / 6.2f), on);
            };
            System.Action<string, float, float, float, float, float, float> Bx = (mat, s0, s1, y0, y1, z0, z1) =>
                OBox(M(mat, c, false), At((s0 + s1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), dv * (s1 - s0) * 0.5f, up * (y1 - y0) * 0.5f, on * (z1 - z0) * 0.5f);

            string ground = Painted(wall) ? wall + "g" : wall;
            float first = Mathf.Min(top, bas + 3.1f);
            Rect(ground, 0f, len, bas, first);
            if (h.kind != 0 && h.kind != 3) { Rect(wall, 0f, len, first, top); return; }
            System.Random r = new System.Random(id * 131 + wi * 17 + 3);

            // ground floor: iron bars in front of every window
            if (street && !GInput.Light) for (int k = 0; k < bays; k++)
            {
                float m = (k + 0.5f) * bw; Vector2 w = a + d * m;
                if (spots.Exists(q => (q.p - w).sqrMagnitude < (q.w * 0.5f + 1.1f) * (q.w * 0.5f + 1.1f))) continue;
                float y0 = bas + 0.78f, y1 = bas + 2.66f, hw = 0.8f; string bar = (id + k) % 7 == 0 ? "white" : "iron";
                if (y1 < Land(w.x + o.x, w.y + o.y) + 0.9f) continue;
                Part ir = M(bar, c, false);
                for (int q = 0; q <= 9; q++)
                {
                    float s = m - hw + hw * 2f * q / 9f;
                    Quad(ir, At(s - 0.011f, y0, -0.13f), At(s + 0.011f, y0, -0.13f), At(s + 0.011f, y1, -0.13f), At(s - 0.011f, y1, -0.13f), Vector2.zero, Vector2.one, on);
                }
                for (int q = 0; q < 4; q++) { float y = Mathf.Lerp(y0, y1, q / 3f); Bx(bar, m - hw - 0.02f, m + hw + 0.02f, y - 0.014f, y + 0.014f, -0.145f, -0.12f); }
                for (int q = -1; q <= 1; q += 2) { Bx(bar, m + q * hw - 0.012f, m + q * hw + 0.012f, y0 + 0.02f, y0 + 0.05f, -0.13f, 0f); Bx(bar, m + q * hw - 0.012f, m + q * hw + 0.012f, y1 - 0.05f, y1 - 0.02f, -0.13f, 0f); }
            }

            int cap = GInput.Light ? 150 : 750;
            for (int f = 1; f < h.floors; f++)
            {
                float fy = bas + f * 3.1f, fe = f == h.floors - 1 ? top : fy + 3.1f; float run = 0f;
                for (int k = 0; k < bays; k++)
                {
                    float m = (k + 0.5f) * bw, s0 = k * bw, s1 = s0 + bw; double p = r.NextDouble();
                    Vector2 wm = a + d * m; bool sign = f == 1 && spots.Exists(q => (q.p - wm).sqrMagnitude < (q.w * 0.5f + 2f) * (q.w * 0.5f + 2f));   // a shop sign hangs here
                    bool bal = !sign && street && balc && bays >= 2 && (k + id) % 2 == 0;
                    bool ac = !sign && !bal && p > 0.86 && h.kind == 0, open = false;
                    if (street && h.kind == 0 && openRooms < cap && bw > 2.3f && (bal ? p < 0.55 : p < 0.11))
                        open = Inside(a + d * (s0 + 0.2f) - o * 2.75f, h.p) && Inside(a + d * (s1 - 0.2f) - o * 2.75f, h.p);
                    if (open)
                    {
                        openRooms++;
                        Rect(wall, run, s0, fy, fe); run = s1;
                        float hw = bal ? 0.72f : 0.68f, y0 = bal ? fy + 0.1f : fy + 0.86f, y1 = fy + 2.58f;
                        Rect(wall, s0, m - hw, fy, fe); Rect(wall, m + hw, s1, fy, fe); Rect(wall, m - hw, m + hw, fy, y0); Rect(wall, m - hw, m + hw, y1, fe);
                        Room(Bx, At, c, on, dv, m, hw, y0, y1, fy, s0 + 0.12f, s1 - 0.12f, r, bal);
                    }
                    if (bal) Terrace(h, Bx, At, c, on, a, d, o, m, fy + 0.1f, r, f, id);
                    if (ac && k < bays - 1 || ac && bw > 3f)
                    {
                        // outdoor unit under the sill, on two brackets, with its pipe going into the wall
                        float s = Mathf.Min(m + 0.2f, len - 0.6f), y = fy + 0.2f;
                        Bx("white", s - 0.42f, s + 0.42f, y, y + 0.56f, -0.42f, -0.12f); if (Slim) continue; Bx("iron", s - 0.3f, s + 0.12f, y + 0.07f, y + 0.49f, -0.432f, -0.42f);
                        Bx("steel", s - 0.22f, s + 0.04f, y + 0.15f, y + 0.41f, -0.437f, -0.43f); Bx("white", s + 0.47f, s + 0.52f, y + 0.1f, y + 1.2f, -0.06f, 0f);
                        for (int q = -1; q <= 1; q += 2) Bx("iron", s + q * 0.3f - 0.02f, s + q * 0.3f + 0.02f, y - 0.05f, y, -0.44f, 0f);
                    }
                }
                Rect(wall, run, len, fy, fe);
            }
            if (h.floors <= 1) Rect(wall, 0f, len, first, top);
        }

        /// <summary>The furnished box behind an open window or balcony door.</summary>
        void Room(System.Action<string, float, float, float, float, float, float> Bx, System.Func<float, float, float, Vector3> At, Vector3 c, Vector3 on, Vector3 dv, float m, float hw, float y0, float y1, float fy, float r0, float r1, System.Random r, bool door)
        {
            const float D = 2.6f; float fl = fy + 0.06f, ce = fy + 2.86f; Vector3 up = Vector3.up; string paint = "room" + r.Next(4); Part w = M(paint, c, false);
            Vector2 u0 = Vector2.zero, u1 = new Vector2(1.5f, 1f);
            Quad(w, At(r0, fl, D), At(r1, fl, D), At(r1, ce, D), At(r0, ce, D), u0, u1, on);
            Quad(w, At(r0, fl, 0.02f), At(r0, fl, D), At(r0, ce, D), At(r0, ce, 0.02f), u0, u1, dv);
            Quad(w, At(r1, fl, 0.02f), At(r1, fl, D), At(r1, ce, D), At(r1, ce, 0.02f), u0, u1, -dv);
            Quad(M("white", c, false), At(r0, ce, 0f), At(r1, ce, 0f), At(r1, ce, D), At(r0, ce, D), u0, u1, -up);
            Quad(M("oldwood", c, false), At(r0, fl, 0f), At(r1, fl, 0f), At(r1, fl, D), At(r0, fl, D), u0, u1, up);
            // inner faces of the wall around the opening
            Quad(w, At(r0, fl, 0.02f), At(m - hw, fl, 0.02f), At(m - hw, ce, 0.02f), At(r0, ce, 0.02f), u0, u1, -on); Quad(w, At(m + hw, fl, 0.02f), At(r1, fl, 0.02f), At(r1, ce, 0.02f), At(m + hw, ce, 0.02f), u0, u1, -on);
            // frame and curtains
            string fr = r.Next(3) == 0 ? "oldwood" : "white";
            Bx(fr, m - hw - 0.07f, m - hw, y0, y1 + 0.07f, -0.05f, 0.08f); Bx(fr, m + hw, m + hw + 0.07f, y0, y1 + 0.07f, -0.05f, 0.08f); Bx(fr, m - hw, m + hw, y1, y1 + 0.07f, -0.05f, 0.08f);
            if (!door)
            {
                Bx(fr, m - hw - 0.12f, m + hw + 0.12f, y0 - 0.07f, y0, -0.14f, 0.08f);
                for (int s = -1; s <= 1; s += 2)      // the two sashes stand open, flat against nothing but the air
                {
                    float e = m + s * (hw + 0.02f); Bx(fr, e - 0.02f, e + 0.02f, y0, y0 + 0.06f, -0.66f, -0.05f); Bx(fr, e - 0.02f, e + 0.02f, y1 - 0.06f, y1, -0.66f, -0.05f); Bx(fr, e - 0.02f, e + 0.02f, y0, y1, -0.7f, -0.64f);
                    Bx("glass", e - 0.008f, e + 0.008f, y0 + 0.06f, y1 - 0.06f, -0.64f, -0.05f);
                }
                if (r.Next(2) == 0) for (int q = -1; q <= 1; q++) { Bx("tile", m + q * 0.42f - 0.1f, m + q * 0.42f + 0.1f, y0, y0 + 0.16f, -0.13f, 0.02f); Bx(q == 0 ? "flower" : "green", m + q * 0.42f - 0.12f, m + q * 0.42f + 0.12f, y0 + 0.16f, y0 + 0.36f, -0.14f, 0.03f); }
            }
            string cu = new[] { "curtain", "red", "softblue", "cream", "green" }[r.Next(5)];
            Bx(cu, m - hw - 0.1f, m - hw + 0.3f, y0 + (door ? 0.05f : -0.1f), y1, 0.1f, 0.16f); Bx(cu, m + hw - 0.3f, m + hw + 0.1f, y0 + (door ? 0.05f : -0.1f), y1, 0.1f, 0.16f); Bx("oldwood", m - hw - 0.2f, m + hw + 0.2f, y1 + 0.01f, y1 + 0.05f, 0.11f, 0.15f);
            // furniture: the tall pieces are what the street sees
            Bx("red", m - 0.9f, m + 0.9f, fl, fl + 0.015f, 0.6f, 1.8f);
            bool left = r.Next(2) == 0; string sofa = new[] { "softblue", "brown", "red", "green" }[r.Next(4)];
            Bx(sofa, m - 0.95f, m + 0.95f, fl + 0.1f, fl + 0.45f, D - 0.85f, D - 0.05f); Bx(sofa, m - 0.95f, m + 0.95f, fl + 0.45f, fl + 0.95f, D - 0.28f, D - 0.05f); Bx("curtain", m - 0.6f, m - 0.2f, fl + 0.46f, fl + 0.8f, D - 0.4f, D - 0.28f);
            float bx = left ? r0 + 0.03f : r1 - 0.45f;                                      // bookcase or china cabinet
            Bx("oldwood", bx, bx + 0.42f, fl, fl + 2.15f, D - 1.5f, D - 0.6f); for (int q = 0; q < 4; q++) Bx(q % 2 == 0 ? "white" : "red", left ? bx + 0.4f : bx - 0.02f, left ? bx + 0.44f : bx + 0.02f, fl + 0.5f + q * 0.42f, fl + 0.76f + q * 0.42f, D - 1.42f, D - 0.7f);
            Bx("gold", m - 0.46f, m + 0.46f, fl + 1.35f, fl + 2f, D - 0.05f, D - 0.01f); Bx(r.Next(2) == 0 ? "water" : "softblue", m - 0.4f, m + 0.4f, fl + 1.41f, fl + 1.94f, D - 0.06f, D - 0.02f); Bx("sand", m - 0.4f, m + 0.4f, fl + 1.41f, fl + 1.6f, D - 0.065f, D - 0.02f);
            Bx("iron", m - 0.01f, m + 0.01f, ce - 0.4f, ce, 1.25f, 1.27f); Lathe(M("lamp", c, false), At(m, ce - 0.62f, 1.26f), new[] { new Vector2(0.2f, 0f), new Vector2(0.16f, 0.14f), new Vector2(0.04f, 0.22f) }, 8);
        }

        void Terrace(House h, System.Action<string, float, float, float, float, float, float> Bx, System.Func<float, float, float, Vector3> At, Vector3 c, Vector3 on, Vector2 a, Vector2 d, Vector2 o, float m, float y, System.Random r, int f, int id)
        {
            const float Z = 1.25f, W = 1.2f;
            if (Slim)   // a slab, a rail and a few flat bars
            {
                Bx("stone", m - W, m + W, y - 0.14f, y + 0.04f, -Z, 0f); Part ir = M("iron", c, false); System.Action<Vector3, Vector3, float, Vector3> flat = (p, q, w, n) => Quad(ir, p, q, q + Vector3.up * w, p + Vector3.up * w, Vector2.zero, Vector2.one, n);
                flat(At(m - W, y + 0.92f, -Z), At(m + W, y + 0.92f, -Z), 0.07f, on); for (int s = -1; s <= 1; s += 2) flat(At(m + s * W, y + 0.92f, 0f), At(m + s * W, y + 0.92f, -Z), 0.07f, V(d * s, 0f));
                for (int q = 0; q <= 6; q++) { float s = m - W + W * 2f * q / 6f; flat(At(s - 0.02f, y, -Z), At(s + 0.02f, y, -Z), 0.95f, on); }
            }
            else
            {
            Bx("stone", m - W, m + W, y - 0.1f, y + 0.04f, -Z, 0f); Bx("white", m - W - 0.03f, m + W + 0.03f, y - 0.16f, y - 0.1f, -Z - 0.03f, 0f);
            Bx("iron", m - W, m + W, y + 0.94f, y + 0.99f, -Z, -Z + 0.05f); Bx("iron", m - W, m + W, y + 0.14f, y + 0.17f, -Z + 0.01f, -Z + 0.04f);
            for (int s = -1; s <= 1; s += 2)
            {
                Bx("iron", m + s * W - 0.02f, m + s * W + 0.02f, y + 0.94f, y + 0.99f, -Z, 0f);
                for (int q = 1; q < 6; q++) Bx("iron", m + s * W - 0.01f, m + s * W + 0.01f, y, y + 0.95f, -Z * q / 6f - 0.01f, -Z * q / 6f + 0.01f);
                Bx("iron", m + s * W * 0.7f - 0.04f, m + s * W * 0.7f + 0.04f, y - 0.5f, y - 0.16f, -0.12f, 0f);
            }
            for (int q = 0; q <= 14; q++) { float s = m - W + W * 2f * q / 14f; Bx("iron", s - 0.01f, s + 0.01f, y, y + 0.95f, -Z + 0.015f, -Z + 0.035f); }
            for (int q = 0; q < 3; q++) if (r.Next(3) > 0) { float s = m - 0.85f + q * 0.85f; Bx("tile", s - 0.17f, s + 0.17f, y + 0.72f, y + 0.9f, -Z - 0.2f, -Z - 0.02f); Bx(r.Next(2) == 0 ? "flower" : "red", s - 0.18f, s + 0.18f, y + 0.9f, y + 1.06f, -Z - 0.22f, -Z); }
            }
            if (f > 2 || h.kind != 0) return;
            Vector2 g = a + d * m + o * (Z + 0.9f); float gy = Land(g.x, g.y);
            if (y - gy < 2.2f || y - gy > 7.5f || InHouse(g)) return;
            balconies.Add(new Balcony { floor = V(a + d * m + o * Z * 0.5f, y + 0.04f), outward = on, ground = V(g, gy), door = V(a + d * m + o * 0.4f, Land(a.x + d.x * m + o.x * 0.4f, a.y + d.y * m + o.y * 0.4f)) });
        }

        /// <summary>One sitting place per 24 m or so: a street with a few aunties, not a wall of them.</summary>
        void PickBalconies()
        {
            List<Balcony> keep = new List<Balcony>();
            foreach (Balcony b in balconies) if (!keep.Exists(k => (k.floor - b.floor).sqrMagnitude < 24f * 24f)) keep.Add(b);
            balconies.Clear(); balconies.AddRange(keep); Dictionary<int, HouseDoor> of = new Dictionary<int, HouseDoor>(); foreach (HouseDoor d in HouseDoors) of[d.hid] = d;
            foreach (Balcony b in balconies) { HouseDoor d; b.doorOut = b.outward; if (of.TryGetValue(b.hid, out d)) { b.door = d.p; b.doorOut = d.n; b.floors = d.floors; } }
            Debug.Log("[Ortakoy] open rooms=" + openRooms + " aunties=" + balconies.Count + " kapi=" + HouseDoors.Count + " istenen=" + asked + " kulube=" + shed + " yer yok=" + noWay);
        }
    }
}
