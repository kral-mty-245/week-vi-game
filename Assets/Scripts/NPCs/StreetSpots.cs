using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.10: places in the street where people do things — bench seats and bus stops. MeshFactory registers each one
    /// when it builds the prop; pedestrians claim a seat (one person per seat) for their daily routine.
    /// </summary>
    public static class StreetSpots
    {
        public enum Kind { Bench, BusStop }

        public class Spot
        {
            public Kind kind;
            public Vector3 pos;          // ground position of the prop
            public Quaternion rot;       // prop rotation (people sit facing rot * back)
            public Vector3[] seats;      // where the root of a sitting person goes
            public Pedestrian[] sitters;
            public Pedestrian[] waiters = new Pedestrian[4];
            public Vector3 Forward { get { return rot * Vector3.back; } }
        }

        public static readonly List<Spot> All = new List<Spot>();
        static readonly HashSet<long> keys = new HashSet<long>();

        static long Key(Vector3 p) { return ((long)Mathf.RoundToInt(p.x * 2f) << 32) ^ (long)(Mathf.RoundToInt(p.z * 2f) & 0xffffffff); }

        public static void AddBench(Vector3 pos, float rotY) { Add(Kind.Bench, pos, rotY); }
        public static void AddBusStop(Vector3 pos, float rotY) { Add(Kind.BusStop, pos, rotY); }

        static void Add(Kind k, Vector3 pos, float rotY)
        {
            if (!keys.Add(Key(pos))) return;   // a broken bench is rebuilt in the same spot
            Spot s = new Spot { kind = k, pos = pos, rot = Quaternion.Euler(0f, rotY, 0f) };
            // seat top: bench 0.56, bus-stop bench 0.61; a seated rig has its hips 0.52 above its root
            if (k == Kind.Bench) s.seats = new[] { Local(s, -0.5f, 0.04f, 0.04f), Local(s, 0.5f, 0.04f, 0.04f) };
            else s.seats = new[] { Local(s, -1.0f, 0.09f, 0.22f), Local(s, 0f, 0.09f, 0.22f), Local(s, 1.0f, 0.09f, 0.22f) };
            s.sitters = new Pedestrian[s.seats.Length];
            All.Add(s);
        }

        static Vector3 Local(Spot s, float x, float y, float z) { return s.pos + s.rot * new Vector3(x, y, z); }

        /// <summary>Standing spot in front of a bus stop for waiter slot i.</summary>
        public static Vector3 WaitPoint(Spot s, int i)
        {
            float[] xs = { -1.7f, 1.8f, -0.6f, 0.8f };
            return s.pos + s.rot * new Vector3(xs[i % 4], 0f, -0.9f - (i >= 2 ? 0.5f : 0f));
        }

        public static void Clear() { All.Clear(); keys.Clear(); }

        /// <summary>Nearest spot of this kind with a free seat (or a free waiting slot) within range.</summary>
        public static Spot FindFree(Kind k, Vector3 near, float range, out int seat, bool standing = false)
        {
            seat = -1;
            Spot best = null; float bd = range * range;
            for (int i = 0; i < All.Count; i++)
            {
                Spot s = All[i];
                if (s.kind != k) continue;
                float d = (s.pos - near).sqrMagnitude;
                if (d > bd) continue;
                Pedestrian[] arr = standing ? s.waiters : s.sitters;
                int free = -1;
                for (int j = 0; j < arr.Length; j++) if (arr[j] == null) { free = j; break; }
                if (free < 0) continue;
                best = s; bd = d; seat = free;
            }
            return best;
        }
    }
}
