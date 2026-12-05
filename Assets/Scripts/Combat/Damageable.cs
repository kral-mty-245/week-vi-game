using UnityEngine;

namespace ViceCity
{
    public interface IDamageable
    {
        bool IsDead { get; }
        void TakeDamage(float amount, Vector3 point, Vector3 normal, bool headshot, GameObject source);
    }

    public class TimedDestroy : MonoBehaviour
    {
        public float life = 1f;
        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0) Destroy(gameObject);
        }
    }

    public static class VFX
    {
        private static Material lineMat;
        private static Material sparkMat;

        static Material LineMaterial
        {
            get
            {
                if (lineMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Unlit");
                    if (s == null) s = Shader.Find("Unlit/Color");
                    lineMat = new Material(s);
                    lineMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.35f) * 3f);
                }
                return lineMat;
            }
        }

        private static Material flashMat;

        /// <summary>Shared muzzle-flash material (was a fresh Material per shot, which leaked).</summary>
        static Material FlashMaterial
        {
            get
            {
                if (flashMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Unlit");
                    if (s == null) s = Shader.Find("Unlit/Color");
                    flashMat = new Material(s);
                    flashMat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f) * 3f);
                }
                return flashMat;
            }
        }

        static Material SparkMaterial
        {
            get
            {
                if (sparkMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (s == null) s = Shader.Find("Particles/Standard Unlit");
                    sparkMat = new Material(s);
                    sparkMat.SetColor("_BaseColor", new Color(1f, 0.65f, 0.2f) * 2f);
                }
                return sparkMat;
            }
        }

        public static void Tracer(Vector3 from, Vector3 to, Color color)
        {
            GameObject go = new GameObject("Tracer");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = 0.045f;
            lr.endWidth = 0.012f;
            lr.sharedMaterial = LineMaterial;
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.1f);
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            TimedDestroy td = go.AddComponent<TimedDestroy>();
            td.life = 0.075f;
        }

        public static void Impact(Vector3 pos, Vector3 normal, Color color)
        {
            GameObject go = new GameObject("Impact");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(normal);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.45f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
            main.startColor = new Color(color.r, color.g * 0.8f, color.b * 0.5f, 1f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.05f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2f;
            ps.Play();
            TimedDestroy td = go.AddComponent<TimedDestroy>();
            td.life = 1.1f;
        }

        public static void Blood(Vector3 pos, Vector3 normal)
        {
            GameObject go = new GameObject("Blood");
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            main.startColor = new Color(0.55f, 0.03f, 0.04f, 0.9f);
            main.maxParticles = 30;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 45f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            TimedDestroy td = go.AddComponent<TimedDestroy>(); td.life = 1.2f;
        }

        private static Material smokeMat, fireMat;
        private static Texture2D puffTex;

        /// <summary>
        /// Soft round, alpha-blended puff (smoke / flames). Built on the transparent URP Lit setup the water already uses
        /// in the player: the Particles/Unlit transparent variant is stripped from builds (puffs rendered as opaque squares).
        /// </summary>
        static Material Puff(bool fire)
        {
            if (fire && fireMat != null) return fireMat;
            if (!fire && smokeMat != null) return smokeMat;
            // fire: the bright unlit spark material; smoke: plain opaque lit grey (blocky puffs that match the art style)
            if (fire) { fireMat = SparkMaterial; return fireMat; }
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) return SparkMaterial;
            Material m = new Material(s);
            m.name = "PuffSmoke";
            m.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.17f, 1f));
            m.SetFloat("_Smoothness", 0f);
            smokeMat = m;
            return m;
        }

        private static Mesh puffMesh;

        /// <summary>A low-poly ball for smoke/fire puffs (opaque particles fade by shrinking instead of by alpha).</summary>
        static Mesh PuffMesh
        {
            get
            {
                if (puffMesh != null) return puffMesh;
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                puffMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.Destroy(tmp);
                return puffMesh;
            }
        }

        static Texture2D PuffTexture
        {
            get
            {
                if (puffTex != null) return puffTex;
                const int n = 64;
                Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);   // smooth, cloud-like falloff
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                puffTex = tex;
                return puffTex;
            }
        }

        /// <summary>A looping particle emitter attached to an object (engine smoke, fire). Stop it by destroying it.</summary>
        public static ParticleSystem Emitter(Transform parent, Vector3 local, Color a, Color b, float rate, float size, float speed, float life)
        {
            GameObject go = new GameObject("FxEmitter");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = -0.15f;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 14f; shape.radius = 0.25f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            // grow, then shrink away (opaque puffs cannot fade out)
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            AnimationCurve grow = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, grow);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Puff(a.r > 0.6f);   // bright colours = flames, dark = smoke
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = PuffMesh;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        public static void Explosion(Vector3 pos, float radius, float damage, bool hurtPlayer)
        {
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Explosion, pos, 1f);
            if (Camera.main != null)
            {
                CameraRig rig = Camera.main.GetComponent<CameraRig>();
                if (rig != null) rig.Shake(0.7f);
            }
            GameObject go = new GameObject("Explosion");
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.1f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.25f, 1f), new Color(1f, 0.15f, 0.04f, 1f));
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 55) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.5f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();

            GameObject lightGo = new GameObject("ExplosionLight");
            lightGo.transform.position = pos + Vector3.up * 2f;
            lightGo.transform.SetParent(go.transform, false);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = radius * 2.2f;
            l.intensity = 8f;
            l.color = new Color(1f, 0.55f, 0.2f);
            TimedDestroy lightTd = lightGo.AddComponent<TimedDestroy>(); lightTd.life = 0.35f;

            Collider[] hits = Physics.OverlapSphere(pos, radius);
            for (int i = 0; i < hits.Length; i++)
            {
                IDamageable d = hits[i].GetComponentInParent<IDamageable>();
                if (d != null && !d.IsDead)
                {
                    float dist = Vector3.Distance(pos, hits[i].ClosestPoint(pos));
                    float falloff = 1f - Mathf.Clamp01(dist / radius);
                    float dmg = damage * falloff;
                    // the car the player sits in shrugs off a nearby blast (no chain reaction killing the player)
                    Vehicle hv = d as Vehicle;
                    if (hv != null && hv.driver != null) dmg *= 0.4f;
                    d.TakeDamage(dmg, pos, Vector3.up, false, null);
                }
                Rigidbody rb = hits[i].GetComponentInParent<Rigidbody>();
                if (rb != null) rb.AddExplosionForce(14f, pos, radius, 1.5f, ForceMode.Impulse);
            }
            if (hurtPlayer && GameManager.I != null && GameManager.I.Player != null)
            {
                float pd = Vector3.Distance(pos, GameManager.I.Player.transform.position);
                if (pd < radius) GameManager.I.DamagePlayer(damage * (1f - pd / radius) * 0.55f, "patlama");
            }
            TimedDestroy td = go.AddComponent<TimedDestroy>(); td.life = 2.2f;
        }

        public static void Muzzle(Vector3 pos, Vector3 dir, Color color)
        {
            GameObject go = new GameObject("Muzzle");
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 7f;
            l.intensity = 4.5f;
            l.color = color;
            TimedDestroy td = go.AddComponent<TimedDestroy>(); td.life = 0.05f;
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flash.name = "Flash";
            flash.transform.position = pos;
            flash.transform.rotation = Quaternion.LookRotation(dir);
            flash.transform.localScale = Vector3.one * 0.28f;
            flash.transform.SetParent(go.transform, true);
            flash.GetComponent<Renderer>().sharedMaterial = FlashMaterial;
            flash.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            DestroyCollider(flash);
            TimedDestroy td2 = flash.AddComponent<TimedDestroy>(); td2.life = 0.05f;
        }

        static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
        }
    }
}
