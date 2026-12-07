using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Wanted and hiding in a shop or home: helicopters stay outside, but officers come in through the front door
    /// (the spot where the player entered), walk to the player and shoot when they have a clear line.
    /// </summary>
    public class IndoorPolice : MonoBehaviour
    {
        static IndoorPolice I;
        readonly List<IndoorCop> cops = new List<IndoorCop>();
        bool wasInside;
        float insideSince, nextWave = -1f;
        Vector3 door;
        bool doorKnown;
        int waves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("IndoorPolice");
            DontDestroyOnLoad(go);
            I = go.AddComponent<IndoorPolice>();
        }

        void Update()
        {
            GameManager g = GameManager.I;
            bool inside = g != null && g.Player != null && WeatherSystem.PlayerIndoors && g.Phase != GamePhase.Menu;
            if (inside != wasInside)
            {
                wasInside = inside;
                insideSince = Time.time;
                doorKnown = false;
                waves = 0;
                nextWave = -1f;
                if (!inside) Clear();
            }
            if (!inside) return;
            // the player is teleported into the room right after the flag flips: read the door spot a moment later
            if (!doorKnown && Time.time - insideSince > 0.4f) { door = g.Player.transform.position; doorKnown = true; }
            cops.RemoveAll(c => c == null);

            if (g.Wanted <= 0) { if (cops.Count > 0) Clear(); nextWave = -1f; return; }
            if (!doorKnown || !g.PoliceDispatched) return;
            if (nextWave < 0f) nextWave = Time.time + Mathf.Lerp(12f, 5f, (g.Wanted - 1) / 4f);
            int alive = 0;
            foreach (IndoorCop c in cops) if (!c.IsDead) alive++;
            int max = Mathf.Clamp(1 + g.Wanted / 2, 1, 4);
            if (Time.time > nextWave && alive < max && waves < 6)
            {
                waves++;
                nextWave = Time.time + Mathf.Lerp(16f, 8f, (g.Wanted - 1) / 4f);
                int n = Mathf.Min(max - alive, waves == 1 ? 2 : 1);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = door + new Vector3((i - 0.5f) * 1.1f, 0.05f, 0f);
                    cops.Add(IndoorCop.Create(p));
                }
                g.Notify(waves == 1 ? "Polis içeri girdi!" : "Polis takviyesi geldi!", UITheme.Bad);
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, door, 0.01f);
            }
        }

        void Clear()
        {
            foreach (IndoorCop c in cops) if (c != null) Destroy(c.gameObject);
            cops.Clear();
        }
    }

    public class IndoorCop : MonoBehaviour, IDamageable
    {
        CharacterRig rig;
        CharacterController cc;
        float hp = 100f, nextShot, vy, retarget;
        bool down;
        Vector3 sidestep;
        public bool IsDead { get { return down; } }

        public static IndoorCop Create(Vector3 pos)
        {
            GameObject go = new GameObject("IndoorCop");
            go.transform.position = pos;
            IndoorCop c = go.AddComponent<IndoorCop>();
            CharacterStyle st = CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 99999)), false, true);
            c.rig = CharacterBuilder.Build(go.transform, st, false, "Cop");
            c.cc = go.AddComponent<CharacterController>();
            c.cc.height = 1.85f; c.cc.radius = 0.3f; c.cc.center = new Vector3(0f, 0.93f, 0f);
            WeaponDef pistol = GameData.Weapon("pistol");
            if (pistol != null && c.rig != null && c.rig.handR != null) WeaponModelFactory.BuildGun(pistol, c.rig.handR);
            c.nextShot = Time.time + 1.6f;   // a beat to shout before the first shot
            return c;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (down || rig == null || g == null || g.Player == null) return;
            Vector3 p = g.Player.transform.position;
            Vector3 to = p - transform.position; to.y = 0f;
            float dist = to.magnitude;
            bool sees = SeesPlayer(p);
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 7f);

            // close in until there is a clear line within ~9 m, then hold and strafe a little
            Vector3 move = Vector3.zero;
            if (!sees || dist > 9f) move = to.normalized * 3.4f;
            else
            {
                if (Time.time > retarget) { retarget = Time.time + Random.Range(1.2f, 2.4f); sidestep = transform.right * (Random.value < 0.5f ? -1.2f : 1.2f); }
                move = sidestep;
            }
            vy = cc.isGrounded ? -1f : vy - 20f * Time.deltaTime;
            if (cc.enabled) cc.Move((move + Vector3.up * vy) * Time.deltaTime);
            rig.anim.SetAiming(sees);
            rig.anim.SetMove(move.magnitude, true, false, sees);

            if (sees && dist < 22f && Time.time > nextShot && g.Phase == GamePhase.Playing)
            {
                nextShot = Time.time + Random.Range(0.9f, 1.5f);
                Vector3 from = transform.position + Vector3.up * 1.5f;
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, from, 0.8f);
                Vector3 aim = p + Vector3.up * 1.2f;
                bool hit = Random.value < Mathf.Lerp(0.45f, 0.15f, dist / 22f);
                if (!hit) aim += Random.insideUnitSphere * 1.4f;
                VFX.Tracer(from, aim, new Color(1f, 0.8f, 0.4f));
                if (hit) g.DamagePlayer(7f, "polis");
            }
        }

        bool SeesPlayer(Vector3 p)
        {
            Vector3 from = transform.position + Vector3.up * 1.5f;
            Vector3 aim = p + Vector3.up * 1.2f - from;
            RaycastHit hit;
            if (!Physics.Raycast(from, aim.normalized, out hit, aim.magnitude, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.GetComponentInParent<PlayerController>() != null || hit.collider.transform.IsChildOf(transform);
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (down) return;
            hp -= headshot ? amount * 3f : amount;
            if (hp > 0f) return;
            down = true;
            if (cc != null) cc.enabled = false;
            Vector3 dir = transform.position - (GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : transform.position - transform.forward);
            dir.y = 0f;
            Ragdoll rd = Ragdoll.Of(rig);
            if (rd != null) rd.Activate(dir.normalized * 3f + Vector3.up, Random.insideUnitSphere * 3f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, transform.position, 0.8f);
            if (GameManager.I != null) GameManager.I.ReportCrime(Mathf.Min(5, GameManager.I.Wanted + 1), "Polis öldürüldü");
            Destroy(gameObject, 20f);
        }
    }
}
