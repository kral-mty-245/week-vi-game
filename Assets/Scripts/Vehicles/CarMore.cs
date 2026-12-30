using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11, small things around the player's car: main beam and flashing, hazard lights, chosen horns, warnings of a damaged engine, the parked car that answers, and the ghost of the best race.</summary>
    public class CarMore : MonoBehaviour
    {
        public static CarMore I; static GameManager G { get { return GameManager.I; } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (I != null) return; GameObject g = new GameObject("CarMore"); DontDestroyOnLoad(g); I = g.AddComponent<CarMore>(); }

        // ---- main beam (O) and flashing
        public static bool High; Light flash; float flashAt; readonly Dictionary<Vehicle, float> answered = new Dictionary<Vehicle, float>(); float look;
        Light Lamp() { if (flash == null) { flash = new GameObject("Selektor").AddComponent<Light>(); flash.type = LightType.Point; flash.range = 13f; flash.intensity = 26f; flash.color = new Color(1f, 0.96f, 0.86f); flash.shadows = LightShadows.None; flash.enabled = false; } return flash; }
        IEnumerator Flash(Vehicle c, int times, float gap)
        {
            Light l = Lamp(); for (int i = 0; i < times * 2 && c != null; i++) { l.transform.position = c.transform.TransformPoint(new Vector3(0f, c.def.height * 0.5f, c.def.length * 0.5f + 0.5f)); l.enabled = i % 2 == 0; yield return new WaitForSeconds(gap); } l.enabled = false;
        }
        /// <summary>Drivers who come towards the main beam flash back.</summary>
        void Dazzled(Vehicle v)
        {
            if ((look -= Time.deltaTime) > 0f) return; look = 0.4f; if (!High || G.DayNight == null || G.DayNight.NightAmount < 0.35f) return; Vector3 p = v.transform.position, f = v.transform.forward;
            foreach (Vehicle c in Vehicle.All)
            {
                if (c == null || c == v || c.driver != null || !c.IsAlive || !c.isAI && !c.OnRail || c.def.boat) continue; Vector3 d = c.transform.position - p; float m = d.magnitude; if (m < 12f || m > 60f || Vector3.Dot(d / m, f) < 0.93f || Vector3.Dot(c.transform.forward, f) > -0.7f) continue;
                float t; if (answered.TryGetValue(c, out t) && Time.time - t < 25f) continue; answered[c] = Time.time; StartCoroutine(Flash(c, 2, 0.13f)); if (Random.value < 0.25f && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, c.transform.position, 0.4f, 1.1f); break;
            }
            if (answered.Count > 60) answered.Clear();
        }

        // ---- hazard lights of a car that cannot go on
        readonly List<GameObject> haz = new List<GameObject>(); Vehicle hazOf; float hazT; bool hazOn;
        static bool Stuck(Vehicle v) { return v != null && v.IsAlive && !v.def.boat && v.air == null && !SmallRides.Is(v.def.id) && (v.FlatTyres > 0 || v.Burning || v.extras != null && v.extras.Empty); }
        void Hazard(Vehicle v)
        {
            bool want = Stuck(v); if (!want || v != hazOf) { foreach (GameObject g in haz) if (g != null) Destroy(g); haz.Clear(); hazOf = null; if (!want) return; }
            if (hazOf == null)
            {
                hazOf = v; hazT = 0f; float w = v.def.width * 0.5f - 0.1f, l = v.def.length * 0.5f; bool bike = v.def.cls == VehicleClass.Bike; if (bike) w = 0.18f;
                foreach (float x in new[] { -w, w }) foreach (float z in new[] { -l, l }) { GameObject b = MeshFactory.Box(v.transform, "Dortlu", new Vector3(x, Mathf.Min(0.72f, v.def.height * 0.5f), z), new Vector3(0.13f, 0.09f, 0.06f), MaterialLibrary.Neon(new Color(1f, 0.55f, 0.05f), "dortlu"), false); haz.Add(b); }
            }
            hazT += Time.deltaTime; bool on = hazT % 0.8f < 0.42f; if (on == hazOn && hazT > 0.1f) return; hazOn = on; foreach (GameObject g in haz) if (g != null) g.SetActive(on); if (on && G.Player.CurrentVehicle == v && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.18f, 1.7f);
        }

        // ---- horns
        public static readonly string[] HornNames = { "Orijinal", "Kamyon", "Eski Araba", "Melodi", "Çift Ton" };
        public static bool Horn(Vehicle v)
        {
            int k = v.extras != null ? v.extras.horn : 0; if (k <= 0 || I == null || AudioManager.I == null) return false; if (Time.time < I.hornFree) return true; I.StartCoroutine(I.Play(v, k)); return true;
        }
        float hornFree;
        IEnumerator Play(Vehicle v, int k)
        {
            // pitch and pause, one after the other; own little tune
            float[] s = k == 1 ? new[] { 0.5f, 0.02f, 0.63f, 0.3f } : k == 2 ? new[] { 1.5f, 0.09f, 0.95f, 0.3f } : k == 3 ? new[] { 1f, 0.14f, 1.26f, 0.14f, 1.5f, 0.14f, 1.26f, 0.14f, 1.68f, 0.2f, 1.5f, 0.3f } : new[] { 0.95f, 0.02f, 1.19f, 0.25f };
            float all = 0f; for (int i = 1; i < s.Length; i += 2) all += s[i]; hornFree = Time.time + all; for (int i = 0; i < s.Length && v != null; i += 2) { AudioManager.I.PlaySfx(Sfx.Horn, v.transform.position, k == 1 ? 1f : 0.75f, s[i]); if (s[i + 1] > 0.03f) yield return new WaitForSeconds(s[i + 1]); }
        }

        // ---- a damaged engine warns and gets slow
        float warnAt; int warned; Vehicle warnOf;
        void Engine(Vehicle v)
        {
            if (v != warnOf) { warnOf = v; warned = 0; } float hp = Share(v); int k = v.Burning ? 3 : hp < 0.15f ? 2 : hp < 0.35f ? 1 : 0; if (k < warned) warned = k; if (k <= warned) return; warned = k; if (v.def.boat || v.air != null) return;
            if (k == 1) G.Notify("Motor duman çıkarıyor, araba yavaşladı. Tamirciye uğra.", UITheme.Amber); else if (k == 2) G.Notify("Motor bitmek üzere! Yavaş sür, tamir ettir.", UITheme.Bad); else G.NotifyMust("MOTOR YANIYOR! " + Mathf.CeilToInt(Vehicle.BurnTime) + " saniye içinde in ve uzaklaş.", UITheme.Bad);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.MetalPing, 0.7f, 1.4f);
        }
        static float Share(Vehicle v) { return v.maxHealth > 0f ? v.health / v.maxHealth : 1f; }
        /// <summary>The pedals of a car with a damaged engine: no more full speed.</summary>
        public static void Limp(Vehicle v, ref float thr)
        {
            if (v == null || v.def.boat || v.air != null || thr <= 0f || Cheats.GodCar) return; float hp = Share(v); if (hp >= 0.35f) return; float top = v.def.maxSpeed * Mathf.Lerp(0.28f, 0.75f, hp / 0.35f); if (v.SpeedKmh > top) thr = Mathf.Min(thr, 0.05f); else thr *= Mathf.Lerp(0.55f, 0.9f, hp / 0.35f);
        }

        // ---- the parked car answers when its owner comes near
        bool away = true;
        void Parked(Vehicle now)
        {
            Vehicle v = Vehicle.LastPlayerCar; if (now != null || v == null || !v.IsAlive || v.driver != null || WeatherSystem.PlayerIndoors) { if (now != null) away = false; return; } float d = (v.transform.position - G.Player.transform.position).magnitude; if (d > 32f) away = true; if (!away || d > 17f) return; away = false;
            StartCoroutine(Flash(v, 2, 0.16f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, v.transform.position, 0.22f, 1.9f);
        }

        void Update()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) return; Vehicle v = G.Player.CurrentVehicle; Parked(v); Hazard(v != null ? v : Vehicle.LastPlayerCar); Ghost.Tick(v); if (v == null || v.def.boat) return; Engine(v); Dazzled(v);
            if (!G.CanControl || G.IsModalOpen || GInput.GetKey(KeyCode.LeftControl) || GInput.GetKey(KeyCode.RightControl) || !GInput.GetKeyDown(KeyCode.O)) return; Beam();
        }
        public static void Beam()
        {
            Vehicle v = G.Player.CurrentVehicle; if (v == null || v.def.boat || v.air != null) return; High = !High; bool night = G.DayNight != null && G.DayNight.NightAmount > 0.35f; G.Notify(High ? "Uzun far açık" : "Kısa far", UITheme.Muted); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.5f, 1.3f); if (!night && High) I.StartCoroutine(I.Flash(v, 2, 0.12f));
        }
    }

    /// <summary>7.11: the best race drives along as a see-through car. Its way is kept on this device, one file for each race.</summary>
    public static class Ghost
    {
        [System.Serializable] class Run { public string car = ""; public float time; public List<float> p = new List<float>(); }   // x, y, z, yaw every 0.2 s
        const float Step = 0.2f; static Run now, best; static string id = ""; static GameObject go; static Material mat; static float next;
        static string PathOf(string r) { string n = ""; foreach (char c in r) n += c < 128 && (char.IsLetterOrDigit(c) || c == '_') ? c : '-'; return System.IO.Path.Combine(Application.persistentDataPath, (SaveSystem.Qa ? "qa_" : "") + "yaris_" + n + ".json"); }
        public static void Begin(string race, Vehicle v)
        {
            End(); id = race; now = new Run { car = v != null ? v.def.id : "" }; next = 0f; best = null; try { string f = PathOf(race); if (System.IO.File.Exists(f)) best = JsonUtility.FromJson<Run>(System.IO.File.ReadAllText(f)); } catch (System.Exception e) { Debug.LogWarning("[Golge] " + e.Message); } if (best == null || best.p == null || best.p.Count < 8) { best = null; return; }
            VehicleDef d = GameData.Vehicle(best.car); if (d == null) { best = null; return; } go = new GameObject("GolgeAraba"); VehicleFactory.BuildVisual(go.transform, d); ModelLibrary.DressVehicle(go.transform, d);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mat.SetFloat("_Surface", 1f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.SetInt("_SrcBlend", 5); mat.SetInt("_DstBlend", 10); mat.SetInt("_ZWrite", 0); mat.renderQueue = 3000; mat.SetColor("_BaseColor", new Color(0.35f, 0.85f, 1f, 0.22f)); }
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c); foreach (Light l in go.GetComponentsInChildren<Light>(true)) Object.Destroy(l); foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) { Material[] m = new Material[r.sharedMaterials.Length]; for (int i = 0; i < m.Length; i++) m[i] = mat; r.sharedMaterials = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            Place(0f);
        }
        static void Place(float t)
        {
            int n = best.p.Count / 4, i = Mathf.Clamp(Mathf.FloorToInt(t / Step), 0, n - 1), j = Mathf.Min(n - 1, i + 1); float k = Mathf.Clamp01(t / Step - i); List<float> p = best.p;
            go.transform.SetPositionAndRotation(Vector3.Lerp(new Vector3(p[i * 4], p[i * 4 + 1], p[i * 4 + 2]), new Vector3(p[j * 4], p[j * 4 + 1], p[j * 4 + 2]), k), Quaternion.Euler(0f, Mathf.LerpAngle(p[i * 4 + 3], p[j * 4 + 3], k), 0f));
        }
        static float at;
        public static void Tick(Vehicle v)
        {
            if (now == null) return; if (StreetRaceSystem.I == null || !StreetRaceSystem.I.Racing) { End(); return; } float t = StreetRaceSystem.I.Clock; if (v != null && t >= next && now.p.Count < 9000) { next = now.p.Count / 4 * Step + Step; Vector3 p = v.transform.position; now.p.Add(p.x); now.p.Add(p.y); now.p.Add(p.z); now.p.Add(v.transform.eulerAngles.y); }
            if (go != null) { Place(t); bool near = v != null && (go.transform.position - v.transform.position).sqrMagnitude < 9f; if (go.activeSelf == near) go.SetActive(!near); }   // not in the driver's face
        }
        /// <summary>A race driven to its end; kept if it is the best one.</summary>
        public static void Done(float time)
        {
            if (now == null) return; now.time = time; bool first = best == null; if ((first || time < best.time) && now.p.Count > 40) { try { System.IO.File.WriteAllText(PathOf(id), JsonUtility.ToJson(now)); if (first && GameManager.I != null) GameManager.I.Notify("Bu turun kaydedildi: bir dahaki yarışta gölgenle yarışırsın.", UITheme.Cyan); } catch (System.Exception e) { Debug.LogWarning("[Golge] " + e.Message); } } End();
        }
        public static void End() { now = null; best = null; if (go != null) Object.Destroy(go); go = null; }
    }
}
