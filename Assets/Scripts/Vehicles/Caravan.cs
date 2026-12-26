using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.7: a motor home: drives like a van, and on foot at its side door one can go in, sleep, eat and get out again where it stands.</summary>
    public class Caravan : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { GameObject g = new GameObject("Caravan"); DontDestroyOnLoad(g); I = g.AddComponent<Caravan>(); }
        public static Caravan I; Vehicle at; GameObject room; bool inside, eyes; static readonly Vector3 Base = new Vector3(2400f, 0f, 2760f);
        static readonly Color white = new Color(0.93f, 0.92f, 0.88f), wood = new Color(0.55f, 0.36f, 0.2f), dark = new Color(0.03f, 0.04f, 0.05f), teal = new Color(0.1f, 0.5f, 0.55f);

        public static bool Build(Transform root, VehicleDef def)
        {
            if (def.id != "caravan") return false; CarMesh m = new CarMesh(); m.Look(white, 0f, 0f, 0.6f).Box(new Vector3(0f, 1.65f, -0.55f), new Vector3(2.3f, 2.3f, 5.2f)).Box(new Vector3(0f, 2.35f, 2.35f), new Vector3(2.2f, 0.85f, 1.1f)).Box(new Vector3(0f, 1.05f, 2.45f), new Vector3(2.1f, 0.95f, 1.3f), Quaternion.Euler(4f, 0f, 0f));
            m.Look(def.color, 0f, 0f, 0.6f).Box(new Vector3(0f, 1.2f, -0.55f), new Vector3(2.32f, 0.16f, 5.22f)).Box(new Vector3(0f, 1.42f, -0.55f), new Vector3(2.32f, 0.06f, 5.22f)); m.Look(dark, 0f, 0.3f, 0.92f).Box(new Vector3(0f, 1.68f, 2.72f), new Vector3(1.95f, 0.62f, 0.08f), Quaternion.Euler(-22f, 0f, 0f)).Box(new Vector3(0f, 2.4f, 2.9f), new Vector3(1.4f, 0.4f, 0.04f));
            foreach (float s in new[] { -1f, 1f }) { m.Look(dark, 0f, 0.3f, 0.92f).Box(new Vector3(s * 1.03f, 1.65f, 2.25f), new Vector3(0.1f, 0.5f, 0.7f)).Box(new Vector3(s * 1.155f, 2.05f, s < 0f ? -0.6f : -2.2f), new Vector3(0.03f, 0.6f, 1.3f)); m.Look(new Color(1f, 0.95f, 0.8f), 0f, 0f, 0.8f).Box(new Vector3(s * 0.8f, 1f, 3.1f), new Vector3(0.32f, 0.2f, 0.06f)); m.Look(new Color(0.75f, 0.05f, 0.05f), 0f, 0f, 0.8f).Box(new Vector3(s * 0.95f, 1.05f, -3.16f), new Vector3(0.16f, 0.4f, 0.04f)); }
            m.Look(new Color(0.8f, 0.8f, 0.77f), 0f, 0f, 0.5f).Box(new Vector3(1.16f, 1.5f, 0.6f), new Vector3(0.03f, 1.85f, 0.75f)); m.Look(dark, 0f, 0.4f, 0.6f).Box(new Vector3(1.18f, 1.5f, 0.32f), new Vector3(0.04f, 0.14f, 0.05f)).Box(new Vector3(0f, 0.5f, 3.1f), new Vector3(2.1f, 0.22f, 0.12f)).Box(new Vector3(0f, 0.5f, -3.15f), new Vector3(2.2f, 0.2f, 0.1f)).Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.9f, 0.25f, 5.8f)); m.Look(teal, 0f, 0f, 0.2f).Tube(new Vector3(1.22f, 2.72f, -2.4f), new Vector3(1.22f, 2.72f, 1.2f), 0.08f);
            GameObject g = new GameObject("Karavan"); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m.Make("Karavan"); g.AddComponent<MeshRenderer>().sharedMaterial = CarModels.Paint(Color.white); List<WheelVisual> w = new List<WheelVisual>();
            foreach (float z in new[] { 2.15f, -1.9f }) foreach (float x in new[] { -0.98f, 0.98f }) VehicleFactory.AddWheel(root, new Vector3(x, 0.38f, z), 0.38f, 0.26f, z > 0f, w); root.gameObject.AddComponent<VehicleWheelHolder>().Wheels = w; return true;
        }

        void LateUpdate()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null || g.Phase != GamePhase.Playing || inside) return; if (g.OnlineMode || StoryMode.On || !g.CanControl || g.IsModalOpen || g.InVehicle || WeatherSystem.PlayerIndoors) return;
            foreach (Vehicle v in Vehicle.All) { if (v == null || v.def == null || v.def.id != "caravan" || v.driver != null || !v.IsAlive || (v.transform.position - g.Player.transform.position).sqrMagnitude > 25f) continue; Vector3 l = v.transform.InverseTransformPoint(g.Player.transform.position); if (l.x < 0.9f || l.x > 2.8f || Mathf.Abs(l.z - 0.6f) > 1.3f) continue; if (g.Hud != null) g.Hud.SetPrompt("[G]  Karavana gir   ·   [E]  direksiyona geç"); if (GInput.GetKeyDown(KeyCode.G)) Enter(v); return; }
        }
        public void QaEnter() { foreach (Vehicle v in Vehicle.All) if (v != null && v.def.id == "caravan") { Enter(v); return; } }
        void Enter(Vehicle v)
        {
            at = v; if (room == null) Room(); room.SetActive(true); inside = true; InteriorManager.I.BeginExternal(v.transform.position, Tick); GameManager.I.Player.Teleport(Base + new Vector3(0.6f, 0.06f, 0.4f), 270f); if (CameraRig.Instance != null) { eyes = CameraRig.Instance.FirstPerson; CameraRig.Instance.FirstPerson = true; CameraRig.Instance.Yaw = 250f; } if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.CarDoor, 0.7f);
        }
        void Exit()
        {
            GameManager g = GameManager.I; Vector3 p = at != null ? at.transform.TransformPoint(new Vector3(1.9f, 0.3f, 0.6f)) : InteriorManager.I.ReturnPosition + Vector3.up; inside = false; InteriorManager.I.EndExternal(); if (CameraRig.Instance != null && !eyes) { CameraRig.Instance.FirstPerson = false; g.Player.Avatar.SetFirstPerson(false); } g.Player.Teleport(p, at != null ? at.transform.eulerAngles.y + 90f : 0f); if (room != null) room.SetActive(false); if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.CarDoor, 0.7f);
        }
        string Tick(bool can, Vector3 p)
        {
            GameManager g = GameManager.I; p -= Base; bool e = can && GInput.GetKeyDown(KeyCode.E);
            if (p.z < -1.2f) { if (e) { if (g.Wanted > 0) g.Notify("Polis peşindeyken uyunmaz!", UITheme.Bad); else { g.HealPlayer(100); if (g.DayNight != null) g.DayNight.SetTime(g.DayNight.TimeOfDay + 8f); g.Notify("8 saat uyudun, dinçsin.", UITheme.Good); } } return "[E]  Yatakta uyu (8 saat, can dolar)"; }
            if (p.z > 1.3f) { if (e) { if (g.SpendMoney(5f)) { g.HealPlayer(30); g.Notify("Menemen yaptın. +30 can", UITheme.Good); } } return "[E]  Mutfakta yemek yap  ·  $5"; }
            if (p.x > 0.35f) { if (e) Exit(); return "[E]  Karavandan çık"; } return "Karavan   ·   arkada yatak, önde mutfak";
        }
        void Room()
        {
            room = new GameObject("KaravanOdasi"); room.transform.position = Base; Transform r = room.transform; Material w = MaterialLibrary.Cloth(white), d = MaterialLibrary.Wood, c = MaterialLibrary.Cloth(teal), k = MaterialLibrary.Metal;
            MeshFactory.Box(r, "Zemin", new Vector3(0f, -0.05f, 0f), new Vector3(2.6f, 0.1f, 6.2f), d, true); MeshFactory.Box(r, "Tavan", new Vector3(0f, 2.35f, 0f), new Vector3(2.6f, 0.1f, 6.2f), w, true); foreach (float s in new[] { -1f, 1f }) { MeshFactory.Box(r, "Duvar", new Vector3(s * 1.3f, 1.15f, 0f), new Vector3(0.1f, 2.4f, 6.2f), w, true); MeshFactory.Box(r, "Uc", new Vector3(0f, 1.15f, s * 3.05f), new Vector3(2.6f, 2.4f, 0.1f), w, true); MeshFactory.Box(r, "Cam", new Vector3(s * 1.24f, 1.5f, -0.9f * s), new Vector3(0.02f, 0.55f, 1.1f), MaterialLibrary.Neon(new Color(0.55f, 0.75f, 0.95f), "karavancam")); }
            MeshFactory.Box(r, "Kapi", new Vector3(1.24f, 1.02f, 0.4f), new Vector3(0.04f, 2f, 0.75f), k); MeshFactory.Box(r, "Yatak", new Vector3(0f, 0.28f, -2.3f), new Vector3(2.4f, 0.55f, 1.4f), d, true); MeshFactory.Box(r, "Dosek", new Vector3(0f, 0.62f, -2.3f), new Vector3(2.3f, 0.16f, 1.35f), w); MeshFactory.Box(r, "Yorgan", new Vector3(0.35f, 0.71f, -2.3f), new Vector3(1.6f, 0.06f, 1.37f), c); MeshFactory.Box(r, "Yastik", new Vector3(-0.9f, 0.76f, -2.3f), new Vector3(0.4f, 0.12f, 0.9f), w);
            MeshFactory.Box(r, "Tezgah", new Vector3(-0.85f, 0.45f, 2.1f), new Vector3(0.75f, 0.9f, 1.7f), c, true); MeshFactory.Box(r, "Ust", new Vector3(-0.85f, 0.92f, 2.1f), new Vector3(0.8f, 0.05f, 1.75f), d); MeshFactory.Box(r, "Ocak", new Vector3(-0.85f, 0.96f, 2.45f), new Vector3(0.5f, 0.03f, 0.55f), MaterialLibrary.Plastic); MeshFactory.Cylinder(r, "Tava", new Vector3(-0.85f, 1.0f, 2.45f), 0.14f, 0.05f, k); MeshFactory.Box(r, "Dolap", new Vector3(-1.05f, 1.95f, 2.1f), new Vector3(0.4f, 0.6f, 1.7f), d); MeshFactory.Box(r, "Buzdolabi", new Vector3(0.9f, 0.8f, 2.65f), new Vector3(0.65f, 1.6f, 0.65f), k, true); MeshFactory.Box(r, "Masa", new Vector3(-0.95f, 0.72f, 0f), new Vector3(0.6f, 0.05f, 0.9f), d, true); MeshFactory.Box(r, "Koltuk", new Vector3(-0.95f, 0.22f, -0.95f), new Vector3(0.6f, 0.45f, 0.6f), c, true);
            Light l = new GameObject("Isik").AddComponent<Light>(); l.transform.SetParent(r, false); l.transform.localPosition = new Vector3(0f, 2.1f, 0f); l.type = LightType.Point; l.range = 7f; l.intensity = 9f; l.color = new Color(1f, 0.86f, 0.68f);
        }
    }
}
