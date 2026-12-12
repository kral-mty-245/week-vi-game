using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// NOMI: the second playable character (replaces Elif). The model is Taha's own NOMI.blend, exported part by part
    /// (head, body, two hands, two feet - it has floating hands and feet and no skeleton). Each part is hung on the
    /// matching joint of a normal character rig, so NOMI walks, runs, sits in cars and fights with the existing
    /// animations while the model itself stays exactly as designed. The human meshes of that rig are hidden.
    /// </summary>
    public static class NomiSkin
    {
        public const string Name = "NOMI";
        static GameObject source;
        static Material blue, eye, earIn;

        /// <summary>Puts NOMI on the rig (no-op if the model is missing, the rig then stays a normal person).</summary>
        public static bool Apply(CharacterRig rig)
        {
            if (rig == null) return false;
            if (source == null) source = Resources.Load<GameObject>("Models/NOMI");
            if (source == null) { Debug.LogWarning("[NOMI] Models/NOMI missing"); return false; }
            if (blue == null)
            {
                blue = MaterialLibrary.CarPaint(new Color(0.16f, 0.40f, 0.86f)); blue = new Material(blue) { name = "NOMI_Mavi" };
                eye = new Material(MaterialLibrary.CarPaint(new Color(0.02f, 0.025f, 0.05f))) { name = "NOMI_Goz" };
                earIn = new Material(MaterialLibrary.CarPaint(new Color(0.10f, 0.28f, 0.66f))) { name = "NOMI_KulakIci" };
            }

            // hide the human body (the rig keeps working as the skeleton)
            foreach (Renderer r in rig.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            rig.renderers.Clear();
            rig.headRenderers.Clear();
            rig.shirtRenderer = null;
            rig.pantsRenderer = null;

            Transform root = rig.transform;
            Transform foot = rig.kneeL != null ? rig.kneeL : rig.legL;
            Transform footR = rig.kneeR != null ? rig.kneeR : rig.legR;
            Attach(rig, root, "NOMI_Head", rig.head != null ? rig.head : rig.torso, true);
            Attach(rig, root, "NOMI_Body", rig.torso != null ? rig.torso : rig.hips, false);
            Attach(rig, root, "NOMI_HandL", rig.handL != null ? rig.handL : rig.elbowL, false, rig.handR != null ? rig.handR : rig.elbowR);
            Attach(rig, root, "NOMI_HandR", rig.handR != null ? rig.handR : rig.elbowR, false, rig.handL != null ? rig.handL : rig.elbowL);
            Attach(rig, root, "NOMI_FootL", foot, false, footR);
            Attach(rig, root, "NOMI_FootR", footR, false, foot);
            // NOMI's hands float further out than a person's: weapons go into the visible hand
            if (rig.handR != null)
            {
                Renderer hand = null;
                foreach (Renderer r in rig.handR.GetComponentsInChildren<Renderer>()) if (r.enabled) hand = r;
                if (hand != null)
                {
                    Transform grip = new GameObject("NOMI_Grip").transform;
                    grip.SetParent(rig.handR, false);
                    grip.position = hand.bounds.center;
                    grip.localScale = Vector3.one * 1.6f;   // or the gun disappears inside the big round hand
                    rig.handR = grip;
                }
            }
            rig.gameObject.name = rig.gameObject.name + "_NOMI";
            return true;
        }

        static void Attach(CharacterRig rig, Transform root, string part, Transform bone, bool head, Transform alt = null)
        {
            if (bone == null) return;
            Transform src = FindDeep(source.transform, part);
            if (src == null) { Debug.LogWarning("[NOMI] part missing: " + part); return; }
            GameObject g = Object.Instantiate(src.gameObject);
            g.name = part;
            // the designed position relative to the character's feet (rig in its rest pose right after building)
            g.transform.SetParent(root, false);
            g.transform.localPosition = src.localPosition;
            g.transform.localRotation = src.localRotation;   // the eyes are already on the +Z side (it was the guns that pointed backwards)
            g.transform.localScale = src.localScale;
            // the model's "L" parts can sit on the rig's right side: hang each on the nearer joint
            if (alt != null && (alt.position - g.transform.position).sqrMagnitude < (bone.position - g.transform.position).sqrMagnitude) bone = alt;
            g.transform.SetParent(bone, true);
            g.layer = rig.gameObject.layer;
            if (head) Debug.Log("[NOMI] head src=" + src.localRotation.eulerAngles + " world=" + g.transform.rotation.eulerAngles + " rig=" + root.rotation.eulerAngles + " bone=" + bone.name);
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name : "";
                    ms[i] = n.Contains("Goz") ? eye : n.Contains("KulakIci") ? earIn : blue;
                }
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.enabled = true;
                rig.renderers.Add(r);
                if (head) rig.headRenderers.Add(r);
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { Transform f = FindDeep(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }
    }
}
