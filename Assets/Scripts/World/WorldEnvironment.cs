using System;
using System.Collections;
using UnityEngine;

namespace ViceCity
{
    public enum WeatherType { Clear, Cloudy, Rain, Storm, Fog, Snow, Blizzard }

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
        public static bool Winter { get { if (noWinterQA < 0) noWinterQA = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNoWinter") >= 0 ? 1 : 0; if (winterOn < 0) winterOn = PlayerPrefs.GetInt("vcWinter", 1); return noWinterQA == 0 && winterOn == 1; } set { winterOn = value ? 1 : 0; PlayerPrefs.SetInt("vcWinter", value ? 1 : 0); PlayerPrefs.Save(); if (I != null) I.lastSlot = -1; } }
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
            main.startSize = 0.035f;
            main.startColor = new Color(0.7f, 0.82f, 1f, 0.5f);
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
            mat.SetColor("_BaseColor", new Color(0.7f, 0.82f, 1f, 0.55f));
            renderer.material = mat;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 5f;
            renderer.velocityScale = 0.08f;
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
                float ri = indoors ? 0f : RainIntensity;
                emission.rateOverTime = ri > 0f ? Mathf.Lerp(120f, 1200f, ri) : 0f;
                if (ri > 0f && !rain.isPlaying) rain.Play();
                if (ri <= 0f && rain.isPlaying) rain.Stop(true, indoors ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            }
            if (indoors != wasIndoors)
            {
                wasIndoors = indoors;
                if (AudioManager.I != null) AudioManager.I.SetRain(!indoors && RainIntensity > 0.1f, indoors ? 0f : RainIntensity);
            }

            if (Current == WeatherType.Storm && !indoors)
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
            if (AudioManager.I != null) AudioManager.I.Thunder();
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
            }
            if (AudioManager.I != null) AudioManager.I.SetRain(RainIntensity > 0.1f && !PlayerIndoors, RainIntensity);
            if (!same && GameManager.I != null) GameManager.I.Notify("Hava durumu: " + CurrentName, UITheme.Muted);
        }
    }
}
