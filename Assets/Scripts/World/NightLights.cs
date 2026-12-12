using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Real light pools under the street lamps nearest to the player at night. Hundreds of real lights would be far
    /// too expensive, so a small pool of point lights hops to the closest lamps.
    /// </summary>
    public class NightLights : MonoBehaviour
    {
        private const int PoolSize = 8;
        private readonly List<Light> pool = new List<Light>();
        private float timer;
        private float strength;
        // cheap fake light pools painted on the ground under every lamp (the real lights only reach the nearest 8)
        private Material poolMat;
        private bool poolsBuilt;
        private float poolShown = -1f;

        void BuildPools()
        {
            List<Vector3> lamps = MeshFactory.StreetLamps;
            if (lamps.Count == 0) return;
            poolsBuilt = true;
            const int N = 64;
            Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) return;
            poolMat = new Material(sh);
            poolMat.SetTexture("_BaseMap", tex);
            poolMat.SetFloat("_Surface", 1f);
            poolMat.SetFloat("_Blend", 2f);   // additive
            poolMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            poolMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            poolMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            poolMat.SetInt("_ZWrite", 0);
            poolMat.renderQueue = 3001;
            poolMat.enableInstancing = true;
            poolMat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
            Mesh quad = new Mesh();
            quad.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            GameObject root = new GameObject("LampPools");
            root.transform.SetParent(transform, false);
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 at = lamps[i];
                RaycastHit hit;
                float gy = Physics.Raycast(at, Vector3.down, out hit, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point.y : 0.2f;
                GameObject q = new GameObject("Pool");
                q.transform.SetParent(root.transform, false);
                q.transform.position = new Vector3(at.x, gy + 0.06f, at.z);
                q.transform.localScale = new Vector3(4.2f, 1f, 4.2f);
                q.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer mr = q.AddComponent<MeshRenderer>();
                mr.sharedMaterial = poolMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject g = new GameObject("LampLight" + i);
                g.transform.SetParent(transform, false);
                Light l = g.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 17f;
                l.color = new Color(1f, 0.78f, 0.45f);
                l.shadows = LightShadows.None;
                l.intensity = 0f;
                l.enabled = false;
                pool.Add(l);
            }
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.DayNight == null || g.Phase != GamePhase.Playing) return;
            if (InteriorManager.I != null && InteriorManager.I.Inside && !ShopPortals.Inside) { SetAll(false); return; }

            float night = g.DayNight.NightAmount;
            strength = Mathf.MoveTowards(strength, night > 0.25f ? 1f : 0f, Time.deltaTime * 0.5f);
            // fake ground pools disabled: the radial texture was lost in builds and they drew as yellow squares on the roads
            if (poolMat != null && Mathf.Abs(poolShown - strength) > 0.02f)
            {
                poolShown = strength;
                poolMat.SetColor("_BaseColor", new Color(1f, 0.7f, 0.42f, 0.2f * strength));
            }
            if (strength <= 0.01f) { SetAll(false); return; }

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 0.4f;

            // pick the PoolSize lamps closest to the player
            Vector3 p = ShopPortals.StreetPlayerPos;
            List<Vector3> lamps = MeshFactory.StreetLamps;
            int[] best = new int[PoolSize];
            float[] bestD = new float[PoolSize];
            for (int i = 0; i < PoolSize; i++) { best[i] = -1; bestD[i] = 70f * 70f; }
            for (int i = 0; i < lamps.Count; i++)
            {
                float d = (lamps[i] - p).sqrMagnitude;
                if (d >= bestD[PoolSize - 1]) continue;
                int k = PoolSize - 1;
                while (k > 0 && bestD[k - 1] > d) { bestD[k] = bestD[k - 1]; best[k] = best[k - 1]; k--; }
                bestD[k] = d; best[k] = i;
            }
            for (int i = 0; i < PoolSize; i++)
            {
                Light l = pool[i];
                if (best[i] < 0) { l.enabled = false; continue; }
                l.transform.position = lamps[best[i]] + Vector3.down * 0.4f;
                l.intensity = 5.5f * strength;
                l.enabled = true;
            }
        }

        void SetAll(bool on)
        {
            for (int i = 0; i < pool.Count; i++) if (pool[i].enabled != on) pool[i].enabled = on;
        }
    }
}
