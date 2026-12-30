using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>A mesh of boxes and discs that the car shader understands (vertex colour, paint share, metal, smoothness).</summary>
    public class CarMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<Vector4> u = new List<Vector4>(); readonly List<int> t = new List<int>();
        public Color Col = Color.white; public float Paint, Metal, Smooth = 0.5f;
        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e)
        {
            // measured in millimetres: Unity gives no direction for tiny faces, and a face without one shines like the sun (NaN in the bloom)
            const float S = 1000f; Vector3 m = Vector3.Cross((b - a) * S, (d - a) * S); if (m.sqrMagnitude < 1e-6f) m = Vector3.Cross((d - a) * S, (e - a) * S); if (m.sqrMagnitude < 1e-6f) return; m.Normalize(); int k = v.Count; foreach (Vector3 p in new[] { a, b, d, e }) { v.Add(p); n.Add(m); Color q = Col; q.a = Paint; c.Add(q); u.Add(new Vector4(Metal, Smooth, 0f, 1f)); }
            t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
        }
        public CarMesh Look(Color col, float paint, float metal, float smooth) { Col = col; Paint = paint; Metal = metal; Smooth = smooth; return this; }
        public CarMesh Box(Vector3 at, Vector3 size, Quaternion q)
        {
            Vector3 x = q * Vector3.right * size.x * 0.5f, y = q * Vector3.up * size.y * 0.5f, z = q * Vector3.forward * size.z * 0.5f;
            Quad(at + x - y - z, at + x + y - z, at + x + y + z, at + x - y + z); Quad(at - x - y + z, at - x + y + z, at - x + y - z, at - x - y - z);
            Quad(at - x + y - z, at - x + y + z, at + x + y + z, at + x + y - z); Quad(at - x - y + z, at - x - y - z, at + x - y - z, at + x - y + z);
            Quad(at - x - y + z, at + x - y + z, at + x + y + z, at - x + y + z); Quad(at + x - y - z, at - x - y - z, at - x + y - z, at + x + y - z); return this;
        }
        public CarMesh Box(Vector3 at, Vector3 size) { return Box(at, size, Quaternion.identity); }
        /// <summary>A ring in the plane across x that looks towards -x.</summary>
        public CarMesh Ring(float x, float r0, float r1, float dx, int seg = 28)
        {
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, b = (i + 1) * Mathf.PI * 2f / seg; Vector3 p = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)), q = new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)), o = Vector3.right * x, o2 = Vector3.right * (x + dx);
                Quad(o + p * r1, o + q * r1, o2 + q * r0, o2 + p * r0);
            }
            return this;
        }
        public CarMesh Tube(Vector3 a, Vector3 b, float r, int seg = 8)
        {
            Vector3 d = (b - a).normalized, x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(d, x);
            for (int i = 0; i < seg; i++) { float p = i * Mathf.PI * 2f / seg, q = (i + 1) * Mathf.PI * 2f / seg; Vector3 k = (x * Mathf.Cos(p) + y * Mathf.Sin(p)) * r, l = (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * r; Quad(a + k, b + k, b + l, a + l); Quad(b + k, b + d * 0.0001f, b + d * 0.0001f, b + l); }
            return this;
        }
        /// <summary>Rings around y: pairs of (radius share, height). square: a rounded box instead of a circle.</summary>
        public CarMesh Lathe(Vector3 at, float rx, float rz, bool square, params float[] rh)
        {
            const int N = 24; System.Func<int, int, Vector3> P = (i, k) => { float a = i * Mathf.PI * 2f / N, s = Mathf.Sin(a), c = Mathf.Cos(a); if (square) { float g = Mathf.Pow(Mathf.Pow(Mathf.Abs(s), 5f) + Mathf.Pow(Mathf.Abs(c), 5f), -0.2f); s *= g; c *= g; } return at + new Vector3(s * rx * rh[k * 2], rh[k * 2 + 1], c * rz * rh[k * 2]); };
            for (int k = 0; k + 1 < rh.Length / 2; k++) for (int i = 0; i < N; i++) { Vector3 a = P(i, k), b = P(i + 1, k), d = P(i + 1, k + 1), e = P(i, k + 1); if ((a - b).sqrMagnitude < 1e-9f) Quad(e, a, d, d); else Quad(a, b, d, e); }
            return this;
        }
        /// <summary>A flat round plate that looks along +z.</summary>
        public CarMesh Disc(Vector3 at, float r, float thick, int seg = 20)
        {
            Vector3 f = at + Vector3.forward * thick * 0.5f, k = at - Vector3.forward * thick * 0.5f;
            for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2f / seg, b = (i + 1) * Mathf.PI * 2f / seg; Vector3 p = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * r, q = new Vector3(Mathf.Sin(b), Mathf.Cos(b), 0f) * r; Quad(f, f + q, f + p, f + p); Quad(k, k + p, k + q, k + q); Quad(f + p, f + q, k + q, k + p); }
            return this;
        }
        public Mesh Make(string name) { Mesh m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }
    }

    /// <summary>
    /// 7.7: what belongs to one car the player drives: rims, window film, spoiler, number plate, exhaust and drift set-up from
    /// the workshop; dirt, snow and scratches; petrol; the spare wheel. All of it is kept with the car in the garage.
    /// </summary>
    public class CarExtras : MonoBehaviour
    {
        public int rim, film, wing, pipe, spare = 1, horn; public bool drift; public string plate = "";
        public float dirt, snow, scratch, fuel = -1f; public bool OffRoad { get { return off; } }
        public Vehicle v; readonly List<GameObject> rims = new List<GameObject>(); GameObject wingGo; readonly List<GameObject> plates = new List<GameObject>(); float shown = -1f, tick; Vector3 last; bool off;

        public static readonly string[] RimNames = { "Orijinal", "5 Kollu Gümüş", "10 Kollu Siyah", "Altın Örgü", "Kapalı Disk" };
        public static readonly string[] FilmNames = { "Filmsiz", "Açık", "Koyu", "Limuzin Siyahı" };
        public static readonly string[] WingNames = { "Yok", "Dudak", "GT Kanat", "Çift Katlı Yarış" };
        public static readonly string[] PipeNames = { "Orijinal", "Spor", "Yarış (patlamalı)", "Sessiz" };

        public static CarExtras Of(Vehicle v)
        {
            if (v == null || v.def == null) return null; if (v.extras != null) return v.extras;
            CarExtras e = v.gameObject.AddComponent<CarExtras>(); e.v = v; v.extras = e; e.last = v.transform.position; e.fuel = 0.35f + 0.6f * Mathf.Repeat(Mathf.Abs(v.transform.position.x * 0.37f + v.transform.position.z * 0.73f), 1f); return e;
        }
        /// <summary>Cars with a real body: rims, film, wing and plate fit only there.</summary>
        public static bool Tunable(Vehicle v) { return v != null && v.body != null && v.def.cls != VehicleClass.Bike && !v.def.boat && v.air == null && v.def.id != "tank"; }

        public void Dress() { Rims(); if (Tunable(v)) v.body.Film(film); Wing(); Plates(); Wear(true); }

        // ---- rims
        static readonly Dictionary<int, Mesh> rimMesh = new Dictionary<int, Mesh>();
        static Mesh RimOf(int k)
        {
            Mesh m; if (rimMesh.TryGetValue(k, out m) && m != null) return m;   // radius 1, looks towards -x
            CarMesh b = new CarMesh(); Color dark = new Color(0.03f, 0.03f, 0.035f), silver = new Color(0.86f, 0.88f, 0.9f), gold = new Color(0.95f, 0.72f, 0.28f), black = new Color(0.07f, 0.07f, 0.08f), main = k == 1 || k == 4 ? silver : k == 2 ? black : gold;
            b.Look(dark, 0f, 0.1f, 0.25f).Ring(0.03f, 0f, 0.95f, 0f); b.Look(main, 0f, 0.95f, 0.86f).Ring(-0.05f, 0.86f, 1f, 0.05f).Ring(-0.05f, 0f, 0.16f, -0.04f);
            int n = k == 1 ? 5 : k == 2 ? 10 : k == 3 ? 16 : 0; float w = k == 1 ? 0.2f : k == 2 ? 0.08f : 0.045f;
            for (int i = 0; i < n; i++) { float a = i * 360f / n; Quaternion q = Quaternion.Euler(a, 0f, 0f); if (k == 3) q *= Quaternion.Euler(i % 2 == 0 ? 24f : -24f, 0f, 0f); b.Box(Quaternion.Euler(a, 0f, 0f) * new Vector3(-0.03f, 0.5f, 0f), new Vector3(0.06f, k == 3 ? 0.86f : 0.76f, w), q); }
            if (k == 4) { b.Ring(-0.02f, 0.14f, 0.88f, -0.05f); b.Look(dark, 0f, 0.2f, 0.4f); for (int i = 0; i < 12; i++) b.Box(Quaternion.Euler(i * 30f, 0f, 0f) * new Vector3(-0.045f, 0.62f, 0f), new Vector3(0.03f, 0.2f, 0.05f), Quaternion.Euler(i * 30f, 0f, 0f)); }
            return rimMesh[k] = b.Make("Jant" + k);
        }
        void Rims()
        {
            foreach (GameObject g in rims) if (g != null) Destroy(g); rims.Clear(); if (rim == 0 || !Tunable(v)) return;
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name != "WheelNear" || f.sharedMesh == null) continue; Bounds b = f.sharedMesh.bounds; GameObject g = new GameObject("Jant"); g.layer = gameObject.layer; g.transform.SetParent(f.transform, false);
                float r = b.extents.y * 0.7f; g.transform.localPosition = new Vector3(b.min.x + 0.012f, b.center.y, b.center.z); g.transform.localScale = new Vector3(0.32f, r, r);
                g.AddComponent<MeshFilter>().sharedMesh = RimOf(rim); MeshRenderer m = g.AddComponent<MeshRenderer>(); m.sharedMaterial = CarModels.Paint(Color.white); m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; v.body.ShowNear(m); rims.Add(g);
            }
        }

        // ---- wing at the back
        void Wing()
        {
            if (wingGo != null) Destroy(wingGo); wingGo = null; if (wing == 0 || !Tunable(v)) return;
            Transform car = v.body.Car; float len = v.def.length * 0.5f, w = v.def.width * 0.82f, d; Vector3 nrm, from = car.TransformPoint(new Vector3(0f, 3.2f, -len + 0.28f));
            float top = v.body.Trace(new Ray(from, -car.up), 4f, out d, out nrm) ? 3.2f - d : v.def.height * 0.62f; CarMesh b = new CarMesh(); Vector3 o = new Vector3(0f, top, -len + 0.26f); Color dark = new Color(0.03f, 0.03f, 0.035f);
            if (wing == 1) b.Look(Color.white, 1f, 0.2f, 0.8f).Box(o + new Vector3(0f, 0.045f, 0f), new Vector3(w * 0.92f, 0.035f, 0.16f), Quaternion.Euler(-16f, 0f, 0f));
            else
            {
                float h = wing == 2 ? 0.27f : 0.33f; b.Look(dark, 0f, 0.3f, 0.6f);
                foreach (float s in new[] { -1f, 1f }) { b.Box(o + new Vector3(s * w * 0.27f, h * 0.5f, 0.03f), new Vector3(0.025f, h, 0.1f), Quaternion.Euler(-12f, 0f, 0f)); b.Box(o + new Vector3(s * w * 0.51f, h + 0.02f, -0.03f), new Vector3(0.02f, wing == 3 ? 0.3f : 0.17f, 0.32f)); }
                b.Look(wing == 2 ? dark : Color.white, wing == 2 ? 0f : 1f, 0.2f, 0.8f).Box(o + new Vector3(0f, h, -0.02f), new Vector3(w, 0.03f, 0.26f), Quaternion.Euler(-9f, 0f, 0f));
                if (wing == 3) b.Box(o + new Vector3(0f, h + 0.13f, -0.09f), new Vector3(w, 0.025f, 0.16f), Quaternion.Euler(-20f, 0f, 0f));
            }
            wingGo = new GameObject("Kanat"); wingGo.layer = gameObject.layer; wingGo.transform.SetParent(car, false); wingGo.AddComponent<MeshFilter>().sharedMesh = b.Make("Kanat"); MeshRenderer m = wingGo.AddComponent<MeshRenderer>(); m.sharedMaterial = CarModels.Paint(v.PaintColor); v.body.AddPainted(m); shown = -1f;
        }
        void OnDestroy() { if (wingGo != null) { MeshFilter f = wingGo.GetComponent<MeshFilter>(); if (f != null) Destroy(f.sharedMesh); } }

        // ---- number plates
        static readonly Dictionary<int, Mesh> slab = new Dictionary<int, Mesh>();
        void Plates() { if (!Tunable(v)) { foreach (GameObject g in plates) if (g != null) Destroy(g); plates.Clear(); return; } PlateOn(v.body, v.def, plate, gameObject.layer, plates); }
        public static void PlateOn(CarBody body, VehicleDef def, string plate, int layer, List<GameObject> plates)
        {
            foreach (GameObject g in plates) if (g != null) Destroy(g); plates.Clear(); if (plate.Length == 0) return; Transform car = body.Car;
            foreach (float s in new[] { -1f, 1f })
            {
                float len = def.length * 0.5f + 1f, d, y = 0.5f; Vector3 nrm, best = Vector3.zero; bool ok = false;
                foreach (float h in new[] { 0.52f, 0.44f, 0.6f, 0.7f, 0.36f }) { Ray r = new Ray(car.TransformPoint(new Vector3(0f, h, s * len)), car.TransformDirection(new Vector3(0f, 0f, -s))); if (body.Trace(r, 2f, out d, out nrm) && Mathf.Abs(car.InverseTransformDirection(nrm).z) > 0.75f) { best = new Vector3(0f, h, s * (len - d + 0.012f)); y = h; ok = true; break; } }
                if (!ok) best = new Vector3(0f, y, s * (def.length * 0.5f + 0.02f)); Mesh m; if (!slab.TryGetValue(0, out m) || m == null) { CarMesh b = new CarMesh(); b.Look(new Color(0.95f, 0.95f, 0.93f), 0f, 0f, 0.5f).Box(Vector3.zero, new Vector3(0.52f, 0.13f, 0.016f)); b.Look(new Color(0.1f, 0.25f, 0.75f), 0f, 0f, 0.5f).Box(new Vector3(0.24f, 0f, 0.001f), new Vector3(0.042f, 0.13f, 0.017f)); m = slab[0] = b.Make("Plaka"); }
                GameObject g = new GameObject("Plaka"); g.layer = layer; g.transform.SetParent(car, false); g.transform.localPosition = best; g.transform.localRotation = Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = CarModels.Paint(Color.white); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; body.ShowNear(mr); plates.Add(g);
                if (UITheme.Display == null) continue; GameObject t = new GameObject("Yazi"); t.layer = g.layer; t.transform.SetParent(g.transform, false); t.transform.localPosition = new Vector3(-0.02f, 0f, 0.011f); t.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                TextMesh tm = t.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(0.05f, 0.05f, 0.07f); tm.text = plate; MeshRenderer q = t.GetComponent<MeshRenderer>(); q.sharedMaterial = MeshFactory.SignTextMaterial(tm.font); t.AddComponent<WorldTextFit>().Target = new Vector2(0.42f, 0.1f); body.ShowNear(q);
            }
        }
        public static string CleanPlate(string s)
        {
            string o = ""; foreach (char c in (s ?? "").ToUpper(new System.Globalization.CultureInfo("tr-TR"))) if (char.IsLetterOrDigit(c) || c == ' ' || c == '-') o += c; o = o.Trim(); return o.Length > 9 ? o.Substring(0, 9).Trim() : o;
        }

        // ---- dirt, snow, scratches
        public void Wash() { dirt = snow = 0f; Wear(true); }
        public void Mended() { scratch = 0f; Wear(true); }
        public void Bump(float hit) { scratch = Mathf.Clamp01(scratch + Mathf.Clamp(hit - 2f, 0f, 12f) * 0.035f); }
        void Wear(bool now)
        {
            float s = Mathf.Round(dirt * 24f) + Mathf.Round(snow * 24f) * 100f + Mathf.Round(scratch * 24f) * 10000f; if (!now && s == shown) return; shown = s; if (v.body != null) v.body.Wear(dirt, snow, scratch);
        }

        // ---- petrol
        /// <summary>Petrol is only used when the option is on, in the car the player drives.</summary>
        public static bool FuelOn { get { return GraphicsOptions.Fuel.Index == 1; } }
        public static bool Thirsty(Vehicle v) { return v != null && v.def != null && !v.def.boat && v.air == null && !SmallRides.Is(v.def.id); }
        public bool Empty { get { return FuelOn && fuel <= 0f && Thirsty(v); } }
        public float Gauge { get { return FuelOn && Thirsty(v) ? Mathf.Clamp01(fuel) : 0.72f; } }

        void Update()
        {
            if (v == null || v.driver == null) return; float dt = Time.deltaTime; if (dt <= 0f) return;
            float km = Mathf.Min(0.2f, (transform.position - last).magnitude * 0.001f); last = transform.position; WeatherSystem w = WeatherSystem.I; float wet = w != null ? w.Wet : 0f, ice = w != null ? w.Icy : 0f;
            if (!v.def.boat && v.air == null)
            {
                dirt = Mathf.Clamp01(dirt + km * (0.022f + wet * 0.09f + ice * 0.03f + (off ? 0.14f : 0f))); snow = Mathf.Clamp01(ice > 0.25f ? snow + dt * 0.0022f * ice : snow - dt * 0.006f);
                if (FuelOn && Thirsty(v)) { bool had = fuel > 0f; float thr = Mathf.Abs(v.Throttle); fuel = Mathf.Max(0f, fuel - dt * (0.00012f + thr * 0.0013f * (v.NitroActive ? 1.6f : 1f))); if (had && fuel <= 0f) GameManager.I.Notify("Benzin bitti! Çantam uygulamasından yol yardım çağır.", UITheme.Bad); else if (had && fuel < 0.12f && fuel + dt * 0.0016f >= 0.12f) GameManager.I.Notify("Benzin azaldı. Haritada bir benzinlik seç.", UITheme.Amber); }
            }
            if ((tick -= dt) < 0f) { tick = 1f; Wear(false); Vector3 at; float y; off = StreetSpot.Lane(last, out at, out y) && new Vector2(at.x - last.x, at.z - last.z).sqrMagnitude > 110f; }
        }
    }

    /// <summary>7.7: help while driving: cruise control with lane keeping (Y), petrol stations, changing a wheel, road service.</summary>
    public class RoadCare : MonoBehaviour
    {
        public static RoadCare I;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (I != null) return; GameObject g = new GameObject("RoadCare"); DontDestroyOnLoad(g); I = g.AddComponent<RoadCare>(); }
        static GameManager G { get { return GameManager.I; } }

        // ---- cruise control
        public static float Cruise; static float laneYaw, laneOff, laneAt; static bool lane;
        public static void Toggle()
        {
            Vehicle v = G != null && G.Player != null ? G.Player.CurrentVehicle : null; if (v == null || v.def.boat || v.air != null || SmallRides.Is(v.def.id)) return;
            if (Cruise > 0f) { Stop("Hız sabitleyici kapandı."); return; }
            if (v.SpeedKmh < 25f) { G.Notify("Hız sabitleyici 25 km/s üstünde açılır.", UITheme.Muted); return; }
            Cruise = v.SpeedKmh; laneAt = 0f; G.Notify("Hız sabitlendi: " + Mathf.RoundToInt(Cruise) + " km/s  ·  şerit yardımı açık. Frene basınca kapanır.", UITheme.Good);
        }
        static void Stop(string why) { if (Cruise <= 0f) return; Cruise = 0f; lane = false; if (why != null && G != null) G.Notify(why, UITheme.Muted); }

        /// <summary>Called by the car with the player's own pedals; changes them while the cruise control is on.</summary>
        public static void Drive(Vehicle v, ref float thr, ref float steer, float brake)
        {
            CarExtras e = v.extras; if (e != null && e.Empty) { thr = Mathf.Min(0f, thr); Stop(null); } CarMore.Limp(v, ref thr); if (Cruise <= 0f) return;
            if (thr < -0.1f || brake > 0.1f || v.FlatTyres > 0) { Stop("Hız sabitleyici kapandı."); return; }
            RaycastHit h; float want = Cruise, sp = v.SpeedKmh; Vector3 f = v.transform.forward;
            if (Physics.SphereCast(v.transform.position + Vector3.up * 0.9f + f * (v.def.length * 0.5f + 0.4f), 0.7f, f, out h, 8f + sp * 0.35f, ~(1 << 2), QueryTriggerInteraction.Ignore) && h.normal.y < 0.6f) { Vehicle o = h.collider.GetComponentInParent<Vehicle>(); want = Mathf.Min(want, (o != null ? o.SpeedKmh : 0f) + Mathf.Max(0f, h.distance - 7f) * 2.4f); }
            if (thr < 0.1f) thr = Mathf.Clamp((want - sp) * 0.12f, sp > want + 12f ? -0.8f : 0f, 1f);
            if (Mathf.Abs(steer) > 0.12f) { lane = false; laneAt = Time.time + 1.2f; return; }
            if (Time.time > laneAt) { laneAt = Time.time + 0.25f; lane = Lane(v, out laneYaw, out laneOff); }
            if (!lane) return; float err = Mathf.DeltaAngle(v.transform.eulerAngles.y, laneYaw + Mathf.Clamp(-laneOff * 5f, -11f, 11f)); steer = Mathf.Clamp(err * 0.045f, -0.55f, 0.55f);
        }
        /// <summary>The direction of the street under the car and how far right of the middle of the lane the car is.</summary>
        static bool Lane(Vehicle v, out float yaw, out float off)
        {
            yaw = off = 0f; Vector3 p = v.transform.position + v.transform.forward * Mathf.Min(14f, 3f + v.SpeedKmh * 0.09f), at; float y; if (!StreetSpot.Lane(p, out at, out y)) return false;
            if (Mathf.Abs(Mathf.DeltaAngle(y, v.transform.eulerAngles.y)) > 90f) y += 180f; if (Mathf.Abs(Mathf.DeltaAngle(y, v.transform.eulerAngles.y)) > 38f) return false;
            Vector3 r = Quaternion.Euler(0f, y, 0f) * Vector3.right; yaw = y; off = Vector3.Dot(p - at, r); return Mathf.Abs(off) < 7f;
        }

        // ---- petrol stations and wheels
        public static bool Ask; float work; string doing = ""; Vehicle on; public static float Price(Vehicle v) { CarExtras e = CarExtras.Of(v); return Mathf.Ceil((1f - Mathf.Clamp01(e.fuel)) * 90f); }
        static bool AtPump(Vector3 p)
        {
            if (NomiCity.On) { foreach (ShopInstance s in NomiCity.MapPlaces) if (s.kind == ShopKind.Gas && Flat(s.entrance - p) < 26f) return true; }
            List<ShopInstance> l = OrtakoyMap.PlayerInside && OrtakoyMap.I != null ? OrtakoyMap.I.MapPlaces : G.City != null ? G.City.Shops : null; if (l != null) foreach (ShopInstance s in l) if (s.kind == ShopKind.Gas && Flat(s.entrance - p) < 24f) return true; return false;
        }
        static float Flat(Vector3 a) { a.y = 0f; return a.magnitude; }
        static void Bubble(string s) { if (G.Hud != null) G.Hud.SetPrompt(s); }

        void Update()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) { Cruise = 0f; return; }
            Vehicle v = G.Player.CurrentVehicle; if (v == null) { Cruise = 0f; Wheel(); return; } if (work > 0f && on != v) work = 0f;
            if (!G.CanControl || G.IsModalOpen) return; if (GInput.GetKeyDown(KeyCode.Y)) Toggle();
        }
        void LateUpdate()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing || !G.CanControl || G.IsModalOpen) return; Vehicle v = G.Player.CurrentVehicle; if (v == null) { if (doing.Length > 0) Bubble(doing); return; }
            if (!CarExtras.FuelOn || !CarExtras.Thirsty(v) || v.SpeedKmh > 6f || CarExtras.Of(v).fuel > 0.96f || !AtPump(v.transform.position)) return;
            float f = Price(v); Bubble("[G]  Depoyu doldur  ·  $" + f); if (!GInput.GetKeyDown(KeyCode.G)) return; if (!G.SpendMoney(f)) { G.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            v.extras.fuel = 1f; G.Notify("Depo doldu.", UITheme.Good); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.5f, 1.4f);
        }

        /// <summary>On foot next to a burst tyre: hold E to jack the car up and put the spare on.</summary>
        void Wheel()
        {
            doing = ""; PlayerController p = G.Player; if (!G.CanControl || G.IsModalOpen || G.InCutscene) { Leave(); return; }
            if (on == null || work <= 0f) { on = null; foreach (Vehicle c in Vehicle.All) if (c != null && c.FlatTyres > 0 && c.driver == null && c.IsAlive && !c.OnRail && !c.isAI && c.def.cls != VehicleClass.Emergency && (c.transform.position - p.transform.position).sqrMagnitude < 25f && c.NearFlat(p.transform.position) >= 0) { on = c; break; } }
            if (on == null) return; int i = on.NearFlat(p.transform.position); if (i < 0) { Leave(); return; }
            CarExtras e = CarExtras.Of(on); if (e.spare <= 0) { doing = "Yedek lastik yok  ·  Çantam > YOL YARDIM"; return; }
            if (work <= 0f && !Ask && !GInput.GetKeyDown(KeyCode.T)) { doing = GInput.Mobile ? "Patlak lastik  ·  Çantam > YEDEK LASTİK" : "[T]  Yedek lastiği tak"; return; } Ask = false;
            if (work <= 0f) { work = 0.001f; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Reload, on.transform.position, 0.8f, 0.6f); } work += Time.deltaTime; Jack(i); p.LookAt(on.WheelPos(i)); p.Avatar.anim.SetMove(0f, true, true);
            if (Mathf.Repeat(work, 0.9f) < Time.deltaTime && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Reload, on.WheelPos(i), 0.7f, 0.8f + 0.1f * Mathf.Floor(work)); doing = "Lastik değişiyor  %" + Mathf.RoundToInt(work / 5f * 100f);
            if (work < 5f) return; on.FixTyre(i); e.spare--; Vehicle done = on; Leave(); G.Notify(done.FlatTyres > 0 ? "Yedek takıldı. Patlak lastik daha var: yol yardım çağır." : "Yedek takıldı. Yeni yedeği tamirciden alabilirsin.", UITheme.Good);
        }
        GameObject jack;
        void Jack(int i)
        {
            if (jack == null) { jack = new GameObject("Kriko"); CarMesh b = new CarMesh(); b.Look(new Color(0.8f, 0.12f, 0.08f), 0f, 0.4f, 0.5f).Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.05f, 0.34f)).Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.05f, 0.24f, 0.05f), Quaternion.Euler(38f, 0f, 0f)).Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.05f, 0.24f, 0.05f), Quaternion.Euler(-38f, 0f, 0f)).Box(new Vector3(0f, 0.23f, 0f), new Vector3(0.12f, 0.03f, 0.12f)); jack.AddComponent<MeshFilter>().sharedMesh = b.Make("Kriko"); jack.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white); }
            Vector3 w = on.WheelPos(i), l = on.transform.InverseTransformPoint(w); l.z *= 0.72f; l.x *= 0.92f; Vector3 q = on.transform.TransformPoint(l); q.y = on.transform.position.y + 0.02f; jack.SetActive(true); jack.transform.SetPositionAndRotation(q, on.transform.rotation); on.Lift(i, Mathf.Clamp01(work / 1.4f) * Mathf.Clamp01((5f - work) / 0.5f));
        }
        void Leave() { if (work > 0f && on != null) on.Lift(-1, 0f); work = 0f; if (jack != null) jack.SetActive(false); on = null; }

        // ---- road service
        static bool coming;
        public static void Service()
        {
            Vehicle v = G.Player.CurrentVehicle; if (v == null) { float best = 400f; foreach (Vehicle c in Vehicle.All) if (c != null && c.driver == null && c.IsAlive && !c.isAI && !c.OnRail && !c.parked && !c.def.boat && c.air == null) { float d = (c.transform.position - G.Player.transform.position).sqrMagnitude; if (d < best) { best = d; v = c; } } if (v == null && Vehicle.LastPlayerCar != null && Vehicle.LastPlayerCar.IsAlive && (Vehicle.LastPlayerCar.transform.position - G.Player.transform.position).sqrMagnitude < 900f) v = Vehicle.LastPlayerCar; }
            if (coming) { G.Notify("Yol yardım zaten yolda.", UITheme.Muted); return; } if (v == null || v.def.boat || v.air != null) { G.Notify("Yakında bozuk araban yok.", UITheme.Muted); return; } if (G.Wanted > 0) { G.Notify("Aranırken yol yardım gelmez.", UITheme.Bad); return; }
            if (!G.SpendMoney(250f)) { G.Notify("Paran yetmiyor (250$).", UITheme.Bad); return; } I.StartCoroutine(I.Truck(v));
        }
        System.Collections.IEnumerator Truck(Vehicle v)
        {
            coming = true; G.Notify("Yol yardım yola çıktı. Arabanın yanında bekle.", UITheme.Cyan); yield return new WaitForSeconds(7f); Vehicle t = null; Vector3 at; float yaw;
            if (v != null && StreetSpot.Find(v.transform.position, 7f, 28f, true, out at, out yaw)) { t = VehicleFactory.Spawn("truck", at + Vector3.up * 0.3f, yaw, true, false); if (t != null) { t.Repaint(new Color(1f, 0.72f, 0.08f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, at, 0.8f, 0.8f); } }
            yield return new WaitForSeconds(4f); coming = false;
            if (v != null && v.IsAlive) { v.Repair(9999f); CarExtras e = CarExtras.Of(v); e.spare = 1; e.fuel = Mathf.Max(e.fuel, 0.4f); G.Notify("Yol yardım arabanı onardı: lastikler, motor, yedek" + (CarExtras.FuelOn ? " ve biraz benzin." : "."), UITheme.Good); }
            yield return new WaitForSeconds(25f); while (t != null && G.Player != null && ((t.transform.position - G.Player.transform.position).sqrMagnitude < 3600f || t.driver != null)) yield return new WaitForSeconds(3f); if (t != null && !t.claimed) Destroy(t.gameObject);
        }
    }
}
