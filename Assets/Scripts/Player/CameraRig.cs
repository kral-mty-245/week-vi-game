using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig Instance { get; private set; }

        public Camera Cam;
        public Transform Target;
        public Vehicle VehicleTarget;
        public float Yaw;
        public float Pitch = 12f;
        public float Distance = 4.6f;
        public bool FirstPerson;
        /// <summary>Binoculars: the field of view while the player looks through them, 0 = not in use.</summary>
        public static float Glass;
        /// <summary>The phone is out: the camera goes to the eyes and looks down a little at the hand.</summary>
        public static bool PhoneView;
        bool phoneHeadHidden;
        public bool Aiming;
        public bool Cinematic;
        public float BaseFov = 62f;
        /// <summary>Grafik ayarları > Görüş açısı: added to every camera mode (0 = default 62°).</summary>
        public static float FovOffset;

        private float shake, hillPitch;
        private float currentFov;
        private Vector3 smoothPos;
        private Quaternion smoothRot;
        private bool initialized;
        private float vehicleAlignTimer;
        private float mouseX, mouseY;

        void Awake()
        {
            Instance = this;
            Cam = GetComponent<Camera>();
            if (Cam == null) Cam = Camera.main;
            currentFov = BaseFov;
            FirstPerson = PlayerPrefs.GetInt("cam_first", 0) == 1 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcFirst") >= 0;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (GameManager.I == null) return;
            if (Cinematic) return;
            if (GameManager.I.CanControl)
            {
                mouseX = GInput.GetAxis("Mouse X");
                mouseY = GInput.GetAxis("Mouse Y");
                float sens = GameSettings.Sensitivity * 2.2f * (FpView.Scoped ? 0.22f : Glass > 0f ? Mathf.Clamp(Glass / 60f, 0.08f, 1f) : GameManager.I.Player != null && GameManager.I.Player.IsAiming ? GameSettings.AimSpeed : 1f);
                Yaw += mouseX * sens;
                float pitchDelta = -mouseY * sens;
                if (GameSettings.InvertY) pitchDelta = -pitchDelta;
                Pitch = Mathf.Clamp(Pitch + pitchDelta, FirstPerson ? -75f : -28f, FirstPerson ? 78f : 72f);
                if (Mathf.Abs(mouseX) > 0.02f || Mathf.Abs(mouseY) > 0.02f) vehicleAlignTimer = 0f;
            }
            else
            {
                mouseX = 0; mouseY = 0;
            }

            if (GInput.GetKeyDown(KeyCode.B) && !GInput.GetKey(KeyCode.M) && GameManager.I.CanControl)
            {
                FirstPerson = !FirstPerson; PlayerPrefs.SetInt("cam_first", FirstPerson ? 1 : 0); PlayerPrefs.SetInt("cam_hint2", 1);
                if (GameManager.I.Player != null && GameManager.I.Player.Avatar != null)
                    GameManager.I.Player.Avatar.SetFirstPerson(FirstPerson);
                GameManager.I.Notify(FirstPerson ? "Birinci şahıs kamera" : "Üçüncü şahıs kamera", UITheme.Cyan);
            }
            // the saved choice applies to every new body; the key is told once
            CharacterRig body = GameManager.I.Player != null ? GameManager.I.Player.Avatar : null;
            if (body != null && body != seenBody) { seenBody = body; if (FirstPerson) body.SetFirstPerson(true); }
            if (GameManager.I.CanControl && !TestRun && PlayerPrefs.GetInt("cam_hint2", 0) == 0 && (hintIn += Time.deltaTime) > 12f)
            {
                PlayerPrefs.SetInt("cam_hint2", 1);
                GameManager.I.Notify(GInput.Mobile ? "KAMERA düğmesi: birinci / üçüncü şahıs" : "[B]  birinci / üçüncü şahıs kamera", UITheme.Cyan);
            }

            Aiming = GameManager.I.CanControl && VehicleTarget == null && GInput.GetMouseButton(1);
            if (GameManager.I.Player != null && GameManager.I.Player.Combat != null)
                GameManager.I.Player.Combat.SetAiming(Aiming);
        }

        void LateUpdate()
        {
            if (FpView.I != null && (Cinematic || GameManager.I == null || !FirstPerson || PhoneView)) FpView.I.Tick(false, false);
            if (Cinematic) return;
            if (GameManager.I == null) return;
            if (VehicleTarget != null && !VehicleTarget.IsAlive)
            {
                if (GameManager.I.Player != null) GameManager.I.Player.ForceExitVehicle();
            }

            if (VehicleTarget != null)
            {
                EyesBack(); FollowVehicle();
                return;
            }
            LeaveSeat();
            if (rideSeat != null && GameManager.I.Player != null && GameManager.I.Player.FunSeat == rideSeat) { RideView(); return; }
            if (Target == null) return;

            vehicleAlignTimer += Time.deltaTime;
            bool fp = FirstPerson || PhoneView;
            if (PhoneView != phoneHeadHidden && !FirstPerson && GameManager.I.Player != null && GameManager.I.Player.Avatar != null)
            {
                phoneHeadHidden = PhoneView;
                GameManager.I.Player.Avatar.SetFirstPerson(PhoneView, PhoneView);
            }
            if (FirstPerson && GameManager.I.Player != null && GameManager.I.Player.Avatar != null) GameManager.I.Player.Avatar.SetFirstPerson(true, PhoneView);
            float sensitivitySmooth = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            float big = FunModes.View, targetDistance = fp ? 0f : (Aiming ? 2.05f : 4.6f) * (FunModes.IsAnimal ? 0.7f : big);   // 7.10: a giant, a mouse or an animal
            Distance = Mathf.Lerp(Distance, targetDistance, sensitivitySmooth);
            bool low = GameManager.I.Player != null && GameManager.I.Player.IsCrouching;
            eyeLow = Mathf.Lerp(eyeLow, low ? 0.55f : 0f, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime)); aimUp = Mathf.Lerp(aimUp, Aiming && !fp ? 1f : 0f, sensitivitySmooth);
            float anchorHeight = (fp ? 1.64f : 1.5f + aimUp * (0.42f - eyeLow)) * big;
            Vector3 anchor = Target.position + Vector3.up * anchorHeight;
            Quaternion rot = Quaternion.Euler(PhoneView ? Mathf.Clamp(Pitch, 16f, 34f) : Pitch, Yaw, 0f);

            Vector3 desired;
            if (fp)
            {
                desired = PhoneView ? Target.position + Vector3.up * 1.64f + rot * new Vector3(0.08f, 0f, 0.12f) : Target.position + Vector3.up * (1.82f - eyeLow) * big + Quaternion.Euler(0f, Yaw, 0f) * new Vector3(0f, 0f, 0.1f * big);
            }
            else
            {
                float shoulder = Mathf.Lerp(0.48f, 0.60f, aimUp);
                desired = anchor + rot * new Vector3(shoulder * big, 0.05f * big, -Distance);
                Vector3 dir = desired - anchor;
                RaycastHit hit;
                if (!ShopPortals.ThroughDoor(anchor, desired) && Physics.SphereCast(anchor, 0.28f * Mathf.Min(1f, big), dir.normalized, out hit, Distance, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    desired = anchor + dir.normalized * Mathf.Max(0.4f * Mathf.Min(1f, big), hit.distance - 0.15f * Mathf.Min(1f, big));
                }
            }

            bool scope = FpView.Scoped, sights = fp && Aiming && !PhoneView && GameManager.I.Player != null && GameManager.I.Player.Combat != null && GameManager.I.Player.Combat.HasGunInHand;
            float fov = fp ? Glass > 0f ? Glass : scope ? 13f : sights ? 50f : 68f : (Aiming ? 49f : BaseFov);
            if (fp && !eyesOut) { eyesOut = true; footNear = Cam.nearClipPlane; Cam.nearClipPlane = GInput.Light ? 0.02f : 0.012f; } else if (!fp) EyesBack();
            if (GameManager.I.InVehicle) fov = 70f;
            currentFov = Mathf.Lerp(currentFov, fov, Mathf.Min(1f, Time.unscaledDeltaTime * (fp || Aiming ? 11f : 5f)));
            Cam.fieldOfView = currentFov + (scope || Glass > 0f ? 0f : FovOffset);

            if (!initialized)
            {
                smoothPos = desired; smoothRot = rot; initialized = true;
            }
            float follow = fp ? 60f : 14f;
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
            smoothRot = Quaternion.Slerp(smoothRot, rot, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
            ApplyShake();
            Vector3 outPos = smoothPos + ShakeOffset(); Quaternion outRot = smoothRot;
            if (ShopPortals.ThroughDoor(anchor, outPos)) ShopPortals.MapCamera(ref outPos, ref outRot);
            transform.position = outPos;
            transform.rotation = outRot;
            if (fp && !PhoneView) FpView.Of(this).Tick(true, Aiming);
        }
        float eyeLow, aimUp, footNear; bool eyesOut;
        void EyesBack() { if (!eyesOut) return; eyesOut = false; Cam.nearClipPlane = footNear; }

        static readonly bool TestRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcAutoStart") >= 0;
        CharacterRig seenBody; float hintIn, lastCarYaw, nearBefore; Vehicle eyeOf; Vector3 eye; bool inSeat;
        /// <summary>Where the driver's eyes are, in the vehicle's own space.</summary>
        public static Vector3 EyeOf(Vehicle v)
        {
            // in our own cars: sitting back in the seat, over the wheel, so that the wheel, the hands and the dials are in view
            if (v.body != null && v.body.HasEye)
            {
                Vector3 e = v.body.Eye, top; if (v.body.Steer == null) return e;
                if (v.body.Astride || v.def.cls == VehicleClass.Bike) { e.z -= v.def.id == "motorcycle" ? 0.20f : 0.34f; e.y += 0.05f; return e; }
                float k = v.body.SeatScale / 0.72f; Vector3 sw = v.body.Steer.localPosition; e.z = Mathf.Min(e.z, sw.z - 0.34f * k);
                if (v.body.WindscreenTop(out top)) e.y = Mathf.Clamp(e.y, sw.y + 0.17f * k, Mathf.Max(sw.y + 0.17f * k, top.y - 0.02f - (top.z - e.z) * 0.36f));
                return e;
            }
            if (v.air != null) return v.air.Eye;
            if (v.def.cls == VehicleClass.Bike) return v.BikeSeat + new Vector3(0f, 1.36f, 0.34f);
            Bounds b = new Bounds(); bool any = false; Matrix4x4 w = v.transform.worldToLocalMatrix;
            foreach (MeshFilter f in v.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer r = f.GetComponent<MeshRenderer>(); if (f.sharedMesh == null || r == null || !r.enabled) continue;
                Bounds m = f.sharedMesh.bounds; Matrix4x4 l = w * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { Vector3 p = l.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            }
            if (!any) return new Vector3(-0.36f, 1.2f, 0.2f);
            if (v.def.boat) return new Vector3(0f, Mathf.Min(b.max.y, 1.2f) + 0.55f, b.center.z - 0.3f);
            // over the bonnet, just before the windscreen: many models have no proper cabin. The bonnet height is measured on the body itself.
            float z0 = b.center.z + b.extents.z * 0.46f, z1 = b.center.z + b.extents.z * 0.8f, hood = -9f;
            foreach (MeshFilter f in v.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer r = f.GetComponent<MeshRenderer>(); if (f.sharedMesh == null || !f.sharedMesh.isReadable || r == null || !r.enabled) continue;
                Matrix4x4 l = w * f.transform.localToWorldMatrix; Vector3[] vs = f.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i++) { Vector3 p = l.MultiplyPoint3x4(vs[i]); if (p.z > z0 && p.z < z1 && Mathf.Abs(p.x) < b.extents.x * 0.6f && p.y > hood) hood = p.y; }
            }
            if (hood < -8f) hood = b.min.y + b.size.y * 0.66f;
            return new Vector3(0f, hood + 0.24f, z0 + b.extents.z * 0.06f);
        }

        // ---- on a ride, in a bus or on board a plane: the eyes of the passenger, or a view of the whole thing from behind
        static Transform rideSeat, rideBody; public static float RideDist = 10f, RideUp = 3f, RideEye = 1.27f; public static bool RideOut; public static CameraRig Main { get { return GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.Cam : null; } } static bool rideNew; float rideYaw; Quaternion rideTurn = Quaternion.identity;
        public static void Ride(Transform seat, Transform body, float dist, float up) { rideSeat = seat; rideBody = body; RideDist = dist; RideUp = up; rideNew = true; if (Main != null) Main.initialized = false; }
        void RideView()
        {
            if (rideBody == null) rideBody = rideSeat; bool fp = (FirstPerson || rideBody == rideSeat) && !PhoneView && !RideOut; if (rideNew) { rideNew = false; rideYaw = Yaw = rideSeat.eulerAngles.y; Pitch = 8f; rideTurn = rideBody.rotation; } float dy = Mathf.DeltaAngle(rideYaw, Yaw);
            if (fp)
            {
                if (!eyesOut) { eyesOut = true; footNear = Cam.nearClipPlane; Cam.nearClipPlane = 0.03f; } Quaternion r = rideSeat.rotation; transform.rotation = r * Quaternion.Euler(Pitch, dy, 0f); transform.position = rideSeat.TransformPoint(new Vector3(0f, RideEye, 0.10f)) + ShakeOffset() * 0.3f;
            }
            else
            {
                EyesBack(); rideTurn = Quaternion.Slerp(rideTurn, rideBody.rotation, 1f - Mathf.Exp(-7f * Time.deltaTime)); Quaternion r = rideTurn * Quaternion.Euler(Pitch, dy, 0f); Vector3 a = rideBody.position + rideTurn * Vector3.up * RideUp, d = r * Vector3.back; float len = RideDist; RaycastHit hit; if (Physics.SphereCast(a, 0.25f, d, out hit, len, ~(1 << 2), QueryTriggerInteraction.Ignore)) len = Mathf.Max(1.2f, hit.distance - 0.15f); transform.position = a + d * len + ShakeOffset() * 0.6f; transform.rotation = r;
            }
            ApplyShake(); currentFov = Mathf.Lerp(currentFov, fp ? 74f : 66f, Mathf.Min(1f, Time.unscaledDeltaTime * 5f)); Cam.fieldOfView = currentFov + FovOffset; smoothPos = transform.position; smoothRot = transform.rotation;
        }

        void DriverView()
        {
            Transform t = VehicleTarget.transform; float carYaw = t.eulerAngles.y;
            if (eyeOf != VehicleTarget) { eyeOf = VehicleTarget; eye = EyeOf(VehicleTarget); }
            if (!inSeat) { inSeat = true; lastCarYaw = Yaw = carYaw; Pitch = SeatPitch; nearBefore = Cam.nearClipPlane; Cam.nearClipPlane = 0.03f; }
            Yaw += Mathf.DeltaAngle(lastCarYaw, carYaw); lastCarYaw = carYaw;   // the head turns with the car
            vehicleAlignTimer += Time.deltaTime;
            if (vehicleAlignTimer > 1.4f && !GInput.GetMouseButton(1)) { Yaw = Mathf.LerpAngle(Yaw, carYaw, Time.unscaledDeltaTime * 4f); Pitch = Mathf.Lerp(Pitch, SeatPitch, Time.unscaledDeltaTime * 4f); }
            float speed01 = Mathf.Clamp01(VehicleTarget.SpeedKmh / 220f); if (speed01 > 0.75f) shake = Mathf.Max(shake, (speed01 - 0.75f) * 0.05f);
            bool aim = GameManager.I.Player != null && GameManager.I.Player.VehicleAim;
            currentFov = Mathf.Lerp(currentFov, aim ? 54f : 68f + speed01 * 10f, Time.unscaledDeltaTime * (aim ? 9f : 5f)); Cam.fieldOfView = currentFov + FovOffset;
            ApplyShake();
            transform.rotation = t.rotation * Quaternion.Euler(Pitch, Mathf.DeltaAngle(carYaw, Yaw), 0f);
            transform.position = t.TransformPoint(eye) + ShakeOffset() * 0.4f;
            smoothPos = transform.position; smoothRot = transform.rotation;
            FpView.Of(this).Tick(true, aim);
        }
        /// <summary>Looking ahead at rest: a little down, so the wheel or the handlebar is in the picture.</summary>
        float SeatPitch { get { Vehicle v = VehicleTarget; return v == null || v.body == null || v.body.Steer == null ? 4f : v.body.Astride || v.def.cls == VehicleClass.Bike ? 15f : 7f; } }
        void LeaveSeat() { if (!inSeat) return; inSeat = false; Cam.nearClipPlane = nearBefore; }

        void FollowVehicle()
        {
            if (FirstPerson && !PhoneView) { DriverView(); return; }
            LeaveSeat();
            Vector3 pos = VehicleTarget.transform.position;
            float speed01 = Mathf.Clamp01(VehicleTarget.SpeedKmh / 220f);
            float targetDistance = 6.4f + speed01 * 2.2f;
            float targetHeight = 2.4f;
            if (VehicleTarget.air != null) { targetDistance = VehicleTarget.air.ViewDist; targetHeight = VehicleTarget.air.ViewUp; }
            else if (VehicleTarget.def != null && VehicleTarget.def.length > 9f) { targetDistance += VehicleTarget.def.length * 0.55f; targetHeight = 4.6f; }   // the yacht: stay outside the hull
            vehicleAlignTimer += Time.deltaTime;
            bool fp = FirstPerson || PhoneView;
            if (PhoneView != phoneHeadHidden && !FirstPerson && GameManager.I.Player != null && GameManager.I.Player.Avatar != null)
            {
                phoneHeadHidden = PhoneView;
                GameManager.I.Player.Avatar.SetFirstPerson(PhoneView);
            }
            if (vehicleAlignTimer > 1.6f)
            {
                float targetYaw = VehicleTarget.transform.eulerAngles.y;
                Yaw = Mathf.LerpAngle(Yaw, targetYaw, Time.unscaledDeltaTime * (VehicleTarget.air != null ? 2.6f : 1.2f));
                Pitch = Mathf.Lerp(Pitch, 10f, Time.unscaledDeltaTime * 1.2f);
            }
            Vector3 anchor = pos + Vector3.up * (VehicleTarget.air != null ? VehicleTarget.air.Middle : 1.2f); bool liner = VehicleTarget.air != null && VehicleTarget.air.Liner;
            // on a hill the view stays parallel to the road, slowly, so a slope does not swing the picture
            float along = Mathf.Cos((Yaw - VehicleTarget.transform.eulerAngles.y) * Mathf.Deg2Rad);
            hillPitch = Mathf.Lerp(hillPitch, VehicleTarget.SlopePitch * 0.85f * along, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
            Quaternion rot = Quaternion.Euler(Pitch + hillPitch, Yaw, 0);
            Vector3 desired = anchor + rot * new Vector3(0, targetHeight, -targetDistance);
            RaycastHit hit;
            if (Physics.SphereCast(anchor, 0.3f, (desired - anchor).normalized, out hit, Vector3.Distance(anchor, desired), liner ? ~((1 << 2) | (1 << Pedestrian.VehicleLayer)) : ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                desired = anchor + (desired - anchor).normalized * Mathf.Max(1f, hit.distance - 0.2f);
            }
            float fov = 64f + speed01 * speed01 * 16f;
            // a faint rumble near top speed
            if (speed01 > 0.75f) shake = Mathf.Max(shake, (speed01 - 0.75f) * 0.12f);
            currentFov = Mathf.Lerp(currentFov, fov, Time.unscaledDeltaTime * 4f);
            Cam.fieldOfView = currentFov + FovOffset;
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
            smoothRot = Quaternion.Slerp(smoothRot, Quaternion.LookRotation((pos + Vector3.up * (liner ? VehicleTarget.air.Middle : 1.1f) - desired).normalized, Vector3.up), 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
            ApplyShake();
            transform.position = smoothPos + ShakeOffset();
            transform.rotation = smoothRot;
        }

        void ApplyShake()
        {
            if (shake > 0f) shake = Mathf.Max(0f, shake - Time.unscaledDeltaTime * 2.6f);
        }

        Vector3 ShakeOffset()
        {
            if (shake <= 0f) return Vector3.zero;
            return new Vector3(
                (Mathf.PerlinNoise(Time.unscaledTime * 28f, 0.1f) - 0.5f),
                (Mathf.PerlinNoise(0.2f, Time.unscaledTime * 31f) - 0.5f),
                (Mathf.PerlinNoise(Time.unscaledTime * 24f, 0.7f) - 0.5f)) * shake * 0.5f;
        }

        public void SetTarget(Transform target, bool vehicle = false)
        {
            Target = target;
            if (!vehicle) VehicleTarget = null;
            initialized = false;
            if (target != null)
            {
                Yaw = target.eulerAngles.y;
                Pitch = vehicle ? 10f : 12f;
            }
        }

        public void SetVehicle(Vehicle v)
        {
            VehicleTarget = v;
            Target = v != null ? v.transform : (GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform : null);
            initialized = false;
            if (v != null) Yaw = v.transform.eulerAngles.y;
        }

        /// <summary>The player stepped through a shop door: the view continues unbroken on the other side.</summary>
        public void PortalShift(Matrix4x4 m)
        {
            smoothPos = m.MultiplyPoint3x4(smoothPos);
            smoothRot = m.rotation * smoothRot;
            Yaw += m.rotation.eulerAngles.y;
        }

        public void SnapBehind()
        {
            initialized = false;
            if (Target != null) Yaw = Target.eulerAngles.y;
            Pitch = 12f;
        }

        public void Kick(float amount)
        {
            Pitch -= amount * 1.6f;
            Pitch = Mathf.Clamp(Pitch, -30f, 72f);
            shake = Mathf.Max(shake, amount * 0.18f * Feel.ShakeMul);
        }

        public void Shake(float amount)
        {
            amount *= Feel.ShakeMul; shake = Mathf.Max(shake, amount);
            // big hits (crashes, explosions) also punch the image
            if (amount > 0.25f && GameManager.I != null && GameManager.I.PostFX != null) GameManager.I.PostFX.Kick(amount);
        }

        public void SetCinematic(bool c)
        {
            Cinematic = c;
        }

        public Vector3 LookDirection
        {
            get { return Quaternion.Euler(Pitch, Yaw, 0f) * Vector3.forward; }
        }

        public Ray AimRay
        {
            get
            {
                if (Cam == null) return new Ray(transform.position, transform.forward);
                return Cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            }
        }
    }

    /// <summary>Smooth hands and forearms, made in code: rounded tubes joined into one mesh.</summary>
    public static class HandMesh
    {
        public class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<int> skin = new List<int>(), cloth = new List<int>(), cuff = new List<int>();
            static Vector3 Cr(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) { return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t); }
            /// <summary>A rounded tube through the points; r = (half width along `wide`, half thickness).</summary>
            public void Tube(List<int> ix, Vector3 wide, Vector3[] p, Vector2[] r, int sub = 4, int ring = 12, bool caps = true)
            {
                List<Vector3> c = new List<Vector3>(); List<Vector2> q = new List<Vector2>(); int n = p.Length;
                for (int i = 0; i < n - 1; i++)
                    for (int k = 0; k < sub; k++)
                    {
                        float t = k / (float)sub; c.Add(Cr(p[Mathf.Max(0, i - 1)], p[i], p[i + 1], p[Mathf.Min(n - 1, i + 2)], t)); q.Add(Vector2.Lerp(r[i], r[i + 1], Mathf.SmoothStep(0f, 1f, t)));
                    }
                c.Add(p[n - 1]); q.Add(r[n - 1]);
                if (caps)
                {
                    // rounded ends
                    Vector3 d0 = (c[0] - c[1]).normalized, d1 = (c[c.Count - 1] - c[c.Count - 2]).normalized, s = c[0], e = c[c.Count - 1]; Vector2 rs = q[0], re = q[q.Count - 1]; float hs = Mathf.Min(rs.x, rs.y), he = Mathf.Min(re.x, re.y);
                    foreach (float a in new[] { 0.5f, 0.87f, 0.995f }) { float k = Mathf.Sqrt(1f - a * a); c.Insert(0, s + d0 * hs * a); q.Insert(0, rs * k); c.Add(e + d1 * he * a); q.Add(re * k); }
                }
                int b0 = v.Count;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 d = (c[Mathf.Min(c.Count - 1, i + 1)] - c[Mathf.Max(0, i - 1)]).normalized, w = Vector3.ProjectOnPlane(wide, d).normalized, u = Vector3.Cross(d, w);
                    for (int k = 0; k < ring; k++) { float a = k * Mathf.PI * 2f / ring; v.Add(c[i] + w * Mathf.Cos(a) * q[i].x + u * Mathf.Sin(a) * q[i].y); }
                }
                for (int i = 0; i < c.Count - 1; i++)
                    for (int k = 0; k < ring; k++)
                    {
                        int a = b0 + i * ring + k, b = b0 + i * ring + (k + 1) % ring, e = a + ring, f = b + ring; ix.Add(a); ix.Add(b); ix.Add(e); ix.Add(b); ix.Add(f); ix.Add(e);
                    }
            }
            /// <summary>An egg: NOMI's hands are made of these.</summary>
            public void Ball(List<int> ix, Vector3 at, Vector3 half, Quaternion q, int ring = 28, int rows = 18)
            {
                int b0 = v.Count; for (int i = 0; i <= rows; i++) { float a = Mathf.PI * i / rows, s = Mathf.Sin(a), c = Mathf.Cos(a); for (int k = 0; k < ring; k++) { float b = Mathf.PI * 2f * k / ring; v.Add(at + q * Vector3.Scale(half, new Vector3(s * Mathf.Cos(b), c, s * Mathf.Sin(b)))); } }
                for (int i = 0; i < rows; i++) for (int k = 0; k < ring; k++) { int a = b0 + i * ring + k, b = b0 + i * ring + (k + 1) % ring, e = a + ring, f = b + ring; if (i > 0) { ix.Add(a); ix.Add(b); ix.Add(e); } if (i < rows - 1) { ix.Add(b); ix.Add(f); ix.Add(e); } }
            }
            public Mesh Make(bool mirror)
            {
                Mesh m = new Mesh { name = "FpHand" }; List<Vector3> o = v;
                if (mirror)
                {
                    o = new List<Vector3>(v.Count); foreach (Vector3 a in v) o.Add(new Vector3(-a.x, a.y, a.z));
                    foreach (List<int> l in new[] { skin, cloth, cuff }) for (int i = 0; i < l.Count; i += 3) { int t = l[i]; l[i] = l[i + 1]; l[i + 1] = t; }
                }
                m.SetVertices(o); m.SetUVs(0, new List<Vector2>(new Vector2[o.Count])); m.subMeshCount = 3; m.SetTriangles(skin, 0); m.SetTriangles(cloth, 1); m.SetTriangles(cuff, 2); m.RecalculateNormals(); m.RecalculateBounds(); return m;
            }
        }

        static Vector2 R(float a) { return new Vector2(a, a); }
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        /// <summary>
        /// A closed right hand around a bar that runs along Y through the origin (half width rx sideways, rz front to back). Palm on +X, wrist at -Z,
        /// fingers round the front. `elbow` is in the same space; mirror = left hand. trigger: the index finger is stretched forward. rude: the middle finger stays up.
        /// </summary>
        public static GameObject Make(string name, Transform parent, CharacterRig who, float rx, float rz, Vector3 elbow, bool mirror, bool trigger, bool rude, bool support = false)
        {
            Builder b = new Builder(); if (mirror) elbow.x = -elbow.x; if (NomiSkin.Is(who)) return MakeNomi(b, name, parent, rx, rz, mirror, rude, support);
            Vector3 w = P(rx + 0.026f, -0.004f, -rz - 0.080f);
            b.Tube(b.skin, Vector3.up, new[] { w, P(rx + 0.022f, -0.002f, -rz - 0.040f), P(rx + 0.015f, -0.001f, -rz * 0.3f), P(rx + 0.010f, 0f, rz * 0.75f) },
                new[] { new Vector2(0.027f, 0.021f), new Vector2(0.037f, 0.019f), new Vector2(0.041f, 0.015f), new Vector2(0.039f, 0.0105f) }, 4, 16);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.0315f - 0.0208f * i, r = i == 3 ? 0.0086f : i == 1 ? 0.0104f : 0.0099f;
                if (i == 0 && trigger) b.Tube(b.skin, Vector3.up, new[] { P(rx + 0.013f, y, rz * 0.3f), P(rx + 0.012f, y + 0.006f, rz + 0.016f), P(rx + 0.004f, y + 0.010f, rz + 0.036f), P(-0.004f, y + 0.011f, rz + 0.042f) }, new[] { R(r + 0.001f), R(r), R(r * 0.95f), R(r * 0.82f) });
                else if (i == 1 && rude) b.Tube(b.skin, Vector3.up, new[] { P(rx + 0.013f, y, rz * 0.3f), P(rx + 0.012f, y, rz + 0.030f), P(rx + 0.010f, y, rz + 0.056f), P(rx + 0.008f, y, rz + 0.080f) }, new[] { R(r + 0.0012f), R(r), R(r * 0.95f), R(r * 0.82f) });
                else if (support) b.Tube(b.skin, Vector3.up, new[] { P(rx + 0.013f, y, rz * 0.3f), P(rx + 0.009f, y, rz + 0.007f), P(rx * 0.2f, y, rz + 0.0125f), P(-rx * 0.55f, y, rz + 0.0095f) }, new[] { R(r + 0.001f), R(r + 0.0006f), R(r), R(r * 0.82f) });   // up the far side, not over the sights
                else b.Tube(b.skin, Vector3.up, new[] { P(rx + 0.013f, y, rz * 0.3f), P(rx + 0.009f, y, rz + 0.007f), P(-rx * 0.1f, y, rz + 0.0125f), P(-rx - 0.008f, y, rz * 0.55f), P(-rx - 0.0085f, y, -rz * 0.35f) }, new[] { R(r + 0.001f), R(r + 0.0006f), R(r), R(r * 0.95f), R(r * 0.80f) });
            }
            if (support) b.Tube(b.skin, Vector3.right, new[] { P(rx + 0.016f, 0.014f, -rz - 0.034f), P(rx * 0.8f, 0.032f, -rz - 0.012f), P(rx * 0.35f, 0.056f, -rz - 0.010f), P(rx * 0.05f, 0.080f, -rz - 0.006f) },
                new[] { R(0.0185f), R(0.0165f), R(0.0125f), R(0.0092f) });
            else b.Tube(b.skin, Vector3.up, new[] { P(rx + 0.018f, 0.010f, -rz - 0.052f), P(rx * 0.55f, 0.034f, -rz - 0.020f), P(-rx * 0.8f, 0.044f, -rz * 0.75f - 0.006f), P(-rx - 0.010f, 0.047f, rz * 0.2f), P(-rx - 0.010f, 0.048f, rz * 0.6f + 0.016f) },
                new[] { R(0.018f), R(0.0165f), R(0.0125f), R(0.0115f), R(0.0088f) });
            // forearm, with the sleeve of what the character wears
            CharacterStyle st = who != null && who.style != null ? who.style : new CharacterStyle(); bool longSleeve = st.jacket; Vector3 d = elbow - w; float len = d.magnitude; d /= Mathf.Max(0.001f, len); Vector3 wide = Vector3.up;
            Vector3 w2 = w - Vector3.forward * 0.02f; System.Func<float, Vector3> at = k => Vector3.Lerp(Vector3.Lerp(w2, w + d * len * k, Mathf.Clamp01(k * 4f)), elbow, k);
            b.Tube(b.skin, wide, new[] { w, at(0.12f), at(0.4f), at(0.75f), elbow }, new[] { new Vector2(0.027f, 0.021f), new Vector2(0.028f, 0.023f), new Vector2(0.036f, 0.031f), new Vector2(0.042f, 0.038f), new Vector2(0.044f, 0.041f) }, 4, 16);
            if (longSleeve)
            {
                b.Tube(b.cuff, wide, new[] { at(0.07f), at(0.20f) }, new[] { new Vector2(0.034f, 0.029f), new Vector2(0.036f, 0.031f) }, 2, 18, false);
                b.Tube(b.cloth, wide, new[] { at(0.13f), at(0.4f), at(0.75f), elbow, elbow + d * 0.5f }, new[] { new Vector2(0.039f, 0.034f), new Vector2(0.046f, 0.041f), new Vector2(0.054f, 0.050f), new Vector2(0.056f, 0.053f), new Vector2(0.064f, 0.062f) }, 3, 18);
            }
            else b.Tube(b.cloth, wide, new[] { at(0.80f), elbow, elbow + d * 0.5f }, new[] { new Vector2(0.054f, 0.051f), new Vector2(0.058f, 0.055f), new Vector2(0.066f, 0.064f) }, 2, 18, false);
            GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = b.Make(mirror); MeshRenderer mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { MaterialLibrary.Skin(st.skin), longSleeve ? MaterialLibrary.Cloth(st.jacketColor) : who != null && who.shirtRenderer != null ? who.shirtRenderer.sharedMaterial : MaterialLibrary.Cloth(st.shirt), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.88f)) };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
        /// <summary>NOMI has round floating hands with a small thumb, no arms and no fingers (one appears for the rude gesture).</summary>
        static GameObject MakeNomi(Builder b, string name, Transform parent, float rx, float rz, bool mirror, bool rude, bool support)
        {
            Vector3 half = P(0.043f + rx * 0.35f, 0.054f, 0.052f + rz * 0.45f), at = P(rx * 0.55f + 0.014f, support ? -0.012f : -0.006f, -rz * 0.35f - 0.014f); b.Ball(b.skin, at, half, Quaternion.identity);
            if (support) b.Ball(b.skin, P(rx * 0.7f, 0.046f, -rz - 0.022f), P(0.017f, 0.031f, 0.018f), Quaternion.Euler(0f, 0f, 24f));
            else if (rude) b.Ball(b.skin, P(at.x - half.x * 0.80f, 0.022f, at.z + 0.012f), P(0.018f, 0.019f, 0.031f), Quaternion.Euler(0f, -14f, 0f));
            else b.Ball(b.skin, P(at.x - half.x * 0.86f, 0.036f, at.z + 0.012f), P(0.018f, 0.019f, 0.031f), Quaternion.Euler(-12f, -14f, 0f));
            if (rude) b.Tube(b.skin, Vector3.up, new[] { P(at.x, 0f, at.z), P(at.x, 0f, at.z + half.z * 0.9f), P(at.x, 0f, at.z + half.z + 0.034f), P(at.x, 0f, at.z + half.z + 0.062f) }, new[] { R(0.019f), R(0.0185f), R(0.0175f), R(0.0150f) }, 4, 18);
            GameObject g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = b.Make(mirror); MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { NomiSkin.Blue, NomiSkin.Blue, NomiSkin.Blue }; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
        public static void Drop(Transform t) { foreach (MeshFilter f in t.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && f.sharedMesh.name == "FpHand") Object.Destroy(f.sharedMesh); Object.Destroy(t.gameObject); }
    }

    /// <summary>
    /// First person: the hands and the gun in front of the eyes, the sights in the middle while aiming, a scope for the sniper rifle,
    /// and in our own cars the hands on the turning wheel and working dials.
    /// </summary>
    public class FpView : MonoBehaviour
    {
        /// <summary>Everything is drawn this much smaller and nearer: it looks the same but does not stick into walls.</summary>
        const float S = 0.3f;
        class Hold { public Vector3 grip, left; public float tilt = 16f, rx = 0.017f, rz = 0.026f, lh = 0.022f, lw = 0.022f, sight, back = 0.16f; public bool two, scope; }
        static readonly Dictionary<string, Hold> holds = new Dictionary<string, Hold>
        {
            // gun space: muzzle +Z, up +Y. sight = height of the line over the sights, back = how far the gun's zero point is in front of the eye while aiming
            { "ak47",    new Hold { grip = new Vector3(0f, -0.048f, -0.068f), left = new Vector3(0f, 0.052f, 0.262f), lh = 0.026f, lw = 0.026f, sight = 0.103f, back = 0.42f, tilt = 14f } },
            { "rifle",   new Hold { grip = new Vector3(0f, -0.098f, -0.068f), left = new Vector3(0f, 0.018f, 0.235f), lh = 0.036f, lw = 0.024f, sight = 0.106f, back = 0.42f, tilt = 26f } },
            { "m4",      new Hold { grip = new Vector3(0f, -0.054f, -0.088f), left = new Vector3(0f, 0.022f, 0.215f), lh = 0.030f, lw = 0.027f, sight = 0.082f, back = 0.42f, tilt = 24f } },
            { "shotgun", new Hold { grip = new Vector3(0f, -0.112f, -0.330f), left = new Vector3(0f, -0.004f, 0.222f), lh = 0.034f, lw = 0.030f, sight = 0.116f, back = 0.70f, tilt = 12f } },
            { "sniper",  new Hold { grip = new Vector3(0f, -0.088f, -0.128f), left = new Vector3(0f, -0.046f, 0.200f), lh = 0.024f, lw = 0.024f, sight = 0.048f, back = 0.40f, tilt = 6f, scope = true } },
            { "minigun", new Hold { grip = new Vector3(0f, 0.095f, -0.358f), left = new Vector3(0f, -0.030f, -0.110f), lh = 0.04f, lw = 0.04f, sight = 0.260f, back = 0.62f, tilt = 0f } },
            { "smg",     new Hold { grip = new Vector3(0f, -0.085f, -0.128f), left = new Vector3(0f, 0.058f, 0.205f), lh = 0.034f, lw = 0.030f, sight = 0.147f, back = 0.54f, tilt = 26f } },
            { "uzi",     new Hold { grip = new Vector3(0f, -0.050f, 0.010f), left = new Vector3(0f, 0.024f, 0.160f), lh = 0.026f, lw = 0.022f, sight = 0.086f, back = 0.48f, tilt = 0f } },
            { "pistol",  new Hold { grip = new Vector3(0f, -0.046f, -0.004f), sight = 0.094f, back = 0.56f, two = true, tilt = 15f } },
            { "glock",   new Hold { grip = new Vector3(0f, -0.046f, 0.000f), sight = 0.097f, back = 0.58f, two = true, tilt = 14f } },
            { "taser",   new Hold { grip = new Vector3(0f, -0.090f, -0.020f), sight = 0.128f, back = 0.66f, two = true, tilt = 0f, rz = 0.048f, rx = 0.032f } },
            { "rpg",     new Hold { grip = new Vector3(0f, -0.115f, 0.000f), left = new Vector3(0f, -0.010f, 0.260f), lh = 0.052f, lw = 0.052f, sight = 0.175f, back = 0.42f, tilt = 8f, rx = 0.022f, rz = 0.026f } },
            { "knife",   new Hold { grip = new Vector3(0f, 0f, 0.020f), rx = 0.014f, rz = 0.018f } },
            { "bat",     new Hold { grip = new Vector3(0f, 0f, 0.020f), rx = 0.028f, rz = 0.028f } },
            { "grenade", new Hold { grip = new Vector3(0f, -0.02f, 0.03f), rx = 0.034f, rz = 0.034f } },
        };
        /// <summary>Where the left hand takes hold of a long gun (gun space); false for pistols, knives and grenades.</summary>
        public static bool LongGun(string id, out Vector3 left) { Hold h; left = Vector3.zero; if (id == null || !holds.TryGetValue(id, out h) || h.two || h.left == Vector3.zero) return false; left = h.left; return true; }
        static readonly Hold plain = new Hold { grip = new Vector3(0f, -0.11f, -0.02f), left = new Vector3(0f, -0.02f, 0.16f), sight = 0.10f, back = 0.4f, tilt = 0f, rx = 0.03f, rz = 0.045f };

        CameraRig rig; Transform view, gun, handL, handR, scope; GameObject model; CharacterRig who; string built, litFor; Material shirt; Hold hold; Vector3 muzzleAt, leftHome, lastPos;
        float ads, run, kick, kickVel, reload, swing = 9f, bob, sunIn; Vector2 sway; bool sun = true; readonly List<Renderer> rs = new List<Renderer>();
        public static FpView I { get; private set; }
        /// <summary>The gun in front of the eyes is drawn right now.</summary>
        public static bool Active { get { return I != null && I.view != null && I.view.gameObject.activeSelf; } }
        public static bool Scoped { get { return Active && I.hold != null && I.hold.scope && I.ads > 0.85f; } }
        /// <summary>Where the barrel seems to end, at its real distance (flash and tracers start there).</summary>
        public static Vector3 Muzzle { get { Transform c = I.rig.Cam.transform; return c.position + (I.gun.TransformPoint(I.muzzleAt) - c.position) / S; } }
        public static void Shot(float recoil) { if (Active) I.kickVel += 1.1f + recoil * 0.5f; }
        public static void Swing() { if (I != null) I.swing = 0f; }

        public static FpView Of(CameraRig r) { FpView f = r.GetComponent<FpView>(); if (f == null) { f = r.gameObject.AddComponent<FpView>(); f.rig = r; } I = f; return f; }

        void Build(PlayerController p, string id)
        {
            if (view != null) HandMesh.Drop(view);
            who = p.Avatar; built = id; shirt = who.shirtRenderer != null ? who.shirtRenderer.sharedMaterial : null; rs.Clear(); handL = handR = scope = null; model = null;
            view = new GameObject("FpView").transform; view.SetParent(rig.Cam.transform, false); view.localScale = Vector3.one * S; gun = new GameObject("Gun").transform; gun.SetParent(view, false);
            WeaponDef def = GameData.Weapon(id); bool melee = def == null || def.cls == WeaponClass.Melee, bare = id == "fist" || id == "rude", thrown = def != null && def.cls == WeaponClass.Thrown;
            if (!holds.TryGetValue(id, out hold)) hold = bare ? new Hold { rx = 0.008f, rz = 0.012f, tilt = 0f } : plain;
            if (!bare)
            {
                if (thrown)
                {
                    model = new GameObject("Grenade"); model.transform.SetParent(gun, false); GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
                    s.transform.SetParent(model.transform, false); s.transform.localPosition = hold.grip; s.transform.localScale = new Vector3(0.075f, 0.095f, 0.075f); s.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Cloth(new Color(0.16f, 0.22f, 0.11f));
                    MeshFactory.Box(model.transform, "Pin", hold.grip + Vector3.up * 0.055f, new Vector3(0.022f, 0.03f, 0.022f), MaterialLibrary.Metal);
                }
                else model = melee ? WeaponModelFactory.BuildMelee(id, gun) : WeaponModelFactory.BuildGun(def, gun);
                model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; Transform mz = model.transform.Find("Muzzle"); muzzleAt = mz != null ? mz.localPosition : Vector3.forward * 0.4f;
            }
            // right hand: the bar is the pistol grip
            Quaternion rq = Quaternion.Euler(hold.tilt, 0f, 0f); Vector3 hip = HipPos(def), el = new Vector3(0.23f, -0.36f, -0.05f);
            if (id == "rude") { rq = Quaternion.LookRotation(Vector3.up, Vector3.right); el = new Vector3(0.16f, -0.55f, 0.18f); hip = new Vector3(0.10f, -0.10f, 0.46f); }
            else if (id == "fist") { rq = Quaternion.Euler(-14f, 0f, 78f); el = new Vector3(0.26f, -0.30f, -0.08f); }
            else if (melee) { rq = Quaternion.LookRotation(Vector3.up, Vector3.forward); el = new Vector3(0.24f, -0.42f, 0f); }
            handR = HandMesh.Make("HandR", gun, who, hold.rx, hold.rz, Local(rq, hold.grip, hip, def, el), false, !melee && !thrown, id == "rude").transform; handR.localPosition = hold.grip; handR.localRotation = rq;
            if (id != "rude" && id != "knife" && id != "bat" && !thrown)
            {
                Vector3 lp, le = new Vector3(-0.19f, -0.40f, 0.04f); Quaternion lq; float lx = hold.lh, lz = hold.lw;
                if (id == "fist") { lp = new Vector3(-0.36f, 0.015f, -0.02f); lq = Quaternion.Euler(-14f, 0f, -78f); lx = hold.rx; lz = hold.rz; le = new Vector3(-0.26f, -0.30f, -0.08f); }
                else if (hold.two) { lp = hold.grip + rq * new Vector3(0f, -0.014f, 0.004f); lq = rq * Quaternion.Euler(0f, 12f, 0f); lx = hold.rx + 0.016f; lz = hold.rz + 0.014f; }
                else { lp = hold.left; lq = Quaternion.LookRotation(new Vector3(0.90f, 0.42f, 0f), Vector3.forward); }
                handL = HandMesh.Make("HandL", gun, who, lx, lz, Local(lq, lp, hip, def, le), true, false, false, id != "fist" && !hold.two).transform; handL.localPosition = lp; handL.localRotation = lq; leftHome = lp;
            }
            if (hold.scope) scope = ScopeRing();
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (scope == null || !r.transform.IsChildOf(scope)) rs.Add(r); }
            foreach (Transform t in view.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            sunIn = 0f; litFor = null;
        }
        /// <summary>An elbow given in eye space, seen from a hand on the gun.</summary>
        static Vector3 Local(Quaternion q, Vector3 at, Vector3 hip, WeaponDef def, Vector3 elbow) { return Quaternion.Inverse(q) * (Quaternion.Inverse(HipRot(def)) * (elbow - hip) - at); }
        static Vector3 HipPos(WeaponDef d)
        {
            if (d == null || d.id == "fist") return new Vector3(0.18f, -0.20f, 0.40f);
            switch (d.cls)
            {
                case WeaponClass.Pistol: case WeaponClass.Taser: return new Vector3(0.115f, -0.175f, 0.42f);
                case WeaponClass.SMG: return new Vector3(0.135f, -0.185f, 0.38f);
                case WeaponClass.Shotgun: return new Vector3(0.150f, -0.185f, 0.50f);
                case WeaponClass.Heavy: return d.id == "rpg" ? new Vector3(0.19f, -0.17f, 0.36f) : new Vector3(0.17f, -0.30f, 0.52f);
                case WeaponClass.Melee: return new Vector3(0.20f, -0.22f, 0.42f);
                case WeaponClass.Thrown: return new Vector3(0.19f, -0.19f, 0.42f);
                default: return new Vector3(0.145f, -0.195f, 0.33f);
            }
        }
        static Quaternion HipRot(WeaponDef d)
        {
            if (d == null || d.cls == WeaponClass.Melee || d.cls == WeaponClass.Thrown) return Quaternion.identity;
            return d.cls == WeaponClass.Pistol || d.cls == WeaponClass.Taser ? Quaternion.Euler(-2f, -5f, 2f) : Quaternion.Euler(-5f, -6f, 3f);
        }

        /// <summary>The sniper's scope: a black plate with a round hole and fine hairlines.</summary>
        Transform ScopeRing()
        {
            const int N = 64; List<Vector3> v = new List<Vector3>(); List<int> t = new List<int>(); float r = 0.105f;   // the picture is 13 degrees high
            for (int i = 0; i <= N; i++) { float a = i * Mathf.PI * 2f / N; Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); v.Add(d * r); v.Add(d * 6f); if (i < N) { int k = i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); } }
            System.Action<float, float, float, float> bar = (x0, y0, x1, y1) => { int k = v.Count; v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x0, y1)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x1, y0)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); };
            float h = r * 0.002f, f = r * 0.011f, g0 = r * 0.04f, g1 = r * 0.5f; bar(-r, -h, -g0, h); bar(g0, -h, r, h); bar(-h, -r, h, -g0); bar(-h, g0, h, r); bar(-r, -f, -g1, f); bar(g1, -f, r, f); bar(-f, -r, f, -g1);
            for (int i = 1; i <= 4; i++) bar(-r * 0.027f, -i * r * 0.09f - h, r * 0.027f, -i * r * 0.09f + h);
            Mesh m = new Mesh { name = "FpHand" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); GameObject g = new GameObject("Scope"); g.transform.SetParent(view, false); g.transform.localPosition = Vector3.forward; g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = Flat(Color.black); return g.transform;
        }
        static readonly Dictionary<int, Material> flat = new Dictionary<int, Material>();
        static Material Flat(Color c, Texture2D tex = null)
        {
            Color32 k = c; int key = (k.r << 16 | k.g << 8 | k.b) * 2 + (tex != null ? 1 : 0); Material m; if (flat.TryGetValue(key, out m) && m != null) return m;
            m = new Material(MaterialLibrary.UnlitShader) { name = "FpFlat" }; m.SetColor("_BaseColor", c); if (tex != null) m.SetTexture("_BaseMap", tex); flat[key] = m; return m;
        }

        /// <summary>Called by the camera after it has moved.</summary>
        public void Tick(bool first, bool aiming)
        {
            GameManager g = GameManager.I; PlayerController p = g != null ? g.Player : null; Vehicle car = p != null ? p.CurrentVehicle : null;
            Wheel(first ? car : null, p);
            bool on = first && p != null && p.Avatar != null && p.Combat != null && p.Combat.enabled && !p.Scripted && !p.Flying && !p.IsSwimming && g.Phase != GamePhase.Dead && !Justice.PlayerLocked && (car == null ? p.FunSeat == null : p.VehicleAim);
            bool rude = on && aiming && !p.Combat.HasGunInHand; string id = on ? rude ? "rude" : p.Combat.EquippedId : null;
            if (on && (id == null || id == "fist" && swing > 0.9f)) on = false;
            if (on && (view == null || built != id || who != p.Avatar || who.shirtRenderer != null && who.shirtRenderer.sharedMaterial != shirt)) Build(p, id);
            float dt = Mathf.Min(0.05f, Time.deltaTime); swing += dt;
            if (view == null) return;
            if (view.gameObject.activeSelf != on) { view.gameObject.SetActive(on); ads = 0f; }
            if (!on) return;
            WeaponDef def = GameData.Weapon(id == "rude" ? "fist" : id); bool melee = def.cls == WeaponClass.Melee, canAds = !melee && def.cls != WeaponClass.Thrown;
            bool moving = car == null && p.IsSprinting && !aiming && Time.time - PlayerCombat.LastShotTime > 0.4f;
            ads = Mathf.MoveTowards(ads, aiming && canAds && !p.Combat.IsReloading ? 1f : 0f, dt * 5.5f); run = Mathf.MoveTowards(run, moving ? 1f : 0f, dt * 5f); reload = Mathf.MoveTowards(reload, p.Combat.IsReloading ? 1f : 0f, dt * 4.5f);
            for (float rest = Mathf.Min(dt, 0.12f); rest > 0f; rest -= 0.02f) { float h = Mathf.Min(rest, 0.02f); kickVel += (-kick * 190f - kickVel * 19f) * h; kick = Mathf.Clamp(kick + kickVel * h, -0.02f, 0.14f); }
            Vector3 v = (p.transform.position - lastPos) / Mathf.Max(0.001f, dt); lastPos = p.transform.position; v.y = 0f; float sp = car != null ? 0f : Mathf.Clamp(v.magnitude, 0f, 10f); bob += dt * (sp > 0.3f ? 5.2f + sp * 0.75f : 1.4f);
            float a = ads * ads * (3f - 2f * ads), amp = (0.0022f + Mathf.Min(sp, 9f) * 0.0021f) * (1f - a * 0.88f);
            sway = Vector2.Lerp(sway, new Vector2(Mathf.Clamp(GInput.GetAxis("Mouse X"), -3f, 3f), Mathf.Clamp(GInput.GetAxis("Mouse Y"), -3f, 3f)), 1f - Mathf.Exp(-9f * dt));
            Vector3 pos = HipPos(def); Quaternion rot = HipRot(def);
            if (id == "rude") { pos = new Vector3(0.10f, -0.10f, 0.46f); rot = Quaternion.identity; }
            if (canAds) { pos = Vector3.Lerp(pos, new Vector3(0f, -hold.sight, hold.back), a); rot = Quaternion.Slerp(rot, Quaternion.identity, a); }
            pos += new Vector3(Mathf.Sin(bob) * amp - sway.x * 0.005f * (1f - a * 0.7f), -Mathf.Abs(Mathf.Cos(bob)) * amp * 1.3f - sway.y * 0.004f * (1f - a * 0.7f), -kick * (0.55f - a * 0.25f));
            rot = Quaternion.Euler(-kick * 48f * (1f - a * 0.75f), -sway.x * 1.1f * (1f - a), -sway.x * 0.8f) * rot;
            if (run > 0f && !melee) { float r = Mathf.SmoothStep(0f, 1f, run); bool small = hold.two; pos += new Vector3(small ? 0.02f : -0.03f, small ? -0.05f : -0.06f, small ? -0.04f : 0.02f) * r; rot = Quaternion.Slerp(rot, small ? Quaternion.Euler(24f, -8f, 0f) : Quaternion.Euler(14f, -42f, 14f), r); }
            if (reload > 0f) { float r = Mathf.SmoothStep(0f, 1f, reload); pos += new Vector3(-0.02f, -0.045f, 0.01f) * r; rot = Quaternion.Slerp(rot, Quaternion.Euler(-16f, -14f, 26f), r); }
            if (handL != null) { float r = Mathf.Sin(Mathf.Clamp01(reload) * Mathf.PI * 0.5f); handL.localPosition = leftHome + (hold.two ? new Vector3(-0.04f, -0.16f, 0f) : new Vector3(-0.03f, -0.16f, -0.12f)) * r * (0.6f + 0.4f * Mathf.Sin(Time.time * 11f)); }
            if (melee && swing < 0.9f)
            {
                float k = Mathf.Clamp01(swing / (id == "bat" ? 0.5f : 0.34f)), s = Mathf.Sin(k * Mathf.PI), q = 1f - Mathf.Clamp01((swing - 0.6f) / 0.3f);
                if (id == "fist") pos += new Vector3(-0.12f * s, 0.09f * s - (1f - q) * 0.2f, 0.24f * s); else { pos += new Vector3(-0.30f * s, 0.05f * s, 0.12f * s); rot = Quaternion.Euler(46f * s, -26f * s, 34f * s) * rot; }
            }
            if (id == "bat") rot *= Quaternion.Euler(-58f, -8f, 0f); else if (id == "knife") rot *= Quaternion.Euler(-24f, -14f, 0f);
            Feel.Inspect(ref pos, ref rot); gun.localPosition = pos; gun.localRotation = rot;
            bool sc = Scoped; if (scope != null && scope.gameObject.activeSelf != sc) scope.gameObject.SetActive(sc); if (gun.gameObject.activeSelf == sc) gun.gameObject.SetActive(!sc);
            // the gun is inside the player's own shadow: only let shadows fall on it when the player stands in the shade
            if ((sunIn -= dt) > 0f) return;
            sunIn = 0.2f; Light l = RenderSettings.sun; int skip = (1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer) | (1 << p.gameObject.layer & ~1);
            bool lit = car == null && (l == null || !Physics.Raycast(rig.Cam.transform.position, -l.transform.forward, 160f, ~skip, QueryTriggerInteraction.Ignore));
            if (lit == sun && built == litFor) return;
            sun = lit; litFor = built; foreach (Renderer r in rs) if (r != null) r.receiveShadows = !lit;
        }

        // ------------------------------------------------------------------ at the wheel
        readonly Quaternion[] rest = new Quaternion[2]; Vehicle wheelOf; Transform turn, dash, screen, sFuel; Material sMap; TextMesh sText; float sAt; float sWide; Transform nSpeed, nRev, nFuel, nHeat; float rev, spd; Material wheelShirt; CharacterRig wheelWho;
        static Texture2D dials;
        static void Plate(Transform parent, Vector3 at, Vector2 size, float roll, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false); g.transform.localPosition = at;
            g.transform.localScale = new Vector3(size.x, size.y, 1f); g.transform.localRotation = Quaternion.Euler(0f, 0f, roll); g.GetComponent<Renderer>().sharedMaterial = m;
        }
        static Transform Needle(Transform parent, Vector2 at, float len)
        {
            Transform t = new GameObject("Needle").transform; t.SetParent(parent, false); t.localPosition = new Vector3(at.x, at.y, -0.0016f);
            Plate(t, new Vector3(0f, len * 0.42f, 0f), new Vector2(0.0017f, len), 0f, Flat(new Color(0.95f, 0.75f, 0.28f))); Plate(t, new Vector3(0f, 0f, -0.0006f), new Vector2(0.0062f, 0.0062f), 45f, Flat(new Color(0.05f, 0.05f, 0.06f))); return t;
        }

        void Wheel(Vehicle v, PlayerController p)
        {
            CarBody b = v != null ? v.body : null; if (b != null && (b.Steer == null || p == null || p.Avatar == null)) b = null;
            Material sm = b != null && p.Avatar.shirtRenderer != null ? p.Avatar.shirtRenderer.sharedMaterial : null;
            if (b == null || v != wheelOf || sm != wheelShirt || p.Avatar != wheelWho) { if (turn != null) HandMesh.Drop(turn); if (dash != null) Destroy(dash.gameObject); if (screen != null) Destroy(screen.gameObject); turn = dash = screen = null; wheelOf = null; }
            if (b == null) return;
            bool cab = b.HasSeat && !b.Astride && v.def.cls != VehicleClass.Bike;
            if (turn == null) Sit(v, p, b, cab, sm);
            // the hands go round with the wheel until the arms would cross
            float deg = Mathf.Clamp(b.SteerDeg * 0.7f, -48f, 48f); turn.localPosition = b.Steer.localPosition; turn.localRotation = cab ? Quaternion.AngleAxis(-deg, b.SteerAxis) : b.Steer.localRotation;
            if (cab) for (int i = 0; i < 2; i++) turn.GetChild(i).localRotation = Quaternion.AngleAxis(deg * 0.62f, b.SteerAxis) * rest[i];   // the elbows stay down
            GameObject right = turn.GetChild(1).gameObject; if (right.activeSelf == p.VehicleAim) right.SetActive(!p.VehicleAim);
            if (dash == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime), kmh = v.SpeedKmh, part = Mathf.Clamp01(kmh / Mathf.Max(1f, v.def.maxSpeed)) * 5f, inGear = part >= 5f ? 1f : part - Mathf.Floor(part);
            float want = kmh < 2f ? 0.9f + Mathf.Abs(GInput.GetAxisRaw("Vertical")) * 2.4f : 1.4f + inGear * 4.9f, hp = v.maxHealth > 0f ? Mathf.Clamp01(v.health / v.maxHealth) : 1f;
            if (v.ManualRev >= 0f) want = 0.4f + v.ManualRev * 6.4f;
            rev = Mathf.Lerp(rev, want, 1f - Mathf.Exp(-9f * dt)); spd = Mathf.Lerp(spd, kmh, 1f - Mathf.Exp(-12f * dt));
            nSpeed.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * Mathf.Clamp01(spd / 320f)); nRev.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * Mathf.Clamp01((rev + Mathf.Sin(Time.time * 31f) * 0.03f) / 8f));
            nFuel.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(54f, -66f, v.extras != null ? v.extras.Gauge : 0.72f)); nHeat.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Lerp(126f, 204f, hp));   // a damaged engine runs hot
            if (screen == null || (sAt -= dt) > 0f) return; sAt = 0.25f; float fu = v.extras != null ? v.extras.Gauge : 0.72f; if (sMap.mainTexture != HudUI.MiniTex) { sMap.mainTexture = HudUI.MiniTex; sMap.SetTexture("_BaseMap", HudUI.MiniTex); }
            sFuel.localScale = new Vector3(Mathf.Max(0.02f, fu), 1f, 1f); string say = "YAKIT %" + Mathf.RoundToInt(fu * 100f) + "\nMOTOR " + (hp > 0.75f ? "İYİ" : hp > 0.4f ? "YIPRANMIŞ" : hp > 0.15f ? "HASARLI" : "SERVİSE!") + "\nLASTİK " + (v.FlatTyres > 0 ? v.FlatTyres + " PATLAK" : "İYİ") + "\n" + Mathf.RoundToInt(kmh) + " KM/S"; if (sText.text != say) { sText.text = say; sText.color = hp < 0.4f || v.FlatTyres > 0 || fu < 0.12f ? new Color(1f, 0.55f, 0.3f) : new Color(0.86f, 0.94f, 1f); }
        }
        /// <summary>7.11: the screen in the middle of the dashboard: the small map, the fuel and how the car is.</summary>
        void Middle(Vehicle v, CarBody b, Vector3 eye, float k)
        {
            float x = -b.Steer.localPosition.x; screen = new GameObject("FpScreen").transform; screen.SetParent(b.Car, false); Vector3 d = dash.localPosition; screen.localPosition = new Vector3(d.x + Mathf.Clamp(x, 0.30f, 0.42f) * (d.x < 0f ? 1f : -1f), d.y - 0.012f, d.z - (v.def.id == "sport" ? 0.026f : 0f)); Vector3 to = screen.localPosition - eye; to.x *= v.def.id == "sport" ? 0f : 0.45f; to.y *= 0.4f; screen.localRotation = Quaternion.LookRotation(to);
            float w = 0.235f, h = 0.125f; sWide = 0.086f; Plate(screen, new Vector3(0f, 0f, 0.0012f), new Vector2(w + 0.012f, h + 0.012f), 0f, Flat(new Color(0.02f, 0.02f, 0.025f))); Plate(screen, Vector3.zero, new Vector2(w, h), 0f, Flat(new Color(0.045f, 0.07f, 0.12f)));
            if (sMap == null) sMap = new Material(MaterialLibrary.UnlitShader) { name = "FpMap" }; sMap.SetColor("_BaseColor", new Color(0.8f, 0.82f, 0.86f)); Plate(screen, new Vector3(-0.056f, 0f, -0.0008f), new Vector2(0.113f, 0.113f), 0f, sMap);
            float up = -HudUI.MiniAhead / HudUI.MiniRange * 0.0565f; Plate(screen, new Vector3(-0.056f, up, -0.0016f), new Vector2(0.0062f, 0.0062f), 45f, Flat(new Color(1f, 0.3f, 0.68f)));
            Plate(screen, new Vector3(0.0585f, -0.050f, -0.0008f), new Vector2(sWide + 0.004f, 0.010f), 0f, Flat(new Color(0.02f, 0.03f, 0.05f))); sFuel = new GameObject("Yakit").transform; sFuel.SetParent(screen, false); sFuel.localPosition = new Vector3(0.0585f - sWide / 2f, -0.050f, -0.0014f); Plate(sFuel, new Vector3(sWide / 2f, 0f, 0f), new Vector2(sWide, 0.007f), 0f, Flat(new Color(0.98f, 0.78f, 0.25f)));
            sText = ApartmentHouse.Text(screen, "", new Vector3(0.0165f, 0.010f, -0.0016f), 0f, 0.0125f, Color.white); sText.anchor = TextAnchor.MiddleLeft; sText.alignment = TextAlignment.Left; sText.lineSpacing = 1.15f; sAt = 0f;
            foreach (Renderer r in screen.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Handlebars: the middle of the right grip, seen from the steering head, and the direction the grip points.</summary>
        static readonly Dictionary<string, Vector3[]> bars = new Dictionary<string, Vector3[]>
        {
            { "motorcycle", new[] { new Vector3(0.309f, 0.214f, 0.044f), new Vector3(0.93f, -0.26f, -0.26f) } }, { "sportbike", new[] { new Vector3(0.280f, 0.208f, 0.022f), new Vector3(0.90f, -0.15f, -0.40f) } },
            { "chopper", new[] { new Vector3(0.343f, 0.298f, -0.023f), new Vector3(0.67f, -0.33f, -0.67f) } }, { "atv", new[] { new Vector3(0.315f, 0.209f, 0f), new Vector3(0.89f, -0.15f, -0.44f) } }, { "jetski", new[] { new Vector3(0.310f, 0.128f, -0.044f), new Vector3(0.93f, -0.16f, -0.31f) } },
        };
        void Sit(Vehicle v, PlayerController p, CarBody b, bool cab, Material sm)
        {
            wheelOf = v; wheelShirt = sm; wheelWho = p.Avatar; turn = new GameObject("FpHands").transform; turn.SetParent(b.Car, false); turn.localPosition = b.Steer.localPosition; turn.localRotation = Quaternion.identity; float k = cab ? b.SeatScale / 0.72f : 1f;
            Vector3 eye = b.Car.InverseTransformPoint(v.transform.TransformPoint(CameraRig.EyeOf(v))), ax = b.SteerAxis; float rad = b.SteerRadius;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 at; Quaternion q; float bar;
                if (cab)
                {
                    // on the rim, a little over the middle; the bar follows the rim, the wrist comes from the driver's side
                    Vector3 up = Vector3.ProjectOnPlane(Vector3.up, ax).normalized, fwd = ax.z > 0f ? ax : -ax; float an = 8f * Mathf.Deg2Rad;
                    Vector3 outw = Vector3.right * s * Mathf.Cos(an) + up * Mathf.Sin(an), tan = (up * Mathf.Cos(an) - Vector3.right * s * Mathf.Sin(an)).normalized; at = outw * rad; q = Quaternion.LookRotation((fwd - outw * 0.35f).normalized, tan); bar = 0.0145f;
                }
                else
                {
                    Vector3[] g; if (!bars.TryGetValue(v.def.id, out g)) g = bars["motorcycle"]; Vector3 along = new Vector3(g[1].x * s, g[1].y, g[1].z).normalized;
                    at = new Vector3(g[0].x * s, g[0].y, g[0].z); q = Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(0f, -0.3f, 1f), along), -along); bar = 0.021f;
                }
                Vector3 el = eye + new Vector3(0.24f * s, -0.40f, -0.02f) * k - turn.localPosition - at; float hs = cab ? Mathf.Clamp(k * 0.86f, 0.7f, 1.1f) : 1f;
                Transform h = HandMesh.Make(s < 0 ? "L" : "R", turn, p.Avatar, bar / hs, bar / hs, Quaternion.Inverse(q) * el / hs, s < 0, false, false).transform; h.localPosition = at; h.localRotation = rest[s < 0 ? 0 : 1] = q; h.localScale = Vector3.one * hs;
            }
            if (cab)
            {
                if (dials == null) dials = Resources.Load<Texture2D>("fp_dials");
                dash = new GameObject("FpDials").transform; dash.SetParent(b.Car, false); dash.localPosition = b.Steer.localPosition + (v.def.id == "sport" ? new Vector3(0f, 0.120f, 0.148f) : new Vector3(0f, 0.155f * b.SeatScale - 0.066f, 0.125f * b.SeatScale - 0.052f)); dash.localRotation = Quaternion.LookRotation(dash.localPosition - eye);
                float w = 0.262f * Mathf.Max(1f, k * 0.95f), h = w * 420f / 1024f, u = w / 1024f; Plate(dash, Vector3.zero, new Vector2(w, h), 0f, Flat(new Color(0.82f, 0.82f, 0.82f), dials));
                System.Func<float, float, Vector2> px = (x, y) => new Vector2((x / 1024f - 0.5f) * w, (0.5f - y / 420f) * h);
                nSpeed = Needle(dash, px(512f, 212f), 178f * u); nRev = Needle(dash, px(170f, 232f), 138f * u); nFuel = Needle(dash, px(854f, 232f), 124f * u); nHeat = Needle(dash, px(854f, 232f), 124f * u);
                foreach (Renderer r in dash.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Middle(v, b, eye, k);
            }
        }
    }
}
