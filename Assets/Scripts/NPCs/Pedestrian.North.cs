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
            // never a point that lies on another street: the nearest free one along this pavement
            int n = CityGenerator.NorthRoads[road].Count; Vector3 p = Vector3.zero;
            for (int k = 0; k < 17; k++)
            {
                int i = Mathf.Clamp(idx + (k % 2 == 0 ? k / 2 : -(k + 1) / 2), 0, n - 1);
                p = CityGenerator.NorthRoads[road][i] + NorthNormal(road, i) * side * NorthWalkOffset;
                if (NorthNet.Clear(p, road) > 0.8f) break;
            }
            p.y = y;
            return p;
        }

        float senseT, roadT, kerbT; bool onRoad, pushed, carNear; Vector3 asideTo;
        /// <summary>A car has been waiting for this one: off the street, now.</summary>
        public void MoveAside() { if (!pushed && onRoad) { pushed = true; int r, i; float s; if (NearestNorthRoad(transform.position, out r, out i, out s)) asideTo = NorthSidewalkPoint(r, i, s, transform.position.y); } }

        /// <summary>Looks before stepping off the kerb, crosses without dawdling and never stands about in the street.</summary>
        bool RoadSense(float dt)
        {
            if (isPolice || hostile || CityGenerator.NorthRoads.Count == 0 || (OrtakoyMap.PlayerInside || NomiCity.On)) return false;
            Vector3 p = transform.position;
            senseT -= dt;
            if (senseT <= 0f)
            {
                senseT = 0.2f + (float)rng.NextDouble() * 0.1f;
                if (!CityGenerator.InNorth(p) || p.y > 3f) { onRoad = carNear = false; }
                else
                {
                    onRoad = NorthNet.Clear(p, -1) < -0.15f; carNear = false;
                    if (!onRoad && activity == Act.None) { Vector3 q = p + transform.forward * 1.7f; if (NorthNet.Clear(q, -1) < 0f) carNear = CarComing(p + transform.forward * 5f); }
                }
            }
            if (onRoad)
            {
                kerbT = 0f; roadT += dt; if (activity != Act.None) EndActivity(true);
                if (roadT > 11f) MoveAside();
                if (!pushed) return false;
                Vector3 d = asideTo - p; d.y = 0f; if (d.magnitude < 0.6f) { roadT = 0f; pushed = false; return false; }
                Move(d.normalized, 3.8f, dt); rig.anim.SetMove(3.8f, true); return true;
            }
            roadT = 0f; pushed = false;
            if (carNear && kerbT < 9f) { kerbT += dt; rig.anim.SetMove(0f, true); return true; }
            if (!carNear) kerbT = 0f;
            return false;
        }
        static bool CarComing(Vector3 to)
        {
            foreach (Vehicle v in Vehicle.All)
            {
                if (v == null || v.SpeedKmh < 9f && !(v.Rail != null && v.Rail.LetGo)) continue; Vector3 d = to - v.transform.position; d.y = 0f; float m = d.magnitude;
                if (m < 6f + v.SpeedKmh * 0.38f && Vector3.Dot(d, v.transform.forward) > m * 0.55f) return true;
            }
            return false;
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
