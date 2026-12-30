using System.Collections;
using System;
using UnityEngine;

namespace ViceCity
{
    public class PlayerController : MonoBehaviour
    {
        public CharacterRig Avatar;
        private bool coverMode;
        public PlayerCombat Combat;
        public CameraRig Cam;
        public Vehicle CurrentVehicle;
        public float Stamina = 100f;
        public bool IsSprinting; public bool StandingStill { get { return cc != null && cc.velocity.sqrMagnitude < 0.6f; } }
        public bool IsCrouching;
        public bool IsAiming;
        public bool VehicleAim;   // aiming a firearm out of a car/bike window
        public RemotePlayer RideWith;   // online: riding as a passenger in this player's car
        public int RideSeat;
        public Vector3 RideLocal;       // position inside that vehicle (seat, or anywhere on a yacht's deck)
        public float RideYaw;           // facing relative to the vehicle
        public float RideSpeed;         // walking speed on a yacht deck (for the remote animation)
        public bool RideSitting = true;
        public bool Scripted;   // true while a cutscene moves the character directly
        public void SetScripted(bool on) { Scripted = on; if (cc != null) cc.enabled = !on; }

        private CharacterController cc;
        private float verticalVelocity;
        private float lastFallSpeed;
        private bool wasGrounded = true;
        private float stepTimer;
        private CharacterStyle style;
        private Vector3 spawnPos;
        private float spawnYaw;
        private bool built;

        public static PlayerController Create(Vector3 pos, float yaw)
        {
            GameObject go = new GameObject("Player");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            PlayerController p = go.AddComponent<PlayerController>();
            p.Build(pos, yaw);
            return p;
        }

        public void Build(Vector3 pos, float yaw)
        {
            if (built) return;
            built = true;
            spawnPos = pos; spawnYaw = yaw;
            style = new CharacterStyle();
            style.skin = new Color(0.68f, 0.46f, 0.32f);
            style.shirt = new Color(0.92f, 0.92f, 0.88f);
            style.pants = new Color(0.1f, 0.12f, 0.18f);
            style.shoes = new Color(0.05f, 0.05f, 0.06f);
            style.hair = new Color(0.04f, 0.03f, 0.03f);
            style.sunglasses = true;
            style.height = 1.0f;
            Avatar = CharacterBuilder.Build(transform, style, false, "Leo");
            Avatar.transform.localPosition = Vector3.zero;

            cc = gameObject.GetComponent<CharacterController>();
            if (cc == null) cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.88f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0, 0.94f, 0);
            cc.slopeLimit = 52f;
            cc.stepOffset = 0.38f;
            cc.skinWidth = 0.03f;

            Combat = gameObject.AddComponent<PlayerCombat>();
            Combat.Init(this, Avatar.handR);

            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Cam = cam.GetComponent<CameraRig>();
            if (Cam == null) Cam = cam.gameObject.AddComponent<CameraRig>();
            Cam.Cam = cam;
            Cam.SetTarget(transform, false);
            Cam.SnapBehind();

            if (GameManager.I != null) GameManager.I.Player = this;
        }

        /// <summary>Character switch: wears another body and returns the old one (unparented).</summary>
        public CharacterRig SwapAvatar(CharacterRig next)
        {
            CharacterRig old = Avatar;
            if (old != null) old.transform.SetParent(null, true);
            next.transform.SetParent(transform, false);
            next.transform.localPosition = Vector3.zero;
            next.transform.localRotation = Quaternion.identity;
            Avatar = next;
            if (Combat != null) Combat.SetHand(next.handR);
            if (Cam != null) next.SetFirstPerson(Cam.FirstPerson);
            return old;
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            verticalVelocity = 0f; lastFallSpeed = 0f;
            if (cc != null) cc.enabled = was;
        }

        void Update()
        {
            if (GameManager.I == null || cc == null || Scripted || Flying) return;
            if (GameManager.I.Phase == GamePhase.Dead)
            {
                if (Avatar != null) Avatar.anim.SetMove(0, true, false, false);
                return;
            }
            // tasered / handcuffed: no control
            if (Justice.PlayerLocked && CurrentVehicle == null)
            {
                MoveCharacter(Vector3.zero, false);
                if (Avatar != null) Avatar.anim.SetMove(0f, true);
                return;
            }
            if (CurrentVehicle != null)
            {
                UpdateInVehicle();
                return;
            }
            if (RideWith != null)
            {
                UpdatePassenger();
                return;
            }
            if (FunSeat != null)
            {
                if (cc != null && cc.enabled) cc.enabled = false;
                transform.position = FunSeat.position;
                Vector3 rf = FunSeat.forward; rf.y = 0f;
                if (FunTilt) transform.rotation = FunSeat.rotation; else if (rf.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(rf);
                if (Avatar != null) { Avatar.anim.SetSeated(FunWalk < 0f); Avatar.anim.SetMove(Mathf.Max(0f, FunWalk), true); }
                if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt(RidePrompt);
                return;
            }
            bool can = GameManager.I.CanControl;
            IsAiming = can && GInput.GetMouseButton(1);
            if (Avatar != null)
            {
                Avatar.anim.SetAiming(IsAiming);
                Avatar.anim.AimDir = IsAiming && Cam != null && Combat != null && Combat.HasGunInHand ? AimDirection() : Vector3.zero;
            }
            if (Avatar != null && Combat != null)
            {
                // aiming bare-handed shows the middle finger (a bat or knife is hidden for the gesture)
                bool rude = IsAiming && !Combat.HasGunInHand && !Brawl.Guard(this, IsAiming); if (!IsAiming) Brawl.Blocking = false;
                Avatar.anim.SetFlip(rude);
                Combat.SetFlipHide(rude);
            }

            UpdateInteraction(can);
            if (!can)
            {
                MoveCharacter(Vector3.zero, false);
                if (Avatar != null) Avatar.anim.SetMove(0f, cc.isGrounded, IsCrouching, IsAiming);
                return;
            }

            UpdateMovement();
            UpdateCombatInput();
            UpdateCameraKeys();
            UpdateSafety();
        }

        /// <summary>Applies horizontal motion plus gravity. Used when input is blocked so the player still falls.</summary>
        void MoveCharacter(Vector3 moveDir, bool sprint)
        {
            if (cc == null || !cc.enabled || !gameObject.activeInHierarchy) return;
            verticalVelocity += -26f * Cheats.Gravity * Time.deltaTime;
            FallCheck(); if (cc.isGrounded && verticalVelocity < 0f) { verticalVelocity = -2f; lastFallSpeed = 0f; wasGrounded = true; }
            verticalVelocity = Mathf.Max(verticalVelocity, -50f);
            Vector3 motion = moveDir * (sprint ? 1.4f : 1f) + Vector3.up * verticalVelocity;
            cc.Move(motion * Time.deltaTime);
        }

        // 7.9: jumping down from high up hurts, more with every metre
        float fallTop = -9999f, fallY; bool falling;
        /// <summary>Health lost by a fall of so many metres: nothing up to 3.6 m, a quarter from 8, half from 12, the end from about 18.</summary>
        public static float FallHurt(float metres) { float h = metres - 3.6f; return h <= 0f ? 0f : 4f + h * 5f + h * h * 0.12f; }
        void FallCheck()
        {
            float y = transform.position.y; if (falling && Mathf.Abs(y - fallY) > 3f) fallTop = y;   // moved there, not fallen
            fallY = y;
            if (!cc.isGrounded) { fallTop = falling ? Mathf.Max(fallTop, y) : y; falling = true; return; }
            if (!falling) return; falling = false; float drop = fallTop - y, byspeed = verticalVelocity * verticalVelocity / 52f + 0.6f, hurt = FallHurt(Mathf.Min(drop, byspeed));
            if (hurt <= 0f || FunModes.SoftFall || Cheats.JumpMul > 1.01f || Cheats.Gravity < 0.99f || GameManager.I == null) return;
            GameManager.I.DamagePlayer(hurt, "düşme"); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Hit, 0.8f, 0.7f);
            if (CameraRig.Instance != null) CameraRig.Instance.Shake(Mathf.Clamp01(hurt / 60f) * 0.6f);
        }

