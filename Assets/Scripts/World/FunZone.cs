using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.3 fun on the beach: a funfair (rideable ferris wheel and carousel), a playable beach-volleyball court against a
    /// local, and the kart track at the south end of the sand (parked karts + the KART race).
    /// </summary>
    [DefaultExecutionOrder(120)]
    public class FunZone : MonoBehaviour
    {
        public static FunZone I;

        // funfair
        Transform wheel, carousel;
        readonly List<Transform> wheelSeats = new List<Transform>();
        readonly List<Transform> carouselSeats = new List<Transform>();
        Vector3 wheelBase, carouselBase;
        bool riding; float rideEnd; Vector3 rideExit;

        // volleyball
        Rigidbody ball;
        Vector3 court;               // net centre
        Transform rival;
        CharacterRig rivalRig;
        int scoreMe, scoreThem;
        float serveAt = -1f, lastTouch;
        int lastSide;                // -1 player side (x < court.x), +1 rival side
        bool volleyOn, rivalWhiff;

        public static readonly Vector3 KartStart = new Vector3(575f, 0.3f, -478f);

        void Awake() { I = this; }

        static float Ground(Vector3 p)
        {
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out h, 120f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) return h.point.y;
            return 0f;
        }

        public void Build()
        {
            wheelBase = new Vector3(655f, 0f, 112f); wheelBase.y = Ground(wheelBase);
            carouselBase = new Vector3(622f, 0f, 118f); carouselBase.y = Ground(carouselBase);
            BuildWheel();
            BuildCarousel();
            MeshFactory.NeonSign(transform, "FunfairSign", "LUNAPARK", new Color(1f, 0.35f, 0.8f), new Vector3(612f, carouselBase.y + 6.5f, 104f), 8f, 1.4f, 90f);
            court = new Vector3(594f, 0f, -335f); court.y = Ground(court);
            BuildKartTrack();
        }

        // ================================================================== funfair

        void BuildWheel()
        {
            Material steel = MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.95f));
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject leg1 = MeshFactory.Box(transform, "WheelLeg", wheelBase + new Vector3(-2f, 7f, s * 1.2f), new Vector3(0.5f, 15.5f, 0.5f), steel, true);
                leg1.transform.rotation = Quaternion.Euler(0f, 0f, -15f);
                GameObject leg2 = MeshFactory.Box(transform, "WheelLeg", wheelBase + new Vector3(2f, 7f, s * 1.2f), new Vector3(0.5f, 15.5f, 0.5f), steel, true);
                leg2.transform.rotation = Quaternion.Euler(0f, 0f, 15f);
            }
            GameObject hub = new GameObject("FerrisWheel");
            hub.transform.SetParent(transform, false);
            hub.transform.position = wheelBase + new Vector3(0f, 14.5f, 0f);
            hub.transform.rotation = Quaternion.Euler(0f, 90f, 0f);   // wheel plane faces the sea (spins around world X)
            wheel = hub.transform;
            const float R = 12f;
            Color[] cab = { new Color(1f, 0.3f, 0.6f), new Color(0.3f, 0.85f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.4f, 1f, 0.5f) };
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                GameObject spoke = MeshFactory.Box(wheel, "Spoke", wheel.position, new Vector3(0.12f, 0.12f, R), MaterialLibrary.Neon(new Color(1f, 0.4f, 0.85f), "ferris_neon"), false, false);
                spoke.transform.localPosition = new Vector3(0f, Mathf.Sin(a) * R * 0.5f, Mathf.Cos(a) * R * 0.5f);
                spoke.transform.localRotation = Quaternion.Euler(-a * Mathf.Rad2Deg, 0f, 0f);
                GameObject rim = MeshFactory.Box(wheel, "Rim", wheel.position, new Vector3(0.18f, 0.18f, R * 0.4f), MaterialLibrary.Neon(new Color(0.4f, 0.8f, 1f), "ferris_rim"), false, false);
                rim.transform.localPosition = new Vector3(0f, Mathf.Sin(a) * R, Mathf.Cos(a) * R);
                rim.transform.localRotation = Quaternion.Euler(-a * Mathf.Rad2Deg - 90f, 0f, 0f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                GameObject pivot = new GameObject("CabinPivot");
                pivot.transform.SetParent(wheel, false);
                pivot.transform.localPosition = new Vector3(0f, Mathf.Sin(a) * R, Mathf.Cos(a) * R);
                GameObject c = MeshFactory.Box(pivot.transform, "Cabin", Vector3.down * 1.3f, new Vector3(1.8f, 1.6f, 1.6f), MaterialLibrary.Cloth(cab[i % cab.Length]), false);
                MeshFactory.Box(pivot.transform, "CabinRoof", Vector3.down * 0.4f, new Vector3(2f, 0.15f, 1.8f), MaterialLibrary.Cloth(Color.white), false);
                Transform seat = new GameObject("Seat").transform;
                seat.SetParent(pivot.transform, false);
                seat.position = c.transform.position + Vector3.down * 0.75f;
                wheelSeats.Add(seat);
            }
        }

        void BuildCarousel()
        {
            GameObject root = new GameObject("Carousel");
            root.transform.SetParent(transform, false);
            root.transform.position = carouselBase;
            carousel = root.transform;
            MeshFactory.Cylinder(transform, "CarouselBase", carouselBase + Vector3.up * 0.25f, 6f, 0.5f, MaterialLibrary.Cloth(new Color(0.95f, 0.9f, 0.8f)), 24, true);
            MeshFactory.Cylinder(carousel, "CarouselRoof", Vector3.up * 4.6f, 6.3f, 0.5f, MaterialLibrary.Cloth(new Color(0.95f, 0.3f, 0.45f)), 24);
            MeshFactory.Cylinder(carousel, "CarouselPole", Vector3.up * 2.5f, 0.5f, 4f, MaterialLibrary.Neon(new Color(1f, 0.85f, 0.4f), "carousel_pole"), 12);
            Color[] horse = { Color.white, new Color(0.35f, 0.2f, 0.12f), new Color(0.95f, 0.75f, 0.3f), new Color(0.5f, 0.5f, 0.55f) };
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 4.2f, 0f, Mathf.Sin(a) * 4.2f);
                Quaternion face = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
                MeshFactory.Cylinder(carousel, "HorsePole", p + Vector3.up * 2.5f, 0.06f, 4f, MaterialLibrary.Metal, 6);
                Transform horseRoot = new GameObject("HorseRoot").transform;
                horseRoot.SetParent(carousel, false);
                horseRoot.localPosition = p + Vector3.up * 1.3f;
                horseRoot.localRotation = face;
                MeshFactory.Box(horseRoot, "Horse", Vector3.zero, new Vector3(0.45f, 0.6f, 1.4f), MaterialLibrary.Cloth(horse[i % 4]), false);
                MeshFactory.Box(horseRoot, "HorseHead", new Vector3(0f, 0.35f, 0.75f), new Vector3(0.3f, 0.55f, 0.45f), MaterialLibrary.Cloth(horse[i % 4]), false);
                Transform seat = new GameObject("Seat").transform;
                seat.SetParent(horseRoot, false);
                seat.localPosition = new Vector3(0f, -0.2f, 0f);
                carouselSeats.Add(seat);
            }
        }

        void UpdateFunfair(PlayerController pl)
        {
            if (wheel != null) wheel.Rotate(Vector3.right, 6f * Time.deltaTime, Space.Self);
            for (int i = 0; i < wheelSeats.Count; i++) wheelSeats[i].parent.rotation = Quaternion.identity;   // cabins hang level
            if (carousel != null) carousel.Rotate(Vector3.up, 28f * Time.deltaTime, Space.World);
            for (int i = 0; i < carouselSeats.Count; i++)
            {
                Transform h = carouselSeats[i].parent;
                Vector3 lp = h.localPosition; lp.y = 1.3f + Mathf.Sin(Time.time * 2f + i) * 0.35f; h.localPosition = lp;
            }
            if (pl == null) return;
            if (riding)
            {
                if (GInput.GetKeyDown(KeyCode.E) || Time.time > rideEnd || pl.FunSeat == null) EndRide(pl);
                return;
            }
            if (pl.CurrentVehicle != null || GameManager.I.Hud == null) return;
            Vector3 p = pl.transform.position;
            if (Flat(p, wheelBase + new Vector3(0f, 0f, -4f)) < 3f) Offer(pl, "Dönme dolaba bin  ·  $10", wheelSeats, wheelBase + new Vector3(0f, 0.2f, -4.5f), 70f);
            else if (Flat(p, carouselBase) < 7.5f && Flat(p, carouselBase) > 5f) Offer(pl, "Atlıkarıncaya bin  ·  $5", carouselSeats, carouselBase + new Vector3(0f, 0.3f, -7.5f), 40f);
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        void Offer(PlayerController pl, string label, List<Transform> seats, Vector3 exit, float seconds)
        {
            GameManager.I.Hud.SetPrompt("[E]  " + label);
            if (!GInput.GetKeyDown(KeyCode.E)) return;
            int price = seats == wheelSeats ? 10 : 5;
            if (!GameManager.I.SpendMoney(price)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            Transform best = seats[0]; float bd = float.MaxValue;
            for (int i = 0; i < seats.Count; i++) { float d = seats[i].position.y + Flat(seats[i].position, pl.transform.position) * 0.2f; if (d < bd) { bd = d; best = seats[i]; } }
            riding = true; rideEnd = Time.time + seconds; rideExit = exit;
            pl.RidePrompt = "[E]  İn";
            pl.FunSeat = best;
            GameManager.I.Notify(seats == wheelSeats ? "Dönme dolaptasın. Manzaranın tadını çıkar!" : "Atlıkarınca dönüyor!", UITheme.Pink);
        }

        void EndRide(PlayerController pl)
        {
            riding = false;
            pl.EndRide(rideExit, 90f);
        }

        // ================================================================== volleyball

        void StartVolley()
        {
            volleyOn = true;
            GameObject b = new GameObject("BeachBall");
            b.transform.SetParent(transform, false);
            MeshFactory.Sphere(b.transform, "BallMesh", Vector3.zero, Vector3.one * 0.6f, MaterialLibrary.Cloth(new Color(1f, 0.9f, 0.3f)), false);
            SphereCollider sc = b.AddComponent<SphereCollider>(); sc.radius = 0.3f;
            sc.material = new PhysicsMaterial("ball") { bounciness = 0.55f, bounceCombine = PhysicsMaterialCombine.Maximum, dynamicFriction = 0.6f };
            b.layer = 2;
            ball = b.AddComponent<Rigidbody>();
            ball.mass = 0.3f; ball.linearDamping = 0.35f; ball.angularDamping = 0.5f;
            ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            GameObject r = new GameObject("VolleyRival");
            r.transform.SetParent(transform, false);
            r.transform.position = court + new Vector3(3f, 0f, 0f);
            rival = r.transform;
            rivalRig = CharacterBuilder.Build(rival, CharacterBuilder.RandomStyle(new System.Random(77)), false, "VolleyRival");
            scoreMe = 0; scoreThem = 0;
            Serve(-1);
            GameManager.I.Notify("PLAJ VOLEYBOLU  ·  topa koş, vurmak için yanına git. 7 sayıya kadar!", UITheme.Cyan);
        }

        void StopVolley()
        {
            volleyOn = false;
            if (ball != null) Destroy(ball.gameObject);
            if (rival != null) Destroy(rival.gameObject);
        }

        void Serve(int side)
        {
            // side -1: ball comes from the rival to the player; +1: player serves toward the rival
            float x = side < 0 ? 3f : -3f;
            ball.linearVelocity = Vector3.zero; ball.angularVelocity = Vector3.zero;
            ball.position = court + new Vector3(x, 2.5f, Random.Range(-2f, 2f));
            ball.linearVelocity = new Vector3(-side * 4.2f, 6.5f, Random.Range(-1f, 1f));
            lastSide = side < 0 ? 1 : -1;
            lastTouch = Time.time;
            serveAt = -1f;
            rivalWhiff = false;
        }

        void Hit(Vector3 from, int towardSide)
        {
            Vector3 target = court + new Vector3(towardSide * Random.Range(1.5f, 4f), 0f, Random.Range(-3.5f, 3.5f));
            Vector3 d = target - ball.position; d.y = 0f;
            ball.linearVelocity = d * 0.62f + Vector3.up * Random.Range(6.5f, 8f);
            lastSide = -towardSide;
            lastTouch = Time.time;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Impact, from, 0.4f, 1.6f);
        }

        void UpdateVolley(PlayerController pl)
        {
            Vector3 pp = pl.transform.position;
            bool near = pl.CurrentVehicle == null && Flat(pp, court) < 9f;
            if (!volleyOn)
            {
                if (near && Flat(pp, court + new Vector3(-6f, 0f, 0f)) < 2.5f && GameManager.I.Hud != null)
                {
                    GameManager.I.Hud.SetPrompt("[E]  Plaj voleybolu oyna");
                    if (GInput.GetKeyDown(KeyCode.E)) StartVolley();
                }
                return;
            }
            if (Flat(pp, court) > 30f || pl.CurrentVehicle != null) { StopVolley(); GameManager.I.Notify("Voleybol bitti.", UITheme.Muted); return; }
            if (ball == null) return;
            Vector3 b = ball.position;
            // rival follows the ball on his side
            Vector3 rt = new Vector3(Mathf.Clamp(b.x, court.x + 1.2f, court.x + 4.3f), court.y, Mathf.Clamp(b.z, court.z - 4.3f, court.z + 4.3f));
            Vector3 rv = rt - rival.position; rv.y = 0f;
            float rs = Mathf.Min(rv.magnitude, 4.6f * Time.deltaTime);
            if (rv.sqrMagnitude > 0.0004f) { rival.position += rv.normalized * rs; rival.rotation = Quaternion.LookRotation(new Vector3(-1f, 0f, 0f)); }
            if (rivalRig != null) rivalRig.anim.SetMove(rs / Mathf.Max(0.001f, Time.deltaTime), true);
            if (serveAt > 0f) { if (Time.time > serveAt) Serve(scoreMe > scoreThem ? 1 : -1); return; }
            float sinceTouch = Time.time - lastTouch;
            // touches
            if (sinceTouch > 0.35f && b.y < court.y + 2.8f)
            {
                if (lastSide > 0 && Flat(b, pp) < 1.5f && b.x < court.x) { Hit(pp, 1); if (pl.Avatar != null) pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Shove, 0.4f); }
                else if (lastSide < 0 && !rivalWhiff && Flat(b, rival.position) < 1.4f && b.x > court.x)
                {
                    if (Random.value < 0.86f) { Hit(rival.position, -1); if (rivalRig != null) rivalRig.anim.PlayGesture(CharacterAnimator.Gesture.Shove, 0.4f); }
                    else rivalWhiff = true;   // he misses it
                }
            }
            // ball landed
            if (b.y < court.y + 0.4f && ball.linearVelocity.y <= 0.5f && sinceTouch > 0.4f)
            {
                bool inCourt = Mathf.Abs(b.x - court.x) < 4.6f && Mathf.Abs(b.z - court.z) < 4.6f;
                bool playerSide = b.x < court.x;
                // in: the side it landed on loses the point; out: whoever hit it last loses
                // in: the side it lands on loses the point; out: the last toucher loses
                bool playerPoint = inCourt ? !playerSide : lastSide > 0;
                if (playerPoint) scoreMe++; else scoreThem++;
                GameManager.I.Notify((playerPoint ? "SAYI SENİN! " : "Sayı rakibin. ") + scoreMe + " - " + scoreThem, playerPoint ? UITheme.Good : UITheme.Muted);
                if (scoreMe >= 7 || scoreThem >= 7)
                {
                    bool won = scoreMe > scoreThem;
                    GameManager.I.Notify(won ? "Maçı kazandın! +$100" : "Maçı kaybettin. Rövanş?", won ? UITheme.Good : UITheme.Bad);
                    if (won) GameManager.I.AddMoney(100, true);
                    StopVolley();
                    return;
                }
                serveAt = Time.time + 2.2f;
            }
        }

        // ================================================================== karting

        void BuildKartTrack()
        {
            Vector3[] c = { new Vector3(565f, 0f, -470f), new Vector3(695f, 0f, -470f), new Vector3(695f, 0f, -545f), new Vector3(565f, 0f, -545f) };
            Material cone = MaterialLibrary.Cloth(new Color(1f, 0.45f, 0.05f));
            Material tyre = MaterialLibrary.Rubber;
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = c[s], b = c[(s + 1) % 4];
                int n = Mathf.RoundToInt(Vector3.Distance(a, b) / 6f);
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n); p.y = Ground(p);
                    MeshFactory.Box(transform, "TyreWall", p + Vector3.up * 0.3f, new Vector3(0.9f, 0.6f, 0.9f), tyre, true);
                    Vector3 inner = p + ((c[0] + c[2]) * 0.5f - p).normalized * 14f; inner.y = Ground(inner);
                    MeshFactory.Box(transform, "Cone", inner + Vector3.up * 0.35f, new Vector3(0.35f, 0.7f, 0.35f), cone, false);
                }
            }
            Vector3 st = KartStart; st.y = Ground(st);
            MeshFactory.NeonSign(transform, "KartSign", "KARTING", new Color(1f, 0.6f, 0.1f), st + new Vector3(0f, 4f, -3f), 6f, 1.1f, 180f);
            for (int i = 0; i < 3; i++) VehicleFactory.Spawn("kart", st + new Vector3(-6f - i * 2.4f, 0.4f, -3f), 90f, true, false);
        }

        // ==================================================================

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Phase != GamePhase.Playing) return;
            PlayerController pl = g.Player;
            UpdateFunfair(pl);
            if (pl != null && !riding) UpdateVolley(pl);
        }
    }
}

