using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Yıldız Parkı (paths, ponds, kiosks), the two neighbourhood playgrounds and Teşrifatçı Hacı Mahmut Camii.
    /// Outlines and paths come from OpenStreetMap (Resources/ortakoy_park.txt), the looks from photos.
    /// </summary>
    public partial class OrtakoyMap
    {
        const string TesrifatciName = "Teşrifatçı Hacı Mahmut Camii";
        readonly List<KeyValuePair<string, Vector2[]>> greens = new List<KeyValuePair<string, Vector2[]>>();
        readonly List<Vector2[]> ponds = new List<Vector2[]>(), yildiz = new List<Vector2[]>();
        readonly List<float> pondLevel = new List<float>();
        readonly List<Vector3> plays = new List<Vector3>();       // x, z, radius
        struct Sign { public string text; public Vector3 p; public float yaw, w, h; public Color c; }
        readonly List<Sign> signs = new List<Sign>();
        readonly List<KeyValuePair<Vector3, Vector3>> fences = new List<KeyValuePair<Vector3, Vector3>>();
        readonly List<Transform> ducks = new List<Transform>();

        // Fındık Fatma: pitch centre, its long axis, and the playground terrace above it
        static readonly Vector2 PitchC = new Vector2(74.7f, 106.2f), PitchU = new Vector2(-0.188f, 0.982f), PitchV = new Vector2(0.982f, 0.188f);
        static readonly Vector2[] FatmaPlay = { new Vector2(45.1f, 119f), new Vector2(51.5f, 87f), new Vector2(63.1f, 89f), new Vector2(57.3f, 121.4f) };
        static readonly Vector2[] SecondPlay = { new Vector2(-51.8f, 427.8f), new Vector2(-49.6f, 418.8f), new Vector2(-40.5f, 421.8f), new Vector2(-39.2f, 419.3f), new Vector2(-33.7f, 421.2f), new Vector2(-36.4f, 431.7f) };

        static Vector2[] Open(Vector2[] p)
        {
            if (p.Length > 3 && (p[0] - p[p.Length - 1]).sqrMagnitude < 0.04f) System.Array.Resize(ref p, p.Length - 1);
            return p;
        }
        static bool Inside(Vector2 p, Vector2[] r)
        {
            bool c = false;
            for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
                if (r[i].y > p.y != r[j].y > p.y && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x) c = !c;
            return c;
        }
        static float EdgeDist(Vector2 p, Vector2[] r)
        {
            float d = 1e9f; for (int i = 0, j = r.Length - 1; i < r.Length; j = i++) d = Mathf.Min(d, Dist(p, r[j], r[i])); return d;
        }
        static Vector2 Centre(Vector2[] r) { Vector2 c = Vector2.zero; foreach (Vector2 p in r) c += p; return c / r.Length; }

        /// <summary>Shapes the height grid before anything is built on it: park lawns, ponds in soft hollows, level playgrounds.</summary>
        void Landscape()
        {
            for (int j = 0; j < nz - 1; j++) for (int i = 0; i < nx - 1; i++)
            {
                int k = j * (nx - 1) + i; if (cls[k] != 0) continue;
                Vector2 c = new Vector2(gx0 + (i + 0.5f) * st, gz0 + (j + 0.5f) * st);
                foreach (Vector2[] r in yildiz) if (Inside(c, r)) { cls[k] = 1; break; }
                foreach (KeyValuePair<string, Vector2[]> g in greens) if (g.Key == "Fındık Fatma Çocuk Parkı" && (Inside(c, g.Value) || EdgeDist(c, g.Value) < 2f)) cls[k] = 1;
            }
            foreach (Vector2[] r in ponds)
            {
                List<float> hs = new List<float>(); foreach (Vector2 p in r) hs.Add(Height(p.x, p.y));
                hs.Sort(); float level = hs[hs.Count * 2 / 5];
                pondLevel.Add(level);
                Shape(r, 30f, (p, h, inside, d) => inside ? level - Mathf.Min(0.9f, 0.35f + d * 0.2f) : d < 2.6f ? level - 0.12f : Mathf.Lerp(level + 0.16f, h, Mathf.SmoothStep(0f, 1f, (d - 2.6f) / 27f)));
            }
            // the park is a wood: more trees than the map data holds
            List<Vector2> wood = new List<Vector2>(trees);
            wood.AddRange(new[] { new Vector2(64.4f, 93f), new Vector2(63.4f, 99f), new Vector2(61.8f, 110.5f), new Vector2(60.4f, 117.5f), new Vector2(44f, 95.5f), new Vector2(42.6f, 103f), new Vector2(56.5f, 84f) });
            // the alley from Çevirmeci Sokağı into the park, and the steps from the playground down to the court
            roads.Add(new Road { kind = 4, w = 2.2f, name = "", p = new[] { new Vector2(23.6f, 84.4f), new Vector2(36.6f, 87.3f), new Vector2(44f, 89f), new Vector2(50.6f, 91.4f) } });
            roads.Add(new Road { kind = 5, w = 2f, name = "", p = new[] { new Vector2(60f, 104.9f), new Vector2(66.4f, 106f) } });
            if (!GInput.Mobile) foreach (Vector2[] r in yildiz)
            {
                Vector2 lo = r[0], hi = r[0]; foreach (Vector2 q in r) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                for (int k = 0; k < 2600; k++) { Vector2 p = new Vector2(R(lo.x, hi.x), R(lo.y, hi.y)); if (Inside(p, r)) wood.Add(p); }
            }
            trees = wood.ToArray();
            SchoolGround();
            float play = Height(54f, 104f);
            Shape(FatmaPlay, 2.5f, (p, h, inside, d) => play);
            float pitch = Height(PitchC.x, PitchC.y);
            Shape(Rect(PitchC, PitchU, PitchV, 18.2f, 9f), 1f, (p, h, inside, d) => pitch);
            float second = Height(-43f, 424f);
            Shape(SecondPlay, 2f, (p, h, inside, d) => second);
            foreach (Vector3 y in plays) { float l = Height(y.x, y.y); Shape(Circle(new Vector2(y.x, y.y), y.z), 6f, (p, h, inside, d) => inside ? l : Mathf.Lerp(l, h, d / 6f)); }
        }
        delegate float Shaper(Vector2 p, float h, bool inside, float dist);
        void Shape(Vector2[] r, float reach, Shaper f)
        {
            Vector2 lo = r[0], hi = r[0]; foreach (Vector2 q in r) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
            int i0 = Mathf.Max(0, Mathf.FloorToInt((lo.x - reach - gx0) / st)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((hi.x + reach - gx0) / st));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((lo.y - reach - gz0) / st)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((hi.y + reach - gz0) / st));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
            {
                Vector2 p = new Vector2(gx0 + i * st, gz0 + j * st); bool ins = Inside(p, r); float d = EdgeDist(p, r);
                if (ins || d < reach) hgt[j * nx + i] = f(p, hgt[j * nx + i], ins, d);
            }
        }
        static Vector2[] Rect(Vector2 c, Vector2 u, Vector2 v, float a, float b) { return new[] { c - u * a - v * b, c + u * a - v * b, c + u * a + v * b, c - u * a + v * b }; }
        static Vector2[] Circle(Vector2 c, float r) { Vector2[] p = new Vector2[16]; for (int i = 0; i < 16; i++) p[i] = c + new Vector2(Mathf.Cos(i * 0.3927f), Mathf.Sin(i * 0.3927f)) * r; return p; }

        /// <summary>No tree here: on a path, in a pond, in a house, on a pitch or playground.</summary>
        bool Occupied(Vector2 p, float pad)
        {
            List<Seg> l;
            if (cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out l)) foreach (Seg s in l) if (!s.r.bridge && Dist(p, s.a, s.b) < s.r.w * 0.5f + pad) return true;
            if (InHouse(p)) return true;
            foreach (House h in houses) if (h.kind == 4 && EdgeDist(p, h.p) < 6.5f) return true;
            foreach (Vector2[] q in ponds) if (EdgeDist(p, q) < pad + 0.6f) return true;
            foreach (Vector3 y in plays) if ((p - new Vector2(y.x, y.y)).magnitude < y.z + pad) return true;
            if (Inside(p, FatmaPlay) || Inside(p, SecondPlay) || Inside(p, Rect(PitchC, PitchU, PitchV, 18.4f, 9.2f))) return true;
            return false;
        }

        // ---------------------------------------------------------------- surfaces
        /// <summary>Fills a polygon with small cells that follow the ground (or lie flat at y).</summary>
        void Patch(Vector2[] r, string mat, float lift, float step, float uv, bool solid, float y = -999f, float grow = 0f)
        {
            Vector2 lo = r[0], hi = r[0]; foreach (Vector2 q in r) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
            bool convex = grow <= 0f && Convex(r);
            for (float x = lo.x - grow; x < hi.x + grow; x += step) for (float z = lo.y - grow; z < hi.y + grow; z += step)
            {
                Vector2 c = new Vector2(x + step * 0.5f, z + step * 0.5f);
                if (!Inside(c, r) && !((grow > 0f || convex) && EdgeDist(c, r) < (convex ? step * 0.72f : grow))) continue;
                Vector3 a = On(new Vector2(x, z), lift), b = On(new Vector2(x + step, z), lift), d = On(new Vector2(x + step, z + step), lift), e = On(new Vector2(x, z + step), lift);
                if (y > -900f) a.y = b.y = d.y = e.y = y;
                Part m = M(mat, a, solid);
                if (convex)
                {
                    List<Vector3> q = Clip(new List<Vector3> { a, b, d, e }, r);
                    for (int k = 2; k < q.Count; k++) Flat(m, q[0], q[k - 1], q[k], uv);
                    continue;
                } Flat(m, a, b, d, uv); Flat(m, a, d, e, uv);
            }
        }
        static bool Convex(Vector2[] r)
        {
            float s = 0f;
            for (int i = 0; i < r.Length; i++)
            {
                float c = Cross(r[(i + 1) % r.Length] - r[i], r[(i + 2) % r.Length] - r[(i + 1) % r.Length]);
                if (Mathf.Abs(c) < 1e-4f) continue;
                if (s != 0f && s * c < 0f) return false;
                s = c;
            }
            return true;
        }
        /// <summary>Cuts a cell to a convex outline, so edges are straight.</summary>
        static List<Vector3> Clip(List<Vector3> q, Vector2[] r)
        {
            Vector2 mid = Centre(r);
            for (int i = 0; i < r.Length && q.Count > 2; i++)
            {
                Vector2 a = r[i], e = r[(i + 1) % r.Length] - a; float sg = Mathf.Sign(Cross(e, mid - a)); List<Vector3> o = new List<Vector3>();
                for (int k = 0; k < q.Count; k++)
                {
                    Vector3 p = q[k], n = q[(k + 1) % q.Count]; float dp = sg * Cross(e, new Vector2(p.x, p.z) - a), dn = sg * Cross(e, new Vector2(n.x, n.z) - a);
                    if (dp >= 0f) o.Add(p);
                    if (dp * dn < 0f) o.Add(Vector3.Lerp(p, n, dp / (dp - dn)));
                }
                q = o;
            }
            return q;
        }
        void Kerb(Vector2[] r, string mat, float w, float h, float y = -999f)
        {
            for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
            {
                Vector2 a = r[j], b = r[i]; int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 3f));
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = On(Vector2.Lerp(a, b, k / (float)n), 0.05f), q = On(Vector2.Lerp(a, b, (k + 1) / (float)n), 0.05f);
                    if (y > -900f) p.y = q.y = y;
                    Vector3 f = (q - p) * 0.5f; OBox(M(mat, p, false), (p + q) * 0.5f, Vector3.Cross(Vector3.up, f.normalized) * w * 0.5f, Vector3.up * h, f + f.normalized * 0.05f);
                }
            }
        }
        /// <summary>A bar from a to b.</summary>
        void Bar(string mat, Vector3 a, Vector3 b, float t, bool solid = false)
        {
            Vector3 f = b - a, r = Vector3.Cross(Mathf.Abs(f.normalized.y) > 0.95f ? Vector3.forward : Vector3.up, f).normalized, u = Vector3.Cross(f, r).normalized;
            OBox(M(mat, a, solid), (a + b) * 0.5f, r * t * 0.5f, u * t * 0.5f, f * 0.5f);
        }

        // ---------------------------------------------------------------- the parks
        void Parks()
        {
            // paved forecourt of the supermarket that stands back from the road, with parking bays
            foreach (Spot s in spots) if (s.name == "A101")
            {
                Vector2 sd = new Vector2(-s.n.y, s.n.x); Patch(Rect(s.p + s.n * 9.2f, sd, s.n, s.w * 0.5f + 4f, 9f), "pave", 0.06f, 1.5f, 3f, true);
                for (int i = -2; i <= 2; i++) { Vector2 q = s.p + s.n * 9f + sd * i * 2.7f; Bar("line", On(q, 0.07f), On(q + s.n * 4.6f, 0.07f), 0.09f); }
            }
            for (int i = 0; i < ponds.Count; i++) Pond(i);
            foreach (Vector3 y in plays)
            {
                Vector2 c = new Vector2(y.x, y.y);
                Patch(Circle(c, y.z), "soil", 0.06f, 1f, 3f, true); Kerb(Circle(c, y.z), "trunk", 0.3f, 0.2f);
                PlayTower(On(c + new Vector2(-3f, 1f), 0.06f), 20f, "wood", "green", "yellow"); Swing(On(c + new Vector2(5.5f, -4f), 0.06f), 60f, "wood"); SeeSaw(On(c + new Vector2(-4f, -6.5f), 0.06f), 110f, "green"); Carousel(On(c + new Vector2(5f, 5f), 0.06f));
            }
            FindikFatma();
            // the small park above Dereboyu
            Patch(SecondPlay, "rubber2", 0.07f, 1f, 3f, true); Kerb(SecondPlay, "stone", 0.25f, 0.12f);
            PlayTower(On(new Vector2(-43.5f, 425.5f), 0.07f), 100f, "yellow", "red", "blue"); Swing(On(new Vector2(-37f, 424.2f), 0.07f), 15f, "red");
            ParkWalks(); ParkGate();
        }

        // ---- Fındık Fatma, after photos: the wooden play set with a yellow and a purple dome, a blue soft floor, oleanders, and the alley from Çevirmeci
        void FindikFatma()
        {
            Vector3 up = Vector3.up;
            Vector2 l2 = new Vector2(0.196f, -0.981f), f2 = new Vector2(0.981f, 0.196f), set = new Vector2(53.4f, 105f);   // l2: along the terrace, f2: towards the pitch
            Patch(FatmaPlay, "sand", 0.07f, 1f, 3f, true); Kerb(FatmaPlay, "stone", 0.3f, 0.12f);
            Vector2[] soft = new Vector2[28];   // the wavy blue soft floor
            for (int i = 0; i < soft.Length; i++) { float t = i * Mathf.PI * 2f / soft.Length, w = 1f + 0.06f * Mathf.Sin(t * 3f + 1f); soft[i] = set + f2 * 0.6f + l2 * Mathf.Cos(t) * 7.2f * w + f2 * Mathf.Sin(t) * 4.5f * w; }
            for (int i = 0; i < soft.Length; i++) { Vector3 o = On(set + f2 * 0.6f, 0.095f), p = On(soft[i], 0.095f), q = On(soft[(i + 1) % soft.Length], 0.095f); p.y = q.y = o.y; Flat(M("softblue", o, false), o, p, q, 3f); }
            PhotoSet(On(set, 0.08f), V(l2, 0f), V(f2, 0f));
            Swing(On(new Vector2(49.8f, 116f), 0.07f), 100f, "wood"); SeeSaw(On(new Vector2(58.6f, 92.6f), 0.07f), 15f, "yellow"); SeeSaw(On(new Vector2(55.2f, 117.4f), 0.07f), 100f, "purple");
            // west side: white oleanders in front of the houses; east side: black railing, benches, lamps
            for (float t = 0.02f; t < 1f; t += 0.085f) { Vector2 p = Vector2.Lerp(new Vector2(45.1f, 119f), new Vector2(51.5f, 87f), t) - f2 * 1.3f; if (t < 0.76f || t > 0.97f) Oleander(p, "white", R(0.8f, 1.15f)); }
            for (int i = 0; i < 4; i++) Oleander(new Vector2(52.8f + i * 2.6f, 85.8f + i * 0.45f), "white", R(0.8f, 1.1f));
            Vector2 r0 = new Vector2(62.8f, 89.4f), r1 = new Vector2(57.1f, 121f); float rl = (r1 - r0).magnitude; Vector2 rd = (r1 - r0) / rl;
            for (int part = 0; part < 2; part++)
            {
                float s0 = part == 0 ? 0f : 17.2f, s1 = part == 0 ? 14.4f : rl;   // gap: the steps down to the court
                Vector3 p = On(r0 + rd * s0, 0.1f), q = On(r0 + rd * s1, 0.1f); p.y = q.y = On(set, 0.1f).y;
                Bar("iron", p + up * 1.05f, q + up * 1.05f, 0.06f, true); Bar("iron", p + up * 0.5f, q + up * 0.5f, 0.05f, true); Bar("iron", p + up * 0.15f, q + up * 0.15f, 0.04f);
                int n = Mathf.RoundToInt((s1 - s0) / 0.3f); for (int i = 0; i <= n; i++) { Vector3 g = Vector3.Lerp(p, q, i / (float)n); Bar("iron", g, g + up * 1.1f, i % 6 == 0 ? 0.07f : 0.022f); }
            }
            foreach (float t in new[] { 3f, 7.5f, 21f, 25.5f }) { Vector2 p = r0 + rd * t - f2 * 0.75f; parkBenches.Add(new Vector4(p.x, p.y, Mathf.Atan2(f2.x, f2.y) * Mathf.Rad2Deg, 0f)); }
            Lamp(r0 + rd * 11f - f2 * 0.4f, -f2); Lamp(r0 + rd * 29f - f2 * 0.4f, -f2); Lamp(new Vector2(44f, 91.4f), l2);
            // assembly point sign
            Vector2 tp = r0 + rd * 13.6f - f2 * 0.4f; Vector3 tb = On(tp, 0.05f), tf = V(-f2, 0f);
            Bar("steel", tb, tb + up * 2.5f, 0.07f, true); OBox(M("green", tb, false), tb + up * 2.75f, V(l2, 0f) * 0.4f, up * 0.45f, tf * 0.03f);
            for (int s = -1; s <= 1; s += 2) for (int k = -1; k <= 1; k += 2) { Vector3 o = tb + up * 2.82f + tf * 0.04f; OBox(M("white", tb, false), o + V(l2, 0f) * s * 0.2f + up * k * 0.17f, V(l2, 0f) * 0.07f, up * 0.03f, tf * 0.01f); }
            OBox(M("white", tb, false), tb + up * 2.82f + tf * 0.04f, V(l2, 0f) * 0.07f, up * 0.1f, tf * 0.01f);
            signs.Add(new Sign { text = "TOPLANMA ALANI", p = tb + up * 2.4f + tf * 0.045f, yaw = Mathf.Atan2(-tf.x, -tf.z) * Mathf.Rad2Deg, w = 0.74f, h = 0.12f, c = Color.white });
            Court(); Entrance();
        }

        void Slide(string mat, Vector3 top, Vector3 dir, float len, int lanes, float ground)
        {
            Vector3 up = Vector3.up, side = Vector3.Cross(up, dir).normalized, s1 = top + dir * len; s1.y = ground + 0.28f; float w = lanes * 0.3f;
            Vector3 f = (s1 - top) * 0.5f, n = Vector3.Cross(f, side).normalized; if (n.y < 0f) n = -n; Vector3 mid = (top + s1) * 0.5f;
            OBox(M(mat, top, true), mid, side * w, n * 0.03f, f); OBox(M(mat, top, true), s1 + dir * 0.35f, side * w, up * 0.03f, dir * 0.37f);
            for (int i = 0; i <= lanes; i++) { Vector3 o = side * (i * 0.6f - w); OBox(M(mat, top, true), mid + o + n * 0.13f, side * 0.035f, n * 0.16f, f); OBox(M(mat, top, true), s1 + o + dir * 0.35f + up * 0.08f, side * 0.035f, up * 0.1f, dir * 0.37f); }
            for (int s = -1; s <= 1; s += 2) Bar(mat, top + side * s * w + up * 0.1f, top + side * s * w + up * 0.85f, 0.07f);
            Bar("steel", new Vector3(mid.x, ground, mid.z), mid, 0.08f);
        }

        /// <summary>L: to the left for someone who stands in front (at +F) and looks at it.</summary>
        void PhotoSet(Vector3 p, Vector3 L, Vector3 F)
        {
            Vector3 up = Vector3.up; const float D = 1.5f, S = 0.9f;
            Vector3 a = p + L * 2.4f, b = p - L * 2.4f;
            for (int t = 0; t < 2; t++)
            {
                Vector3 c = t == 0 ? a : b;
                for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) Bar("oldwood", c + L * x * S + F * z * S, c + L * x * S + F * z * S + up * 3.1f, 0.17f, true);
                OBox(M("oldwood", c, true), c + up * (D - 0.06f), L * S, up * 0.06f, F * S);
                Lathe(M(t == 0 ? "ochre" : "purple", c, false), c, new[] { new Vector2(1.2f, 2.9f), new Vector2(1.36f, 2.95f), new Vector2(1.34f, 3.15f), new Vector2(1.18f, 3.5f), new Vector2(0.85f, 3.8f), new Vector2(0.42f, 3.98f), new Vector2(0f, 4.03f) }, 12);
                for (int k = 0; k < 10; k++) { Vector3 d = Quaternion.AngleAxis(k * 36f, up) * F; OBox(M(t == 0 ? "ochre" : "purple", c, false), c + d * 1.2f + up * 3.4f, Vector3.Cross(up, d) * 0.12f, up * 0.12f, d * 0.12f); }   // the knobbly shell
                // yellow barriers at the back
                if (t == 0) for (int k = 0; k < 6; k++) Bar("yellow", c - F * S + L * (-0.75f + k * 0.3f) + up * D, c - F * S + L * (-0.75f + k * 0.3f) + up * (D + 0.85f), 0.045f);
                if (t == 0) Bar("yellow", c - F * S - L * S + up * (D + 0.85f), c - F * S + L * S + up * (D + 0.85f), 0.07f, true);
            }
            // bridge with yellow rails
            for (int i = 0; i < 12; i++) { float x = (i + 0.5f) / 12f, sag = 0.12f * 4f * x * (1f - x); OBox(M("oldwood", p, true), Vector3.Lerp(a - L * S, b + L * S, x) + up * (D - 0.05f - sag), L * 0.118f, up * 0.04f, F * 0.62f); }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 o = F * s * 0.66f; for (int k = 0; k < 2; k++) Bar("yellow", a - L * S + o + up * (D + 0.15f + k * 0.75f), b + L * S + o + up * (D + 0.15f + k * 0.75f), 0.06f, true);
                for (int i = 1; i < 12; i++) { Vector3 q = Vector3.Lerp(a - L * S, b + L * S, i / 12f) + o; Bar("yellow", q + up * (D + 0.15f), q + up * (D + 0.9f), 0.03f); }
            }
            // yellow tower: the wooden climbing board with grips, next to it purple steps, outside the purple spiral slide
            Vector3 r0 = a + L * 0.42f + F * 2.75f, r1 = a + L * 0.42f + F * S + up * D, rm = Vector3.Lerp(r0, r1, 0.42f) + F * 0.12f;
            Vector3[] rp = { r0, rm, r1 }; string[] grips = { "softblue", "yellow", "red", "green" };
            for (int i = 0; i < 2; i++)
            {
                Vector3 f = (rp[i + 1] - rp[i]) * 0.5f, n = Vector3.Cross(f, L).normalized; if (n.y < 0f) n = -n;
                for (int k = 0; k < 5; k++) OBox(M("oldwood", p, true), Vector3.Lerp(rp[i], rp[i + 1], (k + 0.5f) / 5f), L * 0.6f, n * 0.045f, f * 0.185f);
                for (int k = 0; k < 4; k++) OBox(M(grips[(k + i) % 4], p, false), Vector3.Lerp(rp[i], rp[i + 1], (k + 0.5f) / 4f) + L * (k % 2 == 0 ? 0.28f : -0.25f) + n * 0.08f, L * 0.08f, n * 0.05f, f.normalized * 0.06f);
            }
            for (int s = -1; s <= 1; s += 2) Bar("oldwood", a + L * (0.42f + s * 0.68f) + F * 2f, a + L * (0.42f + s * 0.68f) + F * 2f + up * (s < 0 ? 2.5f : 0.9f), 0.16f, true);
            for (int i = 0; i < 7; i++) OBox(M("purple", p, true), a - L * 0.6f + F * (S + 0.12f + i * 0.2f) + up * ((D - i * 0.21f) * 0.5f), L * 0.36f, up * ((D - i * 0.21f) * 0.5f), F * 0.11f);
            for (int s = -1; s <= 1; s += 2) Bar("yellow", a - L * (0.6f + s * 0.4f) + F * S + up * (D + 0.75f), a - L * (0.6f + s * 0.4f) + F * 2.3f + up * 0.75f, 0.055f);
            Vector3 sc = a + L * (S + 0.95f), pv = sc - L * 0.95f + up * (D + 0.02f); const int N = 12;
            for (int i = 1; i <= N + 1; i++)
            {
                float t = Mathf.Min(1f, i / (float)N), th = t * Mathf.PI, y = Mathf.Lerp(D, 0.62f, t);   // half a turn round the back, then straight on to the front
                Vector3 d = -L * Mathf.Cos(th) - F * Mathf.Sin(th), q = i <= N ? sc + d * 0.95f + up * y : pv + F * 2f - up * 0.36f, f = (q - pv) * 0.5f, sd = Vector3.Cross(up, f).normalized, m = (pv + q) * 0.5f;
                OBox(M("purple", p, true), m, sd * 0.34f, up * 0.035f, f * 1.06f); for (int s = -1; s <= 1; s += 2) OBox(M("purple", p, true), m + sd * s * 0.36f + up * 0.16f, sd * 0.035f, up * 0.19f, f * 1.08f);
                pv = q;
            }
            Bar("purple", sc, sc + up * 2.3f, 0.14f, true);
            // purple tower: wide double slide in front, stairs behind, two more slides to the side
            Vector3 fd = (F * 0.97f - L * 0.24f).normalized;
            Slide("yellow", b + F * S + up * D, fd, 2.5f, 2, p.y); Slide("yellow", b - L * S + F * 0.45f + up * D, (-L * 0.98f + F * 0.1f).normalized, 2.7f, 1, p.y); Slide("purple", b - L * S - F * 0.5f + up * D, (-L * 0.85f - F * 0.5f).normalized, 2.4f, 1, p.y);
            for (int i = 0; i < 7; i++) OBox(M("oldwood", p, true), b - F * (S + 0.12f + i * 0.24f) + up * (D - 0.1f - i * 0.21f), L * 0.45f, up * 0.05f, F * 0.13f);
            for (int s = -1; s <= 1; s += 2) { Bar("yellow", b - F * S + L * s * 0.5f + up * (D + 0.8f), b - F * 2.6f + L * s * 0.5f + up * 0.8f, 0.055f); Bar("oldwood", b - F * 2.6f + L * s * 0.5f, b - F * 2.6f + L * s * 0.5f + up * 1.1f, 0.12f, true); Bar("oldwood", b - F * 2.6f + L * s * 0.5f, b - F * S + L * s * 0.5f + up * (D - 0.1f), 0.1f); }
        }

        void Oleander(Vector2 p, string flower, float s)
        {
            Vector3 g = On(p, 0f), up = Vector3.up;
            for (int i = 0; i < 3; i++) Blob(i == 0 ? "leaf0" : "leaf2", g, g + new Vector3(R(-0.6f, 0.6f), 0.75f + i * 0.4f, R(-0.6f, 0.6f)) * s, R(0.85f, 1.1f) * s);
            for (int i = 0; i < 22; i++) { Vector3 d = new Vector3(R(-1f, 1f), R(-0.15f, 1f), R(-1f, 1f)).normalized; Box(M(flower, g, false), g + up * 1.1f * s + new Vector3(d.x * 1.2f, d.y * 1.05f, d.z * 1.2f) * s, Vector3.one * R(0.09f, 0.17f), R(0f, 90f)); }
        }

        /// <summary>The basketball court below, a running track around it.</summary>
        void Court()
        {
            const float A = 10.4f, B = 5.9f;
            float gy = Land(PitchC.x, PitchC.y); Vector3 u = V(PitchU, 0f), v = V(PitchV, 0f), c0 = V(PitchC, gy), up = Vector3.up, lu = up * 0.01f;
            Vector2[] outer = Stadium(PitchC, 18f, 8.7f);
            Patch(outer, "rubber", 0.07f, 1f, 3f, true); Kerb(outer, "stone", 0.25f, 0.1f); Slab("softblue", PitchC, A + 0.6f, B + 0.5f, gy + 0.1f);
            Part ln = M("line", c0, false); Vector3 l0 = c0 + up * 0.11f;
            OBox(ln, l0, v * B, lu, u * 0.03f);
            Vector2[] ring = Circle(PitchC, 1.6f); for (int i = 0; i < 16; i++) Bar("line", V(ring[i], gy + 0.11f), V(ring[(i + 1) % 16], gy + 0.11f), 0.05f);
            for (int s = -1; s <= 1; s += 2)
            {
                OBox(ln, l0 + v * s * B, v * 0.03f, lu, u * A); OBox(ln, l0 + u * s * A, v * B, lu, u * 0.03f);
                OBox(ln, l0 + u * s * (A - 4.6f), v * 1.8f, lu, u * 0.03f); for (int k = -1; k <= 1; k += 2) OBox(ln, l0 + u * s * (A - 2.3f) + v * k * 1.8f, v * 0.03f, lu, u * 2.3f);
                Vector3 h = l0 + u * s * (A - 1.2f);
                for (int i = 0; i < 14; i++) { float t0 = Mathf.PI * i / 14f, t1 = Mathf.PI * (i + 1) / 14f; Bar("line", h + v * Mathf.Cos(t0) * 5.2f - u * s * Mathf.Sin(t0) * 5.2f, h + v * Mathf.Cos(t1) * 5.2f - u * s * Mathf.Sin(t1) * 5.2f, 0.05f); }
                // hoop
                Vector3 post = c0 + u * s * (A + 0.35f), bd = c0 + u * s * (A - 0.75f) + up * 3.35f, rim = c0 + u * s * (A - 1.15f) + up * 3.05f;
                Bar("steel", post, post + up * 3.3f, 0.16f, true); Bar("steel", post + up * 3.2f, bd, 0.1f); Bar("steel", post + up * 2.3f, bd - up * 0.3f, 0.06f);
                OBox(M("white", c0, true), bd, v * 0.9f, up * 0.53f, u * 0.025f); for (int k = -1; k <= 1; k += 2) { OBox(M("red", c0, false), bd - up * 0.05f + v * k * 0.3f - u * s * 0.03f, v * 0.02f, up * 0.23f, u * 0.01f); OBox(M("red", c0, false), bd - up * (0.05f - k * 0.23f) - u * s * 0.03f, v * 0.3f, up * 0.02f, u * 0.01f); }
                for (int i = 0; i < 10; i++)
                {
                    Vector3 d0 = u * Mathf.Cos(i * 0.6283f) + v * Mathf.Sin(i * 0.6283f), d1 = u * Mathf.Cos((i + 1) * 0.6283f) + v * Mathf.Sin((i + 1) * 0.6283f);
                    Bar("red", rim + d0 * 0.23f, rim + d1 * 0.23f, 0.025f); Bar("white", rim + d0 * 0.23f, rim + d1 * 0.13f - up * 0.42f, 0.01f); Bar("white", rim + d1 * 0.23f, rim + d0 * 0.13f - up * 0.42f, 0.01f);
                }
                for (int lane = 0; lane < 2; lane++) OBox(ln, c0 + v * s * (7.1f + lane * 0.8f) + up * 0.085f, v * 0.03f, up * 0.005f, u * 9f);
            }
            // wire fence, open in the middle of both long sides
            Vector2[] fr = Rect(PitchC, PitchU, PitchV, A + 0.9f, B + 0.6f);
            for (int e = 0; e < 4; e++)
            {
                Vector3 a = V(fr[e], gy), b = V(fr[(e + 1) % 4], gy); float len = (b - a).magnitude; Vector3 d = (b - a) / len; bool longSide = len > 18f;
                for (int half = 0; half < 2; half++)
                {
                    Vector3 p = half == 0 ? a : a + d * (len * 0.5f + (longSide ? 1.2f : 0f)), q = half == 0 ? a + d * (len * 0.5f - (longSide ? 1.2f : 0f)) : b;
                    int n = Mathf.RoundToInt((q - p).magnitude / 2.4f);
                    for (int k = 0; k <= n; k++) Bar("green", Vector3.Lerp(p, q, k / (float)n), Vector3.Lerp(p, q, k / (float)n) + up * 3f, 0.07f);
                    for (int k = 0; k < 9; k++) Bar("green", p + up * (0.25f + k * 0.34f), q + up * (0.25f + k * 0.34f), k == 8 ? 0.06f : 0.018f);
                    for (float w = 0.4f; w < (q - p).magnitude; w += 0.4f) Bar("green", p + d * w + up * 0.2f, p + d * w + up * 2.95f, 0.014f);
                    fences.Add(new KeyValuePair<Vector3, Vector3>(p, q));
                }
            }
        }

        // the two houses at the alley, opposite the end of Gülistan Sokağı: north corner -> south corner of their street fronts
        static readonly Vector2 AlleyN0 = new Vector2(22.87f, 96.19f), AlleyN1 = new Vector2(24.93f, 86.64f), AlleyS0 = new Vector2(25.61f, 83.46f), AlleyS1 = new Vector2(28.08f, 71.76f), AlleyN2 = new Vector2(35.65f, 88.95f);
        string AlleyWall(Vector2[] h) { return Inside(new Vector2(29f, 92.5f), h) ? "wallBeige" : Inside(new Vector2(33f, 79f), h) ? "wallBrown" : null; }

        /// <summary>A box on a house front: s along the wall from o, y above the street, z out of the wall.</summary>
        void OnWall(string mat, Vector2 o, Vector2 d, float g, float s0, float s1, float y0, float y1, float z0, float z1, bool solid = false)
        {
            Vector2 n = new Vector2(d.y, -d.x); if (Vector2.Dot(n, new Vector2(21f, 84f) - o) < 0f) n = -n;
            Vector3 c = V(o + d * (s0 + s1) * 0.5f + n * (z0 + z1) * 0.5f, g + (y0 + y1) * 0.5f); OBox(M(mat, c, solid), c, V(d, 0f) * (s1 - s0) * 0.5f, Vector3.up * (y1 - y0) * 0.5f, V(n, 0f) * (z1 - z0) * 0.5f);
        }
        void BarredWindow(Vector2 o, Vector2 d, float g, float s0, float s1, float y0, float y1, int panes, string frame, string bars)
        {
            OnWall(frame, o, d, g, s0 - 0.08f, s1 + 0.08f, y0 - 0.08f, y1 + 0.08f, 0f, 0.09f); float w = (s1 - s0) / panes;
            for (int i = 0; i < panes; i++) OnWall(i % 2 == 0 ? "glass" : "curtain", o, d, g, s0 + i * w + 0.05f, s0 + (i + 1) * w - 0.05f, y0, y1, 0f, 0.11f);
            for (float s = s0; s <= s1 + 0.01f; s += 0.16f) OnWall(bars, o, d, g, s - 0.012f, s + 0.012f, y0 - 0.12f, y1 + 0.12f, 0.2f, 0.225f);
            for (int k = 0; k < 3; k++) { float y = Mathf.Lerp(y0 - 0.08f, y1 + 0.08f, k * 0.5f); OnWall(bars, o, d, g, s0 - 0.1f, s1 + 0.1f, y - 0.015f, y + 0.015f, 0.2f, 0.23f); }
        }

        /// <summary>Height above g of the first floor moulding over 4.2 m in the house at p: the ground floor front is covered up to there.</summary>
        float FloorLine(Vector2 p, float g)
        {
            House h = houses.Find(q => Inside(p, q.p)); if (h == null) return 4.2f;
            float hi = -1e9f, sum = 0f; foreach (Vector2 q in h.p) { float y = Land(q.x, q.y); hi = Mathf.Max(hi, y); sum += y; }
            float b = Mathf.Max(sum / h.p.Length, hi - 1.4f); while (b < g + 4.2f) b += 3.1f;
            return b - g;
        }
        void Entrance()
        {
            Vector2 d = (AlleyS1 - AlleyS0).normalized, e = (AlleyN0 - AlleyN1).normalized, al = (AlleyN2 - AlleyN1).normalized; Vector3 up = Vector3.up;
            // right of the alley: the brown house with the long barred window, the flag, the cellar window and the stairs to the door
            float g = Land(24.3f, 79f);
            OnWall("brown", AlleyS0, d, g, 0f, (AlleyS1 - AlleyS0).magnitude, -0.6f, FloorLine(new Vector2(33f, 79f), g), 0f, 0.05f, true);
            BarredWindow(AlleyS0, d, g, 1.2f, 6.4f, 2f, 3.5f, 4, "white", "iron"); BarredWindow(AlleyS0, d, g, 1.2f, 5.8f, 0.2f, 1.25f, 4, "trunk", "iron");
            OnWall("red", AlleyS0, d, g, 2.9f, 3.65f, 2.35f, 3.5f, 0.13f, 0.16f);
            for (int i = 0; i < 9; i++) { float t = (40f + i * 35f) * Mathf.Deg2Rad, s = 3.27f + Mathf.Cos(t) * 0.17f, y = 3.08f + Mathf.Sin(t) * 0.17f; OnWall("white", AlleyS0, d, g, s - 0.04f, s + 0.04f, y - 0.04f, y + 0.04f, 0.16f, 0.175f); }
            OnWall("white", AlleyS0, d, g, 3.32f, 3.42f, 3.03f, 3.13f, 0.16f, 0.175f);
            OnWall("glass", AlleyS0, d, g, 7.6f, 9.1f, 1.2f, 3.5f, 0f, 0.1f); OnWall("iron", AlleyS0, d, g, 7.5f, 9.2f, 3.5f, 3.6f, 0f, 0.5f); OnWall("iron", AlleyS0, d, g, 8.32f, 8.38f, 1.2f, 3.5f, 0.1f, 0.13f);
            for (int i = 0; i < 7; i++) OnWall("stone", AlleyS0, d, g, 7.5f, 9.2f, -0.4f, 1.19f - i * 0.17f, 0.05f + i * 0.22f, 0.28f + i * 0.22f, true);
            OnWall("white", AlleyS0, d, g, 7.1f, 7.25f, -0.2f, 4.2f, 0.05f, 0.18f);   // rain pipe
            // left: the beige house, window with bent bars, electricity cabinet at the corner, small balcony over the alley
            float h = Land(22.5f, 90f);
            OnWall("beige", AlleyN1, e, h, 0f, (AlleyN0 - AlleyN1).magnitude, -0.6f, FloorLine(new Vector2(29f, 92.5f), h), 0f, 0.05f, true);
            BarredWindow(AlleyN1, e, h, 2.6f, 4.2f, 1.6f, 3.3f, 2, "white", "white"); BarredWindow(AlleyN1, e, h, 6.2f, 7.8f, 1.6f, 3.3f, 2, "white", "white");
            OnWall("white", AlleyN1, e, h, 0.15f, 0.75f, 0.5f, 1.6f, 0.05f, 0.4f, true); OnWall("white", AlleyN1, e, h, 0.25f, 0.65f, -0.2f, 0.5f, 0.05f, 0.34f, true); OnWall("iron", AlleyN1, e, h, 0.95f, 1f, -0.2f, 3.9f, 0.05f, 0.1f);
            OnWall("white", AlleyN1, al, h, 0.2f, 1.7f, 2.9f, 3.9f, 0.05f, 0.75f); OnWall("iron", AlleyN1, al, h, 0.3f, 1.6f, 3.88f, 3.92f, 0.12f, 0.68f);
            Vector2 n1 = new Vector2(e.y, -e.x); if (n1.x > 0f) n1 = -n1; Oleander(AlleyN1 + e * 2.2f + n1 * 1.15f, "flower", 1.05f); Oleander(AlleyN1 + e * 4f + n1 * 1.05f, "flower", 0.85f);
            // street plates
            Vector3 sn = V(new Vector2(-Mathf.Abs(d.y), d.x * Mathf.Sign(d.y)), 0f).normalized; Vector2 pw = AlleyS0 + d * 5.2f; OnWall("red", AlleyS0, d, g, 4.6f, 5.8f, 3.75f, 4.1f, 0.05f, 0.09f);
            signs.Add(new Sign { text = "ÇEVİRMECİ SOKAĞI", p = V(pw, g + 3.93f) + sn * 0.11f, yaw = Mathf.Atan2(-sn.x, -sn.z) * Mathf.Rad2Deg, w = 1.1f, h = 0.2f, c = Color.white });
            // bollards along the kerb, the black railing on the other side
            for (int s = 0; s < 2; s++)
            {
                Vector2 a = s == 0 ? new Vector2(20.8f, 84f) : new Vector2(20.8f, 84f), b = s == 0 ? new Vector2(28f, 49.8f) : new Vector2(9.3f, 137.4f), r = (b - a).normalized, n = new Vector2(Mathf.Abs(r.y), -r.x * Mathf.Sign(r.y));
                for (float t = 2.6f; t < 13f; t += 2.4f) { Vector3 q = On(a + r * t + n * 2.95f, 0f); Bar("iron", q, q + up * 0.75f, 0.13f, true); Bar("white", q + up * 0.5f, q + up * 0.58f, 0.14f); Bar("iron", q + up * 0.75f, q + up * 0.85f, 0.09f); }
            }
            Vector3 k0 = On(new Vector2(17.6f, 80.8f), 0f), k1 = On(new Vector2(18.5f, 76.6f), 0f); for (int k = 0; k < 2; k++) Bar("iron", k0 + up * (0.5f + k * 0.5f), k1 + up * (0.5f + k * 0.5f), 0.06f, true); for (int k = 0; k < 5; k++) { Vector3 q = Vector3.Lerp(k0, k1, k / 4f); Bar("iron", q, q + up, 0.06f); }
            // the name board where the alley opens into the park
            Vector3 bp = On(new Vector2(40.6f, 90.4f), 0f), bf = -V(al, 0f), bt = Vector3.Cross(up, bf);
            for (int s = -1; s <= 1; s += 2) Bar("oldwood", bp + bt * s * 1.5f, bp + bt * s * 1.5f + up * 2.3f, 0.13f, true); OBox(M("green", bp, false), bp + up * 1.9f, bt * 1.5f, up * 0.35f, bf * 0.04f);
            signs.Add(new Sign { text = "FINDIK FATMA ÇOCUK PARKI", p = bp + up * 1.9f + bf * 0.06f, yaw = Mathf.Atan2(-bf.x, -bf.z) * Mathf.Rad2Deg, w = 2.8f, h = 0.36f, c = Color.white });
        }
        static Vector2[] Stadium(Vector2 c, float a, float b)
        {
            List<Vector2> p = new List<Vector2>();
            for (int s = 0; s < 2; s++) for (int i = 0; i <= 8; i++) { float t = (s * 180f + i * 22.5f) * Mathf.Deg2Rad; p.Add(c + PitchU * ((s == 0 ? 1f : -1f) * (a - b)) + (PitchV * Mathf.Cos(t) + PitchU * Mathf.Sin(t)) * b); }
            return p.ToArray();
        }
        void Slab(string mat, Vector2 c, float a, float b, float y)
        {
            Vector2[] r = Rect(c, PitchU, PitchV, a, b); Part m = M(mat, V(c, y), true); Flat(m, V(r[0], y), V(r[1], y), V(r[2], y), 2f); Flat(m, V(r[0], y), V(r[2], y), V(r[3], y), 2f);
        }

        // ---------------------------------------------------------------- play equipment
        void PlayTower(Vector3 p, float yaw, string post, string roof, string slide)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f); Vector3 X = q * Vector3.right, Z = q * Vector3.forward, up = Vector3.up;
            for (int t = 0; t < 2; t++)
            {
                Vector3 c = p + X * (t * 4.2f);
                for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Bar(post, c + X * a + Z * b, c + X * a + Z * b + up * 3.3f, 0.13f, true);
                OBox(M("wood", c, true), c + up * 1.5f, X * 1.05f, up * 0.06f, Z * 1.05f);
                Lathe(M(t == 0 ? roof : slide, c, false), c, new[] { new Vector2(1.75f, 3.2f), new Vector2(0f, 4.5f) }, 4, 0.785f - yaw * Mathf.Deg2Rad);
                // slide with side walls
                Vector3 s0 = c + Z * 1.05f + up * 1.56f, s1 = c + Z * 4f + up * 0.3f, mid = (s0 + s1) * 0.5f, f = (s1 - s0) * 0.5f, n = Vector3.Cross(f, X).normalized; if (n.y < 0f) n = -n;
                string sc = t == 0 ? slide : roof;
                OBox(M(sc, c, true), mid, X * 0.42f, n * 0.03f, f); for (int s = -1; s <= 1; s += 2) OBox(M(sc, c, true), mid + X * s * 0.44f + n * 0.14f, X * 0.03f, n * 0.17f, f);
                OBox(M(sc, c, true), s1 + Z * 0.35f, X * 0.42f, up * 0.03f, Z * 0.35f);
            }
            // climbing ramp with rungs, the bridge between the towers, coloured panels
            Vector3 r0 = p - Z * 2.7f, r1 = p - Z * 1.05f + up * 1.55f, rf = (r1 - r0) * 0.5f, rn = Vector3.Cross(rf, X).normalized; if (rn.y < 0f) rn = -rn;
            OBox(M("wood", p, true), (r0 + r1) * 0.5f, X * 0.55f, rn * 0.04f, rf); for (int i = 1; i < 6; i++) OBox(M(post, p, false), Vector3.Lerp(r0, r1, i / 6f) + rn * 0.05f, X * 0.55f, rn * 0.03f, rf.normalized * 0.04f);
            Vector3 b0 = p + X * 2.1f; OBox(M("wood", p, true), b0 + up * 1.48f, X * 1.1f, up * 0.05f, Z * 0.6f);
            for (int s = -1; s <= 1; s += 2) { for (int k = 0; k < 3; k++) Bar(roof, b0 - X * 1.1f + Z * s * 0.6f + up * (1.75f + k * 0.28f), b0 + X * 1.1f + Z * s * 0.6f + up * (1.75f + k * 0.28f), 0.05f, true); }
            OBox(M(slide, p, true), p - X * 1.02f + up * 1.95f, X * 0.03f, up * 0.4f, Z * 0.9f); OBox(M(roof, p, true), p + X * 5.22f + up * 1.95f, X * 0.03f, up * 0.4f, Z * 0.9f); OBox(M(slide, p, true), p + X * 4.2f - Z * 1.02f + up * 1.95f, X * 0.9f, up * 0.4f, Z * 0.03f);
        }
        void Swing(Vector3 p, float yaw, string mat)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f); Vector3 X = q * Vector3.right, Z = q * Vector3.forward, up = Vector3.up;
            for (int s = -1; s <= 1; s += 2) for (int k = -1; k <= 1; k += 2) Bar(mat, p + X * s * 2f + Z * k * 1.1f, p + X * s * 1.8f + up * 2.5f, 0.1f, true);
            Bar(mat, p - X * 1.9f + up * 2.5f, p + X * 1.9f + up * 2.5f, 0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 seat = p + X * s * 0.85f + up * 0.55f + Z * (s * 0.25f); OBox(M("iron", p, false), seat, X * 0.26f, up * 0.025f, Z * 0.11f);
                for (int k = -1; k <= 1; k += 2) Bar("steel", seat + X * k * 0.24f, p + X * (s * 0.85f + k * 0.24f) + up * 2.5f, 0.02f);
            }
        }
        void SeeSaw(Vector3 p, float yaw, string mat)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f), tilt = q * Quaternion.Euler(13f, 0f, 0f); Vector3 X = q * Vector3.right, Z = tilt * Vector3.forward, up = Vector3.up, n = tilt * up;
            Bar("steel", p, p + up * 0.55f, 0.2f, true); OBox(M(mat, p, true), p + up * 0.6f, X * 0.12f, n * 0.05f, Z * 1.6f);
            for (int s = -1; s <= 1; s += 2) { OBox(M("yellow", p, false), p + up * 0.6f + Z * s * 1.4f + n * 0.07f, X * 0.2f, n * 0.03f, Z * 0.2f); Bar("steel", p + up * 0.6f + Z * s * 1.05f, p + up * 0.6f + Z * s * 1.05f + n * 0.4f, 0.04f); Bar("steel", p + up * 0.6f + Z * s * 1.05f + n * 0.4f - X * 0.2f, p + up * 0.6f + Z * s * 1.05f + n * 0.4f + X * 0.2f, 0.04f); }
        }
        void Carousel(Vector3 p)
        {
            Lathe(M("blue", p, true), p, new[] { new Vector2(1.35f, 0.18f), new Vector2(1.35f, 0.28f), new Vector2(0f, 0.28f) }, 14); Bar("steel", p, p + Vector3.up * 0.95f, 0.12f);
            Lathe(M("red", p, false), p, new[] { new Vector2(0.45f, 0.85f), new Vector2(0.45f, 0.9f), new Vector2(0f, 0.92f) }, 12);
            for (int i = 0; i < 6; i++) { Vector3 d = Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward; Bar("yellow", p + d * 1.2f + Vector3.up * 0.28f, p + d * 1.2f + Vector3.up * 0.8f, 0.05f); Bar("yellow", p + d * 1.2f + Vector3.up * 0.8f, p + d * 0.4f + Vector3.up * 0.88f, 0.05f); }
        }

        // ---------------------------------------------------------------- Yıldız Parkı
        void Pond(int i)
        {
            Vector2[] r = ponds[i]; float y = pondLevel[i]; Vector2 c = Centre(r); float area = 0f; for (int a = 0, b = r.Length - 1; a < r.Length; b = a++) area += Cross(r[b], r[a]); area = Mathf.Abs(area) * 0.5f;
            Patch(r, "water", 0f, area > 500f ? 0.8f : 0.5f, 8f, false, y, 0.12f); Kerb(r, "stone", 1.1f, 0.24f, y + 0.02f);
            if (area < 60f || !Inside(c, r)) { if (area < 60f) return; foreach (Vector2 q in r) { Vector2 m = Vector2.Lerp(q, c, 0.35f); if (Inside(m, r) && EdgeDist(m, r) > 5f) { c = m; break; } } }
            Vector3 p = V(c, y), up = Vector3.up;
            if (EdgeDist(c, r) < 4f) return;
            // fountain: a stone bowl and arcs of water
            Lathe(M("stone", p, true), p, new[] { new Vector2(1.5f, -1f), new Vector2(1.4f, 0.25f), new Vector2(0.4f, 0.3f), new Vector2(0.25f, 1f), new Vector2(0.8f, 1.15f), new Vector2(0f, 1.1f) }, 12);
            for (int k = 0; k < 10; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 36f, 0f) * Vector3.forward, a = p + up * 1.1f;
                for (int s = 1; s <= 7; s++) { float t = s / 7f; Vector3 b = p + d * (2.6f * t) + up * (1.1f + 5.2f * t - 6.3f * t * t); Bar("white", a, b, 0.05f * (1f - t * 0.5f)); a = b; }
            }
            Bar("white", p + up, p + up * 4.2f, 0.07f);
            for (int k = 0; k < (area > 2000f ? 5 : 3); k++) duckHome.Add(new Vector4(c.x, y, c.y, Mathf.Min(12f, EdgeDist(c, r) - 1.5f)));
            if (area < 2000f) return;
            // duck house on a raft
            Vector2 h = c; float far = 0f; for (int k = 0; k < r.Length; k++) { Vector2 m = Vector2.Lerp(r[k], c, 0.4f); float d = (m - c).magnitude; if (Inside(m, r) && EdgeDist(m, r) > 3f && d > far) { far = d; h = m; } }
            if (far > 5f)
            {
                Vector3 w = V(h, y); Box(M("wood", w, false), w + up * 0.12f, new Vector3(2.4f, 0.2f, 2.4f), 30f); Box(M("cream", w, false), w + up * 0.7f, new Vector3(1.2f, 1f, 1.2f), 30f); Lathe(M("tile", w, false), w, new[] { new Vector2(1.15f, 1.2f), new Vector2(0f, 1.95f) }, 4, 0.785f - 0.5236f); Box(M("iron", w, false), w + up * 0.5f + Quaternion.Euler(0f, 30f, 0f) * Vector3.forward * 0.6f, new Vector3(0.4f, 0.5f, 0.05f), 30f);
            }
            if (bridged) return; bridged = true;
            // rope bridge across the narrowest clear line through the pond
            Vector2 b0 = Vector2.zero, b1 = Vector2.zero; float bl = 1e9f;
            for (int k = 0; k < 18; k++)
            {
                Vector2 dir = new Vector2(Mathf.Cos(k * 10f * Mathf.Deg2Rad), Mathf.Sin(k * 10f * Mathf.Deg2Rad)), o = Vector2.Lerp(c, h, 0.5f) + (c - h) * 0.9f;
                if (!Inside(o, r)) o = c + (c - h).normalized * 4f;
                float a = 0f, b = 0f; while (Inside(o + dir * a, r) && a < 60f) a += 0.5f; while (Inside(o - dir * b, r) && b < 60f) b += 0.5f;
                if (a + b < bl && a + b > 14f) { bl = a + b; b0 = o + dir * (a + 1.5f); b1 = o - dir * (b + 1.5f); }
            }
            if (bl > 70f) return;
            Vector3 e0 = On(b0, 0.15f), e1 = On(b1, 0.15f), side = Vector3.Cross(up, (e1 - e0).normalized).normalized, pv = e0, ph = e0 + up * 1.1f; int N = Mathf.CeilToInt(bl / 1.2f);
            float hang = Mathf.Max(0f, Mathf.Min(e0.y, e1.y) - (y + 0.7f));
            for (int s = 1; s <= N; s++)
            {
                float t = s / (float)N; Vector3 q = Vector3.Lerp(e0, e1, t) - up * Mathf.Min(hang, bl * 0.035f) * 4f * t * (1f - t), g = (q - pv) * 0.5f;
                OBox(M("wood", e0, true), (q + pv) * 0.5f, side * 0.85f, up * 0.05f, g * 0.94f);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 o = side * k * 0.85f, rail = q + up * (1.0f + 0.25f * Mathf.Abs(2f * t - 1f));
                    Bar("trunk", ph + o, rail + o, 0.05f); if (s % 2 == 0) Bar("trunk", q + o, rail + o, 0.03f);
                }
                ph = q + up * (1.0f + 0.25f * Mathf.Abs(2f * t - 1f)); pv = q;
            }
            fences.Add(new KeyValuePair<Vector3, Vector3>(e0 + side * 0.9f, e1 + side * 0.9f)); fences.Add(new KeyValuePair<Vector3, Vector3>(e0 - side * 0.9f, e1 - side * 0.9f));
            foreach (Vector3 e in new[] { e0, e1 }) for (int k = -1; k <= 1; k += 2) Bar("wood", e + side * k * 0.95f - up * 0.5f, e + side * k * 0.95f + up * 1.9f, 0.22f, true);
            Debug.Log("[Ortakoy] rope bridge " + e0 + " -> " + e1);
        }
        bool bridged; readonly List<Vector4> duckHome = new List<Vector4>();

        readonly List<Vector4> parkBenches = new List<Vector4>();
        void ParkWalks()
        {
            string[] petals = { "red", "yellow", "flower", "white", "gold" }; int max = GInput.Mobile ? 18 : 44;
            foreach (Road r in roads)
            {
                if (r.kind < 3 || r.kind == 5 || yildiz.Count == 0 || !InYildiz(r.p[0]) || !InYildiz(r.p[r.p.Length - 1])) continue;
                float acc = 12f; int turn = 0;
                for (int i = 1; i < r.p.Length; i++)
                {
                    Vector2 d = r.p[i] - r.p[i - 1]; float len = d.magnitude; if (len < 0.5f) continue; d /= len; Vector2 n = new Vector2(d.y, -d.x);
                    for (float t = 0f; t < len; t += 2f)
                    {
                        acc += 2f; if (acc < 19f) continue;
                        float s = turn % 4 < 2 ? 1f : -1f; Vector2 p = r.p[i - 1] + d * t + n * s * (r.w * 0.5f + 1.1f);
                        if (Occupied(p, 0.4f)) continue;
                        acc = 0f; turn++;
                        if (turn % 2 == 0) { if (parkBenches.Count < max) parkBenches.Add(new Vector4(p.x, p.y, Mathf.Atan2(n.x * s, n.y * s) * Mathf.Rad2Deg, 0f)); continue; }
                        Vector3 g = On(p + n * s * 0.5f, 0.05f), a = V(d, 0f), b = V(n, 0f); string col = petals[rnd.Next(petals.Length)], col2 = petals[rnd.Next(petals.Length)];
                        OBox(M("soil", g, false), g, a * 2.3f, Vector3.up * 0.12f, b * 0.75f);
                        for (int f = 0; f < 22; f++) { Vector3 q = g + a * R(-2.1f, 2.1f) + b * R(-0.6f, 0.6f) + Vector3.up * 0.12f; Bar("leaf1", q, q + Vector3.up * 0.2f, 0.07f); Box(M(f % 3 == 0 ? col2 : col, g, false), q + Vector3.up * 0.24f, Vector3.one * R(0.1f, 0.17f), R(0f, 90f)); }
                    }
                }
            }
        }
        bool InYildiz(Vector2 p) { foreach (Vector2[] r in yildiz) if (Inside(p, r)) return true; return false; }

        /// <summary>The gate stands where a park path comes closest to the streets of the quarter.</summary>
        void ParkGate()
        {
            Vector2 best = Vector2.zero, dir = Vector2.up; float bs = 1e9f;
            foreach (Road r in roads)
            {
                if (r.kind < 3 || r.kind == 5) continue;
                for (int e = 0; e < 2; e++)
                {
                    Vector2 p = e == 0 ? r.p[0] : r.p[r.p.Length - 1], q = e == 0 ? r.p[1] : r.p[r.p.Length - 2];
                    if (!InYildiz(q) || (p - q).sqrMagnitude < 1f) continue;
                    float d = 1e9f; foreach (Seg s in segs) if (s.r != r && Carriageway(s.r)) d = Mathf.Min(d, Dist(p, s.a, s.b) - s.r.w * 0.5f);
                    float sc = d * 6f + (p - SpawnXZ).magnitude * 0.1f;
                    if (sc < bs) { bs = sc; dir = (q - p).normalized; best = p + dir * 4f; }
                }
            }
            if (bs > 1e8f) return;
            Vector3 b = On(best, 0f), f = V(-dir, 0f), t = Vector3.Cross(Vector3.up, f), up = Vector3.up;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = b + t * s * 3.6f; c.y = Land(c.x, c.z);
                OBox(M("cream", b, true), c + up * 2f, t * 0.55f, up * 2.2f, f * 0.55f); OBox(M("white", b, false), c + up * 4.3f, t * 0.7f, up * 0.14f, f * 0.7f); Lathe(M("lead", b, false), c, new[] { new Vector2(0.55f, 4.4f), new Vector2(0.4f, 4.8f), new Vector2(0f, 5.2f) }, 10);
            }
            OBox(M("iron", b, false), b + up * 4.1f, t * 3.1f, up * 0.42f, f * 0.06f);
            signs.Add(new Sign { text = "YILDIZ PARKI", p = b + up * 4.1f + f * 0.09f, yaw = Mathf.Atan2(-f.x, -f.z) * Mathf.Rad2Deg, w = 5.4f, h = 0.6f, c = new Color(1f, 0.88f, 0.55f) });
            Debug.Log("[Ortakoy] park gate " + b);
        }

        /// <summary>Çadır and Malta köşkü: cream walls, tall arched windows in white frames, cornice and balustrade, a terrace around.</summary>
        void Kosk(House h)
        {
            int n = h.p.Length; float hi = -1e9f, lo = 1e9f; foreach (Vector2 q in h.p) { float y = Land(q.x, q.y); hi = Mathf.Max(hi, y); lo = Mathf.Min(lo, y); }
            Vector2 cen = Centre(h.p); Vector3 c = V(cen, 0f), up = Vector3.up; float bas = hi + 0.35f, fl = 4.3f, top = bas + fl * h.floors + 0.3f; int door = 0; float dl = 0f;
            for (int i = 0; i < n; i++) { float l = (h.p[(i + 1) % n] - h.p[i]).magnitude; if (l > dl) { dl = l; door = i; } }
            for (int i = 0; i < n; i++)
            {
                Vector2 a = h.p[i], b = h.p[(i + 1) % n]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); Vector3 on = V(o, 0f), t = V(d, 0f);
                Quad(M("cream", c, true), V(a, lo - 1f), V(b, lo - 1f), V(b, top), V(a, top), Vector2.zero, Vector2.one, on);
                foreach (float y in new[] { bas, bas + fl, top - 0.1f }) OBox(M("white", c, false), V((a + b) * 0.5f + o * 0.1f, y), t * (len * 0.5f + 0.15f), up * 0.14f, on * 0.18f);
                OBox(M("pink", c, false), V((a + b) * 0.5f + o * 0.04f, bas + 0.45f), t * len * 0.5f, up * 0.35f, on * 0.05f);
                int bays = Mathf.FloorToInt(len / 2.7f);
                for (int f = 0; f < h.floors; f++) for (int k = 0; k < bays; k++)
                {
                    Vector3 w = V(a + d * (len * (k + 0.5f) / bays), bas + f * fl); bool dr = i == door && f == 0 && k == bays / 2;
                    float w0 = dr ? 0.1f : 0.95f, w1 = 2.75f;
                    OBox(M("white", c, false), w + up * (w0 + w1) * 0.5f, t * 0.82f, up * (w1 - w0) * 0.5f + up * 0.08f, on * 0.07f); OBox(M(dr ? "wood" : "glass", c, false), w + up * (w0 + w1) * 0.5f, t * 0.6f, up * (w1 - w0) * 0.5f, on * 0.12f);
                    Arch(M("white", c, false), w + up * w1 + on * 0.08f, t, up, on, 0.82f); Arch(M("glass", c, false), w + up * w1 + on * 0.13f, t, up, on, 0.6f); OBox(M("white", c, false), w + up * (w0 + w1) * 0.5f, t * 0.035f, up * (w1 - w0) * 0.5f, on * 0.14f);
                }
                for (float s = 0.25f; s < len; s += 0.5f) Lathe(M("white", c, false), V(a + d * s, top), new[] { new Vector2(0.07f, 0f), new Vector2(0.11f, 0.22f), new Vector2(0.06f, 0.6f) }, 5);
                OBox(M("white", c, false), V((a + b) * 0.5f, top + 0.65f), t * len * 0.5f, up * 0.06f, on * 0.14f);
            }
            Roof(h, top, c, cen, 5);
            // terrace with steps down to the lawn
            Vector2[] ter = new Vector2[n]; for (int i = 0; i < n; i++) ter[i] = cen + (h.p[i] - cen) * (1f + 3.2f / Mathf.Max(4f, (h.p[i] - cen).magnitude));
            for (int i = 0; i < n; i++) Flat(M("pave", c, true), V(cen, bas - 0.05f), V(ter[i], bas - 0.05f), V(ter[(i + 1) % n], bas - 0.05f), 2.5f);
            for (int i = 0; i < n; i++) { Vector2 a = ter[i], b = ter[(i + 1) % n], d = (b - a).normalized; Quad(M("stone", c, true), V(a, lo - 1f), V(b, lo - 1f), V(b, bas - 0.05f), V(a, bas - 0.05f), Vector2.zero, Vector2.one, V(new Vector2(d.y, -d.x), 0f)); }
            Vector2 m0 = (ter[door] + ter[(door + 1) % n]) * 0.5f, dd = (ter[(door + 1) % n] - ter[door]).normalized, od = new Vector2(dd.y, -dd.x);
            float drop = bas - Land(m0.x + od.x * 3f, m0.y + od.y * 3f); int steps = Mathf.Clamp(Mathf.CeilToInt(drop / 0.17f), 1, 24);
            for (int k = 0; k < steps; k++) OBox(M("stone", c, true), V(m0 + od * (0.18f + k * 0.34f), bas - 0.05f - (k + 1) * 0.17f - 0.4f), V(dd * 1.8f, 0f), up * 0.5f, V(od * 0.2f, 0f));
            Vector2 fr = (h.p[door] + h.p[(door + 1) % n]) * 0.5f; Vector3 fo = V(od, 0f);
            if (h.name != "") signs.Add(new Sign { text = h.name.ToUpper(new System.Globalization.CultureInfo("tr-TR")), p = V(fr, bas + fl - 0.42f) + fo * 0.2f, yaw = Mathf.Atan2(-fo.x, -fo.z) * Mathf.Rad2Deg, w = 3.4f, h = 0.36f, c = new Color(0.35f, 0.22f, 0.12f) });
        }

        // ---------------------------------------------------------------- Teşrifatçı Hacı Mahmut Camii
        void Tesrifatci()
        {
            House f = houses.Find(q => q.name == TesrifatciName);
            if (f == null) return;
            Vector3 a = new Vector3(0.555f, 0f, -0.832f), b = new Vector3(0.833f, 0f, 0.553f), up = Vector3.up;   // a: towards the mihrab, -a: the entrance
            Vector2 c2 = Centre(f.p); float hi = -1e9f, lo = 1e9f; foreach (Vector2 q in f.p) { float y = Land(q.x, q.y); hi = Mathf.Max(hi, y); lo = Mathf.Min(lo, y); }
            float g = hi + 1.1f; Vector3 c = V(c2, g), k0 = V(c2, 0f), h = c + a * 4.4f;
            Part cr = M("cream", k0, true), wh = M("white", k0, false), gl = M("glass", k0, false), ld = M("lead", k0, false), gd = M("gold", k0, false), st2 = M("stone", k0, true);
            const float W = 9.3f, H = 9.5f;
            OBox(st2, c + up * ((lo - 2f - g) * 0.5f), a * 14.4f, up * ((g - lo + 2f) * 0.5f), b * 10.1f);   // the terrace it stands on
            OBox(cr, h + up * H * 0.5f, a * W, up * H * 0.5f, b * W);
            Vector3[] n4 = { a, -a, b, -b };
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = n4[i], t = Vector3.Cross(up, n), w = h + n * W;
                OBox(wh, w + up * H, t * (W + 0.35f), up * 0.28f, n * 0.35f); OBox(wh, w + up * 4.3f, t * W, up * 0.12f, n * 0.14f);
                // the great arch full of windows
                Arch(wh, w + up * 5.2f + n * 0.05f, t, up, n, 5.4f); Arch(cr, w + up * 5.2f + n * 0.1f, t, up, n, 4.9f);
                for (int r = 0; r < 3; r++) for (int s = -3; s <= 3; s++)
                {
                    float x = s * 1.3f, y = 5.4f + r * 1.5f; if (x * x + (y + 0.6f - 5.2f) * (y + 0.6f - 5.2f) > 4.5f * 4.5f) continue;
                    OBox(wh, w + t * x + up * (y + 0.45f), t * 0.45f, up * 0.55f, n * 0.14f); OBox(gl, w + t * x + up * (y + 0.4f), t * 0.32f, up * 0.42f, n * 0.2f); Arch(gl, w + t * x + up * (y + 0.82f) + n * 0.21f, t, up, n, 0.32f);
                }
                if (i != 1) for (int s = -2; s <= 2; s++)
                {
                    Vector3 q = w + t * s * 3.3f + up * 2.2f; OBox(wh, q, t * 0.85f, up * 1.35f, n * 0.1f); OBox(gl, q, t * 0.62f, up * 1.12f, n * 0.16f);
                    for (int z = -1; z <= 1; z++) OBox(M("iron", k0, false), q + t * z * 0.3f, t * 0.02f, up * 1.1f, n * 0.19f);
                }
                // half dome over each side, small dome on each corner tower
                Vector3 hd = h + n * 5.1f; Lathe(cr, hd, new[] { new Vector2(4.9f, H), new Vector2(4.9f, H + 1.1f) }, 20); Lathe(ld, hd, Dome(4.8f, 3.1f, H + 1.1f), 20);
                for (int s = 0; s < 9; s++) { float an = (s - 4) * 20f; Vector3 o = Quaternion.AngleAxis(an, up) * n; OBox(gl, hd + o * 4.9f + up * (H + 0.55f), Vector3.Cross(up, o) * 0.28f, up * 0.36f, o * 0.06f); }
                Vector3 co = h + (i < 2 ? n * (W - 1.3f) + b * (W - 1.3f) : -b * (W - 1.3f) + (i == 2 ? a : -a) * (W - 1.3f));
                OBox(cr, co + up * (H + 1.2f), a * 1.2f, up * 1.2f, b * 1.2f); Lathe(ld, co, Dome(1.35f, 1.3f, H + 2.4f), 12); Lathe(gd, co, new[] { new Vector2(0.06f, H + 3.6f), new Vector2(0.12f, H + 3.9f), new Vector2(0f, H + 4.5f) }, 6);
            }
            // drum with a ring of windows, then the main dome
            Lathe(cr, h, new[] { new Vector2(6.6f, H), new Vector2(6.5f, H + 4.2f), new Vector2(6.8f, H + 4.3f), new Vector2(6.8f, H + 4.6f), new Vector2(6.2f, H + 4.6f) }, 28);
            for (int s = 0; s < 22; s++) { Vector3 o = Quaternion.AngleAxis(s * 360f / 22f, up) * a, t = Vector3.Cross(up, o); OBox(gl, h + o * 6.5f + up * (H + 3.3f), t * 0.34f, up * 0.55f, o * 0.08f); Arch(gl, h + o * 6.59f + up * (H + 3.85f), t, up, o, 0.34f); OBox(wh, h + Quaternion.AngleAxis(8.2f, up) * o * 6.6f + up * (H + 3.4f), Quaternion.AngleAxis(8.2f, up) * t * 0.16f, up * 0.8f, Quaternion.AngleAxis(8.2f, up) * o * 0.18f); }
            Lathe(ld, h, Dome(6.5f, 5f, H + 4.6f), 28);
            Lathe(gd, h, new[] { new Vector2(0.1f, H + 9.5f), new Vector2(0.35f, H + 10.2f), new Vector2(0.08f, H + 10.7f), new Vector2(0.2f, H + 11.1f), new Vector2(0f, H + 12f) }, 10);
            // portico: five arches under five little domes
            Vector3 pc = c - a * 9.7f;
            OBox(cr, pc + up * 5.5f, a * 4.2f, up * 0.75f, b * 9.6f); OBox(wh, pc + up * 6.3f, a * 4.4f, up * 0.12f, b * 9.8f);
            for (int s = 0; s < 5; s++) { Vector3 q = pc + b * ((s - 2) * 3.75f); Lathe(cr, q, new[] { new Vector2(1.6f, 6.3f), new Vector2(1.6f, 6.8f) }, 14); Lathe(ld, q, Dome(1.55f, 1.35f, 6.8f), 14); Lathe(gd, q, new[] { new Vector2(0.05f, 8.1f), new Vector2(0.1f, 8.3f), new Vector2(0f, 8.7f) }, 6); }
            for (int s = 0; s < 6; s++)
            {
                Vector3 q = pc - a * 3.9f + b * ((s - 2.5f) * 3.75f);
                Lathe(M("white", k0, true), q, new[] { new Vector2(0.34f, 0f), new Vector2(0.34f, 0.25f), new Vector2(0.22f, 0.35f), new Vector2(0.2f, 3f), new Vector2(0.38f, 3.4f), new Vector2(0.38f, 3.6f) }, 10);
                if (s == 5) continue;
                // spandrels above each pointed arch
                Vector3 mid = q + b * 1.875f; const int N = 8;
                for (int z = 0; z < N; z++)
                {
                    float x0 = -1.875f + 3.75f * z / N, x1 = -1.875f + 3.75f * (z + 1) / N; System.Func<float, float> ar = x => 3.5f + 1.35f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x) / 1.6f, 2f)));
                    foreach (float o in new[] { -0.22f, 0.22f }) Quad(cr, mid + b * x0 + a * o + up * ar(x0), mid + b * x1 + a * o + up * ar(x1), mid + b * x1 + a * o + up * 4.95f, mid + b * x0 + a * o + up * 4.95f, Vector2.zero, Vector2.one, a * o);
                    Quad(wh, mid + b * x0 - a * 0.22f + up * ar(x0), mid + b * x1 - a * 0.22f + up * ar(x1), mid + b * x1 + a * 0.22f + up * ar(x1), mid + b * x0 + a * 0.22f + up * ar(x0), Vector2.zero, Vector2.one, -up);
                }
            }
            // carved door, inscription, windows under the portico
            Vector3 dw = h - a * W; OBox(wh, dw + up * 2.3f, b * 1.7f, up * 2.3f, a * 0.16f); OBox(M("wood", k0, false), dw + up * 1.6f, b * 1f, up * 1.6f, a * 0.24f); OBox(M("green", k0, false), dw + up * 3.8f, b * 1.3f, up * 0.35f, a * 0.2f);
            for (int s = -2; s <= 2; s++) if (s != 0) { Vector3 q = dw + b * s * 3.4f + up * 2f; OBox(wh, q, b * 0.85f, up * 1.3f, a * 0.1f); OBox(gl, q, b * 0.62f, up * 1.07f, a * 0.16f); }
            // the wide stair down to the street
            Vector3 sf = c - a * 14.4f; float drop = g - Land(sf.x - a.x * 4f, sf.z - a.z * 4f); int steps = Mathf.Clamp(Mathf.CeilToInt(drop / 0.17f), 2, 26);
            for (int s = 0; s < steps; s++) OBox(st2, sf - a * (0.17f + s * 0.34f) - up * ((s + 1) * 0.17f + 0.5f), a * 0.19f, up * 0.5f, b * 6f);
            for (int s = -1; s <= 1; s += 2) { Bar("iron", sf + b * s * 6f + up * 0.95f, sf + b * s * 6f - a * steps * 0.34f - up * (steps * 0.17f - 0.95f), 0.06f); for (int z = 0; z <= 4; z++) { Vector3 q = Vector3.Lerp(sf, sf - a * steps * 0.34f - up * steps * 0.17f, z / 4f) + b * s * 6f; Bar("iron", q, q + up * 0.95f, 0.05f); } Bar("iron", sf + b * s * 6f + up * 0.95f, sf + b * s * 10f + up * 0.95f, 0.06f); for (int z = 0; z <= 5; z++) Bar("iron", sf + b * s * (6f + z * 0.8f), sf + b * s * (6f + z * 0.8f) + up * 0.95f, 0.04f); }
            // one slim minaret with two balconies
            Vector3 mn = c - a * 4.2f - b * 11.2f; float my = Land(mn.x, mn.z) - 1f, mh = g + 41f - my; Vector3 m0 = new Vector3(mn.x, my, mn.z);
            Lathe(M("cream", k0, true), m0, new[] { new Vector2(1.45f, 0f), new Vector2(1.45f, 9.5f), new Vector2(0.95f, 12f), new Vector2(0.9f, 21f), new Vector2(1.5f, 22f), new Vector2(1.55f, 23f), new Vector2(0.82f, 23f), new Vector2(0.78f, 29f), new Vector2(1.35f, 30f), new Vector2(1.4f, 31f), new Vector2(0.7f, 31f), new Vector2(0.66f, mh - 6.5f) }, 16);
            Lathe(ld, m0, new[] { new Vector2(0.9f, mh - 6.5f), new Vector2(0f, mh) }, 16); Lathe(gd, m0, new[] { new Vector2(0.08f, mh - 0.2f), new Vector2(0.2f, mh + 0.5f), new Vector2(0.05f, mh + 0.9f), new Vector2(0.12f, mh + 1.2f), new Vector2(0f, mh + 1.8f) }, 8);
            signs.Add(new Sign { text = "TEŞRİFATÇI HACI MAHMUT CAMİİ", p = pc - a * 4.24f + up * 5.5f, yaw = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, w = 10f, h = 0.6f, c = new Color(0.22f, 0.13f, 0.04f) });
            lamps.Add(pc + up * 4f); lamps.Add(sf + b * 6f + up * 3f);
            Debug.Log("[Ortakoy] mosque " + c + " drop=" + drop);
        }

        // ---------------------------------------------------------------- separate objects
        void ParkProps()
        {
            foreach (Sign s in signs)
            {
                GameObject g = new GameObject("Text"); g.transform.SetParent(root, false); g.transform.localPosition = s.p; g.transform.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
                TextMesh tm = g.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = s.c; tm.text = s.text;
                g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(tm.font); g.AddComponent<WorldTextFit>().Target = new Vector2(s.w, s.h);
            }
            foreach (KeyValuePair<Vector3, Vector3> f in fences)
            {
                GameObject g = new GameObject("Fence"); g.transform.SetParent(root, false); g.transform.localPosition = (f.Key + f.Value) * 0.5f + Vector3.up * 0.9f; g.transform.localRotation = Quaternion.LookRotation(f.Value - f.Key);
                g.AddComponent<BoxCollider>().size = new Vector3(0.1f, 3f, (f.Value - f.Key).magnitude);
            }
            foreach (Vector4 b in parkBenches) MeshFactory.Bench(null, Offset + On(new Vector2(b.x, b.y), 0.02f), b.z).transform.SetParent(root, true);
            for (int i = 0; i < duckHome.Count; i++)
            {
                Transform d = new GameObject("Duck").transform; d.SetParent(root, false); bool drake = i % 2 == 0;
                MeshFactory.Box(d, "Body", new Vector3(0f, 0.1f, 0f), new Vector3(0.22f, 0.18f, 0.42f), mats[drake ? "steel" : "trunk"], false, false); MeshFactory.Box(d, "Tail", new Vector3(0f, 0.2f, -0.22f), new Vector3(0.12f, 0.08f, 0.12f), mats["white"], false, false);
                MeshFactory.Box(d, "Head", new Vector3(0f, 0.32f, 0.2f), new Vector3(0.13f, 0.2f, 0.14f), mats[drake ? "green" : "trunk"], false, false); MeshFactory.Box(d, "Beak", new Vector3(0f, 0.3f, 0.31f), new Vector3(0.08f, 0.04f, 0.1f), mats["yellow"], false, false);
                ducks.Add(d);
            }
        }
        void DuckTick(Vector3 w)
        {
            for (int i = 0; i < ducks.Count; i++)
            {
                Vector4 h = duckHome[i]; if ((new Vector2(h.x, h.z) - Loc(w)).sqrMagnitude > 14400f) continue;
                float a = Time.time * (0.05f + 0.012f * (i % 5)) * (i % 2 == 0 ? 1f : -1f) + i * 2.1f, r = h.w * (0.5f + 0.35f * Mathf.Sin(Time.time * 0.07f + i)) + 1.5f;
                Vector3 p = new Vector3(h.x + Mathf.Cos(a) * r, h.y + 0.01f * Mathf.Sin(Time.time * 2f + i), h.z + Mathf.Sin(a) * r), d = p - ducks[i].localPosition; d.y = 0f;
                ducks[i].localPosition = p; if (d.sqrMagnitude > 1e-7f) ducks[i].localRotation = Quaternion.LookRotation(d);
            }
        }
    }
}
