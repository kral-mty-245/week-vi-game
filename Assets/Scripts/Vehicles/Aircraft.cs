using System.Collections;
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
        float tipAt, warnAt, rbUp;

        public bool IsJet { get { return jet; } }
        public float Throttle { get { return throttle; } }
        /// <summary>Metres between the belly and whatever is below.</summary>
        public float Height { get; private set; }

        public static bool Is(string id) { return id == "helicopter" || id == "jet" || NomiAir.Liner(id); }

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
            v.air = a; if (NomiAir.Liner(v.def.id)) { a.spec = NomiAir.Find(v.def.id.Substring(5)); a.vr = a.spec.ad == "tek" ? 24f : a.spec.Small ? 32f : a.spec.kn > 0 ? 42f : 58f; a.gear = v.transform.Find("Takim"); foreach (Transform t in v.transform) if (t.name == "Pervane") a.props.Add(t); NomiAir.Fit(v); } else NomiAir.NoWalls(v.gameObject);
        }

        // ---- the aircraft of the airport: they need a runway, keep flying on their wings and stall when they are slow
        NomiAir.Plane spec; float vr = 58f, gearK; Transform gear; readonly List<Transform> props = new List<Transform>(); AudioSource hum;
        public bool Liner { get { return spec != null; } }
        public Vector3 Eye { get { return spec != null ? spec.Eye : jet ? new Vector3(0f, 2.5f, 3.2f) : new Vector3(0f, 2.05f, 2.2f); } }
        public float ViewDist { get { return spec != null ? spec.L * 0.95f + spec.S * 0.18f + 5f : jet ? 15f : 12f; } }
        public float ViewUp { get { return spec != null ? spec.H * 0.55f + 1.5f : 3.6f; } }
        public float Middle { get { return spec != null ? spec.z : 1.2f; } }
        public void QaYaw(float y) { yaw = y; }
        void Wing(float dt, float thr, float steer, float climb)
        {
            Rigidbody rb = v.rb; float max = v.def.maxSpeed / 3.6f * Mathf.Clamp(Cheats.CarSpeed, 0.5f, 2f), acc = v.def.acceleration; bool ground = Height < 0.45f || overSea && Height < 0.6f; throttle = Mathf.Clamp01(throttle + thr * dt * 0.45f); if (spin < 0.6f) throttle = Mathf.Min(throttle, 0.1f);
            float lift = Mathf.InverseLerp(vr * 0.62f, vr * 0.95f, speed), aim = throttle * max; if (ground && throttle <= 0f && thr < -0.1f && speed < 0.6f) aim = -3f; float rate = aim > speed ? acc * (0.45f + 0.55f * throttle) : ground ? thr < -0.1f ? 11f : 3f : thr < -0.1f ? 7f : 3.5f; speed = Mathf.MoveTowards(speed, aim, dt * rate);
            if (!ground) speed += Mathf.Sin(pitch * Mathf.Deg2Rad) * 5f * dt; float agile = spec.Small ? 1.7f : spec.L > 50f ? 0.85f : 1.1f;
            yaw += ground ? steer * 24f * Mathf.Clamp(speed / 5f, -1f, 1f) * Mathf.Lerp(1f, 0.25f, speed / 60f) * dt : -roll * 0.62f * agile * dt;
            float wantPitch = ground ? climb > 0f && speed > vr * 0.85f ? spec.L > 50f ? -6.5f : -10f : 0f : climb > 0f ? -15f * lift : climb < 0f ? 13f : Mathf.Lerp(9f, 0f, lift); if (!ground && Height < 14f && climb <= 0f) wantPitch = Mathf.Min(wantPitch, Mathf.Lerp(-4f, 5f, Height / 14f));
            pitch = Mathf.Lerp(pitch, wantPitch, dt * 1.3f * agile); roll = Mathf.Lerp(roll, ground ? 0f : -steer * (spec.Small ? 42f : 30f), dt * 1.2f * agile); Vector3 want = Quaternion.Euler(ground && climb <= 0f ? 0f : Mathf.Lerp(0f, pitch + 2f * lift, lift), yaw, 0f) * Vector3.forward * speed; want.y -= (1f - lift) * 13f * (ground ? 0.1f : 1f);
            if (!ground && Height < 22f && want.y < -(2.2f + Height * 0.32f) && speed > vr * 0.6f) want.y = -(2.2f + Height * 0.32f); if (ground && climb <= 0f) want.y = Mathf.Min(want.y, -0.4f); Vector3 vel = Vector3.MoveTowards(rb.linearVelocity, want, dt * 45f); if (transform.position.y > 620f && vel.y > 0f) vel.y = 0f; if (overSea && transform.position.y < Sea + 0.4f) vel.y = Mathf.Max(vel.y, (Sea - 0.1f - transform.position.y) * 5f);
            rb.linearVelocity = vel; rb.angularVelocity = Vector3.zero; rb.MoveRotation(Quaternion.Euler(pitch, yaw, roll));
        }

        static int Solid { get { return ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)); } }

        bool overSea; static float Sea { get { return NomiCity.On ? -1.6f : 0.5f; } }
        void Measure()
        {
            Height = 999f;
            foreach (RaycastHit h in Physics.RaycastAll(transform.position + Vector3.up * 0.6f, Vector3.down, 700f, Solid, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform)) Height = Mathf.Min(Height, h.distance - 0.6f);
            overSea = Height > 900f || transform.position.y < -0.4f;
            if (overSea) Height = Mathf.Max(0f, transform.position.y - Sea);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool on = v.driver != null && v.IsAlive;
            spin = Mathf.MoveTowards(spin, on ? 1f : 0f, dt * (on ? 0.8f : 0.25f));
            if (rotor != null) rotor.Rotate(0f, 1500f * spin * dt, 0f, Space.Self);
            if (tail != null) tail.Rotate(2100f * spin * dt, 0f, 0f, Space.Self);
            if (spec != null)
            {
                foreach (Transform t in props) t.Rotate(0f, 0f, 1400f * spin * dt, Space.Self); if (!spec.Fixed) NomiAir.Gear(gear, ref gearK, spec.z, on && Height > 22f && Height < 900f && rbUp > -1.5f || gearK > 0.5f && Height > 45f, dt);
                if (spin > 0.02f) { if (hum == null) hum = NomiAir.Engine(gameObject, props.Count > 0); if (!hum.isPlaying) hum.Play(); hum.volume = spin * (0.25f + 0.5f * throttle) * GameSettings.SfxVolume; hum.pitch = 0.6f + 0.15f * spin + 0.4f * throttle; } else if (hum != null && hum.isPlaying) hum.Stop();
            }
            if (flame != null)
            {
                float f = on ? 0.15f + throttle * (0.9f + 0.1f * Mathf.Sin(Time.time * 60f)) : 0f;
                flame.gameObject.SetActive(f > 0.01f);
                flame.localScale = new Vector3(1f, 1f, Mathf.Max(0.01f, f));
            }
            if (on && GameManager.I != null && tipAt == 0f)
            {
                tipAt = Time.time;
                GameManager.I.Notify(spec != null ? "[W/S] gaz ve fren  ·  hız " + (vr * 3.6f).ToString("0") + " olunca [Space] ile kalk  ·  [Shift] alçal  ·  [A/D] yat, dön" : GInput.Mobile ? (jet ? "GAZ/FREN: hız  ·  YÜKSEL: kalk, tırman  ·  ALÇAL: in" : "YÜKSEL/ALÇAL: irtifa  ·  GAZ/FREN: ileri geri")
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

            rbUp = vel.y; if (spec != null) { Wing(dt, thr, steer, climb); return; }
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
            if (NomiCity.On) { x0 = -1000f; x1 = 1000f; z0 = NomiCity.Offset.z - 2300f; z1 = NomiCity.Offset.z + 1050f; if (spec != null) { x0 -= 900f; x1 += 900f; z0 -= 500f; z1 += 900f; } }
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
            if (NomiAir.Liner(def.id)) { NomiAir.Visual(root, def.id); return; }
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

namespace ViceCity
{
    /// <summary>
    /// The airport of NOMI City: parked aircraft of 15 kinds that can be stolen and flown, tickets, check-in, security, the
    /// queue at the gate, the cabin with its passengers, and a flight that really takes off, flies over the city and lands.
    /// Places come from kuzey.json, the measures of the aircraft from ucak.json (map metres: x east, y north, z up).
    /// </summary>
    public class NomiAir : MonoBehaviour
    {
        [System.Serializable] public class Plane { public string ad = "", isim = ""; public float L = 0f, D = 0f, S = 0f, H = 0f, z = 0f, on = 0f, arka = 0f, pr = 0f; public int kn = 0; public float[] pervane = null; public int yk = 0, deniz = 0; public float[] koltuk = null; public string[] no = null; public float[] koridor = null, kapi = null, kokpit = null, wc = null; public float zf = 0f, bas = 0f, son = 0f, zk = 0f;
            public int Seats { get { return koltuk != null ? koltuk.Length / 5 : 0; } }
            public Vector3 SeatAt(int i) { return new Vector3(-koltuk[i * 5], koltuk[i * 5 + 2] + 0.02f, -koltuk[i * 5 + 1]); }
            public int Class(int i) { return (int)koltuk[i * 5 + 3]; }
            public float SeatYaw(int i) { return koltuk[i * 5 + 4] < 0f ? 180f : 0f; }
            public Vector3 Door { get { return kapi != null && kapi.Length > 1 ? new Vector3(-D * 0.5f, kapi[1], -kapi[0]) : new Vector3(-D * 0.5f, zk, kokpit != null && kokpit.Length > 2 ? -kokpit[1] : 0f); } }
            public Vector3 Eye { get { return kokpit != null && kokpit.Length > 5 ? new Vector3(-Mathf.Max(kokpit[0], kokpit[3]), kokpit[2] + (D < 2f ? 1.02f : 1.14f), -kokpit[1] + 0.02f) : new Vector3(0f, z, -on - 2f); } }
            public bool Small { get { return L < 20f; } }
            public bool Fixed { get { return ad == "tek" || deniz == 1; } }   // the wheels stay out
        }
        [System.Serializable] class Book { public Plane[] ucak = null; }
        [System.Serializable] class Mark { public float[] a = null, b = null; public float w = 1f; public string ad = "", tip = ""; [System.NonSerialized] public Vector3 A, F; }
        [System.Serializable] class Stand { public string t = "", ad = ""; public float[] a = null; public float r = 0f, d = 0f; }
        [System.Serializable] class Data { public Mark[] kasa = null, tabela = null, guvenlik = null, kapi = null; public Stand[] ucak = null; }

        public static NomiAir I; static Plane[] book; Data data; Transform parts; readonly List<Craft> fleet = new List<Craft>(); readonly System.Random r = new System.Random();
        static Vector3 V(float x, float y, float z) { return NomiCity.Offset + new Vector3(-x, z, -y); }
        static PlayerController P { get { return GameManager.I != null ? GameManager.I.Player : null; } }
        static GameManager G { get { return GameManager.I; } }
        string Pick(params string[] a) { return a[r.Next(a.Length)]; }
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y; return Vector3.Distance(a, b); }

        // ------------------------------------------------------------------ the kinds
        static Plane[] Load() { if (book == null) { TextAsset ta = Resources.Load<TextAsset>("NomiSehir/ucak"); book = ta != null ? JsonUtility.FromJson<Book>(ta.text).ucak : new Plane[0]; } return book; }
        public static Plane Find(string ad) { foreach (Plane p in Load()) if (p.ad == ad) return p; return null; }
        public static bool Liner(string id) { return id != null && id.StartsWith("ucak_"); }
        static readonly Dictionary<string, VehicleDef> defs = new Dictionary<string, VehicleDef>();
        /// <summary>The driving figures of an aircraft; they exist only where its model does, in NOMI City.</summary>
        public static VehicleDef Def(string id)
        {
            if (!Liner(id) || !NomiCity.On) return null; VehicleDef d; if (defs.TryGetValue(id, out d)) return d; Plane p = Find(id.Substring(5)); if (p == null) return null; bool prop = p.kn > 0;
            d = new VehicleDef { id = id, name = p.isim, cls = VehicleClass.Service, price = 0, maxSpeed = p.ad == "tek" ? 230f : p.Small ? 280f : prop ? 360f : 470f, acceleration = p.ad == "tek" ? 6.5f : p.Small ? 7f : prop ? 6.5f : p.L > 50f ? 6.5f : 8f, handling = 1f, mass = Mathf.Clamp(p.L * p.D * 260f, 1200f, 60000f), width = p.D, height = Mathf.Min(3f, p.D), length = p.L * 0.96f, color = Color.white, seats = 2, description = p.isim }; defs[id] = d; return d;
        }

        internal class Craft { public Plane p; public Transform root, gear, cabin; public readonly List<Transform> prop = new List<Transform>(); public string no = ""; public Vector3 home; public float yaw, spin, goneAt = -1f, gearK; public Route route; public AudioSource snd; public Collider[] col; public bool on; }

        Transform Part(string name, Transform par)
        {
            Transform src = parts.Find(name); if (src == null) return null; GameObject g = Instantiate(src.gameObject, par, false); g.name = name; g.transform.localPosition = Vector3.zero; g.SetActive(true); return g.transform;
        }
        void Dress(Transform root, Plane p, List<Transform> prop, out Transform gear, out Transform cabin)
        {
            Part("kzm_ucak_" + p.ad + "_gv", root); Part("kzm_ucak_" + p.ad + "_kn", root); gear = new GameObject("Takim").transform; gear.SetParent(root, false); Part("kzm_ucak_" + p.ad + "_tk", gear); cabin = new GameObject("Kabin").transform; cabin.SetParent(root, false);
            for (int i = 0; p.pervane != null && i + 2 < p.pervane.Length; i += 3) { Transform h = new GameObject("Pervane").transform; h.SetParent(root, false); h.localPosition = new Vector3(-p.pervane[i], p.pervane[i + 2], -p.pervane[i + 1]); if (Part("kzm_pervane_" + Blades(p), h) != null) prop.Add(h); }
        }
        static string Blades(Plane p) { return p.kn + "_" + Mathf.RoundToInt(p.pr * 100f); }
        void Cabin(Transform cabin, Plane p, bool on)
        {
            if (on && cabin.childCount == 0) { Transform t = Part("kzm_ucak_" + p.ad + "_ic", cabin); if (t != null) foreach (Renderer q in t.GetComponentsInChildren<Renderer>()) q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } if (cabin.gameObject.activeSelf != on) cabin.gameObject.SetActive(on);
        }
        Craft New(Plane p, Vector3 at, float yaw, string no)
        {
            Craft c = new Craft { p = p, no = no, home = at, yaw = yaw }; c.root = new GameObject("Ucak " + p.isim).transform; c.root.SetParent(transform, false); c.root.position = at; c.root.rotation = Quaternion.Euler(0f, yaw, 0f); Dress(c.root, p, c.prop, out c.gear, out c.cabin); Solid(c.root.gameObject, p, false); c.col = c.root.GetComponents<Collider>(); return c;
        }
        static void Solid(GameObject g, Plane p, bool wingsOnly)
        {
            float mid = -(p.on + p.arka) * 0.5f, len = p.arka - p.on; if (!wingsOnly) { CapsuleCollider b = g.AddComponent<CapsuleCollider>(); b.direction = 2; b.radius = p.D * 0.49f; b.height = len * 0.97f; b.center = new Vector3(0f, p.z, mid); }
            BoxCollider w = g.AddComponent<BoxCollider>(); w.size = new Vector3(p.S * 0.94f, 0.4f, p.L * 0.10f); w.center = new Vector3(0f, p.yk == 1 ? p.z + p.D * 0.45f : p.z - p.D * 0.2f, mid - p.L * 0.01f); BoxCollider t = g.AddComponent<BoxCollider>(); t.size = new Vector3(0.4f, p.H - p.z, p.L * 0.09f); t.center = new Vector3(0f, (p.H + p.z) * 0.5f, -p.arka + p.L * 0.07f);
        }

        public static void Attach(NomiCity city)
        {
            TextAsset ta = Resources.Load<TextAsset>("NomiSehir/kuzey"); Transform p = city.transform.Find("Parca"); if (GInput.Light || ta == null || p == null || Load().Length == 0 || city.GetComponent<NomiAir>() != null) return; NomiAir n = city.gameObject.AddComponent<NomiAir>(); I = n; n.parts = p; n.data = JsonUtility.FromJson<Data>(ta.text); n.Build();
        }
        void OnDestroy() { if (I == this) I = null; }
        void Build()
        {
            foreach (Mark[] l in new[] { data.kasa, data.tabela, data.guvenlik, data.kapi }) if (l != null) foreach (Mark m in l) { m.A = V(m.a[0], m.a[1], m.a[2]); m.F = m.b != null && m.b.Length > 1 ? new Vector3(-m.b[0], 0f, -m.b[1]) : Vector3.forward; }
            if (data.ucak != null) foreach (Stand s in data.ucak) { Plane p = Find(s.t); if (p != null) fleet.Add(New(p, V(s.a[0], s.a[1], s.a[2]), -s.r, s.ad)); }
            foreach (Flight f in flights) f.c = fleet.Find(c => c.no == f.gate); Signs(); Plane q = Find("bolge"); if (q != null) { bird = New(q, V(-700f, 1712f, 0f), -90f, "hava"); bird.on = true; bird.route = Loop(); bird.route.s = 300f; }
        }

        // ------------------------------------------------------------------ stealing one and flying it
        static NomiAir Need { get { return I; } }
        /// <summary>The look of a flown aircraft: called while its vehicle is being made.</summary>
        public static void Visual(Transform root, string id)
        {
            if (Need == null) return; Plane p = Find(id.Substring(5)); List<Transform> pr = new List<Transform>(); Transform gear, cabin; I.Dress(root, p, pr, out gear, out cabin); I.Cabin(cabin, p, true); root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = new List<WheelVisual>();
        }
        /// <summary>Puts the colliders of the vehicle where the fuselage and the wings are, and lets it pass the invisible walls of the city.</summary>
        public static void Fit(Vehicle v)
        {
            Plane p = Find(v.def.id.Substring(5)); if (p == null) return; BoxCollider b = v.GetComponent<BoxCollider>(); float mid = -(p.on + p.arka) * 0.5f; if (b != null) { b.size = new Vector3(p.D * 0.92f, p.D * 0.92f, (p.arka - p.on) * 0.95f); b.center = new Vector3(0f, p.z, mid); } PhysicsMaterial m = b != null ? b.sharedMaterial : null; Solid(v.gameObject, p, true); foreach (BoxCollider q in v.GetComponents<BoxCollider>()) q.sharedMaterial = m; foreach (SphereCollider q in v.GetComponents<SphereCollider>()) q.center = new Vector3(Mathf.Sign(q.center.x) * Mathf.Min(p.S * 0.12f, p.D * 0.7f), q.center.y, q.center.z > 0f ? -p.on - p.L * 0.14f : mid - p.L * 0.10f); NoWalls(v.gameObject);
        }
        public static void NoWalls(GameObject g)
        {
            if (!NomiCity.On || NomiCity.I == null) return; Collider[] a = g.GetComponents<Collider>(); foreach (BoxCollider w in NomiCity.I.GetComponentsInChildren<BoxCollider>()) if (w.name == "Sinir") foreach (Collider q in a) Physics.IgnoreCollision(q, w);
        }
        void Steal(Craft c)
        {
            PlayerController pl = P; Vector3 at = c.root.position; float yaw = c.root.eulerAngles.y; c.root.gameObject.SetActive(false); c.goneAt = Time.time; Vehicle v = VehicleFactory.Spawn("ucak_" + c.p.ad, at + Vector3.up * 0.05f, yaw); if (v == null) { c.root.gameObject.SetActive(true); c.goneAt = -1f; return; } pl.EnterVehicle(v); G.SetWanted(Mathf.Max(G.Wanted, c.p.Small ? 2 : c.p.L > 50f ? 4 : 3)); Subtitles.Say("Kule", Pick(c.p.isim + "! Kalkış izniniz YOK! Hemen durun!", "Kule konuşuyor: o uçağı kim çalıştırdı? Güvenlik! GÜVENLİK!", "Apronda izinsiz hareket var! Bütün birimler piste!"), new Color(1f, 0.6f, 0.3f)); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.4f);
        }
        void Doors(PlayerController pl)
        {
            if (pl.CurrentVehicle != null || pl.FunSeat != null || G.Hud == null || G.IsModalOpen || state >= 5) return; Vector3 me = pl.transform.position; foreach (Craft c in fleet)
            {
                if (c.goneAt >= 0f || c.route != null || (c.root.position - me).sqrMagnitude > 3600f) continue; Vector3 l = c.root.InverseTransformPoint(me), d = c.p.Door; float x = Mathf.Abs(l.x + c.p.D * 0.5f + 1.6f), z = Mathf.Abs(l.z - d.z); bool up = c.p.kapi != null && c.p.kapi.Length > 0 && l.y > d.y - 0.8f; if (x > (up ? 2.2f : 2.6f) || z > (up ? 1.4f : 3.2f)) continue;
                if (flight != null && flight.c == c && state == 4 && up) { G.Hud.SetPrompt("[E]  Uçağa bin  ·  koltuk " + c.p.no[seat]); if (GInput.GetKeyDown(KeyCode.E)) Board(); return; }
                G.Hud.SetPrompt("[E]  Uçağı çal  ·  " + c.p.isim); if (GInput.GetKeyDown(KeyCode.E)) Steal(c); return;
            }
        }

        // ------------------------------------------------------------------ the way of an aircraft: a line with a speed at every point
        internal class Route
        {
            public readonly List<Vector3> p = new List<Vector3>(); public readonly List<float> v = new List<float>(), at = new List<float>(); public float s, now, len, roll; public int push; int hint; public bool loop; public float turnAt = -1f, liftAt, landAt;
            readonly List<float[]> raw = new List<float[]>(); readonly List<int> tag = new List<int>();
            /// <summary>A corner of the way in map metres: height, speed from here on, radius of the bend, tag 1 = leaves the ground here, 2 = touches down.</summary>
            public Route To(float x, float y, float z, float v, float bend, int t = 0) { raw.Add(new[] { x, y, z, v, bend }); tag.Add(t); return this; }
            public Route Done()
            {
                List<float> h = new List<float>(); List<Vector2> q = new List<Vector2>(); List<float> sp = new List<float>(); float acc = 0f; List<float> mark = new List<float>(); int n = raw.Count;
                System.Action<Vector2, float, float> add = (a, z, w) => { if (q.Count > 0) { float d = Vector2.Distance(q[q.Count - 1], a); if (d < 0.05f) return; acc += d; } q.Add(a); h.Add(z); sp.Add(w); at.Add(acc); };
                for (int i = 0; i < n; i++)
                {
                    float[] b = raw[i]; Vector2 B = new Vector2(b[0], b[1]); if (tag[i] == 1) mark.Add(0f); if (i == 0 || i == n - 1 || b[4] <= 0f) { if (i > 0) Line(q, h, sp, add, B, b[2], raw[i - 1][3]); add(B, b[2], b[3]); if (tag[i] == 1) liftAt = acc; if (tag[i] == 2) landAt = acc; if (tag[i] == 3) turnAt = acc; continue; }
                    Vector2 A = new Vector2(raw[i - 1][0], raw[i - 1][1]), C = new Vector2(raw[i + 1][0], raw[i + 1][1]), u = (A - B).normalized, w = (C - B).normalized; float half = Vector2.Angle(u, w) * 0.5f * Mathf.Deg2Rad, cut = Mathf.Min(b[4] / Mathf.Tan(Mathf.Max(0.08f, half)), Mathf.Min((A - B).magnitude, (C - B).magnitude) * 0.49f); Vector2 S = B + u * cut, E = B + w * cut; Line(q, h, sp, add, S, b[2], raw[i - 1][3]);
                    int k = Mathf.Max(6, (int)(cut / 6f)); for (int j = 0; j <= k; j++) { float t = j / (float)k; add((1 - t) * (1 - t) * S + 2f * t * (1 - t) * B + t * t * E, b[2], b[3]); } if (tag[i] == 1) liftAt = acc; if (tag[i] == 2) landAt = acc;
                }
                len = acc; float[] sm = h.ToArray(); if (landAt > liftAt && landAt > 0f) for (int i = 0; i < sm.Length; i++) { float room = Mathf.Min(at[i] - liftAt, landAt - at[i]); if (room <= 0f) continue; float win = Mathf.Min(260f, room), sum = 0f, wg = 0f; for (int j = i; j >= 0 && at[i] - at[j] < win; j--) { float g = 1f - (at[i] - at[j]) / win; sum += h[j] * g; wg += g; } for (int j = i + 1; j < sm.Length && at[j] - at[i] < win; j++) { float g = 1f - (at[j] - at[i]) / win; sum += h[j] * g; wg += g; } sm[i] = sum / wg; }
                for (int i = 0; i < q.Count; i++) { p.Add(new Vector3(-q[i].x, sm[i], -q[i].y) + NomiCity.Offset); v.Add(sp[i]); } for (int i = 1; i < v.Count; i++) v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i - 1] * v[i - 1] + 2f * (v[i - 1] > 18f || v[i] > 40f ? 4.6f : 1.6f) * (at[i] - at[i - 1]))); for (int i = v.Count - 2; i >= 0; i--) v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i + 1] * v[i + 1] + 2f * (v[i] > 30f ? 3.6f : 2f) * (at[i + 1] - at[i]))); return this;
            }
            static void Line(List<Vector2> q, List<float> h, List<float> sp, System.Action<Vector2, float, float> add, Vector2 to, float z, float v) { if (q.Count == 0) return; Vector2 a = q[q.Count - 1]; float d = Vector2.Distance(a, to), z0 = h[h.Count - 1]; int k = (int)(d / 14f); for (int i = 1; i <= k; i++) add(Vector2.Lerp(a, to, i / (float)k), Mathf.Lerp(z0, z, i / (float)k), v); if (k == 0) add(to, z, v); }
            Vector3 Point(float s) { s = Mathf.Clamp(s, 0f, len - 0.01f); while (hint > 0 && at[hint] > s) hint--; while (hint < at.Count - 2 && at[hint + 1] <= s) hint++; float g = at[hint + 1] - at[hint]; return Vector3.Lerp(p[hint], p[hint + 1], g > 1e-4f ? (s - at[hint]) / g : 0f); }
            public float Alt { get { return Point(s).y - NomiCity.Offset.y; } }
            public bool Air { get { return s > liftAt && s < landAt; } }
            public bool End { get { return s >= len - 0.02f; } }
            public void Step(float dt) { Point(s); float w = v[hint]; if (w < 0.6f && s < len - 0.05f) w = 0.6f; now = Mathf.MoveTowards(now, w, dt * 6f); s = Mathf.Min(len, s + now * dt); if (loop && End) s = 0f; }
            float yawNow, pitchNow; bool set;
            public void Put(Transform t, float dt, float half)
            {
                Vector3 a = Point(s), f = Point(s + half) - Point(s - half), g = f; g.y = 0f; bool back = s < turnAt; float want = g.sqrMagnitude > 1e-4f ? Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg + (back ? 180f : 0f) : yawNow; if (!set) { yawNow = want; set = true; } float dy = Mathf.DeltaAngle(yawNow, want); yawNow += dy * Mathf.Min(1f, dt * 4f); float turn = dt > 0f ? dy * Mathf.Min(1f, dt * 4f) / dt : 0f, pitch = Air || s > liftAt - 90f && s < liftAt ? -Mathf.Atan2(f.y, Mathf.Max(0.1f, g.magnitude)) * Mathf.Rad2Deg - (now < 95f ? 4.5f : 1f) : s > landAt && s < landAt + 90f ? -4.5f * (1f - (s - landAt) / 90f) : 0f; pitchNow = Mathf.Lerp(pitchNow, pitch, Mathf.Min(1f, dt * 1.6f)); roll = Mathf.Lerp(roll, Air && Alt > 6f ? Mathf.Clamp(-turn * now * 0.0165f, -27f, 27f) : 0f, Mathf.Min(1f, dt * 1.2f));
                t.position = a; t.rotation = Quaternion.Euler(pitchNow, yawNow, roll);
            }
        }
        static void Tour(Route w, bool big)
        {
            w.To(300, 1820, 0, 84, 0, 1); if (big) w.To(-1500, 1820, 290, 112, 420).To(-1650, 760, 360, 118, 420).To(-700, 260, 350, 112, 380).To(80, -60, 330, 108, 420).To(620, -980, 330, 112, 420).To(1650, -760, 350, 118, 420).To(2050, 420, 350, 112, 420).To(2500, 1230, 290, 100, 400); else w.To(-1350, 1820, 250, 104, 380).To(-1450, 820, 330, 110, 380).To(-520, 180, 320, 106, 380).To(420, -480, 310, 108, 400).To(1500, -260, 330, 112, 420).To(2300, 900, 280, 100, 420); w.To(2420, 1820, 205, 82, 380).To(905, 1820, 0, 66, 0, 2).To(420, 1820, 0, 16, 0);
        }
        static Route Loop() { Route w = new Route { loop = true }; w.To(880, 1820, 0, 84, 0); Tour(w, false); return w.To(300, 1820, 0, 13, 24).To(300, 1712, 0, 14, 24).To(935, 1712, 0, 13, 24).To(935, 1820, 0, 9, 24).To(881, 1820, 0, 5, 0).Done(); }
        static Route Trip(Vector3 gate, bool big)
        {
            float x = -gate.x, y = -(gate.z - NomiCity.Offset.z); Route w = new Route(); w.To(x, y, 0, 3.4f, 0).To(x, 1548, 0, 3.4f, 26).To(x - 58, 1548, 0, 14, 0, 3).To(352, 1548, 0, 15, 26).To(352, 1712, 0, 17, 26).To(935, 1712, 0, 14, 24).To(935, 1820, 0, 9, 24).To(880, 1820, 0, 84, 0); Tour(w, big); return w.To(300, 1820, 0, 14, 24).To(300, 1712, 0, 14, 24).To(352, 1712, 0, 14, 20).To(352, 1548, 0, 13, 26).To(x, 1548, 0, 7, 26).To(x, y, 0, 3, 0).Done();
        }

        Craft bird;
        void Move(Craft c, float dt)
        {
            Route w = c.route; w.Step(dt); w.Put(c.root, dt, Mathf.Clamp(c.p.L * 0.28f, 4f, 22f)); Spin(c, 1f, dt); if (!c.p.Fixed) Gear(c.gear, ref c.gearK, c.p.z, w.Air && w.s > w.liftAt + 260f && w.landAt - w.s > 700f, dt);
        }
        public static void Gear(Transform g, ref float k, float z, bool up, float dt) { k = Mathf.MoveTowards(k, up ? 1f : 0f, dt * 0.35f); if (g == null) return; bool show = k < 0.98f; if (g.gameObject.activeSelf != show) g.gameObject.SetActive(show); g.localPosition = Vector3.up * (z * k); g.localScale = new Vector3(1f - 0.4f * k, Mathf.Max(0.02f, 1f - k), 1f); }
        static void Spin(Craft c, float on, float dt) { c.spin = Mathf.MoveTowards(c.spin, on, dt * 0.3f); foreach (Transform t in c.prop) t.Rotate(0f, 0f, 1300f * c.spin * dt, Space.Self); }

        // ------------------------------------------------------------------ sounds of our own: a jet, a propeller, bell, crying child, cheering
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        public static AudioClip Sound(string n)
        {
            AudioClip k; if (clips.TryGetValue(n, out k) && k != null) return k; const int sr = 22050; float sec = n == "jet" || n == "pervane" ? 3f : n == "alkis" ? 4f : n == "bebek" ? 5f : n == "kemer" ? 1.4f : 1.2f; float[] d = new float[(int)(sr * sec)]; System.Random q = new System.Random(4); float l1 = 0f, l2 = 0f, l3 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr, w = (float)q.NextDouble() * 2f - 1f, y = 0f; l1 += (w - l1) * 0.09f; l2 += (l1 - l2) * 0.05f; l3 += (w - l3) * 0.35f; float P2 = Mathf.PI * 2f;
                if (n == "jet") y = l1 * 1.1f + l2 * 2.6f + 0.045f * Mathf.Sin(P2 * 1480f * t) + 0.03f * Mathf.Sin(P2 * 2220f * t); else if (n == "pervane") { float f = 92f * t; f -= Mathf.Floor(f); y = (f * 2f - 1f) * 0.32f + 0.25f * Mathf.Sin(P2 * 46f * t) + l1 * 0.6f; }
                else if (n == "bebek") { float u = Mathf.Repeat(t, 1.25f), e = Mathf.Clamp01(u * 9f) * Mathf.Clamp01((0.95f - u) * 6f), f = 470f + 90f * Mathf.Sin(u * 3.1f) + 14f * Mathf.Sin(P2 * 7f * t); for (int h = 1; h < 6; h++) y += Mathf.Sin(P2 * f * h * t) / h; y *= 0.2f * e; }
                else if (n == "alkis") { float e = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((4f - t) * 0.8f), cl = 0f; for (int h = 0; h < 7; h++) { float u = Mathf.Repeat(t * (4.1f + h * 0.37f) + h * 0.31f, 1f); cl += Mathf.Exp(-u * 26f); } y = l3 * cl * 0.30f * e; }
                else if (n == "kemer") y = (Mathf.Sin(P2 * 880f * t) * Mathf.Exp(-t * 4f) + (t > 0.45f ? Mathf.Sin(P2 * 698f * (t - 0.45f)) * Mathf.Exp(-(t - 0.45f) * 4f) : 0f)) * 0.4f; else y = Mathf.Sin(P2 * 1760f * t) * (t < 0.12f ? 0.4f : 0f);
                d[i] = Mathf.Clamp(y, -1f, 1f);
            }
            if (n == "jet" || n == "pervane") { int m = sr / 4; for (int i = 0; i < m; i++) { float g = i / (float)m; d[i] = d[i] * g + d[d.Length - m + i] * (1f - g); } System.Array.Resize(ref d, d.Length - m); }
            k = AudioClip.Create("ucak " + n, d.Length, 1, sr, false); k.SetData(d, 0); clips[n] = k; return k;
        }
        public static AudioSource Engine(GameObject g, bool prop) { AudioSource a = g.AddComponent<AudioSource>(); a.clip = Sound(prop ? "pervane" : "jet"); a.loop = true; a.spatialBlend = 1f; a.minDistance = prop ? 9f : 22f; a.maxDistance = prop ? 320f : 750f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.dopplerLevel = 0.35f; a.playOnAwake = false; return a; }
        AudioSource two; void Play(string n, float vol) { if (two == null) { two = gameObject.AddComponent<AudioSource>(); two.spatialBlend = 0f; two.playOnAwake = false; } two.PlayOneShot(Sound(n), vol * GameSettings.SfxVolume); }
        void Hear(Craft c, float thrust, bool inside, Vector3 eye) { float d = (c.root.position - eye).magnitude; bool on = thrust > 0.01f && d < 900f; if (!on) { if (c.snd != null && c.snd.isPlaying) c.snd.Stop(); return; } if (c.snd == null) c.snd = Engine(c.root.gameObject, c.prop.Count > 0); if (!c.snd.isPlaying) c.snd.Play(); c.snd.volume = (inside ? 0.20f : 0.75f) * Mathf.Lerp(0.35f, 1f, thrust) * GameSettings.SfxVolume; c.snd.pitch = Mathf.Lerp(c.snd.pitch, (inside ? 0.62f : 0.72f) + 0.42f * thrust, 0.05f); }

        // ------------------------------------------------------------------ tickets
        public class Flight { public string no, to, gate, about; public int kind; public bool big; internal object craft; internal Craft c { get { return craft as Craft; } set { craft = value; } } public float[] price; }
        public static readonly Flight[] flights =
        {
            new Flight { no = "NHY 100", to = "NOMI Panorama Turu", gate = "3", about = "şehir, sahil ve dağlar · aynı kapıya döner", kind = 0, price = new[] { 90f, 260f, 0f } },
            new Flight { no = "SJ 214", to = "Büyük NOMI Turu", gate = "4", about = "körfezin açığına kadar uzun tur", kind = 0, big = true, price = new[] { 120f, 340f, 0f } },
            new Flight { no = "KA 777", to = "Kar Dağları Turu", gate = "5", about = "geniş gövdeyle dağların üstünden", kind = 0, big = true, price = new[] { 140f, 420f, 0f } },
            new Flight { no = "NHY 34", to = "İstanbul (Ortaköy)", gate = "2", about = "Ortaköy'e tek yön", kind = 2, big = true, price = new[] { 220f, 640f, 0f } },
            new Flight { no = "NHY 1", to = "Los Angeles", gate = "1", about = "iki katlı devle LAX'e tek yön", kind = 1, big = true, price = new[] { 300f, 900f, 2400f } },
        };
        public static readonly string[] Classes = { "Ekonomi", "Business", "VIP Suit" };
        /// <summary>0 no ticket, 1 bought, 2 checked in, 3 through security, 4 called at the gate, 5 on board and walking, 6 in the seat.</summary>
        int state; Flight flight; int cls, seat = -1, pal = -1; string palName = "", owner = ""; bool palOn;
        static readonly string[] Friends = { "Emre", "Kaan", "Mert", "Zeynep", "Defne", "Arda" };
        public static string Status { get { if (I == null || I.state == 0) return ""; Flight f = I.flight; string a = I.state == 1 ? "Check-in yap: zemin kattaki bankolar" : I.state == 2 ? "Koltuk " + I.No(I.seat) + " · üst kattaki güvenlikten geç" : I.state == 3 ? "KAPI " + f.gate + "'e git ve sıraya gir" : I.state == 4 ? "KAPI " + f.gate + " açık · körükten uçağa bin" : "Uçaktasın · koltuk " + I.No(I.seat); return "<b>" + f.no + "  " + f.to + "</b>\n" + Classes[I.cls] + (I.palOn ? " · yanında " + I.palName : "") + "\n<color=#FFC94D>" + a + "</color>"; } }
        string No(int i) { return i >= 0 && flight != null && flight.c != null && i < flight.c.p.no.Length ? flight.c.p.no[i] : "-"; }
        static int[] Kinds(int cls) { return cls == 0 ? new[] { 0, 1 } : cls == 1 ? new[] { 2 } : new[] { 3 }; }
        public static bool Buy(Flight f, int cls, bool friend)
        {
            if (I == null || G == null) return false; if (NetSession.Playing && f.kind != 0) { G.Notify("Başka şehre uçuş yalnızca tek kişilik oyunda. Online'da turlar var.", UITheme.Amber); return false; } if (I.state >= 5) { G.Notify("Zaten uçaktasın kanka.", UITheme.Amber); return false; } if (I.state > 0) { G.Notify("Önce elindeki bileti iptal et.", UITheme.Amber); return false; } if (f.c == null || f.c.goneAt >= 0f) { G.Notify("Bu uçak şu an yok (biri çaldı galiba). Biraz sonra dene.", UITheme.Amber); return false; }
            float cost = f.price[cls] * (friend ? 2f : 1f); if (!G.SpendMoney(cost)) { G.Notify("Bilet için paran yetmiyor: $" + cost.ToString("0"), UITheme.Bad); return false; } I.flight = f; I.cls = cls; I.palOn = friend; I.palName = Friends[I.r.Next(Friends.Length)]; I.state = 1; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f); Waypoint.Set(V(40f, 1350f, 0.2f)); G.Notify("Biletin hazır: " + f.no + " " + f.to + ". Havalimanında check-in yap.", UITheme.Good); return true;
        }
        public static void Cancel() { if (I == null || I.state == 0 || I.state >= 5) return; G.AddMoney(I.flight.price[I.cls] * (I.palOn ? 2f : 1f) * 0.8f); G.Notify("Bilet iptal edildi, paranın %80'i geri geldi.", UITheme.Amber); I.Clear(); }
        void Clear() { state = 0; flight = null; seat = pal = -1; line.ForEach(p => Kill(p)); line.Clear(); queued = false; }

        class Per { public Transform t; public NomiInsan h; public string pose = "otur"; public int seed; public string who; public float wait; public List<Vector3> path = new List<Vector3>(); public Vector3 seatAt; public float yaw; }
        void Kill(Per p) { if (p != null && p.t != null) Destroy(p.t.gameObject); if (p != null) { p.t = null; p.h = null; } }
        Per Body(Transform par, Vector3 at, float yaw, string pose, int seed, string who = null) { Per p = new Per { pose = pose, seed = seed, who = who }; p.t = new GameObject("yolcu").transform; p.t.SetParent(par, false); p.t.localPosition = at; p.t.localRotation = Quaternion.Euler(0f, yaw, 0f); p.h = NomiInsan.Guest(p.t, pose, seed, who); return p; }

        // ------------------------------------------------------------------ the terminal
        readonly List<Per> line = new List<Per>(); bool queued; float lineT, lastY; int inFront; bool cut; float askT;
        void Terminal(PlayerController pl, float dt)
        {
            if (pl.CurrentVehicle != null || pl.FunSeat != null || G.Hud == null || G.IsModalOpen || state >= 5) return; Vector3 me = pl.transform.position; float mx = -me.x, my = -(me.z - NomiCity.Offset.z); if (mx < -115f || mx > 195f || my < 1335f || my > 1422f) { lastY = my; if (queued) { queued = false; } return; }
            // the check-in desks
            foreach (Mark m in data.kasa)
            {
                if (m.tip != "checkin" || Mathf.Abs(m.A.y - me.y) > 1.6f || Flat(m.A, me) > 6.4f) continue; if (my > m.a[1] + 0.6f) break;
                if (state == 0) { G.Hud.SetPrompt("[E]  " + m.ad + "  ·  bilet gişesi (telefondan da alabilirsin)"); if (GInput.GetKeyDown(KeyCode.E)) Desk(); }
                else if (state == 1) { G.Hud.SetPrompt("[E]  Check-in yap  ·  " + flight.no + " " + flight.to); if (GInput.GetKeyDown(KeyCode.E)) CheckIn(); } else G.Hud.SetPrompt("Biniş kartın: " + flight.no + "  ·  koltuk " + No(seat) + "  ·  KAPI " + flight.gate); break;
            }
            // security: the line of arches on the upper floor
            if (data.guvenlik != null && data.guvenlik.Length > 0 && me.y > 4f) { Mark s = data.guvenlik[0]; float y0 = s.a[1]; if (Mathf.Abs(mx - s.a[0]) < s.w * 0.5f + 1f && lastY <= y0 && my > y0 && lastY > y0 - 3f) { if (state < 2) { pl.Teleport(V(mx, y0 - 1.6f, s.a[2] + 0.05f), pl.transform.eulerAngles.y); my = y0 - 1.6f; Subtitles.Say("Güvenlik", state == 1 ? "Önce check-in yapın, biniş kartınız yok." : Pick("Biniş kartınız lütfen. Kartsız geçemezsiniz.", "Bilet yok mu? O zaman geçiş de yok.")); Gate0(s); } else if (state == 2) Security(); } }
            // the gates
            if (state >= 3) foreach (Mark k in data.kapi) if (k.ad == flight.gate) { float d = Flat(k.A, me); if (d < 15f && me.y > 4f) Queue(k, pl, dt, d); else if (queued) queued = false; }
            lastY = my;
        }
        void Gate0(Mark s) { if (Time.time < askT) return; askT = Time.time + 14f; ReplyPrompt.Offer(this, "Pardon, dönüyorum", "Şu $200'ı unutmuşsun abi", "Koş, içeri dal!", i => { if (i == 1) { if (r.NextDouble() < 0.5 && G.SpendMoney(200f)) { Subtitles.Say("Güvenlik", "Hımm… Ben hiçbir şey görmedim. Geç."); Past(s); } else { Subtitles.Say("Güvenlik", "Bana rüşvet mi teklif ediyorsun? POLİS!"); G.SetWanted(Mathf.Max(1, G.Wanted)); } } else if (i == 2) { Past(s); Play("bip", 1f); Subtitles.Say("Güvenlik", "DUR! Kaçıyor! Kapıları kapatın!"); G.SetWanted(Mathf.Max(2, G.Wanted)); } }, 8f); }
        void Past(Mark s) { P.Teleport(V(s.a[0], s.a[1] + 2f, s.a[2] + 0.05f), P.transform.eulerAngles.y); }
        void Desk() { ReplyPrompt.Offer(this, flights[0].to + "  $" + flights[0].price[0], flights[1].to + "  $" + flights[1].price[0], "Telefondan bakarım", i => { if (i < 2 && i >= 0) Buy(flights[i], 0, false); }, 9f); Subtitles.Say("Görevli", "Hoş geldiniz! Bugün şehir turlarımızda yer var. Diğer uçuşlar telefondaki Uçak Bileti uygulamasında."); }
        void CheckIn()
        {
            Subtitles.Say("Görevli", Pick("Hoş geldiniz. Koltuk tercihiniz var mı?", "İyi günler, kimliğiniz… tamam. Nerede oturmak istersiniz?")); ReplyPrompt.Offer(this, "Pencere kenarı olsun", "Koridor tarafı", "Fark etmez", i => { seat = Choose(i); if (seat < 0) { Clear(); G.Notify("Uçak dolmuş, paran iade edildi.", UITheme.Amber); return; } state = 2; Play("bip", 0.7f); Subtitles.Say("Görevli", "Buyurun biniş kartınız: koltuk " + No(seat) + ", kapı " + flight.gate + ". Güvenlik yürüyen merdivenin üstünde. İyi uçuşlar!"); Mark s = data.guvenlik[0]; Waypoint.Set(V(s.a[0], s.a[1] - 3f, s.a[2])); }, 10f);
        }
        /// <summary>A seat of the bought class: wish 0 = at the window, 1 = at the aisle. The seat next to it is kept for the friend.</summary>
        int Choose(int wish)
        {
            Plane p = flight.c.p; int[] k = Kinds(cls); List<int> all = new List<int>(); for (int i = 0; i < p.Seats; i++) if (System.Array.IndexOf(k, p.Class(i)) >= 0) all.Add(i); if (all.Count == 0) for (int i = 0; i < p.Seats; i++) if (p.Class(i) != 4) all.Add(i); int best = -1; float q = -1e9f;
            string nk = "uck:" + flight.gate; foreach (int i in all) { if (OnlineFun.Taken(nk, p.SeatAt(i), 0.6f)) continue; float x = Mathf.Abs(p.SeatAt(i).x), v = (float)r.NextDouble() * 1.2f + (wish == 0 ? x * 2f : wish == 1 ? -Aisle(p, p.SeatAt(i)) * 2f : 0f); if (palOn && Next(p, i) < 0) v -= 50f; if (v > q) { q = v; best = i; } } pal = palOn && best >= 0 ? Next(p, best) : -1; return best;
        }
        static float Aisle(Plane p, Vector3 s) { float b = 99f; for (int i = 0; i + 3 < p.koridor.Length; i += 4) if (Mathf.Abs(p.koridor[i + 3] - s.y) < 1f) b = Mathf.Min(b, Mathf.Abs(-p.koridor[i] - s.x)); return b; }
        static int Next(Plane p, int i) { Vector3 a = p.SeatAt(i); int best = -1; float b = 1.5f; for (int j = 0; j < p.Seats; j++) if (j != i && Mathf.Abs(p.SeatAt(j).z - a.z) < 0.25f && Mathf.Abs(p.SeatAt(j).y - a.y) < 0.5f) { float d = Mathf.Abs(p.SeatAt(j).x - a.x); if (d < b) { b = d; best = j; } } return best; }
        void Security()
        {
            state = 3; Play("bip", 0.8f); Mark k = System.Array.Find(data.kapi, q => q.ad == flight.gate); if (k != null) Waypoint.Set(k.A); if (r.NextDouble() < 0.5) { Subtitles.Say("Güvenlik", "Tamamdır, geçebilirsiniz. İyi uçuşlar."); return; }
            Subtitles.Say("Güvenlik", Pick("Kemer öttü. Kollarınızı açar mısınız?", "Çantada sıvı var mı? Bir bakayım.", "Bu cebinizdeki ne? Anahtar mı?")); ReplyPrompt.Offer(this, "Tabii, buyurun bakın", "Acelem var, kaçırıcam!", "Ooo gıdıklanıyorum :)", i => Subtitles.Say("Güvenlik", i == 0 ? "Teşekkürler, sorun yok. Silahlarınız kabinde kilitli dolapta duracak." : i == 1 ? "Herkesin acelesi var. Tamam, geçin geçin." : "Hah hah! Tamam tamam, geç hadi."), 8f);
        }
        void Queue(Mark k, PlayerController pl, float dt, float d)
        {
            Vector3 f = k.F.normalized, side = new Vector3(f.z, 0f, -f.x), door = k.A - f * 1.6f; if (line.Count == 0 && state == 3 && !queued) { int n = 4 + r.Next(3); for (int i = 0; i < n; i++) { Per p = Body(transform, Vector3.zero, 0f, r.Next(3) == 0 ? "telefon" : "bekle", 40000 + r.Next(9000)); p.t.position = door - f * (i * 0.95f); p.t.rotation = Quaternion.LookRotation(f); line.Add(p); } inFront = n; lineT = 2f; }
            for (int i = line.Count - 1; i >= 0; i--) { Per p = line[i]; if (p.t == null) { line.RemoveAt(i); continue; } Vector3 to = p.wait > 0f ? k.A + f * 5f : door - f * (i * 0.95f), g = to - p.t.position; g.y = 0f; if (g.magnitude > 0.12f) { if (p.h != null) p.h.Do("git"); p.t.position += g.normalized * Mathf.Min(g.magnitude, 1.4f * dt); p.t.rotation = Quaternion.Slerp(p.t.rotation, Quaternion.LookRotation(g), dt * 8f); } else if (p.wait > 0f) { Kill(p); line.RemoveAt(i); continue; } else if (p.h != null) p.h.Do("bekle"); if (p.h != null) p.h.Live(dt, false); }
            if (state == 4) return; int left = line.FindAll(p => p.wait <= 0f).Count; if (!queued) { if (d < 9f) { G.Hud.SetPrompt("[E]  Sıraya gir  ·  KAPI " + k.ad + "  ·  önünde " + left + " kişi"); if (GInput.GetKeyDown(KeyCode.E)) { queued = true; cut = false; lineT = 1.5f; askT = Time.time + 4f; Subtitles.Say("Anons", flight.no + " sefer sayılı " + flight.to + " uçuşu için biniş başlamıştır.", new Color(0.6f, 0.9f, 1f)); Play("kemer", 0.7f); } } return; }
            lineT -= dt; if (lineT <= 0f && left > 0) { Per p = line.Find(q => q.wait <= 0f); p.wait = 1f; line.Remove(p); line.Add(p); lineT = 2.6f; Play("bip", 0.35f); left--; } G.Hud.SetPrompt(left > 0 ? "Sıradasın  ·  önünde " + left + " kişi" : "[E]  Biniş kartını okut");
            if (left > 2 && !cut && Time.time > askT) { cut = true; ReplyPrompt.Offer(this, "Sıramı beklerim", "Pardon, uçağım kalkıyor!", "Öne kaynak yap", i => { if (i == 0) return; if (i == 1 && r.NextDouble() < 0.6) { Subtitles.Say("Yolcu", "E hepimizin uçağı aynı… Hadi geç bakalım."); inFront = 0; Skip(); } else if (i == 1) Subtitles.Say("Yolcu", "Bizimki de aynı uçak kardeşim! Bekle."); else { Subtitles.Say("Yolcular", Pick("Hoop! Sıra var burada!", "Kaynak yapma birader! Ayıp ya!", "Oha, gözümüzün içine baka baka!")); shame++; if (CameraRig.Main != null) CameraRig.Main.Shake(0.04f); Skip(); } }, 7f); }
            if (left == 0 && GInput.GetKeyDown(KeyCode.E)) { state = 4; queued = false; Play("bip", 0.8f); Subtitles.Say("Görevli", "Teşekkürler " + CharacterSwitch.ActiveName + ". Körükten dümdüz, uçak sizi bekliyor."); Craft c = flight.c; Waypoint.Set(c.root.TransformPoint(c.p.Door + Vector3.left)); Cabin(c.cabin, c.p, true); }
        }
        // ---- the same flight for friends online
        float waitSaid; readonly Dictionary<Flight, float> far = new Dictionary<Flight, float>();
        static Flight Gate(string key) { foreach (Flight f in flights) if (key == "uck:" + f.gate) return f; return null; }
        public static string NetPlaneKey(Transform seat, out Transform root) { root = null; if (I == null || I.anchor == null || seat != I.anchor || I.air == null) return null; root = I.air.root; return "uck:" + I.flight.gate; }
        public static Transform NetPlane(string key) { Flight f = Gate(key); return I != null && f != null && f.c != null && f.c.goneAt < 0f ? f.c.root : null; }
        public static string NetState(string key) { Flight f = Gate(key); if (I == null || f == null || I.flight != f || I.state < 5 || f.c == null) return null; Route w = f.c.route; return (w != null ? "1|" + OnlineFun.F(w.s) + "|" + OnlineFun.F(w.now) : "0|0|0") + "|" + OnlineFun.F(I.phase); }
        public static void NetApply(string key, string[] q)
        {
            Flight f = Gate(key); if (I == null || f == null || f.c == null || f.c.goneAt >= 0f || q.Length < 6) return; bool on = I.state >= 5 && I.flight == f; float s = OnlineFun.N0(q[3]), v = OnlineFun.N0(q[4]); if (!on) I.far[f] = Time.time;
            if (q[2] != "1") { if (on && f.c.route == null) I.phase = OnlineFun.N0(q[5]); return; }
            if (f.c.route == null) { if (on) I.Go(f.c); else { f.c.route = Trip(f.c.home, f.big); if (I.bird != null) I.bird.root.gameObject.SetActive(false); } f.c.route.s = s; f.c.route.now = v; return; }
            Route w = f.c.route; float e = s + v * 0.1f - w.s; if (Mathf.Abs(e) > 80f) w.s = Mathf.Clamp(s, 0f, w.len); else w.s = Mathf.Clamp(w.s + e * 0.25f, 0f, w.len); w.now = Mathf.Lerp(w.now, v, 0.5f);
        }
        void Far(float dt, Vector3 eye)
        {
            if (far.Count == 0) return; foreach (Flight f in new List<Flight>(far.Keys))
            {
                Craft c = f.c; bool on = state >= 5 && flight == f; if (on) { far.Remove(f); continue; } if (Time.time - far[f] < 4f) { if (c.route != null) { Move(c, dt); Hear(c, c.route.Air ? 0.9f : c.route.now > 20f ? 1f : 0.3f, false, eye); } continue; }
                far.Remove(f); c.route = null; c.root.position = c.home; c.root.rotation = Quaternion.Euler(0f, c.yaw, 0f); c.gearK = 0f; Gear(c.gear, ref c.gearK, c.p.z, false, 0f); if (c.snd != null) c.snd.Stop(); if (bird != null && far.Count == 0 && state < 5) bird.root.gameObject.SetActive(true);
            }
        }
        /// <summary>Straight into the seat next to a friend, while the aircraft still stands at its gate.</summary>
        public static void JoinFriend()
        {
            string gate, name; Vector3 at; if (I == null || P == null || !OnlineFun.FriendFlight(out gate, out name, out at)) { G.Notify("Uçakta arkadaşın yok.", UITheme.Amber); return; } if (I.state >= 5) return; Flight f = Gate("uck:" + gate); if (f == null || f.c == null || f.c.goneAt >= 0f) return;
            if (f.c.route != null) { G.Notify("Uçak kalktı kanka, dönünce binersin.", UITheme.Amber); return; } if (!G.SpendMoney(f.price[0])) { G.Notify("Bilet için paran yetmiyor.", UITheme.Bad); return; }
            I.Clear(); I.flight = f; I.cls = 0; I.palOn = false; int best = -1; float bd = 1e9f; for (int i = 0; i < f.c.p.Seats; i++) { Vector3 s = f.c.p.SeatAt(i); float d = (s - at).sqrMagnitude; if (f.c.p.Class(i) == 4 || OnlineFun.Taken("uck:" + gate, s, 0.6f) || d >= bd) continue; bd = d; best = i; } if (best < 0) { I.Clear(); G.Notify("Uçak dolu.", UITheme.Amber); return; }
            P.ForceExitVehicle(); I.seat = best; I.state = 4; I.Board(); G.Notify(name + " ile aynı uçaktasın! Koltuk " + I.No(best), UITheme.Good);
        }
        void Skip() { foreach (Per p in line) if (p.wait <= 0f) p.wait = 1f; }

        // ------------------------------------------------------------------ on board
        Light[] lamps; Transform anchor; readonly Dictionary<int, Per> who = new Dictionary<int, Per>(); readonly HashSet<int> empty = new HashSet<int>(); readonly List<Vector3> steps = new List<Vector3>(); System.Action then; readonly List<Per> crew = new List<Per>(); float phase, evt; int evtNo, noise, said, shame; bool cuffed, asleep, belt, clapped, wrong; int sitIn = -1; Per copPer; Craft air { get { return flight != null ? flight.c : null; } }
        System.Action later; float laterAt; void Calls(float sec, System.Action a) { later = a; laterAt = Time.time + sec; }
        public static bool OnBoard { get { return I != null && I.state >= 5; } }
        static void Me(string t) { Subtitles.Say(CharacterSwitch.ActiveName, t, new Color(0.45f, 0.75f, 1f)); }
        float FloorAt(Vector3 l) { Plane p = air.p; float b = p.zf, q = 1e9f; for (int i = 0; i + 3 < p.koridor.Length; i += 4) { float d = Mathf.Abs(p.koridor[i + 3] - l.y); if (d < q) { q = d; b = p.koridor[i + 3]; } } return b; }
        bool wasFp = true; void Eyes(bool first) { CameraRig m = CameraRig.Main; if (m == null || m.FirstPerson == first) return; m.FirstPerson = first; if (P != null && P.Avatar != null) P.Avatar.SetFirstPerson(first); }   // the cabin is always seen through our own eyes
        void Board()
        {
            waitSaid = 0f; PlayerController pl = P; Craft c = air; Plane p = c.p; if (CameraRig.Main != null) { wasFp = CameraRig.Main.FirstPerson; Eyes(true); } Waypoint.Clear(); state = 5; noise = said = evtNo = 0; shame = 0; cuffed = asleep = clapped = belt = wrong = false; sitIn = -1; phase = 0f; evt = 22f; steps.Clear(); later = then = null; foreach (Per q in line) Kill(q); line.Clear(); foreach (Per q in who.Values) Kill(q); who.Clear(); empty.Clear(); for (int i = 0; i < p.Seats; i++) if (r.NextDouble() < (p.Class(i) == 4 ? 0.5 : 0.12)) empty.Add(i); empty.Remove(seat); if (pal >= 0) empty.Remove(pal);
            if (anchor != null) Destroy(anchor.gameObject); anchor = new GameObject("NOMI yeri").transform; anchor.SetParent(c.root, false); Vector3 d = p.Door; anchor.localPosition = new Vector3(d.x + 0.75f, d.y, d.z); anchor.localRotation = Quaternion.Euler(0f, 90f, 0f); Cabin(c.cabin, p, true); if (lamps == null) { lamps = new Light[3]; for (int i = 0; i < 3; i++) { GameObject g = new GameObject("KabinIsik"); Light q = g.AddComponent<Light>(); q.type = LightType.Point; q.range = p.D > 5f ? 9f : 7f; q.shadows = LightShadows.None; q.color = new Color(1f, 0.95f, 0.88f); q.intensity = 7f; lamps[i] = q; } } for (int i = 0; i < 3; i++) lamps[i].transform.SetParent(c.root, false); Layer(c, 2); foreach (Per q in crew) Kill(q); crew.Clear();
            crew.Add(Body(c.root, new Vector3(p.D * 0.5f - 0.85f, d.y, d.z + 0.15f), -90f, "bekle", 91, "k2")); for (int i = 0; i < 2; i++) crew.Add(Body(c.root, new Vector3(-p.koridor[0], d.y, -(p.koridor[1] + (p.son - p.bas) * (0.35f + 0.4f * i))), 180f, "bekle", 95 + i, i == 0 ? "k3" : "k6")); foreach (Per q in crew) if (q.h != null) { q.h.Tint("_Ust", new Color(0.08f, 0.16f, 0.36f)); q.h.Tint("_Alt", new Color(0.06f, 0.08f, 0.14f)); }
            pl.FunWalk = 0f; CameraRig.RideEye = 1.58f; pl.RidePrompt = ""; pl.FunSeat = anchor; pl.FunTilt = false; View(false); Subtitles.Say("Hostes", "Hoş geldiniz! Koltuğunuz " + No(seat) + ": " + Where(p, seat) + ". İyi uçuşlar dileriz."); owner = No(seat);
        }
        string Where(Plane p, int i) { Vector3 a = p.SeatAt(i), d = p.Door; string s = a.y > d.y + 1.5f ? "üst kat, " : ""; float k = (d.z - a.z) / Mathf.Max(1f, p.son - p.bas); return s + (k < 0.3f ? "ön tarafta" : k < 0.65f ? "orta bölümde" : "arka tarafta") + (a.x < 0f ? ", solda" : ", sağda"); }
        static void Layer(Craft c, int l) { c.root.gameObject.layer = l; }
        bool outside; void View(bool o) { outside = o; CameraRig.RideOut = o; Craft c = air; if (o) CameraRig.Ride(anchor, c.root, c.p.L * 0.85f + c.p.S * 0.12f, c.p.H * 0.7f); else CameraRig.Ride(anchor, anchor, 1.25f, state == 6 ? 1.35f : 1.62f); }
        /// <summary>Is the body free here? In an aisle, or in the open space at the doors.</summary>
        bool Free(Vector3 l)
        {
            Plane p = air.p; float x = -l.x, y = -l.z; for (int i = 0; i + 3 < p.koridor.Length; i += 4) if (Mathf.Abs(p.koridor[i + 3] - l.y) < 0.8f && y > p.koridor[i + 1] - 0.3f && y < p.koridor[i + 2] + 0.3f && Mathf.Abs(x - p.koridor[i]) < 0.24f) return true;
            for (int i = 0; i + 1 < p.kapi.Length; i += 2) if (Mathf.Abs(p.kapi[i + 1] - l.y) < 0.8f && Mathf.Abs(y - p.kapi[i]) < 0.62f && Mathf.Abs(x) < p.D * 0.5f - 0.6f) return true; for (int i = 0; i + 3 < p.koridor.Length; i += 4) for (int j = 0; j + 1 < p.kapi.Length; j += 2) if (Mathf.Abs(p.koridor[i + 3] - l.y) < 0.8f && Mathf.Abs(x - p.koridor[i]) < 0.24f && Mathf.Abs(y - p.kapi[j]) < 2.6f) return true; return false;
        }
        int NearSeat(Vector3 l, float max) { Plane p = air.p; int b = -1; float q = max; for (int i = 0; i < p.Seats; i++) { Vector3 s = p.SeatAt(i); if (Mathf.Abs(s.y - l.y) > 0.9f) continue; float d = Mathf.Abs(s.z - l.z) + Mathf.Abs(s.x - l.x) * 0.35f; if (d < q) { q = d; b = i; } } return b; }
        void Aboard(PlayerController pl, float dt, Vector3 eye)
        {
            Craft c = air; if (c == null || pl.FunSeat != anchor) { Drop(); return; } Plane p = c.p; if (later != null && Time.time > laterAt) { System.Action a = later; later = null; a(); if (state < 5) return; }
            if (GInput.GetKeyDown(KeyCode.V)) View(!outside); Vector3 l = anchor.localPosition;
            if (state == 5)
            {
                if (steps.Count > 0) { Vector3 g = steps[0] - l; float k = 1.5f * dt; pl.FunWalk = 1.5f; if (g.magnitude <= k) { anchor.localPosition = steps[0]; steps.RemoveAt(0); if (steps.Count == 0) { pl.FunWalk = 0f; System.Action a = then; then = null; if (a != null) a(); } } else { anchor.localPosition += g.normalized * k; g.y = 0f; if (g.sqrMagnitude > 1e-4f) anchor.localRotation = Quaternion.Slerp(anchor.localRotation, Quaternion.LookRotation(g), dt * 9f); } }
                else Walk(pl, c, dt, l);
            }
            else Seated(pl, c, dt);
            if (state < 5) return; People(c, dt); if (c.route != null) Fly(c, dt); else { phase += dt; if (NetSession.Playing) { if ((state == 6 && phase > 30f || phase > 65f) && later == null && OnlineFun.Leading("uck:" + flight.gate)) Go(c); else if (state == 6 && phase > waitSaid) { waitSaid = phase + 10f; G.Notify("Uçak " + Mathf.Max(1, Mathf.CeilToInt(30f - phase)) + " sn sonra kalkıyor. Arkadaşın telefondan yanına binebilir.", UITheme.Cyan); } } else if (state == 6 && phase > 7f && later == null) Go(c); else if (state == 5 && phase > 75f && steps.Count == 0) { phase = 40f; Subtitles.Say("Hostes", "Sizi bekliyoruz efendim, lütfen yerinize oturun. Koltuk " + No(seat) + "."); } }
        }
        void Walk(PlayerController pl, Craft c, float dt, Vector3 l)
        {
            Plane p = c.p; float ix = GInput.GetAxisRaw("Horizontal"), iy = GInput.GetAxisRaw("Vertical"); Camera cam = Camera.main; Vector3 f = cam != null ? c.root.InverseTransformDirection(cam.transform.forward) : Vector3.forward; f.y = 0f; f.Normalize(); Vector3 m = f * iy + new Vector3(f.z, 0f, -f.x) * ix; if (m.magnitude > 1f) m.Normalize(); float v = 1.5f;
            if (m.magnitude > 0.15f) { Vector3 to = l + m * v * dt; if (!Free(to)) { Vector3 a = l + new Vector3(0f, 0f, m.z) * v * dt, b = l + new Vector3(m.x, 0f, 0f) * v * dt; to = Free(a) ? a : Free(b) ? b : Mid(l, dt); } anchor.localPosition = to; anchor.localRotation = Quaternion.Slerp(anchor.localRotation, Quaternion.LookRotation(m), dt * 8f); pl.FunWalk = v * m.magnitude; } else pl.FunWalk = 0f;
            l = anchor.localPosition; float fl = p.zf; string s = "Koltuğun: " + No(seat); Vector3 mine = p.SeatAt(seat); bool deck = Mathf.Abs(mine.y - l.y) > 1.2f, front = Mathf.Abs(l.z - p.Door.z) < 2.2f; int n = NearSeat(l, 1.15f);
            if (c.route != null && c.route.End) { s = "[E]  Uçaktan in"; if (front && GInput.GetKeyDown(KeyCode.E)) { Off(); return; } if (!front) s = "Ön kapıya yürü ve in"; }
            else if (deck && front) { s = "[E]  Merdivenle " + (mine.y > l.y ? "üst" : "alt") + " kata geç"; if (GInput.GetKeyDown(KeyCode.E)) { float best = 1e9f; Vector3 q = l; for (int i = 0; i + 3 < p.koridor.Length; i += 4) if (Mathf.Abs(p.koridor[i + 3] - mine.y) < 1f) { float d = Mathf.Abs(-p.koridor[i + 1] - l.z); if (d < best) { best = d; q = new Vector3(-p.koridor[i], p.koridor[i + 3], -p.koridor[i + 1] - 0.4f); } } anchor.localPosition = q; } }
            else if (Mathf.Abs(l.z - mine.z) < 1.2f && !deck) { bool taken = !cuffed && wrong; s = taken ? "[E]  Koltuğunda oturanla konuş" : "[E]  Koltuğuna otur  ·  " + No(seat); if (GInput.GetKeyDown(KeyCode.E)) { if (taken) Quarrel(); else Sit(seat); } if (!wrong && !tested) { tested = true; if (r.NextDouble() < 0.6 && pal != seat) Squat(); } }
            else if (n >= 0 && empty.Contains(n)) { s = "[E]  Boş koltuğa otur (" + p.no[n] + ")  ·  seninki " + No(seat); if (GInput.GetKeyDown(KeyCode.E)) Sit(n); }
            pl.RidePrompt = s;
        }
        Vector3 Mid(Vector3 l, float dt) { Plane p = air.p; float b = 9f, x = l.x; for (int i = 0; i + 3 < p.koridor.Length; i += 4) if (Mathf.Abs(p.koridor[i + 3] - l.y) < 0.8f) { float d = Mathf.Abs(-p.koridor[i] - l.x); if (d < b) { b = d; x = -p.koridor[i]; } } Vector3 q = l; q.x = Mathf.MoveTowards(l.x, x, dt * 0.8f); return b < 9f ? q : l; }
        bool tested;
        // ---- somebody sits in our place
        void Squat() { wrong = true; Per o; if (who.TryGetValue(seat, out o)) Kill(o); who[seat] = new Per { seed = 5100 + r.Next(900), pose = r.Next(2) == 0 ? "telefon2" : "otur" }; Subtitles.Say("", "Koltuğunda başka biri oturuyor…"); }
        void Quarrel()
        {
            Me("Pardon, burası benim yerim. " + No(seat) + "."); Calls(2.2f, () => { Subtitles.Say("Yolcu", Pick("Yok canım, burası benim. Ben önce geldim.", "Ne fark eder ya, başka yer mi yok?", "Biletimde pencere yazıyordu, ben de oturdum işte."));
                ReplyPrompt.Offer(air.root, "Biniş kartını göster", "Kalk lan yerimden!", "Hostesi çağır", i =>
                {
                    if (state != 5) return; if (i == 1) { shame++; Shake(0.06f); Me("Kalk lan yerimden, bak kart burada!"); Calls(2.2f, () => { if (r.NextDouble() < 0.5) { Subtitles.Say("Yolcu", "Tamam ya, bağırma! Kalkıyorum. Manyak mıdır nedir…"); Clear(true); } else { Subtitles.Say("Yolcu", "Sen kime bağırıyorsun be!"); Calls(2f, () => ReplyPrompt.Offer(air.root, "Sakin ol, karta bakalım", "Yakasından tut!", "Hostes hanım!", k => { if (state != 5) return; if (k == 1) { shame += 2; Shake(0.12f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Hit, 0.7f); Subtitles.Say("Yolcu", "Tamam tamam! Bırak, geçiyorum!"); Clear(true); Calls(3f, () => Warn("Hostes", "Kavga yok! Bir daha olursa uçak polisini çağırırım.")); } else Stewardess(); }, 8f)); } }); }
                    else if (i == 0) { Me("Bak, " + No(seat) + ", üstünde ismim yazıyor."); Calls(2.2f, () => { if (r.NextDouble() < 0.55) { Subtitles.Say("Yolcu", Pick("Aa… benimki " + Other() + " imiş. Kusura bakma kardeşim.", "Haklısın, gözlüğümü takmamışım. Pardon.")); Clear(true); } else Stewardess(); }); } else Stewardess();
                }, 9f); });
        }
        string Other() { Plane p = air.p; return p.no[r.Next(p.no.Length)]; }
        void Stewardess() { Subtitles.Say("Hostes", "Buyurun, bir sorun mu var? Kartlara bakayım…"); Calls(2.8f, () => { Subtitles.Say("Hostes", CharacterSwitch.ActiveName + " haklı, " + No(seat) + " onun yeri. Beyefendi, sizinki " + Other() + ", lütfen."); Calls(2.8f, () => { Subtitles.Say("Yolcu", Pick("İyi be, kalktık. Ne kıymetli koltukmuş.", "Pardon ya, karıştırmışım.")); Clear(true); }); }); }
        /// <summary>The other one gets up and walks to the back.</summary>
        void Clear(bool go) { Per o; if (who.TryGetValue(seat, out o)) { who.Remove(seat); if (o.t != null) { Plane p = air.p; Vector3 a = o.t.localPosition; float x = a.x; float b = 9f; for (int i = 0; i + 3 < p.koridor.Length; i += 4) if (Mathf.Abs(p.koridor[i + 3] - a.y) < 1f) { float d = Mathf.Abs(-p.koridor[i] - a.x); if (d < b) { b = d; x = -p.koridor[i]; } } o.path.Add(new Vector3(x, a.y, a.z + 0.4f)); o.path.Add(new Vector3(x, a.y, -p.son + 1.5f)); if (o.h != null) o.h.Do("git"); walkers.Add(o); } } wrong = false; }
        readonly List<Per> walkers = new List<Per>();
        void Shake(float k) { if (CameraRig.Main != null) CameraRig.Main.Shake(k); }

        void Sit(int i)
        {
            Plane p = air.p; Per o; if (who.TryGetValue(i, out o)) { Kill(o); who.Remove(i); } sitIn = i; Vector3 s = p.SeatAt(i), l = anchor.localPosition; steps.Clear(); steps.Add(new Vector3(l.x, l.y, s.z + 0.25f)); steps.Add(new Vector3(s.x, s.y, s.z + 0.2f)); then = () => { state = 6; anchor.localPosition = s + Vector3.up * 0.04f; anchor.localRotation = Quaternion.Euler(0f, p.SeatYaw(i), 0f); P.FunWalk = -1f; CameraRig.RideEye = 1.07f; View(outside); belt = true; Play("bip", 0.4f); if (i != seat) Calls(4f + (float)r.NextDouble() * 4f, () => Owner(i)); else if (palOn) Calls(1.5f, () => Subtitles.Say(palName, Pick("Kanka ilk kez uçağa biniyorum, heyecanlıyım!", "Oğlum koltuklar süper ya. Camdan şehri görücez!", "Kemerini tak da başım belaya girmesin."))); };
        }
        // ---- we sit in someone else's place: two ways it can end
        void Owner(int i)
        {
            if (state != 6 || sitIn != i || cuffed) return; Subtitles.Say("Yolcu", "Afedersiniz, " + air.p.no[i] + " benim yerim."); ReplyPrompt.Offer(air.root, "Pardon, hemen kalkıyorum", "Değişsek olur mu?", "Boş buldum oturdum", k =>
            {
                if (state != 6) return; if (k == 0) { Subtitles.Say("Yolcu", "Rica ederim, olur öyle."); Up(); return; } if (r.NextDouble() < (k == 1 ? 0.6 : 0.35)) { Subtitles.Say("Yolcu", Pick("Tamam, ben seninkine geçerim. Zaten koridor severim.", "Neyse, uçak boş zaten. Rahatına bak.")); int t = seat; seat = i; empty.Remove(i); empty.Add(t); return; }
                Subtitles.Say("Yolcu", "Olmaz öyle şey! Hostes hanım, bakar mısınız?"); shame++; Calls(3f, () => { Warn("Hostes", "Efendim sizin yeriniz " + No(seat) + ". Lütfen yerinize geçin."); Calls(2.6f, Up); });
            }, 9f);
        }
        void Up() { if (state != 6 || cuffed) return; if (belt && air.route != null && !air.route.Air) { G.Notify("Uçak hareket ederken kemerler bağlı kalmalı.", UITheme.Amber); return; } state = 5; Plane p = air.p; Vector3 a = anchor.localPosition; Vector3 m = Mid(new Vector3(a.x, FloorAt(a), a.z), 99f); m.z = a.z + 0.2f; P.FunWalk = 0f; CameraRig.RideEye = 1.58f; sitIn = -1; View(outside); steps.Clear(); steps.Add(m); then = null; }

        // ---- the flight
        void Go(Craft c)
        {
            phase = 0f; c.route = Trip(c.home, flight.big); if (bird != null) bird.root.gameObject.SetActive(false); Play("kemer", 0.8f); evt = 14f; tested = false; Subtitles.Say("Kaptan", "Sayın yolcularımız, " + flight.no + " sefer sayılı " + flight.to + " uçuşumuza hoş geldiniz. Kapılar kapandı, kemerlerinizi bağlayın.", new Color(0.6f, 0.9f, 1f)); said = 0; Bridge(c, false);
        }
        void Bridge(Craft c, bool on) { }
        float fast = 1f;
        void Fly(Craft c, float dt)
        {
            Route w = c.route; fast = Mathf.MoveTowards(fast, asleep && !NetSession.Playing ? 7f : 1f, dt * 4f); int n = Mathf.CeilToInt(fast); for (int i = 0; i < n; i++) Move(c, dt * fast / n); if (w.Air && w.Alt > 120f && !cuffed) { float b = Mathf.PerlinNoise(Time.time * 0.7f, 3f); if (b > 0.72f) Shake((b - 0.72f) * 0.10f); }
            if (w.s > w.liftAt - 620f && w.s < w.liftAt && w.now > 25f) Shake(0.018f); if (said == 0 && w.s > w.liftAt - 900f) { said = 1; Subtitles.Say("Kaptan", "Kabin ekibi, kalkışa hazır olun.", new Color(0.6f, 0.9f, 1f)); Play("kemer", 0.7f); } else if (said == 1 && w.s > w.liftAt + 1500f) { said = 2; belt = false; Play("kemer", 0.7f); Subtitles.Say("Kaptan", flight.kind == 0 ? "Kemer ikaz ışıkları söndü. Sağınızda NOMI City'nin merkezi, solunuzda dağlar. İyi seyirler!" : "Kemer ikaz ışıkları söndü. " + flight.to + " yolundayız, ikramımız birazdan geliyor.", new Color(0.6f, 0.9f, 1f)); }
            else if (said == 2 && flight.kind != 0 && w.landAt - w.s < 3800f && later == null) { said = 9; StartCoroutine(Away(flight.kind)); return; } else if (said == 2 && w.landAt - w.s < 2300f) { said = 3; belt = true; asleep = false; Play("kemer", 0.8f); Subtitles.Say("Hostes", "İnişe geçiyoruz. Koltuklar dik, masalar kapalı, kemerler bağlı lütfen."); if (state == 5) G.Notify("İniş başladı: koltuğuna otur.", UITheme.Amber); }
            else if (said == 3 && w.s > w.landAt) { said = 4; Shake(0.16f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Land, 0.8f); Calls(3f, () => { Play("alkis", 0.6f); Subtitles.Say("Yolcular", Pick("Bravo kaptan! Eline sağlık!", "Alkış! Pamuk gibi indik.", "Oh be, çok şükür!")); }); } else if (said == 4 && w.End) { said = 5; belt = false; asleep = false; Play("kemer", 0.8f); if (cuffed) { Jail(); return; } Subtitles.Say("Hostes", "NOMI City'ye hoş geldiniz. Ön kapıdan inebilirsiniz, iyi günler!"); }
        }
        IEnumerator Away(int kind)
        {
            Subtitles.Say("Kaptan", (kind == 1 ? "Los Angeles" : "İstanbul") + " üzerindeyiz, alçalıyoruz. Bizi seçtiğiniz için teşekkürler!", new Color(0.6f, 0.9f, 1f)); yield return new WaitForSeconds(4f); if (state < 5) yield break; if (cuffed) { Jail(); yield break; } string name = flight.to; Drop(); Travel(kind == 1 ? 0 : 2, name);
        }
        /// <summary>On to another city: the game is saved there and goes on from its airport. 0 Los Angeles, 2 Ortaköy, 3 NOMI City.</summary>
        public static void Travel(int map, string name) { if (ViceCityBootstrap.I == null) return; ViceCityBootstrap.I.TravelTo(map, map == 3 ? V(40f, 1349f, 0.35f) : map == 0 ? CityGenerator.LaxDoor : OrtakoyMap.Offset, map == 3 ? 0f : 180f); }

        void Seated(PlayerController pl, Craft c, float dt)
        {
            Route w = c.route; if (cuffed) { pl.RidePrompt = "Kelepçelisin  ·  inince polise teslim edileceksin"; return; } if (asleep) { pl.RidePrompt = "[E]  Uyan"; if (GInput.GetKeyDown(KeyCode.E)) asleep = false; return; }
            bool can = w == null || w.Air && !belt || w.End; pl.RidePrompt = (can ? "[E]  Kalk" : "Kemerler bağlı") + "   ·   [F]  Ne yapsam?   ·   [V]  dışarıdan bak"; if (GInput.GetKeyDown(KeyCode.E)) { if (can) { Up(); return; } G.Notify("Kemer ikaz ışığı yanıyor, oturman lazım.", UITheme.Amber); }
            if (GInput.GetKeyDown(KeyCode.F)) { ReplyPrompt.Offer(c.root, "Gürültü yap", w != null ? "Uyu (hızlı geç)" : "Camdan bak", palOn ? palName + " ile konuş" : "Yandakiyle konuş", i => { if (state != 6 || cuffed) return; if (i == 0) Noise(); else if (i == 1) { if (w != null) { asleep = true; Me("Biraz kestireyim…"); } } else Talk(); }, 8f); return; }
            if (w == null || !(w.Air && said == 2 || !w.Air)) return; evt -= dt; if (evt > 0f || later != null) return; evt = 15f + (float)r.NextDouble() * 9f; Event(w);
        }
        void Talk() { string n = palOn ? palName : "Yandaki yolcu"; Subtitles.Say(n, palOn ? Pick("Kanka lunapark aşağıda, gördün mü trenin raylarını?", "İnince dolmuşla sahile iner miyiz?", "Şu kanat var ya, sallanıyor. Normal mi bu?", "Bir gün bu uçaklardan birini ben süreceğim.") : Pick("İş için mi gezmek için mi?", "Benim uçak korkum var da… elinizi tutabilir miyim? Şaka şaka.", "Torunuma gidiyorum, bu kadar oyuncak aldım.", "Bu şirketin çayı güzel oluyor.")); G.AddXp(3); }
        void Event(Route w)
        {
            int k = evtNo++ % 6; if (!w.Air) { Subtitles.Say("Hostes", Pick("Telefonlarınızı uçak moduna alır mısınız?", "Can yelekleri koltuğunuzun altında, acil çıkışlar önde ve arkada.", "Masanızı kapatır mısınız efendim? Teşekkürler.")); return; }
            if (k == 0) { Subtitles.Say("Hostes", "İkramımız var: çay, ayran, meyve suyu. Ne alırsınız?"); ReplyPrompt.Offer(air.root, "Çay lütfen", "Ayran ve sandviç", "Sağ olun, almayayım", i => { if (state != 6 || i == 2) return; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.5f); G.HealPlayer(i == 1 ? 25 : 10); Subtitles.Say("Hostes", "Afiyet olsun!"); }, 9f); }
            else if (k == 1) { Play("bebek", 0.35f); Subtitles.Say("", "Arka sırada bir bebek ağlamaya başladı."); ReplyPrompt.Offer(air.root, "Ce-e! yap, güldür", "Sustursana şunu!", "Kulaklık tak", i => { if (state != 6) return; if (i == 0) { Subtitles.Say("Anne", "Aa güldü! Çok teşekkür ederiz abisi."); G.AddXp(15); } else if (i == 1) { shame++; Subtitles.Say("Anne", "Bebek bu, düğmesi mi var kapatalım?"); Calls(3f, () => Subtitles.Say("Yolcular", "Cık cık cık… Sen hiç bebek olmadın mı?")); } }, 9f); }
            else if (k == 2) { Shake(0.2f); Play("kemer", 0.8f); Subtitles.Say("Kaptan", "Türbülans bölgesindeyiz, lütfen yerlerinizde kalın.", new Color(0.6f, 0.9f, 1f)); for (int i = 1; i < 6; i++) StartCoroutine(Later(i * 0.7f, () => Shake(0.12f))); }
            else if (k == 3) { Subtitles.Say("Yolcu", "Önünüzdeki koltuğu tekmelemeyin lütfen!"); ReplyPrompt.Offer(air.root, "Pardon, fark etmedim", "Tekmelemedim ki!", "Koltuğunu yatırma o zaman", i => { if (state != 6) return; if (i == 0) Subtitles.Say("Yolcu", "Önemli değil."); else { shame++; Subtitles.Say("Yolcu", i == 1 ? "Hayalet mi tekmeliyor o zaman?" : "Koltuk yatsın diye yapmışlar kardeşim!"); if (shame > 3) Calls(3f, () => Warn("Hostes", "Beyler, lütfen. Bütün uçak sizi dinliyor.")); } }, 9f); }
            else if (k == 4) Subtitles.Say("Yolcu", Pick("Şu manzaraya bak! Lunapark oyuncak gibi duruyor.", "Aa bizim mahalle! Şu gri çatı bizim ev!", "Kaptan biraz yavaş gitse de fotoğraf çeksem.")); else Talk();
        }
        IEnumerator Later(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }
        void Noise() { noise++; Me(Pick("LA LA LAAA! NOMI UÇUYOR BEEE!", "Kaptaaan! Bir takla atsana!", "Hey hey hey! Eller havaya!")); Play("alkis", 0.25f); Shake(0.05f); Calls(2.6f, () => { if (noise + shame / 2 >= 4) { Police(); return; } if (noise == 1) Warn("Hostes", "Efendim, biraz sessiz olur musunuz? Yolcular uyuyor."); else if (noise == 2) Warn("Hostes", "Bu ikinci uyarı. Devam ederseniz uçak polisini çağıracağım."); else Warn("Yolcular", "YETER AMA! Hostes hanım, polis çağırın şuna!"); }); }
        void Warn(string who, string t) { Subtitles.Say(who, t, new Color(1f, 0.7f, 0.35f)); }
        void Police()
        {
            if (cuffed) return; Plane p = air.p; Vector3 a = Mid(new Vector3(anchor.localPosition.x, FloorAt(anchor.localPosition), anchor.localPosition.z), 99f); copPer = Body(air.root, new Vector3(a.x, a.y, Mathf.Min(a.z + 9f, -p.koridor[1])), 180f, "git", 4242, "e2"); if (copPer.h != null) { copPer.h.Tint("_Ust", new Color(0.05f, 0.09f, 0.20f)); copPer.h.Tint("_Alt", new Color(0.04f, 0.05f, 0.09f)); } copPer.path.Add(new Vector3(a.x, a.y, a.z + 0.55f)); copPer.wait = -1f; walkers.Add(copPer); Warn("Uçak polisi", "Uçak polisi! Ellerinizi göreyim!");
            Calls(5.5f, () => { cuffed = true; Shake(0.1f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pump, 0.8f); Warn("Uçak polisi", Pick("Kelepçelendin. İnince karakola gidiyoruz.", "Tamam şampiyon, konser bitti. Kelepçeyi takıyorum.")); asleep = true; if (air.route == null) Calls(3f, Jail); });
        }
        void Jail() { Vector3 at = flight != null ? DoorOut() : NomiCity.Spawn; Craft c = air; Drop(); if (P != null) P.Teleport(at, 0f); G.SetWanted(2); Justice.I.BeginArrest(true); }
        Vector3 DoorOut() { Craft c = air; return c.root.TransformPoint(c.p.Door + new Vector3(-3.4f, 0.15f, 0.2f)); }
        void Off() { Vector3 at = DoorOut(); Craft c = air; bool home = Vector3.Distance(c.root.position, c.home) < 3f; string pn = palName; bool po = palOn; Drop(); P.Teleport(at, c.root.eulerAngles.y + 90f); G.LastSafePosition = at; G.AddXp(40); G.Notify("Uçuş tamamlandı  ·  +40 XP", UITheme.Good); if (po) Subtitles.Say(pn, "Kanka süperdi! Bir daha gidelim."); if (home) { c.root.position = c.home; c.root.rotation = Quaternion.Euler(0f, c.yaw, 0f); } }
        /// <summary>Everything about the flight ends: the seat, the people, the aircraft goes back to its gate.</summary>
        void Drop()
        {
            Eyes(wasFp); Craft c = air; ReplyPrompt.Close(c != null ? c.root : null); later = then = null; steps.Clear(); foreach (Per q in who.Values) Kill(q); who.Clear(); foreach (Per q in crew) Kill(q); crew.Clear(); foreach (Per q in walkers) Kill(q); walkers.Clear(); fast = 1f; asleep = false; PlayerController pl = P; if (pl != null && pl.FunSeat == anchor) { pl.FunTilt = false; pl.FunWalk = -1f; pl.EndRide(pl.transform.position, pl.transform.eulerAngles.y); } CameraRig.RideOut = false; CameraRig.RideEye = 1.27f; CameraRig.Ride(null, null, 0f, 0f); if (anchor != null) Destroy(anchor.gameObject); anchor = null; if (lamps != null) foreach (Light q in lamps) if (q != null) Destroy(q.gameObject); lamps = null;
            if (c != null) { c.route = null; c.root.position = c.home; c.root.rotation = Quaternion.Euler(0f, c.yaw, 0f); c.gearK = 0f; Gear(c.gear, ref c.gearK, c.p.z, false, 0f); Cabin(c.cabin, c.p, false); Layer(c, 0); if (c.snd != null) c.snd.Stop(); } if (bird != null) bird.root.gameObject.SetActive(true); tested = false; Clear();
        }
        int made;
        void People(Craft c, float dt)
        {
            Plane p = c.p; Vector3 l = anchor.localPosition; made = 0; bool show = !outside; for (int i = 0; i < 3; i++) { lamps[i].enabled = show; float b = 9f, x = 0f; for (int j = 0; j + 3 < p.koridor.Length; j += 4) if (Mathf.Abs(p.koridor[j + 3] - l.y) < 0.9f && Mathf.Abs(-p.koridor[j] - l.x) < b) { b = Mathf.Abs(-p.koridor[j] - l.x); x = -p.koridor[j]; } lamps[i].transform.localPosition = new Vector3(x, FloorAt(l) + 1.75f, l.z + (i - 1) * 4.6f + 1.5f); } bool net = NetSession.Playing; string nk = net ? "uck:" + flight.gate : ""; for (int i = 0; i < p.Seats; i++)
            {
                if (net && OnlineFun.Taken(nk, p.SeatAt(i), 0.6f)) { Per f; if (who.TryGetValue(i, out f)) { Kill(f); who.Remove(i); } continue; }
                if (i == sitIn || i == seat && !wrong || empty.Contains(i)) continue; Vector3 s = p.SeatAt(i); float d = Mathf.Abs(s.z - l.z) + Mathf.Abs(s.y - l.y) * 4f; Per o; who.TryGetValue(i, out o); bool on = show && d < (p.D > 5f ? 6.5f : 9f); if (!on && d > 11f && o != null && o.t != null && i != seat) { Kill(o); continue; } if (!on) { if (o != null && o.t != null && o.t.gameObject.activeSelf != show) o.t.gameObject.SetActive(show); continue; }
                if (o == null) { o = new Per { seed = 5000 + i * 17 + p.Seats, pose = i % 7 == 3 ? "telefon2" : i % 9 == 4 ? "konus" : "otur" }; if (o.pose == "konus") o.pose = "otur"; who[i] = o; } if (o.t == null) { if (made >= 2) continue; made++; Per q = Body(c.root, s, p.SeatYaw(i), o.pose, o.seed); o.t = q.t; o.h = q.h; } if (!o.t.gameObject.activeSelf) o.t.gameObject.SetActive(true); if (o.h != null) o.h.Live(dt, false);
            }
            for (int i = walkers.Count - 1; i >= 0; i--) { Per o = walkers[i]; if (o.t == null) { walkers.RemoveAt(i); continue; } if (o.path.Count > 0) { Vector3 g = o.path[0] - o.t.localPosition; float k = 1.35f * dt; if (g.magnitude <= k) { o.t.localPosition = o.path[0]; o.path.RemoveAt(0); if (o.path.Count == 0) { if (o.wait < 0f) { if (o.h != null) o.h.Do("bekle"); } else { Kill(o); walkers.RemoveAt(i); continue; } } } else { o.t.localPosition += g.normalized * k; g.y = 0f; if (g.sqrMagnitude > 1e-4f) o.t.localRotation = Quaternion.Slerp(o.t.localRotation, Quaternion.LookRotation(g), dt * 8f); } } if (o.h != null) o.h.Live(dt, true); }
            foreach (Per o in crew) if (o.h != null) { o.h.Live(dt, false); }
            // the crew walks up and down the aisle in the air
            for (int i = 1; i < crew.Count; i++) { Per o = crew[i]; if (o.t == null) continue; bool go = c.route != null && c.route.Air && !belt; float z0 = -(p.koridor[1] + 0.8f), z1 = -(p.son - 1.2f), z = Mathf.Lerp(z0, z1, Mathf.PingPong(Time.time * 0.02f + i * 0.45f, 1f)); Vector3 a = o.t.localPosition; if (Mathf.Abs(a.z - l.z) < 1.1f && state == 5) go = false; if (go && Mathf.Abs(z - a.z) > 0.03f) { if (o.h != null) o.h.Do("git"); o.t.localRotation = Quaternion.Slerp(o.t.localRotation, Quaternion.Euler(0f, z > a.z ? 0f : 180f, 0f), dt * 5f); a.z = Mathf.MoveTowards(a.z, z, dt * 1.1f); o.t.localPosition = a; } else if (o.h != null) o.h.Do("bekle"); }
        }

        // ------------------------------------------------------------------ boards
        static TextMesh Text(Transform par, string text, Vector3 p, Quaternion q, float w, float h, Color col, TextAnchor a = TextAnchor.MiddleCenter)
        {
            GameObject g = new GameObject("Yazi"); g.transform.SetParent(par, false); g.transform.position = p; g.transform.rotation = q; TextMesh tm = g.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = a; tm.alignment = TextAlignment.Center; tm.color = col; tm.text = text; g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(tm.font); g.AddComponent<WorldTextFit>().Target = new Vector2(w, h); return tm;
        }
        void Signs()
        {
            if (data.tabela == null) return; Color amber = new Color(1f, 0.72f, 0.18f); foreach (Mark m in data.tabela)
            {
                Quaternion q = Quaternion.LookRotation(-m.F.normalized); Vector3 up = Vector3.up, o = m.A + m.F.normalized * 0.03f; if (m.tip == "kapi") { Flight f = System.Array.Find(flights, k => k.gate == m.ad); if (f != null) { Text(transform, f.no, o + up * 0.12f, q, m.w * 0.9f, 0.20f, Color.white); Text(transform, f.to, o - up * 0.16f, q, m.w * 0.92f, 0.15f, amber); } continue; }
                Text(transform, "GİDEN UÇUŞLAR", o + up * 0.52f, q, m.w * 0.5f, 0.22f, Color.white); for (int i = 0; i < flights.Length; i++) { Flight f = flights[i]; Text(transform, (10 + i) + ":" + (15 + i * 7).ToString("00") + "   " + f.no + "   " + f.to.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + "   KAPI " + f.gate + "   " + (i < 3 ? "BİNİŞ" : "ZAMANINDA"), o + up * (0.26f - i * 0.185f), q, m.w * 0.94f, 0.13f, amber); }
            }
        }

        // ------------------------------------------------------------------ every frame
        // the floodlight masts of the apron burn at night
        static readonly float[] masts = { -440f, 1535f, -230f, 1424f, -100f, 1424f, -8f, 1424f, 96f, 1424f, 180f, 1424f, 360f, 1424f, 462f, 1535f }; Light[] flood;
        void Masts(Vector3 eye)
        {
            float k = G.DayNight != null ? Mathf.InverseLerp(0.25f, 0.6f, G.DayNight.NightAmount) : 0f; bool near = k > 0f && Flat(V(20f, 1500f, 0f), eye) < 900f; if (flood == null) { if (!near) return; flood = new Light[8]; for (int i = 0; i < 8; i++) { GameObject g = new GameObject("Projektor"); g.transform.SetParent(transform, false); g.transform.position = V(masts[i * 2], masts[i * 2 + 1] + 1f, 24.4f); g.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.5f, i == 0 || i == 7 ? -0.3f : -1f)); Light q = g.AddComponent<Light>(); q.type = LightType.Spot; q.spotAngle = 128f; q.innerSpotAngle = 70f; q.range = 110f; q.shadows = LightShadows.None; q.color = new Color(1f, 0.94f, 0.84f); flood[i] = q; } }
            foreach (Light q in flood) { q.enabled = near; q.intensity = 1300f * k; }
        }
        void Update()
        {
            if (!NomiCity.On || G == null || data == null) return; PlayerController pl = P; float dt = Time.deltaTime; if (pl == null || dt <= 0f) return; Camera cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : pl.transform.position; Masts(eye);
            Far(dt, eye); if (state >= 5) Aboard(pl, dt, eye); else if (pl.transform.position.z < NomiCity.Offset.z - 1300f) { Doors(pl); Terminal(pl, dt); }
            if (bird != null && bird.root.gameObject.activeSelf) { Move(bird, dt); Hear(bird, bird.route.Air ? 0.9f : bird.route.now > 20f ? 1f : 0.3f, false, eye); } Craft a = air; if (a != null && a.route != null) Hear(a, a.route.Air ? 0.8f : a.route.now > 20f ? 1f : 0.3f, !outside, eye);
            foreach (Craft c in fleet) if (c.goneAt >= 0f && Time.time - c.goneAt > 90f && (c.home - eye).sqrMagnitude > 250f * 250f) { c.goneAt = -1f; c.root.gameObject.SetActive(true); }
        }

        // ------------------------------------------------------------------ for the tests
        public static void Qa(string[] q)
        {
            if (q[1] == "uc") { Travel(int.Parse(q[2]), "deneme"); return; } if (I == null) { Debug.Log("[Hava] yok"); return; } NomiAir n = I; switch (q[1])
            {
                case "bilet": n.Clear(); foreach (Flight f in flights) if (f.gate == q[2]) Buy(f, int.Parse(q[3]), q.Length > 4); n.seat = n.state > 0 ? n.Choose(0) : -1; break;
                case "bin": n.state = 4; n.Board(); n.tested = q.Length > 2; break;
                case "otur": n.anchor.localPosition = new Vector3(n.anchor.localPosition.x, n.air.p.SeatAt(n.seat).y, n.air.p.SeatAt(n.seat).z + 0.3f); n.wrong = false; n.Sit(q.Length > 2 ? int.Parse(q[2]) : n.seat); break;
                case "yer": n.anchor.localPosition = n.Mid(new Vector3(n.anchor.localPosition.x, n.air.p.SeatAt(n.seat).y, n.air.p.SeatAt(n.seat).z + 0.6f), 99f); break;
                case "isgal": n.tested = true; n.Squat(); break; case "kavga": n.Quarrel(); break; case "gurultu": n.Noise(); break; case "olay": n.evtNo = int.Parse(q[2]); n.evt = 0f; break; case "dis": n.View(!n.outside); break; case "kalk": n.Up(); break; case "in": n.Off(); break;
                case "git": if (n.air.route == null) n.Go(n.air); n.air.route.s = q[2] == "kalkis" ? n.air.route.liftAt - 500f : q[2] == "hava" ? n.air.route.liftAt + 2500f : q[2] == "inis" ? n.air.route.landAt - 900f : q[2] == "son" ? n.air.route.len - 90f : float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture); n.air.route.now = 60f; if (q[2] == "hava" && n.said < 2) n.said = 1; if (q[2] == "inis") n.said = 3; if (q[2] == "son") n.said = 4; break;
                case "cal": { Craft c = n.fleet.Find(k => k.p.ad == q[2] && k.goneAt < 0f && (q.Length < 4 || k.no == q[3])); if (c != null) { P.Teleport(c.root.TransformPoint(new Vector3(-c.p.D * 0.5f - 1.6f, 0.2f, c.p.Door.z)), 0f); n.Steal(c); G.ClearWanted(); if (q.Length > 4) { P.CurrentVehicle.rb.position = V(880f, 1820f, 0.1f); P.CurrentVehicle.transform.SetPositionAndRotation(V(880f, 1820f, 0.1f), Quaternion.Euler(0f, 90f, 0f)); P.CurrentVehicle.air.QaYaw(90f); } } break; }
                case "ucur": Vehicle.QaThrottle = float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture); Vehicle.QaLift = float.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture); Vehicle.QaSteer = q.Length > 4 ? float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture) : 0f; break;
                case "durum": { Vehicle v = P.CurrentVehicle; Debug.Log("[Hava] durum " + n.state + " koltuk " + n.No(n.seat) + (n.air != null && n.air.route != null ? " s=" + n.air.route.s.ToString("0") + "/" + n.air.route.len.ToString("0") + " v=" + n.air.route.now.ToString("0") + " h=" + n.air.route.Alt.ToString("0") + " said " + n.said : "") + (v != null && v.air != null ? " ucak hiz " + v.SpeedKmh.ToString("0") + " h=" + v.air.Height.ToString("0.0") + " y=" + v.transform.position.y.ToString("0.0") + " can " + v.IsAlive : "") + " yolcu " + n.who.Count + " filo " + n.fleet.Count); break; }
            }
        }
    }
}