namespace ViceCity
{
    /// <summary>
    /// The north of NOMI City: the fun fair with its rides, the long roller coaster whose captain is drawn by lot and chooses the
    /// track, the escalators and tills of the shopping centre and the moving machines of the factory. Data: Resources/NomiSehir/kuzey.
    /// </summary>
    [DefaultExecutionOrder(110)]
    public class NomiNorth : MonoBehaviour
    {
        [System.Serializable] class Mark { public float[] a = null, b = null; public float w = 1f; public string ad = "", tip = ""; [System.NonSerialized] public Vector3 A, B; [System.NonSerialized] public Transform[] parts; }
        [System.Serializable] class Spot { public string t = "", ad = ""; public float[] a = null; public float r = 0f, d = 8f; }
        [System.Serializable] class Way { public string ad = ""; public float[] p = null; public string f = ""; }
        [System.Serializable] class Stage { public string ad = ""; public Way[] sec = null; }
        [System.Serializable] class Data { public Mark[] yuruyen = null, kasa = null, bant = null, pres = null, robot = null, duman = null, perde = null; public Spot[] binis = null; public Stage[] ray = null; }

        public static NomiNorth I; Data data; Transform parts; readonly List<Ride> rides = new List<Ride>(); Coaster coaster; readonly List<Light> glow = new List<Light>();
        static Vector3 V(float[] a) { return new Vector3(-a[0], a[2], -a[1]); }
        static PlayerController P { get { return GameManager.I != null ? GameManager.I.Player : null; } }
        static System.Random dice = new System.Random();
        static readonly string[] Names = { "Emre", "Elif", "Kaan", "Zeynep", "Mert", "Defne", "Arda", "Ece", "Can", "Selin", "Yusuf", "İrem", "Baran", "Nehir", "Ozan", "Duru" };

