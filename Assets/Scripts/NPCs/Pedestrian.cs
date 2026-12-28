using System.Collections;
using UnityEngine;

namespace ViceCity
{
    public partial class Pedestrian : MonoBehaviour, IDamageable
    {
        public const int PedestrianLayer = 10;
        public const int VehicleLayer = 11;

        public CharacterRig rig;
        public bool hostile;
        public bool isPolice;
        public bool isGang;
        public bool homeGang;   // lives at the gang base in the west: guards its turf, never follows the player into the city
        public bool IsDead { get { return dead; } }
        public Vector3 Home;
        public float LastRunOverTime = -10f;
        public bool killedByTraffic;
        public float health = 70f;
        public float maxHealth = 70f;
        public ushort netId;          // online: the id the host streams this person under
        public int styleSeed;         // online: rebuilds the same look on every device
        public bool remoteHit;        // online: last hit came from another player (no wanted level for the host)
        Vector3 netLastPos; float netSpeed, netSpeedAt;
        /// <summary>Ground speed, measured from movement (for the online snapshot).</summary>
        public float NetSpeed
        {
            get
            {
                float now = Time.time;
                if (now - netSpeedAt > 0.05f)
                {
                    Vector3 d = transform.position - netLastPos; d.y = 0f;
                    netSpeed = netSpeedAt > 0f ? Mathf.Min(d.magnitude / (now - netSpeedAt), 12f) : 0f;
                    netLastPos = transform.position; netSpeedAt = now;
                }
                return netSpeed;
            }
        }

        private bool dead;
        private float speed;
        private Vector3 destination;
        private float stateTimer;
        private float shootTimer;
        private float groundTimer;
        private float stuckTimer;
        private Vector3 lastPos;
        private float despawnTimer = -1f;
        private System.Random rng;
        private GameObject weapon;
        private float strafeDir = 1f;

        public void Setup(CharacterStyle style, bool isHostile, bool police, Vector3 home, int seed)
        {
            hostile = isHostile;
            isPolice = police;
            isGang = isHostile && !police;
            Home = home;
            rng = new System.Random(seed);
            health = police ? 110f : isHostile ? 90f : 55f;
            maxHealth = health;
            speed = 1.5f + (float)rng.NextDouble() * 0.8f;
            destination = home;
            rig = CharacterBuilder.Build(transform, style, true, isPolice ? "Police" : isHostile ? "Gangster" : "Pedestrian");
            rig.transform.localPosition = Vector3.zero;
            // Own physics layer: cars ignore pedestrians physically (a pedestrian used to act like a concrete wall
            // and stopped a car dead); the vehicle detects and damages them with an overlap test instead.
            gameObject.layer = PedestrianLayer;
            rig.SetLayerRecursive(PedestrianLayer);
            // Pedestrians are moved through their transform. A collider without a Rigidbody is a *static* collider,
            // and moving 150 of them every frame is expensive: a kinematic body makes it cheap.
            Rigidbody kin = gameObject.AddComponent<Rigidbody>();
            kin.isKinematic = true;
            kin.useGravity = false;
            if (isHostile || police)
            {
                weapon = WeaponModelFactory.BuildGun(GameData.Weapon("pistol"), rig.handR);
                rig.anim.SetAiming(false);
                speed = 2.7f;
            }
            stateTimer = (float)rng.NextDouble() * 3f;
            strafeDir = rng.NextDouble() > 0.5 ? 1f : -1f;
            InitLife(seed);
        }

        void OnDestroy()
        {
            // free the bench seat / bus-stop slot and the chat partner
            if (MarkedThief == this) MarkedThief = null;
            if (activity != Act.None) EndActivity(true);
            // a stolen car whose (hidden) thief is despawned far away must not drive on forever
            if (crime == Crime.CarTheft && crimeStage == 3 && crimeCar != null && crimeCar.driver == null && crimeCar.isAI) Destroy(crimeCar.gameObject);
        }

