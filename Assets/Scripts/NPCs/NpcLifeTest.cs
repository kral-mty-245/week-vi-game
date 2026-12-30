using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// QA: -vcNpcTest[=dir] runs the 4.10 street-life scenarios next to the player and logs [NpcTest] lines:
    /// a bump reaction, a hothead fight, every daily-routine activity, a car theft, a shop robbery and the
    /// crowd's activity mix. Screenshots go to dir (PNG per scenario). Quits at the end.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class NpcLifeTest : MonoBehaviour
    {
        string dir; public static Dictionary<string, int> memWas = new Dictionary<string, int>(), memNow = new Dictionary<string, int>();
        bool camOn; Vector3 camPos; Transform camT;

        void LateUpdate()
        {
            if (!camOn || Camera.main == null) return;
            Vector3 look = camT != null ? camT.position + Vector3.up * 1.1f : Vector3.zero;
            Camera.main.transform.position = camPos;
            Camera.main.transform.LookAt(look);
        }

        /// <summary>Free camera: dist metres from the target at an angle (0 = in front of its face), looking at it.</summary>
        void Cam(Transform t, float dist, float angle, float height = 1.7f)
        {
            Vector3 f = t.forward; f.y = 0f; f.Normalize();
            camPos = t.position + Quaternion.Euler(0f, angle, 0f) * f * dist + Vector3.up * height;
            // never inside a wall / bus shelter: pull in front of whatever is between
            Vector3 from = t.position + Vector3.up * 1.2f;
            RaycastHit hit;
            if (Physics.Linecast(from, camPos, out hit, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) camPos = hit.point + (from - camPos).normalized * 0.35f;
            camT = t; camOn = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Environment.CommandLine.IndexOf("-vcNpcTest") < 0) return;
            new GameObject("NpcLifeTest").AddComponent<NpcLifeTest>();
        }

        static void Log(string s) { Debug.Log("[NpcTest] " + s); }

        void Shot(string name)
        {
            if (string.IsNullOrEmpty(dir)) return;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "npc_" + name + ".png"));
            Log("shot " + name);
        }

        PlayerController Pl { get { return GameManager.I.Player; } }

        /// <summary>Puts the player 'back' metres from the target, looking at it (the camera follows behind).</summary>
        void View(Vector3 target, float back, float side = 0f)
        {
            back = Mathf.Max(back, 7f) + 2f;
            Vector3 d = target - Pl.transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.1f) d = Vector3.forward;
            d.Normalize();
            Vector3 s = Vector3.Cross(Vector3.up, d) * side;
            Vector3 p = target - d * back + s;
            Vector3 look = target - p; look.y = 0f;
            p.y = target.y + 0.1f;
            Pl.Teleport(p, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
        }

        /// <summary>4.10: the car the player gets out of stays put (no input, no nitro); rare thieves fail (alarm + marker) or drive off.</summary>
        IEnumerator OwnCarTest()
        {
            Vector3 basePos = new Vector3(3.2f, 0.4f, 40f);
            Vehicle v = VehicleFactory.Spawn("sedan", basePos, 0f, false, false);
            if (v == null) { Log("owncar spawn failed"); yield break; }
            yield return new WaitForSeconds(0.5f);
            Pl.EnterVehicle(v);
            yield return new WaitForSeconds(0.6f);
            Pl.ExitCurrentVehicle(true);
            Vector3 at = v.transform.position;
            Vehicle.QaThrottle = 1f; Vehicle.QaSteer = 0f;   // the old bug: the empty car still read W / Shift
            yield return new WaitForSeconds(2f);
            Vehicle.QaThrottle = 0f;
            Log("exit: driver=" + (v.driver != null) + " moved=" + Vector3.Distance(at, v.transform.position).ToString("0.00") + " nitro=" + v.NitroActive + " last=" + (Vehicle.LastPlayerCar == v));

            // failed attempt: alarm, notice, marker, the thief bolts when seen
            View(v.transform.position, 55f);
            yield return new WaitForSeconds(0.5f);
            Pedestrian t = StreetCrime.StartOwnTheft(v, false);
            Log("own theft (fail) thief=" + (t != null));
            if (t != null)
            {
                float w = 0f;
                while (w < 50f && t != null && t.IsCriminal && t.CrimeStage != 6 && t.CrimeStage != 5) { w += Time.deltaTime; yield return null; }
                if (t != null)
                {
                    bool blip = false;
                    foreach (Blip b in MapBlips.Gather()) if (b.kind == BlipKind.Thief) blip = true;
                    Log("own fail stage=" + t.CrimeStage + " after " + w.ToString("0.0") + "s marked=" + (Pedestrian.MarkedThief == t) + " blip=" + blip);
                    Cam(t.transform, 5f, 140f, 1.9f);
                    yield return new WaitForSeconds(2.5f);
                    Shot("owncar_fail");
                    camOn = false;
                    View(t.transform.position, 14f);
                    w = 0f;
                    while (w < 4f && t != null && t.CrimeStage == 6) { w += Time.deltaTime; yield return null; }
                    Log("own fail seen: stage=" + (t != null ? t.CrimeStage : -1) + " after " + w.ToString("0.0") + "s");
                    yield return new WaitForSeconds(1f);
                    Shot("owncar_flee");
                    if (t != null) Destroy(t.gameObject);
                    yield return null;
                    Log("marker cleared=" + (Pedestrian.MarkedThief == null));
                }
            }

            // successful attempt: the thief drives off with it
            Vehicle v2 = VehicleFactory.Spawn("coupe", basePos + new Vector3(0f, 0f, 30f), 0f, false, false);
            yield return new WaitForSeconds(0.5f);
            if (v2 != null)
            {
                Pl.EnterVehicle(v2);
                yield return new WaitForSeconds(0.4f);
                Pl.ExitCurrentVehicle(true);
                View(v2.transform.position, 55f);
                yield return new WaitForSeconds(0.5f);
                Pedestrian t2 = StreetCrime.StartOwnTheft(v2, true);
                float w = 0f;
                while (w < 50f && t2 != null && t2.IsCriminal && t2.CrimeStage < 3) { w += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(2f);
                Log("own success stage=" + (t2 != null ? t2.CrimeStage : -1) + " after " + w.ToString("0.0") + "s carSpeed=" + (v2 != null ? v2.SpeedKmh.ToString("0") : "-") + " lastCleared=" + (Vehicle.LastPlayerCar != v2));
                if (v2 != null) { Cam(v2.transform, 8f, 160f, 2.5f); yield return new WaitForSeconds(0.6f); Shot("owncar_stolen"); camOn = false; }
                if (t2 != null) Destroy(t2.gameObject);
                if (v2 != null) Destroy(v2.gameObject);
            }
            if (v != null) Destroy(v.gameObject);
            StreetCrime.CarThief = null;
        }

        IEnumerator Start()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a.StartsWith("-vcNpcTest=")) dir = a.Substring(11);
            while (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing || NpcManager.I == null) yield return null;
            yield return new WaitForSeconds(4f);
            GameManager gm = GameManager.I;
            if (gm.DayNight != null) gm.DayNight.TimeOfDay = 13f;
            Pedestrian.Verbose = true;
            if (WeatherSystem.I != null && System.Environment.CommandLine.IndexOf("-vcRain") < 0) WeatherSystem.I.Force(WeatherType.Clear);
            Log("rain=" + (WeatherSystem.I != null ? WeatherSystem.I.RainIntensity.ToString("0.00") : "-") + " parked=" + (TrafficSystem.I != null ? TrafficSystem.I.parked.Count : -1));
            // pavement edge: the collider should rise gently from the road to the pavement (no step)
            { string kp = "kerb profile:"; for (float o = 21f; o <= 26.01f; o += 0.5f) { RaycastHit kh; float y = Physics.Raycast(new Vector3(30f, 3f, 30f - o), Vector3.down, out kh, 6f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore) ? kh.point.y : -9f; kp += " " + o.ToString("0.0") + "=" + y.ToString("0.00"); } Log(kp); }
            // drive a car straight over the kerb at 40 km/h: it should roll up without a kick
            foreach (string cid in new[] { "sedan", "motorcycle" })
            {
                Vehicle kc = VehicleFactory.Spawn(cid, new Vector3(30f, 0.4f, -1.5f), 0f, false, false);
                if (kc == null) continue;
                kc.qaDrive = true; kc.qaThr = 0.3f;
                yield return new WaitForSeconds(0.6f);
                kc.rb.linearVelocity = Vector3.forward * 11f;
                float kt = 0f, maxVy = 0f, maxAng = 0f;
                while (kt < 2.2f) { kt += Time.deltaTime; maxVy = Mathf.Max(maxVy, kc.rb.linearVelocity.y); maxAng = Mathf.Max(maxAng, kc.rb.angularVelocity.magnitude); yield return null; }
                Log("kerb drive " + cid + " maxVy=" + maxVy.ToString("0.00") + " maxAngVel=" + maxAng.ToString("0.00") + " z=" + kc.transform.position.z.ToString("0.0") + " y=" + kc.transform.position.y.ToString("0.00") + " speed=" + kc.SpeedKmh.ToString("0"));
                { RaycastHit ob; if (Physics.Raycast(kc.transform.position + Vector3.up * 0.6f, Vector3.forward, out ob, 4f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) Log("kerb drive blocked by " + ob.collider.name + " at " + ob.point.ToString("0.0")); RaycastHit ob2; if (Physics.Raycast(kc.transform.position + Vector3.up * 0.25f, Vector3.forward, out ob2, 4f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) Log("kerb low hit " + ob2.collider.name + " at " + ob2.point.ToString("0.00")); }
                Destroy(kc.gameObject);
            }
            if (System.Environment.CommandLine.IndexOf("-vcKerbOnly") >= 0) { Application.Quit(); yield break; }
            yield return StartCoroutine(OwnCarTest());
            if (System.Environment.CommandLine.IndexOf("-vcOwnCarOnly") >= 0) { Application.Quit(); yield break; }
            Log("clips=" + (CubeAnimator.Has("fight_stance") && CubeAnimator.Has("lean_wall") && CubeAnimator.Has("what_gesture") ? "ok" : "MISSING") + " spots=" + StreetSpots.All.Count + " peds=" + NpcManager.I.pedestrians.Count);

            // ---------------------------------------------------------------- 1) bump: stop, turn, look, react
            Vector3 fwd = Pl.transform.forward; fwd.y = 0f; fwd.Normalize();
            Pedestrian a1 = NpcManager.I.SpawnCivilian(Pl.transform.position + fwd * 4f);
            if (a1 == null) { Log("spawn failed"); }
            else
            {
                a1.Temper = 0.45f;
                yield return new WaitForSeconds(1f);
                a1.transform.position = Pl.transform.position + fwd * 0.6f;
                a1.transform.rotation = Quaternion.LookRotation(fwd);   // walking away from the player: has to turn round
                Cam(a1.transform, 3.4f, 60f, 1.6f);
                yield return new WaitForSeconds(0.9f);
                float facing = Vector3.Dot(a1.transform.forward, (Pl.transform.position - a1.transform.position).normalized);
                Log("bump reacting=" + a1.Reacting + " facingPlayer=" + facing.ToString("0.00") + " speed=" + a1.NetSpeed.ToString("0.0"));
                Shot("bump");
                yield return new WaitForSeconds(1.6f);
                facing = Vector3.Dot(a1.transform.forward, (Pl.transform.position - a1.transform.position).normalized);
                Log("reply prompt open=" + ReplyPrompt.Open);
                ReplyPrompt.QaPick(1);
                yield return new WaitForSeconds(0.3f);
                Shot("reply_hostile");
                yield return new WaitForSeconds(1.4f);
                Log("after hostile reply brawling=" + a1.Brawling + " reacting=" + a1.Reacting);
                if (System.Environment.CommandLine.IndexOf("-vcReplyOnly") >= 0) { Application.Quit(); yield break; }
                Log("bump+2.5s reacting=" + a1.Reacting + " facingPlayer=" + facing.ToString("0.00"));
                yield return new WaitForSeconds(2f);
                Log("bump+4.5s reacting=" + a1.Reacting + " speed=" + a1.NetSpeed.ToString("0.0"));
                camOn = false;
            }

            // ---------------------------------------------------------------- 2) a hothead fights back
            Pedestrian h = NpcManager.I.SpawnCivilian(Pl.transform.position + fwd * 3f);
            if (h != null)
            {
                h.Temper = 0.95f;
                yield return new WaitForSeconds(1f);
                for (int i = 0; i < 2 && !h.Brawling; i++)
                {
                    h.transform.position = Pl.transform.position + fwd * 0.6f;
                    yield return new WaitForSeconds(1.4f);
                }
                Log("fight brawling=" + h.Brawling + " reacting=" + h.Reacting);
                int hp0 = gm.Health;
                Cam(h.transform, 3.8f, 70f, 1.6f);
                yield return new WaitForSeconds(1.2f);
                Shot("fight1");
                yield return new WaitForSeconds(1.0f);
                Shot("fight2");
                float t = 0f;
                while (t < 6f) { t += Time.deltaTime; if (gm.Health < 40) gm.Health = 100; yield return null; }
                camOn = false;
                Log("fight after 8s brawling=" + h.Brawling + " playerHpLost=" + (hp0 - gm.Health));
                // the player hits back until the hothead gives up
                int punches = 0;
                while (h != null && !h.IsDead && h.Brawling && punches < 12)
                {
                    h.TakeDamage(9f, h.transform.position + Vector3.up * 1.4f, -Pl.transform.forward, false, Pl.gameObject);
                    punches++;
                    yield return new WaitForSeconds(0.7f);
                    gm.Health = 100;
                }
                Log("fight ended after " + punches + " punches brawling=" + (h != null && h.Brawling) + " hp=" + (h != null ? h.health.ToString("0") : "-"));
                gm.Health = 100;
            }
            yield return new WaitForSeconds(2f);

            // ---------------------------------------------------------------- 3) the daily routine
            Vector3 c = Pl.transform.position;
            string[] kinds = { "phone", "lean", "bench", "bus", "chat", "window", "idle" };
            List<Pedestrian> actors = new List<Pedestrian>();
            for (int k = 0; k < kinds.Length; k++)
            {
                Vector3 sp = c + Quaternion.Euler(0f, k * 51f, 0f) * Vector3.forward * 6f;
                Pedestrian p = NpcManager.I.SpawnCivilian(sp);
                if (p == null) { Log(kinds[k] + " spawn failed"); actors.Add(null); continue; }
                actors.Add(p);
            }
            yield return new WaitForSeconds(0.5f);
            for (int k = 0; k < kinds.Length; k++)
            {
                Pedestrian p = actors[k];
                if (p == null) continue;
                bool ok = false;
                switch (kinds[k])
                {
                    case "phone": ok = p.StartPhone(); break;
                    case "lean":
                        ok = p.StartLean();
                        // walk to a wall if none is right here
                        for (int tries = 0; !ok && tries < 8; tries++)
                        {
                            p.transform.position = GameManager.I.City.StreetPointNear(c + Random.insideUnitSphere * 30f);
                            ok = p.StartLean();
                        }
                        break;
                    case "bench": ok = p.StartBench(400f); break;
                    case "bus": ok = p.StartBusStop(400f); break;
                    case "chat": ok = p.StartChat(); break;
                    case "window": ok = p.StartWindow(); if (!ok) { p.transform.position = GameManager.I.City.Shops.Count > 0 ? ClosestShop(c).entrance + new Vector3(0f, 0f, -3f) : p.transform.position; ok = p.StartWindow(); } break;
                    case "idle": ok = p.StartIdle(); break;
                }
                Log("activity " + kinds[k] + " started=" + ok + " act=" + p.activity);
            }
            for (int k = 0; k < kinds.Length; k++)
            {
                Pedestrian p = actors[k];
                if (p == null || p.activity == Pedestrian.Act.None) continue;
                // bench / bus stop may be far away: bring the person there directly (the walk itself is tested in the crowd)
                float wait = 0f;
                while (p != null && p.activity != Pedestrian.Act.None && !Arrived(p) && wait < 20f)
                {
                    wait += Time.deltaTime;
                    if (wait > 3f && (kinds[k] == "bench" || kinds[k] == "bus" || kinds[k] == "window" || kinds[k] == "lean")) TeleportToTarget(p);
                    yield return null;
                }
                if (p == null) continue;
                View(p.transform.position, 3.4f, 1.2f);
                Cam(p.transform, 4.2f, kinds[k] == "lean" ? 60f : 35f, 2.0f);
                yield return new WaitForSeconds(1.6f);
                CubeAnimator ca = p.rig != null ? p.rig.GetComponent<CubeAnimator>() : null;
                Log("activity " + kinds[k] + " arrived=" + Arrived(p) + " act=" + p.activity + " loop=" + (ca != null ? ca.BaseOverride : "?") + " seated=" + (p.rig != null && p.rig.anim.Seated) + " y=" + p.transform.position.y.ToString("0.00"));
                Shot("act_" + kinds[k]);
                yield return new WaitForSeconds(0.4f);
                camOn = false;
            }

            // ---------------------------------------------------------------- 4) crime
            Pl.Teleport(c, 0f);
            yield return new WaitForSeconds(1f);
            Pedestrian thief = null;
            for (int tries = 0; tries < 6 && thief == null; tries++)
            {
                thief = StreetCrime.TryStart(0);
                if (thief == null) { Pl.Teleport(GameManager.I.City.StreetPointNear(c + new Vector3(Random.Range(-150f, 150f), 0f, Random.Range(-150f, 150f))), 0f); yield return new WaitForSeconds(2f); }
            }
            Log("cartheft started=" + (thief != null));
            if (thief != null)
            {
                float t = 0f; int lastStage = -1;
                while (thief != null && thief.IsCriminal && t < 60f)
                {
                    t += Time.deltaTime;
                    if (thief.CrimeStage != lastStage)
                    {
                        lastStage = thief.CrimeStage;
                        Log("cartheft stage=" + lastStage + " t=" + t.ToString("0.0"));
                        if (lastStage == 1) { yield return new WaitForSeconds(1f); View(thief.transform.position, 9f, 3f); Cam(thief.transform, 4f, 120f, 1.8f); yield return new WaitForSeconds(1.2f); Shot("cartheft_lockpick"); camOn = false; }
                        if (lastStage == 3) { yield return new WaitForSeconds(2.5f); Shot("cartheft_drive"); break; }
                    }
                    yield return null;
                }
                Log("cartheft end stage=" + (thief != null ? thief.CrimeStage.ToString() : "gone"));
            }
            yield return new WaitForSeconds(2f);
            StreetCrime.Active = null;
            Pedestrian robber = null;
            for (int tries = 0; tries < 6 && robber == null; tries++)
            {
                robber = StreetCrime.TryStart(1);
                if (robber == null) { Pl.Teleport(GameManager.I.City.StreetPointNear(c + new Vector3(Random.Range(-150f, 150f), 0f, Random.Range(-150f, 150f))), 0f); yield return new WaitForSeconds(2f); }
            }
            Log("robbery started=" + (robber != null));
            if (robber != null)
            {
                float t = 0f; int lastStage = -1;
                while (robber != null && robber.IsCriminal && t < 70f)
                {
                    t += Time.deltaTime;
                    if (robber.CrimeStage != lastStage)
                    {
                        lastStage = robber.CrimeStage;
                        Log("robbery stage=" + lastStage + " t=" + t.ToString("0.0"));
                        if (lastStage == 2)
                        {
                            yield return new WaitForSeconds(0.8f);
                            View(robber.transform.position, 7f, 2f);
                            Cam(robber.transform, 4.5f, 30f, 1.7f);
                            yield return new WaitForSeconds(0.6f);
                            Shot("robbery_out");
                            camOn = false;
                            // chase and knock the robber over
                            yield return new WaitForSeconds(2f);
                            if (robber != null) robber.Knockdown(Vector3.up * 1.5f + robber.transform.forward * 2f, Vector3.right * 2f);
                        }
                    }
                    gm.Health = 100;
                    yield return null;
                }
                Log("robbery end criminal=" + (robber != null && robber.IsCriminal) + " stage=" + (robber != null ? robber.CrimeStage.ToString() : "gone") + " money=" + gm.Money);
            }

            // ---------------------------------------------------------------- 5) the crowd left alone for a minute
            Pl.Teleport(c, 0f);
            yield return new WaitForSeconds(60f);
            Dictionary<Pedestrian.Act, int> mix = new Dictionary<Pedestrian.Act, int>();
            int walking = 0, total = 0;
            foreach (Pedestrian p in NpcManager.I.pedestrians)
            {
                if (p == null || p.hostile || p.isPolice || p.IsDead) continue;
                if ((p.transform.position - Pl.transform.position).sqrMagnitude > 130f * 130f) continue;
                total++;
                if (p.activity == Pedestrian.Act.None) walking++;
                else { int n; mix.TryGetValue(p.activity, out n); mix[p.activity] = n + 1; }
            }
            string s = "crowd total=" + total + " walking=" + walking;
            foreach (var kv in mix) s += " " + kv.Key + "=" + kv.Value;
            Log(s + " activeCount=" + Pedestrian.ActiveCount);
            Shot("crowd");
            yield return new WaitForSeconds(1f);
            Log("done");
            Application.Quit();
        }

        static ShopInstance ClosestShop(Vector3 p)
        {
            ShopInstance best = null; float bd = float.MaxValue;
            foreach (ShopInstance s in GameManager.I.City.Shops) { float d = (s.entrance - p).sqrMagnitude; if (d < bd) { bd = d; best = s; } }
            return best;
        }

        static bool Arrived(Pedestrian p)
        {
            return p.activity != Pedestrian.Act.None && p.ActStage == 1;
        }

        static void TeleportToTarget(Pedestrian p)
        {
            Vector3 t = p.ActTarget;
            p.transform.position = new Vector3(t.x, p.transform.position.y, t.z) - p.ActFace * 0.3f;
        }
    }
    /// <summary>QA (-vcCrewTest): people in cars, bullets through glass, tyres and panels, a car without a driver, getting in and out.</summary>
    public class CrewTest : MonoBehaviour
    {
        public string shots = "crew"; Vector3 o; Camera cam; PlayerController pl;
        IEnumerator Shot(string n, Vector3 from, Vector3 at) { cam.transform.position = from; cam.transform.LookAt(at); cam.fieldOfView = 40f; yield return null; yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(shots + "_" + n + ".png"); yield return null; yield return null; }
        static void Log(string s) { Debug.Log("[QA crew] " + s); }
        static GameObject Slab(Vector3 p, Vector3 s) { GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = p; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Concrete; return g; }
        Vehicle Put(string id, Vector3 p, float yaw) { Vehicle v = VehicleFactory.Spawn(id, o + p, yaw, false, true); v.hold = true; v.cruise = true; return v; }
        bool Fire(Vehicle v, Vector3 from, Vector3 at, string gun, string what)
        {
            WeaponDef w = null; foreach (WeaponDef d in GameData.Weapons) if (d.id == gun) w = d; Vector3 end = at;
            bool hit = CarShot.Fire(v, from, (at - from).normalized, w.range, w, pl.gameObject, true, ref end);
            Log(what + " " + gun + " hit=" + hit + " end=" + v.transform.InverseTransformPoint(end).ToString("0.00") + " crew=" + (v.crew != null ? v.crew.State : "-") + " flats=" + v.FlatTyres + " hp=" + v.health.ToString("0") + " loose=" + v.Loose + " " + (v.body != null ? v.body.GlassState : "old")); return hit;
        }
        Vector3 Head(Vehicle v, int seat) { Transform t = v.body != null ? v.body.Car : v.transform; return t.TransformPoint(v.body.SeatLocal(seat) + (Vector3.up * 0.68f - Vector3.forward * 0.17f) * v.body.SeatScale); }

        IEnumerator Start()
        {
            pl = GameManager.I.Player; o = pl.transform.position + new Vector3(0f, 80f, 0f); cam = Camera.main; GameManager.I.SetWanted(0);
            Slab(o + new Vector3(0f, -0.5f, 30f), new Vector3(120f, 1f, 200f)); Slab(o + new Vector3(0f, 3f, 80f), new Vector3(120f, 6f, 1f)); Slab(o + new Vector3(-50f, 3f, 30f), new Vector3(1f, 6f, 100f));
            pl.Teleport(o + new Vector3(-8f, 0.1f, -20f), 0f); yield return new WaitForSeconds(0.5f);
            if (CameraRig.Instance != null) CameraRig.Instance.enabled = false;
            string[] ids = { "sedan", "taxi", "police", "luxury", "coupe", "super", "sport", "suv", "minivan", "pickup", "truck", "ambulance", "firetruck" }; List<Vehicle> vs = new List<Vehicle>();
            for (int i = 0; i < ids.Length; i++) vs.Add(Put(ids[i], new Vector3(-24f + i * 4f, 0.1f, 0f), 0f));
            yield return new WaitForSeconds(1.5f);
            foreach (Vehicle v in vs) Log(v.def.id + " crew=" + (v.crew != null ? v.crew.State : "NONE") + " body=" + (v.body != null));
            for (int i = 0; i < vs.Count; i++) { Vector3 p = vs[i].transform.position; yield return Shot("a" + i.ToString("00") + ids[i], p + new Vector3(-1.5f, 1.9f, vs[i].def.length * 0.5f + 2.2f), p + new Vector3(0f, 1.1f, 0f)); }
            for (int i = 1; i < vs.Count; i++) Destroy(vs[i].gameObject);
            yield return new WaitForSeconds(0.3f);
            Vehicle s = vs[0]; Vector3 c = s.transform.position, L = new Vector3(-5f, 1.5f, 0f);
            Fire(s, c + new Vector3(-5f, 2.4f, 0f), c + new Vector3(0f, 2.2f, 0f), "pistol", "over the roof");
            Fire(s, c + new Vector3(-5f, 1.2f, 1.8f), c + new Vector3(0f, 0.95f, 1.8f), "pistol", "wing");
            for (int i = 0; i < 3; i++) Fire(s, c + new Vector3(-5f, 1.3f, 0.2f * i - 1.2f), c + new Vector3(0f, 0.3f, 0.2f * i - 1.2f), "ak47", "door");
            Fire(s, c + new Vector3(-5f, 1.2f, 1.36f), c + new Vector3(-0.8f, 0.33f, 1.36f), "pistol", "front left tyre");
            Fire(s, c + new Vector3(0.5f, 1.6f, 6f), c + new Vector3(0.45f, 1.05f, 0f), "pistol", "windscreen");
            yield return Shot("b1", c + new Vector3(-3.4f, 1.6f, 4f), c + new Vector3(0f, 0.8f, 0.3f));
            Fire(s, c + L, Head(s, 0), "pistol", "driver head"); yield return new WaitForSeconds(0.1f); yield return Shot("b2", c + new Vector3(-3f, 1.7f, 2f), c + new Vector3(0f, 0.9f, 0f));
            float t = 0f; int k = 0; while (t < 11f) { t += Time.deltaTime; Vector3 p = s.transform.position; cam.transform.position = p + new Vector3(-7f, 4.5f, -9f); cam.transform.LookAt(p); if (t > k * 1.1f) { Log("loose t=" + t.ToString("0.0") + " pos=" + (p - o).ToString("0.0") + " kmh=" + s.SpeedKmh.ToString("0") + " loose=" + s.Loose + " gone=" + s.DriverGone + " hp=" + s.health.ToString("0") + " crew=" + (s.crew != null ? s.crew.State : "-")); if (k % 2 == 1) ScreenCapture.CaptureScreenshot(shots + "_c" + k + ".png"); k++; } yield return null; }
            // a full car: driver shot from behind, passengers run
            CarCrew.QaPeople = 4; Vehicle m = Put("suv", new Vector3(10f, 0.1f, 0f), 0f); yield return new WaitForSeconds(0.4f); CarCrew.QaPeople = 0;
            c = m.transform.position; yield return Shot("d0", c + new Vector3(-3.2f, 1.9f, 2.6f), c + new Vector3(0f, 1.1f, -0.3f)); yield return Shot("d1", c + new Vector3(3.4f, 1.8f, -1.2f), c + new Vector3(0f, 1.1f, -0.4f));
            Fire(m, c + new Vector3(5f, 1.9f, -0.9f), Head(m, 3), "ak47", "back right"); Fire(m, c + new Vector3(-5f, 1.8f, 0f), m.transform.TransformPoint(new Vector3(-0.4f, 0.95f, -0.05f)), "sniper", "driver through the door");
            for (t = 0f; t < 8f; t += Time.deltaTime) { Vector3 p = m.transform.position; cam.transform.position = p + new Vector3(6f, 4f, -8f); cam.transform.LookAt(p); yield return null; }
            Log("suv after crew=" + (m.crew != null ? m.crew.State : "-") + " pos=" + (m.transform.position - o)); yield return Shot("d2", m.transform.position + new Vector3(7f, 4f, -7f), m.transform.position);
            // bike
            Vehicle b = Put("motorcycle", new Vector3(-14f, 0.1f, 0f), 0f); yield return new WaitForSeconds(0.4f); c = b.transform.position; Fire(b, c + new Vector3(-5f, 1.4f, -0.1f), c + new Vector3(0f, 1.2f, -0.05f), "ak47", "rider"); Fire(b, c + new Vector3(-5f, 1.4f, -0.1f), c + new Vector3(0f, 1.2f, -0.05f), "ak47", "rider"); Log("rider left=" + (b.rider != null)); yield return new WaitForSeconds(0.5f); yield return Shot("e0", c + new Vector3(-4f, 2f, 3f), c); Destroy(b.gameObject);
            // the real trigger: camera, weapon, spread and all
            pl.Combat.AddWeapon("ak47", 120, true); GameManager.I.SetWanted(0);
            for (int round = 0; round < 3; round++)
            {
                Vehicle r = Put(round == 0 ? "coupe" : round == 1 ? "pickup" : "sedan", new Vector3(-14f, 0.1f, 0f), 0f); yield return new WaitForSeconds(0.4f); c = r.transform.position; pl.Teleport(c + new Vector3(-9f, 0f, -3f), 90f); yield return new WaitForSeconds(0.3f);
                for (int i = 0; i < 5; i++)
                {
                    cam.transform.position = c + new Vector3(-7f, 1.7f, -0.5f); cam.transform.LookAt(round == 1 ? r.transform.TransformPoint(new Vector3(-0.85f, 0.4f, 1.66f)) : round == 2 ? c + new Vector3(0f, 3.4f, 0f) : Head(r, 0));
                    pl.Combat.TryFire(true); yield return new WaitForSeconds(0.2f);
                }
                Log("trigger " + r.def.id + " crew=" + (r.crew != null ? r.crew.State : "-") + " flats=" + r.FlatTyres + " hp=" + r.health.ToString("0") + " loose=" + r.Loose + " " + r.body.GlassState); Destroy(r.gameObject); yield return null;
            }
            // taking a car from somebody, and getting out again
            int stars = GameManager.I.Wanted; GameManager.I.SetWanted(0);
            foreach (string id in new[] { "sedan", "motorcycle" })
            {
                Vehicle q = Put(id, new Vector3(-14f, 0.1f, -14f), 0f); q.hold = true; yield return new WaitForSeconds(0.5f); c = q.transform.position; pl.Teleport(c + new Vector3(-2.4f, 0f, 1f), 90f); yield return new WaitForSeconds(0.3f);
                pl.BeginEnterVehicle(q); int f = 0; for (t = 0f; t < 4.4f; t += Time.deltaTime) { cam.transform.position = c + new Vector3(-4.2f, 2.1f, 3.2f); cam.transform.LookAt(c + new Vector3(-0.3f, 0.9f, 0f)); if (t > f * 0.22f) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(shots + "_f" + id + f.ToString("00") + ".png"); f++; } yield return null; }
                Log("hips above seat " + (pl.Avatar.hips.position.y - (q.body.HasSeat ? q.body.Seat.y : q.transform.position.y)).ToString("0.00") + " head y=" + (pl.Avatar.head.position.y - c.y).ToString("0.00")); Log(id + " taken=" + (pl.CurrentVehicle == q) + " stars=" + GameManager.I.Wanted);
                pl.ExitCurrentVehicle(); f = 0; for (t = 0f; t < 1.8f; t += Time.deltaTime) { cam.transform.position = c + new Vector3(-4.2f, 2.1f, 3.2f); cam.transform.LookAt(c + new Vector3(-0.3f, 0.9f, 0f)); if (t > f * 0.2f) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(shots + "_g" + id + f.ToString("00") + ".png"); f++; } yield return null; }
                Log(id + " out=" + (pl.CurrentVehicle == null) + " scripted=" + pl.Scripted + " avatar=" + pl.Avatar.transform.localPosition + " pos=" + (pl.transform.position - c) + " doorless"); Destroy(q.gameObject); yield return new WaitForSeconds(0.3f);
            }
            int moving = 0, manned = 0; foreach (Vehicle v in Vehicle.All) if (v != null && v.isAI && !v.def.boat && v.air == null) { moving++; if (v.crew != null || v.rider != null) manned++; }
            Log("street: self-driving=" + moving + " with people=" + manned); Log("DONE");
        }
    }


    /// <summary>QA: -vcSenaryo=file plays a list of steps in any city, -vcSenaryoOut=folder gets the pictures. One step a line: "command argument argument".</summary>
    public class Senaryo : MonoBehaviour
    {
        public string file, dir = ".";
        static float N(string s) { return float.Parse(s, System.Globalization.CultureInfo.InvariantCulture); }
        int errors; void OnLog(string c, string s, LogType t) { if (t == LogType.Exception || t == LogType.Error) errors++; }
        IEnumerator Start()
        {
            Application.logMessageReceived += OnLog; GameManager g = GameManager.I; Vehicle car = null; Pedestrian man = null; while (g == null || g.Phase != GamePhase.Playing || g.Player == null) { yield return null; g = GameManager.I; } yield return new WaitForSecondsRealtime(2.5f);
            foreach (string raw in System.IO.File.ReadAllLines(file))
            {
                string[] q = raw.Trim().Split(' '); if (q[0].Length == 0 || q[0][0] == '#') continue; while (q[0] != "bekle" && (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing || GameManager.I.Player == null) || GameManager.I == null || GameManager.I.Player == null) yield return null; g = GameManager.I; PlayerController pl = g.Player; CameraRig cam = CameraRig.Instance; Vector3 me = pl.transform.position, fo = pl.transform.forward;
                switch (q[0])
                {
                    case "bekle": yield return new WaitForSecondsRealtime(N(q[1])); break;
                    case "resim": yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(dir + "/" + q[1] + ".png"); yield return null; yield return null; break;
                    case "nerede": Debug.Log("[Senaryo] nerede " + me + " yerel=" + (me - NomiCity.Offset) + " sehir=" + GameManager.CityName + " evre=" + g.Phase + " can=" + g.Health + " LAkurulu=" + (g.City != null && g.City.Built) + " bellek=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + "MB hata=" + errors); break;
                    case "harita": ViceCityBootstrap.I.UI.Map.Open(); yield return null; if (q.Length > 1) ViceCityBootstrap.I.UI.Map.QaView(N(q[1]), q.Length > 3 ? new Vector3(N(q[2]), 0f, N(q[3])) : me); yield return new WaitForSecondsRealtime(0.4f); break;
                    case "haritakapat": ViceCityBootstrap.I.UI.Map.Close(); break;
                    case "rota": Waypoint.Set(NomiCity.On ? NomiCity.Offset + new Vector3(-N(q[1]), 0f, -N(q[2])) : new Vector3(N(q[1]), 0f, N(q[2]))); yield return new WaitForSecondsRealtime(0.5f); { float l = 0f; List<Vector3> r = Waypoint.Route; for (int i = 1; r != null && i < r.Count; i++) l += Vector3.Distance(r[i - 1], r[i]); Debug.Log("[Senaryo] rota nokta=" + (r != null ? r.Count : 0) + " boy=" + l.ToString("0") + " kus=" + Vector3.Distance(me, Waypoint.Target).ToString("0")); } break;
                    case "telefon": g.Phone.Open(); if (q.Length > 1) g.Phone.SetApp(q[1]); yield return new WaitForSecondsRealtime(1.2f); break;
                    case "telefonkapat": g.Phone.Close(); yield return new WaitForSecondsRealtime(0.6f); break;
                    case "sohbet": if (ChatUI.I != null) ChatUI.I.Open(); break;
                    case "goz": cam.FirstPerson = q[1] == "1"; pl.Avatar.SetFirstPerson(cam.FirstPerson); yield return new WaitForSecondsRealtime(0.4f); break;
                    case "bak": cam.Yaw = N(q[1]); cam.Pitch = N(q[2]); break;
                    case "silah": pl.Combat.AddWeapon(q[1], 90, true); pl.Combat.Equip(q[1]); yield return new WaitForSecondsRealtime(0.4f); break;
                    case "nisan": GInput.SetAim(q[1] == "1"); yield return new WaitForSecondsRealtime(0.6f); break;
                    case "git": pl.Teleport(NomiCity.On ? NomiCity.Offset + new Vector3(-N(q[1]), q.Length > 3 ? N(q[3]) : 0.5f, -N(q[2])) : new Vector3(N(q[1]), N(q[2]), N(q[3])), q.Length > 4 ? N(q[4]) : 0f); g.LastSafePosition = pl.transform.position; yield return new WaitForSecondsRealtime(0.8f); break;
                    case "ol": g.DamagePlayer(99999f, "deneme"); break;
                    case "tutukla": Justice.I.Tase(me + Vector3.forward * 3f, 3f); yield return new WaitForSecondsRealtime(1f); Justice.I.BeginArrest(q.Length > 1 && q[1] == "hapis"); break;
                    case "yildiz": g.SetWanted((int)N(q[1])); break;
                    case "hava": WeatherSystem.I.Force((WeatherType)System.Enum.Parse(typeof(WeatherType), q[1])); break;
                    case "saat": g.DayNight.SetTime(N(q[1])); break;
                    case "araba": car = VehicleFactory.Spawn(q[1], me + fo * 4f + Vector3.up * 0.3f, pl.transform.eulerAngles.y + (q.Length > 2 ? N(q[2]) : 90f), false, false); yield return new WaitForSecondsRealtime(0.8f); break;
                    case "radyo": { AudioManager au = AudioManager.I; au.ChooseStation(int.Parse(q[1])); yield return new WaitForSecondsRealtime(4f); AudioSource on = null; foreach (AudioSource s in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude)) if (s.isPlaying && s.clip != null && s.clip.length > 60f && s.volume > 0.01f) on = s; float[] d = new float[1024]; float m = 0f; for (int k = 0; k < 90 && on != null; k++) { on.GetOutputData(d, 0); foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v)); yield return null; } Debug.Log("[Senaryo] radyo " + au.CurrentStation + "/" + string.Join(",", AudioManager.Stations) + (on != null ? " caliyor " + on.time.ToString("0.0") + "/" + on.clip.length.ToString("0") + " s ses=" + m.ToString("0.000") : " sessiz")); RadioWheelUI.QaHold = q.Length > 2; if (q.Length > 2) ViceCityBootstrap.I.UI.Radio.QaOpen(); } break;
                    case "bin": pl.EnterVehicle(car); yield return new WaitForSecondsRealtime(0.6f); Debug.Log("[Senaryo] bin " + (car == null ? "araba yok" : car.name + " canli=" + car.IsAlive + " yer=" + (car.transform.position - me)) + " icinde=" + (pl.CurrentVehicle != null)); break;
                    case "imzala": Justice.I.QaSign(); break;
                    case "uzak": { string t = ""; foreach (RemotePlayer rp in NetSession.I.Remotes) if (rp != null) t += " " + rp.transform.position.ToString("0"); int cp = 0, pp = 0; float near = 9999f; foreach (PedProxy x in FindObjectsByType<PedProxy>()) { pp++; near = Mathf.Min(near, Vector3.Distance(x.transform.position, GameManager.I.Player.transform.position)); } foreach (CarProxy x in FindObjectsByType<CarProxy>()) cp++; Debug.Log("[Senaryo] uzak ben " + GameManager.I.Player.transform.position.ToString("0") + " nomi " + NomiCity.On + " arkadas" + t + " insan " + pp + " en yakin " + near.ToString("0") + " araba " + cp + " bizim araclar " + (TrafficSystem.I != null ? TrafficSystem.I.traffic.Count : 0)); } break;
                    case "sehir": Debug.Log("[Senaryo] sehir " + ViceCityBootstrap.I.SwitchOnline(q[1] == "nomi")); break;
                    case "vapur": { Ferry fy = OrtakoyMap.PlayerInside ? Ferry.InOrtakoy : Ferry.InLosAngeles; if (q[1] == "bin") fy.QaBoard(new Vector3(0f, 4.7f, 9.4f), true); else fy.QaPirate(q[1]); } break;
                    case "ulasim": NomiCity.QaBus(q[1], q[2]); break;
                    case "hava2": NomiAir.Qa(q); break;
                    case "sor": ReplyPrompt.Offer(pl, "Bir", "İki", q.Length > 1 ? null : "Üç", i => Debug.Log("[Senaryo] cevap " + i), 12f); break;
                    case "secenek": ReplyPrompt.QaPick(int.Parse(q[1])); break;
                    case "oyuncak": NomiNorth.QaChoice = q.Length > 2 ? int.Parse(q[2]) : 0; NomiNorth.QaBoss = q.Length < 4; NomiNorth.I.QaRide(q[1]); break;
                    case "in": pl.ForceExitVehicle(); yield return new WaitForSecondsRealtime(1.6f); break;
                    case "yolcu": { GameObject tw = CharacterSwitch.Twin; CharacterRig tr = tw != null ? tw.GetComponentInChildren<CharacterRig>(true) : null; if (tr != null && car != null) { tw.SetActive(true); foreach (Collider c in tw.GetComponentsInChildren<Collider>()) c.enabled = false; CarBody.SitIn(car.body, tw.transform, tr, 1); } else Debug.Log("[Senaryo] ikiz yok"); break; }
                    case "kapi": if (car != null) car.body.LeaveDoor(74f); break;
                    case "duvarsil": foreach (GameObject w in FindObjectsByType<GameObject>()) if (w.name == "QaDuvar") Destroy(w); break;
                    case "hiz": { car.rb.linearVelocity = car.transform.TransformDirection(new Vector3(q.Length > 3 ? N(q[3]) : 0f, 0f, N(q[1]))); float t = 0f, len = N(q[2]); while (t < len) { t += Time.deltaTime; Vector3 v = car.transform.InverseTransformDirection(car.rb.linearVelocity); if (q.Length > 4 && Mathf.Abs(v.z) > 0.5f) car.rb.linearVelocity = car.transform.TransformDirection(new Vector3(0f, v.y, N(q[1]))); yield return null; } if (car.body != null) Debug.Log("[Senaryo] araba " + car.body.BitState + " cam " + car.body.GlassState + " can=" + car.health.ToString("0")); break; }
                    case "yan": cam.Yaw = car.transform.eulerAngles.y + N(q[1]); cam.Pitch = N(q[2]); yield return new WaitForSecondsRealtime(0.7f); break;
                    case "tamir": car.Repair(9999f); Debug.Log("[Senaryo] tamir " + car.body.BitState); break;
                    // fps seconds [name]: frame time on the processor, draw calls and triangles;  kapat Type | ac Type: switches every script of a kind off or on
                    case "fps":
                    {
                        string[] rn = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" }; Unity.Profiling.ProfilerRecorder[] rc = new Unity.Profiling.ProfilerRecorder[rn.Length]; for (int ri = 0; ri < rn.Length; ri++) rc[ri] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, rn[ri]);
                        Unity.Profiling.ProfilerRecorder mt = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "CPU Main Thread Frame Time"), rt = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "CPU Render Thread Frame Time"), gt = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "GPU Frame Time");
                        int tf = Application.targetFrameRate, vs = QualitySettings.vSyncCount; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0; yield return new WaitForSecondsRealtime(0.5f); List<float> ms = new List<float>(); double[] su = new double[rn.Length]; double sm = 0, sr = 0, sg = 0; float t0 = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - t0 < N(q[1])) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); for (int ri = 0; ri < rn.Length; ri++) su[ri] += rc[ri].LastValue; sm += mt.LastValue; sr += rt.LastValue; sg += gt.LastValue; }
                        ms.Sort(); float av = 0f; foreach (float m0 in ms) av += m0; av /= ms.Count; string o0 = ""; for (int ri = 0; ri < rn.Length; ri++) { o0 += " " + rn[ri].Split(' ')[0] + "=" + (su[ri] / ms.Count).ToString("0"); rc[ri].Dispose(); } mt.Dispose(); rt.Dispose(); gt.Dispose();
                        Debug.Log("[Fps] " + (q.Length > 2 ? q[2] : "-") + " ort=" + av.ToString("0.00") + "ms yuzde95=" + ms[(int)(ms.Count * 0.95f)].ToString("0.0") + " ana=" + (sm / ms.Count / 1e6).ToString("0.00") + " cizim=" + (sr / ms.Count / 1e6).ToString("0.00") + " gpu=" + (sg / ms.Count / 1e6).ToString("0.00") + o0 + " olcek=" + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).renderScale.ToString("0.00")); Application.targetFrameRate = tf; QualitySettings.vSyncCount = vs; break;
                    }
                    case "gezi": SpeedTour.Qa(); yield return new WaitForSecondsRealtime(3f); while (SpeedTour.On) yield return null; yield return new WaitForSecondsRealtime(0.6f); break;
                    case "sorun": Debug.Log("[Sorun] " + ProblemReport.Text("deneme").Replace('\n', '~')); break;
                    case "bellek":
                    {
                        if (q.Length > 1) { yield return Resources.UnloadUnusedAssets(); System.GC.Collect(); }
                        string ot = ""; System.Action<string, UnityEngine.Object[]> mk = (bn, os) => { long sum = 0; Dictionary<string, int> cnt = new Dictionary<string, int>(); foreach (UnityEngine.Object o1 in os) { if (o1 == null) continue; sum += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o1); int c1; cnt.TryGetValue(o1.name, out c1); cnt[o1.name] = c1 + 1; } string gr = ""; foreach (KeyValuePair<string, int> kv in cnt) { int w0; NpcLifeTest.memWas.TryGetValue(bn + kv.Key, out w0); if (NpcLifeTest.memWas.Count > 0 && kv.Value - w0 > 4) gr += " " + kv.Key + "+" + (kv.Value - w0); NpcLifeTest.memNow[bn + kv.Key] = kv.Value; } ot += " " + bn + "=" + os.Length + "/" + (sum >> 20) + "MB" + (gr.Length > 500 ? gr.Substring(0, 500) : gr); };
                        NpcLifeTest.memNow.Clear(); mk("Doku", Resources.FindObjectsOfTypeAll<Texture>()); mk("Mesh", Resources.FindObjectsOfTypeAll<Mesh>()); mk("Mat", Resources.FindObjectsOfTypeAll<Material>()); mk("Ses", Resources.FindObjectsOfTypeAll<AudioClip>()); mk("Nesne", Resources.FindObjectsOfTypeAll<GameObject>());
                        NpcLifeTest.memWas = new Dictionary<string, int>(NpcLifeTest.memNow); Debug.Log("[Bellek] t=" + Time.realtimeSinceStartup.ToString("0") + " toplam=" + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20) + " ayrilan=" + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20) + " mono=" + (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20) + "/" + (UnityEngine.Profiling.Profiler.GetMonoHeapSizeLong() >> 20) + ot); break;
                    }
                    case "kapat": case "ac": { int kn = 0; foreach (MonoBehaviour kb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude)) if (kb != this && (kb.GetType().Name == q[1] || q[1] == "hepsi" && kb.GetType().Namespace == "ViceCity")) { kb.enabled = q[0] == "ac"; kn++; } Debug.Log("[Fps] " + q[0] + " " + q[1] + " " + kn); break; }
                    case "say": { Dictionary<string, int> kd = new Dictionary<string, int>(); foreach (MonoBehaviour kb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude)) if (kb.enabled) { string kt = kb.GetType().Name; int kc; kd.TryGetValue(kt, out kc); kd[kt] = kc + 1; } List<string> kl = new List<string>(); foreach (KeyValuePair<string, int> kv in kd) if (kv.Value > 5) kl.Add(kv.Key + ":" + kv.Value); Debug.Log("[Fps] betik " + string.Join(" ", kl.ToArray()) + " | renderer " + FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Length + " collider " + FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Length + " canvas " + FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Length + " rb " + FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude).Length); break; }
                    case "insan": man = ViceCityBootstrap.I.Npcs.SpawnCivilian(me + fo * N(q[1])); yield return new WaitForSecondsRealtime(0.8f); break;
                    case "it": if (man != null) { Vector3 v = pl.transform.TransformDirection(new Vector3(N(q[1]), N(q[2]), N(q[3]))); man.Knockdown(v, pl.transform.right * (q.Length > 4 ? N(q[4]) : 1f)); } break;
                    case "poz": { Ragdoll rd = man != null ? man.GetComponentInChildren<Ragdoll>() : null; Debug.Log("[Senaryo] poz " + (rd != null ? rd.ActiveTime.ToString("0.0") + " sakin=" + rd.StillTime.ToString("0.0") + " tutunma=" + rd.Grips + " ayakta=" + rd.Standing + " kalca=" + (rd.HipsPosition.y - me.y).ToString("0.00") + " " + rd.Active + " " + rd.Pose : "yok")); break; }
                    case "zemin": { GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube); w.name = "QaZemin"; stage = me + Vector3.up * 80f; w.transform.position = stage + Vector3.down * 0.5f; w.transform.localScale = new Vector3(120f, 1f, 120f); w.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Concrete; pl.Teleport(stage + Vector3.up * 0.2f, 0f); g.LastSafePosition = stage; yield return new WaitForSecondsRealtime(0.8f); break; }
                    case "kamera": eyeOn = q.Length > 6; if (eyeOn) { eyeAt = new Vector3(N(q[1]), N(q[2]), N(q[3])); eyeTo = new Vector3(N(q[4]), N(q[5]), N(q[6])); eyeBody = q.Length > 7 && q[7] == "araba" && car != null ? car.transform : null; } if (cam != null) cam.enabled = !eyeOn; break;
                    // uc x y z  lx ly lz  X Y Z  LX LY LZ  seconds name: a smooth flight, every picture kept as a jpg (30 a second, 1920x1080, no text on it)
                    case "uc":
                    {
                        if (cam != null) cam.enabled = false; eyeOn = false; Camera m = Camera.main; float[] f = new float[13]; for (int i = 0; i < 13; i++) f[i] = N(q[i + 1]); int fr = Mathf.RoundToInt(f[12] * 30f); string to = dir + "/" + q[14]; System.IO.Directory.CreateDirectory(to);
                        Vector3 a = new Vector3(f[0], f[1], f[2]), la = new Vector3(f[3], f[4], f[5]), b = new Vector3(f[6], f[7], f[8]), lb = new Vector3(f[9], f[10], f[11]); float[] none = new float[32]; QualitySettings.lodBias = 8f; QualitySettings.shadowDistance = 420f; foreach (GameObject rb in FindObjectsByType<GameObject>(FindObjectsInactive.Exclude)) if (rb.name == "Rainbow") rb.SetActive(false);
                        RenderTexture view = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); view.Create(); Texture2D pic = new Texture2D(1920, 1080, TextureFormat.RGB24, false); float fov = m.fieldOfView; m.fieldOfView = 50f; m.targetTexture = view; Time.captureFramerate = 30; int warm = fr > 30 ? 45 : 90;
                        for (int i = -warm; i < fr; i++)
                        {
                            float k = Mathf.Clamp01(i / (float)Mathf.Max(1, fr - 1)); m.transform.position = Vector3.Lerp(a, b, k); m.transform.LookAt(Vector3.Lerp(la, lb, k)); m.fieldOfView = 50f; m.farClipPlane = 5200f; m.layerCullDistances = none; yield return new WaitForEndOfFrame(); if (i < 0) continue;
                            RenderTexture.active = view; pic.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); pic.Apply(); RenderTexture.active = null; System.IO.File.WriteAllBytes(to + "/f" + i.ToString("0000") + ".jpg", pic.EncodeToJPG(94));
                        }
                        Time.captureFramerate = 0; m.targetTexture = null; m.fieldOfView = fov; Destroy(view); Destroy(pic); Debug.Log("[Senaryo] uc " + q[14] + " " + fr); break;
                    }
                    case "kis": if (WinterFun.I != null) yield return WinterFun.I.Qa(q, man); break;   // kis top | agac | goster | kir | adam
                    case "faz": yield return Faz(N(q[1]), q.Length > 2 ? q[2] : ""); break;
                    case "teslim": if (man != null) man.QaGiveUp(q.Length > 1 && q[1] == "1"); break;
                    case "grafik": GraphicsMenu.Show(); yield return new WaitForSecondsRealtime(0.4f); foreach (UnityEngine.UI.ScrollRect sr in FindObjectsByType<UnityEngine.UI.ScrollRect>()) sr.verticalNormalizedPosition = N(q[1]); yield return null; break;
                    case "patlat": VFX.Explosion(me + fo * N(q[1]) + Vector3.up * 0.8f, 8f, 10f, false); break;
                    case "komut": yield return SenaryoEk(q); break;
                    default: Debug.Log("[Senaryo] bilinmeyen " + q[0]); break;
                }
            }
            Debug.Log("[Senaryo] bitti hata=" + errors); yield return new WaitForSecondsRealtime(0.4f); Application.Quit();
        }
        Vector3 stage; bool eyeOn; Vector3 eyeAt, eyeTo; Transform eyeBody;
        void LateUpdate() { if (!eyeOn) return; Camera c = Camera.main; if (c == null) return; Vector3 o = eyeBody != null ? eyeBody.position : stage; c.transform.position = o + eyeAt; c.transform.rotation = Quaternion.LookRotation(eyeTo - eyeAt); c.fieldOfView = 45f; }
        /// <summary>QA: how long every phase of a frame takes on the main thread (works in the finished game too).</summary>
        static double[] fazT; static string[] fazN; static long fazA;
        struct FazBas { } struct FazSon { }
        IEnumerator Faz(float sec, string name)
        {
            UnityEngine.LowLevel.PlayerLoopSystem old = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop(), root = old; List<string> names = new List<string>(); root.subSystemList = (UnityEngine.LowLevel.PlayerLoopSystem[])old.subSystemList.Clone();
            for (int i = 0; i < root.subSystemList.Length; i++)
            {
                UnityEngine.LowLevel.PlayerLoopSystem s = root.subSystemList[i]; if (s.subSystemList == null) continue; List<UnityEngine.LowLevel.PlayerLoopSystem> l = new List<UnityEngine.LowLevel.PlayerLoopSystem>();
                foreach (UnityEngine.LowLevel.PlayerLoopSystem c in s.subSystemList) { int id = names.Count; names.Add((s.type != null ? s.type.Name : "?") + "." + (c.type != null ? c.type.Name : "?")); l.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(FazBas), updateDelegate = () => fazA = System.Diagnostics.Stopwatch.GetTimestamp() }); l.Add(c); l.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(FazSon), updateDelegate = () => fazT[id] += System.Diagnostics.Stopwatch.GetTimestamp() - fazA }); }
                s.subSystemList = l.ToArray(); root.subSystemList[i] = s;
            }
            fazN = names.ToArray(); fazT = new double[fazN.Length]; int vs = QualitySettings.vSyncCount, tf = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(root); yield return null; System.Array.Clear(fazT, 0, fazT.Length); int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < sec) yield return null; int n = Mathf.Max(1, Time.frameCount - f0); float all = (Time.realtimeSinceStartup - t0) * 1000f / n;
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(old); QualitySettings.vSyncCount = vs; Application.targetFrameRate = tf; List<int> o = new List<int>(); for (int i = 0; i < fazN.Length; i++) o.Add(i); o.Sort((a, b) => fazT[b].CompareTo(fazT[a])); string r = ""; for (int i = 0; i < 12 && i < o.Count; i++) r += "  " + fazN[o[i]] + "=" + (fazT[o[i]] * 1000.0 / System.Diagnostics.Stopwatch.Frequency / n).ToString("0.00"); Debug.Log("[Faz] " + name + " kare=" + all.ToString("0.0") + "ms" + r);
        }
        IEnumerator SenaryoEk(string[] q)
        {
            GameManager g = GameManager.I;
            if (q[1] == "ev") { yield return BigHome.Qa(q); yield break; }
            if (q[1] == "hud") { foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include)) c.enabled = N(q[2]) > 0f; yield break; }   // clean pictures
            // gorunen: what the camera draws, by shader and by kind of thing
            if (q[1] == "gorunen")
            {
                Dictionary<string, Vector2Int> by = new Dictionary<string, Vector2Int>(); long tris = 0; int n = 0; HashSet<Material> mats = new HashSet<Material>();
                foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                {
                    if (!r.enabled || !r.isVisible) continue; MeshFilter f = r.GetComponent<MeshFilter>(); SkinnedMeshRenderer s = r as SkinnedMeshRenderer; Mesh m = f != null ? f.sharedMesh : s != null ? s.sharedMesh : null; int t = 0; if (m != null) for (int i = 0; i < m.subMeshCount; i++) t += (int)(m.GetIndexCount(i) / 3); n += r.sharedMaterials.Length; tris += t;
                    foreach (Material x in r.sharedMaterials) if (x != null) mats.Add(x); Transform top = r.transform; string path = r.name; List<string> up = new List<string>(); while (top.parent != null) { top = top.parent; up.Insert(0, top.name); } if (up.Count > 0) path = string.Join(">", up.GetRange(0, Mathf.Min(up.Count, q.Length > 2 ? (int)N(q[2]) : 1)).ToArray()); string a = "S:" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "-"), b = "K:" + path + "/" + (m != null ? new string(System.Array.FindAll(m.name.ToCharArray(), c => !char.IsDigit(c))) : r.GetType().Name); foreach (string k in new[] { a, b }) { Vector2Int v; by.TryGetValue(k, out v); by[k] = new Vector2Int(v.x + r.sharedMaterials.Length, v.y + t); }
                }
                List<string> l = new List<string>(by.Keys); l.Sort((x, y) => by[y].y.CompareTo(by[x].y)); string o = ""; for (int i = 0; i < l.Count && i < 26; i++) o += "\n   " + l[i] + " cizim=" + by[l[i]].x + " ucgen=" + by[l[i]].y / 1000 + "K"; l.Sort((x, y) => by[y].x.CompareTo(by[x].x)); o += "\n  -- cizime gore"; for (int i = 0; i < l.Count && i < 40; i++) o += "\n   " + l[i] + " cizim=" + by[l[i]].x + " ucgen=" + by[l[i]].y / 1000 + "K"; Debug.Log("[Gorunen] cizim=" + n + " ucgen=" + tris / 1000 + "K malzeme=" + mats.Count + o); yield break;
            }
            if (q[1] == "lodlar")
            {
                Dictionary<string, int> c = new Dictionary<string, int>(); Dictionary<string, string> d = new Dictionary<string, string>(); HashSet<string> pairs = new HashSet<string>(); int inst = 0; long low = 0, mem = 0; HashSet<Mesh> ms = new HashSet<Mesh>();
                foreach (LODGroup x in FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude))
                {
                    LOD[] l = x.GetLODs(); string n = x.name.Split(' ')[0], s = ""; int k; c.TryGetValue(n, out k); c[n] = k + 1; for (int i = 0; i < l.Length; i++) { int t = 0, su = 0; long v = 0; foreach (Renderer r in l[i].renderers) { MeshFilter f = r != null ? r.GetComponent<MeshFilter>() : null; if (f == null || f.sharedMesh == null) continue; for (int j = 0; j < f.sharedMesh.subMeshCount; j++) { t += (int)(f.sharedMesh.GetIndexCount(j) / 3); su++; if (i == l.Length - 1) pairs.Add(f.sharedMesh.name + j + r.sharedMaterials[Mathf.Min(j, r.sharedMaterials.Length - 1)].name); } v += f.sharedMesh.vertexCount; if (i == l.Length - 1) { low += f.sharedMesh.vertexCount; if (ms.Add(f.sharedMesh)) mem += f.sharedMesh.vertexCount; } } s += " | " + l[i].screenRelativeTransitionHeight.ToString("0.000") + ":" + l[i].renderers.Length + "r " + su + "m " + t + "u " + v + "v"; } d[n] = s + (l[0].renderers.Length > 0 && l[0].renderers[0] != null ? " " + l[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.isReadable : ""); inst++;
                }
                List<string> names = new List<string>(c.Keys); names.Sort((a, b) => c[b].CompareTo(c[a])); string o = "[Lod] grup=" + inst + " dusukNokta=" + low / 1000 + "K tekNokta=" + mem / 1000 + "K cift=" + pairs.Count; foreach (string n in names) o += "\n   " + n + " x" + c[n] + d[n]; Debug.Log(o);
                Dictionary<int, int> h = new Dictionary<int, int>(); Vector3 e = Camera.main.transform.position; foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude)) if (r.enabled && r.isVisible) { int b = (int)(Mathf.Sqrt(r.bounds.SqrDistance(e)) / 50f); int v; h.TryGetValue(b, out v); h[b] = v + r.sharedMaterials.Length; } o = "[Lod] uzaklik"; for (int i = 0; i < 40; i++) if (h.ContainsKey(i)) o += " " + i * 50 + "m=" + h[i]; Transform w = NomiCity.I.transform; o += " kok:"; foreach (Transform t in w) o += " " + t.name + "(" + t.childCount + ")"; Debug.Log(o); yield break;
            }
            // takil [seconds]: long pictures, with the garbage collector's runs
            if (q[1] == "takil")
            {
                float end = Time.unscaledTime + N(q[2]), sum = 0f; int n = 0, gc = System.GC.CollectionCount(0); long mem = System.GC.GetTotalMemory(false), got = 0; string o = ""; List<float> all = new List<float>(); while (Time.unscaledTime < end) { yield return null; float ms = Time.unscaledDeltaTime * 1000f; sum += ms; n++; all.Add(ms); long now = System.GC.GetTotalMemory(false); if (now > mem) got += now - mem; mem = now; }
                all.Sort(); for (int i = 1; i <= 12 && i <= n; i++) o += all[n - i].ToString("0.0") + " "; Debug.Log("[Takil] kare=" + n + " ort=" + (sum / n).ToString("0.00") + " en uzunlar: " + o + " cop=" + (got / 1024 / Mathf.Max(1, n)) + "KB/kare toplama=" + (System.GC.CollectionCount(0) - gc)); yield break;
            }
            // tara: what every kind of script costs per frame at 30 pictures a second (each Update is called once more by hand and timed)
            if (q[1] == "tara")
            {
                Dictionary<string, double> ms = new Dictionary<string, double>(); Dictionary<string, int> many = new Dictionary<string, int>(); System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch(); const int Frames = 25; string[] what = { "Update", "LateUpdate", "FixedUpdate" };
                List<System.Action>[] run = { new List<System.Action>(), new List<System.Action>(), new List<System.Action>() }; List<string>[] who = { new List<string>(), new List<string>(), new List<string>() };
                foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
                {
                    if (b == this || !b.enabled || b.GetType().Namespace != "ViceCity") continue; string n = b.GetType().Name; int c; many.TryGetValue(n, out c); many[n] = c + 1;
                    for (int i = 0; i < 3; i++) { System.Reflection.MethodInfo m = null; for (System.Type t = b.GetType(); t != null && m == null && t != typeof(MonoBehaviour); t = t.BaseType) m = t.GetMethod(what[i], System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly, null, System.Type.EmptyTypes, null); if (m == null || m.ReturnType != typeof(void)) continue; run[i].Add((System.Action)System.Delegate.CreateDelegate(typeof(System.Action), b, m)); who[i].Add(n + (i == 0 ? "" : i == 1 ? "/L" : "/F")); }
                }
                for (int f = 0; f < Frames; f++)
                {
                    yield return null;
                    for (int i = 0; i < 3; i++) for (int j = 0; j < run[i].Count; j++) { if ((MonoBehaviour)run[i][j].Target == null) continue; w.Restart(); try { run[i][j](); } catch (System.Exception) { } double t = w.Elapsed.TotalMilliseconds * (i == 2 ? 0.0333 / Time.fixedDeltaTime : 1.0) / Frames, was; ms.TryGetValue(who[i][j], out was); ms[who[i][j]] = was + t; }
                }
                List<string> names = new List<string>(ms.Keys); names.Sort((x, y) => ms[y].CompareTo(ms[x])); double all = 0; foreach (double d in ms.Values) all += d; string o = ""; for (int i = 0; i < names.Count && i < 34; i++) { int c; many.TryGetValue(names[i].Split('/')[0], out c); o += names[i] + "x" + c + "=" + ms[names[i]].ToString("0.000") + " "; } Debug.Log("[Fps] tara toplam=" + all.ToString("0.00") + "ms: " + o); yield break;
            }
            // 7.7 stage 3
            if (q[1] == "ekstra") { Vehicle v = g.Player.CurrentVehicle; CarExtras x = CarExtras.Of(v); x.rim = (int)N(q[2]); x.film = (int)N(q[3]); x.wing = (int)N(q[4]); x.pipe = (int)N(q[5]); x.plate = q[6].Replace('_', ' '); x.dirt = N(q[7]); x.snow = N(q[8]); x.scratch = N(q[9]); x.Dress(); Debug.Log("[Senaryo] ekstra " + CarExtras.Tunable(v)); }
            if (q[1] == "kiyafet") { string[] w = q[2].Split(','); for (int i = 0; i < 6; i++) Outfit.Put(i, int.Parse(w[i])); Debug.Log("[Senaryo] kiyafet " + Outfit.Mine + " parca=" + g.Player.Avatar.GetComponentsInChildren<OutfitPart>().Length); }
            if (q[1] == "kirala") { SmallRides.Rent(q[2], 0f); yield return new WaitForSecondsRealtime(0.8f); Vehicle v = Vehicle.Nearest(g.Player.transform.position, 5f); Debug.Log("[Senaryo] kirala " + (v != null ? v.def.id : "yok")); if (v != null) g.Player.EnterVehicle(v); }
            if (q[1] == "sur") { Vehicle v = g.Player.CurrentVehicle; Vehicle.QaThrottle = N(q[2]); Vehicle.QaSteer = q.Length > 4 ? N(q[4]) : 0f; Vector3 a = v.transform.position; yield return new WaitForSecondsRealtime(N(q[3])); Debug.Log("[Senaryo] sur " + v.def.id + " hiz=" + v.SpeedKmh.ToString("0") + " yol=" + (v.transform.position - a).magnitude.ToString("0.0") + " lastik=" + v.FlatTyres); Vehicle.QaThrottle = Vehicle.QaSteer = 0f; }
            if (q[1] == "atla") { Parachute.Lent = true; g.Player.Teleport(g.Player.transform.position + Vector3.up * N(q[2]), g.Player.transform.eulerAngles.y); }
            if (q[1] == "parasut") { Parachute.QaOpen = true; yield return null; yield return null; Debug.Log("[Senaryo] parasut acik=" + Parachute.Open + " dusus=" + Parachute.Falling + " y=" + g.Player.transform.position.y.ToString("0.0")); }
            if (q[1] == "indi") Debug.Log("[Senaryo] indi acik=" + Parachute.Open + " y=" + g.Player.transform.position.y.ToString("0.0") + " can=" + g.Health);
            if (q[1] == "barikat") { RoadBlock.QaNow(); yield return new WaitForSecondsRealtime(0.6f); }
            if (q[1] == "is") { CareerSystem.I.Unlock(q[2]); RealJobs.Begin(q[2]); yield return new WaitForSecondsRealtime(1f); Debug.Log("[Senaryo] is " + q[2] + " suruyor=" + RealJobs.Busy + " " + RealJobs.Now); }
            if (q[1] == "arti") yield return NomiPlus.I.Qa(q);
            if (q[1] == "arti7") Debug.Log("[Senaryo] nomi+ " + NomiPlus.I.Qa7(q));
            if (q[1] == "orta7") Debug.Log("[Senaryo] orta+ " + OrtakoyMap.I.Qa7(q));
            if (q[1] == "hikaye7") Debug.Log("[Senaryo] hikaye+ " + StoryMode.I.Qa7(q));
            if (q[1] == "mod") Debug.Log("[Senaryo] mod " + FunModes.Qa(q[2], q.Length > 3 ? N(q[3]) : 0f) + " satir=" + FunModes.Line());
            if (q[1] == "sokak7") Debug.Log("[Senaryo] sokak " + StreetPlus.I.Qa());
            if (q[1] == "bul") { GInput.Tap(KeyCode.M); yield return new WaitForSecondsRealtime(0.6f); Debug.Log("[Senaryo] bul " + g.MapScreen.Find(q[2].Replace('_', ' '))); }
            if (q[1] == "e") { if (N(q[2]) <= 0f) GInput.Tap(KeyCode.E); else { GInput.SetHeld(KeyCode.E, true); yield return new WaitForSecondsRealtime(N(q[2])); GInput.SetHeld(KeyCode.E, false); } }
            if (q[1] == "dukkangir") { foreach (ShopInstance s in g.City.Shops) if (s.kind == ShopKind.Museum && (s.entrance - g.Player.transform.position).sqrMagnitude < 900f) { WalkIns.I.Enter(s); break; } }
            if (q[1] == "hedefe") StoryMode.I.QaNear(N(q[2]));
            if (q[1] == "konteyner") { string[] a = new string[q.Length - 1]; System.Array.Copy(q, 1, a, 0, a.Length); Debug.Log("[Qa] " + ContainerGarage.I.Qa(a)); }
            if (q[1] == "sehirarti") yield return CityPlus.I.Qa(q);
            if (q[1] == "vapurtur") { Ferry f = Ferry.InOrtakoy; f.QaTour(); yield return new WaitForSecondsRealtime(1f); Debug.Log("[Senaryo] vapur " + f.QaInfo); }
            if (q[1] == "film") { FilmHall.QaPlay((int)N(q[2])); yield return new WaitForSecondsRealtime(3f); Debug.Log("[Senaryo] film " + FilmHall.State); }
            if (q[1] == "isbirak") RealJobs.Quit();
            if (q[1] == "oyun") { OnlineFun.Qa(q); yield return new WaitForSecondsRealtime(0.3f); }
            if (q[1] == "hedef") { Vector3 t = Waypoint.HasTarget ? Waypoint.Target : g.Player.transform.position; if (g.Player.CurrentVehicle != null && q.Length > 2) { Vector3 at; float yw; StreetSpot.Lane(t, out at, out yw); Vehicle v = g.Player.CurrentVehicle; if (q[2] == "geri") { at += Quaternion.Euler(0f, yw, 0f) * Vector3.forward * 9f; } v.rb.position = at + Vector3.up * 0.3f; v.rb.rotation = Quaternion.Euler(0f, yw, 0f); v.rb.linearVelocity = Vector3.zero; } else g.Player.Teleport(t + Vector3.up * 0.2f + (q.Length > 2 ? Vector3.back * N(q[2]) : Vector3.zero), 0f); yield return new WaitForSecondsRealtime(0.4f); Debug.Log("[Senaryo] hedef " + t + " is=" + RealJobs.Now + " durum=" + RealJobs.QaLine); }
            if (q[1] == "isarac") { foreach (Vehicle v in Vehicle.All) if (v != null && v.def.id == q[2] && v.claimed && v.driver == null) { g.Player.EnterVehicle(v); break; } yield return new WaitForSecondsRealtime(0.8f); Debug.Log("[Senaryo] isarac " + (g.Player.CurrentVehicle != null)); }
            if (q[1] == "sec") { RealJobs.QaAnswer(); yield return new WaitForSecondsRealtime(0.4f); }
            if (q[1] == "bakis") { RealJobs.QaLook(); yield return null; }
            if (q[1] == "girdukkan") { ShopInstance s = RealJobs.Nearest((ShopKind)System.Enum.Parse(typeof(ShopKind), q[2])); WalkIns.I.Enter(s); yield return new WaitForSecondsRealtime(0.6f); Debug.Log("[Senaryo] girdukkan " + s.name); }
            if (q[1] == "isletme") { Business.Buy(WalkIns.I.Current); WalkIns.I.QaBiz(); yield return null; }
            if (q[1] == "plan") { HeistPlan.Show(); yield return null; }
            if (q[1] == "haftalik") { Weekly.Show(); yield return null; }
            if (q[1] == "kapat") { InteriorManager.I.CloseChoice(); yield return null; }
            if (q[1] == "polisgeldi") { WalkIns.I.RaiseAlarm("deneme"); WalkIns.I.Stall(0.2f); yield return new WaitForSecondsRealtime(1f); }
            if (q[1] == "hapis") { JailBreak.QaPick = (int)N(q[2]); JailBreak.QaWin = q.Length > 3; Justice.I.BeginArrest(true); }
            if (q[1] == "yola") { Vehicle v = g.Player.CurrentVehicle; Vector3 at; float yw; bool ok = StreetSpot.Lane(v.transform.position, out at, out yw); v.rb.position = at + Vector3.up * 0.3f; v.rb.rotation = Quaternion.Euler(0f, yw, 0f); v.transform.SetPositionAndRotation(at + Vector3.up * 0.3f, Quaternion.Euler(0f, yw, 0f)); v.rb.linearVelocity = Vector3.zero; Debug.Log("[Senaryo] yola " + ok + " " + at); yield return new WaitForSecondsRealtime(0.5f); }
            if (q[1] == "don") { CameraRig.Instance.Yaw = g.Player.transform.eulerAngles.y + N(q[2]); CameraRig.Instance.Pitch = 8f; yield return new WaitForSecondsRealtime(0.5f); }
            if (q[1] == "karavan") { Caravan.I.QaEnter(); yield return new WaitForSecondsRealtime(0.6f); Debug.Log("[Senaryo] karavan icerde=" + InteriorManager.I.Inside); }
            if (q[1] == "tirman") { Transform t = g.Player.transform; GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube); w.transform.localScale = new Vector3(4f, N(q[2]), 3f); w.transform.SetPositionAndRotation(t.position + t.forward * 2.2f + Vector3.up * N(q[2]) * 0.5f, t.rotation); Physics.SyncTransforms(); float y = t.position.y; bool ok = g.Player.QaClimb(); yield return new WaitForSecondsRealtime(0.5f); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "tirman.png")); yield return new WaitForSecondsRealtime(1.2f); Debug.Log("[Senaryo] tirman " + ok + " cikti=" + (t.position.y - y).ToString("0.0")); Destroy(w); }
            if (q[1] == "alisveris") { ShopInstance s = null; foreach (ShopInstance k in g.City.Shops) if (k.kind.ToString() == q[2]) { s = k; break; } if (s != null) { ViceCityBootstrap.I.UI.Shop.Open(s); if (q.Length > 3) ViceCityBootstrap.I.UI.Shop.QaTab(q[3]); } Debug.Log("[Senaryo] alisveris " + (s != null ? g.Economy.GetShopItems(s).Count : -1)); yield return new WaitForSecondsRealtime(0.6f); }
            if (q[1] == "alisveriskapat") ViceCityBootstrap.I.UI.Shop.Close();
            if (q[1] == "patlat") { Vehicle v = Vehicle.LastPlayerCar != null ? Vehicle.LastPlayerCar : g.Player.CurrentVehicle; v.BurstTyre(0); g.Player.Teleport(v.WheelPos(0) - v.transform.right * 1.1f + Vector3.up * 0.1f, v.transform.eulerAngles.y + 90f); yield return new WaitForSecondsRealtime(0.4f); RoadCare.Ask = true; }
            if (q[1] == "lastik") Debug.Log("[Senaryo] lastik patlak=" + (Vehicle.LastPlayerCar != null ? Vehicle.LastPlayerCar.FlatTyres : -1));
            // 7.7 stage 2
            if (q[1] == "ayar") { foreach (GraphicsOptions.Opt o in GraphicsOptions.All) if (o.key == q[2]) o.Index = (int)N(q[3]); GameSettings.Apply(); }
            if (q[1] == "borc") { g.Economy.TakeLoan(N(q[2])); if (q.Length > 3) g.Economy.BankBalance = N(q[3]); }
            if (q[1] == "gun") { g.Economy.QaDay(); yield return null; yield return null; Debug.Log("[Senaryo] gun borc=" + g.Economy.Debt + " banka=" + g.Economy.BankBalance + " araba=" + Garage.Cars.Count); }
            if (q[1] == "fener") FieldKit.I.ToggleTorch();
            if (q[1] == "durbun") { FieldKit.I.ToggleBinoculars(); yield return new WaitForSecondsRealtime(1.2f); Debug.Log("[Senaryo] durbun " + FieldKit.Looking); }
            if (q[1] == "cember") FieldKit.I.OpenWheel(true);
            if (q[1] == "hareket") FieldKit.Do((int)N(q[2]));
            if (q[1] == "avukat") Justice.Lawyer = 1;
            if (q[1] == "pazarlik") Justice.I.QaHaggle();
            if (q[1] == "isaret") { MyPlaces.Place mp = MyPlaces.Add(g.Player.transform.position + new Vector3(N(q[2]), 0f, N(q[3])), q[4]); if (NetSession.Playing) MyPlaces.Share(mp); }
            if (q[1] == "isaretkutu") ViceCityBootstrap.I.UI.Map.MarkPlace();
            if (q[1] == "para") { foreach (RemotePlayer rp in NetSession.I.Remotes) if (rp != null) { Debug.Log("[Senaryo] para " + (NetSession.SendMoney(rp, (int)N(q[2])) ?? "tamam") + " kalan=" + g.Money); break; } }
            if (q[1] == "yuzde") { string t = "%" + Progress.Percent(null); foreach (Progress.Part p in Progress.Parts(null)) t += "  " + p.name + " " + p.have + "/" + p.all; Debug.Log("[Senaryo] ilerleme " + t); }
            if (q[1] == "kilitli") { Transform pt = g.Player.transform; Vehicle v = VehicleFactory.Spawn(q[2], pt.position + pt.forward * 3f + Vector3.up * 0.3f, pt.eulerAngles.y + 90f, true, false); yield return new WaitForSecondsRealtime(0.8f); Debug.Log("[Senaryo] kilitli=" + CarLock.Locked(v)); g.Player.BeginEnterVehicle(v); yield return new WaitForSecondsRealtime(0.4f); }
            if (q[1] == "renkler") { Dictionary<string, int> n = new Dictionary<string, int>(); int all = 0; foreach (Vehicle v in g.Traffic.traffic) if (v != null && v.def != null) { all++; string k = v.def.id + "/" + ColorUtility.ToHtmlStringRGB(v.CurrentPaint); int c; n.TryGetValue(k, out c); n[k] = c + 1; } int top = 0; foreach (int c in n.Values) top = Mathf.Max(top, c); Debug.Log("[Senaryo] trafik " + all + " cesit " + n.Count + " en cok ayni " + top); }
            if (q[1] == "ofke") { foreach (Vehicle v in g.Traffic.traffic) if (v != null && v.OnRail && v.crew != null && v.crew.HasDriver && !v.def.siren && v.def.cls != VehicleClass.Bike) { Vector3 at = v.transform.position + v.transform.forward * 9f; float yaw = v.transform.eulerAngles.y; if (g.InVehicle) g.Player.CurrentVehicle.transform.SetPositionAndRotation(at + Vector3.up * 0.3f, Quaternion.Euler(0f, yaw, 0f)); v.gameObject.AddComponent<RoadRage>().StartCoroutine("GetOut", v); Debug.Log("[Senaryo] ofke " + v.name); break; } }
            if (q[1] == "la") { OrtakoyMap.ToLosAngeles(); float t = 0f; while (t < 60f && (!g.City.Built || OrtakoyMap.PlayerInside)) { yield return new WaitForSecondsRealtime(0.5f); t += 0.5f; } yield return new WaitForSecondsRealtime(3f); }
            if (q[1] == "tekrar") { GraphicsOptions.NomiLook.Index = (int)N(q[2]); ViceCityBootstrap.I.ReturnToMenu(); yield return new WaitForSecondsRealtime(2f); ViceCityBootstrap.I.SendMessage("OnMenuStart", false); float t = 0f; while (t < 60f && (g.Player == null || g.Phase != GamePhase.Playing)) { yield return new WaitForSecondsRealtime(0.5f); t += 0.5f; } yield return new WaitForSecondsRealtime(2f); }
            if (q[1] == "modekran") { ModMenu.Qa((int)N(q[2])); yield return new WaitForSecondsRealtime(0.6f); }
            if (q[1] == "modkur") { foreach (ModInfo m in Mods.All.ToArray()) if (m.id == q[2]) { Debug.Log("[Senaryo] modkur " + m.id + " " + (m.Installed ? "zaten" : Mods.Install(m) ?? "tamam")); break; } foreach (ModInfo m in Mods.All) if (m.id == q[2]) m.On = true; Mods.Refresh(); yield return new WaitForSecondsRealtime(4f); foreach (ModInfo m in Mods.All) if (m.id == q[2]) Debug.Log("[Senaryo] mod " + m.name + " acik=" + m.On + " araba=" + m.cars.Count + " hata=" + m.error.Replace("\n", " / ")); }
            // 7.7: saves, garage and money
            if (q[1] == "durum")
            {
                Vehicle v = g.Player.CurrentVehicle; string c = ""; foreach (OwnedCar o in Garage.Cars) c += " [" + o.id + " boya=" + o.paint + " neon=" + o.neon + " tune=" + o.tune + " hurda=" + o.wrecked + " canli=" + (o.live != null ? o.live.transform.position.ToString("0") : "-") + "]";
                Debug.Log("[Senaryo] durum para=" + g.Money + " kim=" + CharacterSwitch.ActiveIndex + " banka=" + g.Economy.BankBalance + " hisse=" + g.Economy.StockPrice(GameData.Stocks[0].id).ToString("0.00") + " paket=" + (CollectibleSystem.I != null ? CollectibleSystem.I.Collected + "/" + CollectibleSystem.I.Total : "-") + " simit=" + (CityLife.I != null ? CityLife.I.Simits : -1) + " dukkan=" + Business.Count + " kart=" + NomiCity.Card + " ust=" + SlotPrefs.GetString("kiyafet" + CharacterSwitch.ActiveIndex + ".ust") + " slot=" + SaveSystem.Slot + " arabalar=" + Garage.Cars.Count + c);
            }
            if (q[1] == "para") g.AddMoney(N(q[2]), false);
            if (q[1] == "kaydet") g.SaveGame(true);
            if (q[1] == "f9") { g.LoadGame(); yield return new WaitForSecondsRealtime(1.5f); }
            if (q[1] == "yeni") { ViceCityBootstrap.I.ReturnToMenu(); yield return new WaitForSecondsRealtime(2f); ViceCityBootstrap.I.SendMessage("OnMenuStart", false); yield return new WaitForSecondsRealtime(4f); }
            if (q[1] == "slot") { ViceCityBootstrap.I.LoadSlot((int)N(q[2])); yield return new WaitForSecondsRealtime(4f); }
            if (q[1] == "sahiplen") { Vehicle v = g.Player.CurrentVehicle; Debug.Log("[Senaryo] sahiplen " + (Garage.WhyNot(v) ?? "olur " + Garage.RegisterFee(v))); if (Garage.WhyNot(v) == null) Garage.Register(v); }
            if (q[1] == "modifiye") { Vehicle v = g.Player.CurrentVehicle; v.Repaint(new Color(0.3f, 0.1f, 0.5f)); v.SetNeon(new Color(0.1f, 0.95f, 1f)); v.tune = 1.25f; }
            if ((q[1] == "cagir" || q[1] == "havayaucur" || q[1] == "yenile") && (int)N(q[2]) >= Garage.Cars.Count) { Debug.Log("[Senaryo] garajda yok " + q[2]); yield break; }
            if (q[1] == "cagir") { bool ok = Garage.Call(Garage.Cars[(int)N(q[2])]); yield return new WaitForSecondsRealtime(1f); Vehicle v = Garage.Cars[(int)N(q[2])].live; Debug.Log("[Senaryo] cagir " + ok + " yer=" + (v != null ? v.transform.position + " uzak=" + (v.transform.position - g.Player.transform.position).magnitude.ToString("0") + " egim=" + v.transform.up.y.ToString("0.00") : "-")); if (v != null && q.Length > 3) { CameraRig cr = CameraRig.Instance; g.Player.Teleport(v.transform.position + v.transform.right * 4f, v.transform.eulerAngles.y - 90f); cr.Yaw = v.transform.eulerAngles.y - 60f; cr.Pitch = 14f; } }
            if (q[1] == "havayaucur") { Vehicle v = Garage.Cars[(int)N(q[2])].live; if (v != null) v.TakeDamage(99999f, v.transform.position, Vector3.up, false, null); }
            if (q[1] == "yenile") Garage.Fix(Garage.Cars[(int)N(q[2])]);
            if (q[1] == "giy") g.Player.SetOutfit(new Color(0.1f, 0.85f, 0.95f), new Color(0.85f, 0.85f, 0.82f));
            if (q[1] == "paket") { CollectibleSystem s = CollectibleSystem.I; for (int i = 0; i < s.transform.childCount; i++) { Transform p = s.transform.GetChild(i); if (p.name == "HiddenPackage" && p.gameObject.activeSelf) { g.Player.Teleport(p.position, 0f); break; } } yield return new WaitForSecondsRealtime(0.6f); }
            if (q[1] == "degis") { CharacterSwitch.QaSwap(); yield return new WaitForSecondsRealtime(0.5f); }
            if (q[1] == "dukkan") { foreach (ShopInstance s in g.City.Shops) if (!Business.Owns(s)) { Business.Buy(s); break; } }
            if (q[1] == "yer") { int ok = 0; float far = 0f; Vector3 me = g.Player.transform.position, at; float yw; for (int i = 0; i < 40; i++) if (StreetSpot.Find(me, 120f, 320f, false, out at, out yw)) { ok++; far = Mathf.Max(far, (at - me).magnitude); } Debug.Log("[Senaryo] yer 40 denemede " + ok + " en uzak " + far.ToString("0")); }
            if (q[1] == "modkapa") { foreach (ModInfo m in Mods.All) m.On = false; Mods.Refresh(); yield return new WaitForSecondsRealtime(1.5f); }
            if (q[1] == "modaraba") foreach (ModInfo m in Mods.All) foreach (string id in m.cars) Mods.Call(id);
            if (q[1] == "modgit") foreach (ModInfo m in Mods.All) if (m.place != null) { Mods.Go(m); break; }
        }
    }

    /// <summary>QA: -vcFpTest=prefix photographs every gun and every car from the own eyes (-vcFpOnly=ak47,sedan,third for some of them).</summary>
    public class FpTest : MonoBehaviour
    {
        public string shots = "fp", onlyList = "";
        void LateUpdate() { CharacterSwitch.CloseFromEscape(); }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(shots + "_" + n + ".png"); yield return null; yield return null; }
        IEnumerator Start()
        {
            PlayerController pl = GameManager.I.Player; CameraRig r = CameraRig.Instance; r.FirstPerson = true; float yaw = 0f; string[] only = onlyList.Split(','); bool all = only[0] == "";
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(30f, 59.5f, 0f); floor.transform.localScale = new Vector3(60f, 1f, 60f); floor.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Concrete;   // high over the town: nobody walks into the picture
            pl.Teleport(new Vector3(30f, 60.2f, -10f), yaw); GInput.SetAim(false); yield return new WaitForSeconds(1.2f);
            foreach (string id in new[] { "ak47", "m4", "rifle", "shotgun", "sniper", "minigun", "smg", "uzi", "pistol", "glock", "taser", "rpg", "grenade", "knife", "bat", "fist" })
            {
                if (!all && System.Array.IndexOf(only, id) < 0) continue;
                pl.Combat.AddWeapon(id, 60, true); pl.Combat.Equip(id); r.Yaw = yaw; r.Pitch = 2f; yield return new WaitForSeconds(0.35f); yield return Shot("g_" + id); GInput.SetAim(true); yield return new WaitForSeconds(0.5f); yield return Shot("h_" + id);
                if (id == "ak47")
                {
                    for (int i = 0; i < 4; i++) { pl.Combat.TryFire(true); yield return new WaitForSeconds(0.13f); }
                    yield return Shot("x_fire"); pl.Combat.Reload(); GInput.SetAim(false); yield return new WaitForSeconds(0.45f); yield return Shot("x_reload"); yield return new WaitForSeconds(0.8f); r.Pitch = 70f; yield return new WaitForSeconds(0.3f); yield return Shot("x_down");
                }
                GInput.SetAim(false); if (id == "bat" || id == "fist" || id == "knife") { yield return new WaitForSeconds(0.2f); pl.Combat.TryFire(true); yield return new WaitForSeconds(0.14f); yield return Shot("x_" + id); }
            }
            if (all || System.Array.IndexOf(only, "third") >= 0)
            {
                r.FirstPerson = false; pl.Avatar.SetFirstPerson(false); pl.Combat.AddWeapon("ak47", 60, true); r.Yaw = yaw; r.Pitch = 4f; yield return new WaitForSeconds(0.6f); yield return Shot("t_walk"); GInput.SetAim(true); yield return new WaitForSeconds(0.9f); yield return Shot("t_aim");
                pl.Combat.Equip("pistol"); yield return new WaitForSeconds(0.3f); yield return Shot("t_aim2"); GInput.SetAim(false); r.FirstPerson = true;
            }
            pl.Combat.Equip("pistol");
            foreach (string id in new[] { "sedan", "sport", "super", "coupe", "luxury", "police", "suv", "minivan", "pickup", "truck", "ambulance", "firetruck", "kart", "tank", "motorcycle", "sportbike", "chopper", "atv", "jetski", "boat", "helicopter" })
            {
                if (!all && System.Array.IndexOf(only, id) < 0) continue;
                Vehicle v = VehicleFactory.Spawn(id, new Vector3(30f, 60.4f, -6f), 0f, false, false); if (v == null) continue;
                pl.EnterVehicle(v); yield return new WaitForSeconds(0.8f); yield return Shot("v_" + id);
                if (id == "sedan" || id == "sport") for (int k = 0; k < 2; k++) { GInput.Stick = new Vector2(k * 2 - 1, 0f); yield return new WaitForSeconds(0.9f); yield return Shot("s" + k + "_" + id); GInput.Stick = Vector2.zero; yield return new WaitForSeconds(0.4f); }
                if (id == "sedan" || id == "motorcycle") { GInput.SetAim(true); yield return new WaitForSeconds(0.5f); yield return Shot("w_" + id); GInput.SetAim(false); }
                pl.ForceExitVehicle(); yield return null; pl.StandUp(); Destroy(v.gameObject); yield return null; pl.Teleport(new Vector3(30f, 60.2f, -10f), yaw); yield return new WaitForSeconds(0.2f);
            }
            Debug.Log("[QA crew] DONE");
        }
    }
}
