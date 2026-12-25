using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class TrafficSystem : MonoBehaviour
    {
        public static TrafficSystem I;
        public List<Vehicle> traffic = new List<Vehicle>();
        public List<Vehicle> parked = new List<Vehicle>();
        public List<Vehicle> police = new List<Vehicle>();
        public int maxTraffic = 80;   // 96 turned every street into a jam
        public List<Vehicle> boats = new List<Vehicle>();

        private float tick, spawnAcc;
        private System.Random rng = new System.Random(4471);

        void Awake() { I = this; }

        public void Initialize()
        {
            CityGenerator city = GameManager.I != null ? GameManager.I.City : null;
            if (city == null) return;
            for (int i = 0; i < parked.Count; i++) if (parked[i] != null) Destroy(parked[i].gameObject);
            parked.Clear();
            for (int i = 0; i < Mathf.Min(30, city.ParkingSpots.Count); i++)
            {
                string id = RandomParkedId();
                Vector3 p = city.ParkingSpots[i] + Vector3.up * 0.15f;
                Vehicle v = VehicleFactory.Spawn(id, p, city.ParkingRotations[i], true, false);
                if (v != null) parked.Add(v);
            }
        }

        /// <summary>Fills the roads around the player at game start (needs the player to exist), and puts boats on the water.</summary>
        public void PopulateInitial()
        {
            if (GameManager.I.City == null || !GameManager.I.City.Built || OrtakoyMap.GameMode || NomiCity.On) return;
            for (int i = 0; i < Mathf.RoundToInt(maxTraffic * 0.7f); i++) SpawnTrafficCar(true);
            for (int i = 0; i < boats.Count; i++) if (boats[i] != null) Destroy(boats[i].gameObject);
            boats.Clear();
            string[] ids = { "boat", "fastboat", "boat", "fastboat", "boat", "boat" };
            for (int i = 0; i < ids.Length; i++)
            {
                // boats cruise in the open sea east of the big beach, south of Starfish Island
                float z = -440f + i * 95f;
                Vehicle b = VehicleFactory.Spawn(ids[i], new Vector3(790f + (i % 3) * 45f, 0.2f, z), (i % 2 == 0) ? 0f : 180f, false, true);
                if (b == null) continue;
                b.aiSpeed = 7f + i;
                b.aiTarget = new Vector3(b.transform.position.x, 0.2f, Mathf.Clamp(z + (i % 2 == 0 ? 220f : -220f), -480f, 110f));
                boats.Add(b);
            }
        }

        void UpdateBoats()
        {
            for (int i = boats.Count - 1; i >= 0; i--)
            {
                Vehicle b = boats[i];
                if (b == null || !b.IsAlive) { boats.RemoveAt(i); continue; }
                if (b.driver != null) continue;
                if (Vector3.Distance(b.transform.position, b.aiTarget) < 20f)
                {
                    float dir = b.transform.forward.z >= 0f ? -1f : 1f;
                    float z = Mathf.Clamp(b.transform.position.z + dir * 240f, -480f, 110f);
                    b.aiTarget = new Vector3(b.transform.position.x, 0.2f, z);
                }
            }
        }

        string RandomParkedId()
        {
            string[] ids = { "sedan", "suv", "coupe", "luxury", "taxi", "pickup", "minivan", "sport", "motorcycle", "sportbike", "chopper", "atv", "sedan", "taxi" };
            return ids[rng.Next(ids.Length)];
        }

        string RandomTrafficId()
        {
            string[] ids = { "sedan", "sedan", "taxi", "suv", "coupe", "luxury", "pickup", "minivan", "truck", "sport", "motorcycle", "sedan", "taxi", "ambulance", "sportbike", "chopper", "firetruck" };
            return ids[rng.Next(ids.Length)];
        }

        void Update()
        {
            if (InteriorManager.I != null && InteriorManager.I.Inside && !ShopPortals.Inside && !NetSession.HostingOthers) return;
            if ((OrtakoyMap.PlayerInside || NomiCity.On)) return;   // Vice City traffic / people pause while the player is in Ortaköy
            TrafficSignals.TickProps(Time.deltaTime);
            tick += Time.deltaTime;
            if (tick < 0.25f) return;
            tick = 0;
            if (GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 pp = ShopPortals.StreetPlayerPos;
            UpdateBoats();
            bool mirror = NetSession.Mirroring;   // online client: the host's traffic is shown instead

            for (int i = traffic.Count - 1; i >= 0; i--)
            {
                Vehicle v = traffic[i];
                if (v == null || !v.IsAlive) { traffic.RemoveAt(i); continue; }
                if (v.driver != null) continue;
                if (v == Vehicle.LastPlayerCar && !mirror && NetSession.NearestPlayerDist(v.transform.position, pp) < 600f) continue;   // the player's parked car stays where they left it
                if (mirror || (NetSession.NearestPlayerDist(v.transform.position, pp) > 280f && !v.missionTarget))
                {
                    traffic.RemoveAt(i);
                    Destroy(v.gameObject);
                    continue;
                }
                if (v.Rail != null && v.Rail.StuckFor > (v.Rail.Active ? 45f : 20f) && !v.claimed && !v.missionTarget && v.Rail.Route is NorthTrafficRoute && !v.Rail.Taken && OutOfSight(v.transform.position, pp))
                {
                    traffic.RemoveAt(i); Destroy(v.gameObject); continue;   // a wreck or a car that found no way: tidied up when nobody looks
                }
                if (v.Rail != null) continue;   // lane-locked (or a released wreck waiting to rejoin): no waypoint planning
                if (!v.hasNext && (v.aiTarget == Vector3.zero || Vector3.Distance(v.transform.position, v.aiTarget) < 9f))
                {
                    PlanRoute(v);
                }
            }
            // refill quickly: up to three new cars per tick when the streets are thin
            spawnAcc += 0.25f;
            if (spawnAcc >= 0.5f)
            {
                spawnAcc = 0f;
                int missing = mirror ? 0 : Mathf.RoundToInt(maxTraffic * 0.78f * Mathf.Min(1.8f, 0.6f + 0.4f * NetSession.CityPlayers)) - traffic.Count;
                for (int n = 0; n < Mathf.Min(3, missing); n++) SpawnTrafficCar();
            }

            for (int i = police.Count - 1; i >= 0; i--)
            {
                Vehicle v = police[i];
                if (v == null || !v.IsAlive) { police.RemoveAt(i); continue; }
                if (GameManager.I.Wanted <= 0 || NetSession.NearestPlayerDist(v.transform.position, pp) > 380f)
                {
                    police.RemoveAt(i);
                    Destroy(v.gameObject);
                }
            }
        }

        static bool OutOfSight(Vector3 p, Vector3 pp)
        {
            float d = NetSession.NearestPlayerDist(p, pp); if (d > 110f) return true; if (d < 22f) return false;
            Camera c = Camera.main; if (c == null || NetSession.HostingOthers) return false;
            Vector3 q = c.WorldToViewportPoint(p + Vector3.up); return q.z < -4f || q.x < -0.15f || q.x > 1.15f;
        }

        void SpawnTrafficCar(bool initial = false)
        {
            if (GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 pp = NetSession.SpawnFocus(ShopPortals.StreetPlayerPos);
            Vector3 pos = Vector3.zero; float yaw = 0f; Vector3 target = Vector3.zero;
            if (CityGenerator.UsingNew && CityGenerator.NorthRoads.Count > 0) { SpawnNorthCar(pp, initial); return; }
            if (pp.z > CityGenerator.NorthZ0 - 60f && CityGenerator.NorthRoads.Count > 0 && (pp.z > CityGenerator.NorthZ0 + 80f || rng.NextDouble() < 0.5))
            {
                SpawnNorthCar(pp, initial);
                return;
            }
            bool ok = false;
            for (int attempt = 0; attempt < 6 && !ok; attempt++)
            {
                GenerateRoadRun(pp, out pos, out yaw, out target, initial ? 25f : 70f);
                if (Vector3.Distance(pos, pp) < 28f) continue;
                // the player's own sight line: do not pop cars into existence right in front of the camera
                if (!initial && Vector3.Distance(pos, pp) < 60f) continue;
                // not inside a junction (the car would appear in the middle of crossing traffic)
                float along = Mathf.Abs(yaw) < 1f || Mathf.Abs(yaw - 180f) < 1f ? pos.z : pos.x;
                float local = Mathf.Repeat(along, 60f); if (local > 30f) local -= 60f;
                if (Mathf.Abs(local) < 14f) continue;
                // keep a real gap to the cars already in that lane
                if (Physics.CheckBox(pos + Vector3.up * 0.9f, new Vector3(1.4f, 0.8f, 9f), Quaternion.Euler(0f, yaw, 0f), 1 << Pedestrian.VehicleLayer, QueryTriggerInteraction.Ignore)) continue;
                ok = true;
            }
            if (!ok) return;
            Vehicle v = VehicleFactory.Spawn(RandomTrafficId(), pos, yaw, false, true);
            if (v == null) return;
            v.aiTarget = target;
            v.cruise = true;
            v.aiSpeed = 11f + (float)rng.NextDouble() * 6f;
            // lane-locked driving (GTA style): no more cars on the pavement or piling into each other
            bool zAxis = Mathf.Abs(yaw) < 1f || Mathf.Abs(yaw - 180f) < 1f;
            int h = zAxis ? (yaw < 90f ? 1 : -1) : (yaw < 180f ? 1 : -1);
            int roadIndex = Mathf.RoundToInt((zAxis ? pos.x : pos.z) / 60f);
            TrafficRail rail = v.gameObject.AddComponent<TrafficRail>();
            rail.Cruise = v.def != null && v.def.cls == VehicleClass.Truck ? 10f : 11.5f + (float)rng.NextDouble() * 3f;   // ~40-52 km/h
            v.Rail = rail;
            rail.Init(v, zAxis, roadIndex, h, rng.Next());
            v.netId = NetSession.NewNetId();
            traffic.Add(v);
        }

        /// <summary>4.15: puts a car (e.g. a mission fugitive) on the nearest curved street as lane-locked traffic.</summary>
        public bool PutOnStreets(Vehicle v, float cruise)
        {
            if (!CityGenerator.UsingNew || v == null) return false;
            int r, i; Vector3 pt, t;
            if (!CityGenerator.NearestRoadPoint(v.transform.position, out r, out i, out pt, out t)) return false;
            int d = Vector3.Dot(t, v.transform.forward) >= 0f ? 1 : -1;
            Vector3 pos = NorthTrafficRoute.LanePoint(r, i, d);
            TrafficRail rail = v.gameObject.AddComponent<TrafficRail>();
            rail.Cruise = cruise;
            v.Rail = rail;
            rail.InitRoute(v, new NorthTrafficRoute(rail, r, i, d), new List<Vector3> { pos }, rng.Next());
            return true;
        }

        /// <summary>A lane-locked car somewhere on the curved streets of Kuzey Vice around the player.</summary>
        void SpawnNorthCar(Vector3 pp, bool initial)
        {
            List<List<Vector3>> roads = CityGenerator.NorthRoads;
            for (int attempt = 0; attempt < (CityGenerator.UsingNew ? 40 : 10); attempt++)
            {
                int r = rng.Next(roads.Count);
                List<Vector3> pts = roads[r];
                if (pts.Count < 4) continue;
                bool ring = (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 4f;
                int i = 1 + rng.Next(pts.Count - 2);
                int d = ring || rng.NextDouble() < 0.5 ? 1 : -1;
                Vector3 pos = NorthTrafficRoute.LanePoint(r, i, d);
                float dist = Vector3.Distance(pos, pp);
                if (dist < (initial ? 25f : 60f) || dist > 190f || NorthNet.InJunction(pos, 5f)) continue;
                Vector3 fwd = pts[Mathf.Clamp(i + d, 0, pts.Count - 1)] - pts[Mathf.Clamp(i - d, 0, pts.Count - 1)]; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) continue;
                float yaw = Quaternion.LookRotation(fwd).eulerAngles.y;
                if (Physics.CheckBox(pos + Vector3.up * 0.9f, new Vector3(1.4f, 0.8f, 9f), Quaternion.Euler(0f, yaw, 0f), 1 << Pedestrian.VehicleLayer, QueryTriggerInteraction.Ignore)) continue;
                Vehicle v = VehicleFactory.Spawn(RandomTrafficId(), pos + Vector3.up * 0.1f, yaw, false, true);
                if (v == null) return;
                v.cruise = true;
                v.aiSpeed = 11f + (float)rng.NextDouble() * 6f;
                TrafficRail rail = v.gameObject.AddComponent<TrafficRail>();
                rail.Cruise = v.def != null && v.def.cls == VehicleClass.Truck ? 10f : 11.5f + (float)rng.NextDouble() * 3f;
                v.Rail = rail;
                rail.InitRoute(v, new NorthTrafficRoute(rail, r, i, d), new List<Vector3> { pos }, rng.Next());
                v.netId = NetSession.NewNetId();
                traffic.Add(v);
                return;
            }
        }

        /// <summary>
        /// A spot on a street around <paramref name="near"/>. The car's driving direction is independent of which side of
        /// the player it appears on, so about half of the traffic drives towards the player instead of away from them.
        /// </summary>
        void GenerateRoadRun(Vector3 near, out Vector3 pos, out float yaw, out Vector3 target, float minDist = 70f)
        {
            bool alongZ = rng.NextDouble() > 0.5;
            int laneDir = rng.NextDouble() > 0.5 ? 1 : -1;   // driving direction
            int side = rng.NextDouble() > 0.5 ? 1 : -1;      // appears ahead of / behind the player
            float dist = minDist + (float)rng.NextDouble() * (140f - minDist);
            if (alongZ)
            {
                int road = Mathf.Clamp(Mathf.RoundToInt((near.x + (float)rng.NextDouble() * 140f - 70f) / 60f), -8, 8);
                float x = road * 60f + (laneDir > 0 ? 3.2f : -3.2f);
                float z = Mathf.Clamp(near.z + side * dist, -470f, GameData.CityMaxZ - 10f);
                pos = new Vector3(x, 0.14f, z);
                yaw = laneDir > 0 ? 0f : 180f;
                target = new Vector3(x, 0.14f, Mathf.Clamp(z + laneDir * 160f, -475f, GameData.CityMaxZ - 5f));
            }
            else
            {
                int road = Mathf.Clamp(Mathf.RoundToInt((near.z + (float)rng.NextDouble() * 140f - 70f) / 60f), -8, GameData.GridMaxZ);
                float z = road * 60f + (laneDir > 0 ? -3.2f : 3.2f);
                float x = Mathf.Clamp(near.x + side * dist, -470f, 470f);
                pos = new Vector3(x, 0.14f, z);
                yaw = laneDir > 0 ? 90f : 270f;
                target = new Vector3(Mathf.Clamp(x + laneDir * 160f, -475f, 475f), 0.14f, z);
            }
        }

        /// <summary>
        /// Plans the next leg for an ambient car: the next junction ahead, where it goes straight (about 60 %) or turns.
        /// A turn is two waypoints (through the junction in the old lane, then out along the new lane), so cars follow
        /// the street grid instead of driving off straight until they hit something.
        /// </summary>
        void PlanRoute(Vehicle v)
        {
            Vector3 p = v.transform.position;
            float yawR = v.transform.eulerAngles.y * Mathf.Deg2Rad;
            float fx = Mathf.Sin(yawR), fz = Mathf.Cos(yawR);
            bool alongZ = Mathf.Abs(fz) >= Mathf.Abs(fx);
            int h = alongZ ? (fz >= 0f ? 1 : -1) : (fx >= 0f ? 1 : -1);
            const float y = 0.14f, lane = 3.2f;
            int roadMax = alongZ ? 8 : GameData.GridMaxZ, kMax = alongZ ? GameData.GridMaxZ : 8;
            int road = Mathf.Clamp(Mathf.RoundToInt((alongZ ? p.x : p.z) / 60f), -8, roadMax);
            float along = alongZ ? p.z : p.x;
            int k = h > 0 ? Mathf.CeilToInt((along + 14f) / 60f) : Mathf.FloorToInt((along - 14f) / 60f);
            v.hasNext = false;
            if (k < -8 || k > kMax)
            {
                // end of the street: turn back in the opposite lane
                v.aiTarget = alongZ ? new Vector3(road * 60f - h * lane, y, along - h * 50f) : new Vector3(along - h * 50f, y, road * 60f + h * lane);
                return;
            }
            float ic = k * 60f;
            bool straightOk = k + h >= -8 && k + h <= kMax;
            bool plusOk = road + 1 <= roadMax, minusOk = road - 1 >= -8;
            int turn = 0;
            if (!straightOk || rng.NextDouble() > 0.62)
            {
                if (plusOk && minusOk) turn = rng.NextDouble() < 0.5 ? 1 : -1;
                else if (plusOk) turn = 1;
                else if (minusOk) turn = -1;
            }
            if (turn == 0)
            {
                v.aiTarget = alongZ ? new Vector3(road * 60f + lane * h, y, ic) : new Vector3(ic, y, road * 60f - lane * h);
                return;
            }
            if (alongZ)
            {
                v.aiTarget = new Vector3(road * 60f + lane * h, y, ic - lane * turn);
                v.aiNext = new Vector3(road * 60f + 60f * turn, y, ic - lane * turn);
            }
            else
            {
                v.aiTarget = new Vector3(ic + lane * turn, y, road * 60f - lane * h);
                v.aiNext = new Vector3(ic + lane * turn, y, road * 60f + 60f * turn);
            }
            v.hasNext = true;
        }

        Vector3 PickTrafficTarget(Vector3 pos, float yaw)
        {
            bool alongZ = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) < 0.5f;
            float dirz = Mathf.Cos(yaw * Mathf.Deg2Rad) >= 0 ? 1f : -1f;
            float dirx = Mathf.Sin(yaw * Mathf.Deg2Rad) >= 0 ? 1f : -1f;
            if (alongZ)
            {
                int road = Mathf.Clamp(Mathf.RoundToInt(pos.x / 60f), -8, 8);
                float x = road * 60f + (dirz > 0 ? 3.2f : -3.2f);
                float z = pos.z + dirz * 130f;
                if (z > GameData.CityMaxZ - 10f || z < -470f) { z = pos.z - dirz * 130f; }
                return new Vector3(x, 0.14f, Mathf.Clamp(z, -475f, GameData.CityMaxZ - 5f));
            }
            else
            {
                int road = Mathf.Clamp(Mathf.RoundToInt(pos.z / 60f), -8, GameData.GridMaxZ);
                float z = road * 60f + (dirx > 0 ? -3.2f : 3.2f);
                float x = pos.x + dirx * 130f;
                if (x > 470f || x < -470f) { x = pos.x - dirx * 130f; }
                return new Vector3(Mathf.Clamp(x, -475f, 475f), 0.14f, z);
            }
        }

        public Vehicle SpawnMissionVehicle(string id, Vector3 pos, float yaw)
        {
            Vehicle v = VehicleFactory.Spawn(id, pos, yaw, false, false);
            if (v != null) v.missionTarget = true;
            return v;
        }

        private float policeSpawnTimer;

        /// <summary>Officers still sitting in squad cars (they count towards the wanted level's officer quota).</summary>
        public int PendingOfficers()
        {
            int n = 0;
            for (int i = 0; i < police.Count; i++) if (police[i] != null && police[i].IsAlive) n += police[i].carryOfficers;
            return n;
        }

        void DropOfficers(Vehicle car)
        {
            int n = car.carryOfficers;
            car.carryOfficers = 0;
            if (car.crew != null) car.crew.OfficersOut();
            if (GameManager.I == null || GameManager.I.Npcs == null) return;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = car.transform.position + car.transform.right * (i == 0 ? -2.4f : 2.4f) - car.transform.forward * 0.5f;
                GameManager.I.Npcs.SpawnPoliceAt(p);
            }
        }

        public void TickPolice(int wanted)
        {
            if (GameManager.I == null || GameManager.I.Player == null) return;
            if (wanted > 0 && Ferry.Stolen) return;   // out at sea: the police come in boats
            Vector3 pp = ShopPortals.StreetPlayerPos;
            if (wanted <= 0)
            {
                for (int i = police.Count - 1; i >= 0; i--)
                {
                    if (police[i] != null) Destroy(police[i].gameObject);
                }
                police.Clear();
                if (AudioManager.I != null) AudioManager.I.SetSiren(false);
                return;
            }

            bool dispatched = GameManager.I.PoliceDispatched;
            int cars = 0, tanks = 0;
            for (int i = 0; i < police.Count; i++)
            {
                Vehicle pv = police[i];
                if (pv == null || !pv.IsAlive) continue;
                if (pv.driver == null && !pv.DriverGone) { pv.aiTarget = pp; pv.roadChase = true; }
                if (pv.isTank) tanks++; else if (!pv.DriverGone) cars++;
                // squad cars that have reached the player let their officers out
                if (pv.carryOfficers > 0 && pv.driver == null)
                {
                    float d = Vector3.Distance(pv.transform.position, pp);
                    if (d < 16f || (d < 32f && pv.SpeedKmh < 20f)) DropOfficers(pv);
                }
            }

            int lvl = PoliceLevels.Clamp(wanted);
            int carsWanted = dispatched ? PoliceLevels.Cars[lvl] : 0;
            int tanksWanted = dispatched ? PoliceLevels.Tanks[lvl] : 0;
            policeSpawnTimer -= Time.deltaTime;
            if (policeSpawnTimer <= 0f && (cars < carsWanted || tanks < tanksWanted))
            {
                policeSpawnTimer = 2.4f;
                bool tank = cars >= carsWanted && tanks < tanksWanted;
                Vector3 pos; float yaw; Vector3 target;
                if (NomiCity.On) { if (!NomiCity.RoadRun(pp, 60f, 170f, out pos, out yaw)) return; }
                else GenerateRoadRun(pp, out pos, out yaw, out target);
                Vehicle v = VehicleFactory.Spawn(tank ? "tank" : "police", pos, yaw, false, true);
                if (v != null) v.netId = NetSession.NewNetId();
                if (v != null)
                {
                    v.aiTarget = pp;
                    v.roadChase = true;
                    v.aiSpeed = tank ? 10f : 24f;
                    if (tank)
                    {
                        v.isTank = true;
                        v.health = v.maxHealth = 900f;
                        v.gameObject.AddComponent<TankBrain>();
                        if (GameManager.I != null) GameManager.I.Notify("ZIRHLI TANK yolda!", UITheme.Bad);
                    }
                    else v.carryOfficers = 2;
                    police.Add(v);
                }
            }

            float nearest = 999f;
            for (int i = 0; i < police.Count; i++)
            {
                if (police[i] == null) continue;
                nearest = Mathf.Min(nearest, Vector3.Distance(police[i].transform.position, pp));
            }
            if (AudioManager.I != null) AudioManager.I.SetSiren(true, 1f - Mathf.Clamp01(nearest / 140f));
        }

        public void ClearAll()
        {
            for (int i = 0; i < traffic.Count; i++) if (traffic[i] != null) Destroy(traffic[i].gameObject);
            traffic.Clear();
            for (int i = 0; i < police.Count; i++) if (police[i] != null) Destroy(police[i].gameObject);
            police.Clear();
            for (int i = 0; i < boats.Count; i++) if (boats[i] != null) Destroy(boats[i].gameObject);
            boats.Clear();
        }
    }
}
