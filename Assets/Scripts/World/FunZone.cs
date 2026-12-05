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
