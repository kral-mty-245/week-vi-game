using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Switches read by the game code (god car, speed multipliers, ...). Set from the phone's cheat app.</summary>
    /// <summary>Director Mode (the owner's test mode): 676767 to Mimbus in an offline Sandbox opens it. Off while cheats are blocked.</summary>
    public static class Director
    {
        public const string Code = "676767";
        static int carTest = -1;
        public static bool Unlocked { get { return PlayerPrefs.GetInt("vcDirector", 0) == 1; } set { PlayerPrefs.SetInt("vcDirector", value ? 1 : 0); PlayerPrefs.Save(); } }

        /// <summary>Our new vehicle models instead of the old ones (every vehicle but the ferry). Always on online.</summary>
        public static bool CarTest
        {
            get
            {
                if (GameManager.I != null && GameManager.I.OnlineMode) return true;   // everybody online sees the same, new cars
                if (carTest < 0) carTest = PlayerPrefs.GetInt("vcCarTest", 1) == 1 || Environment.CommandLine.Contains("-vcCarTest") ? 1 : 0;
                return carTest == 1;
            }
            set { carTest = value ? 1 : 0; PlayerPrefs.SetInt("vcCarTest", carTest); PlayerPrefs.Save(); SwapAll(); }
        }

        /// <summary>The player's own and the parked vehicles change over at once; moving traffic follows with the next cars.</summary>
        static void SwapAll()
        {
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            for (int i = Vehicle.All.Count - 1; i >= 0; i--)
            {
                Vehicle v = Vehicle.All[i];
                if (v == null || v.def == null || !CarModels.Own(v.def.id) || v.air != null && v.driver != null || !v.IsAlive || v.missionTarget) continue;
                bool mine = pl != null && pl.CurrentVehicle == v;
                if (!mine && !v.parked) continue;
                Vector3 p = v.transform.position, vel = v.rb != null && !v.rb.isKinematic ? v.rb.linearVelocity : Vector3.zero; float yaw = v.transform.eulerAngles.y; bool parked = v.parked; Color paint = v.CurrentPaint;
                if (mine) pl.ForceExitVehicle();
                UnityEngine.Object.Destroy(v.gameObject);
                Vehicle n = VehicleFactory.Spawn(v.def.id, p, yaw, parked, false);
                if (n == null) continue;
                if (paint.a > 0.01f) n.Repaint(paint);
                if (mine) { pl.EnterVehicle(n); if (n.rb != null) n.rb.linearVelocity = vel; }
            }
        }
    }

    public static class Cheats
    {
        public static bool GodCar, InfStamina, InfAmmo, NeverWanted;
        static int npcTalk = -1;
        /// <summary>People answer, argue and open the reply choices. Off: whoever is bumped into simply runs away. Kept between sessions.</summary>
        public static bool NpcTalk
        {
            get { if (npcTalk < 0) npcTalk = PlayerPrefs.GetInt("vcNpcTalk", 1); return npcTalk == 1; }
            set { npcTalk = value ? 1 : 0; PlayerPrefs.SetInt("vcNpcTalk", npcTalk); PlayerPrefs.Save(); }
        }
        public static float SpeedMul = 1f, JumpMul = 1f, Gravity = 1f, CarSpeed = 1f;

        public class Cheat
        {
            public string cat, name;
            public Action run;
            public Func<bool> state;   // non-null: a toggle that shows ON / OFF
        }

        /// <summary>(cheat name, who applied it remotely or null): every cheat that runs on this machine.</summary>
        public static event Action<string, string> Used;

        /// <summary>Runs a cheat and reports it (admin panel log).</summary>
        /// <summary>4.14: cheats are single-player only. In an online game only the owner's panel may apply them (by != null).</summary>
        public static bool Blocked { get { return (GameManager.I != null && GameManager.I.OnlineMode) || StoryMode.Locked; } }
        public static string BlockedWhy { get { return StoryMode.Locked ? "Hikâye bitmeden hile yok. Finalden sonra hepsi açılacak." : "Hileler online oyunda kapalı. Sadece tek oyunculu modda çalışır."; } }

        public static void Run(Cheat ch, string by = null)
        {
            if (ch == null) return;
            if (by == null && Blocked) { Say(BlockedWhy); return; }
            try { ch.run(); } catch (Exception e) { Debug.LogWarning("[Cheat] " + ch.name + ": " + e.Message); }
            if (Used != null) { try { Used(ch.name, by); } catch (Exception) { } }
        }

        public static readonly string[] Categories = { "OYUNCU", "PARA & SEVİYE", "SİLAHLAR", "ARAÇ ÇAĞIR", "ARAÇ AYARLARI", "DÜNYA & ZAMAN", "TRAFİK & KALABALIK", "ARANMA", "IŞINLAN: BÖLGELER", "IŞINLAN: DÜKKÂNLAR", "IŞINLAN: ŞEHİR IZGARASI", "IŞINLAN: ÖZEL YERLER" };

        private static List<Cheat> all;
        public static List<Cheat> All { get { if (all == null) Build(); return all; } }

        static void Add(string cat, string name, Action run, Func<bool> state = null)
        {
            all.Add(new Cheat { cat = cat, name = name, run = run, state = state });
        }

        static GameManager G { get { return GameManager.I; } }
        static void Say(string t) { if (G != null) G.Notify(t, UITheme.Cyan); }

        // ------------------------------------------------------------------ helpers

        public static void TeleportTo(Vector3 p, float yaw = 0f)
        {
            if (G == null || G.Player == null) return;
            bool nomi = p.z > 8000f, ort = p.z < -3000f;
            if (nomi != NomiCity.On || ort != OrtakoyMap.GameMode) { Say("Orası başka şehirde. Şu an " + GameManager.CityName + "'desin."); return; }
            // find the ground below the target
            Vector3 top = new Vector3(p.x, 300f, p.z);
            RaycastHit hit;
            if (Physics.Raycast(top, Vector3.down, out hit, 400f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + 1.0f;
            else p.y = Mathf.Max(p.y, 1f);
            if (InteriorManager.I != null && InteriorManager.I.Inside) { Say("Önce içeriden çık."); return; }
            Vehicle v = G.Player.CurrentVehicle;
            if (v != null && v.rb != null)
            {
                v.rb.linearVelocity = Vector3.zero;
                v.rb.angularVelocity = Vector3.zero;
                v.transform.position = p + Vector3.up * 0.5f;
                v.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                G.Player.transform.position = v.transform.position;
                if (G.Player.Cam != null) G.Player.Cam.SnapBehind();
            }
            else G.Player.Teleport(p, yaw);
            G.LastSafePosition = p;
            Say("Işınlandın.");
        }

        static void TeleportShop(ShopKind kind)
        {
            if (G == null || G.City == null) return;
            ShopInstance s = G.City.ShopOfKind(kind);
            if (s == null) { Say("Bu dükkân yok."); return; }
            TeleportTo(s.entrance == Vector3.zero ? s.center : s.entrance);
        }

        public static Vehicle SpawnVehicle(string id, bool enter)
        {
            if (G == null || G.Player == null) return null;
            PlayerController pl = G.Player;
            if (pl.CurrentVehicle != null) pl.ForceExitVehicle();
            VehicleDef vd = GameData.Vehicle(id);
            Vector3 pos = pl.transform.position + pl.transform.forward * Mathf.Max(6f, vd != null ? vd.length * 0.5f + 2.5f : 0f);
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out hit, 60f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + 0.35f;
            else pos.y = pl.transform.position.y + 0.5f;
            Vehicle v = VehicleFactory.Spawn(id, pos, pl.transform.eulerAngles.y, false, false);
            if (v == null) return null;
            if (enter) pl.EnterVehicle(v);
            return v;
        }

        static Vehicle Current { get { return G != null && G.Player != null ? G.Player.CurrentVehicle : null; } }

        static void Paint(Color c)
        {
            Vehicle v = Current != null ? Current : Vehicle.Nearest(G.Player.transform.position, 12f);
            if (v == null) { Say("Yakında araç yok."); return; }
            if (v.body != null) { v.Repaint(c); return; }
            Material m = MaterialLibrary.CarPaint(c);
            string[] parts = { "Body", "Hood", "Trunk", "Roof", "Frame", "Tank", "Hull", "Hull2", "Bow", "Cargo", "UpperDeck" };
            Renderer[] rs = v.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++) if (Array.IndexOf(parts, rs[i].gameObject.name) >= 0) rs[i].sharedMaterial = m;
        }

        static void SetPed(int n)
        {
            if (G.Npcs != null) G.Npcs.maxPedestrians = n;
            Say("Kalabalık yoğunluğu: " + n);
        }

        static void SetTraffic(int n)
        {
            if (G.Traffic != null) G.Traffic.maxTraffic = n;
            Say("Trafik yoğunluğu: " + n);
        }

        static void Weapon(string id) { if (Calm.On) { Say("Şiddetsiz mod açık: silah verilmez"); return; } if (G.Player != null && G.Player.Combat != null) G.Player.Combat.AddWeapon(id, 300, true); }

        // ------------------------------------------------------------------ catalogue

        static void Build()
        {
            all = new List<Cheat>();
            string C;

            // ---- player
            C = Categories[0];
            Add(C, "Ölümsüzlük", () => { G.GodMode = !G.GodMode; Say("Ölümsüzlük " + (G.GodMode ? "açık" : "kapalı")); }, () => G.GodMode);
            Add(C, "NPC diyaloğu", () => { NpcTalk = !NpcTalk; Say(NpcTalk ? "NPC diyaloğu açık" : "NPC diyaloğu kapalı: çarptığın kişi sadece kaçar"); }, () => NpcTalk);
            Add(C, "Şiddetsiz mod", () => { string no = Calm.Set(!Calm.On); Say(no ?? (Calm.On ? "Şiddetsiz mod açık: yumruk, silah ve soygun yok" : "Şiddetsiz mod kapalı")); }, () => Calm.On);
            Add(C, "Canı doldur", () => G.HealPlayer(100));
            Add(C, "Zırhı doldur", () => G.HealPlayer(100, true));
            Add(C, "Can + zırh tam", () => { G.HealPlayer(100); G.HealPlayer(100, true); });
            Add(C, "Canı yarıya düşür", () => { G.Health = 50; G.HealPlayer(0); });
            Add(C, "Zırhı sıfırla", () => { G.Armor = 0; G.HealPlayer(0, true); });
            Add(C, "Sonsuz dayanıklılık", () => { InfStamina = !InfStamina; }, () => InfStamina);
            Add(C, "Dayanıklılığı doldur", () => { if (G.Player != null) G.Player.Stamina = 100f; });
            float[] speeds = { 0.5f, 1f, 1.5f, 2f, 3f, 5f, 8f, 12f };
            foreach (float s in speeds) { float ss = s; Add(C, "Koşu hızı ×" + s, () => { SpeedMul = ss; Say("Hız ×" + ss); }); }
            float[] jumps = { 1f, 1.5f, 2f, 3f, 5f, 8f, 12f };
            foreach (float j in jumps) { float jj = j; Add(C, "Zıplama ×" + j, () => { JumpMul = jj; Say("Zıplama ×" + jj); }); }
            float[] grav = { 1f, 0.7f, 0.5f, 0.3f, 0.15f, 0.05f, 1.5f, 2f };
            foreach (float gg in grav) { float g2 = gg; Add(C, "Yerçekimi ×" + gg, () => { Gravity = g2; Say("Yerçekimi ×" + g2); }); }
            Add(C, "Her şeyi sıfırla (hız / zıplama / yerçekimi)", () => { SpeedMul = JumpMul = Gravity = CarSpeed = 1f; GodCar = false; InfStamina = false; InfAmmo = false; NeverWanted = false; G.GodMode = false; Time.timeScale = 1f; Say("Hileler sıfırlandı"); });
            Color[] cols = { new Color(0.92f, 0.92f, 0.88f), new Color(0.9f, 0.1f, 0.15f), new Color(0.1f, 0.4f, 0.95f), new Color(0.1f, 0.75f, 0.35f), new Color(0.98f, 0.8f, 0.1f), new Color(0.6f, 0.25f, 0.9f), new Color(1f, 0.45f, 0.1f), new Color(0.05f, 0.05f, 0.07f), new Color(1f, 0.4f, 0.75f), new Color(0.1f, 0.85f, 0.9f) };
            string[] colNames = { "Beyaz", "Kırmızı", "Mavi", "Yeşil", "Sarı", "Mor", "Turuncu", "Siyah", "Pembe", "Turkuaz" };
            for (int i = 0; i < cols.Length; i++)
            {
                Color c1 = cols[i];
                Add(C, "Tişört: " + colNames[i], () => { if (G.Player != null) G.Player.SetOutfit(c1, new Color(0.1f, 0.12f, 0.18f)); });
                Add(C, "Takım: " + colNames[i], () => { if (G.Player != null) G.Player.SetOutfit(c1 * 0.85f, c1 * 0.5f); });
            }
            Add(C, "Rastgele yön çevir", () => { if (G.Player != null) G.Player.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0); });
            Add(C, "Oyuncuyu 20 m yukarı fırlat", () => { if (G.Player != null) TeleportTo(G.Player.transform.position + Vector3.up * 20f); });
            Add(C, "Kendini güvenli noktaya getir", () => { TeleportTo(G.LastSafePosition); });

            // ---- money & level
            C = Categories[1];
            float[] cash = { 100, 500, 1000, 5000, 10000, 50000, 100000, 500000, 1000000, 10000000 };
            foreach (float m in cash) { float mm = m; Add(C, "+" + UIFactory.Money(m) + " nakit", () => G.AddMoney(mm)); }
            foreach (float m in new float[] { 1000, 10000, 100000, 1000000 }) { float mm = m; Add(C, "-" + UIFactory.Money(m) + " nakit", () => { G.SpendMoney(Mathf.Min(mm, G.Money)); }); }
            Add(C, "Nakiti sıfırla", () => { G.SpendMoney(G.Money); });
            Add(C, "Nakit = $5.000", () => { G.SpendMoney(G.Money); G.AddMoney(5000f); });
            Add(C, "Nakit = $1.000.000", () => { G.SpendMoney(G.Money); G.AddMoney(1000000f); });
            foreach (int x in new[] { 50, 100, 500, 1000, 5000, 20000, 100000 }) { int xx = x; Add(C, "+" + x + " XP", () => G.AddXp(xx)); }
            foreach (int lv in new[] { 1, 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 30, 50 })
            {
                int l2 = lv;
                Add(C, "Seviye = " + lv, () => { G.Level = l2; G.Xp = 0; G.AddXp(0); Say("Seviye " + l2); });
            }
            Add(C, "Bankaya $10.000 yatır (nakitten)", () => { if (G.Economy != null) G.Economy.Deposit(Mathf.Min(10000f, G.Money)); });
            Add(C, "Bankadan $10.000 çek", () => { if (G.Economy != null) G.Economy.Withdraw(10000f); });

            // ---- weapons
            C = Categories[2];
            foreach (WeaponDef w in GameData.Weapons)
            {
                string id = w.id;
                Add(C, "Ver: " + w.name, () => Weapon(id));
                if (w.cls != WeaponClass.Melee) Add(C, "Mermi +300: " + w.name, () => { if (G.Player != null && G.Player.Combat != null) G.Player.Combat.AddAmmo(id, 300); });
            }
            Add(C, "TÜM SİLAHLAR", () => { foreach (WeaponDef w in GameData.Weapons) if (G.Player != null && G.Player.Combat != null) G.Player.Combat.AddWeapon(w.id, 500, false); Say("Tüm silahlar verildi"); });
            Add(C, "Tüm silahlara +500 mermi", () => { foreach (WeaponDef w in GameData.Weapons) if (w.cls != WeaponClass.Melee && G.Player != null && G.Player.Combat != null) G.Player.Combat.AddAmmo(w.id, 500); });
            Add(C, "Sonsuz mermi", () => { InfAmmo = !InfAmmo; }, () => InfAmmo);
            Add(C, "Silahı elden bırak (yumruk)", () => { if (G.Player != null && G.Player.Combat != null) G.Player.Combat.Equip("fist"); });

            // ---- vehicles: spawn
            C = Categories[3];
            Add(C, "Helikopter çağır ve uç", () => SpawnVehicle("helicopter", true));
            Add(C, "Jet çağır ve uç", () => SpawnVehicle("jet", true));
            foreach (VehicleDef v in GameData.Vehicles)
            {
                string id = v.id;
                Add(C, "Çağır: " + v.name, () => SpawnVehicle(id, false));
                Add(C, "Çağır ve bin: " + v.name, () => SpawnVehicle(id, true));
            }
            Add(C, "Rastgele araç çağır ve bin", () => { VehicleDef d = GameData.Vehicles[UnityEngine.Random.Range(0, GameData.Vehicles.Count)]; SpawnVehicle(d.id, true); });
            Add(C, "10 araçlık konvoy", () => { for (int i = 0; i < 10; i++) { VehicleDef d = GameData.Vehicles[UnityEngine.Random.Range(0, GameData.Vehicles.Count)]; if (d.boat) continue; Vehicle v = SpawnVehicle(d.id, false); if (v != null) v.transform.position += G.Player.transform.right * (i - 5) * 4f + Vector3.up * 0.3f; } });

            // ---- vehicle tuning
            C = Categories[4];
            Add(C, "Aracı onar", () => { if (Current != null) Current.Repair(9999f); else Say("Araçta değilsin."); });
            Add(C, "Ölümsüz araç", () => { GodCar = !GodCar; }, () => GodCar);
            foreach (float s in new float[] { 1f, 1.25f, 1.5f, 2f, 3f, 5f, 10f }) { float ss = s; Add(C, "Araç hızı ×" + s, () => { CarSpeed = ss; Say("Araç hızı ×" + ss); }); }
            Add(C, "Nitro doldur", () => { if (Current != null) Current.Nitro = Current.NitroMax; });
            Add(C, "Aracı ters çevir / düzelt", () => { if (Current != null) { Current.transform.rotation = Quaternion.Euler(0, Current.transform.eulerAngles.y, 0); Current.transform.position += Vector3.up * 1.5f; } });
            Add(C, "Aracı ileri fırlat", () => { if (Current != null && Current.rb != null) Current.rb.AddForce(Current.transform.forward * Current.rb.mass * 25f, ForceMode.Impulse); });
            Add(C, "Aracı durdur", () => { if (Current != null && Current.rb != null) Current.rb.linearVelocity = Vector3.zero; });
            Add(C, "Aracı patlat", () => { if (Current != null) Current.TakeDamage(99999f); });
            Add(C, "En yakın aracı patlat", () => { Vehicle v = Vehicle.Nearest(G.Player.transform.position, 40f); if (v != null && v != Current) v.TakeDamage(99999f); });
            Add(C, "Yakındaki araçları onar", () => { for (int i = 0; i < Vehicle.All.Count; i++) if (Vehicle.All[i] != null && Vector3.Distance(Vehicle.All[i].transform.position, G.Player.transform.position) < 60f) Vehicle.All[i].Repair(9999f); });
            Add(C, "Araçtan in", () => { if (G.Player != null) G.Player.ForceExitVehicle(); });
            for (int i = 0; i < cols.Length; i++) { Color c1 = cols[i]; Add(C, "Araç boya: " + colNames[i], () => Paint(c1)); }
            Add(C, "Araç boya: rastgele", () => Paint(UnityEngine.Random.ColorHSV(0f, 1f, 0.6f, 1f, 0.5f, 1f)));
            Add(C, "Yakındaki tüm araçları sil", () => { for (int i = Vehicle.All.Count - 1; i >= 0; i--) { Vehicle v = Vehicle.All[i]; if (v != null && v != Current && Vector3.Distance(v.transform.position, G.Player.transform.position) < 80f) Destroy(v.gameObject); } });

            // ---- world & time
            C = Categories[5];
            Add(C, "Kış modu (kar) aç / kapat", () => { WeatherSystem.Winter = !WeatherSystem.Winter; Say(WeatherSystem.Winter ? "Kış modu açık: kar yağacak" : "Kış modu kapalı: normal hava"); }, () => WeatherSystem.Winter);
            Add(C, "Kaygan yollar aç / kapat", () => { WeatherSystem.IcyRoads = !WeatherSystem.IcyRoads; Say(WeatherSystem.IcyRoads ? "Yollar kaygan" : "Yollar artık kaygan değil"); }, () => WeatherSystem.IcyRoads);
            for (int h = 0; h < 24; h++) { int hh = h; Add(C, "Saat " + h.ToString("00") + ":00", () => { if (G.DayNight != null) G.DayNight.SetTime(hh); }); }
            Add(C, "Zamanı dondur / başlat", () => { if (G.DayNight != null) G.DayNight.Running = !G.DayNight.Running; }, () => G.DayNight != null && !G.DayNight.Running);
            foreach (float len in new float[] { 60f, 180f, 450f, 900f, 1800f, 3600f }) { float ll = len; Add(C, "Gün uzunluğu " + (len / 60f) + " dk", () => { if (G.DayNight != null) G.DayNight.DayLengthSeconds = ll; }); }
            foreach (WeatherType w in Enum.GetValues(typeof(WeatherType))) { WeatherType ww = w; Add(C, "Hava: " + (w == WeatherType.Hail ? "Dolu" : w == WeatherType.Dust ? "Toz fırtınası" : w == WeatherType.Tornado ? "Hortum" : w == WeatherType.Quake ? "Deprem" : w == WeatherType.Flood ? "Sel" : w == WeatherType.Meteor ? "Göktaşı yağmuru" : w.ToString()), () => { if (ww > WeatherType.Blizzard && !NomiCity.On) { Say("Bu hava yalnız NOMI City'de var"); return; } if (G.Weather != null) G.Weather.SetWeather(ww); }); }
            foreach (float ts in new float[] { 0.1f, 0.25f, 0.5f, 1f, 1.5f, 2f, 3f }) { float tt = ts; Add(C, "Oyun hızı ×" + ts, () => { Time.timeScale = tt; Say("Oyun hızı ×" + tt); }); }
            Add(C, "Sabah 06:00 + açık hava", () => { if (G.DayNight != null) G.DayNight.SetTime(6f); if (G.Weather != null) G.Weather.SetWeather(WeatherType.Clear); });
            Add(C, "Gece 02:00 + fırtına", () => { if (G.DayNight != null) G.DayNight.SetTime(2f); if (G.Weather != null) G.Weather.SetWeather(WeatherType.Storm); });
            Add(C, "Öğle 12:00 + açık", () => { if (G.DayNight != null) G.DayNight.SetTime(12f); if (G.Weather != null) G.Weather.SetWeather(WeatherType.Clear); });
            Add(C, "Gün batımı 19:30", () => { if (G.DayNight != null) G.DayNight.SetTime(19.5f); });
            Add(C, "Oyunu kaydet", () => { G.SaveGame(true); Say("Kaydedildi"); });

            // ---- traffic & crowd
            C = Categories[6];
            foreach (int n in new[] { 0, 20, 50, 90, 130, 180, 250, 350 }) { int nn = n; Add(C, "Kalabalık: " + n + " kişi", () => SetPed(nn)); }
            foreach (int n in new[] { 0, 15, 40, 70, 100, 150, 220 }) { int nn = n; Add(C, "Trafik: " + n + " araç", () => SetTraffic(nn)); }
            Add(C, "Tüm yayaları sil", () => { if (G.Npcs != null) G.Npcs.ClearAll(); });
            Add(C, "Tüm trafiği sil", () => { if (G.Traffic != null) G.Traffic.ClearAll(); });
            foreach (int n in new[] { 1, 3, 5, 10, 20 }) { int nn = n; Add(C, "Çete üyesi çağır ×" + n, () => { if (G.Npcs != null) G.Npcs.SpawnHostiles(G.Player.transform.position + G.Player.transform.forward * 14f, nn); }); }
            foreach (int n in new[] { 1, 3, 5, 10 }) { int nn = n; Add(C, "Polis memuru çağır ×" + n, () => { if (G.Npcs != null) G.Npcs.SpawnHostiles(G.Player.transform.position + G.Player.transform.forward * 14f, nn, true); }); }
            Add(C, "Çete üyelerini temizle", () => { if (G.Npcs != null) G.Npcs.ClearHostiles(); });
            Add(C, "Polis arabası çağır", () => SpawnVehicle("police", false));
            Add(C, "Tank çağır", () => SpawnVehicle("tank", false));
            Add(C, "Ambulans çağır", () => SpawnVehicle("ambulance", false));
            Add(C, "İtfaiye çağır", () => SpawnVehicle("firetruck", false));

            // ---- wanted
            C = Categories[7];
            for (int s = 0; s <= 5; s++) { int ss = s; Add(C, s == 0 ? "Aranmayı sil" : "Arananlık: " + s + " yıldız", () => { if (ss == 0) G.ClearWanted(); else { NeverWanted = false; G.SetWanted(ss); } }); }
            Add(C, "Asla aranma", () => { NeverWanted = !NeverWanted; if (NeverWanted) G.ClearWanted(); }, () => NeverWanted);

            // ---- teleport: zones
            C = Categories[8];
            foreach (ZoneDef z in GameData.Zones) { ZoneDef zz = z; Add(C, z.name, () => TeleportTo(new Vector3(zz.center.x, 0f, zz.center.y))); }

            // ---- teleport: shops (by kind)
            C = Categories[9];
            foreach (ShopKind k in Enum.GetValues(typeof(ShopKind))) { ShopKind kk = k; string nm; Add(C, GameData.ShopNames.TryGetValue(k, out nm) ? nm : k.ToString(), () => TeleportShop(kk)); }

            // ---- teleport: city grid
            C = Categories[10];
            for (int gx = -8; gx <= 8; gx += 2)
                for (int gz = -8; gz <= 8; gz += 2)
                {
                    int ax = gx, az = gz;
                    Add(C, "Blok (" + gx + ", " + gz + ")", () => TeleportTo(new Vector3(30f + ax * 60f, 0f, 30f + az * 60f - 30f)));
                }

            // ---- teleport: special places
            C = Categories[11];
            Add(C, "Başlangıç noktası", () => { TeleportTo(G.CityStart); });
            Add(C, "Kızıl Köpekler karargâhı (kapı)", () => TeleportTo(new Vector3(-790f, 0f, 0f), 90f));
            Add(C, "Kızıl Köpekler karargâhı (içeri)", () => TeleportTo(new Vector3(-850f, 0f, 0f)));
            Add(C, "Çete kasası", () => TeleportTo(CityGenerator.GangSafe));
            Add(C, "Çete yolu (orta)", () => TeleportTo(new Vector3(-680f, 0f, 0f), 270f));
            Add(C, "Uzak ada (merkez)", () => { if (G.City != null) TeleportTo(G.City.FarIslandCenter + new Vector3(0f, 0f, 20f)); });
            Add(C, "Uzak ada (iskele)", () => { if (G.City != null) TeleportTo(G.City.FarIslandCenter + new Vector3(-208f, 0f, 0f)); });
            Add(C, "Uzak ada (fener)", () => { if (G.City != null) TeleportTo(G.City.FarIslandCenter + new Vector3(110f, 0f, 115f)); });
            Add(C, "İstanbul: Ortaköy", () => OrtakoyMap.Activate(true));
            Add(C, "Los Angeles'a dön", () => OrtakoyMap.ToLosAngeles());
            Add(C, "Büyük sahil (orta)", () => TeleportTo(new Vector3(615f, 0f, -200f)));
            Add(C, "Büyük sahil (kuzey)", () => TeleportTo(new Vector3(615f, 0f, 100f)));
            Add(C, "Büyük sahil (güney)", () => TeleportTo(new Vector3(615f, 0f, -520f)));
            Add(C, "Tekne kiralama iskelesi", () => TeleportTo(new Vector3(660f, 0f, -200f)));
            Add(C, "Catalina Island", () => { if (G.City != null) TeleportTo(G.City.IslandCenter); });
            Add(C, "Villa", () => { if (G.City != null) TeleportTo(G.City.VillaPosition + new Vector3(0f, 0f, -12f)); });
            Add(C, "Starfish iskelesi", () => { if (G.City != null) TeleportTo(G.City.PierPosition); });
            Add(C, "Sahil Apartmanı girişi", () => { if (G.City != null && G.City.ApartmentBuilt) TeleportTo(G.City.ApartmentEntrance); });
            Add(C, "Şehir merkezi", () => TeleportTo(new Vector3(30f, 0f, 30f)));
            Add(C, "Şehrin dört köşesi: KB", () => TeleportTo(new Vector3(-450f, 0f, GameData.CityMaxZ + 30f)));
            Add(C, "Şehrin dört köşesi: KD", () => TeleportTo(new Vector3(510f, 0f, GameData.CityMaxZ + 30f)));
            Add(C, "Şehrin dört köşesi: GB", () => TeleportTo(new Vector3(-450f, 0f, -450f)));
            Add(C, "Şehrin dört köşesi: GD", () => TeleportTo(new Vector3(510f, 0f, -450f)));
            Add(C, "Görev başlangıcına git", () => { if (G.Missions != null && G.Missions.HasStartMarker) TeleportTo(G.Missions.StartMarker + new Vector3(0f, 0f, -4f)); else Say("Açık görev yok."); });
            Add(C, "Görev hedefine git", () => { if (G.Missions != null && G.Missions.HasObjectiveMarker) TeleportTo(G.Missions.ObjectiveMarker + new Vector3(0f, 0f, -4f)); else Say("Hedef yok."); });
            Add(C, "En yakın aracın yanına", () => { Vehicle v = Vehicle.Nearest(G.Player.transform.position, 500f); if (v != null) TeleportTo(v.transform.position + Vector3.right * 4f); });
            Add(C, "10 m ileri", () => TeleportTo(G.Player.transform.position + G.Player.transform.forward * 10f));
            Add(C, "50 m ileri", () => TeleportTo(G.Player.transform.position + G.Player.transform.forward * 50f));
            Add(C, "200 m ileri", () => TeleportTo(G.Player.transform.position + G.Player.transform.forward * 200f));
            Add(C, "Bina çatısına (150 m yukarı, ileri)", () => TeleportTo(G.Player.transform.position + G.Player.transform.forward * 12f));
            Debug.Log("[Cheats] " + all.Count + " hile hazır");
        }

        static void Destroy(UnityEngine.Object o) { UnityEngine.Object.Destroy(o); }
    }
}
