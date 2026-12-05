using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Physics ragdoll for the cube characters. Every limb box becomes a rigidbody joined to its parent with a
    /// CharacterJoint, so a car hit throws the body over the bonnet, it tumbles and slides, and (if still alive) the
    /// character picks itself up again. Used for pedestrians, police and the player.
    /// </summary>
    public class Ragdoll : MonoBehaviour
    {
        public const int Layer = 2;   // ignored by camera / weapon raycasts, still collides with the world and cars

        class Part
        {
            public Transform t;
            public Rigidbody rb;
            public BoxCollider col;
            public CharacterJoint joint;
            public Vector3 lp;
            public Quaternion lr;
            public int layer;
        }

        CharacterRig rig;
        readonly List<Part> parts = new List<Part>();
        bool active;
        float stillTime;
        float activeTime;

        public bool Active { get { return active; } }
        /// <summary>Seconds the body has been lying (almost) still.</summary>
        public float StillTime { get { return stillTime; } }
        public float ActiveTime { get { return activeTime; } }
        public Vector3 HipsPosition { get { return rig != null && rig.hips != null ? rig.hips.position : transform.position; } }

        public static Ragdoll Of(CharacterRig rig)
        {
            if (rig == null) return null;
            Ragdoll r = rig.GetComponent<Ragdoll>();
            if (r == null) { r = rig.gameObject.AddComponent<Ragdoll>(); r.rig = rig; }
            return r;
        }

        /// <summary>Goes limp and flies off with `velocity` (m/s) and `spin` (rad/s on the hips).</summary>
        public void Activate(Vector3 velocity, Vector3 spin)
        {
            if (rig == null || rig.hips == null) return;
            if (active) { Push(velocity, spin); return; }
            active = true;
            stillTime = 0f;
            activeTime = 0f;
            if (rig.anim != null) rig.anim.enabled = false;
            parts.Clear();

            AddPart(rig.hips, null, 12f, 20f, 20f);
            AddPart(rig.torso, rig.hips, 15f, 25f, 30f);
            AddPart(rig.head, rig.torso, 5f, 35f, 40f);
            AddPart(rig.armL, rig.torso, 3f, 80f, 70f);
            AddPart(rig.elbowL, rig.armL, 2f, 5f, 10f, true);
            AddPart(rig.armR, rig.torso, 3f, 80f, 70f);
            AddPart(rig.elbowR, rig.armR, 2f, 5f, 10f, true);
            AddPart(rig.legL, rig.hips, 7f, 45f, 30f);
            AddPart(rig.kneeL, rig.legL, 5f, 5f, 8f, true);
            AddPart(rig.legR, rig.hips, 7f, 45f, 30f);
            AddPart(rig.kneeR, rig.legR, 5f, 5f, 8f, true);

            Push(velocity, spin);
        }

        void Push(Vector3 velocity, Vector3 spin)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Rigidbody rb = parts[i].rb;
                if (rb == null) continue;
                // limbs lag a touch behind the body: it reads as being hit, not as a statue flying
                float lag = i == 0 || i == 1 ? 1f : Random.Range(0.75f, 1.05f);
                rb.linearVelocity = velocity * lag;
                rb.angularVelocity = i == 0 ? spin : spin * 0.6f + Random.insideUnitSphere * 2f;
            }
        }

        void AddPart(Transform bone, Transform parent, float mass, float swing, float twist, bool hinge = false)
        {
            if (bone == null) return;
            Part p = new Part { t = bone, lp = bone.localPosition, lr = bone.localRotation, layer = bone.gameObject.layer };
            Bounds b = BoneBounds(bone);
            p.col = bone.gameObject.AddComponent<BoxCollider>();
            p.col.center = b.center;
            p.col.size = new Vector3(Mathf.Max(0.08f, b.size.x), Mathf.Max(0.08f, b.size.y), Mathf.Max(0.08f, b.size.z));
            bone.gameObject.layer = Layer;
            p.rb = bone.gameObject.AddComponent<Rigidbody>();
            p.rb.mass = mass;
            p.rb.linearDamping = 0.05f;
            p.rb.angularDamping = 0.6f;
            p.rb.interpolation = RigidbodyInterpolation.Interpolate;
            p.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            p.rb.solverIterations = 12;
            if (parent != null)
            {
                Part pp = Find(parent);
                if (pp != null)
                {
                    p.joint = bone.gameObject.AddComponent<CharacterJoint>();
                    p.joint.connectedBody = pp.rb;
                    p.joint.enableProjection = true;
                    p.joint.axis = hinge ? Vector3.right : Vector3.up;
                    p.joint.swingAxis = hinge ? Vector3.up : Vector3.right;
                    SoftJointLimit low = new SoftJointLimit { limit = hinge ? -120f : -twist };
                    SoftJointLimit high = new SoftJointLimit { limit = hinge ? 25f : twist };
                    SoftJointLimit s1 = new SoftJointLimit { limit = hinge ? 3f : swing };
                    SoftJointLimit s2 = new SoftJointLimit { limit = hinge ? 3f : swing * 0.8f };
                    p.joint.lowTwistLimit = low;
                    p.joint.highTwistLimit = high;
                    p.joint.swing1Limit = s1;
                    p.joint.swing2Limit = s2;
                }
            }
            parts.Add(p);
        }

        Part Find(Transform t)
        {
            for (int i = 0; i < parts.Count; i++) if (parts[i].t == t) return parts[i];
            return null;
        }

        /// <summary>Bounds of the boxes that belong to this bone itself (child bones are skipped), in bone space.</summary>
        Bounds BoneBounds(Transform bone)
        {
            Bounds b = new Bounds();
            bool any = false;
            for (int i = 0; i < bone.childCount; i++)
            {
                Transform c = bone.GetChild(i);
                if (IsBone(c)) continue;
                MeshFilter mf = c.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 size = Vector3.Scale(mb.size, c.localScale);
                Bounds cb = new Bounds(c.localPosition + Vector3.Scale(mb.center, c.localScale), size);
                if (!any) { b = cb; any = true; } else b.Encapsulate(cb);
            }
            if (!any) b = new Bounds(new Vector3(0f, -0.15f, 0f), new Vector3(0.15f, 0.3f, 0.15f));
            return b;
        }

        bool IsBone(Transform t)
        {
            return t == rig.hips || t == rig.torso || t == rig.head || t == rig.armL || t == rig.armR || t == rig.elbowL || t == rig.elbowR
                || t == rig.legL || t == rig.legR || t == rig.kneeL || t == rig.kneeR || t == rig.handL || t == rig.handR
                || t.name == "Neck" || t.GetComponent<MeshFilter>() == null && t.childCount > 0;
        }

        void FixedUpdate()
        {
            if (!active || parts.Count == 0 || parts[0].rb == null) return;
            activeTime += Time.fixedDeltaTime;
            float v = parts[0].rb.linearVelocity.magnitude + (parts.Count > 1 && parts[1].rb != null ? parts[1].rb.linearVelocity.magnitude : 0f);
            if (v < 0.6f) stillTime += Time.fixedDeltaTime; else stillTime = 0f;
            // a body that rolled under the map is caught
            if (parts[0].t.position.y < -20f) stillTime = 99f;
        }

        /// <summary>
        /// Back to an animated character: limbs snap to the stored pose and the root is placed where the hips came to rest,
        /// facing the way the body lies. Returns the new standing position.
        /// </summary>
        public Vector3 Deactivate(Transform root)
        {
            if (!active) return root.position;
            active = false;
            Vector3 hips = rig.hips.position;
            Vector3 headPos = rig.head != null ? rig.head.position : hips + root.forward;
            Vector3 face = headPos - hips; face.y = 0f;
            bool faceDown = rig.torso != null && Vector3.Dot(rig.torso.forward, Vector3.down) > 0f;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                Part p = parts[i];
                if (p.joint != null) Destroy(p.joint);
            }
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                Part p = parts[i];
                if (p.rb != null) { p.rb.isKinematic = true; Destroy(p.rb); }
                if (p.col != null) Destroy(p.col);
                p.t.localPosition = p.lp;
                p.t.localRotation = p.lr;
                p.t.gameObject.layer = p.layer;
            }
            parts.Clear();
            Vector3 stand = hips;
            RaycastHit hit;
            if (Physics.Raycast(hips + Vector3.up * 1.5f, Vector3.down, out hit, 6f, ~((1 << Layer) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore))
                stand.y = hit.point.y;
            else stand.y = root.position.y;
            root.position = stand;
            if (face.sqrMagnitude > 0.01f) root.rotation = Quaternion.LookRotation(-face.normalized, Vector3.up);   // gets up facing away from where the head lay
            rig.transform.localPosition = Vector3.zero;
            rig.transform.localRotation = Quaternion.identity;
            if (rig.anim != null) { rig.anim.enabled = true; rig.anim.Recover(); }
            CubeAnimator ca = rig.GetComponent<CubeAnimator>();
            if (ca != null) ca.Play(faceDown ? "getup_front" : "getup_back");
            return stand;
        }
    }
}
