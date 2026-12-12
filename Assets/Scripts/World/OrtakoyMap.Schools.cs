using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Beşiktaş Gazi Osman Paşa Ortaokulu and Burak Reis İlkokulu on their real plots (OpenStreetMap outlines), dressed after photos:
    /// white walls over a brick-red base and the volleyball yard; grey walls with orange, yellow and green frames, the portrait and the bust.
    /// </summary>
    public partial class OrtakoyMap
    {
        const string GopName = "Beşiktaş Gazi Osman Paşa Ortaokulu", ReisName = "Burak Reis İlkokulu";
        static readonly Vector2 GopIn = new Vector2(-46f, -230f), ReisIn = new Vector2(8f, -228f);
        // level yards
        static readonly Vector2[] GopYard = { new Vector2(-33.2f, -208.9f), new Vector2(-17f, -225f), new Vector2(-31.6f, -235.4f), new Vector2(-44f, -219.5f) };
        static readonly Vector2[] ReisYard = { new Vector2(-0.8f, -242.2f), new Vector2(8.8f, -252.4f), new Vector2(37.8f, -225.3f), new Vector2(28.2f, -215.1f) };
        float gopY, reisY;

        bool IsSchool(House h) { return h.kind == 3 && (Inside(GopIn, h.p) || Inside(ReisIn, h.p)); }

        /// <summary>After reading the map: free the yards, register the two doors.</summary>
        void SchoolPlots()
        {
            Vector2[] free = { new Vector2(36f, -225f), new Vector2(-61f, -248f), new Vector2(-66f, -231f) };
            houses.RemoveAll(h => h.kind == 0 && System.Array.Exists(free, p => Inside(p, h.p)));
            spots.Add(new Spot { kind = ShopKind.School, name = GopName, p = new Vector2(-41.4f, -224.55f), n = new Vector2(0.884f, 0.467f), w = 4.4f, c = new Color(0.55f, 0.3f, 0.2f) });
            Vector2 d = (ReisYard[3] - ReisYard[0]).normalized;
            spots.Add(new Spot { kind = ShopKind.School, name = ReisName, p = ReisYard[0] + d * 7f, n = new Vector2(d.y, -d.x), w = 4.6f, c = new Color(0.3f, 0.6f, 0.35f) });
        }

        void SchoolGround()
        {
            gopY = Height(-26f, -221f) + 0.2f; reisY = Height(20f, -231f);
            Shape(GopYard, 9f, (p, h, inside, d) => inside ? gopY : Mathf.Lerp(gopY, h, Mathf.Clamp01((d - 4f) / 5f)));
            Shape(ReisYard, 7f, (p, h, inside, d) => inside ? reisY : Mathf.Lerp(reisY, h, Mathf.Clamp01((d - 3f) / 4f)));
        }

        void SchoolMaterials()
        {
            mats["scwhite"] = MaterialLibrary.Cloth(new Color(0.94f, 0.91f, 0.9f)); mats["scbrick"] = MaterialLibrary.Cloth(new Color(0.55f, 0.24f, 0.18f)); mats["sceave"] = MaterialLibrary.Cloth(new Color(0.62f, 0.33f, 0.2f));
            mats["scgrey"] = MaterialLibrary.Cloth(new Color(0.66f, 0.65f, 0.64f)); mats["scdark"] = MaterialLibrary.Cloth(new Color(0.3f, 0.3f, 0.32f)); mats["scorange"] = MaterialLibrary.Cloth(new Color(0.96f, 0.55f, 0.12f));
            mats["scyellow"] = MaterialLibrary.Cloth(new Color(0.94f, 0.83f, 0.3f)); mats["scgreen"] = MaterialLibrary.Cloth(new Color(0.62f, 0.74f, 0.3f)); mats["scolive"] = MaterialLibrary.Cloth(new Color(0.66f, 0.63f, 0.36f));
            mats["scsign"] = MaterialLibrary.Cloth(new Color(0.12f, 0.5f, 0.82f)); mats["scsky"] = MaterialLibrary.Cloth(new Color(0.35f, 0.6f, 0.88f)); mats["scskin"] = MaterialLibrary.Cloth(new Color(0.88f, 0.69f, 0.57f)); mats["scsuit"] = MaterialLibrary.Cloth(new Color(0.16f, 0.2f, 0.3f)); mats["schair"] = MaterialLibrary.Cloth(new Color(0.72f, 0.55f, 0.32f));
            mats["scbronze"] = MaterialLibrary.Cloth(new Color(0.42f, 0.3f, 0.18f)); mats["schedge"] = MaterialLibrary.Cloth(new Color(0.16f, 0.4f, 0.18f)); mats["scwallblue"] = MaterialLibrary.Cloth(new Color(0.45f, 0.68f, 0.82f));
            // Turkish flag: 3:2, crescent and star
            const int FW = 192, FH = 128; Color32 red = new Color32(227, 10, 23, 255), wh = new Color32(255, 255, 255, 255); Color32[] px = new Color32[FW * FH];
            Vector2 s0 = new Vector2(0.79f * FH, 0.5f * FH); float sr = 0.125f * FH; Vector2[] star = new Vector2[10]; for (int i = 0; i < 10; i++) { float q = Mathf.PI + i * Mathf.PI / 5f; star[i] = s0 + new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * sr * (i % 2 == 0 ? 1f : 0.382f); }
            for (int y = 0; y < FH; y++) for (int x = 0; x < FW; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f); bool w = (p - new Vector2(0.5f * FH, 0.5f * FH)).magnitude < 0.25f * FH && (p - new Vector2(0.5625f * FH, 0.5f * FH)).magnitude > 0.2f * FH;
                if (Inside(p, star)) w = true;
                px[y * FW + x] = w ? wh : red;
            }
            Texture2D t = new Texture2D(FW, FH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; t.SetPixels32(px); t.Apply(true, true);
            mats["trflag"] = MaterialLibrary.Textured("OrtFlag", t, 0.05f);
        }

        /// <summary>A flag seen from both sides; r points from the hoist to the fly.</summary>
        void Flag(Vector3 c, Vector3 r, float w)
        {
            Vector3 n = Vector3.Cross(Vector3.up, r).normalized, up = Vector3.up * w / 3f; r = r.normalized * w * 0.5f; Part m = M("trflag", c, false);
            for (int s = -1; s <= 1; s += 2) { Vector3 o = n * 0.012f * s; Quad(m, c - r - up + o, c + r - up + o, c + r + up + o, c - r + up + o, Vector2.zero, Vector2.one, n * s); }
        }
        void FlagPole(Vector3 b, Vector3 fly, float h)
        {
            Bar("white", b, b + Vector3.up * h, 0.09f, true); Flag(b + Vector3.up * (h - 0.75f) + fly.normalized * 0.95f, fly, 1.8f); Lathe(M("gold", b, false), b + Vector3.up * h, new[] { new Vector2(0.07f, 0f), new Vector2(0.07f, 0.08f), new Vector2(0f, 0.14f) }, 8);
        }
        void Board(string mat, string text, Vector3 c, Vector3 d, Vector3 o, float w, float h, Color ink, float th)
        {
            OBox(M(mat, c, false), c, d * w * 0.5f, Vector3.up * h * 0.5f, o * 0.05f);
            if (text != "") signs.Add(new Sign { text = text, p = c + o * 0.065f, yaw = Mathf.Atan2(-o.x, -o.z) * Mathf.Rad2Deg, w = w * 0.92f, h = th, c = ink });
        }

        /// <summary>A hipped roof over an oriented rectangle.</summary>
        void Hip(Vector2 c, Vector2 d, float hl, float hw, float y, float rise, string mat)
        {
            Vector2 o = new Vector2(d.y, -d.x); Vector3 a = V(c - d * hl - o * hw, y), b = V(c + d * hl - o * hw, y), e = V(c + d * hl + o * hw, y), f = V(c - d * hl + o * hw, y); float k = Mathf.Max(0f, hl - hw); Vector3 r0 = V(c - d * k, y + rise), r1 = V(c + d * k, y + rise), u = Vector3.up; Vector2 z = Vector2.zero;
            Part t = M(mat, V(c, 0f), true); Tri(t, a, b, r1, z, z, z, u); Tri(t, a, r1, r0, z, z, z, u); Tri(t, f, e, r1, z, z, z, u); Tri(t, f, r1, r0, z, z, z, u); Tri(t, b, e, r1, z, z, z, u); Tri(t, a, f, r0, z, z, z, u);
        }

        /// <summary>A band of tall sashes: white frames, dark glass, optional pale bars. s = middle along the wall, y = sill.</summary>
        void Sashes(Vector2 a, Vector2 d, Vector2 o, float s, float y, float w, float h, int n, bool bars)
        {
            Vector3 c = V(a + d * s, y + h * 0.5f), dv = V(d, 0f), on = V(o, 0f), up = Vector3.up; Part wh = M("white", c, false);
            OBox(M("glass", c, false), c + on * 0.02f, dv * w * 0.5f, up * h * 0.5f, on * 0.02f);
            for (int i = 0; i <= n; i++) OBox(wh, c + dv * (w * (i / (float)n - 0.5f)) + on * 0.05f, dv * 0.045f, up * (h * 0.5f + 0.04f), on * 0.035f);
            foreach (float q in new[] { -0.5f, 0.18f, 0.5f }) OBox(wh, c + up * h * q + on * 0.05f, dv * (w * 0.5f + 0.04f), up * 0.04f, on * 0.035f);
            OBox(M("stone", c, false), c - up * (h * 0.5f + 0.08f) + on * 0.09f, dv * (w * 0.5f + 0.12f), up * 0.04f, on * 0.11f);
            if (bars) { Part st = M("white", c, false); for (float q = -w * 0.5f + 0.14f; q < w * 0.5f; q += 0.16f) Quad(st, c + dv * (q - 0.011f) - up * h * 0.5f + on * 0.16f, c + dv * (q + 0.011f) - up * h * 0.5f + on * 0.16f, c + dv * (q + 0.011f) + up * h * 0.5f + on * 0.16f, c + dv * (q - 0.011f) + up * h * 0.5f + on * 0.16f, Vector2.zero, Vector2.one, on); for (int q = -1; q <= 1; q++) OBox(st, c + up * h * 0.46f * q + on * 0.155f, dv * w * 0.5f, up * 0.016f, on * 0.012f); }
        }

        void Schools()
        {
            SchoolMaterials();
            foreach (House h in houses) if (IsSchool(h)) { if (Inside(GopIn, h.p)) Gop(h); else Reis(h); }
        }

        // ---------------------------------------------------------------- Gazi Osman Paşa Ortaokulu
        void Gop(House h)
        {
            const float F = 3.35f; float bas = gopY + 0.06f, top = bas + 4f * F + 0.3f; Vector3 up = Vector3.up; Vector2 cen = Centre(h.p); Vector3 c = V(cen, 0f); int n = h.p.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = h.p[i], b = h.p[(i + 1) % n]; float len = (b - a).magnitude; Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); Vector3 on = V(o, 0f), dv = V(d, 0f);
                Quad(M("scwhite", c, true), V(a, bas - 1.5f), V(b, bas - 1.5f), V(b, top), V(a, top), Vector2.zero, Vector2.one, on);
                OBox(M("scbrick", c, false), V((a + b) * 0.5f, bas + 0.5f), dv * (len * 0.5f + 0.04f), up * 0.55f, on * 0.05f);                                    // brick-red base
                for (int f = 1; f < 4; f++) OBox(M("white", c, false), V((a + b) * 0.5f, bas + f * F + 0.1f), dv * (len * 0.5f + 0.04f), up * 0.07f, on * 0.07f);
                OBox(M("sceave", c, false), V((a + b) * 0.5f + o * 0.35f, top + 0.02f), dv * (len * 0.5f + 0.75f), up * 0.16f, on * 0.42f);                          // brown eaves
                bool door = (spots.Exists(s => s.kind == ShopKind.School && (s.p - (a + b) * 0.5f).sqrMagnitude < 1f)), sign = len > 9f && len < 10.5f && o.x > 0.5f;
                int g = len < 2.2f ? 0 : Mathf.Max(1, Mathf.FloorToInt(len / 4.1f)); float bw = len / Mathf.Max(1, g);
                for (int f = 0; f < 4; f++) for (int k = 0; k < g; k++)
                {
                    if (door && f == 0 || sign && f == 1) continue;
                    float s = (k + 0.5f) * bw; Vector2 w = a + d * s + o * 0.6f; if (bas + f * F + 1.2f < Land(w.x, w.y)) continue;
                    Sashes(a, d, o, s, bas + f * F + 1.15f, Mathf.Min(bw - 0.7f, 3.3f), 1.65f, 4, f < 2);
                }
                if (sign)
                {
                    Vector3 m = V((a + b) * 0.5f, bas + F + 1.75f) + on * 0.08f;
                    Board("white", "", m, dv, on, 7.3f, 1.3f, Color.white, 0f); Board("scsign", "T.C.  BEŞİKTAŞ KAYMAKAMLIĞI", m + up * 0.42f + on * 0.03f, dv, on, 7.1f, 0.34f, Color.white, 0.2f);
                    signs.Add(new Sign { text = "BEŞİKTAŞ GAZİ OSMAN PAŞA ORTAOKULU", p = m - up * 0.16f + on * 0.07f, yaw = Mathf.Atan2(-o.x, -o.y) * Mathf.Rad2Deg, w = 6.7f, h = 0.5f, c = new Color(0.01f, 0.1f, 0.36f) });
                    Vector3 p = V(b - d * 0.4f, bas + F * 2f + 0.4f) + on * 0.1f; Bar("white", p, p + on * 1.4f + up * 1.2f, 0.06f); Flag(p + on * 1.15f + up * 0.45f, -up * 0.9f + on * 0.3f, 1.5f);
                }
                if (door)
                {
                    // canopy and a step in front of the glass entrance
                    OBox(M("sceave", c, false), V((a + b) * 0.5f + o * 1.2f, bas + F + 0.15f), dv * (len * 0.5f - 0.05f), up * 0.1f, on * 1.2f); Board("scsign", "GİRİŞ", V((a + b) * 0.5f + o * 2.42f, bas + F + 0.18f), dv, on, 1.4f, 0.36f, Color.white, 0.22f);
                }
            }
            Roof(h, top + 0.12f, c, cen, 3);
            Vector2 ax = (h.p[2] - h.p[1]).normalized, ay = new Vector2(-ax.y, ax.x);
            Hip(Vector2.Lerp(h.p[2], h.p[3], 0.5f) - ax * 5.4f, ay, 8.9f, 5.9f, top + 0.16f, 2.3f, "tile"); Hip(Vector2.Lerp(h.p[9], h.p[8], 0.5f) + ax * 6.6f, ay, 8.6f, 7.1f, top + 0.16f, 2.7f, "tile");

            // ---- the yard: asphalt, volleyball, parking bays, hedge wall and railing
            Patch(GopYard, "road", 0.05f, 1.5f, 4f, true, gopY + 0.05f);
            Vector2 k0 = new Vector2(-27.4f, -221.6f), u = (GopYard[0] - GopYard[1]).normalized, v = new Vector2(-u.y, u.x); float y = gopY + 0.065f;
            System.Action<Vector2, Vector2, string, float> Line = (p, q, mat, wd) => { Vector3 a = V(p, y), b = V(q, y), f = (b - a) * 0.5f; OBox(M(mat, a, false), (a + b) * 0.5f, Vector3.Cross(up, f.normalized) * wd * 0.5f, up * 0.004f, f); };
            Vector2[] ct = Rect(k0, u, v, 7.6f, 3.7f); for (int i = 0; i < 4; i++) Line(ct[i], ct[(i + 1) % 4], "line", 0.07f);
            foreach (float s in new[] { -2.5f, 0f, 2.5f }) Line(k0 + u * s - v * 3.7f, k0 + u * s + v * 3.7f, "line", 0.07f);
            for (int s = -1; s <= 1; s += 2) Bar("steel", V(k0 + v * s * 4.1f, gopY), V(k0 + v * s * 4.1f, gopY + 2.45f), 0.08f, true);
            Part nt = M("white", V(k0, 0f), false); for (int i = 0; i <= 5; i++) Bar("white", V(k0 - v * 4.1f, gopY + 1.5f + i * 0.18f), V(k0 + v * 4.1f, gopY + 1.5f + i * 0.18f), i == 5 ? 0.045f : 0.012f); for (float s = -4f; s <= 4f; s += 0.2f) Bar("white", V(k0 + v * s, gopY + 1.5f), V(k0 + v * s, gopY + 2.4f), 0.01f);
            for (int i = 0; i < 6; i++) { Vector2 p = GopYard[1] + (GopYard[2] - GopYard[1]).normalized * (1.2f + i * 2.5f), q = p + u * 0.2f - v * 0f; Vector2 inw = (k0 - GopYard[1]).normalized; inw = new Vector2(-(GopYard[2] - GopYard[1]).normalized.y, (GopYard[2] - GopYard[1]).normalized.x); if (Vector2.Dot(inw, k0 - p) < 0f) inw = -inw; Line(p, p + inw * 3.2f, "yellow", 0.1f); }
            for (int e = 0; e < 2; e++)
            {
                Vector2 p0 = GopYard[e], p1 = GopYard[e + 1]; if (e == 0) p0 += (p1 - p0).normalized * 4.2f; Vector2 d = (p1 - p0).normalized; float l = (p1 - p0).magnitude; Vector3 m = V((p0 + p1) * 0.5f, gopY);
                OBox(M("stone", m, true), m + up * 0.1f, V(d, 0f) * l * 0.5f, up * 0.45f, V(new Vector2(d.y, -d.x), 0f) * 0.14f); if (e == 0) OBox(M("schedge", m, false), m + up * 1.2f, V(d, 0f) * l * 0.5f, up * 0.68f, V(new Vector2(d.y, -d.x), 0f) * 0.1f);
                for (float s = 0f; s <= l; s += e == 0 ? 2f : 0.16f) Bar("iron", V(p0 + d * s, gopY + 0.5f), V(p0 + d * s, gopY + (e == 0 ? 2.2f : 1.9f)), e == 0 ? 0.06f : 0.02f); for (int q = 0; q < 2; q++) Bar("iron", V(p0, gopY + 0.75f + q * 1.1f), V(p1, gopY + 0.75f + q * 1.1f), 0.04f, true);
                fences.Add(new System.Collections.Generic.KeyValuePair<Vector3, Vector3>(V(p0, gopY), V(p1, gopY)));
            }
            // open gate towards Kabalak Sokağı, flag, concrete stairs up to the upper yard
            Vector2 gt = GopYard[0]; Vector2[] drive = { gt + new Vector2(-6f, 0.4f), gt + (GopYard[1] - gt).normalized * 4.2f, gt + (GopYard[1] - gt).normalized * 4.2f + new Vector2(2.2f, 5.4f), gt + new Vector2(-4f, 6.4f) };
            Patch(drive, "road", 0.07f, 1f, 4f, true); foreach (Vector2 p in new[] { gt + u * 0.2f, gt + (GopYard[1] - gt).normalized * 4.2f }) Box(M("scbrick", V(p, 0f), true), V(p, gopY + 1.1f), new Vector3(0.5f, 2.4f, 0.5f), 45f);
            Board("scsign", "GAZİ OSMAN PAŞA ORTAOKULU", V(gt + (GopYard[1] - gt).normalized * 6.6f, gopY + 2.3f), V((GopYard[0] - GopYard[1]).normalized, 0f) * -1f, V(new Vector2(-(GopYard[0] - GopYard[1]).normalized.y, (GopYard[0] - GopYard[1]).normalized.x), 0f) * Mathf.Sign(Vector2.Dot(new Vector2(-(GopYard[0] - GopYard[1]).normalized.y, (GopYard[0] - GopYard[1]).normalized.x), gt - k0 + new Vector2(0.01f, 3f))), 3.6f, 0.7f, Color.white, 0.34f);
            FlagPole(V(h.p[3] + new Vector2(2.4f, 3f), gopY), V(u, 0f), 7.5f);
            Vector2[] west = { new Vector2(-72f, -227.6f), new Vector2(-64.3f, -257.8f), new Vector2(-49.2f, -247f), new Vector2(-60.4f, -222.6f) }; Patch(west, "road", 0.07f, 1.5f, 4f, true);
        }

        // ---------------------------------------------------------------- Burak Reis İlkokulu
        void Reis(House h)
        {
            const float F = 3.5f; float bas = reisY + 0.06f, top = bas + 3f * F + 0.5f; Vector3 up = Vector3.up; Vector2 cen = Centre(h.p); Vector3 c = V(cen, 0f); int n = h.p.Length; string[] tint = { "scorange", "scorange", "scyellow", "scgreen" };
            for (int i = 0; i < n; i++)
            {
                Vector2 a = h.p[i], b = h.p[(i + 1) % n]; float len = (b - a).magnitude; Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x); Vector3 on = V(o, 0f), dv = V(d, 0f); bool main = len > 35f, gable = !main && len > 11f && o.x > 0.5f;
                Quad(M(gable ? "scyellow" : "scgrey", c, true), V(a, bas - 1.5f), V(b, bas - 1.5f), V(b, top), V(a, top), Vector2.zero, Vector2.one, on);
                OBox(M("scdark", c, false), V((a + b) * 0.5f + o * 0.45f, top + 0.05f), dv * (len * 0.5f + 0.85f), up * 0.2f, on * 0.5f);                          // wide dark eaves
                OBox(M("scdark", c, false), V((a + b) * 0.5f, bas + 0.3f), dv * (len * 0.5f + 0.03f), up * 0.35f, on * 0.04f);
                if (gable) { Flag(V((a + b) * 0.5f, bas + 6.6f) + on * 0.09f, Vector3.Cross(on, up) * (Vector3.Dot(Vector3.Cross(on, up), dv) > 0f ? 1f : 1f), 6.6f); continue; }
                int g = len < 3f ? 0 : Mathf.Max(1, Mathf.RoundToInt(len / 4.6f)); float bw = len / Mathf.Max(1, g);
                for (int k = 0; k < g; k++)
                {
                    float s = (k + 0.5f) * bw; if (main) OBox(M("scdark", c, false), V(a + d * (k * bw) + o * 0.12f, (bas + top) * 0.5f), dv * 0.16f, up * (top - bas) * 0.5f, on * 0.14f);    // pilasters
                    bool portrait = main && k == 4;
                    for (int f = 0; f < 3; f++)
                    {
                        if (portrait && f > 0 || main && k == 1 && f == 0) continue;
                        float y = bas + f * F + 1.15f, w = bw - 0.8f; Vector2 q = a + d * s + o * 0.6f; if (y + 0.3f < Land(q.x, q.y)) continue;
                        if (main && f > 0)
                        {
                            // coloured frames that step from storey to storey: orange left, yellow right, green at the far end
                            string t = k < 4 ? "scorange" : k < 7 ? "scyellow" : "scgreen"; bool on1 = k < 4 ? (f == 1) == (k != 0) : (f == 2) == (k != 6);
                            if (on1) { OBox(M(t, c, false), V(a + d * s, y + 2f) + on * 0.04f, dv * bw * 0.5f, up * 0.26f, on * 0.05f); OBox(M(t, c, false), V(a + d * s, y - 0.38f) + on * 0.04f, dv * bw * 0.5f, up * 0.2f, on * 0.05f); if (k == 1 || k == 5) OBox(M(t, c, false), V(a + d * (s - bw * 0.5f + 0.35f), y + 0.8f) + on * 0.04f, dv * 0.34f, up * 1.1f, on * 0.05f); }
                        }
                        else if (!main && f == 1) OBox(M(tint[i % 4], c, false), V(a + d * s, y + 2f) + on * 0.04f, dv * bw * 0.5f, up * 0.2f, on * 0.05f);
                        Sashes(a, d, o, s, y, w, 1.7f, 3, f == 0);
                    }
                    if (portrait) Portrait(V(a + d * s, bas + F + 3f) + on * 0.12f, dv, on, 3.9f, 5.4f);
                    if (main && k == 2)
                    {
                        Vector3 m = V(a + d * s, bas + F + 0.42f) + on * 0.18f; Board("white", "", m - on * 0.02f, dv, on, 4.5f, 1.16f, Color.white, 0f); Board("scsign", "", m + on * 0.03f, dv, on, 4.4f, 1.06f, Color.white, 0f);
                        signs.Add(new Sign { text = "İSTANBUL - BEŞİKTAŞ", p = m + up * 0.34f + on * 0.1f, yaw = Mathf.Atan2(-o.x, -o.y) * Mathf.Rad2Deg, w = 2.4f, h = 0.17f, c = Color.white }); signs.Add(new Sign { text = "BURAK REİS\nİLKOKULU", p = m - up * 0.12f + on * 0.1f, yaw = Mathf.Atan2(-o.x, -o.y) * Mathf.Rad2Deg, w = 3.6f, h = 0.68f, c = Color.white });
                    }
                }
                if (main)
                {
                    // green canopy over the door, bust, flags at both ends
                    Vector2 e = a + d * 7f; OBox(M("scgreen", c, false), V(e + o * 1.5f, bas + F + 0.1f), dv * 3.1f, up * 0.17f, on * 1.6f); for (int s = -1; s <= 1; s += 2) Bar("scgreen", V(e + d * s * 2.9f + o * 2.9f, bas), V(e + d * s * 2.9f + o * 2.9f, bas + F), 0.28f, true);
                    Vector2 bu = a + d * 12.6f + o * 3.2f; Box(M("iron", V(bu, 0f), true), V(bu, reisY + 0.1f), new Vector3(1.5f, 0.2f, 1.5f), 43f); OBox(M("iron", V(bu, 0f), true), V(bu, reisY + 0.85f), dv * 0.36f, up * 0.75f, on * 0.36f);
                    Vector3 bt = V(bu, reisY + 1.6f); Part br = M("scbronze", bt, false); OBox(br, bt + up * 0.16f, dv * 0.3f, up * 0.17f, on * 0.15f); OBox(br, bt + up * 0.38f, dv * 0.08f, up * 0.08f, on * 0.08f); OBox(br, bt + up * 0.6f, dv * 0.125f, up * 0.17f, on * 0.14f); OBox(br, bt + up * 0.6f + on * 0.15f, dv * 0.025f, up * 0.04f, on * 0.03f);
                    Board("gold", "", V(bu, reisY + 1.05f) + on * 0.37f, dv, on, 0.4f, 0.28f, Color.white, 0f);
                    FlagPole(V(a + d * 15.6f + o * 3.2f, reisY), dv, 8f); foreach (float s in new[] { 0.8f, len - 1.2f }) Flag(V(a + d * s, bas + 6.8f) + on * 0.2f, -up, 2.6f);
                }
            }
            Roof(h, top + 0.12f, c, cen, 3); Vector2 md = (h.p[6] - h.p[5]).normalized, mo = new Vector2(md.y, -md.x); Hip((h.p[5] + h.p[6]) * 0.5f - mo * 6.1f, md, 20.4f, 6.8f, top + 0.16f, 2.6f, "tile");

            // ---- the yard with its games painted on the asphalt
            Patch(ReisYard, "road", 0.05f, 1.5f, 4f, true, reisY + 0.05f); Vector2 yd = (ReisYard[3] - ReisYard[0]).normalized, yo = new Vector2(yd.y, -yd.x); float Y = reisY + 0.066f;
            System.Action<string, Vector2, float, float> Tile = (mat, p, hx, hy) => OBox(M(mat, V(p, 0f), false), V(p, mat == "line" ? Y : Y + 0.012f), V(yd, 0f) * hx, up * 0.004f, V(yo, 0f) * hy);
            string[] col = { "red", "scorange", "yellow", "green", "scsign", "purple" }; Vector2 tr = ReisYard[0] + yd * 25f + yo * 10.6f;                             // the multiplication-table triangle
            for (int r = 0; r < 10; r++) for (int k = 0; k <= r; k++) { Vector2 p = tr + yd * ((k - r * 0.5f) * 0.62f) - yo * (6.2f - r * 0.62f); Tile("line", p, 0.3f, 0.3f); Tile(col[(r + k) % 6], p + Vector2.zero, 0.26f, 0.26f); }
            Vector2 hs = ReisYard[0] + yd * 20f + yo * 5f; for (int r = 0; r < 8; r++) for (int k = 0; k < (r % 3 == 2 ? 2 : 1); k++) { Vector2 p = hs + yo * r * 0.6f + yd * (r % 3 == 2 ? (k - 0.5f) * 0.6f : 0f); Tile("line", p, 0.29f, 0.29f); Tile(r % 2 == 0 ? "softblue" : "road", p, 0.25f, 0.25f); }
            foreach (float s in new[] { 4.5f, 8f, 11.5f }) OBox(M("line", V(tr, 0f), false), V(ReisYard[0] + yd * 10f + yo * s, Y), V(yd, 0f) * 7f, up * 0.004f, V(yo, 0f) * 0.04f);
            Vector2[] ring = Circle(ReisYard[0] + yd * 8f + yo * 8f, 1.8f); for (int i = 0; i < ring.Length; i++) Bar("line", V(ring[i], Y), V(ring[(i + 1) % ring.Length], Y), 0.05f);
            // basketball hoop on the stone wall at the south-west end
            Vector2 w0 = ReisYard[0], w1 = ReisYard[1]; Vector3 wm = V((w0 + w1) * 0.5f, reisY); OBox(M("stone", wm, true), wm + up * 1.6f - V(yd, 0f) * 0.3f, V(yo, 0f) * 7.2f, up * 1.9f, V(yd, 0f) * 0.2f);
            Vector3 bd = V(w0 + yo * 8f + yd * 0.9f, reisY + 3.3f); Bar("steel", V(w0 + yo * 8f + yd * 0.1f, reisY), V(w0 + yo * 8f + yd * 0.1f, reisY + 3.4f), 0.14f, true); Bar("steel", V(w0 + yo * 8f + yd * 0.1f, reisY + 3.3f), bd, 0.09f); OBox(M("white", bd, false), bd, V(yo, 0f) * 0.85f, up * 0.52f, V(yd, 0f) * 0.025f); OBox(M("red", bd, false), bd + V(yd, 0f) * 0.03f - up * 0.1f, V(yo, 0f) * 0.28f, up * 0.2f, V(yd, 0f) * 0.01f);
            for (int i = 0; i < 12; i++) { float q0 = i * 0.5236f, q1 = q0 + 0.5236f; Vector3 rc = bd + V(yd, 0f) * 0.4f - up * 0.3f; Vector3 p0 = rc + V(yd * Mathf.Cos(q0) + yo * Mathf.Sin(q0), 0f) * 0.23f, p1 = rc + V(yd * Mathf.Cos(q1) + yo * Mathf.Sin(q1), 0f) * 0.23f; Bar("red", p0, p1, 0.025f); Bar("white", p0, rc + (p1 - rc) * 0.6f - up * 0.4f, 0.01f); }
            // the colourful fence on a low stone wall along the outer side
            Vector2 f0 = ReisYard[1], f1 = ReisYard[2]; float fl = (f1 - f0).magnitude; Vector3 fm = V((f0 + f1) * 0.5f, reisY); OBox(M("stone", fm, true), fm - up * 0.3f, V(yd, 0f) * fl * 0.5f, up * 0.75f, V(yo, 0f) * 0.16f);
            string[] fc = { "scyellow", "scorange", "scgreen" }; for (int i = 0; i * 0.17f < fl; i++) Bar(fc[(i / 9) % 3], V(f0 + yd * i * 0.17f, reisY + 0.45f), V(f0 + yd * i * 0.17f, reisY + 1.85f), i % 9 == 0 ? 0.08f : 0.035f);
            for (int q = 0; q < 2; q++) for (int i = 0; i * 1.53f < fl; i++) Bar(fc[i % 3], V(f0 + yd * i * 1.53f, reisY + 0.7f + q * 0.95f), V(f0 + yd * Mathf.Min(fl, (i + 1) * 1.53f), reisY + 0.7f + q * 0.95f), 0.05f); fences.Add(new System.Collections.Generic.KeyValuePair<Vector3, Vector3>(V(f0, reisY), V(f1, reisY)));
            for (int i = 0; i < 5; i++) { Vector2 p = f0 + yd * (5f + i * 6.5f) - yo * 0.9f; Bar("trunk", V(p, reisY), V(p, reisY + 1.6f), 0.1f, true); Lathe(M(i % 2 == 0 ? "leaf0" : "leaf1", V(p, 0f), false), V(p, reisY), new[] { new Vector2(0.1f, 1.1f), new Vector2(0.75f, 1.7f), new Vector2(0.85f, 2.4f), new Vector2(0.5f, 3.2f), new Vector2(0f, 3.8f) }, 8); }
            // gate at the street end: olive wall with the blue plate, grey mesh gate, the blue flaking wall along the ramp
            Vector2 g0 = ReisYard[3], g1 = ReisYard[2], gd = (g1 - g0).normalized; Vector3 gn = V(yd, 0f), gv = V(gd, 0f); Vector3 ol = V(g1 - gd * 2.2f, reisY); OBox(M("scolive", ol, true), ol + up * 1.2f, gv * 2.2f, up * 1.5f, gn * 0.15f);
            Board("scsign", "BURAK REİS\nİLKOKULU", ol + up * 1.75f + gn * 0.16f, Vector3.Cross(up, -gn), gn, 1.5f, 1.05f, Color.white, 0.5f);
            for (int i = 0; i < 2; i++) { Vector3 p = V(g0 + gd * 0.5f, reisY) + gv * i * 1.7f; Vector3 q = p + gv * 1.6f; foreach (float y in new[] { 0.1f, 1.1f, 2.1f }) Bar("steel", p + up * y, q + up * y, 0.05f, true); for (float s = 0f; s <= 1.61f; s += 0.1f) Bar("steel", p + gv * s + up * 0.1f, p + gv * s + up * 2.1f, s < 0.05f || s > 1.55f ? 0.07f : 0.014f); }
            Vector2 r0 = g0 + gd * 4.2f, r1 = g1 - gd * 4.6f; Vector2[] ramp = { r0 - yd * 1f, r0 + yd * 9.5f, r1 + gd * 0.2f + yd * 9.5f, r1 + gd * 0.2f - yd * 1f }; Patch(ramp, "road", 0.08f, 1f, 4f, true);
            for (int i = 0; i < 6; i++) { Vector2 p = g1 + yd * (0.3f + i * 1.3f); Vector3 q = On(p, 0f), q2 = On(p + yd * 1.3f, 0f); OBox(M(i % 3 == 1 ? "stone" : "scwallblue", q, true), (q + q2) * 0.5f + up * 1f, (q2 - q) * 0.5f, up * 1.3f, gv * 0.12f); }
        }

        /// <summary>The big portrait on the façade: dark suit, white collar, tie, fair hair combed back, before a blue sky.</summary>
        void Portrait(Vector3 c, Vector3 d, Vector3 o, float w, float h)
        {
            Vector3 up = Vector3.up; Part P(string m) { return M(m, c, false); }
            void Bx(string m, float x, float y, float hx, float hy, float z, float tilt = 0f) { Quaternion q = Quaternion.AngleAxis(tilt, o); OBox(P(m), c + d * x * w + up * y * h + o * z, q * d * hx * w, q * up * hy * h, o * 0.02f); }
            void Ov(string m, float x, float y, float rx, float ry, float z) { Vector3 m0 = c + d * x * w + up * y * h + o * z; for (int i = 0; i < 20; i++) { float a = i * 0.31416f, b = a + 0.31416f; Tri(P(m), m0, m0 + d * Mathf.Cos(a) * rx * w + up * Mathf.Sin(a) * ry * h, m0 + d * Mathf.Cos(b) * rx * w + up * Mathf.Sin(b) * ry * h, Vector2.zero, Vector2.zero, Vector2.zero, o); } }
            Bx("white", 0f, 0f, 0.515f, 0.51f, 0f); Bx("scsky", 0f, 0f, 0.5f, 0.5f, 0.02f);
            Ov("white", -0.3f, 0.3f, 0.17f, 0.05f, 0.045f); Ov("white", -0.22f, 0.34f, 0.12f, 0.05f, 0.046f); Ov("white", 0.33f, 0.12f, 0.15f, 0.045f, 0.045f); Ov("white", -0.36f, -0.08f, 0.12f, 0.04f, 0.045f);
            Bx("scsuit", 0f, -0.32f, 0.36f, 0.18f, 0.05f); Ov("scsuit", -0.2f, -0.15f, 0.17f, 0.08f, 0.072f); Ov("scsuit", 0.2f, -0.15f, 0.17f, 0.08f, 0.072f); Bx("scsuit", 0f, -0.2f, 0.2f, 0.09f, 0.051f);
            Bx("white", 0f, -0.2f, 0.085f, 0.12f, 0.075f); Bx("red", 0f, -0.24f, 0.026f, 0.11f, 0.1f); for (int s = -1; s <= 1; s += 2) Bx("scsuit", s * 0.085f, -0.24f, 0.035f, 0.14f, 0.095f, s * 14f);
            Bx("scskin", 0f, -0.06f, 0.06f, 0.05f, 0.085f); Ov("schair", 0f, 0.145f, 0.135f, 0.125f, 0.112f); Ov("scskin", 0f, 0.085f, 0.115f, 0.135f, 0.125f); for (int s = -1; s <= 1; s += 2) { Ov("scskin", s * 0.118f, 0.08f, 0.022f, 0.03f, 0.118f); Bx("schair", s * 0.047f, 0.125f, 0.03f, 0.005f, 0.13f, s * -6f); Ov("white", s * 0.047f, 0.1f, 0.022f, 0.009f, 0.15f); Ov("scsign", s * 0.047f, 0.1f, 0.009f, 0.008f, 0.155f); }
            Bx("schair", 0f, 0.185f, 0.09f, 0.022f, 0.13f); Bx("sand", 0f, 0.062f, 0.012f, 0.028f, 0.133f); Bx("red", 0f, 0.012f, 0.032f, 0.0035f, 0.133f);
        }
    }
}
