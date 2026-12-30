using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Somebody in a story scene: Kaan, NOMI (whoever of the two is played right now) or a person made for the mission.</summary>
    public class StoryActor
    {
        public enum Doing { None, Walk, Follow, Ride }
        public string name; public Color color = Color.white; readonly int lead = -1; GameObject body; CharacterRig rig; CubeAnimator cube;
        public Doing Mode { get; private set; }
        Vector3 goal; float speed = 1.6f; bool arrived = true; Vehicle car; Transform face; float nextShot; GameObject prop; readonly List<Vector3> path = new List<Vector3>();
        Vector3 lastPlayer; float stuckFar; Vector3 rideSeat, rideSize = Vector3.zero;
        public StoryFoe Target; public bool Fights = true; bool gunOut;

        public StoryActor(int lead, string name, Color c) { this.lead = lead; this.name = name; color = c; }
        public StoryActor(string name, Color c, CharacterRig r, GameObject go) { this.name = name; color = c; rig = r; body = go; }

        public bool IsPlayer { get { return lead >= 0 && CharacterSwitch.ActiveIndex == lead; } }
        public Transform T { get { return lead < 0 ? (body != null ? body.transform : null) : IsPlayer ? GameManager.I.Player.transform : CharacterSwitch.Twin != null ? CharacterSwitch.Twin.transform : null; } }
        public CharacterRig Rig { get { return lead < 0 ? rig : IsPlayer ? GameManager.I.Player.Avatar : CharacterSwitch.TwinRig; } }
        public Vector3 Pos { get { return T != null ? T.position : Vector3.zero; } }
        public Vector3 Head
        {
            get
            {
                CharacterRig r = Rig; if (r == null || r.head == null || !r.gameObject.activeInHierarchy) return Pos + Vector3.up * 1.6f;
                if (r.headRenderers.Count > 0 && r.headRenderers[0] != null && r.headRenderers[0].enabled)
                {
                    Bounds b = r.headRenderers[0].bounds; foreach (Renderer x in r.headRenderers) if (x != null && x.enabled) b.Encapsulate(x.bounds);
                    Vector3 c = b.center; float y = c.y - Pos.y; if (y > 0.4f && y < 2.4f) return c;
                }
                return r.head.position + Vector3.up * 0.18f;
            }
        }
        public bool Seated { get { return Rig != null && Rig.anim != null && Rig.anim.Seated; } }
        public bool Riding { get { return Mode == Doing.Ride; } }
        public bool Arrived { get { return arrived; } }
        CubeAnimator Cube
        {
            get
            {
                CharacterRig r = Rig; if (r == null) return null;
                if (cube == null || !cube.transform.IsChildOf(r.transform)) cube = r.GetComponentInChildren<CubeAnimator>(true);
                return cube;
            }
        }

        static int Solid { get { return ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); } }

        /// <summary>Stands here at once.</summary>
        public StoryActor At(Vector3 p, float yaw)
        {
            if (T == null) return this;
            if (Riding) Unride();
            if (IsPlayer)
            {
                PlayerController pl = GameManager.I.Player;
                if (pl.CurrentVehicle != null) pl.ForceExitVehicle();
                bool s = pl.Scripted; pl.Teleport(p, yaw); if (s) pl.SetScripted(true);
            }
            else { T.position = p; T.rotation = Quaternion.Euler(0f, yaw, 0f); }
            arrived = true; if (Mode == Doing.Walk) Mode = Doing.None;
            path.Clear(); lastPlayer = GameManager.I.Player.transform.position; face = null;
            return this;
        }
        public StoryActor Go(Vector3 p, float sp = 1.6f) { goal = p; speed = sp; arrived = false; Mode = Doing.Walk; face = null; return this; }
        public void Warp()
        {
            if (arrived) return;
            Vector3 d = goal - Pos; d.y = 0f;
            float y = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : T.eulerAngles.y;
            At(goal, y); SetMove(0f);
        }
        public void Stop() { if (Mode == Doing.Walk) Mode = Doing.None; arrived = true; SetMove(0f); }
        public StoryActor Face(Transform t) { face = t; return this; }
        public StoryActor Face(StoryActor a) { face = a != null ? a.T : null; return this; }
        public StoryActor Turn(Vector3 at) { face = null; Vector3 d = at - Pos; d.y = 0f; if (d.sqrMagnitude > 0.001f) T.rotation = Quaternion.LookRotation(d); return this; }
        /// <summary>A looping pose (null = normal).</summary>
        public StoryActor Clip(string c) { if (Cube != null) Cube.BaseOverride = c; return this; }
        public StoryActor Play(string c, float rate = 1f) { if (Cube != null) Cube.Play(c, rate); return this; }
        public StoryActor Sit(bool on) { if (Rig != null && Rig.anim != null) Rig.anim.SetSeated(on); return this; }
        public void Say(bool on) { if (Rig != null && Rig.anim != null) Rig.anim.SetTalking(on); }
        void SetMove(float s) { if (Rig != null && Rig.anim != null) Rig.anim.SetMove(s, true, false, gunOut); }

        /// <summary>Something in the right hand: a weapon id, "levye" (crowbar), "canta" (bag) or "paket".</summary>
        public StoryActor Prop(string weapon)
        {
            NoProp();
            if (Rig == null || Rig.handR == null) return this;
            WeaponDef d = GameData.Weapon(weapon);
            prop = new GameObject("StoryProp"); Transform t = prop.transform; t.SetParent(Rig.handR, false);
            if (weapon == "levye")
            {
                Material m = MaterialLibrary.Cloth(new Color(0.75f, 0.12f, 0.1f));
                MeshFactory.Box(t, "Bar", new Vector3(0f, -0.05f, 0.22f), new Vector3(0.035f, 0.035f, 0.75f), m, false);
                MeshFactory.Box(t, "Hook", new Vector3(0f, -0.01f, 0.61f), new Vector3(0.035f, 0.11f, 0.05f), m, false);
            }
            else if (weapon == "canta")
            {
                Material m = MaterialLibrary.Cloth(new Color(0.13f, 0.15f, 0.12f));
                MeshFactory.Box(t, "Bag", new Vector3(0f, -0.3f, 0f), new Vector3(0.26f, 0.32f, 0.6f), m, false);
                MeshFactory.Box(t, "Strap", new Vector3(0f, -0.08f, 0f), new Vector3(0.04f, 0.14f, 0.3f), m, false);
            }
            else if (weapon == "paket")
                MeshFactory.Box(t, "Parcel", new Vector3(0f, -0.16f, 0.06f), new Vector3(0.3f, 0.24f, 0.3f), MaterialLibrary.Cloth(new Color(0.72f, 0.55f, 0.35f)), false);
            else if (d != null) { if (d.cls == WeaponClass.Melee) WeaponModelFactory.BuildMelee(d.id, t); else WeaponModelFactory.BuildGun(d, t); }
            return this;
        }
        public void NoProp() { if (prop != null) UnityEngine.Object.Destroy(prop); prop = null; }
        public StoryActor Aim(bool on)
        {
            gunOut = on;
            if (Rig != null && Rig.anim != null) { Rig.anim.SetAiming(on); Rig.anim.SetMove(0f, true, false, on); }
            return this;
        }

        public void Follow()
        {
            if (IsPlayer || T == null || Riding) return;
            Mode = Doing.Follow; path.Clear(); lastPlayer = GameManager.I.Player.transform.position; face = null;
        }
        public void Free()
        {
            Target = null; face = null;
            if (T == null) { Mode = Doing.None; car = null; return; }
            if (Riding) Unride();
            Mode = Doing.None; arrived = true; Clip(null); NoProp(); Aim(false); SetMove(0f);
            if (!(IsPlayer && GameManager.I.InVehicle)) Sit(false);
        }
        public void Remove() { NoProp(); if (body != null) UnityEngine.Object.Destroy(body); body = null; rig = null; }

        // ---------------------------------------------------------------- cars and boats
        public void Ride(Vehicle v, Vector3? seat = null)
        {
            if (v == null || T == null || IsPlayer) return;
            if (Riding) Unride();
            car = v; Mode = Doing.Ride;
            rideSeat = seat ?? (v.def.boat ? new Vector3(0.75f, 0.55f, -0.6f) : v.def.cls == VehicleClass.Bike ? new Vector3(0f, 0.62f, -0.5f) : new Vector3(0.38f, -0.08f, 0.02f));
            T.SetParent(v.transform, false); T.localPosition = rideSeat; T.localRotation = Quaternion.identity;
            NoProp(); Aim(false); Sit(true);
            // our own cars have a real cabin: everybody is made small enough for the seat, like the driver
            if (seat == null && !v.def.boat && v.def.cls != VehicleClass.Bike && v.body != null && v.body.HasSeat && Rig != null && Rig.anim != null) { rideSize = T.localScale; CarBody.SitIn(v.body, T, Rig, 1); }
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarDoor, v.transform.position, 0.6f);
        }
        public void Unride()
        {
            if (T == null) { Mode = Doing.None; car = null; return; }
            Vector3 p = car != null ? car.transform.position + car.transform.right * (car.def.width * 0.5f + 0.8f) : T.position;
            float yaw = car != null ? car.transform.eulerAngles.y : T.eulerAngles.y;
            T.SetParent(null, true); if (rideSize != Vector3.zero) { T.localScale = rideSize; rideSize = Vector3.zero; } T.rotation = Quaternion.Euler(0f, yaw, 0f); T.position = Ground(p, p.y + 1.5f);
            car = null; Mode = Doing.None; Sit(false);
        }

        static Vector3 Ground(Vector3 p, float fromY)
        {
            RaycastHit h;
            if (Physics.Raycast(new Vector3(p.x, fromY, p.z), Vector3.down, out h, 7f, Solid, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
            return p;
        }

        // ---------------------------------------------------------------- every frame
        public bool autoLeave = true;
        public void Tick(float dt)
        {
            Transform t = T;
            if (t == null || Rig == null) return;
            if (IsPlayer && !GameManager.I.Player.Scripted) { if (Mode != Doing.None) { Mode = Doing.None; arrived = true; } return; }
            if (Riding)
            {
                if (car == null || !car.IsAlive || lead >= 0 && autoLeave && !StoryMode.InScene && GameManager.I.Player.CurrentVehicle != car) { Unride(); Follow(); }
                return;
            }
            if (Mode == Doing.Walk) { if (Step(goal, speed, dt, 0.14f)) { arrived = true; Mode = Doing.None; SetMove(0f); } }
            else if (Mode == Doing.Follow && !StoryMode.InScene) FollowTick(dt);
            if (Mode != Doing.Walk && face != null)
            {
                Vector3 d = face.position - t.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d), dt * 6f);
            }
        }

        bool Step(Vector3 to, float sp, float dt, float reach)
        {
            Transform t = T; Vector3 d = to - t.position; d.y = 0f;
            float m = d.magnitude;
            if (m <= reach) return true;
            Vector3 p = t.position + d / m * Mathf.Min(m, sp * dt);
            Vector3 g = Ground(p, t.position.y + 1.1f);
            p.y = Mathf.MoveTowards(t.position.y, g.y, dt * 5f);
            t.position = p;
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d), dt * 10f);
            SetMove(sp);
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        void FollowTick(float dt)
        {
            GameManager g = GameManager.I; Transform t = T; Vector3 pp = g.Player.transform.position;
            Vehicle pv = g.Player.CurrentVehicle;
            if (pv != null)
            {
                pp = pv.transform.position; stuckFar += dt; lastPlayer = pp;
                if (Vector3.Distance(pp, t.position) < 3.4f || stuckFar > 2.2f) { Ride(pv); stuckFar = 0f; }
                else Step(pp, 6.5f, dt, 1.5f);
                return;
            }
            stuckFar = 0f;
            float dist = Vector3.Distance(pp, t.position);
            if ((pp - lastPlayer).magnitude > 18f) { lastPlayer = pp; WarpNear(); return; }   // through a door, a lift, a checkpoint
            if ((pp - lastPlayer).magnitude > 0.6f) { path.Add(pp); lastPlayer = pp; if (path.Count > 90) path.RemoveAt(0); }
            if (Fights) Fight(dt);   // shoots at the nearest enemy it can see while it keeps up with the player
            if (dist > 45f) { WarpNear(); return; }
            if (Target != null && Target.fists) return;
            if (dist > (Target != null ? 5f : 2.4f) && path.Count > 0)
            {
                while (path.Count > 1 && Flat(path[0] - t.position) < 0.9f) path.RemoveAt(0);
                Step(path[0], dist > 9f ? 7.6f : dist > 5f ? 5.4f : 2.6f, dt, 0.5f);
                if (Flat(path[0] - t.position) < 0.9f) path.RemoveAt(0);
            }
            else
            {
                SetMove(0f);
                if (Target == null) { Vector3 d = pp - t.position; d.y = 0f; if (d.sqrMagnitude > 0.3f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d), dt * 3f); }
            }
        }

        void WarpNear()
        {
            Transform p = GameManager.I.Player.transform; Vector3 q = p.position - p.forward * 1.6f + p.right * 0.7f;
            if (Physics.Linecast(p.position + Vector3.up, q + Vector3.up, Solid, QueryTriggerInteraction.Ignore)) q = p.position - p.forward * 0.4f;
            T.position = Ground(q, p.position.y + 1.2f); path.Clear();
        }

        void Fight(float dt)
        {
            StoryFoe best = null; float bd = 32f;
            foreach (StoryFoe f in StoryMode.I.Foes)
            {
                if (f == null || f.IsDead || f.idle) continue;
                float d = Vector3.Distance(f.transform.position, Pos);
                if (d < bd && StoryFoe.Clear(Pos + Vector3.up * 1.5f, f.transform.position + Vector3.up * 1.2f, f.transform)) { bd = d; best = f; }
            }
            Target = best;
            bool arms = best != null && !best.fists;
            if (arms != gunOut) { gunOut = arms; if (arms) Prop("pistol"); else NoProp(); Rig.anim.SetAiming(arms); }
            if (best == null) return;
            Vector3 to = best.transform.position - Pos; to.y = 0f;
            T.rotation = Quaternion.Slerp(T.rotation, Quaternion.LookRotation(to), dt * 9f);
            if (best.fists)
            {
                if (bd > 1.6f) Step(best.transform.position, 4.6f, dt, 1.3f);
                else
                {
                    SetMove(0f);
                    if (Time.time > nextShot) { nextShot = Time.time + 1f; if (Cube != null) Cube.PlayPunch(); best.TakeDamage(9f, best.transform.position + Vector3.up, -to, false, T.gameObject); }
                }
                return;
            }
            if (Time.time < nextShot) return;
            nextShot = Time.time + UnityEngine.Random.Range(0.45f, 0.95f);
            Vector3 a = Pos + Vector3.up * 1.45f + T.forward * 0.6f, b = best.transform.position + Vector3.up * 1.2f;
            bool hit = UnityEngine.Random.value < Mathf.Lerp(0.6f, 0.25f, bd / 32f);
            if (!hit) b += UnityEngine.Random.insideUnitSphere * 1.2f;
            VFX.Tracer(a, b, new Color(1f, 0.85f, 0.5f));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, a, 0.7f);
            if (hit) best.TakeDamage(26f, b, -to.normalized, false, T.gameObject);
        }
    }

    /// <summary>An armed (or bare-fisted) opponent of a mission. Goes for the player or the partner, whoever is closer.</summary>
    public class StoryFoe : MonoBehaviour, IDamageable
    {
        static int ids; readonly int idN = ++ids;
        public CharacterRig rig; CharacterController cc; public float hp = 100f, damage = 6f; public bool fists, police, idle;
        float nextShot, vy, retarget, stuck; Vector3 side, lastPos; bool down;
        [System.NonSerialized] public Vector3? hold;   // stays near this spot
        public bool IsDead { get { return down; } }

        public static StoryFoe Create(Vector3 pos, bool police, string weapon)
        {
            GameObject go = new GameObject(police ? "StoryCop" : "StoryFoe"); go.transform.position = pos;
            StoryFoe f = go.AddComponent<StoryFoe>(); f.police = police; f.fists = weapon == "fist";
            CharacterStyle st = CharacterBuilder.RandomStyle(new System.Random(UnityEngine.Random.Range(0, 99999)), !police, police);
            f.rig = CharacterBuilder.Build(go.transform, st, false, "Foe");
            f.cc = go.AddComponent<CharacterController>(); f.cc.height = 1.85f; f.cc.radius = 0.3f; f.cc.center = new Vector3(0f, 0.93f, 0f);
            WeaponDef d = GameData.Weapon(weapon);
            if (!f.fists && d != null && f.rig.handR != null) WeaponModelFactory.BuildGun(d, f.rig.handR);
            f.nextShot = Time.time + UnityEngine.Random.Range(1.2f, 2.4f);
            return f;
        }

        public static bool Clear(Vector3 a, Vector3 b, Transform target)
        {
            RaycastHit h; Vector3 d = b - a;
            if (!Physics.Raycast(a, d.normalized, out h, d.magnitude, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) return true;
            return h.collider.transform.IsChildOf(target) || h.collider.GetComponentInParent<StoryFoe>() != null;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (down || rig == null || g == null || g.Player == null || !cc.enabled) return;
            float dt = Time.deltaTime;
            vy = cc.isGrounded ? -1f : vy - 20f * dt;
            if (idle || g.Phase != GamePhase.Playing || StoryMode.InScene) { cc.Move(Vector3.up * vy * dt); rig.anim.SetMove(0f, true); return; }
            Transform tgt = g.Player.transform; bool mate = false;
            StoryActor m = StoryMode.Mate;
            if (m != null && m.T != null && m.Mode == StoryActor.Doing.Follow && (m.Pos - transform.position).sqrMagnitude < (tgt.position - transform.position).sqrMagnitude * 0.6f) { tgt = m.T; mate = true; }
            Vector3 p = tgt.position, to = p - transform.position; to.y = 0f; float dist = to.magnitude;
            bool sees = dist < 45f && Clear(transform.position + Vector3.up * 1.5f, p + Vector3.up * 1.2f, tgt) || dist < 2f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 7f);
            Vector3 move = Vector3.zero;
            if (fists) { if (dist > 1.25f) move = to.normalized * (dist > 5f ? 5f : 3.2f); }
            else if (hold.HasValue) { Vector3 h = hold.Value - transform.position; h.y = 0f; if (h.magnitude > 0.7f) move = h.normalized * 4.2f; }
            else if (!sees || dist > 13f) move = to.normalized * 3.8f;
            else
            {
                if (Time.time > retarget) { retarget = Time.time + UnityEngine.Random.Range(1.2f, 2.6f); side = transform.right * (UnityEngine.Random.value < 0.5f ? -1.3f : 1.3f); if (UnityEngine.Random.value < 0.3f) side = Vector3.zero; }
                move = side;
            }
            // slides around corners when something is in the way
            if (move.sqrMagnitude > 4f)
            {
                stuck = (transform.position - lastPos).magnitude < move.magnitude * dt * 0.35f ? stuck + dt : Mathf.Max(0f, stuck - dt * 0.5f);
                if (stuck > 0.4f) move = Quaternion.Euler(0f, (idN & 1) == 0 ? 80f : -80f, 0f) * move;
                if (stuck > 1.6f) stuck = 0f;
            }
            lastPos = transform.position;
            cc.Move((move + Vector3.up * vy) * dt);
            bool aim = sees && !fists;
            rig.anim.SetAiming(aim); rig.anim.SetMove(move.magnitude, true, false, aim);
            if (Time.time < nextShot) return;
            if (fists)
            {
                if (dist > 1.6f) return;
                nextShot = Time.time + UnityEngine.Random.Range(1f, 1.8f);
                CubeAnimator ca = rig.GetComponentInChildren<CubeAnimator>(); if (ca != null) ca.PlayPunch();
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, transform.position, 0.7f);
                if (!mate && UnityEngine.Random.value < 0.7f) g.DamagePlayer(damage, "kavga");
                return;
            }
            if (!sees || dist > 38f) return;
            nextShot = Time.time + UnityEngine.Random.Range(0.8f, 1.7f);
            Vector3 from = transform.position + Vector3.up * 1.5f + transform.forward * 0.6f, at = p + Vector3.up * 1.2f;
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, from, 0.75f);
            bool crouched = !mate && g.Player.IsCrouching;
            bool hit = UnityEngine.Random.value < Mathf.Lerp(0.42f, 0.1f, dist / 38f) * (crouched ? 0.5f : 1f) * (g.Player.IsSprinting ? 0.6f : 1f);
            if (!hit) at += UnityEngine.Random.insideUnitSphere * 1.4f;
            VFX.Tracer(from, at, new Color(1f, 0.8f, 0.4f));
            if (hit && !mate) g.DamagePlayer(damage, police ? "polis" : "çete");
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (down) return;
            idle = false;
            hp -= headshot ? amount * 2.6f : amount;
            if (fists && rig != null && hp > 0f)
            {
                CubeAnimator ca = rig.GetComponentInChildren<CubeAnimator>(); if (ca != null) ca.Play("hit_react", 1.3f);
                nextShot = Mathf.Max(nextShot, Time.time + 0.6f);
            }
            if (hp > 0f) return;
            down = true; cc.enabled = false;
            Vector3 d = transform.position - (GameManager.I.Player != null ? GameManager.I.Player.transform.position : transform.position - transform.forward); d.y = 0f;
            Ragdoll rd = Ragdoll.Of(rig);
            if (rd != null) rd.Activate(d.normalized * 3f + Vector3.up, UnityEngine.Random.insideUnitSphere * 3f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, transform.position, 0.8f);
            Destroy(gameObject, 25f);
        }
    }

    /// <summary>A pursuing car or boat: drives in the player's own tracks, catches up when it falls behind, rams and shoots when close.</summary>
    public class StoryChaser : MonoBehaviour
    {
        public static int Alive; void OnEnable() { Alive++; } void OnDisable() { Alive--; }
        static int ids; readonly int idN = ++ids;
        public Vehicle v; public float lag = 12f, top = 46f; public bool police = true, shoots = true, stopped; float slow, nextShot, back, born;
        public float Dist { get { return Vector3.Distance(transform.position, GameManager.I.Player.transform.position); } }

        public static StoryChaser Create(string id, Vector3 pos, float yaw, bool police = true)
        {
            Vehicle v = VehicleFactory.Spawn(id, pos, yaw, false, true);
            StoryChaser c = v.gameObject.AddComponent<StoryChaser>(); c.v = v; c.police = police; c.born = Time.time;
            v.cruise = true; v.missionTarget = true; v.aiTarget = pos + v.transform.forward * 20f; v.aiSpeed = 20f;
            return c;
        }

        void Update()
        {
            GameManager g = GameManager.I; StoryMode s = StoryMode.I;
            if (g == null || s == null || v == null || g.Player == null) return;
            if (stopped || StoryMode.InScene || g.Phase != GamePhase.Playing) { v.hold = true; return; }
            v.hold = false; v.isAI = true; v.cruise = true; v.roadChase = false;
            if (v.health < v.maxHealth * 0.5f) v.health = v.maxHealth * 0.5f;   // they do not drop out by scraping walls
            Vehicle pv = g.Player.CurrentVehicle; Transform pt = pv != null ? pv.transform : g.Player.transform;
            float ps = pv != null ? pv.rb.linearVelocity.magnitude : 0f, d = Vector3.Distance(transform.position, pt.position);
            float off = Mathf.Sin(idN * 1.7f) * (v.def.boat ? 7f : 2f);
            v.aiTarget = d < 24f || v.def.boat ? pt.position + pt.forward * Mathf.Min(10f, ps * 0.35f) + pt.right * off : s.TrailAhead(transform.position, 13f);
            v.aiSpeed = Mathf.Clamp(d > 60f ? ps + 14f : d > 26f ? ps + 7f : d > lag ? ps + 2.5f : ps - 1.5f, 9f, top);
            slow = v.rb.linearVelocity.magnitude < 2.5f && ps > 6f ? slow + Time.deltaTime : 0f;
            back -= Time.deltaTime;
            if ((slow > 1.6f || d > 120f) && back <= 0f && Time.time - born > 3f)
            {
                Vector3 p; float yaw; back = 0.5f;
                if (s.TrailBehind(42f + (idN & 15), out p, out yaw, v.def.boat))
                {
                    Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                    v.rb.position = p; v.rb.rotation = q; v.transform.position = p; v.transform.rotation = q;
                    v.rb.linearVelocity = q * Vector3.forward * Mathf.Min(ps + 4f, 34f); v.rb.angularVelocity = Vector3.zero; slow = 0f; back = 2.5f;
                }
            }
            if (shoots && d < 30f && Time.time > nextShot)
            {
                nextShot = Time.time + UnityEngine.Random.Range(1.1f, 2.6f);
                Vector3 a = transform.position + Vector3.up * 1.3f + transform.right * 0.9f, b = pt.position + Vector3.up * 0.9f + UnityEngine.Random.insideUnitSphere * 1.5f;
                VFX.Tracer(a, b, new Color(1f, 0.8f, 0.4f));
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, a, 0.6f);
                if (UnityEngine.Random.value < 0.3f) g.DamagePlayer(4f, police ? "polis" : "çete");
            }
        }
    }
}
