using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Lane-locked traffic on the curved streets of Kuzey Vice: follows a road polyline in the right-hand lane, at its
    /// end takes a connecting road (fork, T-junction, the roundabout, counter-clockwise) or drops back onto the old grid.
    /// </summary>
    public class NorthTrafficRoute : TrafficRail.IRailRoute
    {
        const float Lane = 3.2f, Y = 0.04f;
        readonly TrafficRail rail;
        int road, idx, dir, ringSteps, cameFrom = -1;

        public NorthTrafficRoute(TrafficRail rail, int road, int idx, int dir) { this.rail = rail; this.road = road; this.idx = idx; this.dir = dir; }

        static List<List<Vector3>> R { get { return CityGenerator.NorthRoads; } }
        static bool IsRing(int r) { List<Vector3> p = R[r]; return (p[0] - p[p.Count - 1]).sqrMagnitude < 4f; }

        public static Vector3 LanePoint(int r, int i, int d)
        {
            List<Vector3> p = R[r];
            Vector3 a = p[Mathf.Clamp(i - d, 0, p.Count - 1)], b = p[Mathf.Clamp(i + d, 0, p.Count - 1)];
            Vector3 t = b - a; t.y = 0f;
            if (t.sqrMagnitude < 0.001f) t = Vector3.forward;
            t.Normalize();
            Vector3 right = new Vector3(t.z, 0f, -t.x);
            Vector3 q = p[i] + right * Lane; q.y = Y;
            return q;
        }

        public float GroundY(Vector3 p) { return Y; }

        public void Extend(List<Vector3> path, System.Random rng)
        {
            for (int n = 0; n < 6; n++)
            {
                if (R.Count == 0) return;
                List<Vector3> pts = R[road];
                if (IsRing(road))
                {
                    idx = (idx + 1) % pts.Count; dir = 1;   // counter-clockwise
                    ringSteps++;
                    path.Add(LanePoint(road, idx, 1));
                    // leave at an exit (not the one we came in by), at the latest after nearly a full lap
                    int ex; int exDir;
                    if (ringSteps > 4 && ExitAt(pts[idx], road, out ex, out exDir) && ex != cameFrom && (rng.NextDouble() < 0.45 || ringSteps > 34))
                    {
                        cameFrom = road; road = ex; dir = exDir; idx = exDir > 0 ? 0 : R[ex].Count - 1;
                        path.Add(LanePoint(road, idx, dir));
                    }
                    continue;
                }
                int next = idx + dir;
                if (next >= 0 && next < pts.Count) { idx = next; path.Add(LanePoint(road, idx, dir)); continue; }
                // end of this road
                Vector3 end = pts[idx];
                if (end.z < 975f && !CityGenerator.UsingNew)
                {
                    // back onto the old city's street grid, southbound
                    int gr = Mathf.RoundToInt(end.x / 60f);
                    path.Add(TrafficRail.LanePoint(true, gr, -1, 930f));
                    rail.JoinGrid(true, gr, -1);
                    return;
                }
                int nr, ni, nd;
                if (Connect(end, road, rng, out nr, out ni, out nd))
                {
                    cameFrom = road; road = nr; idx = ni; dir = nd; ringSteps = 0;
                    path.Add(LanePoint(road, idx, dir));
                    continue;
                }
                // dead end: U-turn into the other lane
                dir = -dir;
                path.Add(LanePoint(road, idx, dir));
            }
        }

        /// <summary>A road that starts or ends right at this ring point.</summary>
        static bool ExitAt(Vector3 p, int ring, out int road, out int d)
        {
            road = -1; d = 1;
            for (int r = 0; r < R.Count; r++)
            {
                if (r == ring || IsRing(r)) continue;
                List<Vector3> q = R[r];
                if ((q[0] - p).sqrMagnitude < 81f) { road = r; d = 1; return true; }
                if ((q[q.Count - 1] - p).sqrMagnitude < 81f) { road = r; d = -1; return true; }
            }
            return false;
        }

        /// <summary>Another road touching this end point: an end (fork), any point (T-junction) or the roundabout.</summary>
        static bool Connect(Vector3 end, int from, System.Random rng, out int road, out int idx, out int d)
        {
            road = -1; idx = 0; d = 1;
            List<int> cr = new List<int>(), ci = new List<int>(), cd = new List<int>();
            for (int r = 0; r < R.Count; r++)
            {
                if (r == from) continue;
                List<Vector3> q = R[r];
                bool ring = IsRing(r);
                int best = -1; float bd = ring ? 196f : 324f;
                for (int i = 0; i < q.Count; i++) { float dd = (q[i] - end).sqrMagnitude; if (dd < bd) { bd = dd; best = i; } }
                if (best < 0) continue;
                if (ring) { cr.Add(r); ci.Add(best); cd.Add(1); continue; }
                if (best <= 1) { cr.Add(r); ci.Add(0); cd.Add(1); }
                else if (best >= q.Count - 2) { cr.Add(r); ci.Add(q.Count - 1); cd.Add(-1); }
                else { cr.Add(r); ci.Add(best); cd.Add(rng.NextDouble() < 0.5 ? 1 : -1); }   // a T: turn either way
            }
            if (cr.Count == 0) return false;
            int k = rng.Next(cr.Count);
            road = cr[k]; idx = ci[k]; d = cd[k];
            return true;
        }

        /// <summary>A grid car heading north that reaches the city's edge on one of these streets continues into Kuzey Vice.</summary>
        public static int StartRoadAt(float x)
        {
            for (int r = 0; r < R.Count; r++)
            {
                if (IsRing(r)) continue;
                Vector3 s = R[r][0];
                if (s.z < 975f && Mathf.Abs(s.x - x) < 6f) return r;
            }
            return -1;
        }
    }
}
