using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: bicycle, electric scooter and skateboard: no engine, the rider pedals or stands, the board jumps.</summary>
    public static class SmallRides
    {
        public static bool Is(string id) { return id == "bicycle" || id == "escooter" || id == "skate"; }
        public static bool Stands(string id) { return id == "escooter" || id == "skate"; }
        public static Vector3 Seat(string id) { return id == "skate" ? new Vector3(0f, 0.13f, 0f) : id == "escooter" ? new Vector3(0f, 0.15f, -0.12f) : new Vector3(0f, -0.02f, -0.22f); }
        static float crank, air, spin; static bool flip; static int tricks; static Vehicle last;

        public static bool Build(Transform root, VehicleDef def)
        {
            if (!Is(def.id)) return false; Color dark = new Color(0.05f, 0.05f, 0.06f), steel = new Color(0.75f, 0.77f, 0.8f); CarMesh m = new CarMesh(); List<WheelVisual> w = new List<WheelVisual>();
            if (def.id == "bicycle")
            {
                Vector3 bb = new Vector3(0f, 0.3f, -0.08f), seat = new Vector3(0f, 0.82f, -0.25f), neck = new Vector3(0f, 0.8f, 0.38f), rear = new Vector3(0f, 0.34f, -0.52f), front = new Vector3(0f, 0.34f, 0.54f);
                m.Look(def.color, 0f, 0.3f, 0.7f).Tube(bb, seat, 0.02f).Tube(bb, neck, 0.024f).Tube(seat - Vector3.up * 0.06f, neck, 0.02f); foreach (float s in new[] { -0.05f, 0.05f }) m.Tube(rear + Vector3.right * s, bb, 0.011f).Tube(rear + Vector3.right * s, seat - Vector3.up * 0.08f, 0.01f).Tube(front + Vector3.right * s, neck, 0.014f);
                m.Look(dark, 0f, 0f, 0.3f).Box(new Vector3(0f, 0.89f, -0.28f), new Vector3(0.15f, 0.05f, 0.26f)).Tube(new Vector3(-0.28f, 1.02f, 0.36f), new Vector3(0.28f, 1.02f, 0.36f), 0.014f); m.Look(steel, 0f, 0.8f, 0.7f).Tube(neck, new Vector3(0f, 1.02f, 0.36f), 0.015f).Tube(seat, seat + Vector3.up * 0.06f, 0.015f).Ring(0.03f, 0.05f, 0.09f, 0f);
                Wheel(root, front, 0.34f, true, w); Wheel(root, rear, 0.34f, false, w);
            }
            else if (def.id == "escooter")
            {
                m.Look(dark, 0f, 0.2f, 0.4f).Box(new Vector3(0f, 0.11f, -0.05f), new Vector3(0.17f, 0.06f, 0.72f)); m.Look(def.color, 0f, 0.3f, 0.7f).Tube(new Vector3(0f, 0.12f, 0.42f), new Vector3(0f, 1.08f, 0.32f), 0.022f).Tube(new Vector3(0f, 0.12f, 0.3f), new Vector3(0f, 0.2f, 0.43f), 0.025f); m.Look(dark, 0f, 0f, 0.3f).Tube(new Vector3(-0.24f, 1.08f, 0.32f), new Vector3(0.24f, 1.08f, 0.32f), 0.016f);
                m.Look(Color.white, 0f, 0f, 0.8f).Box(new Vector3(0f, 0.98f, 0.37f), new Vector3(0.06f, 0.05f, 0.04f)); Wheel(root, new Vector3(0f, 0.11f, 0.46f), 0.11f, true, w); Wheel(root, new Vector3(0f, 0.11f, -0.46f), 0.11f, false, w);
            }
            else
            {
                m.Look(def.color, 0f, 0f, 0.4f).Box(new Vector3(0f, 0.105f, 0f), new Vector3(0.21f, 0.018f, 0.56f)); foreach (float s in new[] { -1f, 1f }) m.Box(new Vector3(0f, 0.125f, s * 0.34f), new Vector3(0.2f, 0.018f, 0.15f), Quaternion.Euler(s * -17f, 0f, 0f)); m.Look(steel, 0f, 0.8f, 0.6f); foreach (float s in new[] { -1f, 1f }) m.Tube(new Vector3(-0.1f, 0.05f, s * 0.22f), new Vector3(0.1f, 0.05f, s * 0.22f), 0.012f);
                m.Look(new Color(0.95f, 0.9f, 0.75f), 0f, 0f, 0.4f); foreach (float s in new[] { -1f, 1f }) foreach (float x in new[] { -1f, 1f }) m.Tube(new Vector3(x * 0.07f, 0.03f, s * 0.22f), new Vector3(x * 0.11f, 0.03f, s * 0.22f), 0.03f, 12);
            }
            GameObject g = new GameObject("Govde"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m.Make(def.id); g.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white); root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = w; return true;
        }
        static void Wheel(Transform root, Vector3 at, float r, bool front, List<WheelVisual> list)
        {
            Transform p = new GameObject("WheelPivot").transform; p.SetParent(root, false); p.localPosition = at; GameObject s = new GameObject("Wheel"); s.transform.SetParent(p, false); CarMesh m = new CarMesh(); m.Look(new Color(0.03f, 0.03f, 0.03f), 0f, 0f, 0.2f); int n = 20;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n; float q = r - 0.018f; m.Tube(new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * q, new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)) * q, 0.018f, 6); }
            m.Look(new Color(0.75f, 0.77f, 0.8f), 0f, 0.8f, 0.7f).Tube(Vector3.left * 0.04f, Vector3.right * 0.04f, 0.02f); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; m.Tube(Vector3.zero, new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * (r - 0.02f), 0.003f, 3); }
            s.AddComponent<MeshFilter>().sharedMesh = m.Make("Teker"); s.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white); list.Add(new WheelVisual { pivot = p, spin = s.transform, front = front });
        }

        static Vehicle rented;
        public static void Rent(string id, float price)
        {
            GameManager g = GameManager.I; PlayerController p = g.Player; if (g.InVehicle || WeatherSystem.PlayerIndoors) { g.Notify("Bunu sokakta, yayayken yapabilirsin.", UITheme.Muted); return; } if (g.OnlineMode) { g.Notify("Şimdilik yalnızca tek kişilik oyunda.", UITheme.Muted); return; }
            Vector3 at = p.transform.position + p.transform.right * 1.3f; RaycastHit h; if (Physics.CheckSphere(at + Vector3.up, 0.5f, ~(1 << 2), QueryTriggerInteraction.Ignore) || !Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out h, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { g.Notify("Burada yer yok, biraz açığa geç.", UITheme.Amber); return; }
            if (price > 0f && !g.SpendMoney(price)) { g.Notify("Paran yetmiyor.", UITheme.Bad); return; } if (rented != null && rented.driver == null) Object.Destroy(rented.gameObject);
            rented = VehicleFactory.Spawn(id, h.point + Vector3.up * 0.1f, p.transform.eulerAngles.y); if (rented != null) { rented.claimed = rented.unlocked = true; g.Notify(rented.def.name + " yanında. Binmek için yaklaş.", UITheme.Good); }
        }

        /// <summary>Called by the vehicle: jump and tricks with the skateboard.</summary>
        public static void Drive(Vehicle v, ref float steer, ref float brake)
        {
            if (v.def.id != "skate") return; if (last != v) { last = v; air = spin = 0f; flip = false; tricks = 0; } brake = 0f; bool ground = Physics.Raycast(v.transform.position + Vector3.up * 0.3f, Vector3.down, 0.55f, ~((1 << 2) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore);
            Transform b = v.GetComponentInChildren<MeshRenderer>() != null ? Find(v.transform) : null;
            if (ground && air > 0.15f) { if (b != null) b.localRotation = Quaternion.identity; if (tricks > 0) { GameManager.I.AddMoney(tricks * 15f); GameManager.I.Notify("KICKFLIP x" + tricks + "  ·  +$" + tricks * 15, UITheme.Pink); } air = 0f; tricks = 0; flip = false; spin = 0f; }
            if (ground && GInput.GetKeyDown(KeyCode.Space)) { Vector3 q = v.rb.linearVelocity; q.y = 4.6f; v.rb.linearVelocity = q; air = 0.01f; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Footstep, 0.6f, 1.3f); return; }
            if (ground) return; air += Time.deltaTime; if (!flip && air > 0.08f && GInput.GetKeyDown(KeyCode.Space)) { flip = true; spin = 0f; }
            if (flip && b != null) { spin += 900f * Time.deltaTime; b.localRotation = Quaternion.Euler(0f, 0f, spin); if (spin >= 360f) { flip = false; tricks++; b.localRotation = Quaternion.identity; } }
        }
        static Transform Find(Transform t) { foreach (Transform c in t.GetComponentsInChildren<Transform>()) if (c.name == "Govde") return c; return null; }

        /// <summary>Legs and arms of the player on one of these, after the clip and before the skin follows.</summary>
        public static void Pose(CharacterRig rig)
        {
            StreetPlus.Arm(rig);
            PlayerController p = GameManager.I != null ? GameManager.I.Player : null; if (p == null || p.Avatar != rig || p.CurrentVehicle == null || !Is(p.CurrentVehicle.def.id)) return; string id = p.CurrentVehicle.def.id; float sp = p.CurrentVehicle.SpeedKmh;
            if (id == "bicycle")
            {
                crank += Time.deltaTime * Mathf.Clamp(sp, 0f, 30f) * 14f * (Mathf.Abs(p.CurrentVehicle.Throttle) > 0.05f ? 1f : 0f); for (int i = 0; i < 2; i++) { float a = (crank + i * 180f) * Mathf.Deg2Rad; Transform l = i == 0 ? rig.legL : rig.legR, k = i == 0 ? rig.kneeL : rig.kneeR; if (l != null) l.localRotation = Quaternion.Euler(-52f - 22f * Mathf.Sin(a), 0f, 0f); if (k != null) k.localRotation = Quaternion.Euler(66f + 26f * Mathf.Sin(a + 0.6f), 0f, 0f); } return;
            }
            float bend = id == "skate" ? 26f + (air > 0f ? 22f : 0f) : 6f; foreach (Transform l in new[] { rig.legL, rig.legR }) if (l != null) l.localRotation = Quaternion.Euler(-bend, 0f, l == rig.legL ? -8f : 8f); foreach (Transform k in new[] { rig.kneeL, rig.kneeR }) if (k != null) k.localRotation = Quaternion.Euler(bend * 1.8f, 0f, 0f);
            foreach (Transform a in new[] { rig.armL, rig.armR }) if (a != null) a.localRotation = id == "skate" ? Quaternion.Euler(0f, 0f, a == rig.armL ? -55f : 55f) : Quaternion.Euler(-58f, 0f, a == rig.armL ? 6f : -6f);
        }
    }
}
