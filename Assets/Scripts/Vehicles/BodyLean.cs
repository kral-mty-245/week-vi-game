using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Visual suspension. The physics body stays upright (rotation X/Z is frozen for arcade handling), so the car body
    /// is moved into a "Lean" child that rolls out of corners, dives under braking, squats under throttle and
    /// compresses on landings — a spring-damper on the car's own acceleration. Bikes lean into the corner instead.
    /// </summary>
    public class BodyLean : MonoBehaviour
    {
        Vehicle v;
        Transform lean;
        Vector3 lastVel, lastPos, accel;
        float roll, rollVel, pitch, pitchVel, sag, sagVel;
        bool bike, ready;

        public static void Attach(Vehicle v)
        {
            if (v == null || v.def == null || v.def.boat || v.def.id == "tank") return;
            Transform root = v.transform;
            float pivotY = v.def.cls == VehicleClass.Bike && !(v.body != null && v.def.id == "atv") ? 0.05f : 0.45f;
            GameObject go = new GameObject("Lean");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, pivotY, 0f);
            bool own = v.body != null, whole = own && v.def.cls == VehicleClass.Bike && v.def.id != "atv";   // our own two-wheelers lean with their wheels
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform c = root.GetChild(i);
                if (c == go.transform || c.name == "WheelPivot" && !whole) continue;
                if (c.GetComponent<Collider>() != null) continue;
                c.SetParent(go.transform, true);
            }
            BodyLean b = v.gameObject.AddComponent<BodyLean>();
            b.v = v; b.lean = go.transform;
            b.bike = v.def.cls == VehicleClass.Bike && !(own && v.def.id == "atv");
        }

        void LateUpdate()
        {
            if (v == null || lean == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            // velocity from the rigidbody, or from the motion itself for rail (kinematic) traffic
            Vector3 vel = v.rb != null && !v.rb.isKinematic ? v.rb.linearVelocity : (transform.position - lastPos) / dt;
            lastPos = transform.position;
            if (!ready) { lastVel = vel; ready = true; return; }
            Vector3 a = (vel - lastVel) / dt;
            lastVel = vel;
            a.y *= 1f - Mathf.Clamp01(Mathf.Abs(v.SlopePitch) * 0.25f);   // hills are not felt as bumps
            accel = Vector3.Lerp(accel, a, Mathf.Clamp01(dt * 7f));
            Vector3 la = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * accel;
            float speed = new Vector2(vel.x, vel.z).magnitude;
            bool dead = !v.IsAlive;

            float targetRoll, targetPitch;
            if (bike)
            {
                // into the corner: centripetal acceleration v^2/r, the lean that balances it is atan(a/g)
                targetRoll = dead ? 0f : Mathf.Clamp(-Mathf.Atan2(la.x, 9.81f) * Mathf.Rad2Deg * 0.9f, -32f, 32f);
                targetPitch = Mathf.Clamp(-la.z * 0.25f, -3f, 3f);
            }
            else
            {
                float soft = v.def.cls == VehicleClass.Truck ? 1.5f : v.def.cls == VehicleClass.Sport || v.def.cls == VehicleClass.Super ? 0.6f : 1f;
                targetRoll = Mathf.Clamp(la.x * 0.55f * soft, -6.5f, 6.5f);      // body rolls to the outside
                targetPitch = Mathf.Clamp(-la.z * 0.42f * soft, -4.5f, 5.5f);    // nose dives braking, squats accelerating
                if (speed < 0.4f) targetPitch *= 0.3f;
            }
            float targetSag = Mathf.Clamp(-la.y * 0.006f, -0.12f, 0.05f);        // landings and kerbs compress the springs

            const float k = 120f, c = 16f;   // spring stiffness / damping (slightly under-damped: one small rebound)
            rollVel += ((targetRoll - roll) * (bike ? 60f : k) - rollVel * c) * dt; roll += rollVel * dt;
            pitchVel += ((targetPitch - pitch) * k - pitchVel * c) * dt; pitch += pitchVel * dt;
            sagVel += ((targetSag - sag) * 180f - sagVel * 18f) * dt; sag += sagVel * dt;
            lean.localRotation = Quaternion.Euler(pitch, 0f, roll);
            Vector3 lp = lean.localPosition; lp.y = (bike ? 0.05f : 0.45f) + sag; lean.localPosition = lp;
        }
    }
}
