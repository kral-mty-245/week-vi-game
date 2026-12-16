using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>A shark: circles, then comes for the boat. Only the fin shows until it jumps.</summary>
    public class StoryShark : MonoBehaviour
    {
        Vector3 home; float a, bite, jump = -1f; Transform body;
        public static StoryShark Create(Vector3 p, Transform parent)
        {
            GameObject g = new GameObject("StoryShark"); g.transform.SetParent(parent, false); g.transform.position = p; StoryShark s = g.AddComponent<StoryShark>(); s.home = p; s.a = UnityEngine.Random.value * 6f;
            s.body = new GameObject("Body").transform; s.body.SetParent(g.transform, false); s.body.localPosition = Vector3.down * 0.55f;
            Material m = MaterialLibrary.Cloth(new Color(0.32f, 0.38f, 0.44f)), w = MaterialLibrary.Cloth(new Color(0.88f, 0.9f, 0.92f)), k = MaterialLibrary.Cloth(new Color(0.05f, 0.05f, 0.06f));
            MeshFactory.Box(s.body, "Body", Vector3.zero, new Vector3(0.95f, 0.85f, 3.2f), m); MeshFactory.Box(s.body, "Belly", new Vector3(0f, -0.35f, 0.1f), new Vector3(0.8f, 0.3f, 2.9f), w); MeshFactory.Box(s.body, "Nose", new Vector3(0f, 0.05f, 1.9f), new Vector3(0.65f, 0.5f, 0.9f), m);
            MeshFactory.Box(s.body, "Teeth", new Vector3(0f, -0.22f, 2f), new Vector3(0.5f, 0.1f, 0.6f), w); for (int q = -1; q <= 1; q += 2) { MeshFactory.Box(s.body, "Eye", new Vector3(q * 0.34f, 0.14f, 1.75f), new Vector3(0.06f, 0.12f, 0.12f), k); GameObject f = MeshFactory.Box(s.body, "Flip", new Vector3(q * 0.8f, -0.15f, 0.5f), new Vector3(1f, 0.1f, 0.6f), m); f.transform.localRotation = Quaternion.Euler(0f, q * 25f, q * -14f); }
            GameObject fin = MeshFactory.Box(s.body, "Fin", new Vector3(0f, 0.85f, -0.1f), new Vector3(0.12f, 1f, 0.75f), m); fin.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f); GameObject tail = MeshFactory.Box(s.body, "Tail", new Vector3(0f, 0.3f, -1.9f), new Vector3(0.1f, 1.5f, 0.6f), m); tail.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            return s;
        }
        void Update()
        {
            GameManager g = GameManager.I; Vehicle v = g != null && g.Player != null ? g.Player.CurrentVehicle : null; float dt = Time.deltaTime; Vector3 p = transform.position;
            Vector3 to = v != null ? v.transform.position + v.transform.forward * 5f - p : Vector3.one * 999f; to.y = 0f; float d = to.magnitude; bite -= dt;
            Vector3 dir; float sp;
            if (d < 70f && bite <= 0f && !StoryMode.InScene) { dir = to.normalized; sp = 17f; }
            else { a += dt * 0.5f; Vector3 c = home + new Vector3(Mathf.Cos(a) * 14f, 0f, Mathf.Sin(a) * 14f) - p; c.y = 0f; dir = c.sqrMagnitude > 0.1f ? c.normalized : transform.forward; sp = 6f; }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 3.5f); p += transform.forward * sp * dt; p.y = 0.05f; transform.position = p;
            if (v != null && (v.transform.position - p).magnitude < 4.6f && bite <= 0f && !StoryMode.InScene)
            {
                bite = 4f; jump = 0f; v.TakeDamage(9f); v.rb.AddForce(transform.forward * 4f + transform.right * 3f, ForceMode.VelocityChange); if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.5f);
                if (AudioManager.I != null) { AudioManager.I.PlaySfx(Sfx.Splash, p, 1f); AudioManager.I.PlaySfx(Sfx.Hit, p, 0.8f); }
            }
            if (jump >= 0f) { jump += dt * 1.1f; body.localPosition = new Vector3(0f, -0.55f + Mathf.Sin(Mathf.Min(1f, jump) * Mathf.PI) * 3f, 0f); body.localRotation = Quaternion.Euler(Mathf.Lerp(-50f, 50f, jump), 0f, 0f); if (jump >= 1f) { jump = -1f; body.localRotation = Quaternion.identity; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Splash, p, 0.8f); } }
            else body.localPosition = new Vector3(Mathf.Sin(Time.time * 4f) * 0.12f, -0.55f, 0f);
        }
    }

    /// <summary>A floating mine: touching it costs a lot of hull.</summary>
    public class StoryMine : MonoBehaviour
    {
        float y;
        void Update()
        {
            y += Time.deltaTime; Vector3 p = transform.position; p.y = 0.25f + Mathf.Sin(y * 1.6f) * 0.15f; transform.position = p; transform.Rotate(0f, 20f * Time.deltaTime, 0f);
            GameManager g = GameManager.I; Vehicle v = g != null && g.Player != null ? g.Player.CurrentVehicle : null;
            if (v == null || StoryMode.InScene || (v.transform.position - p).magnitude > 4.2f) return;
            VFX.Explosion(p, 4f, 0f, false); v.TakeDamage(22f); v.rb.AddForce((v.transform.position - p).normalized * 7f + Vector3.up * 2f, ForceMode.VelocityChange); Destroy(gameObject);
        }
    }

    public partial class StoryMode
    {
        // ================================================================ Büyük Final
        IEnumerator KacisBanka()
        {
            AtHomeIfFar(); HomeCar("sport"); G.DayNight.SetTime(12.2f);
            Chat(Nomi, "Telsiz sessiz. Hiç bu kadar sessiz olmamıştı.", Kaan, "İyi işte. Şehir uyuyor.", Nomi, "Öğlen vakti mi?", Kaan, "...Dört dakika. Gir, al, çık. Sonra deniz.", Nomi, "Son iş.", Kaan, "Son iş.");
            yield return Reach(B(4f, -50f), 22f, "Merkez Bankası'na git", "BANKA"); if (G.InVehicle) yield return GetOut("Arabadan in");
            yield return Scene(PusuFilm());
        }
        void PusuDuzen() { G.DayNight.SetTime(12.6f); Kaan.At(B(0.8f, -27f), 180f); Nomi.At(B(-0.8f, -28f), 180f); }
        IEnumerator PusuFilm()
        {
            CloseVault(false); Kaan.At(B(1f, -36f), 0f); Nomi.At(B(-1f, -36.6f), 0f); Kaan.Prop("smg"); Nomi.Prop("pistol");
            Vector2[] c = { new Vector2(-12f, 5f), new Vector2(-6f, 5f), new Vector2(0f, 6f), new Vector2(6f, 5f), new Vector2(12f, 5f), new Vector2(-18f, -6f), new Vector2(18f, -6f), new Vector2(-15f, 0f), new Vector2(15f, 0f) };
            List<StoryActor> cops = new List<StoryActor>(); for (int i = 0; i < c.Length; i++) { StoryActor a = Person("Polis", B(c[i].x, c[i].y), YawTo(B(c[i].x, c[i].y), B(0f, -15f)), CharacterBuilder.RandomStyle(new System.Random(i * 17 + 3), false, true), CFoe); a.Prop(i % 2 == 0 ? "pistol" : "rifle"); cops.Add(a); }
            StoryCam.Set(() => Kaan.Pos + new Vector3(-2.4f, 1.6f, -3f), () => B(0f, -20f, 2f), 56f, 2f);
            Kaan.Go(B(1f, -15.5f), 5f); Nomi.Go(B(-1f, -15.8f), 5f);
            while (!Kaan.Arrived || !Nomi.Arrived) { if (Skipping) { Kaan.Warp(); Nomi.Warp(); } yield return null; }
            StoryCam.Set(() => B(2.2f, -11.5f, 1.3f), () => (Kaan.Head + Nomi.Head) * 0.5f, 46f, 1.8f);
            Kaan.Aim(true);
            yield return Say(Kaan, "~HERKES ELLERİNİ... Bir dakika. Müşteriler nerede?");
            yield return Say(Nomi, "~Kaan. Burada kimse yok.");
            foreach (StoryActor a in cops) a.Aim(true);
            StoryCam.Move(B(-3f, -18.5f, 2.4f), B(-2f, -18f, 2f), () => B(0f, 2f, 1.2f), 4f, 66f, 2.2f); StoryCam.Jolt(0.8f);
            yield return Say(cops[2], "~POLİS! Sizi bekliyorduk! Bir dostunuz aradı: selamı var, Viktor Karan!");
            StoryCam.Set(() => Nomi.Pos + new Vector3(1.4f, 1.5f, 2f), () => Nomi.Head, 40f, 1.8f);
            yield return Say(Nomi, "~Defterin intikamı... Bizi sattı!");
            yield return Say(Kaan, "KOŞ! KOŞ KOŞ KOŞ!", Nomi);
            if (!Skipping) for (int i = 0; i < 12; i++) { StoryActor a = cops[i % cops.Count]; Vector3 f = a.Pos + Vector3.up * 1.45f; VFX.Tracer(f, B(UnityEngine.Random.Range(-3f, 3f), -22f, UnityEngine.Random.Range(0.5f, 2.6f)), new Color(1f, 0.8f, 0.4f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, f, 0.8f); if (i == 2) { StoryCam.Set(() => B(0f, -33f, 1.5f), () => Kaan.Head, 54f, 3f); Kaan.Aim(false); Nomi.Aim(false); Kaan.Go(B(1f, -27f), 6.6f); Nomi.Go(B(-1f, -28f), 6.6f); } StoryCam.Jolt(0.5f); yield return 0.13f; }
            Kaan.Warp(); Nomi.Warp();
            foreach (StoryActor a in cops) { actors.Remove(a); a.Remove(); }
        }

        IEnumerator KacisSehir()
        {
            PlanEscape(); Mate.Follow(); Arm(160); Stars(5); CloseVault(false);
            for (int i = 0; i < 2; i++) { Vehicle pv = Car("police", Land(escapeCar + Fwd(escapeYaw) * (i * 7f - 3f)) + Vector3.up * 0.4f, escapeYaw + (i == 0 ? 70f : -60f)); pv.hold = true; }
            for (int i = 0; i < 4; i++) Foe(B(-12f + i * 8f, -37f), true, i % 2 == 0 ? "smg" : "pistol", 70f).damage = 4f;
            for (int i = 0; i < 3; i++) Foe(B(-3f + i * 3f, -16f), true, "pistol", 80f).damage = 4f;
            float y; Vector3 k = Kerb(B(-75f, -60f), out y); if (FlatDist(k, B(0f, -30f)) < 34f) k = Kerb(B(90f, -70f), out y);
            Vehicle car = Car("suv", k, y, new Color(0.45f, 0.1f, 0.12f)); car.maxHealth *= 1.6f; car.health = car.maxHealth;
            Chat(Nomi, "Bizim arabayı sarmışlar!", Kaan, "Başka araba buluruz! Şu kırmızı cip!", Nomi, "Vallahi artık emekli olmak istiyorum!");
            yield return GetIn(car, "Arabanız sarıldı! Kırmızı cipi al");
            float wt = Time.time + 3f; while (!Mate.Riding && Time.time < wt) yield return null;
            if (!Mate.Riding) Mate.Ride(car);
            foreach (StoryFoe f in foes) if (f != null && !f.IsDead) Destroy(f.gameObject, 8f); foes.Clear();
            MustLive(car, "Araba parçalandı.");
            for (int i = 0; i < 4; i++) { Vector3 q = Kerb(car.transform.position - car.transform.forward * (38f + i * 12f), out y); Chaser("police", q, YawTo(q, car.transform.position)).lag = 8f + i * 5f; }
            Chat(Kaan, "Plan B! Kumsal!", Nomi, "Beş yıldız! Kaan, BEŞ yıldız!", Kaan, "Gazeteye çıkarız artık.", Nomi, "Marina güneyde, iskelenin yanında. Bot kiralayan bir adam var.", Kaan, "Umarım para üstü istemez.");
            Vector3 shop = new Vector3(672f, 0.3f, -206f); float extra = Time.time + 25f; int sent = 0;
            Text("Kumsaldaki bot kiralama yerine git"); Goal(shop, "BOT KİRALAMA"); float autoAt = Time.time + 4f;
            while (FlatDist(At, shop) > 26f)
            {
                CatchCheck();
                if (Time.time > extra && sent < 3) { extra = Time.time + 22f; Vector3 q; float qy; if (TrailBehind(60f, out q, out qy, false)) { sent++; Chaser("police", q, qy).lag = 14f; } }
                if (auto && Time.time > autoAt) QaGo(shop, null, 0);
                yield return null;
            }
            HideGoal(); MustLive(null, ""); DropChasers(); Pl.ForceExitVehicle(); ownStars = 0;
            yield return Scene(KiralaFilm());
        }

        IEnumerator KiralaFilm()
        {
            Vector3 d = Land(new Vector3(681f, 5f, -204f), 0f); StoryActor c = Person("Botçu", d, 270f, new CharacterStyle { skin = new Color(0.7f, 0.48f, 0.34f), shirt = new Color(0.95f, 0.5f, 0.2f), shorts = true, pants = new Color(0.2f, 0.4f, 0.6f), hair = new Color(0.8f, 0.7f, 0.4f), hairStyle = 3, sunglasses = true, mouth = 1 });
            Kaan.At(Land(d - Vector3.right * 2f), 90f); Nomi.At(Land(d + new Vector3(-2.3f, 0f, -1.3f)), 80f); Wide(d - Vector3.right, 90f);
            if (AudioManager.I != null && !Skipping) AudioManager.I.PlaySfx2D(Sfx.DistantSiren, 0.8f);
            yield return Lines(Kaan, "En hızlı botun! Hemen!", c, "Sakin şampiyon. Önce kimlik, sonra can yeleği videosu, on iki dakika...", Nomi, "Al! Bu kadar. Üstü kalsın!", c, "Bu... bu botun fiyatının iki katı.", Nomi, "O zaman satın aldık. Anahtar!", c, "İyi yolculuklar! Köpek balıklarına ekmek atmayın!", Kaan, "Ne balıklarına?");
            yield return Say(Nomi, "Ben kullanırım. Çocukken balıkçı teknesinde büyüdüm.", Kaan);
            yield return Say(Kaan, "Bunu şimdi mi söylüyorsun?", Nomi);
            yield return FadeOut(0.5f);
        }

        // ---------------------------------------------------------------- at sea
        static readonly Vector3[] Sea = { new Vector3(740f, 0f, -232f), new Vector3(830f, 0f, -300f), new Vector3(930f, 0f, -400f), new Vector3(1040f, 0f, -470f), new Vector3(1150f, 0f, -560f), new Vector3(1250f, 0f, -650f), new Vector3(1360f, 0f, -700f), new Vector3(1460f, 0f, -790f), new Vector3(1570f, 0f, -850f), new Vector3(1700f, 0f, -900f), new Vector3(1850f, 0f, -940f), new Vector3(2000f, 0f, -960f) };
        void DenizDuzen() { G.DayNight.SetTime(16.8f); CharacterSwitch.StorySet(1); Nomi.At(Land(new Vector3(700f, 4f, -200f), 0f), 90f); }

        IEnumerator KacisDeniz()
        {
            StoryUI.Get.Fade(1f, 0f); CharacterSwitch.StorySet(1); G.DayNight.SetTime(16.8f);
            Vehicle boat = Car("fastboat", new Vector3(716f, 0.3f, -214f), 120f, new Color(0.9f, 0.92f, 0.95f)); boat.maxHealth = boat.health = 240f;
            Pl.ForceExitVehicle(); Pl.EnterVehicle(boat); yield return null;
            Kaan.Ride(boat); MustLive(boat, "Bot battı.");
            StoryUI.Get.Fade(0f, 0.8f); StoryUI.Get.Card("AÇIK DENİZ", "ARTIK NOMI'SİN", 3f);
            G.TipOnce("storysea", "Takip edenlere yakalanma: gaz [W], nitro [SHIFT]. Mayınlara, kayalara ve köpek balıklarına dikkat.", "Gaza bas, mayınlara, kayalara ve köpek balıklarına dikkat et.");
            // rocks, mines and sharks between the gates
            System.Random rng = new System.Random(77); Material rock = MaterialLibrary.Concrete, iron = MaterialLibrary.Cloth(new Color(0.15f, 0.15f, 0.17f)), red = MaterialLibrary.Neon(new Color(1f, 0.15f, 0.1f), "storymine");
            for (int i = 1; i < Sea.Length - 1; i++)
            {
                Vector3 a = Sea[i], b = Sea[i + 1], dir = (b - a).normalized, r = Vector3.Cross(Vector3.up, dir);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, 0.25f + k * 0.25f) + r * (((k + i) % 2 == 0 ? 1f : -1f) * (8f + (float)rng.NextDouble() * 26f));
                    if ((i + k) % 3 == 0)
                    {
                        GameObject g = Keep(new GameObject("Rock")); g.transform.position = p;
                        for (int q = 0; q < 4; q++) { GameObject s = MeshFactory.Box(g.transform, "Stone", new Vector3((float)rng.NextDouble() * 5f - 2.5f, 0.4f + q * 0.5f, (float)rng.NextDouble() * 5f - 2.5f), new Vector3(5f - q, 2.6f, 5f - q), rock, true); s.transform.localRotation = Quaternion.Euler(rng.Next(-18, 18), rng.Next(0, 90), rng.Next(-18, 18)); }
                    }
                    else
                    {
                        GameObject g = Keep(new GameObject("Mine")); g.transform.position = p; MeshFactory.Cylinder(g.transform, "Ball", Vector3.zero, 0.85f, 1.2f, iron, 10); for (int q = 0; q < 6; q++) { float w = q * 1.047f; MeshFactory.Box(g.transform, "Spike", new Vector3(Mathf.Cos(w) * 0.95f, 0.1f, Mathf.Sin(w) * 0.95f), new Vector3(0.18f, 0.18f, 0.18f), red, false, false); }
                        MeshFactory.Box(g.transform, "Lamp", new Vector3(0f, 0.8f, 0f), new Vector3(0.25f, 0.35f, 0.25f), red, false, false); g.AddComponent<StoryMine>();
                    }
                }
                if (i >= 3) Keep(StoryShark.Create(Vector3.Lerp(a, b, 0.5f) + r * (i % 2 == 0 ? 26f : -26f), transform).gameObject);
            }
            // police boats, and the real helicopters overhead
            for (int i = 0; i < 3; i++) { StoryChaser c = Chaser("boat", new Vector3(690f - i * 12f, 0.3f, -250f - i * 12f), 60f); c.top = 33f; c.lag = 16f + i * 8f; LightBar(c.v.transform); }
            G.SetWanted(5, false);
            Chat(Kaan, "Helikopter! İki tane! Yok, üç!", Nomi, "Sen say, ben süreyim!", Kaan, "Arkadan bot geliyor! Ateş ediyorum!", Nomi, "Suda kırmızı ışıklar var... Mayın mı onlar?", Kaan, "Kim denize mayın bırakır?", Nomi, "Karan! Bütün körfez onun!", Kaan, "Nomi. Sağda bir yüzgeç var.", Nomi, "Yunustur!", Kaan, "Yunusun dişi bu kadar olmaz!", Nomi, "Tutun! Uluslararası sulara az kaldı!");
            Kaan.autoLeave = false; float shoot = 0f, autoAt = Time.time + 2f; int at = 1; bool more = false;
            while (at < Sea.Length)
            {
                Text2("Polisi, kayaları, mayınları ve köpek balıklarını atlat", at + " / " + (Sea.Length - 1) + "   Gövde %" + Mathf.RoundToInt(boat.health / boat.maxHealth * 100f));
                if (!goalOn || (goalPos - Sea[at]).sqrMagnitude > 1f) { Goal(Sea[at], at == Sea.Length - 1 ? "AÇIK SULAR" : "ROTA", false); Waypoint.Clear(); }
                // passed when close, or simply when already beyond it
                Vector3 leg = (Sea[at] - Sea[at - 1]).normalized; if (FlatDist(At, Sea[at]) < 26f || Vector3.Dot(At - Sea[at], leg) > 0f && FlatDist(At, Sea[at]) < 120f) { at++; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.4f); if (at % 4 == 0 && boat.health < boat.maxHealth * 0.6f) { boat.health += boat.maxHealth * 0.15f; if (!auto) Subtitles.Say("Kaan", "Deliği tıkadım! Devam et!", CKaan, StoryLineSecs); } continue; }
                if (G.Wanted < 5) G.SetWanted(5, false);
                if (!more && at >= 6) { more = true; for (int i = 0; i < 2; i++) { Vector3 q; float qy; if (TrailBehind(70f + i * 12f, out q, out qy, true)) { StoryChaser c = Chaser("boat", q, qy); c.top = 34f; c.lag = 20f; LightBar(c.v.transform); } } }
                if (Time.time > shoot)
                {
                    shoot = Time.time + UnityEngine.Random.Range(0.35f, 0.8f); StoryChaser n = null; float bd = 60f; foreach (StoryChaser c in chasers) if (c != null && c.Dist < bd) { bd = c.Dist; n = c; }
                    if (n != null) { Vector3 f = Kaan.Head + Vector3.up * 0.1f, e = n.transform.position + Vector3.up + UnityEngine.Random.insideUnitSphere * 1.6f; VFX.Tracer(f, e, new Color(1f, 0.9f, 0.5f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunSMG, f, 0.5f); n.v.rb.AddForce(-n.transform.forward * 1.2f, ForceMode.VelocityChange); }
                }
                if (Pl.CurrentVehicle != boat) Pl.EnterVehicle(boat);
                if (auto && Time.time > autoAt) { autoAt = Time.time + 0.5f; boat.rb.position = new Vector3(Sea[at].x, 0.3f, Sea[at].z); boat.transform.position = boat.rb.position; }
                yield return null;
            }
            HideGoal(); G.ClearWanted(); DropChasers(); foreach (StoryShark s in GetComponentsInChildren<StoryShark>()) s.enabled = false; MustLive(null, "");
            yield return Scene(UfukFilm(boat));
        }
        void LightBar(Transform t)
        {
            MeshFactory.Box(t, "BarR", new Vector3(-0.4f, 2.2f, 0f), new Vector3(0.6f, 0.22f, 0.3f), MaterialLibrary.Neon(new Color(1f, 0.1f, 0.1f), "barR"), false, false);
            MeshFactory.Box(t, "BarB", new Vector3(0.4f, 2.2f, 0f), new Vector3(0.6f, 0.22f, 0.3f), MaterialLibrary.Neon(new Color(0.15f, 0.35f, 1f), "barB"), false, false);
        }

        IEnumerator UfukFilm(Vehicle boat)
        {
            boat.hold = false; G.DayNight.SetTime(19.2f); Transform b = boat.transform; Vector3 dir = b.forward; dir.y = 0f; dir.Normalize();
            float t0 = Time.time; StoryCam.Set(() => b.position - dir * 9f + Vector3.up * 3.4f + Vector3.Cross(Vector3.up, dir) * 3.5f, () => b.position + dir * 8f + Vector3.up * 1f, 52f, 1f);
            StartCoroutine(Drift(boat, dir, 40f)); StartCoroutine(AtHelm(boat));
            yield return 2.4f;
            yield return Say(Kaan, "~Döndüler... Nomi, helikopterler döndü!");
            StoryCam.Set(() => b.position + dir * 5.5f + Vector3.up * 2.4f + Vector3.Cross(dir, Vector3.up) * 2.2f, () => b.position + Vector3.up * 1.2f, 46f, 0.9f);
            yield return Say(Nomi, "~Uluslararası sular. Bitti. Los Angeles bitti.");
            yield return Say(Kaan, "~Daire 6...");
            yield return Say(Nomi, "~Duvarda bir çizgi kaldı. Olsun. Bir çizgiyi daha başka duvara çekerim.");
            yield return Say(Kaan, "~Yakıt var mı?");
            yield return Say(Nomi, "~Sözünü tutmaya yetecek kadar var.");
            StoryCam.Move(b.position + Vector3.up * 7f - dir * 14f, b.position + Vector3.up * 24f - dir * 46f, () => b.position + dir * 20f, 7f, 50f, 0.5f);
            yield return 4f;
            yield return FadeOut(1.6f);
            StoryUI.Get.Card("HAFTALAR SONRA", "BAŞKA BİR DENİZ, BAŞKA BİR ŞEHİR", 3.6f);
            yield return 4f;
        }
        /// <summary>The player sits visibly at the wheel of the boat while the scene lasts.</summary>
        IEnumerator AtHelm(Vehicle boat, float high = 0.55f)
        {
            CharacterRig r = Pl.Avatar; if (r == null) yield break;
            Vector3 p0 = r.transform.localPosition; Quaternion q0 = r.transform.localRotation; Transform up = r.transform.parent; yield return null; r.transform.SetParent(boat.transform, true);
            while (scene && boat != null && Pl.CurrentVehicle == boat)
            {
                r.gameObject.SetActive(true); r.SetVisible(true); if (r.anim != null) r.anim.SetSeated(true);
                r.transform.localPosition = new Vector3(-0.6f, high, -0.6f); r.transform.localRotation = Quaternion.identity;
                yield return null;
            }
            if (r == null) yield break;
            r.transform.SetParent(up, false); r.transform.localPosition = p0; r.transform.localRotation = q0; if (r.anim != null) r.anim.SetSeated(false);
            if (Pl.CurrentVehicle != null) r.gameObject.SetActive(false);
        }
        IEnumerator Drift(Vehicle v, Vector3 dir, float secs)
        {
            int id = run; float t = secs;
            while (t > 0f && v != null && id == run) { t -= Time.deltaTime; v.rb.linearVelocity = new Vector3(dir.x * 13f, v.rb.linearVelocity.y, dir.z * 13f); yield return null; }
        }
        IEnumerator KacisSon()
        {
            StoryUI.Get.Fade(1f, 0f); Mate.Free(); Kaan.autoLeave = true; Pl.ForceExitVehicle();
            OrtakoyMap.Activate(false); yield return 0.2f; G.DayNight.SetTime(7.2f);
            Pl.Teleport(OrtakoyMap.SpawnPoint, 0f); G.LastSafePosition = OrtakoyMap.SpawnPoint; yield return 0.4f;
        }
    }
}
