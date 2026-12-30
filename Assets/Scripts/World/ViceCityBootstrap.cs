using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Runtime entry point. Builds the whole game (camera, audio, systems, UI, city)
    /// from an empty scene so a plain build of SampleScene works out of the box.
    /// </summary>
    public class ViceCityBootstrap : MonoBehaviour
    {
        public static ViceCityBootstrap I;

        [Header("Intro video (StreamingAssets/Videos)")]
        public bool PlayIntroVideo = true;
        public string IntroVideoFile = "1.mp4";        // plays once when the game opens
        public string LoadingVideoFile = "2.mp4";      // plays behind the loading screen

        public GameManager Game;
        public UIManager UI;
        public CityGenerator City;
        public NpcManager Npcs;
        public AnimalManager Animals;
        public HomeManager Home;
        public TrafficSystem Traffic;
        public MissionSystem Missions;
        public EconomySystem Economy;
        public CareerSystem Careers;
        public PostFXController PostFX;
        public CutsceneDirector Cine;
        public AirSupport Air;
        public CollectibleSystem Collectibles;
        public StreetRaceSystem Races;
        public CityEvents Events;
        public PhotoMode Photos;
        public Camera Cam;
        public MenuBackdrop Backdrop;

        private bool starting;
        private bool ready;
        private bool worldBuilt;

        // QA flags: -vcAutoStart, -vcShot=<png>, -vcShotDelay=<seconds>, -vcQuit
        private static bool HasFlag(string flag)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == flag) return true;
            return false;
        }

        System.Collections.IEnumerator QaFlatCamWait(string a)
        {
            while (HomeManager.I == null) yield return null;
            HomeManager.I.StartCoroutine(HomeManager.I.QaFlatCam(a));
        }

        private static string Arg(string key)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith(key + "=")) return args[i].Substring(key.Length + 1);
            }
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (I != null) return;
            if (Object.FindAnyObjectByType<ViceCityBootstrap>() != null) return;
            GameObject host = new GameObject("[ViceCity]");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<ViceCityBootstrap>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;

            Application.targetFrameRate = GInput.Light ? 30 : 120;
            Application.runInBackground = !Application.isMobilePlatform;   // a phone in the background is silent and stands still
            // cars and pedestrians never collide physically; Vehicle.CheckRunOver resolves hits
            Physics.IgnoreLayerCollision(Pedestrian.PedestrianLayer, Pedestrian.VehicleLayer, true);
            GameSettings.Apply();

            SetupCamera();
            SetupSystems();
            ApplyMobileProfile(); SmartBoard.Begin(gameObject); PhoneGuard.Begin(gameObject); ProblemReport.Begin();
            SetupUI();

            Debug.Log("[Bootstrap] Los Angeles çekirdeği hazır.");
        }

        void Start()
        {
            StartCoroutine(BootRoutine());
        }

        /// <summary>QA helper: waits in real time and un-pauses the game when the unattended test window injects a fake Escape.</summary>
        IEnumerator WaitRunning(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                if (Game != null && Game.Phase == GamePhase.Paused) Game.ResumeGame();
                yield return null;
                t += Time.unscaledDeltaTime;
            }
        }

        /// <summary>Phones get a lighter world: fewer pedestrians and cars, landscape lock, screen kept on.</summary>
        void ApplyMobileProfile()
        {
            if (!GInput.Light) return;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            DeviceProfile.ApplyDensity();   // pedestrians / traffic follow the device's quality tier
            Debug.Log("[Mobile] cihaz: " + DeviceProfile.Reason + " → otomatik kalite " + DeviceProfile.Names[DeviceProfile.Detected]
                      + ", seçili " + GameSettings.QualityLabel);
        }

        void SetupCamera()
        {
            Cam = Camera.main;
            if (Cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                camGo.transform.SetParent(transform, false);
                Cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Cam.clearFlags = CameraClearFlags.Skybox;
            Cam.backgroundColor = new Color(0.08f, 0.12f, 0.22f);
            Cam.nearClipPlane = 0.12f;
            Cam.farClipPlane = 3200f;
            Cam.fieldOfView = 62f;
            Cam.allowHDR = true;
            // SMAA is enabled in PostFXController; stacking 4x MSAA on top of it only costs GPU time.
            Cam.allowMSAA = false;
            DeviceProfile.ApplyCamera(Cam);   // draw distance / HDR / AA of the chosen quality tier

            // One AudioListener only, otherwise Unity warns and audio breaks.
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>();
            for (int i = 1; i < listeners.Length; i++) Destroy(listeners[i]);

            if (Cam.GetComponent<CameraRig>() == null) Cam.gameObject.AddComponent<CameraRig>();
        }

        void SetupSystems()
        {
            GameObject audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(transform, false);
            audioGo.AddComponent<AudioManager>();

            PostFX = Cam.gameObject.AddComponent<PostFXController>();

            GameObject cityGo = new GameObject("City");
            cityGo.transform.SetParent(transform, false);
            City = cityGo.AddComponent<CityGenerator>();

            GameObject npcGo = new GameObject("NPCs");
            npcGo.transform.SetParent(transform, false);
            Npcs = npcGo.AddComponent<NpcManager>();

            GameObject animalGo = new GameObject("Animals");
            animalGo.transform.SetParent(transform, false);
            Animals = animalGo.AddComponent<AnimalManager>();
            GameObject interiorGo = new GameObject("Interiors");
            interiorGo.transform.SetParent(transform, false);
            interiorGo.AddComponent<InteriorManager>();
            interiorGo.AddComponent<NightLights>();
            Home = interiorGo.AddComponent<HomeManager>();
            interiorGo.AddComponent<ServiceShops>();
            interiorGo.AddComponent<VenueShops>();
            interiorGo.AddComponent<Esnaf>();
            interiorGo.AddComponent<Neighbours>();
            interiorGo.AddComponent<StreetFootball>();
            interiorGo.AddComponent<WalkIns>();

            GameObject trafficGo = new GameObject("Traffic");
            trafficGo.transform.SetParent(transform, false);
            Traffic = trafficGo.AddComponent<TrafficSystem>();

            GameObject economyGo = new GameObject("Economy");
            economyGo.transform.SetParent(transform, false);
            Economy = economyGo.AddComponent<EconomySystem>();
            Careers = economyGo.AddComponent<CareerSystem>();

            GameObject missionGo = new GameObject("Missions");
            missionGo.transform.SetParent(transform, false);
            Missions = missionGo.AddComponent<MissionSystem>();

            GameObject airGo = new GameObject("AirSupport");
            airGo.transform.SetParent(transform, false);
            Air = airGo.AddComponent<AirSupport>();

            GameObject gangGo = new GameObject("GangBase");
            gangGo.transform.SetParent(transform, false);
            gangGo.AddComponent<GangBase>();

            GameObject streetGo = new GameObject("StreetActivities");
            streetGo.transform.SetParent(transform, false);
            Collectibles = streetGo.AddComponent<CollectibleSystem>();

            GameObject raceGo = new GameObject("StreetRaces");
            raceGo.transform.SetParent(transform, false);
            Races = raceGo.AddComponent<StreetRaceSystem>();

            GameObject eventGo = new GameObject("CityEvents");
            eventGo.transform.SetParent(transform, false);
            Events = eventGo.AddComponent<CityEvents>();
            eventGo.AddComponent<CityLife>(); eventGo.AddComponent<WinterFun>(); eventGo.AddComponent<CityPlus>(); eventGo.AddComponent<ContainerGarage>(); eventGo.AddComponent<Companions>(); eventGo.AddComponent<LaLook>(); FunModes.Attach(eventGo);   // 2.2 city life pack

            Photos = Cam.gameObject.AddComponent<PhotoMode>();

            GameObject gameGo = new GameObject("Game");
            gameGo.transform.SetParent(transform, false);
            Game = gameGo.AddComponent<GameManager>();
            Waypoint.Ensure();
            TrailerRecorder.TryStart(); FilmSet.TryStart();
            CompassBar.Ensure();

            GameObject cineGo = new GameObject("CutsceneDirector");
            cineGo.transform.SetParent(transform, false);
            Cine = cineGo.AddComponent<CutsceneDirector>();

            Game.City = City;
            Game.Npcs = Npcs;
            Game.Traffic = Traffic;
            Game.Missions = Missions;
            Game.Economy = Economy;
            Game.Careers = Careers;
            Game.PostFX = PostFX;
            Game.Cine = Cine;
            Game.Races = Races;
            Game.Events = Events;
            Game.Photos = Photos;
        }

        void SetupUI()
        {
            GameObject uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform, false);
            UI = uiGo.AddComponent<UIManager>();
            UI.Build();

            Game.UI = UI;
            if (Cine != null) Cine.Init(UI.Cine, Cam);
            if (UI.Menu != null) UI.Menu.OnStart = OnMenuStart;
            NetSession.Ensure().OnGameStart += OnOnlineStart;
            if (Photos != null) Photos.Init(Cam, PostFX, UI.Hud.transform, UI.WorldCanvas.transform);
        }

        bool SkipVideos { get { return !PlayIntroVideo || UI == null || UI.Video == null || HasFlag("-vcNoIntro"); } }

        /// <summary>Plays one clip to the end. A missing or undecodable clip is skipped silently.</summary>
        IEnumerator PlayClip(string file)
        {
            if (SkipVideos) yield break;
            yield return StartCoroutine(UI.Video.Play(file, true));
        }

        IEnumerator BootRoutine()
        {
            Game.SetPhase(GamePhase.Loading);
            UI.Loading.Show("WeeK VII", "Los Angeles uyanıyor...", false);
            UI.Loading.SetProgress(0.5f, "Motor ısınıyor");
            yield return new WaitForSecondsRealtime(0.2f);
            UI.Loading.HideImmediate();

            // 1) the game opens with 1.mp4, played in full
            if (!Comfort.QuickStart) yield return StartCoroutine(PlayClip(IntroVideoFile));

            // The world itself is built later, behind the 3.mp4 loading video (see StartGameRoutine).
            ready = true;
            ShowMenu();
            Debug.Log("[Bootstrap] Menü açıldı.");

            if (HasFlag("-vcAutoStart")) OnMenuStart(false);
            if (!string.IsNullOrEmpty(Arg("-vcFlatCam"))) StartCoroutine(QaFlatCamWait(Arg("-vcFlatCam")));
            else if (HasFlag("-vcLobby") && UI.Menu != null && UI.Menu.Lobby != null) UI.Menu.Lobby.Open();   // QA: online lobby

            if (!string.IsNullOrEmpty(Arg("-vcMenuShot"))) StartCoroutine(MenuShot(Arg("-vcMenuShot")));   // QA: picture of the main menu
            string senArg = Arg("-vcSenaryo"); if (!string.IsNullOrEmpty(senArg)) { Senaryo sn = new GameObject("Senaryo").AddComponent<Senaryo>(); sn.file = senArg; sn.dir = Arg("-vcSenaryoOut") ?? "."; }
            if (!string.IsNullOrEmpty(Arg("-vcMenuTur"))) StartCoroutine(MenuTour(Arg("-vcMenuTur"), Arg("-vcSenaryoOut") ?? "."));
            string shot = Arg("-vcShot");
            if (!string.IsNullOrEmpty(shot)) StartCoroutine(CaptureRoutine(shot));
            if (HasFlag("-vcPosLog")) StartCoroutine(PosLogRoutine());
            if (!string.IsNullOrEmpty(Arg("-vcTrafficAudit"))) StartCoroutine(TrafficAuditRoutine());
        }

        /// <summary>
        /// QA: -vcTrafficAudit=seconds. Every 5 s: how many AI cars are off the road / off their lane, overlapping
        /// pairs (crashes), speeds, queued cars, pedestrian deaths and street crossings.
        /// </summary>
        IEnumerator TrafficAuditRoutine()
        {
            float total = 120f;
            float.TryParse(Arg("-vcTrafficAudit"), out total);
            while (Game == null || Game.Phase != GamePhase.Playing || Game.Player == null) yield return null;
            int deaths0 = Pedestrian.DeathCount;
            int worstOff = 0, worstOverlap = 0;
            for (float t = 0f; t < total; t += 5f)
            {
                yield return StartCoroutine(WaitRunning(5f));
                int rail = 0, released = 0, moving = 0, stopped = 0, offRoad = 0, offLane = 0, overlap = 0;
                int[] why = new int[5];
                float speedSum = 0f;
                List<Vehicle> all = Vehicle.All;
                for (int i = 0; i < all.Count; i++)
                {
                    Vehicle v = all[i];
                    if (v == null || !v.IsAlive || v.def == null || v.def.boat || v.driver != null || v.parked) continue;
                    if (Traffic == null || !Traffic.traffic.Contains(v)) continue;
                    Vector3 p = v.transform.position;
                    if (v.OnRail) rail++; else released++;
                    speedSum += v.SpeedKmh;
                    if (v.SpeedKmh > 5f) moving++; else { stopped++; if (v.OnRail) why[Mathf.Clamp(v.Rail.Limiter, 0, 4)]++; }
                    float rx = Mathf.Abs(p.x - Mathf.Round(p.x / 60f) * 60f), rz = Mathf.Abs(p.z - Mathf.Round(p.z / 60f) * 60f);
                    bool onRoad = rx < 6.2f || rz < 6.2f;
                    if (CityGenerator.UsingNew || CityGenerator.InNorth(p)) { int qr, qi; Vector3 qp, qt; CityGenerator.NearestRoadPoint(p, out qr, out qi, out qp, out qt); float dd = new Vector2(qp.x - p.x, qp.z - p.z).magnitude; onRoad = dd < 9f; rx = rz = dd < 9f ? 0f : 99f; }
                    if (!onRoad) offRoad++;
                    if (v.OnRail && rx > 9f && rz > 9f) offLane++;
                    for (int j = i + 1; j < all.Count; j++)
                    {
                        Vehicle o = all[j];
                        if (o == null || !o.IsAlive || o.def == null || o.def.boat) continue;
                        if ((o.transform.position - p).sqrMagnitude < 2.2f * 2.2f) overlap++;
                    }
                }
                int crossing = 0, peds = 0;
                Pedestrian[] ps = Object.FindObjectsByType<Pedestrian>();
                for (int i = 0; i < ps.Length; i++) { if (ps[i].IsDead) continue; peds++; if (ps[i].CrossingStreet) crossing++; }
                worstOff = Mathf.Max(worstOff, offRoad); worstOverlap = Mathf.Max(worstOverlap, overlap);
                int n = rail + released;
                Debug.Log(string.Format("[Traffic] t={0:0} cars={1} rail={2} released={3} moving={4} stopped={5} avg={6:0}km/h offRoad={7} offLane={8} overlaps={9} | peds={10} crossing={11} pedDeaths={12}",
                    t + 5f, n, rail, released, moving, stopped, n > 0 ? speedSum / n : 0f, offRoad, offLane, overlap, peds, crossing, Pedestrian.DeathCount - deaths0)
                    + " | stoppedBy free/light/car/person/hold=" + why[0] + "/" + why[1] + "/" + why[2] + "/" + why[3] + "/" + why[4]);
            }
            Debug.Log(NorthNet.Dump());
            Debug.Log("[Traffic] SUMMARY worstOffRoad=" + worstOff + " worstOverlaps=" + worstOverlap + " pedDeaths=" + (Pedestrian.DeathCount - deaths0));
        }

        /// <summary>QA: logs the player position and the touch stick once a second (touch-control checks).</summary>
        IEnumerator PosLogRoutine()
        {
            bool sim = HasFlag("-vcStickSim");
            int ready = 0;
            for (int i = 0; i < 120; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (Game != null && Game.Phase == GamePhase.Paused) Game.ResumeGame();
                if (Game == null || Game.Player == null || Game.Phase != GamePhase.Playing) continue;
                ready++;
                if (sim && ready == 6)
                {
                    // thumb on the old minimap corner, then push up: the player must walk forward for ~5 s
                    Vector2 a = new Vector2(Screen.width * 0.12f, Screen.height * 0.22f);
                    TouchControls.SimTouch(true, a);
                    for (int k = 1; k <= 20; k++) { yield return null; TouchControls.SimTouch(true, a + new Vector2(0, Screen.height * 0.012f * k)); }
                    Debug.Log("[PosLog] sim finger down at " + a + " stick=" + GInput.Stick.ToString("0.00"));
                }
                if (sim && ready == 11) { TouchControls.SimTouch(false, Vector2.zero); Debug.Log("[PosLog] sim finger up"); }
                Vector3 p = Game.Player.transform.position;
                Debug.Log("[PosLog] t=" + i + " pos=" + p.x.ToString("0.0") + "," + p.z.ToString("0.0") + " stick=" + GInput.Stick.ToString("0.00"));
            }
        }

        /// <summary>Builds the city and everything that depends on it. Safe to call again: only the dynamic parts are re-created.</summary>
        IEnumerator BuildWorldRoutine(System.Action<float, string> progress, bool la = true)
        {
            if (!la)
            {
                // NOMI City and Ortaköy: Los Angeles is not loaded at all (or switched off when it was already built)
                City.BuildBase(); Game.City = City; City.ShowCity(false);
                progress(0.9f, "Gökyüzü ve hava hazırlanıyor"); yield return null; yield break;
            }
            if (worldBuilt) City.ShowCity(true);
            if (!worldBuilt)
            {
                yield return StartCoroutine(City.Build((p, label) => progress(Mathf.Clamp01(p) * 0.85f, label)));
                Game.City = City;
                progress(0.88f, "Gizli paketler");
                yield return null;
                Collectibles.SpawnAll(City, 40);
                Collectibles.gameObject.AddComponent<StuntJumps>().Build();
                extras.Clear(); extras.Add(Collectibles.gameObject);
                GameObject fz = new GameObject("FunZone"); fz.AddComponent<FunZone>().Build(); extras.Add(fz);
                GameObject sw = new GameObject("Swimmers"); sw.AddComponent<Swimmers>().Build(14); extras.Add(sw);
                Races.Init(UI.WorldCanvas.transform);
                Events.Init();
                if (Home != null) Home.BuildExterior();
                worldBuilt = true;
            }
            progress(0.94f, "Trafik, vatandaşlar ve hayvanlar");
            yield return null;
            Traffic.Initialize();
            progress(1f, "Los Angeles hazır");
        }
        readonly List<GameObject> extras = new List<GameObject>();
        public void ShowExtras(bool on) { foreach (GameObject g in extras) if (g != null) g.SetActive(on); }

        /// <summary>From Ortaköy to Los Angeles for the first time: the city is built behind the loading screen, then `then` moves the player.</summary>
        public void BringLosAngeles(System.Action then) { if (!bringing) StartCoroutine(BringRoutine(then)); }
        bool bringing;
        IEnumerator BringRoutine(System.Action then)
        {
            bringing = true; bool was = Game.InCutscene; Game.InCutscene = true;
            UI.Loading.Show("WeeK VII", "Los Angeles'a gidiliyor...", true); float hour = Game.DayNight != null ? Game.DayNight.TimeOfDay : 12f;
            yield return StartCoroutine(BuildWorldRoutine((p, label) => UI.Loading.SetProgress(p, label)));
            if (Game.DayNight != null) Game.DayNight.SetTime(hour);
            Game.InCutscene = was; bringing = false; then(); yield return null; PopulateCity(); yield return new WaitForSecondsRealtime(0.3f); UI.Loading.Hide();
        }

        static Vector3 ParseVec(string raw, Vector3 fallback)
        {
            string[] parts = raw.Split(',');
            if (parts.Length < 3) return fallback;
            float x, y, z;
            if (!float.TryParse(parts[0], out x)) return fallback;
            if (!float.TryParse(parts[1], out y)) return fallback;
            if (!float.TryParse(parts[2], out z)) return fallback;
            return new Vector3(x, y, z);
        }

        IEnumerator QaSideCam(float deg)
        {
            yield return null;
            CameraRig r = CameraRig.Instance;
            if (r == null) yield break;
            while (true)
            {
                yield return new WaitForEndOfFrame();
                r.enabled = false;
                if (HasFlag("-vcAimOnFoot") || !string.IsNullOrEmpty(Arg("-vcAim"))) GInput.SetAim(true);
                if (Time.frameCount % 120 == 0) Debug.Log("[QA] axes aim can=" + Game.CanControl + " veh=" + Game.Player.VehicleAim + " foot=" + Game.Player.IsAiming + " gun=" + (Game.Player.Combat != null && Game.Player.Combat.HasGunInHand) + " cine=" + Game.InCutscene + " handR=" + (Game.Player.Avatar.handR != null ? Game.Player.Avatar.handR.childCount : -1));
                Transform pt = Game.Player.Avatar.transform;
                Vector3 look = pt.position + Vector3.up * 1.25f;
                r.Cam.transform.position = look + Quaternion.Euler(0f, pt.eulerAngles.y + deg, 0f) * Vector3.forward * 2.6f + Vector3.up * 0.25f;
                r.Cam.transform.LookAt(look);
            }
        }

        IEnumerator MenuShot(string path)
        {
            yield return new WaitForSecondsRealtime(6f); ScreenCapture.CaptureScreenshot(path); yield return new WaitForSecondsRealtime(1.5f);
            MainMenuUI menu = HasFlag("-vcOsk") ? FindAnyObjectByType<MainMenuUI>() : null;
            if (menu != null)
            {
                menu.QaKeyboard(); yield return new WaitForSecondsRealtime(1f);
                Debug.Log("[QA] keyboard open=" + TouchKeyboard.IsOpen + " screen=" + Screen.width + "x" + Screen.height);
                float wait = 4f; float.TryParse(Arg("-vcOskWait") ?? "", out wait); yield return new WaitForSecondsRealtime(Mathf.Max(1f, wait));
                ScreenCapture.CaptureScreenshot(path + ".klavye.png"); yield return new WaitForSecondsRealtime(1.5f);
                Debug.Log("[QA] typed=[" + menu.QaName + "] os fonts=" + Font.GetOSInstalledFontNames().Length);
                menu.QaControls(); yield return new WaitForSecondsRealtime(1f); ScreenCapture.CaptureScreenshot(path + ".kontrol.png"); yield return new WaitForSecondsRealtime(1.5f);
            }
            Application.Quit();
        }

                IEnumerator CaptureRoutine(string path)
        {
            float delay = 8f;
            string d = Arg("-vcShotDelay");
            if (!string.IsNullOrEmpty(d)) float.TryParse(d, out delay);
            while (Game == null || Game.Player == null || Game.Phase != GamePhase.Playing) yield return null;   // a slow load must not be photographed
            yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, delay));

            string raceArg = Arg("-vcRace");
            if (!string.IsNullOrEmpty(raceArg) && Races != null && Game.Player != null)
            {
                Races.QaStart(raceArg, Game.Player);
                float extraWait = 0f;
                string waitArg = Arg("-vcRaceWait");
                if (!string.IsNullOrEmpty(waitArg)) float.TryParse(waitArg, out extraWait);
                yield return new WaitForSecondsRealtime(1.2f + Mathf.Max(0f, extraWait));
            }

            // -vcFireShow: two parked cars in front of the camera, one smoking (25 %) and one on fire, for a screenshot
            if (HasFlag("-vcFireShow") && Game.Player != null && Cam != null)
            {
                Vector3 f = Cam.transform.forward; f.y = 0f; f.Normalize();
                Vector3 r = Vector3.Cross(Vector3.up, f);
                Vector3 basePos = Game.Player.transform.position + f * 9f;
                Vehicle smoky = VehicleFactory.Spawn("sedan", basePos - r * 2.6f + Vector3.up * 0.3f, Quaternion.LookRotation(r).eulerAngles.y, true, false);
                Vehicle fiery = VehicleFactory.Spawn("taxi", basePos + r * 2.6f + Vector3.up * 0.3f, Quaternion.LookRotation(-r).eulerAngles.y, true, false);
                if (smoky != null) smoky.TakeDamage(smoky.maxHealth * 0.75f);
                if (fiery != null) { int g2 = 0; while (!fiery.Burning && fiery.IsAlive && g2++ < 30) fiery.TakeDamage(15f); }
                yield return new WaitForSecondsRealtime(2.2f);
            }

            if (HasFlag("-vcDirectorUI")) { Director.Unlocked = true; DirectorPanel.Ensure().Open(); }
            string fpArg = Arg("-vcFpTest"); if (!string.IsNullOrEmpty(fpArg) && Game.Player != null) { FpTest ft = new GameObject("FpTest").AddComponent<FpTest>(); ft.shots = fpArg; ft.onlyList = Arg("-vcFpOnly") ?? ""; }
            string crewArg = Arg("-vcCrewTest"); if (!string.IsNullOrEmpty(crewArg) && Game.Player != null) { new GameObject("CrewTest").AddComponent<CrewTest>().shots = crewArg; }
            // -vcCrashTest=<vehicleId> : drives it into a wall again and again (glass, being thrown out, getting up)
            string crashArg = Arg("-vcCrashTest");
            if (!string.IsNullOrEmpty(crashArg) && Game.Player != null)
            {
                Vector3 o = Game.Player.transform.position + new Vector3(0f, 60f, 0f);
                GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "QaSlab"; slab.transform.position = o + new Vector3(0f, -0.5f, 40f); slab.transform.localScale = new Vector3(60f, 1f, 160f); slab.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Concrete;
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "QaWall"; float wh = HasFlag("-vcLowWall") ? 0.9f : 5f; wall.transform.position = o + new Vector3(0f, wh * 0.5f, 40f); wall.transform.localScale = new Vector3(20f, wh, 1f); wall.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.PaintWhite;
                Vehicle cv = VehicleFactory.Spawn(crashArg, o + Vector3.up * 0.3f, 0f, false, false);
                yield return new WaitForSeconds(0.3f);
                Game.Player.EnterVehicle(cv);
                float[] speeds = { 12.5f, 13f, 21f, 21f, 21f, 21f };
                foreach (float sp in speeds)
                {
                    if (Game.Player.CurrentVehicle != cv) break;
                    cv.rb.position = o + new Vector3(0f, 0.3f, 34f); cv.rb.rotation = Quaternion.identity; cv.rb.linearVelocity = Vector3.forward * sp; cv.rb.angularVelocity = Vector3.zero;
                    float ct = 0f; int shot = 0; string shots = Arg("-vcCrashShots"); float[] at = { 0.3f, 0.6f, 1.0f, 2.1f };
                    while (ct < 2.2f) { ct += Time.deltaTime; if (!string.IsNullOrEmpty(shots) && shot < 4 && ct > at[shot]) { ScreenCapture.CaptureScreenshot(shots + "_" + System.Array.IndexOf(speeds, sp) + "_" + (int)Time.time + "_" + shot + ".png"); shot++; } yield return null; }
                    Debug.Log("[QA crash] run " + sp + " inCar=" + (Game.Player.CurrentVehicle == cv) + " flying=" + Game.Player.Flying + " hp=" + Game.Health + " car=" + cv.health.ToString("0"));
                }
                for (int ci = 0; ci < 12; ci++) { yield return new WaitForSeconds(0.5f); Debug.Log("[QA crash] after flying=" + Game.Player.Flying + " pos=" + (Game.Player.transform.position - o) + " hp=" + Game.Health + " phase=" + Game.Phase + " scale=" + Game.Player.Avatar.transform.localScale.x); }
            }

            // -vcRide=<vehicleId> [-vcAim=gun|fist] [-vcStation=n] [-vcWheel] : sit in a parked vehicle (rider / window-aim / radio checks)
            string rideArg = Arg("-vcRide");
            if (!string.IsNullOrEmpty(rideArg) && Game.Player != null)
            {
                Vector3 rp = Game.Player.transform.position;
                Vehicle rv = VehicleFactory.Spawn(rideArg, new Vector3(rp.x - 6f, 0.3f, -3f), 90f, false, false);
                if (rv != null)
                {
                    Game.Player.EnterVehicle(rv);
                    string aimArg = Arg("-vcAim");
                    if (aimArg == "gun" && Game.Player.Combat != null) Game.Player.Combat.Equip("pistol");
                    if (!string.IsNullOrEmpty(aimArg)) GInput.SetAim(true);
                    string st = Arg("-vcStation");
                    int stn;
                    if (!string.IsNullOrEmpty(st) && int.TryParse(st, out stn) && AudioManager.I != null) AudioManager.I.ChooseStation(stn);
                    if (HasFlag("-vcWheel") && UI.Radio != null) UI.Radio.QaOpen();
                    yield return new WaitForSecondsRealtime(1.5f);
                    if (HasFlag("-vcFire") && Game.Player.Combat != null)
                    {
                        for (int fi = 0; fi < 6; fi++) { Game.Player.Combat.TryFire(true); yield return new WaitForSecondsRealtime(0.25f); }
                    }
                    Debug.Log("[QA] ride inVehicle=" + Game.InVehicle + " aim=" + Game.Player.VehicleAim + " station=" + (AudioManager.I != null ? AudioManager.I.CurrentStation : -9)
                              + " avatarActive=" + (Game.Player.Avatar != null && Game.Player.Avatar.gameObject.activeSelf));
                }
            }

            // -vcCheat=<text>[|<text>...] : runs the first cheat whose name contains each text (QA), then logs the cheat count
            string cheatArg = Arg("-vcCheat");
            if (!string.IsNullOrEmpty(cheatArg))
            {
                Debug.Log("[QA] cheats total=" + Cheats.All.Count);
                foreach (string part in cheatArg.Split('|'))
                {
                    Cheats.Cheat found = Cheats.All.Find(c2 => c2.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0);
                    Debug.Log("[QA] cheat '" + part + "' -> " + (found != null ? found.cat + " / " + found.name : "NOT FOUND"));
                    if (found != null) { Cheats.Run(found); yield return WaitRunning(1.2f); }
                }
            }

            // -vcAudit=<sec> : after <sec> seconds, logs pedestrian / traffic statistics (distribution, wall overlaps, speeds, lane use)
            string auditArg = Arg("-vcAudit");
            if (!string.IsNullOrEmpty(auditArg) && Game.Player != null && Npcs != null)
            {
                float asec = 8f; float.TryParse(auditArg, out asec);
                yield return WaitRunning(Mathf.Max(1f, asec));
                for (int pass = 0; pass < 2; pass++)
                {
                    Vector3 pa = Game.Player.transform.position;
                    int[] ring = new int[4]; int embedded = 0, offWalk = 0, total = 0, moving = 0;
                    var snap = new Dictionary<Pedestrian, Vector3>();
                    for (int i = 0; i < Npcs.pedestrians.Count; i++)
                    {
                        Pedestrian p = Npcs.pedestrians[i];
                        if (p == null || p.IsDead || p.hostile || p.isPolice) continue;
                        total++;
                        Vector3 pp2 = p.transform.position;
                        float pdist = Vector3.Distance(pp2, pa);
                        ring[pdist < 40f ? 0 : pdist < 80f ? 1 : pdist < 120f ? 2 : 3]++;
                        if (Physics.CheckCapsule(pp2 + Vector3.up * 0.5f, pp2 + Vector3.up * 1.5f, 0.25f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) embedded++;
                        if (pp2.x > -480f && pp2.x < 540f && pp2.z > -480f && pp2.z < 540f)
                        {
                            float cx = 30f + Mathf.Round((pp2.x - 30f) / 60f) * 60f, cz = 30f + Mathf.Round((pp2.z - 30f) / 60f) * 60f;
                            float edge = Mathf.Max(Mathf.Abs(pp2.x - cx), Mathf.Abs(pp2.z - cz));
                            if (edge < 16f || edge > 24f) offWalk++;
                        }
                        snap[p] = pp2;
                    }
                    yield return WaitRunning(3f);
                    float dist = 0f; int n2 = 0;
                    foreach (var kv in snap) { if (kv.Key == null) continue; dist += Vector3.Distance(kv.Key.transform.position, kv.Value); n2++; if (Vector3.Distance(kv.Key.transform.position, kv.Value) > 1.5f) moving++; }
                    int cars = 0, carMoving = 0, offLane = 0; float spd = 0f; int[] cring = new int[4];
                    if (Traffic != null)
                    {
                        for (int i = 0; i < Traffic.traffic.Count; i++)
                        {
                            Vehicle v = Traffic.traffic[i];
                            if (v == null || !v.IsAlive || v.def.boat) continue;
                            cars++;
                            Vector3 vp = v.transform.position;
                            float vd = Vector3.Distance(vp, pa);
                            cring[vd < 60f ? 0 : vd < 120f ? 1 : vd < 180f ? 2 : 3]++;
                            if (v.SpeedKmh > 6f) { carMoving++; spd += v.SpeedKmh; }
                            float ox = Mathf.Abs(vp.x - Mathf.Round(vp.x / 60f) * 60f), oz = Mathf.Abs(vp.z - Mathf.Round(vp.z / 60f) * 60f);
                            if (Mathf.Min(ox, oz) > 6.5f) offLane++;
                        }
                    }
                    Debug.Log("[QA] audit pass" + pass + " peds=" + total + " rings(<40,<80,<120,rest)=" + ring[0] + "/" + ring[1] + "/" + ring[2] + "/" + ring[3] + " embedded=" + embedded + " offSidewalk=" + offWalk
                              + " avgWalk=" + (n2 > 0 ? (dist / n2 / 3f).ToString("0.00") : "-") + "m/s moving=" + moving + "/" + n2
                              + " | traffic=" + cars + " rings=" + cring[0] + "/" + cring[1] + "/" + cring[2] + "/" + cring[3] + " moving=" + carMoving + " avgKmh=" + (carMoving > 0 ? (spd / carMoving).ToString("0") : "-") + " offLane=" + offLane);
                    if (pass == 0)
                    {
                        // a second sample far from the start: the crowd must be as dense there as at the spawn
                        Game.Player.Teleport(new Vector3(-300f, 0.5f, 300f), 0f);
                        yield return WaitRunning(Mathf.Max(6f, asec));
                    }
                }
            }

            // -vcMission=<index>[:<objective>] [-vcMissionEnter] [-vcMissionWatch=sec] : jump into a mission objective and log what happens
            string misArg = Arg("-vcMission");
            if (!string.IsNullOrEmpty(misArg) && Missions != null && Game.Player != null)
            {
                string[] mp = misArg.Split(':');
                int mi = 0, mo = 0;
                int.TryParse(mp[0], out mi);
                if (mp.Length > 1) int.TryParse(mp[1], out mo);
                for (int q = 0; q < GameData.Missions.Count; q++) Debug.Log("[QA] mission " + q + " = " + GameData.Missions[q].id + " (" + GameData.Missions[q].objectives.Count + " objectives)");
                Missions.Restore(mi, mo, true);
                yield return new WaitForSecondsRealtime(1.5f);
                Debug.Log("[QA] mission " + mi + " obj " + Missions.CurrentObjectiveIndex + " type=" + (Missions.CurrentObjective != null ? Missions.CurrentObjective.type.ToString() : "-") + " text=" + (Missions.CurrentObjective != null ? Missions.CurrentObjective.text : "-") + " marker=" + Missions.HasObjectiveMarker);
                if (HasFlag("-vcMissionEnter"))
                {
                    Vehicle mv = null;
                    for (int k = 0; k < Vehicle.All.Count; k++) if (Vehicle.All[k] != null && Vehicle.All[k].missionTarget) { mv = Vehicle.All[k]; break; }
                    Debug.Log("[QA] mission vehicle: " + (mv != null ? mv.def.id + " dist=" + Vector3.Distance(mv.transform.position, Game.Player.transform.position).ToString("0.0") : "none"));
                    if (mv != null) { Game.Player.BeginEnterVehicle(mv); yield return new WaitForSecondsRealtime(2.5f); }
                }
                float mw = 0f; float.TryParse(Arg("-vcMissionWatch"), out mw);
                for (float mt = 0f; mt < mw; mt += 2f)
                {
                    yield return WaitRunning(2f);
                    Debug.Log("[QA] mission watch obj=" + Missions.CurrentObjectiveIndex + " active=" + Missions.Active + " wanted=" + Game.Wanted + " inCar=" + Game.InVehicle);
                }
            }

            // driving self test: -vcDrive=<vehicleId>  (full throttle, then a turn, speed logged every second)
            string driveArg = Arg("-vcDrive");
            if (!string.IsNullOrEmpty(driveArg) && Game.Player != null)
            {
                // spawn on the east-west avenue at z=0 (the player starts on it), facing east
                Vector3 sp = new Vector3(Game.Player.transform.position.x - 15f, 0.3f, -3f);
                Vehicle car = VehicleFactory.Spawn(driveArg, sp, 90f, false, false);
                if (car != null)
                {
                    Game.Player.EnterVehicle(car);
                    bool realKeys = HasFlag("-vcReal");   // keep the QA override off: the test then needs real key presses
                    if (!realKeys) Vehicle.QaThrottle = 1f;
                    // optional run-over test: a few hostiles standing on the road ahead
                    List<Pedestrian> targets = null;
                    if (HasFlag("-vcPedTest") && Npcs != null)
                    {
                        targets = new List<Pedestrian>();
                        for (int k = 0; k < 5; k++)
                        {
                            Pedestrian tp = Npcs.SpawnHostile(new Vector3(55f + k * 12f, 0.1f, -3f));
                            if (tp != null) targets.Add(tp);
                        }
                    }
                    int secs = realKeys ? 26 : 8;
                    string secArg = Arg("-vcDriveSecs");
                    if (!string.IsNullOrEmpty(secArg)) int.TryParse(secArg, out secs);
                    for (int i = 0; i < secs; i++)
                    {
                        // crash test: weave left/right so the car keeps hitting things
                        if (!realKeys) Vehicle.QaSteer = i < 5 ? 0f : ((i / 4) % 2 == 0 ? 0.6f : -0.6f);
                        // -vcBurn: shoot the car up (small hits) so it catches fire, then check the escape window
                        if (HasFlag("-vcBurn") && i == 4) { int guard = 0; while (!car.Burning && car.IsAlive && guard++ < 30) car.TakeDamage(15f); Debug.Log("[QA] burn started burning=" + car.Burning); }
                        if (HasFlag("-vcBurn") && i == 6 && !string.IsNullOrEmpty(Arg("-vcShot"))) ScreenCapture.CaptureScreenshot(Arg("-vcShot").Replace(".png", "_fire.png"));
                        // stuck against a wall: back off for a second, then floor it again (keeps the crashes coming)
                        if (!realKeys && secArg != null) Vehicle.QaThrottle = (i > 3 && car.SpeedKmh < 4f && Vehicle.QaThrottle > 0f) ? -1f : 1f;
                        if (i > 0 && secArg != null) Debug.Log("[QA] crash t=" + i + " carHp=" + car.health.ToString("0.0") + "/" + car.maxHealth + " burning=" + car.Burning + " alive=" + car.IsAlive + " playerHp=" + Game.Health + " inCar=" + Game.InVehicle + " phase=" + Game.Phase);
                        if (Game.Phase == GamePhase.Paused) Game.ResumeGame();   // synthetic Escape from the unattended test window
                        yield return new WaitForSecondsRealtime(1f);
                        int moving = 0, aiCount = 0; float topSpeed = 0f;
                        for (int k = 0; k < Vehicle.All.Count; k++)
                        {
                            Vehicle o = Vehicle.All[k];
                            if (o == null || !o.isAI) continue;
                            aiCount++;
                            if (o.SpeedKmh > 5f) moving++;
                            topSpeed = Mathf.Max(topSpeed, o.SpeedKmh);
                        }
                        int dead = 0;
                        if (targets != null) for (int k = 0; k < targets.Count; k++) if (targets[k] != null && targets[k].IsDead) dead++;
                        if (targets != null && targets.Count > 0 && targets[0] != null)
                            Debug.Log("[QA] ped0 pos=" + targets[0].transform.position.ToString("0.0") + " layer=" + targets[0].gameObject.layer + " rigLayer=" + targets[0].rig.gameObject.layer + " colliders=" + targets[0].GetComponentsInChildren<Collider>().Length + " carLayer=" + car.gameObject.layer);
                        Debug.Log(string.Format("[QA] drive t={0} speed={1:0}km/h gear={2} pos={3} hp={4:0} control={5} phase={6} wanted={7} | ai {8}/{9} moving (top {10:0}km/h) | pedsDead={11}",
                            i + 1, car.SpeedKmh, car.Gear, car.transform.position.ToString("0"), car.health, Game.CanControl, Game.Phase, Game.Wanted, moving, aiCount, topSpeed, dead));
                    }
                }
            }

            // -vcTeleport=x,y,z : put the player somewhere (beach, island, ...)
            string tpArg = Arg("-vcTeleport");
            if (!string.IsNullOrEmpty(tpArg) && Game.Player != null)
            {
                Vector3 tp = ParseVec(tpArg, Game.Player.transform.position);
                float tyaw = 0f; string yawArg = Arg("-vcYaw"); if (!string.IsNullOrEmpty(yawArg)) float.TryParse(yawArg, out tyaw);
                Game.Player.Teleport(tp, tyaw);
                yield return new WaitForSecondsRealtime(1.5f);
            }

            // -vcBoat=boat|fastboat|yacht : rent that boat at the beach pier and drive it
            string boatArg = Arg("-vcBoat");
            if (!string.IsNullOrEmpty(boatArg) && Game.City != null && Game.Player != null)
            {
                bool ok = Game.City.SpawnRental(boatArg);
                Debug.Log("[QA] rental " + boatArg + " ok=" + ok + " inVehicle=" + Game.InVehicle);
                float run;
                if (float.TryParse(Arg("-vcBoatRun"), out run) && run > 0f && Game.Player.CurrentVehicle != null)
                {
                    Vehicle.QaThrottle = 1f; Vehicle.QaSteer = 0f;
                    for (float bt = 0f; bt < run; bt += 2f)
                    {
                        yield return WaitRunning(2f);
                        if (Game.Phase == GamePhase.Paused) Game.ResumeGame();   // synthetic Escape from the unattended test window
                        Debug.Log("[QA] boat t=" + bt + " pos=" + Game.Player.transform.position.ToString("0") + " speed=" + Game.Player.CurrentVehicle.SpeedKmh.ToString("0"));
                    }
                }
                else yield return new WaitForSecondsRealtime(1f);
            }

            // -vcPortal=<ShopKind>[,nameHas[,dist[,walk[,back]]]] : in front of that shop's door, then walks in (and out again)
            string poArg = Arg("-vcPortal");
            if (!string.IsNullOrEmpty(poArg) && ShopPortals.I != null)
            {
                string[] po = poArg.Split(',');
                System.Globalization.CultureInfo ci = System.Globalization.CultureInfo.InvariantCulture;
                ShopKind pk; System.Enum.TryParse(po[0], out pk);
                float pd = po.Length > 2 ? float.Parse(po[2], ci) : 6f, pw = po.Length > 3 ? float.Parse(po[3], ci) : 0f, back = po.Length > 4 ? float.Parse(po[4], ci) : 0f;
                Debug.Log("[QA] axes v=" + GInput.GetAxisRaw("Vertical") + " h=" + GInput.GetAxisRaw("Horizontal") + " pos=" + Game.Player.transform.position); Debug.Log("[QA] portal found=" + ShopPortals.I.QaGo(pk, po.Length > 1 ? po[1] : "", pd));
                yield return new WaitForSecondsRealtime(2f);
                CharacterController pcc = Game.Player.GetComponent<CharacterController>();
                for (float done = 0f; done < pw; done += 2.5f * Time.deltaTime) { pcc.Move(Game.Player.transform.forward * 2.5f * Time.deltaTime); yield return null; }
                Debug.Log("[QA] axes v=" + GInput.GetAxisRaw("Vertical") + " h=" + GInput.GetAxisRaw("Horizontal")); Debug.Log("[QA] portal inside=" + ShopPortals.Inside + " pos=" + Game.Player.transform.position);
                if (back > 0f)
                {
                    Game.Player.Cam.Yaw += 180f;
                    Game.Player.transform.Rotate(0f, 180f, 0f);
                    for (float done = 0f; done < back; done += 2.5f * Time.deltaTime) { pcc.Move(Game.Player.transform.forward * 2.5f * Time.deltaTime); yield return null; }
                    Debug.Log("[QA] portal back inside=" + ShopPortals.Inside + " pos=" + Game.Player.transform.position);
                }
            }
            // -vcBays=<n> : behind the glass of n shop fronts of the current city, and walled in on the street: both must let go
            if (!string.IsNullOrEmpty(Arg("-vcBays")) && ShopPortals.I != null)
            {
                yield return new WaitForSecondsRealtime(2f);
                yield return Game.Player.QaWedge();
                yield return ShopPortals.I.QaBays(int.Parse(Arg("-vcBays")));
            }
            // -vcHome=<walk> : from the street into the lobby, the lift, the corridor and flat 5, on foot
            if (!string.IsNullOrEmpty(Arg("-vcHome")) && ShopPortals.I != null)
            {
                float stage = float.Parse(Arg("-vcHome"), System.Globalization.CultureInfo.InvariantCulture);
                Debug.Log("[QA] home door=" + ShopPortals.I.QaHome(4f));
                yield return new WaitForSecondsRealtime(2f);
                CharacterController hc = Game.Player.GetComponent<CharacterController>();
                Transform pt = Game.Player.transform;
                IEnumerator Walk(float yaw, float dist)
                {
                    Game.Player.Cam.Yaw = yaw; pt.rotation = Quaternion.Euler(0f, yaw, 0f);
                    for (float d = 0f; d < dist; d += 2.5f * Time.deltaTime) { hc.Move(pt.forward * 2.5f * Time.deltaTime); yield return null; }
                }
                if (stage >= 1f) yield return Walk(pt.eulerAngles.y, 8.4f);
                Debug.Log("[QA] home lobby: " + Home.Current + " " + pt.position);
                if (stage >= 2f) { yield return new WaitForSecondsRealtime(1f); yield return Walk(0f, 5.1f); Debug.Log("[QA] home in cabin " + pt.position); Home.Lift.Go(1); yield return new WaitForSecondsRealtime(stage == 2f ? 3f : 8f); Debug.Log("[QA] home after lift " + pt.position + " " + Home.Current); }
                if (stage >= 3f) { yield return Walk(180f, 3f); yield return Walk(90f, 15.5f); Debug.Log("[QA] home corridor " + pt.position + " " + Home.Current); }
                if (stage >= 4f) { yield return Walk(0f, 4.5f); Debug.Log("[QA] home flat " + pt.position + " " + Home.Current); }
            }
            // -vcOrt=x,z,yaw[,up] : look at a spot of Ortaköy
            if (!string.IsNullOrEmpty(Arg("-vcOrt")))
            {
                yield return new WaitForSecondsRealtime(2f);
                string[] oa = Arg("-vcOrt").Split(',');
                if (HasFlag("-vcScan")) OrtakoyMap.I.ScanRoads();
                System.Func<int, float> of = i => float.Parse(oa[i], System.Globalization.CultureInfo.InvariantCulture);
                Vector3 op = OrtakoyMap.Offset + new Vector3(of(0), 0f, of(1)); op.y = OrtakoyMap.I.WorldHeight(op) + 0.4f + (oa.Length > 3 ? of(3) : 0f);
                Game.Player.Teleport(op, of(2)); Game.Player.Cam.Yaw = of(2); Game.Player.Cam.SnapBehind();
                yield return new WaitForSecondsRealtime(oa.Length > 3 ? 0.15f : 4f);
                Debug.Log("[QA] axes ort " + (Game.Player.transform.position - OrtakoyMap.Offset) + " street=" + OrtakoyMap.StreetName + " inside=" + OrtakoyMap.PlayerInside);
                List<Vector3> rt = new List<Vector3>();
                Debug.Log("[QA] axes route=" + OrtakoyMap.I.FindRoute(Game.Player.transform.position, OrtakoyMap.Offset + new Vector3(-400f, 0f, 300f), rt) + " pts=" + rt.Count);
                if (HasFlag("-vcOrtBack")) { OrtakoyMap.ToLosAngeles(); yield return new WaitForSecondsRealtime(2f); Debug.Log("[QA] axes back " + Game.Player.transform.position + " inside=" + OrtakoyMap.PlayerInside); }
                if (HasFlag("-vcOrtShop")) { float wd = 0f, wm = string.IsNullOrEmpty(Arg("-vcWalkM")) ? 6f : float.Parse(Arg("-vcWalkM"), System.Globalization.CultureInfo.InvariantCulture); CharacterController oc = Game.Player.GetComponent<CharacterController>(); while (wd < wm) { oc.Move(Game.Player.transform.forward * 2.5f * Time.deltaTime); wd += 2.5f * Time.deltaTime; yield return null; } Debug.Log("[QA] axes ortshop interior=" + InteriorManager.I.Inside); yield return new WaitForSecondsRealtime(1f); }
            }
            // -vcFerry=x,y,z[,nopay] : aboard the ferry of this city; logs the whole trip
            if (!string.IsNullOrEmpty(Arg("-vcFerry")))
            {
                yield return new WaitForSecondsRealtime(2f);
                string[] fa = Arg("-vcFerry").Split(',');
                System.Func<int, float> ff = i => float.Parse(fa[i], System.Globalization.CultureInfo.InvariantCulture);
                Ferry fy = OrtakoyMap.PlayerInside ? Ferry.InOrtakoy : Ferry.InLosAngeles;
                Game.Player.Teleport(fy.transform.position + Vector3.up * 3f, 0f);
                yield return new WaitForSecondsRealtime(1f);
                fy.QaBoard(new Vector3(ff(0), ff(1), ff(2)), fa.Length < 4);
                if (Arg("-vcFerryYaw") != null) Game.Player.Cam.Yaw = float.Parse(Arg("-vcFerryYaw"), System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i < 70; i++)
                {
                    yield return new WaitForSecondsRealtime(1f);
                    if (i % 5 == 0) Debug.Log("[Ferry] QA " + i + "s out: " + fy.QaInfo + " | la=" + (Ferry.InLosAngeles != null ? Ferry.InLosAngeles.QaInfo : "-") + " city=" + (OrtakoyMap.PlayerInside ? "Ortakoy" : "LA") + " swim=" + Game.Player.IsSwimming);
                }
            }
            // -vcWanted : a crime worth three stars, logs what is left of it (with -vcCheat=Asla : none)
            if (HasFlag("-vcWanted"))
            {
                Game.SetWanted(3); Debug.Log("[Hill] wanted right after a crime=" + Game.Wanted + " never=" + Cheats.NeverWanted);
                yield return new WaitForSecondsRealtime(4f);
                Debug.Log("[Hill] wanted 4 s later=" + Game.Wanted);
            }
            // -vcPedRoad : where do the people of Ortaköy walk
            if (HasFlag("-vcPedRoad"))
            {
                int[] sum = new int[3];
                for (int i = 0; i < 24; i++)
                {
                    yield return new WaitForSecondsRealtime(2.5f);
                    int[] n = new int[3];
                    foreach (Pedestrian pd in FindObjectsByType<Pedestrian>()) if (OrtakoyMap.I != null) { int w = OrtakoyMap.I.QaWhere(pd.transform.position); n[w]++; sum[w]++; }
                    if (i % 4 == 0) Debug.Log("[Hill] people pavement=" + n[0] + " road=" + n[1] + " house=" + n[2] + " ms=" + (Time.smoothDeltaTime * 1000f).ToString("0.0"));
                }
                Debug.Log("[Hill] people total pavement=" + sum[0] + " road=" + sum[1] + " house=" + sum[2]);
            }
            // -vcHill=x,z,yaw[,secs] : drives a car in Ortaköy and logs height, pitch and speed
            if (!string.IsNullOrEmpty(Arg("-vcHill")))
            {
                yield return new WaitForSecondsRealtime(2f);
                string[] ha = Arg("-vcHill").Split(',');
                System.Func<int, float> hf = i => float.Parse(ha[i], System.Globalization.CultureInfo.InvariantCulture);
                Vector3 hp = OrtakoyMap.Offset + new Vector3(hf(0), 0f, hf(1)); hp.y = OrtakoyMap.I.WorldHeight(hp) + 0.6f;
                Vehicle hc = VehicleFactory.Spawn("sedan", hp, hf(2), false, false);
                Game.Player.EnterVehicle(hc); Game.Player.Cam.Yaw = hf(2);
                yield return new WaitForSecondsRealtime(1.5f);
                Vehicle.QaThrottle = 0.6f; int steps = (int)((ha.Length > 3 ? hf(3) : 6f) * 5f);
                for (int i = 0; i < steps; i++)
                {
                    yield return new WaitForSecondsRealtime(0.2f);
                    Vector3 v = hc.transform.position - OrtakoyMap.Offset;
                    Debug.Log("[Hill] " + (i * 0.2f).ToString("0.0") + " pos=" + v.ToString("0.0") + " above=" + (v.y - OrtakoyMap.I.WorldHeight(hc.transform.position)).ToString("0.00") + " kmh=" + hc.SpeedKmh.ToString("0") + " vy=" + hc.rb.linearVelocity.y.ToString("0.00") + " pitch=" + Mathf.DeltaAngle(0f, hc.transform.eulerAngles.x).ToString("0.0") + " roll=" + Mathf.DeltaAngle(0f, hc.transform.eulerAngles.z).ToString("0.0"));
                }
                Vehicle.QaThrottle = 0f;
            }
            // -vcTour=x,z;x,z;... : drives the streets from point to point and logs every crash and every place where it gets stuck
            if (!string.IsNullOrEmpty(Arg("-vcTour")))
            {
                yield return new WaitForSecondsRealtime(2f);
                List<Vector3> stops = new List<Vector3>(); foreach (string q in Arg("-vcTour").Split(';')) { string[] c = q.Split(','); Vector3 s = OrtakoyMap.Offset + new Vector3(float.Parse(c[0], System.Globalization.CultureInfo.InvariantCulture), 0f, float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture)); s.y = OrtakoyMap.I.WorldHeight(s) + 0.6f; stops.Add(s); }
                Vehicle tc = VehicleFactory.Spawn("sedan", stops[0], 0f, false, false); Game.Player.EnterVehicle(tc); yield return new WaitForSecondsRealtime(1.5f);
                for (int leg = 1; leg < stops.Count; leg++)
                {
                    List<Vector3> tourPath = new List<Vector3>(); bool ok = OrtakoyMap.I.FindRoute(tc.transform.position, stops[leg], tourPath); float far = 0f; int stuck = 0; Vector3 last = tc.transform.position; float at = Time.time + 1f, peak = 0f;
                    for (int i = 1; i < tourPath.Count; i++)
                    {
                        float until = Time.time + 25f;
                        while (Time.time < until)
                        {
                            Vector3 dv = tourPath[i] - tc.transform.position; dv.y = 0f; if (dv.magnitude < 3f) break;
                            Vector3 f = tc.transform.forward; f.y = 0f; float turn = Vector3.SignedAngle(f, dv, Vector3.up);
                            tc.rb.MoveRotation(Quaternion.Euler(0f, Mathf.Clamp(turn, -3.5f, 3.5f), 0f) * tc.rb.rotation);
                            Vehicle.QaThrottle = Mathf.Abs(turn) > 25f ? (tc.SpeedKmh > 12f ? 0f : 0.35f) : tc.SpeedKmh < 55f ? 0.8f : 0f; if (Mathf.Abs(turn) > 25f) tc.rb.linearVelocity *= 0.97f;
                            if (Time.time > at) { at = Time.time + 1f; float m = (tc.transform.position - last).magnitude; far += m; peak = Mathf.Max(peak, tc.SpeedKmh); if (m < 0.7f) { stuck++; Debug.Log("[tour] stuck at " + (tc.transform.position - OrtakoyMap.Offset).ToString("0.0") + " street=" + OrtakoyMap.StreetName); } last = tc.transform.position; }
                            yield return new WaitForFixedUpdate();
                        }
                        if (Time.time >= until) { Debug.Log("[tour] gave up before " + (tourPath[i] - OrtakoyMap.Offset)); tc.transform.position = tourPath[i] + Vector3.up * 0.5f; }
                    }
                    Debug.Log("[tour] leg " + leg + " route=" + ok + " points=" + tourPath.Count + " metres=" + far.ToString("0") + " stuck=" + stuck + " peak=" + peak.ToString("0"));
                }
                Vehicle.QaThrottle = 0f;
            }
            // -vcSkipIntro : presses the skip button of the Los Angeles morning
            if (HasFlag("-vcSkipIntro")) { yield return new WaitForSecondsRealtime(1f); Debug.Log("[QA] home skip=" + Home.QaSkipIntro()); { IntroSkip qs = FindAnyObjectByType<IntroSkip>(); if (qs != null) qs.Press(); } yield return new WaitForSecondsRealtime(1.5f); Debug.Log("[QA] home after skip " + Game.Player.transform.position + " can=" + Game.CanControl + " cut=" + Game.InCutscene); }
            // -vcDlss=<1-5>
            if (!string.IsNullOrEmpty(Arg("-vcDlss"))) { Dlss.Diagnose(); GraphicsOptions.DlssMode.Index = int.Parse(Arg("-vcDlss")); GraphicsOptions.ShowFps.Index = 1; GameSettings.Apply(); yield return new WaitForSecondsRealtime(3f); GameSettings.Apply(); yield return new WaitForSecondsRealtime(2f); GraphicsOptions.DlssMode.Index = 0; }
            // -vcArrest : tasered, arrested and jailed (checks the camera afterwards)
            if (HasFlag("-vcArrest") && Justice.I != null) { Justice.I.Tase(Game.Player.transform.position + Vector3.forward * 3f, 3f); yield return new WaitForSecondsRealtime(1f); Justice.I.BeginArrest(true); yield return new WaitForSecondsRealtime(22f); }
            if (HasFlag("-vcAimOnFoot")) GInput.SetAim(true);

            // -vcGun=id : equip a weapon (5.0 gun-model QA)
            string gArg = Arg("-vcGun");
            if (!string.IsNullOrEmpty(gArg) && Game.Player != null && Game.Player.Combat != null) Game.Player.Combat.AddWeapon(gArg, 60, true);

            // -vcSideCam=<deg> : the camera circles to the player's side (0 = front, 90 = right) to check poses
            string scArg = Arg("-vcSideCam");
            if (!string.IsNullOrEmpty(scArg) && Game.Player != null) { StartCoroutine(QaSideCam(float.Parse(scArg))); yield return new WaitForSecondsRealtime(2f); }

            // -vcWanted=N : set the wanted level and log how many police units show up
            string wArg = Arg("-vcWanted");
            if (!string.IsNullOrEmpty(wArg) && Game.Player != null)
            {
                int ws; int.TryParse(wArg, out ws);
                Game.SetWanted(ws, true);
                Game.PoliceEta = Time.time + 1f;
                float watch = 24f; float.TryParse(Arg("-vcWantedWatch"), out watch);
                if (watch <= 0f) watch = 24f;
                for (float wt = 0f; wt < watch; wt += 4f)
                {
                    yield return new WaitForSecondsRealtime(4f);
                    if (Game.Phase == GamePhase.Paused) Game.ResumeGame();
                    int foot = 0, footNear = 0; float nearest = 999f;
                    for (int k = 0; k < Npcs.pedestrians.Count; k++)
                    {
                        Pedestrian pp = Npcs.pedestrians[k];
                        if (pp == null || !pp.isPolice || pp.IsDead) continue;
                        foot++;
                        float dd = Vector3.Distance(pp.transform.position, Game.Player.transform.position);
                        if (dd < 30f) footNear++;
                        nearest = Mathf.Min(nearest, dd);
                    }
                    int cars = 0, tanks = 0; float carNearest = 999f;
                    for (int k = 0; k < Traffic.police.Count; k++)
                    {
                        Vehicle pv = Traffic.police[k];
                        if (pv == null) continue;
                        if (pv.isTank) tanks++; else cars++;
                        carNearest = Mathf.Min(carNearest, Vector3.Distance(pv.transform.position, Game.Player.transform.position));
                    }
                    Debug.Log(string.Format("[QA] police t={0:0}s wanted={1} hp={2} | foot={3} (within30m {4}, nearest {5:0}m) cars={6} (nearest {7:0}m) tanks={8} helis={9}",
                        wt + 4f, Game.Wanted, Game.Health, foot, footNear, nearest, cars, carNearest, tanks, AirSupport.I != null ? AirSupport.I.Count : 0));
                    if (Game.Health < 40) Game.HealPlayer(100);   // keep the test alive
                }
            }

            // -vcCurb : a car is driven straight at the pavement; logs its height to prove it climbs the kerb
            if (HasFlag("-vcCurb") && Game.Player != null)
            {
                Vector3 pp1 = Game.Player.transform.position;
                Vehicle cc = VehicleFactory.Spawn("sedan", new Vector3(pp1.x + 40f, 0.14f, -4.5f), 0f, false, false);
                if (cc != null)
                {
                    Game.Player.EnterVehicle(cc);
                    Vehicle.QaThrottle = 1f; Vehicle.QaSteer = 0f;
                    for (int ci = 0; ci < 7; ci++)
                    {
                        yield return new WaitForSecondsRealtime(1f);
                        if (Game.Phase == GamePhase.Paused) Game.ResumeGame();
                        Debug.Log("[QA] curb t=" + (ci + 1) + " pos=" + cc.transform.position.ToString("0.00") + " speed=" + cc.SpeedKmh.ToString("0"));
                    }
                }
            }

            // -vcSteal : a traffic car pulls up next to the player and the car-jack sequence runs
            if (HasFlag("-vcSteal") && Game.Player != null)
            {
                Vector3 pp0 = Game.Player.transform.position;
                Vehicle victimCar = VehicleFactory.Spawn("sedan", new Vector3(pp0.x + 3.5f, 0.14f, 3.2f), 270f, false, true);
                if (victimCar != null)
                {
                    victimCar.aiTarget = new Vector3(pp0.x - 120f, 0.14f, 3.2f);
                    Game.Player.Teleport(new Vector3(pp0.x + 3.5f, 0.3f, -1.2f), 0f);   // the driver's door is on the south side
                    yield return new WaitForSecondsRealtime(0.2f);
                    Game.Player.BeginEnterVehicle(victimCar);
                    float sw = 1.4f; float.TryParse(Arg("-vcStealWait"), out sw);
                    if (sw <= 0f) sw = 1.4f;
                    yield return new WaitForSecondsRealtime(sw);
                    Debug.Log("[QA] steal inVehicle=" + Game.InVehicle + " wanted=" + Game.Wanted);
                    if (HasFlag("-vcStealShots"))
                    {
                        // a short burst of screenshots through the sequence
                        for (int si = 0; si < 8; si++)
                        {
                            ScreenCapture.CaptureScreenshot(Application.persistentDataPath + "/qa_steal_b" + si + ".png");
                            yield return new WaitForSecondsRealtime(0.25f);
                        }
                    }
                    yield return new WaitForSecondsRealtime(3f);
                    Debug.Log("[QA] steal-after inVehicle=" + Game.InVehicle + " wanted=" + Game.Wanted);
                }
            }

            // -vcShopUI=Marina|Gunshop|... : open that shop's window (checks the list renders)
            string shopUiArg = Arg("-vcShopUI");
            if (!string.IsNullOrEmpty(shopUiArg) && Game.City != null && UI.Shop != null)
            {
                try
                {
                    ShopKind uk = (ShopKind)System.Enum.Parse(typeof(ShopKind), shopUiArg);
                    ShopInstance us = Game.City.ShopOfKind(uk);
                    if (us != null) UI.Shop.Open(us);
                }
                catch (System.Exception ex) { Debug.Log("[QA] shop ui failed: " + ex.Message); }
                yield return new WaitForSecondsRealtime(1f);
            }

            // -vcPhone=messages|careers|shift|bank : open the phone on an app
            string pauseArg = Arg("-vcPause");
            if (!string.IsNullOrEmpty(pauseArg)) { Game.PauseGame(); yield return null; int pt; if (int.TryParse(pauseArg, out pt) && UI.Pause != null) UI.Pause.QaTab(pt); yield return new WaitForSecondsRealtime(0.4f); }
            string phoneArg = Arg("-vcPhone");
            if (!string.IsNullOrEmpty(phoneArg) && UI.Phone != null)
            {
                if (phoneArg == "shift") UI.Phone.OpenCareerShift("cashier");
                else UI.Phone.QaOpen(phoneArg);
                yield return new WaitForSecondsRealtime(1.2f);
            }

            if (HasFlag("-vcMarket") && Game.City != null && InteriorManager.I != null)
            {
                ShopInstance ms = Game.City.ShopOfKind(ShopKind.Market);
                if (ms != null) InteriorManager.I.Enter(ms);
                yield return WaitRunning(2f);
                if (HasFlag("-vcCheckout")) { InteriorManager.I.QaCheckout(); yield return new WaitForSecondsRealtime(0.6f); }
            }

            string shopArg = Arg("-vcShop");
            if (!string.IsNullOrEmpty(shopArg) && Game.City != null && InteriorManager.I != null)
            {
                ShopKind sk;
                if (!System.Enum.TryParse(shopArg, out sk)) sk = ShopKind.Greengrocer;
                int enterable = 0; System.Collections.Generic.HashSet<ShopKind> kinds = new System.Collections.Generic.HashSet<ShopKind>();
                for (int qi = 0; qi < Game.City.Shops.Count; qi++) if (InteriorManager.I.Handles(Game.City.Shops[qi].kind)) { enterable++; kinds.Add(Game.City.Shops[qi].kind); }
                Debug.Log("[QA] enterable shops=" + enterable + " kinds=" + kinds.Count + " total shops=" + Game.City.Shops.Count);
                ShopInstance ss = Game.City.ShopOfKind(sk);
                Debug.Log("[QA] shop " + sk + " found=" + (ss != null));
                if (ss != null) InteriorManager.I.EnterAny(ss);
                yield return WaitRunning(2f);
                if (HasFlag("-vcHeist") && WalkIns.I != null) { WalkIns.I.QaHeist(); yield return new WaitForSecondsRealtime(19f); }
                if (HasFlag("-vcBarberUI") && ServiceShops.I != null) { ServiceShops.I.QaBarber(); yield return new WaitForSecondsRealtime(0.8f); }
                if (HasFlag("-vcVenueUI") && VenueShops.I != null) { VenueShops.I.QaOpen(sk == ShopKind.Restaurant); yield return new WaitForSecondsRealtime(0.8f); }
            }

            if (HasFlag("-vcMap") && UI.Map != null)
            {
                UI.Map.Open();
                string mz = Arg("-vcMapZoom");
                float mzv;
                if (!string.IsNullOrEmpty(mz) && float.TryParse(mz, out mzv))
                {
                    string mf = Arg("-vcMapAt");   // x,z
                    Vector3 mfp = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
                    if (!string.IsNullOrEmpty(mf)) { string[] mfs = mf.Split(',');
                        float fx, fz; if (mfs.Length == 2 && float.TryParse(mfs[0], out fx) && float.TryParse(mfs[1], out fz)) mfp = new Vector3(fx, 0f, fz); }
                    UI.Map.QaView(mzv, mfp);
                }
                string msel = Arg("-vcMapSel");   // row,steps
                if (!string.IsNullOrEmpty(msel)) { string[] ms2 = msel.Split(','); int r0, s0; if (ms2.Length == 2 && int.TryParse(ms2[0], out r0) && int.TryParse(ms2[1], out s0)) { yield return new WaitForSecondsRealtime(0.3f); UI.Map.QaSelect(r0, s0); } }
                yield return new WaitForSecondsRealtime(0.8f);
            }

            string photoArg = Arg("-vcPhoto");
            if (!string.IsNullOrEmpty(photoArg) && Photos != null)
            {
                Photos.Open();
                yield return new WaitForSecondsRealtime(1.2f);
            }

            string timeArg = Arg("-vcTime");
            if (!string.IsNullOrEmpty(timeArg) && Game.DayNight != null)
            {
                float hour;
                if (float.TryParse(timeArg, out hour)) Game.DayNight.SetTime(hour);
                yield return null;
            }

            string camArg = Arg("-vcCam");
            if (!string.IsNullOrEmpty(camArg))
            {
                Vector3 cp = ParseVec(camArg, new Vector3(30f, 40f, -40f));
                string lookArg = Arg("-vcLookAt");
                Vector3 lp = string.IsNullOrEmpty(lookArg) ? new Vector3(30f, 0f, 10f) : ParseVec(lookArg, Vector3.zero);
                if (CameraRig.Instance != null) CameraRig.Instance.SetCinematic(true);
                Cam.transform.position = cp;
                Cam.transform.LookAt(lp);
                if (CameraRig.Instance != null) CameraRig.Instance.enabled = false;
                yield return null;
            }

            Debug.Log(string.Format("[QA] phase={0} timescale={1} menu={2} hud={3} pause={4} map={5} phone={6} shop={7} death={8} player={9} photo={10} race={11} inCar={12} peds={13} animals={14} cars={15} boats={16}",
                Game.Phase, Time.timeScale, UI.Menu.gameObject.activeSelf, UI.Hud.gameObject.activeSelf,
                UI.Pause.gameObject.activeSelf, UI.Map.gameObject.activeSelf, UI.Phone.gameObject.activeSelf,
                UI.Shop.gameObject.activeSelf, UI.Death.gameObject.activeSelf, Game.Player != null,
                Photos != null && Photos.Active, Races != null && Races.Racing, Game.InVehicle,
                Npcs != null ? Npcs.pedestrians.Count : 0, Animal.All.Count, Traffic != null ? Traffic.traffic.Count + Traffic.parked.Count : 0, Traffic != null ? Traffic.boats.Count : 0));
            { float qh; if (float.TryParse(Arg("-vcTime"), out qh) && Game.DayNight != null) { Game.DayNight.SetTime(qh); yield return new WaitForSecondsRealtime(0.4f); } }   // the wake-up scene resets the clock
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[QA] Screenshot: " + path);
            yield return new WaitForSecondsRealtime(1.5f);

            string seq = Arg("-vcShotSeq");
            if (!string.IsNullOrEmpty(seq))
            {
                for (int i = 0; i < 3; i++)
                {
                    yield return new WaitForSecondsRealtime(3f);
                    string p2 = seq + i + ".png";
                    Debug.Log(string.Format("[QA] seq{0} frames={1} fps={2:0} playerPos={3} time={4:0.0}", i, Time.frameCount, 1f / Mathf.Max(0.0001f, Time.smoothDeltaTime), Game.Player != null ? Game.Player.transform.position.ToString() : "none", Time.time));
                    ScreenCapture.CaptureScreenshot(p2);
                    yield return new WaitForSecondsRealtime(0.6f);
                }
            }

            if (HasFlag("-vcQuit")) Application.Quit();
        }

        public void ShowMenu()
        {
            Game.SetPhase(GamePhase.Menu);
            if (UI.Hud != null) UI.Hud.Hide();
            if (Backdrop == null)
            {
                GameObject go = new GameObject("MenuBackdrop");
                go.transform.SetParent(transform, false);
                Backdrop = go.AddComponent<MenuBackdrop>();
                Backdrop.Build();
            }
            if (UI.Menu != null)
            {
                UI.Menu.OnStart = OnMenuStart;
                UI.Menu.OnOrtakoy = OnMenuOrtakoy; UI.Menu.OnNomi = () => { wantNomi = true; if (!starting) { if (NetSession.I != null && NetSession.I.Status != NetSession.State.None) NetSession.I.Leave(); if (OnlineService.I != null) OnlineService.I.GoQuiet(); fresh = SaveSystem.SandboxSlot; StartCoroutine(StartGameRoutine(false, false)); } };
                UI.Menu.OnStoryStart = OnMenuStory;
                UI.Menu.Open();
            }
        }

        /// <summary>QA (-vcMenuTur=page,page...): a picture of every page of the main menu into -vcSenaryoOut.</summary>
        IEnumerator MenuTour(string pages, string dir)
        {
            while (Game == null || Game.Phase != GamePhase.Menu || UI == null || UI.Menu == null) yield return null; yield return new WaitForSecondsRealtime(3f);
            if (!SaveSystem.HasSave) { SaveSystem.Slot = SaveSystem.StorySlot; SaveSystem.Save(new GameSave { storyMode = true, map = 2, money = 12450f, day = 6, playTime = 8400f, timeOfDay = 17.4f }); SaveSystem.Slot = SaveSystem.SandboxSlot; SaveSystem.Save(new GameSave { map = 3, money = 84200f, day = 11, playTime = 19000f, timeOfDay = 21.2f }); UI.Menu.Open(); }
            foreach (string p in pages.Split(','))
            {
                if (p == "eski") RestyleMenu(false); else if (p == "yeni") RestyleMenu(true); else if (p == "grafik") GraphicsMenu.Show(); else if (p == "mod") ModMenu.Show(); else if (p == "teker") WheelSupport.OpenWheel(); else if (p == "kutu") OverlayDialog.Show("DAVET", "Bora seni oyununa çağırıyor.", null, null, new OverlayDialog.Choice("KABUL ET", UITheme.Good, OverlayDialog.Close), new OverlayDialog.Choice("REDDET", UITheme.Bad, OverlayDialog.Close)); else if (p == "kutukapat") OverlayDialog.Close(); else UI.Menu.QaPage(p);
                yield return new WaitForSecondsRealtime(p == "film" ? 14f : 1.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(dir + "/" + p + ".png"); yield return null; yield return null; Debug.Log("[Tur] " + p);
            }
            yield return new WaitForSecondsRealtime(0.5f); Debug.Log("[Tur] bitti"); Application.Quit();
        }

        /// <summary>7.11: the other design of the main menu, at once.</summary>
        public void RestyleMenu(bool now)
        {
            Tabela.On = now; if (Backdrop != null) DestroyImmediate(Backdrop.gameObject); Backdrop = null; UI.Menu.Rebuild(); ShowMenu();
        }

        /// <summary>The intro / spawn code still places the player during the first second: move to Ortaköy after it.</summary>
        IEnumerator EnterOrtakoyLater()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            OrtakoyMap.Activate(true);
        }

        bool wantNomi; int fresh;   // fresh: the save that a game from the start replaces, emptied only when it really starts
        void OnMenuOrtakoy()
        {
            if (starting) return;
            if (NetSession.I != null && NetSession.I.Status != NetSession.State.None) NetSession.I.Leave();
            if (OnlineService.I != null) OnlineService.I.GoQuiet();
            fresh = SaveSystem.SandboxSlot;
            StartCoroutine(StartGameRoutine(false, false, true));
        }

        void OnMenuStory()
        {
            if (starting) return;
            if (NetSession.I != null && NetSession.I.Status != NetSession.State.None) NetSession.I.Leave();
            if (OnlineService.I != null) OnlineService.I.GoQuiet();
            fresh = SaveSystem.StorySlot;
            StartCoroutine(StartGameRoutine(false, false, false, true));
        }

        /// <summary>6.0: from the game straight into another save (bed, F9 in the story).</summary>
        public void LoadSlot(int slot)
        {
            ReturnToMenu();
            if (UI.Menu != null) UI.Menu.Close();
            SaveSystem.Slot = slot;
            StartCoroutine(StartGameRoutine(true, false));
        }

        void OnMenuStart(bool loadFromSave)
        {
            if (starting) return;
            // story mode / continue: no chat or online parts
            if (NetSession.I != null && NetSession.I.Status != NetSession.State.None) NetSession.I.Leave();
            if (OnlineService.I != null) OnlineService.I.GoQuiet();
            if (!loadFromSave) fresh = SaveSystem.SandboxSlot;
            StartCoroutine(StartGameRoutine(loadFromSave, false));
        }

        /// <summary>The online lobby's BAŞLAT (or joining a game that already started).</summary>
        void OnOnlineStart()
        {
            if (starting || Game == null || Game.Phase != GamePhase.Menu) return;
            if (UI.Menu != null && UI.Menu.Lobby != null) UI.Menu.Lobby.Close();
            StartCoroutine(StartGameRoutine(false, true));
        }

        IEnumerator StartGameRoutine(bool loadFromSave, bool online, bool ortakoy = false, bool story = false)
        {
            if ((HasFlag("-vcStory") || !string.IsNullOrEmpty(Arg("-vcStory"))) && !online) { story = true; loadFromSave = false; fresh = 0; SaveSystem.Slot = SaveSystem.MaxSlots; }
            int empty = online || loadFromSave ? 0 : fresh; fresh = 0;
            if (HasFlag("-vcOrtakoy") && arrived < 0) ortakoy = true;
            bool nomi = (HasFlag("-vcNomi") && arrived < 0 || wantNomi) && !online && !ortakoy && !story && NomiCity.Available; wantNomi = false;
            if (!online && Calm.On)
            {
                GameSave peek = loadFromSave ? SaveSystem.Load() : null;
                if (story || peek != null && peek.storyMode && !peek.storyDone) { Calm.StoryBlocked(); if (UI.Menu != null && !UI.Menu.gameObject.activeInHierarchy) UI.Menu.Open(); yield break; }
            }
            if (!online && Mods.AnyOn)
            {
                GameSave peek = loadFromSave ? SaveSystem.Load() : null;
                if (story || peek != null && peek.storyMode) { ModMenu.StoryBlocked(); if (UI.Menu != null && !UI.Menu.gameObject.activeInHierarchy) UI.Menu.Open(); yield break; }
            }
            starting = true;
            if (empty > 0) { SaveSystem.Reset(empty); SaveSystem.Slot = empty; }
            Game.OnlineMode = online;
            if (online) loadFromSave = false;
            if (UI.Menu != null) UI.Menu.Close();
            GameSave save = loadFromSave ? SaveSystem.Load() : null;
            bool load = save != null; SlotPrefs.Begin(save);   // before the city is built: found packages, simits and ramps are read there
            if (online) ortakoy = false;
            else if (load && save.map == 2) ortakoy = true;   // 1 = the first Ortaköy, removed in 4.x: those saves play in Los Angeles
            if (!online && load && save.map == 3 && NomiCity.Available) { nomi = true; ortakoy = false; }
            story = !online && !nomi && (load ? save.storyMode : story);
            StoryMode.Prepare(story, save);
            OrtakoyMap.GameMode = false;
            OrtakoyMap.Starting = ortakoy || nomi;
            Waypoint.Clear();
            if (!ortakoy && City != null && CityGenerator.MapHalfNow != CityGenerator.MapHalfExtent) City.RenderMapFor(CityGenerator.MapCenter, CityGenerator.MapHalfExtent);

            // leave the menu phase so the menu music stops, then run the start-up sequence
            Game.SetPhase(GamePhase.Loading);
            if (AudioManager.I != null) AudioManager.I.StopMusic(0.4f);

            // 2) a new game starts with the 2.mp4 cinematic, played in full
            // (the 2.mp4 new-game cinematic was removed in 3.1.1)

            // 3) 3.mp4 plays behind the loading screen for as long as the world is loading
            UI.Loading.Show("WeeK VII", load ? "Kayıt yükleniyor..." : "" + (nomi ? "NOMI City'ye" : ortakoy ? "İstanbul'a" : "Los Angeles'a") + " giriliyor...", true);
            UI.Loading.SetProgress(0.02f, "Hazırlanıyor");
            PhoneGuard.LoadBegins();
            if (PhoneGuard.Weak) UI.Loading.ShowBar();   // no film on the weakest phones: it had no picture there and took what loading needs
            if (!SkipVideos && !load && !Comfort.QuickStart && !PhoneGuard.Weak)   // 7.7: a saved game opens without the film
            {
                float qs; if (float.TryParse(Arg("-vcIntroAtla"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out qs)) VideoScreen.QaSkip = qs;
                VideoScreen.QaShot = string.IsNullOrEmpty(Arg("-vcIntroShot")) ? null : Arg("-vcIntroShot");
                // from the menu: the intro. Flying to another city: the old clip.
                yield return StartCoroutine(arrived >= 0 ? UI.Video.StartBackground(LoadingVideoFile) : UI.Video.StartIntro(LoadingVideoFile));
                if (!UI.Video.LastFailed) UI.Loading.SetBare(true);
            }
            float loadStart = Time.realtimeSinceStartup;

            yield return StartCoroutine(BuildWorldRoutine((p, label) => UI.Loading.SetProgress(p, label), !(nomi || ortakoy && !story)));

            if (HasFlag("-vcYukleHata")) throw new System.InvalidOperationException("deneme hatasi");   // QA: loading breaks off
            // keep the clip on screen long enough to be seen even when the machine loads quickly
            float minimum = SkipVideos || load || Comfort.QuickStart ? 0f : 5f;
            while (Time.realtimeSinceStartup - loadStart < minimum) yield return null;

            if (Backdrop != null) { Destroy(Backdrop.gameObject); Backdrop = null; }
            if (CameraRig.Instance != null) CameraRig.Instance.SetCinematic(false);

            Game.StartNewGame();
            Game.ProfileName = string.IsNullOrEmpty(GameSettings.ProfileName) ? Game.ProfileName : GameSettings.ProfileName;
            if (load) Game.LastSafePosition = new Vector3(save.playerX, save.playerY, save.playerZ);
            if (ortakoy && (load || !story)) { UI.Loading.SetProgress(0.92f, "Ortaköy kuruluyor"); yield return null; string was = ""; yield return StartCoroutine(OrtakoyMap.Prepare((p, l) => { if (l != was) { was = l; PhoneGuard.At(l); } UI.Loading.SetProgress(0.92f + p * 0.05f, l); })); yield return Say(0.96f, "Ortaköy: harita"); OrtakoyMap.Activate(false); yield return Say(0.965f, "Oyuncu hazırlanıyor"); }   // before the player is put there

            if (nomi) { UI.Loading.SetProgress(0.95f, "NOMI City yükleniyor"); yield return StartCoroutine(NomiCity.Enter()); }
            Game.OnWorldReady(load);

            if (load && Game.Player != null) Game.ApplySave(save);
            if (arrived == 2 && Game.Player != null) { Game.Player.Teleport(OrtakoyMap.SpawnPoint, 180f); Game.LastSafePosition = OrtakoyMap.SpawnPoint; } arrived = -1;

            if (!load && (HasFlag("-vcNoCine") || ortakoy || story || nomi) && Cine != null)
            {
                Cine.Abort();
                Game.OnIntroFinished();
            }

            SeparateSpawnFromMarker();
            if (nomi) { if (!load && Game.Player != null) { Game.Player.Teleport(NomiCity.Spawn, NomiCity.SpawnYaw); Game.LastSafePosition = NomiCity.Spawn; } NomiCity.I.Ready(); if (Npcs != null) Npcs.PopulateInitial(); }
            else { yield return Say(0.968f, "Sokaklar doluyor"); PopulateCity(); }
            if (load) Garage.PutOut();

            if (CameraRig.Instance != null && Game.Player != null)
            {
                CameraRig.Instance.SetTarget(Game.Player.transform, false);
                CameraRig.Instance.SnapBehind();
            }

            if (ortakoy)
            {
                yield return Say(0.97f, "Ortaköy açılıyor");
                if (!load && !(GInput.Light && OrtakoyMap.GameMode)) OrtakoyMap.Activate(false);
                yield return StartCoroutine(UI.Video.FinishIntro(!online));
                if (!load) { if (HasFlag("-vcNoCine")) StartCoroutine(EnterOrtakoyLater()); else if (PhoneGuard.Weak) { Game.Player.Teleport(OrtakoyMap.SpawnPoint, OrtakoyMap.SpawnYaw); Game.LastSafePosition = OrtakoyMap.SpawnPoint; if (CameraRig.Instance != null) CameraRig.Instance.SnapBehind(); } else OrtakoyMap.PlayOpening(); }
            }
            if (story) StoryUI.Get.Fade(1f, 0f);
            Debug.Log("[Bootstrap] yükleme " + (Time.realtimeSinceStartup - loadStart).ToString("0.0") + " s");
            if (GInput.Mobile) yield return StartCoroutine(FirstFrames());
            if (UI.Video != null) yield return StartCoroutine(UI.Video.FinishIntro(!online));
            UI.Loading.SetProgress(1f, nomi ? "NOMI City hazır" : ortakoy ? "Ortaköy hazır" : "Los Angeles hazır");
            yield return new WaitForSecondsRealtime(0.3f);
            // loading is over: the clip stops and the game appears
            if (UI.Video != null) UI.Video.StopBackground();
            UI.Loading.Hide(); PhoneGuard.WorldOpen();
            UI.Hud.Show();
            if (story) StoryMode.I.WorldReady(load);
            if (!story) Game.Notify(nomi ? "NOMI City · Merkez   ·   park etmiş arabaların hepsine binebilirsin" : ortakoy ? "İpucu: kumpirciler meydanda  ·  iskeleden vapurla Los Angeles'a dönebilirsin" : "İpucu: Ocean Avenue'da sokak yarışı  ·  P ile fotoğraf modu", UITheme.Cyan);
            starting = false; Promo.PayWaiting();
            Debug.Log("[Bootstrap] Oyun başladı. Kayıt: " + load);
        }

        /// <summary>Phones: a new line on the loading screen, and a frame to show it.</summary>
        object Say(float p, string what) { PhoneGuard.At(what); UI.Loading.SetProgress(p, PhoneGuard.Mark(what)); return null; }
        /// <summary>Phones: the first pictures of the city are the slowest (every shader and mesh goes to the graphics chip). They are drawn behind the loading screen until it runs.</summary>
        IEnumerator FirstFrames()
        {
            float t0 = Time.realtimeSinceStartup, last = t0; int good = 0, n = 0;
            while (good < 6 && Time.realtimeSinceStartup - t0 < 20f)
            {
                if (n % 4 == 0) Say(0.98f, "Son hazırlık " + (n / 4 + 1)); n++; yield return null;
                float now = Time.realtimeSinceStartup; good = now - last < 0.25f ? good + 1 : 0; last = now;
            }
            Debug.Log("[Telefon] ilk resimler " + n + " adet, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s");
        }

        /// <summary>Fills the streets around the player so the city is alive from the very first second.</summary>
        void PopulateCity()
        {
            if (Game.Player == null) return;
            if (Npcs != null) Npcs.PopulateInitial();
            if (Traffic != null) Traffic.PopulateInitial();
            if (Animals != null) Animals.PopulateInitial();
            if (City != null && City.Built) City.SpawnIslandCars();
        }

        /// <summary>The mission beacon shares the spawn point, so step the player out of it.</summary>
        void SeparateSpawnFromMarker()
        {
            if (Game.Player == null || Missions == null || !Missions.HasStartMarker) return;
            Vector3 marker = Missions.StartMarker;
            Vector3 p = Game.Player.transform.position;
            Vector3 flat = new Vector3(p.x - marker.x, 0f, p.z - marker.z);
            if (flat.magnitude > 5.5f) return;
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.forward;
            Vector3 target = marker + flat.normalized * 7f;
            target.y = p.y + 0.2f;
            Game.Player.Teleport(target, 0f);
            Debug.Log("[Bootstrap] Spawn, görev işaretinden ayrıldı.");
        }

        /// <summary>Online: this device joined a game that is already in NOMI City.</summary>
        public static bool NomiNext;
        bool switching;
        /// <summary>Online, on the word of the panel: everybody changes the city, the session stays.</summary>
        public bool SwitchOnline(bool nomi)
        {
            if (switching || starting || bringing || Game == null || Game.Player == null || !Game.OnlineMode || nomi == NomiCity.On) return false;
            if (nomi && !NomiCity.Available) { Game.Notify("Oyun NOMI City'ye geçti ama bu cihazın belleği yetmiyor.", UITheme.Bad); return false; }
            StartCoroutine(SwitchRoutine(nomi)); return true;
        }
        IEnumerator SwitchRoutine(bool nomi)
        {
            switching = true; bool was = Game.InCutscene; Game.InCutscene = true; PlayerController pl = Game.Player; UI.CloseAllModals(); UI.Loading.Show("WeeK VII", (nomi ? "NOMI City'ye" : "Los Angeles'a") + " gidiliyor...", true); UI.Loading.SetProgress(0.1f, "Yola çıkılıyor");
            float hour = Game.DayNight != null ? Game.DayNight.TimeOfDay : 12f; if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave(); pl.ForceExitVehicle(); pl.RideWith = null; if (pl.FunSeat != null) pl.EndRide(pl.transform.position, 0f); Game.ClearWanted(); Waypoint.Clear();
            if (Npcs != null) Npcs.ClearAll(); if (Animals != null) Animals.ClearAll(); if (Traffic != null) Traffic.ClearAll(); yield return null;
            if (nomi) { UI.Loading.SetProgress(0.4f, "NOMI City yükleniyor"); yield return StartCoroutine(NomiCity.Enter()); if (Game.Player == null) { switching = false; yield break; } Spread(NomiCity.Spawn, NomiCity.SpawnYaw); CharacterSwitch.ForCity(true); yield return StartCoroutine(BuildWorldRoutine((p, l) => { }, false)); NomiCity.I.Ready(); if (Npcs != null && NetSession.I != null && NetSession.I.IsHost) Npcs.PopulateInitial(); }
            else { NomiCity.Exit(); yield return StartCoroutine(BuildWorldRoutine((p, l) => UI.Loading.SetProgress(p, l))); if (Game.Player == null) { switching = false; yield break; } Spread(Game.CityStart, 0f); CharacterSwitch.ForCity(false); PopulateCity(); }
            if (Game.DayNight != null) Game.DayNight.SetTime(hour); Game.InCutscene = was; switching = false; if (CameraRig.Instance != null) CameraRig.Instance.SnapBehind(); yield return new WaitForSecondsRealtime(0.4f); UI.Loading.SetProgress(1f, "Hazır"); UI.Loading.Hide(); Game.Notify(nomi ? "NOMI City  ·  online" : "Los Angeles  ·  online", UITheme.Violet); Debug.Log("[Online] sehir " + (nomi ? "NOMI" : "LA") + " yer " + Game.Player.transform.position);
        }
        /// <summary>Not all on the same stone.</summary>
        void Spread(Vector3 at, float yaw) { Vector2 q = UnityEngine.Random.insideUnitCircle * 2.2f; at += new Vector3(q.x, 0.1f, q.y); Game.Player.Teleport(at, yaw); Game.LastSafePosition = at; }

        /// <summary>A flight to another city: the same game goes on there. 0 Los Angeles, 2 Ortaköy, 3 NOMI City.</summary>
        public void TravelTo(int map, Vector3 at, float yaw)
        {
            if (starting || Game == null || Game.Player == null || Game.OnlineMode || StoryMode.On) { if (Game != null) Game.Notify("Şu an başka şehre uçamazsın.", UITheme.Amber); return; }
            GameSave s = Game.BuildSave(); s.map = map; s.playerX = at.x; s.playerY = at.y; s.playerZ = at.z; s.playerYaw = yaw; s.wanted = 0; if (!SaveSystem.Save(s)) { Game.Notify("Uçuş kaydedilemedi, uçak kalkmadı.", UITheme.Bad); return; }
            ReturnToMenu(); arrived = map; StartCoroutine(StartGameRoutine(true, false));
        }
        int arrived = -1;

        public void ReturnToMenu()
        {
            StopAllCoroutines();
            starting = switching = NomiNext = false; NomiCity.Exit();
            StoryMode.Stop();
            if (InteriorManager.I != null && InteriorManager.I.Inside) InteriorManager.I.ForceLeave();
            if (Races != null) Races.CancelRace(true);
            if (Photos != null) Photos.Close();
            if (Events != null) Events.ResetEvents();
            UI.CloseAllModals();
            if (Npcs != null) Npcs.ClearAll();
            if (Animals != null) Animals.ClearAll();
            if (Traffic != null) Traffic.ClearAll();
            if (Missions != null) Missions.ClearAllMarkers();
            if (Cine != null) Cine.ResetEffects();
            if (Game.Player != null)
            {
                Destroy(Game.Player.gameObject);
                Game.Player = null;
            }
            if (CameraRig.Instance != null) CameraRig.Instance.SetTarget(null, false);
            if (Game.OnlineMode && NetSession.I != null) NetSession.I.Leave();
            Game.OnlineMode = false;
            Game.SetPhase(GamePhase.Menu);
            ShowMenu();
        }

        void Update()
        {
            if (!ready || Game == null) return;
            if (NomiNext && !starting && !switching && Game.Player != null && Game.Phase == GamePhase.Playing) { NomiNext = false; if (Game.OnlineMode) SwitchOnline(true); }
            if (PostFX != null && Game.DayNight != null)
            {
                float n = Game.DayNight.NightAmount;
                if (Mathf.Abs(PostFX.night - n) > 0.01f) PostFX.SetNight(n);
            }
        }
    }
}