        void Update()
        {
            if (dead) return;
            if (ragdoll != null && ragdoll.Active)
            {
                // knocked down: lie there until the body settles, then get back up
                if (ragdoll.Standing || ragdoll.StillTime > 1.1f && ragdoll.ActiveTime > 1.8f) GetUp();
                return;
            }
            if (GameManager.I == null || GameManager.I.Player == null) return;
            if (GameManager.I.Phase == GamePhase.Cutscene || GameManager.I.Phase == GamePhase.Menu) return;

            float dt = Time.deltaTime;
            stateTimer -= dt;
            groundTimer -= dt;
            Vector3 playerPos = GameManager.I.Player.transform.position;
            float dist = Vector3.Distance(transform.position, playerPos);

            if (!hostile && !isPolice && crime == Crime.None && dist > 130f)
            {
                // far from the player: frozen until they come back into range. Never freeze in the middle of the
                // street though (traffic would wait for them forever): finish the crossing / give up the plan.
                if (crossStage == 3) { transform.position = crossB; Home = crossB; }
                crossStage = 0;
                return;
            }

            // diving out of the way of a car
            if (dodgeTimer > 0f)
            {
                dodgeTimer -= dt;
                Move(dodgeDir, 6.8f, dt);
                rig.anim.SetMove(6.8f, true);
                rig.anim.SetAiming(false);
                return;
            }

            // distant pedestrians are barely visible: skip limb animation to save CPU
            if (rig != null && rig.anim != null)
            {
                bool animate = dist < 70f || hostile || isPolice;
                if (rig.anim.enabled != animate) rig.anim.enabled = animate;
            }

            if (Staying(playerPos, dt)) return;
            if (!hostile && !isPolice && crime == Crime.None && CivilianReactions(playerPos, dist, dt)) return;

            if (hostile || isPolice)
            {
                bool shouldFight = isPolice ? GameManager.I.Wanted > 0 : true;
                float aggro = homeGang ? 62f : 38f;
                // gang-base members stay on their turf: past 80 m from home they walk back instead of chasing
                bool leashed = homeGang && (transform.position - Home).sqrMagnitude > 80f * 80f;
                if (leashed)
                {
                    rig.anim.SetAiming(false);
                    MoveToward(Home, 3.6f, dt);
                }
                // officers used to only react within 38 m of the player and simply wandered off when they spawned further away
                else if (shouldFight && !isPolice && !homeGang && health < maxHealth * 0.3f && dist < 40f)
                {
                    // badly hurt: a street thug breaks off and runs instead of fighting to the death
                    rig.anim.SetAiming(false);
                    Flee(playerPos, dt);
                    fleeTimer = 2f;
                }
                else if (shouldFight && (dist < aggro || isPolice))
                {
                    bool sees = SightCheck(playerPos, dt);
                    Face(sees ? playerPos : lastSeenPos);
                    rig.anim.SetAiming(true);
                    rig.anim.SetMove(0f, true);
                    if (isPolice && !Justice.Lethal && GameManager.I.Player.CurrentVehicle == null)
                    {
                        // 1-3 stars: arrest, don't kill — close in, taser from a few metres, then cuff
                        rig.anim.SetAiming(sees && dist < 10f);
                        if (dist > 1.5f)
                        {
                            Vector3 dir = FreeDirection((playerPos - transform.position).normalized);
                            if (dir.sqrMagnitude > 0.01f) { Move(dir, Justice.PlayerLocked ? 3f : 5f, dt); rig.anim.SetMove(5f, true); }
                        }
                        if (sees && dist < 9f && !Justice.PlayerLocked)
                        {
                            shootTimer -= dt;
                            if (shootTimer <= 0f)
                            {
                                shootTimer = 2.6f + (float)rng.NextDouble() * 1.4f;
                                if (rng.NextDouble() < 0.5 && Justice.I != null) Justice.I.Tase(transform.position);
                                else if (rng.NextDouble() < 0.5) Say("Dur! Polis! Yere yat!", UITheme.Bad, 20f, true);
                            }
                        }
                    }
                    else if (sees && dist < 28f)
                    {
                        shootTimer -= dt;
                        if (shootTimer <= 0f)
                        {
                            shootTimer = isPolice ? 1.2f + (float)rng.NextDouble() * 0.8f : 1.1f + (float)rng.NextDouble() * 0.6f;
                            Shoot(playerPos);
                        }
                    }
                    else if (sees)
                    {
                        MoveToward(FlankPoint(playerPos), isPolice ? 4.6f : 3.0f, dt);
                    }
                    else
                    {
                        // lost sight: go to where the player was last seen, then search around it (hiding works now)
                        SearchLastSeen(isPolice ? 4.2f : 2.8f, dt);
                    }
                    if (dist < 14f && sees)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, (playerPos - transform.position).normalized) * strafeDir;
                        if (!Physics.Raycast(transform.position + Vector3.up * 0.9f, side, 0.8f, WallMask, QueryTriggerInteraction.Ignore)) transform.position += side * dt * 1.2f;
                    }
                }
                else
                {
                    rig.anim.SetAiming(false);
                    Wander(dt, playerPos);
                }
            }
            else
            {
                if (crime != Crime.None && UpdateCrime(playerPos, dist, dt)) { }
                else if (UpdateWitnessCall(playerPos, dt)) { }
                else if (dist < 24f && HasGunshotRecently(playerPos))
                {
                    if (activity != Act.None) EndActivity(true);
                    Flee(playerPos, dt);
                }
                else
                {
                    Wander(dt, playerPos);
                }
            }

