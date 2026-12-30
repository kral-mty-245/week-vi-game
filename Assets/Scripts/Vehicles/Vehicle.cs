using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public struct WheelVisual
    {
        public Transform pivot;
        public Transform spin;
        public bool front;
    }

    public class Vehicle : MonoBehaviour, IDamageable
    {
        public static readonly List<Vehicle> All = new List<Vehicle>();
        /// <summary>QA-only input override used by the -vcDrive self test (0 = real input).</summary>
        public static float QaThrottle, QaSteer, QaLift;
        /// <summary>QA physics test: this car follows qaThr / qaSteerIn / qaBrk instead of a driver or the AI.</summary>
        [NonSerialized] public bool qaDrive;
        [NonSerialized] public float qaThr, qaSteerIn, qaBrk;

        public VehicleDef def;
        public Rigidbody rb;
        public BoxCollider bodyCollider;
        public PlayerController driver;
        public bool isAI;
        public bool missionTarget;
        [NonSerialized] public bool unlocked;   // 7.7: the player got the lock open
        public ushort netId;   // online: the id the host streams this car under
        public bool claimed;
        [NonSerialized] public CarExtras extras;   // 7.7: workshop, dirt, petrol (only cars the player has used)
        public float Throttle { get { return inputThrottle; } }
        /// <summary>Mod-garage engine tune: multiplies top speed and acceleration (1 = stock).</summary>
        public float tune = 1f;

        /// <summary>Mod-garage respray: every body panel and the 3D model take the new colour.</summary>
        /// <summary>The colour the body was last painted (clear = the factory colour def.color).</summary>
        public Color CurrentPaint = Color.clear;
        public Color PaintColor { get { return CurrentPaint.a > 0f ? CurrentPaint : def.color; } }

        GameObject neon;
        /// <summary>Underglow: a glowing strip and a soft light under the body (clear removes it).</summary>
        [System.NonSerialized] public Color NeonColor = Color.clear;
        public void SetNeon(Color c)
        {
            NeonColor = c;
            if (neon != null) Destroy(neon);
            neon = null;
            if (c.a <= 0f) return;
            neon = new GameObject("Neon");
            neon.transform.SetParent(transform, false);
            neon.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(strip.GetComponent<Collider>());
            strip.transform.SetParent(neon.transform, false);
            float w = def != null ? def.width * 0.8f : 1.6f, l = def != null ? def.length * 0.8f : 3.6f;
            strip.transform.localScale = new Vector3(w, 0.03f, l);
            strip.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Neon(c, "underglow");
            Light li = neon.AddComponent<Light>();
            li.type = LightType.Point; li.color = c; li.range = 6f; li.intensity = 3f; li.shadows = LightShadows.None;
        }

        public void Repaint(Color c)
        {
            CurrentPaint = c;
            if (body != null) { body.SetPaint(c); return; }
            Material old = MaterialLibrary.CarPaint(def.color), neu = MaterialLibrary.CarPaint(c);
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials; bool hit = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] == old) { ms[i] = neu; hit = true; }
                if (hit) r.sharedMaterials = ms;
            }
            ModelLibrary.TintVehicle(gameObject, c);
        }         // the player has driven it before (re-entering is not a new theft)
        public bool parked;
        public Vector3 aiTarget;
        public float aiSpeed = 13f;
        public float health = 100f;
        public float maxHealth = 100f;
        public float SpeedKmh { get; private set; }
        /// <summary>Display gear: -1 reverse, 0 neutral, 1..6 forward (derived from speed ratio).</summary>
        public int Gear { get { return manual && driver != null ? WheelSupport.GearNow : AutoGear; } }
        /// <summary>The player shifts by hand (steering wheel with paddles or an H shifter).</summary>
        bool manual; float pedalBrake;
        /// <summary>Engine speed 0..1 while shifting by hand, else -1 (then it follows from the speed).</summary>
        public float ManualRev { get { return manual && driver != null && rb != null ? WheelSupport.Rev(Vector3.Dot(rb.linearVelocity, transform.forward), def.maxSpeed / 3.6f * Cheats.CarSpeed * tune, inputThrottle) : -1f; } }
        public int AutoGear
        {
            get
            {
                if (rb == null || def == null) return 0;
                float fwd = Vector3.Dot(rb.linearVelocity, transform.forward);
                if (fwd < -0.8f) return -1;
                if (SpeedKmh < 2f) return 0;
                float ratio = Mathf.Clamp01(SpeedKmh / Mathf.Max(1f, def.maxSpeed));
                return Mathf.Clamp(1 + Mathf.FloorToInt(ratio * 5.99f), 1, 6);
            }
        }
        private float wheelAngle;
        private float nextHonk;
        private float lastCollisionTime;
        public bool IsAlive { get { return health > 0f; } }
        public bool IsDead { get { return health <= 0f; } }
        public Transform Transform { get { return transform; } }

        private List<WheelVisual> wheels = new List<WheelVisual>();
        private float steerAngle;
        private float sirenTimer;
        private bool sirenOn;
        private bool exploded;
        private float inputThrottle;
        private float inputSteer;
        private float smoothSteer;
        private float inputBrake;
        private float stuckTimer;
        private Vector3 lastPos;

        public bool hold;            // brake held (the driver is being pulled out of the car)
        public bool roadChase;       // police/tank: follow the street grid towards aiTarget instead of a straight line
        public int carryOfficers;    // police officers inside; they step out when the car reaches the player
        public bool isTank;
        [NonSerialized] public Aircraft air;   // helicopter / jet flown by the player
        public bool cruise;          // ambient traffic: hold the cruising speed between waypoints instead of braking for each one
        public bool hasNext;         // a second waypoint (the far side of a junction turn) follows aiTarget
        public Vector3 aiNext;
        public CharacterRig rider;   // visible rider on motorbikes
        public TrafficRail Rail;     // ambient traffic: lane-locked driving (null for everything else)
        public bool OnRail { get { return Rail != null && Rail.Active; } }

        [Header("Nitro")]
        public float Nitro = 100f;
        public float NitroMax = 100f;
        public bool NitroActive { get; private set; }
        public float Nitro01 { get { return NitroMax > 0f ? Mathf.Clamp01(Nitro / NitroMax) : 0f; } }
        private GameObject nitroVisual;
        private float nitroPulse;

        public static Vehicle Nearest(Vector3 pos, float maxDistance)
        {
            Vehicle best = null;
            float bd = maxDistance;
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i] == null || !All[i].IsAlive) continue;
                float d = Vector3.Distance(pos, All[i].transform.position);
                if (d < bd) { bd = d; best = All[i]; }
            }
            return best;
        }

        public void Initialize(VehicleDef d, bool ai, bool isParked)
        {
            def = d;
            isAI = ai;
            parked = isParked;
            health = 100f;
            maxHealth = 100f;
            if (def != null) health = def.cls == VehicleClass.Truck ? 160f : def.cls == VehicleClass.Sport ? 80f : 100f;
            maxHealth = health;
            All.Add(this);
            gameObject.layer = Pedestrian.VehicleLayer;

            rb = gameObject.GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = def.mass;
            rb.linearDamping = 0.08f;
            rb.angularDamping = 2.6f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            rb.centerOfMass = new Vector3(0f, -0.2f, 0.05f);
            // overlapping bodies used to be pushed apart at huge speed and fling cars into the air
            rb.maxDepenetrationVelocity = 2.5f;

            bodyCollider = gameObject.GetComponent<BoxCollider>();
            if (bodyCollider == null) bodyCollider = gameObject.AddComponent<BoxCollider>();
            float topY = def.height * 0.45f + Mathf.Max(0.7f, def.height * 0.82f) * 0.5f;
            PhysicsMaterial slick = new PhysicsMaterial("CarPhys")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            if (def.boat)
            {
                bodyCollider.size = new Vector3(def.width, Mathf.Max(0.7f, def.height * 0.82f), def.length);
                bodyCollider.center = new Vector3(0, def.height * 0.45f, 0f);
            }
            else
            {
                // The body box is lifted above the pavement edge and four wheel spheres carry the car: a round wheel rolls up
                // an 18 cm kerb, while a box bottom hit it like a wall.
                float bottom = 0.42f;
                float bh = Mathf.Max(0.4f, topY - bottom);
                bodyCollider.size = new Vector3(def.width, bh, def.length);
                bodyCollider.center = new Vector3(0, bottom + bh * 0.5f, 0f);
                float r = def.cls == VehicleClass.Bike ? 0.34f : 0.36f;
                float wx = Mathf.Max(0f, def.width * 0.5f - r * 0.9f);
                float wz = def.cls == VehicleClass.Bike ? def.length * 0.5f - 0.4f : def.length * 0.5f - 0.7f;
                if (def.id == "tank") { r = 0.5f; wx = def.width * 0.5f - 0.5f; wz = def.length * 0.5f - 0.8f; }
                int cols = def.cls == VehicleClass.Bike ? 1 : 2;
                for (int ix = 0; ix < cols; ix++)
                {
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        SphereCollider sc = gameObject.AddComponent<SphereCollider>();
                        sc.radius = r;
                        sc.center = new Vector3(cols == 1 ? 0f : (ix == 0 ? -wx : wx), r, iz * wz);
                        sc.sharedMaterial = slick;
                    }
                }
            }
            // The car has no wheel colliders in the physics sense: all grip, drag and braking come from the forces
            // applied in FixedUpdate. Any contact friction on top of that glued the car to the road, so the body slides freely.
            bodyCollider.sharedMaterial = slick;
            foreach (Collider mc in GetComponents<Collider>()) mc.hasModifiableContacts = true;
            if (!def.boat && !Aircraft.Is(def.id) && contacts == null) contacts = CarContacts.AddCar(GetComponents<Collider>());
            lastPos = transform.position;
        }

        CarContacts.Base contacts;
        /// <summary>Somebody steers this car: walls, kerbs and other cars never turn it round, only the wheel does (7.9).</summary>
        bool Steered { get { return (driver != null || qaDrive) && !def.boat && air == null; } }
        float wallAt = -9f; Vector3 wallN;
        /// <summary>Scraping along a wall: the nose is laid gently along it, so the car slides on instead of digging in.</summary>
        void OnCollisionStay(Collision c)
        {
            if (!Steered || rb == null || rb.isKinematic || c.rigidbody != null) return;
            for (int i = 0; i < c.contactCount; i++)
            {
                ContactPoint q = c.GetContact(i); if (Mathf.Abs(q.normal.y) > 0.4f || q.point.y < rb.position.y + CarContacts.Step) continue;
                wallN = new Vector3(q.normal.x, 0f, q.normal.z).normalized; wallAt = Time.fixedTime; return;
            }
        }
        float WallTurn(float forward, float dt)
        {
            if (Time.fixedTime - wallAt > 0.06f || Mathf.Abs(forward) < 2f) return 0f;
            Vector3 f = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f) * Vector3.forward * Mathf.Sign(forward); float into = -Vector3.Dot(f, wallN); if (into <= 0.01f || into > 0.77f) return 0f;   // head-on crashes stay crashes
            Vector3 along = f + wallN * (into + 0.02f); return Mathf.Clamp(Vector3.SignedAngle(f, along, Vector3.up), -150f * dt, 150f * dt);
        }

        /// <summary>Set when this car uses one of our own models (glass panes, doors, seat).</summary>
        public CarBody body;

        public void RegisterWheels(List<WheelVisual> list)
        {
            wheels = list;
            body = GetComponent<CarBody>();
        }

        /// <summary>Local seat of a motorbike rider (hip position relative to the bike root).</summary>
        public Vector3 BikeSeat { get { return SmallRides.Is(def.id) ? SmallRides.Seat(def.id) : new Vector3(0f, def.cls == VehicleClass.Bike && def.id == "atv" ? 0.02f : -0.03f, -0.1f); } }

        public void AddRider()
        {
            if (rider != null || def == null || def.cls != VehicleClass.Bike) return;
            System.Random r = new System.Random(UnityEngine.Random.Range(0, 99999));
            CharacterStyle style = CharacterBuilder.RandomStyle(r);
            style.hatOn = false;
            rider = CharacterBuilder.Build(transform, style, false, "Rider");
            rider.transform.localPosition = BikeSeat;
            rider.transform.localRotation = Quaternion.identity;
            rider.SetLayerRecursive(Pedestrian.PedestrianLayer);
            rider.anim.SetSeated(true, 28f);
        }

        /// <summary>The rider is knocked off the bike.</summary>
        public void ThrowRider()
        {
            if (rider == null) return;
            Vector3 seat = transform.TransformPoint(BikeSeat + Vector3.up * 0.6f);
            Vector3 land = transform.position - transform.right * (def.width * 0.5f + 1.6f);
            RaycastHit gh;
            if (Physics.Raycast(land + Vector3.up * 3f, Vector3.down, out gh, 8f, GroundMask, QueryTriggerInteraction.Ignore)) land.y = gh.point.y + 0.04f;
            CharacterStyle vs = rider.style;
            GameObject vg = new GameObject("BikeVictim");
            vg.AddComponent<CarVictim>().Init(vs, seat, land, -transform.right);
            Destroy(rider.gameObject);
            rider = null;
        }

        // ---- the people inside, and what happens without them
        [NonSerialized] public CarCrew crew;
        bool crewAsked, loose, wrecked; float looseT, looseTurn, hornAt; Vector3 looseAim; float riderHp = 55f;
        /// <summary>Nobody is driving any more: it never goes back into the traffic.</summary>
        public bool DriverGone { get { return loose || wrecked; } }
        public bool Loose { get { return loose; } }

        /// <summary>Shot at: the car leaves its lane (the tyres, glass and people take the bullet, not the engine).</summary>
        public void Frighten(GameObject source) { if (OnRail && IsAlive) Rail.Release(); }

        /// <summary>The driver is dead: the foot stays on the gas, the wheel turns towards the nearest wall.</summary>
        public void DriverDown()
        {
            if (driver != null || loose || wrecked || !IsAlive || rb == null) return;
            CarProxy px = GetComponent<CarProxy>(); if (px != null && px.IsProxy) return;   // the host drives that one
            if (OnRail) Rail.Release();
            if (def.boat) { wrecked = true; return; }
            hold = false; cruise = false; roadChase = false; hasNext = false; loose = true; looseT = 0f; hornAt = 0f;
            looseTurn = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(0.25f, 0.5f); looseAim = Vector3.zero;
            float best = 999f; Vector3 o = transform.position + Vector3.up * 1.1f; RaycastHit h;
            for (int a = -75; a <= 75; a += 10)
            {
                Vector3 d = Quaternion.Euler(0f, a, 0f) * transform.forward; d.y = 0f;
                if (!Physics.Raycast(o, d.normalized, out h, 75f, GroundMask, QueryTriggerInteraction.Ignore) || h.distance < 9f || Mathf.Abs(h.normal.y) > 0.5f || CarContacts.IsGround(h.collider)) continue;
                Vector3 s = h.collider.bounds.size; if (s.y < 1.6f || Mathf.Max(s.x, s.z) < 2.5f) continue;   // a wall, not a lamp post
                float score = h.distance + Mathf.Abs(a) * 0.3f; if (score < best) { best = score; looseAim = h.point; }
            }
        }

        void TickLoose(float dt)
        {
            SpeedKmh = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude * 3.6f;
            if (wrecked) { inputThrottle = inputSteer = 0f; inputBrake = 0.5f; if (Time.time < hornAt && AudioManager.I != null && UnityEngine.Random.value < dt * 2.2f) Horn(); return; }
            looseT += dt; inputBrake = 0f; bool bike = def.cls == VehicleClass.Bike;
            inputThrottle = bike ? 0f : SpeedKmh < 75f ? 0.85f : 0.1f;
            if (looseAim != Vector3.zero) { Vector3 to = looseAim - transform.position; to.y = 0f; inputSteer = Mathf.Clamp(Vector3.SignedAngle(transform.forward, to, Vector3.up) / 22f, -1f, 1f); }
            else inputSteer = looseTurn;
            inputSteer = Mathf.Clamp(inputSteer + Mathf.Sin(looseT * 3.1f) * 0.12f, -1f, 1f);
            if (looseT > 12f || looseT > 3f && SpeedKmh < 5f) EndLoose(false);
        }

        void EndLoose(bool crashed)
        {
            if (!loose) return;
            loose = false; wrecked = true; hornAt = crashed && UnityEngine.Random.value < 0.6f ? Time.time + 5f : 0f;   // the body leans on the horn
            if (crew != null) crew.AbandonSoon();
        }

        public bool RiderHit(Ray ray, float max, out float dist, out bool head)
        {
            dist = max; head = false; if (rider == null || rider.hips == null) return false;
            Vector3 q = rider.head.position + rider.head.up * 0.17f; float t, u = Vector3.Dot(q - ray.origin, ray.direction);
            if (u > 0f && u < max && (ray.GetPoint(u) - q).magnitude < 0.2f) { head = true; dist = u - 0.1f; return true; }
            if (CarCrew.Near(ray, rider.hips.position, rider.head.position, 0.27f, out t) && t < max) { dist = t; return true; }
            return false;
        }

        public void ShootRider(float damage, Vector3 dir, GameObject source)
        {
            if (rider == null || missionTarget) return;
            riderHp -= damage; if (riderHp > 0f) { if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, rider.transform.position, 0.8f); return; }
            CharacterRig r = rider; rider = null; r.transform.SetParent(null, true);
            Ragdoll.Of(r).Activate((rb != null ? rb.linearVelocity : Vector3.zero) * 0.8f + dir * 2f + Vector3.up * 1.2f, transform.right * 3f); Destroy(r.gameObject, 22f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Scream, r.transform.position, 0.8f);
            if (source != null && source.GetComponentInParent<PlayerController>() != null && GameManager.I != null) GameManager.I.OnCrewKilled(false, true);
            DriverDown();
        }

        // ---- tyres
        bool[] flat; int flats; float flatPull;
        public int FlatTyres { get { return flats; } }
        /// <summary>Which tyre the line hits (-1 none).</summary>
        public int TyreHit(Ray ray, float max, out float dist)
        {
            dist = max; int best = -1; if (def.id == "tank") return -1;
            float r = body != null ? body.WheelRadius : 0.34f; Vector3 o = transform.InverseTransformPoint(ray.origin), d = transform.InverseTransformDirection(ray.direction);
            for (int i = 0; i < wheels.Count; i++)
            {
                if (wheels[i].pivot == null || flat != null && i < flat.Length && flat[i]) continue;
                Vector3 c = transform.InverseTransformPoint(wheels[i].pivot.position), e = new Vector3(0.14f, r, r); float t0 = 0f, t1 = max; bool ok = true; int face = 0;
                for (int a = 0; a < 3 && ok; a++)
                {
                    if (Mathf.Abs(d[a]) < 1e-6f) { ok = Mathf.Abs(o[a] - c[a]) < e[a]; continue; }
                    float x = (c[a] - e[a] - o[a]) / d[a], y = (c[a] + e[a] - o[a]) / d[a]; if (x > y) { float w = x; x = y; y = w; } if (x > t0) { t0 = x; face = a; } t1 = Mathf.Min(t1, y); ok = t0 <= t1;
                }
                if (!ok || t0 >= dist) continue;
                Vector3 p = o + d * t0 - c; if (face == 0 ? p.y * p.y + p.z * p.z > r * r : Mathf.Abs(p.y) > r * 0.8f) continue;
                dist = t0; best = i;
            }
            return best;
        }

        public void BurstTyre(int i)
        {
            if (i < 0 || i >= wheels.Count || wheels[i].pivot == null || Cheats.GodCar && driver != null) return;
            if (flat == null) flat = new bool[wheels.Count]; if (flat[i]) return;
            flat[i] = true; flats++; float r = body != null ? body.WheelRadius : 0.34f;
            Transform p = wheels[i].pivot; p.localScale = new Vector3(1.06f, 0.83f, 1f); p.localPosition -= Vector3.up * (r * 0.17f);
            if (AudioManager.I != null) { AudioManager.I.PlaySfx(Sfx.Impact, p.position, 1f, 0.6f); AudioManager.I.PlaySfx(Sfx.Whiz, p.position, 0.9f, 0.55f); }
            TyresChanged(); if (Rail != null) Rail.Cruise *= 0.6f;
        }

        void TyresChanged()
        {
            float pitch = 0f, roll = 0f; flatPull = 0f;
            for (int i = 0; flat != null && i < flat.Length; i++)
            {
                if (!flat[i]) continue;
                Vector3 l = transform.InverseTransformPoint(wheels[i].pivot.position); float s = Mathf.Abs(l.x) < 0.05f ? 0f : Mathf.Sign(l.x);
                pitch += l.z > 0f ? 0.8f : -0.8f; roll -= s * 1.1f; flatPull += s * (l.z > 0f ? 0.2f : 0.09f);
            }
            if (body != null) body.Lean(pitch, roll);
        }

        public void FixTyres()
        {
            if (flats == 0) return;
            float r = body != null ? body.WheelRadius : 0.34f;
            for (int i = 0; i < flat.Length; i++) if (flat[i]) { wheels[i].pivot.localScale = Vector3.one; wheels[i].pivot.localPosition += Vector3.up * (r * 0.17f); flat[i] = false; }
            flats = 0; TyresChanged();
        }

        /// <summary>Which burst tyre is within reach of somebody on foot (-1 none).</summary>
        public int NearFlat(Vector3 p) { int b = -1; float best = 1.9f * 1.9f; for (int i = 0; flat != null && i < flat.Length; i++) if (flat[i] && wheels[i].pivot != null) { Vector3 d = wheels[i].pivot.position - p; d.y = 0f; if (d.sqrMagnitude < best) { best = d.sqrMagnitude; b = i; } } return b; }
        public Vector3 WheelPos(int i) { return i >= 0 && i < wheels.Count && wheels[i].pivot != null ? wheels[i].pivot.position : transform.position; }
        public void FixTyre(int i)
        {
            if (flat == null || i < 0 || i >= flat.Length || !flat[i]) return; float r = body != null ? body.WheelRadius : 0.34f;
            wheels[i].pivot.localScale = Vector3.one; wheels[i].pivot.localPosition += Vector3.up * (r * 0.17f); flat[i] = false; flats--; TyresChanged();
        }
        /// <summary>On the jack: the corner of wheel i goes up (k 0..1); -1 = down again.</summary>
        public void Lift(int i, float k)
        {
            if (body == null) return; if (i < 0 || k <= 0f) { TyresChanged(); return; } Vector3 l = transform.InverseTransformPoint(WheelPos(i)); body.Lean(l.z > 0f ? -1.6f * k : 1.6f * k, l.x > 0f ? 2.4f * k : -2.4f * k);
        }

        // ---- marks of bullets
        readonly List<GameObject> holes = new List<GameObject>(); float bulletDentAt;
        public void AddHole(GameObject g)
        {
            holes.Add(g); int cap = GInput.Light ? 10 : 26; if (holes.Count <= cap) return;
            if (holes[0] != null) Destroy(holes[0]); holes.RemoveAt(0);
        }
        /// <summary>Bullets also push the metal in a little (not every one: rebuilding a panel takes time).</summary>
        public void BulletDent(Vector3 at, float damage)
        {
            if (def.boat || Time.time < bulletDentAt) return;
            bulletDentAt = Time.time + (GInput.Light ? 0.9f : 0.22f); Dent(at, Mathf.Clamp(damage * 0.0012f, 0.02f, 0.07f), 0.34f);
        }
        /// <summary>Old models: their windows are only painted on, the game just remembers them.</summary>
        public bool OldGlassShot() { if (oldGlass >= 2) return false; oldGlass++; return oldGlass == 2; }

        public bool Enter(PlayerController p)
        {
            if (driver != null || !IsAlive) return false;
            if (Rail != null) { Rail.Release(); Destroy(Rail); Rail = null; hold = false; }   // the player's car now: plain physics
            loose = wrecked = false;
            if (crew != null) crew.Clear(true);   // whoever is still inside gets out
            ThrowRider();
            driver = p;
            isAI = false;
            parked = false;
            if (def.siren) sirenOn = false;
            if (AudioManager.I != null) AudioManager.I.CarRadioOn();
            return true;
        }

        /// <summary>The car the local player last got out of (rare street thieves go for it; it is not despawned nearby).</summary>
        public static Vehicle LastPlayerCar;
        public static float LastExitTime;

        /// <summary>
        /// 4.10: the player got out. The driver used to stay set, so the empty car kept reading W / Shift and raced off
        /// on nitro as soon as the player walked or sprinted away. Now it is released, handbraked and nobody else's.
        /// </summary>
        public void Exit()
        {
            driver = null;
            NitroActive = false;
            inputThrottle = 0f; inputSteer = 0f; smoothSteer = 0f; inputBrake = 1f;
            isAI = false; cruise = false; roadChase = false; hasNext = false;
            aiTarget = Vector3.zero;
            hold = true;
            claimed = true;
            if (Rail != null) { Rail.Release(); Destroy(Rail); Rail = null; }
            if (nitroVisual != null) nitroVisual.SetActive(false);
            if (!def.boat) { LastPlayerCar = this; LastExitTime = Time.time; }
        }

        /// <summary>Driver-side (left) exit; falls back to the right side when something blocks it.</summary>
        static int GroundMask { get { return ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)); } }

        bool SideSpot(float lateral, out Vector3 p)
        {
            p = transform.position + transform.right * lateral + Vector3.up * 0.2f;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out hit, 6f, GroundMask, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Vehicle>() == null)
            {
                p.y = hit.point.y + 0.15f;
                // something tall in the way (a wall, a lamp post)?
                return !Physics.CheckSphere(p + Vector3.up * 0.9f, 0.35f, GroundMask, QueryTriggerInteraction.Ignore);
            }
            return false;
        }

        /// <summary>Driver-side (left) exit first, then the right side, moving further out until there is ground to stand on.</summary>
        public Vector3 ExitPoint
        {
            get
            {
                float half = def.width * 0.5f;
                float[] extra = def.boat ? new[] { 0.8f, 2f, 3.2f, 4.5f, 6f, 7.5f } : new[] { 0.8f, 1.6f, 2.6f };
                Vector3 p;
                for (int i = 0; i < extra.Length; i++)
                {
                    if (SideSpot(-(half + extra[i]), out p)) return p;
                    if (SideSpot(half + extra[i], out p)) return p;
                }
                SideSpot(-(half + 0.8f), out p);   // nothing free: the default spot
                return p;
            }
        }

        /// <summary>True when a person can step out here (a boat over open water has no ground).</summary>
        public bool CanExitHere()
        {
            float half = def.width * 0.5f;
            float[] extra = def.boat ? new[] { 0.8f, 2f, 3.2f, 4.5f, 6f, 7.5f } : new[] { 0.8f };
            Vector3 p;
            for (int i = 0; i < extra.Length; i++)
                if (SideSpot(-(half + extra[i]), out p) || SideSpot(half + extra[i], out p)) return true;
            return false;
        }

        void Update()
        {
            if (!IsAlive) return;
            float dt = Time.deltaTime;
            TickDamageFx(dt);
            if (!IsAlive) return;
            if (qaDrive)
            {
                // QA physics test (-vcPhysTest): scripted inputs
                inputThrottle = qaThr; inputSteer = qaSteerIn; inputBrake = qaBrk;
                SpeedKmh = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z).magnitude * 3.6f;
            }
            else if (driver != null)
            {
                bool canDrive = GameManager.I != null && GameManager.I.CanControl;
                inputThrottle = canDrive ? GInput.GetAxisRaw("Vertical") : 0f;
                // smoothed steering: keys / the touch stick ramp in over ~0.2 s and centre quickly, so the car stops darting
                float rawSteer = canDrive ? GInput.GetAxisRaw("Horizontal") : 0f;
                bool returning = Mathf.Abs(rawSteer) < Mathf.Abs(smoothSteer) || rawSteer * smoothSteer < 0f;
                smoothSteer = Mathf.MoveTowards(smoothSteer, rawSteer, dt * (WheelSupport.On ? 30f : returning ? 9f : 4.5f));
                inputSteer = smoothSteer;
                inputBrake = canDrive && GInput.GetKey(KeyCode.Space) ? 1f : canDrive ? WheelSupport.Hand : 0f;
                manual = canDrive && air == null && !def.boat && WheelSupport.Manual;
                if (manual) { float keys = WheelSupport.Keys("Vertical"); inputThrottle = Mathf.Clamp01(WheelSupport.Gas + keys); pedalBrake = Mathf.Clamp01(WheelSupport.Brake - keys); }
                if (canDrive && QaThrottle != 0f) { inputThrottle = QaThrottle; inputSteer = QaSteer; inputBrake = 0f; }
                if (canDrive && air == null && !def.boat) RoadCare.Drive(this, ref inputThrottle, ref inputSteer, inputBrake);
                if (canDrive) SmallRides.Drive(this, ref inputSteer, ref inputBrake);
                bool nitroAllowed = !SmallRides.Is(def.id) && (extras == null || !extras.Empty) && def.cls != VehicleClass.Service && !def.boat;
                NitroActive = canDrive && nitroAllowed && GInput.GetKey(KeyCode.LeftShift)
                              && Mathf.Abs(inputThrottle) > 0.1f && Nitro > 2f && SpeedKmh > 6f && (!manual || WheelSupport.GearNow > 0);
                if (NitroActive)
                {
                    inputThrottle = 1f;
                    Nitro = Mathf.Max(0f, Nitro - dt * 26f);
                    if (AudioManager.I != null && UnityEngine.Random.value < dt * 5f)
                        AudioManager.I.PlaySfx2D(Sfx.Whiz, 0.32f, UnityEngine.Random.Range(0.45f, 0.7f));   // nitro hiss
                }
                else
                {
                    Nitro = Mathf.Min(NitroMax, Nitro + dt * 10f);
                }
                SpeedKmh =new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z).magnitude * 3.6f;
                if (AudioManager.I != null)
                {
                    AudioManager.Pipe = SmallRides.Is(def.id) ? -1 : extras != null ? extras.pipe : 0;
                    AudioManager.I.SetEngine(true, Mathf.Clamp01(SpeedKmh / def.maxSpeed), Mathf.Abs(inputThrottle), ManualRev);
                    // tyre squeal when the car slides sideways or the handbrake is on at speed
                    float lateral = Mathf.Abs(Vector3.Dot(rb.linearVelocity, transform.right));
                    float slip = Mathf.Clamp01((lateral - 2.5f) / 7f);
                    if (inputBrake > 0.5f && SpeedKmh > 40f) slip = Mathf.Max(slip, 0.6f);
                    if (air != null) slip = 0f;
                    AudioManager.I.SetSkid(slip);
                    TyreFX.Feed(this, slip);
                }
                if (canDrive && GInput.GetKeyDown(KeyCode.H)) Horn();
            }
            else if (loose || wrecked) TickLoose(dt);
            else if (OnRail)
            {
                inputThrottle = 0f; inputSteer = 0f; inputBrake = 0f;
                SpeedKmh = Rail.Speed * 3.6f;
            }
            else if (isAI)
            {
                UpdateAI(dt);
                SpeedKmh = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z).magnitude * 3.6f;
            }
            else
            {
                inputThrottle = 0f; inputSteer = 0f; inputBrake = hold ? 1f : 0.6f;
                SpeedKmh = 0f;
            }

            // every car that drives itself has somebody at the wheel
            if (!crewAsked && driver == null && !qaDrive && !parked && (isAI || OnRail)) { crewAsked = true; if (crew == null) crew = CarCrew.Create(this); }

            UpdateNitroVisual(dt);
            UpdateWheels(dt);
            UpdateLights(dt);
            UpdateHeadlights();
            if (def.siren && (isAI || driver != null))
            {
                sirenTimer += dt;
                if (sirenTimer > 0.45f) sirenTimer = 0;
            }
            if (health < 35f && !exploded && UnityEngine.Random.value < dt * 3f)
            {
                VFX.Impact(transform.position + Vector3.up * 1f, Vector3.up, new Color(0.2f, 0.2f, 0.2f));
            }
        }

        void UpdateNitroVisual(float dt)
        {
            if (NitroActive) EnsureNitroVisual();
            if (nitroVisual == null) return;
            nitroVisual.SetActive(NitroActive);
            if (!NitroActive) return;
            nitroPulse += dt * 22f;
            float s = 0.8f + Mathf.Abs(Mathf.Sin(nitroPulse)) * 0.55f;
            for (int i = 0; i < nitroVisual.transform.childCount; i++)
            {
                Transform f = nitroVisual.transform.GetChild(i);
                f.localScale = new Vector3(0.16f, 0.16f, 0.72f * s);
                f.localPosition = new Vector3(f.localPosition.x, f.localPosition.y, -def.length * 0.5f - 0.18f - 0.25f * s);
            }
        }

        void EnsureNitroVisual()
        {
            if (nitroVisual != null) return;
            nitroVisual = new GameObject("NitroFlames");
            nitroVisual.transform.SetParent(transform, false);
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -1f : 1f) * def.width * 0.3f;
                MeshFactory.Sphere(nitroVisual.transform, "Flame", new Vector3(x, def.height * 0.45f, -def.length * 0.5f - 0.2f),
                    new Vector3(0.16f, 0.16f, 0.72f), MaterialLibrary.LampBlue);
            }
        }

        /// <summary>Next waypoint for a pursuit vehicle: stays on the street grid (roads every 60 m) instead of driving into buildings.</summary>
        System.Collections.Generic.List<Vector3> chaseRoute;
        float chaseRouteAt;

        Vector3 ChaseWaypoint()
        {
            Vector3 c = transform.position;
            Vector3 pp = aiTarget;
            LayerMask solid = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));
            if ((new Vector2(pp.x - c.x, pp.z - c.z)).magnitude < 40f
                && !Physics.Linecast(c + Vector3.up * 0.9f, pp + Vector3.up * 0.9f, solid, QueryTriggerInteraction.Ignore))
                return pp;

            if (NomiCity.On)
            {
                if (chaseRoute == null) chaseRoute = new System.Collections.Generic.List<Vector3>();
                if (Time.time > chaseRouteAt || chaseRoute.Count == 0) { chaseRouteAt = Time.time + 1.2f + UnityEngine.Random.value * 0.5f; chaseRoute.Clear(); if (!NomiCity.FindRoute(c, pp, chaseRoute)) chaseRoute.Clear(); }
                while (chaseRoute.Count > 1 && new Vector2(chaseRoute[0].x - c.x, chaseRoute[0].z - c.z).sqrMagnitude < 100f) chaseRoute.RemoveAt(0);
                return chaseRoute.Count > 0 ? new Vector3(chaseRoute[0].x, c.y, chaseRoute[0].z) : pp;
            }
            if (CityGenerator.UsingNew)
            {
                // 4.15: curved streets: follow the GPS street graph, re-planned about once a second
                if (chaseRoute == null) chaseRoute = new System.Collections.Generic.List<Vector3>();
                if (Time.time > chaseRouteAt || chaseRoute.Count == 0)
                {
                    chaseRouteAt = Time.time + 1.2f + UnityEngine.Random.value * 0.4f;
                    chaseRoute.Clear();
                    if (!RoadGraph.Route(c, pp, chaseRoute)) chaseRoute.Clear();
                }
                while (chaseRoute.Count > 1 && new Vector2(chaseRoute[0].x - c.x, chaseRoute[0].z - c.z).sqrMagnitude < 144f) chaseRoute.RemoveAt(0);
                if (chaseRoute.Count > 0) return new Vector3(chaseRoute[0].x, 0.14f, chaseRoute[0].z);
                return pp;
            }

            const float half = 480f;
            float rx = Mathf.Clamp(Mathf.Round(c.x / 60f) * 60f, -half, half);
            float rz = Mathf.Clamp(Mathf.Round(c.z / 60f) * 60f, -half, GameData.CityMaxZ);
            float prx = Mathf.Clamp(Mathf.Round(pp.x / 60f) * 60f, -half, half);
            float prz = Mathf.Clamp(Mathf.Round(pp.z / 60f) * 60f, -half, GameData.CityMaxZ);
            bool onZ = Mathf.Abs(c.x - rx) < 7.5f;   // driving along a north-south street
            bool onX = Mathf.Abs(c.z - rz) < 7.5f;   // driving along an east-west street
            const float y = 0.14f;

            if (onZ && onX)
            {
                // at a junction: continue along the axis with the larger remaining gap
                bool alongZ = Mathf.Abs(pp.z - c.z) >= Mathf.Abs(pp.x - c.x);
                if (alongZ && Mathf.Abs(prz - c.z) < 8f) alongZ = false;
                else if (!alongZ && Mathf.Abs(prx - c.x) < 8f) alongZ = true;
                if (alongZ) return new Vector3(rx, y, c.z + Mathf.Sign(pp.z - c.z + 0.01f) * 60f);
                return new Vector3(c.x + Mathf.Sign(pp.x - c.x + 0.01f) * 60f, y, rz);
            }
            if (onZ)
            {
                if (Mathf.Abs(c.z - prz) < 8f) return new Vector3(pp.x, y, prz);
                return new Vector3(rx, y, prz);
            }
            if (onX)
            {
                if (Mathf.Abs(c.x - prx) < 8f) return new Vector3(prx, y, pp.z);
                return new Vector3(prx, y, rz);
            }
            // off the street grid (stuck on a sidewalk, ...): get back to the nearest street
            if (Mathf.Abs(c.x - rx) < Mathf.Abs(c.z - rz)) return new Vector3(rx, y, c.z);
            return new Vector3(c.x, y, rz);
        }

        void UpdateAI(float dt)
        {
            if (hold) { inputThrottle = 0f; inputSteer = 0f; inputBrake = 1f; return; }
            if (!roadChase && hasNext)
            {
                Vector3 d0 = aiTarget - transform.position; d0.y = 0;
                if (d0.magnitude < 7f) { aiTarget = aiNext; hasNext = false; }
            }
            Vector3 to = (roadChase ? ChaseWaypoint() : aiTarget) - transform.position;
            to.y = 0;
            float dist = to.magnitude;
            if (dist > 0.1f)
            {
                Vector3 local = transform.InverseTransformDirection(to.normalized);
                float targetSteer = Mathf.Clamp(local.x * 2.4f, -1f, 1f);
                inputSteer = Mathf.Lerp(inputSteer, targetSteer, dt * 3.5f);
                float angle = Vector3.Angle(transform.forward, to.normalized);
                inputThrottle = angle > 95f ? -0.35f : (cruise ? 1f : Mathf.Clamp01((dist - 4f) / 18f));
                if (cruise && hasNext && dist < 22f) inputThrottle = Mathf.Min(inputThrottle, 0.55f);   // ease off before a junction turn
                if (angle > 45f) inputThrottle = Mathf.Min(inputThrottle, 0.35f);
                inputBrake = 0f;
            }
            else
            {
                inputThrottle = 0.2f; inputSteer = 0.4f; inputBrake = 0f;
            }

            // keep to the AI speed limit (traffic cruises, police chases hard)
            float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
            if (forwardSpeed > aiSpeed) inputThrottle = Mathf.Min(inputThrottle, 0f);

            // obstacle handling: slow down behind traffic and pedestrians, steer around static obstacles
            float lookAhead = 6f + Mathf.Max(0f, forwardSpeed) * 0.6f;
            RaycastHit hit;
            if (Physics.SphereCast(transform.position + Vector3.up * 0.7f, 0.6f, transform.forward, out hit, lookAhead, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && hit.collider.transform.root != transform)
            {
                bool dynamicObstacle = hit.collider.GetComponentInParent<Vehicle>() != null
                                       || hit.collider.GetComponentInParent<Pedestrian>() != null
                                       || hit.collider.GetComponentInParent<PlayerController>() != null;
                if (dynamicObstacle)
                {
                    float gap = Mathf.Clamp01((hit.distance - 2.5f) / Mathf.Max(1f, lookAhead - 2.5f));
                    inputThrottle = Mathf.Min(inputThrottle, gap * 0.4f);
                    inputBrake = gap < 0.35f ? 0.9f : 0f;
                    if (gap < 0.3f && Time.time > nextHonk && AudioManager.I != null && GameManager.I != null && GameManager.I.Player != null
                        && (transform.position - GameManager.I.Player.transform.position).sqrMagnitude < 70f * 70f)
                    {
                        nextHonk = Time.time + UnityEngine.Random.Range(3f, 8f);
                        AudioManager.I.PlaySfx(Sfx.Horn, transform.position, 0.55f, UnityEngine.Random.Range(0.85f, 1.25f));
                    }
                }
                else if (hit.distance < 4f)
                {
                    inputThrottle = -0.3f;
                    inputSteer = 0.7f;
                }
            }
            stuckTimer += dt;
            if (Vector3.Distance(transform.position, lastPos) < 0.3f && stuckTimer > 3.5f)
            {
                inputThrottle = -0.8f; inputSteer = 1f; inputBrake = 0f;
                if (stuckTimer > 5f) { lastPos = transform.position; stuckTimer = 0; }
            }
            else if (stuckTimer > 3.5f) { lastPos = transform.position; stuckTimer = 0; }
        }

        private static readonly Collider[] pedBuffer = new Collider[8];
        private float lastRunOverReport = -10f;

        /// <summary>Cars ignore pedestrians physically (separate layers); hits are resolved here.</summary>
        void CheckRunOver()
        {
            Vector3 center = transform.TransformPoint(new Vector3(0f, 0.9f, def.length * 0.08f));
            Vector3 half = new Vector3(def.width * 0.5f, 0.9f, def.length * 0.55f);
            int n = Physics.OverlapBoxNonAlloc(center, half, pedBuffer, transform.rotation, 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Animal animal = pedBuffer[i].GetComponentInParent<Animal>();
                if (animal != null)
                {
                    if (!animal.IsDead && Time.time - animal.LastRunOverTime > 0.6f && SpeedKmh > 25f && !Calm.On)
                    {
                        animal.LastRunOverTime = Time.time;
                        animal.TakeDamage(SpeedKmh * 2f, animal.transform.position + Vector3.up * 0.3f, -transform.forward, false, null);
                    }
                    continue;
                }
                Pedestrian ped = pedBuffer[i].GetComponentInParent<Pedestrian>();
                if (ped == null || ped.IsDead || Time.time - ped.LastRunOverTime < 0.6f) continue;
                ped.LastRunOverTime = Time.time;
                if (driver == null)
                {
                    // AI drivers (traffic, police, gangs) never kill bystanders: the pedestrian is brushed aside
                    ped.Dodge(transform.position, transform.forward, true);
                    continue;
                }
                // 7.9: a touch is only a touch. Slow, or brushed by the side of the car: they step aside. From ~28 km/h they go down, from ~45 it is deadly.
                Vector3 at = transform.InverseTransformPoint(ped.transform.position); bool side = Mathf.Abs(at.x) > def.width * 0.5f + 0.05f && Mathf.Abs(at.z) < def.length * 0.42f || at.z < -def.length * 0.2f && rb != null && Vector3.Dot(rb.linearVelocity, transform.forward) > 0f;
                if (SpeedKmh < 28f || side || Calm.On) { ped.LastRunOverTime = Time.time - 0.25f; ped.Dodge(transform.position, transform.forward, true); continue; }
                Vector3 point = ped.transform.position + Vector3.up;
                // thrown over the bonnet: forward with the car, up with the speed, tumbling around the car's side axis
                Vector3 cv = rb.linearVelocity; float ms = SpeedKmh / 3.6f;
                ped.Knockdown(cv * 0.85f + Vector3.up * (1.5f + ms * 0.28f), transform.right * (ms * 0.45f) + UnityEngine.Random.insideUnitSphere * 2f);
                ped.TakeDamage(SpeedKmh < 45f ? SpeedKmh * 0.9f : SpeedKmh * 3f, point, -transform.forward, false, driver != null ? driver.gameObject : null);
                VFX.Blood(point, -transform.forward);
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, point, 0.7f, 0.55f);
                rb.linearVelocity *= 0.985f;
                if (driver != null)
                {
                    if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.25f);
                    if (GameManager.I != null && Time.time - lastRunOverReport > 4f)
                    {
                        lastRunOverReport = Time.time;
                        GameManager.I.ReportCrime(1, "Araçla yayaya çarptın!");
                    }
                }
            }
        }

        private float warnTimer;
        private static readonly Collider[] warnBuffer = new Collider[16];

        /// <summary>
        /// The player's car bearing down on people: most of them see it coming and dive out of the way (GTA style).
        /// Whoever does not react in time still gets hit.
        /// </summary>
        void WarnPedestrians()
        {
            warnTimer -= Time.fixedDeltaTime;
            if (warnTimer > 0f) return;
            warnTimer = 0.12f;
            float speed = SpeedKmh / 3.6f;
            float reach = 4f + speed * 0.9f;
            Vector3 fwd = transform.forward;
            Vector3 center = transform.position + fwd * (def.length * 0.5f + reach * 0.5f) + Vector3.up;
            Vector3 half = new Vector3(def.width * 0.5f + 1.2f, 1f, reach * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(center, half, warnBuffer, transform.rotation, 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Pedestrian ped = warnBuffer[i].GetComponentInParent<Pedestrian>();
                if (ped == null || ped.IsDead || ped.hostile || ped.isPolice) continue;
                ped.Dodge(transform.position, fwd, false);
            }
        }

        /// <summary>One-line input/physics snapshot used by the -vcDrive QA self test.</summary>
        public string DebugState()
        {
            return "thr=" + inputThrottle.ToString("0.00") + " brk=" + inputBrake.ToString("0.00") + " steer=" + inputSteer.ToString("0.00")
                   + " fwd=" + Vector3.Dot(rb.linearVelocity, transform.forward).ToString("0.00") + " nitro=" + NitroActive + " isAI=" + isAI;
        }

        Vector3 preCollisionVel;

        void FixedUpdate()
        {
            if (!IsAlive || rb == null) return;
            preCollisionVel = rb.linearVelocity; if (body != null && air == null && IsAlive && !OnRail) body.Swing(rb, driver != null && !Cheats.GodCar, Time.fixedDeltaTime);
            if (SpeedKmh > 12f && !def.boat) CheckRunOver();
            if (driver != null && SpeedKmh > 22f && !def.boat) WarnPedestrians();
            if (contacts != null) contacts.y = rb.position.y;
            if (OnRail) return;   // TrafficRail moves the (kinematic) car
            if (air != null)
            {
                bool can = driver != null && GameManager.I != null && GameManager.I.CanControl;
                air.Fly(Time.fixedDeltaTime, inputThrottle, inputSteer, (can && GInput.GetKey(KeyCode.Space)) || QaLift > 0f, (can && GInput.GetKey(KeyCode.LeftShift)) || QaLift < 0f);
                return;
            }
            // no more stunt-jump launches: bumps, curbs and crashes may lift a car a little, never throw it up
            if (!def.boat && !rb.isKinematic && rb.linearVelocity.y > 3f + climb && !StuntJumps.Exempt(this))
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, 3f + climb, rb.linearVelocity.z);
            float dt = Time.fixedDeltaTime;
            if (def.boat)
            {
                FixedBoat(dt);
                return;
            }
            RigidbodyConstraints hold3 = Steered ? RigidbodyConstraints.FreezeRotation : RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            if (rb.constraints != hold3) { rb.constraints = hold3; if (Steered) rb.angularVelocity = Vector3.zero; }
            FollowGround(dt);
            float forward = Vector3.Dot(rb.linearVelocity, transform.forward);
            float cheatMul = (driver != null ? Cheats.CarSpeed : 1f) * tune;
            if (flats > 0) cheatMul *= Mathf.Max(0.45f, 1f - flats * 0.14f);   // on the rims
            float maxMs = def.maxSpeed / 3.6f * cheatMul;
            float accel = def.acceleration * (driver != null ? 1f : 0.85f) * cheatMul;

            if (inputBrake > 0.1f)
            {
                Vector3 flat = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
                rb.AddForce(-flat * (rb.mass * 1.8f * inputBrake), ForceMode.Force);
            }
            else if (manual && driver != null)
            {
                int g = WheelSupport.GearNow; float way = g < 0 ? -1f : 1f, top, pull = WheelSupport.Pull(forward * way, maxMs, out top);
                bool free = g == 0 || WheelSupport.Clutch > 0.85f; Vector3 roll = Vector3.Project(rb.linearVelocity, transform.forward);
                if (pedalBrake > 0.03f) rb.AddForce(-roll * rb.mass * 1.9f * pedalBrake, ForceMode.Force);
                if (inputThrottle > 0.05f && !free)
                {
                    if (pull > 0f) rb.AddForce(transform.forward * way * accel * pull * inputThrottle * rb.mass, ForceMode.Force);
                    if (forward * way < -1f) rb.AddForce(-roll.normalized * rb.mass * Mathf.Min(9f, roll.magnitude * 2.2f), ForceMode.Force);
                }
                else rb.AddForce(-roll * rb.mass * (free ? 0.12f : 0.55f), ForceMode.Force);
                if (!free && !NitroActive && forward * way > top + 0.4f) rb.AddForce(-roll.normalized * rb.mass * Mathf.Min(5f, roll.magnitude * 1.1f), ForceMode.Force);   // too low a gear: the engine holds the car back, firmly but never like a wall
            }
            else if (inputThrottle > 0.05f)
            {
                if (forward < maxMs)
                    rb.AddForce(transform.forward * accel * inputThrottle * rb.mass, ForceMode.Force);
                if (forward < -1f)
                    rb.AddForce(-Vector3.Project(rb.linearVelocity, transform.forward) * rb.mass * 2.2f, ForceMode.Force);
            }
            else if (inputThrottle < -0.05f)
            {
                if (forward > 0.5f)
                    rb.AddForce(-Vector3.Project(rb.linearVelocity, transform.forward) * rb.mass * 1.9f * (driver != null && WheelSupport.On ? -inputThrottle : 1f), ForceMode.Force);   // a pedal brakes as hard as it is pressed
                else if (forward > -maxMs * 0.35f)
                    rb.AddForce(transform.forward * accel * 0.6f * inputThrottle * rb.mass, ForceMode.Force);
            }
            else
            {
                Vector3 flat = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
                rb.AddForce(-flat * (rb.mass * 0.55f), ForceMode.Force);
            }

            // lateral grip
            float lateral = Vector3.Dot(rb.linearVelocity, transform.right);
            // the player gets extra grip (unless on the handbrake) so cars go where they point instead of sliding out
            float gripMul = Steered && inputBrake < 0.5f ? 2.9f : 1f;
            if (WeatherSystem.I != null && !def.boat) gripMul *= 1f - WeatherSystem.I.Wet * (Steered ? 0.12f : 0.32f);   // wet roads: the tail steps out
            // winter: packed snow is slippery (traffic AI gets a milder version so it does not pile up at every corner)
            if (WeatherSystem.I != null && !def.boat) gripMul *= 1f - WeatherSystem.I.Icy * (driver != null ? 0.16f : 0.18f);
            bool sliding = driver != null && extras != null && extras.drift; if (sliding) gripMul *= Mathf.Abs(inputSteer) > 0.2f && inputThrottle > 0.1f ? 0.18f : 0.4f;   // drift set-up from the workshop
            if (flats > 0) gripMul *= Mathf.Max(0.5f, 1f - flats * 0.13f);
            rb.AddForce(-transform.right * lateral * rb.mass * (3.2f * def.handling * gripMul), ForceMode.Force);

            // downforce keeps the arcade car planted
            rb.AddForce(Vector3.down * rb.mass * 4f * (1f - onSlope), ForceMode.Force);

            // steering, scaled by speed
            float speedFactor = Mathf.Clamp01(Mathf.Abs(forward) / 7f);
            float steer = (inputSteer + flatPull * Mathf.Clamp01(Mathf.Abs(forward) / 12f)) * def.handling * 72f * speedFactor;
            if (driver != null) steer *= Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(Mathf.Abs(forward) / Mathf.Max(1f, maxMs)));   // calmer at speed
            if (sliding) steer *= 1.4f; if (driver != null) steer *= Skills.Steer;
            if (forward < -0.5f) steer = -steer;
            steerAngle = Mathf.Lerp(steerAngle, inputSteer * 28f, dt * 8f);
            float turn = (Mathf.Abs(steer) > 0.01f ? steer * dt : 0f) + WallTurn(forward, dt);
            if (turn != 0f || poseDirty) rb.MoveRotation(Quaternion.Euler(SlopePitch, rb.rotation.eulerAngles.y + turn, slopeRoll));

            // nitro pushes past the normal top speed
            if (NitroActive && forward < maxMs * 1.55f)
            {
                rb.AddForce(transform.forward * accel * 2.1f * rb.mass, ForceMode.Force);
            }

            // clamp horizontal speed
            float speedLimit = NitroActive ? maxMs * 1.45f : maxMs;
            Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            if (flatVel.magnitude > speedLimit)
            {
                Vector3 clamped = flatVel.normalized * speedLimit;
                rb.linearVelocity = new Vector3(clamped.x, rb.linearVelocity.y, clamped.z);
            }
        }

        // ---- hills: the car lies on the slope and drives along it at the same speed up and down
        /// <summary>Nose down is positive (degrees), smoothed: the camera tilts with it.</summary>
        public float SlopePitch { get; private set; }
        float slopeRoll, climb, onSlope, probeAt, planeY, gradeF, gradeR, rawPitch, rawRoll;
        bool poseDirty, planeOk;

        static bool GroundAt(Vector3 p, out float y)
        {
            RaycastHit h;
            bool ok = Physics.Raycast(p + Vector3.up * 1.1f, Vector3.down, out h, 3f, GroundMask, QueryTriggerInteraction.Ignore) && h.normal.y > 0.7f;
            y = ok ? h.point.y : 0f;
            return ok;
        }

        void FollowGround(float dt)
        {
            climb = 0f; poseDirty = false;
            if (rb.isKinematic) return;
            Vector3 vel = rb.linearVelocity;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            bool idle = driver == null && flat.sqrMagnitude < 0.1f;
            if (!idle || Time.time > probeAt)
            {
                probeAt = Time.time + UnityEngine.Random.Range(0.4f, 0.7f);
                float yaw = rb.rotation.eulerAngles.y;
                Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, r = new Vector3(f.z, 0f, -f.x), p = rb.position;
                float wz = Mathf.Max(0.5f, def.length * 0.5f - 0.7f), wx = def.width * 0.4f;
                float a, b, c, d; bool bike = def.cls == VehicleClass.Bike;
                planeOk = GroundAt(p + f * wz, out a) & GroundAt(p - f * wz, out b) & GroundAt(p + r * wx, out c) & GroundAt(p - r * wx, out d);
                if (!planeOk) a = b = c = d = p.y;
                gradeF = (a - b) / (2f * wz); gradeR = bike ? 0f : (c - d) / (2f * wx);
                planeY = (a + b) * 0.5f; bool ledge = planeOk && Mathf.Abs(planeY - (c + d) * 0.5f) > 0.22f;   // one end on a low wall: a step of half a metre is no slope
                // a wall, a crate or the edge of a ramp is no slope
                if (Mathf.Abs(gradeF) > 0.6f || Mathf.Abs(gradeR) > 0.6f || Mathf.Abs(p.y - planeY) > 0.7f || ledge) planeOk = false;
                rawPitch = planeOk ? -Mathf.Atan(gradeF) * Mathf.Rad2Deg : 0f;
                rawRoll = planeOk ? Mathf.Atan(gradeR) * Mathf.Rad2Deg : 0f;
            }
            float k = 1f - Mathf.Exp(-dt * (planeOk ? 9f : 2.5f));
            float np = Mathf.Lerp(SlopePitch, rawPitch, k), nr = Mathf.Lerp(slopeRoll, rawRoll, k);
            if (Mathf.Abs(np - rawPitch) < 0.02f) np = rawPitch;
            if (Mathf.Abs(nr - rawRoll) < 0.02f) nr = rawRoll;
            poseDirty = np != SlopePitch || nr != slopeRoll;
            SlopePitch = np; slopeRoll = nr;

            float steep = Mathf.Max(Mathf.Abs(gradeF), Mathf.Abs(gradeR));
            onSlope = planeOk && !StuntJumps.Exempt(this) ? Mathf.Clamp01((steep - 0.012f) / 0.03f) : 0f;
            bool hills = rb.position.z < -3000f || !idle && !StuntJumps.Exempt(this);      // the car always glides on the height under its wheels (first Ortaköy, 7.9 everywhere): a kerb is no step
            if (hills && planeOk) onSlope = 1f;
            if (onSlope <= 0f) return;
            // the slope carries the car: no gravity along it, the height simply follows the ground under the wheels
            rb.AddForce(-Physics.gravity * rb.mass * onSlope, ForceMode.Force);
            if (idle) { rb.linearVelocity = new Vector3(0f, Mathf.Clamp((planeY - rb.position.y) * 4f, -1.5f, 1.5f) * onSlope, 0f); return; }
            Vector3 fw = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f) * Vector3.forward, rt = new Vector3(fw.z, 0f, -fw.x);
            float vy = Vector3.Dot(flat, fw) * gradeF + Vector3.Dot(flat, rt) * gradeR + Mathf.Clamp((planeY + (hills ? 0.015f : 0f) - rb.position.y) * (hills ? 7f : 8f), -2.5f, 2.5f);
            climb = Mathf.Max(0f, vy);
            vel.y = Mathf.Lerp(vel.y, vy, onSlope);
            rb.linearVelocity = vel;
        }

        void FixedBoat(float dt)
        {
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            // buoyancy spring on the vertical axis only (the old version damped the whole velocity, capping every boat at ~13 km/h)
            rb.AddForce(Vector3.up * ((Swimmers.SeaTop + 0.3f - transform.position.y) * 9f - rb.linearVelocity.y * 2f), ForceMode.Acceleration);

            // a boat cannot sail onto the beach: land under the hull (anything but the pier deck) stops it dead
            RaycastHit shore;
            if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down, out shore, 6f,
                    ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)
                && shore.collider.name != "PierDeck" && shore.point.y > Swimmers.SeaTop + 0.03f)
            {
                Vector3 flatV = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                rb.AddForce(-flatV * 3f, ForceMode.Acceleration);
                if (flatV.sqrMagnitude > 0.25f) rb.AddForce(-flatV.normalized * 6f, ForceMode.Acceleration);
                if (Vector3.Dot(transform.forward, flatV) > 0f && inputThrottle > 0f) inputThrottle = 0f;
            }
            float forward = Vector3.Dot(rb.linearVelocity, transform.forward);
            float maxMs = def.maxSpeed / 3.6f;
            if (inputThrottle > 0.05f && forward < maxMs)
                rb.AddForce(transform.forward * def.acceleration * inputThrottle * 0.8f, ForceMode.Acceleration);
            else if (inputThrottle < -0.05f)
                rb.AddForce(transform.forward * def.acceleration * inputThrottle * 0.4f, ForceMode.Acceleration);
            float lateral = Vector3.Dot(rb.linearVelocity, transform.right);
            rb.AddForce(-transform.right * lateral * 1.5f, ForceMode.Acceleration);
            float steer = inputSteer * def.handling * 55f * Mathf.Clamp01(Mathf.Abs(forward) / 5f);
            if (Mathf.Abs(steer) > 0.01f)
            {
                Quaternion rot = rb.rotation * Quaternion.Euler(0, steer * dt, 0);
                rb.MoveRotation(Quaternion.Euler(0, rot.eulerAngles.y, 0));
            }
            Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z);
            if (flatVel.magnitude > maxMs) rb.linearVelocity = new Vector3(flatVel.normalized.x * maxMs, rb.linearVelocity.y, flatVel.normalized.z * maxMs);
        }

        void UpdateWheels(float dt)
        {
            // integrate the wheel angle (v / r rad/s); the old code assigned a per-frame delta so wheels never visibly rolled
            float signedSpeed = OnRail ? Rail.Speed : Vector3.Dot(rb.linearVelocity, transform.forward);
            wheelAngle = Mathf.Repeat(wheelAngle + signedSpeed / 0.34f * Mathf.Rad2Deg * dt, 360f);
            for (int i = 0; i < wheels.Count; i++)
            {
                WheelVisual w = wheels[i];
                if (w.pivot == null) continue;
                if (w.front) w.pivot.localRotation = Quaternion.Euler(0, steerAngle, 0);
                if (w.spin != null) w.spin.localRotation = Quaternion.Euler(wheelAngle, 0, 90f);
            }
        }

        void UpdateLights(float dt)
        {
            if (body != null)
            {
                float fwd = rb != null && !OnRail ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;
                body.Tick(steerAngle, IsAlive && (inputBrake > 0.1f || inputThrottle < -0.1f && fwd > 1f), Mathf.Max(0f, fwd), dt);
            }
            if (def.siren)
            {
                sirenOn = (isAI || driver != null) && (GameManager.I == null || GameManager.I.Wanted > 0 || driver != null);
                sirenTimer += dt;
                bool red = sirenTimer % 0.6f < 0.3f;
                if (sirenA == null) { sirenA = FindDeep(transform, "SirenRed"); sirenB = FindDeep(transform, "SirenBlue"); }
                Transform lightA = sirenA, lightB = sirenB;
                if (lightA != null) lightA.gameObject.SetActive(sirenOn && red);
                if (lightB != null) lightB.gameObject.SetActive(sirenOn && !red);
            }
        }

        private Transform sirenA, sirenB;
        internal static Transform FindDeep(Transform t, string n)
        {
            Transform f = t.Find(n);
            if (f != null) return f;
            for (int i = 0; i < t.childCount; i++) { f = FindDeep(t.GetChild(i), n); if (f != null) return f; }
            return null;
        }

        private Light headlight;

        /// <summary>The player's car lights the road at night (the boxy cars only had emissive lamp meshes).</summary>
        void UpdateHeadlights()
        {
            bool want = driver != null && !def.boat && GameManager.I != null && GameManager.I.DayNight != null
                        && GameManager.I.DayNight.NightAmount > 0.35f;
            if (want && headlight == null)
            {
                GameObject go = new GameObject("Headlights");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, def.height * 0.45f, def.length * 0.5f);
                go.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
                headlight = go.AddComponent<Light>();
                headlight.type = LightType.Spot;
                headlight.range = 60f;
                headlight.spotAngle = 75f;
                headlight.innerSpotAngle = 38f;
                headlight.intensity = 14f;
                headlight.color = new Color(1f, 0.95f, 0.82f);
                headlight.shadows = LightShadows.None;
            }
            int dead = body != null ? body.LampsOut : 0; if (dead >= 2) want = false;
            if (headlight != null && headlight.enabled != want) headlight.enabled = want;
            if (headlight != null && want) { bool hi = CarMore.High; headlight.intensity = (dead == 1 ? 6f : 14f) * (hi ? 2.1f : 1f); headlight.range = hi ? 115f : 60f; headlight.innerSpotAngle = hi ? 22f : 38f; headlight.spotAngle = hi ? 58f : 75f; }
        }

        public void Horn()
        {
            if (driver != null) Pedestrian.OnHorn(transform.position); if (CarMore.Horn(this)) return;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, transform.position, 0.8f, def != null && def.cls == VehicleClass.Bike ? 1.35f : def != null && def.cls == VehicleClass.Truck ? 0.7f : 1f);
        }

        public void Radio(int dir)
        {
            if (driver == null || AudioManager.I == null) return;
            System.Collections.Generic.List<int> all = AudioManager.Stations; int at = all.IndexOf(AudioManager.I.CurrentStation), next = all[at < 0 ? (dir > 0 ? 0 : all.Count - 1) : (at + dir + all.Count) % all.Count];
            AudioManager.I.PlaySfx2D(Sfx.RadioTune, 0.5f);
            AudioManager.I.ChooseStation(next);
            if (GameManager.I != null) GameManager.I.Notify(AudioManager.StationNames[next] + " · " + AudioManager.StationGenres[next], AudioManager.StationColors[next]);
        }

        /// <summary>Convenience overload for area/explosion damage without a hit normal.</summary>
        public void TakeDamage(float amount)
        {
            TakeDamage(amount, transform.position + Vector3.up * 0.8f, Vector3.up, false, null);
        }

        // ---- GTA-style damage: dents → engine smoke → fire → explosion (with time to bail out)
        public bool Burning { get { return burning; } }
        private bool burning;
        private float burnTimer;
        private ParticleSystem smokeFx, fireFx;
        public const float BurnTime = 9f;

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (!IsAlive || exploded) return;
            if (OnRail) Rail.Release();   // shot / caught in a blast: the driver loses it
            if (Cheats.GodCar && driver != null) return;
            if (health < 40f && UnityEngine.Random.value < 0.5f)
            {
                VFX.Impact(point, normal, new Color(1f, 0.5f, 0.15f));
            }
            // a big blast (rocket, grenade, another car exploding right next to it) still blows it up on the spot
            if (amount >= 70f && health - amount <= 0f) { health = 0f; Explode(); return; }
            health -= amount;
            if (health <= 1f)
            {
                // anything else only sets it on fire: it explodes a few seconds later
                health = 1f;
                if (!burning) StartBurning();
                else burnTimer = Mathf.Min(burnTimer, BurnTime * 0.5f);   // shooting a burning car speeds it up
            }
        }

        // ---- visible body damage: crashes push the panels near the hit point in (fixed again by a repair)
        private List<MeshFilter> dentParts;
        private List<Vector3[]> dentBase, dentCur, dentNorm;

        void InitDents()
        {
            dentParts = new List<MeshFilter>();
            dentBase = new List<Vector3[]>();
            dentCur = new List<Vector3[]>();
            dentNorm = new List<Vector3[]>();
            MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (IsWheelPart(mf.transform) || mf.name == "BulletHole" || mf.name.StartsWith("Crew")) continue;
                Mesh m = mf.mesh;   // per-car copy
                Vector3[] v = m.vertices;
                dentParts.Add(mf);
                dentBase.Add((Vector3[])v.Clone());
                dentCur.Add(v);
                dentNorm.Add(m.normals);
            }
        }

        bool IsWheelPart(Transform t)
        {
            for (Transform p = t; p != null && p != transform; p = p.parent)
                if (p.name.StartsWith("Wheel") || p.name == "Hub") return true;
            return false;
        }

        float lastDebris;
        /// <summary>Hard crashes throw off bits of body panel and a spray of glass that tumble and fade.</summary>
        void CrashDebris(Vector3 point, Vector3 normal, float impact)
        {
            if (Time.time - lastDebris < 0.8f) return;
            lastDebris = Time.time;
            if (GameManager.I != null && GameManager.I.Player != null && (point - GameManager.I.Player.transform.position).sqrMagnitude > 90f * 90f) return;
            Material panelMat = CarModels.Paint(def != null ? PaintColor : Color.gray);
            int panels = Mathf.Clamp(Mathf.RoundToInt((impact - 15f) / 6f), 1, 4), glass = body != null ? 0 : Mathf.Clamp(Mathf.RoundToInt(impact / 3f), 4, 14);   // own models shed their real panes
            for (int i = 0; i < panels + glass; i++)
            {
                bool isGlass = i >= panels;
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = isGlass ? "Glass" : "Panel";
                g.transform.position = point + UnityEngine.Random.insideUnitSphere * 0.4f + normal * 0.2f;
                g.transform.rotation = UnityEngine.Random.rotation;
                g.transform.localScale = isGlass ? new Vector3(0.09f, 0.02f, 0.07f) * UnityEngine.Random.Range(0.7f, 1.6f) : new Vector3(UnityEngine.Random.Range(0.3f, 0.7f), 0.04f, UnityEngine.Random.Range(0.2f, 0.5f));
                Renderer r = g.GetComponent<Renderer>();
                r.sharedMaterial = isGlass ? GlassBurst.Shard : panelMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Rigidbody rbd = g.AddComponent<Rigidbody>();
                rbd.mass = isGlass ? 0.05f : 2f;
                rbd.linearVelocity = (rb != null ? rb.linearVelocity * 0.5f : Vector3.zero) + (normal + Vector3.up * 0.8f + UnityEngine.Random.insideUnitSphere * 0.6f) * UnityEngine.Random.Range(2f, 5.5f);
                rbd.angularVelocity = UnityEngine.Random.insideUnitSphere * 12f;
                Collider col = g.GetComponent<Collider>();
                foreach (Collider mine in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, mine);
                Destroy(g, isGlass ? UnityEngine.Random.Range(6f, 10f) : UnityEngine.Random.Range(14f, 20f));
            }
        }

        void Dent(Vector3 worldPoint, float amount, float radius = 1.5f)
        {
            if (amount <= 0.005f) return;
            if (dentParts == null) InitDents();
            const float maxOffset = 0.38f;
            Vector3 center = transform.TransformPoint(new Vector3(0f, 0.9f, 0f));
            for (int p = 0; p < dentParts.Count; p++)
            {
                MeshFilter mf = dentParts[p];
                if (mf == null) continue;
                Renderer near = mf.GetComponent<Renderer>(); if (near != null && near.bounds.SqrDistance(worldPoint) > radius * radius) continue;
                Transform t = mf.transform;
                Vector3[] cur = dentCur[p], bas = dentBase[p];
                bool changed = false;
                for (int i = 0; i < cur.Length; i++)
                {
                    Vector3 w = t.TransformPoint(cur[i]);
                    float d = Vector3.Distance(w, worldPoint);
                    if (d > radius) continue;
                    Vector3 dir = center - w; dir.y *= 0.35f;
                    if (dir.sqrMagnitude < 0.0001f) continue;
                    Vector3 nw = w + dir.normalized * amount * (1f - d / radius);
                    if (body != null)
                    {
                        // our own models fold like sheet metal instead of sinking in evenly
                        Vector3 fp = bas[i] * 3.2f;
                        nw += t.TransformDirection(new Vector3(Mathf.PerlinNoise(fp.z + 9f, fp.y + 3f) - 0.5f, Mathf.PerlinNoise(fp.x + 7f, fp.z + 31f) - 0.5f, Mathf.PerlinNoise(fp.y + 17f, fp.x + 5f) - 0.5f)) * amount * (1f - d / radius) * 0.5f;
                    }
                    Vector3 bw = t.TransformPoint(bas[i]);
                    Vector3 off = nw - bw;
                    if (off.magnitude > maxOffset) nw = bw + off.normalized * maxOffset;
                    cur[i] = t.InverseTransformPoint(nw);
                    changed = true;
                }
                if (changed)
                {
                    Mesh m = mf.mesh;
                    m.vertices = cur;
                    m.RecalculateNormals();
                    Vector3[] keep = dentNorm[p];
                    if (keep != null && keep.Length == cur.Length)
                    {
                        // where nothing moved the smooth original shading stays
                        Vector3[] now = m.normals;
                        for (int i = 0; i < cur.Length; i++) { float moved = (cur[i] - bas[i]).sqrMagnitude; if (moved < 0.0009f) now[i] = Vector3.Lerp(keep[i], now[i], moved / 0.0009f); }
                        m.normals = now;
                    }
                    m.RecalculateBounds();
                }
            }
        }

        void ClearDents()
        {
            if (dentParts == null) return;
            for (int p = 0; p < dentParts.Count; p++)
            {
                if (dentParts[p] == null) continue;
                Vector3[] fresh = (Vector3[])dentBase[p].Clone();
                dentCur[p] = fresh;
                Mesh m = dentParts[p].mesh;
                m.vertices = fresh;
                if (dentNorm[p] != null && dentNorm[p].Length == fresh.Length) m.normals = dentNorm[p]; else m.RecalculateNormals();
                m.RecalculateBounds();
            }
        }

        void StartBurning()
        {
            burning = true;
            burnTimer = BurnTime;
            if (fireFx == null)
                fireFx = VFX.Emitter(transform, new Vector3(0f, 1.1f, 1.4f), new Color(1f, 0.85f, 0.3f), new Color(1f, 0.25f, 0.05f), 38f, 0.9f, 2.4f, 0.7f);
            if (driver != null && GameManager.I != null)
                GameManager.I.Notify("ARAÇ ALEV ALDI!  Hemen in!", UITheme.Bad);
        }

        /// <summary>Engine smoke below 35 %, fire countdown at the end.</summary>
        void TickDamageFx(float dt)
        {
            float pct = maxHealth > 0f ? health / maxHealth : 1f;
            bool smoke = pct < 0.35f && !exploded;
            if (smoke && smokeFx == null)
                smokeFx = VFX.Emitter(transform, new Vector3(0f, 1.0f, 1.3f), new Color(0.16f, 0.16f, 0.16f), new Color(0.32f, 0.3f, 0.3f), 14f, 0.8f, 1.6f, 1.6f);
            else if (!smoke && smokeFx != null) { Destroy(smokeFx.gameObject); smokeFx = null; }
            if (smokeFx != null)
            {
                var em = smokeFx.emission;
                em.rateOverTime = Mathf.Lerp(28f, 6f, pct / 0.35f);   // the worse it is, the thicker the smoke
            }

            if (!burning) return;
            burnTimer -= dt;
            if (driver != null && Mathf.Repeat(burnTimer, 1f) > 1f - dt && burnTimer > 0f && AudioManager.I != null)
                AudioManager.I.PlaySfx2D(Sfx.Whiz, 0.25f, 0.5f);      // crackle tick while the countdown runs
            if (burnTimer <= 0f) { health = 0f; Explode(); }
        }

        static readonly bool QaCrash = System.Environment.CommandLine.Contains("-vcCrashLog");
        void OnCollisionEnter(Collision c)
        {
            if (!IsAlive || exploded) return;
            if (OnRail)
            {
                // rammed by the player / a chasing car: become a real physics car and take the hit
                Vehicle hitter = c.collider.GetComponentInParent<Vehicle>();
                bool byPlayer = c.collider.GetComponentInParent<PlayerController>() != null;
                if (byPlayer || (hitter != null && !hitter.OnRail))
                {
                    Rail.Release();
                    if (hitter != null && hitter.rb != null)
                        rb.linearVelocity += Vector3.ProjectOnPlane(hitter.rb.linearVelocity, Vector3.up) * Mathf.Clamp01(hitter.rb.mass / (hitter.rb.mass + rb.mass)) * 0.9f;
                }
                else return;
            }
            if (c.rigidbody != null && c.rigidbody.mass < 300f && c.rigidbody.GetComponentInParent<Vehicle>() == null) return;
            // street furniture: a hard enough hit knocks it over and the car ploughs on with most of its speed
            BreakableProp bp = c.collider.GetComponentInParent<BreakableProp>();
            if (bp != null && bp.HitByVehicle(this, preCollisionVel))
            {
                float keep = Mathf.Clamp(0.92f - def.mass * 0.00004f, 0.7f, 0.9f);
                rb.linearVelocity = new Vector3(preCollisionVel.x * keep, rb.linearVelocity.y, preCollisionVel.z * keep);
                return;
            }
            // Only the speed INTO the thing counts. Rolling onto the next piece of road at 100 km/h used to be booked as a 100 km/h crash.
            float impact = 0f;
            for (int i = 0; i < c.contactCount; i++)
            {
                if (contacts != null && c.rigidbody == null && c.GetContact(i).point.y < contacts.y + CarContacts.Step) continue;   // a kerb is no crash
                Vector3 cn = c.GetContact(i).normal; float into = Mathf.Abs(Vector3.Dot(c.relativeVelocity, cn)); if (cn.y > 0.6f && air != null && NomiAir.Liner(def.id)) into = Mathf.Abs(c.relativeVelocity.y);   // a wing rolling at 300 km/h: only the drop counts
                if (cn.y > 0.6f && into < (air != null && NomiAir.Liner(def.id) ? 24f : 14f)) continue;     // the ground under the wheels
                impact = Mathf.Max(impact, into);
            }
            if (c.contactCount == 0 || impact <= 0f || (CarContacts.IsGround(c.collider) && Mathf.Abs(c.relativeVelocity.y) < 14f)) return;
            if (air != null && !NomiAir.Liner(def.id)) impact = c.relativeVelocity.magnitude;
            if (QaCrash && driver != null) Debug.Log("[QA crash] " + impact.ToString("0.0") + " " + c.collider.name + " at " + (c.GetContact(0).point - OrtakoyMap.Offset) + " n=" + c.GetContact(0).normal);
            // flying into something at speed is the end of an aircraft
            if (air != null && driver != null && impact > 26f && c.collider.name != "Edge") { TakeDamage(9999f, c.GetContact(0).point, c.GetContact(0).normal, false, null); return; }
            if (impact > 3f && GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle == this)
                PadSupport.Rumble(Mathf.Clamp01(impact / 25f), Mathf.Clamp01(impact / 40f), 0.12f + Mathf.Clamp01(impact / 30f) * 0.3f);
            if (loose && impact > 6f && (c.collider.GetComponentInParent<Vehicle>() == null || impact > 11f)) { if (QaCrash) Debug.Log("[QA crew] CRASHED impact=" + impact.ToString("0.0") + " into " + c.collider.name); EndLoose(true); }
            if (body != null && air == null && impact > 2.5f && !(Cheats.GodCar && driver != null)) for (int i = 0; i < Mathf.Min(4, c.contactCount); i++) if (c.GetContact(i).normal.y < 0.6f) body.HitParts(c.GetContact(i).point, impact, preCollisionVel);
            if (extras != null && impact > 3f) extras.Bump(impact);
            if (impact < 9f) return;   // parking bumps, curbs, scraping walls under ~32 km/h: no damage at all

            if (Time.time - lastCollisionTime < 0.5f) return;
            lastCollisionTime = Time.time;

            // GTA feel (in % of the car's health): a 100 km/h head-on costs ~7 %, a 50 km/h fender bender ~1 %,
            // so a car survives 15+ real crashes before it starts smoking badly
            if (CrashGlassAndThrow(impact, c)) return;
            float dmg = Mathf.Pow(impact - 9f, 1.2f) * 0.22f;
            if (def != null && (def.cls == VehicleClass.Truck || def.cls == VehicleClass.Emergency)) dmg *= 0.6f;
            dmg = Mathf.Min(8f, dmg) * (maxHealth / 100f);
            Vehicle otherV = c.collider.GetComponentInParent<Vehicle>();
            if (driver == null && otherV != null && otherV.driver == null) dmg *= 0.15f;   // traffic bumping into traffic should not blow up the street
            if (driver == null && otherV == null) dmg *= 0.5f;                            // AI cars hitting walls
            // crashes alone never blow a car up: at worst they leave it smoking on 5 %
            dmg = Mathf.Min(dmg, Mathf.Max(0f, health - maxHealth * 0.05f));
            ContactPoint cp = c.GetContact(0);
            // the body still crumples even when the damage was capped
            if (def != null && !def.boat) Dent(cp.point, Mathf.Min(0.24f, (impact - 9f) * 0.012f));
            if (def != null && !def.boat && impact > 17f) CrashDebris(cp.point, cp.normal, impact);
            if (dmg <= 0.05f) return;
            TakeDamage(dmg, cp.point, cp.normal, false, null);
            VFX.Impact(cp.point, cp.normal, new Color(1f, 0.85f, 0.5f));
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx(Sfx.CarCrash, cp.point, Mathf.Clamp01(impact / 22f) * 0.9f + 0.1f, Mathf.Lerp(1.15f, 0.85f, Mathf.Clamp01(impact / 30f)));
                if (impact > 14f) AudioManager.I.PlaySfx(Sfx.GlassBreak, cp.point, 0.5f);
            }
            if (driver != null && CameraRig.Instance != null) CameraRig.Instance.Shake(Mathf.Clamp01(impact / 30f) * 0.6f);
            Vehicle other = c.collider.GetComponentInParent<Vehicle>();
            if (other != null && driver != null && other.isAI && impact > 9f && GameManager.I != null && other.def != null && other.def.cls == VehicleClass.Emergency)
                GameManager.I.ReportCrime(1, "Polis aracına çarptın!");
        }

        // ---- glass and being thrown out
        float crashWear; int oldGlass;   // oldGlass: cars without separate panes still remember their windscreen (0 whole, 1 cracked, 2 gone)
        bool WindscreenGone { get { return body != null && body.HasWindscreen ? body.WindscreenGone : oldGlass >= 2; } }

        /// <summary>
        /// Cars: the first crashes crack and break the glass; only when the windscreen is already gone AND the car is badly
        /// battered does the next fast crash throw the driver out. Bikes have no glass: any fast crash throws the rider.
        /// </summary>
        bool CrashGlassAndThrow(float impact, Collision c)
        {
            if (def == null || def.boat || air != null || def.id == "tank") return false;
            if (Cheats.GodCar && driver != null) return false;
            ContactPoint cp = c.GetContact(0); Vector3 before = preCollisionVel; GameManager g = GameManager.I;
            bool open = def.cls == VehicleClass.Bike || def.id == "kart", canFly = driver != null && g != null && g.Phase == GamePhase.Playing && !g.InCutscene && !g.OnlineMode;
            if (open)
            {
                if (!canFly || impact < (def.id == "kart" ? 15f : 12f)) return false;
                Dent(cp.point, Mathf.Min(0.24f, (impact - 9f) * 0.012f));
                health = Mathf.Max(maxHealth * 0.05f, health - Mathf.Min(8f, (impact - 9f) * 0.4f));
                ThrowDriver(before, impact, Mathf.Clamp((impact - 9f) * 1.7f, 5f, 60f), cp);
                return true;
            }
            bool wasGone = WindscreenGone; float wear = crashWear;
            crashWear += Mathf.Min(0.45f, (impact - 9f) / 25f);
            bool broke = body != null && body.HitGlass(cp.point, impact, before);
            if ((body == null || !body.HasWindscreen) && impact > 11f) { int was = oldGlass; oldGlass = Mathf.Min(2, oldGlass + (impact > 19f ? 2 : 1)); broke = was < 2 && oldGlass == 2; }
            if (broke && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, transform.position + Vector3.up, 0.9f);
            if (body != null && transform.InverseTransformPoint(cp.point).z > 0.9f && (crashWear > 0.9f || impact > 24f)) body.PopHood();
            if (QaCrash && driver != null) Debug.Log("[QA crash] impact=" + impact.ToString("0.0") + " wear=" + crashWear.ToString("0.00") + " wasGone=" + wasGone + " hp=" + health.ToString("0") + " " + (body != null ? body.GlassState : "old=" + oldGlass));
            if (broke && driver != null && g != null && !wasGone && WindscreenGone) g.TipOnce("cam", "Ön cam gitti! Araba bu haldeyken hızlı çarparsan dışarı fırlarsın. Tamir olunca cam da düzelir.", "Ön cam gitti! Araba bu haldeyken hızlı çarparsan dışarı fırlarsın.");
            if (!canFly || !wasGone || impact < 14f || (wear < 0.7f && health > maxHealth * 0.5f)) return false;
            Dent(cp.point, Mathf.Min(0.24f, (impact - 9f) * 0.012f));
            health = Mathf.Max(maxHealth * 0.05f, health - 8f);
            ThrowDriver(before, impact, Mathf.Clamp(12f + (impact - 14f) * 1.6f, 12f, 60f), cp);
            return true;
        }

        void ThrowDriver(Vector3 before, float impact, float hurt, ContactPoint cp)
        {
            PlayerController p = driver; if (p == null) return;
            VFX.Impact(cp.point, cp.normal, new Color(1f, 0.85f, 0.5f));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, cp.point, 1f, 0.9f);
            if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.7f);
            PadSupport.Rumble(1f, 1f, 0.5f);
            Vector3 dir = before; dir.y = 0f; float sp = dir.magnitude; if (sp < 3f) { dir = -cp.normal; dir.y = 0f; sp = impact; }
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
            // a wall right ahead: no flight through it, up and against it. Over another car or a low barrier the body keeps flying.
            RaycastHit h;
            bool wall = Physics.Raycast(transform.position + Vector3.up * 1.9f, dir, out h, def.length * 0.5f + 3f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore);
            Vector3 v = wall ? dir * Mathf.Min(sp * 0.35f, 7f) + Vector3.up * 3.6f : dir * Mathf.Min(sp * 0.78f, 24f) + Vector3.up * Mathf.Clamp(2.4f + sp * 0.09f, 2.4f, 5.5f);
            if (QaCrash) Debug.Log("[QA crash] THROWN impact=" + impact.ToString("0.0") + " hurt=" + hurt.ToString("0") + " wall=" + wall + " v=" + v);
            p.ThrownFrom(this, v, hurt);
        }

        void Explode()
        {
            if (exploded) return;
            exploded = true;
            health = 0f; Garage.OnWrecked(this);
            burning = false;
            if (smokeFx != null) { Destroy(smokeFx.gameObject); smokeFx = null; }
            if (fireFx != null)
            {
                // the wreck keeps burning a while
                var em = fireFx.emission; em.rateOverTime = 18f;
                Destroy(fireFx.gameObject, 12f); fireFx = null;
            }
            if (rider != null) { Destroy(rider.gameObject); rider = null; }
            Vector3 p = transform.position;
            bool hadDriver = driver != null;
            if (hadDriver)
            {
                PlayerController pdr = driver;
                driver = null;
                pdr.ForceExitVehicle();
                // thrown clear of the wreck, hurt but never killed outright (the blast used to add ~140 damage on top of this)
                if (GameManager.I != null) GameManager.I.DamagePlayer(Mathf.Min(35f, Mathf.Max(0f, GameManager.I.Health - 12f)), "kaza");
            }
            VFX.Explosion(p, 8f, 110f, !hadDriver);
            if (AudioManager.I != null && driver == null) AudioManager.I.SetEngine(false, 0f);
            // leave a charred wreck instead of making the car vanish
            Material char1 = MaterialLibrary.Cloth(new Color(0.045f, 0.04f, 0.04f));
            Renderer[] rs = GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++) rs[i].sharedMaterial = char1;
            if (body != null) body.Burn();
            loose = false; wrecked = true; if (crew != null) crew.Burn();
            if (nitroVisual != null) nitroVisual.SetActive(false);
            if (rb != null) rb.AddForce(Vector3.up * rb.mass * 3.2f, ForceMode.Impulse);
            All.Remove(this);
            Destroy(gameObject, 25f);
        }

        public void Repair(float amount)
        {
            if (exploded) return;   // a wreck cannot be repaired
            health = Mathf.Min(maxHealth, health + amount);
            if (health >= maxHealth - 0.5f)
            {
                ClearDents();   // a full repair also straightens the body
                FixTyres(); foreach (GameObject g in holes) if (g != null) Destroy(g); holes.Clear();
                crashWear = 0f; oldGlass = 0; if (body != null) body.Fix(); if (extras != null) extras.Mended();
            }
            if (health > maxHealth * 0.1f && burning)
            {
                burning = false;
                if (fireFx != null) { Destroy(fireFx.gameObject); fireFx = null; }
            }
        }

        void OnDestroy()
        {
            CarContacts.RemoveCar(contacts); contacts = null;
            All.Remove(this);
            if (dentParts != null)
                for (int p = 0; p < dentParts.Count; p++)
                    if (dentParts[p] != null && dentParts[p].sharedMesh != null) Destroy(dentParts[p].sharedMesh);   // the per-car mesh copies
            if (driver != null && GameManager.I != null && GameManager.I.Player == driver)
            {
                driver.CurrentVehicle = null;
                if (AudioManager.I != null) AudioManager.I.SetEngine(false, 0f);
            }
        }
    }

    public static class VehicleFactory
    {
        public static Vehicle Spawn(string id, Vector3 pos, float yaw, bool parked = false, bool ai = false)
        {
            VehicleDef def = GameData.Vehicle(id);
            if (def == null && id != null && id.StartsWith("mod:")) def = GameData.Vehicle("sedan");   // a saved mod car whose mod is switched off
            if (def == null) return null;
            GameObject root = new GameObject("Vehicle_" + id);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            BuildVisual(root.transform, def);
            ModelLibrary.DressVehicle(root.transform, def);   // real 3D model up close, boxes far away
            Vehicle v = root.AddComponent<Vehicle>();
            v.Initialize(def, ai, parked);
            VehicleWheelHolder holder = root.GetComponent<VehicleWheelHolder>();
            if (holder != null) v.RegisterWheels(holder.Wheels);
            if (ai && !parked && def.cls == VehicleClass.Bike && !def.boat) v.AddRider();
            if (Aircraft.Is(id)) Aircraft.Attach(v); else BodyLean.Attach(v);
            return v;
        }

        public static void BuildVisual(Transform root, VehicleDef def)
        {
            if (SmallRides.Build(root, def) || Caravan.Build(root, def) || Tractor.Build(root, def)) return;
            if (NomiCity.BusId(def.id)) { NomiCity.BusLook(root, def.id); return; }
            if (Mods.BuildCar(root, def)) return;
            if (CarBody.TryBuild(root, def) != null) return;   // our own model
            float w = def.width, h = def.height, l = def.length;
            Material paint = MaterialLibrary.CarPaint(def.color);
            Material dark = MaterialLibrary.DarkGlass;
            Material black = MaterialLibrary.Plastic;
            Material metal = MaterialLibrary.Metal;
            List<WheelVisual> wheels = new List<WheelVisual>();

            if (def.boat)
            {
                MeshFactory.Box(root, "Hull", new Vector3(0, 0.5f, 0), new Vector3(w, 0.7f, l), paint);
                MeshFactory.Box(root, "Hull2", new Vector3(0, 0.9f, 0.1f), new Vector3(w * 0.9f, 0.3f, l * 0.85f), paint);
                MeshFactory.Box(root, "Cabin", new Vector3(0, 1.25f, -0.3f), new Vector3(w * 0.72f, 0.6f, l * 0.35f), dark);
                MeshFactory.Box(root, "Windshield", new Vector3(0, 1.3f, 0.45f), new Vector3(w * 0.68f, 0.5f, 0.1f), dark);
                MeshFactory.Box(root, "Bow", new Vector3(0, 0.75f, l * 0.5f), new Vector3(w * 0.55f, 0.45f, 1.2f), paint);
                MeshFactory.Box(root, "Stripe", new Vector3(0, 0.65f, 0), new Vector3(w + 0.02f, 0.12f, l * 0.8f), MaterialLibrary.Neon(new Color(0.1f, 0.8f, 1f)));
                if (def.id == "yacht")
                {
                    MeshFactory.Box(root, "UpperDeck", new Vector3(0, 1.7f, -l * 0.08f), new Vector3(w * 0.8f, 0.9f, l * 0.5f), paint);
                    MeshFactory.Box(root, "Bridge", new Vector3(0, 2.45f, -l * 0.02f), new Vector3(w * 0.6f, 0.8f, l * 0.2f), dark);
                    MeshFactory.Box(root, "SunDeck", new Vector3(0, 2.9f, -l * 0.2f), new Vector3(w * 0.7f, 0.12f, l * 0.2f), MaterialLibrary.Wood);
                    MeshFactory.Box(root, "RearDeck", new Vector3(0, 1.1f, -l * 0.42f), new Vector3(w * 0.85f, 0.14f, l * 0.14f), MaterialLibrary.Wood);
                    MeshFactory.Cylinder(root, "Mast", new Vector3(0, 3.7f, -l * 0.02f), 0.07f, 1.8f, metal, 6);
                    MeshFactory.Box(root, "YachtStripe", new Vector3(0, 1.05f, 0), new Vector3(w + 0.03f, 0.18f, l * 0.9f), MaterialLibrary.Cloth(new Color(0.1f, 0.2f, 0.5f)));
                }
                VehicleWheelHolder bh = root.gameObject.AddComponent<VehicleWheelHolder>();
                bh.Wheels = wheels;
                return;
            }

            if (Aircraft.Is(def.id)) { Aircraft.BuildVisual(root, def); return; }

            if (def.id == "tank")
            {
                Material olive = MaterialLibrary.CarPaint(def.color);
                MeshFactory.Box(root, "Hull", new Vector3(0, 0.85f, 0), new Vector3(w * 0.9f, 0.95f, l), olive);
                MeshFactory.Box(root, "Glacis", new Vector3(0, 1.0f, l * 0.42f), new Vector3(w * 0.84f, 0.5f, 1.3f), olive);
                MeshFactory.Box(root, "TrackL", new Vector3(-w * 0.5f + 0.25f, 0.55f, 0), new Vector3(0.7f, 1.1f, l * 1.04f), black);
                MeshFactory.Box(root, "TrackR", new Vector3(w * 0.5f - 0.25f, 0.55f, 0), new Vector3(0.7f, 1.1f, l * 1.04f), black);
                MeshFactory.Box(root, "Turret", new Vector3(0, 1.65f, -0.2f), new Vector3(w * 0.62f, 0.8f, 2.8f), olive);
                MeshFactory.Cylinder(root, "Barrel", new Vector3(0, 1.7f, 2.4f), 0.14f, 3.6f, metal, 8).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MeshFactory.Box(root, "Hatch", new Vector3(0.5f, 2.1f, -0.7f), new Vector3(0.7f, 0.15f, 0.7f), metal);
                MeshFactory.Box(root, "SirenBar", new Vector3(0, 2.25f, -1.1f), new Vector3(0.9f, 0.14f, 0.3f), MaterialLibrary.LampBlue);
                MeshFactory.Box(root, "Marking", new Vector3(0, 1.4f, l * 0.5f + 0.01f), new Vector3(w * 0.5f, 0.2f, 0.04f), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.92f)));
                VehicleWheelHolder th = root.gameObject.AddComponent<VehicleWheelHolder>();
                th.Wheels = wheels;
                return;
            }

            if (def.cls == VehicleClass.Bike)
            {
                MeshFactory.Box(root, "Frame", new Vector3(0, 0.55f, 0), new Vector3(w * 0.55f, h * 0.5f, l * 0.8f), paint);
                MeshFactory.Box(root, "Seat", new Vector3(0, 0.83f, -0.15f), new Vector3(w * 0.5f, 0.14f, 0.7f), black);
                MeshFactory.Box(root, "Tank", new Vector3(0, 0.86f, 0.25f), new Vector3(w * 0.45f, 0.22f, 0.55f), paint);
                MeshFactory.Cylinder(root, "Handle", new Vector3(0, 1.05f, 0.75f), 0.035f, w * 0.8f, metal, 6).transform.localRotation = Quaternion.Euler(0, 0, 90);
                AddWheel(root, new Vector3(0, 0.34f, l * 0.5f - 0.35f), 0.34f, 0.18f, true, wheels);
                AddWheel(root, new Vector3(0, 0.34f, -l * 0.5f + 0.35f), 0.34f, 0.18f, false, wheels);
                MeshFactory.Box(root, "Headlight", new Vector3(0, 0.95f, 0.98f), new Vector3(0.18f, 0.14f, 0.08f), MaterialLibrary.LampWhite);
                MeshFactory.Box(root, "Tail", new Vector3(0, 0.8f, -1.05f), new Vector3(0.16f, 0.1f, 0.06f), MaterialLibrary.LampRed);
                VehicleWheelHolder bikeHolder = root.gameObject.AddComponent<VehicleWheelHolder>();
                bikeHolder.Wheels = wheels;
                return;
            }

            float bodyY = 0.45f + h * 0.15f;
            MeshFactory.Box(root, "Body", new Vector3(0, bodyY, 0), new Vector3(w, h * 0.42f, l), paint);
            MeshFactory.Box(root, "Hood", new Vector3(0, bodyY + h * 0.16f, l * 0.28f), new Vector3(w * 0.92f, h * 0.16f, l * 0.3f), paint);
            MeshFactory.Box(root, "Trunk", new Vector3(0, bodyY + h * 0.16f, -l * 0.3f), new Vector3(w * 0.92f, h * 0.16f, l * 0.24f), paint);
            MeshFactory.Box(root, "Cabin", new Vector3(0, bodyY + h * 0.42f, -l * 0.02f), new Vector3(w * 0.82f, h * 0.38f, l * 0.4f), dark);
            MeshFactory.Box(root, "Roof", new Vector3(0, bodyY + h * 0.63f, -l * 0.03f), new Vector3(w * 0.86f, h * 0.08f, l * 0.34f), paint);
            MeshFactory.Box(root, "Windshield", new Vector3(0, bodyY + h * 0.48f, l * 0.21f), new Vector3(w * 0.72f, h * 0.3f, 0.06f), dark);
            MeshFactory.Box(root, "RearGlass", new Vector3(0, bodyY + h * 0.48f, -l * 0.24f), new Vector3(w * 0.72f, h * 0.3f, 0.06f), dark);
            MeshFactory.Box(root, "BumperF", new Vector3(0, bodyY - 0.06f, l * 0.5f), new Vector3(w * 0.96f, 0.16f, 0.12f), metal);
            MeshFactory.Box(root, "BumperR", new Vector3(0, bodyY - 0.06f, -l * 0.5f), new Vector3(w * 0.96f, 0.16f, 0.12f), metal);
            MeshFactory.Box(root, "HeadL", new Vector3(-w * 0.32f, bodyY + 0.08f, l * 0.5f + 0.015f), new Vector3(0.28f, 0.13f, 0.06f), MaterialLibrary.LampWhite);
            MeshFactory.Box(root, "HeadR", new Vector3(w * 0.32f, bodyY + 0.08f, l * 0.5f + 0.015f), new Vector3(0.28f, 0.13f, 0.06f), MaterialLibrary.LampWhite);
            MeshFactory.Box(root, "TailL", new Vector3(-w * 0.32f, bodyY + 0.06f, -l * 0.5f - 0.015f), new Vector3(0.3f, 0.11f, 0.05f), MaterialLibrary.LampRed);
            MeshFactory.Box(root, "TailR", new Vector3(w * 0.32f, bodyY + 0.06f, -l * 0.5f - 0.015f), new Vector3(0.3f, 0.11f, 0.05f), MaterialLibrary.LampRed);
            MeshFactory.Box(root, "Plate", new Vector3(0, bodyY - 0.03f, -l * 0.5f - 0.08f), new Vector3(0.5f, 0.13f, 0.03f), MaterialLibrary.LampWhite);

            // Cabin glass, mirrors, door seams and an exhaust give the boxy body some read.
            MeshFactory.Box(root, "SideGlassL", new Vector3(-w * 0.508f, bodyY + h * 0.47f, -l * 0.02f), new Vector3(0.02f, h * 0.28f, l * 0.3f), dark);
            MeshFactory.Box(root, "SideGlassR", new Vector3(w * 0.508f, bodyY + h * 0.47f, -l * 0.02f), new Vector3(0.02f, h * 0.28f, l * 0.3f), dark);
            MeshFactory.Box(root, "MirrorL", new Vector3(-w * 0.56f, bodyY + h * 0.53f, l * 0.17f), new Vector3(0.2f, 0.1f, 0.09f), black);
            MeshFactory.Box(root, "MirrorR", new Vector3(w * 0.56f, bodyY + h * 0.53f, l * 0.17f), new Vector3(0.2f, 0.1f, 0.09f), black);
            MeshFactory.Box(root, "DoorSeamL", new Vector3(-w * 0.503f, bodyY + h * 0.24f, -l * 0.02f), new Vector3(0.012f, h * 0.36f, 0.035f), black);
            MeshFactory.Box(root, "DoorSeamR", new Vector3(w * 0.503f, bodyY + h * 0.24f, -l * 0.02f), new Vector3(0.012f, h * 0.36f, 0.035f), black);
            MeshFactory.Box(root, "Exhaust", new Vector3(w * 0.18f, bodyY - 0.2f, -l * 0.5f - 0.04f), new Vector3(0.14f, 0.12f, 0.2f), metal);

            if (def.cls == VehicleClass.Sport || def.cls == VehicleClass.Super)
            {
                MeshFactory.Box(root, "Spoiler", new Vector3(0, bodyY + h * 0.35f, -l * 0.47f), new Vector3(w * 0.82f, 0.06f, 0.3f), black);
                MeshFactory.Box(root, "Splitter", new Vector3(0, bodyY - 0.15f, l * 0.47f), new Vector3(w * 0.9f, 0.05f, 0.35f), black);
                MeshFactory.Box(root, "Underglow", new Vector3(0, bodyY - 0.22f, 0), new Vector3(w * 0.85f, 0.025f, l * 0.8f), MaterialLibrary.Neon(new Color(0.2f, 0.7f, 1f)));
            }
            if (def.cls == VehicleClass.Truck)
            {
                MeshFactory.Box(root, "Cargo", new Vector3(0, bodyY + h * 0.65f, -l * 0.18f), new Vector3(w * 0.98f, h * 1.05f, l * 0.55f), MaterialLibrary.Cloth(def.color * 0.7f));
            }
            if (def.siren && def.id != "ambulance" && def.id != "firetruck")
            {
                MeshFactory.Box(root, "SirenBar", new Vector3(0, bodyY + h * 0.75f, -0.1f), new Vector3(w * 0.55f, 0.12f, 0.28f), MaterialLibrary.Plastic);
                MeshFactory.Box(root, "SirenRed", new Vector3(-w * 0.2f, bodyY + h * 0.77f, -0.1f), new Vector3(w * 0.2f, 0.1f, 0.24f), MaterialLibrary.LampRed);
                MeshFactory.Box(root, "SirenBlue", new Vector3(w * 0.2f, bodyY + h * 0.77f, -0.1f), new Vector3(w * 0.2f, 0.1f, 0.24f), MaterialLibrary.LampBlue);
                MeshFactory.Box(root, "PoliceStripe", new Vector3(0, bodyY + 0.12f, 0), new Vector3(w + 0.01f, 0.16f, l * 0.75f), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.92f)));
            }
            if (def.id == "taxi")
            {
                MeshFactory.Box(root, "TaxiSign", new Vector3(0, bodyY + h * 0.8f, 0.1f), new Vector3(0.6f, 0.2f, 0.25f), MaterialLibrary.Neon(new Color(1f, 0.7f, 0.1f)));
            }

            float wx = w * 0.5f - 0.14f;
            float wz = l * 0.5f - 0.85f;
            AddWheel(root, new Vector3(-wx, 0.34f, wz), 0.34f, 0.24f, true, wheels);
            AddWheel(root, new Vector3(wx, 0.34f, wz), 0.34f, 0.24f, true, wheels);
            AddWheel(root, new Vector3(-wx, 0.34f, -wz), 0.34f, 0.24f, false, wheels);
            AddWheel(root, new Vector3(wx, 0.34f, -wz), 0.34f, 0.24f, false, wheels);
            VehicleWheelHolder holder = root.gameObject.AddComponent<VehicleWheelHolder>();
            holder.Wheels = wheels;
        }

        public static void AddWheel(Transform root, Vector3 pos, float radius, float width, bool front, List<WheelVisual> wheels)
        {
            GameObject pivot = new GameObject("WheelPivot");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = pos;
            GameObject w = MeshFactory.Cylinder(pivot.transform, "Wheel", Vector3.zero, radius, width, MaterialLibrary.Rubber, 12);
            w.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            // hub cap sits on the outer face of the tyre and spins with it
            float side = pos.x < 0f ? -1f : 1f;
            GameObject hub = MeshFactory.Cylinder(w.transform, "Hub", new Vector3(0, -side * (width * 0.5f + 0.01f), 0), radius * 0.55f, 0.04f, MaterialLibrary.Metal, 10);
            hub.transform.localRotation = Quaternion.identity;
            WheelVisual wv = new WheelVisual();
            wv.pivot = pivot.transform;
            wv.spin = w.transform;
            wv.front = front;
            wheels.Add(wv);
        }
    }

    public class VehicleWheelHolder : MonoBehaviour
    {
        [System.NonSerialized] public List<WheelVisual> Wheels;
    }
}

