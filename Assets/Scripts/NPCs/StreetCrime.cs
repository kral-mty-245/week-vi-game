using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.10: very rarely an ordinary pedestrian commits a crime near the player — steals a parked car or robs a shop.
    /// Only one at a time, every few minutes at most. Stop them (knock them down / corner them) for a reward.
    /// </summary>
    public class StreetCrime : MonoBehaviour
    {
        public static StreetCrime I;
        public static Pedestrian Active;
        float next;

        public static void Ensure()
        {
            if (I != null) return;
            I = new GameObject("StreetCrime").AddComponent<StreetCrime>();
        }

        void Start()
        {
            next = Random.Range(150f, 260f);
            if (System.Environment.CommandLine.IndexOf("-vcCrimeSoon") >= 0) next = 10f;
        }

        void Update()
        {
            GameManager gm = GameManager.I;
            if (gm == null || gm.Player == null || gm.Phase != GamePhase.Playing) return;
            if (gm.OnlineMode && NetSession.I != null && !NetSession.I.IsHost) return;
            WatchPlayerCar(gm);
            if (Active != null)
            {
                if (Active.IsDead || !Active.IsCriminal) Active = null;
                return;
            }
            next -= Time.deltaTime;
            if (next > 0f) return;
            next = Random.Range(170f, 320f);
            if (gm.Wanted > 0 || (OrtakoyMap.PlayerInside || NomiCity.On) || (InteriorManager.I != null && InteriorManager.I.Inside) || gm.Player.IsSwimming) return;
            TryStart(Random.value < 0.55f ? 0 : 1);
        }

        // ---- 4.10: very rarely someone tries to steal the car the player just left
        public static Pedestrian CarThief;
        Vehicle rolledFor; float rolledAt = -1f, ownCooldownUntil;
        const float OwnTheftChance = 0.05f;   // per exit

        void WatchPlayerCar(GameManager gm)
        {
            if (CarThief != null) { if (CarThief.IsDead || !CarThief.IsCriminal) CarThief = null; else return; }
            Vehicle v = Vehicle.LastPlayerCar;
            if (v == null || !v.IsAlive || v.driver != null || v.missionTarget || gm.Player.CurrentVehicle != null) return;
            if (v == rolledFor && rolledAt >= Vehicle.LastExitTime) return;   // one roll per exit
            if (Time.time - Vehicle.LastExitTime < 10f) return;
            float d = Vector3.Distance(v.transform.position, gm.Player.transform.position);
            if (d < 30f || d > 150f) return;   // walked away from it, still in the area
            if (v.rb != null && v.rb.linearVelocity.sqrMagnitude > 1f) return;
            rolledFor = v; rolledAt = Time.time;
            bool forced = System.Environment.CommandLine.IndexOf("-vcOwnTheft") >= 0;
            if (!forced && (Time.time < ownCooldownUntil || gm.Wanted > 0 || Random.value > OwnTheftChance)) return;
            if (StartOwnTheft(v, Random.value < 0.5f) != null) ownCooldownUntil = Time.time + 600f;
        }

        /// <summary>Sends a thief to the player's car (succeeds = the lock gives). Returns the thief or null.</summary>
        public static Pedestrian StartOwnTheft(Vehicle v, bool succeeds)
        {
            GameManager gm = GameManager.I;
            if (gm == null || gm.Player == null || NpcManager.I == null || v == null) return null;
            Vector3 pp = gm.Player.transform.position, cp = v.transform.position;
            Pedestrian pick = null; float bd = 55f * 55f;
            List<Pedestrian> peds = NpcManager.I.pedestrians;
            for (int i = 0; i < peds.Count; i++)
            {
                Pedestrian p = peds[i];
                if (p == null || p.hostile || p.isPolice || p.IsDead || p.IsCriminal || p.Ragdolled || p.Brawling) continue;
                if ((p.transform.position - pp).sqrMagnitude < 25f * 25f) continue;
                float dd = (p.transform.position - cp).sqrMagnitude;
                if (dd < bd) { bd = dd; pick = p; }
            }
            if (pick == null)
            {
                // nobody around: someone walks up from the far side of the car
                Vector3 away = cp - pp; away.y = 0f;
                away = away.sqrMagnitude > 1f ? away.normalized : Vector3.forward;
                for (int k = 0; k < 6 && pick == null; k++)
                {
                    Vector3 s = cp + Quaternion.Euler(0f, (k - 2.5f) * 30f, 0f) * away * 22f;
                    if ((s - pp).sqrMagnitude < 25f * 25f) continue;
                    s.y = 0.3f;
                    if (Physics.CheckSphere(s + Vector3.up, 0.5f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) continue;
                    pick = NpcManager.I.SpawnCivilian(s);
                }
            }
            if (pick == null) return null;
            pick.BeginCarTheft(v, true, succeeds);
            CarThief = pick;
            return pick;
        }

        /// <summary>0 = car theft, 1 = shop robbery. Returns the criminal or null.</summary>
        public static Pedestrian TryStart(int kind)
        {
            GameManager gm = GameManager.I;
            if (gm == null || gm.Player == null || NpcManager.I == null) return null;
            Vector3 pp = gm.Player.transform.position;
            List<Pedestrian> peds = NpcManager.I.pedestrians;
            int start = Random.Range(0, Mathf.Max(1, peds.Count));
            for (int k = 0; k < peds.Count; k++)
            {
                Pedestrian p = peds[(start + k) % peds.Count];
                if (p == null || p.hostile || p.isPolice || p.IsDead || p.IsCriminal || p.Ragdolled || p.Brawling) continue;
                float d = Vector3.Distance(p.transform.position, pp);
                if (d < 22f || d > 75f) continue;
                if (kind == 0)
                {
                    Vehicle car = ParkedNear(p.transform.position, pp);
                    if (car == null) continue;
                    p.BeginCarTheft(car);
                }
                else
                {
                    ShopInstance s = ShopNear(p.transform.position, pp);
                    if (s == null) continue;
                    p.BeginRobbery(s);
                }
                Active = p;
                return p;
            }
            return null;
        }

        static Vehicle ParkedNear(Vector3 near, Vector3 player)
        {
            // any car standing at the kerb with nobody in it (the parked ones, cars left by the traffic / missions)
            Vehicle best = null; float bd = 40f * 40f;
            List<Vehicle> list = Vehicle.All;
            for (int i = 0; i < list.Count; i++)
            {
                Vehicle v = list[i];
                if (v == null || !v.IsAlive || v.driver != null || v.claimed || v.missionTarget || v.def == null || v.def.boat || v.def.cls == VehicleClass.Emergency) continue;
                if (!v.parked && (v.isAI || v.Rail != null)) continue;
                if (v.rb != null && v.rb.linearVelocity.sqrMagnitude > 1f) continue;
                if ((v.transform.position - player).sqrMagnitude < 18f * 18f) continue;
                float d = (v.transform.position - near).sqrMagnitude;
                if (d < bd) { bd = d; best = v; }
            }
            if (best != null) return best;
            // none around: someone parked here a minute ago (a kerb spot of the thief's block, out of the player's sight line)
            if (CityGenerator.UsingNew) return null;   // 4.15: no grid kerbs in the new city
            float cx = 30f + Mathf.Round((near.x - 30f) / 60f) * 60f, cz = 30f + Mathf.Round((near.z - 30f) / 60f) * 60f;
            if (Mathf.Abs(cx) > 450f || cz < -450f || cz > GameData.CityMaxZ) return null;
            for (int k = 0; k < 4; k++)
            {
                float sx = (k & 1) == 0 ? -12f : 12f, sz = k < 2 ? -24.3f : 24.3f;
                Vector3 p = new Vector3(cx + sx, 0.25f, cz + sz);
                if ((p - player).sqrMagnitude < 25f * 25f) continue;
                if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(2.6f, 0.7f, 1.3f), Quaternion.identity, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) continue;
                string[] ids = { "sedan", "suv", "coupe", "luxury", "sport", "pickup", "minivan" };
                Vehicle v = VehicleFactory.Spawn(ids[Random.Range(0, ids.Length)], p, k < 2 ? 90f : 270f, true, false);
                if (v == null) continue;
                if (TrafficSystem.I != null) TrafficSystem.I.parked.Add(v);
                return v;
            }
            return null;
        }

        static ShopInstance ShopNear(Vector3 near, Vector3 player)
        {
            if (GameManager.I.City == null) return null;
            ShopInstance best = null; float bd = 45f * 45f;
            List<ShopInstance> shops = GameManager.I.City.Shops;
            for (int i = 0; i < shops.Count; i++)
            {
                ShopInstance s = shops[i];
                float dp = (s.entrance - player).sqrMagnitude;
                if (dp < 20f * 20f || dp > 95f * 95f) continue;
                float d = (s.entrance - near).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }
    }
}
