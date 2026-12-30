using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Another online player as seen on this device: a character (or the car / bike they drive) moved smoothly from
    /// the 15 Hz state packets, a name tag, their gunfire, and a hit box. Shooting it sends the damage to that player.
    /// </summary>
    public class RemotePlayer : MonoBehaviour, IDamageable
    {
        public ulong Id;
        public string DisplayName = "Oyuncu";

        CharacterRig rig;
        CapsuleCollider body;
        GameObject car;
        string carId = "";
        bool carIsBike;
        TextMesh nameTag;
        Renderer tagRenderer;

        NetSession.PlayerState last;
        bool has;
        Vector3 vel;
        float lastRecv;
        Vector3 renderPos;
        Quaternion renderRot = Quaternion.identity;
        float fireTimer;

        public bool InCar { get { return has && last.Has(NetSession.FCar) && car != null; } }
        public VehicleDef CarDef { get; private set; }
        /// <summary>Id of the player whose car this one sits in as a passenger (ulong.MaxValue = none).</summary>
        public ulong RidingWith { get { return has && last.Has(NetSession.FRide) ? last.rideHost : ulong.MaxValue; } }
        public int Seat { get { return has && last.Has(NetSession.FRide) ? last.seat : 0; } }

        /// <summary>Cars and boats take 4 (driver + 3), bikes 2.</summary>
        public static int SeatCount(VehicleDef def)
        {
            if (def == null) return 1;
            if (def.cls == VehicleClass.Bike && !def.boat) return 2;
            if (IsYacht(def)) return 5;   // captain + 4 who can walk around on board
            CarModels.Data d = CarModels.For(def.id); if (d != null && d.Has("surucu") && d.Has("kisi") && !def.boat) return Mathf.Clamp((int)d.F("kisi", 4f), 2, 4);   // only real seats: nobody hangs behind a two-seater
            return 4;
        }

        CarBody carBody; public CarBody CarBody { get { return car != null ? carBody : null; } }
        /// <summary>Puts a body on the real seat of one of our own cars, sized like the driver. False: this car has no such seats.</summary>
        public static bool SitOn(CarBody b, CharacterRig r, int seat)
        {
            if (b == null || !b.HasSeat || r == null) return false; Transform t = r.transform; float k = b.SeatScale; t.localScale = Vector3.one * k;
            t.SetPositionAndRotation(b.Car.TransformPoint(b.SeatLocal(Mathf.Clamp(seat, 0, 3)) + Vector3.up * ((b.Astride ? 0f : 0.2f * k) - 0.98f * k)), b.Car.rotation); r.anim.SetMove(0f, true); r.anim.SetSeated(true, b.Astride ? 26f : 8f); return true;
        }

        public static bool IsYacht(VehicleDef def) { return def != null && def.id == "yacht"; }

        /// <summary>Yacht deck walking area in the yacht's local space (x half-width, z min / max, deck height).</summary>
        public static void DeckArea(VehicleDef def, out float halfX, out float zMin, out float zMax, out float y)
        {
            halfX = def.width * 0.4f; zMin = -def.length * 0.45f; zMax = def.length * 0.4f; y = 1.08f;
        }

        /// <summary>Where a seat is inside the vehicle (local space, feet of a seated character). 0 = driver, 1 = front passenger, 2-3 = back.</summary>
        public static Vector3 SeatLocal(VehicleDef def, int seat)
        {
            if (def == null) return Vector3.zero;
            if (def.cls == VehicleClass.Bike && !def.boat) return seat == 0 ? new Vector3(0, -0.03f, -0.1f) : new Vector3(0, 0.02f, -0.62f);
            if (IsYacht(def))
            {
                float hx, z0, z1, dy; DeckArea(def, out hx, out z0, out z1, out dy);
                float[] zs = { z1 * 0.3f, z0 * 0.85f, z0 * 0.85f, z1 * 0.85f, z1 * 0.85f };
                float[] xs = { 0f, -hx * 0.5f, hx * 0.5f, -hx * 0.4f, hx * 0.4f };
                int i = Mathf.Clamp(seat, 0, 4);
                return new Vector3(xs[i], dy, zs[i]);
            }
            // same height the game uses for the driver's own body (head stays inside the roof)
            float x = def.width * 0.22f, y = def.boat ? 0.55f : -0.36f, front = -0.15f, back = -def.length * 0.2f;
            switch (seat)
            {
                case 0: return new Vector3(-x, y, front);
                case 1: return new Vector3(x, y, front);
                case 2: return new Vector3(-x, y, back);
                default: return new Vector3(x, y, back);
            }
        }
        public bool IsDead { get { return has && last.Has(NetSession.FDead); } }
        /// <summary>A state packet has arrived (until then the position is meaningless).</summary>
        public bool HasState { get { return has; } }
        /// <summary>The station this player's car radio plays (-1 = off / not driving).</summary>
        public int RadioStation { get { return has && last.Has(NetSession.FCar) && last.radio != 255 ? last.radio : -1; } }

        public static RemotePlayer Create(ulong id)
        {
            GameObject go = new GameObject("RemotePlayer_" + id);
            RemotePlayer rp = go.AddComponent<RemotePlayer>();
            rp.Id = id;
            rp.Build();
            return rp;
        }

        void Build()
        {
            CharacterStyle style = CharacterBuilder.RandomStyle(new System.Random((int)(Id * 7919 + 13)));
            rig = CharacterBuilder.Build(transform, style, false, "RemoteAvatar");
            rig.transform.localPosition = Vector3.zero;

            body = gameObject.AddComponent<CapsuleCollider>();
            body.height = 1.85f; body.radius = 0.34f; body.center = new Vector3(0, 0.92f, 0);
            Rigidbody rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;

            GameObject t = new GameObject("NameTag");
            t.transform.SetParent(transform, false);
            t.transform.localPosition = new Vector3(0, 2.25f, 0);
            nameTag = t.AddComponent<TextMesh>();
            nameTag.font = UITheme.Display;
            nameTag.fontSize = 48;
            nameTag.characterSize = 0.05f;
            nameTag.anchor = TextAnchor.MiddleCenter;
            nameTag.alignment = TextAlignment.Center;
            nameTag.color = new Color(0f, 0.9f, 1f);
            nameTag.text = DisplayName;
            tagRenderer = t.GetComponent<Renderer>();
            if (nameTag.font != null) tagRenderer.sharedMaterial = nameTag.font.material;

            gameObject.SetActive(true);
            SetVisible(false);
        }

        public void SetIdentity(string name, Color32 shirt)
        {
            DisplayName = string.IsNullOrEmpty(name) ? "Oyuncu" : name;
            if (nameTag != null) nameTag.text = DisplayName;
            if (rig != null) rig.SetShirt(shirt);
        }

        string worn = "";
        /// <summary>The body was exchanged: put the clothes on again.</summary>
        public void Redress() { string s = worn; worn = ""; Dress(s); }
        /// <summary>7.7: hat, coat, bag ... and whether that player is NOMI.</summary>
        public void Dress(string look)
        {
            if (rig == null || look == worn) return; worn = look ?? ""; if (worn.EndsWith(",1") && worn.Split(',').Length == 7 && !NomiSkin.Is(rig)) NomiSkin.Apply(rig); Outfit.Dress(rig, worn);
        }

        public void Push(NetSession.PlayerState s)
        {
            float now = Time.unscaledTime;
            vel = s.vel;
            if (vel.sqrMagnitude > 90f * 90f) vel = Vector3.zero;   // teleport
            bool first = !has;
            last = s; lastRecv = now; has = true;
            if (first || (renderPos - s.pos).sqrMagnitude > 30f * 30f) { renderPos = s.pos; renderRot = TargetRot(s); }
            if (s.vehicle != carId) SetCar(s.vehicle);
        }

        Quaternion TargetRot(NetSession.PlayerState s)
        {
            return s.Has(NetSession.FCar) ? Quaternion.Euler(s.vehEuler) : Quaternion.Euler(0, s.yaw, 0);
        }

        void SetCar(string id)
        {
            carId = id ?? "";
            if (car != null) { Destroy(car); car = null; }
            carIsBike = false;
            CarDef = null;
            if (carId.Length == 0) return;
            VehicleDef def = GameData.Vehicle(carId);
            CarDef = def;
            if (def == null) return;
            car = new GameObject("RemoteCar_" + carId);
            car.transform.SetParent(transform, false);
            VehicleFactory.BuildVisual(car.transform, def); carBody = car.GetComponent<CarBody>();
            ModelLibrary.DressVehicle(car.transform, def);
            BoxCollider bc = car.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, def.height * 0.5f, 0);
            bc.size = new Vector3(def.width, def.height, def.length);
            carIsBike = def.cls == VehicleClass.Bike && !def.boat; carBox = bc; plateGo.Clear(); Look();
        }

        // ---- 7.11: watching without playing, and the look of this player's car
        public bool Watching { get; private set; }
        public void SetWatching(bool on) { Watching = on; if (on) { SetVisible(false); body.enabled = false; if (tagRenderer != null) tagRenderer.enabled = false; if (car != null) SetCar(""); } }
        string[] look; Light glow; readonly List<GameObject> plateGo = new List<GameObject>(); BoxCollider carBox;
        public void SetLook(string[] q) { if (q.Length < 6) return; look = q; Look(); }
        static Color Hex(string s) { Color c; return s.Length == 6 && ColorUtility.TryParseHtmlString("#" + s, out c) ? c : Color.clear; }
        void Look()
        {
            if (look == null || car == null || look[1] != carId) return; Color p = Hex(look[2]), n = Hex(look[3]); int f; int.TryParse(look[4], out f);
            if (carBody != null) { if (p.a > 0f) carBody.SetPaint(p); carBody.Film(Mathf.Clamp(f, 0, 3)); if (!carIsBike && CarDef != null && !CarDef.boat) CarExtras.PlateOn(carBody, CarDef, CarExtras.CleanPlate(look[5]), car.layer, plateGo); }
            if (glow != null) { Destroy(glow.gameObject); glow = null; } if (n.a > 0f) { glow = new GameObject("Neon").AddComponent<Light>(); glow.transform.SetParent(car.transform, false); glow.transform.localPosition = new Vector3(0f, 0.25f, 0f); glow.type = LightType.Point; glow.color = n; glow.range = 4.5f; glow.intensity = 3f; glow.shadows = LightShadows.None; }
        }

        void SetVisible(bool v)
        {
            if (rig != null && rig.gameObject.activeSelf != v) rig.gameObject.SetActive(v);
        }

        string danceClip; float danceTill;
        /// <summary>7.7: a gesture from the wheel.</summary>
        public void Emote(string clip)
        {
            if (rig == null || InCar || !FieldKit.Known(clip)) return; CubeAnimator a = rig.GetComponent<CubeAnimator>(); if (a == null) return; Debug.Log("[Net] hareket " + clip);
            if (clip.StartsWith("dance")) { danceClip = clip; danceTill = Time.time + 20f; a.BaseOverride = clip; } else { danceClip = null; a.BaseOverride = null; a.Play(clip); }
        }

        void Update()
        {
            if (danceClip != null && (Time.time > danceTill || last.speed > 0.4f || InCar)) { danceClip = null; CubeAnimator da = rig != null ? rig.GetComponent<CubeAnimator>() : null; if (da != null) da.BaseOverride = null; }
            if (!has || Watching) return; if (carBox != null && carBox.isTrigger != NetSession.NoRam) carBox.isTrigger = NetSession.NoRam;
            IgnoreLocalPlayer();
            float dt = Time.deltaTime;
            float age = Time.unscaledTime - lastRecv;

            // passenger: sits in a seat of the driver's car (the local player's own car when we are the driver)
            if (last.Has(NetSession.FRide) && UpdateRide()) { UpdateFire(dt); UpdateTag(); return; }
            if (UpdateFun(dt)) { UpdateTag(); return; }

            // a player who stopped sending (pause menu, app in background) just stands still
            // dead reckoning: the sender's own velocity carries the body forward between packets (30 a second), so
            // only a short smoothing is needed; far off (lag spike) it snaps
            Vector3 predicted = last.pos + vel * Mathf.Min(age, 0.3f);
            if ((renderPos - predicted).sqrMagnitude > 12f * 12f) renderPos = predicted;
            renderPos = Vector3.Lerp(renderPos, predicted, 1f - Mathf.Exp(-22f * dt));
            renderRot = Quaternion.Slerp(renderRot, TargetRot(last), 1f - Mathf.Exp(-18f * dt));
            transform.SetPositionAndRotation(renderPos, renderRot);

            bool inCar = last.Has(NetSession.FCar) && car != null;
            body.enabled = !inCar;
            bool seated = inCar && !carIsBike && !last.Has(NetSession.FAim) && carBody != null && carBody.HasSeat && !last.Has(NetSession.FDead);   // real glass: the friend is seen at the wheel
            bool showBody = !inCar || carIsBike || last.Has(NetSession.FAim) || seated; if (rig != null && !seated && rig.transform.localScale != Vector3.one) { rig.transform.localScale = Vector3.one; rig.transform.localRotation = Quaternion.identity; }
            SetVisible(showBody);
            if (rig != null && rig.anim != null && showBody)
            {
                if (seated) SitOn(carBody, rig, 0);
                else if (inCar)
                {
                    rig.transform.localPosition = new Vector3(0, carIsBike ? 0.55f : 0.35f, carIsBike ? -0.15f : -0.2f);
                    rig.transform.localRotation = Quaternion.identity;
                    rig.anim.SetSeated(true, carIsBike ? 26f : 0f);
                }
                else
                {
                    rig.transform.localPosition = Vector3.zero;
                    rig.anim.SetSeated(false);
                    rig.anim.SetMove(last.speed, last.Has(NetSession.FGround), last.Has(NetSession.FCrouch), last.Has(NetSession.FAim));
                }
                rig.anim.SetAiming(last.Has(NetSession.FAim));
                rig.anim.SetDead(last.Has(NetSession.FDead));
            }

            UpdateFire(dt);
            UpdateTag();
        }

        Transform funRoot; Vector3 funAt; float funYaw;
        /// <summary>7.7: sits or stands in the same train, bus or aircraft as on that player's own device.</summary>
        bool UpdateFun(float dt)
        {
            Transform root; Vector3 at; float yaw, walk; if (last.Has(NetSession.FCar) || !OnlineFun.Seat(Id, out root, out at, out yaw, out walk)) { funRoot = null; return false; }
            if (root != funRoot || (at - funAt).sqrMagnitude > 16f) { funRoot = root; funAt = at; funYaw = yaw; } float k = 1f - Mathf.Exp(-9f * dt); funAt = Vector3.Lerp(funAt, at, k); funYaw = Mathf.LerpAngle(funYaw, yaw, k); LateUpdate();
            body.enabled = false; SetVisible(true); if (rig != null && rig.anim != null) { rig.transform.localPosition = Vector3.zero; rig.transform.localRotation = Quaternion.identity; rig.anim.SetSeated(walk < 0f); rig.anim.SetMove(Mathf.Max(0f, walk), true); rig.anim.SetAiming(false); rig.anim.SetDead(last.Has(NetSession.FDead)); } return true;
        }
        Transform rideRoot; CarBody rideBody;
        void LateUpdate()
        {
            if (rideRoot != null && has && last.Has(NetSession.FRide))
            {
                // the car has its final place of this frame only now: sit exactly in it instead of one frame behind
                renderPos = rideRoot.TransformPoint(last.rideLocal); renderRot = rideRoot.rotation * Quaternion.Euler(0f, last.rideYaw, 0f); transform.SetPositionAndRotation(renderPos, renderRot);
                if (rig != null && rig.anim != null && !last.Has(NetSession.FAim) && !last.Has(NetSession.FDead)) SitOn(rideBody, rig, Mathf.Max(1, last.seat)); return;
            }
            if (funRoot == null) return; renderPos = funRoot.TransformPoint(funAt); renderRot = funRoot.rotation * Quaternion.Euler(0f, funYaw, 0f); transform.SetPositionAndRotation(renderPos, renderRot); }

        bool UpdateRide()
        {
            NetSession net = NetSession.I; rideRoot = null; rideBody = null;
            if (net == null) return false;
            Transform host = null; VehicleDef def = null;
            if (last.rideHost == net.LocalId)
            {
                GameManager g = GameManager.I;
                if (g != null && g.Player != null && g.Player.CurrentVehicle != null) { host = g.Player.CurrentVehicle.transform; def = g.Player.CurrentVehicle.def; rideBody = g.Player.CurrentVehicle.body; }
            }
            else
            {
                RemotePlayer d = net.Find(last.rideHost);
                if (d != null && d.InCar) { host = d.transform; def = d.CarDef; rideBody = d.CarBody; }
            }
            if (host == null) return false; rideRoot = host; if (rideBody != null && !rideBody.HasSeat) rideBody = null; if (rig != null) rig.transform.localScale = Vector3.one;
            Vector3 p = host.TransformPoint(last.rideLocal);
            Quaternion rot = host.rotation * Quaternion.Euler(0f, last.rideYaw, 0f);
            transform.SetPositionAndRotation(p, rot);
            renderPos = p; renderRot = rot;
            // shootable through the window, except inside our own car (its physics body would be shoved by the capsule)
            body.enabled = last.rideHost != net.LocalId;
            SetVisible(true);
            if (rig != null && rig.anim != null)
            {
                rig.transform.localPosition = Vector3.zero;
                rig.transform.localRotation = Quaternion.identity;
                bool bike = def != null && def.cls == VehicleClass.Bike && !def.boat;
                bool deck = IsYacht(def) && last.seat > 0;
                bool sit = !deck || last.Has(NetSession.FCrouch);
                rig.anim.SetSeated(sit, bike ? 26f : 0f);
                if (!sit) rig.anim.SetMove(last.speed, true, false, last.Has(NetSession.FAim));
                rig.anim.SetAiming(last.Has(NetSession.FAim));
                rig.anim.SetDead(last.Has(NetSession.FDead));
            }
            return true;
        }

        Collider ignoredFor;

        /// <summary>
        /// Players walk through each other (everyone spawns on the same spot, and a kinematic capsule lifted the
        /// local player onto the other's head). Bullets still hit the capsule: raycasts ignore this rule.
        /// </summary>
        void IgnoreLocalPlayer()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) return;
            Collider cc = g.Player.GetComponent<CharacterController>();
            if (cc == null || cc == ignoredFor) return;
            Physics.IgnoreCollision(cc, body, true);
            ignoredFor = cc;
        }

        void UpdateFire(float dt)
        {
            if (!last.Has(NetSession.FFire) || !last.Has(NetSession.FGun) || last.Has(NetSession.FDead)) { fireTimer = 0f; return; }
            fireTimer -= dt;
            if (fireTimer > 0f) return;
            fireTimer = 0.14f;
            Vector3 origin = rig != null && rig.handR != null && rig.gameObject.activeSelf ? rig.handR.position : transform.position + Vector3.up * 1.4f;
            Vector3 dir = Quaternion.Euler(last.aimPitch * 0.6f, last.yaw, 0) * Vector3.forward;
            Vector3 end = origin + dir * 45f;
            RaycastHit hit;
            if (Physics.Raycast(origin + dir * 0.6f, dir, out hit, 45f, ~(1 << 2), QueryTriggerInteraction.Ignore)) end = hit.point;
            Color c = new Color(1f, 0.8f, 0.35f);
            VFX.Muzzle(origin, dir, c);
            VFX.Tracer(origin, end, c);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, origin, 0.7f);
        }

        void UpdateTag()
        {
            Camera cam = Camera.main;
            if (cam == null || nameTag == null) return;
            Vector3 to = nameTag.transform.position - cam.transform.position;
            float d = to.magnitude;
            bool show = d < 160f && !OnlineFun.Hidden(Id);
            if (tagRenderer.enabled != show) tagRenderer.enabled = show;
            if (!show) return;
            nameTag.transform.position = transform.position + Vector3.up * (InCar ? 2.9f : 2.25f);
            nameTag.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            float s = Mathf.Clamp(d / 18f, 0.6f, 4f);
            nameTag.transform.localScale = Vector3.one * s;
        }

        // ------------------------------------------------------------------ IDamageable

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            // only the local player's own shots count (AI bullets on this device must not hurt real players)
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || source == null) return;
            if (source != g.Player.gameObject && !source.transform.IsChildOf(g.Player.transform)) return;
            if (NetSession.I == null || IsDead || Watching || OnlineFun.NoHarm || NetSession.NoDamage) return;
            float dmg = amount * (InCar ? 0.35f : 1f);
            NetSession.I.SendHit(Id, dmg);
            VFX.Blood(point, normal);
        }
    }
}
