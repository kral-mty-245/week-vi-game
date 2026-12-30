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
                if (TimeOfDay >= 24f) { TimeOfDay -= 24f; GameManager.I.Day++; }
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
            RenderSettings.fogDensity = (0.00055f + NightAmount * 0.00115f) * weatherFog; if (SmartBoard.On) RenderSettings.fogDensity = Mathf.Max(RenderSettings.fogDensity, SmartBoard.Fog);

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
        public float SnowCover { get { return snowCover; } }
        /// <summary>Winter mode (default on, December): no rain or sun, snow sometimes falls, the city is white.</summary>
        static int noWinterQA = -1, winterOn = -1, icyOn = -1;   // kept here: PlayerPrefs reads the registry, and every walker and wheel asks each frame
        public static bool Winter { get { if (noWinterQA < 0) noWinterQA = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNoWinter") >= 0 ? 1 : 0; if (winterOn < 0) winterOn = PlayerPrefs.GetInt("vcWinter", 1); return !NomiCity.On && noWinterQA == 0 && winterOn == 1; } set { winterOn = value ? 1 : 0; PlayerPrefs.SetInt("vcWinter", value ? 1 : 0); PlayerPrefs.Save(); if (I != null) I.lastSlot = -1; } }
        /// <summary>Winter roads are slippery unless this is switched off in the cheats.</summary>
        public static bool IcyRoads { get { if (icyOn < 0) icyOn = PlayerPrefs.GetInt("vcIcy", 1); return icyOn == 1; } set { icyOn = value ? 1 : 0; PlayerPrefs.SetInt("vcIcy", value ? 1 : 0); PlayerPrefs.Save(); } }
        /// <summary>0..1 grip loss from packed snow (0 when winter or icy roads are off).</summary>
        public float Icy { get { return Winter && IcyRoads && !FilmSet.Active ? snowCover : 0f; } }
        public static bool PlayerIndoors { get { return (InteriorManager.I != null && InteriorManager.I.Inside) || BigBuildingZones.PlayerInside || MosqueLife.PlayerInside; } }
        private float wet;
        private long lastSlot = -1;
        private bool manualOverride;
        /// <summary>0 = dry, 1 = soaked; roads lose grip while wet.</summary>
        public float Wet { get { return wet; } }
        /// <summary>Admin / cheats: hold this weather until the next slot.</summary>
        public void Again() { lastSlot = -1; }
        static double Clock { get { return (System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalSeconds; } }
        public static long Slot { get { return (long)Clock / 240L; } }
        static uint Pick(long slot) { uint h = (uint)(slot * 2654435761L) ^ 0x9E3779B9u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return h; }
        /// <summary>NOMI City: the weather of the next slot and the seconds until then.</summary>
        /// <summary>7.10, the forecast: the weather k slots ahead, now and then wrong (the same mistake for everybody who looks).</summary>
        public WeatherType NomiAhead(int k, out float seconds) { double c = Clock; long s = (long)c / 240L; seconds = (float)((s + k) * 240L - c); WeatherType[] pool = NomiCity.Lite ? NomiCity.LitePool : NomiCity.Pool; uint h = Pick(s + k); return pool[(Pick(s + k + 77777L) % 6u == 0u ? h / 7u + 1u : h) % (uint)pool.Length]; }
        public WeatherType NextNomi(out float seconds) { double c = Clock; long s = (long)c / 240L; seconds = (float)((s + 1) * 240L - c); WeatherType[] pool = NomiCity.Lite ? NomiCity.LitePool : NomiCity.Pool; return pool[Pick(s + 1) % (uint)pool.Length]; }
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
            bool shut = PlayerIndoors && !BigHome.In; float dt = Time.deltaTime, want = shut ? 0f : SnowFall; amount = shut ? 0f : Mathf.MoveTowards(amount, want, dt * 0.35f);
            if (amount <= 0.001f || GameManager.I == null || GameManager.I.Player == null) return;
            CameraRig rig = CameraRig.Instance; Camera cam = rig != null && rig.Cam != null && rig.Cam.isActiveAndEnabled ? rig.Cam : Camera.main; if (cam == null) return;
            Vector3 c = cam.transform.position;
            if (dt > 0.0001f) { Vector3 v = (c - lastCam) / dt; camVel = v.sqrMagnitude > 160f * 160f ? Vector3.zero : Vector3.Lerp(camVel, v, 0.35f); lastCam = c; }
            // under a roof (a bus stop, the ferry cabin, the car) the snow keeps its distance
            if (Time.unscaledTime > nextRoof) { nextRoof = Time.unscaledTime + 0.2f; roofed = Physics.Raycast(c, Vector3.up, 14f, OpenSky, QueryTriggerInteraction.Ignore); }
            cover = Mathf.MoveTowards(cover, BigHome.In ? 0.7f : roofed ? 8f : GameManager.I.Player.CurrentVehicle != null ? 2.2f : 0.7f, Time.unscaledDeltaTime * 12f);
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
                if (NomiCity.On) pool = NomiCity.Lite ? NomiCity.LitePool : NomiCity.Pool;
                uint h = Pick(slot);
                if (FilmSet.Active) SetWeather(Winter ? WeatherType.Snow : WeatherType.Clear); else if (!manualOverride) SetWeather(pool[h % (uint)pool.Length]);
                manualOverride = false;
            }

            if (rain != null)
            {
                Vector3 center = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position : Vector3.zero;
                rain.transform.position = new Vector3(center.x, 22f, center.z);
                var emission = rain.emission;
                // inside a shop / home the rain stays outside (interiors are rooms built far from the city)
                float ri = indoors || NomiCity.On && !NomiCity.Lite ? 0f : RainIntensity;   // NOMI City draws its own rain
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
        public UnityEngine.Rendering.Volume volume; public Vector4[] lamps; /* w = strength: 1 street lamp, 8 mast of the port */ public Renderer[] crowd;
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
            n.noise = n.sky.GetTexture("_NomiNoise") as Texture2D; n.dirt = n.sky.GetTexture("_Kir") as Texture2D; n.detail = n.sky.GetTexture("_Detay") as Texture2D; n.vis = n.sky.GetTexture("_Acik") as Texture3D; if (n.sky.HasProperty("_AcikMin")) { n.visMin = n.sky.GetVector("_AcikMin"); n.visSize = n.sky.GetVector("_AcikBoy"); }
            Transform gs = root.transform.Find("Gunes"); DayNightCycle dc = Application.isPlaying && GameManager.I != null ? GameManager.I.DayNight : null; if (dc != null && dc.Sun != null) { n.sun = dc.Sun; if (gs != null) gs.gameObject.SetActive(false); } else n.sun = gs.GetComponent<Light>(); n.volume = root.transform.Find("Efekt").GetComponent<UnityEngine.Rendering.Volume>();
            System.Collections.Generic.List<Vector4> l = new System.Collections.Generic.List<Vector4>(); System.Func<Vector3, float, Vector4> lp = (v, w) => { v = root.transform.InverseTransformPoint(v); return new Vector4(v.x, v.y, v.z, w); }; System.Collections.Generic.List<Renderer> c = new System.Collections.Generic.List<Renderer>();
            foreach (Transform g in root.transform) foreach (Transform t in g)
            {
                if (g.name == "Depo" || g.name == "Sahne") break;
                if (t.name == "lamba") l.Add(lp(t.TransformPoint(new Vector3(0f, 8.8f, 2.5f)), t.localScale.x < 0.8f ? 0.35f : 1f)); else if (t.name == "fener") l.Add(lp(t.position + Vector3.up * 3.6f, 1f)); else if (t.name == "ls_direk") l.Add(lp(t.position + Vector3.up * 27.5f, 8f));
                if (g.name == "Sokak" || g.name == "Doga" || g.name == "Uzak") c.AddRange(t.GetComponentsInChildren<Renderer>());
            }
            if (n.cells.Count == 0) n.OpenDecor(l); else foreach (Vector4 w in n.lamps) if (!l.Contains(w)) l.Add(w); n.lamps = l.ToArray(); n.crowd = c.ToArray(); n.skyKey = -99f; n.Apply(); return n;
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
                sun.transform.rotation = Quaternion.LookRotation(-(dir.y < 0.19f ? new Vector3(dir.x, 0.19f, dir.z).normalized : dir)); float mx = Mathf.Max(0.0001f, Mathf.Max(key.x, Mathf.Max(key.y, key.z))); sun.useColorTemperature = false; sun.color = C(key / mx).gamma; sun.intensity = mx; sun.shadows = noShade ? LightShadows.None : LightShadows.Soft; sun.shadowStrength = 1f; RenderSettings.sun = sun;
            }
            // light from the sky, looked up in a few directions
            Vector3 u = Vector3.zero, h = Vector3.zero; for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; Vector3 q = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); u += Air(q * 0.5f + Vector3.up * 0.86f, s) / 6f; h += Air(q * 0.94f + Vector3.up * 0.34f, s) / 6f; }
            Vector3 glow = new Vector3(0.050f, 0.036f, 0.030f) * Night, ms = new Vector3(0.0045f, 0.0065f, 0.012f) * Night; float over = cloud * cloud, sc = 2.3f; Vector3 dull = Vector3.one * (0.9f * Mathf.Max(0f, up + 0.05f) * over);
            u = u * sc + dull + ms * 2f + glow * 0.4f; h = h * sc + dull * 0.8f + ms + glow; Vector3 g = Vector3.Scale(key * Mathf.Max(0f, dir.y) + u * 0.9f, new Vector3(0.13f, 0.12f, 0.105f)) + glow * 0.5f;
            float gloom = 1f - 0.52f * Mathf.Clamp01(twist) - 0.15f * Mathf.Clamp01(hail); u *= gloom; h *= gloom; g *= gloom; key *= gloom;
            if (Lite) { float lum = (key.x + key.y + key.z) / 3f * Mathf.Max(dir.y, 0.25f) + (u.x + u.y + u.z) / 3f, E = Mathf.Clamp(Mathf.Lerp(2.5f, 0.42f, Night) / Mathf.Max(0.001f, lum), 0.15f, 9f); key *= E * 1.75f; u *= E * 0.85f; h *= E * Mathf.Lerp(0.80f, 0.42f, Night); g *= E * 0.8f; if (sun != null) { sun.intensity = Mathf.Max(0.0001f, Mathf.Max(key.x, Mathf.Max(key.y, key.z))); } if (volume != null) volume.enabled = false; }
            Vector3 fg = Vector3.Lerp(h * 0.62f, Vector3.one * Vector3.Dot(h, Vector3.one) * 0.20f, 0.35f * over + 0.2f * fog); float dens = Mathf.Lerp(0.00034f, 0.011f, Mathf.Pow(fog, 2.2f)) + rain * 0.0009f + dust * 0.0075f + flood * 0.001f; if (dust > 0.01f) fg = Vector3.Lerp(fg, new Vector3(0.78f, 0.55f, 0.33f) * Vector3.Dot(h, Vector3.one) * 0.36f, Mathf.Clamp01(dust * 1.1f));
            if (Lite && Camera.main != null) dens = Mathf.Max(dens, 1.9f / Mathf.Max(200f, Camera.main.farClipPlane));
            Shader.SetGlobalVector("_NomiSunCol", key); Shader.SetGlobalVector("_NomiSunDir", dir); Shader.SetGlobalVector("_NomiTrueSun", s); Shader.SetGlobalVector("_NomiMoon", moon); Shader.SetGlobalVector("_NomiAmbUp", u); Shader.SetGlobalVector("_NomiAmbSide", h * 0.72f + g * 0.28f); Shader.SetGlobalVector("_NomiAmbDown", g);
            Shader.SetGlobalVector("_NomiFogCol", fg); Shader.SetGlobalVector("_NomiFogPar", new Vector4(dens, Mathf.Lerp(0.0024f, 0.012f, fog), transform.position.y, 1f)); Shader.SetGlobalVector(WetId, new Vector4(Mathf.Clamp01(rain * 1.6f), rain, Night, hour));
            if (noise != null) Shader.SetGlobalTexture("_NomiNoise", noise); if (dirt != null) Shader.SetGlobalTexture("_NomiDirt", dirt); if (detail != null) Shader.SetGlobalTexture("_NomiDetail", detail);
            if (vis != null) { Shader.SetGlobalTexture("_NomiVis", vis); Vector3 m = transform.position + visMin; Shader.SetGlobalVector("_NomiVisMin", new Vector4(m.x, m.y, m.z, 1f)); Shader.SetGlobalVector("_NomiVisInv", new Vector4(1f / visSize.x, 1f / visSize.y, 1f / visSize.z, 0f)); } else Shader.SetGlobalVector("_NomiVisMin", Vector4.zero);
            if (sky != null) { sky.SetFloat("_Cloud", cloud); RenderSettings.skybox = sky; }
            RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight; RenderSettings.ambientSkyColor = C(u); RenderSettings.ambientEquatorColor = C(h * 0.8f); RenderSettings.ambientGroundColor = C(g); Fog(true);
            UnityEngine.Rendering.Universal.ColorAdjustments ca; if (volume != null && volume.sharedProfile != null && volume.sharedProfile.TryGet(out ca)) { ca.postExposure.overrideState = true; ca.postExposure.value = eye + exposureShift; }
            float k = hour * 10f + cloud * 100f + rain * 1000f + fog * 7f; if (!Lite && Mathf.Abs(k - skyKey) > 0.8f) { skyKey = k; Cube(ref skyCube, "NomiSky"); Render(skyCube, transform.position + Vector3.up * 30f, 0, 63); Shader.SetGlobalTexture("_NomiSky", skyCube); if (cityCube == null) Shader.SetGlobalTexture("_NomiCube", skyCube); }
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
            cubeCam.transform.position = at; cubeCam.cullingMask = mask; cubeCam.clearFlags = CameraClearFlags.Skybox; Fog(false); float lb = QualitySettings.lodBias; QualitySettings.lodBias = lb * 0.4f; cubeCam.RenderToCubemap(t, faces); QualitySettings.lodBias = lb; Fog(true); t.GenerateMips();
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
        /// <summary>Phones and Linux (smart boards): simple light, no mirror pictures, no volumetric fog, no particle storms.</summary>
        public static bool Lite { get { return GInput.Light && !Ultra; } }
        /// <summary>7.5.1: strong phones may draw the city with the materials of the PC (GRAFİK AYARLARI, "NOMI City görüntüsü"). Decided when the city opens.</summary>
        public static bool Ultra;
        /// <summary>The APK carries a second renderer (forward+, fog) for it; without Vulkan the big materials do not exist.</summary>
        public static bool CanUltra
        {
            get
            {
                UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset a = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                return GInput.Mobile && !GInput.Linux && a != null && a.rendererDataList.Length > 1 && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Vulkan && SystemInfo.graphicsShaderLevel >= 45 && SystemInfo.systemMemorySize > 5300;
            }
        }
        const string TryKey = "wk_nomi_ultra_try";
        static readonly System.Collections.Generic.Dictionary<Material, Shader> heavy = new System.Collections.Generic.Dictionary<Material, Shader>();
        static void ChooseLook()
        {
            Ultra = CanUltra && (GraphicsOptions.NomiLook.Index == 1 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNomiUltra") >= 0);
            if (Ultra && PlayerPrefs.GetInt(TryKey, 0) == 1) { Ultra = false; GraphicsOptions.NomiLook.Index = 0; PlayerPrefs.DeleteKey(TryKey); PlayerPrefs.Save(); Debug.LogWarning("[Nomi] ultra gecen sefer yarida kaldi, hafif"); fell = true; }   // it died there last time
            if (!Ultra) return; PlayerPrefs.SetInt(TryKey, 1); PlayerPrefs.Save(); Near3 = 60f;
            foreach (System.Collections.Generic.KeyValuePair<Material, Shader> e in heavy) if (e.Key != null) { bool inst = e.Key.enableInstancing; e.Key.shader = e.Value; e.Key.renderQueue = -1; e.Key.enableInstancing = inst; } heavy.Clear();
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset a = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            foreach (UnityEngine.Rendering.Universal.ScriptableRendererData d in a.rendererDataList) if (d != null) foreach (UnityEngine.Rendering.Universal.ScriptableRendererFeature f in d.rendererFeatures) if (f != null && f.name.Contains("Occlusion")) f.SetActive(false);
            Debug.Log("[Nomi] ultra (telefon): " + SystemInfo.graphicsDeviceName);
        }
        static bool fell;
        System.Collections.IEnumerator UltraHeld() { yield return new WaitForSecondsRealtime(25f); PlayerPrefs.DeleteKey(TryKey); PlayerPrefs.Save(); }
        void OnApplicationQuit() { if (Ultra) { PlayerPrefs.DeleteKey(TryKey); PlayerPrefs.Save(); } }   // closed in the normal way: no crash
        void OnApplicationPause(bool p) { if (p && Ultra) { PlayerPrefs.DeleteKey(TryKey); PlayerPrefs.Save(); } }   // sent to the background: closing it there is no crash
        public static bool Available { get { return (!Application.isMobilePlatform || SystemInfo.systemMemorySize > 3300) && Application.CanStreamedLevelBeLoaded(SceneName); } }
        public static Vector3 Spawn { get { return Offset + new Vector3(14.8f, 0.35f, 31f); } }
        public const float SpawnYaw = 180f;
        public static string Zone(Vector3 p)
        {
            p -= Offset; string n = North(-p.x, -p.z); if (n != null) return n + " · NOMI CITY"; if (p.x < -262f && p.z > 640f) n = Coast(p); else if (p.z > 630f) n = p.z > 648f && (p.x < -84f && !(p.z > 1104f && p.x > -226f) || p.x > 546f || p.z > 1122f) ? "SİS KÖRFEZİ" : p.x < -84f ? p.z > 1100f ? "SİS DÜDÜĞÜ FENERİ" : "KÖRFEZ KORDONU" : p.z < 735f ? "ANTREPOLAR · SİSLİ LİMAN" : p.x < 26f ? "BALIKÇI RIHTIMI · SİSLİ LİMAN" : "KONTEYNER TERMİNALİ · SİSLİ LİMAN";
            else return Street(p); return n + " · NOMI CITY";
        }

        /// <summary>The materials of the city are drawn with the phone shaders (Resources/Fx/NomiHafif*). The full ones only exist for Windows.</summary>
        static void Lighten()
        {
            System.Collections.Generic.Dictionary<string, Shader> map = new System.Collections.Generic.Dictionary<string, Shader>(); int n = 0; Near3 = SmartBoard.On ? 30f : 50f;
            foreach (string k in new[] { "Yuzey", "Yaprak", "Leke", "Cam", "CamSeffaf", "Deniz", "Gok" }) map["NOMI/" + k] = Resources.Load<Shader>("Fx/NomiHafif" + k); map["NOMI/Arac"] = Resources.Load<Shader>("CarBody");
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) { Shader s; if (m.shader == null || !map.TryGetValue(m.shader.name, out s)) continue; if (s == null || !s.isSupported) { Debug.LogWarning("[Nomi] hafif shader yok: " + m.shader.name); continue; } bool inst = m.enableInstancing; if (!GInput.Linux) heavy[m] = m.shader; m.shader = s; m.renderQueue = -1; m.enableInstancing = inst; n++; }
            Debug.Log("[Nomi] hafif: " + n + " malzeme");
        }

        public static System.Collections.IEnumerator Enter()
        {
            On = true; UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName);
            if (!s.isLoaded) { AsyncOperation op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(SceneName, UnityEngine.SceneManagement.LoadSceneMode.Additive); while (!op.isDone) yield return null; s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName); }
            ChooseLook(); if (Lite) { yield return LaLook.LoadLight(); if (LaLook.Models != null && !CanUltra) { Transform full = s.GetRootGameObjects()[0].transform.Find("Insanlar"); if (full != null) { Destroy(full.gameObject); yield return null; yield return Resources.UnloadUnusedAssets(); } } Lighten(); } if (SmartBoard.On) SmartBoard.Lighten(); if (GInput.Light) DeviceProfile.Apply(GameSettings.Quality); NomiCity n = Attach(s.GetRootGameObjects()[0]); n.Outside(); n.Traffic(); n.OpenHarbour(); NomiNorth.Attach(n); NomiAir.Attach(n); n.transit = new Transit(n); NomiPlus.Attach(n); CarModels.Relook();
            if (SmartBoard.On) yield return n.StartCoroutine(SmartBoard.MergeNomi(n.transform));
            if (WeatherSystem.I != null) { WeatherSystem.I.Again(); WeatherSystem.I.Force(WeatherType.Clear); }
            Debug.Log("[Nomi] acildi, lamba " + n.lamps.Length + ", araba " + n.movers.Count + " hareketli, " + n.parked.Count + " park");
        }
        public void Ready() { if (Ultra) StartCoroutine(UltraHeld()); if (fell) { fell = false; if (GameManager.I != null && GameManager.I.Hud != null) GameManager.I.Hud.Notify("Ultra bu telefona ağır geldi, NOMI City HAFİF görüntüyle açıldı.", Color.white); } NomiInsan.UpgradeAll(); GameManager g = GameManager.I; if (g != null && g.City != null) g.City.RenderMapFor(new Vector2(Offset.x, Offset.z - 330f), 1660f); foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-vcNomiTur=")) StartCoroutine(Tour(a.Substring(11))); }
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
                System.Collections.Generic.List<float> ms = new System.Collections.Generic.List<float>(); float t = 0f, tp = 0f; bool ride = q[0].StartsWith("suru"); rideLane = null; while (t < (ride ? 14f : 3f)) { yield return null; float d = Time.unscaledDeltaTime; t += d; ms.Add(d); if (ride) { Ride(cam, d); if (t > tp) { tp = t + 0.5f; Vector3 pp = cam.transform.position; pp.y = 0.4f; g.Player.Teleport(pp, 0f); } } } ms.Sort(); int bad = Mathf.Max(1, ms.Count / 100); float w = 0f; for (int i = 0; i < bad; i++) w += ms[ms.Count - 1 - i];
                { NomiCity nc = FindAnyObjectByType<NomiCity>(); if (nc != null) Debug.Log("[NOMI] tur trafik " + q[0] + " " + nc.TrafficState(cam.transform.position)); }
                Debug.Log(string.Format(ci, "[NOMI] tur {0} fps {1:0} en-kotu-yuzde1 {2:0} {3}x{4} olcek {5:0.00} yaya {6} poz {7:0.00}", q[0], ms.Count / t, bad / w, Screen.width, Screen.height, ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).renderScale, ViceCityBootstrap.I.Npcs.pedestrians.Count, eye));
                ScreenCapture.CaptureScreenshot(dir + "/" + q[0] + ".png"); yield return new WaitForSecondsRealtime(0.5f);
                if (q[0].StartsWith("olc")) yield return Weigh(q[0]);
                if (play) { CharacterRig ar = g.Player.Avatar; Debug.Log("[NOMI] tur el " + q[0] + " nisan=" + ar.anim.Aiming + " hareket=" + ar.anim.CurrentGesture + " " + (ar.Cube != null ? ar.Cube.Now : "-") + " elL=" + ar.transform.InverseTransformPoint(ar.elbowL.position) + " elR=" + ar.transform.InverseTransformPoint(ar.elbowR.position));  Vehicle cv = g.Player.CurrentVehicle; if (cv != null && cv.body != null) { string o = ""; foreach (Renderer r in ar.GetComponentsInChildren<Renderer>()) if (r.enabled) o += " " + r.name + " " + cv.body.Car.InverseTransformPoint(r.bounds.center).ToString("0.00") + "+-" + r.bounds.extents.ToString("0.00"); Debug.Log("[NOMI] tur koltuk=" + cv.body.Car.InverseTransformPoint(cv.body.Seat).ToString("0.00") + " kok=" + cv.body.Car.InverseTransformPoint(ar.transform.position).ToString("0.00") + " olcek=" + ar.transform.lossyScale.y + o); } }
                if (q[0].StartsWith("oyun_tirman"))
                {
                    // swim straight ahead into the quay and climb out
                    Vector3 on = cam.transform.forward; on.y = 0f; on.Normalize(); g.Player.Teleport(new Vector3(cam.transform.position.x, Sea - 0.9f, cam.transform.position.z) + on * 3f, Mathf.Atan2(on.x, on.z) * Mathf.Rad2Deg); Vector3 lo = Quaternion.Inverse(Quaternion.Euler(0f, rig != null ? rig.Yaw : 0f, 0f)) * on; string ys = "";
                    for (int s = 0; s < 8; s++) { float u = 0f; while (u < 0.5f) { GInput.Stick = new Vector2(lo.x, lo.z); yield return null; u += Time.unscaledDeltaTime; } ys += " " + g.Player.transform.position.y.ToString("0.00", ci) + (g.Player.IsSwimming ? "y" : "k"); if (s == 1 || s == 7) ScreenCapture.CaptureScreenshot(dir + "/" + q[0] + s + ".png"); }
                    GInput.Stick = Vector2.zero; yield return new WaitForSecondsRealtime(0.4f); Debug.Log("[NOMI] tur tirmandi (y=yuzuyor k=karada):" + ys);
                }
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
            if (!On) return; On = false; if (Ultra) { PlayerPrefs.DeleteKey(TryKey); PlayerPrefs.Save(); } Ultra = false; if (GInput.Light) DeviceProfile.Apply(GameSettings.Quality); CarModels.Relook(); GameManager g = GameManager.I; if (g != null && g.City != null) g.City.RenderMapFor(CityGenerator.MapCenter, CityGenerator.MapHalfExtent);
            if (g != null && g.DayNight != null) { RenderSettings.skybox = g.DayNight.Sky; RenderSettings.fog = true; g.DayNight.Apply(); } if (WeatherSystem.I != null) WeatherSystem.I.Again();
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneByName(SceneName); if (s.isLoaded) UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s);
        }
        /// <summary>Called by the game's clock (10 times a second).</summary>
        public void Drive(float time, float flash)
        {
            if (hold) { Apply(); return; }
            hour = time; WeatherSystem w = WeatherSystem.I; if (w != null) { float k = Time.unscaledDeltaTime * 0.6f + 0.02f; cloud = Mathf.MoveTowards(cloud, Mathf.Clamp01(w.CloudAmount + 0.08f), k); fog = Mathf.MoveTowards(fog, Mathf.Max(0.10f + 0.75f * Mathf.InverseLerp(0.7f, 4.5f, w.FogMultiplier), HarbourFog()), k); rain = Mathf.MoveTowards(rain, Mathf.Max(w.RainIntensity, w.Wet * 0.6f), k); fall = Mathf.MoveTowards(fall, w.RainIntensity, k); if (w.Current != kind) Kind(w.Current); }
            exposureShift = flash * 0.4f; Apply();
        }

        // ---- pavements: every block between the streets is a ring people walk around
        class Ring { public Vector3[] p; public float[] c; public float len; public Vector4 b; }
        static System.Collections.Generic.List<Ring> rings;
        static Ring Loop(System.Collections.Generic.List<Vector3> p)
        {
            Ring r = new Ring(); p.Add(p[0]); r.p = p.ToArray(); r.c = new float[p.Count]; r.b = new Vector4(1e9f, 1e9f, -1e9f, -1e9f); for (int i = 0; i < p.Count; i++) { if (i > 0) r.c[i] = r.c[i - 1] + (p[i] - p[i - 1]).magnitude; r.b.x = Mathf.Min(r.b.x, p[i].x); r.b.y = Mathf.Min(r.b.y, p[i].z); r.b.z = Mathf.Max(r.b.z, p[i].x); r.b.w = Mathf.Max(r.b.w, p[i].z); } r.len = r.c[p.Count - 1]; return r;
        }
        static Vector3 OnRing(Ring r, float t) { t = Mathf.Repeat(t, r.len); int a = 0, b = r.c.Length - 1; while (b - a > 1) { int m = (a + b) / 2; if (r.c[m] <= t) a = m; else b = m; } float l = r.c[b] - r.c[a]; return Offset + Vector3.Lerp(r.p[a], r.p[b], l > 1e-4f ? (t - r.c[a]) / l : 0f); }
        /// <summary>Distance along the ring of the place next to q (local), and how far away that is.</summary>
        static float RingAt(Ring r, Vector3 q, out float away)
        {
            float best = 1e9f, at = 0f; for (int i = 0; i + 1 < r.p.Length; i++) { Vector3 a = r.p[i], d = r.p[i + 1] - a; float l2 = d.x * d.x + d.z * d.z, t = l2 > 1e-6f ? Mathf.Clamp01(((q.x - a.x) * d.x + (q.z - a.z) * d.z) / l2) : 0f, x = a.x + d.x * t - q.x, z = a.z + d.z * t - q.z, m = x * x + z * z; if (m < best) { best = m; at = r.c[i] + (r.c[i + 1] - r.c[i]) * t; } } away = best; return at;
        }
        /// <summary>Every place people walk around: the blocks of the city (any shape), the warehouses, the fishing quay, the promenade.</summary>
        static System.Collections.Generic.List<Ring> Rings()
        {
            if (rings != null) return rings; rings = new System.Collections.Generic.List<Ring>(); foreach (Blok b in Net().blok) { System.Collections.Generic.List<Vector3> p = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i + 1 < b.p.Length; i += 2) p.Add(new Vector3(-b.p[i], 0.17f, -b.p[i + 1])); if (p.Count > 3) { Ring r = Loop(p); if (r.len > 60f) rings.Add(r); } }
            foreach (float[] q in new[] { new[] { -513.5f, -422.5f, -718f, -634f }, new[] { -409.5f, -318.5f, -718f, -634f }, new[] { -305.5f, -214.5f, -718f, -634f }, new[] { -201.5f, -110.5f, -718f, -634f }, new[] { -97.5f, -15.3f, -718f, -634f }, new[] { 14f, 62f, -826f, -746f }, new[] { 14f, 64f, -958f, -834f }, new[] { -11.2f, -8.9f, -1040f, -740f }, new[] { 90f, 255f, -641.3f, -632.6f }, new[] { -602f, -550f, -641.3f, -632.6f }, new[] { 28f, 60f, -699f, -653f }, new[] { 90f, 198f, -1114.6f, -1111f }, new[] { 20f, 64f, -1110f, -1084f }, new[] { 321.4f, 406.6f, -739.3f, -633.4f }, new[] { 425.4f, 510.6f, -739.3f, -633.4f }, new[] { 529.4f, 614.6f, -739.3f, -633.4f }, new[] { 633.4f, 718.6f, -739.3f, -652.9f }, new[] { 737.4f, 822.6f, -739.3f, -652.9f }, new[] { 270f, 560f, -778.4f, -767.3f }, new[] { 562f, 906f, -778.4f, -767.3f }, new[] { 671.6f, 680.4f, -952f, -786f }, new[] { 648.6f, 678.5f, -1006.5f, -961f } })
            { float y = q[0] == 90f && q[2] < -1100f ? 0.33f : 0.17f; rings.Add(Loop(new System.Collections.Generic.List<Vector3> { new Vector3(-q[1], y, -q[3]), new Vector3(-q[0], y, -q[3]), new Vector3(-q[0], y, -q[2]), new Vector3(-q[1], y, -q[2]) })); }
            return rings;
        }
        static float Away(Vector4 b, Vector3 q) { float dx = Mathf.Max(Mathf.Max(b.x - q.x, q.x - b.z), 0f), dz = Mathf.Max(Mathf.Max(b.y - q.z, q.z - b.w), 0f); return dx * dx + dz * dz; }
        static readonly System.Collections.Generic.List<Ring> close = new System.Collections.Generic.List<Ring>();
        public bool PedPoint(Vector3 near, System.Random r, float min, float max, out Vector3 p)
        {
            Vector3 q = near - Offset; close.Clear(); float sum = 0f; foreach (Ring b in Rings()) if (Away(b.b, q) < max * max) { close.Add(b); sum += b.len; }
            for (int k = 0; k < 24 && close.Count > 0; k++) { float w = (float)r.NextDouble() * sum; int i = 0; while (i < close.Count - 1 && w > close[i].len) w -= close[i++].len; p = OnRing(close[i], w) + new Vector3((float)r.NextDouble() - 0.5f, 0f, (float)r.NextDouble() - 0.5f) * 0.9f; float d = (p - near).magnitude; if (d > min && d < max) return true; }
            p = near; return false;
        }
        /// <summary>1 in the middle of the city, less where there is little pavement around (the quays), so people do not queue on one line.</summary>
        public float Busy(Vector3 near) { Vector3 q = near - Offset; float l = 0f; foreach (Ring b in Rings()) if (Away(b.b, q) < 110f * 110f) l += b.len; return Mathf.Clamp(l / 1250f, 0.22f, 1f); }
        public Vector3 PedTarget(Vector3 at, System.Random r, Vector3 forward)
        {
            Vector3 q = at - Offset; Ring b = null; float best = 1e9f, t = 0f; foreach (Ring e in Rings()) { if (Away(e.b, q) >= best) continue; float a, k = RingAt(e, q, out a); if (a < best) { best = a; b = e; t = k; } }
            Vector3 on = OnRing(b, t); float s = Vector3.Dot(OnRing(b, t + 2f) - on, forward) >= 0f ? 1f : -1f; if (r.NextDouble() < 0.06) s = -s;
            // follow the kerb: stop where the pavement bends, never cut through a house
            float step = 9f + (float)r.NextDouble() * 16f, go = 2f; Vector3 d0 = (OnRing(b, t + s * 2f) - on).normalized; while (go < step) { Vector3 d = OnRing(b, t + s * (go + 1.5f)) - on; if (Vector3.Dot(d.normalized, d0) < 0.985f) break; go += 1.5f; } return OnRing(b, t + s * go);
        }

        // ---- the street network (made by NOMI City 3D/Kaynak/ag.py + sehir.py)
        [System.Serializable] class Dug { public float x = 0, y = 0, r = 0; public int t = 0; }
        [System.Serializable] class Sok { public int a = 0, b = 0; public string k = "", n = ""; public float w = 0, da = 0, db = 0; public float[] p = null, h = null; }
        [System.Serializable] class Blok { public string t = ""; public float x = 0, y = 0; public float[] p = null; }
        [System.Serializable] class Ag { public Dug[] dugum = null; public Sok[] yol = null; public Blok[] blok = null; }
        static Ag net; static Ag Net() { if (net == null) { TextAsset t = Resources.Load<TextAsset>("NomiSehir/ag"); net = JsonUtility.FromJson<Ag>(t.text); Extend(net); } return net; }
        static string street = "", quarter = ""; static float streetAt = -9f;
        /// <summary>Name of the street next to a place (local) and of the quarter around it.</summary>
        static string Street(Vector3 p)
        {
            if (Time.unscaledTime - streetAt < 0.5f && Time.unscaledTime >= streetAt) return street + quarter; streetAt = Time.unscaledTime; float x = -p.x, y = -p.z, best = 22f * 22f; street = "";
            foreach (Sok s in Net().yol) { if (s.k == "h") continue; for (int i = 0; i + 3 < s.p.Length; i += 2) { float ax = s.p[i], ay = s.p[i + 1], dx = s.p[i + 2] - ax, dy = s.p[i + 3] - ay, t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / Mathf.Max(0.01f, dx * dx + dy * dy)), u = ax + dx * t - x, v = ay + dy * t - y, m = u * u + v * v; if (m < best) { best = m; street = s.n + " · "; } } }
            Blok b = null; best = 1e9f; foreach (Blok q in Net().blok) { float m = (q.x - x) * (q.x - x) + (q.y - y) * (q.y - y); if (m < best) { best = m; b = q; } }
            float r = Mathf.Sqrt(x * x + y * y); quarter = b != null && b.t == "eski" ? "ESKİ ŞEHİR" : b != null && b.t == "meydan" && r < 130f && best < 60f * 60f ? "SİS MEYDANI" : r < 235f ? "MERKEZ" : y > 300f ? "TEPE MAHALLESİ" : y < -350f ? "AŞAĞI MAHALLE" : x > 0f ? "GÜNDOĞDU" : "ÇARŞI MAHALLESİ"; if (r > 660f) { street = ""; quarter = "YEŞİL KUŞAK"; } return street + quarter;
        }

        // ---- the way through the streets (GPS)
        static float Near(Sok s, float x, float y, out int seg, out float t)
        {
            float best = 1e18f; seg = 0; t = 0f; for (int i = 0; i + 3 < s.p.Length; i += 2) { float ax = s.p[i], ay = s.p[i + 1], dx = s.p[i + 2] - ax, dy = s.p[i + 3] - ay, k = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy)), u = ax + dx * k - x, v = ay + dy * k - y, m = u * u + v * v; if (m < best) { best = m; seg = i / 2; t = k; } } return best;
        }
        static Vector2 At(Sok s, int i) { return new Vector2(s.p[i * 2], s.p[i * 2 + 1]); }
        static float Len(Sok s) { float l = 0f; for (int i = 0; i + 1 < s.p.Length / 2; i++) l += Vector2.Distance(At(s, i), At(s, i + 1)); return l; }
        static float LenTo(Sok s, int seg, float t) { float l = 0f; for (int i = 0; i < seg; i++) l += Vector2.Distance(At(s, i), At(s, i + 1)); return l + Vector2.Distance(At(s, seg), At(s, seg + 1)) * t; }
        /// <summary>The shortest way along the streets of NOMI City, as points in the world. Both ends snap to the nearest street.</summary>
        public static bool FindRoute(Vector3 from, Vector3 to, System.Collections.Generic.List<Vector3> o)
        {
            if (!On) return false; Ag g = Net(); if (g == null || g.yol == null) return false; from -= Offset; Vector3 goal = to; to -= Offset; int ea = -1, eb = -1, sa = 0, sb = 0; float ta = 0f, tb = 0f, ba = 1e18f, bb = 1e18f;
            for (int e = 0; e < g.yol.Length; e++) { int s; float t, d = Near(g.yol[e], -from.x, -from.z, out s, out t); if (d < ba) { ba = d; ea = e; sa = s; ta = t; } d = Near(g.yol[e], -to.x, -to.z, out s, out t); if (d < bb) { bb = d; eb = e; sb = s; tb = t; } }
            if (ea < 0 || eb < 0) return false; System.Collections.Generic.List<Vector2> w = new System.Collections.Generic.List<Vector2>(); Sok A = g.yol[ea], B = g.yol[eb]; float la = LenTo(A, sa, ta), lb = LenTo(B, sb, tb), LA = Len(A), LB = Len(B); Vector2 pa = Vector2.Lerp(At(A, sa), At(A, sa + 1), ta), pb = Vector2.Lerp(At(B, sb), At(B, sb + 1), tb);
            int n = g.dugum.Length; float[] cost = new float[n]; int[] via = new int[n]; bool[] done = new bool[n]; for (int i = 0; i < n; i++) { cost[i] = 1e18f; via[i] = -1; } cost[A.a] = la; cost[A.b] = Mathf.Min(cost[A.b], LA - la);
            float[] len = new float[g.yol.Length]; for (int e = 0; e < len.Length; e++) len[e] = Len(g.yol[e]) * (g.yol[e].k == "e" ? 1.35f : g.yol[e].k == "a" ? 0.9f : 1f);   // rather the wide streets than the alleys
            for (int k = 0; k < n; k++)
            {
                int c = -1; for (int i = 0; i < n; i++) if (!done[i] && cost[i] < 1e17f && (c < 0 || cost[i] < cost[c])) c = i; if (c < 0) break; done[c] = true;
                for (int e = 0; e < g.yol.Length; e++) { Sok s = g.yol[e]; int q = s.a == c ? s.b : s.b == c ? s.a : -1; if (q >= 0 && cost[c] + len[e] < cost[q]) { cost[q] = cost[c] + len[e]; via[q] = e; } }
            }
            float viaA = cost[B.a] + lb, viaB = cost[B.b] + LB - lb; w.Add(pa);
            if (ea == eb && Mathf.Abs(la - lb) <= Mathf.Min(viaA, viaB) + 0.01f) { if (la < lb) for (int i = sa + 1; i <= sb; i++) w.Add(At(A, i)); else for (int i = sa; i > sb; i--) w.Add(At(A, i)); }
            else
            {
                int at = viaA < viaB ? B.a : B.b; if (cost[at] > 1e17f) return false; System.Collections.Generic.List<int> way = new System.Collections.Generic.List<int>(); int c = at; while (via[c] >= 0 && way.Count < n) { way.Add(via[c]); Sok s = g.yol[via[c]]; c = s.a == c ? s.b : s.a; } way.Reverse();
                if (c == A.a && (c != A.b || la <= LA - la)) for (int i = sa; i >= 0; i--) w.Add(At(A, i)); else for (int i = sa + 1; i < A.p.Length / 2; i++) w.Add(At(A, i));
                foreach (int e in way) { Sok s = g.yol[e]; int m = s.p.Length / 2; if (s.a == c) { for (int i = 0; i < m; i++) w.Add(At(s, i)); c = s.b; } else { for (int i = m - 1; i >= 0; i--) w.Add(At(s, i)); c = s.a; } }
                if (at == B.a) for (int i = 0; i <= sb; i++) w.Add(At(B, i)); else for (int i = B.p.Length / 2 - 1; i > sb; i--) w.Add(At(B, i));
            }
            w.Add(pb); o.Add(from + Offset); Vector2 last = Vector2.one * 1e6f;
            for (int i = 0; i < w.Count; i++)
            {
                if ((w[i] - last).sqrMagnitude < 1f) continue; if (i > 0 && i + 1 < w.Count) { Vector2 u = (w[i] - last).normalized, v = (w[i + 1] - w[i]).normalized; if (Vector2.Dot(u, v) > 0.9995f && (w[i] - last).sqrMagnitude < 60f * 60f) continue; }
                last = w[i]; o.Add(Offset + L0(w[i].x, w[i].y) + Vector3.up * 0.05f);
            }
            goal.y = Mathf.Max(goal.y, Offset.y); o.Add(goal); return true;
        }

        // ---- what the map shows
        public const ShopKind SightKind = (ShopKind)1002, SquareKind = (ShopKind)1003, TransitKind = (ShopKind)1004;
        static System.Collections.Generic.List<ShopInstance> places;
        public static System.Collections.Generic.List<ShopInstance> MapPlaces
        {
            get
            {
                if (places != null) return places; places = new System.Collections.Generic.List<ShopInstance>();
                Put(SightKind, "Sis Anıtı", 14f, -14f); Put(SightKind, "Saat Kulesi", 155f, -196f); Put(SightKind, "Sis Düdüğü Feneri", 206f, -1096f); Put(SightKind, "Körfez Dönme Dolabı", 661f, -962f); Put(SightKind, "Altın Sahil", 620f, -786f); Put(SightKind, "Eski Şehir", -424f, -180f);
                Put(SightKind, "Konteyner Terminali", -300f, -878f); Put(SightKind, "Balık Hali", 52f, -792f); Put(SightKind, "NOMİ Lunapark", 350f, 752f); Put(SightKind, "Sis Ejderi (tren)", 236f, 1138f); Put(ShopKind.Clothing, "NOMI Park AVM", -85f, 786f); Put(ShopKind.Hospital, "NOMİ Şehir Hastanesi", -85f, 1138f); Put(SightKind, "Demir Vadi Fabrikası", -350f, 772f); Put(ShopKind.Hotel, "Kuzey Otelleri", 190f, 1212f); Put(SquareKind, "Katlı Otopark", -126f, 935f); Put(OrtakoyMap.MosqueKind, "Eski Şehir Camii", -544f, -12f); Put(ShopKind.Marina, "Körfez Marina", 424f, -790f);
                Put(SquareKind, "Sis Meydanı", -62f, -29f); Put(SquareKind, "Gündoğdu Meydanı", 482f, 318f); Put(SquareKind, "Aşağı Mahalle Meydanı", 330f, -396f); Put(SquareKind, "Tepe Meydanı", -410f, 385f); Put(OrtakoyMap.ParkKind, "Havuzlu Park", -159f, -380f); Put(OrtakoyMap.ParkKind, "Tepe Parkı", 204f, 476f);
                return places;
            }
        }
        static string North(float x, float y)
        {
            if (y < 628f || y < 648f && Mathf.Abs(x - 40f) > 30f) return null; if (y > 1335f) return x > -1090f && x < 1090f && y < 2040f ? "NOMI HAVALİMANI" : "SİS DAĞLARI"; if (y < 716f) return x > -470f && x < 690f ? "KUZEY BULVARI" : "SİS DAĞLARI";
            if (x < -470f || x > 692f) return "SİS DAĞLARI"; if (y > 1204f) return x < 40f ? "HAVALİMANI OTOPARKI" : "HAVALİMANI OTELLERİ"; return x > 44f ? "NOMİ LUNAPARK" : x < -210f ? "DEMİR VADİ SANAYİ" : y < 895f ? "NOMI PARK AVM" : y > 1108f ? "NOMİ ŞEHİR HASTANESİ" : "KUZEY PARKI";
        }
        static void Put(ShopKind k, string name, float x, float y) { Vector3 p = Offset + L0(x, y); places.Add(new ShopInstance { kind = k, name = name, zone = "NOMI City", center = p, entrance = p, landmark = true }); }
        public static readonly string[] QuarterNames = { "MERKEZ", "TEPE MAHALLESİ", "AŞAĞI MAHALLE", "GÜNDOĞDU", "ÇARŞI MAHALLESİ", "ESKİ ŞEHİR", "SİSLİ LİMAN", "ALTIN SAHİL", "SİS KÖRFEZİ", "LUNAPARK", "SANAYİ", "AVM" };
        static readonly float[] quarterAt = { 60f, 110f, 0f, 430f, 90f, -480f, 440f, 60f, -230f, 170f, -424f, -120f, -200f, -780f, 640f, -700f, 380f, -1010f, 350f, 970f, -330f, 970f, -85f, 960f };
        public static Vector3 QuarterAt(int i) { return Offset + L0(quarterAt[i * 2], quarterAt[i * 2 + 1]); }

        // ---- traffic: every lane is a line, junctions are short lines between two lanes; one side goes at a time
        class Mover { public Transform t; public Transform[] wheels; public Quaternion[] rest; public float s, v, max, len, r, roll, stuck; public int hint; public Mover next; public Rigidbody rb; public Lane lane; public Turn way; public Bus bus; }
        class Lane : Road { public int from, to, side, edge, gate; public float weight; public bool alley; public Turn turn; public readonly System.Collections.Generic.List<Turn> outs = new System.Collections.Generic.List<Turn>(); }
        class Turn { public Lane from, to, path; }
        class Cross { public Vector3 p; public int kind, ways, own = -1, inside, prio = -1; public float since, off, prioTill; }
        readonly System.Collections.Generic.List<Lane> lanes = new System.Collections.Generic.List<Lane>(); Cross[] crosses; readonly System.Collections.Generic.List<Mover> flow = new System.Collections.Generic.List<Mover>(); float laneSum; int flowNext; System.Random dice = new System.Random(17);
        readonly System.Collections.Generic.List<Mover> movers = new System.Collections.Generic.List<Mover>(); readonly System.Collections.Generic.List<Transform> parked = new System.Collections.Generic.List<Transform>();
        static Mover NewCar(Transform src, Transform par, System.Random r)
        {
            Transform t = Instantiate(src.gameObject, par).transform; t.gameObject.SetActive(true); t.name = "hareketli"; bool rig = src.name.StartsWith("tir_"); Mover m = new Mover { t = t, max = rig ? 7f : 9.5f + (float)r.NextDouble() * 4f, len = rig ? 16.5f : src.name.Contains("truck") ? 9.5f : 5.6f }; m.v = m.max; m.rb = t.gameObject.AddComponent<Rigidbody>(); m.rb.isKinematic = true;
            System.Collections.Generic.List<Transform> w = new System.Collections.Generic.List<Transform>(); foreach (Transform q in t) if (q.name.StartsWith("teker")) w.Add(q); m.wheels = w.ToArray(); m.rest = new Quaternion[w.Count]; for (int k = 0; k < w.Count; k++) m.rest[k] = w[k].localRotation; m.r = w.Count > 0 ? Mathf.Max(0.25f, w[0].localPosition.y) : 0.35f; return m;
        }
        static void Fill(Road d, System.Collections.Generic.List<Vector3> o) { for (int i = o.Count - 1; i > 0; i--) if ((o[i] - o[i - 1]).sqrMagnitude < 0.01f) o.RemoveAt(i); d.p = o.ToArray(); d.c = new float[o.Count]; for (int i = 1; i < o.Count; i++) d.c[i] = d.c[i - 1] + (d.p[i] - d.p[i - 1]).magnitude; d.len = d.c[o.Count - 1]; }
        static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) { float u = 1f - t; return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t); }
        readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Lane>> ring = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Lane>>();
        void Network()
        {
            Ag g = Net(); crosses = new Cross[g.dugum.Length]; for (int i = 0; i < crosses.Length; i++) crosses[i] = new Cross { p = L0(g.dugum[i].x, g.dugum[i].y), kind = g.dugum[i].t, off = i * 3.7f };
            for (int e = 0; e < g.yol.Length; e++)
            {
                Sok s = g.yol[e]; int gateA = crosses[s.a].ways++, gateB = crosses[s.b].ways++; bool wide = s.k == "a" || s.k == "o" || s.n == "rıhtım"; float[] at = wide ? new[] { 3.4f, 6.6f } : new[] { s.k == "b" ? 2.7f : s.n == "sahil bulvarı" ? 4f : s.k == "e" ? 1.7f : 2.1f };
                System.Collections.Generic.List<Vector3> mid = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i + 1 < s.p.Length; i += 2) mid.Add(L0(s.p[i], s.p[i + 1]) + (s.h != null && s.h.Length * 2 == s.p.Length ? Vector3.up * s.h[i / 2] : Vector3.zero)); Road m = new Road(); Fill(m, mid); float s0 = s.da, s1 = m.len - s.db; if (s1 - s0 < 4f) { s0 = m.len * 0.36f; s1 = m.len * 0.64f; }
                for (int way = 0; way < 2; way++) for (int k = 0; k < at.Length; k++)
                {
                    System.Collections.Generic.List<Vector3> o = new System.Collections.Generic.List<Vector3>(); int h = 0, n = Mathf.Max(2, Mathf.CeilToInt((s1 - s0) / 5f)); for (int i = 0; i <= n; i++) { float u = Mathf.Lerp(s0, s1, i / (float)n); Vector3 p = Along(m, Mathf.Min(u, m.len - 0.01f), ref h), f = Along(m, Mathf.Min(u + 1f, m.len - 0.01f), ref h); h = 0; Vector3 b = Along(m, Mathf.Max(0f, u - 1f), ref h); f = (f - b).normalized; o.Add(p + new Vector3(f.z, 0f, -f.x) * (at[k] * (way == 0 ? 1f : -1f))); }
                    if (way == 1) o.Reverse(); Lane l = new Lane { from = way == 0 ? s.a : s.b, to = way == 0 ? s.b : s.a, side = k, edge = e, gate = way == 0 ? gateB : gateA, weight = s.k == "a" ? 3f : s.k == "b" ? 2.2f : s.k == "e" ? 0.12f : s.k == "h" ? 0.7f : 1f, alley = s.k == "e" }; Fill(l, o); lanes.Add(l);
                }
            }
            foreach (Lane a in lanes) { bool any = false; foreach (Lane b in lanes) if (b.from == a.to && b.edge != a.edge) any = true; foreach (Lane b in lanes) if (b.from == a.to && (b.edge != a.edge || !any)) Link(a, b, g.dugum[a.to].r); }
            foreach (Lane l in lanes) laneSum += l.len * l.weight;
            foreach (Lane a in lanes) if (crosses[a.to].kind == 2) { System.Collections.Generic.List<Lane> e; if (!ring.TryGetValue(a.to, out e)) ring[a.to] = e = new System.Collections.Generic.List<Lane>(); foreach (Turn t in a.outs) e.Add(t.path); }
        }
        void Link(Lane a, Lane b, float island)
        {
            Vector3 p0 = a.p[a.p.Length - 1], d0 = (p0 - a.p[a.p.Length - 2]).normalized, p1 = b.p[0], d1 = (b.p[1] - p1).normalized; float turn = d0.x * d1.z - d0.z * d1.x, dot = Vector3.Dot(d0, d1); bool two = lanes.Exists(q => q.edge == a.edge && q.side == 1), two1 = lanes.Exists(q => q.edge == b.edge && q.side == 1), ring = island > 1f;
            // turn > 0 = to the left (x right, z up seen from above); the outer lane goes right or straight on, the inner one left or straight on
            if (a.edge != b.edge && !ring) { if (two && a.side == 0 && turn < -0.5f) return; if (two && a.side == 1 && turn > 0.5f) return; if (two1 && b.side != (two ? a.side : turn < -0.5f ? 1 : 0)) return; } else if (two1 && b.side != (two ? a.side : 0)) return;
            System.Collections.Generic.List<Vector3> o = new System.Collections.Generic.List<Vector3>(); float d = (p1 - p0).magnitude;
            if (ring)
            {
                Vector3 c = crosses[a.to].p; float r = island + (two && a.side == 1 && two1 ? 7.6f : 4.4f), a0 = Mathf.Atan2(p0.z - c.z, p0.x - c.x), a1 = Mathf.Atan2(p1.z - c.z, p1.x - c.x), q = Mathf.Repeat(a1 - a0, 2f * Mathf.PI); if (q < 0.5f && a.edge == b.edge) q += 2f * Mathf.PI; float lead = Mathf.Min(0.55f, q * 0.3f); Vector3 u = c + new Vector3(Mathf.Cos(a0 + lead), 0f, Mathf.Sin(a0 + lead)) * r, v = c + new Vector3(Mathf.Cos(a0 + q - lead), 0f, Mathf.Sin(a0 + q - lead)) * r, tu = new Vector3(-Mathf.Sin(a0 + lead), 0f, Mathf.Cos(a0 + lead)), tv = new Vector3(-Mathf.Sin(a0 + q - lead), 0f, Mathf.Cos(a0 + q - lead));
                float k0 = (u - p0).magnitude * 0.4f, k1 = (p1 - v).magnitude * 0.4f; for (int i = 0; i < 6; i++) o.Add(Bez(p0, p0 + d0 * k0, u - tu * k0, u, i / 6f)); int n = Mathf.Max(1, Mathf.CeilToInt((q - 2f * lead) * r / 3f)); for (int i = 0; i < n; i++) { float w = a0 + lead + (q - 2f * lead) * i / n; o.Add(c + new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w)) * r); } for (int i = 0; i <= 6; i++) o.Add(Bez(v, v + tv * k1, p1 - d1 * k1, p1, i / 6f));
            }
            else if (a.edge == b.edge) { Vector3 e = new Vector3(d0.z, 0f, -d0.x), c = (p0 + p1) * 0.5f; Vector3[] k = { p0, c + d0 * 13f + e * 9.5f, c + d0 * 26f + e * 9.5f, c + d0 * 33f, c + d0 * 26f - e * 9.5f, c + d0 * 13f - e * 9.5f, p1 }; for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) { Vector3 q0 = i > 0 ? k[i - 1] : p0 - d0 * 13f, q3 = i < 5 ? k[i + 2] : p1 - d0 * 13f; float t = j / 6f; o.Add(0.5f * (2f * k[i] + (k[i + 1] - q0) * t + (2f * q0 - 5f * k[i] + 4f * k[i + 1] - q3) * (t * t) + (3f * k[i] - q0 - 3f * k[i + 1] + q3) * (t * t * t))); } o.Add(p1); }
            else { float k = d * (dot < 0f ? 0.55f : 0.38f); for (int i = 0; i <= 10; i++) o.Add(Bez(p0, p0 + d0 * k, p1 - d1 * k, p1, i / 10f)); }
            Lane l = new Lane { from = a.to, to = a.to, gate = a.gate, edge = -1 }; Fill(l, o); Turn w2 = new Turn { from = a, to = b, path = l }; l.turn = w2; a.outs.Add(w2);
        }
        void Traffic()
        {
            Transform cars = transform.Find("Araclar"); System.Collections.Generic.List<Transform> pool2 = new System.Collections.Generic.List<Transform>(); System.Random r = new System.Random(9); foreach (Transform c in transform.Find("Depo")) if (c.name.StartsWith("car:")) pool2.Add(c);
            Roads(pool2, cars, r); Network(); int want = 240; for (int i = 0; i < want; i++) { Mover m = NewCar(pool2[r.Next(pool2.Count)], cars, r); movers.Add(m); flow.Add(m); for (int k = 0; k < 30 && !Place(m, Spawn - Offset, 0f, 700f); k++) { } if (m.lane == null) m.t.gameObject.SetActive(false); }
        }
        /// <summary>Puts a car on a free piece of street between two distances from a place.</summary>
        bool Place(Mover m, Vector3 near, float min, float max)
        {
            float w = (float)dice.NextDouble() * laneSum; Lane l = lanes[0]; foreach (Lane q in lanes) { w -= q.len * q.weight; l = q; if (w <= 0f) break; } if (l.len < 12f) return false; float s = 5f + (float)dice.NextDouble() * (l.len - 9f); int h = 0; Vector3 p = Along(l, s, ref h); float d = (p - near).sqrMagnitude; if (d < min * min || d > max * max) return false;
            foreach (Mover o in l.cars) if (Mathf.Abs(o.s - s) < (o.len + m.len) * 0.5f + 5f) return false; if ((p - near).sqrMagnitude < 90f * 90f) foreach (Vehicle v in Vehicle.All) if (v != null && (v.transform.position - Offset - p).sqrMagnitude < 81f) return false;
            Leave(m); int at = 0; while (at < l.cars.Count && l.cars[at].s > s) at++; l.cars.Insert(at, m); m.lane = l; m.s = s; m.hint = 0; m.v = 6f; m.stuck = 0f; m.way = Choose(l); m.t.gameObject.SetActive(true); Show(m, p + Vector3.forward * 1e4f); return true;
        }
        void Leave(Mover m) { if (m.lane == null) return; if (m.lane.turn != null) Out(crosses[m.lane.to]); m.lane.cars.Remove(m); m.lane = null; }
        static void Out(Cross c) { if (--c.inside <= 0) { c.inside = 0; c.own = -1; } }
        Turn Choose(Lane l) { float sum = 0f; foreach (Turn t in l.outs) sum += t.to.weight * (t.to.cars.Count * 9f > t.to.len ? 0.1f : 1f); float w = (float)dice.NextDouble() * sum; foreach (Turn t in l.outs) { w -= t.to.weight * (t.to.cars.Count * 9f > t.to.len ? 0.1f : 1f); if (w <= 0f) return t; } return l.outs.Count > 0 ? l.outs[l.outs.Count - 1] : null; }
        static bool Green(Cross c, int gate) { if (Time.time < c.prioTill) return gate == c.prio; float t = Mathf.Repeat(Time.time + c.off, c.ways * 7f); return (int)(t / 7f) == gate && Mathf.Repeat(t, 7f) < 5.4f; }
        bool MayGo(Mover m)
        {
            Turn w = m.way; if (w == null) return false; Cross c = crosses[m.lane.to]; if (w.to.cars.Count > 0) { Mover last = w.to.cars[w.to.cars.Count - 1]; if (last.s - last.len * 0.5f < m.len + 2f) return false; }
            if (c.ways <= 2) return true; if (c.kind == 2) { int h = 0; Vector3 at = Along(w.path, Mathf.Min(9f, w.path.len * 0.4f), ref h); foreach (Lane l in lanes) if (l.to == m.lane.to && l != m.lane && l.edge != m.lane.edge) foreach (Turn t in l.outs) foreach (Mover o in t.path.cars) { Vector3 d = at - (o.t.position - Offset); float f = Vector3.Dot(d, o.t.forward); if (d.sqrMagnitude < 36f || f > -2f && d.sqrMagnitude < 15f * 15f) return false; } return true; }
            if (c.kind == 1 && !Green(c, m.lane.gate)) return false; if (c.own >= 0 && c.own != m.lane.gate) return false; if (c.kind == 0 && c.own == m.lane.gate && Time.time - c.since > 5f) return false; return true;
        }
        void Show(Mover m, Vector3 me)
        {
            float hw = m.len * 0.3f; Vector3 back = Spot3(m, -hw), front = Spot3(m, hw), f = front - back; if (m.bus != null && f.sqrMagnitude > 0.01f) { Vector3 rt = new Vector3(f.z, 0f, -f.x).normalized; back += rt * m.bus.Side(m.lane, m.s - hw); front += rt * m.bus.Side(m.lane, m.s + hw); f = front - back; } if (f.sqrMagnitude < 0.01f) f = m.t.forward; m.t.SetPositionAndRotation(Offset + (front + back) * 0.5f, Quaternion.LookRotation(f)); if ((m.t.position - Offset - me).sqrMagnitude < 90f * 90f) for (int i = 0; i < m.wheels.Length; i++) m.wheels[i].localRotation = Quaternion.AngleAxis(m.roll, Vector3.right) * m.rest[i];
        }
        /// <summary>A place on the way of the car, also a little before or after its present lane.</summary>
        static Vector3 Spot3(Mover m, float o)
        {
            Lane l = m.lane; float s = m.s + o; int h = 0; if (s < 0f && l.turn != null) { l = l.turn.from; s += l.len; } else if (s > l.len) { if (l.turn != null) { s -= l.len; l = l.turn.to; } else if (m.way != null) { s -= l.len; l = m.way.path; } }
            if (s < 0f) { Vector3 d = (l.p[1] - l.p[0]).normalized; return l.p[0] + d * s; } return Along(l, Mathf.Min(s, l.len - 0.01f), ref h);
        }
        void MoveCars(float dt)
        {
            MoveRoads(dt); if (crosses == null) return; Vector3 me = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position - Offset : Vector3.one * 1e5f;
            // cars that are far away come back near the player, out of sight
            if (flow.Count > 0) for (int k = 0; k < 2; k++) { Mover m = flow[flowNext++ % flow.Count]; float d = m.lane == null ? 1e6f : (m.t.position - Offset - me).magnitude; if (m.bus == null && (d > 300f || m.stuck > 40f && d > 60f)) { m.stuck = Mathf.Min(m.stuck, 41f); Place(m, me, d > 900f ? 40f : 160f, 290f); } }
            int shown = 0;
            foreach (Mover m in flow)
            {
                if (m.lane == null) continue; Lane l = m.lane; Vector3 pos = m.t.position - Offset, f = m.t.forward; float gap = 999f; int i = l.cars.IndexOf(m);
                if (i > 0) gap = l.cars[i - 1].s - m.s - (m.len + l.cars[i - 1].len) * 0.5f - 1.6f;
                else
                {
                    float left = l.len - m.s; if (l.turn != null) { if (l.turn.to.cars.Count > 0) { Mover o = l.turn.to.cars[l.turn.to.cars.Count - 1]; gap = left + o.s - (m.len + o.len) * 0.5f - 1.6f; } }
                    else
                    {
                        float stop = left - m.len * 0.5f - 0.4f; bool may = stop > 30f || MayGo(m); if (!may && stop > -1.2f) gap = Mathf.Max(0f, stop);
                        if (m.way != null && m.way.path.cars.Count > 0) { Mover o = m.way.path.cars[m.way.path.cars.Count - 1]; gap = Mathf.Min(gap, left + o.s - (m.len + o.len) * 0.5f - 1.6f); }
                    }
                }
                if (l.turn != null && crosses[l.to].kind == 2) foreach (Lane e in ring[l.to]) foreach (Mover o in e.cars) if (o != m) { Vector3 d = o.t.position - Offset - pos; float z = Vector3.Dot(d, f), x = Vector3.Cross(f, d).y; if (z > 0.5f && z < 13f && Mathf.Abs(x) < 2.3f) gap = Mathf.Min(gap, z - (m.len + o.len) * 0.5f - 1f); }
                if ((pos - me).sqrMagnitude < 90f * 90f) { gap = Mathf.Min(gap, Ahead(pos, f, m.len, me)); foreach (Vehicle v in Vehicle.All) if (v != null) gap = Mathf.Min(gap, Ahead(pos, f, m.len, v.transform.position - Offset) - 1.6f); if (NomiPlus.Tram != null) gap = Mathf.Min(gap, Ahead(pos, f, m.len, NomiPlus.Tram.position - Offset) - 3.8f); }
                if (m.bus != null) gap = Mathf.Min(gap, m.bus.Hold()); Vector3 a1 = Spot3(m, 3f), a2 = Spot3(m, 9f) - a1; float bend = a2.sqrMagnitude > 0.01f ? Mathf.Clamp01(1.12f - (1f - Vector3.Dot(a2.normalized, f)) * 2.4f) : 1f, want = Mathf.Min(m.max * slow * (l.alley ? 0.45f : 1f) * Mathf.Max(0.42f, bend), gap <= 0.3f ? 0f : Mathf.Sqrt(2f * 3.6f * gap));
                m.v = Mathf.MoveTowards(m.v, want, dt * (want < m.v ? 9f : 2.4f)); m.stuck = m.v < 0.3f ? m.stuck + dt : 0f; m.s += m.v * dt; m.roll += m.v * dt / m.r * Mathf.Rad2Deg;
                if (m.s >= l.len && i == 0)
                {
                    if (l.turn != null) { Out(crosses[l.to]); l.cars.RemoveAt(0); m.s -= l.len; m.lane = l.turn.to; m.lane.cars.Add(m); m.way = m.bus != null ? m.bus.Step() : Choose(m.lane); }
                    else if (m.way == null || m.way.path.cars.Count > 0 && m.way.path.cars[m.way.path.cars.Count - 1].s < 2f) m.s = l.len - 0.01f;
                    else { Cross c = crosses[l.to]; if (c.own != l.gate) { c.own = l.gate; c.since = Time.time; } c.inside++; l.cars.RemoveAt(0); m.s -= l.len; m.lane = m.way.path; m.lane.cars.Add(m); }
                }
                if ((pos - me).sqrMagnitude < 140f * 140f || (++shown + Time.frameCount) % 2 == 0) Show(m, me);
            }
        }

        Lane rideLane; float rideS;
        /// <summary>For the tour: the camera drives through the streets at 80 km/h.</summary>
        void Ride(Camera c, float dt)
        {
            Vector3 q = c.transform.position - Offset; if (rideLane == null) { float best = 1e9f; foreach (Lane l in lanes) for (int i = 0; i < l.p.Length; i++) { float m = (l.p[i] - q).sqrMagnitude; if (m < best) { best = m; rideLane = l; rideS = l.c[i]; } } }
            rideS += 22f * dt; while (rideS >= rideLane.len) { rideS -= rideLane.len; if (rideLane.turn != null) rideLane = rideLane.turn.to; else { Turn w = Choose(rideLane); if (w == null) { rideS = 0f; break; } rideLane = w.path; } }
            int h = 0; Vector3 a = Along(rideLane, rideS, ref h), b = Along(rideLane, Mathf.Min(rideS + 1.5f, rideLane.len - 0.01f), ref h) - a; b.y = 0f; c.transform.position = Offset + new Vector3(a.x, 2.6f, a.z); if (b.sqrMagnitude > 0.05f) c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(b), dt * 4f);
        }
        /// <summary>For the tour log: cars near a place, how many roll, average speed, waiting long, touching each other.</summary>
        public string TrafficState(Vector3 near)
        {
            int n = 0, go = 0, wait = 0, hit = 0; float v = 0f; System.Collections.Generic.List<Mover> l = new System.Collections.Generic.List<Mover>(); foreach (Mover m in flow) if (m.lane != null && (m.t.position - near).sqrMagnitude < 340f * 340f) { l.Add(m); n++; if (m.v > 1f) go++; v += m.v; if (m.stuck > 25f) wait++; }
            string who = ""; for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) if ((l[i].t.position - l[j].t.position).sqrMagnitude < 2.4f * 2.4f) { hit++; if (who.Length < 160) { Vector3 p = l[i].t.position - Offset; who += string.Format(" ({0:0},{1:0} {2}{3})", -p.x, -p.z, l[i].lane.turn != null ? "d" : "s", l[j].lane.turn != null ? "d" : "s"); } }
            foreach (Mover m in l) if (m.stuck > 25f && who.Length < 400) { Vector3 p = m.t.position - Offset; who += string.Format(" bekler({0:0},{1:0} k{2})", -p.x, -p.z, crosses[m.lane.to].kind); }
            return "araba " + n + " giden " + go + " ort " + (n > 0 ? v / n : 0f).ToString("0.0") + " m/s uzun-bekleyen " + wait + " ic-ice " + hit + who;
        }

        // ---- street furniture, trees, parked cars: 40000 things as data; real objects only around the camera, further away one instanced picture per cell
        class Kind3 { public string name; public GameObject src; public readonly System.Collections.Generic.Stack<GameObject> free = new System.Collections.Generic.Stack<GameObject>(); public Mesh far; public Material[] mats; public Matrix4x4 local; public int layer; public float reach; public bool car; }
        struct Thing { public int k; public Vector3 p; public float yaw, s; public bool gone; }
        class Cell { public readonly System.Collections.Generic.List<int> ix = new System.Collections.Generic.List<int>(); public Bounds b; public int made; public bool on; public GameObject[] live; public readonly System.Collections.Generic.List<int> farKind = new System.Collections.Generic.List<int>(); public readonly System.Collections.Generic.List<Matrix4x4[]> far = new System.Collections.Generic.List<Matrix4x4[]>(); }
        const float CellSize = 44f; Kind3[] kinds3; Thing[] things; readonly System.Collections.Generic.List<Cell> cells = new System.Collections.Generic.List<Cell>(); Transform stage; MaterialPropertyBlock single; Vector3 decorWas = Vector3.one * 1e7f; readonly Plane[] planes = new Plane[6]; readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch(); public static float Near3 = 112f;
        /// <summary>Reads the list of things; adds the street lamps to l.</summary>
        void OpenDecor(System.Collections.Generic.List<Vector4> l)
        {
            TextAsset ta = Resources.Load<TextAsset>("NomiSehir/esya"); Transform depot = transform.Find("Depo"); if (ta == null || depot == null) return; System.IO.BinaryReader r = new System.IO.BinaryReader(new System.IO.MemoryStream(ta.bytes)); kinds3 = new Kind3[r.ReadInt32()];
            System.Collections.Generic.Dictionary<string, GameObject> by = new System.Collections.Generic.Dictionary<string, GameObject>(); foreach (Transform t in depot) by[t.name] = t.gameObject;
            for (int i = 0; i < kinds3.Length; i++)
            {
                Kind3 k = kinds3[i] = new Kind3 { name = r.ReadString() }; k.src = by[k.name]; k.car = k.name.StartsWith("car:"); bool tree = k.name.StartsWith("agac") || k.name.StartsWith("palmiye"); k.reach = tree ? 640f : k.car || k.name == "lamba" || k.name == "trafik" ? 300f : k.name == "heykel" || k.name == "saat" ? 500f : k.name == "bufe" || k.name == "durak" || k.name == "masa" || k.name == "tezgah" || k.name == "cali" ? 210f : 0f; if (Lite) k.reach *= SmartBoard.On ? 0.26f : 0.4f;
                LODGroup g = k.src.GetComponent<LODGroup>(); if (g != null && k.reach > 0f) { LOD[] q = g.GetLODs(); foreach (Renderer x in q[q.Length - 1].renderers) { MeshFilter f = x != null ? x.GetComponent<MeshFilter>() : null; if (f == null || k.far != null && k.far.vertexCount >= f.sharedMesh.vertexCount) continue; k.far = f.sharedMesh; k.mats = x.sharedMaterials; k.local = k.src.transform.worldToLocalMatrix * x.transform.localToWorldMatrix; k.layer = x.gameObject.layer; } }
            }
            things = new Thing[r.ReadInt32()]; System.Collections.Generic.Dictionary<long, Cell> map = new System.Collections.Generic.Dictionary<long, Cell>();
            for (int i = 0; i < things.Length; i++)
            {
                Thing t = new Thing { k = r.ReadInt16(), p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), yaw = r.ReadSingle(), s = r.ReadSingle() }; things[i] = t; if (Taken(t.p)) continue; string n = kinds3[t.k].name; Quaternion q = Quaternion.Euler(0f, t.yaw, 0f); if (n == "lamba") { Vector3 v = t.p + q * new Vector3(0f, 8.8f, 2.5f); l.Add(new Vector4(v.x, v.y, v.z, t.s < 0.8f ? 0.35f : 1f)); } else if (n == "fener") l.Add(new Vector4(t.p.x, t.p.y + 3.6f, t.p.z, 1f));
                long key = (long)Mathf.FloorToInt(t.p.x / CellSize) * 100000L + Mathf.FloorToInt(t.p.z / CellSize); Cell c; if (!map.TryGetValue(key, out c)) { map[key] = c = new Cell { b = new Bounds(t.p, Vector3.one) }; cells.Add(c); } c.ix.Add(i); c.b.Encapsulate(t.p + Vector3.up * 10f);
            }
            foreach (Cell c in cells)
            {
                c.b.Expand(new Vector3(9f, 2f, 9f)); c.live = new GameObject[c.ix.Count]; System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Matrix4x4>> m = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Matrix4x4>>(); foreach (int i in c.ix) { Thing t = things[i]; Kind3 k = kinds3[t.k]; if (k.far == null) continue; System.Collections.Generic.List<Matrix4x4> w; if (!m.TryGetValue(t.k, out w)) m[t.k] = w = new System.Collections.Generic.List<Matrix4x4>(); w.Add(Matrix4x4.TRS(transform.position + t.p, Quaternion.Euler(0f, t.yaw, 0f), Vector3.one * t.s) * k.local); }
                foreach (System.Collections.Generic.KeyValuePair<int, System.Collections.Generic.List<Matrix4x4>> e in m) { c.farKind.Add(e.Key); c.far.Add(e.Value.ToArray()); }
            }
            stage = new GameObject("Sahne") { hideFlags = HideFlags.DontSave }.transform; stage.SetParent(transform, false); single = new MaterialPropertyBlock(); single.SetFloat("_NomiInstanced", 1f);
        }
        /// <summary>7.11: how many trees, benches and parked cars stand inside a piece of ground (lamps and lights count as many); with away they are taken out of the city.</summary>
        public int Things7(Vector3 w, Quaternion q, float hw, float hd, bool away)
        {
            if (things == null) return 0; int n = 0; Vector3 o = w - transform.position; Quaternion back = Quaternion.Inverse(q); float far = Mathf.Sqrt(hw * hw + hd * hd) + 3f;
            foreach (Cell c in cells)
            {
                if (Mathf.Abs(c.b.center.x - o.x) > c.b.extents.x + far || Mathf.Abs(c.b.center.z - o.z) > c.b.extents.z + far) continue; bool hit = false;
                foreach (int i in c.ix)
                {
                    Thing t = things[i]; if (t.gone) continue; Vector3 d = back * (t.p - o); string k = kinds3[t.k].name; float pad = kinds3[t.k].car ? 2f : k.StartsWith("agac") ? 1.6f : 0.6f; if (Mathf.Abs(d.x) > hw + pad || Mathf.Abs(d.z) > hd + pad || Mathf.Abs(d.y) > 6f) continue;
                    n += k == "lamba" || k == "trafik" || k == "fener" || k == "durak" || k == "heykel" || k == "saat" || k == "bufe" ? 100 : 1; if (!away) continue;
                    if (!hit) { hit = true; if (c.made > 0) Drop(c); } things[i].gone = true; int f = c.farKind.IndexOf(t.k); if (f < 0) continue; Vector3 at = transform.position + t.p; Matrix4x4 m = Matrix4x4.TRS(at, Quaternion.Euler(0f, t.yaw, 0f), Vector3.one * t.s) * kinds3[t.k].local; c.far[f] = System.Array.FindAll(c.far[f], x => (x.GetPosition() - m.GetPosition()).sqrMagnitude > 0.01f); if (c.far[f].Length == 0) { c.far.RemoveAt(f); c.farKind.RemoveAt(f); }
                }
            }
            return n;
        }
        static float Gap(Bounds b, Vector3 q) { float x = Mathf.Max(0f, Mathf.Abs(q.x - b.center.x) - b.extents.x), z = Mathf.Max(0f, Mathf.Abs(q.z - b.center.z) - b.extents.z), y = Mathf.Max(0f, q.y - 14f); return Mathf.Sqrt(x * x + z * z + y * y); }
        void Make(Cell c)
        {
            int j = c.made++, i = c.ix[j]; Thing t = things[i]; if (t.gone) return; Kind3 k = kinds3[t.k]; GameObject g;
            if (k.free.Count > 0) g = k.free.Pop(); else { g = Instantiate(k.src, stage); g.name = k.car ? k.name.Split(':')[1] : k.name; if (!k.car) foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(single); }
            g.transform.localPosition = t.p; g.transform.localRotation = Quaternion.Euler(0f, t.yaw, 0f); g.transform.localScale = Vector3.one * t.s; g.SetActive(true); c.live[j] = g; if (k.car) parked.Add(g.transform);
        }
        void Drop(Cell c)
        {
            for (int j = 0; j < c.made; j++)
            {
                GameObject g = c.live[j]; c.live[j] = null; if (g == null) continue; Kind3 k = kinds3[things[c.ix[j]].k];
                if (k.car) { int q = real.FindIndex(e => e.deco == g.transform); if (q >= 0) { if (real[q].v != null && real[q].v.driver == null) Destroy(real[q].v.gameObject); real.RemoveAt(q); } else if (!g.activeSelf) things[c.ix[j]].gone = true; parked.Remove(g.transform); }
                g.SetActive(false); if (k.free.Count < 60) k.free.Push(g); else Destroy(g);
            }
            c.made = 0; c.on = false;
        }
        /// <summary>Real things near the camera (a little every frame, everything at once after a jump), instanced far pictures for the rest.</summary>
        public void Decor(Camera cam, bool all)
        {
            if (cells.Count == 0) return; Vector3 q = cam.transform.position - transform.position; bool jump = all || (q - decorWas).sqrMagnitude > 45f * 45f; decorWas = q; watch.Restart(); int dropped = 0;
            foreach (Cell c in cells) if (c.on && dropped < (jump ? 9999 : 1) && Gap(c.b, q) > Near3 + 22f) { Drop(c); dropped++; }
            for (int n = 0; n < 400; n++)
            {
                Cell best = null; float bd = Near3; foreach (Cell c in cells) if (!c.on || c.made < c.ix.Count) { float d = Gap(c.b, q); if (d < bd) { bd = d; best = c; } } if (best == null) break; best.on = true;
                while (best.made < best.ix.Count) { Make(best); if (!jump && watch.Elapsed.TotalMilliseconds > 0.9) break; } if (!jump && watch.Elapsed.TotalMilliseconds > 0.9) break;
            }
            GeometryUtility.CalculateFrustumPlanes(cam, planes); foreach (Cell c in cells)
            {
                if (c.on && c.made >= c.ix.Count) continue; float d = Gap(c.b, q); if (d > 640f) continue; Bounds w = c.b; w.center += transform.position; if (!GeometryUtility.TestPlanesAABB(planes, w)) continue; if (Lite) { for (int i = 0; i < c.far.Count; i++) if (d <= kinds3[c.farKind[i]].reach) { System.Collections.Generic.List<Matrix4x4> s; if (!heap.TryGetValue(c.farKind[i], out s)) heap[c.farKind[i]] = s = new System.Collections.Generic.List<Matrix4x4>(); s.AddRange(c.far[i]); } continue; }
                for (int i = 0; i < c.far.Count; i++) { Kind3 k = kinds3[c.farKind[i]]; if (d > k.reach) continue; for (int s = 0; s < k.far.subMeshCount && s < k.mats.Length; s++) { RenderParams rp = new RenderParams(k.mats[s]) { layer = k.layer, worldBounds = w, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false, matProps = single }; Graphics.RenderMeshInstanced(rp, k.far, s, c.far[i]); } }
            }
            if (Lite) Heap(cam.transform.position);
        }

        readonly System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Matrix4x4>> heap = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<Matrix4x4>>();
        /// <summary>Phones and the smart board: the far pictures of all squares together, one call per kind instead of one per square.</summary>
        void Heap(Vector3 eye)
        {
            Bounds w = new Bounds(eye, new Vector3(1400f, 600f, 1400f)); foreach (System.Collections.Generic.KeyValuePair<int, System.Collections.Generic.List<Matrix4x4>> e in heap)
            {
                if (e.Value.Count == 0) continue; Kind3 k = kinds3[e.Key]; for (int s = 0; s < k.far.subMeshCount && s < k.mats.Length; s++) { RenderParams rp = new RenderParams(k.mats[s]) { layer = k.layer, worldBounds = w, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false, matProps = single }; for (int i = 0; i < e.Value.Count; i += 500) Graphics.RenderMeshInstanced(rp, k.far, s, e.Value, Mathf.Min(500, e.Value.Count - i), i); }
                e.Value.Clear();
            }
        }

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
            if (!On) return; if (Time.timeScale > 0f && !CityPlus.Frozen) { MoveCars(Time.deltaTime); if (transit != null) transit.Tick(Time.deltaTime); if (GameManager.I != null && GameManager.I.Player != null) SwapParked(GameManager.I.Player.transform.position); }
            Camera c = Camera.main; if (c == null) return; if (Lite) { Decor(c, false); Lamps(c.transform.position, GameSettings.Quality >= 2 ? 8 : 0); return; } if (c.farClipPlane < 6000f) c.farClipPlane = 6000f;   // the sea reaches the horizon
            cubeTimer -= Time.unscaledDeltaTime;
            if (cityCube == null) Reflect(Eye(c), 63); else if (cubeTimer <= 0f) { Reflect(Eye(c), 1 << face); face = (face + 1) % 6; cubeTimer = Ultra ? 0.5f : 0.2f; }
            Measure(false); eye = Mathf.Lerp(eye, seen, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 1.6f));
            Decor(c, false); Lamps(c.transform.position, Ultra ? 14 : 44); HeightMap(c.transform.position, Time.unscaledDeltaTime);
        }
        public static Vector3 Eye(Camera c) { Vector3 p = c.transform.position; p.y = Mathf.Max(p.y, 0f) + 7f; return p; }

        /// <summary>Real light for the street lamps next to the camera; the rest only glows.</summary>
        readonly System.Collections.Generic.List<int> lampIx = new System.Collections.Generic.List<int>(); readonly System.Collections.Generic.List<float> lampD = new System.Collections.Generic.List<float>();
        public void Lamps(Vector3 eye, int count = 44)
        {
            bool on = Night > 0.25f && lamps != null; if (!on) { foreach (Light l in pool) if (l != null) l.enabled = false; return; }
            while (pool.Count < count) { GameObject g = new GameObject("NomiLamp") { hideFlags = HideFlags.HideAndDontSave }; Light l = g.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 158f; l.innerSpotAngle = 84f; l.range = 32f; l.shadows = LightShadows.None; l.color = new Color(1f, 0.80f, 0.55f); g.transform.rotation = Quaternion.LookRotation(Vector3.down); pool.Add(l); }
            Vector3 b = transform.position; lampIx.Clear(); lampD.Clear(); for (int i = 0; i < lamps.Length; i++) { float k = ((Vector3)lamps[i] + b - eye).sqrMagnitude / (lamps[i].w > 2f ? 5f : 1f); if (k < 172f * 172f) { lampIx.Add(i); lampD.Add(k); } } int[] ix = lampIx.ToArray(); float[] d = lampD.ToArray(); System.Array.Sort(d, ix);
            for (int i = 0; i < pool.Count; i++) { bool use = i < ix.Length; pool[i].enabled = use; if (!use) continue; Vector4 lq = lamps[ix[i]]; pool[i].transform.position = (Vector3)lq + b; pool[i].range = lq.w > 2f ? 78f : 32f; float far = Mathf.Sqrt(d[i]); pool[i].intensity = 175f * lq.w * Night * power * Dim * Mathf.Clamp01((170f - far) / 40f); }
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
        const WeatherType C0 = WeatherType.Clear, C1 = WeatherType.Cloudy, Lo = WeatherType.Lodos, Ra = WeatherType.Rain, Sn = WeatherType.Snow;
        /// <summary>What the sky does by itself: mostly calm, big disasters are rare.</summary>
        public static readonly WeatherType[] LitePool = { C0, C0, C0, C0, C0, C1, C1, C1, Lo, Sn, Sn, Ra, Ra, WeatherType.Fog };
        public static readonly WeatherType[] Pool = { C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C0, C1, C1, C1, C1, C1, C1, Lo, Sn, Sn, Sn, Sn, Sn, Sn, Sn, Sn, WeatherType.Blizzard, Ra, Ra, Ra, Ra, Ra, WeatherType.Storm, WeatherType.Storm, WeatherType.Fog, WeatherType.Fog, WeatherType.Hail, WeatherType.Dust, WeatherType.Meteor, WeatherType.Meteor, WeatherType.Tornado, WeatherType.Quake, WeatherType.Flood };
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
            float ground = transform.position.y; Shader.SetGlobalVector(YagId, new Vector4(fall, hail, snow, power * Dim)); Shader.SetGlobalVector(RuzId, new Vector4(dir.x, dir.y, s0, phase)); Shader.SetGlobalVector(AkisId, new Vector4(air.x, air.y, hailLie, dust)); Shader.SetGlobalVector(KamId, new Vector4(v.x, v.y, v.z, ground + flood)); Shader.SetGlobalVector(BoltId, new Vector4(boltAz, boltSeed, bolt * (0.6f + 0.4f * Mathf.Sin(t * 60f)), 0f)); Shader.SetGlobalVector(SkyId, new Vector4(bow, meteor, 0f, 0f));
            if (Lite) { if (Application.isPlaying) { Harbour(dt, s0); Sounds(s0); } return; }
            Parts(); if (fx == null) return; bool wetFx = fall > 0.01f && !(Application.isPlaying && WeatherSystem.PlayerIndoors);
            rainGo.SetActive(wetFx); hailGo.SetActive(hail > 0.01f); splashGo.SetActive(wetFx || hail > 0.01f); bitsGo.SetActive(s0 > 0.36f); floodGo.SetActive(flood > 0.004f); twistGo.SetActive(twist > 0.01f); floodGo.transform.position = new Vector3(transform.position.x, ground + flood, transform.position.z);
            if (twist > 0.01f) { if (now) { Vector3 fw = c != null ? c.transform.forward : Vector3.forward; fw.y = 0f; foot = cp + fw.normalized * 170f; } else { Vector3 aim = cp + Quaternion.Euler(0f, t * 4f, 0f) * new Vector3(0f, 0f, 95f) - foot; aim.y = 0f; foot += Vector3.ClampMagnitude(aim, 1f) * (7.5f * dt); } foot.y = ground; Shader.SetGlobalVector(TwistId, new Vector4(foot.x, foot.y, foot.z, twist)); twistGo.transform.position = foot + Vector3.up * 240f; twistGo.transform.localScale = new Vector3(260f, 480f, 260f); }
            if (Application.isPlaying) { Harbour(dt, s0); Orbit(dt); Loose(dt, s0); Sounds(s0); if (quakeNow > 0.03f && CameraRig.Instance != null) CameraRig.Instance.Shake(quakeNow * 0.55f); }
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
            Mesh pl = new Mesh { name = "su", hideFlags = HideFlags.HideAndDontSave }; pl.vertices = new[] { new Vector3(-1000f, 0f, -700f), new Vector3(-1000f, 0f, 1600f), new Vector3(1000f, 0f, 1600f), new Vector3(1000f, 0f, -700f) }; pl.triangles = new[] { 0, 1, 2, 0, 2, 3 }; pl.RecalculateBounds(); floodGo = Fx("sel", pl, Fm("Sel"));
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
namespace ViceCity
{
    /// <summary>
    /// Sisli Liman, the harbour south of the centre: the sea level and what is land, roads that turn corners (city - harbour - city, lorries in the
    /// terminal), working cranes, boats on the water, gulls, the light house with its fog horn. Map metres of harita.py: local x = -x, local z = -y.
    /// </summary>
    public partial class NomiCity
    {
        public const float Sea = -1.6f;
        /// <summary>Is there land here? p is local to the city; pad asks for a place well inside.</summary>
        public static bool Dry(Vector3 p, float pad) { return p.z < 648f - pad || p.x > -84f + pad && p.x < 545f - pad && p.z < 1120f - pad || p.x < -84f + 1f && p.x > -224f + pad && p.z > 1107f + pad && p.z < 1120f - pad || p.x < -262f - pad && p.x > -952f + pad && CoastDry(p, pad); }
        /// <summary>Map y of the water line on the beach (the same formula builds the sand in sahil_plan.py and draws the surf in Deniz.shader).</summary>
        public static float Shore(float mapX) { return -852f + 10f * Mathf.Sin(mapX * 0.013f) + 5f * Mathf.Sin(mapX * 0.041f + 1f); }
        static bool CoastDry(Vector3 p, float pad)
        {
            float x = -p.x, y = -p.z; if (y > -782f + pad || x < 431f && y > -789f + pad) return true; if (x > 646f + pad && x < 706f - pad && y > -1012f + pad && y < -956f || x > 668f + pad && x < 684f - pad && y > -960f) return true;
            return x > 431f && x < 915f && y - Shore(x) > 18f + pad || x > 419f + pad && x < 431f && y > -965f + pad || x > 338f + pad && x < 431f && y > -965f + pad && y < -953f - pad;   // sand well above the water, the mole
        }
        static string Coast(Vector3 p)
        {
            float x = -p.x, y = -p.z; return x > 640f && x < 712f && y < -790f && y > -1016f ? "ALTIN SAHİL İSKELESİ" : x < 431f && y < -762f && y > -968f ? "MARİNA · ALTIN SAHİL" : y < -782f ? x > 431f && x < 915f && y > Shore(x) - 12f ? "ALTIN SAHİL PLAJI" : "ALTIN KÖRFEZ" : y < -742f ? "SAHİL BULVARI · ALTIN SAHİL" : x > 726f ? "YALI VİLLALARI · ALTIN SAHİL" : "OTELLER · ALTIN SAHİL";
        }
        /// <summary>0 far away .. 1 on the beach: surf, gulls.</summary>
        static float Surf(Vector3 q) { q -= Offset; float dx = Mathf.Max(0f, Mathf.Max(-950f - q.x, q.x + 262f)), dz = Mathf.Max(0f, Mathf.Max(805f - q.z, q.z - 1010f)); return 1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / 130f); }
        /// <summary>0 in the city .. 1 in the harbour, for the haze that lies there.</summary>
        static float Near(Vector3 q) { q -= Offset; float dx = Mathf.Max(0f, Mathf.Max(-120f - q.x, q.x - 560f)), dz = Mathf.Max(0f, 640f - q.z); return 1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / 260f); }
        float HarbourFog() { float morning = Mathf.Clamp01(1f - Mathf.Abs(hour - 6.5f) / 4f); return Near(Eye0()) * (0.24f + 0.20f * Mathf.Max(morning, Night * 0.7f)); }

        // ---- roads with corners
        class Road { public Vector3[] p; public float[] c; public float len; public readonly System.Collections.Generic.List<Mover> cars = new System.Collections.Generic.List<Mover>(); }
        readonly System.Collections.Generic.List<Road> roads = new System.Collections.Generic.List<Road>();
        static Vector3 L0(float x, float y) { return new Vector3(-x, 0.02f, -y); }
        /// <summary>Corner points in map metres; corners are rounded. closed = a loop, otherwise the far ends join out of sight at the north edge.</summary>
        static Road Lay(float radius, bool closed, params float[] xy)
        {
            System.Collections.Generic.List<Vector3> a = new System.Collections.Generic.List<Vector3>(), o = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i + 1 < xy.Length; i += 2) a.Add(L0(xy[i], xy[i + 1])); int n = a.Count;
            for (int i = 0; i < n; i++)
            {
                if (!closed && (i == 0 || i == n - 1)) { o.Add(a[i]); continue; } Vector3 p = a[i], u = a[(i + n - 1) % n] - p, v = a[(i + 1) % n] - p; float r = Mathf.Min(radius, Mathf.Min(u.magnitude, v.magnitude) * 0.49f); u = u.normalized * r; v = v.normalized * r;
                for (int k = 0; k <= 8; k++) { float t = k / 8f; o.Add(p + u * ((1f - t) * (1f - t)) + v * (t * t)); }
            }
            if (closed) o.Add(o[0]); Road d = new Road { p = o.ToArray(), c = new float[o.Count] }; for (int i = 1; i < o.Count; i++) d.c[i] = d.c[i - 1] + (d.p[i] - d.p[i - 1]).magnitude; d.len = d.c[o.Count - 1]; return d;
        }
        static Vector3 Along(Road d, float s, ref int hint)
        {
            s = Mathf.Repeat(s, d.len); int n = d.c.Length; if (hint >= n - 1 || d.c[hint] > s) hint = 0; while (hint < n - 2 && d.c[hint + 1] < s) hint++; float l = d.c[hint + 1] - d.c[hint]; return Vector3.Lerp(d.p[hint], d.p[hint + 1], l > 1e-4f ? (s - d.c[hint]) / l : 0f);
        }
        void Roads(System.Collections.Generic.List<Transform> pool2, Transform cars, System.Random r)
        {
            roads.Add(Lay(15f, true, -530f, -1088f, -36f, -1088f, -36f, -882f, -530f, -882f)); System.Collections.Generic.List<Transform> rigs = new System.Collections.Generic.List<Transform>(); Transform lm = transform.Find("Liman"); if (lm != null) foreach (Transform t in lm) if (t.name.StartsWith("tir_")) rigs.Add(t); if (rigs.Count == 0) return;
            Road d = roads[0]; for (int i = 0; i < 7; i++) { Mover m = NewCar(rigs[i % rigs.Count], cars, r); m.s = (i + (float)r.NextDouble() * 0.6f) * d.len / 7f; d.cars.Add(m); movers.Add(m); } for (int i = 0; i < d.cars.Count; i++) d.cars[i].next = d.cars[(i + 1) % d.cars.Count];
        }
        static float Ahead(Vector3 pos, Vector3 f, float len, Vector3 p) { if (Mathf.Abs(p.y - pos.y) > 3f) return 999f; p -= pos; float d = p.x * f.x + p.z * f.z - len * 0.5f - 1.4f, a = Mathf.Abs(p.x * f.z - p.z * f.x); return a < 1.9f && d > -2f && d < 40f ? Mathf.Max(0f, d) : 999f; }
        void MoveRoads(float dt)
        {
            Vector3 me = GameManager.I != null && GameManager.I.Player != null ? GameManager.I.Player.transform.position - Offset : Vector3.one * 1e5f;
            foreach (Road d in roads) foreach (Mover m in d.cars)
            {
                float gap = m.next == m ? 999f : Mathf.Repeat(m.next.s - m.s, d.len) - (m.len + m.next.len) * 0.5f - 1.4f; Vector3 pos = m.t.position - Offset, f = m.t.forward;
                if ((pos - me).sqrMagnitude < 90f * 90f) { gap = Mathf.Min(gap, Ahead(pos, f, m.len, me)); foreach (Vehicle v in Vehicle.All) if (v != null) gap = Mathf.Min(gap, Ahead(pos, f, m.len, v.transform.position - Offset) - 1.6f); if (NomiPlus.Tram != null) gap = Mathf.Min(gap, Ahead(pos, f, m.len, NomiPlus.Tram.position - Offset) - 3.8f); }
                int h = m.hint; Vector3 a1 = Along(d, m.s + 4f, ref h), a2 = Along(d, m.s + 11f, ref h) - a1; float bend = a2.sqrMagnitude > 0.01f ? Mathf.Clamp01(1.12f - (1f - Vector3.Dot(a2.normalized, f)) * 2.6f) : 1f, want = Mathf.Min(m.max * slow * Mathf.Max(0.42f, bend), gap <= 0.3f ? 0f : Mathf.Sqrt(2f * 3.6f * gap));
                m.v = Mathf.MoveTowards(m.v, want, dt * (want < m.v ? 9f : 2.4f)); m.s = Mathf.Repeat(m.s + m.v * dt, d.len); m.roll += m.v * dt / m.r * Mathf.Rad2Deg; float hw = m.len * 0.32f; int h0 = m.hint; Vector3 back = Along(d, Mathf.Max(0f, m.s - hw), ref h0); m.hint = h0; Vector3 front = Along(d, Mathf.Min(d.len, m.s + hw), ref h0), dir = front - back; if (dir.sqrMagnitude < 0.01f) dir = f;
                m.t.SetPositionAndRotation(Offset + (front + back) * 0.5f, Quaternion.LookRotation(dir)); if ((pos - me).sqrMagnitude < 90f * 90f) for (int i = 0; i < m.wheels.Length; i++) m.wheels[i].localRotation = Quaternion.AngleAxis(m.roll, Vector3.right) * m.rest[i];
            }
        }

        // ---- things that move in the harbour
        class Crane { public Transform car, hook, ropes; public float off; } class Float { public Transform[] t; public Vector3[] p; public Quaternion[] r; public float seed, roll; public Vector3 at; }
        readonly System.Collections.Generic.List<Crane> cranes = new System.Collections.Generic.List<Crane>(); readonly System.Collections.Generic.List<Float> floats = new System.Collections.Generic.List<Float>(); readonly System.Collections.Generic.List<Transform> gulls = new System.Collections.Generic.List<Transform>(), beams = new System.Collections.Generic.List<Transform>(); AudioSource horn, waves, cry; Transform wheel; Vector3 hub; Quaternion wheel0; readonly System.Collections.Generic.List<Transform> cabins = new System.Collections.Generic.List<Transform>(), spins = new System.Collections.Generic.List<Transform>(); readonly System.Collections.Generic.List<Vector3> cabin0 = new System.Collections.Generic.List<Vector3>(); AudioClip[] cries; float hornIn = 14f, cryIn = 4f; Vector3 lampAt;
        void OpenHarbour()
        {
            Transform lm = transform.Find("Liman"); if (lm == null) return; System.Collections.Generic.List<Transform> all = new System.Collections.Generic.List<Transform>(); foreach (Transform t in lm) all.Add(t); Transform gull = null, beam = null;
            foreach (Transform t in all)
            {
                if (t.name == "marti") gull = t; else if (t.name == "dnm_tekerlek") { wheel = t; hub = t.localPosition; wheel0 = t.localRotation; } else if (t.name == "dnm_kabin") { cabins.Add(t); cabin0.Add(t.localPosition); } else if (t.name == "dnm_ucan") spins.Add(t); else if (t.name == "huzme") beam = t; else if (t.name == "lb_fener") lampAt = t.position + Vector3.up * 24.4f;
                else if (t.name.StartsWith("yuz_")) { Float f = new Float { t = new Transform[t.childCount], p = new Vector3[t.childCount], r = new Quaternion[t.childCount], seed = t.position.x * 0.7f + t.position.z * 0.31f, roll = t.name == "yuz_romork" ? 0.35f : 1f, at = t.position }; for (int i = 0; i < f.t.Length; i++) { f.t[i] = t.GetChild(i); f.p[i] = f.t[i].localPosition; f.r[i] = f.t[i].localRotation; } floats.Add(f); }
                else if (t.name == "vinc_araba") { Transform k = all.Find(q => q.name == "vinc_kanca" && Mathf.Abs(q.position.x - t.position.x) < 1f); if (k != null) { Transform rp = new GameObject("halat").transform; rp.SetParent(lm, false); Material dark = null; foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) foreach (Material m in r.sharedMaterials) if (m != null && m.name.StartsWith("PanelKoyu")) dark = m; if (dark == null) dark = t.GetComponentInChildren<Renderer>(true).sharedMaterial; for (int i = 0; i < 4; i++) { GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(c.GetComponent<Collider>()); c.transform.SetParent(rp, false); c.transform.localPosition = new Vector3(i % 2 == 0 ? -0.9f : 0.9f, 0f, i < 2 ? -2.1f : 2.1f); c.transform.localScale = new Vector3(0.07f, 1f, 0.07f); c.GetComponent<Renderer>().sharedMaterial = dark; } cranes.Add(new Crane { car = t, hook = k, ropes = rp, off = cranes.Count * 19f }); } }
            }
            if (gull != null) for (int i = 0; i < 27; i++) { Transform g = Instantiate(gull.gameObject, lm).transform; g.name = "ucan_marti"; g.gameObject.SetActive(true); gulls.Add(g); }
            if (beam != null) for (int i = 0; i < 2; i++) { Transform g = Instantiate(beam.gameObject, lm).transform; g.name = "isik_huzmesi"; g.position = lampAt; beams.Add(g); }
        }
        static readonly Vector3[] gullAt = { new Vector3(-104f, 13f, 800f), new Vector3(-120f, 17f, 905f), new Vector3(-190f, 21f, 1090f), new Vector3(-70f, 15f, 1010f), new Vector3(-60f, 19f, 640f), new Vector3(200f, 34f, 1150f), new Vector3(-560f, 13f, 838f), new Vector3(-690f, 24f, 930f), new Vector3(-400f, 17f, 880f) };
        void Harbour(float dt, float wnd)
        {
            Vector3 eye0 = Eye0(); float close = Near(eye0); if (cranes.Count + floats.Count + gulls.Count == 0) return; float t = Time.time;
            foreach (Transform b in beams) { bool on = Night > 0.12f || fog > 0.42f; if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on); if (on) b.rotation = Quaternion.Euler(1.2f, t * 24f + (b == beams[0] ? 0f : 180f), 0f); }
            float surf = Surf(eye0); Audio(close, surf, wnd, dt); Guests(eye0, dt);
            // the big wheel (one turn in two minutes, cabins stay upright) and the flying chairs
            if (wheel != null && (wheel.position - eye0).sqrMagnitude < 900f * 900f) { Quaternion q = Quaternion.AngleAxis(t * 3f, Vector3.right); wheel.localRotation = q * wheel0; for (int i = 0; i < cabins.Count; i++) { cabins[i].localPosition = hub + q * (cabin0[i] - hub); cabins[i].localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.8f + i * 1.7f) * 2.2f, Vector3.right) * wheel0; } foreach (Transform s in spins) s.localRotation = Quaternion.AngleAxis(t * 46f, Vector3.up); }
            if (close <= 0f && surf <= 0f && (eye0.x > -200f || eye0.z < Offset.z + 560f)) return;
            if (close > 0f) foreach (Crane c in cranes)
            {
                // over the ship: down, grip, up - to the quay - down, up - back again; one round takes 58 s
                float u = Mathf.Repeat(t * Mathf.Max(0.05f, slow) + c.off, 58f); System.Func<float, float, float> e = (a, b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, u)); float go = e(12f, 25f) - e(43f, 56f), z = Mathf.Lerp(1139f, 1088f, go), y = 32.4f - 1.9f * (e(0f, 3f) - e(7f, 11f)) - 27f * (e(24f, 32f) - e(35f, 43f)), sway = Mathf.Sin(t * 0.9f + c.off) * 0.12f * (32.8f - y) * 0.1f;
                Vector3 p = c.car.localPosition; p.z = z; c.car.localPosition = p; Vector3 h = c.hook.localPosition; h.z = z + sway; h.y = y; c.hook.localPosition = h; c.ropes.localPosition = new Vector3(p.x, (33.6f + y) * 0.5f, z + sway * 0.5f); c.ropes.localScale = new Vector3(1f, Mathf.Max(0.1f, 33.6f - y), 1f);
            }
            foreach (Float f in floats)
            {
                if ((f.at - eye0).sqrMagnitude > 220f * 220f) continue; float k = 0.45f + wnd * 1.5f, y = (Mathf.Sin(t * 0.83f + f.seed) * 0.05f + Mathf.Sin(t * 1.37f + f.seed * 2f) * 0.025f) * k; Quaternion q = Quaternion.Euler(Mathf.Sin(t * 0.7f + f.seed) * 1.1f * k * f.roll, 0f, Mathf.Sin(t * 0.95f + f.seed * 1.7f) * 2.1f * k * f.roll);
                for (int i = 0; i < f.t.Length; i++) { f.t[i].localPosition = f.p[i] + Vector3.up * y; f.t[i].localRotation = q * f.r[i]; }
            }
            for (int i = 0; i < gulls.Count; i++)
            {
                Vector3 c = gullAt[i % gullAt.Length]; float sd = i * 2.37f, r = 14f + (i * 7 % 23), w = (i % 2 == 0 ? 1f : -1f) * 8.2f / r, a = t * w + sd; Vector3 p = c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(t * 0.31f + sd) * 3.5f + i % 4, Mathf.Sin(a) * r * 1.4f), v = new Vector3(-Mathf.Sin(a) * w, 0.04f * Mathf.Cos(t * 0.31f + sd), Mathf.Cos(a) * w * 1.4f); float glide = Mathf.SmoothStep(0f, 1f, Mathf.PerlinNoise(t * 0.28f, sd) * 3f - 1.1f);
                gulls[i].SetPositionAndRotation(Offset + p, Quaternion.LookRotation(v) * Quaternion.Euler(0f, 0f, w > 0f ? 24f : -24f)); gulls[i].localScale = new Vector3(1.15f, Mathf.Lerp(0.55f, 0.15f + 1.05f * Mathf.Sin(t * 13f + sd * 5f), glide), 1.15f);
            }
        }
        class Spot { public Transform at; public string what; public int id; public NomiInsan who; public bool on, inside; }
        System.Collections.Generic.List<Spot> spots; int spotNext, guestN; float guestR = 80f;
        /// <summary>People on the sun beds, benches and in the water: made when the player comes near, gone in the rain and (from the beach) at night.</summary>
        void Guests(Vector3 eye, float dt)
        {
            if (spots == null) { spots = new System.Collections.Generic.List<Spot>(); Transform k = transform.Find("Kisiler"); if (k != null) foreach (Transform q in k) { string w = q.name.Substring(5); spots.Add(new Spot { at = q, inside = w.EndsWith("!"), what = w.TrimEnd('!'), id = spots.Count }); } }
            if (spots.Count == 0) return; bool city = eye.z < Offset.z + 640f && eye.z > Offset.z - 640f; guestR = Lite ? SmartBoard.On ? 28f : 40f : Mathf.Clamp(guestR + (guestN > 150 ? -14f : guestN < 120 ? 7f : 0f) * dt, 38f, 110f); guestN = 0; foreach (Spot q in spots) if (q.on) guestN++;
            int made = 0; for (int i = 0; i < 160; i++)
            {
                Spot s = spots[spotNext++ % spots.Count]; Vector3 to = s.at.position - eye; if (s.inside) to.y *= 6f; float d = to.sqrMagnitude * (city ? 2.2f : s.inside ? 2.6f : 1f); bool sand = s.what == "yat" || s.what == "su", want = d < (s.on ? guestR * guestR * 1.3f : guestR * guestR) && (s.inside || fall < 0.12f && !(sand && Night > 0.35f) && (Night < 0.6f || s.id % 3 == 0 || eye.z < Offset.z - 640f));
                if (want == s.on) continue; if (want && s.who == null) { if (made++ > 0) continue; s.who = NomiInsan.Guest(s.at, s.what, s.id); if (s.who == null) { if (!Lite) spots.Clear(); return; } } s.on = want; if (s.who != null) { if (want) s.who.gameObject.SetActive(true); else { Destroy(s.who.gameObject); s.who = null; } }
            }
            foreach (Spot s in spots) if (s.on && s.who != null && (s.at.position - eye).sqrMagnitude < 55f * 55f) s.who.Live(dt, false);
        }
        /// <summary>Fog horn (two deep notes from the light house), gulls and the wash of the water; all of it is computed, no recordings.</summary>
        void Audio(float close, float surf, float wnd, float dt)
        {
            if (horn == null)
            {
                if (close <= 0f && surf <= 0f) return; GameObject g = new GameObject("LimanSes"); g.transform.SetParent(transform, false); g.transform.position = lampAt; horn = g.AddComponent<AudioSource>(); horn.spatialBlend = 1f; horn.rolloffMode = AudioRolloffMode.Linear; horn.minDistance = 60f; horn.maxDistance = 1300f; horn.dopplerLevel = 0f; const int sr = 22050; float[] d = new float[sr * 5]; float lp = 0f;
                for (int i = 0; i < d.Length; i++) { float x = i / (float)sr, env = Mathf.Clamp01(x / 0.35f) * Mathf.Clamp01((3.4f - x) / 0.5f), hz = x < 2.3f ? 104f : 78f, s = 0f; for (int k = 1; k < 9; k++) s += Mathf.Sin(2f * Mathf.PI * hz * k * x + Mathf.Sin(x * 31f) * 0.05f * k) / k; lp += (s - lp) * 0.16f; d[i] = lp * 0.42f * env; } int echo = (int)(sr * 0.62f); for (int i = echo; i < d.Length; i++) d[i] += d[i - echo] * 0.28f; horn.clip = AudioClip.Create("sis dudugu", d.Length, 1, sr, false); horn.clip.SetData(d, 0);
                GameObject w = new GameObject("LimanDalga"); w.transform.SetParent(transform, false); waves = w.AddComponent<AudioSource>(); waves.loop = true; waves.clip = Noise("dalga", 0.05f, 2.2f, 17); waves.volume = 0f; waves.Play(); cry = w.AddComponent<AudioSource>(); cry.spatialBlend = 0f; cries = new AudioClip[4];
                for (int c = 0; c < 4; c++) { int n = c == 3 ? 5 : 2 + c; float[] q = new float[(int)(sr * (0.34f * n + 0.2f))]; float ph = 0f; for (int i = 0; i < q.Length; i++) { float x = i / (float)sr, u = Mathf.Repeat(x, 0.34f) / 0.30f; if (u >= 1f || x > 0.34f * n) continue; float f = (980f + 80f * c) * (1f + 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f))) * (1f - 0.12f * u); ph += f / sr; float sn = Mathf.Sin(2f * Mathf.PI * ph); q[i] = (sn * 0.55f + Mathf.Sin(4f * Mathf.PI * ph) * 0.3f + Mathf.Sin(6f * Mathf.PI * ph) * 0.18f) * Mathf.Sin(Mathf.PI * u) * 0.35f; } cries[c] = AudioClip.Create("marti" + c, q.Length, 1, sr, false); cries[c].SetData(q, 0); }
            }
            float vol = GameSettings.SfxVolume * (WeatherSystem.PlayerIndoors ? 0.2f : 1f); waves.volume = Mathf.Lerp(waves.volume, Mathf.Max(close * (0.10f + 0.22f * Mathf.Clamp01(wnd)), surf * (0.20f + 0.20f * Mathf.Clamp01(wnd)) * (0.62f + 0.38f * Mathf.Sin(Time.time * 0.75f) * Mathf.Sin(Time.time * 0.31f + 1f))) * vol, 0.05f); hornIn -= dt; cryIn -= dt;
            if (hornIn <= 0f && close > 0f) { hornIn = 47f; if (Night > 0.5f || fog > 0.30f) { horn.volume = 0.75f * vol; horn.Play(); } } if (cryIn <= 0f && Mathf.Max(close, surf) > 0.6f) { cryIn = UnityEngine.Random.Range(4f, 13f); if (Night < 0.6f && fall < 0.3f) { cry.pitch = UnityEngine.Random.Range(0.9f, 1.12f); cry.PlayOneShot(cries[UnityEngine.Random.Range(0, 4)], UnityEngine.Random.Range(0.05f, 0.18f) * vol); } }
        }
    }
}

