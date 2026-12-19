using UnityEngine;

namespace ViceCity
{
    /// <summary>A client-side copy of a person the host runs. Moves smoothly between snapshots; hits go to the host.</summary>
    public class PedProxy : MonoBehaviour, IDamageable
    {
        public ushort id;
        CharacterRig rig;
        Vector3 target, vel, lastPos;
        float targetYaw, speed, lastAt = -1f, seenAt, hitAt = -10f, carHitAt = -10f;
        byte flags;
        bool down;

        public bool IsDead { get { return (flags & 1) != 0; } }

        public static PedProxy Create(ushort id, int seed, Vector3 pos)
        {
            GameObject go = new GameObject("NetPed_" + id);
            go.transform.position = pos;
            PedProxy p = go.AddComponent<PedProxy>();
            p.id = id;
            p.rig = CharacterBuilder.Build(go.transform, CharacterBuilder.RandomStyle(new System.Random(seed)), true, "NetPed");
            p.rig.transform.localPosition = Vector3.zero;
            go.layer = Pedestrian.PedestrianLayer;
            p.rig.SetLayerRecursive(Pedestrian.PedestrianLayer);
            Rigidbody kin = go.AddComponent<Rigidbody>(); kin.isKinematic = true; kin.useGravity = false;
            p.target = p.lastPos = pos;
            return p;
        }

        public void Push(Vector3 pos, float yaw, float sp, byte f)
        {
            float now = Time.time;
            if (lastAt > 0f && now - lastAt > 0.01f) vel = Vector3.ClampMagnitude((pos - target) / (now - lastAt), 12f);
            byte was = flags;
            target = pos; targetYaw = yaw; speed = sp; flags = f; lastAt = now; seenAt = now;
            if ((was & 1) == 0 && (f & 1) != 0 && now - hitAt < 2.5f && GameManager.I != null)
                GameManager.I.ReportCrime(2, "Sivil birini öldürdün!");   // this player's own kill: their own wanted level
            if ((f & 3) != 0) vel = Vector3.zero;
        }

        void Update()
        {
            if (Time.time - seenAt > 1.2f) { Remove(); return; }
            float dt = Time.deltaTime;
            Vector3 predicted = target + vel * Mathf.Min(Time.time - lastAt, 0.25f);
            if ((transform.position - predicted).sqrMagnitude > 25f) transform.position = predicted;
            else transform.position = Vector3.Lerp(transform.position, predicted, 1f - Mathf.Exp(-dt * 12f));
            bool lying = (flags & 3) != 0;
            Quaternion want = Quaternion.Euler(lying ? -88f : 0f, targetYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-dt * (lying ? 6f : 10f)));
            if (lying != down)
            {
                down = lying;
                Rigidbody kb = GetComponent<Rigidbody>();
                if (lying) transform.position += Vector3.up * 0.15f;
            }
            if (rig != null && rig.anim != null) rig.anim.SetMove(lying ? 0f : speed, true);

            // run over by this player's car: tell the host
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            if (!lying && pl != null && pl.CurrentVehicle != null && Time.time - carHitAt > 1.5f)
            {
                Vehicle v = pl.CurrentVehicle;
                Vector3 d = transform.position - v.transform.position; d.y = 0f;
                float sp = v.rb != null ? v.rb.linearVelocity.magnitude : 0f;
                if (d.sqrMagnitude < 2.6f * 2.6f && sp > 5f)
                {
                    carHitAt = hitAt = Time.time;
                    Vector3 push = v.rb.linearVelocity;
                    if (NetSession.I != null) NetSession.I.SendPedHit(id, sp * 7f, push, true);
                    flags |= 2;   // fall right away here, the host's answer follows
                    if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, transform.position, 0.8f);
                }
            }
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (IsDead) return;
            hitAt = Time.time;
            if (headshot) amount *= 2f;
            if (NetSession.I != null) NetSession.I.SendPedHit(id, amount, -normal, false);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, point, 0.35f);
        }

        void Remove()
        {
            if (NetSession.I != null) NetSession.I.ForgetPedProxy(id);
            Destroy(gameObject);
        }
    }

    /// <summary>A client-side copy of a car the host drives. Kinematic until the local player gets in and claims it.</summary>
    public class CarProxy : MonoBehaviour
    {
        public ushort id;
        Vehicle v;
        Vector3 target;
        Quaternion targetRot;
        float fwd, lastAt, seenAt; bool manned;
        byte flags;
        public bool IsProxy { get; private set; }

        public static CarProxy Create(ushort id, string defId, Vector3 pos, Quaternion rot)
        {
            Vehicle v = VehicleFactory.Spawn(defId, pos, rot.eulerAngles.y, true, false);
            if (v == null) return null;
            v.transform.rotation = rot;
            CarProxy c = v.gameObject.AddComponent<CarProxy>();
            c.id = id; c.v = v; c.IsProxy = true;
            c.target = pos; c.targetRot = rot; c.seenAt = c.lastAt = Time.time;
            v.gameObject.name = "NetCar_" + id;
            if (v.rb != null) { v.rb.isKinematic = true; v.rb.interpolation = RigidbodyInterpolation.None; }
            return c;
        }

        public void Push(Vector3 pos, Quaternion rot, float forwardSpeed, byte f)
        {
            target = pos; targetRot = rot; fwd = forwardSpeed; flags = f;
            if (!manned && v != null && Mathf.Abs(fwd) > 2f && CarCrew.Fits(v)) { manned = true; if (v.crew == null) v.crew = CarCrew.Create(v, id); }
            lastAt = seenAt = Time.time;
        }

        void Update()
        {
            if (!IsProxy) return;
            if (Time.time - seenAt > 1.5f)
            {
                if (NetSession.I != null) NetSession.I.ForgetCarProxy(id);
                Destroy(gameObject);
                return;
            }
            float dt = Time.deltaTime;
            Vector3 predicted = target + targetRot * Vector3.forward * fwd * Mathf.Min(Time.time - lastAt, 0.3f);
            if ((transform.position - predicted).sqrMagnitude > 64f) transform.position = predicted;
            else transform.position = Vector3.Lerp(transform.position, predicted, 1f - Mathf.Exp(-dt * 10f));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-dt * 10f));
        }

        /// <summary>The local player sat in: this car is ours now.</summary>
        public void Claim()
        {
            if (!IsProxy) return;
            IsProxy = false;
            if (NetSession.I != null) NetSession.I.SendClaim(id);
            if (v != null && v.rb != null)
            {
                v.rb.isKinematic = false;
                v.rb.interpolation = RigidbodyInterpolation.Interpolate;
                v.rb.linearVelocity = transform.forward * fwd;
            }
            Destroy(this);
        }
    }
}