        public bool IsSwimming { get; private set; }

        void SwimMove(Vector3 moveDir, Vector3 input)
        {
            bool fast = GInput.GetKey(KeyCode.LeftShift) && Stamina > 1f && input.magnitude > 0.1f;
            float speed = (fast ? 4.6f : 2.8f) * Cheats.SpeedMul;
            if (fast && !Cheats.InfStamina) Stamina = Mathf.Max(0f, Stamina - Time.deltaTime * 9f);
            else Stamina = Mathf.Min(100f, Stamina + Time.deltaTime * 4f);
            IsSprinting = fast;
            float target = Swimmers.FloatFeet + Mathf.Sin(Time.time * 2f) * 0.05f;
            verticalVelocity = Mathf.Clamp((target - transform.position.y) * 4f, -8f, 4f);
            Vector3 flat = new Vector3(moveDir.x, 0f, moveDir.z);
            if (flat.sqrMagnitude > 0.01f)
            {
                // swim into a quay / the beach edge: climb out onto it
                RaycastHit hit;
                Vector3 probe = transform.position + flat.normalized * 0.9f + Vector3.up * 3f;
                if (Physics.Raycast(probe, Vector3.down, out hit, 5f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.point.y > Swimmers.SeaTop - 0.5f && hit.point.y - transform.position.y < 3.2f
                    && hit.collider.GetComponentInParent<PlayerController>() == null && hit.collider.GetComponentInParent<Vehicle>() == null)
                {
                    IsSwimming = false;
                    cc.enabled = false; transform.position = hit.point + Vector3.up * 0.05f; cc.enabled = true;
                    verticalVelocity = 0f;
                    return;
                }
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 6f);
            }
            if (cc.enabled) cc.Move((moveDir * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
            wasGrounded = false; lastFallSpeed = 0f;
            if (Avatar != null) { Avatar.anim.Swimming = true; Avatar.anim.SetMove(input.magnitude * speed, true, false, false); }
        }

        void UpdateMovement()
        {
            float h = GInput.GetAxisRaw("Horizontal");
            float v = GInput.GetAxisRaw("Vertical");
            Vector3 input = new Vector3(h, 0, v);
            if (input.magnitude > 1f) input.Normalize();
            Vector3 forward = Quaternion.Euler(0, Cam != null ? Cam.Yaw : transform.eulerAngles.y, 0) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0, Cam != null ? Cam.Yaw : transform.eulerAngles.y, 0) * Vector3.right;
            Vector3 moveDir = forward * input.z + right * input.x;

            if (climbT >= 0f) { Climb(); return; }
            if (FunModes.Fly(this, cc, input, ref verticalVelocity)) return;
            if (Parachute.Tick(this, cc, moveDir, input, ref verticalVelocity)) return;

            // Q = take cover (toggle): crouched behind whatever is in front, slow movement
            if (GInput.GetKeyDown(KeyCode.Q)) coverMode = !coverMode;
            bool crouchHeld = coverMode || GInput.GetKey(KeyCode.LeftControl) || GInput.GetKey(KeyCode.C);
            if (crouchHeld != IsCrouching) SetCrouch(crouchHeld);

            IsSprinting = GInput.GetKey(KeyCode.LeftShift) && !IsCrouching && Stamina > 1f && input.magnitude > 0.1f;
            float speed = IsCrouching ? 2.4f : (IsSprinting ? 9.2f : 5.3f);
            if (IsAiming) speed = Mathf.Min(speed, 3.5f);
            speed *= Cheats.SpeedMul * FunModes.Stride;

            if (IsSprinting)
            {
                if (!Cheats.InfStamina) Stamina -= Time.deltaTime * 13f * Skills.Tire; Skills.Add(0, Time.deltaTime * 0.03f);
                if (Stamina <= 0) { Stamina = 0; IsSprinting = false; }
            }
            else
            {
                Stamina = Mathf.Min(100f, Stamina + Time.deltaTime * 8f);
            }

            // deep water: swim instead of walking
            bool swim = transform.position.y < Swimmers.SeaTop - 0.4f && Swimmers.OverWater(transform.position);
            if (swim != IsSwimming)
            {
                IsSwimming = swim;
                if (swim)
                {
                    verticalVelocity = 0f; coverMode = false;
                    if (IsCrouching) SetCrouch(false);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.6f);
                }
            }
            if (IsSwimming) { falling = false; SwimMove(moveDir, input); return; }

            if (GInput.GetKeyDown(KeyCode.Space) && TryClimb()) return;
            if (cc.isGrounded && GInput.GetKeyDown(KeyCode.Space))
            {
                verticalVelocity = 8.2f * Cheats.JumpMul * FunModes.Leap;
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Footstep, 0.25f, 0.7f);
            }
            verticalVelocity += -26f * Cheats.Gravity * Time.deltaTime;
            FallCheck();
            if (cc.isGrounded && verticalVelocity < 0)
            {
                // heavy landing after a drop
                if (!wasGrounded && lastFallSpeed < -9f && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Land, Mathf.Clamp01(-lastFallSpeed / 25f) * 0.8f);
                verticalVelocity = -2f;
            }
            lastFallSpeed = verticalVelocity;
            wasGrounded = cc.isGrounded;
            verticalVelocity = Mathf.Max(verticalVelocity, -50f);

