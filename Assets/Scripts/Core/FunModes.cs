using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// 7.10, the crazy modes (phone > Çılgın Modlar): Moon gravity, a giant or a tiny player, the mirrored city, reading minds, playing as an animal and
    /// paint balls instead of bullets. Only offline and outside of the story; nothing of it is written into the save.
    /// </summary>
    public class FunModes : MonoBehaviour
    {
        public enum Beast { None, Dog, Cat, Gull }
        public static FunModes I; static GameManager G { get { return GameManager.I; } } static PlayerController Pl { get { return GameManager.I.Player; } }
        /// <summary>Size of the player now (1 = normal); the camera reads it.</summary>
        public static float Scale = 1f;
        public static bool Mirror, Minds, Paint; public static Beast Animal7 = Beast.None; static float want = 1f, moon, big;
        public static bool Moon { get { return moon > 0f; } } public static bool Giant { get { return want > 1.5f; } } public static bool Tiny { get { return want < 0.9f; } }
        public static bool IsAnimal { get { return Animal7 != Beast.None; } }
        /// <summary>Nothing hurts a giant's, a mouse's or an animal's knees.</summary>
        public static bool SoftFall { get { return Scale > 1.05f || Scale < 0.95f || IsAnimal; } }
        /// <summary>Height of the eyes and distance of the camera compared with a normal person.</summary>
        public static float View { get { return IsAnimal ? 0.42f : Scale; } }
        public static float Stride { get { return Animal7 == Beast.Dog ? 1.3f : Animal7 == Beast.Cat ? 1.15f : Scale > 1.05f ? Mathf.Lerp(1f, 3.4f, (Scale - 1f) / 8f) : Mathf.Lerp(0.42f, 1f, Mathf.InverseLerp(0.22f, 1f, Scale)); } }
        public static float Leap { get { return Animal7 == Beast.Cat ? 1.35f : Scale > 1.05f ? Mathf.Lerp(1f, 1.9f, (Scale - 1f) / 8f) : Mathf.Lerp(0.72f, 1f, Mathf.InverseLerp(0.22f, 1f, Scale)); } }
        /// <summary>Why the modes cannot be used now, or null.</summary>
        public static string Closed { get { if (G == null || G.Player == null || G.Phase != GamePhase.Playing) return "Önce oyuna gir."; if (G.OnlineMode) return "Online'dayken çılgın modlar kapalı."; if (StoryMode.Locked || StoryMode.InMission) return "Hikâyenin içindeyken çılgın modlar kapalı. Serbest oyunda dene!"; return null; } }

        public static void Attach(GameObject host) { if (I == null) { I = host.AddComponent<FunModes>(); host.AddComponent<Feel>(); host.AddComponent<StreetPlus>(); host.AddComponent<News>(); } }
        void OnDestroy() { if (I == this) { AllOff(false); I = null; } RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }
        void Awake() { RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; earth = Physics.gravity.y; if (earth > -1f) earth = -9.81f; }

        // ------------------------------------------------------------------ switches
        static float earth = -9.81f;
        static void Tell(string s, Color c) { if (G != null) G.Notify(s, c); }
        public static bool May() { string no = Closed; if (no != null) { Tell(no, UITheme.Muted); return false; } return true; }
        public static void SetMoon(bool on) { if (on && !May()) return; moon = on ? 600f : 0f; Cheats.Gravity = on ? 0.17f : 1f; Physics.gravity = new Vector3(0f, on ? earth * 0.17f : earth, 0f); Tell(on ? "AY YER ÇEKİMİ: 10 dakika boyunca zıpla!" : "Yer çekimi normale döndü.", UITheme.Cyan); if (on) News.Now("Bilim insanları şaşkın: şehirde yer çekimi bir anda azaldı!"); }
        public static void SetSize(float s)
        {
            if (s != 1f && !May()) return; if (s > 1.5f) { if (G.InVehicle || Indoors) { Tell("Dev olmak için dışarı çık ve arabadan in.", UITheme.Muted); return; } RaycastHit h; if (Physics.SphereCast(Pl.transform.position + Vector3.up * 1.4f, 1.2f, Vector3.up, out h, 16f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { Tell("Üstün kapalı. Açık bir yere geç, sonra büyü.", UITheme.Muted); return; } }
            if (s != 1f && IsAnimal) SetBeast(Beast.None); want = s; big = s > 1.5f ? 300f : 0f; Tell(s > 1.5f ? "DEV OLDUN! 5 dakikan var. Bastığın yere dikkat et." : s < 0.9f ? "Fare kadar küçüldün. Kaldırım artık dağ gibi!" : "Normal boyuna döndün.", UITheme.Cyan);
            if (s > 1.5f) News.Now("SON DAKİKA: Şehirde bina boyunda biri geziyor! Görenler telefonuna sarıldı.");
        }
        public static void SetMirror(bool on) { if (on && !May()) return; Mirror = on; Camera c = CameraRig.Instance != null ? CameraRig.Instance.Cam : null; if (!on && c != null) c.ResetProjectionMatrix(); Tell(on ? "AYNA ŞEHİR: sağ sol oldu, sol sağ oldu." : "Şehir düzeldi.", UITheme.Cyan); }
        public static void SetMinds(bool on) { if (on && !May()) return; Minds = on; Tell(on ? "Zihin okuma açık: insanlara yaklaş, ne düşündüklerini gör." : "Zihin okuma kapandı.", UITheme.Cyan); }
        public static void SetPaint(bool on) { if (on && !May()) return; if (on && Calm.On) { Tell("Şiddetsiz mod açık: silahlar kapalı.", UITheme.Muted); return; } Paint = on; Tell(on ? "BOYALI TOP: silahlar boya atar, kimsenin canı yanmaz." : "Silahlar normale döndü.", UITheme.Cyan); }
        public static void SetBeast(Beast b)
        {
            if (b != Beast.None && !May()) return; if (b != Beast.None && (G.InVehicle || Indoors || Pl.FunSeat != null)) { Tell("Hayvan olmak için dışarı çık.", UITheme.Muted); return; }
            if (I == null) return; I.Undress(); if (b != Beast.None) { want = 1f; big = 0f; } Animal7 = b; if (b == Beast.None) { Tell("Yeniden insansın.", UITheme.Cyan); return; }
            if (Pl.Combat != null) Pl.Combat.Equip("fist"); I.Dress(b); Tell(b == Beast.Dog ? "HAV! Artık köpeksin. Tıkla: havla." : b == Beast.Cat ? "MİYAV! Artık kedisin. Tıkla: miyavla." : "Martı oldun! Boşluk: yüksel, C: alçal. Tıkla: bağır.", UITheme.Cyan);
        }
        public static void AllOff(bool say = true)
        {
            if (Moon) { moon = 0f; Cheats.Gravity = 1f; Physics.gravity = new Vector3(0f, earth, 0f); } want = 1f; big = 0f; Minds = Paint = false; if (Mirror) { Mirror = false; Camera c = CameraRig.Instance != null ? CameraRig.Instance.Cam : null; if (c != null) c.ResetProjectionMatrix(); } if (IsAnimal && I != null) { I.Undress(); Animal7 = Beast.None; }
            if (say) Tell("Bütün çılgın modlar kapandı.", UITheme.Cyan);
        }
        static bool Indoors { get { return InteriorManager.I != null && InteriorManager.I.Inside || ShopPortals.Inside; } }
        /// <summary>The line at the top: what is on, and for how long.</summary>
        public static string Line()
        {
            string s = ""; Action<string> a = x => s += (s == "" ? "" : "   ·   ") + x; if (Calm.On) a("☮ ŞİDDETSİZ"); if (Moon) a("AY ÇEKİMİ " + Clock(moon)); if (Giant) a("DEV " + Clock(big)); if (Tiny) a("MİNİK"); if (Mirror) a("AYNA"); if (Minds) a("ZİHİN OKUMA"); if (Paint) a("BOYALI TOP"); if (IsAnimal) a(Animal7 == Beast.Dog ? "KÖPEK" : Animal7 == Beast.Cat ? "KEDİ" : "MARTI"); return s;
        }
        static string Clock(float t) { int i = Mathf.CeilToInt(t); return i / 60 + ":" + (i % 60).ToString("00"); }

        // ------------------------------------------------------------------ every frame
        float step = -1f, crushAt, scareAt, radius0; bool stopped;
        void Update()
        {
            if (G == null || G.Player == null) return; if (G.Phase == GamePhase.Menu || G.OnlineMode || StoryMode.Locked || StoryMode.InMission) { if (!stopped) { stopped = true; AllOff(false); Scale = 1f; Size(1f); } return; } stopped = false; if (G.Phase != GamePhase.Playing) return; float dt = Time.deltaTime;
            if (moon > 0f) { moon -= dt; if (moon <= 0f) SetMoon(false); else if (Cheats.Gravity > 0.9f) SetMoon(false); }
            if (big > 0f) { big -= dt; if (big <= 0f) SetSize(1f); }
            float to = G.InVehicle || Indoors || Pl.FunSeat != null || Pl.IsSwimming ? 1f : want; if (Mathf.Abs(Scale - to) > 0.001f) { float k = to < Scale && to == 1f && Indoors ? 1e3f : 3.2f * Mathf.Max(0.35f, Scale); Scale = Mathf.MoveTowards(Scale, to, k * dt); Size(Scale); }
            if (Scale > 3f) Tread(); if (IsAnimal) Live(dt); if (Minds) Read(dt); else if (box != null && box.activeSelf) box.SetActive(false);
        }
        void Size(float s)
        {
            if (Pl == null) return; CharacterController c = Pl.GetComponent<CharacterController>(); if (c == null) return; if (step < 0f) { step = c.stepOffset; radius0 = c.radius; } if (Mathf.Approximately(Pl.transform.localScale.x, s)) return;
            c.stepOffset = Mathf.Min(step, 0.05f); Pl.transform.localScale = Vector3.one * s; c.stepOffset = s > 1f ? Mathf.Min(step * s, c.height * 0.9f) : step * s; if (s > 1.05f) c.radius = radius0 * Mathf.Lerp(1f, 0.7f, (s - 1f) / 8f); else c.radius = radius0;
        }
        /// <summary>The steps of the giant: the ground shakes, cars jump aside, people run or film.</summary>
        void Tread()
        {
            Vector3 p = Pl.transform.position; if (!Pl.StandingStill && Time.time > crushAt) { crushAt = Time.time + (Pl.IsSprinting ? 0.34f : 0.55f); if (CameraRig.Instance != null) CameraRig.Instance.Shake(0.12f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Land, 0.9f, 0.55f); Feel.Dust(p, 1.6f); }
            float reach = Scale * 0.55f; foreach (Vehicle v in Vehicle.All) { if (v == null || v.rb == null || v == Pl.CurrentVehicle) continue; Vector3 d = v.transform.position - p; if (Mathf.Abs(d.y) > 4f) continue; d.y = 0f; if (d.sqrMagnitude > reach * reach || Pl.StandingStill || v.rb.isKinematic) continue; if (v.rb.linearVelocity.y > 2f) continue; v.rb.linearVelocity = d.normalized * 9f + Vector3.up * 6.5f; v.rb.angularVelocity = UnityEngine.Random.onUnitSphere * 2.2f; v.TakeDamage(6f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.CarCrash, v.transform.position, 0.6f); }
            if (Time.time < scareAt || G.Npcs == null) return; scareAt = Time.time + 1.2f; int n = 0; foreach (Pedestrian q in G.Npcs.pedestrians) { if (q == null || q.IsDead) continue; float d = (q.transform.position - p).sqrMagnitude; if (d < 24f * 24f) q.RunFrom(p); else if (d < 75f * 75f && n < 4 && UnityEngine.Random.value < 0.25f && q.FilmThat(p)) n++; }
        }

        // ------------------------------------------------------------------ mirror
        static bool Main7(Camera c) { return Mirror && CameraRig.Instance != null && c == CameraRig.Instance.Cam; }
        static void Before(ScriptableRenderContext x, Camera c) { if (Main7(c)) GL.invertCulling = true; }
        static void After(ScriptableRenderContext x, Camera c) { if (Main7(c)) GL.invertCulling = false; }
        /// <summary>Called by the camera when its field of view is set.</summary>
        public static void Flip(Camera c) { if (!Mirror || c == null) return; c.ResetProjectionMatrix(); c.projectionMatrix = c.projectionMatrix * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)); }
        void LateUpdate() { if (Mirror && CameraRig.Instance != null) Flip(CameraRig.Instance.Cam); if (IsAnimal && Pl != null && Pl.Avatar != null && beast != null && Pl.Avatar.gameObject.activeSelf) Pl.Avatar.gameObject.SetActive(false); }

        // ------------------------------------------------------------------ animal
        Animal beast; Bird gull; float voiceAt, petAt; Vector3 last;
        void Dress(Beast b)
        {
            Transform t = Pl.transform; if (b == Beast.Gull) { gull = Bird.Create(t.position, new System.Random(5)); gull.enabled = false; gull.transform.SetParent(t, false); gull.transform.localPosition = Vector3.up * 0.5f; gull.transform.localRotation = Quaternion.identity; gull.transform.localScale = Vector3.one * 1.25f; }
            else { beast = Animal.Create(b == Beast.Dog ? Animal.Kind.Dog : Animal.Kind.Cat, t.position, b == Beast.Dog ? 11 : 4); beast.enabled = false; beast.owned = true; foreach (Collider c in beast.GetComponentsInChildren<Collider>()) Destroy(c); Rigidbody r = beast.GetComponent<Rigidbody>(); if (r != null) Destroy(r); beast.transform.SetParent(t, false); beast.transform.localPosition = Vector3.zero; beast.transform.localRotation = Quaternion.identity; }
            if (Pl.Avatar != null) Pl.Avatar.gameObject.SetActive(false); if (Pl.Combat != null) Pl.Combat.SetVisible(false); last = t.position;
        }
        void Undress() { if (beast != null) Destroy(beast.gameObject); if (gull != null) Destroy(gull.gameObject); bool was = beast != null || gull != null; beast = null; gull = null; if (was && Pl != null && Pl.CurrentVehicle == null) { if (Pl.Avatar != null) Pl.Avatar.gameObject.SetActive(true); if (Pl.Combat != null) Pl.Combat.SetVisible(true); } }
        void Live(float dt)
        {
            if (G.InVehicle || Indoors) { SetBeast(Beast.None); return; } if (Pl.Avatar != null && Pl.Avatar.gameObject.activeSelf) Pl.Avatar.gameObject.SetActive(false);
            Vector3 d = (Pl.transform.position - last) / Mathf.Max(0.001f, dt); last = Pl.transform.position; float sp = new Vector2(d.x, d.z).magnitude; if (beast != null) beast.Puppet(dt, sp > 0.4f, sp > 6.5f); if (gull != null) gull.Puppet(dt, flying ? d.y : 0f, flying);
            if (G.CanControl && !G.IsModalOpen && GInput.GetMouseButtonDown(0) && Time.time > voiceAt) { voiceAt = Time.time + 0.7f; if (AudioManager.I != null) AudioManager.I.PlaySfx(Animal7 == Beast.Dog ? Sfx.DogBark : Animal7 == Beast.Cat ? Sfx.Meow : Sfx.Seagull, Pl.transform.position, 1f); }
            if (Time.time < petAt || G.Npcs == null || !Pl.StandingStill) return; petAt = Time.time + 6f; foreach (Pedestrian q in G.Npcs.pedestrians) if (q != null && !q.IsDead && (q.transform.position - Pl.transform.position).sqrMagnitude < 12f) { string[] l = Animal7 == Beast.Gull ? Birds : Pets; Subtitles.Say("Yaya", l[UnityEngine.Random.Range(0, l.Length)], UITheme.Cyan); q.FilmThat(Pl.transform.position); petAt = Time.time + 14f; break; }
        }
        static readonly string[] Pets = { "Ay ne tatlı şey bu!", "Gel oğlum gel, mama ister misin?", "Bunun sahibi yok mu acaba?", "Bir fotoğrafını çekeyim, kıpırdama!", "Pis pis pis... Gel buraya güzelim.", "Bana mı bakıyor o? Bayılırım ben buna!" }, Birds = { "Simidime dokunma!", "Aaa, martı ne kadar yaklaştı!", "Bu martı bana mı bakıyor?", "Uç hadi, uç! Çok güzelsin." };
        static bool flying; static float lift;
        /// <summary>The gull flies: returns true when it moved the player itself.</summary>
        public static bool Fly(PlayerController p, CharacterController cc, Vector3 input, ref float vy)
        {
            if (Animal7 != Beast.Gull) { flying = false; return false; } bool up = GInput.GetKey(KeyCode.Space), down = GInput.GetKey(KeyCode.C) || GInput.GetKey(KeyCode.LeftControl); if (!flying) { if (!up && cc.isGrounded) return false; flying = true; lift = up ? 6f : 0f; }
            float dt = Time.deltaTime, yaw = p.Cam != null ? p.Cam.Yaw : p.transform.eulerAngles.y, pitch = p.Cam != null ? p.Cam.Pitch : 0f, sp = GInput.GetKey(KeyCode.LeftShift) ? 26f : 14f; Vector3 dir = Quaternion.Euler(input.z > 0.1f ? Mathf.Clamp(pitch, -40f, 55f) : 0f, yaw, 0f) * new Vector3(input.x, 0f, input.z); lift = Mathf.MoveTowards(lift, up ? 8f : down ? -9f : -0.4f, dt * 18f);
            float cap = Mathf.InverseLerp(260f, 200f, p.transform.position.y); Vector3 v = dir * sp + Vector3.up * (lift > 0f ? lift * cap : lift); if (v.y > 0f) v.y *= cap; if (p.transform.position.y < Swimmers.SeaTop + 0.6f && Swimmers.OverWater(p.transform.position)) v.y = Mathf.Max(v.y, 1.5f); cc.Move(v * dt); if (dir.sqrMagnitude > 0.05f) { Vector3 f = dir; f.y = 0f; if (f.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(f), 1f - Mathf.Exp(-6f * dt)); }
            vy = 0f; if (cc.isGrounded && !up) { flying = false; vy = -2f; } return true;
        }

        // ------------------------------------------------------------------ minds
        GameObject box; RectTransform[] bub; Text[] bubT; Pedestrian[] whose; float mindAt; readonly Dictionary<int, string> thought = new Dictionary<int, string>();
        static readonly string[] Think =
        {
            "Ocağı kapattım mı ben?", "Akşama ne pişirsem?", "Maaş günü ne zaman gelecek ya...", "Şu mavi olan bana mı bakıyor?", "Keşke bugün pazar olsaydı.", "Bu ayakkabı ayağımı vuruyor.", "Telefonun şarjı yüzde 4. Panik yok.", "Diyete pazartesi başlıyorum. Kesin.", "Anahtarım cebimde mi? Cebimde. Tamam.", "Birisi zihnimi okuyor gibi... Saçmalama.",
            "Otobüs yine geç kalacak.", "Kedime mama almayı unutmayayım.", "Şarkı dilime takıldı, çıkmıyor.", "Sınavım var ve ben geziyorum.", "Acaba ünlü olsam nasıl olurdu?", "Bu yağmur bana özel mi yağıyor?", "Dün gece çok güzel bir rüya gördüm.", "Şu araba ne kadar güzel. Bir gün benim de olacak.", "Merhaba desem mi? Yok, demeyeyim.", "Bir çay olsa da içsek.",
            "Ben bu oyunda yan karakter miyim?", "Geçen hafta da buradan geçmiştim. Galiba hep buradan geçiyorum.", "Spor salonuna üye oldum. Bir kere gittim.", "Annem aramış. 7 kere. Eyvah.", "Şu martı simidime bakıyor.", "Bugün hiç kimse bana çarpmadı. Güzel gün.", "Köpek görsem de sevsem.", "Internet paketim bitti, dünya durdu.", "Acaba uzaylılar bizi izliyor mu?", "Bu sokağı seviyorum. Pencerede çiçekler var.",
            "Düğüne ne giyeceğim ben?", "Yürüyüş yapıyorum, demek ki sağlıklıyım.", "Fırından sıcak ekmek kokusu geliyor.", "Hangi diziyi izlesem bu akşam?", "Saçım nasıl duruyor acaba?", "Ödevi yarın yaparım. Yarın da yarın yaparım.", "Bu şehirde garip şeyler oluyor.", "Kaldırım taşlarına basmadan yürüyorum.", "Dur, ben neye gidiyordum?", "Bugün birine iyilik yapacağım."
        };
        void Read(float dt)
        {
            if (box == null)
            {
                Canvas c = UIFactory.CreateCanvas("ZihinOkuma", 40); c.transform.SetParent(transform, false); box = c.gameObject; bub = new RectTransform[4]; bubT = new Text[4]; whose = new Pedestrian[4]; for (int i = 0; i < 4; i++) { RectTransform r = UIFactory.Panel(c.transform, "Balon" + i, new Color(1f, 1f, 1f, 0.92f), 18f); r.anchorMin = r.anchorMax = new Vector2(0f, 0f); r.pivot = new Vector2(0.5f, 0f); r.sizeDelta = new Vector2(330f, 74f); for (int k = 0; k < 2; k++) { Image o = UIFactory.Img(r, "Nokta", UIFactory.Circle, new Color(1f, 1f, 1f, 0.92f)); RectTransform q = o.rectTransform; q.anchorMin = q.anchorMax = new Vector2(0.5f, 0f); q.sizeDelta = Vector2.one * (k == 0 ? 15f : 9f); q.anchoredPosition = new Vector2(k == 0 ? -8f : -2f, k == 0 ? -12f : -27f); o.raycastTarget = false; } Text t = UIFactory.Label(r, "T", "", 20, new Color(0.1f, 0.12f, 0.2f), TextAnchor.MiddleCenter); t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(14f, 6f); t.rectTransform.offsetMax = new Vector2(-14f, -6f); t.fontStyle = FontStyle.Italic; r.GetComponent<Image>().raycastTarget = false; bub[i] = r; bubT[i] = t; }
            }
            bool show = G.CanControl && !G.IsModalOpen; if (box.activeSelf != show) box.SetActive(show); if (!show) return; Camera cam = CameraRig.Instance != null ? CameraRig.Instance.Cam : Camera.main; if (cam == null || G.Npcs == null) return;
            mindAt -= dt; if (mindAt <= 0f)
            {
                mindAt = 0.25f; for (int i = 0; i < 4; i++) if (whose[i] != null && (whose[i].IsDead || (whose[i].transform.position - Pl.transform.position).sqrMagnitude > 16f * 16f)) whose[i] = null;
                foreach (Pedestrian q in G.Npcs.pedestrians) { if (q == null || q.IsDead || (q.transform.position - Pl.transform.position).sqrMagnitude > 13f * 13f || Array.IndexOf(whose, q) >= 0 || !q.gameObject.activeInHierarchy) continue; for (int i = 0; i < 4; i++) if (whose[i] == null) { whose[i] = q; int id = q.GetHashCode(); string s; if (thought.Count > 300) thought.Clear(); if (!thought.TryGetValue(id, out s)) thought[id] = s = Giant ? "AAAA! DEV! DEV VAR!" : Think[UnityEngine.Random.Range(0, Think.Length)]; bubT[i].text = s; break; } }
            }
            float scale = box.GetComponent<Canvas>().scaleFactor; for (int i = 0; i < 4; i++) { bool on = whose[i] != null; Vector3 p = Vector3.zero; if (on) { p = cam.WorldToScreenPoint(whose[i].transform.position + Vector3.up * 2.05f); on = p.z > 0.6f; } if (bub[i].gameObject.activeSelf != on) bub[i].gameObject.SetActive(on); if (!on) continue; bub[i].anchoredPosition = new Vector2(p.x, p.y) / Mathf.Max(0.01f, scale) + Vector2.up * 30f; bub[i].localScale = Vector3.one * Mathf.Clamp(7f / p.z, 0.55f, 1f); }
        }

        // ------------------------------------------------------------------ paint
        static readonly List<GameObject> splats = new List<GameObject>(); static int nextSplat; static Material[] inks; static Mesh blot;
        static readonly Color[] Inks = { new Color(1f, 0.15f, 0.35f), new Color(0.1f, 0.55f, 1f), new Color(0.2f, 0.9f, 0.3f), new Color(1f, 0.8f, 0.1f), new Color(0.7f, 0.25f, 1f), new Color(1f, 0.45f, 0.1f) };
        public static Color Ink() { return Inks[UnityEngine.Random.Range(0, Inks.Length)]; }
        /// <summary>One paint ball lands here.</summary>
        public static void Splash(RaycastHit h)
        {
            if (h.collider == null) return; int k = UnityEngine.Random.Range(0, Inks.Length); Pedestrian q = h.collider.GetComponentInParent<Pedestrian>(); VFX.Impact(h.point, h.normal, Inks[k]); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Splash, h.point, 0.5f, 1.6f); if (q != null) { q.OnPaint(Inks[k]); return; }
            if (inks == null || inks[0] == null) { inks = new Material[Inks.Length]; for (int i = 0; i < inks.Length; i++) { inks[i] = new Material(MaterialLibrary.Cloth(Inks[i])) { name = "Boya" + i }; } blot = Blot(); }
            GameObject g; if (splats.Count < 160) { g = new GameObject("BoyaLekesi"); g.AddComponent<MeshFilter>().sharedMesh = blot; MeshRenderer r0 = g.AddComponent<MeshRenderer>(); r0.shadowCastingMode = ShadowCastingMode.Off; splats.Add(g); } else { nextSplat = (nextSplat + 1) % splats.Count; g = splats[nextSplat]; if (g == null) { splats.RemoveAt(nextSplat); return; } }
            g.transform.SetParent(null, false); g.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.22f, 0.42f); g.transform.SetPositionAndRotation(h.point + h.normal * 0.012f, Quaternion.LookRotation(h.normal) * Quaternion.Euler(0f, 0f, UnityEngine.Random.value * 360f)); g.GetComponent<MeshRenderer>().sharedMaterial = inks[k]; Vehicle v = h.collider.GetComponentInParent<Vehicle>(); if (v != null) g.transform.SetParent(v.transform, true);
        }
        static Mesh Blot()
        {
            const int N = 40; Vector3[] v = new Vector3[N + 1], n = new Vector3[N + 1]; int[] t = new int[N * 3]; System.Random r = new System.Random(3); n[0] = Vector3.forward; for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N, d = i % 5 == 2 ? 0.8f + 0.35f * (float)r.NextDouble() : 0.5f + 0.12f * (float)r.NextDouble(); v[i + 1] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0f); n[i + 1] = Vector3.forward; t[i * 3] = 0; t[i * 3 + 1] = 1 + i; t[i * 3 + 2] = 1 + (i + 1) % N; } Mesh m = new Mesh { name = "Leke" }; m.vertices = v; m.normals = n; m.uv = new Vector2[N + 1]; m.triangles = t; m.RecalculateBounds(); return m;
        }

        /// <summary>Tests: turns one mode on by name.</summary>
        public static string Qa(string s, float n)
        {
            if (s == "ay") SetMoon(n > 0f); else if (s == "boy") SetSize(n); else if (s == "ayna") SetMirror(n > 0f); else if (s == "zihin") SetMinds(n > 0f); else if (s == "boya") SetPaint(n > 0f); else if (s == "hayvan") SetBeast((Beast)(int)n); else if (s == "kapat") AllOff(); return Line() + " kapali=" + Closed;
        }
    }
}
