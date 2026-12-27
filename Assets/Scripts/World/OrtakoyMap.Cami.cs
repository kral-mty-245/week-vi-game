using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Teşrifatçı Hacı Mahmut Camii, inside and outside in one piece: terrace, glazed portico, prayer hall with galleries, dome.
    /// Local axes: x along camB (left when facing the mihrab), y up from the terrace, z along camA towards the mihrab.
    /// </summary>
    public partial class OrtakoyMap
    {
        static readonly Vector3 camA = new Vector3(0.555f, 0f, -0.832f), camB = new Vector3(0.832f, 0f, 0.555f);
        public Vector3 MosqueFront(float x, float z) { return Offset + CP(x, 1.2f, z); } public float MosqueYaw { get { return Mathf.Atan2(camA.x, camA.z) * Mathf.Rad2Deg; } } public Vector3 FarSide { get { Vector3 c = FP(1250f, 0f, 0f); return Offset + c; } }
        const float CamZ = 4.6f, CamW = 9.4f, CamH = 9.5f, CamS = 6.3f, CamFront = -13.6f, CamTer = -21f, CamT = 2.6f;
        Vector3 camO;
        Vector2 MosqueDoor { get { House f = houses.Find(q => q.name == TesrifatciName); if (f == null) return Vector2.zero; return Centre(f.p) + new Vector2(camA.x, camA.z) * (CamTer - 5.5f); } }
        static readonly Vector3 CamKey = new Vector3(-99999f, 0f, 0f);   // own meshes, apart from the streets
        Vector3 CP(float x, float y, float z) { return camO + camB * x + Vector3.up * y + camA * z; }
        Part CM(string mat, bool solid = false) { return M(mat, CamKey, solid); }
        void CB(string mat, float x0, float x1, float y0, float y1, float z0, float z1, bool solid = false)
        {
            OBox(CM(mat, solid), CP((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), camB * Mathf.Abs(x1 - x0) * 0.5f, Vector3.up * Mathf.Abs(y1 - y0) * 0.5f, camA * Mathf.Abs(z1 - z0) * 0.5f);
        }
        void CFloor(string mat, float x0, float x1, float z0, float z1, float y, float s, bool solid = false)
        {
            Quad(CM(mat, solid), CP(x0, y, z0), CP(x1, y, z0), CP(x1, y, z1), CP(x0, y, z1), new Vector2(x0 / s, z0 / s), new Vector2(x1 / s, z1 / s), Vector3.up);
        }
        /// <summary>An upright textured rectangle: o on the floor line, along t, facing n.</summary>
        static void Pane(Part m, Vector3 o, Vector3 t, Vector3 n, float hw, float y0, float y1, float su, float sv)
        {
            Vector3 up = Vector3.up; Quad(m, o - t * hw + up * y0, o + t * hw + up * y0, o + t * hw + up * y1, o - t * hw + up * y1, Vector2.zero, new Vector2(su, sv), n);
        }
        /// <summary>A piece of glass with a round top.</summary>
        static void RoundPane(Part m, Vector3 o, Vector3 t, Vector3 n, float hw, float y0, float y1, float uv)
        {
            Pane(m, o, t, n, hw, y0, y1, hw * 2f / uv, (y1 - y0) / uv);
            Vector3 c = o + Vector3.up * y1; const int N = 10;
            for (int i = 0; i < N; i++)
            {
                float a0 = i / (float)N * Mathf.PI, a1 = (i + 1) / (float)N * Mathf.PI; Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * hw, p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * hw;
                Tri(m, c, c + t * p0.x + Vector3.up * p0.y, c + t * p1.x + Vector3.up * p1.y, new Vector2(hw, y1 - y0) / uv, new Vector2(hw + p0.x, y1 - y0 + p0.y) / uv, new Vector2(hw + p1.x, y1 - y0 + p1.y) / uv, n);
            }
        }
        /// <summary>A wall piece [-half, half] x [.., top] with an arched opening (hw, spring, rise), d thick, with striped arch stones if asked.</summary>
        void ArchWall(string mat, Vector3 o, Vector3 t, Vector3 n, float half, float hw, float spring, float rise, float top, float d, string s0, string s1)
        {
            const int N = 14; Vector3 up = Vector3.up; Part m = CM(mat);
            System.Func<float, Vector2> E = a => new Vector2(-Mathf.Cos(a) * hw, spring + Mathf.Sin(a) * rise);
            for (int q = -1; q <= 1; q += 2)
            {
                Vector3 f = o + n * d * 0.5f * q;
                if (half > hw + 0.001f) for (int e = -1; e <= 1; e += 2) Quad(m, f + t * e * hw + up * spring, f + t * e * half + up * spring, f + t * e * half + up * top, f + t * e * hw + up * top, Vector2.zero, Vector2.one, n * q);
                for (int i = 0; i < N; i++)
                {
                    Vector2 p = E(Mathf.PI * i / N), r = E(Mathf.PI * (i + 1) / N);
                    Quad(m, f + t * p.x + up * p.y, f + t * r.x + up * r.y, f + t * r.x + up * top, f + t * p.x + up * top, Vector2.zero, Vector2.one, n * q);
                }
            }
            for (int i = 0; i < N; i++)
            {
                Vector2 p = E(Mathf.PI * i / N), r = E(Mathf.PI * (i + 1) / N), c = new Vector2(0f, spring);
                string s = s0 == null ? mat : i % 2 == 0 ? s0 : s1; Part v = CM(s); Vector3 h = n * (d * 0.5f + (s0 == null ? 0f : 0.015f));
                Quad(v, o + t * p.x + up * p.y - h, o + t * r.x + up * r.y - h, o + t * r.x + up * r.y + h, o + t * p.x + up * p.y + h, Vector2.zero, Vector2.one, t * -(p.x + r.x) - up);
                if (s0 == null) continue;
                Vector2 P = p + (p - c).normalized * 0.34f, R2 = r + (r - c).normalized * 0.34f; P.x = Mathf.Clamp(P.x, -half, half); R2.x = Mathf.Clamp(R2.x, -half, half);
                for (int q = -1; q <= 1; q += 2) Quad(v, o + t * p.x + up * p.y + h * q, o + t * r.x + up * r.y + h * q, o + t * R2.x + up * R2.y + h * q, o + t * P.x + up * P.y + h * q, Vector2.zero, Vector2.one, n * q);
            }
        }

        // ---------------------------------------------------------------- textures
        static Texture2D Paint(System.Func<int, int, Color> f)
        {
            const int S = 256; Color32[] px = new Color32[S * S];
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { Color c = f(x, y); c.a = 1f; px[y * S + x] = c; }
            return Tex(px, S);
        }
        static float Hex(int x, int y, float k)
        {
            float gy = k * 0.866f, best = 1e9f; int ro = Mathf.FloorToInt(y / gy);
            for (int j = ro - 1; j <= ro + 2; j++) for (int i = -1; i <= 1; i++) best = Mathf.Min(best, new Vector2(x - (Mathf.Floor(x / k) + i + (Mathf.Abs(j) % 2) * 0.5f) * k, y - j * gy).magnitude);
            return best / k;
        }
        static Texture2D Marble(Color c0, Color vein, int seed)
        {
            return Paint((x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.02f + seed, y * 0.02f) * 3f + Mathf.PerlinNoise(x * 0.06f, y * 0.06f + seed), v = Mathf.Abs(Mathf.Sin((x * 0.6f + y) * 0.03f + n * 2.4f));
                Color c = Color.Lerp(vein, c0, Mathf.Clamp01(v * 4f)); return x % 128 < 2 || y % 128 < 2 ? c * 0.8f : c;
            });
        }
        void MosqueMaterials()
        {
            if (mats.ContainsKey("cgRug")) return;
            System.Random r = new System.Random(1860);
            Color tq = new Color(0.12f, 0.50f, 0.54f), tq2 = new Color(0.16f, 0.58f, 0.61f), cream = new Color(0.93f, 0.88f, 0.76f), red = new Color(0.66f, 0.16f, 0.16f), gold = new Color(0.86f, 0.68f, 0.30f);
            // carpet: one prayer place per tile, a niche, a border, the row line
            mats["cgRug"] = MaterialLibrary.Textured("OrtRug", Paint((x, y) =>
            {
                float u = (x + 0.5f) / 256f, v = (y + 0.5f) / 256f, wool = 0.95f + 0.08f * (float)r.NextDouble(); Color c = tq * wool;
                if (v < 0.045f) return red; if (v < 0.07f) return cream;
                float du = Mathf.Abs(u - 0.5f), top = 0.86f - du * du * 1.9f; bool inn = du < 0.36f && v > 0.14f && v < top, edge = du < 0.39f && v > 0.12f && v < top + 0.03f;
                if (inn) { c = tq2 * wool; float d = new Vector2(du, (v - 0.5f) * 0.9f).magnitude; if (d < 0.05f || (d > 0.085f && d < 0.1f)) c = cream; }
                else if (edge) c = cream; else if (du > 0.47f) c = Color.Lerp(tq, cream, 0.55f);
                return c;
            }), 0.02f);
            // blue and white tiles, 4 x 4 to the metre
            mats["cgTile"] = MaterialLibrary.Textured("OrtIznik", Paint((x, y) =>
            {
                int u = x % 64, v = y % 64; if (u < 2 || v < 2) return new Color(0.72f, 0.75f, 0.78f);
                float a = u - 32.5f, b = v - 32.5f, d = Mathf.Sqrt(a * a + b * b), w = Mathf.Cos(Mathf.Atan2(b, a) * 8f); Color bl = new Color(0.36f, 0.53f, 0.68f);
                if (d < 5f) return bl; if (d < 15f + 4f * w && d > 8f) return new Color(0.62f, 0.70f, 0.76f); if (d > 24f + 2f * w && d < 27f + 2f * w) return bl;
                return Mathf.Abs(Mathf.Abs(a) - Mathf.Abs(b)) < 2f && d > 34f ? bl : new Color(0.84f, 0.88f, 0.90f);
            }), 0.55f);
            mats["cgBand"] = MaterialLibrary.Textured("OrtBand", Paint((x, y) =>
            {
                if (y < 14 || y > 241) return gold; if (y < 22 || y > 233) return new Color(0.07f, 0.09f, 0.14f);
                float a = x % 128 - 64f, b = y - 128f, d = Mathf.Sqrt(a * a + b * b), w = Mathf.Cos(Mathf.Atan2(b, a) * 8f);
                return d < 14f || (d > 24f + 8f * w && d < 31f + 8f * w) || Mathf.Abs(d - 62f) < 4f ? gold : new Color(0.09f, 0.13f, 0.22f);
            }), 0.35f);
            // dome panel: cream with blue-grey and red flowers
            mats["cgDome"] = MaterialLibrary.Textured("OrtDome", Paint((x, y) =>
            {
                float u = Mathf.Abs(x - 127.5f) / 128f, v = y / 256f; Color bl = new Color(0.42f, 0.52f, 0.62f), rd = new Color(0.70f, 0.34f, 0.28f);
                if (v < 0.05f || v > 0.95f || u > 0.95f) return bl; float d = new Vector2(u, (v - 0.5f) * 2f).magnitude, w = Mathf.Cos(Mathf.Atan2((v - 0.5f) * 2f, u) * 6f);
                if (d < 0.14f) return rd; if (d > 0.26f + 0.08f * w && d < 0.36f + 0.08f * w) return bl; return d > 0.62f && d < 0.67f ? rd : new Color(0.94f, 0.89f, 0.78f);
            }), 0.08f);
            // black medallion with a golden star
            mats["cgMedal"] = MaterialLibrary.Textured("OrtMedal", Paint((x, y) =>
            {
                float a = Mathf.Abs(x - 127.5f), b = Mathf.Abs(y - 127.5f), d = Mathf.Sqrt(a * a + b * b) / 128f, st = Mathf.Min(Mathf.Max(a, b) / 128f, (a + b) / 181f);
                return d > 0.88f || (st > 0.42f && st < 0.48f) || d < 0.12f || (d > 0.22f && d < 0.26f) ? gold : new Color(0.06f, 0.07f, 0.08f);
            }), 0.3f);
            mats["cgHoney"] = MaterialLibrary.Textured("OrtHoney", Paint((x, y) => Hex(x, y, 32f) < 0.37f ? new Color(0.16f, 0.20f, 0.25f) : new Color(0.90f, 0.89f, 0.85f)), 0.15f);
            mats["cgRail"] = MaterialLibrary.Textured("OrtRail", Paint((x, y) => { int u = x % 64, v = y % 64; return u < 7 || v < 7 || Mathf.Abs(u - v) < 6 || Mathf.Abs(63 - u - v) < 6 ? new Color(0.95f, 0.94f, 0.91f) : new Color(0.34f, 0.40f, 0.44f); }), 0.15f);
            mats["cgMarble"] = MaterialLibrary.Textured("OrtMarble", Marble(new Color(0.91f, 0.91f, 0.90f), new Color(0.68f, 0.70f, 0.73f), 3), 0.45f);
            mats["cgPink"] = MaterialLibrary.Textured("OrtPinkMarble", Marble(new Color(0.86f, 0.76f, 0.71f), new Color(0.70f, 0.58f, 0.54f), 9), 0.3f);
            mats["cgPeach"] = MaterialLibrary.Cloth(new Color(0.95f, 0.83f, 0.66f)); mats["cgGrey"] = MaterialLibrary.Cloth(new Color(0.50f, 0.57f, 0.64f)); mats["cgRed"] = MaterialLibrary.Cloth(new Color(0.66f, 0.22f, 0.18f)); mats["cgNavy"] = MaterialLibrary.Cloth(new Color(0.14f, 0.20f, 0.34f));
            mats["cgWood"] = MaterialLibrary.Cloth(new Color(0.36f, 0.22f, 0.13f)); mats["cgWood2"] = MaterialLibrary.Cloth(new Color(0.48f, 0.31f, 0.18f)); mats["cgBlack"] = MaterialLibrary.Cloth(new Color(0.05f, 0.05f, 0.06f)); mats["cgAwning"] = MaterialLibrary.Cloth(new Color(0.07f, 0.36f, 0.22f));
            mats["cgAmber"] = MaterialLibrary.Glass("ortamber", new Color(0.95f, 0.66f, 0.25f, 0.42f)); mats["cgClear"] = MaterialLibrary.Glass("ortclear", new Color(0.75f, 0.85f, 0.88f, 0.16f));
            // stained glass shines by itself, as it does with the sky behind it
            Color[] jewel = { new Color(0.85f, 0.2f, 0.16f), new Color(0.16f, 0.36f, 0.78f), new Color(0.95f, 0.72f, 0.2f), new Color(0.18f, 0.6f, 0.4f), new Color(0.9f, 0.88f, 0.8f) };
            Texture2D sg = Paint((x, y) =>
            {
                int u = x % 64, v = y % 64; float a = u - 31.5f, b = v - 31.5f, d = Mathf.Sqrt(a * a + b * b), w = Mathf.Cos(Mathf.Atan2(b, a) * 6f);
                if (u < 4 || v < 4 || Mathf.Abs(d - 22f - 3f * w) < 2f || Mathf.Abs(d - 9f) < 1.6f) return new Color(0.64f, 0.63f, 0.58f);
                return d < 9f ? jewel[2] : d < 22f + 3f * w ? jewel[(x / 64 + y / 64) % 2] : jewel[3 + (x / 64) % 2];
            });
            Material sm = MaterialLibrary.Textured("OrtStained", sg, 0.4f); sm.SetTexture("_EmissionMap", sg); sm.SetColor("_EmissionColor", Color.white * 0.85f); sm.EnableKeyword("_EMISSION"); mats["cgStained"] = sm;
        }

        // ---------------------------------------------------------------- the building
        void Tesrifatci()
        {
            House f = houses.Find(q => q.name == TesrifatciName);
            if (f == null) return;
            MosqueMaterials();
            Vector2 c2 = Centre(f.p); float lo = 1e9f, hi = -1e9f;
            for (float z = CamTer; z <= 14.5f; z += 2f) for (float x = -10.5f; x <= 10.5f; x += 3f) { Vector3 q = V(c2, 0f) + camB * x + camA * z; float y = Land(q.x, q.z); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            camO = V(c2, hi + CamT - 0.2f); float gy = lo - camO.y - 1f, gr = hi - camO.y;   // ground level in mosque coordinates
            MosqueTerrace(gy, gr); MosqueShell(); MosquePortico();   // 7.8: Taha's wish: the mosque is not walked into, the doors stay closed
            // the slim minaret, left of the building as you come in
            Vector3 mn = CP(11.4f, 0f, -6.5f); float my = Land(mn.x, mn.z) - 1f, mh = camO.y + 42f - my; Vector3 m0 = new Vector3(mn.x, my, mn.z);
            Lathe(CM("cream", true), m0, new[] { new Vector2(1.5f, 0f), new Vector2(1.5f, 10.5f), new Vector2(1.75f, 10.9f), new Vector2(1.5f, 11.3f), new Vector2(0.95f, 13.8f), new Vector2(0.9f, 21f), new Vector2(1.15f, 21.6f), new Vector2(1.15f, 21.9f), new Vector2(1.5f, 22.4f), new Vector2(1.55f, 23.3f), new Vector2(0.82f, 23.3f), new Vector2(0.78f, 29f), new Vector2(1f, 29.6f), new Vector2(1f, 29.9f), new Vector2(1.35f, 30.4f), new Vector2(1.4f, 31.3f), new Vector2(0.7f, 31.3f), new Vector2(0.66f, mh - 6.5f) }, 16);
            Lathe(CM("lead"), m0, new[] { new Vector2(0.9f, mh - 6.5f), new Vector2(0f, mh) }, 16); Alem(m0, mh - 0.2f, 0.8f);
            lamps.Add(CP(0f, 3.4f, -15f)); lamps.Add(CP(6f, 3.2f, -20f)); lamps.Add(CP(-6f, 3.2f, -20f));
        }
        void Alem(Vector3 p, float y, float s) { Lathe(CM("gold"), p, new[] { new Vector2(0.12f * s, y), new Vector2(0.32f * s, y + 0.6f * s), new Vector2(0.08f * s, y + 1.1f * s), new Vector2(0.2f * s, y + 1.5f * s), new Vector2(0f, y + 2.4f * s) }, 8); }
        void CSign(string t, Vector3 p, Vector3 n, float w, float h, Color c) { signs.Add(new Sign { text = t, p = p, yaw = Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg, w = w, h = h, c = c }); }
        static string Upper(string s) { return s.ToUpper(new System.Globalization.CultureInfo("tr-TR")); }

        void Rail(Vector3 p, Vector3 q)
        {
            Vector3 up = Vector3.up; for (int k = 0; k < 3; k++) Bar("steel", p + up * (0.35f + k * 0.32f), q + up * (0.35f + k * 0.32f), k == 2 ? 0.06f : 0.035f, k == 2);
            int m = Mathf.CeilToInt((q - p).magnitude / 1.6f); for (int k = 0; k <= m; k++) Bar("steel", Vector3.Lerp(p, q, k / (float)m), Vector3.Lerp(p, q, k / (float)m) + up, 0.05f);
        }
        void LowWindow(Vector3 o, Vector3 t, Vector3 n, float y)
        {
            RoundPane(CM("white"), o + n * 0.03f, t, n, 0.62f, y - 0.1f, y + 0.72f, 1f); RoundPane(CM("glass"), o + n * 0.045f, t, n, 0.5f, y, y + 0.7f, 1f);
            for (int k = -2; k <= 2; k++) OBox(CM("gold"), o + n * 0.07f + t * k * 0.19f + Vector3.up * (y + 0.5f), t * 0.012f, Vector3.up * (0.64f - 0.07f * Mathf.Abs(k)), n * 0.012f);
        }
        void MosqueTerrace(float gy, float gr)
        {
            Vector3 up = Vector3.up, a = camA, b = camB; const float X = 10.5f; Color red = new Color(0.72f, 0.08f, 0.08f);
            CB("cream", -X, X, gy, -0.02f, CamTer, 14.4f, true); CFloor("cgMarble", -X, X, CamTer, 14.4f, 0f, 2f, true);
            CB("white", -X - 0.12f, X + 0.12f, -0.28f, -0.06f, CamTer - 0.12f, 14.5f);
            for (float x = -13f; x < 13f; x += 2f) for (float z = -29f; z < CamTer; z += 2f)   // paved forecourt
            {
                Vector3[] p = { CP(x, 0f, z), CP(x + 2f, 0f, z), CP(x + 2f, 0f, z + 2f), CP(x, 0f, z + 2f) }; for (int i = 0; i < 4; i++) p[i] = On(new Vector2(p[i].x, p[i].z), 0.06f);
                Flat(M("pave", p[0], true), p[0], p[1], p[2], 2.5f); Flat(M("pave", p[0], true), p[0], p[2], p[3], 2.5f);
            }
            // the wide stair of pink marble
            int n = Mathf.CeilToInt(-gr / 0.16f) + 1; const float st = 0.31f;
            for (int i = 0; i < n; i++) CB("cgPink", -4.6f, 4.6f, gy, -(i + 1) * 0.16f, CamTer - (i + 1) * st, CamTer - i * st, true);
            float ez = CamTer - n * st, ey = -n * 0.16f;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 4.5f; Bar("steel", CP(x, 0.95f, CamTer), CP(x, ey + 0.95f, ez), 0.06f, true); Bar("steel", CP(x, 0.5f, CamTer), CP(x, ey + 0.5f, ez), 0.04f);
                for (int i = 0; i <= 4; i++) { float t = i / 4f; Bar("steel", CP(x, ey * t, Mathf.Lerp(CamTer, ez, t)), CP(x, ey * t + 0.95f, Mathf.Lerp(CamTer, ez, t)), 0.05f); }
                Rail(CP(s * 4.6f, 0f, CamTer + 0.1f), CP(s * (X - 0.1f), 0f, CamTer + 0.1f)); Rail(CP(s * (X - 0.1f), 0f, CamTer + 0.1f), CP(s * (X - 0.1f), 0f, 14.3f));
                LowWindow(CP(s * 6.1f, 0f, CamTer), b, -a, gr + 0.75f); for (float z = -19f; z < 14f; z += 3.2f) LowWindow(CP(s * X, 0f, z), a, b * s, gr + 0.75f);
            }
            LowWindow(CP(-8.9f, 0f, CamTer), b, -a, gr + 0.75f); Rail(CP(-X + 0.1f, 0f, 14.3f), CP(X - 0.1f, 0f, 14.3f));
            CB("white", 8f, 9.7f, gy, gr + 2.1f, CamTer - 0.06f, CamTer); CB("cgWood2", 8.2f, 9.5f, gy, gr + 1.9f, CamTer - 0.1f, CamTer); CSign("BAY WC  ŞADIRVAN", CP(8.85f, gr + 2.24f, CamTer - 0.14f), -a, 1.6f, 0.18f, new Color(0.05f, 0.2f, 0.5f));
            // awnings of the council over the outdoor prayer places, white tables
            for (int s = -1; s <= 1; s += 2)
            {
                float x0 = s > 0 ? 3.2f : -9.8f, x1 = x0 + 6.6f;
                for (int i = 0; i < 4; i++) Bar("iron", CP(i % 2 == 0 ? x0 : x1, 0f, i < 2 ? -19.9f : -16.3f), CP(i % 2 == 0 ? x0 : x1, 2.8f, i < 2 ? -19.9f : -16.3f), 0.08f, true);
                for (int q = -1; q <= 1; q += 2) { Vector3 m0 = CP(x0 - 0.2f, 3.25f, -18.1f), m1 = CP(x1 + 0.2f, 3.25f, -18.1f), e = a * q * 2.1f - up * 0.5f; Quad(CM("cgAwning"), m0, m1, m1 + e, m0 + e, Vector2.zero, Vector2.one, up); Quad(CM("cgAwning"), m0, m1, m1 + e, m0 + e, Vector2.zero, Vector2.one, -up); }
                CB("cgAwning", x0 - 0.2f, x1 + 0.2f, 2.42f, 2.76f, -20.24f, -20.18f); CSign("BEŞİKTAŞ BELEDİYESİ", CP((x0 + x1) * 0.5f, 2.59f, -20.26f), -a, 4.2f, 0.22f, Color.white);
                for (int i = 0; i < 2; i++)
                {
                    float x = x0 + 1.7f + i * 3.2f; CB("white", x - 0.9f, x + 0.9f, 0.7f, 0.76f, -18.5f, -17.7f, true);
                    for (int q = -1; q <= 1; q += 2) { float bz = -18.1f + q * 0.85f; CB("steel", x + q * 0.7f - 0.03f, x + q * 0.7f + 0.03f, 0f, 0.7f, -18.2f, -18f); CB("cgWood2", x - 0.9f, x + 0.9f, 0.42f, 0.47f, bz - 0.16f, bz + 0.16f, true); CB("steel", x - 0.6f, x + 0.6f, 0f, 0.42f, bz - 0.02f, bz + 0.02f); }
                }
            }
            FlagPole(CP(-9.6f, 0f, CamTer + 0.8f), -b, 6.5f);
            CSign(Upper(TesrifatciName), CP(-CamW - 0.06f, 3.45f, CamZ), -b, 11f, 0.6f, red); CSign("BEŞİKTAŞ MÜFTÜLÜĞÜ  ·  1981", CP(0f, 5.5f, CamFront - 0.27f), -a, 4f, 0.24f, red);
        }

        /// <summary>The outer half of a lathe body: what would stand inside the hall is left out.</summary>
        static void HalfLathe(Part m, Vector3 b, Vector2[] prof, Vector3 n)
        {
            Part whole = new Part(); Lathe(whole, b, prof, 36); const float cut = 2.1f;
            for (int i = 0; i < whole.t.Count; i += 3)
            {
                Vector3 p0 = whole.v[whole.t[i]], p1 = whole.v[whole.t[i + 1]], p2 = whole.v[whole.t[i + 2]];
                if (Mathf.Min(Vector3.Dot(p0 - b, n), Vector3.Dot(p1 - b, n), Vector3.Dot(p2 - b, n)) > cut - 0.7f) Tri(m, p0, p1, p2, Vector2.zero, Vector2.right, Vector2.one, whole.n[whole.t[i]]);
            }
        }
        void MosqueShell()
        {
            Vector3 up = Vector3.up, a = camA, b = camB; float W = CamW, H = CamH, z0 = CamZ - W, z1 = CamZ + W; const float T = 0.45f;
            CB("cream", -W, -W + T, 0f, H, z0, z1, true); CB("cream", W - T, W, 0f, H, z0, z1, true); CB("cream", -W, W, 0f, H, z1 - T, z1, true);
            CB("cream", -W, -1.2f, 0f, H, z0, z0 + T, true); CB("cream", 1.2f, W, 0f, H, z0, z0 + T, true); CB("cream", -1.2f, 1.2f, 3.1f, H, z0, z0 + T, true);
            for (int s = -1; s <= 1; s += 2)   // cornice and flat lead roof around the dome square
            {
                CB("white", s * (W + 0.3f), s * 6.8f, H, H + 0.22f, z0 - 0.3f, z1 + 0.3f); CB("lead", s * (W + 0.1f), s * 6.8f, H + 0.2f, H + 0.45f, z0 - 0.1f, z1 + 0.1f);
                CB("white", s * 6.8f, s * 4.1f, H, H + 0.22f, z1 - 2.6f, z1 + 0.3f); CB("lead", s * 6.8f, s * 4.1f, H + 0.2f, H + 0.45f, z1 - 2.6f, z1 + 0.1f);
            }
            CB("white", -6.8f, 6.8f, H, H + 0.22f, z0 - 0.3f, z0 + 2.6f); CB("lead", -6.8f, 6.8f, H + 0.2f, H + 0.45f, z0 - 0.1f, z0 + 2.6f); CB("white", -4.1f, 4.1f, H, H + 0.22f, z1 - 0.2f, z1 + 0.3f);
            // outside windows in three rows
            for (int side = 0; side < 3; side++)
            {
                Vector3 n = side == 0 ? b : side == 1 ? -b : a, t = side == 2 ? b : a;
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 o = side == 2 ? CP(i * 3.4f, 0f, z1) : CP(side == 0 ? W : -W, 0f, CamZ + i * 3.4f); Part wh = CM("white"), gl = CM("glass");
                    Pane(wh, o + n * 0.03f, t, n, 0.82f, 0.8f, 2.7f, 1f, 1f); Pane(gl, o + n * 0.045f, t, n, 0.64f, 0.95f, 2.55f, 1f, 1f);
                    RoundPane(wh, o + n * 0.03f, t, n, 0.82f, 4.1f, 5.5f, 1f); RoundPane(gl, o + n * 0.045f, t, n, 0.64f, 4.25f, 5.45f, 1f);
                    RoundPane(wh, o + n * 0.03f, t, n, 0.8f, 7f, 8.1f, 1f); RoundPane(CM("cgHoney"), o + n * 0.045f, t, n, 0.64f, 7.12f, 8.08f, 1.2f);
                    for (int r = 0; r < 2; r++)
                    {
                        float m = r == 0 ? 1.75f : 5.1f, hh = r == 0 ? 0.8f : 0.88f; for (int k = -2; k <= 2; k++) OBox(CM("iron"), o + n * 0.09f + t * k * 0.22f + up * m, t * 0.014f, up * hh, n * 0.014f);
                        for (int k = -1; k <= 1; k++) OBox(CM("iron"), o + n * 0.09f + up * (m + k * 0.5f), t * 0.62f, up * 0.014f, n * 0.014f);
                    }
                }
                if (side == 2) continue;
                int s = side == 0 ? 1 : -1; if (s > 0) for (int i = -2; i < 2; i++) { float z = CamZ + i * 3.4f + 1.7f; CB("white", W + 0.02f, W + 0.34f, 3.25f, 3.85f, z - 0.45f, z + 0.45f); CB("iron", W + 0.34f, W + 0.36f, 3.32f, 3.78f, z - 0.3f, z + 0.15f); }
                for (int i = -1; i <= 1; i += 2) Bar("white", CP(s * (W + 0.08f), 0f, CamZ + i * 8.7f), CP(s * (W + 0.08f), H, CamZ + i * 8.7f), 0.12f);
            }
            // upper square with stepped gables, corner turrets, half domes to the front and to the qibla
            const float U = 6.9f, top = 12.65f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = i == 0 ? a : i == 1 ? -a : i == 2 ? b : -b, t = i < 2 ? b : a, o = CP(0f, 0f, CamZ) + n * U;
                if (i == 0) for (int s = -1; s <= 1; s += 2) OBox(CM("cream"), o - n * 0.15f + t * s * 5.55f + up * (H + top) * 0.5f, t * 1.35f, up * (top - H) * 0.5f, n * 0.15f);   // open behind the half dome
                else OBox(CM("cream"), o - n * 0.15f + up * (H + top) * 0.5f, t * U, up * (top - H) * 0.5f, n * 0.15f);
                if (i == 0) OBox(CM("cream"), o - n * 0.15f + up * 12.4f, t * U, up * 0.3f, n * 0.15f);
                OBox(CM("white"), o + up * top, t * (U + 0.15f), up * 0.1f, n * 0.2f);
                OBox(CM("cream"), o + up * (top + 0.4f), t * 4.6f, up * 0.4f, n * 0.2f); OBox(CM("lead"), o + up * (top + 0.84f), t * 4.75f, up * 0.06f, n * 0.28f); OBox(CM("cream"), o + up * (top + 1.2f), t * 2.8f, up * 0.35f, n * 0.2f); OBox(CM("lead"), o + up * (top + 1.6f), t * 2.95f, up * 0.06f, n * 0.28f);
                if (i > 1) for (int k = -2; k <= 2; k++) { float h = 11.5f - Mathf.Abs(k) * 0.35f; RoundPane(CM("white"), o + t * k * 1.9f + n * 0.03f, t, n, 0.62f, 10.1f, h, 1f); RoundPane(CM("cgHoney"), o + t * k * 1.9f + n * 0.045f, t, n, 0.5f, 10.2f, h, 1.2f); }
                else
                {
                    Vector3 hd = CP(0f, 0f, CamZ) + n * 4.65f; HalfLathe(CM("cream"), hd, new[] { new Vector2(4.7f, H), new Vector2(4.7f, 10.75f) }, n); HalfLathe(CM("lead"), hd, Dome(4.85f, 2.5f, 10.75f), n);
                    for (int s = -3; s <= 3; s++) { Vector3 d = Quaternion.AngleAxis(s * 18f, up) * n; RoundPane(CM("cgHoney"), hd + d * 4.73f, Vector3.Cross(up, d), d, 0.3f, 9.95f, 10.3f, 1.2f); }
                }
                float cx = i % 2 == 0 ? 1f : -1f, cz = i < 2 ? 1f : -1f; Vector3 co = CP(cx * 8.2f, 0f, CamZ + cz * 8.2f), cu = CP(cx * 6.1f, 0f, CamZ + cz * 6.1f);
                Lathe(CM("cream"), co, new[] { new Vector2(0.95f, H), new Vector2(0.95f, H + 1.9f), new Vector2(1.1f, H + 2f), new Vector2(1.1f, H + 2.15f) }, 8, 0.39f); Lathe(CM("lead"), co, Dome(1.1f, 1.3f, H + 2.15f), 12); Alem(co, H + 3.4f, 0.4f);
                Lathe(CM("cream"), cu, new[] { new Vector2(0.75f, top), new Vector2(0.75f, top + 1.3f), new Vector2(0.9f, top + 1.4f) }, 8, 0.39f); Lathe(CM("lead"), cu, Dome(0.9f, 1.1f, top + 1.4f), 10);
            }
            CFloor("lead", -U, U, CamZ - U, CamZ + U, top + 0.02f, 2f);
            // drum with its ring of honeycomb windows, lead dome
            Vector3 c = CP(0f, 0f, CamZ);
            Lathe(CM("cream"), c, new[] { new Vector2(6.75f, top), new Vector2(6.7f, 15f), new Vector2(6.95f, 15.1f), new Vector2(6.95f, 15.35f), new Vector2(6.6f, 15.35f) }, 32);
            for (int s = 0; s < 24; s++)
            {
                Vector3 d = Quaternion.AngleAxis(s * 15f, up) * a, t = Vector3.Cross(up, d); RoundPane(CM("white"), c + d * 6.76f, t, d, 0.5f, 13.3f, 14.3f, 1f); RoundPane(CM("cgHoney"), c + d * 6.78f, t, d, 0.38f, 13.4f, 14.28f, 1.2f);
                d = Quaternion.AngleAxis(s * 15f + 7.5f, up) * a; OBox(CM("cream"), c + d * 6.8f + up * 14f, Vector3.Cross(up, d) * 0.17f, up * 1.15f, d * 0.2f);
            }
            Lathe(CM("lead"), c, Dome(6.75f, 5.3f, 15.35f), 32); Alem(c, 20.5f, 1f);
        }

        void MosquePortico()
        {
            Vector3 up = Vector3.up, a = camA, b = camB; float W = CamW, zf = CamFront, zb = CamZ - CamW; float[] e = { -W, -6.79f, -4.17f, -1.55f, 1.55f, 4.17f, 6.79f, W };
            CFloor("cgRug", -W + 0.3f, W - 0.3f, zf + 0.35f, zb, 0.02f, 1f); CFloor("cgMarble", -1.5f, 1.5f, zf - 0.3f, zf + 2.2f, 0.035f, 1.5f);
            for (int s = -1; s <= 1; s += 2) CB("cream", s * W, s * (W - 0.4f), 0f, 4.9f, zf - 0.2f, zb, true);
            CB("cream", -W, W, 4.85f, 6.1f, zf - 0.25f, zb + 0.1f, true); CB("white", -W - 0.2f, W + 0.2f, 6.1f, 6.3f, zf - 0.45f, zb); CB("white", -W - 0.05f, W + 0.05f, 4.9f, 5.02f, zf - 0.33f, zf - 0.2f); CB("lead", -W, W, 6.3f, 6.38f, zf - 0.3f, zb);
            for (int i = 0; i < 7; i++)
            {
                bool mid = i == 3; float m = (e[i] + e[i + 1]) * 0.5f, half = (e[i + 1] - e[i]) * 0.5f, hw = half - 0.2f, sp = 3f, rise = mid ? 1.5f : 1.3f; Vector3 o = CP(m, 0f, zf);
                ArchWall("cream", o, b, a, half, hw, sp, rise, 4.9f, 0.4f, "white", "cream");
                // sunburst of wood and amber glass over the arch
                const int N = 8; Vector3 fc = o + up * sp; Part wd = CM("cgWood"), am = CM("cgAmber");
                for (int k = 0; k < N; k++)
                {
                    float a0 = Mathf.PI * k / N, a1 = Mathf.PI * (k + 1) / N; Vector3 p0 = b * Mathf.Cos(a0) * hw + up * Mathf.Sin(a0) * rise, p1 = b * Mathf.Cos(a1) * hw + up * Mathf.Sin(a1) * rise, d = p0 * 0.5f;
                    foreach (int q in new[] { -1, 1 }) Tri(am, fc, fc + p0, fc + p1, Vector2.zero, Vector2.right, Vector2.up, a * q);
                    if (k > 0) OBox(wd, fc + d, d, Vector3.Cross(a, d).normalized * 0.025f, a * 0.04f);
                    OBox(wd, fc + (p0 + p1) * 0.25f, (p1 - p0) * 0.25f, (p0 + p1).normalized * 0.025f, a * 0.04f);
                }
                CB("cgWood", m - hw, m + hw, sp - 0.07f, sp + 0.07f, zf - 0.06f, zf + 0.06f);
                if (mid)
                {
                    for (int s = -1; s <= 1; s += 2) { CB("cgWood", s * hw, s * 0.02f, 0f, sp, zf - 0.05f, zf + 0.05f, true); for (int k = 0; k < 3; k++) CB("cgWood2", s * (hw - 0.14f), s * 0.16f, 0.2f + k * 0.95f, 0.98f + k * 0.95f, zf - 0.075f, zf + 0.075f); CB("gold", s * 0.1f, s * 0.06f, 1.05f, 1.35f, zf - 0.12f, zf - 0.05f); }   // both wings are shut
                    CB("cgBlack", -1.34f, 1.34f, 2.62f, 2.98f, zf - 0.16f, zf - 0.1f); CSign(Upper(TesrifatciName), CP(0f, 2.8f, zf - 0.18f), -a, 2.5f, 0.2f, new Color(1f, 0.16f, 0.12f));
                }
                else
                {
                    CB("cgWood2", m - hw, m + hw, 0f, 0.95f, zf - 0.04f, zf + 0.04f, true); CB("cgClear", m - hw, m + hw, 0.95f, sp, zf - 0.015f, zf + 0.015f, true);
                    for (int k = 0; k <= 3; k++) { float x = m - hw + hw * 2f * k / 3f; CB("cgWood", x - 0.04f, x + 0.04f, 0f, sp, zf - 0.06f, zf + 0.06f); if (k < 3) CB("cgWood", x + 0.12f, x + hw * 0.6667f - 0.12f, 0.18f, 0.78f, zf - 0.055f, zf + 0.055f); }
                    CB("cgWood", m - hw, m + hw, 0.92f, 1f, zf - 0.06f, zf + 0.06f); CB("cgWood", m - hw, m + hw, 2.2f, 2.26f, zf - 0.05f, zf + 0.05f);
                }
                for (int r = 0; r < 2; r++) { Vector3 q = CP(m, 0f, r == 0 ? zf + 1.55f : zf + 5.4f); float rr = half * 0.92f; Lathe(CM("cream"), q, new[] { new Vector2(rr, 6.35f), new Vector2(rr, 6.8f) }, 14); Lathe(CM("lead"), q, Dome(rr + 0.06f, rr * 0.85f, 6.8f), 14); Alem(q, 6.8f + rr * 0.85f - 0.1f, 0.3f); }
            }
            for (int i = 0; i < 8; i++)
            {
                // grey-blue shafts, white carved capitals, lanterns between the arches
                float x = Mathf.Clamp(e[i], -W + 0.25f, W - 0.25f); Vector3 q = CP(x, 0f, zf - 0.38f); Lathe(CM("cgGrey", true), q, new[] { new Vector2(0.2f, 0.3f), new Vector2(0.18f, 2.5f) }, 12); Lathe(CM("white", true), q, new[] { new Vector2(0.3f, 0f), new Vector2(0.3f, 0.2f), new Vector2(0.2f, 0.32f) }, 12);
                Lathe(CM("white"), q, new[] { new Vector2(0.18f, 2.5f), new Vector2(0.24f, 2.58f), new Vector2(0.22f, 2.66f), new Vector2(0.34f, 2.95f), new Vector2(0.34f, 3.05f), new Vector2(0f, 3.05f) }, 8, 0.39f);
                CB("cream", x - 0.2f, x + 0.2f, 0f, 3f, zf - 0.15f, zf + 0.2f, true); if (i == 0 || i == 7) continue;
                Vector3 l = CP(x, 3.75f, zf - 0.42f); OBox(CM("iron"), l + up * 0.2f + a * 0.1f, b * 0.02f, up * 0.02f, a * 0.14f); OBox(CM("lamp"), l, b * 0.08f, up * 0.14f, a * 0.08f); OBox(CM("iron"), l + up * 0.17f, b * 0.11f, up * 0.03f, a * 0.11f);
            }
            // inside the portico: shoe racks, lamps, the carved door
            string[] shoe = { "cgBlack", "brown", "iron", "cgWood", "blue" };
            for (int s = -1; s <= 1; s += 2)
            {
                float x0 = s * 2.4f, x1 = s * 7.8f, z = zb - 0.38f; for (int k = 0; k < 5; k++) CB("cgWood2", x0, x1, 0.06f + k * 0.36f, 0.1f + k * 0.36f, z, zb, k == 4);
                CB("cgWood2", x0, x1, 0f, 1.5f, zb - 0.03f, zb, true); for (int k = 0; k <= 4; k++) { float x = Mathf.Lerp(x0, x1, k / 4f); CB("cgWood2", x - 0.025f, x + 0.025f, 0f, 1.54f, z, zb); }
                System.Random r = new System.Random(7 + s); for (int k = 0; k < 26; k++) { float x = x0 + s * (0.25f + (float)r.NextDouble() * 4.9f), y = 0.1f + r.Next(4) * 0.36f; string m = shoe[r.Next(shoe.Length)]; for (int q = 0; q < 2; q++) CB(m, x + q * 0.12f, x + q * 0.12f + 0.09f, y, y + 0.09f, z + 0.04f, z + 0.3f); }
                CB("cgTile", s * 1.75f, s * 9f, 1.7f, 2.2f, zb - 0.03f, zb); RoundPane(CM("white"), CP(s * 4.9f, 0f, zb - 0.03f), b, -a, 0.75f, 2.5f, 3.7f, 1f); RoundPane(CM("cgStained"), CP(s * 4.9f, 0f, zb - 0.045f), b, -a, 0.62f, 2.6f, 3.68f, 1f);
                CB("lamp", s * 4.9f - 0.3f, s * 4.9f + 0.3f, 4.74f, 4.84f, -9.6f, -9.3f);
                CB("cgWood", s * 1.2f, s * 1.12f, 0f, 3.1f, zb - 0.05f, zb + 0.5f); CB("cgWood2", s * 1.12f, s * 1.04f, 0.02f, 3f, zb + 0.45f, zb + 1.5f, true); for (int k = 0; k < 3; k++) CB("cgWood", s * 1.04f, s * 1.02f, 0.25f + k * 0.95f, 1f + k * 0.95f, zb + 0.6f, zb + 1.35f);
                CB("cgMarble", s * 1.2f, s * 1.6f, 0f, 3.5f, zb - 0.1f, zb);
            }
            CB("cgWood2", -1.2f, 1.2f, 0f, 3.1f, zb + 0.02f, zb + 0.12f, true); CB("cgMarble", -1.6f, 1.6f, 3.1f, 3.5f, zb - 0.1f, zb); Pane(CM("cgBand"), CP(0f, 0f, zb - 0.06f), b, -a, 1.5f, 3.55f, 4.15f, 2.5f, 1f);
        }

        const float HallI = 8.95f, GalY = 3.8f, CeilY = 9f;
        void Glazing(Vector3 o, Vector3 t, Vector3 n, float hw, float y0, float y1)
        {
            RoundPane(CM("white"), o + n * 0.02f, t, n, hw + 0.11f, y0 - 0.1f, y1, 1f); RoundPane(CM("cgStained"), o + n * 0.035f, t, n, hw, y0, y1, 1f);
        }
        void MosqueHall()
        {
            Vector3 up = Vector3.up, a = camA, b = camB; const float I = HallI, S = CamS, G = GalY, CE = CeilY; float z0 = CamZ - I, z1 = CamZ + I, s0 = CamZ - S, s1 = CamZ + S;
            Quad(CM("cgRug"), CP(-I, 0.02f, z0), CP(I, 0.02f, z0), CP(I, 0.02f, z1), CP(-I, 0.02f, z1), Vector2.zero, new Vector2(I * 2f / 0.72f, I * 2f / 1.28f), up);
            // walls: tiles below, warm paint above, rows of coloured glass
            for (int w = 0; w < 4; w++)
            {
                Vector3 n = w == 0 ? b : w == 1 ? -b : w == 2 ? -a : a, t = w < 2 ? a : b, o = CP(0f, 0f, CamZ) - n * (I - 0.02f); float gap = w == 3 ? 1.25f : 0f;   // n looks into the hall
                for (int q = -1; q <= 1; q += 2) { Vector3 h = o + t * q * (gap + I) * 0.5f; Pane(CM("cgTile"), h, t, n, (I - gap) * 0.5f, 0f, 2.3f, I - gap, 2.3f); if (w == 3) Pane(CM("cgPeach"), h, t, n, (I - gap) * 0.5f, 2.3f, 3.1f, 1f, 1f); }
                Pane(CM("cgPeach"), o, t, n, I, w == 3 ? 3.1f : 2.3f, CE, 1f, 1f);
                if (w < 2) Pane(CM("cgBand"), o + n * 0.01f, t, n, I, 2.3f, 2.55f, I * 4f, 1f); else if (w == 2) for (int q = -1; q <= 1; q += 2) Pane(CM("cgBand"), o + n * 0.01f + t * q * 5.2f, t, n, 3.7f, 4.4f, 4.9f, 8f, 1f);
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 p = o + t * i * 3.4f; if (i == 0 && w == 3) continue;
                    if (w == 2 && i == 0) { Glazing(p, t, n, 0.5f, 7.3f, 8.28f); continue; }
                    if (w != 3 && !(w == 2 && Mathf.Abs(i) == 1)) Glazing(p, t, n, 0.55f, 1f, 2.1f);
                    Glazing(p, t, n, 0.54f, 5.3f, 6.5f); if (w != 3) Glazing(p, t, n, 0.34f, 7.75f, 7.95f);
                }
            }
            // ceilings beside the dome square
            CB("white", -I, -S, CE, CE + 0.2f, z0, z1); CB("white", S, I, CE, CE + 0.2f, z0, z1); CB("white", -S, S, CE, CE + 0.2f, z0, s0);
            for (int i = 0; i < 4; i++) { float x = i % 2 == 0 ? -S : S, z = i < 2 ? s0 : s1; CB("cream", x - 0.5f, x + 0.5f, 2.6f, CE, z - 0.5f, z + 0.5f, true); CB("cgTile", x - 0.54f, x + 0.54f, 0f, 2.6f, z - 0.54f, z + 0.54f, true); CB("white", x - 0.6f, x + 0.6f, CE - 0.25f, CE, z - 0.6f, z + 0.6f); CB("cgNavy", x - 0.56f, x + 0.56f, 2.6f, 2.7f, z - 0.56f, z + 0.56f); }
            // galleries on three sides: slab with a blue band, tiled round columns below, striped arches above
            const float h0 = 3.8f, h1 = 8.2f, sx = 7.7f;   // the stair opening on the left
            CB("white", -I, -S + 0.35f, G - 0.3f, G, z0, s1, true); CB("white", S - 0.35f, sx, G - 0.3f, G, z0, s1, true); CB("white", sx, I, G - 0.3f, G, z0, h0, true); CB("white", sx, I, G - 0.3f, G, h1, s1, true); CB("white", -S, S, G - 0.3f, G, z0, s0 + 0.35f, true);
            CFloor("cgRug", -I, -S + 0.3f, z0, s1, G + 0.015f, 1.1f); CFloor("cgRug", S - 0.3f, sx, z0, s1, G + 0.015f, 1.1f); CFloor("cgRug", -S + 0.3f, S - 0.3f, z0, s0 + 0.3f, G + 0.015f, 1.1f);
            for (int side = 0; side < 3; side++)
            {
                Vector3 n = side == 0 ? -b : side == 1 ? b : a, t = side < 2 ? a : b, o = CP(side == 0 ? S : side == 1 ? -S : 0f, 0f, side == 2 ? s0 : CamZ);   // n: into the middle
                Pane(CM("cgBand"), o + n * 0.37f, t, n, S - 0.5f, G - 0.32f, G + 0.02f, 24f, 1f);
                OBox(CM("cgRail", true), o + n * 0.28f + up * (G + 0.45f), t * (S - 0.5f), up * 0.42f, n * 0.04f); OBox(CM("white"), o + n * 0.28f + up * (G + 0.9f), t * (S - 0.5f), up * 0.05f, n * 0.08f);
                for (int k = -1; k <= 1; k++)
                {
                    const float bay = (S * 2f - 1f) / 3f; Vector3 c = o + t * k * bay; ArchWall("cgPeach", c, t, n, bay * 0.5f, bay * 0.5f - 0.14f, 6f, 1.6f, CE, 0.4f, "cgRed", "white");
                    if (k == 1) continue; Vector3 q = o + t * (k + 0.5f) * bay;
                    Lathe(CM("cgTile", true), q, new[] { new Vector2(0.27f, 0f), new Vector2(0.27f, 1f), new Vector2(0.27f, 2f), new Vector2(0.27f, 3.2f) }, 8, 0.39f); Lathe(CM("white"), q, new[] { new Vector2(0.27f, 3.2f), new Vector2(0.42f, 3.5f) }, 14); Lathe(CM("white"), q, new[] { new Vector2(0.36f, 0f), new Vector2(0.36f, 0.18f), new Vector2(0.27f, 0.24f) }, 14);
                    Lathe(CM("white", true), q, new[] { new Vector2(0.22f, G), new Vector2(0.15f, G + 0.2f), new Vector2(0.14f, 5.6f), new Vector2(0.27f, 5.9f), new Vector2(0.27f, 6f) }, 12);
                }
                // wall under the great arch, full of coloured windows
                OBox(CM("cgPeach"), o - n * 0.1f + up * (CE + 12.5f) * 0.5f, t * S, up * (12.5f - CE) * 0.5f, n * 0.1f);
                for (int k = -2; k <= 2; k++) Glazing(o + t * k * 1.75f, t, n, 0.45f, 9.6f, 10.7f - Mathf.Abs(k) * 0.35f);
                OBox(CM("white"), o + up * 8.85f, t * (S - 0.5f), up * 0.15f, n * 0.24f); Pane(CM("cgBand"), o + n * 0.25f, t, n, S - 0.5f, 8.7f, 9f, 24f, 1f);
            }
            for (int s = -1; s <= 1; s += 2) { OBox(CM("cgRail", true), CP(s * 7.6f, G + 0.45f, s1), b * 1.3f, up * 0.42f, a * 0.04f); OBox(CM("white"), CP(s * 7.6f, G + 0.9f, s1), b * 1.3f, up * 0.05f, a * 0.08f); }
            // stair to the gallery along the left wall
            for (int i = 0; i < 24; i++) CB("cgWood2", 7.85f, I, i < 2 ? 0f : (i - 1) * G / 24f, (i + 1) * G / 24f, 10f - (i + 1) * 0.2583f, 10f - i * 0.2583f, true);
            Bar("cgWood", CP(7.85f, 1f, 10f), CP(7.85f, G + 0.9f, h0), 0.06f, true); for (int i = 0; i <= 6; i++) { float t = i / 6f; Bar("cgWood", CP(7.85f, G * t, Mathf.Lerp(10f, h0, t)), CP(7.85f, G * t + 0.95f, Mathf.Lerp(10f, h0, t)), 0.04f); }
            OBox(CM("cgRail", true), CP(sx, G + 0.45f, (h0 + h1) * 0.5f), a * (h1 - h0) * 0.5f, up * 0.42f, b * 0.03f); OBox(CM("cgRail", true), CP((sx + I) * 0.5f, G + 0.45f, h1), b * (I - sx) * 0.5f, up * 0.42f, a * 0.03f);
        }

        void MosqueQibla()
        {
            Vector3 up = Vector3.up, a = camA, b = camB; const float S = CamS, R = 4f, Y = 8.4f, K = 3.4f, D = 2.6f; float z1 = CamZ + HallI, s1 = CamZ + S, zq = z1 - 0.02f;
            ArchWall("cgPeach", CP(0f, 0f, s1), b, -a, S, R, Y, K, 12.5f, 0.4f, "cgRed", "white");
            System.Func<int, int, Vector3> E = (u, v) => { float h = Mathf.PI * u / 12f, e = Mathf.PI * 0.5f * v / 6f; return new Vector3(-Mathf.Cos(h) * R * Mathf.Cos(e), Y + K * Mathf.Sin(e), s1 + Mathf.Sin(h) * D * Mathf.Cos(e)); };
            for (int i = 0; i < 12; i++) for (int j = 0; j < 6; j++)   // the half dome
            {
                Vector3 p0 = E(i, j), p1 = E(i + 1, j), p2 = E(i + 1, j + 1), p3 = E(i, j + 1), m = (p0 + p1 + p2 + p3) * 0.25f, w = b * -m.x + up * (Y - m.y) + a * (s1 - m.z);
                if (j < 5) Quad(CM("cgDome"), CP(p0.x, p0.y, p0.z), CP(p1.x, p1.y, p1.z), CP(p2.x, p2.y, p2.z), CP(p3.x, p3.y, p3.z), Vector2.zero, Vector2.one, w); else Tri(CM("cgDome"), CP(p0.x, p0.y, p0.z), CP(p1.x, p1.y, p1.z), CP(p2.x, p2.y, p2.z), Vector2.zero, Vector2.right, Vector2.one, w);
                if (j == 0) Quad(CM("white"), CP(p0.x, Y, p0.z), CP(p1.x, Y, p1.z), CP(p1.x, Y, z1), CP(p0.x, Y, z1), Vector2.zero, Vector2.one, -up);
            }
            for (int s = -1; s <= 1; s += 2) { CB("white", s * R, s * (S + 0.2f), Y, Y + 0.2f, s1, z1); CB("cgPeach", s * S, s * (S + 0.2f), Y, CeilY, s1, z1); }
            // mihrab: marble frame, striped niche, golden crown
            CB("cgMarble", -1.7f, -0.85f, 0f, 4.1f, zq - 0.75f, zq, true); CB("cgMarble", 0.85f, 1.7f, 0f, 4.1f, zq - 0.75f, zq, true); ArchWall("cgMarble", CP(0f, 0f, zq - 0.375f), b, -a, 0.86f, 0.85f, 2.7f, 0.85f, 4.1f, 0.75f, null, null);
            Vector3 mid = CP(0f, 0f, zq - 0.7f);
            for (int i = 0; i < 10; i++)
            {
                float a0 = Mathf.PI * i / 10f, a1 = Mathf.PI * (i + 1) / 10f; Vector3 p0 = CP(-Mathf.Cos(a0) * 0.85f, 0f, zq - 0.7f + Mathf.Sin(a0) * 0.66f), p1 = CP(-Mathf.Cos(a1) * 0.85f, 0f, zq - 0.7f + Mathf.Sin(a1) * 0.66f), w = mid - (p0 + p1) * 0.5f;
                Quad(CM(i % 2 == 0 ? "cgNavy" : "cgMarble"), p0, p1, p1 + up * 2.7f, p0 + up * 2.7f, Vector2.zero, new Vector2(0.3f, 2.7f), w);
                Vector3 q0 = Vector3.Lerp(p0, mid, 0.3f) + up * 3.25f, q1 = Vector3.Lerp(p1, mid, 0.3f) + up * 3.25f; Quad(CM("gold"), p0 + up * 2.7f, p1 + up * 2.7f, q1, q0, Vector2.zero, Vector2.one, w - up * 0.3f); Tri(CM("gold"), q0, q1, mid + up * 3.5f, Vector2.zero, Vector2.zero, Vector2.zero, w - up);
            }
            Pane(CM("cgBand"), CP(0f, 0f, zq - 0.77f), b, -a, 1.6f, 3.65f, 4.05f, 4f, 1f); CB("gold", -1.85f, 1.85f, 4.1f, 4.22f, zq - 0.85f, zq); for (int s = -2; s <= 2; s++) CB("cgMarble", s * 0.72f - 0.36f, s * 0.72f + 0.36f, 4.22f, 5.1f - Mathf.Abs(s) * 0.3f, zq - 0.5f, zq);
            for (int s = -1; s <= 1; s += 2)
            {
                CB("cgGrey", s * 1.2f, s * 1.35f, 0.1f, 3.5f, zq - 0.78f, zq - 0.75f);
                Lathe(CM("gold", true), CP(s * 2.2f, 0f, zq - 0.6f), new[] { new Vector2(0.24f, 0f), new Vector2(0.2f, 0.08f), new Vector2(0.05f, 0.2f), new Vector2(0.09f, 0.5f), new Vector2(0.04f, 0.8f), new Vector2(0.14f, 1f) }, 10); Lathe(CM("white"), CP(s * 2.2f, 0f, zq - 0.6f), new[] { new Vector2(0.08f, 1f), new Vector2(0.08f, 1.9f), new Vector2(0f, 1.95f) }, 8);
            }
            // minbar on the right: straight marble stair with a pointed canopy
            const float x0 = -5.2f, x1 = -4.2f, za = 9.3f, zt = za + 3f, xm = (x0 + x1) * 0.5f;
            for (int i = 0; i < 10; i++) CB("cgMarble", x0 + 0.1f, x1 - 0.1f, 0f, (i + 1) * 0.25f, za + i * 0.3f, za + (i + 1) * 0.3f, true); CB("cgMarble", x0 + 0.1f, x1 - 0.1f, 0f, 2.5f, zt, zq, true);
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? x0 : x1;
                for (int q = -1; q <= 1; q += 2) { Vector3 h = b * (x + q * 0.05f), p0 = camO + h + a * za, p1 = camO + h + a * zt; Quad(CM("cgRail", true), p0, p1, p1 + up * 3.3f, p0 + up * 0.85f, Vector2.zero, new Vector2(3f, 2.4f), b * q); }
                Bar("cgMarble", CP(x, 0.87f, za), CP(x, 3.32f, zt), 0.14f); CB("cgMarble", x - 0.07f, x + 0.07f, 0f, 2.7f, za - 0.16f, za + 0.02f, true); CB("cgMarble", x - 0.06f, x + 0.06f, 2.5f, 4.9f, zt, zt + 0.14f); CB("cgMarble", x - 0.06f, x + 0.06f, 2.5f, 4.9f, zq - 0.14f, zq); CB("cgRail", x - 0.04f, x + 0.04f, 2.5f, 3.3f, zt, zq, true);
            }
            CB("cgMarble", x0 - 0.1f, x1 + 0.1f, 2.6f, 3f, za - 0.18f, za + 0.04f); Pane(CM("cgBand"), CP(xm, 0f, za - 0.2f), b, -a, 0.45f, 2.66f, 2.94f, 2f, 1f); CB("cgMarble", x0 - 0.12f, x1 + 0.12f, 4.85f, 5f, zt - 0.05f, zq);
            Lathe(CM("cgNavy"), CP(xm, 5f, zt + 0.6f), new[] { new Vector2(0.62f, 0f), new Vector2(0.5f, 0.3f), new Vector2(0f, 1.7f) }, 8, 0.39f); Lathe(CM("gold"), CP(xm, 5f, zt + 0.6f), new[] { new Vector2(0.06f, 1.5f), new Vector2(0.1f, 1.8f), new Vector2(0f, 2.1f) }, 8);
            // kürsü on the left, bookshelves, radiators, clocks
            CB("cgMarble", 4.2f, 5.4f, 0f, 1.5f, zq - 1.5f, zq - 0.3f, true); CB("cgWood2", 4.1f, 5.5f, 1.5f, 1.58f, zq - 1.6f, zq - 0.2f, true); CB("cgRail", 4.1f, 4.16f, 1.58f, 2.1f, zq - 1.6f, zq - 0.2f); CB("cgRail", 5.44f, 5.5f, 1.58f, 2.1f, zq - 1.6f, zq - 0.9f); CB("cgRail", 4.1f, 5.5f, 1.58f, 2.1f, zq - 1.6f, zq - 1.54f);
            for (int i = 0; i < 5; i++) CB("cgWood2", 5.55f, 6.1f, 0f, 1.5f - i * 0.3f, zq - 0.6f - i * 0.25f, zq - 0.35f - i * 0.25f, true);
            string[] covers = { "cgRed", "green", "blue", "cgWood2", "gold" };
            for (int s = -1; s <= 1; s += 2)
            {
                CB("cgWood", s * 8.9f, s * 8.55f, 0f, 1.7f, 11.4f, 13.2f, true); System.Random r = new System.Random(4 + s);
                for (int k = 0; k < 4; k++) for (float z = 11.5f; z < 13.05f; z += 0.1f) CB(covers[r.Next(5)], s * 8.6f, s * 8.52f, 0.12f + k * 0.4f, 0.36f + k * 0.4f + (float)r.NextDouble() * 0.06f, z, z + 0.08f);
                for (int i = -1; i < 2; i++) for (int k = 0; k < 9; k++) if (s < 0 || i < 0) CB("white", s * 8.9f, s * 8.8f, 0.15f, 0.8f, CamZ + i * 3.4f - 0.5f + k * 0.115f, CamZ + i * 3.4f - 0.42f + k * 0.115f);
                Vector3 ck = CP(s * 2.9f, 3.7f, zq); for (int q = 0; q < 2; q++) { Part m = CM(q == 0 ? "cgWood" : "white"); Arch(m, ck - a * (0.03f + q * 0.02f), b, up, -a, 0.3f - q * 0.04f); Arch(m, ck - a * (0.03f + q * 0.02f), b, -up, -a, 0.3f - q * 0.04f); }
                OBox(CM("cgBlack"), ck - a * 0.06f + up * 0.08f, b * 0.012f, up * 0.09f, a * 0.005f); OBox(CM("cgBlack"), ck - a * 0.06f + b * 0.08f, b * 0.1f, up * 0.01f, a * 0.005f);
            }
            CB("cgBlack", 2.35f, 3.45f, 2.75f, 3.2f, zq - 0.08f, zq);   // the digital clock; MosqueLife writes the time
        }

        static void Disc(Part m, Vector3 o, Vector3 t, Vector3 u, Vector3 n, float r)
        {
            Vector2 h = Vector2.one * 0.5f;
            for (int i = 0; i < 24; i++) { float a0 = i * Mathf.PI / 12f, a1 = (i + 1) * Mathf.PI / 12f; Vector2 e0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), e1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)); Tri(m, o, o + (t * e0.x + u * e0.y) * r, o + (t * e1.x + u * e1.y) * r, h, h + e0 * 0.5f, h + e1 * 0.5f, n); }
        }
        void MosqueDome()
        {
            Vector3 up = Vector3.up, c = CP(0f, 0f, CamZ); const float S = CamS, Y = 9f, T = 12.4f; const int N = 12;
            // pendentives: the sphere between the square and the ring
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? 1f : -1f, sz = q < 2 ? 1f : -1f;
                System.Func<int, int, Vector3> E = (u, v) =>
                {
                    float an = Mathf.PI * 0.5f * u / N, ca = Mathf.Cos(an), sa = Mathf.Sin(an), r = Mathf.Lerp(S / Mathf.Max(ca, sa), S, v / 4f);
                    return c + camB * ca * r * sx * 0.997f + up * (Y + (T - Y) / S * Mathf.Sqrt(Mathf.Max(0f, 2f * S * S - r * r))) + camA * sa * r * sz * 0.997f;
                };
                for (int i = 0; i < N; i++) for (int j = 0; j < 4; j++)
                {
                    Vector3 p0 = E(i, j), p1 = E(i + 1, j), p2 = E(i + 1, j + 1), p3 = E(i, j + 1), w = c + up * Y - (p0 + p2) * 0.5f; Part m = CM("cream");
                    if ((p3 - p0).sqrMagnitude > 1e-5f) Tri(m, p0, p2, p3, Vector2.zero, Vector2.zero, Vector2.zero, w); if ((p1 - p2).sqrMagnitude > 1e-5f) Tri(m, p0, p1, p2, Vector2.zero, Vector2.zero, Vector2.zero, w);
                }
                Vector3 d = (camB * sx + camA * sz).normalized, t = Vector3.Cross(up, d), nn = (-d - up * 0.5f).normalized, u2 = Vector3.Cross(nn, t).normalized; if (u2.y < 0f) u2 = -u2;
                Disc(CM("cgMedal"), c + d * 6.95f + up * 11.1f, t, u2, nn, 0.95f);   // the round black and gold medallion
            }
            Lathe(CM("cgPeach"), c, new[] { new Vector2(S, T), new Vector2(S, 14.9f) }, 32, 0f, -1f); Lathe(CM("cgBand"), c, new[] { new Vector2(S - 0.06f, T), new Vector2(S - 0.06f, T + 0.5f) }, 32, 0f, -1f); Lathe(CM("gold"), c, new[] { new Vector2(S - 0.1f, 14.75f), new Vector2(S - 0.1f, 14.95f) }, 32, 0f, -1f);
            for (int s = 0; s < 24; s++) { Vector3 d = Quaternion.AngleAxis(s * 15f, up) * camA; Glazing(c + d * (S - 0.05f), Vector3.Cross(up, d), -d, 0.36f, 13.25f, 14.13f); }
            Lathe(CM("cgDome"), c, Dome(S, 5f, 14.9f), 32, 0f, -1f); Disc(CM("cgMedal"), c + up * 19.5f, camB, camA, -up, 1.7f);
            // the great chandelier: white and gold rings full of crystal lamps on long cables
            for (int r = 0; r < 3; r++)
            {
                float rr = 2f - r * 0.6f, y = 4.3f + r * 0.6f; int n = 20 - r * 5; Lathe(CM("gold"), c, new[] { new Vector2(rr, y), new Vector2(rr + 0.06f, y + 0.08f), new Vector2(rr, y + 0.16f) }, 24); Lathe(CM("gold"), c, new[] { new Vector2(rr - 0.05f, y), new Vector2(rr - 0.05f, y + 0.16f) }, 24, 0f, -1f);
                for (int i = 0; i < n; i++) { Vector3 d = Quaternion.AngleAxis(i * 360f / n, up) * camA; Lathe(CM("lamp"), c + d * rr, new[] { new Vector2(0.03f, y + 0.18f), new Vector2(0.075f, y + 0.28f), new Vector2(0f, y + 0.46f) }, 6); Lathe(CM("cgMarble"), c + d * rr, new[] { new Vector2(0f, y - 0.3f), new Vector2(0.05f, y - 0.14f), new Vector2(0f, y) }, 4); }
                if (r < 2) for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.AngleAxis(i * 90f + 45f, up) * camA; Bar("gold", c + d * rr + up * (y + 0.1f), c + d * (rr - 0.6f) + up * (y + 0.7f), 0.03f); }
            }
            Lathe(CM("gold"), c, new[] { new Vector2(0f, 3.9f), new Vector2(0.28f, 4.3f), new Vector2(0.12f, 4.8f), new Vector2(0.2f, 5.6f), new Vector2(0.04f, 6.2f) }, 10);
            for (int i = 0; i < 4; i++) { Vector3 d = Quaternion.AngleAxis(i * 90f + 45f, up) * camA; Bar("iron", c + d * 0.8f + up * 5.6f, c + d * 0.25f + up * 19.4f, 0.025f); }
        }
    }
}
