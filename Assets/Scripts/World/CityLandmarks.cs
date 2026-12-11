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
            MeshFactory.NeonSign(block, "PoliceSign", "VCPD", new Color(0.2f, 0.45f, 1f), new Vector3(c.x, 7.2f, c.z - 14.2f), 8f, 2f);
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
            GameObject e = MeshFactory.Building(parent, "Estate", new Vector3(c.x, c.y, c.z), 18f + (float)rng.NextDouble() * 10f, 16f + (float)rng.NextDouble() * 8f, 7f + (float)rng.NextDouble() * 4f, facade, MaterialLibrary.Roof);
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
            float h = 80f;
            float north = 558f + (GameData.GridMaxZ - 8) * 60f;
            // (the old north wall is gone: the city continues into Kuzey Vice, CityNorth.cs)
            AddWall(b.transform, new Vector3(0, h * 0.5f, -558), new Vector3(1120, h, 2));
            // west side: two walls leave a 24 m gap for the road to the gang base
            AddWall(b.transform, new Vector3(-558, h * 0.5f, -285), new Vector3(2, h, 546));
            AddWall(b.transform, new Vector3(-558, h * 0.5f, (12f + north) * 0.5f), new Vector3(2, h, north - 12f));
            // east side: the big beach (x 533..700, z -552..140) replaces the old wall in front of the sea
            AddWall(b.transform, new Vector3(558, h * 0.5f, 199), new Vector3(2, h, 118));
            AddWall(b.transform, new Vector3(558, h * 0.5f, (337f + north) * 0.5f), new Vector3(2, h, north - 337f));
            AddWall(b.transform, new Vector3(630, h * 0.5f, 140), new Vector3(144, h, 2));          // north edge of the beach
            AddWall(b.transform, new Vector3(633, h * 0.5f, -558), new Vector3(146, h, 2));         // south edge of the beach
            AddWall(b.transform, new Vector3(702, h * 0.5f, -381.5f), new Vector3(2, h, 353));       // sea edge, south of the pier
            AddWall(b.transform, new Vector3(702, h * 0.5f, -27.5f), new Vector3(2, h, 335));        // sea edge, north of the pier (gap = the pier)
            // island ring (leave a gap toward the bridge)
            for (int i = 0; i < 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 185f)) < 18f) continue;
                Vector3 p = IslandCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 153f;
                GameObject seg = new GameObject("IslandWall");
                seg.transform.SetParent(b.transform, false);
                seg.transform.position = new Vector3(p.x, 3f, p.z);
                seg.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
                BoxCollider bc = seg.AddComponent<BoxCollider>();
                bc.size = new Vector3(42f, 6f, 2f);
            }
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
            MapCamera.backgroundColor = new Color(0.02f, 0.06f, 0.1f);
            MapCamera.nearClipPlane = 1f;
            MapCamera.farClipPlane = 900f;
            MapCamera.allowHDR = false;
            MapCamera.allowMSAA = false;
            MapCamera.depth = -20;
            MapCamera.enabled = false;
            int mapRes = GInput.Mobile ? 1536 : 2048;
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
            MinimapRT = new RenderTexture(GInput.Mobile ? 256 : 320, GInput.Mobile ? 256 : 320, 16, RenderTextureFormat.ARGB32);
            MinimapRT.name = "ViceCityMinimapRT";
            MinimapRT.Create();
            MinimapCamera.targetTexture = MinimapRT;
            // phones get a smaller minimap too (top-left); a 256 texture keeps the extra pass cheap
        }

        void RenderFullMap()
        {
            if (MapCamera == null || MapRT == null) return;
            MapCamera.enabled = true;
            MapCamera.Render();
            MapCamera.enabled = false;

        }
    }
}
