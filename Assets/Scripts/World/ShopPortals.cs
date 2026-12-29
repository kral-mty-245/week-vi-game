using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ViceCity
{
    /// <summary>
    /// 5.0: shops and the street are one place. Every storefront gets a real glass bay with a double door; when the
    /// player is near, the glass shows the actual shop interior (its people included) and walking through the door
    /// simply puts you inside: no key, no fade, no cut. From inside, the door and windows show the live street.
    /// The rooms still live in their own area of the world; a second camera draws whatever is behind the glass from
    /// exactly the main camera's viewpoint, and crossing the doorway moves player and camera by the same transform.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class ShopPortals : MonoBehaviour
    {
        public static ShopPortals I;
        /// <summary>The player is in a shop they can see the street from.</summary>
        public static bool Inside { get { return I != null && I.inside; } }
        /// <summary>A shop room is being shown through its glass (its people should move).</summary>
        public static bool Live { get { return I != null && I.live != null; } }
        /// <summary>True only while a doorway crossing is being handled (the shop systems then skip their teleport).</summary>
        public static bool Crossing { get; private set; }

        const float DoorHalf = 1.5f, Height = 3f, OnDist = 24f, OffDist = 32f, Protrude = 0.62f;

        class Front
        {
            public Transform block, bay; public Vector3 local; public float width; public ShopInstance shop;
            public Transform hingeL, hingeR; public GameObject pane; public bool windows; public float door; public bool home;
            public BoxCollider stop; public float shutUntil;   // the doorway is solid until the shop behind it can be entered
        }
        class Pending { public Transform block; public Vector3 pos; public float width; public Color color; public float yaw; public bool home; public ShopInstance shop; }

        static readonly List<Pending> pending = new List<Pending>();
        readonly List<Front> fronts = new List<Front>(), bays = new List<Front>();
        float bayCheck;
        Front live;
        Vector3 roomBase; float roomW;
        bool inside;
        float prevZ = -99f, alpha;
        Camera cam; RenderTexture rt; Material portalMat;
        Transform streetQuad, roomQuad, roomFrame;
        readonly List<Collider> stops = new List<Collider>();

        /// <summary>CityGenerator calls this for each shop facade (block-local position of the facade's foot).</summary>
        public static void Register(Transform block, Vector3 facade, float width, Color color)
        {
            pending.Add(new Pending { block = block, pos = facade, width = width, color = color });
        }
        /// <summary>The player's apartment block: same bay and door, but it leads into the lobby (Home.cs).</summary>
        public static void RegisterHome(Transform block, Vector3 facade, float width, Color color, float yaw)
        {
            pending.Add(new Pending { block = block, pos = facade, width = width, color = color, yaw = yaw, home = true });
        }
        /// <summary>A shop added after the city was built (Ortaköy).</summary>
        public void AddShop(Transform block, Vector3 facade, float width, Color color, float yaw, ShopInstance shop)
        {
            Make(new Pending { block = block, pos = facade, width = width, color = color, yaw = yaw, shop = shop }, shop);
        }
        /// <summary>Spot in front of the apartment's door and the way it faces.</summary>
        public bool HomeDoor(out Vector3 spot, out float outYaw)
        {
            foreach (Front f in fronts) if (f.home) { spot = f.bay.TransformPoint(new Vector3(0f, 0.06f, -1.9f)); outYaw = f.bay.eulerAngles.y + 180f; return true; }
            spot = Vector3.zero; outYaw = 0f; return false;
        }
        /// <summary>The glass front of a shop, if it has a walk-through one.</summary>
        public static bool Bay(ShopInstance s, out Transform bay, out float width) { bay = null; width = 0f; if (I != null) foreach (Front f in I.fronts) if (f.shop == s && f.bay != null) { bay = f.bay; width = f.width; return true; } return false; }
        public static bool HomeLive { get { return I != null && I.live != null && I.live.home; } }
        public static void ClearPending() { pending.Clear(); }

        /// <summary>After the city is built (and batched): make the glass bays and tie each one to its shop.</summary>
        public static void Init(CityGenerator city)
        {
            if (I == null) I = new GameObject("ShopPortals").AddComponent<ShopPortals>();   // Ortaköy's shops stay in it when Los Angeles is loaded later
            I.Setup(city);
        }

        static bool HasWindows(ShopKind k)
        {
            switch (k)
            {
                case ShopKind.Bank: case ShopKind.Gunshop: case ShopKind.Jeweler: case ShopKind.Police: case ShopKind.Office:
                case ShopKind.Apartment: case ShopKind.Casino: case ShopKind.Cinema: case ShopKind.Museum: return false;
            }
            return true;
        }

        void Setup(CityGenerator city)
        {
            int tied = 0;
            foreach (Pending p in pending)
            {
                if (p.block == null) continue;
                Vector3 world = p.block.TransformPoint(p.pos);
                ShopInstance best = null; float bd = 30f;
                if (!p.home) foreach (ShopInstance s in city.Shops)
                {
                    if (s.building == null || !s.building.transform.IsChildOf(p.block)) continue;
                    float d = Vector2.Distance(new Vector2(s.entrance.x, s.entrance.z), new Vector2(world.x, world.z));
                    if (d < bd) { bd = d; best = s; }
                }
                if (Make(p, best)) tied++;
            }
            Debug.Log("[Portal] bays=" + pending.Count + " walk-through shops=" + tied);
            pending.Clear();
            if (cam == null) SetupCamera();
        }

        bool Make(Pending p, ShopInstance best)
        {
                Front f = new Front { block = p.block, local = p.pos, shop = best, home = p.home };
                f.windows = best == null || HasWindows(best.kind);
                f.width = Mathf.Clamp(p.width * 0.8f, 4.4f, 14f);
                BuildBay(f, p.color, p.yaw);
                bays.Add(f);
                if (f.home) { fronts.Add(f); return true; }
                if (best == null || !Walkable(best.kind)) return false;
                fronts.Add(f);
                // the shop's "entrance" is now its real door, not a spot on the kerb
                Vector3 e = f.bay.TransformPoint(new Vector3(0f, 0f, -1.7f));
                best.entrance = new Vector3(e.x, p.shop != null ? e.y : best.entrance.y, e.z);
                return true;
        }

        void SetupCamera()
        {
            Shader sh = Resources.Load<Shader>("ShopPortal");
            if (sh == null) { Debug.LogWarning("[Portal] shader missing"); enabled = false; return; }
            portalMat = new Material(sh);
            streetQuad = Quad("PortalStreet"); roomQuad = Quad("PortalRoom");
            GameObject cg = new GameObject("PortalCamera");
            cg.transform.SetParent(transform, false);
            cam = cg.AddComponent<Camera>();
            cam.enabled = false;
        }

        /// <summary>Shops with a room of their own (same list as InteriorManager.EnterAny).</summary>
        static bool Walkable(ShopKind k)
        {
            return WalkIns.Handles(k) || Esnaf.Handles(k) || k == ShopKind.Market || k == ShopKind.Salon || k == ShopKind.Greengrocer
                || k == ShopKind.RealEstate || k == ShopKind.Restaurant || k == ShopKind.Cafe;
        }

        Transform Quad(string n)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = n; Destroy(g.GetComponent<Collider>());
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = portalMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            g.transform.SetParent(transform, false);
            g.SetActive(false);
            return g.transform;
        }

        static Material frameMat, clearGlass;

        void BuildBay(Front f, Color color, float yaw)
        {
            if (frameMat == null)
            {
                frameMat = MaterialLibrary.CarPaint(new Color(0.12f, 0.12f, 0.13f));
                Shader gs = Resources.Load<Shader>("ShopGlass");   // the normal glass mirrors the sky so hard that nothing shows through
                clearGlass = gs != null ? new Material(gs) { name = "ShopClearGlass" } : MaterialLibrary.Glass("ShopClearGlass", new Color(0.75f, 0.9f, 1f, 0.12f), 0.1f);
            }
            GameObject bay = new GameObject("ShopBay");
            f.bay = bay.transform;
            f.bay.SetParent(f.block, false);
            f.bay.localRotation = Quaternion.Euler(0f, yaw, 0f);
            f.bay.localPosition = f.local + f.bay.localRotation * new Vector3(0f, 0f, -Protrude);
            // stand on whatever ground is in front of the facade
            RaycastHit hit;
            Vector3 probe = f.bay.TransformPoint(new Vector3(0f, 3f, -0.8f));
            if (Physics.Raycast(probe, Vector3.down, out hit, 6f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore))
                f.bay.position = new Vector3(f.bay.position.x, hit.point.y, f.bay.position.z);

            Transform t = f.bay;
            float hw = f.width * 0.5f, d = Protrude;
            List<GameObject> st = new List<GameObject>();
            st.Add(MeshFactory.Box(t, "BaySideL", new Vector3(-hw - 0.06f, Height * 0.5f, d * 0.5f), new Vector3(0.12f, Height, d), frameMat, true));
            st.Add(MeshFactory.Box(t, "BaySideR", new Vector3(hw + 0.06f, Height * 0.5f, d * 0.5f), new Vector3(0.12f, Height, d), frameMat, true));
            st.Add(MeshFactory.Box(t, "BayRoof", new Vector3(0f, Height + 0.1f, d * 0.5f - 0.05f), new Vector3(f.width + 0.3f, 0.2f, d + 0.12f), frameMat, true));
            st.Add(MeshFactory.Box(t, "BayLine", new Vector3(0f, Height + 0.1f, -0.13f), new Vector3(f.width + 0.1f, 0.06f, 0.03f), MaterialLibrary.Neon(color)));
            st.Add(MeshFactory.Box(t, "JambL", new Vector3(-DoorHalf - 0.05f, Height * 0.5f, -0.04f), new Vector3(0.1f, Height, 0.12f), frameMat, true));
            st.Add(MeshFactory.Box(t, "JambR", new Vector3(DoorHalf + 0.05f, Height * 0.5f, -0.04f), new Vector3(0.1f, Height, 0.12f), frameMat, true));
            float sw = hw - DoorHalf;
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = s * (DoorHalf + sw * 0.5f);
                // a full wall beside the door for banks and such, a low sill under the glass elsewhere
                if (f.windows)
                {
                    st.Add(MeshFactory.Box(t, "BaySill", new Vector3(cx, 0.2f, -0.02f), new Vector3(sw, 0.4f, 0.14f), frameMat));
                    for (float m = 2.4f; m < sw - 0.5f; m += 2.4f) st.Add(MeshFactory.Box(t, "Mullion", new Vector3(s * (DoorHalf + m), Height * 0.5f, -0.02f), new Vector3(0.07f, Height, 0.08f), frameMat));
                    st.Add(MeshFactory.Box(t, "BayGlass", new Vector3(cx, Height * 0.5f, 0.05f), new Vector3(sw, Height, 0.02f), MaterialLibrary.DarkGlass));
                    MeshFactory.Box(t, "BayClear", new Vector3(cx, Height * 0.5f, -0.03f), new Vector3(sw, Height, 0.01f), clearGlass, false, false).layer = CityGenerator.SmallPropLayer;
                }
                else st.Add(MeshFactory.Box(t, "BayWall", new Vector3(cx, Height * 0.5f, 0f), new Vector3(sw, Height, 0.1f), MaterialLibrary.Concrete));
                GameObject solid = new GameObject("BaySolid");
                solid.transform.SetParent(t, false);
                BoxCollider bc = solid.AddComponent<BoxCollider>();
                bc.center = new Vector3(cx, Height * 0.5f, 0.05f); bc.size = new Vector3(sw, Height, 0.16f);
            }
            f.pane = MeshFactory.Box(t, "BayPane", new Vector3(0f, Height * 0.5f, 0.05f), new Vector3(DoorHalf * 2f, Height, 0.02f), MaterialLibrary.DarkGlass);
            GameObject stop = new GameObject("BayStop");
            stop.transform.SetParent(t, false);
            f.stop = stop.AddComponent<BoxCollider>();
            f.stop.center = new Vector3(0f, Height * 0.5f, 0.05f); f.stop.size = new Vector3(DoorHalf * 2f, Height, 0.1f);
            f.hingeL = Leaf(t, -1f); f.hingeR = Leaf(t, 1f);
            foreach (GameObject g in st) g.layer = CityGenerator.SmallPropLayer;
            try { StaticBatchingUtility.Combine(st.ToArray(), bay); } catch (Exception) { }
        }

        static Transform Leaf(Transform bay, float side)
        {
            Transform h = new GameObject("Hinge").transform;
            h.SetParent(bay, false);
            h.localPosition = new Vector3(side * DoorHalf, 0f, -0.07f);
            float w = DoorHalf - 0.02f, c = -side * w * 0.5f, top = Height - 0.06f;
            MeshFactory.Box(h, "LeafGlass", new Vector3(c, top * 0.5f, 0f), new Vector3(w - 0.12f, top - 0.2f, 0.02f), clearGlass, false, false);
            MeshFactory.Box(h, "LeafA", new Vector3(-side * 0.04f, top * 0.5f, 0f), new Vector3(0.08f, top, 0.05f), frameMat);
            MeshFactory.Box(h, "LeafB", new Vector3(-side * (w - 0.04f), top * 0.5f, 0f), new Vector3(0.08f, top, 0.05f), frameMat);
            MeshFactory.Box(h, "LeafTop", new Vector3(c, top - 0.05f, 0f), new Vector3(w, 0.1f, 0.05f), frameMat);
            MeshFactory.Box(h, "LeafKick", new Vector3(c, 0.12f, 0f), new Vector3(w, 0.24f, 0.05f), frameMat);
            MeshFactory.Box(h, "LeafBar", new Vector3(-side * (w - 0.16f), 1.15f, -0.07f), new Vector3(0.05f, 0.6f, 0.05f), MaterialLibrary.Metal);
            MeshFactory.Box(h, "LeafBarIn", new Vector3(-side * (w - 0.16f), 1.15f, 0.05f), new Vector3(0.05f, 0.6f, 0.04f), MaterialLibrary.Metal);
            for (int i = 0; i < h.childCount; i++) h.GetChild(i).gameObject.layer = CityGenerator.SmallPropLayer;
            return h;
        }

        // ------------------------------------------------------------------ the two spaces

        static Matrix4x4 Rigid(Transform t) { return Matrix4x4.TRS(t.position, t.rotation, Vector3.one); }
        Matrix4x4 Room { get { return Matrix4x4.Translate(roomBase); } }
        Matrix4x4 ToRoom { get { return Room * Rigid(live.bay).inverse; } }
        Matrix4x4 ToStreet { get { return Rigid(live.bay) * Room.inverse; } }

        /// <summary>Where the player is as far as the street is concerned (by the shop door while they are in a shop).</summary>
        public static Vector3 StreetPlayerPos
        {
            get
            {
                GameManager g = GameManager.I;
                if (g == null || g.Player == null) return Vector3.zero;
                Vector3 p = g.Player.transform.position;
                return Inside && I.live != null ? I.ToStreet.MultiplyPoint3x4(p) : p;
            }
        }

        /// <summary>True when the straight line from a (on the player's side) to b goes through the open doorway.</summary>
        public static bool ThroughDoor(Vector3 a, Vector3 b)
        {
            if (I == null || I.live == null || I.alpha < 0.5f) return false;
            Matrix4x4 m = (I.inside ? I.Room : Rigid(I.live.bay)).inverse;
            Vector3 la = m.MultiplyPoint3x4(a), lb = m.MultiplyPoint3x4(b);
            if (I.inside ? !(la.z >= -0.05f && lb.z < 0f) : !(la.z <= 0.05f && lb.z > 0f)) return false;
            float k = Mathf.Abs(la.z - lb.z) < 0.0001f ? 0f : Mathf.Clamp01(la.z / (la.z - lb.z));
            Vector3 c = Vector3.Lerp(la, lb, k);
            return Mathf.Abs(c.x) < DoorHalf - 0.08f && c.y < Height - 0.1f;
        }

        /// <summary>Where the camera looks at the street from: seen through a shop door it still hangs in the room, far away from the city.</summary>
        public static Vector3 StreetEye(Vector3 c) { return I != null && I.live != null && (c - I.roomBase).sqrMagnitude < 90f * 90f ? I.ToStreet.MultiplyPoint3x4(c) : c; }
        /// <summary>The camera behind the player may still be on the other side of the door: puts it there.</summary>
        public static void MapCamera(ref Vector3 pos, ref Quaternion rot)
        {
            Matrix4x4 m = I.inside ? I.ToStreet : I.ToRoom;
            pos = m.MultiplyPoint3x4(pos); rot = m.rotation * rot;
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || cam == null || InteriorManager.I == null) return;
            PlayerController p = g.Player;
            Vector3 pp = p.transform.position;
            if (!InteriorManager.I.Inside) FreeFromBay(p, pp);

            // left or entered some other way (E key, arrest, respawn)
            if (inside && !InteriorManager.I.Inside) { inside = false; prevZ = -99f; }
            if (!inside && InteriorManager.I.Inside && HomeManager.I != null && HomeManager.I.Connected)
            {
                // Ortaköy: the open doorway leads to the building in Los Angeles, so it stays shut there (Home.cs lets you out)
                if (OrtakoyMap.GameMode) { if (live != null) Close(); return; }
                // woke up in bed / came in with a key: the street door is open behind you all the same
                if (live == null || !live.home) { if (live != null) Close(); foreach (Front hf in fronts) if (hf.home) { Open(hf); break; } }
                if (live != null) { inside = true; prevZ = 99f; }
                return;
            }
            if (!inside && InteriorManager.I.Inside)
            {
                if (live != null && (pp - roomBase).magnitude < 80f) { inside = true; prevZ = 99f; }
                else { if (live != null) Close(); return; }
            }

            if (!inside)
            {
                Front best = null; float bd = OffDist;
                if (p.CurrentVehicle == null || live != null)
                    foreach (Front f in fronts)
                    {
                        if (f.bay == null) continue;
                        float raw = (f.bay.position - pp).magnitude;
                        if (f != live && raw > OnDist) continue;
                        float d = raw - (f == live ? 4f : 0f);   // a little loyalty: no flicker between neighbours
                        if (d < bd) { bd = d; best = f; }
                    }
                if (best != live) { if (live != null) Close(); if (best != null) Open(best); }
            }
            if (live == null) return;

            Vector3 l = (inside ? Room : Rigid(live.bay)).inverse.MultiplyPoint3x4(pp);
            alpha = Mathf.MoveTowards(alpha, 1f, Time.deltaTime * 2.5f);
            portalMat.SetFloat("_Alpha", alpha);
            live.pane.SetActive(alpha < 1f);
            live.stop.enabled = alpha <= 0.5f || Time.time < live.shutUntil;

            // the doors swing out to the street as you come up to them, from either side
            bool want = Mathf.Abs(l.x) < 2.6f && Mathf.Abs(l.z) < 3.2f && p.CurrentVehicle == null;
            if (want && live.door <= 0.01f && AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.45f, 1.1f);
            live.door = Mathf.MoveTowards(live.door, want ? 1f : 0f, Time.deltaTime * 3.2f);
            SetDoors(live);

            bool inDoor = Mathf.Abs(l.x) < DoorHalf && l.y < Height && l.y > -1f && p.CurrentVehicle == null && !live.stop.enabled;
            if (!inside && inDoor && l.z > 0f && l.z < 1.2f && prevZ <= 0.02f && prevZ > -2f) Cross(p, true);
            else if (inside && inDoor && l.z < 0f && l.z > -1.5f && prevZ >= -0.02f) Cross(p, false);
            else prevZ = l.z;
        }

        /// <summary>Between the glass and the building's wall there is no room to stand: anyone who ends up there (pushed by a
        /// car, or too fast for the shop to open) is put back in front of the door.</summary>
        void FreeFromBay(PlayerController p, Vector3 pp)
        {
            bayCheck -= Time.deltaTime;
            if (bayCheck > 0f || p.CurrentVehicle != null || p.Scripted) return;
            bayCheck = 0.2f;
            foreach (Front f in bays)
            {
                if (f.bay == null || (f.bay.position - pp).sqrMagnitude > 120f) continue;
                Vector3 l = Rigid(f.bay).inverse.MultiplyPoint3x4(pp);
                if (l.z < 0.12f || l.z > Protrude + 0.45f || Mathf.Abs(l.x) > f.width * 0.5f + 0.1f || l.y < -0.6f || l.y > 2.4f) continue;
                if (f == live && !f.stop.enabled && Mathf.Abs(l.x) < DoorHalf && prevZ <= 0.02f) continue;   // on the way in
                StepOut(p, f);
                return;
            }
        }

        void StepOut(PlayerController p, Front f)
        {
            Vector3 l = Rigid(f.bay).inverse.MultiplyPoint3x4(p.transform.position);
            float side = Mathf.Max(DoorHalf - 0.4f, f.width * 0.5f - 0.4f);
            Vector3 to = f.bay.TransformPoint(new Vector3(Mathf.Clamp(l.x, -side, side), 0f, -0.95f));
            RaycastHit hit;
            if (Physics.Raycast(to + Vector3.up * 1.6f, Vector3.down, out hit, 4f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) to.y = hit.point.y;
            Debug.Log("[Portal] freed from behind the glass of " + (f.shop != null ? f.shop.name : f.home ? "home" : "bay") + " at " + l.ToString("0.00"));
            p.PortalMove(Matrix4x4.Translate(to + Vector3.up * 0.06f - p.transform.position));
            if (f == live) prevZ = -99f;
        }

        /// <summary>QA: puts the player behind the glass of every bay near Ortaköy or Los Angeles and checks that they get out.</summary>
        public System.Collections.IEnumerator QaBays(int max)
        {
            PlayerController p = GameManager.I.Player; int n = 0, stuck = 0, entered = 0;
            foreach (Front f in bays.ToArray())
            {
                if (f.bay == null || f.home || (f.bay.position.z < -3000f) != OrtakoyMap.PlayerInside) continue;
                if (n >= max) break;
                for (int k = 0; k < 2; k++)
                {
                    n++; p.Teleport(f.bay.TransformPoint(new Vector3(k == 0 ? 0f : f.width * 0.5f - 0.5f, 0.1f, 0.4f)), f.bay.eulerAngles.y);
                    for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
                    if (InteriorManager.I.Inside) { entered++; InteriorManager.I.ForceLeave(); yield return null; continue; }
                    Vector3 l = Rigid(f.bay).inverse.MultiplyPoint3x4(p.transform.position);
                    if (l.z > 0.05f) { stuck++; Debug.Log("[QA] portal STUCK " + (f.shop != null ? f.shop.name : "-") + " " + l); }
                }
            }
            Debug.Log("[QA] portal bays tried=" + n + " stuck=" + stuck + " entered=" + entered);
        }

        static void SetDoors(Front f)
        {
            float a = Mathf.SmoothStep(0f, 96f, f.door);
            f.hingeL.localRotation = Quaternion.Euler(0f, a, 0f);
            f.hingeR.localRotation = Quaternion.Euler(0f, -a, 0f);
        }

        void Open(Front f)
        {
            Vector3 b; float w;
            if (f.home) { if (HomeManager.I == null || !HomeManager.I.PreparePortal(out b, out w)) return; }
            else if (!InteriorManager.I.Prepare(f.shop, out b, out w)) return;
            live = f; roomBase = b; roomW = w; alpha = 0f; prevZ = -99f;
            float qw = f.windows ? Mathf.Min(f.width, roomW) : DoorHalf * 2f;
            streetQuad.SetPositionAndRotation(f.bay.TransformPoint(new Vector3(0f, Height * 0.5f, 0.03f)), f.bay.rotation);
            roomQuad.SetPositionAndRotation(roomBase + new Vector3(0f, Height * 0.5f, 0.02f), Quaternion.identity);
            streetQuad.localScale = roomQuad.localScale = new Vector3(qw, Height, 1f);
            streetQuad.gameObject.SetActive(true); roomQuad.gameObject.SetActive(true);
            // inside, the old closed door and its invisible wall make way for the real doorway
            Physics.SyncTransforms();
            stops.Clear();
            foreach (Collider c in Physics.OverlapBox(roomBase + new Vector3(0f, 1.5f, -0.35f), new Vector3(1.3f, 1.2f, 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (c.enabled && !(c is CharacterController) && !c.name.StartsWith("Floor") && !c.name.StartsWith("Front") && !c.name.StartsWith("WallFront")) { c.enabled = false; stops.Add(c); }
            // frame round the opening, seen from inside
            roomFrame = new GameObject("PortalRoomFrame").transform;
            roomFrame.position = roomBase;
            for (int s = -1; s <= 1; s += 2)
            {
                MeshFactory.Box(roomFrame, "Jamb", new Vector3(s * (DoorHalf + 0.05f), Height * 0.5f, 0.05f), new Vector3(0.1f, Height, 0.08f), frameMat);
                if (!f.windows) continue;
                float hw = qw * 0.5f, sw = hw - DoorHalf;
                MeshFactory.Box(roomFrame, "Edge", new Vector3(s * hw, Height * 0.5f, 0.05f), new Vector3(0.1f, Height, 0.08f), frameMat);
                MeshFactory.Box(roomFrame, "Sill", new Vector3(s * (DoorHalf + sw * 0.5f), 0.2f, 0.05f), new Vector3(sw, 0.4f, 0.08f), frameMat);
                for (float m = 2.4f; m < sw - 0.5f; m += 2.4f) MeshFactory.Box(roomFrame, "Mullion", new Vector3(s * (DoorHalf + m), Height * 0.5f, 0.05f), new Vector3(0.07f, Height, 0.05f), frameMat);
            }
            MeshFactory.Box(roomFrame, "Top", new Vector3(0f, Height + 0.05f, 0.05f), new Vector3(qw + 0.1f, 0.1f, 0.08f), frameMat);
        }

        void Close()
        {
            Front f = live;
            live = null; inside = false;
            foreach (Collider c in stops) if (c != null) c.enabled = true;
            stops.Clear();
            if (roomFrame != null) Destroy(roomFrame.gameObject);
            streetQuad.gameObject.SetActive(false); roomQuad.gameObject.SetActive(false);
            cam.enabled = false;
            if (f == null) return;
            f.door = 0f;
            if (f.stop != null) f.stop.enabled = true;
            if (f.hingeL != null) SetDoors(f);
            if (f.pane != null) f.pane.SetActive(true);
            if (!f.home) InteriorManager.I.Release(f.shop);
        }

        void Cross(PlayerController p, bool goIn)
        {
            Matrix4x4 m = goIn ? ToRoom : ToStreet;
            Crossing = true;
            try { if (goIn) { if (live.home) HomeManager.I.EnterByDoor(); else InteriorManager.I.EnterAny(live.shop); } else InteriorManager.I.ForceLeave(); }
            finally { Crossing = false; }
            if (InteriorManager.I.Inside != goIn)
            {
                prevZ = goIn ? -99f : 99f;
                if (goIn) { live.shutUntil = Time.time + 1.5f; live.stop.enabled = true; StepOut(p, live); }   // not let in: back in front of the door
                return;
            }
            p.PortalMove(m);
            inside = goIn;
            prevZ = goIn ? 0.01f : -0.01f;
        }

        void LateUpdate()
        {
            if (live == null || cam == null) return;
            CameraRig rig = CameraRig.Instance;
            Camera main = rig != null ? rig.Cam : Camera.main;
            if (main == null) return;
            Vector3 c = main.transform.position;
            bool camInRoom = (c - roomBase).sqrMagnitude < 90f * 90f;
            Matrix4x4 side = camInRoom ? Room : Rigid(live.bay);
            Vector3 lc = side.inverse.MultiplyPoint3x4(c);
            // only the front of the glass shows anything, and only while it is on screen
            Renderer q = (camInRoom ? roomQuad : streetQuad).GetComponent<Renderer>();
            bool vis = lc.y < 5f && lc.y > -4f && (camInRoom ? lc.z > -0.4f : lc.z < 0.4f) && GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(main), q.bounds);
            cam.enabled = vis;
            if (!vis) return;

            bool mobile = GInput.Mobile;
            int w = Mathf.Max(64, mobile ? Screen.width / 2 : Screen.width), h = Mathf.Max(64, mobile ? Screen.height / 2 : Screen.height);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "ShopPortalRT" };
                portalMat.SetTexture("_MainTex", rt);
                cam.targetTexture = rt;
            }
            cam.cullingMask = main.cullingMask; cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor;
            cam.fieldOfView = main.fieldOfView; cam.aspect = main.aspect; cam.allowHDR = main.allowHDR; cam.allowMSAA = false;
            cam.depth = main.depth - 5f;
            cam.farClipPlane = camInRoom ? (mobile ? 140f : 400f) : 60f;
            cam.nearClipPlane = main.nearClipPlane;
            UniversalAdditionalCameraData d = cam.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = false; d.renderShadows = !mobile;
            d.requiresColorOption = CameraOverrideOption.Off; d.requiresDepthOption = CameraOverrideOption.Off;
            Matrix4x4 m = camInRoom ? ToStreet : ToRoom;
            cam.transform.SetPositionAndRotation(m.MultiplyPoint3x4(c), m.rotation * main.transform.rotation);

            // cut away everything between the camera and the glass
            cam.ResetProjectionMatrix();
            if (Mathf.Abs(lc.z) > 0.2f)
            {
                Matrix4x4 other = camInRoom ? Rigid(live.bay) : Room;
                Vector3 n = other.MultiplyVector(camInRoom ? Vector3.back : Vector3.forward).normalized;
                Vector3 o = other.MultiplyPoint3x4(new Vector3(0f, 0f, 0.01f));
                Matrix4x4 v = cam.worldToCameraMatrix;
                Vector3 cn = v.MultiplyVector(n).normalized, cp = v.MultiplyPoint(o);
                cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            }
        }

        void OnDestroy() { if (rt != null) { rt.Release(); Destroy(rt); } if (I == this) I = null; }

        public bool QaHome(float dist)
        {
            foreach (Front f in fronts) if (f.home) { GameManager.I.Player.Teleport(f.bay.TransformPoint(new Vector3(0f, 0.15f, -dist)), f.bay.eulerAngles.y); return true; }
            return false;
        }

        /// <summary>QA: stands the player in front of a shop of this kind.</summary>
        public bool QaGo(ShopKind k, string nameHas, float dist)
        {
            foreach (Front f in fronts)
                if (!f.home && f.shop.kind == k && (string.IsNullOrEmpty(nameHas) || f.shop.name.Contains(nameHas)))
                {
                    GameManager.I.Player.Teleport(f.bay.TransformPoint(new Vector3(0f, 0.15f, -dist)), f.bay.eulerAngles.y);
                    Debug.Log("[Portal] QA at " + f.shop.name + " bay=" + f.bay.position + " yaw=" + f.bay.eulerAngles.y);
                    return true;
                }
            return false;
        }
    }
}
