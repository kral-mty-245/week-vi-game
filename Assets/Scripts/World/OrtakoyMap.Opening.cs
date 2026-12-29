using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>5.0: a new game in Ortaköy opens on a random street: sitting on a bench with the phone, putting it away, getting up.</summary>
    public partial class OrtakoyMap
    {
        /// <summary>A free piece of pavement for a bench; n points away from the street.</summary>
        bool BenchSpot(System.Random r, out Vector3 pos, out float yaw)
        {
            for (int t = 0; t < 1500; t++)
            {
                Seg s = segs[r.Next(segs.Count)];
                if (s.r.kind < 1 || s.r.kind > 3 || s.r.bridge || s.r.name == "" || (s.b - s.a).magnitude < 8f) continue;
                Vector2 d = (s.b - s.a).normalized, n = new Vector2(d.y, -d.x) * (r.Next(2) == 0 ? 1f : -1f);
                Vector2 p = Vector2.Lerp(s.a, s.b, 0.25f + 0.5f * (float)r.NextDouble()) + n * (s.r.w * 0.5f + 1.05f);
                if ((p - SpawnXZ).magnitude > 420f || OnRoad(p, s.r, 1.6f) || Mathf.Abs(Land(p.x + d.x, p.y + d.y) - Land(p.x - d.x, p.y - d.y)) > 0.12f) continue;
                if (spots.Exists(q => (q.p - p).magnitude < q.w * 0.5f + 2.5f) || lamps.Exists(l => (new Vector2(l.x, l.z) - p).sqrMagnitude < 6f)) continue;
                yaw = Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                RaycastHit hit;
                if (!Physics.Raycast(Ground(p.x, p.y, 2f), Vector3.down, out hit, 4f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                pos = hit.point;
                // the seat, and the open side where the camera stands
                if (Physics.CheckBox(pos + Vector3.up * 1.1f, new Vector3(1.2f, 0.6f, 0.45f), rot, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(pos + rot * new Vector3(0.6f, 1.5f, -1.9f), new Vector3(1.7f, 0.7f, 1.4f), rot, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
            pos = SpawnPoint; yaw = 0f;
            return false;
        }

        public static void PlayOpening() { I.StartCoroutine(I.Opening()); }

        IEnumerator Opening()
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; CameraRig cam = CameraRig.Instance;
            Vector3 pos; float yaw;
            bool found = BenchSpot(new System.Random(), out pos, out yaw);
            Debug.Log("[Ortakoy] opening bench=" + found + " at " + (pos - Offset));
            GameObject bench = MeshFactory.Bench(null, pos, yaw);
            bench.transform.SetParent(root, true);
            if (StreetSpots.All.Count > 0) StreetSpots.All.RemoveAt(StreetSpots.All.Count - 1);   // our seat: nobody else sits down here
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 seat = pos + rot * new Vector3(-0.35f, 0.04f, 0.04f), stand = pos + rot * new Vector3(-0.35f, 0.05f, -0.85f), face = rot * Vector3.back;
            CubeAnimator cube = pl.Avatar.GetComponentInChildren<CubeAnimator>();
            IntroSkip ui = IntroSkip.Show(1f);
            Transform ct = Camera.main.transform;
            g.InCutscene = true;
            pl.SetScripted(true);
            if (cam != null) cam.SetCinematic(true);
            if (g.Hud != null) g.Hud.SetPrompt("");
            pl.Combat.SetVisible(false);
            pl.Avatar.anim.SetSeated(true); pl.Avatar.anim.SetMove(0f, true);
            if (cube != null) cube.BaseOverride = "sit_phone";
            GameObject phone = pl.Avatar.handR != null ? MeshFactory.Box(pl.Avatar.handR, "IntroPhone", new Vector3(0f, -0.12f, 0.06f), new Vector3(0.075f, 0.15f, 0.014f), MaterialLibrary.DarkGlass) : null;
            // wait under black until the loading screen is gone
            float t = 0f, real = Time.realtimeSinceStartup; int stage = 0;
            const float Away = 5.8f, Up = 7.5f, End = 8.8f;
            while (t < End && !ui.Pressed)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                ui.Black = Mathf.Min(1f - (t - 0.9f), 1f - (Time.realtimeSinceStartup - real - 2.5f));   // never black for long on a slow phone
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Up, End - 0.3f, t));
                pl.transform.position = Vector3.Lerp(seat, stand, k);
                pl.transform.rotation = Quaternion.LookRotation(face);
                float q = Mathf.Clamp01(t / Up);
                ct.position = pos + rot * Vector3.Lerp(new Vector3(1.5f, 1.35f, -1.7f), new Vector3(0.9f, 1.65f, -3f), Mathf.SmoothStep(0f, 1f, q));
                ct.LookAt(pl.transform.position + Vector3.up * Mathf.Lerp(0.95f, 1.2f, k));
                if (stage == 0 && t > Away)
                {
                    stage = 1;   // lowers the phone and looks up at the street
                    if (cube != null) { cube.BaseOverride = "sit_relax"; cube.LookAt(pos + face * 8f + Vector3.up * 1.6f, 2f); }
                    if (phone != null) Destroy(phone, 0.35f);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.5f);
                }
                if (stage == 1 && t > Up)
                {
                    stage = 2;
                    pl.Avatar.anim.SetSeated(false);
                    if (cube != null) { cube.BaseOverride = null; cube.Play("stand_up", 1f); }
                }
                yield return null;
            }
            // same ending whether it was watched or skipped
            if (phone != null) Destroy(phone);
            pl.Avatar.anim.SetSeated(false);
            if (cube != null) { cube.BaseOverride = null; cube.StopLook(); }
            pl.Combat.SetVisible(true);
            pl.SetScripted(false);
            pl.Teleport(stand + Vector3.up * 0.08f, yaw + 180f);
            g.LastSafePosition = stand;
            if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); cam.Yaw = yaw + 180f; cam.SnapBehind(); }
            ui.Close();
            g.InCutscene = false;
            g.Notify("Ortaköy  ·  Mecidiye Mahallesi", UITheme.Amber);
            Debug.Log("[Ortakoy] opening done " + (pl.transform.position - Offset) + " t=" + t.ToString("0.0"));
        }
    }
}

// ==== 7.1: bridge, traffic and airport ====

namespace ViceCity
{
    /// <summary>
    /// 7.1: everything that is not draped over the ground: the O-1 motorway with its ramps from Barbaros Bulvarı, the
    /// 15 Temmuz Şehitler Köprüsü you can drive across, and the road on to Istanbul Airport on the other shore.
    /// </summary>
    public partial class OrtakoyMap
    {
        class Deck { public char kind; public float w; public string name; public Vector3[] p; public float[] s; public Vector3 lo, hi; public int n0 = -1; }
        readonly List<Deck> decks = new List<Deck>(), overs = new List<Deck>();
        readonly List<KeyValuePair<Vector2, Vector2>> oneway = new List<KeyValuePair<Vector2, Vector2>>();

        void ReadDeck(string[] p)
        {
            string[] a = p[4].Split(' '); Deck d = new Deck { kind = p[1][0], w = F(p[2]), name = p[3], p = new Vector3[a.Length] };
            for (int i = 0; i < a.Length; i++) { string[] c = a[i].Split(','); d.p[i] = new Vector3(F(c[0]), F(c[1]), F(c[2])); }
            (d.kind == 'O' ? overs : decks).Add(d);
        }

        // ---------------------------------------------------------------- the other shore: s runs on along the bridge, t to its right
        static readonly Vector3 BrA = new Vector3(601.5f, 65.5f, -2f), BrB = new Vector3(1562.5f, 65.5f, -1221f);
        static readonly Vector3 BrD = new Vector3(0.61909f, 0f, -0.78532f), BrR = new Vector3(-0.78532f, 0f, -0.61909f);
        public const float Plain = 30f;
        static Vector3 FP(float s, float t, float y) { return new Vector3(BrB.x + BrD.x * s + BrR.x * t, y, BrB.z + BrD.z * s + BrR.z * t); }
        static float FS(float x, float z) { return (x - BrB.x) * BrD.x + (z - BrB.z) * BrD.z; }
        static float FT(float x, float z) { return (x - BrB.x) * BrR.x + (z - BrB.z) * BrR.z; }
        static float Sm(float a, float b, float v) { v = Mathf.Clamp01((v - a) / (b - a)); return v * v * (3f - 2f * v); }
        static bool Far(float x, float z) { return FS(x, z) > -120f; }
        static float FarH(float s, float t)
        {
            float at = Mathf.Abs(t), shore = -62f + 14f * Mathf.Sin(t * 0.004f) + 9f * Mathf.Sin(t * 0.013f + 1f);
            if (s < shore) return Mathf.Max(-6f, 1.4f + (s - shore) * 0.5f);
            float h = Mathf.Lerp(1.4f, Plain, Sm(shore + 12f, shore + 330f, s));
            float hill = Sm(40f, 160f, at) * Sm(shore + 40f, shore + 320f, s) * (1f - Sm(560f, 840f, s)) + Sm(1180f, 1600f, at) * Sm(300f, 800f, s);
            h += hill * (22f + 12f * Mathf.Sin(s * 0.008f + t * 0.005f) + 8f * Mathf.Sin(t * 0.011f - s * 0.004f));
            return h;
        }
        static float DeckDown(float s) { return s < 40f ? BrB.y : Mathf.Lerp(BrB.y, Plain + 0.25f, Sm(0f, 1f, Mathf.Clamp01((s - 40f) / 830f)) * 0.5f + Mathf.Clamp01((s - 40f) / 830f) * 0.5f); }

        /// <summary>The two carriageways go over the bridge, down to the plain and round the front of the terminal.</summary>
        void ExtendMotorway()
        {
            Deck e = decks.Find(d => d.kind == 'M'), w = decks.FindLast(d => d.kind == 'M'); if (e == null || e == w) return;
            float L = (BrB - BrA).magnitude; List<Vector2> loop = new List<Vector2>
            {
                new Vector2(930f, 6f), new Vector2(1075f, 6f), new Vector2(1098f, 46f), new Vector2(1098f, 262f), new Vector2(1112f, 296f), new Vector2(1152f, 296f), new Vector2(1170f, 262f),
                new Vector2(1170f, -262f), new Vector2(1152f, -296f), new Vector2(1112f, -296f), new Vector2(1098f, -262f), new Vector2(1098f, -46f), new Vector2(1075f, -6f), new Vector2(930f, -6f)
            };
            for (int k = 0; k < 4; k++)
            {
                List<Vector2> q = new List<Vector2> { loop[0] };
                for (int i = 1; i < loop.Count; i++) { q.Add(Vector2.Lerp(loop[i - 1], loop[i], 0.25f)); q.Add(Vector2.Lerp(loop[i - 1], loop[i], 0.75f)); }
                q.Add(loop[loop.Count - 1]); loop = q;
            }
            List<Vector3> o = new List<Vector3>(e.p), b = new List<Vector3>(); int half = loop.Count / 2;
            for (float s = -L + 8f; s < 925f; s += 8f) o.Add(FP(s, 6f, DeckDown(s)));
            for (int i = 0; i <= half; i++) Step(o, FP(loop[i].x, loop[i].y, Plain + 0.25f));
            b.Add(o[o.Count - 1]); for (int i = half + 1; i < loop.Count; i++) Step(b, FP(loop[i].x, loop[i].y, Plain + 0.25f));
            for (float s = 922f; s > -L + 4f; s -= 8f) b.Add(FP(s, -6f, DeckDown(s)));
            b.AddRange(w.p); e.p = o.ToArray(); w.p = b.ToArray();
        }
        static void Step(List<Vector3> l, Vector3 q) { Vector3 a = l[l.Count - 1]; int n = Mathf.CeilToInt((q - a).magnitude / 6f); for (int i = 1; i <= n; i++) l.Add(Vector3.Lerp(a, q, i / (float)n)); }

        void PrepareDecks()
        {
            foreach (Deck r in decks) if (r.kind == 'R')   // the ramps start and end level with the street
                for (int e = 0; e < 2; e++)
                {
                    int i0 = e == 0 ? 0 : r.p.Length - 1; Vector3 q = r.p[i0]; float on = Land(q.x, q.z) + 0.22f; if (Mathf.Abs(q.y - on) > 2.5f) continue;
                    float dy = on - q.y; for (int k = 0; k < 6 && k < r.p.Length; k++) r.p[e == 0 ? k : r.p.Length - 1 - k].y += dy * (1f - k / 6f);
                }
            foreach (Deck r in decks) for (int pass = 0; pass < 3; pass++) { Vector3[] q = (Vector3[])r.p.Clone(); for (int i = 1; i < q.Length - 1; i++) r.p[i] = (q[i - 1] + q[i] * 2f + q[i + 1]) * 0.25f; }   // no kinks
            ExtendMotorway();
            foreach (List<Deck> l in new[] { decks, overs }) foreach (Deck d in l)
            {
                d.s = new float[d.p.Length]; d.lo = d.hi = d.p[0];
                for (int i = 1; i < d.p.Length; i++) { d.s[i] = d.s[i - 1] + (d.p[i] - d.p[i - 1]).magnitude; d.lo = Vector3.Min(d.lo, d.p[i]); d.hi = Vector3.Max(d.hi, d.p[i]); }
            }
            roads.Add(new Road { kind = 3, w = 9f, name = "İstanbul Havalimanı", hidden = true, p = new[] { F2(1192f, 250f), F2(1192f, 130f), F2(1192f, 0f), F2(1192f, -130f), F2(1192f, -250f) } });
            foreach (float t in new[] { -210f, -105f, 0f, 105f, 210f }) roads.Add(new Road { kind = 3, w = 8f, name = "İstanbul Havalimanı", hidden = true, p = new[] { F2(1192f, t), F2(1216f, t), F2(1292f, t), F2(1330f, t) } });
            roads.Add(new Road { kind = 3, w = 10f, name = "İstanbul Havalimanı", hidden = true, p = new[] { F2(1330f, 250f), F2(1330f, 125f), F2(1330f, 0f), F2(1330f, -125f), F2(1330f, -250f) } });
            foreach (float t in Piers) roads.Add(new Road { kind = 3, w = 8f, name = "İstanbul Havalimanı", hidden = true, p = new[] { F2(1330f, t), F2(1420f, t), F2(1520f, t), F2(1640f, t) } });
        }
        static Vector2 F2(float s, float t) { Vector3 p = FP(s, t, 0f); return new Vector2(p.x, p.z); }

        /// <summary>Height of an over-bridge of an ordinary street here (a street drawn over a sunken ramp).</summary>
        bool Over(Vector2 p, out float y)
        {
            y = 0f;
            foreach (Deck d in overs)
            {
                if (p.x < d.lo.x - 8f || p.x > d.hi.x + 8f || p.y < d.lo.z - 8f || p.y > d.hi.z + 8f) continue;
                for (int i = 1; i < d.p.Length; i++)
                {
                    Vector2 a = new Vector2(d.p[i - 1].x, d.p[i - 1].z), b = new Vector2(d.p[i].x, d.p[i].z), e = b - a; float l = e.sqrMagnitude; if (l < 0.01f) continue;
                    float t = Vector2.Dot(p - a, e) / l; if (t < -0.01f || t > 1.01f || (p - a - e * t).magnitude > d.w * 0.5f + 2.2f) continue;
                    y = Mathf.Lerp(d.p[i - 1].y, d.p[i].y, t); return true;
                }
            }
            return false;
        }

