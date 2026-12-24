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
            public int layer; public Part up;
        }
        float side, seed, checkAt, alive = 1f, stagger, grounded; bool dead; int hurtSide;
        SpringJoint grip; float gripEnd, gripTry, steady; int grips; bool catches;
        /// <summary>Found the balance again without falling.</summary>
        public bool Standing { get { return active && !dead && steady > 0.35f; } }
        /// <summary>QA: how often a hand got hold of something.</summary>
        public int Grips { get { return grips; } }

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
            AddPart(rig.armL, rig.torso, 3f, 115f, 70f);
            AddPart(rig.elbowL, rig.armL, 2f, 5f, 10f, true);
            AddPart(rig.armR, rig.torso, 3f, 115f, 70f);
            AddPart(rig.elbowR, rig.armR, 2f, 5f, 10f, true);
            AddPart(rig.legL, rig.hips, 7f, 75f, 30f);
            AddPart(rig.kneeL, rig.legL, 5f, 5f, 8f, true);
            AddPart(rig.legR, rig.hips, 7f, 75f, 30f);
            AddPart(rig.kneeR, rig.legR, 5f, 5f, 8f, true);

            seed = Random.value * 50f; side = Random.value < 0.5f ? -1f : 1f; hurtSide = Random.Range(0, 3); dead = IsDead(); alive = 1f; grounded = 0f; checkAt = 0f;
            // a light push is caught with a few steps, a hard one sweeps the feet away
            float push = new Vector2(velocity.x, velocity.z).magnitude; stagger = dead || velocity.y > 2.6f ? 0f : Mathf.Clamp01(1.25f - push / 7f) * Random.Range(0.7f, 1.3f); steady = 0f; grips = 0; gripTry = 0.12f; catches = stagger > 0.55f && Random.value < 0.75f;
            Push(velocity, spin);
        }

        bool IsDead()
        {
            Pedestrian p = GetComponentInParent<Pedestrian>(); if (p != null) return p.IsDead; PlayerController pl = GetComponentInParent<PlayerController>(); return pl != null && GameManager.I != null && GameManager.I.Phase == GamePhase.Dead;
        }

        // ---- muscles: somebody who is alive does not fall like a sack
        /// <summary>Turns a limb towards a pose given against its parent (degrees).</summary>
        void Drive(Transform bone, float x, float y, float z, float force)
        {
            Part p = Find(bone); if (p == null || p.rb == null || p.up == null || p.up.rb == null || force <= 0f) return;
            Quaternion d = p.up.rb.rotation * Quaternion.Euler(x, y, z) * Quaternion.Inverse(p.rb.rotation); if (d.w < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w); float a; Vector3 ax; d.ToAngleAxis(out a, out ax); if (float.IsInfinity(ax.x) || a < 0.5f) return;
            Vector3 rel = p.rb.angularVelocity - p.up.rb.angularVelocity; p.rb.AddTorque(Vector3.ClampMagnitude(ax * (Mathf.Min(a, 90f) * Mathf.Deg2Rad * 130f) - rel * 13f, 170f) * force, ForceMode.Acceleration);
        }
        void Upright(Transform bone, Vector3 lean, float force)
        {
            Part p = Find(bone); if (p == null || p.rb == null || force <= 0f) return; Vector3 ax = Vector3.Cross(p.rb.rotation * Vector3.up, (Vector3.up + lean).normalized); p.rb.AddTorque((ax * 95f - Vector3.ProjectOnPlane(p.rb.angularVelocity, Vector3.up) * 12f) * force, ForceMode.Acceleration);
        }
        /// <summary>A hand that finds a wall, a post, a railing or a slow car holds on to it until the strength or the grip is gone.</summary>
        void Grip(Rigidbody hips, Rigidbody chest, Vector3 flat, float up, float t)
        {
            if (grip != null) { if (t > gripEnd || dead) { Destroy(grip); grip = null; gripTry = t + 0.5f; } return; }
            if (t < gripTry || grips >= 3 || up > 1.7f || up < 0.35f || alive < 0.9f || flat.sqrMagnitude > 49f) return; gripTry = t + 0.08f; Vector3 fwd = flat.sqrMagnitude > 0.2f ? flat.normalized : Vector3.ProjectOnPlane(chest.rotation * Vector3.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd); RaycastHit h; int mask = ~((1 << Layer) | (1 << Pedestrian.PedestrianLayer));
            for (int i = 0; i < 5; i++)
            {
                Vector3 d = i == 0 ? right : i == 1 ? -right : i == 2 ? (fwd + right).normalized : i == 3 ? (fwd - right).normalized : fwd; Vector3 o = chest.position + Vector3.up * (i % 2 == 0 ? 0.12f : 0f);
                if (!Physics.Raycast(o, d, out h, 0.92f, mask, QueryTriggerInteraction.Ignore) || h.normal.y > 0.6f || h.rigidbody != null && h.rigidbody.linearVelocity.sqrMagnitude > 80f) continue;
                bool r = Vector3.Dot(h.point - chest.position, chest.rotation * Vector3.right) > 0f; Part a = Find(r ? rig.elbowR : rig.elbowL); if (a == null || a.rb == null) continue; grip = a.t.gameObject.AddComponent<SpringJoint>(); grip.autoConfigureConnectedAnchor = false; grip.anchor = new Vector3(0f, a.col.center.y - a.col.size.y * 0.5f, 0f); grip.connectedBody = h.rigidbody; grip.connectedAnchor = h.rigidbody != null ? h.rigidbody.transform.InverseTransformPoint(h.point) : h.point;
                grip.spring = 1100f; grip.damper = 60f; grip.maxDistance = 0.04f; grip.breakForce = 1500f; grip.enableCollision = true; gripEnd = t + Random.Range(0.7f, 1.7f); grips++; return;
            }
        }
        void Muscles(float dt)
        {
            if (Time.time > checkAt) { checkAt = Time.time + 0.2f; if (!dead) dead = IsDead(); }
            alive = Mathf.MoveTowards(alive, dead ? 0f : 1f, dt * 1.6f); if (alive <= 0f) return;
            Rigidbody hips = parts[0].rb, chest = parts.Count > 1 ? parts[1].rb : hips; Vector3 v = hips.linearVelocity, flat = new Vector3(v.x, 0f, v.z); RaycastHit h; float up = 9f;
            if (Physics.Raycast(hips.position + Vector3.up * 0.2f, Vector3.down, out h, 4f, ~((1 << Layer) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) up = h.distance - 0.2f;
            float t = activeTime, w = t * 11f + seed, f = alive;
            Grip(hips, chest, flat, up, t); if (stagger > 0f && (catches || grip != null) && t < 3.2f && up > 0.55f) stagger = Mathf.Max(stagger, t + 0.25f);
            steady = t > 0.5f && stagger > 0f && up > 0.68f && up < 1.3f && flat.sqrMagnitude < 0.8f && Vector3.Dot(chest.rotation * Vector3.up, Vector3.up) > 0.84f ? steady + dt : 0f;
            // 1) staggering: the legs step after the body until the strength is gone
            if (stagger > 0f && t < stagger + 0.35f)
            {
                float k = f * Mathf.Clamp01((stagger + 0.35f - t) * 3f); Vector3 local = Quaternion.Inverse(hips.rotation) * flat; float stride = Mathf.Clamp(flat.magnitude * 11f, 8f, 42f), s = Mathf.Sin(w), dir = local.z >= 0f ? 1f : -1f;
                if (up < 1.25f) { hips.AddForce(Vector3.up * Mathf.Clamp((0.9f - up) * 150f - v.y * 16f + (up < 0.95f ? 28f : 0f), 0f, 70f) * k, ForceMode.Acceleration); hips.AddForce(-flat * 1.1f * k, ForceMode.Acceleration); }
                Upright(rig.hips, flat * 0.02f, k); Upright(rig.torso, flat * -0.05f, k * 0.9f);
                Drive(rig.legL, -dir * s * stride - 8f, 0f, 0f, k); Drive(rig.legR, dir * s * stride - 8f, 0f, 0f, k); Drive(rig.kneeL, Mathf.Max(6f, 46f * Mathf.Max(0f, Mathf.Cos(w) * dir)), 0f, 0f, k); Drive(rig.kneeR, Mathf.Max(6f, 46f * Mathf.Max(0f, -Mathf.Cos(w) * dir)), 0f, 0f, k);
                // arms out for balance
                Drive(rig.armL, -25f - 30f * s, 0f, -58f - 16f * Mathf.Sin(w * 0.7f), k * 0.8f); Drive(rig.armR, -25f + 30f * s, 0f, 58f + 16f * Mathf.Sin(w * 0.7f + 1f), k * 0.8f); Drive(rig.elbowL, -38f, 0f, 0f, k * 0.6f); Drive(rig.elbowR, -38f, 0f, 0f, k * 0.6f); return;
            }
            bool down = up < 0.42f; grounded = down ? grounded + dt : 0f; Quaternion inv = Quaternion.Inverse(chest.rotation); Vector3 g = inv * Vector3.down;
            if (!down && up > 1.5f)
            {
                // 2) high in the air: rowing with the arms, kicking
                Drive(rig.armL, -70f + 65f * Mathf.Sin(w), 0f, -45f, f * 0.75f); Drive(rig.armR, -70f + 65f * Mathf.Sin(w + 2.4f), 0f, 45f, f * 0.75f); Drive(rig.elbowL, -35f, 0f, 0f, f * 0.5f); Drive(rig.elbowR, -35f, 0f, 0f, f * 0.5f);
                Drive(rig.legL, -28f + 34f * Mathf.Sin(w * 0.8f), 0f, 0f, f * 0.6f); Drive(rig.legR, -28f - 34f * Mathf.Sin(w * 0.8f), 0f, 0f, f * 0.6f); Drive(rig.kneeL, 48f, 0f, 0f, f * 0.5f); Drive(rig.kneeR, 48f, 0f, 0f, f * 0.5f); Drive(rig.head, 12f, 0f, 0f, f * 0.6f);
            }
            else if (!down || v.magnitude > 2.2f)
            {
                // 3) the ground comes: hands between the face and the road when falling forwards, elbows back when falling backwards, chin on the chest; rolling on it: curled up
                bool face = g.z > 0.1f; float roll = down ? 1f : 0f, reach = face ? Mathf.Lerp(-88f, -112f, roll) : Mathf.Lerp(34f, -70f, roll), elbow = Mathf.Lerp(face ? -22f : -18f, -96f, roll);
                Drive(rig.armL, reach, 0f, Mathf.Lerp(-16f, 14f, roll) - g.x * 25f, f); Drive(rig.armR, reach, 0f, Mathf.Lerp(16f, -14f, roll) - g.x * 25f, f); Drive(rig.elbowL, elbow, 0f, 0f, f * 0.9f); Drive(rig.elbowR, elbow, 0f, 0f, f * 0.9f);
                Drive(rig.head, face ? -26f : 34f, 0f, 0f, f); Drive(rig.torso, 14f + 14f * roll, 0f, 0f, f * 0.6f); float leg = -18f - 44f * roll; Drive(rig.legL, leg - 9f * side, 0f, 0f, f * 0.6f); Drive(rig.legR, leg + 9f * side, 0f, 0f, f * 0.6f); Drive(rig.kneeL, 30f + 45f * roll, 0f, 0f, f * 0.6f); Drive(rig.kneeR, 30f + 45f * roll, 0f, 0f, f * 0.6f);
            }
            else
            {
                // 4) lying there: holds what hurts, breathes, moves the legs a little
                float k = f * 0.34f, b = Mathf.Sin(t * 2.6f + seed); Drive(rig.torso, 10f + 5f * b, 0f, 0f, k * 0.7f); Drive(rig.head, 12f + 7f * b, 14f * Mathf.Sin(t * 1.3f + seed), 0f, k);
                Transform arm = side < 0f ? rig.armL : rig.armR, fore = side < 0f ? rig.elbowL : rig.elbowR, leg = side < 0f ? rig.legL : rig.legR, shin = side < 0f ? rig.kneeL : rig.kneeR;
                if (hurtSide == 0) { Drive(arm, -42f, 0f, 22f * -side, k); Drive(fore, -98f, 0f, 0f, k); } else if (hurtSide == 1) { Drive(arm, -118f, 0f, 10f * -side, k); Drive(fore, -112f, 0f, 0f, k); } else { Drive(arm, -34f, 0f, 0f, k); Drive(fore, -14f, 0f, 0f, k); }
                Drive(leg, -48f - 14f * b, 0f, 0f, k); Drive(shin, 74f + 12f * b, 0f, 0f, k);
            }
        }

        /// <summary>QA: angles of the joints in degrees (negative = limb forwards).</summary>
        public string Pose { get { string s = ""; foreach (Part p in parts) if (p.up != null && p.rb != null) { float x = (Quaternion.Inverse(p.up.rb.rotation) * p.rb.rotation).eulerAngles.x; s += p.t.name + "=" + Mathf.DeltaAngle(0f, x).ToString("0") + " "; } return s; } }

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
                    p.up = pp; p.joint = bone.gameObject.AddComponent<CharacterJoint>();
                    p.joint.connectedBody = pp.rb;
                    p.joint.enableProjection = true;
                    bool knee = bone == rig.kneeL || bone == rig.kneeR; p.joint.axis = hinge ? knee ? Vector3.left : Vector3.right : Vector3.up;   // knees bend the other way than elbows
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
            Muscles(Time.fixedDeltaTime);
            float v = parts[0].rb.linearVelocity.magnitude + (parts.Count > 1 && parts[1].rb != null ? parts[1].rb.linearVelocity.magnitude : 0f);
            if (v < (grounded > 1.2f ? 1.3f : 0.6f)) stillTime += Time.fixedDeltaTime; else stillTime = 0f;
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
            bool stood = Standing; active = false; steady = 0f; if (grip != null) { Destroy(grip); grip = null; }
            Vector3 hips = rig.hips.position;
            Vector3 headPos = rig.head != null ? rig.head.position : hips + root.forward;
            Vector3 face = headPos - hips; face.y = 0f; if (stood && rig.torso != null) { face = -rig.torso.forward; face.y = 0f; }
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
            if (ca != null && !stood) ca.Play(faceDown ? "getup_front" : "getup_back");
            return stand;
        }
    }
}
