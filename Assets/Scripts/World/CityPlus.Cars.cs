using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: a car dealer with a workshop in every city: an open lot with cars on show, a salesman, and a yellow bay where the player's own car is changed.</summary>
    public partial class CityPlus
    {
        static readonly string[] DealerNames = { "SAHİL MOTORS", "BOĞAZ OTO GALERİ", "NOMI MOTORS" };
        Vector3 lot; bool lotOk; Vector3 lotKerb; ShopInstance dealer, bay; readonly List<GameObject> shown = new List<GameObject>(); int shownDay = -1; Transform lotRoot; float lotYaw;
        /// <summary>The dealer of the city the player is in.</summary>
        public static bool DealerNow(out Vector3 at, out string name) { at = Vector3.zero; name = ""; if (I == null || I.place < 0 || !I.lotOk) return false; at = I.lot; name = DealerNames[I.place]; return true; }

        void Dealer()
        {
            lotOk = false; shown.Clear(); lotRoot = null; Physics.SyncTransforms(); Vector3 c = place == 0 ? new Vector3(40f, 0f, 120f) : place == 1 ? OrtakoyMap.I.PitchMiddle : NomiCity.Spawn; float half = 8.5f; bool found = false;
            // next to a street, so that a car can drive in; a smaller lot where the city is dense
            foreach (float h in new[] { 8.5f, 7f, 5.5f }) { foreach (float edge in new[] { 9f, 22f }) if (Plot(c, 35f, place == 0 ? 620f : 420f, h, h, out lot, out lotYaw, 700, edge)) { found = true; half = h; break; } if (found) break; }
            if (!found) { Debug.Log("[Sehir+] galeri icin yer yok, yer=" + place); return; }
            Vector3 lane; float ly; if (StreetSpot.Lane(lot, out lane, out ly)) { Vector3 d = lane - lot; lotYaw = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0f ? 90f : 270f) : (d.z > 0f ? 0f : 180f); lotKerb = Feet(lane); } else lotKerb = lot;
            lotOk = true; string name = DealerNames[place]; Transform t = lotRoot = Group("OtoGaleri", lot, lotYaw); float k = half / 8.5f; Color c1 = place == 0 ? C(1f, 0.3f, 0.35f) : place == 1 ? C(0.25f, 0.7f, 1f) : C(0.3f, 0.5f, 1f);
            Material wall = M(C(0.92f, 0.92f, 0.94f)), dark = M(C(0.12f, 0.13f, 0.16f)), tile = M(C(0.42f, 0.43f, 0.46f)), met = MaterialLibrary.Metal, yel = MaterialLibrary.CarPaint(C(0.98f, 0.78f, 0.1f)), neon = MaterialLibrary.Neon(c1, "galeri" + place);
            B(t, "Zemin", 0f, 0.03f, 0f, half * 2f, 0.06f, half * 2f, tile); B(t, "Arka", 0f, 2f, -half + 0.2f, half * 2f, 4f, 0.3f, wall, true); B(t, "Cati", 0f, 4.05f, -half + 2.4f * k, half * 2f, 0.18f, 4.8f * k, dark); B(t, "Serit", 0f, 3.9f, -half + 4.85f * k, half * 2f, 0.16f, 0.08f, neon);
            foreach (float x in new[] { -half + 0.3f, 0f, half - 0.3f }) B(t, "Kolon", x, 2f, -half + 4.6f * k, 0.18f, 4f, 0.18f, met, true); MeshFactory.NeonSign(t, "GaleriTabela", name, c1, new Vector3(0f, 4.75f, -half + 4.8f * k), 8.5f * k, 1.1f, 180f);
            // the desk with the salesman
            Vector3 desk = new Vector3(-half * 0.55f, 0f, -half + 2.6f * k); B(t, "Masa", desk.x, 0.52f, desk.z, 1.9f, 0.95f, 0.75f, dark, true); B(t, "MasaUst", desk.x, 1.02f, desk.z, 2f, 0.05f, 0.85f, wall); B(t, "Ekran", desk.x - 0.4f, 1.25f, desk.z - 0.05f, 0.5f, 0.34f, 0.03f, neon);
            Man seller = Person(t.TransformPoint(desk + new Vector3(0.2f, 0.06f, -0.85f)), lotYaw, null, t); seller.r.anim.SetTalking(true);
            // the workshop bay
            Vector3 bp = new Vector3(half * 0.55f, 0f, -half + 3.1f * k); foreach (float x in new[] { -1.7f, 1.7f }) { B(t, "Lift", bp.x + x, 1.2f, bp.z, 0.22f, 2.4f, 0.3f, yel, true); B(t, "Cizgi", bp.x + x * 0.88f, 0.07f, bp.z + 0.4f, 0.1f, 0.02f, 5f, yel); } B(t, "Dolap", bp.x, 0.9f, -half + 0.65f, 2.2f, 1.7f, 0.5f, MaterialLibrary.CarPaint(C(0.8f, 0.12f, 0.1f)), true); MeshFactory.NeonSign(t, "AtolyeTabela", "MODİFİYE", C(1f, 0.8f, 0.2f), new Vector3(bp.x, 3.2f, -half + 0.45f), 3f * k, 0.6f, 180f);
            MeshFactory.StreetLight(t, new Vector3(half - 0.5f, 0f, half - 0.6f), 180f); MeshFactory.StreetLight(t, new Vector3(-half + 0.5f, 0f, half - 0.6f), 180f); if (place == 2) NomiCity.AddLamp(NomiCity.I.transform.InverseTransformPoint(lot) + Vector3.up * 3.4f);
            dealer = new ShopInstance { kind = ShopKind.CarDealer, name = name, zone = "", center = t.TransformPoint(new Vector3(0f, 0f, -half)), entrance = t.TransformPoint(new Vector3(0f, 0f, half + 1f)) }; bay = new ShopInstance { kind = ShopKind.Mechanic, name = name + " ATÖLYE", zone = "", center = lot, entrance = t.TransformPoint(bp) };
            Add(t.TransformPoint(desk + new Vector3(0f, 0.1f, 1f)), 2.6f, () => "[E]  " + name + "  ·  araba al", () => { G.Shop.Open(dealer); if (dice.Next(2) == 0) Say("Satıcı", One(new[] { "Hoş geldin! Hepsinin motoru temiz, boyası orijinal.", "Beğendiğini söyle, rengini de sen seç.", "Paketli alırsan modifiyesi hazır gelir, uğraşmazsın." }), 5f); });
            Add(t.TransformPoint(bp + new Vector3(0f, 0.1f, 2f)), 2.4f, () => "Modifiye için arabanla sarı çizgilerin arasına gir", () => { });
            Show(); Debug.Log("[Sehir+] galeri " + name + " yer " + lot.ToString("0") + " boy " + half);
        }
        /// <summary>The cars on show change every day.</summary>
        void Show()
        {
            foreach (GameObject g in shown) if (g != null) Destroy(g); shown.Clear(); shownDay = G.Day; if (lotRoot == null) return; string[] ids = { "sport", "super", "suv", "luxury", "coupe", "sedan", "pickup", "minivan" }; int n = SmartBoard.On || GInput.Mobile ? 2 : 4; float half = -lotRoot.InverseTransformPoint(dealer.center).z;
            for (int i = 0; i < n; i++)
            {
                VehicleDef d = GameData.Vehicle(ids[(shownDay * 3 + i) % ids.Length]); GameObject g = new GameObject("GaleriAraba"); g.transform.SetParent(lotRoot, false); g.transform.localPosition = new Vector3((i - (n - 1) * 0.5f) * half * 0.48f, 0.07f, half * 0.45f); g.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
                VehicleFactory.BuildVisual(g.transform, d); CarBody b = g.GetComponent<CarBody>(); ModelLibrary.DressVehicle(g.transform, d); if (b != null) b.SetPaint(Color.HSVToRGB(Mathf.Repeat(shownDay * 0.17f + i * 0.27f, 1f), i == 1 ? 0.05f : 0.75f, 0.85f)); BoxCollider bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, d.height * 0.5f, 0f); bc.size = new Vector3(d.width, d.height, d.length); shown.Add(g);
            }
            SmartBoard.Cull(lotRoot.gameObject, 130f);
        }
        void TickDealer()
        {
            if (!lotOk || G == null || !G.CanControl || G.IsModalOpen) return; if (G.Day != shownDay && (lot - Me).sqrMagnitude > 14400f) Show();
            Vehicle v = Pl.CurrentVehicle; if (v == null || v.SpeedKmh > 12f || v.def.boat || v.air != null) return; Vector3 p = v.transform.position, a = p - bay.entrance, b = p - lotKerb; a.y = b.y = 0f; if (a.sqrMagnitude > 30f && b.sqrMagnitude > 42f) return;
            if (G.Wanted > 0) { if (G.Hud != null) G.Hud.SetPrompt("Polis peşindeyken atölye kapalı"); return; } if (G.Hud != null) G.Hud.SetPrompt("[G]  " + DealerNames[place] + "  ·  modifiye ve muayene"); if (GInput.GetKeyDown(KeyCode.G)) CarDesk(v);
        }
    }

    /// <summary>7.11: what the dealers sell: every model, and three packages of each real car.</summary>
    public static class CarShop
    {
        static readonly string[][] Cats = {
            new[] { "ARABA", "sedan", "taxi", "minivan", "luxury" }, new[] { "SPOR", "coupe", "sport", "super" }, new[] { "ARAZİ", "suv", "pickup", "atv" },
            new[] { "MOTOR", "motorcycle", "chopper", "sportbike" }, new[] { "BÜYÜK", "truck", "caravan", "tractor" }, new[] { "KÜÇÜK", "bicycle", "escooter", "skate" } };
        static readonly string[] Pack = { "", "  ·  SPOR PAKET", "  ·  FULL PAKET" }, PackText = { "Fabrika çıkışı. Rengini sen seç.", "Motor +%12, spor jant, spor egzoz, açık cam filmi", "Motor +%25, altın jant, GT kanat, yarış egzozu, neon, koyu film" };
        static readonly float[] PackPrice = { 1f, 1.18f, 1.45f };
        static bool Packs(VehicleDef d) { return d.cls != VehicleClass.Bike && d.id != "tractor" && d.id != "caravan"; }
        public static void List(List<ShopItemDef> l)
        {
            foreach (string[] c in Cats) for (int i = 1; i < c.Length; i++)
            {
                VehicleDef d = GameData.Vehicle(c[i]); if (d == null || d.price <= 0) continue;
                for (int k = 0; k < (Packs(d) ? 3 : 1); k++) l.Add(new ShopItemDef("car" + d.id + k, d.name + Pack[k], Mathf.RoundToInt(d.price * PackPrice[k] / 50f) * 50, "car", k, d.id) { cat = c[0], button = "AL", description = (Packs(d) ? PackText[k] : "Rengini sen seç.") + "   ·   " + Mathf.RoundToInt(d.maxSpeed) + " km/s" });
            }
        }
        static readonly string[] ColorNames = { "Kırmızı", "Beyaz", "Siyah", "Mavi", "Sarı", "Yeşil" };
        static readonly Color[] Colors = { new Color(0.8f, 0.05f, 0.07f), new Color(0.93f, 0.93f, 0.92f), new Color(0.03f, 0.03f, 0.04f), new Color(0.06f, 0.22f, 0.75f), new Color(0.96f, 0.74f, 0.06f), new Color(0.05f, 0.42f, 0.18f) };
        /// <summary>The colour first, then the money, then the car stands at the nearest street.</summary>
        public static void Pick(ShopInstance s, ShopItemDef it)
        {
            GameManager g = GameManager.I; string no = Why(it); if (no != null) { g.Notify(no, UITheme.Bad); return; } g.Shop.Close(); List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>(); InteriorManager m = InteriorManager.I;
            for (int i = 0; i < Colors.Length; i++) { int k = i; o.Add(new InteriorManager.ChoiceOption(ColorNames[i], () => { m.CloseChoice(); Buy(s, it, Colors[k]); }, i == 2 ? UITheme.Muted : Colors[i])); } o.Add(new InteriorManager.ChoiceOption("VAZGEÇ", m.CloseChoice, UITheme.Muted)); m.ShowChoice(it.name, "Hangi renk olsun?   " + UIFactory.Money(it.price), o);
        }
        static string Why(ShopItemDef it) { GameManager g = GameManager.I; if (Garage.Full) return "Garajın dolu (" + Garage.Max + " araba). Önce telefondan birini sat."; if (g.InVehicle) return "Önce araçtan in."; if (g.Wanted > 0) return "Aranırken araba satmazlar."; return g.Money < it.price ? "Paran yetmiyor." : null; }
        static void Buy(ShopInstance s, ShopItemDef it, Color paint)
        {
            GameManager g = GameManager.I; string no = Why(it); if (no != null) { g.Notify(no, UITheme.Bad); return; } Vector3 at, from = InteriorManager.I.Inside ? s.entrance : g.Player.transform.position; float yaw;
            if (!StreetSpot.Find(from, 6f, 45f, true, out at, out yaw) && !StreetSpot.Find(from, 20f, 110f, true, out at, out yaw)) { g.Notify("Teslim edecek boş yer yok. Biraz sonra tekrar dene.", UITheme.Amber); return; } if (!g.SpendMoney(it.price)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; }
            int k = Mathf.RoundToInt(it.value); OwnedCar c = new OwnedCar { id = it.weaponId, paid = it.price, paint = ColorUtility.ToHtmlStringRGB(paint) }; if (k > 0) { c.tune = k == 1 ? 1.12f : 1.25f; c.rim = k == 1 ? 1 : 3; c.pipe = k; c.film = k; if (k == 2) { c.wing = 2; c.neon = "1AF2FF"; } }
            Vehicle v = Garage.Make(c, at + Vector3.up * 0.35f, yaw); if (v == null) { g.AddMoney(it.price, false); g.Notify("Araba getirilemedi, paran geri verildi.", UITheme.Bad); return; }
            Garage.Cars.Add(c); Vehicle.LastPlayerCar = v; Waypoint.Set(at); g.Notify(v.def.name + " senin! " + Mathf.RoundToInt((at - from).magnitude) + " m ötede, haritada ARACIM diye duruyor.", UITheme.Good); if (AudioManager.I != null) { AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f); AudioManager.I.PlaySfx(Sfx.Horn, at, 0.6f); }
        }
    }
}
