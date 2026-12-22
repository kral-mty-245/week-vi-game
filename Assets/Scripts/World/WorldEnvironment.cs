using System;
using System.Collections;
using UnityEngine;

namespace ViceCity
{
    public enum WeatherType { Clear, Cloudy, Rain, Storm, Fog, Snow, Blizzard, Lodos, Hail, Dust, Tornado, Quake, Flood, Meteor }

    public class WaterAnimator : MonoBehaviour
    {
        public Material Material;
        private Vector2 offset;

        private float tintTimer;

        void Update()
        {
            if (Material == null) return;
            // a slow swell on top of the drift so the sea never looks frozen
            float t = Time.time;
            offset.x += Time.deltaTime * (0.016f + Mathf.Sin(t * 0.35f) * 0.006f);
            offset.y += Time.deltaTime * (0.009f + Mathf.Cos(t * 0.27f) * 0.004f);
            Material.SetTextureOffset("_BumpMap", offset);

            // the sea takes the sky's mood: turquoise by day, violet at dusk, ink at night
            tintTimer -= Time.deltaTime;
            if (tintTimer > 0f) return;
            tintTimer = 0.5f;
            DayNightCycle dn = GameManager.I != null ? GameManager.I.DayNight : null;
            float night = dn != null ? dn.NightAmount : 0f;
            float h = dn != null ? dn.TimeOfDay : 12f;
            float dusk = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(h - 19.2f), Mathf.Abs(h - 6.3f)) / 1.4f);
            Color day = new Color(0.02f, 0.30f, 0.36f, 0.8f);
            Color nite = new Color(0.02f, 0.03f, 0.09f, 0.86f);
            Color c = Color.Lerp(day, nite, night);
            c = Color.Lerp(c, new Color(0.16f, 0.07f, 0.22f, 0.82f), dusk * 0.5f);
            Material.SetColor("_BaseColor", c);
        }
    }

    public class DayNightCycle : MonoBehaviour
    {
        public Light Sun;
        public Material Sky;
        public float TimeOfDay = 15.5f;
        public float DayLengthSeconds = 900f;
        public bool Running = true;
        public float NightAmount { get; private set; }

        /// <summary>Added on top of the sun intensity; the weather system pulses it for lightning.</summary>
        public float FlashBoost;

        private float lastNight = -1f;
        private float applyTimer;
        // Vice palette: clear blue days, purple-pink golden hours, deep indigo nights with a magenta city glow
        private Color topDay = new Color(0.14f, 0.38f, 0.80f);
        private Color topNight = new Color(0.025f, 0.018f, 0.085f);
        private Color topDusk = new Color(0.30f, 0.14f, 0.46f);
        private Color horizonDay = new Color(0.74f, 0.88f, 1f);
        private Color horizonNight = new Color(0.13f, 0.05f, 0.19f);
        private Color sunset = new Color(1f, 0.45f, 0.32f);

        void Update()
        {
            if (Running && GameManager.I != null && GameManager.I.Phase == GamePhase.Playing)
            {
                TimeOfDay += Time.deltaTime * 24f / DayLengthSeconds;
                if (TimeOfDay >= 24f) TimeOfDay -= 24f;
            }
            // Re-applying ambient colours every frame forces a spherical-harmonics probe rebuild;
            // 10 Hz is visually identical because a full day takes 15 minutes.
            applyTimer -= Time.unscaledDeltaTime;
            if (applyTimer <= 0f || FlashBoost > 0f)
            {
                applyTimer = 0.1f;
                Apply();
            }
        }

        public void SetTime(float hour)
        {
            TimeOfDay = Mathf.Repeat(hour, 24f);
            Apply();
        }

        public void Apply()
        {
            if (Sun == null) return;
            if (NomiCity.On && NomiCity.I != null)
            {
                NomiCity.I.Drive(TimeOfDay, FlashBoost); NightAmount = NomiCity.I.Night;
                if (Mathf.Abs(NightAmount - lastNight) > 0.01f) { lastNight = NightAmount; MaterialLibrary.SetNight(NightAmount); }
                return;
            }
            float angle = (TimeOfDay / 24f) * 360f - 90f;
            Sun.transform.rotation = Quaternion.Euler(angle, 35f, 0);
            float sunHeight = Vector3.Dot(-Sun.transform.forward, Vector3.up);
            float height = Mathf.Clamp01(sunHeight);
            // Golden hour stays readable: the sun counts as "up" well before it is high.
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.04f, 0.30f, sunHeight));
            NightAmount = 1f - day;
            // only around sunrise/sunset: the old clamp made the whole night sky glow red
            float twilight = Mathf.Clamp01(1f - Mathf.Abs(sunHeight - 0.04f) / 0.22f);

            Color top = Color.Lerp(topNight, topDay, day);
            top = Color.Lerp(top, topDusk, twilight * 0.55f);
            Color horizon = Color.Lerp(horizonNight, horizonDay, day);
            horizon = Color.Lerp(horizon, sunset, twilight * 0.8f);

            Color sunColor = Color.Lerp(new Color(0.24f, 0.36f, 0.7f), new Color(1f, 0.92f, 0.74f), day);
            sunColor = Color.Lerp(sunColor, new Color(1f, 0.35f, 0.12f), twilight * 0.8f);
            // winter / rain: a grey overcast sky, no sun disc, soft light and faint shadows
            float ov = WeatherSystem.I != null ? WeatherSystem.I.Overcast : 0f;
            Color grey = Color.Lerp(new Color(0.08f, 0.09f, 0.12f), new Color(0.66f, 0.69f, 0.74f), day);
            top = Color.Lerp(top, grey * 0.92f, ov);
            horizon = Color.Lerp(horizon, grey, ov);
            sunColor = Color.Lerp(sunColor, new Color(0.85f, 0.88f, 0.95f), ov * day);
            Sun.color = sunColor;
            Sun.intensity = (0.06f + day * 1.55f) * (1f - ov * 0.45f) + FlashBoost;
            // Soft shadows: pitch black shadow areas read as broken lighting.
            Sun.shadowStrength = Mathf.Lerp(0.22f, 0.78f, day) * (1f - ov * 0.6f);

            RenderSettings.ambientSkyColor = Color.Lerp(horizonNight * 0.7f, horizonDay * 0.92f, day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.04f, 0.05f, 0.08f), new Color(0.38f, 0.41f, 0.46f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.015f, 0.015f, 0.025f), new Color(0.23f, 0.22f, 0.24f), day);
            RenderSettings.ambientIntensity = 1.05f + day * 0.3f;

            float weatherFog = WeatherSystem.I != null ? WeatherSystem.I.FogMultiplier : 1f;
            RenderSettings.fogColor = horizon * 0.85f;
            RenderSettings.fogDensity = (0.00055f + NightAmount * 0.00115f) * weatherFog;

            if (Sky != null)
            {
                Sky.SetColor("_TopColor", top);
                Sky.SetColor("_HorizonColor", horizon);
                Sky.SetColor("_GroundColor", Color.Lerp(new Color(0.02f, 0.03f, 0.06f), new Color(0.25f, 0.28f, 0.3f), day));
                Sky.SetColor("_SunColor", sunColor * (1f - ov * 0.9f));
                Sky.SetVector("_SunDir", (-Sun.transform.forward).normalized);
                Sky.SetFloat("_SunSize", 0.0045f);   // 4.15: a real sun, not the menu's huge sunset disc
                Sky.SetFloat("_Night", NightAmount);
                Sky.SetFloat("_StarIntensity", Mathf.Clamp01((NightAmount - 0.45f) * 2.2f) * (1f - ov));
                Sky.SetFloat("_Cloud", WeatherSystem.I != null ? WeatherSystem.I.CloudAmount : 0.35f);
            }

            if (Mathf.Abs(NightAmount - lastNight) > 0.01f)
            {
                lastNight = NightAmount;
                MaterialLibrary.SetNight(NightAmount);
            }
        }
    }

    public class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem I;
        public Light Sun;
        public WeatherType Current = WeatherType.Clear;
        public float CloudAmount = 0.35f;
        float overcast;
        /// <summary>0 = normal sky, 1 = fully grey (winter always; rain and storms partly). Eases in and out.</summary>
        public float Overcast { get { return overcast; } }
        public float FogMultiplier = 1f;
        public float RainIntensity;
        public string CurrentName = "Açık";

        private ParticleSystem rain;
        private float snowCover;
        /// <summary>Winter mode (default on, December): no rain or sun, snow sometimes falls, the city is white.</summary>
        static int noWinterQA = -1, winterOn = -1, icyOn = -1;   // kept here: PlayerPrefs reads the registry, and every walker and wheel asks each frame
        public static bool Winter { get { if (noWinterQA < 0) noWinterQA = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNoWinter") >= 0 ? 1 : 0; if (winterOn < 0) winterOn = PlayerPrefs.GetInt("vcWinter", 1); return !NomiCity.On && noWinterQA == 0 && winterOn == 1; } set { winterOn = value ? 1 : 0; PlayerPrefs.SetInt("vcWinter", value ? 1 : 0); PlayerPrefs.Save(); if (I != null) I.lastSlot = -1; } }
        /// <summary>Winter roads are slippery unless this is switched off in the cheats.</summary>
        public static bool IcyRoads { get { if (icyOn < 0) icyOn = PlayerPrefs.GetInt("vcIcy", 1); return icyOn == 1; } set { icyOn = value ? 1 : 0; PlayerPrefs.SetInt("vcIcy", value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>0..1 grip loss from packed snow (0 when winter or icy roads are off).</summary>
        public float Icy { get { return Winter && IcyRoads && !FilmSet.Active ? snowCover : 0f; } }
        public static bool PlayerIndoors { get { return (InteriorManager.I != null && InteriorManager.I.Inside) || BigBuildingZones.PlayerInside || MosqueLife.PlayerInside; } }
        private float wet;
        private float timer;
        private float nextChange = 150f;
        private long lastSlot = -1;
        private bool manualOverride;
        /// <summary>0 = dry, 1 = soaked; roads lose grip while wet.</summary>
        public float Wet { get { return wet; } }
        /// <summary>Admin / cheats: hold this weather until the next slot.</summary>
        public void Again() { lastSlot = -1; }
        public void Force(WeatherType w) { manualOverride = true; SetWeather(w); }
        private float lightningTimer;
        private bool wasIndoors;
        private System.Random rng = new System.Random(771);

        void Awake()
        {
            I = this;
            CreateRain();
            CreateSnow();
            if (Winter) { snowCover = 1f; overcast = 1f; }   // white from the first second
            Apply(Winter ? WeatherType.Snow : WeatherType.Clear);
        }

        public void CreateRain()
        {
            GameObject go = new GameObject("RainSystem");
            go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = 0.012f;
            main.startColor = new Color(0.78f, 0.84f, 0.92f, 0.34f);
            main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = rain.emission;
            emission.rateOverTime = 0f;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(46f, 1f, 46f);
            var vel = rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(-30f);
            vel.x = new ParticleSystem.MinMaxCurve(-2.5f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            Material mat = new Material(sh);
            mat.SetColor("_BaseColor", new Color(0.78f, 0.84f, 0.92f, 0.45f));
            renderer.material = mat;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2f;
            renderer.velocityScale = 0.012f;
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // ---------------------------------------------------------------- falling snow (Resources/SnowFall.shader)
        Mesh flakes; Material flakeMat; Vector3 drift, lastCam, camVel; float amount, cover = 0.8f, nextRoof; bool roofed;
        static readonly Vector3 SnowBox = new Vector3(34f, 22f, 34f);
        const int OpenSky = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));
        void CreateSnow()
        {
            Shader sh = Resources.Load<Shader>("SnowFall"); if (sh == null || !sh.isSupported) return;
            int n = GInput.Light ? 3000 : 11000; System.Random r = new System.Random(24);
            Vector3[] v = new Vector3[n * 4]; Vector2[] uv = new Vector2[n * 4], q = new Vector2[n * 4]; int[] t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble()); Vector2 w = new Vector2((i + 0.5f) / n, (float)r.NextDouble());
                for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; q[i * 4 + k] = w; uv[i * 4 + k] = new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f); }
                int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 1; t[b + 2] = a + 2; t[b + 3] = a; t[b + 4] = a + 2; t[b + 5] = a + 3;
            }
            flakes = new Mesh { name = "Snowflakes" }; flakes.vertices = v; flakes.uv = uv; flakes.uv2 = q; flakes.triangles = t; flakes.UploadMeshData(true);
            flakeMat = new Material(sh); flakeMat.SetVector("_Box", SnowBox);
        }

        void LateUpdate()
        {
            if (flakes == null) return;
            float dt = Time.deltaTime, want = PlayerIndoors ? 0f : SnowFall; amount = PlayerIndoors ? 0f : Mathf.MoveTowards(amount, want, dt * 0.35f);
            if (amount <= 0.001f || GameManager.I == null || GameManager.I.Player == null) return;
            CameraRig rig = CameraRig.Instance; Camera cam = rig != null && rig.Cam != null && rig.Cam.isActiveAndEnabled ? rig.Cam : Camera.main; if (cam == null) return;
            Vector3 c = cam.transform.position;
            if (dt > 0.0001f) { Vector3 v = (c - lastCam) / dt; camVel = v.sqrMagnitude > 160f * 160f ? Vector3.zero : Vector3.Lerp(camVel, v, 0.35f); lastCam = c; }
            // under a roof (a bus stop, the ferry cabin, the car) the snow keeps its distance
            if (Time.unscaledTime > nextRoof) { nextRoof = Time.unscaledTime + 0.2f; roofed = Physics.Raycast(c, Vector3.up, 14f, OpenSky, QueryTriggerInteraction.Ignore); }
            cover = Mathf.MoveTowards(cover, roofed ? 8f : GameManager.I.Player.CurrentVehicle != null ? 2.2f : 0.7f, Time.unscaledDeltaTime * 12f);
            Vector3 wind = Current == WeatherType.Blizzard ? new Vector3(6.5f, 0f, 3f) : new Vector3(0.9f, 0f, 0.4f);
            drift += new Vector3(wind.x, 1f, wind.z) * dt;
            float day = GameManager.I.DayNight != null ? 1f - GameManager.I.DayNight.NightAmount : 1f;
            flakeMat.SetColor("_Color", Color.Lerp(new Color(0.74f, 0.79f, 0.90f, 0.9f), new Color(0.97f, 0.98f, 1f, 0.95f), day));
            flakeMat.SetVector("_Drift", drift); flakeMat.SetVector("_Vel", wind - camVel); flakeMat.SetFloat("_Amount", amount); flakeMat.SetFloat("_Near", cover);
            RenderParams rp = new RenderParams(flakeMat) { camera = cam, worldBounds = new Bounds(c, SnowBox * 1.2f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMesh(rp, flakes, 0, Matrix4x4.identity);
        }

        public float SnowFall { get { return Current == WeatherType.Blizzard ? 1f : Current == WeatherType.Snow ? 0.85f : 0f; } }

        void Update()
        {
            bool indoors = PlayerIndoors;
            float ovTarget = Winter ? 1f : Current == WeatherType.Storm ? 0.75f : Current == WeatherType.Rain ? 0.55f : 0f;
            overcast = Mathf.MoveTowards(overcast, ovTarget, Time.deltaTime * 0.2f);
            // winter: the snow cover builds up (or melts away when winter mode is switched off)
            snowCover = Mathf.MoveTowards(snowCover, Winter ? 1f : 0f, Time.deltaTime * (Winter ? 0.25f : 0.05f));
            MaterialLibrary.SetSnow(snowCover);
            // the ground dries slowly after the rain stops and gets wet quickly when it starts
            wet = Mathf.MoveTowards(wet, RainIntensity > 0.1f ? 1f : 0f, Time.deltaTime * (RainIntensity > 0.1f ? 0.12f : 0.03f));
            MaterialLibrary.SetWetness(wet);
            // weather follows the shared UTC clock in 4-minute slots, so every player (online, any device) sees the same sky
            long slot = (long)(System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalSeconds / 240L;
            if (slot != lastSlot)
            {
                lastSlot = slot;
                WeatherType[] pool = Winter
                    ? new[] { WeatherType.Snow, WeatherType.Snow, WeatherType.Snow, WeatherType.Blizzard, WeatherType.Snow, WeatherType.Cloudy, WeatherType.Snow, WeatherType.Snow }
                    : new[] { WeatherType.Clear, WeatherType.Clear, WeatherType.Clear, WeatherType.Cloudy, WeatherType.Cloudy, WeatherType.Rain, WeatherType.Storm, WeatherType.Fog };
                if (NomiCity.On) pool = NomiCity.Pool;
                uint h = (uint)(slot * 2654435761L) ^ 0x9E3779B9u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                if (FilmSet.Active) SetWeather(Winter ? WeatherType.Snow : WeatherType.Clear); else if (!manualOverride) SetWeather(pool[h % (uint)pool.Length]);
                manualOverride = false;
            }

            if (rain != null)
            {
                Vector3 center = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : Vector3.zero;
                rain.transform.position = new Vector3(center.x, 22f, center.z);
                var emission = rain.emission;
                // inside a shop / home the rain stays outside (interiors are rooms built far from the city)
                float ri = indoors || NomiCity.On ? 0f : RainIntensity;   // NOMI City draws its own rain
                emission.rateOverTime = ri > 0f ? Mathf.Lerp(120f, 1200f, ri) : 0f;
                if (ri > 0f && !rain.isPlaying) rain.Play();
                if (ri <= 0f && rain.isPlaying) rain.Stop(true, indoors ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            }
            if (indoors != wasIndoors)
            {
                wasIndoors = indoors;
                if (AudioManager.I != null) AudioManager.I.SetRain(!indoors && RainIntensity > 0.1f, indoors ? 0f : RainIntensity);
            }

            if ((Current == WeatherType.Storm || Current == WeatherType.Tornado) && !indoors)
            {
                lightningTimer -= Time.deltaTime;
                if (lightningTimer <= 0f)
                {
                    lightningTimer = 5f + (float)rng.NextDouble() * 11f;
                    StartCoroutine(Lightning());
                }
            }
        }

        IEnumerator Lightning()
        {
            if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.FlashLightning();
            if (AudioManager.I != null) AudioManager.I.Thunder(); if (NomiCity.On && NomiCity.I != null) NomiCity.I.Bolt();
            DayNightCycle dn = GameManager.I != null ? GameManager.I.DayNight : null;
            if (dn == null) yield break;
            // DayNightCycle rewrites the sun intensity, so the flash goes through its FlashBoost field.
            dn.FlashBoost = 3f;
            yield return new WaitForSeconds(0.07f);
            dn.FlashBoost = 0f;
            yield return new WaitForSeconds(0.05f);
            dn.FlashBoost = 1.2f;
            yield return new WaitForSeconds(0.05f);
            dn.FlashBoost = 0f;
            dn.Apply();
        }

        public void SetWeather(WeatherType w)
        {
            Apply(w);
        }

        void Apply(WeatherType w)
        {
            bool same = Current == w; Current = w;
            switch (w)
            {
                case WeatherType.Clear:
                    CurrentName = "Açık"; CloudAmount = 0.22f; FogMultiplier = 0.7f; RainIntensity = 0f; break;
                case WeatherType.Cloudy:
                    CurrentName = "Bulutlu"; CloudAmount = 0.7f; FogMultiplier = 1.15f; RainIntensity = 0f; break;
                case WeatherType.Rain:
                    CurrentName = "Yağmurlu"; CloudAmount = 0.88f; FogMultiplier = 1.8f; RainIntensity = 0.55f; break;
                case WeatherType.Storm:
                    CurrentName = "Fırtına"; CloudAmount = 1f; FogMultiplier = 2.4f; RainIntensity = 1f; break;
                case WeatherType.Fog:
                    CurrentName = "Sisli"; CloudAmount = 0.55f; FogMultiplier = 4.5f; RainIntensity = 0f; break;
                case WeatherType.Snow:
                    CurrentName = "Karlı"; CloudAmount = 0.9f; FogMultiplier = 2.2f; RainIntensity = 0f; break;
                case WeatherType.Blizzard:
                    CurrentName = "Kar fırtınası"; CloudAmount = 1f; FogMultiplier = 3.4f; RainIntensity = 0f; break;
                case WeatherType.Lodos:
                    CurrentName = "Lodos"; CloudAmount = 0.42f; FogMultiplier = 1f; RainIntensity = 0f; break;
                case WeatherType.Hail:
                    CurrentName = "Dolu"; CloudAmount = 0.92f; FogMultiplier = 1.6f; RainIntensity = 0.3f; break;
                case WeatherType.Dust:
                    CurrentName = "Toz fırtınası"; CloudAmount = 0.6f; FogMultiplier = 3f; RainIntensity = 0f; break;
                case WeatherType.Tornado:
                    CurrentName = "Hortum"; CloudAmount = 0.9f; FogMultiplier = 1.3f; RainIntensity = 0.15f; break;
                case WeatherType.Quake:
                    CurrentName = "Deprem"; CloudAmount = 0.35f; FogMultiplier = 1f; RainIntensity = 0f; break;
                case WeatherType.Flood:
                    CurrentName = "Sel"; CloudAmount = 1f; FogMultiplier = 2f; RainIntensity = 0.9f; break;
                case WeatherType.Meteor:
                    CurrentName = "Göktaşı yağmuru"; CloudAmount = 0.05f; FogMultiplier = 0.6f; RainIntensity = 0f; break;
            }
            if (AudioManager.I != null) AudioManager.I.SetRain(RainIntensity > 0.1f && !PlayerIndoors, RainIntensity);
            if (!same && GameManager.I != null) GameManager.I.Notify("Hava durumu: " + CurrentName, UITheme.Muted);
        }
    }
}

namespace ViceCity
{
    /// <summary>
    /// NOMI City: sun, moon, sky, weather, fog, exposure and reflections of the new city. Everything the NOMI shaders read is set here,
    /// so a time of day and a kind of weather are only two numbers. Works in the editor too (pictures without starting the game).
    /// </summary>
    [ExecuteAlways]
    public partial class NomiCity : MonoBehaviour
    {
        public static NomiCity I; public const int PlantLayer = 29;   // trees are left out of the mirror picture: seen from close by they would tint every window green
        [Range(0f, 24f)] public float hour = 15.5f;
        [Range(0f, 1f)] public float cloud = 0.35f, rain, fog = 0.15f;
        public Light sun; public Material sky; public Texture2D noise, dirt, detail; public Texture3D vis; public Vector3 visMin, visSize;
        public UnityEngine.Rendering.Volume volume; public Vector3[] lamps; public Renderer[] crowd;
        public float exposureShift;
        RenderTexture skyCube, cityCube; Camera cubeCam; float skyKey = -99f, cubeTimer; int face; readonly System.Collections.Generic.List<Light> pool = new System.Collections.Generic.List<Light>();
        static int P(string n) { return Shader.PropertyToID(n); }
        static readonly int WetId = P("_NomiWet"), FrameId = P("_NomiFrame");

        void OnEnable() { I = this; skyKey = -99f; }
        /// <summary>The scene only holds plain objects (this class lives in a shared file and cannot be saved in a scene): pictures and the
        /// openness volume come with the sky material on "Ayar", lamps are found by name.</summary>
        public static NomiCity Attach(GameObject root)
        {
            NomiCity n = root.GetComponent<NomiCity>(); if (n == null) n = root.AddComponent<NomiCity>(); Transform a = root.transform.Find("Ayar"); n.sky = a.GetComponent<MeshRenderer>().sharedMaterial; n.fxMats = a.GetComponent<MeshRenderer>().sharedMaterials;
            n.noise = n.sky.GetTexture("_NomiNoise") as Texture2D; n.dirt = n.sky.GetTexture("_Kir") as Texture2D; n.detail = n.sky.GetTexture("_Detay") as Texture2D; n.vis = n.sky.GetTexture("_Acik") as Texture3D; n.visMin = n.sky.GetVector("_AcikMin"); n.visSize = n.sky.GetVector("_AcikBoy");
            Transform gs = root.transform.Find("Gunes"); DayNightCycle dc = Application.isPlaying && GameManager.I != null ? GameManager.I.DayNight : null; if (dc != null && dc.Sun != null) { n.sun = dc.Sun; if (gs != null) gs.gameObject.SetActive(false); } else n.sun = gs.GetComponent<Light>(); n.volume = root.transform.Find("Efekt").GetComponent<UnityEngine.Rendering.Volume>();
            System.Collections.Generic.List<Vector3> l = new System.Collections.Generic.List<Vector3>(); System.Collections.Generic.List<Renderer> c = new System.Collections.Generic.List<Renderer>();
            foreach (Transform g in root.transform) foreach (Transform t in g)
            {
                if (t.name == "lamba") l.Add(root.transform.InverseTransformPoint(t.TransformPoint(new Vector3(0f, 8.8f, 2.5f)))); else if (t.name == "fener") l.Add(root.transform.InverseTransformPoint(t.position + Vector3.up * 3.6f));
                if (g.name == "Sokak" || g.name == "Doga" || g.name == "Uzak") c.AddRange(t.GetComponentsInChildren<Renderer>());
            }
            n.lamps = l.ToArray(); n.crowd = c.ToArray(); n.skyKey = -99f; n.Apply(); return n;
        }
        void OnDisable()
        {
            CloseNature(); if (I == this) I = null; Shader.SetGlobalVector("_NomiFogPar", Vector4.zero); Fog(false);
            foreach (Light l in pool) if (l != null) Kill(l.gameObject); pool.Clear(); if (cubeCam != null) Kill(cubeCam.gameObject);
            if (skyCube != null) { skyCube.Release(); Kill(skyCube); skyCube = null; } if (cityCube != null) { cityCube.Release(); Kill(cityCube); cityCube = null; }
        }
        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        void Start()
        {
            if (!Application.isPlaying || crowd == null) return;
            // hundreds of equal lamps, trees and far houses: an (empty) property block switches them from the SRP batcher to GPU instancing
            MaterialPropertyBlock b = new MaterialPropertyBlock(); b.SetFloat("_NomiInstanced", 1f); foreach (Renderer r in crowd) if (r != null) r.SetPropertyBlock(b);
        }

        // ---- the air: same formula as the sky shader, used for the colour of the sun and of the light from the sky
        const float Rg = 6360000f, Rt = 6420000f; static readonly Vector3 BR = new Vector3(5.8e-6f, 13.5e-6f, 33.1e-6f);
        static float Exit(Vector3 o, Vector3 d, float R) { float b = Vector3.Dot(o, d); return -b + Mathf.Sqrt(Mathf.Max(0f, b * b - Vector3.Dot(o, o) + R * R)); }
        static Vector3 Ex(Vector3 v) { return new Vector3(Mathf.Exp(-v.x), Mathf.Exp(-v.y), Mathf.Exp(-v.z)); }
        Vector3 Through(Vector3 s) { Vector3 o = new Vector3(0f, Rg + 60f, 0f); s.y = Mathf.Max(s.y, 0.012f); s.Normalize(); float L = Exit(o, s, Rt) / 24f, r = 0f, m = 0f; for (int i = 0; i < 24; i++) { float h = (o + s * ((i + 0.5f) * L)).magnitude - Rg; r += Mathf.Exp(-h / 8000f) * L; m += Mathf.Exp(-h / 1200f) * L; } return Ex(BR * r + Vector3.one * (9e-6f * (1f + cloud * 2f) * 1.1f * m)); }
        Vector3 Air(Vector3 d, Vector3 s)
        {
            float bM = 9e-6f * (1f + cloud * 2f); Vector3 o = new Vector3(0f, Rg + 60f, 0f); d.y = Mathf.Max(d.y, 0.004f); d.Normalize(); float L = Exit(o, d, Rt), odr = 0f, odm = 0f; Vector3 r = Vector3.zero, m = Vector3.zero;
            for (int i = 0; i < 12; i++)
            {
                float x = (i + 0.5f) / 12f, w = 2f * x * L / 12f; Vector3 p = o + d * (x * x * L); float h = p.magnitude - Rg, qr = Mathf.Exp(-h / 8000f) * w, qm = Mathf.Exp(-h / 1200f) * w; odr += qr; odm += qm;
                float ls = Exit(p, s, Rt) / 5f, lr = 0f, lm = 0f; for (int j = 0; j < 5; j++) { float hh = Mathf.Max(0f, (p + s * ((j + 0.5f) * ls)).magnitude - Rg); lr += Mathf.Exp(-hh / 8000f) * ls; lm += Mathf.Exp(-hh / 1200f) * ls; }
                Vector3 T = Ex(BR * (odr + lr) + Vector3.one * (bM * 1.1f * (odm + lm))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.02f, Vector3.Dot(p.normalized, s))); r += T * qr; m += T * qm;
            }
            float mu = Vector3.Dot(d, s), g = 0.78f, pr = 0.0597f * (1f + mu * mu), pm = 0.1194f * ((1f - g * g) * (1f + mu * mu)) / ((2f + g * g) * Mathf.Pow(Mathf.Max(1e-4f, 1f + g * g - 2f * g * mu), 1.5f));
            Vector3 c = (Vector3.Scale(r, BR) * pr + m * (bM * pm)) * 21f; float grey = c.x * 0.25f + c.y * 0.4f + c.z * 0.35f; return Vector3.Lerp(c, Vector3.one * grey * 0.85f, cloud * cloud * 0.75f);
        }
        static Color C(Vector3 v) { return new Color(v.x, v.y, v.z, 1f); }

        public Vector3 SunDir { get { float a = (hour - 6.2f) / 12.8f * Mathf.PI; return new Vector3(Mathf.Cos(a) * 0.86f, Mathf.Sin(a) * 0.80f, 0.34f - 0.62f * Mathf.Max(0f, Mathf.Sin(a)) * 0.6f).normalized; } }
        public float Night { get; private set; }

        /// <summary>Sets everything that depends on hour and weather.</summary>
        public void Apply()
        {
            Vector3 s = SunDir, moon = new Vector3(-0.42f, 0.62f, 0.55f).normalized; float up = s.y; Night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, 0.10f, up)); bool day = up > -0.035f;
            float open = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, cloud)) * 0.94f; Vector3 T = Through(s) * 6.2f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.035f, 0.03f, up)) * open;
            Vector3 key = day ? T : new Vector3(0.030f, 0.042f, 0.070f) * open; Vector3 dir = day ? new Vector3(s.x, Mathf.Max(s.y, 0.03f), s.z).normalized : moon;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-dir); float mx = Mathf.Max(0.0001f, Mathf.Max(key.x, Mathf.Max(key.y, key.z))); sun.useColorTemperature = false; sun.color = C(key / mx).gamma; sun.intensity = mx; sun.shadows = noShade ? LightShadows.None : LightShadows.Soft; sun.shadowStrength = 1f; RenderSettings.sun = sun;
            }
            // light from the sky, looked up in a few directions
            Vector3 u = Vector3.zero, h = Vector3.zero; for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Vector3 q = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); u += Air(q * 0.5f + Vector3.up * 0.86f, s) / 6f; h += Air(q * 0.94f + Vector3.up * 0.34f, s) / 6f; }
            Vector3 glow = new Vector3(0.050f, 0.036f, 0.030f) * Night, ms = new Vector3(0.0045f, 0.0065f, 0.012f) * Night; float over = cloud * cloud, sc = 2.3f; Vector3 dull = Vector3.one * (0.9f * Mathf.Max(0f, up + 0.05f) * over);
            u = u * sc + dull + ms * 2f + glow * 0.4f; h = h * sc + dull * 0.8f + ms + glow; Vector3 g = Vector3.Scale(key * Mathf.Max(0f, dir.y) + u * 0.9f, new Vector3(0.13f, 0.12f, 0.105f)) + glow * 0.5f;
            float gloom = 1f - 0.52f * Mathf.Clamp01(twist) - 0.15f * Mathf.Clamp01(hail); u *= gloom; h *= gloom; g *= gloom; key *= gloom;
            Vector3 fg = Vector3.Lerp(h * 0.62f, Vector3.one * Vector3.Dot(h, Vector3.one) * 0.20f, 0.35f * over + 0.2f * fog); float dens = Mathf.Lerp(0.00034f, 0.011f, Mathf.Pow(fog, 2.2f)) + rain * 0.0009f + dust * 0.0075f + flood * 0.001f; if (dust > 0.01f) fg = Vector3.Lerp(fg, new Vector3(0.78f, 0.55f, 0.33f) * Vector3.Dot(h, Vector3.one) * 0.36f, Mathf.Clamp01(dust * 1.1f));
            Shader.SetGlobalVector("_NomiSunCol", key); Shader.SetGlobalVector("_NomiSunDir", dir); Shader.SetGlobalVector("_NomiTrueSun", s); Shader.SetGlobalVector("_NomiMoon", moon); Shader.SetGlobalVector("_NomiAmbUp", u); Shader.SetGlobalVector("_NomiAmbSide", h * 0.72f + g * 0.28f); Shader.SetGlobalVector("_NomiAmbDown", g);
            Shader.SetGlobalVector("_NomiFogCol", fg); Shader.SetGlobalVector("_NomiFogPar", new Vector4(dens, Mathf.Lerp(0.0024f, 0.012f, fog), transform.position.y, 1f)); Shader.SetGlobalVector(WetId, new Vector4(Mathf.Clamp01(rain * 1.6f), rain, Night, hour));
            if (noise != null) Shader.SetGlobalTexture("_NomiNoise", noise); if (dirt != null) Shader.SetGlobalTexture("_NomiDirt", dirt); if (detail != null) Shader.SetGlobalTexture("_NomiDetail", detail);
            if (vis != null) { Shader.SetGlobalTexture("_NomiVis", vis); Vector3 m = transform.position + visMin; Shader.SetGlobalVector("_NomiVisMin", new Vector4(m.x, m.y, m.z, 1f)); Shader.SetGlobalVector("_NomiVisInv", new Vector4(1f / visSize.x, 1f / visSize.y, 1f / visSize.z, 0f)); } else Shader.SetGlobalVector("_NomiVisMin", Vector4.zero);
            if (sky != null) { sky.SetFloat("_Cloud", cloud); RenderSettings.skybox = sky; }
            RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight; RenderSettings.ambientSkyColor = C(u); RenderSettings.ambientEquatorColor = C(h * 0.8f); RenderSettings.ambientGroundColor = C(g); Fog(true);
            UnityEngine.Rendering.Universal.ColorAdjustments ca; if (volume != null && volume.sharedProfile != null && volume.sharedProfile.TryGet(out ca)) { ca.postExposure.overrideState = true; ca.postExposure.value = eye + exposureShift; }
            float k = hour * 10f + cloud * 100f + rain * 1000f + fog * 7f; if (Mathf.Abs(k - skyKey) > 0.8f) { skyKey = k; Cube(ref skyCube, "NomiSky"); Render(skyCube, transform.position + Vector3.up * 30f, 0, 63); Shader.SetGlobalTexture("_NomiSky", skyCube); if (cityCube == null) Shader.SetGlobalTexture("_NomiCube", skyCube); }
        }
        float eye = -1f, seen = -1f; bool measuring;
        /// <summary>Eye adaptation: the average brightness of the mirror picture (streets around the camera) decides the exposure.</summary>
        public void Measure(bool wait)
        {
            if (cityCube == null || measuring) return; measuring = true;
            UnityEngine.Rendering.AsyncGPUReadbackRequest q = UnityEngine.Rendering.AsyncGPUReadback.Request(cityCube, 5, 0, 8, 0, 8, 0, 6, TextureFormat.RGBAFloat, r =>
            {
                measuring = false; if (r.hasError || this == null) return; float sum = 0f, w = 0f;
                for (int f = 0; f < 6; f++) { Unity.Collections.NativeArray<Vector4> d = r.GetData<Vector4>(f); float k = f == 2 ? 0.25f : f == 3 ? 0.9f : 1f; foreach (Vector4 p in d) { float l = p.x * 0.25f + p.y * 0.65f + p.z * 0.1f; if (!(l >= 0f)) continue; sum += Mathf.Log(Mathf.Min(l, 8f) + 0.004f, 2f) * k; w += k; } }
                seen = Mathf.Clamp((Mathf.Log(0.33f, 2f) - sum / Mathf.Max(1f, w)) * 0.86f - 0.20f * Night, -4.5f, 3.2f); if (!Application.isPlaying) eye = seen;
            });
            if (wait) q.WaitForCompletion();
        }
        public float Exposure { get { return eye; } }
        static void Cube(ref RenderTexture t, string n) { if (t != null) return; t = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGBHalf) { name = n, dimension = UnityEngine.Rendering.TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear }; t.Create(); }
        void Render(RenderTexture t, Vector3 at, int mask, int faces)
        {
            if (cubeCam == null) { GameObject g = new GameObject("NomiCubeCam") { hideFlags = HideFlags.HideAndDontSave }; cubeCam = g.AddComponent<Camera>(); cubeCam.enabled = false; cubeCam.allowMSAA = false; cubeCam.nearClipPlane = 0.5f; cubeCam.farClipPlane = 1500f; UnityEngine.Rendering.Universal.UniversalAdditionalCameraData d = g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderShadows = false; d.renderPostProcessing = false; }
            cubeCam.transform.position = at; cubeCam.cullingMask = mask; cubeCam.clearFlags = CameraClearFlags.Skybox; Fog(false); cubeCam.RenderToCubemap(t, faces); Fog(true); t.GenerateMips();
        }
        /// <summary>The streets around the camera, for windows and puddles.</summary>
        public void Reflect(Vector3 at, int faces) { Cube(ref cityCube, "NomiCube"); Render(cityCube, at, ~((1 << 5) | (1 << PlantLayer)), faces); Shader.SetGlobalTexture("_NomiCube", cityCube); }

        /// <summary>The fog pass is part of the PC renderer but sleeps unless this city is shown.</summary>
        static UnityEngine.Rendering.Universal.ScriptableRendererFeature fogPass;
        static void Fog(bool on)
        {
            if (fogPass == null)
            {
                UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset a = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; if (a == null) return;
                foreach (UnityEngine.Rendering.Universal.ScriptableRendererData d in a.rendererDataList) if (d != null) foreach (UnityEngine.Rendering.Universal.ScriptableRendererFeature f in d.rendererFeatures) if (f != null && f.name == "NomiSis") fogPass = f;
            }
            if (fogPass != null) fogPass.SetActive(on);
        }

        // ---------------------------------------------------------------- in the game
        const string SceneName = "NOMI City";
        public static bool On; public static readonly Vector3 Offset = new Vector3(0f, 0f, 9000f);
        public static bool Available { get { return Application.CanStreamedLevelBeLoaded(SceneName); } }
        public static Vector3 Spawn { get { return Offset + new Vector3(14.8f, 0.35f, 31f); } }
        public const float SpawnYaw = 180f;
        public static string Zone(Vector3 p) { p -= Offset; return (Mathf.Abs(p.x) < 210f && Mathf.Abs(p.z) < 210f ? p.x > 12f && p.x < 98f && p.z > 7f && p.z < 98f ? "SİS MEYDANI" : "MERKEZ" : "DIŞ MAHALLELER") + " · NOMI CITY"; }

        public static System.Collections.IEnumerator Enter()
        {
            On = true; UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName);
            if (!s.isLoaded) { AsyncOperation op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(SceneName, UnityEngine.SceneManagement.LoadSceneMode.Additive); while (!op.isDone) yield return null; s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName); }
            NomiCity n = Attach(s.GetRootGameObjects()[0]); n.Traffic(); CarModels.Relook();
            if (WeatherSystem.I != null) { WeatherSystem.I.Again(); WeatherSystem.I.Force(WeatherType.Clear); }
            Debug.Log("[Nomi] acildi, lamba " + n.lamps.Length + ", araba " + n.movers.Count + " hareketli, " + n.parked.Count + " park");
        }
        public void Ready() { NomiInsan.UpgradeAll(); GameManager g = GameManager.I; if (g != null && g.City != null) g.City.RenderMapFor(new Vector2(Offset.x, Offset.z), 330f); foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-vcNomiTur=")) StartCoroutine(Tour(a.Substring(11))); }
        bool hold;
        /// <summary>Test: the same camera places every time (name|hour|cloud|rain|fog|x y z|yaw pitch|fov, map metres), a picture and the frame rate of each.</summary>
        /// <summary>Test: what does each part of the game cost? The same picture is measured again with one part switched off.</summary>
        System.Collections.IEnumerator Weigh(string n)
        {
            string[] what = { "hepsi acik", "insan pozu", "kutu animasyonu", "yaya beyni", "yaya cizimi", "yayalar", "araclar", "gunes golgesi", "sehir parcalari", "lambalar", "hepsi acik 2" };
            for (int k = 0; k < what.Length; k++)
            {
                System.Collections.Generic.List<System.Action> back = new System.Collections.Generic.List<System.Action>();
                System.Action<Behaviour> off = x => { if (x != null && x.enabled) { x.enabled = false; back.Add(() => { if (x != null) x.enabled = true; }); } }; System.Action<Renderer> hide = x => { if (x != null && x.enabled) { x.enabled = false; back.Add(() => { if (x != null) x.enabled = true; }); } }; System.Action<GameObject> gone = x => { if (x != null && x.activeSelf) { x.SetActive(false); back.Add(() => { if (x != null) x.SetActive(true); }); } };
                System.Collections.Generic.List<Pedestrian> ps = ViceCityBootstrap.I.Npcs.pedestrians;
                if (k == 1) { NomiInsan.Off = true; back.Add(() => NomiInsan.Off = false); }
                else if (k == 2) foreach (CubeAnimator c in FindObjectsByType<CubeAnimator>(FindObjectsInactive.Exclude)) off(c);
                else if (k == 3) foreach (Pedestrian p in ps) off(p);
                else if (k == 4) foreach (Pedestrian p in ps) { if (p != null) foreach (Renderer r in p.GetComponentsInChildren<Renderer>()) hide(r); }
                else if (k == 5) foreach (Pedestrian p in ps) { if (p != null) gone(p.gameObject); }
                else if (k == 6) foreach (Vehicle v in FindObjectsByType<Vehicle>(FindObjectsInactive.Exclude)) gone(v.gameObject);
                else if (k == 7) { LightShadows o = sun.shadows; hold = true; sun.shadows = LightShadows.None; noShade = true; back.Add(() => { noShade = false; sun.shadows = o; }); }
                else if (k == 8) foreach (Renderer r in GetComponentsInChildren<Renderer>()) hide(r);
                else if (k == 9) foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l != sun) off(l);
                yield return new WaitForSecondsRealtime(0.8f); int fr = 0; float t = 0f; while (t < 2f) { yield return null; t += Time.unscaledDeltaTime; fr++; }
                Debug.Log("[NOMI] tur olcum " + n + " " + what[k] + " kapali: " + (t * 1000f / fr).ToString("0.0") + " ms"); foreach (System.Action z in back) z();
            }
            // every kind of script in turn, then every root object: which of them eats the frame?
            System.Collections.Generic.Dictionary<System.Type, System.Collections.Generic.List<MonoBehaviour>> kinds = new System.Collections.Generic.Dictionary<System.Type, System.Collections.Generic.List<MonoBehaviour>>();
            foreach (MonoBehaviour m in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude)) if (m.enabled && m != this && m.GetType().Namespace == "ViceCity") { System.Collections.Generic.List<MonoBehaviour> l; if (!kinds.TryGetValue(m.GetType(), out l)) kinds[m.GetType()] = l = new System.Collections.Generic.List<MonoBehaviour>(); l.Add(m); }
            System.Collections.Generic.List<float> fs = new System.Collections.Generic.List<float>(); float bas = 0f; int step = 0;
            foreach (System.Collections.Generic.KeyValuePair<System.Type, System.Collections.Generic.List<MonoBehaviour>> e in kinds)
            {
                if (step++ % 8 == 0) { fs.Clear(); for (int i = 0; i < 40; i++) { yield return null; fs.Add(Time.unscaledDeltaTime); } fs.Sort(); bas = fs[20] * 1000f; }
                foreach (MonoBehaviour m in e.Value) if (m != null) m.enabled = false; yield return null; yield return null; fs.Clear(); for (int i = 0; i < 24; i++) { yield return null; fs.Add(Time.unscaledDeltaTime); } fs.Sort(); float now = fs[12] * 1000f; foreach (MonoBehaviour m in e.Value) if (m != null) m.enabled = true;
                if (bas - now > 0.35f) Debug.Log("[NOMI] tur tur " + e.Key.Name + " x" + e.Value.Count + " kazanc " + (bas - now).ToString("0.0") + " / " + bas.ToString("0.0"));
            }
            System.Collections.Generic.List<GameObject> roots = new System.Collections.Generic.List<GameObject>(); foreach (Transform tr in FindObjectsByType<Transform>(FindObjectsInactive.Exclude)) if (tr.parent == null && tr != transform.root && tr.GetComponentInChildren<Camera>() == null) roots.Add(tr.gameObject);
            System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<GameObject>> names = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<GameObject>>(); foreach (GameObject o in roots) { System.Collections.Generic.List<GameObject> l; if (!names.TryGetValue(o.name, out l)) names[o.name] = l = new System.Collections.Generic.List<GameObject>(); l.Add(o); }
            foreach (System.Collections.Generic.KeyValuePair<string, System.Collections.Generic.List<GameObject>> e in names)
            {
                int rc = 0; foreach (GameObject o in e.Value) rc += o.GetComponentsInChildren<Renderer>().Length; if (rc < 60) continue;
                fs.Clear(); for (int i = 0; i < 30; i++) { yield return null; fs.Add(Time.unscaledDeltaTime); } fs.Sort(); bas = fs[15] * 1000f; System.Collections.Generic.List<Renderer> rs = new System.Collections.Generic.List<Renderer>(); foreach (GameObject o in e.Value) foreach (Renderer r in o.GetComponentsInChildren<Renderer>()) if (r.enabled) { rs.Add(r); r.enabled = false; }
                yield return null; yield return null; fs.Clear(); for (int i = 0; i < 30; i++) { yield return null; fs.Add(Time.unscaledDeltaTime); } fs.Sort(); foreach (Renderer r in rs) if (r != null) r.enabled = true; Debug.Log("[NOMI] tur kok " + e.Key + " x" + e.Value.Count + " cizer " + rc + " kazanc " + (bas - fs[15] * 1000f).ToString("0.0"));
            }
        }
        bool noShade;
        System.Collections.IEnumerator Tour(string list)
        {
            string[] args = System.Environment.GetCommandLineArgs(); string dir = "."; foreach (string a in args) if (a.StartsWith("-vcNomiOut=")) dir = a.Substring(11);
            System.Globalization.CultureInfo ci = System.Globalization.CultureInfo.InvariantCulture; System.Func<string, float> f = s => float.Parse(s, ci); yield return new WaitForSecondsRealtime(5f);
            GameManager g = GameManager.I; hold = true; CameraRig rig = CameraRig.Instance; if (rig != null) { rig.SetCinematic(true); rig.enabled = false; } foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) c.enabled = false; System.Collections.Generic.List<Renderer> own = new System.Collections.Generic.List<Renderer>(); foreach (Renderer r in g.Player.GetComponentsInChildren<Renderer>()) if (r.enabled) { own.Add(r); r.enabled = false; }
            foreach (string line in System.IO.File.ReadAllLines(list))
            {
                string[] q = line.Split('|'); if (q.Length < 8) continue; string[] p = q[5].Split(' '), e = q[6].Split(' '); hour = f(q[1]); cloud = f(q[2]); rain = f(q[3]); fog = f(q[4]); g.DayNight.SetTime(hour); fall = rain; WeatherType wt = q.Length > 8 && q[8].Trim() != "" ? (WeatherType)System.Enum.Parse(typeof(WeatherType), q[8].Trim()) : rain > 0.1f ? WeatherType.Rain : WeatherType.Clear; if (WeatherSystem.I != null) WeatherSystem.I.Force(wt); Kind(wt); Nature(0f, true);
                Camera cam = Camera.main; float yaw = f(e[0]) * Mathf.Deg2Rad; cam.transform.position = Offset + new Vector3(-f(p[0]), f(p[2]), -f(p[1])); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(yaw), Mathf.Tan(f(e[1]) * Mathf.Deg2Rad), -Mathf.Cos(yaw))); cam.fieldOfView = f(q[7]);
                Vector3 at = f(p[2]) > 10f ? Spawn : new Vector3(cam.transform.position.x, 0.4f, cam.transform.position.z); g.Player.Teleport(at, 0f); g.LastSafePosition = at; if (ViceCityBootstrap.I.Npcs != null) ViceCityBootstrap.I.Npcs.PopulateInitial();
                bool play = q[0].StartsWith("oyun"); foreach (Renderer r in own) if (r != null) r.enabled = play;
                if (play)
                {
                    // the player himself and what he does, seen from this camera
                    Vector3 fo = cam.transform.forward; fo.y = 0f; fo.Normalize(); Vector3 pl = new Vector3(at.x, 0.4f, at.z) + fo * 4f; float face = Mathf.Atan2(-fo.x, -fo.z) * Mathf.Rad2Deg; g.Player.Teleport(pl, face); GInput.SetAim(false); NpcManager np = ViceCityBootstrap.I.Npcs; PlayerCombat pc = g.Player.GetComponent<PlayerCombat>();
                    if (q[0] == "oyun_nisan") GInput.SetAim(true); if ((q[0] == "oyun_silah" || q[0] == "oyun_nisan") && pc != null) { pc.AddWeapon("ak47", 90, true); if (pc.Equipped == null) pc.AddWeapon("pistol", 90, true); }
                    if (q[0] == "oyun_polis") np.SpawnPoliceAt(pl + cam.transform.right * 1.3f);
                    if (q[0] == "oyun_dusen") { Pedestrian vi = np.SpawnCivilian(pl + cam.transform.right * 1.4f); yield return new WaitForSecondsRealtime(0.6f); if (vi != null) vi.TakeDamage(9999f, vi.transform.position + Vector3.up, -fo, false, gameObject); }
                    if (q[0].StartsWith("oyun_araba")) { Vehicle ve = VehicleFactory.Spawn("sedan", pl + fo * 1.5f, face + 90f); yield return null; if (ve != null) g.Player.EnterVehicle(ve); }
                }
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; yield return new WaitForSecondsRealtime(3.5f);
                System.Collections.Generic.List<float> ms = new System.Collections.Generic.List<float>(); float t = 0f; while (t < 3f) { yield return null; float d = Time.unscaledDeltaTime; t += d; ms.Add(d); } ms.Sort(); int bad = Mathf.Max(1, ms.Count / 100); float w = 0f; for (int i = 0; i < bad; i++) w += ms[ms.Count - 1 - i];
                Debug.Log(string.Format(ci, "[NOMI] tur {0} fps {1:0} en-kotu-yuzde1 {2:0} {3}x{4} olcek {5:0.00} yaya {6} poz {7:0.00}", q[0], ms.Count / t, bad / w, Screen.width, Screen.height, ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).renderScale, ViceCityBootstrap.I.Npcs.pedestrians.Count, eye));
                ScreenCapture.CaptureScreenshot(dir + "/" + q[0] + ".png"); yield return new WaitForSecondsRealtime(0.5f);
                if (q[0].StartsWith("olc")) yield return Weigh(q[0]);
                if (play) { CharacterRig ar = g.Player.Avatar; Debug.Log("[NOMI] tur el " + q[0] + " nisan=" + ar.anim.Aiming + " hareket=" + ar.anim.CurrentGesture + " " + (ar.Cube != null ? ar.Cube.Now : "-") + " elL=" + ar.transform.InverseTransformPoint(ar.elbowL.position) + " elR=" + ar.transform.InverseTransformPoint(ar.elbowR.position));  Vehicle cv = g.Player.CurrentVehicle; if (cv != null && cv.body != null) { string o = ""; foreach (Renderer r in ar.GetComponentsInChildren<Renderer>()) if (r.enabled) o += " " + r.name + " " + cv.body.Car.InverseTransformPoint(r.bounds.center).ToString("0.00") + "+-" + r.bounds.extents.ToString("0.00"); Debug.Log("[NOMI] tur koltuk=" + cv.body.Car.InverseTransformPoint(cv.body.Seat).ToString("0.00") + " kok=" + cv.body.Car.InverseTransformPoint(ar.transform.position).ToString("0.00") + " olcek=" + ar.transform.lossyScale.y + o); } }
                if (q[0].StartsWith("oyun_yuru") || q[0].StartsWith("oyun_kos"))
                {
                    // the player really walks / runs through the picture, driven by the stick like on a phone
                    Vector3 sag = cam.transform.right, on = cam.transform.forward; on.y = 0f; on.Normalize(); g.Player.Teleport(new Vector3(cam.transform.position.x, 0.4f, cam.transform.position.z) + on * 4.2f - sag * 3.2f, Mathf.Atan2(sag.x, sag.z) * Mathf.Rad2Deg); Vector3 lo = Quaternion.Inverse(Quaternion.Euler(0f, rig != null ? rig.Yaw : 0f, 0f)) * sag * (q[0].StartsWith("oyun_kos") ? 1f : 0.3f); Vector3 p0 = g.Player.transform.position;
                    for (int s = 0; s < 4; s++) { float u = 0f; while (u < (s == 0 ? 0.6f : 0.17f)) { GInput.Stick = new Vector2(lo.x, lo.z); yield return null; u += Time.unscaledDeltaTime; } ScreenCapture.CaptureScreenshot(dir + "/" + q[0] + s + ".png"); }
                    GInput.Stick = Vector2.zero; Debug.Log("[NOMI] tur yurudu " + g.Player.Avatar.name + " " + (g.Player.transform.position - p0).magnitude.ToString("0.0") + " m");
                }
            }
            Debug.Log("[NOMI] tur bitti"); Application.Quit();
        }
        public static void Exit()
        {
            if (!On) return; On = false; CarModels.Relook(); GameManager g = GameManager.I; if (g != null && g.City != null) g.City.RenderMapFor(CityGenerator.MapCenter, CityGenerator.MapHalfExtent);
            if (g != null && g.DayNight != null) { RenderSettings.skybox = g.DayNight.Sky; RenderSettings.fog = true; g.DayNight.Apply(); } if (WeatherSystem.I != null) WeatherSystem.I.Again();
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName); if (s.isLoaded) UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s);
        }
        /// <summary>Called by the game's clock (10 times a second).</summary>
        public void Drive(float time, float flash)
        {
            if (hold) { Apply(); return; }
            hour = time; WeatherSystem w = WeatherSystem.I; if (w != null) { float k = Time.unscaledDeltaTime * 0.6f + 0.02f; cloud = Mathf.MoveTowards(cloud, Mathf.Clamp01(w.CloudAmount + 0.08f), k); fog = Mathf.MoveTowards(fog, 0.10f + 0.75f * Mathf.InverseLerp(0.7f, 4.5f, w.FogMultiplier), k); rain = Mathf.MoveTowards(rain, Mathf.Max(w.RainIntensity, w.Wet * 0.6f), k); fall = Mathf.MoveTowards(fall, w.RainIntensity, k); if (w.Current != kind) Kind(w.Current); }
            exposureShift = flash * 0.4f; Apply();
        }

        // ---- pavements: every block between the streets is a ring people walk around
        static float Half(int road, bool avenueAxis) { return road == 0 ? (avenueAxis ? 12f : 7f) : 6.5f; }
        static Vector4 Block(int i, int j) { const float w = 3.3f; return new Vector4(i * 104f + Half(i, true) + w, j * 104f + Half(j, false) + w, (i + 1) * 104f - Half(i + 1, true) - w, (j + 1) * 104f - Half(j + 1, false) - w); }
        static Vector3 OnRing(Vector4 b, float t) { float w = b.z - b.x, h = b.w - b.y, L = 2f * (w + h); t = Mathf.Repeat(t, L); Vector2 p = t < w ? new Vector2(b.x + t, b.y) : t < w + h ? new Vector2(b.z, b.y + t - w) : t < 2f * w + h ? new Vector2(b.z - (t - w - h), b.w) : new Vector2(b.x, b.w - (t - 2f * w - h)); return Offset + new Vector3(p.x, 0.17f, p.y); }
        static float RingAt(Vector4 b, Vector3 p) { p -= Offset; float x = Mathf.Clamp(p.x, b.x, b.z), z = Mathf.Clamp(p.z, b.y, b.w), w = b.z - b.x, h = b.w - b.y, d0 = Mathf.Abs(p.z - b.y), d1 = Mathf.Abs(p.x - b.z), d2 = Mathf.Abs(p.z - b.w), d3 = Mathf.Abs(p.x - b.x), m = Mathf.Min(Mathf.Min(d0, d1), Mathf.Min(d2, d3)); return m == d0 ? x - b.x : m == d1 ? w + z - b.y : m == d2 ? w + h + b.z - x : 2f * w + h + b.w - z; }
        public bool PedPoint(Vector3 near, System.Random r, float min, float max, out Vector3 p)
        {
            for (int k = 0; k < 14; k++) { Vector4 b = Block(r.Next(4) - 2, r.Next(4) - 2); p = OnRing(b, (float)r.NextDouble() * 400f) + new Vector3((float)r.NextDouble() - 0.5f, 0f, (float)r.NextDouble() - 0.5f) * 1.4f; float d = (p - near).magnitude; if (d > min && d < max) return true; }
            p = near; return false;
        }
        public Vector3 PedTarget(Vector3 at, System.Random r, Vector3 forward)
        {
            Vector3 q = at - Offset; Vector4 b = Block(Mathf.Clamp(Mathf.FloorToInt(q.x / 104f), -2, 1), Mathf.Clamp(Mathf.FloorToInt(q.z / 104f), -2, 1)); float t = RingAt(b, at); Vector3 on = OnRing(b, t), ahead = OnRing(b, t + 2f) - on; float s = Vector3.Dot(ahead, forward) >= 0f ? 1f : -1f; if (r.NextDouble() < 0.06) s = -s;
            // never cut the corner through a building: stop at the corner first
            float w = b.z - b.x, h = b.w - b.y, L = 2f * (w + h), step = 9f + (float)r.NextDouble() * 16f; float[] c = { 0f, w, w + h, 2f * w + h, L }; t = Mathf.Repeat(t, L); foreach (float k in c) { float d = (k - t) * s; if (d > 1.5f && d < step) step = d; if (d >= -1.5f && d <= 1.5f) { t = k; } } return OnRing(b, t + s * step);
        }

        // ---- traffic: lanes are rings, everyone keeps the distance and stops at red
        class Mover { public Transform t; public Transform[] wheels; public Quaternion[] rest; public float s, v, max, len, r, roll; public Mover next; public Rigidbody rb; }
        class Lane { public bool alongZ; public float side, dir; public readonly System.Collections.Generic.List<Mover> cars = new System.Collections.Generic.List<Mover>(); }
        const float RingLen = 1240f; readonly System.Collections.Generic.List<Lane> lanes = new System.Collections.Generic.List<Lane>(); readonly System.Collections.Generic.List<Mover> movers = new System.Collections.Generic.List<Mover>(); readonly System.Collections.Generic.List<Transform> parked = new System.Collections.Generic.List<Transform>();
        void Traffic()
        {
            Transform cars = transform.Find("Araclar"); System.Collections.Generic.List<Transform> pool2 = new System.Collections.Generic.List<Transform>(); System.Random r = new System.Random(9);
            foreach (Transform c in cars)
            {
                if (!c.name.StartsWith("*")) { parked.Add(c); pool2.Add(c); continue; }
                Vector3 f = c.localRotation * Vector3.forward, p = c.localPosition; bool z = Mathf.Abs(f.z) > Mathf.Abs(f.x); float side = z ? p.x : p.z, dir = Mathf.Sign(z ? f.z : f.x); if (lanes.Find(q => q.alongZ == z && q.dir == dir && Mathf.Abs(q.side - side) < 1f) == null) lanes.Add(new Lane { alongZ = z, side = side, dir = dir }); pool2.Add(c);
            }
            foreach (Transform c in cars) if (c.name.StartsWith("*")) c.gameObject.SetActive(false);
            foreach (Lane l in lanes)
            {
                bool big = l.alongZ && Mathf.Abs(l.side) < 12f; int n = big ? 9 : 5; float s = (float)r.NextDouble() * 60f;
                for (int i = 0; i < n; i++)
                {
                    Transform src = pool2[r.Next(pool2.Count)]; Transform t = Instantiate(src.gameObject, cars).transform; t.gameObject.SetActive(true); t.name = "hareketli"; t.localRotation = Quaternion.Euler(0f, l.alongZ ? (l.dir > 0f ? 0f : 180f) : (l.dir > 0f ? 90f : -90f), 0f);
                    Mover m = new Mover { t = t, s = s + i * RingLen / n + (float)r.NextDouble() * 40f, max = 9.5f + (float)r.NextDouble() * 4f, len = src.name.Contains("truck") ? 9.5f : 5.6f }; m.v = m.max; m.rb = t.gameObject.AddComponent<Rigidbody>(); m.rb.isKinematic = true;
                    System.Collections.Generic.List<Transform> w = new System.Collections.Generic.List<Transform>(); foreach (Transform q in t) if (q.name.StartsWith("teker")) w.Add(q); m.wheels = w.ToArray(); m.rest = new Quaternion[w.Count]; for (int k = 0; k < w.Count; k++) m.rest[k] = w[k].localRotation; m.r = w.Count > 0 ? Mathf.Max(0.25f, w[0].localPosition.y) : 0.35f; l.cars.Add(m); movers.Add(m);
                }
                l.cars.Sort((a, b) => a.s.CompareTo(b.s)); for (int i = 0; i < n; i++) l.cars[i].next = l.cars[(i + 1) % n];
            }
        }
        /// <summary>0 = go, 1 = stop. The two directions take turns; neighbouring crossings are a little out of step.</summary>
        static bool Red(bool alongZ, int i, int j) { float t = Mathf.Repeat(Time.time + (i * 5 + j * 3) * 1.3f, 30f); return alongZ ? t > 14f : t < 16f || t > 28f; }
        void MoveCars(float dt)
        {
            Vector3 me = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position - Offset : Vector3.one * 1e5f;
            foreach (Lane l in lanes) foreach (Mover m in l.cars)
            {
                float gap = Mathf.Repeat(m.next.s - m.s, RingLen) - (m.len + m.next.len) * 0.5f - 1.2f; if (m.next == m) gap = 999f; float x = m.s - RingLen * 0.5f, pos = x * l.dir;
                // the next crossing ahead
                int k = l.dir > 0f ? Mathf.CeilToInt((pos + 1f) / 104f) : Mathf.FloorToInt((pos - 1f) / 104f); float stop = Mathf.Abs(k * 104f - pos) - (k == 0 ? (l.alongZ ? 7f : 12f) : 6.5f) - 5.2f - m.len * 0.5f; int road = Mathf.RoundToInt(l.side / 104f);
                if (stop > -1.5f && Red(l.alongZ, l.alongZ ? road : k, l.alongZ ? k : road) && stop > m.v * m.v / 14f - 1.5f) gap = Mathf.Min(gap, stop);
                gap = Mathf.Min(gap, Block(l, m, pos, me)); foreach (Vehicle v in Vehicle.All) if (v != null) gap = Mathf.Min(gap, Block(l, m, pos, v.transform.position - Offset) - 1.6f);
                float want = Mathf.Min(m.max * slow, gap <= 0.3f ? 0f : Mathf.Sqrt(2f * 3.6f * gap)); m.v = Mathf.MoveTowards(m.v, want, dt * (want < m.v ? 9f : 2.4f)); m.s = Mathf.Repeat(m.s + m.v * dt, RingLen); m.roll += m.v * dt / m.r * Mathf.Rad2Deg; pos = (m.s - RingLen * 0.5f) * l.dir;
                m.t.position = Offset + (l.alongZ ? new Vector3(l.side, 0.02f, pos) : new Vector3(pos, 0.02f, l.side)); if (Mathf.Abs(m.t.position.x - me.x - Offset.x) + Mathf.Abs(m.t.position.z - me.z - Offset.z) < 120f) for (int i = 0; i < m.wheels.Length; i++) m.wheels[i].localRotation = Quaternion.AngleAxis(m.roll, Vector3.right) * m.rest[i];
            }
        }
        static float Block(Lane l, Mover m, float pos, Vector3 p) { if (p.y > 3f) return 999f; float across = Mathf.Abs((l.alongZ ? p.x : p.z) - l.side), d = ((l.alongZ ? p.z : p.x) - pos) * l.dir - m.len * 0.5f - 1.4f; return across < 1.9f && d > -2f && d < 40f ? Mathf.Max(0f, d) : 999f; }

        // ---- parked cars next to the player become real vehicles, so every one of them can be driven
        class Real { public Transform deco; public Vehicle v; public Vector3 at; } readonly System.Collections.Generic.List<Real> real = new System.Collections.Generic.List<Real>(); float swapTimer;
        void SwapParked(Vector3 me)
        {
            swapTimer -= Time.deltaTime; if (swapTimer > 0f) return; swapTimer = 0.25f;
            for (int i = real.Count - 1; i >= 0; i--) { Real r = real[i]; if (r.v == null) { real.RemoveAt(i); continue; } bool moved = (r.v.transform.position - r.at).sqrMagnitude > 2f || r.v.driver != null; if (moved) { real.RemoveAt(i); parked.Remove(r.deco); continue; } if ((r.at - me).sqrMagnitude > 34f * 34f) { Destroy(r.v.gameObject); r.deco.gameObject.SetActive(true); real.RemoveAt(i); } }
            if (real.Count >= 8) return; Transform best = null; float bd = 15f * 15f; foreach (Transform t in parked) if (t.gameObject.activeSelf) { float d = (t.position - me).sqrMagnitude; if (d < bd) { bd = d; best = t; } }
            if (best == null) return; Vehicle v = VehicleFactory.Spawn(best.name, best.position + Vector3.up * 0.12f, best.eulerAngles.y, true); if (v == null) { parked.Remove(best); return; }
            CarBody b = v.GetComponent<CarBody>(); if (b != null) foreach (Renderer r in best.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) { b.SetPaint(r.sharedMaterial.GetColor("_BaseColor")); break; }
            best.gameObject.SetActive(false); real.Add(new Real { deco = best, v = v, at = v.transform.position });
        }

        void Update()
        {
            Shader.SetGlobalFloat(FrameId, Time.frameCount % 8); if (!Application.isPlaying) return; Nature(Time.deltaTime, false);
            if (!On) return; if (Time.timeScale > 0f) { MoveCars(Time.deltaTime); if (GameManager.I != null && GameManager.I.Player != null) SwapParked(GameManager.I.Player.transform.position); }
            Camera c = Camera.main; if (c == null) return; cubeTimer -= Time.unscaledDeltaTime;
            if (cityCube == null) Reflect(Eye(c), 63); else if (cubeTimer <= 0f) { Reflect(Eye(c), 1 << face); face = (face + 1) % 6; cubeTimer = 0.12f; }
            Measure(false); eye = Mathf.Lerp(eye, seen, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.6f));
            Lamps(c.transform.position); HeightMap(c.transform.position, Time.unscaledDeltaTime);
        }
        public static Vector3 Eye(Camera c) { Vector3 p = c.transform.position; p.y = Mathf.Max(p.y, 0f) + 7f; return p; }

        /// <summary>Real light for the street lamps next to the camera; the rest only glows.</summary>
        public void Lamps(Vector3 eye, int count = 44)
        {
            bool on = Night > 0.25f && lamps != null; if (!on) { foreach (Light l in pool) if (l != null) l.enabled = false; return; }
            while (pool.Count < count) { GameObject g = new GameObject("NomiLamp") { hideFlags = HideFlags.HideAndDontSave }; Light l = g.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 158f; l.innerSpotAngle = 84f; l.range = 32f; l.shadows = LightShadows.None; l.color = new Color(1f, 0.80f, 0.55f); g.transform.rotation = Quaternion.LookRotation(Vector3.down); pool.Add(l); }
            Vector3 b = transform.position; int[] ix = new int[lamps.Length]; float[] d = new float[lamps.Length]; for (int i = 0; i < ix.Length; i++) { ix[i] = i; d[i] = (lamps[i] + b - eye).sqrMagnitude; } System.Array.Sort(d, ix);
            for (int i = 0; i < pool.Count; i++) { bool use = i < ix.Length; pool[i].enabled = use; if (!use) continue; pool[i].transform.position = lamps[ix[i]] + b; float far = Mathf.Sqrt(d[i]); pool[i].intensity = 175f * Night * power * Mathf.Clamp01((170f - far) / 40f); }
        }
    }
}
namespace ViceCity
{
    /// <summary>
    /// The nature of NOMI City: wind that bends trees and carries things, rain with splashes, hail, snow cover, dust storm, tornado, earthquake, flood,
    /// rainbow, shooting stars and lightning. A kind of weather only sets goals; the values glide there, and the shaders read them.
    /// </summary>
    public partial class NomiCity
    {
        const WeatherType C0 = WeatherType.Clear, C1 = WeatherType.Cloudy, Lo = WeatherType.Lodos, Ra = WeatherType.Rain;
        /// <summary>What the sky does by itself: mostly calm, big disasters are rare.</summary>
        public static readonly WeatherType[] Pool = { C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C1, C1, C1, C1, C1, C1, Lo, Lo, Lo, Lo, Lo, Lo, Ra, Ra, Ra, Ra, Ra, WeatherType.Storm, WeatherType.Storm, WeatherType.Fog, WeatherType.Fog, WeatherType.Hail, WeatherType.Dust, WeatherType.Meteor, WeatherType.Meteor, WeatherType.Tornado, WeatherType.Quake, WeatherType.Flood };
        public float wind = 0.2f, hail, snow, flood, dust, twist, quake, bow, meteor, fall, power = 1f, windYaw = 38f; public Material[] fxMats; public WeatherType kind = WeatherType.Clear;
        float hailLie, phase, quakeClock, quakeNow, dark, boltAz, boltSeed, bolt, slow = 1f, orbitTimer, looseTimer, topTimer; Vector2 air; Vector3 camWas, topAt = Vector3.one * 1e6f, foot; Vector2 dir = Vector2.right;
        GameObject fx, rainGo, hailGo, splashGo, bitsGo, floodGo, twistGo; Camera topCam; RenderTexture top; AudioSource windSnd, deepSnd;
        static readonly int YagId = P("_NomiYag"), RuzId = P("_NomiWind"), AkisId = P("_NomiAkis"), KamId = P("_NomiKam"), TopId = P("_NomiTop"), TopParId = P("_NomiTopPar"), TopFarId = P("_NomiTopFar"), BoltId = P("_NomiSimsek"), SkyId = P("_NomiGokOlay"), TwistId = P("_NomiHortum");