        static Vector3 SideOf(Deck d, int i)
        {
            Vector3 e = d.p[Mathf.Min(d.p.Length - 1, i + 1)] - d.p[Mathf.Max(0, i - 1)]; e.y = 0f; e.Normalize(); return new Vector3(e.z, 0f, -e.x);
        }
        bool OnDeck(Vector3 q, Deck except, float pad)
        {
            foreach (Deck d in decks)
            {
                if (d == except || q.x < d.lo.x - 12f || q.x > d.hi.x + 12f || q.z < d.lo.z - 12f || q.z > d.hi.z + 12f) continue;
                for (int i = 1; i < d.p.Length; i++)
                {
                    if (Mathf.Abs(d.p[i].y - q.y) > 2.2f || Mathf.Abs(d.p[i].x - q.x) > 20f || Mathf.Abs(d.p[i].z - q.z) > 20f) continue;
                    if (Dist(new Vector2(q.x, q.z), new Vector2(d.p[i - 1].x, d.p[i - 1].z), new Vector2(d.p[i].x, d.p[i].z)) < d.w * 0.5f + pad) return true;
                }
            }
            return false;
        }

        /// <summary>Is this spot under the tyres of a motorway or ramp that lies on (or close above) the ground?</summary>
        bool DeckHere(Vector2 p, float pad, float clear)
        {
            foreach (Deck d in decks)
            {
                if (p.x < d.lo.x - 20f || p.x > d.hi.x + 20f || p.y < d.lo.z - 20f || p.y > d.hi.z + 20f) continue;
                for (int i = 1; i < d.p.Length; i++)
                {
                    if (Mathf.Abs(d.p[i].x - p.x) > 25f || Mathf.Abs(d.p[i].z - p.y) > 25f || d.p[i].y - Land(d.p[i].x, d.p[i].z) > clear) continue;
                    if (Dist(p, new Vector2(d.p[i - 1].x, d.p[i - 1].z), new Vector2(d.p[i].x, d.p[i].z)) < d.w * 0.5f + pad) return true;
                }
            }
            return false;
        }
        bool HouseOnDeck(Vector2[] h)
        {
            for (int i = 0; i < h.Length; i++) { Vector2 a = h[i], b = h[(i + 1) % h.Length]; int n = Mathf.CeilToInt((b - a).magnitude / 2.5f); for (int k = 0; k < n; k++) if (DeckHere(Vector2.Lerp(a, b, k / (float)n), 1.2f, 14f)) return true; }
            return false;
        }

        void Decks()
        {
            Vector3 up = Vector3.up;
            foreach (Deck d in decks)
            {
                float hw = d.w * 0.5f, lamp = 0f, pier = 20f; bool main = d.kind == 'M'; int lanes = main ? 3 : 2;
                for (int i = 1; i < d.p.Length; i++)
                {
                    Vector3 a = d.p[i - 1], b = d.p[i], ra = SideOf(d, i - 1), rb = SideOf(d, i), m = (a + b) * 0.5f, f = (b - a).normalized; float fs = FS(m.x, m.z), g = Land(m.x, m.z), len = (b - a).magnitude;
                    bool bridge = fs > -(BrB - BrA).magnitude && fs < 0f && Mathf.Abs(FT(m.x, m.z)) < 20f, plain = fs > 900f, high = m.y - g > 2.2f;
                    if (len < 0.05f) continue;
                    if (!bridge)
                    {
                        Part ro = M("road", m, true); Flat(ro, a - ra * hw, a + ra * hw, b + rb * hw, 6f); Flat(ro, a - ra * hw, b + rb * hw, b - rb * hw, 6f);
                        float dn = high ? 1.5f : 2.6f; Part st = M("stone", m, true);
                        for (int s = -1; s <= 1; s += 2) Quad(st, a + ra * s * hw - up * dn, b + rb * s * hw - up * dn, b + rb * s * hw, a + ra * s * hw, Vector2.zero, Vector2.one, rb * s);
                        if (high) { Quad(st, a - ra * hw - up * dn, a + ra * hw - up * dn, b + rb * hw - up * dn, b - rb * hw - up * dn, Vector2.zero, Vector2.one, -up); }
                    }
                    Part li = M("line", m, false); Vector3 l1 = up * 0.03f;
                    for (int k = 0; k <= lanes; k++)
                    {
                        bool edge = k == 0 || k == lanes; if (!edge && Mathf.FloorToInt(d.s[i] / 7f) % 2 == 0) continue;
                        float o = edge ? (k == 0 ? -hw + 0.35f : hw - 0.35f) : -hw + d.w * k / lanes;
                        Vector3 p0 = a + ra * (o - 0.08f) + l1, p1 = a + ra * (o + 0.08f) + l1, p2 = b + rb * (o + 0.08f) + l1, p3 = b + rb * (o - 0.08f) + l1; Flat(li, p0, p1, p2, 1f); Flat(li, p0, p2, p3, 1f);
                    }
                    if (!plain && !bridge && d.s[i] > 9f && d.s[d.s.Length - 1] - d.s[i] > 9f) for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 p = a + ra * s * (hw - 0.02f), q = b + rb * s * (hw - 0.02f); if (OnDeck((p + q) * 0.5f, d, 0.4f)) continue;
                        // crash barrier: concrete on viaducts, steel rail on the ground
                        Vector3 e = (q - p) * 0.5f, c = (p + q) * 0.5f; if (high) OBox(M("stone", c, true), c + up * 0.45f, e, up * 0.5f, rb * 0.14f);
                        else { OBox(M("steel", c, true), c + up * 0.6f, e, up * 0.17f, rb * 0.05f); if (i % 2 == 0) Box(M("iron", c, false), p + up * 0.2f, new Vector3(0.1f, 1f, 0.1f)); }
                    }
                    lamp += len; pier += len;
                    if (main && lamp > 42f && fs < 1060f)
                    {
                        lamp = 0f; Vector3 p = b + rb * (hw + 0.1f); Part ir = M("steel", p, false);
                        if (!OnDeck(p, d, 0.5f) || bridge) { if (!bridge || d == decks[0]) { Vector3 q = bridge ? b - rb * 6f : p; OBox(ir, q + up * 5f, rb * 0.09f, up * 5f, f * 0.09f); for (int s = bridge ? -1 : 1; s <= 1; s += 2) { Vector3 w = bridge ? rb * s : -rb; OBox(ir, q + up * 9.9f + w * 1.2f, w * 1.2f, up * 0.05f, f * 0.05f); Box(M("lamp", q, false), q + up * 9.8f + w * 2.3f, new Vector3(0.5f, 0.12f, 0.5f)); lamps.Add(q + up * 8.5f + w * 2f); } } }
                    }
                    if (!bridge && m.y - g > 5f && pier > 46f)
                    {
                        Vector2 at = new Vector2(m.x, m.z);
                        if (!OnRoad(at, null, 2.4f) && !Occupied(at, 2.6f) && !Under(m, d)) { pier = 0f; float ph = (m.y - 1.4f - g) * 0.5f + 1f; OBox(M("stone", m, true), new Vector3(m.x, g - 1f + ph, m.z), rb * (hw * 0.45f), up * ph, f * 1.1f); OBox(M("stone", m, true), new Vector3(m.x, m.y - 2.1f, m.z), rb * hw * 0.92f, up * 0.75f, f * 1.3f); }
                    }
                }
            }
            foreach (Deck d in overs) for (int i = 1; i < d.p.Length; i++)
            {
                Vector3 a = d.p[i - 1], b = d.p[i], r = SideOf(d, i), m = (a + b) * 0.5f, e = (b - a) * 0.5f; float hw = d.w * 0.5f + 2f;
                OBox(M("stone", m, true), m - up * 0.45f, r * hw, up * 0.44f, e);
                for (int s = -1; s <= 1; s += 2) { Vector3 p = m + r * s * hw; if (m.y - Land(p.x, p.z) < 1.2f) continue; OBox(M("steel", p, true), p + up * 0.95f, e, up * 0.06f, r * 0.06f); OBox(M("steel", p, true), p + up * 0.5f, e, up * 0.05f, r * 0.04f); Box(M("iron", p, false), p + up * 0.5f, new Vector3(0.08f, 1f, 0.08f)); }
            }
            Deck first = decks.Find(q => q.kind == 'M'), last = decks.FindLast(q => q.kind == 'M');
            if (first != null) { Portal(first.p[0], (first.p[1] - first.p[0]).normalized, first.w); Portal(last.p[last.p.Length - 1], (last.p[last.p.Length - 2] - last.p[last.p.Length - 1]).normalized, last.w); }
        }
        bool Under(Vector3 m, Deck except)
        {
            foreach (Deck d in decks) if (d != except) for (int i = 0; i < d.p.Length; i++) if (d.p[i].y < m.y - 2f && Mathf.Abs(d.p[i].x - m.x) < d.w * 0.5f + 3f && Mathf.Abs(d.p[i].z - m.z) < d.w * 0.5f + 3f) return true;
            return false;
        }
        /// <summary>The motorway leaves the map in a tunnel: traffic comes out of it and disappears into it.</summary>
        void Portal(Vector3 p, Vector3 f, float w)
        {
            Vector3 r = new Vector3(f.z, 0f, -f.x), up = Vector3.up; Vector3 c = p + f * 14f; Part s = M("stone", c, true);
            OBox(s, c + up * 7f, r * (w * 0.5f + 3f), up * 1.2f, f * 15f); for (int k = -1; k <= 1; k += 2) OBox(s, c + r * k * (w * 0.5f + 1.6f) + up * 2.5f, r * 1.3f, up * 5f, f * 15f);
            OBox(M("iron", c, true), p + f * 0.5f + up * 3f, r * (w * 0.5f + 1f), up * 4f, f * 0.3f); OBox(M("grass", c, true), c - f * 4f + up * 9.2f, r * (w * 0.5f + 5f), up * 1f, f * 13f);
            for (int k = 1; k < 5; k++) Box(M("lamp", c, false), p + f * k * 6f + up * 5.7f, new Vector3(0.5f, 0.1f, 0.5f));
        }

