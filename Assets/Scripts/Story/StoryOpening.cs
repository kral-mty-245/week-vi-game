using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Chapter 1: the bank, the chase, the first evening and the note on the door.</summary>
    public partial class StoryMode
    {
        // the big walk-in bank: local x / z of its hall
        static Vector3 B(float x, float z, float y = 0f) { return new Vector3(165f + x, 0.24f + y, 1372f + z); }
        static readonly Vector3 NoTurn = Vector3.zero;

        GameObject vaultDoor, oldDoor;
        void CloseVault(bool open)
        {
            if (vaultDoor == null)
            {
                foreach (Collider c in Physics.OverlapSphere(B(-2.6f, 10.4f, 2f), 3f)) if (c.name == "VaultDoor") oldDoor = c.gameObject;
                if (oldDoor == null) { GameObject q = GameObject.Find("VaultDoor"); if (q != null) oldDoor = q; }
                if (oldDoor != null) oldDoor.SetActive(false);
                vaultDoor = Keep(new GameObject("StoryVault")); vaultDoor.transform.position = B(3f, 10.9f);
                Material steel = MaterialLibrary.Metal, dark = MaterialLibrary.Cloth(new Color(0.2f, 0.22f, 0.25f)), gold = MaterialLibrary.Cloth(new Color(0.85f, 0.65f, 0.25f));
                Transform t = vaultDoor.transform;
                MeshFactory.Box(t, "Door", new Vector3(-3f, 2.6f, 0f), new Vector3(6f, 5.6f, 0.45f), dark, true);
                MeshFactory.Box(t, "Band", new Vector3(-3f, 2.6f, -0.26f), new Vector3(5.2f, 4.8f, 0.1f), steel);
                for (int i = 0; i < 4; i++) { GameObject s = MeshFactory.Box(t, "Spoke", new Vector3(-3f, 1.9f, -0.5f), new Vector3(1.5f, 0.09f, 0.09f), gold); s.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f); }
                for (int i = 0; i < 4; i++) MeshFactory.Box(t, "Bolt", new Vector3(i % 2 == 0 ? -5.2f : -0.8f, i < 2 ? 0.9f : 4.3f, -0.36f), new Vector3(0.35f, 0.35f, 0.14f), gold);
            }
            vaultDoor.transform.rotation = Quaternion.Euler(0f, open ? 105f : 0f, 0f);
        }

        void Crowd(bool scared)
        {
            Vector2[] p = { new Vector2(-12.5f, -6f), new Vector2(-7f, -10f), new Vector2(7.5f, -8f), new Vector2(13f, -4f), new Vector2(-15f, -13f), new Vector2(11f, -15f), new Vector2(-9f, 4.6f), new Vector2(9f, 4.6f) };
            for (int i = 0; i < p.Length; i++)
            {
                StoryActor a = Person("Müşteri", B(p[i].x, p[i].y), i < 6 ? (i * 70f) % 360f : 180f);
                if (scared) a.Clip(i % 3 == 0 ? "hands_up" : "cower"); else if (i >= 6) a.Clip("talk_loop"); else if (i % 2 == 0) a.Clip("phone_text");
            }
        }
        void Scare() { int i = 0; foreach (StoryActor a in actors) { a.Clip(i++ % 3 == 0 ? "hands_up" : "cower"); } if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Scream, 0.7f); }

        // ================================================================ 1. the film scene in the bank
        IEnumerator SoygunSahne()
        {
            StoryUI.Get.Fade(1f, 0f);
            G.DayNight.SetTime(12.6f);
            CloseVault(false); Crowd(false);
            yield return Scene(SoygunFilm());
        }

        IEnumerator SoygunFilm()
        {
            Kaan.At(B(0f, -34f), 0f); Nomi.At(B(-3f, -48f), 0f);
            yield return 0.6f;
            StoryUI.Get.Card("LOS ANGELES", "ÖĞLE  ·  12:36", 4f);
            yield return 2.4f;
            // 1) the street in front of the bank, carried on the shoulder
            StoryCam.Move(B(-27f, -66f, 1.6f), B(-15f, -50f, 1.9f), () => B(0f, -22f, 9f + 3f * Mathf.Sin(Time.time * 0.3f)), 6f, 56f, 1.9f);
            FadeIn(1.2f);
            yield return 2.2f;
            StoryUI.Get.Card("L.A. MERKEZ BANKASI", "ŞEHRİN EN BÜYÜK KASASI", 3f);
            yield return 2.6f;
            Kaan.Prop("pistol"); Kaan.Clip(null);
            // 2) behind Kaan, running in
            StoryCam.Set(() => Kaan.Pos + new Vector3(1.1f, 1.7f, -3.1f), () => Kaan.Pos + new Vector3(0f, 1.3f, 5f), 60f, 2.6f);
            Kaan.Go(B(0f, -13f), 6f);
            while (!Kaan.Arrived) { if (Skipping) Kaan.Warp(); yield return null; }
            // 3) from the hall: he storms in, gun up
            StoryCam.Move(B(5.5f, -4f, 1.2f), B(3f, -6.4f, 1.5f), () => Kaan.Head, 5f, 46f, 2.4f);
            Kaan.Aim(true); StoryCam.Jolt(1f);
            if (!Skipping && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, Kaan.Pos, 1f);
            Scare();
            yield return Say(Kaan, "~HERKES ELLERİNİ KALDIRSIN! Kimse kımıldamıyor!");
            StoryCam.Move(B(-13f, -14f, 2.2f), B(-9f, -9f, 1.5f), () => B(-11f, -5f, 0.9f), 4f, 52f, 2.2f);
            yield return Say(Kaan, "~Yere yatın, teslim olun! Derdim sizinle değil, bankayla. Uslu duran akşam evinde yemeğini yer.");
            StoryCam.Set(() => Kaan.Pos + new Vector3(2f, 1.3f, 2.2f), () => Kaan.Head, 44f, 1.8f);
            StoryActor clerk = actors[6];
            yield return Say(clerk, "Ka... kasanın şifresi bende yok! Yemin ederim yok!", Kaan);
            yield return Say(Kaan, "Şifreye gerek yok abicim. Benim anahtarım demirden.", clerk);
            // 4) to the vault with the crowbar
            Kaan.Aim(false); Kaan.Prop("levye");
            StoryCam.Set(() => Kaan.Pos + new Vector3(-1.6f, 1.5f, -2.8f), () => Kaan.Pos + new Vector3(0.3f, 1.3f, 4f), 55f, 2.1f);
            yield return Walk(Kaan, B(0f, -0.5f), 2.6f);
            yield return Walk(Kaan, B(0f, 5f), 2.6f);
            yield return Walk(Kaan, B(0.4f, 9.2f), 2.2f);
            StoryCam.Move(B(-2.6f, 7.6f, 1.1f), B(-1.9f, 8.2f, 1.5f), () => Kaan.Head + Vector3.forward * 0.6f, 5f, 42f, 1.5f);
            yield return Say(Kaan, "~Vay anasını... Şu güzelliğe bak. Yirmi santim çelik.");
            yield return Say(Kaan, "~Hadi bakalım canım benim. Bir, iki...");
            Kaan.Play("taunt");
            // 5) NOMI
            Nomi.At(B(-2f, -27f), 0f); Nomi.Prop("pistol"); Nomi.Go(B(-1.5f, -6f), 5.4f);
            yield return Say(Nomi, "~DUR BAKALIM ORADA!");
            StoryCam.Jolt(0.8f);
            StoryCam.Set(() => Nomi.Pos + new Vector3(1.3f, 1.2f, 2.9f), () => Nomi.Head, 48f, 2.5f);
            Kaan.Turn(Nomi.Pos);
            while (!Nomi.Arrived) { if (Skipping) Nomi.Warp(); yield return null; }
            Nomi.Go(B(0f, -0.6f), 3f); yield return Walk(Nomi, B(0f, 5.2f), 3f);
            Nomi.Turn(Kaan.Pos); Nomi.Aim(true); Kaan.Prop("pistol"); Kaan.Turn(Nomi.Pos); Kaan.Aim(true);
            yield return Say(Nomi, "Çek elini o kasadan. Bu bankayı ben soyacağım.", Kaan);
            yield return Say(Kaan, "Sen kimsin lan? Sıraya gir!", Nomi);
            yield return Say(Nomi, "Ne sırası? Üç aydır bu işi planlıyorum ben! Güvenliğin tuvalet saatini bile biliyorum!", Kaan);
            yield return Say(Kaan, "Ben de üç gündür! Ama içeri ilk ben girdim, kural bu: ilk giren soyar.", Nomi);
            yield return Say(Nomi, "Kural mı? Kimin kuralı? Elinde levyeyle gelmişsin, kasa mı açacaksın gazoz mu?", Kaan);
            yield return Say(Kaan, "Levyenin nesi var! Senin elinde ne var, plan defterin mi?", Nomi);
            yield return Say(Nomi, "Matkap. Elmas uçlu. Çantamda.", Kaan);
            yield return Say(Kaan, "...Güzelmiş. Ama yine de ben soyacağım.", Nomi);
            yield return Say(Nomi, "Ben soyacağım dedim!", Kaan);
            yield return Say(Kaan, "BEN SOYACAĞIM!", Nomi);
            // 6) the police
            if (AudioManager.I != null && !Skipping) { AudioManager.I.PlaySfx2D(Sfx.Siren, 0.8f); }
            StoryCam.Move(B(6f, -12f, 2f), B(2f, -15f, 1.4f), () => B(0f, -27f, 1.2f), 4f, 58f, 2.6f);
            StoryActor c1 = Person("Polis", B(-3.2f, -31f), 0f, CharacterBuilder.RandomStyle(new System.Random(5), false, true), CFoe), c2 = Person("Polis", B(0f, -32f), 0f, CharacterBuilder.RandomStyle(new System.Random(9), false, true), CFoe), c3 = Person("Polis", B(3.2f, -31f), 0f, CharacterBuilder.RandomStyle(new System.Random(13), false, true), CFoe);
            foreach (StoryActor c in new[] { c1, c2, c3 }) { c.Prop("pistol"); c.Go(c.Pos + Vector3.forward * 6f, 5f); }
            yield return 1f;
            yield return Say(c2, "~POLİS! Bina sarıldı! Silahları bırakın!");
            StoryCam.Jolt(1.2f);
            Kaan.Turn(B(0f, -20f)); Nomi.Turn(B(0f, -20f));
            StoryCam.Set(() => B(0.2f, 1.5f, 1.45f), () => (Kaan.Head + Nomi.Head) * 0.5f, 44f, 2f);
            yield return 0.8f;
            yield return Say(Nomi, "~Güvenliğin tuvalet saatini biliyordum. Polisinkini değil.");
            yield return Say(Kaan, "~Bak ne diyeceğim. Kavgayı sonra ederiz.");
            yield return Say(Nomi, "~Anlaştık. Sen sağ, ben sol. Tezgâhın arkasına!");
            yield return 0.3f;
            foreach (StoryActor c in new[] { c1, c2, c3 }) { actors.Remove(c); c.Remove(); }
        }

        void SoygunDuzen()
        {
            G.DayNight.SetTime(12.8f); CloseVault(false); if (actors.Count == 0) Crowd(true);
            Kaan.At(B(3f, 5.4f), 180f); Nomi.At(B(-3.4f, 5.4f), 180f);
        }

        static void Arm(int ammo = 160)
        {
            PlayerCombat c = Pl.Combat; if (c == null) return;
            if (!c.Has("pistol")) c.AddWeapon("pistol", ammo, false); else c.AddAmmo("pistol", ammo / 2);
            if (!c.Has("smg")) c.AddWeapon("smg", ammo, false); else c.AddAmmo("smg", ammo / 2);
            c.Equip("smg"); G.HealPlayer(100); G.HealPlayer(100, true);
        }

        IEnumerator SoygunCatisma()
        {
            Mate.Follow(); Arm(); Stars(3);
            Text("Tezgâhın arkasında siper al. Polisleri indir.");
            G.TipOnce("storycover", "Siper: [CTRL] ya da [C] ile eğil, [SAĞ TIK] ile nişan al, [SOL TIK] ile ateş et.", "Eğilme tuşuyla siper al, nişan ve ateş tuşlarını kullan.");
            string[] say = { "Üç tane sağda! Başını eğ!", "Bunlar hiç bitmeyecek mi? Arkadan yenileri geliyor!", "Son grup! Dayan, kasa bizi bekliyor!" };
            int[] n = { 4, 5, 5 };
            for (int w = 0; w < 3; w++)
            {
                for (int i = 0; i < n[w]; i++) { StoryFoe f = Foe(B(-3.6f + i * 1.7f, -27f - i % 2 * 2f), true, w == 2 && i == 0 ? "shotgun" : w > 0 && i % 2 == 0 ? "smg" : "pistol", 80f); f.damage = 5f; }
                if (!auto) Subtitles.Say(Mate.name, say[w], Mate.color, 3.5f);
                yield return KillAll("Polisleri durdur");
                yield return 1f;
            }
        }

        // ================================================================ 2. the vault
        void KasaDuzen() { G.DayNight.SetTime(12.9f); CloseVault(false); if (actors.Count == 0) Crowd(true); Kaan.At(B(1.5f, 6.5f), 0f); Nomi.At(B(-1.5f, 6.5f), 0f); }

        IEnumerator SoygunKasa()
        {
            Mate.Follow(); Stars(3);
            yield return Talk(Nomi, "Temiz! Al şu matkabı. Ben kapıyı kolluyorum.");
            float p = 0f, spark = 0f; int wave = 0; const float Need = 15f; Vector3 at = B(1f, 9.6f);
            Text("Kasayı matkapla del"); Goal(at, "KASA", false);
            Keep(MeshFactory.Box(transform, "Drill", Vector3.zero, new Vector3(0.22f, 0.3f, 0.7f), MaterialLibrary.Cloth(new Color(0.95f, 0.6f, 0.1f)))).transform.position = B(0.6f, 10.3f, 1.3f);
            while (p < Need)
            {
                bool near = FlatDist(At, at) < 2.2f;
                if (near && G.CanControl)
                {
                    bool on = GInput.GetKey(KeyCode.E) || auto;
                    G.Hud.SetPrompt("[E]  basılı tut: del   %" + Mathf.FloorToInt(p / Need * 100f));
                    if (on)
                    {
                        p += Time.deltaTime * (auto ? 4f : 1f); spark -= Time.deltaTime;
                        if (spark < 0f) { spark = 0.22f; VFX.Impact(B(0.6f, 10.6f, 1.3f), Vector3.back, new Color(1f, 0.75f, 0.3f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.MetalPing, at, 0.5f, UnityEngine.Random.Range(0.5f, 0.7f)); if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.05f); }
                    }
                }
                else G.Hud.SetPrompt("");
                if (wave == 0 && p > Need * 0.3f || wave == 1 && p > Need * 0.68f)
                {
                    wave++;
                    for (int i = 0; i < 3; i++) Foe(B(-2f + i * 2f, -27f), true, i == 0 ? "smg" : "pistol", 70f).damage = 4f;
                    if (!auto) Subtitles.Say("Nomi", wave == 1 ? "Yenileri geldi! Sen delmeye devam et, ben tutarım!" : "Acele et be! Cephanem azalıyor!", CNomi, StoryLineSecs);
                }
                yield return null;
            }
            G.Hud.SetPrompt("");
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Explosion, at, 0.35f, 1.6f);
            yield return Scene(KasaAcilis());
            if (Alive > 0) yield return KillAll("Önce kalan polisleri temizle, sonra parayı doldur");
            List<Vector3> money = new List<Vector3> { B(-4.5f, 18f), B(-1.2f, 18f), B(2f, 18f), B(5f, 18f) };
            // stacks of banknotes to walk up to; a clear way in, whatever is left of the old door
            foreach (Collider c in Physics.OverlapBox(B(0f, 13f, 1.6f), new Vector3(2.2f, 1f, 4.5f))) if (c.name == "VaultDoor") c.enabled = false;
            foreach (Collider c in vaultDoor.GetComponentsInChildren<Collider>()) c.enabled = false;
            GameObject[] piles = new GameObject[money.Count]; Material green = MaterialLibrary.Cloth(new Color(0.3f, 0.62f, 0.32f)), band = MaterialLibrary.Cloth(new Color(0.95f, 0.93f, 0.85f));
            for (int i = 0; i < piles.Length; i++)
            {
                piles[i] = Keep(new GameObject("Money")); piles[i].transform.position = money[i] + Vector3.forward * 0.7f;
                for (int k = 0; k < 12; k++) { Vector3 q = new Vector3((k % 3 - 1) * 0.5f, 0.12f + k / 6 * 0.24f, k / 3 % 2 * 0.3f); MeshFactory.Box(piles[i].transform, "Cash", q, new Vector3(0.46f, 0.22f, 0.26f), green); MeshFactory.Box(piles[i].transform, "Band", q, new Vector3(0.12f, 0.23f, 0.27f), band); }
            }
            if (auto) foreach (Vector3 q in money) { RaycastHit hit; Vector3 from = B(0f, 7f, 1f), mid = new Vector3(Mathf.Clamp(q.x, B(-2f, 0f).x, B(2f, 0f).x), from.y, B(0f, 14f).z), to = q + Vector3.up; Debug.Log("[Story] way to money " + (Physics.SphereCast(from, 0.35f, (mid - from).normalized, out hit, (mid - from).magnitude, Solid, QueryTriggerInteraction.Ignore) || Physics.SphereCast(mid, 0.35f, (to - mid).normalized, out hit, (to - mid).magnitude, Solid, QueryTriggerInteraction.Ignore) ? "FAIL " + hit.collider.name : "ok")); }
            yield return UseAll(money, "[E]  Parayı çantaya at", "Parayı çantaya doldur", 0f, i => { piles[i].SetActive(false); G.AddMoney(0f, false); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f); }, "PARA", 3f);
            yield return Talk(Kaan, "Çanta doldu! Altınlar kalsın, onlarla koşulmaz!");
        }

        IEnumerator KasaAcilis()
        {
            Kaan.At(B(1.6f, 7.4f), 0f); Nomi.At(B(-0.6f, 7f), 0f);
            StoryCam.Move(B(2.6f, 5.2f, 1.1f), B(2f, 4.6f, 1.6f), () => B(0f, 12f, 1.9f), 4f, 50f, 1.5f);
            float t = 0f;
            while (t < 1f) { t += Skipping ? 1f : Time.deltaTime / 1.8f; vaultDoor.transform.rotation = Quaternion.Euler(0f, Mathf.SmoothStep(0f, 105f, t), 0f); yield return null; }
            CloseVault(true);
            yield return Say(Nomi, "Açıldı... Vallahi açıldı!", Kaan);
            yield return Say(Kaan, "Ortaklık işe yarıyormuş. Doldur çantaları!", Nomi);
        }

        // ================================================================ 3. out and away
        static Vector3 escapeCar; static float escapeYaw; static readonly List<Vector3> escape = new List<Vector3>(); static Vector3 rampAt; static float rampYaw;
        /// <summary>The way home, and the straightest stretch in its second half for the jump.</summary>
        static void PlanEscape()
        {
            if (escape.Count > 0) return;
            escapeCar = Kerb(B(8f, -44f), out escapeYaw);
            Vector3 home = HomeDoor;
            escape.AddRange(Streets(escapeCar, home));
            if (Vector3.Dot(Fwd(escapeYaw), escape[Mathf.Min(5, escape.Count - 1)] - escape[0]) < 0f) escapeYaw += 180f;
            float len = Length(escape), best = 1e9f; rampAt = escape[escape.Count / 2];
            for (float m = len * 0.5f; m < len * 0.88f; m += 8f)
            {
                float y0, y1, y2, y3; Vector3 a = Along(escape, m, out y0); Along(escape, m + 30f, out y1); Along(escape, m + 60f, out y2); Along(escape, m - 35f, out y3);
                float bend = Mathf.Abs(Mathf.DeltaAngle(y0, y1)) + Mathf.Abs(Mathf.DeltaAngle(y0, y2)) + Mathf.Abs(Mathf.DeltaAngle(y0, y3));
                if (bend < best) { best = bend; rampAt = a; rampYaw = y0; }
            }
            Debug.Log("[Story] escape " + len + " m, ramp " + rampAt + " yaw " + rampYaw + " bend " + best + " home " + home);
        }

        Transform ramp;
        /// <summary>Road works with a ramp over them: the car flies, the pursuers pile up.</summary>
        void BuildRamp(Vector3 at, float yaw)
        {
            at = Land(at);
            ramp = StuntJumps.StoryRamp(at, yaw); Keep(ramp.gameObject);
            Color o = new Color(1f, 0.45f, 0.1f), w = new Color(0.95f, 0.95f, 0.92f);
            for (int i = -6; i <= 6; i++)
                for (int k = 0; k < 2; k++)
                {
                    if (k == 0 && Mathf.Abs(i) < 2) continue;   // the gap in front of the ramp
                    Vector3 p = Land(at + Right(yaw) * i * 2.1f + Fwd(yaw) * (k == 0 ? -1f : 16f));
                    Box(p + Vector3.up * 0.5f, new Vector3(2f, 1f, 0.6f), i % 2 == 0 ? o : w, yaw);
                }
            for (int s = -1; s <= 1; s += 2) Box(Land(at + Right(yaw) * s * 4.2f + Fwd(yaw) * -3f) + Vector3.up * 1.6f, new Vector3(0.3f, 0.3f, 0.3f), new Color(1f, 0.7f, 0.1f), yaw, false, true);
        }

        void KacisDuzen() { G.DayNight.SetTime(13.1f); CloseVault(true); if (actors.Count == 0) Crowd(true); Kaan.At(B(1f, -6f), 180f); Nomi.At(B(-1.2f, -5f), 180f); }

        IEnumerator SoygunKacis()
        {
            PlanEscape(); Stars(3); Mate.Follow(); Arm(60);
            Vehicle car = Car("sport", escapeCar, escapeYaw, new Color(0.05f, 0.05f, 0.07f));
            Vehicle p1 = Car("police", Land(B(-9f, -38f)) + Vector3.up * 0.4f, 60f), p2 = Car("police", Land(B(13f, -37f)) + Vector3.up * 0.4f, -50f);
            p1.hold = p2.hold = true;
            for (int i = 0; i < 4; i++) Foe(B(-10f + i * 6.5f, -35f), true, "pistol", 70f).damage = 4f;
            Chat(Kaan, "Araba dışarıda, kapının önündeki spor! Koş!", Nomi, "Benim araba öbür sokakta kaldı, boş ver onu!");
            yield return GetIn(car, "Kaçış arabasına bin");
            float wait = Time.time + 3f;
            while (!Mate.Riding && Time.time < wait) yield return null;
            if (!Mate.Riding) Mate.Ride(car);
            foreach (StoryFoe f in foes) if (f != null && !f.IsDead) Destroy(f.gameObject, 6f);
            foes.Clear();
            MustLive(car, "Araba parçalandı.");
            BuildRamp(rampAt, rampYaw); ClearTraffic(rampAt, 90f);
            float y; for (int i = 0; i < 3; i++) { Vector3 q = car.transform.position - Fwd(escapeYaw) * (34f + i * 11f); q = Kerb(q, out y); Chaser("police", q, escapeYaw).lag = 9f + i * 5f; }
            Chat(Nomi, "Peşimizdeler! Bas gaza, bas!", Kaan, "Sen arkaya bak, ben yola bakıyorum!", Nomi, "Üç araba! Bu herifler iyi sürüyor!", Kaan, "İleride yol çalışması var. Ortasında da rampa.", Nomi, "Aklından geçeni yapmayacaksın değil mi?", Kaan, "Kemerini tak ortak.", Nomi, "Ortak mı? Daha adını bilmiyorum!");
            Text("Polisten kaç: rotayı takip et, rampadan atla"); Goal(rampAt, "RAMPA"); Waypoint.Set(rampAt);
            bool more = false; float t0 = Time.time, clear = 0f;
            while (true)
            {
                CatchCheck();
                Vector3 l = Quaternion.Inverse(Quaternion.Euler(0f, rampYaw, 0f)) * (At - rampAt);
                if (Mathf.Abs(l.x) < 60f && l.z > 24f && l.z < 110f && FlatDist(At, rampAt) < 110f) break;
                if (!more && FlatDist(At, escapeCar) > Length(escape) * 0.2f) { more = true; for (int i = 0; i < 2; i++) { Vector3 q; float qy; if (TrailBehind(50f + i * 14f, out q, out qy, false)) Chaser("police", q, qy).lag = 16f + i * 4f; } if (!auto) Subtitles.Say("Nomi", "İki tane daha geldi!", CNomi, StoryLineSecs); }
                if (Time.time > clear) { clear = Time.time + 2f; if (FlatDist(At, rampAt) < 220f) ClearTraffic(rampAt, 60f); }
                foreach (StoryChaser c in chasers) if (c != null && !c.stopped && FlatDist(c.transform.position, rampAt) < 13f && Vector3.Dot(At - rampAt, Fwd(rampYaw)) > 8f) { c.stopped = true; VFX.Impact(c.transform.position + Vector3.up, Vector3.up, new Color(0.8f, 0.8f, 0.8f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, c.transform.position, 1f); }
                if (QaDrives) QaDrive(escape); else if (auto && Time.time - t0 > 8f) QaGo(rampAt + Fwd(rampYaw) * 40f, null, 0);
                yield return null;
            }
            Vehicle.QaThrottle = 0f; HideGoal(); foreach (StoryChaser c in chasers) if (c != null) c.stopped = true;
            if (AudioManager.I != null) { AudioManager.I.PlaySfx2D(Sfx.CarCrash, 0.7f); AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f); }
            Stars(0); DropChasers();
            StoryUI.Get.Card("KURTULDUN", "POLİS ARKADA KALDI", 2.6f);
            Chat(Nomi, "UÇTUK! Vallahi uçtuk! Sen delisin!", Kaan, "Arkana bak, hepsi üst üste bindi.", Nomi, "Ellerim titriyor... Nereye gidiyoruz?", Kaan, "Bana. Sahil Apartmanı, beşinci kat. Kimse orada aramaz.");
            float hy; Vector3 hk = Kerb(HomeDoor, out hy);
            yield return Reach(hk, 14f, "Kaan'ın evine git", "EV", 1);
            MustLive(null, "");
            yield return GetOut("Arabadan in");
        }

        // ================================================================ 4. the first evening
        static Vector3 Flat(float x, float z) { return Home.StoryPoint(4, new Vector3(x, 0.06f, z)); }
        void EvDuzen() { G.DayNight.SetTime(18.5f); Home.StoryEnter(4); Kaan.At(Flat(1.2f, 7.4f), 160f); Nomi.At(Flat(2.6f, 6.3f), 0f); }

        IEnumerator EvSahne()
        {
            yield return FadeOut(0.6f);
            EvDuzen();
            yield return Scene(EvFilm());
            yield return FadeOut(0.5f);
            Home.StoryExit();
            G.DayNight.SetTime(20f);
        }

        IEnumerator EvFilm()
        {
            StoryUI.Get.Card("KAAN'IN EVİ", "SAHİL APARTMANI  ·  DAİRE 5", 3f);
            Nomi.At(Flat(2.6f, 6.15f), 0f); Nomi.Clip("sit_relax").Sit(true);
            Kaan.At(Flat(0.9f, 7.6f), 120f); Kaan.Clip("arms_crossed"); Kaan.Face(Nomi);
            Box(Flat(2.8f, 6.8f) + Vector3.up * 0.62f, new Vector3(0.8f, 0.24f, 0.45f), new Color(0.13f, 0.15f, 0.12f), 12f, false);
            StoryCam.Move(Flat(-1.8f, 9.4f) + Vector3.up * 2.1f, Flat(-0.9f, 8.9f) + Vector3.up * 1.7f, () => Flat(2.2f, 6.6f) + Vector3.up * 0.9f, 7f, 52f, 0.8f);
            FadeIn();
            yield return 2.6f;
            yield return Say(Nomi, "Ben hâlâ inanamıyorum. Banka. Rampa. Uçan araba.", Kaan);
            yield return Say(Kaan, "Ben de inanamıyorum: bu kadar paranın yanında oturup halıya bakıyorsun.", Nomi);
            yield return Say(Nomi, "Güzel halı. Ben Nomi bu arada.", Kaan);
            yield return Say(Kaan, "Kaan. Memnun oldum. Silah doğrultmak gibi olmasın ama iyi nişancısın.", Nomi);
            yield return Say(Nomi, "Sen de iyi sürüyorsun. Levyeyle kasa açmaya kalkan birine göre baya iyi.", Kaan);
            yield return Say(Kaan, "O levye rahmetli dedemden kalma, laf ettirmem.", Nomi);
            Nomi.Play("laugh");
            yield return Say(Nomi, "Neden banka? Yani... neden sen?", Kaan);
            yield return Say(Kaan, "Tamirhanem vardı. Banka krediyi geri çekti, dükkân gitti, bir haftada. Ben de gidip geri alayım dedim.", Nomi);
            yield return Say(Nomi, "Benimki de aynı banka. Annemin hastane borcu. O gitti, borcu kaldı.", Kaan);
            yield return 0.6f;
            yield return Say(Kaan, "...Başın sağ olsun.", Nomi);
            yield return Say(Nomi, "Sağ ol. Bugün içeride bir an sırtımı sana döndüm. Tanımadığım birine. Hiç yapmam.", Kaan);
            yield return Say(Kaan, "Ben de yapmam. Ama yaptık, yaşıyoruz. Demek ki tek başına olmuyormuş bu işler.", Nomi);
            yield return Say(Nomi, "Teklif mi ediyorsun?", Kaan);
            yield return Say(Kaan, "Yarı yarıya. Kimseye zarar vermek yok, parası çok olandan alırız. Ortak mıyız?", Nomi);
            Nomi.Sit(false); Nomi.Clip(null); Nomi.At(Flat(1.8f, 7.7f), 270f); Kaan.At(Flat(0.8f, 7.7f), 90f); Kaan.Clip(null);
            StoryCam.Set(() => Flat(1.3f, 9.6f) + Vector3.up * 1.4f, () => Flat(1.3f, 7.7f) + Vector3.up * 1.3f, 42f, 0.6f);
            yield return Say(Nomi, "~Ortağız.");
            yield return Say(Kaan, "~Ortağız. Kalk, geç oldu. Seni bırakırdım ama araba dikkat çeker.");
            yield return Say(Nomi, "~Yürürüm. Benim araba zaten bankanın önünde kaldı. Herhalde polis çekmiştir.");
            yield return 0.4f;
        }

        IEnumerator NomiEve()
        {
            Kaan.At(HomeDoor, HomeYaw); Nomi.At(HomeDoor + Right(HomeYaw) * 1.6f + Fwd(HomeYaw) * 1f, HomeYaw);
            Pl.SetScripted(false);
            StoryUI.Get.Fade(0f, 0.8f);
            yield return Talk(Kaan, "Dikkat et kendine. Yarın konuşuruz.");
            yield return FlyTo(1);
            Mate.Free();
            G.TipOnce("storyswitch", "Artık Nomi'sin. Görev dışında [ALT] ile Kaan ve Nomi arasında geçiş yapabilirsin.", "Artık Nomi'sin. Görev dışında ALT tuşuyla iki karakter arasında geçiş yapabilirsin.");
            Chat(Nomi, "Yarı yarıya... Önce elektriği öderim. Sonra su, sonra kira.", Nomi, "Belki ilk defa ay sonunu düşünmeden uyurum.", Nomi, "Kaan. Fena biri değil. Levyeyi saymazsak.");
            yield return Reach(NomiDoor, 5f, "Evine yürü", "NOMI'NİN EVİ", 0);
        }

        // ================================================================ Haciz
        IEnumerator HacizSahne() { if (G.InVehicle) Pl.ForceExitVehicle(); yield return Scene(HacizFilm()); }
        IEnumerator HacizFilm()
        {
            Vector3 d = NomiDoor; G.DayNight.SetTime(20.6f);
            // the wall is on the side of the shop's middle
            ShopInstance best = null; foreach (ShopInstance s in G.City.Shops) if (s.entrance == d) best = s;
            float yaw = best != null ? YawTo(d, best.center) : 0f;
            Vector3 st = Land(d - Fwd(yaw) * 0.6f); Nomi.At(st, yaw); Kaan.At(Land(HomeDoor), HomeYaw);
            RaycastHit h; Vector3 wall = d + Fwd(yaw) * 1.2f; if (Physics.Raycast(st + Vector3.up * 1.5f, Fwd(yaw), out h, 6f, Solid, QueryTriggerInteraction.Ignore)) wall = h.point;
            Vector3 note = new Vector3(wall.x, st.y + 1.55f, wall.z) - Fwd(yaw) * 0.04f;
            if ((note - st).magnitude > 2.4f) { st = Land(note - Fwd(yaw) * 1.3f - Vector3.up * 1.5f); Nomi.At(st, yaw); }
            Box(note, new Vector3(0.42f, 0.58f, 0.02f), new Color(0.97f, 0.95f, 0.88f), yaw, false);
            Box(note + Vector3.up * 0.17f - Fwd(yaw) * 0.012f, new Vector3(0.34f, 0.09f, 0.01f), new Color(0.8f, 0.08f, 0.08f), yaw, false);
            for (int i = 0; i < 4; i++) Box(note + Vector3.up * (0.06f - i * 0.07f) - Fwd(yaw) * 0.012f, new Vector3(0.3f, 0.018f, 0.01f), new Color(0.25f, 0.25f, 0.28f), yaw, false);
            StoryCam.Set(() => st - Fwd(yaw) * 2.6f + Right(yaw) * 1.1f + Vector3.up * 1.7f, () => note, 48f, 0.9f);
            yield return 1.2f;
            yield return Say(Nomi, "~Bu ne? Kapıma bir şey yapıştırmışlar.");
            StoryCam.Move(note - Fwd(yaw) * 1.5f + Right(yaw) * 0.3f, note - Fwd(yaw) * 0.95f, () => note, 3f, 40f, 0.5f);
            StoryUI.Get.Card("HACİZ İHBARNAMESİ", "Borç ödenmedi. Daire 48 saat içinde boşaltılacaktır.", 4.6f);
            yield return 4.4f;
            Nomi.Turn(st - Fwd(yaw) * 3f); Nomi.Clip("cower");
            yield return Say(Nomi, "Kırk sekiz saat... Annemin evi burası. Duvarında hâlâ boyumu ölçtüğü çizgiler var.");
            yield return 1f;
            Nomi.Clip("angry_shout"); StoryCam.Jolt(0.5f);
            yield return Say(Nomi, "ALLAH KAHRETSİN! Kahretsin sizi de, bankanızı da!");
            Nomi.Turn(note); Nomi.Clip(null); Nomi.Play("kick"); if (AudioManager.I != null && !Skipping) AudioManager.I.PlaySfx(Sfx.Door, st, 1f);
            yield return 1.2f;
            Nomi.Turn(st - Fwd(yaw) * 3f); Nomi.Clip("phone_talk");
            yield return Say(Nomi, "Kaan? Uyudun mu? ...Yok, iyi değilim. Evi alıyorlar.");
            StoryCam.Set(() => Kaan.Pos + Fwd(HomeYaw) * 2.4f + Right(HomeYaw) * 0.7f + Vector3.up * 1.5f, () => Kaan.Head, 40f, 0.6f);
            Kaan.Clip("phone_talk");
            yield return Say(Kaan, "~Bekleme orada. Çantanı al, bana gel. Konuşuruz.");
        }

        IEnumerator HacizYuru()
        {
            Chat(Nomi, "Bir çanta. Yirmi altı yıl, bir çantaya sığdı.", Nomi, "Onlardan her kuruşunu geri alacağım.");
            yield return Reach(HomeDoor, 5f, "Kaan'ın evine git", "KAAN", 0);
        }

        static Vector3 Hall(float x, float z) { return Home.StoryPoint(-1, new Vector3(x, 0.06f, z)); }
        IEnumerator HacizKoridor()
        {
            yield return FadeOut(0.5f);
            Home.StoryEnter(-1); G.DayNight.SetTime(21.2f);
            yield return Scene(KoridorFilm());
            yield return FadeOut(0.5f);
            Home.StoryEnter(4);
            yield return Scene(KanepeFilm());
            yield return FadeOut(0.6f);
            CharacterSwitch.StorySet(0); G.DayNight.SetTime(8.5f);
            Home.StoryEnter(4); Kaan.At(Flat(0.2f, 6.4f), 180f);
            StoryUI.Get.Fade(0f, 1f);
            G.Notify("Yatağa yatınca kayıt slotları açılır. Dışarıda turuncu işaret sıradaki görevdir.", UITheme.Cyan);
        }

        IEnumerator KoridorFilm()
        {
            float d6 = HomeManager.StoryDoorX(5), d5 = HomeManager.StoryDoorX(4);
            Kaan.At(Hall(d5 + 0.2f, 2.1f), 120f); Nomi.At(Hall(d5 + 2.2f, 1.5f), 300f); Nomi.Prop("canta");
            StoryActor kapici = Amca("Rıfat Efendi", Hall(d6 + 2.6f, 1.7f), 270f, 41);
            StoryCam.Move(Hall(d5 - 3.2f, 0.6f) + Vector3.up * 1.7f, Hall(d5 - 2.2f, 0.7f) + Vector3.up * 1.6f, () => Hall(d6, 1.8f) + Vector3.up * 1.2f, 6f, 54f, 0.7f);
            FadeIn();
            yield return 1.4f;
            yield return Say(Kaan, "Gel. Anlat.", Nomi);
            yield return Say(Nomi, "Anlatacak bir şey yok. Kırk sekiz saat verdiler. Bugünkü para borcun yarısına bile yetmiyor.", Kaan);
            Nomi.Turn(Hall(d6, 3.2f));
            yield return Say(Nomi, "Bu kapının arkası neden karanlık? Daire 6.", Kaan);
            yield return Say(kapici, "Boş orası evladım. Deniz görür, balkonu var. Sahibi satıyor.", Nomi);
            Nomi.Face(kapici);
            yield return Say(Nomi, "Deniz mi görüyor?", kapici);
            yield return Say(kapici, "Hem de nasıl. Sabah güneş salona doğar. Yalnız fiyatı da öyle: yüz yirmi bin dolar, pazarlıksız.", Nomi);
            yield return Say(Nomi, "Yüz yirmi bin... Tamam. Güzel hayaldi.", kapici);
            Nomi.Face(Kaan);
            yield return Say(Kaan, "Hayal değil. Beraber toplarız. Soygun yapalım, iş çevirelim. Sen planla, ben süreyim.", Nomi);
            yield return Say(Nomi, "O zamana kadar nerede kalacağım? Arabam bile yok, arabada bile yatamam.", Kaan);
            yield return Say(Kaan, "Benim kanepede. Biraz kısa ama idare eder.", Nomi);
            yield return Say(Nomi, "...Niye yapıyorsun bunu?", Kaan);
            yield return Say(Kaan, "Ortak dedik ya. Ortak, kanepeyi de paylaşır.", Nomi);
        }

        IEnumerator KanepeFilm()
        {
            Nomi.At(Flat(2.2f, 6.15f), 0f); Nomi.Clip("sit_relax").Sit(true); Kaan.At(Flat(0.4f, 5.2f), 70f);
            StoryCam.Move(Flat(1f, 9.2f) + Vector3.up * 1.5f, Flat(1.6f, 8.6f) + Vector3.up * 1.2f, () => Nomi.Head, 9f, 44f, 0.5f);
            FadeIn();
            yield return Say(Kaan, "~Yastık, yorgan. Sabah çay benden.");
            yield return Say(Nomi, "~Kaan... Sağ ol.");
            yield return Say(Kaan, "~Uyu hadi. Yarın büyük gün. Liste yaparız.");
            yield return Say(Nomi, "~Bir numaraya yazıyorum: Daire 6.");
            yield return 1f;
        }
    }
}
