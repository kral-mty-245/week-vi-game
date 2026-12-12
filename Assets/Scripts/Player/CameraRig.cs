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
                float sens = GameSettings.Sensitivity * 2.2f;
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
            if (Cinematic) return;
            if (GameManager.I == null) return;
            if (VehicleTarget != null && !VehicleTarget.IsAlive)
            {
                if (GameManager.I.Player != null) GameManager.I.Player.ForceExitVehicle();
            }

            if (VehicleTarget != null)
            {
                FollowVehicle();
                return;
            }
            LeaveSeat();
            if (Target == null) return;

            vehicleAlignTimer += Time.deltaTime;
            bool fp = FirstPerson || PhoneView;
            if (PhoneView != phoneHeadHidden && !FirstPerson && GameManager.I.Player != null && GameManager.I.Player.Avatar != null)
            {
                phoneHeadHidden = PhoneView;
                GameManager.I.Player.Avatar.SetFirstPerson(PhoneView);
            }
            float sensitivitySmooth = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            float targetDistance = fp ? 0f : (Aiming ? 2.15f : 4.6f);
            Distance = Mathf.Lerp(Distance, targetDistance, sensitivitySmooth);
            float anchorHeight = fp ? 1.64f : 1.5f;
            Vector3 anchor = Target.position + Vector3.up * anchorHeight;
            Quaternion rot = Quaternion.Euler(PhoneView && !FirstPerson ? Mathf.Max(Pitch, 14f) : Pitch, Yaw, 0f);

            Vector3 desired;
            if (fp)
            {
                desired = Target.position + Vector3.up * 1.64f + rot * new Vector3(0.08f, 0f, 0.12f);
            }
            else
            {
                float shoulder = Aiming ? 0.72f : 0.48f;
                desired = anchor + rot * new Vector3(shoulder, 0.05f, -Distance);
                Vector3 dir = desired - anchor;
                RaycastHit hit;
                if (!ShopPortals.ThroughDoor(anchor, desired) && Physics.SphereCast(anchor, 0.28f, dir.normalized, out hit, Distance, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    desired = anchor + dir.normalized * Mathf.Max(0.4f, hit.distance - 0.15f);
                }
            }

            float fov = fp ? 68f : (Aiming ? 49f : BaseFov);
            if (GameManager.I.InVehicle) fov = 70f;
            currentFov = Mathf.Lerp(currentFov, fov, Time.unscaledDeltaTime * 5f);
            Cam.fieldOfView = currentFov + FovOffset;

            if (!initialized)
            {
                smoothPos = desired; smoothRot = rot; initialized = true;
            }
            float follow = fp ? 24f : 14f;
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
            smoothRot = Quaternion.Slerp(smoothRot, rot, 1f - Mathf.Exp(-follow * Time.unscaledDeltaTime));
            ApplyShake();
            Vector3 outPos = smoothPos + ShakeOffset(); Quaternion outRot = smoothRot;
            if (ShopPortals.ThroughDoor(anchor, outPos)) ShopPortals.MapCamera(ref outPos, ref outRot);
            transform.position = outPos;
            transform.rotation = outRot;
        }

        static readonly bool TestRun = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcAutoStart") >= 0;
        CharacterRig seenBody; float hintIn, lastCarYaw, nearBefore; Vehicle eyeOf; Vector3 eye; bool inSeat;
        /// <summary>Where the driver's eyes are, in the vehicle's own space.</summary>
        static Vector3 EyeOf(Vehicle v)
        {
            if (v.air != null) return v.air.IsJet ? new Vector3(0f, 2.5f, 3.2f) : new Vector3(0f, 2.05f, 2.2f);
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

        void DriverView()
        {
            Transform t = VehicleTarget.transform; float carYaw = t.eulerAngles.y;
            if (eyeOf != VehicleTarget) { eyeOf = VehicleTarget; eye = EyeOf(VehicleTarget); }
            if (!inSeat) { inSeat = true; lastCarYaw = Yaw = carYaw; Pitch = 4f; nearBefore = Cam.nearClipPlane; Cam.nearClipPlane = 0.06f; }
            Yaw += Mathf.DeltaAngle(lastCarYaw, carYaw); lastCarYaw = carYaw;   // the head turns with the car
            vehicleAlignTimer += Time.deltaTime;
            if (vehicleAlignTimer > 1.4f && !GInput.GetMouseButton(1)) { Yaw = Mathf.LerpAngle(Yaw, carYaw, Time.unscaledDeltaTime * 4f); Pitch = Mathf.Lerp(Pitch, 4f, Time.unscaledDeltaTime * 4f); }
            float speed01 = Mathf.Clamp01(VehicleTarget.SpeedKmh / 220f); if (speed01 > 0.75f) shake = Mathf.Max(shake, (speed01 - 0.75f) * 0.05f);
            currentFov = Mathf.Lerp(currentFov, 68f + speed01 * 10f, Time.unscaledDeltaTime * 5f); Cam.fieldOfView = currentFov + FovOffset;
            ApplyShake();
            transform.rotation = t.rotation * Quaternion.Euler(Pitch, Mathf.DeltaAngle(carYaw, Yaw), 0f);
            transform.position = t.TransformPoint(eye) + ShakeOffset() * 0.4f;
            smoothPos = transform.position; smoothRot = transform.rotation;
        }
        void LeaveSeat() { if (!inSeat) return; inSeat = false; Cam.nearClipPlane = nearBefore; }

        void FollowVehicle()
        {
            if (FirstPerson && !PhoneView) { DriverView(); return; }
            LeaveSeat();
            Vector3 pos = VehicleTarget.transform.position;
            float speed01 = Mathf.Clamp01(VehicleTarget.SpeedKmh / 220f);
            float targetDistance = 6.4f + speed01 * 2.2f;
            float targetHeight = 2.4f;
            if (VehicleTarget.air != null) { targetDistance = VehicleTarget.air.IsJet ? 15f : 12f; targetHeight = 3.6f; }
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
            Vector3 anchor = pos + Vector3.up * 1.2f;
            // on a hill the view stays parallel to the road, slowly, so a slope does not swing the picture
            float along = Mathf.Cos((Yaw - VehicleTarget.transform.eulerAngles.y) * Mathf.Deg2Rad);
            hillPitch = Mathf.Lerp(hillPitch, VehicleTarget.SlopePitch * 0.85f * along, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
            Quaternion rot = Quaternion.Euler(Pitch + hillPitch, Yaw, 0);
            Vector3 desired = anchor + rot * new Vector3(0, targetHeight, -targetDistance);
            RaycastHit hit;
            if (Physics.SphereCast(anchor, 0.3f, (desired - anchor).normalized, out hit, Vector3.Distance(anchor, desired), ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                desired = anchor + (desired - anchor).normalized * Mathf.Max(1f, hit.distance - 0.2f);
            }
            float fov = 64f + speed01 * speed01 * 16f;
            // a faint rumble near top speed
            if (speed01 > 0.75f) shake = Mathf.Max(shake, (speed01 - 0.75f) * 0.12f);
            currentFov = Mathf.Lerp(currentFov, fov, Time.unscaledDeltaTime * 4f);
            Cam.fieldOfView = currentFov + FovOffset;
            smoothPos = Vector3.Lerp(smoothPos, desired, 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
            smoothRot = Quaternion.Slerp(smoothRot, Quaternion.LookRotation((pos + Vector3.up * 1.1f - desired).normalized, Vector3.up), 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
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
            shake = Mathf.Max(shake, amount * 0.18f);
        }

        public void Shake(float amount)
        {
            shake = Mathf.Max(shake, amount);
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
}
