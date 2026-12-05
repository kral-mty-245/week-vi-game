using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Street furniture (lamps, traffic lights, signs, bins…) that a car can knock over.
    /// A slow tap stops the car like before; a hard hit from a fast / heavy car topples it and the car keeps most of its speed.
    /// Repeated hits and bullets wear it down too. The city meshes are statically batched, so the original is hidden and a
    /// fresh physics copy (rebuilt by the same factory) falls instead; it all comes back later when nobody is looking.
    /// </summary>
    public class BreakableProp : MonoBehaviour, IDamageable
    {
        public enum Kind { Lamp, TrafficLight, Sign, Bin, Hydrant, Meter, Mailbox, Bench }

        Kind kind;
        float strength;      // impact score (m/s, scaled by car mass) needed to knock it over in one hit
        float health;        // wear from smaller hits and bullets
        float mass;
        Func<GameObject> rebuild;
        bool fallen;         // this is the physics copy lying in the street
        GameObject copy;
        float restoreAt;

        public bool IsDead { get { return fallen || copy != null; } }

        public static void Attach(GameObject root, Kind kind, Func<GameObject> rebuild)
        {
            if (root == null || rebuilding) return;
            BreakableProp bp = root.AddComponent<BreakableProp>();
            bp.kind = kind;
            bp.rebuild = rebuild;
            switch (kind)
            {
                case Kind.Lamp: bp.strength = 15f; bp.mass = 160f; break;          // ~55 km/h in a normal car
                case Kind.TrafficLight: bp.strength = 18f; bp.mass = 240f; break;  // ~65 km/h
                case Kind.Sign: bp.strength = 9f; bp.mass = 40f; break;
                case Kind.Bin: bp.strength = 5f; bp.mass = 25f; break;
                case Kind.Hydrant: bp.strength = 12f; bp.mass = 90f; break;
                case Kind.Meter: bp.strength = 7f; bp.mass = 30f; break;
                case Kind.Mailbox: bp.strength = 6f; bp.mass = 35f; break;
                default: bp.strength = 9f; bp.mass = 70f; break;
            }
            bp.health = bp.strength * 4f;
            all.Add(bp);
        }

        static bool rebuilding;
        static readonly System.Collections.Generic.List<BreakableProp> all = new System.Collections.Generic.List<BreakableProp>();

        /// <summary>Another player knocked over the prop standing here: knock ours over too.</summary>
        public static void RemoteTopple(Vector3 pos, Vector3 dir, float score)
        {
            BreakableProp best = null; float bd = 2.5f * 2.5f;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                BreakableProp bp = all[i];
                if (bp == null) { all.RemoveAt(i); continue; }
                if (bp.fallen || bp.copy != null) continue;
                float d = (bp.transform.position - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = bp; }
            }
            if (best != null) best.Topple(dir.sqrMagnitude > 0.01f ? dir.normalized : best.transform.forward, Mathf.Max(score, best.strength), pos);
        }

        /// <summary>Called by a vehicle that just hit this prop. Returns true when it fell (the car should keep going).</summary>
        public bool HitByVehicle(Vehicle v, Vector3 preVelocity)
        {
            if (fallen || copy != null || v == null || v.def == null) return false;
            float speed = Vector3.ProjectOnPlane(preVelocity, Vector3.up).magnitude;
            float score = speed * Mathf.Sqrt(Mathf.Max(400f, v.def.mass) / 1300f);
            if (score < 3f) return false;
            health -= score;
            if (score < strength && health > 0f)
            {
                // it held: a bit of a wobble, the car stops as before
                if (CameraRig.Instance != null && v.driver != null) CameraRig.Instance.Shake(Mathf.Clamp01(score / strength) * 0.35f);
                return false;
            }
            Vector3 dir = preVelocity.sqrMagnitude > 0.1f ? preVelocity.normalized : v.transform.forward;
            Topple(dir, Mathf.Max(score, strength), v.transform.position);
            if (CameraRig.Instance != null && v.driver != null) CameraRig.Instance.Shake(0.45f);
            return true;
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (fallen || copy != null) return;
            health -= amount * 0.1f;   // a pistol needs ~20+ shots on a lamp post
            if (health <= 0f)
            {
                Vector3 dir = -normal; dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                Topple(dir.normalized, strength * 0.5f, point);
            }
        }

        void Topple(Vector3 dir, float score, Vector3 hitPoint)
        {
            if (rebuild == null) return;
            GameObject c;
            rebuilding = true;
            try { c = rebuild(); }
            catch (Exception e) { Debug.LogWarning("[Breakable] rebuild failed: " + e.Message); c = null; }
            rebuilding = false;
            if (c == null) return;
            gameObject.SetActive(false);
            copy = c;
            NetSession.World(NetSession.WorldEv.Prop, transform.position, dir, score, null);
            restoreAt = Time.time + 60f;

            // one simple collider around the whole prop, then let physics knock it down
            Bounds lb = LocalBounds(c.transform);
            Collider[] cols = c.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
            BoxCollider box = c.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = new Vector3(Mathf.Max(0.15f, lb.size.x), Mathf.Max(0.15f, lb.size.y), Mathf.Max(0.15f, lb.size.z));
            Rigidbody rb = c.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(lb.center.x, lb.size.y * 0.35f, lb.center.z);
            float push = Mathf.Clamp(score * 0.45f, 2f, 16f);
            rb.linearVelocity = dir * push + Vector3.up * Mathf.Min(3f, push * 0.15f);
            // tip over the base: spin around the axis perpendicular to the hit direction
            Vector3 axis = Vector3.Cross(Vector3.up, dir).normalized;
            rb.angularVelocity = axis * Mathf.Clamp(score * 0.25f, 1.5f, 6f);
            c.AddComponent<BreakableProp>().fallen = true;

            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, hitPoint, 0.9f, kind == Kind.Bin || kind == Kind.Sign ? 1.2f : 0.6f);
            VFX.Impact(hitPoint + Vector3.up * 0.6f, -dir, new Color(1f, 0.85f, 0.5f));
        }


        // the hidden original is inactive, so a small static ticker brings props back
        static readonly System.Collections.Generic.List<BreakableProp> down = new System.Collections.Generic.List<BreakableProp>();
        static float nextCheck;

        void OnDisable()
        {
            if (!fallen && copy != null && !down.Contains(this)) down.Add(this);
        }

        public static void Tick()
        {
            if (Time.time < nextCheck || down.Count == 0) return;
            nextCheck = Time.time + 2f;
            Vector3 p = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : Vector3.zero;
            for (int i = down.Count - 1; i >= 0; i--)
            {
                BreakableProp bp = down[i];
                if (bp == null) { down.RemoveAt(i); continue; }
                if (Time.time < bp.restoreAt) continue;
                Vector3 at = bp.copy != null ? bp.copy.transform.position : bp.transform.position;
                if ((at - p).sqrMagnitude < 90f * 90f || (bp.transform.position - p).sqrMagnitude < 90f * 90f) continue;
                if (bp.copy != null) Destroy(bp.copy);
                bp.copy = null;
                bp.health = bp.strength * 4f;
                bp.gameObject.SetActive(true);
                down.RemoveAt(i);
            }
        }

        static Bounds LocalBounds(Transform root)
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>();
            Matrix4x4 toLocal = root.worldToLocalMatrix;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i].sharedMesh == null) continue;
                Bounds mb = mfs[i].sharedMesh.bounds;
                Matrix4x4 m = toLocal * mfs[i].transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    Vector3 lp = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp);
                }
            }
            if (!any) b = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(0.3f, 2f, 0.3f));
            return b;
        }
    }
}
