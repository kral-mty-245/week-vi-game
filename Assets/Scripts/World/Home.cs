using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// The player's home: a street-level apartment entrance, a lobby with a lift, a 5th-floor corridor with neighbours,
    /// and apartment no. 5 with a bed, kitchen table and wardrobe. A new game starts in that bed.
    /// </summary>
    public class HomeManager : MonoBehaviour
    {
        public static HomeManager I;
        public enum Space { None, Lobby, Corridor, Apartment }

        public Vector3 EntrancePos { get; private set; }
        private Vector3 exitOffset = new Vector3(0f, 0f, -1.8f);
        private float exitYaw = 180f;
        public Space Current { get; private set; }

        static readonly Vector3 LobbyBase = new Vector3(2400f, 0f, 3000f);
        public const float FloorY = 14f;   // the 5th floor really is above the lobby; the lift travels between them
        static readonly Vector3 CorridorBase = LobbyBase + new Vector3(14f, FloorY, 5f);
        static readonly Vector3 FlatBase = new Vector3(2400f, 0f, 3200f);

        private bool lobbyBuilt, corridorBuilt;
        private readonly Dictionary<int, FlatTv> tvs = new Dictionary<int, FlatTv>();
        private readonly HashSet<int> builtFlats = new HashSet<int>();
        /// <summary>The flat the player is in / goes to (story: 4 = "Daire 5"; online: the one NetSession assigned).</summary>
        private int flatIndex = 4;
        /// <summary>Each of the 8 doors has its own flat, side by side far from the city.
        /// Flat 5 is joined to the corridor; online the flats stay apart so that friends at home do not overlap.</summary>
        static Vector3 FlatBaseOf(int i) { return i == 4 && !Online ? CorridorBase + new Vector3(DoorX(4) - 4.5f, 0f, 3.5f) : FlatBase + new Vector3((i - 4) * 40f, 0f, 0f); }
        Vector3 CurBase { get { return FlatBaseOf(flatIndex); } }
        // 7.10: the same routines (bed, table, TV) play in the big homes: the frame lays the old flat's corner of the room over the new one
        Matrix4x4? frame;
        Vector3 At(float x, float y, float z) { return frame.HasValue ? frame.Value.MultiplyPoint3x4(new Vector3(x, y, z)) : CurBase + new Vector3(x, y, z); }
        Quaternion Turn(float yaw) { return (frame.HasValue ? frame.Value.rotation : Quaternion.identity) * Quaternion.Euler(0f, yaw, 0f); }
        public void SetFrame(Matrix4x4? m, int index) { frame = m; flatIndex = index; }
        public void AddTv(int i, FlatTv t) { tvs[i] = t; KeyValuePair<int, double> st; if (NetSession.Ensure().TvState.TryGetValue(i, out st)) t.Apply(st.Key, st.Value); }
        public void AddProps(int i, GameObject a, GameObject b) { breakfastProps[i] = new[] { a, b }; }
        public IEnumerator Dark(float to, float s) { return Fade(to, s); }
        public void UseTv(bool sit) { OpenTv(sit); }
        public void UseConsole() { if (WeeKPlay.I != null && WeeKPlay.I.On) WeeKPlay.I.PowerOff(); else PlayOn(); }
        public void UseBed() { if (!busy) StartCoroutine(SleepRoutine()); }
        public void UseWardrobe() { ChangeOutfit(); }
        public void UseTable(Action after) { if (!busy) StartCoroutine(TableRoutine(after)); }
        IEnumerator TableRoutine(Action after) { yield return BreakfastRoutine(false); if (after != null) after(); }
        /// <summary>Out of the big home in Los Angeles: in front of the door on the fifth floor.</summary>
        public void BackToCorridor() { if (!InteriorManager.I.Inside) InteriorManager.I.BeginExternal(EntrancePos, Interact); else InteriorManager.I.BeginExternal(EntrancePos, Interact); backFrom = 4; Place(Space.Corridor, false); }
        public void StreetNow() { Current = Space.None; OwnDoor(); GameManager.I.Player.Teleport(WorldGuard.SafeSpot(EntrancePos + exitOffset), exitYaw); }
        static bool Online { get { return GameManager.I != null && GameManager.I.OnlineMode && NetSession.I != null && NetSession.I.Status == NetSession.State.InSession; } }
        int OwnFlat { get { return Online && NetSession.I.MyFlat >= 0 ? NetSession.I.MyFlat : 4; } }
        // TV / sofa
        private bool tvMode, sitting;
        private GameObject tvBar;
        private readonly Dictionary<int, GameObject[]> breakfastProps = new Dictionary<int, GameObject[]>();
        private Transform root;
        private Image fade;
        private bool busy;
        private bool intro; public bool InIntro { get { return intro; } }
        private int outfit;
        private readonly List<InteriorNpc> neighbours = new List<InteriorNpc>();
        private float neighbourTimer = 3f;
        private GameObject plate, cup;
        private System.Random rng = new System.Random(77);

        void Awake()
        {
            I = this; BigHome.Ensure(); foreach (string q in Environment.GetCommandLineArgs()) if (q.StartsWith("-vcWp=")) StartCoroutine(QaPlay(q.Substring(6)));
            NetSession.Ensure().TvChanged += OnTvChanged;
        }

        void OnTvChanged(int flat)
        {
            FlatTv tv; KeyValuePair<int, double> st;
            if (tvs.TryGetValue(flat, out tv) && tv != null && NetSession.I.TvState.TryGetValue(flat, out st)) tv.Apply(st.Key, st.Value);
        }

        // ------------------------------------------------------------------ TV remote / sofa

        void OpenTv(bool sit)
        {
            PlayerController pl = GameManager.I.Player;
            if (pl == null) return;
            tvMode = true; sitting = sit;
            pl.SetScripted(true);
            
            if (sit)
            {
                pl.transform.SetPositionAndRotation(At(2.8f, 0.45f, 5.35f), Turn(0));
                pl.Avatar.anim.SetSeated(true);
            }
            CameraRig cam = CameraRig.Instance;
            if (cam != null) cam.SetCinematic(true);
            Transform ct = Camera.main.transform;
            Vector3 screen = At(2.8f, 1.15f, 9.65f);
            // standing: the camera moves close to the TV; on the sofa: a comfortable over-the-shoulder view
            // own body hidden while watching (it stood between the camera and the screen); seated eye height on the sofa
            pl.Avatar.SetVisible(false);
            ct.position = sit ? At(2.8f, 1.32f, 5.5f) : At(2.8f, 1.25f, 7.9f);
            ct.LookAt(screen);
            ShowTvBar();
        }

        /// <summary>The button on the console: the television comes on by itself.</summary>
        void PlayOn()
        {
            FlatTv tv; if (!tvs.TryGetValue(flatIndex, out tv) || tv == null) return;
            if (NetSession.I != null && tv.Channel >= 0) NetSession.I.SetTv(flatIndex, -1);
            WeeKPlay.Ensure().PowerOn(tv, flatIndex);
            GameManager.I.Notify("WeeK Play 5 açıldı. Kanepeye otur ve oyna.", UITheme.Cyan);
        }
        /// <summary>7.11: home, console on, down on the sofa (KABUL ET on a WeeK Play 5 invitation). Null = on the way.</summary>
        public string GoPlay()
        {
            if (busy) return "Şu an eve gidilemiyor."; bool here = BigHome.In || Current == Space.Apartment; if (!here) { string no = BigHome.Visit(); if (no != null) return no; } StartCoroutine(PlayLater(here ? 0f : 1.6f)); return null;
        }
        IEnumerator PlayLater(float t)
        {
            yield return new WaitForSecondsRealtime(t); for (float w = 0f; w < 4f && !tvs.ContainsKey(flatIndex); w += Time.unscaledDeltaTime) yield return null; if (!BigHome.In && Current != Space.Apartment) yield break; if (WeeKPlay.I == null || !WeeKPlay.I.On || WeeKPlay.I.Flat != flatIndex) PlayOn(); yield return new WaitForSecondsRealtime(0.4f); SitPlay();
        }
        /// <summary>Down on the sofa with the controller: the same seat as watching TV, a little closer.</summary>
        public void SitPlay()
        {
            PlayerController pl = GameManager.I.Player; if (pl == null || WeeKPlay.I == null || !WeeKPlay.I.On) return;
             pl.SetScripted(true); pl.transform.SetPositionAndRotation(At(2.8f, 0.45f, 5.35f), Turn(0f)); pl.Avatar.anim.SetSeated(true); pl.Avatar.SetVisible(false);
            CameraRig cam = CameraRig.Instance; if (cam != null) cam.SetCinematic(true);
            Transform ct = Camera.main.transform; ct.position = At(2.8f, 1.22f, 7.8f); ct.LookAt(At(2.8f, 1.15f, 9.65f)); float fov = Camera.main.fieldOfView; Camera.main.fieldOfView = 46f;
            WeeKPlay.I.Sit(() =>
            {
                if (Camera.main != null) Camera.main.fieldOfView = fov; pl.Avatar.SetVisible(true); pl.Avatar.anim.SetSeated(false); pl.transform.position = At(2.8f, 0.1f, 6.3f); pl.SetScripted(false);
                if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); cam.SnapBehind(); }
            });
        }
        /// <summary>QA: -vcWp=&lt;folder&gt;;home;shop;turbo:1@8;... one picture of each (name@seconds, "!" = full screen) and quit.</summary>
        IEnumerator QaPlay(string what)
        {
            while (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) yield return null; yield return new WaitForSecondsRealtime(4f); StartOnline(4); yield return new WaitForSecondsRealtime(4f); string[] q = what.Split(';'); PlayOn(); float end = Time.realtimeSinceStartup + 2.2f; while (Time.realtimeSinceStartup < end) yield return null; ScreenCapture.CaptureScreenshot(q[0] + "/00_boot.png"); yield return null; SitPlay();
            for (int i = 1; i < q.Length; i++)
            {
                string n = q[i].TrimEnd('!'); bool f = n != q[i]; float w = 3f; int at = n.IndexOf('@'); if (at > 0) { w = float.Parse(n.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture); n = n.Substring(0, at); }
                WeeKPlay.I.Save.full = f; WeeKPlay.I.QaFull(); WeeKPlay.I.QaOpen(n); float t0 = Time.realtimeSinceStartup; int fr = 0; while (Time.realtimeSinceStartup - t0 < w) { fr++; yield return null; }
                Debug.Log("[QA] wp " + n + " fps " + (fr / w).ToString("0")); ScreenCapture.CaptureScreenshot(q[0] + "/" + i.ToString("00") + "_" + n.Replace(':', '_') + ".png"); yield return null; yield return null;
            }
            Application.Quit();
        }

        public void QaTvKanal(int c) { if (c < 0) CloseTv(); else NetSession.Ensure().SetTv(flatIndex, c); }
        void CloseTv()
        {
            if (!tvMode) return;
            tvMode = false;
            PlayerController pl = GameManager.I.Player;
            if (tvBar != null) tvBar.SetActive(false);
            if (GameManager.I != null && GameManager.I.ChoiceOpen) GameManager.I.CloseModal();
            if (pl != null)
            {
                pl.Avatar.SetVisible(true);
                if (sitting) { pl.Avatar.anim.SetSeated(false); pl.transform.position = At(2.8f, 0.1f, 6.3f); }
                pl.SetScripted(false);
            }
            sitting = false;
            CameraRig cam = CameraRig.Instance;
            if (cam != null) { cam.SetCinematic(false); if (pl != null) { cam.SetTarget(pl.transform, false); cam.SnapBehind(); } }
        }

        void ShowTvBar()
        {
            if (tvBar == null)
            {
                Transform canvas = GameManager.I.UI.ModalCanvas.transform;
                RectTransform bar = UIFactory.Panel(canvas, "TvRemote", new Color(0.02f, 0.03f, 0.05f, 0.92f), 14f);
                bar.anchorMin = new Vector2(0.5f, 0f); bar.anchorMax = new Vector2(0.5f, 0f); bar.pivot = new Vector2(0.5f, 0f);
                bar.sizeDelta = new Vector2(1500f, 120f); bar.anchoredPosition = new Vector2(0f, 24f);
                HorizontalLayoutGroup h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.padding = new RectOffset(18, 18, 18, 18); h.spacing = 12;
                h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
                for (int c = 0; c < FlatTv.ChannelNames.Length; c++)
                {
                    int ch = c;
                    UIFactory.Button(bar, "Ch" + c, (c + 1) + ". " + FlatTv.ChannelNames[c], () => NetSession.Ensure().SetTv(flatIndex, ch), UITheme.Cyan, 21);
                }
                UIFactory.Button(bar, "Off", "TV KAPAT", () => NetSession.Ensure().SetTv(flatIndex, -1), UITheme.Bad, 21);
                UIFactory.Button(bar, "Exit", "ÇIK", CloseTv, UITheme.Muted, 21);
                tvBar = bar.gameObject;
            }
            tvBar.SetActive(true);
            // a choice "modal": frees the cursor / touch, ESC (or GERİ) leaves the TV
            GameManager.I.OpenModal("choice");
            InteriorManager.I.ExtraClose = CloseTv;
        }

        // ------------------------------------------------------------------ helpers

        GameObject B(Vector3 baseP, string name, Vector3 local, Vector3 size, Material m, bool collider = false)
        {
            return MeshFactory.Box(root, name, baseP + local, size, m, collider);
        }

        GameObject Prim(Vector3 baseP, PrimitiveType t, Vector3 local, Vector3 scale, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(root, false);
            go.transform.position = baseP + local;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        void AddLamp(Vector3 pos, float range, float intensity, Color c)
        {
            GameObject g = new GameObject("HomeLight");
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
        }

        /// <summary>A rectangular room: floor, ceiling, four walls (front wall has a door gap at doorX).</summary>
        void Room(Vector3 b, float x0, float x1, float z0, float z1, float h, Material wall, Material floor, Material ceil, float doorX, float doorW, float backGap = 0f, float backGapW = 0f, float backGapH = 0f, bool open = false)
        {
            float w = x1 - x0, d = z1 - z0, cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
            B(b, "Floor", new Vector3(cx, -0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), floor, true);
            B(b, "Ceiling", new Vector3(cx, h + 0.1f, cz), new Vector3(w + 1f, 0.2f, d + 1f), ceil, true);
            if (backGapW <= 0f) B(b, "WallBack", new Vector3(cx, h / 2f, z1 + 0.15f), new Vector3(w + 0.6f, h, 0.3f), wall, true);
            else BackWall(b, x0 - 0.3f, x1 + 0.3f, z1, h, wall, backGap, backGapW, backGapH);
            B(b, "WallL", new Vector3(x0 - 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            B(b, "WallR", new Vector3(x1 + 0.15f, h / 2f, cz), new Vector3(0.3f, h, d), wall, true);
            float lw = (doorX - doorW / 2f) - x0, rw = x1 - (doorX + doorW / 2f);
            B(b, "WallFrontL", new Vector3(x0 + lw / 2f, h / 2f, z0 - 0.15f), new Vector3(lw, h, 0.3f), wall, true);
            B(b, "WallFrontR", new Vector3(x1 - rw / 2f, h / 2f, z0 - 0.15f), new Vector3(rw, h, 0.3f), wall, true);
            B(b, "DoorHeader", new Vector3(doorX, h - 0.45f, z0 - 0.15f), new Vector3(doorW, 0.9f, 0.3f), wall);
            if (open) return;
            B(b, "DoorStop", new Vector3(doorX, 1.5f, z0 - 0.4f), new Vector3(doorW, 3f, 0.2f), wall, true).GetComponent<MeshRenderer>().enabled = false;
            MeshFactory.ExitDoor(root, b + new Vector3(doorX, 0f, z0 - 0.2f), doorW, h - 0.9f);
        }

        void BackWall(Vector3 b, float x0, float x1, float z1, float h, Material wall, float gx, float gw, float gh)
        {
            float l = gx - gw / 2f, r = gx + gw / 2f;
            if (b == CorridorBase)
            {
                // the same wall also has the lift's opening near its left end
                BackWall(b + Vector3.up * 0.0001f, x0, l, z1, h, wall, -14f, HomeLift.DoorW, HomeLift.DoorH);
                B(b, "WallBack", new Vector3((r + x1) / 2f, h / 2f, z1 + 0.15f), new Vector3(x1 - r, h, 0.3f), wall, true);
                B(b, "WallBackTop", new Vector3(gx, (gh + h) / 2f, z1 + 0.15f), new Vector3(gw, h - gh, 0.3f), wall, true);
                return;
            }
            B(b, "WallBack", new Vector3((x0 + l) / 2f, h / 2f, z1 + 0.15f), new Vector3(l - x0, h, 0.3f), wall, true);
            B(b, "WallBack", new Vector3((r + x1) / 2f, h / 2f, z1 + 0.15f), new Vector3(x1 - r, h, 0.3f), wall, true);
            B(b, "WallBackTop", new Vector3(gx, (gh + h) / 2f, z1 + 0.15f), new Vector3(gw, h - gh, 0.3f), wall, true);
        }

        void Batch()
        {
            List<GameObject> list = new List<GameObject>();
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                MeshFilter mf = rs[i].GetComponent<MeshFilter>();
                if (rs[i].sharedMaterial == null || mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || rs[i].GetComponent<TextMesh>() != null) continue;
                if (rs[i].transform.parent != root) continue;
                list.Add(rs[i].gameObject);
            }
            try { if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), root.gameObject); } catch (Exception) { }
        }

        Transform NewRoot(string n) { Transform t = new GameObject(n).transform; t.SetParent(transform, false); return t; }

        void EnsureRoot()
        {
            if (root != null) return;
            root = new GameObject("HomeInteriors").transform;
            root.SetParent(transform, false);
        }

        // ------------------------------------------------------------------ exterior entrance (street level)

        public void BuildExterior()
        {
            EnsureRoot();
            if (EntrancePos != Vector3.zero) return;
            root = NewRoot("HomeExterior");
            // the city now builds a full-size apartment block; its door is the entrance
            Vector3 ds; float dy;
            if (ShopPortals.I != null && ShopPortals.I.HomeDoor(out ds, out dy)) { EntrancePos = ds; exitOffset = Vector3.zero; exitYaw = dy; return; }
            if (CityGenerator.I != null && CityGenerator.I.ApartmentBuilt)
            {
                EntrancePos = CityGenerator.I.ApartmentEntrance;
                exitOffset = new Vector3(0f, 0f, 1.6f);
                exitYaw = 0f;
                return;
            }
            EntrancePos = new Vector3(11f, 0.24f, 7.9f);
            Vector3 p = new Vector3(11f, 0.18f, 9.6f);
            Material wall = MaterialLibrary.Cloth(new Color(0.88f, 0.84f, 0.76f));
            Material trim = MaterialLibrary.Cloth(new Color(0.12f, 0.3f, 0.45f));
            Material glass = MaterialLibrary.Glass("HomeDoor", new Color(0.4f, 0.75f, 1f, 0.5f), 0.9f);
            MeshFactory.Box(root, "AptBackWall", p + new Vector3(0, 2.6f, 0.9f), new Vector3(5.6f, 5.2f, 0.4f), wall, true);
            MeshFactory.Box(root, "AptPillarL", p + new Vector3(-2.5f, 1.7f, 0.1f), new Vector3(0.6f, 3.4f, 1.8f), wall, true);
            MeshFactory.Box(root, "AptPillarR", p + new Vector3(2.5f, 1.7f, 0.1f), new Vector3(0.6f, 3.4f, 1.8f), wall, true);
            MeshFactory.Box(root, "AptCanopy", p + new Vector3(0, 3.5f, 0.1f), new Vector3(5.6f, 0.3f, 2.2f), trim);
            MeshFactory.Box(root, "AptDoor", p + new Vector3(0, 1.4f, 0.6f), new Vector3(1.8f, 2.7f, 0.08f), glass);
            MeshFactory.Box(root, "AptDoorFrame", p + new Vector3(0, 2.8f, 0.6f), new Vector3(2.0f, 0.15f, 0.12f), trim);
            MeshFactory.Box(root, "AptSteps", p + new Vector3(0, 0.06f, -0.7f), new Vector3(3.2f, 0.12f, 1.0f), MaterialLibrary.Concrete);
            for (int f = 0; f < 4; f++)   // upper floors with lit windows
                for (int w = -2; w <= 2; w += 2)
                    MeshFactory.Box(root, "AptWindow", p + new Vector3(w * 1.0f, 4.6f + f * 1.6f, 0.68f), new Vector3(0.9f, 1.0f, 0.06f), MaterialLibrary.Neon(new Color(1f, 0.85f, 0.5f), "aptwindow"));
            MeshFactory.Box(root, "AptUpper", p + new Vector3(0, 8.4f, 0.9f), new Vector3(5.6f, 8.4f, 0.4f), wall);
            MeshFactory.NeonSign(root, "AptSign", "SAHİL APARTMANI", new Color(0.3f, 0.85f, 1f), p + new Vector3(0, 3.2f, -0.05f), 4.4f, 0.6f);
            MeshFactory.NeonSign(root, "AptNo", "5. KAT · DAİRE 5", new Color(1f, 0.7f, 0.25f), p + new Vector3(2.9f, 1.6f, -0.9f), 1.8f, 0.4f, 0f);
            Batch();
        }

        // a second front door for the same flat (Ortaköy map); whichever door the player used is where they come out
        Vector3 viceEntrance, viceExitOffset, altEntrance, altExitOffset;
        float viceExitYaw, altExitYaw;
        bool viceSaved;

        public void SetAltEntrance(Vector3 door, Vector3 outward)
        {
            altEntrance = door;
            altExitOffset = outward.normalized * 1.8f;
            altExitYaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
        }

        static bool Near(Vector3 a, Vector3 b) { return b != Vector3.zero && Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z)) < 2.6f; }

        public bool NearEntrance(Vector3 pos)
        {
            if (ShopPortals.HomeLive) return false;   // the door is open: just walk in
            if (!viceSaved && EntrancePos != Vector3.zero && EntrancePos != altEntrance) { viceEntrance = EntrancePos; viceExitOffset = exitOffset; viceExitYaw = exitYaw; viceSaved = true; }
            if (Near(pos, altEntrance)) { EntrancePos = altEntrance; exitOffset = altExitOffset; exitYaw = altExitYaw; return true; }
            if (viceSaved && Near(pos, viceEntrance)) { EntrancePos = viceEntrance; exitOffset = viceExitOffset; exitYaw = viceExitYaw; return true; }
            return Near(pos, EntrancePos);
        }

        // ------------------------------------------------------------------ transitions

        void EnsureFade()
        {
            if (fade != null) return;
            RectTransform r = UIFactory.Full(GameManager.I.UI.ScreenCanvas.transform, "HomeFade");
            fade = r.gameObject.AddComponent<Image>();
            fade.color = new Color(0, 0, 0, 0);
            fade.raycastTarget = false;
        }

        IEnumerator Fade(float to, float seconds)
        {
            EnsureFade();
            float from = fade.color.a, t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / seconds)); yield return null; }
            fade.color = new Color(0, 0, 0, to);
        }

        /// <summary>The player is in the building whose rooms are physically joined (lobby, lift, corridor, flat 5).</summary>
        public bool Connected { get { return Current != Space.None && !(Current == Space.Apartment && (Online || flatIndex != 4)); } }

        void BuildAll()
        {
            EnsureRoot();
            if (flatsOnline != Online) { builtFlats.Clear(); flatsOnline = Online; }
            if (!lobbyBuilt) BuildLobby();
            if (!corridorBuilt) BuildCorridor();
            if (!Online && !builtFlats.Contains(4)) BuildFlat(4);
            if (lift == null) { lift = new GameObject("HomeLift").AddComponent<HomeLift>(); lift.transform.SetParent(transform, false); lift.Build(LobbyBase + new Vector3(0f, 0f, 8.3f), FloorY); BuildFlatDoor(); }
        }
        bool flatsOnline;
        HomeLift lift;
        public HomeLift Lift { get { return lift; } }
        Transform flatHinge; Collider flatLeaf; float flatOpen;

        public bool PreparePortal(out Vector3 b, out float w) { BuildAll(); b = LobbyBase; w = 11.6f; return true; }

        public void EnterByDoor()
        {
            BuildAll();
            if (!Online) flatIndex = 4;
            Current = Space.Lobby;
            InteriorManager.I.BeginExternal(EntrancePos, Interact);
            GameManager.I.Notify("Sahil Apartmanı", UITheme.Cyan);
        }

        public void LeaveByDoor()
        {
            Current = Space.None;
            InteriorManager.I.EndExternal();
            OwnDoor();
            if (!ShopPortals.Crossing) GameManager.I.Player.Teleport(WorldGuard.SafeSpot(EntrancePos + exitOffset), exitYaw);
        }

        /// <summary>Flat 5's own door: swings into the flat when you come up to it.</summary>
        void BuildFlatDoor()
        {
            flatHinge = new GameObject("FlatDoorHinge").transform;
            flatHinge.SetParent(transform, false);
            flatHinge.position = CorridorBase + new Vector3(DoorX(4) - 0.68f, 0f, 3.25f);
            Material dm = MaterialLibrary.Cloth(new Color(0.2f, 0.5f, 0.85f));
            GameObject leaf = MeshFactory.Box(flatHinge, "FlatDoorLeaf", new Vector3(0.68f, 1.09f, 0f), new Vector3(1.34f, 2.16f, 0.07f), dm, true);
            flatLeaf = leaf.GetComponent<Collider>();
            foreach (float z in new[] { -0.07f, 0.07f }) MeshFactory.Box(flatHinge, "Knob", new Vector3(1.22f, 1.05f, z), new Vector3(0.14f, 0.05f, 0.06f), MaterialLibrary.Metal);
            for (int i = 0; i < 2; i++) MeshFactory.Box(flatHinge, "Panel", new Vector3(0.68f, 0.6f + i * 0.95f, -0.04f), new Vector3(0.95f, 0.75f, 0.02f), MaterialLibrary.Cloth(new Color(0.16f, 0.42f, 0.74f)));
        }

        void UpdateConnected()
        {
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            if (pl == null || lift == null || !Connected) return;
            Vector3 p = pl.transform.position, c = p - CorridorBase;
            if (!busy && !intro) Current = c.y < -4f ? Space.Lobby : !Online && c.z > 3.4f && Mathf.Abs(c.x - DoorX(4)) < 12f ? Space.Apartment : Space.Corridor;
            // Ortaköy: the house door there has no see-through doorway, walking up to the glass takes you out
            if (OrtakoyMap.GameMode && !busy && !intro && Current == Space.Lobby) { Vector3 ld = p - LobbyBase; if (Mathf.Abs(ld.x) < 1.6f && ld.z < 0.8f && ld.y < 3f) { LeaveToStreet(); return; } }
            if (flatHinge == null || Online) return;
            bool want = !BigHome.Can(0) && Mathf.Abs(c.y) < 2f && Mathf.Abs(c.x - DoorX(4)) < 1.5f && Mathf.Abs(c.z - 3.2f) < 1.7f;
            if (want && flatOpen <= 0.01f && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.5f);
            flatOpen = Mathf.MoveTowards(flatOpen, want ? 1f : 0f, Time.deltaTime * 2.6f);
            flatHinge.localRotation = Quaternion.Euler(0f, -Mathf.SmoothStep(0f, 100f, flatOpen), 0f);
            flatLeaf.enabled = flatOpen < 0.25f;
        }

        int backFrom = -1;

        // ------------------------------------------------------------------ 6.0: the story uses these rooms as its stage
        /// <summary>World point of a local spot; flat 4 = Kaan's (Daire 5), 5 = NOMI's (Daire 6), -1 = the corridor.</summary>
        public Vector3 StoryPoint(int flat, Vector3 local) { BuildAll(); return (flat < 0 ? CorridorBase : FlatBaseOf(flat)) + local; }
        public static float StoryDoorX(int i) { return DoorX(i); }
        public Vector3 AltEntrance { get { return altEntrance; } }
        /// <summary>The game treats the player as being at home (flat or corridor) without walking in.</summary>
        public void StoryEnter(int flat)
        {
            BuildAll();
            flatIndex = flat < 0 ? 4 : flat;
            if (!builtFlats.Contains(flatIndex)) BuildFlat(flatIndex);
            if (EntrancePos == Vector3.zero) NearEntrance(Vector3.zero);
            if (OrtakoyMap.GameMode && altEntrance != Vector3.zero) NearEntrance(altEntrance);
            if (!InteriorManager.I.Inside) InteriorManager.I.BeginExternal(EntrancePos, Interact);
            Current = flat < 0 ? Space.Corridor : Space.Apartment;
        }
        /// <summary>Street level in front of the building (the side away from the wall).</summary>
        public void StoryDoor(out Vector3 pos, out float yaw)
        {
            NearEntrance(OrtakoyMap.GameMode && altEntrance != Vector3.zero ? altEntrance : EntrancePos);
            if (!OrtakoyMap.GameMode && viceSaved) { EntrancePos = viceEntrance; exitOffset = viceExitOffset; exitYaw = viceExitYaw; }
            pos = WorldGuard.SafeSpot(EntrancePos + exitOffset); yaw = exitYaw;
        }
        public void StoryExit()
        {
            Current = Space.None;
            if (InteriorManager.I.Inside) InteriorManager.I.EndExternal();
        }

        public void EnterLobby() { if (BigHome.Can(1) && OrtakoyMap.GameMode && CityPlus.I != null) { BigHome.ByStoryDoor(altEntrance, altExitYaw); return; } if (!busy) StartCoroutine(GoRoutine(Space.Lobby, true)); }

        IEnumerator GoRoutine(Space target, bool fromStreet)
        {
            busy = true;
            yield return Fade(1f, 0.3f);
            Place(target, fromStreet);
            yield return Fade(0f, 0.35f);
            busy = false;
        }

        void Place(Space s, bool fromStreet)
        {
            PlayerController pl = GameManager.I.Player;
            if (pl == null) return;
            BuildAll();
            Current = s;
            if (s == Space.Lobby)
            {
                if (fromStreet) InteriorManager.I.BeginExternal(EntrancePos, Interact);
                pl.Teleport(LobbyBase + new Vector3(0f, 0.1f, 2.0f), 0f);
                if (fromStreet) GameManager.I.Notify("Sahil Apartmanı", UITheme.Cyan);
            }
            else if (s == Space.Corridor)
            {
                pl.Teleport(CorridorBase + (backFrom >= 0 ? new Vector3(DoorX(backFrom), 0.1f, 2f) : new Vector3(-11.5f, 0.1f, 1.5f)), backFrom >= 0 ? 180f : 90f);
                if (!Online) flatIndex = 4;
                if (backFrom >= 0) { backFrom = -1; return; }
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.5f, 0.7f);
                GameManager.I.Notify("5. kat", UITheme.Muted);
            }
            else if (s == Space.Apartment)
            {
                if (!builtFlats.Contains(flatIndex)) BuildFlat(flatIndex);
                pl.Teleport(CurBase + new Vector3(4.5f, 0.1f, 1.6f), 0f);
            }
        }

        void LeaveToStreet()
        {
            StartCoroutine(LeaveRoutine());
        }

        /// <summary>You come out in the city you are in: the house has a door in Los Angeles and one in Ortaköy.</summary>
        void OwnDoor()
        {
            if (OrtakoyMap.GameMode) { if (altEntrance != Vector3.zero) { EntrancePos = altEntrance; exitOffset = altExitOffset; exitYaw = altExitYaw; } }
            else if (viceSaved && EntrancePos == altEntrance) { EntrancePos = viceEntrance; exitOffset = viceExitOffset; exitYaw = viceExitYaw; }
        }

        IEnumerator LeaveRoutine()
        {
            busy = true;
            yield return Fade(1f, 0.3f);
            Current = Space.None;
            InteriorManager.I.EndExternal();
            OwnDoor();
            GameManager.I.Player.Teleport(WorldGuard.SafeSpot(EntrancePos + exitOffset), exitYaw);
            yield return Fade(0f, 0.35f);
            busy = false;
        }

        // ------------------------------------------------------------------ interaction

        public string Interact(bool can, Vector3 pos)
        {
            if (busy || intro || !can) return "";
            bool e = GInput.GetKeyDown(KeyCode.E);
            if (Current == Space.Lobby)
            {
                Vector3 l = pos - LobbyBase;
                if (l.z < 3.2f && Mathf.Abs(l.x) < 3f) { if (e) { LeaveToStreet(); return ""; } return "[E]  Dışarı çık"; }
                { string lp = lift != null ? lift.Prompt(pos, e) : null; if (lp != null) return lp; }
                if (l.x < -3.5f && Mathf.Abs(l.z - 4f) < 3.5f) { if (e) GameManager.I.Notify("Posta kutun: boş. (Daire 5)", UITheme.Muted); return "[E]  Posta kutuları"; }
            }
            else if (Current == Space.Corridor)
            {
                Vector3 l = pos - CorridorBase;
                { string lp = lift != null ? lift.Prompt(pos, e) : null; if (lp != null) return lp; }
                for (int i = 0; i < 8; i++)
                {
                    float dx = DoorX(i);
                    if (Mathf.Abs(l.x - dx) < 1.4f)
                    {
                        int door = i;
                        if (i == OwnFlat)
                        {
                            if (!Online && BigHome.Can(0)) { if (e) { Sound5(); Current = Space.None; BigHome.Up(); return ""; } return "[E]  Daire 5  ·  evine gir"; }
                            if (Online && BigHome.Can(0)) { if (e) { Sound5(); Current = Space.None; BigHome.Up(); return ""; } return "[E]  Daire " + (i + 1) + "  ·  evine gir"; }
                            if (!Online) return "Daire 5  ·  senin evin";
                            if (e) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); GameManager.I.Notify("Anahtarınla kapıyı açtın.", UITheme.Good); flatIndex = door; StartCoroutine(GoRoutine(Space.Apartment, false)); return ""; }
                            return "[E]  Daire " + (i + 1) + "  ·  evine gir";
                        }
                        if (Online)
                        {
                            // online: the flats of the other players are open for friends; the rest are empty
                            ulong? owner = NetSession.I.OwnerOfFlat(i);
                            if (owner.HasValue)
                            {
                                string who = NetSession.I.NameOf(owner.Value);
                                if (e) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); GameManager.I.Notify(who + " adlı oyuncunun evine girdin.", UITheme.Good); flatIndex = door; StartCoroutine(GoRoutine(Space.Apartment, false)); return ""; }
                                return "[E]  Daire " + (i + 1) + "  ·  " + who + "  ·  içeri gir";
                            }
                            if (e) GameManager.I.Notify("Daire " + (i + 1) + " boş.", UITheme.Muted);
                            return "Daire " + (i + 1) + "  ·  boş";
                        }
                        if (i == 5 && StoryMode.On)
                        {
                            if (!StoryMode.Nomi6) return "Daire 6  ·  boş, satılık";
                            if (e) { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); flatIndex = 5; StartCoroutine(GoRoutine(Space.Apartment, false)); return ""; }
                            return "[E]  Daire 6  ·  NOMI'nin evi";
                        }
                        if (e) Knock(i);
                        return "[E]  Daire " + (i + 1) + "  ·  " + NeighbourName(i) + "  (kapıyı çal)";
                    }
                }
            }
            else if (Current == Space.Apartment)
            {
                Vector3 l = pos - CurBase;
                if ((Online || flatIndex != 4) && l.z < 3f && Mathf.Abs(l.x - 4.5f) < 2f) { if (e) { if (!Online) backFrom = flatIndex; StartCoroutine(GoRoutine(Space.Corridor, false)); return ""; } return "[E]  Dairenin kapısı  ·  koridor"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(-4.6f, 6.2f)) < 1.2f) { if (e) WeeKOS.Ensure().Open(flatIndex); return "[E]  Bilgisayar  ·  WeeKOS"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(-4.2f, 7.4f)) < 3.0f) { if (e) StartCoroutine(SleepRoutine()); return "[E]  Yatak  ·  dinlen (sabaha kadar)"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(-1.5f, 3.9f)) < 2.2f) { if (e) StartCoroutine(BreakfastRoutine(false)); return "[E]  Mutfak masası  ·  yemek ye"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(5.0f, 2.2f)) < 2.2f) { if (e) ChangeOutfit(); return "[E]  Gardırop  ·  kıyafet değiştir"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(1.85f, 8.9f)) < 0.95f) { if (e) { if (WeeKPlay.I != null && WeeKPlay.I.On) WeeKPlay.I.PowerOff(); else PlayOn(); } return WeeKPlay.I != null && WeeKPlay.I.On ? "[E]  WeeK Play 5  ·  kapat" : "[E]  WeeK Play 5  ·  aç"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(2.8f, 8.9f)) < 1.9f) { if (e) OpenTv(false); return "[E]  Televizyon"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(2.8f, 5.6f)) < 1.7f && WeeKPlay.I != null && WeeKPlay.I.On) { if (e) SitPlay(); return "[E]  Kanepeye otur  ·  WeeK Play 5 oyna"; }
                if (Vector2.Distance(new Vector2(l.x, l.z), new Vector2(2.8f, 5.6f)) < 1.7f) { if (e) OpenTv(true); return "[E]  Kanepe  ·  otur, TV izle"; }
            }
            return "";
        }

        static void Sound5() { if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.6f); }
        static float DoorX(int i) { return -10.5f + 3f * i; }
        static readonly string[] Names = { "Bayan Ayşe", "Bay Selim", "Aile Demir", "Marco", "—", "Dr. Kaya", "Bay Mehmet", "Boş daire" };
        string NeighbourName(int i) { return Names[i]; }

        void Knock(int i)
        {
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.35f, 1.6f);
            string[] lines = { "Kim o?", "Şu an müsait değilim!", "Televizyon sesinden duyamıyorum!", "Sonra gel evlat.", "Hoş geldin komşu!" };
            if (i == 7) GameManager.I.Notify("Kimse açmadı. Daire boş görünüyor.", UITheme.Muted);
            else GameManager.I.Notify(Names[i] + ": " + lines[rng.Next(lines.Length)], UITheme.Amber);
        }

        void Update()
        {
            if (tvMode && (GameManager.I == null || !GameManager.I.ChoiceOpen)) CloseTv();
            UpdateConnected();
            if (Current != Space.Corridor) return;
            if (Online) { for (int i = 0; i < neighbours.Count; i++) if (neighbours[i] != null && neighbours[i].gameObject.activeSelf) neighbours[i].gameObject.SetActive(false); return; }
            neighbourTimer -= Time.deltaTime;
            if (neighbourTimer <= 0f)
            {
                neighbourTimer = UnityEngine.Random.Range(4f, 9f);
                for (int i = 0; i < neighbours.Count; i++)
                    if (neighbours[i] != null && UnityEngine.Random.value < 0.6f) neighbours[i].Gesture(UnityEngine.Random.value < 0.5f ? CharacterAnimator.Gesture.Talk : CharacterAnimator.Gesture.Wave, 2.4f);
            }
        }

        // ------------------------------------------------------------------ bed, breakfast, wardrobe

        IEnumerator SleepRoutine()
        {
            busy = true;
            yield return Fade(1f, 0.8f);
            if (GameManager.I.DayNight != null) { if (GameManager.I.DayNight.TimeOfDay > 7.2f) GameManager.I.Day++; GameManager.I.DayNight.SetTime(7.2f); }
            GameManager.I.Health = 100;
            GameManager.I.HealPlayer(100);
            yield return new WaitForSecondsRealtime(0.6f);
            if (!GameManager.I.OnlineMode)
            {
                GameManager.I.SaveGame(true);   // 7.11: one save for the story, one for the sandbox: sleeping writes it
            }
            yield return Fade(0f, 0.8f);
            GameManager.I.Notify("Güne dinlenmiş başladın.", UITheme.Good);
            busy = false;
        }

        IEnumerator BreakfastRoutine(bool inIntro)
        {
            PlayerController pl = GameManager.I.Player;
            if (!inIntro) busy = true;
            pl.SetScripted(true);
            Vector3 table = At(-1.5f, 0f, 4.3f);
            Vector3 from = pl.transform.position;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime * 1.4f)
            {
                pl.transform.position = Vector3.Lerp(from, table + Vector3.up * 0.1f, t);
                pl.transform.rotation = Quaternion.Slerp(pl.transform.rotation, Turn(180f), t);
                pl.Avatar.anim.SetMove(2.2f, true);
                yield return null;
            }
            pl.transform.rotation = Turn(180f);
            pl.Avatar.anim.SetMove(0f, true);
            SetBreakfastProps(true);
            GameManager.I.Notify("Kahvaltı yapıyorsun...", UITheme.Amber);
            for (int i = 0; i < 4; i++)
            {
                pl.Avatar.anim.PlayGesture(i % 2 == 0 ? CharacterAnimator.Gesture.Drink : CharacterAnimator.Gesture.Point, 0.9f);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pickup, 0.3f, UnityEngine.Random.Range(0.6f, 0.9f));
                yield return new WaitForSecondsRealtime(1.1f);
            }
            GameManager.I.HealPlayer(30);
            GameManager.I.Notify("Karnın doydu: +30 can", UITheme.Good);
            SetBreakfastProps(false);
            pl.SetScripted(false);
            if (!inIntro) busy = false;
        }

        void SetBreakfastProps(bool on)
        {
            // each flat has its own table: use the props of the flat the player is in
            GameObject[] pr;
            if (breakfastProps.TryGetValue(flatIndex, out pr)) { plate = pr[0]; cup = pr[1]; }
            if (plate == null || cup == null) return;
            if (plate != null) plate.SetActive(on);
            if (cup != null) cup.SetActive(on);
        }

        void ChangeOutfit()
        {
            Color[,] outfits = { { new Color(0.92f, 0.92f, 0.88f), new Color(0.1f, 0.12f, 0.18f) }, { new Color(0.8f, 0.2f, 0.25f), new Color(0.15f, 0.15f, 0.18f) },
                                 { new Color(0.2f, 0.45f, 0.8f), new Color(0.3f, 0.3f, 0.35f) }, { new Color(0.15f, 0.15f, 0.18f), new Color(0.12f, 0.2f, 0.12f) } };
            outfit = (outfit + 1) % 4;
            GameManager.I.Player.SetOutfit(outfits[outfit, 0], outfits[outfit, 1]);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.3f, 1.8f);
            GameManager.I.Notify("Kıyafet değiştirildi.", UITheme.Cyan);
        }

        // ------------------------------------------------------------------ new game: wake up in bed

        /// <summary>Starts the opening sequence. Returns false (do nothing) when QA flags ask to skip cutscenes.</summary>
        /// <summary>Online game start: everyone wakes up in their own flat (no story intro).</summary>
        public void StartOnline(int flat)
        {
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            if (pl == null) return;
            EnsureRoot();
            flatIndex = Mathf.Clamp(flat, 0, 7);
            if (!builtFlats.Contains(flatIndex)) BuildFlat(flatIndex);
            InteriorManager.I.BeginExternal(EntrancePos, Interact);
            Current = Space.Apartment;
            pl.Teleport(CurBase + new Vector3(-2.7f, 0.1f, 7.0f), 160f);
            GameManager.I.Notify("Daire " + (flatIndex + 1) + "  ·  online evin. Arkadaşlarının daireleri koridorda.", UITheme.Cyan);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcTv") >= 0) StartCoroutine(QaTv());   // QA: sofa + TV
        }

        /// <summary>QA: camera inside flat 4. Arg "x,y,z;lx,ly,lz" in flat-local coordinates.</summary>
        public IEnumerator QaFlatCam(string arg)
        {
            yield return new WaitForSecondsRealtime(5f);
            bool world = arg.StartsWith("w:");
            if (world) arg = arg.Substring(2);
            EnsureRoot();
            if (!world && !builtFlats.Contains(4)) BuildFlat(4);
            string[] parts = arg.Split(';');
            Vector3 P(string s) { string[] v = s.Split(','); return new Vector3(float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture)); }
            Vector3 bs = world ? Vector3.zero : FlatBaseOf(4);
            Vector3 cp = bs + P(parts[0]), lp = bs + P(parts.Length > 1 ? parts[1] : "0,0.8,6");
            if (CameraRig.Instance != null) { CameraRig.Instance.SetCinematic(true); CameraRig.Instance.enabled = false; }
            for (float t = 0; t < 60f; t += Time.unscaledDeltaTime)
            {
                if (Camera.main != null) { Camera.main.transform.position = cp; Camera.main.transform.LookAt(lp); Camera.main.fieldOfView = 70f; }
                yield return null;
            }
        }

        IEnumerator QaTv()
        {
            yield return new WaitForSecondsRealtime(4f);
            OpenTv(true);
            NetSession.Ensure().SetTv(flatIndex, 1);
            Debug.Log("[TV] QA on, flat " + flatIndex);
        }

        public bool StartInBed()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-vcNoCine") >= 0 || OrtakoyMap.Starting || StoryMode.On || GameManager.I == null || GameManager.I.Player == null) return false;
            StartCoroutine(IntroRoutine());
            StartCoroutine(SkipWatch());
            return true;
        }

        IEnumerator IntroRoutine()
        {
            intro = true;
            GameManager g = GameManager.I;
            PlayerController pl = g.Player;
            EnsureRoot();
            flatIndex = 4; bool big = BigHome.Can(0);
            if (big) { BigHome.I.Show(0); frame = BigHome.I.Bed; } else if (!builtFlats.Contains(4)) BuildFlat(4);
            EnsureFade();
            fade.color = new Color(0, 0, 0, 1);
            g.InCutscene = true;
            InteriorManager.I.BeginExternal(EntrancePos, Interact);
            Current = Space.Apartment;
            if (g.Hud != null) g.Hud.SetPrompt("");
            pl.SetScripted(true);
            if (g.DayNight != null) g.DayNight.SetTime(7.0f);
            CameraRig cam = CameraRig.Instance;
            if (cam != null) cam.SetCinematic(true);
            Transform ct = Camera.main.transform;

            // lie in bed (head toward +z), face up
            Vector3 bedFoot = At(-4.2f, 0.55f, 7.25f);
            pl.transform.position = bedFoot;
            pl.transform.rotation = Turn(180f);
            pl.Avatar.anim.enabled = false;
            pl.Avatar.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
            pl.Avatar.transform.localPosition = new Vector3(0, 0.08f, 0);
            pl.Combat.SetVisible(false);

            ct.position = big ? BigHome.I.Point(8.1f, 1.95f, 9.3f) : At(-2.2f, 2.3f, 5.4f);
            ct.LookAt(At(-4.2f, 0.7f, 8.4f));
            yield return Fade(0f, 2.0f);
            g.Notify("07:00  ·  Yeni bir gün", UITheme.Cyan);

            // alarm clock
            for (int i = 0; i < 6; i++)
            {
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.5f, 1.4f);
                yield return new WaitForSecondsRealtime(0.55f);
            }

            // sit up, swing out of bed, stand
            pl.Avatar.anim.enabled = true;
            Quaternion lying = Quaternion.Euler(-90f, 0, 0), sitting = Quaternion.Euler(-25f, 0, 0), standing = Quaternion.identity;
            Vector3 sideStand = At(-2.7f, 0.1f, 7.6f);
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime * 0.8f)
            {
                pl.Avatar.transform.localRotation = Quaternion.Slerp(lying, sitting, t);
                pl.Avatar.transform.localPosition = new Vector3(0, Mathf.Lerp(0.08f, 0.35f, t), 0);
                pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Lean, 0.3f);
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Vector3 startP = pl.transform.position;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime * 0.7f)
            {
                pl.Avatar.transform.localRotation = Quaternion.Slerp(sitting, standing, t);
                pl.Avatar.transform.localPosition = new Vector3(0, Mathf.Lerp(0.35f, 0f, t), 0);
                pl.transform.position = Vector3.Lerp(startP, sideStand, t);
                pl.transform.rotation = Quaternion.Slerp(Turn(180f), Turn(160f), t);
                pl.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Shrug, 0.3f);   // stretch
                Camera.main.transform.LookAt(pl.transform.position + Vector3.up * 1.0f);
                yield return null;
            }
            pl.Avatar.transform.localRotation = Quaternion.identity;
            pl.Avatar.transform.localPosition = Vector3.zero;
            pl.Combat.SetVisible(true);
            yield return new WaitForSecondsRealtime(0.6f);

            // breakfast at the kitchen table
            if (big) { yield return Fade(1f, 0.3f); frame = BigHome.I.Eat; pl.transform.position = At(-1.5f, 0.1f, 4.5f); StartCoroutine(Fade(0f, 0.4f)); }
            Vector3 camBack = At(1.8f, 2.0f, 1.2f);
            ct.position = big ? BigHome.I.Point(1.45f, 1.95f, 1.25f) : camBack;
            StartCoroutine(TrackPlayer(pl, 12f));
            yield return BreakfastRoutine(true);

            // to the front door and out into the corridor
            pl.SetScripted(true);
            Vector3 door = At(4.5f, 0.1f, 1.6f);
            Vector3 from = pl.transform.position;
            g.Notify("Anahtarını ve telefonunu aldın.", UITheme.Good);
            if (!big) for (float t = 0; t < 1f; t += Time.unscaledDeltaTime * 0.45f)
            {
                pl.transform.position = Vector3.Lerp(from, door, t);
                Vector3 dir = door - from; dir.y = 0;
                if (dir.sqrMagnitude > 0.01f) pl.transform.rotation = Quaternion.Slerp(pl.transform.rotation, Quaternion.LookRotation(dir), Time.unscaledDeltaTime * 8f);
                pl.Avatar.anim.SetMove(2.4f, true);
                yield return null;
            }
            yield return Fade(1f, 0.5f);
            FinishIntro();
            yield return Fade(0f, 0.8f);
        }

        /// <summary>Watching for the skip button while the morning plays; jumps straight to the corridor.</summary>
        IEnumerator SkipWatch()
        {
            skipUi = IntroSkip.Show(0f);
            while (intro)
            {
                if (skipUi.Pressed)
                {
                    StopAllCoroutines();   // the morning, its fades and the camera tracking
                    FinishIntro();
                    StartCoroutine(Fade(0f, 0.4f));
                    yield break;
                }
                yield return null;
            }
        }
        IntroSkip skipUi;
        public bool QaSkipIntro() { if (!intro || skipUi == null) return false; skipUi.Press(); return true; }

        /// <summary>The state the game begins in, whether the morning was watched or skipped.</summary>
        void FinishIntro()
        {
            GameManager g = GameManager.I; PlayerController pl = g.Player; CameraRig cam = CameraRig.Instance;
            if (skipUi != null) skipUi.Close();
            busy = false;
            SetBreakfastProps(false); if (BigHome.In) BigHome.I.Hide();
            pl.Avatar.anim.enabled = true;
            pl.Avatar.transform.localRotation = Quaternion.identity;
            pl.Avatar.transform.localPosition = Vector3.zero;
            pl.Avatar.anim.SetMove(0f, true);
            pl.Combat.SetVisible(true);
            Place(Space.Corridor, false);
            pl.SetScripted(false);
            if (cam != null) { cam.SetCinematic(false); cam.SetTarget(pl.transform, false); cam.SnapBehind(); }
            // in front of apartment 5's door: the game begins here
            pl.Teleport(CorridorBase + new Vector3(DoorX(4), 0.1f, 1.3f), 180f);
            if (cam != null) { cam.Yaw = 180f; cam.SnapBehind(); }
            intro = false;
            g.InCutscene = false;
            g.OnIntroFinished();
            g.Notify("Asansörle aşağı inip sokağa çık. Görev işaretini takip et.", UITheme.Cyan);
        }

        IEnumerator TrackPlayer(PlayerController pl, float seconds)
        {
            float t = 0;
            while (t < seconds && intro)
            {
                t += Time.unscaledDeltaTime;
                if (Camera.main != null && pl != null) Camera.main.transform.LookAt(pl.transform.position + Vector3.up * 1.1f);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ building the three spaces

        void BuildLobby()
        {
            EnsureRoot();
            lobbyBuilt = true; root = NewRoot("HomeLobby");
            Vector3 b = LobbyBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.9f, 0.86f, 0.78f));
            Material floor = MaterialLibrary.Cloth(new Color(0.55f, 0.5f, 0.45f));
            Room(b, -6f, 6f, 0f, 8f, 3.4f, wall, floor, MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.93f)), 0f, 3f, 0f, HomeLift.DoorW, HomeLift.DoorH);
            for (int x = -2; x <= 2; x++) for (int z = 0; z < 4; z++) B(b, "Tile", new Vector3(x * 2.4f, 0.005f, 1f + z * 2f), new Vector3(2.4f, 0.01f, 2f), ((x + z) & 1) == 0 ? floor : MaterialLibrary.Cloth(new Color(0.8f, 0.76f, 0.7f)));
            // lift
            // mailboxes
            for (int i = 0; i < 8; i++)
                B(b, "Mailbox", new Vector3(-5.75f, 1.2f + (i / 4) * 0.45f, 2.2f + (i % 4) * 0.6f), new Vector3(0.2f, 0.4f, 0.5f), MaterialLibrary.Cloth(i == 4 ? new Color(0.3f, 0.85f, 1f) : new Color(0.6f, 0.62f, 0.66f)));
            // sofa + plant + rug
            B(b, "Rug", new Vector3(3f, 0.02f, 4f), new Vector3(3.2f, 0.03f, 2.4f), MaterialLibrary.Cloth(new Color(0.55f, 0.2f, 0.25f)));
            B(b, "Sofa", new Vector3(3f, 0.35f, 5.2f), new Vector3(2.4f, 0.7f, 0.9f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)), true);
            B(b, "SofaBack", new Vector3(3f, 0.8f, 5.6f), new Vector3(2.4f, 0.6f, 0.2f), MaterialLibrary.Cloth(new Color(0.2f, 0.3f, 0.45f)));
            GameObject lPot = Prim(b, PrimitiveType.Cylinder, new Vector3(5f, 0.3f, 1.8f), new Vector3(0.5f, 0.3f, 0.5f), MaterialLibrary.Cloth(new Color(0.55f, 0.35f, 0.2f)));
            GameObject lTop = Prim(b, PrimitiveType.Sphere, new Vector3(5f, 1.0f, 1.8f), new Vector3(0.9f, 0.9f, 0.9f), MaterialLibrary.Cloth(new Color(0.15f, 0.55f, 0.2f)));
            MeshFactory.NeonSign(root, "LobbySign", "SAHİL APARTMANI", new Color(0.3f, 0.85f, 1f), b + new Vector3(0, 2.7f, 7.8f), 4f, 0.5f);
            MeshFactory.NeonSign(root, "ExitSign", "ÇIKIŞ", new Color(0.3f, 1f, 0.4f), b + new Vector3(0, 3.0f, 0.1f), 1.8f, 0.45f, 180f);
            AddLamp(b + new Vector3(-2.5f, 3f, 3f), 11f, 2.4f, new Color(1f, 0.95f, 0.85f));
            AddLamp(b + new Vector3(2.5f, 3f, 5.5f), 11f, 2.4f, new Color(1f, 0.95f, 0.85f));
            Batch();
            if (ModelLibrary.Enabled)
            {
                Transform fr = new GameObject("Furniture").transform;
                fr.SetParent(root, false);
                ModelLibrary.Furnish(fr, "sofa", b + new Vector3(3f, 0, 5.3f), new Vector3(2.5f, 1.05f, 1.0f), 180f, root.Find("Sofa")?.gameObject, root.Find("SofaBack")?.gameObject);
                ModelLibrary.Furnish(fr, "plant", b + new Vector3(5f, 0, 1.8f), new Vector3(0.9f, 1.5f, 0.9f), 0f, lPot, lTop);
                ModelLibrary.Furnish(fr, "armchair", b + new Vector3(1.2f, 0, 4.0f), new Vector3(0.95f, 1.0f, 0.95f), 90f);
            }
        }

        void BuildCorridor()
        {
            EnsureRoot();
            corridorBuilt = true; root = NewRoot("HomeCorridor");
            Vector3 b = CorridorBase;
            Material wall = MaterialLibrary.Cloth(new Color(0.82f, 0.8f, 0.74f));
            Material carpet = MaterialLibrary.Cloth(new Color(0.45f, 0.18f, 0.2f));
            Room(b, -16f, 16f, 0f, 3f, 3.0f, wall, carpet, MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.93f)), 0f, 0.1f, DoorX(4), 1.4f, 2.2f);
            B(b, "Runner", new Vector3(0, 0.02f, 1.5f), new Vector3(31f, 0.03f, 1.2f), MaterialLibrary.Cloth(new Color(0.65f, 0.25f, 0.28f)));
            for (int i = 0; i < 8; i++)
            {
                float x = DoorX(i);
                Material dm = MaterialLibrary.Cloth(i == 4 ? new Color(0.2f, 0.5f, 0.85f) : new Color(0.45f, 0.3f, 0.2f));
                if (i != 4) B(b, "Door" + (i + 1), new Vector3(x, 1.1f, 3.04f), new Vector3(1.1f, 2.2f, 0.08f), dm);
                if (i != 4) B(b, "DoorFrame", new Vector3(x, 1.15f, 3.0f), new Vector3(1.3f, 2.3f, 0.04f), MaterialLibrary.Cloth(new Color(0.9f, 0.9f, 0.88f)));
                B(b, "Plate", new Vector3(x + 0.8f, 1.5f, 3.0f), new Vector3(0.25f, 0.15f, 0.03f), MaterialLibrary.Neon(i == 4 ? new Color(0.3f, 0.9f, 1f) : new Color(1f, 0.85f, 0.5f), "plate" + (i == 4)));
                B(b, "Doormat", new Vector3(x, 0.04f, 2.6f), new Vector3(0.9f, 0.04f, 0.5f), MaterialLibrary.Cloth(new Color(0.25f, 0.25f, 0.28f)));
                if (i % 2 == 0) AddLamp(b + new Vector3(x, 2.7f, 1.5f), 7f, 1.8f, new Color(1f, 0.92f, 0.8f));
            }
            // lift at the left end
            MeshFactory.NeonSign(root, "FloorSign", "5", new Color(0.3f, 0.85f, 1f), b + new Vector3(-15.8f, 2.2f, 1.5f), 0.8f, 0.6f, -90f);
            Batch();
            // neighbours standing by their doors
            for (int i = 0; i < 8; i++)
            {
                if (i != 2 && i != 6) continue;
                InteriorNpc n = InteriorNpc.Create(b + new Vector3(DoorX(i) + (i == 2 ? 1.5f : -1.5f), 0f, 1.7f), rng, InteriorNpc.Role.Cashier, InteriorManager.I, false);
                n.SnapFacing(i == 2 ? Vector3.left : Vector3.right);
                neighbours.Add(n);
            }
        }

        void BuildFlat(int index)
        {
            EnsureRoot();
            builtFlats.Add(index); root = NewRoot("HomeFlat" + index);
            Vector3 b = FlatBaseOf(index);
            Material wall = MaterialLibrary.Cloth(new Color(0.93f, 0.9f, 0.84f));
            Material wood = MaterialLibrary.Cloth(new Color(0.55f, 0.36f, 0.2f));
            Material floor = MaterialLibrary.Cloth(new Color(0.62f, 0.45f, 0.3f));
            Room(b, -6f, 6f, 0f, 10f, 3.1f, wall, floor, MaterialLibrary.Cloth(new Color(0.97f, 0.97f, 0.95f)), 4.5f, 1.4f, 0f, 0f, 0f, index == 4 && !Online);
            if (index == 4 && !Online) B(b, "Threshold", new Vector3(4.5f, 0.005f, -0.2f), new Vector3(1.4f, 0.03f, 0.7f), MaterialLibrary.Metal);
            if (index != 4 || Online) B(b, "Door", new Vector3(4.5f, 1.1f, -0.05f), new Vector3(1.2f, 2.2f, 0.06f), MaterialLibrary.Cloth(new Color(0.2f, 0.5f, 0.85f)));
            // window (daylight)
            B(b, "Window", new Vector3(5.93f, 1.7f, 6.0f), new Vector3(0.05f, 1.6f, 3.2f), MaterialLibrary.Neon(new Color(0.75f, 0.9f, 1f), "daywindow"));
            B(b, "WindowFrame", new Vector3(5.9f, 1.7f, 6.0f), new Vector3(0.04f, 1.75f, 3.35f), MaterialLibrary.Cloth(new Color(0.95f, 0.95f, 0.95f)));
            // bed
            B(b, "BedFrame", new Vector3(-4.2f, 0.25f, 8.2f), new Vector3(1.7f, 0.4f, 2.2f), wood, true);
            B(b, "Mattress", new Vector3(-4.2f, 0.5f, 8.2f), new Vector3(1.6f, 0.2f, 2.1f), MaterialLibrary.Cloth(new Color(0.92f, 0.92f, 0.95f)));
            B(b, "Blanket", new Vector3(-4.2f, 0.62f, 7.8f), new Vector3(1.62f, 0.1f, 1.2f), MaterialLibrary.Cloth(new Color(0.2f, 0.4f, 0.7f)));
            B(b, "Pillow", new Vector3(-4.2f, 0.65f, 9.0f), new Vector3(0.9f, 0.14f, 0.4f), MaterialLibrary.Cloth(Color.white));
            B(b, "Headboard", new Vector3(-4.2f, 0.9f, 9.35f), new Vector3(1.8f, 0.9f, 0.1f), wood);
            B(b, "Nightstand", new Vector3(-5.4f, 0.3f, 9.0f), new Vector3(0.5f, 0.6f, 0.5f), wood, true);
            B(b, "AlarmClock", new Vector3(-5.4f, 0.68f, 9.0f), new Vector3(0.2f, 0.12f, 0.1f), MaterialLibrary.Neon(new Color(1f, 0.2f, 0.2f), "alarmclock"));
            // kitchen: counter along the left wall + fridge, table with chairs
            B(b, "Counter", new Vector3(-5.5f, 0.45f, 2.5f), new Vector3(0.9f, 0.9f, 3.6f), MaterialLibrary.Cloth(new Color(0.85f, 0.85f, 0.88f)), true);
            B(b, "CounterTop", new Vector3(-5.5f, 0.93f, 2.5f), new Vector3(1.0f, 0.06f, 3.7f), MaterialLibrary.Cloth(new Color(0.2f, 0.2f, 0.22f)));
            B(b, "Fridge", new Vector3(-5.4f, 0.95f, 5.2f), new Vector3(0.9f, 1.9f, 0.9f), MaterialLibrary.Cloth(new Color(0.75f, 0.8f, 0.85f)), true);
            B(b, "Stove", new Vector3(-5.45f, 0.97f, 1.8f), new Vector3(0.6f, 0.04f, 0.8f), MaterialLibrary.Plastic);
            B(b, "Table", new Vector3(-1.5f, 0.74f, 3.0f), new Vector3(1.6f, 0.08f, 1.0f), wood, true);
            for (int i = 0; i < 4; i++) B(b, "TableLeg", new Vector3(-1.5f + (i % 2 == 0 ? -0.7f : 0.7f), 0.37f, 3.0f + (i < 2 ? -0.4f : 0.4f)), new Vector3(0.07f, 0.74f, 0.07f), wood);
            B(b, "ChairA", new Vector3(-1.5f, 0.45f, 4.0f), new Vector3(0.5f, 0.06f, 0.5f), wood);
            B(b, "ChairB", new Vector3(-1.5f, 0.45f, 2.0f), new Vector3(0.5f, 0.06f, 0.5f), wood);
            plate = B(b, "Plate", new Vector3(-1.5f, 0.8f, 3.3f), new Vector3(0.4f, 0.04f, 0.4f), MaterialLibrary.Cloth(Color.white));
            B(b, "Toast", new Vector3(-1.5f, 0.84f, 3.3f), new Vector3(0.22f, 0.05f, 0.22f), MaterialLibrary.Cloth(new Color(0.85f, 0.6f, 0.3f))).transform.SetParent(plate.transform, true);
            B(b, "Egg", new Vector3(-1.4f, 0.86f, 3.35f), new Vector3(0.12f, 0.04f, 0.12f), MaterialLibrary.Cloth(new Color(1f, 0.85f, 0.2f))).transform.SetParent(plate.transform, true);
            cup = Prim(b, PrimitiveType.Cylinder, new Vector3(-1.0f, 0.85f, 3.0f), new Vector3(0.12f, 0.07f, 0.12f), MaterialLibrary.Cloth(new Color(0.9f, 0.3f, 0.25f)));
            plate.SetActive(false); cup.SetActive(false);
            breakfastProps[index] = new[] { plate, cup };
            // living area: sofa facing a TV, rug, coffee table, plants
            B(b, "Rug", new Vector3(2.8f, 0.02f, 6.8f), new Vector3(3.6f, 0.03f, 2.8f), MaterialLibrary.Cloth(new Color(0.25f, 0.3f, 0.5f)));
            B(b, "Sofa", new Vector3(2.8f, 0.35f, 5.4f), new Vector3(2.6f, 0.7f, 0.95f), MaterialLibrary.Cloth(new Color(0.4f, 0.4f, 0.45f)), true);
            B(b, "SofaBack", new Vector3(2.8f, 0.85f, 5.0f), new Vector3(2.6f, 0.6f, 0.2f), MaterialLibrary.Cloth(new Color(0.4f, 0.4f, 0.45f)));
            B(b, "CoffeeTable", new Vector3(2.8f, 0.25f, 6.8f), new Vector3(1.2f, 0.5f, 0.7f), wood, true);
            B(b, "TVStand", new Vector3(2.8f, 0.3f, 9.6f), new Vector3(2.2f, 0.6f, 0.5f), wood, true);
            B(b, "TV", new Vector3(2.8f, 1.15f, 9.7f), new Vector3(1.8f, 1.0f, 0.08f), MaterialLibrary.Plastic);
            {   // the WeeK Play 5: a white shell around a dark core, lying on the stand, and its controller
                Material wh = MaterialLibrary.Cloth(new Color(0.94f, 0.95f, 0.97f)), bk = MaterialLibrary.Cloth(new Color(0.05f, 0.05f, 0.06f));
                B(b, "Wp5Core", new Vector3(2.3f, 0.665f, 9.43f), new Vector3(0.5f, 0.05f, 0.26f), bk); B(b, "Wp5L", new Vector3(2.3f, 0.625f, 9.43f), new Vector3(0.54f, 0.03f, 0.3f), wh); B(b, "Wp5R", new Vector3(2.3f, 0.705f, 9.43f), new Vector3(0.54f, 0.03f, 0.3f), wh);
                B(b, "Wp5Light", new Vector3(2.3f, 0.665f, 9.298f), new Vector3(0.42f, 0.012f, 0.006f), MaterialLibrary.Neon(new Color(0.2f, 0.6f, 1f)));
                B(b, "Pad", new Vector3(2.75f, 0.53f, 6.7f), new Vector3(0.2f, 0.05f, 0.08f), wh); B(b, "PadL", new Vector3(2.66f, 0.52f, 6.64f), new Vector3(0.05f, 0.05f, 0.14f), wh); B(b, "PadR", new Vector3(2.84f, 0.52f, 6.64f), new Vector3(0.05f, 0.05f, 0.14f), wh); B(b, "PadMid", new Vector3(2.75f, 0.56f, 6.7f), new Vector3(0.09f, 0.012f, 0.05f), bk);
            }
            // the picture is a quad (proper left-to-right UVs, 16:9) just in front of the TV body, facing the room (-z);
            // the old screen was a box face: mirrored and stretched
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "TVScreen";
            Destroy(screen.GetComponent<Collider>());
            screen.transform.SetParent(transform, false);   // not batched: its material changes
            screen.transform.position = b + new Vector3(2.8f, 1.15f, 9.64f);
            screen.transform.rotation = Quaternion.identity;
            screen.transform.localScale = new Vector3(1.6f, 0.9f, 1f);
            screen.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Cloth(new Color(0.03f, 0.04f, 0.06f));
            FlatTv tv = screen.AddComponent<FlatTv>();
            tv.Init(index, screen.GetComponent<Renderer>());
            tvs[index] = tv;
            NetSession net = NetSession.Ensure();
            KeyValuePair<int, double> st;
            if (net.TvState.TryGetValue(index, out st)) tv.Apply(st.Key, st.Value);
            GameObject plantTop = Prim(b, PrimitiveType.Sphere, new Vector3(5.2f, 1.0f, 9.0f), Vector3.one * 0.9f, MaterialLibrary.Cloth(new Color(0.15f, 0.55f, 0.2f)));
            GameObject plantPot = Prim(b, PrimitiveType.Cylinder, new Vector3(5.2f, 0.3f, 9.0f), new Vector3(0.5f, 0.3f, 0.5f), wood);
            // computer desk between the fridge and the bed: WeeKOS PC (monitor faces the room, +x)
            B(b, "Desk", new Vector3(-5.5f, 0.72f, 6.3f), new Vector3(0.8f, 0.06f, 1.25f), wood, true);
            B(b, "DeskLegA", new Vector3(-5.5f, 0.36f, 5.75f), new Vector3(0.7f, 0.72f, 0.05f), wood);
            B(b, "DeskLegB", new Vector3(-5.5f, 0.36f, 6.85f), new Vector3(0.7f, 0.72f, 0.05f), wood);
            B(b, "PCTower", new Vector3(-5.55f, 0.3f, 6.75f), new Vector3(0.45f, 0.5f, 0.2f), MaterialLibrary.Plastic);
            B(b, "PCTowerRGB", new Vector3(-5.32f, 0.3f, 6.75f), new Vector3(0.02f, 0.4f, 0.12f), MaterialLibrary.Neon(new Color(0.6f, 0.3f, 1f), "pcrgb"));
            B(b, "MonitorStand", new Vector3(-5.7f, 0.85f, 6.2f), new Vector3(0.12f, 0.22f, 0.12f), MaterialLibrary.Plastic);
            B(b, "Monitor", new Vector3(-5.7f, 1.18f, 6.2f), new Vector3(0.05f, 0.5f, 0.85f), MaterialLibrary.Plastic);
            B(b, "MonitorScreen", new Vector3(-5.67f, 1.18f, 6.2f), new Vector3(0.01f, 0.44f, 0.78f), MaterialLibrary.Neon(new Color(0.25f, 0.5f, 1f), "pcscreen"));
            B(b, "Keyboard", new Vector3(-5.3f, 0.76f, 6.2f), new Vector3(0.18f, 0.02f, 0.55f), MaterialLibrary.Plastic);
            B(b, "Mouse", new Vector3(-5.3f, 0.76f, 6.6f), new Vector3(0.1f, 0.03f, 0.06f), MaterialLibrary.Plastic);
            B(b, "DeskChair", new Vector3(-4.75f, 0.45f, 6.2f), new Vector3(0.5f, 0.08f, 0.5f), MaterialLibrary.Cloth(new Color(0.1f, 0.1f, 0.12f)), true);
            B(b, "DeskChairBack", new Vector3(-4.5f, 0.8f, 6.2f), new Vector3(0.06f, 0.65f, 0.5f), MaterialLibrary.Cloth(new Color(0.1f, 0.1f, 0.12f)));
            // wardrobe near the door
            B(b, "Wardrobe", new Vector3(5.2f, 1.1f, 1.8f), new Vector3(1.4f, 2.2f, 0.7f), wood, true);
            B(b, "WardrobeDoors", new Vector3(5.2f, 1.1f, 1.43f), new Vector3(1.3f, 2.0f, 0.04f), MaterialLibrary.Cloth(new Color(0.65f, 0.45f, 0.28f)));
            // picture + shelf decoration
            B(b, "Picture", new Vector3(-5.93f, 1.8f, 7.0f), new Vector3(0.04f, 0.8f, 1.2f), MaterialLibrary.Neon(new Color(1f, 0.4f, 0.6f), "picture"));
            AddLamp(b + new Vector3(-2.5f, 2.8f, 5f), 12f, 2.6f, new Color(1f, 0.95f, 0.85f));
            AddLamp(b + new Vector3(3f, 2.8f, 5f), 12f, 2.4f, new Color(1f, 0.95f, 0.85f));
            AddLamp(b + new Vector3(-3.5f, 2.6f, 8.5f), 7f, 1.8f, new Color(1f, 0.85f, 0.65f));
            AddLamp(b + new Vector3(5.5f, 2.0f, 6f), 9f, 2.0f, new Color(0.8f, 0.9f, 1f));
            // batch only the static room, props that toggle (plate/cup) stay out
            Batch();
            FurnishFlat(b, plantTop, plantPot, tv.transform);
        }

        /// <summary>Real 3D furniture (Tripo models) over the box furniture; the boxes keep their colliders.</summary>
        void FurnishFlat(Vector3 b, GameObject plantTop, GameObject plantPot, Transform scr)
        {
            if (!ModelLibrary.Enabled) return;
            Transform fr = new GameObject("Furniture").transform;
            fr.SetParent(root, false);
            GameObject F(string n) { Transform t = root.Find(n); return t != null ? t.gameObject : null; }
            GameObject[] All(string n) { List<GameObject> l = new List<GameObject>(); foreach (Transform t in root) if (t.name == n) l.Add(t.gameObject); return l.ToArray(); }
            ModelLibrary.Furnish(fr, "sofa", b + new Vector3(2.8f, 0, 5.25f), new Vector3(2.7f, 1.05f, 1.0f), 0f, F("Sofa"), F("SofaBack"));
            ModelLibrary.Furnish(fr, "armchair", b + new Vector3(0.7f, 0, 6.6f), new Vector3(0.95f, 1.0f, 0.95f), 70f);
            ModelLibrary.Furnish(fr, "coffeetable", b + new Vector3(2.8f, 0, 6.8f), new Vector3(1.25f, 0.5f, 0.75f), 0f, F("CoffeeTable"));
            ModelLibrary.Furnish(fr, "tvstand", b + new Vector3(2.8f, 0, 9.6f), new Vector3(2.3f, 0.62f, 0.55f), 180f, F("TVStand"));
            // flat TV sits where the box TV was; the video quad (TVScreen) stays just in front of its screen
            GameObject tvm = ModelLibrary.Furnish(fr, "tv", b + new Vector3(2.8f, 0.63f, 9.72f), new Vector3(1.9f, 1.15f, 0f), 180f, F("TV"));
            if (tvm != null && scr != null)
            {
                Bounds tb = ModelLibrary.WorldBounds(tvm);
                tvm.transform.position += new Vector3(0, 0, b.z + 9.84f - tb.max.z);   // back against the wall
                tb = ModelLibrary.WorldBounds(tvm);
                float w = tb.size.x * 0.93f, h = w * 0.5625f;
                scr.position = new Vector3(tb.center.x, tb.max.y - h * 0.5f - tb.size.y * 0.035f, tb.min.z - 0.012f);
                scr.localScale = new Vector3(w, h, 1f);
            }
            ModelLibrary.Furnish(fr, "bed", b + new Vector3(-4.2f, 0, 8.25f), new Vector3(1.9f, 1.1f, 2.35f), 180f, F("BedFrame"), F("Mattress"), F("Blanket"), F("Pillow"), F("Headboard"));
            ModelLibrary.Furnish(fr, "wardrobe", b + new Vector3(5.2f, 0, 1.8f), new Vector3(1.45f, 2.25f, 0.75f), 180f, F("Wardrobe"), F("WardrobeDoors"));
            ModelLibrary.Furnish(fr, "fridge", b + new Vector3(-5.4f, 0, 5.2f), new Vector3(0.9f, 1.95f, 0.9f), 90f, F("Fridge"));
            ModelLibrary.Furnish(fr, "kitchen", b + new Vector3(-5.5f, 0, 2.5f), new Vector3(3.7f, 1.2f, 1.0f), 90f, F("Counter"), F("CounterTop"), F("Stove"));
            List<GameObject> table = new List<GameObject>(All("TableLeg")) { F("Table") };
            ModelLibrary.Furnish(fr, "table", b + new Vector3(-1.5f, 0, 3.0f), new Vector3(1.6f, 0.78f, 1.0f), 0f, table.ToArray());
            ModelLibrary.Furnish(fr, "chair", b + new Vector3(-1.5f, 0, 4.0f), new Vector3(0.55f, 1.0f, 0.55f), 180f, F("ChairA"));
            ModelLibrary.Furnish(fr, "chair", b + new Vector3(-1.5f, 0, 2.0f), new Vector3(0.55f, 1.0f, 0.55f), 0f, F("ChairB"));
            ModelLibrary.Furnish(fr, "officechair", b + new Vector3(-4.7f, 0, 6.2f), new Vector3(0.65f, 1.15f, 0.65f), -90f, F("DeskChair"), F("DeskChairBack"));
            ModelLibrary.Furnish(fr, "bookshelf", b + new Vector3(-1.2f, 0, 9.72f), new Vector3(1.3f, 2.0f, 0.45f), 180f);
            ModelLibrary.Furnish(fr, "floorlamp", b + new Vector3(4.6f, 0, 5.0f), new Vector3(0.45f, 1.75f, 0.45f), 0f);
            ModelLibrary.Furnish(fr, "plant", b + new Vector3(5.2f, 0, 9.0f), new Vector3(0.9f, 1.5f, 0.9f), 0f, plantTop, plantPot);
        }
    }
}
