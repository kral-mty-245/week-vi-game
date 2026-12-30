using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Two playable characters (Kaan and NOMI, both male) living in the same city. Hold ALT (tap the ALT button on a phone,
    /// D-pad down on a pad): the game slows down and two cards appear; pick the other character and the camera
    /// pulls up into the sky, sweeps across the city and drops down onto them. The one you leave keeps standing there.
    /// A quick ALT tap keeps the cards open so the names can be typed.
    /// </summary>
    public class CharacterSwitch : MonoBehaviour
    {
        static CharacterSwitch I;
        static readonly string[] Titles = { "1. KARAKTER", "2. KARAKTER" };

        int active;                       // 0 = Kaan, 1 = NOMI (the body the player wears)
        PlayerController bound;
        GameObject twin;                  // the character you are not playing, standing in the city
        CharacterRig twinRig;
        bool open, sticky, busy;
        float openAt, prevScale = 1f;
        bool slowed;
        int hover = -1;
        string[] names = new string[2];
        float flash;                      // white flash alpha during the transition
        float tint;                       // dark tint behind the cards
        GUIStyle card, title, small, field;
        Texture2D bg;

        public static bool Busy { get { return I != null && (I.busy || I.open); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("CharacterSwitch");
            DontDestroyOnLoad(go);
            I = go.AddComponent<CharacterSwitch>();
        }

        void Awake()
        {
            names[0] = PlayerPrefs.GetString("vcSwName0", "");
            names[1] = PlayerPrefs.GetString("vcSwName1", "");
            if (names[1] == "Elif") names[1] = "";   // 5.0: the second character is NOMI now
            string[] args = System.Environment.GetCommandLineArgs();
            foreach (string a in args) if (a.StartsWith("-vcSwitch=")) StartCoroutine(Qa(a.Substring(10)));
        }

        /// <summary>QA: -vcSwitch=&lt;dir&gt; opens the cards, switches, and screenshots each stage.</summary>
        IEnumerator Qa(string dir)
        {
            while (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) yield return null;
            yield return new WaitForSecondsRealtime(12f);
            WeatherSystem ws = WeatherSystem.I;
            Debug.Log("[QA] winter=" + WeatherSystem.Winter + " icy=" + (ws != null ? ws.Icy.ToString("0.00") : "-") + " weather=" + (ws != null ? ws.Current.ToString() : "-") + " grass=" + (MaterialLibrary.Grass != null ? MaterialLibrary.Grass.GetColor("_BaseColor").ToString() : "-") + " grassShader=" + (MaterialLibrary.Grass != null ? MaterialLibrary.Grass.shader.name : "-"));
            if (ws != null) ws.Force(WeatherType.Blizzard);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw0_before.png"));
            yield return new WaitForSecondsRealtime(1f);
            Open(true);
            yield return new WaitForSecondsRealtime(0.8f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw1_panel.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[QA] switch timescale while open=" + Time.timeScale);
            if (!GameManager.I.InVehicle) Cheats.SpawnVehicle("sedan", true);
            yield return new WaitForSecondsRealtime(0.5f);
            GameManager.I.SetWanted(2, false);
            Debug.Log("[QA] before switch inCar=" + GameManager.I.InVehicle + " wanted=" + GameManager.I.Wanted + " money=" + GameManager.I.Money);
            Choose(1 - active);
            yield return new WaitForSecondsRealtime(1.3f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw2_sky.png"));
            yield return new WaitForSecondsRealtime(4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw3_after.png"));
            Debug.Log("[QA] switch active=" + active + " busy=" + busy + " inCar=" + GameManager.I.InVehicle + " wanted=" + GameManager.I.Wanted + " twinInCar=" + (twinCar != null) + " pos=" + GameManager.I.Player.transform.position + " twin=" + (twin != null ? twin.transform.position.ToString() : "-"));
            Choose(1 - active);
            yield return new WaitForSecondsRealtime(5.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw3b_back.png"));
            Debug.Log("[QA] back active=" + active + " inCar=" + GameManager.I.InVehicle + " wanted=" + GameManager.I.Wanted + " twinInCar=" + (twinCar != null));
            yield return new WaitForSecondsRealtime(1f);
            ReplyPrompt.Offer(GameManager.I.Player, "Ne bakıyorsun?", "Kaybol", "Umursama", i => Debug.Log("[QA] reply pick " + i));
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "sw4_reply.png"));
            Debug.Log("[QA] reply timescale=" + Time.timeScale);
        }

        string NameOf(int i) { return string.IsNullOrEmpty(names[i]) ? DefaultNames[i] : names[i]; }
        static readonly string[] DefaultNames = { "Kaan", NomiSkin.Name };
        /// <summary>0 = Kaan (man), 1 = NOMI (5.0: replaced Elif): the character being played (profiles are kept per character).</summary>
        public static int ActiveIndex { get { return I != null ? I.active : 0; } }
        public static string ActiveName { get { return I != null ? I.NameOf(I.active) : DefaultNames[0]; } }
        public static string NameAt(int i) { return I != null ? I.NameOf(i) : DefaultNames[i]; }
        /// <summary>Where the character you are not playing stands (for the map / minimap).</summary>
        public static bool OtherVisible(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (I == null || I.twin == null || Alone) return false;
            pos = I.twin.transform.position;
            return true;
        }

        // ------------------------------------------------------------------ 6.0: the story borrows both bodies
        /// <summary>A mission runs: no switching by hand, the story moves the other one.</summary>
        public static bool StoryHold;
        public static bool StoryHideTwin;
        /// <summary>NOMI City: the player is always NOMI (Taha's own model); Kaan is not there and there is nobody to switch to.</summary>
        static bool Alone { get { return NomiCity.On; } }
        public static GameObject Twin { get { return I != null ? I.twin : null; } }
        public static CharacterRig TwinRig { get { return I != null ? I.twinRig : null; } }
        /// <summary>Makes this one the played character without any effect; both change places.</summary>
        public static void StorySet(int who)
        {
            if (I == null || GameManager.I == null || GameManager.I.Player == null) return;
            if (GameManager.I.Player != I.bound || I.twin == null) I.Bind(GameManager.I.Player);
            if (I.active != who) I.SwapBodies(false);
        }
        /// <summary>Online city change: NOMI in NOMI City, Kaan elsewhere; the bodies change place where the player stands.</summary>
        public static void ForCity(bool nomi)
        {
            if (I == null || GameManager.I == null || GameManager.I.Player == null) return; Transform p = GameManager.I.Player.transform;
            if (GameManager.I.Player != I.bound || I.twin == null) I.Bind(GameManager.I.Player);
            if (I.active != (nomi ? 1 : 0)) { I.twinCar = null; I.twin.transform.SetParent(null, true); I.twin.transform.SetPositionAndRotation(p.position, p.rotation); I.SwapBodies(false); }
            if (!nomi) { Vector3 pos = PickStartSpot(p.position); I.twin.SetActive(false); I.twin.transform.position = WorldGuard.SafeSpot(pos); I.twin.SetActive(true); }
        }
        /// <summary>The other one waits in front of the house.</summary>
        public static void StoryRest()
        {
            StoryHideTwin = StoryMode.NomiGone;
            HomeManager h = ViceCityBootstrap.I != null ? ViceCityBootstrap.I.Home : null;
            if (I == null || I.twin == null || h == null) return;
            Vector3 p; float y; h.StoryDoor(out p, out y);
            I.twin.transform.SetParent(null, true);
            I.twin.SetActive(false);
            I.twin.transform.position = WorldGuard.SafeSpot(p + Quaternion.Euler(0f, y, 0f) * new Vector3(1.8f, 0f, 0.9f));
            I.twin.transform.rotation = Quaternion.Euler(0f, y, 0f);
        }
        public static void StoryFly() { if (I != null && !I.busy) { I.busy = true; I.StartCoroutine(I.Transition()); } }

        // ------------------------------------------------------------------ public entry points

        /// <summary>Phone ALT button: opens the cards (sticky) or closes them.</summary>
        public static void TogglePanel()
        {
            if (I == null) return;
            if (I.open) I.Close();
            else I.Open(true);
        }

        public static void CloseFromEscape() { if (I != null && I.open) I.Close(); }

        // ------------------------------------------------------------------ setup of the second character

        void Bind(PlayerController p)
        {
            bound = p;
            if (twin != null) Destroy(twin);
            twin = new GameObject("SwitchTwin");
            CapsuleCollider col = twin.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.92f, 0f); col.height = 1.85f; col.radius = 0.3f;
            twinRig = CharacterBuilder.Build(twin.transform, NomiStyle(), false, "NOMI");
            NomiSkin.Apply(twinRig);   // 5.0: NOMI instead of Elif
            twinRig.transform.localPosition = Vector3.zero;

            Vector3 pos; float yaw;
            if (Alone) { pos = p.transform.position; yaw = p.transform.eulerAngles.y; }   // the bodies change place where the player stands
            else if (SlotPrefs.HasKey("vcSwX"))
            {
                pos = new Vector3(SlotPrefs.GetFloat("vcSwX"), SlotPrefs.GetFloat("vcSwY"), SlotPrefs.GetFloat("vcSwZ"));
                yaw = SlotPrefs.GetFloat("vcSwYaw");
            }
            else { pos = PickStartSpot(p.transform.position); yaw = Random.Range(0f, 360f); }
            if (!Alone && OrtakoyMap.GameMode && pos.z > -3000f && GameManager.I.City != null && !GameManager.I.City.Built)
            {
                // Los Angeles is not loaded: the other one is somewhere in Ortaköy too
                System.Random dice = new System.Random(); pos = OrtakoyMap.SpawnPoint + new Vector3(4f, 0f, 4f); Vector3 q;
                for (int i = 0; i < 30; i++) if (OrtakoyMap.I.TryPedSpawn(p.transform.position, dice, out q)) { pos = q; if ((q - p.transform.position).sqrMagnitude > 50f * 50f) break; }
            }
            twin.SetActive(false);
            twin.transform.position = Alone || pos.z < -3000f && !OrtakoyMap.GameMode ? pos : WorldGuard.SafeSpot(pos);
            twin.SetActive(true);
            twin.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            active = 0;
            // a game always starts as Kaan: if the last session ended as NOMI, wear that body and switch back properly
            bool qaNomi = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNomi") >= 0 && !System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-vcNomiTur="));
            if (qaNomi || Alone) SwapBodies(false);
            else if (SlotPrefs.GetInt("vcSwActive", 0) == 1) { SwapBodies(false); SwapBodies(true); }
            Wardrobe.Wear();
        }
        /// <summary>7.7: who was played when this game was saved.</summary>
        public static int SavedIndex(GameSave s) { int i = s.progressKeys != null ? s.progressKeys.IndexOf("vcSwActive") : -1; return i >= 0 && i < s.progressValues.Count && s.progressValues[i] == "1" ? 1 : 0; }
        public static bool Bound { get { return I != null && I.bound != null && GameManager.I != null && I.bound == GameManager.I.Player; } }
        public static void QaSwap() { if (I != null) I.SwapBodies(true); }
        public static CharacterRig OtherRig { get { return I != null ? I.twinRig : null; } }

        /// <summary>A plain, normal-height rig that only serves as NOMI's skeleton.</summary>
        static CharacterStyle NomiStyle()
        {
            CharacterStyle s = new CharacterStyle();
            s.height = 1f;
            return s;
        }

        static CharacterStyle WomanStyle()
        {
            CharacterStyle s = new CharacterStyle();
            s.female = true;
            s.skin = new Color(0.86f, 0.66f, 0.52f);
            s.shirt = new Color(0.95f, 0.36f, 0.5f);
            s.pants = new Color(0.2f, 0.3f, 0.5f);
            s.shoes = new Color(0.95f, 0.95f, 0.95f);
            s.hair = new Color(0.25f, 0.13f, 0.07f);
            s.hairStyle = 1;
            s.brows = 1;
            s.mouth = 1;
            s.jacket = true;
            s.jacketColor = new Color(0.12f, 0.12f, 0.16f);   // a winter jacket
            s.height = 0.96f;
            return s;
        }

        static Vector3 PickStartSpot(Vector3 near)
        {
            var lamps = MeshFactory.StreetLamps;
            Vector3 best = near + new Vector3(60f, 0f, 60f);
            float bestScore = float.MaxValue;
            for (int i = 0; i < lamps.Count; i += 3)
            {
                float d = Vector3.Distance(lamps[i], near);
                float score = Mathf.Abs(d - 420f);
                if (score < bestScore) { bestScore = score; best = lamps[i]; }
            }
            best += new Vector3(1.3f, 0f, 1.3f);
            RaycastHit hit;
            if (Physics.Raycast(best + Vector3.up * 60f, Vector3.down, out hit, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore)) best.y = hit.point.y + 0.05f;
            return best;
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            GameManager g = GameManager.I;
            PlayerController p = g != null ? g.Player : null;
            if (p == null || p.Avatar == null) { if (twin != null) twin.SetActive(false); return; }
            if (p != bound || twin == null) Bind(p);
            if (StoryHold && !busy) { if (open) Close(); return_story = true; } else return_story = false;
            if (twin != null)
            {
                bool show = StoryMode.On ? !StoryHideTwin && (StoryHold || !WeatherSystem.PlayerIndoors) : !WeatherSystem.PlayerIndoors;
                if (Alone) show = false;
                if (twin.activeSelf != show) twin.SetActive(show);
                Collider sc = twin.GetComponent<Collider>(); if (sc != null && StoryMode.On && twinCar == null && sc.enabled == StoryHold) sc.enabled = !StoryHold;
                if (!StoryHold && twinRig != null && twinRig.anim != null) twinRig.anim.SetMove(0f, true);
            }
            if (busy || return_story) return;

            if (!open)
            {
                bool padOpen = !GInput.Mobile && UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.dpad.down.wasPressedThisFrame;
                if ((GInput.GetKeyDown(KeyCode.LeftAlt) || GInput.GetKeyDown(KeyCode.RightAlt)) && g.CanControl) Open(false);
                else if (padOpen && g.CanControl) Open(true);
                return;
            }

            // the panel is open
            if (g.Phase != GamePhase.Playing) { Close(); return; }
            bool altHeld = GInput.GetKey(KeyCode.LeftAlt) || GInput.GetKey(KeyCode.RightAlt);
            if (!sticky)
            {
                float mx = Input.mousePosition.x / Mathf.Max(1, Screen.width);
                hover = mx < 0.45f ? 0 : mx > 0.55f ? 1 : -1;
                if (!altHeld)
                {
                    if (Time.unscaledTime - openAt < 0.28f) { sticky = true; hover = -1; }   // a quick tap: keep it open
                    else if (hover >= 0) Choose(hover);
                    else Close();
                }
                return;
            }
            // sticky: keys / pad pick, ALT again closes
            if (GUIUtility.keyboardControl == 0)
            {
                if (GInput.GetKeyDown(KeyCode.Alpha1) || ReplyPrompt.PadPressed(0)) { Choose(0); return; }
                if (GInput.GetKeyDown(KeyCode.Alpha2) || ReplyPrompt.PadPressed(1)) { Choose(1); return; }
                if (GInput.GetKeyDown(KeyCode.LeftAlt) && Time.unscaledTime - openAt > 0.3f) { Close(); return; }
                if (ReplyPrompt.PadPressed(2)) { Close(); return; }
            }
        }

        bool return_story;
        void Open(bool stick)
        {
            GameManager g = GameManager.I;
            if (g == null || !g.CanControl) return;
            if (Alone) { g.Notify("NOMI City'de tek kahraman NOMI.", UITheme.Cyan); return; }
            if (StoryHold) { g.Notify("Görev sürerken karakter değiştirilemez.", UITheme.Muted); return; }
            if (StoryMode.NomiGone) { g.Notify("Nomi uzaklarda. Bu ikili tekrar buluşacak...", UITheme.Cyan); return; }
            if (Ferry.Riding) { g.Notify("Vapur iskeleye yanaşınca karakter değiştirebilirsin.", UITheme.Muted); return; }
            open = true; sticky = stick; hover = -1;
            openAt = Time.unscaledTime;
            g.SwitchOpen = true;
            g.UpdateCursor();
            if (!g.OnlineMode && Time.timeScale > 0.01f) { prevScale = Time.timeScale; slowed = true; Time.timeScale = Mathf.Min(prevScale, 0.25f); }
        }

        void Close()
        {
            open = false; sticky = false; hover = -1;
            GUIUtility.keyboardControl = 0;
            GameManager g = GameManager.I;
            if (g != null && !busy) { g.SwitchOpen = false; g.UpdateCursor(); }
            RestoreTime();
        }

        void RestoreTime()
        {
            if (!slowed) return;
            slowed = false;
            if (Time.timeScale > 0.01f) Time.timeScale = prevScale < 0.26f ? 1f : prevScale;
        }

        void Choose(int i)
        {
            GameManager g = GameManager.I;
            if (i == active) { Close(); return; }
            if (Justice.PlayerLocked) { g.Notify("Şu an karakter değiştiremezsin.", UITheme.Bad); Close(); return; }
            if (WeatherSystem.PlayerIndoors) { g.Notify("Önce dışarı çık.", UITheme.Amber); Close(); return; }
            open = false; sticky = false;
            GUIUtility.keyboardControl = 0;
            RestoreTime();
            StartCoroutine(Transition());
        }

        // ------------------------------------------------------------------ the swap itself

        void SwapBodies(bool save)
        {
            PlayerController p = bound;
            if (p == null || twin == null || twinRig == null) return;
            GameManager g = GameManager.I;
            // the character you leave keeps sitting in their car; the one you take over gets back into theirs
            Vehicle leftCar = p.CurrentVehicle;
            Vehicle takeCar = twinCar != null && twinCar.IsAlive ? twinCar : null;
            float carYaw = leftCar != null ? leftCar.transform.eulerAngles.y : 0f;
            if (leftCar != null) p.ExitCurrentVehicle(true);
            if (twin.transform.parent != null) twin.transform.SetParent(null, true);
            Vector3 pPos = leftCar != null ? leftCar.transform.position : p.transform.position;
            float pYaw = leftCar != null ? carYaw : p.transform.eulerAngles.y;
            Vector3 tPos = twin.transform.position; float tYaw = twin.transform.eulerAngles.y;
            if (takeCar != null) { tPos = takeCar.ExitPoint; tYaw = takeCar.transform.eulerAngles.y; }
            if (save && g != null && !StoryMode.On) StoreState(active, g);
            CharacterRig incoming = twinRig;
            CharacterRig outgoing = p.SwapAvatar(incoming);
            if (outgoing != null)
            {
                outgoing.SetFirstPerson(false);
                outgoing.transform.SetParent(twin.transform, false);
                outgoing.transform.localPosition = Vector3.zero;
                outgoing.transform.localRotation = Quaternion.identity;
            }
            twinRig = outgoing;
            twin.transform.position = pPos;
            twin.transform.rotation = Quaternion.Euler(0f, pYaw, 0f);
            if (save) OrtakoyMap.Follow(tPos);   // the two can be in different cities
            float landY; if (takeCar == null && !StoryHold && !Alone && WorldGuard.LandAt(tPos, 0.5f, out landY)) tPos = WorldGuard.SafeSpot(tPos);
            p.TeleportTo(tPos, tYaw);
            active = 1 - active;
            twinCar = leftCar;
            SeatTwin();
            if (takeCar != null) p.EnterVehicle(takeCar);
            if (save && g != null && !StoryMode.On) LoadState(active, g);
            if (save && !StoryMode.On)
            {
                SlotPrefs.SetInt("vcSwActive", active);
                SlotPrefs.SetFloat("vcSwX", pPos.x); SlotPrefs.SetFloat("vcSwY", pPos.y); SlotPrefs.SetFloat("vcSwZ", pPos.z);
                SlotPrefs.SetFloat("vcSwYaw", pYaw);
            }
        }

        Vehicle twinCar;   // the car the other character sits in (null: on foot)

        /// <summary>Puts the idle character into the driver's seat of the car you left (or back on their feet).</summary>
        void SeatTwin()
        {
            if (twin == null) return;
            Collider col = twin.GetComponent<Collider>();
            twin.transform.localScale = Vector3.one; if (twinRig != null && twinRig.transform.parent == twin.transform) twinRig.transform.localScale = Vector3.one;
            if (twinCar != null && twinCar.body != null && twinCar.body.HasSeat && twinRig != null && twinRig.anim != null) { CarBody.SitIn(twinCar.body, twin.transform, twinRig, 0); if (col != null) col.enabled = false; }
            else if (twinCar != null)
            {
                twin.transform.SetParent(twinCar.transform, false);
                twin.transform.localPosition = new Vector3(-0.38f, twinCar.def != null && twinCar.def.cls == VehicleClass.Bike ? 0.55f : 0.18f, 0.05f);
                twin.transform.localRotation = Quaternion.identity;
                if (col != null) col.enabled = false;
                if (twinRig != null && twinRig.anim != null) twinRig.anim.SetSeated(true);
            }
            else
            {
                if (col != null) col.enabled = true;
                if (twinRig != null && twinRig.anim != null) twinRig.anim.SetSeated(false);
            }
        }

        // every character keeps their own cash and wanted level; stars of the one you left cool down over time
        static long Now { get { return System.DateTime.UtcNow.Ticks / System.TimeSpan.TicksPerSecond; } }

        static void StoreState(int ch, GameManager g)
        {
            SlotPrefs.SetFloat("vcSwMoney" + ch, g.Money);
            SlotPrefs.SetInt("vcSwWanted" + ch, g.Wanted);
            SlotPrefs.SetString("vcSwWantedT" + ch, Now.ToString());
        }

        static void LoadState(int ch, GameManager g)
        {
            if (NetSession.Common) return;   // online: one purse, one set of stars
            if (SlotPrefs.HasKey("vcSwMoney" + ch)) g.Money = SlotPrefs.GetFloat("vcSwMoney" + ch);
            else g.Money = 5000f;   // a fresh character starts with their own pocket money
            g.AddMoney(0f, false);
            int stars = SlotPrefs.GetInt("vcSwWanted" + ch, 0);
            long t; long.TryParse(SlotPrefs.GetString("vcSwWantedT" + ch, "0"), out t);
            stars -= (int)((Now - t) / 90);   // one star fades every 90 s you spend as the other one
            g.ClearWanted();
            if (stars > 0) g.SetWanted(stars, false);
            if (g.Hud != null) g.Hud.RefreshWanted();
        }

        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        IEnumerator Transition()
        {
            busy = true;
            GameManager g = GameManager.I;
            g.SwitchOpen = true;
            CameraRig rig = CameraRig.Instance;
            Camera cam = rig != null ? rig.Cam : Camera.main;
            if (cam == null) { SwapBodies(true); busy = false; g.SwitchOpen = false; yield break; }
            if (rig != null) rig.SetCinematic(true);
            Transform ct = cam.transform;
            Vector3 from = bound.transform.position, to = twin.transform.position;
            Vector3 flat = to - from; flat.y = 0f;
            float heading = flat.sqrMagnitude > 1f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : ct.eulerAngles.y;
            float high = Mathf.Clamp(flat.magnitude * 0.3f + 140f, 160f, 340f);
            Quaternion down = Quaternion.Euler(90f, heading, 0f);
            Vector3 c0 = ct.position; Quaternion r0 = ct.rotation;
            float fov0 = cam.fieldOfView;
            if (AudioManager.I != null) AudioManager.I.UiClick();

            // 1) lift off behind the character and tilt down
            Vector3 low = from + Vector3.up * 45f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.55f)
            {
                float e = Ease(t);
                ct.position = Vector3.Lerp(c0, low, e);
                ct.rotation = Quaternion.Slerp(r0, down, e);
                yield return null;
            }
            // 2) shoot up into the sky (a quick white pulse, like a camera whoosh)
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                ct.position = Vector3.Lerp(low, from + Vector3.up * high, t * t);
                ct.rotation = down;
                cam.fieldOfView = Mathf.Lerp(fov0, fov0 + 12f, t);
                flash = Mathf.Sin(t * Mathf.PI) * 0.35f;
                yield return null;
            }
            // the swap happens while the camera is high above the city
            SwapBodies(true);
            Vector3 dest = bound.transform.position;
            // 3) sweep across the city
            float panTime = Mathf.Clamp(flat.magnitude / 650f, 0.6f, 1.5f);
            Vector3 a = from + Vector3.up * high, b = dest + Vector3.up * high;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / panTime)
            {
                ct.position = Vector3.Lerp(a, b, Ease(t)) + Random.insideUnitSphere * 0.6f;
                ct.rotation = down;
                flash = 0.12f + Mathf.Sin(t * Mathf.PI) * 0.12f;
                yield return null;
            }
            // 4) drop down onto the other character, white flash on landing
            Vector3 behind = dest - bound.transform.forward * 4.6f + Vector3.up * 2.2f;
            Quaternion endRot = Quaternion.LookRotation((dest + Vector3.up * 1.4f) - behind);
            Vector3 dropStart = b;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.75f)
            {
                float e = t * t;
                ct.position = Vector3.Lerp(dropStart, behind, e);
                ct.rotation = Quaternion.Slerp(down, endRot, Ease((t - 0.55f) / 0.45f));
                cam.fieldOfView = Mathf.Lerp(fov0 + 12f, fov0, t);
                flash = t > 0.8f ? (t - 0.8f) / 0.2f * 0.85f : 0.1f;
                yield return null;
            }
            cam.fieldOfView = fov0;
            if (rig != null) { rig.Yaw = bound.transform.eulerAngles.y; rig.Pitch = 12f; rig.SnapBehind(); rig.SetCinematic(false); }
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f) { flash = (1f - t) * 0.85f; yield return null; }
            flash = 0f;
            busy = false;
            g.SwitchOpen = false;
            g.UpdateCursor();
            g.Notify(NameOf(active) + " olarak oynuyorsun", UITheme.Cyan);
        }

        // ------------------------------------------------------------------ drawing

        void OnGUI()
        {
            UITheme.GuiFont();
            if (flash > 0.001f)
            {
                Color o = GUI.color; GUI.color = new Color(1f, 1f, 1f, flash);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = o;
            }
            tint = Mathf.MoveTowards(tint, open ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (tint <= 0.001f || TouchKeyboard.IsOpen) return;
            if (card == null)
            {
                bg = new Texture2D(1, 1); bg.SetPixel(0, 0, Color.white); bg.Apply();
                card = new GUIStyle(GUI.skin.box); card.normal.background = bg;
                title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                field = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleCenter };
            }
            Color old = GUI.color;
            GUI.color = new Color(0f, 0.02f, 0.06f, 0.55f * tint);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            if (!open) { GUI.color = old; return; }

            bool touch = GInput.Mobile, pad = !touch && GInput.PadConnected;
            int fs = Mathf.Max(touch ? 18 : 15, Mathf.RoundToInt(Screen.height * 0.032f));
            title.fontSize = Mathf.RoundToInt(fs * 1.5f); small.fontSize = Mathf.RoundToInt(fs * 0.75f); field.fontSize = fs;
            float w = Mathf.Min(Screen.width * 0.3f, fs * 15f), h = w * 0.62f, gap = fs * 1.6f;
            float x0 = Screen.width * 0.5f - w - gap * 0.5f, y = Screen.height * 0.36f;
            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(x0 + i * (w + gap), y, w, h);
                bool hot = hover == i || (sticky && r.Contains(Event.current.mousePosition));
                Color accent = i == 0 ? new Color(0f, 0.9f, 1f) : new Color(1f, 0.3f, 0.6f);
                GUI.color = new Color(0.04f, 0.06f, 0.1f, hot ? 0.95f : 0.82f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = new Color(accent.r, accent.g, accent.b, hot ? 1f : 0.6f);
                GUI.DrawTexture(new Rect(r.x, r.yMax - 5f, r.width, 5f), Texture2D.whiteTexture);
                if (i == active) GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                title.normal.textColor = accent;
                GUI.Label(new Rect(r.x, r.y + h * 0.08f, w, h * 0.28f), Titles[i], title);
                // the name: a text box when the cards are kept open, plain text while ALT is held
                Rect nameR = new Rect(r.x + w * 0.1f, r.y + h * 0.42f, w * 0.8f, fs * 1.8f);
                if (sticky)
                {
                    string nn = names[i] ?? "";
                    if (TouchKeyboard.Needed)
                    {
                        int k = i;
                        if (ReplyPrompt.TapButton(nameR, new GUIContent(nn), field)) TouchKeyboard.OpenText(nn, 16, t => { names[k] = t; PlayerPrefs.SetString("vcSwName" + k, t); PlayerPrefs.Save(); });
                    }
                    else nn = GUI.TextField(nameR, nn, 16, field);
                    if (nn != names[i]) { names[i] = nn; PlayerPrefs.SetString("vcSwName" + i, nn); PlayerPrefs.Save(); }
                    if (string.IsNullOrEmpty(names[i])) { small.normal.textColor = new Color(1f, 1f, 1f, 0.45f); GUI.Label(nameR, DefaultNames[i] + " (değiştir)", small); }
                }
                else { small.normal.textColor = Color.white; field.normal.textColor = Color.white; GUI.Label(nameR, NameOf(i), title); }
                small.normal.textColor = new Color(0.8f, 0.85f, 0.95f);
                string hint = i == active ? "şu an bu karakter" : touch ? "dokun: geç" : pad ? "(" + ReplyPrompt.PadGlyph(i) + ") geç" : sticky ? "[" + (i + 1) + "] ya da tıkla: geç" : "ALT'ı bırak: geç";
                GUI.Label(new Rect(r.x, r.y + h * 0.74f, w, h * 0.2f), hint, small);
                // the card itself is a button (but not over the name box, so typing works)
                if (sticky || touch)
                {
                    Rect top = new Rect(r.x, r.y, w, h * 0.4f), bottom = new Rect(r.x, r.y + h * 0.7f, w, h * 0.3f);
                    if (ReplyPrompt.TapButton(top, GUIContent.none, GUIStyle.none) || ReplyPrompt.TapButton(bottom, GUIContent.none, GUIStyle.none)) { GUI.color = old; Choose(i); return; }
                }
            }
            small.normal.textColor = new Color(0.8f, 0.85f, 0.95f, 0.8f);
            string foot = touch ? "Kapatmak için ALT'a tekrar dokun" : pad ? "(" + ReplyPrompt.PadGlyph(2) + ") kapat" : sticky ? "ALT ya da ESC: kapat" : "Fareyi bir karta doğru kaydır";
            GUI.Label(new Rect(0, y + h + fs, Screen.width, fs * 1.5f), foot, small);
            GUI.color = old;
        }
    }
}