        /// <summary>wind, hail, snow, flood, dust, tornado, quake, meteors</summary>
        static float[] Goal(WeatherType w)
        {
            switch (w)
            {
                case WeatherType.Cloudy: return new[] { 0.28f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Rain: return new[] { 0.32f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Storm: return new[] { 0.85f, 0f, 0f, 0.05f, 0f, 0f, 0f, 0f };
                case WeatherType.Fog: return new[] { 0.06f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Snow: return new[] { 0.2f, 0f, 1f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Blizzard: return new[] { 0.9f, 0f, 1f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Lodos: return new[] { 1.05f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Hail: return new[] { 0.45f, 1f, 0f, 0f, 0f, 0f, 0f, 0f };
                case WeatherType.Dust: return new[] { 1.0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f };
                case WeatherType.Tornado: return new[] { 1.2f, 0f, 0f, 0f, 0.12f, 1f, 0f, 0f };
                case WeatherType.Quake: return new[] { 0.12f, 0f, 0f, 0f, 0f, 0f, 1f, 0f };
                case WeatherType.Flood: return new[] { 0.5f, 0f, 0f, 0.42f, 0f, 0f, 0f, 0f };
                case WeatherType.Meteor: return new[] { 0.12f, 0f, 0f, 0f, 0f, 0f, 0f, 1f };
                default: return new[] { 0.18f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
            }
        }
        public void Kind(WeatherType w) { kind = w; quakeClock = 0f; if (w == WeatherType.Tornado) { Vector3 c = Eye0(); foot = c + new Vector3(-150f, 0f, 190f); foot.y = transform.position.y; } }
        Vector3 Eye0() { Camera c = Camera.main; return c != null ? c.transform.position : Spawn; }
        public void Bolt() { Camera c = Camera.main; boltAz = (c != null ? c.transform.eulerAngles.y : 0f) * Mathf.Deg2Rad + UnityEngine.Random.Range(-0.6f, 0.6f); boltSeed = UnityEngine.Random.value * 40f; bolt = 1f; if (UnityEngine.Random.value < 0.22f) dark = Mathf.Max(dark, 1.6f); }

        public void Nature(float dt, bool now)
        {
            float[] g = Goal(kind); System.Func<float, float, float, float> to = (a, b, s) => now ? b : Mathf.MoveTowards(a, b, s * dt);
            wind = to(wind, g[0], 0.09f); hail = to(hail, g[1], 0.2f); snow = to(snow, g[2], g[2] > snow ? 0.03f : 0.015f); flood = to(flood, g[3], g[3] > flood ? 0.007f : 0.010f); dust = to(dust, g[4], 0.06f); twist = to(twist, g[5], 0.12f); quake = to(quake, g[6], 1f); meteor = to(meteor, g[7], 0.2f); hailLie = to(hailLie, g[1] * 0.85f, g[1] > 0f ? 0.03f : 0.012f);
            // after a shower the sun comes out: rainbow
            WeatherSystem ws = WeatherSystem.I; float up = SunDir.y; bool wetAir = Application.isPlaying && ws != null && ws.Wet > 0.12f && ws.RainIntensity < 0.1f && (kind == WeatherType.Clear || kind == WeatherType.Lodos || kind == WeatherType.Cloudy); if (!now) bow = Mathf.MoveTowards(bow, wetAir && up > 0.03f && up < 0.66f ? 1f : 0f, dt * 0.1f);
            // air: the direction wanders a little, gusts come and go; what flies is carried by the way travelled
            float t = Application.isPlaying ? Time.time : 20f, yaw = (windYaw + 14f * (Mathf.PerlinNoise(t * 0.03f, 3.3f) - 0.5f) * 2f) * Mathf.Deg2Rad; dir = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)); float gust = 0.78f + 0.5f * Mathf.PerlinNoise(t * 0.22f, 8.1f), s0 = wind * gust; air += dir * (s0 * 9f * dt); phase += dt * (0.55f + 2.7f * s0); if (now) phase = 11.3f;
            // earthquake: a shock of a quarter of a minute, calm, an aftershock
            quakeClock += dt; float q0 = Mathf.Repeat(quakeClock, 46f); quakeNow = quake * (now ? 1f : Mathf.SmoothStep(0f, 1f, q0 / 1.5f) * (1f - Mathf.SmoothStep(0f, 1f, (q0 - 9f) / 6f)) * (quakeClock > 46f ? 0.45f : 1f));
            if (quakeNow > 0.55f && !now) dark = Mathf.Max(dark, 9f); dark = Mathf.Max(0f, dark - dt); power = dark <= 0f ? Mathf.MoveTowards(power, 1f, dt * 1.5f) : dark > 1f && dark < 8.5f && quake > 0.1f ? 0f : (Mathf.PerlinNoise(t * 17f, 0.3f) > 0.47f ? 0.85f : 0.05f); if (now) { power = 1f; dark = 0f; }
            slow = Mathf.Clamp01(1f - 1.3f * flood - 0.9f * quakeNow - 0.35f * twist - 0.25f * dust - 0.15f * snow); bolt = Mathf.MoveTowards(bolt, 0f, dt * 2.6f);
            Camera c = Camera.main; Vector3 cp = c != null ? c.transform.position : transform.position; Vector3 v = dt > 1e-4f ? (cp - camWas) / dt : Vector3.zero; camWas = cp; if (v.sqrMagnitude > 90f * 90f) v = Vector3.zero;
            float ground = transform.position.y; Shader.SetGlobalVector(YagId, new Vector4(fall, hail, snow, power)); Shader.SetGlobalVector(RuzId, new Vector4(dir.x, dir.y, s0, phase)); Shader.SetGlobalVector(AkisId, new Vector4(air.x, air.y, hailLie, dust)); Shader.SetGlobalVector(KamId, new Vector4(v.x, v.y, v.z, ground + flood)); Shader.SetGlobalVector(BoltId, new Vector4(boltAz, boltSeed, bolt * (0.6f + 0.4f * Mathf.Sin(t * 60f)), 0f)); Shader.SetGlobalVector(SkyId, new Vector4(bow, meteor, 0f, 0f));
            Parts(); if (fx == null) return; bool wetFx = fall > 0.01f && !(Application.isPlaying && WeatherSystem.PlayerIndoors);
            rainGo.SetActive(wetFx); hailGo.SetActive(hail > 0.01f); splashGo.SetActive(wetFx || hail > 0.01f); bitsGo.SetActive(s0 > 0.36f); floodGo.SetActive(flood > 0.004f); twistGo.SetActive(twist > 0.01f); floodGo.transform.position = new Vector3(transform.position.x, ground + flood, transform.position.z);
            if (twist > 0.01f) { if (now) { Vector3 fw = c != null ? c.transform.forward : Vector3.forward; fw.y = 0f; foot = cp + fw.normalized * 170f; } else { Vector3 aim = cp + Quaternion.Euler(0f, t * 4f, 0f) * new Vector3(0f, 0f, 95f) - foot; aim.y = 0f; foot += Vector3.ClampMagnitude(aim, 1f) * (7.5f * dt); } foot.y = ground; Shader.SetGlobalVector(TwistId, new Vector4(foot.x, foot.y, foot.z, twist)); twistGo.transform.position = foot + Vector3.up * 240f; twistGo.transform.localScale = new Vector3(260f, 480f, 260f); }
            if (Application.isPlaying) { Orbit(dt); Loose(dt, s0); Sounds(s0); if (quakeNow > 0.03f && CameraRig.Instance != null) CameraRig.Instance.Shake(quakeNow * 0.55f); }
        }

        // ---- meshes that follow the camera; their shaders place every particle
        static Mesh Quads(int n, int seed, int grid)
        {
            System.Random r = new System.Random(seed); int g = grid + 1, vn = g * g; Vector3[] v = new Vector3[n * vn]; Vector2[] uv = new Vector2[n * vn], q = new Vector2[n * vn]; int[] t = new int[n * grid * grid * 6]; int k = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble()); Vector2 w = new Vector2((i + 0.5f) / n, (float)r.NextDouble());
                for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) { int a = i * vn + y * g + x; v[a] = p; q[a] = w; uv[a] = new Vector2(x * 2f / grid - 1f, y * 2f / grid - 1f); if (x < grid && y < grid) { t[k++] = a; t[k++] = a + g; t[k++] = a + g + 1; t[k++] = a; t[k++] = a + g + 1; t[k++] = a + 1; } }
            }
            Mesh m = new Mesh { name = "NomiHava", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave }; m.vertices = v; m.uv = uv; m.uv2 = q; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f); m.UploadMeshData(true); return m;
        }
        Material Fm(string n) { if (fxMats != null) foreach (Material m in fxMats) if (m != null && m.name == n) return m; return null; }
        GameObject Fx(string n, Mesh m, Material mat) { GameObject g = new GameObject(n) { hideFlags = HideFlags.DontSave, layer = PlantLayer }; g.transform.SetParent(fx.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; g.SetActive(false); return g; }
        void Parts()
        {
            if (fx != null || Fm("Yagis") == null) return; fx = new GameObject("NomiHava") { hideFlags = HideFlags.DontSave }; fx.transform.position = transform.position;
            Mesh drops = Quads(9000, 24, 1); rainGo = Fx("yagmur", drops, Fm("Yagis")); hailGo = Fx("dolu", drops, Fm("Dolu")); splashGo = Fx("sicrama", Quads(3200, 7, 1), Fm("Sicrama")); bitsGo = Fx("ucusan", Quads(620, 3, 3), Fm("Ucusan"));
            Mesh pl = new Mesh { name = "su", hideFlags = HideFlags.HideAndDontSave }; pl.vertices = new[] { new Vector3(-700f, 0f, -700f), new Vector3(-700f, 0f, 700f), new Vector3(700f, 0f, 700f), new Vector3(700f, 0f, -700f) }; pl.triangles = new[] { 0, 1, 2, 0, 2, 3 }; pl.RecalculateBounds(); floodGo = Fx("sel", pl, Fm("Sel"));
            Mesh bx = new Mesh { name = "kutu", hideFlags = HideFlags.HideAndDontSave }; Vector3[] v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f); bx.vertices = v; bx.triangles = new[] { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 }; bx.RecalculateBounds(); twistGo = Fx("hortum", bx, Fm("Hortum"));
        }
        void CloseNature()
        {
            foreach (Lift l in lifted) if (l.t != null) l.t.SetPositionAndRotation(l.p, l.r); lifted.Clear(); foreach (Rigidbody b in loose) if (b != null) Kill(b.gameObject); loose.Clear();
            if (fx != null) Kill(fx); fx = null; if (topCam != null) Kill(topCam.gameObject); if (top != null) { top.Release(); Kill(top); top = null; } if (windSnd != null) Kill(windSnd.gameObject); Shader.SetGlobalVector(TopFarId, Vector4.zero); Shader.SetGlobalVector(YagId, new Vector4(0f, 0f, 0f, 1f));
        }

        /// <summary>A picture of the heights around the camera: rain stops at awnings, splashes sit on cars, ground below a roof stays dry.</summary>
        public void HeightMap(Vector3 eye, float dt)
        {
            bool need = fall > 0.01f || hail > 0.01f || rain > 0.02f || wind > 0.36f; topTimer -= dt; if (!need) { if (topAt.x < 1e5f) { topAt = Vector3.one * 1e6f; Shader.SetGlobalVector(TopFarId, Vector4.zero); } return; }
            float mv = (eye - topAt).sqrMagnitude; if (mv < 36f && topTimer > 0f && dt > 0f) return; topTimer = 0.8f; topAt = eye; const float size = 72f, near = 0.5f, range = 140f; float y = Mathf.Max(eye.y + 25f, transform.position.y + 45f);
            if (top == null) { top = new RenderTexture(768, 768, 32, RenderTextureFormat.Depth) { name = "NomiTop", filterMode = FilterMode.Point }; top.Create(); }
            if (topCam == null) { GameObject g = new GameObject("NomiTopCam") { hideFlags = HideFlags.HideAndDontSave }; topCam = g.AddComponent<Camera>(); topCam.enabled = false; topCam.orthographic = true; topCam.orthographicSize = size * 0.5f; topCam.aspect = 1f; topCam.nearClipPlane = near; topCam.farClipPlane = near + range; topCam.allowMSAA = false; topCam.clearFlags = CameraClearFlags.SolidColor; topCam.cullingMask = ~((1 << PlantLayer) | (1 << 5) | (1 << Pedestrian.PedestrianLayer)); UnityEngine.Rendering.Universal.UniversalAdditionalCameraData d = g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); d.renderShadows = false; d.renderPostProcessing = false; d.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off; d.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off; }
            float tx = size / 768f; Vector3 at = new Vector3(Mathf.Round(eye.x / tx) * tx, y, Mathf.Round(eye.z / tx) * tx); topCam.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f)); topCam.targetTexture = top; float lb = QualitySettings.lodBias; Fog(false); topCam.Render(); Fog(true); QualitySettings.lodBias = lb;
            Shader.SetGlobalTexture(TopId, top); Shader.SetGlobalVector(TopParId, new Vector4(at.x, at.z, 1f / size, y)); Shader.SetGlobalVector(TopFarId, new Vector4(near, range, 1f, 0f));
        }

        // ---- the tornado picks up parked cars and lets them go round
        class Lift { public Transform t; public Vector3 p; public Quaternion r; public float a, h, rad, age; public Vector3 spin; } readonly System.Collections.Generic.List<Lift> lifted = new System.Collections.Generic.List<Lift>();
        void Orbit(float dt)
        {
            if (twist < 0.3f && lifted.Count == 0) return; orbitTimer -= dt;
            if (twist > 0.6f && orbitTimer <= 0f && lifted.Count < 9) { orbitTimer = 0.6f; foreach (Transform t in parked) { if (t == null || !t.gameObject.activeSelf || lifted.Exists(l => l.t == t)) continue; Vector3 o = t.position - foot; o.y = 0f; if (o.sqrMagnitude > 26f * 26f) continue; lifted.Add(new Lift { t = t, p = t.position, r = t.rotation, a = Mathf.Atan2(o.z, o.x), rad = Mathf.Max(6f, o.magnitude), spin = new Vector3(UnityEngine.Random.Range(-90f, 90f), UnityEngine.Random.Range(60f, 170f), UnityEngine.Random.Range(-60f, 60f)) }); break; } }
            for (int i = lifted.Count - 1; i >= 0; i--)
            {
                Lift l = lifted[i]; if (l.t == null) { lifted.RemoveAt(i); continue; } l.age += dt; l.a += dt * 1.9f; l.h = Mathf.Min(l.h + dt * 5.5f, 42f); l.rad = Mathf.MoveTowards(l.rad, 11f + l.h * 0.35f, dt * 4f); l.t.position = foot + new Vector3(Mathf.Cos(l.a) * l.rad, l.h + Mathf.Sin(l.age * 1.7f) * 2f, Mathf.Sin(l.a) * l.rad); l.t.Rotate(l.spin * dt, Space.Self);
                if (twist < 0.25f || l.age > 26f) { l.t.SetPositionAndRotation(l.p, l.r); lifted.RemoveAt(i); }
            }
            foreach (Vehicle v in Vehicle.All) { if (v == null) continue; Vector3 o = v.transform.position - foot; o.y = 0f; float d = o.magnitude; if (d > 60f || d < 0.5f) continue; Rigidbody b = v.GetComponent<Rigidbody>(); if (b != null && !b.isKinematic) b.AddForce((-o / d * 9f + new Vector3(-o.z, 0f, o.x) / d * 13f + Vector3.up * 11f * Mathf.Clamp01(1.4f - d / 32f)) * twist * Mathf.Clamp01(1.5f - d / 40f), ForceMode.Acceleration); }
        }

        // ---- real light objects (boxes, chairs, umbrellas ...) that the wind rolls down the street
        readonly System.Collections.Generic.List<Rigidbody> loose = new System.Collections.Generic.List<Rigidbody>();
        void Loose(float dt, float s)
        {
            if (s < 0.5f && loose.Count == 0) return; Vector3 me = Eye0(), w = new Vector3(dir.x, 0f, dir.y); looseTimer -= dt;
            if (s > 0.62f && looseTimer <= 0f && loose.Count < 16)
            {
                looseTimer = 0.35f; Transform src = transform.Find("Ucan"); Vector3 p = me - w * UnityEngine.Random.Range(6f, 34f) + new Vector3(-w.z, 0f, w.x) * UnityEngine.Random.Range(-16f, 16f); p.y = transform.position.y + 6f; RaycastHit h;
                if (src != null && src.childCount > 0 && Physics.Raycast(p, Vector3.down, out h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore) && h.point.y < transform.position.y + 0.5f && h.normal.y > 0.9f)
                {
                    GameObject g = Instantiate(src.GetChild(UnityEngine.Random.Range(0, src.childCount)).gameObject, h.point + Vector3.up * 0.4f, UnityEngine.Random.rotation, transform); g.SetActive(true); g.name = "ucan"; Rigidbody b = g.AddComponent<Rigidbody>(); b.mass = 0.8f; b.linearDamping = 0.25f; b.angularDamping = 0.3f; b.linearVelocity = w * 3f; loose.Add(b);
                }
            }
            for (int i = loose.Count - 1; i >= 0; i--)
            {
                Rigidbody b = loose[i]; if (b == null) { loose.RemoveAt(i); continue; } Vector3 d = b.position - me; if (d.sqrMagnitude > 62f * 62f || b.position.y < transform.position.y - 3f || s < 0.3f && d.sqrMagnitude > 30f * 30f) { Destroy(b.gameObject); loose.RemoveAt(i); continue; }
                float gu = s * (0.55f + 0.9f * Mathf.PerlinNoise(b.position.x * 0.08f + Time.time * 0.5f, b.position.z * 0.08f)); Vector3 rel = w * (gu * 13f) - b.linearVelocity; rel.y *= 0.2f; b.AddForce(rel * Mathf.Min(rel.magnitude, 12f) * 0.085f + Vector3.up * (gu > 0.95f ? 7.5f : 1.5f) * gu, ForceMode.Acceleration); b.AddTorque(new Vector3(w.z, 0.2f, -w.x) * gu * 2.2f, ForceMode.Acceleration);
            }
        }

        // ---- sound: wind (whistling noise) and the deep rumble of quake and tornado, both made here
        static AudioClip Noise(string n, float cut, float whistle, int seed)
        {
            const int rate = 22050, len = rate * 6; float[] d = new float[len]; System.Random r = new System.Random(seed); float a = 0f, b = 0f, c = 0f;
            for (int i = 0; i < len; i++) { float x = (float)r.NextDouble() * 2f - 1f, k = i / (float)len * Mathf.PI * 2f, f = cut * (1f + 0.45f * Mathf.Sin(k * 2f) + 0.25f * Mathf.Sin(k * 5f)); a += (x - a) * f; b += (a - b) * f; c += (b - c) * f * 0.5f; d[i] = (b * 3f + (b - c) * whistle) * (0.75f + 0.25f * Mathf.Sin(k * 3f)); }
            float m = 1e-4f; for (int i = 0; i < len; i++) m = Mathf.Max(m, Mathf.Abs(d[i])); int fade = rate / 3; for (int i = 0; i < len; i++) d[i] *= 0.9f / m; for (int i = 0; i < fade; i++) d[i] = Mathf.Lerp(d[len - fade + i], d[i], i / (float)fade); AudioClip cl = AudioClip.Create(n, len - fade, 1, rate, false); float[] e = new float[len - fade]; System.Array.Copy(d, e, e.Length); cl.SetData(e, 0); return cl;
        }
        void Sounds(float s)
        {
            if (windSnd == null) { GameObject g = new GameObject("NomiSes"); g.transform.SetParent(transform, false); windSnd = g.AddComponent<AudioSource>(); deepSnd = g.AddComponent<AudioSource>(); foreach (AudioSource q in new[] { windSnd, deepSnd }) { q.loop = true; q.spatialBlend = 0f; q.volume = 0f; } windSnd.clip = Noise("ruzgar", 0.10f, 5f, 5); deepSnd.clip = Noise("ugultu", 0.012f, 0f, 9); windSnd.Play(); deepSnd.Play(); }
            float v = GameSettings.SfxVolume * (WeatherSystem.PlayerIndoors ? 0.25f : 1f), dd = twist > 0.01f ? Mathf.Clamp01(1.3f - (Eye0() - foot).magnitude / 220f) * twist : 0f; windSnd.volume = Mathf.Lerp(windSnd.volume, Mathf.Clamp01((s - 0.12f) * 0.62f) * v, 0.06f); windSnd.pitch = 0.75f + 0.42f * s; deepSnd.volume = Mathf.Lerp(deepSnd.volume, Mathf.Max(quakeNow, dd) * 0.9f * v, 0.08f);
        }
    }
}
