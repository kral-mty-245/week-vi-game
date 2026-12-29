using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class NpcManager : MonoBehaviour
    {
        public static NpcManager I;
        public List<Pedestrian> pedestrians = new List<Pedestrian>();
        public List<Pedestrian> hostiles = new List<Pedestrian>();
        public List<Pedestrian> police = new List<Pedestrian>();
        public int maxPedestrians = 210;

        private float spawnTimer;
        private float policeTimer;
        private System.Random rng = new System.Random(31337);

        void Awake() { I = this; }

        void Update()
        {
            if (GameManager.I == null || GameManager.I.Player == null) return;
            if (GameManager.I.Phase != GamePhase.Playing) return;
            StreetCrime.Ensure();
            if (InteriorManager.I != null && InteriorManager.I.Inside && !BigHome.In && !ShopPortals.Inside && !NetSession.HostingOthers) return;   // the street is frozen while the player is indoors (unless friends are out there)
            float dt = Time.deltaTime;
            spawnTimer -= dt;
            policeTimer -= dt;

            bool mirror = NetSession.Mirroring;   // online client: the host's crowd is shown instead
            for (int i = pedestrians.Count - 1; i >= 0; i--)
            {
                Pedestrian p = pedestrians[i];
                if (p == null) { pedestrians.RemoveAt(i); continue; }
                float d = NetSession.NearestPlayerDist(p.transform.position, ShopPortals.StreetPlayerPos);
                if (mirror && !p.hostile && !p.isPolice) { pedestrians.RemoveAt(i); Destroy(p.gameObject); continue; }
                if (d > 190f && !p.hostile && !p.isPolice) { pedestrians.RemoveAt(i); Destroy(p.gameObject); }
            }
            for (int i = hostiles.Count - 1; i >= 0; i--) if (hostiles[i] == null || hostiles[i].IsDead) hostiles.RemoveAt(i);

            int cap = Mathf.RoundToInt(maxPedestrians * CrowdFactor() * Mathf.Min(2f, 0.5f + 0.5f * NetSession.CityPlayers));
            if (mirror) cap = 0;
            if (spawnTimer <= 0f && pedestrians.Count < cap)
            {
                spawnTimer = 0.1f;
                // a thin crowd (after a long drive or a teleport) refills several at a time
                int burst = pedestrians.Count < cap * 0.6f ? 4 : 1;
                for (int b = 0; b < burst; b++) SpawnAmbient();
            }

            if (GameManager.I.PoliceDispatched && !Ferry.Stolen && policeTimer <= 0f)
            {
                int lvl = PoliceLevels.Clamp(GameManager.I.Wanted);
                policeTimer = lvl >= 4 ? 0.9f : 1.8f;
                int alivePolice = 0;
                for (int i = 0; i < pedestrians.Count; i++) if (pedestrians[i] != null && pedestrians[i].isPolice && !pedestrians[i].IsDead) alivePolice++;
                int pending = GameManager.I.Traffic != null ? GameManager.I.Traffic.PendingOfficers() : 0;
                // 1 officer at 1 star, 3 at 2, 5 at 3, 10 at 4, 25 at 5 (squad-car crews count towards it)
                if (alivePolice + pending < PoliceLevels.Officers[lvl])
                {
                    Vector3 pp = ShopPortals.StreetPlayerPos;
                    Vector3 away = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Vector3.forward * (42f + (float)rng.NextDouble() * 30f);
                    Vector3 p = GameManager.I.City != null && !(OrtakoyMap.PlayerInside || NomiCity.On) ? GameManager.I.City.StreetPointNear(pp + away) : pp + away;
                    if (Vector3.Distance(p, pp) < 30f) p = pp + away;
                    SpawnAt(p, true, true, null);
                }
            }
            if (GameManager.I.Wanted <= 0 && police.Count > 0)
            {
                for (int i = police.Count - 1; i >= 0; i--)
                {
                    if (police[i] == null) { police.RemoveAt(i); continue; }
                    if (Vector3.Distance(police[i].transform.position, ShopPortals.StreetPlayerPos) > 65f)
                    {
                        pedestrians.Remove(police[i]);
                        Destroy(police[i].gameObject);
                        police.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>The city's daily rhythm: quiet after midnight, a morning rush, busy days, thinner when it pours.</summary>
        public static float CrowdFactor()
        {
            float h = GameManager.I != null && GameManager.I.DayNight != null ? GameManager.I.DayNight.TimeOfDay : 12f;
            float f;
            if (h < 5f) f = 0.35f;
            else if (h < 7f) f = Mathf.Lerp(0.35f, 0.8f, (h - 5f) / 2f);
            else if (h < 9f) f = 1f;            // morning rush
            else if (h < 17f) f = 0.9f;
            else if (h < 20f) f = 1f;           // evening out
            else f = Mathf.Lerp(1f, 0.45f, (h - 20f) / 4f);
            if (WeatherSystem.I != null && WeatherSystem.I.RainIntensity > 0.5f) f *= 0.65f;
            return f;
        }

        /// <summary>Spawns a crowd around the player in one go (ambient spawning alone fills the streets slowly).</summary>
        public void PopulateInitial()
        {
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.City == null) return;
            Vector3 pp = ShopPortals.StreetPlayerPos;
            int made = 0;
            if (NomiCity.On) { float busy = NomiCity.I.Busy(pp); for (int i = 0; i < 200 && pedestrians.Count < maxPedestrians * 0.6f * busy; i++) { Vector3 np; if (NomiCity.I.PedPoint(pp, rng, 8f, 110f, out np) && SpawnAt(np, false, false, null) != null) made++; } return; }
            for (int attempt = 0; attempt < 400 && made < Mathf.Min(120, Mathf.RoundToInt(maxPedestrians * 0.6f)); attempt++)
            {
                Vector3 p = GameManager.I.City.StreetPointAround(pp, 12f, 135f, rng);
                float d = Vector3.Distance(p, pp);
                if (d < 10f || d > 150f) continue;
                if (SpawnAt(p, false, false, null) != null) made++;
            }
        }

        /// <summary>A police officer on foot (used when a squad car delivers its crew).</summary>
        public Pedestrian SpawnPoliceAt(Vector3 pos)
        {
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out hit, 8f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) pos.y = hit.point.y + 0.05f;
            else pos.y = 0.25f;
            Pedestrian p = SpawnAt(pos, true, true, null);
            return p;
        }

        /// <summary>Beach-goers: a crowd sunbathing and strolling on the big beach, spawned once at game start.</summary>
        public void PopulateBeach(CityGenerator city, int count)
        {
            if (city == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = city.RandomBeachPoint(rng);
                SpawnAt(p, false, false, null);
            }
        }

        /// <summary>Public hook for scripted events (robberies, muggings).</summary>
        /// <summary>QA / events: an ordinary pedestrian at this spot.</summary>
        /// <summary>Somebody with a given look (a bailiff, the driver of that car).</summary>
        public Pedestrian SpawnStyled(Vector3 pos, CharacterStyle style) { return SpawnAt(pos, false, false, style); }
        public Pedestrian SpawnCivilian(Vector3 pos) { return SpawnAt(pos, false, false, null); }

        public Pedestrian SpawnHostile(Vector3 pos, bool police = false)
        {
            if (Calm.On && !police) return null;
            if (pos.y < 0.2f) pos.y = 0.2f;
            Pedestrian p = SpawnAt(pos, true, police, null);
            if (p != null)
            {
                p.hostile = true;
                if (police) p.isPolice = true;
            }
            return p;
        }

        void SpawnAmbient()
        {
            if (NomiCity.On) { Vector3 np; if (NomiCity.I != null && pedestrians.Count < maxPedestrians * NomiCity.I.Busy(ShopPortals.StreetPlayerPos) && NomiCity.I.PedPoint(ShopPortals.StreetPlayerPos, rng, 22f, 110f, out np)) SpawnAt(np, false, false, null); return; }
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null)
            {
                // Ortaköy: pavements and squares of the OSM street map
                Vector3 op;
                if (OrtakoyMap.I.TryPedSpawn(ShopPortals.StreetPlayerPos, rng, out op)) SpawnAt(op, false, false, null);
                return;
            }
            if (GameManager.I.City == null) return;
            // inside one of the big walk-in buildings: people on the player's floor
            int zone = BigBuildingZones.ZoneAt(ShopPortals.StreetPlayerPos);
            if (zone >= 0 && rng.NextDouble() < 0.7)
            {
                Bounds b = BigBuildingZones.Zones[zone];
                Vector3 ip = new Vector3(Mathf.Lerp(b.min.x + 3f, b.max.x - 3f, (float)rng.NextDouble()), ShopPortals.StreetPlayerPos.y + 0.1f, Mathf.Lerp(b.min.z + 3f, b.max.z - 3f, (float)rng.NextDouble()));
                if (Vector3.Distance(ip, ShopPortals.StreetPlayerPos) > 8f) SpawnAt(ip, false, false, null);
                return;
            }
            // the big beach and the far island are not on the street grid: they get their own crowd
            Vector3 zonePoint;
            if (GameManager.I.City.TryZonePoint(ShopPortals.StreetPlayerPos, rng, out zonePoint) || GameManager.I.City.TryNorthPoint(ShopPortals.StreetPlayerPos, rng, out zonePoint))
            {
                SpawnAt(zonePoint, false, false, null);
                return;
            }
            // a pavement point anywhere in a ring around the player (not just on the player's own block), so the crowd
            // is as dense away from the start as it is at the start
            Vector3 pp = NetSession.SpawnFocus(ShopPortals.StreetPlayerPos);
            Vector3 basePos = GameManager.I.City.StreetPointAround(pp, 26f, 135f, rng);
            if (Vector3.Distance(basePos, pp) < 20f || Vector3.Distance(basePos, pp) > 150f) return;
            // now and then someone steps out of a shop door instead of appearing on the pavement
            if (rng.NextDouble() < 0.12)
            {
                ShopInstance s = GameManager.I.City.NearestShop(basePos, 45f);
                if (s != null && s.entrance != Vector3.zero && Vector3.Distance(s.entrance, pp) > 20f) basePos = new Vector3(s.entrance.x, basePos.y, s.entrance.z);
            }
            SpawnAt(basePos, false, false, null);
        }

        /// <summary>True when a person standing at this point would be inside a wall, a prop or a vehicle.</summary>
        static bool Embedded(Vector3 pos)
        {
            int mask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer));
            return Physics.CheckCapsule(pos + Vector3.up * 0.45f, pos + Vector3.up * 1.5f, 0.3f, mask, QueryTriggerInteraction.Ignore);
        }

        Pedestrian SpawnAt(Vector3 pos, bool hostile, bool police, CharacterStyle styleOverride)
        {
            // civilians never appear inside buildings or on the roadway
            if (!hostile && !police && styleOverride == null)
            {
                for (int tries = 0; tries < 4 && Embedded(pos) && !(OrtakoyMap.PlayerInside || NomiCity.On) && BigBuildingZones.ZoneAt(pos) < 0; tries++)
                {
                    if (GameManager.I == null || GameManager.I.City == null) break;
                    pos = GameManager.I.City.StreetPointNear(pos);
                }
                if (Embedded(pos)) return null;
            }
            GameObject go = new GameObject(hostile ? "Gangster" : police ? "Police" : "Pedestrian");
            go.transform.position = pos;
            Pedestrian ped = go.AddComponent<Pedestrian>();
            CharacterStyle style;
            int styleSeed = rng.Next();
            if (styleOverride != null) style = styleOverride;
            else style = CharacterBuilder.RandomStyle(new System.Random(styleSeed), hostile, police);
            ped.Setup(style, hostile, police, pos, rng.Next());
            ped.styleSeed = styleSeed;
            ped.netId = styleOverride == null && !hostile && !police ? NetSession.NewNetId() : (ushort)0;
            pedestrians.Add(ped);
            if (police) this.police.Add(ped);
            if (hostile) hostiles.Add(ped);
            return ped;
        }

        public List<Pedestrian> SpawnHostiles(Vector3 center, int count, bool police = false)
        {
            List<Pedestrian> result = new List<Pedestrian>(); if (Calm.On && !police) return result;
            for (int i = 0; i < count; i++)
            {
                float a = (float)i / count * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float r = 4f + (float)rng.NextDouble() * 7f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 0.05f;
                else p.y = 0.25f;
                Pedestrian ped = SpawnAt(p, !police, police, null);
                if (police) { ped.isPolice = true; ped.hostile = true; }
                result.Add(ped);
            }
            return result;
        }

        /// <summary>A gang member at the west base (hostile, leashed to its turf).</summary>
        public Pedestrian SpawnGang(Vector3 pos)
        {
            if (Calm.On) return null;
            Pedestrian p = SpawnAt(pos, true, false, null);
            if (p != null) { p.homeGang = true; p.Home = pos; p.health = p.maxHealth = 240f; }   // 5.0: gangsters are hard to put down
            return p;
        }

        public void ClearHostiles()
        {
            for (int i = 0; i < hostiles.Count; i++)
            {
                if (hostiles[i] != null && !hostiles[i].IsDead && !hostiles[i].homeGang)
                {
                    pedestrians.Remove(hostiles[i]);
                    Destroy(hostiles[i].gameObject);
                }
            }
            hostiles.RemoveAll(h => h == null || !h.homeGang);
        }

        public void OnGunshot(Vector3 pos)
        {
            if (AnimalManager.I != null) AnimalManager.I.OnGunshot(pos);
            for (int i = 0; i < pedestrians.Count; i++)
            {
                if (pedestrians[i] == null || pedestrians[i].IsDead) continue;
                if (Vector3.Distance(pedestrians[i].transform.position, pos) < 34f)
                    pedestrians[i].OnGunshot(pos);
            }
        }

        public void OnWantedChanged(int wanted)
        {
            if (wanted <= 0)
            {
                for (int i = police.Count - 1; i >= 0; i--)
                {
                    if (police[i] != null)
                    {
                        pedestrians.Remove(police[i]);
                        Destroy(police[i].gameObject);
                    }
                }
                police.Clear();
            }
        }

        public void TickPolice(int wanted)
        {
            if (wanted <= 0) OnWantedChanged(0);
        }

        public void ClearAll()
        {
            for (int i = 0; i < pedestrians.Count; i++) if (pedestrians[i] != null) Destroy(pedestrians[i].gameObject);
            pedestrians.Clear(); hostiles.Clear(); police.Clear();
        }
    }
}
