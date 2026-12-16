using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>A fire that shrinks with every bucket of water.</summary>
    public class StoryFlame : MonoBehaviour
    {
        public float size = 1f; float s; Transform[] f;
        public static StoryFlame Create(Vector3 p, Transform parent)
        {
            GameObject g = new GameObject("StoryFlame"); g.transform.SetParent(parent, false); g.transform.position = p; StoryFlame a = g.AddComponent<StoryFlame>(); a.f = new Transform[9];
            Color[] c = { new Color(1f, 0.35f, 0.05f), new Color(1f, 0.6f, 0.1f), new Color(1f, 0.85f, 0.3f) };
            for (int i = 0; i < 9; i++) { float w = i * 0.7f; a.f[i] = MeshFactory.Box(g.transform, "Fl", new Vector3(Mathf.Cos(w) * 0.5f, 0.4f, Mathf.Sin(w) * 0.5f), Vector3.one * 0.5f, MaterialLibrary.Neon(c[i % 3], "storyfire" + i % 3), false, false).transform; }
            for (int i = 0; i < 3; i++) MeshFactory.Box(g.transform, "Log", new Vector3(0f, 0.12f, i * 0.3f - 0.3f), new Vector3(1.3f, 0.2f, 0.2f), MaterialLibrary.Cloth(new Color(0.12f, 0.09f, 0.07f)), false);
            Light l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.2f); l.range = 9f; l.intensity = 3f;
            return a;
        }
        void Update()
        {
            s = Mathf.MoveTowards(s, size, Time.deltaTime * 1.5f); Light l = GetComponent<Light>(); l.intensity = 3f * s * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 6f, 0f));
            for (int i = 0; i < f.Length; i++) { float k = Mathf.Repeat(Time.time * (0.9f + i * 0.07f) + i * 0.31f, 1f), w = i * 0.7f; f[i].localPosition = new Vector3(Mathf.Cos(w) * 0.5f * (1f - k), 0.2f + k * 1.9f * s, Mathf.Sin(w) * 0.5f * (1f - k)); f[i].localScale = Vector3.one * (0.6f * (1f - k) * s); f[i].localRotation = Quaternion.Euler(k * 200f, i * 40f, k * 90f); }
            if (s <= 0.01f && size <= 0f) gameObject.SetActive(false);
        }
    }

    /// <summary>Chapter 3: Ortaköy. Two thieves become neighbours, the past finds them, and they say goodbye at the ferry.</summary>
    public partial class StoryMode
    {
        static readonly Vector3 EB = new Vector3(2400f, 0.04f, 1800f);   // the little shop room
        static Vector3 E(float x, float z) { return EB + new Vector3(x, 0f, z); }
        static readonly Color CBlue = new Color(0.55f, 0.8f, 1f);
        StoryActor Hasan(Vector3 p, float yaw) { return Amca("Hasan Usta", p, yaw, 7, new Color(0.75f, 0.12f, 0.14f), true); }
        StoryActor Nermin(Vector3 p, float yaw) { return Teyze("Nermin Teyze", p, yaw, 22); }
        StoryActor Riza(Vector3 p, float yaw) { return Amca("Fırıncı Rıza", p, yaw, 33, new Color(0.95f, 0.94f, 0.9f), false); }
        StoryActor Temel(Vector3 p, float yaw) { return Amca("Balıkçı Temel", p, yaw, 58, new Color(0.15f, 0.3f, 0.5f), true); }
        StoryActor Sevim(Vector3 p, float yaw) { return Teyze("Sevim Abla", p, yaw, 91); }
        StoryActor Selma(Vector3 p, float yaw) { return Person("Komiser Selma", p, yaw, SelmaLook, CBlue); }
        static Vector3 Front(ShopInstance s, float m = 1.5f) { Vector3 d = s.entrance - s.center; d.y = 0f; if (d.sqrMagnitude < 0.1f) d = Vector3.forward; return Land(s.entrance + d.normalized * m, 2.5f); }
        static float FrontYaw(ShopInstance s) { return YawTo(Front(s), s.center); }
        static ShopInstance Kasapci { get { return Yer(ShopKind.Butcher); } }
        static readonly Vector3 PierEnd = new Vector3(348f, 0f, -418f), PierHead = new Vector3(336f, 0f, -396f);
        static Vector3 W(float x, float z) { return OrtakoyMap.Offset + new Vector3(x, 0.3f, z); }
        void Indoor(ShopInstance s) { if (Esnaf.I.Entered) return; Esnaf.I.Enter(s); Esnaf.I.StoryHide(); }
        void Outdoor() { if (Esnaf.I != null && Esnaf.I.Entered) Esnaf.I.Leave(); else if (InteriorManager.I.Inside) InteriorManager.I.ForceLeave(); }

        // ================================================================ Karaya Çıkış
        IEnumerator Karaya()
        {
            Vector3 p = OrtakoyMap.SpawnPoint; G.DayNight.SetTime(7.4f); OrtakoyMap.I.StoryHouse();
            yield return Scene(KarayaFilm(p)); Mate.Follow();
            ShopInstance f = Yer(ShopKind.Bakery); Vector3 fd = Front(f);
            Chat(Nomi, "Şu kokuyu alıyor musun? Susam. Deniz. Odun ateşi.", Kaan, "Dedem bu sokakları avucunun içi gibi bilirdi.", Nomi, "Önce kahvaltı. Sonra ev. Sonra hayat.");
            yield return Reach(fd, 5f, "Fırına git, simit al", "FIRIN"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor r = Riza(fd + Fwd(FrontYaw(f)) * 0.3f, FrontYaw(f) + 180f);
            yield return Use(fd - Fwd(FrontYaw(f)) * 1.2f, "[E]  Simit al", null, 0f, 3.5f, "FIRIN");
            yield return Scene(SimitFilm(fd, FrontYaw(f), r)); Mate.Follow();
            Vector3 d = HomeDoor; float y = HomeYaw; StoryActor m = Amca("Muhtar Nevzat", Land(d + Fwd(y) * 1f), y, 64);
            yield return Reach(d + Fwd(y) * 3f, 5f, "Muhtarın gösterdiği eve git", "SATILIK EV"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(EvAlFilm(d, y, m));
            float pay = Mathf.Min(G.Money * 0.6f, 60000f); G.AddMoney(-pay);
            yield return FadeOut(0.5f); Home.StoryEnter(4); G.DayNight.SetTime(21f);
            yield return Scene(YeniEvFilm()); yield return FadeOut(0.5f); Home.StoryEnter(4); Me.At(Flat(0.2f, 6.4f), 180f); StoryUI.Get.Fade(0f, 0.8f);
            G.Notify("Ortaköy'deki eviniz hazır. Yatakta uyuyup kaydedebilirsin.", UITheme.Good);
        }
        IEnumerator KarayaFilm(Vector3 p)
        {
            Kaan.At(Land(p), 90f); Nomi.At(Land(p + new Vector3(0.6f, 0f, 1.5f)), 110f); Nomi.Prop("canta");
            StoryCam.Move(p + new Vector3(-22f, 9f, -12f), p + new Vector3(-8f, 3.4f, -5f), () => p + new Vector3(8f, 3f, 3f), 9f, 54f, 0.7f); FadeIn(1.6f);
            yield return 1f; StoryUI.Get.Card("ORTAKÖY", "İSTANBUL", 4f); yield return 4.2f;
            yield return Say(Nomi, "~Tablo...");
            yield return Say(Kaan, "~Efendim?");
            StoryCam.Set(() => Nomi.Pos + new Vector3(1.5f, 1.5f, -1.6f), () => Nomi.Head, 40f, 0.5f);
            yield return Say(Nomi, "~Kaan, tablonun içindeyiz. Cami, köprü, banklar. Hepsi burada. Hepsi gerçek.");
            yield return Say(Kaan, "Dedem gençken şu iskeleden her sabah işe gidermiş. Hep döneceğim derdi. Dönemedi.", Nomi);
            yield return Say(Nomi, "Sen döndün.", Kaan);
            yield return Say(Kaan, "Çantada ne kadar kaldı?", Nomi);
            yield return Say(Nomi, "Yakıt, sahte kâğıtlar, o kamyoncu derken... Küçük bir eve yeter. Küçücük.", Kaan);
            yield return Say(Kaan, "Balkonu olsun da.", Nomi);
        }
        IEnumerator SimitFilm(Vector3 p, float yaw, StoryActor r)
        {
            Me.At(Land(p - Fwd(yaw) * 1.7f), yaw); Mate.At(Land(p - Fwd(yaw) * 1.7f + Right(yaw) * 1.2f), yaw - 15f); Wide(p, yaw, 5f, 1.9f);
            yield return Lines(Kaan, "Hayırlı sabahlar usta. İki simit.", r, "Dört yapalım, ikiniz de solgunsunuz. Yoldan mı?", Nomi, "Çok uzun yoldan.", r, "İlk simit bizden. Buranın âdeti: yeni gelenden para alınmaz.", Kaan, "Olmaz usta, ödeyelim.", r, "Ödersin. Bir gün sen de birine verirsin, ödeşiriz.", Nomi, "Kaan... adam bize bedava simit verdi. Biz geldiğimiz yerde...", Kaan, "Biliyorum. Ye de soğumasın.",
                r, "Ev mi arıyorsunuz? Muhtar Nevzat aşağıda, boş bir daire gösteriyordu.");
        }
        IEnumerator EvAlFilm(Vector3 d, float y, StoryActor m)
        {
            Me.At(Land(d + Fwd(y) * 3f), y + 180f); Mate.At(Land(d + Fwd(y) * 3.2f + Right(y) * 1.3f), y + 190f); Wide(d + Fwd(y) * 3f, y + 180f, 5f, 2f);
            yield return Lines(m, "Hoş geldiniz gençler! İki oda, bir salon. Pencereden Boğaz görünür. Azıcık eğilirseniz.", Nomi, "Azıcık mı?", m, "Şöyle iyice eğilirseniz.", Kaan, "Komşular nasıl?", m, "Üstte Nermin Teyze: çiçekçi. Altta Temel: balıkçı, horlar. Karşıda kasap Hasan Usta: altın kalpli.",
                Nomi, "Alıyoruz.", m, "Daha içini görmediniz!", Nomi, "Kapısında kâğıt yapışık değil. Bana yeter.", Kaan, "Anahtarı verin muhtarım. Bu sefer gerçekten bizim olsun.");
        }
        IEnumerator YeniEvFilm()
        {
            Kaan.At(Flat(0.8f, 7.6f), 120f); Nomi.At(Flat(2.6f, 6.15f), 0f); Nomi.Clip("sit_relax").Sit(true); Kaan.Face(Nomi);
            StoryCam.Move(Flat(-1.8f, 9.2f) + Vector3.up * 2f, Flat(-0.8f, 8.7f) + Vector3.up * 1.6f, () => Flat(2f, 6.7f) + Vector3.up, 8f, 50f, 0.5f); FadeIn();
            yield return 1.4f;
            yield return Lines(Nomi, "Tavan akıyor, musluk bağırıyor, aşağıda Temel horluyor.", Kaan, "Pişman mısın?", Nomi, "Hayatımda bu kadar rahat oturmadım.", Kaan, "Yalnız bir sorun var: para bitti sayılır.", Nomi, "...Son bir iş?", Kaan, "Hani bitmişti?", Nomi, "Küçük bir şey. Kimse incinmez. Karşıdaki kasap akşam kasayı sayıyormuş.", Kaan, "Altın kalpli demişlerdi o adama.", Nomi, "Altın kasalı da olabilir.");
        }

        // ================================================================ Kasap
        IEnumerator Kasap()
        {
            ShopInstance s = Kasapci; G.DayNight.SetTime(20.2f);
            Chat(Kaan, "İçime sinmiyor bu iş.", Nomi, "Benim de. Çabuk girip çıkalım.", Kaan, "Bankada kalbim böyle atmıyordu.");
            yield return Reach(Front(s), 4f, "Kasaba git", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Use(Front(s, 0.8f), "[E]  İçeri gir", "Maskeyi tak, içeri gir", 0f, 3f, "KASAP");
            yield return FadeOut(0.4f); Indoor(s);
            yield return Scene(KasapFilm()); yield return FadeOut(0.5f); Outdoor(); StoryUI.Get.Fade(0f, 0.8f);
            Mate.Follow();
            yield return Talk(Nomi, "Kaan... Biz az önce adamın kasasını boşaltacaktık, adam bize pirzola sardı.");
            yield return Reach(HomeDoor, 6f, "Eve yürüyün", "EV");
            yield return Talk(Kaan, "Bitti Nomi. Bu sefer gerçekten. Yarın sabah yedide işbaşı.");
        }
        IEnumerator KasapFilm()
        {
            StoryActor h = Hasan(E(0.3f, 7.35f), 180f), k = Amca("Nevzat", E(-3.3f, 3.2f), 100f, 64); k.Clip("sit_relax").Sit(true);
            Kaan.At(E(0.5f, 1.6f), 0f); Nomi.At(E(-0.6f, 1.2f), 0f); Kaan.Prop("pistol"); Nomi.Prop("pistol"); FadeIn(0.3f);
            StoryCam.Set(() => E(2.9f, 6.7f) + Vector3.up * 1.9f, () => Kaan.Head, 56f, 1.6f);
            Kaan.Go(E(0.5f, 4.1f), 3.4f); Nomi.Go(E(-0.9f, 3.4f), 3.4f); yield return 0.9f; Kaan.Aim(true); Nomi.Aim(true); StoryCam.Jolt(0.6f);
            yield return Say(Kaan, "KALDIR ELLERİ! Kasayı boşalt, hemen!", h);
            h.Clip("hands_up"); yield return 1.2f;
            yield return Say(h, "...Evladım, elin titriyor.", Kaan);
            yield return Say(Kaan, "Titremiyor! Kasa dedim!", h);
            h.Clip(null);
            yield return Say(h, "Kasada dört yüz lira var. Al, senin olsun. Ama sen bugün bir şey yedin mi?", Kaan);
            yield return Say(Nomi, "Ne... ne yedin mi?", h);
            yield return Say(h, "Yedin mi diyorum oğlum. Renginiz bembeyaz. Otuz beş senedir tezgâhtayım, aç insanı gözünden tanırım.", Nomi);
            yield return 0.8f;
            yield return Say(Kaan, "Amca, biz seni soyuyoruz. Farkında mısın?", h);
            yield return Say(h, "Farkındayım. Önce köfte, sonra soygun. Aç karnına iş yapılmaz. Geçin oturun şuraya.", Kaan);
            StoryCam.Set(() => E(-2.6f, 5.6f) + Vector3.up * 1.5f, () => (Kaan.Head + Nomi.Head) * 0.5f, 42f, 0.7f);
            yield return 1.2f; Nomi.Aim(false); Nomi.NoProp(); yield return 0.8f; Kaan.Aim(false); Kaan.NoProp(); yield return 0.6f;
            yield return Say(Kaan, "~Amca... Neden korkmuyorsun bizden?");
            yield return Say(h, "Benim oğlan da gitti bir gün. Yanlış arkadaş, yanlış iş. Ona kimse 'aç mısın' demedi herhalde. Ben size diyorum.", Kaan);
            yield return 1.2f;
            StoryCam.Set(() => Nomi.Pos + new Vector3(1f, 1.5f, 1.7f), () => Nomi.Head, 38f, 0.5f);
            yield return Say(Nomi, "~Kaan. Ben yapamam. Bunu yapamam.");
            yield return Say(Kaan, "~Ben de. Amca, hakkını helal et. Gidiyoruz.");
            yield return Say(h, "Nereye? Köfteler pişti! Bir de ustabaşı lazım bana, sırtım tutmuyor. Sabah yedi. Para az, çay bol.", Kaan);
            yield return Say(Kaan, "İş mi veriyorsun bize? Az önce sana silah doğrulttum.", h);
            yield return Say(h, "Doğrulttun, indirdin. Mühim olan ikincisi. İsminiz ne sizin?", Kaan);
            yield return Say(Nomi, "Nomi. Bu da Kaan.", h);
            yield return Say(h, "Ben de Hasan. Hoş geldiniz mahalleye evlatlarım.", Nomi);
            yield return 1f;
        }

        // ================================================================ İlk İş
        IEnumerator IlkIs()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(7.2f);
            yield return Reach(f, 5f, "Saat yedi: kasaba git, geç kalma", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor h = Hasan(f + Fwd(yaw) * 0.2f, yaw + 180f);
            yield return Scene(IlkIsFilm(f, yaw, h)); Mate.Follow();
            float y; Vector3 k = Kerb(f, out y); Vehicle v = Car("motorcycle", k, y, new Color(0.85f, 0.1f, 0.12f));
            yield return GetIn(v, "Kasabın motoruna bin");
            Chat(Nomi, "Kıymayı düz tut!", Kaan, "Viraj alıyorum, kıyma da alıyor.", Nomi, "Banka çantası taşırken bu kadar dikkat etmedin.", Kaan, "Banka çantası bozulmuyordu.");
            List<Vector3> to = Around(f, 5, 60f, 210f, 12);
            yield return Deliver(to, "Siparişleri et soğukken yetiştir", "[E]  Paketi ver", new[] { "Aa, Hasan Usta'nın yeni çırağı! Allah kolaylık versin evladım.", "Tam vaktinde! Torunlar köfte bekliyordu.", "Kaç para? ...Üstü kalsın, dondurma ye.", "Bekle bekle, bir tabak börek vereyim, götür.", "Yüzün hiç yabancı değil... İyi bir yüzün var." }, 420f, 1);
            yield return Reach(f, 6f, "Kasaba dön", "KASAP"); if (G.InVehicle) yield return GetOut("Motordan in");
            h.Turn(At); yield return Talk(h, "Bir yevmiye, bir de poşet. Poşette pirzola var. Afiyet olsun.");
            yield return Talk(Kaan, "Nomi... yüz yirmi lira. Hayatımda aldığım en temiz para.");
        }
        IEnumerator IlkIsFilm(Vector3 f, float yaw, StoryActor h)
        {
            Me.At(Land(f - Fwd(yaw) * 1.7f), yaw); Mate.At(Land(f - Fwd(yaw) * 1.6f + Right(yaw) * 1.3f), yaw - 12f); Wide(f, yaw, 5f, 1.9f);
            yield return Lines(h, "Yediye iki var. Aferin, dakik adamsınız.", Kaan, "Eski işimizde dakikalar önemliydi usta.", h, "Ne iş yapıyordunuz?", Nomi, "Nakliyat.", Kaan, "Değerli eşya.", h, "Eh, et de değerli eşya. Şu beş paket dağılacak. Motor kapıda, freni biraz nazlı.", Nomi, "Biz nazlı fren severiz.");
        }

        // ================================================================ Mahalle
        IEnumerator Mahalle()
        {
            G.DayNight.SetTime(11f); ShopInstance c = Yer(ShopKind.Florist); Vector3 f = Front(c); float yaw = FrontYaw(c);
            Chat(Kaan, "Bugün izin. Ne yapılır izin gününde?", Nomi, "Bilmem. Hiç iznim olmadı.", Kaan, "Nermin Teyze yardım istiyordu.", Nomi, "Hadi komşuluk yapalım.");
            yield return Reach(f, 5f, "Nermin Teyze'nin çiçekçisine git", "ÇİÇEKÇİ"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor n = Nermin(f + Fwd(yaw) * 0.3f, yaw + 180f);
            yield return Talk(n, "Yavrularım! Şu fideleri parka dikecektim, belim tutmadı. Bir el atar mısınız?");
            Vector3 park = O(60f, 84f); List<Vector3> holes = new List<Vector3>(); for (int i = 0; i < 6; i++) holes.Add(Land(O(46f + i * 2.2f, 82f + i % 2 * 2f)));
            yield return Reach(park, 14f, "Fideleri Fındık Fatma Parkı'na götür", "PARK"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Color[] fl = { new Color(1f, 0.3f, 0.4f), new Color(1f, 0.85f, 0.2f), new Color(0.75f, 0.4f, 1f) };
            yield return UseAll(holes, "[E]  Fideyi dik", "Çiçekleri dik", 0f, i => { Box(holes[i] + Vector3.up * 0.2f, new Vector3(0.05f, 0.4f, 0.05f), new Color(0.2f, 0.55f, 0.2f), 0f, false); Box(holes[i] + Vector3.up * 0.45f, new Vector3(0.22f, 0.16f, 0.22f), fl[i % 3], 45f, false); }, "FİDE");
            Vector3 p = Land(OrtakoyMap.I.PitchMiddle, 4f); List<StoryActor> kids = new List<StoryActor>(); string[] kn = { "Emir", "Zeynep", "Yusuf" };
            for (int i = 0; i < 3; i++) kids.Add(Child(kn[i], Land(p + new Vector3(i * 1.6f - 1.6f, 0f, 2f), 4f), 180f, 4 + i * 9));
            yield return Talk(kids[0], "Abi! Top ağaca kaçtı, kaleci de kaçtı! Oynar mısınız?");
            yield return Reach(p, 5f, "Sahadaki çocukların yanına git", "SAHA", -1);
            yield return Scene(MacFilm(p, kids)); Mate.Follow();
            // shots at goal: run to the ball and kick before the time is over
            Vector3 c0, u, vv; OrtakoyMap.I.PitchFrame(out c0, out u, out vv); GameObject ball = Keep(GameObject.CreatePrimitive(PrimitiveType.Sphere)); Destroy(ball.GetComponent<Collider>()); ball.transform.localScale = Vector3.one * 0.26f; ball.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Cloth(Color.white);
            System.Random rng = new System.Random(6);
            for (int i = 0; i < 5; i++)
            {
                Vector3 b = c0 + u * ((float)rng.NextDouble() * 12f - 4f) + vv * ((float)rng.NextDouble() * 12f - 6f); ball.transform.position = b + Vector3.up * 0.14f; Limit(14f);
                yield return Use(b, "[E]  Şut!", "Topa koş, golü at  (" + i + " / 5)", 0f, 1.8f, "TOP"); NoLimit();
                if (Me.Rig != null) Me.Play("kick"); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, b, 0.6f, 0.7f);
                Vector3 goal = c0 + u * 17.4f + vv * ((float)rng.NextDouble() * 3f - 1.5f); for (float t = 0f; t < 1f; t += Time.deltaTime * 1.7f) { ball.transform.position = Vector3.Lerp(b, goal, t) + Vector3.up * (0.14f + Mathf.Sin(t * Mathf.PI) * 1.1f); yield return null; }
                foreach (StoryActor k in kids) k.Play("cheer"); if (!auto) Subtitles.Say("Emir", i == 4 ? "BEŞ! Beş gol! Abi siz profesyonel misiniz?" : i % 2 == 0 ? "GOOOL!" : "Vay be, doksana taktı!", CWarm, StoryLineSecs);
            }
            yield return Talk(Nomi, "Kaan, çocuklar bize 'abi' dedi.");
            yield return Talk(Kaan, "Genelde 'silahı yere bırak' derler. Bu daha güzelmiş.");
        }
        IEnumerator MacFilm(Vector3 p, List<StoryActor> k)
        {
            Me.At(Land(p + new Vector3(0f, 0f, -0.6f), 4f), 0f); Mate.At(Land(p + new Vector3(1.4f, 0f, -0.9f), 4f), 350f); Wide(p, 0f, 6f, 2.2f);
            yield return Lines(k[1], "Ben de oynuyorum! Geçen sefer üç gol attım!", k[2], "Attı ama kendi kalemize attı.", Kaan, "Kuralları hatırlat bakayım.", k[0], "Kural yok abi. Yere düşen kalkar, ağlayan dondurma alır.", Nomi, "Hayatımda duyduğum en adil kanun.");
        }

        // ================================================================ Kumpir Tezgâhı
        IEnumerator Kumpir()
        {
            Vector3 p = Open(OrtakoyMap.SpawnPoint + new Vector3(-6f, 0f, 4f), 2.8f); G.DayNight.SetTime(17f); StoryActor s = Sevim(Land(p + new Vector3(-0.3f, 0f, 1.6f)), 180f); Stall(p);
            yield return Reach(p + new Vector3(0f, 0f, -2.6f), 4.5f, "Meydandaki kumpir tezgâhına git", "KUMPİR"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(KumpirFilm(p, s));
            string[] order = { "Bana kaşar, mısır, bir de zeytin. Turşu koyma, mideme dokunuyor.", "Sosisli, bol ketçaplı! Sebze istemiyorum, annem duymasın.", "Her şeyden koy evladım. Ama her şeyden. Acı hariç.", "Sadece tereyağı ve kaşar. Sadelik güzelliktir.", "En acısından! Dayanırım ben!" };
            string[][] opt = { new[] { "Kaşar + mısır + zeytin", "Kaşar + turşu + mısır", "Sosis + ketçap" }, new[] { "Sosis + bol ketçap", "Sosis + brokoli", "Zeytin + mısır" }, new[] { "Hepsi, acı yok", "Hepsi + acı biber", "Tereyağı + kaşar" }, new[] { "Tereyağı + kaşar", "Tereyağı + kaşar + rus salatası", "Hepsi" }, new[] { "Acı biber + acı sos", "Kaşar + mısır", "Tatlı sos" } };
            string[] ok = { "Tam istediğim gibi, eline sağlık!", "Efsane! Anneme söyleme!", "Bu kumpir değil, düğün sofrası!", "Sade, güzel. Aferin.", "Vay... YANIYORUM... çok güzel!" }; int good = 0; StoryActor last = null;
            for (int i = 0; i < 5; i++)
            {
                if (last != null) last.Go(p + new Vector3(14f, 0f, -6f), 2f);
                StoryActor c = i == 1 ? Child("Çocuk", p + new Vector3(-9f, 0f, -5f), 60f, 77) : i == 2 ? Teyze("Teyze", p + new Vector3(-9f, 0f, -5f), 60f, 45) : Person("Müşteri", p + new Vector3(-9f, 0f, -5f), 60f); c.At(Land(c.Pos), 60f);
                Text("Müşterilere istedikleri kumpiri hazırla", i + " / 5"); c.Go(Land(p + new Vector3(0.3f, 0f, -2f)), 2.6f); float t0 = Time.time; while (!c.Arrived && Time.time - t0 < 6f) yield return null; c.Warp(); c.Turn(p);
                int right = (i * 2 + 1) % 3, pick = -1; string[] sh = new string[3]; sh[right] = opt[i][0]; sh[(right + 1) % 3] = opt[i][1]; sh[(right + 2) % 3] = opt[i][2];
                yield return Choice("KUMPİR TEZGÂHI", "<size=26>" + order[i] + "</size>", sh, k => pick = k); if (auto) pick = right;
                if (pick == right) { good++; G.AddMoney(60f); c.Play("cheer"); Subtitles.Say(c.name, ok[i], CWarm, StoryLineSecs); } else { c.Play("shake_head"); Subtitles.Say(c.name, "Ben bunu istememiştim ki... Neyse, yerim.", CWarm, StoryLineSecs); }
                last = c; yield return 2.4f;
            }
            if (good < 3) throw new StoryFail("Çok fazla sipariş karıştı. En az üç doğru kumpir lazım.");
            yield return Talk(s, good == 5 ? "Beşte beş! Sizi yanıma ortak alırım vallahi." : "Elinize sağlık. Biraz karıştırdınız ama gülümsediniz ya, o yeter.");
            yield return Talk(Nomi, "Ortak lafını duyunca tüylerim diken diken oluyor hâlâ.");
        }
        void Stall(Vector3 p)
        {
            Box(p + Vector3.up * 0.5f, new Vector3(3.4f, 1f, 1f), new Color(0.85f, 0.2f, 0.15f)); Box(p + Vector3.up * 1.03f, new Vector3(3.5f, 0.08f, 1.1f), new Color(0.9f, 0.9f, 0.92f));
            for (int s = -1; s <= 1; s += 2) Box(p + new Vector3(s * 1.65f, 1.6f, 0.45f), new Vector3(0.08f, 1.6f, 0.08f), new Color(0.8f, 0.8f, 0.82f)); for (int i = 0; i < 6; i++) Box(p + new Vector3(-1.5f + i * 0.6f, 2.45f, 0f), new Vector3(0.6f, 0.1f, 1.8f), i % 2 == 0 ? new Color(0.9f, 0.15f, 0.12f) : Color.white, 0f, false);
            Color[] c = { new Color(1f, 0.85f, 0.2f), new Color(0.2f, 0.5f, 0.15f), new Color(0.85f, 0.15f, 0.1f), new Color(0.95f, 0.92f, 0.8f), new Color(0.1f, 0.1f, 0.12f) }; for (int i = 0; i < 5; i++) Box(p + new Vector3(-1.3f + i * 0.62f, 1.12f, 0f), new Vector3(0.45f, 0.1f, 0.6f), c[i], 0f, false);
        }
        IEnumerator KumpirFilm(Vector3 p, StoryActor s)
        {
            Me.At(Land(p + new Vector3(0.3f, 0f, -2.2f)), 0f); Mate.At(Land(p + new Vector3(1.6f, 0f, -2.3f)), 340f); Wide(p, 0f, 6f, 2.1f);
            yield return Lines(s, "Ah, geldiniz! Kızımın düğün provası var, iki saat tezgâha bakar mısınız?", Kaan, "Ben araba tamir ederim, kumpir bilmem.", s, "Patates, yağ, malzeme. Müşteriyi dinle, ne istiyorsa onu koy.", Nomi, "Dinlemek zor kısım. Kaan dinlemez.", Kaan, "Efendim?");
        }

        // ================================================================ Denizden Gelen
        IEnumerator Aglar()
        {
            Vector3 q = O(PierHead.x, PierHead.z); G.DayNight.SetTime(5.9f); StoryActor t = Temel(Land(q), 150f);
            yield return Reach(q, 5f, "Balıkçı Temel ile iskelede buluş", "İSKELE"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(AgFilm(q, t)); OrtakoyMap.I.OpenSea(true);
            Vehicle b = Car("boat", W(346f, -448f), 170f, new Color(0.15f, 0.4f, 0.7f)); Pl.ForceExitVehicle(); Pl.EnterVehicle(b); yield return null; Mate.Ride(b, new Vector3(0.7f, 0.95f, -0.7f)); Mate.autoLeave = false; t.Ride(b, new Vector3(-0.7f, 0.95f, -1.9f)); MustLive(b, "Tekne battı.");
            Chat(t, "Ağır ağır evladım! Balık motor sesinden ürker.", Nomi, "Şu sessizliğe bak...", t, "Kırk sene oldu, her sabah ilk defa görüyorum gibi.", Kaan, "Temel abi, hiç başka iş düşündün mü?", t, "Düşündüm. Sonra güneş doğdu, vazgeçtim.");
            Vector3[] net = { W(430f, -500f), W(520f, -520f), W(600f, -480f), W(500f, -600f) };
            for (int i = 0; i < net.Length; i++)
            {
                for (int k = 0; k < 5; k++) Box(net[i] + new Vector3(k * 1.4f - 2.8f, -0.1f, Mathf.Sin(k) * 1.2f), Vector3.one * 0.4f, new Color(1f, 0.45f, 0.1f), 20f * k, false);
                yield return Reach(net[i], 11f, "Şamandıralara git", "AĞ " + (i + 1)); float pull = 0f;
                while (pull < 1f)
                {
                    G.Hud.SetPrompt("[E]  basılı tut: ağı çek   %" + Mathf.RoundToInt(pull * 100f)); b.rb.linearVelocity *= 0.95f;
                    if (GInput.GetKey(KeyCode.E) || auto) pull += Time.deltaTime / 2.6f; else pull = Mathf.Max(0f, pull - Time.deltaTime * 0.3f);
                    if (FlatDist(At, net[i]) > 20f) { G.Hud.SetPrompt(""); yield return Reach(net[i], 11f, "Ağa geri dön", "AĞ " + (i + 1)); }
                    yield return null;
                }
                G.Hud.SetPrompt(""); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.8f);
                if (!auto) Subtitles.Say("Balıkçı Temel", i == 0 ? "Lüfer! Hem de iri iri. Bereketli geldiniz!" : i == 1 ? "Palamut. Nermin'e ayıralım, sever." : i == 2 ? "Bir ayakkabı. Tek. Denizin şakası." : "Bu ağır... Balık değil bu. Sandık!", CWarm, StoryLineSecs);
            }
            yield return Scene(SandikFilm(b, t));
            yield return Reach(W(346f, -448f), 18f, "İskeleye dön", "İSKELE"); MustLive(null, ""); Mate.autoLeave = true; Pl.ForceExitVehicle(); t.Unride();
            Pl.Teleport(Land(O(PierHead.x, PierHead.z)), 330f); OrtakoyMap.I.OpenSea(false); Mate.Follow();
            yield return Talk(Kaan, "Damga aynı damga Nomi. Limandaki defterin kapağındaki K. Karan buraya mal geçiriyor.");
            yield return Talk(Nomi, "Dünyanın öbür ucu dedi... Dünyanın öbür ucu burasıymış.");
        }
        IEnumerator AgFilm(Vector3 q, StoryActor t)
        {
            Vector3 f = Land(q - Fwd(150f) * 1.8f); Me.At(f, 150f); Mate.At(Land(f + Right(150f) * 1.3f), 140f); t.At(Land(q), 330f); Wide(f, 150f, 5f, 1.9f);
            yield return Lines(t, "Uyku mu tatlı, deniz mi? Deniz diyen geldi!", Nomi, "Saat altı bile değil. Biz bu saatte yeni yatardık.", t, "Vardiyalı mı çalışıyordunuz?", Kaan, "Gece mesaisi.", t, "Dört ağım var, kollar eskisi gibi değil. Dümen sende delikanlı, ağlar senin, kahvaltı benden.");
        }
        IEnumerator SandikFilm(Vehicle b, StoryActor t)
        {
            Vector3 c = b.transform.position + b.transform.forward * 1.9f + Vector3.up * 1f; GameObject s = Box(c, new Vector3(0.8f, 0.6f, 0.6f), new Color(0.3f, 0.22f, 0.15f), b.transform.eulerAngles.y, false), k = Box(c + Vector3.up * 0.32f, new Vector3(0.3f, 0.03f, 0.3f), new Color(0.7f, 0.1f, 0.1f), b.transform.eulerAngles.y + 45f, false, true); s.transform.SetParent(b.transform, true); k.transform.SetParent(b.transform, true); b.rb.linearVelocity = Vector3.zero;
            StartCoroutine(AtHelm(b, 0.95f)); StoryCam.Set(() => b.transform.TransformPoint(new Vector3(4.4f, 3.1f, 0.9f)), () => b.transform.TransformPoint(new Vector3(0f, 1.5f, -0.5f)), 48f, 0.8f);
            yield return 1f;
            yield return Say(t, "~Kilitli. Üstünde bir damga var: K. Geceleri ışıksız tekneler geçiyor buradan. Kimse sormuyor.");
            yield return Say(Nomi, "~Kaan...");
            yield return Say(Kaan, "~Gördüm.");
            yield return Say(t, "~Siz ikiniz hayalet görmüş gibisiniz.");
            yield return Say(Nomi, "~Eski bir tanıdığın imzası abi. Bunu suya geri atalım. Kimse görmesin.");
        }

        // ================================================================ Boğaz Turu
        static List<Vector3> SeaGates { get { return new List<Vector3> { W(390f, -478f), W(470f, -500f), W(560f, -480f), W(650f, -500f), W(720f, -560f), W(650f, -640f), W(540f, -610f), W(450f, -660f), W(380f, -590f), W(400f, -500f) }; } }
        IEnumerator BogazTuru()
        {
            Vector3 q = O(PierHead.x, PierHead.z); G.DayNight.SetTime(14f); StoryActor e = Person("Ece", Land(q), 150f, null, new Color(1f, 0.6f, 0.75f));
            Chat(Kaan, "Aklını dağıtman lazım. Bugün Karan yok, sandık yok.", Nomi, "Nasıl dağıtacakmışım?", Kaan, "İskelede yarış varmış. Su motoru.", Nomi, "...Kaçıncı olana ne veriyorlar?");
            yield return Reach(q, 5f, "İskeleye git", "YARIŞ"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(TurFilm(q, e)); OrtakoyMap.I.OpenSea(true); Mate.Free(); Mate.At(Land(O(PierHead.x + 2f, PierHead.z + 2f)), 150f);
            yield return Race(SeaGates, "jetski", new[] { "jetski", "jetski", "jetski" }, new[] { "Ece", "Can", "Mert" }, 17f, 2, 15f);
            Pl.ForceExitVehicle(); Pl.Teleport(Land(O(PierHead.x, PierHead.z)), 330f); OrtakoyMap.I.OpenSea(false); Mate.Follow();
            yield return Talk(e, "Siz bunu ilk defa yapmıyorsunuz. Nerede öğrendiniz?");
            yield return Talk(Nomi, "Köpek balıklarından.");
        }
        IEnumerator TurFilm(Vector3 q, StoryActor e)
        {
            Vector3 f = Land(q - Fwd(150f) * 1.8f); Me.At(f, 150f); Mate.At(Land(f + Right(150f) * 1.3f), 140f); e.At(Land(q), 330f); Wide(f, 150f, 5f, 1.9f);
            yield return Lines(e, "Boğaz Kupası! Kural basit: şamandıraları sırayla geç, vapurlara çarpma.", Nomi, "Mayın var mı?", e, "Ne?", Nomi, "Hiç. Şakaydı.", Kaan, "Arkandan ateş eden de olmayacak. Sıkılırsın belki.");
        }

        // ================================================================ Gölge
        IEnumerator Golge()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(18.6f);
            yield return Reach(f, 6f, "İşten çıkış saati: kasaba git", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor h = Hasan(f + Fwd(yaw) * 0.2f, yaw + 180f);
            yield return Talk(h, "Evlat, bugün takım elbiseli bir adam sizin resminizi gösterdi bana. Tanımam dedim.");
            float y; Vector3 k = Kerb(f + Right(yaw) * 10f, out y); List<Vector3> way = Streets(k, Yer(ShopKind.Market, 5).entrance); if (Length(way) < 300f) way.AddRange(Streets(way[way.Count - 1], O(90f, 60f)));
            Vehicle t = Car("luxury", Land(way[Mathf.Min(6, way.Count - 1)]) + Vector3.up * 0.5f, YawTo(way[6], way[8]), new Color(0.05f, 0.05f, 0.06f)); t.claimed = false; StoryRunner r = StoryRunner.Create(t, way, 9f); r.stop = true;
            Vehicle mine = Car("sedan", k, YawTo(way[0], way[3]), new Color(0.75f, 0.7f, 0.6f));
            yield return Talk(Nomi, "Siyah araba. Köşede. Bizi izliyor.");
            yield return GetIn(mine, "Hasan Usta'nın arabasına bin"); r.stop = false;
            Chat(Kaan, "Çok yaklaşma. Plakası yabancı.", Nomi, "Karan'ın adamı mı?", Kaan, "Birazdan öğreneceğiz.", Nomi, "Midem bulanıyor. Tam alışmıştım buraya.");
            yield return Tail(r, "Siyah arabayı fark ettirmeden takip et", 14f, 85f);
            yield return Scene(GolgeFilm(t)); Mate.Follow();
        }
        IEnumerator GolgeFilm(Vehicle t)
        {
            Vector3 p = Land(t.transform.position + t.transform.right * 3f, 3f); float y = t.transform.eulerAngles.y; StoryActor a = Person("Karan'ın adamı", p, y, Suit(new Color(0.8f, 0.6f, 0.48f), new Color(0.08f, 0.08f, 0.1f), Color.black, 0, false, true), CFoe); a.Clip("phone_talk");
            StoryCam.Move(p + Fwd(y) * 4f + Vector3.up * 1.6f + Right(y) * 1.5f, p + Fwd(y) * 2.6f + Vector3.up * 1.6f + Right(y) * 0.8f, () => a.Head, 5f, 42f, 0.8f);
            yield return 0.8f;
            yield return Say(a, "~Evet patron, onlar. Kasapta çalışıyorlar. Vallahi kasapta. Önlük bile takmışlar.");
            yield return Say(a, "~Anlaşıldı. Önce mahalleyi korkutalım, kendileri gelirler.");
            yield return Say(a, "~Defter mi? Defter evde olmalı. Bulursak vapurla yollarım.");
            StoryCam.Set(() => Me.Pos + Me.T.forward * 2f + Vector3.up * 1.6f, () => Me.Head, 40f, 0.8f);
            yield return Say(Me, "~Mahalleyi korkutacaklarmış.");
            yield return Say(Me, "~Bizim mahalleyi.");
        }

        // ================================================================ Haraç
        IEnumerator Harac()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(16.4f);
            Chat(Kaan, "Silah yok Nomi. Burada silah yok.", Nomi, "Onlar getirirse?", Kaan, "Yine yok. Bu sokakta kurşun sesi duyulmayacak.");
            yield return Reach(f, 9f, "Hasan Usta'nın dükkânında kavga var, koş!", "KASAP"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Pl.Combat.Equip("fist"); StoryActor h = Hasan(f + Fwd(yaw) * 0.3f, yaw + 180f); h.Clip("cower");
            yield return Scene(HaracFilm(f, yaw, h)); Mate.Follow(); Pl.Combat.Equip("fist");
            for (int w = 0; w < 2; w++)
            {
                for (int i = 0; i < 3 + w; i++) { StoryFoe q = Foe(Land(f - Fwd(yaw) * (4f + i % 2 * 1.5f) + Right(yaw) * (i * 1.7f - 2.5f), 3f), false, "fist", 60f + w * 10f); q.damage = 6f; }
                if (!auto) Subtitles.Say(w == 0 ? "Kabadayı" : "Nomi", w == 0 ? "Bunlar mı koruyacak sizi? İki kasap çırağı!" : "Arkadaşları da geldi! Sırt sırta Kaan!", w == 0 ? CFoe : CNomi, StoryLineSecs);
                yield return KillAll("Yumruklarınla mahalleyi koru"); foes.Clear(); yield return 1f;
            }
            h.Clip(null); h.Turn(At);
            yield return Talk(h, "Evladım eliniz kanıyor. Gelin içeri, sarayım. Nereden öğrendiniz böyle dövüşmeyi?");
            yield return Talk(Kaan, "Usta... sana bir şey anlatmamız lazım. Biz nakliyatçı değildik.");
            yield return Talk(h, "Biliyorum oğlum. O elle et mi taşınır? Ama bugün kimi taşıdığını da gördüm: koca mahalleyi.", 0.8f);
        }
        IEnumerator HaracFilm(Vector3 f, float yaw, StoryActor h)
        {
            StoryActor k = Person("Kabadayı", Land(f - Fwd(yaw) * 2f), yaw, null, CFoe); Me.At(Land(f - Fwd(yaw) * 5f), yaw); Mate.At(Land(f - Fwd(yaw) * 5f + Right(yaw) * 1.4f), yaw); Wide(f - Fwd(yaw) * 2.5f, yaw, 6f, 2f);
            yield return Lines(k, "Bundan sonra her ay ödeyeceksin ihtiyar. Yoksa dükkânın camı da kırılır, kemiğin de.", h, "Otuz beş senedir kimseye haraç vermedim. Bugün mü vereceğim?", Kaan, "Çek elini ustadan.", k, "Oo, çıraklar geldi! Karan Bey'in selamı var size.", Nomi, "Selamı aldık. Şimdi iadesini götür.");
            actors.Remove(k); k.Remove();
        }

        // ================================================================ Eski Defter
        IEnumerator Defter()
        {
            ShopInstance s = Kasapci; Vector3 f = Front(s); float yaw = FrontYaw(s); G.DayNight.SetTime(2.3f);
            yield return Talk(Nomi, "Kaan! Uyan! Duman kokusu... Dükkân yanıyor!");
            List<StoryFlame> fire = new List<StoryFlame>(); for (int i = 0; i < 6; i++) fire.Add(Keep(StoryFlame.Create(Land(f + Right(yaw) * (i * 1.8f - 4.5f) + Fwd(yaw) * (i % 2 * 0.6f), 3f), transform)));
            yield return Reach(f - Fwd(yaw) * 5f, 8f, "Koş! Kasap yanıyor", "YANGIN"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor r = Riza(Land(f - Fwd(yaw) * 6f + Right(yaw) * 3f), yaw), n = Nermin(Land(f - Fwd(yaw) * 6.5f + Right(yaw) * 4.6f), yaw); n.Clip("cower");
            yield return Talk(n, "Hasan içeride! Defterleri kurtaracağım diye girdi!", 0f);
            Vector3 well = Land(f - Fwd(yaw) * 7f - Right(yaw) * 5f, 3f); Box(well + Vector3.up * 0.5f, new Vector3(1.2f, 1f, 1.2f), new Color(0.2f, 0.45f, 0.75f)); Box(well + Vector3.up * 1.02f, new Vector3(1f, 0.05f, 1f), new Color(0.4f, 0.75f, 0.95f), 0f, false, true);
            Limit(150f);
            for (int i = 0; i < fire.Count; i += 2)
            {
                yield return Use(well - Fwd(yaw) * 0.9f, "[E]  Kovayı doldur", "Yangını söndür  (" + i / 2 + " / 3): kovayı doldur", 0.5f, 2.6f, "SU"); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 0.7f);
                yield return Use(Land(fire[i].transform.position - Fwd(yaw) * 1.9f), "[E]  Suyu dök", "Suyu ateşe dök", 0f, 2.6f, "ATEŞ"); for (int k = i; k < i + 2; k++) fire[k].size = 0f; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Splash, 1f);
            }
            yield return Use(Land(f, 2.5f), "[E]  basılı tut: kapıyı zorla", "Kapıyı aç, Hasan Usta'yı çıkar!", 2.2f, 2.8f, "KAPI"); NoLimit();
            yield return Scene(DefterFilm(f, yaw, r, n)); Mate.Follow();
        }
        IEnumerator DefterFilm(Vector3 f, float yaw, StoryActor r, StoryActor n)
        {
            StoryActor h = Hasan(Land(f - Fwd(yaw) * 3f), yaw + 180f), s = Selma(Land(f - Fwd(yaw) * 9f), yaw); h.Clip("cower"); Me.At(Land(f - Fwd(yaw) * 4.6f), yaw); Mate.At(Land(f - Fwd(yaw) * 4.4f + Right(yaw) * 1.4f), yaw - 15f); Wide(f - Fwd(yaw) * 3f, yaw, 6f, 2.1f);
            yield return Lines(h, "İyiyim... öhö... iyiyim. Veresiye defteri kurtuldu. Yarısının borcunu sildim zaten.", Nomi, "Bir defter için ölüyordun usta!", h, "Defter değil o. İçinde bütün mahallenin adı yazar.");
            s.Go(Land(f - Fwd(yaw) * 6.2f + Right(yaw) * 0.6f), 2f); yield return 1.6f; Me.Turn(s.Pos); Mate.Turn(s.Pos);
            yield return Lines(s, "Komiser Selma. Yangın kundaklama. Bir de şu var: Los Angeles polisinden iki kişilik bir fotoğraf.", Kaan, "...Bizi mi alacaksınız?", s, "Üç aydır sizi izliyorum. Et dağıtıyorsunuz, çiçek dikiyorsunuz, çocuklarla top oynuyorsunuz. Raporuma ne yazacağımı bilemedim.",
                Nomi, "Karan'ın kara defteri bizde. Bütün isimler, bütün paralar. Onu size versek?", s, "Defter yetmez. Karan'ın kendisi lazım. Kendi ağzıyla, kendi ayağıyla.", Kaan, "Gelir. Bizim için gelir. Yem biz oluruz.", s, "O zaman son bir hesabınız kaldı.");
        }

        // ================================================================ Son Hesap
        static Vector3 Square { get { return Land(OrtakoyMap.SpawnPoint, 3f); } }
        IEnumerator Hesap()
        {
            G.DayNight.SetTime(23f); Vector3 p = Square;
            Chat(Nomi, "Mahalle uyuyor. Selma Sarıyer'den ekip getirdi, sokaklar tutuldu.", Kaan, "Karan'a mesaj attım: 'Defter meydanda. Yalnız gel.'", Nomi, "Yalnız gelmeyecek.", Kaan, "Biz de yalnız değiliz.");
            yield return Reach(p, 6f, "Meydana in, Karan'ı bekle", "MEYDAN"); if (G.InVehicle) yield return GetOut("Arabadan in");
            Pl.Combat.Equip("fist");
            yield return Scene(HesapFilm(p)); Mate.Follow(); Pl.Combat.Equip("fist");
            for (int w = 0; w < 2; w++)
            {
                for (int i = 0; i < 4 + w; i++) { StoryFoe q = Foe(Land(p + new Vector3(-9f - i % 2 * 2f, 0f, 1f + i * 1.8f), 3f), false, "fist", 70f); q.damage = 6f; }
                yield return KillAll("Karan'ın adamlarını yumrukla durdur"); foes.Clear(); G.HealPlayer(40);
                if (!auto && w == 0) Subtitles.Say("Hasan Usta", "Bizim çocuklara dokunan karşısında mahalleyi bulur! Oklavayı getir Nermin!", CWarm, StoryLineSecs);
                if (w == 0) { Riza(Land(p + new Vector3(5f, 0f, 6f), 3f), 250f).Prop("bat").Clip("angry_shout"); Hasan(Land(p + new Vector3(6f, 0f, 7.4f), 3f), 250f).Clip("angry_shout"); Nermin(Land(p + new Vector3(7f, 0f, 5.6f), 3f), 250f).Clip("angry_shout"); }
            }
            // the boss runs
            float y; Vector3 k = Kerb(p + new Vector3(-30f, 0f, 30f), out y); List<Vector3> way = Streets(k, O(90f, 60f)); way.AddRange(Streets(way[way.Count - 1], O(300f, -60f)));
            Vehicle b = Car("luxury", Land(way[4]) + Vector3.up * 0.5f, YawTo(way[4], way[7]), new Color(0.3f, 0.03f, 0.05f)); b.claimed = false; b.maxHealth = b.health = 420f; StoryRunner r = StoryRunner.Create(b, way, 14f); r.loop = true; r.stop = true;
            Vehicle m = Car("sport", k, YawTo(way[0], way[3]), new Color(0.9f, 0.9f, 0.9f));
            yield return Talk(Nomi, "Kaçıyor! Karan kaçıyor! Selma'nın arabasını al!", 0f);
            yield return GetIn(m, "Selma'nın verdiği arabaya bin"); r.stop = false; MustLive(m, "Araba parçalandı.");
            Text("Karan'ın arabasına çarp, durdur"); float autoAt = Time.time + 5f, lost = 0f, hit = 0f;
            Chat(Kaan, "Bir banka, bir liman, bir okyanus geçtik bu adam yüzünden.", Nomi, "Bugün bitiyor. Yandan vur!");
            while (b != null && b.health > 200f)
            {
                goalPos = b.transform.position; if (!goalOn) Goal(goalPos, "KARAN", false); else marker.SetPosition(goalPos);
                float d = FlatDist(At, goalPos); lost = d > 170f ? lost + Time.deltaTime : 0f; if (lost > 12f && !auto) throw new StoryFail("Karan kaçtı.");
                r.speed = d > 60f ? 11f : 15.5f; progress = "Kaçış arabası %" + Mathf.RoundToInt(Mathf.Clamp01((b.health - 200f) / 220f) * 100f); ShowGoal();
                if (d < 5.2f && m.SpeedKmh > 25f && Time.time > hit) { hit = Time.time + 1.2f; b.health -= 45f; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, goalPos, 0.9f); if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.3f); }
                if (auto && Time.time > autoAt) b.health = 100f;
                yield return null;
            }
            if (b == null) throw new StoryFail("Karan'ın arabası havaya uçtu. Canlı lazımdı.");
            r.stop = true; b.health = b.maxHealth = 999f; HideGoal(); MustLive(null, ""); yield return 1.2f;
            yield return Scene(TutukFilm(b)); Mate.Follow();
        }
        IEnumerator HesapFilm(Vector3 p)
        {
            StoryActor k = Person("Viktor Karan", Land(p + new Vector3(-12f, 0f, 2f), 3f), 100f, KaranLook, CFoe), a = Person("Adam", Land(p + new Vector3(-13f, 0f, 4f), 3f), 100f, null, CFoe), b = Person("Adam", Land(p + new Vector3(-13.5f, 0f, 0.4f), 3f), 100f, null, CFoe);
            Kaan.At(p, 280f); Nomi.At(Land(p + new Vector3(0.4f, 0f, 1.5f)), 270f); Nomi.Prop("paket");
            StoryCam.Move(p + new Vector3(6f, 2.4f, -4f), p + new Vector3(4f, 1.9f, -2.6f), () => k.Head, 6f, 48f, 0.9f); k.Go(Land(p + new Vector3(-4f, 0f, 1f), 3f), 1.7f); a.Go(Land(p + new Vector3(-6f, 0f, 3f), 3f), 1.7f); b.Go(Land(p + new Vector3(-6.4f, 0f, -0.8f), 3f), 1.7f); yield return 4f; k.Warp(); a.Warp(); b.Warp();
            yield return Lines(k, "Los Angeles'ın en aranan ikilisi. Ve kokunuz... kıyma mı o?", Kaan, "Dana. Yüzde on beş yağlı.", k, "Size öbür ucuna gelirim demiştim. Defteri verin, hızlı bitsin.", Nomi, "Defterde ne var ki bu kadar? Söyle de bilelim, taşıyan biziz.",
                k, "Yirmi yıl var! Limanlar, yargıçlar, o bankanın müdürü! Banka benim, kasanız zaten benim paramdı. Hepsini ben yazdım, kendi elimle!", Kaan, "Duydunuz mu komiserim?", k, "...Ne?", Nomi, "Paketin içinde telefon var Viktor. Defter iki gündür Selma Komiser'de.", k, "ALIN ŞUNLARI!");
            foreach (StoryActor q in new[] { k, a, b }) { actors.Remove(q); q.Remove(); }
        }
        IEnumerator TutukFilm(Vehicle b)
        {
            Vector3 c = Land(b.transform.position + b.transform.right * 3.2f, 3f); float y = b.transform.eulerAngles.y + 90f; StoryActor k = Person("Viktor Karan", c, y, KaranLook, CFoe), s = Selma(Land(c - Right(y) * 1.4f, 3f), y + 60f); k.Clip("hands_up");
            Pl.ForceExitVehicle(); Pl.SetScripted(true); Kaan.At(Land(c + Fwd(y) * 2.6f, 3f), y + 180f); Nomi.At(Land(c + Fwd(y) * 2.5f + Right(y) * 1.4f, 3f), y + 190f); Wide(c + Fwd(y) * 1.4f, y + 180f, 5.5f, 2.1f);
            yield return Lines(s, "Viktor Karan, tutuklusun. İtirafın için teşekkürler, ses kalitesi harikaydı.", k, "Bu ikisi de suçlu! Onları da alın! Bankaları soydular!", s, "Hangi ikisi? Ben burada bir kasap çırağı ile bir çiçekçi görüyorum.", k, "Dünyanın her yerinde fotoğrafınız var! Yan yana durduğunuz sürece sizi bulacaklar!");
            actors.Remove(k); k.Remove(); yield return 0.8f;
            yield return Lines(s, "Pis adam ama son lafı doğru. Aranan bir kişi değil: bir ikili. Hep beraber, hep yan yana iki kişi.", Nomi, "Ne demek istiyorsunuz?", s, "Bu dosyayı bir kere kapatırım. Ama yan yana kaldıkça biri yine gelir. Ayrı ayrı... kimsesiniz. Tertemiz, sıradan iki insan.", Kaan, "...", s, "Düşünün. Acelesi yok. Ama çok da geciktirmeyin.");
            yield return 1f;
        }

        // ================================================================ Son Akşam Yemeği
        IEnumerator Yemek()
        {
            Sky(); G.DayNight.SetTime(17.6f); Vector3 p = Open(Square + new Vector3(0f, 0f, 6f), 5.2f);
            Chat(Nomi, "Üç gündür konuşmuyorsun.", Kaan, "Konuşuyorum ya.", Nomi, "'Kıyma bitti' konuşmak sayılmaz.", Kaan, "...Mahalle bu akşam sofra kuruyor. Bizim için. Yardım edelim.");
            string[] t = { "Ekmekler sıcak, al götür!", "Çiçeksiz sofra olmaz yavrum, al bunları.", "Lüferler ızgaraya hazır!", "Kumpirler benden, malzemesi bol!" };
            ShopInstance a = Yer(ShopKind.Bakery), c = Yer(ShopKind.Florist); Vector3 q = O(PierHead.x, PierHead.z); List<Vector3> at = new List<Vector3> { Front(a), Front(c), Land(q), Land(Square + new Vector3(8f, 0f, 6f), 3f) };
            StoryActor[] who = { Riza(at[0], 0f), Nermin(at[1], 0f), Temel(at[2], 0f), Sevim(at[3], 0f) };
            yield return UseAll(at, "[E]  Sofra için al", "Komşulardan sofra malzemelerini topla", 0f, i => { who[i].Turn(At); who[i].Play("wave"); if (!auto) Subtitles.Say(who[i].name, t[i], CWarm, StoryLineSecs); }, "KOMŞU", 3.4f);
            yield return Reach(p, 6f, "Meydandaki sofraya git", "SOFRA"); if (G.InVehicle) yield return GetOut("Arabadan in");
            foreach (StoryActor w in who) { actors.Remove(w); w.Remove(); }
            G.DayNight.SetTime(19.4f);
            yield return FadeOut(0.5f); yield return Scene(SofraFilm(Land(p, 3f))); yield return FadeOut(0.5f);
            yield return Scene(SahilFilm()); yield return FadeOut(0.5f); Home.StoryEnter(4); Me.At(Flat(0.2f, 6.4f), 180f); G.DayNight.SetTime(23f); StoryUI.Get.Fade(0f, 0.8f);
        }
        IEnumerator SofraFilm(Vector3 p)
        {
            Box(p + Vector3.up * 0.72f, new Vector3(6f, 0.08f, 1.3f), new Color(0.95f, 0.93f, 0.88f)); for (int i = 0; i < 4; i++) Box(p + new Vector3(i < 2 ? -2.7f : 2.7f, 0.36f, i % 2 == 0 ? -0.5f : 0.5f), new Vector3(0.1f, 0.7f, 0.1f), new Color(0.45f, 0.3f, 0.18f));
            for (int i = 0; i < 7; i++) { Box(p + new Vector3(-2.5f + i * 0.85f, 0.79f, i % 2 == 0 ? -0.25f : 0.25f), new Vector3(0.34f, 0.05f, 0.34f), i % 3 == 0 ? new Color(0.8f, 0.5f, 0.25f) : i % 3 == 1 ? new Color(0.3f, 0.6f, 0.25f) : new Color(0.9f, 0.9f, 0.95f), i * 20f, false); Box(p + new Vector3(-2.2f + i * 0.8f, 2.7f, 0f), Vector3.one * 0.14f, new Color(1f, 0.8f, 0.4f), 0f, false, true); }
            StoryActor[] l = { Hasan(p + new Vector3(-2.2f, 0f, 1.2f), 180f), Nermin(p + new Vector3(-0.8f, 0f, 1.2f), 180f), Riza(p + new Vector3(0.8f, 0f, 1.2f), 180f), Temel(p + new Vector3(2.2f, 0f, 1.2f), 180f), Sevim(p + new Vector3(-3.6f, 0f, 0f), 90f), Child("Emir", p + new Vector3(3.5f, 0f, 0f), 270f, 4) };
            foreach (StoryActor a in l) a.Clip("sit_relax").Sit(true); Kaan.At(p + new Vector3(-0.7f, 0f, -1.2f), 0f); Nomi.At(p + new Vector3(0.7f, 0f, -1.2f), 0f); Kaan.Clip("sit_relax").Sit(true); Nomi.Clip("sit_relax").Sit(true);
            foreach (StoryActor a in l) Box(a.Pos + Vector3.up * 0.22f, new Vector3(0.45f, 0.44f, 0.45f), new Color(0.5f, 0.34f, 0.2f), 0f, false); foreach (StoryActor a in new[] { Kaan, Nomi }) Box(a.Pos + Vector3.up * 0.22f, new Vector3(0.45f, 0.44f, 0.45f), new Color(0.5f, 0.34f, 0.2f), 0f, false);
            StoryCam.Move(p + new Vector3(-6f, 3f, -5f), p + new Vector3(-3.4f, 2.1f, -4f), () => p + Vector3.up * 1.1f, 9f, 50f, 0.5f); FadeIn();
            yield return 2.4f;
            yield return Say(l[0], "~Bu sofra iki kişi için. Dükkânı da, mahalleyi de sırtladılar.");
            yield return Say(l[1], "~Oğlum benim. Çiçeklerim senin elinde başka açıyor.");
            yield return Say(l[5], "~Nomi abi, yarın maç var! On gol atacaksın, söz mü?");
            StoryCam.Set(() => Nomi.Pos + new Vector3(0.8f, 1.45f, 1.45f), () => Nomi.Head, 38f, 0.4f);
            yield return Say(Nomi, "~...Söz Emir. Bir gün, söz.");
            yield return Say(l[2], "İlk geldiklerinde bembeyazdılar. Bir simit verdim, gözleri doldu.", Nomi);
            yield return Say(l[3], "Hadi yiyin, lüfer soğumaz ama utanır!", Kaan);
            StoryCam.Set(() => Kaan.Pos + new Vector3(-0.8f, 1.45f, 1.45f), () => Kaan.Head, 38f, 0.4f); yield return 2.2f;
        }
        IEnumerator SahilFilm()
        {
            Sky(); Vector3 p = Square + new Vector3(4f, 0f, -3f); p = Land(p, 3f); G.DayNight.SetTime(19.9f); Kaan.At(p, 140f); Nomi.At(Land(p + Right(140f) * 1.5f), 140f);
            StoryCam.Move(p - Fwd(140f) * 6f + Vector3.up * 2f, p - Fwd(140f) * 4.2f + Vector3.up * 1.7f, () => p + Fwd(140f) * 6f + Vector3.up * 1.3f, 8f, 46f, 0.4f); FadeIn(1f); yield return 2.4f;
            yield return Say(Kaan, "~Çok suç işledik Nomi.");
            yield return Say(Nomi, "~Biliyorum.");
            yield return Say(Kaan, "~Bankalar, arabalar, insanların korktuğu günler... Burada bir yıl et taşıdım, hâlâ geceleri siren duyuyorum.");
            yield return Say(Nomi, "Ben de. Her takım elbiselide yüreğim duruyor.", Kaan);
            yield return Say(Kaan, "Selma haklı. Biz yan yanayken birer insan değiliz, bir dosyayız. Biri yine gelecek. Bu sefer dükkân değil, Emir'in okulu olacak belki.", Nomi);
            yield return 1f;
            yield return Say(Nomi, "Söyle artık.", Kaan);
            yield return Say(Kaan, "Ayrılalım. Uzun bir süre. Birbirimizi korumak için.", Nomi);
            StoryCam.Set(() => Nomi.Pos + Fwd(140f) * 1.6f - Right(140f) * 0.7f + Vector3.up * 1.6f, () => Nomi.Head, 36f, 0.4f); yield return 2.4f;
            yield return Say(Nomi, "~Ben giderim.");
            yield return Say(Kaan, "Olmaz, ben...", Nomi);
            yield return Say(Nomi, "Sen dedenin şehrini buldun. Ustan var, dükkânın var. Ben hep bir yere varmak istedim ama belki yolu seviyorumdur.", Kaan);
            yield return Say(Kaan, "Nereye?", Nomi);
            yield return Say(Nomi, "Vapur nereye giderse. Duvara bir çizgi çekeceğim, gittiğim her yerde. Takip edersin belki.", Kaan);
            yield return Say(Kaan, "Yarı yarıya demiştik.", Nomi);
            yield return Say(Nomi, "Yarısı sende kalsın. Öbür yarısını getiririm.", Kaan);
            yield return 1.6f;
        }

        // ================================================================ Vapur
        IEnumerator Vapur()
        {
            Sky(); G.DayNight.SetTime(8.2f); Ferry f = Ferry.InOrtakoy; f.StoryHold(true); Mate.Follow(); OrtakoyMap.I.OpenSea(true);
            Chat(Nomi, "Acele etme. Yavaş yürüyelim.", Kaan, "Yavaş yürüyorum zaten.", Nomi, "Köşede Rıza abi simit uzattı, görmedin.", Kaan, "Gördüm. Bakamadım.", Nomi, "Biliyor musun, bankada sana silah doğrulttuğumda...", Kaan, "Evet?", Nomi, "Boştu.", Kaan, "...Benimki de.");
            Vector3 q = Land(O(PierHead.x, PierHead.z));
            yield return Reach(q, 5f, "Nomi ile vapur iskelesine yürü", "VAPUR İSKELESİ", -1);
            yield return Scene(VedaFilm(f)); yield return Krediler();
        }
        void VapurDuzen() { G.DayNight.SetTime(8.2f); CharacterSwitch.StorySet(0); Me.At(Land(O(PierHead.x - 6f, PierHead.z + 12f)), 150f); }
        IEnumerator VedaFilm(Ferry f)
        {
            Sky(); Vector3 a = Land(O(PierEnd.x - 5f, PierEnd.z + 8.5f), 4f); float y = 151f; Transform s = f.transform;
            Kaan.At(a, y); Nomi.At(Land(a + Fwd(y) * 1.6f, 3f), y + 180f);
            StoryCam.Move(a - Fwd(y) * 5f + Right(y) * 2.4f + Vector3.up * 2.2f, a - Fwd(y) * 3.6f + Right(y) * 1.8f + Vector3.up * 1.7f, () => a + Fwd(y) * 1.4f + Vector3.up * 1.4f, 8f, 48f, 0.5f); yield return 2f;
            yield return Say(Kaan, "Dedemin levyesi. Yanında olsun.", Nomi);
            yield return Say(Nomi, "Bunu mu veriyorsun bana? Elmas uçlu matkabım var benim.", Kaan);
            yield return Say(Kaan, "Anahtarsız kapı çıkarsa diye.", Nomi);
            yield return Say(Nomi, "...Kaan. O gün bankaya bir saat geç gitseydim?", Kaan);
            yield return Say(Kaan, "Kasayı açardım, yalnız çıkardım. Ve yakalanırdım.", Nomi);
            yield return Say(Nomi, "Ben de. Hadi. Uzatırsak binemem.", Kaan);
            Nomi.Prop("canta"); Kaan.Play("wave"); yield return 1f; if (AudioManager.I != null && !Skipping) AudioManager.I.PlaySfx2D(Sfx.Horn, 0.8f, 0.42f);
            StoryCam.Set(() => a - Fwd(y) * 1.6f + Right(y) * 0.9f + Vector3.up * 1.75f, () => Nomi.Head, 46f, 0.6f);
            yield return Walk(Nomi, Land(a + Fwd(y) * 6f, 3f), 1.5f);
            yield return FadeOut(0.7f);
            // aboard: at the rail of the bow
            Vector3 bow = Land(s.TransformPoint(new Vector3(1.6f, 9f, 22f)), 0f); Nomi.At(bow, s.eulerAngles.y); Nomi.T.SetParent(s, true); Nomi.NoProp();
            Vector3 home = s.position; Quaternion rot = s.rotation; Vector3 fw = s.forward; float t = 0f, v = 0f; int shot = -1; Vector3 pos = home; float yaw = s.eulerAngles.y;
            FadeIn(1.4f);
            // out of the berth, then a slow turn to the left along the quay, the bow passing in front of him
            while (t < 46f)
            {
                if (Skipping) break;
                float dt = Time.deltaTime; t += dt; v = Mathf.MoveTowards(v, t < 14f ? 3.6f : 4.8f, dt * 0.8f); if (t > 10f && t < 22f) yaw -= dt * 6.4f; Quaternion r = Quaternion.Euler(0f, yaw, 0f); pos += r * Vector3.forward * v * dt; f.StoryMove(pos, r, v / 7f);
                int n = t < 6f ? 0 : t < 13f ? 1 : t < 20f ? 2 : t < 28f ? 3 : t < 35f ? 4 : 5;
                if (n != shot)
                {
                    shot = n; Transform nt = Nomi.T;
                    if (n == 0) StoryCam.Set(() => a - Fwd(y) * 3.4f + Right(y) * 1.4f + Vector3.up * 2f, () => s.position + Vector3.up * 5f, 58f, 0.5f);
                    if (n == 1) { Nomi.Turn(Kaan.Pos); StoryCam.Set(() => nt.position + nt.forward * 2.3f + nt.right * 0.9f + Vector3.up * 1.5f, () => Nomi.Head, 40f, 0.5f); Nomi.Clip("wave"); }
                    if (n == 2) { Kaan.Turn(s.position); Kaan.Clip("wave"); StoryCam.Set(() => a + Fwd(y) * 2.4f + Right(y) * 0.8f + Vector3.up * 1.5f, () => Kaan.Head, 40f, 0.4f); }
                    if (n == 3) { Nomi.Turn(Kaan.Pos); StoryCam.Set(() => nt.position - nt.forward * 2.6f + nt.right * 1.1f + Vector3.up * 2.1f, () => Kaan.Pos + Vector3.up * 2f, 44f, 0.5f); }
                    if (n == 4) { Kaan.Clip(null); StoryCam.Set(() => a - Fwd(y) * 2.2f + Right(y) * 0.5f + Vector3.up * 1.9f, () => s.position + Vector3.up * 4f, 40f, 0.4f); }
                    if (n == 5) StoryCam.Move(a - Fwd(y) * 6f + Vector3.up * 3f, a - Fwd(y) * 24f + Vector3.up * 17f, () => Vector3.Lerp(a, s.position, 0.6f) + Vector3.up * 4f, 12f, 52f, 0.3f);
                    if (n == 1) StoryUI.Get.Sub = "<size=24><color=#" + ColorUtility.ToHtmlStringRGB(CNomi) + ">NOMI</color></size>\nHOŞÇA KAL ORTAK!";
                    else if (n == 2) StoryUI.Get.Sub = "<size=24><color=#" + ColorUtility.ToHtmlStringRGB(CKaan) + ">KAAN</color></size>\nHOŞÇA KAL... ORTAK.";
                    else StoryUI.Get.Sub = "";
                }
                if (n == 1 || n == 3) Nomi.Turn(Kaan.Pos); if (n >= 2) Kaan.Turn(s.position);
                yield return null;
            }
            StoryUI.Get.Sub = ""; yield return FadeOut(1.6f);
            if (Nomi.T != null) Nomi.T.SetParent(null, true); Nomi.Clip(null); Kaan.Clip(null); f.StoryMove(home, rot, 0f); f.StoryHold(false);
        }

        // ---------------------------------------------------------------- the end
        static readonly string[] CreditLines =
        {
            "#WeeK VII", "Kaan ve Nomi'nin hikâyesi", "", "#OYUNCULAR", "Kaan", "Nomi", "", "#LOS ANGELES", "Cemal Usta", "Rıfat Efendi", "Deniz", "Botçu", "Viktor Karan", "", "#ORTAKÖY", "Hasan Usta", "Nermin Teyze", "Fırıncı Rıza", "Balıkçı Temel", "Sevim Abla", "Muhtar Nevzat", "Emir, Zeynep ve Yusuf", "Ece", "Komiser Selma", "",
            "#MEKÂNLAR", "L.A. Merkez Bankası", "Sahil Apartmanı, Daire 5 ve Daire 6", "Karan'ın limanı", "Pasifik, köpek balıkları dahil", "Mecidiye Mahallesi", "Büyük Mecidiye Camii Meydanı", "Fındık Fatma Parkı", "",
            "#YAPIM", "WeeK", "", "#HİKÂYE", "WeeK", "", "#HARİTA", "Ortaköy haritası © OpenStreetMap katkıcıları", "", "#ARAÇLAR", "Kırmızı cip", "Sarı canavar", "Hasan Usta'nın nazlı frenli motoru", "",
            "Bu hikâyede hiçbir simit ziyan edilmedi.", "Levye, Kaan'ın dedesine aittir.", "", "#TEŞEKKÜRLER", "Bize 'aç mısın?' diye soran herkese", "", "", "#OYNADIĞIN İÇİN TEŞEKKÜRLER"
        };
        IEnumerator Krediler()
        {
            finished = true; BeginScene(); StoryUI.Get.Bars = false; StoryUI.Get.Fade(1f, 0.4f); StoryUI.Get.SkipShown = true; G.Hud.Hide();
            StoryUI.Get.Card("SON", "", 3.4f); yield return 4.6f;
            StoryUI.Get.Credits(CreditLines, "Bu ikili tekrar buluşacak..."); if (auto) skip = true;
            while (StoryUI.Get.CreditsRolling) { if (Skipping) break; yield return null; }
            StoryUI.Get.Credits(null, null); skip = false;
            StoryUI.Get.Card("HİLELER AÇIK!", "Hikâyeyi bitirdin. Artık hile kullanabilirsin.   (telefon > Hileler)", 6f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.9f);
            yield return 6.5f;
            EndScene(); Outdoor(); Me.At(HomeDoor, HomeYaw); G.DayNight.SetTime(10f); G.Notify("HİLELER AÇIK  ·  Şehir senin, gezmeye devam edebilirsin", UITheme.Violet); StoryUI.Get.Fade(0f, 1.2f);
        }
    }
}
