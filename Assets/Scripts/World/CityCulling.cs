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
        public const int SmallPropLayer = 20, InteriorLayer = 21;
        static readonly HashSet<string> InteriorNames = new HashSet<string>
        {
            "CorWall", "CorHead", "Partition", "CorEnd", "Light", "LiftDoor", "LiftSign", "Bed", "Pillow", "Table", "Chair",
            "Reception", "Sofa", "Desk", "Screen", "Counter", "CounterGlass", "GoldBar", "CheckIn", "Belt", "Board", "Seat",
            "Bunk", "Bar", "CellWall", "FrontDesk"
        };

        void TagCullLayers()
        {
            if (StaticRoot == null) return;
            int small = 0, inner = 0;
            foreach (Renderer r in StaticRoot.GetComponentsInChildren<Renderer>(true))
            {
                GameObject g = r.gameObject;
                if (g.layer != 0) continue;
                if (InteriorNames.Contains(g.name) && r.transform.root != null && InBig(r.transform)) { g.layer = InteriorLayer; inner++; continue; }
                Vector3 s = r.bounds.size;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < 7f) { g.layer = SmallPropLayer; small++; }
            }
            Debug.Log("[City] cull layers: " + small + " small props, " + inner + " interior pieces");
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
            cam.layerCullDistances = d;
        }
    }
}