namespace ViceCity
{
    /// <summary>
    /// Buses and dolmuş of NOMI City: lines with stops, crowded vehicles, the NomiKart, and everything that happens on the way (an aunt who asks for
    /// the seat, loud telephones, a singing group, quarrels). They drive in the normal traffic (see Network and MoveCars).
    /// </summary>
    public partial class NomiCity
    {
        Transit transit; public static void StopTick() { if (I != null && I.transit != null) I.transit.Late(); } public static bool OnBus { get { return I != null && I.transit != null && I.transit.my != null; } }
        const string CardKey = "nomikart_bakiye"; public static float Card { get { return SlotPrefs.GetFloat(CardKey, 4f); } set { SlotPrefs.SetFloat(CardKey, Mathf.Max(0f, value)); } }
        public static string TransitLines() { return I == null || I.transit == null ? "" : I.transit.Describe(); }
        public static bool NearestStop(out string name, out Vector3 at) { name = ""; at = Vector3.zero; return I != null && I.transit != null && I.transit.Nearest(out name, out at); }
        // a stolen bus is an ordinary vehicle with the figures of a bus; it exists only where its model does
        static readonly System.Collections.Generic.Dictionary<string, VehicleDef> busDefs = new System.Collections.Generic.Dictionary<string, VehicleDef>();
        public static bool BusId(string id) { return id != null && id.StartsWith("nomibus_") && id.Length == 11; }
        public static VehicleDef BusDef(string id)
        {
            if (!On || I == null || I.transit == null) return null; VehicleDef d; if (busDefs.TryGetValue(id, out d)) return d; bool mini = id[8] == 'm';
            d = new VehicleDef { id = id, name = mini ? "NOMI Dolmuş" : "NOMI Otobüs", cls = VehicleClass.Truck, maxSpeed = mini ? 125f : 105f, acceleration = mini ? 6f : 5f, handling = mini ? 0.75f : 0.6f, mass = mini ? 3800f : 8500f, width = mini ? 2f : 2.45f, height = mini ? 2.6f : 3f, length = mini ? 7.4f : 11.8f, seats = 2, color = Color.white }; busDefs[id] = d; return d;
        }
        public static void BusLook(Transform root, string id) { if (I != null && I.transit != null) I.transit.Look(root, id[8] == 'm', id[10] - '0'); }
        /// <summary>A piece of street where a squad car can turn up.</summary>
        public static bool RoadRun(Vector3 near, float min, float max, out Vector3 pos, out float yaw)
        {
            pos = near; yaw = 0f; if (I == null || I.lanes.Count == 0) return false; Vector3 q = near - Offset; for (int k = 0; k < 400; k++) { Lane l = I.lanes[I.dice.Next(I.lanes.Count)]; if (l.alley || l.len < 24f) continue; int i = I.dice.Next(l.p.Length - 1); Vector3 a = l.p[i], d = l.p[i + 1] - a; float m = Flat2(a, q); if (m < min || m > max || d.sqrMagnitude < 0.01f) continue; Vector3 w = Offset + a + Vector3.up * 0.2f; if (Physics.CheckSphere(w + Vector3.up * 1.4f, 1.1f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; pos = w; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; return true; } return false;
        }
        /// <summary>7.7: the nearest point of any driving lane and which way it goes.</summary>
        /// <summary>The direction with the longest free view from here: no tree within 3.5 m of the line of sight.</summary>
        public static Quaternion OpenView(Vector3 p, float far = 34f)
        {
            NomiCity c = I; if (c == null || c.things == null || c.stage == null) return Quaternion.identity; System.Collections.Generic.List<Vector3> near = new System.Collections.Generic.List<Vector3>();
            foreach (Thing t in c.things) { string n = c.kinds3[t.k].name; if (t.gone || !n.StartsWith("agac") && !n.StartsWith("palmiye")) continue; Vector3 d = c.stage.TransformPoint(t.p) - p; d.y = 0f; if (d.sqrMagnitude < far * far) near.Add(d); }
            float best = -1f; Quaternion q = Quaternion.identity; for (int a = 0; a < 36; a++) { Quaternion r = Quaternion.Euler(0f, a * 10f, 0f); Vector3 f = r * Vector3.forward, s = r * Vector3.right; float free = far, side = 9f; foreach (Vector3 d in near) { float z = Vector3.Dot(d, f), x = Mathf.Abs(Vector3.Dot(d, s)); if (z < 2f) continue; if (x < 3.5f) free = Mathf.Min(free, z); else side = Mathf.Min(side, x); } if (free + side * 0.5f > best) { best = free + side * 0.5f; q = r; } }
            return q;
        }
        public static bool LaneNear(Vector3 p, out Vector3 at, out float yaw)
        {
            at = p; yaw = 0f; if (I == null || I.lanes.Count == 0) return false; Vector3 q = p - Offset; float best = 1e9f; foreach (Lane l in I.lanes) { if (l.alley) continue; for (int i = 0; i + 1 < l.p.Length; i++) { Vector3 a = l.p[i], d = l.p[i + 1] - a; float x = q.x - a.x, z = q.z - a.z; if (x * x + z * z > 6400f) continue; float k = Mathf.Clamp01((x * d.x + z * d.z) / Mathf.Max(0.001f, d.x * d.x + d.z * d.z)); x -= d.x * k; z -= d.z * k; float m = x * x + z * z; if (m >= best) continue; best = m; at = Offset + a + d * k; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; } } return best < 1e8f;
        }
        static float Flat2(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
        // ---- the same bus for friends online
        public static Transform NetBus(string key) { Bus b = I != null && I.transit != null ? I.transit.NetOf(key) : null; return b != null && b.gone <= 0f ? b.root : null; }
        public static string NetBusKey(Transform seat, out Transform root) { root = null; return I != null && I.transit != null ? I.transit.NetKey(seat, out root) : null; }
        public static System.Collections.Generic.List<string> NetBuses() { return I != null && I.transit != null ? I.transit.NetAll() : new System.Collections.Generic.List<string>(); }
        public static string NetBusState(string key) { Bus b = I != null && I.transit != null ? I.transit.NetOf(key) : null; return b != null ? I.transit.NetState(b) : null; }
        public static void NetBusApply(string key, string[] q) { Bus b = I != null && I.transit != null ? I.transit.NetOf(key) : null; if (b != null && q.Length > 7) I.transit.NetApply(b, q); }
        /// <summary>The player asked the driver to stop right here.</summary>
        public static bool NetPull(string key, bool set) { Bus b = I != null && I.transit != null ? I.transit.NetOf(key) : null; if (b == null) return false; if (set) b.pull = true; return b.pull; }
        public static void QaBus(string line, string what) { if (I != null && I.transit != null) I.transit.Qa(line, what); }

        class Stop { public bool big; public string ad; public Lane lane; public float s, off; public Vector3 pole, right, fwd; public readonly System.Collections.Generic.List<Line> lines = new System.Collections.Generic.List<Line>(); public readonly System.Collections.Generic.List<Per> wait = new System.Collections.Generic.List<Per>(); public Transform root; public int crowd; }
        class Line { public string no, ad; public bool mini; public float fare; public int look; public float[] via; public string[] names; public readonly System.Collections.Generic.List<Lane> way = new System.Collections.Generic.List<Lane>(); public readonly System.Collections.Generic.List<int> at = new System.Collections.Generic.List<int>(); public readonly System.Collections.Generic.List<Stop> stops = new System.Collections.Generic.List<Stop>(); }
        class Per { public NomiInsan h; public Transform t; public int seed, place = -1, kind; public readonly System.Collections.Generic.List<Vector3> path = new System.Collections.Generic.List<Vector3>(); public int leg, enter = -1; public bool leaving; public string pose = "otur"; }
        [System.Serializable] class Plan { public string ad = ""; public float L = 0, W = 0, H = 0, r = 0; public float[] koltuk = null, ayakta = null, teker = null, levha = null, kapi = null, surucu = null, akbil = null; }
        [System.Serializable] class Plans { public Plan[] arac = null; }

        class Bus
        {
            public Line l; public Plan p; public Mover m; public Transform root; public int at, next; public bool open; public float door, dwell; public readonly System.Collections.Generic.List<Transform> leaf = new System.Collections.Generic.List<Transform>(); public readonly System.Collections.Generic.List<Vector3> leafAt = new System.Collections.Generic.List<Vector3>();
            public readonly System.Collections.Generic.List<Vector3> place = new System.Collections.Generic.List<Vector3>(); public readonly System.Collections.Generic.List<float> yaw = new System.Collections.Generic.List<float>(); public int seats; public Per[] who; public Per driver; public AudioSource engine; public bool asked, pull, pulled; public float gone, fix; public string key = ""; public Vehicle car; public TextMesh inside;
            public readonly System.Collections.Generic.List<Per> walkers = new System.Collections.Generic.List<Per>();
            public Stop Goal { get { return l.stops[next]; } }
            /// <summary>The next lane of the line.</summary>
            public Turn Way() { Lane a = l.way[at], b = l.way[(at + 1) % l.way.Count]; foreach (Turn t in a.outs) if (t.to == b) return t; return a.outs.Count > 0 ? a.outs[0] : null; }
            public Turn Step() { at = (at + 1) % l.way.Count; return Way(); }
            public bool HereStop { get { return l.at[next] == at && m.lane == Goal.lane; } }
            /// <summary>Metres to the point where it has to stop.</summary>
            public float Hold() { if (dwell > 0f || open || door > 0.02f) return 0f; if (pull && m.lane != null && m.lane.turn == null && m.lane.len - m.s > 10f) return 0f; return HereStop ? Mathf.Max(0f, Goal.s - m.s) : 999f; }
            public float Side(Lane q, float s) { foreach (Stop g in new[] { Goal, l.stops[(next + l.stops.Count - 1) % l.stops.Count] }) if (q == g.lane) { float d = Mathf.Abs(s - g.s); if (d < 20f) return g.off * Mathf.SmoothStep(0f, 1f, (20f - d) / 13f); } return 0f; }
            public int Free(bool seat) { int n = 0; for (int i = seat ? 0 : seats; i < (seat ? seats : who.Length); i++) if (who[i] == null) n++; return n; }
            public Vector3 Door(int i) { return new Vector3(p.W * 0.5f, Floor, -(p.kapi[i * 3] + p.kapi[i * 3 + 1]) * 0.5f); }
            public int Doors { get { return p.kapi.Length / 3; } }
            public float Floor { get { return p.akbil[2]; } }
        }

        class Transit
        {
            readonly NomiCity c; readonly System.Collections.Generic.List<Line> lines = new System.Collections.Generic.List<Line>(); readonly System.Collections.Generic.List<Stop> stops = new System.Collections.Generic.List<Stop>(); readonly System.Collections.Generic.List<Bus> buses = new System.Collections.Generic.List<Bus>(); readonly System.Collections.Generic.Dictionary<Lane, Stop> byLane = new System.Collections.Generic.Dictionary<Lane, Stop>();
            readonly Transform parts; Plans plans; int seed = 4000; System.Random r = new System.Random(77); int made;
            public Transit(NomiCity c)
            {
                this.c = c; parts = c.transform.Find("Parca"); TextAsset ta = Resources.Load<TextAsset>("NomiSehir/arac"); if (parts == null || ta == null || c.lanes.Count == 0) return; plans = JsonUtility.FromJson<Plans>(ta.text); Physics.SyncTransforms();
                L("DTB", "DENİZ - TEPE - BULVAR", false, 2f, 0, new[] { 520f, -742f, 330f, -390f, 14f, -60f, -410f, 370f, 204f, 460f, 360f, 740f }, "ALTIN SAHİL", "AŞAĞI MAHALLE", "SİS MEYDANI", "TEPE MEYDANI", "TEPE PARKI", "LUNAPARK");
                L("30D", "LİMAN - SANAYİ", false, 2f, 1, new[] { -300f, -728f, -159f, -370f, -62f, -10f, -330f, 740f, -430f, 1000f, -85f, 1200f }, "SİSLİ LİMAN", "HAVUZLU PARK", "SİS MEYDANI", "DEMİR VADİ FABRİKASI", "SANAYİ", "ŞEHİR HASTANESİ");
                L("25E", "ESKİ ŞEHİR - AVM", false, 2f, 2, new[] { -540f, -20f, -230f, 170f, 40f, 640f, -85f, 740f, 155f, -190f }, "ULU CAMİ", "ÇARŞI", "KUZEY BULVARI", "NOMI PARK AVM", "SAAT KULESİ");
                L("19N", "ÇEVRE YOLU RİNG", false, 2f, 0, new[] { 620f, -300f, 482f, 330f, -100f, 470f, -620f, 200f, -620f, -300f, 0f, -628f }, "DOĞU ÇEVRE", "GÜNDOĞDU", "KUZEY KAPI", "BATI ÇEVRE", "ESKİ ŞEHİR ALTI", "RIHTIM");
                L("HVL", "MEYDAN - HAVALİMANI", false, 3f, 2, new[] { -62f, -20f, 40f, 560f, 40f, 1100f, 180f, 1330f, -180f, 1330f }, "SİS MEYDANI", "BULVAR SONU", "SİS EJDERİ", "HAVALİMANI", "HAVALİMANI OTOPARKI");
                L("D1", "MEYDAN - LUNAPARK", true, 1.5f, 0, new[] { -40f, 10f, 482f, 300f, 655f, 960f, 230f, 1200f }, "SİS MEYDANI", "GÜNDOĞDU", "LUNAPARK DOĞU KAPI", "KUZEY OTELLERİ");
                L("D2", "SAHİL - ÇARŞI", true, 1.5f, 1, new[] { 440f, -742f, 155f, -200f, -200f, 140f, -159f, -400f }, "ALTIN SAHİL", "SAAT KULESİ", "ÇARŞI", "HAVUZLU PARK");
                foreach (Stop s in stops) Pole(s); foreach (Line l in lines) for (int i = 0; i < 2; i++) Make(l, i); Debug.Log("[Ulasim] hat " + lines.Count + " durak " + stops.Count + " arac " + buses.Count);
            }

            // ------------------------------------------------------------------ lines and stops
            void L(string no, string ad, bool mini, float fare, int look, float[] via, params string[] names)
            {
                Line l = new Line { no = no, ad = ad, mini = mini, fare = fare, look = look, via = via, names = names }; System.Collections.Generic.List<Lane> key = new System.Collections.Generic.List<Lane>(); for (int i = 0; i + 1 < via.Length; i += 2) { Lane q = Close(L0(via[i], via[i + 1])); if (q != null && (key.Count == 0 || key[key.Count - 1] != q)) key.Add(q); }
                if (key.Count < 2) return; for (int i = 0; i < key.Count; i++) { System.Collections.Generic.List<Lane> leg = Path(key[i], key[(i + 1) % key.Count]); if (leg == null) { Debug.LogWarning("[Ulasim] yol yok " + no + " " + i); return; } leg.RemoveAt(leg.Count - 1); l.way.AddRange(leg); }
                float since = 0f; for (int i = 0; i < l.way.Count; i++) { Lane q = l.way[i]; int k = key.IndexOf(q); since += q.len; if (!Fit(q) || k < 0 && since < 300f) continue; since = 0f; Stop s; if (!byLane.TryGetValue(q, out s)) { s = NewStop(q); if (k >= 0 && k < names.Length) { s.ad = names[k]; s.big = true; } stops.Add(s); byLane[q] = s; } if (!s.lines.Contains(l)) s.lines.Add(l); l.at.Add(i); l.stops.Add(s); }
                if (l.stops.Count > 1) lines.Add(l);
            }
            static bool Fit(Lane q) { return q.len > 46f && !q.alley && q.turn == null; }
            Lane Close(Vector3 p) { Lane best = null; float b = 1e9f; foreach (Lane q in c.lanes) if (Fit(q) && !(Twin(q) && q.side == 0)) for (int i = 0; i < q.p.Length; i++) { float d = (q.p[i] - p).sqrMagnitude; if (d < b) { b = d; best = q; } } return best; }
            bool Twin(Lane a) { foreach (Lane q in c.lanes) if (q.edge == a.edge && q.side == 1) return true; return false; }
            System.Collections.Generic.List<Lane> Path(Lane a, Lane b)
            {
                System.Collections.Generic.Dictionary<Lane, float> cost = new System.Collections.Generic.Dictionary<Lane, float> { { a, 0f } }; System.Collections.Generic.Dictionary<Lane, Lane> via = new System.Collections.Generic.Dictionary<Lane, Lane>(); System.Collections.Generic.Queue<Lane> todo = new System.Collections.Generic.Queue<Lane>(); todo.Enqueue(a); int n = 0;
                while (todo.Count > 0 && n++ < 200000) { Lane q = todo.Dequeue(); float k = cost[q]; foreach (Turn t in q.outs) { Lane w = t.to; if (w.alley) continue; float v = k + w.len + t.path.len + (w.edge == q.edge ? 400f : 0f) + (w.weight < 1f ? 0f : w.weight > 2f ? -0.1f * w.len : 0f), old; if (!cost.TryGetValue(w, out old) || v < old - 0.01f) { cost[w] = v; via[w] = q; todo.Enqueue(w); } } }
                if (!via.ContainsKey(b)) return null; System.Collections.Generic.List<Lane> o = new System.Collections.Generic.List<Lane> { b }; Lane x = b; while (x != a && o.Count < 500) { x = via[x]; o.Add(x); } o.Reverse(); return o;
            }
            Stop NewStop(Lane q)
            {
                Stop s = new Stop { lane = q, s = q.len * 0.5f }; int h = 0; Vector3 p = Along(q, s.s, ref h), f = (Along(q, Mathf.Min(s.s + 1f, q.len - 0.01f), ref h) - p).normalized; s.fwd = f; s.right = new Vector3(f.z, 0f, -f.x); float kerb = 4.6f; bool found = false; p.y = 0f;
                for (float d = 1.6f; d < 9.5f && !found; d += 0.12f) { foreach (RaycastHit hit in Physics.RaycastAll(Offset + p + s.right * d + Vector3.up * 1.2f, Vector3.down, 1.6f)) { float y = hit.point.y - Offset.y; if (y > 0.07f && y < 0.32f && hit.normal.y > 0.9f && hit.collider.attachedRigidbody == null) { kerb = d; found = true; break; } } }
                s.off = Mathf.Clamp(kerb - 1.55f, 0f, 5.5f); s.pole = p + s.right * (kerb + 0.75f) + f * 5.6f; int e = 0; string q0; Vector3 w = Offset + p; q0 = c.StreetOf(-p.x, -p.z); s.ad = q0; foreach (Stop o in stops) if (o.ad == q0 || o.ad.StartsWith(q0 + " ")) e++; if (e > 0) s.ad = q0 + " " + (e + 1); s.crowd = 2 + r.Next(5);
                // the parked cars leave the place to the bus
c.Clear(p, f, s.right, kerb); return s;
            }
            void Pole(Stop s)
            {
                Transform shelter = s.big ? c.transform.Find("Depo/durak") : null; if (shelter != null) { GameObject g = Instantiate(shelter.gameObject, c.transform); g.name = "Durak evi"; g.transform.localPosition = s.pole + s.right * 1.55f - s.fwd * 6.5f + Vector3.up * 0.13f; g.transform.localRotation = Quaternion.LookRotation(-s.right); g.SetActive(true); }
                Transform t = Part("kzm_durak", c.transform, s.pole + Vector3.up * 0.13f, Mathf.Atan2(s.fwd.x, s.fwd.z) * Mathf.Rad2Deg); s.root = t; t.name = "Durak " + s.ad; string a = ""; foreach (Line l in s.lines) a += (a.Length > 0 ? "  " : "") + l.no; for (int i = 0; i < 2; i++) { Text(t, s.ad, new Vector3(0f, 2.23f, i == 0 ? 0.04f : -0.04f), i == 0 ? 180f : 0f, 0.62f, 0.10f, Color.white); Text(t, a, new Vector3(0f, 1.62f, i == 0 ? 0.04f : -0.04f), i == 0 ? 180f : 0f, 0.36f, 0.10f, new Color(0.05f, 0.12f, 0.35f)); }
            }
            Transform Part(string name, Transform par, Vector3 at, float yaw)
            {
                Transform h = new GameObject(name).transform; h.SetParent(par, false); h.localPosition = at; h.localRotation = Quaternion.Euler(0f, yaw, 0f); Transform src = parts.Find(name); if (src == null) { Debug.LogWarning("[Ulasim] parca yok " + name); return h; } GameObject g = Instantiate(src.gameObject, h, false); g.transform.localPosition = Vector3.zero; g.SetActive(true); return h;
            }
            static TextMesh Text(Transform par, string text, Vector3 p, float yaw, float w, float h, Color col)
            {
                GameObject g = new GameObject("Yazi"); g.transform.SetParent(par, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); TextMesh tm = g.AddComponent<TextMesh>(); tm.font = UITheme.Display; tm.fontSize = 96; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = col; tm.text = text;
                g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(tm.font); g.AddComponent<WorldTextFit>().Target = new Vector2(w, h); return tm;
            }

            // ------------------------------------------------------------------ vehicles
            void Make(Line l, int n)
            {
                Plan p = System.Array.Find(plans.arac, q => q.ad == (l.mini ? "dolmus" : "otobus")); string kind = l.mini ? "dolmus" : "otobus"; Bus b = new Bus { l = l, p = p }; b.root = new GameObject("Hat " + l.no + " " + (n + 1)).transform; b.root.SetParent(c.transform.Find("Araclar"), false);
                Part("kzm_" + kind + "_" + "abc"[l.look], b.root, Vector3.zero, 0f); Mover m = new Mover { t = b.root, max = l.mini ? 12f : 10.5f, len = l.mini ? 8.2f : 12.4f, r = p.r, bus = b }; m.rb = b.root.gameObject.AddComponent<Rigidbody>(); m.rb.isKinematic = true; b.m = m;
                System.Action<Vector3, Vector3> box = (a, d) => { BoxCollider k = b.root.gameObject.AddComponent<BoxCollider>(); k.center = a; k.size = d; }; box(new Vector3(0f, p.H * 0.5f + 0.15f, 0f), new Vector3(p.W, p.H - 0.35f, p.L));
                System.Collections.Generic.List<Transform> wh = new System.Collections.Generic.List<Transform>(); for (int i = 0; i + 2 < p.teker.Length; i += 3) wh.Add(Part("kzm_tkr_" + kind, b.root, new Vector3(-p.teker[i], p.teker[i + 2], -p.teker[i + 1]), 0f)); m.wheels = wh.ToArray(); m.rest = new Quaternion[wh.Count]; for (int i = 0; i < wh.Count; i++) m.rest[i] = Quaternion.identity;
                for (int i = 0; i < b.Doors; i++) { float a = p.kapi[i * 3], z = p.kapi[i * 3 + 1], w = (z - a) * 0.5f; for (int k = 0; k < 2; k++) { Vector3 at = new Vector3(p.W * 0.5f - 0.02f, b.Floor + 0.01f, -(a + w * (k + 0.5f))); Transform t = Part("kzm_kapi_" + kind, b.root, at, 90f); t.localScale = new Vector3(w / (l.mini ? 0.5f : 0.6f), 1f, 1f); b.leaf.Add(t); b.leafAt.Add(at); } }
                for (int i = 0; i + 4 < p.levha.Length; i += 5) Text(b.root, i == 0 || i == 15 ? l.no + (l.mini ? "" : "   " + l.ad) : l.no + "  " + l.ad, new Vector3(-p.levha[i], p.levha[i + 2], -p.levha[i + 1]), 180f - p.levha[i + 3], p.levha[i + 4], 0.22f, new Color(1f, 0.66f, 0.10f)); if (!l.mini) b.inside = Text(b.root, "NOMI", new Vector3(0f, p.H - 0.385f, 3.83f), 0f, 0.92f, 0.13f, new Color(1f, 0.66f, 0.10f));
                for (int i = 0; i + 3 < p.koltuk.Length; i += 4) { b.place.Add(new Vector3(-p.koltuk[i], p.koltuk[i + 2] + 0.02f, -p.koltuk[i + 1] + 0.02f)); b.yaw.Add(-p.koltuk[i + 3]); } b.seats = b.place.Count; for (int i = 0; i + 3 < p.ayakta.Length; i += 4) { b.place.Add(new Vector3(-p.ayakta[i], p.ayakta[i + 2] + 0.01f, -p.ayakta[i + 1])); b.yaw.Add(-p.ayakta[i + 3] * Mathf.Rad2Deg); }
                b.who = new Per[b.place.Count]; for (int i = 0; i < b.who.Length; i++) if (r.NextDouble() < (i < b.seats ? 0.86 : 0.5)) b.who[i] = New(i, b); b.driver = New(-1, b); b.driver.pose = "sofor";
                b.engine = b.root.gameObject.AddComponent<AudioSource>(); b.engine.clip = Sound("motor"); b.engine.loop = true; b.engine.spatialBlend = 1f; b.engine.minDistance = 5f; b.engine.maxDistance = 60f; b.engine.rolloffMode = AudioRolloffMode.Linear; b.engine.dopplerLevel = 0f; b.engine.playOnAwake = false; b.engine.outputAudioMixerGroup = null;
                b.next = n * l.stops.Count / 2; b.at = (l.at[b.next] + l.way.Count - 1) % l.way.Count; for (int k = 0; k < l.way.Count; k++) { if (Put(b, l.way[b.at].len * 0.35f)) break; b.at = (b.at + l.way.Count - 1) % l.way.Count; } c.flow.Add(m); c.movers.Add(m); b.key = "otb:" + buses.Count; buses.Add(b);
            }
            Per New(int place, Bus b) { return new Per { seed = seed++, place = place, pose = place >= b.seats ? r.Next(3) == 0 ? "telefon" : "tut" : r.Next(6) == 0 ? "telefon2" : "otur" }; }
            /// <summary>Puts the bus on the lane l.way[at] at a free place.</summary>
            bool Put(Bus b, float s)
            {
                Mover m = b.m; Lane q = b.l.way[b.at]; foreach (Mover o in q.cars) if (o != m && Mathf.Abs(o.s - s) < (o.len + m.len) * 0.5f + 3f) return false; c.Leave(m); int i = 0; while (i < q.cars.Count && q.cars[i].s > s) i++; q.cars.Insert(i, m); m.lane = q; m.s = s; m.hint = 0; m.v = 5f; m.stuck = 0f; m.way = b.Way(); c.Show(m, Vector3.one * 1e5f); return true;
            }

            // ------------------------------------------------------------------ every frame
            public void Tick(float dt)
            {
                PlayerController pl = GameManager.I != null ? GameManager.I.Player : null; if (pl == null || buses.Count == 0) return; Vector3 me = pl.transform.position; Camera cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : me; made = 0;
                foreach (Bus b in buses) Run(b, dt, eye, me); foreach (Stop s in stops) Wait(s, dt, eye); Mine(pl, dt);
            }
            /// <summary>Called after the city itself, so that the line at the bottom of the screen stays.</summary>
            public void Late() { PlayerController pl = GameManager.I != null ? GameManager.I.Player : null; if (pl != null && my == null && buses.Count > 0 && Time.deltaTime > 0f) AtStop(pl, Time.deltaTime); }
            public Bus NetOf(string key) { foreach (Bus b in buses) if (b.key == key) return b; return null; }
            public string NetKey(Transform seat, out Transform root) { root = null; if (my == null || seat != anchor) return null; root = my.root; return my.key; }
            public System.Collections.Generic.List<string> NetAll() { System.Collections.Generic.List<string> l = new System.Collections.Generic.List<string>(); foreach (Bus b in buses) if (b.gone <= 0f) l.Add(b.key); return l; }
            public string NetState(Bus b) { Mover m = b.m; if (b.gone > 0f || m.lane == null) return null; return b.at + "|" + OnlineFun.F(m.s) + "|" + OnlineFun.F(m.v) + "|" + b.next + "|" + ((b.open ? 1 : 0) + (b.pull ? 2 : 0) + (m.lane.turn != null ? 8 : 0)) + "|" + OnlineFun.F(b.dwell); }
            public void NetApply(Bus b, string[] q)
            {
                Mover m = b.m; int n = b.l.way.Count, at = (int)OnlineFun.N0(q[2]), nx = (int)OnlineFun.N0(q[5]), fl = (int)OnlineFun.N0(q[6]); float s = OnlineFun.N0(q[3]), sp = OnlineFun.N0(q[4]), dw = OnlineFun.N0(q[7]); if (b.gone > 0f || m.lane == null || at < 0 || at >= n || nx < 0 || nx >= b.l.stops.Count) return;
                if ((fl & 2) != 0) b.pull = true; if (b.open) { if ((fl & 1) != 0) b.dwell = dw; else if (sp > 1f && b.dwell > 0.6f) b.dwell = 0.4f; } if ((fl & 8) != 0 || m.lane.turn != null) return;
                float e; if (at == b.at) e = s + sp * 0.12f - m.s; else { e = 1e9f; float d = m.lane.len - m.s; int i = b.at; for (int k = 0; k < 4; k++) { i = (i + 1) % n; d += 14f; if (i == at) { e = d + s; break; } d += b.l.way[i].len; } d = m.s; i = b.at; for (int k = 0; k < 4 && e > 1e8f; k++) { i = (i + n - 1) % n; Lane w = b.l.way[i]; d += 14f; if (i == at) { e = -(d + w.len - s); break; } d += w.len; } }
                if (Mathf.Abs(e) > 45f) { if (b.open) return; int a0 = b.at, n0 = b.next; b.at = at; b.next = nx; if (!Put(b, Mathf.Clamp(s, 0f, b.l.way[at].len - 1f))) { b.at = a0; b.next = n0; } else { m.v = sp; b.fix = 0f; } return; }
                if (at != b.at) return; b.fix = Mathf.Abs(e) < 0.4f ? 0f : e; if (!b.open && b.door <= 0.02f && b.dwell <= 0f) b.next = nx;
            }
            void Run(Bus b, float dt, Vector3 eye, Vector3 me)
            {
                if (b.fix != 0f && b.m.lane != null && !b.open) { float k = b.fix * Mathf.Min(1f, dt * 2.5f); b.m.s = Mathf.Clamp(b.m.s + k, 0f, b.m.lane.len - 0.3f); b.fix -= k; }
                if (NetSession.Playing && OnlineFun.With(b.key).Count > 0) for (int i = 0; i < b.who.Length; i++) { Per p = b.who[i]; if (p != null && p != mark && OnlineFun.Taken(b.key, b.place[i])) { b.walkers.Remove(p); Kill(p); b.who[i] = null; } }
                if (b.gone > 0f) { if (Time.time - b.gone > 20f && (b.car == null || (b.car.transform.position - me).magnitude > 260f)) Again(b); return; }
                if (b.pull && b.m.v < 0.25f && !b.open && b.door <= 0.02f && b.m.lane != null && b.m.lane.turn == null) { b.open = b.pulled = true; b.dwell = 7f; Play(b, "hava", 0.7f); }
                if (b == my || b == called) { Mover q = b.m; if (q.lane != null && q.lane.turn == null && q.lane.len - q.s < 75f && !(b.HereStop && q.s < b.Goal.s - 1f)) { Cross x = c.crosses[q.lane.to]; if (x.kind == 1 && (x.prio == q.lane.gate || Time.time > x.prioTill)) { x.prio = q.lane.gate; x.prioTill = Time.time + 0.6f; } } }
                float d = (b.root.position - eye).magnitude; bool near = b == my || d < (b.driver.h != null ? 85f : 70f); Mover m = b.m;
                if (b.door <= 0.02f && !b.open && b.HereStop && m.v < 0.25f && Mathf.Abs(b.Goal.s - m.s) < 0.6f && b.dwell <= 0f) { b.open = true; b.dwell = near ? 9f : 3f; if (near) Play(b, "hava", 0.7f); Change(b, near); }
                if (b.open) { b.dwell -= dt; if (b.dwell < 0.5f && near && b.walkers.Count > 0 && b.dwell > -14f) { } else if (b.dwell <= 0f && !(near && Asking(b, me))) { b.open = false; b.dwell = 0f; if (near) Play(b, "hava", 0.6f); foreach (Per p in b.walkers) End(b, p); b.walkers.Clear(); if (!b.pulled) b.next = (b.next + 1) % b.l.stops.Count; b.asked = b.pull = b.pulled = false; } }
                b.door = Mathf.MoveTowards(b.door, b.open ? 1f : 0f, dt * 1.1f); if (near || b.door < 1f) for (int i = 0; i < b.leaf.Count; i++) { float k = Mathf.SmoothStep(0f, 1f, b.door), w = Mathf.Abs(b.p.kapi[i / 2 * 3 + 1] - b.p.kapi[i / 2 * 3]) * 0.5f; b.leaf[i].localPosition = b.leafAt[i] + new Vector3(Mathf.Min(1f, k * 4f) * 0.085f, 0f, (i % 2 == 0 ? 1f : -1f) * k * w * 0.92f); }
                if (b.inside != null && near) { string t = b.asked ? "DURACAK" : b.Goal.ad; if (b.inside.text != t) { b.inside.text = t; WorldTextFit w = b.inside.GetComponent<WorldTextFit>(); if (w != null) { Vector2 size = w.Target; DestroyImmediate(w); b.inside.transform.localScale = Vector3.one; b.inside.gameObject.AddComponent<WorldTextFit>().Target = size; } } }
                bool hear = d < 60f; if (hear && !b.engine.isPlaying) b.engine.Play(); else if (!hear && b.engine.isPlaying) b.engine.Stop(); if (hear) { b.engine.volume = (b == my ? 0.30f : 0.42f) * GameSettings.SfxVolume; b.engine.pitch = Mathf.Lerp(b.engine.pitch, 0.78f + m.v * 0.055f, dt * 2f); }
                // people
                Body(b, b.driver, near, new Vector3(-b.p.surucu[0], b.p.surucu[2] + 0.02f, -b.p.surucu[1]), 0f); for (int i = 0; i < b.who.Length; i++) { Per p = b.who[i]; if (p == null || p == mark || p.enter >= 0 || p.leaving) continue; Body(b, p, near && (b == my || d < 45f || i % 2 == 0), b.place[i], b.yaw[i]); }
                for (int i = b.walkers.Count - 1; i >= 0; i--) if (Walk(b, b.walkers[i], dt)) b.walkers.RemoveAt(i); if (near) { foreach (Per p in b.who) if (p != null && p != mark && p.h != null) p.h.Live(dt, b == my); if (b.driver.h != null) b.driver.h.Live(dt, b == my); }
            }
            void Body(Bus b, Per p, bool on, Vector3 at, float yaw)
            {
                if (on && p.h == null) { if (made >= 2) return; made++; if (p.t == null) { p.t = new GameObject("yolcu").transform; p.t.SetParent(b.root, false); } p.t.localPosition = at; p.t.localRotation = Quaternion.Euler(0f, yaw, 0f); p.h = NomiInsan.Guest(p.t, p.pose, p.seed, p.kind == 1 ? "k5" : p.kind == 2 ? "e4" : null); }
                else if (!on && p.h != null) { Destroy(p.t.gameObject); p.h = null; p.t = null; }
            }
            static void Kill(Per p) { if (p.t != null) Destroy(p.t.gameObject); p.t = null; p.h = null; }

            /// <summary>People get off and get on at a stop.</summary>
            void Change(Bus b, bool near)
            {
                Stop s = b.Goal; int off = 0; for (int i = 0; i < b.who.Length; i++) { Per p = b.who[i]; if (p == null || p == mark || p.kind == 1 && b == my) continue; if (r.NextDouble() < 0.16 && off < 7) { off++; b.who[i] = null; if (near && p.h != null) { p.leaving = true; p.leg = 0; p.path.Clear(); Out(b, p, i); p.h.Do("git"); b.walkers.Add(p); } else Kill(p); } }
                int on = Mathf.Min(s.wait.Count > 0 ? s.wait.Count : s.crowd, b.Free(true) + b.Free(false) - (b == my || my == null && near ? 0 : 1)); System.Collections.Generic.List<Per> q = new System.Collections.Generic.List<Per>(); for (int i = 0; i < on; i++) { Per p; if (s.wait.Count > 0) { p = s.wait[0]; s.wait.RemoveAt(0); } else p = new Per { seed = seed++ }; q.Add(p); } s.crowd = 1 + r.Next(5);
                if (b == my && auntIn <= 0 && mySeat >= 0 && q.Count > 0) { foreach (Per p in q) if (p.kind == 0 && p.h == null) { p.kind = 1; aunt = p; break; } if (aunt == null) { Per p = q[0]; if (p.h != null) Kill(p); p.kind = 1; aunt = p; } }
                int nth = 0; foreach (Per p in q)
                {
                    int to = -1; if (p != aunt) for (int i = 0; i < b.seats && to < 0; i++) { int k = (i * 7 + p.seed) % b.seats; if (b.who[k] == null && k != mySeatOn(b)) to = k; } if (to < 0) { float best = 1e9f; for (int i = b.seats; i < b.who.Length; i++) if (b.who[i] == null && !(b == my && i == myStand)) { float dd = p == aunt ? (b.place[i] - anchor.localPosition).sqrMagnitude : i; if (dd < best) { best = dd; to = i; } } } if (to < 0) { if (p == aunt) aunt = null; Kill(p); continue; }
                    b.who[to] = p; p.place = to; p.pose = New(to, b).pose; if (p == aunt) p.pose = "tut"; if (!near) { Kill(p); continue; }
                    if (p.t == null) { if (made > 6) continue; p.t = new GameObject("yolcu").transform; p.t.SetParent(b.root, false); p.t.position = Offset + s.pole + s.right * (0.6f + nth * 0.3f) - s.fwd * (nth * 0.6f - 0.5f); } if (p.h == null) p.h = NomiInsan.Guest(p.t, "git", p.seed, p.kind == 1 ? "k5" : null); else p.h.Do("git"); if (p.h == null) { Kill(p); continue; }
                    p.t.SetParent(b.root, true); p.enter = nth; p.leg = 0; p.path.Clear(); int door = b.Doors > 1 && nth % 4 == 3 ? 1 : 0; Vector3 g = b.Door(door); g.y = 0.15f; p.path.Add(g + new Vector3(0.75f, 0f, 0f)); g.y = b.Floor; g.x -= 0.35f; p.path.Add(g); if (door == 0) p.path.Add(new Vector3(0.12f, b.Floor, g.z)); p.path.Add(new Vector3(0f, b.Floor, b.place[to].z)); p.path.Add(b.place[to]); b.walkers.Add(p); nth++;
                }
            }
            int mySeatOn(Bus b) { return b == my ? mySeat : -1; }
            void Out(Bus b, Per p, int from) { int door = b.Doors > 1 ? 1 + r.Next(b.Doors - 1) : 0; Vector3 g = b.Door(door); p.path.Add(new Vector3(0f, b.Floor, b.place[from].z)); p.path.Add(new Vector3(0f, b.Floor, g.z)); p.path.Add(new Vector3(g.x - 0.2f, b.Floor, g.z)); p.path.Add(new Vector3(g.x + 1.1f, 0.14f, g.z)); p.path.Add(new Vector3(g.x + 1.9f, 0.14f, g.z - 9f - r.Next(8))); }
            bool Walk(Bus b, Per p, float dt)
            {
                if (p.h == null) { End(b, p); return true; } if (p.enter > 0) { float w = b.dwell; p.enter = w < 9f - p.enter * 0.55f ? 0 : p.enter; p.h.Do("bekle"); p.h.Live(dt, true); return false; } Vector3 to = p.path[p.leg], d = to - p.t.localPosition; float step = (p.leaving ? 1.5f : 1.7f) * dt; p.h.Do("git"); if (d.magnitude <= step) { p.t.localPosition = to; if (++p.leg >= p.path.Count) { End(b, p); return true; } } else p.t.localPosition += d.normalized * step;
                Vector3 f = d; f.y = 0f; if (f.sqrMagnitude > 0.001f) p.t.localRotation = Quaternion.RotateTowards(p.t.localRotation, Quaternion.LookRotation(f), 420f * dt); p.h.Live(dt, true); return false;
            }
            void End(Bus b, Per p) { p.enter = -1; if (p.leaving) { Kill(p); return; } if (p.t != null && p.place >= 0) { p.t.localPosition = b.place[p.place]; p.t.localRotation = Quaternion.Euler(0f, b.yaw[p.place], 0f); if (p.h != null) p.h.Do(p.pose); } }

            /// <summary>The people who wait at the stops.</summary>
            void Wait(Stop s, float dt, Vector3 eye)
            {
                float d = (Offset + s.pole - eye).sqrMagnitude; if (d > 75f * 75f) { if (s.wait.Count > 0) { foreach (Per p in s.wait) Kill(p); s.wait.Clear(); } return; }
                if (s.wait.Count < s.crowd && made < 2) { made++; int i = s.wait.Count; Per p = new Per { seed = seed++ }; p.t = new GameObject("bekleyen").transform; p.t.SetParent(c.transform, false); p.t.localPosition = s.pole + s.right * (0.25f + (i % 2) * 0.8f) - s.fwd * (1.1f + i * 0.85f) + Vector3.up * 0.12f; p.t.localRotation = Quaternion.LookRotation(-s.right + s.fwd * ((float)r.NextDouble() - 0.3f)); p.h = NomiInsan.Guest(p.t, r.Next(3) == 0 ? "telefon" : "bekle", p.seed); s.wait.Add(p); }
                foreach (Per p in s.wait) if (p.h != null) p.h.Live(dt, false);
            }

            // ------------------------------------------------------------------ the player at the stop
            Bus called; float hold; string board = ""; float boardAt;
            void AtStop(PlayerController pl, float dt)
            {
                if (pl.CurrentVehicle != null || pl.FunSeat != null || GameManager.I.Hud == null || Time.time < offAt + 1.5f) return; Vector3 me = pl.transform.position;   // the key that got the player off must not take him aboard again
                foreach (Bus b in buses) if (b.open && b.door > 0.8f)
                {
                    if (Flat(me, b.root.TransformPoint(b.Door(0) + Vector3.right * 0.7f)) < 2.6f) { GameManager.I.Hud.SetPrompt("[E]  " + b.l.no + " · " + b.l.ad + (b.l.mini ? "   (nakit $" + b.l.fare.ToString("0.0") + ")" : "   (NomiKart $" + b.l.fare.ToString("0") + "  ·  bakiyen $" + Card.ToString("0") + ")")); if (GInput.GetKeyDown(KeyCode.E)) Board(b, 0); return; }
                    if (b.Doors > 1 && Flat(me, b.root.TransformPoint(b.Door(1) + Vector3.right * 0.7f)) < 2.2f) { GameManager.I.Hud.SetPrompt("[E]  Orta kapıdan kaçak bin"); if (GInput.GetKeyDown(KeyCode.E)) Board(b, 1); return; }
                }
                Stop s = null; foreach (Stop q in stops) if (Flat(me, Offset + q.pole) < 7f) { s = q; break; } if (s == null) { hold = 0f; return; } hold += dt;
                if (Time.time > boardAt)
                {
                    boardAt = Time.time + 1f; board = "DURAK  " + s.ad; foreach (Line l in s.lines) { float best = 1e9f; foreach (Bus b in buses) if (b.l == l) best = Mathf.Min(best, Far(b, s)); float sec = best / 7.5f; board += "   ·   " + l.no + "  " + (sec < 25f ? "geliyor" : Mathf.Max(1, Mathf.CeilToInt(sec / 60f)) + " dk"); }
                    // nobody has to wait long: a bus that nobody sees turns up a few streets before the stop
                    bool soon = false; foreach (Bus b in buses) if (s.lines.Contains(b.l) && Far(b, s) < 260f) { soon = true; if (called == null || Far(called, s) > 260f) called = b; } if (!soon && hold > 3f) { Line l = s.lines[r.Next(s.lines.Count)]; foreach (Bus b in buses) if (b.l == l && (!NetSession.Playing || OnlineFun.With(b.key).Count == 0) && Bring(b, s, me)) { called = b; OnlineFun.Claim(b.key); break; } }
                }
                GameManager.I.Hud.SetPrompt(board);
            }
            static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
            float offAt = -9f; float Far(Bus b, Stop s) { if (b.gone > 0f || b.m.lane == null) return 1e9f; int g = b.l.stops.IndexOf(s); if (g < 0) return 1e9f; if (b.HereStop && b.Goal == s && b.m.s <= s.s + 1f) return s.s - b.m.s; float d = b.m.lane.turn == null ? b.m.lane.len - b.m.s : 5f; int i = b.at, end = b.l.at[g]; for (int k = 0; k < b.l.way.Count; k++) { i = (i + 1) % b.l.way.Count; if (i == end) return d + s.s; d += b.l.way[i].len + 14f; } return d; }
            bool Bring(Bus b, Stop s, Vector3 me)
            {
                if (b.gone > 0f || b == my || (b.root.position - me).magnitude < 150f || b.open) return false; int g = b.l.stops.IndexOf(s), i = b.l.at[g]; float d = s.s; for (int k = 0; k < 12; k++) { i = (i + b.l.way.Count - 1) % b.l.way.Count; Lane q = b.l.way[i]; d += q.len + 14f; Vector3 p = Offset + q.p[q.p.Length / 2]; if (d < 130f || (p - me).magnitude < 95f || q.len < 26f) continue; int was = b.at, n0 = b.next; b.at = i; int nx = g; for (int z = 0; z < b.l.at.Count; z++) { int a = (b.l.at[z] - i + b.l.way.Count) % b.l.way.Count, o = (b.l.at[nx] - i + b.l.way.Count) % b.l.way.Count; if (a < o) nx = z; } b.next = nx; if (Put(b, q.len * 0.5f)) return true; b.at = was; b.next = n0; return false; } return false;
            }

            // ------------------------------------------------------------------ the player on board
            public Bus my; int mySeat = -1, myStand = -1, auntIn = 1, shame; Transform anchor, view; readonly System.Collections.Generic.List<Vector3> steps = new System.Collections.Generic.List<Vector3>(); System.Action then; bool paid, sneaked, thrown; float evt = 14f; Per aunt, mark; int ridden; string mood = "";
            bool Asking(Bus b, Vector3 me) { return my == null && b.dwell > -6f && Flat(me, b.root.TransformPoint(b.Door(0))) < 4f && GameManager.I.Player.FunSeat == null || b == my && steps.Count > 0 && b.dwell > -8f; }
            void Board(Bus b, int door)
            {
                PlayerController pl = GameManager.I.Player; my = b; mySeat = myStand = -1; up = leave = false; paid = thrown = b.asked = false; sneaked = door > 0; shame = 0; auntIn = 1; ridden = 0; evt = 12f; aunt = null; mood = ""; b.dwell = Mathf.Max(b.dwell, 3f); anchor = new GameObject("NOMI yeri").transform; anchor.SetParent(b.root, false); Vector3 g = b.Door(door); anchor.localPosition = g + Vector3.left * 0.3f; anchor.localRotation = Quaternion.Euler(0f, -90f, 0f); pl.RidePrompt = ""; pl.FunSeat = anchor; pl.FunTilt = true; pl.FunWalk = 1f; CameraRig.RideEye = 1.55f; Transform cam = new GameObject("kamera").transform; cam.SetParent(anchor.parent, false); cam.localPosition = new Vector3(-1.5f, 0f, 0f); view = cam; CameraRig.Ride(anchor, cam, b.l.mini ? 10.5f : 13f, b.l.mini ? 4.2f : 5.2f);
                if (door > 0) { Subtitles.Say("Yolcu", "Kardeş kart basmadın, gördüm ama…"); Place(true); return; } GoTo(new Vector3(0.18f, b.Floor, g.z), Pay);
            }
            void GoTo(Vector3 to, System.Action done) { steps.Clear(); Vector3 a = anchor.localPosition; if (Mathf.Abs(a.x) > 0.25f && Mathf.Abs(a.z - to.z) > 0.6f) steps.Add(new Vector3(0f, my.Floor, a.z)); if (Mathf.Abs(to.z - a.z) > 0.6f) steps.Add(new Vector3(0f, my.Floor, to.z)); steps.Add(to); then = done; }
            void Pay()
            {
                Bus b = my; if (b.l.mini) { Place(false); return; }
                if (Card >= b.l.fare) { Card -= b.l.fare; paid = true; Play(b, "bip", 0.8f); GameManager.I.Notify("NomiKart · kalan $" + Card.ToString("0"), UITheme.Good); Place(false); return; }
                Play(b, "hata", 0.8f); Subtitles.Say("Makine", "Yetersiz bakiye."); ReplyPrompt.Offer(b.root, "Telefondan $20 yükle", "Bir kart basar mısınız?", "Boş ver, ineyim", i =>
                {
                    if (my != b) return; if (i == 0) { if (GameManager.I.SpendMoney(20f)) { Card += 20f; GameManager.I.Notify("NomiKart'a $20 yüklendi", UITheme.Good); Pay(); } else { Subtitles.Say("Şoför", "Para da mı yok? Hadi geç bakalım, bu seferlik benden."); paid = true; Place(false); } }
                    else if (i == 1) { if (r.NextDouble() < 0.65) { Play(b, "bip", 0.8f); paid = true; Subtitles.Say("Yolcu", Pick("Tabii kardeşim, ben basarım. Lafı mı olur!", "Gel gel, benden olsun. Herkesin başına gelir.")); Place(false); } else { Subtitles.Say("Yolcu", "Benimki de boş vallahi, kusura bakma."); Calls(1.6f, () => Pay()); } }
                    else GetOff();
                }, 12f);
            }
            static string Pick(params string[] a) { return a[UnityEngine.Random.Range(0, a.Length)]; }
            System.Action later; float laterAt; void Calls(float sec, System.Action a) { later = a; laterAt = Time.time + sec; }

            /// <summary>Online: nobody stands inside a friend, the next free bit of the aisle is taken.</summary>
            void Aside()
            {
                if (!NetSession.Playing || !OnlineFun.Taken(my.key, anchor.localPosition, 0.6f)) return; float q = 1e9f; Vector3 to = Vector3.zero;
                for (int i = 0; i < my.seats; i++) { Vector3 p = new Vector3(0f, my.Floor, my.place[i].z); float d = Mathf.Abs(p.z - anchor.localPosition.z); if (d < 0.6f || d >= q || OnlineFun.Taken(my.key, p, 0.6f)) continue; q = d; to = p; }
                if (q < 1e8f) GoTo(to, () => { });
            }
            void Place(bool quiet)
            {
                Stand(); Aside(); if (!quiet && my.Free(true) == 0) Subtitles.Say("Şoför", Pick("Arkaya doğru ilerleyelim beyler, arkalar boş!", "İlerleyelim, kapıda durmayalım!"));   // stands and walks about freely; [R] takes a seat
            }
            void Seat(bool back)
            {
                int best = -1; float q = 1e9f; for (int i = 0; i < my.seats; i++) if (my.who[i] == null && !OnlineFun.Taken(my.key, my.place[i])) { float d = back ? my.place[i].z : Mathf.Abs(my.place[i].z - anchor.localPosition.z) + (Mathf.Abs(my.place[i].x) > 0.7f ? 0f : 0.3f); if (d < q) { q = d; best = i; } } if (best < 0) { Stand(); return; }
                later = null; Free(); up = false; mySeat = best; myStand = -1; my.who[best] = mark = new Per(); int s = best; GoTo(my.place[best], () => { anchor.localRotation = Quaternion.Euler(0f, my.yaw[s], 0f); anchor.localPosition = my.place[s] + Vector3.up * 0.06f; GameManager.I.Player.FunWalk = -1f; CameraRig.RideEye = 1.22f; if (my.l.mini && !paid) Fare(); });
            }
            void Free() { if (mySeat >= 0 && my.who[mySeat] == mark) my.who[mySeat] = null; if (myStand >= 0 && my.who[myStand] == mark) my.who[myStand] = null; mark = null; }
            void Stand()
            {
                later = null; Free(); mySeat = myStand = -1; up = true; GameManager.I.Player.FunWalk = 1f; CameraRig.RideEye = 1.55f;
                GoTo(new Vector3(my.l.mini ? 0.12f : 0f, my.Floor, Mathf.Min(anchor.localPosition.z, my.Door(0).z + 0.2f)), () => { GameManager.I.Player.FunWalk = 0f; if (my.l.mini && !paid) Fare(); });
            }
            void Fare()
            {
                Bus b = my; ReplyPrompt.Offer(b.root, "Bir kişi uzatın  $" + b.l.fare.ToString("0.0"), "Duymazdan gel", "Müsait bir yerde…", i =>
                {
                    if (my != b) return; if (i == 0 && GameManager.I.SpendMoney(b.l.fare)) { paid = true; AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f); Subtitles.Say("Yolcu", "Kaptan, bir kişi uzatıyorlar."); } else if (i == 2) b.asked = true;
                    else { Subtitles.Say("Şoför", "Arkadan bir kişi eksik! Parasını vermeyen kim?"); Calls(3.2f, () => { if (my != b || paid) return; ReplyPrompt.Offer(b.root, "Pardon, al kaptan", "Ben verdim ya!", null, k => { if (my != b) return; if (k == 0 && GameManager.I.SpendMoney(b.l.fare)) { paid = true; AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f); Subtitles.Say("Şoför", "Tamam gülüm, sıkıntı yok."); } else { Subtitles.Say("Şoför", "Verdiysen ben niye görmedim? Hadi in aşağı, in!"); thrown = b.asked = true; } }, 9f); }); }
                }, 11f);
            }

            void Mine(PlayerController pl, float dt)
            {
                if (my == null) return; Bus b = my; if (pl.FunSeat != anchor) { Drop(); return; } GameManager g = GameManager.I;
                if (later != null && Time.time > laterAt) { System.Action a = later; later = null; a(); if (my == null) return; }
                if (steps.Count > 0)
                {
                    Vector3 d = steps[0] - anchor.localPosition; float k = 1.6f * dt; pl.FunWalk = 1.6f; if (d.magnitude <= k) { anchor.localPosition = steps[0]; steps.RemoveAt(0); if (steps.Count == 0) { pl.FunWalk = 0f; System.Action a = then; then = null; if (a != null) a(); if (my == null) return; } } else { anchor.localPosition += d.normalized * k; Vector3 f = d; f.y = 0f; if (f.sqrMagnitude > 0.001f) anchor.localRotation = Quaternion.RotateTowards(anchor.localRotation, Quaternion.LookRotation(f), 420f * dt); }
                }
                bool settled = steps.Count == 0 && (mySeat >= 0 || up), halt = b.m.v < 0.25f, front = up && anchor.localPosition.z > b.Door(0).z - 1.7f; int free = b.Free(true); bool mob = GInput.Mobile;
                if (settled && up && !g.IsModalOpen) Stroll(b, pl, dt);
                pl.RidePrompt = !settled ? "" : (b.open && b.door > 0.7f ? "[E]  İn" + (b.pulled ? "" : ": " + b.Goal.ad) : halt ? "[E]  Kapıyı açtır, in" : b.pull ? "Kenara çekiyor…" : b.asked ? "Durduruyor: " + b.Goal.ad + "  ·  [E] Hemen indir" : b.l.no + "  ·  Sıradaki: " + b.Goal.ad + "  ·  [E] DUR") + (mySeat >= 0 ? "  ·  [R] Kalk" : (free > 0 ? "  ·  [R] Otur" : "") + (front && !g.OnlineMode ? "  ·  [F] Şoförü at, otobüsü kaçır" : "")) + "  ·  [V] Kamera";
                if (settled && leave && b.open && b.door > 0.7f) { GetOff(); return; }
                if (!settled || g.IsModalOpen || ReplyPrompt.Open) return;
                if (front && !g.OnlineMode && (GInput.GetKeyDown(KeyCode.F) || mob && GInput.GetMouseButtonDown(0))) { Hijack(); return; }
                if (GInput.GetKeyDown(KeyCode.R)) { if (mySeat >= 0) Stand(); else if (free > 0) Seat(false); return; }
                if (b.open && b.door > 0.7f) { if (thrown) { Subtitles.Say("Şoför", "Hadi bakalım, güle güle!"); GetOff(); return; } if (GInput.GetKeyDown(KeyCode.E)) { GetOff(); return; } wasOpen = true; }
                else if (wasOpen && !b.open) { wasOpen = false; ridden++; auntIn--; if (aunt != null && mySeat >= 0) { evt = 99f; Calls(1.5f, Aunt); } else if (sneaked && !paid && r.NextDouble() < 0.4) Calls(3f, Check); }
                else if (GInput.GetKeyDown(KeyCode.E) && !b.open)
                {
                    if (halt || b.asked) { if (!b.pull) Subtitles.Say("Şoför", halt ? "Kapıyı açıyorum, dikkatli in." : "Tamam tamam, kenara çekiyorum!"); b.asked = b.pull = leave = true; if (halt && b.door <= 0.02f) { b.open = b.pulled = true; b.dwell = 7f; Play(b, "hava", 0.7f); } }
                    else { b.asked = true; if (b.l.mini) { Say("Müsait bir yerde inebilir miyim?"); Subtitles.Say("Şoför", "Tabii gülüm, durakta indiriyorum."); } else Play(b, "dur", 0.7f); }
                }
                if (b.m.v > 3f) evt -= dt; if (evt <= 0f && later == null) { evt = UnityEngine.Random.Range(17f, 30f); Happen(); }
            }
            bool wasOpen, up, leave;
            /// <summary>On his feet in the bus: walks the aisle and to the doors with the usual keys.</summary>
            void Stroll(Bus b, PlayerController pl, float dt)
            {
                Vector2 k = new Vector2(GInput.GetAxisRaw("Horizontal"), GInput.GetAxisRaw("Vertical")); Camera cam = Camera.main; if (k.sqrMagnitude < 0.02f || cam == null) { pl.FunWalk = 0f; return; } if (k.sqrMagnitude > 1f) k.Normalize();
                Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize(); Vector3 d = b.root.InverseTransformDirection(f * k.y + new Vector3(f.z, 0f, -f.x) * k.x); d.y = 0f; float v = GInput.GetKey(KeyCode.LeftShift) ? 2.8f : 1.7f; Vector3 p = anchor.localPosition + d * v * dt, was = anchor.localPosition;
                float lo = b.l.mini ? -0.02f : -0.24f, hi = b.l.mini ? 0.3f : 0.24f, z0 = b.l.mini ? -2.6f : -5.2f, z1 = b.Door(0).z + 0.45f; for (int i = 0; i < b.Doors; i++) if (Mathf.Abs(p.z - b.Door(i).z) < 0.42f) hi = b.p.W * 0.5f - 0.38f; if (!b.l.mini && p.z > -0.35f && p.z < 1.1f) lo = -0.75f;
                p.z = Mathf.Clamp(p.z, z0, z1); if (p.x > hi && was.x > hi && Mathf.Abs(p.x) > 0.3f) p.z = was.z; else p.x = Mathf.Clamp(p.x, lo, hi); p.x = Mathf.Clamp(p.x, -0.75f, b.p.W * 0.5f - 0.38f); p.y = b.Floor; if (p.x > 0.32f) { bool door = false; for (int i = 0; i < b.Doors; i++) if (Mathf.Abs(p.z - b.Door(i).z) < 0.55f) door = true; if (!door) p.x = Mathf.MoveTowards(p.x, hi, 2f * dt); }
                anchor.localPosition = p; pl.FunWalk = v * k.magnitude; if (!CameraRig.Main.FirstPerson) anchor.localRotation = Quaternion.RotateTowards(anchor.localRotation, Quaternion.LookRotation(d), 540f * dt);
            }
            // ------------------------------------------------------------------ the bus is stolen
            void Hijack()
            {
                Bus b = my; GameManager g = GameManager.I; PlayerController pl = g.Player; Vector3 at = b.root.position; float yaw = b.root.eulerAngles.y; Vector3 door = b.root.TransformPoint(b.Door(0) + Vector3.right * 1.4f), right = b.root.right, fw = b.root.forward; Vehicle v = VehicleFactory.Spawn("nomibus_" + (b.l.mini ? "m" : "o") + "_" + b.l.look, at + Vector3.up * 0.05f, yaw); if (v == null) return;
                Drop(); pl.EndRide(at + right * 2f, yaw); c.Leave(b.m); b.gone = Time.time; b.car = v; b.open = b.asked = b.pull = b.pulled = false; b.door = b.dwell = 0f; b.m.v = 0f; for (int i = 0; i < b.who.Length; i++) if (b.who[i] != null) { Kill(b.who[i]); b.who[i] = null; } foreach (Per p in b.walkers) Kill(p); b.walkers.Clear(); Kill(b.driver); b.engine.Stop(); b.root.gameObject.SetActive(false); if (called == b) called = null;
                if (g.Npcs != null) for (int i = 0; i < 6; i++) { Pedestrian q = g.Npcs.SpawnCivilian(door + right * (0.6f + i % 3 * 0.9f) - fw * (i * 0.9f)); if (q != null) q.OnGunshot(at); }
                pl.EnterVehicle(v); g.SetWanted(Mathf.Max(g.Wanted, 3)); Subtitles.Say("Şoför", Pick("Otobüsümü çaldı! POLİS! POLİİİS!", "Lan in aşağı! O otobüs belediyenin!")); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Scream, 0.6f); g.Notify("Otobüsü kaçırdın! Polisten kaç.", UITheme.Bad); Debug.Log("[Ulasim] kacirildi " + b.l.no);
            }
            void Again(Bus b) { b.gone = 0f; if (b.car != null) { Destroy(b.car.gameObject); b.car = null; } b.root.gameObject.SetActive(true); b.driver = New(-1, b); b.driver.pose = "sofor"; for (int k = 0; k < b.l.way.Count; k++) { if (Put(b, b.l.way[b.at].len * 0.35f)) break; b.at = (b.at + b.l.way.Count - 1) % b.l.way.Count; } int nx = 0; for (int z = 0; z < b.l.at.Count; z++) if (b.l.at[z] >= b.at) { nx = z; break; } b.next = nx; if (b.m.lane == null) { b.gone = Time.time; b.root.gameObject.SetActive(false); } }
            /// <summary>The look of a stolen bus: body, wheels that turn, doors, signs.</summary>
            public void Look(Transform root, bool mini, int look)
            {
                string kind = mini ? "dolmus" : "otobus"; Plan p = System.Array.Find(plans.arac, q => q.ad == kind); Part("kzm_" + kind + "_" + "abc"[Mathf.Clamp(look, 0, 2)], root, Vector3.zero, 0f); System.Collections.Generic.List<WheelVisual> w = new System.Collections.Generic.List<WheelVisual>();
                for (int i = 0; i + 2 < p.teker.Length; i += 3) { Transform piv = new GameObject("Teker").transform, spin = new GameObject("Don").transform; piv.SetParent(root, false); piv.localPosition = new Vector3(-p.teker[i], p.teker[i + 2], -p.teker[i + 1]); spin.SetParent(piv, false); Transform t = Part("kzm_tkr_" + kind, spin, Vector3.zero, 0f); t.localRotation = Quaternion.Euler(0f, 0f, -90f); spin.localRotation = Quaternion.Euler(0f, 0f, 90f); w.Add(new WheelVisual { pivot = piv, spin = spin, front = piv.localPosition.z > 0f }); }
                for (int i = 0; i < p.kapi.Length / 3; i++) { float a = p.kapi[i * 3], z = p.kapi[i * 3 + 1], h = (z - a) * 0.5f; for (int k = 0; k < 2; k++) Part("kzm_kapi_" + kind, root, new Vector3(p.W * 0.5f - 0.02f, p.akbil[2] + 0.01f, -(a + h * (k + 0.5f))), 90f).localScale = new Vector3(h / (mini ? 0.5f : 0.6f), 1f, 1f); }
                for (int i = 0; i + 4 < p.levha.Length; i += 5) Text(root, "NOMI EKSPRES", new Vector3(-p.levha[i], p.levha[i + 2], -p.levha[i + 1]), 180f - p.levha[i + 3], p.levha[i + 4], 0.22f, new Color(1f, 0.3f, 0.10f)); root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = w;
            }
            static void Say(string t) { Subtitles.Say(CharacterSwitch.ActiveName, t, new Color(0.45f, 0.75f, 1f)); }

            void GetOff()
            {
                offAt = Time.time;
                Bus b = my; PlayerController pl = GameManager.I.Player; int door = b.Doors > 1 && b.open && anchor.localPosition.z < 2.5f ? 1 : 0; Vector3 at = b.root.TransformPoint(b.Door(door) + Vector3.right * 1.35f); at.y = Offset.y + 0.3f; float yaw = b.root.eulerAngles.y + 90f; bool xp = ridden > 0 && !thrown; Drop(); pl.EndRide(at, yaw); GameManager.I.LastSafePosition = at; if (xp) GameManager.I.AddXp(5 + ridden * 2);
            }
            void Drop() { if (my != null) Free(); ReplyPrompt.Close(my != null ? my.root : null); my = null; mySeat = myStand = -1; steps.Clear(); later = then = null; aunt = null; Quiet(); PlayerController pl = GameManager.I.Player; pl.FunTilt = false; pl.FunWalk = -1f; CameraRig.RideEye = 1.27f; CameraRig.Ride(null, null, 0f, 0f); if (anchor != null) Destroy(anchor.gameObject); if (view != null) Destroy(view.gameObject); anchor = view = null; }

            // ------------------------------------------------------------------ what happens on the way
            void Aunt()
            {
                Bus b = my; Per a = aunt; if (b == null || a == null || mySeat < 0) { aunt = null; evt = 15f; return; } if (a.h != null) { Vector3 f = anchor.localPosition - a.t.localPosition; f.y = 0f; if (f.sqrMagnitude > 0.01f) a.t.localRotation = Quaternion.LookRotation(f); }
                Subtitles.Say("Teyze", Pick("Evladım, dizlerim tutmuyor. Bir yer verir misin?", "Yavrum, elimde poşetler, ayakta zor duruyorum. Oturayım mı şuraya?", "Ah belim ah! Gençler oturuyor, biz ayaktayız…"));
                ReplyPrompt.Offer(b.root, "Buyur teyzem, otur", "Ben de yorgunum teyze", "Görmemiş gibi yap", i =>
                {
                    if (my != b || a.place < 0) return; if (i == 0) { Give(a); return; } shame++;
                    Subtitles.Say(i == 1 ? "Teyze" : "Amca", i == 1 ? Pick("Yorgunmuş! Sen bu yaşta yorulursan biz ne yapalım?", "Bizim zamanımızda büyüğe yer verilirdi evladım, ayıp ayıp!") : Pick("Delikanlı! Teyzeyi görmüyor musun, kalksana!", "Uyuyor numarası yapıyor bir de. Vah vah, gençliğe bak!"));
                    Calls(3.6f, () => { if (my != b || mySeat < 0) return; ReplyPrompt.Offer(b.root, "Haklısınız, pardon", "Kalkmıyorum!", "Size ne ya, karışmayın!", k => { if (my != b) return; if (k == 0) { Give(a); return; } Fight(k == 2 ? 2 : 1); }, 9f); });
                }, 10f); evt = 26f; auntIn = 3 + r.Next(3);
            }
            void Give(Per a)
            {
                int seat = mySeat; Bus b = my; Stand(); aunt = null; b.who[a.place] = null; b.who[seat] = a; a.place = seat; a.pose = "otur"; a.path.Clear(); a.leg = 0; a.path.Add(b.place[seat]); a.enter = 0; b.walkers.Add(a); Calls(1.6f, () => { Subtitles.Say("Teyze", Pick("Sağ ol yavrum, berhudar ol. Annen seni ne güzel yetiştirmiş!", "Eksik olma evladım, dünyalar senin olsun!")); GameManager.I.AddXp(20); GameManager.I.Notify("Yer verdin  ·  +20 XP", UITheme.Good); });
            }
            void Fight(int hard)
            {
                Bus b = my; shame += hard; aunt = null; if (CameraRig.Main != null) CameraRig.Main.Shake(0.05f); Subtitles.Say("Yolcular", hard > 1 ? Pick("Oooo! Konuşmaya bak!  Terbiyesiz!", "Kaptan, indir şunu ya!") : Pick("Cık cık cık…  Ne günlere kaldık.", "Teyzem gel sen benim yerime otur."));
                Calls(3.4f, () => { if (my != b) return; if (shame >= 3) { Subtitles.Say("Şoför", "Yeter artık! İlk durakta iniyorsun, otobüsümde kavga istemem!"); thrown = b.asked = true; } else Subtitles.Say("Şoför", "Arkadakiler! Kavga etmeyin, bak kenara çekerim!"); });
            }
            void Check()
            {
                Bus b = my; if (b == null) return; Subtitles.Say("Kontrolör", "İyi günler, kart kontrolü! Kartınızı görebilir miyim?"); ReplyPrompt.Offer(b.root, "Cezayı öde ($50)", "Basmıştım, makine bozuk", "Sonraki durakta kaç", i => { if (my != b) return; if (i == 0 && GameManager.I.SpendMoney(50f)) { paid = true; Subtitles.Say("Kontrolör", "Bir dahakine kartınızı basın lütfen."); } else if (i == 1 && r.NextDouble() < 0.4) { paid = true; Subtitles.Say("Kontrolör", "Makine gerçekten bozukmuş. Buyurun, oturun."); } else { b.asked = true; if (i != 2) thrown = true; Subtitles.Say("Kontrolör", i == 2 ? "Nereye bakıyorsun öyle? Kartın yok değil mi?" : "Kartsız yolculuk yok. İlk durakta iniyoruz."); } }, 10f);
            }
            AudioSource loud; void Quiet() { if (loud != null) loud.Stop(); mood = ""; }
            void Loud(string clip, float vol) { if (loud == null) { loud = c.gameObject.AddComponent<AudioSource>(); loud.spatialBlend = 0f; loud.loop = true; } loud.clip = Sound(clip); loud.volume = vol * GameSettings.SfxVolume; loud.Play(); }
            void Happen()
            {
                Bus b = my; if (mood.Length > 0) { Quiet(); return; } int k = r.Next(6);
                if (k <= 1)
                {
                    mood = "video"; Loud("video", 0.34f); Subtitles.Say("", "Arka koltuktaki sesi sonuna kadar açmış, durmadan video kaydırıyor.");
                    ReplyPrompt.Offer(b.root, "Sesini kısar mısın?", "Kulaklık tak kardeşim!", "Boş ver", i => { if (my != b || i == 2) return; if (i == 0) { Subtitles.Say("Genç", Pick("Pardon abi, fark etmemişim.", "Tamam ya, kıstım.")); Quiet(); } else { shame++; Subtitles.Say("Genç", "Sana ne abi, araba senin mi?"); Calls(3f, () => { if (my != b) return; ReplyPrompt.Offer(b.root, "Tamam, uzatmayalım", "Kıs dedim sana!", null, z => { if (my != b) return; if (z == 1) { if (r.NextDouble() < 0.5) { Subtitles.Say("Genç", "Tamam tamam, kızma!"); Quiet(); } else Fight(1); } }, 7f); }); } }, 9f);
                }
                else if (k == 2)
                {
                    mood = "koro"; Loud("koro", 0.4f); Subtitles.Say("", "Maçtan dönen bir grup el çırpıp şarkı tutturdu.");
                    ReplyPrompt.Offer(b.root, "Sen de alkışla", "Sessiz olur musunuz?", "Camdan dışarı bak", i => { if (my != b) return; if (i == 0) { Subtitles.Say("Grup", "Helal olsun! NOMI bizim kankamız!"); GameManager.I.AddXp(8); } else if (i == 1) { Subtitles.Say("Grup", Pick("Tamam başkan, biraz kısalım.", "Hadi be, iki dakika eğleniyoruz!")); if (r.NextDouble() < 0.6) Quiet(); } }, 9f);
                }
                else if (k == 3) Subtitles.Say("Amca", Pick("ALO! Alo, duyamıyorum! Otobüsteyim, OTOBÜSTE!", "Alo hanım, çayı koy, iki durağa kaldım!", "Yok canım, daha köprüyü geçmedik. Alo? Alo!"));
                else if (k == 4) { if (CameraRig.Main != null) CameraRig.Main.Shake(0.09f); Subtitles.Say(b.l.mini ? "Yolcu" : "Teyze", Pick("Yavaş kaptan, patates mi taşıyorsun!", "Ay! Tutunun, düşeceğiz şimdi!")); }
                else Subtitles.Say("Yolcu", Pick("Şu camı biraz açsak mı? Piştik burada.", "Bu saatte hep böyle tıklım tıklım.", "Kaptan, klimayı açar mısın?", "Afedersiniz, bu " + b.Goal.ad + " tarafına gidiyor mu?"));
            }

            // ------------------------------------------------------------------ sounds of our own
            static readonly System.Collections.Generic.Dictionary<string, AudioClip> clips = new System.Collections.Generic.Dictionary<string, AudioClip>();
            static void Play(Bus b, string n, float v) { if (AudioManager.I != null && b.engine.enabled) AudioSource.PlayClipAtPoint(Sound(n), b.root.position + Vector3.up * 1.6f, v * GameSettings.SfxVolume); }
            static AudioClip Sound(string n)
            {
                AudioClip a; if (clips.TryGetValue(n, out a) && a != null) return a; const int sr = 22050; float len = n == "motor" ? 2f : n == "hava" ? 0.9f : n == "bip" ? 0.32f : n == "hata" ? 0.75f : n == "dur" ? 0.6f : n == "video" ? 16f : 9.6f; float[] d = new float[(int)(sr * len)]; System.Random q = new System.Random(n.Length * 7 + n[0]); float lo = 0f, hold = 0f; const float T = 2f * Mathf.PI;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)sr, w = (float)q.NextDouble() * 2f - 1f, y = 0f; lo += (w - lo) * (n == "motor" ? 0.05f : 0.35f);
                    if (n == "motor") { y = 0.34f * Mathf.Sin(T * 34f * t) + 0.24f * Mathf.Sin(T * 68f * t + 0.6f) + 0.13f * Mathf.Sin(T * 102f * t + 1.3f) + 0.08f * Mathf.Sin(T * 17f * t) + lo * 0.5f * (0.7f + 0.3f * Mathf.Sin(T * 34f * t)); }
                    else if (n == "hava") y = lo * Mathf.Exp(-t * 4.5f) * Mathf.Min(1f, t * 60f) * 0.8f;
                    else if (n == "bip") y = (t < 0.13f || t > 0.17f) && t < 0.31f ? 0.4f * Mathf.Sin(T * (t < 0.15f ? 1760f : 2349f) * t) : 0f;
                    else if (n == "hata") y = t % 0.25f < 0.16f ? 0.35f * Mathf.Sin(T * 440f * t) + 0.12f * Mathf.Sin(T * 1320f * t) : 0f;
                    else if (n == "dur") y = 0.4f * Mathf.Exp(-t * 6f) * (Mathf.Sin(T * 1318f * t) + 0.4f * Mathf.Sin(T * 2637f * t));
                    else if (n == "video")
                    {   // every two seconds another clip: a jingle, a beat, a voice that squeaks, laughter
                        int k = (int)(t / 2f); float u = t - k * 2f, b = u * (4f + k % 3); int st = (int)b; float e = Mathf.Exp(-(b - st) * 3.5f); int[] sc = { 0, 3, 5, 7, 10, 12, 15 }; float f = 220f * Mathf.Pow(2f, (sc[(st * (3 + k) + k * 2) % 7] + k * 5 % 12) / 12f); y = k % 4 == 2 ? 0.22f * Mathf.Sin(T * (300f + 160f * Mathf.Sin(u * 23f)) * u) * Mathf.Abs(Mathf.Sin(u * 9f)) : 0.22f * e * Mathf.Sign(Mathf.Sin(T * f * 2f * u)) * 0.6f + 0.22f * e * Mathf.Sin(T * f * u); if (k % 2 == 0) y += 0.35f * Mathf.Exp(-Mathf.Repeat(u, 0.5f) * 18f) * Mathf.Sin(T * 58f * u); hold += (y - hold) * 0.45f; y = (y - hold) * 0.9f + hold * 0.25f;
                    }
                    else
                    {   // a terrace of men who sing "la la la" and clap, a melody of our own
                        int[] tune = { 0, 0, 4, 5, 7, 7, 5, 4, 5, 5, 9, 7, 5, 4, 2, 2, 0, 0, 4, 5, 7, 7, 9, 11, 12, 9, 7, 5, 4, 2, 0, 0 }; float b = t / 0.3f; int st = (int)b % 32; float u = b - (int)b, e = Mathf.Min(1f, u * 9f) * Mathf.Min(1f, (1f - u) * 5f); for (int v = 0; v < 5; v++) { float f = 146.8f * Mathf.Pow(2f, tune[st] / 12f) * (1f + (v - 2) * 0.006f + 0.004f * Mathf.Sin(t * (4.6f + v * 0.7f))); for (int h = 1; h < 9; h++) { float fr = h * f, form = Mathf.Exp(-Mathf.Pow((fr - 720f) / 260f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((fr - 1150f) / 220f, 2f)) + 0.35f / h; y += 0.045f * form * Mathf.Sin(T * fr * t + v * 1.7f + h); } } y *= e; float cl = Mathf.Repeat(b, 2f) * 0.3f; y += w * 0.4f * Mathf.Exp(-cl * 55f);
                    }
                    d[i] = Mathf.Clamp(y, -0.95f, 0.95f);
                }
                a = AudioClip.Create("ulasim_" + n, d.Length, 1, sr, false); a.SetData(d, 0); clips[n] = a; return a;
            }

