using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Draw-call savings for phones: small static props (rooftop AC units, parapets, lamps, benches, balconies,
    /// signs...) go on their own layer, and so do the rooms and furniture inside the big walk-in buildings. The main
    /// camera stops drawing those layers past a per-tier distance (Camera.layerCullDistances), so the far city is
    /// only its big shapes. Physics and the map cameras are unaffected.
    /// </summary>
    public partial class CityGenerator
    {
        public const int SmallPropLayer = 20, InteriorLayer = 21, MiddleLayer = 22;
        static readonly HashSet<string> InteriorNames = new HashSet<string>
        {
            "CorWall", "CorHead", "Partition", "CorEnd", "Light", "LiftDoor", "LiftSign", "Bed", "Pillow", "Table", "Chair",
            "Reception", "Sofa", "Desk", "Screen", "Counter", "CounterGlass", "GoldBar", "CheckIn", "Belt", "Board", "Seat",
            "Bunk", "Bar", "CellWall", "FrontDesk"
        };

        void TagCullLayers()
        {
            if (StaticRoot == null) return;
            int small = 0, inner = 0, mid = 0; if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcUcgen") >= 0) CountTris();
            foreach (Renderer r in StaticRoot.GetComponentsInChildren<Renderer>(true))
            {
                GameObject g = r.gameObject;
                if (g.layer != 0) continue;
                if (InteriorNames.Contains(g.name) && r.transform.root != null && InBig(r.transform)) { g.layer = InteriorLayer; inner++; continue; }
                Vector3 s = r.bounds.size;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 7f) { g.layer = SmallPropLayer; small++; } else if (GInput.Light && s.y < 11f && Mathf.Max(s.x, s.z) < 22f) { g.layer = MiddleLayer; mid++; }
            }
            Debug.Log("[City] cull layers: " + small + " small props, " + inner + " interior pieces, " + mid + " middle");
        }

        /// <summary>QA: triangles of the city by the name of the piece and by its size.</summary>
        void CountTris()
        {
            Dictionary<string, long> by = new Dictionary<string, long>(), n = new Dictionary<string, long>(); long all = 0;
            foreach (MeshRenderer r in StaticRoot.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || !r.enabled) continue; Mesh m = f.sharedMesh; long t = 0;
                if (r.isPartOfStaticBatch) { int k = r.sharedMaterials.Length, s0 = r.subMeshStartIndex; for (int i = s0; i < s0 + k && i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3; } else for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
                Vector3 s = r.bounds.size; float big = Mathf.Max(s.x, Mathf.Max(s.y, s.z)); string key = r.name + " <" + (big < 7f ? "7" : big < 22f ? "22" : big < 60f ? "60" : "+"); long o; by.TryGetValue(key, out o); by[key] = o + t; n.TryGetValue(key, out o); n[key] = o + 1; all += t;
            }
            List<string> ks = new List<string>(by.Keys); ks.Sort((a, b) => by[b].CompareTo(by[a])); System.Text.StringBuilder sb = new System.Text.StringBuilder("[Ucgen] toplam " + all / 1000 + "K:"); for (int i = 0; i < 40 && i < ks.Count; i++) sb.Append(" | ").Append(ks[i]).Append(" ").Append(by[ks[i]] / 1000).Append("K x").Append(n[ks[i]]); Debug.Log(sb.ToString());
        }

        static bool InBig(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent) if (p.name.StartsWith("Block_Big_")) return true;
            return false;
        }

        /// <summary>Per-tier cull distances for the player's camera.</summary>
        public static void ApplyCullDistances(Camera cam, bool mobile, int quality)
        {
            if (cam == null) return;
            float[] d = new float[32];
            float smallD = mobile ? (quality <= 0 ? 70f : quality == 1 ? 110f : quality == 2 ? 160f : 220f) : 320f;
            d[SmallPropLayer] = smallD;
            d[InteriorLayer] = mobile ? 55f : 110f;
            d[MiddleLayer] = mobile ? (quality <= 0 ? 180f : quality == 1 ? 260f : quality == 2 ? 380f : 520f) : 0f;
            cam.layerCullDistances = d;
        }
    }
}
