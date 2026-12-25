using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceCity
{
    /// <summary>
    /// A map waypoint with a road route (like a phone navigation app): set it by clicking the big map, the route
    /// follows the streets (Vice City grid or the Ortaköy street graph), is re-planned as the player drives, shows on the
    /// minimap as a glowing line and on the big map, and a small panel above the minimap says the next turn.
    /// </summary>
    public class Waypoint : MonoBehaviour
    {
        public static Waypoint I;
        public static bool Has { get { return I != null && I.has; } }
        public static Vector3 Target { get { return I != null ? I.target : Vector3.zero; } }
        public static List<Vector3> Route { get { return I != null ? I.route : null; } }
        /// <summary>Metres left along the route (0 when there is no waypoint).</summary>
        public static float Remaining;
        public static bool HasTarget { get { return I != null && I.has; } }

        public const int MapOnlyLayer = 30;   // seen by the minimap / map cameras, not by the player's camera

        bool has, qaDone;
        float qaWait;
        Vector3 target;
        readonly List<Vector3> route = new List<Vector3>();
        float replan;
        LineRenderer line;
        GameObject flag;
        Canvas canvas;
        RectTransform panel;
        Text turnText, distText, arrowText;

        public static Waypoint Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("Waypoint");
            I = go.AddComponent<Waypoint>();
            return I;
        }

        void Awake() { I = this; DontDestroyOnLoad(gameObject); }

        /// <summary>A course over the open sea: a straight line instead of streets.</summary>
        public static bool Straight;
        public static void Set(Vector3 world)
        {
            Waypoint w = Ensure();
            w.has = true; Straight = false;
            Debug.Log("[Waypoint] set " + world);
            w.target = world;
            w.replan = 0f;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.35f);
        }

        public static void Clear()
        {
            if (I == null) return;
            I.has = false;
            I.route.Clear();
            if (I.line != null) I.line.positionCount = 0;
            if (I.flag != null) I.flag.SetActive(false);
            if (I.panel != null) I.panel.gameObject.SetActive(false);
        }

        void EnsureVisuals()
        {
            if (line != null) return;
            GameObject lg = new GameObject("RouteLine");
            lg.transform.SetParent(transform, false);
            lg.layer = MapOnlyLayer;
            line = lg.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 5f;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.TransformZ;
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // lie flat, seen from above
            line.material = MaterialLibrary.Neon(new Color(1f, 0.3f, 0.68f), "route");
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            flag = MeshFactory.Beacon(transform, "WaypointBeacon", new Color(0.72f, 0.35f, 1f), 2.2f, 22f);
            flag.SetActive(false);

            GameObject cg = new GameObject("NavCanvas");
            cg.transform.SetParent(transform, false);
            canvas = cg.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler sc = cg.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1600, 900);
            sc.matchWidthOrHeight = 0.5f;
            panel = UIFactory.Panel(cg.transform, "Nav", new Color(0.06f, 0.07f, 0.12f, 0.92f), 10f);
            panel.anchorMin = panel.anchorMax = new Vector2(0, 0);
            panel.pivot = new Vector2(0, 0);
            panel.anchoredPosition = new Vector2(24, GInput.Mobile ? 210 : 274);
            panel.sizeDelta = new Vector2(240, 62);
            Image tag = UIFactory.Img(panel, "Tag", UIFactory.White, new Color(0.72f, 0.35f, 1f));
            RectTransform tr = tag.rectTransform; tr.anchorMin = new Vector2(1, 0); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(1, 0.5f); tr.sizeDelta = new Vector2(62, 0); tr.anchoredPosition = Vector2.zero;
            arrowText = UIFactory.Label(tag.transform, "Arrow", "↑", 34, Color.white, TextAnchor.MiddleCenter, UITheme.Display);
            Stretch(arrowText.rectTransform);
            turnText = UIFactory.Label(panel, "Turn", "", 19, Color.white, TextAnchor.UpperLeft, UITheme.Display);
            SetRect(turnText.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-70, -6));
            distText = UIFactory.Label(panel, "Dist", "", 16, new Color(0.85f, 0.85f, 0.95f), TextAnchor.LowerLeft);
            SetRect(distText.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(14, 6), new Vector2(-70, 0));
            panel.gameObject.SetActive(false);
            // the player's own camera never draws the route line
            if (Camera.main != null) Camera.main.cullingMask &= ~(1 << MapOnlyLayer);
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
        static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax) { rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax; }

        void Update()
        {
            GameManager g = GameManager.I;
            if (!qaDone && g != null && g.Player != null && g.Phase == GamePhase.Playing && OrtakoyMap.PlayerInside && g.Player.transform.position.z < -3000f && (qaWait += Time.unscaledDeltaTime) > 2f)
            {
                qaDone = true;
                foreach (string arg in System.Environment.GetCommandLineArgs())
                    if (arg.StartsWith("-vcWaypoint=")) { string[] v = arg.Substring(12).Split(','); float x = float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture), z = float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture); Set(OrtakoyMap.Offset + new Vector3(x, OrtakoyMap.I.Height(x, z), z)); }
            }
            if (!has || g == null || g.Player == null || g.Phase == GamePhase.Menu) { if (panel != null && panel.gameObject.activeSelf) panel.gameObject.SetActive(false); return; }
            EnsureVisuals();
            if (route.Count == 0) Debug.Log("[Waypoint] tick player=" + g.Player.transform.position + " phase=" + g.Phase);
            if (Camera.main != null) Camera.main.cullingMask &= ~(1 << MapOnlyLayer);
            Vector3 pp = g.Player.transform.position;
            Vector3 flat = target - pp; flat.y = 0f;
            if (flat.magnitude < 12f)
            {
                g.Notify("Hedefe vardın.", UITheme.Good);
                Clear();
                return;
            }
            replan -= Time.unscaledDeltaTime;
            if (replan <= 0f)
            {
                replan = 1.2f;
                Plan(pp);
                line.positionCount = route.Count;
                for (int i = 0; i < route.Count; i++) line.SetPosition(i, route[i] + Vector3.up * 1.5f);
            }
            flag.SetActive(true);
            flag.transform.position = target;
            UpdatePanel(pp);
        }

        void UpdatePanel(Vector3 pp)
        {
            panel.gameObject.SetActive(true);
            float total = RouteLength(pp);
            Remaining = total;
            // next turn: first route corner sharper than 35°
            string turn = "Düz devam et", arrow = "↑"; float toTurn = total;
            float acc = 0f; Vector3 prev = pp;
            for (int i = 0; i + 1 < route.Count; i++)
            {
                Vector3 a = route[i], b = route[i + 1];
                acc += Vector3.Distance(new Vector3(prev.x, 0, prev.z), new Vector3(a.x, 0, a.z)); prev = a;
                if (i == 0) continue;
                Vector3 d0 = route[i] - route[i - 1], d1 = b - a; d0.y = 0; d1.y = 0;
                if (d0.sqrMagnitude < 0.5f || d1.sqrMagnitude < 0.5f) continue;
                float ang = Vector3.SignedAngle(d0, d1, Vector3.up);
                if (Mathf.Abs(ang) < 35f) continue;
                if (acc > 400f) break;
                turn = Mathf.Abs(ang) > 150f ? "U dönüşü yap" : ang > 0 ? "Sağa dön" : "Sola dön";
                arrow = Mathf.Abs(ang) > 150f ? "↶" : ang > 0 ? "↱" : "↰";
                toTurn = acc;
                break;
            }
            turnText.text = turn + (turn == "Düz devam et" ? "" : "  ·  " + Meters(toTurn));
            distText.text = "Hedef  " + Meters(total);
            arrowText.text = arrow;
        }

        static string Meters(float m) { return m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : (Mathf.RoundToInt(m / 10f) * 10) + " m"; }

        float RouteLength(Vector3 pp)
        {
            float s = 0f; Vector3 prev = pp;
            foreach (Vector3 p in route) { s += Vector3.Distance(new Vector3(prev.x, 0, prev.z), new Vector3(p.x, 0, p.z)); prev = p; }
            return s;
        }

        // ------------------------------------------------------------------ routing

        void Plan(Vector3 from)
        {
            route.Clear();
            if (Straight) { route.Add(from); route.Add(target); return; }
            if (NomiCity.On) { if (!NomiCity.FindRoute(from, target, route)) { route.Clear(); route.Add(from); route.Add(target); } return; }
            if (OrtakoyMap.PlayerInside && OrtakoyMap.I != null && OrtakoyMap.I.FindRoute(from, target, route)) return;
            if (!OrtakoyMap.PlayerInside && RoadGraph.Route(from, target, route)) return;
            route.Clear();
            if (!OrtakoyMap.PlayerInside && ViceRoute(from, target, route)) return;
            route.Add(from); route.Add(target);
        }

        /// <summary>Vice City streets are a 60 m grid: A* over the junctions.</summary>
        static bool ViceRoute(Vector3 from, Vector3 to, List<Vector3> outPts)
        {
            int ai = Mathf.Clamp(Mathf.RoundToInt(from.x / 60f), -8, 8), aj = Mathf.Clamp(Mathf.RoundToInt(from.z / 60f), -8, 8);
            int bi = Mathf.Clamp(Mathf.RoundToInt(to.x / 60f), -8, 8), bj = Mathf.Clamp(Mathf.RoundToInt(to.z / 60f), -8, 8);
            outPts.Add(from);
            // L-shaped Manhattan route through the grid, longer leg first
            int i = ai, j = aj;
            outPts.Add(new Vector3(i * 60f, 0.05f, j * 60f));
            bool xFirst = Mathf.Abs(bi - ai) >= Mathf.Abs(bj - aj);
            if (xFirst) { while (i != bi) { i += i < bi ? 1 : -1; outPts.Add(new Vector3(i * 60f, 0.05f, j * 60f)); } while (j != bj) { j += j < bj ? 1 : -1; outPts.Add(new Vector3(i * 60f, 0.05f, j * 60f)); } }
            else { while (j != bj) { j += j < bj ? 1 : -1; outPts.Add(new Vector3(i * 60f, 0.05f, j * 60f)); } while (i != bi) { i += i < bi ? 1 : -1; outPts.Add(new Vector3(i * 60f, 0.05f, j * 60f)); } }
            outPts.Add(to);
            return true;
        }
    }
}