        /// <summary>The suspension bridge: a solid deck for both directions, barriers, towers, cables and hangers.</summary>
        void Bridge()
        {
            Vector3 t0 = BrA, t1 = BrB, d = BrD, r = BrR, up = Vector3.up, far = new Vector3(99999f, 0f, 0f); Part s = M("steel", t0, true), s2 = M("steel", far, false), red = M("red", far, false);
            float span = (t1 - t0).magnitude; const int Pieces = 26;
            for (int i = 0; i < Pieces; i++)
            {
                Vector3 c = Vector3.Lerp(t0, t1, (i + 0.5f) / Pieces), h = d * span * 0.5f / Pieces;
                OBox(M("road", c, true), c - up * 0.25f, r * 12f, up * 0.25f, h); OBox(M("steel", c, true), c - up * 1.9f, r * 14.6f, up * 1.6f, h);
                for (int k = -1; k <= 1; k += 2)
                {
                    OBox(M("walk", c, true), c + r * k * 13.2f - up * 0.1f, r * 1.2f, up * 0.3f, h);                                   // the closed footway
                    OBox(M("steel", c, true), c + r * k * 11.9f + up * 0.55f, r * 0.1f, up * 0.5f, h); OBox(M("steel", c, true), c + r * k * 14.4f + up * 1.2f, r * 0.05f, up * 0.06f, h); OBox(M("steel", c, true), c + r * k * 14.4f + up * 0.7f, r * 0.04f, up * 0.05f, h);
                    for (int q = 0; q < 14; q++) Box(M("steel", c, false), c + r * k * 14.4f + d * ((q + 0.5f) / 14f - 0.5f) * span / Pieces + up * 0.6f, new Vector3(0.08f, 1.3f, 0.08f));
                }
                OBox(M("stone", c, true), c + up * 0.4f, r * 0.22f, up * 0.42f, h);
            }
            foreach (Vector3 t in new[] { t0, t1 })
            {
                float g = Mathf.Max(-2f, Land(t.x, t.z)) - 2f; Part q = M("steel", t, true);
                for (int k = -1; k <= 1; k += 2) { OBox(q, new Vector3(t.x, (165f + g) * 0.5f, t.z) + r * k * 17.6f, r * 2.4f, up * (165f - g) * 0.5f, d * 3.4f); Box(M("stone", t, true), new Vector3(t.x, g + 2f, t.z) + r * k * 17.6f, new Vector3(13f, 7f, 13f), Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
                foreach (float y in new[] { 59f, 112f, 160f }) OBox(q, new Vector3(t.x, y, t.z), r * 16f, up * 2.4f, d * 2.4f);
                for (int k = -1; k <= 1; k += 2) Box(red, new Vector3(t.x, 166f, t.z) + r * k * 17.6f, new Vector3(1.2f, 1.2f, 1.2f));
            }
            const int N = 48;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 pv = Vector3.zero;
                for (int i = 0; i <= N; i++)
                {
                    float u = i / (float)N, y = Mathf.Lerp(70f, 162f, (2f * u - 1f) * (2f * u - 1f)); Vector3 p = Vector3.Lerp(t0, t1, u) + r * k * 15f; p.y = y;
                    if (i > 0) OBox(s2, (p + pv) * 0.5f, r * 0.3f, Vector3.Cross(r, (p - pv).normalized) * 0.3f, (p - pv) * 0.5f);
                    if (i > 0 && i < N) OBox(s2, new Vector3(p.x, (y + 65f) * 0.5f, p.z), r * 0.07f, up * (y - 65f) * 0.5f, d * 0.07f);
                    if (i > 0 && i < N && i % 2 == 0) Box(M(k > 0 ? "lampBlue" : "lampRed", p, false), p + up * 0.5f, new Vector3(0.45f, 0.45f, 0.45f));
                    pv = p;
                }
                for (int e = 0; e < 2; e++)
                {
                    Vector3 p = (e == 0 ? t0 : t1) + r * k * 15f, q = p + d * (e == 0 ? -230f : 230f); p.y = 162f; q.y = Land(q.x, q.z);
                    OBox(s2, (p + q) * 0.5f, r * 0.3f, Vector3.Cross(r, (q - p).normalized) * 0.3f, (q - p) * 0.5f); Box(M("stone", q, true), q, new Vector3(9f, 8f, 9f), 40f);
                }
            }
        }

        // ---------------------------------------------------------------- boards over the motorway
        public static GameObject Txt(Transform parent, string s, Vector3 pos, Quaternion rot, Vector2 size, Color c)
        {
            GameObject g = new GameObject("Text"); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot;
            TextMesh m = g.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 110; m.characterSize = 1f; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = c; m.text = s;
            g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(m.font); g.AddComponent<WorldTextFit>().Target = size; return g;
        }
        void Gantry(Deck d, float at, string text, string mat)
        {
            int i = System.Array.FindIndex(d.s, q => q > at); if (i < 1) return; Vector3 p = d.p[i], r = SideOf(d, i), f = Vector3.Cross(r, Vector3.up), up = Vector3.up; float hw = d.w * 0.5f;
            Part s = M("steel", p, false); for (int k = -1; k <= 1; k += 2) OBox(s, p + r * k * (hw + 0.3f) + up * 3.7f, r * 0.14f, up * 4.2f, f * 0.14f); OBox(s, p + up * 7.8f, r * (hw + 0.3f), up * 0.16f, f * 0.16f);
            OBox(M(mat, p, false), p + up * 6.9f - f * 0.25f, r * Mathf.Min(4.6f, hw), up * 1.15f, f * 0.06f);
            Txt(root, text, p + up * 6.9f - f * 0.36f, Quaternion.LookRotation(f), new Vector2(Mathf.Min(8.4f, hw * 1.8f), 1.7f), Color.white);
        }
        void RoadSigns()
        {
            List<Deck> m = decks.FindAll(q => q.kind == 'M'), r = decks.FindAll(q => q.kind == 'R'); if (m.Count < 2 || r.Count < 2) return;
            Gantry(r[0], 60f, "İSTANBUL HAVALİMANI\n15 TEMMUZ ŞEHİTLER KÖPRÜSÜ", "signGreen"); Gantry(r[0], 900f, "İSTANBUL HAVALİMANI", "signGreen");
            Gantry(m[0], 700f, "15 TEMMUZ ŞEHİTLER KÖPRÜSÜ\nİSTANBUL HAVALİMANI", "signGreen"); Gantry(m[0], 1840f, "İSTANBUL HAVALİMANI   4 km", "signGreen");
            float end = m[0].s[m[0].s.Length - 1]; Gantry(m[0], end - 1150f, "İSTANBUL HAVALİMANI   1 km", "signBlue"); Gantry(m[0], end - 560f, "GİDİŞ   ·   GELİŞ\nOTOPARK", "signBlue");
            Gantry(m[1], 620f, "15 TEMMUZ ŞEHİTLER KÖPRÜSÜ\nORTAKÖY  ·  BEŞİKTAŞ", "signGreen"); int x = Nearest(m[1], r[1].p[0]); Gantry(m[1], m[1].s[x] - 160f, "BEŞİKTAŞ  ·  BALMUMCU  ›\nSAĞ ŞERİT", "signGreen");
        }
        static int Nearest(Deck d, Vector3 p) { int b = 0; float bd = 1e9f; for (int i = 0; i < d.p.Length; i++) { float e = (d.p[i] - p).sqrMagnitude; if (e < bd) { bd = e; b = i; } } return b; }

        // ---------------------------------------------------------------- the decks in the street graph (satnav)
        readonly Dictionary<int, float> nodeY = new Dictionary<int, float>();
        void DeckGraph()
        {
            System.Func<Vector3, int> add = p => { nodes.Add(new Vector2(p.x, p.z)); links.Add(new List<int>()); nodeY[nodes.Count - 1] = p.y; return nodes.Count - 1; };
            int ground = nodes.Count;
            foreach (Deck d in decks) { d.n0 = nodes.Count; for (int i = 0; i < d.p.Length; i++) { int n = add(d.p[i]); if (i > 0) links[n - 1].Add(n); } }
            System.Func<Vector3, float, int> street = (p, lim) => { int b = -1; float bd = lim * lim; for (int i = 0; i < ground; i++) { float e = (nodes[i] - new Vector2(p.x, p.z)).sqrMagnitude; if (e < bd) { bd = e; b = i; } } return b; };
            List<Deck> m = decks.FindAll(q => q.kind == 'M'), r = decks.FindAll(q => q.kind == 'R'); if (m.Count < 2 || r.Count < 2) return;
            int a = street(r[0].p[0], 60f), b2 = street(r[1].p[r[1].p.Length - 1], 60f); if (a >= 0) links[a].Add(r[0].n0); if (b2 >= 0) links[r[1].n0 + r[1].p.Length - 1].Add(b2);
            links[r[0].n0 + r[0].p.Length - 1].Add(m[0].n0 + Nearest(m[0], r[0].p[r[0].p.Length - 1]) + 1); links[m[1].n0 + Nearest(m[1], r[1].p[0])].Add(r[1].n0);
            links[m[0].n0 + m[0].p.Length - 1].Add(m[1].n0); int hall = street(m[1].p[0], 40f); if (hall >= 0) { links[m[0].n0 + m[0].p.Length - 1].Add(hall); links[hall].Add(m[1].n0); }
            Debug.Log("[Ortakoy] decks " + decks.Count + " ramp from street " + a + " to street " + b2 + " hall " + hall);
        }

        // ---------------------------------------------------------------- traffic
        readonly List<Vehicle> cars = new List<Vehicle>(); float carTick; List<List<Seg>> segsAt; System.Random carRng = new System.Random(9);
        bool Drivable(Seg s) { return s.r.kind <= 2 && s.r.kind > 0 && !s.r.hidden && s.r.w >= 5f && s.na >= 0 && (s.b - s.a).sqrMagnitude > 0.25f; }
        void TrafficGraph()
        {
            segsAt = new List<List<Seg>>(); for (int i = 0; i < nodes.Count; i++) segsAt.Add(new List<Seg>());
            Dictionary<long, List<KeyValuePair<Vector2, Vector2>>> ow = new Dictionary<long, List<KeyValuePair<Vector2, Vector2>>>();
            foreach (KeyValuePair<Vector2, Vector2> e in oneway)
                for (int x = Mathf.FloorToInt((Mathf.Min(e.Key.x, e.Value.x) - 3f) / Cell); x <= Mathf.FloorToInt((Mathf.Max(e.Key.x, e.Value.x) + 3f) / Cell); x++) for (int z = Mathf.FloorToInt((Mathf.Min(e.Key.y, e.Value.y) - 3f) / Cell); z <= Mathf.FloorToInt((Mathf.Max(e.Key.y, e.Value.y) + 3f) / Cell); z++)
                { List<KeyValuePair<Vector2, Vector2>> l; if (!ow.TryGetValue(Key(x, z), out l)) ow[Key(x, z)] = l = new List<KeyValuePair<Vector2, Vector2>>(); l.Add(e); }
            int n1 = 0, n2 = 0;
            foreach (Seg s in segs)
            {
                if (!Drivable(s)) continue; Vector2 m = (s.a + s.b) * 0.5f, d = (s.b - s.a).normalized; List<KeyValuePair<Vector2, Vector2>> l;
                if (ow.TryGetValue(Key(Mathf.FloorToInt(m.x / Cell), Mathf.FloorToInt(m.y / Cell)), out l)) foreach (KeyValuePair<Vector2, Vector2> e in l) { if (Dist(m, e.Key, e.Value) > 2f) continue; float k = Vector2.Dot(d, (e.Value - e.Key).normalized); if (Mathf.Abs(k) > 0.8f) { s.one = k > 0f ? 1 : -1; break; } }
                segsAt[s.na].Add(s); segsAt[s.nb].Add(s); if (s.one != 0) n1++; n2++;
            }
            Debug.Log("[Ortakoy] streets for cars " + n2 + " one-way " + n1);
        }

        /// <summary>A traffic car on the quarter's streets or on the motorway decks.</summary>
        public class Way : TrafficRail.IRailRoute
        {
            public OrtakoyMap m; public bool OnRamp { get { return deck != null; } } public bool Dead; public float Cap = 9f;
            Seg seg; bool fwd; float at; Deck deck; int i; float off; readonly List<Vector3> trail = new List<Vector3>();
            public void OnSeg(object s, bool f, float t) { seg = (Seg)s; fwd = f; at = t; Cap = seg.r.w > 8f ? 13f : 8.5f; off = Off(); }
            public void OnDeck(object d, int k, int lane) { deck = (Deck)d; i = k; off = Lane(lane); Cap = deck.kind == 'M' ? 21f : 14f; }
            float Lane(int k) { return deck.kind == 'M' ? (k - 1) * 3.7f : k == 0 ? -1.75f : 1.75f; }
            float Off() { float w = seg.r.w; if (seg.one != 0) return w > 8f ? 2.4f * (m.carRng.Next(2) * 2 - 1) : 0f; return Mathf.Min(2.6f, w * 0.25f); }
            Vector3 SegPoint(float t) { Vector2 a = fwd ? seg.a : seg.b, b = fwd ? seg.b : seg.a, d = (b - a).normalized, q = a + d * t + new Vector2(d.y, -d.x) * off; return Offset + m.On(q, Lift[seg.r.kind] + 0.02f); }
            Vector3 DeckPoint(int k) { return Offset + deck.p[k] + SideOf(deck, k) * off + Vector3.up * 0.03f; }
            public Vector3 Start() { Vector3 p = seg != null ? SegPoint(at) : DeckPoint(i); trail.Add(p); return p; }
            public float StartYaw { get { if (seg != null) { Vector2 d = fwd ? seg.b - seg.a : seg.a - seg.b; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; } Vector3 e = deck.p[Mathf.Min(i + 1, deck.p.Length - 1)] - deck.p[Mathf.Max(0, i - 1)]; return Mathf.Atan2(e.x, e.z) * Mathf.Rad2Deg; } }
            void Put(List<Vector3> path, Vector3 p) { if (trail.Count > 0 && (trail[trail.Count - 1] - p).sqrMagnitude < 0.3f) return; path.Add(p); trail.Add(p); if (trail.Count > 90) trail.RemoveRange(0, 30); }
            void Bend(List<Vector3> path, Vector3 a, Vector3 c, Vector3 b) { for (int k = 1; k <= 5; k++) { float t = k / 5f; Put(path, Vector3.Lerp(Vector3.Lerp(a, c, t), Vector3.Lerp(c, b, t), t)); } }
            public void Extend(List<Vector3> path, System.Random rng)
            {
                for (int n = 0; n < 14; n++)
                {
                    if (Dead) { Vector3 e = path[path.Count - 1], f = path.Count > 1 ? (e - path[path.Count - 2]).normalized : Vector3.forward; path.Add(e + f * 4f); trail.Add(e + f * 4f); continue; }
                    if (deck != null) StepDeck(path, rng); else StepSeg(path, rng);
                }
            }
            void StepDeck(List<Vector3> path, System.Random rng)
            {
                if (i + 1 >= deck.p.Length)
                {
                    List<Deck> mm = m.decks.FindAll(q => q.kind == 'M');
                    if (deck == mm[0]) { deck = mm[1]; i = 1; Put(path, DeckPoint(i)); return; }
                    if (deck == mm[1]) { Dead = true; return; }
                    Deck old = deck; if (old == m.decks.Find(q => q.kind == 'R')) { deck = mm[0]; i = Nearest(deck, old.p[old.p.Length - 1]) + 3; off = Lane(2); Cap = 21f; Put(path, DeckPoint(i)); return; }
                    Vector2 e = new Vector2(old.p[old.p.Length - 1].x, old.p[old.p.Length - 1].z), d2 = (e - new Vector2(old.p[old.p.Length - 3].x, old.p[old.p.Length - 3].z)).normalized; Seg best = null; float bd = 30f; bool bf = true;
                    foreach (Seg s in m.segs) { if (!m.Drivable(s)) continue; float q = Dist(e, s.a, s.b); if (q > bd) continue; bool f = Vector2.Dot(s.b - s.a, d2) > 0f; if (s.one != 0 && f != (s.one > 0)) continue; bd = q; best = s; bf = f; }
                    if (best == null) { Dead = true; return; }
                    deck = null; OnSeg(best, bf, 0f); Vector2 a0 = bf ? best.a : best.b, b0 = bf ? best.b : best.a; at = Mathf.Clamp(Vector2.Dot(e - a0, (b0 - a0).normalized) + 12f, 1f, (b0 - a0).magnitude); Put(path, SegPoint(at)); return;
                }
                i++; float dc = (deck.p[i] - deck.p[i - 1]).magnitude; if (dc < 2f && i + 1 < deck.p.Length) i++;
                // round the front of the terminal: slow
                if (deck.kind == 'M') { float fs = FS(deck.p[i].x, deck.p[i].z); Cap = fs > 1060f ? 8f : fs > 800f ? 13f : 21f; List<Deck> rr = m.decks.FindAll(q => q.kind == 'R'); if (deck != m.decks.Find(q => q.kind == 'M') && rr.Count > 1 && off > 2f && i == Nearest(deck, rr[1].p[0]) && rng.NextDouble() < 0.6) { deck = rr[1]; i = 2; off = Lane(1); Cap = 14f; } }
                Put(path, DeckPoint(i));
            }
            void StepSeg(List<Vector3> path, System.Random rng)
            {
                float len = (seg.b - seg.a).magnitude, end = len - Mathf.Min(5.5f, len * 0.35f);
                if (at + 6f < end) { at += 5f; Put(path, SegPoint(at)); return; }
                if (at < end) { at = end; Put(path, SegPoint(at)); }
                int node = fwd ? seg.nb : seg.na; Vector2 din = (fwd ? seg.b - seg.a : seg.a - seg.b).normalized, c = m.nodes[node]; Seg to = null; bool tf = true; double sum = 0;
                foreach (Seg s in m.segsAt[node])
                {
                    if (s == seg) continue; bool f = s.na == node; if (s.one != 0 && f != (s.one > 0)) continue; Vector2 d = (f ? s.b - s.a : s.a - s.b).normalized; float k = Vector2.Dot(d, din); if (k < -0.75f) continue;
                    double w = k > 0.8f ? 4 : 1; if (s.r.w > 7f) w *= 2; sum += w; if (rng.NextDouble() * sum < w) { to = s; tf = f; }
                }
                Vector3 p0 = SegPoint(at); float keep = off; bool same = to != null && to.one != 0 && seg.one != 0;
                if (to == null) { to = seg; tf = !fwd; }
                bool turn = to == seg; seg = to; fwd = tf; Cap = seg.r.w > 8f ? 13f : 8.5f; off = same && seg.r.w > 8f ? Mathf.Clamp(keep, -2.4f, 2.4f) : Off(); len = (seg.b - seg.a).magnitude; at = Mathf.Min(5.5f, len * 0.35f);
                Vector3 p1 = SegPoint(at), mid = Offset + m.On(c, Lift[seg.r.kind] + 0.02f); if (turn) mid += new Vector3(din.x, 0f, din.y) * 3f; else mid += new Vector3(din.y, 0f, -din.x) * off * 0.8f; mid.y = (p0.y + p1.y) * 0.5f; Bend(path, p0, mid, p1);
            }
            public float GroundY(Vector3 p)
            {
                float best = 1e9f, y = p.y;
                for (int k = 1; k < trail.Count; k++)
                {
                    float ax = trail[k - 1].x, az = trail[k - 1].z, bx = trail[k].x - ax, bz = trail[k].z - az, l = bx * bx + bz * bz; if (l < 0.0001f) continue;
                    float t = Mathf.Clamp01(((p.x - ax) * bx + (p.z - az) * bz) / l), dx = p.x - ax - bx * t, dz = p.z - az - bz * t, d = dx * dx + dz * dz; if (d < best) { best = d; y = Mathf.Lerp(trail[k - 1].y, trail[k].y, t); }
                }
                return y;
            }
        }

        static readonly string[] CarIds = { "sedan", "sedan", "taxi", "suv", "coupe", "luxury", "pickup", "minivan", "truck", "sport", "sedan", "taxi", "minivan", "motorcycle" };
        void CarTick(Vector3 w)
        {
            carTick -= Time.deltaTime; if (carTick > 0f || segsAt == null || qaEmpty) return; carTick = 0.25f;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                Vehicle v = cars[i]; if (v == null || !v.IsAlive) { cars.RemoveAt(i); continue; }
                if (v.driver != null || v == Vehicle.LastPlayerCar || v.claimed || v.missionTarget) continue;
                float d = (v.transform.position - w).magnitude; Way y = v.Rail != null ? v.Rail.Route as Way : null;
                if (d > 460f || y != null && y.Dead && (d > 60f || v.Rail.StuckFor > 1f) || v.Rail != null && v.Rail.StuckFor > 40f && d > 40f) { cars.RemoveAt(i); Destroy(v.gameObject); }
            }
            int max = GInput.Light ? 9 : 30; for (int n = 0; n < 2 && cars.Count < max; n++) SpawnCar(w);
        }
        void SpawnCar(Vector3 w)
        {
            Vector3 l = w - Offset; Vector3 eye = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            for (int t = 0; t < 40; t++)
            {
                Way y = new Way { m = this }; float top = 330f;
                if (t % 2 == 0)
                {
                    Deck d = decks[carRng.Next(decks.Count)]; int i = carRng.Next(2, Mathf.Max(3, d.p.Length - 6)); float q = (d.p[i] - l).magnitude; if (q > 430f || q < 60f) continue; top = 430f; y.OnDeck(d, i, d.kind == 'M' ? carRng.Next(3) : carRng.Next(2));
                }
                else
                {
                    List<Seg> c; int cx = Mathf.FloorToInt(l.x / Cell) + carRng.Next(-11, 12), cz = Mathf.FloorToInt(l.z / Cell) + carRng.Next(-11, 12); if (!cells.TryGetValue(Key(cx, cz), out c)) continue;
                    Seg s = c[carRng.Next(c.Count)]; if (!Drivable(s)) continue; float len = (s.b - s.a).magnitude; if (len < 7f || s.r.w < 6f && carRng.Next(3) > 0) continue; y.OnSeg(s, s.one != 0 ? s.one > 0 : carRng.Next(2) == 0, len * 0.3f);
                }
                Vector3 p = y.Start(), e = p - w; float dist = e.magnitude; if (dist < 55f || dist > top || dist < 130f && Vector3.Dot(e.normalized, eye) > 0.5f && CamSees(p)) continue;
                bool near = false; foreach (Vehicle o in Vehicle.All) if (o != null && (o.transform.position - p).sqrMagnitude < 150f) { near = true; break; } if (near) continue;
                Vehicle v = VehicleFactory.Spawn(CarIds[carRng.Next(CarIds.Length)], p + Vector3.up * 0.1f, y.StartYaw, false, true); if (v == null) return; TrafficLook.Dress(v);
                v.cruise = true; v.aiSpeed = 11f; TrafficRail rail = v.gameObject.AddComponent<TrafficRail>(); rail.Cruise = 10.5f + (float)carRng.NextDouble() * 5f; v.Rail = rail;
                rail.InitRoute(v, y, new List<Vector3> { p }, carRng.Next()); cars.Add(v); return;
            }
        }
        static bool CamSees(Vector3 p) { Camera c = Camera.main; return c != null && !Physics.Linecast(c.transform.position, p + Vector3.up * 1.5f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore); }
        void CarsOff() { foreach (Vehicle v in cars) if (v != null && v.driver == null && v != Vehicle.LastPlayerCar) Destroy(v.gameObject); cars.Clear(); }
        public string QaCars() { int mv = 0, dk = 0; float sp = 0f; foreach (Vehicle v in cars) if (v != null && v.Rail != null && v.Rail.Active) { if (v.Rail.Speed > 1f) mv++; sp += v.Rail.Speed; if (v.transform.position.y - WorldHeight(v.transform.position) > 3f) dk++; } return "cars=" + cars.Count + " moving=" + mv + " on decks=" + dk + " avg=" + (cars.Count > 0 ? sp / cars.Count * 3.6f : 0f).ToString("0") + "km/h"; }
    }
}

