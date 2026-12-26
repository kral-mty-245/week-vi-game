using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: from three stars the police close the street ahead: two cars across it and a spike strip. At sea police launches follow. Offline only.</summary>
    public class RoadBlock : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject g = new GameObject("RoadBlock"); DontDestroyOnLoad(g); g.AddComponent<RoadBlock>(); }
        static float next; static bool qa; readonly List<Vehicle> cars = new List<Vehicle>(); GameObject strip; bool burst; float until; readonly List<SeaCop> boats = new List<SeaCop>(); float boat;
        public static void QaNow() { qa = true; next = 0f; }

        void Update()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.Phase != GamePhase.Playing || g.OnlineMode || StoryMode.On) { Clear(); Sink(); return; } Vehicle v = g.Player.CurrentVehicle; Sea(g, v);
            if (strip != null)
            {
                if (v != null && !burst) { Vector3 l = strip.transform.InverseTransformPoint(v.transform.position); if (Mathf.Abs(l.x) < 5.4f && Mathf.Abs(l.z) < v.def.length * 0.5f + 0.4f && Mathf.Abs(l.y) < 2.5f) { burst = true; if (!SmallRides.Is(v.def.id) && !v.isTank) { for (int i = 0; i < 4; i++) v.BurstTyre(i); g.Notify("Çivili barikat! Lastikler patladı.", UITheme.Bad); } } }
                if (Time.time > until || (strip.transform.position - g.Player.transform.position).sqrMagnitude > 260f * 260f || g.Wanted == 0) Clear(); return;
            }
            if (!qa && g.Wanted < 3 || v == null || v.def.boat || v.air != null || Time.time < next || !qa && v.SpeedKmh < 35f) return; next = Time.time + 6f; Vector3 at; float yaw; Vector3 p = v.transform.position + v.transform.forward * (qa ? 45f : 135f);
            if (!StreetSpot.Lane(p, out at, out yaw) || (at - p).sqrMagnitude > 900f) return; if (Mathf.Abs(Mathf.DeltaAngle(yaw, v.transform.eulerAngles.y)) > 90f) yaw += 180f; if (Mathf.Abs(Mathf.DeltaAngle(yaw, v.transform.eulerAngles.y)) > 40f) return;
            RaycastHit h; if (!Physics.Raycast(at + Vector3.up * 4f, Vector3.down, out h, 9f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer) | (1 << Pedestrian.PedestrianLayer)), QueryTriggerInteraction.Ignore)) return; at.y = h.point.y; Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            foreach (float x in new[] { -4.6f, 1.6f }) { Vector3 c = at + q * new Vector3(x, 0.15f, 11f); if (Physics.CheckBox(c + Vector3.up * 1.2f, new Vector3(2.3f, 0.7f, 1.1f), q, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue; Vehicle k = VehicleFactory.Spawn("police", c, yaw + (x < 0f ? 82f : -82f), true); if (k != null) cars.Add(k); if (g.Npcs != null) g.Npcs.SpawnPoliceAt(at + q * new Vector3(x, 0.3f, 14f)); }
            if (cars.Count == 0) return; strip = new GameObject("Civi"); strip.transform.SetPositionAndRotation(at + Vector3.up * 0.03f, q); CarMesh m = new CarMesh(); m.Look(new Color(0.08f, 0.08f, 0.09f), 0f, 0.3f, 0.4f).Box(new Vector3(-1.5f, 0f, 0f), new Vector3(9f, 0.04f, 0.45f)); m.Look(new Color(0.8f, 0.82f, 0.85f), 0f, 0.9f, 0.7f); for (int i = 0; i < 46; i++) m.Tube(new Vector3(-5.9f + i * 0.195f, 0.02f, i % 2 == 0 ? 0.1f : -0.1f), new Vector3(-5.9f + i * 0.195f, 0.11f, i % 2 == 0 ? 0.12f : -0.12f), 0.012f, 4);
            strip.AddComponent<MeshFilter>().sharedMesh = m.Make("Civi"); strip.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white); burst = false; until = Time.time + 45f; next = Time.time + (qa ? 9999f : 38f); qa = false; g.Notify("Polis ileride yolu kapattı!", UITheme.Bad); Debug.Log("[RoadBlock] " + cars.Count + " araba " + at);
        }
        void Clear() { if (strip != null) { Destroy(strip.GetComponent<MeshFilter>().sharedMesh); Destroy(strip); } strip = null; foreach (Vehicle c in cars) if (c != null && c.driver == null) Destroy(c.gameObject); cars.Clear(); }

        // ---- at sea
        static bool Dry(Vector3 q) { q.y = 3f; foreach (RaycastHit h in Physics.RaycastAll(q, Vector3.down, 3.4f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) if (h.point.y > 0.3f && h.collider.attachedRigidbody == null) return true; return false; }
        void Sink() { foreach (SeaCop c in boats) if (c != null) Destroy(c.gameObject); boats.Clear(); }
        void Sea(GameManager g, Vehicle v)
        {
            boats.RemoveAll(c => c == null || c.IsDead); bool on = g.Wanted > 0 && v != null && v.def.boat && !Ferry.Stolen; if (!on) { if (boats.Count > 0 && (g.Wanted == 0 || v == null)) Sink(); return; } float dt = Time.deltaTime;
            if (boats.Count < Mathf.Min(3, g.Wanted) && Time.time > boat) { boat = Time.time + 7f; int slot = 0; while (boats.Exists(c => c.slot == slot)) slot++; for (int k = 0; k < 12; k++) { Vector3 at = v.transform.position + Quaternion.Euler(0f, 180f + Random.Range(-80f, 80f), 0f) * v.transform.forward * Random.Range(80f, 130f); at.y = 0.3f; if (Dry(at) || Dry(at + Vector3.right * 6f) || Dry(at - Vector3.right * 6f)) continue; boats.Add(Ferry.Boat(at, v.transform.rotation, slot)); if (boats.Count == 1) g.Notify("Deniz polisi peşinde!", UITheme.Bad); break; } }
            foreach (SeaCop c in boats)
            {
                Transform t = c.transform; Vector3 to = v.transform.TransformPoint(new Vector3((c.slot - 1) * 9f, 0f, -11f)), d = to - t.position; d.y = 0f; c.vel = Vector3.MoveTowards(c.vel, d.normalized * Mathf.Min(24f, d.magnitude * 0.9f), dt * 12f); Vector3 p = t.position + c.vel * dt; p.y = 0.25f + 0.12f * Mathf.Sin(Time.time * 2.1f + c.slot); if (Dry(p + c.vel.normalized * 4f)) c.vel *= 0.5f; else t.position = p;
                Vector3 f = c.vel.magnitude > 2f ? c.vel : v.transform.position - t.position; c.yaw = Mathf.MoveTowardsAngle(c.yaw, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, dt * 110f); t.rotation = Quaternion.Euler(-Mathf.Min(6f, c.vel.magnitude * 0.3f), c.yaw, 0f); float far = Vector3.Distance(t.position, v.transform.position); if (far < 70f) g.KeepWanted();
                if (far > 55f || Time.time < c.shot || g.Wanted < 2) continue; c.shot = Time.time + Random.Range(1.5f, 3f); Vector3 a = t.position + Vector3.up * 2f, aim = v.transform.position + Vector3.up; bool hit = Random.value < 0.16f; if (!hit) aim += Random.onUnitSphere * 2f; VFX.Tracer(a, aim, new Color(1f, 0.7f, 0.3f)); if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.GunPistol, a, 0.6f); if (hit) g.DamagePlayer(6f, "polis");
            }
        }
    }
}
