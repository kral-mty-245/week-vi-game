using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 7.5 winter festival, in all three cities: snowballs (G, or KAR TOPU on a phone) that people answer, snowmen that fall apart,
    /// a lit New Year tree on the main square, fireworks at midnight and on demand at the tree, a real countdown on 31 December,
    /// and footprints and tyre tracks in the snow.
    /// </summary>
    public class WinterFun : MonoBehaviour
    {
        public static WinterFun I;
        static GameManager G { get { return GameManager.I; } }

        /// <summary>How much snow lies on the ground of the city the player is in (0..1).</summary>
        public static float Snow { get { return NomiCity.On ? Shader.GetGlobalVector("_NomiYag").z : G != null && G.Weather != null ? G.Weather.SnowCover : 0f; } }
        static bool Outdoors { get { return !WeatherSystem.PlayerIndoors && !ShopPortals.Inside; } }

        void Awake() { I = this; }

        void Update()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) return;
            Transform p = G.Player.transform; float dt = Time.deltaTime; bool foot = G.Player.CurrentVehicle == null;
            if (snowCheck <= 0f) { snowCheck = 0.5f; snow = Outdoors ? Snow : 0f; } else snowCheck -= dt;
            if (GInput.GetKeyDown(KeyCode.G)) TryThrow();
            Balls(dt); if (!GInput.Light || GInput.Mobile) Prints(p.position, foot);
            Square(p, dt); Show(p, dt); Party();
        }
        float snowCheck, snow;

        // ------------------------------------------------------------------ snowballs
        class Ball { public Transform t; public Vector3 v; public bool mine; public float life; public Pedestrian from; }
        readonly List<Ball> balls = new List<Ball>(); float nextThrow, tipAt; int hits; bool told;
        static Material white; static Material White { get { if (white == null) { white = new Material(MaterialLibrary.Cloth(new Color(0.93f, 0.95f, 0.98f))) { name = "Kar" }; } return white; } }
        public int Hits { get { return hits; } }

        /// <summary>The player bends for a handful of snow and throws it where the camera looks.</summary>
        public void TryThrow()
        {
            if (G == null || G.Player == null || !G.CanControl || G.Player.CurrentVehicle != null || Time.time < nextThrow || Camera.main == null) return;
            if (snow < 0.35f) { if (Time.time > tipAt) { tipAt = Time.time + 6f; G.Notify(Outdoors ? "Yerde kar yok. Kar yağınca G ile kar topu atabilirsin." : "İçeride kar topu yok!", UITheme.Muted); } return; }
            nextThrow = Time.time + 0.55f; Transform cam = Camera.main.transform; PlayerController pl = G.Player; Vector3 from = pl.transform.position + Vector3.up * 1.55f + pl.transform.right * 0.3f + cam.forward * 0.4f;
            RaycastHit h; Vector3 aim = cam.position + cam.forward * 45f; if (Physics.Raycast(cam.position + cam.forward * 2.2f, cam.forward, out h, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) aim = h.point;
            float d = Vector3.Distance(from, aim), sp = 24f, time = d / sp; Vector3 v = (aim - from).normalized * sp + Vector3.up * (time * 9.81f * 0.5f);
            CharacterRig rig = pl.GetComponentInChildren<CharacterRig>(); if (rig != null && rig.anim != null) rig.anim.PlayGesture(CharacterAnimator.Gesture.Shove, 0.35f);
            Throw(from, v, true, null); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Whiz, from, 0.25f, 0.8f); if (!told) { told = true; G.Notify("Kar topu! İnsanlar karşılık verebilir.", UITheme.Cyan); }
        }
        public void Throw(Vector3 from, Vector3 v, bool mine, Pedestrian ped)
        {
            if (balls.Count > 40) return; GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>()); g.name = "KarTopu"; g.transform.SetParent(transform, false); g.transform.position = from; g.transform.localScale = Vector3.one * 0.13f; g.GetComponent<Renderer>().sharedMaterial = White; g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            balls.Add(new Ball { t = g.transform, v = v, mine = mine, from = ped, life = 4f });
        }
        void Balls(float dt)
        {
            for (int i = balls.Count - 1; i >= 0; i--)
            {
                Ball b = balls[i]; b.life -= dt; if (b.t == null) { balls.RemoveAt(i); continue; } Vector3 a = b.t.position; b.v += Vector3.down * 9.81f * dt; Vector3 c = a + b.v * dt; RaycastHit h; bool end = b.life <= 0f;
                if (Physics.SphereCast(a, 0.07f, b.v, out h, (c - a).magnitude + 0.02f, ~(1 << 2), QueryTriggerInteraction.Ignore) && !Own(b, h.collider)) { Splat(h.point, h.normal, 14); Hit(b, h); end = true; }
                else if (!b.mine && G.Player != null && (G.Player.transform.position + Vector3.up * 1.1f - c).sqrMagnitude < 0.5f) { Splat(c, -b.v.normalized, 14); HitMe(); end = true; }
                if (end) { Destroy(b.t.gameObject); balls.RemoveAt(i); } else b.t.position = c;
            }
        }
        static bool Own(Ball b, Collider c) { return b.mine ? c.GetComponentInParent<PlayerController>() != null : b.from != null && c.GetComponentInParent<Pedestrian>() == b.from; }
        void Hit(Ball b, RaycastHit h)
        {
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.FootstepSand, h.point, 0.8f, 1.3f);
            Man m = null; foreach (Man q in men) if (q.root != null && h.collider.transform.IsChildOf(q.root)) m = q; if (m != null) { Break(m, b.v); return; }
            if (!b.mine) { if (h.collider.GetComponentInParent<PlayerController>() != null) HitMe(); return; }
            Pedestrian p = h.collider.GetComponentInParent<Pedestrian>(); if (p == null) return; p.OnSnowball(); hits++;
            if (hits % 10 == 0) { G.AddMoney(250f); G.Notify("Kar topu ustası! " + hits + " isabet, +$250", UITheme.Cyan); }
        }
        void HitMe()
        {
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.FootstepSand, 0.7f, 1.2f); CameraRig r = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null; if (r != null) r.Shake(0.12f);
            if (Time.time > tipAt) { tipAt = Time.time + 8f; G.Notify("Kar topu yedin! G ile karşılık ver.", UITheme.Cyan); }
        }
        static Material puff;
        /// <summary>A little cloud of snow.</summary>
        public static void Splat(Vector3 at, Vector3 n, int count, float big = 1f)
        {
            if (puff == null) { Shader s = Resources.Load<Shader>("Fx/Puf"); if (s == null || !s.isSupported) return; puff = new Material(s) { name = "KarPuf" }; }
            GameObject go = new GameObject("KarPuf"); go.transform.position = at; go.transform.rotation = Quaternion.LookRotation(n.sqrMagnitude > 0.01f ? n : Vector3.up); ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * big, 3f * big); m.startSize = new ParticleSystem.MinMaxCurve(0.07f * big, 0.30f * big); m.startColor = new Color(0.94f, 0.96f, 1f, 0.9f); m.gravityModifier = 0.7f; m.simulationSpace = ParticleSystemSimulationSpace.World; m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) }); var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 0.05f * big; var c = ps.colorOverLifetime; c.enabled = true; Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }); c.color = g;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = puff; r.shadowCastingMode = ShadowCastingMode.Off; ps.Play();
        }

        // ------------------------------------------------------------------ the square: tree, lights, snowmen
        class Man { public Transform root; public bool broken; public float back; public Vector3 pos; public float yaw; }
        readonly List<Man> men = new List<Man>(); string builtFor; Transform square; Vector3 treeAt; readonly Material[] bulbs = new Material[5]; float blink; int phase; Light glow; float promptAt; bool prompted;
        static readonly Color[] BulbColors = { new Color(1f, 0.16f, 0.12f), new Color(0.2f, 1f, 0.35f), new Color(0.25f, 0.5f, 1f), new Color(1f, 0.72f, 0.2f), new Color(1f, 0.35f, 0.85f) };
        static bool Season { get { if (WeatherSystem.Winter) return true; int m = DateTime.Now.Month, d = DateTime.Now.Day; return m == 12 || m == 1 && d <= 10; } }
        static string CityNow { get { return NomiCity.On ? "nomi" : OrtakoyMap.GameMode || OrtakoyMap.PlayerInside ? "ortakoy" : "la"; } }

        /// <summary>A flat free place near the start of the city. Null: none found.</summary>
        static Vector3? Free(Vector3 c, float r0, float r1, Vector3 half, List<Vector3> taken, float apart, bool seen = false)
        {
            RaycastHit h; int mask = ~(1 << 2);
            for (float r = r0; r <= r1; r += 2.5f) for (int a = 0; a < 16; a++)
            {
                float an = (a + r * 0.37f) / 16f * Mathf.PI * 2f; Vector3 q = c + new Vector3(Mathf.Cos(an) * r, 0f, Mathf.Sin(an) * r); bool near = false; foreach (Vector3 t in taken) if ((t - q).sqrMagnitude < apart * apart) near = true; if (near) continue;
                if (!Physics.Raycast(q + Vector3.up * 40f, Vector3.down, out h, 60f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - c.y) > 1.2f || h.normal.y < 0.97f) continue; if (Road(h.point, half.x)) continue;
                if (Physics.CheckBox(h.point + Vector3.up * (half.y + 0.35f), half, Quaternion.identity, mask, QueryTriggerInteraction.Ignore)) continue; bool level = true; for (int k = 0; k < 4 && level; k++) { RaycastHit g; Vector3 e = h.point + new Vector3(k % 2 == 0 ? half.x : -half.x, 1f, k < 2 ? half.z : -half.z); level = Physics.Raycast(e, Vector3.down, out g, 2f, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(g.point.y - h.point.y) < 0.25f; }
                if (level && (!seen || !Physics.Linecast(c + Vector3.up * 2.4f, h.point + Vector3.up * 4.6f, mask, QueryTriggerInteraction.Ignore))) return h.point;
            }
            return null;
        }
        static readonly List<Vector3> way = new List<Vector3>();
        /// <summary>Is this place on (or right beside) a carriageway?</summary>
        static bool Road(Vector3 p, float r)
        {
            if (NomiCity.On) { way.Clear(); if (!NomiCity.FindRoute(p, p + Vector3.forward * 30f, way)) return false; for (int i = 1; i < way.Count; i++) { Vector3 a = way[i - 1], d = way[i] - a; d.y = 0f; Vector3 q = p - a; q.y = 0f; if (q.sqrMagnitude < 4f && i == 1) continue; float k = d.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(q, d) / d.sqrMagnitude) : 0f; if ((q - d * k).magnitude < r + 8.5f) return true; } return false; }
            if (CityNow == "ortakoy") return OrtakoyMap.OnStreet(p, r + 0.8f);
            int a1, b1; Vector3 at, t; return CityGenerator.NearestRoadPoint(p, out a1, out b1, out at, out t) && (new Vector2(at.x - p.x, at.z - p.z)).magnitude < r + 9f;
        }

        void Square(Transform p, float dt)
        {
            string c = CityNow; if (builtFor != c || square != null && !Season) { if (square != null) { Destroy(square.gameObject); square = null; men.Clear(); } builtFor = null; }
            if (builtFor == null && Season && Outdoors && !GInput.Linux) { Vector3 s = G.CityStart; if ((s - p.position).sqrMagnitude > 160f * 160f) return; if (wait > 0f) { wait -= dt; return; } wait = 3f; builtFor = c; Build(s); }
            if (square == null) return;
            blink -= dt; if (blink <= 0f) { blink = 0.45f; phase++; for (int i = 0; i < 5; i++) if (bulbs[i] != null) bulbs[i].SetColor("_BaseColor", BulbColors[i] * ((i + phase) % 5 < 3 ? 3.4f : 0.5f)); if (glow != null) glow.color = Color.Lerp(BulbColors[phase % 5], new Color(1f, 0.85f, 0.6f), 0.55f); }
            foreach (Man m in men) if (m.broken) { m.back -= dt; if (m.back <= 0f && (m.pos - p.position).sqrMagnitude > 30f * 30f) { m.broken = false; Snowman(m); } }
                else if (m.root != null && G.Player.CurrentVehicle != null && (m.pos - G.Player.CurrentVehicle.transform.position).sqrMagnitude < 5.5f && G.Player.CurrentVehicle.SpeedKmh > 6f) Break(m, G.Player.CurrentVehicle.transform.forward * 9f);
            bool at = G.Player.CurrentVehicle == null && (treeAt - p.position).sqrMagnitude < 5.5f * 5.5f && show <= 0 && Time.time > promptAt;
            if (at) { prompted = true; if (G.Hud != null) G.Hud.SetPrompt("[E] Havai fişek gösterisini başlat"); if (GInput.GetKeyDown(KeyCode.E) && G.CanControl) { promptAt = Time.time + 45f; StartShow(26, "Yılbaşı gösterisi başlıyor!"); } }
            else if (prompted) { prompted = false; if (G.Hud != null) G.Hud.SetPrompt(""); }
        }
        float wait = 4f;

        void Build(Vector3 s)
        {
            square = new GameObject("KisSenligi").transform; square.SetParent(transform, false); men.Clear(); List<Vector3> taken = new List<Vector3> { s }; float big = 1f; Vector3 room = new Vector3(2.4f, 5f, 2.4f); Vector3? t = Free(s, 9f, 60f, room, taken, 7f, true); if (!t.HasValue) { big = 0.68f; t = Free(s, 6f, 60f, room * 0.7f, taken, 5f, true); } if (!t.HasValue) t = Free(s, 6f, 80f, room * 0.7f, taken, 5f);
            if (t.HasValue) { treeAt = t.Value; taken.Add(treeAt); Tree(treeAt, big); } else treeAt = Vector3.one * 1e6f; System.Random r = new System.Random(24); int made = 0;
            for (int i = 0; i < 6; i++) { Vector3? q = Free(s + new Vector3((float)r.NextDouble() * 50f - 25f, 0f, (float)r.NextDouble() * 50f - 25f), 4f, 34f, new Vector3(0.7f, 0.9f, 0.7f), taken, 6f); if (!q.HasValue) continue; taken.Add(q.Value); Man m = new Man { pos = q.Value, yaw = (float)r.NextDouble() * 360f }; men.Add(m); Snowman(m); made++; }
            Debug.Log("[Kis] " + builtFor + " agac " + (t.HasValue ? treeAt.ToString("0") : "yok") + " kardan adam " + made);
        }

        static GameObject Prim(PrimitiveType k, Transform par, Vector3 at, Vector3 size, Material m, bool shadow = true) { GameObject g = GameObject.CreatePrimitive(k); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(par, false); g.transform.localPosition = at; g.transform.localScale = size; Renderer r = g.GetComponent<Renderer>(); r.sharedMaterial = m; if (!shadow) r.shadowCastingMode = ShadowCastingMode.Off; return g; }

        void Snowman(Man m)
        {
            Transform r = new GameObject("KardanAdam").transform; r.SetParent(square, false); r.position = m.pos; r.rotation = Quaternion.Euler(0f, m.yaw, 0f); m.root = r; Material coal = MaterialLibrary.Cloth(new Color(0.05f, 0.05f, 0.055f)), carrot = MaterialLibrary.Cloth(new Color(0.95f, 0.45f, 0.10f)), scarf = MaterialLibrary.Cloth(Color.HSVToRGB(Mathf.Repeat(m.yaw * 0.013f, 1f), 0.75f, 0.7f)), stick = MaterialLibrary.Wood;
            Prim(PrimitiveType.Sphere, r, new Vector3(0f, 0.38f, 0f), new Vector3(0.95f, 0.86f, 0.95f), White); Prim(PrimitiveType.Sphere, r, new Vector3(0f, 0.98f, 0f), Vector3.one * 0.68f, White); Prim(PrimitiveType.Sphere, r, new Vector3(0f, 1.44f, 0f), Vector3.one * 0.46f, White);
            for (int s = -1; s <= 1; s += 2) { Prim(PrimitiveType.Sphere, r, new Vector3(s * 0.085f, 1.51f, 0.195f), Vector3.one * 0.05f, coal, false); GameObject a = Prim(PrimitiveType.Cylinder, r, new Vector3(s * 0.52f, 1.12f, 0.02f), new Vector3(0.035f, 0.30f, 0.035f), stick); a.transform.localRotation = Quaternion.Euler(0f, 0f, s * -62f); GameObject f = Prim(PrimitiveType.Cylinder, r, new Vector3(s * 0.74f, 1.30f, 0.02f), new Vector3(0.02f, 0.09f, 0.02f), stick); f.transform.localRotation = Quaternion.Euler(0f, 0f, s * -12f); }
            for (int i = 0; i < 5; i++) { float a = (i - 2) * 0.32f; Prim(PrimitiveType.Sphere, r, new Vector3(Mathf.Sin(a) * 0.17f, 1.385f + a * a * 0.055f, 0.195f - a * a * 0.05f), Vector3.one * 0.028f, coal, false); }
            for (int i = 0; i < 3; i++) Prim(PrimitiveType.Sphere, r, new Vector3(0f, 0.86f + i * 0.13f, 0.325f - (i == 1 ? 0f : 0.015f)), Vector3.one * 0.05f, coal, false);
            GameObject n = new GameObject("Burun"); n.transform.SetParent(r, false); n.transform.localPosition = new Vector3(0f, 1.45f, 0.21f); n.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); n.AddComponent<MeshFilter>().sharedMesh = Cone(); n.AddComponent<MeshRenderer>().sharedMaterial = carrot; n.transform.localScale = new Vector3(0.06f, 0.24f, 0.06f);
            Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 1.255f, 0f), new Vector3(0.42f, 0.045f, 0.42f), scarf); GameObject e = Prim(PrimitiveType.Cube, r, new Vector3(0.13f, 1.08f, 0.31f), new Vector3(0.10f, 0.36f, 0.03f), scarf); e.transform.localRotation = Quaternion.Euler(-14f, 0f, 6f);
            Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 1.63f, -0.02f), new Vector3(0.52f, 0.015f, 0.52f), coal); Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 1.77f, -0.02f), new Vector3(0.33f, 0.135f, 0.33f), coal); Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 1.67f, -0.02f), new Vector3(0.34f, 0.03f, 0.34f), scarf, false);
            CapsuleCollider c = r.gameObject.AddComponent<CapsuleCollider>(); c.center = new Vector3(0f, 0.8f, 0f); c.height = 1.6f; c.radius = 0.36f; c.isTrigger = false; r.gameObject.layer = CityGenerator.SmallPropLayer;
        }
        /// <summary>The snowman falls apart: every ball and his hat fly off.</summary>
        void Break(Man m, Vector3 v)
        {
            if (m.broken || m.root == null) return; m.broken = true; m.back = 60f; Splat(m.pos + Vector3.up, Vector3.up, 40, 2.4f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.FootstepSand, m.pos, 1f, 0.7f); Destroy(m.root.GetComponent<Collider>());
            for (int i = m.root.childCount - 1; i >= 0; i--) { Transform q = m.root.GetChild(i); if (q.localScale.x < 0.08f && q.localScale.y < 0.08f) { Destroy(q.gameObject); continue; } Rigidbody b = q.gameObject.AddComponent<Rigidbody>(); q.gameObject.layer = 2; SphereCollider s = q.gameObject.AddComponent<SphereCollider>(); s.radius = 0.4f; b.mass = 2f; b.linearVelocity = v * 0.22f + new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(1f, 3.4f), UnityEngine.Random.Range(-1.4f, 1.4f)); b.angularVelocity = UnityEngine.Random.insideUnitSphere * 6f; Destroy(q.gameObject, 9f + i * 0.1f); }
            Destroy(m.root.gameObject, 11f); m.root = null;
        }

        static Mesh cone; static Mesh Cone()
        {
            if (cone != null) return cone; const int N = 12; List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<int> t = new List<int>(); for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N; Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)); int k = v.Count; v.Add(p * 0.5f); v.Add(Vector3.up); v.Add(q * 0.5f); n.Add((p + Vector3.up * 0.3f).normalized); n.Add((p + q + Vector3.up * 0.6f).normalized); n.Add((q + Vector3.up * 0.3f).normalized); t.Add(k); t.Add(k + 1); t.Add(k + 2); }
            cone = new Mesh { name = "Koni" }; cone.SetVertices(v); cone.SetNormals(n); cone.SetTriangles(t, 0); cone.RecalculateBounds(); return cone;
        }

        void Tree(Vector3 at, float big)
        {
            Transform r = new GameObject("YilbasiAgaci").transform; r.SetParent(square, false); r.position = at; r.localScale = Vector3.one * big; const float H = 9.2f; bool fine = MaterialLibrary.Fancy; System.Random d = new System.Random(31); Material leaf = fine ? MaterialLibrary.Leaves(new Color(0.09f, 0.27f, 0.12f), 0.42f) : MaterialLibrary.Cloth(new Color(0.08f, 0.30f, 0.14f));
            Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 0.7f, 0f), new Vector3(0.5f, 0.8f, 0.5f), MaterialLibrary.PalmTrunk); Prim(PrimitiveType.Cylinder, r, new Vector3(0f, 0.18f, 0f), new Vector3(2.2f, 0.2f, 2.2f), MaterialLibrary.Cloth(new Color(0.55f, 0.08f, 0.09f)));
            const int L = 8;
            if (fine) { List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>(); for (int i = 0; i < 11; i++) { float k = i / 10f, w = Mathf.Lerp(2.35f, 0.30f, k); MaterialLibrary.Crown(d, new Vector3(0f, 1.6f + k * (H - 2.1f), 0f), new Vector3(w, 0.78f, w), i < 6 ? 60 : 34, v, n, uv, t); } Mesh m = new Mesh { name = "YilbasiAgaci", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); GameObject g = new GameObject("Yaprak"); g.transform.SetParent(r, false); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = leaf; }
            else for (int i = 0; i < L; i++) { float k = i / (float)L, w = Mathf.Lerp(5.4f, 1.3f, k); GameObject g = new GameObject("Kat"); g.transform.SetParent(r, false); g.transform.localPosition = new Vector3(0f, 1f + k * (H - 2.2f), 0f); g.transform.localScale = new Vector3(w, 2.2f, w); g.AddComponent<MeshFilter>().sharedMesh = Cone(); g.AddComponent<MeshRenderer>().sharedMaterial = leaf; }
            // baubles and lights on a spiral, one mesh for each colour
            for (int c = 0; c < 5; c++) { bulbs[c] = new Material(MaterialLibrary.UnlitShader) { name = "Ampul" + c }; bulbs[c].SetColor("_BaseColor", BulbColors[c] * 3f); }
            Material[] ball = { MaterialLibrary.CarPaint(new Color(0.75f, 0.05f, 0.06f)), MaterialLibrary.CarPaint(new Color(0.90f, 0.68f, 0.20f)), MaterialLibrary.CarPaint(new Color(0.12f, 0.25f, 0.70f)) }; List<CombineInstance>[] ci = new List<CombineInstance>[8]; for (int i = 0; i < 8; i++) ci[i] = new List<CombineInstance>(); GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); Mesh sph = tmp.GetComponent<MeshFilter>().sharedMesh; Destroy(tmp); Mesh small = Small();
            for (int i = 0; i < 230; i++) { float k = i / 229f, y = 1.0f + k * (H - 1.5f), w = Mathf.Lerp(2.62f, 0.34f, k), a = i * 0.41f; ci[i % 5].Add(new CombineInstance { mesh = small, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * w, y, Mathf.Sin(a) * w), Quaternion.identity, Vector3.one * 0.085f) }); }
            for (int i = 0; i < 46; i++) { float k = (i + 0.5f) / 46f, y = 1.1f + k * (H - 2.2f), w = Mathf.Lerp(2.52f, 0.45f, k), a = i * 2.4f; ci[5 + i % 3].Add(new CombineInstance { mesh = sph, transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * w, y, Mathf.Sin(a) * w), Quaternion.identity, Vector3.one * Mathf.Lerp(0.34f, 0.2f, k)) }); }
            for (int i = 0; i < 8; i++) { Mesh m = new Mesh { name = "Sus" + i, indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(ci[i].ToArray()); GameObject g = new GameObject("Sus"); g.transform.SetParent(r, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = i < 5 ? bulbs[i] : ball[i - 5]; if (i < 5) q.shadowCastingMode = ShadowCastingMode.Off; }
            // the star
            Material gold = new Material(MaterialLibrary.UnlitShader) { name = "Yildiz" }; gold.SetColor("_BaseColor", new Color(1f, 0.78f, 0.25f) * 3.2f); for (int i = 0; i < 5; i++) { GameObject s = new GameObject("Yildiz"); s.transform.SetParent(r, false); s.transform.localPosition = new Vector3(0f, H + 0.05f, 0f); s.transform.localRotation = Quaternion.Euler(0f, 0f, i * 72f); s.transform.localScale = new Vector3(0.34f, 0.62f, 0.12f); s.AddComponent<MeshFilter>().sharedMesh = Cone(); s.AddComponent<MeshRenderer>().sharedMaterial = gold; }
            // presents
            for (int i = 0; i < 9; i++) { float a = i * 0.7f + 0.2f, w = 1.55f + (i % 3) * 0.35f, s = 0.32f + 0.06f * (i * 7 % 5); Quaternion q = Quaternion.Euler(0f, i * 53f, 0f); Vector3 p = new Vector3(Mathf.Cos(a) * w, s * 0.5f + (w < 2.2f ? 0.02f : 0f), Mathf.Sin(a) * w); Material box = MaterialLibrary.Cloth(Color.HSVToRGB(i * 0.137f % 1f, 0.7f, 0.65f)), rib = MaterialLibrary.Cloth(i % 2 == 0 ? new Color(0.95f, 0.85f, 0.4f) : new Color(0.95f, 0.95f, 0.95f)); if (w < 2.2f) p.y += 0.36f; Prim(PrimitiveType.Cube, r, p, new Vector3(s, s, s * 1.2f), box).transform.localRotation = q; Prim(PrimitiveType.Cube, r, p, new Vector3(s * 0.18f, s * 1.03f, s * 1.23f), rib, false).transform.localRotation = q; Prim(PrimitiveType.Cube, r, p, new Vector3(s * 1.03f, s * 1.04f, s * 0.2f), rib, false).transform.localRotation = q; }
            CapsuleCollider cc = r.gameObject.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0f, H * 0.5f, 0f); cc.radius = 1.3f; cc.height = H; if (!GInput.Light) { glow = new GameObject("Isik").AddComponent<Light>(); glow.transform.SetParent(r, false); glow.transform.localPosition = new Vector3(0f, 3.2f, 0f); glow.type = LightType.Point; glow.range = 16f; glow.intensity = NomiCity.On ? 9f : 5f; glow.shadows = LightShadows.None; }
        }
        static Mesh smallBall; static Mesh Small()
        {
            if (smallBall != null) return smallBall; Vector3[] p = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }; int[] t = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 }; smallBall = new Mesh { name = "Ampul" }; smallBall.vertices = p; smallBall.normals = p; smallBall.triangles = t; smallBall.RecalculateBounds(); return smallBall;
        }

        // ------------------------------------------------------------------ fireworks
        int show; float next; float lastHour = -1f; static Material spark;
        public void StartShow(int shots, string text) { show = Mathf.Max(show, shots); next = Time.time + 0.6f; if (!string.IsNullOrEmpty(text)) G.Notify(text, UITheme.Pink); }
        void Show(Transform p, float dt)
        {
            float h = G.DayNight != null ? G.DayNight.TimeOfDay : 12f; if (lastHour >= 23f && h < 1f && !G.InCutscene && CityNow != "la") StartShow(16, "Gece yarısı! Havai fişek gösterisi başladı."); lastHour = h;
            if (show <= 0 || Time.time < next) return; show--; next = Time.time + (show < 6 ? 0.22f : UnityEngine.Random.Range(0.35f, 0.9f)); Transform cam = Camera.main != null ? Camera.main.transform : p; Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized; if (f.sqrMagnitude < 0.1f) f = Vector3.forward;
            Vector3 o = treeAt.x < 1e5f && square != null && (treeAt - p.position).sqrMagnitude < 90f * 90f ? treeAt : p.position; Rocket(o + f * UnityEngine.Random.Range(95f, 150f) + Vector3.Cross(Vector3.up, f) * UnityEngine.Random.Range(-60f, 60f), UnityEngine.Random.Range(36f, 60f));
        }
        static Material SparkMat { get { if (spark == null) { Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit"); spark = new Material(s) { name = "FisekKivilcim" }; const int S = 32; Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true); for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float u = (x + 0.5f) / S * 2f - 1f, w = (y + 0.5f) / S * 2f - 1f, a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + w * w)); t.SetPixel(x, y, new Color(a * a, a * a, a * a, a * a)); } t.Apply(); spark.SetTexture("_BaseMap", t); spark.SetFloat("_Surface", 1f); spark.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); spark.SetInt("_DstBlend", (int)BlendMode.One); spark.SetInt("_ZWrite", 0); spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); spark.renderQueue = 3020; spark.SetColor("_BaseColor", Color.white * (NomiCity.On ? 6f : 3.2f)); } return spark; } }
        /// <summary>One rocket: it climbs with a tail, then bursts into a ball, a ring or a willow.</summary>
        void Rocket(Vector3 at, float height)
        {
            GameObject g = new GameObject("Fisek"); g.transform.position = at; Fisek r = g.AddComponent<Fisek>(); r.top = at.y + height; r.kind = UnityEngine.Random.Range(0, 4); r.mat = SparkMat; r.a = Color.HSVToRGB(UnityEngine.Random.value, 0.85f, 1f); r.b = UnityEngine.Random.value < 0.5f ? r.a : Color.HSVToRGB(UnityEngine.Random.value, 0.7f, 1f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Whiz, 0.12f, 0.5f);
        }

        // ------------------------------------------------------------------ the real New Year: countdown of the computer's own clock
        int lastCount = -1; double yearNet = -1; bool yearDone;
        /// <summary>7.11, online: midnight on the common clock.</summary>
        public void NewYearAt(double when) { yearNet = when; }
        void Party()
        {
            DateTime n = DateTime.Now;
            if (yearNet > 0 && NetSession.Playing)
            {
                double left = yearNet - NetSession.I.Now; if (left > 0 && left <= 10) { int c = Mathf.CeilToInt((float)left); if (c != lastCount) { lastCount = c; G.Notify("Hep birlikte yeni yıla " + c + "...", UITheme.Amber); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.7f, 1f); } }
                else if (left <= 0 && left > -90 && !yearDone) { yearDone = true; lastCount = -1; StartShow(140, "HEP BİRLİKTE MUTLU YILLAR! HOŞ GELDİN " + (n.Month == 1 ? n.Year : n.Year + 1) + "!"); }
                return;
            } if (n.Month == 12 && n.Day == 31 && n.Hour == 23 && n.Minute == 59 && n.Second >= 50) { int c = 60 - n.Second; if (c != lastCount) { lastCount = c; G.Notify("Yeni yıla " + c + "...", UITheme.Amber); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.7f, 1f); } }
            else if (lastCount > 0 && n.Month == 1 && n.Day == 1 && n.Hour == 0 && n.Minute < 2) { lastCount = -1; StartShow(140, "MUTLU YILLAR! HOŞ GELDİN " + n.Year + "!"); }
        }

        /// <summary>QA steps for the scenario tester.</summary>
        public System.Collections.IEnumerator Qa(string[] q, Pedestrian man)
        {
            Transform p = G.Player.transform; string k = q.Length > 1 ? q[1] : "";
            if (k == "top") { if (man != null) { Vector3 to = man.transform.position + Vector3.up * 1.3f, from = p.position + Vector3.up * 1.55f + p.forward * 0.6f; float d = Vector3.Distance(from, to); Throw(from, (to - from).normalized * 24f + Vector3.up * (d / 24f * 9.81f * 0.5f), true, null); } else { nextThrow = 0f; TryThrow(); } }
            else if (k == "agac" || k == "adam") { Vector3 at = k == "agac" ? treeAt : men.Count > 0 ? men[0].pos : p.position; if (at.x < 1e5f) { float r = k == "agac" ? 13f : 3.2f; Vector3 d = G.CityStart - at; d.y = 0f; d.Normalize(); RaycastHit h; for (int i = 0; i < 16; i++) { Vector3 e = Quaternion.Euler(0f, i * 22.5f, 0f) * d; if (!Physics.SphereCast(at + Vector3.up * 1.8f + e * 3f, 0.4f, e, out h, r + 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { d = e; break; } } Vector3 s = at + d * r; if (Physics.Raycast(s + Vector3.up * 3f, Vector3.down, out h, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) s = h.point + Vector3.up * 0.1f; G.Player.Teleport(s, Quaternion.LookRotation(-d).eulerAngles.y); } }
            else if (k == "goster") StartShow(30, "Deneme gösterisi"); else if (k == "kir" && men.Count > 0) Break(men[0], p.forward * 8f);
            Debug.Log("[Kis] " + k + " kar=" + Snow.ToString("0.00") + " agac=" + (square != null ? treeAt.ToString("0") : "-") + " adam=" + men.Count + " isabet=" + hits + " top=" + balls.Count + " iz=" + pAt); yield return null;
        }

        // ------------------------------------------------------------------ footprints
        const int Max = 260; Mesh prints; Vector3[] pv; int pAt; class Walk { public Vector3 last; public int side; }
        readonly Dictionary<int, Walk> walks = new Dictionary<int, Walk>(); float walkCheck, keep; bool dirty;
        void Prints(Vector3 pos, bool foot)
        {
            if (snow < 0.4f && StreetPlus.Soft) { if (foot && G.Player.isActiveAndEnabled) Step(0, pos); return; }   // sand, wet shoes: only the player
            if (snow < 0.4f) { if (Time.time < keep) return; if (prints != null && dirty) { for (int i = 0; i < pv.Length; i++) pv[i] = Vector3.zero; prints.vertices = pv; dirty = false; } return; }
            if (foot && G.Player.isActiveAndEnabled) Step(0, pos); walkCheck -= Time.deltaTime; if (walkCheck > 0f) return; walkCheck = 0.12f; int n = Physics.OverlapSphereNonAlloc(pos, 18f, near, 1 << Pedestrian.PedestrianLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) { Pedestrian q = near[i].GetComponentInParent<Pedestrian>(); if (q != null) Step(q.gameObject.GetHashCode(), q.transform.position); } if (walks.Count > 90) walks.Clear();
        }
        static readonly Collider[] near = new Collider[96];
        void Step(int id, Vector3 p)
        {
            Walk w; if (!walks.TryGetValue(id, out w)) { walks[id] = new Walk { last = p }; return; } Vector3 d = p - w.last; d.y = 0f; float l = d.magnitude; if (l < 0.62f) return; if (l > 4f) { w.last = p; return; } RaycastHit h; w.last = p; w.side = 1 - w.side; if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out h, 1.6f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore) || h.normal.y < 0.8f || h.rigidbody != null || h.collider.GetComponentInParent<Vehicle>() != null) return;
            d /= l; Vector3 s = Vector3.Cross(h.normal, d); d = Vector3.Cross(s, h.normal); Vector3 c = h.point + h.normal * 0.018f + s * (w.side == 0 ? -0.10f : 0.10f); if (prints == null) MakePrints(); int k = pAt * 4; pAt = (pAt + 1) % Max; pv[k] = c - s * 0.075f - d * 0.17f; pv[k + 1] = c + s * 0.075f - d * 0.17f; pv[k + 2] = c + s * 0.075f + d * 0.17f; pv[k + 3] = c - s * 0.075f + d * 0.17f; prints.vertices = pv; prints.bounds = new Bounds(p, Vector3.one * 400f); dirty = true; keep = Time.time + 25f;
        }
        void MakePrints()
        {
            pv = new Vector3[Max * 4]; Vector2[] uv = new Vector2[Max * 4]; int[] t = new int[Max * 6]; Vector3[] nr = new Vector3[Max * 4]; for (int i = 0; i < Max; i++) { int k = i * 4, j = i * 6; uv[k] = new Vector2(0, 0); uv[k + 1] = new Vector2(1, 0); uv[k + 2] = new Vector2(1, 1); uv[k + 3] = new Vector2(0, 1); t[j] = k; t[j + 1] = k + 2; t[j + 2] = k + 1; t[j + 3] = k; t[j + 4] = k + 3; t[j + 5] = k + 2; for (int q = 0; q < 4; q++) nr[k + q] = Vector3.up; }
            prints = new Mesh { name = "AyakIzleri" }; prints.MarkDynamic(); prints.vertices = pv; prints.uv = uv; prints.normals = nr; prints.triangles = t; GameObject g = new GameObject("AyakIzleri"); g.transform.SetParent(transform, false); g.transform.position = Vector3.zero; g.AddComponent<MeshFilter>().sharedMesh = prints; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.sharedMaterial = Track(Shoe());
        }
        static Texture2D Shoe() { const int W = 32, H = 64; Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H; float w = v < 0.36f ? 0.62f : v < 0.5f ? 0.50f : 0.80f, a = Mathf.Clamp01((w - Mathf.Abs(u)) * 5f) * Mathf.Clamp01(v * 9f) * Mathf.Clamp01((1f - v) * 8f); if (v > 0.8f) a *= Mathf.Clamp01((1.02f - v - Mathf.Abs(u) * 0.16f) * 9f); a *= 0.82f + 0.18f * Mathf.Sign(Mathf.Sin(v * 70f)); t.SetPixel(x, y, new Color(1f, 1f, 1f, a)); } t.Apply(); return t; }
        /// <summary>Multiplies the snow under it a little darker: works by day and by night.</summary>
        public static Material Track(Texture2D tex)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "KarIzi" }; m.SetColor("_BaseColor", new Color(0.10f, 0.13f, 0.20f, 0.52f)); if (tex != null) m.SetTexture("_BaseMap", tex); m.SetFloat("_Surface", 1f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.renderQueue = 2990; return m;
        }
    }

    /// <summary>One firework rocket.</summary>
    public class Fisek : MonoBehaviour
    {
        public float top; public int kind; public Color a, b; public Material mat; float v = 46f, life; bool burst; ParticleSystem tail;
        ParticleSystem Make(string n) { GameObject g = new GameObject(n); g.transform.SetParent(transform, false); ParticleSystem p = g.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; var m = p.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 900; return p; }
        void Start() { tail = Make("Kuyruk"); var m = tail.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f); m.startSpeed = 0.6f; m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f); m.startColor = new Color(1f, 0.75f, 0.4f, 0.9f); var e = tail.emission; e.rateOverTime = 70f; tail.Play(); }
        void Update()
        {
            float dt = Time.deltaTime; if (!burst) { v = Mathf.Max(9f, v - 15f * dt); transform.position += Vector3.up * v * dt; if (transform.position.y >= top) Burst(); } else { life -= dt; if (life <= 0f) Destroy(gameObject); }
        }
        void Burst()
        {
            burst = true; life = 4.4f; tail.Stop(); for (int k = 0; k < (kind == 1 ? 2 : 1); k++)
            {
                ParticleSystem p = Make("Patlama"); var m = p.main; bool willow = kind == 2, ring = kind == 1 && k == 1; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(willow ? 2.4f : 1.3f, willow ? 3.6f : 2.2f); float s = willow ? 15f : 24f; m.startSpeed = ring ? new ParticleSystem.MinMaxCurve(s * 1.1f) : new ParticleSystem.MinMaxCurve(s * (kind == 3 ? 0.2f : 0.82f), s); m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f); m.startColor = willow ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.76f, 0.35f), new Color(1f, 0.9f, 0.6f)) : new ParticleSystem.MinMaxGradient(a, b); m.gravityModifier = willow ? 0.9f : 0.42f;
                var e = p.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(GInput.Light ? 70 : ring ? 70 : 190)) }); var sh = p.shape; sh.shapeType = ring ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere; sh.radius = 0.3f; if (ring) { sh.radiusThickness = 0f; sh.rotation = new Vector3(UnityEngine.Random.Range(50f, 110f), UnityEngine.Random.Range(0f, 180f), 0f); } var l = p.limitVelocityOverLifetime; l.enabled = true; l.dampen = 0.055f; l.limit = 2.5f;
                var c = p.colorOverLifetime; c.enabled = true; Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) }); c.color = g; var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f)));
                if (!GInput.Light) { var t = p.trails; t.enabled = true; t.ratio = willow ? 1f : 0.5f; t.lifetime = willow ? 0.28f : 0.14f; t.widthOverTrail = 0.35f; t.dieWithParticles = false; p.GetComponent<ParticleSystemRenderer>().trailMaterial = mat; } p.Play();
            }
            if (!GInput.Light) { Light q = new GameObject("Isik").AddComponent<Light>(); q.transform.SetParent(transform, false); q.type = LightType.Point; q.color = a; q.range = 130f; q.intensity = 60f; q.shadows = LightShadows.None; Destroy(q.gameObject, 0.28f); }
            GameManager G = GameManager.I; if (AudioManager.I != null && G != null && G.Player != null) { float d = Vector3.Distance(G.Player.transform.position, transform.position); AudioManager.I.PlaySfx2D(Sfx.Explosion, Mathf.Clamp(26f / Mathf.Max(60f, d), 0.03f, 0.3f), UnityEngine.Random.Range(1.3f, 1.8f)); }
        }
    }
}
