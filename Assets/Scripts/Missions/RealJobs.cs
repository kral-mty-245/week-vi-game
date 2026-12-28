using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 7.7: jobs that are really done in the city instead of with buttons on the phone: courier, fire brigade, tow truck, bus driver, pilot, police
    /// and shifts behind the counter of a real shop. One job at a time; each is one coroutine. Offline only.
    /// </summary>
    public class RealJobs : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject g = new GameObject("RealJobs"); DontDestroyOnLoad(g); I = g.AddComponent<RealJobs>(); }
        public static RealJobs I; public static string Now = ""; public static bool Busy { get { return Now.Length > 0; } }

        static GameManager G { get { return GameManager.I; } }
        static PlayerController P { get { return G.Player; } }
        static Vector3 Me { get { return G.Player.transform.position; } }
        static Vehicle Car { get { return G.Player.CurrentVehicle; } }
        readonly List<GameObject> things = new List<GameObject>(); readonly System.Random dice = new System.Random();
        Coroutine run; string line = ""; float clock = -1f, bar = -1f; GameObject beacon; int answer; int earned; string career = "";
        Vehicle towed, tow; Vector3 towDir;

        // ------------------------------------------------------------------ start and stop

        public static bool Handles(string id) { return id != "taxi" || true; }
        public static void Begin(string id)
        {
            if (I == null || G == null || G.Player == null) return; string no = Busy ? "Önce elindeki işi bitir ya da bırak." : G.OnlineMode ? "Bu iş tek kişilik oyunda yapılır." : StoryMode.InMission ? "Görevdeyken işe başlayamazsın." : G.Wanted > 0 ? "Polis peşindeyken iş verilmez." : InteriorManager.I != null && InteriorManager.I.Inside ? "Önce dışarı çık." : null;
            if (no != null) { G.Notify(no, UITheme.Muted); return; }
            CareerDef c = GameData.Career(id); if (c != null && G.Careers != null && !G.Careers.CanWork(id)) { G.Notify("Bu iş için seviye " + c.requiredLevel + " gerekiyor.", UITheme.Bad); return; }
            IEnumerator e = null; switch (id)
            {
                case "delivery": e = I.Courier(false); break;
                case "fixer": e = I.Courier(true); break;
                case "firefighter": e = I.Fire(); break;
                case "tow": e = I.Tow(); break;
                case "bus": e = I.Bus(); break;
                case "pilot": e = I.Pilot(); break;
                case "police_officer": e = I.Police(); break;
                case "mechanic": e = I.Mechanic(); break;
                case "taxi": e = I.Hand("taxi", "Taksin yolun kenarında. Bin, müşteri kendiliğinden gelir."); break;
                case "paramedic": e = I.Hand("ambulance", "Ambulansın yolun kenarında. Bin, çağrı kendiliğinden gelir."); break;
                default: e = I.Counter(id); break;
            }
            Now = c != null ? c.name : id == "tow" ? "Çekici" : id == "bus" ? "Otobüs Şoförü" : "Pilot"; I.career = id; I.earned = 0; Debug.Log("[Is] basla " + id); I.run = I.StartCoroutine(I.Guard(e));
        }
        public static void Defend(ShopInstance s) { if (Busy || I == null) return; Now = "İşletme Savunması"; I.career = ""; I.earned = 0; I.run = I.StartCoroutine(I.Guard(I.Robbers(s))); }
        public static void Quit(string why = null) { if (!Busy) return; if (I.run != null) I.StopCoroutine(I.run); I.Clean(); if (G != null) G.Notify(Now + " işi bitti" + (I.earned > 0 ? "  ·  toplam " + UIFactory.Money(I.earned) : "") + (why != null ? "  ·  " + why : ""), UITheme.Muted); Debug.Log("[Is] bitti " + I.earned); Now = ""; }

        /// <summary>Runs the job; ends it when it is over. Nested steps run in place so that stopping the outer one stops everything.</summary>
        IEnumerator Guard(IEnumerator e)
        {
            Stack<IEnumerator> s = new Stack<IEnumerator>(); s.Push(e);
            while (s.Count > 0)
            {
                IEnumerator t = s.Peek(); bool more; try { more = t.MoveNext(); } catch (Exception x) { Debug.LogException(x); break; }
                if (!more) { s.Pop(); continue; } IEnumerator inner = t.Current as IEnumerator; if (inner != null) { s.Push(inner); continue; } yield return t.Current;
            }
            run = null; Quit();
        }
        void Clean()
        {
            run = null; line = ""; clock = bar = -1f; Unhook(); foreach (GameObject g in things) { if (g == null) continue; Vehicle v = g.GetComponent<Vehicle>(); if (v != null && G != null && G.Player != null && G.Player.CurrentVehicle == v) continue; Destroy(g); } things.Clear(); if (beacon != null) Destroy(beacon); Waypoint.Clear();
            if (answer == -1 && InteriorManager.I != null) InteriorManager.I.CloseChoice(); answer = 0;
        }

        public static string QaLine { get { return I != null ? I.line : ""; } }
        public static void QaAnswer() { if (I.answer == -1) { I.answer = I.right; InteriorManager.I.CloseChoice(); } }
        public static void QaLook() { GameObject f = null; float b = 1e9f; foreach (GameObject t in I.things) if (t != null && t.name == "Alev") { float d = (t.transform.position - Me).magnitude; if (d < b) { b = d; f = t; } } if (f == null) return; Vector3 v = f.transform.position - Camera.main.transform.position; CameraRig.Instance.Yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; CameraRig.Instance.Pitch = -Mathf.Asin(v.normalized.y) * Mathf.Rad2Deg; }
        // ------------------------------------------------------------------ small helpers

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return (a - b).magnitude; }
        int Dice(int n) { return dice.Next(n); }
        T One<T>(T[] a) { return a[Dice(a.Length)]; }
        void Say(string who, string s) { Subtitles.Say(who, s, UITheme.Amber); }
        void Snd(Sfx s, float v = 0.6f) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(s, v); }
        void Pay(int cash, string what) { cash = Mathf.Max(0, cash); if (career.Length > 0 && G.Careers != null && GameData.Career(career) != null) cash = G.Careers.Earn(career, cash, 25); else G.AddXp(25); G.AddMoney(cash); earned += cash; G.Notify(what + "  ·  +" + UIFactory.Money(cash), UITheme.Good); Snd(Sfx.Cash, 0.7f); }
        void Mark(Vector3 at) { Waypoint.Set(at); if (beacon != null) Destroy(beacon); beacon = MeshFactory.Beacon(null, "IsYeri", UITheme.Amber, 1.6f, 9f); beacon.transform.position = at; foreach (Collider c in beacon.GetComponentsInChildren<Collider>()) Destroy(c); }
        void Unmark() { if (beacon != null) Destroy(beacon); beacon = null; Waypoint.Clear(); }
        static bool Ground(ref Vector3 p) { RaycastHit h; if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out h, 9f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) return false; p.y = h.point.y; return true; }
        bool Kerb(Vector3 from, float a, float b, out Vector3 at, out float yaw) { at = from; yaw = 0f; for (float r = b; r > 30f; r *= 0.7f) for (int i = 0; i < 5; i++) if (StreetSpot.Find(from, Mathf.Min(a, r * 0.4f), r, false, out at, out yaw)) { Ground(ref at); return true; } return false; }
        CharacterRig Person(Vector3 at, CharacterStyle st = null)
        {
            GameObject g = new GameObject("IsKisi"); g.transform.position = at; CharacterRig r = CharacterBuilder.Build(g.transform, st ?? CharacterBuilder.RandomStyle(new System.Random(dice.Next())), false, "IsKisi"); r.transform.localPosition = Vector3.zero; r.anim.SetMove(0f, true); things.Add(g); return r;
        }
        void Face(CharacterRig r, Vector3 to) { Vector3 d = to - r.transform.parent.position; d.y = 0f; if (d.sqrMagnitude > 0.05f) r.transform.parent.rotation = Quaternion.Slerp(r.transform.parent.rotation, Quaternion.LookRotation(d), Time.deltaTime * 6f); }
        Vehicle Give(string id, bool mine = true)
        {
            Vector3 at; float yaw; Vehicle v = null; if (StreetSpot.Find(Me, 4f, 70f, true, out at, out yaw)) v = VehicleFactory.Spawn(id, at + Vector3.up * 0.25f, yaw, true); if (v == null) return null; things.Add(v.gameObject); if (mine) v.claimed = v.unlocked = true; return v;
        }
        /// <summary>Waits until the player stands (or stops) at a point. sec = how long to stay.</summary>
        IEnumerator Reach(Vector3 at, string text, float r, float sec, bool foot)
        {
            Mark(at); float t = 0f; line = text; while (t < sec || t <= 0f)
            {
                bool there = Flat(Me, at) < r && Mathf.Abs(Me.y - at.y) < 5f && (foot ? Car == null : Car == null || Car.SpeedKmh < 8f); t = there ? t + Time.deltaTime : 0f; bar = there && sec > 0.3f ? t / sec : -1f; line = there || !foot || Car == null || Flat(Me, at) > 25f ? text : "Araçtan in ve yaya git"; if (there && sec <= 0.05f) break; yield return null;
            }
            bar = -1f; Unmark();
        }
        IEnumerator Ask(string title, string body, params string[] o)
        {
            while (G.IsModalOpen) yield return null; List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); answer = -1; for (int i = 0; i < o.Length; i++) { int k = i; l.Add(new InteriorManager.ChoiceOption(o[i], () => { answer = k; InteriorManager.I.CloseChoice(); }, i == 0 ? UITheme.Cyan : i == 1 ? UITheme.Violet : UITheme.Amber)); }
            InteriorManager.I.ShowChoice(title, body, l); yield return null; while (answer == -1 && G.ChoiceOpen) yield return null; if (answer == -1) answer = -2;   // closed without an answer
        }

        void OnGUI()
        {
            if (!Busy || line.Length == 0 || G == null || G.Phase != GamePhase.Playing || G.IsModalOpen) return; UITheme.GuiFont(); float u = Screen.height / 1080f, w = Mathf.Min(760f * u, Screen.width * 0.6f); Rect r = new Rect((Screen.width - w) * 0.5f, 62f * u, w, 78f * u); Color old = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.78f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = UITheme.Amber; GUI.DrawTexture(new Rect(r.x, r.y, 4f * u, r.height), Texture2D.whiteTexture); if (bar >= 0f) { GUI.color = UITheme.Good; GUI.DrawTexture(new Rect(r.x, r.yMax - 6f * u, w * Mathf.Clamp01(bar), 6f * u), Texture2D.whiteTexture); } GUI.color = Color.white;
            GUIStyle s = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(17f * u) }; s.normal.textColor = UITheme.Amber; GUI.Label(new Rect(r.x + 18f * u, r.y + 4f * u, w - 30f * u, 26f * u), Now.ToUpperInvariant() + (clock >= 0f ? "   ·   " + Mathf.CeilToInt(clock) + " sn" : "") + (Waypoint.HasTarget ? "   ·   " + Mathf.RoundToInt(Flat(Me, Waypoint.Target)) + " m" : ""), s);
            s.normal.textColor = Color.white; s.fontSize = Mathf.RoundToInt(22f * u); GUI.Label(new Rect(r.x + 18f * u, r.y + 28f * u, w - 30f * u, 42f * u), line, s); GUI.color = old;
        }

        void Update()
        {
            if (!Busy) return; if (G == null || G.Player == null || G.OnlineMode || StoryMode.InMission) { Quit(); return; }
            if (career == "police_officer" && G.Wanted > 0) Quit("suça karıştın, rozetini aldılar");
        }

        // ------------------------------------------------------------------ 23 courier

        IEnumerator Hand(string id, string text) { Vehicle v = Give(id); if (v == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; } Mark(v.transform.position); line = text; float t = 0f; while (v != null && Car != v && t < 120f) { t += Time.deltaTime; yield return null; } }

        IEnumerator Courier(bool dark)
        {
            Vehicle v = Give(dice.Next(2) == 0 ? "motorcycle" : "minivan"); if (v == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; } Vector3 depot; float yaw; if (!Kerb(Me, 30f, 110f, out depot, out yaw)) yield break; CharacterRig boss = Person(depot);
            int n = dark ? 3 : 4; Say(dark ? "Aracı" : "Depocu", dark ? "Zarfları sahiplerine ulaştır. Soru sorma, polise de yaklaşma." : "Aracın hazır. Paketleri al, adreslere yetiştir."); yield return Reach(depot, dark ? "Zarfları al" : "Depodan " + n + " paketi al", 3.2f, 2f, true); Snd(Sfx.Pickup);
            GameObject box = null; if (!dark && P.Avatar != null) { box = MeshFactory.Box(P.Avatar.torso, "Paket", new Vector3(0f, 0.25f, -0.32f), new Vector3(0.42f, 0.36f, 0.3f), MaterialLibrary.Wood); things.Add(box); } int good = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 to; if (!Kerb(Me, 140f, 420f, out to, out yaw)) break; bool frail = !dark && Dice(2) == 0; float whole = 100f, limit = 40f + Flat(Me, to) / 9f, last = Car != null ? Car.health : 100f, t = 0f; clock = limit; CharacterRig who = Person(to); Mark(to); if (frail) G.Notify("KIRILACAK EŞYA: çarpma, sert fren yapma!", UITheme.Amber);
                while (t < 1.2f)
                {
                    clock -= Time.deltaTime; if (Car != null) { if (Car.health < last - 0.5f) whole -= frail ? (last - Car.health) * 5f + 12f : 3f; last = Car.health; } Face(who, Me); bool at = Flat(Me, to) < 3f && Car == null; t = at ? t + Time.deltaTime : 0f; bar = at ? t / 1.2f : -1f;
                    line = (dark ? "Zarf " : "Paket ") + (i + 1) + " / " + n + (frail ? "   ·   sağlam: %" + Mathf.Max(0, Mathf.RoundToInt(whole)) : "") + (Flat(Me, to) < 25f && Car != null ? "   ·   in, elden ver" : ""); if (clock < -45f) break; if (dark && G.Wanted > 0) { Quit("polis zarfları ele geçirdi"); yield break; } yield return null;
                }
                bar = -1f; bool late = clock < 0f; clock = -1f; Unmark(); if (t < 1.2f) { G.Notify("Müşteri siparişi iptal etti.", UITheme.Bad); continue; } who.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 2f);
                if (whole <= 25f) { Say("Müşteri", "Bu ne hal, içi un ufak olmuş! Param yanmasın."); Pay(25, "Kırık paket"); continue; }
                int tip = late ? 0 : 30 + Dice(60) + (frail ? 50 : 0); Say("Müşteri", late ? "Nerede kaldın ya, soğudu bu!" : dark ? "Kimse görmedi değil mi? Güzel." : One(new[] { "Eline sağlık, üstü kalsın!", "Vay, ne hızlısın!", "Tam da onu bekliyordum, sağ ol!" })); Pay((dark ? 260 : 110) + tip, late ? "Geç teslim" : "Teslim edildi, bahşiş " + UIFactory.Money(tip)); good++; Weekly.Note(2, 1);
            }
            if (box != null) Destroy(box); if (good == n) Pay(200, "Hepsi tamam, prim");
        }

        // ------------------------------------------------------------------ 24 fire brigade

        IEnumerator Fire()
        {
            Vehicle truck = Give("firetruck"); if (truck == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; }
            Mark(truck.transform.position); line = "İtfaiye aracına bin"; while (truck != null && Car != truck) yield return null; Unmark();
            for (int round = 0; round < 3; round++)
            {
                Vector3 kerb; float yaw; Vector3 wall = Vector3.zero, nor = Vector3.zero; bool ok = false; for (int i = 0; i < 14 && !ok; i++) { if (!Kerb(Me, 110f, 380f, out kerb, out yaw)) continue; for (int k = 0; k < 12 && !ok; k++) { RaycastHit h; Vector3 d = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward; if (Physics.Raycast(kerb + Vector3.up * 2.2f, d, out h, 26f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.2f && h.collider.bounds.size.y > 4f && h.distance > 3f) { wall = h.point; nor = h.normal; ok = true; } } }
                if (!ok) { G.Notify("Şu an çağrı yok.", UITheme.Muted); yield break; } Vector3 foot = wall + nor * 1.3f; Ground(ref foot); Vector3 side = Vector3.Cross(Vector3.up, nor); List<Flame> fire = new List<Flame>();
                for (int i = 0; i < 5; i++) { GameObject f = new GameObject("Alev"); f.transform.position = new Vector3(wall.x, foot.y + 0.6f + (i % 3) * 1.7f, wall.z) + nor * 0.35f + side * ((i - 2) * 1.5f); things.Add(f); Flame q = new Flame { t = f.transform, hp = 1f, a = VFX.Emitter(f.transform, Vector3.zero, new Color(1f, 0.55f, 0.12f), new Color(1f, 0.25f, 0.05f), 16f, 1.1f, 2.2f, 0.9f), b = VFX.Emitter(f.transform, Vector3.up * 0.8f, new Color(0.12f, 0.12f, 0.13f), new Color(0.25f, 0.25f, 0.26f), 6f, 1.5f, 2.6f, 2.4f) }; fire.Add(q); }
                CharacterRig victim = Person(foot + side * 0.4f); victim.anim.SetMove(0f, true, true); Mark(foot); clock = 60f + Flat(Me, foot) / 10f; Snd(Sfx.DistantSiren, 0.6f); G.Notify("YANGIN İHBARI! Bir bina yanıyor, içeride biri var.", UITheme.Bad); GameObject hose = null; float shout = 0f;
                while (fire.Count > 0)
                {
                    clock -= Time.deltaTime; float d = Flat(Me, foot); bool near = truck != null && Flat(truck.transform.position, foot) < 48f; Flame aim = null; float best = 0.88f; Camera cam = Camera.main; bool can = Car == null && near && d < 17f && d > 1.5f; if (can && cam != null) foreach (Flame f in fire) { float dot = Vector3.Dot(cam.transform.forward, (f.t.position - cam.transform.position).normalized); if (dot > best) { best = dot; aim = f; } }
                    line = Car != null ? d < 30f ? "Araçtan in, hortum hazır" : "Yangına yetiş" : !near ? "İtfaiye aracını yangına yaklaştır: hortum yetişmiyor" : d >= 17f ? "Yangına yaklaş" : aim != null ? "Söndürüyorsun   ·   kalan alev: " + fire.Count : "Alevlere doğru bak   ·   kalan alev: " + fire.Count;
                    if (aim != null && P.Avatar != null)
                    {
                        if (hose == null) { hose = new GameObject("Su"); things.Add(hose); var ps = VFX.Emitter(hose.transform, Vector3.zero, new Color(0.45f, 0.7f, 0.95f), new Color(0.55f, 0.85f, 1f), 70f, 0.28f, 20f, 0.75f); var sh = ps.shape; sh.angle = 2.5f; sh.radius = 0.04f; }
                        hose.transform.position = P.Avatar.torso.position + P.transform.forward * 0.5f; hose.transform.up = (aim.t.position + Vector3.up * 0.4f - hose.transform.position).normalized; aim.hp -= Time.deltaTime * 0.42f; float k = Mathf.Clamp01(aim.hp); var e = aim.a.emission; e.rateOverTime = 4f + 12f * k; bar = 1f - k;
                        if (aim.hp <= 0f) { Destroy(aim.t.gameObject); fire.Remove(aim); Snd(Sfx.Splash, 0.6f); bar = -1f; }
                    }
                    else { bar = -1f; if (hose != null) { Destroy(hose); hose = null; } }
                    if (d < 40f && Time.time > shout) { shout = Time.time + 9f; Say("İçerideki", One(new[] { "İmdat! Duman her yeri sardı!", "Buradayım, çabuk olun!", "Nefes alamıyorum!" })); } if (d < 2.2f && G.Phase == GamePhase.Playing) G.DamagePlayer(Time.deltaTime * 9f, "yangın"); if (clock < -60f) break; yield return null;
                }
                bar = -1f; if (hose != null) Destroy(hose); bool fast = clock > 0f; clock = -1f; if (fire.Count > 0) { G.Notify("Geç kaldın, başka ekip geldi.", UITheme.Bad); foreach (Flame f in fire) if (f.t != null) Destroy(f.t.gameObject); if (victim != null) Destroy(victim.transform.parent.gameObject); continue; }
                Transform vt = victim.transform.parent; yield return Reach(vt.position, "Alevler söndü! İçerideki kişiyi omzuna al", 2.6f, 1.5f, true); vt.SetParent(P.transform, false); vt.localPosition = new Vector3(0.15f, 1.25f, -0.3f); vt.localRotation = Quaternion.Euler(80f, 90f, 0f); if (truck == null) yield break;
                Vector3 back = truck.transform.TransformPoint(new Vector3(0f, 0f, -truck.def.length * 0.5f - 1.2f)); Ground(ref back); yield return Reach(back, "Onu itfaiye aracının arkasına taşı", 3f, 1f, true); vt.SetParent(null, true); vt.position = back; vt.rotation = Quaternion.identity; victim.anim.SetMove(0f, true); victim.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 3f); Say("Kurtulan", "Hayatımı kurtardın, Allah razı olsun!"); Pay(420 + (fast ? 180 : 0), fast ? "Yangın söndü, hız primi" : "Yangın söndü"); Justice.AddProfile(3f, "Can kurtardın"); yield return new WaitForSeconds(3f); if (vt != null) Destroy(vt.gameObject);
            }
        }
        class Flame { public Transform t; public float hp; public ParticleSystem a, b; }

        // ------------------------------------------------------------------ 25 tow truck

        IEnumerator Tow()
        {
            tow = Give("pickup"); if (tow == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; } Mark(tow.transform.position); line = "Çekiciye bin"; while (tow != null && Car != tow) yield return null; Unmark();
            for (int i = 0; i < 4; i++)
            {
                Vector3 at; float yaw; bool ok = false; at = Me; yaw = 0f; for (float r = 380f; r > 60f && !ok; r *= 0.75f) ok = StreetSpot.Find(Me, 70f, r, false, out at, out yaw) && StreetSpot.Lane(at, out at, out yaw) && Flat(at, Me) > 35f; if (!ok) break; Ground(ref at);
                bool broken = Dice(2) == 0; Vehicle c = VehicleFactory.Spawn(One(new[] { "sedan", "suv", "coupe", "luxury", "minivan" }), at + Vector3.up * 0.25f, yaw, true); if (c == null) break; things.Add(c.gameObject); if (broken) VFX.Emitter(c.transform, new Vector3(0f, 1f, c.def.length * 0.35f), new Color(0.2f, 0.2f, 0.2f), new Color(0.4f, 0.4f, 0.4f), 5f, 0.6f, 1.4f, 1.8f);
                CharacterRig owner = Person(c.transform.TransformPoint(new Vector3(c.def.width * 0.5f + 1.3f, 0f, 0f))); Vector3 op = owner.transform.parent.position; Ground(ref op); owner.transform.parent.position = op; Mark(at); bool told = false; float t = 0f;
                while (t < 1.5f) { if (tow == null || c == null) yield break; Face(owner, Me); float d = Flat(tow.transform.TransformPoint(new Vector3(0f, 0f, -tow.def.length * 0.5f)), c.transform.position); if (d < 22f && !told) { told = true; Say(broken ? "Sürücü" : "Komşu", broken ? "Motor duman attı, kaldım burada! Çek beni usta." : "Garajımın önüne park etmiş, saatlerdir bekliyorum!"); } bool there = d < 7f && tow.SpeedKmh < 3f && Car == tow; t = there ? t + Time.deltaTime : 0f; bar = there ? t / 1.5f : -1f; line = Car != tow ? "Çekiciye geri dön" : d < 22f ? "Arkanı arabaya yaklaştır ve dur" : broken ? "Yolda kalan arabaya git" : "Yanlış park etmiş arabaya git"; yield return null; }
                bar = -1f; Snd(Sfx.MetalPing); Hook(c); float hp = c.health; Vector3 to; bool shop = Shop(new[] { ShopKind.Mechanic, ShopKind.Gas, ShopKind.CarDealer }, 60f, out to); if (!shop && !Kerb(Me, 150f, 350f, out to, out yaw)) break; float dist = Flat(Me, to); Destroy(owner.transform.parent.gameObject, 3f); Mark(to);
                while (!(Flat(tow.transform.position, to) < 15f && tow.SpeedKmh < 5f)) { if (tow == null || c == null) yield break; line = Car != tow ? "Çekiciye geri dön" : broken ? "Arabayı tamirciye çek" : "Arabayı otoparka çek"; yield return null; }
                Unhook(); Unmark(); Snd(Sfx.CarDoor); int dmg = Mathf.RoundToInt((hp - c.health) * 4f); Pay(170 + Mathf.RoundToInt(dist * 0.35f) - Mathf.Max(0, dmg), "Araç teslim edildi" + (dmg > 5 ? ", hasar kesintisi" : "")); Destroy(c.gameObject, 12f); yield return new WaitForSeconds(2.5f);
            }
        }
        void Hook(Vehicle c)
        {
            towed = c; c.enabled = false; c.rb.isKinematic = true; towDir = -tow.transform.forward; foreach (Collider a in c.GetComponentsInChildren<Collider>()) foreach (Collider b in tow.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b);
        }
        void Unhook() { if (towed != null) { towed.enabled = true; if (towed.rb != null) towed.rb.isKinematic = false; } towed = null; }
        void FixedUpdate()
        {
            if (towed == null || tow == null) return; Vector3 hook = tow.transform.TransformPoint(new Vector3(0f, 0.4f, -tow.def.length * 0.5f - 0.35f)); float len = towed.def.length * 0.5f + 0.3f; Vector3 d = towed.rb.position - hook; d.y = 0f; if (d.sqrMagnitude < 0.2f) d = -tow.transform.forward; d.Normalize(); if (Vector3.Dot(d, -tow.transform.forward) < 0.25f) d = Vector3.Slerp(d, -tow.transform.forward, 0.15f).normalized;
            Vector3 at = hook + d * len; at.y = hook.y; RaycastHit h; float y = tow.transform.position.y; if (Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out h, 6f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) y = h.point.y; at.y = y + 0.08f; towed.rb.MovePosition(at); towed.rb.MoveRotation(Quaternion.LookRotation(-d) * Quaternion.Euler(-7f, 0f, 0f));
        }

        /// <summary>The door of the nearest place of one of these kinds in the city the player is in.</summary>
        static ShopInstance Near(ShopKind[] kinds, float min)
        {
            List<ShopInstance> l = NomiCity.On ? NomiCity.MapPlaces : OrtakoyMap.PlayerInside && OrtakoyMap.I != null ? OrtakoyMap.I.MapPlaces : G.City != null ? G.City.Shops : null; ShopInstance b = null; float best = 1e9f; if (l != null) foreach (ShopInstance s in l) { float d = Flat(s.entrance, Me); if (d >= min && d < best && Array.IndexOf(kinds, s.kind) >= 0) { best = d; b = s; } } return b;
        }
        static bool Shop(ShopKind[] k, float min, out Vector3 at) { ShopInstance s = Near(k, min); at = s != null ? s.entrance : Vector3.zero; float yaw; if (s != null) StreetSpot.Lane(s.entrance, out at, out yaw); return s != null; }
        public static ShopInstance Nearest(params ShopKind[] k) { return Near(k, 0f); }

        // ------------------------------------------------------------------ 26 bus driver

        IEnumerator Bus()
        {
            string id = NomiCity.On && NomiCity.BusDef("nomibus_b_0") != null ? "nomibus_b_0" : "minivan"; Vehicle b = Give(id) ?? Give("minivan"); if (b == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; } Mark(b.transform.position); line = id == "minivan" ? "Hat minibüsüne bin" : "Otobüse bin"; while (b != null && Car != b) yield return null; Unmark(); int riders = 0, angry = 0; Vector3 last = b.transform.position; float lastV = 0f, nag = 0f;
            for (int i = 0; i < 7; i++)
            {
                Vector3 kerb = Vector3.zero, stop; float yaw; bool ok = false; if (!NomiCity.On && !OrtakoyMap.PlayerInside) { List<Vector3> l = new List<Vector3>(); foreach (StreetSpots.Spot s in StreetSpots.All) if (s.kind == StreetSpots.Kind.BusStop) { float d = Flat(s.pos, last); if (d > 110f && d < 480f) l.Add(s.pos); } if (l.Count > 0) { kerb = l[Dice(l.Count)]; ok = true; } } if (!ok) ok = Kerb(last, 130f, 380f, out kerb, out yaw); if (!ok || !StreetSpot.Lane(kerb, out stop, out yaw)) break;
                Vector3 toKerb = kerb - stop; toKerb.y = 0f; Vector3 wait = stop + (toKerb.sqrMagnitude > 1f ? toKerb.normalized : Vector3.right) * 4.2f; Ground(ref wait); int n = i == 6 ? 0 : 1 + Dice(4), off = i == 6 ? riders : Dice(riders + 1); List<CharacterRig> q = new List<CharacterRig>(); for (int k = 0; k < n; k++) { Vector3 p = wait + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, k * 0.9f); Ground(ref p); q.Add(Person(p)); }
                Mark(stop); float t = 0f; while (t < 1f)
                {
                    if (b == null) yield break; float v = b.SpeedKmh / 3.6f, a = (lastV - v) / Mathf.Max(0.005f, Time.deltaTime); lastV = v; if (a > 11f && Time.deltaTime < 0.1f && riders > 0 && Time.time > nag) { nag = Time.time + 8f; angry++; Say(One(new[] { "Teyze", "Amca", "Yolcu" }), One(new[] { "Yavaş be evladım, yumurtalar kırıldı!", "Şoför bey, patates çuvalı taşımıyorsun!", "Ay düşüyordum!", "Ehliyeti kim verdi buna?" })); }
                    foreach (CharacterRig c in q) Face(c, b.transform.position); bool there = Flat(b.transform.position, stop) < 9f && b.SpeedKmh < 3f && Car == b; t = there ? t + Time.deltaTime : 0f; line = Car != b ? "Direksiyona geri dön" : (i == 6 ? "Son durak" : "Durak " + (i + 1) + " / 7") + "   ·   yolcu: " + riders + (Flat(b.transform.position, stop) < 25f ? "   ·   durakta dur" : ""); yield return null;
                }
                Unmark(); last = stop; if (off > 0) { riders -= off; Snd(Sfx.CarDoor, 0.4f); yield return new WaitForSeconds(0.7f); }
                foreach (CharacterRig c in q) { line = "Yolcular biniyor…"; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.45f, 1.5f); riders++; Destroy(c.transform.parent.gameObject); yield return new WaitForSeconds(0.75f); } if (n > 0) { Pay(n * 14, n + " yolcu akbil bastı"); if (Dice(3) == 0) Say("Teyze", One(new[] { "Evladım şu klimayı kıs, boynum tutuldu.", "Bu otobüs hastaneden geçiyor mu?", "Gençler yer vermiyor artık, nerede o eski günler." })); }
            }
            Pay(Mathf.Max(80, 450 - angry * 60), angry == 0 ? "Sefer bitti, sıfır şikâyet" : "Sefer bitti, " + angry + " şikâyet");
        }

        // ------------------------------------------------------------------ 27 pilot

        static LineRenderer Ring(Vector3 at, Vector3 dir) { GameObject g = new GameObject("Kapi"); LineRenderer l = g.AddComponent<LineRenderer>(); l.sharedMaterial = MaterialLibrary.Neon(UITheme.Amber, "isKapisi"); l.widthMultiplier = 2.4f; l.loop = true; l.positionCount = 36; Quaternion q = Quaternion.LookRotation(dir); for (int i = 0; i < 36; i++) l.SetPosition(i, at + q * new Vector3(Mathf.Cos(i * Mathf.PI / 18f), Mathf.Sin(i * Mathf.PI / 18f), 0f) * 34f); return l; }
        IEnumerator Pilot()
        {
            if (OrtakoyMap.PlayerInside) { G.Notify("Buradan uçuş yok. Los Angeles ya da NOMI City havalimanına git.", UITheme.Muted); yield break; } bool la = !NomiCity.On; Vector3 field;
            if (la) { field = new Vector3(-560f, 0.35f, 2040f); Mark(field); line = "Havalimanına git, jet pistte seni bekliyor"; while (Flat(Me, field) > 260f) yield return null; Vehicle j = VehicleFactory.Spawn("jet", field + Vector3.up * 0.4f, 90f, true); if (j == null) yield break; j.claimed = j.unlocked = true; things.Add(j.gameObject); }
            else { ShopInstance s = Nearest(ShopKind.Airport); if (s != null) Mark(s.entrance); }
            line = la ? "Jete bin" : "Havalimanından bir uçağa bin"; while (Car == null || Car.air == null) yield return null; Vehicle a = Car; field = a.transform.position; bool cargo = Dice(2) == 0; Say("Kule", cargo ? "Kargo uçuşu, kalkışa hazırsın. Halkaları takip et, sonra piste dön." : "Yolcular yerinde kaptan. Halkaları takip et, sonra piste yumuşak in."); Unmark(); Vector3 dir = a.transform.forward; dir.y = 0f; dir.Normalize(); Vector3 rt = Vector3.Cross(Vector3.up, dir); Vector3[] gate = { field + dir * 1300f + Vector3.up * 150f, field + dir * 1500f + rt * 1100f + Vector3.up * 220f, field - dir * 200f + rt * 1500f + Vector3.up * 200f, field - dir * 1100f + rt * 500f + Vector3.up * 130f };
            for (int i = 0; i < gate.Length; i++) { Vector3 f = i + 1 < gate.Length ? gate[i + 1] - gate[i] : field - gate[i]; f.y = 0f; LineRenderer r = Ring(gate[i], i == 0 ? dir : f); things.Add(r.gameObject); Waypoint.Set(gate[i]); while (a != null && a.IsAlive && (a.transform.position - gate[i]).magnitude > 60f) { if (Car != a) { Quit("uçağı bıraktın"); yield break; } line = "Halka " + (i + 1) + " / " + gate.Length + "   ·   yükseklik " + Mathf.RoundToInt(a.air.Height) + " m   ·   hedef " + Mathf.RoundToInt(gate[i].y) + " m"; yield return null; } if (a == null || !a.IsAlive) { Quit("uçak düştü"); yield break; } Destroy(r.gameObject); Snd(Sfx.Success, 0.5f); Pay(120, "Halka geçildi"); }
            Mark(field); float sink = 0f, lastY = a.transform.position.y, touch = -1f; while (true) { if (a == null || !a.IsAlive) { Quit("uçak düştü"); yield break; } if (Car != a) { Quit("uçağı bıraktın"); yield break; } float v = (lastY - a.transform.position.y) / Mathf.Max(0.004f, Time.deltaTime); lastY = a.transform.position.y; if (a.air.Height > 2.5f) { sink = Mathf.Lerp(sink, v, 0.2f); touch = -1f; } else if (touch < 0f) touch = sink; line = "Piste dön ve in   ·   yükseklik " + Mathf.RoundToInt(a.air.Height) + " m   ·   alçalma " + sink.ToString("0.0") + " m/sn"; if (touch >= 0f && a.SpeedKmh < 25f && Flat(a.transform.position, field) < 1500f) break; yield return null; }
            bool soft = touch < 4f; Say(cargo ? "Kule" : "Yolcular", soft ? "Tereyağı gibi indi, helal olsun kaptan!" : "Biraz sert oldu ama indik."); Pay(soft ? 2200 : 1100, soft ? "Yumuşak iniş primi" : "Uçuş tamam");
        }

        // ------------------------------------------------------------------ 77 police

        IEnumerator Police()
        {
            Vehicle car = Give("police"); if (car == null) { G.Notify("Yakında boş yol yok, sokağa çık.", UITheme.Bad); yield break; } Mark(car.transform.position); line = "Devriye arabana bin"; while (car != null && Car != car) yield return null; Unmark(); int kind = Dice(3);
            for (int i = 0; i < 5; i++, kind = (kind + 1 + Dice(2)) % 3) { line = "Devriye gez, telsizi dinle"; yield return new WaitForSeconds(4f); if (kind == 0) yield return Ticket(); else if (kind == 1) yield return Thief(); else yield return Chase(); }
            Pay(500, "Vardiya bitti");
        }
        IEnumerator Ticket()
        {
            Vector3 at; float yaw; if (!StreetSpot.Find(Me, 50f, 260f, true, out at, out yaw)) yield break; Vehicle c = VehicleFactory.Spawn(One(new[] { "sedan", "sport", "suv", "luxury" }), at + Vector3.up * 0.25f, yaw, true); if (c == null) yield break; things.Add(c.gameObject); Vector3 door = c.transform.TransformPoint(new Vector3(c.def.width * 0.5f + 1.1f, 0f, 0f)); Ground(ref door); CharacterRig who = Person(door); Say("Telsiz", "Merkezden devriyeye: hatalı park ihbarı, adres telefonunda.");
            yield return Reach(door, "Hatalı park eden arabaya git", 3f, 1f, true); string crime = One(new[] { "Engelli yerine park etmiş.", "Yangın musluğunun önünü kapatmış.", "Kaldırımın ortasına bırakmış." }); yield return Ask("TRAFİK KONTROLÜ", crime + "\n\nSürücü: \"Memur bey iki dakikalığına bıraktım, vallahi!\"", "Ceza yaz", "Uyar, bir daha yapmasın", "Cebindeki parayı al");
            if (answer == 0) { Pay(140, "Ceza yazıldı"); Say("Sürücü", "Of ya, bugün de şansım yok."); } else if (answer == 1) { Pay(70, "Uyarı verildi"); Justice.AddProfile(1f, null); Say("Sürücü", "Sağ ol memur bey, bir daha olmaz."); } else if (answer == 2) { Justice.AddProfile(-6f, "Rüşvet aldın"); Pay(300, "Rüşvet"); if (Dice(3) == 0) { Quit("müdür rüşveti öğrendi"); yield break; } } who.anim.SetMove(0f, true); Destroy(who.transform.parent.gameObject, 6f); Destroy(c.gameObject, 20f);
        }
        IEnumerator Thief()
        {
            Vector3 at; float yaw; if (!Kerb(Me, 60f, 220f, out at, out yaw)) yield break; CharacterStyle st = CharacterBuilder.RandomStyle(new System.Random(dice.Next()), true); CharacterRig r = Person(at, st); Transform t = r.transform.parent; Mark(at); Say("Telsiz", "Kapkaç var! Şüpheli yaya kaçıyor, peşine düş."); float dir = yaw, tired = 0f; clock = 150f;
            while (true)
            {
                clock -= Time.deltaTime; float d = Flat(Me, t.position); if (clock < 0f || d > 420f) { G.Notify("Şüpheli kaçtı.", UITheme.Bad); clock = -1f; Unmark(); Destroy(t.gameObject); yield break; }
                if (d < 38f) { tired += Time.deltaTime; float want = Mathf.Atan2(t.position.x - Me.x, t.position.z - Me.z) * Mathf.Rad2Deg; float best = -1f, go = dir; for (int k = -3; k <= 3; k++) { float y = want + k * 32f; Vector3 f = Quaternion.Euler(0f, y, 0f) * Vector3.forward; RaycastHit h; float free = Physics.SphereCast(t.position + Vector3.up * 1f, 0.35f, f, out h, 9f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore) ? h.distance : 9f; free -= Mathf.Abs(k) * 0.9f; if (free > best) { best = free; go = y; } } dir = Mathf.MoveTowardsAngle(dir, go, Time.deltaTime * 260f); float sp = Mathf.Lerp(6.2f, 3.8f, tired / 25f); Vector3 p = t.position + Quaternion.Euler(0f, dir, 0f) * Vector3.forward * sp * Time.deltaTime; if (Ground(ref p) && Mathf.Abs(p.y - t.position.y) < 0.7f) t.position = p; t.rotation = Quaternion.Euler(0f, dir, 0f); r.anim.SetMove(sp, true); }
                else { r.anim.SetMove(0f, true); tired = Mathf.Max(0f, tired - Time.deltaTime); } if (beacon != null) beacon.transform.position = t.position; Waypoint.Set(t.position); line = Car != null && d < 25f ? "İn ve yaya kovala" : d < 38f ? "Şüpheli kaçıyor, yakala!" : "Şüphelinin olduğu yere git"; if (d < 1.9f && Car == null) break; yield return null;
            }
            clock = -1f; Unmark(); r.anim.SetMove(0f, true); r.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 5f); Say("Şüpheli", "Tamam tamam, teslim oluyorum!"); Snd(Sfx.Pump); Pay(320, "Tutuklandı"); Justice.AddProfile(2f, null); yield return new WaitForSeconds(3f); Destroy(t.gameObject);
        }
        IEnumerator Chase()
        {
            Vector3 at; float yaw; if (!StreetSpot.Find(Me, 60f, 200f, false, out at, out yaw) || !StreetSpot.Lane(at, out at, out yaw)) yield break; Vehicle c = VehicleFactory.Spawn(One(new[] { "sport", "coupe", "sedan" }), at + Vector3.up * 0.3f, yaw, false, true); if (c == null) yield break; things.Add(c.gameObject); c.aiSpeed = 9f; c.roadChase = !NomiCity.On && !OrtakoyMap.PlayerInside; Say("Telsiz", "Çalıntı araç görüldü! Önünü kes ya da yanından ayrılma."); float near = 0f, next = 0f; clock = 200f; Vector3 goal = at; Mark(at);
            while (near < 9f)
            {
                if (c == null || !c.IsAlive) { G.Notify("Şüphelinin arabası kaza yaptı.", UITheme.Amber); break; } clock -= Time.deltaTime; float d = Flat(Me, c.transform.position); if (clock < 0f || d > 480f) { G.Notify("Şüpheli izini kaybettirdi.", UITheme.Bad); clock = bar = -1f; Unmark(); Destroy(c.gameObject); yield break; }
                if (Time.time > next || Flat(c.transform.position, goal) < 16f) { next = Time.time + 7f; Vector3 f = c.transform.position + c.transform.forward * 55f + UnityEngine.Random.insideUnitSphere * 18f; float y; if (!StreetSpot.Lane(f, out goal, out y)) goal = f; c.aiTarget = goal; }
                c.aiSpeed = d < 70f ? 17f : 9f; if (d < 15f) near += Time.deltaTime; else near = Mathf.Max(0f, near - Time.deltaTime * 0.5f); bar = near / 9f; if (beacon != null) beacon.transform.position = c.transform.position; Waypoint.Set(c.transform.position); line = d < 15f ? "Dibinden ayrılma, durmak üzere!" : "Kaçan arabaya yetiş"; yield return null;
            }
            clock = bar = -1f; Unmark(); if (c != null) { c.aiSpeed = 0f; c.hold = true; Destroy(c.gameObject, 25f); } Say("Şüpheli", "Tamam, çekiyorum kenara!"); Pay(650, "Araç durduruldu"); yield return new WaitForSeconds(2f);
        }

        // ------------------------------------------------------------------ 22 the jobs with a workplace

        IEnumerator Mechanic()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 at; float yaw; Vehicle c = null; if (StreetSpot.Find(Me, 6f, 90f, true, out at, out yaw)) c = VehicleFactory.Spawn(One(new[] { "sedan", "suv", "coupe", "pickup", "minivan", "luxury" }), at + Vector3.up * 0.25f, yaw, true); if (c == null) { G.Notify("Sokakta boş yer yok.", UITheme.Bad); yield break; } things.Add(c.gameObject); ParticleSystem smoke = VFX.Emitter(c.transform, new Vector3(0f, 1f, c.def.length * 0.36f), new Color(0.2f, 0.2f, 0.2f), new Color(0.4f, 0.4f, 0.4f), 5f, 0.6f, 1.4f, 1.8f); yield return new WaitForSeconds(0.6f);
                string[] what = { "Kaputu aç, motora bak", "Ön lastiği sık", "Arka lastiği sık", "Egzozu kontrol et" }; Vector3[] spot = { new Vector3(0f, 0f, c.def.length * 0.5f + 0.7f), new Vector3(c.def.width * 0.5f + 0.7f, 0f, c.def.length * 0.3f), new Vector3(c.def.width * 0.5f + 0.7f, 0f, -c.def.length * 0.3f), new Vector3(0f, 0f, -c.def.length * 0.5f - 0.7f) }; int skip = 1 + Dice(3);
                for (int k = 0; k < 4; k++) { if (k == skip) continue; if (c == null) yield break; Vector3 p = c.transform.TransformPoint(spot[k]); Ground(ref p); yield return Reach(p, "Araba " + (i + 1) + " / 4   ·   " + what[k], 1.5f, 2.2f, true); Snd(Sfx.MetalPing, 0.5f); }
                bool bat = Dice(2) == 0; yield return Ask("TEŞHİS", bat ? "Marşa basınca \"tık tık\" sesi geliyor, farlar sönük." : "Hararet göstergesi kırmızıda, kaputtan buhar çıkıyor.", bat ? "Aküyü değiştir" : "Radyatöre su koy, hortumu değiştir", bat ? "Lastikleri değiştir" : "Silecek suyunu doldur"); bool ok = answer == 0; if (smoke != null) Destroy(smoke.gameObject); if (c != null && ok) { c.health = c.maxHealth; Destroy(c.gameObject, 8f); } Say("Müşteri", ok ? "Saat gibi çalışıyor, eline sağlık usta!" : "Yine aynı ses geliyor, sen bu işi biliyor musun?"); Pay(ok ? 150 : 40, ok ? "Araba tamir edildi" : "Yarım iş");
            }
        }

        class Place { public ShopKind[] at; public string[] spot, order; }
        static readonly Dictionary<string, Place> Shops = new Dictionary<string, Place>
        {
            { "cashier", new Place { at = new[] { ShopKind.Pharmacy, ShopKind.Gas, ShopKind.Clothing, ShopKind.Music }, spot = new[] { "Raftan ürünü al", "Depodan yenisini getir", "Poşet al" }, order = new[] { "Şunu alacaktım, bir de poşet.", "Bunun yenisi var mı depoda?", "Hızlıca ödeyeyim, dolmuş kaçıyor." } } },
            { "chef", new Place { at = new[] { ShopKind.Burger, ShopKind.Pizza }, spot = new[] { "Malzemeyi hazırla", "Ocakta pişir", "Tabağa diz" }, order = new[] { "Bir porsiyon, acısı bol olsun!", "Çocuk için küçük bir porsiyon.", "Dört kişilik, bol peynirli." } } },
            { "security", new Place { at = new[] { ShopKind.Casino, ShopKind.Hotel, ShopKind.Museum, ShopKind.Bank }, spot = new[] { "Sol tarafı kontrol et", "Sağ tarafı kontrol et", "Arka tarafı kontrol et" }, order = new[] { "Şurada garip biri dolaşıyor.", "Çantamı bir yerde unuttum.", "Arka taraftan ses geldi." } } },
            { "programmer", new Place { at = new[] { ShopKind.Tech, ShopKind.Office }, spot = new[] { "Sunucuya bak", "Kabloyu değiştir", "Yazıcıyı aç kapa" }, order = new[] { "Sistem çöktü, kimse çalışamıyor!", "İnternet yok, toplantım var!", "Ekran mavi oldu, ne yaptım ben?" } } },
            { "lawyer", new Place { at = new[] { ShopKind.Office, ShopKind.Police, ShopKind.Library }, spot = new[] { "Dosyayı bul", "Kanun kitabına bak", "Dilekçeyi imzala" }, order = new[] { "Ev sahibim beni atmak istiyor.", "Komşum duvarımı yıktı!", "Arabama çarpıp kaçtılar." } } },
            { "banker", new Place { at = new[] { ShopKind.Bank }, spot = new[] { "Hesap dosyasını al", "Kasadan parayı getir", "Paraları say" }, order = new[] { "Birikimimi yatırmak istiyorum.", "Kredi çekeceğim, düğün var.", "Altınlarımı bozduracağım." } } },
            { "promoter", new Place { at = new[] { ShopKind.Casino, ShopKind.Arcade, ShopKind.Bowling }, spot = new[] { "Sahneyi kontrol et", "Işıkları ayarla", "Afişi as" }, order = new[] { "Ben listedeyim, bak bakalım!", "On kişiyiz, masa var mı?", "DJ bu gece kim?" } } },
        };

        IEnumerator Counter(string id)
        {
            Place pl; if (!Shops.TryGetValue(id, out pl)) pl = Shops["cashier"]; ShopInstance s = Near(pl.at, 0f); if (s == null || WalkIns.I == null) { G.Notify("Bu işin yeri bu şehirde yok. Los Angeles'ta dene.", UITheme.Muted); yield break; } Mark(s.entrance); line = "İş yerine git: " + s.name; while (!(WalkIns.I.Entered && WalkIns.I.Current == s)) yield return null; Unmark(); yield return new WaitForSeconds(0.6f); Say("Patron", "Hoş geldin! Beş müşteriye bak, paranı al."); int happy = 0; Vector3 counter = WalkIns.I.JobSpot(0);
            for (int i = 0; i < 5; i++)
            {
                CharacterRig who = Person(WalkIns.I.JobSpot(4 + i % 2)); clock = 55f; float t0 = Time.time; string wish = One(pl.order); Vector3 cp = who.transform.parent.position; yield return Inside(s, cp, "Müşteri " + (i + 1) + " / 5   ·   yanına git, ne istediğini sor", 0.4f); if (!WalkIns.I.Entered) { Quit("iş yerini bıraktın"); yield break; } Say("Müşteri", wish); Face(who, Me);
                int a = Dice(3), b = (a + 1 + Dice(2)) % 3; foreach (int k in new[] { a, b }) { yield return Inside(s, WalkIns.I.JobSpot(1 + k), pl.spot[k], 1.6f); if (!WalkIns.I.Entered) { Quit("iş yerini bıraktın"); yield break; } Snd(Sfx.Pickup, 0.4f); } yield return Inside(s, counter, "Tezgâha dön ve işi bitir", 0.3f); if (!WalkIns.I.Entered) { Quit("iş yerini bıraktın"); yield break; }
                yield return Quiz(id); bool ok = answer == right, quick = clock > 0f; clock = -1f; if (ok) happy++; Say("Müşteri", ok ? quick ? "Harikasın, teşekkür ederim!" : "Sağ ol, biraz bekledim ama olsun." : "Bu yanlış oldu ya, müdürünü çağır!"); CareerDef c = GameData.Career(id); int pay = c != null && c.actions.Count > 0 ? c.actions[0].money * 2 : 70; Pay(ok ? pay + (quick ? pay / 2 : 0) : pay / 4, ok ? quick ? "Memnun müşteri, bahşişli" : "Müşteri tamam" : "Hatalı iş"); Destroy(who.transform.parent.gameObject, 1.5f); yield return new WaitForSeconds(1.8f);
            }
            CareerDef cd = GameData.Career(id); if (cd != null) Pay(cd.salary + happy * 20, "Vardiya bitti, " + happy + " / 5 memnun müşteri"); line = "";
        }
        IEnumerator Inside(ShopInstance s, Vector3 at, string text, float sec) { if (beacon != null) Destroy(beacon); beacon = MeshFactory.Beacon(null, "IsYeri", UITheme.Amber, 0.6f, 2.4f); beacon.transform.position = at; foreach (Collider c in beacon.GetComponentsInChildren<Collider>()) Destroy(c); float t = 0f; line = text; while (t < sec && WalkIns.I.Entered) { if (clock > 0f) clock = Mathf.Max(0f, clock - Time.deltaTime); bool there = Flat(Me, at) < 1.7f; t = there ? t + Time.deltaTime : 0f; bar = there ? t / sec : -1f; yield return null; } bar = -1f; if (beacon != null) Destroy(beacon); }

        int right; static readonly string[,] Names = { { "Ada Kaya", "Ata Kaya", "Ada Kara" }, { "Mert Can", "Mete Can", "Mert Cam" }, { "Selin Ak", "Selim Ak", "Selin Ay" } };
        IEnumerator Quiz(string id)
        {
            string q, good, bad1, bad2; if (id == "cashier" || id == "banker" && Dice(2) == 0) { int p = 11 + Dice(80), n = p < 50 ? 50 : 100; q = "Tutar " + p + "$. Müşteri " + n + "$ uzattı.\nPara üstü ne kadar?"; good = n - p + "$"; bad1 = n - p + 10 + "$"; bad2 = Mathf.Max(1, n - p - 1) + "$"; }
            else if (id == "banker") { int m = (1 + Dice(9)) * 1000; q = UIFactory.Money(m) + " için yıllık faiz %10.\nBir yıl sonra ne kadar faiz alır?"; good = UIFactory.Money(m / 10); bad1 = UIFactory.Money(m / 5); bad2 = UIFactory.Money(m / 100); }
            else if (id == "chef") { int k = Dice(3); q = new[] { "Pizza için hangisi gerekir?", "Hamburger köftesi nasıl anlaşılır pişti mi?", "Makarna suyu ne zaman tuzlanır?" }[k]; good = new[] { "Hamur, sos, peynir", "Ortası pembe kalmayınca", "Su kaynayınca" }[k]; bad1 = new[] { "Pirinç, nohut", "Rengine bakmadan", "Yemek bitince" }[k]; bad2 = new[] { "Sadece domates", "Buzdolabından çıkınca", "Hiçbir zaman, şeker atılır" }[k]; }
            else if (id == "programmer") { int k = Dice(3); q = new[] { "for (i = 0; i > 10; i++)\nDöngü hiç çalışmıyor. Hata nerede?", "fiyat = \"5\" + \"3\"  →  53 çıkıyor.\nNeden?", "if (can = 0) oldu()\nHerkes sürekli ölüyor. Neden?" }[k]; good = new[] { "i > 10 değil i < 10 olmalı", "Sayı değil yazı topluyor", "= değil == olmalı" }[k]; bad1 = new[] { "i++ yerine i-- olmalı", "Bilgisayar matematik bilmiyor", "can değişkeni İngilizce olmalı" }[k]; bad2 = new[] { "Noktalı virgül fazla", "Ekran bozuk", "Parantez kırmızı olmalı" }[k]; }
            else if (id == "lawyer") { int k = Dice(3); q = new[] { "Ev sahibi kiracıyı yarın çıkarmak istiyor. Savunman?", "Çarpıp kaçan şoför \"ben değildim\" diyor. İlk işin?", "Tanık olayı görmemiş, duymuş. Ne dersin?" }[k]; good = new[] { "Sözleşme ve yasal süre var", "Kamera kaydını istemek", "Duyum delil sayılmaz" }[k]; bad1 = new[] { "Kapıyı kilitleyelim", "Şoföre bağırmak", "Tanığa para teklif edelim" }[k]; bad2 = new[] { "Eşyaları saklayalım", "Davayı bırakmak", "Hâkime küselim" }[k]; }
            else if (id == "security") { int k = Dice(3); q = new[] { "Biri çantasını koltuğa bırakıp hızla çıktı. Ne yaparsın?", "İki kişi tartışıyor, sesler yükseliyor.", "Küçük bir çocuk ağlıyor, annesi yok." }[k]; good = new[] { "Etrafı boşalt, polise haber ver", "Araya girip sakinleştir", "Yanında kal, anons yaptır" }[k]; bad1 = new[] { "Çantayı aç bak", "Sen de bağır", "Dışarı çıkar" }[k]; bad2 = new[] { "Görmezden gel", "Videoya çek", "Müziği aç" }[k]; }
            else { int k = Dice(3); q = "Kapıdaki: \"Ben " + Names[k, 0] + ", listedeyim.\"\nHangisi listedeki isim?"; good = Names[k, 0]; bad1 = Names[k, 1]; bad2 = Names[k, 2]; }
            string[] o = { good, bad1, bad2 }; int s = Dice(3); right = s; string[] w = new string[3]; w[s] = o[0]; w[(s + 1) % 3] = o[1]; w[(s + 2) % 3] = o[2]; yield return Ask(Now.ToUpperInvariant(), q, w);
        }

        // ------------------------------------------------------------------ 28 defending the own shop

        IEnumerator Robbers(ShopInstance s)
        {
            if (Calm.On) { Calm.Tell("dükkân savunması kapalı."); yield break; } clock = 200f; Mark(s.entrance); List<Pedestrian> l = new List<Pedestrian>(); Say("Müdür", "Patron, dükkânı soyuyorlar! Çabuk gel!");
            while (true) { clock -= Time.deltaTime; float d = Flat(Me, s.entrance); line = l.Count > 0 ? "Soyguncuları durdur   ·   kalan: " + l.FindAll(p => p != null && !p.IsDead).Count : s.name + " soyuluyor, yetiş!"; if (l.Count == 0 && d < 70f) for (int i = 0; i < 3; i++) { Vector3 p = s.entrance + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 2.4f; Ground(ref p); Pedestrian h = G.Npcs.SpawnHostile(p); if (h != null) l.Add(h); } if (l.Count > 0 && l.TrueForAll(p => p == null || p.IsDead || p.Ragdolled && p.health <= 0f)) break; if (clock <= 0f) { int lost = Mathf.Min(2000, Business.Income(s) * 2); G.AddMoney(-Mathf.Min(lost, Mathf.Max(0f, G.Money))); G.Notify("Yetişemedin. Zarar: " + UIFactory.Money(lost), UITheme.Bad); foreach (Pedestrian p in l) if (p != null) p.hostile = false; yield break; } yield return null; }
            clock = -1f; Pay(Business.Income(s) * 2 + 500, "Dükkân kurtuldu"); Say("Müdür", "Helal olsun patron, tek kuruş gitmedi!");
        }
    }

    /// <summary>7.7: the same big job for everybody each week: a robbery, a race and deliveries. The prize is a paint that exists only that week.</summary>
    public static class Weekly
    {
        public static int Week { get { return Mathf.Max(0, (int)((DateTime.UtcNow - new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc)).TotalDays / 7.0)); } }
        static readonly ShopKind[] Rob = { ShopKind.Jeweler, ShopKind.Bank, ShopKind.Gunshop, ShopKind.Tech }; static readonly string[] RobName = { "Bir kuyumcu soy", "Bir banka soy", "Bir silahçı soy", "Bir teknoloji mağazası soy" };
        static readonly Color[] Paint = { new Color(0.10f, 0.95f, 0.55f), new Color(1f, 0.42f, 0.05f), new Color(0.45f, 0.75f, 1f), new Color(0.75f, 0.2f, 0.95f), new Color(0.98f, 0.85f, 0.1f), new Color(0.05f, 0.35f, 0.32f), new Color(1f, 0.55f, 0.62f), new Color(0.35f, 0.02f, 0.08f) };
        static readonly string[] PaintName = { "Sis Yeşili", "Gün Batımı", "Buz Mavisi", "Galaksi Moru", "Altın Sahil Sarısı", "Derin Orman", "Pamuk Şeker", "Vişne" };
        static int Need(int k) { return k == 0 ? 1 : k == 1 ? 1 : 4 + Week % 4; }
        static string Key(int k) { return "hafta." + Week + "." + k; }
        public static int Got(int k) { return Mathf.Min(Need(k), SlotPrefs.GetInt(Key(k))); }
        public static void Heist(ShopKind k) { if (k == Rob[Week % 4]) Note(0, 1); }
        /// <summary>k: 0 robbery, 1 race, 2 deliveries.</summary>
        public static void Note(int k, int n)
        {
            if (Got(k) >= Need(k)) return; SlotPrefs.SetInt(Key(k), SlotPrefs.GetInt(Key(k)) + n); if (GameManager.I == null) return; if (Got(k) >= Need(k)) GameManager.I.Notify("HAFTANIN BÜYÜK İŞİ: " + (k == 0 ? "soygun" : k == 1 ? "yarış" : "teslimat") + " tamam!", UITheme.Good); if (!Done || SlotPrefs.GetInt("hafta." + Week + ".odul") == 1) return;
            SlotPrefs.SetInt("hafta." + Week + ".odul", 1); SlotPrefs.SetInt("hafta.renk." + Week % Paint.Length, 1); GameManager.I.AddMoney(15000f); GameManager.I.Notify("BÜYÜK İŞ BİTTİ! +$15.000 ve özel renk: " + PaintName[Week % Paint.Length] + ". Telefon, Kariyer, Haftalık.", UITheme.Pink);
        }
        public static bool Done { get { return Got(0) >= Need(0) && Got(1) >= Need(1) && Got(2) >= Need(2); } }
        public static void Show()
        {
            InteriorManager im = InteriorManager.I; string t(int k, string s) { return (Got(k) >= Need(k) ? "✓  " : "•  ") + s + "   " + Got(k) + " / " + Need(k); } string b = t(0, RobName[Week % 4]) + "\n" + t(1, "Bir sokak yarışını ilk 3'te bitir") + "\n" + t(2, "Kurye olarak paket teslim et") + "\n\nÖdül: $15.000 ve " + PaintName[Week % Paint.Length] + " araba rengi. Her hafta değişir, herkeste aynıdır.";
            List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); Vehicle v = GameManager.I.Player.CurrentVehicle; for (int i = 0; i < Paint.Length && l.Count < 4; i++) { int k = i; if (v != null && SlotPrefs.GetInt("hafta.renk." + i) == 1) l.Add(new InteriorManager.ChoiceOption("Arabayı boya: " + PaintName[i], () => { im.CloseChoice(); v.Repaint(Paint[k]); }, Paint[i])); } l.Add(new InteriorManager.ChoiceOption("KAPAT", im.CloseChoice, UITheme.Muted)); im.ShowChoice("HAFTANIN BÜYÜK İŞİ", b, l);
        }
    }

    /// <summary>7.7: planning a robbery: look around first, then choose the car, the mask and the way in. And talking to the police with hostages inside.</summary>
    public class HeistPlan : MonoBehaviour
    {
        public static ShopInstance Target; public static bool Scouted, Ready; public static int Way; static bool carAsked, talked; static float look; static Vehicle getaway; static HeistPlan I;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject g = new GameObject("HeistPlan"); DontDestroyOnLoad(g); I = g.AddComponent<HeistPlan>(); }
        static readonly string[] Ways = { "ÖN KAPI (bedava)", "ARKA KAPI: bir gardiyan eksik ($1.500)", "ÇATI: kameralar kapalı ($3.000)" };
        static void Note(string s) { GameManager.I.Notify(s, UITheme.Amber); }
        static InteriorManager.ChoiceOption O(string s, Action a, Color c) { return new InteriorManager.ChoiceOption(s, () => { InteriorManager.I.CloseChoice(); a(); }, c); }

        public static void Show()
        {
            GameManager g = GameManager.I; if (Calm.On) { Calm.Tell("soygun yok."); return; } if (g.OnlineMode || StoryMode.InMission) { g.Notify("Plan tek kişilik oyunda, görev yokken yapılır.", UITheme.Muted); return; } List<InteriorManager.ChoiceOption> l = new List<InteriorManager.ChoiceOption>(); string b;
            if (Target == null) { b = "Önce hedefi seç, sonra içeri girip etrafa bak. Keşif yapınca kasa çok daha hızlı açılır."; ShopInstance j = RealJobs.Nearest(ShopKind.Jeweler), k = RealJobs.Nearest(ShopKind.Bank); if (j != null) l.Add(O("KUYUMCU: " + j.name, () => Pick(j), UITheme.Cyan)); if (k != null) l.Add(O("BANKA: " + k.name, () => Pick(k), UITheme.Pink)); if (l.Count == 0) b = "Bu şehirde soyulacak banka ya da kuyumcu bulunamadı."; }
            else if (!Scouted) { b = "Hedef: " + Target.name + "\nGüvenlik " + WalkIns.Stars(WalkIns.Security(Target)) + "\n\nŞimdi keşif: müşteri gibi içeri gir ve 8 saniye etrafa bak. Silah çekme."; l.Add(O("YOLU GÖSTER", () => Waypoint.Set(Target.entrance), UITheme.Cyan)); l.Add(O("PLANI İPTAL ET", Drop, UITheme.Bad)); }
            else { b = "Hedef: " + Target.name + "   ·   keşif tamam\nGiriş: " + (Ready ? Ways[Way] : "seçilmedi") + "\nMaske: " + (Justice.Masked ? "takılı" : "yok") + "\nKaçış arabası: " + (getaway != null ? "kapıda" : carAsked ? "hazır olacak" : "yok"); for (int i = 0; i < 3; i++) { int w = i; if (!Ready || Way != i) l.Add(O(Ways[i], () => { int p = w == 0 ? 0 : w == 1 ? 1500 : 3000; if (p > 0 && !g.SpendMoney(p)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; } Way = w; Ready = true; Show(); }, UITheme.Violet)); } if (!Justice.Masked) l.Add(O("MASKE TAK", () => { Justice.I.ToggleMask(); Show(); }, UITheme.Cyan)); if (!carAsked) l.Add(O("KAÇIŞ ARABASI AYARLA ($2.000)", () => { if (!g.SpendMoney(2000f)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; } carAsked = true; Show(); }, UITheme.Amber)); }
            l.Add(new InteriorManager.ChoiceOption("KAPAT", InteriorManager.I.CloseChoice, UITheme.Muted)); InteriorManager.I.ShowChoice("SOYGUN PLANI", b, l);
        }
        static void Pick(ShopInstance s) { Target = s; Scouted = Ready = carAsked = talked = false; look = 0f; Waypoint.Set(s.entrance); Note("Hedef işaretlendi. Müşteri gibi gir, etrafa bak."); }
        static void Drop() { Target = null; Scouted = Ready = carAsked = false; if (getaway != null && getaway.driver == null) Destroy(getaway.gameObject); getaway = null; }
        /// <summary>How much of the drilling time is left.</summary>
        public static float Drill(ShopInstance s) { return Target == s && Scouted ? 0.65f : 1f; }
        /// <summary>The player came in: does the plan apply? 0 = no, 1 = front, 2 = back, 3 = roof.</summary>
        public static int Enter(ShopInstance s)
        {
            talked = false; if (s != Target || !Ready) return 0; if (carAsked && getaway == null) { Vector3 at; float yaw; if (StreetSpot.Find(s.entrance, 3f, 45f, true, out at, out yaw)) { getaway = VehicleFactory.Spawn("sport", at + Vector3.up * 0.25f, yaw, true); if (getaway != null) getaway.claimed = getaway.unlocked = true; } } return Way + 1;
        }
        public static void Looted(ShopInstance s) { Weekly.Heist(s.kind); if (s != Target) return; if (getaway != null) { Waypoint.Set(getaway.transform.position); Note("Kaçış arabası dışarıda, işaretledim."); } Target = null; Scouted = Ready = carAsked = false; getaway = null; }

        void Update()
        {
            GameManager g = GameManager.I; WalkIns w = WalkIns.I; if (g == null || w == null || Target == null || Scouted || !w.Entered || w.Current != Target) return; if (w.Alarm) { Note("Alarm çaldı, keşif bozuldu."); Drop(); return; }
            look += Time.deltaTime; if (g.Hud != null) g.Hud.SetPrompt("Keşif   %" + Mathf.RoundToInt(look / 8f * 100f)); if (look >= 8f) { Scouted = true; Note("KEŞİF TAMAM! Dışarı çık, telefonda Kariyer, Soygun Planı ile hazırlığı bitir."); }
        }

        /// <summary>The police stand outside a bank or a jeweler: the phone rings.</summary>
        public static void Negotiate(WalkIns w, ShopInstance s)
        {
            GameManager g = GameManager.I; if (talked || g.OnlineMode || StoryMode.InMission || g.IsModalOpen) return; talked = true; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.7f);
            InteriorManager.I.ShowChoice("ARAYAN: POLİS PAZARLIKÇISI", "\"İçeride insanlar var. Kimsenin canı yanmasın, konuşalım. Ne istiyorsun?\"", new List<InteriorManager.ChoiceOption> {
                O("\"Kapıya dolu depolu bir araba!\"", () => { if (UnityEngine.Random.value < 0.6f) { carAsked = true; Vector3 at; float yaw; if (StreetSpot.Find(s.entrance, 3f, 45f, true, out at, out yaw)) { Vehicle v = VehicleFactory.Spawn("coupe", at + Vector3.up * 0.25f, yaw, true); if (v != null) { v.claimed = v.unlocked = true; Waypoint.Set(at); } } g.SetWanted(Mathf.Max(1, g.Wanted - 1), false); Subtitles.Say("Pazarlıkçı", "Tamam, araba kapıda. Kimseye dokunma.", UITheme.Cyan); } else Subtitles.Say("Pazarlıkçı", "Araba falan yok. Ellerini kaldır, çık.", UITheme.Bad); }, UITheme.Cyan),
                O("\"Düşünmem lazım, zaman ver.\"  (+40 sn)", () => { w.Stall(40f); Subtitles.Say("Pazarlıkçı", "Kırk saniyen var. Sonra giriyoruz.", UITheme.Amber); }, UITheme.Violet),
                O("Rehineleri bırak  (1 yıldız düşer)", () => { w.FreePeople(); g.SetWanted(Mathf.Max(1, g.Wanted - 1), false); Justice.AddProfile(3f, null); Subtitles.Say("Pazarlıkçı", "Doğru olanı yaptın.", UITheme.Good); }, UITheme.Good),
                O("Teslim ol", () => { w.Leave(); if (Justice.I != null) Justice.I.BeginArrest(true); }, UITheme.Bad) });
        }
    }

    /// <summary>7.7: ways out of the cell: a tunnel, the laundry van or a helicopter. A bar with a moving mark: hit the green part in time.</summary>
    public class JailBreak : MonoBehaviour
    {
        public static bool Escaped; static JailBreak I; int stage; int hits, misses, need; float mark, dir = 1f, zone, size, speed, left; string how = ""; GUIStyle big, btn; public static int QaPick = -1; public static bool QaWin;
        public static IEnumerator Offer()
        {
            Escaped = false; I = new GameObject("JailBreak").AddComponent<JailBreak>(); I.left = 20f; if (QaPick >= 0) { I.Pick(QaPick); QaPick = -1; } while (I != null && I.stage < 2) yield return null; if (I != null) Destroy(I.gameObject); I = null;
        }
        void Pick(int k) { if (k == 3) { stage = 2; return; } if (k == 2 && !GameManager.I.SpendMoney(7500f)) { GameManager.I.Notify("Pilot peşin istiyor, paran yetmiyor.", UITheme.Bad); return; } how = k == 0 ? "TÜNEL KAZIYORSUN" : k == 1 ? "ÇAMAŞIR ARABASINA SAKLANIYORSUN" : "HELİKOPTER YAKLAŞIYOR"; need = k == 0 ? 6 : k == 1 ? 4 : 2; size = k == 0 ? 0.2f : k == 1 ? 0.13f : 0.24f; speed = k == 0 ? 0.75f : k == 1 ? 1.05f : 0.8f; hits = misses = 0; Zone(); stage = 1; left = 45f; }
        void Zone() { zone = UnityEngine.Random.Range(0.05f, 0.95f - size); }
        void Update()
        {
            float dt = Time.unscaledDeltaTime; left -= dt; if (left <= 0f) { stage = 2; return; } if (stage == 0) { for (int i = 0; i < 4; i++) if (GInput.GetKeyDown(KeyCode.Alpha1 + i) || ReplyPrompt.PadPressed(i)) { Pick(i); break; } return; } if (stage != 1) return;
            mark += dir * speed * dt; if (mark > 1f) { mark = 1f; dir = -1f; } if (mark < 0f) { mark = 0f; dir = 1f; } if (QaWin) { mark = zone + size * 0.5f; Hit(); return; } if (GInput.GetKeyDown(KeyCode.Space) || GInput.GetKeyDown(KeyCode.E) || ReplyPrompt.PadPressed(0)) Hit();
        }
        void Hit()
        {
            bool ok = mark >= zone && mark <= zone + size; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(ok ? Sfx.MetalPing : Sfx.Fail, 0.6f); if (ok) { hits++; speed *= 1.08f; Zone(); if (hits >= need) { Escaped = true; stage = 2; } } else if (++misses >= 3) { stage = 2; GameManager.I.Notify("Gardiyan yakaladı! Cezan bitene kadar buradasın.", UITheme.Bad); }
        }
        void OnGUI()
        {
            UITheme.GuiFont(); float u = Screen.height / 1080f; if (big == null) { big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; btn = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold }; } big.fontSize = Mathf.RoundToInt(34f * u); btn.fontSize = Mathf.RoundToInt(24f * u); big.normal.textColor = Color.white; Color old = GUI.color; float W = Screen.width, H = Screen.height;
            GUI.color = new Color(0f, 0f, 0f, 0.6f); GUI.DrawTexture(new Rect(0f, H * 0.58f, W, H * 0.42f), Texture2D.whiteTexture); GUI.color = Color.white;
            if (stage == 0) { GUI.Label(new Rect(0f, H * 0.6f, W, 50f * u), "HAPİSTESİN   ·   ne yapacaksın?   " + Mathf.CeilToInt(left), big); string[] o = { "1  TÜNEL KAZ  (uzun)", "2  ÇAMAŞIR ARABASI  (zor)", "3  HELİKOPTER  ($7.500, kolay)", "4  CEZAMI ÇEKERİM" }; for (int i = 0; i < 4; i++) if (ReplyPrompt.TapButton(new Rect(W * 0.5f + (i % 2 == 0 ? -470f : 10f) * u, H * 0.68f + (i / 2) * 90f * u, 460f * u, 76f * u), new GUIContent(o[i]), btn)) Pick(i); }
            else if (stage == 1)
            {
                GUI.Label(new Rect(0f, H * 0.6f, W, 50f * u), how + "   ·   " + hits + " / " + need + "   ·   hata " + misses + " / 3", big); Rect r = new Rect(W * 0.5f - 420f * u, H * 0.7f, 840f * u, 44f * u); GUI.color = new Color(0.15f, 0.17f, 0.22f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = UITheme.Good; GUI.DrawTexture(new Rect(r.x + r.width * zone, r.y, r.width * size, r.height), Texture2D.whiteTexture); GUI.color = Color.white; GUI.DrawTexture(new Rect(r.x + r.width * mark - 4f * u, r.y - 10f * u, 8f * u, r.height + 20f * u), Texture2D.whiteTexture);
                if (ReplyPrompt.TapButton(new Rect(W * 0.5f - 200f * u, H * 0.8f, 400f * u, 84f * u), new GUIContent(GInput.Mobile ? "ŞİMDİ!" : "ŞİMDİ!  [SPACE]"), btn)) Hit();
            }
            GUI.color = old;
        }
    }
}
