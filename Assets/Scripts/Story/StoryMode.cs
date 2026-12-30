using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Thrown inside a mission: the mission fails with this reason.</summary>
    public class StoryFail : Exception { public StoryFail(string m) : base(m) { } }

    public class StoryStep
    {
        public Func<IEnumerator> run;
        public Action place;      // a checkpoint: puts everybody where this step begins (used when it is started again)
        public StoryStep(Func<IEnumerator> r, Action p = null) { run = r; place = p; }
    }

    public class StoryMission
    {
        public string id, title, brief, after;   // after: the main mission that must be finished first (side missions)
        public string kind = "ANA";              // ANA, NORMAL or YAN
        public int who = -1;                     // played as 0 Kaan, 1 NOMI, -1 whoever is active
        public int city = 1;                     // 1 Los Angeles, 2 Ortaköy
        public float money; public int xp = 400;
        public Func<Vector3> at;                 // where it starts
        public List<StoryStep> steps = new List<StoryStep>();
        public StoryMission Add(Func<IEnumerator> r, Action p = null) { steps.Add(new StoryStep(r, p)); return this; }
    }

    /// <summary>
    /// 6.0: the story of Kaan and NOMI. Missions are lists of steps written as iterators; this class runs them on its own
    /// small stepper so that a mission can be cut off at any moment (death, arrest, failure) and continued from its last checkpoint.
    /// </summary>
    public partial class StoryMode : MonoBehaviour
    {
        public static StoryMode I;
        public static List<StoryMission> AllMissions { get { return Missions; } }
        public int DoneCount { get { return done.Count; } }
        public static bool On { get; private set; }
        /// <summary>The story is running and not finished: no cheats.</summary>
        public static bool Locked { get { return On && I != null && !I.finished; } }
        public static bool InMission { get { return On && I != null && I.cur != null; } }
        /// <summary>A use-spot that belongs to the running mission.</summary>
        public static bool Mine(Interactions.Spot s) { return I != null && I.spots.Contains(s); }
        public static bool IsActor(CharacterRig r)
        {
            if (I == null) return false;
            if (Kaan.Rig == r || Nomi.Rig == r) return true;
            foreach (StoryActor a in I.actors) if (a.Rig == r) return true;
            return false;
        }
        public static bool InScene { get { return On && I != null && I.scene; } }
        public static bool Checkpointing;
        /// <summary>Chapter 3: the two live in Ortaköy.</summary>
        public static bool InOrtakoy { get { return On && I != null && I.Done("kacis"); } }
        public static bool Nomi6 { get { return On && I != null && I.Done("daire6"); } }
        public static bool NomiGone { get { return On && I != null && I.Done("vapur"); } }
        public static string FerryClosed { get { return !On || I.cur != null && I.cur.id == "vapur" || I.finished ? null : InOrtakoy ? "Los Angeles seferi yok. Orada hâlâ aranıyorsunuz." : "Ortaköy seferi bugün yok. Belki ileride..."; } }

        readonly HashSet<string> done = new HashSet<string>();
        bool finished, worldReady;
        StoryMission cur; int step; int lastPlace;
        readonly List<IEnumerator> stack = new List<IEnumerator>();
        float wait; Func<bool> until; bool scene, skip, nextLine; int run;
        string failText; float failAt; bool asking;
        static GameSave pending;

        static GameManager G { get { return GameManager.I; } }
        static PlayerController Pl { get { return GameManager.I.Player; } }
        public bool Done(string id) { return done.Contains(id); }
        public bool Finished { get { return finished; } }
        bool Skipping { get { return scene && skip; } }

        // ---------------------------------------------------------------- life cycle
        public static void Prepare(bool on, GameSave save)
        {
            Stop();
            On = on; pending = save;
            if (!on) return;
            I = new GameObject("StoryMode").AddComponent<StoryMode>();
            if (save != null && save.storyIds != null) foreach (string s in save.storyIds) I.done.Add(s);
            if (I.done.Contains("kacis")) { I.done.Add("araba"); I.done.Add("konteyner"); if (!save.storyDone) foreach (string s in new[] { "borc", "telsiz", "hain", "vedalar" }) I.done.Add(s); }   // 7.9: missions that came later do not call an older game back to Los Angeles
            I.finished = save != null && save.storyDone;
        }

        public static void Stop()
        {
            if (I != null) { I.Teardown(true); Destroy(I.gameObject); }
            I = null; On = false; StoryUI.Remove(); CharacterSwitch.StoryHold = false;
        }

        public void WorldReady(bool load)
        {
            worldReady = true;
            GameManager g = G;
            g.SetPhase(GamePhase.Playing);
            if (g.Hud != null) g.Hud.Show();
            // taking over a character swaps places with the other one: go back to the saved place afterwards
            Vector3 savedAt = Pl.transform.position; float savedYaw = Pl.transform.eulerAngles.y;
            CharacterSwitch.StorySet(load && pending != null ? pending.activeChar : 0);
            if (load) Pl.Teleport(savedAt, savedYaw);
            CharacterSwitch.StoryRest();
            if (load && g.Missions != null && g.Missions.Active) g.Missions.Active = false;
            string qa = Arg("-vcStory=");
            if (qa != null) { QaStart(qa); return; }
            if (!load)
            {
                g.Money = 250f; g.AddMoney(0f, false);
                StartMission(Missions[0], 0);
                return;
            }
            StoryUI.Get.Fade(0f, 0.8f);
            chilling = NextMain != null;
            g.Notify("Hikâye kaldığı yerden devam ediyor  ·  %" + Percent, UITheme.Cyan); Recap();
            if (pending != null && !string.IsNullOrEmpty(pending.storyMission))
            {
                StoryMission m = Find(pending.storyMission);
                if (m != null && !done.Contains(m.id)) StartMission(m, pending.storyStep);
            }
        }

        static string Arg(string k) { foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith(k)) return a.Substring(k.Length); return null; }

        // -vcStory=<id>[:step] jumps to a mission, everything before it counts as finished; -vcStoryAuto finishes objectives by itself
        void QaStart(string a)
        {
            string[] p = a.Split(':');
            StoryMission m = Find(p[0]);
            if (m == null) { Debug.Log("[Story] no such mission " + a); StartMission(Missions[0], 0); return; }
            string until = m.kind == "YAN" ? m.after : m.id;
            foreach (StoryMission q in Missions) { if (q.kind == "YAN") continue; if (q.id == until) { if (m.kind == "YAN") done.Add(q.id); break; } done.Add(q.id); }
            G.Money = 260000f;
            StoryUI.Get.Fade(0f, 0.8f);
            if (p.Length > 1 && p[1] == "free") { City(m.city); return; }
            StartMission(m, p.Length > 1 ? int.Parse(p[1]) : 0, true);
        }
        static bool auto { get { if (autoN < 0) autoN = Array.IndexOf(Environment.GetCommandLineArgs(), "-vcStoryAuto") >= 0 ? 1 : 0; return autoN == 1; } }
        static int autoN = -1;
        // -vcStoryDrive: the chases are really driven (steering along the way) instead of jumped over
        static bool QaDrives { get { return auto && Arg("-vcStoryDrive") != null; } }
        float qaShotAt;
        void QaDrive(List<Vector3> way)
        {
            Vehicle v = Pl.CurrentVehicle; if (v == null || way.Count < 2) return;
            int best = 0; float bd = 1e9f; for (int i = 0; i < way.Count; i++) { float d = FlatDist(way[i], v.transform.position); if (d < bd) { bd = d; best = i; } }
            float ahead = 8f + v.SpeedKmh * 0.14f; int j = best; while (j < way.Count - 1 && FlatDist(way[j], v.transform.position) < ahead) j++;
            Vector3 f = v.transform.forward; f.y = 0f; Vector3 to = way[j] - v.transform.position; to.y = 0f;
            float a = Vector3.SignedAngle(f, to, Vector3.up), want = Mathf.Abs(a) > 25f ? 9f : 27f;
            Vehicle.QaSteer = Mathf.Clamp(a / 25f, -1f, 1f); Vehicle.QaThrottle = v.SpeedKmh / 3.6f > want ? -0.3f : 1f;
            if (Time.time > qaShotAt) { qaShotAt = Time.time + 2f; QaShot("drive speed " + v.SpeedKmh.ToString("0") + " ramp " + FlatDist(v.transform.position, rampAt).ToString("0") + " chasers " + chasers.Count + " hp " + v.health.ToString("0")); }
        }
        // -vcStoryShots=<folder>: a picture of every scene line and every step while the story plays itself
        int shotN; string shotDir; bool shotOff;
        float filmShotAt;
        void QaFilmShots() { if (scene && !shotOff && Time.unscaledTime > filmShotAt) { filmShotAt = Time.unscaledTime + 3f; QaShot("film"); } }
        /// <summary>Clear weather for this mission.</summary>
        void Sky() { if (WeatherSystem.I != null) { WeatherSystem.I.Force(WeatherType.Clear); } }
        void QaShot(string what) { filmShotAt = Time.unscaledTime + 3f; if (shotOff) return; if (shotDir == null) { shotDir = Arg("-vcStoryShots="); if (shotDir == null) { shotOff = true; return; } } StartCoroutine(QaShotLater(what)); }
        IEnumerator QaShotLater(string what)
        {
            yield return new WaitForSecondsRealtime(0.55f); shotN++; string id = cur != null ? cur.id + step : "free";
            ScreenCapture.CaptureScreenshot(shotDir + "/" + shotN.ToString("000") + "_" + id + ".png"); Debug.Log("[Shot] " + shotN + " " + id + " p=" + Pl.transform.position + " | " + what);
        }

        public static void WriteSave(GameSave s)
        {
            if (!On || I == null) return;
            s.storyMode = true; s.storyDone = I.finished; s.storyIds = new List<string>(I.done);
            s.storyMission = I.cur != null ? I.cur.id : ""; s.storyStep = I.cur != null ? I.lastPlace : 0;
            s.activeChar = CharacterSwitch.ActiveIndex;
        }

        public int Percent { get { return PercentFrom(done); } }
        public static int PercentNow { get { return On && I != null ? I.Percent : 0; } }
        public static int PercentOf(GameSave s) { return s.storyIds == null ? 0 : PercentFrom(new HashSet<string>(s.storyIds)); }
        static int PercentFrom(HashSet<string> d)
        {
            float a = 0f, b = 0f;
            foreach (StoryMission m in Missions) { float w = m.kind == "YAN" ? 1f : 3f; b += w; if (d.Contains(m.id)) a += w; }
            return b > 0f ? Mathf.RoundToInt(a / b * 100f) : 0;
        }

        public static StoryMission Find(string id) { foreach (StoryMission m in Missions) if (m.id == id) return m; return null; }

        /// <summary>The next mission of the main line.</summary>
        public static bool Doing(string id) { return I != null && I.cur != null && I.cur.id == id; }
        public static bool Did(string id) { return I != null && I.done.Contains(id); }
        public StoryMission NextMain { get { if (finished) return null; foreach (StoryMission m in Missions) if (m.kind != "YAN" && !done.Contains(m.id)) return m; return null; } }
        bool Open(StoryMission m)
        {
            if (done.Contains(m.id)) return false;
            if (m.kind != "YAN") return finished ? m.city == (OrtakoyMap.PlayerInside ? 2 : 1) : NextMain == m;   // 7.9: chapters added later stay playable after the end
            return (string.IsNullOrEmpty(m.after) || done.Contains(m.after)) && m.city == (OrtakoyMap.PlayerInside ? 2 : 1);
        }

        // ---------------------------------------------------------------- running a mission
        public void StartMission(StoryMission m, int from = 0, bool place = false)
        {
            ClearFree();
            cur = m; failText = null; asking = false; if (from == 0) MedalStart();
            from = Mathf.Clamp(from, 0, m.steps.Count - 1);
            if (from > 0 || place) while (from > 0 && m.steps[from].place == null) from--;
            Debug.Log("[Story] start " + m.id + " step " + from);
            CharacterSwitch.StoryHold = true;
            City(m.city);
            if (m.who >= 0 && CharacterSwitch.ActiveIndex != m.who) CharacterSwitch.StorySet(m.who);
            Mate.Free();
            G.ClearWanted();
            if (from == 0 && StoryUI.Get.Black < 0.1f) StoryUI.Get.Card(m.title.ToUpper(Tr), m.kind == "YAN" ? "YAN GÖREV" : m.kind == "ANA" ? "ANA GÖREV" : "GÖREV", 3.2f);
            RunStep(from, from > 0 || place);
        }

        /// <summary>The city this mission is played in is switched on.</summary>
        void City(int c)
        {
            if (c == 2 && !OrtakoyMap.PlayerInside) OrtakoyMap.Activate(true);
            else if (c == 1 && OrtakoyMap.PlayerInside) OrtakoyMap.ToLosAngeles();
        }

        void RunStep(int i, bool place)
        {
            run++; stack.Clear(); wait = 0f; until = null;
            step = i;
            StoryStep s = cur.steps[i];
            if (place && s.place != null)
            {
                try { s.place(); } catch (Exception e) { Debug.LogException(e); }
                G.HealPlayer(100); trail.Clear();
                StoryUI.Get.Fade(1f, 0f); StoryUI.Get.Fade(0f, 0.8f);
            }
            if (s.place != null && i > 0) { lastPlace = i; Checkpointing = true; G.SaveGame(false); Checkpointing = false; }
            else if (i == 0) lastPlace = 0;
            Debug.Log("[Story] " + cur.id + " step " + i);
            stack.Add(s.run()); QaShot("step");
        }

        void Tick()
        {
            int id = run;
            for (int guard = 0; guard < 600 && stack.Count > 0; guard++)
            {
                if (wait > 0f) { if (Skipping) wait = 0f; else { wait -= Time.deltaTime; if (wait > 0f) return; } }
                if (until != null) { if (!until() && !(Skipping && untilSkips)) return; until = null; }
                IEnumerator top = stack[stack.Count - 1]; bool more;
                try { more = top.MoveNext(); }
                catch (StoryFail f) { Fail(f.Message); return; }
                catch (Exception e) { Debug.LogException(e); Fail("Bir şeyler ters gitti."); return; }
                if (id != run) return;   // the step started something else
                if (!more) { stack.RemoveAt(stack.Count - 1); continue; }
                object y = top.Current;
                if (y is IEnumerator) stack.Add((IEnumerator)y);
                else if (y is float) wait = (float)y;
                else if (y is Func<bool>) { until = (Func<bool>)y; untilSkips = false; }
                else return;
            }
            if (stack.Count == 0 && cur != null)
            {
                EndScene();
                if (step + 1 < cur.steps.Count) RunStep(step + 1, false);
                else Complete();
            }
        }
        bool untilSkips;

        void Complete()
        {
            StoryMission m = cur;
            Debug.Log("[Story] complete " + m.id);
            done.Add(m.id); cur = null; run++;
            Teardown(false);
            if (again) { G.AddXp(m.xp / 4); G.Hud.ShowMissionComplete(m.title, 0, m.xp / 4); }
            else if (m.id != "vapur")
            {
                G.AddMoney(m.money); G.AddXp(m.xp); G.TotalMissions++;
                G.Hud.ShowMissionComplete(m.title, Mathf.RoundToInt(m.money), m.xp);
            }
            if (m.id != "vapur") MedalGive(m);
            G.SaveGame(false);
            freeAt = Time.time + 1.5f; if (again) { ReplayOver(); return; } PlanNext(); PlanCall(m.id);
            if (auto) { StoryMission n = NextMain; if (n != null && Array.IndexOf(Environment.GetCommandLineArgs(), "-vcStoryChain") >= 0) StartMission(n, 0, true); }
        }

        void Fail(string why)
        {
            if (cur == null || failText != null) return;
            CountFail(); Debug.Log("[Story] FAIL " + cur.id + " step " + step + ": " + why);
            failText = why; failAt = Time.unscaledTime + 2.2f; run++; stack.Clear(); until = null; wait = 0f;
            EndScene();
            if (G.Hud != null) G.Hud.ShowMissionFailed(why);
            if (AudioManager.I != null && G.Phase != GamePhase.Dead) AudioManager.I.PlaySfx2D(Sfx.Fail, 0.8f);
        }

        void AskRetry()
        {
            asking = true;
            Teardown(false);
            List<InteriorManager.ChoiceOption> o = new List<InteriorManager.ChoiceOption>();
            o.Add(new InteriorManager.ChoiceOption("TEKRAR DENE  ·  son kontrol noktası", () => { InteriorManager.I.CloseChoice(); Retry(); }, UITheme.Good));
            if (FailsHere >= 3) o.Add(new InteriorManager.ChoiceOption("BU KISMI ATLA  ·  " + FailsHere + " kez denedin", () => { InteriorManager.I.CloseChoice(); SkipPart(); }, UITheme.Amber));
            if (cur.id != "soygun" && cur.id != "kacis" && cur.id != "vapur")
                o.Add(new InteriorManager.ChoiceOption("GÖREVİ BIRAK", () => { InteriorManager.I.CloseChoice(); cur = null; failText = null; asking = false; CharacterSwitch.StoryHold = false; freeAt = Time.time + 1f; if (again) ReplayOver(); }, UITheme.Muted));
            InteriorManager.I.ShowChoice("GÖREV BAŞARISIZ", "<size=26>" + cur.title + "</size>\n\n" + failText, o);
        }

        void Retry()
        {
            asking = false; failText = null;
            StoryMission m = cur; int i = step;
            while (i > 0 && m.steps[i].place == null) i--;
            StartMission(m, i, true);
        }

        /// <summary>An arrest inside a mission is a failure, not a trip to the station.</summary>
        public static void Busted() { if (InMission) I.Fail("Polis seni yakaladı."); }

        public static void RequestSkip() { if (On && I != null && I.scene) I.skip = true; }

        // ---------------------------------------------------------------- every frame
        void Awake() { I = this; }

        void Update()
        {
            GameManager g = G;
            if (!worldReady || g == null || g.Player == null || g.Phase == GamePhase.Menu || g.Phase == GamePhase.Loading) return;
            if (scene)
            {
                if (auto) QaFilmShots();
                if (GInput.GetKeyDown(KeyCode.Return) || GInput.GetKeyDown(KeyCode.KeypadEnter)) skip = true;
                if (GInput.GetKeyDown(KeyCode.E) || GInput.GetKeyDown(KeyCode.Space) || ReplyPrompt.PadPressed(0)
                    || GInput.Mobile && Input.GetMouseButtonDown(0) && !TouchControls.OverButton(Input.mousePosition)) nextLine = true;
                if (ReplyPrompt.PadPressed(1)) skip = true;
                if (g.Phase == GamePhase.Playing) g.SetPhase(GamePhase.Cutscene);
            }
            if (cur == null) { FreeTick(g); if (cur == null) { NextTick(g); CallTick(g); } return; }
            if (nextHint != null) Hint(false, null);
            if (failText != null)
            {
                if (!asking && Time.unscaledTime > failAt && g.Phase == GamePhase.Playing && !g.IsModalOpen) AskRetry();
                return;
            }
            if (g.Phase == GamePhase.Dead) { Fail("Öldün."); return; }
            if (g.Phase == GamePhase.Paused || g.IsModalOpen && !choiceOpen) return;
            Trail(); MedalTick(); if (cur == null || failText != null) return;
            foreach (StoryActor a in actors.ToArray()) a.Tick(Time.deltaTime);
            Kaan.Tick(Time.deltaTime); Nomi.Tick(Time.deltaTime);
            if (ownStars > 0 && !scene) { g.PoliceEta = Time.time + 5f; if (g.Wanted < ownStars) g.SetWanted(ownStars, false); }
            if (limitOn && !scene) { limit -= Time.deltaTime; ShowGoal(); if (limit <= 0f) { limitOn = false; Fail("Süre doldu."); return; } }
            if (mustOn && !scene && (mustLive == null || !mustLive.IsAlive)) { mustOn = false; Fail(mustText); return; }
            Tick();
        }

        // ---------------------------------------------------------------- the scene (film) mode
        IEnumerator Scene(IEnumerator body)
        {
            BeginScene();
            yield return body;
            EndScene();
        }

        void BeginScene()
        {
            if (scene) return;
            scene = true; skip = false; nextLine = false;
            G.InCutscene = true; G.SetPhase(GamePhase.Cutscene);
            G.Hud.SetPrompt(""); G.Hud.Hide();
            StoryUI.Get.Bars = true;
            if (!G.InVehicle) { Pl.SetScripted(true); }
            if (Pl.Combat != null) Pl.Combat.SetVisible(false);
            Waypoint.Clear(); HideGoal();
            if (Arg("-vcStorySkip") != null) skip = true;
        }

        void EndScene()
        {
            if (!scene) return;
            scene = false; skip = false;
            StoryUI.Get.Bars = false; StoryUI.Get.Sub = "";
            G.InCutscene = false;
            if (G.Phase == GamePhase.Cutscene) G.SetPhase(GamePhase.Playing);
            foreach (StoryActor a in new[] { Kaan, Nomi }) { a.Clip(null); a.Stop(); if (a.Rig != null && a.Rig.anim != null && !a.Riding) { a.Rig.anim.SetSeated(false); a.Rig.anim.SetTalking(false); a.Rig.anim.SetAiming(false); } a.NoProp(); }
            if (!G.InVehicle) { Pl.SetScripted(false); Vector3 p = Pl.transform.position; Pl.Teleport(p + Vector3.up * 0.05f, Pl.transform.eulerAngles.y); }
            if (Pl.Combat != null) Pl.Combat.SetVisible(!G.InVehicle);
            StoryCam.Off();
            G.Hud.Show();
            if (Mate.Mode == StoryActor.Doing.None) Mate.Follow();
        }

        // ---------------------------------------------------------------- cleaning up
        readonly List<UnityEngine.Object> temp = new List<UnityEngine.Object>();
        readonly List<Interactions.Spot> spots = new List<Interactions.Spot>();
        T Keep<T>(T o) where T : UnityEngine.Object { temp.Add(o); return o; }

        void Teardown(bool quitting)
        {
            if (scene && !quitting) EndScene();
            scene = false; choiceOpen = false;
            ownStars = 0; limitOn = false; mustLive = null; mustOn = false;
            if (G != null) { G.InCutscene = false; if (!quitting) { G.ClearWanted(); if (G.Phase != GamePhase.Dead && !G.IsModalOpen) Time.timeScale = 1f; } }
            if (oldDoor != null) oldDoor.SetActive(true); oldDoor = null;
            foreach (Interactions.Spot s in spots) Interactions.Spots.Remove(s);
            spots.Clear();
            Kaan.Free(); Nomi.Free();
            foreach (StoryActor a in actors) a.Remove();
            actors.Clear(); foes.RemoveAll(f => f == null); foreach (StoryFoe f in foes) Destroy(f.gameObject); foes.Clear();
            foreach (StoryChaser c in chasers) if (c != null) Destroy(c.gameObject);
            chasers.Clear();
            foreach (UnityEngine.Object o in temp)
            {
                if (o == null) continue;
                Vehicle v = o as Vehicle;
                if (v != null && Pl != null && Pl.CurrentVehicle == v) { v.claimed = true; continue; }   // keep the car the player sits in
                Component c = o as Component; Destroy(c != null ? c.gameObject : o);
            }
            temp.Clear(); trail.Clear();
            HideGoal(); Waypoint.Clear(); StoryCam.Off();
            if (OrtakoyMap.I != null) OrtakoyMap.I.OpenSea(false);
            if (G != null && G.Hud != null) { G.Hud.SetObjective("", "", ""); G.Hud.SetPrompt(""); }
            if (!quitting) StoryUI.Get.Fade(0f, 0.4f);
            CharacterSwitch.StoryHold = InMission;
        }
    }
}
