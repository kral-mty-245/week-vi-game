using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: real gun meshes from "Low-Poly Weapon Asset Pack" by r2detta (Sketchfab, CC Attribution 4.0), exported per
    /// weapon to Resources/Models/Weapons/&lt;id&gt;.fbx with the pivot at the grip. Each is scaled to a real-world length,
    /// turned so the muzzle points along the hand rig's +Z, and given shaded gun-metal materials (the pack has no textures).
    /// </summary>
    public static class WeaponModels
    {
        public const string Credit = "Silah modelleri: \"Low-Poly Weapon Asset Pack\" — r2detta (Sketchfab), CC BY 4.0";

        static readonly Dictionary<string, float> Length = new Dictionary<string, float>
        {
            { "pistol", 0.22f }, { "glock", 0.2f }, { "smg", 0.36f }, { "uzi", 0.32f }, { "rifle", 0.92f },
            { "ak47", 0.88f }, { "m4", 0.86f }, { "shotgun", 0.95f }, { "sniper", 1.18f }, { "minigun", 1.0f },
        };
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static bool TryBuild(WeaponDef def, Transform root)
        {
            float len;
            if (def == null || !Length.TryGetValue(def.id, out len)) return false;
            GameObject src;
            if (!cache.TryGetValue(def.id, out src)) { src = Resources.Load<GameObject>("Models/Weapons/" + def.id); cache[def.id] = src; }
            if (src == null) return false;
            GameObject g = Object.Instantiate(src, root, false);
            g.name = "Model";
            MeshFilter mf = g.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { Object.Destroy(g); return false; }
            Bounds b = mf.sharedMesh.bounds;
            // the mesh may sit on a child with its own (unit-conversion) scale: measure in the model root's space
            Vector3 ls = mf.transform.lossyScale; float gs = Mathf.Max(0.0001f, g.transform.lossyScale.x);
            float raw = Mathf.Max(b.size.x * Mathf.Abs(ls.x), Mathf.Max(b.size.y * Mathf.Abs(ls.y), b.size.z * Mathf.Abs(ls.z))) / gs;
            Debug.Log("[Guns] " + def.id + " raw=" + raw.ToString("F3") + " childScale=" + ls);
            float s = raw > 0.001f ? len / raw : 1f;
            // exported muzzle points along the model's -X
            g.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);   // muzzle came out along -X: turn it to +Z
            g.transform.localScale = g.transform.localScale * s;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = Mat(ms[i] != null ? ms[i].name : "60");
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.03f, len * 0.62f);
            return true;
        }

        static Material Mat(string name)
        {
            name = name.Replace(" (Instance)", "");
            Material m;
            if (mats.TryGetValue(name, out m)) return m;
            int n;
            Color c = name.StartsWith("Glass") ? new Color(0.08f, 0.12f, 0.16f) : name.StartsWith("White") ? new Color(0.78f, 0.78f, 0.76f)
                : int.TryParse(name, out n) ? Color.Lerp(new Color(0.03f, 0.03f, 0.035f), new Color(0.55f, 0.55f, 0.56f), 1f - n / 100f) : new Color(0.2f, 0.2f, 0.21f);
            m = new Material(MaterialLibrary.CarPaint(c)) { name = "Gun_" + name };
            mats[name] = m;
            return m;
        }
    }
}
