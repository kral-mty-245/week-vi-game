using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Real 3D models (made with Tripo AI, imported from Assets/Resources/Models/*.glb by glTFast) that replace the
    /// code-built box visuals. The box version stays as the far LOD, so phones keep their frame rate:
    /// LOD0 = model (close), LOD1 = boxes (far), culled when tiny. Grafik ayarları > "3D modeller" turns them off.
    /// </summary>
    public static class ModelLibrary
    {
        class Entry { public string file; public float yaw; public bool tint; }

        // vehicle id → model file (in Resources/Models), yaw fix so the model's nose points +Z, paint tint on/off
        static readonly Dictionary<string, Entry> Vehicles = new Dictionary<string, Entry>
        {
            { "sedan", new Entry { file = "sedan", yaw = 180f, tint = true } },
            { "taxi", new Entry { file = "veh_taxi", tint = false } },   // 5.0 own Tripo model
            { "luxury", new Entry { file = "veh_luxury", tint = false } },   // 5.0 own Tripo model
            { "minivan", new Entry { file = "veh_minivan", yaw = 180f, tint = false } },   // 5.0 own Tripo model
            { "sport", new Entry { file = "sport", tint = true } },
            { "super", new Entry { file = "veh_super", yaw = 180f, tint = false } },   // 5.0 own Tripo model
            { "coupe", new Entry { file = "sport", tint = true } },   // the Tripo BMW came out broken (two fused bodies)
            { "suv", new Entry { file = "suv", tint = true } },
            { "pickup", new Entry { file = "veh_pickup", tint = false } },   // 5.0 own Tripo model
            { "police", new Entry { file = "police", tint = false } },
            { "truck", new Entry { file = "truck", tint = true } },
            { "ambulance", new Entry { file = "veh_ambulance", tint = false } },   // 5.0 own Tripo model
            { "firetruck", new Entry { file = "veh_firetruck", yaw = 180f, tint = false } },   // 5.0 own Tripo model
            { "motorcycle", new Entry { file = "motorcycle", tint = true } },
            { "sportbike", new Entry { file = "motorcycle", tint = true } },
            { "chopper", new Entry { file = "motorcycle", tint = true } },
            { "boat", new Entry { file = "boat", tint = false } },
            { "yacht", new Entry { file = "yacht", tint = false } },
            { "helicopter", new Entry { file = "helicopter", tint = false } },
        };

        /// <summary>Per-file yaw corrections found by looking at the models in game (nose must face +Z).</summary>
        static readonly Dictionary<string, float> FileYaw = new Dictionary<string, float>();

        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static readonly HashSet<string> missing = new HashSet<string>();

        /// <summary>Models on? (setting; the lowest phone tier defaults to the old boxes).</summary>
        public static bool Enabled
        {
            get
            {
                if (GraphicsOptions.Has(GraphicsOptions.Models)) return GraphicsOptions.Int(GraphicsOptions.Models) == 1;
                return !(GInput.Mobile && GameSettings.Quality == 0);
            }
        }

        public static GameObject Get(string file)
        {
            if (string.IsNullOrEmpty(file) || missing.Contains(file)) return null;
            GameObject g;
            if (cache.TryGetValue(file, out g)) return g;
            g = Resources.Load<GameObject>("Models/" + file);
            if (g == null) { missing.Add(file); return null; }
            cache[file] = g;
            return g;
        }

        public static void SetYaw(string file, float yaw) { FileYaw[file] = yaw; }

        /// <summary>Puts the model for this vehicle on top of its box visual (boxes become the far LOD).</summary>
        public static void DressVehicle(Transform root, VehicleDef def)
        {
            if (!Enabled || def == null) return;
            Entry e;
            if (!Vehicles.TryGetValue(def.id, out e)) return;
            GameObject prefab = Get(e.file);
            if (prefab == null) return;
            float yaw; FileYaw.TryGetValue(e.file, out yaw);
            Renderer[] boxes = root.GetComponentsInChildren<Renderer>(true);
            GameObject model = Fit(prefab, root, new Vector3(def.width, def.height, def.length), yaw + e.yaw, true);
            if (model == null) return;
            if (e.tint) Tint(model, def.color);
            MakeLods(root.gameObject, model.GetComponentsInChildren<Renderer>(true), boxes, 0.02f, 0.09f);
        }

        /// <summary>Adds a prop model (palm, lamp...) at a box prop; the boxes become its far LOD.</summary>
        public static bool DressProp(GameObject boxRoot, string file, float height)
        {
            return DressProp(boxRoot, file, new Vector3(0, height, 0), 0f);
        }

        /// <summary>Adds a prop model fitted inside `size` (local to the prop, 0 = free axis), facing local +Z after `yaw`;
        /// the boxes become its far LOD.</summary>
        public static bool DressProp(GameObject boxRoot, string file, Vector3 size, float yaw, float cull = 0.03f, Vector3 center = default(Vector3), int solid = 0)
        {
            if (!Enabled || boxRoot == null) return false;
            GameObject prefab = Get(file);
            if (prefab == null) return false;
            Renderer[] boxes = boxRoot.GetComponentsInChildren<Renderer>(true);
            GameObject model = FitBox(prefab, boxRoot.transform, center, size, yaw + FileYawOf(file));
            if (model == null) return false;
            MakeLods(boxRoot, model.GetComponentsInChildren<Renderer>(true), boxes, cull, 0.05f);
            if (solid == 1)
            {
                // a box collider around the model, so the player can't walk through it
                Bounds lb = LocalBounds(model, boxRoot.transform);
                BoxCollider bc = boxRoot.AddComponent<BoxCollider>();
                bc.center = lb.center; bc.size = lb.size;
            }
            else if (solid == 2)
            {
                // a pole: thin capsule at the prop's origin
                Bounds lb = LocalBounds(model, boxRoot.transform);
                CapsuleCollider cc = boxRoot.AddComponent<CapsuleCollider>();
                cc.radius = 0.16f; cc.height = lb.size.y; cc.center = new Vector3(0, lb.size.y * 0.5f, 0); cc.direction = 1;
            }
            return true;
        }

        /// <summary>The fitted model's bounds in the prop's own space (for moving lamps onto the model).</summary>
        public static Bounds ModelBounds(GameObject boxRoot)
        {
            foreach (Transform t in boxRoot.transform)
                if (t.name.StartsWith("Model_")) return LocalBounds(t.gameObject, boxRoot.transform);
            return new Bounds();
        }

        /// <summary>Furniture: puts the model on the floor at `floorPos` (world), fitted inside `size` (x = width, y = height,
        /// z = depth, in the holder's frame) and turned so its front faces `yaw`; the box versions are hidden (their colliders stay).</summary>
        public static GameObject Furnish(Transform parent, string file, Vector3 floorPos, Vector3 size, float yaw, params GameObject[] hide)
        {
            if (!Enabled || parent == null) return null;
            GameObject prefab = Get(file);
            if (prefab == null) return null;
            GameObject holder = new GameObject("Furn_" + file);
            holder.transform.SetParent(parent, false);
            holder.transform.position = floorPos;
            holder.transform.rotation = Quaternion.Euler(0, yaw, 0);
            GameObject model = FitBox(prefab, holder.transform, Vector3.zero, size, FileYawOf(file));
            if (model == null) { Object.Destroy(holder); return null; }
            if (Stretch.Contains(file))
            {
                // long counters etc.: fill the box exactly instead of keeping the model's proportions
                Bounds b0 = LocalBounds(model, holder.transform);
                Vector3 k = new Vector3(size.x > 0 ? size.x / b0.size.x : 1f, size.y > 0 ? size.y / b0.size.y : 1f, size.z > 0 ? size.z / b0.size.z : 1f);
                float my = model.transform.localEulerAngles.y;
                bool swap = Mathf.Abs(Mathf.Sin(my * Mathf.Deg2Rad)) > 0.7f;
                Vector3 s0 = model.transform.localScale;
                model.transform.localScale = Vector3.Scale(s0, swap ? new Vector3(k.z, k.y, k.x) : k);
                Bounds b1 = LocalBounds(model, holder.transform);
                model.transform.localPosition -= new Vector3(b1.center.x, b1.min.y, b1.center.z);
            }
            if (hide != null)
                foreach (GameObject h in hide)
                    if (h != null) foreach (Renderer r in h.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            return holder;
        }

        /// <summary>City building: the model is stretched to the shell's footprint and height (front = -Z, the street side);
        /// the box shell and its rooftop clutter become the far LOD. The shell's collider stays.</summary>
        public static bool DressBuilding(GameObject shell, string file, float width, float depth, float height, List<GameObject> extra)
        {
            if (!Enabled || shell == null) return false;
            GameObject prefab = Get(file);
            if (prefab == null) return false;
            if (extra != null)
                foreach (GameObject e in extra)
                    if (e != null && e != shell) e.transform.SetParent(shell.transform, true);
            List<Renderer> boxList = new List<Renderer>();
            foreach (Renderer r in shell.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject != shell && !(r.transform.parent == shell.transform && r.name == "Roof")) boxList.Add(r);
            Renderer[] boxes = boxList.ToArray();
            GameObject m = Object.Instantiate(prefab);
            m.name = "Model_" + prefab.name;
            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            float yaw = 180f + FileYawOf(file);
            m.transform.SetParent(shell.transform, false);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            m.transform.localScale = Vector3.one;
            Bounds b = LocalBounds(m, shell.transform);
            if (b.size.x < 0.01f || b.size.y < 0.01f || b.size.z < 0.01f) { Object.Destroy(m); return false; }
            // scale per axis (in the shell's frame), then map onto the model's own axes (yaw is a multiple of 90°)
            Vector3 k = new Vector3(width * 1.02f / b.size.x, height * 1.01f / b.size.y, depth * 1.02f / b.size.z);
            bool swap = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.7f;
            m.transform.localScale = swap ? new Vector3(k.z, k.y, k.x) : k;
            b = LocalBounds(m, shell.transform);
            m.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            MakeLods(shell, m.GetComponentsInChildren<Renderer>(true), boxes, 0.008f, 0.06f, true);
            return true;
        }

        public static Bounds WorldBounds(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static readonly HashSet<string> Stretch = new HashSet<string> { "kitchen" };

        static float FileYawOf(string file) { float y; FileYaw.TryGetValue(file, out y); return y; }

        /// <summary>Instantiates the model under `parent`, uniformly scaled to fit inside `size` (0 = ignore that axis),
        /// standing on localPos. If the model's long horizontal side doesn't match the box's, it's turned 90°.</summary>
        static GameObject FitBox(GameObject prefab, Transform parent, Vector3 localPos, Vector3 size, float yaw)
        {
            GameObject m = Object.Instantiate(prefab);
            m.name = "Model_" + prefab.name;
            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            m.transform.SetParent(parent, false);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            m.transform.localScale = Vector3.one;
            Bounds b = LocalBounds(m, parent);
            if (b.size.sqrMagnitude < 1e-6f) { Object.Destroy(m); return null; }
            if (size.x > 0 && size.z > 0)
            {
                bool boxWide = size.x > size.z * 1.3f, boxDeep = size.z > size.x * 1.3f;
                bool mWide = b.size.x > b.size.z * 1.3f, mDeep = b.size.z > b.size.x * 1.3f;
                if ((boxWide && mDeep) || (boxDeep && mWide))
                {
                    m.transform.localRotation = Quaternion.Euler(0, yaw + 90f, 0);
                    b = LocalBounds(m, parent);
                }
            }
            float s = float.MaxValue;
            if (size.x > 0) s = Mathf.Min(s, size.x / Mathf.Max(0.001f, b.size.x));
            if (size.y > 0) s = Mathf.Min(s, size.y / Mathf.Max(0.001f, b.size.y));
            if (size.z > 0) s = Mathf.Min(s, size.z / Mathf.Max(0.001f, b.size.z));
            if (s == float.MaxValue) s = 1f;
            m.transform.localScale = Vector3.one * s;
            b = LocalBounds(m, parent);
            m.transform.localPosition = localPos - new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return m;
        }

        /// <summary>Instantiates and scales the model so it fills `size` (length on Z; for props only height counts).</summary>
        static GameObject Fit(GameObject prefab, Transform parent, Vector3 size, float yaw, bool vehicle)
        {
            GameObject m = Object.Instantiate(prefab);
            m.name = "Model_" + prefab.name;
            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            m.transform.SetParent(parent, false);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            m.transform.localScale = Vector3.one;
            Bounds b = LocalBounds(m, parent);
            if (b.size.sqrMagnitude < 1e-6f) { Object.Destroy(m); return null; }
            if (vehicle && b.size.x > b.size.z * 1.15f)
            {
                // the model lies sideways: turn it so its long side runs along the car
                m.transform.localRotation = Quaternion.Euler(0, yaw + 90f, 0);
                b = LocalBounds(m, parent);
            }
            float s = vehicle ? size.z / Mathf.Max(0.01f, b.size.z) : size.y / Mathf.Max(0.01f, b.size.y);
            if (vehicle) s = Mathf.Min(s, size.x * 1.08f / Mathf.Max(0.01f, b.size.x));   // never wider than the car
            m.transform.localScale = Vector3.one * s;
            b = LocalBounds(m, parent);
            m.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            if (vehicle) m.transform.localPosition += new Vector3(0, 0.02f, 0);
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return m;
        }

        static Bounds LocalBounds(GameObject m, Transform space)
        {
            bool any = false;
            Bounds b = new Bounds();
            foreach (MeshFilter mf in m.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center, e = mb.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 p = space.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (SkinnedMeshRenderer sr in m.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Bounds wb = sr.bounds;
                Vector3 p0 = space.InverseTransformPoint(wb.min), p1 = space.InverseTransformPoint(wb.max);
                if (!any) { b = new Bounds(p0, Vector3.zero); any = true; }
                b.Encapsulate(p0); b.Encapsulate(p1);
            }
            return b;
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"), BaseColorFactor = Shader.PropertyToID("baseColorFactor");

        /// <summary>Multiplies the (white) model's colour by the vehicle's paint.</summary>
        public static void TintVehicle(GameObject root, Color paint) { if (root != null) Tint(root, paint); }

        static void Tint(GameObject m, Color paint)
        {
            Color c = Color.Lerp(paint, Color.white, 0.12f);
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(mpb);
                Material mat = r.sharedMaterial;
                if (mat == null) continue;
                if (mat.HasProperty(BaseColorFactor)) mpb.SetColor(BaseColorFactor, c);
                if (mat.HasProperty(BaseColorId)) mpb.SetColor(BaseColorId, c);
                if (mat.HasProperty(ColorId)) mpb.SetColor(ColorId, c);
                r.SetPropertyBlock(mpb);
            }
        }

        static void MakeLods(GameObject root, Renderer[] model, Renderer[] boxes, float cull, float near = 0.05f, bool hideLamps = false)
        {
            LODGroup g = root.GetComponent<LODGroup>();
            if (g == null) g = root.AddComponent<LODGroup>();
            List<Renderer> far = new List<Renderer>();
            foreach (Renderer r in boxes)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                string n = r.gameObject.name;
                // lamps, sirens and number plates stay on at every distance (headlights at night)
                if (!hideLamps && (n.StartsWith("Head") || n.StartsWith("Tail") || n.Contains("Siren") || n.Contains("Lamp") || n.Contains("Light") || n.Contains("Plate") || n.Contains("Neon") || n.Contains("Stripe") || n == "Red" || n == "Amber" || n == "Green")) continue;
                far.Add(r);
            }
            g.SetLODs(new[]
            {
                new LOD(Mathf.Max(near, cull + 0.005f), model),
                new LOD(cull, far.ToArray()),
            });
            g.RecalculateBounds();
        }
    }
}
