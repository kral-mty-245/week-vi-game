using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>How many police units each wanted level brings.</summary>
    public static class PoliceLevels
    {
        // index = stars. Officers = total people on the ground (squad-car crews count towards it).
        public static readonly int[] Officers = { 0, 1, 3, 5, 10, 25 };
        public static readonly int[] Cars     = { 0, 0, 1, 2, 3, 5 };    // each carries two officers
        public static readonly int[] Helis    = { 0, 0, 0, 0, 2, 5 };
        public static readonly int[] Tanks    = { 0, 0, 0, 0, 0, 1 };

        public static int Clamp(int stars) { return Mathf.Clamp(stars, 0, 5); }
    }

    /// <summary>
    /// Police air support: 2 helicopters at 4 stars, 5 at 5 stars. They shadow the player from above, paint them with a
    /// searchlight and now and then fire a burst. Pure model + steering, no extra physics.
    /// </summary>
    public class AirSupport : MonoBehaviour
    {
        public static AirSupport I;

        public float HoverHeight = 34f;
        public float FollowRadius = 16f;
        public bool Active { get { return helis.Count > 0; } }
        public int Count { get { return helis.Count; } }

        /// <summary>World positions of the police helicopters (for the map).</summary>
        public void GetPositions(List<Vector3> into)
        {
            for (int i = 0; i < helis.Count; i++) if (helis[i] != null && helis[i].go != null) into.Add(helis[i].go.transform.position);
        }

        class Heli
        {
            public GameObject go;
            public Transform rotor, tailRotor;
            public Light searchLight;
            public Renderer beacon;
            public float t, beaconTimer, shootTimer, angle, radius, height;
            public Vector3 velocity;
        }

        private readonly List<Heli> helis = new List<Heli>();
        private float spawnTimer;

        void Awake() { I = this; }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null)
            {
                if (helis.Count > 0) DespawnAll(true);
                return;
            }

            int want = g.Phase == GamePhase.Playing && g.PoliceDispatched ? PoliceLevels.Helis[PoliceLevels.Clamp(g.Wanted)] : 0;
            if (helis.Count < want)
            {
                spawnTimer += Time.deltaTime;
                if (spawnTimer > (helis.Count == 0 ? 2.5f : 1.6f)) { spawnTimer = 0f; Spawn(helis.Count, want); }
            }
            else
            {
                spawnTimer = 0f;
                if (helis.Count > want)
                {
                    spawnTimer += Time.deltaTime;
                    // lose one helicopter at a time when the heat drops
                    Despawn(helis.Count - 1, want == 0 && helis.Count == 1);
                }
            }

            for (int i = 0; i < helis.Count; i++) Fly(helis[i], i, Time.deltaTime);
        }

        void Spawn(int index, int total)
        {
            GameManager g = GameManager.I;
            Heli h = new Heli();
            h.go = new GameObject("PoliceHeli" + index);
            h.go.transform.SetParent(transform, false);
            h.angle = Mathf.PI * 2f * index / Mathf.Max(1, total);
            h.radius = FollowRadius + index * 9f;
            h.height = HoverHeight + (index % 2) * 7f;
            h.shootTimer = Random.Range(2f, 5f);
            Build(h);
            Vector3 p = g != null && g.Player != null ? g.Player.transform.position : Vector3.zero;
            h.go.transform.position = p + new Vector3(-80f + index * 40f, h.height + 12f, -80f);
            helis.Add(h);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.5f, 0.6f);
            if (g != null && index == 0) g.Notify("Hava desteği çağrıldı! Helikopterler tepede.", UITheme.Bad);
        }

        void Despawn(int index, bool announce)
        {
            if (index < 0 || index >= helis.Count) return;
            if (helis[index].go != null) Destroy(helis[index].go);
            helis.RemoveAt(index);
            if (announce && GameManager.I != null) GameManager.I.Notify("Helikopter geri çekildi.", UITheme.Good);
        }

        void DespawnAll(bool silent)
        {
            for (int i = helis.Count - 1; i >= 0; i--) Despawn(i, false);
        }

        void Fly(Heli h, int index, float dt)
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || h.go == null) return;
            h.t += dt;

            bool inside = WeatherSystem.PlayerIndoors && InteriorManager.I != null;
            // the player is in a shop/home: the helicopter circles the front door outside instead of the far-away room
            Vector3 target = inside ? InteriorManager.I.ReturnPosition : g.Player.transform.position;
            float angle = h.angle + h.t * (0.5f + index * 0.05f);
            Vector3 orbit = new Vector3(Mathf.Cos(angle) * h.radius, h.height + Mathf.Sin(h.t * 0.9f + index) * 2.2f, Mathf.Sin(angle) * h.radius);
            Vector3 desired = target + orbit;

            Transform tr = h.go.transform;
            tr.position = Vector3.SmoothDamp(tr.position, desired, ref h.velocity, 1.6f);
            Vector3 look = target - tr.position;
            look.y *= 0.25f;
            if (look.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(look.normalized, Vector3.up);
                tr.rotation = Quaternion.Slerp(tr.rotation, want, dt * 1.7f);
            }

            if (h.rotor != null) h.rotor.Rotate(0, 0, 1500f * dt, Space.Self);
            if (h.tailRotor != null) h.tailRotor.Rotate(0, 0, 2200f * dt, Space.Self);

            if (h.searchLight != null)
            {
                h.searchLight.transform.rotation = Quaternion.LookRotation((target + Vector3.up - h.searchLight.transform.position).normalized, Vector3.up);
                float pulse = 1f + Mathf.Sin(h.t * 6f) * 0.06f;
                h.searchLight.intensity = 7.5f * pulse;
            }

            h.beaconTimer += dt;
            if (h.beacon != null) h.beacon.enabled = (h.beaconTimer % 0.9f) < 0.35f;

            // door gunner: a short burst every few seconds, mostly misses
            h.shootTimer -= dt;
            if (h.shootTimer <= 0f)
            {
                h.shootTimer = Random.Range(2.4f, 4.6f);
                float dist = Vector3.Distance(tr.position, target);
                if (dist < 85f && !inside) Shoot(h, target, dist);   // no shooting through a roof
            }

            if (index == 0 && AudioManager.I != null)
            {
                float dist = Vector3.Distance(target, tr.position);
                AudioManager.I.SetSiren(true, Mathf.Clamp01(1f - dist / 90f));
            }
        }

        void Shoot(Heli h, Vector3 target, float dist)
        {
            Vector3 origin = h.go.transform.position + h.go.transform.forward * 1.8f + Vector3.down * 0.5f;
            bool hit = Random.value < Mathf.Lerp(0.22f, 0.07f, dist / 85f);
            Vector3 aim = target + Vector3.up * 1.1f;
            if (!hit) aim += Random.insideUnitSphere * 3.2f + new Vector3(0, -0.8f, 0);
            Vector3 dir = (aim - origin).normalized;
            VFX.Tracer(origin, origin + dir * Mathf.Min(120f, dist + 6f), new Color(1f, 0.55f, 0.25f));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, origin, 0.5f, 0.8f);
            if (hit && GameManager.I != null) GameManager.I.DamagePlayer(6f, "heli");
        }

        void Build(Heli h)
        {
            if (!MaterialLibrary.Ready) MaterialLibrary.Initialize();

            Material bodyMat = MaterialLibrary.CarPaint(new Color(0.09f, 0.11f, 0.15f));
            Material trimMat = MaterialLibrary.Metal;

            GameObject root = new GameObject("HeliBody");
            root.transform.SetParent(h.go.transform, false);

            MeshFactory.Box(root.transform, "Fuselage", new Vector3(0, 0, 0.2f), new Vector3(2.1f, 1.55f, 4.4f), bodyMat);
            MeshFactory.Box(root.transform, "Nose", new Vector3(0, -0.1f, 2.3f), new Vector3(1.6f, 1.1f, 0.9f), bodyMat);
            MeshFactory.Box(root.transform, "Cockpit", new Vector3(0, 0.25f, 2.0f), new Vector3(1.85f, 1.05f, 1.4f), MaterialLibrary.DarkGlass);
            MeshFactory.Box(root.transform, "Tail", new Vector3(0, 0.35f, -2.9f), new Vector3(0.42f, 0.42f, 3.6f), bodyMat);
            MeshFactory.Box(root.transform, "TailFin", new Vector3(0, 1.05f, -4.4f), new Vector3(0.16f, 1.6f, 1.05f), bodyMat);
            MeshFactory.Box(root.transform, "SkidL", new Vector3(-0.85f, -1.05f, 0.1f), new Vector3(0.16f, 0.16f, 3.4f), trimMat);
            MeshFactory.Box(root.transform, "SkidR", new Vector3(0.85f, -1.05f, 0.1f), new Vector3(0.16f, 0.16f, 3.4f), trimMat);
            MeshFactory.Box(root.transform, "StrutL", new Vector3(-0.6f, -0.72f, 0.1f), new Vector3(0.1f, 0.6f, 0.1f), trimMat);
            MeshFactory.Box(root.transform, "StrutR", new Vector3(0.6f, -0.72f, 0.1f), new Vector3(0.1f, 0.6f, 0.1f), trimMat);
            MeshFactory.Box(root.transform, "Engine", new Vector3(0, 0.95f, 0.1f), new Vector3(1.1f, 0.4f, 1.6f), trimMat);
            MeshFactory.Box(root.transform, "UnitStripe", new Vector3(0, -0.45f, 0.3f), new Vector3(2.15f, 0.16f, 3.2f), MaterialLibrary.Neon(new Color(0.2f, 0.45f, 1f)));

            // main rotor
            GameObject rotorGo = new GameObject("MainRotor");
            rotorGo.transform.SetParent(root.transform, false);
            rotorGo.transform.localPosition = new Vector3(0, 1.25f, 0.1f);
            h.rotor = rotorGo.transform;
            for (int i = 0; i < 4; i++)
            {
                GameObject blade = MeshFactory.Box(h.rotor, "Blade", Vector3.zero, new Vector3(0.22f, 0.05f, 5.2f), trimMat);
                blade.transform.localRotation = Quaternion.Euler(0, i * 90f, 0);
            }

            // tail rotor
            GameObject tailGo = new GameObject("TailRotor");
            tailGo.transform.SetParent(root.transform, false);
            tailGo.transform.localPosition = new Vector3(0.28f, 1.05f, -4.4f);
            h.tailRotor = tailGo.transform;
            for (int i = 0; i < 2; i++)
            {
                GameObject blade = MeshFactory.Box(h.tailRotor, "Blade", Vector3.zero, new Vector3(0.05f, 1.5f, 0.16f), trimMat);
                blade.transform.localRotation = Quaternion.Euler(0, 0, i * 90f);
            }

            // blinking beacon
            GameObject beaconGo = MeshFactory.Sphere(root.transform, "Beacon", new Vector3(0, -0.85f, 0.4f), new Vector3(0.3f, 0.3f, 0.3f), MaterialLibrary.LampRed);
            h.beacon = beaconGo.GetComponent<Renderer>();

            // searchlight (only the first helicopter carries a real light: spot lights are expensive)
            GameObject lightGo = new GameObject("SearchLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0, -1.1f, 1.6f);
            h.searchLight = lightGo.AddComponent<Light>();
            h.searchLight.type = LightType.Spot;
            h.searchLight.color = new Color(1f, 0.97f, 0.88f);
            h.searchLight.intensity = 7.5f;
            h.searchLight.range = 95f;
            h.searchLight.spotAngle = 26f;
            h.searchLight.shadows = LightShadows.None;
            h.searchLight.renderMode = LightRenderMode.ForcePixel;
            h.searchLight.enabled = helis.Count == 0;
        }
    }

    /// <summary>Armoured police tank: drives through the streets after the player and fires slow cannon shells.</summary>
    public class TankBrain : MonoBehaviour
    {
        private Vehicle v;
        private float timer = 3.5f;

        void Awake() { v = GetComponent<Vehicle>(); }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || v == null || !v.IsAlive || g.Phase != GamePhase.Playing || WeatherSystem.PlayerIndoors) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            Vector3 origin = transform.position + Vector3.up * 1.8f + transform.forward * 3.4f;
            Vector3 target = g.Player.transform.position + Vector3.up * 1f;
            float dist = Vector3.Distance(origin, target);
            if (dist > 75f) { timer = 0.5f; return; }
            RaycastHit hit;
            if (Physics.Linecast(origin, target, out hit, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PlayerController>() == null)
            {
                timer = 0.7f;   // no clear shot
                return;
            }
            timer = Random.Range(4.2f, 5.6f);
            Fire(origin, target, dist);
        }

        void Fire(Vector3 origin, Vector3 target, float dist)
        {
            bool direct = Random.value < Mathf.Lerp(0.5f, 0.18f, dist / 75f);
            Vector3 impact = direct ? target : target + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * Random.Range(7f, 12f);
            impact.y = Mathf.Max(0.2f, impact.y - 0.8f);
            Vector3 dir = (impact - origin).normalized;
            VFX.Muzzle(origin, dir, new Color(1f, 0.7f, 0.3f));
            VFX.Tracer(origin, impact, new Color(1f, 0.85f, 0.4f));
            VFX.Explosion(impact, 5f, 26f, true);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Explosion, origin, 0.7f, 0.7f);
            if (GameManager.I != null && CameraRig.Instance != null) CameraRig.Instance.Shake(0.4f);
        }
    }
}
