using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The aunties on the balconies of Ortaköy. One calls down: "Oğlum, bana iki ekmek alır mısın?" Say no and a slipper flies.
    /// Say yes, fetch the bread from the nearest grocer or baker, then put it in the basket she lowers, or go up for tea.
    /// </summary>
    public class Neighbours : MonoBehaviour
    {
        public static Neighbours I;
        public static int Bread;

        class Auntie
        {
            public OrtakoyMap.Balcony b; public GameObject go; public CharacterRig rig; public CubeAnimator anim; public string name;
            public bool called, served; public float quiet;
        }
        enum Stage { None, Buy, Return, Basket, Invited, Flat }

        readonly Dictionary<OrtakoyMap.Balcony, Auntie> known = new Dictionary<OrtakoyMap.Balcony, Auntie>();
        static readonly string[] Names = { "Ayşe Teyze", "Fatma Teyze", "Emine Teyze", "Hatice Teyze", "Zeynep Teyze", "Şükran Teyze", "Nuriye Teyze", "Sabiha Teyze", "Hacer Teyze", "Müzeyyen Teyze" };
        static readonly Color Pink = new Color(1f, 0.72f, 0.82f);

        Stage stage; Auntie job; float refreshAt, waitAt; int errands; bool busy;
        Transform basket, rope; Transform loaf;

        void Awake() { I = this; }
        void Start() { string q = Arg("-vcTeyze="); if (q != null) StartCoroutine(Qa(q)); q = Arg("-vcAir="); if (q != null) StartCoroutine(Air(q)); }
        IEnumerator Air(string id) { while (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) yield return null; yield return Aircraft.Qa(id); }
        static string Arg(string k) { foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith(k)) return a.Substring(k.Length); return null; }

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
        static Vector3 W(Vector3 local) { return OrtakoyMap.Offset + local; }
        void Say(Auntie a, string t, float secs = 0f) { Subtitles.Say(a.name, t, Pink, secs); a.anim.LookAt(GameManager.I.Player.transform.position + Vector3.up * 1.5f, 6f); }

        // ------------------------------------------------------------------ who is out on a balcony right now
        void Update()
        {
            GameManager g = GameManager.I; OrtakoyMap m = OrtakoyMap.I;
            if (g == null || g.Player == null) return;
            if (sitting) SofaTick(g);
            if (!OrtakoyMap.GameMode || m == null) { if (stage != Stage.None && stage != Stage.Flat) Drop(); return; }
            if (g.Phase != GamePhase.Playing || Time.time < refreshAt || !OrtakoyMap.PlayerInside) return;
            refreshAt = Time.time + 0.6f;
            Vector3 p = g.Player.transform.position;
            float range = GInput.Light ? 45f : 70f; int live = 0, max = GInput.Light ? 3 : 7;
            foreach (Auntie a in known.Values) if (a.go != null) { if (Flat(p, W(a.b.floor)) > range + 12f && a != job) { Destroy(a.go); a.go = null; } else live++; }
            foreach (OrtakoyMap.Balcony b in m.balconies)
            {
                if (live >= max) break;
                if (Flat(p, W(b.floor)) > range) continue;
                Auntie a; if (known.TryGetValue(b, out a) && a.go != null) continue;
                if (a == null) { a = new Auntie { b = b, name = Names[Mathf.Abs(m.balconies.IndexOf(b) * 7) % Names.Length] }; known[b] = a; }
                Spawn(a, m.balconies.IndexOf(b)); live++;
            }
        }

        void Spawn(Auntie a, int seed)
        {
            a.go = new GameObject("Auntie"); a.go.transform.SetParent(transform, false);
            a.go.transform.position = W(a.b.floor) - a.b.outward * 0.22f; a.go.transform.rotation = Quaternion.LookRotation(a.b.outward);
            Material pl = MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.93f)); Transform t = a.go.transform;
            MeshFactory.Box(t, "Seat", new Vector3(0f, 0.5f, 0f), new Vector3(0.46f, 0.05f, 0.44f), pl); MeshFactory.Box(t, "Back", new Vector3(0f, 0.8f, -0.22f), new Vector3(0.46f, 0.6f, 0.04f), pl);
            for (int i = 0; i < 4; i++) MeshFactory.Box(t, "Leg", new Vector3(i % 2 == 0 ? -0.2f : 0.2f, 0.25f, i < 2 ? -0.18f : 0.18f), new Vector3(0.04f, 0.5f, 0.04f), pl);
            a.rig = Folk.Teyze(t, seed * 31 + 5); a.rig.transform.localPosition = new Vector3(0f, 0.09f, 0.02f);
            a.rig.anim.SetSeated(true); a.anim = a.rig.GetComponent<CubeAnimator>(); a.anim.BaseOverride = "sit_relax";
        }

        // ------------------------------------------------------------------ talking to them from the street
        /// <summary>Called by the map every frame on foot; returns the prompt for the HUD.</summary>
        public string Tick(Vector3 p)
        {
            GameManager g = GameManager.I; bool e = GInput.GetKeyDown(KeyCode.E) && !g.IsModalOpen;
            if (busy) return null;
            if (stage == Stage.Buy && Bread >= 2) { stage = Stage.Return; Waypoint.Set(W(job.b.ground)); g.Notify("2 ekmek tamam. " + job.name + " balkonda bekliyor.", UITheme.Good); }
            if (job != null && job.go != null)
            {
                float d = Flat(p, W(job.b.ground));
                if (stage == Stage.Return && d < 6f) { StartCoroutine(BackWithBread()); return null; }
                if (stage == Stage.Basket && Flat(p, basket.position) < 2.4f) { if (e) StartCoroutine(FillBasket()); return "[E]  Ekmekleri sepete koy"; }
                if (stage == Stage.Invited && Flat(p, W(job.b.door)) < 2.8f) { if (e) { Up4Bread(); } return "[E]  Apartmana gir, " + job.name + "'nin evine çık"; }
                if (stage != Stage.None && d < 10f) return null;
            }
            Auntie best = null; float bd = 9f;
            foreach (Auntie a in known.Values) if (a.go != null && a != job) { float d = Flat(p, W(a.b.ground)); if (d < bd && Mathf.Abs(p.y - OrtakoyMap.Offset.y - a.b.ground.y) < 4f) { bd = d; best = a; } }
            if (best == null || ReplyPrompt.Open || g.Wanted > 0) return null;
            if (best.served)
            {
                if (e) Say(best, errands % 2 == 0 ? "Allah senden razı olsun kuzum, ekmek pek tazeydi." : "Kolay gelsin yavrum! Annene selam söyle.");
                return "[E]  " + best.name + "'ye selam ver";
            }
            if (Time.time < best.quiet) return null;
            if (stage != Stage.None) { if (e) { Say(best, "Elindeki işi bitir yavrum, sonra bana da uğra."); best.quiet = Time.time + 20f; } return "[E]  " + best.name + "'ye selam ver"; }
            if (e || (Cheats.NpcTalk && !best.called && Time.time > waitAt)) { best.called = true; Ask(best); return null; }
            return "[E]  " + best.name + " ile konuş";
        }

        void Ask(Auntie a)
        {
            waitAt = Time.time + 90f; a.quiet = Time.time + 12f;
            Say(a, "Oğlum, bana şu bakkaldan 2 ekmek alır mısın?", 8f); a.anim.Play("wave"); StartCoroutine(Watch(a, 2.4f, false));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hover, a.go.transform.position, 0.6f);
            ReplyPrompt.Offer(a.go.transform, "Onayla", "Reddet", null, i => { if (i == 0) Accept(a); else StartCoroutine(Slipper(a)); }, 9f);
        }

        int watchId; bool watching;
        /// <summary>The camera looks up at the balcony for a moment (or follows the basket), then goes back behind the player.</summary>
        IEnumerator Watch(Auntie a, float secs, bool withBasket)
        {
            CameraRig rig = CameraRig.Instance; Camera main = Camera.main; GameManager g = GameManager.I;
            if (rig == null || main == null || rig.Cinematic && !watching || g.Player.CurrentVehicle != null) yield break;
            int id = ++watchId; Transform cam = main.transform; Vector3 o = a.b.outward, side = Vector3.Cross(Vector3.up, o), head = a.go.transform.position + Vector3.up * 1.15f, from = head + o * 1.15f, spot = from; float best = -1f;
            for (int s = -1; s <= 1; s++)
            {
                Vector3 d = o * (withBasket ? 3.4f : 2.2f) + side * s * (withBasket ? 2.4f : 1.6f) + Vector3.up * (withBasket ? 0.7f : 0.25f); float len = d.magnitude; RaycastHit hit;
                if (Physics.SphereCast(from, 0.25f, d / len, out hit, len, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) len = hit.distance;
                if (len > best + (s == 0 ? 0.8f : 0f)) { best = len; spot = from + d.normalized * len; }
            }
            rig.SetCinematic(true); watching = true; cam.position = spot;
            for (float t = 0f; t < secs && id == watchId && a.go != null; t += Time.deltaTime)
            {
                Vector3 look = head - Vector3.up * 0.15f; if (withBasket && basket != null) look = Vector3.Lerp(look, basket.position, 0.62f);
                cam.position = spot + side * Mathf.Sin(t * 0.5f) * 0.12f; cam.rotation = Quaternion.LookRotation(look - cam.position); yield return null;
            }
            if (id != watchId) yield break;
            watching = false; rig.SetCinematic(false);
        }

        void Accept(Auntie a)
        {
            GameManager g = GameManager.I; job = a; stage = Stage.Buy; Bread = 0;
            ShopInstance best = null; float bd = 1e9f; Vector3 p = g.Player.transform.position;
            foreach (ShopInstance s in OrtakoyMap.I.shops) if (Esnaf.SellsBread(s)) { float d = Flat(p, s.entrance); if (d < bd) { bd = d; best = s; } }
            Say(a, "Aslan oğlum benim! Sıcak olsun ama, ucunu da yeme yolda.");
            if (best != null) { Waypoint.Set(best.entrance); g.Notify("En yakın ekmek: " + best.name + "  ·  " + Mathf.RoundToInt(bd) + " m. Rota haritada.", UITheme.Amber); }
        }

        /// <summary>No bread? Then this.</summary>
        IEnumerator Slipper(Auntie a)
        {
            busy = true; GameManager g = GameManager.I;
            Say(a, "Sen misin hayır diyen? Al sana terlik!", 4f); a.anim.Play("throw", 1.2f); StartCoroutine(Watch(a, 0.85f, false));
            yield return new WaitForSeconds(0.55f);
            GameObject s = new GameObject("Terlik"); Vector3 from = a.go.transform.position + Vector3.up * 1.35f + a.b.outward * 0.5f;
            Material sole = MaterialLibrary.Cloth(new Color(0.55f, 0.2f, 0.28f)), strap = MaterialLibrary.Cloth(new Color(0.85f, 0.35f, 0.5f));
            MeshFactory.Box(s.transform, "Sole", Vector3.zero, new Vector3(0.13f, 0.035f, 0.32f), sole); MeshFactory.Box(s.transform, "Strap", new Vector3(0f, 0.05f, 0.06f), new Vector3(0.14f, 0.07f, 0.11f), strap); MeshFactory.Box(s.transform, "Heel", new Vector3(0f, -0.03f, -0.1f), new Vector3(0.12f, 0.04f, 0.1f), sole);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Whiz, from, 1f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.65f)
            {
                Vector3 head = g.Player.transform.position + Vector3.up * 1.6f;
                s.transform.position = Vector3.Lerp(from, head, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.9f; s.transform.Rotate(900f * Time.deltaTime, 120f * Time.deltaTime, 0f);
                yield return null;
            }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Impact, 1f);
            Rigidbody rb = s.AddComponent<Rigidbody>(); s.AddComponent<BoxCollider>().size = new Vector3(0.13f, 0.05f, 0.32f); rb.linearVelocity = Vector3.up * 2f - a.b.outward; rb.angularVelocity = Vector3.one * 8f; Destroy(s, 12f);
            a.quiet = Time.time + 60f; a.called = true; busy = false;
            g.DamagePlayer(9999f, "Teyzenin terliği");
        }

        // ------------------------------------------------------------------ bread delivered
        IEnumerator BackWithBread()
        {
            busy = true; Auntie a = job; errands++;
            Say(a, "Ay sağ ol kuzum, ellerin dert görmesin!"); a.anim.Play("clap"); StartCoroutine(Watch(a, 2.4f, false));
            yield return new WaitForSeconds(2.4f);
            if (force != 1)
            {
                bool done = false, yes = false;
                Say(a, "Gel oğlum yukarı, çay koydum. Müge Abla da başlıyor, beraber izleriz.", 8f);
                ReplyPrompt.Offer(a.go.transform, "Geliyorum teyzem", "Acelem var", null, i => { done = true; yes = i == 0; }, 9f);
                float t = Time.unscaledTime + 9.5f; while (!done && Time.unscaledTime < t) yield return null;
                if (yes) { stage = Stage.Invited; busy = false; Waypoint.Set(W(a.b.door)); GameManager.I.Notify("Kapı açık: binaya gir", UITheme.Good); yield break; }
                Say(a, "Olsun yavrum, sepeti sallayayım o zaman."); yield return new WaitForSeconds(1.6f);
            }
            else { Say(a, "Dur sepeti sallıyorum, koyuver içine."); yield return new WaitForSeconds(1f); }
            MakeBasket(a); StartCoroutine(Watch(a, 30f, true));
            yield return Lower(a, true); watchId++; EndWatch(a);
            stage = Stage.Basket; busy = false;
        }

        void EndWatch(Auntie a) { if (!watching) return; watching = false; CameraRig r = CameraRig.Instance; if (r != null) r.SetCinematic(false); }

        void MakeBasket(Auntie a)
        {
            GameObject g = new GameObject("Sepet"); basket = g.transform; basket.SetParent(transform, false); basket.rotation = Quaternion.LookRotation(a.b.outward);
            Color straw = new Color(0.75f, 0.55f, 0.3f), dark = new Color(0.55f, 0.36f, 0.18f);
            MeshFactory.Box(basket, "Bottom", new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.04f, 0.3f), MaterialLibrary.Cloth(dark));
            for (int s = -1; s <= 1; s += 2)
            {
                MeshFactory.Box(basket, "Side", new Vector3(s * 0.2f, 0.14f, 0f), new Vector3(0.03f, 0.24f, 0.32f), MaterialLibrary.Cloth(straw)); MeshFactory.Box(basket, "Side", new Vector3(0f, 0.14f, s * 0.15f), new Vector3(0.42f, 0.24f, 0.03f), MaterialLibrary.Cloth(straw));
                MeshFactory.Box(basket, "Weave", new Vector3(0f, 0.17f, s * 0.168f), new Vector3(0.42f, 0.03f, 0.01f), MaterialLibrary.Cloth(dark)); MeshFactory.Box(basket, "Handle", new Vector3(s * 0.1f, 0.4f, 0f), new Vector3(0.025f, 0.34f, 0.025f), MaterialLibrary.Cloth(dark)).transform.localRotation = Quaternion.Euler(0f, 0f, s * 33f);
            }
            GameObject l = new GameObject("Loaves"); loaf = l.transform; loaf.SetParent(basket, false);
            for (int i = 0; i < 2; i++) Folk.Ball(loaf, new Vector3(-0.07f + i * 0.14f, 0.25f, 0f), new Vector3(0.15f, 0.13f, 0.46f), new Color(0.78f, 0.5f, 0.22f), "Ekmek").transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            l.SetActive(false);
            rope = MeshFactory.Box(transform, "Rope", Vector3.zero, Vector3.one * 0.02f, MaterialLibrary.Cloth(new Color(0.85f, 0.8f, 0.68f))).transform;
        }

        IEnumerator Lower(Auntie a, bool down)
        {
            Vector3 top = W(a.b.floor) + a.b.outward * 0.95f + Vector3.up * 1.05f; float ground = W(a.b.ground).y + 0.12f;
            float len = Mathf.Max(1f, top.y - 0.6f - ground);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(1.6f, len * 0.5f))
            {
                float k = Mathf.SmoothStep(0f, 1f, down ? t : 1f - t), y = Mathf.Lerp(top.y - 0.6f, ground, k);
                Hang(top, y, Mathf.Sin(Time.time * 2.2f) * 0.06f * k); yield return null;
            }
            Hang(top, down ? ground : top.y - 0.6f, 0f);
        }
        void Hang(Vector3 top, float y, float sway)
        {
            if (basket == null) return;
            basket.position = new Vector3(top.x, y, top.z) + basket.right * sway;
            Vector3 h = basket.position + Vector3.up * 0.55f, d = top - h; rope.position = (top + h) * 0.5f; rope.rotation = Quaternion.FromToRotation(Vector3.up, d); rope.localScale = new Vector3(0.018f, d.magnitude, 0.018f);
        }

        IEnumerator FillBasket()
        {
            busy = true; Auntie a = job; GameManager g = GameManager.I;
            if (g.Player.Avatar != null) { CubeAnimator c = g.Player.Avatar.GetComponent<CubeAnimator>(); if (c != null) c.Play("grab_bag"); }
            yield return new WaitForSeconds(0.5f);
            loaf.gameObject.SetActive(true); Bread = Mathf.Max(0, Bread - 2); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.6f);
            Say(a, "Koydun mu? Çekiyorum o zaman. Allah tuttuğunu altın etsin!");
            StartCoroutine(Watch(a, 30f, true)); yield return Lower(a, false); StartCoroutine(Watch(a, 2.2f, false));
            Say(a, "Bay bay kuzum, kendine dikkat et!"); a.anim.Play("wave");
            Finish(a); yield return new WaitForSeconds(1.5f);
            if (basket != null) Destroy(basket.gameObject); if (rope != null) Destroy(rope.gameObject); basket = rope = null; busy = false;
        }

        void Finish(Auntie a)
        {
            a.served = true; job = null; stage = Stage.None; waitAt = Time.time + 60f; Waypoint.Clear();
            GameManager g = GameManager.I; g.AddMoney(60f); g.HealPlayer(25); g.Notify("Teyzenin hayır duası  ·  +$60, can +25", UITheme.Good);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.5f);
        }

        void Drop()
        {
            StopAllCoroutines(); watchId++; EndWatch(null); if (basket != null) Destroy(basket.gameObject); if (rope != null) Destroy(rope.gameObject); basket = rope = null; busy = false; job = null; stage = Stage.None;
        }

        // ------------------------------------------------------------------ her flat: street door, stairs, sitting room, tea and the television
        static readonly Vector3 FB = new Vector3(2400f, 0f, 1600f);
        const float Up = 3f;
        static readonly Vector3 Seat = new Vector3(-4.6f, Up, 9.55f), Arm = new Vector3(-7.1f, Up, 7.7f), DoorIn = new Vector3(-2.2f, Up, 9.9f);
        Transform flat, screenHead, screenGuest; GameObject cup; CharacterRig host; CubeAnimator hostAnim; bool sitting, welcomed, hostSeated; float lineAt, sipAt; int line; string drink = "çay";
        public bool InFlat { get { return stage == Stage.Flat; } }

        IEnumerator GoUp()
        {
            busy = true; GameManager g = GameManager.I;
            IntroSkip f = null;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.7f);
            if (flat == null) BuildFlat();
            flat.gameObject.SetActive(true);
            if (host != null) Destroy(host.gameObject);
            host = Folk.Teyze(flat, OrtakoyMap.I.balconies.IndexOf(job.b) * 31 + 5); host.transform.localPosition = DoorIn; host.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); hostAnim = host.GetComponent<CubeAnimator>();
            welcomed = hostSeated = false; Bread = Mathf.Max(0, Bread - 2); Waypoint.Clear();
            Vector3 back = W(job.b.door) + Vector3.up * 0.2f; Subtitles.Say(job.name, "Geldim, geldim! Kapı açık yavrum, gir.", Pink, 3f);
            stage = Stage.Flat;
            InteriorManager.I.BeginExternal(back, FlatTick);
            g.Player.Teleport(FB + new Vector3(0.4f, Up + 0.1f, 9.2f), 270f);
            yield return null; busy = false; if (f != null) Destroy(f.gameObject);
        }

        string FlatTick(bool can, Vector3 pos)
        {
            Vector3 l = pos - FB; bool e = can && GInput.GetKeyDown(KeyCode.E);
            if (!welcomed && l.y > Up - 0.4f && l.z > 8f)
            {
                welcomed = true; Subtitles.Say(job.name, "Hoş geldin yavrum, hoş geldin! Geç otur şöyle, yabancı yer değil.", Pink, 6f); hostAnim.Play("wave"); StartCoroutine(HostToChair());
            }
            if (l.x > -0.9f) { if (e) { LeaveFlat(); return ""; } return "[E]  Evden çık"; }
            if (l.y > Up - 0.5f && Flat(l, Seat) < 2.3f)
            {
                if (e && !ReplyPrompt.Open)
                {
                    Subtitles.Say(job.name, "Çay mı içersin kuzum, kahve mi yapayım?", Pink, 8f);
                    ReplyPrompt.Offer(host.transform, "Çay lütfen", "Türk kahvesi", null, i => SitDown(i == 0 ? "çay" : "kahve"), 10f);
                }
                return ReplyPrompt.Open ? "" : "[E]  Kanepeye otur";
            }
            if (hostSeated && Flat(l, Arm) < 2f) { if (e) Subtitles.Say(job.name, "Al şu kurabiyeden de. Kendi ellerimle yaptım.", Pink); return "[E]  " + job.name + " ile konuş"; }
            return "";
        }

        IEnumerator HostToChair()
        {
            yield return new WaitForSeconds(1.8f);
            Transform t = host.transform; Vector3[] way = { new Vector3(-3f, Up, 8.6f), new Vector3(-3.2f, Up, 6.9f), new Vector3(-6.2f, Up, 6.9f), Arm + new Vector3(0.75f, 0f, 0f) };
            foreach (Vector3 q in way)
                while (host != null && (q - t.localPosition).magnitude > 0.08f) { Vector3 d = q - t.localPosition; t.localPosition = Vector3.MoveTowards(t.localPosition, q, 1.15f * Time.deltaTime); t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.LookRotation(d), 7f * Time.deltaTime); host.anim.SetMove(1.15f, true); yield return null; }
            if (host == null) yield break;
            host.anim.SetMove(0f, true); t.localPosition = Arm + new Vector3(0f, -0.06f, 0f); t.localRotation = Quaternion.Euler(0f, 125f, 0f); host.anim.SetSeated(true); hostAnim.BaseOverride = "sit_relax"; hostSeated = true;
        }

        void SitDown(string d)
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; drink = d; sitting = true; lineAt = Time.time + 1.2f; sipAt = 0f; line = 0;
            pl.SetScripted(true); pl.transform.SetPositionAndRotation(FB + Seat + new Vector3(0f, -0.02f, 0f), Quaternion.Euler(0f, 180f, 0f)); pl.Avatar.anim.SetMove(0f, true); pl.Avatar.anim.SetSeated(true); pl.Avatar.SetVisible(false); if (pl.Combat != null) pl.Combat.SetVisible(false);
            if (CameraRig.Instance != null) CameraRig.Instance.SetCinematic(true);
            Transform c = Camera.main.transform; c.position = FB + Seat + new Vector3(0f, 1.2f, -0.05f); c.LookAt(FB + new Vector3(-4.8f, Up + 0.98f, 4.8f));
            if (cup != null) Destroy(cup);
            if (d == "çay") cup = Folk.TeaGlass(flat, new Vector3(-4.35f, Up + 0.47f, 8.35f));
            else { cup = new GameObject("Kahve"); cup.transform.SetParent(flat, false); cup.transform.localPosition = new Vector3(-4.35f, Up + 0.47f, 8.35f); Folk.Cyl(cup.transform, Vector3.up * 0.006f, 0.065f, 0.006f, new Color(0.95f, 0.93f, 0.9f)); Folk.Cyl(cup.transform, Vector3.up * 0.04f, 0.035f, 0.03f, new Color(0.2f, 0.35f, 0.6f)); Folk.Cyl(cup.transform, Vector3.up * 0.071f, 0.031f, 0.002f, new Color(0.25f, 0.13f, 0.06f)); }
            g.Notify("Müge Abla ile Tatlı Sert başladı", UITheme.Amber);
        }

        static readonly string[][] Tv =
        {
            new[] { "Müge Abla", "İyi günler Türkiye! Bugün stüdyomuzda Ortaköy'den kaybolan bir tencere dolma var." },
            new[] { "Konuk", "Müge Hanım, tencereyi pencereye soğusun diye koydum. Döndüm, yok!" },
            new[] { "teyze", "Ben biliyorum onu kim yedi. Yüzünden belli, bak bak!" },
            new[] { "Müge Abla", "Beyefendi, dudağınızın kenarındaki yaprak nedir? Açıklayın lütfen." },
            new[] { "Konuk", "O... yaprak... rüzgârdan Müge Hanım." },
            new[] { "teyze", "Rüzgârmış! Kuzum, bak sen hiç böyle yapma emi?" },
            new[] { "Müge Abla", "Telefon hattımızda bir izleyicimiz var. Buyurun efendim, ne gördünüz?" },
            new[] { "İzleyici", "Ben dolmayı gördüm Müge Hanım. Martı aldı, vapurla Üsküdar'a geçti!" },
            new[] { "teyze", "Aa! Günahını almışız adamın. Çayını tazeleyeyim mi yavrum?" },
            new[] { "Müge Abla", "Martının kimliğini tespit ettik. Reklamlardan sonra stüdyomuzda!" },
        };

        void SofaTick(GameManager g)
        {
            if (stage != Stage.Flat || g.Phase != GamePhase.Playing) { StandUp(); return; }
            if (g.Hud != null) g.Hud.SetPrompt("[E]  Kalk     [BOŞLUK]  Bir yudum " + drink);
            if (screenHead != null) { screenHead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3.1f) * 5f); screenGuest.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.3f + 1f) * 5f); }
            if (Time.time > lineAt) { string[] q = Tv[line++ % Tv.Length]; bool t = q[0] == "teyze"; Subtitles.Say(t ? job.name : q[0] + "  (TV)", q[1], t ? Pink : new Color(0.75f, 0.85f, 1f), 4.6f); lineAt = Time.time + 5f; if (t && host != null) hostAnim.Play(line == 9 ? "facepalm" : "point"); }
            if (GInput.GetKeyDown(KeyCode.Space) && Time.time > sipAt) { sipAt = Time.time + 1.6f; StartCoroutine(Sip(g)); }
            if (GInput.GetKeyDown(KeyCode.E) && !ReplyPrompt.Open) StandUp();
        }
        IEnumerator Sip(GameManager g)
        {
            if (cup == null) yield break;
            Transform t = cup.transform; Vector3 a = new Vector3(-4.35f, Up + 0.47f, 8.35f), b = Seat + new Vector3(0.03f, 1.02f, -0.3f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1.3f) { if (t == null) yield break; float s = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(k * 2f - 1f) * 1.2f); t.localPosition = Vector3.Lerp(a, b, s); t.localRotation = Quaternion.Euler(s * 22f, 0f, 0f); yield return null; }
            if (t != null) { t.localPosition = a; t.localRotation = Quaternion.identity; }
            g.HealPlayer(5);
        }

        void StandUp()
        {
            if (!sitting) return;
            sitting = false; GameManager g = GameManager.I; PlayerController pl = g.Player;
            pl.Avatar.SetVisible(true); pl.Avatar.anim.SetSeated(false); if (pl.Combat != null) pl.Combat.SetVisible(true);
            pl.transform.position = FB + new Vector3(-3f, Up + 0.1f, 8.4f); pl.SetScripted(false); if (g.Hud != null) g.Hud.SetPrompt("");
            CameraRig c = CameraRig.Instance; if (c != null) { c.SetCinematic(false); c.SetTarget(pl.transform, false); c.SnapBehind(); }
            if (stage == Stage.Flat) Subtitles.Say(job.name, "Kalkıyor musun? Daha karpuz kesecektim!", Pink);
        }

        /// <summary>Into her apartment house; ringing her bell upstairs opens the flat.</summary>
        void Up4Bread() { Waypoint.Clear(); Auntie a = job; CityPlus.I.Visit(a.name, W(a.b.door) + Vector3.up * 0.1f, Quaternion.LookRotation(a.b.doorOut).eulerAngles.y, Mathf.Abs(a.b.hid * 37 + 11), a.b.floors, () => { if (job != null) StartCoroutine(GoUp()); }); }
        public void LeaveFlat(bool street = false)
        {
            if (stage != Stage.Flat) return;
            StandUp(); GameManager g = GameManager.I; Auntie a = job; Vector3 back = InteriorManager.I.ReturnPosition;
            InteriorManager.I.EndExternal(); if (street || CityPlus.I == null || !CityPlus.I.BackOnLanding()) g.Player.Teleport(back, Quaternion.LookRotation(a.b.doorOut).eulerAngles.y);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f);
            if (flat != null) flat.gameObject.SetActive(false);
            Finish(a); if (a.go != null) { Say(a, "Bay bay kuzum, yine gel, kapım hep açık!"); a.anim.Play("wave"); }
        }

        GameObject B(string n, Vector3 c, Vector3 s, Color col, bool solid = false) { return MeshFactory.Box(flat, n, c, s, MaterialLibrary.Cloth(col), solid); }
        void Bulb(Vector3 p, float r, float i) { GameObject g = new GameObject("FlatLight"); g.transform.SetParent(flat, false); g.transform.localPosition = p; Light l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = r; l.intensity = i; l.color = new Color(1f, 0.88f, 0.7f); l.shadows = LightShadows.None; }

        void BuildFlat()
        {
            flat = new GameObject("TeyzeFlat").transform; flat.SetParent(transform, false); flat.position = FB;
            Color hall = new Color(0.86f, 0.84f, 0.76f), half = new Color(0.45f, 0.6f, 0.52f), stone = new Color(0.72f, 0.7f, 0.66f), wood = new Color(0.45f, 0.28f, 0.16f), paper = new Color(0.95f, 0.87f, 0.72f), white = new Color(0.95f, 0.95f, 0.92f), red = new Color(0.6f, 0.12f, 0.15f), gold = new Color(0.85f, 0.68f, 0.3f), lace = new Color(0.97f, 0.96f, 0.92f);
            // stairwell
            B("Floor", new Vector3(0f, -0.1f, 1f), new Vector3(2.6f, 0.2f, 3f), stone, true); B("Landing", new Vector3(0f, Up - 0.1f, 9.3f), new Vector3(2.6f, 0.2f, 2.7f), stone, true);
            for (int i = 0; i < 15; i++) { B("Step", new Vector3(0f, (i + 0.5f) * 0.1f, 2.2f + i * 0.4f), new Vector3(2.2f, (i + 1) * 0.2f - i * 0.1f, 0.42f), stone); B("Nose", new Vector3(0f, (i + 1) * 0.2f + 0.002f, 2.02f + i * 0.4f), new Vector3(2.2f, 0.012f, 0.05f), stone * 0.7f); }
            GameObject ramp = B("Ramp", new Vector3(0f, Up * 0.5f - 0.02f, 4.8f), new Vector3(2.2f, 0.12f, 6.7f), stone, true); ramp.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(Up, 6f) * Mathf.Rad2Deg, 0f, 0f); ramp.GetComponent<Renderer>().enabled = false;
            for (int i = 0; i < 16; i++) B("Baluster", new Vector3(0.98f, i * 0.2f + 0.45f, 2f + i * 0.4f), new Vector3(0.03f, 0.9f, 0.03f), new Color(0.15f, 0.15f, 0.17f));
            GameObject rail = B("Handrail", new Vector3(0.98f, Up * 0.5f + 0.9f, 5f), new Vector3(0.07f, 0.05f, 6.75f), wood); rail.transform.localRotation = ramp.transform.localRotation;
            B("WallR", new Vector3(1.2f, 3f, 5f), new Vector3(0.2f, 6.4f, 11.6f), hall, true); B("DadoR", new Vector3(1.095f, 3f, 5f), new Vector3(0.01f, 6f, 11f), hall); B("WallFront", new Vector3(0f, 3f, -0.6f), new Vector3(2.6f, 6.4f, 0.2f), hall, true); B("WallEnd", new Vector3(0f, 3f, 10.75f), new Vector3(2.6f, 6.4f, 0.2f), hall, true);
            B("WallL1", new Vector3(-1.2f, 3f, 3.9f), new Vector3(0.2f, 6.4f, 9.2f), hall, true); B("WallL2", new Vector3(-1.2f, 3f, 10.2f), new Vector3(0.2f, 6.4f, 1f), hall, true); B("DoorTop", new Vector3(-1.2f, Up + 2.7f, 9.1f), new Vector3(0.2f, 1f, 1.4f), hall); B("UnderDoor", new Vector3(-1.2f, 1.4f, 9.1f), new Vector3(0.2f, 2.9f, 1.4f), hall, true); B("HallCeil", new Vector3(0f, 6.1f, 5f), new Vector3(2.8f, 0.2f, 11.8f), white, true);
            B("StreetDoor", new Vector3(0f, 1.1f, -0.48f), new Vector3(1.3f, 2.2f, 0.06f), new Color(0.25f, 0.2f, 0.18f)); MeshFactory.Box(flat, "StreetGlass", new Vector3(0f, 1.5f, -0.44f), new Vector3(0.8f, 1f, 0.02f), MaterialLibrary.Neon(new Color(0.75f, 0.85f, 0.95f), "flatdoor"));
            for (int i = 0; i < 3; i++) B("Mailbox", new Vector3(-1.07f, 1.2f + i * 0.3f, 0.6f), new Vector3(0.1f, 0.26f, 0.5f), new Color(0.55f, 0.6f, 0.62f));
            B("DoorLeaf", new Vector3(-1.75f, Up + 1.07f, 8.36f), new Vector3(0.95f, 2.14f, 0.06f), wood); B("Mat", new Vector3(-0.6f, Up + 0.01f, 9.1f), new Vector3(0.6f, 0.02f, 0.9f), red);
            for (int i = 0; i < 4; i++) B("Shoe", new Vector3(-0.35f + (i % 2) * 0.13f, Up + 0.05f, 9.85f + (i / 2) * 0.35f), new Vector3(0.1f, 0.08f, 0.26f), i < 2 ? new Color(0.3f, 0.18f, 0.12f) : red);   // shoes stay outside

            B("Kapat", new Vector3(0f, Up + 1.4f, 7.95f), new Vector3(2.4f, 2.9f, 0.1f), hall, true); B("DaireKapi", new Vector3(1.08f, Up + 1.05f, 9.2f), new Vector3(0.05f, 2.1f, 0.95f), wood);   // the landing is her own hall now: the way in is the apartment house
            // the sitting room: x -8 … -1.3, z 4.4 … 10.7
            B("RoomFloor", new Vector3(-4.7f, Up - 0.1f, 7.5f), new Vector3(7f, 0.2f, 6.6f), new Color(0.58f, 0.4f, 0.24f), true); B("RoomCeil", new Vector3(-4.7f, Up + 2.9f, 7.5f), new Vector3(7f, 0.2f, 6.6f), white, true);
            B("RoomN", new Vector3(-4.7f, Up + 1.4f, 10.8f), new Vector3(7f, 2.9f, 0.2f), paper, true); B("RoomS", new Vector3(-4.7f, Up + 1.4f, 4.3f), new Vector3(7f, 2.9f, 0.2f), paper, true); B("RoomW", new Vector3(-8.1f, Up + 1.4f, 7.5f), new Vector3(0.2f, 2.9f, 6.6f), paper, true); B("RoomE", new Vector3(-1.32f, Up + 1.4f, 6.4f), new Vector3(0.06f, 2.9f, 4f), paper);
            for (int i = 0; i < 18; i++) B("Stripe", new Vector3(-7.9f + i * 0.38f, Up + 1.4f, 4.405f), new Vector3(0.05f, 2.8f, 0.01f), paper * 0.92f);
            B("Carpet", new Vector3(-4.7f, Up + 0.012f, 7.4f), new Vector3(4.2f, 0.02f, 3.2f), red); B("CarpetIn", new Vector3(-4.7f, Up + 0.02f, 7.4f), new Vector3(3.7f, 0.02f, 2.7f), new Color(0.15f, 0.2f, 0.38f)); B("CarpetMid", new Vector3(-4.7f, Up + 0.028f, 7.4f), new Vector3(2.6f, 0.02f, 1.6f), red * 1.15f); B("CarpetGold", new Vector3(-4.7f, Up + 0.036f, 7.4f), new Vector3(1f, 0.02f, 0.6f), gold);
            // sofa with lace, the auntie's armchair, coffee table with the tea things
            Color sofa = new Color(0.5f, 0.22f, 0.25f);
            B("Sofa", new Vector3(-4.6f, Up + 0.24f, 9.75f), new Vector3(2.8f, 0.48f, 0.95f), sofa, true); B("SofaBack", new Vector3(-4.6f, Up + 0.7f, 10.3f), new Vector3(2.8f, 0.8f, 0.3f), sofa); for (int s = -1; s <= 1; s += 2) { B("SofaArm", new Vector3(-4.6f + s * 1.45f, Up + 0.42f, 9.75f), new Vector3(0.22f, 0.65f, 1f), sofa * 0.85f); B("Lace", new Vector3(-4.6f + s * 0.75f, Up + 0.9f, 10.14f), new Vector3(0.7f, 0.4f, 0.02f), lace); B("Pillow", new Vector3(-4.6f + s * 1.1f, Up + 0.65f, 10f), new Vector3(0.42f, 0.38f, 0.16f), gold); }
            B("Arm", Arm + new Vector3(-0.1f, 0.22f, 0.05f), new Vector3(0.9f, 0.44f, 0.9f), sofa, true); B("ArmBack", Arm + new Vector3(-0.5f, 0.65f, 0.05f), new Vector3(0.22f, 0.85f, 0.9f), sofa);
            B("Table", new Vector3(-4.6f, Up + 0.42f, 8.2f), new Vector3(1.4f, 0.06f, 0.65f), wood, true); for (int i = 0; i < 4; i++) B("TableLeg", new Vector3(-4.6f + (i % 2 == 0 ? -0.62f : 0.62f), Up + 0.2f, 8.2f + (i < 2 ? -0.26f : 0.26f)), new Vector3(0.06f, 0.4f, 0.06f), wood); B("Doily", new Vector3(-4.6f, Up + 0.455f, 8.2f), new Vector3(0.9f, 0.01f, 0.5f), lace);
            Folk.Cyl(flat, new Vector3(-5.05f, Up + 0.56f, 8.15f), 0.11f, 0.1f, new Color(0.78f, 0.8f, 0.82f), "Pot"); Folk.Cyl(flat, new Vector3(-5.05f, Up + 0.73f, 8.15f), 0.08f, 0.07f, new Color(0.85f, 0.87f, 0.9f), "PotTop"); B("Spout", new Vector3(-4.92f, Up + 0.74f, 8.15f), new Vector3(0.12f, 0.03f, 0.03f), new Color(0.85f, 0.87f, 0.9f));
            Folk.Cyl(flat, new Vector3(-4.75f, Up + 0.47f, 8.1f), 0.15f, 0.012f, white, "Plate"); for (int i = 0; i < 7; i++) Folk.Ball(flat, new Vector3(-4.75f + Mathf.Cos(i) * 0.08f, Up + 0.5f, 8.1f + Mathf.Sin(i * 1.0f) * 0.08f), new Vector3(0.07f, 0.04f, 0.07f), new Color(0.86f, 0.66f, 0.36f), "Kurabiye");
            // television with the studio on it
            B("TvStand", new Vector3(-4.8f, Up + 0.28f, 4.75f), new Vector3(2f, 0.56f, 0.5f), wood, true); B("TvLace", new Vector3(-4.8f, Up + 0.565f, 4.78f), new Vector3(1.2f, 0.01f, 0.5f), lace);
            B("TvBody", new Vector3(-4.8f, Up + 1.14f, 4.7f), new Vector3(1.76f, 1.06f, 0.08f), new Color(0.05f, 0.05f, 0.06f));
            Transform tv = new GameObject("Studio").transform; tv.SetParent(flat, false); tv.localPosition = new Vector3(-4.8f, Up + 1.14f, 4.745f); tv.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Func<string, Transform, Vector3, Vector3, Color, Transform> N = (n, pa, p, s, c) => MeshFactory.Box(pa, n, p, s, MaterialLibrary.Neon(c, "tv" + ColorUtility.ToHtmlStringRGB(c)), false, false).transform;
            N("Bg", tv, new Vector3(0f, 0f, 0f), new Vector3(1.66f, 0.96f, 0.005f), new Color(0.3f, 0.16f, 0.42f)); for (int i = 0; i < 6; i++) N("Panel", tv, new Vector3(-0.69f + i * 0.276f, 0.14f, -0.004f), new Vector3(0.2f, 0.6f, 0.004f), i % 2 == 0 ? new Color(0.45f, 0.25f, 0.6f) : new Color(0.75f, 0.35f, 0.55f));
            N("Desk", tv, new Vector3(0f, -0.22f, -0.016f), new Vector3(1.3f, 0.2f, 0.004f), new Color(0.8f, 0.78f, 0.75f)); N("DeskTop", tv, new Vector3(0f, -0.12f, -0.018f), new Vector3(1.36f, 0.03f, 0.004f), new Color(0.5f, 0.3f, 0.2f));
            for (int i = 0; i < 2; i++)
            {
                Transform p = new GameObject("Person").transform; p.SetParent(tv, false); p.localPosition = new Vector3(i == 0 ? -0.34f : 0.36f, -0.1f, -0.01f);
                N("Body", p, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.2f, 0.004f), i == 0 ? new Color(0.15f, 0.45f, 0.5f) : new Color(0.35f, 0.36f, 0.4f));
                Transform h = new GameObject("Head").transform; h.SetParent(p, false); h.localPosition = new Vector3(0f, 0.18f, -0.002f);
                N("Hair", h, new Vector3(0f, 0.09f, 0f), new Vector3(0.16f, 0.19f, 0.003f), i == 0 ? new Color(0.32f, 0.18f, 0.1f) : new Color(0.12f, 0.1f, 0.1f)); N("Face", h, new Vector3(0f, 0.075f, -0.003f), new Vector3(0.11f, 0.14f, 0.003f), new Color(0.9f, 0.7f, 0.58f)); for (int s = -1; s <= 1; s += 2) N("Eye", h, new Vector3(s * 0.027f, 0.09f, -0.006f), new Vector3(0.016f, 0.012f, 0.002f), new Color(0.1f, 0.08f, 0.08f)); N("Mouth", h, new Vector3(0f, 0.04f, -0.006f), new Vector3(0.04f, 0.01f, 0.002f), new Color(0.7f, 0.25f, 0.25f));
                if (i == 0) screenHead = h; else screenGuest = h;
            }
            N("Strip", tv, new Vector3(0f, -0.4f, -0.02f), new Vector3(1.66f, 0.14f, 0.004f), new Color(0.7f, 0.1f, 0.2f)); N("Live", tv, new Vector3(0.66f, 0.4f, -0.02f), new Vector3(0.26f, 0.09f, 0.004f), new Color(0.85f, 0.1f, 0.1f));
            Words(tv, "MÜGE ABLA İLE TATLI SERT", new Vector3(0f, -0.4f, -0.026f), new Vector2(1.5f, 0.09f)); Words(tv, "CANLI", new Vector3(0.66f, 0.4f, -0.026f), new Vector2(0.2f, 0.055f));
            // china cabinet, window with lace, family pictures, clock, plants, the bead
            B("Cabinet", new Vector3(-7.6f, Up + 1.05f, 5f), new Vector3(0.8f, 2.1f, 1f), wood, true); for (int y = 0; y < 3; y++) for (int i = 0; i < 4; i++) Folk.Cyl(flat, new Vector3(-7.18f, Up + 0.85f + y * 0.42f, 4.68f + i * 0.21f), 0.07f, 0.06f, i % 2 == 0 ? white : new Color(0.3f, 0.45f, 0.7f), "China");
            MeshFactory.Box(flat, "Window", new Vector3(-7.99f, Up + 1.6f, 7.6f), new Vector3(0.02f, 1.4f, 2f), MaterialLibrary.Neon(new Color(0.7f, 0.83f, 0.95f), "flatwindow")); for (int s = -1; s <= 1; s += 2) B("Curtain", new Vector3(-7.9f, Up + 1.45f, 7.6f + s * 1.05f), new Vector3(0.1f, 2.1f, 0.6f), new Color(0.75f, 0.35f, 0.35f)); B("Tulle", new Vector3(-7.93f, Up + 1.85f, 7.6f), new Vector3(0.02f, 0.9f, 2f), lace); B("CurtainRod", new Vector3(-7.88f, Up + 2.52f, 7.6f), new Vector3(0.05f, 0.05f, 3f), gold);
            for (int i = 0; i < 3; i++) { B("Frame", new Vector3(-5.6f + i, Up + 1.85f - (i % 2) * 0.12f, 10.69f), new Vector3(0.56f, 0.44f, 0.03f), gold); B("Photo", new Vector3(-5.6f + i, Up + 1.85f - (i % 2) * 0.12f, 10.67f), new Vector3(0.48f, 0.36f, 0.02f), new Color(0.6f, 0.66f, 0.62f)); Folk.Ball(flat, new Vector3(-5.68f + i, Up + 1.87f - (i % 2) * 0.12f, 10.66f), new Vector3(0.1f, 0.13f, 0.02f), new Color(0.88f, 0.7f, 0.58f), "Face"); Folk.Ball(flat, new Vector3(-5.52f + i, Up + 1.85f - (i % 2) * 0.12f, 10.66f), new Vector3(0.1f, 0.13f, 0.02f), new Color(0.85f, 0.66f, 0.54f), "Face"); }
            for (int q = 0; q < 3; q++) Folk.Cyl(flat, new Vector3(-2.2f, Up + 2.2f, 10.69f - q * 0.012f), 0.14f - q * 0.045f, 0.01f, q == 0 ? new Color(0.05f, 0.15f, 0.65f) : q == 1 ? white : new Color(0.1f, 0.1f, 0.15f), "Nazar").transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Folk.Cyl(flat, new Vector3(-2f, Up + 0.22f, 5.2f), 0.2f, 0.22f, new Color(0.65f, 0.35f, 0.22f), "Pot"); for (int i = 0; i < 9; i++) B("Leaf", new Vector3(-2f + Mathf.Cos(i * 0.7f) * 0.16f, Up + 0.8f + (i % 3) * 0.14f, 5.2f + Mathf.Sin(i * 0.7f) * 0.16f), new Vector3(0.05f, 0.75f, 0.16f), new Color(0.2f, 0.45f + (i % 3) * 0.06f, 0.22f)).transform.localRotation = Quaternion.Euler(Mathf.Sin(i * 0.7f) * 18f, i * 40f, -Mathf.Cos(i * 0.7f) * 18f);
            B("LampRod", new Vector3(-4.7f, Up + 2.6f, 7.4f), new Vector3(0.02f, 0.4f, 0.02f), gold); MeshFactory.Box(flat, "LampShade", new Vector3(-4.7f, Up + 2.35f, 7.4f), new Vector3(0.5f, 0.16f, 0.5f), MaterialLibrary.Neon(new Color(1f, 0.86f, 0.62f), "flatlamp"));
            Bulb(new Vector3(-4.7f, Up + 2.1f, 7.4f), 8f, 2.6f); Bulb(new Vector3(-6.6f, Up + 2f, 6f), 6f, 1.4f); Bulb(new Vector3(0f, 2.6f, 1.2f), 7f, 1.8f); Bulb(new Vector3(0f, 5.4f, 8.6f), 8f, 2f);
            List<GameObject> l = new List<GameObject>(); foreach (MeshRenderer m in flat.GetComponentsInChildren<MeshRenderer>()) { MeshFilter f = m.GetComponent<MeshFilter>(); if (!m.transform.IsChildOf(tv) && m.enabled && f != null && f.sharedMesh != null && f.sharedMesh.isReadable) l.Add(m.gameObject); }
            try { StaticBatchingUtility.Combine(l.ToArray(), flat.gameObject); } catch (Exception) { }
        }
        static void Words(Transform p, string s, Vector3 at, Vector2 box)
        {
            GameObject g = new GameObject("Words"); g.transform.SetParent(p, false); g.transform.localPosition = at; TextMesh m = g.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 96; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = Color.white; m.text = s;
            g.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(m.font); g.AddComponent<WorldTextFit>().Target = box;
        }

        // ------------------------------------------------------------------ QA: -vcTeyze=ask|basket|home|no|shop
        int force;
        /// <summary>Trailer shoot: the player stands under a balcony. 0 = she can be talked to, 1 = she has already invited the player up.</summary>
        public IEnumerator Film(int mode)
        {
            GameManager g = GameManager.I; if (OrtakoyMap.I.balconies.Count < 4) yield break;
            OrtakoyMap.Balcony b = OrtakoyMap.I.balconies[3]; Vector3 at = W(mode == 1 ? b.door : b.ground) + b.outward * 3f + Vector3.up * 0.3f;
            if (basket != null) Destroy(basket.gameObject); if (rope != null) Destroy(rope.gameObject); stage = Stage.None; job = null; busy = false;
            g.Player.Teleport(at, Quaternion.LookRotation(-b.outward).eulerAngles.y);
            Auntie a = null; for (float t = Time.time + 5f; Time.time < t && (!known.TryGetValue(b, out a) || a.go == null);) yield return null;
            if (a == null || a.go == null) { Debug.Log("[Cekim] teyze yok"); yield break; }
            a.called = a.served = false; a.quiet = 0f; waitAt = Time.time + 999f; if (mode == 1) { job = a; stage = Stage.Invited; }
        }

        IEnumerator Qa(string mode)
        {
            GameManager g; while ((g = GameManager.I) == null || g.Player == null || g.Phase != GamePhase.Playing || OrtakoyMap.I == null || OrtakoyMap.I.balconies.Count == 0 || !OrtakoyMap.PlayerInside) yield return null;
            yield return new WaitForSeconds(4f);
            string[] mp = mode.Split(','); mode = mp[0]; int pick = mp.Length > 1 ? int.Parse(mp[1]) : 3;
            force = mode == "home" ? 2 : 1; errands = mode == "home" ? 1 : 0;
            if (mode == "shop") { ShopInstance sh = OrtakoyMap.I.shops.FindAll(x => Esnaf.Handles(x.kind))[pick]; Debug.Log("[QA teyze] shop " + sh.name); Esnaf.I.Enter(sh); if (mp.Length > 2) { yield return new WaitForSeconds(2f); Esnaf.I.Open(); } yield break; }
            OrtakoyMap.Balcony b = OrtakoyMap.I.balconies[pick]; Vector3 at = W(b.ground) + b.outward * 2.5f + Vector3.up * 0.3f;
            g.Player.Teleport(at, Quaternion.LookRotation(-b.outward).eulerAngles.y); if (CameraRig.Instance != null) CameraRig.Instance.Pitch = 8f;
            yield return new WaitForSeconds(2f); Auntie a; if (!known.TryGetValue(b, out a)) { Debug.Log("[QA teyze] not spawned"); yield break; }
            Debug.Log("[QA teyze] " + a.name + " at " + b.floor + " above street " + (b.floor.y - b.ground.y)); Ask(a);
            yield return new WaitForSecondsRealtime(3f); if (mode == "ask") yield break;
            ReplyPrompt.QaPick(mode == "no" ? 1 : 0); yield return new WaitForSeconds(2f); Debug.Log("[QA teyze] stage=" + stage + " busy=" + busy + " phase=" + g.Phase); if (mode == "no") yield break;
            Bread = 2; yield return new WaitForSeconds(4.5f); if (mode == "home") ReplyPrompt.QaPick(0);
            float t = Time.time + 12f; while (stage != Stage.Basket && stage != Stage.Invited && Time.time < t) yield return null;
            Debug.Log("[QA teyze] stage=" + stage); yield return new WaitForSeconds(1f);
            if (mode == "basket") { yield return FillBasket(); Debug.Log("[QA teyze] done stage=" + stage + " served=" + a.served); yield break; }
            Up4Bread(); yield return new WaitForSeconds(4f); yield return CityPlus.I.QaRing(); yield return new WaitForSeconds(4f); Debug.Log("[QA teyze] flat pos=" + (g.Player.transform.position - FB));
            g.Player.Teleport(FB + new Vector3(-1.9f, Up + 0.2f, 9.1f), 250f); yield return new WaitForSeconds(9f); SitDown("çay"); yield return new WaitForSeconds(7f); StartCoroutine(Sip(g)); yield return new WaitForSeconds(3f); StandUp(); yield return new WaitForSeconds(1f); LeaveFlat(); Debug.Log("[QA teyze] out stage=" + stage);
        }
    }
}