namespace ViceCity
{
    /// <summary>QA: tells every time a car loses speed or stands still for a physics step without a reason, and what it touched.</summary>
    public class BumpWatch : MonoBehaviour
    {
        public static string Tag = ""; public static int Count; public static float Worst;
        Rigidbody rb; Vector3 pos, vel; string touch = "", old = ""; bool have;
        void Awake() { rb = GetComponent<Rigidbody>(); }
        public void Reset0() { have = false; Count = 0; Worst = 0f; }
        void FixedUpdate()
        {
            Vector3 p = rb.position, v = rb.linearVelocity; p.y = 0f; v.y = 0f;
            if (have && vel.magnitude > 4f)
            {
                float want = vel.magnitude * Time.fixedDeltaTime, went = (p - pos).magnitude, loss = vel.magnitude - v.magnitude;
                if (went < want * 0.7f || loss > 0.9f) { Count++; Worst = Mathf.Max(Worst, loss); if (Count <= 6) Debug.Log("[bump] " + Tag + " went=" + (went / want).ToString("0.00") + " loss=" + loss.ToString("0.0") + " of " + vel.magnitude.ToString("0") + " y=" + rb.position.y.ToString("0.00") + " at " + (rb.position - OrtakoyMap.Offset).ToString("0.0") + " touch:" + old + touch); }
            }
            pos = p; vel = v; have = true; old = touch; touch = "";
        }
        void Note(Collision c, string k)
        {
            MeshRenderer r = c.collider.GetComponent<MeshRenderer>(); string s = " " + k + c.collider.name + (r != null ? ":" + r.sharedMaterial.name : "");
            for (int i = 0; i < Mathf.Min(3, c.contactCount); i++) s += c.GetContact(i).normal.ToString("0.0") + "/" + c.GetContact(i).thisCollider.GetType().Name[0]; if (touch.Length < 300) touch += s;
        }
        void OnCollisionEnter(Collision c) { Note(c, "+"); }
        void OnCollisionStay(Collision c) { Note(c, ""); }
    }
}
