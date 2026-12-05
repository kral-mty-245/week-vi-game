using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// QA/trailer tool: -vcRec=&lt;folder&gt; -vcRecSecs=N -vcRecDelay=N records N seconds as a 30 fps PNG sequence
    /// (Time.captureFramerate keeps it smooth whatever the real frame rate). Optional camera move:
    /// -vcFly=x,y,z:x,y,z (start:end position) with -vcFlyLook=x,y,z:x,y,z (look target start:end),
    /// -vcNoHud hides every canvas. Quits when done.
    /// </summary>
    public class TrailerRecorder : MonoBehaviour
    {
        public static void TryStart()
        {
            if (string.IsNullOrEmpty(Arg("-vcRec"))) return;
            new GameObject("TrailerRecorder").AddComponent<TrailerRecorder>();
        }

        static string Arg(string name)
        {
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith(name + "=")) return a.Substring(name.Length + 1);
            return null;
        }

        static Vector3 V(string s)
        {
            string[] p = s.Split(',');
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return new Vector3(float.Parse(p[0], c), float.Parse(p[1], c), float.Parse(p[2], c));
        }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            string dir = Arg("-vcRec");
            System.IO.Directory.CreateDirectory(dir);
            float secs = 6f, delay = 20f; float.TryParse(Arg("-vcRecSecs") ?? "6", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs);
            float.TryParse(Arg("-vcRecDelay") ?? "20", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out delay);
            yield return new WaitForSecondsRealtime(delay);
            string rt = Arg("-vcRecTime"); float hour;
            if (rt != null && float.TryParse(rt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hour) && GameManager.I != null && GameManager.I.DayNight != null) GameManager.I.DayNight.SetTime(hour);
            string fly = Arg("-vcFly"), look = Arg("-vcFlyLook");
            Vector3 a0 = Vector3.zero, a1 = Vector3.zero, l0 = Vector3.zero, l1 = Vector3.zero;
            if (fly != null)
            {
                string[] f = fly.Split(':'); a0 = V(f[0]); a1 = f.Length > 1 ? V(f[1]) : a0;
                string[] l = (look ?? "0,0,0").Split(':'); l0 = V(l[0]); l1 = l.Length > 1 ? V(l[1]) : l0;
                if (CameraRig.Instance != null) { CameraRig.Instance.SetCinematic(true); CameraRig.Instance.enabled = false; }
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vcNoHud") >= 0)
                foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Include)) cv.enabled = false;
            int frames = Mathf.RoundToInt(secs * 30f);
            Time.captureFramerate = 30;
            for (int i = 0; i < frames; i++)
            {
                if (fly != null && Camera.main != null)
                {
                    float t = Mathf.SmoothStep(0f, 1f, i / (float)Mathf.Max(1, frames - 1));
                    Camera.main.transform.position = Vector3.Lerp(a0, a1, t);
                    Camera.main.transform.LookAt(Vector3.Lerp(l0, l1, t));
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "f" + i.ToString("0000") + ".png"));
            }
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[Rec] done " + frames + " frames -> " + dir);
            Application.Quit();
        }
    }
}
