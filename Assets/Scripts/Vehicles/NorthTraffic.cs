using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.1: the junction map of the curved streets, worked out from their centre lines: where streets cross or meet, which
    /// ways lead out, the curve every turn takes, and who may drive through right now. A car asks before it enters; it is
    /// let in when its curve touches nobody else's and there is room behind the junction, so nothing blocks the middle.
    /// </summary>
    public static class NorthNet
    {
        public const float Lane = 3.2f, Y = 0.04f, Half = 7f;

        public class Arm { public J j; public int road, d, id; public float s, e, mouth; public bool way; }
        public class Node { public float s; public J j; public Arm plus, minus; }
        public class Gate
        {
            public J j; public Arm from, to; public int entry, exit; public bool granted; public float asked;
            public Vector3 exitAt, exitFwd;
        }
        class Hold { public TrafficRail rail; public Gate g; public float until, last; public bool full; }

        public class J
        {
            public Vector3 c; public readonly List<Arm> arms = new List<Arm>();
            readonly List<Hold> inside = new List<Hold>(), waiting = new List<Hold>();
            readonly Dictionary<int, Vector3[]> curves = new Dictionary<int, Vector3[]>(); readonly Dictionary<int, bool> touch = new Dictionary<int, bool>();

            public Vector3[] Curve(Arm a, Arm b)
            {
                int k = a.id | b.id << 5; Vector3[] r; if (curves.TryGetValue(k, out r)) return r;
                List<Vector3> o = new List<Vector3>();
                if (a.road == b.road && a.d == -b.d && a != b)
                {
                    // straight on along the same street
                    float s0 = a.s + a.d * a.e, span = a.e + b.e; int n = Mathf.Max(3, Mathf.CeilToInt(span / 4f));
                    for (int i = 0; i <= n; i++) o.Add(At(a.road, s0 + b.d * span * i / n, b.d));
                }
                else
                {
                    Vector3 p0 = At(a.road, a.s + a.d * a.e, -a.d), p3 = At(b.road, b.s + b.d * b.e, b.d), t0 = Dir(a.road, a.s + a.d * a.e) * -a.d, t3 = Dir(b.road, b.s + b.d * b.e) * b.d;
                    float m = Vector3.Distance(p0, p3) * (Vector3.Dot(t0, t3) < -0.7f ? 0.9f : 0.42f); if (a == b) m = 9f;
                    Vector3 p1 = p0 + t0 * m, p2 = p3 - t3 * m;
                    for (int i = 0; i <= 10; i++) { float t = i / 10f, u = 1f - t; o.Add(u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3); }
                }
                return curves[k] = o.ToArray();
            }

            bool Clash(Gate a, Gate b)
            {
                if (a.from == b.from) return false;
                if (a.to == b.to) return true;
                int k = a.from.id | a.to.id << 5 | b.from.id << 10 | b.to.id << 15; bool r; if (touch.TryGetValue(k, out r)) return r;
                foreach (Vector3 p in Curve(a.from, a.to)) foreach (Vector3 q in Curve(b.from, b.to)) if ((p - q).sqrMagnitude < 8.4f) { r = true; break; }
                return touch[k] = r;
            }

            public string Dump()
            {
                if (waiting.Count == 0) return ""; string s = "[Net] " + c.x.ToString("0") + "," + c.z.ToString("0") + " arms " + arms.Count + " in";
                foreach (Hold h in inside) s += " " + h.g.from.id + ">" + h.g.to.id + (h.rail != null ? "(" + h.rail.Speed.ToString("0.0") + " l" + h.rail.Limiter + ")" : "(gone)");
                s += " | wait"; foreach (Hold h in waiting) s += " " + h.g.from.id + ">" + h.g.to.id + (h.full ? "F" : "") + (Time.time - h.until).ToString("0"); return s + "\n";
            }
            static bool Gone(Hold h) { return h.rail == null || !h.rail.Active; }

            /// <summary>May this car drive in? Asked again and again while it rolls up to the line.</summary>
            public bool Ask(TrafficRail rail, Gate g)
            {
                float now = Time.time;
                inside.RemoveAll(h => Gone(h) || now > h.until); waiting.RemoveAll(h => Gone(h) || now - h.last > 1.2f);
                Hold me = waiting.Find(h => h.rail == rail && h.g == g);
                if (me == null) { me = new Hold { rail = rail, g = g, until = now }; waiting.Add(me); }   // until = since when it waits
                me.last = now; int ahead = 0; foreach (Hold h in inside) if (h.rail != rail && h.g.to == g.to) ahead++; me.full = rail.ExitFull(g, ahead);
                if (me.full) return false;
                foreach (Hold h in inside) if (h.rail != rail && Clash(g, h.g)) return false;
                bool ring = IsRing(g.from.road);
                foreach (Hold w in waiting)
                    if (w != me && !w.full && (ring ? IsRing(w.g.from.road) && w.until < me.until - 3f : w.until < me.until - 3f || IsRing(w.g.from.road)) && Clash(g, w.g)) return false;
                waiting.Remove(me); me.until = now + 13f; inside.Add(me);
                return true;
            }
            public void Leave(TrafficRail rail, Gate g) { inside.RemoveAll(h => h.rail == rail && h.g == g); waiting.RemoveAll(h => h.rail == rail && h.g == g); }
        }

        public static string Dump() { string s = ""; foreach (J j in Junctions) s += j.Dump(); return s; }
        public static readonly List<J> Junctions = new List<J>();
        static readonly List<float[]> cum = new List<float[]>(); static readonly List<List<Node>> nodes = new List<List<Node>>();
        static int builtFor = -1; static Vector3 builtAt;
        static List<List<Vector3>> R { get { return CityGenerator.NorthRoads; } }
        public static bool IsRing(int r) { List<Vector3> p = R[r]; return (p[0] - p[p.Count - 1]).sqrMagnitude < 4f; }
        public static float Len(int r) { Ready(); return cum[r][cum[r].Length - 1]; }
        public static float S(int r, int i) { Ready(); return cum[r][Mathf.Clamp(i, 0, cum[r].Length - 1)]; }
        public static List<Node> Nodes(int r) { Ready(); return nodes[r]; }

        static int Find(int r, ref float s)
        {
            float[] c = cum[r]; float len = c[c.Length - 1];
            if (IsRing(r)) s = Mathf.Repeat(s, len); else s = Mathf.Clamp(s, 0f, len);
            int lo = 0, hi = c.Length - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (c[m] <= s) lo = m; else hi = m; }
            return lo;
        }
        public static Vector3 Mid(int r, float s) { int i = Find(r, ref s); float[] c = cum[r]; return Vector3.Lerp(R[r][i], R[r][i + 1], (s - c[i]) / Mathf.Max(0.001f, c[i + 1] - c[i])); }
        /// <summary>Direction of the street at s, smoothed over a few metres.</summary>
        public static Vector3 Dir(int r, float s)
        {
            float len = cum[r][cum[r].Length - 1]; bool ring = IsRing(r);
            Vector3 a = Mid(r, ring ? s - 2.5f : Mathf.Max(0f, s - 2.5f)), b = Mid(r, ring ? s + 2.5f : Mathf.Min(len, s + 2.5f)), t = b - a; t.y = 0f;
            return t.sqrMagnitude < 0.0001f ? Vector3.forward : t.normalized;
        }
        /// <summary>The right-hand lane at s for cars driving in direction d.</summary>
        public static Vector3 At(int r, float s, int d) { Vector3 t = Dir(r, s) * d, q = Mid(r, s) + new Vector3(t.z, 0f, -t.x) * Lane; q.y = Y; return q; }

        /// <summary>Distance from p to the middle of a street, and where along it.</summary>
        public static float Near(int r, Vector3 p, out float s)
        {
            List<Vector3> q = R[r]; float best = 1e9f; s = 0f;
            for (int i = 0; i + 1 < q.Count; i++)
            {
                float ax = q[i].x, az = q[i].z, bx = q[i + 1].x - ax, bz = q[i + 1].z - az, l2 = bx * bx + bz * bz; if (l2 < 1e-6f) continue;
                float t = Mathf.Clamp01(((p.x - ax) * bx + (p.z - az) * bz) / l2), dx = p.x - ax - bx * t, dz = p.z - az - bz * t, d = dx * dx + dz * dz;
                if (d < best) { best = d; s = cum[r][i] + Mathf.Sqrt(l2) * t; }
            }
            return Mathf.Sqrt(best);
        }
        public static bool InJunction(Vector3 p, float more = 0f) { Ready(); foreach (J j in Junctions) { float m = 0f; foreach (Arm a in j.arms) m = Mathf.Max(m, a.e); if ((j.c - p).sqrMagnitude < (m + more) * (m + more)) return true; } return false; }

        static readonly Dictionary<long, List<long>> cells = new Dictionary<long, List<long>>(); const float Cell = 24f;
        static void Hash()
        {
            cells.Clear();
            for (int r = 0; r < R.Count; r++) for (int i = 0; i + 1 < R[r].Count; i++)
            {
                Vector3 a = R[r][i], b = R[r][i + 1];
                for (int x = Mathf.FloorToInt(Mathf.Min(a.x, b.x) / Cell); x <= Mathf.FloorToInt(Mathf.Max(a.x, b.x) / Cell); x++) for (int z = Mathf.FloorToInt(Mathf.Min(a.z, b.z) / Cell); z <= Mathf.FloorToInt(Mathf.Max(a.z, b.z) / Cell); z++)
                { long k = ((long)x << 32) ^ (uint)z; List<long> l; if (!cells.TryGetValue(k, out l)) cells[k] = l = new List<long>(); l.Add((long)r << 32 | (uint)i); }
            }
        }
        /// <summary>Distance from p to the edge of the nearest street other than one (negative: on it), at most 17 m.</summary>
        public static float Clear(Vector3 p, int except)
        {
            Ready(); float best = Cell; int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            for (int x = cx - 1; x <= cx + 1; x++) for (int z = cz - 1; z <= cz + 1; z++)
            {
                List<long> l; if (!cells.TryGetValue(((long)x << 32) ^ (uint)z, out l)) continue;
                foreach (long k in l)
                {
                    int r = (int)(k >> 32), i = (int)(k & 0xffffffff); if (r == except) continue;
                    Vector3 a = R[r][i], b = R[r][i + 1]; float bx = b.x - a.x, bz = b.z - a.z, l2 = bx * bx + bz * bz; if (l2 < 1e-6f) continue;
                    float t = Mathf.Clamp01(((p.x - a.x) * bx + (p.z - a.z) * bz) / l2), dx = p.x - a.x - bx * t, dz = p.z - a.z - bz * t; best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
                }
            }
            return best - Half;
        }

        struct Touch { public int r; public float s; public Vector3 p; }
        public static void Reset() { builtFor = -1; }

        public static void Ready()
        {
            if (builtFor == R.Count && (R.Count == 0 || builtAt == R[0][0])) return;
            builtFor = R.Count; builtAt = R.Count > 0 ? R[0][0] : Vector3.zero;
            cum.Clear(); nodes.Clear(); Junctions.Clear(); Hash();
            for (int r = 0; r < R.Count; r++) { float[] c = new float[R[r].Count]; for (int i = 1; i < c.Length; i++) c[i] = c[i - 1] + Vector3.Distance(R[r][i - 1], R[r][i]); cum.Add(c); nodes.Add(new List<Node>()); }
            List<List<Touch>> groups = new List<List<Touch>>();
            for (int r = 0; r < R.Count; r++)
            {
                if (!IsRing(r))
                    for (int e = 0; e < 2; e++)
                    {
                        Vector3 p = R[r][e == 0 ? 0 : R[r].Count - 1]; float own = e == 0 ? 0f : cum[r][cum[r].Length - 1];
                        for (int o = 0; o < R.Count; o++) { float s; if (o != r && Near(o, p, out s) < 18f) Put(groups, new Touch { r = r, s = own, p = p }, new Touch { r = o, s = s, p = Mid(o, s) }); }
                    }
                for (int o = r + 1; o < R.Count; o++)
                    for (int i = 0; i + 1 < R[r].Count; i++)
                        for (int k = 0; k + 1 < R[o].Count; k++)
                        {
                            Vector3 a = R[r][i], b = R[r][i + 1], c = R[o][k], d = R[o][k + 1];
                            if (Mathf.Abs(a.x - c.x) > 16f || Mathf.Abs(a.z - c.z) > 16f) continue;
                            float rx = b.x - a.x, rz = b.z - a.z, sx = d.x - c.x, sz = d.z - c.z, den = rx * sz - rz * sx; if (Mathf.Abs(den) < 1e-5f) continue;
                            float t = ((c.x - a.x) * sz - (c.z - a.z) * sx) / den, u = ((c.x - a.x) * rz - (c.z - a.z) * rx) / den; if (t < 0f || t > 1f || u < 0f || u > 1f) continue;
                            Vector3 p = Vector3.Lerp(a, b, t);
                            Put(groups, new Touch { r = r, s = cum[r][i] + t * (cum[r][i + 1] - cum[r][i]), p = p }, new Touch { r = o, s = cum[o][k] + u * (cum[o][k + 1] - cum[o][k]), p = p });
                        }
            }
            foreach (List<Touch> g in groups)
            {
                J j = new J(); foreach (Touch t in g) j.c += t.p / g.Count;
                HashSet<int> rs = new HashSet<int>(); foreach (Touch t in g) rs.Add(t.r);
                foreach (int r in rs)
                {
                    bool ring = IsRing(r); float s = 0f, n = 0f, first = -1f, len = cum[r][cum[r].Length - 1];
                    foreach (Touch t in g) if (t.r == r) { float q = t.s; if (first < 0f) first = q; else if (ring) { if (q - first > len * 0.5f) q -= len; else if (first - q > len * 0.5f) q += len; } s += q; n++; }
                    s /= n; if (ring) s = Mathf.Repeat(s, len);
                    Node nd = new Node { s = s, j = j }; nodes[r].Add(nd);
                    if (ring || len - s > 16f) { nd.plus = new Arm { j = j, road = r, d = 1, s = s, way = true, id = j.arms.Count }; j.arms.Add(nd.plus); }
                    if (ring || s > 16f) { nd.minus = new Arm { j = j, road = r, d = -1, s = s, way = !ring, id = j.arms.Count }; j.arms.Add(nd.minus); }
                }
                foreach (Arm a in j.arms)
                {
                    // how far the mouth reaches: until the whole width is clear of the other streets
                    a.e = 24f;
                    for (float e = 7f; e < 24f; e += 1f)
                    {
                        bool ok = true; Vector3 m = Mid(a.road, a.s + a.d * e), t = Dir(a.road, a.s + a.d * e), nr = new Vector3(t.z, 0f, -t.x);
                        for (int k = -1; k <= 1 && ok; k++) foreach (int r in rs) { float q; if (r != a.road && Near(r, m + nr * k * 6f, out q) < Half + 1.2f) { ok = false; break; } }
                        if (ok) { a.mouth = e; a.e = e + 4.4f; break; }
                    }
                    if (IsRing(a.road)) { if (a.mouth > 0f) a.e = a.mouth; a.mouth = 0f; }
                }
                Junctions.Add(j);
            }
            // junctions close together share the way between them
            for (int r = 0; r < R.Count; r++)
            {
                nodes[r].Sort((a, b) => a.s.CompareTo(b.s)); float len = cum[r][cum[r].Length - 1];
                for (int i = 0; i < nodes[r].Count; i++)
                {
                    Node a = nodes[r][i], b = i + 1 < nodes[r].Count ? nodes[r][i + 1] : IsRing(r) ? nodes[r][0] : null; float end = b == null ? len : b.s; if (b != null && end <= a.s) end += len;
                    float gap = end - a.s; if (a.plus == null) continue;
                    if (b == null) { a.plus.e = Mathf.Min(a.plus.e, gap * 0.8f); continue; }
                    if (b.minus != null && a.plus.e + b.minus.e > gap - 3f) { float k = Mathf.Max(0.2f, (gap - 3f) / (a.plus.e + b.minus.e)); a.plus.e *= k; b.minus.e *= k; }
                }
            }
            Debug.Log("[NorthNet] streets " + R.Count + " junctions " + Junctions.Count);
        }

        static void Put(List<List<Touch>> groups, Touch a, Touch b)
        {
            List<Touch> home = null;
            for (int i = groups.Count - 1; i >= 0; i--)
            {
                bool near = false; foreach (Touch t in groups[i]) if ((t.p - a.p).sqrMagnitude < 17f * 17f) { near = true; break; }
                if (!near) continue;
                if (home == null) home = groups[i]; else { home.AddRange(groups[i]); groups.RemoveAt(i); }
            }
            if (home == null) { home = new List<Touch>(); groups.Add(home); }
            home.Add(a); home.Add(b);
        }
    }

    /// <summary>Lane-locked traffic on the curved streets: from junction to junction, choosing a way out at each.</summary>
    public class NorthTrafficRoute : TrafficRail.IRailRoute
    {
        readonly TrafficRail rail;
        int road, dir; float s;

        public NorthTrafficRoute(TrafficRail rail, int road, int idx, int dir) { this.rail = rail; this.road = road; this.dir = NorthNet.IsRing(road) ? 1 : dir; s = NorthNet.S(road, idx); }
        public NorthTrafficRoute(TrafficRail rail, int road, float s, int dir, bool exact) { this.rail = rail; this.road = road; this.dir = NorthNet.IsRing(road) ? 1 : dir; this.s = s; NorthNet.Ready(); }

        static List<List<Vector3>> R { get { return CityGenerator.NorthRoads; } }

        public static Vector3 LanePoint(int r, int i, int d) { return NorthNet.At(r, NorthNet.S(r, i), d); }
        public float GroundY(Vector3 p) { return NorthNet.Y; }

        void Along(List<Vector3> path, float to)
        {
            float m = (to - s) * dir; int n = Mathf.Max(1, Mathf.CeilToInt(m / 5f));
            for (int i = 1; i <= n; i++) path.Add(NorthNet.At(road, s + dir * m * i / n, dir));
            s = to;
        }

        public void Extend(List<Vector3> path, System.Random rng)
        {
            if (R.Count == 0) return;
            float len = NorthNet.Len(road); bool ring = NorthNet.IsRing(road);
            if (ring) s = Mathf.Repeat(s, len);
            // the next junction ahead on this street
            NorthNet.Node next = null; float bd = 1e9f;
            foreach (NorthNet.Node n in NorthNet.Nodes(road))
            {
                NorthNet.Arm a = dir > 0 ? n.minus : n.plus; if (a == null) continue;
                float d = (n.s - s) * dir; if (ring && d < 0f) d += len;
                if (d - a.e < -0.6f) continue;
                if (d < bd) { bd = d; next = n; }
            }
            if (next == null)
            {
                float end = dir > 0 ? len : 0f;
                if (R[road][dir > 0 ? R[road].Count - 1 : 0].z < 975f && !CityGenerator.UsingNew)
                {
                    // back onto the old city's street grid, southbound
                    Along(path, end); int gr = Mathf.RoundToInt(path[path.Count - 1].x / 60f);
                    path.Add(TrafficRail.LanePoint(true, gr, -1, 930f)); rail.JoinGrid(true, gr, -1); return;
                }
                // dead end: a U-turn into the other lane
                if ((end - s) * dir > 8f) Along(path, end - dir * 7f);
                Vector3 p0 = NorthNet.At(road, s, dir), p3 = NorthNet.At(road, s, -dir), f = NorthNet.Dir(road, s) * dir * 8f;
                for (int i = 1; i <= 8; i++) { float t = i / 8f, u = 1f - t; path.Add(u * u * u * p0 + 3f * u * u * t * (p0 + f) + 3f * u * t * t * (p3 + f) + t * t * t * p3); }
                dir = -dir; Along(path, Mathf.Clamp(s + dir * 10f, 1f, len - 1f)); return;
            }
            NorthNet.Arm from = dir > 0 ? next.minus : next.plus;
            float go = bd - from.e; if (go > 0.5f) Along(path, s + dir * go);
            // which way out: mostly straight on, sharp corners rarely
            List<NorthNet.Arm> ways = new List<NorthNet.Arm>(); List<double> w = new List<double>(); double sum = 0;
            Vector3 fin = NorthNet.Dir(from.road, from.s + from.d * from.e) * -from.d;
            foreach (NorthNet.Arm a in next.j.arms)
            {
                if (!a.way || a == from) continue;
                float k = Vector3.Angle(fin, NorthNet.Dir(a.road, a.s + a.d * a.e) * a.d); double v = k < 35f ? 3.0 : k < 110f ? 1.2 : 0.12;
                if (ring && a.road == road) v = 1.6; if (NorthNet.Len(a.road) < 60f) v *= 0.1;
                ways.Add(a); w.Add(v); sum += v;
            }
            NorthNet.Arm to = from; double x = rng.NextDouble() * sum;
            for (int i = 0; i < ways.Count; i++) { to = ways[i]; x -= w[i]; if (x <= 0) break; }
            Vector3[] c = next.j.Curve(from, to);
            NorthNet.Gate g = new NorthNet.Gate { j = next.j, from = from, to = to, entry = rail.Base + path.Count };
            foreach (Vector3 p in c) path.Add(p);
            g.exit = rail.Base + path.Count - 1; g.exitAt = c[c.Length - 1]; g.exitFwd = (c[c.Length - 1] - c[c.Length - 2]).normalized;
            rail.Gates.Add(g);
            road = to.road; dir = to.d; s = to.s + to.d * to.e;
        }

        /// <summary>A grid car heading north that reaches the city's edge on one of these streets continues into Kuzey Vice.</summary>
        public static int StartRoadAt(float x)
        {
            for (int r = 0; r < R.Count; r++)
            {
                if (NorthNet.IsRing(r)) continue;
                Vector3 p = R[r][0];
                if (p.z < 975f && Mathf.Abs(p.x - x) < 6f) return r;
            }
            return -1;
        }
    }
}