            Vector3 motion = moveDir * speed + Vector3.up * verticalVelocity, was = transform.position;
            if (cc.enabled) cc.Move(motion * Time.deltaTime);
            WatchStuck(moveDir * speed, transform.position - was, Time.deltaTime);
            if (motion.sqrMagnitude > 0.01f)
            {
                Vector3 flat = new Vector3(moveDir.x, 0, moveDir.z);
                if (flat.sqrMagnitude > 0.01f && !(Cam != null && (Cam.FirstPerson || IsAiming)))
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), Time.deltaTime * 12f);
            }
            // aiming, or seen from the own eyes: the body faces where the camera looks and steps sideways
            if (Cam != null && (Cam.FirstPerson || IsAiming)) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, Cam.Yaw, 0f), Time.deltaTime * 18f);

            if (Avatar != null) { Avatar.anim.Swimming = false; Avatar.anim.SetMove(new Vector2(h, v).magnitude * speed, cc.isGrounded, IsCrouching, IsAiming); }
            if (cc.isGrounded && input.magnitude > 0.1f)
            {
                stepTimer -= Time.deltaTime * (IsSprinting ? 1.7f : 1f);
                if (stepTimer <= 0)
                {
                    stepTimer = IsCrouching ? 0.6f : 0.43f;
                    if (AudioManager.I != null) AudioManager.I.PlayFootstep(IsSprinting);
                }
            }
            if (GameManager.I != null) GameManager.I.TotalDistance += new Vector2(cc.velocity.x, cc.velocity.z).magnitude * Time.deltaTime;
            if (cc.isGrounded && input.magnitude < 0.1f) GameManager.I.SafePosition(transform.position);
        }

        // ---- 7.7: pulling oneself up on walls, containers and low roofs
        float climbT = -1f, climbFor; Vector3 climbA, climbB;
        public bool QaClimb() { return TryClimb(); }
        bool TryClimb()
        {
            if (InteriorManager.I != null && InteriorManager.I.Inside || IsCrouching) return false; int mask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)); Vector3 f = transform.forward, p = transform.position; RaycastHit w, t; bool wall = false; w = new RaycastHit();
            foreach (float y in new[] { 0.8f, 1.5f, 2.2f }) if (Physics.Raycast(p + Vector3.up * y, f, out w, 1.05f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(w.normal.y) < 0.35f) { wall = true; break; } if (!wall) return false;
            Vector3 over = w.point - new Vector3(w.normal.x, 0f, w.normal.z).normalized * 0.4f; over.y = p.y + 3.2f; if (Physics.CheckSphere(over, 0.2f, mask, QueryTriggerInteraction.Ignore) || !Physics.Raycast(over, Vector3.down, out t, 2.4f, mask, QueryTriggerInteraction.Ignore) || t.normal.y < 0.7f) return false; float h = t.point.y - p.y; if (h < 1f || h > 2.95f) return false;
            Vector3 to = t.point + Vector3.up * 0.06f; if (Physics.CheckCapsule(to + Vector3.up * 0.4f, to + Vector3.up * 1.5f, 0.27f, mask, QueryTriggerInteraction.Ignore)) return false;
            climbA = p; climbB = to; climbT = 0f; climbFor = 0.35f + h * 0.22f; verticalVelocity = 0f; transform.rotation = Quaternion.LookRotation(-new Vector3(w.normal.x, 0f, w.normal.z)); if (Avatar != null && Avatar.Cube != null) Avatar.Cube.Play("hands_up", 1.6f); return true;
        }
        void Climb()
        {
            climbT += Time.deltaTime / climbFor; float k = Mathf.Clamp01(climbT); Vector3 q = climbA; q.y = Mathf.Lerp(climbA.y, climbB.y, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k / 0.72f))); float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.6f) / 0.4f)); q.x = Mathf.Lerp(climbA.x, climbB.x, s); q.z = Mathf.Lerp(climbA.z, climbB.z, s);
            cc.enabled = false; transform.position = q; cc.enabled = true; verticalVelocity = -1f; lastFallSpeed = 0f; if (Avatar != null) Avatar.anim.SetMove(0f, true); if (k >= 1f) { climbT = -1f; Skills.Add(3, 0.3f); }
        }

        // ---- wedged in somewhere: walking into walls on three sides without getting away puts the player back where they last walked freely
        readonly System.Collections.Generic.List<Vector3> trail = new System.Collections.Generic.List<Vector3>();
        readonly float[] blocked = new float[4];
        Vector3 stuckAt; float idle;

        void WatchStuck(Vector3 want, Vector3 moved, float dt)
        {
            if (InteriorManager.I != null && InteriorManager.I.Inside) { ClearStuck(); trail.Clear(); return; }
            want.y = 0f; moved.y = 0f;
            Vector3 pos = transform.position;
            if ((pos - stuckAt).sqrMagnitude > 6.25f) { stuckAt = pos; ClearStuck(); }
            if (want.sqrMagnitude < 1f || dt <= 0f) { idle += dt; if (idle > 6f) ClearStuck(); return; }
            idle = 0f;
            float part = Vector3.Dot(moved, want.normalized) / (want.magnitude * dt);
            if (part > 0.8f && cc.isGrounded)
            {
                if (trail.Count > 0 && (trail[trail.Count - 1] - pos).sqrMagnitude > 900f) trail.Clear();   // got here some other way
                if (trail.Count == 0 || (trail[trail.Count - 1] - pos).sqrMagnitude > 1f) { trail.Add(pos); if (trail.Count > 40) trail.RemoveAt(0); }
            }
            if (part > 0.25f) return;
            blocked[(Mathf.RoundToInt(Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg / 90f) + 4) % 4] += dt;
            int sides = 0;
            foreach (float b in blocked) if (b > 0.7f) sides++;
            if (sides < 3) return;
            ClearStuck();
            Vector3 to = Vector3.zero;
            for (int i = trail.Count - 1; i >= 0 && to == Vector3.zero; i--)
                if ((trail[i] - pos).sqrMagnitude > 9f && !Physics.CheckCapsule(trail[i] + Vector3.up * 0.7f, trail[i] + Vector3.up * 1.6f, 0.3f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) to = trail[i];
            if (to == Vector3.zero) return;
            Debug.Log("[Player] wedged at " + pos + ", back to " + to);
            trail.Clear(); Teleport(to + Vector3.up * 0.06f, transform.eulerAngles.y);
        }
        void ClearStuck() { for (int i = 0; i < 4; i++) blocked[i] = 0f; }

        /// <summary>QA: walks a little, gets walled in, pushes against all sides.</summary>
        public System.Collections.IEnumerator QaWedge()
        {
            Vector3 from = transform.position;
            for (float t = 0f; t < 2f; t += Time.deltaTime) { Vector3 a = transform.position; cc.Move((transform.forward * 5f + Vector3.down * 3f) * Time.deltaTime); WatchStuck(transform.forward * 5f, transform.position - a, Time.deltaTime); yield return null; }
            GameObject cage = new GameObject("QaCage"); cage.transform.position = transform.position;
            for (int i = 0; i < 4; i++) { BoxCollider b = cage.AddComponent<BoxCollider>(); Vector3 d = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward; b.center = d * 0.6f + Vector3.up; b.size = new Vector3(Mathf.Abs(d.x) > 0.5f ? 0.2f : 1.4f, 4f, Mathf.Abs(d.z) > 0.5f ? 0.2f : 1.4f); }
            Physics.SyncTransforms(); Vector3 held = transform.position;
            for (float t = 0f; t < 5f && (transform.position - held).magnitude < 2f; t += Time.deltaTime) { Vector3 w = Quaternion.Euler(0f, Mathf.Floor(t) * 90f, 0f) * Vector3.forward * 5f, a = transform.position; cc.Move((w + Vector3.down * 3f) * Time.deltaTime); WatchStuck(w, transform.position - a, Time.deltaTime); yield return null; }
            Debug.Log("[QA] portal wedge walked=" + (held - from).magnitude.ToString("0.0") + " freed=" + ((transform.position - held).magnitude > 2f) + " moved=" + (transform.position - held).magnitude.ToString("0.0"));
            Destroy(cage);
        }

        void UpdateCombatInput()
        {
            if (Combat == null) return;
            bool mouseDown = GInput.GetMouseButtonDown(0);
            bool mouseHeld = GInput.GetMouseButton(0);
            bool keyDown = GInput.GetKeyDown(KeyCode.F);
            bool keyHeld = GInput.GetKey(KeyCode.F);
            if (mouseDown || keyDown) Combat.TryFire(true);
            else if (mouseHeld || keyHeld) Combat.TryFire(false);
            if (GInput.GetKeyDown(KeyCode.R)) Combat.Reload();
            float scroll = GInput.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.1f) Combat.Cycle(scroll > 0 ? 1 : -1);
            for (int i = 0; i < 9; i++)
            {
                if (GInput.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) Combat.EquipSlot(i);
            }
        }

        void UpdateCameraKeys()
        {
            if (GInput.GetKeyDown(KeyCode.H) && CurrentVehicle != null) CurrentVehicle.Horn();
        }

        /// <summary>
        /// The driver on a bike is always visible; in a car they appear while aiming, leaning out of the window with the gun
        /// (or the middle finger when bare-handed). Shots can be fired while driving.
        /// </summary>
        void UpdateRider(bool can)
        {
            Vehicle v = CurrentVehicle;
            if (v == null || Avatar == null || v.def == null) return;
            bool boat = v.def.boat;
            bool bike = v.def.cls == VehicleClass.Bike && !boat;
            bool aimHeld = can && GInput.GetMouseButton(1) && !boat;
            bool gun = Combat != null && Combat.HasGunInHand;
            VehicleAim = aimHeld && gun;
            bool rude = aimHeld && !gun;
            bool cab = !bike && v.body != null && v.body.HasSeat;   // our own cars: real glass, so the driver is seen at the wheel
            bool fpv = Cam != null && Cam.FirstPerson;
            bool show = bike || aimHeld && !fpv || cab;
            if (Avatar.gameObject.activeSelf != show) Avatar.gameObject.SetActive(show);
            // seen from the own eyes: stays in the seat, FpView shows the hands and the gun
            if (fpv) { Avatar.SetFirstPerson(true, v.body == null || v.body.Steer == null); if (!bike) aimHeld = false; }
            if (Combat != null) { Combat.SetVisible(aimHeld && show); Combat.SetFlipHide(rude); }
            Avatar.anim.SetFlip(rude && show);
            if (!show) return;

            bool stands = SmallRides.Stands(v.def.id); if (stands) Avatar.anim.SetMove(0f, true);
            Avatar.anim.SetSeated(!stands, bike ? 26f : cab && !aimHeld ? v.body.Astride ? 26f : 8f : 0f);
            Avatar.transform.localScale = Vector3.one * (cab ? v.body.SeatScale : 1f);
            Avatar.anim.SetAiming(VehicleAim);
            Avatar.anim.AimDir = VehicleAim && Cam != null ? AimDirection() : Vector3.zero;
            Vector3 flatLook = Cam != null ? Cam.LookDirection : v.transform.forward;
            flatLook.y = 0f;
            if (flatLook.sqrMagnitude < 0.01f) flatLook = v.transform.forward;
            Quaternion face = Quaternion.LookRotation(flatLook.normalized, Vector3.up);
            Transform at = Avatar.transform;
            if (bike)
            {
                at.position = v.transform.TransformPoint(v.BikeSeat);
                at.rotation = aimHeld ? face : v.def.id == "skate" ? v.transform.rotation * Quaternion.Euler(0f, 68f, 0f) : v.transform.rotation;
            }
            else if (cab && !aimHeld)
            {
                at.rotation = v.body.SeatRotation;
                at.position = v.body.Seat - at.up * (0.98f * v.body.SeatScale);
            }
            else
            {
                // sit on the side the camera looks towards and lean out of that window
                float side = Vector3.Dot(flatLook.normalized, v.transform.right) >= 0f ? 1f : -1f;
                at.position = v.transform.TransformPoint(new Vector3(side * (v.def.width * 0.5f - 0.88f), 0.3f, -0.1f));
                at.rotation = Quaternion.AngleAxis(-side * 34f, v.transform.forward) * face;
            }
        }

        /// <summary>From the shoulder to what the crosshair is on (the camera looks down at the player, so its own direction points too low).</summary>
        Vector3 AimDirection()
        {
            Vector3 look = Cam.LookDirection, eye = Cam.Cam != null ? Cam.Cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 shoulder = Avatar.transform.position + Vector3.up * (CurrentVehicle != null ? 0.9f : 1.35f);
            float skip = Mathf.Max(0f, Vector3.Dot(shoulder - eye, look)) + 2.5f;
            RaycastHit hit;
            Vector3 target = eye + look * 60f;
            if (Physics.Raycast(eye + look * skip, look, out hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) target = hit.point;
            return (target - shoulder).normalized;
        }

        void ResetRider()
        {
            VehicleAim = false;
            if (Avatar == null) return;
            Avatar.transform.localPosition = Vector3.zero;
            Avatar.transform.localRotation = Quaternion.identity;
            Avatar.transform.localScale = Vector3.one;
            Avatar.anim.SetSeated(false);
            Avatar.anim.SetFlip(false);
            if (Combat != null) Combat.SetFlipHide(false);
        }

        void UpdateInVehicle()
        {
            if (CurrentVehicle == null) return;
            transform.position = CurrentVehicle.transform.position;
            StreetRaceDef raceDef = null;
            bool nearRace = GameManager.I != null && GameManager.I.Races != null && GameManager.I.Races.NearStart(out raceDef);
            if (GameManager.I != null && GameManager.I.CanControl)
            {
                // a slow phone can finish the get-in in one frame: the same EYLEM tap then read as "get out"
                if (GInput.GetKeyDown(KeyCode.E) && !StoryGuide.Asking && Time.realtimeSinceStartup - enteredAt > 0.6f)
                {
                    if (nearRace) { GameManager.I.Races.EnterNearby(); return; }
                    ExitCurrentVehicle();
                    return;
                }
                if (GInput.GetKeyDown(KeyCode.H)) CurrentVehicle.Horn();
                if (GInput.GetKeyDown(KeyCode.Comma)) CurrentVehicle.Radio(-1);
                if (GInput.GetKeyDown(KeyCode.Period)) CurrentVehicle.Radio(1);
            }
            if (GameManager.I != null && GameManager.I.Hud != null)
            {
                bool racing = GameManager.I.Races != null && GameManager.I.Races.Racing;
                string prompt = racing
                    ? ""
                    : nearRace && raceDef != null
                        ? "[E]  Yarışa katıl · " + raceDef.name + "     [H]  Korna"
                        : (GInput.Mobile ? "[İN]  Araçtan in" : "[E]  Araçtan in   [H]  Korna   [O]  Uzun far   [Q]  Radyo   [B]  Kamera   [Sağ tık]  Nişan");
                GameManager.I.Hud.SetPrompt(CurrentVehicle != null && GameManager.I.CanControl ? prompt : "");
            }
            if (Avatar != null) Avatar.anim.SetMove(0f, true, false, false);
            bool canAct = GameManager.I != null && GameManager.I.CanControl;
            UpdateRider(canAct);
            if (canAct && VehicleAim && Combat != null)
            {
                if (GInput.GetMouseButtonDown(0) || GInput.GetKeyDown(KeyCode.F)) Combat.TryFire(true);
                else if (GInput.GetMouseButton(0) || GInput.GetKey(KeyCode.F)) Combat.TryFire(false);
            }
            UpdateSafety();
        }

        void UpdateInteraction(bool can)
        {
            string prompt = "";
            if (StoryGuide.Asking) return;   // a story step asks for this very button
            if (InteriorManager.I != null && InteriorManager.I.Inside)
            {
                if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt(InteriorManager.I.Interact(can, transform.position));
                return;
            }
            if (can && GameManager.I != null)
            {
                MissionSystem ms = GameManager.I.Missions;
                if (ms != null && ms.HasStartMarker)
                {
                    float d = Vector3.Distance(transform.position, ms.StartMarker);
                    if (d < 4.8f)
                    {
                        prompt = "[E]  Görevi başlat · " + ms.StartTitle;
                        if (GInput.GetKeyDown(KeyCode.E)) { ms.TryStartNearby(); return; }
                    }
                }
                if (ms != null && ms.Active && ms.CurrentObjective != null && ms.CurrentObjective.type == ObjectiveType.Interact)
                {
                    float d = Vector3.Distance(transform.position, ms.CurrentObjective.target);
                    if (d < Mathf.Max(3.2f, ms.CurrentObjective.radius))
                    {
                        prompt = "[E]  " + ms.CurrentObjective.text;
                        if (GInput.GetKeyDown(KeyCode.E)) { ms.InteractNearby(); return; }
                    }
                }
                if (ms != null && ms.Active && ms.CurrentObjective != null && ms.CurrentObjective.type == ObjectiveType.CareerShift)
                {
                    float d = Vector3.Distance(transform.position, ms.CurrentObjective.target);
                    if (d < 5f)
                    {
                        prompt = "[E]  Vardiyaya başla";
                        if (GInput.GetKeyDown(KeyCode.E)) { GameManager.I.Phone.OpenCareerShift(ms.CurrentObjective.targetId); return; }
                    }
                }
                if (GameManager.I.Races != null)
                {
                    StreetRaceDef raceDef;
                    if (GameManager.I.Races.NearStart(out raceDef) && raceDef != null)
                    {
                        prompt = "[E]  Sokak yarışı · " + raceDef.name + "  (araca bin)";
                        if (GInput.GetKeyDown(KeyCode.E)) { GameManager.I.Races.EnterNearby(); return; }
                    }
                }
                if (GameManager.I.City != null)
                {
                    if (HomeManager.I != null && HomeManager.I.NearEntrance(transform.position))
                    {
                        prompt = "[E]  Sahil Apartmanı  ·  eve gir";
                        if (GInput.GetKeyDown(KeyCode.E)) { HomeManager.I.EnterLobby(); return; }
                        if (DoorPush.Pushing(this, HomeManager.I.EntrancePos)) { DoorPush.Swing(HomeManager.I.EntrancePos); HomeManager.I.EnterLobby(); return; }   // 5.0: walk into the door
                    }
                    ShopInstance shop = GameManager.I.City.NearestShop(transform.position, 3.8f);
                    if (shop != null && CityPlus.Closed(shop)) { if (string.IsNullOrEmpty(prompt)) prompt = CityPlus.ClosedText(shop); shop = null; }
                    if (shop != null && ShopPortals.Live && InteriorManager.I != null && InteriorManager.I.Handles(shop.kind))
                    {
                        // the door is open: just walk in
                        int ps = WalkIns.Security(shop);
                        if (string.IsNullOrEmpty(prompt)) prompt = shop.name + "  ·  kapıdan gir" + (ps > 0 ? "   ·   Güvenlik " + WalkIns.Stars(ps) : "");
                        shop = null;
                    }
                    if (shop != null)
                    {
                        if (string.IsNullOrEmpty(prompt)) prompt = "[E]  " + shop.name + " · " + GameData.ShopNames[shop.kind];
                        if (InteriorManager.I != null && InteriorManager.I.Handles(shop.kind))
                        {
                            int sec = WalkIns.Security(shop);
                            prompt = "[E]  " + shop.name + "  ·  içeri gir" + (sec > 0 ? "   ·   Güvenlik " + WalkIns.Stars(sec) : "");
                            if (GInput.GetKeyDown(KeyCode.E)) { InteriorManager.I.EnterAny(shop); return; }
                            if (DoorPush.Pushing(this, shop.entrance, shop.center)) { DoorPush.Swing(shop.entrance); InteriorManager.I.EnterAny(shop); return; }   // 5.0: walk into the door
                        }
                        else if (GInput.GetKeyDown(KeyCode.E)) { GameManager.I.Shop.Open(shop); return; }
                    }
                }
                // online: get in a friend's car as a passenger (up to 4 in a car, 2 on a bike)
                if (NetSession.I != null && NetSession.I.Status == NetSession.State.InSession)
                {
                    RemotePlayer rc = NetSession.I.NearestRideable(transform.position, 5f);
                    if (rc != null)
                    {
                        int seat = NetSession.I.FreeSeat(rc);
                        prompt = seat > 0 ? "[E]  Yolcu ol · " + rc.DisplayName : rc.DisplayName + " · araç dolu";
                        if (seat > 0 && GInput.GetKeyDown(KeyCode.E)) { StartRide(rc, seat); return; }
                    }
                }
                Vehicle near = Vehicle.Nearest(transform.position, 4.4f);
                if (near != null)
                {
                    if (string.IsNullOrEmpty(prompt)) prompt = "[E]  " + (near.def != null ? near.def.name : "Araç");
                    if (GInput.GetKeyDown(KeyCode.E)) { BeginEnterVehicle(near); return; }
                }
            }
            if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt(prompt);
        }

        // ------------------------------------------------------------------ online passenger

        public void StartRide(RemotePlayer driver, int seat)
        {
            RideWith = driver; RideSeat = seat;
            RideLocal = RemotePlayer.SeatLocal(driver.CarDef, seat);
            RideYaw = 0f; RideSpeed = 0f;
            RideSitting = !RemotePlayer.IsYacht(driver.CarDef);   // on a yacht you stand and can walk around
            if (IsCrouching) SetCrouch(false);
            cc.enabled = false;
            verticalVelocity = 0f;
            if (Avatar != null) Avatar.anim.SetSeated(true, driver.CarDef != null && driver.CarDef.cls == VehicleClass.Bike ? 26f : 0f);
            if (GameManager.I != null) GameManager.I.Notify(driver.DisplayName + " ile yolculuk · inmek için [E]", UITheme.Cyan);
        }

        public void StopRide()
        {
            RemotePlayer d = RideWith;
            RideWith = null;
            if (Avatar != null) { Avatar.anim.SetSeated(false); Avatar.anim.SetAiming(false); ResetRider(); }
            IsAiming = false;
            Vector3 p = transform.position;
            if (d != null)
            {
                float side = d.CarDef != null ? d.CarDef.width * 0.5f + 1.1f : 1.6f;
                p = d.transform.position + d.transform.right * (RideSeat % 2 == 1 ? side : -side);
            }
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 0.05f;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, transform.eulerAngles.y, 0));
            cc.enabled = true;
        }

        /// <summary>
        /// Rides in the friend's vehicle (moved by their packets). In a car / bike: sits in the seat and can aim and
        /// shoot out of the window. On a yacht: walks around the deck and inside the cabin (kept inside the hull, so
        /// nobody falls off), sits down / stands up with crouch.
        /// </summary>
        void UpdatePassenger()
        {
            RemotePlayer d = RideWith;
            if (d == null || !d.InCar) { StopRide(); return; }
            bool can = GameManager.I.CanControl;
            bool yacht = RemotePlayer.IsYacht(d.CarDef);
            RideSpeed = 0f;
            if (yacht && can)
            {
                if (GInput.GetKeyDown(KeyCode.C)) RideSitting = !RideSitting;
                if (!RideSitting)
                {
                    Vector2 input = new Vector2(GInput.GetAxisRaw("Horizontal"), GInput.GetAxisRaw("Vertical"));
                    if (input.sqrMagnitude > 1f) input.Normalize();
                    if (input.sqrMagnitude > 0.01f)
                    {
                        // camera-relative, converted into the yacht's local space
                        Vector3 fwd = Cam != null ? Cam.LookDirection : transform.forward; fwd.y = 0f; fwd.Normalize();
                        Vector3 right = Vector3.Cross(Vector3.up, fwd);
                        Vector3 worldMove = (fwd * input.y + right * input.x);
                        Vector3 localMove = Quaternion.Inverse(d.transform.rotation) * worldMove;
                        localMove.y = 0f;
                        float speed = GInput.GetKey(KeyCode.LeftShift) ? 5.2f : 3.2f;
                        RideLocal += localMove * speed * Time.deltaTime;
                        RideYaw = Mathf.Atan2(localMove.x, localMove.z) * Mathf.Rad2Deg;
                        RideSpeed = speed * input.magnitude;
                    }
                    float hx, z0, z1, dy; RemotePlayer.DeckArea(d.CarDef, out hx, out z0, out z1, out dy);
                    RideLocal = new Vector3(Mathf.Clamp(RideLocal.x, -hx, hx), dy, Mathf.Clamp(RideLocal.z, z0, z1));
                }
            }
            transform.SetPositionAndRotation(d.transform.TransformPoint(RideLocal), d.transform.rotation * Quaternion.Euler(0f, RideYaw, 0f));
            IsAiming = can && GInput.GetMouseButton(1);
            if (Avatar != null)
            {
                Avatar.anim.SetSeated(RideSitting, d.CarDef != null && d.CarDef.cls == VehicleClass.Bike ? 26f : 0f);
                if (!RideSitting) Avatar.anim.SetMove(RideSpeed, true, false, IsAiming);
                Avatar.anim.SetAiming(IsAiming);
            }
            string hint = yacht ? (RideSitting ? "[E]  Yattan in   ·   [C]  Kalk" : "[E]  Yattan in   ·   [C]  Otur") : "[E]  Araçtan in";
            if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt(can ? hint : "");
            if (!can) return;
            if (GInput.GetKeyDown(KeyCode.E)) { StopRide(); return; }
            UpdateCombatInput();
        }

        void SetCrouch(bool crouch)
        {
            IsCrouching = crouch;
            if (cc == null) return;
            cc.height = crouch ? 1.25f : 1.88f;
            cc.center = crouch ? new Vector3(0, 0.63f, 0) : new Vector3(0, 0.94f, 0);
        }

        private CarJack jack;

        /// <summary>Walks to the door, opens it, throws out the driver (if any) and gets in. Bikes and boats are entered directly.</summary>
        float enteredAt = -10f;

        public void BeginEnterVehicle(Vehicle v)
        {
            if (v == null) return;
            if (Calm.On && (v.isTank || v.def != null && v.def.id == "tank")) { Calm.Tell("tank kullanılmaz."); return; }
            if (Calm.On && v.driver == null && !v.missionTarget && (v.crew != null ? v.crew.HasDriver : v.isAI)) { Calm.Tell("kimse arabasından indirilmez. Park etmiş bir araba seç."); return; }
            if (CarLock.Locked(v)) { CarLock.Try(this, v); return; }
            if (!CarJack.HasDoor(v) && !CarJack.ClimbsOn(v) || v.driver != null || !v.IsAlive) { EnterVehicle(v); return; }
            if (jack == null) jack = gameObject.AddComponent<CarJack>();
            if (jack.Busy) return;
            jack.Begin(this, v);
        }

        public void EnterVehicle(Vehicle v)
        {
            if (v == null) return;
            CarProxy proxy = v.GetComponent<CarProxy>();
            if (proxy != null) proxy.Claim();   // a car the online host drives: take it over
            if (!v.Enter(this)) return;
            CurrentVehicle = v;
            enteredAt = Time.realtimeSinceStartup;
            if (GameManager.I != null) GameManager.I.TipOnce("car", "Radyo istasyonunu değiştirmek için [Q] tuşuna bas. Araçtan inmek için [E].");
            if (cc != null) cc.enabled = false;
            if (Avatar != null && !(v.def.cls == VehicleClass.Bike || v.body != null && v.body.HasSeat)) Avatar.gameObject.SetActive(false);   // seen at the wheel: stays
            if (Combat != null) Combat.SetVisible(false);
            if (Cam != null) Cam.SetVehicle(v);
            if (GameManager.I != null)
            {
                GameManager.I.OnVehicleStolen(v);
                if (GameManager.I.Hud != null) GameManager.I.Hud.SetVehicleMode(true);
            }
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx2D(Sfx.CarDoor, 0.7f);
                AudioManager.I.PlaySfx2D(Sfx.EngineStart, 0.55f, UnityEngine.Random.Range(0.95f, 1.05f));
            }
        }

        public void ExitCurrentVehicle(bool force = false)
        {
            if (CurrentVehicle == null) return;
            Vehicle v = CurrentVehicle;
            if (!force && v.def != null && v.def.boat && !v.CanExitHere())
            {
                GameManager.I.Notify("Denizde inemezsin: iskeleye ya da kıyıya yaklaş.", UITheme.Amber);
                return;
            }
            bool jump = v.air != null && v.air.Height > 25f && !GameManager.I.OnlineMode; if (jump) Parachute.Lent = true;
            if (!force && !jump && v.air != null && v.air.Height > 4f)
            {
                GameManager.I.Notify("Çok alçaktasın: ya yere in ya da 25 metrenin üstünden atla.", UITheme.Amber);
                return;
            }
            Vector3 exit = v.ExitPoint; if (jump) { exit = v.transform.position - v.transform.right * (v.def.width * 0.5f + 2.5f) + Vector3.down * 2.5f; verticalVelocity = -14f; }
            CurrentVehicle = null;
            if (v.driver == this) v.Exit();
            if (cc != null) cc.enabled = true;
            transform.position = exit;
            ResetRider();
            if (Avatar != null) Avatar.gameObject.SetActive(true);
            if (Combat != null) Combat.SetVisible(true);
            if (Cam != null) { Cam.SetVehicle(null); Cam.SetTarget(transform, false); Cam.SnapBehind(); }
            if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.SetVehicleMode(false);
            if (AudioManager.I != null)
            {
                AudioManager.I.SetEngine(false, 0f);
                AudioManager.I.CarRadioOff();
                AudioManager.I.SetSkid(0f);
                AudioManager.I.PlaySfx2D(Sfx.CarDoor, 0.7f);
            }
            // climbs out visibly (only from a standing vehicle and on the driver's side)
            bool seat = v.def != null && (v.def.cls == VehicleClass.Bike && !v.def.boat || (CarJack.HasDoor(v) || v.def.id == "kart") && v.body != null && v.body.HasSeat);
            if (force || !seat || !v.IsAlive || v.SpeedKmh > 12f || v.transform.InverseTransformPoint(exit).x > 0f) return;
            transform.rotation = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f);
            if (jack == null) jack = gameObject.AddComponent<CarJack>();
            jack.BeginExit(this, v);
        }

        /// <summary>A friend's passenger sits on the real seat; after everybody has moved, so nobody trails behind the car (7.9).</summary>
        void LateUpdate()
        {
            RemotePlayer d = RideWith; if (d == null || !d.InCar || GameManager.I == null || !GameManager.I.OnlineMode) return;
            transform.SetPositionAndRotation(d.transform.TransformPoint(RideLocal), d.transform.rotation * Quaternion.Euler(0f, RideYaw, 0f));
            if (Avatar != null && RideSitting && !IsAiming) RemotePlayer.SitOn(d.CarBody, Avatar, RideSeat); else if (Avatar != null && Avatar.transform.localScale != Vector3.one) { Avatar.transform.localScale = Vector3.one; Avatar.transform.localPosition = Vector3.zero; Avatar.transform.localRotation = Quaternion.identity; }
        }

        public void LookAt(Vector3 p) { p -= transform.position; p.y = 0f; if (p.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(p), Time.deltaTime * 10f); }

        /// <summary>Back to normal after climbing in or out was cut short or finished.</summary>
        public void StandUp() { ResetRider(); if (Avatar != null && CurrentVehicle == null) Avatar.gameObject.SetActive(true); if (Combat != null && CurrentVehicle == null) Combat.SetVisible(true); }

        /// <summary>Thrown out of a car or off a bike: the body is flying or lying on the road.</summary>
        public bool Flying { get; private set; }

        public void ThrownFrom(Vehicle v, Vector3 velocity, float hurt)
        {
            if (v == null || CurrentVehicle != v || Avatar == null || Flying) return;
            bool bike = v.def.cls == VehicleClass.Bike;
            Vector3 from = v.transform.TransformPoint(bike ? new Vector3(0f, 0.25f, 0.2f) : new Vector3(-0.2f, v.def.height * 0.35f, v.def.length * 0.16f));
            Quaternion rot = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f);
            ExitCurrentVehicle(true);
            if (cc != null) cc.enabled = false;
            transform.SetPositionAndRotation(from, rot);
            Flying = true;
            StartCoroutine(Fly(v, velocity, hurt));
        }

        IEnumerator Fly(Vehicle v, Vector3 velocity, float hurt)
        {
            Justice.Lock(9f);
            if (Combat != null) Combat.SetVisible(false);
            CharacterRig rig = Avatar; Ragdoll rd = Ragdoll.Of(rig);
            rd.Activate(velocity, transform.right * Mathf.Clamp(velocity.magnitude * 0.45f, 2f, 9f));
            if (v != null)
            {
                Collider[] mine = rig.GetComponentsInChildren<Collider>(), car = v.GetComponentsInChildren<Collider>();
                foreach (Collider a in mine) foreach (Collider b in car) if (a != null && b != null) Physics.IgnoreCollision(a, b, true);
            }
            if (Cam != null) Cam.Target = rig.hips;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Scream, transform.position, 0.6f, 0.95f);
            if (GameManager.I != null) GameManager.I.DamagePlayer(hurt, "kaza");
            float t = 0f;
            while (t < 7f && rd.Active && GameManager.I != null && GameManager.I.Phase != GamePhase.Dead && !rd.Standing && !(t > 1.1f && rd.StillTime > 0.45f)) { t += Time.deltaTime; yield return null; }
            bool dead = GameManager.I != null && GameManager.I.Phase == GamePhase.Dead;
            while (dead && GameManager.I != null && GameManager.I.Phase == GamePhase.Dead) yield return null;
            if (!dead && rd != null && rd.Active) rd.Deactivate(transform);
            verticalVelocity = 0f; lastFallSpeed = 0f;
            if (Cam != null) Cam.Target = transform;
            if (cc != null && CurrentVehicle == null) cc.enabled = true;
            Flying = false;
            Justice.Lock(dead ? 0f : 1.1f);   // getting up
            if (Combat != null && CurrentVehicle == null) Combat.SetVisible(true);
        }

        public void ForceExitVehicle()
        {
            if (CurrentVehicle != null) ExitCurrentVehicle(true);
        }

        /// <summary>Fun rides (ferris wheel, carousel): the player sits on this transform until it is cleared.</summary>
        public Transform FunSeat; public bool FunTilt; public float FunWalk = -1f;   /* below 0 = sits, else stands or walks at this speed (on the bus) */
        public string RidePrompt = "";
        public void EndRide(Vector3 exit, float yaw) { FunSeat = null; if (Avatar != null) Avatar.anim.SetSeated(false); Teleport(exit, yaw); }

        /// <summary>5.0: walked through a shop door: the same step continues on the other side (ShopPortals).</summary>
        public void PortalMove(Matrix4x4 m)
        {
            if (cc != null) cc.enabled = false;
            transform.position = m.MultiplyPoint3x4(transform.position);
            transform.rotation = m.rotation * transform.rotation;
            if (cc != null) cc.enabled = true;
            if (Cam != null) Cam.PortalShift(m);
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            RideWith = null;   // respawn / teleport ends an online ride
            if (cc != null) cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (cc != null) cc.enabled = true;
            verticalVelocity = 0;
            if (Cam != null) { Cam.SnapBehind(); Cam.Yaw = yaw; }
        }

        public void Respawn(Vector3 pos)
        {
            if (CurrentVehicle != null) ForceExitVehicle();
            Teleport(pos, 0f);
            Stamina = 100;
            if (GameManager.I != null) GameManager.I.LastSafePosition = pos;
        }

        void UpdateSafety()
        {
            if (InteriorManager.I != null && InteriorManager.I.Inside) return;
            if (transform.position.y < -8f)
            {
                Vector3 p = spawnPos;
                if (GameManager.I != null) p = GameManager.I.CityStart;
                Teleport(p, 0f);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.7f);
            }
            if (GameManager.I != null && GameManager.I.City != null && GameManager.I.City.Built && !(OrtakoyMap.PlayerInside || OrtakoyMap.GameMode || NomiCity.On))
            {
                // the world now reaches far out to sea (the far island lies east of the city)
                Vector3 pos = transform.position;
                const float X0 = -1300f, X1 = 2150f, Z0 = -1000f; float Z1 = CityGenerator.NorthZ1 + 200f;
                bool outside = pos.x > X1 || pos.x < X0 || pos.z > Z1 || pos.z < Z0;
                if (outside && CurrentVehicle != null && CurrentVehicle.rb != null)
                {
                    // turn a boat around at the edge of the playable sea instead of teleporting the player
                    Vector3 c = CurrentVehicle.transform.position;
                    c.x = Mathf.Clamp(c.x, X0 + 10f, X1 - 10f); c.z = Mathf.Clamp(c.z, Z0 + 10f, Z1 - 10f);
                    CurrentVehicle.transform.position = c;
                    CurrentVehicle.rb.linearVelocity = Vector3.zero;
                }
                else if (outside && pos.x < 2300f) { Vector3 c = new Vector3(Mathf.Clamp(pos.x, X0 + 2f, X1 - 2f), pos.y, Mathf.Clamp(pos.z, Z0 + 2f, Z1 - 2f)); TeleportTo(c, transform.eulerAngles.y + 180f); GameManager.I.Notify("Akıntı çok güçlü, geri dön.", UITheme.Cyan); }
                else if (outside) Teleport(GameManager.I.City.SpawnPoint, 0f);
            }
        }

        public void HealVisual()
        {
            if (Combat != null) Combat.RefreshModel();
        }

        public void SetOutfit(Color shirt, Color pants)
        {
            if (Avatar != null) { Avatar.SetShirt(shirt); Avatar.SetPants(pants); }
            Wardrobe.Keep(shirt, pants);
        }
    }
}
