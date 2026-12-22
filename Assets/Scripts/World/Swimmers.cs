using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Water rules shared by the player and NPCs, plus a handful of NPCs swimming off Vice Beach.
    /// Swimmer paths are a function of the shared clock, so every device places them the same.
    /// </summary>
    public class Swimmers : MonoBehaviour
    {
        public static float SeaTop { get { return NomiCity.On ? NomiCity.Sea : -0.08f; } }
        /// <summary>Feet height of a floating person: head and shoulders above the surface.</summary>
        public static float FloatFeet { get { return SeaTop - 0.87f; } }

        /// <summary>True when there is no land under this point (open sea).</summary>
        public static bool OverWater(Vector3 p)
        {
            if (InteriorManager.I != null && InteriorManager.I.Inside) return false;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(p.x, p.y + 1.5f, p.z), Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y < SeaTop - 0.6f;
            return true;
        }

        class Swimmer
        {
            public Transform t;
            public CharacterRig rig;
            public float x, z0, len, speed, phase;
        }

        Swimmer[] swimmers;

        public void Build(int count)
        {
            System.Random rng = new System.Random(4242);
            swimmers = new Swimmer[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("Swimmer");
                go.transform.SetParent(transform);
                Swimmer s = new Swimmer();
                s.t = go.transform;
                CharacterStyle st = CharacterBuilder.RandomStyle(rng);
                st.hatOn = false; st.jacket = false;
                s.rig = CharacterBuilder.Build(go.transform, st, false, "Swimmer");
                // shore: x 700 along the big beach (z < 140), x ~566 further north
                float z = -520f + (float)rng.NextDouble() * 1060f;
                if (z > 100f && z < 180f) z += 90f;
                s.x = (z < 140f ? 712f : 580f) + (float)rng.NextDouble() * 40f;
                s.z0 = z;
                s.len = 20f + (float)rng.NextDouble() * 40f;
                s.speed = 1.1f + (float)rng.NextDouble() * 0.8f;
                s.phase = (float)rng.NextDouble() * 100f;
                swimmers[i] = s;
            }
        }

        void Update()
        {
            if (swimmers == null) return;
            Vector3 pp = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : Vector3.zero;
            float t = (float)OnlineClock();
            for (int i = 0; i < swimmers.Length; i++)
            {
                Swimmer s = swimmers[i];
                bool near = (new Vector2(s.x, s.z0) - new Vector2(pp.x, pp.z)).sqrMagnitude < 320f * 320f;
                if (s.t.gameObject.activeSelf != near) s.t.gameObject.SetActive(near);
                if (!near) continue;
                // back and forth along the shore (ping-pong), turning at each end
                float d = (t + s.phase) * s.speed;
                float period = s.len * 2f;
                float m = Mathf.Repeat(d, period);
                float along = m < s.len ? m : period - m;
                float dir = m < s.len ? 1f : -1f;
                Vector3 pos = new Vector3(s.x + Mathf.Sin(d * 0.07f) * 2f, FloatFeet + Mathf.Sin(t * 1.7f + i) * 0.05f, s.z0 + along);
                s.t.position = pos;
                s.t.rotation = Quaternion.Euler(0f, dir > 0f ? 0f : 180f, 0f);
                if (s.rig != null && s.rig.anim != null) { s.rig.anim.Swimming = true; s.rig.anim.SetMove(s.speed, true); }
            }
        }

        /// <summary>A clock every device agrees on while online (falls back to local time offline).</summary>
        static double OnlineClock()
        {
            return System.DateTime.UtcNow.Subtract(new System.DateTime(2026, 1, 1)).TotalSeconds % 100000.0;
        }
    }
}
