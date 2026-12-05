using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The Kızıl Köpekler (Red Dogs) gang base: a walled compound out on the dirt flats west of the city, linked to the
    /// city by a long road. Its crew guards the turf with guns and never follows the player back into town.
    /// </summary>
    public partial class CityGenerator
    {
        public static readonly Vector3 GangCenter = new Vector3(-860f, 0f, 0f);
        public static readonly Vector3 GangSafe = new Vector3(-884f, 0.25f, 22f);
        public const float GangLandX0 = -1000f, GangLandX1 = -560f, GangLandZ = 420f;

        void BuildGangTerritory()
        {
            GameObject root = new GameObject("Block_GangBase");
            root.transform.SetParent(StaticRoot, false);
            Transform t = root.transform;
            System.Random r = new System.Random(6661);
            Vector3 c = GangCenter;

            // dirt flats west of the city + the road that leads there
            float landCx = (GangLandX0 + GangLandX1) * 0.5f, landW = GangLandX1 - GangLandX0;
            GameObject land = MeshFactory.Ground(t, "GangLand", new Vector3(landCx, 0f, 0f), landW, GangLandZ * 2f, 60f, 110f, MaterialLibrary.Sand);
            AddBoxCollider(land, new Vector3(landW, 0.3f, GangLandZ * 2f), new Vector3(0f, -0.15f, 0f));
            GameObject road = MeshFactory.Road(t, "GangRoad", new Vector3(-686f, 0.045f, 0f), 14f, 260f, true, MaterialLibrary.Asphalt);
            road.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < 8; i++)
            {
                MeshFactory.StreetLight(t, new Vector3(-590f - i * 32f, 0.1f, i % 2 == 0 ? -8.6f : 8.6f), i % 2 == 0 ? 0f : 180f, true);
            }
            // a few wrecks and barrels along the way
            for (int i = 0; i < 14; i++)
            {
                float x = -600f - (float)r.NextDouble() * 200f;
                float z = ((float)r.NextDouble() < 0.5f ? -1f : 1f) * (14f + (float)r.NextDouble() * 40f);
                MeshFactory.Cylinder(t, "Barrel", new Vector3(x, 0.55f, z), 0.4f, 1.1f, MaterialLibrary.Cloth(new Color(0.5f + (float)r.NextDouble() * 0.2f, 0.12f, 0.1f)), 10, true);
            }

            // the compound wall (open at the east gate)
            Material wall = MaterialLibrary.Concrete;
            Material red = MaterialLibrary.Cloth(new Color(0.65f, 0.05f, 0.08f));
            Material black = MaterialLibrary.Cloth(new Color(0.06f, 0.06f, 0.07f));
            MeshFactory.Box(t, "WallN", new Vector3(c.x, 1.7f, 55f), new Vector3(100f, 3.4f, 0.7f), wall, true);
            MeshFactory.Box(t, "WallS", new Vector3(c.x, 1.7f, -55f), new Vector3(100f, 3.4f, 0.7f), wall, true);
            MeshFactory.Box(t, "WallW", new Vector3(c.x - 50f, 1.7f, 0f), new Vector3(0.7f, 3.4f, 110f), wall, true);
            MeshFactory.Box(t, "WallE1", new Vector3(c.x + 50f, 1.7f, 32f), new Vector3(0.7f, 3.4f, 46f), wall, true);
            MeshFactory.Box(t, "WallE2", new Vector3(c.x + 50f, 1.7f, -32f), new Vector3(0.7f, 3.4f, 46f), wall, true);
            MeshFactory.Box(t, "StripeN", new Vector3(c.x, 2.6f, 54.6f), new Vector3(100f, 0.5f, 0.1f), red);
            MeshFactory.Box(t, "StripeS", new Vector3(c.x, 2.6f, -54.6f), new Vector3(100f, 0.5f, 0.1f), red);
            MeshFactory.Box(t, "GatePostN", new Vector3(c.x + 50f, 2.8f, 9.6f), new Vector3(1.3f, 5.6f, 1.3f), black, true);
            MeshFactory.Box(t, "GatePostS", new Vector3(c.x + 50f, 2.8f, -9.6f), new Vector3(1.3f, 5.6f, 1.3f), black, true);
            MeshFactory.Box(t, "GateBeam", new Vector3(c.x + 50f, 5.9f, 0f), new Vector3(1.3f, 0.9f, 20f), red);
            MeshFactory.NeonSign(t, "GangSignE", "KIZIL KÖPEKLER", new Color(1f, 0.12f, 0.15f), new Vector3(c.x + 51f, 5.9f, 0f), 12f, 1.3f, 270f);
            MeshFactory.NeonSign(t, "GangSignW", "KIZIL KÖPEKLER", new Color(1f, 0.12f, 0.15f), new Vector3(c.x + 49f, 5.9f, 0f), 12f, 1.3f, 90f);
            MeshFactory.NeonSign(t, "WarnSign", "GİRME  ·  KENDİ RİSKİNLE", new Color(1f, 0.55f, 0.1f), new Vector3(-800f, 3.4f, -11f), 8f, 0.9f, 270f);

            // the warehouse
            Vector3 wh = new Vector3(c.x - 26f, 0f, -26f);
            MeshFactory.Box(t, "Warehouse", wh + Vector3.up * 4.6f, new Vector3(34f, 9.2f, 20f), MaterialLibrary.Cloth(new Color(0.22f, 0.2f, 0.2f)), true);
            MeshFactory.Box(t, "WarehouseRoof", wh + Vector3.up * 9.4f, new Vector3(35f, 0.5f, 21f), MaterialLibrary.Metal, true);
            MeshFactory.Box(t, "WarehouseDoor", new Vector3(wh.x + 4f, 2.2f, wh.z + 10.08f), new Vector3(7f, 4.4f, 0.2f), MaterialLibrary.Cloth(new Color(0.35f, 0.08f, 0.08f)));
            for (int i = 0; i < 5; i++) MeshFactory.Box(t, "WarehouseWin", new Vector3(wh.x - 13f + i * 6f, 6.2f, wh.z + 10.08f), new Vector3(2.4f, 1.1f, 0.15f), MaterialLibrary.DarkGlass);
            MeshFactory.NeonSign(t, "WarehouseTag", "RED DOGS", new Color(1f, 0.1f, 0.2f), new Vector3(wh.x - 8f, 8f, wh.z + 10.3f), 9f, 1.4f, 0f);

            // the boss's vault, in the open next to the warehouse (mission objective)
            GameObject safe = MeshFactory.Box(t, "BossSafe", GangSafe + Vector3.up * 0.75f, new Vector3(1.7f, 1.5f, 1.3f), MaterialLibrary.Metal, true);
            MeshFactory.Box(t, "SafeDoor", GangSafe + new Vector3(0f, 0.8f, -0.66f), new Vector3(1.2f, 1.1f, 0.08f), red);
            MeshFactory.Cylinder(t, "SafeWheel", GangSafe + new Vector3(0f, 0.8f, -0.74f), 0.22f, 0.06f, MaterialLibrary.Plastic, 12).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 6; i++)
                MeshFactory.Box(t, "Cash", GangSafe + new Vector3(2.2f + (i % 3) * 0.7f, 0.2f + (i / 3) * 0.4f, 1.4f), new Vector3(0.6f, 0.35f, 0.9f), MaterialLibrary.Cloth(new Color(0.15f, 0.45f, 0.2f)), true);

            // containers, barrels, a bonfire
            Color[] cols = { new Color(0.55f, 0.1f, 0.1f), new Color(0.12f, 0.12f, 0.14f), new Color(0.45f, 0.25f, 0.1f), new Color(0.15f, 0.25f, 0.4f) };
            Vector3[] cpos =
            {
                new Vector3(c.x + 22f, 0f, -42f), new Vector3(c.x + 22f, 2.6f, -42f), new Vector3(c.x + 10f, 0f, -45f), new Vector3(c.x - 40f, 0f, 44f),
                new Vector3(c.x - 28f, 0f, 44f), new Vector3(c.x + 30f, 0f, 44f), new Vector3(c.x - 44f, 0f, 10f), new Vector3(c.x - 44f, 0f, 22f)
            };
            for (int i = 0; i < cpos.Length; i++)
                MeshFactory.Container(t, new Vector3(cpos[i].x, cpos[i].y + 0.2f, cpos[i].z), cols[i % cols.Length], (i < 6 ? 0f : 90f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * 0.9f;
                MeshFactory.Cylinder(t, "Barrel", new Vector3(c.x + 10f + Mathf.Cos(a) * (3f + (i % 3)), 0.55f, 18f + Mathf.Sin(a) * (3f + (i % 3))), 0.4f, 1.1f,
                    MaterialLibrary.Cloth(i % 2 == 0 ? new Color(0.5f, 0.1f, 0.08f) : new Color(0.15f, 0.2f, 0.3f)), 10, true);
            }
            Vector3 fire = new Vector3(c.x + 4f, 0f, 0f);
            MeshFactory.Cylinder(t, "FireBarrel", fire + Vector3.up * 0.6f, 0.5f, 1.2f, MaterialLibrary.Metal, 12, true);
            MeshFactory.Box(t, "Flames", fire + Vector3.up * 1.35f, new Vector3(0.6f, 0.55f, 0.6f), MaterialLibrary.Neon(new Color(1f, 0.5f, 0.1f)));
            GameObject lg = new GameObject("FireLight");
            lg.transform.SetParent(t, false);
            lg.transform.position = fire + Vector3.up * 2f;
            Light fl = lg.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.55f, 0.2f); fl.range = 22f; fl.intensity = 3.2f; fl.shadows = LightShadows.None;
            MeshFactory.StreetLight(t, new Vector3(c.x + 44f, 0.1f, 14f), 270f, true);
            MeshFactory.StreetLight(t, new Vector3(c.x + 44f, 0.1f, -14f), 270f, true);
            MeshFactory.StreetLight(t, new Vector3(c.x - 10f, 0.1f, 40f), 180f, true);
            MeshFactory.StreetLight(t, new Vector3(c.x - 10f, 0.1f, -40f), 0f, true);

            // watchtowers at the east corners and a sniper's nest on the west wall
            BuildWatchtower(t, new Vector3(c.x + 46f, 0f, 50f));
            BuildWatchtower(t, new Vector3(c.x + 46f, 0f, -50f));
            BuildWatchtower(t, new Vector3(c.x - 46f, 0f, 0f));

            // the crew's cars parked outside the gate
            string[] ids = { "sedan", "pickup", "suv", "coupe" };
            for (int i = 0; i < ids.Length; i++)
                VehicleFactory.Spawn(ids[i], new Vector3(c.x + 66f + (i % 2) * 7f, 0.3f, -14f + i * 9f), 90f + (i % 2) * 12f, true, false);

            // invisible walls keep everybody on the flats
            AddSolidWall(t, "GangWallN", new Vector3(landCx, 40f, GangLandZ), new Vector3(landW, 80f, 2f));
            AddSolidWall(t, "GangWallS", new Vector3(landCx, 40f, -GangLandZ), new Vector3(landW, 80f, 2f));
            AddSolidWall(t, "GangWallW", new Vector3(GangLandX0, 40f, 0f), new Vector3(2f, 80f, GangLandZ * 2f));
        }

        void BuildWatchtower(Transform t, Vector3 p)
        {
            Material wood = MaterialLibrary.Wood;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i % 2 == 0 ? -1f : 1f) * 1.6f, sz = (i / 2 == 0 ? -1f : 1f) * 1.6f;
                MeshFactory.Cylinder(t, "TowerLeg", new Vector3(p.x + sx, 3.6f, p.z + sz), 0.18f, 7.2f, wood, 6, true);
            }
            MeshFactory.Box(t, "TowerDeck", new Vector3(p.x, 7.3f, p.z), new Vector3(4.2f, 0.3f, 4.2f), wood, true);
            MeshFactory.Box(t, "TowerRail", new Vector3(p.x, 8f, p.z + 2f), new Vector3(4.2f, 1.1f, 0.15f), wood);
            MeshFactory.Box(t, "TowerRail", new Vector3(p.x, 8f, p.z - 2f), new Vector3(4.2f, 1.1f, 0.15f), wood);
            MeshFactory.Box(t, "TowerRoof", new Vector3(p.x, 9.6f, p.z), new Vector3(4.8f, 0.2f, 4.8f), MaterialLibrary.Metal);
            MeshFactory.Box(t, "TowerLamp", new Vector3(p.x, 9.2f, p.z), new Vector3(0.4f, 0.3f, 0.4f), MaterialLibrary.LampRed);
        }
    }

    /// <summary>The gang crew: spawned when the player comes within range, tied to the base, removed when far away.</summary>
    public class GangBase : MonoBehaviour
    {
        public static GangBase I;
        public int crewSize = 14;
        private readonly List<Pedestrian> crew = new List<Pedestrian>();
        private float tick;
        private float emptySince = -1f;
        private bool populated;
        private System.Random rng = new System.Random(4242);

        void Awake() { I = this; }

        public int Alive
        {
            get
            {
                int n = 0;
                for (int i = 0; i < crew.Count; i++) if (crew[i] != null && !crew[i].IsDead) n++;
                return n;
            }
        }

        /// <summary>Makes sure the base is manned (used by the assault mission).</summary>
        public void EnsureCrew()
        {
            if (Alive >= 8) return;
            Populate();
        }

        void Populate()
        {
            if (GameManager.I == null || GameManager.I.Npcs == null) return;
            Vector3 c = CityGenerator.GangCenter;
            int need = crewSize - Alive;
            for (int attempt = 0; attempt < 60 && need > 0; attempt++)
            {
                float x, z;
                if (rng.NextDouble() < 0.78)
                {
                    x = c.x - 40f + (float)rng.NextDouble() * 80f;      // inside the walls
                    z = -45f + (float)rng.NextDouble() * 90f;
                    if (x < c.x - 6f - 0f && x > c.x - 44f && z < -14f && z > -39f) continue;   // inside the warehouse
                }
                else
                {
                    x = c.x + 54f + (float)rng.NextDouble() * 30f;       // loitering outside the gate
                    z = -25f + (float)rng.NextDouble() * 50f;
                }
                Vector3 p = new Vector3(x, 0.05f, z);
                if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.5f, 0.35f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) continue;
                Pedestrian ped = GameManager.I.Npcs.SpawnGang(p);
                if (ped == null) continue;
                crew.Add(ped);
                need--;
            }
            populated = true;
            emptySince = -1f;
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
            populated = false;
            emptySince = -1f;
        }

        void Update()
        {
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 1.5f;
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) return;
            float d = Vector3.Distance(GameManager.I.Player.transform.position, CityGenerator.GangCenter);
            if (d > 700f)
            {
                if (crew.Count > 0) DespawnAll();
                return;
            }
            crew.RemoveAll(p => p == null);
            if (d < 560f)
            {
                if (!populated) Populate();
                else if (Alive == 0)
                {
                    // wiped out: a new crew moves in after a while
                    if (emptySince < 0f) emptySince = Time.time;
                    else if (Time.time - emptySince > 150f) Populate();
                }
                else emptySince = -1f;
            }
        }
    }
}
