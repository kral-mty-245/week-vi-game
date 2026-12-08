using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Kuzey Vice: the streets curve, so walkers follow the pavement of their road instead of a block ring.</summary>
    public partial class Pedestrian
    {
        const float NorthWalkOffset = 9.1f;   // road half width 7 + half the 4.2 m pavement
        int nRoad = -1, nIdx, nDir = 1; float nSide = 1f;

        /// <summary>Nearest point on any north road to p: road index, point index and which side of the road p is on.</summary>
        public static bool NearestNorthRoad(Vector3 p, out int road, out int idx, out float side)
        {
            road = -1; idx = 0; side = 1f;
            float bd = float.MaxValue;
            List<List<Vector3>> roads = CityGenerator.NorthRoads;
            for (int r = 0; r < roads.Count; r++)
                for (int i = 0; i < roads[r].Count; i++)
                {
                    float dx = roads[r][i].x - p.x, dz = roads[r][i].z - p.z, d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; road = r; idx = i; }
                }
            if (road < 0) return false;
            Vector3 n = NorthNormal(road, idx);
            side = Vector3.Dot(p - roads[road][idx], n) >= 0f ? 1f : -1f;
            return true;
        }

        static Vector3 NorthNormal(int road, int idx)
        {
            List<Vector3> pts = CityGenerator.NorthRoads[road];
            Vector3 a = pts[Mathf.Max(0, idx - 1)], b = pts[Mathf.Min(pts.Count - 1, idx + 1)];
            Vector3 t = b - a; t.y = 0f;
            if (t.sqrMagnitude < 0.001f) t = Vector3.forward;
            t.Normalize();
            return new Vector3(t.z, 0f, -t.x);
        }

        /// <summary>A pavement point beside a north road.</summary>
        public static Vector3 NorthSidewalkPoint(int road, int idx, float side, float y)
        {
            Vector3 p = CityGenerator.NorthRoads[road][idx] + NorthNormal(road, idx) * side * NorthWalkOffset;
            p.y = y;
            return p;
        }

        Vector3 NorthWalkTarget()
        {
            List<List<Vector3>> roads = CityGenerator.NorthRoads;
            if (nRoad < 0 || nRoad >= roads.Count)
            {
                if (!NearestNorthRoad(transform.position, out nRoad, out nIdx, out nSide)) { nRoad = -1; return Home; }
                nDir = rng.NextDouble() < 0.5 ? 1 : -1;
            }
            List<Vector3> pts = roads[nRoad];
            bool loop = (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 4f;   // the roundabout ring
            int step = 2 + rng.Next(3);
            int next = nIdx + nDir * step;
            if (loop) next = (next % pts.Count + pts.Count) % pts.Count;
            else if (next < 0 || next >= pts.Count)
            {
                // at the end of the street: usually turn back, sometimes carry on along whatever road is here
                int r, i; float s;
                if (rng.NextDouble() < 0.5 && NearestNorthRoad(pts[Mathf.Clamp(next, 0, pts.Count - 1)], out r, out i, out s) && r != nRoad)
                {
                    nRoad = r; nIdx = i; nSide = s; nDir = rng.NextDouble() < 0.5 ? 1 : -1;
                    return NorthSidewalkPoint(nRoad, nIdx, nSide, Home.y);
                }
                nDir = -nDir;
                next = Mathf.Clamp(nIdx + nDir * step, 0, pts.Count - 1);
            }
            nIdx = next;
            Vector3 q = NorthSidewalkPoint(nRoad, nIdx, nSide, Home.y);
            q += new Vector3(((float)rng.NextDouble() - 0.5f) * 1.2f, 0f, ((float)rng.NextDouble() - 0.5f) * 1.2f);
            return q;
        }
    }
}