namespace ViceCity
{
    /// <summary>
    /// 7.1: Istanbul Airport on the plain behind the bridge, after the real one: one long hall under a vaulted roof of repeated
    /// modules with a lens of daylight in each, check-in islands, security, five piers (A B D F G), the tulip tower, two runways.
    /// Airlines, shops and flights are invented.
    /// </summary>
    public partial class OrtakoyMap
    {
        static readonly float[] Piers = { -250f, -125f, 0f, 125f, 250f }; static readonly string[] PierName = { "A", "B", "D", "F", "G" };
        const float Hs0 = 1200f, Hs1 = 1350f, Ht = 300f, Fl = 0.3f;   // the hall: from, to, half its width, floor height

        static Vector3 AP(float s, float t, float y) { return FP(s, t, Plain + y); }
        void AB(string mat, float s, float t, float y, float ss, float st, float sy, bool solid = false)
        {
            Vector3 p = AP(s, t, y); OBox(M(mat, p, solid), p, BrR * st * 0.5f, Vector3.up * sy * 0.5f, BrD * ss * 0.5f);
        }
        void AQ(string mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 o, float u = 1f, float v = 1f) { Quad(M(mat, (a + c) * 0.5f, false), a, b, c, d, Vector2.zero, new Vector2(u, v), o); }
        static Quaternion Look(float s) { return Quaternion.LookRotation(BrD * s); }
        GameObject AT(string s, float ps, float pt, float y, int dir, float w, float h, Color c) { return Txt(root, s, AP(ps, pt, y), Look(dir), new Vector2(w, h), c); }
        GameObject ATs(string s, float ps, float pt, float y, int dir, float w, float h, Color c) { return Txt(root, s, AP(ps, pt, y), Quaternion.LookRotation(BrR * dir), new Vector2(w, h), c); }

