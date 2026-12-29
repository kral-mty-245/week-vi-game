using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.10, Ortaköy: the light show on the bridge, baskets let down from the windows, sledging down the steepest street in winter and feeding the gulls at the quay.</summary>
    public partial class OrtakoyMap
    {
        bool more7; static GameManager G7 { get { return GameManager.I; } }
        void MoreTick(Vector3 w)
        {
            if (!more7) { more7 = true; Lights(); Baskets(); SledRun(); Gulls(); }
            Show(); foreach (Basket b in baskets) if ((b.at - w).sqrMagnitude < 8100f) Pull(b); if (sledding) Slide();
        }

        // ---------------------------------------------------------------- 21 the light show
        const int Groups = 12; readonly Material[] lamp7 = new Material[Groups]; GameObject show; float showAt; static readonly int Emis = Shader.PropertyToID("_EmissionColor"), Base7 = Shader.PropertyToID("_BaseColor");
        void Lights()
        {
            if (Slim) return; show = new GameObject("KopruIsiklari"); show.transform.SetParent(root, false); GameObject one = GameObject.CreatePrimitive(PrimitiveType.Cube); Mesh cube = one.GetComponent<MeshFilter>().sharedMesh; Destroy(one); List<CombineInstance>[] l = new List<CombineInstance>[Groups]; for (int i = 0; i < Groups; i++) l[i] = new List<CombineInstance>();
            const int N = 96; for (int k = -1; k <= 1; k += 2) for (int i = 0; i <= N; i++) { float u = i / (float)N; Vector3 p = Vector3.Lerp(BrA, BrB, u) + BrR * (k * 15f); p.y = Mathf.Lerp(70f, 162f, (2f * u - 1f) * (2f * u - 1f)) + 1f; l[i * Groups / (N + 1)].Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * 3.4f) }); }
            for (int e = 0; e < 2; e++) for (int k = -1; k <= 1; k += 2) for (int y = 0; y < 22; y++) { Vector3 p = (e == 0 ? BrA : BrB) + BrR * (k * 19.4f); p.y = 68f + y * 4.4f; l[(y / 2) % Groups].Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(p, Quaternion.identity, new Vector3(2.4f, 3.4f, 2.4f)) }); }
            for (int i = 0; i < Groups; i++) { GameObject g = new GameObject("Grup" + i); g.transform.SetParent(show.transform, false); Mesh m = new Mesh { name = "KopruIsik" + i }; m.CombineMeshes(l[i].ToArray(), true, true); g.AddComponent<MeshFilter>().sharedMesh = m; lamp7[i] = new Material(MaterialLibrary.Neon(Color.white, "kopru_gosteri")) { name = "KopruIsik" + i }; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = lamp7[i]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
        void Show()
        {
            if (show == null || G7.DayNight == null || Time.time < showAt) return; showAt = Time.time + 0.05f; float h = G7.DayNight.TimeOfDay; bool on = h > 19f || h < 6f; if (show.activeSelf != on) show.SetActive(on); if (!on) return; float t = Time.time; int turn = (int)(t / 24f) % 4;
            for (int i = 0; i < Groups; i++)
            {
                Color c; float s = 1f; if (turn == 0) c = Color.HSVToRGB(Mathf.Repeat(t * 0.09f + i / (float)Groups, 1f), 0.9f, 1f); else if (turn == 1) { c = (i + (int)(t * 2f)) % 4 < 2 ? new Color(1f, 0.05f, 0.05f) : Color.white; } else if (turn == 2) { c = new Color(0.1f, 0.35f, 1f); s = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 2.4f - i * 0.6f)); } else { c = Color.HSVToRGB(Mathf.Repeat(t * 0.05f, 1f), 0.8f, 1f); s = Mathf.Repeat(t * 7f, Groups) - i is float d && d >= 0f && d < 3f ? 1.3f : 0.3f; }
                lamp7[i].SetColor(Base7, c * s); lamp7[i].SetColor(Emis, c * (4.5f * s));
            }
        }

        // ---------------------------------------------------------------- 19 the basket from the window
        class Basket { public Vector3 at; public float up, y, wait; public int state; public Transform basket, rope; public GameObject bread, gift; public string who; }
        readonly List<Basket> baskets = new List<Basket>(); static readonly string[] Aunts = { "Ayşe Teyze", "Hatice Teyze", "Emine Teyze", "Nuri Amca", "Fatma Teyze", "Şükran Teyze" };
        static readonly string[] Ask = { "Evladım, bir ekmek alıp sepete koyar mısın? Dizlerim tutmuyor.", "Yavrum, fırın kapanmadan bir ekmek alıver, sepeti sarkıttım.", "Oğlum, merdiven beni öldürüyor. Sepete bir ekmek bırakır mısın?" }, Thanks = { "Ellerin dert görmesin! Bekle, sana da bir şey sarkıtacağım.", "Allah razı olsun evladım. Dur gitme, börek yeni çıktı!", "Sağ ol yavrum, sen de aç kalma. Sepete bak bakalım." };
        void Baskets()
        {
            List<HouseDoor> all = new List<HouseDoor>(HouseDoors); all.Sort((a, b) => (new Vector2(a.p.x, a.p.z) - SpawnXZ).sqrMagnitude.CompareTo((new Vector2(b.p.x, b.p.z) - SpawnXZ).sqrMagnitude)); Material wicker = MaterialLibrary.Wood, rope = MaterialLibrary.Cloth(new Color(0.85f, 0.8f, 0.68f)), crust = MaterialLibrary.Cloth(new Color(0.78f, 0.5f, 0.2f)), cloth = MaterialLibrary.Cloth(new Color(0.8f, 0.15f, 0.15f));
            foreach (HouseDoor d in all)
            {
                if (baskets.Count >= Aunts.Length) break; if (d.floors < 3) continue; Vector3 n = d.n.normalized, side = Vector3.Cross(Vector3.up, n); bool put = false;
                foreach (float s in new[] { 1.9f, -1.9f, 2.9f, -2.9f })
                {
                    Vector3 p = Offset + d.p + side * s + n * 0.75f, g = Ground(p.x - Offset.x, p.z - Offset.z, 0f); if (baskets.Exists(b => (b.at - g).sqrMagnitude < 3600f)) break; if (Physics.CheckCapsule(g + Vector3.up * 0.7f, g + Vector3.up * 7.2f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    Basket k = new Basket { at = g, up = 7.1f, y = 0.85f, who = Aunts[baskets.Count] }; Transform t = new GameObject("Sepet").transform; t.SetParent(root, true); t.position = g + Vector3.up * k.y; t.rotation = Quaternion.LookRotation(n); MeshFactory.Cylinder(t, "Hasir", new Vector3(0f, 0.12f, 0f), 0.2f, 0.24f, wicker, 14); foreach (float a in new[] { -1f, 1f }) MeshFactory.Box(t, "Kulp", new Vector3(a * 0.17f, 0.38f, 0f), new Vector3(0.025f, 0.34f, 0.025f), wicker, false); MeshFactory.Box(t, "Kulp", new Vector3(0f, 0.55f, 0f), new Vector3(0.36f, 0.025f, 0.025f), wicker, false);
                    k.bread = MeshFactory.Box(t, "Ekmek", new Vector3(0f, 0.28f, 0f), new Vector3(0.12f, 0.1f, 0.42f), crust, false); k.gift = MeshFactory.Box(t, "Borek", new Vector3(0f, 0.27f, 0f), new Vector3(0.26f, 0.09f, 0.26f), cloth, false); k.bread.SetActive(false); k.gift.SetActive(false); k.basket = t; k.rope = MeshFactory.Box(root, "Ip", Vector3.zero, new Vector3(0.018f, 1f, 0.018f), rope, false).transform; baskets.Add(k); Rope(k); Interactions.Add(g + n * 0.8f, () => Say(k), () => Use(k), 0f, 1.7f); put = true; break;
                }
                if (put && baskets.Count == 1) Debug.Log("[Ortakoy] sepet " + (baskets[0].at - Offset));
            }
            Debug.Log("[Ortakoy] sepet sayisi " + baskets.Count);
        }
        static void Rope(Basket k) { float top = k.at.y + k.up + 0.6f, low = k.at.y + k.y + 0.55f; k.basket.position = new Vector3(k.at.x, k.at.y + k.y, k.at.z); k.rope.position = new Vector3(k.at.x, (top + low) * 0.5f, k.at.z); k.rope.localScale = new Vector3(0.018f, Mathf.Max(0.05f, top - low), 0.018f); }
        string Say(Basket k) { return k.state == 0 ? "[E]  " + k.who + " için ekmek al, sepete koy · $4" : k.state == 4 ? "[E]  Sepetteki böreği al" : k.state == 5 ? k.who + ": \"Yarına kadar ekmeğimiz var, sağ ol!\"" : k.who + " sepeti çekiyor"; }
        void Use(Basket k)
        {
            if (k.state == 0) { if (!G7.SpendMoney(4f)) return; k.bread.SetActive(true); k.state = 1; Subtitles.Say(k.who, Thanks[baskets.IndexOf(k) % Thanks.Length], UITheme.Amber, 5f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Pickup, k.at, 0.7f); }
            else if (k.state == 4) { k.gift.SetActive(false); k.state = 5; k.wait = 300f; G7.HealPlayer(30); Kindness.Add(4, k.who + " için ekmek"); Subtitles.Say(k.who, "Afiyet olsun evladım, yolun açık olsun.", UITheme.Amber, 4f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.7f); }
        }
        readonly Dictionary<Basket, float> asked7 = new Dictionary<Basket, float>();
        void Pull(Basket k)
        {
            float dt = Time.deltaTime; if (k.state == 1) { k.y = Mathf.MoveTowards(k.y, k.up - 0.5f, dt * 1.5f); if (k.y >= k.up - 0.51f) { k.state = 2; k.wait = 4f; k.bread.SetActive(false); } } else if (k.state == 2) { if ((k.wait -= dt) <= 0f) { k.state = 3; k.gift.SetActive(true); } } else if (k.state == 3) { k.y = Mathf.MoveTowards(k.y, 0.85f, dt * 1.5f); if (k.y <= 0.86f) k.state = 4; } else if (k.state == 5) { if ((k.wait -= dt) <= 0f) k.state = 0; } else if (k.state == 0 && !G7.InVehicle && !StoryMode.InMission && (G7.Player.transform.position - k.at).sqrMagnitude < 64f) { float t; if (!asked7.TryGetValue(k, out t) || Time.time > t) { asked7[k] = Time.time + 90f; Subtitles.Say(k.who, Ask[baskets.IndexOf(k) % Ask.Length], UITheme.Amber, 5f); } }
            Rope(k); if (k.state == 1 || k.state == 3) k.basket.rotation = Quaternion.Euler(0f, k.basket.eulerAngles.y, Mathf.Sin(Time.time * 3f) * 5f);
        }

        // ---------------------------------------------------------------- 25 sledging
        readonly List<Vector3> run7 = new List<Vector3>(); readonly List<float> runAt = new List<float>(); bool sledding; Transform sled, sledSeat; float sledS, sledV, sledX, sledYaw;
        void SledRun()
        {
            float best = 0f; List<Vector3> path = null; for (int i = 0; i < nodes.Count; i++)
            {
                Vector2 q = nodes[i]; if (nodeY.ContainsKey(i) || (q - SpawnXZ).magnitude > 800f || Far(q.x, q.y)) continue; List<Vector3> l = new List<Vector3>(); HashSet<int> used = new HashSet<int>(); int at = i; Vector2 dir = Vector2.zero; float len = 0f; l.Add(Ground(q.x, q.y, 0f)); used.Add(i);
                while (len < 260f) { int to = -1; float steep = 0.035f; foreach (int n in links[at]) { if (used.Contains(n) || nodeY.ContainsKey(n)) continue; Vector2 d = nodes[n] - nodes[at]; float m = d.magnitude; if (m < 0.5f || dir != Vector2.zero && Vector2.Dot(dir, d / m) < 0.35f) continue; float g = (Land(nodes[at].x, nodes[at].y) - Land(nodes[n].x, nodes[n].y)) / m; if (g > steep) { steep = g; to = n; } } if (to < 0) break; dir = (nodes[to] - nodes[at]).normalized; len += (nodes[to] - nodes[at]).magnitude; used.Add(to); at = to; l.Add(Ground(nodes[at].x, nodes[at].y, 0f)); }
                float drop = l[0].y - l[l.Count - 1].y, score = drop * Mathf.Clamp01(len / 120f); if (len > 70f && score > best) { best = score; path = l; }
            }
            if (path == null) { Debug.Log("[Ortakoy] kizak yolu yok"); return; } float a7 = 0f; for (int i = 0; i < path.Count; i++) { if (i > 0) a7 += (path[i] - path[i - 1]).magnitude; run7.Add(path[i]); runAt.Add(a7); }
            Vector3 f = run7[1] - run7[0]; f.y = 0f; f.Normalize(); Vector3 s = Vector3.Cross(Vector3.up, f), spot = run7[0] + s * 2.2f; spot = Ground(spot.x - Offset.x, spot.z - Offset.z, 0f); sled = MakeSled(); sled.SetPositionAndRotation(spot + Vector3.up * 0.05f, Quaternion.LookRotation(f)); sledSeat = new GameObject("Yer").transform; sledSeat.SetParent(sled, false); sledSeat.localPosition = new Vector3(0f, -0.12f, -0.1f);
            Interactions.Add(spot, () => sledding || WeatherSystem.I == null || WeatherSystem.I.SnowCover < 0.25f ? null : "[E]  Kızakla kay · " + runAt[runAt.Count - 1].ToString("0") + " metre", SledGo, 0f, 2.6f); Debug.Log("[Ortakoy] kizak " + (spot - Offset) + " uzunluk=" + a7.ToString("0") + " inis=" + (run7[0].y - run7[run7.Count - 1].y).ToString("0"));
        }
        Transform MakeSled()
        {
            Transform t = new GameObject("Kizak").transform; t.SetParent(root, true); Material w = MaterialLibrary.Wood, r = MaterialLibrary.Cloth(new Color(0.8f, 0.12f, 0.12f)); foreach (float x in new[] { -0.24f, 0.24f }) { MeshFactory.Box(t, "Kayak", new Vector3(x, 0.04f, 0f), new Vector3(0.05f, 0.05f, 1.3f), r, false); GameObject c = MeshFactory.Box(t, "Burun", new Vector3(x, 0.16f, 0.72f), new Vector3(0.05f, 0.05f, 0.32f), r, false); c.transform.localRotation = Quaternion.Euler(-48f, 0f, 0f); foreach (float z in new[] { -0.4f, 0.4f }) MeshFactory.Box(t, "Ayak", new Vector3(x, 0.14f, z), new Vector3(0.04f, 0.18f, 0.04f), w, false); }
            for (int i = 0; i < 4; i++) MeshFactory.Box(t, "Tahta", new Vector3(-0.2f + i * 0.133f, 0.24f, -0.03f), new Vector3(0.115f, 0.03f, 1.15f), w, false); return t;
        }
        Vector3 On(float s, out Vector3 f) { s = Mathf.Clamp(s, 0f, runAt[runAt.Count - 1]); int i = 1; while (i < runAt.Count - 1 && runAt[i] < s) i++; f = run7[i] - run7[i - 1]; Vector3 p = Vector3.Lerp(run7[i - 1], run7[i], (s - runAt[i - 1]) / Mathf.Max(0.01f, runAt[i] - runAt[i - 1])); f.Normalize(); return p; }
        void SledGo() { if (sledding || run7.Count < 2) return; sledding = true; sledS = 0f; sledV = 3f; sledX = 0f; Vector3 f; On(0f, out f); sledYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; PlayerController p = G7.Player; p.FunSeat = sledSeat; p.FunTilt = false; p.FunWalk = -1f; CameraRig.RideEye = 1.05f; CameraRig.Ride(sledSeat, sled, 5.5f, 1.6f); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Whiz, 0.6f); }
        void Slide()
        {
            float dt = Time.deltaTime; Vector3 f, mid = On(sledS, out f), flat = new Vector3(f.x, 0f, f.z).normalized; sledV = Mathf.Clamp(sledV + (-f.y * 9.8f - 0.35f - sledV * sledV * 0.0045f) * dt, 0f, 19f); sledS += sledV * dt; sledX = Mathf.Clamp(sledX + GInput.GetAxis("Horizontal") * dt * 2.6f, -1.9f, 1.9f); Vector3 p = mid + Vector3.Cross(Vector3.up, flat) * sledX; p = Ground(p.x - Offset.x, p.z - Offset.z, 0.05f); RaycastHit h; if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 2.4f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) p.y = h.point.y + 0.04f;
            sledYaw = Mathf.LerpAngle(sledYaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, dt * 5f); sled.SetPositionAndRotation(p, Quaternion.Slerp(sled.rotation, Quaternion.LookRotation(Quaternion.Euler(0f, sledYaw, 0f) * Vector3.forward * new Vector2(f.x, f.z).magnitude + Vector3.up * f.y) * Quaternion.Euler(0f, 0f, -GInput.GetAxis("Horizontal") * 9f), dt * 8f)); if (Random.value < dt * 26f) Feel.Grain(p - flat * 0.5f + Random.insideUnitSphere * 0.25f, -flat * 1.5f + Vector3.up * (1f + Random.value * 1.6f), 0.08f + Random.value * 0.09f, 0.8f, Color.white);
            G7.Player.RidePrompt = "Kızak   ·   " + (sledV * 3.6f).ToString("0") + " km/s   ·   sağ/sol ile yönlen"; bool hit = Physics.CheckSphere(p + flat * 1.1f + Vector3.up * 0.6f, 0.45f, 1 << Pedestrian.VehicleLayer, QueryTriggerInteraction.Ignore), end = sledS >= runAt[runAt.Count - 1] - 0.5f || sledS > 12f && sledV < 0.7f; if (!hit && !end) return;
            sledding = false; CameraRig.Ride(null, null, 0f, 0f); CameraRig.RideEye = 1.27f; PlayerController me = G7.Player; me.RidePrompt = ""; me.EndRide(p + Vector3.Cross(Vector3.up, flat) * (sledX > 0f ? -1.1f : 1.1f) + Vector3.up * 0.25f, sledYaw); if (hit) { G7.DamagePlayer(6f, "kızak"); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Impact, 0.8f); G7.Notify("Arabaya çarptın! Kızak başa döndü.", UITheme.Bad); } else { G7.AddXp(30); G7.Notify("Kızak turu bitti  ·  +30 XP  ·  kızak yokuşun başına döndü", UITheme.Good); }
            Vector3 f0; Vector3 s0 = On(0f, out f0); f0.y = 0f; f0.Normalize(); s0 += Vector3.Cross(Vector3.up, f0) * 2.2f; sled.SetPositionAndRotation(Ground(s0.x - Offset.x, s0.z - Offset.z, 0.05f), Quaternion.LookRotation(f0));
        }

        // ---------------------------------------------------------------- 22 simit for the gulls
        float gullAt; Vector3 gullSpot;
        void Gulls()
        {
            float best = 1e9f; Vector2 q = Vector2.zero, inland = Vector2.zero; for (int i = 1; i < coast.Length; i++) { Vector2 a = coast[i - 1], b = coast[i], m = (a + b) * 0.5f, d = (b - a).normalized, n = new Vector2(-d.y, d.x); if ((b - a).sqrMagnitude < 1f) continue; if (Height(m.x + n.x * 14f, m.y + n.y * 14f) < Height(m.x - n.x * 14f, m.y - n.y * 14f)) n = -n; Vector2 s = m + n * 2.2f; float w = (s - SpawnXZ).sqrMagnitude; if (w >= best || InHouse(s) || Physics.CheckSphere(new Vector3(s.x, 2.6f, s.y) + Offset, 0.5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; best = w; q = s; inland = n; }
            if (best > 1e8f) return; gullSpot = Ground(q.x, q.y, 0.1f); Vector3 sea = new Vector3(-inland.x, 0f, -inland.y); Interactions.Add(gullSpot, () => Time.time > gullAt ? "[E]  Martılara simit at · $2" : "Martılar simidi kapışıyor", () => { if (Time.time > gullAt && G7.SpendMoney(2f)) StartCoroutine(Feed(sea)); }, 0f, 4.5f); Debug.Log("[Ortakoy] marti " + (gullSpot - Offset));
        }
        IEnumerator Feed(Vector3 dir)
        {
            gullAt = Time.time + 7f; PlayerController pl = G7.Player; if (pl.Avatar != null) pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 0.8f); Vector3 a = pl.transform.position + Vector3.up * 1.6f; System.Random r = new System.Random((int)(Time.time * 10f)); const int N = 5; Transform[] gull = new Transform[N]; Vector3 side = Vector3.Cross(Vector3.up, dir); for (int i = 0; i < N; i++) { Bird b = Bird.Create(a, r); b.enabled = false; gull[i] = b.transform; gull[i].position = a + dir * 22f + side * (i * 5f - 10f) + Vector3.up * (6f + i); }
            Transform s = MeshFactory.Cylinder(null, "Simit", a, 0.09f, 0.04f, MaterialLibrary.Cloth(new Color(0.75f, 0.45f, 0.15f)), 12, false).transform; Vector3 v = dir * 6.5f + Vector3.up * 5f; int eater = r.Next(N); bool ate = false; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Seagull, a + dir * 8f, 1f);
            for (float k = 0f; k < 5.2f; k += Time.deltaTime)
            {
                Vector3 w = a + v * k + Vector3.down * (4.9f * k * k); if (s != null) { s.position = w; s.Rotate(200f * Time.deltaTime, 0f, 90f * Time.deltaTime); if (w.y < a.y - 3f) { Destroy(s.gameObject); s = null; ate = true; } } for (int i = 0; i < N; i++) { if (gull[i] == null) continue; Vector3 aim = s != null ? w + (i == eater ? Vector3.zero : side * (i - 2) * 1.1f + Vector3.up * 0.4f) : a + dir * (30f + i * 4f) + side * (i - 2) * 12f + Vector3.up * 11f, d = aim - gull[i].position; gull[i].position += Vector3.ClampMagnitude(d, 14f * Time.deltaTime); if (d.sqrMagnitude > 0.05f) gull[i].rotation = Quaternion.Slerp(gull[i].rotation, Quaternion.LookRotation(d), Time.deltaTime * 6f); if (s != null && i == eater && k > 0.4f && d.magnitude < 0.8f) { Destroy(s.gameObject); s = null; if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Seagull, w, 0.9f); if (!ate) Kindness.Add(1, "martılar doydu"); ate = true; } } yield return null;
            }
            if (s != null) Destroy(s.gameObject); foreach (Transform g in gull) if (g != null) Destroy(g.gameObject);
        }
        public string Qa7(string[] q)
        {
            if (!more7) MoreTick(G7.Player.transform.position); PlayerController p = G7.Player; switch (q[2])
            {
                case "sepet": { Basket b = baskets[int.Parse(q[3])]; p.Teleport(b.at + b.basket.forward * 1.2f + Vector3.up * 0.3f, b.basket.eulerAngles.y + 180f); return "sepet durum=" + b.state; } case "sepetal": { Basket b = baskets[int.Parse(q[3])]; Use(b); return "sepet durum=" + b.state + " y=" + b.y; }
                case "kizak": SledGo(); return "kizak " + sledding; case "kizakbak": return "kizak s=" + sledS.ToString("0") + " hiz=" + sledV.ToString("0.0") + " suruyor=" + sledding; case "marti": p.Teleport(gullSpot + Vector3.up * 0.2f, 0f); StartCoroutine(Feed(Vector3.Cross(Vector3.up, Vector3.forward))); return "marti"; case "kopru": return "isik=" + (show != null && show.activeSelf);
            }
            return "?";
        }
    }
}