            if (groundTimer <= 0f && !SkipGroundSnap)
            {
                groundTimer = 0.35f;
                RaycastHit hit;
                // ignore pedestrian/vehicle layers: the ray starts just above our own capsule and would otherwise
                // "find ground" on the capsule's top, lifting the pedestrian ~2 m every probe
                if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out hit, 5f, ~((1 << 2) | (1 << PedestrianLayer) | (1 << VehicleLayer)), QueryTriggerInteraction.Ignore))
                {
                    Vector3 p = transform.position;
                    p.y = hit.point.y + 0.04f;
                    transform.position = p;
                }
            }

            if (despawnTimer > 0)
            {
                despawnTimer -= dt;
                if (despawnTimer <= 0) Destroy(gameObject);
            }
        }

        bool HasGunshotRecently(Vector3 player)
        {
            return fleeTimer > 0;
        }

        private float fleeTimer;
        private float nextVoice;

        public void OnGunshot(Vector3 pos)
        {
            fleeTimer = 7f;
            MaybeWitnessCall(pos);
            if (!hostile && !isPolice && AudioManager.I != null && Time.time > nextVoice && (transform.position - pos).sqrMagnitude < 32f * 32f && UnityEngine.Random.value < 0.22f)
            {
                nextVoice = Time.time + UnityEngine.Random.Range(3f, 9f);
                AudioManager.I.PlaySfx(Sfx.Scream, transform.position + Vector3.up * 1.5f, 0.75f, rig != null && rig.anim != null ? UnityEngine.Random.Range(0.9f, 1.2f) : 1f);
            }
            if (!hostile && !isPolice)
            {
                if (activity != Act.None) EndActivity(true);
                if (brawlTimer > 0f) { brawlTimer = 0f; Loop(null); }
                reactTimer = 0f;
                stateTimer = 5f;
                destination = transform.position + (transform.position - pos).normalized * 18f;
                speed = 4.4f;
            }
        }

        // ---- dodging cars
        private float dodgeTimer, dodgeCooldown;
        private Vector3 dodgeDir;

        /// <summary>
        /// A car is coming at us. <paramref name="forced"/>: an AI car is already touching us (always step aside,
        /// never hurt). Otherwise most people notice the player's car in time and jump clear; some freeze.
        /// </summary>
        public void Dodge(Vector3 carPos, Vector3 carFwd, bool forced)
        {
            if (dead || dodgeTimer > 0f) return;
            if (!forced)
            {
                if (Time.time < dodgeCooldown) return;
                dodgeCooldown = Time.time + 1.5f;
                if (rng.NextDouble() > 0.72) { if (!hostile && !isPolice && crime == Crime.None) Anim("brace"); return; }   // frozen in shock
            }
            if (activity != Act.None) EndActivity(true);
            Vector3 right = new Vector3(carFwd.z, 0f, -carFwd.x);
            float side = Vector3.Dot(transform.position - carPos, right);
            float s = Mathf.Abs(side) < 0.3f ? (rng.NextDouble() < 0.5 ? -1f : 1f) : Mathf.Sign(side);
            dodgeDir = (right * s + carFwd * 0.25f).normalized;
            dodgeTimer = forced ? 0.3f : 0.42f;
            crossStage = crossStage == 3 ? 3 : 0;
            if (!hostile && !isPolice)
            {
                fleeTimer = 4f;
                if (AudioManager.I != null && Time.time > nextVoice && rng.NextDouble() < 0.5)
                {
                    nextVoice = Time.time + 3f;
                    AudioManager.I.PlaySfx(Sfx.Scream, transform.position + Vector3.up * 1.5f, 0.6f, UnityEngine.Random.Range(0.95f, 1.2f));
                }
            }
        }

        // ---- fleeing along the pavement instead of straight into the road or a wall
        private Vector3 fleeDest;
        private float fleeRepick;
        private Vector3 fleeFrom;

        void Flee(Vector3 threat, float dt)
        {
            fleeTimer -= dt;
            fleeRepick -= dt;
            if (crossStage != 3) crossStage = 0;
            if (fleeRepick <= 0f || (transform.position - fleeDest).sqrMagnitude < 2f || (threat - fleeFrom).sqrMagnitude > 25f)
            {
                fleeRepick = 1.2f;
                fleeFrom = threat;
                fleeDest = FleeTarget(threat);
            }
            Vector3 dir = fleeDest - transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude < 0.3f) dir = transform.position - threat;
            dir.y = 0;
            if (dir.sqrMagnitude < 0.1f) dir = transform.forward;
            Move(dir.normalized, 5.2f, dt);
            rig.anim.SetMove(5.2f, true);
            rig.anim.SetAiming(false);
        }

        const float Ring = 21.3f, RingLen = Ring * 8f;

        bool BlockRing(Vector3 p, out float cx, out float cz)
        {
            cx = 30f + Mathf.Round((p.x - 30f) / 60f) * 60f;
            cz = 30f + Mathf.Round((p.z - 30f) / 60f) * 60f;
            bool inGrid = !CityGenerator.UsingNew && p.x > -480f && p.x < 540f && p.z > -480f && p.z < GameData.CityMaxZ + 60f;
            float edge = Mathf.Max(Mathf.Abs(p.x - cx), Mathf.Abs(p.z - cz));
            return inGrid && edge > 15f && edge < 26f;
        }

        /// <summary>Position on the square pavement ring as a distance along it (0..RingLen).</summary>
        static float RingS(float dx, float dz)
        {
            if (Mathf.Abs(dz) >= Mathf.Abs(dx))
                return dz < 0 ? Mathf.Clamp(dx, -Ring, Ring) + Ring : Ring * 4f + (Ring - Mathf.Clamp(dx, -Ring, Ring));
            return dx > 0 ? Ring * 2f + Mathf.Clamp(dz, -Ring, Ring) + Ring : Ring * 6f + (Ring - Mathf.Clamp(dz, -Ring, Ring));
        }

        static Vector2 RingPoint(float s)
        {
            s = Mathf.Repeat(s, RingLen);
            if (s < Ring * 2f) return new Vector2(s - Ring, -Ring);
            if (s < Ring * 4f) return new Vector2(Ring, s - Ring * 3f);
            if (s < Ring * 6f) return new Vector2(Ring - (s - Ring * 4f), Ring);
            return new Vector2(-Ring, Ring - (s - Ring * 6f));
        }

        Vector3 FleeTarget(Vector3 threat)
        {
            float cx, cz;
            Vector3 p = transform.position;
            if (BlockRing(p, out cx, out cz))
            {
                // run along the pavement, whichever way takes us further from the danger
                float s = RingS(p.x - cx, p.z - cz);
                Vector2 a = RingPoint(s + 12f), b = RingPoint(s - 12f);
                Vector3 pa = new Vector3(cx + a.x, p.y, cz + a.y), pb = new Vector3(cx + b.x, p.y, cz + b.y);
                return (pa - threat).sqrMagnitude > (pb - threat).sqrMagnitude ? pa : pb;
            }
            Vector3 away = p - threat; away.y = 0f;
            if (away.sqrMagnitude < 0.1f) away = transform.forward;
            return p + away.normalized * 14f;
        }

        // ---- crossing the street at a crosswalk when the cars there have red
        private int crossStage;          // 0 none, 1 walking to the kerb, 2 waiting for the light, 3 crossing
        private Vector3 crossA, crossB;
        private int crossIx, crossIz;
        private bool crossAxisZ;          // the axis of the road being crossed (its cars must have red)
        private float crossWait;

        bool PlanCrossing()
        {
            float cx, cz;
            Vector3 p = transform.position;
            if (!BlockRing(p, out cx, out cz)) return false;
            float sx = p.x >= cx ? 1f : -1f, sz = p.z >= cz ? 1f : -1f;
            float jx = cx + sx * 30f, jz = cz + sz * 30f;
            crossIx = Mathf.RoundToInt(jx / 60f); crossIz = Mathf.RoundToInt(jz / 60f);
            if (Mathf.Abs(crossIx) > 7 || Mathf.Abs(crossIz) > 7) return false;
            crossAxisZ = rng.NextDouble() < 0.5;
            if (crossAxisZ)
            {
                // across the north-south street: walk in x at the crosswalk on our side of the junction
                crossA = new Vector3(cx + sx * Ring, p.y, cz + sz * 20.5f);
                crossB = new Vector3(cx + sx * (60f - Ring), p.y, cz + sz * 20.5f);
            }
            else
            {
                crossA = new Vector3(cx + sx * 20.5f, p.y, cz + sz * Ring);
                crossB = new Vector3(cx + sx * 20.5f, p.y, cz + sz * (60f - Ring));
            }
            crossStage = 1;
            crossWait = 0f;
            return true;
        }

        /// <summary>Returns true while a crossing is in progress (it then drives the pedestrian).</summary>
        bool UpdateCrossing(float dt)
        {
            if (crossStage == 0) return false;
            if (crossStage == 1)
            {
                Vector3 d = crossA - transform.position; d.y = 0f;
                if (d.magnitude < 1f) { crossStage = 2; crossWait = 0f; }
                else { Move(d.normalized, 2.4f, dt); rig.anim.SetMove(2.4f, true); }
                return true;
            }
            if (crossStage == 2)
            {
                rig.anim.SetMove(0f, true);
                Face(crossB);
                crossWait += dt;
                if (TrafficSignals.RedLeft(crossIx, crossIz, crossAxisZ) > 7f) crossStage = 3;
                else if (crossWait > 30f) { crossStage = 0; stateTimer = 0f; }
                return true;
            }
            // crossing: brisk walk straight over (cars stop for people in their lane anyway)
            Vector3 e = crossB - transform.position; e.y = 0f;
            if (e.magnitude < 0.8f)
            {
                crossStage = 0;
                Home = crossB;   // the new block's pavement ring is home now
                stateTimer = 0f;
                return true;
            }
            e.Normalize();
            transform.position += e * 2.6f * dt;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(e), dt * 8f);
            rig.anim.SetMove(2.6f, true);
            return true;
        }

        void Wander(float dt, Vector3 playerPos)
        {
            float pd = Vector3.Distance(transform.position, playerPos);
            if (RoadSense(dt)) return;
            if (!hostile && !isPolice && UpdateActivity(playerPos, pd, dt)) return;
            if (UpdateCrossing(dt)) { rig.anim.SetAiming(false); return; }
            if (!hostile && !isPolice) Awareness(playerPos, pd, dt);
            if (ErrandArrived()) return;
            if (stateTimer <= 0f || Vector3.Distance(transform.position, destination) < 1.5f)
            {
                stateTimer = 3f + (float)rng.NextDouble() * 6f;
                // 4.10: the daily routine — stop for the phone, a bench, the bus stop, a chat...
                if (!hostile && !isPolice && TryStartActivity()) return;
                errand = false;
                if (!hostile && !isPolice && BigBuildingZones.ZoneAt(Home) < 0 && rng.NextDouble() < 0.04 && TryStartErrand()) return;
                // now and then a civilian heads over to the next block at the crosswalk
                if (!hostile && !isPolice && rng.NextDouble() < 0.035 && PlanCrossing()) return;
                destination = PickWalkTarget();
                // mostly a stroll, sometimes a brisk walk or a jog
                double sp = rng.NextDouble();
                speed = sp < 0.15 ? 4.2f : sp < 0.5 ? 3.0f : 2.2f + (float)rng.NextDouble() * 0.5f;
            }
            Vector3 dir = destination - transform.position;
            dir.y = 0;
            if (dir.magnitude > 1.2f)
            {
                dir.Normalize();
                RaycastHit hit;
                if (Physics.Raycast(transform.position + Vector3.up * 0.8f, dir, out hit, 1.3f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    stateTimer = 0f;
                }
                else
                {
                    // heavy rain: everyone hurries for cover; snow: careful steps, a blizzard makes people hurry home
                    float walk = speed * (WeatherSystem.I != null && WeatherSystem.I.RainIntensity > 0.3f ? 1.8f : 1f) * WinterPace();
                    dir = Separate(dir);
                    Move(dir, walk, dt);
                    rig.anim.SetMove(walk, true);
                }
            }
            else
            {
                rig.anim.SetMove(0f, true);
            }
            rig.anim.SetAiming(false);
        }

        /// <summary>
        /// City pedestrians stay on the pavement ring of their block (they used to wander in a circle around where they
        /// spawned, straight across the road and into the buildings). Beach and island walkers roam freely.
        /// </summary>
        Vector3 PickWalkTarget()
        {
            if (NomiCity.On && NomiCity.I != null) return NomiCity.I.PedTarget(transform.position, rng, transform.forward);
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null) return OrtakoyMap.I.PedTarget(transform.position, rng, transform.forward);
            int bz = BigBuildingZones.ZoneAt(Home);
            if (bz >= 0) return IndoorWalkTarget(bz);
            if (CityGenerator.InNorth(Home) && CityGenerator.NorthRoads.Count > 0) return NorthWalkTarget();
            float cx = 30f + Mathf.Round((Home.x - 30f) / 60f) * 60f;
            float cz = 30f + Mathf.Round((Home.z - 30f) / 60f) * 60f;
            float dx = Home.x - cx, dz = Home.z - cz;
            bool inGrid = Home.x > -480f && Home.x < 540f && Home.z > -480f && Home.z < GameData.CityMaxZ + 60f;
            float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            if (inGrid && edge > 17f && edge < 25f)
            {
                float jitter = ((float)rng.NextDouble() - 0.5f) * 1.6f;
                if (Mathf.Abs(dz) >= Mathf.Abs(dx))
                {
                    float x = Mathf.Clamp(transform.position.x + ((float)rng.NextDouble() - 0.5f) * 36f, cx - 20f, cx + 20f);
                    return new Vector3(x, Home.y, cz + Mathf.Sign(dz) * 21.3f + jitter);
                }
                float z = Mathf.Clamp(transform.position.z + ((float)rng.NextDouble() - 0.5f) * 36f, cz - 20f, cz + 20f);
                return new Vector3(cx + Mathf.Sign(dx) * 21.3f + jitter, Home.y, z);
            }
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 4f + (float)rng.NextDouble() * 15f;
            return Home + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        }

        void MoveToward(Vector3 target, float spd, float dt)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0;
            if (dir.magnitude > 9f)
            {
                dir.Normalize();
                dir = FreeDirection(dir);
                if (dir.sqrMagnitude < 0.01f) { rig.anim.SetMove(0f, true); return; }
                Move(dir, spd, dt);
                rig.anim.SetMove(spd, true);
            }
            else
            {
                rig.anim.SetMove(0f, true);
            }
        }

        /// <summary>Pursuers used to walk straight through walls; try the wanted direction, then veer around the obstacle.</summary>
        Vector3 FreeDirection(Vector3 dir)
        {
            int mask = ~((1 << 2) | (1 << PedestrianLayer) | (1 << VehicleLayer));
            Vector3 o = transform.position + Vector3.up * 0.8f;
            float[] turns = { 0f, 40f, -40f, 85f, -85f, 135f, -135f };
            for (int i = 0; i < turns.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0f, turns[i] * strafeDir, 0f) * dir;
                if (!Physics.Raycast(o, d, 1.6f, mask, QueryTriggerInteraction.Ignore)) return d;
            }
            return Vector3.zero;
        }

        static int WallMask { get { return ~((1 << 2) | (1 << PedestrianLayer) | (1 << VehicleLayer)); } }

        void Move(Vector3 dir, float spd, float dt)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();
            float step = spd * dt;
            // never step into a wall: probe ahead with a sphere, slide along the obstacle, or stand still and pick a new goal
            RaycastHit hit;
            Vector3 probe = transform.position + Vector3.up * 0.9f;
            if (Physics.SphereCast(probe, 0.3f, dir, out hit, step + 0.35f, WallMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
                slide.y = 0f;
                if (slide.sqrMagnitude > 0.05f && !Physics.SphereCast(probe, 0.3f, slide.normalized, out hit, step + 0.35f, WallMask, QueryTriggerInteraction.Ignore))
                    dir = slide.normalized;
                else
                {
                    stateTimer = 0f;
                    return;
                }
            }
            transform.position += dir * step;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 8f);
            stuckTimer += dt;
            if (stuckTimer > 1.5f)
            {
                // barely moved in the last 1.5 s: give up on this goal
                if ((transform.position - lastPos).sqrMagnitude < 0.25f) stateTimer = 0f;
                lastPos = transform.position;
                stuckTimer = 0f;
            }
        }

        void Face(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
        }

        bool CanSee(Vector3 target)
        {
            Vector3 eye = transform.position + Vector3.up * 1.5f;
            Vector3 chest = target + Vector3.up * 1.2f;
            RaycastHit hit;
            if (Physics.Linecast(eye, chest, out hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<PlayerController>() != null;
            }
            return false;
        }

        void Shoot(Vector3 target)
        {
            if (Calm.On) return;
            Vector3 origin = transform.position + Vector3.up * 1.35f + transform.forward * 0.35f;
            float dist = Vector3.Distance(transform.position, target);
            // accuracy drops with distance and when the player is moving fast, crouching or driving: shots often miss
            float chance = Mathf.Lerp(0.38f, 0.07f, Mathf.Clamp01(dist / 28f));
            if (GameManager.I != null && GameManager.I.Player != null)
            {
                PlayerController pl = GameManager.I.Player;
                if (pl.CurrentVehicle != null) chance *= Mathf.Clamp01(1.1f - pl.CurrentVehicle.SpeedKmh / 90f) * 0.8f + 0.1f;
                else if (pl.IsSprinting) chance *= 0.55f;
                else if (pl.IsCrouching) chance *= 0.7f;
            }
            if (isPolice) chance *= 0.85f;
            if (homeGang) chance = Mathf.Min(0.8f, chance * 1.6f);   // 5.0: gang crews shoot straight
            bool hit = UnityEngine.Random.value < chance;
            Vector3 aim = target + Vector3.up * 1.1f;
            if (!hit) aim += UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(0.9f, 2.4f);
            Vector3 dir = (aim - origin).normalized;
            VFX.Tracer(origin, origin + dir * 28f, new Color(1f, 0.6f, 0.25f));
            VFX.Muzzle(origin, dir, new Color(1f, 0.65f, 0.3f));
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx(Sfx.GunPistol, transform.position, 0.6f);
                // a shot that flies past the player's head
                if (!hit)
                    AudioManager.I.PlaySfx(Sfx.Whiz, target + Vector3.up * 1.4f + UnityEngine.Random.insideUnitSphere * 1.2f, 0.7f, UnityEngine.Random.Range(0.9f, 1.2f));
            }
            if (hit && dist < 30f)
            {
                if (GameManager.I != null)
                {
                    GameManager.I.DamagePlayer(isPolice ? 7f : 8f, isPolice ? "polis" : "silah");
                    if (GameManager.I.Hud != null) GameManager.I.Hud.FlashDamage();
                }
            }
            if (GameManager.I != null && GameManager.I.Npcs != null)
                GameManager.I.Npcs.OnGunshot(transform.position);
        }

        private Ragdoll ragdoll;
        private Vector3 lastHitDir;
        public bool Ragdolled { get { return ragdoll != null && ragdoll.Active; } }

        /// <summary>Hit by a car / blast: the body goes limp and flies with this velocity; it gets up again if it survives.</summary>
        // ---- 4.3.1 street reactions: hands up at gunpoint, shoved when bumped, angry at the middle finger
        static readonly string[] SurrenderLines = { "Tamam tamam, vurma!", "Sakin ol kardeşim, bir şey yapmıyorum!", "Al ne istiyorsan, yeter ki vurma!", "Ellerim havada, bak!", "Lütfen, çocuklarım var!" };
        float surrenderTimer, provoke, nextBump, brawlTimer, nextPunch, nextComplain;
        bool kneel;
        static readonly string[] Complaints = { "Sen ne yapıyon lan?", "Önüne baksana!", "Kardeşim bir sorun mu var?", "Ne bakıyon öyle?", "Ayıp ama!" };

        bool CivilianReactions(Vector3 playerPos, float dist, float dt)
        {
            PlayerController pl = GameManager.I.Player;
            if (pl.CurrentVehicle != null || dist > 30f)
            {
                surrenderTimer = 0f;
                if (brawlTimer > 0f) EndBrawl(dist > 30f);
                reactTimer = 0f;
                return false;
            }
            provoke = Mathf.Max(0f, provoke - dt * 0.12f);
            bool gun = pl.Combat != null && pl.Combat.HasGunInHand;
            if (pl.IsAiming && gun && dist < 22f)
            {
                Vector3 look = pl.Cam != null ? pl.Cam.LookDirection : pl.transform.forward;
                Vector3 to = (transform.position + Vector3.up - (playerPos + Vector3.up * 1.5f)).normalized;
                if (Vector3.Dot(look, to) > 0.93f || dist < 9f)
                {
                    if (surrenderTimer <= 0f)
                    {
                        if (activity != Act.None) EndActivity(true);
                        if (brawlTimer > 0f) { brawlTimer = 0f; Loop(null); }
                        reactTimer = 0f;
                        kneel = rng.NextDouble() < 0.45;
                        EndCall();
                        if (dist < 14f && Cheats.NpcTalk) Subtitles.Say("Yaya", SurrenderLines[rng.Next(SurrenderLines.Length)], UITheme.Amber);
                    }
                    surrenderTimer = 4.5f; brawlTimer = 0f;
                }
            }
            if (surrenderTimer > 0f)
            {
                surrenderTimer -= dt;
                Vector3 f = playerPos - transform.position; f.y = 0f;
                if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), dt * 5f);
                rig.anim.SetMove(0f, true, kneel);
                rig.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 0.4f);
                if (surrenderTimer <= 0f) fleeTimer = 6f;
                return true;
            }
            if (UpdateBrawl(pl, playerPos, dist, dt)) return true;
            if (ragdoll != null && ragdoll.Active) return true;
            // 4.10: bumped into: they stop, turn to the player, look at them and react (no more walking on as if nothing happened)
            if (dist < 0.9f && Time.time > nextBump)
            {
                nextBump = Time.time + 1.2f;
                BumpReaction(pl, playerPos);
                if (!Cheats.NpcTalk && fleeTimer > 0f) return false;
                Provoke(pl.IsSprinting ? 0.8f : 0.35f, true);
                if (ragdoll != null && ragdoll.Active) return true;
                if (brawlTimer > 0f) return true;
            }
            if (UpdateReact(playerPos, dist, dt)) return true;
            PersonalSpace(pl, playerPos, dist, dt);
            if (pl.IsAiming && !gun && dist < 9f)
            {
                Vector3 toMe = transform.position - playerPos; toMe.y = 0f;
                if (Vector3.Dot(pl.transform.forward, toMe.normalized) > 0.75f) Provoke(dt * 0.7f);
            }
            return reactTimer > 0f;
        }

        public void QaGiveUp(bool knees) { kneel = knees; surrenderTimer = 6f; }
        void Provoke(float amount, bool quiet = false)
        {
            provoke += amount;
            if (!quiet && provoke > 0.35f && Time.time > nextComplain)
            {
                nextComplain = Time.time + 5f;
                if (activity != Act.BenchSit && activity != Act.BusWait) Anim(temper > 0.6f ? "angry_shout" : "point");
                Say(Complaints[rng.Next(Complaints.Length)], null, 16f, true);
            }
            if (provoke < 2.4f) return;
            provoke = 0f;
            if (rng.NextDouble() < 0.12 + temper * 0.5) StartBrawl("Gel lan buraya!");
            else
            {
                fleeTimer = 6f;
                if (GameManager.I.Wanted == 0) { GameManager.I.SetWanted(1); GameManager.I.Notify("Biri polisi aradı. Bir devriye geliyor.", UITheme.Bad); }
            }
        }

        public void Knockdown(Vector3 velocity, Vector3 spin)
        {
            if (rig == null) return;
            ragdoll = Ragdoll.Of(rig);
            Collider c = GetComponent<Collider>();
            if (c != null) c.enabled = false;
            if (weapon != null) weapon.SetActive(false);
            crossStage = 0;
            if (activity != Act.None) EndActivity(true);
            if (brawlTimer > 0f) { brawlTimer = 0f; Loop(null); }
            reactTimer = 0f;
            // a criminal knocked over by the player is caught when they get up
            if (crime != Crime.None && crimeStage != 3 && crimeStage != 9) caughtOnGetUp = true;
            ragdoll.Activate(velocity, spin);
        }

        bool caughtOnGetUp;

        void GetUp()
        {
            ragdoll.Deactivate(transform);
            Collider c = GetComponent<Collider>();
            if (c != null) c.enabled = true;
            if (weapon != null) weapon.SetActive(true);
            destination = transform.position;
            Home = transform.position;
            if (caughtOnGetUp) { caughtOnGetUp = false; Caught(); return; }
            if (crime != Crime.None) return;
            if (!hostile && !isPolice)
            {
                // shake it off; a hothead comes back swinging, everyone else runs off
                Anim(rng.NextDouble() < 0.5 ? "shake_head" : "brush_off");
                PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
                if (Hothead && pl != null && pl.CurrentVehicle == null && (pl.transform.position - transform.position).sqrMagnitude < 15f * 15f && rng.NextDouble() < 0.6)
                    StartBrawl("Sen ne yaptın lan!");
                else OnGunshot(transform.position - transform.forward * 4f);
            }
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (dead || Calm.On) return;
            lastHitDir = -normal;
            lastHitBy = source != null ? source.name : "?";
            bool byPlayer = source != null && source.GetComponentInParent<PlayerController>() != null;
            bool melee = byPlayer && GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.Combat != null && !GameManager.I.Player.Combat.HasGunInHand;
            bool fightsBack = !hostile && !isPolice && melee && OnMeleeHit(ref amount);
            if (byPlayer) Remember(0.8f);
            if (byPlayer && isPolice && Justice.I != null) Justice.I.OnCopProvoked(this, true);
            if (amount <= 0f) return;
            health -= amount;
            if (AudioManager.I != null) { AudioManager.I.PlaySfx(Sfx.Hit, point, 0.35f); if (health > 0f) AudioManager.I.PlaySfx(Sfx.PedHurt, point, 0.7f, UnityEngine.Random.Range(0.9f, 1.15f)); }
            if (health <= 0)
            {
                Die();
                return;
            }
            if (crime != Crime.None)
            {
                if (byPlayer && crimeStage != 3 && crimeStage != 9 && health < maxHealth * 0.5f) Caught();
                return;
            }
            if (!hostile && !isPolice && !fightsBack)
            {
                OnGunshot(source != null ? source.transform.position : transform.position);
            }
        }

        public static int DeathCount;                       // QA: every pedestrian death since start
        private string lastHitBy = "?";
        public bool CrossingStreet { get { return crossStage == 3; } }

        void Die()
        {
            if (dead) return;
            dead = true;
            DeathCount++;
            if (!hostile) StreetEvents.OnPedDied(transform.position);
            Debug.Log("[PedDeath] " + (isPolice ? "police" : hostile ? "hostile" : "civilian") + " at " + transform.position.ToString("0")
                      + " by=" + lastHitBy + " traffic=" + killedByTraffic);
            if (activity != Act.None) EndActivity(true);
            if (crime != Crime.None)
            {
                // a criminal: no wanted level, the reward instead
                if (!crimeCaught && !killedByTraffic && !remoteHit) Caught(false);
                crime = Crime.None;
            }
            else if (GameManager.I != null)
            {
                if (!killedByTraffic && !remoteHit) GameManager.I.OnNpcKilled(this);
                // only deaths the player had a hand in are announced (no stream of "a civilian died" for background events)
                if (!killedByTraffic && !remoteHit) GameManager.I.Notify(isPolice ? "Bir polis memuru düştü." : hostile ? "Hedef etkisiz." : "Sivil bir kişi hayatını kaybetti.", isPolice ? UITheme.Bad : UITheme.Muted);
            }
            if (weapon != null) weapon.SetActive(false);
            if (rig != null)
            {
                rig.SetFirstPerson(false);
                // limp ragdoll instead of a stiff falling statue
                Vector3 d = lastHitDir; d.y = 0f;
                if (!Ragdolled) Knockdown(d.normalized * 1.6f + Vector3.up * 0.4f, Vector3.Cross(Vector3.up, d.sqrMagnitude > 0.01f ? d.normalized : transform.forward) * 2.5f);
                despawnTimer = 22f;
                DeathSounds();
                return;
            }
            Rigidbody rb = gameObject.GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.mass = 70f;
            rb.linearDamping = 0.4f;
            rb.angularDamping = 2f;
            rb.AddForce(Vector3.up * 1.2f, ForceMode.Impulse);
            rb.AddTorque(new Vector3(-2f, UnityEngine.Random.Range(-2f, 2f), 1.5f), ForceMode.Impulse);
            despawnTimer = 22f;
            DeathSounds();
        }

        void DeathSounds()
        {
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx(Sfx.Hit, transform.position, 0.5f, 0.7f);
                if (!hostile && !isPolice) AudioManager.I.PlaySfx(Sfx.Scream, transform.position + Vector3.up, 0.8f, UnityEngine.Random.Range(0.85f, 1.2f));
                else AudioManager.I.PlaySfx(Sfx.PedHurt, transform.position + Vector3.up, 0.8f, UnityEngine.Random.Range(0.8f, 1f));
            }
        }

        public void Despawn()
        {
            Destroy(gameObject);
        }
    }
}
