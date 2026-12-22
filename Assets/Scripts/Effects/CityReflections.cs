using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 4.15 graphics: one realtime reflection probe that follows the camera, so glass towers, car paint, wet streets
    /// and the sea reflect the real sky and the buildings around them (not a flat grey). The probe re-renders one face
    /// at a time and only every few seconds or after the camera moved far, so it stays cheap. PC high/ultra only.
    /// </summary>
    public class CityReflections : MonoBehaviour
    {
        ReflectionProbe probe;
        Vector3 lastPos = new Vector3(1e6f, 0f, 0f);
        float timer;
        int renderId = -1;

        public static bool Wanted => !GInput.Light && GameSettings.Quality >= 2 && !NomiCity.On;

        void LateUpdate()
        {
            Camera cam = Camera.main;
            bool want = Wanted && cam != null;
            if (!want)
            {
                if (probe != null) probe.gameObject.SetActive(false);
                return;
            }
            if (probe == null) Create();
            if (!probe.gameObject.activeSelf) probe.gameObject.SetActive(true);

            timer -= Time.unscaledDeltaTime;
            Vector3 p = cam.transform.position;
            bool moved = (p - lastPos).sqrMagnitude > 60f * 60f;
            bool busy = renderId >= 0 && !probe.IsFinishedRendering(renderId);
            if ((timer <= 0f || moved) && !busy)
            {
                // a little above the street: reflections of the facades, not of the asphalt
                probe.transform.position = new Vector3(p.x, Mathf.Max(p.y, 0f) + 6f, p.z);
                lastPos = p;
                timer = 3f;
                renderId = probe.RenderProbe();
            }
        }

        void Create()
        {
            GameObject go = new GameObject("CityReflectionProbe");
            go.transform.SetParent(transform, false);
            probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = GameSettings.Quality >= 3 ? 256 : 128;
            probe.hdr = true;
            probe.size = new Vector3(900f, 400f, 900f);
            probe.boxProjection = false;
            probe.importance = 1;
            probe.intensity = 1f;
            probe.nearClipPlane = 1f;
            probe.farClipPlane = 900f;
            probe.shadowDistance = 0f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            // the crowd and the traffic move too fast to be worth reflecting
            probe.cullingMask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << 5));
        }
    }
}
