using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Stunt jumps (back in 4.0): neon ramps on the beach. Hit one fast in a car, time slows while you fly, land on your
    /// wheels for a cash bonus (bigger the first time). Only these ramps may throw a car high: the vehicle's normal
    /// "no launching" cap is lifted for the jumping car until it lands.
    /// </summary>
    public class StuntJumps : MonoBehaviour
    {
        class Ramp { public Transform t; public int index; public bool done; }

        readonly List<Ramp> ramps = new List<Ramp>();
        static Vehicle jumper;
        static float launchTime;
        bool airborne;
        static StuntJumps inst;
        /// <summary>6.0: a ramp for a story mission; destroying it takes it away again.</summary>
        public static Transform StoryRamp(Vector3 pos, float yaw)
        {
            Transform t = inst.MakeRamp(pos, yaw); inst.ramps.RemoveAll(r => r.t == null); inst.ramps.Add(new Ramp { t = t, index = 90, done = true }); return t;
        }
        int seen = -1;
        float airTime, maxHeight;
        Vector3 takeoff;
        Ramp current;

        /// <summary>The car that just left a stunt ramp may fly: Vehicle skips its vertical speed cap for it.</summary>
        public static bool Exempt(Vehicle v) { return v != null && v == jumper && Time.time - launchTime < 8f; }

        public void Build()
        {
            inst = this;
            // along the beach, heading north and south over open sand
            Vector3[] spots = { new Vector3(575f, 0f, -420f), new Vector3(625f, 0f, -260f), new Vector3(660f, 0f, -60f), new Vector3(600f, 0f, 60f), new Vector3(560f, 0f, -150f) };
            float[] yaws = { 0f, 180f, 0f, 180f, 0f };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 p = spots[i];
                RaycastHit hit;
                if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out hit, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
                ramps.Add(new Ramp { t = MakeRamp(p, yaws[i]), index = i, done = SlotPrefs.GetInt("vc_stunt_" + i, 0) == 1 });
            }
            seen = SlotPrefs.Version;
        }

        Transform MakeRamp(Vector3 pos, float yaw)
        {
            GameObject go = new GameObject("StuntRamp");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            float w = 5.5f, l = 10f, h = 2.8f;
            // wedge: rises along +Z
            Vector3[] v =
            {
                new Vector3(-w / 2, 0, 0), new Vector3(w / 2, 0, 0), new Vector3(w / 2, 0, l), new Vector3(-w / 2, 0, l),
                new Vector3(-w / 2, h, l), new Vector3(w / 2, h, l)
            };
            Mesh m = new Mesh { name = "RampWedge" };
            // flat-shaded copy so every face lights correctly
            List<Vector3> verts = new List<Vector3>(); List<int> tris = new List<int>();
            int[] faces = { 1, 5, 2, /*right side*/ 0, 3, 4, /*left side*/ 0, 4, 5, 0, 5, 1, /*slope*/ 3, 2, 5, 3, 5, 4, /*back*/ 0, 1, 2, 0, 2, 3 /*bottom*/ };
            for (int i = 0; i < faces.Length; i++) { verts.Add(v[faces[i]]); tris.Add(i); }
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Cloth(new Color(0.85f, 0.45f, 0.15f));
            MeshCollider mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = m; mc.convex = true;
            // neon chevrons on the slope + edge strips
            Material neon = MaterialLibrary.Neon(new Color(1f, 0.25f, 0.65f), "stunt_neon");
            float ang = Mathf.Atan2(h, l) * Mathf.Rad2Deg;
            for (int i = 0; i < 3; i++)
            {
                float z = l * (0.25f + i * 0.25f), y = h * (z / l) + 0.03f;
                GameObject c = MeshFactory.Box(go.transform, "Chevron", new Vector3(0f, y, z), new Vector3(w * 0.6f, 0.04f, 0.35f), neon, false, false);
                c.transform.localRotation = Quaternion.Euler(-ang, 0f, 0f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject e = MeshFactory.Box(go.transform, "Edge", new Vector3(s * (w / 2f - 0.1f), h * 0.5f + 0.05f, l * 0.5f), new Vector3(0.15f, 0.08f, Mathf.Sqrt(l * l + h * h)), neon, false, false);
                e.transform.localRotation = Quaternion.Euler(-ang, 0f, 0f);
            }
            return go.transform;
        }

        void Update()
        {
            if (seen != SlotPrefs.Version) { seen = SlotPrefs.Version; foreach (Ramp r in ramps) if (r.index < 90) r.done = SlotPrefs.GetInt("vc_stunt_" + r.index, 0) == 1; }
            GameManager g = GameManager.I;
            Vehicle v = g != null && g.Player != null ? g.Player.CurrentVehicle : null;
            if (v == null || v.def == null || v.def.boat)
            {
                if (airborne) EndJump(false, null);
                return;
            }
            if (!airborne)
            {
                if (v.SpeedKmh < 50f) return;
                for (int i = 0; i < ramps.Count; i++)
                {
                    if (ramps[i].t == null) continue;
                    Vector3 lp = ramps[i].t.InverseTransformPoint(v.transform.position);
                    if (Mathf.Abs(lp.x) < 3.5f && lp.z > -4f && lp.z < 11.5f && lp.y < 4.5f && Vector3.Dot(v.transform.forward, ramps[i].t.forward) > 0.6f)
                    {
                        jumper = v; launchTime = Time.time; current = ramps[i];
                        takeoff = v.transform.position; airTime = 0f; maxHeight = 0f;
                        airborne = true;
                        break;
                    }
                }
                return;
            }
            if (v != jumper) { EndJump(false, null); return; }
            airTime += Time.unscaledDeltaTime;
            bool grounded = Physics.Raycast(v.transform.position + Vector3.up * 0.4f, Vector3.down, 1.3f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore);
            float height = v.transform.position.y - takeoff.y;
            if (height > maxHeight) maxHeight = height;
            if (!grounded && airTime > 0.25f && !g.OnlineMode && Time.timeScale > 0.6f) Time.timeScale = 0.55f;
            if (grounded && airTime > 0.7f) EndJump(Vector3.Dot(v.transform.up, Vector3.up) > 0.6f, v);
            else if (airTime > 7f) EndJump(false, v);
        }

        void EndJump(bool landed, Vehicle v)
        {
            airborne = false;
            jumper = null;
            if (Time.timeScale < 0.99f && GameManager.I != null && !GameManager.I.OnlineMode && GameManager.I.Phase == GamePhase.Playing) Time.timeScale = 1f;
            if (v == null || current == null || GameManager.I == null) return;
            Vector3 d = v.transform.position - takeoff; d.y = 0f;
            int metres = Mathf.RoundToInt(d.magnitude);
            if (landed && metres > 15)
            {
                int reward = current.done ? 150 : 750;
                if (!current.done) { current.done = true; SlotPrefs.SetInt("vc_stunt_" + current.index, 1); }
                GameManager.I.AddMoney(reward, true);
                GameManager.I.Notify("STUNT JUMP  ·  " + metres + " m  ·  +" + UIFactory.Money(reward), UITheme.Pink);
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.6f);
            }
            else if (metres > 10) GameManager.I.Notify("Stunt başarısız · tekerleklerin üstüne düşmelisin", UITheme.Muted);
            current = null;
        }
    }
}
