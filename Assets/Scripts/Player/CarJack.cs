using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Getting into a car as an animated sequence: the player walks to the driver's door, the door swings open and,
    /// if somebody is driving, the player drags them out and throws them on the road before climbing in and pulling the door shut.
    /// </summary>
    public class CarJack : MonoBehaviour
    {
        public bool Busy { get; private set; }

        private PlayerController pl;

        /// <summary>Cars and trucks have doors; bikes, boats and the tank are entered directly.</summary>
        static readonly bool LeaveQa = System.Environment.CommandLine.Contains("-vcKapi");
        public static bool HasDoor(Vehicle v)
        {
            if (v == null || v.def == null) return false;
            if (v.def.boat || v.def.cls == VehicleClass.Bike || v.isTank || v.def.id == "tank" || v.def.id == "kart" || v.air != null) return false;
            return true;
        }

        /// <summary>No doors, but one still climbs on (or in) visibly.</summary>
        public static bool ClimbsOn(Vehicle v) { return v != null && v.def != null && !v.def.boat && v.air == null && (v.def.cls == VehicleClass.Bike || v.def.id == "kart" && v.body != null && v.body.HasSeat); }

        public void Begin(PlayerController p, Vehicle v)
        {
            if (Busy || p == null || v == null) return;
            pl = p;
            StartCoroutine(Run(v));
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        static void L(string s, Vehicle v) { Debug.Log("[CarJack] " + s + " t=" + Time.time.ToString("0.00") + " carSpeed=" + (v != null ? v.SpeedKmh.ToString("0") : "-")); }

        IEnumerator Run(Vehicle v)
        {
            Busy = true;
            bool door0 = HasDoor(v), occupied = v.driver == null && !v.missionTarget && (v.crew != null ? v.crew.HasDriver : v.isAI && door0);
            L("start occupied=" + occupied, v);
            pl.SetScripted(true);
            v.hold = true;
            if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("");

            Transform vt = v.transform;
            float w = v.def.width, l = v.def.length, h = v.def.height;
            Transform pt = pl.transform;
            CharacterRig avatar = pl.Avatar;
            float groundY = pt.position.y;

            // 1) walk to the driver's door — 5.0: round the car's corners instead of straight through the body
            {
                Vector3 lp = vt.InverseTransformPoint(pt.position);
                Vector3 doorL = vt.InverseTransformPoint(DoorSpot(vt, w, l, groundY));
                float sx = w * 0.5f + 0.7f, sz = l * 0.5f + 0.7f;
                var path = new System.Collections.Generic.List<Vector3>();
                bool blocked = Mathf.Sign(lp.x) != Mathf.Sign(doorL.x) && Mathf.Abs(lp.z) < sz;
                if (blocked)
                {
                    float zc = Mathf.Sign(lp.z == 0f ? 1f : lp.z) * sz;
                    if (Mathf.Abs(lp.x) > w * 0.5f) path.Add(new Vector3(Mathf.Sign(lp.x) * sx, 0f, zc));
                    path.Add(new Vector3(Mathf.Sign(doorL.x) * sx, 0f, zc));
                }
                foreach (Vector3 wp in path)
                {
                    float guard = 0f;
                    while (guard < 2.5f)
                    {
                        if (v == null) { Abort(); yield break; }
                        guard += Time.deltaTime;
                        Vector3 target = vt.TransformPoint(wp); target.y = groundY;
                        Vector3 d = target - pt.position; d.y = 0f;
                        if (d.magnitude < 0.15f) break;
                        pt.position += d.normalized * Mathf.Min(d.magnitude, 3.6f * Time.deltaTime);
                        pt.rotation = Quaternion.LookRotation(d.normalized);
                        if (avatar != null) avatar.anim.SetMove(3.6f, true, false, false);
                        yield return null;
                    }
                }
            }
            float t = 0f;
            Vector3 from = pt.position;
            float dur = Mathf.Clamp(Vector3.Distance(from, DoorSpot(vt, w, l, groundY)) / 3.6f, 0.25f, 1.1f);
            while (t < dur)
            {
                if (v == null) { Abort(); yield break; }
                t += Time.deltaTime;
                Vector3 target = DoorSpot(vt, w, l, groundY);
                pt.position = Vector3.Lerp(from, target, Smooth(t / dur));
                FaceCar(pt, vt);
                if (avatar != null) avatar.anim.SetMove(3.6f, true, false, false);
                yield return null;
            }
            if (avatar != null) avatar.anim.SetMove(0f, true, false, false);

            // 2) the door opens
            L("at door", v);
            if (pl.Combat != null) pl.Combat.SetVisible(false);
            if (v.rider != null) { v.ThrowRider(); yield return new WaitForSeconds(0.45f); if (v == null) { Abort(); yield break; } }
            Transform door = door0 ? BuildDoor(v) : null; float a0 = v.body != null ? v.body.DoorAngle : 0f; if (v.body != null) v.body.TakeDoor(); if (v.body != null && v.body.DoorGone) door0 = false;
            if (door0 && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, vt.position, 0.8f);
            for (t = door0 ? 0f : 1f; t < 0.4f; t += Time.deltaTime)
            {
                if (v == null) { Abort(); yield break; }
                pt.position = DoorSpot(vt, w, l, groundY);
                FaceCar(pt, vt);
                if (door != null) door.localRotation = Quaternion.Euler(0f, Mathf.Max(a0, 74f * Smooth(t / 0.4f)), 0f);
                yield return null;
            }
            if (door != null) door.localRotation = Quaternion.Euler(0f, 74f, 0f);

            // 3) whoever is driving gets dragged out and thrown on the pavement
            if (occupied)
            {
                Vector3 seat = vt.position - vt.right * (w * 0.25f) + Vector3.up * 0.1f;
                if (v.crew != null) v.crew.DragOutDriver();
                else
                {
                    bool copCar = v.def != null && v.def.siren && v.def.id != "ambulance" && v.def.id != "firetruck";
                    CharacterStyle style = CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 99999)), false, copCar);
                    GameObject vg = new GameObject("CarVictim");
                    CarVictim victim = vg.AddComponent<CarVictim>();
                    Vector3 land = vt.position - vt.right * (w * 0.5f + 1.9f) - vt.forward * 0.3f;
                    RaycastHit gh;
                    if (Physics.Raycast(land + Vector3.up * 3f, Vector3.down, out gh, 8f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) land.y = gh.point.y + 0.04f;
                    victim.Init(style, seat, land, -vt.right);
                }

                if (avatar != null) avatar.anim.PlayGesture(CharacterAnimator.Gesture.Shove, 0.8f);
                if (GameManager.I != null) GameManager.I.Notify("Sürücüyü dışarı çektin!", UITheme.Amber);
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Scream, seat + Vector3.up, 0.8f, Random.Range(0.9f, 1.15f));
                for (t = 0f; t < 0.75f; t += Time.deltaTime)
                {
                    if (v == null) { Abort(); yield break; }
                    pt.position = DoorSpot(vt, w, l, groundY);
                    FaceCar(pt, vt);
                    yield return null;
                }
            }

            // 4) climb in, close the door
            bool bike = v.def.cls == VehicleClass.Bike, shown = avatar != null && (bike || v.body != null && v.body.HasSeat);
            from = pt.position;
            if (shown)
            {
                // turns round, swings a leg in and sits down: ends exactly in the pose the driver keeps while driving
                Transform at = avatar.transform; Vector3 stand = at.position; Quaternion turn = at.rotation; float size = bike ? 1f : v.body.SeatScale, dur2 = bike ? 0.62f : 0.8f;
                for (t = 0f; t < dur2; t += Time.deltaTime)
                {
                    if (v == null) { Abort(); yield break; }
                    float k = t / dur2; pt.position = Vector3.Lerp(from, vt.position - vt.right * (w * 0.25f) + Vector3.up * (groundY - vt.position.y), Smooth(k));
                    avatar.anim.SetMove(0f, true, false, false); if (k > (bike ? 0.35f : 0.3f)) avatar.anim.SetSeated(true, bike ? 26f : 8f);
                    Sit(avatar, v, bike, size, stand, turn, Smooth(k), bike ? 0.34f : 0.05f); yield return null;
                }
                if (v == null) { Abort(); yield break; }
                // in a hurry the door sometimes stays open: it slams shut by itself when the car shoots forward
                bool hurry = door0 && door != null && v.body != null && v.body.DoorL == door && Random.value < (LeaveQa ? 1f : GameManager.I != null && GameManager.I.Wanted > 0 ? 0.45f : 0.12f); if (hurry) { v.body.LeaveDoor(74f); door0 = false; door = null; }
                for (t = 0f; t < (door0 ? 0.32f : 0f); t += Time.deltaTime)
                {
                    if (v == null) { Abort(); yield break; }
                    Sit(avatar, v, bike, size, stand, turn, 1f, 0f);
                    if (door != null) door.localRotation = Quaternion.Euler(0f, 74f * (1f - Smooth(t / 0.32f)), 0f);
                    yield return null;
                }
            }
            else
            {
                for (t = 0f; t < 0.35f; t += Time.deltaTime)
                {
                    if (v == null) { Abort(); yield break; }
                    pt.position = Vector3.Lerp(from, vt.position - vt.right * (w * 0.25f) - vt.forward * (l * 0.02f) + Vector3.up * (groundY - vt.position.y), Smooth(t / 0.35f));
                    if (avatar != null) avatar.anim.SetMove(1.5f, true, false, false);
                    yield return null;
                }
                if (avatar != null) avatar.gameObject.SetActive(false);
                for (t = 0f; t < 0.3f; t += Time.deltaTime)
                {
                    if (v == null) { Abort(); yield break; }
                    if (door != null) door.localRotation = Quaternion.Euler(0f, 74f * (1f - Smooth(t / 0.3f)), 0f);
                    yield return null;
                }
            }
            if (door != null) { if (door.name == "DriverDoor") Destroy(door.gameObject); else door.localRotation = Quaternion.identity; }
            if (door0 && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, vt.position, 0.9f);

            if (avatar != null) avatar.gameObject.SetActive(true);   // EnterVehicle hides it again
            L("entering", v);
            v.hold = false;
            pl.SetScripted(false);
            Busy = false;
            pl.EnterVehicle(v);
        }

        void Abort()
        {
            if (pl != null) { pl.SetScripted(false); pl.StandUp(); }
            Busy = false;
        }

        /// <summary>Somewhere between standing at `stand` (k 0) and sitting in the driver's seat (k 1).</summary>
        static void Sit(CharacterRig a, Vehicle v, bool bike, float size, Vector3 stand, Quaternion turn, float k, float arc)
        {
            Quaternion q = bike ? v.transform.rotation : v.body.SeatRotation; Vector3 hip = bike ? v.transform.TransformPoint(v.BikeSeat) + q * Vector3.up * 0.98f : v.body.Seat;
            float s = Mathf.Lerp(1f, size, k); Transform t = a.transform; t.localScale = Vector3.one * s; t.rotation = Quaternion.Slerp(turn, q, Mathf.Clamp01(k * 1.35f));
            t.position = Vector3.Lerp(stand + Vector3.up * 0.98f, hip, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * arc) - t.up * (0.98f * s);
        }

        /// <summary>The same the other way round. The player already stands outside (so nothing can go wrong); only the body is still climbing out.</summary>
        public void BeginExit(PlayerController p, Vehicle v)
        {
            if (Busy || p == null || v == null || p.Avatar == null) return;
            pl = p; StartCoroutine(GetOut(v));
        }

        IEnumerator GetOut(Vehicle v)
        {
            Busy = true; pl.SetScripted(true);
            bool bike = v.def.cls == VehicleClass.Bike; CharacterRig a = pl.Avatar; float size = bike ? 1f : v.body.SeatScale, t; Transform door = !bike && HasDoor(v) && !v.body.DoorGone ? v.body.DoorL : null; if (door != null) v.body.TakeDoor();
            if (pl.Combat != null) pl.Combat.SetVisible(false);
            a.gameObject.SetActive(true); a.anim.SetMove(0f, true, false, false); a.anim.SetSeated(true, bike ? 26f : 8f);
            float o = door != null ? 0.3f : 0f, dur = bike ? 0.6f : 0.75f;
            for (t = 0f; t < o + dur; t += Time.deltaTime)
            {
                if (v == null || !v.IsAlive || pl.CurrentVehicle != null || GameManager.I != null && GameManager.I.Phase == GamePhase.Dead) break;
                float k = Mathf.Clamp01((t - o) / dur); if (door != null) door.localRotation = Quaternion.Euler(0f, 74f * Smooth(t / o), 0f);
                if (k > 0.45f) a.anim.SetSeated(false);
                Sit(a, v, bike, size, pl.transform.position, pl.transform.rotation, 1f - Smooth(k), bike ? 0.3f : 0.04f); yield return null;
            }
            if (pl.CurrentVehicle == null) { pl.StandUp(); pl.SetScripted(false); }
            if (door != null && v != null && v.body != null && Random.value < (LeaveQa ? 1f : GameManager.I != null && GameManager.I.Wanted > 0 ? 0.75f : 0.22f)) { v.body.LeaveDoor(74f); door = null; }
            for (t = 0f; door != null && t < 0.3f; t += Time.deltaTime) { door.localRotation = Quaternion.Euler(0f, 74f * (1f - Smooth(t / 0.3f)), 0f); yield return null; }
            if (door != null) { door.localRotation = Quaternion.identity; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, door.position, 0.8f); }
            Busy = false;
        }

        static Vector3 DoorSpot(Transform vt, float w, float l, float y)
        {
            Vector3 p = vt.position - vt.right * (w * 0.5f + 0.62f) - vt.forward * (l * 0.02f);
            p.y = y;
            return p;
        }

        static void FaceCar(Transform pt, Transform vt)
        {
            Vector3 dir = vt.right;   // from the left side the car lies towards +right
            dir.y = 0f;
            pt.rotation = Quaternion.Slerp(pt.rotation, Quaternion.LookRotation(dir), 0.35f);
        }

        /// <summary>A hinged driver's door panel (the car model itself has no doors).</summary>
        static Transform BuildDoor(Vehicle v)
        {
            if (v.body != null && v.body.DoorL != null) return v.body.DoorL;   // our own models have real doors
            float w = v.def.width, l = v.def.length, h = v.def.height;
            float bodyY = 0.45f + h * 0.15f;
            float doorLen = l * 0.3f;
            GameObject pivot = new GameObject("DriverDoor");
            pivot.transform.SetParent(v.transform, false);
            pivot.transform.localPosition = new Vector3(-w * 0.5f - 0.03f, bodyY + h * 0.16f, l * 0.13f);
            Material paint = MaterialLibrary.CarPaint(v.def.color);
            MeshFactory.Box(pivot.transform, "Panel", new Vector3(0f, 0f, -doorLen * 0.5f), new Vector3(0.06f, h * 0.46f, doorLen), paint);
            MeshFactory.Box(pivot.transform, "Window", new Vector3(-0.005f, h * 0.2f, -doorLen * 0.5f), new Vector3(0.07f, h * 0.2f, doorLen * 0.82f), MaterialLibrary.DarkGlass);
            MeshFactory.Box(pivot.transform, "Handle", new Vector3(-0.05f, h * 0.02f, -doorLen * 0.8f), new Vector3(0.05f, 0.05f, 0.22f), MaterialLibrary.Metal);
            return pivot.transform;
        }
    }

    /// <summary>The driver who has just been thrown out of a car: flies to the road, lies there stunned, then runs away.</summary>
    public class CarVictim : MonoBehaviour
    {
        private CharacterRig rig;
        private Vector3 from, to, away;

        public void Init(CharacterStyle style, Vector3 seat, Vector3 land, Vector3 awayDir)
        {
            from = seat; to = land; away = new Vector3(awayDir.x, 0f, awayDir.z).normalized;
            transform.position = seat;
            rig = CharacterBuilder.Build(transform, style, false, "Driver");
            rig.transform.localPosition = Vector3.zero;
            rig.SetLayerRecursive(Pedestrian.PedestrianLayer);
            transform.rotation = Quaternion.LookRotation(away);
            StartCoroutine(Run());
        }

        /// <summary>Climbs out by themselves and runs.</summary>
        public void Flee(CharacterStyle style, Vector3 at, Vector3 awayDir)
        {
            from = to = at; away = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * new Vector3(awayDir.x, 0f, awayDir.z).normalized; transform.position = at;
            rig = CharacterBuilder.Build(transform, style, false, "Passenger"); rig.transform.localPosition = Vector3.zero; rig.SetLayerRecursive(Pedestrian.PedestrianLayer);
            transform.rotation = Quaternion.LookRotation(away); StartCoroutine(RunAway());
        }

        IEnumerator Run()
        {
            // thrown out: a short arc, tumbling sideways
            float dur = 0.5f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                Vector3 p = Vector3.Lerp(from, to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 0.9f;
                transform.position = p;
                transform.rotation = Quaternion.LookRotation(away) * Quaternion.Euler(0f, 0f, 70f * k);
                yield return null;
            }
            transform.position = to;
            transform.rotation = Quaternion.LookRotation(away);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, to, 0.6f, 0.7f);
            rig.anim.DeathPose();
            yield return new WaitForSeconds(1.5f);

            // back on their feet and running for it
            rig.anim.Recover();
            yield return RunAway();
        }

        IEnumerator RunAway()
        {
            int solid = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); RaycastHit h;
            rig.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 6f);
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                if (Physics.Raycast(transform.position + Vector3.up * 0.9f, away, out h, 1.2f, solid, QueryTriggerInteraction.Ignore))
                { away = Quaternion.Euler(0f, 70f, 0f) * away; transform.rotation = Quaternion.LookRotation(away); }   // along the wall, not through it
                transform.position += away * 5.2f * Time.deltaTime;
                if (Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, out h, 3f, solid, QueryTriggerInteraction.Ignore)) transform.position = new Vector3(transform.position.x, h.point.y + 0.03f, transform.position.z);
                rig.anim.SetMove(5.2f, true);
                yield return null;
            }
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// People sitting in cars. Each one is a single baked mesh (one draw call, no animator), shared by everybody who looks the same,
    /// so a street full of drivers costs next to nothing. Only a person who leaves the car becomes a real, moving character.
    /// </summary>
    public static class CrewLook
    {
        public const int Driving = 0, Sitting = 1, DeadDriver = 2, DeadSitting = 3;
        const int Civilians = 12;
        class Look { public CharacterStyle style; public Mesh[] pose; public bool real; }
        static readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();

        /// <summary>kind: 0 civilian, 1 police, 2 ambulance, 3 fire brigade.</summary>
        public static int Pick(int kind, int seed) { return kind * 100 + (seed & 0x7fffffff) % (kind == 0 ? Civilians : 3); }

        static Look Of(int id)
        {
            Look l;
            if (looks.TryGetValue(id, out l) && l.pose[0] != null) return l;
            l = new Look(); CharacterStyle s = Make(id);
            l.style = s; l.pose = Real(id); if (l.pose == null) l.pose = Bake(s); else l.real = true; looks[id] = l; return l;
        }
        /// <summary>The clothes and colours of a look, without building anybody.</summary>
        public static CharacterStyle Make(int id)
        {
            int kind = id / 100;
            CharacterStyle s = CharacterBuilder.RandomStyle(new System.Random(7001 + id * 37), false, kind == 1);
            s.hatOn = false; s.backpack = false; if (s.hairStyle == 1 || s.hairStyle == 3) s.hairStyle = 4;   // would stick out of the roof and the seat
            if (kind == 2) { s.shirt = new Color(0.85f, 0.2f, 0.15f); s.pants = new Color(0.12f, 0.14f, 0.2f); s.stripe = true; s.stripeColor = Color.white; s.shorts = false; }
            if (kind == 3) { s.shirt = new Color(0.16f, 0.15f, 0.14f); s.pants = s.shirt; s.stripe = true; s.stripeColor = new Color(0.95f, 0.85f, 0.15f); s.shorts = false; }
            s.cop = kind == 1; return s;
        }
        /// <summary>Real bodies, posed and painted in the editor (Resources/NomiInsan/Surucu, NomiBuild.Hafif).</summary>
        static Mesh[] Real(int id)
        {
            if (GraphicsOptions.LaPeople.Index != 0) return null; Mesh[] m = new Mesh[4]; for (int p = 0; p < 4; p++) if ((m[p] = Resources.Load<Mesh>("NomiInsan/Surucu/s" + id + "_" + p)) == null) return null; return m;
        }
        /// <summary>The cars shrink the old big-headed figure; a real body is a little bigger, but never above 95 %.</summary>
        public static float Size(int id, float scale) { return Of(id).real ? Mathf.Min(scale, 0.95f / BodySize) : scale; }
        public const float BodySize = 1.29f;
        public static CharacterStyle Style(int id) { return Of(id).style; }
        /// <summary>For the editor: every look there is.</summary>
        public static IEnumerable<int> Ids() { for (int k = 0; k < 4; k++) for (int i = 0; i < (k == 0 ? Civilians : 3); i++) yield return k * 100 + i; }
        public static Mesh Get(int id, int pose) { return Of(id).pose[pose]; }

        static Mesh[] Bake(CharacterStyle s)
        {
            GameObject g = new GameObject("CrewBake"); g.SetActive(false);
            CharacterRig r = CharacterBuilder.Build(g.transform, s, false, "Bake"); r.transform.localScale = Vector3.one; r.hips.localPosition = Vector3.zero;
            Mesh[] m = new Mesh[4];
            for (int p = 0; p < 4; p++) { Pose(r, p); m[p] = Combine(r); }
            Object.Destroy(g); return m;
        }

        static void Pose(CharacterRig r, int p)
        {
            bool dead = p >= 2, driver = p == Driving || p == DeadDriver;
            r.hips.localRotation = Quaternion.identity; r.hips.localPosition = new Vector3(0f, -0.27f, 0f);   // deep in the seat: the head stays under the roof
            r.legL.localRotation = Quaternion.Euler(-80f, 0f, -6f); r.legR.localRotation = Quaternion.Euler(-80f, 0f, 6f);
            r.kneeL.localRotation = Quaternion.Euler(driver ? 46f : 62f, 0f, 0f); r.kneeR.localRotation = Quaternion.Euler(driver ? 42f : 62f, 0f, 0f);
            if (!dead)
            {
                r.torso.localRotation = Quaternion.Euler(-14f, 0f, 0f); r.head.localRotation = Quaternion.Euler(13f, p == Sitting ? 12f : 0f, 0f);
                if (driver) { Arm(r.armL, r.elbowL, -40f, 12f, -78f); Arm(r.armR, r.elbowR, -40f, -12f, -78f); }
                else { Arm(r.armL, r.elbowL, -10f, 10f, -62f); Arm(r.armR, r.elbowR, -10f, -10f, -62f); }
            }
            else if (driver)
            {
                // slumped over the steering wheel
                r.torso.localRotation = Quaternion.Euler(20f, 0f, 7f); r.head.localRotation = Quaternion.Euler(38f, 10f, 12f);
                Arm(r.armL, r.elbowL, -30f, 6f, -14f); Arm(r.armR, r.elbowR, -36f, -4f, -22f);
            }
            else
            {
                r.torso.localRotation = Quaternion.Euler(10f, 0f, 13f); r.head.localRotation = Quaternion.Euler(30f, 0f, 24f);
                Arm(r.armL, r.elbowL, -12f, 0f, -12f); Arm(r.armR, r.elbowR, -14f, 0f, -18f);
            }
        }
        static void Arm(Transform shoulder, Transform elbow, float up, float inward, float bend) { shoulder.localRotation = Quaternion.Euler(up, inward, 0f); elbow.localRotation = Quaternion.Euler(bend, 0f, 0f); }

        static readonly Vector3[] Face = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        /// <summary>Every body part is a box: its eight corners are enough, no mesh has to be read.</summary>
        static Mesh Combine(CharacterRig r)
        {
            List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Color32> c = new List<Color32>(); List<Vector4> u = new List<Vector4>(); List<int> t = new List<int>();
            Matrix4x4 inv = r.transform.worldToLocalMatrix;
            foreach (MeshRenderer mr in r.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.name == "Finger" || mr.sharedMaterial == null) continue;
                Matrix4x4 m = inv * mr.transform.localToWorldMatrix; Color col = mr.sharedMaterial.HasProperty(BaseColor) ? mr.sharedMaterial.GetColor(BaseColor) : Color.gray; col.a = 0f;   // a = body paint: none
                foreach (Vector3 f in Face)
                {
                    Vector3 a = new Vector3(f.y, f.z, f.x), b = Vector3.Cross(f, a); int k = v.Count; Vector3 nr = m.MultiplyVector(f).normalized;
                    v.Add(m.MultiplyPoint3x4((f - a - b) * 0.5f)); v.Add(m.MultiplyPoint3x4((f + a - b) * 0.5f)); v.Add(m.MultiplyPoint3x4((f + a + b) * 0.5f)); v.Add(m.MultiplyPoint3x4((f - a + b) * 0.5f));
                    for (int i = 0; i < 4; i++) { n.Add(nr); c.Add(col); u.Add(new Vector4(0f, 0.16f, 0f, 0.9f)); }
                    bool flip = Vector3.Dot(Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]), nr) < 0f;
                    if (flip) { t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2); } else { t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3); }
                }
            }
            Mesh o = new Mesh { name = "Crew" }; o.SetVertices(v); o.SetNormals(n); o.SetColors(c); o.SetUVs(0, u); o.SetTriangles(t, 0); o.RecalculateBounds(); return o;
        }
    }

    /// <summary>Who sits in this vehicle: the driver and up to three passengers. They can be shot, dragged out, and the living ones run away.</summary>
    public class CarCrew : MonoBehaviour
    {
        class Man { public int seat, look; public Vector3 hip; public float hp = 55f; public bool dead; public MeshRenderer r; public MeshFilter f; }
        Vehicle v; readonly List<Man> men = new List<Man>(); Transform space; float scale = 1f; bool leaving;
        static int next = 11; public static int QaPeople;

        public static bool Fits(Vehicle v)
        {
            return v != null && v.def != null && v.air == null && v.def.cls != VehicleClass.Bike && v.def.id != "tank" && v.def.id != "yacht" && !v.isTank && (!v.def.boat || v.body != null && v.body.HasSeat);
        }

        /// <summary>seed below zero: random people. Online copies pass the car's id, so they always look the same.</summary>
        public static CarCrew Create(Vehicle v, int seed = -1)
        {
            if (!Fits(v)) return null;
            CarCrew c = v.gameObject.AddComponent<CarCrew>(); c.v = v;
            System.Random rnd = new System.Random(seed >= 0 ? seed * 7919 + 5 : next++ * 7919 + Random.Range(0, 9999)); string id = v.def.id;
            int cap = v.def.boat ? 1 : v.body != null ? v.body.Seats : RemotePlayer.SeatCount(v.def);
            int kind = id == "police" ? 1 : id == "ambulance" ? 2 : id == "firetruck" ? 3 : 0; double q = rnd.NextDouble();
            int n = kind > 0 ? (kind == 3 && q < 0.5 ? 4 : 2) : q < 0.46 ? 1 : q < 0.74 ? 2 : q < 0.88 ? 3 : 4;
            if (QaPeople > 0) n = QaPeople;
            n = Mathf.Clamp(n, 1, Mathf.Max(1, cap));
            c.space = v.body != null && v.body.HasSeat ? v.body.Car : v.transform; c.scale = v.body != null && v.body.HasSeat ? v.body.SeatScale : 1f;
            bool fare = id == "taxi" && n > 1;   // a taxi's customers sit in the back first
            for (int i = 0; i < n; i++) c.Add(fare && i > 0 ? (i == 1 ? 3 : i == 2 ? 2 : 1) : i, CrewLook.Pick(kind, rnd.Next()));
            return c;
        }

        void Add(int seat, int look)
        {
            Man m = new Man { seat = seat, look = look };
            m.hip = v.body != null && v.body.HasSeat ? v.body.SeatLocal(seat) : RemotePlayer.SeatLocal(v.def, seat) + Vector3.up * 0.98f;
            men.Add(m);
            if (v.body == null || !v.body.HasSeat) return;   // the old models have painted windows: nobody would be seen
            GameObject g = new GameObject("Crew" + seat); g.layer = gameObject.layer; g.transform.SetParent(space, false); g.transform.localPosition = m.hip; g.transform.localScale = Vector3.one * CrewLook.Size(look, scale);
            m.f = g.AddComponent<MeshFilter>(); m.f.sharedMesh = CrewLook.Get(look, seat == 0 ? CrewLook.Driving : CrewLook.Sitting);
            m.r = g.AddComponent<MeshRenderer>(); m.r.sharedMaterial = CarModels.Person; m.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            v.body.ShowNear(m.r);
        }

        public int Count { get { return men.Count; } }
        public int Alive { get { int n = 0; foreach (Man m in men) if (!m.dead) n++; return n; } }
        public bool HasDriver { get { return men.Count > 0 && men[0].seat == 0; } }
        public bool DriverDead { get { return HasDriver && men[0].dead; } }
        public string State { get { string s = ""; foreach (Man m in men) s += m.seat + (m.dead ? "x " : "o "); return s; } }

        /// <summary>The first person on the line (world space); `dist` is how far away.</summary>
        public int Hit(Ray ray, float max, out float dist, out bool head)
        {
            int best = -1; dist = max; head = false; Vector3 up = space.up, back = -space.forward;
            for (int i = 0; i < men.Count; i++)
            {
                if (men[i].dead) continue;
                Vector3 hip = space.TransformPoint(men[i].hip); float d;
                if (Near(ray, hip + up * (0.65f * scale) + back * (0.17f * scale), hip + up * (0.71f * scale) + back * (0.17f * scale), 0.19f * scale, out d) && d < dist) { dist = d; best = i; head = true; }
                if (Near(ray, hip + up * (-0.2f * scale), hip + up * (0.37f * scale) + back * (0.1f * scale), 0.27f * scale, out d) && d < dist) { dist = d; best = i; head = false; }
            }
            return best;
        }

        /// <summary>Does the ray pass within r of the segment a-b?</summary>
        internal static bool Near(Ray ray, Vector3 a, Vector3 b, float r, out float t)
        {
            Vector3 u = ray.direction, w = b - a, o = ray.origin - a; float bb = Vector3.Dot(u, w), c = Vector3.Dot(w, w), d = Vector3.Dot(u, o), e = Vector3.Dot(w, o), den = c - bb * bb;
            float s = Mathf.Clamp01(den < 1e-6f ? 0f : (e - bb * d) / den); Vector3 p = a + w * s; t = Vector3.Dot(p - ray.origin, u); if (t <= 0f) return false;
            float off = (ray.origin + u * t - p).magnitude; if (off > r) return false;
            t -= Mathf.Sqrt(r * r - off * off); return true;
        }

        /// <summary>A bullet reached somebody. True when it was deadly.</summary>
        public bool Shoot(int i, float damage, Vector3 at, Vector3 dir, bool byPlayer)
        {
            if (i < 0 || i >= men.Count || men[i].dead || v.missionTarget) return false;   // mission cars: the mission decides
            Man m = men[i]; m.hp -= damage; VFX.Blood(at, -dir);
            if (m.hp > 0f) { if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, at, 0.8f, Random.Range(0.9f, 1.15f)); return false; }
            m.dead = true; if (m.f != null) m.f.sharedMesh = CrewLook.Get(m.look, m.seat == 0 ? CrewLook.DeadDriver : CrewLook.DeadSitting);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Scream, at, 0.8f, Random.Range(0.85f, 1.15f));
            bool cop = m.look / 100 == 1; if (v.carryOfficers > 0) v.carryOfficers--;
            if (byPlayer && GameManager.I != null) GameManager.I.OnCrewKilled(cop, m.seat == 0);
            if (m.seat == 0) v.DriverDown();
            return true;
        }

        /// <summary>The driver gets out by himself (road rage). Returns who it was, -1 = nobody could.</summary>
        public int StepOut()
        {
            if (!HasDriver || men[0].dead) return -1; Man m = men[0]; men.RemoveAt(0); if (m.r != null) Destroy(m.r.gameObject); return m.look;
        }
        public void StepIn(int look) { if (!HasDriver && v != null && v.driver == null) { Add(0, look); Man m = men[men.Count - 1]; men.RemoveAt(men.Count - 1); men.Insert(0, m); } }

        /// <summary>The officers got out: only the driver stays.</summary>
        public void OfficersOut()
        {
            for (int i = men.Count - 1; i > 0; i--) if (!men[i].dead) { if (men[i].r != null) Destroy(men[i].r.gameObject); men.RemoveAt(i); }
        }

        /// <summary>Beside the door of that seat, on the ground.</summary>
        Vector3 Beside(Man m, float extra)
        {
            float side = m.hip.x <= 0f ? -1f : 1f; Vector3 p = v.transform.TransformPoint(new Vector3(side * (v.def.width * 0.5f + extra), 0.2f, m.hip.z)); RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out h, 8f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) p.y = h.point.y + 0.04f;
            return p;
        }

        /// <summary>The player pulls the driver out of the open door.</summary>
        public void DragOutDriver()
        {
            if (!HasDriver) return;
            Man m = men[0]; men.RemoveAt(0); if (m.r != null) Destroy(m.r.gameObject); Out(m, true);
        }

        void Out(Man m, bool thrown)
        {
            Vector3 away = v.transform.right * (m.hip.x <= 0f ? -1f : 1f), seat = space.TransformPoint(m.hip); CharacterStyle s = CrewLook.Style(m.look);
            if (m.dead)
            {
                GameObject g = new GameObject("CrewBody"); g.transform.SetPositionAndRotation(Beside(m, 0.55f) + Vector3.up * 0.25f, Quaternion.LookRotation(away));
                CharacterRig r = CharacterBuilder.Build(g.transform, s, false, "Body"); Ragdoll.Of(r).Activate(away * 1.2f + Vector3.up * 0.3f, v.transform.forward * 1.5f); Destroy(g, 22f); return;
            }
            CarVictim cv = new GameObject("CarVictim").AddComponent<CarVictim>();
            if (thrown) cv.Init(s, seat - Vector3.up * 0.5f, Beside(m, 1.9f), away); else cv.Flee(s, Beside(m, 0.7f), away);
        }

        /// <summary>The player takes the car: whoever is still inside leaves. The component goes too.</summary>
        public void Clear(bool throwDriver)
        {
            foreach (Man m in men) { if (m.r != null) Destroy(m.r.gameObject); Out(m, throwDriver && m.seat == 0); }
            men.Clear(); v.crew = null; Destroy(this);
        }

        /// <summary>The car blew up.</summary>
        public void Burn()
        {
            foreach (Man m in men) if (m.r != null) { m.dead = true; m.r.sharedMaterial = CarModels.Burnt; if (m.f != null) m.f.sharedMesh = CrewLook.Get(m.look, m.seat == 0 ? CrewLook.DeadDriver : CrewLook.DeadSitting); }
        }

        /// <summary>After the crash the passengers who are still alive climb out and run.</summary>
        public void AbandonSoon() { if (!leaving && Alive > 0) { leaving = true; StartCoroutine(Abandon()); } }
        IEnumerator Abandon()
        {
            yield return new WaitForSeconds(Random.Range(0.9f, 1.6f));
            for (float t = 0f; t < 6f && v.SpeedKmh > 6f; t += Time.deltaTime) yield return null;
            if (!v.IsAlive || v.isTank) yield break;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, transform.position, 0.8f);
            for (int i = men.Count - 1; i >= 0; i--)
            {
                if (i >= men.Count || men[i].dead) continue;
                Man m = men[i]; men.RemoveAt(i); if (m.r != null) Destroy(m.r.gameObject); Out(m, false); yield return new WaitForSeconds(0.35f);
            }
        }
    }

    /// <summary>A bullet through a car: which panes, tyres, panels and people it meets on its way.</summary>
    public static class CarShot
    {
        static Mesh hole, starHole;

        /// <summary>
        /// True when the bullet ended in this vehicle. The collider is only a box around the car, so with our own models the line is
        /// checked against the real shape; a line that only crosses the empty corner of the box flies on.
        /// </summary>
        public static bool Fire(Vehicle v, Vector3 origin, Vector3 dir, float range, WeaponDef def, GameObject source, bool sound, ref Vector3 end)
        {
            Ray ray = new Ray(origin, dir); float metal, man, tyre; Vector3 normal; bool head; CarBody b = v.body; bool heavy = def.damage >= 60f, rocket = def.id == "rpg"; float box = Enter(v, ray, range);
            if (b != null) b.Trace(ray, range, out metal, out normal); else { metal = box; normal = -dir; }
            int wheel = v.TyreHit(ray, range, out tyre); if (wheel >= 0 && tyre > metal + 0.06f) wheel = -1;
            CarCrew crew = v.crew; int who = -1; man = range; head = false; if (crew != null) who = crew.Hit(ray, range, out man, out head);
            float stop = metal;
            if (who >= 0)
            {
                // through a window, or through a thin door panel with half the force left
                bool window = b != null ? man < metal : v.transform.InverseTransformPoint(ray.GetPoint(man)).y > v.def.height * 0.5f;
                if (window || man < metal + (heavy ? 1.4f : 0.5f)) stop = Mathf.Max(metal, man); else who = -1;
                if (who >= 0 && !window) { head = false; }
                if (who >= 0)
                {
                    bool glass = b != null && b.Bullet(ray, Mathf.Min(metal, man + 0.4f), dir, heavy);
                    if (b == null && window) glass = v.OldGlassShot();
                    if (glass && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, ray.GetPoint(man), 0.8f);
                    v.Frighten(source); Vector3 at = ray.GetPoint(man);
                    crew.Shoot(who, def.damage * (head ? 3f : window ? 1.3f : 0.6f), at, dir, source != null && source.GetComponentInParent<PlayerController>() != null);
                    if (!window) Panel(v, ray.GetPoint(metal), normal, def, sound);
                    end = at; if (rocket) v.TakeDamage(def.damage, at, -dir, false, source); return true;
                }
            }
            if (v.rider != null && v.RiderHit(ray, range, out man, out head) && man < metal + 0.1f) { end = ray.GetPoint(man); VFX.Blood(end, -dir); v.Frighten(source); v.ShootRider(def.damage * (head ? 3f : 1.2f), dir, source); return true; }
            if (wheel >= 0)
            {
                end = ray.GetPoint(tyre); v.Frighten(source); v.BurstTyre(wheel); VFX.Impact(end, -dir, new Color(0.35f, 0.35f, 0.35f)); return true;
            }
            bool broke = b != null ? b.Bullet(ray, Mathf.Min(metal, range), dir, heavy) : metal < range && v.transform.InverseTransformPoint(ray.GetPoint(metal)).y > v.def.height * 0.62f && v.OldGlassShot();
            if (broke && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, origin + dir * box, 0.8f);
            if (metal >= range) { if (broke) v.Frighten(source); return false; }   // in through one window and out through the other, or past the car
            end = ray.GetPoint(stop); Panel(v, end, normal, def, sound);
            // the engine and the tank are what matters; holes in the doors only look bad
            float z = v.transform.InverseTransformPoint(end).z, k = rocket ? 1f : z > v.def.length * 0.24f ? 0.55f : z < -v.def.length * 0.3f ? 0.4f : 0.2f;
            v.Frighten(source); v.TakeDamage(def.damage * k, end, normal, false, source); return true;
        }

        /// <summary>Distance to the collider box (the old models have no shape of their own).</summary>
        static float Enter(Vehicle v, Ray ray, float range)
        {
            RaycastHit h; return v.bodyCollider != null && v.bodyCollider.Raycast(ray, out h, range) ? h.distance : range;
        }

        static void Panel(Vehicle v, Vector3 at, Vector3 normal, WeaponDef def, bool sound)
        {
            VFX.Impact(at, normal, def.tracer); if (sound && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.MetalPing, at, 0.6f, Random.Range(0.9f, 1.15f));
            if (v.body != null) v.AddHole(Hole(v.body.Car, at, normal, false, Mathf.Lerp(0.8f, 1.7f, def.damage / 120f)));
            v.BulletDent(at, def.damage);
        }

        /// <summary>A small dark hole with bare metal (or white splinters) around it: one tiny mesh, one shared material.</summary>
        public static GameObject Hole(Transform on, Vector3 at, Vector3 normal, bool glass, float size)
        {
            Mesh m = glass ? starHole : hole;
            if (m == null)
            {
                const int N = 9; List<Vector3> p = new List<Vector3>(), n = new List<Vector3>(); List<Color32> c = new List<Color32>(); List<Vector4> u = new List<Vector4>(); List<int> t = new List<int>(); System.Random r = new System.Random(5);
                Color32 rim = glass ? new Color32(215, 228, 232, 0) : new Color32(150, 150, 155, 0), dark = new Color32(8, 8, 9, 0);
                for (int ring = 0; ring < 2; ring++)
                {
                    int k = p.Count; float rad = ring == 0 ? (glass ? 0.05f : 0.026f) : 0.013f, z = ring * 0.0012f; Vector4 mat = ring == 0 ? new Vector4(glass ? 0f : 0.8f, 0.4f, 0f, 1f) : new Vector4(0f, 0.05f, 0f, 1f);
                    p.Add(new Vector3(0f, 0f, z)); for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N, q = rad * (ring == 0 ? 0.65f + (float)r.NextDouble() * 0.6f : 1f); p.Add(new Vector3(Mathf.Cos(a) * q, Mathf.Sin(a) * q, z)); }
                    for (int i = 0; i <= N; i++) { n.Add(Vector3.forward); c.Add(ring == 0 ? rim : dark); u.Add(mat); }
                    for (int i = 0; i < N; i++) { t.Add(k); t.Add(k + 1 + i); t.Add(k + 1 + (i + 1) % N); }
                }
                m = new Mesh { name = "BulletHole" }; m.SetVertices(p); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); if (glass) starHole = m; else hole = m;
            }
            GameObject g = new GameObject("BulletHole"); g.transform.SetParent(on, true); g.transform.SetPositionAndRotation(at + normal * 0.004f, Quaternion.LookRotation(normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))); g.transform.localScale = Vector3.one * size;
            g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = CarModels.Person; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
    }
}
