using System.Collections;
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
        public static bool HasDoor(Vehicle v)
        {
            if (v == null || v.def == null) return false;
            if (v.def.boat || v.def.cls == VehicleClass.Bike || v.isTank) return false;
            return true;
        }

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
            bool occupied = v.isAI && v.driver == null && !v.missionTarget;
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
            Transform door = BuildDoor(v);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, vt.position, 0.8f);
            for (t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                if (v == null) { Abort(); yield break; }
                pt.position = DoorSpot(vt, w, l, groundY);
                FaceCar(pt, vt);
                if (door != null) door.localRotation = Quaternion.Euler(0f, 74f * Smooth(t / 0.4f), 0f);
                yield return null;
            }
            if (door != null) door.localRotation = Quaternion.Euler(0f, 74f, 0f);

            // 3) whoever is driving gets dragged out and thrown on the pavement
            if (occupied)
            {
                bool copCar = v.def != null && v.def.siren && v.def.id != "ambulance" && v.def.id != "firetruck";
                CharacterStyle style = CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 99999)), false, copCar);
                GameObject vg = new GameObject("CarVictim");
                CarVictim victim = vg.AddComponent<CarVictim>();
                Vector3 seat = vt.position - vt.right * (w * 0.25f) + Vector3.up * 0.1f;
                Vector3 land = vt.position - vt.right * (w * 0.5f + 1.9f) - vt.forward * 0.3f;
                RaycastHit gh;
                if (Physics.Raycast(land + Vector3.up * 3f, Vector3.down, out gh, 8f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) land.y = gh.point.y + 0.04f;
                victim.Init(style, seat, land, -vt.right);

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
                if (GameManager.I != null) GameManager.I.ReportCrime(1, "Araç gaspı!");
            }

            // 4) climb in, close the door
            from = pt.position;
            Vector3 seatSpot = vt.position - vt.right * (w * 0.25f) - vt.forward * (l * 0.02f);
            seatSpot.y = groundY;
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
            if (door != null) Destroy(door.gameObject);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, vt.position, 0.9f);

            if (avatar != null) avatar.gameObject.SetActive(true);   // EnterVehicle hides it again
            L("entering", v);
            v.hold = false;
            pl.SetScripted(false);
            Busy = false;
            pl.EnterVehicle(v);
        }

        void Abort()
        {
            if (pl != null) pl.SetScripted(false);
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
            rig.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 6f);
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                transform.position += away * 5.2f * Time.deltaTime;
                rig.anim.SetMove(5.2f, true);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
