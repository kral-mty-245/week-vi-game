using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class MissionMarker : MonoBehaviour
    {
        public TextMesh label;
        public WorldTextFit fit;
        public GameObject beam;
        public Color color = Color.cyan;

        public static MissionMarker Create(Transform parent, Vector3 pos, string text, Color color)
        {
            GameObject root = new GameObject("MissionMarker");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            MissionMarker m = root.AddComponent<MissionMarker>();
            m.color = color;
            // Ignore Raycast layer: the third-person camera must not collide with the marker.
            SetLayerRecursive(root, 2);
            GameObject beacon = MeshFactory.Beacon(root.transform, "Beacon", color, 1.8f, 14f);
            beacon.transform.localPosition = Vector3.zero;
            m.beam = beacon;
            GameObject tg = new GameObject("Label");
            tg.transform.SetParent(root.transform, false);
            tg.transform.localPosition = new Vector3(0, 15.5f, 0);
            m.label = tg.AddComponent<TextMesh>();
            m.label.font = UITheme.Display;
            m.label.fontSize = 128;
            m.label.characterSize = 1f;
            m.label.anchor = TextAnchor.MiddleCenter;
            m.label.alignment = TextAlignment.Center;
            m.label.color = color;
            m.label.text = text;
            MeshRenderer mr = tg.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = m.label.font.material;
            m.fit = tg.AddComponent<WorldTextFit>();
            m.fit.Target = new Vector2(11f, 1.7f);
            return m;
        }

        void LateUpdate()
        {
            if (label == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = label.transform.position - cam.transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f) label.transform.rotation = Quaternion.LookRotation(dir);
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            for (int i = 0; i < go.transform.childCount; i++) SetLayerRecursive(go.transform.GetChild(i).gameObject, layer);
        }

        public void SetText(string t)
        {
            if (label == null) return;
            label.text = t;
            if (fit != null) fit.Refit();
        }
        public void SetPosition(Vector3 p) { transform.position = p; }
    }

    public class MissionSystem : MonoBehaviour
    {
        public static MissionSystem I;
        public int CurrentMissionIndex;
        public int CurrentObjectiveIndex;
        public bool Active;
        public bool CompletedAll;
        public bool HasStartMarker { get { return startMarker != null && startMarker.gameObject.activeSelf; } }
        public Vector3 StartMarker { get { return startMarker != null ? startMarker.transform.position : Vector3.zero; } }
        public string StartTitle { get { return CurrentMissionIndex >= 0 && CurrentMissionIndex < GameData.Missions.Count ? GameData.Missions[CurrentMissionIndex].title : ""; } }
        public ObjectiveDef CurrentObjective { get { return currentObjective; } }
        public Vector3 ObjectiveMarker { get { return objectiveMarker != null ? objectiveMarker.transform.position : Vector3.zero; } }
        public bool HasObjectiveMarker { get { return objectiveMarker != null && objectiveMarker.gameObject.activeSelf; } }
        public MissionDef CurrentMission { get { return currentMission; } }

        private MissionDef currentMission;
        private ObjectiveDef currentObjective;
        private MissionMarker startMarker;
        private MissionMarker objectiveMarker;
        private readonly List<Vehicle> missionVehicles = new List<Vehicle>();
        private readonly List<Pedestrian> spawnedHostiles = new List<Pedestrian>();
        private readonly HashSet<Vehicle> countedVehicles = new HashSet<Vehicle>();
        private int killCount;
        private int stealCount;
        private float objectiveTimer;
        private float hudRefreshTimer;
        private float objectiveRunTime;

        void Awake() { I = this; }

        public void BeginCampaign()
        {
            if (GameData.Missions.Count == 0) { CompletedAll = true; Active = false; SetStartMarker(0); return; }
            if (CurrentMissionIndex >= GameData.Missions.Count) { CompletedAll = true; return; }
            Active = false;
            SetStartMarker(CurrentMissionIndex);
            if (GameManager.I != null && GameManager.I.Hud != null)
                GameManager.I.Hud.SetObjective("HİKÂYE", "Yeni bir görev bekliyor. Marker'a git ve E'ye bas.", "");
        }

        void EnsureMarkers()
        {
            if (startMarker == null)
            {
                startMarker = MissionMarker.Create(transform, Vector3.zero, "", UITheme.Cyan);
                startMarker.gameObject.SetActive(false);
            }
            if (objectiveMarker == null)
            {
                objectiveMarker = MissionMarker.Create(transform, Vector3.zero, "", UITheme.Pink);
                objectiveMarker.gameObject.SetActive(false);
            }
        }

        public void SetStartMarker(int index)
        {
            EnsureMarkers();
            if (GameData.Missions.Count == 0) { CompletedAll = true; CurrentMissionIndex = 0; startMarker.gameObject.SetActive(false); return; }
            CurrentMissionIndex = Mathf.Clamp(index, 0, GameData.Missions.Count - 1);
            if (CurrentMissionIndex >= GameData.Missions.Count) { CompletedAll = true; startMarker.gameObject.SetActive(false); return; }
            MissionDef m = GameData.Missions[CurrentMissionIndex];
            startMarker.transform.position = new Vector3(m.start.x, m.start.y + 0.05f, m.start.z);
            startMarker.SetText("GÖREV\n" + m.title.ToUpperInvariant());
            startMarker.gameObject.SetActive(true);
            if (objectiveMarker != null) objectiveMarker.gameObject.SetActive(false);
        }

        public void TryStartNearby()
        {
            if (!HasStartMarker || Active) return;
            if (GameManager.I == null || GameManager.I.Player == null) return;
            if (Vector3.Distance(GameManager.I.Player.transform.position, StartMarker) > 5f) return;
            StartMission(CurrentMissionIndex);
        }

        public void StartMission(int index)
        {
            if (index < 0 || index >= GameData.Missions.Count) return;
            if (Calm.On && GameData.Missions[index].objectives.Exists(o => o.type == ObjectiveType.Kill || o.type == ObjectiveType.Destroy || o.type == ObjectiveType.StealVehicle || o.wanted > 0)) { Calm.Tell("bu görevde şiddet var, açılmaz."); return; }
            CurrentMissionIndex = index;
            currentMission = GameData.Missions[index];
            currentObjective = null;
            CurrentObjectiveIndex = 0;
            Active = true;
            CompletedAll = false;
            killCount = 0; stealCount = 0;
            countedVehicles.Clear();
            if (startMarker != null) startMarker.gameObject.SetActive(false);
            if (objectiveMarker != null) objectiveMarker.gameObject.SetActive(false);
            if (GameManager.I != null && GameManager.I.Hud != null)
                GameManager.I.Hud.SetObjective("BÖLÜM " + currentMission.act + " · " + currentMission.title, currentMission.subtitle, "");
            if (GameManager.I != null && GameManager.I.Cine != null && currentMission.intro != null && currentMission.intro.Count > 0)
            {
                GameManager.I.InCutscene = true;
                GameManager.I.Cine.PlayDialogue(currentMission.intro, () =>
                {
                    if (GameManager.I != null) GameManager.I.InCutscene = false;
                    BeginObjective(0);
                });
            }
            else
            {
                BeginObjective(0);
            }
        }

        void BeginObjective(int index)
        {
            if (!Active || currentMission == null) return;
            CurrentObjectiveIndex = index;
            if (index >= currentMission.objectives.Count)
            {
                CompleteMission();
                return;
            }
            currentObjective = currentMission.objectives[index];
            killCount = 0; stealCount = 0; countedVehicles.Clear();
            objectiveTimer = currentObjective.timeLimit;
            objectiveRunTime = 0;
            HideObjectiveMarker();
            objectiveVehicle = null;
            evadeSafe = 0f;
            if (currentObjective.wanted > 0 && GameManager.I != null) GameManager.I.SetWanted(currentObjective.wanted);

            if (currentObjective.type == ObjectiveType.Kill)
            {
                int count = Mathf.Max(1, currentObjective.count);
                if (currentObjective.targetId == "gangbase")
                {
                    // the gang base keeps its own crew: make sure they are there
                    if (GangBase.I != null) GangBase.I.EnsureCrew();
                }
                else if (GameManager.I != null && GameManager.I.Npcs != null)
                {
                    spawnedHostiles.Clear();
                    spawnedHostiles.AddRange(GameManager.I.Npcs.SpawnHostiles(currentObjective.target, count));
                }
            }
            else if (currentObjective.type == ObjectiveType.StealVehicle)
            {
                if (!string.IsNullOrEmpty(currentObjective.vehicle) && currentObjective.count <= 1) SpawnVehicleBesidePlayer(currentObjective.vehicle);
                else SpawnStealCars();
            }
            else if (currentObjective.type == ObjectiveType.Destroy)
            {
                SpawnFugitive(string.IsNullOrEmpty(currentObjective.vehicle) ? "luxury" : currentObjective.vehicle);
            }
            else if (currentObjective.type == ObjectiveType.Evade)
            {
                SpawnChasers(string.IsNullOrEmpty(currentObjective.vehicle) ? "sedan" : currentObjective.vehicle, Mathf.Max(1, currentObjective.count));
            }
            else if (currentObjective.type == ObjectiveType.EscapeWanted)
            {
                if (currentObjective.wanted <= 0 && GameManager.I != null) GameManager.I.SetWanted(2);
            }

            ShowObjectiveMarkerForCurrent();
            if (GameManager.I != null && GameManager.I.Hud != null)
                GameManager.I.Hud.SetObjective(currentMission.title, ObjectiveText(), ObjectiveProgressText());
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.4f);
        }

        // ------------------------------------------------------------------ vehicle objectives (motorbike, chase, evade)

        /// <summary>The vehicle that was placed next to the player for the current objective (motorbike for the courier job, ...).</summary>
        private Vehicle objectiveVehicle;
        private Vehicle destroyTarget;
        private readonly List<Vehicle> chasers = new List<Vehicle>();
        private float evadeSafe;
        public Vehicle TargetVehicle { get { return currentObjective != null && currentObjective.type == ObjectiveType.Destroy && destroyTarget != null && destroyTarget.IsAlive ? destroyTarget : null; } }
        public List<Vehicle> ChaseCars { get { return chasers; } }

        /// <summary>Puts a vehicle right beside the player (on the nearest clear spot).</summary>
        void SpawnVehicleBesidePlayer(string id)
        {
            if (GameManager.I == null || GameManager.I.Player == null) return;
            Transform pt = GameManager.I.Player.transform;
            Vector3[] offsets = { pt.right * 3.4f + pt.forward * 1.5f, -pt.right * 3.4f + pt.forward * 1.5f, pt.forward * 5.5f, -pt.forward * 5.5f, pt.right * 6f, -pt.right * 6f };
            Vector3 pos = pt.position + offsets[0];
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 c = pt.position + offsets[i];
                RaycastHit gh;
                if (!Physics.Raycast(c + Vector3.up * 3f, Vector3.down, out gh, 8f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) continue;
                c.y = gh.point.y + 0.15f;
                if (Physics.CheckBox(c + Vector3.up * 0.9f, new Vector3(1.1f, 0.7f, 2.4f), Quaternion.Euler(0f, pt.eulerAngles.y, 0f), ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) continue;
                pos = c;
                break;
            }
            objectiveVehicle = GameManager.I.Traffic != null ? GameManager.I.Traffic.SpawnMissionVehicle(id, pos, pt.eulerAngles.y + 90f) : null;
            if (objectiveVehicle != null) missionVehicles.Add(objectiveVehicle);
        }

        /// <summary>A fleeing target vehicle on the street grid, ahead of the player, driving the roads like normal traffic - only faster.</summary>
        void SpawnFugitive(string id)
        {
            if (GameManager.I == null || GameManager.I.Traffic == null || GameManager.I.Player == null) return;
            Vector3 p = GameManager.I.Player.transform.position;
            if (CityGenerator.UsingNew)
            {
                Vector3 fw = GameManager.I.Player.transform.forward; fw.y = 0f;
                Vector3 lane, dir;
                if (CityGenerator.LaneNear(p + fw.normalized * 85f, fw, out lane, out dir))
                {
                    destroyTarget = GameManager.I.Traffic.SpawnMissionVehicle(id, lane + Vector3.up * 0.15f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
                    if (destroyTarget == null) return;
                    destroyTarget.isAI = true;
                    destroyTarget.health = destroyTarget.maxHealth = 170f;
                    GameManager.I.Traffic.PutOnStreets(destroyTarget, 19f);
                    GameManager.I.Traffic.traffic.Add(destroyTarget);
                    missionVehicles.Add(destroyTarget);
                    if (GameManager.I != null) GameManager.I.Notify("Hedef araç yola çıktı!", UITheme.Pink);
                    return;
                }
            }
            float x = Mathf.Round(p.x / 60f) * 60f + 3.2f;
            float z = Mathf.Clamp(p.z + 85f, -430f, GameData.CityMaxZ - 50f);
            destroyTarget = GameManager.I.Traffic.SpawnMissionVehicle(id, new Vector3(x, 0.15f, z), 0f);
            if (destroyTarget == null) return;
            destroyTarget.isAI = true;
            destroyTarget.cruise = true;
            destroyTarget.aiSpeed = 19f;
            destroyTarget.aiTarget = new Vector3(x, 0.15f, Mathf.Clamp(z + 120f, -470f, GameData.CityMaxZ - 10f));
            destroyTarget.health = destroyTarget.maxHealth = 170f;
            GameManager.I.Traffic.traffic.Add(destroyTarget);
            missionVehicles.Add(destroyTarget);
            if (GameManager.I != null) GameManager.I.Notify("Hedef araç yola çıktı!", UITheme.Pink);
        }

        void SpawnChasers(string id, int count)
        {
            chasers.Clear();
            if (GameManager.I == null || GameManager.I.Traffic == null || GameManager.I.Player == null) return;
            Vector3 p = GameManager.I.Player.transform.position;
            for (int i = 0; i < count; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                float x = Mathf.Round((p.x + side * 60f) / 60f) * 60f + 3.2f;
                float z = Mathf.Clamp(p.z - 90f - i * 25f, -450f, GameData.CityMaxZ - 30f);
                Vector3 spawnAt = new Vector3(x, 0.15f, z); float spawnYaw = 0f;
                if (CityGenerator.UsingNew)
                {
                    Vector3 lane, dir, back = GameManager.I.Player.transform.forward; back.y = 0f;
                    if (CityGenerator.LaneNear(p - back.normalized * (90f + i * 25f), back, out lane, out dir)) { spawnAt = lane + Vector3.up * 0.15f; spawnYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }
                }
                Vehicle v = GameManager.I.Traffic.SpawnMissionVehicle(id, spawnAt, spawnYaw);
                if (v == null) continue;
                v.isAI = true;
                v.roadChase = true;
                v.aiSpeed = 21f;
                v.aiTarget = p;
                chasers.Add(v);
                missionVehicles.Add(v);
            }
            if (GameManager.I != null) GameManager.I.Notify("Araçlar peşinde!", UITheme.Bad);
        }

        void UpdateVehicleObjectives(float dt, Vector3 p)
        {
            if (currentObjective.type == ObjectiveType.Destroy)
            {
                if (destroyTarget == null || !destroyTarget.IsAlive) { AdvanceObjective(); return; }
                if (Vector3.Distance(p, destroyTarget.transform.position) > 340f) { FailMission("Hedef kaçtı."); return; }
            }
            else if (currentObjective.type == ObjectiveType.Evade)
            {
                int alive = 0;
                float nearest = 9999f;
                for (int i = 0; i < chasers.Count; i++)
                {
                    Vehicle v = chasers[i];
                    if (v == null || !v.IsAlive) continue;
                    alive++;
                    v.aiTarget = p;
                    v.roadChase = true;
                    nearest = Mathf.Min(nearest, Vector3.Distance(p, v.transform.position));
                }
                if (alive == 0) { AdvanceObjective(); return; }
                // far enough away for a few seconds counts as having shaken them off
                evadeSafe = nearest > 170f ? evadeSafe + dt : 0f;
                if (evadeSafe > 4f) AdvanceObjective();
            }
            else if (currentObjective.type == ObjectiveType.StealVehicle && objectiveVehicle != null && objectiveMarker != null && objectiveMarker.gameObject.activeSelf)
            {
                objectiveMarker.transform.position = objectiveVehicle.transform.position + Vector3.up * 0.05f;
            }
        }

        void SpawnStealCars()
        {
            if (GameManager.I == null || GameManager.I.Traffic == null) return;
            int count = Mathf.Max(1, currentObjective.count);
            string id = string.IsNullOrEmpty(currentObjective.vehicle) ? "super" : currentObjective.vehicle;
            for (int i = 0; i < count; i++)
            {
                float x = currentObjective.target.x - 10f + i * 10f;
                float z = currentObjective.target.z - 12f;
                Vehicle v = GameManager.I.Traffic.SpawnMissionVehicle(id, new Vector3(x, 0.16f, z), 0f);
                if (v != null) missionVehicles.Add(v);
            }
        }

        void ShowObjectiveMarkerForCurrent()
        {
            if (currentObjective == null) return;
            bool show = currentObjective.type == ObjectiveType.Goto || currentObjective.type == ObjectiveType.Interact ||
                        currentObjective.type == ObjectiveType.Kill || currentObjective.type == ObjectiveType.StealVehicle ||
                        currentObjective.type == ObjectiveType.EscapeWanted || currentObjective.type == ObjectiveType.BuyProperty;
            if (!show) return;
            EnsureMarkers();
            objectiveMarker.transform.position = new Vector3(currentObjective.target.x, currentObjective.target.y + 0.05f, currentObjective.target.z);
            if (currentObjective.type == ObjectiveType.StealVehicle && objectiveVehicle != null) objectiveMarker.transform.position = objectiveVehicle.transform.position + Vector3.up * 0.05f;
            string label = currentObjective.type == ObjectiveType.Kill ? "HEDEF" :
                currentObjective.type == ObjectiveType.EscapeWanted ? "KAÇ" :
                currentObjective.type == ObjectiveType.StealVehicle ? "ARAÇ" : "HEDEF";
            objectiveMarker.SetText(label + "\n" + currentObjective.text);
            objectiveMarker.gameObject.SetActive(true);
        }

        void HideObjectiveMarker()
        {
            if (objectiveMarker != null) objectiveMarker.gameObject.SetActive(false);
        }

        string ObjectiveText()
        {
            if (currentObjective == null) return "";
            if (currentObjective.type == ObjectiveType.Kill) return currentObjective.text + "  (" + killCount + "/" + currentObjective.count + ")";
            if (currentObjective.type == ObjectiveType.StealVehicle && currentObjective.count > 1) return currentObjective.text + "  (" + stealCount + "/" + currentObjective.count + ")";
            return currentObjective.text;
        }

        string ObjectiveProgressText()
        {
            if (currentObjective == null) return "";
            if (currentObjective.type == ObjectiveType.Destroy && TargetVehicle != null && GameManager.I != null && GameManager.I.Player != null)
                return Mathf.CeilToInt(objectiveTimer) + " sn   -   hedef " + Mathf.RoundToInt(Vector3.Distance(GameManager.I.Player.transform.position, TargetVehicle.transform.position)) + " m";
            if (currentObjective.timeLimit > 0) return Mathf.CeilToInt(objectiveTimer) + " sn";
            if (currentObjective.type == ObjectiveType.Kill) return killCount + " / " + currentObjective.count;
            if (currentObjective.type == ObjectiveType.StealVehicle) return stealCount + " / " + currentObjective.count;
            return "";
        }

        void Update()
        {
            if (!Active || currentMission == null || currentObjective == null) return;
            if (GameManager.I == null || GameManager.I.Player == null) return;
            if (GameManager.I.Phase != GamePhase.Playing && GameManager.I.Phase != GamePhase.Cutscene) return;

            Vector3 p = GameManager.I.Player.transform.position;
            float dt = Time.deltaTime;
            objectiveRunTime += dt;
            if (currentObjective.timeLimit > 0f)
            {
                objectiveTimer -= dt;
                if (objectiveTimer <= 0f) { FailMission("Süre doldu."); return; }
            }

            // rebuilding the objective strings every frame allocated garbage and re-triggered the HUD pulse constantly
            hudRefreshTimer -= dt;
            if (hudRefreshTimer <= 0f && GameManager.I.Hud != null)
            {
                hudRefreshTimer = currentObjective.timeLimit > 0f ? 0.25f : 0.5f;
                GameManager.I.Hud.SetObjective(currentMission.title, ObjectiveText(), ObjectiveProgressText());
            }

            UpdateVehicleObjectives(dt, p);
            if (!Active || currentObjective == null) return;
            switch (currentObjective.type)
            {
                case ObjectiveType.Goto:
                    if (Vector3.Distance(p, currentObjective.target) <= currentObjective.radius) AdvanceObjective();
                    break;
                case ObjectiveType.Kill:
                    if (killCount >= currentObjective.count) AdvanceObjective();
                    break;
                case ObjectiveType.StealVehicle:
                    if (GameManager.I.Player.CurrentVehicle != null)
                    {
                        Vehicle v = GameManager.I.Player.CurrentVehicle;
                        if (v.missionTarget && !countedVehicles.Contains(v))
                        {
                            countedVehicles.Add(v);
                            stealCount++;
                            if (GameManager.I.Hud != null) GameManager.I.Hud.SetObjective(currentMission.title, ObjectiveText(), ObjectiveProgressText());
                            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f);
                            if (stealCount >= currentObjective.count) AdvanceObjective();
                        }
                    }
                    break;
                case ObjectiveType.EscapeWanted:
                    if (GameManager.I.Wanted <= 0) AdvanceObjective();
                    break;
                case ObjectiveType.BuyProperty:
                    if (GameManager.I.Economy != null && GameManager.I.Economy.OwnsAnyProperty()) AdvanceObjective();
                    break;
                case ObjectiveType.BuyStock:
                    if (GameManager.I.Economy != null)
                    {
                        int shares = GameManager.I.Economy.SharesOf(string.IsNullOrEmpty(currentObjective.targetId) ? "vega_holdings" : currentObjective.targetId);
                        if (shares >= currentObjective.count) AdvanceObjective();
                    }
                    break;
                case ObjectiveType.WaitProfit:
                    if (GameManager.I.Economy != null)
                    {
                        if (GameManager.I.Economy.PortfolioProfit >= currentObjective.count || (objectiveRunTime > 45f && GameManager.I.Economy.TotalShares > 0))
                            AdvanceObjective();
                    }
                    break;
                case ObjectiveType.PhoneApp:
                    if (GameManager.I.Phone != null)
                    {
                        string app = string.IsNullOrEmpty(currentObjective.appId) ? "bank" : currentObjective.appId;
                        if (GameManager.I.Phone.LastOpenedApp == app) AdvanceObjective();
                    }
                    break;
                case ObjectiveType.CareerShift:
                    if (GameManager.I.Careers != null && GameManager.I.Careers.LastShiftServed >= currentObjective.count) AdvanceObjective();
                    break;
            }
        }

        public void InteractNearby()
        {
            if (!Active || currentObjective == null) return;
            if (currentObjective.type != ObjectiveType.Interact) return;
            if (GameManager.I.Player == null) return;
            if (Vector3.Distance(GameManager.I.Player.transform.position, currentObjective.target) > Mathf.Max(3.3f, currentObjective.radius + 0.8f)) return;
            AdvanceObjective();
        }

        public void OnKill(Pedestrian p)
        {
            if (!Active || currentObjective == null || currentObjective.type != ObjectiveType.Kill) return;
            bool gangObjective = currentObjective.targetId == "gangbase";
            if (p != null && p.hostile && p.homeGang == gangObjective)
            {
                killCount++;
                if (GameManager.I.Hud != null) GameManager.I.Hud.SetObjective(currentMission.title, ObjectiveText(), ObjectiveProgressText());
            }
        }

        void AdvanceObjective()
        {
            if (!Active || currentMission == null) return;
            if (GameManager.I.Hud != null) GameManager.I.Hud.PulseObjective();
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.55f);
            if (CurrentObjectiveIndex + 1 >= currentMission.objectives.Count)
            {
                CompleteMission();
                return;
            }
            BeginObjective(CurrentObjectiveIndex + 1);
        }

        void CompleteMission()
        {
            if (!Active) return;
            Active = false;
            MissionDef done = currentMission;
            if (GameManager.I != null)
            {
                GameManager.I.AddMoney(done.rewardMoney);
                GameManager.I.AddXp(done.rewardXp);
                GameManager.I.TotalMissions++;
                if (!string.IsNullOrEmpty(done.unlockCareer) && GameManager.I.Careers != null)
                    GameManager.I.Careers.Unlock(done.unlockCareer);
                if (!string.IsNullOrEmpty(done.rewardWeapon) && GameManager.I.Player != null && GameManager.I.Player.Combat != null)
                    GameManager.I.Player.Combat.AddWeapon(done.rewardWeapon);
                GameManager.I.ClearWanted();
                GameManager.I.SaveGame(false);
            }
            HideObjectiveMarker();
            if (GameManager.I.Npcs != null) GameManager.I.Npcs.ClearHostiles();
            spawnedHostiles.Clear();
            CleanupMissionVehicles();
            killCount = 0; stealCount = 0;
            if (GameManager.I.Hud != null) GameManager.I.Hud.ShowMissionComplete(done.title, done.rewardMoney, done.rewardXp);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.8f);
            StartCoroutine(CompleteRoutine(done));
        }

        IEnumerator CompleteRoutine(MissionDef done)
        {
            yield return new WaitForSeconds(1.2f);
            if (done.outro != null && done.outro.Count > 0 && GameManager.I.Cine != null)
            {
                GameManager.I.InCutscene = true;
                GameManager.I.Cine.PlayDialogue(done.outro, () =>
                {
                    if (GameManager.I != null) GameManager.I.InCutscene = false;
                });
                yield return new WaitForSeconds(done.outro.Count * 2.7f + 0.5f);
            }
            if (done.finale)
            {
                yield return new WaitForSeconds(1.5f);
                if (GameManager.I != null && GameManager.I.UI != null) GameManager.I.UI.ShowEnding();
                yield break;
            }
            CurrentMissionIndex++;
            if (CurrentMissionIndex >= GameData.Missions.Count)
            {
                CompletedAll = true;
                if (GameManager.I != null && GameManager.I.UI != null) GameManager.I.UI.ShowEnding();
            }
            else
            {
                SetStartMarker(CurrentMissionIndex);
            }
            yield return null;
        }

        void CleanupMissionVehicles()
        {
            for (int i = 0; i < missionVehicles.Count; i++)
            {
                if (missionVehicles[i] != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle != missionVehicles[i])
                    Destroy(missionVehicles[i].gameObject);
            }
            missionVehicles.Clear();
            chasers.Clear();
            destroyTarget = null;
            objectiveVehicle = null;
        }

        public void FailMission(string reason)
        {
            if (!Active) return;
            Active = false;
            CurrentObjectiveIndex = 0;
            HideObjectiveMarker();
            if (GameManager.I.Npcs != null) GameManager.I.Npcs.ClearHostiles();
            spawnedHostiles.Clear();
            CleanupMissionVehicles();
            if (GameManager.I.Hud != null) GameManager.I.Hud.ShowMissionFailed(reason);
            if (GameManager.I != null) GameManager.I.Notify("Görev başarısız: " + reason, UITheme.Bad);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Fail, 0.7f);
            CurrentMissionIndex = Mathf.Clamp(CurrentMissionIndex, 0, GameData.Missions.Count - 1);
            SetStartMarker(CurrentMissionIndex);
        }

        public void OnPlayerRespawn()
        {
            if (Active) FailMission("Yaralandın.");
        }

        public void Restore(int index, int objective, bool active)
        {
            if (index < 0 || index >= GameData.Missions.Count) { CompletedAll = true; return; }
            CurrentMissionIndex = index;
            CurrentObjectiveIndex = Mathf.Clamp(objective, 0, GameData.Missions[index].objectives.Count - 1);
            currentMission = GameData.Missions[index];
            if (active)
            {
                Active = true;
                BeginObjective(CurrentObjectiveIndex);
            }
            else
            {
                Active = false;
                SetStartMarker(index);
            }
        }

        /// <summary>Re-enters the campaign after loading a save.</summary>
        public void ResumeFromSave()
        {
            if (CurrentMissionIndex < 0 || CurrentMissionIndex >= GameData.Missions.Count)
            {
                CompletedAll = true;
                return;
            }
            Restore(CurrentMissionIndex, CurrentObjectiveIndex, Active);
        }

        public void ClearAllMarkers()
        {
            if (startMarker != null) startMarker.gameObject.SetActive(false);
            if (objectiveMarker != null) objectiveMarker.gameObject.SetActive(false);
        }
    }
}
