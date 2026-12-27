using System.Collections;
using System.Text;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// QA: -vcPhysTest[=id,id,...] builds a flat test track far from the city and runs scripted manoeuvres with each
    /// vehicle (acceleration, braking, a full-lock turn, a kerb, a ramp jump, a wall crash), logging numbers as [Phys] lines.
    /// Use with -vcAutoStart -vcNoCine -vcQuit.
    /// </summary>
    public class PhysicsTest : MonoBehaviour
    {
        static readonly Vector3 Origin = new Vector3(5000f, 0f, 5000f);
        Transform track;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Environment.CommandLine.IndexOf("-vcPhysTest") < 0 && !System.Environment.CommandLine.Contains("-vcPhysCity")) return;
            new GameObject("PhysicsTest").AddComponent<PhysicsTest>();
        }

        static string Arg()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a.StartsWith("-vcPhysTest=")) return a.Substring(12);
            return "sedan,sport,suv,truck,police,motorcycle";
        }

        IEnumerator Start()
        {
            while (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) yield return null;
            yield return new WaitForSeconds(2f);
            if (System.Environment.CommandLine.Contains("-vcPhysCityPed")) { yield return StartCoroutine(People()); Debug.Log("[Phys] done"); Application.Quit(); yield break; }
            if (System.Environment.CommandLine.Contains("-vcPhysCity")) { yield return StartCoroutine(City()); Debug.Log("[Phys] done"); Application.Quit(); yield break; }
            BuildTrack();
            GameManager.I.Player.Teleport(Origin + new Vector3(-40f, 0.2f, -40f), 0f);
            yield return new WaitForSeconds(1f);
            foreach (string id in Arg().Split(','))
                yield return StartCoroutine(RunAll(id.Trim()));
            Debug.Log("[Phys] done");
            Application.Quit();
        }

        void Box(string name, Vector3 localCentre, Vector3 size, Quaternion rot)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(track, false);
            g.transform.localPosition = localCentre;
            g.transform.localRotation = rot;
            g.transform.localScale = size;
        }

        void BuildTrack()
        {
            track = new GameObject("PhysTrack").transform;
            track.position = Origin;
            Box("Ground", new Vector3(0f, -0.5f, 300f), new Vector3(200f, 1f, 1000f), Quaternion.identity);
            // lane 1 (x = -60): kerb at z = 80
            Box("Kerb", new Vector3(-60f, 0.09f, 80f), new Vector3(20f, 0.18f, 0.6f), Quaternion.identity);
            // lane 2 (x = 0): ramp at z = 150 (15 degrees, 6 m long)
            float ang = 15f, len = 6f;
            Box("Ramp", new Vector3(0f, Mathf.Sin(ang * Mathf.Deg2Rad) * len * 0.5f - 0.15f, 150f), new Vector3(8f, 0.3f, len), Quaternion.Euler(-ang, 0f, 0f));
            // lane 3 (x = 60): wall at z = 120
            Box("Wall", new Vector3(60f, 2f, 120f), new Vector3(20f, 4f, 2f), Quaternion.identity);
            Box("LongWall", new Vector3(-30f, 2f, 400f), new Vector3(2f, 4f, 500f), Quaternion.identity);
        }

        Vehicle car;
        string id;

        IEnumerator Place(Vector3 local, float speedMs)
        {
            if (car != null) Destroy(car.gameObject);
            yield return null;
            car = VehicleFactory.Spawn(id, Origin + local + Vector3.up * 0.3f, 0f, false, false);
            if (car == null) yield break;
            car.qaDrive = true;
            yield return new WaitForSeconds(0.8f);   // settle on its wheels
            if (speedMs > 0f) car.rb.linearVelocity = car.transform.forward * speedMs;
        }

        float Speed { get { return car.rb.linearVelocity.magnitude * 3.6f; } }
        float Roll { get { return Mathf.Abs(Mathf.DeltaAngle(0f, car.transform.eulerAngles.z)); } }
        float Pitch { get { return Mathf.Abs(Mathf.DeltaAngle(0f, car.transform.eulerAngles.x)); } }
        bool Upright { get { return Vector3.Dot(car.transform.up, Vector3.up) > 0.7f; } }
        void Log(string test, string data) { Debug.Log("[Phys] " + id + " " + test + " " + data); }

        IEnumerator RunAll(string vid)
        {
            id = vid;
            if (GameData.Vehicle(id) == null) { Debug.Log("[Phys] unknown " + id); yield break; }

            // 1) acceleration on the flat (lane 0, 0 -> 100 km/h and top speed in 20 s)
            yield return Place(new Vector3(0f, 0f, -150f), 0f);
            if (car == null) yield break;
            float t = 0f, t100 = -1f, top = 0f, maxRoll = 0f, maxPitch = 0f, restY = car.transform.position.y - Origin.y;
            car.qaThr = 1f;
            while (t < 20f && car.transform.position.z < Origin.z + 130f)
            {
                t += Time.deltaTime; top = Mathf.Max(top, Speed); maxPitch = Mathf.Max(maxPitch, Pitch);
                if (t100 < 0f && Speed >= 100f) t100 = t;
                yield return null;
            }
            Log("accel", "t100=" + t100.ToString("0.0") + "s top=" + top.ToString("0") + " maxPitch=" + maxPitch.ToString("0.0") + " restY=" + restY.ToString("0.00"));

            // 2) braking from 100 km/h (or top speed)
            yield return Place(new Vector3(0f, 0f, -190f), Mathf.Min(100f, top) / 3.6f);
            Vector3 start = car.transform.position; t = 0f; maxPitch = 0f;
            car.qaThr = 0f; car.qaBrk = 1f;
            while (Speed > 1f && t < 10f) { t += Time.deltaTime; maxPitch = Mathf.Max(maxPitch, Pitch); yield return null; }
            Log("brake", "from=" + Mathf.Min(100f, top).ToString("0") + " dist=" + Vector3.Distance(start, car.transform.position).ToString("0.0") + "m t=" + t.ToString("0.0") + " nosePitch=" + maxPitch.ToString("0.0"));

            // 3) full-lock turn at 70 km/h for 4 s
            yield return Place(new Vector3(-20f, 0f, 300f), 70f / 3.6f);
            car.qaThr = 0.6f; car.qaSteerIn = 1f; car.qaBrk = 0f;
            t = 0f; maxRoll = 0f; float yaw0 = car.transform.eulerAngles.y, yawTurned = 0f, lastYaw = yaw0, maxSlip = 0f;
            while (t < 4f)
            {
                t += Time.deltaTime; maxRoll = Mathf.Max(maxRoll, Roll);
                float y = car.transform.eulerAngles.y; yawTurned += Mathf.DeltaAngle(lastYaw, y); lastYaw = y;
                maxSlip = Mathf.Max(maxSlip, Mathf.Abs(Vector3.Dot(car.rb.linearVelocity, car.transform.right)));
                yield return null;
            }
            Log("turn", "yaw=" + yawTurned.ToString("0") + "deg maxRoll=" + maxRoll.ToString("0.0") + " slip=" + maxSlip.ToString("0.0") + "m/s speed=" + Speed.ToString("0") + " upright=" + Upright);

            // 4) kerb at 40 km/h (lane 1)
            yield return Place(new Vector3(-60f, 0f, 50f), 40f / 3.6f);
            car.qaThr = 0.3f; car.qaSteerIn = 0f;
            t = 0f; float maxVy = 0f; maxPitch = 0f; float minSpeed = 999f;
            while (t < 3f) { t += Time.deltaTime; maxVy = Mathf.Max(maxVy, car.rb.linearVelocity.y); maxPitch = Mathf.Max(maxPitch, Pitch); minSpeed = Mathf.Min(minSpeed, Speed); yield return null; }
            Log("kerb", "maxVy=" + maxVy.ToString("0.00") + " maxPitch=" + maxPitch.ToString("0.0") + " minSpeed=" + minSpeed.ToString("0") + " passed=" + (car.transform.position.z > Origin.z + 81f) + " upright=" + Upright);

            // 5) ramp jump at 90 km/h (lane 2)
            yield return Place(new Vector3(0f, 0f, 90f), 90f / 3.6f);
            car.qaThr = 0.5f;
            t = 0f; float air = 0f, maxH = 0f; maxPitch = 0f; maxRoll = 0f;
            while (t < 5f)
            {
                t += Time.deltaTime;
                float h = car.transform.position.y - Origin.y;
                if (car.transform.position.z > Origin.z + 153f && h > restY + 0.25f) air += Time.deltaTime;
                maxH = Mathf.Max(maxH, h); maxPitch = Mathf.Max(maxPitch, Pitch); maxRoll = Mathf.Max(maxRoll, Roll);
                yield return null;
            }
            Log("ramp", "air=" + air.ToString("0.00") + "s maxH=" + maxH.ToString("0.0") + " maxPitch=" + maxPitch.ToString("0") + " maxRoll=" + maxRoll.ToString("0") + " upright=" + Upright + " speedAfter=" + Speed.ToString("0") + " hp=" + car.health.ToString("0"));

            // 6) wall crash at 80 km/h (lane 3)
            yield return Place(new Vector3(60f, 0f, 70f), 80f / 3.6f);
            car.qaThr = 0f;
            t = 0f; float maxAng = 0f, maxUp = 0f;
            while (t < 4f) { t += Time.deltaTime; maxAng = Mathf.Max(maxAng, car.rb.angularVelocity.magnitude); maxUp = Mathf.Max(maxUp, car.rb.linearVelocity.y); yield return null; }
            Log("wall", "bounceSpeed=" + Speed.ToString("0") + " maxAngVel=" + maxAng.ToString("0.0") + " maxVy=" + maxUp.ToString("0.0") + " upright=" + Upright + " hp=" + car.health.ToString("0") + " z=" + (car.transform.position.z - Origin.z).ToString("0.0"));

            // 7) scraping along a wall at 110 km/h, 8 and 25 degrees off, wheel straight: how far does it turn, how much speed is left
            foreach (float deg in new[] { 8f, 25f })
            {
                yield return Place(new Vector3(-22f, 0f, 200f), 0f); car.transform.rotation = Quaternion.Euler(0f, -deg, 0f); car.rb.rotation = car.transform.rotation; car.rb.linearVelocity = car.transform.forward * Mathf.Min(top, 110f) / 3.6f;
                car.qaThr = 1f; t = 0f; float yawMax = 0f, vmin = 999f; while (t < 3f) { t += Time.deltaTime; float q = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y); if (Mathf.Abs(q) > Mathf.Abs(yawMax)) yawMax = q; vmin = Mathf.Min(vmin, Speed); yield return null; }
                Log("scrape" + deg, "endYaw=" + Mathf.DeltaAngle(0f, car.transform.eulerAngles.y).ToString("0") + " maxYaw=" + yawMax.ToString("0") + " vMin=" + vmin.ToString("0") + " vEnd=" + Speed.ToString("0") + " hp=" + car.health.ToString("0"));
            }
            // 8) straight on at full speed with a short tap of the wheel: how long does it slide sideways
            yield return Place(new Vector3(20f, 0f, -150f), Mathf.Min(top, 160f) / 3.6f); car.qaThr = 1f; t = 0f; float x0 = car.transform.position.x, drift = 0f, slip2 = 0f, after = 0f;
            while (t < 2f) { t += Time.deltaTime; drift = Mathf.Max(drift, Mathf.Abs(car.transform.position.x - x0)); yield return null; }
            car.qaSteerIn = 0.7f; while (t < 2.5f) { t += Time.deltaTime; yield return null; }
            car.qaSteerIn = 0f; while (t < 3.5f) { t += Time.deltaTime; float s = Mathf.Abs(Vector3.Dot(car.rb.linearVelocity, car.transform.right)); slip2 = Mathf.Max(slip2, s); if (s > 0.6f) after = t - 2.5f; yield return null; }
            Log("straight", "drift=" + drift.ToString("0.00") + "m slipMax=" + slip2.ToString("0.0") + " slidesFor=" + after.ToString("0.00") + "s v=" + Speed.ToString("0"));

            if (car != null) Destroy(car.gameObject);
            car = null;
        }

        /// <summary>QA -vcPhysCity: over the real kerbs of this city, at three speeds and two angles.</summary>
        static string Near(Vector3 p, Vector3 f) { string s = ""; foreach (Collider c in Physics.OverlapCapsule(p + f * 4f + Vector3.up * 0.7f, p + f * 13f + Vector3.up * 0.7f, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore)) s += c.name + " "; return s; }
        /// <summary>The player's own car touches people at different speeds, then the player falls from different heights.</summary>
        IEnumerator People()
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; Vector3 at; float y; if (!StreetSpot.Lane(pl.transform.position, out at, out y)) yield break; Quaternion q = Quaternion.Euler(0f, y, 0f); Vector3 f = q * Vector3.forward;
            foreach (string kind in new[] { "sedan", "motorcycle" }) foreach (float kmh in new[] { 6f, 15f, 25f, 36f, 60f })
            {
                foreach (Vehicle o in Vehicle.All.ToArray()) if (o != null && (o.transform.position - at).sqrMagnitude < 3600f && o != pl.CurrentVehicle) Destroy(o.gameObject); pl.ForceExitVehicle(); yield return null;
                Vehicle c = VehicleFactory.Spawn(kind, at + Vector3.up * 0.2f, y, false, false); pl.EnterVehicle(c); yield return new WaitForSeconds(0.3f); Pedestrian p = g.Npcs.SpawnCivilian(at + f * 6f); if (p == null) { Debug.Log("[Phys] ped none"); continue; } float t = 0f, up = 1f; bool hit = false;
                while (t < 2.5f) { t += Time.fixedDeltaTime; yield return new WaitForFixedUpdate(); if (c == null || p == null) break; if (t < 6f / (kmh / 3.6f) + 0.8f) { Vector3 v = f * kmh / 3.6f; v.y = c.rb.linearVelocity.y; c.rb.linearVelocity = v; } if (!hit && p != null) p.transform.position = new Vector3(at.x + f.x * 6f, p.transform.position.y, at.z + f.z * 6f); if (p != null && Mathf.Abs(c.transform.InverseTransformPoint(p.transform.position).z) < c.def.length * 0.5f + 0.3f) hit = true; if (p != null) up = Mathf.Min(up, p.transform.up.y); }
                Debug.Log("[Phys] ped " + kind + " v=" + kmh + " touched=" + hit + " dead=" + (p == null || p.IsDead) + " lying=" + (up < 0.6f)); if (p != null) Destroy(p.gameObject); g.ClearWanted(); if (c != null) { pl.ForceExitVehicle(); Destroy(c.gameObject); }
            }
            foreach (float h in new[] { 2f, 4f, 6f, 8f, 11f, 14f, 20f }) { pl.Teleport(at + Vector3.up * 0.1f, 0f); g.HealPlayer(999); yield return new WaitForSeconds(0.5f); float a = g.Health; pl.Teleport(at + Vector3.up * h, 0f); float low = a; for (float w = 0f; w < 0.6f + Mathf.Sqrt(h); w += Time.deltaTime) { low = Mathf.Min(low, g.Health); yield return null; } Debug.Log("[Phys] fall h=" + h + " health " + a.ToString("0") + " -> lowest " + low.ToString("0") + " evre " + g.Phase); if (g.Health <= 0f) break; }
        }
        class Bump : MonoBehaviour
        {
            public string text = ""; int n;
            void Take(Collision c) { if (n > 5) return; foreach (ContactPoint k in c.contacts) if (Mathf.Abs(k.normal.y) < 0.7f && c.impulse.magnitude > 200f) { n++; text += " [" + c.collider.name + "/" + c.collider.GetType().Name + " L" + c.collider.gameObject.layer + " root " + c.transform.root.name + " h" + (k.point.y - transform.position.y).ToString("0.00") + " ny" + k.normal.y.ToString("0.00") + " size " + c.collider.bounds.size.ToString("0.0") + "]"; break; } }
            void OnCollisionEnter(Collision c) { Take(c); } void OnCollisionStay(Collision c) { Take(c); }
        }
        IEnumerator City()
        {
            id = "sedan"; Vector3 home = GameManager.I.Player.transform.position; int runs = 0, bad = 0; float worst = 0f, turned = 0f, up = 0f; System.Random rn = new System.Random(3); int mask = ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer));
            for (int i = 0; i < 400 && runs < 60; i++)
            {
                Vector3 p = home + new Vector3((float)rn.NextDouble() * 300f - 150f, 0f, (float)rn.NextDouble() * 300f - 150f), at; float y; if (!StreetSpot.Lane(p, out at, out y)) continue;
                float deg = runs % 2 == 0 ? 22f : 50f, v = new[] { 20f, 50f, 100f }[runs % 3] / 3.6f; Quaternion q = Quaternion.Euler(0f, y + deg, 0f); Vector3 f = q * Vector3.forward; RaycastHit h; if (!Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out h, 8f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.BoxCast(h.point + Vector3.up * 1.22f, new Vector3(1f, 0.8f, 0.5f), f, q, 16f, mask, QueryTriggerInteraction.Ignore)) continue;      // a real wall, tree or lamp in the way
                if (car != null) Destroy(car.gameObject); yield return null; car = VehicleFactory.Spawn(id, h.point + Vector3.up * 0.05f, y + deg, false, false); car.qaDrive = true; car.qaThr = 1f; Bump bp = car.gameObject.AddComponent<Bump>(); foreach (Vehicle o in Vehicle.All.ToArray()) if (o != car && (o.transform.position - h.point).sqrMagnitude < 1600f) Destroy(o.gameObject);
                yield return new WaitForFixedUpdate(); car.rb.linearVelocity = f * v; float vm = 999f, vy = 0f, gone = 0f, y0 = car.rb.position.y, dy = 0f; Vector3 p0 = car.rb.position; string prof = ""; float vl = v * 3.6f; for (int k = 0; k < 200 && gone < 13f; k++) { yield return new WaitForFixedUpdate(); vm = Mathf.Min(vm, Speed); if (Speed < vl - 4f) prof += " k" + k + " " + gone.ToString("0.0") + "m " + vl.ToString("0") + ">" + Speed.ToString("0") + " y" + car.rb.position.y.ToString("0.00"); vl = Speed; vy = Mathf.Max(vy, Mathf.Abs(car.rb.linearVelocity.y)); gone = Vector3.Distance(p0, car.rb.position); dy = Mathf.Max(dy, Mathf.Abs(car.rb.position.y - y0)); }
                if (dy < 0.08f) continue; runs++; float lost = v * 3.6f - vm, dev = Mathf.Abs(Mathf.DeltaAngle(y + deg, car.transform.eulerAngles.y)); worst = Mathf.Max(worst, lost); turned = Mathf.Max(turned, dev); up = Mathf.Max(up, vy);
                if (lost > 4f || dev > 2f || gone < 12f) { bad++; Debug.Log("[Phys] city BAD v=" + (v * 3.6f).ToString("0") + " deg=" + deg + " lost=" + lost.ToString("0.0") + " turned=" + dev.ToString("0.0") + " gone=" + gone.ToString("0.0") + " at " + p0 + " near " + Near(p0, f) + prof + " HIT" + bp.text); }
            }
            Debug.Log("[Phys] city kerbs=" + runs + " bad=" + bad + " worstLoss=" + worst.ToString("0.0") + "km/h turned=" + turned.ToString("0.0") + "deg maxVy=" + up.ToString("0.0"));
        }
    }
}
