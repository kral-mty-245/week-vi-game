using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    public partial class Ferry
    {
        const float MainY = 1.6f, Ceil = 4.35f, TopY = 4.5f, RoofY = 7.15f, Half = 5.8f, Bow = 27f, Stern = -25f;

        /// <summary>One mesh per material, colliders beside it.</summary>
        class Mesher
        {
            class Part { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); }
            readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
            readonly Transform root; readonly GameObject flat;
            public Mesher(Transform root) { this.root = root; flat = new GameObject("Solid"); flat.transform.SetParent(root, false); }

            public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, float s = 1f)
            {
                Part p; if (!parts.TryGetValue(m, out p)) parts[m] = p = new Part();
                Vector3 n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(c - a, d - a);
                if (Vector3.Dot(n, outward) < 0f) { Vector3 q = b; b = d; d = q; n = -n; }
                n.Normalize(); int i = p.v.Count;
                p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d); for (int k = 0; k < 4; k++) p.n.Add(n);
                float u = (b - a).magnitude / s, w = (d - a).magnitude / s;
                p.uv.Add(Vector2.zero); p.uv.Add(new Vector2(u, 0f)); p.uv.Add(new Vector2(u, w)); p.uv.Add(new Vector2(0f, w));
                p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3);
            }
            public void Box(Material m, Vector3 c, Vector3 size, bool solid) { Box(m, c, size, Quaternion.identity, solid); }
            public void Box(Material m, Vector3 c, Vector3 size, Quaternion q, bool solid)
            {
                Vector3[] ax = { q * Vector3.right * (size.x * 0.5f), q * Vector3.up * (size.y * 0.5f), q * Vector3.forward * (size.z * 0.5f) };
                for (int k = 0; k < 3; k++) for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 n = ax[k] * s, a = ax[(k + 1) % 3], b = ax[(k + 2) % 3];
                    Quad(m, c + n - a - b, c + n + a - b, c + n + a + b, c + n - a + b, n);
                }
                if (solid) Solid(c, size, q);
            }
            public void Solid(Vector3 c, Vector3 size, Quaternion q)
            {
                if (q == Quaternion.identity) { BoxCollider f = flat.AddComponent<BoxCollider>(); f.center = c; f.size = size; return; }
                GameObject g = new GameObject("SolidTilted"); g.transform.SetParent(root, false); g.transform.localPosition = c; g.transform.localRotation = q;
                g.AddComponent<BoxCollider>().size = size;
            }
            /// <summary>A plank from a to b (top surface), w wide.</summary>
            public void Ramp(Material m, Vector3 a, Vector3 b, float w)
            {
                Quaternion q = Quaternion.LookRotation(b - a); Box(m, (a + b) * 0.5f - q * Vector3.up * 0.1f, new Vector3(w, 0.2f, (b - a).magnitude), q, true);
            }
            public void Tube(Material m, Vector3 b, float r0, float r1, float h, int seg, bool cap)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)), u = Vector3.up * h;
                    Quad(m, b + d0 * r0, b + d1 * r0, b + d1 * r1 + u, b + d0 * r1 + u, d0 + d1);
                    if (cap) Quad(m, b + u, b + u + d0 * r1, b + u + d1 * r1, b + u, Vector3.up);
                }
            }
            /// <summary>A ring of twelve little boxes (life buoy, steering wheel, simit) around the axis n.</summary>
            public void Ring(Material a, Material b, Vector3 c, Vector3 n, float r, float thick)
            {
                Quaternion q = Quaternion.LookRotation(n, Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up);
                for (int i = 0; i < 12; i++)
                {
                    Quaternion w = q * Quaternion.Euler(0f, 0f, i * 30f);
                    Box(i % 3 == 0 ? a : b, c + w * Vector3.right * r, new Vector3(thick, r * 0.56f, thick * 0.9f), w, false);
                }
            }
            public void Flush()
            {
                foreach (KeyValuePair<Material, Part> kv in parts)
                {
                    Mesh mesh = new Mesh { name = "Ferry", indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.SetVertices(kv.Value.v); mesh.SetNormals(kv.Value.n); mesh.SetUVs(0, kv.Value.uv); mesh.SetTriangles(kv.Value.t, 0); mesh.RecalculateBounds();
                    GameObject g = new GameObject("Mesh"); g.transform.SetParent(root, false);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                }
                parts.Clear();
            }
        }

        class Person { public Transform t; public CharacterRig rig; public CubeAnimator cube; public Vector3 a, b; public bool walks; public float wait; }
        readonly List<Person> people = new List<Person>();
        readonly List<Vector4> seats = new List<Vector4>();   // xyz + yaw
        CubeAnimator captain; Transform crowd; Light[] lights; int made;

        /// <summary>Half width of the hull at z: straight sides, a pointed bow and a rounded stern.</summary>
        static float Wide(float z)
        {
            if (z > 13f) { float k = (z - 13f) / (Bow - 13f); return Half * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k)) * (1f - 0.12f * k); }
            if (z < -18f) { float k = (-18f - z) / 7f; return Half * Mathf.Sqrt(Mathf.Max(0.12f, 1f - k * k * 0.6f)); }
            return Half;
        }
        static float Sheer(float z) { return z > 13f ? 0.9f * Mathf.Pow((z - 13f) / (Bow - 13f), 2f) : 0f; }
        static Material C(float r, float g, float b) { return MaterialLibrary.Cloth(new Color(r, g, b)); }

        void BuildShip()
        {
            Transform T = transform;
            Rigidbody rb = gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            Mesher m = new Mesher(T);
            Material hull = C(0.07f, 0.08f, 0.10f), white = C(0.94f, 0.94f, 0.91f), red = C(0.62f, 0.12f, 0.10f), mustard = C(0.90f, 0.66f, 0.14f), black = C(0.05f, 0.05f, 0.05f);
            Material wood = C(0.50f, 0.30f, 0.16f), slat = C(0.60f, 0.38f, 0.21f), deck = C(0.45f, 0.40f, 0.33f), floor = C(0.36f, 0.20f, 0.14f), frame = C(0.20f, 0.13f, 0.09f), steel = C(0.80f, 0.81f, 0.80f), life = C(0.93f, 0.36f, 0.10f);
            Material glass = MaterialLibrary.Glass("ferry", new Color(0.55f, 0.75f, 0.82f, 0.22f)), lamp = MaterialLibrary.Neon(new Color(1f, 0.9f, 0.7f), "ferrylamp");
            Vector3 up = Vector3.up, X = Vector3.right, Z = Vector3.forward; Quaternion id = Quaternion.identity;

            // ---- hull: a loft of cross-sections, dark above a red water line, mustard stripe, white bulwark at both ends
            List<float> zs = new List<float>();
            for (float z = Stern; z < -18.1f; z += 1f) zs.Add(z);
            zs.AddRange(new[] { -18f, -16.2f, DoorZ - 1.1f, DoorZ + 1.1f });
            for (int i = 1; i <= 12; i++) zs.Add(Mathf.Lerp(DoorZ + 1.1f, 13f, i / 12f));
            for (float z = 14f; z < 26.1f; z += 1f) zs.Add(z);
            zs.AddRange(new[] { 26.6f, 26.9f, Bow });
            for (int i = 1; i < zs.Count; i++)
            {
                float z0 = zs[i - 1], z1 = zs[i], w0 = Wide(z0), w1 = Wide(z1), s0 = Sheer(z0), s1 = Sheer(z1);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 o = X * s + Z * (z0 >= 13f ? 0.4f : 0f);
                    m.Quad(red, new Vector3(s * w0 * 0.8f, -1.6f, z0), new Vector3(s * w1 * 0.8f, -1.6f, z1), new Vector3(s * w1 * 0.97f, 0.25f, z1), new Vector3(s * w0 * 0.97f, 0.25f, z0), o);
                    m.Quad(hull, new Vector3(s * w0 * 0.97f, 0.25f, z0), new Vector3(s * w1 * 0.97f, 0.25f, z1), new Vector3(s * w1, 1.62f + s1, z1), new Vector3(s * w0, 1.62f + s0, z0), o);
                    m.Quad(mustard, new Vector3(s * (w0 + 0.03f), 1.42f + s0, z0), new Vector3(s * (w1 + 0.03f), 1.42f + s1, z1), new Vector3(s * (w1 + 0.03f), 1.62f + s1, z1), new Vector3(s * (w0 + 0.03f), 1.62f + s0, z0), o);
                    m.Quad(deck, new Vector3(0f, MainY, z0), new Vector3(0f, MainY, z1), new Vector3(s * w1, MainY, z1), new Vector3(s * w0, MainY, z0), up, 2f);
                    if (s > 0 && z0 == DoorZ - 1.1f) continue;   // the boarding gap
                    Vector3 p0 = new Vector3(s * w0, MainY, z0), p1 = new Vector3(s * w1, MainY, z1), c = (p0 + p1) * 0.5f; float len = (p1 - p0).magnitude;
                    Quaternion q = Quaternion.LookRotation(p1 - p0);
                    if (z0 >= 13f || z1 <= -18f)
                    {
                        Vector3 h0 = up * (1.05f + s0), h1 = up * (1.05f + s1), in_ = -X * s * 0.1f;
                        m.Quad(white, p0 + up * s0, p1 + up * s1, p1 + h1, p0 + h0, o); m.Quad(white, p0 + in_, p1 + in_, p1 + in_ + h1, p0 + in_ + h0, -o);
                        m.Box(frame, c + (h0 + h1) * 0.5f, new Vector3(0.2f, 0.08f, len + 0.06f), Quaternion.LookRotation(p1 + h1 - p0 - h0), false);
                    }
                    else Rail(m, steel, p0, p1);
                    m.Solid(c + up * 0.75f, new Vector3(0.14f, 1.5f, len + 0.1f), q);
                }
            }
            float sw = Wide(Stern);
            m.Quad(hull, new Vector3(-sw, -1.2f, Stern), new Vector3(sw, -1.2f, Stern), new Vector3(sw, 1.62f, Stern), new Vector3(-sw, 1.62f, Stern), -Z);
            m.Box(white, new Vector3(0f, MainY + 0.52f, Stern), new Vector3(sw * 2f, 1.05f, 0.12f), false); m.Box(frame, new Vector3(0f, MainY + 1.08f, Stern), new Vector3(sw * 2f, 0.08f, 0.2f), false);
            m.Solid(new Vector3(0f, MainY + 0.75f, Stern), new Vector3(sw * 2f, 1.5f, 0.2f), id);
            m.Solid(new Vector3(0f, MainY - 0.15f, (Stern + Bow) * 0.5f), new Vector3(Half * 2f, 0.3f, Bow - Stern), id);
            // the gap in the rail: closed at sea
            railGate = new GameObject("RailGate");
            railGate.transform.SetParent(T, false); railGate.transform.localPosition = new Vector3(Half, MainY, DoorZ);
            BoxCollider rc = railGate.AddComponent<BoxCollider>(); rc.center = up * 0.8f; rc.size = new Vector3(0.16f, 1.6f, 2.4f);
            for (int k = 0; k < 3; k++) MeshFactory.Box(railGate.transform, "Mesh", up * (0.35f + k * 0.35f), new Vector3(0.05f, 0.05f, 2.2f), white);

            // ---- main saloon z -17..13, x +-4.6
            const float W = 4.6f, A = -17f, F = 13f;
            m.Quad(floor, new Vector3(-W, MainY + 0.02f, A), new Vector3(-W, MainY + 0.02f, F), new Vector3(W, MainY + 0.02f, F), new Vector3(W, MainY + 0.02f, A), up, 1.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                SideWall(m, white, frame, glass, s * W, A, F, MainY, Ceil, s > 0 ? DoorZ : 999f, 1.15f);
                for (float z = -15.6f; z < F; z += 5.2f) m.Ring(red, white, new Vector3(s * (W + 0.12f), MainY + 0.5f, z), X * s, 0.32f, 0.11f);
            }
            EndWall(m, white, frame, glass, W, A, MainY, Ceil, 1.1f); EndWall(m, white, frame, glass, W, F, MainY, Ceil, 1.1f);
            for (float z = A + 1.2f; z < F; z += 2.4f) m.Box(white, new Vector3(0f, Ceil - 0.08f, z), new Vector3(W * 2f, 0.14f, 0.16f), false);                       // ceiling beams
            for (int s = -1; s <= 1; s += 2) m.Box(steel, new Vector3(s * 2.3f, Ceil - 0.2f, (A + F) * 0.5f), new Vector3(0.07f, 0.07f, F - A - 0.4f), false);          // pipes
            for (float z = A + 2.4f; z < F; z += 4.8f) m.Box(lamp, new Vector3(0f, Ceil - 0.05f, z), new Vector3(1.1f, 0.06f, 0.22f), false);
            for (float z = -8.1f; z < 9f; z += 3.1f) for (int s = -1; s <= 1; s += 2) { m.Tube(white, new Vector3(s * 1.3f, MainY, z), 0.07f, 0.07f, Ceil - MainY, 8, false); m.Solid(new Vector3(s * 1.3f, MainY + 1.3f, z), new Vector3(0.14f, 2.6f, 0.14f), id); }
            // wooden benches in facing pairs, like the old steamers
            float[] rows = { -10.4f, -8.9f, -7.3f, -5.8f, -4.2f, -2.7f, -1.1f, 0.4f, 2f, 3.5f, 5.1f, 6.6f };
            for (int i = 0; i < rows.Length; i++) for (int s = -1; s <= 1; s += 2) Bench(m, slat, frame, new Vector3(s * 2.95f, MainY, rows[i]), i % 2 == 0 ? 0f : 180f, 2.7f, 3);
            // tea counter across the front
            m.Box(wood, new Vector3(0f, MainY + 0.5f, 11.7f), new Vector3(4.4f, 1f, 0.6f), true); m.Box(white, new Vector3(0f, MainY + 1.04f, 11.65f), new Vector3(4.7f, 0.08f, 0.85f), false);
            m.Tube(mustard, new Vector3(-1.5f, MainY + 1.08f, 11.75f), 0.2f, 0.16f, 0.55f, 10, true); m.Tube(steel, new Vector3(-1.5f, MainY + 1.63f, 11.75f), 0.11f, 0.13f, 0.18f, 10, true);   // samovar and pot
            Material tea = C(0.66f, 0.16f, 0.05f), simit = C(0.72f, 0.42f, 0.16f);
            for (int i = 0; i < 7; i++) m.Tube(tea, new Vector3(-0.8f + i * 0.2f, MainY + 1.08f, 11.45f + (i % 2) * 0.15f), 0.035f, 0.045f, 0.1f, 6, true);
            for (int i = 0; i < 9; i++) m.Ring(simit, simit, new Vector3(0.95f + (i % 3) * 0.36f, MainY + 1.13f + (i / 3) * 0.08f, 11.6f), up, 0.12f, 0.06f);
            m.Box(frame, new Vector3(0f, MainY + 2.35f, 11.36f), new Vector3(3f, 0.5f, 0.06f), false);
            Label(T, "BÜFE  ·  ÇAY  ·  SİMİT", new Vector3(0f, MainY + 2.35f, 11.31f), 0f, 2.6f, 0.3f, new Color(0.98f, 0.86f, 0.4f));

            // ---- open decks at both ends: benches, bollards, anchor winch, the stairs up
            for (int s = -1; s <= 1; s += 2)
            {
                Bench(m, slat, frame, new Vector3(s * 2.8f, MainY, 14.8f), 0f, 2.6f, 3); Bench(m, slat, frame, new Vector3(s * 2.3f, MainY, 17.4f), 0f, 2.2f, 2);
                m.Tube(black, new Vector3(s * 2.6f, MainY, 21f), 0.16f, 0.2f, 0.5f, 8, true); m.Tube(black, new Vector3(s * 4f, MainY, -21.8f), 0.16f, 0.2f, 0.5f, 8, true);
            }
            m.Box(black, new Vector3(0f, MainY + 0.35f, 21.6f), new Vector3(1.3f, 0.7f, 0.8f), true); m.Tube(white, new Vector3(0f, MainY, 23.6f), 0.07f, 0.04f, 4.2f, 6, true);
            Bench(m, slat, frame, new Vector3(2.4f, MainY, -17.6f), 180f, 2.4f, 2);
            const float SX = -2.7f; Vector3 foot = new Vector3(SX, MainY, -23.6f), head = new Vector3(SX, TopY, -18f), run = head - foot, mid = (foot + head) * 0.5f;
            Quaternion sq = Quaternion.LookRotation(run); float rl = run.magnitude;
            for (int i = 0; i < 14; i++) m.Box(steel, Vector3.Lerp(foot, head, (i + 0.5f) / 14f) - up * 0.02f, new Vector3(1.5f, 0.06f, 0.36f), false);
            m.Solid(mid - sq * up * 0.1f, new Vector3(1.6f, 0.2f, rl + 0.1f), sq);
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(white, mid + X * s * 0.8f + up * 0.05f, new Vector3(0.07f, 0.3f, rl), sq, false); m.Box(steel, mid + X * s * 0.8f + up * 0.95f, new Vector3(0.05f, 0.05f, rl), sq, false);
                for (int k = 0; k < 4; k++) m.Box(steel, Vector3.Lerp(foot, head, k / 3f) + X * s * 0.8f + up * 0.5f, new Vector3(0.05f, 0.95f, 0.05f), false);
                m.Solid(mid + X * s * 0.82f + up * 0.6f, new Vector3(0.06f, 1.1f, rl - 0.3f), sq);
            }

            // ---- upper deck z -18..13.5
            const float UW = 5.5f;
            m.Box(white, new Vector3(0f, (Ceil + TopY) * 0.5f, -2.25f), new Vector3(UW * 2f, TopY - Ceil, 31.5f), true);
            m.Quad(deck, new Vector3(-UW, TopY + 0.01f, -18f), new Vector3(-UW, TopY + 0.01f, 13.5f), new Vector3(UW, TopY + 0.01f, 13.5f), new Vector3(UW, TopY + 0.01f, -18f), up, 2f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (UW - 0.1f);
                Rail(m, steel, new Vector3(x, TopY, -18f), new Vector3(x, TopY, 13.4f)); m.Solid(new Vector3(x, TopY + 0.75f, -2.3f), new Vector3(0.14f, 1.5f, 31.4f), id);
                for (float z = -15f; z < 13f; z += 7f) m.Ring(red, white, new Vector3(s * (UW - 0.02f), TopY + 0.6f, z), X * s, 0.34f, 0.11f);
                for (float z = -16.5f; z < 13f; z += 4.9f) if (Mathf.Abs(z - DoorZ) > 1.3f) m.Box(white, new Vector3(s * 5.45f, (MainY + Ceil) * 0.5f, z), new Vector3(0.1f, Ceil - MainY, 0.1f), false);
                for (int k = 0; k < 3; k++)   // life rafts on the saloon roof
                {
                    Vector3 c = new Vector3(s * 2.9f, RoofY + 0.6f, -3.2f + k * 2.6f); Quaternion q = Quaternion.Euler(0f, 0f, 45f);
                    m.Box(white, c, new Vector3(0.75f, 0.75f, 1.6f), q, false); m.Box(life, c, new Vector3(0.78f, 0.78f, 0.22f), q, false);
                }
            }
            CrossRail(m, steel, -UW, UW, 13.4f); CrossRail(m, steel, SX + 0.85f, UW, -17.9f); CrossRail(m, steel, -UW, SX - 0.85f, -17.9f);
            for (int i = 0; i < 6; i++) for (int s = -1; s <= 1; s += 2) Bench(m, slat, frame, new Vector3(s * 2.5f, TopY, -14.6f + i * 1.65f), i % 2 == 0 ? 0f : 180f, 2.4f, 2);

            // ---- upper saloon z -5..6.5
            const float V = 3.9f;
            for (int s = -1; s <= 1; s += 2) SideWall(m, white, frame, glass, s * V, -5f, 6.5f, TopY, RoofY - 0.1f, 999f, 0f);
            EndWall(m, white, frame, glass, V, -5f, TopY, RoofY - 0.1f, 1f); EndWall(m, white, frame, glass, V, 6.5f, TopY, RoofY - 0.1f, 1f);
            m.Quad(floor, new Vector3(-V, TopY + 0.03f, -5f), new Vector3(-V, TopY + 0.03f, 6.5f), new Vector3(V, TopY + 0.03f, 6.5f), new Vector3(V, TopY + 0.03f, -5f), up, 1.5f);
            for (int i = 0; i < 6; i++) for (int s = -1; s <= 1; s += 2) Bench(m, slat, frame, new Vector3(s * 2.5f, TopY, -3.6f + i * 1.65f), i % 2 == 0 ? 0f : 180f, 2.4f, 2);
            for (float z = -4f; z < 6.5f; z += 3.2f) m.Box(lamp, new Vector3(0f, RoofY - 0.14f, z), new Vector3(1f, 0.05f, 0.2f), false);
            m.Box(white, new Vector3(0f, RoofY, 0.75f), new Vector3(V * 2f + 1f, 0.2f, 12.5f), true);

            // ---- wheelhouse z 8.2..12.4
            const float B = 2.9f;
            for (int s = -1; s <= 1; s += 2) SideWall(m, white, frame, glass, s * B, 8.2f, 12.4f, TopY, RoofY + 0.1f, 999f, 0f);
            EndWall(m, white, frame, glass, B, 12.4f, TopY, RoofY + 0.1f, 0f); EndWall(m, white, frame, glass, B, 8.2f, TopY, RoofY + 0.1f, 0.95f);
            m.Box(white, new Vector3(0f, RoofY + 0.2f, 10.3f), new Vector3(B * 2f + 0.8f, 0.2f, 5f), true);
            m.Quad(floor, new Vector3(-B, TopY + 0.03f, 8.2f), new Vector3(-B, TopY + 0.03f, 12.4f), new Vector3(B, TopY + 0.03f, 12.4f), new Vector3(B, TopY + 0.03f, 8.2f), up, 1.5f);
            m.Box(wood, new Vector3(0f, TopY + 0.45f, 12f), new Vector3(5.2f, 0.9f, 0.6f), true); for (int i = 0; i < 5; i++) m.Tube(mustard, new Vector3(-1.9f + i * 0.95f, TopY + 0.9f, 12f), 0.12f, 0.12f, 0.07f, 10, true);
            m.Ring(wood, slat, new Vector3(0f, TopY + 1.05f, 11.45f), Z, 0.42f, 0.06f); for (int i = 0; i < 4; i++) m.Box(slat, new Vector3(0f, TopY + 1.05f, 11.45f), new Vector3(0.05f, 1.1f, 0.05f), Quaternion.Euler(0f, 0f, i * 45f), false);
            m.Tube(mustard, new Vector3(1.5f, TopY, 11.3f), 0.07f, 0.07f, 1.1f, 8, true); m.Box(mustard, new Vector3(1.5f, TopY + 1.2f, 11.3f), new Vector3(0.16f, 0.3f, 0.3f), false);   // engine telegraph

            // ---- funnel, masts and flags
            m.Tube(mustard, new Vector3(0f, RoofY, -2.6f), 1.15f, 1.05f, 3f, 18, false); m.Tube(black, new Vector3(0f, RoofY + 3f, -2.6f), 1.08f, 1.02f, 0.9f, 18, true); m.Tube(red, new Vector3(0f, RoofY + 1.9f, -2.6f), 1.13f, 1.11f, 0.5f, 18, false);
            m.Tube(white, new Vector3(0f, RoofY + 0.3f, 9.2f), 0.1f, 0.05f, 5f, 8, true); m.Box(white, new Vector3(0f, RoofY + 3.4f, 9.2f), new Vector3(2.6f, 0.06f, 0.06f), false); m.Tube(white, new Vector3(0f, TopY, -17.7f), 0.07f, 0.04f, 4.6f, 8, true);
            Flag(m, new Vector3(0f, TopY + 3.9f, -17.75f)); Flag(m, new Vector3(0f, RoofY + 4.6f, 9.15f));
            for (int s = -1; s <= 1; s += 2) Label(T, "ORTAKÖY  –  LOS ANGELES", new Vector3(s * (Half + 0.04f), 0.95f, 2f), s > 0 ? 270f : 90f, 11f, 0.62f, new Color(0.95f, 0.95f, 0.92f));
            m.Flush();

            wake = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject g = new GameObject("Wake"); g.transform.SetParent(T, false); g.transform.localPosition = new Vector3((i - 1) * 4.9f, 0.03f, i == 1 ? Stern : 4f); g.transform.localRotation = Quaternion.Euler(0f, (1 - i) * 7f, 0f);
                float a = i == 1 ? 3f : 0.7f, b = i == 1 ? 4.5f : 1.8f;
                Mesher w = new Mesher(g.transform); w.Quad(MaterialLibrary.Foam, new Vector3(-a, 0f, 0f), new Vector3(-b, 0f, -34f), new Vector3(b, 0f, -34f), new Vector3(a, 0f, 0f), up, 6f); w.Flush();
                wake[i] = g.transform; g.SetActive(false);
            }
            lights = new Light[GInput.Light ? 1 : 3];
            for (int i = 0; i < lights.Length; i++)
            {
                GameObject g = new GameObject("CabinLight"); g.transform.SetParent(T, false); g.transform.localPosition = i == 2 ? new Vector3(0f, RoofY - 0.5f, 1f) : new Vector3(0f, Ceil - 0.5f, i == 0 ? -7f : 5f);
                lights[i] = g.AddComponent<Light>(); lights[i].type = LightType.Point; lights[i].range = 13f; lights[i].color = new Color(1f, 0.88f, 0.68f); lights[i].shadows = LightShadows.None;
            }
            crowd = new GameObject("Passengers").transform; crowd.SetParent(T, false);
        }

        static void CrossRail(Mesher m, Material steel, float x0, float x1, float z)
        {
            Rail(m, steel, new Vector3(x0, TopY, z), new Vector3(x1, TopY, z)); m.Solid(new Vector3((x0 + x1) * 0.5f, TopY + 0.75f, z), new Vector3(x1 - x0, 1.5f, 0.14f), Quaternion.identity);
        }

        static void Rail(Mesher m, Material steel, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.magnitude; if (len < 0.01f) return;
            Quaternion q = Quaternion.LookRotation(d); Vector3 c = (a + b) * 0.5f;
            for (int k = 0; k < 4; k++) m.Box(steel, c + Vector3.up * (0.28f + k * 0.26f), new Vector3(k == 3 ? 0.08f : 0.035f, k == 3 ? 0.06f : 0.035f, len + 0.04f), q, false);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
            for (int i = 0; i <= n; i++) m.Box(steel, Vector3.Lerp(a, b, i / (float)n) + Vector3.up * 0.54f, new Vector3(0.05f, 1.08f, 0.05f), q, false);
        }

        /// <summary>A long wall with a row of framed windows; doorZ: centre of a doorway of half width doorHalf.</summary>
        static void SideWall(Mesher m, Material wall, Material frame, Material glass, float x, float z0, float z1, float y0, float y1, float doorZ, float doorHalf)
        {
            const float Sill = 0.95f, Top = 2.15f, T = 0.1f;
            for (int part = 0; part < 2; part++)
            {
                float a = part == 0 ? z0 : doorZ + doorHalf, b = part == 0 ? Mathf.Min(z1, doorZ - doorHalf) : z1;
                if (b - a < 0.05f) continue;
                float c = (a + b) * 0.5f, l = b - a;
                m.Box(wall, new Vector3(x, y0 + Sill * 0.5f, c), new Vector3(T, Sill, l), false); m.Box(wall, new Vector3(x, (y0 + Top + y1) * 0.5f, c), new Vector3(T, y1 - y0 - Top, l), false);
                m.Box(glass, new Vector3(x, y0 + (Sill + Top) * 0.5f, c), new Vector3(0.02f, Top - Sill, l), false);
                for (int k = 0; k < 2; k++) m.Box(frame, new Vector3(x, y0 + (k == 0 ? Sill : Top), c), new Vector3(T + 0.05f, 0.07f, l), false);
                m.Solid(new Vector3(x, (y0 + y1) * 0.5f, c), new Vector3(T + 0.04f, y1 - y0, l), Quaternion.identity);
                int n = Mathf.Max(1, Mathf.RoundToInt(l / 0.85f));
                for (int i = 0; i <= n; i++) m.Box(i % 2 == 0 ? wall : frame, new Vector3(x, y0 + (Sill + Top) * 0.5f, Mathf.Lerp(a, b, i / (float)n)), new Vector3(T + 0.03f, Top - Sill, i % 2 == 0 ? 0.24f : 0.07f), false);
            }
            if (doorZ > 900f) return;
            m.Box(wall, new Vector3(x, (y0 + 2.25f + y1) * 0.5f, doorZ), new Vector3(T, y1 - y0 - 2.25f, doorHalf * 2f), false);
            for (int s = -1; s <= 1; s += 2) m.Box(frame, new Vector3(x, y0 + 1.12f, doorZ + s * doorHalf), new Vector3(T + 0.06f, 2.25f, 0.1f), false);
        }

        static void EndWall(Mesher m, Material wall, Material frame, Material glass, float half, float z, float y0, float y1, float door)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float l = half - door, c = s * (door + l * 0.5f);
                m.Box(wall, new Vector3(c, y0 + 0.475f, z), new Vector3(l, 0.95f, 0.1f), false); m.Box(wall, new Vector3(c, (y0 + 2.15f + y1) * 0.5f, z), new Vector3(l, y1 - y0 - 2.15f, 0.1f), false);
                m.Box(glass, new Vector3(c, y0 + 1.55f, z), new Vector3(l, 1.2f, 0.02f), false);
                for (int k = 0; k <= 2; k++) m.Box(k == 1 ? frame : wall, new Vector3(s * (door + l * k * 0.5f), y0 + 1.55f, z), new Vector3(k == 1 ? 0.08f : 0.24f, 1.2f, 0.13f), false);
                for (int k = 0; k < 2; k++) m.Box(frame, new Vector3(c, y0 + (k == 0 ? 0.95f : 2.15f), z), new Vector3(l, 0.07f, 0.15f), false);
                m.Solid(new Vector3(c, (y0 + y1) * 0.5f, z), new Vector3(l, y1 - y0, 0.14f), Quaternion.identity);
            }
            if (door > 0f) m.Box(wall, new Vector3(0f, (y0 + 2.25f + y1) * 0.5f, z), new Vector3(door * 2f, y1 - y0 - 2.25f, 0.1f), false);
        }

        /// <summary>A slatted wooden bench; yaw 0: people look towards +z.</summary>
        void Bench(Mesher m, Material slat, Material leg, Vector3 p, float yaw, float w, int n)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < 4; i++) m.Box(slat, p + q * new Vector3(0f, 0.45f, -0.17f + i * 0.125f), new Vector3(w, 0.04f, 0.1f), q, false);
            for (int i = 0; i < 4; i++) m.Box(slat, p + q * new Vector3(0f, 0.6f + i * 0.14f, -0.27f - i * 0.025f), new Vector3(w, 0.1f, 0.035f), q, false);
            for (int s = -1; s <= 1; s += 2) { m.Box(leg, p + q * new Vector3(s * (w * 0.5f - 0.12f), 0.22f, 0f), new Vector3(0.07f, 0.44f, 0.46f), q, false); m.Box(leg, p + q * new Vector3(s * (w * 0.5f - 0.12f), 0.75f, -0.3f), new Vector3(0.06f, 0.62f, 0.05f), q, false); }
            m.Solid(p + new Vector3(0f, 0.24f, 0f), new Vector3(w, 0.48f, 0.5f), Quaternion.identity); m.Solid(p + q * new Vector3(0f, 0.75f, -0.3f), new Vector3(w, 0.65f, 0.1f), Quaternion.identity);
            for (int i = 0; i < n; i++) { Vector3 s = p + q * new Vector3(((i + 0.5f) / n - 0.5f) * w, -0.06f, 0.02f); seats.Add(new Vector4(s.x, s.y, s.z, yaw)); }
        }

        static void Flag(Mesher m, Vector3 p)
        {
            Material red = C(0.85f, 0.05f, 0.08f), white = C(0.96f, 0.96f, 0.96f);
            m.Box(red, p + new Vector3(0f, 0f, -0.85f), new Vector3(0.03f, 1.05f, 1.6f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = p + new Vector3(s * 0.02f, 0f, -0.6f), st = p + new Vector3(s * 0.026f, 0f, -0.98f);
                Disc(m, white, c, 0.27f, s); Disc(m, red, c + new Vector3(s * 0.006f, 0f, -0.07f), 0.21f, s);
                for (int i = 0; i < 5; i++) { float a = i * 72f * Mathf.Deg2Rad; Vector3 d = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)), o = new Vector3(0f, Mathf.Cos(a), -Mathf.Sin(a)); m.Quad(white, st - o * 0.05f, st + d * 0.15f, st + o * 0.05f, st - d * 0.03f, Vector3.right * s); }
            }
        }
        static void Disc(Mesher m, Material mat, Vector3 c, float r, int s)
        {
            System.Func<float, Vector3> e = k => c + new Vector3(0f, Mathf.Sin(k * Mathf.PI / 4f), Mathf.Cos(k * Mathf.PI / 4f)) * r;
            for (int i = 0; i < 8; i++) m.Quad(mat, c, e(i), e(i + 0.5f), e(i + 1f), Vector3.right * s);
        }

        static void Label(Transform parent, string text, Vector3 p, float yaw, float w, float h, Color c)
        {
            GameObject g = new GameObject("Text"); g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            TextMesh tm = g.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c; tm.text = text;
            g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(tm.font); g.AddComponent<WorldTextFit>().Target = new Vector2(w, h);
        }

        /// <summary>What stays behind when the ship leaves: gangway, ticket barrier and the sign.</summary>
        void BuildBerth(Transform parent)
        {
            Transform b = new GameObject("FerryBerth").transform; b.SetParent(parent, false); b.SetPositionAndRotation(transform.position, transform.rotation);
            Mesher m = new Mesher(b); Material steel = C(0.80f, 0.81f, 0.80f), blue = C(0.08f, 0.22f, 0.45f);
            m.Ramp(MaterialLibrary.Wood, new Vector3(7.5f, 1.52f, DoorZ), new Vector3(5.6f, 1.63f, DoorZ), 1.9f);
            for (int s = -1; s <= 1; s += 2)
            {
                Rail(m, steel, new Vector3(7.4f, 1.5f, DoorZ + s * 0.98f), new Vector3(5.95f, 1.6f, DoorZ + s * 0.98f)); m.Solid(new Vector3(6.7f, 2.2f, DoorZ + s), new Vector3(1.6f, 1.5f, 0.1f), Quaternion.identity);
                m.Box(blue, new Vector3(7.5f, 2.1f, DoorZ + s * 1.1f), new Vector3(0.45f, 1.2f, 0.3f), true); m.Box(steel, new Vector3(7.5f, 3f, DoorZ + s * 1.55f), new Vector3(0.1f, 3f, 0.1f), true);
            }
            m.Box(blue, new Vector3(7.5f, 4.2f, DoorZ), new Vector3(0.12f, 0.75f, 3.4f), false);
            m.Flush();
            Label(b, "VAPUR  ·  " + (toLa ? "LOS ANGELES" : "ORTAKÖY"), new Vector3(7.58f, 4.34f, DoorZ), 270f, 3f, 0.3f, Color.white); Label(b, "BİLET  $100", new Vector3(7.58f, 4f, DoorZ), 270f, 1.6f, 0.2f, new Color(1f, 0.85f, 0.3f));
            gate = new GameObject("Gate"); gate.transform.SetParent(b, false); gate.transform.localPosition = new Vector3(7.5f, 1.5f, DoorZ);
            BoxCollider c = gate.AddComponent<BoxCollider>(); c.center = Vector3.up * 1.2f; c.size = new Vector3(0.2f, 2.4f, 2.2f);
            for (int k = 0; k < 3; k++) MeshFactory.Box(gate.transform, "Mesh", Vector3.up * (0.45f + k * 0.3f), new Vector3(0.06f, 0.06f, 1.9f), steel);
        }

        // ---------------------------------------------------------------- captain, crew and passengers
        void Crowd(float far)
        {
            bool near = far < 110f;
            if (crowd.gameObject.activeSelf != near) crowd.gameObject.SetActive(near);
            float night = MaterialLibrary.Night;
            for (int i = 0; i < lights.Length; i++) { bool on = near && night > 0.15f; if (lights[i].enabled != on) lights[i].enabled = on; if (on) lights[i].intensity = 9f * night; }
            if (!near) return;
            if (made == 0) { Shuffle(); made = 1; }
            int want = GInput.Light ? 20 : 58;
            for (int n = 0; n < 2 && made <= want; n++) AddPerson(made++);   // two per frame: no hitch when walking up to the pier
            float dt = Time.deltaTime;
            for (int i = 0; i < people.Count; i++)
            {
                Person p = people[i]; if (!p.walks) continue;
                if (p.wait > 0f) { p.wait -= dt; p.rig.anim.SetMove(0f, true); continue; }
                Vector3 d = p.b - p.t.localPosition; d.y = 0f;
                if (d.magnitude < 0.2f) { Vector3 q = p.a; p.a = p.b; p.b = q; p.wait = Random.Range(1.5f, 6f); continue; }
                p.t.localPosition += d.normalized * 1.15f * dt; p.t.localRotation = Quaternion.Slerp(p.t.localRotation, Quaternion.LookRotation(d), dt * 6f);
                p.rig.anim.SetMove(1.15f, true);
            }
        }

        void Shuffle()
        {
            System.Random r = new System.Random(toLa ? 1851 : 1984);
            for (int i = seats.Count - 1; i > 0; i--) { int j = r.Next(i + 1); Vector4 s = seats[i]; seats[i] = seats[j]; seats[j] = s; }
        }

        static readonly Vector4[] Standing =   // xyz + yaw: leaning at the rails, chatting on the open decks
        {
            new Vector4(5.2f, MainY, 2f, 90f), new Vector4(5.2f, MainY, -6f, 90f), new Vector4(-5.2f, MainY, 5f, 270f), new Vector4(-5.2f, MainY, -3f, 270f), new Vector4(3f, MainY, 19.6f, 40f), new Vector4(-2.6f, MainY, 19.4f, 320f),
            new Vector4(2.6f, MainY, -22.6f, 160f), new Vector4(0.8f, MainY, -23.2f, 200f), new Vector4(4.9f, TopY, -9f, 90f), new Vector4(-4.9f, TopY, -4f, 270f), new Vector4(4.9f, TopY, 4f, 90f), new Vector4(-4.9f, TopY, 9f, 270f), new Vector4(0.6f, TopY, -17f, 180f)
        };
        static readonly Vector3[] Walks =
        {
            new Vector3(0f, MainY, -15.5f), new Vector3(0f, MainY, 9f), new Vector3(-5.2f, MainY, -15f), new Vector3(-5.2f, MainY, 11f), new Vector3(0f, TopY, -16f), new Vector3(0f, TopY, -6.2f), new Vector3(4.6f, TopY, -16f), new Vector3(4.6f, TopY, 12f), new Vector3(-4.6f, TopY, -16f), new Vector3(-4.6f, TopY, 12f)
        };

        void AddPerson(int k)
        {
            System.Random r = new System.Random(k * 97 + (toLa ? 7 : 11));
            CharacterStyle st = CharacterBuilder.RandomStyle(r);
            Vector3 pos; float yaw = 0f; string loop = null; bool sit = false; Person p = new Person();
            int stand = k % 5 == 0 ? k / 5 - 2 : -1;
            if (k == 1)   // the captain: white shirt, navy trousers, white cap, at the wheel
            {
                st = new CharacterStyle { shirt = new Color(0.96f, 0.96f, 0.95f), pants = new Color(0.07f, 0.09f, 0.17f), hatOn = true, hat = new Color(0.95f, 0.95f, 0.95f), mouth = 2, beard = true, hair = new Color(0.5f, 0.5f, 0.5f), height = 1.02f };
                pos = new Vector3(0f, TopY, 10.8f);
            }
            else if (k == 2) { st.hatOn = false; st.jacket = true; st.jacketColor = new Color(0.45f, 0.08f, 0.1f); pos = new Vector3(0.4f, MainY, 12.4f); yaw = 180f; loop = "hands_on_hips"; }   // tea seller
            else if (k == 3)   // deck hand at the gangway
            {
                st = new CharacterStyle { shirt = new Color(0.1f, 0.2f, 0.42f), pants = new Color(0.07f, 0.09f, 0.17f), hatOn = true, hat = new Color(0.1f, 0.2f, 0.42f), mouth = 1 };
                pos = new Vector3(5.2f, MainY, DoorZ + 1.7f); yaw = 120f; loop = "arms_crossed";
            }
            else if (k < 4 + Walks.Length / 2) { int w = (k - 4) * 2; p.walks = true; p.a = Walks[w]; p.b = Walks[w + 1]; pos = Vector3.Lerp(p.a, p.b, 0.15f + 0.7f * (float)r.NextDouble()); }
            else if (stand >= 0 && stand < Standing.Length) { pos = Standing[stand]; yaw = Standing[stand].w; loop = k % 3 == 0 ? "phone_text" : k % 3 == 1 ? "wait_idle" : "arms_crossed"; }
            else
            {
                if (k >= seats.Count) return;
                Vector4 s = seats[k]; pos = s; yaw = s.w; sit = true; int q = r.Next(10); loop = q < 4 ? "sit_relax" : q < 7 ? "sit_phone" : null;
            }
            if (sit) st.backpack = false;
            GameObject g = new GameObject("Yolcu"); g.transform.SetParent(crowd, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            p.t = g.transform; p.rig = CharacterBuilder.Build(g.transform, st, false, "Rig");
            p.cube = p.rig.GetComponent<CubeAnimator>();
            p.rig.anim.SetSeated(sit); p.rig.anim.SetMove(0f, true);
            if (p.cube != null) { p.cube.BaseOverride = loop; p.cube.BaseOverrideRate = 0.85f + 0.3f * (float)r.NextDouble(); }
            if ((loop == "sit_phone" || loop == "phone_text") && p.rig.handR != null) MeshFactory.Box(p.rig.handR, "Phone", new Vector3(0f, -0.12f, 0.06f), new Vector3(0.075f, 0.15f, 0.014f), MaterialLibrary.DarkGlass);
            if (!sit && !p.walks) { CapsuleCollider c = g.AddComponent<CapsuleCollider>(); c.center = Vector3.up * 0.92f; c.height = 1.8f; c.radius = 0.24f; }
            if (k == 1) { captain = p.cube; g.AddComponent<FerryCaptain>().ferry = this; }
            people.Add(p);
        }
    }
}
