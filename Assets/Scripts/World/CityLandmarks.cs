using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public partial class CityGenerator
    {
        bool BuildLandmark(int gx, int gz, Vector3 center, Transform block, long key)
        {
            if (gx == 0 && gz == 0) { BuildMotel(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 1 && gz == 0) { BuildMarket(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == -1 && gz == 0) { BuildGunshop(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == -2 && gz == 0) { BuildGarage(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 0 && gz == 1) { BuildClub(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 0 && gz == -3) { BuildBank(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 2 && gz == 0) { BuildRealEstate(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == -3 && gz == 0) { BuildClothing(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 4 && gz == 0) { BuildMarina(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 5 && gz == -5) { BuildPort(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == -3 && gz == 3) { BuildHospital(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 3 && gz == -2) { BuildPolice(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 2 && gz == 1) { BuildHotel(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == -6 && gz == 5) { BuildCasino(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 0 && gz == -4) { BuildViceTower(block, center); landmarkBlocks[key] = true; return true; }
            if (gx == 0 && gz == -1) { BuildApartment(block, center); landmarkBlocks[key] = true; return true; }
            return false;
        }

        void BuildMotel(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("deco");
            MeshFactory.Building(block, "MotelWingL", new Vector3(c.x - 9f, 0.18f, c.z + 2f), 16f, 20f, 9f, facade, MaterialLibrary.Roof);
            MeshFactory.Building(block, "MotelWingR", new Vector3(c.x + 9f, 0.18f, c.z + 2f), 16f, 20f, 9f, facade, MaterialLibrary.Roof);
            MeshFactory.Building(block, "MotelOffice", new Vector3(c.x, 0.18f, c.z - 10f), 13f, 12f, 4.5f, facade, MaterialLibrary.Roof);
            for (int i = 0; i < 5; i++)
            {
                MeshFactory.Box(block, "MotelDoor", new Vector3(c.x - 14f + i * 3.2f, 1.45f, c.z - 8.08f), new Vector3(1.3f, 2.6f, 0.08f), MaterialLibrary.Wood);
                MeshFactory.Box(block, "MotelDoor2", new Vector3(c.x + 3.5f + i * 3.2f, 1.45f, c.z - 8.08f), new Vector3(1.3f, 2.6f, 0.08f), MaterialLibrary.Wood);
            }
            MeshFactory.Box(block, "MotelWalk", new Vector3(c.x, 0.28f, c.z - 7.2f), new Vector3(40f, 0.2f, 2.2f), MaterialLibrary.Concrete);
            MeshFactory.NeonSign(block, "MotelSign", "VACANCY", new Color(1f, 0.22f, 0.58f), new Vector3(c.x, 6.6f, c.z - 18.2f), 7.5f, 1.7f);
            MeshFactory.Palm(propRoot, new Vector3(c.x - 20f, 0.2f, c.z - 20f), 1.15f, rng.Next());
            MeshFactory.Palm(propRoot, new Vector3(c.x + 20f, 0.2f, c.z + 20f), 0.95f, rng.Next());
            MeshFactory.Pool(block, new Vector3(c.x, 0.2f, c.z + 16f), new Vector3(9f, 0.2f, 4f));
            BuildStorefront(block, c, 30f, 18f, new Color(1f, 0.22f, 0.58f), "OCEAN VIEW MOTEL");
            AddShop(ShopKind.Hotel, "Ocean View Motel", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            ParkingSpots.Add(new Vector3(c.x - 8f, 0.1f, c.z - 24.3f)); ParkingRotations.Add(90f);
            ParkingSpots.Add(new Vector3(c.x + 8f, 0.1f, c.z - 24.3f)); ParkingRotations.Add(90f);
            SpawnPoint = new Vector3(c.x, 0.5f, c.z - 20f);
        }

        void BuildMarket(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("suburban");
            MeshFactory.Building(block, "MarketBody", new Vector3(c.x, 0.18f, c.z), 32f, 31f, 9f, facade, MaterialLibrary.Roof);
            MeshFactory.Box(block, "MarketAwning", new Vector3(c.x, 4.9f, c.z - 17.2f), new Vector3(28f, 0.2f, 4f), MaterialLibrary.Cloth(new Color(0.25f, 0.78f, 0.42f)));
            MeshFactory.NeonSign(block, "MarketSign", "ÇOK MARKET", new Color(0.25f, 1f, 0.5f), new Vector3(c.x, 7f, c.z - 17.5f), 13f, 2f);
            BuildStorefront(block, c, 32f, 31f, new Color(0.25f, 1f, 0.5f), "ÇOK MARKET", false);
            AddShop(ShopKind.Market, "L.A. Mart 24/7", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            for (int i = 0; i < 4; i++)
            {
                MeshFactory.Box(block, "Crate", new Vector3(c.x - 12f + i * 1.3f, 0.65f, c.z - 20f), new Vector3(1f, 1f, 1f), MaterialLibrary.Wood);
            }
            MeshFactory.Palm(propRoot, new Vector3(c.x + 20f, 0.2f, c.z - 20f), 1.1f, rng.Next());
        }

        void BuildGunshop(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("industrial");
            MeshFactory.Building(block, "GunshopBody", new Vector3(c.x, 0.18f, c.z), 26f, 27f, 8f, facade, MaterialLibrary.Roof);
            MeshFactory.Box(block, "Bars", new Vector3(c.x, 2.8f, c.z - 13.55f), new Vector3(20f, 2f, 0.08f), MaterialLibrary.Metal);
            MeshFactory.NeonSign(block, "GunSign", "IRON & LEAD", new Color(1f, 0.18f, 0.12f), new Vector3(c.x, 5.8f, c.z - 13.8f), 12f, 1.9f);
            BuildStorefront(block, c, 26f, 27f, new Color(1f, 0.18f, 0.12f), "IRON & LEAD", false);
            AddShop(ShopKind.Gunshop, "Iron & Lead", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            MeshFactory.Box(block, "Armor", new Vector3(c.x + 10f, 0.5f, c.z - 20f), new Vector3(1.2f, 0.8f, 0.8f), MaterialLibrary.Metal);
        }

        void BuildGarage(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("industrial");
            MeshFactory.Building(block, "GarageBody", new Vector3(c.x, 0.18f, c.z), 34f, 30f, 7.5f, facade, MaterialLibrary.Roof);
            MeshFactory.Box(block, "GarageDoor", new Vector3(c.x - 8f, 2.7f, c.z - 15.15f), new Vector3(9f, 5f, 0.12f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "GarageDoor2", new Vector3(c.x + 6f, 2.7f, c.z - 15.15f), new Vector3(9f, 5f, 0.12f), MaterialLibrary.Metal);
            MeshFactory.NeonSign(block, "GarageSign", "SUNSET GARAGE", new Color(1f, 0.62f, 0.15f), new Vector3(c.x, 6.1f, c.z - 15.4f), 14f, 1.8f);
            AddShop(ShopKind.Mechanic, "Sunset Garage", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            for (int i = 0; i < 4; i++) MeshFactory.Cylinder(propRoot, "Tire", new Vector3(c.x - 12f + i * 1.2f, 0.55f, c.z - 20f), 0.55f, 0.3f, MaterialLibrary.Rubber, 12);
            ParkingSpots.Add(new Vector3(c.x + 2f, 0.1f, c.z - 24.3f)); ParkingRotations.Add(90f);
        }

        void BuildClub(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("luxury");
            MeshFactory.Building(block, "ClubBody", new Vector3(c.x, 0.18f, c.z), 36f, 32f, 14f, facade, MaterialLibrary.Roof);
            MeshFactory.Box(block, "ClubBand", new Vector3(c.x, 9f, c.z - 16.2f), new Vector3(34f, 0.25f, 0.1f), MaterialLibrary.Neon(new Color(1f, 0.18f, 0.62f)));
            MeshFactory.NeonSign(block, "ClubSign", "SUNSET CLUB", new Color(1f, 0.18f, 0.62f), new Vector3(c.x, 11.5f, c.z - 16.5f), 17f, 2.5f);
            BuildStorefront(block, c, 36f, 32f, new Color(1f, 0.18f, 0.62f), "SUNSET CLUB", false);
            AddShop(ShopKind.Bar, "Sunset Club", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            for (int i = 0; i < 6; i++)
            {
                MeshFactory.Cylinder(block, "Bollard", new Vector3(c.x - 12f + i * 4.8f, 0.55f, c.z - 20.5f), 0.18f, 1.1f, MaterialLibrary.Metal, 8);
                MeshFactory.Sphere(block, "Bulb", new Vector3(c.x - 12f + i * 4.8f, 1.15f, c.z - 20.5f), Vector3.one * 0.22f, MaterialLibrary.Neon(new Color(1f, 0.3f, 0.7f)));
            }
            MeshFactory.Palm(propRoot, new Vector3(c.x - 20f, 0.2f, c.z - 18f), 1.2f, rng.Next());
            MeshFactory.Palm(propRoot, new Vector3(c.x + 20f, 0.2f, c.z - 18f), 1.2f, rng.Next());
        }

        void BuildBank(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("glass");
            MeshFactory.Building(block, "BankBody", new Vector3(c.x, 0.18f, c.z), 34f, 30f, 52f, facade, MaterialLibrary.Roof);
            MeshFactory.Box(block, "BankBase", new Vector3(c.x, 3f, c.z - 15.3f), new Vector3(28f, 0.3f, 1f), MaterialLibrary.LampWarm);
            MeshFactory.NeonSign(block, "BankSign", "OCEAN BANK", new Color(0.2f, 0.95f, 0.75f), new Vector3(c.x, 9f, c.z - 15.8f), 15f, 2f);
            BuildStorefront(block, c, 34f, 30f, new Color(0.2f, 0.95f, 0.75f), "OCEAN BANK", false);
            AddShop(ShopKind.Bank, "Ocean Bank", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
        }

        void BuildRealEstate(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("suburban");
            MeshFactory.Building(block, "RealtyBody", new Vector3(c.x, 0.18f, c.z), 25f, 25f, 10f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "RealtySign", "L.A. REALTY", new Color(0.55f, 1f, 0.4f), new Vector3(c.x, 6f, c.z - 13f), 11f, 1.8f);
            BuildStorefront(block, c, 25f, 25f, new Color(0.55f, 1f, 0.4f), "L.A. REALTY", false);
            AddShop(ShopKind.RealEstate, "L.A. Realty", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
        }

        void BuildClothing(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("deco");
            MeshFactory.Building(block, "ClothBody", new Vector3(c.x, 0.18f, c.z), 26f, 25f, 9f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "ClothSign", "NEON THREADS", new Color(0.72f, 0.3f, 1f), new Vector3(c.x, 6.3f, c.z - 13f), 12f, 1.9f);
            BuildStorefront(block, c, 26f, 25f, new Color(0.72f, 0.3f, 1f), "NEON THREADS", false);
            AddShop(ShopKind.Clothing, "Neon Threads", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            for (int i = 0; i < 3; i++)
            {
                MeshFactory.Cylinder(block, "Mannequin", new Vector3(c.x - 6f + i * 4f, 1.2f, c.z - 18f), 0.25f, 2.4f, MaterialLibrary.Cloth(new Color(0.95f, 0.4f, 0.7f)), 8);
            }
        }

        void BuildMarina(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("island");
            MeshFactory.Building(block, "MarinaBody", new Vector3(c.x, 0.18f, c.z), 28f, 26f, 8f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "MarinaSign", "STARFISH MARINA", new Color(0.18f, 0.75f, 1f), new Vector3(c.x, 6f, c.z - 13.5f), 14f, 1.9f);
            BuildStorefront(block, c, 28f, 26f, new Color(0.18f, 0.75f, 1f), "STARFISH MARINA", false);
            AddShop(ShopKind.Marina, "Catalina Marina", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            MeshFactory.Box(block, "BoatHull", new Vector3(c.x + 8f, 0.8f, c.z - 17f), new Vector3(6f, 1f, 2f), MaterialLibrary.CarPaint(new Color(0.9f, 0.95f, 1f)));
            MeshFactory.Box(block, "BoatCabin", new Vector3(c.x + 8f, 1.5f, c.z - 17f), new Vector3(2f, 1f, 1.4f), MaterialLibrary.DarkGlass);
        }

        void BuildPort(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("industrial");
            MeshFactory.Building(block, "PortOffice", new Vector3(c.x - 8f, 0.18f, c.z + 6f), 18f, 16f, 7f, facade, MaterialLibrary.Roof);
            MeshFactory.Building(block, "PortWarehouse", new Vector3(c.x + 6f, 0.18f, c.z + 4f), 22f, 20f, 10f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "PortSign", "L.A. PORT", new Color(0.9f, 0.7f, 0.3f), new Vector3(c.x, 8f, c.z - 16f), 12f, 1.8f);
            AddShop(ShopKind.Mechanic, "Port Garage", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            Color[] cols = { new Color(0.75f, 0.25f, 0.15f), new Color(0.15f, 0.45f, 0.65f), new Color(0.25f, 0.6f, 0.35f), new Color(0.65f, 0.55f, 0.15f) };
            for (int i = 0; i < 9; i++)
            {
                MeshFactory.Container(block, new Vector3(c.x - 16f + (i % 3) * 8f, 0.18f, c.z - 18f + (i / 3) * 5f), cols[i % cols.Length], i % 2 == 0 ? 0f : 90f);
            }
            MeshFactory.Box(block, "CraneBase", new Vector3(c.x + 16f, 5f, c.z + 12f), new Vector3(2f, 10f, 2f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "CraneArm", new Vector3(c.x + 7f, 10f, c.z + 12f), new Vector3(20f, 0.5f, 0.5f), MaterialLibrary.Metal);
            MeshFactory.Box(block, "CraneCable", new Vector3(c.x - 2f, 6f, c.z + 12f), new Vector3(0.08f, 8f, 0.08f), MaterialLibrary.Metal);
            MeshFactory.Palm(propRoot, new Vector3(c.x - 20f, 0.2f, c.z - 20f), 0.8f, rng.Next());
        }

        /// <summary>Where the player wakes up after dying: the pavement in front of Vice General.</summary>
        public static Vector3 HospitalDoor = Vector3.zero;

        void BuildHospital(Transform block, Vector3 c)
        {
            HospitalDoor = new Vector3(c.x, 0.6f, c.z - 26f);
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("suburban");
            MeshFactory.Building(block, "HospitalBody", new Vector3(c.x, 0.18f, c.z), 30f, 27f, 22f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "HospitalSign", "L.A. GENERAL", new Color(1f, 0.3f, 0.3f), new Vector3(c.x, 7f, c.z - 14f), 13f, 1.9f);
            MeshFactory.Box(block, "CrossV", new Vector3(c.x, 16f, c.z - 13.55f), new Vector3(1f, 4f, 0.08f), MaterialLibrary.LampRed);
            MeshFactory.Box(block, "CrossH", new Vector3(c.x, 16f, c.z - 13.55f), new Vector3(4f, 1f, 0.08f), MaterialLibrary.LampRed);
            BuildStorefront(block, c, 30f, 27f, new Color(1f, 0.3f, 0.3f), "L.A. GENERAL", false);
            AddShop(ShopKind.Hospital, "L.A. General Hospital", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            ParkingSpots.Add(new Vector3(c.x - 12f, 0.1f, c.z - 24.3f)); ParkingRotations.Add(90f);
        }

        void BuildPolice(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("glass");
            MeshFactory.Building(block, "PoliceBody", new Vector3(c.x, 0.18f, c.z), 30f, 28f, 15f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "PoliceSign", "WLPD", new Color(0.2f, 0.45f, 1f), new Vector3(c.x, 7.2f, c.z - 14.2f), 8f, 2f);
            MeshFactory.Box(block, "PoliceLightL", new Vector3(c.x - 4f, 4.6f, c.z - 14f), new Vector3(0.3f, 0.3f, 0.1f), MaterialLibrary.LampRed);
            MeshFactory.Box(block, "PoliceLightR", new Vector3(c.x + 4f, 4.6f, c.z - 14f), new Vector3(0.3f, 0.3f, 0.1f), MaterialLibrary.LampBlue);
            for (int i = 0; i < 3; i++)
            {
                ParkingSpots.Add(new Vector3(c.x - 8f + i * 8f, 0.1f, c.z - 24.3f));
                ParkingRotations.Add(90f);
            }
        }

        void BuildHotel(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("deco2");
            MeshFactory.Building(block, "HotelBody", new Vector3(c.x, 0.18f, c.z), 31f, 28f, 36f, facade, MaterialLibrary.Roof);
            MeshFactory.Building(block, "HotelTop", new Vector3(c.x, 36.2f, c.z), 20f, 18f, 8f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "HotelSign", "OCEAN VIEW", new Color(1f, 0.55f, 0.18f), new Vector3(c.x, 11f, c.z - 14.2f), 14f, 2.2f);
            BuildStorefront(block, c, 31f, 28f, new Color(1f, 0.55f, 0.18f), "OCEAN VIEW HOTEL", false);
            AddShop(ShopKind.Hotel, "Ocean View Hotel", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            MeshFactory.Palm(propRoot, new Vector3(c.x - 19f, 0.2f, c.z - 19f), 1.25f, rng.Next());
        }

        void BuildCasino(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("luxury");
            MeshFactory.Building(block, "CasinoBody", new Vector3(c.x, 0.18f, c.z), 34f, 30f, 21f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "CasinoSign", "GOLDEN PALM", new Color(1f, 0.78f, 0.2f), new Vector3(c.x, 10f, c.z - 15.3f), 17f, 2.6f);
            MeshFactory.Box(block, "GoldRoof", new Vector3(c.x, 21.5f, c.z), new Vector3(36f, 0.8f, 32f), MaterialLibrary.Neon(new Color(1f, 0.78f, 0.2f)));
            BuildStorefront(block, c, 34f, 30f, new Color(1f, 0.78f, 0.2f), "GOLDEN PALM", false);
            AddShop(ShopKind.Casino, "The Golden Palm", new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
        }

        void BuildViceTower(Transform block, Vector3 c)
        {
            LandmarkPoints.Add(c);
            Material facade = MaterialLibrary.Facade("glass");
            MeshFactory.Building(block, "ViceTower", new Vector3(c.x, 0.18f, c.z), 36f, 34f, 115f, facade, MaterialLibrary.Roof);
            MeshFactory.Building(block, "ViceTowerTop", new Vector3(c.x, 115.2f, c.z), 22f, 20f, 14f, facade, MaterialLibrary.Roof);
            MeshFactory.NeonSign(block, "TowerSign", "L.A. TOWER", new Color(0.3f, 0.65f, 1f), new Vector3(c.x, 22f, c.z - 17.2f), 16f, 2.4f);
            AddAntenna(block, new Vector3(c.x, 129.3f, c.z), 18f);
        }

        void BuildIsland()
        {
            GameObject island = new GameObject("StarfishIsland");
            island.transform.SetParent(StaticRoot, false);
            MeshFactory.Cylinder(island.transform, "SandBase", new Vector3(IslandCenter.x, -0.1f, IslandCenter.z), 155f, 0.6f, MaterialLibrary.Sand, 40);
            MeshFactory.Cylinder(island.transform, "GrassBase", new Vector3(IslandCenter.x, 0.22f, IslandCenter.z), 148f, 0.25f, MaterialLibrary.Grass, 40);
            AddBoxCollider(island, new Vector3(290f, 0.8f, 290f), new Vector3(IslandCenter.x, -0.1f, IslandCenter.z));

            // driveway from bridge
            GameObject path = MeshFactory.Box(island.transform, "Driveway", new Vector3(665f, 0.33f, 310f), new Vector3(160f, 0.06f, 9f), MaterialLibrary.Asphalt);
            path.transform.rotation = Quaternion.Euler(0, -7f, 0);

            // Villa Vega
            BuildVilla(island.transform, new Vector3(740f, 0.35f, 320f));
            // other estates
            BuildEstate(island.transform, new Vector3(690f, 0.35f, 240f), new Color(0.9f, 0.9f, 0.84f));
            BuildEstate(island.transform, new Vector3(800f, 0.35f, 390f), new Color(0.75f, 0.82f, 0.9f));
            BuildEstate(island.transform, new Vector3(820f, 0.35f, 250f), new Color(0.88f, 0.75f, 0.62f));
            BuildEstate(island.transform, new Vector3(680f, 0.35f, 400f), new Color(0.68f, 0.78f, 0.72f));

            // pier
            GameObject pier = new GameObject("StarfishPier");
            pier.transform.SetParent(island.transform, false);
            for (int i = 0; i < 14; i++)
            {
                MeshFactory.Box(pier.transform, "Plank", new Vector3(840f + i * 4f, 0.45f, 320f), new Vector3(4f, 0.18f, 8f), MaterialLibrary.Wood);
                if (i % 2 == 0)
                {
                    MeshFactory.Cylinder(pier.transform, "Post", new Vector3(840f + i * 4f, 0.1f, 316f), 0.2f, 2.2f, MaterialLibrary.Wood, 6);
                    MeshFactory.Cylinder(pier.transform, "Post", new Vector3(840f + i * 4f, 0.1f, 324f), 0.2f, 2.2f, MaterialLibrary.Wood, 6);
                }
            }
            AddBoxCollider(pier, new Vector3(60f, 0.3f, 8f), new Vector3(868f, 0.45f, 320f));
            MeshFactory.NeonSign(pier.transform, "PierSign", "STARFISH PIER", new Color(0.2f, 0.85f, 1f), new Vector3(850f, 4f, 316f), 10f, 1.5f, 180f);
            // yacht
            GameObject yacht = MeshFactory.Empty(pier.transform, "Yacht", new Vector3(905f, 0.6f, 320f));
            MeshFactory.Box(yacht.transform, "Hull", new Vector3(0, 0.5f, 0), new Vector3(22f, 1.6f, 5f), MaterialLibrary.CarPaint(Color.white));
            MeshFactory.Box(yacht.transform, "Cabin", new Vector3(-1f, 1.7f, 0), new Vector3(9f, 1.4f, 4f), MaterialLibrary.DarkGlass);
            MeshFactory.Box(yacht.transform, "Deck", new Vector3(6f, 1.5f, 0), new Vector3(6f, 0.2f, 4.5f), MaterialLibrary.Wood);
            MeshFactory.Box(yacht.transform, "Stripe", new Vector3(0, 0.8f, 2.55f), new Vector3(20f, 0.2f, 0.08f), MaterialLibrary.Neon(new Color(0.1f, 0.8f, 1f)));

            // pier/beach palms
            for (int i = 0; i < 24; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 110f + (float)rng.NextDouble() * 34f;
                Vector3 p = new Vector3(IslandCenter.x + Mathf.Cos(a) * r, 0.3f, IslandCenter.z + Mathf.Sin(a) * r);
                MeshFactory.Palm(propRoot, p, 0.8f + (float)rng.NextDouble() * 0.5f, rng.Next());
            }
            // small marina shop
            AddShop(ShopKind.Marina, "Starfish Yacht Club", new Vector3(690f, 0.3f, 292f), new Vector3(690f, 0.3f, 310f), island, true);
            VillaPosition = new Vector3(740f, 0.5f, 320f);
            PierPosition = new Vector3(868f, 0.6f, 320f);
        }

        void BuildVilla(Transform parent, Vector3 c)
        {
            Material white = MaterialLibrary.Facade("island");
            MeshFactory.Building(parent, "VillaMain", new Vector3(c.x, c.y, c.z), 34f, 24f, 11f, white, MaterialLibrary.Roof);
            MeshFactory.Building(parent, "VillaWing", new Vector3(c.x - 20f, c.y, c.z + 2f), 12f, 16f, 8f, white, MaterialLibrary.Roof);
            MeshFactory.Box(parent, "VillaGlass", new Vector3(c.x, c.y + 4f, c.z - 12.1f), new Vector3(28f, 5f, 0.15f), MaterialLibrary.DarkGlass);
            MeshFactory.Box(parent, "VillaRoof", new Vector3(c.x, c.y + 11.2f, c.z), new Vector3(36f, 0.4f, 26f), MaterialLibrary.Concrete);
            MeshFactory.Pool(parent, new Vector3(c.x, c.y + 0.05f, c.z - 20f), new Vector3(14f, 0.2f, 6f));
            MeshFactory.Box(parent, "VillaGate", new Vector3(c.x, c.y + 2f, c.z - 25f), new Vector3(10f, 4f, 0.3f), MaterialLibrary.Metal);
            MeshFactory.NeonSign(parent, "VillaSign", "VILLA VEGA", new Color(0.75f, 0.35f, 1f), new Vector3(c.x, c.y + 7.2f, c.z - 12.5f), 12f, 1.8f);
            for (int i = 0; i < 4; i++)
            {
                MeshFactory.Cylinder(parent, "Column", new Vector3(c.x - 14f + i * 9.3f, c.y + 4.5f, c.z - 10f), 0.4f, 9f, white, 10);
            }
            for (int i = 0; i < 8; i++)
            {
                MeshFactory.Palm(parent, new Vector3(c.x - 26f + i * 7.5f, c.y, c.z - 24f), 1.1f + (float)rng.NextDouble() * 0.4f, rng.Next());
            }
            ParkingSpots.Add(new Vector3(c.x + 20f, 0.1f, c.z - 24.3f)); ParkingRotations.Add(90f);
        }

        void BuildEstate(Transform parent, Vector3 c, Color color)
        {
            Material facade = MaterialLibrary.Facade("island");
            float ew = 18f + (float)rng.NextDouble() * 10f, ed = 16f + (float)rng.NextDouble() * 8f, eh = 7f + (float)rng.NextDouble() * 4f; GameObject e = MeshFactory.Building(parent, "Estate", new Vector3(c.x, c.y, c.z), ew, ed, eh, facade, MaterialLibrary.Roof);
            Transform front = new GameObject("EvKapisi").transform; front.SetParent(parent, false); front.localPosition = c; OddDoor(front, 1, ew, ed, eh);
            MeshFactory.Pool(parent, new Vector3(c.x, c.y + 0.05f, c.z - 13f), new Vector3(7f, 0.2f, 4f));
            MeshFactory.NeonSign(parent, "EstateSign", "STARFISH", color, new Vector3(c.x, c.y + 5f, c.z - 9f), 6f, 1f);
            for (int i = 0; i < 3; i++) MeshFactory.Palm(parent, new Vector3(c.x - 10f + i * 10f, c.y, c.z - 15f), 0.8f, rng.Next());
        }

        void BuildBridge()
        {
            GameObject bridge = new GameObject("StarfishBridge");
            bridge.transform.SetParent(StaticRoot, false);
            MeshFactory.Box(bridge.transform, "Deck", new Vector3(577f, 0.16f, 300f), new Vector3(56f, 0.5f, 14f), MaterialLibrary.Asphalt, true);
            MeshFactory.Box(bridge.transform, "RailL", new Vector3(577f, 0.9f, 293.2f), new Vector3(56f, 0.2f, 0.3f), MaterialLibrary.Metal);
            MeshFactory.Box(bridge.transform, "RailR", new Vector3(577f, 0.9f, 306.8f), new Vector3(56f, 0.2f, 0.3f), MaterialLibrary.Metal);
            for (int i = 0; i < 7; i++)
            {
                MeshFactory.Box(bridge.transform, "RailPostL", new Vector3(553f + i * 8f, 0.7f, 293.2f), new Vector3(0.3f, 1.2f, 0.3f), MaterialLibrary.Metal);
                MeshFactory.Box(bridge.transform, "RailPostR", new Vector3(553f + i * 8f, 0.7f, 306.8f), new Vector3(0.3f, 1.2f, 0.3f), MaterialLibrary.Metal);
            }
            for (int i = 0; i < 4; i++)
            {
                MeshFactory.StreetLight(bridge.transform, new Vector3(555f + i * 15f, 0.35f, 293f), 0);
            }
        }

        void BuildBoundaries()
        {
            GameObject b = new GameObject("Boundaries");
            b.transform.SetParent(StaticRoot, false);
            // 7.1: no invisible walls at the sea any more (they also cut the ferry pier in two): everybody can swim, cars
            // sink (WorldGuard.cs). The land itself is solid far down, so nobody gets under it.
            float north = 558f + (GameData.GridMaxZ - 8) * 60f;
            WorldGuard.Clear();
            WorldGuard.AddRect(b.transform, -560f, 560f, -560f, north + 2f, 0f);
            WorldGuard.AddRect(b.transform, 559f, BeachX1, BeachZ0, BeachZ1, 0.03f);
            WorldGuard.AddRect(b.transform, GangLandX0, GangLandX1 + 1f, -GangLandZ, GangLandZ, 0f);
            WorldGuard.AddRect(b.transform, -NorthX - 20f, NorthX + 20f, NorthZ0 - 10f, NorthZ1 + 20f, 0f);
            WorldGuard.AddDisc(b.transform, IslandCenter, 154f, 0.2f);
            WorldGuard.AddDisc(b.transform, FarIslandCenter, FarIslandRadius, 0.17f);
            if (GetComponent<WorldGuard>() == null) gameObject.AddComponent<WorldGuard>();
        }

        void AddWall(Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject("InvisibleWall");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        void BuildDistantSkyline()
        {
            GameObject root = new GameObject("DistantSkyline");
            root.transform.SetParent(envRoot, false);
            Material mat = MaterialLibrary.CarPaint(new Color(0.22f, 0.28f, 0.36f));
            for (int i = 0; i < 46; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 1000f + (float)rng.NextDouble() * 500f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float h = 25f + (float)rng.NextDouble() * 130f;
                // keep the sea lane to the far island clear
                if ((p - FarIslandCenter).magnitude < 300f || (p.x > 650f && Mathf.Abs(p.z + 200f) < 280f)) continue;
                MeshFactory.Box(root.transform, "Skyline", new Vector3(p.x, h * 0.5f, p.z), new Vector3(18f + (float)rng.NextDouble() * 30f, h, 18f + (float)rng.NextDouble() * 30f), mat);
            }
        }

        void CreateMapCameras()
        {
            GameObject mapGo = new GameObject("MapCamera");
            mapGo.transform.SetParent(CityRoot, false);
            MapCamera = mapGo.AddComponent<Camera>();
            MapCamera.orthographic = true;
            MapCamera.orthographicSize = MapHalfExtent;
            MapCamera.transform.position = new Vector3(MapCenter.x, 380f, MapCenter.y);
            MapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            MapCamera.clearFlags = CameraClearFlags.SolidColor;
            MapCamera.backgroundColor = new Color(0.05f, 0.392f, 0.46f);   // the colour of the sea: the plane ends before the picture does
            MapCamera.nearClipPlane = 1f;
            MapCamera.farClipPlane = 900f;
            MapCamera.allowHDR = false;
            MapCamera.allowMSAA = false;
            MapCamera.depth = -20;
            MapCamera.enabled = false;
            int mapRes = GInput.Light ? 1536 : 2048;
            MapRT = new RenderTexture(mapRes, mapRes, 24, RenderTextureFormat.ARGB32);
            MapRT.name = "ViceCityMapRT";
            MapRT.Create();
            MapCamera.targetTexture = MapRT;

            GameObject miniGo = new GameObject("MinimapCamera");
            miniGo.transform.SetParent(CityRoot, false);
            MinimapCamera = miniGo.AddComponent<Camera>();
            MinimapCamera.orthographic = true;
            MinimapCamera.orthographicSize = 78f;
            MinimapCamera.transform.position = new Vector3(SpawnPoint.x, 180f, SpawnPoint.z);
            MinimapCamera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            MinimapCamera.clearFlags = CameraClearFlags.SolidColor;
            MinimapCamera.backgroundColor = new Color(0.02f, 0.05f, 0.08f);
            MinimapCamera.nearClipPlane = 1f;
            MinimapCamera.farClipPlane = 500f;
            MinimapCamera.allowHDR = false;
            MinimapCamera.allowMSAA = false;
            MinimapCamera.depth = -19;
            MinimapRT = new RenderTexture(GInput.Light ? 256 : 320, GInput.Light ? 256 : 320, 16, RenderTextureFormat.ARGB32);
            MinimapRT.name = "ViceCityMinimapRT";
            MinimapRT.Create();
            MinimapCamera.targetTexture = MinimapRT;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= MiniBegin; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += MiniBegin; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= MiniEnd; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += MiniEnd;
            // phones get a smaller minimap too (top-left); a 256 texture keeps the extra pass cheap
        }

        // the small map shows the streets without the snow
        void MiniBegin(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam) { if (cam == MinimapCamera && cam != null) MaterialLibrary.SnowLook(false); }
        void MiniEnd(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam) { if (cam == MinimapCamera && cam != null) MaterialLibrary.SnowLook(true); }

        void OnDestroy() { UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= MiniBegin; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= MiniEnd; }

        void RenderFullMap()
        {
            if (MapCamera == null || MapRT == null) return;
            float snow = MaterialLibrary.Snow; MaterialLibrary.SetSnow(0f);   // a white city on a white map tells nothing
            // 7.7: always drawn in the same light, high and soft: a low evening sun burnt one side of NOMI City white on the map
            Quaternion sr = Quaternion.identity; float si = 0f; Color sc = Color.white; bool fog = RenderSettings.fog; LightShadows sh = LightShadows.None;
            if (Sun != null) { sr = Sun.transform.rotation; si = Sun.intensity; sc = Sun.color; sh = Sun.shadows; Sun.transform.rotation = Quaternion.Euler(68f, 30f, 0f); Sun.intensity = 1.05f; Sun.color = new Color(1f, 0.97f, 0.92f); Sun.shadows = LightShadows.None; } RenderSettings.fog = false;
            Vector4 nf = Shader.GetGlobalVector("_NomiFogPar"), nd = Shader.GetGlobalVector("_NomiSunDir"); if (NomiCity.On) { Shader.SetGlobalVector("_NomiFogPar", new Vector4(0f, nf.y, nf.z, nf.w)); Vector3 u = new Vector3(nd.x * 0.35f, nd.y < 0f ? -1f : 1f, nd.z * 0.35f).normalized; Shader.SetGlobalVector("_NomiSunDir", new Vector4(u.x, u.y, u.z, nd.w)); }
            SmartBoard.ShowAll(true); MapCamera.enabled = true;
            MapCamera.Render();
            if (Sun != null) { Sun.transform.rotation = sr; Sun.intensity = si; Sun.color = sc; Sun.shadows = sh; } RenderSettings.fog = fog; if (NomiCity.On) { Shader.SetGlobalVector("_NomiFogPar", nf); Shader.SetGlobalVector("_NomiSunDir", nd); }
            MapCamera.enabled = false; SmartBoard.ShowAll(false); MaterialLibrary.SetSnow(snow);

        }
    }
}

namespace ViceCity
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// Keeps everybody on the right side of the ground: the land of Los Angeles is solid far down (nobody swims or falls in
    /// from below), a player who still ends up under it is lifted back, cars that leave the land sink, and spots where a
    /// character appears are checked so nobody starts inside a building.
    /// </summary>
    public class WorldGuard : MonoBehaviour
    {
        struct Land { public Vector4 rect; public Vector3 c; public float r, top; }
        static readonly List<Land> lands = new List<Land>();
        public static void Clear() { lands.Clear(); }

        /// <summary>A rectangle of land: solid from its surface down to 40 m.</summary>
        public static void AddRect(Transform parent, float x0, float x1, float z0, float z1, float top)
        {
            lands.Add(new Land { rect = new Vector4(x0, z0, x1, z1), top = top });
            GameObject g = new GameObject("SolidLand"); g.transform.SetParent(parent, false); g.transform.position = new Vector3((x0 + x1) * 0.5f, top - 20.02f, (z0 + z1) * 0.5f);
            g.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, 40f, z1 - z0);
        }

        /// <summary>A round island: a convex disc, solid down to 40 m.</summary>
        public static void AddDisc(Transform parent, Vector3 c, float r, float top)
        {
            lands.Add(new Land { c = c, r = r, top = top });
            const int n = 36; Vector3[] v = new Vector3[n * 2 + 2]; int[] t = new int[n * 12];
            v[n * 2] = Vector3.zero; v[n * 2 + 1] = Vector3.down * 40f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n; v[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); v[i + n] = v[i] + Vector3.down * 40f;
                int j = (i + 1) % n, k = i * 12;
                t[k] = i; t[k + 1] = n * 2; t[k + 2] = j; t[k + 3] = i + n; t[k + 4] = j + n; t[k + 5] = n * 2 + 1;
                t[k + 6] = i; t[k + 7] = j; t[k + 8] = i + n; t[k + 9] = j; t[k + 10] = j + n; t[k + 11] = i + n;
            }
            Mesh m = new Mesh { name = "SolidDisc", vertices = v, triangles = t }; m.RecalculateBounds();
            GameObject g = new GameObject("SolidLand"); g.transform.SetParent(parent, false); g.transform.position = new Vector3(c.x, top - 0.02f, c.z);
            MeshCollider mc = g.AddComponent<MeshCollider>(); mc.convex = true; mc.sharedMesh = m;
        }

        /// <summary>Surface height of the land here; false over the sea. pad &gt; 0 asks for a spot well inside the land.</summary>
        public static bool LandAt(Vector3 p, float pad, out float top)
        {
            top = 0f; if (p.z > 8000f) return NomiCity.Dry(p - NomiCity.Offset, pad);
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null && p.z < -3000f) return OrtakoyMap.I.Dry(p, out top);
            for (int i = 0; i < lands.Count; i++)
            {
                Land l = lands[i];
                bool on = l.r > 0f ? (new Vector2(p.x - l.c.x, p.z - l.c.z)).magnitude < l.r - pad : p.x > l.rect.x + pad && p.x < l.rect.z - pad && p.z > l.rect.y + pad && p.z < l.rect.w - pad;
                if (on) { top = l.top; return true; }
            }
            return false;
        }

        // ---------------------------------------------------------------- under the world, over the water
        float tick;
        readonly Dictionary<Vehicle, float> sinking = new Dictionary<Vehicle, float>();

        void Update()
        {
            tick -= Time.deltaTime; if (tick > 0f) return; tick = 0.2f;
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            PlayerController p = g.Player;
            if (!(InteriorManager.I != null && InteriorManager.I.Inside) && p.transform.position.x < 2300f && p.CurrentVehicle == null && !Ferry.Riding && p.FunSeat == null) Lift(p);
            for (int i = Vehicle.All.Count - 1; i >= 0; i--)
            {
                Vehicle v = Vehicle.All[i]; if (v == null || v.def == null || v.def.boat || v.air != null || v.rb == null || v.rb.isKinematic) continue;
                Vector3 q = v.transform.position; float top;
                if (q.y > (q.z > 8000f ? -2.05f : -0.9f) || q.x > 2300f) { if (sinking.Count > 0) sinking.Remove(v); continue; }
                if (LandAt(q, 0.5f, out top))
                {
                    // pushed into the ground by a crash: back on top of it
                    if (q.y < top - 1.2f) { v.rb.linearVelocity = Vector3.zero; v.rb.angularVelocity = Vector3.zero; v.transform.position = new Vector3(q.x, top + 1f, q.z); v.transform.rotation = Quaternion.Euler(0f, v.transform.eulerAngles.y, 0f); }
                    continue;
                }
                float t; sinking.TryGetValue(v, out t); t += 0.2f; sinking[v] = t;
                Vector3 vel = v.rb.linearVelocity; v.rb.linearVelocity = new Vector3(vel.x * 0.75f, Mathf.Max(vel.y, -1.1f), vel.z * 0.75f); v.rb.angularVelocity *= 0.7f;
                if (t <= 0.25f && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Splash, q, 1f);
                if (v == p.CurrentVehicle)
                {
                    if (t < 1.4f) continue;
                    p.ForceExitVehicle();
                    p.Teleport(new Vector3(q.x, Swimmers.FloatFeet, q.z), v.transform.eulerAngles.y);
                    g.Notify("Araç batıyor, yüz!", UITheme.Cyan);
                }
                else if (v.driver == null && t > 7f) { sinking.Remove(v); Destroy(v.gameObject); }
            }
        }

        static void Lift(PlayerController p)
        {
            Vector3 q = p.transform.position; float top;
            if (!LandAt(q, 0.6f, out top) || q.y > top - 0.9f) return;
            // tunnels and sunken yards are part of the map: there is a floor right under the feet there
            RaycastHit h;
            if (OrtakoyMap.PlayerInside && q.y > top - 6f && Physics.Raycast(q + Vector3.up * 0.4f, Vector3.down, out h, 1.2f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return;
            float y = top + 0.15f;
            if (Physics.Raycast(new Vector3(q.x, top + 2.4f, q.z), Vector3.down, out h, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) y = h.point.y + 0.08f;
            Debug.Log("[Guard] player under the ground at " + q + " -> " + y.ToString("0.00"));
            p.Teleport(SafeSpot(new Vector3(q.x, y, q.z)), p.transform.eulerAngles.y);
        }

        // ---------------------------------------------------------------- free places to stand
        static readonly Collider[] buf = new Collider[24];

        static bool Free(Vector3 p, out Vector3 at)
        {
            at = p; RaycastHit h;
            bool ort = p.z < -3000f && OrtakoyMap.I != null;
            if (ort && OrtakoyMap.I.QaWhere(p) == 2) return false;
            // from just above head height: a ray from higher up would find the roof of the house we are in
            if (!Physics.Raycast(p + Vector3.up * 2.3f, Vector3.down, out h, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return false;
            if (h.normal.y < 0.75f || h.point.y < Swimmers.SeaTop - 0.3f) return false;
            if (h.collider.GetComponentInParent<Vehicle>() != null || h.collider.GetComponentInParent<Pedestrian>() != null) return false;
            at = h.point + Vector3.up * 0.05f;
            int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * 0.55f, at + Vector3.up * 1.6f, 0.42f, buf, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (buf[i] is CharacterController || buf[i].GetComponentInParent<PlayerController>() != null || buf[i].name == "SwitchTwin") continue;
                return false;
            }
            // houses are hollow shells: walls on at least three sides close by plus a roof mean we are in one
            int walls = 0;
            for (int i = 0; i < 8; i++) if (Physics.Raycast(at + Vector3.up * 1.2f, Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward, 9f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) walls++;
            if (walls >= 7) return false;
            if (walls >= 5 && Physics.Raycast(at + Vector3.up * 1.9f, Vector3.up, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return false;
            return true;
        }

        /// <summary>The nearest place to `want` where a person can stand in the open: not in a wall, a house, a car or the sea.</summary>
        public static Vector3 SafeSpot(Vector3 want)
        {
            Vector3 at; Physics.SyncTransforms();
            if (Free(want, out at)) return at;
            for (float r = 1.2f; r < 30f; r *= 1.35f)
                for (int i = 0; i < 12; i++)
                {
                    float a = (i + (r * 7f) % 1f) * Mathf.PI / 6f;
                    if (Free(want + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), out at)) { Debug.Log("[Guard] spot " + want + " was blocked -> " + at); return at; }
                }
            return want;
        }
    }
}
