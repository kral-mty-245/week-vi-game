using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public enum GamePhase { Boot, Menu, Loading, Playing, Paused, Cutscene, Dead, Ended }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        public GamePhase Phase = GamePhase.Boot;
        public string ProfileName = "Leo";
        public float Money = 5000f;
        public int Xp;
        public int Level = 1;
        public int Health = 100;
        public int Armor;
        public int Wanted;
        public bool PhoneOpen;
        /// <summary>Sitting at a WeeKOS computer (full screen OS, all game hotkeys off).</summary>
        public bool PcOpen;
        /// <summary>Online management panel (AdminPanel) is open.</summary>
        public bool AdminOpen;
        public bool ShopOpen;
        public bool ChatOpen;   // online chat panel
        /// <summary>Started from the menu's ONLINE lobby: chat / voice / other players; the story save is not touched.</summary>
        public bool OnlineMode;
        public bool MapOpen;
        public bool ChoiceOpen;
        /// <summary>The ALT character-switch panel or its sky transition is up.</summary>
        public bool SwitchOpen;
        public bool PhotoModeOpen;
        public bool RaceLock;
        public bool InCutscene;
        public bool InMenu;
        public bool GodMode;
        public Vector3 LastSafePosition = new Vector3(30, 0.2f, 9);
        public float PlayTime;
        public int TotalKills;
        public int TotalMissions;
        public float TotalDistance;
        /// <summary>7.11: the day of this game; it goes up at midnight and after a night's sleep.</summary>
        public int Day = 1;

        public UIManager UI;
        public PlayerController Player;
        public CityGenerator City;
        public MissionSystem Missions;
        public EconomySystem Economy;
        public CareerSystem Careers;
        public DayNightCycle DayNight;
        public WeatherSystem Weather;
        public NpcManager Npcs;
        public TrafficSystem Traffic;
        public CutsceneDirector Cine;
        public PostFXController PostFX;
        public StreetRaceSystem Races;
        public CityEvents Events;
        public PhotoMode Photos;

        public event Action OnMoneyChanged;
        public event Action OnStatsChanged;
        public event Action<int> OnWantedChanged;
        public event Action<string> OnNotification;

        private float wantedDecayTimer;
        private float autosaveTimer;
        private bool cursorLocked;
        private float lastHudUpdate;

        /// <summary>Time.time at which police units start arriving after a crime.</summary>
        public float PoliceEta;
        public bool PoliceDispatched { get { return Wanted > 0 && Time.time >= PoliceEta; } }

        public bool InVehicle { get { return Player != null && Player.CurrentVehicle != null; } }
        public bool CanControl
        {
            get
            {
                return Phase == GamePhase.Playing && !OverlayDialog.IsOpen && !PhoneOpen && !ShopOpen && !MapOpen && !ChoiceOpen && !SwitchOpen && !ChatOpen && !PcOpen && !AdminOpen && !AdminPanel.Frozen && !InCutscene && !InMenu && !PhotoModeOpen && !RaceLock;
            }
        }
        public bool IsModalOpen { get { return OverlayDialog.IsOpen || SwitchOpen || PhoneOpen || ShopOpen || MapOpen || ChoiceOpen || ChatOpen || PcOpen || AdminOpen; } }
        public HudUI Hud { get { return UI != null ? UI.Hud : null; } }
        public PhoneUI Phone { get { return UI != null ? UI.Phone : null; } }
        public ShopUI Shop { get { return UI != null ? UI.Shop : null; } }
        public PauseUI PauseScreen { get { return UI != null ? UI.Pause : null; } }
        public MapUI MapScreen { get { return UI != null ? UI.Map : null; } }
        public CutsceneUI CineUI { get { return UI != null ? UI.Cine : null; } }
        public LoadingScreen Loading { get { return UI != null ? UI.Loading : null; } }

        void Awake()
        {
            I = this;
            if (!GInput.Light) Application.targetFrameRate = 120;   // phones: DeviceProfile picks the frame rate per tier
            QualitySettings.vSyncCount = GInput.Light ? 0 : 1;
            if (!Hidden) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } else Application.runInBackground = true;
            GodMode = false;
        }

        void Start()
        {
            if (UI == null) UI = FindAnyObjectByType<UIManager>();
            if (UI != null)
            {
                UI.Cine.OnIntroFinished += OnIntroFinished;
            }
        }

        void Update()
        {
            if (Hidden) AudioListener.volume = 0f;
            PadSupport.Ensure();
            WheelSupport.Ensure();
            StreetEvents.Ensure();
            if (Phase == GamePhase.Playing) SocialFeed.Tick();
            VehicleJobs.Ensure();
            Business.Ensure();
            Tutorial.Ensure();
            BreakableProp.Tick();
            if (Phase == GamePhase.Playing)
            {
                PlayTime += Time.deltaTime;
                UpdateWanted();
                UpdateRegen(Time.deltaTime);
                autosaveTimer += Time.deltaTime;
                if (autosaveTimer > 75f && !IsModalOpen)
                {
                    autosaveTimer = 0;
                    SaveGame(false);
                }
                if (Hud != null)
                {
                    lastHudUpdate += Time.deltaTime;
                    if (lastHudUpdate > 0.08f) { lastHudUpdate = 0; Hud.Tick(); }
                }
            }

            HandleGlobalKeys();
            EnsureMusic();
            KeepGround();
        }

        // ------------------------------------------------------------------ 7.11: nothing is lost when the game is closed
        void OnApplicationQuit() { if (AutoSaveNow()) Debug.Log("[Save] kapanirken kaydedildi"); }
        void OnApplicationPause(bool away) { if (away && GInput.Mobile && AutoSaveNow()) Debug.Log("[Save] arka plana gecerken kaydedildi"); }
        bool AutoSaveNow() { autosaveTimer = 0f; return SaveGame(false); }

        /// <summary>The last place with ground under the feet: a save made in the air or on the sea opens there.</summary>
        Vector3 groundAt; float groundTimer; bool groundOk;
        void KeepGround()
        {
            if (Phase != GamePhase.Playing || Player == null) return; groundTimer -= Time.unscaledDeltaTime; if (groundTimer > 0f) return; groundTimer = 1f;
            Vector3 p = Player.transform.position; RaycastHit h; groundOk = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out h, 5f, ~((1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer) | (1 << 2)), QueryTriggerInteraction.Ignore) || InteriorManager.I != null && InteriorManager.I.Inside;
            if (groundOk && !(InteriorManager.I != null && InteriorManager.I.Inside)) groundAt = p;
        }

        /// <summary>
        /// Menu: synth menu music. Playing: the car radio (off until the player picks a station; it then follows them
        /// into every vehicle), or - riding along in a friend's car online - the driver's station.
        /// </summary>
        void EnsureMusic()
        {
            AudioManager a = AudioManager.I;
            if (a == null) return;
            if (Phase == GamePhase.Menu) { a.PlayMenuMusic(); return; }
            if (Phase == GamePhase.Playing)
            {
                int want = -1;
                if (InVehicle && !a.RadioMuted) want = a.LastStation;
                else if (Player != null && Player.RideWith != null) want = Player.RideWith.RadioStation;
                a.SetRadio(want);
            }
            else if (Phase == GamePhase.Dead) a.SetRadio(-1);
        }

        void HandleGlobalKeys()
        {
            if (GInput.GetKeyDown(KeyCode.F11))
            {
                Screen.fullScreen = !Screen.fullScreen;
                GameSettings.Fullscreen = Screen.fullScreen;
            }
            if (Phase == GamePhase.Dead || Phase == GamePhase.Boot) return;
            // at the computer every key belongs to WeeKOS (typing must not save, open the map, the phone...)
            if (PcOpen)
            {
                if (GInput.GetKeyDown(KeyCode.Escape)) { if (WeeKPlay.Seated) WeeKPlay.I.Escape(); else if (WeeKOS.I != null) WeeKOS.I.Escape(); }
                return;
            }
            if (GInput.GetKeyDown(KeyCode.F5) && Phase == GamePhase.Playing) SaveGame(true);
            if (GInput.GetKeyDown(KeyCode.F9) && !FilmSet.Active && Phase == GamePhase.Playing && !IsModalOpen && !InCutscene) AskLoad();

            if (GInput.GetKeyDown(KeyCode.Escape) && (Application.isFocused || WheelQa.On))
            {
                if (GraphicsMenu.IsOpen) return;   // the graphics menu closes itself
                if (InCutscene)
                {
                    if (Cine != null) Cine.RequestSkip();
                    StoryMode.RequestSkip();
                    return;
                }
                if (PhotoModeOpen) { if (Photos != null) Photos.Close(); return; }
                if (SwitchOpen) { CharacterSwitch.CloseFromEscape(); return; }
                if (ChoiceOpen) { if (InteriorManager.I != null) InteriorManager.I.CloseChoice(); return; }
                if (DirectorPanel.IsOpen) { DirectorPanel.Ensure().Close(); return; }
                if (AdminOpen) { AdminPanel.Ensure().Close(); return; }
                if (ChatOpen) { if (ChatUI.I != null) ChatUI.I.Close(); else CloseModal(); return; }
                if (PhoneOpen) { Phone.Close(); return; }
                if (ShopOpen) { Shop.Close(); return; }
                if (MapOpen) { MapScreen.Close(); return; }
                if (Phase == GamePhase.Playing || Phase == GamePhase.Paused) TogglePause();
            }

            if (GInput.GetKeyDown(KeyCode.P) && Phase == GamePhase.Playing && !InCutscene && !IsModalOpen && Photos != null)
            {
                Photos.Toggle();
                return;
            }
            if (PlaceBox.Open) return;   // a name is being typed
            if (GInput.GetKeyDown(KeyCode.F8)) { DirectorPanel.TryToggle(); return; }
            bool ctrl = GInput.GetKey(KeyCode.LeftControl) || GInput.GetKey(KeyCode.RightControl);
            if (((ctrl && GInput.GetKeyDown(KeyCode.O) && !(GInput.GetKey(KeyCode.A) && GInput.GetKey(KeyCode.Q))) || GInput.PhoneDown() || !ChatOpen && !GInput.Mobile && GInput.GetMouseButtonDown(2)) && Phase == GamePhase.Playing && !AdminOpen)
            {
                if (ChoiceOpen) { }
                else if (PhoneOpen) Phone.Close();
                else if (IsModalOpen) { Shop.Close(); MapScreen.Close(); }
                else Phone.Open();
            }
            // online management panel: hold Ctrl + A + Q + O (online only)
            bool ctrlHeld = GInput.GetKey(KeyCode.LeftControl) || GInput.GetKey(KeyCode.RightControl);
            if (AdminOpen && GInput.GetKeyDown(KeyCode.Escape)) { AdminPanel.Ensure().Close(); return; }
            if (ctrlHeld && Phase == GamePhase.Playing && GInput.GetKey(KeyCode.A) && GInput.GetKey(KeyCode.Q) && GInput.GetKey(KeyCode.O)
                && (GInput.GetKeyDown(KeyCode.A) || GInput.GetKeyDown(KeyCode.Q) || GInput.GetKeyDown(KeyCode.O)) && !ChatOpen)
            {
                if (OnlineMode && AdminAccess.IsMe) { if (PhoneOpen) Phone.Close(); AdminPanel.Ensure().Toggle(); }
                return;
            }
            // secret cheat screen on PC: hold Ctrl + Ö + M
            if (ctrlHeld && Phase == GamePhase.Playing && GInput.GetKey(KeyCode.M) && GInput.KeyOe()
                && (GInput.GetKeyDown(KeyCode.M) || GInput.KeyOeDown()) && !ChatOpen && !ChoiceOpen && !AdminOpen)
            {
                if (Cheats.Blocked) { Notify(Cheats.BlockedWhy, UITheme.Muted); return; }
                if (MapOpen) MapScreen.Close();
                if (ShopOpen) Shop.Close();
                Phone.OpenCheats();
                return;
            }
            if (GInput.GetKeyDown(KeyCode.M) && !ctrlHeld && Phase == GamePhase.Playing && !PlaceBox.Open)
            {
                if (MapOpen) MapScreen.Close();
                else if (!IsModalOpen) MapScreen.Open();
            }
        }

        public void SetPhase(GamePhase p)
        {
            Phase = p;
            if (p == GamePhase.Menu) InMenu = true;
            else InMenu = false;
            if (p == GamePhase.Playing) { Time.timeScale = IsModalOpen ? 0f : 1f; }
            else if (p == GamePhase.Paused || p == GamePhase.Dead || p == GamePhase.Ended) Time.timeScale = 0f;
            else if (p == GamePhase.Cutscene) Time.timeScale = 1f;
            UpdateCursor();
        }

        static int hidden = -1;
        /// <summary>QA (-vcGizli): the test runs where nobody sees it: no sound, and the mouse of the user is left alone.</summary>
        public static bool Hidden { get { if (hidden < 0) hidden = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcGizli") >= 0 ? 1 : 0; return hidden == 1; } }

        public void UpdateCursor()
        {
            if (Hidden) return;
            bool shouldLock = Phase == GamePhase.Playing && !IsModalOpen && !InCutscene && !InMenu;
            if (shouldLock && !cursorLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                cursorLocked = true;
            }
            else if (!shouldLock && cursorLocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                cursorLocked = false;
            }
            else if (!shouldLock)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void OpenModal(string kind)
        {
            if (kind == "phone") PhoneOpen = true;
            if (kind == "shop") ShopOpen = true;
            if (kind == "map") MapOpen = true;
            if (kind == "choice") ChoiceOpen = true;
            if (kind == "chat") ChatOpen = true;
            if (kind == "pc") PcOpen = true;
            if (kind == "admin") AdminOpen = true;
            Time.timeScale = 0f;
            UpdateCursor();
        }

        public void CloseModal()
        {
            PhoneOpen = false;
            ShopOpen = false;
            ChoiceOpen = false;
            MapOpen = false;
            ChatOpen = false;
            PcOpen = false;
            AdminOpen = false;
            if (Phase == GamePhase.Playing) Time.timeScale = 1f;
            UpdateCursor();
        }

        public void TogglePause()
        {
            if (Phase == GamePhase.Playing) PauseGame();
            else if (Phase == GamePhase.Paused) ResumeGame();
        }

        public void PauseGame()
        {
            if (Phase != GamePhase.Playing) return;
            SetPhase(GamePhase.Paused); PhoneGuard.Tidy();
            if (PauseScreen != null) PauseScreen.Show();
        }

        public void ResumeGame()
        {
            if (PauseScreen != null) PauseScreen.Hide();
            SetPhase(GamePhase.Playing);
        }

        public void AddMoney(float amount, bool sound = true)
        {
            Money += amount;
            if (Money < 0) Money = 0;
            if (sound && amount > 0 && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f);
            if (OnMoneyChanged != null) OnMoneyChanged();
            if (Hud != null) Hud.PulseMoney(amount > 0);
        }

        public bool SpendMoney(float amount)
        {
            if (Money < amount) { Notify("Yetersiz para. Gerekli: " + UIFactory.Money(amount), UITheme.Bad); return false; }
            Money -= amount;
            if (OnMoneyChanged != null) OnMoneyChanged();
            if (Hud != null) Hud.PulseMoney(false);
            return true;
        }

        public void AddXp(int amount)
        {
            Xp += amount;
            int need = XpForNextLevel(Level);
            while (Xp >= need)
            {
                Xp -= need;
                Level++;
                Notify("Seviye atladın! Seviye " + Level, UITheme.Cyan);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.65f);
                need = XpForNextLevel(Level);
            }
            if (OnStatsChanged != null) OnStatsChanged();
        }

        /// <summary>7.11, online: the common level.</summary>
        public void SetLevel(int level, int xp) { if (Level == level && Xp == xp) return; if (level > Level) Notify("Seviye atladınız! Seviye " + level, UITheme.Cyan); Level = level; Xp = xp; if (OnStatsChanged != null) OnStatsChanged(); }

        public int XpForNextLevel(int level)
        {
            return 500 + (level - 1) * 350;
        }

        public void SetWanted(int stars, bool report = true)
        {
            int old = Wanted;
            if (Calm.On) stars = Mathf.Min(stars, 1);
            if (Cheats.NeverWanted || OnlineFun.NoHarm) stars = 0;   // robberies, missions and the police themselves all come through here
            stars = NetSession.Stars(Mathf.Clamp(stars, 0, 5));   // 7.11, online: the stars are common
            Wanted = Mathf.Clamp(stars, 0, Calm.On ? 1 : 5);
            wantedDecayTimer = 0f;
            if (Wanted <= 0) heat = 0f;
            else if (heat < HeatForStar[Wanted]) heat = HeatForStar[Wanted];
            // the police do not appear instantly: someone has to call them and they have to drive over
            if (old == 0 && Wanted > 0)
            {
                PoliceEta = Time.time + Mathf.Lerp(20f, 8f, (Wanted - 1) / 4f);
                if (report) Notify("Biri polisi aradı...", UITheme.Amber);
            }
            if (old != Wanted)
            {
                if (OnWantedChanged != null) OnWantedChanged(Wanted);
                if (Hud != null) Hud.RefreshWanted();
                if (Wanted > old && report) Notify("ARANIYORSUN  " + UIFactory.Stars(Wanted), UITheme.Bad);
                if (Npcs != null) Npcs.OnWantedChanged(Wanted);
            }
        }

        /// <summary>The hunt goes on: the stars do not fade now.</summary>
        public void KeepWanted() { wantedDecayTimer = 0f; }
        public void ClearWanted()
        {
            heat = 0f;
            SetWanted(0, false);
        }

        // "Heat" accumulates with every crime; the star level follows it, so repeated crimes climb to 3-5 stars
        // instead of being capped at the severity of a single offence.
        private float heat;
        // slower climb (player feedback): one murder = 1 star, about three = 2 stars, a real rampage for 4-5
        static readonly float[] HeatForStar = { 0f, 1f, 55f, 120f, 200f, 290f };

        static int StarsForHeat(float h)
        {
            int s = 0;
            for (int i = 1; i < HeatForStar.Length; i++) if (h >= HeatForStar[i]) s = i;
            return s;
        }

        /// <summary>Adds crime heat directly (police kills, shooting at cruisers, ...).</summary>
        public void AddHeat(float amount, string reason = null)
        {
            if (Phase != GamePhase.Playing || Cheats.NeverWanted) return;
            heat = Mathf.Min(heat + amount * 0.55f, HeatForStar[5] + 40f);   // stars fill slower (4.3.1)
            wantedDecayTimer = 0f;
            int want = StarsForHeat(heat);
            if (Wanted < want) SetWanted(want, true);   // once: calm mode and online rounds keep the stars down, a loop never ended there
            if (!string.IsNullOrEmpty(reason)) Notify(reason, UITheme.Bad);
        }

        // ---- GTA-style wanted level: the stars only fade while no cop can see you ("search" mode, stars blink);
        // staying out of sight long enough clears them all at once.
        public bool PoliceSearching { get; private set; }
        /// <summary>A cop, cruiser or helicopter has the player in sight right now (checked a few times a second).</summary>
        public bool PoliceSeesPlayer { get { return Wanted > 0 && policeSeesPlayer && Time.time >= PoliceEta; } }
        public bool PoliceCanSeeNow() { return PoliceCanSeePlayer(); }
        public float SearchProgress { get { return PoliceSearching ? Mathf.Clamp01(wantedDecayTimer / SearchTime) : 0f; } }
        float SearchTime { get { return 9f + Wanted * 4f; } }
        float disguisedTill;
        /// <summary>7.7: other clothes put on while nobody saw it: most of the search is over and they must come closer to know the player.</summary>
        public void Disguised() { if (Wanted <= 0) return; disguisedTill = Time.time + 45f; wantedDecayTimer = Mathf.Max(wantedDecayTimer, SearchTime * 0.6f); }
        private float seenCheckTimer;
        private bool policeSeesPlayer;

        void UpdateWanted()
        {
            if (Wanted <= 0) { PoliceSearching = false; return; }
            float dt = Time.deltaTime;
            seenCheckTimer -= dt;
            if (seenCheckTimer <= 0f) { seenCheckTimer = 0.35f; policeSeesPlayer = PoliceCanSeePlayer(); }

            if (Time.time < PoliceEta || policeSeesPlayer)
            {
                // en route or in sight: the chase is on
                PoliceSearching = false;
                wantedDecayTimer = 0f; if (policeSeesPlayer && Time.time >= PoliceEta) NetSession.SeenByPolice();
            }
            else
            {
                PoliceSearching = true;
                wantedDecayTimer += dt;
                if (wantedDecayTimer > SearchTime)
                {
                    wantedDecayTimer = 0f;
                    PoliceSearching = false;
                    bool mine = NetSession.MyStars > 0; ClearWanted();
                    if (Wanted > 0) { if (mine) Notify("Sen izini kaybettirdin. Arkadaşların hâlâ aranıyor.", UITheme.Amber); return; }
                    Notify("Polisi atlattın!", UITheme.Good);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.5f);
                    return;
                }
            }
            if (Npcs != null) Npcs.TickPolice(Wanted);
            if (Traffic != null) Traffic.TickPolice(Wanted);
            UpdateArrest(dt);
        }

        /// <summary>Any cop car, cop on foot or helicopter with a clear line of sight to the player.</summary>
        bool PoliceCanSeePlayer()
        {
            if (Player == null) return false;
            Vector3 eye = Player.transform.position + Vector3.up * 1.4f;
            float range = 55f + Wanted * 22f; if (Time.time < disguisedTill) range *= 0.4f;
            int mask = ~((1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));
            List<Blip> blips = MapBlips.Gather();
            for (int i = 0; i < blips.Count; i++)
            {
                Blip b = blips[i];
                if (b.kind != BlipKind.Police && b.kind != BlipKind.PoliceOnFoot && b.kind != BlipKind.Heli) continue;
                float d = Vector3.Distance(b.pos, eye);
                if (b.kind == BlipKind.Heli) { if (d < 170f) return true; continue; }   // the spotlight sees over rooftops
                if (d > range) continue;
                if (d < 12f) return true;
                Vector3 from = b.pos + Vector3.up * 1.5f;
                RaycastHit hit;
                if (!Physics.Linecast(from, eye, out hit, mask, QueryTriggerInteraction.Ignore)) return true;
                if (hit.distance > Vector3.Distance(from, eye) - 1.2f) return true;   // it only hit the player
                if (hit.collider != null && hit.collider.GetComponentInParent<PlayerController>() != null) return true;
            }
            return false;
        }

        // ---- BUSTED: standing still next to a cop at 1-3 stars gets you arrested
        public bool LastDeathWasArrest { get; private set; }
        private float arrestTimer;
        private Vector3 arrestLastPos;

        void UpdateArrest(float dt)
        {
            if (Player == null || InVehicle || Wanted > 3 || Npcs == null || Time.time < PoliceEta) { arrestTimer = 0f; return; }
            Vector3 p = Player.transform.position;
            float speed = dt > 0f ? Vector3.Distance(p, arrestLastPos) / dt : 0f;
            arrestLastPos = p;
            bool copClose = false;
            for (int i = 0; i < Npcs.police.Count; i++)
            {
                Pedestrian c = Npcs.police[i];
                if (c != null && !c.IsDead && (c.transform.position - p).sqrMagnitude < 2.3f * 2.3f) { copClose = true; break; }
            }
            bool fighting = Player.IsAiming || GInput.GetMouseButton(0);
            if (Justice.PlayerLocked && copClose) arrestTimer += dt * 3f;   // tasered next to a cop: cuffed quickly
            else if (copClose && speed < 1.6f && !fighting) arrestTimer += dt;
            else arrestTimer = Mathf.Max(0f, arrestTimer - dt * 2f);
            if (arrestTimer > 1.7f) Arrest();
        }

        public void Arrest()
        {
            if (Phase == GamePhase.Dead) return;
            if (StoryMode.InMission) { arrestTimer = 0f; StoryMode.Busted(); return; }
            // 4.11: no "busted" screen any more: cuffs, the police car, the station (and a cell for repeat offenders)
            if (Justice.I != null && !OnlineMode) { arrestTimer = 0f; Justice.I.BeginArrest(Justice.I.ShouldJail(Wanted)); return; }
            arrestTimer = 0f;
            LastDeathWasArrest = true;
            SetPhase(GamePhase.Dead);
            ClearWanted();
            if (UI != null && UI.Death != null) UI.Death.Show(true);
            if (Hud != null) Hud.SetPrompt("");
            if (AudioManager.I != null) AudioManager.I.StopMusic(0.5f);
        }

        // ---- health slowly comes back to 50 % when out of danger (GTA V / VI)
        private float lastHurtTime = -99f;
        private float regenAcc;

        void UpdateRegen(float dt)
        {
            if (Health <= 0 || Health >= 50 || Time.time - lastHurtTime < 6f) { regenAcc = 0f; return; }
            regenAcc += dt * 3f;   // ~3 HP per second
            if (regenAcc >= 1f)
            {
                int add = Mathf.FloorToInt(regenAcc);
                regenAcc -= add;
                Health = Mathf.Min(50, Health + add);
                if (OnStatsChanged != null) OnStatsChanged();
            }
        }

        /// <summary>Diagnostic log with a short call stack; only active when the game is started with -vcTrace.</summary>
        static void TraceLog(string message)
        {
            if (!traceEnabled.HasValue) traceEnabled = Array.IndexOf(Environment.GetCommandLineArgs(), "-vcTrace") >= 0;
            if (!traceEnabled.Value) return;
            string st = new System.Diagnostics.StackTrace(2, false).ToString().Replace('\n', ' ');
            Debug.Log(message + "  <-  " + (st.Length > 240 ? st.Substring(0, 240) : st));
        }
        private static bool? traceEnabled;

        public void ReportCrime(int stars, string reason = null)
        {
            if (Phase != GamePhase.Playing || Cheats.NeverWanted || OnlineFun.NoHarm) return;   // 7.7: a game between friends has no police
            TraceLog("[Crime] stars=" + stars + " reason=" + reason + " wanted=" + Wanted);
            Justice.AddProfile(stars >= 2 ? -4f : -1.5f, null);
            if (stars >= 2 && UnityEngine.Random.value < 0.5f) SocialFeed.AboutPlayer("Şu an sokakta olay var! " + (string.IsNullOrEmpty(reason) ? "Biri ortalığı karıştırdı" : reason) + " #vicecity");
            // severity 1 = petty (heat 14), 2 = serious (heat 30): a second serious crime while wanted reaches 3 stars
            AddHeat(stars >= 2 ? 22f : 9f, reason);
        }

        public void DamagePlayer(float amount, string source = null)
        {
            if (GodMode || OnlineFun.NoHarm || NetSession.NoDamage || NetSession.Watching || Phase != GamePhase.Playing) return;
            amount *= Feel.HurtMul; Feel.Buzz(amount > 20f ? 120 : 45);
            TraceLog("[Damage] " + amount + " src=" + source + " hp=" + Health);
            PadSupport.Rumble(Mathf.Clamp01(amount / 40f) + 0.2f, 0.3f, 0.18f);
            LastDamageSource = source;
            lastHurtTime = Time.time;
            if (InVehicle && Player != null && Player.CurrentVehicle != null)
            {
                Player.CurrentVehicle.TakeDamage(amount * 0.55f);
                amount *= 0.25f;
            }
            if (Armor > 0)
            {
                int absorbed = Mathf.Min(Armor, Mathf.RoundToInt(amount * 0.62f));
                Armor -= absorbed;
                amount -= absorbed;
            }
            Health -= Mathf.Max(0, Mathf.RoundToInt(amount));
            if (Hud != null) Hud.FlashDamage();
            if (Cine != null) Cine.Shake(0.35f);
            if (Health <= 0)
            {
                Health = 0;
                Die();
            }
            if (OnStatsChanged != null) OnStatsChanged();
        }

        public void HealPlayer(int amount, bool armor = false)
        {
            if (armor) Armor = Mathf.Clamp(Armor + amount, 0, 100);
            else Health = Mathf.Clamp(Health + amount, 0, 100);
            if (OnStatsChanged != null) OnStatsChanged();
        }

        public string LastDamageSource;

        /// <summary>One short line for the death screen: why the player died.</summary>
        public string DeathReason
        {
            get
            {
                if (LastDeathWasArrest) return "Polis seni yakaladı";
                switch (LastDamageSource)
                {
                    case "patlama": return "Patlamada öldün";
                    case "polis": return "Polis seni vurdu";
                    case "silah": return "Vuruldun";
                    case "heli": return "Polis helikopteri seni vurdu";
                    case "kaza": return "Trafik kazası";
                    case null: case "": return "Öldün";
                }
                return LastDamageSource + " seni öldürdü";
            }
        }

        public void Die()
        {
            if (Phase == GamePhase.Dead) return;
            // the player goes limp too
            if (Player != null && !InVehicle && Player.Avatar != null)
            {
                CharacterController pcc = Player.GetComponent<CharacterController>();
                Vector3 v = pcc != null ? pcc.velocity : Vector3.zero;
                Ragdoll.Of(Player.Avatar).Activate(v + Vector3.up * 0.5f, Player.transform.right * UnityEngine.Random.Range(-2.5f, 2.5f));
            }
            LastDeathWasArrest = false;
            SetPhase(GamePhase.Dead);
            ClearWanted();   // also resets the crime heat and sends the police home
            if (UI != null && UI.Death != null) UI.Death.Show(false);
            if (Hud != null) { Hud.SetPrompt(""); if (!InVehicle) Hud.SetVehicleMode(false); }
            if (AudioManager.I != null) AudioManager.I.StopMusic(0.5f);
        }

        /// <summary>The start point of the city this game is in: nobody is ever sent to another city.</summary>
        public Vector3 CityStart { get { return NomiCity.On ? NomiCity.Spawn : OrtakoyMap.GameMode || OrtakoyMap.PlayerInside ? OrtakoyMap.SpawnPoint : City != null ? City.SpawnPoint : LastSafePosition; } }
        public static string CityName { get { return NomiCity.On ? "NOMI City" : OrtakoyMap.GameMode || OrtakoyMap.PlayerInside ? "Ortaköy" : "Los Angeles"; } }

        public void Respawn()
        {
            Health = 100;
            Armor = 0;
            ClearWanted();
            if (!StoryMode.InMission) Money = NetSession.Common ? Mathf.Max(0f, Money - Mathf.Min(500f, Mathf.Floor(Money * 0.1f))) : Mathf.Floor(Money * 0.9f);   // the common purse is not emptied by one unlucky friend
            Vector3 pos = CityStart;
            if (!LastDeathWasArrest && !NomiCity.On && !OrtakoyMap.GameMode && CityGenerator.HospitalDoor != Vector3.zero) pos = CityGenerator.HospitalDoor;
            if (Player != null && Player.Avatar != null) { Ragdoll rd = Player.Avatar.GetComponent<Ragdoll>(); if (rd != null && rd.Active) rd.Deactivate(Player.transform); }
            LastDamageSource = null;
            // the player may have died inside a car: get out first, otherwise the car drags them back
            if (Player != null) { Player.ForceExitVehicle(); Player.Teleport(pos, 0f); }
            if (Hud != null) Hud.SetVehicleMode(false);
            if (UI != null && UI.Death != null) UI.Death.Hide();
            if (Cine != null) Cine.ResetEffects();
            SetPhase(GamePhase.Playing);
            if (Missions != null) Missions.OnPlayerRespawn();
            Notify(LastDeathWasArrest ? "Kefaletle serbest bırakıldın. Polisten uzak dur." : CityName + " seni geri aldı. Biraz daha dikkatli ol.", UITheme.Amber);
            lastHurtTime = -99f;
            if (OnStatsChanged != null) OnStatsChanged();
        }

        /// <summary>A help tip shown once per profile (4.14 top-left tip box). Keys in [..] are highlighted. Null text = skip on that platform.</summary>
        public void TipOnce(string id, string pcText, string mobileText = null)
        {
            string text = GInput.Mobile ? mobileText : pcText;
            if (string.IsNullOrEmpty(text) || PlayerPrefs.GetInt("vc_tip_" + id, 0) == 1) return;
            PlayerPrefs.SetInt("vc_tip_" + id, 1);
            Notify(text);
        }

        /// <summary>Shown even when the notifications are switched off: something the player has to know.</summary>
        public void NotifyMust(string text, Color color) { if (Hud != null) Hud.Notify(text, color); if (OnNotification != null) OnNotification(text); }

        public void Notify(string text, Color color = default(Color))
        {
            if (color == default(Color)) color = UITheme.White;
            if (Hud != null && GameSettings.Notifications) Hud.Notify(text, color);
            if (OnNotification != null) OnNotification(text);
        }

        public void SafePosition(Vector3 pos)
        {
            if (pos.y > -2f && !(InteriorManager.I != null && InteriorManager.I.Inside)) LastSafePosition = pos;
        }

        public void OnNpcKilled(Pedestrian npc)
        {
            TotalKills++;
            if (StoryMode.InMission && npc != null && (npc.hostile || npc.isPolice)) return;   // the mission keeps the score
            if (npc != null && !npc.isPolice)
            {
                if (npc.homeGang) AddMoney(60f, false);   // gang-war loot, the police do not care
                else if (npc.hostile) { AddMoney(40f, false); ReportCrime(1, null); }
                else ReportCrime(2, "Sivil birini öldürdün!");
            }
            else if (npc != null && npc.isPolice)
            {
                AddHeat(40f, "Bir polis memurunu vurdun!");
                Justice.AddProfile(-10f, null);
            }
            if (Missions != null) Missions.OnKill(npc);
        }

        /// <summary>Somebody inside a car (or on a bike) was shot by the player.</summary>
        public void OnCrewKilled(bool police, bool atWheel)
        {
            TotalKills++;
            if (StoryMode.InMission) return;
            if (police) { AddHeat(40f, "Bir polis memurunu vurdun!"); Justice.AddProfile(-10f, null); }
            else ReportCrime(2, "Sivil birini öldürdün!");
            if (atWheel) Notify("Sürücü vuruldu: araç kontrolden çıktı!", UITheme.Amber);
        }

        public void OnVehicleStolen(Vehicle v)
        {
            if (v != null) v.claimed = true;   // taking a vehicle does not bring the police any more
        }

        public void StartNewGame()
        {
            ProfileName = string.IsNullOrEmpty(GameSettings.ProfileName) ? "Leo" : GameSettings.ProfileName;
            Money = 5000f;
            Xp = 0; Level = 1; Health = 100; Armor = 0; Wanted = 0;
            TotalKills = 0; TotalMissions = 0; PlayTime = 0;
            if (Economy != null) Economy.Restore(0f, 0f, null, null); if (Careers != null) Careers.Restore(null); if (Phone != null) Phone.Fresh(); Garage.Read(null);   // 7.7: nothing of the game before stays
            Justice.ResetProfile();   // 4.15: a new game starts NORMAL, the old game's personality no longer carries over
            if (ServiceShops.I != null) { ServiceShops.I.HairStyle = 0; ServiceShops.I.HairColor = 0; }
            PlayerPrefs.SetString("vc_profile", ProfileName);
            PlayerPrefs.Save();
        }

        public void OnWorldReady(bool loadedFromSave)
        {
            if (Player == null && City != null)
            {
                Vector3 spawn = loadedFromSave ? LastSafePosition : CityStart;
                Player = PlayerController.Create(spawn, 0f);
            }
            SetPhase(GamePhase.Playing);
            if (Hud != null) Hud.Show();
            if (StoryMode.On) { UpdateCursor(); return; }   // 6.0: the story starts (or goes on) by itself
            if (loadedFromSave)
            {
                if (Missions != null) Missions.ResumeFromSave();
                Notify(CityName + "'" + (NomiCity.On ? "ye" : OrtakoyMap.GameMode ? "e" : "a") + " geri döndün, " + ProfileName + ".", UITheme.Cyan);
            }
            else if (OnlineMode)
            {
                // online: free roam, everyone starts in their own Sahil Apartmanı flat (same money / health, no stars)
                HomeManager home = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.Home : null;
                if (home != null && home.EntrancePos != Vector3.zero) home.StartOnline(NetSession.I != null ? NetSession.I.MyFlat : 4);
                Notify("ONLINE  ·  " + (NetSession.I != null ? NetSession.I.PlayerCount : 1) + " oyuncu  ·  T / SOHBET ile konuş", UITheme.Good);
            }
            else
            {
                if (Missions != null) Missions.BeginCampaign();
                // a new game starts in bed at home; the old street cutscene is the fallback (and the QA path)
                HomeManager home = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.Home : null;
                if (home == null || !home.StartInBed()) { if (Cine != null) Cine.PlayIntro(); }
            }
            UpdateCursor();
        }

        public void OnIntroFinished()
        {
            InCutscene = false;
            SetPhase(GamePhase.Playing);
            if (Missions != null && !Missions.Active && !StoryMode.On) Missions.BeginCampaign();
            UpdateCursor();
        }

        /// <summary>Mission index for a save: by id when present, else the pre-3.5 index mapped through the old story order.</summary>
        public static int ResolveMissionIndex(GameSave s)
        {
            if (!string.IsNullOrEmpty(s.missionId))
            {
                if (s.missionId == "done") return GameData.Missions.Count;
                int i = GameData.MissionIndex(s.missionId);
                if (i >= 0) return i;
            }
            string[] old = GameData.LegacyMissionOrder;
            if (s.missionIndex >= 0 && s.missionIndex < old.Length)
            {
                int i = GameData.MissionIndex(old[s.missionIndex]);
                if (i >= 0) return i;
            }
            if (s.missionIndex >= old.Length)
            {
                // finished the old story: continue with whatever comes after its last mission
                int last = GameData.MissionIndex(old[old.Length - 1]);
                return last >= 0 ? last + 1 : GameData.Missions.Count;
            }
            return s.missionIndex;
        }

        /// <summary>What the last try to save came to, for the pause menu.</summary>
        public string SaveNote = "";
        bool NoSave(bool manual, string why) { SaveNote = why; if (manual) NotifyMust(why, UITheme.Amber); return false; }
        public bool SaveGame(bool manual)
        {
            if (Phase != GamePhase.Playing && Phase != GamePhase.Paused || Player == null) { SaveNote = "Şu an kaydedilemez."; return false; }
            if (FilmSet.Active && !StoryMode.On) return NoSave(manual, "Çekim modunda oyun kaydedilmez.");   // the shoot leaves the player's own save alone
            if (!manual && !GameSettings.AutoSave) return false;
            if (OnlineMode) return NoSave(manual, "Online oyunda hikâye kaydı yapılmaz.");
            if (StoryMode.InMission && !StoryMode.Checkpointing) return NoSave(manual, "Görev sürerken kayıt yapılmaz. Son kontrol noktan kayıtlı.");
            GameSave s = BuildSave();
            if (SaveSystem.Save(s)) { SaveNote = "Kayıt tamamlandı"; if (manual) Notify("Kayıt tamamlandı.", UITheme.Good); else SaveIcon.Show(); return true; }
            SaveNote = "KAYIT YAPILAMADI. Diskte yer kalmamış olabilir."; NotifyMust("Kayıt yapılamadı! Diskte yer kalmamış olabilir. Son kaydın duruyor.", UITheme.Bad); return false;
        }

        /// <summary>F9: only outside the online game, and never without asking.</summary>
        public void AskLoad()
        {
            if (OnlineMode) { Notify("Online oyunda kayıt yüklenmez.", UITheme.Amber); return; }
            GameSave s = SaveSystem.Exists(SaveSystem.Slot) ? SaveSystem.Load() : null; if (s == null) { Notify("Yüklenecek kayıt yok.", UITheme.Amber); return; }
            string when = s.savedAtTicks > 0 ? new DateTime(s.savedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("d MMMM HH:mm", new System.Globalization.CultureInfo("tr-TR")) : "bilinmiyor";
            OverlayDialog.Show("KAYDI GERİ YÜKLE", "Son kayıttan sonra yaptıkların silinir.\n\nSon kayıt: " + when + "  ·  " + UIFactory.Money(s.money), null, null,
                new OverlayDialog.Choice("GERİ YÜKLE", UITheme.Amber, () => { OverlayDialog.Close(); LoadGame(); }), new OverlayDialog.Choice("VAZGEÇ", UITheme.Muted, OverlayDialog.Close));
        }

        public GameSave BuildSave()
        {
            GameSave s = new GameSave();
            s.profileName = ProfileName;
            s.map = NomiCity.On ? 3 : OrtakoyMap.GameMode ? 2 : 0;
            s.money = Money; s.xp = Xp; s.level = Level;
            s.health = Health; s.armor = Armor; s.wanted = Wanted;
            if (Player != null)
            {
                Vector3 sp = (InteriorManager.I != null && InteriorManager.I.Inside) ? InteriorManager.I.ReturnPosition : Ferry.PierOf(Player.transform.position);
                if (!(InteriorManager.I != null && InteriorManager.I.Inside) && !groundOk && groundAt != Vector3.zero && (sp - Player.transform.position).sqrMagnitude < 1f) sp = groundAt;
                s.playerX = sp.x;
                s.playerY = sp.y;
                s.playerZ = sp.z;
                s.playerYaw = Player.transform.eulerAngles.y;
            }
            if (Missions != null)
            {
                s.missionIndex = Missions.CurrentMissionIndex;
                s.missionId = Missions.CurrentMissionIndex >= 0 && Missions.CurrentMissionIndex < GameData.Missions.Count
                    ? GameData.Missions[Missions.CurrentMissionIndex].id : "done";
                s.objectiveIndex = Missions.CurrentObjectiveIndex;
                s.missionActive = Missions.Active;
            }
            if (DayNight != null) s.timeOfDay = DayNight.TimeOfDay;
            if (Economy != null)
            {
                s.bankBalance = Economy.BankBalance;
                s.debt = Economy.Debt;
                s.properties = Economy.OwnedPropertyIds();
                s.stocks = Economy.CopyHoldings();
            }
            if (Player != null && Player.Combat != null)
            {
                s.ownedWeapons = Player.Combat.OwnedWeaponIds();
                s.equippedWeapon = Player.Combat.EquippedId;
                Player.Combat.SaveAmmo(s.weaponAmmoKeys, s.weaponAmmoValues);
            }
            if (Careers != null) s.careers = Careers.CopyProgress();
            if (Phone != null) s.messages = Phone.CopyMessages();
            s.totalKills = TotalKills; s.totalMissions = TotalMissions; s.totalDistance = TotalDistance;
            s.introSeen = true;
            s.playTime = PlayTime; s.day = Day;
            StoryMode.WriteSave(s);
            if (Economy != null) Economy.KeepPrices(); SlotPrefs.Write(s); Garage.Write(s);
            if (ServiceShops.I != null) { s.hairStyle = ServiceShops.I.HairStyle; s.hairColor = ServiceShops.I.HairColor; }
            return s;
        }

        public void ApplySave(GameSave s)
        {
            if (s == null) return;
            if (InVehicle) Player.ForceExitVehicle();
            SlotPrefs.Begin(s); Garage.Read(s);
            ProfileName = s.profileName;
            Money = s.money; Xp = s.xp; Level = s.level;
            Health = s.health; Armor = s.armor; Wanted = s.wanted;
            LastSafePosition = new Vector3(s.playerX, s.playerY, s.playerZ);
            TotalKills = s.totalKills; TotalMissions = s.totalMissions; PlayTime = s.playTime; Day = s.Day; groundAt = Vector3.zero; if (SaveSystem.FromCopy) NotifyMust("Son kaydın bozuktu, bir önceki kaydın açıldı.", UITheme.Amber);
            if (DayNight != null) DayNight.SetTime(s.timeOfDay);
            if (Economy != null) Economy.Restore(s.bankBalance, s.debt, s.properties, s.stocks); Wardrobe.Wear();
            if (Careers != null) Careers.Restore(s.careers);
            if (Phone != null) Phone.RestoreMessages(s.messages);
            if (Player != null)
            {
                Player.Teleport(LastSafePosition, s.playerYaw);
                if (Player.Combat != null)
                {
                    Player.Combat.Restore(s.ownedWeapons, s.weaponAmmoKeys, s.weaponAmmoValues, s.equippedWeapon);
                }
            }
            if (Missions != null) Missions.Restore(ResolveMissionIndex(s), s.objectiveIndex, s.missionActive);
            if (ServiceShops.I != null) ServiceShops.I.SetSaved(s.hairStyle, s.hairColor);
            if (OnMoneyChanged != null) OnMoneyChanged();
            if (OnStatsChanged != null) OnStatsChanged();
            if (Hud != null) { Hud.RefreshWanted(); Hud.Tick(); }
        }

        public void LoadGame()
        {
            if (StoryMode.On && SaveSystem.Exists(SaveSystem.Slot)) { ViceCityBootstrap.I.LoadSlot(SaveSystem.Slot); return; }
            GameSave s = SaveSystem.Load();
            if (s == null) { Notify("Kayıt bulunamadı.", UITheme.Bad); return; }
            if (!NomiCity.On && CharacterSwitch.ActiveIndex != CharacterSwitch.SavedIndex(s)) { ViceCityBootstrap.I.LoadSlot(SaveSystem.Slot); return; }   // the other one was played then: the whole game again
            StartCoroutine(LoadRoutine(s));
        }

        IEnumerator LoadRoutine(GameSave s)
        {
            if (PauseScreen != null) PauseScreen.Hide();
            SetPhase(GamePhase.Loading);
            if (UI != null) UI.ShowLoadingSimple("KAYIT YÜKLENİYOR", "Şehir hazırlanıyor...");
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            ApplySave(s);
            if (Player == null && City != null) Player = PlayerController.Create(LastSafePosition, s.playerYaw);
            Garage.PutOut();
            if (UI != null) UI.HideLoadingSimple();
            SetPhase(GamePhase.Playing);
            if (Hud != null) Hud.Show();
            UpdateCursor();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }
    }
}
