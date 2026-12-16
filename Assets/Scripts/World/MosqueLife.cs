using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Life inside the mosque: warm lamps, the clock, a few people in prayer. Weapons stay in the pocket in here.</summary>
    public class MosqueLife : MonoBehaviour
    {
        public static bool PlayerInside { get; private set; }

        struct Pose
        {
            public float hip, back, leg, knee, arm, elbow, fold, head;
            public Pose(float hip, float back, float leg, float knee, float arm, float elbow, float fold, float head) { this.hip = hip; this.back = back; this.leg = leg; this.knee = knee; this.arm = arm; this.elbow = elbow; this.fold = fold; this.head = head; }
        }
        static readonly Pose Stand = new Pose(0f, 0f, 0f, 0f, -12f, -78f, 48f, 22f), Bow = new Pose(-0.02f, 82f, 0f, 0f, -88f, 0f, 0f, 0f), Prostrate = new Pose(-0.46f, 112f, -8f, 96f, -150f, -62f, 0f, 10f), Sit = new Pose(-0.69f, 8f, -74f, 160f, -34f, -38f, 0f, 20f);
        static readonly Pose[] Steps = { Stand, Bow, Stand, Prostrate, Sit, Prostrate, Stand, Bow, Stand, Prostrate, Sit, Prostrate, Sit };
        static readonly float[] Secs = { 14f, 5f, 2.5f, 5f, 2.5f, 5f, 12f, 5f, 2.5f, 5f, 2.5f, 5f, 16f };

        class Man { public CharacterRig rig; public Vector3 hips; public bool sits; }
        readonly List<Man> people = new List<Man>();
        static int QaStep() { foreach (string a in System.Environment.GetCommandLineArgs()) if (a.StartsWith("-vcPray=")) return int.Parse(a.Substring(8)); return -1; }
        static readonly int qaStep = QaStep();   // QA: hold one position
        Light[] lights; TextMesh clock; float tick, t; int step; bool near, welcomed;

        void Update()
        {
            GameManager g = GameManager.I; if (g == null || g.Player == null) return;
            Vector3 p = transform.InverseTransformPoint(g.Player.transform.position);
            bool hall = Mathf.Abs(p.x) < 9.4f && p.y > -0.5f && p.y < 15f && p.z > -13.4f && p.z < 14f && !g.InVehicle;
            if (hall != PlayerInside)
            {
                PlayerInside = hall;
                if (hall && !welcomed) { welcomed = true; g.Notify("Teşrifatçı Hacı Mahmut Camii  ·  Hoş geldin, içeride sessiz olalım", UITheme.Amber); }
            }
            if (hall && g.Player.Combat != null && g.Player.Combat.EquippedId != "fist") g.Player.Combat.Equip("fist");
            if (Time.time > tick)
            {
                tick = Time.time + 0.5f; bool n = p.sqrMagnitude < 60f * 60f;
                if (n != near) { near = n; if (n) Wake(); else Sleep(); }
                if (clock != null) { float h = g.DayNight != null ? g.DayNight.TimeOfDay : 12f; clock.text = Mathf.FloorToInt(h).ToString("00") + ":" + Mathf.FloorToInt((h % 1f) * 60f).ToString("00"); }
            }
            if (near) Pray();
        }
        void OnDisable() { PlayerInside = false; }

        void Wake()
        {
            if (lights == null)
            {
                Vector3[] at = { new Vector3(0f, 6.4f, 4.6f), new Vector3(0f, 11f, 4.6f), new Vector3(0f, 3.4f, -9.3f), new Vector3(0f, 4.5f, 11.2f), new Vector3(7.6f, 3f, 4.6f), new Vector3(-7.6f, 3f, 4.6f), new Vector3(0f, 2.9f, -3f) };
                lights = new Light[GInput.Mobile ? 3 : at.Length];
                for (int i = 0; i < lights.Length; i++)
                {
                    GameObject l = new GameObject("CamiLight"); l.transform.SetParent(transform, false); l.transform.localPosition = at[i];
                    lights[i] = l.AddComponent<Light>(); lights[i].type = LightType.Point; lights[i].shadows = LightShadows.None; lights[i].color = new Color(1f, 0.88f, 0.7f); lights[i].range = i < 2 ? 16f : 9f; lights[i].intensity = i == 0 ? 2.6f : i == 1 ? 2.2f : 1.3f;
                }
                // local x runs to the right when facing the mihrab
                GameObject c = new GameObject("Clock"); c.transform.SetParent(transform, false); c.transform.localPosition = new Vector3(-2.9f, 2.975f, 13.4f);
                clock = c.AddComponent<TextMesh>(); clock.font = UITheme.Display; clock.fontSize = 96; clock.characterSize = 1f; clock.anchor = TextAnchor.MiddleCenter; clock.color = new Color(1f, 0.12f, 0.08f); clock.text = "00:00";
                c.GetComponent<MeshRenderer>().sharedMaterial = MeshFactory.SignTextMaterial(clock.font); c.AddComponent<WorldTextFit>().Target = new Vector2(0.95f, 0.34f);
            }
            foreach (Light l in lights) l.enabled = true;
            // the imam in front of the mihrab, one short row behind him, an old man sitting at the side
            float[] row = { -2.16f, -1.44f, -0.72f, 0f, 0.72f, 1.44f, 2.88f }; int count = GInput.Mobile ? 4 : row.Length;
            Add(new Vector3(0f, 0f, 11.4f), 900, 0f, false); for (int i = 0; i < count; i++) Add(new Vector3(row[GInput.Mobile ? i + 2 : i], 0f, 8.9f), 901 + i * 13, 0f, false); Add(new Vector3(6.9f, 0f, 1.2f), 977, -60f, true);
        }
        void Add(Vector3 at, int seed, float yaw, bool sits)
        {
            CharacterRig r = Folk.Amca(transform, seed, Color.clear, seed % 2 == 0); r.transform.localPosition = at; r.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (MonoBehaviour b in r.GetComponentsInChildren<MonoBehaviour>()) if (b is CharacterAnimator || b is CubeAnimator) b.enabled = false;
            foreach (Transform s in r.GetComponentsInChildren<Transform>()) if (s.name == "Shoe") { Renderer m = s.GetComponent<Renderer>(); if (m != null) m.sharedMaterial = MaterialLibrary.Cloth(new Color(0.3f, 0.32f, 0.36f)); }   // socks
            people.Add(new Man { rig = r, hips = r.hips.localPosition, sits = sits });
        }
        void Sleep()
        {
            foreach (Man m in people) if (m.rig != null) Destroy(m.rig.gameObject);
            people.Clear(); if (lights != null) foreach (Light l in lights) l.enabled = false;
        }

        void Pray()
        {
            if (qaStep >= 0) { step = qaStep; t = 1.5f; }
            t += Time.deltaTime; if (t > Secs[step]) { t = 0f; step = (step + 1) % Steps.Length; }
            for (int i = 0; i < people.Count; i++)
            {
                Man m = people[i]; if (m.rig == null) continue;
                int s = t > 0.15f * i || i == 0 ? step : (step + Steps.Length - 1) % Steps.Length;   // the row follows the imam
                Pose q = m.sits ? Sit : Steps[s]; float k = 1f - Mathf.Exp(-Time.deltaTime * 3.2f); CharacterRig r = m.rig;
                r.hips.localPosition = Vector3.Lerp(r.hips.localPosition, m.hips + new Vector3(0f, q.hip, 0f), k);
                Turn(r.torso, q.back, 0f, k); Turn(r.head, q.head, 0f, k); Turn(r.legL, q.leg, 0f, k); Turn(r.legR, q.leg, 0f, k); Turn(r.kneeL, q.knee, 0f, k); Turn(r.kneeR, q.knee, 0f, k);
                Turn(r.armL, q.arm, 0f, k); Turn(r.armR, q.arm, 0f, k); Turn(r.elbowL, q.elbow, r.armL.localPosition.x < 0f ? q.fold : -q.fold, k); Turn(r.elbowR, q.elbow, r.armR.localPosition.x < 0f ? q.fold : -q.fold, k);
            }
        }
        static void Turn(Transform b, float x, float y, float k) { if (b != null) b.localRotation = Quaternion.Slerp(b.localRotation, Quaternion.Euler(0f, y, 0f) * Quaternion.Euler(x, 0f, 0f), k); }
    }
}