        public static void Attach(NomiCity city)
        {
            TextAsset ta = Resources.Load<TextAsset>("NomiSehir/kuzey"); Transform p = city.transform.Find("Parca"); if (ta == null || p == null || city.GetComponent<NomiNorth>() != null) return;
            NomiNorth n = city.gameObject.AddComponent<NomiNorth>(); I = n; n.data = JsonUtility.FromJson<Data>(ta.text); n.parts = p;
            foreach (Mark[] l in new[] { n.data.yuruyen, n.data.kasa, n.data.bant, n.data.pres, n.data.robot, n.data.duman, n.data.perde }) if (l != null) foreach (Mark m in l) { m.A = city.transform.TransformPoint(V(m.a)); m.B = m.b != null && m.b.Length > 2 ? city.transform.TransformPoint(V(m.b)) : m.A; }
            foreach (Spot b in n.data.binis) n.rides.Add(new Ride(n, b) { no = n.rides.Count }); if (n.data.ray != null && n.data.ray.Length > 0) n.coaster = new Coaster(n);
        }
        void OnDestroy() { if (I == this) I = null; }

        Transform Part(string name, Transform par, Vector3 at, float yaw = 0f)
        {
            Transform src = parts.Find(name); if (src == null) { Debug.LogWarning("[Kuzey] parca yok: " + name); Transform e = new GameObject(name).transform; e.SetParent(par, false); e.localPosition = at; return e; }
            Transform h = new GameObject(name).transform; h.SetParent(par, false); h.localPosition = at; h.localRotation = Quaternion.Euler(0f, yaw, 0f); GameObject g = Instantiate(src.gameObject, h, false); g.transform.localPosition = Vector3.zero; g.SetActive(true); return h;
        }
        static Transform Empty(string n, Transform par, Vector3 at, float yaw) { Transform t = new GameObject(n).transform; t.SetParent(par, false); t.localPosition = at; t.localRotation = Quaternion.Euler(0f, yaw, 0f); return t; }
        static float Ease(float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x)); }
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y; return Vector3.Distance(a, b); }

        // ---- one seat for the player: the body follows it, the camera sits in it or flies behind it
        public static bool Riding { get { PlayerController p = P; return p != null && p.FunSeat != null; } }
        const float SeatDrop = 0.33f;   // the marker of a guest lies this far under the seat
        static void Sit(Transform seat, Transform body, float dist, float up, string prompt)
        {
            PlayerController p = P; p.RidePrompt = prompt; p.FunSeat = seat; p.FunTilt = true; CameraRig.Ride(seat, body, dist, up);
        }
        static void Leave(Vector3 at, float yaw) { PlayerController p = P; CameraRig.Ride(null, null, 0f, 0f); if (p == null) return; p.FunTilt = false; p.EndRide(at, yaw); if (GameManager.I != null) GameManager.I.LastSafePosition = at; }

        class Rider { public Transform at; public string pose = "otur"; public NomiInsan who; public int seed; }

        // ================================================================== rides
        class Ride
        {
            public int no; string Key(Transform m) { return "bin:" + no + (s.t == "carpisan" ? "/c" : "/") + mine.IndexOf(m); } int mc; float evictAt; string[] carKey; bool Pals { get { return NetSession.Playing && OnlineFun.With("bin:" + no).Count > 0; } }
            readonly NomiNorth n; public readonly Spot s; readonly Transform root; readonly List<Transform> move = new List<Transform>(); readonly List<Rider> seats = new List<Rider>(); readonly List<Transform> mine = new List<Transform>();
            float t, wait = 6f, a, w, len = 45f; bool run, me, want, near; int price; public Vector3 gate; Vector2[] pos, vel; float[] dir, turn; AudioSource music;
            static readonly float[] CupA = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
            public Ride(NomiNorth n, Spot s)
            {
                this.n = n; this.s = s; root = new GameObject("Binis_" + s.t).transform; root.SetParent(n.transform, false); root.localPosition = V(s.a); root.localRotation = Quaternion.Euler(0f, -s.r, 0f); gate = root.TransformPoint(new Vector3(0f, 0f, s.d + 1.2f));
                System.Func<float, float, float, Vector3> B = (x, y, z) => new Vector3(-x, z, -y);   // measures as in the model files
                switch (s.t)
                {
                    case "dolap": len = 84f; price = 15; move.Add(n.Part("kzm_dolap", root, B(0, 0, 23.4f))); for (int i = 0; i < 16; i++) { Transform c = n.Part("kzm_kabin", root, Vector3.zero); move.Add(c); Seat(c, new Vector3(0f, -2.05f, -0.45f), 0f, i % 3 != 0); } break;
                    case "atli": len = 50f; price = 8; move.Add(n.Part("kzm_atli", root, B(0, 0, 0.27f))); for (int i = 0; i < 12; i++) { float q = i * Mathf.PI / 6f; Seat(move[0], B(Mathf.Cos(q) * 6.1f, Mathf.Sin(q) * 6.1f, 1.22f), -q * Mathf.Rad2Deg, i % 2 == 0, "bin"); } break;
                    case "gondol": len = 48f; price = 12; move.Add(n.Part("kzm_gondol", root, B(0, 0, 12.6f))); for (int r = 0; r < 6; r++) for (int q = 0; q < 4; q++) { float x = -4.4f + r * 1.76f, z = -9.5f + 0.9f * Mathf.Pow(Mathf.Abs(x) / 6.4f, 2.2f); Seat(move[0], B(x, -1.05f + q * 0.7f, z), x > 0f ? 90f : -90f, (r * 4 + q) % 3 != 1, "bag"); } break;
                    case "kule": len = 46f; price = 15; move.Add(n.Part("kzm_kule", root, B(0, 0, 1f))); for (int i = 0; i < 16; i++) { float q = i * Mathf.PI / 8f; Seat(move[0], B(Mathf.Cos(q) * 2.85f, Mathf.Sin(q) * 2.85f, 0.4f), -q * Mathf.Rad2Deg - 90f, i % 3 != 0, "bag"); } break;
                    case "ranger": len = 46f; price = 15; move.Add(n.Part("kzm_ranger", root, B(0, 0, 15f))); for (int i = 0; i < 16; i++) { float y = i < 8 ? -0.62f : 0.62f; Seat(move[0], B(-3.9f + i % 8 * 1.1f, y, -13.3f), i < 8 ? 0f : 180f, i % 3 != 1, "bag"); } break;
                    case "cay": len = 48f; price = 8; move.Add(Empty("tabla", root, B(0, 0, 0.28f), 0f)); for (int i = 0; i < 8; i++) { float q = CupA[i] * Mathf.Deg2Rad; Transform c = n.Part("kzm_fincan_" + i % 4, move[0], B(Mathf.Cos(q) * 5.4f, Mathf.Sin(q) * 5.4f, 0f)); move.Add(c); for (int k = 0; k < 3; k++) { float e = k * 2.0944f; Seat(c, B(Mathf.Cos(e) * 0.88f, Mathf.Sin(e) * 0.88f, 0.42f), -e * Mathf.Rad2Deg + 90f, (i + k) % 3 != 0); } } break;
                    case "balerin": len = 46f; price = 12; move.Add(n.Part("kzm_balerin", root, B(0, 0, 2.35f))); for (int i = 0; i < 28; i++) { float q = i / 2 * Mathf.PI * 2f / 14f + (i % 2 == 0 ? -0.1f : 0.1f); Seat(move[0], B(Mathf.Cos(q) * 5f, Mathf.Sin(q) * 5f, 0.12f), -q * Mathf.Rad2Deg - 90f, i % 3 == 0, "bag"); } break;
                    case "salincak": len = 50f; price = 10; move.Add(n.Part("kzm_salincak", root, B(0, 0, 9.75f))); for (int i = 0; i < 12; i++) { float q = i * Mathf.PI / 6f; Seat(move[0], B(Mathf.Cos(q) * 6.32f, Mathf.Sin(q) * 6.32f, -4.52f), -q * Mathf.Rad2Deg + 90f, i % 3 != 2); } break;
                    default: len = 75f; price = 12; pos = new Vector2[11]; vel = new Vector2[11]; dir = new float[11]; turn = new float[11]; for (int i = 0; i < 11; i++) { move.Add(n.Part("kzm_carpisan_" + i % 5, root, Vector3.zero)); pos[i] = new Vector2(-10f + i % 6 * 4f, i < 6 ? -4.5f : 4.5f); dir[i] = i < 6 ? 0f : 180f; Seat(move[i], new Vector3(0f, 0.18f, -0.34f), 0f, i != 0); } break;
                }
                Pose(0f);
            }
            void Seat(Transform par, Vector3 at, float yaw, bool guest, string pose = "otur") { Transform m = Empty("koltuk", par, at + Vector3.down * SeatDrop, yaw); mine.Add(m); if (guest) seats.Add(new Rider { at = m, pose = pose, seed = 7000 + Mathf.Abs(s.t.GetHashCode() % 997) + mine.Count * 31 }); }
            public float Left { get { return run ? len - t : 0f; } }
            /// <summary>Everything a ride does is a function of the time since it started.</summary>
            void Pose(float dt)
            {
                float k = Ease(t / 5f) * Ease((len - t) / 6f), T = Time.time; if (!run) k = 0f;
                switch (s.t)
                {
                    case "dolap": a = run ? 360f * Ease(t / len) : 0f; move[0].localRotation = Quaternion.Euler(a, 0f, 0f); for (int i = 0; i < 16; i++) { float q = (a + i * 22.5f) * Mathf.Deg2Rad; move[i + 1].localPosition = new Vector3(0f, 23.4f - Mathf.Cos(q) * 19f, -Mathf.Sin(q) * 19f); move[i + 1].localRotation = Quaternion.Euler(Mathf.Sin(T * 0.8f + i) * 2f * k, 0f, 0f); } break;
                    case "atli": a += 34f * k * dt; move[0].localRotation = Quaternion.Euler(0f, a, 0f); break;
                    case "gondol": move[0].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.12f) * 74f * Ease(t / 16f) * Ease((len - t) / 12f) * (run ? 1f : 0f)); break;
                    case "kule":
                    {
                        float h = 1f; if (run) { if (t < 3f) h = 1f; else if (t < 27f) h = Mathf.Lerp(1f, 58f, Ease((t - 3f) / 24f)); else if (t < 31f) h = 58f; else { float f = t - 31f; h = f < 2.9f ? 58f - 4.9f * f * f : f < 3.85f ? Mathf.Lerp(16.8f, 4f, 1f - (3.85f - f) * (3.85f - f) / 0.9025f) : Mathf.Lerp(4f, 1f, Ease((f - 5f) / 4f)); } }
                        move[0].localPosition = new Vector3(0f, h, 0f); if (me && run && t > 31f && t < 31f + dt) AudioManager.I.PlaySfx2D(Sfx.Scream, 0.8f); break;
                    }
                    case "ranger":
                        if (run) { float push = t < 24f ? 26f * Mathf.Sign(Mathf.Abs(w) < 0.5f ? 1f : w) : 0f, damp = t < 24f ? 0.02f : Mathf.Lerp(0.25f, 1.6f, (t - 24f) / 16f); w += (-62f * Mathf.Sin(a * Mathf.Deg2Rad) + push - w * damp) * dt; w = Mathf.Clamp(w, -125f, 125f); a += w * dt; if (t > len - 5f) { a = Mathf.LerpAngle(a, 0f, dt * 1.6f); w *= 1f - dt * 2f; } } else { a = Mathf.LerpAngle(a, 0f, dt * 3f); w = 0f; }
                        move[0].localRotation = Quaternion.Euler(0f, 0f, a); break;
                    case "cay": a += 26f * k * dt; move[0].localRotation = Quaternion.Euler(0f, a, 0f); for (int i = 0; i < 8; i++) move[i + 1].localRotation *= Quaternion.Euler(0f, -(60f + 85f * Mathf.Sin(t * 0.33f + i * 0.9f)) * k * dt, 0f); break;
                    case "balerin": a += 64f * k * dt; move[0].localRotation = Quaternion.AngleAxis(15f * k, new Vector3(Mathf.Cos(t * 0.5f), 0f, Mathf.Sin(t * 0.5f))) * Quaternion.Euler(0f, a, 0f); move[0].localPosition = new Vector3(0f, 2.35f + 0.8f * k, 0f); break;
                    case "salincak": a += 66f * k * dt; move[0].localRotation = Quaternion.Euler(Mathf.Sin(t * 0.6f) * 5f * k, 0f, Mathf.Cos(t * 0.6f) * 5f * k) * Quaternion.Euler(0f, a, 0f); break;
                    default: Bump(dt, k); break;
                }
            }
            /// <summary>Bumper cars: the player steers car 0 himself.</summary>
            void Bump(float dt, float k)
            {
                for (int i = 0; i < move.Count; i++)
                {
                    Vector3 fa; float fy; if (NetSession.Playing && !(me && i == mc)) { if (carKey == null) { carKey = new string[move.Count]; for (int q = 0; q < carKey.Length; q++) carKey[q] = "bin:" + no + "/c" + q; } if (OnlineFun.Car(carKey[i], out fa, out fy)) { float e = 1f - Mathf.Exp(-9f * dt); Vector2 to = new Vector2(fa.x + Mathf.Sin(fy * Mathf.Deg2Rad) * 0.34f, fa.z + Mathf.Cos(fy * Mathf.Deg2Rad) * 0.34f), was = pos[i]; pos[i] = Vector2.Lerp(pos[i], to, e); vel[i] = (pos[i] - was) / Mathf.Max(0.001f, dt); dir[i] = Mathf.LerpAngle(dir[i], fy, e); continue; } }
                    float gas, st; if (i == mc && me) { gas = GInput.GetAxisRaw("Vertical"); st = GInput.GetAxisRaw("Horizontal"); }
                    else { turn[i] -= dt; if (turn[i] <= 0f) { turn[i] = Random.Range(0.5f, 1.8f); w = 0f; } int prey = me && i % 3 == 0 ? mc : (i * 5 + 1 + (int)(t * 0.2f)) % move.Count; Vector2 to = pos[prey] - pos[i]; float want = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg; st = Mathf.Clamp(Mathf.DeltaAngle(dir[i], want) / 40f, -1f, 1f); gas = prey == i ? 0f : turn[i] < 0.25f ? -0.6f : 0.85f; }
                    gas *= k; Vector2 f = new Vector2(Mathf.Sin(dir[i] * Mathf.Deg2Rad), Mathf.Cos(dir[i] * Mathf.Deg2Rad)); vel[i] += f * gas * 7.5f * dt; float sp = Vector2.Dot(vel[i], f); vel[i] = Vector2.Lerp(vel[i], f * sp, dt * 3f) * (1f - dt * 1.1f); dir[i] += st * 120f * Mathf.Clamp(Mathf.Abs(sp) / 1.5f, 0.25f * k, 1f) * dt * (sp < -0.3f ? -1f : 1f); pos[i] += vel[i] * dt;
                    for (int c = 0; c < 2; c++) { float lim = c == 0 ? 11.9f : 6.9f; if (Mathf.Abs(pos[i][c]) > lim) { Vector2 p = pos[i], v = vel[i]; p[c] = Mathf.Sign(p[c]) * lim; if (v[c] * p[c] > 0f) { if (i == mc && me && Mathf.Abs(v[c]) > 1.2f) Hit(Mathf.Abs(v[c])); v[c] *= -0.55f; } pos[i] = p; vel[i] = v; } }
                }
                for (int i = 0; i < move.Count; i++) for (int j = i + 1; j < move.Count; j++)
                { Vector2 d = pos[j] - pos[i]; float m = d.magnitude; if (m > 1.95f || m < 0.01f) continue; d /= m; pos[i] -= d * (1.95f - m) * 0.5f; pos[j] += d * (1.95f - m) * 0.5f; float r = Vector2.Dot(vel[i] - vel[j], d); if (r <= 0f) continue; vel[i] -= d * r * 0.95f; vel[j] += d * r * 0.95f; if (me && (i == mc || j == mc) && r > 0.8f) Hit(r); }
                for (int i = 0; i < move.Count; i++) { move[i].localPosition = new Vector3(pos[i].x, 0.27f, pos[i].y); move[i].localRotation = Quaternion.Euler(0f, dir[i], 0f); }
            }
            void Hit(float r) { AudioManager.I.PlaySfx2D(Sfx.Impact, Mathf.Clamp01(r * 0.16f), 0.8f); if (CameraRig.Main != null) CameraRig.Main.Shake(Mathf.Min(0.22f, r * 0.05f)); }

            public void Tick(float dt, Vector3 eye)
            {
                float d = (root.position - eye).magnitude; if (d > 320f && !me) return; if (NetSession.Playing && Time.time > evictAt) { evictAt = Time.time + 0.7f; for (int i = seats.Count - 1; i >= 0; i--) if (OnlineFun.Sits(Key(seats[i].at))) Evict(seats[i].at); }
                bool close = d < (near ? 95f : 80f); near = close; People(seats, close || me, n, 1); foreach (Rider r in seats) if (r.who != null) r.who.Live(dt, me);
                if (run) { t += dt; if (t >= len) Stop(); } else { wait -= dt; if (wait <= 0f && !want) Go(); }
                Pose(dt); PlayerController p = P; if (p == null) return;
                if (me && !run) { n.Line(s.ad + "   ·   " + Mathf.CeilToInt(Mathf.Max(0f, wait)) + " saniye sonra başlıyor" + (NetSession.Playing ? ", arkadaşın da binebilir" : "")); return; }
                if (me) { if (GInput.GetKeyDown(KeyCode.E) && t > 3f && t < len - 6f) { if (s.t == "carpisan" || s.t == "atli" || s.t == "cay") t = len - 6f; } return; }
                if (p.CurrentVehicle != null || p.FunSeat != null || Vector3.Distance(p.transform.position, gate) > 3.4f || GameManager.I.Hud == null) { want = false; return; }
                if (want && Pals) { want = false; Board(); return; }
                if (want) { GameManager.I.Hud.SetPrompt("Sıra sende, oyuncak duruyor…"); if (run && Left > 6f) t = Mathf.Max(t, len - 6f); if (!run) { want = false; Board(); } return; }
                GameManager.I.Hud.SetPrompt("[E]  " + s.ad + "  ·  $" + price); if (GInput.GetKeyDown(KeyCode.E) && GameManager.I.SpendMoney(price)) { AudioManager.I.PlaySfx2D(Sfx.Cash); want = true; }
            }
            void Evict(Transform at) { for (int i = seats.Count - 1; i >= 0; i--) if (seats[i].at == at) { if (seats[i].who != null) Destroy(seats[i].who.gameObject); seats.RemoveAt(i); } }
            public Transform NetSeat(string k) { int i; if (k.StartsWith("c")) return root; return int.TryParse(k, out i) && i >= 0 && i < mine.Count ? mine[i] : null; }
            public string NetKey(Transform seat, out Transform r) { r = null; if (!me || !mine.Contains(seat)) return null; r = s.t == "carpisan" ? root : seat; return Key(seat); }
            public string NetState() { return (run ? "1|" : "0|") + OnlineFun.F(t) + "|" + OnlineFun.F(wait) + "|" + OnlineFun.F(a % 360f) + "|" + OnlineFun.F(w); }
            public void NetApply(string[] q)
            {
                float nt = OnlineFun.N0(q[3]), na = OnlineFun.N0(q[5]), nw = OnlineFun.N0(q[6]); if (q[2] == "1") { if (!run) { if (nt > len - 4f) return; Go(); t = nt; a = na; w = nw; } else { if (t > len - 5f || nt > len - 5f) return; t = Mathf.Abs(t - nt) > 0.7f ? nt : Mathf.Lerp(t, nt, 0.3f); a += Mathf.DeltaAngle(a, na) * 0.3f; w = Mathf.Lerp(w, nw, 0.3f); } }
                else { if (run && t < len - 5f) { run = false; t = 0f; } if (!run) wait = OnlineFun.N0(q[4]); }
            }
            void Go() { run = true; t = 0f; w = 0f; if (s.t != "atli") a = s.t == "dolap" ? 0f : a; }
            public void Board()
            {
                Transform at = null; foreach (Transform m in mine) { bool used = NetSession.Playing && OnlineFun.Sits(Key(m)); foreach (Rider r in seats) if (r.at == m) used = true; if (used) continue; if (at == null || s.t == "dolap" && m.position.y < at.position.y || s.t != "carpisan" && s.t != "dolap" && (m.position - gate).sqrMagnitude < (at.position - gate).sqrMagnitude) at = m; } if (at == null) { at = mine[0]; if (NetSession.Playing) foreach (Transform m in mine) if (!OnlineFun.Sits(Key(m))) { at = m; break; } Evict(at); }
                bool pals = Pals; me = true; mc = mine.IndexOf(at); if (!NetSession.Playing) Go(); else if (!run) wait = pals ? Mathf.Max(wait, 3f) : 12f; bool big = s.t == "gondol" || s.t == "ranger" || s.t == "balerin"; Sit(at, s.t == "carpisan" ? move[mc] : root, s.t == "carpisan" ? 5.5f : s.t == "dolap" ? 40f : big ? 26f : s.t == "kule" ? 24f : 17f, s.t == "carpisan" ? 2.4f : s.t == "kule" ? 14f : s.t == "dolap" ? 20f : 7f, s.t == "carpisan" ? "W A S D  sür   ·   [E]  İn" : s.t == "atli" || s.t == "cay" ? "[E]  İn   ·   [V]  Kamera" : "[V]  Kamera"); if (s.t != "carpisan") AudioManager.I.PlaySfx2D(Sfx.Success, 0.5f);
            }
            void Stop() { run = false; t = 0f; wait = Random.Range(9f, 16f); if (me) { me = false; Leave(gate + root.forward * 1.5f + Vector3.up * 0.1f, root.eulerAngles.y); if (GameManager.I != null) { GameManager.I.Notify(s.ad + " bitti. Bir tur daha?", UITheme.Cyan); GameManager.I.AddXp(15); } } }
        }
        static void People(List<Rider> l, bool on, NomiNorth n, int perFrame)
        {
            int made = 0; foreach (Rider r in l) { if (on && r.who == null) { if (made++ >= perFrame) return; r.who = NomiInsan.Guest(r.at, r.pose, r.seed); if (r.who == null) return; } else if (!on && r.who != null) { Destroy(r.who.gameObject); r.who = null; } }
        }

        // ================================================================== the roller coaster
        class Coaster
        {
            readonly NomiNorth n; readonly List<Vector3> P0 = new List<Vector3>(), U = new List<Vector3>(); readonly List<float> S = new List<float>(); readonly System.Text.StringBuilder F = new System.Text.StringBuilder(); readonly List<int> from = new List<int>(); readonly List<string> name = new List<string>();
            readonly Transform[] cars = new Transform[5]; readonly List<Rider> riders = new List<Rider>(); readonly Transform[] mine = new Transform[20]; Transform body; const float Gap = 3.3f; float s, v, home, end, draw = -1f, ask = -1f, tour; int next, hint, screamAt; bool run, me, asked; string captain = "", choice = ""; bool boss; AudioSource wind, chain; public float Kmh { get { return v * 3.6f; } }
            int seat = 1; ulong capId = ulong.MaxValue; bool shown; readonly List<int> took = new List<int>(); float netS, netV, netDraw = -1f, quiet, evictAt; static bool Net { get { return NetSession.Playing; } } static bool Pals { get { return Net && OnlineFun.With("tren").Count > 0; } } static bool Follow { get { return Net && !OnlineFun.Leading("tren"); } }
            static readonly int[] SeatOrder = { 1, 0, 2, 3, 4, 5, 6, 7 };
            void Evict(int id) { for (int i = riders.Count - 1; i >= 0; i--) if (riders[i].at == mine[id]) { if (riders[i].who != null) Destroy(riders[i].who.gameObject); riders.RemoveAt(i); } }
            public Transform NetSeat(int k) { return k >= 0 && k < 20 ? mine[k] : null; }
            public string NetKey(Transform t, out Transform r) { r = null; int i = me ? System.Array.IndexOf(mine, t) : -1; if (i < 0) return null; r = t; return "tren/" + i; }
            void Draw() { List<ulong> l = Net ? OnlineFun.With("tren") : null; if (l != null && l.Count > 0) { l.Add(NetSession.I.MyId); capId = l[dice.Next(l.Count)]; boss = capId == NetSession.I.MyId; captain = boss ? "SEN" : OnlineFun.Name(capId); return; } boss = Qa ? QaBoss : dice.NextDouble() < 0.5; capId = boss && Net ? NetSession.I.MyId : ulong.MaxValue; captain = boss ? "SEN" : Names[dice.Next(Names.Length)]; }
            void ShowCap() { shown = true; n.Banner(boss ? "KAPTAN SENSİN!" : "KAPTAN: " + captain.ToUpper(new System.Globalization.CultureInfo("tr-TR")), boss ? "Yol ayrımlarında rayı sen seçeceksin" : "Rayları bu turda " + captain + " seçecek", 3f); AudioManager.I.PlaySfx2D(boss ? Sfx.Success : Sfx.Pickup); }
            public string NetState() { string l = ""; foreach (int k in took) l += (l.Length > 0 ? "," : "") + k; return OnlineFun.F(draw) + "|" + (run ? 1 : 0) + "|" + capId + "|" + (boss && Net ? OnlineFun.Name(NetSession.I.MyId) : captain).Replace('|', ' ') + "|" + OnlineFun.F(s) + "|" + OnlineFun.F(v) + "|" + l; }
            public void NetApply(string[] q)
            {
                if (Time.time < quiet) return; float nd = OnlineFun.N0(q[2]); ulong c; ulong.TryParse(q[4], out c); bool go = q[3] == "1", mine0 = c == NetSession.I.MyId; netDraw = nd;
                if (!go) { if (run) return; if (me && Mathf.Abs(draw - nd) > 0.5f) draw = nd; if (nd >= 11f && (!shown || c != capId)) { capId = c; boss = mine0 && me; captain = boss ? "SEN" : q[5]; if (me) ShowCap(); } return; }
                capId = c; boss = mine0 && me; captain = boss ? "SEN" : q[5]; netS = OnlineFun.N0(q[6]); netV = Mathf.Clamp(OnlineFun.N0(q[7]), 0f, 46f); if (!run) { run = true; v = Mathf.Max(2f, netV); s = home; if (me) AudioManager.I.PlaySfx2D(Sfx.Horn, 0.4f, 1.4f); }
                if (q[8].Length > 0) { string[] l = q[8].Split(','); for (int i = took.Count; i < l.Length && end < 0f && next <= 7; i++) Take((int)OnlineFun.N0(l[i])); }
            }
            public void NetPick(ulong from, int k, int at) { if (!Follow && run && from == capId && next == at && end < 0f) Take(k); }
            void Step(float dt)
            {
                float left = dt; while (left > 0f) { float q = Mathf.Min(left, 0.02f); left -= q; Move(q); }
                if (!Follow) return; netS += netV * dt; float e = netS - s; if (Mathf.Abs(e) > 25f) s = netS; else s += e * Mathf.Min(1f, dt * 1.5f); s = Mathf.Clamp(s, home, S[S.Count - 1] - 3.05f);
            }
            public Coaster(NomiNorth n)
            {
                this.n = n; for (int i = 0; i < 5; i++) { cars[i] = n.Part(i == 0 ? "kzm_lokomotif" : "kzm_vagon", n.transform, Vector3.zero); for (int k = 0; k < 4; k++) { mine[i * 4 + k] = Empty("koltuk", cars[i], new Vector3(k % 2 == 0 ? 0.38f : -0.38f, 0.32f - SeatDrop, k < 2 ? 0.62f : -0.72f), 0f); int id = i * 4 + k; if (id != seat && id % 7 != 6) riders.Add(new Rider { at = mine[id], pose = "bag", seed = 9100 + id * 17 }); } }
                body = Empty("tren_kamera", n.transform, Vector3.zero, 0f); wind = Noise(0.10f); chain = Noise(0.5f); Reset();
            }
            AudioSource Noise(float cut) { AudioSource q = n.gameObject.AddComponent<AudioSource>(); q.loop = true; q.spatialBlend = 0f; q.volume = 0f; q.playOnAwake = false; const int sr = 22050; float[] d = new float[sr * 3]; System.Random r = new System.Random(5); float a = 0f; for (int i = 0; i < d.Length; i++) { a += ((float)r.NextDouble() * 2f - 1f - a) * cut; float x = i / (float)sr; d[i] = cut < 0.3f ? a * 1.6f : a * Mathf.Exp(-Mathf.Repeat(x, 0.125f) * 70f) * 0.9f; } for (int i = 0; i < 2000; i++) d[i] = Mathf.Lerp(d[d.Length - 2000 + i], d[i], i / 2000f); q.clip = AudioClip.Create("tren" + cut, d.Length, 1, sr, false); q.clip.SetData(d, 0); return q; }
            void Add(int stage, int k)
            {
                Way w = n.data.ray[stage].sec[k]; from.Add(P0.Count); name.Add(w.ad); int skip = P0.Count > 0 ? 1 : 0;
                for (int i = skip; i * 6 + 5 < w.p.Length; i++) { Vector3 p = new Vector3(-w.p[i * 6], w.p[i * 6 + 2], -w.p[i * 6 + 1]), u = new Vector3(-w.p[i * 6 + 3], w.p[i * 6 + 5], -w.p[i * 6 + 4]); S.Add(P0.Count == 0 ? 0f : S[S.Count - 1] + Vector3.Distance(P0[P0.Count - 1], p)); P0.Add(p); U.Add(u); F.Append(i < w.f.Length ? w.f[i] : '.'); }
            }
            void Reset() { P0.Clear(); U.Clear(); S.Clear(); F.Length = 0; from.Clear(); name.Clear(); Add(7, 0); home = S[S.Count - 1] - 8f; Add(0, 0); next = 1; s = home; v = 0f; hint = 0; run = false; draw = ask = -1f; asked = false; end = -1f; screamAt = 0; took.Clear(); quiet = Time.time + 4f; netDraw = -1f; shown = false; Place(); }
            void At(float q, out Vector3 p, out Quaternion r, out char f)
            {
                int i = hint; while (i > 0 && S[i] > q) i--; while (i < S.Count - 2 && S[i + 1] < q) i++; hint = i; float k = Mathf.Clamp01((q - S[i]) / Mathf.Max(0.01f, S[i + 1] - S[i])); int a = Mathf.Max(0, i - 1), b = Mathf.Min(P0.Count - 1, i + 2);
                p = 0.5f * (2f * P0[i] + (P0[i + 1] - P0[a]) * k + (2f * P0[a] - 5f * P0[i] + 4f * P0[i + 1] - P0[b]) * k * k + (3f * P0[i] - P0[a] - 3f * P0[i + 1] + P0[b]) * k * k * k); Vector3 t0 = P0[i + 1] - P0[a], t1 = P0[b] - P0[i], u = Vector3.Slerp(U[i], U[i + 1], k); r = Quaternion.LookRotation(Vector3.Slerp(t0.normalized, t1.normalized, k), u); f = F[i];
            }
            float Slope { get { Vector3 p; Quaternion r; char f; At(s - 6f, out p, out r, out f); return (r * Vector3.forward).y; } }
            void Place()
            {
                for (int i = 0; i < 5; i++) { Vector3 p, p2; Quaternion r, r2; char f; At(s - 1f - i * Gap, out p, out r, out f); At(s + 1f - i * Gap, out p2, out r2, out f); cars[i].localPosition = (p + p2) * 0.5f; cars[i].localRotation = Quaternion.LookRotation(p2 - p, r * Vector3.up + r2 * Vector3.up); }
                body.localPosition = cars[1].localPosition; body.localRotation = cars[1].localRotation;
            }
            bool OnPlatform(PlayerController p) { Vector3 l = n.transform.InverseTransformPoint(p.transform.position); return l.x < -209f && l.x > -263f && Mathf.Abs(l.z + 1150f) < 7.2f && l.y > 3.6f && l.y < 8f; }
            public void QaBoard() { Board(); }
            void Board()
            {
                shown = false; seat = 1; if (Net) { foreach (int k in SeatOrder) if (!OnlineFun.Sits("tren/" + k)) { seat = k; break; } Evict(seat); }
                me = true; Sit(mine[seat], body, 11f, 3.4f, "[V]  Kamera"); draw = Pals && netDraw > 0f ? netDraw : 0f; AudioManager.I.PlaySfx2D(Sfx.Cash); tour = 0f; People(riders, true, n, 40);
            }
            public void Tick(float dt, Vector3 eye)
            {
                float d = (cars[2].position - eye).magnitude; People(riders, me || d < 90f, n, 1); if (me || d < 60f) foreach (Rider r in riders) if (r.who != null) r.who.Live(dt, me);
                PlayerController p = NomiNorth.P; GameManager g = GameManager.I; float D1 = Net ? 11f : 4f, D2 = Net ? 15f : 7f; if (Net && Time.time > evictAt) { evictAt = Time.time + 0.7f; for (int i = 0; i < 20; i++) if (OnlineFun.Sits("tren/" + i)) Evict(i); }
                if (!run)
                {
                    if (me)
                    {
                        if (p != null && draw > 0.4f) { p.RidePrompt = "[E]  Trenden in   ·   [V]  Kamera"; if (GInput.GetKeyDown(KeyCode.E)) { Off(false); return; } }
                        // the captain is drawn by lot
                        float b4 = draw; draw += dt; int k = (int)(draw * 14f * Mathf.Clamp(1.25f - draw * 0.22f, 0.35f, 1f)); if (draw < D1) { if (k != (int)(b4 * 14f * Mathf.Clamp(1.25f - b4 * 0.22f, 0.35f, 1f))) { captain = dice.Next(4) == 0 ? "SEN" : Pals ? OnlineFun.Name(OnlineFun.With("tren")[0]) : Names[dice.Next(Names.Length)]; AudioManager.I.PlaySfx2D(Sfx.Hover, 0.5f); } n.Banner(Net ? "KAPTAN ÇEKİLİŞİ  ·  " + Mathf.CeilToInt(D1 - draw) : "KAPTAN ÇEKİLİŞİ", captain, 0.2f); }
                        else if (captain.Length > 0 && b4 < D1) { if (!Follow) { Draw(); ShowCap(); } }
                        if (draw > D2 && !Follow) { run = true; v = 2f; AudioManager.I.PlaySfx2D(Sfx.Horn, 0.4f, 1.4f); }
                        return;
                    }
                    if (p != null && p.CurrentVehicle == null && p.FunSeat == null && g.Hud != null && OnPlatform(p)) { g.Hud.SetPrompt("[E]  SİS EJDERİ'ne bin  ·  $25"); if (GInput.GetKeyDown(KeyCode.E) && g.SpendMoney(25)) Board(); }
                    return;
                }
                if (!me) { if (Pals) { Step(dt); Place(); return; } Reset(); return; }
                if (p == null || p.FunSeat == null) { me = false; CameraRig.Ride(null, null, 0f, 0f); if (p != null) p.FunTilt = false; Reset(); return; }
                if (!ReplyPrompt.Open) { p.RidePrompt = "[E]  Trenden in   ·   [V]  Kamera"; if (tour > 1f && GInput.GetKeyDown(KeyCode.E)) { Off(true); return; } }
                tour += dt; Step(dt);
                Place(); Choose(); Vector3 c; Quaternion cr; char f; At(s, out c, out cr, out f); bool tun = f == 'T'; CameraRig.RideDist = tun ? 6f : 11f; CameraRig.RideUp = tun ? 1.2f : 3.4f;
                float vol = GameSettings.SfxVolume; if (!wind.isPlaying) { wind.Play(); chain.Play(); } wind.volume = Mathf.Clamp01((v - 6f) / 34f) * 0.75f * vol; wind.pitch = 0.7f + v * 0.02f; chain.volume = Mathf.Lerp(chain.volume, f == 'C' ? 0.5f * vol : 0f, dt * 5f);
                if (cr * Vector3.forward is Vector3 fw && fw.y < -0.62f && v > 16f && screamAt < (int)tour - 9) { screamAt = (int)tour; AudioManager.I.PlaySfx2D(Sfx.Scream, 0.75f, Random.Range(0.95f, 1.15f)); }
                if (v > 28f && CameraRig.Main != null) CameraRig.Main.Shake((v - 28f) * 0.006f);
                int st = 0; for (int i = 0; i < from.Count; i++) if (S[from[i]] <= s) st = i; n.Line("SİS EJDERİ   ·   " + Mathf.RoundToInt(Kmh) + " km/s   ·   Kaptan: " + captain + "   ·   " + (st == 0 ? "İlk tepe" : name[st]));
                if (end > 0f && s >= end - 0.25f) { wind.Stop(); chain.Stop(); me = false; Vector3 at = n.transform.TransformPoint(new Vector3(-240f, 4.9f, -1146.6f)); Leave(at, 0f); g.Notify("Tur bitti: " + (int)(tour / 60f) + " dk " + (int)(tour % 60f) + " sn. Bir daha farklı raylardan git!", UITheme.Cyan); g.AddXp(60); Reset(); }
            }
            /// <summary>Whoever has had enough gets out: back on the platform, the train returns empty.</summary>
            void Off(bool riding) { ReplyPrompt.Close(n); wind.Stop(); chain.Stop(); me = false; Leave(n.transform.TransformPoint(new Vector3(-240f, 4.9f, -1146.6f)), 0f); if (!riding) GameManager.I.AddMoney(25f); GameManager.I.Notify(riding ? "Trenden indin" : "Trenden indin, paran geri verildi", UITheme.Cyan); Reset(); }
            void Move(float dt)
            {
                Vector3 p; Quaternion r; char f; At(s - 6.6f, out p, out r, out f); char head; Vector3 q; At(s, out q, out r, out head); float sl = Slope;
                if (head == 'C' && sl > -0.05f) v = Mathf.MoveTowards(v, 9.5f, dt * (v > 9.5f ? 5f : 3f));
                else { v += (-9.81f * sl - 0.10f - 0.0011f * v * v) * dt; v = Mathf.Max(v, sl > 0.2f ? 11f : 12f * Mathf.Clamp01((s - home) / 12f + 0.15f)); }
                if (end > 0f) { float rem = end - s; if (rem < 120f) v = Mathf.Min(v, Mathf.Sqrt(2f * 2.6f * Mathf.Max(0.02f, rem)) + 0.15f); else if (head == 'B') v = Mathf.MoveTowards(v, 9f, dt * 9f); }
                v = Mathf.Min(v, 46f); s += v * dt; if (s > S[S.Count - 1] - 3f) { if (end < 0f) { if (Follow) s = S[S.Count - 1] - 3.05f; else Take(dice.Next(n.data.ray[next].sec.Length)); } }
            }
            void Take(int k) { if (end > 0f) return; Stage st = n.data.ray[next]; k = Mathf.Clamp(k, 0, st.sec.Length - 1); took.Add(k); if (Net) OnlineFun.Kick(); Add(next, k); choice = st.sec[k].ad; asked = false; ask = -1f; if (next == 7) { end = S[S.Count - 1] - 8f; Add(0, 0); next = 99; } else next++; if (st.sec.Length > 1 && me) n.Banner(boss ? "SEÇTİN" : captain.ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " SEÇTİ", choice, 2.2f); }
            void Choose()
            {
                if (end > 0f || next > 7 || Follow && !boss) return; float rem = S[S.Count - 1] - s; Stage st = n.data.ray[next]; if (st.sec.Length == 1) { if (rem < 90f && !Follow) Take(0); return; }
                if (rem > Mathf.Max(75f, v * 3.6f)) return;
                if (boss && !asked) { asked = true; n.Banner("YOL AYRIMI: " + st.ad, "Kaptan, rayı seç!", 6f); int at = next; ReplyPrompt.Offer(n, st.sec[0].ad, st.sec[1].ad, st.sec.Length > 2 ? st.sec[2].ad : null, k => { if (next != at) return; if (Follow) OnlineFun.Pick(k, at); else Take(k); }, 8f); AudioManager.I.PlaySfx2D(Sfx.Pickup); if (Qa) n.StartCoroutine(n.QaPick(QaChoice)); }
                else if (!boss && Net && OnlineFun.With("tren").Contains(capId)) { if (!asked) { asked = true; n.Banner("YOL AYRIMI: " + st.ad, captain + " seçiyor…", 3f); } }
                else if (!boss) { if (ask < 0f) { ask = 1.3f; n.Banner("YOL AYRIMI: " + st.ad, captain + " seçiyor…", 1.4f); } ask -= Time.deltaTime; if (ask <= 0f && ask > -5f) Take(dice.Next(st.sec.Length)); }
            }
        }
        // ---- the same ride for friends online
        static Ride NetOf(string key) { int i, z = key.IndexOf('/'); string k = z < 0 ? key : key.Substring(0, z); return I != null && k.StartsWith("bin:") && int.TryParse(k.Substring(4), out i) && i >= 0 && i < I.rides.Count ? I.rides[i] : null; }
        public static Transform NetRide(string key) { int k; if (I == null) return null; if (key.StartsWith("tren/")) return I.coaster != null && int.TryParse(key.Substring(5), out k) ? I.coaster.NetSeat(k) : null; Ride r = NetOf(key); int z = key.IndexOf('/'); return r != null && z > 0 ? r.NetSeat(key.Substring(z + 1)) : null; }
        public static string NetRideKey(Transform seat, out Transform root) { root = null; if (I == null) return null; string k = I.coaster != null ? I.coaster.NetKey(seat, out root) : null; if (k != null) return k; foreach (Ride r in I.rides) { k = r.NetKey(seat, out root); if (k != null) return k; } return null; }
        public static string NetState(string key) { if (I == null) return null; if (key == "tren") return I.coaster != null ? I.coaster.NetState() : null; Ride r = NetOf(key); return r != null ? r.NetState() : null; }
        public static void NetApply(string key, string[] q, ulong from) { if (I == null) return; if (key == "tren") { if (I.coaster != null && q.Length > 8) I.coaster.NetApply(q); return; } Ride r = NetOf(key); if (r != null && q.Length > 6) r.NetApply(q); }
        public static void NetPick(ulong from, int k, int at) { if (I != null && I.coaster != null) I.coaster.NetPick(from, k, at); }
        public static string QaNet() { return I != null && I.coaster != null ? I.coaster.NetState() : "-"; }
        public static bool Qa, QaBoss = true; public static int QaChoice = 0;
        IEnumerator QaPick(int k) { yield return new WaitForSecondsRealtime(2f); ReplyPrompt.QaPick(k); }
        public void QaRide(string t) { Qa = true; if (t == "tren") { coaster.QaBoard(); return; } foreach (Ride r in rides) if (r.s.t == t) { r.Board(); return; } }

        // ================================================================== shops, stalls, stairs, machines
        Mark till; float gameT = -1f, gameSpeed, gameZone; int gameTry, gameHit; Mark game;
        static readonly Dictionary<string, ShopKind> Kinds = new Dictionary<string, ShopKind> { { "giyim", ShopKind.Clothing }, { "ayak", ShopKind.Clothing }, { "spor", ShopKind.Clothing }, { "elekt", ShopKind.Tech }, { "kitap", ShopKind.Library }, { "oyuncak", ShopKind.Market }, { "ev", ShopKind.Market }, { "kuyum", ShopKind.Jeweler }, { "kahve", ShopKind.Cafe }, { "eczane", ShopKind.Pharmacy }, { "market", ShopKind.Market }, { "hastane", ShopKind.Hospital }, { "yemek", ShopKind.Restaurant } };
        void Tills(PlayerController p)
        {
            GameManager g = GameManager.I; if (game != null) { Booth(p, g); return; } if (p.CurrentVehicle != null || p.FunSeat != null || g.Hud == null || g.IsModalOpen) return;
            Vector3 me = p.transform.position; till = null; float best = 2.6f; foreach (Mark m in data.kasa) { if (m.tip == "checkin" || Mathf.Abs(m.A.y - me.y) > 1.6f) continue; float d = Flat(m.A, me); if (d < best + m.w * 0.2f) { best = d; till = m; } } if (till == null) return;
            bool play = till.tip == "stant_balon" || till.tip == "stant_halka" || till.tip == "stant_ordek" || till.tip == "stant_oyuncak", food = !play && till.tip.StartsWith("stant");
            g.Hud.SetPrompt("[E]  " + till.ad + (play ? "  ·  oyna  $5" : food ? "  ·  al  $6" : "")); if (!GInput.GetKeyDown(KeyCode.E)) return;
            if (play) { if (!g.SpendMoney(5)) return; game = till; gameT = 0f; gameTry = 3; gameHit = 0; gameSpeed = 0.85f; gameZone = Random.Range(0.2f, 0.8f); AudioManager.I.PlaySfx2D(Sfx.Cash); }
            else if (food) { if (!g.SpendMoney(6)) return; AudioManager.I.PlaySfx2D(Sfx.Cash); g.HealPlayer(12); g.Notify("Afiyet olsun!  " + till.ad, UITheme.Good); }
            else { ShopKind k; if (!Kinds.TryGetValue(till.tip, out k)) k = ShopKind.Market; if (till.tip == "yemek" && till.ad.Contains("PİZZA")) k = ShopKind.Pizza; g.Shop.Open(new ShopInstance { kind = k, name = till.ad, zone = "NOMI City", center = till.A, entrance = till.A }); }
        }
        /// <summary>The games of the stalls: stop the running mark in the green field, three tries.</summary>
        void Booth(PlayerController p, GameManager g)
        {
            if (Vector3.Distance(p.transform.position, game.A) > 5f) { game = null; return; } gameT += Time.deltaTime * gameSpeed; g.Hud.SetPrompt("[E]  Durdur  ·  kalan hak: " + gameTry); if (!GInput.GetKeyDown(KeyCode.E)) return;
            bool hit = Mathf.Abs(Mathf.PingPong(gameT, 1f) - gameZone) < 0.075f; if (hit) gameHit++; AudioManager.I.PlaySfx2D(hit ? game.tip == "stant_balon" ? Sfx.GunPistol : Sfx.Pickup : Sfx.Fail, 0.5f, hit ? 1.6f : 1f); gameTry--; gameZone = Random.Range(0.15f, 0.85f); gameSpeed += 0.25f; if (gameTry > 0) return;
            game = null; if (gameHit == 3) { g.AddMoney(60f); g.Notify("3'te 3! Büyük peluş ayı senin, satıcı $60 verip geri aldı.", UITheme.Good); AudioManager.I.PlaySfx2D(Sfx.Success); } else if (gameHit == 2) { g.AddMoney(12f); g.Notify("2 isabet! Küçük ödül: $12", UITheme.Good); } else g.Notify(gameHit == 1 ? "1 isabet, ödül yok. Bir daha dene!" : "Hiç tutturamadın kanka.", UITheme.Amber);
        }
        Transform steps; Transform[] step; Material stepMat; CharacterController body; PlayerController bodyOf;
        void Stairs(PlayerController p, Vector3 eye, float dt)
        {
            Vector3 me = p.transform.position; if (bodyOf != p) { bodyOf = p; body = p.GetComponent<CharacterController>(); }
            foreach (Mark m in data.yuruyen)
            {
                Vector3 d = m.B - m.A, f = d; f.y = 0f; float len = f.magnitude; f /= len; Vector3 l = me - m.A; float u = l.x * f.x + l.z * f.z, side = Mathf.Abs(l.x * f.z - l.z * f.x), h = m.A.y + d.y * Mathf.Clamp01(u / len);
                if (u > -0.2f && u < len + 0.2f && side < m.w * 0.62f && me.y > h - 0.5f && me.y < h + 0.7f && p.CurrentVehicle == null && body != null && body.enabled && p.FunSeat == null) body.Move(d.normalized * (0.85f * dt) + (d.y < 0f ? Vector3.down * 0.02f : Vector3.zero));
                bool show = (m.A - eye).sqrMagnitude < 60f * 60f; if (m.parts == null) { if (!show) continue; int c = Mathf.CeilToInt(d.magnitude / 0.46f); m.parts = new Transform[c]; Transform src = parts.Find("kzm_basamak"); for (int i = 0; i < c; i++) { if (src != null) { m.parts[i] = Instantiate(src.gameObject, transform).transform; m.parts[i].gameObject.SetActive(true); } } }
                for (int i = 0; i < m.parts.Length; i++) { Transform q = m.parts[i]; if (q == null) continue; if (q.gameObject.activeSelf != show) q.gameObject.SetActive(show); if (!show) continue; float k = Mathf.Repeat(i / (float)m.parts.Length + Time.time * 0.85f / d.magnitude, 1f); q.position = m.A + d * k; q.rotation = Quaternion.LookRotation(d.y > 0f ? f : -f); }
            }
        }
        void Machines(Vector3 eye, float dt)
        {
            float t = Time.time; if (data.bant.Length == 0 || (data.bant[0].A - eye).sqrMagnitude > 160f * 160f) return;
            foreach (Mark m in data.bant) { if (m.parts == null) { m.parts = new Transform[13]; for (int i = 0; i < 13; i++) m.parts[i] = Part("kzm_kutu", transform, Vector3.zero, Random.Range(-14f, 14f)); } for (int i = 0; i < 13; i++) m.parts[i].position = Vector3.Lerp(m.A, m.B, Mathf.Repeat(i / 13f + t * 0.012f, 1f)); }
            for (int j = 0; j < data.pres.Length; j++) { Mark m = data.pres[j]; if (m.parts == null) m.parts = new[] { Part("kzm_pres", transform, transform.InverseTransformPoint(m.A), 0f) }; float u = Mathf.Repeat(t * 0.32f + j * 0.37f, 1f); m.parts[0].position = m.A + Vector3.down * (u < 0.12f ? u / 0.12f : u < 0.25f ? 1f : u < 0.7f ? 1f - (u - 0.25f) / 0.45f : 0f) * 0.75f; }
            for (int j = 0; j < data.robot.Length; j++) { Mark m = data.robot[j]; if (m.parts == null) { Vector3 at = transform.InverseTransformPoint(m.A), f = m.b != null ? V(m.b) : Vector3.forward; f.y = 0f; Part("kzm_robot_t", transform, at); Transform k = Part("kzm_robot_k", transform, at + Vector3.up * 0.95f), o = Part("kzm_robot_o", k, Vector3.up * 1.6f); m.parts = new[] { k, o }; m.w = Quaternion.LookRotation(f).eulerAngles.y; } float u = t * 0.9f + j * 1.3f; m.parts[0].localRotation = Quaternion.Euler(0f, m.w + Mathf.Sin(u) * 80f, 0f) * Quaternion.Euler(12f + 14f * Mathf.Sin(u * 2f), 0f, 0f); m.parts[1].localRotation = Quaternion.Euler(10f + 26f * Mathf.Sin(u * 2f + 0.6f), 0f, 0f); }
        }
        /// <summary>Ceiling lamps next to the camera inside the big buildings (map metres: x0, y0, x1, y1, floor height, floors).</summary>
        static readonly float[,] Houses = { { -159f, 792f, -11f, 872f, 5.6f, 3f }, { -130f, 1146f, -40f, 1178f, 4f, 3f }, { -399f, 776f, -301f, 824f, 9f, 1f }, { -110f, 1358f, 190f, 1418f, 5.6f, 2f } };
        void Inside(Vector3 eye)
        {
            Vector3 l = transform.InverseTransformPoint(eye); float x = -l.x, y = -l.z; int h = -1; for (int i = 0; i < Houses.GetLength(0); i++) if (x > Houses[i, 0] && x < Houses[i, 2] && y > Houses[i, 1] && y < Houses[i, 3] && l.y < Houses[i, 4] * Houses[i, 5] + 1f) h = i;
            if (h < 0) { foreach (Light q in glow) q.enabled = false; return; }
            while (glow.Count < 12) { GameObject g = new GameObject("IcIsik"); g.transform.SetParent(transform, false); Light q = g.AddComponent<Light>(); q.type = LightType.Point; q.range = 30f; q.shadows = LightShadows.None; q.color = new Color(1f, 0.93f, 0.82f); glow.Add(q); }
            float fh = Houses[h, 4], y0 = Mathf.Floor(Mathf.Max(0f, l.y) / fh) * fh + fh * 0.55f, step = 15f; int gx = Mathf.FloorToInt(x / step - 1f), gy = Mathf.FloorToInt(y / step - 0.5f), n = 0; float power = Mathf.Lerp(13f, 26f, NomiCity.I != null ? NomiCity.I.Night : 0f);
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) { float px = (gx + i + 0.5f) * step, py = (gy + j + 0.5f) * step; bool on = px > Houses[h, 0] && px < Houses[h, 2] && py > Houses[h, 1] && py < Houses[h, 3]; Light q = glow[n++]; q.enabled = on; if (on) { q.transform.localPosition = new Vector3(-px, y0, -py); q.intensity = power; } }
        }

        void Update()
        {
            if (NomiCity.On) NomiCity.StopTick(); if (data == null || !NomiCity.On || GameManager.I == null) return; PlayerController p = P; if (p == null) return; float dt = Time.deltaTime; if (dt <= 0f) return; Camera c = Camera.main; Vector3 eye = c != null ? c.transform.position : p.transform.position;
            if (p.transform.position.z > NomiCity.Offset.z - 560f && eye.z > NomiCity.Offset.z - 560f && !Riding) { foreach (Light q in glow) q.enabled = false; return; }
            foreach (Ride r in rides) r.Tick(dt, eye); if (coaster != null) coaster.Tick(dt, eye); Tills(p); Stairs(p, eye, dt); Machines(eye, dt); Inside(eye); Music(eye);
        }
        /// <summary>A little waltz of our own for the merry-go-round, like a barrel organ.</summary>
        AudioSource organ; void Music(Vector3 eye)
        {
            if (organ == null)
            {
                Ride at = rides.Find(q => q.s.t == "atli"); if (at == null) return; GameObject g = new GameObject("LunaparkOrgu"); g.transform.SetParent(transform, false); g.transform.position = at.gate + Vector3.up * 4f; organ = g.AddComponent<AudioSource>(); organ.spatialBlend = 1f; organ.minDistance = 14f; organ.maxDistance = 190f; organ.rolloffMode = AudioRolloffMode.Linear; organ.loop = true; organ.dopplerLevel = 0f;
                int[] tune = { 7, 12, 16, 14, 12, 11, 9, 12, 17, 16, 14, 12, 11, 14, 19, 17, 16, 14, 16, 12, 9, 7, 7, 7, 9, 14, 17, 16, 14, 12, 11, 7, 11, 14, 17, 16, 16, 19, 24, 23, 21, 19, 17, 14, 11, 12, 12, 12 }, bass = { 0, 0, 5, 5, 7, 7, 0, 0, 2, 2, 7, 7, 0, 0, 7, 0 }; const int sr = 22050; float beat = 0.36f; float[] d = new float[(int)(sr * beat * tune.Length)]; System.Func<float, float> hz = k => 261.63f * Mathf.Pow(2f, k / 12f);
                for (int i = 0; i < d.Length; i++) { float x = i / (float)sr, b = x / beat; int k = (int)b % tune.Length; float u = b - (int)b, e = Mathf.Clamp01(u * 30f) * Mathf.Clamp01((1f - u) * 6f), f = hz(tune[k]) * (1f + 0.004f * Mathf.Sin(x * 36f)), y = 0f; for (int h = 1; h < 6; h++) y += Mathf.Sin(2f * Mathf.PI * f * h * x) / (h * 1.4f); float r = bass[k / 3 % 16] - 12, m = k % 3 == 0 ? Mathf.Sin(2f * Mathf.PI * hz(r) * x) * 1.1f : (Mathf.Sin(2f * Mathf.PI * hz(r + 16) * x) + Mathf.Sin(2f * Mathf.PI * hz(r + 19) * x)) * 0.35f; d[i] = (y * 0.16f + m * 0.14f) * e; }
                organ.clip = AudioClip.Create("lunapark valsi", d.Length, 1, sr, false); organ.clip.SetData(d, 0); organ.Play();
            }
            organ.volume = 0.5f * GameSettings.SfxVolume;
        }

        // ================================================================== signs on the screen
        string big = "", small = "", line = ""; float bigTill, lineTill; GUIStyle sBig, sSmall, sLine; static Texture2D dark, green, white;
        void Banner(string a, string b, float sec) { big = a; small = b; bigTill = Time.unscaledTime + sec; }
        void Line(string a) { line = a; lineTill = Time.unscaledTime + 0.3f; }
        static Texture2D Tex(Color c) { Texture2D t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
        void OnGUI()
        {
            float now = Time.unscaledTime; if (Event.current.type != EventType.Repaint || now > bigTill && now > lineTill && game == null) return; UITheme.GuiFont(); if (dark == null) { dark = Tex(new Color(0.03f, 0.05f, 0.10f, 0.80f)); green = Tex(new Color(0.2f, 0.85f, 0.45f, 1f)); white = Tex(Color.white); }
            if (sBig == null) { sBig = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; sSmall = new GUIStyle(sBig); sLine = new GUIStyle(sBig); sLine.normal.background = dark; sBig.normal.textColor = new Color(1f, 0.82f, 0.25f); sSmall.normal.textColor = sLine.normal.textColor = Color.white; }
            float W = Screen.width, H = Screen.height; sBig.fontSize = (int)(H * 0.052f); sSmall.fontSize = (int)(H * 0.034f); sLine.fontSize = (int)(H * 0.022f);
            if (now < lineTill) GUI.Label(new Rect(W * 0.5f - H * 0.52f, H * 0.075f, H * 1.04f, H * 0.045f), line, sLine);
            if (now < bigTill) { GUI.DrawTexture(new Rect(W * 0.5f - H * 0.48f, H * 0.17f, H * 0.96f, H * 0.15f), dark); GUI.Label(new Rect(0f, H * 0.18f, W, H * 0.07f), big, sBig); GUI.Label(new Rect(0f, H * 0.25f, W, H * 0.055f), small, sSmall); }
            if (game != null) { float w = H * 0.7f, x = W * 0.5f - w * 0.5f, y = H * 0.62f, h = H * 0.035f; GUI.DrawTexture(new Rect(x - 6f, y - 6f, w + 12f, h + 12f), dark); GUI.DrawTexture(new Rect(x + w * (gameZone - 0.075f), y, w * 0.15f, h), green); GUI.DrawTexture(new Rect(x + w * Mathf.PingPong(gameT, 1f) - 3f, y - 5f, 6f, h + 10f), white); GUI.Label(new Rect(0f, y - H * 0.07f, W, H * 0.05f), game.ad + "   ·   isabet: " + gameHit, sSmall); }
        }
    }
}
