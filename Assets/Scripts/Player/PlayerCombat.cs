using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class PlayerCombat : MonoBehaviour
    {
        public string EquippedId { get; private set; }
        public int MagazineAmmo { get { return CurrentMag(); } }
        public int ReserveAmmo { get { return CurrentReserve(); } }
        public bool IsReloading { get { return reloading; } }
        public float SpreadBloom { get; private set; }

        private PlayerController player;
        private Transform hand;
        private List<string> owned = new List<string>();
        private Dictionary<string, int> mags = new Dictionary<string, int>();
        private Dictionary<string, int> reserves = new Dictionary<string, int>();
        private GameObject model;
        private Transform muzzle;
        private float nextFire;
        private bool reloading;
        private bool aiming;
        private bool visible = true;

        /// <summary>Time of the player's last gun shot or throw (heists listen for it).</summary>
        public static float LastShotTime = -99f;
        public WeaponDef Equipped { get { return GameData.Weapon(EquippedId); } }
        public IList<string> Owned { get { return owned; } }
        public int TotalAmmo(string id) { int m, r; mags.TryGetValue(id, out m); reserves.TryGetValue(id, out r); return m + r; }

        public void Init(PlayerController p, Transform handTransform)
        {
            player = p;
            hand = handTransform;
            owned.Clear(); mags.Clear(); reserves.Clear();
            AddWeapon("fist", 0, false);
            AddWeapon("pistol", 96, false);
            Equip("fist");   // a new game starts bare-handed
        }

        /// <summary>Character switch: the weapon moves into the new body's hand.</summary>
        public void SetHand(Transform h) { hand = h; RefreshModel(); }

        public void AddWeapon(string id, int reserve = -1, bool equip = true)
        {
            WeaponDef def = GameData.Weapon(id);
            if (def == null) return;
            if (!owned.Contains(id))
            {
                if (id != "fist" && owned.Count >= 2 && GameManager.I != null) GameManager.I.TipOnce("weapons", "Birden fazla silahın var. Silahlar arasında geçmek için [Fare tekerleği]ni çevir, ateş etmek için [Sol tık].");
                owned.Add(id);
                mags[id] = def.magazine;
                reserves[id] = reserve >= 0 ? reserve : def.reserve;
                if (GameManager.I != null) GameManager.I.Notify("Yeni silah: " + def.name, UITheme.Amber);
            }
            else
            {
                reserves[id] = Mathf.Min(9999, reserves[id] + (reserve >= 0 ? reserve : def.reserve / 2));
            }
            if (equip) Equip(id);
        }

        public void AddAmmo(string id, int amount)
        {
            if (!owned.Contains(id)) { AddWeapon(id, amount, false); return; }
            reserves[id] = Mathf.Min(9999, reserves[id] + amount);
        }

        public bool Has(string id) { return owned.Contains(id); }

        public void Equip(string id)
        {
            if (!owned.Contains(id)) return;
            if (Calm.On && id != "fist") { Calm.Tell("silah yok."); if (!owned.Contains("fist")) { owned.Insert(0, "fist"); mags["fist"] = 0; reserves["fist"] = 0; } id = "fist"; }
            if (reloading) StopAllCoroutines();
            reloading = false;
            EquippedId = id;
            RefreshModel();
        }

        public void RefreshModel()
        {
            if (model != null) Destroy(model);
            model = null; muzzle = null;
            if (hand == null) return;
            WeaponDef def = Equipped;
            if (def == null) return;
            if (def.cls == WeaponClass.Melee)
            {
                model = WeaponModelFactory.BuildMelee(def.id, hand);
            }
            else
            {
                model = WeaponModelFactory.BuildGun(def, hand);
            }
            if (model != null)
            {
                Transform m = model.transform.Find("Muzzle");
                muzzle = m;
                model.SetActive(visible && !flipHide);
            }
        }

        private bool flipHide;

        public void SetVisible(bool v)
        {
            visible = v;
            if (model != null) model.SetActive(v && !flipHide);
        }

        /// <summary>True when the equipped weapon is a firearm (not fists or a melee weapon).</summary>
        public bool HasGunInHand { get { WeaponDef d = Equipped; return d != null && d.cls != WeaponClass.Melee; } }

        /// <summary>The rude gesture hides a melee weapon so the raised finger reads clearly.</summary>
        public void SetFlipHide(bool hide)
        {
            if (flipHide == hide) return;
            flipHide = hide;
            if (model != null) model.SetActive(visible && !flipHide);
        }

        public void SetAiming(bool a)
        {
            aiming = a;
            if (model != null)
            {
                model.transform.localPosition = a ? new Vector3(0.02f, -0.02f, 0.02f) : new Vector3(0f, -0.02f, 0.05f);
            }
        }

        public void Cycle(int dir)
        {
            if (owned.Count == 0) return;
            int i = owned.IndexOf(EquippedId);
            i = (i + dir + owned.Count) % owned.Count;
            Equip(owned[i]);
        }

        public void EquipSlot(int slot)
        {
            if (slot < 0 || slot >= owned.Count) return;
            Equip(owned[slot]);
        }

        public void Reload()
        {
            WeaponDef def = Equipped;
            if (def == null || reloading) return;
            if (def.cls == WeaponClass.Melee) return;
            if (CurrentMag() >= def.magazine) return;
            if (CurrentReserve() <= 0) return;
            StartCoroutine(ReloadRoutine(def));
        }

        IEnumerator ReloadRoutine(WeaponDef def)
        {
            reloading = true;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(def.cls == WeaponClass.Shotgun ? Sfx.Pump : Sfx.Reload, 0.6f);
            if (player != null && player.Avatar != null) player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.RifleReload, 0.8f);
            yield return new WaitForSeconds(0.9f);
            int need = def.magazine - CurrentMag();
            int take = Mathf.Min(need, CurrentReserve());
            mags[EquippedId] = CurrentMag() + take;
            reserves[EquippedId] = CurrentReserve() - take;
            reloading = false;
        }

        int CurrentMag()
        {
            if (string.IsNullOrEmpty(EquippedId)) return 0;
            int v;
            return mags.TryGetValue(EquippedId, out v) ? v : 0;
        }

        int CurrentReserve()
        {
            if (string.IsNullOrEmpty(EquippedId)) return 0;
            int v;
            return reserves.TryGetValue(EquippedId, out v) ? v : 0;
        }

        public void TryFire(bool pressed)
        {
            if (player == null || GameManager.I == null) return;
            if (!GameManager.I.CanControl || (player.CurrentVehicle != null && !player.VehicleAim)) return;
            if (Calm.On) { if (pressed) Calm.Tell("kimseye vurulmaz, ateş edilmez."); return; }
            if (FunModes.IsAnimal) return;   // an animal only makes its voice
            if (reloading) return;
            WeaponDef def = Equipped;
            if (def == null) return;
            if (NetSession.Watching) return; if (NetSession.NoGuns && def.cls != WeaponClass.Melee) { if (pressed) GameManager.I.Notify("Bu odada silah yok. Kuralı kurucu seçti.", UITheme.Muted); return; }
            if (FunModes.Paint && def.cls == WeaponClass.Thrown) { if (pressed) GameManager.I.Notify("Boyalı top modunda bomba atılmaz.", UITheme.Muted); return; }
            if (Time.time < nextFire) return;
            if (def.cls == WeaponClass.Melee)
            {
                if (!pressed) return;
                Melee(def);
                return;
            }
            if (!def.automatic && !pressed) return;
            if (CurrentMag() <= 0)
            {
                if (pressed) { Reload(); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.3f, 1.3f); }
                return;
            }

            nextFire = Time.time + 1f / Mathf.Max(0.1f, def.fireRate);
            LastShotTime = Time.time;
            PadSupport.Rumble(0.25f, 0.55f, 0.07f);
            if (!Cheats.InfAmmo) mags[EquippedId] = CurrentMag() - 1;
            if (def.cls == WeaponClass.Thrown)
            {
                // grenades used to be fired as hitscan bullets; actually throw them
                if (player.Avatar != null) { CubeAnimator ta = player.Avatar.GetComponent<CubeAnimator>(); if (ta != null) ta.Play("throw", 1.3f); }
                Vector3 throwDir = (player.Cam != null ? player.Cam.LookDirection : transform.forward) + Vector3.up * 0.28f;
                Vector3 throwFrom = transform.position + Vector3.up * 1.5f + transform.forward * 0.4f;
                GrenadeProjectile.Throw(throwFrom, throwDir.normalized, 15f, def.damage, 7f);
                if (player.Avatar != null) player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Point, 0.35f);
                if (GameManager.I.Npcs != null) GameManager.I.Npcs.OnGunshot(transform.position);
                GameManager.I.ReportCrime(1, null);
                if (CurrentMag() <= 0 && CurrentReserve() > 0) Reload();
                return;
            }
            SpreadBloom = Mathf.Min(1f, SpreadBloom + 0.12f);
            if (AudioManager.I != null) AudioManager.I.PlayGun(def.cls);
            if (player.Cam != null) player.Cam.Kick(def.recoil * (aiming ? 0.62f : 1f));
            if (player.Avatar != null) player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Aim, 0.12f);

            Vector3 origin = player.Cam != null && player.Cam.Cam != null ? player.Cam.Cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 direction = player.Cam != null && player.Cam.Cam != null ? player.Cam.Cam.transform.forward : transform.forward;
            Vector3 muzzlePos = FpView.Active ? FpView.Muzzle : muzzle != null ? muzzle.position : origin + direction * 0.5f;
            FpView.Shot(def.recoil);
            VFX.Muzzle(muzzlePos, direction, def.tracer);

            int pellets = Mathf.Max(1, def.pellets);
            for (int p = 0; p < pellets; p++)
            {
                float spread = def.spread * (aiming ? 0.45f : 1f) + SpreadBloom * 0.012f; spread *= Skills.Spread;
                Vector3 dir = Quaternion.Euler(
                    UnityEngine.Random.Range(-spread, spread) * Mathf.Rad2Deg,
                    UnityEngine.Random.Range(-spread, spread) * Mathf.Rad2Deg,
                    0f) * direction;
                Ray ray = new Ray(origin, dir);
                RaycastHit hit;
                Vector3 end = origin + dir * def.range;
                if (FunModes.Paint) { if (CastIgnoringPlayer(origin, dir, def.range, out hit)) { end = hit.point; FunModes.Splash(hit); } VFX.Tracer(muzzlePos, end, FunModes.Ink()); continue; }
                if (ShootCars(ray, def, p == 0, out hit, ref end)) { }
                else if (hit.collider != null)
                {
                    end = hit.point;
                    IDamageable dmg = hit.collider.GetComponentInParent<IDamageable>();
                    bool head = hit.collider.gameObject.name.ToLower().Contains("head");
                    if (dmg != null && !dmg.IsDead)
                    {
                        dmg.TakeDamage(def.damage * (head ? 1.9f : 1f), hit.point, hit.normal, head, gameObject);
                        if (dmg is Pedestrian) VFX.Blood(hit.point, hit.normal);
                        else { VFX.Impact(hit.point, hit.normal, def.tracer); if (AudioManager.I != null && p == 0) AudioManager.I.PlaySfx(dmg is Vehicle ? Sfx.MetalPing : Sfx.Hit, hit.point, 0.6f); }
                    }
                    else
                    {
                        VFX.Impact(hit.point, hit.normal, def.tracer);
                        if (AudioManager.I != null && p == 0 && UnityEngine.Random.value < 0.4f) AudioManager.I.PlaySfx(UnityEngine.Random.value < 0.5f ? Sfx.Ricochet : Sfx.Impact, hit.point, 0.6f);
                    }
                    if (hit.rigidbody != null) hit.rigidbody.AddForce(dir * 7f, ForceMode.Impulse);
                }
                VFX.Tracer(muzzlePos, end, def.tracer);
            }

            if (FunModes.Paint) { SpreadBloom = Mathf.Max(0f, SpreadBloom - 0.03f); return; }   // nobody is afraid of paint
            if (def.cls == WeaponClass.Heavy && def.id == "rpg")
            {
                RaycastHit hit; passed.Clear();
                if (CastIgnoringPlayer(origin, direction, def.range, out hit))
                {
                    VFX.Explosion(hit.point, 8f, def.damage, true);
                    NetSession.World(NetSession.WorldEv.Blast, hit.point, Vector3.zero, 8f, null);
                }
            }

            if (GameManager.I.Npcs != null) GameManager.I.Npcs.OnGunshot(transform.position);
            if (GameManager.I.Wanted == 0 && UnityEngine.Random.value < 0.16f)
                GameManager.I.ReportCrime(1, "Silah sesi duyuldu!");
            SpreadBloom = Mathf.Max(0f, SpreadBloom - 0.03f);
        }

        static readonly List<Vehicle> passed = new List<Vehicle>();
        /// <summary>
        /// The bullet's way past and through cars. True: it ended in one (everything is done). False: `hit` is the next thing behind,
        /// without a collider when there is nothing.
        /// </summary>
        bool ShootCars(Ray ray, WeaponDef def, bool sound, out RaycastHit hit, ref Vector3 end)
        {
            passed.Clear(); Vehicle mine = player != null ? player.CurrentVehicle : null; hit = default(RaycastHit);
            for (int n = 0; n < 4; n++)
            {
                bool any = CastIgnoringPlayer(ray.origin, ray.direction, def.range, out hit); if (!any) hit = default(RaycastHit);
                float limit = any ? hit.distance : def.range; Vehicle v = any ? hit.collider.GetComponentInParent<Vehicle>() : null;
                // low wheels stick out of the collider: look for a car whose tyre comes first
                if (v == null)
                    foreach (Vehicle o in Vehicle.All)
                    {
                        if (o == null || o == mine || !o.IsAlive || passed.Contains(o)) continue;
                        Vector3 to = o.transform.position - ray.origin; float along = Vector3.Dot(to, ray.direction), r = o.def.length * 0.6f; float t;
                        if (along < -r || along > limit + r || (to - ray.direction * along).sqrMagnitude > r * r || o.TyreHit(ray, limit, out t) < 0) continue;
                        v = o; break;
                    }
                if (v == null || !v.IsAlive) return false;
                if (CarShot.Fire(v, ray.origin, ray.direction, v.body != null || !any ? def.range : def.range, def, gameObject, sound, ref end)) return true;
                passed.Add(v);
            }
            hit = default(RaycastHit); return false;
        }

        private static readonly RaycastHit[] castBuffer = new RaycastHit[24];

        /// <summary>
        /// The aim ray starts at the third-person camera, which sits behind the player, so a plain
        /// Raycast hit the player's own collider and swallowed the shot. This returns the nearest
        /// hit that is not part of the player (or the vehicle they are driving).
        /// </summary>
        bool CastIgnoringPlayer(Vector3 origin, Vector3 dir, float range, out RaycastHit best)
        {
            best = default(RaycastHit);
            int n = Physics.RaycastNonAlloc(origin, dir, castBuffer, range, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float bd = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = castBuffer[i];
                if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                if (player != null && player.CurrentVehicle != null && h.collider.transform.IsChildOf(player.CurrentVehicle.transform)) continue;
                if (passed.Count > 0) { Vehicle pv = h.collider.GetComponentInParent<Vehicle>(); if (pv != null && passed.Contains(pv)) continue; }
                if (h.distance < bd) { bd = h.distance; best = h; found = true; }
            }
            return found;
        }

        void Melee(WeaponDef def)
        {
            nextFire = Time.time + 1f / Mathf.Max(0.1f, def.fireRate);
            FpView.Swing(); if (Brawl.Attack(player, def.damage)) return;
            if (AudioManager.I != null) AudioManager.I.PlayGun(WeaponClass.Melee);
            if (player.Avatar != null)
            {
                CubeAnimator ca = player.Avatar.GetComponent<CubeAnimator>();
                if (ca != null) ca.PlayPunch(); else player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Point, 0.3f);
            }
            Vector3 origin = player.transform.position + Vector3.up * 1.3f;
            Vector3 dir = player.transform.forward;
            RaycastHit hit;
            if (Physics.SphereCast(origin, 0.6f, dir, out hit, def.range, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                IDamageable dmg = hit.collider.GetComponentInParent<IDamageable>();
                if (dmg != null) { dmg.TakeDamage(def.damage * Skills.Punch, hit.point, hit.normal, false, gameObject); Skills.Add(3, 0.5f); }
                VFX.Impact(hit.point, hit.normal, new Color(1f, 0.8f, 0.4f));
            }
        }

        public List<string> OwnedWeaponIds()
        {
            return new List<string>(owned);
        }

        public void SaveAmmo(List<string> keys, List<int> values)
        {
            keys.Clear(); values.Clear();
            for (int i = 0; i < owned.Count; i++)
            {
                string id = owned[i];
                keys.Add(id);
                int code = CurrentMagFor(id) * 100000 + CurrentReserveFor(id);
                values.Add(code);
            }
        }

        public void Restore(List<string> ids, List<string> ammoIds, List<int> ammoValues, string equipped)
        {
            if (ids == null || ids.Count == 0) return;
            owned.Clear(); mags.Clear(); reserves.Clear();
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                WeaponDef def = GameData.Weapon(id);
                if (def == null) continue;
                owned.Add(id);
                int code = (ammoValues != null && i < ammoValues.Count) ? ammoValues[i] : def.magazine;
                mags[id] = Mathf.Clamp(code / 100000, 0, def.magazine);
                reserves[id] = Mathf.Clamp(code % 100000, 0, 9999);
            }
            if (owned.Count == 0) { AddWeapon("fist", 0, false); AddWeapon("pistol", 96, false); }
            Equip(!string.IsNullOrEmpty(equipped) && owned.Contains(equipped) ? equipped : owned[owned.Count - 1]);
        }

        /// <summary>Admin panel: takes every weapon away (fists only).</summary>
        public void TakeAll()
        {
            owned.Clear(); mags.Clear(); reserves.Clear();
            AddWeapon("fist", 0, true);
        }

        int CurrentMagFor(string id) { int v; return mags.TryGetValue(id, out v) ? v : 0; }
        int CurrentReserveFor(string id) { int v; return reserves.TryGetValue(id, out v) ? v : 0; }
    }

    public static class WeaponModelFactory
    {
        public static GameObject BuildGun(WeaponDef def, Transform hand)
        {
            GameObject root = new GameObject("Weapon_" + def.id);
            root.transform.SetParent(hand, false);
            root.transform.localPosition = new Vector3(0f, -0.02f, 0.05f);
            root.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Material metal = MaterialLibrary.Metal;
            Material dark = MaterialLibrary.Plastic;
            if (WeaponModels.TryBuild(def, root.transform)) return root;   // 5.0: real low-poly gun models (Sketchfab, CC-BY r2detta)

            float len = def.cls == WeaponClass.Sniper ? 0.95f : def.cls == WeaponClass.Rifle ? 0.75f : def.cls == WeaponClass.Shotgun ? 0.8f : def.cls == WeaponClass.Heavy ? 0.85f : 0.36f;
            float bodyH = def.cls == WeaponClass.Pistol ? 0.12f : 0.14f;
            MeshFactory.Box(root.transform, "Body", new Vector3(0, 0f, 0.08f), new Vector3(0.07f, bodyH, len * 0.62f), dark);
            MeshFactory.Box(root.transform, "Slide", new Vector3(0, 0.06f, 0.1f), new Vector3(0.08f, 0.055f, len * 0.55f), metal);
            GameObject barrel = MeshFactory.Cylinder(root.transform, "Barrel", new Vector3(0, 0.035f, len * 0.38f), 0.023f, len * 0.8f, metal, 8);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MeshFactory.Box(root.transform, "Grip", new Vector3(0, -0.12f, -0.02f), new Vector3(0.065f, 0.2f, 0.1f), dark);
            if (def.cls != WeaponClass.Pistol)
            {
                MeshFactory.Box(root.transform, "Mag", new Vector3(0, -0.14f, 0.1f), new Vector3(0.05f, 0.18f, 0.08f), metal);
                MeshFactory.Box(root.transform, "Stock", new Vector3(0, -0.02f, -len * 0.38f), new Vector3(0.06f, 0.09f, len * 0.34f), dark);
            }
            if (def.cls == WeaponClass.Sniper || def.cls == WeaponClass.Rifle)
            {
                MeshFactory.Cylinder(root.transform, "Scope", new Vector3(0, 0.16f, 0.13f), 0.035f, 0.22f, dark, 10).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            if (def.cls == WeaponClass.Heavy && def.id == "rpg")
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(root.transform.GetChild(i).gameObject);
                // tube with a wooden heat guard, funnel at the back, round nose, two grips and a sight
                Material olive = MaterialLibrary.Cloth(new Color(0.17f, 0.21f, 0.12f));
                System.Action<string, float, float, float, Material> ring = (n, z, r, l, m) => MeshFactory.Cylinder(root.transform, n, new Vector3(0f, 0f, z), r, l, m, 16).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring("Tube", 0.08f, 0.040f, 1.00f, metal); ring("Guard", 0.14f, 0.050f, 0.42f, MaterialLibrary.Wood); ring("Band1", 0.36f, 0.054f, 0.03f, dark); ring("Band2", -0.08f, 0.054f, 0.03f, dark); ring("Back1", -0.44f, 0.055f, 0.08f, metal); ring("Back2", -0.50f, 0.070f, 0.06f, metal);
                ring("Nose0", 0.62f, 0.034f, 0.12f, olive); for (int i = 0; i < 9; i++) { float a = i / 8f; ring("Nose", 0.69f + a * 0.22f, 0.036f + 0.044f * Mathf.Sin(Mathf.Pow(a, 0.6f) * Mathf.PI * 0.92f + 0.1f), 0.032f, olive); }
                MeshFactory.Box(root.transform, "Grip", new Vector3(0f, -0.105f, 0f), new Vector3(0.036f, 0.14f, 0.045f), MaterialLibrary.Wood); MeshFactory.Box(root.transform, "Trigger", new Vector3(0f, -0.050f, 0.04f), new Vector3(0.014f, 0.03f, 0.05f), metal); MeshFactory.Box(root.transform, "Grip2", new Vector3(0f, -0.105f, -0.20f), new Vector3(0.034f, 0.13f, 0.04f), MaterialLibrary.Wood);
                MeshFactory.Box(root.transform, "Sight", new Vector3(-0.0f, 0.085f, 0.30f), new Vector3(0.008f, 0.085f, 0.012f), dark); MeshFactory.Box(root.transform, "Sight2", new Vector3(-0.018f, 0.085f, 0.02f), new Vector3(0.010f, 0.09f, 0.014f), dark); MeshFactory.Box(root.transform, "Sight3", new Vector3(0.018f, 0.085f, 0.02f), new Vector3(0.010f, 0.09f, 0.014f), dark);
            }
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0, 0.035f, len * 0.82f);
            return root;
        }

        public static GameObject BuildMelee(string id, Transform hand)
        {
            GameObject root = new GameObject("Weapon_" + id);
            root.transform.SetParent(hand, false);
            root.transform.localPosition = new Vector3(0f, -0.02f, 0.05f);
            root.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (id == "bat")
            {
                GameObject bat = MeshFactory.Cylinder(root.transform, "Bat", new Vector3(0, 0, 0.38f), 0.035f, 0.85f, MaterialLibrary.Wood, 10);
                bat.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (id == "knife")
            {
                MeshFactory.Box(root.transform, "Blade", new Vector3(0, 0.004f, 0.19f), new Vector3(0.008f, 0.032f, 0.20f), MaterialLibrary.Metal);
                MeshFactory.Box(root.transform, "Guard", new Vector3(0, 0, 0.088f), new Vector3(0.022f, 0.056f, 0.012f), MaterialLibrary.Metal);
                MeshFactory.Box(root.transform, "Handle", new Vector3(0, 0, 0.02f), new Vector3(0.026f, 0.034f, 0.13f), MaterialLibrary.Plastic);
            }
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0, 0, 0.3f);
            return root;
        }
    }

    public class GrenadeProjectile : MonoBehaviour
    {
        public float fuse = 2.2f;
        public float damage = 150f;
        public float radius = 7f;
        private float t;
        private Rigidbody rb;

        public static void Throw(Vector3 origin, Vector3 dir, float force, float damage, float radius)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Grenade";
            go.transform.position = origin + dir * 0.6f;
            go.transform.localScale = Vector3.one * 0.22f;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Metal;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.6f;
            rb.linearVelocity = dir * force;
            GrenadeProjectile g = go.AddComponent<GrenadeProjectile>();
            g.damage = damage; g.radius = radius; g.rb = rb;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t >= fuse)
            {
                VFX.Explosion(transform.position, radius, damage, true);
                NetSession.World(NetSession.WorldEv.Blast, transform.position, Vector3.zero, radius, null);
                Destroy(gameObject);
            }
        }
    }
}
