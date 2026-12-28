using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: Cedar Street, a gang street inside the new city. A hard crew hangs out on the pavements of one street in the
    /// south-west and opens fire on anyone who walks or drives in. They do not leave their street, have 240 health and
    /// shoot straight (see NpcManager.SpawnGang / Pedestrian.Shoot). Spawned only while the player is around.
    /// </summary>
    public class GangStreet : MonoBehaviour
    {
        public static GangStreet I;
        public const string StreetName = "Cedar Street";
        public Vector3 Center;
        public bool Ready;
        readonly List<Vector3> spots = new List<Vector3>();
        readonly List<Pedestrian> crew = new List<Pedestrian>();
        float tick;
        bool warned;
        System.Random rng = new System.Random(5150);

        void Awake() { I = this; }

        /// <summary>Picks the street: the curved street closest to the given point, pavements on both sides.</summary>
        public void Setup(Vector3 near)
        {
            int road, idx; Vector3 pt, t;
            if (!CityGenerator.NearestRoadPoint(near, out road, out idx, out pt, out t)) return;
            Center = pt;
            List<Vector3> pts = CityGenerator.NorthRoads[road];
            for (int k = -14; k <= 14; k += 2)
            {
                int i = Mathf.Clamp(idx + k, 0, pts.Count - 1);
                spots.Add(Pedestrian.NorthSidewalkPoint(road, i, 1f, 0.25f));
                spots.Add(Pedestrian.NorthSidewalkPoint(road, i, -1f, 0.25f));
            }
            Ready = spots.Count > 0;
        }

        void Update()
        {
            if (!Ready) return;
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 1.5f;
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Npcs == null || g.Phase != GamePhase.Playing) return;
            if (Calm.On) { DespawnAll(); return; }
            if (g.OnlineMode) return;   // keep online sessions in sync: the crew is offline only
            float d = Vector3.Distance(g.Player.transform.position, Center);
            if (d < 260f) Populate();
            else if (d > 480f) DespawnAll();
            if (d < 70f && !warned) { warned = true; g.Notify(StreetName + ": çete bölgesi. Burada kimseye acımazlar.", new Color(1f, 0.35f, 0.3f)); }
            if (d > 140f) warned = false;
        }

        void Populate()
        {
            crew.RemoveAll(p => p == null || p.IsDead);
            int need = 12 - crew.Count;
            for (int a = 0; a < 30 && need > 0; a++)
            {
                Vector3 p = spots[rng.Next(spots.Count)] + new Vector3((float)rng.NextDouble() * 2f - 1f, 0f, (float)rng.NextDouble() * 2f - 1f);
                if (GameManager.I.Player != null && Vector3.Distance(p, GameManager.I.Player.transform.position) < 25f) continue;
                Pedestrian ped = GameManager.I.Npcs.SpawnGang(p);
                if (ped == null) continue;
                crew.Add(ped);
                need--;
            }
        }

        void DespawnAll()
        {
            for (int i = 0; i < crew.Count; i++)
            {
                if (crew[i] == null) continue;
                if (GameManager.I != null && GameManager.I.Npcs != null) { GameManager.I.Npcs.pedestrians.Remove(crew[i]); GameManager.I.Npcs.hostiles.Remove(crew[i]); }
                Destroy(crew[i].gameObject);
            }
            crew.Clear();
        }
    }
}
