using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    public class StreetRaceDef
    {
        public string id;
        public string name;
        public string district;
        public Vector3 start;
        public float startYaw;
        public Vector3[] route;
        public int prize;
        public int xp;
        public string[] rivalCars;
        public Color color;
    }

    /// <summary>
    /// Illegal street races. A neon gate on the boulevard starts a checkpoint run
    /// against three AI drivers; position, lap timer and best time live in the race HUD.
    /// </summary>
    public class StreetRaceSystem : MonoBehaviour
    {
        public static StreetRaceSystem I;

        private enum RaceState { Idle, Countdown, Running, Done }

        private class Racer
        {
            public Vehicle car;
            public int index;
            public float finishTime = -1f;
            public string label;
        }

        public readonly List<StreetRaceDef> Races = new List<StreetRaceDef>();
        public float Clock { get { return raceTime; } }
        public bool Racing { get { return state == RaceState.Countdown || state == RaceState.Running; } }

        private RaceState state = RaceState.Idle;
        private StreetRaceDef current;
        private StreetRaceDef nearDef;
        private float countdown;
        private float raceTime;
        private int playerIndex;
        private int playerPlace = 1;
        private float resultTimer;

        private readonly List<Racer> rivals = new List<Racer>();
        private readonly List<GameObject> startMarkers = new List<GameObject>();
        private GameObject checkpointRoot;

        private Transform canvas;
        private GameObject hudRoot;
        private Text nameText;
        private Text timerText;
        private Text progressText;
        private Text placeText;
        private Text countdownText;
        private Text resultText;
        private Text bestText;

        public void Init(Transform raceCanvas)
        {
            I = this; DropRaces(); baseRaces = -1;
            canvas = raceCanvas;
            BuildDefs();
            BuildMarkers();
            if (hudRoot == null) BuildHud();
        }
        /// <summary>7.7: started in NOMI City: no Los Angeles, so only the window for the races.</summary>
        public void InitBare(Transform raceCanvas) { if (I == this) return; I = this; canvas = raceCanvas; BuildHud(); }

        void BuildDefs()
        {

            Races.Add(new StreetRaceDef
            {
                id = "kart",
                name = "KARTING · 2 TUR",
                district = "Plaj kart pisti",
                start = new Vector3(580f, 0.3f, -478f),
                startYaw = 90f,
                route = new[]
                {
                    new Vector3(680f, 0.3f, -478f), new Vector3(688f, 0.3f, -508f), new Vector3(680f, 0.3f, -538f), new Vector3(580f, 0.3f, -538f), new Vector3(572f, 0.3f, -508f),
                    new Vector3(600f, 0.3f, -478f), new Vector3(680f, 0.3f, -478f), new Vector3(688f, 0.3f, -508f), new Vector3(680f, 0.3f, -538f), new Vector3(580f, 0.3f, -538f), new Vector3(572f, 0.3f, -508f), new Vector3(590f, 0.3f, -478f)
                },
                prize = 600,
                xp = 120,
                rivalCars = new[] { "kart", "kart", "kart" },
                color = new Color(1f, 0.6f, 0.1f)
            });
            Races.Add(new StreetRaceDef
            {
                id = "ocean",
                name = "OCEAN AVENUE SPRINT",
                district = "Venice Beach",
                start = new Vector3(0f, 0.2f, 96f),
                startYaw = 0f,
                route = new[]
                {
                    new Vector3(0f, 0.2f, 180f),
                    new Vector3(0f, 0.2f, 300f),
                    new Vector3(60f, 0.2f, 300f),
                    new Vector3(60f, 0.2f, 360f),
                    new Vector3(180f, 0.2f, 360f),
                    new Vector3(180f, 0.2f, 240f),
                    new Vector3(180f, 0.2f, 120f),
                    new Vector3(60f, 0.2f, 120f),
                    new Vector3(0f, 0.2f, 120f),
                    new Vector3(0f, 0.2f, 96f)
                },
                prize = 6500,
                xp = 420,
                rivalCars = new[] { "sport", "coupe", "sedan" },
                color = new Color(0.15f, 0.9f, 1f)
            });

            Races.Add(new StreetRaceDef
            {
                id = "downtown",
                name = "DOWNTOWN LOOP",
                district = "Los Angeles Center",
                start = new Vector3(-240f, 0.2f, -96f),
                startYaw = 180f,
                route = new[]
                {
                    new Vector3(-240f, 0.2f, -180f),
                    new Vector3(-240f, 0.2f, -300f),
                    new Vector3(-360f, 0.2f, -300f),
                    new Vector3(-420f, 0.2f, -300f),
                    new Vector3(-420f, 0.2f, -180f),
                    new Vector3(-420f, 0.2f, -60f),
                    new Vector3(-300f, 0.2f, -60f),
                    new Vector3(-240f, 0.2f, -60f),
                    new Vector3(-240f, 0.2f, -96f)
                },
                prize = 8200,
                xp = 520,
                rivalCars = new[] { "super", "sport", "coupe" },
                color = new Color(1f, 0.25f, 0.55f)
            });

            Races.Add(new StreetRaceDef
            {
                id = "southbeach",
                name = "SOUTH BEACH RUN",
                district = "South Beach",
                start = new Vector3(360f, 0.2f, -420f),
                startYaw = 90f,
                route = new[]
                {
                    new Vector3(480f, 0.2f, -420f),
                    new Vector3(480f, 0.2f, -300f),
                    new Vector3(480f, 0.2f, -180f),
                    new Vector3(360f, 0.2f, -180f),
                    new Vector3(240f, 0.2f, -180f),
                    new Vector3(240f, 0.2f, -300f),
                    new Vector3(240f, 0.2f, -420f),
                    new Vector3(360f, 0.2f, -420f)
                },
                prize = 9500,
                xp = 600,
                rivalCars = new[] { "super", "sport", "luxury" },
                color = new Color(1f, 0.72f, 0.2f)
            });
            // 4.15: in the new city the street races follow the curved streets (the karting track stays)
            if (CityGenerator.UsingNew)
                for (int i = 0; i < Races.Count; i++)
                {
                    if (Races[i].id == "kart") continue;
                    List<Vector3> pts = CityGenerator.RouteAlongStreets(1000 + i * 77, 1500f + i * 350f);
                    if (pts.Count < 4) continue;
                    Vector3 f = pts[1] - pts[0];
                    Races[i].start = pts[0] + Vector3.up * 0.3f;
                    Races[i].startYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
                    Vector3[] r = new Vector3[pts.Count - 1];
                    for (int k = 1; k < pts.Count; k++) r[k - 1] = pts[k] + Vector3.up * 0.3f;
                    Races[i].route = r;
                    Races[i].district = "Yeni L.A. sokakları";
                }
        }

        int baseRaces = -1;
        public string CurrentId { get { return current != null ? current.id : ""; } }
        /// <summary>7.7: races of another city, only while the player is there.</summary>
        public void AddRaces(List<StreetRaceDef> more) { if (baseRaces < 0) baseRaces = Races.Count; int from = Races.Count; Races.AddRange(more); BuildMarkers(from); }
        public void DropRaces() { if (baseRaces < 0) return; while (Races.Count > baseRaces) { int k = Races.Count - 1; Races.RemoveAt(k); if (k < startMarkers.Count) { if (startMarkers[k] != null) Destroy(startMarkers[k]); startMarkers.RemoveAt(k); } } }

        void BuildMarkers(int from = 0)
        {
            for (int i = from; i < Races.Count; i++)
            {
                StreetRaceDef d = Races[i];
                GameObject root = new GameObject("RaceStart_" + d.id);
                root.transform.SetParent(transform, false);
                root.transform.position = d.start;
                root.transform.rotation = Quaternion.Euler(0, d.startYaw + 180f, 0);

                Material glow = MaterialLibrary.Neon(d.color, "race_" + d.id);
                MeshFactory.Cylinder(root.transform, "PylonL", new Vector3(-6.4f, 3f, 0), 0.22f, 6f, glow, 8);
                MeshFactory.Cylinder(root.transform, "PylonR", new Vector3(6.4f, 3f, 0), 0.22f, 6f, glow, 8);
                MeshFactory.Box(root.transform, "Gate", new Vector3(0, 6.1f, 0), new Vector3(13.2f, 0.5f, 0.5f), glow);
                MeshFactory.NeonSign(root.transform, "RaceSign", d.name, d.color, new Vector3(0, 7.6f, 0), 10.5f, 1.6f);

                GameObject floor = new GameObject("StartLine");
                floor.transform.SetParent(root.transform, false);
                for (int s = -4; s <= 4; s++)
                {
                    for (int r = 0; r < 2; r++)
                    {
                        Material m = ((s + r) & 1) == 0 ? MaterialLibrary.PaintWhite : MaterialLibrary.Rubber;
                        MeshFactory.Box(floor.transform, "Check", new Vector3(s * 1.5f, 0.05f, -1.6f + r * 1.55f), new Vector3(1.45f, 0.04f, 1.4f), m);
                    }
                }
                startMarkers.Add(root);
            }

            if (checkpointRoot != null) return;
            checkpointRoot = new GameObject("RaceCheckpoint");
            checkpointRoot.transform.SetParent(transform, false);
            MeshFactory.Cylinder(checkpointRoot.transform, "Ring", new Vector3(0, 0.08f, 0), 6f, 0.08f, MaterialLibrary.Neon(new Color(0.2f, 1f, 0.65f), "race_cp"), 32);
            MeshFactory.Cylinder(checkpointRoot.transform, "Beam", new Vector3(0, 6f, 0), 0.9f, 12f, MaterialLibrary.Neon(new Color(0.2f, 1f, 0.65f), "race_cp2"), 10);
            MeshFactory.Box(checkpointRoot.transform, "ArrowL", new Vector3(-5.2f, 1.3f, 0), new Vector3(0.7f, 0.3f, 0.3f), MaterialLibrary.Neon(new Color(0.85f, 1f, 0.95f), "race_arrow"));
            MeshFactory.Box(checkpointRoot.transform, "ArrowR", new Vector3(5.2f, 1.3f, 0), new Vector3(0.7f, 0.3f, 0.3f), MaterialLibrary.Neon(new Color(0.85f, 1f, 0.95f), "race_arrow"));
            checkpointRoot.SetActive(false);
        }

        void BuildHud()
        {
            if (canvas == null) return;
            RectTransform root = UIFactory.Full(canvas, "RaceHUD");
            CanvasGroup g = root.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.interactable = false;
            hudRoot = root.gameObject;

            RectTransform panel = UIFactory.Panel(root, "RacePanel", new Color(0.01f, 0.02f, 0.035f, 0.8f), 14f);
            // Bottom-centre keeps the race card clear of the notification stack.
            panel.anchorMin = new Vector2(0.5f, 0);
            panel.anchorMax = new Vector2(0.5f, 0);
            panel.pivot = new Vector2(0.5f, 0);
            panel.anchoredPosition = new Vector2(0, 138);
            panel.sizeDelta = new Vector2(430, 104);

            nameText = UIFactory.Label(panel, "RaceName", "OCEAN AVENUE SPRINT", 18, UITheme.Cyan, TextAnchor.UpperCenter, UITheme.Display);
            Stretch(nameText.rectTransform, 12, 38, 12, 8);

            timerText = UIFactory.Label(panel, "RaceTime", "00:00.0", 34, UITheme.White, TextAnchor.UpperCenter, UITheme.Display);
            Stretch(timerText.rectTransform, 12, 76, 12, 36);

            progressText = UIFactory.Label(panel, "RaceProgress", "CP 0/8", 13, UITheme.Muted, TextAnchor.UpperLeft);
            progressText.rectTransform.anchorMin = new Vector2(0, 0);
            progressText.rectTransform.anchorMax = new Vector2(0.6f, 0);
            progressText.rectTransform.offsetMin = new Vector2(18, 10);
            progressText.rectTransform.offsetMax = new Vector2(0, 30);

            placeText = UIFactory.Label(panel, "RacePlace", "1/4", 15, UITheme.Amber, TextAnchor.UpperRight, UITheme.Display);
            placeText.rectTransform.anchorMin = new Vector2(0.6f, 0);
            placeText.rectTransform.anchorMax = new Vector2(1, 0);
            placeText.rectTransform.offsetMin = new Vector2(0, 8);
            placeText.rectTransform.offsetMax = new Vector2(-18, 32);

            countdownText = UIFactory.Label(root, "Countdown", "", 110, UITheme.White, TextAnchor.MiddleCenter, UITheme.Display);
            countdownText.rectTransform.anchorMin = new Vector2(0, 0.45f);
            countdownText.rectTransform.anchorMax = new Vector2(1, 0.7f);
            countdownText.rectTransform.offsetMin = Vector2.zero;
            countdownText.rectTransform.offsetMax = Vector2.zero;

            resultText = UIFactory.Label(root, "RaceResult", "", 34, UITheme.Good, TextAnchor.MiddleCenter, UITheme.Display);
            resultText.rectTransform.anchorMin = new Vector2(0, 0.52f);
            resultText.rectTransform.anchorMax = new Vector2(1, 0.62f);
            resultText.rectTransform.offsetMin = Vector2.zero;
            resultText.rectTransform.offsetMax = Vector2.zero;

            bestText = UIFactory.Label(root, "RaceBest", "", 14, UITheme.Muted, TextAnchor.MiddleCenter);
            bestText.rectTransform.anchorMin = new Vector2(0, 0.46f);
            bestText.rectTransform.anchorMax = new Vector2(1, 0.5f);
            bestText.rectTransform.offsetMin = Vector2.zero;
            bestText.rectTransform.offsetMax = Vector2.zero;

            hudRoot.SetActive(false);
        }

        static void Stretch(RectTransform rt, float l, float top, float r, float bottom)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(l, -top);
            rt.offsetMax = new Vector2(-r, -bottom);
        }

        void Update()
        {
            if (GameManager.I == null) return;
            UpdateNearby();
            if (state == RaceState.Idle || state == RaceState.Done)
            {
                if (checkpointRoot != null) checkpointRoot.SetActive(false);
                if (state == RaceState.Done && resultTimer > 0f)
                {
                    resultTimer -= Time.deltaTime;
                    if (resultTimer <= 0f)
                    {
                        state = RaceState.Idle;
                        if (hudRoot != null) hudRoot.SetActive(false);
                    }
                }
                return;
            }

            if (GameManager.I.Player == null) { CancelRace(true); return; }
            Vehicle pv = GameManager.I.Player.CurrentVehicle;

            if (state == RaceState.Countdown)
            {
                countdown -= Time.deltaTime;
                if (countdownText != null)
                {
                    int n = Mathf.CeilToInt(countdown);
                    countdownText.text = n > 0 ? n.ToString() : "GO!";
                }
                if (countdown <= 0f)
                {
                    state = RaceState.Running;
                    FreezeRivals(false);
                    GameManager.I.RaceLock = false;
                    if (countdownText != null) countdownText.text = "";
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f);
                }
                return;
            }

            raceTime += Time.deltaTime;
            if (pv == null)
            {
                Fail("Araçtan indin. Yarış kaybedildi.");
                return;
            }
            if (raceTime > 420f)
            {
                Fail("Süre doldu.");
                return;
            }

            Vector3 next = current.route[playerIndex];
            float d = Flat(next - pv.transform.position).magnitude;
            if (d < 24f)
            {
                playerIndex++;
                if (playerIndex >= current.route.Length)
                {
                    CompleteRace();
                    return;
                }
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.4f);
                UpdateCheckpointVisual();
            }

            UpdateRivals(Time.deltaTime);
            UpdateHud();
        }

        void UpdateNearby()
        {
            nearDef = null;
            if (GameManager.I == null || !GameManager.I.CanControl) return;
            if (GameManager.I.Player == null) return;
            Vector3 p = GameManager.I.Player.transform.position;
            for (int i = 0; i < Races.Count; i++)
            {
                if (Flat(Races[i].start - p).magnitude < 11f)
                {
                    nearDef = Races[i];
                    break;
                }
            }
        }

        public bool NearStart(out StreetRaceDef def)
        {
            def = nearDef;
            return def != null && state == RaceState.Idle;
        }

        /// <summary>QA hook: drops the player in a car at a race gate and starts it.</summary>
        public void QaStart(string id, PlayerController player)
        {
            StreetRaceDef def = Races.Find(r => r.id == id);
            if (def == null && Races.Count > 0) def = Races[0];
            if (def == null) return;
            Vehicle car = VehicleFactory.Spawn("super", def.start + Vector3.up * 0.3f, def.startYaw, false, false);
            if (car != null && player != null) player.EnterVehicle(car);
            nearDef = def;
            StartRace(def);
        }

        public void EnterNearby()
        {
            if (nearDef == null || state != RaceState.Idle) return;
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Player.CurrentVehicle == null)
            {
                if (GameManager.I != null) GameManager.I.Notify("Yarışa katılmak için bir araca bin.", UITheme.Amber);
                return;
            }
            StartRace(nearDef);
        }

        void StartRace(StreetRaceDef def)
        {
            current = def;
            state = RaceState.Countdown;
            countdown = 3.2f;
            raceTime = 0f;
            playerIndex = 0;
            resultTimer = 0f;
            resultText.text = "";
            bestText.text = "";
            if (hudRoot != null) hudRoot.SetActive(true);
            nameText.text = def.name;
            nameText.color = def.color;
            if (GameManager.I != null) GameManager.I.RaceLock = true;

            UpdateCheckpointVisual();
            SpawnRivals(def); Ghost.Begin(def.id, GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null);
            FreezeRivals(true);
            UpdateHud();

            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.5f, 0.9f);
            if (GameManager.I != null) GameManager.I.Notify("Yarış başlıyor: " + def.name, def.color);
        }

        void SpawnRivals(StreetRaceDef def)
        {
            ClearRivals();
            Vehicle playerCar = GameManager.I.Player.CurrentVehicle;
            Vector3 dir = Quaternion.Euler(0, def.startYaw, 0) * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < def.rivalCars.Length; i++)
            {
                Vector3 pos = playerCar != null ? playerCar.transform.position : def.start;
                pos -= dir * (11f + i * 4.5f);
                pos += right * (i % 2 == 0 ? -4.2f : 4.2f);
                Vehicle car = VehicleFactory.Spawn(def.rivalCars[i], pos + Vector3.up * 0.2f, def.startYaw, false, true);
                if (car == null) continue;
                car.aiTarget = def.route[0];
                Racer r = new Racer();
                r.car = car;
                r.index = 0;
                r.label = "Rakip " + (i + 1);
                rivals.Add(r);
            }
        }

        void FreezeRivals(bool frozen)
        {
            for (int i = 0; i < rivals.Count; i++)
            {
                if (rivals[i] == null || rivals[i].car == null || rivals[i].car.rb == null) continue;
                rivals[i].car.rb.isKinematic = frozen;
            }
        }

        float qaTelemetry;

        void UpdateRivals(float dt)
        {
            qaTelemetry += dt;
            if (qaTelemetry > 2f)
            {
                qaTelemetry = 0f;
                string line = "[Race] t=" + raceTime.ToString("0.0") + " player=" + playerIndex;
                for (int q = 0; q < rivals.Count; q++)
                {
                    Racer rr = rivals[q];
                    if (rr == null || rr.car == null) { line += " r" + q + ":null"; continue; }
                    Vector3 p = rr.car.transform.position;
                    line += " r" + q + "[" + p.x.ToString("0") + "," + p.z.ToString("0") + " spd=" + rr.car.SpeedKmh.ToString("0")
                          + " idx=" + rr.index + " kin=" + (rr.car.rb != null && rr.car.rb.isKinematic) + "]";
                }
                Debug.Log(line);
            }
            for (int i = rivals.Count - 1; i >= 0; i--)
            {
                Racer r = rivals[i];
                if (r == null || r.car == null || !r.car.IsAlive)
                {
                    rivals.RemoveAt(i);
                    continue;
                }
                if (r.finishTime > 0f) continue;
                if (r.index >= current.route.Length)
                {
                    r.finishTime = raceTime;
                    continue;
                }
                Vector3 target = current.route[r.index];
                r.car.aiTarget = target;
                if (Flat(target - r.car.transform.position).magnitude < 26f)
                {
                    r.index++;
                    if (r.index < current.route.Length)
                    {
                        r.car.aiTarget = current.route[r.index];
                    }
                }
            }
        }

        void UpdateCheckpointVisual()
        {
            if (checkpointRoot == null || current == null) return;
            if (playerIndex >= current.route.Length)
            {
                checkpointRoot.SetActive(false);
                return;
            }
            checkpointRoot.SetActive(true);
            Vector3 p = current.route[playerIndex];
            if (!NomiCity.On) p.y = 0.1f;
            checkpointRoot.transform.position = p;
        }

        void UpdateHud()
        {
            if (hudRoot == null) return;
            int total = current.route.Length;
            progressText.text = "CP " + Mathf.Clamp(playerIndex, 0, total) + "/" + total;
            placeText.text = PlaceString();
            timerText.text = FormatTime(raceTime);
        }

        string PlaceString()
        {
            int place = 1;
            int finishedAhead = 0;
            float playerProgress = PlayerProgress();
            for (int i = 0; i < rivals.Count; i++)
            {
                Racer r = rivals[i];
                if (r == null || r.car == null) continue;
                if (r.finishTime > 0f) { finishedAhead++; continue; }
                float rp = r.index + Mathf.Clamp01(1f - Flat(current.route[Mathf.Min(r.index, current.route.Length - 1)] - r.car.transform.position).magnitude / 260f);
                if (rp > playerProgress) place++;
            }
            playerPlace = place + finishedAhead;
            int total = 1 + rivals.Count;
            return playerPlace + "/" + total;
        }

        float PlayerProgress()
        {
            Vehicle pv = GameManager.I.Player != null ? GameManager.I.Player.CurrentVehicle : null;
            if (pv == null) return 0f;
            Vector3 target = current.route[Mathf.Min(playerIndex, current.route.Length - 1)];
            float d = Flat(target - pv.transform.position).magnitude;
            return playerIndex + Mathf.Clamp01(1f - d / 260f);
        }

        void CompleteRace()
        {
            state = RaceState.Done; Ghost.Done(raceTime);
            resultTimer = 6.5f;
            if (checkpointRoot != null) checkpointRoot.SetActive(false);
            if (GameManager.I != null) GameManager.I.RaceLock = false;

            int place = 1;
            for (int i = 0; i < rivals.Count; i++)
            {
                Racer r = rivals[i];
                if (r != null && r.finishTime > 0f && r.finishTime < raceTime) place++;
            }
            playerPlace = place; if (place <= 3) Weekly.Note(1, 1);
            float share = place <= 1 ? 1f : place == 2 ? 0.6f : place == 3 ? 0.35f : 0.15f;
            int money = Mathf.RoundToInt(current.prize * share);
            int xp = Mathf.RoundToInt(current.xp * share);
            if (GameManager.I != null)
            {
                GameManager.I.AddMoney(money);
                GameManager.I.AddXp(xp);
                GameManager.I.Notify("Yarış bitti · " + place + ". sıra · +$" + money.ToString("N0"), place == 1 ? UITheme.Good : UITheme.Amber);
            }

            string key = "vc_race_best_" + current.id;
            float best = SlotPrefs.GetFloat(key, PlayerPrefs.GetFloat(key, 0f));   // times from before 7.7 were shared by every save
            if (place == 1) { string won = SlotPrefs.GetString("yaris"); if (System.Array.IndexOf(won.Split(','), current.id) < 0) SlotPrefs.SetString("yaris", won.Length > 0 ? won + "," + current.id : current.id); }
            bool record = best <= 0f || raceTime < best;
            if (record)
            {
                SlotPrefs.SetFloat(key, raceTime);
            }
            if (resultText != null)
            {
                resultText.text = (place == 1 ? "KAZANDIN!" : place + ". SIRADA BİTİRDİN") + "   $" + money.ToString("N0");
                resultText.color = place == 1 ? UITheme.Good : UITheme.Amber;
            }
            if (bestText != null)
            {
                bestText.text = record ? "YENİ REKOR · " + FormatTime(raceTime) : "En iyi: " + FormatTime(best);
            }
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx2D(place == 1 ? Sfx.Success : Sfx.Pickup, 0.8f);
                if (money > 0) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.5f, 1.15f);
            }
            ClearRivals();
            state = RaceState.Done;
            if (hudRoot != null && resultTimer > 0f) hudRoot.SetActive(true);
            if (timerText != null) timerText.text = FormatTime(raceTime);
        }

        void Fail(string reason)
        {
            state = RaceState.Done;
            resultTimer = 5f;
            if (GameManager.I != null)
            {
                GameManager.I.RaceLock = false;
                GameManager.I.Notify(reason, UITheme.Bad);
            }
            if (resultText != null)
            {
                resultText.text = "YARIŞ İPTAL";
                resultText.color = UITheme.Bad;
            }
            if (bestText != null) bestText.text = reason;
            ClearRivals();
            if (checkpointRoot != null) checkpointRoot.SetActive(false);
        }

        public void CancelRace(bool silent = false)
        {
            if (state == RaceState.Idle) return;
            state = RaceState.Idle;
            ClearRivals();
            if (checkpointRoot != null) checkpointRoot.SetActive(false);
            if (hudRoot != null) hudRoot.SetActive(false);
            if (GameManager.I != null)
            {
                GameManager.I.RaceLock = false;
                if (!silent) GameManager.I.Notify("Yarış iptal edildi.", UITheme.Muted);
            }
        }

        void ClearRivals()
        {
            for (int i = 0; i < rivals.Count; i++)
            {
                if (rivals[i] != null && rivals[i].car != null) Destroy(rivals[i].car.gameObject);
            }
            rivals.Clear();
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        public static string FormatTime(float t)
        {
            if (t < 0f) t = 0f;
            int minutes = Mathf.FloorToInt(t / 60f);
            int seconds = Mathf.FloorToInt(t - minutes * 60f);
            int tenths = Mathf.FloorToInt((t - Mathf.Floor(t)) * 10f);
            return string.Format("{0:00}:{1:00}.{2}", minutes, seconds, tenths);
        }
    }
}
