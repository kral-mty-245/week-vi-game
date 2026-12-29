using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>7.10, small life in the streets of all cities: umbrellas in the rain and scarves in the cold, flocks of pigeons, people who take a picture of the player, leaves and dust, prints in sand and of wet shoes, echo under bridges, rain and wipers on the windscreen.</summary>
    public class StreetPlus : MonoBehaviour
    {
        public static StreetPlus I; static GameManager G { get { return GameManager.I; } } static Vector3 Me { get { return GameManager.I.Player.transform.position; } }
        static readonly int Solid = ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer));
        static bool Outside { get { return !WeatherSystem.PlayerIndoors && !ShopPortals.Inside && !(InteriorManager.I != null && InteriorManager.I.Inside); } }
        void Awake() { I = this; soft = false; } void OnDestroy() { if (I == this) I = null; held.Clear(); }
        void Update()
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) { if (glass != null && glass.activeSelf) glass.SetActive(false); return; } float dt = Time.deltaTime; bool open = Outside; Dress(dt, open); Flock(dt, open); Fans(dt, open); Wind(dt, open); Ground(dt, open); Echo(dt, open); Glass(dt);
        }

        // ------------------------------------------------------------------ umbrellas and scarves
        class Held { public CharacterRig rig; public Transform t; public Pedestrian p; }
        static readonly Dictionary<CharacterRig, Held> held = new Dictionary<CharacterRig, Held>(); static readonly List<CharacterRig> gone = new List<CharacterRig>(); readonly HashSet<CharacterRig> warm = new HashSet<CharacterRig>(); float dressAt; Mesh roof, scarf; readonly Material[] cloth = new Material[7]; Material stick;
        static readonly Color[] Cloths = { new Color(0.08f, 0.08f, 0.1f), new Color(0.7f, 0.1f, 0.12f), new Color(0.1f, 0.25f, 0.55f), new Color(0.12f, 0.4f, 0.25f), new Color(0.85f, 0.6f, 0.15f), new Color(0.45f, 0.2f, 0.5f), new Color(0.75f, 0.75f, 0.78f) };
        Material Cloth(int i) { if (cloth[i] == null) { cloth[i] = new Material(MaterialLibrary.Cloth(Cloths[i])) { name = "Semsiye" + i }; cloth[i].SetFloat("_Cull", 0f); } return cloth[i]; }
        /// <summary>Does this person carry an umbrella now? Called when the arms are set.</summary>
        public static bool Holds(CharacterRig r) { return held.Count > 0 && r != null && held.ContainsKey(r); }
        /// <summary>The arm of the simple figures; the realistic people do it themselves.</summary>
        public static void Arm(CharacterRig r) { if (r.human != null || !Holds(r)) return; if (r.armR != null) r.armR.localRotation = Quaternion.Euler(-32f, 0f, 4f); if (r.elbowR != null) r.elbowR.localRotation = Quaternion.Euler(-88f, 0f, 0f); }
        void Dress(float dt, bool open)
        {
            WeatherSystem w = WeatherSystem.I; bool rain = open && w != null && w.RainIntensity > 0.22f, cold = WinterFun.Snow > 0.3f; gone.Clear(); foreach (KeyValuePair<CharacterRig, Held> k in held) { Held h = k.Value; if (h.rig == null || h.t == null) { gone.Add(k.Key); continue; } if (rain && !h.p.IsDead && !h.p.Ragdolled && !h.p.hostile && h.p.gameObject.activeInHierarchy && (h.p.transform.position - Me).sqrMagnitude < 75f * 75f) continue; Destroy(h.t.gameObject); gone.Add(k.Key); } foreach (CharacterRig r in gone) held.Remove(r);
            if ((dressAt -= dt) > 0f || !rain && !cold || G.Npcs == null) return; dressAt = 0.5f; int most = GInput.Light ? 6 : 26;
            foreach (Pedestrian p in G.Npcs.pedestrians)
            {
                if (p == null || p.rig == null || p.IsDead || p.isPolice || p.hostile || !p.gameObject.activeInHierarchy || (p.transform.position - Me).sqrMagnitude > 55f * 55f) continue; int id = (p.GetHashCode() & 0x7fffffff) % 1009;
                if (rain && held.Count < most && id % 10 < 6 && p.activity == Pedestrian.Act.None && p.rig.handR != null && !held.ContainsKey(p.rig)) held[p.rig] = new Held { rig = p.rig, p = p, t = Umbrella(id % 7) };
                if (cold && id % 10 < 7 && p.rig.head != null && warm.Add(p.rig)) Scarf(p.rig, (id / 7) % 7); if (warm.Count > 400) warm.Clear();
            }
        }
        void LateUpdate() { foreach (KeyValuePair<CharacterRig, Held> k in held) { Held h = k.Value; if (h.rig == null || h.t == null || h.rig.handR == null) continue; h.t.SetPositionAndRotation(h.rig.handR.position, h.p.transform.rotation * Quaternion.Euler(-7f, 0f, 5f)); } }
        Transform Umbrella(int c)
        {
            if (roof == null)
            {
                const int N = 8; List<Vector3> v = new List<Vector3> { new Vector3(0f, 1.08f, 0f) }; List<int> t = new List<int>(); foreach (Vector2 q in new[] { new Vector2(0.32f, 1.01f), new Vector2(0.58f, 0.82f) }) for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; v.Add(new Vector3(Mathf.Cos(a) * q.x, q.y, Mathf.Sin(a) * q.x)); }
                for (int i = 0; i < N; i++) { int j = (i + 1) % N; t.AddRange(new[] { 0, 1 + j, 1 + i, 1 + i, 1 + j, 1 + N + j, 1 + i, 1 + N + j, 1 + N + i }); } roof = new Mesh { name = "Semsiye" }; roof.SetVertices(v); roof.SetTriangles(t, 0); roof.RecalculateNormals(); roof.RecalculateBounds(); stick = MaterialLibrary.Metal;
            }
            GameObject g = new GameObject("Semsiye"); GameObject r = new GameObject("Kumas"); r.transform.SetParent(g.transform, false); r.AddComponent<MeshFilter>().sharedMesh = roof; r.AddComponent<MeshRenderer>().sharedMaterial = Cloth(c); MeshFactory.Box(g.transform, "Sap", new Vector3(0f, 0.5f, 0f), new Vector3(0.018f, 1.16f, 0.018f), stick, false, false); return g.transform;
        }
        void Scarf(CharacterRig r, int c)
        {
            Transform at = r.torso != null ? r.torso : r.head; if (scarf == null) { const int N = 14, M = 6; Vector3[] v = new Vector3[N * M]; int[] t = new int[N * M * 6]; for (int i = 0; i < N; i++) for (int j = 0; j < M; j++) { float a = i * Mathf.PI * 2f / N, b = j * Mathf.PI * 2f / M; float q = 0.088f + Mathf.Cos(b) * 0.03f; v[i * M + j] = new Vector3(Mathf.Cos(a) * q, Mathf.Sin(b) * 0.042f, Mathf.Sin(a) * q); int k = (i * M + j) * 6, i2 = (i + 1) % N, j2 = (j + 1) % M; t[k] = i * M + j; t[k + 1] = i * M + j2; t[k + 2] = i2 * M + j; t[k + 3] = i2 * M + j; t[k + 4] = i * M + j2; t[k + 5] = i2 * M + j2; } scarf = new Mesh { name = "Atki", vertices = v, triangles = t }; scarf.RecalculateNormals(); scarf.RecalculateBounds(); }
            if (r.human == null) return; Transform neck = r.human.Neck; if (neck == null) return; GameObject g = new GameObject("Atki"); g.transform.SetParent(neck, false); g.transform.position = neck.position + Vector3.up * 0.015f; g.transform.rotation = at.rotation; Vector3 s = neck.lossyScale; g.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, s.x), 1f / Mathf.Max(0.01f, s.y), 1f / Mathf.Max(0.01f, s.z)); g.AddComponent<MeshFilter>().sharedMesh = scarf; g.AddComponent<MeshRenderer>().sharedMaterial = Cloth(c);
            MeshFactory.Box(g.transform, "Uc", new Vector3(0.05f, -0.13f, 0.115f), new Vector3(0.07f, 0.24f, 0.022f), Cloth(c), false, false);
        }

        // ------------------------------------------------------------------ a flock of pigeons that flies up
        class Dove { public Transform t, l, r; public Vector3 v; public float ph, peck; } readonly List<Dove> doves = new List<Dove>(); float flockAt = 14f, up7 = -1f; Vector3 flockPos;
        void Flock(float dt, bool open)
        {
            if (doves.Count == 0)
            {
                if ((flockAt -= dt) > 0f || !open || G.InVehicle || WeatherSystem.I != null && WeatherSystem.I.RainIntensity > 0.3f) return; flockAt = 6f; Vector3 f = Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * G.Player.transform.forward, p = Me + f * Random.Range(20f, 34f); RaycastHit h; if (!Physics.Raycast(p + Vector3.up * 9f, Vector3.down, out h, 14f, Solid, QueryTriggerInteraction.Ignore) || h.normal.y < 0.97f || Mathf.Abs(h.point.y - Me.y) > 2.5f || h.point.y < Swimmers.SeaTop + 0.2f || Physics.CheckSphere(h.point + Vector3.up * 2.4f, 2f, Solid, QueryTriggerInteraction.Ignore)) return;
                flockPos = h.point; up7 = -1f; int n = GInput.Light ? 6 : 13; Material grey = MaterialLibrary.Cloth(new Color(0.45f, 0.48f, 0.54f)), dark = MaterialLibrary.Cloth(new Color(0.22f, 0.25f, 0.3f)); for (int i = 0; i < n; i++) { Vector2 q = Random.insideUnitCircle * 2.6f; Transform t = new GameObject("Guvercin").transform; t.SetParent(transform, false); t.position = flockPos + new Vector3(q.x, 0.09f, q.y); t.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f); MeshFactory.Sphere(t, "Govde", Vector3.zero, new Vector3(0.12f, 0.12f, 0.25f), grey); MeshFactory.Sphere(t, "Bas", new Vector3(0f, 0.09f, 0.11f), Vector3.one * 0.07f, dark); MeshFactory.Box(t, "Kuyruk", new Vector3(0f, 0.01f, -0.15f), new Vector3(0.07f, 0.015f, 0.12f), dark, false, false); Dove d = new Dove { t = t, ph = Random.value * 9f, peck = Random.value * 4f }; for (int s = -1; s <= 1; s += 2) { Transform w = new GameObject("Kanat").transform; w.SetParent(t, false); w.localPosition = new Vector3(0.045f * s, 0.035f, 0f); MeshFactory.Box(w, "K", new Vector3(0.1f * s, 0f, -0.01f), new Vector3(0.2f, 0.012f, 0.12f), grey, false, false); w.localRotation = Quaternion.Euler(0f, 0f, -78f * s); if (s < 0) d.l = w; else d.r = w; } doves.Add(d); }
                return;
            }
            Vector3 to = flockPos - Me; float far = to.magnitude; if (up7 < 0f)
            {
                bool scare = far < (G.InVehicle ? 13f : G.Player.StandingStill ? 2.6f : 6.5f) || Time.time - PlayerCombat.LastShotTime < 0.4f && far < 60f; if (far > 80f) { Clear(); flockAt = 12f; return; }
                foreach (Dove d in doves) { d.peck -= dt; float k = Mathf.Repeat(Time.time * 1.1f + d.ph, 3f); d.t.localRotation = Quaternion.Euler(k < 0.7f ? 34f * Mathf.Abs(Mathf.Sin(k * 9f)) : 0f, d.t.localEulerAngles.y, 0f); if (d.peck < 0f) { d.peck = Random.Range(1.5f, 5f); d.t.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f); } else if (d.peck < 0.6f) d.t.position += Vector3.ProjectOnPlane(d.t.forward, Vector3.up) * 0.35f * dt; }
                if (!scare) return; up7 = 0f; if (AudioManager.I != null) { AudioManager.I.PlaySfx(Sfx.Bird, flockPos, 0.9f, 0.7f); AudioManager.I.PlaySfx(Sfx.Whiz, flockPos, 0.5f, 0.6f); } Vector3 away = to; away.y = 0f; away = away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward; foreach (Dove d in doves) d.v = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away * Random.Range(3f, 6f) + Vector3.up * Random.Range(3.5f, 6f); Vector3 fp = flockPos; for (int i = 0; i < 10; i++) Feel.Grain(fp + Random.insideUnitSphere * 1.6f + Vector3.up * 0.7f, Vector3.up * 0.7f + Random.insideUnitSphere, 0.09f, 2.4f, new Color(0.8f, 0.82f, 0.86f, 0.9f)); return;
            }
            up7 += dt; if (up7 > 9f) { Clear(); flockAt = Random.Range(45f, 100f); return; } foreach (Dove d in doves) { d.v += (d.v.normalized * 9f - d.v) * dt * 0.8f + Vector3.up * dt * 0.4f; d.t.position += d.v * dt; d.t.rotation = Quaternion.Slerp(d.t.rotation, Quaternion.LookRotation(d.v), dt * 7f); float a = Mathf.Sin(Time.time * 26f + d.ph) * 55f; d.l.localRotation = Quaternion.Euler(0f, 0f, a); d.r.localRotation = Quaternion.Euler(0f, 0f, -a); }
        }
        void Clear() { foreach (Dove d in doves) if (d.t != null) Destroy(d.t.gameObject); doves.Clear(); }
        /// <summary>Tests: a flock now.</summary>
        public string Qa() { flockAt = 0f; return "guvercin=" + doves.Count + " havada=" + up7.ToString("0.0") + " semsiye=" + held.Count + " atki=" + warm.Count + " iz=" + soft + " yanki=" + inTunnel + " cam=" + (glass != null && glass.activeSelf) + " on=" + flockPos; }

        // ------------------------------------------------------------------ pictures of the player
        float fanAt = 40f; static readonly string[] Lines = { "Nomi! Bir fotoğrafını çekebilir miyim?", "Aaa, bu Nomi değil mi?", "Dur dur, bunu hemen paylaşıyorum!", "Arabaya bak ya, çok güzel! Çekiyorum.", "Anne bak, Nomi!" };
        void Fans(float dt, bool open)
        {
            if ((fanAt -= dt) > 0f) return; fanAt = 4f; if (!open || G.Wanted > 0 || G.OnlineMode || StoryMode.InMission || FunModes.Giant || G.Npcs == null) return; Vehicle v = G.Player.CurrentVehicle; bool nice = v != null && v.SpeedKmh < 6f && v.def.cls == VehicleClass.Super; if (v != null ? !nice : !G.Player.StandingStill) return; Pedestrian best = null; float m = 14f * 14f; foreach (Pedestrian p in G.Npcs.pedestrians) { if (p == null || p.IsDead) continue; float d = (p.transform.position - Me).sqrMagnitude; if (d > 5f && d < m) { m = d; best = p; } } if (best == null || !best.FilmThat(Me)) return; fanAt = Random.Range(70f, 140f); Subtitles.Say("Yaya", v != null ? Lines[3] : Lines[new[] { 0, 1, 2, 4 }[Random.Range(0, 4)]], UITheme.Cyan, 4f); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Click, best.transform.position, 0.6f, 1.4f);
        }

        // ------------------------------------------------------------------ leaves and dust
        float leafAt; static readonly Color[] Leaf = { new Color(0.62f, 0.38f, 0.12f, 0.95f), new Color(0.72f, 0.5f, 0.15f, 0.95f), new Color(0.35f, 0.42f, 0.14f, 0.95f) };
        void Wind(float dt, bool open)
        {
            if (!open || GInput.Light) return; Vehicle v = G.Player.CurrentVehicle; bool dry = WeatherSystem.I == null || WeatherSystem.I.Wet < 0.3f && WinterFun.Snow < 0.2f; if (!dry || (leafAt -= dt) > 0f) return;
            if (v != null && v.air == null && v.SpeedKmh > 55f) { leafAt = 0.05f; Vector3 b = v.transform.position - v.transform.forward * v.def.length * 0.5f + v.transform.right * Random.Range(-0.9f, 0.9f) + Vector3.up * 0.15f; if (Random.value < 0.25f) Feel.Grain(b, v.transform.forward * 3f + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(1f, 2.4f), Random.Range(-1.5f, 1.5f)), Random.Range(0.06f, 0.11f), 1.8f, Leaf[Random.Range(0, 3)]); else Feel.Grain(b, Vector3.up * 0.5f + v.transform.forward * 1.5f, Random.Range(0.5f, 1.1f), 1.1f, new Color(0.6f, 0.56f, 0.5f, 0.10f)); return; }
            leafAt = 0.55f; Vector3 p = Me + new Vector3(Random.Range(-11f, 11f), 0.2f, Random.Range(-11f, 11f)); if (Physics.CheckSphere(p + Vector3.up * 0.5f, 0.3f, Solid, QueryTriggerInteraction.Ignore)) return; Feel.Grain(p, new Vector3(1.6f, Random.Range(0.1f, 0.7f), 0.7f), Random.Range(0.05f, 0.09f), 3.4f, Leaf[Random.Range(0, 3)]);
        }

        // ------------------------------------------------------------------ prints in the sand, wet shoes
        static bool soft; static float wet; float groundAt;
        /// <summary>The player leaves prints although there is no snow.</summary>
        public static bool Soft { get { return soft || wet > 0f; } }
        void Ground(float dt, bool open)
        {
            wet = G.Player.IsSwimming ? 14f : Mathf.Max(0f, wet - dt); if ((groundAt -= dt) > 0f) return; groundAt = 0.4f; soft = false; if (!open || G.InVehicle) return; RaycastHit h; if (!Physics.Raycast(Me + Vector3.up * 0.6f, Vector3.down, out h, 1.6f, Solid, QueryTriggerInteraction.Ignore)) return; string n = h.collider.name; if (n.Contains("Beach") || n.Contains("Sand") || n.Contains("Kum")) { soft = true; return; }
            MeshRenderer r = h.collider.GetComponent<MeshRenderer>(); Material[] all = r != null ? r.sharedMaterials : null; if (all == null || all.Length == 0) return; Material hit = all[0]; MeshCollider mc = h.collider as MeshCollider; if (all.Length > 1 && mc != null && mc.sharedMesh != null && mc.sharedMesh.isReadable && h.triangleIndex >= 0) { int t = h.triangleIndex * 3; for (int i = 0; i < mc.sharedMesh.subMeshCount && i < all.Length; i++) { UnityEngine.Rendering.SubMeshDescriptor d = mc.sharedMesh.GetSubMesh(i); if (t >= d.indexStart && t < d.indexStart + d.indexCount) { hit = all[i]; break; } } } soft = hit != null && (hit == MaterialLibrary.Sand || hit.name.StartsWith("Kum") && !hit.name.StartsWith("Kumas"));
        }

        // ------------------------------------------------------------------ echo under a roof of concrete
        AudioReverbZone zone; float echoAt; bool inTunnel;
        void Echo(float dt, bool open)
        {
            if (zone != null) zone.transform.position = Me; if ((echoAt -= dt) > 0f) return; echoAt = 0.6f; RaycastHit h; Vector3 p = Me + Vector3.up * 1.2f; bool roofed = open && Physics.Raycast(p, Vector3.up, out h, 14f, Solid, QueryTriggerInteraction.Ignore) && h.distance > 1.6f; int walls = 0; if (roofed) { Vector3 f = G.Player.transform.forward; f.y = 0f; f.Normalize(); for (int i = 0; i < 8; i++) if (Physics.Raycast(p, Quaternion.Euler(0f, i * 45f, 0f) * f, 14f, Solid, QueryTriggerInteraction.Ignore)) walls++; for (int s = -1; s <= 1; s += 2) if (!Physics.Raycast(p + f * 4f * s, Vector3.up, 16f, Solid, QueryTriggerInteraction.Ignore)) walls -= 2; } inTunnel = roofed && walls >= 3;
            if (inTunnel && zone == null) { zone = new GameObject("Yanki").AddComponent<AudioReverbZone>(); zone.transform.SetParent(transform, false); zone.minDistance = 40f; zone.maxDistance = 60f; zone.reverbPreset = AudioReverbPreset.ParkingLot; } if (zone != null && zone.enabled != inTunnel) zone.enabled = inTunnel;
        }

        // ------------------------------------------------------------------ rain on the windscreen, seen from the driver's seat
        const int GW = 192, GH = 96; GameObject glass; Texture2D gt; Color32[] gp; RectTransform[] blade; float dropAt, wipe; System.Random gr = new System.Random(4);
        void Glass(float dt)
        {
            Vehicle v = G.Player.CurrentVehicle; WeatherSystem w = WeatherSystem.I; float rain = w != null ? Mathf.Max(w.RainIntensity, WinterFun.Snow > 0.9f && w.Current == WeatherType.Snow ? 0.3f : 0f) : 0f; bool on = v != null && v.air == null && v.def.cls != VehicleClass.Bike && !SmallRides.Is(v.def.id) && CameraRig.Instance != null && CameraRig.Instance.FirstPerson && Outside && (rain > 0.12f || wipe > 0f) && !G.IsModalOpen && !(v.body != null && v.body.Astride);
            if (!on) { if (glass != null && glass.activeSelf) glass.SetActive(false); wipe = 0f; return; }
            if (glass == null)
            {
                Canvas c = UIFactory.CreateCanvas("OnCam", -20); c.transform.SetParent(transform, false); glass = c.gameObject; gt = new Texture2D(GW, GH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; gp = new Color32[GW * GH]; RawImage r = UIFactory.Raw(c.transform, "Damlalar", Color.white); r.texture = gt; r.raycastTarget = false; r.rectTransform.anchorMin = new Vector2(0f, 0.36f); r.rectTransform.anchorMax = Vector2.one; r.rectTransform.offsetMin = r.rectTransform.offsetMax = Vector2.zero;
                blade = new RectTransform[2]; for (int i = 0; i < 2; i++) { Image b = UIFactory.Img(c.transform, "Silecek", UIFactory.White, new Color(0.03f, 0.03f, 0.035f, 0.92f)); b.raycastTarget = false; RectTransform q = b.rectTransform; q.anchorMin = q.anchorMax = new Vector2(i == 0 ? 0.14f : 0.56f, 0.33f); q.pivot = new Vector2(0.5f, 0f); q.sizeDelta = new Vector2(8f, 430f); q.anchoredPosition = Vector2.zero; blade[i] = q; }
            }
            if (!glass.activeSelf) { glass.SetActive(true); for (int i = 0; i < gp.Length; i++) gp[i] = new Color32(228, 240, 255, 0); }
            wipe += dt * Mathf.Lerp(0.55f, 1.25f, rain); if (rain < 0.12f && Mathf.Repeat(wipe, 1f) > 0.96f) wipe = 0f; float s = Mathf.Repeat(wipe, 1f), a = s < 0.8f ? Mathf.Sin(s / 0.8f * Mathf.PI) : 0f, deg = Mathf.Lerp(86f, -6f, a); for (int i = 0; i < 2; i++) blade[i].localRotation = Quaternion.Euler(0f, 0f, -deg);
            if ((dropAt -= dt) > 0f) return; dropAt = 0.04f; int n = Mathf.RoundToInt(3 + rain * 16f); for (int k = 0; k < n; k++) { int x = gr.Next(1, GW - 1), y = gr.Next(1, GH - 1), i = y * GW + x; byte q = (byte)(150 + gr.Next(90)); gp[i].a = q; if (gr.Next(3) == 0) { gp[i + 1].a = (byte)(q * 0.7f); gp[i - GW].a = (byte)(q * 0.8f); } }
            for (int k = 0; k < 60; k++) { int x = gr.Next(GW), y = gr.Next(1, GH), i = y * GW + x; if (gp[i].a > 60) { gp[i - GW].a = gp[i].a; gp[i].a = (byte)(gp[i].a / 3); } }
            if (a > 0.01f)
            {
                // the arms sweep in canvas units: 1920 x 1080 on the picture from 0.36 to 1 of the height
                float aspect = (float)Screen.width / Mathf.Max(1, Screen.height), hh = 1080f, ww = hh * aspect; for (int b = 0; b < 2; b++) { Vector2 o = new Vector2((b == 0 ? 0.14f : 0.56f) * ww, 0.33f * hh); for (int y = 0; y < GH; y++) for (int x = 0; x < GW; x++) { int i = y * GW + x; if (gp[i].a == 0) continue; float px = (x + 0.5f) / GW * ww - o.x, py = (0.36f + (y + 0.5f) / GH * 0.64f) * hh - o.y; if (px * px + py * py > 450f * 450f) continue; float an = Mathf.Atan2(px, py) * Mathf.Rad2Deg; if (Mathf.Abs(an - deg) < 11f) gp[i].a = 0; } }
            }
            gt.SetPixels32(gp); gt.Apply(false);
        }
    }
}
