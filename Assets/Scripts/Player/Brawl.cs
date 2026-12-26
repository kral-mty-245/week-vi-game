using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: fists: holding the right mouse button near an attacker blocks; hitting right after a blocked punch is a counter, otherwise the foe is grabbed and thrown.</summary>
    public static class Brawl
    {
        public static bool Blocking; static float counter, look; static Pedestrian foe;
        static Pedestrian Near(PlayerController p, float r, bool any)
        {
            Pedestrian b = null; float best = r * r; foreach (Collider c in Physics.OverlapSphere(p.transform.position + Vector3.up, r, 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore)) { Pedestrian q = c.GetComponentInParent<Pedestrian>(); if (q == null || q.IsDead || !any && !q.Brawling) continue; float d = (q.transform.position - p.transform.position).sqrMagnitude; if (d < best) { best = d; b = q; } } return b;
        }
        /// <summary>True while the player blocks (then no middle finger).</summary>
        public static bool Guard(PlayerController p, bool held)
        {
            if (!held || p.CurrentVehicle != null) { Blocking = false; return false; } if (Time.time > look) { look = Time.time + 0.2f; foe = Near(p, 6f, false); } Blocking = foe != null && !foe.IsDead;
            if (Blocking && p.Avatar != null && p.Avatar.Cube != null && !p.Avatar.Cube.Busy) p.Avatar.Cube.Play("block"); return Blocking;
        }
        public static bool Blocks(Pedestrian from, float dmg)
        {
            PlayerController p = GameManager.I.Player; if (!Blocking || Vector3.Dot(p.transform.forward, (from.transform.position - p.transform.position).normalized) < 0.2f) return false;
            counter = Time.time + 0.75f; foe = from; GameManager.I.DamagePlayer(dmg * 0.15f, "blok"); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, p.transform.position + Vector3.up, 0.4f, 0.7f); if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("KARŞILA: şimdi vur!"); Skills.Add(3, 0.4f); return true;
        }
        public static bool Attack(PlayerController p, float damage)
        {
            if (!Blocking) return false; Pedestrian t = Near(p, 2.1f, false); if (t == null) return false; bool c = Time.time < counter; counter = 0f; Vector3 d = t.transform.position - p.transform.position; d.y = 0f; d.Normalize();
            if (p.Avatar != null && p.Avatar.Cube != null) p.Avatar.Cube.Play(c ? "uppercut" : "throw", 1.2f); t.TakeDamage(damage * (c ? 2.5f : 1.3f) * Skills.Punch, t.transform.position + Vector3.up * 1.4f, -d, false, p.gameObject);
            if (!t.IsDead) t.Knockdown(d * (c ? 4f : 7f) + Vector3.up * (c ? 2f : 3.2f), p.transform.right * 4f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, t.transform.position + Vector3.up, 0.9f, 0.8f); Skills.Add(3, 1f); return true;
        }
    }
}
