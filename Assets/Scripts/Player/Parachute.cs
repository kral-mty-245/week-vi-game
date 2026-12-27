using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: free fall and parachute. Ticked by PlayerController in place of walking while the player is falling from high up.</summary>
    public static class Parachute
    {
        public static bool Owned { get { return SlotPrefs.GetInt("parasut") > 0; } }
        /// <summary>Jumped out of an aircraft: there is always one on board.</summary>
        public static bool Lent; public static bool Falling, Open, QaOpen;
        static GameObject canopy; static float yaw, sink; static Mesh mesh;

        static float Ground(PlayerController p)
        {
            float best = 999f; foreach (RaycastHit h in Physics.RaycastAll(p.transform.position + Vector3.up * 0.5f, Vector3.down, 400f, ~(1 << 2), QueryTriggerInteraction.Ignore)) if (!h.collider.transform.IsChildOf(p.transform)) best = Mathf.Min(best, h.distance - 0.5f);
            return best > 900f ? Mathf.Max(0f, p.transform.position.y - Swimmers.SeaTop) : best;
        }

        /// <summary>True while it moves the player itself.</summary>
        public static bool Tick(PlayerController p, CharacterController cc, Vector3 move, Vector3 input, ref float vy)
        {
            if (!Falling && !Open) { if (cc.isGrounded || vy > -13f || Ground(p) < 18f) return false; Falling = true; yaw = p.transform.eulerAngles.y; }
            float dt = Time.deltaTime, high = Ground(p); bool sea = p.transform.position.y < Swimmers.SeaTop + 0.3f && Swimmers.OverWater(p.transform.position);
            if (cc.isGrounded || sea) { Land(p, vy, sea); if (sea) vy = -2f; return false; }
            bool have = Owned || Lent; Transform body = p.Avatar != null ? p.Avatar.transform : null;
            if (Falling)
            {
                vy = Mathf.MoveTowards(vy, -38f, dt * 22f); if (move.sqrMagnitude > 0.05f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg, dt * 3f);
                cc.Move((move * 11f + Vector3.up * vy) * dt); p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (body != null) { body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(68f, 0f, 0f), dt * 3f); p.Avatar.anim.SetMove(0f, false); }
                if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt(have ? "[SPACE]  Paraşütü aç   ·   " + Mathf.RoundToInt(high) + " m" : "Paraşütün yok!   ·   " + Mathf.RoundToInt(high) + " m");
                if (have && (QaOpen || GInput.GetKeyDown(KeyCode.Space))) { QaOpen = false; Falling = false; Open = true; sink = vy; Show(p); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Land, 0.8f, 0.7f); }
                return true;
            }
            yaw += input.x * 75f * dt; float go = input.z > 0.2f ? 14f : input.z < -0.2f ? 4f : 9f; sink = Mathf.MoveTowards(sink, input.z > 0.2f ? -8f : input.z < -0.2f ? -2.8f : -4.6f, dt * 30f); vy = sink;
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f); cc.Move((p.transform.forward * go + Vector3.up * vy) * dt);
            if (body != null) { body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(0f, 0f, -input.x * 16f), dt * 4f); p.Avatar.anim.SetMove(0f, false); }
            if (canopy != null) canopy.transform.localRotation = Quaternion.Slerp(canopy.transform.localRotation, Quaternion.Euler(input.z * 8f, 0f, -input.x * 22f), dt * 3f);
            if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("Paraşüt   ·   " + Mathf.RoundToInt(high) + " m   ·   İLERİ hızlan, GERİ yavaşla"); return true;
        }

        static void Land(PlayerController p, float vy, bool sea)
        {
            bool open = Open; Reset(p); if (open || sea) { if (Lent) Lent = false; return; } Lent = false;
            if (vy < -16f) GameManager.I.DamagePlayer(Mathf.Max((-vy - 24f) * 9f, PlayerController.FallHurt(vy * vy / 44f)), "düşme");
        }
        public static void Reset(PlayerController p)
        {
            Falling = Open = false; if (canopy != null) Object.Destroy(canopy); canopy = null; if (p != null && p.Avatar != null && p.CurrentVehicle == null) p.Avatar.transform.localRotation = Quaternion.identity;
        }

        static void Show(PlayerController p)
        {
            if (mesh == null)
            {
                CarMesh m = new CarMesh(); Color a = new Color(0.95f, 0.2f, 0.5f), b = new Color(0.1f, 0.75f, 0.9f); const int N = 9;
                for (int i = 0; i < N; i++) { float t = (i + 0.5f) / N * 2f - 1f, r = t * 52f * Mathf.Deg2Rad; Vector3 at = new Vector3(Mathf.Sin(r) * 4.6f, Mathf.Cos(r) * 4.6f + 1.6f, 0f); m.Look(i % 2 == 0 ? a : b, 0f, 0f, 0.3f).Box(at, new Vector3(0.98f, 0.24f, 2.5f), Quaternion.Euler(0f, 0f, -r * Mathf.Rad2Deg)); m.Look(new Color(0.9f, 0.9f, 0.9f), 0f, 0f, 0.2f); foreach (float z in new[] { -0.9f, 0.9f }) m.Tube(new Vector3(Mathf.Sign(t) * 0.24f, 1.5f, 0f), at + Vector3.forward * z, 0.008f, 3); }
                mesh = m.Make("Parasut");
            }
            canopy = new GameObject("Parasut"); canopy.transform.SetParent(p.transform, false); canopy.AddComponent<MeshFilter>().sharedMesh = mesh; canopy.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white);
        }
    }
}