            // ------------------------------------------------------------------ telephone and tests
            public string Describe() { string o = ""; foreach (Line l in lines) { string a = ""; System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>(); foreach (string s in l.names) if (seen.Add(s)) a += (a.Length > 0 ? " › " : "") + s; o += (o.Length > 0 ? "\n\n" : "") + "<b><color=" + (l.mini ? "#FFD24A" : "#58B8FF") + ">" + l.no + "</color></b>  " + l.ad + "  <color=#8A97AB>" + (l.mini ? "dolmuş · nakit $" : "otobüs · $") + l.fare.ToString("0.#") + "</color>\n<size=14><color=#8A97AB>" + a + "</color></size>"; } return o; }
            public bool Nearest(out string name, out Vector3 at) { name = ""; at = Vector3.zero; PlayerController pl = GameManager.I != null ? GameManager.I.Player : null; if (pl == null) return false; float b = 1e9f; foreach (Stop s in stops) { float d = Flat(pl.transform.position, Offset + s.pole); if (d < b) { b = d; name = s.ad + "  (" + Mathf.RoundToInt(d) + " m)"; at = Offset + s.pole; } } return b < 1e8f; }
            public void Qa(string line, string what)
            {
                PlayerController pl = GameManager.I.Player; Bus b = buses.Find(q => q.l.no == line);
                if (what == "durak") { Stop s = b.l.stops[1]; pl.Teleport(Offset + s.pole + s.right * 0.4f + s.fwd * 1f + Vector3.up * 0.4f, Mathf.Atan2(-s.right.x, -s.right.z) * Mathf.Rad2Deg); Debug.Log("[Ulasim] durak " + s.ad + " kaldirim payi " + s.off); }
                else if (what == "gel") { foreach (Stop s in stops) if (Flat(pl.transform.position, Offset + s.pole) < 7f) { Debug.Log("[Ulasim] getir " + Bring(b, s, pl.transform.position) + " uzak " + Far(b, s)); break; } }
                else if (what == "bin") { if (my == null) foreach (Bus q in buses) if (q.open && Flat(pl.transform.position, q.root.position) < 14f) { Board(q, 0); break; } Debug.Log("[Ulasim] bindi " + (my != null)); }
                else if (what == "zorla") { b.open = true; b.dwell = 6f; Board(b, 0); }
                else if (what == "teyze") { if (my != null) { auntIn = 0; } }
                else if (what == "olay") evt = 0f; else if (what == "in") { if (my != null) GetOff(); } else if (what == "durum") { foreach (Bus q in buses) if (q.gone <= 0f) Debug.Log("[Ulasim] " + q.l.no + " yol " + q.at + "/" + q.l.way.Count + " hiz " + q.m.v.ToString("0.0") + " takili " + q.m.stuck.ToString("0") + " siradaki " + q.Goal.ad + " yolcu " + (q.who.Length - q.Free(true) - q.Free(false)) + "/" + q.who.Length + " acik " + q.open + (q.m.stuck > 5f && q.m.lane.turn == null ? " NEDEN kavsak " + c.crosses[q.m.lane.to].kind + " kol " + c.crosses[q.m.lane.to].ways + " sahip " + c.crosses[q.m.lane.to].own + " kapi " + q.m.lane.gate + " ic " + c.crosses[q.m.lane.to].inside + " git " + c.MayGo(q.m) + " way " + (q.m.way != null) + " sira " + q.m.lane.cars.IndexOf(q.m) + " kalan " + (q.m.lane.len - q.m.s).ToString("0") + " cikis " + (q.m.way != null && q.m.way.to.cars.Count > 0 ? (q.m.way.to.cars[q.m.way.to.cars.Count - 1].s - q.m.way.to.cars[q.m.way.to.cars.Count - 1].len * 0.5f).ToString("0") : "-") : "")); }
                else if (what == "hizli") Time.timeScale = 3f; else if (what == "kacir") { if (my != null) { up = true; steps.Clear(); Hijack(); } } else if (what == "indir") { if (my != null) { my.asked = my.pull = leave = true; } } else if (what == "yuru") { if (my != null) Debug.Log("[Ulasim] ayakta " + up + " oturan " + mySeat + " yer " + anchor.localPosition + " hiz " + my.m.v); }
            }
        }
        /// <summary>Takes parked cars out of the bus bay and small things off the pavement of a stop, also out of the far pictures.</summary>
        void Clear(Vector3 p, Vector3 f, Vector3 right, float kerb)
        {
            if (things == null) return; Vector3 o = p + right * kerb; Bounds area = new Bounds(o, new Vector3(50f, 40f, 50f)); foreach (Cell c in cells)
            {
                if (!c.b.Intersects(area)) continue; for (int j = 0; j < c.ix.Count; j++)
                {
                    int i = c.ix[j]; Thing t = things[i]; if (t.gone) continue; Vector3 d = t.p - p; float z = Vector3.Dot(d, f), x = Vector3.Dot(d, right) - kerb; Kind3 k = kinds3[t.k]; bool tall = k.name.StartsWith("agac") || k.name.StartsWith("palmiye") || k.name == "lamba" || k.name == "trafik" || k.name == "fener";
                    if (k.car ? Mathf.Abs(z) > 20.5f || x < -4.2f || x > 1f : tall || z < -6f || z > 7.5f || x < -0.3f || x > 3f) continue;
                    things[i].gone = true; if (c.live[j] != null) { c.live[j].SetActive(false); parked.Remove(c.live[j].transform); } int q = c.farKind.IndexOf(t.k); if (q < 0) continue; Vector3 at = (Matrix4x4.TRS(transform.position + t.p, Quaternion.Euler(0f, t.yaw, 0f), Vector3.one * t.s) * k.local).GetColumn(3);
                    System.Collections.Generic.List<Matrix4x4> m = new System.Collections.Generic.List<Matrix4x4>(c.far[q]); int hit = m.FindIndex(e => ((Vector3)e.GetColumn(3) - at).sqrMagnitude < 0.0004f); if (hit >= 0) { m.RemoveAt(hit); if (m.Count == 0) { c.far.RemoveAt(q); c.farKind.RemoveAt(q); } else c.far[q] = m.ToArray(); }
                }
            }
        }
        string StreetOf(float x, float y) { Ag g = Net(); float b = 1e18f; string n = "Durak"; foreach (Sok s in g.yol) { int i; float t, d = Near(s, x, y, out i, out t); if (d < b) { b = d; n = s.n; } } if (n == "kuzey") { string q = North(x, y); n = q ?? "KUZEY YOLU"; } return n.ToUpper(new System.Globalization.CultureInfo("tr-TR")); }
    }
}
