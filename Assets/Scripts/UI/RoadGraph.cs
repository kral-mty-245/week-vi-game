using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The Vice road network as one graph for the GPS: the 60 m grid junctions plus every curved road of
    /// Kuzey Vice (CityGenerator.NorthRoads), joined where they meet. A* over it gives a street route.
    /// </summary>
    public static class RoadGraph
    {
        static readonly List<Vector3> nodes = new List<Vector3>();
        static readonly List<List<int>> adj = new List<List<int>>();
        static int builtFor = -1;

        static int Add(Vector3 p) { nodes.Add(new Vector3(p.x, 0.05f, p.z)); adj.Add(new List<int>(4)); return nodes.Count - 1; }
        static void Link(int a, int b) { if (a == b || adj[a].Contains(b)) return; adj[a].Add(b); adj[b].Add(a); }

        static void Build()
        {
            nodes.Clear(); adj.Clear();
            const int iMin = -8, iMax = 8, jMin = -8, jMax = GameData.GridMaxZ;
            int W = iMax - iMin + 1;
            bool grid = !CityGenerator.UsingNew;   // 4.15: the new city has no grid streets
            if (grid) for (int j = jMin; j <= jMax; j++) for (int i = iMin; i <= iMax; i++) Add(new Vector3(i * 60f, 0f, j * 60f));
            if (grid) for (int j = jMin; j <= jMax; j++) for (int i = iMin; i <= iMax; i++)
            {
                int id = (j - jMin) * W + (i - iMin);
                if (i < iMax) Link(id, id + 1);
                if (j < jMax) Link(id, id + W);
            }
            int gridCount = nodes.Count;
            foreach (List<Vector3> road in CityGenerator.NorthRoads)
            {
                int prev = -1, first = -1;
                for (int k = 0; k < road.Count; k++)
                {
                    int id = Add(road[k]);
                    if (prev >= 0) Link(prev, id); else first = id;
                    prev = id;
                }
                if (first < 0) continue;
                // a road that starts or ends at the old city's edge plugs into the top grid row
                foreach (int e in new[] { first, prev })
                    if (grid && nodes[e].z < 975f)
                    {
                        int i = Mathf.Clamp(Mathf.RoundToInt(nodes[e].x / 60f), iMin, iMax);
                        Link(e, (jMax - jMin) * W + (i - iMin));
                    }
            }
            // where two curved roads cross or touch, join them (spatial hash, 12 m)
            Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            for (int n = gridCount; n < nodes.Count; n++)
            {
                long key = Key(nodes[n]);
                List<int> l; if (!cells.TryGetValue(key, out l)) cells[key] = l = new List<int>();
                l.Add(n);
            }
            for (int n = gridCount; n < nodes.Count; n++)
            {
                int cx = Mathf.FloorToInt(nodes[n].x / 12f), cz = Mathf.FloorToInt(nodes[n].z / 12f);
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                {
                    List<int> l; if (!cells.TryGetValue(((long)(cx + dx) << 32) ^ (uint)(cz + dz), out l)) continue;
                    foreach (int m in l) if (m > n && (nodes[m] - nodes[n]).sqrMagnitude < 144f) Link(n, m);
                }
            }
            builtFor = CityGenerator.NorthRoads.Count;
        }

        static long Key(Vector3 p) { return ((long)Mathf.FloorToInt(p.x / 12f) << 32) ^ (uint)Mathf.FloorToInt(p.z / 12f); }

        static int Nearest(Vector3 p)
        {
            int best = -1; float bd = float.MaxValue;
            for (int n = 0; n < nodes.Count; n++)
            {
                float dx = nodes[n].x - p.x, dz = nodes[n].z - p.z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = n; }
            }
            return best;
        }

        /// <summary>Street route from → to (both ends included). False if the graph has no path.</summary>
        public static bool Route(Vector3 from, Vector3 to, List<Vector3> outPts)
        {
            if (builtFor != CityGenerator.NorthRoads.Count || nodes.Count == 0) Build();
            int a = Nearest(from), b = Nearest(to);
            if (a < 0 || b < 0) return false;
            int N = nodes.Count;
            float[] g = new float[N]; int[] parent = new int[N]; bool[] closed = new bool[N];
            for (int n = 0; n < N; n++) { g[n] = float.MaxValue; parent[n] = -1; }
            Heap open = new Heap();
            g[a] = 0f; open.Push(a, H(a, b));
            bool found = false;
            while (open.Count > 0)
            {
                int u = open.Pop();
                if (closed[u]) continue;
                if (u == b) { found = true; break; }
                closed[u] = true;
                foreach (int v in adj[u])
                {
                    if (closed[v]) continue;
                    float ng = g[u] + Vector3.Distance(nodes[u], nodes[v]);
                    if (ng < g[v]) { g[v] = ng; parent[v] = u; open.Push(v, ng + H(v, b)); }
                }
            }
            if (!found) return false;
            List<Vector3> path = new List<Vector3>();
            for (int n = b; n >= 0; n = parent[n]) path.Add(nodes[n]);
            path.Reverse();
            outPts.Add(from);
            outPts.AddRange(path);
            outPts.Add(to);
            return true;
        }

        static float H(int a, int b) { return Vector3.Distance(nodes[a], nodes[b]); }

        class Heap
        {
            readonly List<int> ids = new List<int>(); readonly List<float> pr = new List<float>();
            public int Count { get { return ids.Count; } }
            public void Push(int id, float p)
            {
                ids.Add(id); pr.Add(p);
                int i = ids.Count - 1;
                while (i > 0) { int up = (i - 1) / 2; if (pr[up] <= pr[i]) break; Swap(i, up); i = up; }
            }
            public int Pop()
            {
                int top = ids[0], last = ids.Count - 1;
                Swap(0, last); ids.RemoveAt(last); pr.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < ids.Count && pr[l] < pr[m]) m = l;
                    if (r < ids.Count && pr[r] < pr[m]) m = r;
                    if (m == i) break;
                    Swap(i, m); i = m;
                }
                return top;
            }
            void Swap(int a, int b) { int t = ids[a]; ids[a] = ids[b]; ids[b] = t; float f = pr[a]; pr[a] = pr[b]; pr[b] = f; }
        }
    }
}
