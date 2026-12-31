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

        /// <summary>NOMI's skin (also for the hands seen from the own eyes).</summary>
        public static Material Blue { get { if (blue == null) blue = new Material(MaterialLibrary.CarPaint(new Color(0.16f, 0.40f, 0.86f))) { name = "NOMI_Mavi" }; return blue; } }
        public static bool Is(CharacterRig r) { return r != null && r.doll != null; }

        /// <summary>Puts NOMI on the rig (no-op if the model is missing, the rig then stays a normal person).</summary>
        public static bool Apply(CharacterRig rig)
        {
            if (rig == null) return false;
            if (source == null) source = Resources.Load<GameObject>("Models/NOMI");
            if (source == null) { Debug.LogWarning("[NOMI] Models/NOMI missing"); return false; }
            if (blue == null || eye == null)
            {
                blue = Blue;
                eye = new Material(MaterialLibrary.CarPaint(new Color(0.02f, 0.025f, 0.05f))) { name = "NOMI_Goz" };
                earIn = new Material(MaterialLibrary.CarPaint(new Color(0.10f, 0.28f, 0.66f))) { name = "NOMI_KulakIci" };
            }

            if (rig.human != null) { Object.Destroy(rig.human.gameObject); rig.human = null; }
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
            NomiDoll doll = rig.gameObject.AddComponent<NomiDoll>(); rig.doll = doll;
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
                    rig.handR = grip; doll.grip = grip;
                    // the rude gesture: a finger of its own on the round hand
                    GameObject fg = GameObject.CreatePrimitive(PrimitiveType.Capsule); fg.name = "NOMI_Parmak"; Object.Destroy(fg.GetComponent<Collider>()); fg.transform.SetParent(grip, false); fg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    fg.transform.localPosition = new Vector3(0f, 0f, 0.115f); fg.transform.localScale = new Vector3(0.042f, 0.062f, 0.042f); Renderer fgr = fg.GetComponent<Renderer>(); fgr.sharedMaterial = blue; rig.renderers.Add(fgr); fg.layer = rig.gameObject.layer; fg.SetActive(false); rig.finger = fg;
                }
            }
            doll.Rest(rig);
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

        /// <summary>7.7: something that hangs on one of NOMI's parts and is drawn in the space of the standing body (feet at the origin); b = the part there.</summary>
        public static Transform Frame(CharacterRig rig, string part, out Bounds b)
        {
            b = new Bounds(); Transform on = FindDeep(rig.transform, part), src = source != null ? FindDeep(source.transform, part) : null; if (on == null || src == null) return null;
            Transform f = on.Find("Kiyafet"); Matrix4x4 m = Matrix4x4.TRS(src.localPosition, src.localRotation, src.localScale); bool any = false;
            foreach (MeshFilter q in src.GetComponentsInChildren<MeshFilter>(true)) { if (q.sharedMesh == null) continue; Matrix4x4 w = m * src.worldToLocalMatrix * q.transform.localToWorldMatrix; Bounds k = q.sharedMesh.bounds; for (int i = 0; i < 8; i++) { Vector3 p = w.MultiplyPoint3x4(k.center + Vector3.Scale(k.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
            if (part == "NOMI_Head") Eyes(src, m);
            if (f != null) return f; f = new GameObject("Kiyafet").transform; f.SetParent(on, false); Matrix4x4 inv = m.inverse; f.localPosition = inv.MultiplyPoint3x4(Vector3.zero); f.localRotation = Quaternion.Inverse(src.localRotation); Vector3 s = src.localScale; f.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z); return f;
        }
        public static float EyeY = 1.4f, EyeZ = 0.3f, EyeW = 0.12f; static bool eyesDone;
        /// <summary>Where the eyes are: the middle, the front and half their distance.</summary>
        static void Eyes(Transform src, Matrix4x4 m)
        {
            if (eyesDone) return; eyesDone = true; Vector3 lo = Vector3.one * 9f, hi = -lo; int n = 0; float sx = 0f, sy = 0f;
            foreach (MeshRenderer r in src.GetComponentsInChildren<MeshRenderer>(true))
            {
                Mesh me = r.GetComponent<MeshFilter>().sharedMesh; if (me == null || !me.isReadable) continue; Vector3[] v = me.vertices; Material[] ms = r.sharedMaterials; Matrix4x4 w = m * src.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int s = 0; s < me.subMeshCount && s < ms.Length; s++) { if (ms[s] == null || !ms[s].name.Contains("Goz")) continue; foreach (int i in me.GetTriangles(s)) { Vector3 p = w.MultiplyPoint3x4(v[i]); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); sx += Mathf.Abs(p.x); sy += p.y; n++; } }
            }
            if (n > 0) { EyeY = sy / n; EyeZ = hi.z; EyeW = sx / n; } Debug.Log("[NOMI] goz y=" + EyeY.ToString("0.00") + " z=" + EyeZ.ToString("0.00") + " x=" + EyeW.ToString("0.00") + " n=" + n);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { Transform f = FindDeep(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }
    }

    /// <summary>
    /// NOMI has floating hands, so they may not swing on the long arms of the hidden person (they flew over his head with a gun and out of the car).
    /// His hands follow the movement of the arms from where they were designed; at the wheel every part has its own place in the seat.
    /// </summary>
    public class NomiDoll : MonoBehaviour
    {
        class Part { public Transform t, joint; public Vector3 lp, ls, mid, at, jointAt; public Quaternion lr, rr; public int kind, side; }
        CharacterRig rig; readonly System.Collections.Generic.List<Part> parts = new System.Collections.Generic.List<Part>(); public Transform grip; Vector3 gripLp, hips0; float cab, aim, low; bool limp;

        public void Rest(CharacterRig r)
        {
            rig = r; hips0 = r.transform.InverseTransformPoint(r.hips.position); if (grip != null) gripLp = grip.localPosition; low = 9f;
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
            {
                int kind = t.name == "NOMI_Head" ? 0 : t.name == "NOMI_Body" ? 1 : t.name == "NOMI_HandL" || t.name == "NOMI_HandR" ? 2 : t.name == "NOMI_FootL" || t.name == "NOMI_FootR" ? 3 : -1; if (kind < 0) continue; Renderer[] rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds); Vector3 at = r.transform.InverseTransformPoint(b.center); if (kind == 1) low = r.transform.InverseTransformPoint(b.min).y;
                parts.Add(new Part { t = t, joint = t.parent, lp = t.localPosition, lr = t.localRotation, ls = t.localScale, mid = t.InverseTransformPoint(b.center), at = at, jointAt = r.transform.InverseTransformPoint(t.parent.position), rr = Quaternion.Inverse(r.transform.rotation) * t.rotation, kind = kind, side = at.x < 0f ? -1 : 1 });
            }
        }

        public void Pose()
        {
            CharacterAnimator a = rig.anim; bool l = a == null || !a.enabled || a.Dead; if (l && limp) return; limp = l;
            foreach (Part p in parts) { p.t.localPosition = p.lp; p.t.localRotation = p.lr; p.t.localScale = p.ls; } if (grip != null) grip.localPosition = gripLp; if (l) { cab = aim = 0f; return; }
            Transform root = rig.transform; float dt = Time.deltaTime; bool sit = a.Seated && !a.Aiming && a.SeatLean > 1f && a.SeatLean < 20f; cab = Mathf.MoveTowards(cab, sit ? 1f : 0f, dt * 5f); aim = Mathf.MoveTowards(aim, a.Aiming ? 1f : 0f, dt * 6f); float k = Mathf.SmoothStep(0f, 1f, cab);
            Vector3 shift = root.InverseTransformPoint(rig.hips.position) - hips0; float z = Mathf.Max(0.2f, root.lossyScale.y), seat = 0.78f - 0.10f / z, small = 0.59f * Mathf.Sqrt(z / 0.945f) / z; Transform wheel = null;
            if (k > 0f) { PlayerController pc = GetComponentInParent<PlayerController>(); if (pc != null && pc.CurrentVehicle != null && pc.CurrentVehicle.body != null) wheel = pc.CurrentVehicle.body.Steer; }
            foreach (Part p in parts)
            {
                Vector3 to = root.InverseTransformPoint(p.t.TransformPoint(p.mid));
                if (p.kind == 2)
                {
                    Vector3 j = root.InverseTransformPoint(p.joint.position), d = j - p.jointAt - shift; d.y *= 0.62f; to = p.at + shift + d;
                    float front = Mathf.Clamp01((to.z - 0.12f) * 3f); to.x = Mathf.Lerp(to.x, Mathf.Clamp(j.x, -0.26f, 0.26f), Mathf.Max(front * 0.35f, aim * 0.85f)); if (Mathf.Abs(to.x) < 0.3f && to.z < 0.34f && to.z > -0.2f && aim > 0f) to.z = Mathf.Lerp(to.z, 0.34f, aim); to.y -= 0.14f * aim;
                }
                else if (k <= 0f) continue;
                if (k > 0f)
                {
                    Vector3 c = p.at; c.y = seat + (p.at.y - low) * small; c.x *= small;
                    if (p.kind < 2) c.x += 0.05f / z; if (p.kind == 0) c.z += 0.02f; else if (p.kind == 2) c = wheel != null ? root.InverseTransformPoint(wheel.position + root.right * (0.17f * p.side) - root.forward * 0.02f) : new Vector3(0.23f * p.side, seat + 0.55f, 0.55f); else if (p.kind == 3) c = new Vector3(0.15f * p.side, seat - 0.09f / z, 0.52f / z);
                    to = Vector3.Lerp(to, c, k); p.t.rotation = Quaternion.Slerp(p.t.rotation, root.rotation * p.rr, k); p.t.localScale = p.ls * Mathf.Lerp(1f, p.kind == 2 ? 0.62f : p.kind == 3 ? 0.7f : small, k);
                }
                p.t.position += root.TransformPoint(to) - p.t.TransformPoint(p.mid); if (p.kind == 2 && grip != null && p.joint == grip.parent) grip.position = p.t.TransformPoint(p.mid);
            }
        }
    }

    /// <summary>
    /// Realistic people for NOMI City (made with MakeHuman from CC0 parts, see Kaynak/insan.py): a skinned body on 22 bones that follows the box rig.
    /// Walking, running, standing and talking use real motion clips (Quaternius, CC0, Resources/NomiInsan/hareket.bytes); everything else (aiming,
    /// gestures, driving, ragdoll...) is copied from the rig's joints. All rotations are "against the pose standing with hanging arms", so clips and rig fit every body.
    /// </summary>
    public class NomiInsan : MonoBehaviour
    {
        class Clip { public int n; public bool loop; public float speed; public Quaternion[] rot; public Vector3[] hip; }
        public static readonly string[] Bones = { "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "thigh_l", "calf_l", "foot_l", "ball_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "thigh_r", "calf_r", "foot_r", "ball_r" };
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 0, 10, 11, 12, 3, 14, 15, 16, 0, 18, 19, 20 };
        static readonly string[] Men = { "e1", "e2", "e4", "e5", "e6", "e8", "e9", "e10", "e11", "e12", "e13", "e15", "e17", "e18" }, MenDark = { "e3", "e7", "e14", "e16" }, Women = { "k1", "k3", "k4", "k5", "k6", "k8", "k9", "k10", "k11", "k12", "k13", "k15", "k17", "k18" }, WomenDark = { "k2", "k7", "k14", "k16" }, Cops = { "p1", "p3", "p4" };
        static readonly System.Collections.Generic.HashSet<string> Suits = new System.Collections.Generic.HashSet<string> { "e2", "e7", "e12", "e13", "e18", "k3", "k7", "k10", "k12", "k17", "k18" }, Old = new System.Collections.Generic.HashSet<string> { "e4", "e12", "e16", "k5", "k16", "k17" }, Beard = new System.Collections.Generic.HashSet<string> { "e1", "e3", "e6", "e9", "e10", "e11", "e14", "e17", "e18" }, Scarf = new System.Collections.Generic.HashSet<string> { "k9", "k10", "k11" };
        static readonly string[] Boys = { "e5", "e8", "e15" }, Girls = { "k1", "k4", "k6", "k8" }, Aunts = { "k9", "k10", "k11", "k5", "k17" }, Uncles = { "e4", "e12", "e4", "e9", "e10" };
        /// <summary>Colours of headscarves; hair of people with a beard stays dark, that of old people grey.</summary>
        static Color Hair(string id, Color natural, System.Random r) { return Scarf.Contains(id) ? Color.HSVToRGB((float)r.NextDouble(), 0.12f + 0.45f * (float)r.NextDouble(), 0.25f + 0.60f * (float)r.NextDouble()) : Old.Contains(id) ? Color.Lerp(new Color(0.42f, 0.41f, 0.40f), new Color(0.72f, 0.71f, 0.69f), (float)r.NextDouble()) : Beard.Contains(id) ? Color.Lerp(new Color(0.05f, 0.04f, 0.035f), new Color(0.16f, 0.10f, 0.06f), (float)r.NextDouble()) : natural; }
        static System.Collections.Generic.Dictionary<string, Clip> clips;

        CharacterRig rig; Transform[] b; Vector3 pelvis; float leg, k = 1f, wU, wL, air, t, tp, fade = 1f, rate = 1f, own; Clip cur, prev; string curName; bool formal; Material mat; SkinnedMeshRenderer[] sk; int skip; bool still, shade = true; float pend, limpT; bool cabin; static int eyeFrame = -1; static Vector3 eyeAt;
        bool light; readonly Quaternion[] W = new Quaternion[22], Q = new Quaternion[22];

        public static bool Off;
        static bool Load()
        {
            if (clips != null) return clips.Count > 0; clips = new System.Collections.Generic.Dictionary<string, Clip>(); TextAsset ta = Resources.Load<TextAsset>("NomiInsan/hareket"); if (ta == null) return false;
            System.IO.BinaryReader r = new System.IO.BinaryReader(new System.IO.MemoryStream(ta.bytes)); r.ReadInt32(); int nb = r.ReadInt32(), nc = r.ReadInt32();
            for (int c = 0; c < nc; c++)
            {
                string n = System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32())); Clip q = new Clip { n = r.ReadInt32(), loop = r.ReadInt32() == 1, speed = r.ReadSingle() }; q.rot = new Quaternion[q.n * nb]; q.hip = new Vector3[q.n];
                for (int i = 0; i < q.rot.Length; i++) { float x = r.ReadInt16() / 32767f, y = r.ReadInt16() / 32767f, z = r.ReadInt16() / 32767f, w = r.ReadInt16() / 32767f; q.rot[i] = new Quaternion(x, y, z, w).normalized; }
                for (int i = 0; i < q.n; i++) q.hip[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); clips[n] = q;
            }
            return clips.Count > 0;
        }

        static Transform Templates() { Transform t = NomiCity.I != null && !NomiCity.Lite ? NomiCity.I.transform.Find("Insanlar") : null; return t != null ? t : LaLook.Models; }

        /// <summary>Everybody who was built before the city was there (the player) gets a real body too.</summary>
        public static void UpgradeAll()
        {
            foreach (CharacterRig r in FindObjectsByType<CharacterRig>(FindObjectsInactive.Include))
                if (r.human == null && !r.name.EndsWith("_NOMI") && Apply(r) && r.anim != null) { r.anim.Init(r); if (r.Cube != null) r.Cube.Rest(); r.SetFirstPerson(false); RemotePlayer rp = r.name == "RemoteAvatar" ? r.GetComponentInParent<RemotePlayer>() : null; if (rp != null) rp.Redress(); }
            Wardrobe.Wear();
        }

        /// <summary>Which body and which colours belong to a style (also used by the editor, which bakes the people in the cars).</summary>
        public class Kit { public string id; public float want, own; public bool me, formal; public Color ust, alt, sac; }
        public static Kit Choose(CharacterStyle s, string name)
        {
            Kit k = new Kit(); System.Random r = new System.Random((int)(s.skin.r * 9973f) ^ (int)(s.shirt.g * 7919f) * 31 ^ (int)(s.hair.r * 104729f) ^ (int)(s.height * 100003f)); float tone = s.skin.maxColorComponent; bool police = s.cop || s.hatOn && s.hat.b < 0.2f && s.shirt.b < 0.4f && s.shirt.r < 0.15f && !s.stripe, me = name == "Leo" || name == "RemoteAvatar", child = s.height < 0.8f; float hh, hs, hv; Color.RGBToHSV(s.hair, out hh, out hs, out hv); bool grey = hs < 0.15f && hv > 0.55f;
            string id = me ? "kaan" : name == "Teyze" ? Pick(Aunts, r) : name == "Amca" ? Pick(Uncles, r) : child ? Pick(s.female ? Girls : Boys, r) : grey && !police ? (s.female ? (s.jacket ? "k17" : "k5") : s.jacket ? "e12" : "e4") : police ? (s.female ? "p2" : Cops[r.Next(Cops.Length)]) : Pick(s.female ? (tone < 0.55f ? WomenDark : Women) : (tone < 0.55f ? MenDark : Men), r);
            k.id = id; k.me = me; k.want = child ? -s.height : s.female ? Mathf.Lerp(1.60f, 1.74f, (float)r.NextDouble()) : me ? 1.82f : Mathf.Lerp(1.70f, 1.87f, (float)r.NextDouble()); bool suit = Suits.Contains(id); k.formal = suit || r.NextDouble() < 0.5;
            if (me) k.alt = Full(s.pants);   // Kaan: white shirt, navy trousers
            if (!me && !police)
            {
                if (child) k.ust = Full(s.shirt * 0.9f); else if (s.jacketColor.r < 0f || r.NextDouble() < (suit ? 0.6 : 0.75)) { Color u = suit ? Color.HSVToRGB((float)r.NextDouble(), 0.18f, 0.10f + 0.22f * (float)r.NextDouble()) : Color.Lerp(s.shirt, Color.grey * s.shirt.grayscale * 2f, 0.35f) * 0.86f; k.ust = Full(u); if (suit) k.alt = Full(u); }
                if (!suit && r.NextDouble() < 0.6) k.alt = Full(s.pants * 0.95f); k.sac = Full(Hair(id, s.hair, r));
            }
            k.own = (float)r.NextDouble(); return k;
        }
        static Color Full(Color c) { c.a = 1f; return c; }

        public static bool Apply(CharacterRig rig)
        {
            if (rig == null || rig.style == null || (!NomiCity.On || NomiCity.Lite) && !LaLook.Fits(rig) || rig.name == "Bake" || rig.name.StartsWith("NOMI") || rig.name == "Leo" || rig.name == "RemoteAvatar" || !Load()) return false; Transform all = Templates(); if (all == null) return false;
            Kit c = Choose(rig.style, rig.name); Transform src = all.Find(c.id); if (src == null && c.me) src = all.Find("e1"); if (src == null) return false; bool me = c.me;
            GameObject g = Instantiate(src.gameObject, rig.transform, false); g.name = "Insan"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.SetActive(true); NomiInsan h = g.AddComponent<NomiInsan>(); h.rig = rig; h.Bind();
            float tall = h.P(5).y + 0.17f, want = c.want < 0f ? -tall * c.want : c.want; h.k = want / tall / Mathf.Max(0.2f, rig.transform.localScale.y);
            // the joints of the rig move to the real body, so guns, the camera and the ragdoll fit
            Set(rig.hips, h.P(0) * h.k); Set(rig.torso, (h.P(2) - h.P(0)) * h.k); Set(rig.head, (h.P(5) - h.P(2)) * h.k); Set(rig.armL, (h.P(7) - h.P(2)) * h.k); Set(rig.armR, (h.P(15) - h.P(2)) * h.k); Set(rig.elbowL, (h.P(8) - h.P(7)) * h.k); Set(rig.elbowR, (h.P(16) - h.P(15)) * h.k);
            Set(rig.handL, (h.P(9) - h.P(8)) * h.k); Set(rig.handR, (h.P(17) - h.P(16)) * h.k); Set(rig.legL, (h.P(10) - h.P(0)) * h.k); Set(rig.legR, (h.P(18) - h.P(0)) * h.k); Set(rig.kneeL, (h.P(11) - h.P(10)) * h.k); Set(rig.kneeR, (h.P(19) - h.P(18)) * h.k);
            g.transform.localScale = Vector3.one * h.k;
            foreach (Renderer q in rig.GetComponentsInChildren<Renderer>(true)) if (!q.transform.IsChildOf(g.transform)) q.enabled = false; rig.renderers.Clear(); rig.headRenderers.Clear();
            h.mat = new Material(h.sk[0].sharedMaterial); foreach (SkinnedMeshRenderer q in h.sk) { q.sharedMaterial = h.mat; rig.renderers.Add(q); } h.baseUst = h.mat.HasProperty("_Ust") ? h.mat.GetColor("_Ust") : Color.clear; if (me) h.Anchors();
            h.formal = c.formal; if (c.ust.a > 0f) h.Tint("_Ust", c.ust); if (c.alt.a > 0f) h.Tint("_Alt", c.alt); if (c.sac.a > 0f) h.Tint("_Sac", c.sac);
            h.own = c.own; h.t = h.own * 60f; rig.human = h; if (me) { Outfit.Dress(rig, ""); if (rig.name == "Leo") HairStyler.Again(rig); } return true;
        }
        static string Pick(string[] l, System.Random r) { return l[r.Next(l.Length)]; }
        static void Set(Transform t, Vector3 p) { if (t != null) t.localPosition = p; }
        public void Tint(string what, Color c) { if (mat != null) { c.a = 1f; mat.SetColor(what, c); } }
        void OnDestroy() { if (mat != null) Destroy(mat); if (counted) guests--; }
        bool counted; static int guests;
        /// <summary>Phones and smart boards: so many people who only sit and stand (benches, buses, rides) at a time.</summary>
        public static int GuestMax { get { return SmartBoard.On ? 8 : new[] { 10, 24, 40, 60 }[Mathf.Clamp(GameSettings.Quality, 0, 3)]; } }
        /// <summary>The colour of the top without a coat over it.</summary>
        public Color baseUst;
        /// <summary>Until then the joints of the rig are posed by hand (football tricks): the body follows them.</summary>
        public float Raw;
        /// <summary>Where hats and bags hang: upright frames in metres on the head and the chest.</summary>
        public Transform HeadAt, BodyAt;
        void Anchors()
        {
            float s = rig.transform.lossyScale.y; for (int i = 0; i < 2; i++) { Transform t = new GameObject(i == 0 ? "Kafa" : "Govde").transform; t.rotation = transform.rotation; t.localScale = Vector3.one * s; t.position = i == 0 ? b[5].position : b[4].position - transform.up * 0.6f * s; t.SetParent(b[i == 0 ? 5 : 3], true); if (i == 0) HeadAt = t; else BodyAt = t; }
        }

        // ---- the face: shapes of the nearest level of detail (open mouth, round mouth, smile, eyelids, brows, hands)
        static readonly string[] Shapes = { "ac", "oo", "gul", "kirp", "kas", "kiz", "kork", "el_ac", "el_yum" };
        SkinnedMeshRenderer face; readonly int[] sx = new int[9]; readonly float[] sv = new float[9], sg = new float[9]; float blink = 1f, faceIdle;
        void FindFace()
        {
            foreach (SkinnedMeshRenderer q in sk) if (q.name == "LOD0" && q.sharedMesh != null && q.sharedMesh.blendShapeCount > 0) face = q; if (face == null) return;
            for (int i = 0; i < 9; i++) sx[i] = face.sharedMesh.GetBlendShapeIndex(Shapes[i]);
        }
        /// <summary>talk: the mouth moves; mood: -1 angry .. 1 happy; fear, fist 0..1.</summary>
        void Face(bool talk, float mood, float fear, float fist, float dt)
        {
            if (face == null || !face.isVisible) return; float d = (transform.position - eyeAt).sqrMagnitude; if (d > 22f * 22f) { if (faceIdle > 0f) return; faceIdle = 1f; for (int i = 0; i < 9; i++) { sv[i] = 0f; if (sx[i] >= 0) face.SetBlendShapeWeight(sx[i], 0f); } return; }
            faceIdle = 0f; float T = Time.time + own * 50f; blink -= dt; if (blink < -0.16f) blink = 1.6f + 4.2f * Mathf.PerlinNoise(T, own * 9f); float lid = blink < 0f ? 1f - Mathf.Abs(blink + 0.08f) / 0.08f : 0f;
            float say = talk ? Mathf.Clamp01(Mathf.PerlinNoise(T * 0.7f, 5f) * 2.4f - 0.45f) : 0f, w = Mathf.PerlinNoise(T * 7.5f, own * 31f), v = Mathf.PerlinNoise(own * 17f, T * 4.3f);
            sg[0] = say * Mathf.Clamp01(w * 1.5f - 0.25f) * 0.62f + fear * 0.35f; sg[1] = say * Mathf.Clamp01(v * 2f - 0.8f) * 0.7f; sg[2] = Mathf.Clamp01(mood) * (0.35f + 0.25f * v); sg[3] = lid; sg[4] = talk ? Mathf.Clamp01(Mathf.PerlinNoise(T * 1.3f, 2f) * 2f - 0.9f) * 0.8f : 0f; sg[5] = Mathf.Clamp01(-mood) * 0.9f; sg[6] = fear; sg[7] = talk ? Mathf.Clamp01(Mathf.PerlinNoise(T * 0.9f, 8f) * 2f - 0.7f) * 0.8f : 0f; sg[8] = fist * 0.9f;
            for (int i = 0; i < 9; i++) { if (sx[i] < 0) continue; float n = i == 3 ? sg[3] : Mathf.Lerp(sv[i], sg[i], 1f - Mathf.Exp(-dt * (i < 2 ? 18f : 7f))); if (Mathf.Abs(n - sv[i]) < 0.004f) continue; sv[i] = n; face.SetBlendShapeWeight(sx[i], n * 100f); }
        }
        void Bind()
        {
            b = new Transform[22]; sk = GetComponentsInChildren<SkinnedMeshRenderer>(true); FindFace(); if (GInput.Light && face == null) { light = true; foreach (SkinnedMeshRenderer q in sk) { q.quality = SkinQuality.Bone2; if (SmartBoard.On) q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } } System.Collections.Generic.Dictionary<string, Transform> d = new System.Collections.Generic.Dictionary<string, Transform>(); foreach (Transform q in GetComponentsInChildren<Transform>(true)) d[q.name] = q;
            for (int i = 0; i < 22; i++) b[i] = d[Bones[i]]; pelvis = P(0); leg = P(10).y; for (int i = 0; i < 22; i++) W[i] = Q[i] = Quaternion.identity;
        }
        Vector3 P(int i) { return transform.InverseTransformPoint(b[i].position); }

        static void Sample(Clip c, float f, Quaternion[] o, float w, ref Vector3 hip)
        {
            float x = c.loop ? Mathf.Repeat(f, c.n - 1) : Mathf.Clamp(f, 0f, c.n - 1); int i = Mathf.Min((int)x, c.n - 2), j = i + 1; float u = x - i;
            for (int n = 0; n < 22; n++) { Quaternion q = Quaternion.Slerp(c.rot[i * 22 + n], c.rot[j * 22 + n], u); o[n] = w >= 1f ? q : Quaternion.Slerp(o[n], q, w); } Vector3 h = Vector3.Lerp(c.hip[i], c.hip[j], u); hip = w >= 1f ? h : Vector3.Lerp(hip, h, w);
        }
        /// <summary>People in the clips stand like a fighter with bent knees: on the street they stand upright.</summary>
        static void Relax(Quaternion[] o, ref Vector3 hip, float w)
        {
            if (w <= 0f) return; float a = 1f - 0.72f * w, c = 1f - 0.35f * w; for (int n = 0; n < 22; n++) { bool l = n >= 10 && n <= 13 || n >= 18; o[n] = Quaternion.Slerp(Quaternion.identity, o[n], l || n == 0 ? a : n == 7 || n == 15 ? c : 1f); } hip *= a;
        }
        /// <summary>The clips were made for a broad figure: arms a little closer to the body.</summary>
        static void ArmsIn(Quaternion[] o) { Quaternion l = Quaternion.Euler(0f, 0f, 7f), r = Quaternion.Euler(0f, 0f, -7f); for (int n = 7; n < 10; n++) { o[n] = l * o[n]; o[n + 8] = r * o[n + 8]; } }

        void Go(string n, float r) { Clip c; if (!clips.TryGetValue(n, out c)) return; rate = r; if (n == curName) return; if (cur != null) { prev = cur; tp = t; t = cur.loop && c.loop ? t / (cur.n - 1) * (c.n - 1) : 0f; fade = 0f; } cur = c; curName = n; }

        public void Pose(CubeAnimator c)
        {
            if (Off || b == null || rig.anim == null) return; float dt = Time.deltaTime + pend; pend = 0f; CharacterAnimator a = rig.anim; bool limp = !a.enabled || a.Dead;
            // far away or behind the camera: a few updates a second are enough
            bool seen = false; for (int i = 0; i < sk.Length; i++) if (sk[i].isVisible) seen = true; if (!seen && !limp && ++skip % 12 != 0) { pend = Mathf.Min(dt, 0.5f); return; }
            if (eyeFrame != Time.frameCount) { eyeFrame = Time.frameCount; Camera ec = Camera.main; if (ec != null) eyeAt = ec.transform.position; }
            float far = (transform.position - eyeAt).sqrMagnitude; bool sh = far < 60f * 60f; if (sh != shade && sk[0].shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && !SmartBoard.On) { shade = sh; foreach (SkinnedMeshRenderer r in sk) r.shadowCastingMode = sh ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; }
            int every = limp || far < (light ? 18f * 18f : 28f * 28f) ? 1 : far < (light ? 34f * 34f : 60f * 60f) ? 2 : 4; if (every > 1 && (Time.frameCount + (int)(own * 97f)) % every != 0) { pend = dt; Hold(rig.handR, 17, 16); Hold(rig.handL, 9, 8); return; }
            float sp = a.Speed; air = a.Grounded || a.Seated ? 0f : air + dt; string ov = c != null && sp < 0.6f && a.Grounded ? c.BaseOverride : null; bool hand = Time.time < Raw, q = !hand && !limp && !a.Swimming && !a.Seated && !a.Flipping;
            float need = leg * k * rig.transform.lossyScale.y; string n = "idle"; float rt = 1f;
            if (!string.IsNullOrEmpty(ov)) { if (ov == "talk_loop") n = "talk"; else if (ov == "listen_loop" || ov == "wait_idle") n = "idle"; else q = false; }
            else if (air > 0.35f) n = "fall"; else if (a.Crouching) { n = sp > 0.3f ? "crouch_walk" : "crouch"; if (sp > 0.3f) rt = Rate(n, sp, need); }
            else if (sp < 0.2f) n = a.Talking ? "talk" : "idle"; else if (sp < 2.4f) { n = formal ? "walk2" : "walk"; rt = Rate(n, sp, need); } else if (sp < 4.8f) { n = "jog"; rt = Rate(n, sp, need); } else { n = "sprint"; rt = Rate(n, sp, need); }
            Go(n, rt); t += dt * 30f * rate; if (prev != null) { tp += dt * 30f * rate; fade += dt * 5f; if (fade >= 1f) prev = null; }
            bool act = c != null && c.Busy, hands = hand || a.Aiming || a.CurrentGesture != CharacterAnimator.Gesture.None || act; float m = dt * 7f; if (limp) { wU = wL = 0f; } else { wU = Mathf.MoveTowards(wU, q && !hands ? 1f : 0f, m); wL = Mathf.MoveTowards(wL, q && !(act && sp < 0.6f) ? 1f : 0f, m); }

            Vector3 hip = Vector3.zero; if (wU > 0f || wL > 0f)
            {
                float calm = curName == "idle" || curName == "talk" ? 1f : 0f; if (prev != null) { Sample(prev, tp, Q, 1f, ref hip); Sample(cur, t, Q, Mathf.SmoothStep(0f, 1f, fade), ref hip); still = calm > 0f; Relax(Q, ref hip, calm * Mathf.SmoothStep(0f, 1f, fade)); } else { Sample(cur, t, Q, 1f, ref hip); Relax(Q, ref hip, calm); } ArmsIn(Q);
            }
            Quaternion inv = Quaternion.Inverse(rig.transform.rotation), H = inv * rig.hips.rotation, T = inv * rig.torso.rotation, D = inv * rig.head.rotation;
            for (int s = 0; s < 2; s++)
            {
                int o = s * 8; Quaternion up = inv * (s == 0 ? rig.armL : rig.armR).rotation, lo = inv * (s == 0 ? rig.elbowL : rig.elbowR).rotation, th = inv * (s == 0 ? rig.legL : rig.legR).rotation, ca = inv * (s == 0 ? rig.kneeL : rig.kneeR).rotation;
                W[6 + o] = T; W[7 + o] = up; W[8 + o] = lo; W[9 + o] = lo; W[10 + o] = th; W[11 + o] = ca; W[12 + o] = W[13 + o] = limp || a.Swimming ? ca : Quaternion.Slerp(ca, Quaternion.Euler(0f, H.eulerAngles.y, 0f), 0.85f);
            }
            W[0] = H; W[1] = Quaternion.Slerp(H, T, 0.4f); W[2] = Quaternion.Slerp(H, T, 0.75f); W[3] = T; W[4] = Quaternion.Slerp(T, D, 0.45f); W[5] = D; float look = c != null ? c.LookWeight : 0f;
            for (int i = 0; i < 22; i++) { bool l = i == 0 || i >= 10 && i <= 13 || i >= 18; float w = l ? wL : wU; if (i == 5) w *= 1f - look; else if (i == 4) w *= 1f - look * 0.5f; if (w > 0f) W[i] = w >= 1f ? Q[i] : Quaternion.Slerp(W[i], Q[i], w); }
            // at the wheel: the cars shrink the old big-headed figure, a real body sits at almost full size, leaning back with the legs stretched out
            bool cab = !limp && a.Seated && !a.Aiming && a.SeatLean > 1f && a.SeatLean < 20f;
            if (cab)
            {
                W[0] = Quaternion.Euler(-16f, 0f, 0f); W[1] = Quaternion.Euler(-15f, 0f, 0f); W[2] = Quaternion.Euler(-12f, 0f, 0f); W[3] = Quaternion.Euler(-9f, 0f, 0f); W[4] = Quaternion.Slerp(W[3], D, 0.6f); W[5] = D;
                for (int s = 0; s < 2; s++) { int o = s * 8; float m1 = s == 0 ? -1f : 1f; W[6 + o] = W[3]; W[7 + o] = Quaternion.Euler(-44f, 0f, 5f * m1); W[8 + o] = Quaternion.Euler(-88f, -10f * m1, 0f); W[9 + o] = Quaternion.Euler(-78f, -12f * m1, 0f); W[10 + o] = Quaternion.Euler(-80f, 6f * m1, 0f); W[11 + o] = Quaternion.Euler(-36f, 4f * m1, 0f); W[12 + o] = W[13 + o] = Quaternion.Euler(-22f, 4f * m1, 0f); }
            }
            if (cab || cabin) { float z = rig.transform.localScale.y; transform.localScale = Vector3.one * (k * (cab ? Mathf.Min(0.95f, z * 1.29f) / Mathf.Max(0.2f, z) : 1f)); cabin = cab; }
            // hands up: open palms beside the head, elbows out; some go down on their knees
            bool give = !limp && !cab && a.CurrentGesture == CharacterAnimator.Gesture.Panic && sp < 0.4f && a.Grounded; sur = Mathf.MoveTowards(sur, give ? 1f : 0f, dt * 3.4f); kne = Mathf.MoveTowards(kne, give && a.Crouching ? 1f : 0f, dt * 2.2f);
            if (sur > 0f)
            {
                float e = Mathf.SmoothStep(0f, 1f, sur), kn = Mathf.SmoothStep(0f, 1f, kne), sh1 = Mathf.Sin(Time.time * 17f + own * 40f) * 1.1f + Mathf.Sin(Time.time * 2.3f + own * 9f) * 2f;
                for (int s = 0; s < 2; s++)
                {
                    int o = s * 8; float m1 = s == 0 ? -1f : 1f; W[6 + o] = Quaternion.Slerp(W[6 + o], T * Quaternion.Euler(0f, 0f, 9f * m1), e); W[7 + o] = Quaternion.Slerp(W[7 + o], T * Quaternion.Euler(0f, 0f, (104f + sh1 + own * 8f) * m1) * Quaternion.Euler(0f, 35f * m1, 0f), e); W[8 + o] = Quaternion.Slerp(W[8 + o], T * Quaternion.Euler(0f, 0f, (166f + sh1) * m1) * Quaternion.Euler(0f, 72f * m1, 0f), e); W[9 + o] = Quaternion.Slerp(W[9 + o], T * Quaternion.Euler(0f, 0f, (174f - sh1) * m1) * Quaternion.Euler(0f, 95f * m1, 0f), e);
                    if (kn > 0f) { W[10 + o] = Quaternion.Slerp(W[10 + o], Quaternion.Euler(-6f, 0f, 7f * m1), kn); W[11 + o] = Quaternion.Slerp(W[11 + o], Quaternion.Euler(87f, 0f, 0f), kn); W[12 + o] = W[13 + o] = Quaternion.Slerp(W[12 + o], Quaternion.Euler(158f, 0f, 0f), kn); }
                }
                if (kn > 0f) { W[0] = Quaternion.Slerp(W[0], Quaternion.identity, kn); W[1] = Quaternion.Slerp(W[1], Quaternion.Euler(3f, 0f, 0f), kn); W[2] = Quaternion.Slerp(W[2], Quaternion.Euler(5f, 0f, 0f), kn); W[3] = Quaternion.Slerp(W[3], Quaternion.Euler(6f, 0f, 0f), kn); }
            }
            if (!limp && !cab && StreetPlus.Holds(rig)) { W[15] = Quaternion.Euler(-26f, 0f, 7f); W[16] = Quaternion.Euler(-112f, 0f, -5f); W[17] = W[16]; }   // an umbrella in the right hand
            // lying on the ground: legs and arms do not stay up in the air
            limpT = limp ? limpT + dt : 0f; if (limpT > 0.5f) { Vector3 up = inv * Vector3.up; float w = Mathf.Clamp01((limpT - 0.5f) * 1.4f); for (int s = 0; s < 2; s++) { int o = s * 8; W[7 + o] = Fall(W[7 + o], up, w); W[8 + o] = Fall(W[8 + o], up, w); W[9 + o] = W[8 + o]; W[10 + o] = Fall(W[10 + o], up, w); W[11 + o] = Fall(W[11 + o], up, w); W[12 + o] = W[13 + o] = W[11 + o] * Quaternion.Euler(35f * w, 0f, 0f); } }
            Put(cab ? transform.InverseTransformPoint(rig.transform.TransformPoint(new Vector3(0f, 0.78f, 0f)) + rig.transform.up * 0.08f) : Vector3.Lerp(Vector3.Lerp(transform.InverseTransformPoint(rig.hips.position), pelvis + hip * leg, wL), pelvis + Vector3.down * (leg * 0.5f + 0.02f), Mathf.SmoothStep(0f, 1f, kne)));
            // what people hold follows the real hands
            if (!limp) { Hold(rig.handR, 17, 16); Hold(rig.handL, 9, 8); }
            if (limp) { if (face != null && sv[3] < 1f && sx[3] >= 0) { for (int i = 0; i < 9; i++) if (sx[i] >= 0) face.SetBlendShapeWeight(sx[i], i == 3 ? 100f : i == 0 ? 14f : 0f); sv[3] = 1f; } }
            else { bool panic = a.CurrentGesture == CharacterAnimator.Gesture.Panic, hurt = a.CurrentGesture == CharacterAnimator.Gesture.Hurt, angry = a.Aiming || a.CurrentGesture == CharacterAnimator.Gesture.Shove; Face(a.Talking || panic || n == "talk", angry || hurt ? -1f : own > 0.55f ? own - 0.4f : 0f, panic ? 1f : hurt ? 0.4f : 0f, a.Aiming || cab ? 1f : sp > 4.8f ? 0.55f : 0f, dt); }
        }
        static Quaternion Fall(Quaternion q, Vector3 up, float w) { Vector3 d = q * Vector3.down; float h = Vector3.Dot(d, up); if (h < 0.06f) return q; Vector3 f = d - up * (h - 0.03f); return f.sqrMagnitude < 0.01f ? q : Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(d, f.normalized), w) * q; }
        public Transform Neck { get { return b != null && b.Length > 4 ? b[4] : null; } }
        void Hold(Transform h, int hand, int arm) { if (h == null) return; h.SetPositionAndRotation(b[hand].position + b[hand].rotation * Vector3.down * (0.075f * transform.lossyScale.y), b[arm].rotation); }
        float Rate(string n, float sp, float need) { float v = clips[n].speed * need; return v > 0.2f ? Mathf.Clamp(sp / v, 0.55f, 1.7f) : 1f; }
        void Put(Vector3 hip) { b[0].localPosition = hip; b[0].localRotation = W[0]; for (int i = 1; i < 22; i++) b[i].localRotation = Quaternion.Inverse(W[Parent[i]]) * W[i]; }

        // ---- guests of the coast: people without a brain who lie, sit, stand and talk at a marker
        static readonly string[] Beach = { "e1", "k1", "e4", "k4", "e5", "k5", "e6", "k6", "e8", "k8", "e3", "k2", "e9", "k9", "e10", "k11", "e11", "k13", "e14", "k14", "e15", "k15", "e16", "k16", "e17", "k18" }; string guest, id2; float seat, sur, kne;
        public static NomiInsan Guest(Transform at, string what, int seed, string who = null)
        {
            if (!Load() || GInput.Light && NomiCity.Lite && guests >= GuestMax) return null; Transform all = Templates(); if (all == null) return null; System.Random r = new System.Random(seed * 7919 + 13); string id = who ?? Beach[r.Next(Beach.Length)]; Transform src = all.Find(id); if (src == null) return null;
            GameObject g = Instantiate(src.gameObject, at, false); g.name = "Misafir"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = what == "yat" || Still(what) ? Quaternion.identity : Quaternion.Euler(0f, what == "bag" || what == "bin" || what == "yuru" ? 0f : (float)r.NextDouble() * 24f - 12f, 0f); g.SetActive(true); NomiInsan h = g.AddComponent<NomiInsan>(); h.Bind(); h.guest = what; guests++; h.counted = true; h.id2 = id[0] == 'k' && seed % 2 == 0 ? "walk2" : "walk";
            float tall = h.P(5).y + 0.17f, want = id[0] == 'k' ? Mathf.Lerp(1.60f, 1.74f, (float)r.NextDouble()) : Mathf.Lerp(1.70f, 1.87f, (float)r.NextDouble()); h.k = want / tall; g.transform.localScale = Vector3.one * h.k; h.mat = new Material(h.sk[0].sharedMaterial); foreach (SkinnedMeshRenderer q in h.sk) { q.sharedMaterial = h.mat; if (what == "su") q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            h.Tint("_Ust", Color.HSVToRGB((float)r.NextDouble(), 0.15f + 0.5f * (float)r.NextDouble(), 0.35f + 0.45f * (float)r.NextDouble())); if (r.NextDouble() < 0.6) h.Tint("_Alt", Color.HSVToRGB((float)r.NextDouble(), 0.12f + 0.25f * (float)r.NextDouble(), 0.25f + 0.45f * (float)r.NextDouble()));
            h.Tint("_Sac", Hair(id, Color.HSVToRGB(0.07f, 0.5f, 0.05f + 0.3f * (float)r.NextDouble() * (float)r.NextDouble()), r)); h.own = (float)r.NextDouble(); h.t = h.own * 60f; h.rate = 0.85f + 0.3f * h.own; h.seat = what == "yat" ? 0.52f : 0.55f; if (what == "yat") h.Lie(r); else { h.Choose(); h.Live(0f, true); } return h;
        }
        static bool Still(string w) { return w == "otur" || w == "sofor" || w == "telefon2" || w == "git" || w == "tut" || w == "telefon" || w == "bekle" || w == "gitar"; }
        static bool Sits(string w) { return w == "otur" || w == "bag" || w == "bin" || w == "sofor" || w == "telefon2"; }
        void Choose() { clips.TryGetValue(guest == "konus" ? "talk" : Sits(guest) ? "sit" : guest == "yuru" || guest == "git" ? id2 : "idle", out cur); if (guest == "yuru") rate = 1f; else if (guest == "git") { float v = clips[id2].speed * leg * k; rate = v > 0.2f ? 1.55f / v : 1f; } else rate = 0.85f + 0.3f * own; }
        /// <summary>A guest starts to do something else: "git" walks (whoever moves it), "tut" holds on to the strap, "telefon" looks at the phone.</summary>
        public void Do(string what) { if (guest == what) return; guest = what; Choose(); }
        /// <summary>On a sun bed: back on the raised part, legs out, sometimes one knee up.</summary>
        void Lie(System.Random r)
        {
            float j = (float)r.NextDouble() * 6f - 3f; W[0] = Quaternion.Euler(-72f, 0f, 0f); W[1] = Quaternion.Euler(-66f, 0f, 0f); W[2] = Quaternion.Euler(-61f, 0f, 0f); W[3] = Quaternion.Euler(-58f, 0f, 0f); W[4] = Quaternion.Euler(-50f, j, 0f); W[5] = Quaternion.Euler(-40f, j * 4f, 0f); int up = r.Next(4);
            for (int s = 0; s < 2; s++) { int o = s * 8; float m = s == 0 ? -1f : 1f; bool knee = up == s; W[6 + o] = W[3]; W[7 + o] = Quaternion.Euler(-46f, 0f, 13f * m); W[8 + o] = Quaternion.Euler(-80f, -8f * m, 4f * m); W[9 + o] = Quaternion.Euler(-84f, -8f * m, 0f); W[10 + o] = Quaternion.Euler(knee ? -132f : -89f, 5f * m, 0f); W[11 + o] = Quaternion.Euler(knee ? -42f : -91f, 4f * m, 0f); W[12 + o] = W[13 + o] = Quaternion.Euler(knee ? -4f : -66f, 6f * m, 0f); }
            Put(new Vector3(0f, seat / k, 0f));
        }
        /// <summary>Breathing and talking, only when somebody can see it.</summary>
        public void Live(float dt, bool always)
        {
            if (cur == null || guest == "yat") return; pend += dt; if (!always) { bool seen = false; for (int i = 0; i < sk.Length; i++) if (sk[i].isVisible) seen = true; if (!seen || (Time.frameCount + (int)(own * 97f)) % 2 != 0) return; }
            if (eyeFrame != Time.frameCount) { eyeFrame = Time.frameCount; Camera ec = Camera.main; if (ec != null) eyeAt = ec.transform.position; } Face(guest == "konus", own > 0.4f ? own - 0.3f : 0f, 0f, guest == "sofor" || guest == "tut" ? 1f : 0f, pend);
            t += pend * 30f * rate; pend = 0f; Vector3 hip = Vector3.zero; Sample(cur, t, W, 1f, ref hip); bool sit = Sits(guest); if (!sit && guest != "yuru" && guest != "git") Relax(W, ref hip, 1f); ArmsIn(W); Vector3 p = pelvis + hip * leg; if (sit) p = new Vector3(0f, seat / k, -0.04f);
            if (guest == "bag") { float up = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f + own * 9f); up = own < 0.45f ? 1f : up * up; for (int s = 0; s < 2; s++) { int o = s * 8; float m = s == 0 ? -1f : 1f, q = Mathf.Sin(Time.time * 5f + own * 20f + s) * 7f; W[7 + o] = Quaternion.Slerp(W[7 + o], Quaternion.Euler(-158f + q, 0f, 16f * m), up); W[8 + o] = Quaternion.Slerp(W[8 + o], Quaternion.Euler(-170f + q, 0f, 9f * m), up); W[9 + o] = W[8 + o]; } }
            else if (guest == "tut") { float q = Mathf.Sin(Time.time * 1.1f + own * 20f) * 3f; W[15] = Quaternion.Euler(-150f + q, 0f, 14f); W[16] = Quaternion.Euler(-172f + q, 0f, 2f); W[17] = W[16]; }
            else if (guest == "gitar") { float q = Mathf.Sin(Time.time * 11.6f) * 7f; W[7] = Quaternion.Euler(-34f, 0f, -34f); W[8] = Quaternion.Euler(-92f, -20f, -18f); W[9] = W[8]; W[15] = Quaternion.Euler(6f, 0f, 20f); W[16] = Quaternion.Euler(-64f + q, -46f, 0f); W[17] = W[16]; W[4] = W[4] * Quaternion.Euler(9f, 0f, 0f); }
            else if (guest == "telefon" || guest == "telefon2") { W[15] = Quaternion.Euler(-24f, 0f, 6f); W[16] = Quaternion.Euler(-112f, 0f, -16f); W[17] = W[16]; W[4] = W[4] * Quaternion.Euler(10f, 0f, 0f); W[5] = W[5] * Quaternion.Euler(18f, 0f, 0f); }
            else if (guest == "sofor") for (int s = 0; s < 2; s++) { int o = s * 8; float m = s == 0 ? -1f : 1f; W[7 + o] = Quaternion.Euler(-34f, 0f, 9f * m); W[8 + o] = Quaternion.Euler(-78f, 0f, -7f * m); W[9 + o] = W[8 + o]; }
            else if (guest == "bin") for (int s = 0; s < 2; s++) { int o = s * 8; float m = s == 0 ? -1f : 1f; W[10 + o] = Quaternion.Euler(-42f, 0f, 30f * m); W[11 + o] = Quaternion.Euler(14f, 0f, 9f * m); W[12 + o] = W[13 + o] = Quaternion.Euler(0f, 0f, 0f); W[7 + o] = Quaternion.Euler(-52f, 0f, 4f * m); W[8 + o] = W[9 + o] = Quaternion.Euler(-88f, 0f, -8f * m); }
            else if (guest == "yuru") { float round = Mathf.Repeat(Time.time * 1.18f + own * 60f, 60f), z = Mathf.PingPong(round, 30f) - 15f, turn = round < 30f ? Mathf.SmoothStep(-180f, 0f, round / 1.2f) : Mathf.SmoothStep(0f, 180f, (round - 30f) / 1.2f); transform.localPosition = new Vector3(Mathf.Sin(z * 0.21f + own * 6f) * 0.7f, 0f, z); transform.localRotation = Quaternion.Euler(0f, turn, 0f); rate = clips[id2].speed * leg * k > 0.2f ? 1.18f / (clips[id2].speed * leg * k) : 1f; } else if (guest == "su") p.y += Mathf.Sin(t * 0.05f + own * 6f) * 0.05f; Put(p);
        }

        /// <summary>For pictures from the editor: a row of all people, everyone in the middle of some movement.</summary>
        public static GameObject Row(Transform city, Transform cam, float dist, float step, string film = null)
        {
            clips = null; if (!Load()) return null; GameObject g = new GameObject("Sira"); Transform all = city.Find("Insanlar"); string[] what = { "walk", "idle", "walk2", "talk", "jog", "idle", "walk2", "idle", "walk" }; int i = 0, n = all.childCount; Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            if (film != null)
            {
                // one stride of one person from the side, like the pictures of a film
                Transform who = all.Find(film.EndsWith("2") ? "k1" : "e1"); for (int j = 0; j < 9; j++)
                {
                    GameObject o = Instantiate(who.gameObject, g.transform, false); o.SetActive(true); NomiInsan h = o.AddComponent<NomiInsan>(); Vector3 p = cam.position + f * dist + r * ((j - 4) * step); RaycastHit hit; if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 12f)) p = hit.point;
                    o.transform.SetPositionAndRotation(p, Quaternion.LookRotation(j == 8 ? -f : r)); h.Bind(); Vector3 hip = Vector3.zero; Sample(clips[film], j / 8f * (clips[film].n - 1), h.W, 1f, ref hip); ArmsIn(h.W); h.Put(h.pelvis + hip * h.leg);
                }
                return g;
            }
            foreach (Transform s in all)
            {
                GameObject o = Instantiate(s.gameObject, g.transform, false); o.SetActive(true); NomiInsan h = o.AddComponent<NomiInsan>(); Vector3 p = cam.position + f * (dist + (i % 2) * 1.3f) + r * ((i - (n - 1) * 0.5f) * step); RaycastHit hit; if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 12f)) p = hit.point; else p.y = city.position.y + 0.15f;
                o.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-f) * Quaternion.Euler(0f, (i * 47) % 70 - 35, 0f)); h.Bind(); Vector3 hip = Vector3.zero; string w = what[i % what.Length]; Sample(clips[w], i * 7.3f, h.W, 1f, ref hip); Relax(h.W, ref hip, w == "idle" || w == "talk" ? 1f : 0f); ArmsIn(h.W); h.Put(h.pelvis + hip * h.leg); i++;
            }
            return g;
        }
    }
}
