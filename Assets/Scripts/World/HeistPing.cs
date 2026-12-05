using UnityEngine;

namespace ViceCity
{
    /// <summary>A tall red light over a shop where another online player is robbing it, so friends can come help.</summary>
    public class HeistPing : MonoBehaviour
    {
        static HeistPing I;
        float until;

        public static void Show(Vector3 pos, string who)
        {
            Clear();
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "HeistPing";
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.position = pos + Vector3.up * 30f;
            go.transform.localScale = new Vector3(1.2f, 30f, 1.2f);
            Renderer r = go.GetComponent<Renderer>();
            r.material.color = new Color(1f, 0.1f, 0.1f, 0.6f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (r.material.HasProperty("_EmissionColor")) { r.material.EnableKeyword("_EMISSION"); r.material.SetColor("_EmissionColor", new Color(2f, 0.1f, 0.1f)); }
            I = go.AddComponent<HeistPing>();
            I.until = Time.time + 150f;
            if (GameManager.I != null && GameManager.I.Player != null && (GameManager.I.Player.transform.position - pos).sqrMagnitude < 80f * 80f)
                Subtitles.Say(who, "Ekip, buraya gelin! Kasayı açıyorum!", new Color(1f, 0.4f, 0.4f));
        }

        public static void Clear()
        {
            if (I != null) Destroy(I.gameObject);
            I = null;
        }

        void Update()
        {
            float s = 1.1f + Mathf.Sin(Time.time * 4f) * 0.25f;
            transform.localScale = new Vector3(s, 30f, s);
            if (Time.time > until) Clear();
        }
    }
}
