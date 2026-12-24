using UnityEngine;

namespace ViceCity
{
    /// <summary>Skid marks on the rear wheels of the player's car while it slides or brakes hard.</summary>
    public class TyreFX : MonoBehaviour
    {
        static Material markMat, smokeMat;
        TrailRenderer[] marks = new TrailRenderer[2];
        ParticleSystem smoke;
        Vehicle v;
        float slip; bool wasSnowy; static Material trackMat;

        public static void Feed(Vehicle v, float slip)
        {
            if (v == null || v.def == null || v.def.boat) return;
            TyreFX fx = v.GetComponent<TyreFX>();
            if (fx == null) { fx = v.gameObject.AddComponent<TyreFX>(); fx.Build(v); }
            fx.slip = slip;
        }

        void Build(Vehicle veh)
        {
            v = veh;
            if (markMat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                markMat = new Material(sh);
                markMat.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f, 0.55f));
                markMat.SetFloat("_Surface", 1f);
                markMat.SetFloat("_Blend", 0f);
                markMat.renderQueue = 3000;
                markMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                markMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                markMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                markMat.SetInt("_ZWrite", 0);
                smokeMat = new Material(markMat);
                smokeMat.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.88f, 0.35f));
            }
            float hw = v.def.width * 0.42f, rz = -v.def.length * 0.36f;
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject("SkidMark" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(i == 0 ? -hw : hw, 0.04f, rz);
                TrailRenderer tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = markMat;
                tr.time = 9f;
                tr.minVertexDistance = 0.4f;
                tr.widthMultiplier = 0.26f;
                tr.alignment = LineAlignment.TransformZ;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                tr.emitting = false;
                marks[i] = tr;
            }

            // tyre smoke removed: untextured particles drew as white squares
        }

        void LateUpdate()
        {
            if (v == null) return;
            bool player = GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle == v;
            bool grounded = Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 1.4f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            bool on = player && grounded && slip > 0.35f && v.SpeedKmh > 12f;
            bool snowy = player && WinterFun.Snow > 0.4f && !GInput.Linux; if (snowy != wasSnowy) { wasSnowy = snowy; if (trackMat == null) trackMat = WinterFun.Track(null); foreach (TrailRenderer m in marks) if (m != null) { m.sharedMaterial = snowy ? trackMat : markMat; m.time = snowy ? 24f : 9f; } }
            if (snowy) on = grounded && Mathf.Abs(v.SpeedKmh) > 1.5f;
            for (int i = 0; i < 2; i++) if (marks[i] != null) marks[i].emitting = on;
            if (smoke != null)
            {
                var em = smoke.emission;
                em.rateOverTime = on && !GInput.Light ? Mathf.Lerp(10f, 45f, slip) : (on ? 10f : 0f);
            }
            if (!player) slip = 0f;
        }
    }
}
