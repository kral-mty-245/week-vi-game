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
            if (System.Environment.CommandLine.IndexOf("-vcPhysTest") < 0) return;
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
            yield return Place(new Vector3(0f, 0f, -300f), Mathf.Min(100f, top) / 3.6f);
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

            if (car != null) Destroy(car.gameObject);
            car = null;
        }
    }
}
