using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Side missions, and the list of everything in the story in the order it is played.</summary>
    public partial class StoryMode
    {
        // ================================================================ Los Angeles: side missions
        IEnumerator Taksi()
        {
            Vector3 s = ShopDoor(ShopKind.Hotel, HomeDoor); float y; Vector3 k = Kerb(s, out y); Vehicle v = Car("taxi", k, y); yield return GetIn(v, "Taksiye bin"); MustLive(v, "Taksi parçalandı.");
            ShopKind[] to = { ShopKind.Museum, ShopKind.Casino, ShopKind.Hospital }; string[] who = { "Turist", "Şef", "Baba adayı" };
            string[] say = { "Müzeye! Ama manzaralı yoldan, acelem yok.", "Restoran açılışım var, yirmi dakikadır taksi bekliyorum!", "Hastaneye! Karım doğuruyor! BAS GAZA!" }, end = { "Harika şoförsün. Fotoğraf çektim, ünlü olacaksın.", "Yetiştik! Gel bir gün, mutfaktan yedireyim.", "Kız oldu! Adını taksi koysam annesi kızar mı?" };
            Vector3 from = k;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = Around(from, 1, 70f, 150f, 5 + i * 3).Count > 0 ? Around(from, 1, 70f, 150f, 5 + i * 3)[0] : from; float ky; StoryActor c = Person(who[i], p, 0f); c.Clip("wave");
                yield return Reach(Kerb(p, out ky), 9f, "Müşteriyi al  (" + (i + 1) + " / 3)", "MÜŞTERİ", 1, v); c.Clip(null); c.Ride(v, new Vector3(0.38f, 0.18f, -0.8f)); Chat(c, say[i]);
                Vector3 d = ShopDoor(to[i], p), kd = Kerb(d, out ky); Limit(i == 2 ? 75f + FlatDist(p, d) * 0.11f : 130f + FlatDist(p, d) * 0.16f);
                yield return Reach(kd, 9f, "Yolcuyu götür  (" + (i + 1) + " / 3)", "VARIŞ", 1, v); NoLimit(); c.Unride(); c.Turn(At); if (!auto) Subtitles.Say(who[i], end[i], CWarm, StoryLineSecs); G.AddMoney(350f); from = kd; yield return 1.5f;
            }
            MustLive(null, "");
        }

        IEnumerator KayipKopek()
        {
            Vector3 p = Around(HomeDoor, 1, 60f, 130f, 31)[0]; StoryActor n = Child("Mia", p, 0f, 12); n.Face(Pl.transform);
            yield return Reach(p, 5f, "Ağlayan kızla konuş", "MIA"); yield return Talk(n, "Köpeğim Paşa kayboldu! Kırmızı tasması var. Bulur musunuz?");
            List<Vector3> look = Around(p, 4, 60f, 180f, 44); string[] w = { "Sadece bir kedi. Kedi de sana şaşırdı.", "Pati izi! Taze, kuzeye gitmiş.", "Çöpleri karıştırmış. Yakında olmalı." };
            for (int i = 0; i < look.Count - 1; i++) { if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.DogBark, look[i], 1f); yield return Use(look[i], "[E]  Etrafa bak", "İzleri takip et  (" + (i + 1) + " / " + look.Count + ")", 1f, 3f, "İZ"); if (!auto) Subtitles.Say(Me.name, w[Mathf.Min(i, 2)], Me.color, StoryLineSecs); }
            Vector3 d = look[look.Count - 1]; GameObject dog = Dog(d); yield return Use(d, "[E]  Paşa'yı sev", "Havlama sesine git", 0f, 3f, "PAŞA"); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.DogBark, 1f);
            Text("Paşa'yı Mia'ya götür"); Goal(p, "MIA"); float autoAt = Time.time + 2f;
            while (FlatDist(dog.transform.position, p) > 5f)
            {
                Vector3 to = At - dog.transform.position; to.y = 0f; float m = to.magnitude; if (m > 60f) dog.transform.position = Land(At - to.normalized * 4f, 3f); if (m > 2f) { Vector3 q = dog.transform.position + to / m * Mathf.Min(m, Mathf.Clamp(m * 1.3f, 3f, 14f) * Time.deltaTime); dog.transform.position = Vector3.Lerp(dog.transform.position, Land(q, 1.5f), 0.9f); dog.transform.rotation = Quaternion.Slerp(dog.transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f); }
                if (auto && Time.time > autoAt) { Pl.Teleport(p + Vector3.up * 0.1f, 0f); dog.transform.position = p; } yield return null;
            }
            HideGoal(); n.Play("cheer"); yield return Talk(n, "PAŞA! Teşekkür ederim! Bu kumbaramdı, siz alın.");
        }
        GameObject Dog(Vector3 p)
        {
            GameObject g = Keep(new GameObject("Paşa")); g.transform.position = p; Transform t = g.transform; Material f = MaterialLibrary.Cloth(new Color(0.72f, 0.5f, 0.28f)), w = MaterialLibrary.Cloth(new Color(0.95f, 0.9f, 0.82f)), k = MaterialLibrary.Cloth(new Color(0.06f, 0.05f, 0.05f));
            MeshFactory.Box(t, "B", new Vector3(0f, 0.42f, 0f), new Vector3(0.26f, 0.28f, 0.62f), f); MeshFactory.Box(t, "H", new Vector3(0f, 0.68f, 0.36f), new Vector3(0.25f, 0.24f, 0.26f), f); MeshFactory.Box(t, "S", new Vector3(0f, 0.63f, 0.54f), new Vector3(0.13f, 0.12f, 0.16f), w); MeshFactory.Box(t, "N", new Vector3(0f, 0.68f, 0.63f), new Vector3(0.06f, 0.05f, 0.04f), k); MeshFactory.Box(t, "C", new Vector3(0f, 0.55f, 0.28f), new Vector3(0.28f, 0.06f, 0.1f), MaterialLibrary.Cloth(new Color(0.85f, 0.08f, 0.08f)));
            for (int i = 0; i < 4; i++) MeshFactory.Box(t, "L", new Vector3(i % 2 == 0 ? -0.09f : 0.09f, 0.15f, i < 2 ? -0.22f : 0.22f), new Vector3(0.08f, 0.3f, 0.08f), f); for (int s = -1; s <= 1; s += 2) { MeshFactory.Box(t, "E", new Vector3(s * 0.1f, 0.82f, 0.32f), new Vector3(0.07f, 0.12f, 0.05f), k); MeshFactory.Box(t, "Y", new Vector3(s * 0.07f, 0.72f, 0.495f), new Vector3(0.04f, 0.04f, 0.02f), k); }
            GameObject q = MeshFactory.Box(t, "T", new Vector3(0f, 0.62f, -0.36f), new Vector3(0.06f, 0.26f, 0.06f), f); q.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f); return g;
        }

        /// <summary>A lap through the streets, a gate every so often.</summary>
        static List<Vector3> StreetGates(Vector3 a, Vector3[] over, float every)
        {
            List<Vector3> r = new List<Vector3>(), o = new List<Vector3>(); Vector3 c = a; foreach (Vector3 b in over) { List<Vector3> s = Streets(c, b); r.AddRange(s); c = b; }
            float len = Length(r), y; for (float m = 6f; m < len; m += every) o.Add(Along(r, m, out y)); return o;
        }
        IEnumerator SokakYarisi()
        {
            float y; Vector3 a = Kerb(ShopDoor(ShopKind.Arcade, HomeDoor), out y);
            yield return Race(StreetGates(a, new[] { ShopDoor(ShopKind.Hospital, HomeDoor), ShopDoor(ShopKind.Casino, HomeDoor), ShopDoor(ShopKind.Museum, HomeDoor) }, 95f), "sport", new[] { "super", "sport", "coupe" }, null, 19f, 1, 14f);
        }
        IEnumerator GeceKurye()
        {
            G.DayNight.SetTime(23.5f); float y; Vector3 s = ShopDoor(ShopKind.Pizza, HomeDoor), k = Kerb(s, out y); Vehicle v = Car("motorcycle", k, y, new Color(0.9f, 0.3f, 0.05f)); yield return GetIn(v, "Pizzacının motoruna bin");
            yield return Deliver(Around(s, 6, 80f, 300f, 8), "Pizzaları sıcak yetiştir", "[E]  Pizzayı ver", new[] { "Nihayet! Film yarıda kaldı.", "Sıcacık! Bahşişi hak ettin.", "Ananaslı mı? ...Tamam, ananaslı da pizza.", "Nöbetteyim, hayatımı kurtardın." }, 330f, 0);
        }
        IEnumerator CeteBaskini()
        {
            Vector3 p = Land(new Vector3(650f, 4f, -300f), 0f); yield return Reach(p, 40f, "Sahildeki çete kampına git", "ÇETE"); if (G.InVehicle) yield return GetOut("Arabadan in"); Arm(90); string[] w = { "pistol", "smg", "shotgun", "rifle" };
            for (int i = 0; i < 3; i++) { for (int k = 0; k < 3 + i; k++) Foe(p + new Vector3(-7f + k * 3f, 1f, 5f + i * 4f + k % 2 * 4f), false, w[(i + k) % 4], 80f + i * 10f); yield return KillAll("Çeteyi dağıt  ·  dalga " + (i + 1) + " / 3"); G.HealPlayer(35); foes.Clear(); }
            Box(p + Vector3.up * 0.3f, new Vector3(0.9f, 0.6f, 0.6f), new Color(0.3f, 0.35f, 0.2f)); yield return Use(Land(p - Vector3.forward * 1f), "[E]  Çantayı al", "Çalınan yardım parasını geri al", 0f, 3f, "ÇANTA"); yield return Talk(Nomi, "Bu para huzurevinin. Geri götürüyoruz. Evet, hepsini.");
        }
        IEnumerator Atis()
        {
            Vector3 p = S(610f, -470f); yield return Reach(p, 5f, "Kumsaldaki atış alanına git", "POLİGON"); if (G.InVehicle) yield return GetOut("Arabadan in"); Arm(60); Pl.Combat.Equip("pistol"); Limit(55f); System.Random r = new System.Random(3); int total = 15;
            for (int i = 0; i < total; i++)
            {
                StoryTarget t = StoryTarget.Create(p + new Vector3((float)r.NextDouble() * 16f - 8f, 1.2f + (float)r.NextDouble() * 1.4f, 14f + (float)r.NextDouble() * 14f), i > 6); Keep(t.gameObject); Text("Hedefleri vur", i + " / " + total); float a = Time.time + 0.4f;
                while (!t.hit) { if (auto && Time.time > a) t.hit = true; if (FlatDist(At, p) > 12f) Text2("Atış çizgisine dön", i + " / " + total); yield return null; }
            }
            NoLimit(); yield return Talk(Mate, "On beşte on beş. Sana bir daha 'ıska' dersem hatırlat.");
        }
        IEnumerator SahilTemizlik()
        {
            List<Vector3> t = new List<Vector3>(); List<GameObject> g = new List<GameObject>(); System.Random r = new System.Random(9); Color[] c = { new Color(0.2f, 0.6f, 0.9f), new Color(0.9f, 0.2f, 0.2f), new Color(0.95f, 0.95f, 0.9f) };
            for (int i = 0; i < 12; i++) { Vector3 p = S(585f + (float)r.NextDouble() * 70f, -60f + (float)r.NextDouble() * 130f); t.Add(p); g.Add(Box(p + Vector3.up * 0.15f, new Vector3(0.3f, 0.3f, 0.3f), c[i % 3], i * 33f, false)); }
            Chat(Nomi, "Soygundan artan zamanda çöp topluyoruz. Garip insanlarız.", Kaan, "Deniz bizden daha çok şey gördü, bir teşekkür sayılır."); yield return UseAll(t, "[E]  Çöpü topla", "Kumsalı temizle", 0f, i => g[i].SetActive(false), "ÇÖP", 2.8f);
        }
        IEnumerator KacisSoforu()
        {
            Vector3 b = ShopDoor(ShopKind.Bank, HomeDoor); float y; Vector3 k = Kerb(b, out y); Vehicle v = Car("coupe", k, y, new Color(0.1f, 0.1f, 0.12f)); yield return GetIn(v, "Kaçış arabasında bekle"); MustLive(v, "Araba parçalandı."); yield return 1.5f;
            StoryActor a = Person("Müşteri", Land(b), 0f, null, CFoe); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.7f); yield return Talk(a, "SÜR! SÜR SÜR SÜR!", 0f); a.Ride(v, new Vector3(0.38f, 0.18f, -0.8f)); yield return Evade(3, "Müşteriyi polisten kaçır");
            yield return Reach(S(600f, 40f), 12f, "Müşteriyi sahile bırak", "BULUŞMA", 1, v); a.Unride(); yield return Talk(a, "Sen şoför değilsin, sihirbazsın. Al payını."); MustLive(null, "");
        }
        IEnumerator Rampalar()
        {
            Vehicle v = Car("sport", S(578f, -470f) + Vector3.up * 0.5f, 0f, new Color(0.1f, 0.8f, 0.4f)); yield return GetIn(v, "Gösteri arabasına bin"); MustLive(v, "Araba parçalandı.");
            Vector3[] r = { new Vector3(575f, 0f, -420f), new Vector3(560f, 0f, -150f), new Vector3(660f, 0f, -60f) };
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = Land(new Vector3(r[i].x, 12f, r[i].z), 0f); Text("Kumsaldaki rampalardan atla", i + " / 3"); Goal(p, "RAMPA"); float air = 0f, a = Time.time + 3f;
                while (true) { bool near = FlatDist(At, p) < 60f; air = near && !Physics.Raycast(v.transform.position + Vector3.up * 0.4f, Vector3.down, 2f, Solid, QueryTriggerInteraction.Ignore) ? air + Time.deltaTime : 0f; if (air > 0.45f || auto && Time.time > a) break; if (!G.InVehicle) yield return GetIn(v, "Arabaya geri bin"); yield return null; }
                StoryUI.Get.Card("UÇTU!", "", 1.2f); yield return 1.6f;
            }
            MustLive(null, "");
        }
        IEnumerator Dovus()
        {
            Vector3 p = Land(ShopDoor(ShopKind.Gym, HomeDoor), 3f); float y; p = Kerb(p, out y) + Right(y) * 3f; p = Land(p, 3f); yield return Reach(p, 6f, "Spor salonunun önüne git", "DÖVÜŞ"); if (G.InVehicle) yield return GetOut("Arabadan in"); Mate.Fights = false; Pl.Combat.Equip("fist"); string[] n = { "Çelik Çene", "Boğa", "Şampiyon" };
            for (int i = 0; i < 3; i++) { StoryUI.Get.Card(n[i].ToUpper(Tr), "RAUNT " + (i + 1), 2f); yield return 1.5f; StoryFoe f = Foe(p + new Vector3(0f, 0f, 5f), false, "fist", 90f + i * 45f); f.damage = 6f + i * 2f; yield return KillAll(n[i] + "'yi yen, silah yok"); foes.Clear(); G.HealPlayer(45); yield return 1.2f; }
            Mate.Fights = true; yield return Talk(Mate, "Üç raunt, üç nakavt. Bulaşık sırası kimdeydi? Sende kalmış olamaz.");
        }
        IEnumerator FotoTur(Vector3[] at, string[] name)
        {
            for (int i = 0; i < at.Length; i++) { int k = i; yield return Use(at[i], "[E]  Fotoğraf çek", "Fotoğraf turu: " + name[i] + "  (" + (i + 1) + " / " + at.Length + ")", 0f, 5f, "FOTOĞRAF"); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 1f); StoryUI.Get.Card(name[k].ToUpper(Tr), "FOTOĞRAF ALBÜME EKLENDİ", 1.8f); yield return 1.2f; }
        }
        IEnumerator LaFoto() { yield return FotoTur(new[] { Land(B(0f, -52f), 4f), Land(ShopDoor(ShopKind.Museum, HomeDoor), 3f), Land(ShopDoor(ShopKind.Casino, HomeDoor), 3f), S(650f, 40f), Land(new Vector3(740f, 4f, -200f), 0f) }, new[] { "Merkez Bankası", "Müze", "Casino", "Büyük kumsal", "Marina iskelesi" }); }
        IEnumerator Ambulans()
        {
            Vector3 h = ShopDoor(ShopKind.Hospital, HomeDoor); float y; Vector3 k = Kerb(h, out y); Vehicle v = Car("ambulance", k, y); yield return GetIn(v, "Ambulansa bin"); MustLive(v, "Ambulans parçalandı."); List<Vector3> p = Around(h, 3, 120f, 320f, 61); Limit(260f); string[] s = { "Merdivenden düştüm. Kedi kurtarıyordum.", "Çok acı sos yedim... çok...", "Kaykay. Kırk yaşında. Sormayın." };
            for (int i = 0; i < p.Count; i++) { float q; StoryActor a = Person("Hasta", p[i], 0f); a.Clip("cower"); yield return Reach(Kerb(p[i], out q), 10f, "Hastaya yetiş  (" + (i + 1) + " / " + p.Count + ")", "HASTA", 1, v); a.Clip(null); a.Ride(v, new Vector3(0f, 0.3f, -1.2f)); Chat(a, s[i % 3]); yield return Reach(k, 10f, "Hastaneye yetiştir", "HASTANE", 1, v); a.Unride(); G.AddMoney(400f); }
            NoLimit(); MustLive(null, "");
        }
        IEnumerator DenizYarisi()
        {
            List<Vector3> g = new List<Vector3> { new Vector3(760f, 0f, -240f), new Vector3(830f, 0f, -330f), new Vector3(930f, 0f, -380f), new Vector3(1020f, 0f, -300f), new Vector3(980f, 0f, -190f), new Vector3(880f, 0f, -150f), new Vector3(800f, 0f, -180f), new Vector3(760f, 0f, -250f) };
            yield return Race(g, "jetski", new[] { "jetski", "jetski", "jetski" }, null, 18f, 1, 15f); Pl.ForceExitVehicle(); Pl.Teleport(Land(new Vector3(700f, 4f, -200f), 0f), 270f);
        }

        // ================================================================ Ortaköy: side missions
        IEnumerator SimitDagitim() { ShopInstance f = Yer(ShopKind.Bakery); yield return Reach(Front(f), 5f, "Fırından simit tepsisini al", "FIRIN"); if (G.InVehicle) yield return GetOut("Arabadan in"); yield return Deliver(Around(Front(f), 7, 30f, 130f, 71), "Sıcak simitleri sat", "[E]  Simit ver", new[] { "Oh, mis gibi susam!", "İki tane ver, biri kediye.", "Çayın yanına tam geldi, sağ ol evladım.", "Rıza'nın simidi gibisi yok." }, 300f, 1); }
        IEnumerator Kediler()
        {
            List<Vector3> p = Around(Square, 8, 25f, 150f, 83), q = new List<Vector3>(p); List<GameObject> c = new List<GameObject>(); Color[] k = { new Color(0.9f, 0.55f, 0.2f), new Color(0.15f, 0.15f, 0.16f), new Color(0.9f, 0.9f, 0.88f), new Color(0.5f, 0.5f, 0.52f) };
            for (int i = 0; i < p.Count; i++) c.Add(Cat(Land(p[i] + new Vector3(0.6f, 0f, 0.4f), 3f), k[i % 4], i * 50f));
            yield return UseAll(q, "[E]  Mama ver", "Mahallenin kedilerini doyur", 0f, i => { Box(p[i] + Vector3.up * 0.06f, new Vector3(0.3f, 0.1f, 0.3f), new Color(0.2f, 0.5f, 0.85f), 0f, false); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Meow, p[i], 1f); }, "KEDİ", 2.8f); yield return Talk(Me, "Sekiz kedi, sekiz teşekkür. Biri tırmaladı, o da teşekkür sayılır.");
        }
        GameObject Cat(Vector3 p, Color c, float yaw)
        {
            GameObject g = Keep(new GameObject("Kedi")); Transform t = g.transform; t.position = p; t.rotation = Quaternion.Euler(0f, yaw, 0f); Material m = MaterialLibrary.Cloth(c), k = MaterialLibrary.Cloth(new Color(0.3f, 0.75f, 0.3f));
            MeshFactory.Box(t, "B", new Vector3(0f, 0.2f, 0f), new Vector3(0.16f, 0.17f, 0.38f), m); MeshFactory.Box(t, "H", new Vector3(0f, 0.34f, 0.22f), new Vector3(0.17f, 0.15f, 0.16f), m); for (int s = -1; s <= 1; s += 2) { MeshFactory.Box(t, "E", new Vector3(s * 0.06f, 0.44f, 0.22f), new Vector3(0.05f, 0.07f, 0.04f), m); MeshFactory.Box(t, "Y", new Vector3(s * 0.045f, 0.36f, 0.305f), new Vector3(0.03f, 0.03f, 0.01f), k); MeshFactory.Box(t, "F", new Vector3(s * 0.05f, 0.06f, 0.13f), new Vector3(0.05f, 0.12f, 0.05f), m); MeshFactory.Box(t, "R", new Vector3(s * 0.05f, 0.06f, -0.13f), new Vector3(0.05f, 0.12f, 0.05f), m); }
            GameObject q = MeshFactory.Box(t, "T", new Vector3(0f, 0.36f, -0.22f), new Vector3(0.04f, 0.3f, 0.04f), m); q.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f); return g;
        }
        IEnumerator CamiBahce()
        {
            ShopInstance m = null; foreach (ShopInstance s in OrtakoyMap.I.MapPlaces) if (s.kind == OrtakoyMap.MosqueKind && s.name.Contains("Mahmut")) m = s; Vector3 c = m != null ? m.entrance : Square; yield return Reach(c, 14f, "Teşrifatçı Hacı Mahmut Camii'ne git", "CAMİ"); if (G.InVehicle) yield return GetOut("Arabadan in");
            StoryActor h = Amca("İmam Yusuf", Land(c + new Vector3(1.5f, 0f, 1f), 3f), 200f, 52); h.Face(Pl.transform); yield return Talk(h, "Hoş geldin evladım. Yarın cuma, kapının önünü yaprak doldurdu. Süpürür müyüz beraber?");
            List<Vector3> l = new List<Vector3>(); List<GameObject> g = new List<GameObject>(); foreach (Vector3 p in Around(c, 8, 8f, 45f, 19)) { l.Add(p); g.Add(Box(p + Vector3.up * 0.08f, new Vector3(0.9f, 0.14f, 0.9f), new Color(0.8f, 0.5f, 0.15f), p.x * 10f, false)); } if (l.Count == 0) yield break;
            yield return UseAll(l, "[E]  Yaprakları süpür", "Yaprakları süpür", 0f, i => g[i].SetActive(false), "YAPRAK"); yield return Talk(h, "Allah razı olsun. Çay demledim, buyurun.");
        }
        IEnumerator MotorYaris() { float y; Vector3 a = Kerb(Yer(ShopKind.Market).entrance, out y); yield return Race(StreetGates(a, new[] { O(90f, 60f), O(300f, -60f), a }, 85f), "motorcycle", new[] { "motorcycle", "motorcycle" }, null, 13f, 1, 12f); }
        IEnumerator OrtaFoto() { yield return FotoTur(new[] { Land(Square, 3f), O(PierHead.x, PierHead.z), O(54f, 90f), O(-200f, -160f), Land(Yer(OrtakoyMap.MosqueKind, 1).entrance, 4f) }, new[] { "Büyük Mecidiye Camii", "Vapur iskelesi", "Fındık Fatma Parkı", "Yıldız Parkı", "Mahalle camisi" }); }
        IEnumerator BalikEkmek()
        {
            Vector3 q = O(PierHead.x, PierHead.z); yield return Reach(q, 5f, "Temel'in tezgâhına git", "BALIK EKMEK"); if (G.InVehicle) yield return GetOut("Arabadan in"); StoryActor t = Temel(Land(q + new Vector3(0f, 0f, 1.5f), 3f), 180f); yield return Talk(t, "Müşteri gelince ızgarayı tam zamanında çevir. Ne erken ne geç!"); int ok = 0;
            for (int i = 0; i < 6; i++)
            {
                float h = 0f, sp = 0.45f + i * 0.07f; bool got = false; while (!got) { h += Time.deltaTime * sp; int n = Mathf.Clamp(Mathf.RoundToInt(h * 20f), 0, 20); string bar = "<color=#8FA0B0>" + new string('|', Mathf.Min(n, 13)) + "</color><color=#50E070>" + new string('|', Mathf.Clamp(n - 13, 0, 4)) + "</color><color=#FF5040>" + new string('|', Mathf.Max(0, n - 17)) + "</color>"; G.Hud.SetPrompt("[E]  Yeşilde çevir!   " + bar); if (GInput.GetKeyDown(KeyCode.E) || auto && h > 0.7f || h > 1f) got = true; yield return null; }
                bool good = h > 0.63f && h < 0.87f; if (good) ok++; Text("Balıkları tam zamanında çevir", ok + " güzel, " + (i + 1 - ok) + " yanık"); if (!auto) Subtitles.Say("Balıkçı Temel", good ? "Tam kıvamında!" : h < 0.63f ? "Çiğ bu evladım, daha yüzüyor!" : "Kömür oldu! Kediye ver onu.", CWarm, StoryLineSecs); G.Hud.SetPrompt(""); yield return 1.3f;
            }
            if (ok < 4 && !auto) throw new StoryFail("Balıkların çoğu yandı. En az dört tane güzel pişmeli."); yield return Talk(t, "Elin alışmış! Hafta sonu yine beklerim.");
        }
        IEnumerator Emanet()
        {
            StoryActor n = Nermin(Front(Yer(ShopKind.Florist)), 0f); yield return Reach(n.Pos, 5f, "Nermin Teyze'yi dinle", "ÇİÇEKÇİ"); n.Turn(At); yield return Talk(n, "Yavrum, gençliğimden kalma bir mektup var. Adresi Temel'in. Ben veremem, elim ayağım dolaşır.");
            yield return Talk(Me, "Teyze... bu kırk yıllık mektup mu?"); yield return Talk(n, "Kırk iki. Say çok meraklısın."); StoryActor t = Temel(Land(O(PierHead.x, PierHead.z)), 0f); yield return Use(t.Pos - Fwd(0f) * -1.2f, "[E]  Mektubu ver", "Mektubu iskeledeki Temel'e götür", 0f, 3.4f, "TEMEL"); t.Turn(At);
            yield return Talk(t, "Bu yazı... Nermin'in yazısı. Ben de kırk iki senedir cevabını yazıyorum, atamadım."); yield return Use(n.Pos + Fwd(0f) * 1.3f, "[E]  Cevabı ver", "Temel'in cevabını Nermin Teyze'ye götür", 0f, 3.4f, "ÇİÇEKÇİ"); n.Turn(At); n.Play("laugh"); yield return Talk(n, "Yarın çaya çağırmış! Ne giyeceğim ben?");
        }

        // ================================================================ the list
        static List<StoryMission> missions;
        static List<StoryMission> Missions { get { if (missions == null) missions = Build(); return missions; } }
        static StoryMission M(List<StoryMission> l, string kind, string id, string title, string brief, int city, float money, Func<Vector3> at, Func<StoryMode, IEnumerator> run, int who = -1, string after = "")
        {
            StoryMission m = new StoryMission { id = id, title = title, brief = brief, kind = kind, city = city, money = money, at = at, who = who, after = after, xp = kind == "ANA" ? 900 : kind == "NORMAL" ? 600 : 300 }; l.Add(m);
            return run != null ? m.Add(() => run(I)) : m;
        }
        static Vector3 AtDoor(ShopKind k) { return Land(ShopDoor(k, HomeDoor), 2.2f); }
        static Vector3 HomeFront(float m = 5f) { if (OrtakoyMap.PlayerInside) OrtakoyMap.I.StoryHouse(); return Land(HomeDoor + Fwd(HomeYaw) * m, 2.2f); }

        static List<StoryMission> Build()
        {
            List<StoryMission> l = new List<StoryMission>(); const string A = "ANA", N = "NORMAL", Y = "YAN"; Func<Vector3> ev = () => HomeFront();
            // ---- Los Angeles
            M(l, A, "soygun", "İki Kişilik Soygun", "Şehrin en büyük bankası. Tek sorun: aynı bankayı soymak isteyen bir kişi daha var.", 1, 18000f, () => B(0f, -40f), null, 0)
                .Add(() => I.SoygunSahne(), null).Add(() => I.SoygunCatisma(), () => I.SoygunDuzen()).Add(() => I.SoygunKasa(), () => I.KasaDuzen()).Add(() => I.SoygunKacis(), () => I.KacisDuzen()).Add(() => I.EvSahne(), () => I.EvDuzen()).Add(() => I.NomiEve(), () => { CharacterSwitch.StorySet(0); I.AtHome(); });
            M(l, A, "haciz", "Haciz", "Nomi'nin kapısında bir kâğıt var.", 1, 0f, () => Land(NomiDoor, 2.2f), null, 1)
                .Add(() => I.HacizSahne(), () => Nomi.At(Land(NomiDoor), 0f)).Add(() => I.HacizYuru(), () => Nomi.At(Land(NomiDoor), 0f)).Add(() => I.HacizKoridor(), () => { CharacterSwitch.StorySet(1); I.AtHome(); });
            M(l, N, "siparis", "Sipariş Listesi", "Cemal Usta'nın müşterisi üç özel araba istiyor.", 1, 15000f, () => AtDoor(ShopKind.Mechanic), s => s.Siparis());
            M(l, N, "araba", "Kendi Araban", "Araba çalmak yok artık. Galeriden kendi arabanı al.", 1, 0f, ev, s => s.Araba());
            M(l, A, "kuyumcu", "Sahte Pırlanta", "İnsanları dolandıran kuyumcuya bir ders verin.", 1, 12000f, ev, s => s.Kuyumcu());
            M(l, N, "konteyner", "Konteyner Garaj", "Limandaki Rıza Usta konteyner satıyor. Biri senin garajın olacak.", 1, 0f, ev, s => s.Konteyner());
            M(l, A, "borc", "Cemal'in Borcu", "Cemal Usta telefonda konuşmuyor. Arkada cam kırılıyor.", 1, 9000f, ev, s => s.CemalBorc());
            M(l, N, "kum", "Kumda Yarış", "Nomi ile iddia: kaybeden baklava ısmarlar.", 1, 8000f, () => S(600f, -124f), s => s.KumYarisi());
            M(l, A, "zirhli", "Zırhlı Araç", "Para dolu bir kamyon her gün aynı yoldan geçiyor.", 1, 30000f, ev, s => s.Zirhli());
            M(l, N, "vitrin", "Vitrin", "Galerinin vitrinindeki sarı canavar ve eski bir hesap.", 1, 22000f, ev, s => s.Vitrin());
            M(l, N, "tatil", "Bir Gün Tatil", "Silah yok, plan yok. Sadece şehir.", 1, 1000f, ev, s => s.Tatil());
            M(l, A, "muze", "Müze Gecesi", "Viktor Karan'ın heykelciği. Ve duvardaki bir tablo.", 1, 35000f, ev, s => s.Muze());
            M(l, N, "siren", "Siren", "Polis telsizi lazım. Arabasıyla birlikte geliyor.", 1, 14000f, ev, s => s.Siren());
            M(l, A, "telsiz", "Telsizdeki Ses", "Bay K. her gece on birde çıkıyor. Yol hep açık.", 1, 11000f, ev, s => s.TelsizIz());
            M(l, N, "gokyuzu", "Gökyüzü Dersi", "Kaan'ın ilk helikopter uçuşu. Umarım son olmaz.", 1, 10000f, ev, s => s.Gokyuzu());
            M(l, A, "liman", "Liman Baskını", "Karan'ın kara defteri limanda.", 1, 40000f, ev, s => s.Liman());
            M(l, A, "hain", "Hain", "Adresimizi sadece dört kişi biliyordu.", 1, 16000f, ev, s => s.Hain());
            M(l, A, "daire6", "Daire 6", "Deniz gören, balkonlu, boş bir daire. Fiyatı $120.000.", 1, 0f, ev, s => s.Daire6());
            M(l, N, "kesif", "Keşif", "Aynı banka, on katı para. Önce fotoğraflar.", 1, 3000f, ev, s => s.Kesif());
            M(l, N, "vedalar", "Vedalar", "Son işten önce son teşekkürler.", 1, 0f, ev, s => s.Vedalar());
            M(l, A, "kacis", "Büyük Final", "Son iş. Dört dakika. Sonra deniz.", 1, 0f, ev, null, 0)
                .Add(() => I.KacisBanka(), () => I.AtHome()).Add(() => I.KacisSehir(), () => I.PusuDuzen()).Add(() => I.KacisDeniz(), () => I.DenizDuzen()).Add(() => I.KacisSon());
            // ---- Ortaköy
            M(l, A, "karaya", "Karaya Çıkış", "Tablodaki yer. Bir simit, bir ev, yeni bir hayat.", 2, 0f, () => Square, s => s.Karaya());
            M(l, A, "kasap", "Kasap", "Para bitti. Karşıdaki kasap akşam kasayı sayıyor.", 2, 0f, () => Front(Kasapci, 7f), s => s.Kasap(), 0);
            M(l, N, "ilkis", "İlk İş", "Sabah yedi. Önlükler hazır.", 2, 120f, ev, s => s.IlkIs(), 0);
            M(l, N, "mahalle", "Mahalle", "Çiçekler, çocuklar ve beş gol.", 2, 500f, ev, s => s.Mahalle(), 1);
            M(l, N, "kumpir", "Kumpir Tezgâhı", "Sevim Abla'nın tezgâhı iki saatliğine size emanet.", 2, 400f, () => Square, s => s.Kumpir());
            M(l, A, "aglar", "Denizden Gelen", "Balıkçı Temel ile sabah denizi. Ağda balıktan başka şey var.", 2, 800f, () => Land(O(PierHead.x - 4f, PierHead.z + 8f)), s => s.Aglar(), 0);
            M(l, N, "bogaz", "Boğaz Kupası", "Su motoru yarışı. Bu sefer kimse ateş etmeyecek.", 2, 2500f, () => Land(O(PierHead.x - 4f, PierHead.z + 8f)), s => s.BogazTuru(), 1);
            M(l, N, "dugun", "Düğün Var", "Çiçek, pasta, sekiz sandalye ve bir gelin arabası.", 2, 800f, ev, s => s.Dugun(), 1);
            M(l, A, "golge", "Gölge", "Takım elbiseli biri fotoğrafınızı gösteriyor.", 2, 0f, () => Front(Kasapci, 6f), s => s.Golge(), 0);
            M(l, A, "cocuk", "Kayıp Çocuk", "Emir eve dönmedi. Hava kararıyor.", 2, 0f, () => Square, s => s.KayipCocuk());
            M(l, A, "harac", "Haraç", "Hasan Usta'nın dükkânına kabadayılar geldi. Silah yok, yumruk var.", 2, 1000f, ev, s => s.Harac());
            M(l, A, "kapan", "Kapan", "Kapının kilidi çizilmiş. Çanta yok.", 2, 700f, ev, s => s.Kapan());
            M(l, A, "defter", "Yangın Gecesi", "Gecenin ikisi. Duman kokusu.", 2, 0f, ev, s => s.Defter());
            M(l, A, "sayfa", "Yanık Sayfalar", "Kara defter sokaklara dağıldı.", 2, 0f, ev, s => s.YanikSayfa(), 1);
            M(l, N, "imece", "İmece", "Bir gecede yanan dükkân bir günde yapılır.", 2, 0f, ev, s => s.Imece());
            M(l, A, "firtina", "Fırtına", "Temel'in teknesi dönmedi.", 2, 1000f, () => Land(O(PierHead.x - 4f, PierHead.z + 8f)), s => s.Firtina(), 0);
            M(l, A, "hesap", "Son Hesap", "Meydan. Karan. Ve bütün mahalle.", 2, 5000f, ev, s => s.Hesap(), 0);
            M(l, A, "yemek", "Son Akşam Yemeği", "Mahalle sizin için sofra kuruyor.", 2, 0f, ev, s => s.Yemek());
            M(l, A, "vapur", "Vapur", "Bir bilet. Tek kişilik.", 2, 0f, ev, null, 0).Add(() => I.Vapur(), () => I.VapurDuzen());
            // ---- side missions
            M(l, Y, "y_taksi", "Üç Yolcu", "Bir gece taksi şoförlüğü.", 1, 1500f, () => AtDoor(ShopKind.Hotel), s => s.Taksi(), -1, "haciz");
            M(l, Y, "y_kopek", "Kayıp Paşa", "Kırmızı tasmalı bir köpek kayıp.", 1, 600f, () => HomeFront(16f), s => s.KayipKopek(), -1, "haciz");
            M(l, Y, "y_kurye", "Gece Kuryesi", "Altı pizza, bir motor.", 1, 1800f, () => AtDoor(ShopKind.Pizza), s => s.GeceKurye(), -1, "haciz");
            M(l, Y, "y_sahil", "Temiz Kumsal", "On iki parça çöp.", 1, 900f, () => S(580f, -20f), s => s.SahilTemizlik(), -1, "haciz");
            M(l, Y, "y_yaris", "Sokak Yarışı", "Sadece birinci kazanır.", 1, 6000f, () => AtDoor(ShopKind.Arcade), s => s.SokakYarisi(), -1, "siparis");
            M(l, Y, "y_dovus", "Dövüş Kulübü", "Üç rakip, sıfır silah.", 1, 4500f, () => AtDoor(ShopKind.Gym), s => s.Dovus(), -1, "siparis");
            M(l, Y, "y_atis", "Keskin Göz", "On beş hedef, elli beş saniye.", 1, 3000f, () => S(600f, -490f), s => s.Atis(), -1, "kuyumcu");
            M(l, Y, "y_rampa", "Uçan Araba", "Üç rampa, üç atlayış.", 1, 3500f, () => S(570f, -480f), s => s.Rampalar(), -1, "kuyumcu");
            M(l, Y, "y_cete", "Huzurevinin Parası", "Çete, yaşlıların parasını çalmış.", 1, 7000f, () => S(600f, -330f), s => s.CeteBaskini(), -1, "zirhli");
            M(l, Y, "y_sofor", "Kaçış Şoförü", "Sadece sürüyorsun. Soru yok.", 1, 8000f, () => AtDoor(ShopKind.Bank), s => s.KacisSoforu(), -1, "zirhli");
            M(l, Y, "y_ambulans", "Acil Çağrı", "Üç hasta, bir ambulans.", 1, 2500f, () => AtDoor(ShopKind.Hospital), s => s.Ambulans(), -1, "vitrin");
            M(l, Y, "y_lafoto", "Los Angeles Albümü", "Beş yer, beş fotoğraf.", 1, 2000f, () => AtDoor(ShopKind.Library), s => s.LaFoto(), -1, "tatil");
            M(l, Y, "y_deniz", "Dalga Kupası", "Su motoru ile açık deniz yarışı.", 1, 6500f, () => Land(new Vector3(690f, 5f, -200f), 0f), s => s.DenizYarisi(), -1, "tatil");
            M(l, Y, "y_simit", "Sıcak Simit", "Bir tepsi simit, yedi müşteri.", 2, 300f, () => Front(Yer(ShopKind.Bakery), 4f), s => s.SimitDagitim(), -1, "karaya");
            M(l, Y, "y_kedi", "Mahallenin Kedileri", "Sekiz aç kedi.", 2, 250f, () => Land(Square + new Vector3(10f, 0f, 8f), 3f), s => s.Kediler(), -1, "karaya");
            M(l, Y, "y_cami", "Cami Bahçesi", "Cuma öncesi yaprak temizliği.", 2, 200f, () => Land(Yer(OrtakoyMap.MosqueKind, 1).entrance, 4f), s => s.CamiBahce(), -1, "ilkis");
            M(l, Y, "y_motor", "Mahalle Grand Prix'si", "Dar sokaklarda motor yarışı.", 2, 1500f, () => Land(Yer(ShopKind.Market).entrance, 2.2f), s => s.MotorYaris(), -1, "ilkis");
            M(l, Y, "y_ortafoto", "Ortaköy Albümü", "Beş yer, beş fotoğraf.", 2, 500f, () => Land(Square + new Vector3(-12f, 0f, 8f), 3f), s => s.OrtaFoto(), -1, "mahalle");
            M(l, Y, "y_balik", "Balık Ekmek", "Izgarayı tam zamanında çevir.", 2, 600f, () => Land(O(PierHead.x + 8f, PierHead.z + 14f)), s => s.BalikEkmek(), -1, "aglar");
            M(l, Y, "y_mektup", "Kırk İki Yıllık Mektup", "Nermin Teyze'nin bir emaneti var.", 2, 300f, () => Front(Yer(ShopKind.Florist), 5f), s => s.Emanet(), -1, "aglar");
            return l;
        }
    }

    /// <summary>A practice target that falls when shot.</summary>
    public class StoryTarget : MonoBehaviour, IDamageable
    {
        public bool hit; bool moves; Vector3 at; float born;
        public static StoryTarget Create(Vector3 p, bool moves)
        {
            GameObject g = new GameObject("StoryTarget"); g.transform.position = p; StoryTarget t = g.AddComponent<StoryTarget>(); t.at = p; t.moves = moves; t.born = Time.time;
            Color[] c = { new Color(0.9f, 0.1f, 0.1f), Color.white, new Color(0.9f, 0.1f, 0.1f) }; for (int i = 0; i < 3; i++) MeshFactory.Box(g.transform, "Ring", new Vector3(0f, 0f, -0.03f * i), new Vector3(0.9f - i * 0.3f, 0.9f - i * 0.3f, 0.05f), MaterialLibrary.Cloth(c[i]), i == 0); return t;
        }
        void Update() { if (hit) { transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.zero, Time.deltaTime * 6f); return; } if (moves) transform.position = at + Vector3.right * Mathf.Sin((Time.time - born) * 1.8f) * 3f; }
        public bool IsDead { get { return hit; } }
        public void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source) { if (hit) return; hit = true; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.MetalPing, 0.8f); }
    }
}
