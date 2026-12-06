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
        string dir;
        bool camOn; Vector3 camPos; Transform camT; Vector3 camLook;

        void LateUpdate()
        {
            if (!camOn || Camera.main == null) return;
            Vector3 look = camT != null ? camT.position + Vector3.up * 1.1f : camLook;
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
}
