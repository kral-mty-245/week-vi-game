using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Street animals: dogs, cats and pigeons. They wander, flee from cars, gunfire and the player, and can be hurt.</summary>
    public class Animal : MonoBehaviour, IDamageable
    {
        public enum Kind { Dog, Cat, Pigeon }

        public static readonly List<Animal> All = new List<Animal>();

        public Kind kind; public int seed; public bool owned; Vector3 goal; float pace; bool carried; float calm;
        /// <summary>7.7: an adopted animal walks where its owner wants, or rides along.</summary>
        public void Follow(Vector3 to, float speed7) { goal = to; pace = speed7; }
        public void Calm() { calm = 0.6f; }
        public void Ride(Transform car, Vector3 at, bool show) { carried = car != null; transform.SetParent(car, false); transform.localScale = Vector3.one; if (car != null) { transform.localPosition = at; transform.localRotation = Quaternion.identity; } else transform.rotation = Quaternion.identity; Transform b = transform.Find("Body"); if (b != null) b.gameObject.SetActive(show); foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = !carried; }
        public bool IsDead { get { return dead; } }
        public float LastRunOverTime = -10f;

        private bool dead;
        private float health = 25f;
        private Vector3 home;
        private Vector3 destination;
        private float stateTimer;
        private float speed;
        private float fleeTimer;
        private float soundTimer;
        private float groundTimer;
        private float phase;
        private float flyHeight;
        private bool flying;
        private Transform[] legs;
        private Transform tail;
        private Transform[] wings;
        private Transform body;
        private System.Random rng;

        const int GroundMask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));

        public static Animal Create(Kind kind, Vector3 pos, int seed)
        {
            GameObject go = new GameObject(kind.ToString());
            go.transform.position = pos;
            Animal a = go.AddComponent<Animal>();
            a.Setup(kind, pos, seed);
            return a;
        }

        void Setup(Kind k, Vector3 pos, int seed)
        {
            kind = k; this.seed = seed;
            home = pos;
            destination = pos;
            rng = new System.Random(seed);
            health = k == Kind.Dog ? 45f : k == Kind.Cat ? 30f : 8f;
            soundTimer = 4f + (float)rng.NextDouble() * 14f;
            stateTimer = (float)rng.NextDouble() * 3f;
            gameObject.layer = Pedestrian.PedestrianLayer;

            Transform root = new GameObject("Body").transform;
            root.SetParent(transform, false);
            body = root;
            if (k == Kind.Dog) BuildDog(root);
            else if (k == Kind.Cat) BuildCat(root);
            else BuildPigeon(root);

            BoxCollider bc = gameObject.AddComponent<BoxCollider>();
            float s = k == Kind.Dog ? 1f : k == Kind.Cat ? 0.7f : 0.4f;
            bc.size = new Vector3(0.45f * s + 0.1f, 0.6f * s + 0.1f, 0.85f * s);
            bc.center = new Vector3(0, 0.32f * s, 0);
            Rigidbody kin = gameObject.AddComponent<Rigidbody>();
            kin.isKinematic = true;
            kin.useGravity = false;
            All.Add(this);
        }

        void OnDestroy() { All.Remove(this); }

        // ------------------------------------------------------------------ models

        static Color[] dogCoats = { new Color(0.55f, 0.36f, 0.2f), new Color(0.12f, 0.1f, 0.09f), new Color(0.85f, 0.8f, 0.7f), new Color(0.45f, 0.45f, 0.42f), new Color(0.7f, 0.5f, 0.25f) };
        static Color[] catCoats = { new Color(0.1f, 0.1f, 0.11f), new Color(0.85f, 0.55f, 0.25f), new Color(0.6f, 0.6f, 0.62f), new Color(0.9f, 0.9f, 0.88f) };

        Transform Leg(Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            Transform pivot = new GameObject("Leg").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pos;
            MeshFactory.Box(pivot, "Seg", new Vector3(0, -size.y * 0.5f, 0), size, mat, false, false);
            return pivot;
        }

        void BuildDog(Transform r)
        {
            Material coat = MaterialLibrary.Cloth(dogCoats[rng.Next(dogCoats.Length)]);
            Material dark = MaterialLibrary.Cloth(new Color(0.06f, 0.05f, 0.05f));
            MeshFactory.Box(r, "Torso", new Vector3(0, 0.46f, 0), new Vector3(0.26f, 0.27f, 0.62f), coat, false, false);
            MeshFactory.Box(r, "Chest", new Vector3(0, 0.5f, 0.2f), new Vector3(0.28f, 0.31f, 0.26f), coat, false, false);
            Transform head = new GameObject("Head").transform; head.SetParent(r, false); head.localPosition = new Vector3(0, 0.66f, 0.38f);
            MeshFactory.Box(head, "Skull", Vector3.zero, new Vector3(0.2f, 0.19f, 0.22f), coat, false, false);
            MeshFactory.Box(head, "Snout", new Vector3(0, -0.04f, 0.17f), new Vector3(0.11f, 0.09f, 0.15f), coat, false, false);
            MeshFactory.Box(head, "Nose", new Vector3(0, -0.01f, 0.25f), new Vector3(0.05f, 0.04f, 0.03f), dark, false, false);
            MeshFactory.Box(head, "EarL", new Vector3(-0.09f, 0.1f, -0.02f), new Vector3(0.05f, 0.13f, 0.07f), dark, false, false);
            MeshFactory.Box(head, "EarR", new Vector3(0.09f, 0.1f, -0.02f), new Vector3(0.05f, 0.13f, 0.07f), dark, false, false);
            tail = new GameObject("Tail").transform; tail.SetParent(r, false); tail.localPosition = new Vector3(0, 0.55f, -0.32f);
            tail.localRotation = Quaternion.Euler(-40f, 0, 0);
            MeshFactory.Box(tail, "Seg", new Vector3(0, 0, -0.11f), new Vector3(0.06f, 0.06f, 0.26f), coat, false, false);
            legs = new Transform[4];
            legs[0] = Leg(r, new Vector3(-0.09f, 0.34f, 0.24f), new Vector3(0.07f, 0.34f, 0.07f), coat);
            legs[1] = Leg(r, new Vector3(0.09f, 0.34f, 0.24f), new Vector3(0.07f, 0.34f, 0.07f), coat);
            legs[2] = Leg(r, new Vector3(-0.09f, 0.34f, -0.24f), new Vector3(0.07f, 0.34f, 0.07f), coat);
            legs[3] = Leg(r, new Vector3(0.09f, 0.34f, -0.24f), new Vector3(0.07f, 0.34f, 0.07f), coat);
        }

        void BuildCat(Transform r)
        {
            Material coat = MaterialLibrary.Cloth(catCoats[rng.Next(catCoats.Length)]);
            Material dark = MaterialLibrary.Cloth(new Color(0.05f, 0.04f, 0.04f));
            MeshFactory.Box(r, "Torso", new Vector3(0, 0.27f, 0), new Vector3(0.17f, 0.18f, 0.42f), coat, false, false);
            Transform head = new GameObject("Head").transform; head.SetParent(r, false); head.localPosition = new Vector3(0, 0.38f, 0.25f);
            MeshFactory.Box(head, "Skull", Vector3.zero, new Vector3(0.15f, 0.13f, 0.14f), coat, false, false);
            MeshFactory.Box(head, "EarL", new Vector3(-0.055f, 0.09f, 0), new Vector3(0.04f, 0.07f, 0.03f), coat, false, false);
            MeshFactory.Box(head, "EarR", new Vector3(0.055f, 0.09f, 0), new Vector3(0.04f, 0.07f, 0.03f), coat, false, false);
            MeshFactory.Box(head, "Nose", new Vector3(0, -0.02f, 0.075f), new Vector3(0.03f, 0.025f, 0.02f), dark, false, false);
            tail = new GameObject("Tail").transform; tail.SetParent(r, false); tail.localPosition = new Vector3(0, 0.3f, -0.21f);
            tail.localRotation = Quaternion.Euler(-55f, 0, 0);
            MeshFactory.Box(tail, "Seg", new Vector3(0, 0, -0.16f), new Vector3(0.04f, 0.04f, 0.36f), coat, false, false);
            legs = new Transform[4];
            legs[0] = Leg(r, new Vector3(-0.06f, 0.2f, 0.15f), new Vector3(0.045f, 0.2f, 0.045f), coat);
            legs[1] = Leg(r, new Vector3(0.06f, 0.2f, 0.15f), new Vector3(0.045f, 0.2f, 0.045f), coat);
            legs[2] = Leg(r, new Vector3(-0.06f, 0.2f, -0.15f), new Vector3(0.045f, 0.2f, 0.045f), coat);
            legs[3] = Leg(r, new Vector3(0.06f, 0.2f, -0.15f), new Vector3(0.045f, 0.2f, 0.045f), coat);
        }

        void BuildPigeon(Transform r)
        {
            Material grey = MaterialLibrary.Cloth(new Color(0.5f, 0.52f, 0.56f));
            Material neck = MaterialLibrary.Cloth(new Color(0.25f, 0.4f, 0.45f));
            Material beak = MaterialLibrary.Cloth(new Color(0.9f, 0.7f, 0.3f));
            MeshFactory.Box(r, "Torso", new Vector3(0, 0.16f, 0), new Vector3(0.13f, 0.12f, 0.24f), grey, false, false);
            MeshFactory.Box(r, "Neck", new Vector3(0, 0.23f, 0.1f), new Vector3(0.07f, 0.09f, 0.07f), neck, false, false);
            MeshFactory.Box(r, "Head", new Vector3(0, 0.29f, 0.13f), new Vector3(0.06f, 0.06f, 0.07f), grey, false, false);
            MeshFactory.Box(r, "Beak", new Vector3(0, 0.285f, 0.18f), new Vector3(0.02f, 0.015f, 0.04f), beak, false, false);
            MeshFactory.Box(r, "Tail", new Vector3(0, 0.15f, -0.17f), new Vector3(0.08f, 0.02f, 0.12f), grey, false, false);
            wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform w = new GameObject("Wing").transform; w.SetParent(r, false); w.localPosition = new Vector3(side * 0.065f, 0.19f, 0f);
                MeshFactory.Box(w, "Seg", new Vector3(side * 0.09f, 0, 0), new Vector3(0.18f, 0.015f, 0.17f), grey, false, false);
                wings[i] = w;
            }
            legs = new Transform[2];
            legs[0] = Leg(r, new Vector3(-0.03f, 0.1f, 0.01f), new Vector3(0.015f, 0.1f, 0.015f), beak);
            legs[1] = Leg(r, new Vector3(0.03f, 0.1f, 0.01f), new Vector3(0.015f, 0.1f, 0.015f), beak);
        }

        // ------------------------------------------------------------------ behaviour

        void Update()
        {
            if (dead) return;
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) return;
            float dt = Time.deltaTime;
            Vector3 pp = GameManager.I.Player.transform.position;
            float dist = Vector3.Distance(transform.position, pp);
            if (owned) { if (carried) { Voice(dt, dist); return; } Vector3 o = goal - transform.position; o.y = 0f; bool go = o.magnitude > 1.1f; if (go) Step(o.normalized, pace, dt); Animate(dt, go, pace > 4.5f); Voice(dt, dist); Ground(dt); return; }
            if (dist > 90f) return;   // too far to matter: freeze

            stateTimer -= dt;
            fleeTimer -= dt;

            // threats: the player up close, or a fast car nearby
            if (calm > 0f) { calm -= dt; Animate(dt, false, false); return; }   // lets itself be stroked
            bool scared = fleeTimer > 0f;
            Vector3 threat = pp;
            if (!scared)
            {
                float trigger = kind == Kind.Dog ? 3.2f : kind == Kind.Cat ? 4.5f : 5.5f;
                if (dist < trigger && (GameManager.I.Player.IsSprinting || GameManager.I.InVehicle || kind == Kind.Pigeon || kind == Kind.Cat && !GameManager.I.Player.StandingStill && dist < 2.2f))
                    Scare(1.8f, pp);
                else
                {
                    Vehicle v = Vehicle.Nearest(transform.position, 9f);
                    if (v != null && v.SpeedKmh > 18f) Scare(2.2f, v.transform.position);
                }
                scared = fleeTimer > 0f;
            }

            bool moving = false;
            if (kind == Kind.Pigeon && scared && !flying) { flying = true; flyHeight = 0f; }

            if (flying)
            {
                // pigeons take off and leave
                flyHeight += dt * 6f;
                Vector3 away = transform.position - threat; away.y = 0;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                transform.position += (away.normalized * 7f + Vector3.up * 4.5f) * dt;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(away.normalized), dt * 6f);
                FlapWings(dt, 28f);
                if (flyHeight > 25f) { Destroy(gameObject); }
                return;
            }

            if (scared)
            {
                Vector3 away = transform.position - threat; away.y = 0;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                Step(away.normalized, kind == Kind.Dog ? 5.8f : kind == Kind.Cat ? 6.5f : 2f, dt);
                moving = true;
            }
            else
            {
                if (stateTimer <= 0f || Vector3.Distance(transform.position, destination) < 0.8f)
                {
                    bool rest = rng.NextDouble() < 0.4;
                    stateTimer = rest ? 2f + (float)rng.NextDouble() * 6f : 3f + (float)rng.NextDouble() * 5f;
                    if (rest) destination = transform.position;
                    else
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float rad = 2f + (float)rng.NextDouble() * 9f;
                        destination = home + new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                    }
                    speed = kind == Kind.Pigeon ? 0.5f : 1.1f + (float)rng.NextDouble() * 0.8f;
                }
                Vector3 to = destination - transform.position; to.y = 0;
                if (to.magnitude > 0.8f) { Step(to.normalized, speed, dt); moving = true; }
            }

            Animate(dt, moving, scared);
            Voice(dt, dist);
            Ground(dt);
        }

        void Scare(float seconds, Vector3 from)
        {
            fleeTimer = Mathf.Max(fleeTimer, seconds);
            if (kind == Kind.Dog && AudioManager.I != null && Random.value < 0.35f) AudioManager.I.PlaySfx(Sfx.DogBark, transform.position, 0.8f, Random.Range(0.9f, 1.15f));
            if (kind == Kind.Cat && AudioManager.I != null && Random.value < 0.4f) AudioManager.I.PlaySfx(Sfx.Meow, transform.position, 0.7f, Random.Range(1.1f, 1.4f));
        }

        void Step(Vector3 dir, float spd, float dt)
        {
            // do not walk into walls
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, dir, out hit, 0.8f, GroundMask, QueryTriggerInteraction.Ignore))
            {
                stateTimer = 0f;
                dir = Vector3.Cross(Vector3.up, dir);   // slide along the obstacle
            }
            transform.position += dir * spd * dt;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 9f);
        }

        void Animate(float dt, bool moving, bool fast)
        {
            phase += dt * (moving ? (fast ? 15f : 8f) : 0f);
            float amp = moving ? (fast ? 38f : 24f) : 0f;
            if (legs != null)
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    float sgn = (i == 0 || i == 3) ? 1f : -1f;
                    if (kind == Kind.Pigeon) sgn = i == 0 ? 1f : -1f;
                    legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase) * amp * sgn, 0, 0);
                }
            }
            if (tail != null)
            {
                float wag = kind == Kind.Dog && !fast ? Mathf.Sin(Time.time * (moving ? 9f : 5f)) * 25f : 0f;
                tail.localRotation = Quaternion.Euler(tail.localEulerAngles.x > 180f ? tail.localEulerAngles.x - 360f : tail.localEulerAngles.x, wag, 0);
            }
            if (body != null && moving) body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(phase)) * 0.02f, 0);
            if (wings != null) FlapWings(dt, 0f);
        }

        /// <summary>7.10: moved by the player, only the legs and the tail are done here.</summary>
        public void Puppet(float dt, bool moving, bool fast) { Animate(dt, moving, fast); }

        void FlapWings(float dt, float amp)
        {
            if (wings == null) return;
            float a = amp > 0f ? Mathf.Sin(Time.time * 30f) * amp + 8f : -12f;
            wings[0].localRotation = Quaternion.Euler(0, 0, -a);
            wings[1].localRotation = Quaternion.Euler(0, 0, a);
        }

        void Voice(float dt, float dist)
        {
            soundTimer -= dt;
            if (soundTimer > 0f || AudioManager.I == null) return;
            soundTimer = 8f + (float)rng.NextDouble() * 22f;
            if (dist > 45f) return;
            Vector3 p = transform.position;
            if (kind == Kind.Dog) AudioManager.I.PlaySfx(Sfx.DogBark, p, 0.6f, Random.Range(0.85f, 1.2f));
            else if (kind == Kind.Cat) AudioManager.I.PlaySfx(Sfx.Meow, p, 0.5f, Random.Range(0.9f, 1.3f));
            else AudioManager.I.PlaySfx(Sfx.Bird, p, 0.45f, Random.Range(0.8f, 1f));
        }

        void Ground(float dt)
        {
            groundTimer -= dt;
            if (groundTimer > 0f) return;
            groundTimer = 0.3f;
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out hit, 4f, GroundMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 p = transform.position; p.y = hit.point.y + 0.02f; transform.position = p;
            }
        }

        public void OnGunshot(Vector3 pos)
        {
            if (dead) return;
            Scare(5f, pos);
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (dead) return;
            health -= amount;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(kind == Kind.Dog ? Sfx.DogWhine : kind == Kind.Cat ? Sfx.Meow : Sfx.Bird, point, 0.8f, kind == Kind.Cat ? 1.5f : 1f);
            VFX.Blood(point, normal);
            if (health <= 0f) Die(); else Scare(6f, point);
        }

        void Die()
        {
            dead = true;
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 90f);
            transform.position += Vector3.up * 0.1f;
            Destroy(gameObject, 20f);
        }
    }

    /// <summary>Keeps a population of animals (and circling seagulls) around the player.</summary>
    public class AnimalManager : MonoBehaviour
    {
        public static AnimalManager I;
        public int maxDogs = 14, maxCats = 10, maxPigeons = 26, maxGulls = 16;
        private float timer;
        private readonly List<Bird> gulls = new List<Bird>();
        private System.Random rng = new System.Random(5150);

        void Awake() { I = this; }

        public void ClearAll()
        {
            for (int i = Animal.All.Count - 1; i >= 0; i--) if (Animal.All[i] != null) Destroy(Animal.All[i].gameObject);
            for (int i = 0; i < gulls.Count; i++) if (gulls[i] != null) Destroy(gulls[i].gameObject);
            gulls.Clear();
        }

        public void OnGunshot(Vector3 pos)
        {
            for (int i = 0; i < Animal.All.Count; i++)
            {
                Animal a = Animal.All[i];
                if (a != null && !a.owned && Vector3.Distance(a.transform.position, pos) < 40f) a.OnGunshot(pos);
            }
        }

        /// <summary>Fill the area around the player right away so the streets are not empty at the start.</summary>
        public void PopulateInitial()
        {
            for (int i = 0; i < 40; i++) SpawnOne(true);
            for (int i = 0; i < maxGulls; i++) SpawnGull();
        }

        void Update()
        {
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) return;
            if (InteriorManager.I != null && InteriorManager.I.Inside) return;
            if ((OrtakoyMap.PlayerInside || NomiCity.On)) return;   // Vice City traffic / people pause while the player is in Ortaköy
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer = 0.6f;
                Vector3 pp = GameManager.I.Player.transform.position;
                for (int i = Animal.All.Count - 1; i >= 0; i--)
                {
                    Animal a = Animal.All[i];
                    if (a != null && !a.owned && Vector3.Distance(a.transform.position, pp) > 170f) Destroy(a.gameObject);
                }
                SpawnOne(false);
                for (int i = 0; i < gulls.Count; i++)
                    if (gulls[i] != null && Vector3.Distance(gulls[i].transform.position, pp) > 260f) gulls[i].Recenter(pp, rng);
                while (gulls.Count < maxGulls) SpawnGull();
            }
        }

        void SpawnOne(bool initial)
        {
            CityGenerator city = GameManager.I != null ? GameManager.I.City : null;
            if (city == null || GameManager.I.Player == null) return;
            int dogs = 0, cats = 0, pigeons = 0;
            for (int i = 0; i < Animal.All.Count; i++)
            {
                Animal a = Animal.All[i];
                if (a == null || a.IsDead) continue;
                if (a.kind == Animal.Kind.Dog) dogs++; else if (a.kind == Animal.Kind.Cat) cats++; else pigeons++;
            }
            Animal.Kind kind;
            if (pigeons < maxPigeons && rng.NextDouble() < 0.5) kind = Animal.Kind.Pigeon;
            else if (dogs < maxDogs && rng.NextDouble() < 0.55) kind = Animal.Kind.Dog;
            else if (cats < maxCats) kind = Animal.Kind.Cat;
            else return;
            Vector3 pp = GameManager.I.Player.transform.position;
            Vector3 pos;
            if (NomiCity.On) { if (NomiCity.I == null || !NomiCity.I.PedPoint(pp, rng, initial ? 12f : 40f, 120f, out pos)) return; }
            else if (OrtakoyMap.PlayerInside) { if (!OrtakoyMap.I.TryPedSpawn(pp, rng, out pos)) return; }
            else if (!city.Built) return;
            else pos = city.StreetPointNear(pp + new Vector3((float)rng.NextDouble() * 160f - 80f, 0, (float)rng.NextDouble() * 160f - 80f));
            float d = Vector3.Distance(pos, pp);
            if (d < (initial ? 12f : 40f) || d > 130f) return;
            Animal.Create(kind, pos, rng.Next());
        }

        void SpawnGull()
        {
            if (GameManager.I == null || GameManager.I.Player == null) return;
            Vector3 pp = GameManager.I.Player.transform.position;
            Bird b = Bird.Create(pp, rng);
            gulls.Add(b);
        }
    }

    /// <summary>A seagull circling overhead.</summary>
    public class Bird : MonoBehaviour
    {
        private Vector3 center;
        private float radius, height, angle, angularSpeed, flapPhase, soundTimer;
        private Transform[] wings;

        public static Bird Create(Vector3 playerPos, System.Random rng)
        {
            GameObject go = new GameObject("Seagull");
            Bird b = go.AddComponent<Bird>();
            b.Build();
            b.Recenter(playerPos, rng);
            return b;
        }

        void Build()
        {
            Material white = MaterialLibrary.Cloth(new Color(0.92f, 0.93f, 0.95f));
            Material grey = MaterialLibrary.Cloth(new Color(0.55f, 0.58f, 0.62f));
            Material beak = MaterialLibrary.Cloth(new Color(0.95f, 0.7f, 0.15f));
            MeshFactory.Box(transform, "Torso", Vector3.zero, new Vector3(0.22f, 0.16f, 0.5f), white, false, false);
            MeshFactory.Box(transform, "Head", new Vector3(0, 0.05f, 0.3f), new Vector3(0.14f, 0.13f, 0.16f), white, false, false);
            MeshFactory.Box(transform, "Beak", new Vector3(0, 0.03f, 0.42f), new Vector3(0.04f, 0.04f, 0.1f), beak, false, false);
            MeshFactory.Box(transform, "Tail", new Vector3(0, 0, -0.32f), new Vector3(0.16f, 0.03f, 0.2f), white, false, false);
            wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform w = new GameObject("Wing").transform; w.SetParent(transform, false); w.localPosition = new Vector3(side * 0.1f, 0.04f, 0.05f);
                MeshFactory.Box(w, "Inner", new Vector3(side * 0.28f, 0, 0), new Vector3(0.56f, 0.025f, 0.3f), white, false, false);
                MeshFactory.Box(w, "Tip", new Vector3(side * 0.65f, 0, -0.04f), new Vector3(0.22f, 0.02f, 0.2f), grey, false, false);
                wings[i] = w;
            }
        }

        /// <summary>7.10: the player is the gull; folded on the ground, beating when it climbs, gliding else.</summary>
        public void Puppet(float dt, float climb, bool inAir)
        {
            flapPhase += dt * (climb > 1f ? 15f : 7f); float a = !inAir ? 62f : climb > 1f ? Mathf.Sin(flapPhase) * 38f : Mathf.Sin(flapPhase * 0.5f) * 7f;
            wings[0].localRotation = Quaternion.Euler(0, 0, inAir ? -a : a); wings[1].localRotation = Quaternion.Euler(0, 0, inAir ? a : -a);
        }

        public void Recenter(Vector3 around, System.Random rng)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float r = 30f + (float)rng.NextDouble() * 140f;
            center = around + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            radius = 14f + (float)rng.NextDouble() * 30f;
            height = 24f + (float)rng.NextDouble() * 38f;
            angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            angularSpeed = (0.12f + (float)rng.NextDouble() * 0.12f) * (rng.NextDouble() < 0.5 ? 1f : -1f);
            flapPhase = (float)rng.NextDouble() * 6f;
            soundTimer = 6f + (float)rng.NextDouble() * 25f;
            transform.position = center + new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            angle += angularSpeed * dt;
            Vector3 target = center + new Vector3(Mathf.Cos(angle) * radius, height + Mathf.Sin(angle * 2.3f) * 3f, Mathf.Sin(angle) * radius);
            Vector3 dir = target - transform.position;
            transform.position = target;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look * Quaternion.Euler(0, 0, -Mathf.Sign(angularSpeed) * 14f), dt * 4f);
            }
            // mostly gliding, with an occasional flap
            flapPhase += dt * 6f;
            float flap = Mathf.Max(0f, Mathf.Sin(flapPhase * 0.35f)) > 0.6f ? Mathf.Sin(flapPhase * 3f) * 28f : Mathf.Sin(flapPhase) * 4f;
            wings[0].localRotation = Quaternion.Euler(0, 0, -flap);
            wings[1].localRotation = Quaternion.Euler(0, 0, flap);

            soundTimer -= dt;
            if (soundTimer <= 0f)
            {
                soundTimer = 14f + Random.value * 30f;
                if (AudioManager.I != null && GameManager.I != null && GameManager.I.Player != null
                    && Vector3.Distance(transform.position, GameManager.I.Player.transform.position) < 90f)
                    AudioManager.I.PlaySfx(Sfx.Seagull, transform.position, 0.55f, Random.Range(0.9f, 1.15f));
            }
        }
    }
}
