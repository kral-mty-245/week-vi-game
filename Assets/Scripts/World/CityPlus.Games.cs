using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: places to play: mini golf, archery, water park, circus, maze, ice rink, theatre, karaoke, the running track and the window cleaners' platform.</summary>
    public partial class CityPlus
    {
        static Material Paint(float r, float g, float b) { return MaterialLibrary.CarPaint(C(r, g, b)); }
        static float Side7 { get { return GInput.GetAxis("Horizontal"); } } static float Fore7 { get { return GInput.GetAxisRaw("Vertical"); } }
        void Board7(Transform t, string text, Color c, Vector3 at, float w, float yaw = 180f) { foreach (float x in new[] { -w * 0.45f, w * 0.45f }) MeshFactory.Cylinder(t, "Direk", new Vector3(at.x + x, at.y * 0.5f, at.z), 0.05f, at.y, MaterialLibrary.Metal, 8); MeshFactory.NeonSign(t, "Tabela" + text, text, c, at + Vector3.up * 0.4f, w, 0.75f, yaw); }
        /// <summary>A result for the others in an online game: what, how much.</summary>
        static void Tell(string what, float v) { if (NetSession.Playing) NetSession.I.SendFun(NetSession.Everyone, "M|" + what + "|" + OnlineFun.F(v), true); }
        public static void Told(string who, string what, float v)
        {
            string s = what == "golf" ? "mini golfü " + v.ToString("0") + " vuruşta bitirdi" : what == "ok" ? "okçulukta " + v.ToString("0") + " puan yaptı" : what == "kosu" ? "koşu parkurunu " + Clock7(v) + " koştu" : what == "buz" ? "buz pistinde 3 turu " + Clock7(v) + " attı" : what == "sarki" ? "karaokede %" + v.ToString("0") + " yaptı" : what == "ip" ? "sirkte ipi geçti" : null; if (s != null && G != null) G.Notify(who + " " + s + ".", UITheme.Cyan);
        }

        // ------------------------------------------------------------------ 79 mini golf, nine holes
        class Hole { public Vector3 c; public float yaw, hx; public List<Rect> walls = new List<Rect>(); public bool mill; public Transform t, blades; } readonly List<Hole> holes = new List<Hole>(); Transform golfBall;
        void Golf()
        {
            holes.Clear(); Transform t = Lot("MiniGolf", "Mini golf", 30f, place == 0 ? 520f : 380f, 8.6f, 8.6f); if (t == null) return; Material grass = M(C(0.16f, 0.55f, 0.24f)), rim = Paint(0.93f, 0.93f, 0.9f), red = Paint(0.85f, 0.15f, 0.12f), blue = Paint(0.15f, 0.35f, 0.85f), black = M(C(0.03f, 0.03f, 0.03f)); B(t, "Zemin", 0f, 0.02f, 0f, 17.2f, 0.04f, 17.2f, M(C(0.62f, 0.5f, 0.36f)));
            for (int i = 0; i < 9; i++)
            {
                Hole h = new Hole { c = new Vector3((i % 3 - 1) * 5.7f, 0.05f, (i / 3 - 1) * 5.7f), yaw = i % 2 * 180f }; h.hx = i == 0 ? 0f : ((i * 37) % 11 / 10f - 0.5f) * 1.1f; Transform g = new GameObject("Delik" + (i + 1)).transform; g.SetParent(t, false); g.localPosition = h.c; g.localRotation = Quaternion.Euler(0f, h.yaw, 0f); h.t = g; B(g, "Cim", 0f, 0.02f, 0f, 1.9f, 0.05f, 5f, grass, true);
                foreach (float x in new[] { -1f, 1f }) B(g, "Kenar", x, 0.1f, 0f, 0.12f, 0.2f, 5.1f, rim); foreach (float z in new[] { -2.52f, 2.52f }) B(g, "Kenar", 0f, 0.1f, z, 2.1f, 0.2f, 0.12f, rim); MeshFactory.Cylinder(g, "Cukur", new Vector3(h.hx, 0.048f, 1.95f), 0.13f, 0.01f, black, 16); MeshFactory.Cylinder(g, "Bayrak", new Vector3(h.hx, 0.5f, 1.95f), 0.012f, 1f, rim, 6); B(g, "Flama", h.hx + 0.14f, 0.9f, 1.95f, 0.26f, 0.16f, 0.02f, i % 2 == 0 ? red : blue);
                if (i == 1 || i == 6) h.walls.Add(new Rect(-0.95f, -0.1f, 1.1f, 0.18f)); if (i == 2 || i == 8) h.walls.Add(new Rect(-0.3f, 0.2f, 0.6f, 0.6f)); if (i == 3 || i == 6) h.walls.Add(new Rect(-0.15f, 0.9f, 1.1f, 0.18f)); if (i == 5) { h.walls.Add(new Rect(-0.95f, 0.3f, 0.6f, 0.2f)); h.walls.Add(new Rect(0.35f, 0.3f, 0.6f, 0.2f)); } if (i == 7) { h.walls.Add(new Rect(-0.95f, -0.8f, 0.7f, 0.18f)); h.walls.Add(new Rect(0.25f, 0.1f, 0.7f, 0.18f)); h.walls.Add(new Rect(-0.95f, 0.95f, 0.7f, 0.18f)); }
                foreach (Rect r in h.walls) B(g, "Engel", r.center.x, 0.14f, r.center.y, r.width, 0.22f, r.height, red);
                if (i == 4) { h.mill = true; foreach (float x in new[] { -0.62f, 0.62f }) { h.walls.Add(new Rect(x - 0.33f, 0.3f, 0.66f, 0.5f)); B(g, "Ayak", x, 0.35f, 0.55f, 0.66f, 0.7f, 0.5f, rim); } B(g, "Govde", 0f, 1.25f, 0.55f, 1.6f, 1.2f, 0.6f, rim); B(g, "Cati", 0f, 1.98f, 0.55f, 1.2f, 0.3f, 0.7f, red); h.blades = new GameObject("Kanatlar").transform; h.blades.SetParent(g, false); h.blades.localPosition = new Vector3(0f, 1.18f, 0.18f); for (int k = 0; k < 4; k++) { GameObject b = B(h.blades, "Kanat", 0f, 0f, 0f, 0.2f, 1.1f, 0.03f, blue); b.transform.localRotation = Quaternion.Euler(0f, 0f, k * 90f); b.transform.localPosition = Quaternion.Euler(0f, 0f, k * 90f) * Vector3.up * 0.55f; } }
                holes.Add(h);
            }
            Board7(t, "MİNİ GOLF", C(0.4f, 1f, 0.5f), new Vector3(0f, 2.6f, 8.4f), 4.5f); Add(t.TransformPoint(new Vector3(0f, 0.1f, 8.2f)), 3f, () => playing ? null : "[E]  Mini golf  ·  9 delik  ·  $15" + (SlotPrefs.HasKey("golf") ? "  ·  rekor " + SlotPrefs.GetFloat("golf").ToString("0") : ""), () => { if (Cost(15)) Play(GolfRun()); });
        }
        IEnumerator GolfRun()
        {
            int total = 0; string mate = Companions.FriendState; int his = 0; golfBall = MeshFactory.Sphere(root, "GolfTopu", Vector3.zero, Vector3.one * 0.11f, MaterialLibrary.Neon(Color.white, "golftop")).transform; Transform aim = B(root, "GolfOk", 0f, 0f, 0f, 0.04f, 0.01f, 1.1f, MaterialLibrary.Neon(C(1f, 0.85f, 0.2f), "golfok")).transform;
            for (int n = 0; n < (Mini.Qa ? 2 : holes.Count); n++)
            {
                Hole h = holes[n]; Vector2 p = new Vector2(0f, -2.1f); int hits = 0; float ang = 0f; bool inHole = false; golfBall.position = h.t.TransformPoint(new Vector3(p.x, 0.1f, p.y)); Transform seat = Hold(h.t.TransformPoint(new Vector3(-1.45f, 0f, -2.2f)), h.t.eulerAngles.y, 4.4f, 1.9f);
                while (!inHole && hits < 7)
                {
                    float pow = 0f, dir = 1f; bool held = false, shot = false; aim.gameObject.SetActive(true);
                    while (!shot)
                    {
                        yield return null; if (G.IsModalOpen) continue; if (Mini.Quit) { Destroy(aim.gameObject); Destroy(golfBall.gameObject); golfBall = null; yield break; } ang += Side7 * Time.deltaTime * 55f; Vector2 d2 = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)); aim.position = h.t.TransformPoint(new Vector3(p.x + d2.x * 0.65f, 0.07f, p.y + d2.y * 0.65f)); aim.rotation = h.t.rotation * Quaternion.Euler(0f, ang, 0f); if (h.blades != null) h.blades.localRotation = Quaternion.Euler(0f, 0f, Time.time * 70f);
                        bool e = GInput.GetKey(KeyCode.E) || Mini.Qa && pow < 0.55f; if (e) { held = true; pow += dir * Time.deltaTime * 0.85f; if (pow > 1f) { pow = 1f; dir = -1f; } if (pow < 0f) { pow = 0f; dir = 1f; } } else if (held) shot = true;
                        Pl.RidePrompt = "[A] [D]  yön   ·   [E]  basılı tut: güç  " + Meter(pow) + "   ·   [Boşluk]  bırak"; Mini.Show("DELİK " + (n + 1) + " / 9", h.mill ? "Kanatlar geçidi kapatmadan vur" : hits == 0 ? "Topu bayrağın dibine sok" : hits + ". vuruştan sonra", "Toplam " + total + (mate.Length > 1 ? "   ·   " + mate + " " + his : ""));
                    }
                    hits++; aim.gameObject.SetActive(false); Sound(Sfx.MetalPing, 0.35f, 1.7f); if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Shove, 0.5f); Vector2 v = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)) * (0.7f + pow * 6.2f); float roll = 0f;
                    while (v.magnitude > 0.06f && roll < 9f && !inHole)
                    {
                        float dt = Mathf.Min(Time.deltaTime, 0.05f); roll += dt; for (int s = 0; s < 6; s++) { p += v * dt / 6f; GolfHit(h, ref p, ref v); if ((p - new Vector2(h.hx, 1.95f)).magnitude < 0.13f && v.magnitude < 2.6f) { inHole = true; break; } } v *= Mathf.Exp(-0.75f * dt); v = Vector2.MoveTowards(v, Vector2.zero, dt * 0.35f);
                        if (h.blades != null) h.blades.localRotation = Quaternion.Euler(0f, 0f, Time.time * 70f); golfBall.position = h.t.TransformPoint(new Vector3(p.x, inHole ? 0f : 0.1f, p.y)); yield return null;
                    }
                }
                if (!inHole) hits++; total += hits; Sound(inHole ? Sfx.Success : Sfx.Fail, 0.5f, inHole && hits == 1 ? 1.3f : 1f); int f = 1 + (int)(dice.NextDouble() * 3.4f); if (mate.Length > 1) his += f; G.Notify((hits == 1 && inHole ? "TEK VURUŞ!" : inHole ? hits + " vuruş" : "Olmadı, sıradaki") + (mate.Length > 1 ? "  ·  " + mate + ": " + f : ""), hits <= 2 ? UITheme.Good : UITheme.Amber); yield return new WaitForSeconds(1f);
            }
            Destroy(aim.gameObject); Destroy(golfBall.gameObject); golfBall = null; bool best = Best("golf", total, true); if (mate.Length > 1) Say(mate, his < total ? "Kazandım! " + his + "'e " + total + ". Rövanş ister misin?" : his == total ? "Berabere! Bir dahakine görürsün." : "Ya ben o yel değirmenini hiç sevmedim zaten."); Tell("golf", total); Pay(total <= 18 ? 200 : total <= 27 ? 90 : 25, 60, "Mini golf bitti: " + total + " vuruş" + (best ? "  ·  YENİ REKOR" : ""));
        }
        void GolfHit(Hole h, ref Vector2 p, ref Vector2 v)
        {
            const float r = 0.055f; if (p.x < -0.94f + r) { p.x = -0.94f + r; v.x = Mathf.Abs(v.x) * 0.75f; } if (p.x > 0.94f - r) { p.x = 0.94f - r; v.x = -Mathf.Abs(v.x) * 0.75f; } if (p.y < -2.46f + r) { p.y = -2.46f + r; v.y = Mathf.Abs(v.y) * 0.75f; } if (p.y > 2.46f - r) { p.y = 2.46f - r; v.y = -Mathf.Abs(v.y) * 0.75f; }
            foreach (Rect w in h.walls) Bump(w, ref p, ref v, r); if (h.mill && Mathf.Repeat(Time.time * 70f, 90f) < 32f) Bump(new Rect(-0.3f, 0.1f, 0.6f, 0.12f), ref p, ref v, r);
        }
        static void Bump(Rect w, ref Vector2 p, ref Vector2 v, float r)
        {
            if (p.x < w.xMin - r || p.x > w.xMax + r || p.y < w.yMin - r || p.y > w.yMax + r) return; float a = p.x - w.xMin + r, b = w.xMax + r - p.x, c = p.y - w.yMin + r, d = w.yMax + r - p.y, m = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d));
            if (m == a) { p.x = w.xMin - r; v.x = -Mathf.Abs(v.x) * 0.75f; } else if (m == b) { p.x = w.xMax + r; v.x = Mathf.Abs(v.x) * 0.75f; } else if (m == c) { p.y = w.yMin - r; v.y = -Mathf.Abs(v.y) * 0.75f; } else { p.y = w.yMax + r; v.y = Mathf.Abs(v.y) * 0.75f; }
        }
        static string Meter(float k) { int n = Mathf.Clamp(Mathf.RoundToInt(k * 10f), 0, 10); return new string('■', n) + new string('□', 10 - n); }

        // ------------------------------------------------------------------ 82 archery with wind
        Vector3 bowAt; float bowYaw; Transform butt;
        void Archery()
        {
            Transform t = Lot("Okculuk", "Okçuluk", 40f, place == 0 ? 560f : 420f, 3f, 12.5f); if (t == null) return; B(t, "Cim", 0f, 0.02f, 0f, 6f, 0.04f, 25f, M(C(0.3f, 0.5f, 0.24f))); B(t, "Cizgi", 0f, 0.05f, -10.4f, 5f, 0.02f, 0.12f, Paint(1f, 1f, 1f)); B(t, "Arka", 0f, 1.5f, 12f, 6f, 3f, 0.3f, MaterialLibrary.Wood, true);
            butt = new GameObject("Hedef").transform; butt.SetParent(t, false); butt.localPosition = new Vector3(0f, 1.45f, 11f); Color[] c = { C(0.95f, 0.95f, 0.95f), C(0.08f, 0.08f, 0.08f), C(0.15f, 0.45f, 0.95f), C(0.9f, 0.15f, 0.12f), C(1f, 0.85f, 0.15f) }; for (int i = 0; i < 5; i++) { Transform d = MeshFactory.Cylinder(butt, "Halka", new Vector3(0f, 0f, -0.02f * i), 1f - i * 0.2f, 0.05f, M(c[i]), 28).transform; d.localRotation = Quaternion.Euler(90f, 0f, 0f); }
            foreach (float x in new[] { -0.6f, 0.6f }) { GameObject g = B(t, "Ayak", x, 0.7f, 11.25f, 0.1f, 1.7f, 0.1f, MaterialLibrary.Wood); g.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f); } MeshFactory.Bench(t, new Vector3(-2.2f, 0.05f, -11.6f), 0f); Board7(t, "OKÇULUK", C(1f, 0.8f, 0.3f), new Vector3(0f, 2.7f, -12.3f), 3.6f, 0f); bowAt = t.TransformPoint(new Vector3(0f, 0.05f, -10.8f)); bowYaw = t.eulerAngles.y;
            Add(bowAt, 2.6f, () => playing ? null : "[E]  Okçuluk  ·  5 ok  ·  $10" + (SlotPrefs.HasKey("ok") ? "  ·  rekor " + SlotPrefs.GetFloat("ok").ToString("0") : ""), () => { if (Cost(10)) Play(ArcheryRun()); });
        }
        IEnumerator ArcheryRun()
        {
            Hold(bowAt, bowYaw, 0f); Transform cam = CameraRig.Main != null ? CameraRig.Main.Cam.transform : Camera.main.transform; Transform dot = MeshFactory.Sphere(root, "Nisan", Vector3.zero, Vector3.one * 0.045f, MaterialLibrary.Neon(C(1f, 0.3f, 0.2f), "nisan")).transform; Destroy(dot.GetComponent<Collider>()); int sum = 0; Material wood = MaterialLibrary.Wood; List<GameObject> arrows = new List<GameObject>();
            for (int n = 0; n < 5; n++)
            {
                float wind = ((float)dice.NextDouble() * 2f - 1f) * 5.5f, pow = 0f; bool held = false, shot = false;
                while (!shot)
                {
                    yield return null; if (G.IsModalOpen) continue; if (Mini.Quit) { Destroy(dot.gameObject); foreach (GameObject g in arrows) Destroy(g); yield break; } Vector3 sway = cam.right * Mathf.Sin(Time.time * 1.7f) * 0.004f + cam.up * Mathf.Sin(Time.time * 2.3f) * 0.004f; dot.position = cam.position + (cam.forward + sway).normalized * 5f; bool e = GInput.GetKey(KeyCode.E) || Mini.Qa && pow < 1f; if (e) { held = true; pow = Mathf.Min(1f, pow + Time.deltaTime * 0.9f); } else if (held) { if (pow < 0.25f) { held = false; pow = 0f; } else shot = true; }
                    Pl.RidePrompt = "[E]  basılı tut: yayı ger  " + Meter(pow) + "  ·  bırakınca atar   ·   [Boşluk]  bırak"; Mini.Show("OK " + (n + 1) + " / 5", "Rüzgâr " + (wind < 0f ? "◄ " : "") + Mathf.Abs(wind).ToString("0.0", CultureInfo.InvariantCulture) + (wind >= 0f ? " ►" : "") + "   ·   ters tarafa pay bırak", sum + " puan");
                }
                Sound(Sfx.Whiz, 0.5f); GameObject a = B(root, "Ok", 0f, 0f, 0f, 0.02f, 0.02f, 0.75f, wood); arrows.Add(a); Vector3 p = cam.position + cam.forward * 0.5f + cam.right * 0.06f, v = (dot.position - cam.position).normalized * (16f + 22f * pow), right = butt.right; if (Mini.Qa) v = (butt.position + Vector3.up * 1.1f - right * wind * 0.12f - p).normalized * 38f; bool done = false; float fly = 0f; int pts = 0;
                while (!done)
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.04f); fly += dt; for (int s = 0; s < 4 && !done; s++) { Vector3 o = p; v += (Vector3.down * 9.8f + right * wind) * dt / 4f; p += v * dt / 4f; Vector3 lo = butt.InverseTransformPoint(o), lp = butt.InverseTransformPoint(p); if (lo.z < -0.1f && lp.z >= -0.1f) { Vector3 h = Vector3.Lerp(lo, lp, (-0.1f - lo.z) / (lp.z - lo.z)); float r = new Vector2(h.x, h.y).magnitude; if (r < 1f) { pts = Mathf.Clamp(10 - (int)(r * 10f), 1, 10); p = butt.TransformPoint(h + Vector3.back * 0.25f); done = true; } } if (p.y < bowAt.y || lp.z > 0.9f || fly > 4f) done = true; }
                    a.transform.position = p; a.transform.rotation = Quaternion.LookRotation(v); yield return null;
                }
                sum += pts; Sound(pts > 0 ? Sfx.Impact : Sfx.Pump, 0.5f, 1.4f); G.Notify(pts >= 10 ? "TAM ON İKİDEN!  10 puan" : pts > 0 ? pts + " puan" : "Iska", pts >= 8 ? UITheme.Good : pts > 0 ? UITheme.Amber : UITheme.Muted); yield return new WaitForSeconds(0.8f);
            }
            Destroy(dot.gameObject); foreach (GameObject g in arrows) Destroy(g, 4f); bool best = Best("ok", sum, false); Tell("ok", sum); Pay(sum >= 40 ? 180 : sum >= 25 ? 70 : sum >= 12 ? 20 : 0, 45, "Okçuluk: " + sum + " / 50 puan" + (best ? "  ·  YENİ REKOR" : ""));
        }

        // ------------------------------------------------------------------ 88 water park: three slides, wave pool, lazy river
        readonly List<Vector3[]> chutes = new List<Vector3[]>(); Transform aqua;
        void WaterPark()
        {
            chutes.Clear(); aqua = Lot("SuParki", "Su parkı", 40f, 620f, 10f, 10f, 0f, 150f); if (aqua == null) return; Transform t = aqua; Material water = MaterialLibrary.Glass("suparki", new Color(0.15f, 0.65f, 0.9f, 0.75f), 0.96f), tile = M(C(0.82f, 0.87f, 0.9f)), rim = Paint(0.95f, 0.95f, 0.97f); B(t, "Zemin", 0f, 0.03f, 0f, 20f, 0.06f, 20f, tile);
            for (int i = 0; i < 28; i++) { float a = i * Mathf.PI * 2f / 28f; Quaternion q = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f); foreach (float[] k in new[] { new[] { 8.6f, 0.28f, 0f }, new[] { 6.7f, 0.28f, 0f }, new[] { 7.65f, 1.7f, 1f } }) { GameObject g = B(t, k[2] > 0f ? "Nehir" : "Kenar", Mathf.Cos(a) * k[0], k[2] > 0f ? 0.22f : 0.25f, Mathf.Sin(a) * k[0], k[1], k[2] > 0f ? 0.04f : 0.42f, k[0] * 0.235f, k[2] > 0f ? water : rim); g.transform.localRotation = q; } }
            MeshFactory.Cylinder(t, "Havuz", new Vector3(2f, 0.2f, 1.6f), 3.6f, 0.08f, water, 32); for (int i = 0; i < 20; i++) { float a = i * Mathf.PI * 2f / 20f; GameObject g = B(t, "HavuzKenar", 2f + Mathf.Cos(a) * 3.7f, 0.2f, 1.6f + Mathf.Sin(a) * 3.7f, 0.22f, 0.34f, 1.22f, rim); g.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f); }
            B(t, "Kule", -4f, 6f, -3f, 2.4f, 0.16f, 2.4f, Paint(0.98f, 0.78f, 0.1f), true); foreach (float x in new[] { -5f, -3f }) foreach (float z in new[] { -4f, -2f }) B(t, "Ayak", x, 3f, z, 0.16f, 6f, 0.16f, Paint(0.15f, 0.4f, 0.85f)); B(t, "KuleCati", -4f, 8.4f, -3f, 3f, 0.12f, 3f, Paint(0.9f, 0.2f, 0.15f)); for (int i = 0; i < 12; i++) B(t, "Basamak", -4f - 1.35f, 0.5f + i * 0.5f, -3f - 0.9f + i * 0.16f, 0.5f, 0.06f, 0.3f, rim);
            Material[] cs = { Paint(0.95f, 0.25f, 0.2f), Paint(0.2f, 0.75f, 0.35f), Paint(0.95f, 0.6f, 0.1f) }; for (int k = 0; k < 3; k++)
            {
                List<Vector3> l = new List<Vector3>(); int n = 34; for (int i = 0; i <= n; i++) { float u = i / (float)n; Vector3 a = new Vector3(-2.9f, 6.1f, -3f + (k - 1) * 0.75f), b = new Vector3(0.4f + k * 0.4f, 0.5f, 0.6f + (k - 1) * 1.4f); Vector3 p = Vector3.Lerp(a, b, u); if (k == 1) { float w = u * Mathf.PI * 4f; p += new Vector3(Mathf.Sin(w) * 1.3f, 0f, (Mathf.Cos(w) - 1f) * 1.1f) * Mathf.Sin(u * Mathf.PI); } else if (k == 2) p += new Vector3(0f, Mathf.Sin(u * Mathf.PI * 5f) * 0.45f * (1f - u), 0f); else p.y = Mathf.Lerp(6.1f, 0.5f, 1f - Mathf.Pow(1f - u, 1.9f)); l.Add(p); } chutes.Add(l.ToArray());
                for (int i = 0; i < n; i++) { Vector3 d = l[i + 1] - l[i]; Quaternion q = Quaternion.LookRotation(d); GameObject g = B(t, "Oluk", 0f, 0f, 0f, 0.7f, 0.05f, d.magnitude * 1.08f, cs[k]); g.transform.localPosition = (l[i] + l[i + 1]) * 0.5f; g.transform.localRotation = q; foreach (float x in new[] { -0.36f, 0.36f }) { GameObject s = B(t, "Yan", 0f, 0f, 0f, 0.05f, 0.3f, d.magnitude * 1.08f, cs[k]); s.transform.localPosition = g.transform.localPosition + q * new Vector3(x, 0.14f, 0f); s.transform.localRotation = q; } }
            }
            Board7(t, "SU PARKI", C(0.3f, 0.8f, 1f), new Vector3(0f, 2.8f, 9.7f), 5f); for (int i = 0; i < (SmartBoard.On ? 2 : 5); i++) { float a = i * 1.3f; Man m = Person(t.TransformPoint(new Vector3(Mathf.Cos(a) * 9.4f, 0.06f, Mathf.Sin(a) * 9.4f)), dice.Next(360), null, t); m.r.anim.SetTalking(i % 2 == 0); }
            Add(t.TransformPoint(new Vector3(-5.6f, 0.1f, -1.4f)), 2.2f, () => playing ? null : "[E]  Kaydıraklar  ·  $8", () => Play(SlideAsk())); Add(t.TransformPoint(new Vector3(2f, 0.1f, 6.1f)), 2f, () => playing ? null : "[E]  Dalga havuzuna gir", () => Play(Waves())); Add(t.TransformPoint(new Vector3(9.4f, 0.1f, 0f)), 2f, () => playing ? null : "[E]  Lastiğe bin, nehirde süzül", () => Play(River()));
        }
        IEnumerator SlideAsk()
        {
            yield return Choose("KAYDIRAKLAR", "Hangisinden kayacaksın?", 0f, "DİK  ·  en hızlısı", "DÖNERLİ  ·  dört viraj", "TÜMSEKLİ  ·  mideyi tut", "VAZGEÇ"); if (picked < 0 || picked > 2 || !Cost(8)) yield break; Vector3[] l = chutes[picked]; Transform s = Hold(aqua.TransformPoint(l[0]), aqua.eulerAngles.y + 90f, 3.4f, 1.2f, true); Pl.FunTilt = true; float at = 0f, v = 1.5f, scream = 1.2f, top = 0f;
            while (at < l.Length - 1.01f && Holding) { int i = (int)at; Vector3 d = l[i + 1] - l[i]; float len = d.magnitude; v += (-d.y / len * 9.8f - v * 0.42f) * Time.deltaTime; v = Mathf.Max(v, 1.4f); top = Mathf.Max(top, v); at += v * Time.deltaTime / len; i = Mathf.Min((int)at, l.Length - 2); s.position = aqua.TransformPoint(Vector3.Lerp(l[i], l[i + 1], at - i) + Vector3.up * 0.02f) - Vector3.up * 0.42f; s.rotation = Quaternion.Slerp(s.rotation, Quaternion.LookRotation(aqua.TransformDirection(l[i + 1] - l[i])), Time.deltaTime * 9f); scream -= Time.deltaTime; if (scream < 0f) { scream = 9f; Sound(Sfx.Scream, 0.25f, 1.3f); } Pl.RidePrompt = Mathf.RoundToInt(v * 3.6f) + " km/s"; yield return null; }
            Sound(Sfx.Splash, 0.9f); Pl.FunTilt = false; Release(aqua.TransformPoint(new Vector3(2f, 0.15f, 5.9f)), aqua.eulerAngles.y); G.AddXp(12); G.Notify("Şlap! En yüksek hız " + Mathf.RoundToInt(top * 3.6f) + " km/s", UITheme.Cyan);
        }
        IEnumerator Waves() { Transform s = Hold(aqua.TransformPoint(new Vector3(2f, -0.7f, 1.6f)), aqua.eulerAngles.y, 4f, 1.7f); Vector3 b = s.position; float t = 0f; while (Holding && t < 60f && !GInput.GetKeyDown(KeyCode.E)) { t += Time.deltaTime; float big = Mathf.Repeat(t, 14f) > 8f ? 1f : 0.25f; s.position = b + Vector3.up * Mathf.Sin(t * 2.4f) * 0.32f * big + aqua.right * Mathf.Sin(t * 1.1f) * 0.6f * big; Pl.RidePrompt = big > 0.5f ? "BÜYÜK DALGA!   ·   [E]  çık" : "Dalga geliyor...   ·   [E]  çık"; if (big > 0.5f && Time.frameCount % 70 == 0) Sound(Sfx.Splash, 0.4f); yield return null; } G.HealPlayer(20); Release(aqua.TransformPoint(new Vector3(2f, 0.15f, 5.9f)), aqua.eulerAngles.y); }
        IEnumerator River()
        {
            Transform s = Hold(aqua.TransformPoint(new Vector3(7.65f, -0.12f, 0f)), aqua.eulerAngles.y, 4f, 1.4f, true); Transform tube = new GameObject("Lastik").transform; tube.SetParent(s, false); tube.localPosition = new Vector3(0f, 0.36f, 0f); for (int i = 0; i < 14; i++) { float a = i * Mathf.PI * 2f / 14f; GameObject g = MeshFactory.Sphere(tube, "L", new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f), Vector3.one * 0.3f, Paint(i % 2 == 0 ? 0.95f : 1f, i % 2 == 0 ? 0.3f : 0.95f, i % 2 == 0 ? 0.3f : 0.95f)); }
            float an = 0f; while (Holding && an < Mathf.PI * 4f && !GInput.GetKeyDown(KeyCode.E)) { an += Time.deltaTime * 0.17f; s.position = aqua.TransformPoint(new Vector3(Mathf.Cos(an) * 7.65f, -0.12f + Mathf.Sin(Time.time * 1.6f) * 0.03f, Mathf.Sin(an) * 7.65f)); s.rotation = aqua.rotation * Quaternion.Euler(0f, -an * Mathf.Rad2Deg + Mathf.Sin(Time.time * 0.5f) * 30f, 0f); Pl.RidePrompt = "Ohh, miss...   ·   [E]  çık"; yield return null; } G.HealPlayer(30); Release(s != null ? aqua.TransformPoint(new Vector3(Mathf.Cos(an) * 9.4f, 0.15f, Mathf.Sin(an) * 9.4f)) : Me, aqua.eulerAngles.y);
        }

        // ------------------------------------------------------------------ 95 the circus: no animals, but a rope to walk
        Transform tent; readonly List<Transform> balls = new List<Transform>(); Transform trapeze;
        void Circus()
        {
            balls.Clear(); tent = Lot("Sirk", "Sirk", 50f, 640f, 9f, 9f, 0f, 160f); if (tent == null) return; Transform t = tent; Material red = M(C(0.8f, 0.1f, 0.12f)), white = M(C(0.95f, 0.93f, 0.88f)), gold = Paint(0.98f, 0.75f, 0.15f); MeshFactory.Cylinder(t, "Kum", new Vector3(0f, 0.04f, 0f), 8.8f, 0.08f, M(C(0.75f, 0.6f, 0.4f)), 32); const int N = 24;
            for (int i = 0; i < N; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / N, len = 9.5f; Quaternion q = Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f); if (i != 5 && i != 6) { GameObject g = B(t, "Duvar", Mathf.Cos(a) * 8.7f, 1.6f, Mathf.Sin(a) * 8.7f, 2.32f, 3.2f, 0.08f, i % 2 == 0 ? red : white, true); g.transform.localRotation = q; }
                GameObject r = B(t, "Cati", 0f, 0f, 0f, 1.35f, 0.06f, len, i % 2 == 0 ? red : white); r.transform.localPosition = new Vector3(Mathf.Cos(a) * 4.4f, 5.6f, Mathf.Sin(a) * 4.4f); r.transform.localRotation = q * Quaternion.Euler(28f, 0f, 0f);
            }
            MeshFactory.Cylinder(t, "Ana direk", new Vector3(0f, 4f, 3.4f), 0.12f, 8f, gold, 10); foreach (float x in new[] { -4.6f, 4.6f }) { MeshFactory.Cylinder(t, "IpDirek", new Vector3(x, 2f, -2.5f), 0.08f, 4f, gold, 8); B(t, "Sahan", x, 4f, -2.5f, 0.9f, 0.08f, 0.9f, gold); } B(t, "Ip", 0f, 4.04f, -2.5f, 9f, 0.035f, 0.035f, white); B(t, "File", 0f, 1.1f, -2.5f, 8.6f, 0.03f, 3f, M(C(0.25f, 0.35f, 0.5f)));
            Man clown = Person(t.TransformPoint(new Vector3(2f, 0.08f, 1f)), t.eulerAngles.y, null, t); clown.r.SetShirt(C(1f, 0.8f, 0.1f)); clown.r.SetPants(C(0.15f, 0.6f, 0.95f)); MeshFactory.Sphere(clown.r.torso, "Burun", new Vector3(0f, 0.62f, 0.17f), Vector3.one * 0.07f, MaterialLibrary.Neon(C(1f, 0.1f, 0.1f), "burun")); for (int i = 0; i < 4; i++) balls.Add(MeshFactory.Sphere(t, "Top", Vector3.zero, Vector3.one * 0.14f, Paint(i == 0 ? 0.95f : 0.2f, i == 1 ? 0.9f : 0.3f, i == 2 ? 0.95f : 0.2f)).transform);
            trapeze = new GameObject("Trapez").transform; trapeze.SetParent(t, false); trapeze.localPosition = new Vector3(-1f, 7f, 3.2f); foreach (float x in new[] { -0.35f, 0.35f }) B(trapeze, "Halat", x, -1.3f, 0f, 0.025f, 2.6f, 0.025f, white); B(trapeze, "Cubuk", 0f, -2.6f, 0f, 0.8f, 0.05f, 0.05f, gold); Man ac = Person(t.position, 0f, null, trapeze); ac.t.localPosition = new Vector3(0f, -3.4f, 0f); ac.t.localRotation = Quaternion.identity; ac.r.anim.SetSeated(true); ac.r.SetShirt(C(0.55f, 0.2f, 0.85f));
            for (int i = 0; i < (SmartBoard.On ? 3 : 9); i++) { float a = Mathf.PI * (1.1f + i * 0.09f); Man m = Person(t.TransformPoint(new Vector3(Mathf.Cos(a) * 7.4f, 0.08f, Mathf.Sin(a) * 7.4f)), t.eulerAngles.y + 90f - a * Mathf.Rad2Deg + 180f, null, t); if (i % 3 == 0) m.r.anim.SetTalking(true); } if (place == 2) NomiCity.AddLamp(NomiCity.I.transform.InverseTransformPoint(t.position) + Vector3.up * 5f);
            Board7(t, "SİRK", C(1f, 0.75f, 0.2f), new Vector3(0f, 3.9f, 8.9f), 4f); Add(t.TransformPoint(new Vector3(-4.6f, 0.1f, -0.6f)), 2.2f, () => playing ? null : "[E]  İpte yürü  ·  altında file var", () => Play(Rope())); Add(t.TransformPoint(new Vector3(2f, 0.1f, 2.6f)), 2f, () => playing ? null : "[E]  Palyaçoya selam ver", () => { clown.r.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 1.6f); Say("Palyaço", One(new[] { "Dört top, iki el, sıfır endişe!", "Burnum kırmızı çünkü çok ciddiyim!", "Hayvan yok bizde, bütün maymunluğu ben yaparım!", "Alkış yoksa top da yok! Hah, şaka şaka." })); });
        }
        /// <summary>The roof is away while the player is on the rope, so that the camera sees something.</summary>
        IEnumerator TopBack(List<Renderer> l) { yield return null; while (playing) yield return null; foreach (Renderer r in l) if (r != null) r.enabled = true; }
        IEnumerator Rope()
        {
            Say("Cambaz Lale", "Aşağı bakma, karşıya bak. Hangi yana düşüyorsan ters yana yaslan."); Transform s = Hold(tent.TransformPoint(new Vector3(-4.3f, 4.06f, -2.5f)), tent.eulerAngles.y + 90f, 4.2f, 1.7f); Pl.FunTilt = true; List<Renderer> top7 = new List<Renderer>(); foreach (Renderer r7 in tent.GetComponentsInChildren<Renderer>()) if (r7.name == "Cati" || r7.name == "Duvar") { r7.enabled = false; top7.Add(r7); } StartCoroutine(TopBack(top7)); float x = -4.3f, b = 0f, vb = 0f, gust = 0f;
            while (Holding && x < 4.4f)
            {
                float dt = Time.deltaTime; gust = Mathf.PerlinNoise(Time.time * 0.8f, 7f) - 0.5f; vb += (b * 1.5f + gust * 2.2f + (Mini.Qa ? -b * 6f - vb * 3f : Side7 * 3.4f)) * dt; vb *= 1f - dt * 0.6f; b += vb * dt; bool go = Fore7 > 0.1f || GInput.GetKey(KeyCode.E) || Mini.Qa; if (go) x += dt * 0.85f; Pl.FunWalk = go ? 0.7f : 0f; s.position = tent.TransformPoint(new Vector3(x, 4.06f, -2.5f)); s.rotation = tent.rotation * Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, -b * 38f); Mini.Show("İP CAMBAZI", "[W] yürü   ·   [A] [D] dengeyi tut", "%" + Mathf.RoundToInt((x + 4.3f) / 8.7f * 100f)); Pl.RidePrompt = b > 0.45f ? "◄ SOLA YASLAN!" : b < -0.45f ? "SAĞA YASLAN! ►" : "Güzel, devam..."; if (GInput.GetKeyDown(KeyCode.Space)) break;
                if (Mathf.Abs(b) > 1f) { Sound(Sfx.Scream, 0.3f, 1.2f); float fall = 0f; Vector3 p = s.position; while (fall < 0.75f) { fall += dt = Time.deltaTime; p += Vector3.down * 9f * fall * dt; if (p.y > tent.position.y + 1.1f) s.position = p; yield return null; } Pl.FunTilt = false; Release(tent.TransformPoint(new Vector3(x, 0.15f, -0.4f)), tent.eulerAngles.y); Say("Cambaz Lale", "File bunun için var! Bir daha, bu sefer nefes al."); yield break; }
                yield return null;
            }
            bool ok = x >= 4.4f; Pl.FunTilt = false; Release(tent.TransformPoint(new Vector3(4.6f, 0.15f, -0.6f)), tent.eulerAngles.y); if (!ok) yield break; Tell("ip", 1f); bool first = Due("sirk.ip", 1); Done("sirk.ip"); Say("Cambaz Lale", "Bravo! Yarın gel, tulumunu dikeriz."); for (int i = 0; i < 3; i++) Sound(Sfx.Scream, 0.12f, 1.7f); Pay(first ? 150 : 20, 50, "İpi geçtin!");
        }
        void TickCircus()
        {
            if (tent == null || (tent.position - Me).sqrMagnitude > 3600f) return; float x = Time.time; for (int i = 0; i < balls.Count; i++) { float u = Mathf.Repeat(x * 0.75f + i / (float)balls.Count, 1f), a = u * Mathf.PI * 2f; balls[i].localPosition = new Vector3(2f + Mathf.Cos(a) * 0.42f, 1.35f + Mathf.Max(0f, Mathf.Sin(a)) * 1.5f, 1.35f); } if (trapeze != null) trapeze.localRotation = Quaternion.Euler(Mathf.Sin(x * 1.5f) * 38f, 0f, 0f);
        }

        // ------------------------------------------------------------------ 94 the maze: another way every week
        void Maze()
        {
            Transform t = Lot("Labirent", "Labirent bahçesi", 50f, 460f, 9.6f, 9.6f, 0f, 120f); if (t == null) return; const int N = 9; int week = G.Day / 7; System.Random r = new System.Random(week * 977 + 13); bool[,] e = new bool[N, N], s = new bool[N, N], seen = new bool[N, N]; Stack<Vector2Int> st = new Stack<Vector2Int>(); st.Push(new Vector2Int(4, 0)); seen[4, 0] = true;
            while (st.Count > 0) { Vector2Int c = st.Peek(); List<Vector2Int> o = new List<Vector2Int>(); foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { Vector2Int q = c + d; if (q.x >= 0 && q.y >= 0 && q.x < N && q.y < N && !seen[q.x, q.y]) o.Add(q); } if (o.Count == 0) { st.Pop(); continue; } Vector2Int k = o[r.Next(o.Count)]; seen[k.x, k.y] = true; if (k.x > c.x) e[c.x, c.y] = true; else if (k.x < c.x) e[k.x, k.y] = true; else if (k.y > c.y) s[c.x, c.y] = true; else s[k.x, k.y] = true; st.Push(k); }
            Material hedge = M(C(0.13f, 0.36f, 0.15f)); B(t, "Cakil", 0f, 0.03f, 0f, 19f, 0.06f, 19f, M(C(0.72f, 0.67f, 0.56f))); const float S = 2.05f; Func<int, float> X = i => (i - 4) * S; Func<float, float, float, float, GameObject> H = (x, z, w, d) => B(t, "Cit", x, 1.2f, z, w, 2.4f, d, hedge, true);
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { if (i < N - 1 && !e[i, j]) H(X(i) + S * 0.5f, X(j), 0.36f, S + 0.36f); if (j < N - 1 && !s[i, j]) H(X(i), X(j) + S * 0.5f, S + 0.36f, 0.36f); }
            float edge = N * S * 0.5f; foreach (float x in new[] { -edge, edge }) H(x, 0f, 0.36f, edge * 2f); H(0f, edge, edge * 2f, 0.36f); foreach (float x in new[] { -1f, 1f }) H(x * (edge + S * 0.5f) * 0.5f, -edge, edge - S * 0.5f, 0.36f);
            MeshFactory.Cylinder(t, "Kaide", new Vector3(0f, 0.35f, 0f), 0.4f, 0.7f, Paint(0.9f, 0.9f, 0.88f), 16); Transform cup = MeshFactory.Sphere(t, "Odul", new Vector3(0f, 0.95f, 0f), Vector3.one * 0.42f, MaterialLibrary.Neon(C(1f, 0.8f, 0.2f), "odul")).transform; cup.gameObject.SetActive(SlotPrefs.GetInt("labirent", -1) != week); Board7(t, "LABİRENT", C(0.4f, 1f, 0.6f), new Vector3(0f, 3f, -edge - 0.3f), 4f, 0f); float began = 0f;
            Add(t.TransformPoint(new Vector3(0f, 0.1f, -edge)), 1.7f, () => { if (began == 0f) began = Time.time; return SlotPrefs.GetInt("labirent", -1) == week ? "Labirent  ·  bu haftanın ödülü alındı" : "Labirent  ·  ortadaki altın küreyi bul"; }, () => { began = Time.time; Say("Ağaç Dayı", "Her hafta yolunu değiştiririm. Sağ elini çitten ayırma, er geç çıkarsın."); });
            Add(t.TransformPoint(new Vector3(0f, 0.1f, 0f)), 1.5f, () => SlotPrefs.GetInt("labirent", -1) == week ? null : "[E]  Altın küreyi al", () => { SlotPrefs.SetInt("labirent", week); cup.gameObject.SetActive(false); Pay(500, 120, "Labirenti çözdün" + (began > 0f ? "  ·  " + Clock7(Time.time - began) : "")); });
        }

        // ------------------------------------------------------------------ 89 an ice rink in winter
        Transform ice; bool skating; Man rival; float rivalA;
        void Rink()
        {
            ice = null; if (!WeatherSystem.Winter) return; ice = Lot("BuzPisti", "Buz pisti", 20f, 420f, 9f, 9f, 0f, 130f); if (ice == null) return; Transform t = ice; MeshFactory.Cylinder(t, "Buz", new Vector3(0f, 0.05f, 0f), 8.6f, 0.08f, MaterialLibrary.Glass("buz", new Color(0.78f, 0.9f, 1f, 0.95f), 0.98f), 40, true); Material rail = Paint(0.95f, 0.95f, 0.98f), red = Paint(0.85f, 0.12f, 0.12f);
            for (int i = 0; i < 32; i++) { if (i == 7 || i == 8) continue; float a = (i + 0.5f) * Mathf.PI * 2f / 32f; GameObject g = B(t, "Bant", Mathf.Cos(a) * 8.75f, 0.5f, Mathf.Sin(a) * 8.75f, 0.12f, 1f, 1.75f, i % 4 == 0 ? red : rail, true); g.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f); if (i % 4 == 0) MeshFactory.Sphere(t, "Isik", new Vector3(Mathf.Cos(a) * 8.75f, 1.2f, Mathf.Sin(a) * 8.75f), Vector3.one * 0.22f, MaterialLibrary.Neon(i % 8 == 0 ? C(1f, 0.8f, 0.4f) : C(0.4f, 0.8f, 1f), "pist" + i % 8)); }
            Transform tree = new GameObject("Cam").transform; tree.SetParent(t, false); for (int i = 0; i < 4; i++) MeshFactory.Cylinder(tree, "Dal", new Vector3(0f, 0.9f + i * 0.75f, 0f), 1.1f - i * 0.25f, 0.7f, M(C(0.1f, 0.36f + i * 0.03f, 0.18f)), 14, i == 0); MeshFactory.Sphere(tree, "Yildiz", new Vector3(0f, 3.75f, 0f), Vector3.one * 0.3f, MaterialLibrary.Neon(C(1f, 0.85f, 0.2f), "yildiz")); rival = Person(t.TransformPoint(new Vector3(5f, 0.1f, 0f)), 0f, null, t); rivalA = 0f; Board7(t, "BUZ PİSTİ", C(0.5f, 0.85f, 1f), new Vector3(0f, 2.7f, 9f), 4f);
            Add(t.TransformPoint(new Vector3(0f, 0.1f, 8.9f)), 2.4f, () => playing ? null : "[E]  Paten kirala  ·  $6", () => { if (Cost(6)) Play(Skate()); });
        }
        void TickRink(float dt) { TickCircus(); if (ice == null || rival == null || (ice.position - Me).sqrMagnitude > 3600f) return; rivalA += dt * (skating ? 0.98f : 0.7f); float r = 5.4f + Mathf.Sin(rivalA * 0.7f) * 0.7f; rival.t.localPosition = new Vector3(Mathf.Cos(rivalA) * r, 0.1f, Mathf.Sin(rivalA) * r); rival.t.localRotation = Quaternion.Euler(0f, -rivalA * Mathf.Rad2Deg, 0f) * Quaternion.Euler(0f, 0f, 9f); rival.r.anim.SetMove(0.5f, true); }
        IEnumerator Skate()
        {
            skating = true; Transform s = Hold(ice.TransformPoint(new Vector3(0f, 0.1f, 5.5f)), ice.eulerAngles.y + 90f, 5f, 1.8f); Pl.FunTilt = true; Vector2 p = new Vector2(0f, 5.5f); float yaw = 90f, v = 0f, down = 0f, sum = 0f, last = Mathf.Atan2(p.y, p.x), t = 0f, lean = 0f; rivalA = Mathf.PI * 0.5f; float r0 = rivalA; bool done = false; Vector2 vel = Vector2.zero;
            while (Holding)
            {
                float dt = Time.deltaTime; if (G.IsModalOpen) { yield return null; continue; } if (GInput.GetKeyDown(KeyCode.Space)) break; if (!done) t += dt; float turn = Side7, f = Fore7; if (Mini.Qa) { f = 1f; Vector2 want = new Vector2(p.y, -p.x).normalized; Vector2 now = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)); turn = Mathf.Clamp((now.y * want.x - now.x * want.y) * 3f - (p.magnitude - 5.5f) * -0.4f, -1f, 1f); }
                if (down > 0f) { down -= dt; v = Mathf.MoveTowards(v, 0f, dt * 6f); } else { v = Mathf.Clamp(v + f * dt * 3.2f - v * 0.22f * dt, -1.5f, 7.5f); yaw += turn * dt * 105f; if (Mathf.Abs(turn) > 0.85f && v > 6.3f && dice.NextDouble() < dt * 0.7f) { down = 1.5f; Sound(Sfx.Land, 0.7f); G.Notify(One(new[] { "Hoop! Buz sert çıktı.", "Düştün! Virajda yavaşla.", "Popon buz tuttu!" }), UITheme.Amber); } }
                Vector2 dir = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)) * v; vel = Vector2.Lerp(vel, dir, dt * 2.6f); p += vel * dt; if (p.magnitude > 8.2f) { p = p.normalized * 8.2f; vel = Vector2.Reflect(vel, p.normalized) * 0.5f; v *= 0.5f; Sound(Sfx.Impact, 0.4f); } if (p.magnitude < 1.35f) { p = p.normalized * 1.35f; v *= 0.4f; }
                lean = Mathf.Lerp(lean, down > 0f ? 82f : -turn * v * 2.4f, dt * 7f); s.position = ice.TransformPoint(new Vector3(p.x, 0.1f, p.y)); s.rotation = ice.rotation * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, lean); Pl.FunWalk = v > 0.5f && down <= 0f ? 0.45f : 0f;
                float a = Mathf.Atan2(p.y, p.x); sum += Mathf.DeltaAngle(last * Mathf.Rad2Deg, a * Mathf.Rad2Deg); last = a; float lap = Mathf.Abs(sum) / 360f, his = (rivalA - r0) / (Mathf.PI * 2f); Mini.Show("BUZ PİSTİ", done ? "Keyfine bak, istediğin kadar kay" : "[W] hızlan   ·   [A] [D] dön   ·   3 tur yarış", done ? "" : "Tur " + Mathf.Min(3, (int)lap + 1) + "/3   ·   " + Clock7(t)); Pl.RidePrompt = Mathf.RoundToInt(Mathf.Abs(v) * 3.6f) + " km/s   ·   [Boşluk]  çık";
                if (!done && lap >= 3f) { done = true; bool win = his < 3f, best = Best("buz", t, true); Tell("buz", t); Pay(win ? 80 : 15, 35, (win ? "Kazandın!  " : "Rakibin önce bitirdi.  ") + Clock7(t) + (best ? "  ·  YENİ REKOR" : "")); } yield return null;
            }
            skating = false; Pl.FunTilt = false; if (ice != null) Release(ice.TransformPoint(new Vector3(0f, 0.15f, 9.6f)), ice.eulerAngles.y);
        }

        // ------------------------------------------------------------------ 80 the theatre
        static readonly string[][] Plays = {
            new[] { "KAYIP BAVUL", "Bavulum! Bavulum nerede?|Sakin olun beyefendi, birlikte bakalım.|Ben balık alacaktım.|Yağmur mu başladı?", "İçinde ne vardı peki?|Bir fotoğraf ve eski bir mektup.|Yedi tane karpuz.|Bilmem, sorma.", "Mektubu kim yazmıştı?|Yıllar önce ayrıldığım kardeşim.|Postacı.|Ben okuma bilmem.", "Kardeşinizin adı Kemal miydi?|Evet! Siz nereden biliyorsunuz?|Hayır, Ayşe Teyze.|Saat kaç oldu?", "Çünkü Kemal benim!|Kardeşim! Bunca yıl sonra...|Öyleyse bavulu geri ver.|İyi günler, ben kaçtım." },
            new[] { "SON VAPUR", "Son vapur kalktı mı?|Kalkmadı, sizi bekliyor.|Vapur diye bir şey yok.|Ben dondurma satıyorum.", "Biletim yok ama.|Bu gece bilet sormuyorlar.|O zaman yüz.|Bana ne.", "Karşıda ne var ki?|Işıkları yanan bir ev.|Bir otopark.|Karanlık, bir şey yok.", "Ya kimse beklemiyorsa?|Işığı kim yaktı o zaman?|Boşuna gitme.|Hesabı sen öde.", "Haklısın. Gidiyorum.|Elveda demeyin, yolunuz açık olsun.|Şapkamı geri ver.|Perdeyi kapatın!" } };
        Transform stageT; Man actor7;
        void Theatre()
        {
            stageT = Lot("Tiyatro", "Açık hava tiyatrosu", 30f, 420f, 6f, 7f, 0f, 110f); if (stageT == null) return; Transform t = stageT; Material wood = MaterialLibrary.Wood, red = M(C(0.6f, 0.06f, 0.1f)); B(t, "Sahne", 0f, 0.4f, -3.8f, 9f, 0.8f, 5f, wood, true); B(t, "Fon", 0f, 2.7f, -6.2f, 9f, 3.8f, 0.15f, M(C(0.15f, 0.22f, 0.4f)), true); foreach (float x in new[] { -4.3f, 4.3f }) for (int i = 0; i < 4; i++) B(t, "Perde", x + (x < 0f ? i : -i) * 0.28f, 2.7f, -1.5f - (i % 2) * 0.1f, 0.3f, 3.8f, 0.12f, red); B(t, "Ust", 0f, 4.7f, -1.5f, 9.4f, 0.6f, 0.3f, red); MeshFactory.Sphere(t, "Ay", new Vector3(2.6f, 3.7f, -6f), Vector3.one * 0.8f, MaterialLibrary.Neon(C(1f, 0.95f, 0.75f), "sahneay"));
            for (int r = 0; r < 3; r++) for (int i = 0; i < 6; i++) { Vector3 p = new Vector3(-3f + i * 1.2f, 0.25f, 1.6f + r * 1.5f); B(t, "Sandalye", p.x, 0.25f, p.z, 0.45f, 0.5f, 0.45f, red); if ((r * 6 + i) % (SmartBoard.On ? 5 : 2) == 0) { Man m = Person(t.TransformPoint(new Vector3(p.x, 0.02f, p.z)), t.eulerAngles.y + 180f, null, t); m.r.anim.SetSeated(true); } }
            actor7 = Person(t.TransformPoint(new Vector3(1.4f, 0.8f, -3.6f)), t.eulerAngles.y - 90f, null, t); if (place == 2) NomiCity.AddLamp(NomiCity.I.transform.InverseTransformPoint(t.TransformPoint(new Vector3(0f, 4.2f, -2f)))); else MeshFactory.StreetLight(t, new Vector3(5.6f, 0f, -0.5f), 200f); Board7(t, "TİYATRO", C(1f, 0.6f, 0.5f), new Vector3(0f, 2.6f, 6.8f), 4f);
            Add(t.TransformPoint(new Vector3(-4.6f, 0.1f, -0.7f)), 2.4f, () => playing ? null : Due("tiyatro", 1) ? "[E]  Sahneye çık, rolünü oyna" : "Tiyatro  ·  yarınki oyunda görüşürüz", () => { if (Due("tiyatro", 1)) Play(Acting()); });
        }
        IEnumerator Acting()
        {
            string[] play = Plays[G.Day % Plays.Length]; Done("tiyatro"); Say("Yönetmen", "Baş oyuncu gelmedi, rol senin! Doğru sözü, vakit geçmeden söyle."); yield return new WaitForSeconds(3f); Hold(stageT.TransformPoint(new Vector3(-1.2f, 0.8f, -3.6f)), stageT.eulerAngles.y + 90f, 6.5f, 1.6f); Pl.RidePrompt = play[0]; int good = 0;
            for (int i = 1; i < play.Length && Holding; i++)
            {
                string[] l = play[i].Split('|'); actor7.r.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 2.2f); Say("Oyuncu", l[0], 5f); yield return new WaitForSeconds(1.6f); int rot = Mini.Qa ? 0 : dice.Next(3); string[] o = { l[1 + rot % 3], l[1 + (rot + 1) % 3], l[1 + (rot + 2) % 3] }; yield return Choose(play[0], "\"" + l[0] + "\"\n\nSıra sende! 7 saniyen var.", 7f, o); bool ok = picked >= 0 && (rot + picked) % 3 == 0;
                if (picked >= 0) { Say("Nomi", o[picked], 3.5f); if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 2f); } if (ok) good++; yield return new WaitForSeconds(1.8f); if (!ok) Say("Seyirci", picked < 0 ? "Sözünü mü unuttu?" : One(new[] { "Hahaha! Bu oyunda böyle bir laf var mıydı?", "Ne dedi, ne dedi?" }), 2.5f); Sound(ok ? Sfx.Success : Sfx.Fail, 0.35f); yield return new WaitForSeconds(1.2f);
            }
            int n = play.Length - 1; for (int i = 0; i < 6; i++) { Sound(Sfx.Pump, 0.25f, 1.6f + i * 0.05f); yield return new WaitForSeconds(0.13f); } Say("Yönetmen", good == n ? "Muhteşem! Ayakta alkışlıyorlar!" : good >= 3 ? "Güzeldi. Biraz da prova lazım." : "Neyse, dekor güzeldi."); Release(); Pay(good * 45, good * 20, "Perde kapandı: " + good + " / " + n + " doğru söz");
        }

        // ------------------------------------------------------------------ 81 karaoke with our own melodies
        static readonly string[] SongNames = { "SAHİL YOLU", "MAVİ GÖMLEK", "GECE TRAMVAYI" }; static readonly int[][] Songs7 = { new[] { 0, -99, 4, -99, 7, -99, 4, 0, 2, -99, 5, -99, 4, -99, -99, -99, 0, -99, 4, -99, 9, -99, 7, 4, 5, -99, 2, -99, 0 }, new[] { 0, 3, 5, -99, 7, 5, 3, -99, 0, 3, 5, -99, 3, 0, -2, -99, 0, 3, 5, -99, 8, 7, 5, -99, 3, 5, 3, 0, -99, -2, 0 }, new[] { 7, 5, 4, 5, 7, -99, 12, -99, 11, 9, 7, 9, 4, -99, -99, 2, 4, 5, 9, 7, 5, 4, 2, -99, 0, 2, 4, 7, 5, -99, 2, 0 } };
        void Karaoke()
        {
            Transform t = Lot("Karaoke", "Karaoke", 25f, 480f, 3.4f, 3.4f); if (t == null) return; Material dark = M(C(0.12f, 0.08f, 0.2f)); B(t, "Sahne", 0f, 0.12f, 0f, 6.4f, 0.24f, 6.4f, dark, true); B(t, "Arka", 0f, 1.9f, -3f, 6.4f, 3.4f, 0.15f, dark, true); for (int i = 0; i < 7; i++) B(t, "Isik", -2.7f + i * 0.9f, 1.8f, -2.88f, 0.12f, 2.6f, 0.05f, MaterialLibrary.Neon(Color.HSVToRGB(i / 7f, 0.75f, 1f), "kar" + i)); MeshFactory.Cylinder(t, "Mikrofon", new Vector3(0f, 0.95f, 0.6f), 0.02f, 1.4f, MaterialLibrary.Metal, 8); MeshFactory.Sphere(t, "Bas", new Vector3(0f, 1.68f, 0.6f), Vector3.one * 0.1f, M(C(0.1f, 0.1f, 0.1f))); Board7(t, "KARAOKE", C(1f, 0.4f, 0.8f), new Vector3(0f, 3.4f, -2.7f), 3.6f);
            for (int i = 0; i < (SmartBoard.On ? 2 : 4); i++) { Man m = Person(t.TransformPoint(new Vector3(-1.8f + i * 1.2f, 0.24f, 2.7f)), t.eulerAngles.y + 180f, null, t); if (i % 2 == 0) m.r.anim.SetTalking(true); }
            Add(t.TransformPoint(new Vector3(0f, 0.3f, 0.4f)), 2f, () => playing ? null : "[E]  Karaoke  ·  $5", () => Play(Sing(t)));
        }
        IEnumerator Sing(Transform t)
        {
            yield return Choose("KARAOKE", "Üçü de bizim melodilerimiz. Nota çizgiye gelince [E].", 0f, SongNames[0] + "  ·  kolay", SongNames[1] + "  ·  orta", SongNames[2] + "  ·  zor", "VAZGEÇ"); int k = picked; if (k < 0 || k > 2 || !Cost(5)) yield break; Hold(t.TransformPoint(new Vector3(0f, 0.24f, 0.1f)), t.eulerAngles.y, 4.2f, 1.7f); if (Pl.Avatar != null) Pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 12f);
            yield return Mini.Song(SongNames[k], Songs7[k], k == 0 ? 0.36f : k == 1 ? 0.3f : 0.25f); if (Mini.Left) yield break; int p = Mathf.RoundToInt(Mini.Hit * 100f); bool best = Best("karaoke" + k, p, false); Tell("sarki", p); Say("Seyirci", p >= 90 ? "Bir daha! Bir daha!" : p >= 60 ? "Fena değil, sesi var çocuğun!" : "Cesaret alkışı bu!"); Release(); Pay(p >= 90 ? 120 : p >= 60 ? 40 : 0, 30, SongNames[k] + "  ·  %" + p + (best ? "  ·  YENİ REKOR" : ""));
        }

        // ------------------------------------------------------------------ 96 the running track with one's own ghost
        readonly List<Vector3> track = new List<Vector3>(); Transform ghost7;
        void Track()
        {
            track.Clear(); Vector3 s = place == 0 ? new Vector3(549f, 0.4f, 40f) : place == 1 ? (Ferry.InOrtakoy != null ? Ferry.InOrtakoy.Pier : Centre) : NomiCity.I.transform.TransformPoint(new Vector3(-120f, 1f, 760f)); string key = "parkur." + place; string[] q = SlotPrefs.GetString(key).Split(';');
            if (place == 0) for (int i = 0; i < 9; i++) track.Add(Feet(new Vector3(549f + (i % 2 == 0 ? 1f : -1f), 1f, 40f + (i < 5 ? i : 8 - i) * 45f), 4f)); else if (q.Length == 8) foreach (string x in q) { string[] v = x.Split(','); track.Add(new Vector3(OnlineFun.N0(v[0]), OnlineFun.N0(v[1]), OnlineFun.N0(v[2]))); }
            else { Vector3 at; float yaw; if (!StreetSpot.Find(s, 0f, 90f, false, out at, out yaw)) { if (!StreetSpot.Find(Centre, 10f, 160f, false, out at, out yaw)) return; } track.Add(at); for (int i = 1; i < 8; i++) { Vector3 p; bool ok = false; for (int k = 0; k < 5 && !ok; k++) if (StreetSpot.Find(track[i - 1], 34f, 75f, false, out p, out yaw)) { ok = true; foreach (Vector3 o in track) if ((o - p).magnitude < 26f) ok = false; if (ok || k == 4) { track.Add(p); ok = true; } } if (!ok) break; } if (track.Count < 5) { track.Clear(); return; } while (track.Count < 8) track.Add(track[track.Count - 2]); string all = ""; foreach (Vector3 v in track) all += (all.Length > 0 ? ";" : "") + OnlineFun.F(v.x) + "," + OnlineFun.F(v.y) + "," + OnlineFun.F(v.z); SlotPrefs.SetString(key, all); }
            for (int i = 0; i < track.Count; i++) { Transform m = Group("Parkur" + i, track[i], 0f); MeshFactory.Cylinder(m, "Direk", new Vector3(1.2f, 0.6f, 0f), 0.05f, 1.2f, Paint(1f, 0.55f, 0.1f), 8); MeshFactory.Sphere(m, "Isik", new Vector3(1.2f, 1.25f, 0f), Vector3.one * 0.18f, MaterialLibrary.Neon(C(1f, 0.6f, 0.15f), "parkur")); } Vector3 a = track[0]; Listed("Koşu parkuru", a); Add(a, 2.4f, () => playing ? null : "[E]  Koşu parkuru" + (SlotPrefs.HasKey("kosu." + place) ? "  ·  rekorun " + Clock7(SlotPrefs.GetFloat("kosu." + place)) + ", gölgesi seninle koşar" : ""), () => Play(RunTrack()));
        }
        IEnumerator RunTrack()
        {
            int c = 1; float t = -3f, rec = 0f; StringBuilder path = new StringBuilder(); List<Vector3> old = new List<Vector3>(); foreach (string s in SlotPrefs.GetString("golge." + place).Split(';')) { string[] v = s.Split(','); if (v.Length == 3) old.Add(new Vector3(OnlineFun.N0(v[0]), OnlineFun.N0(v[1]), OnlineFun.N0(v[2]))); }
            if (old.Count > 4) { Man g = Person(old[0], 0f); g.r.SetShirt(C(0.35f, 0.85f, 1f)); g.r.SetPants(C(0.35f, 0.85f, 1f)); foreach (Renderer r in g.t.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sharedMaterial = MaterialLibrary.Glass("golge", new Color(0.4f, 0.85f, 1f, 0.35f)); } ghost7 = g.t; foreach (Collider x in g.t.GetComponentsInChildren<Collider>()) Destroy(x); ghostMan = g; }
            GameObject beam = MeshFactory.Beacon(null, "ParkurHedef", UITheme.Amber, 1.4f, 5f); beam.transform.position = track[1]; Waypoint.Set(track[1]); int shown7 = 9; bool ok = false; Vector3 from = track[0];
            while (true)
            {
                yield return null; if (G.IsModalOpen) continue; t += Time.deltaTime; if (t < 0f) { int n = Mathf.CeilToInt(-t); if (n != shown7) { shown7 = n; Sound(Sfx.Hover, 0.8f); } Mini.Show("KOŞU PARKURU", "Hazır ol...", n.ToString()); if ((Me - from).magnitude > 3f) t = Mathf.Min(t, -1f); continue; } if (Pl.CurrentVehicle != null || G.Phase != GamePhase.Playing || InteriorManager.I.Inside || t > 400f) break;
                Vector3 d = track[c] - Me; d.y = 0f; Mini.Show("KOŞU PARKURU", d.magnitude > 200f ? "Parkurdan çok uzaklaştın" : "Direklere sırayla koş", c + "/" + (track.Count - 1) + "   ·   " + Clock7(t)); if (d.magnitude > 260f) break; rec -= Time.deltaTime; if (rec <= 0f && path.Length < 14000) { rec = 0.4f; Vector3 p = Me; path.Append(path.Length > 0 ? ";" : "").Append(p.x.ToString("0.0", CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("0.0", CultureInfo.InvariantCulture)).Append(',').Append(p.z.ToString("0.0", CultureInfo.InvariantCulture)); }
                if (ghost7 != null) { float k = t / 0.4f; int i = Mathf.Min((int)k, old.Count - 1), j = Mathf.Min(i + 1, old.Count - 1); Vector3 p = Vector3.Lerp(old[i], old[j], k - (int)k), f = old[j] - old[i]; f.y = 0f; ghost7.position = p; if (f.sqrMagnitude > 0.01f) ghost7.rotation = Quaternion.Slerp(ghost7.rotation, Quaternion.LookRotation(f), Time.deltaTime * 8f); ghostMan.r.anim.SetMove(f.magnitude > 0.4f ? 1f : 0f, true); }
                if (d.magnitude < 3f || Mini.Qa) { if (Mini.Qa) Pl.Teleport(track[c], 0f); c++; Sound(Sfx.Pickup, 0.6f); if (c >= track.Count) { ok = true; break; } beam.transform.position = track[c]; Waypoint.Set(track[c]); if (Mini.Qa) yield return new WaitForSeconds(0.5f); }
            }
            Destroy(beam); Waypoint.Clear(); if (ghost7 != null) Destroy(ghost7.gameObject); ghost7 = null; Mini.Hide(); if (!ok) { G.Notify("Koşu yarıda kaldı.", UITheme.Muted); yield break; } bool best = Best("kosu." + place, t, true); if (best) SlotPrefs.SetString("golge." + place, path.ToString()); Tell("kosu", t); Pay(best ? 120 : 30, 40, "Parkur bitti: " + Clock7(t) + (best ? "  ·  YENİ REKOR, gölgen kaydedildi" : ""));
        }
        Man ghostMan;

        // ------------------------------------------------------------------ 90 cleaning windows on a hanging platform
        void Scaffold()
        {
            Vector3 c = Centre; RaycastHit h, g; for (int i = 0; i < 220; i++)
            {
                float a = i * 2.39996f, r = 14f + i * 1.1f; Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); if (!Physics.Raycast(p + Vector3.up * 70f, Vector3.down, out g, 110f, GroundMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(g.point.y - c.y) > 6f || g.normal.y < 0.97f) continue; p = g.point;
                foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    if (!Physics.Raycast(p + Vector3.up * 4f, d, out h, 7f, GroundMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.05f || h.distance < 1.6f) continue; Vector3 n = h.normal, side = Vector3.Cross(Vector3.up, n); bool ok = true; foreach (float y in new[] { 8f, 13f, 18f }) foreach (float x in new[] { -2f, 2f }) { RaycastHit k; if (!Physics.Raycast(h.point + n * 2.2f + side * x + Vector3.up * (y - 4f), -n, out k, 3.4f, GroundMask, QueryTriggerInteraction.Ignore) || Vector3.Dot(k.normal, n) < 0.9f) ok = false; }
                    Vector3 foot = Feet(h.point + n * 1.15f, 2f); if (!ok || Mathf.Abs(foot.y - p.y) > 0.4f || Physics.CheckBox(foot + Vector3.up * 9f, new Vector3(1.6f, 8f, 0.45f), Quaternion.LookRotation(n), GroundMask, QueryTriggerInteraction.Ignore)) continue;
                    Transform t = Group("AsmaIskele", foot, Quaternion.LookRotation(n).eulerAngles.y); culls.Add(new KeyValuePair<Transform, float>(t, 150f)); cradle = new GameObject("Sepet").transform; cradle.SetParent(t, false); Material yel = Paint(0.98f, 0.75f, 0.1f); B(cradle, "Taban", 0f, 0.1f, 0f, 3.2f, 0.1f, 1f, MaterialLibrary.Metal, true); foreach (float z in new[] { -0.5f, 0.5f }) foreach (float y in new[] { 0.6f, 1.1f }) B(cradle, "Korkuluk", 0f, y, z, 3.2f, 0.05f, 0.05f, yel); foreach (float x in new[] { -1.55f, 1.55f }) { B(cradle, "Yan", x, 0.6f, 0f, 0.05f, 1.1f, 1f, yel); B(t, "Halat", x, 10.5f, 0f, 0.03f, 21f, 0.03f, MaterialLibrary.Metal); }
                    Listed("Cam silme işi", foot); Add(t.TransformPoint(new Vector3(0f, 0.1f, 1.5f)), 2.2f, () => playing ? null : "[E]  Cam sil  ·  6 kat, kat başı $40", () => Play(Windows(t))); return;
                }
            }
            Debug.Log("[Eglence+] cam silme icin duvar yok");
        }
        Transform cradle;
        IEnumerator Windows(Transform t)
        {
            Transform s = Hold(t.TransformPoint(new Vector3(0f, 0.15f, 0f)), t.eulerAngles.y + 180f, 5.5f, 1.8f); int clean = 0, floor = 0; bool fell = false; float y = 0f; Action<float> set = v => { y = v; float w = Mathf.Sin(Time.time * 1.3f) * 0.05f; cradle.localPosition = new Vector3(w, v, 0f); if (s != null) s.position = t.TransformPoint(new Vector3(w, v + 0.15f, 0f)); };
            for (floor = 1; floor <= 6 && Holding && !fell; floor++)
            {
                float to = floor * 2.9f - 1.2f; Mini.Show("KAT " + floor + " / 6", "Yukarı çıkıyorsun...", clean + " cam"); while (y < to && Holding) { set(Mathf.MoveTowards(y, to, Time.deltaTime * 1.5f)); Pl.RidePrompt = "Yükseliyor..."; yield return null; }
                for (int k = 0; k < 2 && Holding && !fell; k++)
                {
                    IEnumerator bar = Mini.Bar("KAT " + floor + "  ·  CAM " + (k + 1), "Çekçeği tam kenarda durdur", 0.75f + floor * 0.09f, 0.26f - floor * 0.015f, clean + " cam"); while (bar.MoveNext()) { set(y); yield return bar.Current; } if (Mini.Left) goto down; if (Mini.Hit >= 0f) { clean++; Sound(Sfx.Pickup, 0.4f, 1.6f); } else G.Notify("İz kaldı.", UITheme.Muted);
                    if (dice.NextDouble() < 0.16 + floor * 0.03) { float u = 0f; bool held = false; Sound(Sfx.Whiz, 0.8f, 0.5f); while (u < 1.5f && Holding) { u += Time.deltaTime; Mini.Show("RÜZGÂR!", "HEMEN [E]: TUTUN!", "!!!"); Pl.RidePrompt = "[E]  TUTUN!"; if (u > 0.15f && (GInput.GetKeyDown(KeyCode.E) || Mini.Qa)) held = true; cradle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * 11f) * 6f); set(y); yield return null; } cradle.localRotation = Quaternion.identity; if (!held) { fell = true; G.Notify("Kovayı düşürdün! Aşağıdakiler ıslandı.", UITheme.Bad); Sound(Sfx.Splash, 0.7f); } }
                }
            }
            down: while (y > 0.02f) { set(Mathf.MoveTowards(y, 0f, Time.deltaTime * 4f)); if (Holding) Pl.RidePrompt = "Aşağı iniyor..."; yield return null; } if (Holding) Release(t.TransformPoint(new Vector3(0f, 0.1f, 1.5f)), t.eulerAngles.y); Mini.Hide(); int pay = Mathf.Max(0, clean * 20 - (fell ? 30 : 0)); Pay(pay, clean * 5, clean + " cam pırıl pırıl");
        }
    }
}
