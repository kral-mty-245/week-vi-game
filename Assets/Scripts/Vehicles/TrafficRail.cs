using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Traffic lights for every junction of the 60 m street grid. Each junction cycles
    /// north-south green → amber → all red → east-west green → amber → all red, with a per-junction offset.
    /// The existing traffic-light props are lit to match.
    /// </summary>
    public static class TrafficSignals
    {
        public const float Cycle = 32f;
        const float Green = 13f, Amber = 2f, AllRed = 1f;

        public enum Light { Green, Amber, Red }

        static float Phase(int ix, int iz)
        {
            float offset = ((ix + 8) * 7 + (iz + 8) * 11) % 32;
            return Mathf.Repeat(Time.time + offset, Cycle);
        }

        /// <summary>The light shown to cars driving along the Z axis (north-south) or the X axis at junction (ix, iz).</summary>
        public static Light State(int ix, int iz, bool zAxis)
        {
            float t = Phase(ix, iz);
            if (!zAxis) t = Mathf.Repeat(t - (Green + Amber + AllRed), Cycle);
            if (t < Green) return Light.Green;
            if (t < Green + Amber) return Light.Amber;
            return Light.Red;
        }

        /// <summary>Seconds the axis stays red from now (0 if it is not red).</summary>
        public static float RedLeft(int ix, int iz, bool zAxis)
        {
            float t = Phase(ix, iz);
            if (!zAxis) t = Mathf.Repeat(t - (Green + Amber + AllRed), Cycle);
            if (t < Green + Amber) return 0f;
            return Cycle - t;
        }

        // ---- props
        struct Prop { public Renderer red, amber, green; public int ix, iz; public bool zAxis; }
        static readonly List<Prop> props = new List<Prop>();
        static float propTick;

        public static void Register(GameObject light, int ix, int iz, bool zAxis)
        {
            Prop p = new Prop { ix = ix, iz = iz, zAxis = zAxis };
            Transform t = light.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform c = t.GetChild(i);
                Renderer r = c.GetComponent<Renderer>();
                if (r == null) continue;
                if (c.name == "Red") p.red = r; else if (c.name == "Amber") p.amber = r; else if (c.name == "Green") p.green = r;
            }
            props.Add(p);
        }

        public static void Clear() { props.Clear(); }

        /// <summary>Lights the lamp of the current state on every prop (a few times a second).</summary>
        public static void TickProps(float dt)
        {
            propTick -= dt;
            if (propTick > 0f) return;
            propTick = 0.2f;
            for (int i = props.Count - 1; i >= 0; i--)
            {
                Prop p = props[i];
                if (p.red == null) { props.RemoveAt(i); continue; }
                Light s = State(p.ix, p.iz, p.zAxis);
                p.red.enabled = s == Light.Red;
                if (p.amber != null) p.amber.enabled = s == Light.Amber;
                if (p.green != null) p.green.enabled = s == Light.Green;
            }
        }
    }

    /// <summary>
    /// GTA-style ambient driving: the car is locked to its lane (kinematic, moved along the lane line and smooth
    /// junction curves), keeps its distance to whatever is ahead, stops at red lights and for people on the road.
    /// It can never mount the pavement or crash into other traffic. Hit it, shoot it or jack it and it turns into a
    /// normal physics car (Release); it rejoins its lane when it ends up straight in one again.
    /// </summary>
    public class TrafficRail : MonoBehaviour
    {
        public const float LaneOffset = 3.2f;
        const float RoadY = 0.04f;
        const float JunctionEdge = 8f;      // where the curve through a junction starts / ends
        const float StopLine = 12f;         // stop before the crosswalk (stripes are at 9.5 m)
        const float TurnSpeed = 6.5f;       // ~23 km/h through a corner

        /// <summary>Another map's street network (Ortaköy): appends the next path points instead of the Vice City grid.</summary>
        public interface IRailRoute { void Extend(List<Vector3> path, System.Random rng); float GroundY(Vector3 p); }
        public IRailRoute Route;

        /// <summary>Starts the car on an external route (no traffic lights, no grid).</summary>
        public void InitRoute(Vehicle owner, IRailRoute route, List<Vector3> start, int seed)
        {
            v = owner;
            rng = new System.Random(seed);
            Route = route;
            path.Clear(); idx = 0; stops.Clear();
            path.AddRange(start);
            route.Extend(path, rng);
            Engage(path[0], 0f);
        }

        public bool Active { get; private set; }
        /// <summary>QA: why the car is slowed down right now (0 free, 1 light, 2 car ahead, 3 person ahead, 4 turn).</summary>
        public int Limiter { get; private set; }
        public float Speed { get; private set; }
        public float Cruise = 12f;

        Vehicle v;
        readonly List<Vector3> path = new List<Vector3>(24);
        int idx;
        // lane state at the end of the planned path
        bool axisZ; int road; int dir;
        // junctions still ahead of the car, in order (the first one is the one it has to obey now)
        struct Stop { public Vector3 point, fwd; public int ix, iz; public bool axisZ, turn; }
        readonly List<Stop> stops = new List<Stop>(4);
        bool hasStop { get { return stops.Count > 0; } }
        Stop CurStop { get { return stops[0]; } }
        float blockedTimer, ghostTimer, scanTimer, resumeTimer, honkTimer;
        bool blockerIsRail;
        float pedGap = 999f;
        System.Random rng;
        static readonly Collider[] buf = new Collider[16];

        public static Vector3 LanePoint(bool zAxis, int roadIndex, int h, float along)
        {
            return zAxis ? new Vector3(roadIndex * 60f + LaneOffset * h, RoadY, along)
                         : new Vector3(along, RoadY, roadIndex * 60f - LaneOffset * h);
        }

        /// <summary>Puts the car on a lane: zAxis/roadIndex pick the street, h the driving direction.</summary>
        public void Init(Vehicle owner, bool zAxis, int roadIndex, int h, int seed)
        {
            v = owner;
            rng = new System.Random(seed);
            axisZ = zAxis; road = roadIndex; dir = h;
            Vector3 p = transform.position;
            float along = zAxis ? p.z : p.x;
            path.Clear(); idx = 0; stops.Clear();
            path.Add(LanePoint(axisZ, road, dir, along));
            ExtendPath(along);
            Engage(path[0], 0f);
        }

        void Engage(Vector3 at, float speed)
        {
            Active = true;
            Speed = speed;
            v.rb.isKinematic = true;
            v.rb.interpolation = RigidbodyInterpolation.Interpolate;
            transform.position = at;
            Vector3 d = path.Count > 1 ? path[1] - path[0] : transform.forward;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            idx = Mathf.Min(1, path.Count - 1);
        }

        /// <summary>Appends the next junction to the path: straight on (60 %), or a left/right turn on a curve.</summary>
        void ExtendPath(float along)
        {
            int k = dir > 0 ? Mathf.CeilToInt((along + JunctionEdge + 2f) / 60f) : Mathf.FloorToInt((along - JunctionEdge - 2f) / 60f);
            int kMax = axisZ ? GameData.GridMaxZ : 8, roadMax = axisZ ? 8 : GameData.GridMaxZ;
            if (axisZ && dir > 0 && k >= GameData.GridMaxZ && CityGenerator.NorthRoads.Count > 0)
            {
                int nr = NorthTrafficRoute.StartRoadAt(road * 60f);
                if (nr >= 0)
                {
                    // the street runs on past the last junction into Kuzey Vice
                    path.Add(LanePoint(true, road, 1, GameData.GridMaxZ * 60f - JunctionEdge));
                    path.Add(LanePoint(true, road, 1, GameData.GridMaxZ * 60f + JunctionEdge));
                    Route = new NorthTrafficRoute(this, nr, 0, 1);
                    Route.Extend(path, rng);
                    return;
                }
            }
            if (k < -8 || k > kMax) k = Mathf.Clamp(k, -8, kMax);
            float jc = k * 60f;
            Vector3 entry = LanePoint(axisZ, road, dir, jc - dir * JunctionEdge);
            path.Add(entry);

            bool straightOk = k + dir >= -8 && k + dir <= kMax;
            int turn = 0;   // new direction along the other axis
            if (!straightOk || rng.NextDouble() > 0.6)
            {
                bool plus = road + 1 <= roadMax, minus = road - 1 >= -8;
                if (plus && minus) turn = rng.NextDouble() < 0.5 ? 1 : -1;
                else turn = plus ? 1 : -1;
            }

            stops.Add(new Stop
            {
                point = LanePoint(axisZ, road, dir, jc - dir * StopLine),
                fwd = LaneForward(axisZ, dir),
                ix = axisZ ? road : k,
                iz = axisZ ? k : road,
                axisZ = axisZ,
                turn = turn != 0
            });

            if (turn == 0)
            {
                path.Add(LanePoint(axisZ, road, dir, jc + dir * JunctionEdge));
                path.Add(LanePoint(axisZ, road, dir, jc + dir * 30f));
                return;
            }
            // curve: quadratic Bezier from the entry to the exit, controlled by the crossing point of both lanes
            bool newAxis = !axisZ;
            int newRoad = k;
            int newDir = turn;
            float exitAlong = road * 60f + newDir * JunctionEdge;
            Vector3 exit = LanePoint(newAxis, newRoad, newDir, exitAlong);
            Vector3 ctrl = axisZ ? new Vector3(entry.x, RoadY, exit.z) : new Vector3(exit.x, RoadY, entry.z);
            for (int i = 1; i <= 8; i++)
            {
                float t = i / 8f;
                Vector3 a = Vector3.Lerp(entry, ctrl, t), b = Vector3.Lerp(ctrl, exit, t);
                path.Add(Vector3.Lerp(a, b, t));
            }
            axisZ = newAxis; road = newRoad; dir = newDir;
            path.Add(LanePoint(axisZ, road, dir, exitAlong + dir * 22f));
        }

        /// <summary>From a north route back onto the grid (the next ExtendPath continues from the path end).</summary>
        public void JoinGrid(bool zAxis, int roadIndex, int h) { Route = null; axisZ = zAxis; road = roadIndex; dir = h; }

        float AlongOf(Vector3 p) { return axisZ ? p.z : p.x; }

        void FixedUpdate()
        {
            if (!Active || v == null || v.IsDead) return;
            float dt = Time.fixedDeltaTime;

            // keep the path a little ahead of the car
            if (path.Count - idx < 4)
            {
                // drop what is behind us
                if (idx > 2) { path.RemoveRange(0, idx - 1); idx = 1; }
                if (Route != null) Route.Extend(path, rng);
                else ExtendPath(AlongOf(path[path.Count - 1]));
            }

            float target = TargetSpeed(dt);
            float accel = target > Speed ? 3.2f : 9f;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);

            // advance along the polyline
            float step = Speed * dt;
            Vector3 pos = v.rb.position; pos.y = RoadY;
            Vector3 heading = transform.forward;
            int guard = 0;
            while (step > 0f && idx < path.Count && guard++ < 32)
            {
                Vector3 to = path[idx] - pos; to.y = 0f;
                float d = to.magnitude;
                if (d <= step)
                {
                    pos = path[idx]; step -= d; idx++;
                    if (d > 0.01f) heading = to / d;
                }
                else
                {
                    heading = to / d;
                    pos += heading * step; step = 0f;
                }
            }
            while (hasStop && Vector3.Dot(pos - CurStop.point, CurStop.fwd) > 0.5f) stops.RemoveAt(0);   // committed to that junction
            float pitchY = 0f;
            if (Route != null)
            {
                pos.y = Route.GroundY(pos);
                Vector3 hf = new Vector3(heading.x, 0f, heading.z).normalized;
                pitchY = (Route.GroundY(pos + hf * 2f) - Route.GroundY(pos - hf * 2f)) / 4f;
            }
            v.rb.MovePosition(pos);
            if (Speed > 0.05f && heading.sqrMagnitude > 0.01f)
            {
                Vector3 hz = new Vector3(heading.x, 0f, heading.z).normalized;
                Quaternion want = Quaternion.LookRotation(new Vector3(hz.x, pitchY, hz.z));
                v.rb.MoveRotation(Quaternion.Slerp(v.rb.rotation, want, Mathf.Clamp01(dt * 10f)));
            }
        }

        static Vector3 LaneForward(bool zAxis, int h)
        {
            if (h == 0) return Vector3.zero;
            return zAxis ? new Vector3(0, 0, h) : new Vector3(h, 0, 0);
        }

        /// <summary>The speed the car may drive now: cruise, slowed for turns, red lights and anything in its way.</summary>
        float TargetSpeed(float dt)
        {
            if (v.hold) return 0f;
            float target = Cruise;
            Limiter = 0;
            Vector3 pos = transform.position;
            Vector3 fwd = transform.forward;
            const float decel = 5.5f;

            // corners: slow down on the approach and through the curve
            if (hasStop && CurStop.turn)
            {
                float dTurn = Mathf.Max(0f, Vector3.Distance(pos, CurStop.point) - 2f);
                target = Mathf.Min(target, Mathf.Sqrt(TurnSpeed * TurnSpeed + 2f * decel * dTurn));
            }
            if (InCurve()) target = Mathf.Min(target, TurnSpeed);

            // red / amber light ahead
            if (hasStop)
            {
                Stop st = CurStop;
                TrafficSignals.Light s = TrafficSignals.State(st.ix, st.iz, st.axisZ);
                float dStop = Vector3.Dot(st.point - pos, st.fwd) - v.def.length * 0.5f;
                bool mustStop = s == TrafficSignals.Light.Red || (s == TrafficSignals.Light.Amber && dStop > Speed * 1.2f + 2f);
                if (mustStop && dStop > -1f && dStop < 70f)
                {
                    float b = BrakeTo(dStop, decel);
                    if (b < target) { target = b; Limiter = 1; }
                }
            }

            // what is ahead on the lane
            scanTimer -= dt;
            if (scanTimer <= 0f) { scanTimer = 0.1f; pedGap = ScanPeople(pos, fwd); }
            float carGap = ScanVehicles(pos, fwd, ghostTimer > 0f);
            float gap = Mathf.Min(pedGap, carGap);
            if (gap < 999f)
            {
                float b = BrakeTo(gap - 2.2f, decel);
                if (b < target) { target = b; Limiter = carGap <= pedGap ? 2 : 3; }
            }

            // never wait forever behind another stopped traffic car (two left-turners facing each other ...):
            // after 4 s it squeezes past other traffic cars. Behind a crash or a parked player car it queues and honks.
            bool waiting = target < 0.3f && Speed < 0.3f && carGap < 999f && carGap <= pedGap;
            if (waiting && blockerIsRail) blockedTimer += dt; else blockedTimer = 0f;
            if (blockedTimer > 4f) { ghostTimer = 2.5f; blockedTimer = 0f; }
            if (ghostTimer > 0f) ghostTimer -= dt;
            bool queued = waiting && !blockerIsRail && !(hasStop && TrafficSignals.State(CurStop.ix, CurStop.iz, CurStop.axisZ) != TrafficSignals.Light.Green);
            if (queued)
            {
                honkTimer -= dt;
                if (honkTimer <= 0f)
                {
                    honkTimer = 3f + (float)rng.NextDouble() * 5f;
                    GameManager g = GameManager.I;
                    if (AudioManager.I != null && g != null && g.Player != null && (pos - g.Player.transform.position).sqrMagnitude < 60f * 60f)
                        AudioManager.I.PlaySfx(Sfx.Horn, pos, 0.5f, 0.85f + (float)rng.NextDouble() * 0.4f);
                }
            }
            else honkTimer = 3f;   // only honk after a few seconds of being stuck
            return Mathf.Max(0f, target);
        }

        static float BrakeTo(float dist, float decel)
        {
            if (dist <= 0f) return 0f;
            return Mathf.Sqrt(2f * decel * dist);
        }

        bool InCurve()
        {
            if (idx <= 0 || idx >= path.Count) return false;
            Vector3 a = path[idx - 1], b = path[idx];
            // curve points sit off both lane lines; straight parts are axis aligned
            return Mathf.Abs(a.x - b.x) > 0.05f && Mathf.Abs(a.z - b.z) > 0.05f;
        }

        /// <summary>Distance to the nearest vehicle in our lane corridor (bumper to bumper), 999 if clear.</summary>
        float ScanVehicles(Vector3 pos, Vector3 fwd, bool ignoreRail)
        {
            float best = 999f;
            blockerIsRail = false;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float reach = 8f + Speed * 2.2f;
            List<Vehicle> all = Vehicle.All;
            for (int i = 0; i < all.Count; i++)
            {
                Vehicle o = all[i];
                if (o == null || o == v || o.def == null || o.def.boat) continue;
                bool oRail = o.Rail != null && o.Rail.Active;
                if (ignoreRail && oRail && Vector3.Angle(fwd, o.transform.forward) > 30f) continue;
                Vector3 d = o.transform.position - pos; d.y = 0f;
                if (d.sqrMagnitude > (reach + 6f) * (reach + 6f)) continue;
                float along = Vector3.Dot(d, fwd);
                if (along <= 0f) continue;
                float lat = Mathf.Abs(Vector3.Dot(d, right));
                float halfW = v.def.width * 0.5f + o.def.width * 0.5f + 0.35f;
                // a car turning across our path shows up sideways: use its length as width too
                float oHalf = Mathf.Abs(Vector3.Dot(o.transform.forward, right)) * o.def.length * 0.5f;
                if (lat > Mathf.Max(halfW, v.def.width * 0.5f + oHalf + 0.3f)) continue;
                float gap = along - v.def.length * 0.5f - o.def.length * 0.5f;
                if (gap < best)
                {
                    best = gap;
                    // only a crossing / turning traffic car may be squeezed past; a queue in our own lane never is
                    blockerIsRail = oRail && Vector3.Angle(fwd, o.transform.forward) > 30f;
                }
            }
            return best;
        }

        /// <summary>People (and the player on foot) in front of the car.</summary>
        float ScanPeople(Vector3 pos, Vector3 fwd)
        {
            float best = 999f;
            float reach = 6f + Speed * 1.6f;
            Vector3 center = pos + fwd * (v.def.length * 0.5f + reach * 0.5f) + Vector3.up;
            Vector3 half = new Vector3(v.def.width * 0.5f + 0.6f, 1f, reach * 0.5f);
            int n = Physics.OverlapBoxNonAlloc(center, half, buf, Quaternion.LookRotation(fwd), 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Pedestrian p = buf[i].GetComponentInParent<Pedestrian>();
                if (p == null || p.IsDead) continue;
                float g = Vector3.Dot(p.transform.position - pos, fwd) - v.def.length * 0.5f;
                if (g < best) best = g;
            }
            GameManager g0 = GameManager.I;
            if (g0 != null && g0.Player != null && !g0.InVehicle)
            {
                Vector3 d = g0.Player.transform.position - pos; d.y = 0f;
                float along = Vector3.Dot(d, fwd);
                float lat = Mathf.Abs(Vector3.Dot(d, new Vector3(fwd.z, 0f, -fwd.x)));
                if (along > 0f && along < reach + v.def.length && lat < v.def.width * 0.5f + 0.8f)
                    best = Mathf.Min(best, along - v.def.length * 0.5f);
            }
            return best;
        }

        /// <summary>Hit, shot or jacked: become a free physics car (keeps its momentum).</summary>
        public void Release()
        {
            if (!Active) return;
            Active = false;
            v.rb.isKinematic = false;
            v.rb.linearVelocity = transform.forward * Speed;
            v.cruise = false;
            v.hold = true;            // the shaken driver stops
            resumeTimer = 4f;
            Speed = 0f;
        }

        void Update()
        {
            if (Active || v == null || v.IsDead || v.driver != null) return;
            if (Route != null) return;   // off-grid map: a released car stays where it is
            // rejoin the traffic when the car stands straight in a lane again
            resumeTimer -= Time.deltaTime;
            if (resumeTimer > 0f) return;
            resumeTimer = 2f;
            if (v.rb.linearVelocity.sqrMagnitude > 1f) return;
            Vector3 p = transform.position;
            Vector3 f = transform.forward;
            bool z = Mathf.Abs(f.z) > Mathf.Abs(f.x);
            int h = z ? (f.z > 0 ? 1 : -1) : (f.x > 0 ? 1 : -1);
            int r = Mathf.RoundToInt((z ? p.x : p.z) / 60f);
            if (r < -8 || r > 8) return;
            Vector3 lane = LanePoint(z, r, h, z ? p.z : p.x);
            if ((new Vector2(lane.x - p.x, lane.z - p.z)).magnitude > 1.4f) return;
            if (Vector3.Angle(f, LaneForward(z, h)) > 25f) return;
            float along = z ? p.z : p.x;
            // not in the middle of a junction
            float local = Mathf.Repeat(along, 60f); if (local > 30f) local -= 60f;
            if (Mathf.Abs(local) < 10f) return;
            v.hold = false;
            v.cruise = true;
            axisZ = z; road = r; dir = h;
            path.Clear(); idx = 0; stops.Clear();
            path.Add(lane);
            ExtendPath(along);
            Engage(lane, 0f);
        }
    }
}
