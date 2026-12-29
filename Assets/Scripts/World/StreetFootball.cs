using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The children of the quarter play football on the blue court. Join in: first person, a friend passes, a ŞUT button comes up,
    /// the ball goes into the top corner in slow motion, then the knee slide with folded arms and everybody piles in.
    /// Pitch coordinates: x along the pitch (our goal is at -A, we attack +A), y across it.
    /// </summary>
    public class StreetFootball : MonoBehaviour
    {
        public static StreetFootball I;
        const float A = 10.1f, B = 5.5f, GoalW = 1.6f, GoalH = 2.05f, R = 0.13f;

        class Kid { public CharacterRig rig; public CubeAnimator anim; public BodyPose pose; public Vector2 p, v, want; public int team; public bool keeper; public string name; public float think; public Transform t { get { return rig.transform; } } }
        readonly List<Kid> kids = new List<Kid>();
        static readonly string[] Names = { "Yusuf", "Emir", "Kaan", "Mert", "Deniz", "Arda" };

        Transform root, ball, goalNet; Vector3 c, u, v; bool built, joined, show; int score, against, games;
        Vector2 bp, bv; float bh, bhv; Kid owner; float holdUntil, nextPass; bool mine, passing; float outAt;
        GameObject button; string banner; float bannerUntil; bool wasFirst;
        public bool Joined { get { return joined; } }

        void Awake() { I = this; }
        void Start() { foreach (string a in Environment.GetCommandLineArgs()) if (a == "-vcMac") StartCoroutine(Qa()); }

        Vector3 W(Vector2 p, float h = 0f) { return c + u * p.x + v * p.y + Vector3.up * h; }
        Vector2 L(Vector3 w) { Vector3 d = w - c; return new Vector2(Vector3.Dot(d, u), Vector3.Dot(d, v)); }
        static Vector2 Clamp(Vector2 p) { return new Vector2(Mathf.Clamp(p.x, -A + 0.4f, A - 0.4f), Mathf.Clamp(p.y, -B + 0.3f, B - 0.3f)); }

        // ------------------------------------------------------------------ setting up
        void Build()
        {
            built = true; OrtakoyMap.I.PitchFrame(out c, out u, out v);
            root = new GameObject("StreetFootball").transform; root.SetParent(transform, false);
            Material white = MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.95f)), net = MaterialLibrary.Cloth(new Color(0.82f, 0.85f, 0.86f));
            for (int s = -1; s <= 1; s += 2)
            {
                Transform g = new GameObject("Goal").transform; g.SetParent(root, false); g.position = W(new Vector2(s * A, 0f)); g.rotation = Quaternion.LookRotation(u * s);   // z = into the net
                for (int k = -1; k <= 1; k += 2) { MeshFactory.Box(g, "Post", new Vector3(k * GoalW, GoalH * 0.5f, 0f), new Vector3(0.09f, GoalH, 0.09f), white); MeshFactory.Box(g, "Stay", new Vector3(k * GoalW, 0.04f, 0.4f), new Vector3(0.05f, 0.05f, 0.8f), white); }
                MeshFactory.Box(g, "Bar", new Vector3(0f, GoalH, 0f), new Vector3(GoalW * 2f + 0.09f, 0.09f, 0.09f), white);
                Transform n = new GameObject("Net").transform; n.SetParent(g, false); if (s > 0) goalNet = n;
                for (int i = 0; i <= 16; i++) MeshFactory.Box(n, "NetV", new Vector3(-GoalW + i * GoalW * 0.125f, GoalH * 0.5f, 0.78f), new Vector3(0.012f, GoalH, 0.012f), net, false, false);
                for (int i = 0; i <= 10; i++) { MeshFactory.Box(n, "NetH", new Vector3(0f, GoalH * i / 10f, 0.78f), new Vector3(GoalW * 2f, 0.012f, 0.012f), net, false, false); for (int k = -1; k <= 1; k += 2) MeshFactory.Box(n, "NetS", new Vector3(k * GoalW, GoalH * i / 10f, 0.39f), new Vector3(0.012f, 0.012f, 0.78f), net, false, false); }
                for (int i = 0; i <= 4; i++) { for (int k = -1; k <= 1; k += 2) MeshFactory.Box(n, "NetSV", new Vector3(k * GoalW, GoalH * 0.5f, i * 0.195f), new Vector3(0.012f, GoalH, 0.012f), net, false, false); MeshFactory.Box(n, "NetT", new Vector3(0f, GoalH, i * 0.195f), new Vector3(GoalW * 2f, 0.012f, 0.012f), net, false, false); }
            }
            ball = new GameObject("Ball").transform; ball.SetParent(root, false);
            Folk.Ball(ball, Vector3.zero, Vector3.one * R * 2f, Color.white); for (int i = 0; i < 12; i++) { float y = 1f - 2f * (i + 0.5f) / 12f, r = Mathf.Sqrt(1f - y * y), a = i * 2.4f; Folk.Ball(ball, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * R * 0.8f, Vector3.one * 0.065f, new Color(0.06f, 0.06f, 0.08f), "Patch"); }
            for (int i = 0; i < 6; i++)
            {
                Kid k = new Kid { team = i < 3 ? 0 : 1, keeper = i == 2 || i == 5, name = Names[i] };
                k.rig = Folk.Child(root, 100 + i * 7, k.keeper ? (i == 2 ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.2f, 0.75f, 0.35f)) : k.team == 0 ? new Color(0.82f, 0.1f, 0.14f) : new Color(0.12f, 0.3f, 0.75f));
                k.anim = k.rig.GetComponent<CubeAnimator>(); k.pose = k.rig.gameObject.AddComponent<BodyPose>(); k.pose.rig = k.rig; kids.Add(k);
            }
            Kickoff(0);
        }

        void Kickoff(int team)
        {
            Vector2[] at = { new Vector2(-2.4f, 1.6f), new Vector2(-4.4f, -2.4f), new Vector2(-A + 0.7f, 0f), new Vector2(2.6f, -1.2f), new Vector2(4.6f, 2.2f), new Vector2(A - 0.7f, 0f) };
            for (int i = 0; i < kids.Count; i++) { kids[i].p = kids[i].want = at[i]; kids[i].v = Vector2.zero; kids[i].pose.mode = BodyPose.Mode.None; }
            bp = Vector2.zero; bv = Vector2.zero; bh = bhv = 0f; mine = passing = false; owner = kids[team * 3]; holdUntil = Time.time + 2f; nextPass = Time.time + 3f;
        }

        void Update()
        {
            GameManager g = GameManager.I; OrtakoyMap m = OrtakoyMap.I;
            bool near = g != null && g.Player != null && m != null && OrtakoyMap.GameMode && OrtakoyMap.PlayerInside && (g.Player.transform.position - m.PitchMiddle).sqrMagnitude < 95f * 95f;
            if (near && !built) Build();
            if (built && show != near) { show = near; root.gameObject.SetActive(near); }
            if (!near || !built) { if (joined) Stop(); return; }
            if (g.Phase != GamePhase.Playing) { if (joined && g.Phase == GamePhase.Dead) Stop(); return; }
            if (scene) return;
            Play(g, Time.deltaTime);
            Pose(Time.deltaTime);
        }

        // ------------------------------------------------------------------ the game itself
        void Play(GameManager g, float dt)
        {
            Vector2 me = L(g.Player.transform.position);
            if (joined)
            {
                if (Mathf.Abs(me.x) > A + 3f || Mathf.Abs(me.y) > B + 3f) { if (outAt <= 0f) outAt = Time.time + 1.5f; else if (Time.time > outAt) { Subtitles.Say("Yusuf", "Gidiyor musun abi? Yarın yine gel!", Cyan); Stop(); return; } } else outAt = 0f;
            }
            if (mine)
            {
                // the ball stays at our feet
                Vector3 f = CameraRig.Instance != null ? Quaternion.Euler(0f, CameraRig.Instance.Yaw, 0f) * Vector3.forward : g.Player.transform.forward;
                Vector2 to = L(g.Player.transform.position + f * 1.05f); Vector2 was = bp; bp = Vector2.Lerp(bp, to, 1f - Mathf.Exp(-14f * dt)); bp = Clamp(bp); bv = (bp - was) / Mathf.Max(dt, 0.001f); bh = Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 0.04f * Mathf.Clamp01(bv.magnitude / 3f);
                ShowButton(true);
                if (GInput.GetKeyDown(KeyCode.F) || GInput.GetKeyDown(KeyCode.Return) || !GInput.Mobile && GInput.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked || pressed) { pressed = false; StartCoroutine(Shot(g)); return; }
            }
            else
            {
                ShowButton(false);
                if (owner != null) { Vector2 d = owner.v.sqrMagnitude > 0.04f ? owner.v.normalized : new Vector2(owner.team == 0 ? 1f : -1f, 0f); bp = Vector2.Lerp(bp, owner.p + d * 0.5f, 1f - Mathf.Exp(-12f * dt)); bv = owner.v; bh = 0f; }
                else
                {
                    bp += bv * dt; bhv -= 12f * dt; bh = Mathf.Max(0f, bh + bhv * dt); if (bh <= 0f) { bhv = bhv < -1.4f ? -bhv * 0.5f : 0f; bv *= Mathf.Exp(-0.55f * dt); }
                    if (passing) { Vector2 to = me - bp; bv = Vector2.Lerp(bv, to.normalized * 8f, 6f * dt); if (to.magnitude < 1f) { mine = true; passing = false; Sound(0.4f); Subtitles.Say(Mate().name, Pick("Vur abi vur!", "Şut çek, boşsun!", "Haydi abi, doksana tak!"), Cyan); } }
                    else if (Mathf.Abs(bp.y) > B) { bp.y = Mathf.Sign(bp.y) * B; bv.y *= -0.6f; }
                    if (!passing && Mathf.Abs(bp.x) > A)
                    {
                        if (Mathf.Abs(bp.y) < GoalW && bh < GoalH) { Goal(bp.x > 0f ? 0 : 1); return; }
                        bp.x = Mathf.Sign(bp.x) * A; bv.x *= -0.6f;
                    }
                }
            }

            Kid nearest = null; float nd = 1e9f;
            foreach (Kid k in kids)
            {
                float d = (k.p - bp).magnitude; if (!k.keeper && d < nd && !(joined && mine && k.team == 0)) { nd = d; nearest = k; }
                if (owner == null && !mine && !passing && d < 0.75f && bh < 0.8f && Time.time > holdUntil) { owner = k; holdUntil = Time.time + 1.2f; nextPass = Time.time + (k.keeper ? 1f : UnityEngine.Random.Range(1.4f, 3f)); if (k.keeper && bv.magnitude > 5f) Cheer(k, "block"); }
            }
            foreach (Kid k in kids)
            {
                float side = k.team == 0 ? 1f : -1f; int i = kids.IndexOf(k);
                if (k.keeper) k.want = new Vector2(-side * (A - 0.6f), Mathf.Clamp(bp.y * 0.45f, -1.1f, 1.1f));
                else if (k == owner) { if (Time.time > k.think) { k.think = Time.time + 0.7f; k.want = new Vector2(side * (A - 2.2f), UnityEngine.Random.Range(-3f, 3f)); } }
                else if (k == nearest && (owner == null || owner.team != k.team) && !passing && !(mine && k.team == 0)) k.want = mine ? Vector2.Lerp(bp, new Vector2(side * -A, 0f), 0.22f) : bp;
                else if (Time.time > k.think) { k.think = Time.time + UnityEngine.Random.Range(0.8f, 1.6f); k.want = new Vector2(Mathf.Clamp(bp.x + side * UnityEngine.Random.Range(-1f, 4f), -A + 2f, A - 2f), (i % 3 == 0 ? 1f : -1f) * UnityEngine.Random.Range(1f, 4f)); }
                Vector2 go = Clamp(k.want) - k.p; float sp = k == nearest ? 3.7f : k == owner ? 3f : 2.6f; if (go.magnitude < 0.25f) sp = 0f;
                foreach (Kid o in kids) if (o != k && (o.p - k.p).sqrMagnitude < 0.7f) go += (k.p - o.p).normalized * 0.8f;
                if (joined && (me - k.p).sqrMagnitude < 0.9f) go += (k.p - me).normalized * 1.5f;
                k.v = Vector2.MoveTowards(k.v, go.sqrMagnitude > 0.001f ? go.normalized * sp : Vector2.zero, 12f * dt); k.p = Clamp(k.p + k.v * dt);
            }

            if (owner == null) return;
            // tackle
            foreach (Kid k in kids) if (k.team != owner.team && !k.keeper && Time.time > holdUntil && (k.p - owner.p).magnitude < 0.8f && UnityEngine.Random.value < 1.6f * dt && !(joined && owner.team == 0)) { owner = k; holdUntil = Time.time + 1.5f; nextPass = Time.time + 2f; return; }
            if (joined && owner.team == 1 && (me - owner.p).magnitude < 1.1f && Time.time > holdUntil) { owner = null; mine = true; Subtitles.Say("Mert", "Abi kaptı topu! Yuh!", Cyan); return; }
            if (Time.time < nextPass) return;
            Vector2 goal = new Vector2(owner.team == 0 ? A + 0.5f : -A - 0.5f, UnityEngine.Random.Range(-1.9f, 1.9f));
            if (joined && owner.team == 0) { Kick(owner, me, 7.5f, 1.2f); passing = true; Subtitles.Say(Mate().name, Pick("Abi al, sende!", "Pas geliyor abi!", "Koş abi koş!"), Cyan); return; }
            if ((goal - owner.p).magnitude < 7f) { Kick(owner, goal, 10f, UnityEngine.Random.Range(0.5f, 3.6f)); return; }
            Kid to2 = null; foreach (Kid k in kids) if (k != owner && k.team == owner.team && !k.keeper) to2 = k;
            if (to2 != null) Kick(owner, to2.p + to2.v * 0.5f, 7f, 1f); nextPass = Time.time + 2.5f;
        }

        void Kick(Kid k, Vector2 to, float speed, float lift)
        {
            k.anim.Play("kick_front", 1.4f); owner = null; bv = (to - bp).normalized * speed; bhv = lift; bh = 0.02f; holdUntil = Time.time + 0.35f; Sound(0.5f);
        }
        void Sound(float vol) { if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Impact, W(bp), vol * 0.6f); }
        static string Pick(params string[] s) { return s[UnityEngine.Random.Range(0, s.Length)]; }
        static readonly Color Cyan = new Color(0.6f, 0.9f, 1f);
        Kid Mate() { return kids[(kids[0].p - bp).sqrMagnitude < (kids[1].p - bp).sqrMagnitude ? 0 : 1]; }
        void Cheer(Kid k, string clip) { k.anim.Play(clip); }

        void Goal(int team)
        {
            if (joined) { if (team == 0) score++; else against++; Banner(team == 0 ? "GOOOL!" : "Gol yedik", 2f); }
            foreach (Kid k in kids) if (k.team == team) Cheer(k, "cheer"); else Cheer(k, "facepalm");
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Success, W(bp), 0.35f);
            Kickoff(1 - team);
        }

        void Pose(float dt)
        {
            ball.position = W(bp, R + bh); Vector3 w = u * bv.x + v * bv.y; if (w.sqrMagnitude > 0.01f) ball.Rotate(Vector3.Cross(Vector3.up, w.normalized), w.magnitude * dt / R * Mathf.Rad2Deg, Space.World);
            foreach (Kid k in kids)
            {
                k.t.position = W(k.p); Vector3 f = u * k.v.x + v * k.v.y; if (k.v.sqrMagnitude < 0.1f) f = W(bp) - k.t.position; f.y = 0f;
                if (f.sqrMagnitude > 0.01f) k.t.rotation = Quaternion.Slerp(k.t.rotation, Quaternion.LookRotation(f), 9f * dt);
                k.rig.anim.SetMove(k.v.magnitude * 1.25f, true);
            }
        }

        // ------------------------------------------------------------------ joining, leaving
        public string Tick(Vector3 p)
        {
            if (!built || !show) return null;
            if (scene) return "";
            bool e = GInput.GetKeyDown(KeyCode.E) && !GameManager.I.IsModalOpen && !ReplyPrompt.Open;
            if (joined) { if (e) { Subtitles.Say("Emir", "Güle güle abi, süper oynadık!", Cyan); Leave(); return null; } return mine ? "Kaleye bak, şut çek!     [E]  Maçtan çık" : "Koş, arkadaşın pas atacak  ·  " + score + " - " + against + "     [E]  Maçtan çık"; }
            Vector2 l = L(p); if (Mathf.Abs(l.x) > A + 1.6f || Mathf.Abs(l.y) > B + 3.2f || GameManager.I.Wanted > 0) return null;
            if (e) { Join(); return null; }
            return "[E]  Çocuklarla top oyna";
        }

        void Join()
        {
            GameManager g = GameManager.I; joined = true; score = against = 0; outAt = 0f; games++;
            CameraRig cam = CameraRig.Instance; wasFirst = cam != null && cam.FirstPerson;
            g.Player.TeleportTo(W(new Vector2(-0.5f, 0.6f), 0.1f), Quaternion.LookRotation(u).eulerAngles.y);
            First(true); if (cam != null) { cam.Yaw = Quaternion.LookRotation(u).eulerAngles.y; cam.Pitch = 8f; }
            if (g.Player.Combat != null) { g.Player.Combat.SetVisible(false); g.Player.Combat.enabled = false; }
            Kickoff(0); nextPass = Time.time + 2.8f; Subtitles.Say("Yusuf", "Abi gel, bizim takımdasın! Karşı kaleye atıyoruz.", Cyan); Banner("MAÇ BAŞLADI", 1.6f);
        }
        void First(bool on) { CameraRig cam = CameraRig.Instance; if (cam != null) cam.FirstPerson = on; if (GameManager.I.Player.Avatar != null) GameManager.I.Player.Avatar.SetFirstPerson(on); }

        void Stop()
        {
            StopAllCoroutines(); scene = false; joined = false; ShowButton(false); if (slow) { slow = false; if (Time.timeScale > 0.01f) Time.timeScale = 1f; }
            GameManager g = GameManager.I; if (g == null || g.Player == null) return;
            BodyPose b = g.Player.Avatar != null ? g.Player.Avatar.GetComponent<BodyPose>() : null; if (b != null) Destroy(b);
            if (g.Player.Combat != null) { g.Player.Combat.enabled = true; g.Player.Combat.SetVisible(true); }
            if (g.Player.Scripted) g.Player.SetScripted(false);
            CameraRig cam = CameraRig.Instance; if (cam != null && cam.Cinematic) { cam.SetCinematic(false); cam.SetTarget(g.Player.transform, false); cam.SnapBehind(); }
            First(wasFirst); if (built) Kickoff(0);
        }
        void Leave()
        {
            Stop(); GameManager g = GameManager.I;
            Vector2 p = L(g.Player.transform.position); g.Player.Teleport(W(new Vector2(0f, p.y >= 0f ? B + 2.6f : -B - 2.6f), 0.4f), Quaternion.LookRotation(p.y >= 0f ? v : -v).eulerAngles.y);
            foreach (Kid k in kids) Cheer(k, "wave");
        }

        // ------------------------------------------------------------------ the button
        bool pressed;
        void ShowButton(bool on)
        {
            if (on && button == null)
            {
                Button b = UIFactory.Button(GameManager.I.UI.ScreenCanvas.transform, "Shoot", GInput.Mobile ? "ŞUT!" : "ŞUT!   [F]", () => pressed = true, UITheme.Good, 34); button = b.gameObject; UIFactory.ButtonText(b).alignment = TextAnchor.MiddleCenter;
                RectTransform r = b.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(GInput.Mobile ? 0.72f : 0.5f, 0.26f); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(300f, 96f);
            }
            if (button != null && button.activeSelf != on) button.SetActive(on); if (!on) pressed = false;
            if (on) button.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.05f);
        }
        Text bigText;
        void Banner(string s, float secs)
        {
            banner = s; bannerUntil = Time.unscaledTime + secs;
            if (bigText == null)
            {
                bigText = UIFactory.Label(GameManager.I.UI.ScreenCanvas.transform, "GoalText", s, 120, new Color(1f, 0.82f, 0.15f), TextAnchor.MiddleCenter, UITheme.Display); bigText.raycastTarget = false; bigText.horizontalOverflow = HorizontalWrapMode.Overflow; bigText.verticalOverflow = VerticalWrapMode.Overflow;
                RectTransform r = bigText.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.8f); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(1200f, 200f); bigText.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4f, -4f);
            }
            bigText.text = s; bigText.gameObject.SetActive(true);
        }
        void LateUpdate()
        {
            if (bigText == null || !bigText.gameObject.activeSelf) return;
            float k = Mathf.Clamp01((bannerUntil - Time.unscaledTime) * 3f); bigText.color = new Color(1f, 0.82f, 0.15f, k); bigText.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 9f) * 0.03f); if (k <= 0f) bigText.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ the shot, the goal, the celebration
        bool scene, slow;
        IEnumerator Shot(GameManager g)
        {
            scene = true; mine = false; ShowButton(false); if (g.Hud != null) g.Hud.SetPrompt("");
            PlayerController pl = g.Player; CharacterRig me = pl.Avatar; CubeAnimator an = me.GetComponent<CubeAnimator>(); CameraRig rig = CameraRig.Instance; Transform cam = Camera.main.transform;
            BodyPose pose = me.GetComponent<BodyPose>(); if (pose == null) pose = me.gameObject.AddComponent<BodyPose>(); pose.rig = me; pose.mode = BodyPose.Mode.None;
            pl.SetScripted(true); First(false); if (rig != null) rig.SetCinematic(true);
            Vector2 from = Clamp(L(pl.transform.position)); if (from.x > A - 3.2f) from.x = A - 3.2f;
            float corner = from.y >= 0f ? -1f : 1f;                                    // the far top corner
            Vector2 aim = new Vector2(A + 0.62f, corner * (GoalW - 0.3f)); Vector3 dir = W(aim) - W(from); dir.y = 0f; dir.Normalize(); Vector3 right = Vector3.Cross(Vector3.up, dir);
            pl.transform.SetPositionAndRotation(W(from), Quaternion.LookRotation(dir)); Vector3 b0 = W(from, R) + dir * 0.85f + right * 0.12f; ball.position = b0; me.anim.SetMove(0f, true);
            foreach (Kid k in kids) { k.v = Vector2.zero; k.rig.anim.SetMove(0f, true); if (k != kids[5] && (k.p - from).magnitude < 2f) k.p = Clamp(k.p + (k.p - from).normalized * 1.6f); k.t.position = W(k.p); k.t.rotation = Quaternion.LookRotation(Flat(ball.position - k.t.position)); }
            Kid gk = kids[5]; gk.p = new Vector2(A - 0.45f, -corner * 0.1f); gk.t.position = W(gk.p); gk.t.rotation = Quaternion.LookRotation(-u);

            slow = true; Time.timeScale = 0.35f;
            pose.mode = BodyPose.Mode.Kick;
            for (float t = 0f; t < 0.62f; t += Time.deltaTime)                        // back swing, low camera beside the ball
            {
                pose.time = t; Vector3 side = b0 + right * 2.1f + dir * 0.9f + Vector3.up * 0.55f; cam.position = side + dir * t * 0.6f; cam.LookAt(W(from, 0.75f) + dir * 0.45f);
                if (t >= 0.3f && t - Time.deltaTime < 0.3f) { Sound(1.6f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Whiz, 0.6f); }
                if (t >= 0.3f) ball.position = b0 + dir * (t - 0.3f) * 11f + Vector3.up * (t - 0.3f) * 3.2f;
                yield return null;
            }
            Time.timeScale = 0.28f; Vector3 s0 = ball.position, s1 = W(aim, GoalH - 0.26f), mid = (s0 + s1) * 0.5f + Vector3.up * 0.75f - v * corner * 1.3f; float dur = Mathf.Max(0.5f, (s1 - s0).magnitude / 13f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)                     // behind the ball, all the way into the corner
            {
                Vector3 q = Vector3.Lerp(Vector3.Lerp(s0, mid, t), Vector3.Lerp(mid, s1, t), t), vel = Vector3.Lerp(mid - s0, s1 - mid, t).normalized; ball.position = q; ball.Rotate(Vector3.up, 1100f * Time.deltaTime, Space.World);
                cam.position = Vector3.Lerp(cam.position, q - vel * 1.7f + Vector3.up * 0.35f, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime)); cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(q + vel * 1.2f - cam.position), 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
                pose.time = 0.62f + t * 0.4f;
                if (t > 0.35f) { float d = Mathf.Clamp01((t - 0.35f) / 0.6f); gk.pose.mode = BodyPose.Mode.Dive; gk.t.position = W(gk.p) + v * corner * d * 0.85f + Vector3.up * Mathf.Sin(d * 2.2f) * 0.5f; gk.t.rotation = Quaternion.LookRotation(-u) * Quaternion.Euler(0f, 0f, corner * 62f * d * (Vector3.Dot(Vector3.Cross(Vector3.up, -u), v) > 0f ? -1f : 1f)); }
                yield return null;
            }
            score++; Banner("GOOOOL!", 3f); if (AudioManager.I != null) { AudioManager.I.PlaySfx2D(Sfx.Success, 1f); AudioManager.I.PlaySfx2D(Sfx.MetalPing, 0.4f); }
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { goalNet.localPosition = Vector3.forward * Mathf.Sin(t / 0.4f * Mathf.PI) * 0.28f; ball.position = s1 + u * Mathf.Sin(t / 0.4f * Mathf.PI * 0.5f) * 0.25f + Vector3.down * t * t * 4f; gk.t.position += Vector3.down * Time.deltaTime * 0.9f; yield return null; }
            goalNet.localPosition = Vector3.zero; slow = false; Time.timeScale = 1f;
            Subtitles.Say("Yusuf", "Doksana taktı! Abi naptın sen ya!", Cyan); foreach (Kid k in kids) if (k.team == 0) Cheer(k, "cheer"); else if (k != gk) Cheer(k, "facepalm");

            // run to the side, then down on the knees, arms folded
            pose.mode = BodyPose.Mode.None; Vector2 run1 = new Vector2(Mathf.Min(A - 3.4f, from.x + 1f), -corner * (B - 1.6f)), slideEnd = new Vector2(run1.x - 5.2f, run1.y * 0.75f); Vector2 at = from; float face = 0f;
            Vector2 start = new Vector2(Mathf.Max(from.x, 4.6f), run1.y * 0.2f); at = start; Vector3 sd = (W(slideEnd) - W(run1)).normalized; float fall = ball.position.y;
            Vector2 sdir = (slideEnd - run1).normalized; for (int i = 0; i < 5; i++) { kids[i].p = i < 3 ? Clamp(start - sdir * 2.4f + new Vector2(0f, (i - 1) * 1.5f)) : new Vector2(A - 3f, i == 3 ? 2.5f : -2.5f); kids[i].t.position = W(kids[i].p); }
            Vector2[] path = { run1, run1 + (slideEnd - run1).normalized * 1.2f };
            foreach (Vector2 q in path) while ((q - at).magnitude > 0.1f)
            {
                Vector2 d = (q - at).normalized; at = Vector2.MoveTowards(at, q, 6f * Time.deltaTime); Vector3 w = u * d.x + v * d.y; pl.transform.position = W(at); pl.transform.rotation = Quaternion.Slerp(pl.transform.rotation, Quaternion.LookRotation(w), 12f * Time.deltaTime); me.anim.SetMove(6f, true);
                cam.position = W(at) + sd * 3.4f + Vector3.up * 1.3f + Vector3.Cross(Vector3.up, sd) * 0.8f; cam.LookAt(W(at, 1.15f)); fall = Mathf.Max(c.y + R, fall - 3f * Time.deltaTime); ball.position = new Vector3(ball.position.x, fall, ball.position.z); Follow(at, sdir, 2f, Time.deltaTime, 5.4f); yield return null;
            }
            pose.mode = BodyPose.Mode.KneeSlide; pose.time = 0f; me.anim.SetMove(0f, true); float speed = 5.6f; pl.transform.rotation = Quaternion.LookRotation(sd); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.FootstepSand, 1f);
            Vector3 camAt = cam.position;
            for (float t = 0f; t < 4.4f; t += Time.deltaTime)
            {
                speed = Mathf.Max(0f, speed - 4.1f * Time.deltaTime); at = Clamp(at + sdir * speed * Time.deltaTime); pl.transform.position = W(at); pose.time = t;
                float a = Mathf.Lerp(0f, 40f, Mathf.SmoothStep(0f, 1f, (t - 1f) / 3f)); Vector3 o = Quaternion.Euler(0f, a, 0f) * sd; camAt = Vector3.Lerp(camAt, W(at) + o * Mathf.Lerp(2.5f, 3.6f, t / 4f) + Vector3.up * Mathf.Lerp(0.7f, 1.35f, t / 4f), 1f - Mathf.Exp(-6f * Time.deltaTime)); cam.position = camAt; cam.LookAt(W(at, 0.85f));
                Follow(at, sdir, 1.25f, Time.deltaTime, 5.6f);
                if (t > 1.6f) for (int i = 0; i < 3; i++) { kids[i].t.position += Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 7f + i * 1.3f)) * 0.28f; if (!kids[i].anim.Busy) Cheer(kids[i], i == 1 ? "clap" : "cheer"); }
                if (t > 2f && t - Time.deltaTime <= 2f) Subtitles.Say("Emir", "Abi sen Mbappé misin! Bu ne gol!", Cyan);
                yield return null;
            }
            pose.mode = BodyPose.Mode.None; face = Quaternion.LookRotation(u).eulerAngles.y;
            pl.TeleportTo(W(new Vector2(-0.5f, 0.6f), 0.1f), face); pl.SetScripted(false); if (rig != null) { rig.SetCinematic(false); rig.SetTarget(pl.transform, false); rig.Yaw = face; rig.Pitch = 8f; }
            First(true); Kickoff(0); scene = false; nextPass = Time.time + 3f;
            ReplyPrompt.Offer(root, "Devam edelim", "Maçtan çık", null, i => { if (i == 1 && joined) { Subtitles.Say("Emir", "Güle güle abi, yarın yine gel!", Cyan); Leave(); } }, 7f);
        }
        static Vector3 Flat(Vector3 d) { d.y = 0f; return d.sqrMagnitude < 0.001f ? Vector3.forward : d; }

        /// <summary>Our team-mates come running and stand around the scorer, facing him.</summary>
        void Follow(Vector2 at, Vector2 front, float ring, float dt, float sp)
        {
            for (int i = 0; i < 6; i++)
            {
                Kid k = kids[i];
                if (i == 5) { k.rig.anim.SetMove(0f, true); continue; }
                // mates around the player but never before the camera; the others trudge back to their half
                float a = Mathf.Atan2(front.y, front.x) + (115f + i * 65f) * Mathf.Deg2Rad; Vector2 q = i < 3 ? at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i == 1 ? ring + 0.15f : ring) : new Vector2(A - 1.6f, i == 3 ? 2.5f : -2.5f), d = q - k.p;
                float s = d.magnitude > 0.15f ? (i < 3 ? sp : 1.6f) : 0f; k.p = Vector2.MoveTowards(k.p, q, s * dt); k.t.position = W(k.p); Vector3 f = s > 0f ? u * d.x + v * d.y : W(at) - k.t.position; k.t.rotation = Quaternion.Slerp(k.t.rotation, Quaternion.LookRotation(Flat(f)), 9f * dt); k.rig.anim.SetMove(s, true);
            }
        }

        IEnumerator Qa()
        {
            GameManager g; while ((g = GameManager.I) == null || g.Player == null || g.Phase != GamePhase.Playing || OrtakoyMap.I == null || !OrtakoyMap.PlayerInside) yield return null;
            yield return new WaitForSeconds(3f); g.Player.Teleport(OrtakoyMap.I.PitchMiddle + Vector3.up * 0.4f + Vector3.right * 9f, 270f); yield return new WaitForSeconds(5f); Debug.Log("[QA mac] built=" + built + " kids=" + kids.Count); Join();
            float t = Time.time + 15f; while (!mine && Time.time < t) yield return null; Debug.Log("[QA mac] ball mine=" + mine + " at " + L(g.Player.transform.position)); yield return new WaitForSeconds(1f); pressed = true;
            while (!scene) { pressed = true; yield return null; } while (scene) yield return null; Debug.Log("[QA mac] score=" + score + " scale=" + Time.timeScale + " scripted=" + g.Player.Scripted); yield return new WaitForSecondsRealtime(2f); ReplyPrompt.QaPick(1); yield return new WaitForSecondsRealtime(1f); Debug.Log("[QA mac] left joined=" + joined + " combat=" + g.Player.Combat.enabled);
        }
    }

    /// <summary>Poses that no clip has, written over the animation: the shot, the knee slide with folded arms, the goalkeeper's dive.</summary>
    [DefaultExecutionOrder(650)]
    public class BodyPose : MonoBehaviour
    {
        public enum Mode { None, Kick, KneeSlide, Dive }
        public Mode mode; public float time; public CharacterRig rig;
        static Quaternion E(float x, float y = 0f, float z = 0f) { return Quaternion.Euler(x, y, z); }
        static float K(float t, params float[] k) { for (int i = 2; i < k.Length; i += 2) if (t < k[i]) return Mathf.SmoothStep(k[i - 1], k[i + 1], (t - k[i - 2]) / (k[i] - k[i - 2])); return k[k.Length - 1]; }

        void LateUpdate()
        {
            if (rig == null || mode == Mode.None) return; Write(); if (rig.human != null) { rig.human.Raw = Time.time + 0.15f; rig.human.Pose(rig.Cube); }
        }
        void Write()
        {
            if (mode == Mode.Kick)
            {
                float t = time;
                rig.legR.localRotation = E(K(t, 0f, 0f, 0.2f, 48f, 0.3f, -30f, 0.48f, -88f, 1f, -20f)); rig.kneeR.localRotation = E(K(t, 0f, 5f, 0.2f, 95f, 0.3f, 30f, 0.4f, 4f, 1f, 20f));
                rig.legL.localRotation = E(K(t, 0f, 0f, 0.25f, -14f, 0.6f, 8f, 1f, 0f)); rig.kneeL.localRotation = E(K(t, 0f, 0f, 0.25f, 22f, 0.6f, 6f, 1f, 0f));
                rig.torso.localRotation = E(K(t, 0f, 0f, 0.2f, -8f, 0.45f, 20f, 1f, 4f), K(t, 0f, 0f, 0.2f, 26f, 0.45f, -24f, 1f, 0f));
                rig.armL.localRotation = E(K(t, 0f, 0f, 0.2f, -70f, 0.45f, 35f, 1f, 0f), 0f, -38f); rig.armR.localRotation = E(K(t, 0f, 0f, 0.2f, 45f, 0.45f, -40f, 1f, 0f), 0f, 30f); rig.elbowL.localRotation = rig.elbowR.localRotation = E(-25f);
            }
            else if (mode == Mode.KneeSlide)
            {
                float k = Mathf.SmoothStep(0f, 1f, time / 0.3f), lean = Mathf.Lerp(-30f, -8f, Mathf.SmoothStep(0f, 1f, (time - 0.5f) / 1.4f)), up = Mathf.SmoothStep(0f, 1f, (time - 0.15f) / 0.3f);
                rig.hips.localPosition = Vector3.Lerp(rig.hips.localPosition, new Vector3(0f, 0.6f, 0f), k); rig.hips.localRotation = E(lean * 0.6f * k);
                rig.legL.localRotation = E(-lean * 0.6f * k - 6f * k, 0f, -9f * k); rig.legR.localRotation = E(-lean * 0.6f * k - 6f * k, 0f, 9f * k); rig.kneeL.localRotation = rig.kneeR.localRotation = E(96f * k);
                rig.torso.localRotation = E(lean * 0.4f * k); rig.head.localRotation = E(8f, Mathf.Sin(time * 1.4f) * 7f, 0f);
                // arms folded high on the chest, hands under the armpits
                rig.armL.localRotation = Quaternion.Slerp(E(-20f, 0f, -70f), E(-52f, 22f, -14f), up); rig.armR.localRotation = Quaternion.Slerp(E(-20f, 0f, 70f), E(-40f, -22f, 14f), up);
                rig.elbowL.localRotation = Quaternion.Slerp(Quaternion.identity, E(-58f, 0f, 78f), up); rig.elbowR.localRotation = Quaternion.Slerp(Quaternion.identity, E(-58f, 0f, -78f), up);
            }
            else
            {
                rig.armL.localRotation = E(-168f, 0f, -8f); rig.armR.localRotation = E(-168f, 0f, 8f); rig.elbowL.localRotation = rig.elbowR.localRotation = Quaternion.identity;
                rig.legL.localRotation = E(-28f); rig.kneeL.localRotation = E(50f); rig.legR.localRotation = E(12f); rig.kneeR.localRotation = E(18f);
            }
        }
    }
}
