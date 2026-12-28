using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.1 + 4.2: every other shop in the city becomes a walk-in interior (gun shop, pharmacy, boutiques, bank, jeweler,
    /// gas store, gym, cinema, bowling, arcade, hotel, police station, offices, apartments…) with a real door, furniture,
    /// staff and customers. Robbable places have a security level 1–5 (cameras, guards, safe or vault, alarm, police time):
    /// scout it when you walk in, then go quiet (fuse box, knock guards out, drill) or loud (gun out, alarm rings).
    /// </summary>
    public class WalkIns : MonoBehaviour
    {
        public static WalkIns I;

        public enum VType
        {
            GunShop, Pharmacy, Boutique, StreetWear, JuiceBar, Hospital, School, Bank, Gym, GasStore, Library, Cinema, Museum,
            Hotel, Electronics, Arcade, Records, DanceClub, Jeweler, Police, Office, Apartment, Bowling, Tattoo, Burger, Pizza, CarDealer
        }

        class Room
        {
            public VType type;
            public Transform root;
            public Vector3 b;
            public float W, D, H;
            public Vector3 counter;            // local, where the player stands to talk to staff
            public Vector3 staff;              // local
            public Vector3 target;             // local: safe / vault / register
            public Vector3 fuse;               // local
            public readonly List<Vector3> stand = new List<Vector3>();     // customers standing (local, facing)
            public readonly List<Vector3> standFace = new List<Vector3>();
            public readonly List<Vector3> seats = new List<Vector3>();     // seated customers
            public readonly List<Vector3> seatFace = new List<Vector3>();
            public readonly List<Spot> spots = new List<Spot>();
        }

        class Spot { public Vector3 p; public float r; public string label; public Func<string> labelFn; public Action act; }

        readonly Dictionary<VType, Room> rooms = new Dictionary<VType, Room>();
        readonly List<GameObject> people = new List<GameObject>();
        readonly List<HeistGuard> guards = new List<HeistGuard>();
        readonly List<HeistCamera> cams = new List<HeistCamera>();
        readonly Dictionary<int, float> robbedUntil = new Dictionary<int, float>();
        System.Random rng = new System.Random(4141);

        Room room;
        ShopInstance current;
        InteriorNpc staffNpc;
        int security;
        bool alarm, looted, camsOff, drilling, wantedApplied, registerTaken;
        float drill, drillNeed, policeAt, alarmAt = -1f, enterTime, lastShotSeen;

        void Awake() { I = this; }

        // ================================================================== mapping

        static readonly ShopKind[] Mine =
        {
            ShopKind.Gunshop, ShopKind.Pharmacy, ShopKind.Clothing, ShopKind.Bar, ShopKind.Hospital, ShopKind.School, ShopKind.Bank,
            ShopKind.Gym, ShopKind.Gas, ShopKind.Library, ShopKind.Cinema, ShopKind.Museum, ShopKind.Hotel, ShopKind.Tech, ShopKind.Music,
            ShopKind.Casino, ShopKind.Jeweler, ShopKind.Police, ShopKind.Office, ShopKind.Apartment, ShopKind.Arcade, ShopKind.Bowling,
            ShopKind.Tattoo, ShopKind.Burger, ShopKind.Pizza, ShopKind.CarDealer
        };

        public static bool Handles(ShopKind k) { return Array.IndexOf(Mine, k) >= 0; }

        static VType TypeOf(ShopInstance s)
        {
            switch (s.kind)
            {
                case ShopKind.Gunshop: return VType.GunShop;
                case ShopKind.Pharmacy: return VType.Pharmacy;
                case ShopKind.Clothing: return (s.seed & 1) == 0 ? VType.Boutique : VType.StreetWear;
                case ShopKind.Bar: return VType.JuiceBar;
                case ShopKind.Hospital: return VType.Hospital;
                case ShopKind.School: return VType.School;
                case ShopKind.Bank: return VType.Bank;
                case ShopKind.Gym: return VType.Gym;
                case ShopKind.Gas: return VType.GasStore;
                case ShopKind.Library: return VType.Library;
                case ShopKind.Cinema: return VType.Cinema;
                case ShopKind.Museum: return VType.Museum;
                case ShopKind.Hotel: return VType.Hotel;
                case ShopKind.Tech: return VType.Electronics;
                case ShopKind.Music: return VType.Records;
                case ShopKind.Casino: return VType.DanceClub;
                case ShopKind.Jeweler: return VType.Jeweler;
                case ShopKind.Police: return VType.Police;
                case ShopKind.Office: return VType.Office;
                case ShopKind.Apartment: return VType.Apartment;
                case ShopKind.Arcade: return VType.Arcade;
                case ShopKind.Bowling: return VType.Bowling;
                case ShopKind.Tattoo: return VType.Tattoo;
                case ShopKind.Burger: return VType.Burger;
                case ShopKind.Pizza: return VType.Pizza;
                default: return VType.CarDealer;
            }
        }

        /// <summary>Security level 0–5 (0 = not a heist target).</summary>
        public static int Security(ShopInstance s)
        {
            if (s == null || Calm.On) return 0;   // nothing to rob in the non-violent mode
            switch (s.kind)
            {
                case ShopKind.Bank: return s.landmark ? 5 : 4 + (s.seed & 1);
                case ShopKind.Jeweler: return 4;
                case ShopKind.Gunshop: return 3 + (s.seed & 1);
                case ShopKind.CarDealer: case ShopKind.Hotel: case ShopKind.Tech: return 3;
                case ShopKind.Pharmacy: case ShopKind.Clothing: case ShopKind.Arcade: case ShopKind.Bowling: case ShopKind.Casino: return 2;
                case ShopKind.Gas: case ShopKind.Market: case ShopKind.Music: case ShopKind.Tattoo: case ShopKind.Burger:
                case ShopKind.Pizza: case ShopKind.Bar: case ShopKind.Cinema: return 1;
            }
            return 0;
        }

        public static string Stars(int lvl) { return new string('★', lvl) + new string('☆', 5 - lvl); }

        static string JobSize(int lvl) { return lvl >= 4 ? "BÜYÜK İŞ" : lvl == 3 ? "ORTA İŞ" : "KÜÇÜK İŞ"; }

        // ================================================================== enter / leave

        public void Enter(ShopInstance shop)
        {
            if (entered || shop == null || GameManager.I == null || GameManager.I.Player == null || InteriorManager.I == null) return;
            if (Calm.On && shop.kind == ShopKind.Gunshop) { Calm.Tell("silah dükkânına girilmez."); return; }
            Vector3 pb; float pw;
            if (room == null || current != shop || alarm) Prepare(shop, out pb, out pw);
            entered = true;
            ResetJob(shop); if (security >= 2) OnlineFun.AtJob(shop.name, shop.entrance); int plan = HeistPlan.Enter(shop);
            InteriorManager.I.BeginExternal(shop.entrance, Interact);
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(room.b + new Vector3(0f, 0.1f, 2.2f), 0f);
            if (plan == 2) { if (guards.Count > 0 && guards[0] != null) guards[0].KnockOut(); if (room.target != Vector3.zero) GameManager.I.Player.Teleport(room.b + room.target + new Vector3(0f, 0.1f, -1.6f), 180f); } else if (plan == 3) UseFuse();
            if (AudioManager.I != null && !ShopPortals.Crossing) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
            GameManager.I.Notify(shop.name + "  ·  " + GameData.ShopNames[shop.kind], UITheme.Cyan);
            if (security > 0 && !looted)
            {
                int g = guards.Count, c = cams.Count;
                string tgt = security >= 4 && room.type == VType.Bank ? "kasa dairesi" : security >= 2 && room.target != Vector3.zero ? "arka oda kasası" : "yazar kasa";
                GameManager.I.Notify("KEŞİF  ·  Güvenlik " + Stars(security) + "  ·  " + c + " kamera  ·  " + g + " gardiyan  ·  hedef: " + tgt + "  (" + JobSize(security) + ")", UITheme.Amber);
            }
            else if (looted) GameManager.I.Notify("Burası yakın zamanda soyuldu. Güvenlik tetikte.", UITheme.Muted);
        }

        bool entered;
        public bool Entered { get { return entered; } }
        public ShopInstance Current { get { return current; } }
        public bool Looted { get { return looted; } }
        public bool AlarmOn { get { return alarm; } }
        public Vector3 Floor { get { return room != null ? room.b : Vector3.zero; } }

        void ResetJob(ShopInstance shop)
        {
            alarm = false; looted = false; camsOff = false; drilling = false; wantedApplied = false; registerTaken = false;
            drill = 0f; alarmAt = -1f; enterTime = Time.time; lastShotSeen = PlayerCombat.LastShotTime;
            float until;
            if (robbedUntil.TryGetValue(Key(shop), out until) && Time.time < until) { looted = true; registerTaken = true; }
        }

        /// <summary>5.0: builds and fills the room without going in (it is seen through the shop's glass first).</summary>
        public bool Prepare(ShopInstance shop, out Vector3 b, out float w)
        {
            b = Vector3.zero; w = 18f;
            if (entered || shop == null) return false;
            Release();
            current = shop;
            VType t = TypeOf(shop);
            if (!rooms.TryGetValue(t, out room)) { room = Build(t); rooms[t] = room; }
            room.root.gameObject.SetActive(true);
            security = Security(shop);
            ResetJob(shop);
            SpawnPeople();
            b = room.b; w = room.W;
            return true;
        }

        public void Release()
        {
            if (entered || room == null) return;
            Clear();
            room.root.gameObject.SetActive(false);
            room = null;
        }

        static int Key(ShopInstance s) { return s.seed * 31 + (int)s.kind; }

        public void Leave()
        {
            if (!entered) return;
            if (alarm && !wantedApplied) ApplyWanted();
            entered = false; drilling = false;
            InteriorManager.I.EndExternal();
            if (!ShopPortals.Live) Release();
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(current.entrance, 180f);
            if (!ShopPortals.Crossing && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
        }

        void Clear()
        {
            for (int i = 0; i < people.Count; i++) if (people[i] != null) Destroy(people[i]);
            people.Clear(); guards.Clear(); cams.Clear(); targets.Clear(); staffNpc = null; rangeUntil = -1f;
        }

        // ================================================================== people

        void SpawnPeople()
        {
            Clear();
            Vector3 b = room.b;
            bool school = room.type == VType.School;
            if (school) InteriorNpc.Dress = s => { s.hatOn = s.sunglasses = s.backpack = s.stripe = s.shorts = false; s.shirt = new Color(0.16f, 0.18f, 0.24f); s.jacket = true; s.jacketColor = new Color(0.22f, 0.24f, 0.32f); };
            if (room.staff != Vector3.zero)
            {
                staffNpc = InteriorNpc.Create(b + room.staff, rng, InteriorNpc.Role.Cashier, InteriorManager.I, true);
                staffNpc.SnapFacing(Vector3.back);
                people.Add(staffNpc.gameObject);
            }
            for (int i = 0; i < room.stand.Count; i++)
            {
                if (rng.NextDouble() < 0.25) continue;
                InteriorNpc n = InteriorNpc.Create(b + room.stand[i], rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                n.SnapFacing(room.standFace[i]);
                people.Add(n.gameObject);
            }
            if (school) InteriorNpc.Dress = s => { s.hatOn = s.sunglasses = s.backpack = s.stripe = s.shorts = s.beard = false; s.mouth = 1; s.height = 0.78f; s.shirt = rng.Next(2) == 0 ? new Color(0.1f, 0.13f, 0.25f) : new Color(0.42f, 0.1f, 0.16f); s.pants = new Color(0.14f, 0.15f, 0.18f); };
            for (int i = 0; i < room.seats.Count; i++)
            {
                if (rng.NextDouble() < 0.35) continue;
                InteriorNpc n = InteriorNpc.Create(b + room.seats[i], rng, InteriorNpc.Role.Queue, InteriorManager.I, false);
                n.SnapFacing(room.seatFace[i]);
                if (n.Rig != null) n.Rig.anim.SetSeated(true);
                people.Add(n.gameObject);
            }
            InteriorNpc.Dress = null;
            // a couple of people browsing around the open floor
            int walkers = school ? 0 : room.type == VType.Bank || room.type == VType.Police || room.type == VType.Hospital ? 2 : 1;
            for (int i = 0; i < walkers; i++)
            {
                Room r = room;
                InteriorNpc w = InteriorNpc.Create(b + FloorPoint(r), rng, InteriorNpc.Role.Shopper, InteriorManager.I, false);
                w.Wander = () => r.b + FloorPoint(r);
                people.Add(w.gameObject);
            }
            // security
            if (security >= 2)
            {
                int nc = Mathf.Clamp(security - 1, 0, 4) + (looted ? 1 : 0);
                Vector3[] cp =
                {
                    new Vector3(room.W / 2f - 0.45f, room.H - 0.35f, room.D - 0.45f), new Vector3(-room.W / 2f + 0.45f, room.H - 0.35f, room.D - 0.45f),
                    new Vector3(room.W / 2f - 0.45f, room.H - 0.35f, 0.9f), new Vector3(-room.W / 2f + 0.45f, room.H - 0.35f, 0.9f),
                    new Vector3(0f, room.H - 0.35f, room.D * 0.5f)
                };
                for (int i = 0; i < Mathf.Min(nc, cp.Length); i++)
                {
                    HeistCamera c = HeistCamera.Create(b + cp[i], b + new Vector3(0f, 1f, room.D * 0.5f));
                    cams.Add(c); people.Add(c.gameObject);
                }
            }
            if (security >= 3)
            {
                int ng = security - 2 + (looted ? 1 : 0);
                Vector3[] gp = { room.target + new Vector3(2.2f, 0f, -1.6f), new Vector3(-room.W / 2f + 1.6f, 0f, room.D * 0.45f), new Vector3(room.W / 2f - 1.6f, 0f, 3.6f), room.target + new Vector3(-2.2f, 0f, -1.6f) };
                for (int i = 0; i < Mathf.Min(ng, gp.Length); i++)
                {
                    Vector3 p = gp[i]; p.y = 0f;
                    HeistGuard g = HeistGuard.Create(b + p, rng, this);
                    guards.Add(g); people.Add(g.gameObject);
                }
            }
        }

        static Vector3 FloorPoint(Room r)
        {
            return new Vector3(UnityEngine.Random.Range(-r.W * 0.3f, r.W * 0.3f), 0f, UnityEngine.Random.Range(3.8f, r.D * 0.42f));
        }

        // ================================================================== heist logic

        public bool Alarm { get { return alarm; } }
        public Vector3 PlayerPos { get { return GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : Vector3.zero; } }

        public void RaiseAlarm(string why)
        {
            if (alarm || room == null) return;
            alarm = true;
            alarmAt = Time.time;
            float response = 18f + (5 - security) * 7f + OnlineFun.PoliceDelay;
            policeAt = Time.time + response;
            if (current != null) NetSession.World(NetSession.WorldEv.Heist, current.entrance, Vector3.zero, security, current.name);
            GameManager.I.Notify("ALARM!  " + why + "  ·  Polis ~" + Mathf.RoundToInt(response) + " sn içinde burada", UITheme.Bad);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.5f);
            Subtitles.Say("Müşteri", UnityEngine.Random.value < 0.5f ? "Aman Allahım, soygun var!" : "Herkes yere yatsın!", UITheme.Bad);
            for (int i = 0; i < people.Count; i++)
            {
                if (people[i] == null) continue;
                InteriorNpc n = people[i].GetComponent<InteriorNpc>();
                if (n != null) { n.Panic(); n.Gesture(CharacterAnimator.Gesture.Panic, 30f); }
            }
        }

        void ApplyWanted()
        {
            wantedApplied = true;
            int stars = Mathf.Clamp(1 + (security + 1) / 2, 2, 4);
            if (GameManager.I.Wanted < stars) GameManager.I.SetWanted(stars);
        }

        public void OnGuardDown(bool silent)
        {
            if (!silent) RaiseAlarm("Silah sesi duyuldu");
            else GameManager.I.Notify("Gardiyan bayıldı. Sessiz kal.", UITheme.Good);
        }

        public void OnCameraBroken()
        {
            GameManager.I.Notify("Kamera kırıldı", UITheme.Muted);
        }

        bool CamsWatching()
        {
            if (camsOff || OnlineFun.CamsOff) return false;
            for (int i = 0; i < cams.Count; i++) if (cams[i] != null && cams[i].Alive) return true;
            return false;
        }

        bool GuardNear(float r)
        {
            Vector3 p = PlayerPos;
            for (int i = 0; i < guards.Count; i++)
                if (guards[i] != null && guards[i].IsAwake && Vector3.Distance(guards[i].transform.position, p) < r) return true;
            return false;
        }

        void Update()
        {
            if (!entered || room == null || GameManager.I == null) return;
            // any gunshot inside is loud
            if (PlayerCombat.LastShotTime > lastShotSeen)
            {
                lastShotSeen = PlayerCombat.LastShotTime;
                if (security > 0 && Time.time - enterTime > 0.5f && rangeUntil < 0f) RaiseAlarm("Silah sesi");
            }
            UpdateRange();
            PlayerController gp = GameManager.I.Player;
            if (gp != null && gp.IsAiming && gp.Combat != null && gp.Combat.HasGunInHand && rangeUntil < 0f)
                for (int i = 0; i < people.Count; i++)
                {
                    if (people[i] == null) continue;
                    InteriorNpc n = people[i].GetComponent<InteriorNpc>();
                    if (n != null) n.Gesture(CharacterAnimator.Gesture.Panic, 4f);
                }
            if (alarm && !wantedApplied && Time.time > policeAt)
            {
                ApplyWanted();
                GameManager.I.Notify("Polis binayı sardı! Çık ve kaç!", UITheme.Bad); if (room.type == VType.Bank || room.type == VType.Jeweler) HeistPlan.Negotiate(this, current);
            }
            if (drilling)
            {
                Vector3 l = PlayerPos - room.b;
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(room.target.x, room.target.z - 1.1f)) > 2.4f)
                {
                    drilling = false;
                    GameManager.I.Notify("Delme durdu, kasaya geri dön", UITheme.Muted);
                }
                else
                {
                    drill += Time.deltaTime;
                    if (!alarm && CamsWatching() && drill > 3.5f) RaiseAlarm("Kamera seni gördü");
                    if (!alarm && GuardNear(6.5f) && drill > 1.5f) RaiseAlarm("Gardiyan seni fark etti");
                    if (drill >= drillNeed) FinishDrill();
                }
            }
        }

        /// <summary>QA: knock the guards out, cut the fuse and drill the target (quiet job).</summary>
        public void QaHeist()
        {
            if (room == null) return;
            for (int i = 0; i < guards.Count; i++) if (guards[i] != null) guards[i].KnockOut();
            if (security >= 3) UseFuse();
            GameManager.I.Player.Teleport(room.b + room.target + new Vector3(0f, 0.1f, -1.2f), 0f);
            StartDrill();
        }

        /// <summary>7.7: the police give some time; the people inside may go.</summary>
        public void Stall(float sec) { wantedApplied = false; policeAt = Time.time + sec; if (GameManager.I.Wanted > 1) GameManager.I.SetWanted(1, false); }
        public void FreePeople() { foreach (GameObject p in people) if (p != null && p.GetComponent<InteriorNpc>() != null) Destroy(p, 0.5f); }
        /// <summary>7.7: free places in the room for a shift: 0 the counter, 1 left, 2 right, 3 back, 4 and 5 customers.</summary>
        public Vector3 JobSpot(int i)
        {
            Vector3 c = room.counter != Vector3.zero ? room.counter : new Vector3(0f, 0f, room.D * 0.5f), l = i == 0 ? c : i == 1 ? new Vector3(-room.W * 0.5f + 1.4f, 0f, room.D * 0.55f) : i == 2 ? new Vector3(room.W * 0.5f - 1.4f, 0f, room.D * 0.5f) : i == 3 ? new Vector3(0f, 0f, room.D * 0.8f) : new Vector3(i == 4 ? -2.4f : 2.4f, 0f, 4.4f);
            Vector3 mid = new Vector3(0f, 0f, 4f); for (int k = 0; k < 9; k++) { Vector3 w = room.b + Vector3.Lerp(l, mid, k * 0.11f); w.y = room.b.y; if (!Physics.CheckCapsule(w + Vector3.up * 0.5f, w + Vector3.up * 1.5f, 0.32f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) return w; } return room.b + mid;
        }
        public void QaBiz() { BizAct(); }

        void StartDrill()
        {
            drillNeed = (alarm ? security * 2.5f : security * 4f) * HeistPlan.Drill(current) * OnlineFun.Drill;
            drilling = true;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.MetalPing, 0.6f);
            GameManager.I.Notify(room.type == VType.Bank ? "Kasa dairesinin kapısını deliyorsun…" : "Kasayı deliyorsun…", UITheme.Amber);
        }

        void FinishDrill()
        {
            if (Justice.I != null) Justice.I.Witnessed();
            drilling = false;
            looted = true;
            robbedUntil[Key(current)] = Time.time + 600f;
            int lo, hi;
            switch (security)
            {
                case 1: lo = 400; hi = 900; break;
                case 2: lo = 1500; hi = 3500; break;
                case 3: lo = 6000; hi = 14000; break;
                case 4: lo = 30000; hi = 60000; break;
                default: lo = 150000; hi = 400000; break;   // 7.7: the central bank is the hardest job and pays like it
            }
            int loot = UnityEngine.Random.Range(lo, hi);
            string extra = "";
            if (!alarm) { bool big = security >= 4; loot = Mathf.RoundToInt(loot * (big ? 1.5f : 1.25f)); extra = "  ·  sessiz iş bonusu +%" + (big ? 50 : 25); }
            if (current != null) loot = OnlineFun.Share(loot, current.entrance); GameManager.I.AddMoney(loot, true);
            if (current != null) HeistPlan.Looted(current);
            if (current != null) NetSession.World(NetSession.WorldEv.HeistLoot, current.entrance, Vector3.zero, loot, current.name);
            GameManager.I.Notify("ÇANTA DOLU: +" + UIFactory.Money(loot) + extra + (alarm ? "  ·  Kaç!" : "  ·  Sakince çık"), UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.9f);
        }

        void RobRegister()
        {
            if (Justice.I != null) Justice.I.Witnessed();
            InteriorManager.I.CloseChoice(); CityPlus.Robbed(current);
            registerTaken = true;
            if (security <= 1) { looted = true; robbedUntil[Key(current)] = Time.time + 600f; }
            int loot = UnityEngine.Random.Range(150, 420) * Mathf.Max(1, security);
            GameManager.I.AddMoney(loot, true);
            GameManager.I.Notify("Kasiyer kasayı boşalttı: +" + UIFactory.Money(loot), UITheme.Amber);
            if (staffNpc != null) staffNpc.Gesture(CharacterAnimator.Gesture.Panic, 20f);
            Subtitles.Say("Kasiyer", "Tamam, al hepsini! Sadece silahı indir!", UITheme.Amber);
            RaiseAlarm("Kasiyer sessiz alarma bastı");
        }

        void UseFuse()
        {
            camsOff = true;
            for (int i = 0; i < cams.Count; i++) if (cams[i] != null) cams[i].PowerOff();
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Impact, 0.5f, 0.7f);
            GameManager.I.Notify("Sigorta kesildi: kameralar karardı", UITheme.Good);
        }

        // ================================================================== interaction

        string Interact(bool can, Vector3 pos)
        {
            if (!can || room == null) return "";
            bool e = GInput.GetKeyDown(KeyCode.E);
            Vector3 l = pos - room.b;
            if (l.z < 3.4f && Mathf.Abs(l.x) < 3.2f) { if (e) { Leave(); return ""; } return alarm ? "[E]  Dışarı çık ve kaç!" : "[E]  Dışarı çık"; }
            Vector2 p2 = new Vector2(l.x, l.z);
            // heist target
            if (security >= 2 && !looted && room.target != Vector3.zero)
            {
                Vector3 t = room.target + new Vector3(0f, 0f, -1.1f);
                if (Vector2.Distance(p2, new Vector2(t.x, t.z)) < 1.8f)
                {
                    if (drilling) return "Deliniyor…  %" + Mathf.RoundToInt(drill / Mathf.Max(0.1f, drillNeed) * 100f);
                    if (e) { StartDrill(); return ""; }
                    return "[E]  " + (room.type == VType.Bank ? "Kasa dairesini del" : "Kasayı del") + "  ·  " + JobSize(security) + (CamsWatching() && !alarm ? "  (kameralar açık!)" : "");
                }
                if (security >= 3 && !camsOff && Vector2.Distance(p2, new Vector2(room.fuse.x, room.fuse.z)) < 1.6f)
                {
                    if (e) { UseFuse(); return ""; }
                    return "[E]  Sigorta kutusu  ·  kameraları kapat";
                }
            }
            if (room.counter != Vector3.zero && Vector2.Distance(p2, new Vector2(room.counter.x, room.counter.z)) < 1.9f)
            {
                if (e) { Counter(); return ""; }
                return "[E]  " + CounterLabel();
            }
            for (int i = 0; i < room.spots.Count; i++)
            {
                Spot s = room.spots[i];
                if (Vector2.Distance(p2, new Vector2(s.p.x, s.p.z)) < s.r)
                {
                    if (e) { s.act(); return ""; }
                    return "[E]  " + (s.labelFn != null ? s.labelFn() : s.label);
                }
            }
            return "";
        }

        string CounterLabel()
        {
            switch (room.type)
            {
                case VType.Bank: return "Gişe  ·  bankacılık";
                case VType.Police: return "Nöbetçi memur";
                case VType.Hospital: return "Danışma  ·  tedavi";
                case VType.Hotel: return "Resepsiyon";
                case VType.Office: case VType.Apartment: return "Danışma";
                case VType.School: case VType.Library: case VType.Museum: return "Görevli";
                case VType.Cinema: return "Bilet gişesi";
                case VType.Bowling: return "Ayakkabı & pist kirala";
                case VType.Arcade: return "Jeton gişesi";
                case VType.CarDealer: return "Satış temsilcisi  ·  araba al";
                case VType.Tattoo: return "Dövme sanatçısı";
                case VType.Jeweler: return "Kuyumcu";
            }
            return "Kasa  ·  alışveriş";
        }

        void Counter()
        {
            if (staffNpc != null) staffNpc.Gesture(CharacterAnimator.Gesture.Talk, 2f);
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            string body = "";
            InteriorManager im = InteriorManager.I;
            switch (room.type)
            {
                case VType.Police:
                    {
                        int w = GameManager.I.Wanted;
                        int fine = 600 * Mathf.Max(1, w);
                        body = w > 0 ? "Memur seni süzüyor. \"Aranıyorsun dostum. Cezanı öde, dosyanı kapatalım.\"" : "\"Şikâyetin mi var? Yoksa sadece geziyor musun?\"";
                        if (w > 0) o.Add(new InteriorManager.ChoiceOption("Cezayı öde  (" + UIFactory.Money(fine) + ")", () => { if (GameManager.I.SpendMoney(fine)) { GameManager.I.SetWanted(0, false); GameManager.I.Notify("Dosyan kapandı. Temiz sayfa.", UITheme.Good); } else GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); im.CloseChoice(); }, UITheme.Good));
                        o.Add(new InteriorManager.ChoiceOption("Kayıp eşya bildir", () => { im.CloseChoice(); GameManager.I.Notify("\"Not aldık. Bulunursa ararız.\" (bulunmayacak)", UITheme.Muted); }, UITheme.Cyan));
                        break;
                    }
                case VType.Bank:
                    body = "\"Hoş geldiniz. Hesabınızdaki nakit: " + UIFactory.Money(GameManager.I.Money) + ".\"\nGüvenlik " + Stars(security) + "  ·  kasa dairesi arkada.";
                    o.Add(new InteriorManager.ChoiceOption("Faiz bilgisi al", () => { im.CloseChoice(); GameManager.I.Notify("\"Faiz oranımız %0,01. Evet, ciddiyiz.\"", UITheme.Muted); }, UITheme.Cyan));
                    break;
                case VType.CarDealer:
                    body = "Araba seç, kapının önüne getirelim. Nakit: " + UIFactory.Money(GameManager.I.Money);
                    string[] ids = { "sedan", "coupe", "sport", "luxury", "suv", "super" };
                    for (int i = 0; i < ids.Length; i++)
                    {
                        VehicleDef d = GameData.Vehicle(ids[i]);
                        if (d == null) continue;
                        string id = ids[i];
                        o.Add(new InteriorManager.ChoiceOption(d.name + "  ·  " + UIFactory.Money(d.price), () => BuyCar(id), UITheme.Cyan));
                    }
                    break;
                case VType.Tattoo:
                    body = "\"Ne yaptıralım? Acıtır ama değer.\"";
                    string[] tats = { "Palmiye (bilek)", "Neon kaplan (kol)", "Anka kuşu (sırt)", "WeeK VII logosu (omuz)" };
                    int[] tp = { 150, 300, 600, 250 };
                    for (int i = 0; i < tats.Length; i++)
                    {
                        string tn = tats[i]; int pr = tp[i];
                        o.Add(new InteriorManager.ChoiceOption(tn + "  ·  " + UIFactory.Money(pr), () => { im.CloseChoice(); if (GameManager.I.SpendMoney(pr)) GameManager.I.Notify("Dövme hazır: " + tn + ". Havalı oldu.", UITheme.Good); else GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); }, UITheme.Cyan));
                    }
                    break;
                case VType.Jeweler:
                    body = "Vitrinlerde saatler, kolyeler, yüzükler. Güvenlik " + Stars(security) + ".";
                    string[] js = { "Altın saat", "Gümüş kolye", "Elmas yüzük" };
                    int[] jp = { 2500, 1200, 9000 };
                    for (int i = 0; i < js.Length; i++)
                    {
                        string jn = js[i]; int pr = jp[i];
                        o.Add(new InteriorManager.ChoiceOption(jn + "  ·  " + UIFactory.Money(pr), () => { im.CloseChoice(); if (GameManager.I.SpendMoney(pr)) GameManager.I.Notify(jn + " senin. Parlıyor.", UITheme.Good); else GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); }, UITheme.Cyan));
                    }
                    break;
                case VType.Cinema:
                    body = "Bugün: \"Neon Gece 3\", \"Sahil Polisi\", \"Uzaydaki Köfteci\".";
                    o.Add(new InteriorManager.ChoiceOption("Bilet + patlamış mısır  ·  $15", () => { im.CloseChoice(); if (GameManager.I.SpendMoney(15)) { GameManager.I.HealPlayer(15); GameManager.I.Notify("Salon 1'e geç, sağdaki koltuğun yanında filmi seç.", UITheme.Good); } }, UITheme.Cyan));
                    break;
                case VType.Bowling:
                    o.Add(new InteriorManager.ChoiceOption("Bir oyun oyna  ·  $10", () => { im.CloseChoice(); Bowl(); }, UITheme.Cyan));
                    break;
                case VType.Arcade:
                    o.Add(new InteriorManager.ChoiceOption("10 jeton  ·  $5", () => { im.CloseChoice(); if (GameManager.I.SpendMoney(5)) GameManager.I.Notify("Jetonlar cebinde. Makinelere git!", UITheme.Good); }, UITheme.Cyan));
                    break;
                case VType.DanceClub:
                    body = "Meyve barı (alkol yok). DJ çalıyor.";
                    o.Add(new InteriorManager.ChoiceOption("Tropik smoothie  ·  $25", () => { im.CloseChoice(); if (GameManager.I.SpendMoney(25)) GameManager.I.HealPlayer(20); }, UITheme.Cyan));
                    o.Add(new InteriorManager.ChoiceOption("Limonata  ·  $10", () => { im.CloseChoice(); if (GameManager.I.SpendMoney(10)) GameManager.I.HealPlayer(8); }, UITheme.Cyan));
                    break;
                case VType.Office: case VType.Apartment: case VType.School: case VType.Library: case VType.Museum:
                    body = Flavor(room.type);
                    break;
                default:
                    if (GameManager.I.Economy != null && GameManager.I.Economy.GetShopItems(current).Count > 0)
                        o.Add(new InteriorManager.ChoiceOption("Alışveriş yap", () => { im.CloseChoice(); GameManager.I.Shop.Open(current); }, UITheme.Good));
                    break;
            }
            if (body == "") body = current.name + "  ·  " + GameData.ShopNames[current.kind];
            WeaponDef wd = GameManager.I.Player.Combat != null ? GameManager.I.Player.Combat.Equipped : null;
            if (security > 0 && !registerTaken && wd != null && wd.cls != WeaponClass.Melee)
                o.Add(new InteriorManager.ChoiceOption("Silah çek: \"Kasayı boşalt!\"  (gürültülü)", RobRegister, UITheme.Pink));
            o.Add(new InteriorManager.ChoiceOption("Kapat", im.CloseChoice, UITheme.Muted));
            im.ShowChoice(current.name, body, o);
        }

        static string Flavor(VType t)
        {
            switch (t)
            {
                case VType.Office: return "\"Randevunuz yoksa yukarı çıkamazsınız. Kahve makinesi orada.\"";
                case VType.Apartment: return "\"Kapıcıyım. Paketin geldiyse posta kutuna bıraktım.\"";
                case VType.School: return "\"Okul saatinde ziyaretçi alınmaz. Ama kantin açık.\"";
                case VType.Library: return "\"Sessiz olun lütfen. Kitapları rafa geri koyun.\"";
                default: return "\"Müzemize hoş geldiniz. Flaş kullanmayın, eserlere dokunmayın.\"";
            }
        }

        void BuyCar(string id)
        {
            InteriorManager.I.CloseChoice();
            VehicleDef d = GameData.Vehicle(id);
            if (d == null) return;
            if (!GameManager.I.OnlineMode && Garage.Full) { GameManager.I.Notify("Garajın dolu (" + Garage.Max + " araba). Önce telefondan birini sat.", UITheme.Bad); return; }
            if (!GameManager.I.SpendMoney(d.price)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            Vector3 e = current.entrance;
            Vector3 c = current.center; c.y = e.y;
            Vector3 outDir = (e - c); outDir.y = 0f;
            if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.back;
            outDir.Normalize();
            Vector3 p = e + outDir * 6f;
            RaycastHit gh;
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out gh, 60f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) p.y = gh.point.y + 0.4f; else p.y = e.y + 0.6f;
            Vehicle v = VehicleFactory.Spawn(id, p, Quaternion.LookRotation(Vector3.Cross(Vector3.up, outDir)).eulerAngles.y, true, false);
            if (v != null) v.claimed = true;
            if (!GameManager.I.OnlineMode) Garage.Add(v, d.price);
            GameManager.I.Notify(d.name + " senin! Kapının önünde seni bekliyor. Telefonundaki GARAJIM'dan da çağırabilirsin.", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f);
        }

        void Bowl()
        {
            if (!GameManager.I.SpendMoney(10)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            PlayerAnim("throw", 0.9f);
            int score = 0, strikes = 0;
            for (int f = 0; f < 10; f++) { int a = UnityEngine.Random.Range(3, 11); if (a == 10) { strikes++; score += 10 + UnityEngine.Random.Range(5, 21); } else score += a + UnityEngine.Random.Range(0, 11 - a); }
            score = Mathf.Min(300, score);
            GameManager.I.Notify("BOWLING  ·  " + score + " puan  ·  " + strikes + " strike" + (score > 200 ? "  ·  efsane!" : ""), UITheme.Pink);
            if (score > 220) GameManager.I.AddMoney(50, true);
        }

        void PlayerAnim(string clip, float rate)
        {
            if (GameManager.I.Player == null || GameManager.I.Player.Avatar == null) return;
            CubeAnimator ca = GameManager.I.Player.Avatar.GetComponent<CubeAnimator>();
            if (ca != null) ca.Play(clip, rate);
        }

        // ================================================================== building

        Material M(Color c) { return MaterialLibrary.Cloth(c); }
        Material N(Color c) { return MaterialLibrary.Neon(c); }

        GameObject B(Room r, string n, Vector3 local, Vector3 size, Material m, bool col = true)
        {
            return MeshFactory.Box(r.root, n, r.b + local, size, m, col);
        }

        void Lamp(Room r, Vector3 local, float range, float intensity, Color c)
        {
            GameObject g = new GameObject("WalkInLight");
            g.transform.SetParent(r.root, false);
            g.transform.position = r.b + local;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
            B(r, "LampPanel", local + new Vector3(0f, 0.25f, 0f), new Vector3(1.4f, 0.05f, 0.5f), N(c * 0.9f + Color.white * 0.1f), false);
        }

        void Shell(Room r, Color wall, Color floor, Color accent)
        {
            float w = r.W, d = r.D, h = r.H, cz = d / 2f;
            Material mw = M(wall), mf = M(floor), mc = M(new Color(0.95f, 0.95f, 0.93f));
            B(r, "Floor", new Vector3(0, -0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), mf);
            B(r, "Ceiling", new Vector3(0, h + 0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), mc);
            B(r, "WallBack", new Vector3(0, h / 2f, d + 0.15f), new Vector3(w + 0.6f, h, 0.3f), mw);
            B(r, "WallL", new Vector3(-w / 2f - 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), mw);
            B(r, "WallR", new Vector3(w / 2f + 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), mw);
            float seg = w / 2f - 1.5f;
            B(r, "FrontL", new Vector3(-(1.5f + seg / 2f), h / 2f, -0.15f), new Vector3(seg, h, 0.3f), mw);
            B(r, "FrontR", new Vector3(1.5f + seg / 2f, h / 2f, -0.15f), new Vector3(seg, h, 0.3f), mw);
            B(r, "DoorHeader", new Vector3(0, h - 0.5f, -0.15f), new Vector3(3f, 1f, 0.3f), mw, false);
            B(r, "DoorStop", new Vector3(0, 1.5f, -0.4f), new Vector3(3f, 3f, 0.2f), mw).GetComponent<MeshRenderer>().enabled = false;
            MeshFactory.ExitDoor(r.root, r.b + new Vector3(0f, 0f, -0.2f), 3f, Mathf.Min(3.2f, h - 0.8f));
            B(r, "DoorMat", new Vector3(0, 0.02f, 1.1f), new Vector3(2.6f, 0.03f, 1.4f), MaterialLibrary.Rubber, false);
            MeshFactory.NeonSign(r.root, "ExitSign", "ÇIKIŞ", new Color(0.3f, 1f, 0.4f), r.b + new Vector3(0, Mathf.Min(3.6f, h - 0.4f), 0.1f), 2.2f, 0.55f, 180f);
            // skirting + accent stripe
            Material ma = M(accent);
            B(r, "SkirtL", new Vector3(-w / 2f + 0.02f, 0.06f, cz), new Vector3(0.05f, 0.12f, d), ma, false);
            B(r, "SkirtR", new Vector3(w / 2f - 0.02f, 0.06f, cz), new Vector3(0.05f, 0.12f, d), ma, false);
            B(r, "StripeBack", new Vector3(0, 1.1f, d - 0.01f), new Vector3(w, 0.12f, 0.03f), ma, false);
            for (float x = -w / 2f + 3f; x < w / 2f - 1f; x += 6f)
                for (float z = 3f; z < d - 1f; z += 6f)
                    Lamp(r, new Vector3(x + 1.5f, h - 0.3f, z + 1f), 11f, 1.8f, new Color(1f, 0.96f, 0.88f));
        }

        void Sign(Room r, string text, Color c)
        {
            MeshFactory.NeonSign(r.root, "VenueSign", text, c, r.b + new Vector3(0f, Mathf.Min(r.H - 0.7f, 3.1f), r.D - 0.05f), Mathf.Min(r.W * 0.5f, 7f), 0.9f, 0f);
        }

        // furniture pieces ------------------------------------------------

        void CounterAt(Room r, float x, float z, float w, Color top)
        {
            B(r, "Counter", new Vector3(x, 0.5f, z), new Vector3(w, 1.0f, 0.8f), MaterialLibrary.Wood);
            B(r, "CounterTop", new Vector3(x, 1.03f, z), new Vector3(w + 0.1f, 0.06f, 0.9f), M(top), false);
            B(r, "Till", new Vector3(x + w * 0.3f, 1.2f, z), new Vector3(0.4f, 0.3f, 0.35f), M(new Color(0.15f, 0.15f, 0.17f)), false);
            B(r, "TillScreen", new Vector3(x + w * 0.3f, 1.42f, z - 0.05f), new Vector3(0.32f, 0.2f, 0.03f), N(new Color(0.3f, 0.9f, 1f)), false);
            r.counter = new Vector3(x, 0f, z - 1.2f);
            r.staff = new Vector3(x, 0f, z + 0.9f);
        }

        void Shelf(Room r, float x, float z, float len, bool alongX, Color[] goods)
        {
            Vector3 size = alongX ? new Vector3(len, 1.8f, 0.6f) : new Vector3(0.6f, 1.8f, len);
            B(r, "Shelf", new Vector3(x, 0.9f, z), size, M(new Color(0.85f, 0.85f, 0.82f)));
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.45f));
            for (int lvl = 0; lvl < 3; lvl++)
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n - 0.5f;
                    Color c = goods[(i + lvl * 3) % goods.Length];
                    Vector3 p = alongX ? new Vector3(x + t * len, 0.55f + lvl * 0.5f, z - 0.32f) : new Vector3(x - 0.32f, 0.55f + lvl * 0.5f, z + t * len);
                    Vector3 s = alongX ? new Vector3(0.3f, 0.3f, 0.12f) : new Vector3(0.12f, 0.3f, 0.3f);
                    B(r, "Goods", p, s, M(c), false);
                    Vector3 p2 = alongX ? new Vector3(p.x, p.y, z + 0.32f) : new Vector3(x + 0.32f, p.y, p.z);
                    B(r, "Goods", p2, s, M(goods[(i + lvl * 3 + 1) % goods.Length]), false);
                }
        }

        void TableSet(Room r, float x, float z, Color top, bool seatsNpc)
        {
            B(r, "Table", new Vector3(x, 0.74f, z), new Vector3(1.1f, 0.06f, 1.1f), M(top));
            B(r, "TableLeg", new Vector3(x, 0.37f, z), new Vector3(0.12f, 0.74f, 0.12f), MaterialLibrary.Metal, false);
            for (int s = -1; s <= 1; s += 2)
            {
                B(r, "Chair", new Vector3(x, 0.45f, z + s * 0.95f), new Vector3(0.5f, 0.08f, 0.5f), M(top * 0.6f), false);
                B(r, "ChairBack", new Vector3(x, 0.8f, z + s * 1.18f), new Vector3(0.5f, 0.6f, 0.06f), M(top * 0.6f), false);
                if (seatsNpc) { r.seats.Add(new Vector3(x, 0f, z + s * 0.95f)); r.seatFace.Add(s > 0 ? Vector3.back : Vector3.forward); }
            }
        }

        void Sofa(Room r, float x, float z, float w, Color c, bool facingBack)
        {
            float s = facingBack ? 1f : -1f;
            B(r, "Sofa", new Vector3(x, 0.25f, z), new Vector3(w, 0.5f, 0.9f), M(c));
            B(r, "SofaBack", new Vector3(x, 0.7f, z + 0.38f * s), new Vector3(w, 0.6f, 0.18f), M(c * 0.85f), false);
            r.seats.Add(new Vector3(x - w * 0.25f, 0f, z)); r.seatFace.Add(facingBack ? Vector3.back : Vector3.forward);
        }

        void Plant(Room r, float x, float z)
        {
            B(r, "Pot", new Vector3(x, 0.3f, z), new Vector3(0.5f, 0.6f, 0.5f), M(new Color(0.75f, 0.42f, 0.25f)));
            B(r, "Leaves", new Vector3(x, 1.05f, z), new Vector3(0.8f, 0.9f, 0.8f), M(new Color(0.15f, 0.5f, 0.22f)), false);
        }

        void Case(Room r, float x, float z, float w, Color item)
        {
            B(r, "CaseBase", new Vector3(x, 0.45f, z), new Vector3(w, 0.9f, 0.7f), M(new Color(0.12f, 0.12f, 0.14f)));
            B(r, "CaseGlass", new Vector3(x, 1.15f, z), new Vector3(w, 0.5f, 0.7f), MaterialLibrary.Glass("walkin_case", new Color(0.8f, 0.95f, 1f, 0.25f)), false);
            for (int i = 0; i < 4; i++) B(r, "CaseItem", new Vector3(x - w * 0.35f + i * w * 0.23f, 0.96f, z), new Vector3(0.14f, 0.08f, 0.14f), N(item), false);
        }

        void Rack(Room r, float x, float z, Color[] cols)
        {
            B(r, "RackBar", new Vector3(x, 1.5f, z), new Vector3(1.8f, 0.05f, 0.05f), MaterialLibrary.Metal, false);
            B(r, "RackPostL", new Vector3(x - 0.9f, 0.75f, z), new Vector3(0.05f, 1.5f, 0.05f), MaterialLibrary.Metal);
            B(r, "RackPostR", new Vector3(x + 0.9f, 0.75f, z), new Vector3(0.05f, 1.5f, 0.05f), MaterialLibrary.Metal);
            for (int i = 0; i < 6; i++) B(r, "Shirt", new Vector3(x - 0.75f + i * 0.3f, 1.12f, z), new Vector3(0.06f, 0.7f, 0.5f), M(cols[i % cols.Length]), false);
        }

        void Screen(Room r, Vector3 local, float w, float h, Color c)
        {
            B(r, "ScreenFrame", local, new Vector3(w + 0.1f, h + 0.1f, 0.06f), M(new Color(0.05f, 0.05f, 0.06f)), false);
            B(r, "Screen", local + new Vector3(0f, 0f, -0.035f), new Vector3(w, h, 0.02f), N(c), false);
        }

        void Machine(Room r, float x, float z, Color c)
        {
            B(r, "Cabinet", new Vector3(x, 0.95f, z), new Vector3(0.8f, 1.9f, 0.8f), M(new Color(0.08f, 0.08f, 0.12f)));
            B(r, "CabScreen", new Vector3(x, 1.35f, z - 0.41f), new Vector3(0.6f, 0.5f, 0.02f), N(c), false);
            B(r, "CabMarquee", new Vector3(x, 1.8f, z - 0.41f), new Vector3(0.7f, 0.15f, 0.02f), N(c * 0.8f + Color.white * 0.2f), false);
        }

        void Stand(Room r, Vector3 local, Vector3 face) { r.stand.Add(local); r.standFace.Add(face); }

        void SpotAt(Room r, Vector3 local, float radius, string label, Action act) { r.spots.Add(new Spot { p = local, r = radius, label = label, act = act }); }

        void Vault(Room r, bool big)
        {
            Vector3 t = r.target;
            if (big)
            {
                B(r, "VaultWall", new Vector3(t.x, r.H / 2f, t.z + 0.2f), new Vector3(5f, r.H, 0.4f), M(new Color(0.45f, 0.47f, 0.5f)));
                GameObject door = MeshFactory.Cylinder(r.root, "VaultDoor", r.b + new Vector3(t.x, 1.5f, t.z - 0.05f), 1.3f, 0.35f, MaterialLibrary.Metal, 24);
                door.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                B(r, "VaultWheel", new Vector3(t.x, 1.5f, t.z - 0.3f), new Vector3(0.9f, 0.1f, 0.06f), M(new Color(0.8f, 0.7f, 0.3f)), false);
                B(r, "VaultWheel2", new Vector3(t.x, 1.5f, t.z - 0.3f), new Vector3(0.1f, 0.9f, 0.06f), M(new Color(0.8f, 0.7f, 0.3f)), false);
            }
            else
            {
                B(r, "Safe", new Vector3(t.x, 0.6f, t.z), new Vector3(1.0f, 1.2f, 0.8f), M(new Color(0.22f, 0.24f, 0.26f)));
                B(r, "SafeDial", new Vector3(t.x + 0.2f, 0.75f, t.z - 0.42f), new Vector3(0.18f, 0.18f, 0.04f), M(new Color(0.8f, 0.75f, 0.5f)), false);
            }
            // fuse box near the entrance side wall
            r.fuse = new Vector3(r.W / 2f - 0.6f, 0f, 4.2f);
            B(r, "FuseBox", new Vector3(r.W / 2f - 0.12f, 1.4f, 4.2f), new Vector3(0.2f, 0.7f, 0.5f), M(new Color(0.55f, 0.58f, 0.52f)), false);
            B(r, "FuseLed", new Vector3(r.W / 2f - 0.23f, 1.65f, 4.2f), new Vector3(0.02f, 0.05f, 0.05f), N(new Color(0.2f, 1f, 0.3f)), false);
        }

        void Board(Room r, string s, Vector3 at, float w, float h, Color ink)
        {
            GameObject g = new GameObject("Words"); g.transform.SetParent(r.root, false); g.transform.position = r.b + at;
            TextMesh m = g.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 96; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = ink; m.text = s;
            g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(m.font); g.AddComponent<WorldTextFit>().Target = new Vector2(w, h);
        }

        Room Build(VType t)
        {
            Room r = new Room { type = t };
            int i = (int)t;
            r.b = new Vector3(3200f + (i % 6) * 80f, 0f, 1900f + (i / 6) * 80f);
            r.root = new GameObject("WalkIn_" + t).transform;
            r.root.SetParent(transform, false);
            r.W = 18f; r.D = 14f; r.H = 4f;
            Color[] snacks = { new Color(0.9f, 0.2f, 0.15f), new Color(0.95f, 0.8f, 0.2f), new Color(0.2f, 0.6f, 0.95f), new Color(0.3f, 0.85f, 0.4f), new Color(0.95f, 0.5f, 0.15f) };
            Color[] clothes = { new Color(0.95f, 0.3f, 0.5f), new Color(0.2f, 0.75f, 0.85f), new Color(0.95f, 0.95f, 0.92f), new Color(0.1f, 0.1f, 0.12f), new Color(0.9f, 0.75f, 0.3f), new Color(0.45f, 0.3f, 0.75f) };
            switch (t)
            {
                case VType.Bank:
                    r.W = 24f; r.D = 20f; r.H = 5f;
                    Shell(r, new Color(0.9f, 0.88f, 0.82f), new Color(0.75f, 0.72f, 0.66f), new Color(0.75f, 0.6f, 0.25f));
                    Sign(r, "BANKA", new Color(0.3f, 0.95f, 0.8f));
                    CounterAt(r, -5f, 9f, 7f, new Color(0.8f, 0.78f, 0.7f));
                    B(r, "TellerGlass", new Vector3(-5f, 1.8f, 9f), new Vector3(7f, 1.4f, 0.05f), MaterialLibrary.Glass("walkin_teller", new Color(0.8f, 0.95f, 1f, 0.2f)), false);
                    for (int k = 0; k < 4; k++) B(r, "Column", new Vector3(-9f + k * 6f, 2.5f, 13.5f), new Vector3(0.7f, 5f, 0.7f), M(new Color(0.95f, 0.94f, 0.9f)));
                    r.target = new Vector3(6f, 0f, r.D - 0.6f);
                    Vault(r, true);
                    Sofa(r, -9.5f, 5f, 2.4f, new Color(0.2f, 0.3f, 0.45f), false);
                    Plant(r, 10.5f, 2f); Plant(r, -10.5f, 2f);
                    for (int k = 0; k < 3; k++) Stand(r, new Vector3(-7f + k * 2f, 0f, 7.6f), Vector3.forward);
                    break;
                case VType.Jeweler:
                    r.W = 16f; r.D = 12f;
                    Shell(r, new Color(0.15f, 0.14f, 0.18f), new Color(0.9f, 0.88f, 0.85f), new Color(0.85f, 0.7f, 0.3f));
                    Sign(r, "KUYUMCU", new Color(1f, 0.85f, 0.35f));
                    CounterAt(r, 0f, 8f, 5f, new Color(0.9f, 0.85f, 0.7f));
                    Case(r, -5f, 5f, 2.4f, new Color(1f, 0.85f, 0.3f)); Case(r, 5f, 5f, 2.4f, new Color(0.8f, 0.9f, 1f));
                    Case(r, -5f, 8f, 2.4f, new Color(0.6f, 0.95f, 1f)); Case(r, 5f, 8f, 2.4f, new Color(1f, 0.6f, 0.8f));
                    r.target = new Vector3(-5.5f, 0f, r.D - 0.7f); Vault(r, false);
                    Stand(r, new Vector3(-5f, 0f, 3.9f), Vector3.forward); Stand(r, new Vector3(5f, 0f, 3.9f), Vector3.forward);
                    break;
                case VType.GunShop:
                    r.W = 24f;
                    Shell(r, new Color(0.35f, 0.33f, 0.3f), new Color(0.25f, 0.24f, 0.22f), new Color(0.85f, 0.2f, 0.2f));
                    Sign(r, "SİLAHÇI", new Color(1f, 0.3f, 0.25f));
                    CounterAt(r, 0f, 9f, 6f, new Color(0.3f, 0.3f, 0.32f));
                    for (int k = 0; k < 5; k++) B(r, "GunRack", new Vector3(-6f + k * 3f, 2.2f, r.D - 0.12f), new Vector3(2.2f, 1.2f, 0.12f), M(new Color(0.4f, 0.28f, 0.18f)), false);
                    for (int k = 0; k < 10; k++) B(r, "RackGun", new Vector3(-6.8f + k * 1.5f, 2.2f, r.D - 0.22f), new Vector3(1.1f, 0.12f, 0.06f), M(new Color(0.1f, 0.1f, 0.1f)), false);
                    Case(r, -5.5f, 6f, 2.6f, new Color(0.7f, 0.7f, 0.75f)); Case(r, 5.5f, 6f, 2.6f, new Color(0.9f, 0.5f, 0.2f));
                    r.target = new Vector3(7.5f, 0f, r.D - 0.7f); Vault(r, false);
                    Stand(r, new Vector3(-5.5f, 0f, 4.9f), Vector3.forward);
                    // shooting range along the left wall
                    B(r, "RangeBooth", new Vector3(-9.5f, 0.55f, 5f), new Vector3(4.5f, 1.1f, 0.25f), M(new Color(0.2f, 0.2f, 0.22f)));
                    B(r, "RangeFloor", new Vector3(-9.5f, 0.01f, 9.5f), new Vector3(4.6f, 0.02f, 8.5f), M(new Color(0.15f, 0.15f, 0.16f)), false);
                    B(r, "RangeBackstop", new Vector3(-9.5f, 1.6f, r.D - 0.2f), new Vector3(4.6f, 3.2f, 0.3f), M(new Color(0.45f, 0.35f, 0.25f)));
                    B(r, "RangeWall", new Vector3(-7.1f, 1.2f, 9.5f), new Vector3(0.15f, 2.4f, 8.5f), M(new Color(0.3f, 0.3f, 0.32f)));
                    MeshFactory.NeonSign(r.root, "RangeSign", "ATIŞ POLİGONU", new Color(1f, 0.5f, 0.2f), r.b + new Vector3(-9.5f, 3.3f, 5.2f), 3.6f, 0.6f, 0f);
                    SpotAt(r, new Vector3(-9.5f, 0f, 4.2f), 1.6f, "Atış poligonu  ·  30 sn  ·  $20", StartRange);
                    break;
                case VType.Pharmacy:
                    Shell(r, new Color(0.95f, 0.97f, 0.97f), new Color(0.85f, 0.88f, 0.88f), new Color(0.2f, 0.75f, 0.45f));
                    Sign(r, "ECZANE +", new Color(0.3f, 1f, 0.5f));
                    CounterAt(r, 0f, 10f, 6f, new Color(0.9f, 0.95f, 0.95f));
                    Color[] meds = { Color.white, new Color(0.3f, 0.7f, 0.95f), new Color(0.95f, 0.4f, 0.4f), new Color(0.4f, 0.85f, 0.5f) };
                    Shelf(r, -5f, 6.5f, 5f, true, meds); Shelf(r, 5f, 6.5f, 5f, true, meds);
                    Shelf(r, -8.6f, 8f, 8f, false, meds);
                    r.target = new Vector3(6f, 0f, r.D - 0.7f); Vault(r, false);
                    Stand(r, new Vector3(0f, 0f, 8.6f), Vector3.forward); Stand(r, new Vector3(-5f, 0f, 5.5f), Vector3.forward);
                    break;
                case VType.Boutique: case VType.StreetWear:
                    {
                        bool bt = t == VType.Boutique;
                        Shell(r, bt ? new Color(0.96f, 0.93f, 0.9f) : new Color(0.25f, 0.25f, 0.28f), bt ? new Color(0.8f, 0.7f, 0.6f) : new Color(0.4f, 0.4f, 0.42f), bt ? new Color(0.85f, 0.6f, 0.5f) : new Color(0.95f, 0.85f, 0.1f));
                        Sign(r, bt ? "BUTİK" : "STREETWEAR", bt ? new Color(1f, 0.6f, 0.8f) : new Color(1f, 0.9f, 0.2f));
                        CounterAt(r, 5f, 10f, 4f, new Color(0.9f, 0.9f, 0.9f));
                        for (int k = 0; k < 3; k++) { Rack(r, -6f, 4.5f + k * 2.6f, clothes); Rack(r, -1.5f, 4.5f + k * 2.6f, clothes); }
                        for (int k = 0; k < 3; k++) B(r, "Mannequin", new Vector3(3f + k * 2f, 0.9f, 5.2f), new Vector3(0.45f, 1.8f, 0.3f), M(clothes[k + 1]));
                        B(r, "Mirror", new Vector3(-r.W / 2f + 0.05f, 1.5f, 11f), new Vector3(0.04f, 2.2f, 1.6f), MaterialLibrary.Glass("walkin_mirror", new Color(0.85f, 0.9f, 0.95f, 0.6f)), false);
                        r.target = new Vector3(7.5f, 0f, r.D - 0.7f); Vault(r, false);
                        Stand(r, new Vector3(-6f, 0f, 6.3f), Vector3.right); Stand(r, new Vector3(-1.5f, 0f, 8.9f), Vector3.left); Stand(r, new Vector3(5f, 0f, 8.6f), Vector3.forward);
                        break;
                    }
                case VType.JuiceBar: case VType.DanceClub:
                    {
                        bool club = t == VType.DanceClub;
                        if (club) { r.W = 22f; r.D = 18f; r.H = 5f; }
                        Shell(r, new Color(0.12f, 0.1f, 0.16f), new Color(0.15f, 0.13f, 0.2f), new Color(1f, 0.3f, 0.7f));
                        Sign(r, club ? "DANS KULÜBÜ" : "MEYVE BARI", club ? new Color(0.6f, 0.4f, 1f) : new Color(1f, 0.55f, 0.2f));
                        CounterAt(r, club ? -6f : 0f, club ? 13f : 9.5f, 6f, new Color(0.95f, 0.5f, 0.2f));
                        for (int k = 0; k < 6; k++) B(r, "Fruit", new Vector3((club ? -6f : 0f) - 2.5f + k, 1.15f, club ? 13f : 9.5f), new Vector3(0.25f, 0.25f, 0.25f), M(snacks[k % snacks.Length]), false);
                        if (club)
                        {
                            for (int x = -2; x <= 2; x++) for (int z = 0; z < 4; z++)
                                    B(r, "DanceTile", new Vector3(4f + x * 1.4f, 0.02f, 7f + z * 1.4f), new Vector3(1.35f, 0.03f, 1.35f), N(((x + z) & 1) == 0 ? new Color(1f, 0.25f, 0.7f) : new Color(0.3f, 0.6f, 1f)), false);
                            B(r, "DJBooth", new Vector3(4f, 0.6f, r.D - 1.2f), new Vector3(3.5f, 1.2f, 1f), M(new Color(0.1f, 0.1f, 0.12f)));
                            B(r, "DJDeck", new Vector3(4f, 1.25f, r.D - 1.2f), new Vector3(2.4f, 0.1f, 0.6f), N(new Color(0.3f, 1f, 0.9f)), false);
                            Lamp(r, new Vector3(4f, r.H - 0.5f, 9f), 12f, 2.5f, new Color(1f, 0.3f, 0.8f));
                            for (int k = 0; k < 6; k++) Stand(r, new Vector3(2f + (k % 3) * 2f, 0f, 6.5f + (k / 3) * 2.2f), k % 2 == 0 ? Vector3.forward : Vector3.left);
                            SpotAt(r, new Vector3(4f, 0f, 9f), 3.2f, "Dans et", () => PlayerAnim("dance" + UnityEngine.Random.Range(1, 4), 1f));
                            r.target = new Vector3(-9.5f, 0f, r.D - 0.7f); Vault(r, false);
                        }
                        else
                        {
                            TableSet(r, -5.5f, 5f, new Color(0.95f, 0.6f, 0.3f), true); TableSet(r, 5.5f, 5f, new Color(0.95f, 0.6f, 0.3f), true);
                            for (int k = 0; k < 4; k++) B(r, "Stool", new Vector3(-1.5f + k, 0.4f, 8.5f), new Vector3(0.4f, 0.8f, 0.4f), M(new Color(1f, 0.3f, 0.6f)));
                            // darts board on the left wall, pool table at the back right
                            GameObject board = MeshFactory.Cylinder(r.root, "DartBoard", r.b + new Vector3(-r.W / 2f + 0.06f, 1.75f, 9.5f), 0.45f, 0.06f, M(new Color(0.1f, 0.1f, 0.1f)), 20);
                            board.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                            GameObject bull = MeshFactory.Cylinder(r.root, "DartBull", r.b + new Vector3(-r.W / 2f + 0.1f, 1.75f, 9.5f), 0.12f, 0.03f, N(new Color(1f, 0.15f, 0.15f)), 12);
                            bull.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                            B(r, "DartLine", new Vector3(-r.W / 2f + 2.4f, 0.02f, 9.5f), new Vector3(0.06f, 0.02f, 1.2f), N(new Color(1f, 0.85f, 0.2f)), false);
                            SpotAt(r, new Vector3(-r.W / 2f + 2.6f, 0f, 9.5f), 1.2f, "Dart at  ·  3 ok", Darts);
                            B(r, "PoolTable", new Vector3(6f, 0.75f, 11f), new Vector3(2.6f, 0.15f, 1.4f), M(new Color(0.1f, 0.5f, 0.25f)));
                            B(r, "PoolRail", new Vector3(6f, 0.38f, 11f), new Vector3(2.8f, 0.75f, 1.6f), MaterialLibrary.Wood);
                            Color[] balls = { Color.white, new Color(1f, 0.85f, 0.1f), new Color(0.2f, 0.3f, 0.9f), new Color(0.9f, 0.15f, 0.15f), new Color(0.5f, 0.2f, 0.6f), new Color(1f, 0.5f, 0.1f), new Color(0.05f, 0.05f, 0.05f) };
                            for (int k = 0; k < balls.Length; k++) MeshFactory.Sphere(r.root, "PoolBall", r.b + new Vector3(5.2f + (k % 4) * 0.35f, 0.88f, 10.8f + (k / 4) * 0.35f), Vector3.one * 0.12f, M(balls[k]), false);
                            SpotAt(r, new Vector3(6f, 0f, 9.6f), 1.3f, "Bilardo oyna  ·  $5", Pool);
                            Stand(r, new Vector3(1.5f, 0f, 8.3f), Vector3.forward);
                        }
                        break;
                    }
                case VType.Burger: case VType.Pizza:
                    {
                        bool bg = t == VType.Burger;
                        Shell(r, bg ? new Color(0.95f, 0.85f, 0.4f) : new Color(0.9f, 0.85f, 0.75f), bg ? new Color(0.85f, 0.2f, 0.18f) : new Color(0.55f, 0.35f, 0.2f), bg ? new Color(0.85f, 0.15f, 0.1f) : new Color(0.2f, 0.6f, 0.3f));
                        Sign(r, bg ? "BURGER" : "PİZZA", bg ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.35f, 0.25f));
                        CounterAt(r, 0f, 10f, 7f, new Color(0.95f, 0.95f, 0.95f));
                        Screen(r, new Vector3(-2.5f, 2.9f, r.D - 0.1f), 2.4f, 0.9f, new Color(1f, 0.85f, 0.4f));
                        Screen(r, new Vector3(2.5f, 2.9f, r.D - 0.1f), 2.4f, 0.9f, new Color(1f, 0.6f, 0.3f));
                        if (!bg) B(r, "Oven", new Vector3(-6f, 1.0f, r.D - 0.9f), new Vector3(2.4f, 2f, 1.4f), M(new Color(0.6f, 0.3f, 0.2f)));
                        TableSet(r, -6f, 4.5f, new Color(0.9f, 0.3f, 0.2f), true); TableSet(r, 6f, 4.5f, new Color(0.9f, 0.3f, 0.2f), true); TableSet(r, 6f, 7.8f, new Color(0.9f, 0.3f, 0.2f), true);
                        Stand(r, new Vector3(-1f, 0f, 8.6f), Vector3.forward);
                        break;
                    }
                case VType.Hospital:
                    r.W = 22f; r.D = 16f;
                    Shell(r, new Color(0.93f, 0.96f, 0.97f), new Color(0.8f, 0.86f, 0.88f), new Color(0.3f, 0.6f, 0.9f));
                    Sign(r, "ACİL SERVİS", new Color(1f, 0.25f, 0.25f));
                    CounterAt(r, -5f, 7f, 5f, new Color(0.85f, 0.92f, 0.95f));
                    for (int k = 0; k < 3; k++)
                    {
                        float x = 3f + k * 3f;
                        B(r, "Bed", new Vector3(x, 0.45f, 12f), new Vector3(1.1f, 0.5f, 2.1f), M(Color.white));
                        B(r, "BedFrame", new Vector3(x, 0.2f, 12f), new Vector3(1.15f, 0.4f, 2.15f), MaterialLibrary.Metal, false);
                        B(r, "Curtain", new Vector3(x + 1.5f, 1.3f, 12f), new Vector3(0.04f, 2.2f, 2.4f), M(new Color(0.6f, 0.85f, 0.85f)), false);
                        B(r, "Monitor", new Vector3(x - 0.7f, 1.4f, 13.2f), new Vector3(0.4f, 0.3f, 0.1f), N(new Color(0.3f, 1f, 0.5f)), false);
                    }
                    for (int k = 0; k < 6; k++) { B(r, "WaitChair", new Vector3(-9f + k * 0.8f, 0.45f, 3.5f), new Vector3(0.6f, 0.1f, 0.55f), M(new Color(0.3f, 0.55f, 0.85f)), false); if (k % 2 == 0) { r.seats.Add(new Vector3(-9f + k * 0.8f, 0f, 3.5f)); r.seatFace.Add(Vector3.forward); } }
                    Stand(r, new Vector3(-5f, 0f, 5.6f), Vector3.forward);
                    break;
                case VType.Police:
                    r.W = 22f; r.D = 16f;
                    Shell(r, new Color(0.75f, 0.8f, 0.88f), new Color(0.4f, 0.42f, 0.46f), new Color(0.15f, 0.25f, 0.6f));
                    Sign(r, "WLPD KARAKOL", new Color(0.35f, 0.55f, 1f));
                    CounterAt(r, 0f, 7f, 6f, new Color(0.2f, 0.25f, 0.4f));
                    for (int k = 0; k < 4; k++) { B(r, "Desk", new Vector3(-8f + k * 2.6f, 0.4f, 11.5f), new Vector3(1.8f, 0.8f, 0.9f), MaterialLibrary.Wood); B(r, "PC", new Vector3(-8f + k * 2.6f, 1.05f, 11.7f), new Vector3(0.5f, 0.4f, 0.05f), N(new Color(0.4f, 0.7f, 1f)), false); r.seats.Add(new Vector3(-8f + k * 2.6f, 0f, 12.4f)); r.seatFace.Add(Vector3.back); }
                    for (int k = 0; k < 3; k++) { B(r, "Cell", new Vector3(6f + k * 2.2f, 1.5f, r.D - 1f), new Vector3(2f, 3f, 0.08f), MaterialLibrary.Metal, false); for (int bar = 0; bar < 6; bar++) B(r, "Bar", new Vector3(5.2f + k * 2.2f + bar * 0.3f, 1.5f, r.D - 2f), new Vector3(0.05f, 3f, 0.05f), MaterialLibrary.Metal); }
                    B(r, "WantedBoard", new Vector3(-r.W / 2f + 0.06f, 1.8f, 6f), new Vector3(0.04f, 1.4f, 2.4f), M(new Color(0.85f, 0.75f, 0.55f)), false);
                    Stand(r, new Vector3(-4f, 0f, 4f), Vector3.right);
                    break;
                case VType.School:
                    // a classroom: grey below, cream above, smart board between two white boards, light desks on blue legs
                    r.W = 14f; r.D = 13f; r.H = 3.6f;
                    {
                        Color cream = new Color(0.95f, 0.91f, 0.8f), grey = new Color(0.6f, 0.61f, 0.63f), desk = new Color(0.82f, 0.66f, 0.44f), legs = new Color(0.15f, 0.35f, 0.7f), white = new Color(0.97f, 0.97f, 0.96f);
                        Shell(r, cream, new Color(0.62f, 0.58f, 0.52f), grey);
                        B(r, "DadoB", new Vector3(0f, 0.65f, r.D - 0.02f), new Vector3(r.W, 1.3f, 0.02f), M(grey), false); for (int s = -1; s <= 1; s += 2) B(r, "Dado", new Vector3(s * (r.W / 2f - 0.02f), 0.65f, r.D / 2f), new Vector3(0.02f, 1.3f, r.D), M(grey), false);
                        B(r, "BoardFrame", new Vector3(0f, 1.75f, r.D - 0.08f), new Vector3(7.4f, 1.5f, 0.06f), M(new Color(0.75f, 0.77f, 0.8f)), false); for (int s = -1; s <= 1; s += 2) B(r, "WhiteBoard", new Vector3(s * 2.6f, 1.75f, r.D - 0.13f), new Vector3(2f, 1.36f, 0.04f), M(white), false);
                        B(r, "SmartBoard", new Vector3(0f, 1.78f, r.D - 0.16f), new Vector3(2.5f, 1.45f, 0.08f), M(new Color(0.08f, 0.08f, 0.09f)), false); B(r, "Slide", new Vector3(0f, 1.8f, r.D - 0.21f), new Vector3(2.3f, 1.26f, 0.02f), N(new Color(0.82f, 0.9f, 0.96f)), false);
                        Board(r, "KÜTLE", new Vector3(0f, 2.2f, r.D - 0.235f), 1.5f, 0.28f, new Color(0.75f, 0.1f, 0.12f)); Board(r, "Değişmeyen madde miktarıdır. Birimi: kilogram (kg)", new Vector3(0f, 1.85f, r.D - 0.235f), 2f, 0.13f, new Color(0.1f, 0.15f, 0.3f)); B(r, "ScaleA", new Vector3(0f, 1.42f, r.D - 0.23f), new Vector3(0.9f, 0.04f, 0.01f), M(new Color(0.2f, 0.3f, 0.5f)), false); B(r, "ScaleB", new Vector3(0f, 1.33f, r.D - 0.23f), new Vector3(0.06f, 0.2f, 0.01f), M(new Color(0.2f, 0.3f, 0.5f)), false);
                        Board(r, "7/A  ·  Hoş geldiniz!", new Vector3(-2.6f, 2f, r.D - 0.16f), 1.6f, 0.2f, new Color(0.1f, 0.2f, 0.6f));
                        for (int q = 0; q < 3; q++) { B(r, "Frame", new Vector3(-1.1f + q * 1.1f, 2.98f, r.D - 0.05f), new Vector3(q == 1 ? 0.6f : 0.8f, q == 1 ? 0.8f : 0.62f, 0.04f), M(new Color(0.55f, 0.36f, 0.18f)), false); B(r, "Print", new Vector3(-1.1f + q * 1.1f, 2.98f, r.D - 0.075f), new Vector3(q == 1 ? 0.5f : 0.7f, q == 1 ? 0.7f : 0.52f, 0.02f), M(q == 1 ? new Color(0.35f, 0.5f, 0.7f) : white), false); }
                        B(r, "PortraitSuit", new Vector3(0f, 2.76f, r.D - 0.09f), new Vector3(0.36f, 0.24f, 0.01f), M(new Color(0.12f, 0.14f, 0.2f)), false); B(r, "PortraitFace", new Vector3(0f, 3.02f, r.D - 0.09f), new Vector3(0.17f, 0.24f, 0.01f), M(new Color(0.88f, 0.7f, 0.58f)), false); B(r, "PortraitHair", new Vector3(0f, 3.14f, r.D - 0.095f), new Vector3(0.19f, 0.06f, 0.01f), M(new Color(0.7f, 0.55f, 0.32f)), false);
                        B(r, "FlagRed", new Vector3(2.4f, 2.98f, r.D - 0.05f), new Vector3(0.9f, 0.6f, 0.02f), M(new Color(0.89f, 0.04f, 0.09f)), false); B(r, "Clock", new Vector3(-2.4f, 2.98f, r.D - 0.06f), new Vector3(0.36f, 0.36f, 0.04f), M(white), false); B(r, "Hand", new Vector3(-2.4f, 3.03f, r.D - 0.09f), new Vector3(0.02f, 0.14f, 0.01f), M(Color.black), false); B(r, "Hand2", new Vector3(-2.35f, 2.98f, r.D - 0.09f), new Vector3(0.1f, 0.02f, 0.01f), M(Color.black), false);
                        // the map of Turkey on the left wall
                        B(r, "MapSea", new Vector3(-r.W / 2f + 0.03f, 2f, 7.5f), new Vector3(0.02f, 1.1f, 2.4f), M(new Color(0.55f, 0.78f, 0.92f)), false); Color[] land = { new Color(0.85f, 0.75f, 0.4f), new Color(0.6f, 0.75f, 0.4f), new Color(0.8f, 0.55f, 0.35f), new Color(0.7f, 0.65f, 0.35f) }; for (int q = 0; q < 14; q++) B(r, "MapLand", new Vector3(-r.W / 2f + 0.045f, 1.98f + (q % 2) * 0.22f - 0.1f, 8.4f - (q / 2) * 0.27f), new Vector3(0.02f, 0.3f + (q % 3) * 0.05f, 0.29f), M(land[(q * 7 / 3) % 4]), false);
                        for (int q = 0; q < 2; q++) B(r, "Window", new Vector3(r.W / 2f - 0.03f, 2.05f, 5.2f + q * 4.2f), new Vector3(0.03f, 1.5f, 3.2f), N(new Color(0.75f, 0.87f, 0.97f)), false); for (int q = 0; q < 8; q++) B(r, "Sash", new Vector3(r.W / 2f - 0.06f, 2.05f, 3.6f + (q % 4) * 1.066f + (q / 4) * 4.2f), new Vector3(0.05f, 1.56f, 0.06f), M(white), false);
                        for (int q = 0; q < 2; q++) B(r, "Cupboard", new Vector3(-r.W / 2f + 0.35f, 0.95f, 2.4f + q * 1.3f), new Vector3(0.6f, 1.9f, 1.2f), M(desk * 0.85f));
                        B(r, "TeacherDesk", new Vector3(4.2f, 0.4f, r.D - 2.3f), new Vector3(1.6f, 0.8f, 0.75f), M(desk * 0.8f)); r.staff = new Vector3(4.2f, 0f, r.D - 1.4f);
                        for (int x = 0; x < 3; x++) for (int z = 0; z < 4; z++)
                        {
                            Vector3 p = new Vector3(-4f + x * 3.6f, 0f, 3.6f + z * 1.65f); B(r, "SchoolDesk", p + new Vector3(0f, 0.68f, 0.5f), new Vector3(1.4f, 0.05f, 0.55f), M(desk)); for (int q = 0; q < 4; q++) B(r, "DeskLeg", p + new Vector3(q % 2 == 0 ? -0.62f : 0.62f, 0.33f, q < 2 ? 0.28f : 0.72f), new Vector3(0.05f, 0.66f, 0.05f), M(legs), false);
                            for (int q = -1; q <= 1; q += 2) { Vector3 c = p + new Vector3(q * 0.35f, 0f, -0.1f); B(r, "Chair", c + Vector3.up * 0.4f, new Vector3(0.4f, 0.04f, 0.38f), M(desk), false); B(r, "ChairBack", c + new Vector3(0f, 0.66f, -0.2f), new Vector3(0.4f, 0.3f, 0.03f), M(desk), false); B(r, "Book", p + new Vector3(q * 0.35f, 0.72f, 0.48f), new Vector3(0.26f, 0.03f, 0.2f), M(q < 0 ? legs : new Color(0.85f, 0.3f, 0.25f)), false); r.seats.Add(c + Vector3.up * 0.04f); r.seatFace.Add(Vector3.forward); }
                        }
                        SpotAt(r, new Vector3(0f, 0f, r.D - 1.5f), 1.9f, "Tahtaya yaz", () => GameManager.I.Notify("Tahtaya yazdın: \"WeeK VII buradaydı\"", UITheme.Cyan));
                    }
                    break;
                case VType.Library:
                    r.W = 20f; r.D = 16f;
                    Shell(r, new Color(0.85f, 0.8f, 0.7f), new Color(0.45f, 0.3f, 0.2f), new Color(0.5f, 0.35f, 0.2f));
                    Color[] books = { new Color(0.6f, 0.15f, 0.15f), new Color(0.15f, 0.3f, 0.55f), new Color(0.2f, 0.45f, 0.25f), new Color(0.75f, 0.6f, 0.3f) };
                    for (int k = 0; k < 4; k++) Shelf(r, -7f + k * 4.6f, 11.5f, 3f, true, books);
                    CounterAt(r, 5f, 5f, 3f, new Color(0.55f, 0.4f, 0.25f));
                    TableSet(r, -5f, 6f, new Color(0.55f, 0.4f, 0.25f), true); TableSet(r, -1f, 6f, new Color(0.55f, 0.4f, 0.25f), true);
                    SpotAt(r, new Vector3(-2.4f, 0f, 10.4f), 1.6f, "Bir kitap oku", () => { string[] f = { "Kitap: \"Ahtapotların üç kalbi var.\"", "Kitap: \"Bal asla bozulmaz.\"", "Kitap: \"Muz teknik olarak bir meyve-ot.\"", "Kitap: \"Los Angeles'ın ilk trafik ışığı 1954'te kuruldu.\" (uydurma)" }; GameManager.I.Notify(f[UnityEngine.Random.Range(0, f.Length)], UITheme.Cyan); });
                    break;
                case VType.Museum:
                    r.W = 22f; r.D = 18f; r.H = 5f;
                    Shell(r, new Color(0.96f, 0.95f, 0.93f), new Color(0.75f, 0.72f, 0.68f), new Color(0.2f, 0.2f, 0.22f));
                    Sign(r, "MÜZE", new Color(0.4f, 1f, 0.9f));
                    CounterAt(r, -7f, 4.5f, 3f, new Color(0.9f, 0.9f, 0.88f));
                    string[] art = { "Neon Gün Batımı (1986)", "Kırmızı Küp", "Palmiye Çalışması No.3", "Kayıp Kaset" };
                    Color[] artC = { new Color(1f, 0.4f, 0.6f), new Color(0.9f, 0.15f, 0.15f), new Color(0.3f, 0.8f, 0.4f), new Color(0.4f, 0.5f, 1f) };
                    for (int k = 0; k < 4; k++)
                    {
                        float x = -7.5f + k * 5f; string an = art[k];
                        Screen(r, new Vector3(x, 2.2f, r.D - 0.1f), 2.6f, 1.8f, artC[k]);
                        B(r, "Pedestal", new Vector3(x, 0.5f, 10f), new Vector3(0.8f, 1f, 0.8f), M(Color.white));
                        B(r, "Sculpture", new Vector3(x, 1.4f, 10f), new Vector3(0.45f, 0.8f, 0.45f), M(artC[(k + 1) % 4]), false);
                        SpotAt(r, new Vector3(x, 0f, r.D - 1.8f), 1.4f, "İncele: " + an, () => GameManager.I.Notify("\"" + an + "\" · sanatçı bilinmiyor · değeri paha biçilemez", UITheme.Cyan));
                        Stand(r, new Vector3(x + 0.8f, 0f, r.D - 2.4f), Vector3.forward);
                    }
                    break;
                case VType.Hotel:
                    r.W = 22f; r.D = 16f; r.H = 5f;
                    Shell(r, new Color(0.9f, 0.85f, 0.75f), new Color(0.35f, 0.25f, 0.2f), new Color(0.85f, 0.7f, 0.35f));
                    Sign(r, "OTEL", new Color(1f, 0.85f, 0.4f));
                    CounterAt(r, 5f, 10f, 6f, new Color(0.4f, 0.28f, 0.2f));
                    Sofa(r, -6f, 5f, 2.6f, new Color(0.6f, 0.2f, 0.25f), false); Sofa(r, -6f, 8.5f, 2.6f, new Color(0.6f, 0.2f, 0.25f), true);
                    B(r, "CoffeeTable", new Vector3(-6f, 0.35f, 6.75f), new Vector3(1.6f, 0.08f, 0.9f), MaterialLibrary.Wood);
                    B(r, "Elevator", new Vector3(-8f, 1.6f, r.D - 0.1f), new Vector3(2f, 3.2f, 0.1f), MaterialLibrary.Metal, false);
                    SpotAt(r, new Vector3(-8f, 0f, r.D - 1.2f), 1.5f, "Asansör", () => GameManager.I.Notify("Asansör: \"Oda kartınız yok. Resepsiyona başvurun.\"", UITheme.Muted));
                    r.target = new Vector3(9.5f, 0f, r.D - 0.7f); Vault(r, false);
                    Plant(r, 9.8f, 2f); Plant(r, -9.8f, 2f);
                    Stand(r, new Vector3(5f, 0f, 8.6f), Vector3.forward);
                    break;
                case VType.Gym:
                    r.W = 22f; r.D = 16f;
                    Shell(r, new Color(0.25f, 0.27f, 0.3f), new Color(0.12f, 0.12f, 0.14f), new Color(0.3f, 0.95f, 0.5f));
                    Sign(r, "SPOR SALONU", new Color(0.4f, 1f, 0.5f));
                    CounterAt(r, -7f, 4.5f, 3f, new Color(0.2f, 0.2f, 0.22f));
                    for (int k = 0; k < 4; k++) { B(r, "Treadmill", new Vector3(-6f + k * 2.2f, 0.25f, 12.5f), new Vector3(0.9f, 0.5f, 2f), M(new Color(0.15f, 0.15f, 0.17f))); B(r, "TreadScreen", new Vector3(-6f + k * 2.2f, 1.3f, 13.4f), new Vector3(0.6f, 0.4f, 0.1f), N(new Color(0.3f, 0.95f, 0.5f)), false); }
                    for (int k = 0; k < 2; k++) { B(r, "Bench", new Vector3(4f + k * 3.5f, 0.45f, 7f), new Vector3(0.5f, 0.15f, 1.6f), M(new Color(0.1f, 0.1f, 0.1f))); B(r, "Barbell", new Vector3(4f + k * 3.5f, 1.1f, 7.5f), new Vector3(2f, 0.06f, 0.06f), MaterialLibrary.Metal, false); }
                    B(r, "MirrorWall", new Vector3(r.W / 2f - 0.05f, 1.5f, 8f), new Vector3(0.04f, 2.2f, 8f), MaterialLibrary.Glass("walkin_mirror", new Color(0.85f, 0.9f, 0.95f, 0.6f)), false);
                    SpotAt(r, new Vector3(4f, 0f, 5.8f), 1.5f, "Bench press yap", () => { PlayerAnim("stretch", 1f); GameManager.I.HealPlayer(10); GameManager.I.Notify("10 tekrar! Kaslar yanıyor (+10 HP)", UITheme.Good); });
                    SpotAt(r, new Vector3(-3.8f, 0f, 11f), 1.6f, "Koşu bandı", () => { PlayerAnim("jog", 1f); GameManager.I.HealPlayer(5); GameManager.I.Notify("2 km koştun (+5 HP)", UITheme.Good); });
                    Stand(r, new Vector3(7.5f, 0f, 5.8f), Vector3.forward);
                    break;
                case VType.GasStore:
                    Shell(r, new Color(0.95f, 0.95f, 0.95f), new Color(0.7f, 0.7f, 0.72f), new Color(0.95f, 0.55f, 0.1f));
                    Sign(r, "7/24 MARKET", new Color(1f, 0.6f, 0.15f));
                    CounterAt(r, 5f, 4.5f, 4f, new Color(0.95f, 0.55f, 0.15f));
                    Shelf(r, -5f, 7f, 5f, true, snacks); Shelf(r, -5f, 10.5f, 5f, true, snacks); Shelf(r, 1.5f, 9f, 4f, true, snacks);
                    for (int k = 0; k < 4; k++) B(r, "Fridge", new Vector3(-7f + k * 1.6f, 1.1f, r.D - 0.5f), new Vector3(1.5f, 2.2f, 0.8f), MaterialLibrary.Glass("walkin_fridge", new Color(0.7f, 0.9f, 1f, 0.5f)));
                    r.target = new Vector3(7.5f, 0f, r.D - 0.7f); Vault(r, false);
                    Stand(r, new Vector3(-5f, 0f, 8.8f), Vector3.right); Stand(r, new Vector3(5f, 0f, 3.2f), Vector3.forward);
                    break;
                case VType.Electronics: case VType.Records:
                    {
                        bool el = t == VType.Electronics;
                        Shell(r, el ? new Color(0.95f, 0.95f, 0.97f) : new Color(0.3f, 0.2f, 0.25f), el ? new Color(0.6f, 0.62f, 0.66f) : new Color(0.25f, 0.18f, 0.15f), el ? new Color(0.1f, 0.8f, 0.9f) : new Color(0.95f, 0.4f, 0.2f));
                        Sign(r, el ? "ELEKTRONİK" : "PLAK & MÜZİK", el ? new Color(0.2f, 0.9f, 1f) : new Color(1f, 0.5f, 0.3f));
                        CounterAt(r, 5f, 10f, 4f, new Color(0.15f, 0.15f, 0.17f));
                        if (el) { for (int k = 0; k < 4; k++) Screen(r, new Vector3(-7f + k * 3f, 2f, r.D - 0.1f), 2.4f, 1.4f, new Color(0.2f + k * 0.2f, 0.5f, 1f - k * 0.15f)); for (int k = 0; k < 3; k++) Case(r, -6f + k * 3.5f, 6f, 2.2f, new Color(0.3f, 0.9f, 1f)); }
                        else { Color[] vinyl = { new Color(0.9f, 0.2f, 0.3f), new Color(0.2f, 0.2f, 0.25f), new Color(0.95f, 0.8f, 0.2f), new Color(0.3f, 0.6f, 0.95f) }; for (int k = 0; k < 3; k++) Shelf(r, -6f + k * 3.6f, 7f, 2.8f, true, vinyl); SpotAt(r, new Vector3(-6f, 0f, 5.6f), 1.5f, "Plak dinle", () => { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.RadioTune, 0.6f); GameManager.I.Notify("Kulaklıkta eski bir synthwave plağı çalıyor…", UITheme.Pink); }); }
                        r.target = new Vector3(7.5f, 0f, r.D - 0.7f); Vault(r, false);
                        Stand(r, new Vector3(-6f, 0f, 4.8f), Vector3.forward); Stand(r, new Vector3(1f, 0f, 4.8f), Vector3.forward);
                        break;
                    }
                case VType.Arcade:
                    r.W = 20f; r.D = 16f;
                    Shell(r, new Color(0.08f, 0.06f, 0.14f), new Color(0.12f, 0.08f, 0.2f), new Color(0.3f, 0.9f, 1f));
                    Sign(r, "ATARİ SALONU", new Color(1f, 0.3f, 0.9f));
                    CounterAt(r, -6.5f, 4.5f, 3f, new Color(0.9f, 0.3f, 0.8f));
                    Color[] neon = { new Color(1f, 0.3f, 0.8f), new Color(0.3f, 0.9f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.4f, 1f, 0.4f) };
                    string[] games = { "Neon Yarış", "Uzay Köftecisi", "Küp Dövüşçü", "Palmiye Zıplatma" };
                    for (int k = 0; k < 8; k++)
                    {
                        float x = -7f + (k % 4) * 3.3f, z = k < 4 ? r.D - 0.7f : 9f;
                        Machine(r, x, z, neon[k % 4]);
                        string gn = games[k % 4];
                        if (k < 4) SpotAt(r, new Vector3(x, 0f, z - 1.2f), 1.1f, "Oyna: " + gn + "  ·  $2", () => Arcade(gn));
                        if (k >= 4 && k % 2 == 0) Stand(r, new Vector3(x, 0f, z - 1.1f), Vector3.forward);
                    }
                    B(r, "AirHockey", new Vector3(5f, 0.45f, 5.5f), new Vector3(1.4f, 0.9f, 2.4f), N(new Color(0.3f, 0.6f, 1f)));
                    break;
                case VType.Bowling:
                    r.W = 26f; r.D = 24f; r.H = 4.5f;
                    Shell(r, new Color(0.15f, 0.12f, 0.25f), new Color(0.25f, 0.2f, 0.35f), new Color(1f, 0.4f, 0.8f));
                    Sign(r, "BOWLING", new Color(0.5f, 0.8f, 1f));
                    CounterAt(r, -9f, 5f, 4f, new Color(0.9f, 0.3f, 0.6f));
                    for (int k = 0; k < 5; k++)
                    {
                        float x = -6f + k * 3.6f;
                        B(r, "Lane", new Vector3(x, 0.02f, 15f), new Vector3(2.4f, 0.04f, 14f), M(new Color(0.85f, 0.65f, 0.4f)), false);
                        B(r, "Gutter", new Vector3(x - 1.4f, 0.01f, 15f), new Vector3(0.3f, 0.02f, 14f), MaterialLibrary.Metal, false);
                        for (int p = 0; p < 4; p++) for (int q = 0; q <= p; q++) B(r, "Pin", new Vector3(x - p * 0.15f + q * 0.3f, 0.2f, 21.2f + p * 0.3f), new Vector3(0.1f, 0.4f, 0.1f), M(Color.white), false);
                        Screen(r, new Vector3(x, 3.4f, 8.2f), 2f, 0.8f, new Color(0.4f, 0.8f, 1f));
                        Sofa(r, x, 6.3f, 2f, new Color(0.3f, 0.3f, 0.6f), false);
                    }
                    SpotAt(r, new Vector3(-6f, 0f, 8.3f), 1.6f, "Topu at  ·  $10", Bowl);
                    break;
                case VType.Cinema:
                    r.W = 22f; r.D = 22f; r.H = 6f;
                    Shell(r, new Color(0.3f, 0.08f, 0.1f), new Color(0.2f, 0.06f, 0.08f), new Color(0.95f, 0.75f, 0.3f));
                    CounterAt(r, -6f, 5f, 4f, new Color(0.95f, 0.75f, 0.3f));
                    B(r, "Popcorn", new Vector3(-7.4f, 1.4f, 5f), new Vector3(0.7f, 0.7f, 0.6f), M(new Color(1f, 0.95f, 0.6f)), false);
                    Screen(r, new Vector3(0f, 3.4f, r.D - 0.15f), 14f, 5f, new Color(0.75f, 0.85f, 1f));
                    for (int row = 0; row < 5; row++)
                        for (int s = 0; s < 8; s++)
                        {
                            Vector3 p = new Vector3(-5.6f + s * 1.6f, row * 0.35f, 9f + row * 1.8f);
                            B(r, "Riser", new Vector3(0f, row * 0.35f - 0.15f, p.z), new Vector3(14f, 0.32f, 1.8f), M(new Color(0.18f, 0.05f, 0.07f)));
                            B(r, "Seat", p + new Vector3(0f, 0.4f, 0f), new Vector3(0.7f, 0.15f, 0.7f), M(new Color(0.7f, 0.1f, 0.12f)), false);
                            B(r, "SeatBack", p + new Vector3(0f, 0.75f, -0.32f), new Vector3(0.7f, 0.7f, 0.12f), M(new Color(0.7f, 0.1f, 0.12f)), false);
                            if ((row * 3 + s) % 4 == 0) { r.seats.Add(p + new Vector3(0f, 0f, 0f)); r.seatFace.Add(Vector3.back); }
                        }
                    SpotAt(r, new Vector3(-5.6f, 0f, 7.6f), 1.5f, "Filmi izle", () => FilmHall.Choose(r.root));
                    r.target = new Vector3(9.5f, 0f, 6.5f); Vault(r, false);
                    break;
                case VType.Office:
                    r.W = 22f; r.D = 16f;
                    Shell(r, new Color(0.88f, 0.9f, 0.92f), new Color(0.35f, 0.38f, 0.42f), new Color(0.2f, 0.45f, 0.75f));
                    Sign(r, "OFİS KULESİ", new Color(0.5f, 0.8f, 1f));
                    CounterAt(r, 0f, 6f, 5f, new Color(0.25f, 0.3f, 0.38f));
                    for (int k = 0; k < 3; k++) B(r, "Elevator", new Vector3(-6f + k * 6f, 1.6f, r.D - 0.1f), new Vector3(2f, 3.2f, 0.1f), MaterialLibrary.Metal, false);
                    for (int k = 0; k < 4; k++) { B(r, "Cubicle", new Vector3(-8f + k * 2.2f, 0.75f, 10f), new Vector3(2f, 1.5f, 0.08f), M(new Color(0.55f, 0.6f, 0.65f)), false); r.seats.Add(new Vector3(-8f + k * 2.2f, 0f, 10.8f)); r.seatFace.Add(Vector3.back); }
                    B(r, "WaterCooler", new Vector3(8f, 0.7f, 9f), new Vector3(0.45f, 1.4f, 0.45f), M(new Color(0.6f, 0.85f, 1f)));
                    SpotAt(r, new Vector3(8f, 0f, 8f), 1.3f, "Su iç", () => { GameManager.I.HealPlayer(5); GameManager.I.Notify("Buz gibi su (+5 HP). Ofis dedikodusu: muhasebeden Erol yine geç kalmış.", UITheme.Cyan); });
                    SpotAt(r, new Vector3(0f, 0f, r.D - 1.2f), 1.5f, "Asansör", () => GameManager.I.Notify("Asansör: \"Kart okutun.\" Kartın yok.", UITheme.Muted));
                    break;
                case VType.Apartment:
                    r.W = 16f; r.D = 12f;
                    Shell(r, new Color(0.9f, 0.86f, 0.78f), new Color(0.55f, 0.45f, 0.35f), new Color(0.5f, 0.35f, 0.25f));
                    CounterAt(r, -4.5f, 4.5f, 2.5f, new Color(0.5f, 0.35f, 0.25f));
                    for (int k = 0; k < 12; k++) B(r, "Mailbox", new Vector3(4f + (k % 4) * 0.6f, 1.2f + (k / 4) * 0.45f, r.D - 0.15f), new Vector3(0.5f, 0.38f, 0.2f), M(new Color(0.75f, 0.7f, 0.55f)), false);
                    B(r, "Stairs", new Vector3(-5f, 1f, r.D - 1.5f), new Vector3(3f, 2f, 3f), M(new Color(0.6f, 0.55f, 0.5f)));
                    SpotAt(r, new Vector3(5f, 0f, r.D - 1.2f), 1.5f, "Posta kutularına bak", () => GameManager.I.Notify("Hepsi kilitli. Birinde \"Kapıcıya yemek bırakmayın\" notu var.", UITheme.Muted));
                    Sofa(r, 4f, 4f, 2.2f, new Color(0.4f, 0.45f, 0.3f), false);
                    break;
                case VType.Tattoo:
                    Shell(r, new Color(0.15f, 0.15f, 0.17f), new Color(0.2f, 0.2f, 0.22f), new Color(0.9f, 0.2f, 0.3f));
                    Sign(r, "DÖVME", new Color(1f, 0.3f, 0.35f));
                    CounterAt(r, -5f, 4.5f, 3f, new Color(0.2f, 0.2f, 0.25f));
                    for (int k = 0; k < 2; k++) { B(r, "TattooChair", new Vector3(2f + k * 4f, 0.55f, 9f), new Vector3(0.9f, 0.3f, 2f), M(new Color(0.1f, 0.1f, 0.1f))); B(r, "Lamp", new Vector3(3f + k * 4f, 1.8f, 9f), new Vector3(0.3f, 0.1f, 0.3f), N(Color.white), false); r.seats.Add(new Vector3(2f + k * 4f, 0f, 9f)); r.seatFace.Add(Vector3.left); }
                    for (int k = 0; k < 6; k++) Screen(r, new Vector3(-7f + k * 1.4f, 2f, r.D - 0.1f), 1.1f, 1.1f, new Color(0.9f, 0.85f - k * 0.1f, 0.6f));
                    r.target = new Vector3(-7.5f, 0f, r.D - 0.7f); Vault(r, false);
                    break;
                default: // CarDealer
                    r.W = 26f; r.D = 20f; r.H = 5.5f;
                    Shell(r, new Color(0.96f, 0.96f, 0.97f), new Color(0.85f, 0.85f, 0.88f), new Color(0.9f, 0.15f, 0.2f));
                    Sign(r, "OTO GALERİ", new Color(1f, 0.25f, 0.3f));
                    CounterAt(r, 8f, 5f, 4f, new Color(0.15f, 0.15f, 0.18f));
                    Color[] paints = { new Color(0.95f, 0.15f, 0.2f), new Color(0.2f, 0.4f, 0.95f), new Color(1f, 0.55f, 0.1f), new Color(0.1f, 0.1f, 0.12f) };
                    for (int k = 0; k < 4; k++)
                    {
                        float x = -8f + (k % 2) * 7f, z = 8f + (k / 2) * 6f;
                        B(r, "Turntable", new Vector3(x, 0.05f, z), new Vector3(5f, 0.1f, 5f), MaterialLibrary.Metal);
                        Material p = MaterialLibrary.CarPaint(paints[k]);
                        B(r, "CarBody", new Vector3(x, 0.65f, z), new Vector3(1.9f, 0.7f, 4.3f), p);
                        B(r, "CarCabin", new Vector3(x, 1.25f, z - 0.2f), new Vector3(1.6f, 0.55f, 2.1f), MaterialLibrary.DarkGlass, false);
                        for (int wx = -1; wx <= 1; wx += 2) for (int wz = -1; wz <= 1; wz += 2) B(r, "Wheel", new Vector3(x + wx * 0.95f, 0.35f, z + wz * 1.4f), new Vector3(0.25f, 0.7f, 0.7f), MaterialLibrary.Rubber, false);
                        Stand(r, new Vector3(x + 2.6f, 0f, z), Vector3.left);
                    }
                    r.target = new Vector3(11.5f, 0f, r.D - 0.7f); Vault(r, false);
                    break;
            }
            if (t != VType.Police && t != VType.Hospital && t != VType.School && t != VType.Library && t != VType.Museum && t != VType.Apartment)
                r.spots.Add(new Spot { p = new Vector3(r.W / 2f - 1.6f, 0f, 2.4f), r = 1.3f, labelFn = BizLabel, act = BizAct });
            r.root.gameObject.SetActive(false);
            return r;
        }

        // ------------------------------------------------------------------ owning the business

        string BizLabel()
        {
            if (current == null) return "";
            if (Business.Owns(current)) return "İŞLETMEN  ·  ~" + UIFactory.Money(Business.Income(current)) + " / 5 dk  ·  durumu sor";
            return "İşletmeyi satın al  ·  " + UIFactory.Money(Business.Price(current)) + "  ·  gelir: ~" + UIFactory.Money(Business.Income(current)) + " / 5 dk";
        }

        void BizAct()
        {
            if (current == null) return;
            if (Business.Owns(current))
            {
                Business.Manage(current);
                return;
            }
            int price = Business.Price(current);
            if (!GameManager.I.SpendMoney(price)) return;
            Business.Buy(current);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.9f);
            GameManager.I.Notify("ARTIK SENİN: " + current.name + "  ·  her 5 dakikada ~" + UIFactory.Money(Business.Income(current)) + " kazanacaksın", UITheme.Good);
            Subtitles.Say("Eski sahibi", "Hayırlı olsun! Müşterilere iyi bak.", UITheme.Amber);
        }

        // ------------------------------------------------------------------ shooting range, darts, pool

        float rangeUntil = -1f;
        int rangeHits;
        readonly List<RangeTarget> targets = new List<RangeTarget>();

        void StartRange()
        {
            if (Time.time < rangeUntil) return;
            WeaponDef w = GameManager.I.Player.Combat != null ? GameManager.I.Player.Combat.Equipped : null;
            if (w == null || w.cls == WeaponClass.Melee || w.cls == WeaponClass.Thrown) { GameManager.I.Notify("Önce bir ateşli silah seç (Tab).", UITheme.Bad); return; }
            if (!GameManager.I.SpendMoney(20)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            rangeHits = 0;
            rangeUntil = Time.time + 30f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = room.b + new Vector3(-11f + (i % 3) * 1.5f, 1.1f + (i / 3) * 0.9f, room.D - 1.2f - (i % 2) * 1.5f);
                RangeTarget t = RangeTarget.Create(p, this);
                targets.Add(t); people.Add(t.gameObject);
            }
            GameManager.I.Notify("POLİGON  ·  30 saniye! Hedefleri vur.", UITheme.Amber);
        }

        public void OnTargetHit(RangeTarget t)
        {
            rangeHits++;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.MetalPing, 0.5f, 1.2f);
        }

        void UpdateRange()
        {
            if (rangeUntil < 0f || Time.time < rangeUntil) return;
            rangeUntil = -1f;
            for (int i = 0; i < targets.Count; i++) if (targets[i] != null) Destroy(targets[i].gameObject);
            targets.Clear();
            int reward = rangeHits >= 25 ? 150 : rangeHits >= 15 ? 60 : 0;
            string grade = rangeHits >= 25 ? "Keskin nişancı!" : rangeHits >= 15 ? "İyi atış." : "Biraz daha pratik.";
            GameManager.I.Notify("POLİGON BİTTİ  ·  " + rangeHits + " isabet  ·  " + grade + (reward > 0 ? "  +" + UIFactory.Money(reward) : ""), UITheme.Pink);
            if (reward > 0) GameManager.I.AddMoney(reward, true);
        }

        void Darts()
        {
            PlayerAnim("throw", 1.1f);
            int total = 0; string detail = "";
            for (int i = 0; i < 3; i++)
            {
                float roll = UnityEngine.Random.value;
                int d = roll < 0.08f ? 60 : roll < 0.14f ? 50 : roll < 0.3f ? UnityEngine.Random.Range(1, 21) * 3 : roll < 0.4f ? UnityEngine.Random.Range(1, 21) * 2 : roll < 0.95f ? UnityEngine.Random.Range(1, 21) : 0;
                total += d; detail += (i > 0 ? " + " : "") + d;
            }
            GameManager.I.Notify("DART  ·  " + detail + " = " + total + (total >= 150 ? "  ·  MÜTHİŞ!" : total == 0 ? "  ·  duvara attın" : ""), UITheme.Pink);
        }

        void Pool()
        {
            if (!GameManager.I.SpendMoney(5)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            PlayerAnim("push", 0.8f);
            bool win = UnityEngine.Random.value < 0.55f;
            int left = UnityEngine.Random.Range(1, 6);
            GameManager.I.Notify(win ? "BİLARDO  ·  8 topu soktun, kazandın! +$15" : "BİLARDO  ·  rakip kazandı, sende " + left + " top kalmıştı.", win ? UITheme.Good : UITheme.Muted);
            if (win) GameManager.I.AddMoney(15, true);
        }

        void Arcade(string game)
        {
            if (!GameManager.I.SpendMoney(2)) { GameManager.I.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            int score = UnityEngine.Random.Range(1200, 99999);
            bool record = score > 90000;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f, 1.3f);
            GameManager.I.Notify(game + "  ·  " + score.ToString("N0") + " puan" + (record ? "  ·  YENİ REKOR! +$50" : ""), UITheme.Pink);
            if (record) GameManager.I.AddMoney(50, true);
        }
    }

    /// <summary>Pop-up target at the shooting range: falls back when hit, springs up again a moment later.</summary>
    public class RangeTarget : MonoBehaviour, IDamageable
    {
        WalkIns owner; float upAt; bool up = true; Transform plate;
        public bool IsDead { get { return false; } }

        public static RangeTarget Create(Vector3 pos, WalkIns owner)
        {
            GameObject go = new GameObject("RangeTarget");
            go.transform.position = pos;
            RangeTarget t = go.AddComponent<RangeTarget>();
            t.owner = owner;
            t.plate = MeshFactory.Box(go.transform, "Plate", Vector3.zero, new Vector3(0.6f, 0.8f, 0.05f), MaterialLibrary.Cloth(Color.white), false).transform;
            MeshFactory.Box(t.plate, "Ring", new Vector3(0f, 0f, -0.6f), new Vector3(0.6f, 0.6f, 0.5f), MaterialLibrary.Cloth(new Color(0.9f, 0.15f, 0.15f)), false);
            MeshFactory.Box(t.plate, "Bull", new Vector3(0f, 0f, -1.2f), new Vector3(0.25f, 0.2f, 0.5f), MaterialLibrary.Neon(new Color(1f, 0.85f, 0.2f)), false);
            BoxCollider bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(0.6f, 0.8f, 0.2f);
            return t;
        }

        void Update()
        {
            if (!up && Time.time > upAt) { up = true; plate.localRotation = Quaternion.identity; GetComponent<Collider>().enabled = true; }
            if (up) transform.position += Vector3.right * Mathf.Sin(Time.time * 1.7f + transform.position.z) * 0.6f * Time.deltaTime;
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (!up) return;
            up = false; upAt = Time.time + UnityEngine.Random.Range(0.8f, 1.8f);
            plate.localRotation = Quaternion.Euler(-80f, 0f, 0f);
            GetComponent<Collider>().enabled = false;
            if (owner != null) owner.OnTargetHit(this);
        }
    }

    /// <summary>Security camera in a heist building: red blinking light, breaks with one shot.</summary>
    public class HeistCamera : MonoBehaviour, IDamageable
    {
        bool alive = true, powered = true;
        Renderer led;
        public bool Alive { get { return alive && powered; } }
        public bool IsDead { get { return !alive; } }

        public static HeistCamera Create(Vector3 pos, Vector3 lookAt)
        {
            GameObject go = new GameObject("HeistCamera");
            go.transform.position = pos;
            Vector3 d = lookAt - pos; if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(d);
            HeistCamera c = go.AddComponent<HeistCamera>();
            MeshFactory.Box(go.transform, "CamBody", Vector3.zero, new Vector3(0.22f, 0.2f, 0.45f), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.92f)), false);
            GameObject l = MeshFactory.Box(go.transform, "CamLed", new Vector3(0f, 0.06f, 0.24f), new Vector3(0.05f, 0.05f, 0.03f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.1f)), false);
            c.led = l.GetComponent<Renderer>();
            BoxCollider bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(0.35f, 0.35f, 0.55f);
            return c;
        }

        public void PowerOff() { powered = false; if (led != null) led.enabled = false; }

        void Update()
        {
            if (led != null && alive && powered) led.enabled = Mathf.Repeat(Time.time, 1f) < 0.5f;
        }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (!alive) return;
            alive = false;
            if (led != null) led.enabled = false;
            transform.rotation *= Quaternion.Euler(35f, 0f, 20f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GlassBreak, transform.position, 0.7f);
            if (WalkIns.I != null) WalkIns.I.OnCameraBroken();
        }
    }

    /// <summary>Armed guard: stands watch, punches knock him out quietly, guns are loud. When the alarm rings he shoots back.</summary>
    public class HeistGuard : MonoBehaviour, IDamageable
    {
        CharacterRig rig;
        WalkIns owner;
        float hp = 100f, nextShot;
        bool down;
        public bool IsDead { get { return down; } }
        public bool IsAwake { get { return !down; } }

        public static HeistGuard Create(Vector3 pos, System.Random rng, WalkIns owner)
        {
            GameObject go = new GameObject("HeistGuard");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            HeistGuard g = go.AddComponent<HeistGuard>();
            g.owner = owner;
            CharacterStyle st = CharacterBuilder.RandomStyle(rng);
            st.shirt = new Color(0.12f, 0.14f, 0.2f); st.pants = new Color(0.08f, 0.08f, 0.1f); st.hatOn = true; st.hat = new Color(0.1f, 0.1f, 0.14f); st.sunglasses = true;
            g.rig = CharacterBuilder.Build(go.transform, st, false, "Guard");
            CapsuleCollider cc = go.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0f, 0.95f, 0f); cc.height = 1.9f; cc.radius = 0.3f;
            WeaponDef pistol = GameData.Weapon("pistol");
            if (pistol != null && g.rig != null && g.rig.handR != null) WeaponModelFactory.BuildGun(pistol, g.rig.handR);
            return g;
        }

        void Update()
        {
            if (down || rig == null || owner == null) return;
            Vector3 p = owner.PlayerPos;
            Vector3 to = p - transform.position; to.y = 0f;
            if (owner.Alarm)
            {
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
                rig.anim.SetAiming(true);
                if (Time.time > nextShot && GameManager.I != null && GameManager.I.Phase == GamePhase.Playing)
                {
                    nextShot = Time.time + UnityEngine.Random.Range(0.8f, 1.4f);
                    Vector3 from = transform.position + Vector3.up * 1.5f;
                    Vector3 aim = p + Vector3.up * 1.2f - from;
                    if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, from, 0.8f);
                    RaycastHit hit;
                    bool blocked = Physics.Raycast(from, aim.normalized, out hit, aim.magnitude - 0.6f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<HeistGuard>() != this && hit.collider.GetComponentInParent<PlayerController>() == null;
                    if (!blocked && UnityEngine.Random.value < 0.4f) GameManager.I.DamagePlayer(7f, "silah");
                }
            }
            else if (to.magnitude < 4f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 2f);
        }

        public void KnockOut() { if (!down) { hp = 0f; Down(true); } }

        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source)
        {
            if (down) return;
            bool melee = GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.Combat != null
                && GameManager.I.Player.Combat.Equipped != null && GameManager.I.Player.Combat.Equipped.cls == WeaponClass.Melee
                && Time.time - PlayerCombat.LastShotTime > 0.3f;
            hp -= headshot ? amount * 3f : amount;
            if (melee && !owner.Alarm) hp -= 60f;   // a surprise punch from behind
            if (hp > 0f) { if (!melee) owner.RaiseAlarm("Gardiyan vuruldu"); return; }
            Down(melee);
        }

        void Down(bool melee)
        {
            down = true;
            Collider c = GetComponent<Collider>(); if (c != null) c.enabled = false;
            Vector3 dir = transform.position - owner.PlayerPos; dir.y = 0f;
            Ragdoll rd = Ragdoll.Of(rig);
            if (rd != null) rd.Activate(dir.normalized * 3f + Vector3.up, UnityEngine.Random.insideUnitSphere * 3f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.PedHurt, transform.position, 0.8f);
            owner.OnGuardDown(melee);
        }
    }
}
