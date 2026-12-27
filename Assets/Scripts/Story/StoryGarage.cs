using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.9: the pair stops stealing: a car of their own, and Rıza Usta's container that becomes the garage.</summary>
    public partial class StoryMode
    {
        // ================================================================ Kendi Araban
        IEnumerator Araba()
        {
            AtHomeIfFar(); ShopInstance s = ShopNear(ShopKind.CarDealer, HomeDoor) ?? ShopNear(ShopKind.Casino, HomeDoor); Vector3 d = s.entrance; float yaw = YawTo(d, s.center), ky; Vector3 k = Kerb(d, out ky), g = Land(d - Fwd(yaw) * 1.6f);
            HomeCar(); Chat(Nomi, "Kaan, bu hafta kaç araba çaldık?", Kaan, "Saymadım.", Nomi, "Ben saydım. Dokuz. Gece rüyamda bile alarm çalıyor.", Kaan, "Ne yapalım, otobüse mi binelim?", Nomi, "Paramız var artık. Kendi arabamızı alalım. Ruhsatlı, sigortalı, bizim.");
            yield return Reach(k, 14f, "Araba galerisine git", "GALERİ"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor o = Amca("Galerici Orhan", g, yaw + 180f, 31, null, false);
            yield return Reach(g, 5f, "Galerici Orhan'la konuş", "ORHAN", -1);
            string[] ids = { "sedan", "suv", "coupe", "sport", "luxury" }; List<string> can = new List<string>(), names = new List<string>(); List<float> cost = new List<float>();
            foreach (string id in ids) { VehicleDef v0 = GameData.Vehicle(id); if (v0 == null) continue; float p = Mathf.Round(v0.price * 0.8f / 100f) * 100f; if (id == "sedan") p = Mathf.Min(p, Mathf.Max(0f, Mathf.Floor(G.Money / 100f) * 100f)); else if (p > G.Money) continue; can.Add(id); cost.Add(p); names.Add(v0.name + "  ·  " + UIFactory.Money(p)); }
            yield return Scene(ArabaFilm(g, yaw, o)); Mate.Follow();
            int pick = 0, col = 0; yield return Choice("HANGİSİ SENİN OLSUN?", "Tanıdık indirimi yapıldı. Parayı eve varınca ödersin.\nNakit: " + UIFactory.Money(G.Money), names.ToArray(), i => pick = i);
            string[] cn = { "Kırmızı", "Beyaz", "Siyah", "Mavi", "Turuncu" }; Color[] cc = { new Color(0.75f, 0.05f, 0.05f), new Color(0.93f, 0.93f, 0.93f), new Color(0.04f, 0.04f, 0.05f), new Color(0.06f, 0.22f, 0.6f), new Color(0.95f, 0.4f, 0.05f) };
            yield return Choice("RENGİ NE OLSUN?", names[pick], cn, i => col = i);
            ClearTraffic(k, 7f); Vehicle v = Keep(VehicleFactory.Spawn(can[pick], k + Vector3.up * 0.1f, ky, true, false)); v.claimed = true; v.Repaint(cc[col]);
            if (!auto) Subtitles.Say(o.name, "Buyurun, anahtar. Eve kadar bir deneyin. Beğenmezseniz geri getirin.", o.color, StoryLineSecs);
            yield return GetIn(v, "Yeni arabana bin"); MustLive(v, "Araba daha ödenmeden hurda oldu. Orhan çok üzüldü.");
            Chat(Nomi, "Kokluyor musun? Yeni araba kokusu.", Kaan, "Direksiyonda kablo sarkmıyor. Garip bir his.", Nomi, "Radyo da bizim istasyonda. Önceki sahibi yok çünkü!", Kaan, "Bunu kimse bizden alamaz.", Nomi, "Çizersen ben alırım elinden.");
            yield return Reach(HomeDoor, 13f, "Kendi arabanla eve git", "EV", 1, v); MustLive(null, ""); yield return GetOut("Arabadan in");
            float pay = Mathf.Min(cost[pick], G.Money); if (pay > 0f) G.SpendMoney(pay); temp.Remove(v); if (Garage_Add(v, cost[pick])) G.Notify(v.def.name + " artık senin! Telefondan GARAJIM'a bak.", UITheme.Good); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f);
            yield return Talk(Nomi, "Hayırlı olsun ortak! Bir eksiği kaldı: garajı."); yield return Talk(Kaan, "Sokakta mı yatacak bu güzellik? Bir çaresine bakarız.");
        }
        static bool Garage_Add(Vehicle v, float paid) { return ViceCity.Garage.Of(v) != null || ViceCity.Garage.Add(v, paid) != null; }
        IEnumerator ArabaFilm(Vector3 g, float yaw, StoryActor o)
        {
            Meet(g - Fwd(yaw) * 2f, yaw, o); Wide(g, yaw); yield return 1f;
            yield return Lines(o, "Hoş geldiniz! Bakmak bedava, dokunmak bedava, kaçırmak yasak.", Kaan, "Niye kaçıralım canım?", o, "Geçen ay vitrinden bir araba kendi kendine gitti de.", Nomi, "Çok ayıp! Kim yapar böyle şeyi?", Kaan, "...Biz satın almaya geldik. Parayla.",
                o, "Parayla mı? Durun, oturayım.", Nomi, "Ruhsatı bizim adımıza olsun. Polis çevirince gururla uzatacağım.", o, "Sevdim sizi. Yüzde yirmi indirim. Hangisini beğendiniz?");
        }

        // ================================================================ Konteyner Garaj
        IEnumerator Konteyner()
        {
            ContainerGarage kg = ContainerGarage.I; if (!ContainerGarage.Owned)
            {
                AtHomeIfFar(); HomeCar(); Chat(Kaan, "Arabanın üstüne yine martı oturmuş.", Nomi, "Garaj kirası aylık iki bin. Araba bizden iyi yerde yaşayacak.", Kaan, "Cemal Usta bir isim verdi: limanda Rıza Usta. Konteyner satıyormuş.", Nomi, "Konteyner mi? Teneke kutu yani.", Kaan, "Teneke kutu ama bizim teneke kutumuz.");
                Vector3 m = Open(Land(new Vector3(664f, 4f, -214f), 0f), 7f); float y = 0f; float free = -1f; for (int a = 0; a < 8; a++) { RaycastHit h; float len = Physics.SphereCast(m + Vector3.up * 1.5f, 0.6f, Fwd(a * 45f), out h, 22f, Solid, QueryTriggerInteraction.Ignore) ? h.distance : 22f; if (len > free) { free = len; y = a * 45f + 180f; } }
                int[] paint = { 1, 0, 3 }; for (int i = 0; i < 3; i++) { GameObject c = Keep(ContainerGarage.Shell(transform, i + 1, ContainerGarage.Paints[paint[i]])); Vector3 at = m + Fwd(y) * 4.6f + Right(y) * ((i - 1) * 7.2f); at.y = Land(at, 3f).y - 0.04f; c.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, y + 180f, 0f)); }
                StoryActor r = Amca("Rıza Usta", m, y + 180f, 23, new Color(0.95f, 0.5f, 0.08f));
                yield return Reach(m, 22f, "Limandaki Rıza Usta'ya git", "RIZA USTA"); if (G.InVehicle) yield return GetOut("Arabadan in"); yield return Reach(m, 4.5f, "Rıza Usta'yla konuş", "RIZA USTA", -1);
                yield return Scene(KonteynerFilm(m, y, r)); Mate.Follow();
                List<string> names = new List<string>(); List<int> lv = new List<int>(); List<float> cost = new List<float>(); for (int i = 0; i < 3; i++) { ContainerGarage.Size z = ContainerGarage.Sizes[i]; float p = i == 0 ? Mathf.Min(z.price, Mathf.Floor(G.Money / 100f) * 100f) : z.price; if (p > G.Money) continue; lv.Add(i + 1); cost.Add(p); names.Add(z.name + "  ·  " + z.note + "  ·  " + UIFactory.Money(p)); }
                int pick = 0, col = 0; yield return Choice("RIZA USTA'NIN KONTEYNERLERİ", "Sonradan da büyütebilirsin.\nNakit: " + UIFactory.Money(G.Money), names.ToArray(), i => pick = i); yield return Choice("NE RENK BOYAYALIM?", names[pick], ContainerGarage.PaintNames, i => col = i);
                Chat(r, "Siz eve gidin, vinç arkanızdan geliyor!", Nomi, "Rıza Usta çay ısmarlamadan bırakmayacak sandım.", Kaan, "Cebimde termos var. Zorla verdi."); yield return Reach(HomeDoor, 13f, "Eve dön, konteyneri karşıla", "EV"); if (G.InVehicle) yield return GetOut("Arabadan in");
                yield return FadeOut(0.4f); kg.Own(lv[pick], col); if (!kg.Standing) { FadeIn(); throw new StoryFail("Konteynere yer bulunamadı."); } if (cost[pick] > 0f) G.SpendMoney(Mathf.Min(cost[pick], G.Money));
                yield return Scene(KonteynerIner(kg, r)); Mate.Follow();
            }
                kg.Stand(); Vector3 f = kg.Front; float fy = kg.FrontYaw; OwnedCar own = null; foreach (OwnedCar q in ViceCity.Garage.Cars) if (q.box > 0) own = q;
                if (own == null)
                {
                    foreach (OwnedCar q in ViceCity.Garage.Cars) if (q.live != null && !q.wrecked && FlatDist(q.live.transform.position, f) < 90f) own = q;
                    if (own == null) { if (ViceCity.Garage.Cars.Count > 0) { own = ViceCity.Garage.Cars[ViceCity.Garage.Cars.Count - 1]; own.wrecked = false; own.health = 1f; float ky; Vector3 k = Kerb(f + Fwd(fy) * 5f, out ky); ClearTraffic(k, 6f); if (own.live != null) Destroy(own.live.gameObject); ViceCity.Garage.Make(own, k + Vector3.up * 0.2f, ky); } else { Vehicle hv = HomeCar(); temp.Remove(hv); own = ViceCity.Garage.Add(hv, 0f); } }   // no car of his own: Rıza Usta's old one is a present
                    yield return GetIn(own.live, "Kendi arabana bin"); Vehicle mine = own.live; Text("Konteynerin kapısına yanaş, yavaşla ve [E]'ye bas"); Goal(f, "KONTEYNER", false); float autoAt = Time.time + 2f;
                    while (!kg.Inside) { if (auto && Time.time > autoAt && mine != null) { mine.transform.position = mine.rb.position = f + Fwd(fy) * 3f + Vector3.up * 0.3f; mine.rb.linearVelocity = Vector3.zero; yield return null; StartCoroutine(kg.Go(mine)); autoAt = Time.time + 5f; } yield return null; } HideGoal();
                }
                else { Text("Konteynerine gir"); Goal(f, "KONTEYNER", false); float autoAt = Time.time + 1f; while (!kg.Inside) { if (auto && Time.time > autoAt) { StartCoroutine(kg.Go(null)); autoAt = Time.time + 5f; } yield return null; } HideGoal(); }
                Chat(Kaan, "İçi dışından büyük bunun!", Nomi, "Rıza Usta buna iç mimari diyor.", Kaan, "Şuraya bir koltuk. Şu duvara da bir tablo.", Nomi, "Tabloyu bu sefer satın alalım ama."); int had = kg.ItemCount; G.AddMoney(1500f, true); G.Notify("Rıza Usta'dan ev hediyesi: $1.500 eşya parası!", UITheme.Good); float t0 = Time.time;
                Text("[E]'ye bas, EŞYA AL'dan bir şey seç, beğendiğin yere bırak"); while (kg.ItemCount <= had || kg.Carrying) { if (!kg.Inside) { Text("Konteynerine geri dön ve bir eşya al"); while (!kg.Inside) yield return null; Text("[E]'ye bas, EŞYA AL'dan bir şey seç, beğendiğin yere bırak"); } if (auto && Time.time > t0 + 2f) { kg.Gift("armchair", 2.4f, 6f, 270f); kg.Gift("t1", 0f, 6f, 270f); kg.Gift("hali0", 1.6f, 6f, 90f); } yield return null; }
                yield return auto ? 2.5f : 0.6f; yield return Talk(Nomi, "Tamam, burası oldu. Artık sokakta kalan bir arabamız yok."); Text("İstediğin kadar döşe. Bitince dışarı çık"); while (kg.Inside) { if (auto && Time.time > t0 + 9f) { StartCoroutine(kg.Out(null)); t0 = Time.time; } yield return null; }
                yield return Talk(Kaan, "Ev, araba, garaj. Neredeyse normal insanlar gibiyiz."); yield return Talk(Nomi, "Neredeyse.");
        }
        IEnumerator KonteynerFilm(Vector3 m, float y, StoryActor r)
        {
            Meet(m - Fwd(y) * 1.7f, y, r); Wide(m, y); yield return 1f;
            yield return Lines(r, "Hoş geldiniz evlatlar! Rıza Usta. Kırk yıldır demir kutu satarım.", Kaan, "Usta, bize garaj lazım. Apartmanın önüne sığacak.", r, "Bunlar Şangay'ı da gördü, Hamburg'u da. Sizin sokağı da görsün.", Nomi, "İçi biraz dar değil mi?",
                r, "Dar mı? Ben içini öyle yaparım ki, girince kaybolursun. Buna iç mimari derler evladım.", Kaan, "Arabayı da koyacağız, koltuğu da, tabloyu da.", r, "Koy tabii! Benimkinde sobayla kanarya var. Hadi, hangisi sizin olsun?");
        }
        IEnumerator KonteynerIner(ContainerGarage kg, StoryActor r)
        {
            Vector3 f = kg.Front; float y = kg.FrontYaw; Transform box = kg.Body; Vector3 p = box.position; box.position = p + Vector3.up * 9f; Me.At(Land(f + Fwd(y) * 2.2f + Right(y) * 1.2f, 2f), y + 180f); Mate.At(Land(f + Fwd(y) * 2.4f + Right(y) * 2.6f, 2f), y + 190f); r.At(Land(f + Fwd(y) * 1.8f - Right(y) * 2.6f, 2f), y + 150f);
            List<GameObject> rope = new List<GameObject>(); foreach (int sx in new[] { -1, 1 }) rope.Add(MeshFactory.Box(box, "Halat", new Vector3(sx * 1.6f, 9f, 0f), new Vector3(0.05f, 14f, 0.05f), MaterialLibrary.Metal, false, false));
            StoryCam.Move(f + Fwd(y) * 9f - Right(y) * 5f + Vector3.up * 2.4f, f + Fwd(y) * 7.5f - Right(y) * 3.5f + Vector3.up * 2f, () => Vector3.Lerp(box.position, p, 0.6f) + Vector3.up * 1.5f, 6f, 50f, 0.1f); FadeIn(0.5f); float t = 0f;
            while (t < 1f) { t += Time.deltaTime / 4.2f; if (Skipping) t = 1f; box.position = p + Vector3.up * 9f * (1f - Mathf.SmoothStep(0f, 1f, t)); yield return null; }
            box.position = p; foreach (GameObject g in rope) Destroy(g); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.CarCrash, 0.35f, 0.55f); VFX.Impact(p + Vector3.up * 0.2f + Fwd(y) * 1.4f, Vector3.up, new Color(0.8f, 0.75f, 0.65f)); yield return 0.6f;
            yield return Lines(r, "Milimetrik! Boyası da kurudu sayılır. Bir gün dokunmayın.", Nomi, "Elim boya oldu bile.", r, "Demedim mi! Anahtar bu. Arabanızı kapıya yanaştırın, gerisi kolay. Hayırlı olsun evlatlar!");
        }
    }
}