        void AirportMaterials()
        {
            mats["signGreen"] = MaterialLibrary.Cloth(new Color(0.03f, 0.36f, 0.2f)); mats["signBlue"] = MaterialLibrary.Cloth(new Color(0.04f, 0.2f, 0.52f));
            mats["lampBlue"] = MaterialLibrary.Neon(new Color(0.3f, 0.55f, 1f), "brblue"); mats["lampRed"] = MaterialLibrary.Neon(new Color(1f, 0.2f, 0.25f), "brred");
            mats["apFloor"] = MaterialLibrary.Textured("ApFloor", Stones(new Color(0.83f, 0.82f, 0.8f), 4, 4, false), 0.75f); mats["apWhite"] = MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.94f));
            mats["apWood"] = MaterialLibrary.Cloth(new Color(0.72f, 0.5f, 0.3f)); mats["apDark"] = MaterialLibrary.Cloth(new Color(0.12f, 0.13f, 0.16f)); mats["apSky"] = MaterialLibrary.Neon(new Color(0.95f, 0.97f, 1f), "apsky");
            mats["apCeil"] = MaterialLibrary.Neon(new Color(0.27f, 0.275f, 0.285f), "apceil"); mats["apCeil2"] = MaterialLibrary.Neon(new Color(0.21f, 0.22f, 0.235f), "apceil2"); mats["apGlass"] = MaterialLibrary.Glass("apGlass", new Color(0.62f, 0.78f, 0.86f, 0.28f)); mats["apScreen"] = MaterialLibrary.Neon(new Color(0.06f, 0.16f, 0.36f), "apscreen"); mats["apTeal"] = MaterialLibrary.Cloth(new Color(0.05f, 0.5f, 0.55f));
            mats["skinA"] = MaterialLibrary.Cloth(new Color(0.93f, 0.76f, 0.62f)); mats["skinB"] = MaterialLibrary.Cloth(new Color(0.78f, 0.57f, 0.42f)); if (!mats.ContainsKey("pink")) mats["pink"] = mats["red"];
            mats["apron"] = MaterialLibrary.Textured("ApApron", Stones(new Color(0.6f, 0.6f, 0.58f), 2, 2, false), 0.1f); mats["apSeat"] = MaterialLibrary.Cloth(new Color(0.2f, 0.22f, 0.27f)); mats["apBelt"] = MaterialLibrary.Cloth(new Color(0.08f, 0.08f, 0.09f));
        }

        // ---------------------------------------------------------------- the land on the other side
        void FarLand()
        {
            System.Action<float, float, float, float, float> grid = (s0, s1, t0, t1, st2) =>
            {
                for (float s = s0; s < s1 - 0.1f; s += st2) for (float t = t0; t < t1 - 0.1f; t += st2)
                {
                    Vector3 a = FP(s, t, FarH(s, t)), b = FP(s, t + st2, FarH(s, t + st2)), c = FP(s + st2, t + st2, FarH(s + st2, t + st2)), d = FP(s + st2, t, FarH(s + st2, t));
                    if (Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)) < -3f) continue; Part m = M("grass", a, true); Flat(m, a, b, c, 8f); Flat(m, a, c, d, 8f);
                }
            };
            grid(-100f, 900f, -800f, 800f, 20f); grid(-100f, 900f, -2400f, -800f, 50f); grid(-100f, 900f, 800f, 2400f, 50f); grid(900f, 4100f, -2400f, 2400f, 100f);
            // woods on the slopes beside the road
            System.Random q = new System.Random(77); List<Vector2> keep = new List<Vector2>(); int want = GInput.Light ? 420 : 1300;
            for (int i = 0; i < want * 3 && keep.Count < want; i++)
            {
                float s = 20f + 1000f * (float)q.NextDouble(), t = -900f + 1800f * (float)q.NextDouble(); if (Mathf.Abs(t) < 34f || s > 880f && Mathf.Abs(t) < 340f) continue;
                Vector3 g = FP(s, t, FarH(s, t)); if (g.y < 2f) continue; keep.Add(new Vector2(g.x, g.z)); float k = 0.8f + 0.7f * (float)q.NextDouble(); string lf = q.Next(3) == 0 ? "leaf2" : q.Next(2) == 0 ? "leaf0" : "leaf1";
                Box(M("trunk", g, Mathf.Abs(t) < 120f), g + Vector3.up * 1.6f * k, new Vector3(0.36f * k, 3.6f * k, 0.36f * k)); if (lf == "leaf2") Lathe(M(lf, g, false), g, new[] { new Vector2(0.3f, 1.2f), new Vector2(2.3f * k, 2.2f * k), new Vector2(1.3f * k, 6f * k), new Vector2(0f, 10f * k) }, 7); else { Blob(lf, g, g + Vector3.up * 5f * k, 2.6f * k); Blob(lf, g, g + new Vector3(1f, 6.4f * k, 0.6f), 1.7f * k); }
            }
        }

        // ---------------------------------------------------------------- outside
        void Airport()
        {
            AirGround(); Hall(); for (int i = 0; i < 5; i++) Pier(i); Tower();
            AT("İSTANBUL HAVALİMANI", Hs0 - 22.4f, 0f, 24.6f, 1, 96f, 6.4f, new Color(0.1f, 0.14f, 0.22f)); AT("İSTANBUL HAVALİMANI", 1106f, 0f, 3.3f, 1, 34f, 3f, Color.white);
            AB("apTeal", 1107f, 0f, 3f, 1f, 40f, 4.4f, true);
        }
        void AirGround()
        {
            // forecourt, kerb, car parks
            AB("walk", 1187f, 0f, 0.05f, 22f, 2f * Ht + 20f, 0.5f, true); AB("walk", 1158f, 0f, 0.0f, 6f, 440f, 0.34f, true);
            for (int s = -1; s <= 1; s += 2)
            {
                AB("road", 1130f, s * 150f, 0.0f, 48f, 210f, 0.3f, true);
                for (int r = 0; r < 4; r++) for (int i = 0; i < 34; i++)
                {
                    float ps = 1111f + r * 11.5f + (r % 2) * 0.5f, pt = s * (52f + i * 5.8f); AB("line", ps, pt, 0.17f, 5f, 0.12f, 0.02f);
                }
                AB("signBlue", 1106.3f, s * 60f, 3.2f, 0.2f, 1.8f, 1.8f); AT("P", 1106.1f, s * 60f, 3.2f, 1, 1.3f, 1.4f, Color.white); AB("iron", 1106.4f, s * 60f, 1.4f, 0.1f, 0.1f, 2.8f);
                for (int i = 0; i < 5; i++) { Vector3 b = AP(1158f, s * (40f + i * 45f), 0.1f); AB("steel", 1158f, s * (40f + i * 45f), 5f, 0.16f, 0.16f, 10f); AB("lamp", 1158f, s * (40f + i * 45f), 10f, 2.6f, 0.4f, 0.14f); lamps.Add(b + Vector3.up * 8f); }
            }
            // apron, taxiways, runways
            AB("apron", 1545f, 0f, -0.02f, 390f, 940f, 0.3f, true);
            for (int s = -1; s <= 1; s += 2)
            {
                AB("road", 2350f, s * 430f, -0.02f, 2000f, 26f, 0.3f, true); AB("road", 2350f, s * RunT, -0.02f, 2500f, 56f, 0.34f, true);
                foreach (float c in new[] { 1420f, 2100f, 2800f, 3340f }) AB("road", c, s * (430f + RunT) * 0.5f, -0.03f, 26f, RunT - 430f, 0.3f, true);
                for (int i = 0; i < 80; i++) { AB("line", 1130f + i * 31f, s * RunT, 0.16f, 17f, 0.9f, 0.02f); if (i % 2 == 0) for (int k = -1; k <= 1; k += 2) { AB("lamp", 1130f + i * 31f, s * RunT + k * 29f, 0.35f, 0.3f, 0.3f, 0.3f); } AB("yellow", 1380f + i * 24f, s * 430f, 0.14f, 14f, 0.22f, 0.02f); }
                for (int k = -1; k <= 1; k += 2) AB("line", 2350f, s * RunT + k * 26f, 0.16f, 2440f, 0.8f, 0.02f);
                for (int e = -1; e <= 1; e += 2) for (int i = -5; i <= 5; i++) if (i != 0) AB("line", 2350f + e * 1212f, s * RunT + i * 4.1f, 0.16f, 34f, 1.8f, 0.02f);
                for (int e = -1; e <= 1; e += 2) { GameObject n = Txt(root, s > 0 ? (e < 0 ? "35R" : "17L") : (e < 0 ? "35L" : "17R"), AP(2350f + e * 1165f, s * RunT, 0.2f), Quaternion.LookRotation(Vector3.down, -BrD * e), new Vector2(26f, 20f), Color.white); n.name = "Rwy"; }
            }
            AB("yellow", 1725f, 0f, 0.14f, 0.24f, 860f, 0.02f);
            // cargo hangars and the fire station beside the apron
            for (int i = 0; i < 4; i++) { float t = -395f; AB(i % 2 == 0 ? "apWhite" : "beige", 1430f + i * 62f, t, 8f, 50f, 46f, 16f, true); AB("apTeal", 1430f + i * 62f, t + 23.2f, 13.6f, 50f, 0.3f, 2f); AB("apDark", 1430f + i * 62f, t + 23.2f, 5.5f, 38f, 0.3f, 11f); }
            AB("red", 1440f, 395f, 5f, 44f, 30f, 10f, true); for (int i = 0; i < 4; i++) AB("apWhite", 1425f + i * 10f, 379.8f, 3f, 7.5f, 0.3f, 6f);
        }
        const float RunT = 640f;

        // ---------------------------------------------------------------- the hall
        void Hall()
        {
            float mid = (Hs0 + Hs1) * 0.5f, dep = Hs1 - Hs0; const int Nt = 15, Ns = 4; float mt = 2f * Ht / Nt, ms = dep / Ns;
            AB("apFloor", mid, 0f, 0f, dep, 2f * Ht, Fl * 2f, true);
            // vaulted roof: every module swells up and opens in a lens of daylight
            System.Func<float, float, float> roof = (u, v) => 20f + 6.5f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 0.55f - 0.45f * Mathf.Sqrt(u * u + v * v) * 0.7f), 0.7f);
            const int G = 8;
            for (int a = 0; a < Nt; a++) for (int b = -1; b < Ns; b++)
            {
                float t0 = -Ht + a * mt, s0 = b < 0 ? Hs0 - 22f : Hs0 + b * ms, sz = b < 0 ? 22f : ms;
                for (int i = 0; i < G; i++) for (int j = 0; j < G; j++)
                {
                    Vector3[] p = new Vector3[4]; float cu = (i + 0.5f) / G * 2f - 1f, cv = (j + 0.5f) / G * 2f - 1f;
                    for (int k = 0; k < 4; k++) { float u = (i + (k == 1 || k == 2 ? 1 : 0)) / (float)G * 2f - 1f, v = (j + (k >= 2 ? 1 : 0)) / (float)G * 2f - 1f; p[k] = AP(s0 + (v * 0.5f + 0.5f) * sz, t0 + (u * 0.5f + 0.5f) * mt, b < 0 ? Mathf.Lerp(20.3f, roof(u, v), 0.35f) : roof(u, v)); }
                    bool lens = false; Vector3 up = Vector3.up * 0.5f;
                    AQ((Mathf.Abs(cu) > 0.8f || Mathf.Abs(cv) > 0.8f) ? "apCeil2" : "apCeil", p[0], p[1], p[2], p[3], Vector3.down); AQ(lens ? "glass" : "steel", p[0] + up, p[1] + up, p[2] + up, p[3] + up, Vector3.up);
                }
                if (b >= 0) for (int up = 0; up < 2; up++)   // the lens of daylight, a slanting almond, seen from both sides
                {
                    const int K = 10; Vector3 la = Vector3.zero, lb = Vector3.zero;
                    for (int k = 0; k <= K; k++)
                    {
                        float q = k / (float)K * 2f - 1f, w = 0.24f * (1f - q * q); System.Func<float, Vector3> at = o => { float u = q * 0.48f + o * 0.8f, v = q * 0.64f - o * 0.6f; return AP(s0 + (v * 0.5f + 0.5f) * sz, t0 + (u * 0.5f + 0.5f) * mt, roof(u, v) + (up == 0 ? -0.28f : 0.75f)); };
                        Vector3 a1 = at(w), b1 = at(-w); if (k > 0) AQ(up == 0 ? "apSky" : "glass", la, lb, b1, a1, up == 0 ? Vector3.down : Vector3.up); la = a1; lb = b1;
                    }
                }
            }
            AB("apWhite", Hs0 - 22f, 0f, 20.5f, 0.5f, 2f * Ht, 1.3f);
            for (int a = 0; a <= Nt; a++) for (int b = 0; b <= Ns; b++)   // tree-like columns
            {
                float t = Mathf.Clamp(-Ht + a * mt, -Ht + 1f, Ht - 1f), s = Mathf.Clamp(Hs0 + b * ms, Hs0 + 1f, Hs1 - 1f); if (b == Ns && System.Array.Exists(Piers, q => Mathf.Abs(q - t) < 14f)) continue;
                Vector3 g = AP(s, t, 0.2f); Lathe(M("apWhite", g, true), g, new[] { new Vector2(0.75f, 0f), new Vector2(0.55f, 1.2f), new Vector2(0.5f, 12f), new Vector2(1.2f, 16f), new Vector2(3.6f, 20f), new Vector2(3.6f, 20.4f) }, 10);
            }
            // glass front with its doors, sides and back
            Glazing(Hs0, -Ht, Ht, 20f, new[] { -210f, -105f, 0f, 105f, 210f }, 11f);
            Glazing(Hs1, -Ht, Ht, 20f, Piers, 22f);
            for (int k = -1; k <= 1; k += 2) { AB("apWhite", mid, k * Ht, 10f, dep, 0.6f, 20f, true); for (int i = 0; i < 12; i++) AB("glass", Hs0 + 8f + i * 12f, k * (Ht + 0.34f), 11f, 9f, 0.06f, 12f); }
            for (int i = 0; i < 5; i++)
            {
                float t = -210f + i * 105f; AB("apDark", Hs0 - 0.6f, t, 5.2f, 1.2f, 12f, 1.6f); AT("KAPI " + (i + 1) + "   GİDİŞ", Hs0 - 1.3f, t, 5.2f, 1, 10f, 1.1f, Color.white);
                // the first scan right behind the doors
                for (int k = -1; k <= 1; k++) { float x = t + k * 3.6f; AB("apWhite", Hs0 + 12f, x - 1.1f, 1.5f, 0.7f, 0.25f, 2.6f, true); AB("apWhite", Hs0 + 12f, x + 1.1f, 1.5f, 0.7f, 0.25f, 2.6f, true); AB("apTeal", Hs0 + 12f, x, 2.9f, 0.7f, 2.5f, 0.3f); }
                for (int k = -1; k <= 1; k += 2) { AB("apDark", Hs0 + 12f, t + k * 7.6f, 1.15f, 2.4f, 1.5f, 1.5f, true); AB("apBelt", Hs0 + 12f, t + k * 7.6f, 0.7f, 7f, 1f, 0.5f, true); Person(Hs0 + 14f, t + k * 9.3f, 180f, 3); }
            }
            // check-in islands
            for (int i = 0; i < 8; i++) Island(i, -236f + i * 67.4f);
            // boards and signs over the crossing
            for (int k = -1; k <= 1; k += 2) FlightBoard(1217f, k * 68f);
            AB("apTeal", 1292f, 0f, 6.8f, 0.4f, 200f, 1.6f); AT("GÜVENLİK   ·   PASAPORT KONTROLÜ   ·   TÜM KAPILAR  A  B  D  F  G", 1291.6f, 0f, 6.8f, 1, 120f, 1.1f, Color.white);
            for (int k = -1; k <= 1; k += 2) { AB("steel", 1292f, k * 99f, 3.4f, 0.4f, 0.4f, 6.6f, true); AB("steel", 1292f, k * 50f, 3.4f, 0.4f, 0.4f, 6.6f, true); }
            // security: a glass wall with ways through
            for (int i = 0; i < 24; i++)
            {
                float t = -264f + i * 23f; bool way = System.Array.Exists(new[] { -210f, -105f, 0f, 105f, 210f }, q => Mathf.Abs(q - t) < 11.6f);
                if (!way) { AB("apGlass", 1297f, t, 1.6f, 0.1f, 22f, 2.6f, true); AB("steel", 1297f, t, 2.95f, 0.16f, 22.6f, 0.1f); continue; }
                for (int k = -1; k <= 1; k += 2) { AB("apWhite", 1297f, t + k * 5.2f, 1.2f, 3.4f, 2f, 1.9f, true); AB("glass", 1297f, t + k * 5.2f, 2.5f, 3f, 1.8f, 0.8f); AB("apTeal", 1297f, t + k * 5.2f, 3.1f, 3.6f, 2.2f, 0.25f); Person(1297f, t + k * 7.4f, 90f * k, 3); }
            }
            // shops behind security: an arcade in the middle of the hall
            string[] names = { "DUTY FREE", "LOKUM & BAHARAT", "SİMİT KÖŞESİ", "KİTAP · DERGİ", "SAAT & GÖZLÜK", "ÇAY BAHÇESİ", "PARFÜMERİ", "HALI · ÇİNİ", "ELEKTRONİK", "KAHVE DURAĞI" }; string[] fc = { "gold", "red", "yellow", "blue", "apDark", "green", "purple", "apTeal", "steel", "apWood" };
            for (int i = 0; i < 10; i++)
            {
                float t = -262f + i * 58.2f; if (System.Array.Exists(Piers, q => Mathf.Abs(q - t) < 16f)) t += t < 0f ? -18f : 18f; t = Mathf.Clamp(t, -280f, 280f); float w = 24f;
                AB("apWhite", 1346f, t, 3f, 1f, w, 5.6f, true); AB("apWood", 1341f, t - w * 0.5f, 3f, 10f, 0.4f, 5.6f, true); AB("apWood", 1341f, t + w * 0.5f, 3f, 10f, 0.4f, 5.6f, true); AB("apWhite", 1341f, t, 5.8f, 10.6f, w + 0.4f, 0.3f); AB(fc[i], 1335.7f, t, 5.2f, 0.3f, w, 1.2f);
                AT(names[i], 1335.4f, t, 5.2f, 1, w * 0.8f, 0.85f, i == 2 ? new Color(0.1f, 0.1f, 0.1f) : Color.white); AB("lamp", 1341f, t, 5.5f, 1f, w * 0.8f, 0.08f);
                for (int r = 0; r < 4; r++) { AB("apWhite", 1344.8f, t, 0.9f + r * 1.05f, 0.9f, w - 2f, 0.1f); for (int k = 0; k < 18; k++) { string[] gc = { "red", "gold", "blue", "green", "pink", "white", "purple", "yellow" }; AB(gc[(k * 3 + r * 5 + i) % 8], 1344.7f, t - w * 0.5f + 2f + k * (w - 4f) / 17f, 1.22f + r * 1.05f, 0.4f, 0.55f, 0.5f); } }
                AB("apDark", 1338.5f, t + w * 0.25f, 0.85f, 1f, 5f, 1.1f, true); Person(1340f, t + w * 0.25f, 180f, i % 4); if (i % 2 == 0) for (int k = 0; k < 3; k++) AB("apWood", 1338.8f, t - 8f + k * 3f, 0.75f, 1.4f, 1.4f, 0.9f, true);
            }
            // seats and planters between
            for (int i = 0; i < 12; i++) { float t = -275f + i * 50f; Seats(1311f, t, 6, 1); Seats(1313f, t, 6, -1); if (i % 2 == 0) { Vector3 g = AP(1318f, t + 12f, Fl); Lathe(M("apWhite", g, true), g, new[] { new Vector2(1.5f, 0f), new Vector2(1.7f, 0.8f), new Vector2(0f, 0.8f) }, 12); Blob("leaf0", g, g + Vector3.up * 2.4f, 1.5f); Blob("leaf1", g, g + Vector3.up * 3.6f, 1f); Box(M("trunk", g, false), g + Vector3.up * 1.4f, new Vector3(0.2f, 2f, 0.2f)); } }
            Arrivals();
        }
        void Glazing(float s, float t0, float t1, float h, float[] doors, float dw)
        {
            float st = 4f; int n = Mathf.RoundToInt((t1 - t0) / st);
            for (int i = 0; i < n; i++)
            {
                float t = t0 + (i + 0.5f) * st; bool open = System.Array.Exists(doors, d => Mathf.Abs(d - t) < dw * 0.5f); float y0 = open ? 6f : 0.2f;
                AB("apGlass", s, t, (h + y0) * 0.5f, 0.08f, st, h - y0, true); AB("apWhite", s, t - st * 0.5f, (h + y0) * 0.5f, 0.3f, 0.14f, h - y0); if (open) AB("steel", s, t, 6f, 0.4f, st, 0.2f);
                foreach (float y in new[] { 4f, 8f, 12f, 16f }) if (y > y0) AB("apWhite", s, t, y, 0.16f, st, 0.08f);
            }
        }
        static readonly string[] Lines = { "WEEK AIR", "BOĞAZ HAVA", "ANKA UÇUŞ", "KIZILELMA", "MAVİ KANAT", "TURNA JET", "LODOS AIR", "ANADOLU EKSPRES" };
        void Island(int i, float t)
        {
            string[] c = { "red", "blue", "apTeal", "red", "softblue", "yellow", "purple", "green" }; string nm = ((char)('A' + i)).ToString();
            AB("apBelt", 1252f, t, 0.55f, 40f, 1.8f, 0.5f, true); AB("apWhite", 1252f, t, 4.4f, 42f, 1.2f, 1.4f); AB(c[i], 1252f, t, 3.6f, 42f, 1.3f, 0.25f);
            for (int k = -1; k <= 1; k += 2)
            {
                for (int d = 0; d < 9; d++)
                {
                    float s = 1235f + d * 4.3f; AB("apWhite", s, t + k * 3f, 0.9f, 2.6f, 0.8f, 1.2f, true); AB(c[i], s, t + k * 3.42f, 0.9f, 2.6f, 0.04f, 0.9f); AB("apDark", s - 0.7f, t + k * 2.8f, 1.75f, 0.6f, 0.08f, 0.4f); AB("apBelt", s + 2.1f, t + k * 2.6f, 0.55f, 1f, 2.4f, 0.35f, true);
                    AB("apScreen", s, t + k * 1.35f, 3.1f, 2.2f, 0.08f, 0.6f); if (d % 2 == 0) Person(s, t + k * 2f, 90f * k, i % 4);
                }
                // the queue
                for (int q = 0; q < 10; q++) AB("iron", 1236f + q * 3.6f, t + k * 7f, 0.75f, 0.06f, 0.06f, 0.95f); AB(c[i], 1252f, t + k * 7f, 1.15f, 33f, 0.02f, 0.07f);
                ATs(Lines[i] + "  ·  CHECK-IN", 1252f, t + k * 0.64f, 4.4f, -k, 26f, 0.95f, new Color(0.1f, 0.12f, 0.2f));
            }
            for (int e = -1; e <= 1; e += 2) { float s = 1252f + e * 23.4f; AB("apDark", s, t, 4f, 1.4f, 1.4f, 7.4f, true); AT(nm, s + e * 0.74f, t, 6.5f, -e, 1.1f, 1.5f, new Color(1f, 0.8f, 0.2f)); }
        }
        void FlightBoard(float s, float t)
        {
            AB("apDark", s, t, 8.2f, 0.5f, 26f, 6.2f); for (int k = -1; k <= 1; k += 2) AB("steel", s, t + k * 12f, 2.7f, 0.3f, 0.3f, 5f, true);
            AB("apScreen", s - 0.28f, t, 8.2f, 0.06f, 25.4f, 5.7f); AT("GİDİŞLER  ·  DEPARTURES", s - 0.34f, t, 10.5f, 1, 14f, 0.8f, Color.white);
            string[] f = { "09:10   WK 501   LOS ANGELES        E   D7    CHECK-IN", "09:25   BH 214   ANKARA             B   B2    BİNİŞ", "09:40   AU 088   İZMİR              C   A4    BİNİŞ", "10:05   KE 730   LONDRA             D   F9    ZAMANINDA", "10:20   MK 119   TRABZON            F   G1    ZAMANINDA", "10:45   TJ 602   TOKYO              G   F3    GECİKMELİ", "11:10   LD 045   ANTALYA            H   A8    ZAMANINDA" };
            for (int i = 0; i < f.Length; i++) AT(f[i], s - 0.34f, t, 9.6f - i * 0.62f, 1, 22f, 0.5f, i == 0 ? new Color(0.45f, 1f, 0.6f) : new Color(1f, 0.82f, 0.35f));
        }
        void Seats(float s, float t, int n, int dir)
        {
            AB("steel", s, t, 0.62f, 0.12f, n * 0.75f, 0.08f); for (int i = 0; i < n; i++) { float x = t + (i - (n - 1) * 0.5f) * 0.75f; AB("apSeat", s, x, 0.74f, 0.55f, 0.62f, 0.1f); AB("apSeat", s + dir * 0.3f, x, 1.1f, 0.08f, 0.62f, 0.7f); if ((i * 7 + (int)(t + 300f)) % 5 == 0) Person(s, x, dir > 0 ? 180f : 0f, (i + (int)t) & 3, true); }
            AB("steel", s, t - n * 0.3f, 0.45f, 0.4f, 0.08f, 0.4f); AB("steel", s, t + n * 0.3f, 0.45f, 0.4f, 0.08f, 0.4f);
            GameObject g = new GameObject("SeatBox"); g.transform.SetParent(root, false); g.transform.localPosition = AP(s, t, 0.8f); g.transform.localRotation = Look(1f); g.AddComponent<BoxCollider>().size = new Vector3(n * 0.75f, 1f, 0.6f);
        }
        /// <summary>A still figure (staff at the desks, people on the seats). yaw 0 looks along the bridge direction.</summary>
        void Person(float s, float t, float yaw, int look, bool sit = false)
        {
            Vector3 b = AP(s, t, Fl + (sit ? 0.1f : 0f)); Quaternion q = Look(1f) * Quaternion.Euler(0f, yaw, 0f); Vector3 r = q * Vector3.right, u = Vector3.up, f = q * Vector3.forward;
            string[] top = { "blue", "apDark", "red", "softblue" }, skin = { "skinA", "skinB" }; int k = ((int)(s * 3f + t * 7f) & 7); Part body = M(top[look & 3], b, false), leg = M("apDark", b, false), sk = M(skin[k & 1], b, false), hair = M(k % 3 == 0 ? "trunk" : "iron", b, false);
            float h = sit ? 0.42f : 0.85f;
            for (int e = -1; e <= 1; e += 2)
            {
                if (sit) { OBox(leg, b + r * e * 0.12f + u * 0.5f + f * 0.22f, r * 0.08f, u * 0.08f, f * 0.24f); OBox(leg, b + r * e * 0.12f + u * 0.22f + f * 0.42f, r * 0.08f, u * 0.24f, f * 0.08f); } else OBox(leg, b + r * e * 0.12f + u * 0.42f, r * 0.09f, u * 0.42f, f * 0.1f);
                OBox(body, b + r * e * 0.3f + u * (h + 0.3f) + f * 0.06f, r * 0.07f, u * 0.28f, f * 0.08f); OBox(sk, b + r * e * 0.3f + u * (h + 0.02f) + f * 0.1f, r * 0.06f, u * 0.06f, f * 0.06f);
            }
            OBox(body, b + u * (h + 0.3f), r * 0.23f, u * 0.31f, f * 0.13f); OBox(sk, b + u * (h + 0.78f), r * 0.14f, u * 0.16f, f * 0.15f); OBox(hair, b + u * (h + 0.95f), r * 0.155f, u * 0.05f, f * 0.165f); if ((k & 2) != 0) OBox(hair, b + u * (h + 0.75f) - f * 0.15f, r * 0.155f, u * 0.2f, f * 0.03f);
        }
        void Arrivals()
        {
            // the end of the hall: baggage belts and the place where families wait
            float t = 284f; AB("apTeal", 1262f, 271f, 5.6f, 0.4f, 26f, 1.4f); AT("GELİŞ   ·   BAGAJ ALIM", 1261.7f, 271f, 5.6f, 1, 20f, 1f, Color.white);
            for (int i = 0; i < 2; i++)
            {
                float s = 1236f + i * 34f; AB("apDark", s, t - 4f, 0.65f, 20f, 5f, 0.7f, true); AB("apBelt", s, t - 4f, 1.02f, 20.6f, 5.6f, 0.06f); AB("steel", s, t - 4f, 1.4f, 14f, 1.6f, 0.9f, true);
                string[] bc = { "red", "blue", "apDark", "green", "purple", "gold", "apTeal" }; for (int k = 0; k < 14; k++) { float a = k / 14f * Mathf.PI * 2f; AB(bc[k % 7], s + Mathf.Cos(a) * 9f, t - 4f + Mathf.Sin(a) * 2f, 1.35f, 0.75f, 0.45f, 0.6f); }
                AB("apScreen", s, t + 2f, 4f, 3.4f, 0.2f, 1.2f); ATs("BAGAJ " + (i + 1), s, t + 1.86f, 4f, 1, 3f, 0.8f, Color.white);
            }
        }

        // ---------------------------------------------------------------- piers, aeroplanes, tower
        const float PierS1 = 1672f;
        void Pier(int i)
        {
            float t = Piers[i], len = PierS1 - Hs1, mid = (Hs1 + PierS1) * 0.5f; string n = PierName[i];
            AB("apFloor", mid, t, 0f, len, 22f, Fl * 2f, true); AB("apCeil", mid, t, 9.4f, len + 2f, 24f, 0.5f); AB("steel", mid, t, 9.8f, len + 3f, 25f, 0.4f); for (int k = 0; k < 16; k++) AB("apSky", Hs1 + 12f + k * 20f, t, 9.1f, 9f, 5f, 0.08f);
            for (int k = -1; k <= 1; k += 2)
            {
                int m = Mathf.RoundToInt(len / 6f); for (int j = 0; j < m; j++) { float s = Hs1 + (j + 0.5f) * 6f; AB("apGlass", s, t + k * 11f, 4.8f, 6f, 0.08f, 9f, true); AB("apWhite", s - 3f, t + k * 11f, 4.8f, 0.2f, 0.35f, 9f); }
                AB("steel", mid, t + k * 11f, 0.9f, len, 0.16f, 0.12f);
            }
            AB("apGlass", PierS1, t, 4.8f, 0.08f, 22f, 9f, true); AB("apTeal", Hs1 + 1f, t, 7f, 0.4f, 12f, 1.8f); AT(n + " KAPILARI   1 – 12", Hs1 + 0.7f, t, 7f, 1, 10.5f, 1.2f, Color.white);
            for (int k = 0; k < 3; k++)   // moving walkways (they only look like it)
            {
                float s = Hs1 + 62f + k * 92f; AB("apBelt", s, t, 0.33f, 60f, 1.5f, 0.1f); for (int e = -1; e <= 1; e += 2) { AB("apGlass", s, t + e * 0.85f, 0.85f, 60f, 0.06f, 0.9f, true); AB("apBelt", s, t + e * 0.85f, 1.32f, 60.4f, 0.14f, 0.1f); }
            }
            int g = 0;
            for (int j = 0; j < 6; j++) for (int k = -1; k <= 1; k += 2)
            {
                g++; float s = Hs1 + 40f + j * 51f; AB("apDark", s, t + k * 10.5f, 5.4f, 5f, 0.3f, 1.5f); ATs(n + g, s, t + k * 10.3f, 5.4f, k, 3f, 1.2f, new Color(1f, 0.8f, 0.2f));
                AB("apWhite", s - 4f, t + k * 8.6f, 0.85f, 2.4f, 0.8f, 1.1f, true); if ((g + i) % 2 == 0) Person(s - 4f, t + k * 9.5f, -90f * k, 0); Seats(s + 8f, t + k * 5.2f, 7, 1); Seats(s + 10f, t + k * 5.2f, 7, -1);
                bool plane = j > 0 && !(i == 0 && k < 0 && j > 4) && !(i == 4 && k > 0); if (!plane || GInput.Light && j % 2 == 0) continue;
                // the jet bridge reaches the plane's front door; the plane stands nose in, its tail towards the next pier
                AB("steel", s, t + k * 15.5f, 5.2f, 3.4f, 9f, 3.2f); AB("apGlass", s, t + k * 15.5f, 5.4f, 3.5f, 8f, 1.4f); AB("iron", s, t + k * 18f, 2f, 0.8f, 0.8f, 4f, true);
                Liner(root, AP(s + 3.4f, t + k * 37f, 0.14f), Quaternion.LookRotation(-BrR * k), (i * 5 + g) % 8, true, 0.82f);
            }
        }
        static Mesh[] linerParts; static readonly string[] LinerTail = { "red", "blue", "apTeal", "gold", "softblue", "yellow", "purple", "green" };
        /// <summary>An airliner: white fuselage, swept wings, two engines, the tail in the airline's colour. Nose along +z, wheels at 0.</summary>
        GameObject Liner(Transform parent, Vector3 pos, Quaternion rot, int line, bool solid, float size)
        {
            if (linerParts == null)
            {
                Part body = new Part(), wing = new Part(), tail = new Part(), dark = new Part(); Vector3 up = Vector3.up;
                Vector2[] prof = { new Vector2(0f, 20f), new Vector2(0.8f, 19.5f), new Vector2(1.5f, 18.3f), new Vector2(2f, 16.4f), new Vector2(2.15f, 14f), new Vector2(2.15f, -9f), new Vector2(1.7f, -14f), new Vector2(0.9f, -18.4f), new Vector2(0.25f, -20.6f), new Vector2(0f, -20.7f) };
                for (int i = 1; i < prof.Length; i++) for (int s = 0; s < 16; s++)
                {
                    float a0 = s / 16f * Mathf.PI * 2f, a1 = (s + 1) / 16f * Mathf.PI * 2f; System.Func<int, float, Vector3> q = (k, a) => new Vector3(Mathf.Cos(a) * prof[k].x, 4.2f + Mathf.Sin(a) * prof[k].x + (prof[k].y < -9f ? (-9f - prof[k].y) * 0.1f : 0f), prof[k].y);
                    Vector3 o = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f), (prof[i].y > 14f ? 0.6f : prof[i].y < -9f ? -0.3f : 0f)); Quad(body, q(i - 1, a0), q(i - 1, a1), q(i, a1), q(i, a0), Vector2.zero, Vector2.one, o);
                }
                for (int k = -1; k <= 1; k += 2)
                {
                    Slab(wing, new Vector3(k * 1.6f, 3.2f, 4.5f), new Vector3(k * 1.6f, 3.2f, -3.4f), new Vector3(k * 18.4f, 4.7f, -7f), new Vector3(k * 18.4f, 4.7f, -4.9f), 0.36f); Slab(tail, new Vector3(k * 18.4f, 4.6f, -5f), new Vector3(k * 18.4f, 4.6f, -7f), new Vector3(k * 18.9f, 6.6f, -7.9f), new Vector3(k * 18.9f, 6.6f, -6.9f), 0.12f);
                    Slab(wing, new Vector3(k * 0.7f, 5.4f, -15.4f), new Vector3(k * 0.7f, 5.4f, -19f), new Vector3(k * 6.8f, 5.9f, -20.4f), new Vector3(k * 6.8f, 5.9f, -18.9f), 0.2f);
                    Vector3 e = new Vector3(k * 6.2f, 2.3f, 3.4f); for (int s = 0; s < 14; s++) { float a0 = s / 14f * Mathf.PI * 2f, a1 = (s + 1) / 14f * Mathf.PI * 2f; Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f), f = Vector3.forward; Quad(wing, e + d0 * 1.2f + f * 1.6f, e + d1 * 1.2f + f * 1.6f, e + d1 * 0.95f - f * 2.6f, e + d0 * 0.95f - f * 2.6f, Vector2.zero, Vector2.one, d0 + d1); Tri(dark, e + f * 1.5f, e + d0 * 1.1f + f * 1.6f, e + d1 * 1.1f + f * 1.6f, Vector2.zero, Vector2.zero, Vector2.zero, f); Tri(dark, e - f * 2.6f, e + d0 * 0.95f - f * 2.6f, e + d1 * 0.95f - f * 2.6f, Vector2.zero, Vector2.zero, Vector2.zero, -f); }
                    OBox(wing, e + new Vector3(0f, 1.1f, -0.6f), Vector3.right * 0.15f, up * 0.5f, Vector3.forward * 1.4f);
                    for (int w = 0; w < 26; w++) OBox(dark, new Vector3(k * 2.12f, 4.75f, 13.4f - w * 0.95f), Vector3.right * 0.05f, up * 0.2f, Vector3.forward * 0.14f); foreach (float z in new[] { 14.6f, -11.2f }) OBox(dark, new Vector3(k * (z > 0f ? 2.06f : 1.92f), 4.4f, z), Vector3.right * 0.07f, up * 0.95f, Vector3.forward * 0.04f);
                    OBox(dark, new Vector3(k * 2.6f, 0.55f, -1.6f), Vector3.right * 0.4f, up * 0.55f, Vector3.forward * 0.9f); OBox(wing, new Vector3(k * 2.6f, 1.9f, -1.6f), Vector3.right * 0.1f, up * 1f, Vector3.forward * 0.1f);
                }
                for (int w = -1; w <= 1; w++) OBox(dark, new Vector3(w * 0.62f, 5.15f, 17.35f), Vector3.right * 0.28f, (up + Vector3.back * 0.9f).normalized * 0.36f, (Vector3.forward + up * 0.9f).normalized * 0.22f);
                OBox(dark, new Vector3(0f, 0.45f, 14.4f), Vector3.right * 0.3f, up * 0.45f, Vector3.forward * 0.45f); OBox(wing, new Vector3(0f, 1.5f, 14.4f), Vector3.right * 0.08f, up * 0.9f, Vector3.forward * 0.08f);
                Slab(tail, new Vector3(0f, 6.2f, -13.2f), new Vector3(0f, 6.1f, -19.6f), new Vector3(0f, 12.4f, -21.4f), new Vector3(0f, 12.4f, -18.7f), 0.3f, true);
                linerParts = new Mesh[4]; Part[] ps = { body, wing, tail, dark }; for (int i = 0; i < 4; i++) { Mesh m = new Mesh { name = "Liner" + i }; m.SetVertices(ps[i].v); m.SetNormals(ps[i].n); m.SetUVs(0, ps[i].uv); m.SetTriangles(ps[i].t, 0); m.RecalculateBounds(); m.UploadMeshData(true); linerParts[i] = m; }
            }
            GameObject g = new GameObject("Liner"); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = Vector3.one * size;
            string[] mt = { "apWhite", "steel", LinerTail[line], "apDark" }; for (int i = 0; i < 4; i++) { GameObject c = new GameObject("Mesh"); c.transform.SetParent(g.transform, false); c.AddComponent<MeshFilter>().sharedMesh = linerParts[i]; MeshRenderer r = c.AddComponent<MeshRenderer>(); r.sharedMaterial = mats[mt[i]]; if (i == 3) r.shadowCastingMode = ShadowCastingMode.Off; }
            for (int k = -1; k <= 1; k += 2) Txt(g.transform, Lines[line], new Vector3(k * 2.24f, 5.75f, 8f), Quaternion.Euler(0f, -90f * k, 0f), new Vector2(8f, 0.95f), new Color(0.08f, 0.1f, 0.3f));
            if (solid) { BoxCollider b = g.AddComponent<BoxCollider>(); b.center = new Vector3(0f, 3.6f, 0f); b.size = new Vector3(4f, 4.6f, 38f); for (int k = -1; k <= 1; k += 2) { BoxCollider e = g.AddComponent<BoxCollider>(); e.center = new Vector3(k * 6.2f, 2.4f, 2.8f); e.size = new Vector3(2.4f, 2.6f, 4.4f); } }
            return g;
        }
        static void Slab(Part m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float th, bool upright = false)
        {
            Vector3 n = upright ? Vector3.right : Vector3.up, h = n * th * 0.5f, mid = (a + b + c + d) * 0.25f; Quad(m, a + h, b + h, c + h, d + h, Vector2.zero, Vector2.one, n); Quad(m, a - h, b - h, c - h, d - h, Vector2.zero, Vector2.one, -n);
            Vector3[] p = { a, b, c, d }; for (int i = 0; i < 4; i++) { Vector3 q = p[i], r = p[(i + 1) % 4]; Quad(m, q - h, r - h, r + h, q + h, Vector2.zero, Vector2.one, (q + r) * 0.5f - mid); }
        }
        void Tower()
        {
            Vector3 b = AP(1165f, 350f, 0f);   // the tulip
            Lathe(M("apWhite", b, true), b, new[] { new Vector2(8f, 0f), new Vector2(6.4f, 8f), new Vector2(4.6f, 30f), new Vector2(4.4f, 46f), new Vector2(5.6f, 58f), new Vector2(8.6f, 68f), new Vector2(10.4f, 75f), new Vector2(10.6f, 77f) }, 18);
            Lathe(M("glass", b, false), b, new[] { new Vector2(10.4f, 77f), new Vector2(11f, 82f) }, 18); Lathe(M("apWhite", b, false), b, new[] { new Vector2(11.4f, 82f), new Vector2(10.8f, 84f), new Vector2(6f, 88f), new Vector2(0f, 89f) }, 18);
            for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), r = new Vector3(-d.z, 0f, d.x); Part w = M("steel", b, false); Vector3 pv = Vector3.zero; for (int k = 0; k <= 8; k++) { float u = k / 8f; Vector3 p = b + d * Mathf.Lerp(5.2f, 12.6f, u * u) + Vector3.up * Mathf.Lerp(40f, 92f, u); if (k > 0) OBox(w, (p + pv) * 0.5f, r * Mathf.Lerp(2.6f, 0.5f, u), Vector3.Cross(r, (p - pv).normalized) * 0.3f, (p - pv) * 0.52f); pv = p; } }
            Box(M("lampRed", b, false), b + Vector3.up * 93f, new Vector3(0.9f, 0.9f, 0.9f)); AB("apWhite", 1165f, 350f, 4f, 40f, 30f, 8f, true); AB("glass", 1144.9f, 350f, 4.4f, 0.2f, 26f, 4f);
        }

        // ---------------------------------------------------------------- life: planes that land and take off, taxis, the flight to L.A.
        bool qaEmpty;
        string QaAhead(Vehicle c) { Vehicle b = null; float bd = 30f; foreach (Vehicle o in cars) if (o != null && o.Rail != null) { Vector3 d = o.transform.position - c.transform.position; if (d.magnitude < bd && Vector3.Dot(d.normalized, c.transform.forward) > 0.8f) { bd = d.magnitude; b = o; } } return b == null ? "-" : bd.ToString("0") + "m " + (b.Rail.Speed * 3.6f).ToString("0") + "kmh lim" + b.Rail.Limiter + (b.Rail.Active ? "" : " off"); }
        /// <summary>QA: the player really drives from the Barbaros ramp over the bridge to the terminal and back onto the bridge.</summary>
        IEnumerator QaRide(GameManager g)
        {
            qaEmpty = true; CarsOff();
            List<Deck> mm = decks.FindAll(q => q.kind == 'M'); Deck r = decks.Find(q => q.kind == 'R'); List<Vector3> way = new List<Vector3>();
            for (int i = 1; i < r.p.Length; i++) way.Add(Offset + r.p[i]); for (int i = Nearest(mm[0], r.p[r.p.Length - 1]) + 6; i < mm[0].p.Length; i++) way.Add(Offset + mm[0].p[i] + SideOf(mm[0], i) * (i < 400 ? 1.8f : 0f)); for (int i = 1; i < 180; i++) way.Add(Offset + mm[1].p[i]);
            Vehicle c = VehicleFactory.Spawn("sedan", way[0] + Vector3.up * 0.6f, Quaternion.LookRotation(way[2] - way[0]).eulerAngles.y, false, false); g.Player.EnterVehicle(c); yield return new WaitForSecondsRealtime(1.5f); int at = 0; float t0 = Time.time, lane = 1f, log = 0f, stuck = 0f, off = 0f;
            while (at < way.Count - 4 && Time.time - t0 < 330f && stuck < 8f)
            {
                Vector3 p = c.transform.position; for (int k = at; k < Mathf.Min(way.Count, at + 12); k++) if ((way[k] - p).sqrMagnitude < (way[at] - p).sqrMagnitude) at = k;
                Vector3 d = way[Mathf.Min(way.Count - 1, at + 3 + (int)(c.SpeedKmh / 25f))] - p; Vector3 rt = new Vector3(d.z, 0f, -d.x).normalized; bool busy = QaAhead(c) != "-"; lane = Mathf.MoveTowards(lane, busy ? -1f : 1f, Time.deltaTime * 0.8f); d += rt * lane * (at < r.p.Length ? 1.75f : 1.8f); float a = Mathf.DeltaAngle(c.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), want = Mathf.Abs(a) > 12f ? 30f : 85f;
                Vehicle.QaSteer = Mathf.Clamp(a / 25f, -1f, 1f); Vehicle.QaThrottle = c.SpeedKmh > want ? -0.3f : 1f; stuck = c.SpeedKmh < 3f ? stuck + Time.deltaTime : 0f; off = Mathf.Max(off, Mathf.Abs(p.y - way[at].y));
                if (Time.time > log) { log = Time.time + 12f; Debug.Log("[QA] look ride " + (Time.time - t0).ToString("000") + "s " + at + "/" + way.Count + " kmh=" + c.SpeedKmh.ToString("0") + " dy=" + (p.y - way[at].y).ToString("0.0") + " hp=" + c.health.ToString("0") + " ahead=" + QaAhead(c) + " " + QaCars()); if (at > 560 && at < 640) off += 0f; }
                yield return null;
            }
            foreach (Collider h in Physics.OverlapSphere(c.transform.position + Vector3.up, 5f, ~0, QueryTriggerInteraction.Ignore)) if (!h.transform.IsChildOf(c.transform)) Debug.Log("[QA] look near " + h.transform.root.name + "/" + h.name + " " + (h.GetComponent<Renderer>() != null ? h.GetComponent<Renderer>().sharedMaterial.name : "") + " layer " + h.gameObject.layer);
            Vehicle.QaSteer = Vehicle.QaThrottle = 0f; Debug.Log("[QA] look ride end " + at + "/" + way.Count + " worst dy=" + off.ToString("0.0") + " stuck=" + stuck.ToString("0") + " at " + (c.transform.position - Offset));
        }
        /// <summary>QA: every lane of the bridge and its approach at full speed, straight on.</summary>
        IEnumerator QaBridge(GameManager g, bool busy)
        {
            if (!busy) { qaEmpty = true; CarsOff(); } float L = (BrB - BrA).magnitude; Vehicle c = VehicleFactory.Spawn(busy ? "sedan" : "sport", Offset + FP(-L + 30f, 6f, 66.2f), 0f, false, false); g.Player.EnterVehicle(c); BumpWatch w = c.gameObject.AddComponent<BumpWatch>(); Rigidbody b = c.GetComponent<Rigidbody>();
            foreach (float way in new[] { 1f, -1f }) foreach (float t in busy ? new[] { 4.2f, 8f } : new[] { 2f, 4.2f, 6f, 8f, 10.4f })
            {
                float s0 = way > 0f ? -L - 60f : 160f, tt = t * way; Vector3 p = FP(s0, tt, DeckDown(s0) + 0.3f), f = BrD * way; c.transform.SetPositionAndRotation(Offset + p, Quaternion.LookRotation(f)); b.position = Offset + p; b.rotation = Quaternion.LookRotation(f); b.linearVelocity = f * 38f; b.angularVelocity = Vector3.zero; c.health = c.maxHealth;
                BumpWatch.Tag = "bridge t=" + tt; w.Reset0(); Physics.SyncTransforms(); float t0 = Time.time, far = 0f;
                while (Time.time - t0 < 30f) { Vector3 q = b.position - Offset; far = (q - p).magnitude; if (far > L + 200f) break; float side = FT(q.x, q.z) - tt, a = Mathf.DeltaAngle(c.transform.eulerAngles.y, Quaternion.LookRotation(f - BrR * Mathf.Clamp(side * 0.04f, -0.2f, 0.2f)).eulerAngles.y); Vehicle.QaSteer = Mathf.Clamp(a / 12f, -1f, 1f); Vehicle.QaThrottle = 1f; yield return new WaitForFixedUpdate(); }
                Debug.Log("[bump sum] bridge t=" + tt + " m=" + far.ToString("0") + " s=" + (Time.time - t0).ToString("0.0") + " bumps=" + BumpWatch.Count + " worst=" + BumpWatch.Worst.ToString("0.0") + " kmh=" + c.SpeedKmh.ToString("0"));
            }
            Vehicle.QaSteer = Vehicle.QaThrottle = 0f; Debug.Log("[bump sum] done");
        }
        /// <summary>QA: every pavement on foot: up from the road, down, up from behind, along it. Only places without a real wall in the way are told.</summary>
        void QaFeet(GameManager g)
        {
            CharacterController cc = g.Player.GetComponent<CharacterController>(); int mask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), n = 0, wall = 0, bad = 0, told = 0; RaycastHit h; Dictionary<string, int> why = new Dictionary<string, int>(); string[] nm = { "up", "down", "behind", "along" };
            foreach (Seg s in segs)
            {
                if (!(s.r.kind == 1 || s.r.kind == 2 && s.r.w > 5f) || s.r.bridge || s.r.hidden || (s.b - s.a).magnitude < 4f) continue; Vector2 d = (s.b - s.a).normalized, m = (s.a + s.b) * 0.5f; float hw = s.r.w * 0.5f;
                foreach (float sd in new[] { 1f, -1f }) for (int k = 0; k < 4; k++)
                {
                    Vector2 o = new Vector2(d.y, -d.x) * sd; if (OnRoad(m + o * (hw + 1f), s.r, 0.9f)) continue;
                    Vector2 from = m + o * (k == 0 ? hw - 0.9f : k == 1 ? hw + 0.9f : k == 2 ? hw + 2.9f : hw + 0.9f) - (k == 3 ? d * 1.5f : Vector2.zero), dir = k == 0 ? o : k == 3 ? d : -o; float go = k == 3 ? 3f : 1.7f;
                    Vector3 r = Ground(from.x, from.y, 3f), f = new Vector3(dir.x, 0f, dir.y); if (!Physics.Raycast(r, Vector3.down, out h, 8f, mask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.7f) continue;
                    if (Physics.CheckCapsule(h.point + Vector3.up * 0.95f, h.point + Vector3.up * 1.5f, 0.42f, mask, QueryTriggerInteraction.Ignore)) continue;
                    cc.enabled = false; g.Player.transform.position = h.point + Vector3.up * 0.1f; cc.enabled = true; Vector3 p0 = g.Player.transform.position; for (float t = 0f; t < go / 3f + 0.25f; t += 0.02f) cc.Move((f * 3f + Vector3.down * 3f) * 0.02f);
                    Vector3 p = g.Player.transform.position, e = p - p0; n++; if (e.x * f.x + e.z * f.z >= go) continue;
                    RaycastHit q; if (Physics.CapsuleCast(p + Vector3.up * 0.95f - f * 0.1f, p + Vector3.up * 1.5f - f * 0.1f, 0.33f, f, out q, 0.7f, mask, QueryTriggerInteraction.Ignore) && q.normal.y < 0.6f) { wall++; continue; }
                    bad++; string near = ""; if (Physics.CapsuleCast(p + Vector3.up * 0.4f - f * 0.1f, p + Vector3.up * 0.9f - f * 0.1f, 0.3f, f, out q, 0.7f, mask, QueryTriggerInteraction.Ignore)) near = q.collider.name + (q.collider.GetComponent<MeshRenderer>() != null ? ":" + q.collider.GetComponent<MeshRenderer>().sharedMaterial.name : "") + " n=" + q.normal.ToString("0.0") + " h=" + (q.point.y - p.y).ToString("0.00");
                    string key = nm[k] + " " + near.Split(' ')[0]; int c0; why.TryGetValue(key, out c0); why[key] = c0 + 1; if (told++ < 45) Debug.Log("[kerb] " + nm[k] + " got=" + (e.x * f.x + e.z * f.z).ToString("0.0") + "/" + go + " dy=" + e.y.ToString("0.00") + " " + s.r.name + " w=" + s.r.w + " at " + (p - Offset).ToString("0.0") + " " + near);
                }
            }
            foreach (KeyValuePair<string, int> kv in why) Debug.Log("[bump sum] " + kv.Key + " = " + kv.Value); Debug.Log("[bump sum] feet n=" + n + " real walls=" + wall + " stuck without wall=" + bad); Debug.Log("[bump sum] done");
        }
        /// <summary>QA: up and down the pavements of many streets, by car and on foot.</summary>
        IEnumerator QaKerbs(GameManager g)
        {
            qaEmpty = true; CarsOff(); List<Seg> l = segs.FindAll(q => (q.r.kind == 1 || q.r.kind == 2 && q.r.w > 5f) && !q.r.bridge && !q.r.hidden && (q.b - q.a).magnitude > 9f); System.Random rn = new System.Random(4); int cars = 0, carBad = 0, feet = 0, feetBad = 0; CharacterController cc = g.Player.GetComponent<CharacterController>();
            Vehicle c = VehicleFactory.Spawn("sedan", Offset + new Vector3(0f, 60f, 0f), 0f, false, false); BumpWatch w = c.gameObject.AddComponent<BumpWatch>(); Rigidbody b = c.GetComponent<Rigidbody>(); int mask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)); RaycastHit h;
            for (int n = 0; n < 90; n++)
            {
                Seg s = l[rn.Next(l.Count)]; Vector2 d = (s.b - s.a).normalized, o = new Vector2(d.y, -d.x) * (n % 2 == 0 ? 1f : -1f), m = Vector2.Lerp(s.a, s.b, 0.5f); float hw = s.r.w * 0.5f; if (OnRoad(m + o * (hw + 1f), s.r, 0.7f)) continue;
                System.Func<Vector2, float, Vector3> top = (q, up) => { Vector3 r = Ground(q.x, q.y, 6f); return Physics.Raycast(r, Vector3.down, out h, 14f, mask, QueryTriggerInteraction.Ignore) ? h.point + Vector3.up * up : r; };
                // on foot straight across the kerb, and along the pavement
                for (int k = 0; k < 2; k++)
                {
                    Vector2 from = k == 0 ? m + o * (hw - 1f) : m + o * (hw + 0.9f) - d * 3f, dir = k == 0 ? o : d; float go = k == 0 ? 2.2f : 6f; cc.enabled = false; g.Player.transform.position = top(from, 0.15f); cc.enabled = true; Physics.SyncTransforms(); Vector3 p0 = g.Player.transform.position; float t = 0f;
                    while (t < go / 4f + 0.25f) { t += 0.02f; cc.Move((new Vector3(dir.x, 0f, dir.y) * 4f + Vector3.down * 4f) * 0.02f); }
                    Vector3 e = g.Player.transform.position - p0; float got = e.x * dir.x + e.z * dir.y; feet++;
                    if (got < go) { feetBad++; string near = ""; foreach (Collider q in Physics.OverlapSphere(g.Player.transform.position + Vector3.up * 0.9f, 0.8f, mask, QueryTriggerInteraction.Ignore)) if (q != (Collider)cc) near += " " + q.name + (q.GetComponent<MeshRenderer>() != null ? ":" + q.GetComponent<MeshRenderer>().sharedMaterial.name : ""); Debug.Log("[kerb] foot " + (k == 0 ? "across" : "along") + " got=" + got.ToString("0.0") + "/" + go + " " + s.r.name + " w=" + s.r.w + " at " + (g.Player.transform.position - Offset).ToString("0.0") + near); }
                }
                g.Player.EnterVehicle(c); Vector3 f = new Vector3(d.x + o.x * 0.5f, 0f, d.y + o.y * 0.5f).normalized; Vector2 st = m + o * (hw - 2.6f) - d * 4f; Vector3 p = top(st, 0.25f); c.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f)); b.position = p; b.rotation = Quaternion.LookRotation(f); float v0 = n % 3 == 0 ? 0f : n % 3 == 1 ? 4f : 9f; b.linearVelocity = f * v0; b.angularVelocity = Vector3.zero; c.health = c.maxHealth;
                BumpWatch.Tag = "kerb " + s.r.name + " w=" + s.r.w; w.Reset0(); Physics.SyncTransforms(); Vehicle.QaThrottle = 1f; Vehicle.QaSteer = 0f; Vector3 c0 = b.position; float upTo = v0 < 1f ? 2.2f : 0.9f, tm = 0f; while (tm < upTo) { tm += 0.02f; yield return new WaitForFixedUpdate(); } cars++; Vector3 cg = b.position - c0; cg.y = 0f; if (BumpWatch.Count > 0 || cg.magnitude < 3f) { carBad++; Debug.Log("[kerb] car v0=" + v0 + " moved=" + cg.magnitude.ToString("0.0") + " bumps=" + BumpWatch.Count + " " + BumpWatch.Tag + " at " + (b.position - Offset).ToString("0.0")); }
                g.Player.ForceExitVehicle(); yield return null;
            }
            Vehicle.QaThrottle = 0f; Debug.Log("[bump sum] kerbs cars=" + cars + " bad=" + carBad + "  feet=" + feet + " bad=" + feetBad); Debug.Log("[bump sum] done");
        }
        /// <summary>QA: is every lane of the decks solid and free, and can one walk from the kerb to the last gate?</summary>
        void QaPath()
        {
            Physics.SyncTransforms(); int mask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)); RaycastHit h;
            for (int di = 0; di < decks.Count; di++)
            {
                Deck d = decks[di]; int holes = 0, steps = 0, walls = 0; string first = "";
                foreach (float o in d.kind == 'M' ? new[] { -3.7f, 0f, 3.7f } : new[] { -1.75f, 1.75f }) for (int i = 1; i < d.p.Length; i++)
                {
                    Vector3 a = Offset + d.p[i - 1] + SideOf(d, i - 1) * o, b = Offset + d.p[i] + SideOf(d, i) * o; string w = " " + (d.p[i]).ToString("0") + "/" + o;
                    if (!Physics.Raycast(b + Vector3.up * 2.5f, Vector3.down, out h, 12f, mask, QueryTriggerInteraction.Ignore)) { holes++; if (first.Length < 900) first += " HOLE" + w; } else if (Mathf.Abs(h.point.y - b.y) > 0.2f) { steps++; if (first.Length < 900) first += " STEP" + (h.point.y - b.y).ToString("0.0") + h.collider.name + w; }
                    if (i > 2 && i < d.p.Length - 1 && Physics.SphereCast(a + Vector3.up * 1.25f, 0.8f, (b - a).normalized, out h, (b - a).magnitude, mask, QueryTriggerInteraction.Ignore)) { walls++; if (first.Length < 900) first += " WALL " + (h.collider.GetComponent<Renderer>() != null ? h.collider.GetComponent<Renderer>().sharedMaterial.name : h.collider.name) + " dy" + (h.point.y - b.y).ToString("0.0") + w; }
                }
                Debug.Log("[QA] look deck " + di + d.kind + " pts=" + d.p.Length + " len=" + d.s[d.s.Length - 1].ToString("0") + " holes=" + holes + " steps=" + steps + " walls=" + walls + first);
            }
            string walk = ""; Vector2[][] ways = { new[] { new Vector2(1180f, 0f), new Vector2(1340f, 0f), new Vector2(1600f, -6.5f) }, new[] { new Vector2(1180f, 105f), new Vector2(1333f, 105f), new Vector2(1333f, 250f), new Vector2(1650f, 256f) }, new[] { new Vector2(1180f, -210f), new Vector2(1333f, -210f), new Vector2(1333f, -250f), new Vector2(1650f, -243f) }, new[] { new Vector2(1225f, 0f), new Vector2(1225f, 270f) } };
            foreach (Vector2[] w in ways) for (int i = 1; i < w.Length; i++) { Vector3 a = Offset + AP(w[i - 1].x, w[i - 1].y, 0f), b = Offset + AP(w[i].x, w[i].y, 0f); if (Physics.CapsuleCast(a + Vector3.up * 1.1f, a + Vector3.up * 1.9f, 0.35f, (b - a).normalized, out h, (b - a).magnitude, mask, QueryTriggerInteraction.Ignore)) walk += " BLOCK " + w[i - 1] + "->" + w[i] + " after " + h.distance.ToString("0") + " " + h.collider.name; }
            Debug.Log("[QA] look walk" + (walk == "" ? " free" : walk));
            List<Vector3> rt = new List<Vector3>(); FindRoute(Offset + new Vector3(-400f, WorldHeight(Offset + new Vector3(-400f, 0f, 300f)), 300f), Offset + AP(1188f, 0f, 0f), rt); Debug.Log("[QA] look route to airport pts=" + rt.Count); FindRoute(Offset + AP(1188f, 0f, 0f), Offset + new Vector3(0f, 2f, 0f), rt); Debug.Log("[QA] look route back pts=" + rt.Count);
        }
        /// <summary>QA: -vcLook=dir;name:x,y,z,lx,ly,lz[,wait];… pictures from a free camera (A before the numbers: airport s,t,y).</summary>
        IEnumerator QaLook(string a)
        {
            string[] v = a.Split(';'); GameManager g; while ((g = GameManager.I) == null || g.Player == null || g.Phase != GamePhase.Playing || !PlayerInside) yield return null;
            yield return new WaitForSecondsRealtime(3f); CameraRig cam = CameraRig.Instance; g.UI.WorldCanvas.enabled = false; Transform ct = Camera.main.transform;
            if (v[1] == "drive") { g.UI.WorldCanvas.enabled = true; yield return QaRide(g); Application.Quit(); yield break; }
            if (v[1] == "bridge") { yield return QaBridge(g, false); Application.Quit(); yield break; }
            if (v[1] == "traffic") { yield return QaBridge(g, true); Application.Quit(); yield break; }
            if (v[1] == "feet") { QaFeet(g); Application.Quit(); yield break; }
            if (v[1] == "kerb") { yield return QaKerbs(g); Application.Quit(); yield break; }
            if (v[1] == "check") { QaPath(); Application.Quit(); yield break; }
            for (int i = 1; i < v.Length; i++)
            {
                string[] nm = v[i].Split(':'); bool ap = nm[1][0] == 'A'; string[] n = nm[1].TrimStart('A').Split(','); float[] f = new float[n.Length]; for (int k = 0; k < f.Length; k++) f[k] = F(n[k]);
                Vector3 p = ap ? AP(f[0], f[1], f[2]) : new Vector3(f[0], f[1], f[2]), l = ap ? AP(f[3], f[4], f[5]) : new Vector3(f[3], f[4], f[5]); g.Player.SetScripted(true); cam.SetCinematic(true);
                float w = f.Length > 6 ? f[6] : 3.5f, t0 = Time.realtimeSinceStartup; int fr = 0; while (Time.realtimeSinceStartup - t0 < w) { g.Player.transform.position = Offset + p + Vector3.up * 1f - (l - p).normalized * 4f; ct.position = Offset + p; ct.LookAt(Offset + l); fr++; yield return null; }
                yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(v[0] + "/" + i.ToString("00") + "_" + nm[0] + ".png"); Debug.Log("[QA] look " + nm[0] + " fps " + (fr / w).ToString("0") + " " + QaCars()); yield return null; yield return null;
            }
            Application.Quit();
        }
        Transform[] sky; int ticket; bool flying;
        void AirportStart()
        {
            foreach (string q in System.Environment.GetCommandLineArgs()) if (q.StartsWith("-vcLook=")) StartCoroutine(QaLook(q.Substring(8)));
            sky = new Transform[3]; for (int i = 0; i < 3; i++) sky[i] = Liner(root, AP(2000f, 0f, -200f), Quaternion.identity, i == 0 ? 0 : i + 2, false, 1f).transform;
            string[] id = { "taxi", "taxi", "taxi", "taxi", "sedan", "suv", "minivan", "luxury", "sedan", "pickup", "coupe", "suv" };
            for (int i = 0; i < (GInput.Light ? 5 : 12); i++)
            {
                bool tx = id[i] == "taxi"; Vector3 p = tx ? AP(1178.6f, 60f - i * 8f, 0.6f) : AP(1111f + (i % 3) * 23f, (i % 2 == 0 ? 1 : -1) * (54.9f + i * 11.6f), 0.5f); Vector3 f = tx ? -BrR : BrD;
                Vehicle v = VehicleFactory.Spawn(id[i], Offset + p, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, true, false); if (v != null) parked.Add(v);
            }
        }
        void SkyTick()
        {
            if (sky == null) return; float T = 84f;
            for (int i = 0; i < 3; i++)
            {
                if (i == 0 && flying) continue; float u = Mathf.Repeat(Time.time / T + i * 0.31f, 1f) * T; bool land = i == 1; float s, y, pitch = 0f, t = land ? -RunT : RunT;
                if (land)
                {   // in over the Bosphorus, beside the bridge, down on the western runway
                    if (u < 46f) { s = -2500f + u * 86f; y = Mathf.Max(0.4f, (1500f - s) * 0.062f); pitch = y > 0.5f ? 1f : -2f; if (y < 14f) pitch = -3.5f; }
                    else { float v = Mathf.Min(1f, (u - 46f) / 26f); s = 1456f + (1f - (1f - v) * (1f - v)) * 1500f; y = 0.3f; }
                }
                else
                {   // off towards the city and up over the bridge
                    float v = Mathf.Max(0f, u - 10f); s = 3480f - Mathf.Min(20f, v) * Mathf.Min(20f, v) * 2.1f - Mathf.Max(0f, v - 20f) * 84f; y = 0.3f + Mathf.Max(0f, v - 19f) * Mathf.Max(0f, v - 19f) * 0.28f; pitch = v > 18f ? -11f * Mathf.Clamp01((v - 18f) / 3f) : 0f;
                }
                sky[i].localPosition = AP(s, t, y); sky[i].localRotation = Look(land ? 1f : -1f) * Quaternion.Euler(pitch, 0f, 0f);
            }
        }
        string AirportPrompt(GameManager g, Vector2 p)
        {
            float s = FS(p.x, p.y), t = FT(p.x, p.y); if (s < 1190f || s > 1700f || flying) return null; bool e = GInput.GetKeyDown(KeyCode.E);
            const float Et = -236f + 4f * 67.4f;   // island E
            if (Mathf.Abs(s - 1252f) < 22f && Mathf.Abs(Mathf.Abs(t - Et) - 4.6f) < 1.7f)
            {
                if (ticket > 0) return "Biletin hazır  ·  Güvenlikten geç, D7 kapısına git";
                if (e) { if (g.SpendMoney(400f)) { ticket = 1; g.Notify("WeeK Air  ·  WK 501 Los Angeles  ·  kapı D7", UITheme.Amber); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.7f); } else g.Notify("Paran yetmiyor", UITheme.Pink); }
                return "[E]  Los Angeles bileti al  ·  $400";
            }
            float gs = Hs1 + 40f + 3 * 51f;        // gate D7: pier D, fourth pair, left side
            if (Mathf.Abs(s - gs) < 5f && t < -5f && t > -10.6f)
            {
                if (ticket == 0) return "D7  ·  Los Angeles uçağı  ·  önce E adasından bilet al";
                if (g.Wanted > 0) return "Polis peşindeyken uçağa binemezsin";
                if (e) StartCoroutine(Fly(g)); return "[E]  Uçağa bin  ·  Los Angeles";
            }
            return null;
        }
        IEnumerator Fly(GameManager g)
        {
            flying = true; ticket = 0; PlayerController pl = g.Player; CameraRig cam = CameraRig.Instance; IntroSkip ui = IntroSkip.Show(1f); Transform ct = Camera.main.transform, a = sky[0];
            g.InCutscene = true; pl.SetScripted(true); if (cam != null) cam.SetCinematic(true); if (g.Hud != null) g.Hud.SetPrompt(""); float t = 0f;
            while (t < 17f && !ui.Pressed)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.1f); float v = t, s = 2700f - Mathf.Min(8f, v) * Mathf.Min(8f, v) * 6f - Mathf.Max(0f, v - 8f) * 96f, y = 0.3f + Mathf.Max(0f, v - 7.5f) * Mathf.Max(0f, v - 7.5f) * 1.5f, pt = -13f * Mathf.Clamp01((v - 7f) / 2f);
                a.localPosition = AP(s, RunT, y); a.localRotation = Look(-1f) * Quaternion.Euler(pt, 0f, 0f); Vector3 w = Offset + a.localPosition;
                if (t < 6.5f) { ct.position = w + BrD * 34f + BrR * -22f + Vector3.up * 5.5f; ct.LookAt(w + Vector3.up * 4f); }
                else if (t < 11f) { ct.position = Offset + AP(1990f, RunT - 70f, 3f); ct.LookAt(w + Vector3.up * 4f); }
                else { ct.position = w + BrD * 60f + BrR * -38f + Vector3.up * 16f; ct.LookAt(w - BrD * 20f); }
                ui.Black = Mathf.Max(1f - t / 0.8f, (t - 15.4f) / 1.4f); yield return null;
            }
            ui.Black = 1f; pl.SetScripted(false); if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); } flying = false; ToLosAngeles(); g.InCutscene = false; g.Notify("WeeK Air  ·  Los Angeles'a hoş geldin", UITheme.Cyan);
            yield return new WaitForSecondsRealtime(0.6f); ui.Close();
        }

        // ---------------------------------------------------------------- small things far away are not drawn
        class Cull { public Renderer r; public Vector3 c; public float far, size; public int kind; }
        readonly List<Cull> culls = new List<Cull>(); int cullAt;
        static readonly string[] Tiny = { "iron", "line", "gold", "flower", "lamp", "apScreen", "apBelt", "apSeat", "skinA", "skinB", "soil", "yellow", "pink" }, Middle = { "trunk", "leaf0", "leaf1", "leaf2", "stone", "walk", "cobble", "apWood", "apDark", "apGlass", "white", "red", "blue", "green", "purple", "softblue", "tile", "plinth" };
        void AddCull(Renderer r, string mat, Vector3 key)
        {
            if (key.x > 90000f) return; float k = PhoneGuard.Weak ? 0.3f : GInput.Light ? 0.45f : 1f, far = System.Array.IndexOf(Tiny, mat) >= 0 ? 520f : System.Array.IndexOf(Middle, mat) >= 0 ? 1100f : 2700f; Bounds b = r.bounds; culls.Add(new Cull { r = r, c = b.center, far = far * k + b.extents.magnitude, size = b.extents.magnitude, kind = far < 600f ? 0 : far < 1200f ? 1 : 2 }); if (SmartBoard.On) SmartBoard.Plain(r);
        }
        void CullTick(Vector3 w)
        {
            if (culls.Count == 0) return; if (Camera.main != null) w = ShopPortals.StreetEye(Camera.main.transform.position); int n = Mathf.Min(culls.Count, culls.Count / 20 + 1);
            float bf = SmartBoard.On ? SmartBoard.Now.far : 0f;
            for (int i = 0; i < n; i++) { cullAt = (cullAt + 1) % culls.Count; CullOne(culls[cullAt], w, bf); }
        }
        static void CullOne(Cull c, Vector3 w, float bf) { if (c.r == null) return; float cf = bf > 0f ? Mathf.Min(c.far, c.size + (c.kind == 0 ? Mathf.Min(80f, bf * 0.2f) : c.kind == 1 ? bf * 0.5f : bf)) : c.far; bool on = (c.c - w).sqrMagnitude < cf * cf; if (c.r.enabled != on) c.r.enabled = on; }
        void CullNow(Vector3 w) { float bf = SmartBoard.On ? SmartBoard.Now.far : 0f; foreach (Cull c in culls) CullOne(c, w, bf); }
        void CullAll(bool on) { foreach (Cull c in culls) if (c.r != null) c.r.enabled = on; }
    }
}
