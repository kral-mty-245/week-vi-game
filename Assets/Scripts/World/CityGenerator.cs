using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public partial class CityGenerator : MonoBehaviour
    {
        public static CityGenerator I;

        public Transform CityRoot;
        public Transform StaticRoot;
        public Transform DynamicRoot;
        public List<ShopInstance> Shops = new List<ShopInstance>();
        public List<Vector3> ParkingSpots = new List<Vector3>();
        public List<float> ParkingRotations = new List<float>();
        public List<Vector3> LandmarkPoints = new List<Vector3>();
        public Vector3 SpawnPoint = new Vector3(30f, 0.5f, 10f);
        public Vector3 IslandCenter = new Vector3(740f, 0f, 320f);
        public Vector3 VillaPosition = new Vector3(740f, 0f, 320f);
        public Vector3 PierPosition = new Vector3(870f, 0f, 320f);
        public float MainHalf = 533f;
        public RenderTexture MapRT;
        public Texture MapStyled;
        public Texture MapTex { get { return MapRT; } }   // the real top-down render (the dark GPS styling was rejected)
        public RenderTexture MinimapRT;
        public Camera MapCamera;
        public Camera MinimapCamera;
        /// <summary>World-space (x,z) centre and half size of the square area the full map camera captures (city grid + Starfish Island).</summary>
        // the full map now covers the gang base in the west and the far island in the east
        public static readonly Vector2 MapCenter = new Vector2(340f, 335f);
        public const float MapHalfExtent = 1800f;
        /// <summary>The area the big map shows now (Vice City, or Ortaköy in an Ortaköy game).</summary>
        public static Vector2 MapCenterNow = MapCenter;
        public static float MapHalfNow = MapHalfExtent;

        /// <summary>Re-renders the big map texture over another area.</summary>
        public void RenderMapFor(Vector2 center, float half)
        {
            MapCenterNow = center; MapHalfNow = half;
            if (MapCamera == null) return;
            MapCamera.orthographicSize = half;
            MapCamera.transform.position = new Vector3(center.x, 420f, center.y);
            MapCamera.farClipPlane = 1000f;
            if (HasPicture(center, half)) { Texture2D t = Resources.Load<Texture2D>(PictureName(center, half)); Graphics.Blit(t, MapRT); Resources.UnloadAsset(t); return; }
            RenderFullMap();
            if (mapOut == null) { mapOut = ""; foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-vcMapOut=")) mapOut = a.Substring(10); }
            if (mapOut != "")   // QA: writes the ready pictures for the phones
            {
                RenderTexture was = RenderTexture.active; RenderTexture.active = MapRT; Texture2D o = new Texture2D(MapRT.width, MapRT.height, TextureFormat.RGB24, false); o.ReadPixels(new Rect(0, 0, MapRT.width, MapRT.height), 0, 0); RenderTexture.active = was;
                System.IO.File.WriteAllBytes(mapOut + "/" + PictureName(center, half) + ".jpg", o.EncodeToJPG(88)); Destroy(o);
            }
        }
        static string mapOut; static readonly Dictionary<string, bool> pictures = new Dictionary<string, bool>();
        static string PictureName(Vector2 c, float half) { return "harita_" + Mathf.RoundToInt(c.x) + "_" + Mathf.RoundToInt(c.y) + "_" + Mathf.RoundToInt(half); }
        /// <summary>7.8: phones and boards take the map from a picture that was drawn beforehand. Drawing it there meant the whole district (7.5 million corners) in one go:
        /// a Galaxy A32 hung at 95 and 97 % and its graphics chip gave up, the screen stayed black.</summary>
        public bool HasPicture(Vector2 c, float half)
        {
            if (!GInput.Light || MapRT == null) return false; string n = PictureName(c, half); bool b;
            if (!pictures.TryGetValue(n, out b)) { Texture2D t = Resources.Load<Texture2D>(n); b = t != null; if (b) Resources.UnloadAsset(t); pictures[n] = b; }
            return b;
        }
        public Light Sun;
        public Material SkyMaterial;
        public bool Built { get; private set; }

        private readonly Dictionary<long, bool> landmarkBlocks = new Dictionary<long, bool>();
        private System.Random rng = new System.Random(90210);
        private Transform shopRoot;
        private Transform propRoot;
        private Transform envRoot;
        private float buildStart;

        void Awake()
        {
            I = this;
        }

        /// <summary>Sun, sky, weather and the map cameras: all that NOMI City and Ortaköy need from here. Los Angeles itself is only built when somebody goes there.</summary>
        public void BuildBase()
        {
            if (baseReady && CityRoot != null) return;
            baseReady = true; if (!MaterialLibrary.Ready) MaterialLibrary.Initialize();
            CityRoot = new GameObject("ViceCityWorld").transform;
            StaticRoot = new GameObject("Static").transform; StaticRoot.SetParent(CityRoot, false);
            DynamicRoot = new GameObject("Dynamic").transform; DynamicRoot.SetParent(CityRoot, false);
            envRoot = new GameObject("Environment").transform; envRoot.SetParent(StaticRoot, false);
            shopRoot = new GameObject("Shops").transform; shopRoot.SetParent(CityRoot, false);
            propRoot = new GameObject("Props").transform; propRoot.SetParent(StaticRoot, false);
            SetupEnvironment(); CreateMapCameras(); ShopPortals.Init(this);
        }
        bool baseReady, hidden;
        /// <summary>Los Angeles is switched off as a whole while the player is in another city (less to draw, less to compute).</summary>
        public void ShowCity(bool on)
        {
            if (!Built || CityRoot == null || hidden == !on) return; hidden = !on;
            foreach (Transform t in StaticRoot) if (t != envRoot) t.gameObject.SetActive(on);
            foreach (Transform t in envRoot) if (t.GetComponent<Light>() == null) t.gameObject.SetActive(on);
            shopRoot.gameObject.SetActive(on); DynamicRoot.gameObject.SetActive(on);
            foreach (string n in new[] { "FerryLine" }) { Transform t = transform.Find(n); if (t != null) t.gameObject.SetActive(on); }
            if (ViceCityBootstrap.I != null) ViceCityBootstrap.I.ShowExtras(on);
            Debug.Log("[City] Los Angeles " + (on ? "acik" : "kapali"));
        }

        public IEnumerator Build(Action<float, string> progress)
        {
            Entries.Clear();
            buildStart = Time.realtimeSinceStartup;
            Shops.Clear();
            ShopPortals.ClearPending();
            ParkingSpots.Clear();
            ParkingRotations.Clear();
            LandmarkPoints.Clear();
            landmarkBlocks.Clear();
            BuildBase();

            progress?.Invoke(0.02f, "Los Angeles silüeti oluşturuluyor...");
            yield return null;

            progress?.Invoke(0.12f, "Okyanus ve sahil hazırlanıyor...");
            BuildOceanAndBeach();
            BuildBridge();
            yield return null;

            UsingNew = GameSettings.NewCity && Array.IndexOf(Environment.GetCommandLineArgs(), "-vcClassicCity") < 0;
            if (UsingNew) yield return StartCoroutine(BuildNewCity(progress));
            else
            {
            progress?.Invoke(0.2f, "Yollar döşeniyor...");
            BuildRoads();
            yield return null;

            int total = 17 * (GameData.GridMaxZ + 9);
            int done = 0;
            for (int gx = -8; gx <= 8; gx++)
            {
                for (int gz = -8; gz <= GameData.GridMaxZ; gz++)
                {
                    Vector3 center = new Vector3(30f + gx * GameData.CellSize, 0.18f, 30f + gz * GameData.CellSize);
                    BuildBlock(gx, gz, center);
                    done++;
                    if (done % 7 == 0)
                    {
                        progress?.Invoke(0.2f + 0.66f * done / total, "Şehir inşa ediliyor... " + Mathf.RoundToInt(100f * done / total) + "%");
                        yield return null;
                    }
                }
            }
            }

            progress?.Invoke(0.89f, "Catalina Island hazırlanıyor...");
            yield return null;
            BuildIsland();
            progress?.Invoke(0.9f, "Plaj ve uzak ada hazırlanıyor...");
            yield return null;
            BuildGrandBeach();
            yield return null;
            BuildFarIsland();
            BuildGangTerritory();
            BuildNorth();          // CityNorth.cs: curved roads, odd buildings, the big walk-in landmarks
            BuildPavements();
            BuildBoundaries();
            // BuildDistantSkyline(): the grey slabs stood in the open sea and read as a glitch
            yield return null;

            progress?.Invoke(0.92f, "Sahne optimize ediliyor...");
            yield return null;
            bool whole = !SmartBoard.On && !GInput.Light && Array.IndexOf(Environment.GetCommandLineArgs(), "-vcEskiYigin") < 0;   // one mesh per material and square instead of thousands of batched pieces
            if (SmartBoard.On) SmartBoard.Lighten(); else if (!whole) yield return StartCoroutine(BatchStaticGeometry());
            TagCullLayers();   // CityCulling.cs
            Physics.SyncTransforms();
            ShopPortals.Init(this);   // after batching: the doors have to move
            if (SmartBoard.On || whole) yield return StartCoroutine(SmartBoard.Merge(StaticRoot, SmartBoard.On));

            progress?.Invoke(0.94f, "Harita ve minimap hazırlanıyor...");
            yield return new WaitForEndOfFrame();
            RenderFullMap();
            yield return null;

            progress?.Invoke(1f, "Los Angeles hazır.");
            Built = true;
            Debug.Log("[City] Built in " + (Time.realtimeSinceStartup - buildStart).ToString("0.0") + "s, shops: " + Shops.Count);
        }

        /// <summary>
        /// Every box, wall and sign in the city is its own GameObject (tens of thousands of renderers).
        /// Combining each block into a handful of static batches slashes CPU culling/draw overhead.
        /// Animated props (Sway/Spin) and 3D text are left alone.
        /// </summary>
        IEnumerator BatchStaticGeometry()
        {
            if (StaticRoot == null) yield break;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcNoBatch") >= 0) yield break;   // A/B profiling switch
            List<Transform> roots = new List<Transform>();
            for (int i = 0; i < StaticRoot.childCount; i++)
            {
                Transform c = StaticRoot.GetChild(i);
                if (c.name.StartsWith("Block_") || c.name == "Roads") roots.Add(c);
            }

            int batched = 0;
            List<GameObject> list = new List<GameObject>(512);
            for (int r = 0; r < roots.Count; r++)
            {
                list.Clear();
                MeshRenderer[] renderers = roots[r].GetComponentsInChildren<MeshRenderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null || mr.sharedMaterial == null) continue;
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    if (mr.GetComponent<TextMesh>() != null) continue;
                    if (mr.GetComponentInParent<Spin>() != null || mr.GetComponentInParent<Sway>() != null) continue;
                    if (mr.transform.parent != null && mr.transform.parent.name == "DoorHinge") continue;   // batching froze the doors shut
                    list.Add(mr.gameObject);
                }
                if (list.Count > 1)
                {
                    try { StaticBatchingUtility.Combine(list.ToArray(), roots[r].gameObject); batched += list.Count; }
                    catch (Exception e) { Debug.LogWarning("[City] Static batching failed for " + roots[r].name + ": " + e.Message); }
                }
                if (r % 6 == 5) yield return null;
            }
            Debug.Log("[City] Static batched " + batched + " renderers in " + roots.Count + " groups.");
        }

        void SetupEnvironment()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0009f;
            RenderSettings.fogColor = new Color(0.45f, 0.58f, 0.72f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.58f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.34f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.12f, 0.14f);

            SkyMaterial = MaterialLibrary.Skybox;
            RenderSettings.skybox = SkyMaterial;

            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(envRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(35f, -35f, 0);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = new Color(1f, 0.83f, 0.65f);
            Sun.intensity = 1.35f;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.82f;
            Sun.shadowBias = 0.04f;
            Sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sunGo.GetComponent<Light>();

            GameObject dn = new GameObject("DayNight");
            dn.transform.SetParent(CityRoot, false);
            DayNightCycle day = dn.AddComponent<DayNightCycle>();
            day.Sun = Sun;
            day.Sky = SkyMaterial;
            GameManager.I.DayNight = day;

            GameObject weather = new GameObject("Weather");
            weather.transform.SetParent(CityRoot, false);
            WeatherSystem w = weather.AddComponent<WeatherSystem>();
            w.Sun = Sun;
            GameManager.I.Weather = w;

            RenderSettings.reflectionIntensity = 0.7f;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
        }

        void BuildOceanAndBeach()
        {
            // the grid grew north (GridMaxZ): the ground and its collider must reach the new districts too
            float gExtra = (GameData.GridMaxZ - 8) * 60f, gDepth = 1120f + gExtra, gMid = gExtra * 0.5f;
            GameObject ground = MeshFactory.Ground(envRoot, "MainGround", new Vector3(0, 0, gMid), 1120f, gDepth, 80f, gDepth / 14f, MaterialLibrary.Grass);
            AddBoxCollider(ground, new Vector3(1120f, 0.3f, gDepth), new Vector3(0, -0.15f, 0));

            GameObject beach = MeshFactory.Ground(envRoot, "ViceBeach", new Vector3(548f, 0.035f, gMid), 34f, gDepth, 8f, gDepth / 8f, MaterialLibrary.Sand);
            GameObject beach2 = MeshFactory.Ground(envRoot, "SouthBeach", new Vector3(0, 0.03f, -543f), 1060f, 26f, 130f, 4f, MaterialLibrary.Sand);

            GameObject ocean = MeshFactory.Ground(envRoot, "Ocean", new Vector3(0, -0.08f, 0), 3600f, 3600f, 280f, 280f, MaterialLibrary.Water);
            WaterAnimator wa = ocean.AddComponent<WaterAnimator>();
            wa.Material = MaterialLibrary.Water;

            // the shore foam only runs north of the big beach (which has its own foam line further out)
            GameObject foam = MeshFactory.Ground(envRoot, "Foam", new Vector3(566.6f, 0.05f, 350f), 4.4f, 420f, 1f, 35f, MaterialLibrary.Foam);
            foam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Beach dressing
            for (int i = 0; i < 34; i++)
            {
                float z = -510f + i * 30f + (float)rng.NextDouble() * 12f;
                Vector3 pos = new Vector3(540f + (float)rng.NextDouble() * 18f, 0.12f, z);
                if (i % 3 == 0) MeshFactory.Palm(propRoot, pos, 0.85f + (float)rng.NextDouble() * 0.4f, rng.Next());
                if (i % 6 == 1)
                {
                    Color c = Color.HSVToRGB((float)rng.NextDouble(), 0.65f, 1f);
                    MeshFactory.Umbrella(propRoot, pos, c);
                }
            }
            // lifeguard towers
            for (int i = 0; i < 6; i++)
            {
                float z = -450f + i * 170f;
                GameObject tower = MeshFactory.Empty(propRoot, "Lifeguard", new Vector3(536f, 0.2f, z));
                MeshFactory.Box(tower.transform, "Base", new Vector3(0, 0.7f, 0), new Vector3(3f, 1.4f, 3f), MaterialLibrary.Wood);
                MeshFactory.Box(tower.transform, "Hut", new Vector3(0, 2.1f, 0), new Vector3(2.4f, 1.4f, 2.4f), MaterialLibrary.Cloth(new Color(0.95f, 0.75f, 0.3f)));
                MeshFactory.Box(tower.transform, "Roof", new Vector3(0, 2.9f, 0), new Vector3(2.8f, 0.18f, 2.8f), MaterialLibrary.Cloth(new Color(0.2f, 0.6f, 0.8f)));
            }
        }

        void BuildRoads()
        {
            GameObject roads = new GameObject("Roads");
            roads.transform.SetParent(StaticRoot, false);
            float length = 1070f;
            // north-south streets run the whole (taller) grid; east-west streets keep their length
            float zLen = 1070f + (GameData.GridMaxZ - 8) * 60f, zMid = (GameData.GridMaxZ - 8) * 30f;
            for (int i = -8; i <= 8; i++)
                MeshFactory.Road(roads.transform, "RoadZ" + i, new Vector3(i * 60f, 0.035f, zMid), 14f, zLen, true, MaterialLibrary.Asphalt);
            for (int i = -8; i <= GameData.GridMaxZ; i++)
            {
                GameObject xRoad = MeshFactory.Road(roads.transform, "RoadX" + i, new Vector3(0, 0.036f, i * 60f), 14f, length, true, MaterialLibrary.Asphalt);
                xRoad.transform.rotation = Quaternion.Euler(0, 90f, 0);
            }

            BuildRoadDetails(roads.transform);
        }

        /// <summary>Junction patches (no lane lines through crossings), zebra crossings and stop lines at every junction,
        /// concrete kerbs round every block, manholes and kerb drains. Everything is merged into a few meshes.</summary>
        void BuildRoadDetails(Transform roads)
        {
            System.Random r = new System.Random(911);
            QuadBatch plain = new QuadBatch(1f / 14f), white = new QuadBatch(1f), kerb = new QuadBatch(0.5f), iron = new QuadBatch(1f);
            for (int ix = -8; ix <= 8; ix++)
            {
                for (int iz = -8; iz <= GameData.GridMaxZ; iz++)
                {
                    float cx = ix * 60f, cz = iz * 60f;
                    plain.Flat(cx, cz, 0.042f, 14.2f, 14.2f);
                    // zebra on all four arms + stop line on the incoming lane
                    for (int s = -2; s <= 2; s++)
                    {
                        white.Flat(cx + s * 2.2f, cz - 9.5f, 0.05f, 1.05f, 3.2f);
                        white.Flat(cx + s * 2.2f, cz + 9.5f, 0.05f, 1.05f, 3.2f);
                        white.Flat(cx - 9.5f, cz + s * 2.2f, 0.05f, 3.2f, 1.05f);
                        white.Flat(cx + 9.5f, cz + s * 2.2f, 0.05f, 3.2f, 1.05f);
                    }
                    white.Flat(cx + 3.5f, cz - 11.7f, 0.05f, 6.6f, 0.45f);
                    white.Flat(cx - 3.5f, cz + 11.7f, 0.05f, 6.6f, 0.45f);
                    white.Flat(cx - 11.7f, cz - 3.5f, 0.05f, 0.45f, 6.6f);
                    white.Flat(cx + 11.7f, cz + 3.5f, 0.05f, 0.45f, 6.6f);
                    // a manhole or two in the road between this junction and the next
                    if (r.NextDouble() < 0.7) iron.Disc(cx + 30f, cz + (r.NextDouble() < 0.5 ? -3.2f : 3.2f), 0.048f, 0.42f);
                    if (r.NextDouble() < 0.7) iron.Disc(cx + (r.NextDouble() < 0.5 ? -3.2f : 3.2f), cz + 30f, 0.048f, 0.42f);
                }
            }
            for (int gx = -8; gx < 8; gx++)
            {
                for (int gz = -8; gz < GameData.GridMaxZ; gz++)
                {
                    float cx = gx * 60f + 30f, cz = gz * 60f + 30f;
                    // kerb: a concrete lip round the raised pavement (top at pavement level, visible face towards the road)
                    kerb.Box(cx, cz - 23.1f, 0.1f, 46.4f, 0.2f, 0.24f);
                    kerb.Box(cx, cz + 23.1f, 0.1f, 46.4f, 0.2f, 0.24f);
                    kerb.Box(cx - 23.1f, cz, 0.1f, 0.24f, 0.2f, 46.4f);
                    kerb.Box(cx + 23.1f, cz, 0.1f, 0.24f, 0.2f, 46.4f);
                    // storm drain grates in the gutter
                    iron.Flat(cx + 8f, cz - 23.55f, 0.046f, 0.9f, 0.45f);
                    iron.Flat(cx - 8f, cz + 23.55f, 0.046f, 0.9f, 0.45f);
                    iron.Flat(cx - 23.55f, cz + 8f, 0.046f, 0.45f, 0.9f);
                    iron.Flat(cx + 23.55f, cz - 8f, 0.046f, 0.45f, 0.9f);
                }
            }
            plain.Build(roads, "JunctionPatches", MaterialLibrary.AsphaltPlain, 1f / 14f);
            white.Build(roads, "RoadPaint", MaterialLibrary.PaintWhite, 1f);
            kerb.Build(roads, "Kerbs", MaterialLibrary.Concrete, 0.5f);
            iron.Build(roads, "ManholesDrains", MaterialLibrary.Cloth(new Color(0.09f, 0.09f, 0.1f)), 1f);
        }

        /// <summary>Collects many quads/boxes and emits them as one mesh (split at 60k vertices).</summary>
        class QuadBatch
        {
            readonly System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>();
            readonly System.Collections.Generic.List<Vector3> n = new System.Collections.Generic.List<Vector3>();
            readonly System.Collections.Generic.List<Vector2> uv = new System.Collections.Generic.List<Vector2>();
            readonly System.Collections.Generic.List<int> t = new System.Collections.Generic.List<int>();
            readonly System.Collections.Generic.List<Mesh> done = new System.Collections.Generic.List<Mesh>();
            readonly float uvScale;
            public QuadBatch(float uvScale) { this.uvScale = uvScale; }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float w, float h)
            {
                if (v.Count > 60000) Flush();
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, h)); uv.Add(new Vector2(w, h)); uv.Add(new Vector2(w, 0));
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Flat(float x, float z, float y, float sx, float sz)
            {
                float hx = sx * 0.5f, hz = sz * 0.5f;
                Quad(new Vector3(x - hx, y, z - hz), new Vector3(x - hx, y, z + hz), new Vector3(x + hx, y, z + hz), new Vector3(x + hx, y, z - hz), Vector3.up, sx, sz);
            }

            public void Disc(float x, float z, float y, float radius)
            {
                if (v.Count > 60000) Flush();
                int c = v.Count; const int seg = 14;
                v.Add(new Vector3(x, y, z)); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
                for (int k = 0; k < seg; k++)
                {
                    float a = -k * Mathf.PI * 2f / seg;
                    v.Add(new Vector3(x + Mathf.Cos(a) * radius, y, z + Mathf.Sin(a) * radius)); n.Add(Vector3.up); uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int k = 0; k < seg; k++) { t.Add(c); t.Add(c + 1 + k); t.Add(c + 1 + (k + 1) % seg); }
            }

            public void Box(float x, float z, float y, float sx, float sy, float sz)
            {
                float hx = sx * 0.5f, hy = sy * 0.5f, hz = sz * 0.5f;
                Vector3 p = new Vector3(x, y, z);
                Vector3[] q = {
                    p + new Vector3(-hx, -hy, -hz), p + new Vector3(-hx, hy, -hz), p + new Vector3(hx, hy, -hz), p + new Vector3(hx, -hy, -hz),
                    p + new Vector3(-hx, -hy, hz), p + new Vector3(-hx, hy, hz), p + new Vector3(hx, hy, hz), p + new Vector3(hx, -hy, hz) };
                Quad(q[0], q[1], q[2], q[3], Vector3.back, sx, sy);      // -z
                Quad(q[7], q[6], q[5], q[4], Vector3.forward, sx, sy);   // +z
                Quad(q[4], q[5], q[1], q[0], Vector3.left, sz, sy);      // -x
                Quad(q[3], q[2], q[6], q[7], Vector3.right, sz, sy);     // +x
                Quad(q[1], q[5], q[6], q[2], Vector3.up, sx, sz);        // top
            }

            void Flush()
            {
                if (v.Count == 0) return;
                Mesh m = new Mesh();
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                Vector2[] u = uv.ToArray();
                for (int i = 0; i < u.Length; i++) u[i] *= uvScale;
                m.SetVertices(v); m.SetNormals(n); m.uv = u; m.SetTriangles(t, 0);
                m.RecalculateBounds();
                done.Add(m);
                v.Clear(); n.Clear(); uv.Clear(); t.Clear();
            }

            public void Build(Transform parent, string name, Material mat, float unused)
            {
                Flush();
                for (int i = 0; i < done.Count; i++)
                {
                    GameObject go = new GameObject(name + (i > 0 ? i.ToString() : ""));
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = done[i];
                    MeshRenderer mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        void BuildBlock(int gx, int gz, Vector3 center)
        {
            long key = BlockKey(gx, gz);
            // platform / sidewalk
            GameObject block = new GameObject("Block_" + gx + "_" + gz);
            block.transform.SetParent(StaticRoot, false);
            block.transform.position = Vector3.zero;
            GameObject platform = MeshFactory.Ground(block.transform, "Platform", new Vector3(center.x, 0.18f, center.z), 46f, 46f, 11.5f, 11.5f, MaterialLibrary.Sidewalk);
            // 4.10: the pavement still looks raised, but its collider has a long, gentle invisible slope instead of an
            // 18 cm step, so cars and bikes roll onto it like flat ground (the old step + short kerb ramp threw them about)
            AddPavementCollider(block.transform, center);

            bool landmark = BuildLandmark(gx, gz, center, block.transform, key);
            if (!landmark)
            {
                BuildGenericBlock(gx, gz, center, block.transform);
            }

            // street corner props
            if (Mathf.Abs(gx) < 9 && Mathf.Abs(gz) < 9)
            {
                if (((gx + gz) & 1) == 0)
                {
                    MeshFactory.StreetLight(propRoot, new Vector3(center.x - 21f, 0.18f, center.z - 21f), 0);
                    MeshFactory.StreetLight(propRoot, new Vector3(center.x + 21f, 0.18f, center.z + 21f), 180);
                }
                if (rng.NextDouble() < 0.42)
                {
                    float px = center.x + (rng.NextDouble() > 0.5 ? 19f : -19f);
                    float pz = center.z + (float)(rng.NextDouble() * 34 - 17);
                    MeshFactory.Palm(propRoot, new Vector3(px, 0.18f, pz), 0.75f + (float)rng.NextDouble() * 0.35f, rng.Next());
                }
                if (rng.NextDouble() < 0.18)
                {
                    MeshFactory.Bench(propRoot, new Vector3(center.x + (float)(rng.NextDouble() * 24 - 12), 0.18f, center.z - 21f), 180);
                }
                if (rng.NextDouble() < 0.35)
                {
                    MeshFactory.TrashBin(propRoot, new Vector3(center.x + 20f, 0.18f, center.z + 18f));
                }
                // Traffic light on the diagonal corner keeps junctions readable.
                if (((gx * 3 + gz * 5) & 1) == 0)
                {
                    float cornerX = center.x + (gx % 2 == 0 ? 25.5f : -25.5f);
                    float cornerZ = center.z + (gz % 2 == 0 ? 25.5f : -25.5f);
                    // the pole stands on the pavement corner (it used to stand inside the junction), the arm hangs
                    // over one of the two streets and the lamps follow that street's signal
                    int jix = Mathf.RoundToInt(cornerX / 60f), jiz = Mathf.RoundToInt(cornerZ / 60f);
                    float sx = Mathf.Sign(cornerX - jix * 60f), sz = Mathf.Sign(cornerZ - jiz * 60f);
                    if (sx == 0f) sx = 1f; if (sz == 0f) sz = 1f;
                    bool overXRoad = (((gx * 3 + gz * 5) >> 1) & 1) == 0;
                    // local +x of the prop is the arm: point it back towards the road it controls
                    float rotY = overXRoad ? (sz > 0f ? 90f : 270f) : (sx > 0f ? 180f : 0f);
                    GameObject tl = MeshFactory.TrafficLight(propRoot, new Vector3(jix * 60f + sx * 8.2f, 0.18f, jiz * 60f + sz * 8.2f), rotY);
                    TrafficSignals.Register(tl, jix, jiz, !overXRoad);
                }
                if (rng.NextDouble() < 0.5)
                {
                    float hx = center.x + (rng.NextDouble() > 0.5 ? 20.5f : -20.5f);
                    MeshFactory.Hydrant(propRoot, new Vector3(hx, 0.18f, center.z - 20.5f));
                }
                if (rng.NextDouble() < 0.28)
                {
                    MeshFactory.BusStop(propRoot, new Vector3(center.x + 15f, 0.18f, center.z - 21f), 0f);
                }
                if (rng.NextDouble() < 0.3)
                {
                    MeshFactory.Planter(propRoot, new Vector3(center.x - 15f, 0.18f, center.z - 21f), rng.Next());
                }
                if (rng.NextDouble() < 0.16 && Mathf.Abs(gx) < 7 && Mathf.Abs(gz) < 7)
                {
                    Color adColor = rng.NextDouble() < 0.5f ? new Color(1f, 0.3f, 0.62f) : new Color(0.25f, 0.85f, 1f);
                    string[] ads = { "L.A. FM 101", "PALM COLA", "OCEAN AVENUE", "NEON NIGHTS" };
                    MeshFactory.Billboard(propRoot, new Vector3(center.x - 6f, 0.18f, center.z + 12f), 180f, adColor, ads[rng.Next(ads.Length)]);
                }
            }

            // curb wedges (cars can mount the pavement) and extra street furniture; uses its own random stream
            AddStreetDressing(block.transform, gx, gz, center);

            // parked cars along some blocks
            if (rng.NextDouble() < 0.35 && !landmark)
            {
                ParkingSpots.Add(new Vector3(center.x - 18f, 0.1f, center.z - 24.3f));
                ParkingRotations.Add(90f);   // along the kerb (it used to stand across the middle of the street)
            }
        }

        void BuildGenericBlock(int gx, int gz, Vector3 center, Transform block)
        {
            ZoneDef zone = GameData.ZoneAt(center);
            string arch = zone != null ? zone.architecture : "deco";
            double roll = rng.NextDouble();

            if (roll < 0.10 && arch != "glass" && arch != "industrial")
            {
                BuildPark(block, center);
                return;
            }
            if (roll < 0.17 && (arch == "industrial" || arch == "suburban"))
            {
                BuildParking(block, center);
                return;
            }
            if (roll < 0.21 && arch == "industrial")
            {
                BuildConstruction(block, center);
                return;
            }

            bool two = rng.NextDouble() < 0.28 && arch != "glass" && arch != "luxury";
            float height = HeightFor(arch);
            ShopKind? shop = PickShopFor(zone, gx, gz);
            Color shopColor = shop.HasValue ? GameData.ShopColors[shop.Value] : Color.white;

            if (two)
            {
                float w = 16f + (float)rng.NextDouble() * 5f;
                BuildBuilding(center + new Vector3(-10f, 0, 0), w, 32f, height * 0.72f, arch, block, shop, shopColor);
                BuildBuilding(center + new Vector3(10.5f, 0, 0), w * 0.9f, 30f, height * 1.05f, arch, block, null, Color.white);
            }
            else
            {
                float w = 28f + (float)rng.NextDouble() * 7f;
                float d = 30f + (float)rng.NextDouble() * 5f;
                // 4.12: the glass towers have no 3D model, so they were plain boxes: give the office blocks real shapes
                if (!shop.HasValue && arch == "glass" && rng.NextDouble() < 0.6)
                {
                    if (nrng == null) nrng = new System.Random(777);
                    int[] shapes = { 0, 1, 3, 4, 6, 1, 3 };
                    OddBuilding(block, "Tower", block.InverseTransformPoint(new Vector3(center.x, 0.18f, center.z)), rng.NextDouble() < 0.5 ? 0f : 90f, shapes[rng.Next(shapes.Length)], Mathf.Min(w, d), Mathf.Min(w, d), height, MaterialLibrary.Facade(arch));
                    return;
                }
                BuildBuilding(center, w, d, height, arch, block, shop, shopColor);
            }
        }

        float HeightFor(string arch)
        {
            switch (arch)
            {
                case "glass": return 55f + (float)rng.NextDouble() * 85f;
                case "deco": return 20f + (float)rng.NextDouble() * 38f;
                case "latin": return 10f + (float)rng.NextDouble() * 20f;
                case "suburban": return 7f + (float)rng.NextDouble() * 12f;
                case "industrial": return 9f + (float)rng.NextDouble() * 14f;
                case "luxury": return 12f + (float)rng.NextDouble() * 10f;
                case "island": return 10f + (float)rng.NextDouble() * 12f;
            }
            return 18f;
        }

        ShopKind? PickShopFor(ZoneDef zone, int gx, int gz)
        {
            if (zone == null) return null;
            if ((gx == -1 && gz == 0) || (gx == 2 && gz == 1) || (gx == -2 && gz == -1)) { rng.NextDouble(); return ShopKind.Salon; }
            if ((gx == 0 && gz == 1) || (gx == 1 && gz == -1) || (gx == -2 && gz == 1)) { rng.NextDouble(); return ShopKind.Greengrocer; }
            if (rng.NextDouble() > 0.56) return null;
            ShopKind[] pool;
            switch (zone.architecture)
            {
                case "glass": pool = new[] { ShopKind.Cafe, ShopKind.Bank, ShopKind.Tech, ShopKind.Restaurant, ShopKind.Salon, ShopKind.Library, ShopKind.RealEstate, ShopKind.Office, ShopKind.Jeweler, ShopKind.Office, ShopKind.Pizza }; break;
                case "latin": pool = new[] { ShopKind.Greengrocer, ShopKind.Salon, ShopKind.Market, ShopKind.Bar, ShopKind.Music, ShopKind.Cafe, ShopKind.Restaurant, ShopKind.Pharmacy, ShopKind.Tattoo, ShopKind.Burger, ShopKind.Apartment, ShopKind.Arcade }; break;
                case "suburban": pool = new[] { ShopKind.Greengrocer, ShopKind.Salon, ShopKind.Market, ShopKind.Cafe, ShopKind.School, ShopKind.Gym, ShopKind.Pharmacy, ShopKind.Apartment, ShopKind.Apartment, ShopKind.Pizza, ShopKind.Bowling, ShopKind.Police }; break;
                case "industrial": pool = new[] { ShopKind.Mechanic, ShopKind.Gas, ShopKind.Market, ShopKind.Bar, ShopKind.CarDealer, ShopKind.Gunshop, ShopKind.Gas, ShopKind.Bowling }; break;
                case "mansion": pool = new[] { ShopKind.Casino, ShopKind.Restaurant, ShopKind.Bar, ShopKind.Salon, ShopKind.Jeweler, ShopKind.CarDealer }; break;
                case "island": pool = new[] { ShopKind.Marina, ShopKind.Hotel, ShopKind.Restaurant, ShopKind.Salon }; break;
                default: pool = new[] { ShopKind.Salon, ShopKind.Greengrocer, ShopKind.Hotel, ShopKind.Bar, ShopKind.Clothing, ShopKind.Cafe, ShopKind.Restaurant, ShopKind.Market, ShopKind.Pharmacy, ShopKind.Cinema, ShopKind.Burger, ShopKind.Arcade, ShopKind.Jeweler, ShopKind.Police, ShopKind.Gas, ShopKind.Bank, ShopKind.Market, ShopKind.Apartment, ShopKind.Clothing }; break;
            }
            return pool[rng.Next(pool.Length)];
        }

        GameObject BuildBuilding(Vector3 center, float width, float depth, float height, string arch, Transform block, ShopKind? shop, Color shopColor)
        {
            Material facade = MaterialLibrary.Facade(arch);
            int shellStart = block.childCount;
            GameObject b = MeshFactory.Building(block, "Building", new Vector3(center.x, 0.18f, center.z), width, depth, height, facade, MaterialLibrary.Roof, true);
            b.transform.SetParent(block, true);
            b.transform.position = new Vector3(center.x, 0.18f, center.z);

            // setbacks for taller buildings
            if (height > 34f)
            {
                float h2 = height * 0.28f;
                GameObject top = MeshFactory.Building(block, "Setback", new Vector3(center.x, 0.18f + height, center.z), width * 0.72f, depth * 0.72f, h2, facade, MaterialLibrary.Roof, false);
                top.transform.SetParent(block, true);
                top.transform.position = new Vector3(center.x, 0.18f + height, center.z);
                if (height > 70f)
                {
                    GameObject top2 = MeshFactory.Building(block, "Crown", new Vector3(center.x, 0.18f + height + h2, center.z), width * 0.45f, depth * 0.45f, h2 * 0.55f, facade, MaterialLibrary.Roof, false);
                    top2.transform.SetParent(block, true);
                    top2.transform.position = new Vector3(center.x, 0.18f + height + h2, center.z);
                    AddAntenna(block, new Vector3(center.x, 0.18f + height + h2 * 1.55f, center.z), height * 0.2f);
                }
            }

            // rooftop details: parapet, HVAC, water tanks so the skyline is not a slab.
            float topY = 0.18f + height;
            MeshFactory.Box(block, "ParapetN", new Vector3(center.x, topY + 0.35f, center.z - depth * 0.5f), new Vector3(width, 0.7f, 0.24f), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "ParapetS", new Vector3(center.x, topY + 0.35f, center.z + depth * 0.5f), new Vector3(width, 0.7f, 0.24f), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "ParapetW", new Vector3(center.x - width * 0.5f, topY + 0.35f, center.z), new Vector3(0.24f, 0.7f, depth), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "ParapetE", new Vector3(center.x + width * 0.5f, topY + 0.35f, center.z), new Vector3(0.24f, 0.7f, depth), MaterialLibrary.Concrete);
            MeshFactory.RooftopAC(block, new Vector3(center.x + (float)rng.NextDouble() * width * 0.3f - width * 0.15f, topY, center.z + (float)rng.NextDouble() * depth * 0.2f));
            if (height < 40f && rng.NextDouble() < 0.45)
            {
                MeshFactory.WaterTank(block, new Vector3(center.x - width * 0.24f, topY, center.z + depth * 0.2f));
            }
            if (height > 18f && rng.NextDouble() < 0.25)
            {
                AddAntenna(block, new Vector3(center.x + width * 0.22f, topY, center.z - depth * 0.2f), 3f + (float)rng.NextDouble() * 4f);
            }
            if (height > 22f)
            {
                AddNeonTrim(block, center, width, depth, height, shopColor);
            }
            int shellEnd = block.childCount;

            // storefront
            if (shop.HasValue)
            {
                string name = LandmarkShopName(shop.Value, (int)(center.x * 7 + center.z * 13));
                AddShop(shop.Value, name, new Vector3(center.x, 0.24f, center.z - 22.5f), center, b, false);
                BuildStorefront(block, center, width, depth, shopColor, name);
            }
            else
            {
                BuildPlainStorefront(block, center, width, depth); Entries[Entries.Count - 1].h = height;
            }

            // balconies / awnings on selected styles
            if (arch == "latin" || arch == "deco")
            {
                for (int i = 1; i <= Mathf.Min(3, Mathf.FloorToInt(height / 8f)); i++)
                {
                    float y = 0.18f + i * 5.5f;
                    Box(block, "Balcony", new Vector3(center.x, y, center.z - depth * 0.5f - 0.55f), new Vector3(width * 0.62f, 0.12f, 1.1f), MaterialLibrary.Concrete);
                }
            }
            DressBuildingModel(block, b, arch, width, depth, height, shellStart, shellEnd);
            return b;
        }

        /// <summary>Real 3D building model (Tripo) per architecture style; the box shell becomes its far LOD.</summary>
        void DressBuildingModel(Transform block, GameObject shell, string arch, float width, float depth, float height, int from, int to)
        {
            if (!ModelLibrary.Enabled) return;
            string file = "bld_" + arch;
            if (ModelLibrary.Get(file) == null) return;
            float total = height;
            if (height > 34f) total += height * 0.28f * (height > 70f ? 1.55f : 1f);
            List<GameObject> extra = new List<GameObject>();
            for (int i = from; i < to && i < block.childCount; i++)
            {
                GameObject g = block.GetChild(i).gameObject;
                if (g != shell && !g.name.StartsWith("Neon")) extra.Add(g);
            }
            foreach (Transform t in block)
                if (t.name == "Balcony" && Mathf.Abs(t.position.x - shell.transform.position.x) < width * 0.5f) extra.Add(t.gameObject);
            ModelLibrary.DressBuilding(shell, file, width, depth, total, extra);
        }

        void AddNeonTrim(Transform block, Vector3 center, float width, float depth, float height, Color color)
        {
            Color c = color == Color.white ? new Color(1f, 0.35f, 0.65f) : color;
            Material neon = MaterialLibrary.Neon(c);
            float h = Mathf.Min(height * 0.4f, 16f);
            float z = center.z - depth * 0.5f - 0.06f;
            // Thin vertical accents only; a full-width bar reads as a floating laser.
            Box(block, "NeonL", new Vector3(center.x - width * 0.5f + 0.5f, 0.18f + h * 0.5f + 4f, z), new Vector3(0.06f, h, 0.06f), neon);
            Box(block, "NeonR", new Vector3(center.x + width * 0.5f - 0.5f, 0.18f + h * 0.5f + 4f, z), new Vector3(0.06f, h, 0.06f), neon);
            Box(block, "NeonCrown", new Vector3(center.x, 0.18f + height - 0.8f, z), new Vector3(width * 0.3f, 0.07f, 0.07f), neon);
            // towers get a glowing outline hugging the roof edge, the Vice skyline look at night
            if (height > 38f)
            {
                float top = 0.18f + height - 0.15f;
                Box(block, "RoofNeonF", new Vector3(center.x, top, center.z - depth * 0.5f - 0.05f), new Vector3(width + 0.1f, 0.12f, 0.12f), neon);
                Box(block, "RoofNeonB", new Vector3(center.x, top, center.z + depth * 0.5f + 0.05f), new Vector3(width + 0.1f, 0.12f, 0.12f), neon);
                Box(block, "RoofNeonL", new Vector3(center.x - width * 0.5f - 0.05f, top, center.z), new Vector3(0.12f, 0.12f, depth + 0.1f), neon);
                Box(block, "RoofNeonR", new Vector3(center.x + width * 0.5f + 0.05f, top, center.z), new Vector3(0.12f, 0.12f, depth + 0.1f), neon);
            }
        }

        void AddAntenna(Transform block, Vector3 pos, float height)
        {
            MeshFactory.Cylinder(block, "Antenna", pos + Vector3.up * height * 0.5f, 0.08f, height, MaterialLibrary.Metal, 5);
            MeshFactory.Sphere(block, "AntennaLight", pos + Vector3.up * height, Vector3.one * 0.32f, MaterialLibrary.LampRed);
        }

        GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            return MeshFactory.Box(parent, name, pos, size, mat);
        }

        void BuildStorefront(Transform block, Vector3 center, float width, float depth, Color color, string shopName, bool withSign = true)
        {
            float z = center.z - depth * 0.5f - 0.1f;
            MeshFactory.Box(block, "StoreFront", new Vector3(center.x, 2.6f, z), new Vector3(width * 0.86f, 3.2f, 0.12f), MaterialLibrary.DarkGlass);
            ShopPortals.Register(block, new Vector3(center.x, 0.24f, z), width, color);   // 5.0: the glass bay and its door (ShopPortals.cs)
            MeshFactory.Awning(block, "Awning", new Vector3(center.x, 4.35f, z - 1.1f), width * 0.8f, color);
            if (withSign) MeshFactory.NeonSign(block, "ShopSign", shopName, color, new Vector3(center.x, 5.45f, z - 0.14f), Mathf.Min(width * 0.72f, 10f), 1.35f);
            MeshFactory.Box(block, "LightBar", new Vector3(center.x, 3.95f, z - 0.18f), new Vector3(width * 0.52f, 0.06f, 0.06f), MaterialLibrary.Neon(color));
        }

        void BuildPlainStorefront(Transform block, Vector3 center, float width, float depth)
        {
            float z = center.z - depth * 0.5f - 0.1f;
            // an apartment house: a porch with a glass door instead of a dead shop window
            Transform g = new GameObject("ApartmanKapisi").transform; g.SetParent(block, false); g.localPosition = new Vector3(center.x, 0.18f, z + 0.1f); Porch(g, 0.75f, 14f);
        }
        /// <summary>7.8: the street doors of the buildings without a shop; they lead into the houses of Apartments.cs.</summary>
        public class StreetEntry { public Transform t; public float h; public Vector3 p { get { return t.position; } } public Vector3 n { get { Vector3 f = t.forward; f.y = 0f; return f.normalized; } } }   // a mark in the plot: plots are turned and moved after they are built
        public static readonly List<StreetEntry> Entries = new List<StreetEntry>();
        static void Entry(Transform under, Vector3 p, Vector3 n, float h) { Transform t = new GameObject("KapiYeri").transform; t.SetParent(under, false); t.localPosition = p; t.localRotation = Quaternion.LookRotation(n); Entries.Add(new StreetEntry { t = t, h = h }); }

        void AddShop(ShopKind kind, string name, Vector3 entrance, Vector3 center, GameObject building, bool landmark)
        {
            ShopInstance s = new ShopInstance();
            s.kind = kind;
            s.name = name;
            s.entrance = new Vector3(entrance.x, 0.24f, entrance.z);
            s.center = center;
            s.seed = rng.Next();
            s.landmark = landmark;
            s.zone = GameData.ZoneAt(center) != null ? GameData.ZoneAt(center).name : "Los Angeles";
            s.building = building;
            Shops.Add(s);
        }

        string LandmarkShopName(ShopKind kind, int seed)
        {
            string[] names;
            switch (kind)
            {
                case ShopKind.Market: names = new[] { "ÇOK MARKET" }; break;
                case ShopKind.Gunshop: names = new[] { "IRON & LEAD", "L.A. ARMS", "THE LOCKER", "SILENT SHOT" }; break;
                case ShopKind.Restaurant: names = new[] { "CASA DEL SOL", "NEON GRILL", "PIER 66", "SALT & LIME", "EL TROPICO" }; break;
                case ShopKind.Pharmacy: names = new[] { "L.A. PHARMACY", "PALM CARE", "24H MEDS" }; break;
                case ShopKind.Clothing: names = new[] { "NEON THREADS", "MIAMI L.A.", "SALTWATER", "GOLDEN HANGER" }; break;
                case ShopKind.Mechanic: names = new[] { "SUNSET GARAGE", "NITRO CITY", "PALM AUTO" }; break;
                case ShopKind.Bar: names = new[] { "JUICE ANCHOR", "NEON SMOOTHIE", "HAVANA JUICE", "SILVER SHAKE" }; break;
                case ShopKind.Cafe: names = new[] { "CAFE SOL", "L.A. BEAN", "OCEAN BREW", "LA TERRAZA" }; break;
                case ShopKind.Airport: names = new[] { "L.A. AIR", "SKYLINE TERMINAL" }; break;
                case ShopKind.Hospital: names = new[] { "L.A. GENERAL", "ST. PALM HOSPITAL" }; break;
                case ShopKind.School: names = new[] { "L.A. HIGH", "PALM GROVE SCHOOL" }; break;
                case ShopKind.Bank: names = new[] { "OCEAN BANK", "L.A. CREDIT", "STARFISH BANK" }; break;
                case ShopKind.Gym: names = new[] { "IRON BEACH", "PALM FITNESS", "THE RING" }; break;
                case ShopKind.Salon: names = new[] { "BERBER KEMAL", "L.A. BARBER", "MAKAS & USTURA" }; break;
                case ShopKind.Greengrocer: names = new[] { "MANAV HASAN", "TAZE MEYVE", "YEŞİL MANAV" }; break;
                case ShopKind.Gas: names = new[] { "PALM GAS", "L.A. FUEL", "LAST STOP" }; break;
                case ShopKind.Library: names = new[] { "L.A. LIBRARY", "OLD HARBOR BOOKS" }; break;
                case ShopKind.Cinema: names = new[] { "STARLIGHT CINEMA", "L.A. SCREEN" }; break;
                case ShopKind.Museum: names = new[] { "L.A. MUSEUM", "NEON ART HOUSE" }; break;
                case ShopKind.Hotel: names = new[] { "OCEAN VIEW HOTEL", "PALM ROYALE", "STARFISH INN", "THE BREEZE" }; break;
                case ShopKind.Marina: names = new[] { "STARFISH MARINA", "L.A. BOAT CLUB", "BLUE CURRENT" }; break;
                case ShopKind.RealEstate: names = new[] { "L.A. REALTY", "PALM & KEY", "STARFISH PROPERTIES" }; break;
                case ShopKind.Tech: names = new[] { "NEON TECH", "BYTE HOUSE", "L.A. DIGITAL" }; break;
                case ShopKind.Music: names = new[] { "VINYL L.A.", "SALSA RECORDS", "THE AMP" }; break;
                case ShopKind.Casino: names = new[] { "GOLDEN PALM", "LUCKY 7", "THE HIGH ROLLER" }; break;
                case ShopKind.Jeweler: names = new[] { "DIAMOND COAST", "GOLD & GLOW", "PEARL BAY JEWELS" }; break;
                case ShopKind.Police: names = new[] { "WLPD MERKEZ", "WLPD SAHİL KARAKOLU" }; break;
                case ShopKind.Office: names = new[] { "ATLAS TOWER", "BAYFRONT PLAZA", "NEON CORP" }; break;
                case ShopKind.Apartment: names = new[] { "PALM RESIDENCE", "CORAL APARTMANI", "SUNRISE KONUTLARI", "MAVİ APARTMAN" }; break;
                case ShopKind.Arcade: names = new[] { "PIXEL PALACE", "8-BIT BEACH", "NEON ARCADE" }; break;
                case ShopKind.Bowling: names = new[] { "STRIKE CITY", "LUCKY LANES" }; break;
                case ShopKind.Tattoo: names = new[] { "INK ISLAND", "IĞNE & MÜREKKEP", "NEON INK" }; break;
                case ShopKind.Burger: names = new[] { "BURGER BAY", "KÖFTE KING", "DOUBLE CHEESE" }; break;
                case ShopKind.Pizza: names = new[] { "PIZZA PORTO", "NAPOLI SLICE", "FIRIN USTA" }; break;
                case ShopKind.CarDealer: names = new[] { "L.A. MOTORS", "PREMIUM CARS", "SUNSET AUTO GALERİ" }; break;
                default: names = new[] { "L.A. SHOP" }; break;
            }
            return names[Mathf.Abs(seed) % names.Length];
        }

        void BuildPark(Transform block, Vector3 center)
        {
            GameObject park = MeshFactory.Ground(block, "ParkGrass", new Vector3(center.x, 0.21f, center.z), 42f, 42f, 9f, 9f, MaterialLibrary.Grass);
            for (int i = 0; i < 6; i++)
            {
                float a = (float)rng.NextDouble() * 360f;
                float r = 4f + (float)rng.NextDouble() * 12f;
                MeshFactory.Palm(propRoot, new Vector3(center.x + Mathf.Cos(a) * r, 0.2f, center.z + Mathf.Sin(a) * r), 0.8f + (float)rng.NextDouble() * 0.5f, rng.Next());
            }
            MeshFactory.Cylinder(propRoot, "Fountain", new Vector3(center.x, 0.65f, center.z), 4f, 1.1f, MaterialLibrary.Concrete, 20);
            MeshFactory.Cylinder(propRoot, "FountainWater", new Vector3(center.x, 1.22f, center.z), 3.5f, 0.06f, MaterialLibrary.Water, 20);
            MeshFactory.Bench(propRoot, new Vector3(center.x + 9f, 0.24f, center.z - 6f), -90);
            MeshFactory.Bench(propRoot, new Vector3(center.x - 9f, 0.24f, center.z + 6f), 90);
        }

        void BuildParking(Transform block, Vector3 center)
        {
            MeshFactory.Ground(block, "ParkingLot", new Vector3(center.x, 0.21f, center.z), 40f, 40f, 1f, 8f, MaterialLibrary.Asphalt);
            for (int i = 0; i < 6; i++)
            {
                float x = center.x - 16f + i * 6.2f;
                MeshFactory.Box(block, "ParkLine", new Vector3(x, 0.24f, center.z), new Vector3(0.12f, 0.02f, 8f), MaterialLibrary.PaintWhite);
            }
            BuildConstructionFence(block, center);
            ParkingSpots.Add(new Vector3(center.x + 3f, 0.1f, center.z - 17f));
            ParkingRotations.Add(90f);
        }

        void BuildConstruction(Transform block, Vector3 center)
        {
            MeshFactory.Ground(block, "Dirt", new Vector3(center.x, 0.21f, center.z), 40f, 40f, 6f, 6f, MaterialLibrary.Sand);
            MeshFactory.Box(block, "CraneBase", new Vector3(center.x + 8f, 3f, center.z), new Vector3(1.4f, 6f, 1.4f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "CraneArm", new Vector3(center.x + 2f, 6.2f, center.z), new Vector3(18f, 0.35f, 0.35f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "CraneHook", new Vector3(center.x - 6f, 3.2f, center.z), new Vector3(0.08f, 6.2f, 0.08f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "Container", new Vector3(center.x - 12f, 1.5f, center.z + 10f), new Vector3(6f, 2.6f, 2.6f), MaterialLibrary.Cloth(new Color(0.8f, 0.35f, 0.15f)));
            BuildConstructionFence(block, center);
            MeshFactory.Beacon(block, "SiteLight", new Color(1f, 0.6f, 0.1f), 1.2f, 4f);
        }

        void BuildConstructionFence(Transform block, Vector3 center)
        {
            for (int i = -2; i <= 2; i++)
            {
                MeshFactory.Box(block, "Fence", new Vector3(center.x + i * 8f, 0.8f, center.z - 20f), new Vector3(6f, 1.4f, 0.1f), MaterialLibrary.Metal);
            }
        }

        static Mesh pavementMesh;

        /// <summary>Flat top at pavement height (46 x 46) with a 2.2 m slope down to the road on every side.</summary>
        void AddPavementCollider(Transform block, Vector3 center)
        {
            if (pavementMesh == null)
            {
                const float top = 0.18f, bot = -0.03f, a = 23f, b = 25.2f;
                var v = new System.Collections.Generic.List<Vector3>();
                var t = new System.Collections.Generic.List<int>();
                System.Action<Vector3, Vector3, Vector3, Vector3, Vector3> quad = (p0, p1, p2, p3, outward) =>
                {
                    int i = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                    bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0f;
                    if (!flip) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                };
                Vector3 tA = new Vector3(-a, top, -a), tB = new Vector3(-a, top, a), tC = new Vector3(a, top, a), tD = new Vector3(a, top, -a);
                Vector3 bA = new Vector3(-b, bot, -b), bB = new Vector3(-b, bot, b), bC = new Vector3(b, bot, b), bD = new Vector3(b, bot, -b);
                quad(tA, tB, tC, tD, Vector3.up);
                quad(bA, tA, tD, bD, new Vector3(0f, 1f, -1f));   // south slope
                quad(bB, bC, tC, tB, new Vector3(0f, 1f, 1f));    // north
                quad(bA, bB, tB, tA, new Vector3(-1f, 1f, 0f));   // west
                quad(bD, tD, tC, bC, new Vector3(1f, 1f, 0f));    // east
                quad(bA, bD, bC, bB, Vector3.down);
                pavementMesh = new Mesh { name = "PavementCollider" };
                pavementMesh.SetVertices(v);
                pavementMesh.SetTriangles(t, 0);
                pavementMesh.RecalculateNormals();
                pavementMesh.RecalculateBounds();
            }
            GameObject go = new GameObject("PavementCollider");
            go.transform.SetParent(block, false);
            go.transform.position = new Vector3(center.x, 0f, center.z);
            go.AddComponent<MeshCollider>().sharedMesh = pavementMesh;
        }

        void AddBoxCollider(GameObject go, Vector3 size, Vector3 center)
        {
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size; bc.center = center;
        }

        public Vector3 StreetPointNear(Vector3 pos)
        {
            int gx = Mathf.RoundToInt((pos.x - 30f) / 60f);
            int gz = Mathf.RoundToInt((pos.z - 30f) / 60f);
            if (InNorth(pos) && NorthRoads.Count > 0)
            {
                int nr, ni; float ns;
                if (Pedestrian.NearestNorthRoad(pos, out nr, out ni, out ns)) return Pedestrian.NorthSidewalkPoint(nr, ni, rng.Next(2) == 0 ? 1f : -1f, 0.25f);
            }
            gx = Mathf.Clamp(gx, -8, 8); gz = Mathf.Clamp(gz, -8, GameData.GridMaxZ - 1);   // the grid runs to GridMaxZ since 3.5.0
            Vector3 c = new Vector3(30f + gx * 60f, 0.25f, 30f + gz * 60f);
            int side = rng.Next(4);
            if (side == 0) return new Vector3(c.x - 21f, 0.25f, c.z + (float)rng.NextDouble() * 30f - 15f);
            if (side == 1) return new Vector3(c.x + 21f, 0.25f, c.z + (float)rng.NextDouble() * 30f - 15f);
            if (side == 2) return new Vector3(c.x + (float)rng.NextDouble() * 30f - 15f, 0.25f, c.z - 21f);
            return new Vector3(c.x + (float)rng.NextDouble() * 30f - 15f, 0.25f, c.z + 21f);
        }

        /// <summary>A pavement point somewhere in a ring (minR..maxR) around a position, anywhere on the street grid.</summary>
        public Vector3 StreetPointAround(Vector3 center, float minR, float maxR, System.Random r)
        {
            if (UsingNew && NorthRoads.Count > 0 && InNorth(center))
            {
                // 4.15: the pavement of the nearest curved street to a random point of the ring
                for (int i = 0; i < 10; i++)
                {
                    float a = (float)r.NextDouble() * Mathf.PI * 2f, d = minR + (float)r.NextDouble() * (maxR - minR);
                    Vector3 q = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    int road, idx; Vector3 pt, t;
                    if (!NearestRoadPoint(q, out road, out idx, out pt, out t)) break;
                    Vector3 s = Pedestrian.NorthSidewalkPoint(road, idx, r.Next(2) == 0 ? 1f : -1f, 0.25f);
                    float sd = Vector2.Distance(new Vector2(s.x, s.z), new Vector2(center.x, center.z));
                    if (sd >= minR && sd <= maxR) return s;
                }
            }
            for (int i = 0; i < 14; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float d = minR + (float)r.NextDouble() * (maxR - minR);
                Vector3 q = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (q.x < -470f || q.x > 530f || q.z < -470f || q.z > GameData.CityMaxZ - 10f) continue;   // off the street grid
                Vector3 sp = StreetPointNear(q);
                float dist = Vector3.Distance(sp, center);
                if (dist >= minR * 0.8f && dist <= maxR * 1.15f) return sp;
            }
            return StreetPointNear(center);
        }
        public ShopInstance NearestShop(Vector3 pos, float maxDistance)
        {
            ShopInstance best = null;
            float bestD = maxDistance;
            for (int i = 0; i < Shops.Count; i++)
            {
                float d = Vector3.Distance(pos, Shops[i].entrance);
                if (d < bestD) { bestD = d; best = Shops[i]; }
            }
            return best;
        }

        public ShopInstance ShopOfKind(ShopKind kind)
        {
            for (int i = 0; i < Shops.Count; i++) if (Shops[i].kind == kind && Shops[i].landmark) return Shops[i];
            for (int i = 0; i < Shops.Count; i++) if (Shops[i].kind == kind) return Shops[i];
            return null;
        }

        void Update()
        {
            if (MinimapCamera != null && GameManager.I != null && GameManager.I.Player != null)
            {
                Vector3 p = MapBlips.MapPos(GameManager.I.Player.transform.position, true);   // inside a building: show its street
                if (SmartBoard.On) { if (MinimapCamera.enabled = Time.frameCount % 6 == 0) MinimapCamera.cullingMask = ~((1 << SmallPropLayer) | (1 << InteriorLayer) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); else return; }   // the second drawing of the city, five times less often
                float yaw = HudUI.MiniYaw;
                Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * HudUI.MiniAhead;
                MinimapCamera.transform.position = new Vector3(p.x + ahead.x, 180f, p.z + ahead.z);
                MinimapCamera.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            }
        }

        static long BlockKey(int x, int z)
        {
            return ((long)x << 32) ^ (uint)z;
        }
    }
}
