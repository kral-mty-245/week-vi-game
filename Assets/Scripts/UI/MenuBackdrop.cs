using UnityEngine;

namespace ViceCity
{
    /// <summary>Neon-soaked main-menu backdrop: ocean, skyline, palms and a slow cinematic dolly.</summary>
    public class MenuBackdrop : MonoBehaviour
    {
        private Camera cam; bool flat; int mask; CameraClearFlags flags; Color back;
        private Light sun;
        private float t;
        private Vector3 target;
        private Quaternion baseCamRot;

        public void Build()
        {
            if (!MaterialLibrary.Ready) MaterialLibrary.Initialize();
            cam = Camera.main;
            if (cam == null)
            {
                GameObject cgo = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener));
                cgo.tag = "MainCamera";
                cam = cgo.GetComponent<Camera>();
            }
            mask = cam.cullingMask; flags = cam.clearFlags; back = cam.backgroundColor;
            cam.transform.position = new Vector3(0f, 12f, -60f);
            cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
            cam.fieldOfView = 47f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 2600f;
            baseCamRot = cam.transform.rotation;
            if (CameraRig.Instance != null) CameraRig.Instance.SetCinematic(true);

            if (Tabela.On) { cam.cullingMask = 0; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; flat = true; if (AudioManager.I != null) AudioManager.I.StartMusic(3, 0.55f); return; }   // 7.11: the film of the cities covers everything
            SetupSky();
            SetupLights();
            BuildOcean();
            BuildSkyline();
            BuildForeground();
            if (AudioManager.I != null) AudioManager.I.StartMusic(3, 0.55f);
        }

        void SetupSky()
        {
            Material sky = MaterialLibrary.Skybox;
            if (sky != null)
            {
                sky.SetColor("_TopColor", new Color(0.03f, 0.05f, 0.16f));
                sky.SetColor("_HorizonColor", new Color(0.72f, 0.22f, 0.48f));
                sky.SetColor("_GroundColor", new Color(0.02f, 0.03f, 0.08f));
                sky.SetColor("_SunColor", new Color(0.95f, 0.38f, 0.78f));
                sky.SetVector("_SunDir", new Vector3(0.28f, 0.07f, 0.96f).normalized);
                sky.SetFloat("_SunSize", 0.16f);
                sky.SetFloat("_Night", 1f);
                sky.SetFloat("_StarIntensity", 1.15f);
                sky.SetFloat("_Cloud", 0.42f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0016f;
            RenderSettings.fogColor = new Color(0.055f, 0.05f, 0.13f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.1f, 0.08f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.05f);
        }

        void SetupLights()
        {
            GameObject lgo = new GameObject("MenuSun", typeof(Light));
            lgo.transform.SetParent(transform, false);
            lgo.transform.rotation = Quaternion.Euler(14f, 168f, 0f);
            sun = lgo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.55f, 0.72f);
            sun.intensity = 0.75f;
            sun.shadows = LightShadows.None;
            MaterialLibrary.SetNight(1f);
        }

        void BuildOcean()
        {
            GameObject ocean = MeshFactory.Ground(transform, "MenuOcean", new Vector3(0, -0.4f, 1400f), 6000f, 5200f, 260f, 220f, MaterialLibrary.Water);
            ocean.transform.SetParent(transform, true);
        }

        void BuildSkyline()
        {
            Transform skyline = MeshFactory.Empty(transform, "Skyline", Vector3.zero).transform;
            System.Random rng = new System.Random(7341);
            Color[] neonColors = { UITheme.Cyan, UITheme.Pink, UITheme.Amber, UITheme.Violet };
            for (int i = 0; i < 46; i++)
            {
                float x = -520f + i * 23f + (float)rng.NextDouble() * 9f;
                float z = 250f + (float)rng.NextDouble() * 260f;
                float w = 14f + (float)rng.NextDouble() * 32f;
                float d = 14f + (float)rng.NextDouble() * 30f;
                float h = 34f + (float)rng.NextDouble() * (z > 400f ? 120f : 190f);
                string[] arch = { "glass", "deco", "luxury", "deco", "glass" };
                Material mat = MaterialLibrary.Facade(arch[rng.Next(arch.Length)]);
                GameObject b = MeshFactory.Building(skyline, "Tower", new Vector3(x, 0f, z), w, d, h, mat, MaterialLibrary.Roof, false);
                if (rng.NextDouble() < 0.55)
                {
                    Color c = neonColors[rng.Next(neonColors.Length)];
                    float signY = h * (0.4f + (float)rng.NextDouble() * 0.5f);
                    MeshFactory.NeonSign(b.transform, "Sign", "", c, new Vector3(0, signY, -d * 0.52f), w * 0.8f, 3.2f);
                }
                if (h > 130f)
                {
                    MeshFactory.Box(b.transform, "Spire", new Vector3(0, h * 0.5f + 8f, 0), new Vector3(1.4f, 16f, 1.4f), MaterialLibrary.Metal);
                    MeshFactory.Box(b.transform, "Aviation", new Vector3(0, h * 0.5f + 16f, 0), new Vector3(0.7f, 0.7f, 0.7f), MaterialLibrary.LampRed);
                }
            }

            // Landmark hotel with a huge neon crown.
            GameObject crown = MeshFactory.Building(skyline, "CrownHotel", new Vector3(-40f, 0f, 330f), 64f, 42f, 210f, MaterialLibrary.Facade("luxury"), MaterialLibrary.Roof, false);
            MeshFactory.Box(crown.transform, "Crown", new Vector3(0, 112f, 0), new Vector3(52f, 14f, 30f), MaterialLibrary.Neon(UITheme.Pink, "crown"));
            MeshFactory.NeonSign(crown.transform, "CrownSign", "WeeK VII", UITheme.Cyan, new Vector3(0, 78f, -22f), 46f, 7f, 180f);

            // Beach road lights in front of the skyline.
            for (int i = 0; i < 34; i++)
            {
                float x = -520f + i * 31f;
                MeshFactory.StreetLight(skyline, new Vector3(x, 0f, 205f), 180f);
            }
        }

        void BuildForeground()
        {
            Transform fg = MeshFactory.Empty(transform, "Foreground", Vector3.zero).transform;
            for (int i = 0; i < 14; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * (28f + (i / 2) * 17f);
                MeshFactory.Palm(fg, new Vector3(x, 0f, 40f + (i / 2) * 12f), 1.15f + (i / 2) * 0.05f, i * 3 + 11);
            }
            GameObject rail = MeshFactory.Box(fg, "Promenade", new Vector3(0, 0.25f, 8f), new Vector3(900f, 0.5f, 26f), MaterialLibrary.Sidewalk);
            for (int i = 0; i < 20; i++)
            {
                MeshFactory.Box(fg, "RailPost", new Vector3(-430f + i * 45f, 0.9f, 18f), new Vector3(0.25f, 1.2f, 0.25f), MaterialLibrary.Metal);
            }
            MeshFactory.Box(fg, "RailTop", new Vector3(0, 1.4f, 18f), new Vector3(880f, 0.12f, 0.18f), MaterialLibrary.Metal);
        }

        void Update()
        {
            if (cam == null || flat) return;
            t += Time.unscaledDeltaTime;
            float sway = Mathf.Sin(t * 0.22f) * 5f;
            cam.transform.position = Vector3.Lerp(cam.transform.position, new Vector3(sway, 12.5f + Mathf.Sin(t * 0.3f) * 0.5f, -58f + Mathf.Cos(t * 0.18f) * 4f), Time.unscaledDeltaTime * 1.4f);
            target = new Vector3(sway * 0.6f, 34f + Mathf.Sin(t * 0.27f) * 3f, 260f);
            Quaternion want = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, want, Time.unscaledDeltaTime * 1.6f);
        }

        void OnDestroy()
        {
            if (flat && cam != null) { cam.cullingMask = mask; cam.clearFlags = flags; cam.backgroundColor = back; }
            // the menu goes away while the new-game morning is already filming: that scene keeps the camera
            if (CameraRig.Instance != null && !(HomeManager.I != null && HomeManager.I.InIntro)) CameraRig.Instance.SetCinematic(false);
        }
    }
}
