using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 2.2 "city life" pack: many small things that make Vice City feel alive.
    /// Achievements (30), odometer + stats, daily bonus, playtime salary, health / armor / cash pickups,
    /// vending machines, golden simits, car wash, speed cameras with records, drift points, fireworks at midnight,
    /// shooting stars, a blimp, hot-air balloons, a rainbow after rain, and Mimbus' phone hints.
    /// Everything is local (works in story and online).
    /// </summary>
    public class CityLife : MonoBehaviour
    {
        public static CityLife I;

        // ------------------------------------------------------------------ stats (saved in PlayerPrefs)
        public float DriveKm, WalkKm, TopSpeed, PlayMinutes, BestDrift;
        public int Pickups, Simits, Washes, Drifts, Fireworks, CarsEntered;
        readonly HashSet<string> unlocked = new HashSet<string>();

        class Ach { public string id, name, desc; public Func<bool> test; }
        readonly List<Ach> achs = new List<Ach>();
        public int AchievementCount { get { return achs.Count; } }
        public int UnlockedCount { get { return unlocked.Count; } }
        public IEnumerable<string> AchievementLines()
        {
            foreach (Ach a in achs) yield return (unlocked.Contains(a.id) ? "★ " : "☆ ") + a.name + " — " + a.desc;
        }

        class Pickup { public GameObject go; public Vector3 pos; public string kind; public float respawn; public Transform spin; }
        readonly List<Pickup> pickups = new List<Pickup>();
        Transform root;
        Vector3 lastPos; bool hasLast;
        float saveTimer, achTimer, salaryTimer, hintTimer = 240f, starTimer = 5f;
        Vehicle lastVehicle;
        GameObject blimp, rainbow;
        readonly List<Transform> balloons = new List<Transform>();
        float driftScore, driftTime;
        int lastFireworkDay = -1;
        readonly List<Vector3> speedCams = new List<Vector3>();
        readonly Dictionary<int, float> camCooldown = new Dictionary<int, float>();
        Vector3 washPos;

        static GameManager G { get { return GameManager.I; } }

        void Awake() { I = this; Load(); BuildAchievements(); }

        bool built; int seen = -1;

        System.Collections.IEnumerator Start()
        {
            // the city (and its materials/colliders) exists only once a game has started
            while (G == null || G.Phase != GamePhase.Playing || G.Player == null) yield return null;
            yield return new WaitForSeconds(1f);
            built = true; DailyBonus();
            while (G.City == null || !G.City.Built) yield return new WaitForSeconds(1f);   // a game that began in NOMI City: the things of Los Angeles come when the city does
            Build();
        }

        void Build()
        {
            root = new GameObject("CityLifeProps").transform;
            root.SetParent(transform, false);
            UnityEngine.Random.State old = UnityEngine.Random.state;
            UnityEngine.Random.InitState(2611);
            // pickups on street level around the grid
            string[] kinds = { "health", "armor", "cash", "vending", "simit" };
            int[] counts = { 18, 12, 16, 14, 10 };
            for (int k = 0; k < kinds.Length; k++)
                for (int i = 0; i < counts[k]; i++)
                {
                    Vector3 p;
                    if (!FindStreetSpot(out p)) continue;
                    MakePickup(kinds[k], p, i);
                }
            for (int i = 0; i < 6; i++) { Vector3 p; if (FindStreetSpot(out p)) speedCams.Add(p); }
            foreach (Vector3 c in speedCams)
            {
                MeshFactory.Box(root, "SpeedCamPole", c + new Vector3(0, 2f, 0), new Vector3(0.15f, 4f, 0.15f), MaterialLibrary.Cloth(new Color(0.3f, 0.3f, 0.32f)));
                MeshFactory.Box(root, "SpeedCam", c + new Vector3(0, 4.1f, 0), new Vector3(0.5f, 0.35f, 0.6f), MaterialLibrary.Cloth(new Color(0.9f, 0.75f, 0.1f)));
                MeshFactory.Box(root, "SpeedCamLens", c + new Vector3(0, 4.1f, 0.31f), new Vector3(0.2f, 0.2f, 0.02f), MaterialLibrary.Neon(new Color(1f, 0.2f, 0.2f), "speedcam"));
            }
            if (FindStreetSpot(out washPos))
            {
                Material blue = MaterialLibrary.Cloth(new Color(0.15f, 0.45f, 0.9f));
                MeshFactory.Box(root, "WashL", washPos + new Vector3(-3.2f, 2.2f, 0), new Vector3(0.4f, 4.4f, 6f), blue);
                MeshFactory.Box(root, "WashR", washPos + new Vector3(3.2f, 2.2f, 0), new Vector3(0.4f, 4.4f, 6f), blue);
                MeshFactory.Box(root, "WashTop", washPos + new Vector3(0, 4.5f, 0), new Vector3(6.8f, 0.3f, 6f), blue);
                MeshFactory.Box(root, "WashSign", washPos + new Vector3(0, 5.1f, -3f), new Vector3(4f, 0.9f, 0.1f), MaterialLibrary.Neon(new Color(0.3f, 0.9f, 1f), "washsign"));
                MeshFactory.Box(root, "WashBrush", washPos + new Vector3(-2.7f, 1.6f, 0), new Vector3(0.5f, 2.6f, 0.5f), MaterialLibrary.Neon(new Color(0.2f, 0.6f, 1f), "washbrush"));
                MeshFactory.Box(root, "WashBrush2", washPos + new Vector3(2.7f, 1.6f, 0), new Vector3(0.5f, 2.6f, 0.5f), MaterialLibrary.Neon(new Color(0.2f, 0.6f, 1f), "washbrush"));
            }
            UnityEngine.Random.state = old;
            // BuildSky(): the plain-sphere blimp and balloons read as glitches floating in the sky, so they are no longer built
        }

        bool FindStreetSpot(out Vector3 p)
        {
            for (int tries = 0; tries < 25; tries++)
            {
                float x = UnityEngine.Random.Range(-440f, 500f), z = UnityEngine.Random.Range(-440f, 500f);
                RaycastHit hit;
                if (Physics.Raycast(new Vector3(x, 200f, z), Vector3.down, out hit, 260f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore) && hit.point.y < 0.6f && hit.point.y > -0.3f)
                {
                    p = hit.point;
                    return true;
                }
            }
            p = Vector3.zero;
            return false;
        }

        void MakePickup(string kind, Vector3 p, int index)
        {
            Pickup pk = new Pickup { kind = kind, pos = p };
            GameObject go = new GameObject("Pickup_" + kind);
            go.transform.SetParent(root, false);
            go.transform.position = p;
            Transform spin = new GameObject("Spin").transform; spin.SetParent(go.transform, false); spin.localPosition = new Vector3(0, 1f, 0);
            switch (kind)
            {
                case "health": MeshFactory.Box(spin, "H1", spin.position, new Vector3(0.7f, 0.22f, 0.22f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f), "pk_health"), false, false); MeshFactory.Box(spin, "H2", spin.position, new Vector3(0.22f, 0.7f, 0.22f), MaterialLibrary.Neon(new Color(1f, 0.15f, 0.2f), "pk_health"), false, false); break;
                case "armor": MeshFactory.Box(spin, "A", spin.position, new Vector3(0.6f, 0.7f, 0.18f), MaterialLibrary.Neon(new Color(0.2f, 0.5f, 1f), "pk_armor"), false, false); break;
                case "cash": MeshFactory.Box(spin, "C", spin.position, new Vector3(0.6f, 0.3f, 0.35f), MaterialLibrary.Neon(new Color(0.2f, 0.95f, 0.35f), "pk_cash"), false, false); break;
                case "simit": MeshFactory.Cylinder(spin, "S", spin.position, 0.4f, 0.14f, MaterialLibrary.Neon(new Color(1f, 0.75f, 0.1f), "pk_simit")); pk.respawn = -index - 1; break;
                case "vending":
                    spin.localPosition = Vector3.zero;
                    MeshFactory.Box(go.transform, "Body", p + new Vector3(0, 0.95f, 0), new Vector3(0.9f, 1.9f, 0.7f), MaterialLibrary.Cloth(new Color(0.85f, 0.1f, 0.15f)), true);
                    MeshFactory.Box(go.transform, "Glass", p + new Vector3(0, 1.2f, -0.36f), new Vector3(0.6f, 1.0f, 0.02f), MaterialLibrary.Neon(new Color(1f, 0.9f, 0.7f), "vend_glass"));
                    MeshFactory.Box(go.transform, "Logo", p + new Vector3(0, 1.8f, -0.36f), new Vector3(0.7f, 0.18f, 0.02f), MaterialLibrary.Neon(new Color(1f, 1f, 1f), "vend_logo"));
                    ModelLibrary.DressProp(go, "vending", new Vector3(0.95f, 1.95f, 0.75f), 180f, 0.015f, Vector3.zero, 1);
                    break;
            }
            pk.go = go; pk.spin = spin;
            pickups.Add(pk);
        }

        void BuildSky()
        {
            blimp = new GameObject("WeeKBlimp");
            blimp.transform.SetParent(root, false);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(blimp.transform, false);
            body.transform.localScale = new Vector3(12f, 12f, 40f);
            body.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.95f));
            MeshFactory.Box(blimp.transform, "Banner", blimp.transform.position + new Vector3(6.1f, 0, 0), new Vector3(0.2f, 4f, 18f), MaterialLibrary.Neon(new Color(1f, 0.25f, 0.6f), "blimp_banner"), false, false);
            MeshFactory.Box(blimp.transform, "Banner2", blimp.transform.position + new Vector3(-6.1f, 0, 0), new Vector3(0.2f, 4f, 18f), MaterialLibrary.Neon(new Color(1f, 0.25f, 0.6f), "blimp_banner"), false, false);
            MeshFactory.Box(blimp.transform, "Gondola", blimp.transform.position + new Vector3(0, -6.5f, 2f), new Vector3(3f, 2f, 7f), MaterialLibrary.Cloth(new Color(0.2f, 0.2f, 0.25f)), false, false);
            Color[] cols = { new Color(1f, 0.3f, 0.3f), new Color(1f, 0.8f, 0.2f), new Color(0.3f, 0.7f, 1f), new Color(0.5f, 1f, 0.4f) };
            for (int i = 0; i < 4; i++)
            {
                GameObject b = new GameObject("Balloon" + i);
                b.transform.SetParent(root, false);
                b.transform.position = new Vector3(-300 + i * 220, 90 + i * 12, 350 - i * 150);
                GameObject env = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(env.GetComponent<Collider>());
                env.transform.SetParent(b.transform, false);
                env.transform.localScale = new Vector3(9f, 11f, 9f);
                env.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Cloth(cols[i]);
                MeshFactory.Box(b.transform, "Basket", b.transform.position + new Vector3(0, -8f, 0), new Vector3(1.6f, 1.2f, 1.6f), MaterialLibrary.Cloth(new Color(0.5f, 0.35f, 0.2f)), false, false);
                balloons.Add(b.transform);
            }
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            GameManager g = G;
            if (!built || g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            float dt = Time.deltaTime;
            Vector3 pos = g.Player.transform.position;
            Vehicle v = g.Player.CurrentVehicle;

            // odometer
            if (hasLast)
            {
                float d = Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(lastPos.x, 0, lastPos.z));
                if (d < 30f) { if (v != null) DriveKm += d / 1000f; else WalkKm += d / 1000f; }
            }
            lastPos = pos; hasLast = true;
            PlayMinutes += dt / 60f;
            if (v != null)
            {
                if (v.SpeedKmh > TopSpeed) TopSpeed = v.SpeedKmh;
                if (v != lastVehicle) { CarsEntered++; lastVehicle = v; }
                Drift(v, dt);
            }
            else { lastVehicle = null; EndDrift(); }

            if (seen != SlotPrefs.Version && pickups.Count > 0)
            {
                seen = SlotPrefs.Version; Simits = SlotPrefs.GetInt("life.simits", 0);   // 7.7: the golden simits belong to the save
                foreach (Pickup s in pickups) if (s.kind == "simit" && s.go != null) s.go.SetActive(SlotPrefs.GetInt("life.simit." + (-(int)s.respawn - 1), 0) == 0);
            }
            // pickups
            for (int i = 0; i < pickups.Count; i++)
            {
                Pickup p = pickups[i];
                if (p.go == null) continue;
                if (!p.go.activeSelf) { if (p.respawn > 0 && Time.time > p.respawn) p.go.SetActive(true); continue; }
                if (p.spin != null && p.kind != "vending") { p.spin.Rotate(0, 90f * dt, 0); p.spin.localPosition = new Vector3(0, 1f + Mathf.Sin(Time.time * 2f + i) * 0.15f, 0); }
                float range = p.kind == "vending" ? 1.6f : v != null ? 3f : 1.5f;
                if ((p.pos - pos).sqrMagnitude < range * range && (p.kind != "vending" || v == null)) Collect(p, i);
            }

            // car wash
            if (v != null && washPos != Vector3.zero && (washPos - pos).sqrMagnitude < 9f && v.SpeedKmh < 25f && Time.time > washCooldown)
            {
                washCooldown = Time.time + 20f;
                if (g.SpendMoney(50)) { v.Repair(9999f); CarExtras.Of(v).Wash(); Washes++; g.Notify("ARABA YIKAMA  ·  araç tertemiz ve onarıldı  ·  -50$", UITheme.Cyan); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.6f); }
                else g.Notify("Araba yıkama 50$. Paran yetmedi.", UITheme.Muted);
            }

            // speed cameras
            if (v != null)
                for (int i = 0; i < speedCams.Count; i++)
                {
                    if ((speedCams[i] - pos).sqrMagnitude > 14f * 14f) continue;
                    float cd; if (camCooldown.TryGetValue(i, out cd) && Time.time < cd) continue;
                    camCooldown[i] = Time.time + 10f;
                    float kmh = v.SpeedKmh;
                    float rec = PlayerPrefs.GetFloat("life.cam" + i, 0f);
                    string msg = "HIZ KAMERASI  ·  " + Mathf.RoundToInt(kmh) + " km/s";
                    if (kmh > rec + 1f) { PlayerPrefs.SetFloat("life.cam" + i, kmh); int pay = Mathf.RoundToInt(kmh * 2f); g.AddMoney(pay, false); msg += "  ·  YENİ REKOR! +" + UIFactory.Money(pay); }
                    else msg += "  ·  rekor " + Mathf.RoundToInt(rec);
                    g.Notify(msg, UITheme.Amber);
                    if (kmh > 90f && !g.OnlineMode && !StoryMode.InMission) { int fine = Mathf.FloorToInt(Mathf.Min(kmh > 150f ? 300f : 120f, g.Money)); g.SpendMoney(fine); g.Notify("HIZ CEZASI  ·  sınır 90, sen " + Mathf.RoundToInt(kmh) + " km/s  ·  -$" + fine, UITheme.Bad); if (ViceCityBootstrap.I != null && ViceCityBootstrap.I.UI.Phone != null) ViceCityBootstrap.I.UI.Phone.AddMessage("Trafik", "Hız kamerasına " + Mathf.RoundToInt(kmh) + " km/s ile girdin. Fotoğrafın çok güzel çıkmış ama cezası $" + fine + "."); }
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.8f, 0.6f);
                }

            Sky(dt);

            // playtime salary every 20 real minutes
            salaryTimer += Time.unscaledDeltaTime;
            if (salaryTimer > 1200f) { salaryTimer = 0; g.AddMoney(750, true); g.Notify("Şehir maaşı: oyunda kaldığın için +750$", UITheme.Good); }

            // Mimbus hints
            hintTimer -= Time.unscaledDeltaTime;
            if (hintTimer <= 0f) { hintTimer = UnityEngine.Random.Range(420f, 900f); MimbusHint(); }

            achTimer += Time.unscaledDeltaTime;
            if (achTimer > 2f) { achTimer = 0; CheckAchievements(); }
            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer > 30f) { saveTimer = 0; Save(); }
        }

        float washCooldown;

        void Collect(Pickup p, int index)
        {
            GameManager g = G;
            switch (p.kind)
            {
                case "health": if (g.Health >= 100) return; g.HealPlayer(40); g.Notify("+40 can", UITheme.Good); p.respawn = Time.time + 120f; break;
                case "armor": if (g.Armor >= 100) return; g.HealPlayer(50, true); g.Notify("+50 zırh", UITheme.Cyan); p.respawn = Time.time + 150f; break;
                case "cash": int c = UnityEngine.Random.Range(40, 260); g.AddMoney(c, true); g.Notify("Yerde cüzdan buldun: +" + UIFactory.Money(c), UITheme.Good); p.respawn = Time.time + 180f; break;
                case "vending":
                    if (Time.time < p.respawn) return;
                    p.respawn = Time.time + 25f;
                    if (g.Health >= 100) { g.Notify("Otomat: canın zaten dolu.", UITheme.Muted); return; }
                    if (!g.SpendMoney(5)) { g.Notify("Otomat: 5$ gerekli.", UITheme.Muted); return; }
                    g.HealPlayer(20); g.Notify("WeeK Kola  ·  +20 can  ·  -5$", UITheme.Pink);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f, 0.8f);
                    Pickups++;
                    return;
                case "simit":
                    Simits++;
                    int si = -(int)p.respawn - 1; SlotPrefs.SetInt("life.simit." + si, 1); SlotPrefs.SetInt("life.simits", Simits);
                    g.AddMoney(1000, true); g.AddXp(100);
                    g.Notify("ALTIN SİMİT  ·  " + Simits + " / 10  ·  +1.000$", UITheme.Amber);
                    if (Simits >= 10) { g.AddMoney(25000, true); g.Notify("Tüm altın simitleri buldun! +25.000$", UITheme.Amber); }
                    break;
            }
            Pickups++;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f, 1.1f);
            p.go.SetActive(false);
        }

        // ------------------------------------------------------------------ drift

        void Drift(Vehicle v, float dt)
        {
            if (v.rb == null || v.air != null || v.SpeedKmh < 40f) { EndDrift(); return; }
            Vector3 vel = v.rb.linearVelocity; vel.y = 0;
            float angle = Vector3.Angle(v.transform.forward, vel);
            if (angle > 18f && angle < 100f)
            {
                driftTime += dt; DriftEvent.Add(angle * v.SpeedKmh * dt * 0.05f); Skills.Add(1, dt * 0.05f);
                driftScore += angle * v.SpeedKmh * dt * 0.05f;
            }
            else if (driftTime > 0) EndDrift();
        }

        void EndDrift()
        {
            if (driftTime > 1.2f && driftScore > 40f)
            {
                int pts = Mathf.RoundToInt(driftScore);
                int cash = Mathf.Min(1500, pts);
                Drifts++;
                if (pts > BestDrift) BestDrift = pts;
                if (G != null) { G.AddMoney(cash, false); G.Notify("DRIFT!  " + pts + " puan  ·  " + driftTime.ToString("0.0") + " sn  ·  +" + UIFactory.Money(cash), UITheme.Pink); }
            }
            driftTime = 0; driftScore = 0;
        }

        // ------------------------------------------------------------------ sky: blimp, balloons, fireworks, shooting stars, rainbow

        readonly List<GameObject> sparks = new List<GameObject>();

        void Sky(float dt)
        {
            float t = Time.time;
            if (blimp != null)
            {
                float a = t * 0.012f;
                blimp.transform.position = new Vector3(Mathf.Cos(a) * 420f + 30f, 140f, Mathf.Sin(a) * 420f + 30f);
                blimp.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
            }
            for (int i = 0; i < balloons.Count; i++)
            {
                Transform b = balloons[i];
                b.position += new Vector3(1.2f, Mathf.Sin(t * 0.2f + i) * 0.3f, 0.4f) * dt;
                if (b.position.x > 650f) b.position = new Vector3(-600f, 80f + i * 15f, b.position.z);
            }
            DayNightCycle dn = G.DayNight;
            float h = dn != null ? dn.TimeOfDay : 12f;
            bool night = h > 20.5f || h < 5f;
            // fireworks at midnight over the beach
            int day = Mathf.FloorToInt(Time.time / Mathf.Max(60f, dn != null ? dn.DayLengthSeconds : 900f));
            if (h >= 0f && h < 0.4f && lastFireworkDay != day) { lastFireworkDay = day; fireworkShow = 14; G.Notify("Gece yarısı! Sahilde havai fişek gösterisi 🎆", UITheme.Pink); Fireworks++; }
            if (fireworkShow > 0 && t > nextFirework) { nextFirework = t + 0.6f; fireworkShow--; Firework(new Vector3(615f + UnityEngine.Random.Range(-60f, 60f), 70f + UnityEngine.Random.Range(0f, 40f), -200f + UnityEngine.Random.Range(-150f, 150f))); }
            // shooting stars
            starTimer -= dt;
            if (night && starTimer <= 0) { starTimer = UnityEngine.Random.Range(8f, 20f); ShootingStar(); }
            // rainbow after rain
            WeatherSystem w = G.Weather;
            bool rain = w != null && (w.Current == WeatherType.Rain || w.Current == WeatherType.Storm);
            if (rain) wasRaining = true;
            else if (wasRaining && !night && w != null) { wasRaining = false; ShowRainbow(); }
            if (rainbow != null && t > rainbowEnd) { Destroy(rainbow); rainbow = null; }
            for (int i = sparks.Count - 1; i >= 0; i--) if (sparks[i] == null) sparks.RemoveAt(i);
        }

        int fireworkShow; float nextFirework; bool wasRaining; float rainbowEnd;

        void Firework(Vector3 at)
        {
            Color c = Color.HSVToRGB(UnityEngine.Random.value, 0.8f, 1f);
            Material m = MaterialLibrary.Neon(c, null);
            for (int i = 0; i < 18; i++)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root, false);
                s.transform.position = at;
                s.transform.localScale = Vector3.one * 1.2f;
                s.GetComponent<Renderer>().sharedMaterial = m;
                Spark sp = s.AddComponent<Spark>();
                sp.vel = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(14f, 24f);
                sp.life = 1.6f;
                sparks.Add(s);
            }
            if (AudioManager.I != null && G.Player != null && Vector3.Distance(G.Player.transform.position, at) < 400f) AudioManager.I.PlaySfx2D(Sfx.Explosion, 0.15f, 1.6f);
        }

        void ShootingStar()
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(root, false);
            Vector3 c = G.Player != null ? G.Player.transform.position : Vector3.zero;
            s.transform.position = c + new Vector3(UnityEngine.Random.Range(-300f, 300f), 260f, UnityEngine.Random.Range(150f, 400f));
            Vector3 dir = new Vector3(UnityEngine.Random.Range(-1f, 1f), -0.35f, UnityEngine.Random.Range(-0.3f, 0.3f)).normalized;
            s.transform.rotation = Quaternion.LookRotation(dir);
            s.transform.localScale = new Vector3(0.6f, 0.6f, 24f);
            s.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Neon(new Color(0.9f, 0.95f, 1f), "shootingstar");
            Spark sp = s.AddComponent<Spark>(); sp.vel = dir * 220f; sp.life = 1.4f; sp.noGravity = true;
        }

        void ShowRainbow()
        {
            if (rainbow != null) Destroy(rainbow);
            rainbow = new GameObject("Rainbow");
            rainbow.transform.SetParent(root, false);
            Color[] cols = { Color.red, new Color(1f, 0.5f, 0f), Color.yellow, Color.green, new Color(0.2f, 0.5f, 1f), new Color(0.5f, 0.2f, 0.9f) };
            for (int band = 0; band < cols.Length; band++)
            {
                Material m = MaterialLibrary.Neon(cols[band] * 0.7f, "rainbow" + band);
                float r = 360f - band * 9f;
                for (int i = 0; i <= 24; i++)
                {
                    float a = Mathf.PI * i / 24f;
                    GameObject seg = MeshFactory.Box(rainbow.transform, "Seg", new Vector3(Mathf.Cos(a) * r + 30f, Mathf.Sin(a) * r * 0.55f - 20f, 700f), new Vector3(52f, 8f, 1f), m, false, false);
                    seg.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90f + 90f);
                }
            }
            rainbowEnd = Time.time + 120f;
            G.Notify("Yağmur dindi... gökkuşağı! 🌈", UITheme.Cyan);
        }

        // ------------------------------------------------------------------ bonuses & hints

        void DailyBonus()
        {
            string today = DateTime.Now.ToString("yyyyMMdd");
            if (PlayerPrefs.GetString("life.daily", "") == today) return;
            int streak = PlayerPrefs.GetString("life.daily", "") == DateTime.Now.AddDays(-1).ToString("yyyyMMdd") ? PlayerPrefs.GetInt("life.streak", 0) + 1 : 1;
            PlayerPrefs.SetString("life.daily", today);
            PlayerPrefs.SetInt("life.streak", streak);
            int amount = 1000 + Mathf.Min(streak, 7) * 250;
            if (G != null) { G.AddMoney(amount, true); G.Notify("Günlük giriş bonusu: +" + UIFactory.Money(amount) + "  ·  " + streak + " gün üst üste", UITheme.Good); }
        }

        static readonly string[] Hints =
        {
            "Şehirde 10 altın simit saklı. Hepsini bulana büyük ödül var.",
            "Hız kameralarının rekorunu kır, para senin.",
            "Araba yıkamaya yavaş gir: 50$'a araç sıfır gibi olur.",
            "Gece yarısı sahile git. Gökyüzüne bak.",
            "Evindeki bilgisayarda Terminal'e 'cowsay merhaba' yaz.",
            "Arabayla yan yan kay: drift puanı para eder.",
            "Kırmızı otomatlar 5$'a can verir.",
            "Bilgisayarın BIOS'unda çarpanı çok artırırsan... mavi ekran.",
            "Her gün oyuna gir, bonus büyüsün.",
            "Hileler artık telefonun ana menüsünde evlat.",
        };

        void MimbusHint()
        {
            if (G == null || G.Phone == null) return;
            G.Phone.AddMessage("MIMBUS", Hints[UnityEngine.Random.Range(0, Hints.Length)]);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.35f);
            G.Notify("Yeni mesaj: MIMBUS", UITheme.Violet);
        }

        // ------------------------------------------------------------------ achievements

        void Add(string id, string name, string desc, Func<bool> test) { achs.Add(new Ach { id = id, name = name, desc = desc, test = test }); }

        void BuildAchievements()
        {
            Add("km10", "Yolların Efendisi", "10 km araç sür", () => DriveKm >= 10);
            Add("km100", "Uzun Yol Şoförü", "100 km araç sür", () => DriveKm >= 100);
            Add("walk5", "Yürüyüş Sever", "5 km yürü", () => WalkKm >= 5);
            Add("speed200", "Ses Hızı (Neredeyse)", "200 km/s'ye çık", () => TopSpeed >= 200);
            Add("speed300", "Işık Hızı (Değil)", "300 km/s'ye çık", () => TopSpeed >= 300);
            Add("cars10", "Araba Koleksiyoncusu", "10 farklı araca bin", () => CarsEntered >= 10);
            Add("cars50", "Galerici", "50 araca bin", () => CarsEntered >= 50);
            Add("money10k", "Cebi Dolu", "10.000$ biriktir", () => G.Money >= 10000);
            Add("money100k", "Zengin", "100.000$ biriktir", () => G.Money >= 100000);
            Add("money1m", "Milyoner", "1.000.000$ biriktir", () => G.Money >= 1000000);
            Add("lvl5", "Tecrübeli", "5. seviyeye ulaş", () => G.Level >= 5);
            Add("lvl10", "Usta", "10. seviyeye ulaş", () => G.Level >= 10);
            Add("simit1", "Altın Keşif", "İlk altın simiti bul", () => Simits >= 1);
            Add("simit10", "Simitçi", "10 altın simitin hepsini bul", () => Simits >= 10);
            Add("pick25", "Toplayıcı", "25 eşya topla", () => Pickups >= 25);
            Add("wash1", "Temiz Araba", "Araba yıkamayı kullan", () => Washes >= 1);
            Add("drift1", "Kaykay Değil Drift", "İlk drift'ini yap", () => Drifts >= 1);
            Add("drift500", "Drift Kralı", "Tek drift'te 500 puan", () => BestDrift >= 500);
            Add("drift25", "Lastik Yakıcı", "25 drift", () => Drifts >= 25);
            Add("fire1", "Gece Kuşu", "Havai fişekleri izle", () => Fireworks >= 1);
            Add("play30", "Isınma Turu", "30 dakika oyna", () => PlayMinutes >= 30);
            Add("play180", "Los Angeles Sakini", "3 saat oyna", () => PlayMinutes >= 180);
            Add("play600", "Bağımlı", "10 saat oyna", () => PlayMinutes >= 600);
            Add("online", "Ekip", "Arkadaşlarla online oyna", () => G.OnlineMode);
            Add("pc", "Bilgisayar Kurdu", "WeeKOS bilgisayarını aç", () => PlayerPrefs.GetInt("life.pc", 0) == 1);
            Add("wanted5", "Halk Düşmanı", "5 yıldız arananlık", () => G.Wanted >= 5);
            Add("streak7", "Sadık Oyuncu", "7 gün üst üste gir", () => PlayerPrefs.GetInt("life.streak", 0) >= 7);
            Add("all", "Efsane", "Diğer tüm başarımları aç", () => unlocked.Count >= achs.Count - 1);
        }

        void CheckAchievements()
        {
            foreach (Ach a in achs)
            {
                if (unlocked.Contains(a.id)) continue;
                bool ok = false;
                try { ok = a.test(); } catch (Exception) { }
                if (!ok) continue;
                unlocked.Add(a.id);
                PlayerPrefs.SetInt("ach." + a.id, 1);
                G.AddXp(150);
                G.Notify("🏆 BAŞARIM: " + a.name + "  ·  " + a.desc + "  (" + unlocked.Count + "/" + achs.Count + ")", UITheme.Amber);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f, 1.2f);
                break;   // one per check so they do not stack
            }
        }

        public string StatsText()
        {
            return "Araçla: " + DriveKm.ToString("0.0") + " km\nYürüyerek: " + WalkKm.ToString("0.0") + " km\nEn yüksek hız: " + Mathf.RoundToInt(TopSpeed) + " km/s\nBinilen araç: " + CarsEntered +
                "\nToplanan eşya: " + Pickups + "\nAltın simit: " + Simits + "/10\nDrift: " + Drifts + " (rekor " + Mathf.RoundToInt(BestDrift) + ")\nAraba yıkama: " + Washes +
                "\nOynama süresi: " + Mathf.FloorToInt(PlayMinutes / 60) + " sa " + Mathf.FloorToInt(PlayMinutes % 60) + " dk\nBaşarım: " + unlocked.Count + "/" + achs.Count + "\nGünlük seri: " + PlayerPrefs.GetInt("life.streak", 0) + " gün";
        }

        // ------------------------------------------------------------------ persistence

        void Load()
        {
            DriveKm = PlayerPrefs.GetFloat("life.drive", 0); WalkKm = PlayerPrefs.GetFloat("life.walk", 0); TopSpeed = PlayerPrefs.GetFloat("life.top", 0);
            PlayMinutes = PlayerPrefs.GetFloat("life.play", 0); BestDrift = PlayerPrefs.GetFloat("life.bestdrift", 0);
            Pickups = PlayerPrefs.GetInt("life.pickups", 0); Washes = PlayerPrefs.GetInt("life.washes", 0);
            Drifts = PlayerPrefs.GetInt("life.drifts", 0); Fireworks = PlayerPrefs.GetInt("life.fireworks", 0); CarsEntered = PlayerPrefs.GetInt("life.cars", 0);
        }

        void Save()
        {
            PlayerPrefs.SetFloat("life.drive", DriveKm); PlayerPrefs.SetFloat("life.walk", WalkKm); PlayerPrefs.SetFloat("life.top", TopSpeed);
            PlayerPrefs.SetFloat("life.play", PlayMinutes); PlayerPrefs.SetFloat("life.bestdrift", BestDrift);
            PlayerPrefs.SetInt("life.pickups", Pickups); PlayerPrefs.SetInt("life.washes", Washes);
            PlayerPrefs.SetInt("life.drifts", Drifts); PlayerPrefs.SetInt("life.fireworks", Fireworks); PlayerPrefs.SetInt("life.cars", CarsEntered);
            PlayerPrefs.Save();
        }

        void OnApplicationPause(bool p) { if (p) Save(); }
        void OnApplicationQuit() { Save(); }

        void LoadUnlocked() { }

        void OnEnable() { foreach (Ach a in achs) if (PlayerPrefs.GetInt("ach." + a.id, 0) == 1) unlocked.Add(a.id); }
    }

    /// <summary>A short-lived glowing particle (fireworks / shooting stars).</summary>
    public class Spark : MonoBehaviour
    {
        public Vector3 vel; public float life = 1.5f; public bool noGravity;
        float age;
        void Update()
        {
            age += Time.deltaTime;
            if (!noGravity) vel += Vector3.down * 9f * Time.deltaTime;
            transform.position += vel * Time.deltaTime;
            float s = Mathf.Clamp01(1f - age / life);
            if (!noGravity) transform.localScale = Vector3.one * 1.2f * s;
            if (age >= life) Destroy(gameObject);
        }
    }
}
