using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Random street trouble so the city reacts while you drive around: armed
    /// robberies, an armored truck to crack open and muggings in progress.
    /// </summary>
    public class CityEvents : MonoBehaviour
    {
        public static CityEvents I;

        public float MinInterval = 55f;
        public float MaxInterval = 105f;

        private float timer;
        private float eventTime;
        private float eventLimit;
        private System.Random rng = new System.Random(9091);

        private string kind;
        private MissionMarker marker;
        private readonly List<Pedestrian> targets = new List<Pedestrian>();
        private Vehicle truck;
        private int reward;
        private int xpReward;
        private string title;

        public bool EventActive { get { return kind != null; } }

        public void Init()
        {
            I = this;
            timer = 35f;
        }

        void Update()
        {
            if (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) return;
            if (GameManager.I.Player == null) return;

            if (kind != null)
            {
                TickEvent(Time.deltaTime);
                return;
            }
            if (StoryMode.InMission) return;   // nothing new starts in the middle of a story mission

            timer -= Time.deltaTime;
            if (timer > 0f) return;

            if (OrtakoyMap.GameMode) { timer = 20f; return; }   // no gangs in the quarter (and these spots are laid out for the flat city)
            if (GameManager.I.IsModalOpen) { timer = 6f; return; }
            if (StreetRaceSystem.I != null && StreetRaceSystem.I.Racing) { timer = 15f; return; }
            if (GameManager.I.Missions != null && GameManager.I.Missions.Active) { timer = 20f; return; }

            timer = Mathf.Lerp(MinInterval, MaxInterval, (float)rng.NextDouble());
            SpawnRandomEvent();
        }

        void SpawnRandomEvent()
        {
            double roll = Calm.On ? 1.0 : rng.NextDouble();
            if (roll < 0.32) StartRobbery();
            else if (roll < 0.52) StartArmoredTruck();
            else if (roll < 0.74) StartMugging();
            else StartHelp();
        }

        Vector3 SpotNearPlayer(float min, float max)
        {
            Vector3 pp = GameManager.I.Player.transform.position;
            if (NomiCity.On && NomiCity.I != null) { Vector3 np; if (NomiCity.I.PedPoint(pp, rng, min, max, out np) || NomiCity.I.PedPoint(pp, rng, min, max * 4f, out np)) return np; return NomiCity.Spawn; }   // on a pavement, never in the sea
            Vector3 p = GameManager.I.City != null ? GameManager.I.City.StreetPointNear(pp) : pp + Vector3.forward * 40f;
            if (Vector3.Distance(p, pp) < min || Vector3.Distance(p, pp) > max)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                p = pp + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (min + (float)rng.NextDouble() * (max - min));
            }
            p.y = 0.2f;
            return p;
        }

        void StartRobbery()
        {
            Vector3 pos = SpotNearPlayer(55f, 120f);
            kind = "robbery";
            title = "SİLAHLI SOYGUN";
            reward = 1400 + rng.Next(900);
            xpReward = 130;
            eventLimit = 130f;
            eventTime = 0f;

            marker = MissionMarker.Create(transform, pos + Vector3.up * 0.1f, title + "  ·  $" + reward.ToString("N0"), new Color(1f, 0.28f, 0.3f));
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = pos + new Vector3((float)rng.NextDouble() * 4f - 2f, 0f, (float)rng.NextDouble() * 4f - 2f);
                Pedestrian ped = NpcManager.I != null ? NpcManager.I.SpawnHostile(p) : null;
                if (ped != null) targets.Add(ped);
            }
            if (targets.Count == 0) { Cleanup(); return; }
            GameManager.I.Notify("SİLAHLI SOYGUN! Kırmızı işaretteki çeteyi durdur.", UITheme.Bad);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.35f);
        }

        void StartMugging()
        {
            Vector3 pos = SpotNearPlayer(35f, 80f);
            kind = "mugging";
            title = "SALDIRI";
            reward = 450 + rng.Next(350);
            xpReward = 60;
            eventLimit = 95f;
            eventTime = 0f;

            marker = MissionMarker.Create(transform, pos + Vector3.up * 0.1f, title + "  ·  $" + reward.ToString("N0"), new Color(1f, 0.75f, 0.2f));
            Pedestrian ped = NpcManager.I != null ? NpcManager.I.SpawnHostile(pos) : null;
            if (ped != null) targets.Add(ped);
            else { Cleanup(); return; }
            GameManager.I.Notify("Birine saldırıyorlar! İşarete git.", UITheme.Amber);
        }

        Pedestrian helpee; float helpHold;

        /// <summary>Someone sits hurt on the pavement; hold E next to them to help (good deed: profile up).</summary>
        void StartHelp()
        {
            Vector3 pos = SpotNearPlayer(40f, 95f);
            kind = "help";
            title = "YARDIM LAZIM";
            reward = 150 + rng.Next(200);
            xpReward = 50;
            eventLimit = 120f;
            eventTime = 0f;
            helpHold = 0f;
            helpee = NpcManager.I != null ? NpcManager.I.SpawnCivilian(pos) : null;
            if (helpee == null) { Cleanup(); return; }
            helpee.enabled = false;
            if (helpee.rig != null && helpee.rig.anim != null) helpee.rig.anim.SetSeated(true);
            marker = MissionMarker.Create(transform, pos + Vector3.up * 0.1f, title, new Color(0.45f, 1f, 0.55f));
            GameManager.I.Notify("Yerde yaralı biri var. Yanına git, E basılı tut.", UITheme.Good);
        }

        void StartArmoredTruck()
        {
            Vector3 pos = SpotNearPlayer(60f, 130f);
            kind = "truck";
            title = "ZIRHLI ARAÇ";
            reward = 2600 + rng.Next(1200);
            xpReward = 180;
            eventLimit = 180f;
            eventTime = 0f;

            float yaw = (float)rng.NextDouble() * 360f;
            truck = VehicleFactory.Spawn("truck", pos, yaw, false, false);
            if (truck == null) { Cleanup(); return; }
            truck.missionTarget = true;
            truck.health = 380f;
            truck.maxHealth = 380f;
            marker = MissionMarker.Create(transform, pos + Vector3.up * 0.1f, title + "  ·  $" + reward.ToString("N0"), new Color(1f, 0.85f, 0.3f));
            GameManager.I.Notify("Zırhlı para aracı tespit edildi. Patlat ve parayı al.", UITheme.Amber);
        }

        void TickEvent(float dt)
        {
            eventTime += dt;

            if (kind == "help")
            {
                if (helpee == null) { Cleanup(); return; }
                if (helpee.rig != null && helpee.rig.anim != null) helpee.rig.anim.PlayGesture(CharacterAnimator.Gesture.Hurt, 0.5f);
                PlayerController pl = GameManager.I.Player;
                bool near = pl.CurrentVehicle == null && Vector3.Distance(pl.transform.position, helpee.transform.position) < 2.6f;
                if (near && GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("[E] basılı tut: yardım et  " + Mathf.RoundToInt(helpHold / 2.5f * 100f) + "%");
                if (near && GInput.GetKey(KeyCode.E)) helpHold += dt; else helpHold = Mathf.Max(0f, helpHold - dt);
                if (helpHold >= 2.5f)
                {
                    if (GameManager.I.Hud != null) GameManager.I.Hud.SetPrompt("");
                    Subtitles.Say("Yaralı", "Allah razı olsun, çok sağ ol!", UITheme.Good);
                    helpee.enabled = true;
                    if (helpee.rig != null && helpee.rig.anim != null) helpee.rig.anim.SetSeated(false);
                    helpee = null;
                    CompleteEvent("Yardım ettin");
                    return;
                }
            }
            else             if (kind == "truck")
            {
                if (truck == null || !truck.IsAlive)
                {
                    CompleteEvent("Zırhlı araç parçalandı");
                    return;
                }
                if (marker != null) marker.SetPosition(truck.transform.position + Vector3.up * 0.1f);
            }
            else
            {
                for (int i = targets.Count - 1; i >= 0; i--)
                {
                    if (targets[i] == null || targets[i].IsDead) targets.RemoveAt(i);
                }
                if (targets.Count == 0)
                {
                    CompleteEvent(kind == "robbery" ? "Soygun engellendi" : "Saldırgan etkisiz");
                    return;
                }
            }

            if (eventTime > eventLimit)
            {
                if (kind == "robbery") GameManager.I.Notify("Soyguncular kaçtı.", UITheme.Muted);
                else GameManager.I.Notify("Fırsat kaçtı.", UITheme.Muted);
                Cleanup();
            }
        }

        void CompleteEvent(string label)
        {
            if (GameManager.I != null)
            {
                GameManager.I.AddMoney(reward);
                GameManager.I.AddXp(xpReward);
                GameManager.I.Notify(label + " · +$" + reward.ToString("N0"), UITheme.Good);
                if (kind != "truck") SocialFeed.AboutPlayer(kind == "help" ? "{N} yerde kalan birine yardım etti, helal olsun" : "{N} soyguncuları tek başına durdurdu! Kahraman");
                if (kind != "truck") Justice.AddProfile(kind == "help" ? 4f : 3f, kind == "help" ? "Yardım ettin: profilin iyileşti" : "Şehri korudun: profilin iyileşti");
            }
            if (AudioManager.I != null)
            {
                AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f);
                AudioManager.I.PlaySfx2D(Sfx.Cash, 0.45f, 1.1f);
            }
            Cleanup();
        }

        public void ResetEvents()
        {
            Cleanup();
            timer = 30f;
        }

        void Cleanup()
        {
            timer = Mathf.Lerp(MinInterval, MaxInterval, (float)rng.NextDouble());
            if (marker != null) Destroy(marker.gameObject);
            marker = null;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] != null) targets[i].Despawn();
            }
            targets.Clear();
            if (truck != null) Destroy(truck.gameObject);
            truck = null;
            if (helpee != null) { helpee.enabled = true; helpee.Despawn(); helpee = null; }
            if (GameManager.I != null && GameManager.I.Hud != null && kind == "help") GameManager.I.Hud.SetPrompt("");
            kind = null;
        }
    }
}
