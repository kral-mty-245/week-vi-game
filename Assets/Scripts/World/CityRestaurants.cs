using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: "Restoran Caddesi" — two rival fast-food places side by side: MFC (Mehar Fast Food Corner: chicken and
    /// burgers) and Tom Pearls Fast Food (a gross-out joke menu). Each has its own logo board, a framed door, its own
    /// menu and its own crowd of fans in its colours who hang around the front and trash-talk the other side.
    /// </summary>
    public partial class CityGenerator
    {
        public const string MfcName = "MFC · Mehar Fast Food Corner";
        public const string TomName = "Tom Pearls Fast Food";
        public static readonly Color MfcRed = new Color(0.86f, 0.06f, 0.08f);
        public static readonly Color TomBrown = new Color(0.45f, 0.27f, 0.1f);

        void BuildMfc(Transform block, Vector3 c) { BuildFastFood(block, c, true); }
        void BuildTomPearls(Transform block, Vector3 c) { BuildFastFood(block, c, false); }
        /// <summary>Restoran Caddesi: the two rivals wall to wall on one plot.</summary>
        void BuildFoodStreet(Transform block, Vector3 c)
        {
            BuildFastFood(block, c + new Vector3(-10f, 0f, 0f), true);
            BuildFastFood(block, c + new Vector3(10f, 0f, 0f), false);
        }

        void BuildFastFood(Transform block, Vector3 c, bool mfc)
        {
            Debug.Log("[Food] " + (mfc ? "MFC" : "TomPearls") + " at " + c);
            LandmarkPoints.Add(c);
            Color main = mfc ? MfcRed : TomBrown;
            Material wall = MaterialLibrary.CarPaint(mfc ? new Color(0.96f, 0.95f, 0.93f) : new Color(0.93f, 0.78f, 0.35f));
            MeshFactory.Building(block, mfc ? "MfcBody" : "TomBody", new Vector3(c.x, 0.18f, c.z), 16f, 18f, 7f, wall, MaterialLibrary.Roof);
            // logo board on the roof edge
            float fz = c.z - 9.25f;
            if (mfc)
            {
                // red-white-red stripes with the name, like a bucket label
                MeshFactory.Box(block, "MfcBoard", new Vector3(c.x, 9.2f, fz), new Vector3(9f, 4.2f, 0.2f), MaterialLibrary.CarPaint(Color.white));
                MeshFactory.Box(block, "MfcStripeL", new Vector3(c.x - 3.6f, 9.2f, fz - 0.12f), new Vector3(1.4f, 4.2f, 0.05f), MaterialLibrary.CarPaint(MfcRed));
                MeshFactory.Box(block, "MfcStripeR", new Vector3(c.x + 3.6f, 9.2f, fz - 0.12f), new Vector3(1.4f, 4.2f, 0.05f), MaterialLibrary.CarPaint(MfcRed));
                MeshFactory.NeonSign(block, "MfcLogo", "MFC", MfcRed, new Vector3(c.x, 9.6f, fz - 0.2f), 5f, 2.2f);
                MeshFactory.NeonSign(block, "MfcSub", "MEHAR FAST FOOD CORNER", new Color(0.1f, 0.1f, 0.1f), new Vector3(c.x, 7.8f, fz - 0.2f), 5.6f, 0.7f);
            }
            else
            {
                MeshFactory.Box(block, "TomBoard", new Vector3(c.x, 9.2f, fz), new Vector3(8.5f, 4.2f, 0.2f), MaterialLibrary.CarPaint(new Color(0.98f, 0.85f, 0.25f)));
                MeshFactory.Box(block, "TomBand", new Vector3(c.x, 8.1f, fz - 0.12f), new Vector3(8.5f, 1.1f, 0.05f), MaterialLibrary.CarPaint(TomBrown));
                MeshFactory.NeonSign(block, "TomLogo", "TOM PEARLS", TomBrown, new Vector3(c.x, 9.9f, fz - 0.2f), 6.8f, 1.8f);
                MeshFactory.NeonSign(block, "TomSub", "FAST FOOD", new Color(1f, 0.95f, 0.8f), new Vector3(c.x, 8.1f, fz - 0.2f), 4f, 0.8f);
            }
            BuildStorefront(block, c, 16f, 18f, main, mfc ? "MFC" : "TOM PEARLS", false);
            // outdoor tables in the team colours
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 t = new Vector3(c.x + i * 5.5f, 0.2f, c.z - 12.5f);
                MeshFactory.Cylinder(block, "Table", t + Vector3.up * 0.5f, 0.06f, 1f, MaterialLibrary.Metal, 8);
                MeshFactory.Cylinder(block, "TableTop", t + Vector3.up * 1.02f, 0.7f, 0.06f, MaterialLibrary.CarPaint(main), 14);
                MeshFactory.Cylinder(block, "Umbrella", t + Vector3.up * 2.6f, 1.6f, 0.08f, MaterialLibrary.CarPaint(main), 14);
                MeshFactory.Cylinder(block, "UmbrellaPole", t + Vector3.up * 1.8f, 0.04f, 1.6f, MaterialLibrary.Metal, 6);
            }
            AddShop(ShopKind.Burger, mfc ? MfcName : TomName, new Vector3(c.x, 0.24f, c.z - 22.5f), c, block.gameObject, true);
            FastFoodRivals r = GetComponent<FastFoodRivals>() ?? gameObject.AddComponent<FastFoodRivals>();
            r.Register(mfc, block, new Vector3(c.x, 0.24f, c.z - 14f));
        }

        /// <summary>The menus (EconomySystem asks before its normal Burger list).</summary>
        public static bool FastFoodMenu(ShopInstance shop, List<ShopItemDef> list)
        {
            if (shop == null || shop.name == null) return false;
            if (shop.name == MfcName)
            {
                list.Add(new ShopItemDef("mfc_bucket", "Mehar Kova Tavuk (+60 HP)", 24, "heal", 60));
                list.Add(new ShopItemDef("mfc_zinger", "Acılı Tavuk Burger (+35 HP)", 12, "heal", 35));
                list.Add(new ShopItemDef("mfc_wings", "Çıtır Kanat x8 (+30 HP)", 10, "heal", 30));
                list.Add(new ShopItemDef("mfc_burger", "Corner Double Burger (+40 HP)", 14, "heal", 40));
                list.Add(new ShopItemDef("mfc_fries", "Patates + Ayran (+15 HP)", 6, "heal", 15));
                return true;
            }
            if (shop.name == TomName)
            {
                // the joke menu: cheap, and it barely fills you up
                list.Add(new ShopItemDef("tom_iskender", "Kaka İskender (+5 HP)", 9, "heal", 5));
                list.Add(new ShopItemDef("tom_wrap", "Ekmek Arası Kaka (+4 HP)", 5, "heal", 4));
                list.Add(new ShopItemDef("tom_cis", "Çiş Çorbası (+3 HP)", 4, "heal", 3));
                list.Add(new ShopItemDef("tom_kusmuk", "Kusmuk Çorbası (+3 HP)", 4, "heal", 3));
                list.Add(new ShopItemDef("tom_choc", "Sıcak Çikolata (ishal usulü) (+2 HP)", 3, "heal", 2));
                return true;
            }
            return false;
        }
    }

    /// <summary>The two fan crowds in front of MFC and Tom Pearls. Offline only; spawned when the player is near.</summary>
    public class FastFoodRivals : MonoBehaviour
    {
        class Side { public Transform block; public Vector3 local; public Vector3 front { get { return block.TransformPoint(local); } } public List<Pedestrian> fans = new List<Pedestrian>(); }
        readonly Side[] sides = new Side[2];
        float tick, talk;

        static readonly string[] MfcLines = { "MFC en iyisi, Tom Pearls rezalet!", "Tom Pearls'ten yiyen hastaneye gider.", "Mehar usta tavuğu efsane yapıyor!" };
        static readonly string[] TomLines = { "MFC'nin tavuğu lastik gibi!", "Tom Pearls sonsuza kadar!", "MFC'ciler buradan defolsun!" };

        public void Register(bool mfc, Transform block, Vector3 front) { sides[mfc ? 0 : 1] = new Side { block = block, local = block.InverseTransformPoint(front) }; }   // the plot may be turned afterwards

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.OnlineMode || g.Npcs == null) return;
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 1.5f;
            Vector3 pp = g.Player.transform.position;
            for (int s = 0; s < 2; s++)
            {
                Side sd = sides[s];
                if (sd == null || sd.block == null) continue;
                Vector3 front = sd.front;
                float d = Vector3.Distance(pp, front);
                sd.fans.RemoveAll(p => p == null || p.IsDead);
                if (d < 160f && sd.fans.Count < 7)
                {
                    Vector3 at = front + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-3f, 3f));
                    Pedestrian p = g.Npcs.SpawnCivilian(at);
                    if (p != null)
                    {
                        Color team = s == 0 ? CityGenerator.MfcRed : CityGenerator.TomBrown;
                        if (p.rig != null && p.rig.shirtRenderer != null) p.rig.shirtRenderer.material.color = team;
                        sd.fans.Add(p);
                    }
                }
                else if (d > 300f) { foreach (Pedestrian p in sd.fans) if (p != null) { g.Npcs.pedestrians.Remove(p); Destroy(p.gameObject); } sd.fans.Clear(); }
                // fans don't wander off: pull strays back towards their restaurant
                foreach (Pedestrian p in sd.fans)
                    if (p != null && Vector3.Distance(p.transform.position, front) > 14f) p.transform.position = front + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-2f, 2f));
            }
            talk -= 1.5f;
            if (talk <= 0f && sides[0] != null && sides[1] != null && (Vector3.Distance(pp, sides[0].front) < 40f || Vector3.Distance(pp, sides[1].front) < 40f))
            {
                talk = 9f;
                bool m = Random.value < 0.5f;
                g.Notify((m ? "MFC fanı: " : "Tom Pearls fanı: ") + (m ? MfcLines : TomLines)[Random.Range(0, 3)], m ? CityGenerator.MfcRed : new Color(0.9f, 0.7f, 0.3f));
            }
        }
    }
}
