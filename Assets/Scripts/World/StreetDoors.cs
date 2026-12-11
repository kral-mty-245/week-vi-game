using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 5.0: real shop doors. A framed door (dark frame, tinted glass panel, metal handle) on a hinge; it swings open on
    /// its own when the player (on foot) comes within a couple of metres and closes again behind them.
    /// </summary>
    public class StreetDoors : MonoBehaviour
    {
        class DoorInfo { public Transform hinge; public Collider panel; public float angle, target; }

        static readonly List<DoorInfo> doors = new List<DoorInfo>();
        static StreetDoors inst;
        static Material frameMat, glassMat, handleMat;
        float scan;

        /// <summary>Builds a door at <paramref name="pos"/> (ground level) facing -Z of <paramref name="parent"/>'s space.</summary>
        public static Transform Build(Transform parent, Vector3 pos, float width = 1.2f, float height = 2.6f)
        {
            if (frameMat == null)
            {
                frameMat = MaterialLibrary.CarPaint(new Color(0.12f, 0.12f, 0.13f));
                glassMat = MaterialLibrary.Glass("ShopDoorGlass", new Color(0.25f, 0.45f, 0.6f, 0.75f), 0.95f);
                handleMat = MaterialLibrary.Metal;
            }
            float ft = 0.09f;
            MeshFactory.Box(parent, "DoorFrameL", pos + new Vector3(-width * 0.5f - ft * 0.5f, height * 0.5f, 0f), new Vector3(ft, height, 0.16f), frameMat);
            MeshFactory.Box(parent, "DoorFrameR", pos + new Vector3(width * 0.5f + ft * 0.5f, height * 0.5f, 0f), new Vector3(ft, height, 0.16f), frameMat);
            MeshFactory.Box(parent, "DoorFrameT", pos + new Vector3(0f, height + ft * 0.5f, 0f), new Vector3(width + ft * 2f, ft, 0.16f), frameMat);

            GameObject hinge = new GameObject("DoorHinge");
            hinge.transform.SetParent(parent, false);
            hinge.transform.localPosition = pos + new Vector3(-width * 0.5f, 0f, 0f);
            Transform h = hinge.transform;
            GameObject panel = MeshFactory.Box(h, "Door", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width - 0.04f, height - 0.04f, 0.06f), glassMat);
            MeshFactory.Box(h, "DoorRail", new Vector3(width * 0.5f, height * 0.5f, -0.04f), new Vector3(width - 0.04f, 0.12f, 0.03f), frameMat);
            MeshFactory.Box(h, "DoorKick", new Vector3(width * 0.5f, 0.15f, 0f), new Vector3(width - 0.04f, 0.3f, 0.07f), frameMat);
            MeshFactory.Box(h, "DoorHandle", new Vector3(width * 0.85f, height * 0.42f, -0.08f), new Vector3(0.04f, 0.45f, 0.04f), handleMat);
            foreach (Collider c in h.GetComponentsInChildren<Collider>()) if (c.gameObject != panel) Destroy(c);

            doors.Add(new DoorInfo { hinge = h, panel = panel.GetComponent<Collider>() });
            if (inst == null) inst = new GameObject("StreetDoors").AddComponent<StreetDoors>();
            return h;
        }

        /// <summary>Opens the door nearest to a point at once (used when walking in through a shop entrance).</summary>
        public static void OpenNear(Vector3 p)
        {
            DoorInfo best = null; float bd = 16f;
            foreach (DoorInfo d in doors) { if (d.hinge == null) continue; float s = (d.hinge.position - p).sqrMagnitude; if (s < bd) { bd = s; best = d; } }
            if (best != null) best.target = 100f;
        }

        void Update()
        {
            scan -= Time.deltaTime;
            Vector3 pp = Vector3.zero; bool onFoot = false;
            GameManager g = GameManager.I;
            if (g != null && g.Player != null) { pp = g.Player.transform.position; onFoot = g.Player.CurrentVehicle == null; }
            bool rescan = scan <= 0f;
            if (rescan) scan = 0.2f;
            for (int i = doors.Count - 1; i >= 0; i--)
            {
                DoorInfo d = doors[i];
                if (d.hinge == null) { doors.RemoveAt(i); continue; }
                if (rescan)
                {
                    Vector3 c = d.hinge.position + d.hinge.right * 0.6f;
                    float dist = Vector3.Distance(new Vector3(c.x, 0f, c.z), new Vector3(pp.x, 0f, pp.z));
                    bool want = onFoot && dist < 2.6f && Mathf.Abs(pp.y - c.y) < 3f;
                    if (want && d.target < 1f && AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Door, c, 0.55f, 1.1f);
                    d.target = want ? 100f : (dist > 3.4f ? 0f : d.target);
                }
                if (Mathf.Abs(d.angle - d.target) > 0.05f)
                {
                    float prev = d.angle;
                    d.angle = Mathf.MoveTowards(d.angle, d.target, (d.target > d.angle ? 260f : 160f) * Time.deltaTime);
                    d.hinge.Rotate(0f, -(d.angle - prev), 0f, Space.Self);   // swings outwards, towards the street
                    if (d.panel != null) d.panel.enabled = d.angle < 30f;
                }
            }
        }
    }
}
