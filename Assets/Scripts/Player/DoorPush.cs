using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: doors you walk into. Walking into a shop or apartment door for a moment swings the real door panel open on
    /// its hinge and takes you inside, like pushing a door. [E] still works as before.
    /// </summary>
    public static class DoorPush
    {
        static float pushTime;
        static Vector3 lastPos;
        static float lastCheck;

        /// <summary>True once the player has been walking into the door (within 2.2 m) for ~0.35 s.</summary>
        public static bool Pushing(PlayerController p, Vector3 entrance, Vector3 buildingCenter = default(Vector3))
        {
            if (p == null || entrance == Vector3.zero || p.CurrentVehicle != null) return false;
            Vector3 pos = p.transform.position;
            float dt = Mathf.Max(Time.time - lastCheck, 0.0001f);
            bool fresh = Time.time - lastCheck < 0.2f;
            Vector3 vel = fresh ? (pos - lastPos) / dt : Vector3.zero;
            lastPos = pos; lastCheck = Time.time;
            Vector3 flat = new Vector3(entrance.x - pos.x, 0f, entrance.z - pos.z);
            if (flat.magnitude > 2.2f) { pushTime = 0f; return false; }
            // "into the building": towards its centre when known, otherwise towards the door point
            Vector3 inward = buildingCenter != Vector3.zero ? new Vector3(buildingCenter.x - entrance.x, 0f, buildingCenter.z - entrance.z) : flat;
            Vector3 v = new Vector3(vel.x, 0f, vel.z);
            bool walkingIn = v.magnitude > 0.6f && Vector3.Dot(v.normalized, inward.normalized) > 0.45f;
            // pressing against the closed door stops the body, so facing the door while holding forward also counts
            Vector3 fwd = p.transform.forward; fwd.y = 0f;
            bool moveHeld = Mathf.Abs(GInput.GetAxisRaw("Vertical")) > 0.3f || Mathf.Abs(GInput.GetAxisRaw("Horizontal")) > 0.3f;
            bool leaning = v.magnitude < 0.6f && moveHeld && Vector3.Dot(fwd.normalized, inward.normalized) > 0.6f;
            pushTime = walkingIn || leaning ? pushTime + dt : 0f;
            if (pushTime < 0.35f) return false;
            pushTime = 0f;
            return true;
        }

        /// <summary>Swings the door panel nearest to the entrance (visual; the fade into the interior follows).</summary>
        public static void Swing(Vector3 entrance)
        {
            StreetDoors.OpenNear(entrance);
            Collider[] cs = Physics.OverlapSphere(entrance + Vector3.up * 1.2f, 3.2f, ~0, QueryTriggerInteraction.Collide);
            Transform best = null; float bd = float.MaxValue;
            foreach (Collider c in cs)
            {
                if (c == null || !c.name.StartsWith("Door")) continue;
                float d = (c.transform.position - entrance).sqrMagnitude;
                if (d < bd) { bd = d; best = c.transform; }
            }
            if (best == null || GameManager.I == null) return;
            GameManager.I.StartCoroutine(SwingRoutine(best));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Door, entrance, 0.8f);
        }

        static IEnumerator SwingRoutine(Transform door)
        {
            Collider col = door.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            // hinge on the door's left edge
            Vector3 hinge = door.position - door.right * door.lossyScale.x * 0.5f;
            float angle = 0f;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float a = Mathf.SmoothStep(0f, 95f, t / 0.35f);
                door.RotateAround(hinge, Vector3.up, a - angle);
                angle = a;
                yield return null;
            }
            yield return new WaitForSeconds(2.5f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                float a = Mathf.SmoothStep(95f, 0f, t / 0.5f);
                door.RotateAround(hinge, Vector3.up, a - angle);
                angle = a;
                yield return null;
            }
            door.RotateAround(hinge, Vector3.up, -angle);
            if (col != null) col.enabled = true;
        }
    }
}
