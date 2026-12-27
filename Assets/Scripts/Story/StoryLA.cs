using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Chapter 2: the partnership. Jobs, holidays, Daire 6 and the last robbery that ends at sea.</summary>
    public partial class StoryMode
    {
        static Vector3 Garage { get { return ShopDoor(ShopKind.Mechanic, HomeDoor); } }
        StoryActor Cemal(Vector3 p, float yaw) { return Person("Cemal Usta", Land(p, 3f), yaw, new CharacterStyle { skin = new Color(0.78f, 0.58f, 0.44f), shirt = new Color(0.2f, 0.33f, 0.5f), pants = new Color(0.18f, 0.26f, 0.4f), hair = new Color(0.12f, 0.1f, 0.09f), hairStyle = 0, mouth = 2, brows = 1, hatOn = true, hat = new Color(0.6f, 0.1f, 0.1f), height = 1f }, new Color(1f, 0.65f, 0.35f)); }

        // ================================================================ Sipariş Listesi
        IEnumerator Siparis()
        {
            Vector3 g = Garage; float ky; Vector3 drop = Kerb(g, out ky);
            float yaw = YawTo(drop, g); StoryActor c = Cemal(g, yaw + 180f);
            yield return Scene(SiparisFilm(g, yaw, c)); Mate.Follow();
            string[] ids = { "sport", "suv", "luxury" }, names = { "kırmızı spor araba", "siyah cip", "beyaz lüks araba" };
            Color[] col = { new Color(0.8f, 0.05f, 0.05f), new Color(0.04f, 0.04f, 0.05f), new Color(0.95f, 0.95f, 0.95f) };
            ShopKind[] where = { ShopKind.Gym, ShopKind.Hotel, ShopKind.Casino };
            for (int i = 0; i < 3; i++)
            {
                float y; Vector3 k = Kerb(ShopDoor(where[i], g), out y);
                Vehicle v = Car(ids[i], k, y, col[i]); v.claimed = false; v.missionTarget = true;
                yield return Reach(k, 26f, (i + 1) + ". araba: " + names[i] + ". Yanına git", (i + 1) + ". ARABA");
                if (i == 1)
                {
                    for (int q = 0; q < 3; q++) Foe(k + Right(y) * (4f + q) + Fwd(y) * (q * 2f - 2f), false, "fist", 70f);
                    if (!auto) Subtitles.Say("Cip sahibi", "O arabaya bir adım daha yaklaşma!", CFoe, StoryLineSecs);
                    yield return KillAll("Cipin adamlarını hallet"); foes.Clear();
                }
                yield return GetIn(v, names[i] + ": bin ve götür");
                MustLive(v, "Sipariş arabası parçalandı.");
                if (i == 0) Chat(Nomi, "Bu ses... Motor şarkı söylüyor resmen.", Kaan, "Çizme, yeter. Cemal her çiziğe yüz dolar keser.");
                if (i == 2) { Chat(Nomi, "Kaan, alarm doğrudan karakola bağlıymış!", Kaan, "Şimdi mi söylüyorsun!"); yield return Evade(2, "Polisi atlat, arabayı çizdirme"); }
                yield return Reach(drop, 8f, "Arabayı Cemal Usta'ya götür", "TAMİRHANE", 1, v);
                MustLive(null, ""); yield return GetOut("Arabadan in");
                if (!auto) Subtitles.Say("Cemal Usta", i == 0 ? "Gözüme inanamıyorum. Tek çizik yok!" : i == 1 ? "Cip de tamam. Geriye kraliçe kaldı." : "Üçü de burada! Siz bu işin kitabını yazarsınız.", c.color, StoryLineSecs);
                yield return 1.6f; Vehicle gone = v; temp.Remove(v); if (gone != null) Destroy(gone.gameObject);
            }
        }
        IEnumerator SiparisFilm(Vector3 g, float yaw, StoryActor c)
        {
            Meet(g - Fwd(yaw) * 2f, yaw, c); Wide(g, yaw);
            yield return 1f;
            yield return Lines(c, "Kaan! Oğlum, tamirhane kapandı diye küstün sandım.", Kaan, "Sana küsülür mü usta? Bu Nomi, ortağım.", c, "Nomi ha? Elleri makine eli. Sevdim.",
                Nomi, "İş varmış diye duyduk.", c, "Bir koleksiyoncu üç araba istiyor. Kırmızı spor, siyah cip, beyaz lüks. Sahipleri de üç kâğıtçı, acımayın.",
                Kaan, "Kaç para?", c, "On beş bin. Çiziksiz gelirse ben de çay koyarım.", Nomi, "Çayı peşin alırız.");
        }

        // ================================================================ Kuyumcu
        IEnumerator Kuyumcu()
        {
            ShopInstance s = ShopNear(ShopKind.Jeweler, HomeDoor); Vector3 d = s.entrance; float yaw = YawTo(d, s.center);
            AtHomeIfFar(); HomeCar();
            Chat(Nomi, "Kuyumcunun sahibi sahte pırlanta satıyor. Geçen ay yirmi kişi dolandı.", Kaan, "Yani çalıntı malı çalacağız.", Nomi, "Robin Hood gibi düşün.", Kaan, "Robin Hood parayı dağıtıyordu.", Nomi, "Biz de kendimize dağıtıyoruz.");
            yield return Reach(d, 14f, "Kuyumcuya git", "KUYUMCU");
            if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(KuyumcuFilm(d, yaw)); Mate.Follow(); Arm(80);
            Text("Kuyumcuya gir. Silahını doğrult, sonra arka odadaki kasayı del."); Goal(d, "KUYUMCU", false);
            float t0 = Time.time;
            while (!(WalkIns.I != null && WalkIns.I.Entered && WalkIns.I.Current == s)) { if (auto && Time.time - t0 > 2f) { WalkIns.I.Enter(s); } yield return null; }
            HideGoal(); bool told = false; t0 = Time.time;
            while (!WalkIns.I.Looted)
            {
                if (!WalkIns.I.Entered) { Text("Kasa boşalmadan çıkma: kuyumcuya geri dön"); Goal(d, "KUYUMCU", false); while (!WalkIns.I.Entered) yield return null; HideGoal(); Text("Arka odadaki kasayı del"); }
                if (WalkIns.I.AlarmOn && !told) { told = true; if (!auto) Subtitles.Say("Nomi", "Alarm! Doksan saniyemiz yok, elini çabuk tut!", CNomi, StoryLineSecs); }
                if (auto && Time.time - t0 > 3f) break;
                yield return null;
            }
            Text("Çık ve kaç!"); if (!auto) Subtitles.Say("Nomi", "Hepsi çantada! Dışarı, dışarı!", CNomi, StoryLineSecs);
            while (InteriorManager.I.Inside) { if (auto) InteriorManager.I.ForceLeave(); yield return null; }
            yield return Evade(Mathf.Max(3, G.Wanted));
            yield return Talk(Nomi, "Temiz. Bu taşların hepsi gerçek, sahteleri vitrindeymiş!");
            yield return Reach(HomeDoor, 10f, "Eve dön", "EV");
        }
        void AtHomeIfFar() { if (auto && FlatDist(At, HomeDoor) > 60f) AtHome(); }
        IEnumerator KuyumcuFilm(Vector3 d, float yaw)
        {
            Meet(d - Fwd(yaw) * 4f, yaw, null); Wide(d - Fwd(yaw) * 4f, yaw); Mate.Turn(Me.Pos); Me.Turn(Mate.Pos);
            yield return Lines(Kaan, "Plan ne planlamacı?", Nomi, "Sen silahı çıkarınca içeride herkes donar. Arkada çelik kasa var, matkap yanımda.", Kaan, "Gardiyan?", Nomi, "Dört tane. İkisi uykucu, biri telefonda, biri de... ona dikkat et.", Kaan, "Adam gibi girelim, adam gibi çıkalım.");
        }

        // ================================================================ Zırhlı Araç
        IEnumerator Zirhli()
        {
            AtHomeIfFar(); HomeCar("suv");
            Vector3 a = ShopDoor(ShopKind.Bank, HomeDoor); float ky; Vector3 st = Kerb(a, out ky);
            List<Vector3> way = new List<Vector3>(Streets(st, ShopDoor(ShopKind.Museum, B(0f, -60f)))); way.AddRange(Streets(way[way.Count - 1], ShopDoor(ShopKind.Hospital, HomeDoor))); way.AddRange(Streets(way[way.Count - 1], st));
            Vehicle tr = Car("truck", Land(way[0]) + Vector3.up * 0.6f, YawTo(way[0], way[2]), new Color(0.16f, 0.22f, 0.2f)); tr.maxHealth = tr.health = 420f; tr.claimed = false;
            StoryRunner r = StoryRunner.Create(tr, way, 12.5f); r.loop = true;
            Chat(Nomi, "Zırhlı araç her gün aynı saatte aynı yoldan geçiyor.", Kaan, "Düzenli insanları severim.", Nomi, "Çarp, lastiklerini dağıt, ateş et. Durunca adamlar iner.", Kaan, "Sonra biz biniyoruz paraya.");
            Text("Zırhlı aracı durdur: çarp ya da ateş et"); bool warn = false; float autoAt = Time.time + 5f;
            while (tr != null && tr.health > 190f)
            {
                goalPos = tr.transform.position; if (!goalOn) Goal(goalPos, "ZIRHLI", true); else marker.SetPosition(goalPos);
                progress = "Zırh %" + Mathf.RoundToInt(Mathf.Clamp01((tr.health - 190f) / 230f) * 100f); ShowGoal();
                if (Time.frameCount % 90 == 0) { if (FlatDist(At, goalPos) > 70f) Waypoint.Set(goalPos); else Waypoint.Clear(); }
                if (!warn && tr.health < 400f) { warn = true; r.speed = 20f; G.SetWanted(1); if (!auto) Subtitles.Say("Nomi", "Fark etti, gaza bastı! Bırakma!", CNomi, StoryLineSecs); }
                if (auto && Time.time > autoAt) tr.health = 100f;
                yield return null;
            }
            if (tr == null) throw new StoryFail("Araç havaya uçtu, para yandı.");
            r.stop = true; tr.health = 180f; HideGoal(); Waypoint.Clear(); float wait = Time.time + 4f; while (tr.SpeedKmh > 4f && Time.time < wait) yield return null;
            tr.rb.isKinematic = true; tr.health = 999f; tr.maxHealth = 999f; Vector3 q = tr.transform.position; float y = tr.transform.eulerAngles.y; Arm(80);
            for (int i = 0; i < 4; i++) Foe(q + Right(y) * (i % 2 == 0 ? 3f : -3f) + Fwd(y) * (i < 2 ? 2f : -3f), false, i == 0 ? "shotgun" : "smg", 90f);
            yield return KillAll("Muhafızları durdur");
            List<Vector3> bags = new List<Vector3>(); for (int i = 0; i < 3; i++) { Vector3 p = Land(q - Fwd(y) * (4.8f + i * 0.2f) + Right(y) * (i - 1) * 1.6f); bags.Add(p); }
            List<GameObject> vis = new List<GameObject>(); foreach (Vector3 p in bags) vis.Add(Box(p + Vector3.up * 0.25f, new Vector3(0.55f, 0.5f, 0.5f), new Color(0.75f, 0.68f, 0.5f), y, false));
            yield return UseAll(bags, "[E]  Para torbasını al", "Para torbalarını topla", 0f, i => vis[i].SetActive(false), "PARA");
            yield return Evade(3);
            yield return Reach(HomeDoor, 10f, "Parayı eve götür", "EV");
        }

        // ================================================================ Kumda Yarış
        static Vector3 S(float x, float z) { return Land(new Vector3(x, 12f, z), 0f); }
        IEnumerator KumYarisi()
        {
            Vector3 p = S(600f, -120f); StoryActor d = Person("Deniz", p, 180f, null, new Color(0.4f, 0.9f, 0.9f));
            yield return Scene(KumFilm(p, d));
            List<Vector3> g = new List<Vector3> { S(590f, -95f), S(588f, 20f), S(612f, 105f), S(650f, 60f), S(640f, -60f), S(600f, -170f), S(566f, -260f), S(580f, -360f), S(620f, -470f), S(660f, -400f), S(640f, -300f), S(618f, -200f), S(590f, -95f) };
            yield return Race(g, "atv", new[] { "atv", "atv", "atv" }, new[] { "Nomi", "Deniz", "Kaya" }, 15f, 2);
            yield return Talk(Nomi, "Hile yaptın! Virajda önümü kestin!");
            yield return Talk(Kaan, "Ona strateji derler. Hadi, tatlılar kaybedenden.");
        }
        IEnumerator KumFilm(Vector3 p, StoryActor d)
        {
            Meet(p - Vector3.forward * 1.7f, 0f, d); Wide(p, 0f);
            yield return Lines(d, "Kumda yarış var! Ödül sekiz bin dolar. Cesaretiniz varsa tabii.", Nomi, "Ben de katılıyorum. Ayrı arabada.", Kaan, "Ortağına karşı mı?", Nomi, "Özellikle ortağıma karşı. Kaybeden tatlı ısmarlar.", Kaan, "Baklava mı?", Nomi, "Fıstıklı.", d, "Siz ikiniz kardeş misiniz?", Kaan, "Ortağız. Kavga daha resmî oluyor.");
        }

        // ================================================================ Vitrin
        IEnumerator Vitrin()
        {
            AtHomeIfFar(); HomeCar();
            ShopInstance s = ShopNear(ShopKind.CarDealer, HomeDoor) ?? ShopNear(ShopKind.Casino, HomeDoor); float y; Vector3 k = Kerb(s.entrance, out y);
            Vehicle v = Car("super", k, y, new Color(1f, 0.72f, 0.05f)); v.claimed = false; v.missionTarget = true;
            Chat(Kaan, "Cemal'in koleksiyoncusu bir tane daha istiyor. Sarı bir canavar.", Nomi, "Galerinin vitrini. Üç koruma, bir müdür.", Kaan, "Müdür kim?", Nomi, "Benim annemin arabasını elinden alan adam.", Kaan, "O zaman bunu zevkle yaparız.");
            yield return Reach(k, 30f, "Galeriye git", "GALERİ");
            Arm(60); for (int i = 0; i < 5; i++) Foe(k + Right(y) * (3.4f + i % 2 * 2f) + Fwd(y) * (i * 3f - 6f), false, i % 2 == 0 ? "pistol" : "smg", 80f);
            yield return KillAll("Galerinin korumalarını indir");
            yield return GetIn(v, "Sarı canavara bin"); MustLive(v, "Canavar parçalandı.");
            yield return Evade(3, "Polisi atlat. Bu araba her şeyden hızlı!");
            float gy; Vector3 drop = Kerb(Garage, out gy);
            yield return Reach(drop, 8f, "Arabayı Cemal Usta'ya götür", "TAMİRHANE", 1, v);
            MustLive(null, ""); yield return GetOut("Arabadan in");
            StoryActor c = Cemal(Garage, 0f); c.Turn(At);
            yield return Talk(c, "Aman Allah'ım... Bunu satmam, bununla evlenirim.");
            yield return Talk(Nomi, "Önce paramızı ver damat bey.");
        }

        // ================================================================ Müze Gecesi
        IEnumerator Muze()
        {
            ShopInstance s = ShopNear(ShopKind.Museum, HomeDoor) ?? ShopNear(ShopKind.Museum, HomeDoor, true); Vector3 d = s.entrance; float yaw = YawTo(d, s.center);
            AtHomeIfFar(); HomeCar(); G.DayNight.SetTime(23.2f);
            Chat(Nomi, "Müzede bir heykelcik var. Zengin bir adam özel koleksiyonundan ödünç vermiş: Viktor Karan.", Kaan, "Liman patronu Karan mı?", Nomi, "O. Adamdan çalmak günah sayılmaz.", Kaan, "Günah sayılmaz ama mezar sayılır.", Nomi, "Korktun mu?", Kaan, "Hesaplıyorum. Korkmak başka.");
            yield return Reach(d, 34f, "Müzeye git", "MÜZE");
            if (G.InVehicle) yield return GetOut("Arabadan in");
            // 7.9: the museum is open tonight, so there is no lock to pick; the guards stand inside, where the things to steal are
            Chat(Nomi, "Bu gece sergi gecesi, kapı herkese açık. Kilitle uğraşmak yok.", Kaan, "Gardiyanlar?", Nomi, "Üç tane. Hepsi içeride, eserlerin başında geziyor.");
            Text("Müzenin kapısından içeri gir"); Goal(d, "KAPI", false); float in0 = Time.time;
            while (!(WalkIns.I != null && WalkIns.I.Entered && WalkIns.I.Current == s)) { if (auto && Time.time - in0 > 2f) WalkIns.I.Enter(s); else if (!InteriorManager.I.Inside) Lead(d, 1.2f); yield return null; }
            HideGoal(); Mate.Free(); yield return FadeOut(0.3f); Vector3 b = WalkIns.I.Floor;
            GameObject art = Painting(b + new Vector3(-3.4f, 1.75f, 6.2f), 180f);
            yield return Scene(MuzeFilm(b, art)); Mate.Follow();
            Guard(b + new Vector3(-8.6f, 0.05f, 12.6f), b + new Vector3(8.6f, 0.05f, 12.6f)); Guard(b + new Vector3(8.8f, 0.05f, 7.6f), b + new Vector3(0.5f, 0.05f, 7.6f)); Guard(b + new Vector3(-9.2f, 0.05f, 7.4f), b + new Vector3(-9.2f, 0.05f, 15.6f)); foreach (StoryWatcher w in watchers) { w.range = 5.6f; w.eye = 0.95f; }
            yield return Quiet(() => Use(Land(b + new Vector3(0f, 0.4f, 14.4f)), "[E]  basılı tut: heykelciği al", "Gardiyanlara görünmeden Karan'ın heykelciğini al", 2.2f, 2.3f, "HEYKEL"), b + new Vector3(0f, 0.1f, 2.2f), 0f, "Hop! Orası şeritle kapalı. Girişte bekleyin, serginin sırası gelecek.");
            if (statue != null) statue.SetActive(false); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.7f);
            foreach (StoryWatcher w in watchers) if (w != null) { w.a.Go(At, 3.2f); Destroy(w); } watchers.Clear(); Subtitles.Say("Gardiyan", "Heykelcik! Kapıları tutun!", CFoe, 3f);
            Text("Müzeden çık, kapıya koş"); yield return Talk(Kaan, "Alarm! Tablo yerinde kalsın, koş!");
            float t0 = Time.time;
            while (InteriorManager.I.Inside) { if (auto && Time.time - t0 > 1f) InteriorManager.I.ForceLeave(); yield return null; }
            yield return Evade(3);
            yield return Reach(HomeDoor, 10f, "Eve dön", "EV");
            yield return Talk(Nomi, "O tabloyu aklımdan çıkaramıyorum Kaan. Ortaköy. Adı bile güzel.");
        }
        /// <summary>The picture that changes NOMI's life: the mosque at the water, the bridge, gulls, an evening sky.</summary>
        GameObject Painting(Vector3 p, float yaw)
        {
            GameObject g = Keep(new GameObject("Painting")); Transform t = g.transform; t.position = p;
            Action<Vector3, Vector3, Color> q = (c, s, k) => MeshFactory.Box(t, "P", c, s, MaterialLibrary.Cloth(k), false, false);
            q(new Vector3(0, 0, 0.05f), new Vector3(2.5f, 1.7f, 0.06f), new Color(0.55f, 0.4f, 0.15f));
            q(new Vector3(0, 0.4f, 0), new Vector3(2.3f, 0.7f, 0.03f), new Color(0.95f, 0.6f, 0.4f)); q(new Vector3(0, 0.12f, -0.002f), new Vector3(2.3f, 0.2f, 0.03f), new Color(0.98f, 0.78f, 0.5f));
            q(new Vector3(0, -0.4f, 0), new Vector3(2.3f, 0.75f, 0.03f), new Color(0.15f, 0.4f, 0.55f)); for (int i = 0; i < 7; i++) q(new Vector3(-0.9f + i * 0.31f, -0.2f - (i * 37 % 5) * 0.1f, -0.02f), new Vector3(0.25f, 0.02f, 0.01f), new Color(0.95f, 0.75f, 0.55f));
            Color st = new Color(0.96f, 0.93f, 0.85f), gr = new Color(0.5f, 0.55f, 0.6f);
            q(new Vector3(-0.5f, 0.05f, -0.03f), new Vector3(0.5f, 0.4f, 0.02f), st); q(new Vector3(-0.5f, 0.31f, -0.03f), new Vector3(0.36f, 0.12f, 0.02f), gr); q(new Vector3(-0.5f, 0.4f, -0.03f), new Vector3(0.2f, 0.08f, 0.02f), gr);
            foreach (float x in new[] { -0.82f, -0.18f }) { q(new Vector3(x, 0.25f, -0.03f), new Vector3(0.05f, 0.8f, 0.02f), st); q(new Vector3(x, 0.69f, -0.03f), new Vector3(0.03f, 0.12f, 0.02f), gr); }
            q(new Vector3(0.55f, 0.28f, -0.025f), new Vector3(1.2f, 0.025f, 0.02f), new Color(0.35f, 0.3f, 0.35f)); foreach (float x in new[] { 0.35f, 0.95f }) q(new Vector3(x, 0.28f, -0.025f), new Vector3(0.04f, 0.6f, 0.02f), new Color(0.35f, 0.3f, 0.35f));
            for (int i = 0; i < 4; i++) q(new Vector3(0.1f + i * 0.2f, 0.6f - i % 2 * 0.07f, -0.03f), new Vector3(0.07f, 0.012f, 0.01f), Color.white);
            for (int s = -1; s <= 1; s += 2) MeshFactory.Box(t, "Leg", new Vector3(s * 0.8f, -1.25f, 0.1f), new Vector3(0.07f, 1f, 0.07f), MaterialLibrary.Wood, false);
            t.rotation = Quaternion.Euler(0f, yaw + 180f, 0f); return g;
        }
        GameObject statue;
        IEnumerator MuzeFilm(Vector3 b, GameObject art)
        {
            Nomi.At(b + new Vector3(-0.3f, 0.1f, 2.6f), 0f); Kaan.At(b + new Vector3(1.5f, 0.1f, 1.8f), 0f);
            Box(b + new Vector3(0f, 0.5f, 14.4f), new Vector3(0.6f, 1f, 0.6f), new Color(0.85f, 0.85f, 0.88f), 0f); statue = Box(b + new Vector3(0f, 1.2f, 14.4f), new Vector3(0.18f, 0.4f, 0.18f), new Color(1f, 0.8f, 0.25f), 30f, false, true);
            FadeIn(); Vector3 p = art.transform.position;
            StoryCam.Set(() => Nomi.Pos + new Vector3(0.9f, 1.75f, -2f), () => p + Vector3.down * 0.15f, 46f, 0.7f);
            yield return 1.6f;
            yield return Say(Kaan, "~Heykelcik en arkada, gardiyanların ortasında. Nomi? Nomi, duydun mu?");
            StoryCam.Move(p + new Vector3(0.5f, -0.1f, -2.2f), p + new Vector3(0.15f, 0f, -1.5f), () => p, 5f, 48f, 0.4f);
            yield return Say(Nomi, "~Şuna bak...");
            yield return 1.4f;
            yield return Say(Nomi, "~Suyun kenarında bir cami, arkasında köprü. İnsanlar banklarda oturmuş. Kimse kimseden kaçmıyor.");
            StoryCam.Set(() => p + new Vector3(0.7f, 0.05f, -0.6f), () => Nomi.Head, 38f, 0.5f, true);
            yield return Say(Nomi, "~Altında yazıyor: Ortaköy, İstanbul.");
            yield return Say(Kaan, "Dedem oralıydı. Sabah simit, akşam Boğaz derdi. Çocukken bıkmıştım dinlemekten.", Nomi);
            yield return Say(Nomi, "Bir gün gidelim. Söz ver.", Kaan);
            yield return Say(Kaan, "Müzede soygun ortasında söz mü istiyorsun?", Nomi);
            yield return Say(Nomi, "Evet.", Kaan);
            yield return Say(Kaan, "...Söz. Bir gün. Şimdi heykelciği alalım da o gün gelsin.", Nomi);
        }

        // ================================================================ Siren
        IEnumerator Siren()
        {
            AtHomeIfFar(); HomeCar(); float y; Vector3 st = ShopDoor(ShopKind.Police, HomeDoor), k = Kerb(st, out y);
            Vehicle v = Car("police", k, y); v.claimed = false; v.missionTarget = true;
            Chat(Kaan, "Her işte polis bizden önce geliyor. Telsizlerini dinlememiz lazım.", Nomi, "Telsizi nereden bulacağız?", Kaan, "Arabanın içinde geliyor.", Nomi, "Hangi arabanın... Kaan. Hayır.", Kaan, "Karakolun önünde duruyor, anahtarı üstünde.");
            yield return Reach(k, 22f, "Karakolun önüne git", "KARAKOL");
            yield return GetIn(v, "Polis arabasını al"); MustLive(v, "Polis arabası parçalandı, telsiz gitti.");
            Chat(Nomi, "Şu an karakolun önünden polis arabası çaldık. Cümleye bak.", Kaan, "Sirene basayım mı?", Nomi, "BASMA!");
            yield return Evade(3, "Polisi atlat");
            float gy; Vector3 drop = Kerb(Garage, out gy);
            yield return Reach(drop, 8f, "Cemal telsizi söksün: tamirhaneye git", "TAMİRHANE", 1, v);
            MustLive(null, ""); yield return GetOut("Arabadan in");
            StoryActor c = Cemal(Garage, 0f); c.Turn(At);
            yield return Talk(c, "Polis arabası mı getirdiniz dükkânıma? Siz beni hapse mi sokacaksınız?");
            yield return Talk(Kaan, "Telsizi sök, gerisini denize at. Kutuyu da al, çay parası.");
            yield return Talk(c, "Telsiz tamam. Artık ne konuşsalar kulağınızda.");
        }

        // ================================================================ Gökyüzü Dersi
        IEnumerator Gokyuzu()
        {
            AtHomeIfFar(); HomeCar("sport"); Vector3 h = Land(new Vector3(-260f, 8f, 1975f), 0f);
            Vehicle v = Car("helicopter", h + Vector3.up * 0.5f, 180f, new Color(0.1f, 0.25f, 0.5f));
            Chat(Nomi, "Havaalanında bir pilot var, borcu karşılığı helikopterini iki saatliğine veriyor.", Kaan, "Ben araba sürerim. Uçan şey sürmem.", Nomi, "Bankadan sonra arabayı da uçurdun ama.", Kaan, "O kazaydı.");
            yield return Reach(h, 16f, "Havaalanına git", "HELİKOPTER");
            yield return GetIn(v, "Helikoptere bin"); MustLive(v, "Helikopter düştü.");
            G.TipOnce("storyheli", "Helikopter: [BOŞLUK] yüksel, [CTRL] alçal, [W/A/S/D] yön.", "Yüksel ve alçal tuşlarını, joystick'i kullan.");
            Vector3[] ring = { new Vector3(-200f, 45f, 1800f), new Vector3(0f, 60f, 1560f), new Vector3(165f, 70f, 1340f), new Vector3(40f, 70f, 1060f), new Vector3(140f, 75f, 760f), new Vector3(60f, 70f, 380f), new Vector3(300f, 55f, 60f), new Vector3(560f, 40f, -80f) };
            Chat(Nomi, "Bak! Şu bizim banka değil mi?", Kaan, "Yukarıdan küçücük. Çatısı hâlâ yerinde.", Nomi, "Bir gün bunu kaçmak için değil, gezmek için yapalım.", Kaan, "Şu an ne yapıyoruz?", Nomi, "...Geziyoruz.");
            for (int i = 0; i < ring.Length; i++)
            {
                GameObject r = Ring(ring[i], i + 1 < ring.Length ? YawTo(ring[i], ring[i + 1]) : 90f, 13f); Text("Halkalardan geç", i + " / " + ring.Length); Goal(ring[i] - Vector3.up * ring[i].y, (i + 1) + ". HALKA", false); float autoAt = Time.time + 1f;
                while ((At - ring[i]).magnitude > 17f) { if (auto && Time.time > autoAt) { v.rb.position = ring[i]; v.transform.position = ring[i]; } if (!G.InVehicle) yield return GetIn(v, "Helikoptere geri dön"); yield return null; }
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.8f); r.SetActive(false);
            }
            Vector3 land = S(600f, -60f);
            Text("Kumsala in"); Goal(land, "İNİŞ", false); float t0 = Time.time;
            while (!(FlatDist(At, land) < 22f && At.y < land.y + 3.5f)) { if (auto && Time.time - t0 > 1f) { v.rb.position = land + Vector3.up; v.transform.position = v.rb.position; } yield return null; }
            MustLive(null, ""); HideGoal();
            yield return Talk(Kaan, "İndik. Yer... seni hiç bu kadar sevmemiştim.");
            yield return Talk(Nomi, "Karan'ın limanını gördüm yukarıdan. Bu gece oraya bakmamız lazım.");
        }
        GameObject Ring(Vector3 p, float yaw, float r)
        {
            GameObject g = Keep(new GameObject("Ring")); Transform t = g.transform; Material m = MaterialLibrary.Neon(new Color(1f, 0.75f, 0.2f), "storyring");
            for (int i = 0; i < 20; i++) { float a = i / 20f * 6.2832f; GameObject s = MeshFactory.Box(t, "Seg", new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), new Vector3(0.7f, r * 0.33f, 0.7f), m, false, false); s.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg); }
            t.position = p; t.rotation = Quaternion.Euler(0f, yaw, 0f); return g;
        }

        // ================================================================ Liman Baskını
        IEnumerator Liman()
        {
            G.DayNight.SetTime(22.5f); Vector3 m = Land(new Vector3(664f, 4f, -214f), 0f), desk = Land(new Vector3(684f, 6f, -199f), 0f);
            Chat(Kaan, "Karan heykelciğini arıyormuş. Adamları şehri geziyor.", Nomi, "O zaman biz ona gidelim. Limandaki defterde bütün kirli işleri yazıyormuş.", Kaan, "Defteri alırsak elimiz güçlenir.", Nomi, "Ya da iyice batar.");
            AtHomeIfFar(); HomeCar("suv");
            yield return Reach(m, 46f, "Limana git", "LİMAN"); Arm(140);
            if (G.InVehicle) yield return GetOut("Arabadan in");
            for (int i = 0; i < 5; i++) Foe(m + new Vector3(-6f + i * 4f, 1f, -12f + i % 3 * 9f), false, i % 2 == 0 ? "smg" : "pistol", 85f);
            yield return KillAll("Karan'ın adamlarını indir");
            if (!auto) Subtitles.Say("Nomi", "Arkadan yenileri geliyor! İskeleyi tut!", CNomi, StoryLineSecs);
            for (int i = 0; i < 6; i++) Foe(m + new Vector3(-26f + i * 1.5f, 1f, -10f + i * 5f), false, i == 2 ? "shotgun" : i % 2 == 0 ? "rifle" : "smg", 90f);
            yield return KillAll("İkinci dalgayı durdur");
            GameObject bk = Box(desk + Vector3.up * 0.5f, new Vector3(0.5f, 0.12f, 0.7f), new Color(0.35f, 0.08f, 0.08f), 20f, false); Box(desk + Vector3.up * 0.2f, new Vector3(1.2f, 0.45f, 0.9f), new Color(0.4f, 0.28f, 0.16f), 20f, false);
            yield return Use(desk, "[E]  Kara defteri al", "Karan'ın kara defterini bul", 0f, 3f, "DEFTER"); bk.SetActive(false);
            yield return Scene(LimanFilm(desk)); Mate.Follow();
            // the boss's cars
            float y; Vector3 ck = Land(new Vector3(650f, 4f, -190f), 0f); Vehicle car = Car("sport", ck + Vector3.up * 0.5f, 300f, new Color(0.1f, 0.1f, 0.12f)); yield return GetIn(car, "Arabaya atla!"); MustLive(car, "Araba parçalandı.");
            for (int i = 0; i < 3; i++) { Vector3 q; float qy; if (!TrailBehind(30f + i * 10f, out q, out qy, false)) { q = Kerb(new Vector3(520f, 0f, -180f + i * 20f), out y); qy = y; } StoryChaser c = Chaser("suv", q, qy, false); c.lag = 12f + i * 5f; c.top = 38f; }
            yield return Reach(new Vector3(HomeDoor.x, 0f, HomeDoor.z + 520f), 40f, "Karan'ın adamlarını atlat, kuzeye sür", "KUZEY", 1);
            DropChasers(); yield return Talk(Nomi, "Döndüler. Defterde kimler var kimler... Yargıç bile var!");
            yield return Reach(HomeDoor, 12f, "Eve dön", "EV");
            MustLive(null, "");
        }
        IEnumerator LimanFilm(Vector3 d)
        {
            Meet(d - Vector3.right * 2.2f, 90f, null); Vector3 far = d + new Vector3(-14f, 0f, 6f);
            StoryActor k = Person("Viktor Karan", Land(far), 110f, KaranLook, CFoe); k.Prop("pistol");
            StoryCam.Set(() => Kaan.Pos + new Vector3(1.4f, 1.6f, -1.8f), () => d + Vector3.up * 0.6f, 44f, 0.9f);
            yield return Say(Nomi, "~Bu o. Bütün isimler, bütün paralar...");
            StoryCam.Move(far + new Vector3(3.5f, 1.2f, 1.6f), far + new Vector3(2.5f, 1.5f, 1f), () => k.Head, 5f, 40f, 0.9f);
            yield return Say(k, "~Heykelciğimi aldınız, sustum. O defteri bırakın, belki yine susarım.");
            Kaan.Turn(far); Nomi.Turn(far);
            yield return Say(Kaan, "Viktor Karan. Resimlerde daha uzun duruyorsun.", Nomi);
            yield return Say(k, "~Adlarınızı öğreneceğim. Evinizi öğreneceğim. Dünyanın öbür ucuna gitseniz gelirim.");
            yield return Say(Nomi, "Kaan, araba. ŞİMDİ.", Kaan);
            actors.Remove(k); k.Remove();
        }

        // ================================================================ Bir Gün Tatil
        IEnumerator Tatil()
        {
            G.DayNight.SetTime(10f); AtHomeIfFar(); Vehicle car = HomeCar("coupe");
            Chat(Nomi, "Bugün silah yok, plan yok, polis yok.", Kaan, "Ne var peki?", Nomi, "Hamburger. Sinema. Deniz. İnsanların yaptığı şeyler.", Kaan, "Tehlikeli geliyor kulağa.");
            Vector3 b = ShopDoor(ShopKind.Burger, HomeDoor), a = ShopDoor(ShopKind.Arcade, HomeDoor), l = ShopDoor(ShopKind.Bowling, HomeDoor), sea = S(650f, -110f);
            yield return Reach(b, 14f, "Hamburgerciye git", "HAMBURGER"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(TatilFilm(0, b)); Mate.Follow();
            yield return Reach(a, 14f, "Atari salonuna git", "ATARİ"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(TatilFilm(1, a)); Mate.Follow();
            yield return Reach(l, 14f, "Bowlinge git", "BOWLING"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(TatilFilm(2, l)); Mate.Follow();
            yield return Reach(sea, 12f, "Gün batımı için kumsala git", "KUMSAL"); if (G.InVehicle) yield return GetOut("Arabadan in");
            G.DayNight.SetTime(18.9f);
            yield return Scene(TatilFilm(3, sea));
        }
        IEnumerator TatilFilm(int i, Vector3 p)
        {
            float yaw = i == 3 ? 90f : 0f; Kaan.At(Land(p - Right(yaw) * 0.8f, 3f), yaw + 40f); Nomi.At(Land(p + Right(yaw) * 0.8f, 3f), yaw - 40f);
            if (i == 3)
            {
                Kaan.Clip("sit_relax").Sit(true); Nomi.Clip("sit_relax").Sit(true); Kaan.Turn(p + Vector3.right * 30f); Nomi.Turn(p + Vector3.right * 30f);
                StoryCam.Move(p + new Vector3(-5.5f, 1.9f, 1.5f), p + new Vector3(-4f, 1.4f, 0.5f), () => p + new Vector3(8f, 1.6f, 0f), 12f, 50f, 0.5f);
                yield return 2f;
                yield return Say(Nomi, "~Annem beni buraya getirirdi. Kumdan ev yapardık, dalga alırdı. Üzülme derdi, yenisini yaparız.");
                yield return Say(Kaan, "~Yenisini yapacağız. Balkonlu olacak.");
                yield return Say(Nomi, "~Ya sonra? Hep böyle mi gidecek? Vur, kaç, saklan?");
                yield return Say(Kaan, "~Bilmiyorum. Dedem derdi ki: hırsızın evi olmaz, durağı olur.");
                yield return Say(Nomi, "~Ben artık durak istemiyorum Kaan.");
                yield return 1.6f; yield break;
            }
            Wide(p, yaw, 5f, 1.9f);
            if (i == 0) yield return Lines(Nomi, "Şu hamburgere bak. İki katlı, çift peynirli. Buna sanat denir.", Kaan, "Müzede bu kadar heyecanlanmadın.", Nomi, "Müzedeki yenmiyordu.", Kaan, "Hesap bende. Bu sefer gerçekten ödüyorum.", Nomi, "Vay be. Tarihî an.");
            if (i == 1) yield return Lines(Kaan, "Araba yarışında rekor kimde bak: K-A-N. On iki yaşından beri.", Nomi, "Şimdi bak: N-O-M. Üç saniye daha hızlı.", Kaan, "Makine bozuk.", Nomi, "Makine değil, egon bozuk.");
            if (i == 2) yield return Lines(Nomi, "Üst üste üç tane devirdim! Gördün mü?", Kaan, "Yan kulvardakileri devirdin.", Nomi, "Devirdim mi? Devirdim. Sayı sayıdır.", Kaan, "Seninle hiçbir oyun oynanmaz.");
        }

        // ================================================================ Keşif
        IEnumerator Kesif()
        {
            AtHomeIfFar(); HomeCar(); G.DayNight.SetTime(15f);
            Chat(Kaan, "Aynı bankaya dönmek akıllıca mı?", Nomi, "Kasada o gün aldığımızın on katı var. Bir kere daha, sonra bitti. Ömür boyu bitti.", Kaan, "Son iş diyen herkes filmde ölüyor.", Nomi, "Biz filmde değiliz.");
            yield return Reach(B(0f, -52f), 30f, "Merkez Bankası'na git", "BANKA"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Mate.Free(); Mate.At(Land(B(-6f, -46f)), 0f);
            Guard(B(-18f, -30f), B(10f, -30f), true); Guard(B(38f, -16f), B(38f, 14f), true); Guard(B(-38f, 16f), B(-38f, -14f), true);
            List<Vector3> ph = new List<Vector3> { Land(B(0f, -40f), 4f), Land(B(44f, 6f), 4f), Land(B(-44f, -6f), 4f) };
            yield return Sneak(UseAll(ph, "[E]  Fotoğraf çek", "Gardiyanlara yakalanmadan bankanın fotoğrafını çek", 0f, i => { StoryUI.Get.Card("", "", 0f); if (G.CineUI != null && G.CineUI.gameObject.activeInHierarchy) G.CineUI.StartCoroutine(G.CineUI.Flash()); if (!auto) Subtitles.Say("Nomi", i == 0 ? "Ön kapı: iki kamera yeni." : i == 1 ? "Yan tarafta kapı var ama içeriden kilitli." : "Arka taraf duvar. Tek çıkış yine ön kapı.", CNomi, StoryLineSecs); }, "FOTOĞRAF"));
            foreach (StoryWatcher w in watchers) if (w != null) { actors.Remove(w.a); w.a.Remove(); }
            watchers.Clear(); Mate.Follow();
            yield return Reach(HomeDoor, 10f, "Eve dön, planı konuşun", "EV"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return FadeOut(0.5f); Home.StoryEnter(4); G.DayNight.SetTime(21f);
            yield return Scene(PlanFilm());
        }
        IEnumerator PlanFilm()
        {
            Kaan.At(Flat(-1.5f, 4.6f), 180f); Nomi.At(Flat(-0.1f, 3.1f), 270f); Box(Flat(-1.5f, 3f) + Vector3.up * 0.8f, new Vector3(1.2f, 0.02f, 0.8f), new Color(0.75f, 0.85f, 0.95f), 4f, false);
            StoryCam.Move(Flat(1.4f, 5.6f) + Vector3.up * 2f, Flat(0.8f, 5.2f) + Vector3.up * 1.7f, () => Flat(-1.3f, 3.4f) + Vector3.up * 1f, 8f, 48f, 0.6f); FadeIn();
            yield return 1.5f;
            yield return Lines(Nomi, "Öğle molası, on iki otuz. İki gardiyan eksik. Dört dakikada kasa, bir dakikada araba.", Kaan, "Telsizden dinliyoruz. Ekipler şehrin güneyinde olacak.", Nomi, "Ya bir şey ters giderse?", Kaan, "Kumsala kadar sürerim. Marina orada. Bot kiralar, denize açılırız.", Nomi, "Ve?", Kaan, "Ve sözümü tutarım.", Nomi, "...Ortaköy.");
        }

        // ================================================================ Daire 6
        const float Daire6Price = 120000f;
        IEnumerator Daire6()
        {
            if (G.Money < Daire6Price) { G.Notify("Daire 6 için $120.000 lazım. Yan görev ve soygunlarla biriktir.", UITheme.Amber); throw new StoryFail("Henüz yeterli paranız yok: " + UIFactory.Money(G.Money) + " / " + UIFactory.Money(Daire6Price)); }
            yield return FadeOut(0.5f); Home.StoryEnter(-1);
            yield return Scene(Daire6Film1()); yield return FadeOut(0.4f); G.AddMoney(-Daire6Price);
            Home.StoryEnter(5); yield return Scene(Daire6Film2()); yield return FadeOut(0.6f);
            Home.StoryEnter(4); CharacterSwitch.StorySet(0); Kaan.At(Flat(0.2f, 6.4f), 180f); StoryUI.Get.Fade(0f, 0.8f);
            G.Notify("Daire 6 artık Nomi'nin. Koridordan kapısını açabilirsin.", UITheme.Good);
        }
        IEnumerator Daire6Film1()
        {
            float d6 = HomeManager.StoryDoorX(5); StoryActor r = Amca("Rıfat Efendi", Hall(d6 + 1.2f, 2f), 250f, 41); Kaan.At(Hall(d6 - 2f, 1.3f), 80f); Nomi.At(Hall(d6 - 0.8f, 1.9f), 80f);
            StoryCam.Move(Hall(d6 - 4.4f, 0.6f) + Vector3.up * 1.8f, Hall(d6 - 3.4f, 0.7f) + Vector3.up * 1.6f, () => Hall(d6, 1.9f) + Vector3.up * 1.2f, 6f, 52f, 0.6f); FadeIn();
            yield return Lines(Nomi, "Rıfat Efendi, satıldı mı? Daire 6?", r, "Yok evladım. Duruyor, seni bekliyor gibi.", Nomi, "Yüz yirmi bin. Buyurun, sayın.", r, "Peşin mi? Evladım siz ne iş yapıyorsunuz?", Kaan, "Nakliyat.", Nomi, "Değerli eşya nakliyatı.", r, "Maşallah, bereketliymiş. Al anahtarını. Hayırlı olsun evladım, güle güle otur!");
            Nomi.Play("cheer"); yield return 1.2f;
        }
        IEnumerator Daire6Film2()
        {
            Func<float, float, Vector3> f = (x, z) => Home.StoryPoint(5, new Vector3(x, 0.06f, z));
            Nomi.At(f(3.4f, 2.6f), 0f); Kaan.At(f(4.4f, 2.1f), 340f);
            StoryCam.Move(f(-3.6f, 8.4f) + Vector3.up * 2.2f, f(-2.6f, 7.6f) + Vector3.up * 1.7f, () => Nomi.Head, 8f, 56f, 0.6f); FadeIn();
            Nomi.Go(f(0.6f, 5.2f), 1.3f); yield return 3f;
            yield return Say(Nomi, "~Burası benim. Kaan... burası benim.");
            Kaan.Go(f(1.8f, 4.2f), 1.5f); yield return 1.6f;
            yield return Lines(Kaan, "Kanepem yalnız kaldı. Horlamanı özleyecek.", Nomi, "Ben horlamam.", Kaan, "Duvarlar ince, artık belgelerim.", Nomi, "Şu duvara çizgi çekeceğim. Annem gibi. Bugünün tarihini yazacağım.", Kaan, "Ne yazacaksın?", Nomi, "Kaldığı yer.");
            yield return 1f;
        }
    }
}
