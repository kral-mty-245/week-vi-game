using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// The Bosphorus ferry between Ortaköy and Los Angeles. One ship waits at a pier in each city. $100 opens the gangway,
    /// the player walks aboard, the captain casts off, and after a while the trip ends on the other city's ship.
    /// The ship follows the classic two-deck Istanbul ferries: dark hull, white superstructure, mustard funnel,
    /// a saloon full of wooden benches, a tea counter, open decks and a wheelhouse with the captain at the wheel.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public partial class Ferry : MonoBehaviour
    {
        public const float Fare = 100f;
        public static Ferry InOrtakoy, InLosAngeles;
        static Ferry riding;
        /// <summary>The player is on a ship that has left the pier.</summary>
        public static bool Riding { get { return riding != null; } }
        /// <summary>Where a save puts a player who is out at sea: back on the pier.</summary>
        public static Vector3 PierOf(Vector3 fallback) { return riding != null ? riding.pier + Vector3.up * 0.2f : fallback; }

        public Vector3 Pier { get { return pier; } }

        enum State { Docked, Boarding, Sailing, Arrived, Stolen }
        State state = State.Docked;
        bool toLa;                 // this ship goes to Los Angeles
        Vector3 home, fwd, pier;   // berth, heading, and the spot in front of the gangway
        float t, speed;
        GameObject gate, railGate; // ticket barrier on the pier, gap in the ship's own rail (closed at sea)
        Transform[] wake = new Transform[0];
        bool busy, prompted, held;
        /// <summary>6.0: the farewell of the story moves the ship itself.</summary>
        public void StoryHold(bool on) { if (!on && held) Dock(); held = on; if (on) { state = State.Docked; Open(true); } }
        public void StoryMove(Vector3 p, Quaternion r, float k) { transform.SetPositionAndRotation(p, r); Wake(Mathf.Clamp01(k)); }
        void Wake(float k)
        {
            bool on = k > 0.05f;
            for (int i = 0; i < wake.Length; i++)
            {
                if (wake[i].gameObject.activeSelf != on) wake[i].gameObject.SetActive(on);
                if (on) wake[i].localScale = new Vector3(1f + 0.15f * Mathf.Sin(Time.time * 3f + i), 1f, k);
            }
        }
        float teaAt = -99f, talkAt, gullAt;
        string Dest { get { return toLa ? "Los Angeles" : "Ortaköy"; } }

        const float SailTime = 46f, MaxSpeed = 8.5f;
        public const float DoorZ = -13f;
        static readonly Vector3 AboardSpot = new Vector3(0f, MainY + 0.1f, DoorZ), Helm = new Vector3(0f, TopY, 10.2f), Tea = new Vector3(0f, MainY, 10.4f), PierSpot = new Vector3(8.6f, 1.5f, DoorZ);

        /// <summary>berth: centre of the moored ship on the water line. The pier lies on its right side.</summary>
        public static Ferry Create(Transform parent, Vector3 berth, float yaw, bool toLosAngeles)
        {
            GameObject g = new GameObject(toLosAngeles ? "FerryOrtakoy" : "FerryLosAngeles");
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(berth, Quaternion.Euler(0f, yaw, 0f));
            Ferry f = g.AddComponent<Ferry>();
            f.toLa = toLosAngeles; f.home = berth; f.fwd = g.transform.forward;
            f.pier = g.transform.TransformPoint(PierSpot);
            f.BuildShip();
            f.BuildBerth(parent);
            if (toLosAngeles) InOrtakoy = f; else InLosAngeles = f;
            return f;
        }

        /// <summary>Los Angeles: a pier of its own on the big beach, north of the boat rental.</summary>
        public static void BuildLosAngeles(Transform parent)
        {
            const float Z = -20f, X0 = 703f, X1 = 752f;
            Transform p = new GameObject("FerryPier").transform; p.SetParent(parent, false);
            Mesher m = new Mesher(p);
            m.Box(MaterialLibrary.Wood, new Vector3((X0 + X1) * 0.5f, 1.4f, Z), new Vector3(X1 - X0, 0.2f, 6f), true);
            m.Ramp(MaterialLibrary.Wood, new Vector3(693.5f, 0.03f, Z), new Vector3(X0 + 0.1f, 1.5f, Z), 6f);
            for (float x = X0 + 1f; x < X1; x += 6f) for (int s = -1; s <= 1; s += 2) m.Box(MaterialLibrary.Wood, new Vector3(x, 0f, Z + s * 2.6f), new Vector3(0.35f, 2.7f, 0.35f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                float end = s > 0 ? X1 - 3.4f : X1;   // the rail is open where the gangway starts
                for (float x = X0; x <= end; x += 3.5f) m.Box(MaterialLibrary.Metal, new Vector3(x, 2.05f, Z + s * 2.9f), new Vector3(0.08f, 1.1f, 0.08f), false);
                for (int k = 0; k < 2; k++) m.Box(MaterialLibrary.Metal, new Vector3((X0 + end) * 0.5f, 2.1f + k * 0.45f, Z + s * 2.9f), new Vector3(end - X0, 0.06f, 0.06f), false);
                m.Solid(new Vector3((X0 + end) * 0.5f, 2.2f, Z + s * 2.9f), new Vector3(end - X0, 1.4f, 0.1f), Quaternion.identity);
            }
            m.Box(MaterialLibrary.Metal, new Vector3(X1, 2.5f, Z), new Vector3(0.1f, 0.06f, 5.8f), false); m.Box(MaterialLibrary.Metal, new Vector3(X1, 2.1f, Z), new Vector3(0.1f, 0.06f, 5.8f), false);
            m.Solid(new Vector3(X1, 2.2f, Z), new Vector3(0.1f, 1.4f, 5.8f), Quaternion.identity);
            m.Flush();
            MeshFactory.StreetLight(p, new Vector3(720f, 1.5f, Z - 2.6f), 270f, true); MeshFactory.StreetLight(p, new Vector3(744f, 1.5f, Z - 2.6f), 270f, true);
            MeshFactory.NeonSign(p, "FerrySign", "VAPUR İSKELESİ", new Color(0.25f, 0.85f, 1f), new Vector3(693f, 5f, Z), 6.4f, 1.1f, 90f);
            for (int s = -1; s <= 1; s += 2) MeshFactory.Cylinder(p, "SignPost", new Vector3(693f, 2.4f, Z + s * 3.3f), 0.12f, 4.8f, MaterialLibrary.Metal, 8, true);
            Create(parent, new Vector3(X1 - 1.6f - DoorZ, 0f, Z + 9.7f), 90f, false);
        }

        // ---------------------------------------------------------------- the trip
        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) return;
            PlayerController pl = g.Player;
            Vector3 lp = transform.InverseTransformPoint(pl.transform.position);
            float far = (pl.transform.position - transform.position).magnitude;
            Crowd(far);
            if (held) return;
            if (far > 140f && riding != this) { if (state != State.Docked) Dock(); return; }
            bool aboard = Mathf.Abs(lp.x) < 6f && lp.z > -26f && lp.z < 27f && lp.y > 1f && lp.y < 12f;
            float dt = Time.deltaTime;
            if (g.Phase == GamePhase.Playing && Time.time > gullAt && far < 80f)
            {
                gullAt = Time.time + Random.Range(5f, 12f);
                if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Seagull, transform.position + Vector3.up * 14f + Random.insideUnitSphere * 10f, 0.5f, Random.Range(0.9f, 1.15f));
            }
            switch (state)
            {
                case State.Boarding:
                    t += dt;
                    if (aboard && lp.x < 5f) { if (t > 2.5f) CastOff(); }
                    else if (t > 60f) { Dock(); g.Notify("Vapuru kaçırdın: bilet süresi doldu.", UITheme.Muted); }
                    break;
                case State.Sailing:
                    if (far > 60f) { Dock(); break; }   // moved away by something else (respawn, teleport)
                    t += dt;
                    speed = Mathf.MoveTowards(speed, MaxSpeed, dt * 1.1f);
                    Carry(pl, fwd * speed * dt);
                    if (!aboard && !busy) { pl.Teleport(transform.TransformPoint(AboardSpot), transform.eulerAngles.y); g.Notify("Mürettebat seni güverteye çekti.", UITheme.Cyan); }
                    if (t > SailTime && !busy) StartCoroutine(Arrive(g));
                    break;
                case State.Arrived:
                    if (!aboard && lp.x > 9f) Dock();   // walked ashore: the gangway closes
                    break;
            }
            if (state == State.Stolen) Pirate(g, pl, lp, aboard, dt);
            Wake(Mathf.Clamp01(speed / MaxSpeed));
            Prompts(g, pl, lp, aboard);
        }

        /// <summary>The ship moves and takes the player and the camera along.</summary>
        void Carry(PlayerController pl, Vector3 d)
        {
            transform.position += d;
            CharacterController cc = pl.GetComponent<CharacterController>();
            bool on = cc != null && cc.enabled;
            if (on) cc.enabled = false;
            pl.transform.position += d;
            if (on) cc.enabled = true;
            if (CameraRig.Instance != null) CameraRig.Instance.PortalShift(Matrix4x4.Translate(d));
            Physics.SyncTransforms();
        }

        void Prompts(GameManager g, PlayerController pl, Vector3 lp, bool aboard)
        {
            string p = null; bool e = GInput.GetKeyDown(KeyCode.E);
            if (g.Phase == GamePhase.Playing && g.CanControl && !g.InVehicle && !busy && !(InteriorManager.I != null && InteriorManager.I.Inside))
            {
                if (aboard && captainDead && pl.FunSeat == null && (lp - Helm).sqrMagnitude < 7f && !g.OnlineMode)
                {
                    p = "[E]  Dümene geç" + (state == State.Stolen ? "" : "  ·  vapuru kaçır"); if (e) TakeHelm(pl);
                }
                else if (aboard && !captainDead && (lp - Helm).sqrMagnitude < 4f)
                {
                    p = "[E]  Kaptanla konuş";
                    if (e && Time.time > talkAt) { talkAt = Time.time + 2f; Subtitles.Say("Kaptan", CaptainLines[Random.Range(0, CaptainLines.Length)], UITheme.Cyan); if (captain != null) { captain.Play("wave"); captain.LookAt(pl.transform.position + Vector3.up * 1.6f, 4f); } }
                }
                else if (aboard && (lp - Tea).sqrMagnitude < 5f)
                {
                    p = "[E]  Çay + simit  ·  $5";
                    if (e && Time.time - teaAt > 1f)
                    {
                        teaAt = Time.time;
                        if (g.SpendMoney(5f))
                        {
                            g.Health = Mathf.Min(100, g.Health + 15); g.Notify("İnce belli çay ve simit  ·  can +15", UITheme.Amber);
                            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f);
                            CubeAnimator c = pl.Avatar != null ? pl.Avatar.GetComponentInChildren<CubeAnimator>() : null; if (c != null) c.Play("drink_coffee");
                        }
                        else g.Notify("Paran yetmiyor", UITheme.Pink);
                    }
                }
                else if (state == State.Docked && (lp - PierSpot).sqrMagnitude < 9f)
                {
                    p = "[E]  Vapur bileti al  ·  " + Dest + "  ·  $100";
                    if (StoryMode.FerryClosed != null) { if (e) g.Notify(StoryMode.FerryClosed, UITheme.Muted); p = "Vapur  ·  " + Dest + "  ·  " + StoryMode.FerryClosed; }
                    else if (e) Pay(g, false);
                }
                else if (state == State.Arrived && aboard)
                {
                    p = "İskeleye in  ·  ya da [E]  " + Dest + (toLa ? "'a" : "'e") + " geri dön  ·  $100";
                    if (e) Pay(g, true);
                }
                else if (state == State.Boarding && !aboard && far(lp) < 20f) p = "Kapı açık: vapura yürü";
                else if (state == State.Sailing && t > 5f && t < SailTime - 3f)
                {
                    p = "[E]  Yolculuğu geç";
                    if (e) StartCoroutine(Arrive(g));
                }
            }
            if (p != null && g.Hud != null) { g.Hud.SetPrompt(p); prompted = true; }
            else if (prompted && g.Hud != null) { g.Hud.SetPrompt(""); prompted = false; }
        }
        static float far(Vector3 lp) { return (lp - PierSpot).magnitude; }

        void Pay(GameManager g, bool alreadyAboard)
        {
            if (!g.SpendMoney(Fare)) { g.Notify("Vapur bileti $100. Paran yetmiyor.", UITheme.Pink); return; }
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.7f);
            state = State.Boarding; t = 0f;
            Open(true);
            if (!alreadyAboard) g.Notify("Bilet alındı. Kapı açıldı, vapura bin.", UITheme.Good);
        }

        void Open(bool on)
        {
            if (gate != null) gate.SetActive(!on);
            if (railGate != null) railGate.SetActive(!on);
        }

        void CastOff()
        {
            state = State.Sailing; t = 0f; speed = 0f; riding = this;
            Open(false);
            if (toLa && OrtakoyMap.I != null) OrtakoyMap.I.OpenSea(true);
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Horn, transform.position + Vector3.up * 8f, 1f, 0.42f);
            Subtitles.Say("Kaptan", "Hoş geldiniz. Sıradaki iskele: " + Dest + ". İyi yolculuklar!", UITheme.Cyan, 5f);
        }

        IEnumerator Arrive(GameManager g)
        {
            busy = true;
            IntroSkip fade = IntroSkip.Show(0f);
            fade.HideButton();
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / 0.7f) { fade.Black = k; yield return null; }
            fade.Black = 1f;
            yield return null;
            PlayerController pl = g.Player;
            Vector3 lp = transform.InverseTransformPoint(pl.transform.position);
            float yaw = pl.transform.eulerAngles.y - transform.eulerAngles.y, camYaw = (CameraRig.Instance != null ? CameraRig.Instance.Yaw : 0f) - transform.eulerAngles.y;
            if (Mathf.Abs(lp.x) > 5.4f || lp.z < -24f || lp.z > 22f || lp.y < MainY - 0.2f || lp.y > 9f) lp = AboardSpot;
            bool la = toLa;
            if (la && !g.City.Built) { bool there = false; fade.Close(); ViceCityBootstrap.I.BringLosAngeles(() => there = true); while (!there) yield return null; fade = IntroSkip.Show(1f); fade.HideButton(); fade.Black = 1f; }
            if (la) OrtakoyMap.Leave(); else OrtakoyMap.Activate(false);
            Ferry o = la ? InLosAngeles : InOrtakoy;
            if (o != null)
            {
                o.Dock();
                o.state = State.Arrived; o.Open(true);
                pl.Teleport(o.transform.TransformPoint(lp + Vector3.up * 0.05f), yaw + o.transform.eulerAngles.y);
                if (CameraRig.Instance != null) CameraRig.Instance.Yaw = camYaw + o.transform.eulerAngles.y;
                g.LastSafePosition = o.pier + Vector3.up * 0.2f;
            }
            Physics.SyncTransforms();
            Debug.Log("[Ferry] arrived in " + (la ? "Los Angeles" : "Ortakoy") + " player=" + pl.transform.position + " character=" + CharacterSwitch.ActiveName);
            // this ship may belong to the map that was just switched off: the other one finishes the job
            (o != null ? o : this).StartCoroutine(Reveal(g, fade, la));
            busy = false;
            Dock();
        }

        static IEnumerator Reveal(GameManager g, IntroSkip fade, bool la)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            g.Notify((la ? "Los Angeles" : "Ortaköy") + "  ·  Vapur iskelesi", la ? UITheme.Cyan : UITheme.Amber);
            Subtitles.Say("Kaptan", (la ? "Los Angeles" : "Ortaköy") + " iskelesi. İnerken dikkat edin, iyi günler!", UITheme.Cyan, 5f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Horn, 0.5f, 0.42f);
            for (float k = 1f; k > 0f; k -= Time.unscaledDeltaTime / 0.8f) { fade.Black = k; yield return null; }
            fade.Close();
        }

        /// <summary>Back at the pier, barrier closed.</summary>
        void Dock()
        {
            Restore(); transform.position = home; speed = 0f; turn = 0f; t = 0f; state = State.Docked;
            if (riding == this) riding = null;
            Open(false);
            if (toLa && OrtakoyMap.I != null) OrtakoyMap.I.OpenSea(false);
        }

        void OnDisable() { if (state == State.Stolen) Restore(); if (riding == this) riding = null; busy = false; }

        static readonly string[] CaptainLines =
        {
            "Yirmi yıldır bu dümendeyim, denizden hiç sıkılmadım.", "Martılara simit at, ama parmağını kaptırma!", "Köprünün altından geçerken bir dilek tut derler.",
            "Hava güzel, deniz çarşaf gibi. Keyfini çıkar.", "Büfede çay taze, benden söylemesi.", "Los Angeles'ın dalgası başka, Boğaz'ın akıntısı başka."
        };

        // ---------------------------------------------------------------- QA
        /// <summary>-vcFerry=x,y,z : buys a ticket and puts the player aboard at this spot of the ship.</summary>
        public void QaBoard(Vector3 local, bool pay)
        {
            GameManager g = GameManager.I;
            g.Player.Teleport(transform.TransformPoint(local), transform.eulerAngles.y);
            float before = g.Money;
            if (pay) { Pay(g, true); t = 1f; }
            Debug.Log("[Ferry] QA board money " + before + " -> " + g.Money + " state=" + state);
        }
        public string QaInfo { get { return state + " t=" + t.ToString("0") + " pos=" + transform.position + " people=" + people.Count + " playerLocal=" + transform.InverseTransformPoint(GameManager.I.Player.transform.position); } }
    }
}
