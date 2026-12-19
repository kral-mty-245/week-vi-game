using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Player-flown aircraft (cheat menu): the helicopter and the jet. Arcade flight on top of Vehicle: the body keeps its
    /// rigidbody and collider, this component writes the velocity.
    /// Helicopter: W/S forward and back, A/D turn, Space up, Shift down.
    /// Jet: W/S throttle, A/D bank, Space climbs (straight up while slow, so it can leave any street), Shift dives.
    /// </summary>
    public class Aircraft : MonoBehaviour
    {
        Vehicle v;
        bool jet;
        Transform rotor, tail, flame;
        float spin, throttle, speed, pitch, roll, yaw;
        float tipAt, warnAt;

        public bool IsJet { get { return jet; } }
        public float Throttle { get { return throttle; } }
        /// <summary>Metres between the belly and whatever is below.</summary>
        public float Height { get; private set; }

        public static bool Is(string id) { return id == "helicopter" || id == "jet"; }

        // QA: -vcAir=helicopter|jet -> takes off, flies, lands, with a log line every second
        public static System.Collections.IEnumerator Qa(string id)
        {
            yield return new WaitForSeconds(3f); Vehicle v = Cheats.SpawnVehicle(id, true); if (v == null) { Debug.Log("[QA air] no vehicle"); yield break; }
            for (int i = 0; i < 26; i++) { Vehicle.QaThrottle = i < 1 ? 0f : i < 18 ? 1f : 0f; Vehicle.QaLift = i < 7 ? 1f : i > 17 ? -1f : 0f; Vehicle.QaSteer = i > 10 && i < 14 ? 0.6f : 0f; yield return new WaitForSeconds(1f); if (v == null) break; Debug.Log("[QA air] " + i + " h=" + (v.air != null ? v.air.Height.ToString("0.0") : "-") + " kmh=" + v.SpeedKmh.ToString("0") + " pos=" + v.transform.position + " hp=" + v.health); }
            Vehicle.QaThrottle = Vehicle.QaLift = Vehicle.QaSteer = 0f;
        }

        public static void Attach(Vehicle v)
        {
            if (v == null || v.def == null || !Is(v.def.id)) return;
            Aircraft a = v.gameObject.AddComponent<Aircraft>();
            a.v = v; a.jet = v.def.id == "jet";
            a.rotor = Vehicle.FindDeep(v.transform, "MainRotor"); a.tail = Vehicle.FindDeep(v.transform, "TailRotor"); a.flame = Vehicle.FindDeep(v.transform, "Flame");
            a.yaw = v.transform.eulerAngles.y;
            v.air = a;
        }

        static int Solid { get { return ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)); } }

        bool overSea;
        void Measure()
        {
            Height = 999f;
            foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 0.6f, Vector3.down, 400f, Solid, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform)) Height = Mathf.Min(Height, h.distance - 0.6f);
            overSea = Height > 900f || transform.position.y < -0.4f;
            if (overSea) Height = Mathf.Max(0f, transform.position.y - 0.5f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool on = v.driver != null && v.IsAlive;
            spin = Mathf.MoveTowards(spin, on ? 1f : 0f, dt * (on ? 0.8f : 0.25f));
            if (rotor != null) rotor.Rotate(0f, 1500f * spin * dt, 0f, Space.Self);
            if (tail != null) tail.Rotate(2100f * spin * dt, 0f, 0f, Space.Self);
            if (flame != null)
            {
                float f = on ? 0.15f + throttle * (0.9f + 0.1f * Mathf.Sin(Time.time * 60f)) : 0f;
                flame.gameObject.SetActive(f > 0.01f);
                flame.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, f));
            }
            if (on && GameManager.I != null && tipAt == 0f)
            {
                tipAt = Time.time;
                GameManager.I.Notify(GInput.Mobile ? (jet ? "GAZ/FREN: hız  ·  YÜKSEL: kalk, tırman  ·  ALÇAL: in" : "YÜKSEL/ALÇAL: irtifa  ·  GAZ/FREN: ileri geri")
                    : (jet ? "[W/S] hız  ·  [Space] kalk, tırman  ·  [Shift] alçal  ·  [A/D] yat" : "[Space] yüksel  ·  [Shift] alçal  ·  [W/S] ileri geri  ·  [A/D] dön"), UITheme.Cyan);
            }
            if (!on) tipAt = 0f;
        }

        /// <summary>One physics step; thr and steer are the normal driving inputs.</summary>
        public void Fly(float dt, float thr, float steer, bool up, bool down)
        {
            Rigidbody rb = v.rb;
            Measure();
            bool on = v.driver != null || v.qaDrive;
            Vector3 vel = rb.linearVelocity;
            if (!on)
            {
                // nobody on board: it comes down under its own weight and stops
                rb.useGravity = true;
                throttle = 0f; speed = 0f;
                float k = Height < 0.5f ? 4f : 0.4f;
                rb.AddForce(new Vector3(-vel.x, 0f, -vel.z) * k, ForceMode.Acceleration);
                pitch = Mathf.MoveTowards(pitch, 0f, dt * 30f); roll = Mathf.MoveTowards(roll, 0f, dt * 30f);
                rb.MoveRotation(Quaternion.Euler(pitch, yaw, roll));
                return;
            }
            rb.useGravity = false;
            float max = v.def.maxSpeed / 3.6f * Mathf.Clamp(Cheats.CarSpeed, 0.5f, 2f);
            float climb = (up ? 1f : 0f) - (down ? 1f : 0f);
            bool landed = Height < 0.35f;

            float turnBack;
            if (Border(out turnBack)) { steer = turnBack; if (Time.time > warnAt) { warnAt = Time.time + 6f; if (GameManager.I != null) GameManager.I.Notify("Harita burada bitiyor, geri dönüyoruz.", UITheme.Amber); } }

            Vector3 want;
            if (!jet)
            {
                float lift = spin > 0.55f ? 1f : 0f;
                float fwdMax = thr > 0f ? max : max * 0.4f;
                speed = Mathf.MoveTowards(speed, landed && climb <= 0f ? 0f : thr * fwdMax * lift, dt * 13f);
                float fast = Mathf.Clamp01(Mathf.Abs(speed) / 45f);
                yaw += steer * Mathf.Lerp(80f, 48f, fast) * dt;
                pitch = Mathf.Lerp(pitch, landed ? 0f : thr * 15f, dt * 2.6f);
                roll = Mathf.Lerp(roll, landed ? 0f : -steer * Mathf.Lerp(8f, 24f, fast), dt * 2.6f);
                want = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * speed;
                want.y = climb * (climb > 0f ? 13f : 11f) * lift + (landed ? 0f : Mathf.Sin(Time.time * 1.3f) * 0.12f);
                vel = Vector3.MoveTowards(vel, want, dt * 22f);
            }
            else
            {
                throttle = Mathf.Clamp01(throttle + thr * dt * 0.55f);
                speed = Mathf.MoveTowards(speed, throttle * max, dt * (thr < -0.1f ? 38f : 24f));
                float wing = Mathf.InverseLerp(22f, 48f, speed);
                yaw += steer * Mathf.Lerp(60f, 42f, wing) * dt * (landed && speed < 3f ? 0.6f : 1f);
                pitch = Mathf.Lerp(pitch, landed && climb <= 0f ? 0f : -climb * Mathf.Lerp(6f, 38f, wing), dt * 1.9f);
                roll = Mathf.Lerp(roll, landed ? 0f : -steer * Mathf.Lerp(10f, 58f, wing), dt * 2.4f);
                want = Quaternion.Euler(pitch * wing, yaw, 0f) * Vector3.forward * speed;
                want.y += (1f - wing) * climb * 12f;      // hovering on its lift nozzles
                vel = Vector3.MoveTowards(vel, want, dt * 70f);
            }
            float top = 330f;
            if (transform.position.y > top && vel.y > 0f) vel.y = 0f;
            // the sea carries: skim over the surface, never below it
            if (overSea && transform.position.y < 1.2f) { vel.y = Mathf.Max(vel.y, (0.6f - transform.position.y) * 5f); if (jet && pitch > 0f) pitch = Mathf.MoveTowards(pitch, 0f, dt * 90f); }
            rb.linearVelocity = vel;
            rb.angularVelocity = Vector3.zero;
            rb.MoveRotation(Quaternion.Euler(pitch, yaw, roll));
        }

        /// <summary>Near the edge of the map: the steering that brings the nose back to the middle.</summary>
        bool Border(out float steer)
        {
            steer = 0f;
            Vector3 p = transform.position;
            float x0 = -980f, x1 = 2070f, z0 = -930f, z1 = CityGenerator.NorthZ1 + 50f, m = jet ? 60f : 14f;
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null) OrtakoyMap.I.WorldEdges(out x0, out x1, out z0, out z1);
            x0 += m; x1 -= m; z0 += m; z1 -= m;
            if (p.x > x0 && p.x < x1 && p.z > z0 && p.z < z1) return false;
            Vector3 c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f) - p; c.y = 0f;
            float a = Vector3.SignedAngle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, c, Vector3.up);
            if (Mathf.Abs(a) < 50f) return false;      // already flying back in
            steer = Mathf.Sign(a) * 1.6f;
            return true;
        }

        // ---------------------------------------------------------------- looks
        /// <summary>A tube through oval rings: z, half width, half height, centre height.</summary>
        static void Loft(Transform root, string name, Vector4[] ring, Material mat, int seg = 14)
        {
            List<Vector3> vs = new List<Vector3>(); List<int> t = new List<int>();
            for (int i = 0; i < ring.Length; i++) for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f;
                vs.Add(new Vector3(Mathf.Cos(a) * ring[i].y, ring[i].w + Mathf.Sin(a) * ring[i].z, ring[i].x));
            }
            for (int i = 1; i < ring.Length; i++) for (int s = 0; s < seg; s++)
            {
                int a = (i - 1) * (seg + 1) + s, b = a + 1, c = a + seg + 1, d = c + 1;
                if (ring[ring.Length - 1].x < ring[0].x) { t.Add(a); t.Add(d); t.Add(b); t.Add(a); t.Add(c); t.Add(d); }   // listed nose first: outside faces out
                else { t.Add(a); t.Add(b); t.Add(d); t.Add(a); t.Add(d); t.Add(c); }
            }
            Put(root, name, vs, t, mat);
        }

        /// <summary>A flat plate from an outline (x, z), thickness th, optionally stood on edge for fins.</summary>
        static void Plate(Transform root, string name, Vector2[] p, float y, float th, Material mat, bool upright = false, float x = 0f, float lean = 0f)
        {
            List<Vector3> vs = new List<Vector3>(); List<int> t = new List<int>();
            System.Func<Vector2, float, Vector3> at = (q, o) => upright ? new Vector3(x + o + q.x * lean, y + q.x, q.y) : new Vector3(q.x, y + o, q.y);
            for (int side = 0; side < 2; side++)
            {
                int b = vs.Count; float o = side == 0 ? th * 0.5f : -th * 0.5f;
                foreach (Vector2 q in p) vs.Add(at(q, o));
                for (int i = 2; i < p.Length; i++) { t.Add(b); t.Add(b + i - 1); t.Add(b + i); t.Add(b); t.Add(b + i); t.Add(b + i - 1); }
            }
            for (int i = 0; i < p.Length; i++)
            {
                int b = vs.Count; Vector2 q = p[i], r = p[(i + 1) % p.Length];
                vs.Add(at(q, th * 0.5f)); vs.Add(at(r, th * 0.5f)); vs.Add(at(r, -th * 0.5f)); vs.Add(at(q, -th * 0.5f));
                foreach (int k in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) t.Add(b + k);
            }
            Put(root, name, vs, t, mat);
        }

        static void Put(Transform root, string name, List<Vector3> vs, List<int> t, Material mat)
        {
            GameObject g = new GameObject(name); g.transform.SetParent(root, false);
            // every face has its own corners: two-sided plates would cancel their normals out and empty nose triangles have none (both glare white)
            List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> ix = new List<int>();
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = vs[t[i]], b = vs[t[i + 1]], c = vs[t[i + 2]], k = Vector3.Cross(b - a, c - a); if (k.sqrMagnitude < 1e-10f) continue; k.Normalize();
                foreach (Vector3 q in new[] { a, b, c }) { ix.Add(v.Count); v.Add(q); n.Add(k); uv.Add(new Vector2(q.x + q.z, q.y)); }
            }
            Mesh m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(ix, 0); m.RecalculateTangents(); m.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static Vector2 P(float x, float z) { return new Vector2(x, z); }
        static Vector2[] Mirror(Vector2[] p) { Vector2[] q = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) q[i] = new Vector2(-p[i].x, p[i].y); return q; }

        public static void BuildVisual(Transform root, VehicleDef def)
        {
            Material paint = MaterialLibrary.CarPaint(def.color), glass = MaterialLibrary.DarkGlass, metal = MaterialLibrary.Metal, black = MaterialLibrary.Plastic;
            if (def.id == "helicopter")
            {
                Material red = MaterialLibrary.CarPaint(new Color(0.82f, 0.12f, 0.12f));
                Loft(root, "Body", new[] { new Vector4(3.05f, 0.05f, 0.05f, 1.15f), new Vector4(2.7f, 0.62f, 0.5f, 1.18f), new Vector4(1.9f, 1.08f, 0.86f, 1.35f), new Vector4(0.7f, 1.25f, 1.06f, 1.5f),
                    new Vector4(-0.9f, 1.2f, 1.02f, 1.55f), new Vector4(-2f, 0.75f, 0.7f, 1.75f), new Vector4(-2.8f, 0.36f, 0.38f, 1.95f), new Vector4(-6.4f, 0.17f, 0.18f, 2.2f), new Vector4(-6.6f, 0.02f, 0.02f, 2.2f) }, paint);
                Loft(root, "Canopy", new[] { new Vector4(2.78f, 0.1f, 0.1f, 1.5f), new Vector4(2.3f, 0.82f, 0.6f, 1.62f), new Vector4(1.5f, 1.14f, 0.78f, 1.75f), new Vector4(0.85f, 1.2f, 0.82f, 1.78f), new Vector4(0.8f, 0.6f, 0.4f, 1.78f) }, glass);
                for (int s = -1; s <= 1; s += 2)
                {
                    MeshFactory.Box(root, "SideGlass", new Vector3(s * 1.19f, 1.85f, -0.15f), new Vector3(0.1f, 0.62f, 1.25f), glass);
                    MeshFactory.Box(root, "Stripe", new Vector3(s * 1.24f, 1.3f, -0.1f), new Vector3(0.06f, 0.16f, 2.2f), red);
                    MeshFactory.Cylinder(root, "Skid", new Vector3(s * 1.05f, 0.1f, 0.1f), 0.07f, 4.2f, black, 8).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    for (int k = -1; k <= 1; k += 2) MeshFactory.Cylinder(root, "Strut", new Vector3(s * 0.9f, 0.4f, 0.1f + k), 0.045f, 0.75f, black, 6).transform.localRotation = Quaternion.Euler(0f, 0f, s * 24f);
                    Plate(root, "Stab", s > 0 ? new[] { P(0.1f, -5f), P(1.15f, -5.25f), P(1.15f, -5.65f), P(0.1f, -5.7f) } : Mirror(new[] { P(0.1f, -5f), P(1.15f, -5.25f), P(1.15f, -5.65f), P(0.1f, -5.7f) }), 2.15f, 0.06f, red);
                }
                Plate(root, "Fin", new[] { P(-0.5f, -6.2f), P(0f, -5.7f), P(1.35f, -6.5f), P(1.35f, -6.95f), P(-0.5f, -6.55f) }, 2.2f, 0.1f, red, true);
                MeshFactory.Box(root, "Engine", new Vector3(0f, 2.62f, -0.5f), new Vector3(0.95f, 0.42f, 1.9f), paint);
                MeshFactory.Cylinder(root, "Mast", new Vector3(0f, 2.95f, -0.1f), 0.08f, 0.5f, metal, 8);
                GameObject mr = new GameObject("MainRotor"); mr.transform.SetParent(root, false); mr.transform.localPosition = new Vector3(0f, 3.2f, -0.1f);
                MeshFactory.Cylinder(mr.transform, "Hub", Vector3.zero, 0.2f, 0.16f, metal, 10);
                for (int i = 0; i < 4; i++)
                {
                    GameObject b = new GameObject("Arm"); b.transform.SetParent(mr.transform, false); b.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                    MeshFactory.Box(b.transform, "Blade", new Vector3(0f, 0f, 2.2f), new Vector3(0.24f, 0.035f, 4.1f), black);
                    MeshFactory.Box(b.transform, "Tip", new Vector3(0f, 0f, 4.35f), new Vector3(0.24f, 0.037f, 0.2f), MaterialLibrary.CarPaint(new Color(0.95f, 0.75f, 0.1f)));
                }
                GameObject tr = new GameObject("TailRotor"); tr.transform.SetParent(root, false); tr.transform.localPosition = new Vector3(0.2f, 2.9f, -6.55f);
                for (int i = 0; i < 2; i++) MeshFactory.Box(tr.transform, "Blade", Vector3.zero, i == 0 ? new Vector3(0.04f, 1.5f, 0.13f) : new Vector3(0.04f, 0.13f, 1.5f), black);
                MeshFactory.Box(root, "Beacon", new Vector3(0f, 0.36f, -0.6f), Vector3.one * 0.12f, MaterialLibrary.Neon(new Color(1f, 0.15f, 0.1f)));
            }
            else
            {
                Material dark = MaterialLibrary.CarPaint(new Color(0.2f, 0.22f, 0.26f));
                Loft(root, "Body", new[] { new Vector4(7.2f, 0.02f, 0.02f, 1.5f), new Vector4(6.2f, 0.24f, 0.2f, 1.52f), new Vector4(4.6f, 0.52f, 0.46f, 1.58f), new Vector4(2.6f, 0.78f, 0.66f, 1.66f),
                    new Vector4(0f, 1.0f, 0.72f, 1.68f), new Vector4(-3.4f, 0.98f, 0.66f, 1.66f), new Vector4(-5.2f, 0.72f, 0.58f, 1.64f), new Vector4(-5.9f, 0.56f, 0.5f, 1.64f), new Vector4(-5.85f, 0.46f, 0.42f, 1.64f), new Vector4(-4.8f, 0.36f, 0.34f, 1.64f) }, paint);
                Loft(root, "Canopy", new[] { new Vector4(4.5f, 0.04f, 0.04f, 1.98f), new Vector4(3.8f, 0.36f, 0.34f, 2.06f), new Vector4(2.7f, 0.46f, 0.5f, 2.16f), new Vector4(1.4f, 0.36f, 0.36f, 2.2f), new Vector4(0.4f, 0.04f, 0.04f, 2.3f) }, glass);
                Vector2[] wing = { P(0.75f, 1.9f), P(4.7f, -2.1f), P(4.7f, -3.1f), P(0.75f, -3.3f) }, stab = { P(0.6f, -4.1f), P(2.5f, -5.6f), P(2.5f, -6.3f), P(0.6f, -5.9f) };
                Plate(root, "WingR", wing, 1.62f, 0.12f, paint); Plate(root, "WingL", Mirror(wing), 1.62f, 0.12f, paint);
                Plate(root, "StabR", stab, 1.6f, 0.08f, dark); Plate(root, "StabL", Mirror(stab), 1.6f, 0.08f, dark);
                for (int s = -1; s <= 1; s += 2)
                {
                    Plate(root, "Fin", new[] { P(0f, -3.4f), P(1.75f, -5.1f), P(1.75f, -5.9f), P(0f, -5.5f) }, 2f, 0.1f, paint, true, s * 0.72f, s * 0.35f);
                    MeshFactory.Box(root, "Intake", new Vector3(s * 0.98f, 1.5f, 1.35f), new Vector3(0.42f, 0.66f, 1.7f), dark);
                    MeshFactory.Box(root, "IntakeHole", new Vector3(s * 0.98f, 1.5f, 2.22f), new Vector3(0.34f, 0.56f, 0.06f), black);
                    MeshFactory.Cylinder(root, "Missile", new Vector3(s * 4.75f, 1.62f, -1.9f), 0.09f, 2.4f, MaterialLibrary.PaintWhite, 8).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    MeshFactory.Box(root, "Nav", new Vector3(s * 4.7f, 1.7f, -2.5f), Vector3.one * 0.12f, MaterialLibrary.Neon(s > 0 ? new Color(0.1f, 1f, 0.3f) : new Color(1f, 0.1f, 0.1f)));
                    MeshFactory.Cylinder(root, "Leg", new Vector3(s * 0.85f, 0.75f, -1.6f), 0.06f, 1f, metal, 6);
                    MeshFactory.Cylinder(root, "Wheel", new Vector3(s * 0.85f, 0.3f, -1.6f), 0.3f, 0.2f, black, 12).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                MeshFactory.Cylinder(root, "Leg", new Vector3(0f, 0.72f, 4f), 0.05f, 1f, metal, 6);
                MeshFactory.Cylinder(root, "Wheel", new Vector3(0f, 0.26f, 4f), 0.26f, 0.16f, black, 12).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Loft(root, "Nozzle", new[] { new Vector4(-5.3f, 0.6f, 0.54f, 1.64f), new Vector4(-6.15f, 0.48f, 0.45f, 1.64f), new Vector4(-6.1f, 0.4f, 0.38f, 1.64f), new Vector4(-5.4f, 0.36f, 0.34f, 1.64f) }, metal);
                GameObject fl = new GameObject("Flame"); fl.transform.SetParent(root, false); fl.transform.localPosition = new Vector3(0f, 1.64f, -5.9f);
                Loft(fl.transform, "Fire", new[] { new Vector4(0f, 0.36f, 0.34f, 0f), new Vector4(-1.1f, 0.26f, 0.25f, 0f), new Vector4(-2.6f, 0.02f, 0.02f, 0f) }, MaterialLibrary.Neon(new Color(1f, 0.55f, 0.15f)));
            }
            root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = new List<WheelVisual>();
        }
    }
}
