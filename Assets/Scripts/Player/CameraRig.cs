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

        private float shake;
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

            if (GInput.GetKeyDown(KeyCode.B) && !GInput.GetKey(KeyCode.M) && GameManager.I.CanControl && VehicleTarget == null)
            {
                FirstPerson = !FirstPerson;
                if (GameManager.I.Player != null && GameManager.I.Player.Avatar != null)
                    GameManager.I.Player.Avatar.SetFirstPerson(FirstPerson);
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

        void FollowVehicle()
        {
            Vector3 pos = VehicleTarget.transform.position;
            float speed01 = Mathf.Clamp01(VehicleTarget.SpeedKmh / 220f);
            float targetDistance = 6.4f + speed01 * 2.2f;
            float targetHeight = 2.4f;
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
                Yaw = Mathf.LerpAngle(Yaw, targetYaw, Time.unscaledDeltaTime * 1.2f);
                Pitch = Mathf.Lerp(Pitch, 10f, Time.unscaledDeltaTime * 1.2f);
            }
            Vector3 anchor = pos + Vector3.up * 1.2f;
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0);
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
