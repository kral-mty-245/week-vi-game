using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.9: ten more chapters. Four in Los Angeles (the road to the black book gets longer), six in Ortaköy (the neighbourhood gets closer, Karan too).</summary>
    public partial class StoryMode
    {
        static readonly Vector3 Rihtim = new Vector3(664f, 4f, -214f);
        /// <summary>Someone in a dark suit who works for Karan.</summary>
        StoryActor Adam(string name, Vector3 p, float yaw) { return Person(name, Land(p, 3f), yaw, Suit(new Color(0.8f, 0.6f, 0.48f), new Color(0.08f, 0.08f, 0.1f), Color.black, 0, false, true), CFoe); }
        void Yumruk(Vector3 c, int n, float hp) { for (int i = 0; i < n; i++) { float a = (i * 360f / n + 30f) * Mathf.Deg2Rad; StoryFoe q = Foe(Land(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3.5f + i % 2), 3f), false, "fist", hp); q.damage = 6f; } }

        // ================================================================ LA 1: Cemal'in Borcu
        IEnumerator CemalBorc()
        {
            AtHomeIfFar(); HomeCar(); G.DayNight.SetTime(10.5f); Vector3 g = Garage; float ky; Vector3 k = Kerb(g, out ky); float yaw = YawTo(g, k);
            Chat(Nomi, "Cemal Usta üç kere aradı, konuşmadan kapattı.", Kaan, "Usta telefonu sevmez.", Nomi, "Üçüncüsünde arkada cam kırılma sesi vardı.", Kaan, "...Daha hızlı sürüyorum.");
            yield return Reach(k, 12f, "Cemal Usta'nın tamirhanesine git", "TAMİRHANE"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Pl.Combat.Equip("fist"); Vector3 m = Land(g + Fwd(yaw) * 3f, 3f); StoryActor c = Cemal(Land(g + Fwd(yaw) * 0.6f), yaw), t = Adam("Tahsilatçı", m, yaw + 180f);
            yield return Scene(BorcFilm(m, yaw, c, t)); actors.Remove(t); t.Remove(); Mate.Follow(); Pl.Combat.Equip("fist"); c.Clip("cower");
            for (int w = 0; w < 2; w++) { Yumruk(m, 3 + w, 60f + w * 10f); if (w == 1 && !auto) Subtitles.Say("Nomi", "Bir araba daha geldi! Usta, İngiliz anahtarını at!", CNomi, StoryLineSecs); yield return KillAll("Tahsilatçıları yumrukla kov"); foes.Clear(); yield return 0.8f; }
            c.Clip(null);
            List<Vector3> way = Streets(k, new Vector3(Rihtim.x - 30f, 0f, Rihtim.z)); Vehicle a = Car("luxury", Land(way[Mathf.Min(5, way.Count - 1)], 4f) + Vector3.up * 0.5f, YawTo(way[0], way[Mathf.Min(6, way.Count - 1)]), new Color(0.06f, 0.05f, 0.07f)); a.claimed = false; StoryRunner r = StoryRunner.Create(a, way, 13f); r.stop = true;
            yield return Talk(c, "Şefleri kaçıyor! Senedim onun çantasında!");
            Vehicle mine = Car("sedan", k + Right(ky) * 0.2f - Fwd(ky) * 5f, ky, new Color(0.7f, 0.35f, 0.1f)); yield return GetIn(mine, "Cemal'in arabasına bin"); r.stop = false;
            Chat(Kaan, "Çok yaklaşma, bizi kasasına kadar götürsün.", Nomi, "Usta bu parayı kimden almış?", Kaan, "Kızının ameliyatı için almış. Bana 'araba parçası' demişti.", Nomi, "Bir şey isteyemeyen insan hep böyle yalan söyler.");
            yield return Tail(r, "Senedi taşıyan arabayı uzaktan takip et", 13f, 95f);
            yield return GetOut("Arabadan in"); Vector3 p = Land(a.transform.position + a.transform.right * 2.6f, 3f);
            yield return Use(p, "[E]  Çantayı al", "Şef telefonda. Bagajdaki çantayı al", 0.8f, 3.2f, "ÇANTA"); if (Me.Rig != null) Me.Prop("canta");
            yield return Talk(Nomi, "Senet burada. Alacaklının adına bak Kaan: V. Karan.");
            yield return Talk(Kaan, "Müzedeki heykelcik, bankadaki kasa, şimdi de bu. Bu adam şehrin yarısının sahibi."); Me.NoProp();
            yield return Reach(k, 12f, "Senedi Cemal Usta'ya götür", "TAMİRHANE"); if (G.InVehicle) yield return GetOut("Arabadan in"); c.Turn(At);
            yield return Scene(SenetFilm(m, yaw, c)); Mate.Follow();
        }
        IEnumerator BorcFilm(Vector3 m, float yaw, StoryActor c, StoryActor t)
        {
            Me.At(Land(m + Fwd(yaw) * 2.6f, 3f), yaw + 180f); Mate.At(Land(m + Fwd(yaw) * 2.8f + Right(yaw) * 1.3f, 3f), yaw + 190f); t.Turn(c.Pos); Wide(m, yaw + 180f, 6f, 2f);
            yield return Lines(t, "Kırk bin dolar usta. Dün kırktı, bugün elli. Yarın dükkân.", c, "Üç ay dediniz! Daha altı hafta oldu!", t, "Takvim bizde, saat bizde. Anahtarları ver.", Kaan, "Usta, araba hazır mı?", c, "Oğlum gidin buradan, bu sizin işiniz değil!");
            t.Turn(Me.Pos);
            yield return Lines(t, "Duydunuz çocuklar. Sizin işiniz değil.", Nomi, "Bu adam bana bedava yağ değiştirdi. Demek ki benim işim.", t, "Bir yağ için dayak yiyeceksin yani.", Nomi, "Birimiz yiyecek, orası doğru.");
        }
        IEnumerator SenetFilm(Vector3 m, float yaw, StoryActor c)
        {
            Meet(m, yaw + 180f, c); Wide(m, yaw + 180f, 5f, 1.9f);
            yield return Lines(Kaan, "Al usta. Çakmağın var mı?", c, "...Bunu nasıl...", Kaan, "Sorma.", c, "Kızım bugün yürüdü biliyor musunuz? İlk defa. Üç adım attı.", Nomi, "O zaman bugün güzel bir gün usta. Yak şunu da tam olsun.");
            Vector3 f = Land(m + Fwd(yaw) * 0.3f, 3f); StoryFlame q = Keep(StoryFlame.Create(f, transform)); q.size = 0.35f; yield return 1.6f;
            yield return Lines(c, "Bundan sonra bu dükkânda size para yok. Araba, parça, saklanacak yer... ne lazımsa.", Kaan, "Bir şey lazım usta. Karan hakkında ne biliyorsan.", c, "Limanda bir yeri var. Her gece on birde şoförü gelir. Ondan ötesini bilen yok, bilen de konuşmaz.");
            q.size = 0f;
        }

        // ================================================================ LA 2: Telsizdeki Ses
        IEnumerator TelsizIz()
        {
            AtHomeIfFar(); HomeCar("coupe"); G.DayNight.SetTime(22.8f); Vector3 st = ShopDoor(ShopKind.Hotel, HomeDoor); float y; Vector3 k = Kerb(st, out y);
            Chat(Nomi, "Telsizi dinliyorum. Polis bile adını kısaltıyor: 'Bay K. çıktı, yol açık.'", Kaan, "Polis ona yol mu açıyor?", Nomi, "Maaş defterinde adları varsa açarlar.", Kaan, "O zaman şoförünü takip edelim. Bakalım nereye gidiyor.");
            yield return Reach(k, 26f, "Karan'ın şoförü otelden çıkacak: yakınına git", "OTEL", 1);
            List<Vector3> way = Streets(k, new Vector3(Rihtim.x - 40f, 0f, Rihtim.z)); Vehicle a = Car("luxury", Land(way[Mathf.Min(6, way.Count - 1)], 4f) + Vector3.up * 0.5f, YawTo(way[0], way[Mathf.Min(8, way.Count - 1)]), new Color(0.05f, 0.05f, 0.06f)); a.claimed = false; StoryRunner r = StoryRunner.Create(a, way, 14f);
            Chat(Kaan, "İşte o. Plakasında sadece bir harf var.", Nomi, "K. Ne alçak gönüllü adam.", Kaan, "Farları kıs, iki araba arkada kal.", Nomi, "Sen eskiden de böyle konuşur muydun?", Kaan, "Eskiden yalnızdım, konuşacak kimse yoktu.");
            yield return Tail(r, "Karan'ın şoförünü fark ettirmeden takip et", 14f, 95f);
            Vector3 m = Land(Rihtim, 0f); yield return Reach(m, 44f, "Limana yaklaş, arabayı uzakta bırak", "LİMAN"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Guard(m + new Vector3(-8f, 1f, -10f), m + new Vector3(8f, 1f, -10f)); Guard(m + new Vector3(10f, 1f, 6f), m + new Vector3(-4f, 1f, 8f));
            List<Vector3> at = new List<Vector3> { Land(m + new Vector3(-16f, 1f, -4f), 3f), Land(m + new Vector3(2f, 1f, -16f), 3f), Land(m + new Vector3(16f, 1f, 1f), 3f) }; string[] said = { "Sandıkların üstünde K damgası. Gümrük mührü yok.", "Bu yüzü tanıyorum. Televizyonda suçla savaşacağını söyleyen adam!", "Defter! Şoför kırmızı bir defteri kulübeye bıraktı." };
            yield return Sneak(UseAll(at, "[E]  Fotoğraf çek", "Görünmeden üç fotoğraf çek", 0f, i => { StoryUI.Get.Fade(0.8f, 0f); StoryUI.Get.Fade(0f, 0.25f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.9f); if (!auto) Subtitles.Say("Nomi", said[i], CNomi, StoryLineSecs); }, "FOTOĞRAF", 3f));
            foreach (StoryWatcher w in watchers) if (w != null) Destroy(w.gameObject); watchers.Clear();
            yield return Reach(HomeDoor, 14f, "Fotoğraflarla eve dön", "EV"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Talk(Nomi, "Kırmızı kaplı bir defter. Şehirde kim para aldıysa içinde.");
            yield return Talk(Kaan, "O defter bizde olsaydı kimse kapımıza kâğıt yapıştıramazdı.");
            yield return Talk(Nomi, "Kaan... bunu yüksek sesle söylemeyecektin. Artık aklımdan çıkmaz.");
        }

        // ================================================================ LA 3: Hain
        IEnumerator Hain()
        {
            AtHomeIfFar(); HomeCar("sport"); G.DayNight.SetTime(1.2f); Vector3 q = Land(ShopDoor(ShopKind.Arcade, HomeDoor), 3f); float y; Vector3 k = Kerb(q, out y); float yaw = YawTo(q, k);
            Chat(Nomi, "Karan'ın adamları evimizin önünden iki kere geçti.", Kaan, "Adresimizi kim biliyor?", Nomi, "Cemal Usta, ben, sen. Bir de çantaları satan Rauf.", Kaan, "Rauf...", Nomi, "Gece birde buluşmak istedi. Acilmiş. Hiç hoşuma gitmedi.");
            yield return Reach(k, 12f, "Rauf ile atari salonunun önünde buluş", "RAUF"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor f = Person("Rauf", Land(q + Fwd(yaw) * 1.2f, 3f), yaw, Suit(new Color(0.88f, 0.7f, 0.56f), new Color(0.4f, 0.34f, 0.2f), new Color(0.3f, 0.2f, 0.12f), 2), CWarm); Vector3 m = Land(q + Fwd(yaw) * 2.6f, 3f);
            yield return Scene(HainFilm(m, yaw, f)); Mate.Follow(); f.Clip("cower"); Arm(120);
            for (int i = 0; i < 6; i++) Foe(Land(k + Fwd(y) * (i % 2 == 0 ? 16f + i * 1.5f : -16f - i * 1.5f) + Right(y) * (i % 3 - 1f), 4f), false, i == 3 ? "smg" : "pistol", 80f);
            yield return KillAll("Pusu! Karan'ın adamlarını durdur"); foes.Clear(); f.Clip(null);
            yield return Scene(RaufFilm(m, yaw, f)); Mate.Follow();
            Vehicle car = Car("sport", k, y, new Color(0.55f, 0.06f, 0.08f)); yield return GetIn(car, "Yenileri geliyor, arabaya atla!"); MustLive(car, "Araba parçalandı.");
            for (int i = 0; i < 3; i++) { Vector3 p; float py; if (!TrailBehind(30f + i * 10f, out p, out py, false)) { p = k - Fwd(y) * (32f + i * 9f); py = y; } StoryChaser c = Chaser("suv", p, py, false); c.lag = 12f + i * 5f; c.top = 37f; }
            Chat(Nomi, "Arkamızda üç araba var!", Kaan, "Gördüm!", Nomi, "Evi biliyorlar. Eve gidemeyiz.", Kaan, "Önce bunlardan kurtulalım. Sonra Cemal Usta.");
            Vector3 g = Garage; Vector3 far = FlatDist(g, k) > 420f ? g : new Vector3(HomeDoor.x, 0f, HomeDoor.z + 520f); yield return Reach(far, 38f, "Peşindekileri atlat", "KAÇIŞ", 1); DropChasers(); MustLive(null, "");
            yield return Reach(Kerb(g, out y), 12f, "Cemal Usta'nın garajında saklan", "TAMİRHANE"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor u = Cemal(g, 0f); u.Turn(At);
            yield return Talk(u, "Kapıyı kapatın. Üst katta iki yatak var, çorba ocakta. Kimse sormaz, ben de sormam.");
            yield return Talk(Nomi, "Kaan. Bu şehir bizi er geç yutacak. Bir gün gitmemiz lazım.");
            yield return Talk(Kaan, "Nereye?");
            yield return Talk(Nomi, "Bilmem. Tablodaki yere mesela.");
        }
        IEnumerator HainFilm(Vector3 m, float yaw, StoryActor f)
        {
            Me.At(Land(m + Fwd(yaw) * 1.2f, 3f), yaw + 180f); Mate.At(Land(m + Fwd(yaw) * 1.4f + Right(yaw) * 1.3f, 3f), yaw + 190f); Wide(m, yaw + 180f, 5f, 1.9f);
            yield return Lines(f, "Geldiniz. İyi... iyi oldu geldiğiniz.", Kaan, "Terliyorsun Rauf. Hava on derece.", f, "Hastayım biraz.", Nomi, "Neden sürekli saate bakıyorsun?", f, "Bakmıyorum.", Nomi, "Üç kere baktın.", f, "...Çok özür dilerim. Oğlumun okulunu biliyorlardı. Okulunu, sınıfını, sırasını.", Kaan, "Nomi. Yere yat.");
        }
        IEnumerator RaufFilm(Vector3 m, float yaw, StoryActor f)
        {
            Me.At(Land(m + Fwd(yaw) * 1.2f, 3f), yaw + 180f); Mate.At(Land(m + Fwd(yaw) * 1.4f + Right(yaw) * 1.3f, 3f), yaw + 190f); Wide(m, yaw + 180f, 5f, 1.9f);
            yield return Lines(f, "Vurun. Hak ettim.", Kaan, "Oğlun kaç yaşında?", f, "Yedi.", Kaan, "Şu parayı al, bu gece şehirden çık. Oğlunu da al. Arkana bakma.", f, "Neden? Ben sizi sattım.", Nomi, "Çünkü seni vursak yedi yaşında bir çocuk daha bizim gibi büyür. Git Rauf.");
        }

        // ================================================================ LA 4: Vedalar
        IEnumerator Vedalar()
        {
            AtHomeIfFar(); HomeCar("sedan"); G.DayNight.SetTime(16.5f); float y; Vector3 g = Kerb(Garage, out y);
            Chat(Kaan, "Yarın son iş. Sonra deniz.", Nomi, "O zaman bugün borç kapatma günü.", Kaan, "Kime borcumuz var?", Nomi, "Para değil. İnsanlara teşekkür borcu. Dört paket hazırladım.");
            yield return Reach(g, 10f, "Cemal Usta'ya veda et", "CEMAL USTA"); if (G.InVehicle) yield return GetOut("Arabadan in"); StoryActor c = Cemal(Garage, 0f); c.Turn(At);
            yield return Talk(c, "Demek gidiyorsunuz. Nereye diye sormayacağım, sorarlarsa yalan söylemek zorunda kalmayayım.");
            yield return Talk(Kaan, "Bu paket kızına usta. Kırmızı ayakkabı. Yürümeye başladı ya.");
            yield return Talk(c, "...Gözüme yağ kaçtı. Hadi gidin. Araba hep dolu depo ile bekler, unutmayın.");
            Vector3 lib = ShopDoor(ShopKind.Library, HomeDoor), hos = ShopDoor(ShopKind.Hospital, HomeDoor), caf = ShopDoor(ShopKind.Cafe, HomeDoor); float a1, a2, a3; List<Vector3> to = new List<Vector3> { Land(lib, 3f), Land(hos, 3f), Land(caf, 3f) }; Kerb(lib, out a1); Kerb(hos, out a2); Kerb(caf, out a3);
            yield return Deliver(to, "Kalan üç paketi sahiplerine ver", "[E]  Paketi ver", new[] { "Kütüphaneye bu kadar kitap mı? Çocuklar deliye dönecek!", "Hastaneye bağış mı? Adınızı yazayım mı? ...Peki, isimsiz olsun.", "Bir yıllık kahve borcunu şimdi mi ödüyorsun Nomi? Üstü kalsın mı? Bu çok fazla!" }, 0f, 0);
            yield return Reach(S(600f, -124f), 14f, "Son kez gün batımını izle", "SAHİL"); if (G.InVehicle) yield return GetOut("Arabadan in"); G.DayNight.SetTime(18.9f);
            yield return Scene(VedaFilm(At)); Mate.Follow();
        }
        IEnumerator VedaFilm(Vector3 p)
        {
            Me.At(Land(p, 3f), 90f); Mate.At(Land(p + new Vector3(0f, 0f, 1.4f), 3f), 90f); StoryCam.Move(p + new Vector3(-5f, 2.4f, -2f), p + new Vector3(-3.4f, 1.8f, -0.8f), () => p + new Vector3(3f, 1.4f, 0.7f), 16f, 48f, 0.6f);
            yield return 1.2f;
            yield return Lines(Nomi, "Bu şehre ilk geldiğimde cebimde on bir dolar vardı.", Kaan, "Şimdi?", Nomi, "Şimdi bir arkadaşım var. On bir dolardan iyi.", Kaan, "Yarın yakalanırsak...", Nomi, "Yakalanmayız.", Kaan, "Ya yakalanırsak?", Nomi, "O zaman yan yana iki hücre isterim. Horladığını duvardan dinlerim.", Kaan, "Ben horlamam.", Nomi, "Horlarsın Kaan. Bütün apartman biliyor.");
        }

        // ================================================================ Ortaköy 1: Düğün
        IEnumerator Dugun()
        {
            G.DayNight.SetTime(12.5f); ShopInstance cf = Yer(ShopKind.Florist), bf = Yer(ShopKind.Bakery); Vector3 sq = Square;
            Chat(Nomi, "Sevim Abla'nın kızı bugün evleniyor, bütün mahalle ayakta.", Kaan, "Biz ne yapacağız?", Nomi, "Çiçek, pasta, sandalye, gelin arabası. Hepsi bizde.", Kaan, "Banka soymak daha kolaydı.");
            yield return Reach(Front(cf), 5f, "Nermin Teyze'den gelin çiçeğini al", "ÇİÇEKÇİ"); if (G.InVehicle) yield return GetOut("Arabadan in"); StoryActor n = Nermin(Front(cf, 1.8f), FrontYaw(cf) + 180f);
            yield return Use(Front(cf, 3f), "[E]  Çiçeği al", null, 0f, 3.4f, "ÇİÇEK"); Me.Prop("paket");
            yield return Talk(n, "Beyaz papatya. Gelin çocukken bahçemden bunları çalardı. Bugün hediye.");
            yield return Reach(Front(bf), 5f, "Fırıncı Rıza'dan düğün pastasını al", "FIRIN"); if (G.InVehicle) yield return GetOut("Arabadan in"); StoryActor r = Riza(Front(bf, 1.8f), FrontYaw(bf) + 180f);
            yield return Use(Front(bf, 3f), "[E]  Pastayı al", null, 0f, 3.4f, "PASTA");
            yield return Talk(r, "Üç kat! Sabahın dördünden beri uğraşıyorum. Yere düşerse ben de düşerim, ona göre.");
            yield return Reach(sq, 9f, "Pastayı ve çiçeği meydana götür", "MEYDAN"); if (G.InVehicle) yield return GetOut("Arabadan in"); Me.NoProp();
            Vector3 p = Open(OrtakoyMap.SpawnPoint + new Vector3(-6f, 0f, 4f), 2.8f); List<Vector3> ch = new List<Vector3>(); for (int i = 0; i < 8; i++) ch.Add(Land(p + new Vector3(i % 4 * 1.7f - 2.5f, 0f, i / 4 * 2.2f - 1f), 3f));
            Color[] rc = { new Color(1f, 0.95f, 0.9f), new Color(0.95f, 0.6f, 0.7f) }; yield return UseAll(ch, "[E]  Sandalyeyi koy", "Düğün için sandalyeleri diz", 0f, i => { Box(ch[i] + Vector3.up * 0.24f, new Vector3(0.45f, 0.48f, 0.45f), rc[i % 2], 0f, false); Box(ch[i] + new Vector3(0f, 0.7f, -0.2f), new Vector3(0.45f, 0.5f, 0.06f), rc[i % 2], 0f, false); }, "SANDALYE");
            float y; Vector3 k = Kerb(HomeDoor, out y); Vehicle car = Car("luxury", k, y, Color.white); StoryActor gl = Person("Gelin Elif", Land(HomeDoor + Fwd(HomeYaw) * 2f, 3f), HomeYaw, new CharacterStyle { skin = new Color(0.92f, 0.75f, 0.63f), shirt = Color.white, pants = Color.white, shoes = Color.white, hair = new Color(0.25f, 0.13f, 0.07f), jacket = true, jacketColor = Color.white, hairStyle = 1, brows = 1, height = 0.96f, female = true });
            yield return GetIn(car, "Gelin arabasına bin"); MustLive(car, "Gelin arabası parçalandı. Düğün mahvoldu."); gl.Ride(car, new Vector3(0.38f, -0.08f, -0.85f));
            Chat(gl, "Çok heyecanlıyım! Yavaş gider misiniz?", Kaan, "Tabii. Yavaş gidebilirim.", Nomi, "Bunu söylediğini ilk defa duyuyorum.", gl, "Eskiden ne iş yapıyordunuz?", Nomi, "Şoförlük. Acele müşterilerimiz olurdu.", Kaan, "Hep arkadan gelen olurdu.");
            Limit(240f); yield return Reach(Kerb(sq, out y), 14f, "Gelini nazikçe meydana götür", "DÜĞÜN", 1, car); NoLimit(); MustLive(null, ""); gl.Unride(); yield return GetOut("Arabadan in");
            G.DayNight.SetTime(19.4f); yield return FadeOut(0.5f);
            yield return Scene(DugunFilm(p, gl)); Mate.Follow();
        }
        IEnumerator DugunFilm(Vector3 p, StoryActor gl)
        {
            StoryActor d = Person("Damat Emre", Land(p + new Vector3(0.6f, 0f, 3.4f), 3f), 180f, Suit(new Color(0.85f, 0.66f, 0.54f), new Color(0.1f, 0.12f, 0.2f), new Color(0.12f, 0.08f, 0.05f), 2)); gl.At(Land(p + new Vector3(-0.6f, 0f, 3.4f), 3f), 180f); StoryActor s = Sevim(Land(p + new Vector3(2.4f, 0f, 2.6f), 3f), 230f), t = Temel(Land(p + new Vector3(-2.6f, 0f, 2.6f), 3f), 130f); StoryActor h = Hasan(Land(p + new Vector3(3.6f, 0f, 1.2f), 3f), 250f);
            Me.At(Land(p + new Vector3(-0.7f, 0f, -2.6f), 3f), 0f); Mate.At(Land(p + new Vector3(0.7f, 0f, -2.6f), 3f), 0f); Wide(p + new Vector3(0f, 0f, 1.5f), 0f, 7f, 2.4f); FadeIn(0.8f); foreach (StoryActor a in new[] { s, t, h, d }) a.Play("cheer"); yield return 1.4f;
            yield return Lines(s, "Kızım bugün gelin oldu... Sizin sayenizde yetişti.", h, "Bu ikisi olmasa sandalyeler hâlâ depodaydı.", t, "Ben söylüyorum, bir gün sizin de düğününüzde halay başı ben olacağım!", Nomi, "Kaan önce horlamayı bıraksın.", gl, "Fotoğrafa siz de gelin! Aile fotoğrafı bu.", Kaan, "Biz mi? Biz aileden...", gl, "Sandalyeleri dizen aileden sayılır. Kural bu.");
            StoryUI.Get.Fade(0.85f, 0f); StoryUI.Get.Fade(0f, 0.4f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 1f); yield return 1.2f;
            StoryCam.Set(() => Nomi.Pos + new Vector3(1.4f, 1.6f, 1.6f), () => Nomi.Head, 40f, 0.6f);
            yield return Say(Nomi, "~Hayatımda ilk defa bir fotoğrafta aranmıyorum.");
        }

        // ================================================================ Ortaköy 2: Kayıp Çocuk
        IEnumerator KayipCocuk()
        {
            G.DayNight.SetTime(20.6f); Vector3 sq = Square; StoryActor s = Sevim(Land(sq + new Vector3(2f, 0f, 1f), 3f), 220f); s.Clip("cower");
            Chat(Kaan, "Meydandan sesler geliyor.", Nomi, "Birisi bağırıyor. Emir'in adını bağırıyorlar.", Kaan, "Hani bize 'abi' diyen çocuk mu?");
            yield return Reach(sq, 6f, "Meydanda bir şey olmuş, bak", "MEYDAN"); if (G.InVehicle) yield return GetOut("Arabadan in"); s.Clip(null); s.Turn(At);
            yield return Talk(s, "Emir yok! Okuldan çıkmış, eve gelmemiş! Dört saat oldu, telefonu da yok!");
            yield return Talk(Kaan, "Sakin ol abla. Sen polisi ara. Nomi, sokak sokak bakıyoruz.");
            List<Vector3> at = Around(sq, 5, 60f, 210f, 41); while (at.Count < 5) at.Add(Land(sq + new Vector3(at.Count * 9f - 20f, 0f, 22f), 3f)); string[] cl = { "Bakkal: 'Dört gibi geçti, elinde kırmızı bir uçurtma vardı.'", "Bir teyze: 'Bir kediyi kovalıyordu, aşağı doğru koştu.'", "Yerde kırık bir uçurtma çubuğu var. Doğru yoldayız.", "Bir çocuk: 'Uçurtması denize doğru uçtu, peşinden gitti.'", "Balıkçılar: 'İskele tarafında küçük bir ses duyduk.'" }; int seen = 0;
            for (int i = 0; i < 5; i++) Person("Komşu", at[i], i * 77f);
            yield return UseAll(at, "[E]  Emir'i sor", "Mahalleliye Emir'i sor", 0f, i => { if (!auto) Subtitles.Say("Komşu", cl[seen], CWarm, StoryLineSecs); seen++; }, "SOR", 3.6f);
            Limit(200f); Vector3 q = O(PierHead.x, PierHead.z); StoryActor e = Child("Emir", Land(O(PierHead.x + 1f, PierHead.z + 1f)), 330f, 4); e.Clip("cower");
            Chat(Nomi, "Deniz tarafı. Kaan, hava karardı.", Kaan, "Koş.", Nomi, "Ben de onun yaşında kaybolmuştum. Kimse aramamıştı.", Kaan, "Bu sefer biz arıyoruz.");
            yield return Reach(q, 5f, "Koş! İskeleye bak", "İSKELE"); NoLimit(); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(EmirFilm(q, e)); Mate.Follow(); e.Clip(null); e.Follow();
            yield return Reach(sq, 7f, "Emir'i annesine götür", "MEYDAN"); s.Turn(At); s.Play("cheer");
            yield return Talk(s, "Emir! Annen deliye döndü! ...Allah sizden razı olsun çocuklar.");
            yield return Talk(e, "Büyüyünce ben de Nomi abi gibi olacağım!");
            yield return Talk(Nomi, "Yok aslanım. Sen benden iyi ol.");
        }
        IEnumerator EmirFilm(Vector3 q, StoryActor e)
        {
            Me.At(Land(q - Fwd(150f) * 1.6f), 150f); Mate.At(Land(q - Fwd(150f) * 1.6f + Right(150f) * 1.2f), 140f); e.At(Land(q), 330f); Wide(Land(q - Fwd(150f) * 1.6f), 150f, 4.6f, 1.6f);
            yield return Lines(e, "Uçurtmam denize düştü. Babam yapmıştı. Eve gidersem kızarlar.", Kaan, "Kızmazlar. Seni bekliyorlar.", e, "Karanlık olunca yolu karıştırdım. Çok korktum.", Nomi, "Bak sana bir sır vereyim. Ben de korkarım. Kaan daha çok korkar.", e, "Gerçekten mi?", Kaan, "Örümcekten. Kimseye söyleme.", Nomi, "Yarın yeni bir uçurtma yaparız, daha büyüğünü. Hadi, elimi tut.");
        }

        // ================================================================ Ortaköy 3: Kapan
        IEnumerator Kapan()
        {
            G.DayNight.SetTime(21.5f); float y; Vector3 h = HomeFront(6f), k = Kerb(HomeDoor, out y);
            Chat(Nomi, "Kaan, kapının kilidi çizilmiş.", Kaan, "Evde biri mi var?", Nomi, "Vardı. Şimdi arka sokakta, motorun başında. Elinde bizim çantamız var!");
            yield return Reach(h, 6f, "Evin önüne dön", "EV"); if (G.InVehicle) yield return GetOut("Arabadan in");
            List<Vector3> way = Streets(k, Yer(ShopKind.Market, 5).entrance); if (Length(way) < 320f) way.AddRange(Streets(way[way.Count - 1], O(90f, 60f))); if (Length(way) < 420f) way.AddRange(Streets(way[way.Count - 1], O(300f, -60f)));
            Vehicle t = Car("motorcycle", Land(way[Mathf.Min(5, way.Count - 1)], 4f) + Vector3.up * 0.5f, YawTo(way[0], way[Mathf.Min(7, way.Count - 1)]), new Color(0.06f, 0.06f, 0.07f)); t.claimed = false; StoryRunner r = StoryRunner.Create(t, way, 13f); r.stop = true;
            Vehicle mine = Car("motorcycle", k, y, new Color(0.1f, 0.35f, 0.75f)); yield return GetIn(mine, "Motora atla!"); r.stop = false;
            Chat(Nomi, "Dar sokaklara girdi!", Kaan, "Ben bu sokaklarda et dağıtıyorum. Her çukuru bilirim.", Nomi, "Şu merdivene dikkat, şu merdivene... KAAN!", Kaan, "Gördüm, gördüm.");
            yield return Tail(r, "Hırsızın peşini bırakma", 5f, 75f);
            yield return GetOut("Motordan in"); Vector3 p = Land(t.transform.position + t.transform.right * 2.4f, 3f); Pl.Combat.Equip("fist"); Yumruk(p, 4, 65f); if (!auto) Subtitles.Say("Hırsız", "Tek değilim ki! Çıkın çocuklar!", CFoe, StoryLineSecs);
            yield return KillAll("Pusu kurmuşlar: yumruklarınla kurtul"); foes.Clear();
            yield return Use(p, "[E]  Çantayı geri al", "Çantayı geri al", 0f, 3.4f, "ÇANTA"); StoryActor a = Adam("Hırsız", p + Fwd(20f) * 1.8f, 200f);
            yield return Scene(KapanFilm(p, a)); Mate.Follow();
            yield return Reach(HomeDoor, 9f, "Defteri saklamak için eve dön", "EV");
            yield return Talk(Kaan, "Defteri buzdolabının arkasına koyma. Herkes oraya bakar.");
            yield return Talk(Nomi, "Hasan Usta'nın veresiye defterlerinin arasına koyacağım. Defteri en iyi defter saklar.");
        }
        IEnumerator KapanFilm(Vector3 p, StoryActor a)
        {
            a.Clip("hands_up"); Me.At(Land(p + new Vector3(0f, 0f, -1f), 3f), 0f); Mate.At(Land(p + new Vector3(1.3f, 0f, -1f), 3f), 350f); a.At(Land(p + new Vector3(0.3f, 0f, 1.1f), 3f), 180f); Wide(p, 0f, 5f, 1.9f);
            yield return Lines(a, "Vurmayın! Ben sadece çantayı getirecektim!", Kaan, "Kime?", a, "Patrona. Bu hafta İstanbul'a geliyor. Kendisi geliyor!", Nomi, "Karan... buraya mı?", a, "Defteri istiyor. Vermezseniz önce kasabı yakacak, sonra çiçekçiyi, sonra sıra kimdeyse.", Kaan, "Git ona söyle. Bu sokakta sıra falan yok. Herkes aynı anda ayağa kalkar.");
            actors.Remove(a); a.Remove();
        }

        // ================================================================ Ortaköy 4: Yanık Sayfalar
        IEnumerator YanikSayfa()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(6.4f);
            Chat(Nomi, "Kara defter kasaptaydı Kaan. Veresiyelerin arasında.", Kaan, "Yandı mı?", Nomi, "Rüzgâr çıkmış, sayfalar mahalleye dağılmış.", Kaan, "Karan'ın adamları uyanmadan toplayalım.");
            yield return Reach(f, 7f, "Yanan dükkâna git", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in"); StoryActor sl = Selma(Land(f - Fwd(yaw) * 3f, 3f), yaw);
            yield return Talk(sl, "Sayfaların yarısı bile yeter. Mahkeme el yazısını tanır. Ama hepsi lazım değil diye gevşemeyin.");
            List<Vector3> pg = Around(f, 7, 22f, 120f, 77); while (pg.Count < 7) pg.Add(Land(f - Fwd(yaw) * 5f + Right(yaw) * (pg.Count * 2f - 7f), 3f)); List<GameObject> pp = new List<GameObject>(); foreach (Vector3 v in pg) pp.Add(Box(v + Vector3.up * 0.06f, new Vector3(0.42f, 0.02f, 0.55f), new Color(0.95f, 0.88f, 0.7f), v.x * 40f, false, true));
            string[] rd = { "Bir yargıcın adı. Yanında on bin dolar.", "Liman müdürü. Her ay, aynı gün.", "Bu sayfa yarım yanmış ama imza duruyor: V. K.", "Kaan... Cemal Usta'nın adı da burada. Üstü çizilmiş. Biz çizdik onu.", "Müze müdürü. Demek alarm o yüzden bozuktu.", "Gemi isimleri. Boğaz'dan geçen gemiler.", "Son sayfa. Bir tarih yazıyor: bu cuma." }; int n = 0;
            Limit(420f); yield return UseAll(pg, "[E]  Sayfayı al", "Dağılan sayfaları topla", 0f, i => { pp[i].SetActive(false); if (!auto) Subtitles.Say("Nomi", rd[n], CNomi, StoryLineSecs); n++; }, "SAYFA", 2.8f); NoLimit();
            Pl.Combat.Equip("fist"); Yumruk(At, 4, 65f); if (!auto) Subtitles.Say("Karan'ın adamı", "Sayfaları verin, kimse incinmesin!", CFoe, StoryLineSecs);
            yield return KillAll("Sayfaları kaptırma"); foes.Clear();
            yield return Reach(f, 7f, "Sayfaları Komiser Selma'ya götür", "SELMA"); if (G.InVehicle) yield return GetOut("Arabadan in"); sl.Turn(At);
            yield return Talk(sl, "Bunlar... Yirmi yıllık dosya bu. Benim babam da bu adamın peşindeydi.");
            yield return Talk(Kaan, "Babanız yakalayabildi mi?");
            yield return Talk(sl, "Yakalayamadı. Ama defterini yakan hırsızlarla da hiç çalışmamıştı.");
        }

        // ================================================================ Ortaköy 5: İmece
        IEnumerator Imece()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(9.2f); StoryActor h = Hasan(Land(f, 3f), yaw + 180f); h.Clip("sit_relax");
            Chat(Kaan, "Hasan Usta sabahtan beri yanık kapıya bakıyor.", Nomi, "Otuz beş sene. Bir gecede.", Kaan, "Bir gecede yandıysa bir günde yapılır.", Nomi, "Sen tamirden anlarsın, ben plandan. Mahalle de geri kalanından.");
            yield return Reach(f - Fwd(yaw) * 3f, 6f, "Hasan Usta'nın yanına git", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in"); h.Clip(null); h.Turn(At);
            yield return Talk(h, "Sigorta yok evlat. Yaşım altmış dört. Burada bitti galiba.");
            yield return Talk(Nomi, "Usta, bize pirzola sardığın gün de bitti sanıyorduk. Kalk, malzeme listesi yazıyoruz.");
            float y; Vector3 k = Kerb(f, out y); Vehicle v = Car("minivan", k, y, new Color(0.9f, 0.9f, 0.88f)); ShopInstance mk = Yer(ShopKind.Market, 3); float my; Vector3 mp = Kerb(mk.entrance, out my);
            yield return GetIn(v, "Fırıncı Rıza'nın minibüsüne bin"); MustLive(v, "Minibüs parçalandı."); yield return Reach(mp, 11f, "Keresteleri ve boyaları al", "MALZEME", 1, v); yield return GetOut("Minibüsten in");
            List<Vector3> ld = new List<Vector3>(); List<GameObject> lg = new List<GameObject>(); Vector3 lp = Land(mk.entrance, 3f); for (int i = 0; i < 4; i++) { ld.Add(Land(lp + Right(my) * (i * 1.3f - 2f), 3f)); lg.Add(Box(ld[i] + Vector3.up * 0.2f, new Vector3(0.5f, 0.4f, 0.9f), i % 2 == 0 ? new Color(0.72f, 0.52f, 0.3f) : new Color(0.75f, 0.12f, 0.14f), my)); }
            yield return UseAll(ld, "[E]  Minibüse yükle", "Malzemeleri yükle", 0.5f, i => lg[i].SetActive(false), "MALZEME", 3f);
            yield return Reach(k, 12f, "Malzemeleri dükkâna götür", "KASAP", 1, v); MustLive(null, ""); yield return GetOut("Minibüsten in");
            StoryActor r = Riza(Land(f - Fwd(yaw) * 2f + Right(yaw) * 3f, 3f), yaw), n = Nermin(Land(f - Fwd(yaw) * 2f - Right(yaw) * 3f, 3f), yaw), t = Temel(Land(f - Fwd(yaw) * 4f + Right(yaw) * 1.6f, 3f), yaw);
            string[] say = { "Balıkçı Temel: 'Çekiç kimde? Parmağım hariç her yere vurdum!'", "Nermin Teyze: 'Kırmızının bu tonu değil, bir tık açığı!'", "Fırıncı Rıza: 'Mola yok! Var! Poğaça getirdim!'", "Emir: 'Ben de boyadım! Biraz da kediyi boyadım!'", "Hasan Usta: 'Otuz beş senede bu dükkân hiç bu kadar kalabalık olmadı.'" };
            List<Vector3> wk = new List<Vector3>(); for (int i = 0; i < 5; i++) wk.Add(Land(f - Fwd(yaw) * 0.6f + Right(yaw) * (i * 1.5f - 3f), 3f)); int c = 0;
            yield return UseAll(wk, "[E]  basılı tut: tamir et", "Dükkânı hep birlikte onarın", 1.3f, i => { Box(wk[i] + Fwd(yaw) * 0.5f + Vector3.up * 0.35f, new Vector3(1.35f, 0.7f, 0.08f), new Color(0.78f, 0.1f, 0.12f), yaw, false); string[] q = say[c].Split(':'); if (!auto) Subtitles.Say(q[0], q[1].Trim(' ', '\''), CWarm, StoryLineSecs); c++; }, "ONAR", 2.6f);
            yield return Scene(ImeceFilm(f, yaw, h, r, n, t)); Mate.Follow();
        }
        IEnumerator ImeceFilm(Vector3 f, float yaw, StoryActor h, StoryActor r, StoryActor n, StoryActor t)
        {
            G.DayNight.SetTime(18.6f); Me.At(Land(f - Fwd(yaw) * 4.6f, 3f), yaw); Mate.At(Land(f - Fwd(yaw) * 4.4f + Right(yaw) * 1.4f, 3f), yaw - 15f); h.At(Land(f - Fwd(yaw) * 2.4f, 3f), yaw + 180f); Wide(f - Fwd(yaw) * 3f, yaw, 6.5f, 2.2f); r.Play("cheer"); n.Play("cheer"); t.Play("cheer"); yield return 1f;
            yield return Lines(h, "Bu tabelayı babam asmıştı. Bugün siz astınız.", Kaan, "Biraz eğri oldu usta.", h, "Babamınki de eğriydi.", n, "Eğri tabela uğur getirir.", h, "Size bir şey diyeceğim. Benim oğlum yok. Yani... yoktu.", Nomi, "Usta yapma, şimdi ağlayacağım, imajım bozulacak.", h, "Yarın sabah yedide işbaşı. İkiniz de. Geç kalanın pirzolası kesilir.");
        }

        // ================================================================ Ortaköy 6: Fırtına
        IEnumerator Firtina()
        {
            Vector3 q = O(PierHead.x, PierHead.z); G.DayNight.SetTime(19.2f); if (WeatherSystem.I != null) WeatherSystem.I.Force(WeatherType.Rain); StoryActor n = Nermin(Land(q), 330f); n.Clip("cower");
            Chat(Kaan, "Temel abi bu havada denize mi çıkmış?", Nomi, "Sabah çıkmış. Hava öğlen bozdu.", Kaan, "Telsizi?", Nomi, "Yarım saattir ses yok.");
            yield return Reach(q, 6f, "İskeleye koş", "İSKELE"); if (G.InVehicle) yield return GetOut("Arabadan in"); n.Clip(null); n.Turn(At);
            yield return Talk(n, "Temel'in teknesi görünmüyor! Sahil güvenlik öteki yakada, gelmesi bir saat!");
            yield return Talk(Kaan, "Bir saat çok. Nomi, köpek balıklarını hatırlıyor musun?");
            yield return Talk(Nomi, "Unutmaya çalışıyordum. Hadi.");
            OrtakoyMap.I.OpenSea(true); Vehicle b = Car("boat", W(346f, -448f), 170f, new Color(0.8f, 0.25f, 0.1f)); Pl.ForceExitVehicle(); Pl.EnterVehicle(b); yield return null; Mate.Ride(b, new Vector3(0.7f, 0.95f, -0.7f)); Mate.autoLeave = false; MustLive(b, "Tekne battı.");
            Chat(Nomi, "Hiçbir şey göremiyorum!", Kaan, "Sen ışık ara, ben dümendeyim!", Nomi, "Orada! Hayır, şamandıra. Bir dakika... enkaz var!", Kaan, "Temel abi yüzmeyi bilir. Kırk senelik balıkçı.", Nomi, "Kırk senelik balıkçılar yüzme bilmez Kaan. Söylemişti.");
            Vector3[] at = { W(470f, -520f), W(610f, -560f), W(560f, -650f) }; string[] what = { "Temel'in kasketi! Buralarda bir yerde!", "Ağ ve can simidi... boş. Devam et!", "Bir ses var! Kaan, sola!" };
            for (int i = 0; i < 3; i++) { for (int j = 0; j < 4; j++) Box(at[i] + new Vector3(j * 1.6f - 2.4f, -0.05f, Mathf.Sin(j * 2f) * 1.4f), new Vector3(0.9f, 0.12f, 0.3f), new Color(0.5f, 0.34f, 0.2f), j * 50f, false); yield return Reach(at[i], 13f, "Denizi ara", "ENKAZ " + (i + 1)); if (!auto) Subtitles.Say("Nomi", what[i], CNomi, StoryLineSecs); }
            Vector3 tp = W(690f, -600f); GameObject hull = Box(tp + new Vector3(0f, -0.1f, 0f), new Vector3(2f, 0.7f, 4.6f), new Color(0.15f, 0.4f, 0.7f), 40f, false); hull.transform.rotation = Quaternion.Euler(14f, 40f, 24f); StoryActor t = Temel(tp + new Vector3(0f, 0.35f, 0f), 200f); t.Clip("wave"); Limit(160f);
            yield return Reach(tp, 13f, "Temel orada! Ona yanaş", "TEMEL"); float pull = 0f;
            while (pull < 1f) { StoryGuide.Show("[E]  basılı tut: Temel'i tekneye çek", pull); b.rb.linearVelocity *= 0.95f; if (GInput.GetKey(KeyCode.E) || auto) pull += Time.deltaTime / 2.6f; else pull = Mathf.Max(0f, pull - Time.deltaTime * 0.3f); if (FlatDist(At, tp) > 22f) { G.Hud.SetPrompt(""); yield return Reach(tp, 13f, "Temel'e geri dön", "TEMEL"); } yield return null; }
            NoLimit(); G.Hud.SetPrompt(""); t.Clip(null); t.Ride(b, new Vector3(-0.7f, 0.95f, -1.9f)); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.9f);
            Chat(t, "Öhö... kim çağırdı sizi bu havada?", Kaan, "Dört ağın vardı ya abi, kollar eskisi gibi değil demiştin.", t, "Tekne gitti evlat. Babamdan kalmaydı.", Nomi, "Tekne bulunur. Senden bir tane var.", t, "...Deniz adamı ağlatmaz derler. Yalan. Yüzünüz ıslak diye belli olmaz.");
            yield return Reach(W(346f, -448f), 18f, "Temel'i iskeleye götür", "İSKELE"); MustLive(null, ""); Mate.autoLeave = true; Pl.ForceExitVehicle(); t.Unride(); Pl.Teleport(Land(O(PierHead.x, PierHead.z)), 330f); OrtakoyMap.I.OpenSea(false); Mate.Follow(); t.At(Land(O(PierHead.x + 1.6f, PierHead.z + 1.4f)), 200f); Sky();
            yield return Talk(n, "Temel! Seni ihtiyar inatçı! Bir daha hava raporuna bakmadan çıkarsan ağlarını ben yakarım!");
            yield return Talk(t, "Bu ikisi beni bugün denizden aldı Nermin. Bundan sonra bu mahallede kim onlara yan bakarsa karşısında beni bulur.");
            yield return Talk(Kaan, "Nomi, eskiden denize kaçmak için çıkardık.");
            yield return Talk(Nomi, "Bugün birini getirmek için çıktık. Fark ettim.");
        }
    }
}
