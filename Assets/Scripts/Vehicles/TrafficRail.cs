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
            path.Clear(); idx = 0; stops.Clear(); Gates.Clear(); Base = 0;
            path.AddRange(start);
            route.Extend(path, rng);
            Engage(path[0], 0f);
        }

        public bool Active { get; private set; }
        /// <summary>QA: why the car is slowed down right now (0 free, 1 light, 2 car ahead, 3 person ahead, 4 turn).</summary>
        public int Limiter { get; private set; }
        public float Speed { get; private set; }
        public float Cruise = 12f;
        /// <summary>Points already dropped from the path: Base + index names a path point for good.</summary>
        public int Base { get; private set; }
        /// <summary>Junctions ahead on the curved streets (NorthNet), nearest first.</summary>
        public readonly List<NorthNet.Gate> Gates = new List<NorthNet.Gate>();
        /// <summary>Seconds without moving (the traffic system clears cars that are stuck for long).</summary>
        public float StuckFor { get; private set; }
        /// <summary>Somebody drove this car after its driver lost it: it never goes back to traffic by itself.</summary>
        public bool Taken { get; private set; }
        Vector3 cur;                        // the place on the lane line; the car may be beside it while it overtakes
        float side, sideTo, passLeft, waitFor, curveCap = 99f, gapSpeed, carGapNow = 999f; Vehicle blocker; Pedestrian pedAhead;
        bool North { get { return Route is NorthTrafficRoute; } }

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
        bool blockerIsRail; int honks; Vehicle self;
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
            Active = true; cur = at; side = sideTo = passLeft = waitFor = 0f; StuckFor = 0f;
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
            if (path.Count - idx < (Route != null ? 12 : 4))
            {
                // drop what is behind us
                if (idx > 2) { path.RemoveRange(0, idx - 1); Base += idx - 1; idx = 1; }
                if (Route != null) Route.Extend(path, rng);
                else ExtendPath(AlongOf(path[path.Count - 1]));
            }

            float target = TargetSpeed(dt);
            float accel = target > Speed ? 3.2f : 9f;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);

            // advance along the polyline
            StuckFor = Speed < 0.3f ? StuckFor + dt : 0f;
            float step = Speed * dt, went = step;
            Vector3 pos = cur; pos.y = RoadY;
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
            cur = pos;
            while (Gates.Count > 0 && Base + idx > Gates[0].exit && Vector3.Dot(pos - Gates[0].exitAt, Gates[0].exitFwd) > v.def.length * 0.5f) { Gates[0].j.Leave(this, Gates[0]); Gates.RemoveAt(0); }
            // beside the lane while passing something that stands in the way
            if (passLeft > 0f) { passLeft -= went; if (passLeft <= 0f) sideTo = 0f; }
            float before = side; side = Mathf.MoveTowards(side, sideTo, went * 0.45f);
            if (Mathf.Abs(side) > 0.001f || before != side)
            {
                Vector3 hr = new Vector3(heading.z, 0f, -heading.x).normalized; pos += hr * side;
                if (went > 0.001f) heading = (heading.normalized + hr * (side - before) / went).normalized;
            }
            while (hasStop && Vector3.Dot(pos - CurStop.point, CurStop.fwd) > 0.5f) stops.RemoveAt(0);   // committed to that junction
            float pitchY = 0f;
            if (Route != null)
            {
                pos.y = Route.GroundY(pos); if (!North) cur.y = pos.y;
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
            if (Route != null && !North) target = Mathf.Min(target, Route is OrtakoyMap.Way ? ((OrtakoyMap.Way)Route).Cap : 9f);
            target = Mathf.Min(target, curveCap); if (passLeft > 0f) target = Mathf.Min(target, 6.5f);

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

            // junctions of the curved streets: ask, and stop at the line until there is room
            for (int i = 0; i < Gates.Count && i < 2; i++)
            {
                NorthNet.Gate g = Gates[i]; if (g.granted) continue;
                float d = ArcTo(g.entry - Base) - v.def.length * 0.5f;
                if (d > Speed * Speed / (2f * decel) + 9f) break;
                if (Time.time > g.asked) { g.asked = Time.time + 0.15f; g.granted = g.j.Ask(this, g); }
                if (!g.granted) { float b = BrakeTo(d - 0.4f, decel); if (b < target) { target = b; Limiter = 1; } break; }
            }

            // what is ahead on the lane, along the way the street bends
            scanTimer -= dt;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.1f; BuildAhead(8f + Speed * 2.4f, passLeft > 0f ? sideTo : side);
                pedGap = ScanPeople(); carGapNow = ScanVehicles(ghostTimer > 0f); curveCap = CurveCap(decel); if (Route is OrtakoyMap.Way && ((OrtakoyMap.Way)Route).OnRamp) curveCap = Mathf.Max(curveCap, 9f);
            }
            else { pedGap -= Speed * dt; carGapNow -= (Speed - gapSpeed) * dt; }
            float carGap = carGapNow > 900f ? 999f : carGapNow;
            if (pedGap < 900f) { float b = BrakeTo(pedGap - 1.8f, decel); if (b < target) { target = b; Limiter = 3; } }
            if (carGap < 900f)
            {
                float b = carGap < 1.6f ? 0f : Mathf.Sqrt(Mathf.Max(0f, gapSpeed * gapSpeed * 0.8f + 2f * decel * (carGap - 2.2f)));
                if (b < target) { target = b; Limiter = 2; }
            }

            // never wait forever behind another stopped traffic car (two left-turners facing each other ...):
            // after 4 s it squeezes past other traffic cars. Behind a crash or a parked player car it queues and honks,
            // and drives round it when the other lane is free.
            bool waiting = target < 0.3f && Speed < 0.3f && carGap < 900f && carGap <= pedGap;
            if (waiting && blockerIsRail) blockedTimer += dt; else blockedTimer = 0f;
            if (blockedTimer > 4f) { ghostTimer = 2.5f; blockedTimer = 0f; }
            if (ghostTimer > 0f) ghostTimer -= dt;
            bool stands = target < 0.3f && Speed < 0.3f && (Limiter == 3 || waiting && blocker != null && !blocker.OnRail);
            waitFor = stands ? waitFor + dt : 0f;
            if (Limiter == 3 && waitFor > 1.2f && pedAhead != null && Route != null) pedAhead.MoveAside();
            if (waitFor > (Limiter == 3 ? 6f : 2.5f) && North && passLeft <= 0f) { waitFor = 1f; TryPass(Limiter == 3 ? pedGap : carGap, Limiter == 3 ? 1f : blocker.def.length); }
            bool queued = waiting && !blockerIsRail && !(hasStop && TrafficSignals.State(CurStop.ix, CurStop.iz, CurStop.axisZ) != TrafficSignals.Light.Green);
            if (queued)
            {
                honkTimer -= dt;
                if (honkTimer <= 0f)
                {
                    honkTimer = 3f + (float)rng.NextDouble() * 5f;
                    GameManager g = GameManager.I;
                    if (AudioManager.I != null && g != null && g.Player != null && (pos - g.Player.transform.position).sqrMagnitude < 60f * 60f)
                    { AudioManager.I.PlaySfx(Sfx.Horn, pos, 0.5f, 0.85f + (float)rng.NextDouble() * 0.4f); RoadRage.Honked(GetComponent<Vehicle>(), blocker, ++honks); }
                }
            }
            else { honkTimer = 3f; if (!waiting) honks = 0; }   // only honk after a few seconds of being stuck
            if (self == null) self = GetComponent<Vehicle>(); if (self != null && self.hold) return 0f;   // its driver is out in the road
            return Mathf.Max(0f, target);
        }

        static float BrakeTo(float dist, float decel)
        {
            if (dist <= 0f) return 0f;
            return Mathf.Sqrt(2f * decel * dist);
        }

        // ---- the way ahead: the next metres of the path as points with their distance from the car
        static readonly Vector3[] way = new Vector3[40]; static readonly float[] arc = new float[40]; static int ways;
        void BuildAhead(float reach, float off)
        {
            Vector3 p = cur; float a = 0f; way[0] = Beside(p, idx < path.Count ? path[idx] - p : transform.forward, off); arc[0] = 0f; ways = 1;
            for (int i = idx; i < path.Count && ways < way.Length && a < reach; i++)
            {
                Vector3 d = path[i] - p; d.y = 0f; float m = d.magnitude; if (m < 0.05f) continue;
                a += m; way[ways] = Beside(path[i], d, off); arc[ways++] = a; p = path[i];
            }
        }
        static Vector3 Beside(Vector3 p, Vector3 d, float off) { if (Mathf.Abs(off) < 0.01f) return p; d.y = 0f; d.Normalize(); return p + new Vector3(d.z, 0f, -d.x) * off; }
        /// <summary>Distance along the way to the point nearest to q, if q is no further than lat beside it.</summary>
        static float OnWay(Vector3 q, float lat)
        {
            float best = 999f;
            for (int i = 0; i + 1 < ways; i++)
            {
                float ax = way[i].x, az = way[i].z, bx = way[i + 1].x - ax, bz = way[i + 1].z - az, l2 = bx * bx + bz * bz; if (l2 < 1e-4f) continue;
                float t = ((q.x - ax) * bx + (q.z - az) * bz) / l2; if (t < 0f && (i == 0 || t < -0.3f) || t > 1.3f) continue;
                t = Mathf.Clamp01(t); float dx = q.x - ax - bx * t, dz = q.z - az - bz * t;
                if (dx * dx + dz * dz < lat * lat) best = Mathf.Min(best, Mathf.Lerp(arc[i], arc[i + 1], t));
            }
            return best;
        }
        float ArcTo(int i)
        {
            Vector3 p = cur; float a = 0f;
            for (int k = idx; k <= i && k < path.Count; k++) { Vector3 d = path[k] - p; d.y = 0f; a += d.magnitude; p = path[k]; }
            return a;
        }
        /// <summary>The speed the bends ahead allow, braking in time for each of them.</summary>
        static float CurveCap(float decel)
        {
            float cap = 99f;
            for (int i = 1; i + 1 < ways; i++)
            {
                Vector3 a = way[i] - way[i - 1], b = way[i + 1] - way[i]; float l = (a.magnitude + b.magnitude) * 0.5f, k = Vector3.Angle(a, b) * Mathf.Deg2Rad; if (l < 0.3f || k < 0.02f) continue;
                float v2 = Mathf.Max(16f, 3.8f * l / k); cap = Mathf.Min(cap, Mathf.Sqrt(v2 + 2f * decel * 0.7f * Mathf.Max(0f, arc[i] - 1f)));
            }
            return cap;
        }

        /// <summary>Bumper-to-bumper distance to the next vehicle on our way, 999 if clear.</summary>
        float ScanVehicles(bool ignoreRail)
        {
            float best = 999f, reach = arc[ways - 1]; blockerIsRail = false; blocker = null; gapSpeed = 0f;
            Vector3 fwd = transform.forward, pos = way[0];
            List<Vehicle> all = Vehicle.All;
            for (int i = 0; i < all.Count; i++)
            {
                Vehicle o = all[i];
                if (o == null || o == v || o.def == null || o.def.boat) continue;
                Vector3 c = o.transform.position, d = c - pos; if (Mathf.Abs(d.y) > 4f) continue; d.y = 0f;
                if (d.sqrMagnitude > (reach + 7f) * (reach + 7f)) continue;
                Vector3 of = o.transform.forward; bool oRail = o.Rail != null && o.Rail.Active;
                if (ignoreRail && oRail && Vector3.Angle(fwd, of) > 30f) continue;
                float lat = (v.def.width + o.def.width) * 0.5f + 0.35f, half = o.def.length * 0.42f, a = 999f;
                for (int k = -1; k <= 1; k++) a = Mathf.Min(a, OnWay(c + of * half * k, lat));
                if (a > 900f || a < 0.05f) continue;
                float gap = a - v.def.length * 0.5f - 0.4f;
                if (gap < best)
                {
                    best = gap; blocker = o;
                    Vector3 vel = oRail ? of * o.Rail.Speed : o.rb != null && !o.rb.isKinematic ? o.rb.linearVelocity : Vector3.zero;
                    gapSpeed = Mathf.Max(0f, Vector3.Dot(vel, fwd));
                    // only a crossing / turning traffic car may be squeezed past; a queue in our own lane never is
                    blockerIsRail = oRail && Vector3.Angle(fwd, of) > 30f;
                }
            }
            return best;
        }

        /// <summary>People (and the player on foot) on the way of the car.</summary>
        float ScanPeople()
        {
            pedAhead = null; float best = 999f, reach = Mathf.Min(arc[ways - 1], 6f + Speed * 1.8f + v.def.length * 0.5f), lat = v.def.width * 0.5f + 0.65f;
            int n = Physics.OverlapSphereNonAlloc(way[0] + transform.forward * reach * 0.5f + Vector3.up, reach * 0.5f + 2f, buf, 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Pedestrian p = buf[i].GetComponentInParent<Pedestrian>();
                if (p == null || p.IsDead || Route is OrtakoyMap.Way && Mathf.Abs(p.transform.position.y - cur.y) > 2.5f) continue;
                float g = OnWay(p.transform.position, lat); if (g > reach || g < 0.05f) continue;
                if (g - v.def.length * 0.5f < best) { best = g - v.def.length * 0.5f; pedAhead = p; }
            }
            GameManager g0 = GameManager.I;
            if (g0 != null && g0.Player != null && !g0.InVehicle)
            {
                Vector3 q = g0.Player.transform.position; float g = Mathf.Abs(q.y - cur.y) < 3f ? OnWay(q, lat + 0.15f) : 999f;
                if (g <= reach && g > 0.05f) best = Mathf.Min(best, g - v.def.length * 0.5f);
            }
            return best;
        }

        /// <summary>Stands before someone who is crossing: the next one on the kerb lets it go first.</summary>
        public bool LetGo { get { return Active && waitFor > 0.8f && Limiter == 3; } }

        /// <summary>No room behind the junction for this car and those already on their way there?</summary>
        public bool ExitFull(NorthNet.Gate g, int ahead)
        {
            float need = v.def.length + 3f + ahead * 7.5f; Vector3 r = new Vector3(g.exitFwd.z, 0f, -g.exitFwd.x);
            foreach (Vehicle o in Vehicle.All)
            {
                if (o == null || o == v || o.def == null) continue;
                Vector3 d = o.transform.position - g.exitAt; float f = Vector3.Dot(d, g.exitFwd); if (f < -3f || f - o.def.length * 0.5f > need || Mathf.Abs(d.y) > 3f || Mathf.Abs(Vector3.Dot(d, r)) > 2.2f + f * 0.06f) continue;
                float sp = o.OnRail ? o.Rail.Speed : o.rb != null && !o.rb.isKinematic ? o.rb.linearVelocity.magnitude : 0f; if (sp < 2.5f) return true;
            }
            return false;
        }

        /// <summary>Drives round something that stands in our lane when the other lane is free long enough.</summary>
        void TryPass(float gap, float length)
        {
            float need = gap + length + v.def.length + 7f;
            foreach (NorthNet.Gate g in Gates) if (!g.granted && ArcTo(g.entry - Base) < need + 6f) return;
            BuildAhead(need + 26f, -5.9f);
            float a = arc[ways - 1]; bool free = true;
            foreach (Vehicle o in Vehicle.All)
            {
                if (o == null || o == v || o.def == null || o.def.boat || (o.transform.position - cur).sqrMagnitude > (a + 10f) * (a + 10f)) continue;
                for (int k = -1; k <= 1 && free; k++) if (OnWay(o.transform.position + o.transform.forward * o.def.length * 0.42f * k, (v.def.width + o.def.width) * 0.5f + 0.2f) < 900f) free = false;
                if (!free) break;
            }
            scanTimer = 0f;
            if (!free) return;
            sideTo = -5.9f; passLeft = need;
        }

        /// <summary>Hit, shot or jacked: become a free physics car (keeps its momentum).</summary>
        public void Release()
        {
            if (!Active) return;
            Active = false; foreach (NorthNet.Gate g in Gates) g.j.Leave(this, g); Gates.Clear();
            v.rb.isKinematic = false;
            v.rb.linearVelocity = transform.forward * Speed;
            v.cruise = false;
            v.hold = true;            // the shaken driver stops
            resumeTimer = 4f;
            Speed = 0f;
        }

        void Update()
        {
            if (Active || v == null || v.IsDead) return;
            if (v.driver != null) { Taken = true; return; }
            StuckFor += Time.deltaTime;
            if (v.DriverGone) return;   // nobody left to drive it
            if (Route != null)
            {
                if (Route is OrtakoyMap.Way && !Taken && !v.claimed) { resumeTimer -= Time.deltaTime; if (resumeTimer > 0f) return; resumeTimer = 1.5f; if (v.rb.linearVelocity.sqrMagnitude < 1f) BackOnWay(); return; }
                if (!North || Taken || v.claimed) return;   // off-grid map: a released car stays where it is
                resumeTimer -= Time.deltaTime; if (resumeTimer > 0f) return; resumeTimer = 1.5f;
                if (v.rb.linearVelocity.sqrMagnitude < 1f) Rejoin();
                return;
            }
            if (Taken) return;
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

        /// <summary>Istanbul: back onto the way it was on when it was hit.</summary>
        void BackOnWay()
        {
            if (transform.up.y < 0.85f) return; Vector3 p = transform.position; int b = -1; float bd = 100f;
            for (int i = Mathf.Max(0, idx - 2); i < path.Count; i++) { float d = (path[i] - p).sqrMagnitude; if (d < bd) { bd = d; b = i; } }
            if (b < 0) return; while (b + 1 < path.Count && (path[b] - p).sqrMagnitude < 49f) b++;
            Vector3 f = path[b] - p; f.y = 0f; if (Vector3.Angle(f, transform.forward) > 75f) return;
            path.RemoveRange(0, b); path.Insert(0, p); idx = 0; stops.Clear(); v.hold = false; v.cruise = true; Engage(p, 0f);
        }

        /// <summary>The shaken driver steers back into the nearest lane and drives on.</summary>
        void Rejoin()
        {
            if (transform.up.y < 0.85f) return;
            Vector3 p = transform.position; int road = -1; float at = 0f, bd = 13f;
            for (int r = 0; r < CityGenerator.NorthRoads.Count; r++) { float s, d = NorthNet.Near(r, p, out s); if (d < bd) { bd = d; road = r; at = s; } }
            if (road < 0 || NorthNet.InJunction(p)) return;
            int dr = NorthNet.IsRing(road) || Vector3.Dot(NorthNet.Dir(road, at), transform.forward) >= 0f ? 1 : -1; float len = NorthNet.Len(road), to = at + dr * 9f;
            if (!NorthNet.IsRing(road) && (to < 4f || to > len - 4f)) return;
            Vector3 q = NorthNet.At(road, to, dr), f = q - p; f.y = 0f; if (Vector3.Angle(f, transform.forward) > 75f) return;
            v.hold = false; v.cruise = true;
            path.Clear(); idx = 0; stops.Clear(); Gates.Clear(); Base = 0;
            p.y = NorthNet.Y; path.Add(p); path.Add(q);
            Route = new NorthTrafficRoute(this, road, to, dr, true); Route.Extend(path, rng); Engage(p, 0f);
        }

        void OnDestroy() { foreach (NorthNet.Gate g in Gates) g.j.Leave(this, g); }
    }
}
