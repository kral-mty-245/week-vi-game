using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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
                return !(GInput.Light && GameSettings.Quality == 0);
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
            if (!Enabled || def == null || root.GetComponent<CarBody>() != null || root.GetComponent<ModCar>() != null) return;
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
        public static void TintVehicle(GameObject root, Color paint)
        {
            if (root == null) return;
            CarBody cb = root.GetComponent<CarBody>();
            if (cb != null) cb.SetPaint(paint); else Tint(root, paint);
        }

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
            if (GInput.Light) near = Mathf.Max(near, 0.4f);   // phones: a street lamp of 20000 triangles only from close by, the simple one behind it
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

    /// <summary>
    /// Our own vehicle models, made in Blender (LA GT 3D/Kaynak) and stored as compact .bytes files in Resources/Cars.
    /// Every part is a readable mesh (dents, shattering glass), shared by all cars of that kind.
    /// </summary>
    public static class CarModels
    {
        public class Part { public string name; public int lod, kind; public Vector3 pivot; public Mesh mesh; }
        public class Data
        {
            public readonly List<Part> parts = new List<Part>();
            public readonly Dictionary<string, string> meta = new Dictionary<string, string>();
            public bool Has(string k) { return meta.ContainsKey(k); }
            static bool Num(string s, out float v) { return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v); }
            public float F(string k, float d) { string s; float v; return meta.TryGetValue(k, out s) && Num(s, out v) ? v : d; }
            public Vector3 V(string k, Vector3 d)
            {
                string s; if (!meta.TryGetValue(k, out s)) return d;
                string[] p = s.Split(','); Vector3 r = d; if (p.Length != 3) return d;
                for (int i = 0; i < 3; i++) { float v; if (!Num(p[i], out v)) return d; r[i] = v; }
                return r;
            }
            public Part Get(string name, int lod) { for (int i = 0; i < parts.Count; i++) if (parts[i].lod == lod && parts[i].name == name) return parts[i]; return null; }
        }

        static readonly Dictionary<string, string> files = new Dictionary<string, string>
        {
            { "sport", "gt" },
            { "sedan", "sedan" }, { "taxi", "taxi" }, { "police", "police" }, { "luxury", "luxury" }, { "coupe", "coupe" }, { "super", "super" },
            { "suv", "suv" }, { "minivan", "minivan" }, { "pickup", "pickup" }, { "truck", "truck" }, { "ambulance", "ambulance" }, { "firetruck", "firetruck" },
            { "kart", "kart" }, { "tank", "tank" }, { "motorcycle", "motorcycle" }, { "sportbike", "sportbike" }, { "chopper", "chopper" }, { "atv", "atv" },
            { "helicopter", "helicopter" }, { "jet", "jet" }, { "boat", "boat" }, { "fastboat", "fastboat" }, { "jetski", "jetski" }, { "yacht", "yacht" }
        };
        public static bool Own(string id) { return id != null && files.ContainsKey(id); }
        static bool warming;
        /// <summary>Reads the models one by one in the background, so no new kind of car makes the game stutter when it first drives by.</summary>
        static System.Collections.IEnumerator Warm()
        {
            foreach (string id in new List<string>(files.Keys)) { For(id); yield return new WaitForSecondsRealtime(0.15f); }
        }
        static readonly Dictionary<string, Data> cache = new Dictionary<string, Data>();

        /// <summary>The own model for this vehicle, or null: then the old one is used. For now they only come with the Director's car test.</summary>
        public static Data For(string id)
        {
            string f;
            if (string.IsNullOrEmpty(id) || !files.TryGetValue(id, out f) || !ModelLibrary.Enabled || !Director.CarTest) return null;
            if (!warming && GameManager.I != null) { warming = true; GameManager.I.StartCoroutine(Warm()); }
            Data d;
            if (cache.TryGetValue(f, out d)) return d;
            TextAsset ta = Resources.Load<TextAsset>("Cars/" + f);
            d = null;
            if (ta != null)
            {
                try { d = Read(ta.bytes); } catch (System.Exception e) { Debug.LogWarning("[CarModels] " + f + ": " + e.Message); d = null; }
                Resources.UnloadAsset(ta);
            }
            else Debug.LogWarning("[CarModels] missing " + f);
            cache[f] = d;
            return d;
        }

        static Data Read(byte[] b)
        {
            Data d = new Data();
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(new System.IO.MemoryStream(b)))
            {
                if (r.ReadByte() != 'W' || r.ReadByte() != 'K' || r.ReadByte() != 'C' || r.ReadByte() != '1') throw new System.Exception("bad file");
                int n = r.ReadUInt16();
                for (int i = 0; i < n; i++)
                {
                    Part p = new Part(); p.name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); p.lod = r.ReadByte(); p.kind = r.ReadByte();
                    p.pivot = V3(r); Vector3 lo = V3(r), sz = V3(r); int nv = r.ReadUInt16(), ni = r.ReadInt32();
                    Vector3[] v = new Vector3[nv], nm = new Vector3[nv]; Color32[] c = new Color32[nv]; Vector4[] m = new Vector4[nv];
                    for (int k = 0; k < nv; k++)
                    {
                        float x = r.ReadUInt16() / 65535f, y = r.ReadUInt16() / 65535f, z = r.ReadUInt16() / 65535f;
                        v[k] = new Vector3(lo.x + sz.x * x, lo.y + sz.y * y, lo.z + sz.z * z);
                        float nx = r.ReadSByte(), ny = r.ReadSByte(), nz = r.ReadSByte(); nm[k] = new Vector3(nx, ny, nz).normalized;
                        float ao = r.ReadByte() / 255f; byte cr = r.ReadByte(), cg = r.ReadByte(), cb = r.ReadByte(), ca = r.ReadByte(); c[k] = new Color32(cr, cg, cb, ca);
                        float mx = r.ReadByte() / 255f, my = r.ReadByte() / 255f, mz = r.ReadByte() / 255f; m[k] = new Vector4(mx, my, mz, ao); r.ReadByte();
                    }
                    ushort[] ix = new ushort[ni]; for (int k = 0; k < ni; k++) ix[k] = r.ReadUInt16();
                    Mesh ms = new Mesh { name = p.name + "_" + p.lod };
                    ms.vertices = v; ms.normals = nm; ms.colors32 = c;
                    if (p.kind == 1 || p.kind == 3 || p.kind == 4)
                    {
                        // flat picture coordinates for the cracks: leave out the thinnest direction
                        Vector2[] uv = new Vector2[nv]; bool side = sz.x < sz.y && sz.x < sz.z, flat = sz.y < sz.z; float f = 1f / Mathf.Max(0.3f, Mathf.Max(side ? sz.z : sz.x, sz.y));
                        Vector3 mid = lo + sz * 0.5f;
                        for (int k = 0; k < nv; k++) { Vector3 q = (v[k] - mid) * f; uv[k] = new Vector2((side ? q.z : q.x) + 0.5f, (side ? q.y : flat ? q.z : q.y) + 0.5f); }
                        ms.uv = uv;
                    }
                    else ms.SetUVs(0, m);
                    ms.SetIndices(ix, MeshTopology.Triangles, 0); ms.RecalculateBounds();
                    p.mesh = ms; d.parts.Add(p);
                }
                string js = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
                foreach (string line in js.Split('\n')) { int e = line.IndexOf('='); if (e > 0) d.meta[line.Substring(0, e)] = line.Substring(e + 1).Trim(); }
            }
            Loosen(d); return d;
        }

        // ---- things that can break off: the mirrors are cut out of the door meshes, the lamps become a left and a right one
        static void Loosen(Data d)
        {
            foreach (Part p in d.parts.ToArray())
            {
                if (p.lod != 0) continue; bool door = p.kind == 0 && (p.name == "kapiSol" || p.name == "kapiSag"), lamp = p.name == "lambacam" || p.name == "stopcam" || p.name == "stop"; if (!door && !lamp) continue;
                Vector3[] v = p.mesh.vertices; int[] t = p.mesh.triangles; List<int> a = new List<int>(), b = new List<int>();
                if (lamp)
                {
                    for (int i = 0; i < t.Length; i += 3) { List<int> to = v[t[i]].x + v[t[i + 1]].x + v[t[i + 2]].x + p.pivot.x * 3f < 0f ? a : b; to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]); }
                    if (a.Count == 0 || b.Count == 0) continue; d.parts.Remove(p); d.parts.Add(Cut(p, a, p.name + "Sol", p.pivot)); d.parts.Add(Cut(p, b, p.name + "Sag", p.pivot)); continue;
                }
                // pieces of the mesh that hang together (corners at the same place count as one)
                Dictionary<Vector3Int, int> at = new Dictionary<Vector3Int, int>(); int[] id = new int[v.Length], up = new int[v.Length]; for (int i = 0; i < v.Length; i++) { Vector3Int k = Vector3Int.RoundToInt(v[i] / 0.0015f); int q; if (!at.TryGetValue(k, out q)) at[k] = q = i; id[i] = q; up[i] = i; }
                System.Func<int, int> root = null; root = x => { while (up[x] != x) { up[x] = up[up[x]]; x = up[x]; } return x; };
                for (int i = 0; i < t.Length; i += 3) { int r0 = root(id[t[i]]); up[root(id[t[i + 1]])] = r0; up[root(id[t[i + 2]])] = root(r0); }
                Dictionary<int, Bounds> box = new Dictionary<int, Bounds>(); float far = 0f;
                for (int i = 0; i < t.Length; i++) { int r = root(id[t[i]]); Vector3 c = v[t[i]] + p.pivot; Bounds bb; if (box.TryGetValue(r, out bb)) bb.Encapsulate(c); else bb = new Bounds(c, Vector3.zero); box[r] = bb; far = Mathf.Max(far, Mathf.Abs(c.x)); }
                Bounds all = new Bounds(); bool any = false; HashSet<int> mirror = new HashSet<int>();
                foreach (KeyValuePair<int, Bounds> k in box) { Vector3 s = k.Value.size; if (s.x < 0.12f || s.x > 0.25f || s.y > 0.38f || s.z > 0.14f || Mathf.Max(Mathf.Abs(k.Value.min.x), Mathf.Abs(k.Value.max.x)) < far - 0.04f || k.Value.center.y < 0.7f) continue; mirror.Add(k.Key); if (any) all.Encapsulate(k.Value); else { all = k.Value; any = true; } }
                if (!any) continue; for (int i = 0; i < t.Length; i += 3) { List<int> to = mirror.Contains(root(id[t[i]])) ? a : b; to.Add(t[i]); to.Add(t[i + 1]); to.Add(t[i + 2]); }
                Part m = Cut(p, a, p.name == "kapiSol" ? "aynaSol" : "aynaSag", all.center); p.mesh.triangles = b.ToArray(); d.parts.Add(m);
            }
        }
        static Part Cut(Part p, List<int> tri, string name, Vector3 pivot)
        {
            Vector3[] v = p.mesh.vertices, n = p.mesh.normals; Color32[] c = p.mesh.colors32; List<Vector4> uv = new List<Vector4>(); p.mesh.GetUVs(0, uv); Dictionary<int, int> map = new Dictionary<int, int>();
            List<Vector3> v2 = new List<Vector3>(), n2 = new List<Vector3>(); List<Color32> c2 = new List<Color32>(); List<Vector4> u2 = new List<Vector4>(); int[] ix = new int[tri.Count];
            for (int i = 0; i < ix.Length; i++) { int q; if (!map.TryGetValue(tri[i], out q)) { q = v2.Count; map[tri[i]] = q; v2.Add(v[tri[i]] + p.pivot - pivot); n2.Add(n[tri[i]]); c2.Add(c[tri[i]]); if (uv.Count > 0) u2.Add(uv[tri[i]]); } ix[i] = q; }
            Mesh m = new Mesh { name = name + "_0" }; m.SetVertices(v2); m.SetNormals(n2); m.SetColors(c2); if (u2.Count > 0) m.SetUVs(0, u2); m.SetTriangles(ix, 0); m.RecalculateBounds(); return new Part { name = name, lod = p.lod, kind = p.kind, pivot = pivot, mesh = m };
        }
        static Vector3 V3(System.IO.BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }

        // ---- materials (few, shared: one for every paint colour)
        static readonly Dictionary<int, Material> paints = new Dictionary<int, Material>();
        static Shader bodyShader, glassShader;
        static Material tailOn, tailOff, burnt, glass, lampGlass, tailGlass;
        static Material Body(string name, Color c, float glow)
        {
            if (bodyShader == null) bodyShader = Resources.Load<Shader>("CarBody");
            Shader ns = NomiCity.On && !NomiCity.Lite ? Shader.Find("NOMI/Arac") : null; Material m = new Material(ns != null ? ns : bodyShader) { name = name }; m.SetColor("_BaseColor", c); m.SetFloat("_Glow", glow); m.enableInstancing = true; return m;
        }
        /// <summary>NOMI City has its own light: the cars wear its lacquer there.</summary>
        public static void Relook()
        {
            Shader s = NomiCity.On && !NomiCity.Lite ? Shader.Find("NOMI/Arac") : bodyShader; if (s == null) return;
            foreach (Material m in paints.Values) if (m != null) m.shader = s; foreach (Material m in new[] { tailOn, tailOff, burnt }) if (m != null) m.shader = s;
        }
        public static Material Paint(Color c)
        {
            Color32 k = c; int key = k.r << 16 | k.g << 8 | k.b; Material m;
            if (paints.TryGetValue(key, out m) && m != null) return m;
            m = Body("Car_" + key.ToString("X6"), c, 1f); paints[key] = m; return m;
        }
        public static Material Tail(bool on) { if (tailOn == null) { tailOn = Body("CarTailOn", Color.white, 4.5f); tailOff = Body("CarTailOff", Color.white, 1.3f); } return on ? tailOn : tailOff; }
        static Material person;
        /// <summary>Baked people and bullet holes: colours come from the mesh.</summary>
        public static Material Person { get { if (person == null) person = Body("CarPerson", Color.white, 0f); return person; } }
        public static Material Burnt { get { if (burnt == null) { burnt = Body("CarBurnt", Color.black, 0f); burnt.SetFloat("_Burnt", 1f); } return burnt; } }
        public static Material Glass(int kind)
        {
            if (glass == null)
            {
                if (glassShader == null) glassShader = Resources.Load<Shader>("CarGlass");
                glass = new Material(glassShader) { name = "CarGlass" }; glass.SetTexture("_CrackTex", MakeCracks());
                lampGlass = new Material(glass) { name = "CarLampGlass" }; lampGlass.SetColor("_Tint", new Color(0.6f, 0.65f, 0.7f, 0.05f));
                tailGlass = new Material(glass) { name = "CarTailGlass" }; tailGlass.SetColor("_Tint", new Color(0.6f, 0.02f, 0.02f, 0.3f));
            }
            return kind == 3 ? lampGlass : kind == 4 ? tailGlass : glass;
        }

        /// <summary>A hit in the middle: rays and broken rings (r), single splinters catching the light (g).</summary>
        static Texture2D MakeCracks()
        {
            const int N = 512, rays = 30; float[] line = new float[N * N]; System.Random rnd = new System.Random(67);
            System.Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a);
            float[,] ang = new float[rays, 9]; float[] rad = new float[9];
            for (int k = 0; k < 9; k++) rad[k] = 10f + Mathf.Pow(k / 8f, 1.5f) * 330f;
            for (int i = 0; i < rays; i++) { float a = (i + R(-0.35f, 0.35f)) / rays * Mathf.PI * 2f; for (int k = 0; k < 9; k++) { a += R(-0.05f, 0.05f); ang[i, k] = a; } }
            System.Action<Vector2, Vector2, float> draw = (p, q, w) =>
            {
                int steps = Mathf.CeilToInt((q - p).magnitude * 1.5f) + 1;
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 c = Vector2.Lerp(p, q, s / (float)steps); int x0 = Mathf.FloorToInt(c.x), y0 = Mathf.FloorToInt(c.y);
                    for (int y = y0 - 1; y <= y0 + 2; y++) for (int x = x0 - 1; x <= x0 + 2; x++)
                    {
                        if (x < 1 || y < 1 || x >= N - 1 || y >= N - 1) continue;
                        float d = Mathf.Clamp01(w - Vector2.Distance(c, new Vector2(x, y))); if (d > line[y * N + x]) line[y * N + x] = d;
                    }
                }
            };
            System.Func<int, int, Vector2> P = (i, k) => new Vector2(N / 2 + Mathf.Cos(ang[i % rays, k]) * rad[k], N / 2 + Mathf.Sin(ang[i % rays, k]) * rad[k]);
            for (int i = 0; i < rays; i++)
            {
                int far = R(0f, 1f) < 0.45f ? 8 : rnd.Next(3, 8);
                for (int k = 0; k < far; k++) draw(P(i, k), P(i, k + 1), 1.35f - k * 0.07f);
                for (int k = 0; k < 8; k++) if (R(0f, 1f) < 0.85f - k * 0.09f) { Vector2 a = P(i, k), b = P(i + 1, k); if ((a - b).magnitude < 150f) draw(a, b, 1.2f - k * 0.05f); }
            }
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = x - N / 2, dy = y - N / 2, d = Mathf.Sqrt(dx * dx + dy * dy); int s = Mathf.FloorToInt((Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) * rays), q = 0; while (q < 8 && rad[q] < d) q++;
                float h = Mathf.Repeat(Mathf.Sin(s * 12.9898f + q * 78.233f) * 4375.55f, 1f), cell = h * h * Mathf.Clamp01(1.15f - d / 250f) + Mathf.Clamp01(1f - d / 26f);
                px[y * N + x] = new Color32((byte)(line[y * N + x] * 255f), (byte)(Mathf.Clamp01(cell) * 255f), 0, 255);
            }
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "CarCracks", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; t.SetPixels32(px); t.Apply(true, true); return t;
        }
    }

    /// <summary>One car built from our own model: paint, glass panes that crack and shatter, turning steering wheel, brake lamps, doors, a bonnet that flies up.</summary>
    public class CarBody : MonoBehaviour
    {
        class Pane { public string name; public GameObject go; public MeshRenderer r; public Mesh mesh; public Vector3 mid; public int state, holes; }
        string defId = ""; CarModels.Data data; Transform car, steer, hood; GameObject engine; readonly List<MeshRenderer> tails = new List<MeshRenderer>();
        readonly List<Renderer> painted = new List<Renderer>(); readonly List<Pane> panes = new List<Pane>();
        Vector3 steerAxis; float steerNow, hoodNow, hoodVel; bool hoodLoose, braking;
        public Transform DoorL, DoorR; public Color PaintColor;
        static readonly int HitId = Shader.PropertyToID("_Hit"), CrackId = Shader.PropertyToID("_Crack");

        public static CarBody TryBuild(Transform root, VehicleDef def)
        {
            CarModels.Data d = def != null ? CarModels.For(def.id) : null;
            if (d == null) return null;
            CarBody b = root.gameObject.AddComponent<CarBody>(); b.Build(d, def); return b;
        }

        MeshRenderer Add(Transform parent, CarModels.Part p, Vector3 pos, Material m, bool shadow)
        {
            GameObject g = new GameObject(p.name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.layer = gameObject.layer;
            g.AddComponent<MeshFilter>().sharedMesh = p.mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return r;
        }

        void Build(CarModels.Data d, VehicleDef def)
        {
            data = d; defId = def.id; PaintColor = def.color; Material paint = CarModels.Paint(def.color);
            car = new GameObject("Car").transform; car.SetParent(transform, false);
            List<Renderer>[] lod = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            // hinged parts first, so their glass can hang on them
            Dictionary<string, Transform> hang = new Dictionary<string, Transform>(); Dictionary<string, Vector3> at = new Dictionary<string, Vector3>();
            foreach (CarModels.Part p in d.parts)
            {
                if (p.name.StartsWith("teker") || p.kind != 0 && p.kind != 2) continue;
                Transform holder0; if (p.name.StartsWith("ayna") && hang.TryGetValue(p.name == "aynaSol" ? "kapiSol" : "kapiSag", out holder0)) { MeshRenderer q = Add(holder0, p, p.pivot - at[holder0.name], paint, true); lod[0].Add(q); painted.Add(q); bits.Add(new Bit { name = p.name, r = q, t = q.transform, mesh = p.mesh, mid = p.pivot, side = p.pivot.x < 0f ? -1 : 1, kind = 0 }); continue; }
                MeshRenderer r = Add(car, p, p.pivot, p.kind == 2 ? CarModels.Tail(false) : paint, p.name != "motor" && p.name != "direksiyon" && p.kind != 2);
                lod[p.lod].Add(r); if (p.kind != 2) painted.Add(r); else { tails.Add(r); if (p.lod == 0) bits.Add(new Bit { name = p.name, r = r, t = r.transform, mesh = p.mesh, mid = p.pivot + p.mesh.bounds.center, side = p.pivot.x + p.mesh.bounds.center.x < 0f ? -1 : 1, kind = 2 }); }
                if (p.lod != 0) continue;
                if (p.name == "kaput") hood = r.transform;
                else if (p.name == "direksiyon") steer = r.transform;
                else if (p.name == "motor") { engine = r.gameObject; engine.SetActive(false); }
                else if (p.name == "kapiSol") DoorL = r.transform;
                else if (p.name == "kapiSag") DoorR = r.transform;
                hang[p.name] = r.transform; at[p.name] = p.pivot;
            }
            foreach (CarModels.Part p in d.parts)
            {
                if (p.kind != 1 && p.kind != 3 && p.kind != 4) continue;
                string on = p.name == "camSol" ? "kapiSol" : p.name == "camSag" ? "kapiSag" : p.name == "camArka" ? "bagaj" : ""; Transform h;
                hang.TryGetValue(on, out h);
                MeshRenderer r = Add(h != null ? h : car, p, h != null ? p.pivot - at[on] : p.pivot, CarModels.Glass(p.kind), false); lod[p.lod].Add(r);
                if (p.kind > 1 && p.lod == 0) bits.Add(new Bit { name = p.name, r = r, t = r.transform, mesh = p.mesh, mid = p.pivot + p.mesh.bounds.center, side = p.pivot.x + p.mesh.bounds.center.x < 0f ? -1 : 1, kind = p.kind });
                if (p.kind == 1) panes.Add(new Pane { name = p.name, go = r.gameObject, r = r, mesh = p.mesh, mid = p.pivot + p.mesh.bounds.center });
            }
            float tilt = d.F("direksiyonEgim", 24f) * Mathf.Deg2Rad; steerAxis = new Vector3(0f, Mathf.Sin(tilt), -Mathf.Cos(tilt));
            List<WheelVisual> wheels = new List<WheelVisual>(); Quaternion flat = Quaternion.Euler(0f, 0f, 90f);
            foreach (string w in new[] { "tekerOn", "tekerArka" })
            {
                CarModels.Part hi = d.Get(w, 0), lo = d.Get(w, 1); if (hi == null) continue;
                bool mid = Mathf.Abs(hi.pivot.x) < 0.05f;   // two-wheelers
                for (int s = -1; s <= (mid ? -1 : 1); s += 2)
                {
                    GameObject pv = new GameObject("WheelPivot"); pv.transform.SetParent(transform, false); pv.transform.localPosition = new Vector3(mid ? 0f : Mathf.Abs(hi.pivot.x) * s, hi.pivot.y, hi.pivot.z);
                    Transform spin = new GameObject("Wheel").transform; spin.SetParent(pv.transform, false); spin.localRotation = flat;
                    Quaternion q = Quaternion.Inverse(flat) * Quaternion.Euler(0f, s > 0 ? 180f : 0f, 0f);
                    MeshRenderer r = Add(spin, hi, Vector3.zero, paint, true); r.transform.localRotation = q; r.name = "WheelNear"; lod[0].Add(r); painted.Add(r);
                    if (lo != null) { r = Add(spin, lo, Vector3.zero, paint, true); r.transform.localRotation = q; r.name = "WheelFar"; lod[1].Add(r); painted.Add(r); }
                    wheels.Add(new WheelVisual { pivot = pv.transform, spin = spin, front = w == "tekerOn" });
                }
            }
            VehicleWheelHolder holder = gameObject.GetComponent<VehicleWheelHolder>(); if (holder == null) holder = gameObject.AddComponent<VehicleWheelHolder>(); holder.Wheels = wheels;
            LODGroup g = gameObject.GetComponent<LODGroup>(); if (g == null) g = gameObject.AddComponent<LODGroup>(); bool light = GInput.Light;
            g.SetLODs(new[] { new LOD(light ? 0.26f : 0.12f, lod[0].ToArray()), new LOD(light ? 0.07f : 0.04f, lod[1].ToArray()), new LOD(light ? 0.02f : 0.013f, lod[2].ToArray()) });
            g.RecalculateBounds();
        }

        public void SetPaint(Color c)
        {
            PaintColor = c; Coat();
        }
        // 7.7: dirt, snow and scratches need a material of its own; clean cars go on sharing one per colour
        Material own; float dirt, snow, scratch; int film; bool gone; static readonly Material[] films = new Material[4];
        void Coat()
        {
            if (gone) return; Material m = CarModels.Paint(PaintColor);
            if (dirt + snow + scratch > 0.03f) { if (own == null) own = new Material(m); else { own.shader = m.shader; own.CopyPropertiesFromMaterial(m); } own.name = "CarOwn"; own.SetFloat("_Dirt", dirt); own.SetFloat("_Snow", snow); own.SetFloat("_Scratch", scratch); m = own; }
            foreach (Renderer r in painted) if (r != null) r.sharedMaterial = m;
        }
        public void Wear(float d, float s, float k) { if (d == dirt && s == snow && k == scratch) return; dirt = d; snow = s; scratch = k; Coat(); }
        public void AddPainted(Renderer r) { painted.Add(r); ShowNear(r); Coat(); }
        /// <summary>Window film: 0 none .. 3 black.</summary>
        public void Film(int k)
        {
            film = Mathf.Clamp(k, 0, 3); Material g = CarModels.Glass(1);
            if (film > 0) { if (films[film] == null) films[film] = new Material(g) { name = "CarFilm" + film }; Color t = new Color(0.012f, 0.014f, 0.018f, film == 1 ? 0.62f : film == 2 ? 0.84f : 0.965f); films[film].SetColor("_Tint", t); g = films[film]; }
            foreach (Pane p in panes) if (p.r != null) p.r.sharedMaterial = g;
        }
        void OnDestroy() { if (own != null) Destroy(own); }

        /// <summary>Sits astride (jet ski).</summary>
        public bool Astride { get { return data.Has("surus"); } }
        public bool HasEye { get { return data.Has("goz"); } }
        public float WheelRadius { get { return data.F("yaricap", 0.34f); } }
        public bool HasSeat { get { return data != null && data.Has("surucu"); } }
        public float SeatScale { get { return data.F("boy", 0.72f); } }
        /// <summary>Where the driver's hips are.</summary>
        public Vector3 Seat { get { return car.TransformPoint(data.V("surucu", new Vector3(-0.36f, 0.34f, -0.37f)) + Vector3.up * (Astride ? 0f : 0.2f * SeatScale)); } }   // the sitting clip sinks the hips by 0.46
        public Quaternion SeatRotation { get { return car.rotation; } }
        public Transform Car { get { return car; } }
        /// <summary>Somebody who is not the player sits down on a seat (0 driver, 1 beside): same size and pose as the driver.</summary>
        public static void SitIn(CarBody b, Transform t, CharacterRig rig, int seat)
        {
            float k = b.SeatScale; t.SetParent(b.car, false); t.localScale = Vector3.one * k; t.localRotation = Quaternion.identity; t.localPosition = b.SeatLocal(seat) + Vector3.up * ((b.Astride ? 0f : 0.2f * k) - 0.98f * k);
            rig.anim.SetMove(0f, true); rig.anim.SetSeated(true, b.Astride ? 26f : 8f);
        }
        public int Seats { get { return Mathf.Max(1, (int)data.F("kisi", 1f)); } }
        static readonly Dictionary<string, float> backRow = new Dictionary<string, float> { { "luxury", 0.9f }, { "suv", 0.93f }, { "minivan", 0.9f }, { "pickup", 0.64f }, { "firetruck", 1.1f } };
        /// <summary>Hips in the car's own space: 0 driver, 1 beside the driver, 2 and 3 behind.</summary>
        public Vector3 SeatLocal(int seat)
        {
            Vector3 h = data.V("surucu", new Vector3(-0.36f, 0.34f, -0.37f)); float b; if (seat == 0) return h;
            string id = defId; if (!backRow.TryGetValue(id, out b)) b = 0.8f;
            return new Vector3(seat == 2 ? h.x : -h.x, h.y + (seat > 1 ? (b < 0.91f && id != "minivan" && id != "pickup" ? -0.13f : 0.02f) : 0f), h.z - (seat > 1 ? b : 0f));
        }
        /// <summary>Only drawn close up, together with the real glass.</summary>
        public void ShowNear(Renderer r)
        {
            LODGroup g = GetComponent<LODGroup>(); if (g == null) return;
            LOD[] l = g.GetLODs(); List<Renderer> n = new List<Renderer>(l[0].renderers); n.RemoveAll(x => x == null); n.Add(r); l[0].renderers = n.ToArray(); g.SetLODs(l);
        }
        float leanX, leanZ;
        /// <summary>Burst tyres: the body sinks towards them.</summary>
        public void Lean(float pitch, float roll) { if (pitch == leanX && roll == leanZ) return; leanX = pitch; leanZ = roll; if (car != null) car.localRotation = Quaternion.Euler(pitch, 0f, roll); }

        // ---- bullets: the real triangles, sorted into slices along the car so that one shot only looks at a few of them
        class Solid { public Vector3[] v; public int[][] slice; public Bounds box; public float z0, step; }
        static readonly Dictionary<Mesh, Solid> solids = new Dictionary<Mesh, Solid>();
        static Solid SolidOf(Mesh m)
        {
            Solid s; if (solids.TryGetValue(m, out s)) return s;
            const int N = 48; int[] t = m.triangles; s = new Solid { v = m.vertices, box = m.bounds }; s.z0 = s.box.min.z; s.step = Mathf.Max(0.01f, s.box.size.z / N);
            List<int>[] l = new List<int>[N]; for (int i = 0; i < N; i++) l[i] = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                float a = s.v[t[i]].z, b = s.v[t[i + 1]].z, c = s.v[t[i + 2]].z; int lo = Mathf.Clamp((int)((Mathf.Min(a, Mathf.Min(b, c)) - s.z0) / s.step), 0, N - 1), hi = Mathf.Clamp((int)((Mathf.Max(a, Mathf.Max(b, c)) - s.z0) / s.step), 0, N - 1);
                for (int k = lo; k <= hi; k++) { l[k].Add(t[i]); l[k].Add(t[i + 1]); l[k].Add(t[i + 2]); }
            }
            s.slice = new int[N][]; for (int i = 0; i < N; i++) s.slice[i] = l[i].ToArray(); solids[m] = s; return s;
        }

        /// <summary>Nearest triangle on a line given in the mesh's own space.</summary>
        static bool Cross(Mesh m, Vector3 o, Vector3 d, ref float best, ref Vector3 normal)
        {
            Solid s = SolidOf(m); float t0 = 0f, t1 = best; Vector3 lo = s.box.min - Vector3.one * 0.002f, hi = s.box.max + Vector3.one * 0.002f;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(d[a]) < 1e-7f) { if (o[a] < lo[a] || o[a] > hi[a]) return false; continue; }
                float x = (lo[a] - o[a]) / d[a], y = (hi[a] - o[a]) / d[a]; if (x > y) { float w = x; x = y; y = w; } t0 = Mathf.Max(t0, x); t1 = Mathf.Min(t1, y); if (t0 > t1) return false;
            }
            float za = o.z + d.z * t0, zb = o.z + d.z * t1; int n = s.slice.Length, i0 = Mathf.Clamp((int)((Mathf.Min(za, zb) - s.z0) / s.step), 0, n - 1), i1 = Mathf.Clamp((int)((Mathf.Max(za, zb) - s.z0) / s.step), 0, n - 1); bool hit = false;
            for (int k = i0; k <= i1; k++)
            {
                int[] ix = s.slice[k];
                for (int i = 0; i < ix.Length; i += 3)
                {
                    Vector3 a = s.v[ix[i]], b = s.v[ix[i + 1]], c = s.v[ix[i + 2]];
                    float e1x = b.x - a.x, e1y = b.y - a.y, e1z = b.z - a.z, e2x = c.x - a.x, e2y = c.y - a.y, e2z = c.z - a.z;
                    float px = d.y * e2z - d.z * e2y, py = d.z * e2x - d.x * e2z, pz = d.x * e2y - d.y * e2x, det = e1x * px + e1y * py + e1z * pz; if (det > -1e-9f && det < 1e-9f) continue;
                    float inv = 1f / det, sx = o.x - a.x, sy = o.y - a.y, sz = o.z - a.z, u = (sx * px + sy * py + sz * pz) * inv; if (u < 0f || u > 1f) continue;
                    float qx = sy * e1z - sz * e1y, qy = sz * e1x - sx * e1z, qz = sx * e1y - sy * e1x, w = (d.x * qx + d.y * qy + d.z * qz) * inv; if (w < 0f || u + w > 1f) continue;
                    float t = (e2x * qx + e2y * qy + e2z * qz) * inv; if (t <= 0f || t >= best) continue;
                    best = t; normal = new Vector3(e1y * e2z - e1z * e2y, e1z * e2x - e1x * e2z, e1x * e2y - e1y * e2x); hit = true;
                }
            }
            return hit;
        }

        /// <summary>First solid part on the line (glass, wheels and the steering wheel do not count). `dist` stays at `max` when the bullet misses the car.</summary>
        public bool Trace(Ray ray, float max, out float dist, out Vector3 normal)
        {
            dist = max; normal = -ray.direction; bool hit = false; if (car == null) return false;
            Vector3 o = car.InverseTransformPoint(ray.origin), d = car.InverseTransformDirection(ray.direction), n = Vector3.up;
            foreach (CarModels.Part p in data.parts)
                if (p.lod == 0 && p.kind == 0 && !p.name.StartsWith("teker") && p.name != "motor" && p.name != "direksiyon" && Cross(p.mesh, o - p.pivot, d, ref dist, ref n)) hit = true;
            if (hit) { normal = car.TransformDirection(n.normalized); if (Vector3.Dot(normal, ray.direction) > 0f) normal = -normal; }
            return hit;
        }

        /// <summary>Every pane the bullet crosses before `max`: side and rear windows burst, the windscreen first gets holes and cracks. True when glass fell out.</summary>
        public bool Bullet(Ray ray, float max, Vector3 dir, bool heavy)
        {
            bool gone = false;
            foreach (Pane p in panes)
            {
                if (p.state >= 2) continue;
                Transform t = p.go.transform; float d = max; Vector3 n = Vector3.up; if (!Cross(p.mesh, t.InverseTransformPoint(ray.origin), t.InverseTransformDirection(ray.direction), ref d, ref n)) continue;
                p.holes++; bool front = p.name == "camOn"; Vector3 at = ray.GetPoint(d);
                if (!front || heavy || p.holes >= 4) { p.holes = 0; gone |= Damage(p, 2, dir * 3f); continue; }
                if (p.state == 0) Damage(p, 1, Vector3.zero);
                // the cracks run out from the bullet hole
                Vector3 l = t.InverseTransformPoint(at), sz = p.mesh.bounds.size, q = (l - p.mesh.bounds.center) / Mathf.Max(0.3f, Mathf.Max(sz.x, sz.y)); bool flat = sz.y < sz.z;
                MaterialPropertyBlock m = new MaterialPropertyBlock(); m.SetFloat(CrackId, 1f); m.SetVector(HitId, new Vector4(q.x + 0.5f, (flat ? q.z : q.y) + 0.5f, 0f, 0f)); p.r.SetPropertyBlock(m);
                Vector3 wn = t.TransformDirection(n.normalized); if (Vector3.Dot(wn, dir) > 0f) wn = -wn; CarShot.Hole(t, at, wn, true, 1f);
            }
            foreach (Bit b in bits)
            {
                if (b.gone || b.kind == 2 || !b.r.gameObject.activeInHierarchy) continue; float d = max + 0.1f; Vector3 n = Vector3.up; if (!Cross(b.mesh, b.t.InverseTransformPoint(ray.origin), b.t.InverseTransformDirection(ray.direction), ref d, ref n)) continue;
                Break(b, dir * 2.5f + Vector3.up); gone |= b.kind != 0;
            }
            return gone;
        }
        /// <summary>Upper edge of the windscreen, in car space.</summary>
        public bool WindscreenTop(out Vector3 top)
        {
            top = Vector3.zero; Pane p = Front; if (p == null) return false;
            Vector3 off = p.mid - p.mesh.bounds.center; bool any = false; foreach (Vector3 q in p.mesh.vertices) if (!any || q.y + off.y > top.y) { top = q + off; any = true; }
            return any;
        }
        public Transform Steer { get { return steer; } }
        public Vector3 SteerAxis { get { return steerAxis; } }
        public float SteerDeg { get { return steerNow; } }
        /// <summary>The steering wheel's radius.</summary>
        public float SteerRadius { get { return steer.GetComponent<MeshFilter>().sharedMesh.bounds.max.x - 0.0135f; } }
        public Vector3 Eye { get { return data.V("goz", new Vector3(-0.36f, 0.96f, -0.18f)); } }

        public void Tick(float steerDeg, bool brake, float speed, float dt)
        {
            if (steer != null) { steerNow = Mathf.Lerp(steerNow, steerDeg * data.F("direksiyonKat", 3.4f), 1f - Mathf.Exp(-12f * dt)); steer.localRotation = Quaternion.AngleAxis(-steerNow, steerAxis); }
            if (brake != braking) { braking = brake; foreach (MeshRenderer q in tails) if (q != null) q.sharedMaterial = CarModels.Tail(brake && !TailDead(q)); }
            if (hood != null && hoodLoose && dt > 0f)
            {
                // the lock is broken: the wind lifts the bonnet and shakes it
                float h = Mathf.Min(dt, 0.04f), want = 16f + Mathf.Clamp(speed, 0f, 45f) * 0.75f + Mathf.Sin(Time.time * 23f) * Mathf.Min(6f, speed * 0.25f);
                hoodVel += ((want - hoodNow) * 60f - hoodVel * 7f) * h; hoodNow = Mathf.Clamp(hoodNow + hoodVel * h, 0f, 62f); hood.localRotation = Quaternion.Euler(-hoodNow, 0f, 0f);
            }
        }

        // ---- what breaks off: mirrors, lamps, doors, the bonnet
        class Bit { public string name; public MeshRenderer r; public Transform t; public Mesh mesh; public Vector3 mid; public int side, kind; public bool gone; }
        class Door { public Transform t; public int side; public float ang, vel; public bool open, gone; }
        readonly List<Bit> bits = new List<Bit>(); List<Door> doors; bool hoodGone; Vector3 lastVel; float hoodTime; static readonly Collider[] near = new Collider[12];
        public const float DoorWide = 74f;
        List<Door> Doors() { if (doors == null) { doors = new List<Door>(); if (DoorL != null) doors.Add(new Door { t = DoorL, side = -1 }); if (DoorR != null) doors.Add(new Door { t = DoorR, side = 1 }); } return doors; }
        Door DoorOf(int side) { foreach (Door d in Doors()) if (d.side == side) return d; return null; }
        bool TailDead(MeshRenderer q) { foreach (Bit b in bits) if (b.kind == 2 && b.r == q) return b.gone; return false; }
        public float DoorAngle { get { Door d = DoorOf(-1); return d != null && d.open ? d.ang : 0f; } }
        public bool DoorGone { get { Door d = DoorOf(-1); return d != null && d.gone; } }
        /// <summary>The driver's door is not closed: from now on it swings by itself (it shuts when the car pulls away forwards).</summary>
        public void LeaveDoor(float angle) { Door d = DoorOf(-1); if (d == null || d.gone) return; d.open = true; d.ang = angle; d.vel = 0f; }
        /// <summary>Somebody takes hold of the driver's door.</summary>
        public void TakeDoor() { Door d = DoorOf(-1); if (d != null) d.open = false; }
        /// <summary>Broken headlamp glass: 0 none, 1 one side, 2 both.</summary>
        public int LampsOut { get { int n = 0; foreach (Bit b in bits) if (b.kind == 3 && b.gone) n++; return n; } }
        public string BitState { get { string s = ""; foreach (Bit b in bits) if (b.gone) s += b.name + " "; foreach (Door d in Doors()) s += (d.side < 0 ? "kapiSol" : "kapiSag") + (d.gone ? "=koptu " : d.open ? "=" + d.ang.ToString("0") + " " : "=kapali "); return s + (hoodGone ? "kaput=koptu" : ""); } }

        void Break(Bit b, Vector3 velocity)
        {
            if (b.gone) return; b.gone = true; Camera cam = Camera.main; bool seen = cam == null || (cam.transform.position - b.t.position).sqrMagnitude < 80f * 80f;
            if (b.kind == 0) { if (seen) CarPiece.Drop(b.t, velocity, GetComponentsInChildren<Collider>(), 1.2f); if (AudioManager.I != null && seen) AudioManager.I.PlaySfx(Sfx.GlassBreak, b.t.position, 0.45f, 1.35f); b.r.gameObject.SetActive(false); }
            else if (b.kind == 2) b.r.sharedMaterial = CarModels.Tail(false);
            else { if (seen) { GlassBurst.Make(b.mesh, b.t, velocity); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, b.t.position, 0.5f, 1.2f); } b.r.gameObject.SetActive(false); }
        }
        void Tear(Door d, Vector3 velocity)
        {
            if (d.gone) return; d.gone = true; d.open = false; CarPiece.Drop(d.t, velocity, GetComponentsInChildren<Collider>(), 22f); d.t.gameObject.SetActive(false); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, d.t.position, 0.7f, 1.25f);
        }

        /// <summary>A knock at `world` (m/s into the car): what sits there gets loose. Much smaller knocks than those that dent the body are enough.</summary>
        public void HitParts(Vector3 world, float impact, Vector3 velocity)
        {
            if (car == null) return; Vector3 l = car.InverseTransformPoint(world); Vector3 fly = velocity * 0.55f + Vector3.up * 1.6f;
            foreach (Bit b in bits)
            {
                if (b.gone) continue; float dx = l.x - b.mid.x, dz = l.z - b.mid.z, d = Mathf.Sqrt(dx * dx + dz * dz); bool same = l.x * b.side > 0f;
                if (b.kind == 0) { if (same && Mathf.Abs(dz) < 0.55f && Mathf.Abs(l.x) > Mathf.Abs(b.mid.x) - 0.3f && impact > 3f || same && Mathf.Abs(l.x) > Mathf.Abs(b.mid.x) - 0.3f && impact > 12f && Random.value < 0.6f || impact > 20f && Random.value < 0.45f) Break(b, fly + car.right * (b.side * 1.5f)); }
                else if (l.z * b.mid.z > 0f && Mathf.Abs(l.z) > Mathf.Abs(b.mid.z) - 0.7f && (d < 0.75f && impact > 5f || impact > 8f && same && d < 1.1f || impact > 13f && (same || impact > 18f))) Break(b, fly * 0.6f);
            }
            float hw = 0f; foreach (Bit b in bits) if (b.kind == 0) hw = Mathf.Max(hw, Mathf.Abs(b.mid.x)); if (hw < 0.1f) hw = 0.9f;
            foreach (Door d in Doors())
            {
                if (d.gone) continue; bool atDoor = l.x * d.side > hw - 0.35f && Mathf.Abs(l.z - (d.t.localPosition.z - 0.5f)) < 1f;
                if (d.open && impact > 9f && atDoor) Tear(d, fly); else if (atDoor && impact > 23f && Random.value < 0.6f) Tear(d, fly); else if (!d.open && (atDoor && impact > 13f || impact > 25f) && Random.value < 0.4f) { d.open = true; d.ang = 8f; d.vel = 160f; }
            }
            if (hoodLoose && !hoodGone && l.z > 0.9f && impact > 17f) DropHood(velocity);
        }
        void DropHood(Vector3 velocity) { if (hood == null || hoodGone) return; hoodGone = true; CarPiece.Drop(hood, velocity * 0.6f + Vector3.up * 5f, GetComponentsInChildren<Collider>(), 16f); hood.gameObject.SetActive(false); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, hood.position, 0.6f, 1.3f); }

        /// <summary>The nearest thing within r that is neither this car, nor the ground, nor a person.</summary>
        Collider Touch(Vector3 at, float r)
        {
            int n = Physics.OverlapSphereNonAlloc(at, r, near, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) { Collider c = near[i]; if (c.transform.IsChildOf(transform) || c.attachedRigidbody != null && c.attachedRigidbody.mass < 60f || c is TerrainCollider || c.GetComponentInParent<PlayerController>() != null) continue; return c; }
            return null;
        }

        /// <summary>Every physics step of a car that is driven: open doors swing, and what sticks out of the body can be knocked off.</summary>
        public void Swing(Rigidbody rb, bool driven, float dt)
        {
            if (car == null || rb == null || dt <= 0f) return; Vector3 w = rb.linearVelocity, v = transform.InverseTransformDirection(w), a = transform.InverseTransformDirection(w - lastVel) / dt; lastVel = w; if (a.sqrMagnitude > 60f * 60f) a = a.normalized * 60f; float speed = w.magnitude;
            if (driven && speed > 3f)
                foreach (Bit b in bits) if (!b.gone && b.kind == 0 && b.t.gameObject.activeInHierarchy && Touch(b.t.TransformPoint(new Vector3(b.side * 0.05f, 0f, 0f)), 0.085f) != null) { Break(b, w * 0.35f + Vector3.up * 1.5f - car.right * (b.side * 0.8f)); PadSupport.Rumble(0.25f, 0.4f, 0.12f); }
            foreach (Door d in Doors())
            {
                if (!d.open || d.gone) continue; float s = Mathf.Sin(d.ang * Mathf.Deg2Rad), c = Mathf.Cos(d.ang * Mathf.Deg2Rad);
                // inertia of the leaf (hinged in front), the wind, a little friction
                float acc = -a.z * s * 62f + a.x * -d.side * c * 62f - v.z * Mathf.Abs(v.z) * s * 1.1f - d.vel * 2.2f; if (Mathf.Abs(d.vel) < 6f && Mathf.Abs(acc) < 40f) acc = -d.vel * 10f;
                d.vel = Mathf.Clamp(d.vel + acc * dt, -520f, 520f); d.ang += d.vel * dt; if (d.ang > DoorWide) { d.ang = DoorWide; d.vel *= -0.25f; }
                if (d.ang < 1.5f) { if (d.vel < -25f || speed < 1f) { d.ang = 0f; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, d.t.position, 0.9f); d.open = false; d.vel = 0f; } else { d.ang = 1.5f; d.vel = Mathf.Abs(d.vel) * 0.2f; } }
                d.t.localRotation = Quaternion.Euler(0f, d.side < 0 ? d.ang : -d.ang, 0f);
                if (d.ang > 14f && speed > 0.8f)
                {
                    Bounds bb = d.t.GetComponent<MeshFilter>().sharedMesh.bounds; bool hit = false; for (int k = 0; k < 2 && !hit; k++) hit = Touch(d.t.TransformPoint(new Vector3(bb.center.x, Mathf.Lerp(bb.min.y, bb.max.y, 0.45f), Mathf.Lerp(bb.max.z, bb.min.z, k == 0 ? 0.92f : 0.55f))), 0.12f) != null;
                    // backwards the leaf is bent against its hinges and comes off, forwards it is only slammed shut
                    if (hit && v.z < -1f) Tear(d, w * 0.4f + Vector3.up * 1.2f + car.right * (d.side * 1.6f)); else if (hit && v.z > 0.8f) d.vel = -Mathf.Max(260f, v.z * 60f);
                }
            }
            if (hoodLoose && !hoodGone) { hoodTime = v.z > 36f ? hoodTime + dt : 0f; if (hoodTime > 1.6f) DropHood(w); }
        }

        public void PopHood() { if (hood == null || hoodLoose) return; hoodLoose = true; hoodVel = 160f; if (engine != null) engine.SetActive(true); }

        Pane Front { get { foreach (Pane p in panes) if (p.name == "camOn") return p; return null; } }
        public bool HasWindscreen { get { return Front != null; } }
        public bool WindscreenGone { get { Pane p = Front; return p != null && p.state >= 2; } }
        public string GlassState { get { string s = ""; foreach (Pane p in panes) s += p.name + "=" + p.state + " "; return s; } }

        /// <summary>A crash at `world` (m/s): the nearest pane cracks first, a second or a harder hit shatters it.</summary>
        public bool HitGlass(Vector3 world, float impact, Vector3 velocity)
        {
            if (impact < 10f || panes.Count == 0) return false;
            Vector3 l = car.InverseTransformPoint(world); Pane best = null; float bd = 99f; bool gone = false;
            foreach (Pane p in panes)
            {
                if (p.state >= 2) continue;
                float q = new Vector2(p.mid.x - l.x, p.mid.z - l.z).magnitude; if (p.name == "camOn" && l.z > 0.9f) q *= 0.35f;
                if (q < bd) { bd = q; best = p; }
            }
            if (best != null) gone |= Damage(best, impact > 19f ? 2 : 1, velocity);
            foreach (Pane p in panes)
                if (p != best && p.state < 2 && impact > 15f && Random.value < (impact - 13f) / 22f) gone |= Damage(p, impact > 24f && Random.value < 0.6f ? 2 : 1, velocity);
            return gone;
        }

        bool Damage(Pane p, int by, Vector3 velocity)
        {
            p.state = Mathf.Min(2, p.state + by);
            if (p.state == 1)
            {
                MaterialPropertyBlock m = new MaterialPropertyBlock();
                m.SetFloat(CrackId, 1f); m.SetVector(HitId, new Vector4(Random.Range(0.3f, 0.7f), Random.Range(0.35f, 0.65f), 0f, 0f)); p.r.SetPropertyBlock(m); return false;
            }
            p.go.SetActive(false);
            GlassBurst.Make(p.mesh, p.go.transform, velocity);
            return true;
        }

        /// <summary>The driver goes out through the windscreen: whatever is left of it goes too.</summary>
        public void BreakWindscreen(Vector3 velocity) { Pane p = Front; if (p != null && p.state < 2) Damage(p, 2, velocity); }

        public void Fix()
        {
            foreach (Pane p in panes) { p.state = p.holes = 0; p.r.SetPropertyBlock(null); p.go.SetActive(true); foreach (Transform h in p.go.transform) if (h.name == "BulletHole") Destroy(h.gameObject); }
            foreach (Bit b in bits) { b.gone = false; b.r.gameObject.SetActive(true); } hoodGone = false; if (hood != null) hood.gameObject.SetActive(true); foreach (MeshRenderer q in tails) if (q != null) q.sharedMaterial = CarModels.Tail(braking);
            foreach (Door q in Doors()) { q.open = q.gone = false; q.ang = q.vel = 0f; q.t.gameObject.SetActive(true); q.t.localRotation = Quaternion.identity; }
            Lean(0f, 0f);
            hoodLoose = false; hoodNow = hoodVel = 0f; if (hood != null) hood.localRotation = Quaternion.identity; if (engine != null) engine.SetActive(false);
        }

        public void Burn()
        {
            gone = true; foreach (Pane p in panes) { p.state = 2; p.go.SetActive(false); }
            PopHood(); foreach (Renderer r in painted) if (r != null) r.sharedMaterial = CarModels.Burnt;
            foreach (MeshRenderer q in tails) if (q != null) q.sharedMaterial = CarModels.Burnt;
        }
    }

    /// <summary>A part of a car lying about: a real rigid body with the part's own shape, cleared away after a while.</summary>
    public static class CarPiece
    {
        static readonly Queue<GameObject> all = new Queue<GameObject>();
        public static GameObject Drop(Transform part, Vector3 velocity, Collider[] own, float mass)
        {
            GameObject g = Object.Instantiate(part.gameObject, part.position, part.rotation); g.name = "CarPiece"; g.transform.localScale = part.lossyScale; g.SetActive(true); Bounds b = new Bounds(); bool any = false;
            foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.gameObject.activeInHierarchy) continue; Bounds m = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++) { Vector3 q = g.transform.InverseTransformPoint(f.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1)))); if (any) b.Encapsulate(q); else { b = new Bounds(q, Vector3.zero); any = true; } }
            }
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c); BoxCollider box = g.AddComponent<BoxCollider>(); box.center = b.center; box.size = Vector3.Max(b.size * 0.92f, Vector3.one * 0.03f); foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            if (own != null) foreach (Collider c in own) if (c != null && c.enabled && c.gameObject.activeInHierarchy) Physics.IgnoreCollision(box, c);
            Rigidbody r = g.AddComponent<Rigidbody>(); r.mass = mass; r.interpolation = RigidbodyInterpolation.Interpolate; r.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; r.linearVelocity = velocity; r.angularVelocity = Random.insideUnitSphere * (mass > 10f ? 3.5f : 11f); r.linearDamping = 0.1f; r.angularDamping = 0.35f;
            all.Enqueue(g); while (all.Count > 24) { GameObject old = all.Dequeue(); if (old != null) Object.Destroy(old); } Object.Destroy(g, 90f); return g;
        }
    }

    /// <summary>A pane flying apart: its triangles are cut into splinters that tumble, fall and stay on the road for a while (one draw call).</summary>
    public class GlassBurst : MonoBehaviour
    {
        Vector3[] home, pos, vel, axis, vert; float[] ang, spin; Mesh mesh; float age, ground; int n; bool done;
        static Material shard;
        public static Material Shard { get { if (shard == null) { shard = new Material(CarModels.Glass(1)) { name = "CarShard" }; shard.SetColor("_Tint", new Color(0.62f, 0.74f, 0.76f, 0.5f)); } return shard; } }

        public static void Make(Mesh src, Transform at, Vector3 velocity)
        {
            Camera cam = Camera.main; if (cam != null && (cam.transform.position - at.position).sqrMagnitude > 80f * 80f) return;
            GameObject g = new GameObject("GlassBurst"); GlassBurst b = g.AddComponent<GlassBurst>();
            Vector3[] v = src.vertices; int[] t = src.triangles; List<Vector3> tri = new List<Vector3>(); bool light = GInput.Light;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = at.TransformPoint(v[t[i]]), c = at.TransformPoint(v[t[i + 1]]), d = at.TransformPoint(v[t[i + 2]]);
                if (light) { tri.Add(a); tri.Add(c); tri.Add(d); continue; }
                // four uneven splinters out of every triangle
                Vector3 x = Vector3.Lerp(a, c, Random.Range(0.3f, 0.7f)), y = Vector3.Lerp(c, d, Random.Range(0.3f, 0.7f)), z = Vector3.Lerp(d, a, Random.Range(0.3f, 0.7f));
                tri.AddRange(new[] { a, x, z, x, c, y, z, y, d, x, y, z });
            }
            int n = b.n = Mathf.Min(tri.Count / 3, 1400); b.home = new Vector3[n * 3]; b.pos = new Vector3[n]; b.vel = new Vector3[n]; b.axis = new Vector3[n]; b.ang = new float[n]; b.spin = new float[n]; b.vert = new Vector3[n * 3];
            int[] ix = new int[n * 3]; Vector3[] up = new Vector3[n * 3]; Vector3 flat = velocity; flat.y *= 0.3f;
            for (int i = 0; i < n; i++)
            {
                Vector3 m = (tri[i * 3] + tri[i * 3 + 1] + tri[i * 3 + 2]) / 3f; b.pos[i] = m; Vector3 nr = Random.onUnitSphere; nr.y = Mathf.Abs(nr.y);
                for (int k = 0; k < 3; k++) { b.home[i * 3 + k] = (tri[i * 3 + k] - m) * 0.92f; ix[i * 3 + k] = i * 3 + k; up[i * 3 + k] = nr; }
                b.vel[i] = flat * Random.Range(0.35f, 0.8f) + Random.insideUnitSphere * 2.2f + Vector3.up * Random.Range(0.3f, 2.4f); b.axis[i] = Random.onUnitSphere; b.spin[i] = Random.Range(120f, 900f);
            }
            b.ground = at.position.y - 1f; RaycastHit hit;
            if (Physics.Raycast(at.position + Vector3.up, Vector3.down, out hit, 12f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) b.ground = hit.point.y + 0.015f;
            b.mesh = new Mesh { name = "GlassBurst" }; b.mesh.MarkDynamic(); b.Fill(); b.mesh.uv = new Vector2[n * 3]; b.mesh.normals = up; b.mesh.triangles = ix; b.mesh.bounds = new Bounds(at.position, Vector3.one * 60f);
            g.AddComponent<MeshFilter>().sharedMesh = b.mesh; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Shard; r.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(g, 14f);
        }

        void Fill()
        {
            for (int i = 0; i < n; i++) { Quaternion q = Quaternion.AngleAxis(ang[i], axis[i]); for (int k = 0; k < 3; k++) vert[i * 3 + k] = pos[i] + q * home[i * 3 + k]; }
            mesh.vertices = vert;
        }

        void Update()
        {
            if (done) return;
            float dt = Mathf.Min(0.04f, Time.deltaTime); if (dt <= 0f) return;
            age += dt; bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (spin[i] <= 0f) continue;
                any = true; vel[i].y -= 9.81f * dt; pos[i] += vel[i] * dt; ang[i] += spin[i] * dt;
                if (pos[i].y >= ground) continue;
                pos[i].y = ground;
                if (vel[i].y < -1.2f) { vel[i].y *= -0.22f; vel[i].x *= 0.55f; vel[i].z *= 0.55f; spin[i] *= 0.5f; }
                else
                {
                    // comes to rest flat on the road
                    Quaternion q = Quaternion.AngleAxis(ang[i], axis[i]); for (int k = 0; k < 3; k++) { Vector3 h = q * home[i * 3 + k]; h.y *= 0.1f; home[i * 3 + k] = h; }
                    spin[i] = 0f; ang[i] = 0f; axis[i] = Vector3.up;
                }
            }
            Fill(); if (!any || age > 6f) done = true;
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
