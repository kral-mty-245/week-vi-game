using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Small 3D motion for UI cards: flips/swings in from a rotation with an overshoot, optionally keeps a gentle
    /// floating sway afterwards. Runs on unscaled time so it also works in menus and while paused.
    /// </summary>
    public class UI3D : MonoBehaviour
    {
        Vector3 from = new Vector3(80f, 0f, 0f);
        float dur = 0.55f, t, swayAmount;
        bool sway;

        public static UI3D Play(GameObject go, Vector3 fromEuler, float duration, float swayDegrees = 0f)
        {
            if (go == null) return null;
            UI3D a = go.GetComponent<UI3D>();
            if (a == null) a = go.AddComponent<UI3D>();
            a.from = fromEuler; a.dur = Mathf.Max(0.05f, duration); a.t = 0f;
            a.sway = swayDegrees > 0f; a.swayAmount = swayDegrees;
            a.enabled = true;
            a.Step();
            return a;
        }

        void Update() { Step(); }

        void Step()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            // ease-out-back: a little past flat, then settles
            float x = k - 1f;
            float e = 1f + 2.4f * x * x * x + 1.4f * x * x;
            Quaternion settle = Quaternion.identity;
            if (sway)
            {
                float s = Time.unscaledTime;
                settle = Quaternion.Euler(Mathf.Sin(s * 1.1f) * swayAmount * 0.5f, Mathf.Sin(s * 0.8f) * swayAmount, 0f);
            }
            transform.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(from, Vector3.zero, e)) * settle;
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, e);
            if (k >= 1f && !sway) enabled = false;
        }
    }
}
