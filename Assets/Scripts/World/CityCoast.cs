using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Extra world content: curb ramps and street dressing for every block, the Sahil Apartmanı, the big east beach with
    /// its boat/yacht rental pier, and the far island with a tiny town.
    /// </summary>
    public partial class CityGenerator
    {
        public Vector3 ApartmentEntrance;
        public bool ApartmentBuilt;
        public Vector3 FarIslandCenter = new Vector3(1500f, 0f, -200f);
        public const float FarIslandRadius = 190f;

        // big beach: x 533..700, z -552..140 (the sea starts at x = 700)
        public const float BeachX0 = 533f, BeachX1 = 700f, BeachZ0 = -552f, BeachZ1 = 140f;
        static readonly float PierZ = -200f;

        private readonly List<Vehicle> rentals = new List<Vehicle>();
        private System.Random coastRng = new System.Random(5150);

        // ------------------------------------------------------------------ curbs & street dressing

        /// <summary>
        /// The pavement is 18 cm above the road and a car's box collider used to hit that step like a wall.
        /// A shallow wedge collider along each edge lets cars climb onto the pavement.
        /// </summary>
        void AddCurbRamps(Transform block, Vector3 center)
        {
            GameObject ramps = new GameObject("CurbRamps");
            ramps.transform.SetParent(block, false);
            const float run = 0.9f;
            float edge = 23f;
            float angle = Mathf.Atan2(0.18f, run - 0.04f) * Mathf.Rad2Deg;
            float len = Mathf.Sqrt(0.18f * 0.18f + run * run);
            for (int side = 0; side < 4; side++)
            {
                GameObject r = new GameObject("Ramp" + side);
                r.transform.SetParent(ramps.transform, false);
                BoxCollider bc = r.AddComponent<BoxCollider>();
                switch (side)
                {
                    case 0: // south (outward -z)
                        r.transform.position = new Vector3(center.x, 0.09f, center.z - edge - run * 0.5f);
                        r.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
                        bc.size = new Vector3(46f, 0.08f, len);
                        break;
                    case 1: // north
                        r.transform.position = new Vector3(center.x, 0.09f, center.z + edge + run * 0.5f);
                        r.transform.rotation = Quaternion.Euler(angle, 0f, 0f);
                        bc.size = new Vector3(46f, 0.08f, len);
                        break;
                    case 2: // west (outward -x)
                        r.transform.position = new Vector3(center.x - edge - run * 0.5f, 0.09f, center.z);
                        r.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                        bc.size = new Vector3(len, 0.08f, 46f);
                        break;
                    default: // east
                        r.transform.position = new Vector3(center.x + edge + run * 0.5f, 0.09f, center.z);
                        r.transform.rotation = Quaternion.Euler(0f, 0f, -angle);
                        bc.size = new Vector3(len, 0.08f, 46f);
                        break;
                }
            }
        }

        /// <summary>More street lamps, dumpsters, road signs, parking meters and mailboxes along every block.</summary>
        void AddStreetDressing(Transform block, int gx, int gz, Vector3 center)
        {
            System.Random r = new System.Random(gx * 7919 + gz * 104729 + 13);
            float cx = center.x, cz = center.z;

            // lamps along the pavement edge, arms reaching over the road
            MeshFactory.StreetLight(block, new Vector3(cx - 11f, 0.18f, cz - 21.8f), 90f, true);
            MeshFactory.StreetLight(block, new Vector3(cx + 11f, 0.18f, cz - 21.8f), 90f, true);
            MeshFactory.StreetLight(block, new Vector3(cx - 11f, 0.18f, cz + 21.8f), 270f, true);
            MeshFactory.StreetLight(block, new Vector3(cx + 11f, 0.18f, cz + 21.8f), 270f, true);
            if (((gx + gz) & 1) == 0) MeshFactory.StreetLight(block, new Vector3(cx - 21.8f, 0.18f, cz + 2f), 180f, true);
            else MeshFactory.StreetLight(block, new Vector3(cx + 21.8f, 0.18f, cz - 2f), 0f, true);

            // dumpsters behind/next to the buildings
            if (r.NextDouble() < 0.6)
                CityProps.Dumpster(block, new Vector3(cx + (r.NextDouble() < 0.5 ? -17f : 15f), 0.18f, cz + 19.5f), r.NextDouble() < 0.5 ? 0f : 180f, r.Next());
            if (r.NextDouble() < 0.25)
                CityProps.Dumpster(block, new Vector3(cx - 20.5f, 0.18f, cz + (float)(r.NextDouble() * 20 - 10)), 90f, r.Next());

            // road signs at the corners
            if (r.NextDouble() < 0.55)
                CityProps.RoadSign(block, new Vector3(cx + 22.2f, 0.18f, cz - 22.2f), 0f, 0, null);
            if (r.NextDouble() < 0.4)
                CityProps.RoadSign(block, new Vector3(cx - 22.2f, 0.18f, cz + 22.2f), 180f, 1, r.NextDouble() < 0.5 ? "50" : "30");
            if (((gx + gz) & 1) == 0)
                CityProps.RoadSign(block, new Vector3(cx - 22.2f, 0.18f, cz - 22.2f), 0f, 2, "CADDE " + (gz + 9), "SOKAK " + (gx + 9));
            if (r.NextDouble() < 0.18)
                CityProps.RoadSign(block, new Vector3(cx + 8f, 0.18f, cz - 22.2f), 0f, 3, null);

            // parking meters and mailboxes
            if (r.NextDouble() < 0.5)
            {
                float mx = cx + (float)(r.NextDouble() * 20 - 10);
                for (int i = 0; i < 2; i++) CityProps.ParkingMeter(block, new Vector3(mx + i * 5.5f, 0.18f, cz - 22.4f));
            }
            if (r.NextDouble() < 0.28) CityProps.Mailbox(block, new Vector3(cx + (float)(r.NextDouble() * 24 - 12), 0.18f, cz + 22.4f), 180f);
            if (r.NextDouble() < 0.35) MeshFactory.TrashBin(block, new Vector3(cx - 20f, 0.18f, cz - 18f));
            if (r.NextDouble() < 0.2) MeshFactory.Hydrant(block, new Vector3(cx + 21.5f, 0.18f, cz + 8f));
        }

        // ------------------------------------------------------------------ Sahil Apartmanı

        void BuildApartment(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("latin");
            Material trim = MaterialLibrary.Cloth(new Color(0.12f, 0.3f, 0.45f));
            Material glass = MaterialLibrary.Glass("HomeDoor", new Color(0.4f, 0.75f, 1f, 0.5f), 0.9f);
            const float W = 36f, D = 28f, H = 46f;
            MeshFactory.Building(block, "SahilApartmani", new Vector3(c.x, 0.18f, c.z), W, D, H, facade, MaterialLibrary.Roof);
            float fz = c.z + D * 0.5f;   // north face (towards the motel and the spawn point)

            // ground-floor entrance hall
            MeshFactory.Box(block, "AptLobbyGlass", new Vector3(c.x, 2.2f, fz + 0.08f), new Vector3(11f, 3.8f, 0.14f), MaterialLibrary.DarkGlass);
            MeshFactory.Box(block, "AptDoor", new Vector3(c.x, 1.65f, fz + 0.18f), new Vector3(2.6f, 3.0f, 0.08f), glass);
            MeshFactory.Box(block, "AptDoorFrame", new Vector3(c.x, 3.25f, fz + 0.2f), new Vector3(2.9f, 0.18f, 0.12f), trim);
            MeshFactory.Box(block, "AptCanopy", new Vector3(c.x, 4.35f, fz + 2.0f), new Vector3(13f, 0.3f, 4.2f), trim);
            MeshFactory.Box(block, "AptPillarL", new Vector3(c.x - 6f, 2.1f, fz + 3.8f), new Vector3(0.5f, 4.2f, 0.5f), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "AptPillarR", new Vector3(c.x + 6f, 2.1f, fz + 3.8f), new Vector3(0.5f, 4.2f, 0.5f), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "AptSteps", new Vector3(c.x, 0.26f, fz + 1.6f), new Vector3(7f, 0.16f, 2.6f), MaterialLibrary.Concrete);
            MeshFactory.NeonSign(block, "AptSign", "SAHİL APARTMANI", new Color(0.3f, 0.85f, 1f), new Vector3(c.x, 6.1f, fz + 0.4f), 11f, 1.5f, 180f);
            MeshFactory.NeonSign(block, "AptNo", "5. KAT · DAİRE 5", new Color(1f, 0.7f, 0.25f), new Vector3(c.x + 8.2f, 2.0f, fz + 0.3f), 3.2f, 0.6f, 180f);
            MeshFactory.Planter(block, new Vector3(c.x - 9f, 0.18f, fz + 2.6f), 11);
            MeshFactory.Planter(block, new Vector3(c.x + 9f, 0.18f, fz + 2.6f), 12);
            MeshFactory.Palm(propRoot, new Vector3(c.x - 15f, 0.2f, fz + 3.5f), 1.1f, 21);
            MeshFactory.Palm(propRoot, new Vector3(c.x + 15f, 0.2f, fz + 3.5f), 1.0f, 22);

            // balconies and glowing windows on the upper floors
            for (int f = 2; f <= 12; f++)
            {
                float y = 0.18f + f * 3.4f;
                for (int b = -1; b <= 1; b++)
                {
                    MeshFactory.Box(block, "Balcony", new Vector3(c.x + b * 10f, y, fz + 0.9f), new Vector3(5.2f, 0.16f, 1.8f), MaterialLibrary.Concrete);
                    MeshFactory.Box(block, "BalconyRail", new Vector3(c.x + b * 10f, y + 0.55f, fz + 1.75f), new Vector3(5.2f, 0.9f, 0.05f), MaterialLibrary.Glass("BalRail", new Color(0.7f, 0.85f, 0.9f, 0.3f), 0.9f));
                }
            }
            MeshFactory.Box(block, "AptLobbyLight", new Vector3(c.x, 4.0f, fz + 0.3f), new Vector3(10f, 0.08f, 0.1f), MaterialLibrary.Neon(new Color(1f, 0.85f, 0.55f), "aptlobby"));

            // roof
            float topY = 0.18f + H;
            MeshFactory.Box(block, "AptParapetN", new Vector3(c.x, topY + 0.4f, c.z + D * 0.5f), new Vector3(W, 0.8f, 0.3f), MaterialLibrary.Concrete);
            MeshFactory.Box(block, "AptParapetS", new Vector3(c.x, topY + 0.4f, c.z - D * 0.5f), new Vector3(W, 0.8f, 0.3f), MaterialLibrary.Concrete);
            MeshFactory.RooftopAC(block, new Vector3(c.x - 8f, topY, c.z));
            MeshFactory.WaterTank(block, new Vector3(c.x + 8f, topY, c.z + 2f));

            ApartmentEntrance = new Vector3(c.x, 0.24f, fz + 3.1f);
            ApartmentBuilt = true;
        }

        // ------------------------------------------------------------------ big beach

        Material SandDark { get { return MaterialLibrary.Cloth(new Color(0.78f, 0.68f, 0.5f)); } }

        void AddSolidWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        void BuildGrandBeach()
        {
            GameObject beach = new GameObject("Block_GrandBeach");
            beach.transform.SetParent(StaticRoot, false);
            Transform t = beach.transform;
            System.Random r = coastRng;
            float cx = (BeachX0 + BeachX1) * 0.5f, cz = (BeachZ0 + BeachZ1) * 0.5f;
            float w = BeachX1 - BeachX0, d = BeachZ1 - BeachZ0;

            GameObject sand = MeshFactory.Ground(t, "BeachSand", new Vector3(cx, 0.035f, cz), w, d, w / 5f, d / 5f, MaterialLibrary.Sand);
            AddBoxCollider(sand, new Vector3(w, 0.4f, d), new Vector3(0f, -0.2f, 0f));
            MeshFactory.Ground(t, "WetSand", new Vector3(BeachX1 - 5f, 0.045f, cz), 10f, d, 2f, d / 8f, SandDark);
            GameObject foam = MeshFactory.Ground(t, "ShoreFoam", new Vector3(BeachX1 + 3f, 0.07f, cz), 7f, d, 1.5f, d / 8f, MaterialLibrary.Foam);
            foam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // boardwalk, lamps, benches and palms along the city side
            MeshFactory.Box(t, "Boardwalk", new Vector3(549f, 0.09f, cz), new Vector3(6f, 0.14f, d - 4f), MaterialLibrary.Wood);
            for (float z = BeachZ0 + 20f; z < BeachZ1 - 10f; z += 30f)
            {
                MeshFactory.StreetLight(t, new Vector3(552.5f, 0.1f, z), 0f, true);
                if (Mathf.Abs(z - PierZ) > 20f)
                {
                    MeshFactory.Palm(propRoot, new Vector3(557f, 0.1f, z + 10f), 0.9f + (float)r.NextDouble() * 0.4f, r.Next());
                    MeshFactory.Bench(t, new Vector3(546.5f, 0.1f, z + 14f), -90f);
                    if (r.NextDouble() < 0.5) MeshFactory.TrashBin(t, new Vector3(546.5f, 0.1f, z + 18f));
                }
            }
            // gateway sign
            MeshFactory.Cylinder(t, "GatePostA", new Vector3(548f, 3.5f, -206f), 0.25f, 7f, MaterialLibrary.Metal, 8);
            MeshFactory.Cylinder(t, "GatePostB", new Vector3(548f, 3.5f, -194f), 0.25f, 7f, MaterialLibrary.Metal, 8);
            MeshFactory.NeonSign(t, "BeachSign", "VENICE BEACH", new Color(1f, 0.55f, 0.2f), new Vector3(548f, 7.4f, PierZ), 11.5f, 2.2f, 90f);

            // kiosks and the two real shops
            string[] kioskNames = { "DONDURMA", "SÖRF", "LİMONATA", "PLAJ BURGER", "SİMİT" };
            Color[] kioskCols = { new Color(0.95f, 0.5f, 0.7f), new Color(0.2f, 0.7f, 0.95f), new Color(0.95f, 0.8f, 0.2f), new Color(0.95f, 0.4f, 0.2f), new Color(0.4f, 0.85f, 0.5f) };
            float[] kioskZ = { -500f, -440f, -380f, -300f, -70f };
            for (int i = 0; i < kioskZ.Length; i++)
                CityProps.Kiosk(t, new Vector3(570f, 0.05f, kioskZ[i]), -90f, kioskCols[i], kioskNames[i]);
            CityProps.Kiosk(t, new Vector3(570f, 0.05f, -130f), -90f, new Color(0.2f, 0.85f, 0.8f), "SAHİL BARI");
            AddShop(ShopKind.Bar, "Sahil Barı", new Vector3(575.6f, 0.15f, -130f), new Vector3(570f, 0.05f, -130f), beach, true);

            // boat & yacht rental on the pier
            CityProps.Kiosk(t, new Vector3(672f, 0.05f, PierZ - 12f), -90f, new Color(0.1f, 0.5f, 0.95f), "BOT & YAT");
            AddShop(ShopKind.Marina, "Plaj Marina · Bot & Yat Kirala", new Vector3(677.6f, 0.15f, PierZ - 12f), new Vector3(672f, 0.05f, PierZ - 12f), beach, true);
            BuildRentalPier(t);

            // umbrellas, loungers, volleyball courts and lifeguard towers
            for (int i = 0; i < 80; i++)
            {
                float x = 585f + (float)r.NextDouble() * 105f;
                float z = BeachZ0 + 10f + (float)r.NextDouble() * (d - 20f);
                if (Mathf.Abs(z - PierZ) < 34f && x > 640f) continue;
                if (x < 600f && z > -350f && z < -245f) continue;   // volleyball courts
                Color c = Color.HSVToRGB((float)r.NextDouble(), 0.7f, 1f);
                MeshFactory.Umbrella(t, new Vector3(x, 0.03f, z), c);
                int n = 1 + r.Next(2);
                for (int k = 0; k < n; k++)
                    CityProps.Lounger(t, new Vector3(x + (k == 0 ? -1.1f : 1.1f), 0.03f, z + 0.3f), 90f + (float)(r.NextDouble() * 40 - 20), Color.HSVToRGB((float)r.NextDouble(), 0.5f, 1f));
            }
            for (int i = 0; i < 3; i++) CityProps.VolleyNet(t, new Vector3(594f, 0.03f, -335f + i * 38f), 90f);
            for (int i = 0; i < 5; i++)
            {
                GameObject tower = MeshFactory.Empty(t, "Lifeguard", new Vector3(690f, 0.1f, -500f + i * 140f));
                MeshFactory.Box(tower.transform, "Base", new Vector3(0, 0.9f, 0), new Vector3(2.6f, 1.8f, 2.6f), MaterialLibrary.Wood);
                MeshFactory.Box(tower.transform, "Hut", new Vector3(0, 2.4f, 0), new Vector3(2.4f, 1.3f, 2.4f), MaterialLibrary.Cloth(new Color(0.95f, 0.3f, 0.25f)));
                MeshFactory.Box(tower.transform, "Roof", new Vector3(0, 3.2f, 0), new Vector3(3f, 0.18f, 3f), MaterialLibrary.Cloth(Color.white));
            }
            // scattered palms deeper on the sand
            for (int i = 0; i < 26; i++)
            {
                float x = 565f + (float)r.NextDouble() * 120f;
                float z = BeachZ0 + 15f + (float)r.NextDouble() * (d - 30f);
                if (Mathf.Abs(z - PierZ) < 30f && x > 620f) continue;
                MeshFactory.Palm(propRoot, new Vector3(x, 0.05f, z), 0.8f + (float)r.NextDouble() * 0.5f, r.Next());
            }

            // parking along the boardwalk
            for (int i = 0; i < 6; i++) { ParkingSpots.Add(new Vector3(538f, 0.1f, -520f + i * 100f)); ParkingRotations.Add(0f); }
        }

        void BuildRentalPier(Transform t)
        {
            GameObject pier = new GameObject("RentalPier");
            pier.transform.SetParent(t, false);
            for (int i = 0; i < 14; i++)
            {
                float x = 694f + i * 4f;
                MeshFactory.Box(pier.transform, "Plank", new Vector3(x, 0.21f, PierZ), new Vector3(4f, 0.18f, 8f), MaterialLibrary.Wood);
                if (i % 2 == 0)
                {
                    MeshFactory.Cylinder(pier.transform, "Post", new Vector3(x, -0.4f, PierZ - 3.8f), 0.2f, 1.4f, MaterialLibrary.Wood, 6);
                    MeshFactory.Cylinder(pier.transform, "Post", new Vector3(x, -0.4f, PierZ + 3.8f), 0.2f, 1.4f, MaterialLibrary.Wood, 6);
                    MeshFactory.Box(pier.transform, "RailA", new Vector3(x, 0.8f, PierZ - 3.9f), new Vector3(4f, 0.08f, 0.08f), MaterialLibrary.Metal);
                    MeshFactory.Box(pier.transform, "RailB", new Vector3(x, 0.8f, PierZ + 3.9f), new Vector3(4f, 0.08f, 0.08f), MaterialLibrary.Metal);
                }
            }
            GameObject deck = new GameObject("PierDeck");
            deck.transform.SetParent(pier.transform, false);
            deck.transform.position = new Vector3(720f, 0.2f, PierZ);
            BoxCollider bc = deck.AddComponent<BoxCollider>();
            bc.size = new Vector3(56f, 0.2f, 8f);
            // invisible rails: keep people on the deck and boats off it
            AddSolidWall(pier.transform, "PierRailA", new Vector3(720f, 1.5f, PierZ - 4.4f), new Vector3(56f, 3f, 0.4f));
            AddSolidWall(pier.transform, "PierRailB", new Vector3(720f, 1.5f, PierZ + 4.4f), new Vector3(56f, 3f, 0.4f));
            AddSolidWall(pier.transform, "PierEnd", new Vector3(748.5f, 1.5f, PierZ), new Vector3(0.4f, 3f, 9f));
            MeshFactory.StreetLight(pier.transform, new Vector3(740f, 0.3f, PierZ - 3.4f), 270f, true);
            MeshFactory.StreetLight(pier.transform, new Vector3(740f, 0.3f, PierZ + 3.4f), 90f, true);
            MeshFactory.NeonSign(pier.transform, "PierSign", "BOT & YAT KİRALA", new Color(0.2f, 0.85f, 1f), new Vector3(701f, 4.4f, PierZ - 8f), 8f, 1.2f, 90f);
        }

        /// <summary>Spawns a rented boat/yacht at its mooring beside the pier and puts the player at the helm.</summary>
        public bool SpawnRental(string id)
        {
            if (GameManager.I == null || GameManager.I.Player == null) return false;
            Vector3 slot; float yaw = 90f;
            if (id == "yacht") slot = new Vector3(738f, 0.3f, PierZ - 11f);
            else if (id == "fastboat") slot = new Vector3(712f, 0.3f, PierZ - 8f);
            else slot = new Vector3(722f, 0.3f, PierZ + 7.5f);

            for (int i = rentals.Count - 1; i >= 0; i--)
            {
                Vehicle old = rentals[i];
                if (old == null || !old.IsAlive) { rentals.RemoveAt(i); continue; }
                if (old.def.id == id && old.driver == null) { Destroy(old.gameObject); rentals.RemoveAt(i); }
            }
            Vehicle v = VehicleFactory.Spawn(id, slot, yaw, false, false);
            if (v == null) return false;
            rentals.Add(v);
            if (GameManager.I.Shop != null) GameManager.I.Shop.Close();
            if (GameManager.I.Player.CurrentVehicle != null) GameManager.I.Player.ForceExitVehicle();
            GameManager.I.Player.EnterVehicle(v);
            return true;
        }

        public Vector3 RandomBeachPoint(System.Random rnd)
        {
            return new Vector3(570f + (float)rnd.NextDouble() * 120f, 0.1f, BeachZ0 + 20f + (float)rnd.NextDouble() * (BeachZ1 - BeachZ0 - 40f));
        }

        /// <summary>Ambient pedestrians for the areas the street grid does not cover (the big beach and the far island).</summary>
        public bool TryZonePoint(Vector3 playerPos, System.Random rnd, out Vector3 point)
        {
            point = Vector3.zero;
            Vector2 toIsland = new Vector2(playerPos.x - FarIslandCenter.x, playerPos.z - FarIslandCenter.z);
            if (toIsland.magnitude < 230f)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float rad = 10f + (float)rnd.NextDouble() * 85f;
                point = new Vector3(FarIslandCenter.x + Mathf.Cos(a) * rad, 0.25f, FarIslandCenter.z + Mathf.Sin(a) * rad);
                return (new Vector2(point.x - playerPos.x, point.z - playerPos.z)).magnitude > 14f;
            }
            if (playerPos.x > BeachX0 - 20f && playerPos.x < BeachX1 + 10f && playerPos.z > BeachZ0 - 20f && playerPos.z < BeachZ1 + 20f)
            {
                float x = Mathf.Clamp(playerPos.x + (float)(rnd.NextDouble() * 160 - 80), 565f, 690f);
                float z = Mathf.Clamp(playerPos.z + (float)(rnd.NextDouble() * 160 - 80), BeachZ0 + 15f, BeachZ1 - 15f);
                point = new Vector3(x, 0.1f, z);
                return (new Vector2(point.x - playerPos.x, point.z - playerPos.z)).magnitude > 14f;
            }
            return false;
        }

        // ------------------------------------------------------------------ far island with a tiny town

        void BuildFarIsland()
        {
            Vector3 c = FarIslandCenter;
            GameObject isle = new GameObject("Block_FarIsland");
            isle.transform.SetParent(StaticRoot, false);
            Transform t = isle.transform;
            System.Random r = coastRng;

            GameObject sand = MeshFactory.Cylinder(t, "IslandSand", new Vector3(c.x, -0.12f, c.z), FarIslandRadius, 0.6f, MaterialLibrary.Sand, 48);
            MeshCollider mc = sand.AddComponent<MeshCollider>();
            mc.sharedMesh = sand.GetComponent<MeshFilter>().sharedMesh;
            MeshFactory.Cylinder(t, "IslandGrass", new Vector3(c.x, 0.07f, c.z), FarIslandRadius - 14f, 0.24f, MaterialLibrary.Grass, 48);

            // streets: two avenues each way
            for (int i = -1; i <= 1; i += 2)
            {
                MeshFactory.Road(t, "IslandRoadZ", new Vector3(c.x + i * 30f, 0.215f, c.z), 10f, 176f, true, MaterialLibrary.Asphalt);
                GameObject rx = MeshFactory.Road(t, "IslandRoadX", new Vector3(c.x, 0.22f, c.z + i * 30f), 10f, 176f, true, MaterialLibrary.Asphalt);
                rx.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }

            // plots: 8 buildings around a central plaza
            ShopKind?[] shops = { ShopKind.Cafe, ShopKind.Restaurant, ShopKind.Market, ShopKind.Salon, null, ShopKind.Hotel, ShopKind.Bar, ShopKind.Clothing };
            string[] archs = { "latin", "island", "deco", "latin", "island", "deco", "latin", "island" };
            float[] heights = { 11f, 15f, 9f, 20f, 13f, 24f, 10f, 17f };
            int bi = 0;
            for (int ix = -1; ix <= 1; ix++)
            {
                for (int iz = -1; iz <= 1; iz++)
                {
                    Vector3 pc = new Vector3(c.x + ix * 60f, 0.18f, c.z + iz * 60f);
                    MeshFactory.Ground(t, "Plot", new Vector3(pc.x, 0.2f, pc.z), 48f, 48f, 10f, 10f, MaterialLibrary.Sidewalk);
                    if (ix == 0 && iz == 0) { BuildIslandPlaza(t, pc); continue; }
                    ShopKind? sk = shops[bi % shops.Length];
                    Color shopCol = sk.HasValue ? GameData.ShopColors[sk.Value] : Color.white;
                    float bw = 24f + (float)r.NextDouble() * 3f, bd = 22f + (float)r.NextDouble() * 2f;
                    int before = Shops.Count;
                    BuildBuilding(pc, bw, bd, heights[bi % heights.Length], archs[bi % archs.Length], t, sk, shopCol);
                    if (Shops.Count > before) Shops[Shops.Count - 1].entrance = new Vector3(pc.x, 0.25f, pc.z - bd * 0.5f - 3f);
                    MeshFactory.StreetLight(t, new Vector3(pc.x - 14f, 0.19f, pc.z - 21.5f), 90f, true);
                    MeshFactory.StreetLight(t, new Vector3(pc.x + 14f, 0.19f, pc.z + 21.5f), 270f, true);
                    if (r.NextDouble() < 0.6) CityProps.Dumpster(t, new Vector3(pc.x + 16f, 0.19f, pc.z + 18f), 0f, r.Next());
                    MeshFactory.Bench(t, new Vector3(pc.x + 8f, 0.19f, pc.z - 19.5f), 180f);
                    MeshFactory.Palm(propRoot, new Vector3(pc.x - 19f, 0.19f, pc.z - 4f), 0.9f, r.Next());
                    bi++;
                }
            }

            // lighthouse on the south-east shore
            Vector3 lh = new Vector3(c.x + 120f, 0.2f, c.z + 125f);
            MeshFactory.Cylinder(t, "LighthouseBase", lh + Vector3.up * 8f, 4.2f, 16f, MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.95f)), 16);
            MeshFactory.Cylinder(t, "LighthouseBand", lh + Vector3.up * 11f, 4.3f, 3f, MaterialLibrary.Cloth(new Color(0.85f, 0.15f, 0.15f)), 16);
            MeshFactory.Cylinder(t, "LighthouseTop", lh + Vector3.up * 17.5f, 3.2f, 3f, MaterialLibrary.DarkGlass, 12);
            MeshFactory.Beacon(t, "LighthouseBeacon", new Color(1f, 0.9f, 0.5f), 1.4f, 3f).transform.position = lh + Vector3.up * 19f;

            // west pier for boats
            for (int i = 0; i < 14; i++)
            {
                float x = c.x - 184f - i * 4f;
                MeshFactory.Box(t, "Plank", new Vector3(x, 0.21f, c.z), new Vector3(4f, 0.18f, 8f), MaterialLibrary.Wood);
                if (i % 2 == 0)
                {
                    MeshFactory.Cylinder(t, "Post", new Vector3(x, -0.4f, c.z - 3.8f), 0.2f, 1.4f, MaterialLibrary.Wood, 6);
                    MeshFactory.Cylinder(t, "Post", new Vector3(x, -0.4f, c.z + 3.8f), 0.2f, 1.4f, MaterialLibrary.Wood, 6);
                }
            }
            GameObject deck = new GameObject("PierDeck");
            deck.transform.SetParent(t, false);
            deck.transform.position = new Vector3(c.x - 210f, 0.2f, c.z);
            deck.AddComponent<BoxCollider>().size = new Vector3(56f, 0.2f, 8f);
            AddSolidWall(t, "IslePierRailA", new Vector3(c.x - 210f, 1.5f, c.z - 4.4f), new Vector3(56f, 3f, 0.4f));
            AddSolidWall(t, "IslePierRailB", new Vector3(c.x - 210f, 1.5f, c.z + 4.4f), new Vector3(56f, 3f, 0.4f));
            AddSolidWall(t, "IslePierEnd", new Vector3(c.x - 238.5f, 1.5f, c.z), new Vector3(0.4f, 3f, 9f));
            MeshFactory.StreetLight(t, new Vector3(c.x - 200f, 0.3f, c.z - 3.4f), 270f, true);
            MeshFactory.StreetLight(t, new Vector3(c.x - 200f, 0.3f, c.z + 3.4f), 90f, true);
            MeshFactory.NeonSign(t, "IslandSign", "ADA LİMANI", new Color(1f, 0.6f, 0.2f), new Vector3(c.x - 190f, 5f, c.z - 6f), 7f, 1.2f, 90f);

            // ring wall keeps people on the island (open at the pier)
            int segs = 40;
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f)) < 7f) continue;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (FarIslandRadius - 2f);
                GameObject seg = new GameObject("IsleWall");
                seg.transform.SetParent(t, false);
                seg.transform.position = new Vector3(p.x, 3f, p.z);
                seg.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                seg.AddComponent<BoxCollider>().size = new Vector3(2f * Mathf.PI * FarIslandRadius / segs + 1.5f, 6f, 2f);
            }

            // palms around the shore
            for (int i = 0; i < 46; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float rad = 128f + (float)r.NextDouble() * 44f;
                MeshFactory.Palm(propRoot, new Vector3(c.x + Mathf.Cos(a) * rad, 0.2f, c.z + Mathf.Sin(a) * rad), 0.8f + (float)r.NextDouble() * 0.5f, r.Next());
            }
        }

        void BuildIslandPlaza(Transform t, Vector3 pc)
        {
            MeshFactory.Cylinder(t, "Fountain", new Vector3(pc.x, 0.7f, pc.z), 4.5f, 1.0f, MaterialLibrary.Concrete, 20);
            MeshFactory.Cylinder(t, "FountainWater", new Vector3(pc.x, 1.22f, pc.z), 4f, 0.06f, MaterialLibrary.Water, 20);
            MeshFactory.Cylinder(t, "FountainSpout", new Vector3(pc.x, 1.9f, pc.z), 0.35f, 1.5f, MaterialLibrary.Concrete, 10);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                MeshFactory.Bench(t, new Vector3(pc.x + Mathf.Cos(a) * 9f, 0.19f, pc.z + Mathf.Sin(a) * 9f), -Mathf.Rad2Deg * a + 90f);
                MeshFactory.Palm(propRoot, new Vector3(pc.x + Mathf.Cos(a + 0.8f) * 15f, 0.19f, pc.z + Mathf.Sin(a + 0.8f) * 15f), 1f, 100 + i);
            }
            MeshFactory.NeonSign(t, "PlazaSign", "ADA MEYDANI", new Color(0.3f, 0.9f, 1f), new Vector3(pc.x, 5f, pc.z - 12f), 8f, 1.3f);
            MeshFactory.Cylinder(t, "PlazaSignPole", new Vector3(pc.x, 2.5f, pc.z - 12f), 0.12f, 5f, MaterialLibrary.Metal, 6);
            ParkingSpots.Add(new Vector3(pc.x + 18f, 0.2f, pc.z + 4f)); ParkingRotations.Add(90f);
        }

        /// <summary>A few parked cars on the island (the traffic system only reaches the main grid).</summary>
        private bool islandCarsSpawned;

        public void SpawnIslandCars()
        {
            if (islandCarsSpawned) return;
            islandCarsSpawned = true;
            Vector3 c = FarIslandCenter;
            string[] ids = { "sedan", "taxi", "coupe", "pickup", "suv", "sedan" };
            Vector3[] pos =
            {
                new Vector3(c.x - 30f, 0.3f, c.z + 20f), new Vector3(c.x + 30f, 0.3f, c.z - 15f), new Vector3(c.x + 4f, 0.3f, c.z - 30f),
                new Vector3(c.x - 62f, 0.3f, c.z + 30f), new Vector3(c.x + 58f, 0.3f, c.z + 28f), new Vector3(c.x - 90f, 0.3f, c.z - 30f)
            };
            float[] yaw = { 0f, 180f, 90f, 0f, 180f, 90f };
            for (int i = 0; i < ids.Length; i++) VehicleFactory.Spawn(ids[i], pos[i], yaw[i], true, false);
        }
    }
}
