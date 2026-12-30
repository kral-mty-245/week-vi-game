using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ViceCity
{
    /// <summary>
    /// 7.10: the player's own homes, one in each city: Los Angeles and Ortaköy 3+1 with 150 m², NOMI City 4+1 with 200 m². They really stand on top of a house
    /// in the city, so the windows and the balcony show the real streets. Local axes: x along the flat, z towards the view, y up; the floor is y = 0.
    /// </summary>
    public partial class BigHome : MonoBehaviour
    {
        public static BigHome I;
        /// <summary>The player is in one of these homes (the city below keeps living).</summary>
        public static bool In { get { return I != null && I.inside; } }
        class Spec { public string name, wall, wood; public bool big, own; public float lift = 0.5f; public Vector3 centre, front, door, doorN; public int look; }
        static readonly Spec[] Specs =
        {
            new Spec { name = "Los Angeles", wall = "white", wood = "teak", front = Vector3.forward },
            new Spec { name = "Ortaköy", wall = "cream", wood = "walnut", lift = 2.7f, centre = new Vector3(296.5f, 18.16f, -6392.1f), front = new Vector3(0.21f, 0f, -0.98f), door = new Vector3(292.71f, 3.38f, -6374.39f), doorN = new Vector3(-0.21f, 0f, 0.98f), look = 2 },
            new Spec { name = "NOMI City", wall = "grey", wood = "teak", big = true, lift = 2.9f, centre = new Vector3(-358.02f, 75.27f, 9602.2f), front = Vector3.forward, door = new Vector3(-358.02f, 0.13f, 9611.63f), doorN = Vector3.forward, look = 4 },
        };
        int place = -1; Spec k; Transform root, inner; bool inside, busy; float W, D, kx, sx, c0, c1, bx, wx, rx, mx, check, light; const float H = 2.8f; readonly List<Light> lamps = new List<Light>(); Matrix4x4 sofaM, bedM, eatM;
        class Use { public Vector3 at; public float r; public Func<string> say; public Action act; } readonly List<Use> uses = new List<Use>();
        static GameManager G { get { return GameManager.I; } } static PlayerController Pl { get { return G.Player; } }

        public static void Ensure() { if (I == null) I = new GameObject("BigHome").AddComponent<BigHome>(); }
        /// <summary>May this home be used now? Online everybody has a flat in the shared house, and missions play in the old one.</summary>
        public static bool Can(int at) { return I != null && G != null && (!G.OnlineMode || at != 1 && NetSession.Playing) && !(StoryMode.On && StoryMode.InMission) && CityPlus.Place == at && at >= 0; }
        /// <summary>The street door of the home of this city (Los Angeles: Sahil Apartmanı, handled by HomeManager).</summary>
        public static bool IsDoor(Vector3 p) { int a = CityPlus.Place; if (a < 1 || !Can(a)) return false; Vector3 d = Specs[a].door - p; d.y = 0f; Vector3 q = extra - p; q.y = 0f; return d.magnitude < 1.7f || a == 1 && extra != Vector3.zero && q.magnitude < 0.5f; }
        public static int Look { get { return Specs[Mathf.Max(1, CityPlus.Place)].look; } }
        public static bool DoorNow(out Vector3 p) { p = Vector3.zero; int a = CityPlus.Place; if (a < 0 || !Can(a)) return false; p = a == 0 ? (HomeManager.I != null ? HomeManager.I.EntrancePos : p) : Specs[a].door; return p != Vector3.zero; }

        void Update()
        {
            if (inside && (!InteriorManager.I.Inside || (Pl.transform.position - root.position).sqrMagnitude > 90f * 90f)) Hide();   // carried out by an arrest, a load or a jump from the balcony
            if (inside) Dry(); else Shader.SetGlobalFloat("_VcDryOn", 0f);
            if ((light -= Time.deltaTime) < 0f && (inside || root != null && k.big)) { light = 0.5f; float n = G.DayNight != null ? G.DayNight.NightAmount : 0f; Ambient(n); foreach (Light l in lamps) if (l != null) l.intensity = Mathf.Lerp(0.9f, k.big ? 0.3f : 2.1f, n); Stray(inside && k.big ? 1f - n : 1f); }
            if (Time.time < check || G == null || G.Phase != GamePhase.Playing || G.Player == null) return; check = Time.time + 1f; int a = CityPlus.Place; if (a < 0 || a == place && root != null) return; if (inside) return; if (a == 1 && !Chosen()) return;
            if (root != null) { Destroy(root.gameObject); root = null; } place = a; if (a == 1 && OrtakoyMap.I != null) OrtakoyMap.I.Grocer(Specs[1].door, Specs[1].doorN); if (!GInput.Light && !SmartBoard.On) Build(a);
        }
        // ------------------------------------------------------------------ the owner's own place
        static bool settled; static float asked = -1f;
        /// <summary>The home in Ortaköy can stand on another house: ev-yeri.txt in the save folder of this computer, two numbers (map metres of the quarter, east and north) of a point inside the house and, if wanted, the compass direction of its street side.
        /// Nothing about such a place is in the game itself. False while the doors of the quarter are not there yet.</summary>
        static bool Chosen()
        {
            if (settled) return true; float[] v = null;
            try { string f = System.IO.Path.Combine(Application.persistentDataPath, "ev-yeri.txt"); if (System.IO.File.Exists(f)) { string[] s = System.IO.File.ReadAllText(f).Split(new[] { ' ', '\t', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries); v = new float[Mathf.Min(3, s.Length)]; for (int i = 0; i < v.Length; i++) v[i] = float.Parse(s[i], System.Globalization.CultureInfo.InvariantCulture); if (v.Length < 2) v = null; } } catch (Exception) { v = null; }
            if (v == null) { settled = true; return true; } if (asked < 0f) asked = Time.time; Vector3 at = OrtakoyMap.Offset + new Vector3(v[0], 0f, v[1]), p = Vector3.zero, n = Vector3.forward; float best = 25f;
            int near = 0; if (CityPlus.I != null) CityPlus.I.EachDoor((q, m, f) => { float d = new Vector2(q.x - at.x, q.z - at.z).magnitude; if (d < 40f) near++; if (d < best) { best = d; p = q; n = m; } }); if (best >= 25f) { if (Time.time - asked < 30f) return false; settled = true; Debug.Log("[Ev] secilen yerde kapi yok"); return true; }
            settled = true; if (near > 0 && v.Length > 2) StreetSide(at, v[2], ref p, ref n); n.y = 0f; n.Normalize(); Settle(p, n); return true;
        }
        /// <summary>The house has no door towards that street: one is made in the wall there.</summary>
        static void StreetSide(Vector3 at, float compass, ref Vector3 p, ref Vector3 n)
        {
            int mask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); RaycastHit h, g; Vector3 dir = Quaternion.Euler(0f, compass, 0f) * Vector3.forward; float y = p.y; Transform map = OrtakoyMap.I.transform;
            for (float t = 3f; t < 16f; t += 0.5f)
            {
                Vector3 o = at + dir * t; if (OrtakoyMap.I.QaWhere(new Vector3(o.x, y, o.z)) == 2 || !Physics.Raycast(new Vector3(o.x, y + 9f, o.z), Vector3.down, out g, 20f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(g.point.y - y) > 4f) continue;
                if (!Physics.Raycast(g.point + Vector3.up * 1.4f + dir * 0.6f, -dir, out h, 4f, mask, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.normal.y) > 0.2f) continue; Vector3 m = h.normal; m.y = 0f; m.Normalize(); if (Vector3.Dot(m, dir) < 0.6f) continue;
                Vector3 w = h.point; if (Physics.Raycast(w + m * 0.7f + Vector3.up, Vector3.down, out g, 5f, mask, QueryTriggerInteraction.Ignore)) w.y = g.point.y; p = w + m * 0.15f; n = m; CityPlus.I.AddDoor(p, n, 5);
                Transform d = new GameObject("EvKapisi").transform; d.SetParent(map, false); d.position = w; d.rotation = Quaternion.LookRotation(m); Material steel = MaterialLibrary.Metal, dark = MaterialLibrary.Cloth(new Color(0.16f, 0.13f, 0.11f)), stone = MaterialLibrary.Cloth(new Color(0.72f, 0.69f, 0.63f));
                MeshFactory.Box(d, "Sove", new Vector3(0f, 1.25f, 0.05f), new Vector3(1.75f, 2.6f, 0.12f), stone); MeshFactory.Box(d, "Kapi", new Vector3(0f, 1.12f, 0.12f), new Vector3(1.4f, 2.24f, 0.06f), dark); foreach (float x in new[] { -0.35f, 0.35f }) MeshFactory.Box(d, "Cam", new Vector3(x, 1.35f, 0.155f), new Vector3(0.42f, 1.3f, 0.02f), MaterialLibrary.DarkGlass); MeshFactory.Box(d, "Kol", new Vector3(0.05f, 1.05f, 0.2f), new Vector3(0.04f, 0.5f, 0.05f), steel); MeshFactory.Box(d, "Sacak", new Vector3(0f, 2.68f, 0.45f), new Vector3(2.1f, 0.1f, 0.95f), stone); MeshFactory.Box(d, "Zil", new Vector3(1.02f, 1.4f, 0.04f), new Vector3(0.18f, 0.34f, 0.05f), steel); MeshFactory.Box(d, "Esik", new Vector3(0f, 0.03f, 0.35f), new Vector3(1.7f, 0.08f, 0.6f), stone);
                Debug.Log("[Ev] sokak kapisi yapildi, duvar " + t.ToString("0.0") + " m"); return;
            }
            Debug.Log("[Ev] o yonde duvar yok, en yakin kapi");
        }
        /// <summary>Puts the flat (15 x 10 m, balcony over the street) on the house of this door, above the highest roof below it, with as little as possible hanging in the air.</summary>
        static void Settle(Vector3 p, Vector3 n)
        {
            const float W = 15.5f, D = 10.5f; int mask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); RaycastHit h; Vector3 s = Vector3.Cross(Vector3.up, n); float top = 1e9f; Spec e = Specs[1]; string info = "";
            for (float back = 0.2f; back < 7f; back += 0.6f) for (float side = -6f; side <= 6f; side += 0.75f)
            {
                Vector3 c = p - n * (back + D * 0.5f) + s * side; int air = 0; float hi = 0f, low = 1e9f; for (int a = 0; a < 7; a++) for (int b = 0; b < 5; b++) { Vector3 q = c + s * ((a - 3) * W / 6f) + n * ((b - 2) * D / 4f); q.y = p.y + 60f; float y = Physics.Raycast(q, Vector3.down, out h, 90f, mask, QueryTriggerInteraction.Ignore) ? h.point.y - p.y : 0f; if (y < 3f) air++; else { hi = Mathf.Max(hi, y); low = Mathf.Min(low, y); } }
                if (air > 30) continue; float cost = air * 1.5f + hi * 0.7f + Mathf.Abs(side) * 0.15f + back * 0.3f; if (cost >= top) continue; top = cost; e.centre = new Vector3(c.x, p.y + low, c.z); e.lift = Mathf.Max(0.5f, hi - low + 0.35f); info = "bosluk " + air + "/35, cati " + low.ToString("0.0") + "-" + hi.ToString("0.0") + " m, geri " + back.ToString("0.0") + ", yan " + side.ToString("0.0");
            }
            e.front = n; e.door = p; e.doorN = n; e.own = true; Debug.Log("[Ev] secilen ev: " + info);
        }
        /// <summary>Inside, the light of the sky (blue in NOMI City) is replaced by a soft neutral light.</summary>
        void Ambient(float n)
        {
            if (soft == null) { soft = new MaterialPropertyBlock(); foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) if (r.GetComponent<FlatTv>() == null && (k.big || (r.transform.parent != root || !r.name.StartsWith("Ev0")) && !r.name.StartsWith("Es0"))) room.Add(r); foreach (Renderer r in room) r.lightProbeUsage = LightProbeUsage.CustomProvided; }
            Glass.color = Color.Lerp(new Color(0.8f, 0.93f, 1f, 0.05f), k.big ? new Color(0.02f, 0.025f, 0.035f, 0.05f) : new Color(0.25f, 0.3f, 0.36f, 0.05f), n);
            // without shadows the sun of NOMI City goes through the roof and burns everything white: there the colours are taken down and the soft light up instead
            float dark = inside && k.big && NoShadows ? Mathf.Lerp(0.42f, 1f, n) : 1f;
            float v = Mathf.Lerp(k.big ? 0.46f : 0.36f, k.big ? 0.03f : 0.07f, n) * Mathf.Lerp(1.9f, 1f, Mathf.InverseLerp(0.42f, 1f, dark)); string[] ch = { "r", "g", "b" }; float[] c = { 1f, 0.965f, 0.91f }; for (int i = 0; i < 3; i++) { soft.SetVector("unity_SHA" + ch[i], new Vector4(0f, -0.12f * v, 0f, v * c[i])); soft.SetVector("unity_SHB" + ch[i], Vector4.zero); } soft.SetVector("unity_SHC", Vector4.zero);
            foreach (Renderer r in room) if (r != null) { r.SetPropertyBlock(soft); Material[] ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) { if (dark > 0.99f || ms[i] == null || !ms[i].HasProperty("_BaseColor")) { r.SetPropertyBlock(null, i); continue; } Color c0 = ms[i].GetColor("_BaseColor"); if (c0.a > 0.5f) { c0.r *= dark; c0.g *= dark; c0.b *= dark; } soft.SetColor("_BaseColor", c0); r.SetPropertyBlock(soft, i); } }
            if (dark < 0.99f) soft = Clean();
        }
        static bool NoShadows { get { if (SmartBoard.On) return true; UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset a = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; return a != null && (!a.supportsMainLightShadows || a.shadowDistance < 20f) || QualitySettings.shadows == ShadowQuality.Disable; } }
        static MaterialPropertyBlock Clean() { return new MaterialPropertyBlock(); }   // the next round fills it again, without a colour
        /// <summary>The scene has a second sun that never sets and throws no shadow. At night it burned through the roof of the home in NOMI City.</summary>
        void Stray(float part) { if (stray == null) { GameObject g = GameObject.Find("Directional Light"); stray = g != null ? g.GetComponent<Light>() : null; if (stray == null) return; strayFull = stray.intensity; } stray.intensity = strayFull * part; }
        Light stray; float strayFull;
        MaterialPropertyBlock soft; readonly List<Renderer> room = new List<Renderer>();
        void Dry() { Shader.SetGlobalFloat("_VcDryOn", 1f); Shader.SetGlobalMatrix("_VcDry", Matrix4x4.Translate(-new Vector3(0.5f, 0.5f, 0.5f)) * Matrix4x4.Scale(new Vector3(1f / (W + 0.5f), 1f / (H + 0.6f), 1f / (D + 0.5f))) * Matrix4x4.Translate(new Vector3(0.25f, 0.3f, 0.25f)) * root.worldToLocalMatrix); }

        // ------------------------------------------------------------------ coming and going
        /// <summary>The old house door near the start of Ortaköy leads to the same home.</summary>
        public static void ByStoryDoor(Vector3 door, float yaw) { extra = door; CityPlus.I.EnterLobby(door, yaw, 4242, 5); }
        static Vector3 extra;
        /// <summary>In the staircase the player is far away from the city: remembered from the street door.</summary>
        public static int Goal = -1;
        public static void Up() { int a = CityPlus.Place; if (a >= 0) Goal = a; if (I == null) return; if (G.OnlineMode && (Goal == 1 || !NetSession.Playing) || StoryMode.On && StoryMode.InMission || Goal < 0) { if (Goal > 0) { I.place = Goal; I.k = Specs[Goal]; I.Street(); } return; } I.StartCoroutine(I.Come()); }
        /// <summary>7.11: straight home from the street (a friend's invitation, the phone). Null = on the way, otherwise why not.</summary>
        public static string Visit()
        {
            int a = CityPlus.Place; if (inTheWay()) return "Şu an olmaz."; if (!Can(a) || a == 1) return "Bu şehirde şu an eve girilemiyor."; if (In) return "Zaten evdesin."; if (G.InVehicle || Pl.FunSeat != null || Pl.RideWith != null) return "Önce araçtan in."; if (InteriorManager.I.Inside) return "Önce bulunduğun yerden çık."; if (G.Wanted > 0) return "Polis peşindeyken eve gidilmez.";
            Goal = a; I.StartCoroutine(I.Come()); return null;
        }
        static bool inTheWay() { return I == null || G == null || Pl == null || G.Phase != GamePhase.Playing || HomeManager.I == null || InteriorManager.I == null || NetSession.Watching || I.busy; }
        IEnumerator Come() { if (busy) yield break; busy = true; HomeManager h = HomeManager.I; yield return h.Dark(1f, 0.3f); Show(Goal); InteriorManager.I.BeginExternal(place == 0 ? h.EntrancePos : k.door + k.doorN * 1.2f, Tick); Pl.Teleport(root.TransformPoint(new Vector3((kx + sx) * 0.5f, 0.08f, 1f)), root.eulerAngles.y); if (CameraRig.Instance != null) { CameraRig.Instance.FirstPerson = true; CameraRig.Instance.Yaw = root.eulerAngles.y; CameraRig.Instance.SnapBehind(); } yield return h.Dark(0f, 0.4f); G.Notify("Evin  ·  " + k.name + "  ·  " + (k.big ? "4+1, 200 m²" : "3+1, 150 m²"), UITheme.Cyan); busy = false; }
        IEnumerator Go() { if (busy) yield break; busy = true; HomeManager h = HomeManager.I; yield return h.Dark(1f, 0.3f); int at = place; Hide(); if (CameraRig.Instance != null) { CameraRig.Instance.FirstPerson = false; if (Pl.Avatar != null) Pl.Avatar.SetFirstPerson(false); } if (at == 0) h.BackToCorridor(); else if (CityPlus.I == null || !CityPlus.I.BackOnLanding()) Street(); yield return h.Dark(0f, 0.4f); busy = false; }
        void Street() { InteriorManager.I.EndExternal(); if (place == 0) HomeManager.I.StreetNow(); else Pl.Teleport(k.door + k.doorN * 1.2f + Vector3.up * 0.2f, Mathf.Atan2(k.doorN.x, k.doorN.z) * Mathf.Rad2Deg); }
        /// <summary>Thrown out (another map, a mission).</summary>
        public void Leave() { if (!inside) return; Hide(); Street(); }
        public void Show(int at) { if (root == null || place != at) { if (root != null) Destroy(root.gameObject); Build(at); } place = at; if (inner == null) Furnish(); inner.gameObject.SetActive(true); inside = true; light = 0f; if (HomeManager.I != null) HomeManager.I.SetFrame(sofa, 20 + place); Physics.SyncTransforms(); }
        public void Hide() { inside = false; Stray(1f); if (inner != null) inner.gameObject.SetActive(false); if (HomeManager.I != null) HomeManager.I.SetFrame(null, 4); }
        Matrix4x4 sofa { get { return root.localToWorldMatrix * sofaM; } } public Matrix4x4 Bed { get { return root.localToWorldMatrix * bedM; } } public Matrix4x4 Eat { get { return root.localToWorldMatrix * eatM; } } public Vector3 Point(float x, float y, float z) { return root.TransformPoint(new Vector3(x, y, z)); }

        string Tick(bool can, Vector3 w)
        {
            Vector3 l = root.InverseTransformPoint(w); if (busy) return ""; if (l.y < -3f) { Hide(); InteriorManager.I.EndExternal(); return ""; } bool e = can && GInput.GetKeyDown(KeyCode.E); Use b = null; float best = 1e9f;
            foreach (Use u in uses) { Vector3 d = u.at - l; if (Mathf.Abs(d.y) > 2f) continue; d.y = 0f; float m = d.magnitude; if (m < u.r && m / u.r < best) { best = m / u.r; b = u; } } if (b == null) return ""; if (e) { b.act(); return ""; } return "[E]  " + b.say();
        }
        void U(float x, float z, float r, string say, Action act) { uses.Add(new Use { at = new Vector3(x, 0f, z), r = r, say = () => say, act = act }); }
        void U(float x, float z, float r, Func<string> say, Action act) { uses.Add(new Use { at = new Vector3(x, 0f, z), r = r, say = say, act = act }); }
        static void Sound(Sfx s, float v = 0.6f, float p = 1f) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(s, v, p); }

        // ------------------------------------------------------------------ meshes: one per material and room, so the few lamps of a phone reach everything
        class Part { public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public readonly List<Vector2> u = new List<Vector2>(); public readonly List<int> t = new List<int>(); }
        readonly Dictionary<KeyValuePair<Material, int>, Part> parts = new Dictionary<KeyValuePair<Material, int>, Part>(); static Material pane; readonly HashSet<Material> thin = new HashSet<Material>(); Transform group, solids;
        static Material M(string n) { return ApartmentHouse.Mat(n); }
        static Material Cl(float r, float g, float b) { return MaterialLibrary.Cloth(new Color(r, g, b)); }
        Material Glass { get { if (pane == null) { Shader s = Resources.Load<Shader>("ShopGlass"); pane = s != null && s.isSupported ? new Material(s) { name = "EvCami", color = new Color(0.8f, 0.93f, 1f, 0.05f) } : MaterialLibrary.Glass("EvCami", new Color(0.8f, 0.9f, 0.93f, 0.05f), 0.35f); } thin.Add(pane); return pane; } }
        int Zone(Vector3 p) { if (p.x < 0f || p.x > W || p.z < 0f || p.z > D || p.y < -0.05f || p.y > H + 0.05f) return 0; if (p.z > c1) return p.x < sx ? 1 : p.x < mx ? 2 : 3; if (p.x < kx) return 4; if (p.x < sx) return 5; if (p.z > c0) return 6; return p.x < bx ? 7 : p.x < wx ? 8 : k.big && p.x < rx ? 9 : 10; }
        void Q(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            KeyValuePair<Material, int> key = new KeyValuePair<Material, int>(m, Zone((a + b + c + d) * 0.25f + n * 0.06f)); Part p; if (!parts.TryGetValue(key, out p)) parts[key] = p = new Part(); int i = p.v.Count; p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d); float t = ApartmentHouse.Tile(m); for (int j = 0; j < 4; j++) { Vector3 q = p.v[i + j]; p.n.Add(n); p.u.Add((Mathf.Abs(n.y) > 0.7f ? new Vector2(q.x, q.z) : Mathf.Abs(n.x) > 0.7f ? new Vector2(q.z, q.y) : new Vector2(q.x, q.y)) * t); }
            bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f; int[] o = ok ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }; foreach (int j in o) p.t.Add(i + j);
        }
        /// <summary>A block from corner to corner with a material for each side: +x, -x, +y, -y, +z, -z (null: no face).</summary>
        void Bk(Vector3 a, Vector3 b, Material px, Material nx, Material py, Material ny, Material pz, Material nz, bool solid)
        {
            Vector3 p000 = a, p100 = new Vector3(b.x, a.y, a.z), p010 = new Vector3(a.x, b.y, a.z), p110 = new Vector3(b.x, b.y, a.z), p001 = new Vector3(a.x, a.y, b.z), p101 = new Vector3(b.x, a.y, b.z), p011 = new Vector3(a.x, b.y, b.z), p111 = b;
            if (px != null) Q(px, p100, p110, p111, p101, Vector3.right); if (nx != null) Q(nx, p000, p010, p011, p001, Vector3.left); if (py != null) Q(py, p010, p110, p111, p011, Vector3.up); if (ny != null) Q(ny, p000, p100, p101, p001, Vector3.down); if (pz != null) Q(pz, p001, p101, p111, p011, Vector3.forward); if (nz != null) Q(nz, p000, p100, p110, p010, Vector3.back); if (solid) Solid((a + b) * 0.5f, b - a);
        }
        void Solid(Vector3 c, Vector3 s) { BoxCollider q = solids.gameObject.AddComponent<BoxCollider>(); q.center = c; q.size = s; }
        void B(Material m, float x, float y, float z, float w, float h, float d, bool solid = false) { Vector3 e = new Vector3(w, h, d) * 0.5f, c = new Vector3(x, y, z); Bk(c - e, c + e, m, m, m, m, m, m, solid); }
        /// <summary>A round thing: bottom middle, lower and upper radius, height; sx and sz squeeze it.</summary>
        void Cy(Material m, float x, float y, float z, float r0, float r1, float h, float qx = 1f, float qz = 1f, bool top = true)
        {
            const int S = 18; Vector3 o = new Vector3(x, y, z); for (int i = 0; i < S; i++) { float a = i * Mathf.PI * 2f / S, b = (i + 1) * Mathf.PI * 2f / S; Vector3 u = new Vector3(Mathf.Cos(a) * qx, 0f, Mathf.Sin(a) * qz), v = new Vector3(Mathf.Cos(b) * qx, 0f, Mathf.Sin(b) * qz), n = ((u + v) * 0.5f).normalized, up = Vector3.up * h; Q(m, o + u * r0, o + v * r0, o + v * r1 + up, o + u * r1 + up, n); if (top) Q(m, o + up, o + up + u * r1, o + up + v * r1, o + up, Vector3.up); Q(m, o, o + u * r0, o + v * r0, o, Vector3.down); }
        }
        void Flush(string name)
        {
            foreach (KeyValuePair<KeyValuePair<Material, int>, Part> q in parts) { Part p = q.Value; Mesh m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; m.SetVertices(p.v); m.SetNormals(p.n); m.SetUVs(0, p.u); m.SetTriangles(p.t, 0); m.RecalculateBounds(); GameObject g = new GameObject(name + q.Key.Value); g.transform.SetParent(group, false); g.AddComponent<MeshFilter>().sharedMesh = m; MeshRenderer r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = q.Key.Key; if (thin.Contains(q.Key.Key)) r.shadowCastingMode = ShadowCastingMode.Off; own.Add(m); } parts.Clear();
        }
        readonly List<Mesh> own = new List<Mesh>(); void Free() { foreach (Mesh m in own) if (m != null) Destroy(m); own.Clear(); }

        // ------------------------------------------------------------------ walls
        /// <summary>An opening from a to b along the wall, y0 to y1. k: 'k' room door, 'a' archway, 'p' window, 'b' sliding glass door, 'd' front door. side: which way the leaf or the curtain is.</summary>
        struct Op { public float a, b, y0, y1; public char k; public int side; public Material cloth; }
        static Op Dr(float at, int side) { return new Op { a = at - 0.46f, b = at + 0.46f, y0 = 0f, y1 = 2.1f, k = 'k', side = side }; }
        static Op Ar(float a, float b) { return new Op { a = a, b = b, y0 = 0f, y1 = 2.4f, k = 'a' }; }
        static Op Wi(float a, float b, float y0, float y1, int side, Material c = null) { return new Op { a = a, b = b, y0 = y0, y1 = y1, k = 'p', side = side, cloth = c }; }
        static Op Sl(float a, float b, int side, Material c) { return new Op { a = a, b = b, y0 = 0f, y1 = 2.5f, k = 'b', side = side, cloth = c }; }
        void Wall(bool ax, float at, float from, float to, float t, Material plus, Material minus, params Op[] ops)
        {
            Material white = M("trim"); float o = t * 0.5f, x = from; Action<float, float, float, float> piece = (a, b, y0, y1) =>
            {
                if (b - a < 0.005f || y1 - y0 < 0.005f) return; Vector3 p = ax ? new Vector3(a, y0, at - o) : new Vector3(at - o, y0, a), q = ax ? new Vector3(b, y1, at + o) : new Vector3(at + o, y1, b); if (ax) Bk(p, q, white, white, white, white, plus, minus, true); else Bk(p, q, plus, minus, white, white, white, white, true);
                if (y0 > 0.01f) return; foreach (int s in new[] { -1, 1 }) { float c = at + s * (o + 0.008f); bool outer = c < 0f || c > (ax ? D : W); if (outer || (s > 0 ? plus : minus) == M("evfayans")) continue; if (ax) B(white, (a + b) * 0.5f, 0.05f, c, b - a, 0.1f, 0.016f); else B(white, c, 0.05f, (a + b) * 0.5f, 0.016f, 0.1f, b - a); }
            };
            Array.Sort(ops, (p, q) => p.a.CompareTo(q.a)); foreach (Op p in ops) { piece(x, p.a, 0f, H); piece(p.a, p.b, 0f, p.y0); piece(p.a, p.b, p.y1, H); x = p.b; Fill(ax, at, t, p); } piece(x, to, 0f, H);
        }
        void Along(bool ax, float at, Material m, float u, float y, float w, float h, float off, float deep, bool solid = false) { if (ax) B(m, u, y, at + off, w, h, deep, solid); else B(m, at + off, y, u, deep, h, w, solid); }
        void Fill(bool ax, float at, float t, Op p)
        {
            Material frame = p.k == 'k' || p.k == 'a' ? M("trim") : k.big ? MaterialLibrary.CarPaint(new Color(0.12f, 0.13f, 0.14f)) : M("trim"); float w = p.b - p.a, h = p.y1 - p.y0, m = (p.a + p.b) * 0.5f, y = (p.y0 + p.y1) * 0.5f;
            if (p.k == 'a') return;
            if (p.k == 'k' || p.k == 'd')
            {
                foreach (int s in new[] { -1, 1 }) { Along(ax, at, frame, s < 0 ? p.a - 0.03f : p.b + 0.03f, h * 0.5f + 0.03f, 0.09f, h + 0.06f, 0f, t + 0.05f); } Along(ax, at, frame, m, p.y1 + 0.04f, w + 0.14f, 0.09f, 0f, t + 0.05f); Material leaf = p.k == 'd' ? M("steeldoor") : M(k.big ? "oak" : "whitedoor"), brass = M("steel");
                if (p.k == 'd') { Along(ax, at, leaf, m, h * 0.5f, w, h, 0f, 0.07f, true); Along(ax, at, brass, p.b - 0.12f, 1.02f, 0.05f, 0.3f, 0.06f, 0.05f); Along(ax, at, brass, m, 1.55f, 0.05f, 0.05f, 0.04f, 0.03f); return; }
                float hinge = p.a + 0.03f, c = p.side * (t * 0.5f + w * 0.5f); if (ax) { B(leaf, hinge, h * 0.5f, at + c, 0.045f, h - 0.02f, w - 0.04f); B(brass, hinge + 0.05f, 1.02f, at + p.side * (t * 0.5f + w - 0.12f), 0.06f, 0.03f, 0.13f); } else { B(leaf, at + c, h * 0.5f, hinge, w - 0.04f, h - 0.02f, 0.045f); B(brass, at + p.side * (t * 0.5f + w - 0.12f), 1.02f, hinge + 0.05f, 0.13f, 0.03f, 0.06f); }
                Along(ax, at, M("steel"), m, 0.006f, w, 0.012f, 0f, t); return;
            }
            int n = Mathf.Max(1, Mathf.RoundToInt(w / 1.15f)); if (p.k == 'b') n = Mathf.Max(3, n); float step = w / n; bool door = p.k == 'b'; float f = 0.055f;
            Along(ax, at, frame, m, p.y1 - f * 0.5f, w, f, 0f, 0.1f); Along(ax, at, frame, m, p.y0 + (door ? 0.01f : f * 0.5f), w, door ? 0.02f : f, 0f, 0.1f);
            for (int i = 0; i <= n; i++) { if (door && i == 1) continue; Along(ax, at, frame, Mathf.Clamp(p.a + i * step, p.a + f * 0.5f, p.b - f * 0.5f), y, f, h, 0f, 0.1f); }
            // sliding doors: the first panel stands open in front of the second one
            for (int i = 0; i < n; i++) { if (door && i == 0) { Along(ax, at, Glass, p.a + step * 1.5f, y, step, h - 0.1f, 0.06f, 0.012f); Along(ax, at, frame, p.a + step + 0.02f, y, 0.05f, h, 0.06f, 0.04f); continue; } Along(ax, at, Glass, p.a + (i + 0.5f) * step, y, step, h - 0.06f, 0f, 0.012f); if (door) Along(ax, at, M("steel"), p.a + i * step + 0.09f, 1.05f, 0.03f, 0.25f, -0.05f, 0.03f); }
            float s0 = door ? p.a + step : p.a; if (ax) Solid(new Vector3((s0 + p.b) * 0.5f, y, at), new Vector3(p.b - s0, h, 0.12f)); else Solid(new Vector3(at, y, (s0 + p.b) * 0.5f), new Vector3(0.12f, h, p.b - s0));
            if (!door) Along(ax, at, M("marble"), m, p.y0 - 0.015f, w + 0.12f, 0.03f, p.side * (t * 0.5f + 0.015f), 0.07f);
            if (p.cloth == null) return; float off = p.side * (t * 0.5f + 0.1f), lo = p.y0 > 0.7f ? p.y0 - 0.15f : 0.03f, hi = p.y1 + 0.12f; Along(ax, at, M("steel"), m, hi + 0.02f, w + 0.6f, 0.025f, off, 0.025f);
            for (int e = -1; e <= 1; e += 2) { float a = e < 0 ? p.a - 0.25f : p.b + 0.25f - 0.6f; const int F = 12; for (int i = 0; i < F; i++) { float u0 = a + i * 0.6f / F, u1 = u0 + 0.6f / F, d0 = off + (i % 2 == 0 ? 0.035f : -0.035f), d1 = off + (i % 2 == 0 ? -0.035f : 0.035f); Func<float, float, float, Vector3> P = (u, yy, d) => ax ? new Vector3(u, yy, at + d) : new Vector3(at + d, yy, u); Vector3 nn = (ax ? new Vector3(-(d1 - d0), 0f, u1 - u0) : new Vector3(u1 - u0, 0f, -(d1 - d0))).normalized; Q(p.cloth, P(u0, lo, d0), P(u1, lo, d1), P(u1, hi, d1), P(u0, hi, d0), nn); Q(p.cloth, P(u0, lo, d0), P(u1, lo, d1), P(u1, hi, d1), P(u0, hi, d0), -nn); } }
        }

        // ------------------------------------------------------------------ the shell: floors, walls, windows, balcony, roof
        void Build(int at)
        {
            float t0 = Time.realtimeSinceStartup; place = at; k = Specs[at]; if (at == 0 && CityGenerator.I != null) { Vector3 e = CityGenerator.I.ApartmentEntrance; k.centre = new Vector3(e.x, 46.18f, e.z - 3.1f - 14f + 5f); } Free(); parts.Clear(); uses.Clear(); lamps.Clear(); inner = null; soft = null; room.Clear();
            if (k.big) { W = 17.6f; D = 11.4f; kx = 4.8f; sx = 7.6f; c0 = 3.9f; c1 = 5.4f; bx = 10.3f; wx = 11.9f; rx = 14.7f; mx = 12.8f; } else { W = 15f; D = 10f; kx = 4.2f; sx = 6.8f; c0 = 3.3f; c1 = 4.7f; bx = 9.6f; wx = rx = 11.2f; mx = 11.2f; }
            root = new GameObject("Evim").transform; root.SetParent(transform, false); Quaternion rot = Quaternion.LookRotation(k.front); root.SetPositionAndRotation(k.centre + Vector3.up * k.lift - rot * new Vector3(W * 0.5f, 0f, D * 0.5f), rot); group = root; solids = new GameObject("Kati").transform; solids.SetParent(root, false);
            Material o = M(k.wall), white = M("white"), tile = M("evfayans"), wood = M("evparke"), room2 = Cl(0.62f, 0.71f, 0.76f), room3 = Cl(0.93f, 0.8f, 0.55f), room4 = Cl(0.66f, 0.73f, 0.62f), master = Cl(0.82f, 0.76f, 0.7f), salon = M("white"), hall = M("cream"), cur = Cl(0.86f, 0.83f, 0.76f), cur2 = Cl(0.24f, 0.36f, 0.5f), cur3 = Cl(0.88f, 0.45f, 0.24f); const float T = 0.25f, I0 = 0.12f;
            // slab, floors, ceiling, roof
            Solid(new Vector3(W * 0.5f, -0.15f, D * 0.5f), new Vector3(W + 0.5f, 0.3f, D + 0.5f)); Bk(new Vector3(-T, -k.lift - 0.2f, -T), new Vector3(W + T, -0.001f, D + T), o, o, null, k.own ? o : null, o, o, k.lift > 1f); if (k.lift > 1f) for (float x = 0.8f; x < W - 1f; x += 2.4f) { B(MaterialLibrary.DarkGlass, x + 0.7f, -1.4f, D + T, 1.5f, 1.3f, 0.04f); B(MaterialLibrary.DarkGlass, x + 0.7f, -1.4f, -T, 1.5f, 1.3f, 0.04f); }
            Action<Material, float, float, float, float> floor = (m, x0, z0, x1, z1) => Q(m, new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), Vector3.up);
            floor(wood, 0f, c1, sx, D); floor(wood, sx, c1, mx, D); floor(wood, mx, c1, W, D); floor(M("evzemin"), 0f, 0f, kx, c1); floor(M("marble"), kx, 0f, sx, c1); floor(wood, sx, c0, W, c1); floor(M("evzemin"), sx, 0f, bx, c0); floor(M("evzemin"), bx, 0f, wx, c0); if (k.big) floor(wood, wx, 0f, rx, c0); floor(wood, rx, 0f, W, c0);
            foreach (float[] r in new[] { new[] { 0f, c1, sx, D }, new[] { sx, c1, mx, D }, new[] { mx, c1, W, D }, new[] { 0f, 0f, kx, c1 }, new[] { kx, 0f, sx, c1 }, new[] { sx, c0, W, c1 }, new[] { sx, 0f, bx, c0 }, new[] { bx, 0f, wx, c0 }, new[] { wx, 0f, W, c0 } }) Q(M("ceiling"), new Vector3(r[0], H, r[1]), new Vector3(r[2], H, r[1]), new Vector3(r[2], H, r[3]), new Vector3(r[0], H, r[3]), Vector3.down);
            Solid(new Vector3(W * 0.5f, H + 0.15f, D * 0.5f), new Vector3(W + 0.9f, 0.3f, D + 0.9f)); Bk(new Vector3(-0.5f, H, -0.5f), new Vector3(W + 0.5f, H + 0.32f, D + 0.5f), M("trim"), M("trim"), MaterialLibrary.Roof, null, M("trim"), M("trim"), false); foreach (float[] r in new[] { new[] { -0.5f, -0.5f, W + 0.5f, 0f }, new[] { -0.5f, D, W + 0.5f, D + 0.5f }, new[] { -0.5f, 0f, 0f, D }, new[] { W, 0f, W + 0.5f, D } }) Q(M("trim"), new Vector3(r[0], H, r[1]), new Vector3(r[2], H, r[1]), new Vector3(r[2], H, r[3]), new Vector3(r[0], H, r[3]), Vector3.down);
            // outside walls: back, view side, left, right
            float dx = (kx + sx) * 0.5f, hz = D - 0.9f; List<Op> back = new List<Op> { Wi(1.1f, 3.1f, 1.3f, 2.3f, 1), new Op { a = dx - 0.5f, b = dx + 0.5f, y0 = 0f, y1 = 2.15f, k = 'd' }, Wi(sx + 0.9f, sx + 1.7f, 1.65f, 2.3f, 1), Wi(bx + 0.5f, bx + 1.1f, 1.65f, 2.3f, 1), Wi(rx + 0.8f, W - 0.8f, 0.95f, 2.3f, 1, cur3) }; if (k.big) back.Add(Wi(wx + 0.7f, rx - 0.7f, 0.95f, 2.3f, 1, cur));
            Wall(true, -0.125f, -T, W + T, T, white, o, back.ToArray()); Wall(true, D + 0.125f, -T, W + T, T, o, white, Sl(0.6f, sx - 0.6f, -1, cur), Sl(sx + 0.8f, mx - 0.8f, -1, cur), Wi(mx + 0.6f, W - 0.6f, 0.45f, 2.45f, -1, cur2));
            Wall(false, -0.125f, 0f, D, T, white, o, Wi(c1 - 2.1f, c1 - 0.8f, 0.95f, 2.3f, 1), Wi(c1 + 0.9f, hz, 0.4f, 2.5f, 1, cur)); Wall(false, W + 0.125f, 0f, D, T, o, white, Wi(0.8f, c0 - 0.7f, 0.95f, 2.3f, -1, cur3), Wi(c0 + 0.25f, c1 - 0.25f, 0.3f, 2.4f, -1), Wi(c1 + 1.2f, D - 1f, 0.9f, 2.4f, -1, cur2));
            // rooms: kitchen | hall | salon, corridor, bath, WC, children, (study), bedrooms
            Wall(false, kx, 0f, c1, I0, hall, tile, Dr(c1 - 1.1f, -1)); Wall(true, c1, 0f, kx, I0, salon, tile, Ar(1.0f, 2.6f)); Wall(true, c1, kx, sx, I0, salon, hall, Ar(kx + 0.35f, sx - 0.35f)); Wall(false, sx, 0f, c1, I0, tile, hall, Ar(c0 + 0.12f, c1 - 0.12f)); Wall(false, sx, c1, D, I0, master, M(k.big ? "teal" : "evdolap"));
            Wall(true, c0, sx, wx, I0, hall, tile, Dr(sx + 1f, -1), Dr(bx + 0.85f, -1)); if (k.big) Wall(true, c0, wx, rx, I0, hall, room4, Dr(wx + 1f, -1)); Wall(true, c0, rx, W, I0, hall, room3, Dr(rx + 1f, -1)); Wall(true, c1, sx, W, I0, master, hall, Dr(sx + 1.1f, 1), Dr(mx + 1f, 1)); Wall(false, bx, 0f, c0, I0, tile, tile); Wall(false, wx, 0f, c0, I0, k.big ? room4 : room3, tile); if (k.big) Wall(false, rx, 0f, c0, I0, room3, room4); Wall(false, mx, c1, D, I0, room2, master);
            // the box of the lift and the stairs behind the front door
            Bk(new Vector3(kx + 0.2f, -k.lift - 0.2f, -2.6f), new Vector3(sx - 0.2f, H + 0.9f, -T), o, o, MaterialLibrary.Roof, null, null, o, true); B(M("steeldoor"), dx, 1f, -2.62f, 1f, 2.1f, 0.05f);
            // balcony: deck, glass railing, awning beam
            float b1 = mx, z0 = D + T, z1 = z0 + 1.75f; Bk(new Vector3(-T, -0.24f, z0), new Vector3(b1, -0.02f, z1), M("trim"), M("trim"), M("plank"), M("trim"), M("trim"), null, true); foreach (float[] r in new[] { new[] { -T, z1 - 0.04f, b1, z1 }, new[] { -T, z0, -T + 0.04f, z1 }, new[] { b1 - 0.04f, z0, b1, z1 } }) { float x = (r[0] + r[2]) * 0.5f, z = (r[1] + r[3]) * 0.5f; B(Glass, x, 0.5f, z, Mathf.Max(0.014f, r[2] - r[0] - 0.03f), 0.92f, Mathf.Max(0.014f, r[3] - r[1] - 0.03f)); B(M("steel"), x, 1.03f, z, r[2] - r[0], 0.05f, r[3] - r[1]); Solid(new Vector3(x, 0.8f, z), new Vector3(r[2] - r[0], 1.7f, r[3] - r[1])); } for (int i = 0; i <= 8; i++) B(M("steel"), Mathf.Lerp(-T + 0.03f, b1 - 0.03f, i / 8f), 0.5f, z1 - 0.02f, 0.04f, 1.04f, 0.05f); for (float x = 0.4f; x < b1; x += 2.2f) B(M(k.wood), x, H + 0.1f, (z0 + z1) * 0.5f, 0.1f, 0.14f, z1 - z0); B(M(k.wood), b1 * 0.5f, H + 0.1f, z1 - 0.1f, b1 + 0.3f, 0.16f, 0.1f);
            Flush("Ev"); Debug.Log("[Ev] " + k.name + " kuruldu " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms, taban " + root.position);
        }

        // ------------------------------------------------------------------ everything inside
        void Fu(string file, float x, float z, float w, float h, float d, float yaw, Material box, bool solid = true, float y = 0f)
        {
            GameObject g = ModelLibrary.Enabled ? ModelLibrary.Furnish(inner, file, root.TransformPoint(new Vector3(x, y, z)), new Vector3(w, h, d), root.eulerAngles.y + yaw) : null; bool turn = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.7f; float a = turn ? d : w, b = turn ? w : d; if (g == null && box != null) Plain(file, x, y, z, w, h, d, yaw, box); if (solid) Solid(new Vector3(x, y + h * 0.5f, z), new Vector3(a, h, b));
        }
        /// <summary>The same furniture out of a few boxes, for the phones and the smart board that run without the models. Everything ends up in the merged meshes, so it costs nothing.</summary>
        void Plain(string file, float x, float y, float z, float w, float h, float d, float yaw, Material m)
        {
            Quaternion q = Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f); bool t = Mathf.Abs((q * Vector3.forward).x) > 0.5f;
            Action<Material, float, float, float, float, float, float> b = (mt, cx, cy, cz, sx, sy, sz) => { Vector3 p = q * new Vector3(cx * w, 0f, cz * d); sx *= w; sz *= d; B(mt, x + p.x, y + cy * h, z + p.z, t ? sz : sx, sy * h, t ? sx : sz); };   // all in parts of the size, the front is +z
            Material wal = M("walnut"), steel = M("steel"), soft1 = Cl(0.5f, 0.53f, 0.56f), white = Cl(0.93f, 0.93f, 0.92f);
            if (file == "sofa" || file == "armchair") { b(m, 0f, 0.24f, 0f, 1f, 0.32f, 0.96f); b(m, 0f, 0.62f, -0.38f, 1f, 0.7f, 0.22f); foreach (int s in new[] { -1, 1 }) b(m, s * (file == "sofa" ? 0.46f : 0.41f), 0.42f, 0.04f, file == "sofa" ? 0.08f : 0.18f, 0.44f, 0.9f); int n = file == "sofa" ? 3 : 1; float cw = (file == "sofa" ? 0.84f : 0.64f) / n; for (int i = 0; i < n; i++) { float cx = (i - (n - 1) * 0.5f) * cw; b(soft1, cx, 0.45f, 0.1f, cw * 0.96f, 0.12f, 0.74f); b(soft1, cx, 0.7f, -0.22f, cw * 0.94f, 0.42f, 0.14f); } }
            else if (file == "bed") { b(wal, 0f, 0.16f, 0f, 1f, 0.16f, 1f); b(wal, 0f, 0.5f, -0.48f, 1.02f, 1f, 0.05f); b(white, 0f, 0.34f, 0.01f, 0.95f, 0.2f, 0.94f); b(Cl(0.36f, 0.45f, 0.55f), 0f, 0.42f, 0.14f, 0.99f, 0.12f, 0.7f); foreach (int s in new[] { -1, 1 }) b(m, s * 0.24f, 0.49f, -0.34f, 0.38f, 0.1f, 0.18f); }
            else if (file == "chair") { b(m, 0f, 0.46f, 0f, 0.9f, 0.05f, 0.9f); b(m, 0f, 0.82f, -0.42f, 0.9f, 0.3f, 0.07f); foreach (int s in new[] { -1, 1 }) { b(m, s * 0.4f, 0.22f, 0.4f, 0.09f, 0.44f, 0.09f); b(m, s * 0.4f, 0.5f, -0.42f, 0.09f, 1f, 0.09f); } }
            else if (file == "table" || file == "coffeetable") { b(m, 0f, 0.96f, 0f, 1f, 0.08f, 1f); foreach (int s in new[] { -1, 1 }) foreach (int r in new[] { -1, 1 }) b(m, s * 0.45f, 0.46f, r * 0.42f, 0.06f, 0.92f, 0.09f); if (file == "coffeetable") b(m, 0f, 0.35f, 0f, 0.9f, 0.06f, 0.84f); }
            else if (file == "plant") { Cy(M("terracotta"), x, y, z, w * 0.24f, w * 0.32f, h * 0.28f); Material dk = Cl(0.13f, 0.33f, 0.14f); for (int i = 0; i < 7; i++) { float an = i * 51f * Mathf.Deg2Rad, r = i == 0 ? 0f : w * 0.2f, up = i == 0 ? 0.62f : 0.4f + (i % 3) * 0.13f; Cy(i % 2 == 0 ? m : dk, x + Mathf.Cos(an) * r, y + h * up, z + Mathf.Sin(an) * r, w * 0.17f, 0.01f, h * 0.36f); Cy(i % 2 == 0 ? m : dk, x + Mathf.Cos(an) * r, y + h * (up - 0.14f), z + Mathf.Sin(an) * r, 0.01f, w * 0.17f, h * 0.14f, 1f, 1f, false); } }
            else if (file == "kitchen") { b(m, 0f, 0.36f, -0.08f, 1f, 0.72f, 0.8f); b(M("marble"), 0f, 0.745f, -0.05f, 1.01f, 0.04f, 0.88f); for (int i = 0; i < 6; i++) { float cx = (i - 2.5f) / 6f; b(steel, cx + 0.05f, 0.6f, 0.33f, 0.035f, 0.02f, 0.02f); b(soft1, cx + 0.083f, 0.36f, 0.322f, 0.003f, 0.7f, 0.004f); } b(Cl(0.06f, 0.06f, 0.07f), 0.22f, 0.768f, -0.04f, 0.16f, 0.012f, 0.6f); b(steel, -0.12f, 0.768f, -0.04f, 0.15f, 0.012f, 0.5f); b(steel, -0.12f, 0.87f, -0.34f, 0.01f, 0.2f, 0.03f); }
            else if (file == "fridge") { b(m, 0f, 0.5f, 0f, 1f, 1f, 0.94f); b(soft1, 0f, 0.64f, 0.474f, 1f, 0.008f, 0.006f); b(M("iron"), -0.4f, 0.8f, 0.5f, 0.03f, 0.2f, 0.03f); b(M("iron"), -0.4f, 0.46f, 0.5f, 0.03f, 0.24f, 0.03f); }
            else if (file == "bookshelf") { b(m, 0f, 0.5f, -0.46f, 1f, 1f, 0.06f); foreach (int s in new[] { -1, 1 }) b(m, s * 0.48f, 0.5f, 0f, 0.04f, 1f, 0.96f); for (int i = 0; i < 5; i++) { b(m, 0f, 0.02f + i * 0.24f, 0f, 0.96f, 0.03f, 0.96f); if (i < 4) for (int j = 0; j < 7; j++) if ((i * 3 + j) % 5 != 0) b(new[] { Cl(0.72f, 0.2f, 0.18f), Cl(0.16f, 0.3f, 0.5f), Cl(0.88f, 0.72f, 0.32f), Cl(0.2f, 0.45f, 0.32f) }[(i + j) % 4], -0.38f + j * 0.125f, 0.11f + i * 0.24f, -0.02f, 0.09f, 0.13f + (j % 3) * 0.02f, 0.6f); } }
            else if (file == "wardrobe") { b(m, 0f, 0.5f, 0f, 1f, 1f, 0.94f); b(M("iron"), 0f, 0.51f, 0.474f, 0.008f, 0.94f, 0.006f); foreach (int s in new[] { -1, 1 }) b(steel, s * 0.05f, 0.5f, 0.49f, 0.015f, 0.12f, 0.03f); }
            else if (file == "tvstand") { b(m, 0f, 0.55f, 0f, 1f, 0.8f, 1f); foreach (int s in new[] { -1, 1 }) b(steel, s * 0.25f, 0.55f, 0.51f, 0.12f, 0.03f, 0.02f); b(steel, 0f, 0.07f, 0f, 0.9f, 0.14f, 0.7f); }
            else if (file == "officechair") { b(m, 0f, 0.45f, 0f, 0.8f, 0.09f, 0.8f); b(m, 0f, 0.76f, -0.38f, 0.74f, 0.46f, 0.1f); b(steel, 0f, 0.22f, 0f, 0.09f, 0.4f, 0.09f); b(steel, 0f, 0.04f, 0f, 0.8f, 0.05f, 0.09f); b(steel, 0f, 0.04f, 0f, 0.09f, 0.05f, 0.8f); }
            else b(m, 0f, 0.5f, 0f, 1f, 1f, 1f);
        }
        /// <summary>The nights of NOMI City are filmed with a much more open lens: the same shade would burn a white hole into the room.</summary>
        Material LampGlow { get { Material m = M("lamp"); if (!k.big) return m; if (dim == null) { dim = new Material(m) { name = "EvLamba" }; if (dim.HasProperty("_EmissionColor")) dim.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * 0.07f); } return dim; } } static Material dim;
        void Lamp(float x, float z, float range, bool big = false) { Material l = LampGlow; thin.Add(l); Cy(l, x, H - 0.07f, z, big ? 0.3f : 0.17f, big ? 0.32f : 0.19f, 0.05f); Cy(M("steel"), x, H - 0.03f, z, big ? 0.34f : 0.2f, big ? 0.34f : 0.2f, 0.03f); Light q = new GameObject("Lamba").AddComponent<Light>(); q.transform.SetParent(inner, false); q.transform.localPosition = new Vector3(x, H - 0.55f, z); q.type = LightType.Point; q.range = range; q.color = new Color(1f, 0.93f, 0.82f); q.shadows = LightShadows.None; lamps.Add(q); }
        /// <summary>A framed picture on a wall; n is the way it faces.</summary>
        void Pic(float x, float y, float z, Vector3 n, float w, float h, int kind)
        {
            Vector3 r = Vector3.Cross(Vector3.up, n), c = new Vector3(x, y, z); Action<Material, float, float, float, float, float> q = (m, a, b, ww, hh, o) => { Vector3 p = c + r * a + Vector3.up * b + n * o; Q(m, p - r * ww * 0.5f - Vector3.up * hh * 0.5f, p + r * ww * 0.5f - Vector3.up * hh * 0.5f, p + r * ww * 0.5f + Vector3.up * hh * 0.5f, p - r * ww * 0.5f + Vector3.up * hh * 0.5f, n); };
            Vector3 e = Mathf.Abs(n.x) > 0.5f ? new Vector3(0.03f, h + 0.08f, w + 0.08f) : new Vector3(w + 0.08f, h + 0.08f, 0.03f); B(M("walnut"), x + n.x * 0.016f, y, z + n.z * 0.016f, e.x, e.y, e.z); q(Cl(0.94f, 0.92f, 0.86f), 0f, 0f, w, h, 0.034f);
            if (kind == 0) { q(Cl(0.95f, 0.62f, 0.36f), 0f, h * 0.17f, w * 0.86f, h * 0.5f, 0.036f); q(Cl(0.16f, 0.36f, 0.5f), 0f, -h * 0.25f, w * 0.86f, h * 0.34f, 0.037f); q(Cl(0.99f, 0.86f, 0.5f), w * 0.16f, h * 0.02f, w * 0.14f, w * 0.14f, 0.038f); }
            else if (kind == 1) for (int i = 0; i < 5; i++) q(new[] { Cl(0.8f, 0.25f, 0.2f), Cl(0.12f, 0.2f, 0.34f), Cl(0.9f, 0.7f, 0.25f), Cl(0.3f, 0.5f, 0.42f), Cl(0.85f, 0.8f, 0.72f) }[i], (i % 3 - 1) * w * 0.26f, (i / 3 - 0.5f) * h * 0.42f, w * 0.22f, h * 0.36f, 0.036f);
            else { q(Cl(0.2f, 0.34f, 0.26f), 0f, -h * 0.2f, w * 0.86f, h * 0.44f, 0.036f); q(Cl(0.66f, 0.8f, 0.88f), 0f, h * 0.2f, w * 0.86f, h * 0.42f, 0.036f); q(Cl(0.9f, 0.92f, 0.94f), -w * 0.1f, h * 0.05f, w * 0.3f, h * 0.24f, 0.037f); }
        }
        void Stand(float x, float z, float w, float h, float d, string wood, bool lamp = false) { B(M(wood), x, h * 0.5f, z, w, h, d, true); B(M("steel"), x, h * 0.62f, z, w * 0.4f, 0.02f, d + 0.03f); if (lamp) { Cy(M("steel"), x, h, z, 0.07f, 0.03f, 0.18f); Material l = LampGlow; thin.Add(l); Cy(l, x, h + 0.16f, z, 0.14f, 0.09f, 0.17f); } }
        void Toilet(float x, float z, float yaw) { Material c = MaterialLibrary.CarPaint(new Color(0.95f, 0.95f, 0.94f)); Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; bool t = Mathf.Abs(f.x) > 0.5f; Cy(c, x + f.x * 0.12f, 0f, z + f.z * 0.12f, 0.15f, 0.2f, 0.38f, t ? 1.25f : 1f, t ? 1f : 1.25f); Cy(M("trim"), x + f.x * 0.12f, 0.385f, z + f.z * 0.12f, 0.215f, 0.215f, 0.035f, t ? 1.25f : 1f, t ? 1f : 1.25f); B(c, x - f.x * 0.2f, 0.62f, z - f.z * 0.2f, t ? 0.18f : 0.4f, 0.45f, t ? 0.4f : 0.18f); B(M("steel"), x - f.x * 0.2f, 0.855f, z - f.z * 0.2f, 0.08f, 0.02f, 0.08f); Solid(new Vector3(x, 0.4f, z), new Vector3(0.5f, 0.8f, 0.5f)); }
        /// <summary>Washbasin with cupboard and mirror against the wall behind it.</summary>
        void Basin(float x, float z, float yaw, float w) { Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; bool t = Mathf.Abs(f.x) > 0.5f; float a = t ? 0.46f : w, b = t ? w : 0.46f; B(M(k.wood), x, 0.52f, z, a, 0.5f, b, true); B(M("marble"), x, 0.79f, z, a + 0.03f, 0.04f, b + 0.03f); Material c = MaterialLibrary.CarPaint(new Color(0.96f, 0.96f, 0.95f)); Cy(c, x, 0.81f, z, 0.14f, 0.2f, 0.12f, 1f, 1f, false); Cy(c, x, 0.83f, z, 0.17f, 0.17f, 0.005f); B(M("steel"), x - f.x * 0.17f, 0.93f, z - f.z * 0.17f, 0.03f, 0.26f, 0.03f); B(M("steel"), x - f.x * 0.11f, 1.05f, z - f.z * 0.11f, t ? 0.14f : 0.025f, 0.025f, t ? 0.025f : 0.14f); B(MaterialLibrary.CarPaint(new Color(0.8f, 0.85f, 0.88f)), x - f.x * 0.21f, 1.62f, z - f.z * 0.21f, t ? 0.02f : w * 0.9f, 0.85f, t ? w * 0.9f : 0.02f); Material l = LampGlow; thin.Add(l); B(l, x - f.x * 0.2f, 2.09f, z - f.z * 0.2f, t ? 0.04f : w * 0.7f, 0.04f, t ? w * 0.7f : 0.04f); }
        void Rug(string m, float x, float z, float w, float d) { B(M(m), x, 0.008f, z, w, 0.016f, d); }
        void Pot(float x, float z, float h) { Fu("plant", x, z, h * 0.6f, h, h * 0.6f, 0f, M("leaf"), false); Solid(new Vector3(x, 0.3f, z), new Vector3(0.4f, 0.6f, 0.4f)); }
        void Desk(float x, float z, float yaw, bool pc)
        {
            Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, r = Vector3.Cross(Vector3.up, f); bool t = Mathf.Abs(f.x) > 0.5f; Action<Material, float, float, float, float, float, float> b = (m, a, y, o, w, h, d) => B(m, x + r.x * a + f.x * o, y, z + r.z * a + f.z * o, t ? d : w, h, t ? w : d); b(M("oak"), 0f, 0.73f, 0f, 1.4f, 0.04f, 0.65f); b(M("iron"), -0.64f, 0.36f, 0f, 0.05f, 0.72f, 0.55f); b(M("iron"), 0.64f, 0.36f, 0f, 0.05f, 0.72f, 0.55f); Solid(new Vector3(x, 0.4f, z), t ? new Vector3(0.65f, 0.8f, 1.4f) : new Vector3(1.4f, 0.8f, 0.65f));
            if (pc) { Material bk = Cl(0.05f, 0.05f, 0.06f); b(bk, 0f, 1.12f, -0.2f, 0.82f, 0.48f, 0.04f); b(MaterialLibrary.Neon(new Color(0.18f, 0.36f, 0.75f), "evekran"), 0f, 1.12f, -0.176f, 0.77f, 0.43f, 0.006f); b(bk, 0f, 0.82f, -0.22f, 0.08f, 0.18f, 0.06f); b(bk, 0f, 0.765f, 0.06f, 0.44f, 0.025f, 0.14f); b(bk, 0.34f, 0.765f, 0.08f, 0.06f, 0.03f, 0.1f); b(bk, 0.52f, 0.25f, 0f, 0.2f, 0.45f, 0.42f); b(MaterialLibrary.Neon(new Color(0.6f, 0.3f, 1f), "pcrgb"), 0.415f, 0.25f, 0.1f, 0.01f, 0.35f, 0.1f); } else { b(Cl(0.8f, 0.25f, 0.2f), -0.4f, 0.8f, -0.12f, 0.2f, 0.1f, 0.26f); b(Cl(0.2f, 0.4f, 0.7f), 0.1f, 0.765f, 0.05f, 0.24f, 0.03f, 0.32f); }
            Fu("officechair", x + f.x * 0.75f, z + f.z * 0.75f, 0.62f, 1.1f, 0.62f, yaw + 180f, M("nose"), false);
        }

        void Furnish()
        {
            float t0 = Time.realtimeSinceStartup; inner = new GameObject("Icerisi").transform; inner.SetParent(root, false); group = inner; Transform was = solids; solids = new GameObject("KatiIc").transform; solids.SetParent(inner, false); parts.Clear(); lamps.Clear(); HomeManager hm = HomeManager.I; float dx = (kx + sx) * 0.5f, m = (sx + mx) * 0.5f;
            Material white = M("whitedoor"), oak = M("oak"), wal = M("walnut"), steel = M("steel"), glow = LampGlow, cloth = Cl(0.42f, 0.45f, 0.48f), linen = Cl(0.9f, 0.89f, 0.86f); thin.Add(glow);
            // ---- salon: the TV hangs on the wall to the bedroom, the sofa has the windows behind it
            float tz = k.big ? 8.3f : 7.4f; sofaM = Matrix4x4.TRS(new Vector3(sx - 9.8f, 0f, tz + 2.8f), Quaternion.Euler(0f, 90f, 0f), Vector3.one); float so = sx - 4.55f; Rug("evkilim", so + 1.5f, tz, 2.6f, 3.4f); Fu("sofa", so, tz, 2.8f, 1.0f, 1.05f, 90f, cloth); Fu("coffeetable", so + 1.55f, tz, 1.25f, 0.45f, 0.75f, 90f, oak); Fu("armchair", so + 1.4f, tz - 1.85f, 0.95f, 1f, 0.95f, 15f, cloth); Fu("floorlamp", so - 0.1f, tz + 1.75f, 0.45f, 1.75f, 0.45f, 0f, null, false); Fu("tvstand", sx - 0.36f, tz, 2.3f, 0.5f, 0.5f, -90f, wal); B(Cl(0.03f, 0.03f, 0.035f), sx - 0.1f, 1.2f, tz, 0.06f, 1.02f, 1.78f); B(glow, sx - 0.068f, 1.2f, tz, 0.006f, 1.1f, 1.86f);
            { Material wh = Cl(0.94f, 0.95f, 0.97f), bk = Cl(0.05f, 0.05f, 0.06f); B(bk, sx - 0.36f, 0.56f, tz + 0.55f, 0.26f, 0.05f, 0.5f); B(wh, sx - 0.36f, 0.525f, tz + 0.55f, 0.3f, 0.03f, 0.54f); B(wh, sx - 0.36f, 0.6f, tz + 0.55f, 0.3f, 0.03f, 0.54f); B(MaterialLibrary.Neon(new Color(0.2f, 0.6f, 1f)), sx - 0.495f, 0.56f, tz + 0.55f, 0.006f, 0.012f, 0.42f); }
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad); screen.name = "TVScreen"; Destroy(screen.GetComponent<Collider>()); screen.transform.SetParent(inner, false); screen.transform.localPosition = new Vector3(sx - 0.137f, 1.2f, tz); screen.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); screen.transform.localScale = new Vector3(1.7f, 0.956f, 1f); screen.GetComponent<MeshRenderer>().sharedMaterial = Cl(0.03f, 0.04f, 0.06f); FlatTv tv = screen.AddComponent<FlatTv>(); tv.Init(20 + place, screen.GetComponent<Renderer>()); if (hm != null) hm.AddTv(20 + place, tv);
            U(sx - 0.9f, tz - 0.5f, 1.1f, "Televizyon", () => hm.UseTv(false)); U(sx - 0.9f, tz + 0.75f, 0.8f, () => WeeKPlay.I != null && WeeKPlay.I.On ? "WeeK Play 5  ·  kapat" : "WeeK Play 5  ·  aç", () => hm.UseConsole()); U(so + 0.4f, tz, 1.35f, () => WeeKPlay.I != null && WeeKPlay.I.On ? "Kanepeye otur  ·  WeeK Play 5 oyna" : "Kanepe  ·  otur, TV izle", () => { if (WeeKPlay.I != null && WeeKPlay.I.On) hm.SitPlay(); else hm.UseTv(true); });
            Fu("bookshelf", 3.35f, c1 + 0.32f, 1.2f, 2f, 0.42f, 0f, wal); Pic(0.55f, 1.6f, c1 + 0.065f, Vector3.forward, 0.55f, 0.75f, 1); Pot(sx - 0.5f, D - 0.6f, 1.5f); Pot(0.5f, D - 0.6f, 1.3f); Lamp(so + 1.2f, tz - 0.4f, 9f, true); foreach (float x in new[] { 0.9f, sx - 0.9f }) foreach (float z in new[] { c1 + 0.8f, D - 0.8f }) { Cy(glow, x, H - 0.02f, z, 0.06f, 0.06f, 0.015f); }
            if (k.big) { Fu("table", 1.5f, c1 + 1.35f, 1.7f, 0.76f, 0.95f, 0f, wal); foreach (int s in new[] { -1, 1 }) for (int i = -1; i <= 1; i += 2) Fu("chair", 1.5f + i * 0.45f, c1 + 1.35f + s * 0.72f, 0.5f, 0.98f, 0.5f, s < 0 ? 0f : 180f, oak, false); Cy(M("evkilim"), 1.5f, 0.76f, c1 + 1.35f, 0.1f, 0.16f, 0.12f); Cy(steel, 1.5f, H - 1f, c1 + 1.35f, 0.012f, 0.012f, 1f); Cy(glow, 1.5f, H - 1.15f, c1 + 1.35f, 0.24f, 0.1f, 0.18f); }
            // ---- kitchen: worktop under the window, tall cupboards, table
            float ty = k.big ? 3.3f : 3.0f, tx = k.big ? 2.7f : 2.45f; Fu("kitchen", 2.1f, 0.5f, 3.7f, 1.2f, 0.95f, 0f, white); Fu("fridge", 0.5f, 1.65f, 0.85f, 1.95f, 0.85f, 90f, steel); foreach (float x in new[] { 0.52f, 3.6f }) { B(white, x, 1.95f, 0.2f, 0.92f, 0.8f, 0.36f, true); B(steel, x + 0.3f, 1.62f, 0.39f, 0.16f, 0.02f, 0.02f); } if (k.big) B(white, 4.5f, 1.1f, 0.32f, 0.5f, 2.2f, 0.6f, true); B(glow, 0.52f, 1.54f, 0.2f, 0.7f, 0.015f, 0.05f); B(glow, 3.6f, 1.54f, 0.2f, 0.7f, 0.015f, 0.05f);
            eatM = Matrix4x4.Translate(new Vector3(tx + 1.5f, 0f, ty - 3f)); Fu("table", tx, ty, 1.5f, 0.76f, 0.9f, 0f, oak); Fu("chair", tx, ty + 0.85f, 0.5f, 0.98f, 0.5f, 180f, oak, false); Fu("chair", tx, ty - 0.8f, 0.5f, 0.98f, 0.5f, 0f, oak, false); Cy(Cl(0.86f, 0.5f, 0.16f), tx + 0.45f, 0.76f, ty, 0.09f, 0.15f, 0.08f); for (int i = 0; i < 4; i++) Cy(i % 2 == 0 ? Cl(0.8f, 0.14f, 0.1f) : Cl(0.95f, 0.55f, 0.1f), tx + 0.45f + Mathf.Cos(i * 1.6f) * 0.06f, 0.82f, ty + Mathf.Sin(i * 1.6f) * 0.06f, 0.035f, 0.03f, 0.06f); Lamp(2.2f, ty, 7f); Pic(0.066f, 1.6f, 0.9f, Vector3.right, 0.01f, 0.01f, 2);
            GameObject plate = MeshFactory.Cylinder(inner, "Tabak", Vector3.zero, 0.15f, 0.025f, Cl(0.97f, 0.97f, 0.97f)), cup = MeshFactory.Cylinder(inner, "Bardak", Vector3.zero, 0.04f, 0.1f, Cl(0.72f, 0.22f, 0.08f)); plate.transform.localPosition = new Vector3(tx, 0.79f, ty + 0.25f); cup.transform.localPosition = new Vector3(tx + 0.27f, 0.82f, ty + 0.2f); plate.SetActive(false); cup.SetActive(false); if (hm != null) hm.AddProps(20 + place, plate, cup);
            U(tx, ty + 0.9f, 1.1f, "Mutfak masası  ·  yemek ye", () => { hm.SetFrame(Eat, 20 + place); hm.UseTable(() => hm.SetFrame(sofa, 20 + place)); }); U(0.95f, 1.75f, 0.9f, "Buzdolabı  ·  soğuk su iç", () => { Sound(Sfx.Door, 0.3f, 1.7f); G.HealPlayer(10); G.Notify("Buz gibi su  ·  can +10", UITheme.Good); }); U(2.4f, 1.25f, 0.85f, "Ocak  ·  çay demle", () => { Sound(Sfx.Pickup, 0.4f, 0.8f); G.HealPlayer(15); G.Notify("Demli çay  ·  can +15", UITheme.Good); });
            // ---- hall and corridor
            Rug("doormat", dx, 0.55f, 0.9f, 0.55f); Stand(kx + 0.27f, 1.5f, 0.36f, 0.85f, 1.2f, "walnut"); B(MaterialLibrary.CarPaint(new Color(0.8f, 0.85f, 0.88f)), kx + 0.075f, 1.65f, 1.5f, 0.02f, 1.1f, 0.7f); for (int i = 0; i < 4; i++) { B(steel, sx - 0.12f, 1.75f, 0.7f + i * 0.28f, 0.1f, 0.04f, 0.03f); if (i % 2 == 0) B(i == 0 ? Cl(0.16f, 0.2f, 0.32f) : Cl(0.5f, 0.34f, 0.2f), sx - 0.17f, 1.3f, 0.7f + i * 0.28f, 0.14f, 0.85f, 0.4f); } Rug("runner", (sx + W) * 0.5f, (c0 + c1) * 0.5f, W - sx - 1.4f, 0.85f); Lamp(dx, 2f, 6f); Lamp(sx + 2f, (c0 + c1) * 0.5f, 6f); Lamp(W - 2f, (c0 + c1) * 0.5f, 6f); Pic(mx - 0.9f, 1.6f, c1 - 0.065f, Vector3.back, 0.7f, 0.5f, 0); Pic(mx - 1.9f, 1.6f, c1 - 0.065f, Vector3.back, 0.5f, 0.5f, 1); Pic(W - 0.95f, 1.6f, c1 - 0.065f, Vector3.back, 0.6f, 0.45f, 2);
            U(dx, 0.5f, 1f, "Dışarı çık  ·  " + (place == 0 ? "koridor" : "apartman"), () => StartCoroutine(Go())); U(kx + 0.7f, 1.6f, 0.8f, "Aynaya bak", () => G.Notify("Saçın başın yerinde kanka.", UITheme.Good));
            // ---- bathroom and WC
            Material enamel = MaterialLibrary.CarPaint(new Color(0.95f, 0.96f, 0.96f)); float tb = c0 - 0.42f, tl = bx - 0.95f; { float x0 = sx + 1.55f, x1 = bx - 0.08f, zc = 0.45f; B(enamel, (x0 + x1) * 0.5f, 0.28f, zc, x1 - x0, 0.56f, 0.76f, true); Q(Cl(0.62f, 0.8f, 0.85f), new Vector3(x0 + 0.08f, 0.565f, zc - 0.3f), new Vector3(x1 - 0.08f, 0.565f, zc - 0.3f), new Vector3(x1 - 0.08f, 0.565f, zc + 0.3f), new Vector3(x0 + 0.08f, 0.565f, zc + 0.3f), Vector3.up); B(steel, x1 - 0.05f, 1.5f, zc, 0.03f, 1.1f, 0.03f); Cy(steel, x1 - 0.2f, 2.02f, zc, 0.11f, 0.11f, 0.02f); B(steel, x1 - 0.12f, 2.05f, zc, 0.18f, 0.02f, 0.02f); B(Glass, x0 + 0.4f, 1.3f, zc + 0.37f, 0.8f, 1.45f, 0.012f); }
            Basin(bx - 0.32f, 1.95f, -90f, 0.95f); Toilet(sx + 0.45f, 0.95f, 90f); B(enamel, sx + 0.4f, 0.43f, 2.1f, 0.6f, 0.86f, 0.6f, true); Cy(Cl(0.12f, 0.13f, 0.15f), sx + 0.705f, 0.45f, 2.1f, 0.01f, 0.01f, 0.01f); B(Cl(0.1f, 0.11f, 0.13f), sx + 0.703f, 0.45f, 2.1f, 0.01f, 0.34f, 0.34f); B(Cl(0.3f, 0.5f, 0.55f), bx - 0.075f, 1.35f, 1.15f, 0.03f, 0.6f, 0.4f); Rug("evkilim", bx - 1.05f, 1.6f, 0.9f, 0.6f); Lamp((sx + bx) * 0.5f, c0 * 0.55f, 5f);
            U(bx - 0.8f, 1.05f, 0.8f, "Duş  ·  elini yüzünü yıka, ferahla", () => StartCoroutine(Wash())); U(bx - 0.75f, 2f, 0.75f, "Lavabo  ·  ellerini yıka", () => { Sound(Sfx.Pickup, 0.3f, 0.6f); G.Notify("Eller tertemiz.", UITheme.Good); }); U(sx + 0.8f, 2.2f, 0.7f, "Çamaşır makinesi", () => { Sound(Sfx.Click); G.Notify("Makine çalıştı. 40 derece, renkliler.", UITheme.Cyan); });
            Toilet((bx + wx) * 0.5f + 0.15f, 0.42f, 0f); Basin(wx - 0.32f, c0 - 1.35f, -90f, 0.55f); Lamp((bx + wx) * 0.5f, c0 * 0.5f, 4f); U((bx + wx) * 0.5f + 0.1f, 0.95f, 0.75f, "Tuvalet  ·  sifonu çek", () => { Sound(Sfx.Door, 0.25f, 0.5f); G.Notify("Şırrr...", UITheme.Muted); });
            // ---- master bedroom: head of the bed at the wall to the second bedroom
            float bz = k.big ? 8.4f : 7.4f; bedM = Matrix4x4.TRS(new Vector3(mx - 9.5f, 0f, bz - 4.2f), Quaternion.Euler(0f, 90f, 0f), Vector3.one); Fu("bed", mx - 1.28f, bz, 1.95f, 1.1f, 2.35f, -90f, linen); Rug("evkilim", mx - 1.9f, bz, 1.6f, 3f); foreach (int s in new[] { -1, 1 }) Stand(mx - 0.32f, bz + s * 1.3f, 0.46f, 0.5f, 0.46f, k.wood, true); Fu("wardrobe", sx + 0.42f, bz - 0.35f, 1.4f, 2.25f, 0.65f, 90f, wal); Fu("wardrobe", sx + 0.42f, bz + 1.05f, 1.4f, 2.25f, 0.65f, 90f, wal); Pic(mx - 0.066f, 1.75f, bz, Vector3.left, 1.3f, 0.6f, 0); Pot(mx - 0.45f, D - 0.5f, 1.1f); Lamp(m, bz - 0.4f, 7f, true);
            U(mx - 2.6f, bz, 1.2f, "Yatak  ·  uyu (sabaha kadar)", () => hm.UseBed()); U(mx - 1.3f, bz - 1.4f, 0.8f, "Yatak  ·  uyu (sabaha kadar)", () => hm.UseBed()); U(sx + 1.05f, bz + 0.3f, 1.1f, "Gardırop  ·  kıyafet değiştir", () => hm.UseWardrobe());
            // ---- second bedroom with the computer
            Fu("bed", mx + 1.28f, D - 1.55f, 1.6f, 1.05f, 2.3f, 90f, linen); Stand(mx + 0.32f, D - 2.75f, 0.46f, 0.5f, 0.46f, "oak", true); Fu("wardrobe", W - 0.95f, c1 + 0.42f, 1.35f, 2.2f, 0.62f, 0f, oak); Desk(W - 0.4f, D - 2.3f, -90f, !k.big); Rug("runner", (mx + W) * 0.5f + 0.2f, (c1 + D) * 0.5f, 1.5f, 1.9f); Pic(mx + 0.066f, 1.65f, D - 1.55f, Vector3.right, 0.9f, 0.6f, 2); Lamp((mx + W) * 0.5f, (c1 + D) * 0.5f, 7f); U(mx + 2.7f, D - 1.4f, 0.9f, "Yatak  ·  uyu (sabaha kadar)", () => hm.UseBed()); if (!k.big) U(W - 1.2f, D - 2.3f, 0.95f, "Bilgisayar  ·  WeeKOS", () => WeeKOS.Ensure().Open(4));
            // ---- children's room: bunk bed, toys, a goal post on the rug
            { float x0 = W - 0.55f, zc = 1.15f; foreach (float y in new[] { 0.35f, 1.5f }) { B(Cl(0.2f, 0.45f, 0.72f), x0, y, zc, 0.95f, 0.1f, 2f); B(linen, x0, y + 0.12f, zc, 0.88f, 0.14f, 1.92f); B(y < 1f ? Cl(0.92f, 0.4f, 0.25f) : Cl(0.95f, 0.78f, 0.25f), x0, y + 0.2f, zc + 0.25f, 0.9f, 0.05f, 1.35f); B(M("trim"), x0, y + 0.24f, 0.4f, 0.5f, 0.1f, 0.3f); } foreach (float x in new[] { x0 - 0.45f, x0 + 0.45f }) foreach (float z in new[] { zc - 0.98f, zc + 0.98f }) B(Cl(0.2f, 0.45f, 0.72f), x, 0.98f, z, 0.06f, 1.96f, 0.06f); for (int i = 0; i < 5; i++) B(Cl(0.95f, 0.78f, 0.25f), x0 - 0.5f, 0.3f + i * 0.3f, zc + 0.75f, 0.04f, 0.04f, 0.36f); Solid(new Vector3(x0, 0.95f, zc), new Vector3(1f, 1.9f, 2.05f)); }
            Fu("bookshelf", rx + 0.3f, 1.2f, 1f, 1.5f, 0.38f, 90f, oak); Rug("evkilim", rx + 1.45f, 1.5f, 1.3f, 1.5f); Material ball = Cl(0.95f, 0.95f, 0.95f); GameObject bl = MeshFactory.Sphere(inner, "Top", Vector3.zero, Vector3.one * 0.22f, ball); bl.transform.localPosition = new Vector3(rx + 1.3f, 0.125f, 1.9f); for (int i = 0; i < 6; i++) B(new[] { Cl(0.85f, 0.2f, 0.2f), Cl(0.2f, 0.6f, 0.3f), Cl(0.95f, 0.75f, 0.2f) }[i % 3], rx + 1.6f + i % 3 * 0.13f, 0.08f + i / 3 * 0.12f, 1.1f, 0.12f, 0.12f, 0.12f); Pic(rx + 0.066f, 1.9f, 2.35f, Vector3.right, 0.5f, 0.4f, 1); Lamp((rx + W) * 0.5f, c0 * 0.5f, 6f);
            // ---- study (only in the big one)
            if (k.big) { Desk((wx + rx) * 0.5f, 0.42f, 0f, true); Fu("bookshelf", wx + 0.3f, 2.1f, 1.2f, 2f, 0.4f, 90f, wal); Fu("armchair", rx - 0.65f, 2.6f, 0.85f, 0.95f, 0.85f, -120f, cloth); Rug("runner", (wx + rx) * 0.5f, 2f, 1.2f, 1.7f); Pic(rx - 0.066f, 1.65f, 1.2f, Vector3.left, 0.7f, 0.5f, 0); Lamp((wx + rx) * 0.5f, c0 * 0.55f, 6f); U((wx + rx) * 0.5f, 1.25f, 0.95f, "Bilgisayar  ·  WeeKOS", () => WeeKOS.Ensure().Open(4)); }
            // ---- balcony
            float yz = D + 1.15f; Cy(steel, 2.6f, 0f, yz, 0.16f, 0.03f, 0.03f); Cy(steel, 2.6f, 0f, yz, 0.025f, 0.025f, 0.7f); Cy(oak, 2.6f, 0.7f, yz, 0.36f, 0.36f, 0.03f); Solid(new Vector3(2.6f, 0.4f, yz), new Vector3(0.5f, 0.75f, 0.5f)); Fu("chair", 1.75f, yz, 0.5f, 0.95f, 0.5f, 90f, oak, false); Fu("chair", 3.45f, yz, 0.5f, 0.95f, 0.5f, -90f, oak, false); Pot(0.35f, yz + 0.35f, 1f); Pot(mx - 0.5f, yz + 0.3f, 1.2f); Pot(sx + 0.2f, D + 0.65f, 0.9f); for (int i = 0; i < 6; i++) { float x = sx - 1.6f + i * 0.32f; B(M("terracotta"), x, 0.86f, D + 1.86f, 0.28f, 0.16f, 0.16f); Cy(M("leaf"), x, 0.93f, D + 1.86f, 0.11f, 0.06f, 0.14f); Cy(i % 2 == 0 ? Cl(0.9f, 0.2f, 0.3f) : Cl(0.95f, 0.7f, 0.85f), x + 0.03f, 1.05f, D + 1.84f, 0.05f, 0.03f, 0.05f); }
            U(2.6f, yz, 1.4f, "Balkon  ·  manzaraya karşı çay iç", () => { Sound(Sfx.Pickup, 0.4f, 0.8f); G.HealPlayer(20); G.Notify("Manzara, çay, keyif  ·  can +20", UITheme.Good); });
            Flush("Es"); soft = null; room.Clear(); solids = was; group = root; Debug.Log("[Ev] esyalar " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0") + " ms");
        }
        IEnumerator Wash() { if (busy) yield break; busy = true; yield return HomeManager.I.Dark(1f, 0.4f); Sound(Sfx.Pickup, 0.4f, 0.5f); yield return new WaitForSecondsRealtime(0.8f); G.HealPlayer(40); yield return HomeManager.I.Dark(0f, 0.5f); G.Notify("Mis gibi oldun  ·  can +40", UITheme.Good); busy = false; }

        // ------------------------------------------------------------------ tests: where a home of w x d fits on a flat roof
        static IEnumerator Scan(float w, float d)
        {
            List<Vector3> ps = new List<Vector3>(), ns = new List<Vector3>(); List<string> info = new List<string>();
            if (CityPlus.I != null) CityPlus.I.EachDoor((p, n, f) => { ps.Add(p); ns.Add(n); info.Add(""); }); NomiDoors.Each((p, n, f, t) => { ps.Add(p); ns.Add(n); info.Add(t); });
            if (CityPlus.Place == 0 && HomeManager.I != null) { ps.Add(HomeManager.I.EntrancePos); ns.Add(Vector3.forward); info.Add("sahil"); }
            List<KeyValuePair<float, string>> best = new List<KeyValuePair<float, string>>(); int mask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); RaycastHit h;
            for (int i = 0; i < ps.Count; i++)
            {
                if (i % 12 == 0) yield return null; Vector3 n = ns[i]; n.y = 0f; n.Normalize(); Vector3 s = Vector3.Cross(Vector3.up, n); float top = -1f; string line = null;
                for (int turn = 0; turn < 2 && top < 0f; turn++) for (float back = 0f; back < 10f && top < 0f; back += 1.5f) for (int side = 0; side < 7 && top < 0f; side++)
                {
                    float W = turn == 0 ? w : d, D = turn == 0 ? d : w; Vector3 c = ps[i] - n * (1.4f + back + D * 0.5f) + s * (side % 2 == 0 ? side : -side - 1) * 1.2f; bool ok = true; float y = 0f;
                    for (int a = 0; a < 5 && ok; a++) for (int b = 0; b < 5 && ok; b++) { Vector3 q = c + s * ((a - 2) * W * 0.25f) + n * ((b - 2) * D * 0.25f); q.y = ps[i].y + 150f; if (!Physics.Raycast(q, Vector3.down, out h, 146f, mask, QueryTriggerInteraction.Ignore) || h.normal.y < 0.97f) ok = false; else if (a == 0 && b == 0) y = h.point.y; else if (Mathf.Abs(h.point.y - y) > 0.25f) ok = false; }
                    if (!ok || y - ps[i].y < 6f) continue; top = y; c.y = y; string v = ""; float sum = 0f;
                    for (int k = 0; k < 4; k++) { Vector3 dir = Quaternion.Euler(0f, k * 90f, 0f) * n; float free = 0f; for (int r = -3; r <= 3; r++) { Vector3 o = c + Vector3.up * 2.2f + dir * ((k % 2 == 0 ? D : W) * 0.5f + 0.5f); Vector3 u = Quaternion.Euler(0f, r * 11f, 0f) * dir; free += Physics.Raycast(o, u, out h, 300f, mask, QueryTriggerInteraction.Ignore) ? h.distance : 300f; } int sea = 0; for (int r = -4; r <= 4; r++) { Vector3 u = Quaternion.Euler(0f, r * 10f, 0f) * dir; Vector3 o = c + Vector3.up * 2f + dir * ((k % 2 == 0 ? D : W) * 0.5f + 0.5f); u.y = -Mathf.Max(0.05f, (o.y - 0.5f) / 420f); if (!Physics.Raycast(o, u.normalized, out h, 430f, mask, QueryTriggerInteraction.Ignore) || h.point.y < 0.9f) sea++; } v += " " + (free / 7f).ToString("0") + "/" + sea; sum = Mathf.Max(sum, sea * 40f + free / 10f); }
                    { string o2 = ""; int good = 0; float d0 = 0f; for (int k = -3; k <= 3; k++) { Vector3 o = ps[i] + n * 0.4f + s * k * 1.3f + Vector3.up * 2.2f; if (Physics.Raycast(o, n, out h, 16f, mask, QueryTriggerInteraction.Ignore) && h.distance > 4f && Vector3.Dot(h.normal, -n) > 0.9f) { if (k == 0) d0 = h.distance; good++; } } if (CityPlus.Place == 1) sum += good * 30f; o2 = " karsi=" + good + "/" + d0.ToString("0.0"); v += o2; }
                    line = sum.ToString("0") + " cati=" + c + " yukseklik=" + (y - ps[i].y).ToString("0.0") + " kapi=" + ps[i].ToString("0.00") + " n=" + n.ToString("0.00") + " don=" + turn + " gorus" + v + " " + info[i]; best.Add(new KeyValuePair<float, string>(sum, line));
                }
            }
            best.Sort((a, b) => b.Key.CompareTo(a.Key)); Debug.Log("[Ev] kapi " + ps.Count + " uygun cati " + best.Count); for (int i = 0; i < best.Count && i < 40; i++) Debug.Log("[Ev] " + best[i].Value);
        }
        public static IEnumerator Qa(string[] q) { Func<int, float> F = i => float.Parse(q[i], System.Globalization.CultureInfo.InvariantCulture); if (q[2] == "gir") { if (CityPlus.Place >= 0) Goal = CityPlus.Place; I.StartCoroutine(I.Come()); yield return new WaitForSecondsRealtime(1.5f); } else if (q[2] == "yakin") { Vector3 at = OrtakoyMap.Offset + new Vector3(F(3), 0f, F(4)); if (CityPlus.I != null) CityPlus.I.EachDoor((p, n, f) => { float d = new Vector2(p.x - at.x, p.z - at.z).magnitude; if (d < 30f) Debug.Log("[Ev] kapi " + d.ToString("0.0") + " m, " + (p - OrtakoyMap.Offset).ToString("0.0") + " yon " + n.ToString("0.0") + " kat " + f); }); } else if (q[2] == "cik") { I.StartCoroutine(I.Go()); yield return new WaitForSecondsRealtime(1.5f); } else if (q[2] == "yer") { Pl.Teleport(I.Point(F(3), 0.08f, F(4)), I.root.eulerAngles.y + F(5)); if (CameraRig.Instance != null) { CameraRig.Instance.Yaw = I.root.eulerAngles.y + F(5); CameraRig.Instance.Pitch = q.Length > 6 ? F(6) : 4f; } yield return new WaitForSecondsRealtime(0.7f); } else if (q[2] == "kapi") { Vector3 d; if (DoorNow(out d)) { Vector3 n = Specs[Mathf.Max(0, I.place)].doorN; Pl.Teleport(d + n * F(3) + Vector3.up * 0.3f, Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg); } yield return new WaitForSecondsRealtime(0.8f); } else if (q[2] == "daire") { CityPlus.I.QaDoor(); yield return new WaitForSecondsRealtime(1f); } else if (q[2] == "kim") { Vector3 c = Camera.main.transform.position; Debug.Log("[Ev] kamera yerel " + I.root.InverseTransformPoint(c)); foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude)) if (r.enabled && (r.rootBone != null ? r.rootBone.position - c : r.transform.position - c).sqrMagnitude < 16f) Debug.Log("[Ev] deri " + r.name + " " + r.transform.parent.name + "/" + (r.transform.parent.parent != null ? r.transform.parent.parent.name : "") + " gorunur=" + r.isVisible + " golge=" + r.shadowCastingMode + " kemik=" + (r.rootBone != null ? r.rootBone.name + r.rootBone.position : "") + " mesh=" + r.sharedMesh.name + " " + r.localBounds); foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude)) if (r.enabled && r.bounds.SqrDistance(c) < 0.6f && r.bounds.size.magnitude < 6f) { string n = r.name; Transform t = r.transform; while (t.parent != null) { t = t.parent; n = t.name + "/" + n; } Debug.Log("[Ev] yakin " + n + " " + r.bounds.center + " golge=" + r.shadowCastingMode); } } else if (q[2] == "isik") { if (q.Length > 3) foreach (Light l in I.lamps) l.enabled = q[3] == "1"; Vector3 c = Camera.main.transform.position; foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.enabled && (l.type == LightType.Directional || (l.transform.position - c).magnitude < l.range + 2f)) Debug.Log("[Senaryo] isik " + l.name + " " + l.type + " g=" + l.intensity + " m=" + (l.transform.position - c).magnitude + " r=" + l.range + " yon=" + l.transform.forward + " golge=" + l.shadows); } else if (q[2] == "tv") HomeManager.I.QaTvKanal(int.Parse(q[3])); else if (q[2] == "kisi")
            {
                // everybody around, the ones without a real body first; the camera goes to number n
                Vector3 o = Pl.transform.position; List<CharacterRig> all = new List<CharacterRig>(FindObjectsByType<CharacterRig>(FindObjectsInactive.Exclude)); all.RemoveAll(r => (r.transform.position - o).magnitude > float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture)); Func<CharacterRig, bool> real = r => r.transform.Find("Insan") != null;
                all.Sort((a, b) => real(a) != real(b) ? (real(a) ? 1 : -1) : (a.transform.position - o).sqrMagnitude.CompareTo((b.transform.position - o).sqrMagnitude)); int n = int.Parse(q[3]), box = all.FindAll(r => !real(r)).Count; if (n == 0) { string s = ""; foreach (CharacterRig r in all) if (!real(r)) { string t = r.name; Transform u = r.transform.parent; while (u != null) { t = u.name + "/" + t; u = u.parent; } s += " | " + t; } Debug.Log("[Senaryo] kisi toplam=" + all.Count + " kutu=" + box + s); }
                if (n < all.Count) { Transform t = all[n].transform; CameraRig.Instance.enabled = false; Camera.main.transform.position = t.position + t.forward * 2.3f + Vector3.up * 1.5f + t.right * 0.4f; Camera.main.transform.LookAt(t.position + Vector3.up * 1.05f); } yield return null;
            }
            else if (q[2] == "giy") Outfit.Dress(Pl.Avatar, q[3]); if (q[2] == "tara") yield return Scan(float.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture)); }
    }

    // ==================================================================== the grocer opposite the home in Ortaköy
    public partial class OrtakoyMap
    {
        bool grocer;
        /// <summary>The name over the door is a plain MARKET; whoever wants another one writes it into bakkal-adi.txt in the save folder of this computer.</summary>
        static string GrocerName { get { try { string f = System.IO.Path.Combine(Application.persistentDataPath, "bakkal-adi.txt"); if (System.IO.File.Exists(f)) { string s = System.IO.File.ReadAllText(f).Trim(); if (s.Length > 1 && s.Length < 25) return s; } } catch (Exception) { } return "MARKET"; } }
        public void Grocer(Vector3 door, Vector3 n)
        {
            if (grocer || GameManager.I == null) return; int mask = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)); RaycastHit h; Vector3 o = door + Vector3.up * 1.8f + n * 0.3f; if (!Physics.Raycast(o, n, out h, 14f, mask, QueryTriggerInteraction.Ignore)) { Debug.Log("[Ev] bakkal icin duvar yok"); return; } grocer = true;
            Vector3 w = h.point, q = h.normal; q.y = 0f; q.Normalize(); RaycastHit g; float y = Physics.Raycast(w + q * 1.1f + Vector3.up, Vector3.down, out g, 5f, mask, QueryTriggerInteraction.Ignore) ? g.point.y : door.y; Vector3 at = new Vector3(w.x, y, w.z) - Offset; string name = GrocerName; Color red = new Color(0.78f, 0.05f, 0.07f);
            if (CityPlus.I != null) CityPlus.I.DropDoors(new Vector3(w.x, y, w.z), 3.6f); float yaw = Mathf.Atan2(-q.x, -q.z) * Mathf.Rad2Deg; GameObject s = new GameObject("OrtShop"); s.transform.SetParent(root, false); s.transform.position = new Vector3(w.x, y, w.z); s.transform.rotation = Quaternion.Euler(0f, yaw, 0f); Transform t = s.transform; const float W = 5.6f;
            ShopInstance shop = new ShopInstance { kind = ShopKind.Bakkal, name = name, zone = "Ortaköy", center = t.position, entrance = t.position + q * 1.6f, seed = 4242, building = s, tint = red }; shops.Add(shop); if (ShopPortals.I != null) ShopPortals.I.AddShop(t, Vector3.zero, W / 0.8f, red, 0f, shop);
            // the red band with white letters, flags and what hangs on the wall above
            Material r = MaterialLibrary.Cloth(red), white = MaterialLibrary.Cloth(new Color(0.94f, 0.94f, 0.93f)), grey = MaterialLibrary.Cloth(new Color(0.55f, 0.56f, 0.58f)); MeshFactory.Box(t, "Bant", new Vector3(0f, 3.62f, -0.72f), new Vector3(W + 0.6f, 0.95f, 0.22f), r); MeshFactory.Box(t, "BantAlt", new Vector3(0f, 3.12f, -0.73f), new Vector3(W + 0.6f, 0.06f, 0.24f), white);
            GameObject b = new GameObject("Ad"); b.transform.SetParent(t, false); b.transform.localPosition = new Vector3(0f, 3.62f, -0.85f); TextMesh m = b.AddComponent<TextMesh>(); m.font = UITheme.Display; m.fontSize = 128; m.characterSize = 1f; m.anchor = TextAnchor.MiddleCenter; m.alignment = TextAlignment.Center; m.color = Color.white; m.text = name; b.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(m.font); b.AddComponent<WorldTextFit>().Target = new Vector2(W * 0.8f, 0.66f);
            for (int i = 0; i < 9; i++) { GameObject f = MeshFactory.Box(t, "Flama", new Vector3(-W * 0.5f + W * i / 8f, 4.3f - 0.12f * Mathf.Sin(i / 8f * Mathf.PI), -0.6f), new Vector3(0.34f, 0.34f, 0.01f), i % 2 == 0 ? r : white); f.transform.localRotation = Quaternion.Euler(0f, 0f, 45f); } MeshFactory.Box(t, "Ip", new Vector3(0f, 4.48f, -0.6f), new Vector3(W + 0.2f, 0.015f, 0.015f), grey);
            foreach (float x in new[] { -1.9f, 1.7f }) { MeshFactory.Box(t, "Klima", new Vector3(x, 5.1f, -0.24f), new Vector3(0.85f, 0.6f, 0.36f), white); MeshFactory.Box(t, "KlimaIzgara", new Vector3(x - 0.1f, 5.1f, -0.425f), new Vector3(0.5f, 0.5f, 0.02f), grey); }
            for (int i = 0; i < 3; i++) { MeshFactory.Box(t, "Kasa", new Vector3(-W * 0.5f + 0.2f, 0.18f + i * 0.31f, -1f), new Vector3(0.5f, 0.28f, 0.36f), i % 2 == 0 ? r : MaterialLibrary.Cloth(new Color(0.15f, 0.35f, 0.6f)), i == 0); }
            Debug.Log("[Ev] bakkal " + t.position + " karsi " + h.distance.ToString("0.0") + " m");
        }
    }
}
