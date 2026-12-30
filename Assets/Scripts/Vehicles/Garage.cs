using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    [Serializable]
    public class OwnedCar
    {
        public string id = "";
        public string paint = "", neon = "";
        public float tune = 1f, health = 1f, paid;
        public bool wrecked, outside, drift;
        public int rim, film, wing, pipe, spare = 1, horn; public string plate = ""; public float dirt, snow, scratch, fuel = 1f;   // 7.7: workshop
        public int map, box; public float x, y, z, yaw;   // box: its place in the container garage (0 = not in it)
        [NonSerialized] public Vehicle live; [NonSerialized] public bool loan;   // loan: from the own save, shown in an online game
        public VehicleDef Def { get { return GameData.Vehicle(id); } }
    }

    /// <summary>
    /// 7.7: the player's own cars. A car bought at the dealer (or a stolen one that was registered) stays in the save with its
    /// paint, underglow, engine and damage. The phone brings it, repairs a wreck and sells it.
    /// </summary>
    public static class Garage
    {
        public const int Max = 12;
        public static readonly List<OwnedCar> Cars = new List<OwnedCar>();

        static GameManager G { get { return GameManager.I; } }
        public static int MapNow { get { return NomiCity.On ? 3 : OrtakoyMap.GameMode ? 2 : 0; } }

        public static OwnedCar Of(Vehicle v) { if (v == null) return null; foreach (OwnedCar c in Cars) if (c.live == v) return c; return null; }
        public static bool Full { get { return Cars.Count >= Max; } }

        static string Hex(Color c) { return c.a <= 0f ? "" : ColorUtility.ToHtmlStringRGB(c); }
        static Color FromHex(string s) { Color c; return !string.IsNullOrEmpty(s) && ColorUtility.TryParseHtmlString("#" + s, out c) ? c : Color.clear; }

        public static OwnedCar Add(Vehicle v, float paid)
        {
            if (v == null || v.def == null || Full) return null;
            OwnedCar c = new OwnedCar { id = v.def.id, paid = paid, live = v }; Cars.Add(c); Note(c); return c;
        }

        /// <summary>Can this (stolen) car be put into the garage? Null = yes, otherwise the reason.</summary>
        public static string WhyNot(Vehicle v)
        {
            if (v == null || v.def == null) return "Bir arabanın içinde olmalısın.";
            if (Of(v) != null) return "Bu araba zaten senin.";
            if (v.def.boat || v.air != null || v.def.cls == VehicleClass.Emergency || v.missionTarget || v.def.price <= 0 || NomiCity.BusId(v.def.id)) return "Bu araç garaja alınamaz.";
            if (StoryMode.InMission) return "Görev sürerken olmaz.";
            if (G.Wanted > 0) return "Aranırken kimse bu arabaya plaka çıkarmaz.";
            return Full ? "Garaj dolu (" + Max + " araba). Önce birini sat." : null;
        }
        public static float RegisterFee(Vehicle v) { return Mathf.Round(Mathf.Max(1500f, v.def.price * 0.12f) / 50f) * 50f; }
        public static float SellPrice(OwnedCar c) { return Mathf.Round(c.paid * (c.wrecked ? 0.1f : 0.5f) / 10f) * 10f; }
        public static float FixPrice(OwnedCar c) { VehicleDef d = c.Def; return Mathf.Round(Mathf.Max(300f, d != null ? d.price * 0.08f : 0f) / 50f) * 50f; }
        public static float CallPrice { get { return SlotPrefs.GetInt("phone.pro") == 1 ? 0f : 100f; } }

        public static void Register(Vehicle v)
        {
            string no = WhyNot(v); if (no != null) { G.Notify(no, UITheme.Bad); return; }
            float fee = RegisterFee(v); if (!G.SpendMoney(fee)) { G.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            Add(v, fee); G.Notify(v.def.name + " artık senin. Garajda ve telefondan çağrılır.", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
        }

        /// <summary>Takes over how the car looks and where it stands.</summary>
        static void Note(OwnedCar c)
        {
            Vehicle v = c.live;
            if (v == null) { if (c.outside && !ReferenceEquals(v, null)) c.outside = false; c.live = null; return; }
            c.wrecked = !v.IsAlive; c.outside = !c.wrecked; c.paint = Hex(v.CurrentPaint); c.neon = Hex(v.NeonColor); c.tune = v.tune; CarExtras x = v.extras; if (x != null) { c.rim = x.rim; c.film = x.film; c.wing = x.wing; c.pipe = x.pipe; c.horn = x.horn; c.spare = x.spare; c.drift = x.drift; c.plate = x.plate; c.dirt = x.dirt; c.snow = x.snow; c.scratch = x.scratch; c.fuel = x.fuel; } c.health = Mathf.Clamp01(v.health / Mathf.Max(1f, v.maxHealth));
            Vector3 p = v.transform.position; c.map = MapNow; c.x = p.x; c.y = p.y; c.z = p.z; c.yaw = v.transform.eulerAngles.y;
        }

        /// <summary>Called by the car itself when it blows up: the insurance keeps the papers.</summary>
        public static void OnWrecked(Vehicle v)
        {
            OwnedCar c = Of(v); if (c == null) return; Note(c); c.wrecked = true; c.outside = false; c.live = null;
            G.Notify(v.def.name + " hurda oldu. Telefondaki GARAJIM'dan yenisini iste.", UITheme.Amber);
        }

        /// <summary>7.9: into the container garage.</summary>
        public static void Stash(OwnedCar c, int slot)
        {
            Vehicle v = c.live; Note(c); c.outside = false; c.box = slot; c.live = null; if (Vehicle.LastPlayerCar == v) Vehicle.LastPlayerCar = null; if (v != null) UnityEngine.Object.Destroy(v.gameObject);
        }

        public static Vehicle Make(OwnedCar c, Vector3 at, float yaw)
        {
            Vehicle v = VehicleFactory.Spawn(c.id, at, yaw, true, false); if (v == null) return null;
            v.claimed = true; v.tune = c.tune; Color p = FromHex(c.paint), n = FromHex(c.neon); if (p.a > 0f) v.Repaint(p); if (n.a > 0f) v.SetNeon(n);
            CarExtras x = CarExtras.Of(v); x.rim = c.rim; x.film = c.film; x.wing = c.wing; x.pipe = c.pipe; x.horn = c.horn; x.spare = c.spare; x.drift = c.drift; x.plate = c.plate ?? ""; x.dirt = c.dirt; x.snow = c.snow; x.scratch = c.scratch; x.fuel = c.fuel; x.Dress(); v.health = Mathf.Max(0.2f, c.health) * v.maxHealth; c.live = v; c.outside = true; return v;
        }

        /// <summary>The valet brings the car to the nearest street.</summary>
        public static bool Call(OwnedCar c)
        {
            if (c == null || G == null || G.Player == null) return false;
            if (c.wrecked) { G.Notify("Önce yenisini iste.", UITheme.Bad); return false; }
            if (StoryMode.InMission || WeatherSystem.PlayerIndoors || G.InVehicle) { G.Notify(G.InVehicle ? "Önce bu araçtan in." : StoryMode.InMission ? "Görev sürerken vale gelmez." : "Önce sokağa çık.", UITheme.Bad); return false; }
            if (G.Wanted > 0) { G.Notify("Aranırken vale gelmez.", UITheme.Bad); return false; }
            Vector3 at; float yaw; Vector3 me = G.Player.transform.position;
            if (!StreetSpot.Find(me, 9f, 60f, true, out at, out yaw)) { G.Notify("Buraya araba yolu yok. Bir caddeye yaklaş.", UITheme.Bad); return false; }
            float fee = CallPrice; if (fee > 0f && !G.SpendMoney(fee)) { G.Notify("Paran yetmiyor.", UITheme.Bad); return false; }
            if (c.live != null) { Note(c); UnityEngine.Object.Destroy(c.live.gameObject); }
            c.box = 0; Vehicle v = Make(c, at + Vector3.up * 0.35f, yaw); if (v == null) return false;
            Vehicle.LastPlayerCar = v; Waypoint.Set(at);
            G.Notify("Vale arabanı getirdi: " + v.def.name + ", " + Mathf.RoundToInt((at - me).magnitude) + " m ötede.", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, at, 0.7f);
            return true;
        }

        public static void Fix(OwnedCar c)
        {
            float f = FixPrice(c); if (!G.SpendMoney(f)) { G.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            c.wrecked = false; c.health = 1f; if (c.live != null) c.live.Repair(9999f); G.Notify("Arabanın yenisi garajda hazır.", UITheme.Good);
        }

        public static void Sell(OwnedCar c)
        {
            if (c.live != null && G.Player != null && G.Player.CurrentVehicle == c.live) { G.Notify("Önce arabadan in.", UITheme.Bad); return; }
            if (c.loan) { G.Notify("Bu araba tek kişilik oyununun garajında. Oradan satabilirsin.", UITheme.Muted); return; } float f = SellPrice(c); if (c.live != null) UnityEngine.Object.Destroy(c.live.gameObject);
            Cars.Remove(c); G.AddMoney(f, true); G.Notify("Araba satıldı: +" + UIFactory.Money(f), UITheme.Good);
        }

        public static void Write(GameSave s)
        {
            s.cars = new List<OwnedCar>(); foreach (OwnedCar c in Cars) { Note(c); s.cars.Add(c); }
        }

        /// <summary>A game begins: the list of the save (null = a new game).</summary>
        public static void Read(GameSave s)
        {
            foreach (OwnedCar c in Cars) if (c.live != null) UnityEngine.Object.Destroy(c.live.gameObject);
            Cars.Clear(); if (s != null && s.cars != null) foreach (OwnedCar c in s.cars) if (c != null && c.Def != null && Cars.Count < Max) Cars.Add(c);
        }

        // ---- 7.11: online the player has the cars of his own game with him, and what he buys there stays for the next online game
        [Serializable] class Box { public List<OwnedCar> cars = new List<OwnedCar>(); }
        static bool online; static float keepAt; static string BoxPath { get { return System.IO.Path.Combine(Application.persistentDataPath, (SaveSystem.Qa ? "qa_" : "") + "weekvii_online_garaj.json"); } }
        public static void TickOnline()
        {
            if (!online)
            {
                online = true; keepAt = Time.unscaledTime + 30f; Read(null); try { if (System.IO.File.Exists(BoxPath)) { Box b = JsonUtility.FromJson<Box>(System.IO.File.ReadAllText(BoxPath)); if (b != null) foreach (OwnedCar c in b.cars) if (c.Def != null && Cars.Count < Max) { c.outside = false; c.box = 0; Cars.Add(c); } } } catch (Exception e) { Debug.LogWarning("[Garaj] " + e.Message); }
                GameSave s = SaveSystem.Peek(SaveSystem.SandboxSlot), t = SaveSystem.Peek(SaveSystem.StorySlot); foreach (GameSave g in new[] { s, t }) if (g != null && g.cars != null) foreach (OwnedCar c in g.cars) if (c != null && c.Def != null && Cars.Count < Max) { c.outside = false; c.box = 0; c.loan = true; Cars.Add(c); }
                Debug.Log("[Garaj] online " + Cars.Count + " araba"); return;
            }
            if (Time.unscaledTime > keepAt) { keepAt = Time.unscaledTime + 30f; KeepOnline(); }
        }
        static void KeepOnline() { try { Box b = new Box(); foreach (OwnedCar c in Cars) if (!c.loan) { Note(c); b.cars.Add(c); } System.IO.File.WriteAllText(BoxPath, JsonUtility.ToJson(b)); } catch (Exception e) { Debug.LogWarning("[Garaj] " + e.Message); } }
        public static void LeaveOnline() { if (!online) return; KeepOnline(); online = false; Cars.Clear(); }

        /// <summary>The game was saved at the wheel: the player stands beside the door, not under the car.</summary>
        static void StepAside(Vehicle v)
        {
            Transform t = v.transform; Vector3 l = t.InverseTransformPoint(G.Player.transform.position); float w = v.def.width * 0.5f + 0.5f, n = v.def.length * 0.5f + 0.5f;
            if (Mathf.Abs(l.x) > w || Mathf.Abs(l.z) > n || Mathf.Abs(l.y) > 3f) return;
            foreach (Vector3 q in new[] { new Vector3(-w - 0.5f, 0f, 0f), new Vector3(w + 0.5f, 0f, 0f), new Vector3(0f, 0f, -n - 0.6f), new Vector3(0f, 0f, n + 0.6f) })
            {
                Vector3 p = t.TransformPoint(q); RaycastHit h;
                if (!Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out h, 5f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) continue;
                p.y = h.point.y + 0.05f; if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.5f, 0.3f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) continue;
                G.Player.Teleport(p, t.eulerAngles.y); return;
            }
        }

        /// <summary>Cars that were left on the street stand there again, once the player is in the same city.</summary>
        public static void PutOut()
        {
            if (G == null || G.OnlineMode) return;
            foreach (OwnedCar c in Cars)
            {
                if (!c.outside || c.wrecked || c.live != null) continue;
                Vector3 p = new Vector3(c.x, c.y + 0.3f, c.z); c.outside = false;
                if (c.map != MapNow || G.Player == null || (p - G.Player.transform.position).sqrMagnitude > 500f * 500f) continue;   // too far: it waits in the garage
                if (Make(c, p, c.yaw) != null && (Vehicle.LastPlayerCar == null)) Vehicle.LastPlayerCar = c.live;
                if (c.live != null) StepAside(c.live);
            }
        }
    }

    /// <summary>7.7: a place at the side of a street, in any of the three cities (jobs, valet, deliveries).</summary>
    public static class StreetSpot
    {
        static readonly System.Random dice = new System.Random();

        public static bool Find(Vector3 from, float min, float max, bool forCar, out Vector3 at, out float yaw)
        {
            at = from; yaw = 0f; float best = float.MaxValue; bool ok = false;
            for (int i = 0; i < (forCar ? 24 : 12); i++)
            {
                Vector3 p; float y; if (!One(from, min, max, forCar, out p, out y)) continue;
                if (forCar && Physics.CheckBox(p + Vector3.up * 1.3f, new Vector3(1.1f, 0.6f, 2.4f), Quaternion.Euler(0f, y, 0f), ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                if (!forCar) { at = p; yaw = y; return true; }   // any will do
                float d = Flat(p - from); if (d < best) { best = d; at = p; yaw = y; ok = true; }   // the valet: the nearest one
            }
            return ok;
        }
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>The middle of the nearest driving lane and the direction of the street.</summary>
        public static bool Lane(Vector3 p, out Vector3 at, out float yaw)
        {
            at = p; yaw = 0f; if (NomiCity.On) return NomiCity.LaneNear(p, out at, out yaw); if (OrtakoyMap.PlayerInside) return OrtakoyMap.I != null && OrtakoyMap.I.StreetSide(p, true, out at, out yaw);
            if (CityGenerator.UsingNew) { Vector3 d, f = GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle != null ? GameManager.I.Player.CurrentVehicle.transform.forward : Vector3.forward; if (!CityGenerator.LaneNear(p, f, out at, out d)) return false; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; return true; }
            float gx = Mathf.Round(p.x / 60f) * 60f, gz = Mathf.Round(p.z / 60f) * 60f; bool ns = Mathf.Abs(p.x - gx) < Mathf.Abs(p.z - gz); if (ns) at.x = gx + (p.x > gx ? 3.2f : -3.2f); else at.z = gz + (p.z > gz ? 3.2f : -3.2f); yaw = ns ? 0f : 90f; return true;
        }
        static bool One(Vector3 from, float min, float max, bool forCar, out Vector3 at, out float yaw)
        {
            at = from; yaw = 0f;
            if (NomiCity.On)
            {
                if (!NomiCity.RoadRun(from, min, max, out at, out yaw)) return false;
                if (!forCar) at += Quaternion.Euler(0f, yaw, 0f) * Vector3.right * 2.4f; return Down(ref at);
            }
            float a = (float)dice.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(min, max, (float)dice.NextDouble()); Vector3 q = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            if (OrtakoyMap.PlayerInside) { if (!OrtakoyMap.I.StreetSide(q, forCar, out at, out yaw)) return false; float d = Flat(at - from); return d >= min * 0.6f && d <= max * 1.4f && Down(ref at); }
            if (CityGenerator.UsingNew) { if (!CityGenerator.KerbNear(q, out at, out yaw)) return false; }
            else
            {
                at = q; if (dice.Next(2) == 0) { at.x = Mathf.Round(q.x / 60f) * 60f + 7f; yaw = 0f; } else { at.z = Mathf.Round(q.z / 60f) * 60f + 7f; yaw = 90f; }
            }
            { float d = Flat(at - from); if (d < min * 0.6f || d > max * 1.4f || !Down(ref at)) return false; }
            return at.y > -0.2f && at.y < 1.4f;
        }
        static bool Down(ref Vector3 p) { RaycastHit h; if (!Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out h, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return false; p.y = h.point.y; return true; }
    }
}
