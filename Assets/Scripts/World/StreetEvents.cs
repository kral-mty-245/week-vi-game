using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Life on the street: an ambulance and two medics come for anyone who falls in the city, and now and then
    /// a purse snatcher bolts past the player (catch him for a reward).
    /// </summary>
    public class StreetEvents : MonoBehaviour
    {
        public static StreetEvents I;

        public static void Ensure()
        {
            if (I != null) return;
            I = new GameObject("StreetEvents").AddComponent<StreetEvents>();
        }

        // ------------------------------------------------------------------ ambulance

        readonly Queue<Vector3> calls = new Queue<Vector3>();
        float callAt = -1f;
        Vehicle ambulance;
        readonly List<CharacterRig> medics = new List<CharacterRig>();
        Vector3 scene;
        float sceneT;
        int sceneStage;

        public static void OnPedDied(Vector3 pos)
        {
            Ensure();
            if (I.calls.Count < 3) I.calls.Enqueue(pos);
            if (I.callAt < 0f) I.callAt = Time.time + Random.Range(14f, 22f);
        }

        static Vector3 RoadNear(Vector3 p)
        {
            if (CityGenerator.UsingNew) { Vector3 k; float ky; if (CityGenerator.KerbNear(p, out k, out ky)) return k; }
            // streets run along multiples of 60 m: park on the nearer one
            float rx = Mathf.Round(p.x / 60f) * 60f, rz = Mathf.Round(p.z / 60f) * 60f;
            Vector3 a = new Vector3(rx + 4f, 0.3f, p.z), b = new Vector3(p.x, 0.3f, rz + 4f);
            return (a - p).sqrMagnitude < (b - p).sqrMagnitude ? a : b;
        }

        static CharacterRig MakePerson(Vector3 pos, Color shirt, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            CharacterStyle st = CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 99999)));
            st.shirt = shirt; st.hatOn = false; st.jacket = false;
            CharacterRig r = CharacterBuilder.Build(go.transform, st, false, name);
            r.transform.localPosition = Vector3.zero;
            return r;
        }

        void UpdateAmbulance()
        {
            PlayerController pl = GameManager.I.Player;
            if (sceneStage == 0)
            {
                if (callAt < 0f || Time.time < callAt || calls.Count == 0) return;
                scene = calls.Dequeue();
                callAt = calls.Count > 0 ? Time.time + 30f : -1f;
                if ((scene - pl.transform.position).sqrMagnitude > 160f * 160f) return;   // too far to matter: skip it
                Vector3 park = RoadNear(scene);
                Vector3 to = scene - park; to.y = 0f;
                float yaw = Quaternion.LookRotation(Mathf.Abs(to.x) > Mathf.Abs(to.z) ? Vector3.forward : Vector3.right).eulerAngles.y;
                ambulance = VehicleFactory.Spawn("ambulance", park, yaw, true, false);
                if (ambulance == null) return;
                medics.Clear();
                for (int i = 0; i < 2; i++) medics.Add(MakePerson(park + new Vector3(i * 1.2f, 0f, 1.5f), new Color(0.95f, 0.95f, 0.97f), "Medic"));
                sceneStage = 1; sceneT = 0f;
                if (AudioManager.I != null && (scene - pl.transform.position).sqrMagnitude < 80f * 80f) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.35f);
            }
            else
            {
                sceneT += Time.deltaTime;
                for (int i = 0; i < medics.Count; i++)
                {
                    CharacterRig m = medics[i];
                    if (m == null) continue;
                    Transform t = m.transform.parent != null ? m.transform.parent : m.transform;
                    Vector3 goal = sceneStage == 1 ? scene + new Vector3(i == 0 ? -0.8f : 0.8f, 0f, 0f) : (ambulance != null ? ambulance.transform.position : t.position);
                    Vector3 d = goal - t.position; d.y = 0f;
                    if (sceneStage != 2 && d.magnitude > 0.5f)
                    {
                        Vector3 step = d.normalized * 3.2f * Time.deltaTime;
                        t.position += step;
                        t.rotation = Quaternion.LookRotation(d.normalized);
                        m.anim.SetMove(3.2f, true);
                    }
                    else if (sceneStage == 1 || sceneStage == 2)
                    {
                        Vector3 look = scene - t.position; look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(look);
                        m.anim.SetMove(0f, true, true);   // kneel over the patient
                    }
                }
                if (sceneStage == 1 && sceneT > 9f)
                {
                    sceneStage = 2; sceneT = 0f;
                    if ((scene - pl.transform.position).sqrMagnitude < 35f * 35f)
                        Subtitles.Say("Sağlık görevlisi", Random.value < 0.5f ? "Nabız çok zayıf, sedyeyi getir!" : "Geri çekilin lütfen, yer açın!", new Color(0.5f, 0.9f, 1f));
                }
                else if (sceneStage == 2 && sceneT > 10f) { sceneStage = 3; sceneT = 0f; }
                else if (sceneStage == 3 && (sceneT > 12f || (ambulance != null && (scene - pl.transform.position).sqrMagnitude > 90f * 90f)))
                    ClearScene();
                if (ambulance != null && pl.CurrentVehicle == ambulance) { ambulance = null; ClearScene(); }   // the player stole it
            }
        }

        void ClearScene()
        {
            foreach (CharacterRig m in medics) if (m != null) Destroy(m.transform.parent != null ? m.transform.parent.gameObject : m.gameObject);
            medics.Clear();
            if (ambulance != null && (ambulance.transform.position - GameManager.I.Player.transform.position).sqrMagnitude > 40f * 40f) Destroy(ambulance.gameObject);
            ambulance = null;
            sceneStage = 0;
        }

        // ------------------------------------------------------------------ purse snatcher

        float nextSnatch = 90f;
        CharacterRig thief, victim;
        Vector3 thiefDir;
        float snatchT;
        bool caught;
        GameObject marker;

        void UpdateSnatch()
        {
            PlayerController pl = GameManager.I.Player;
            if (thief == null)
            {
                if (StoryMode.InMission) return;
                nextSnatch -= Time.deltaTime;
                if (nextSnatch > 0f) return;
                nextSnatch = Random.Range(110f, 220f);
                if (pl.CurrentVehicle != null || pl.IsSwimming || (InteriorManager.I != null && InteriorManager.I.Inside) || GameManager.I.Wanted > 0) return;
                // somewhere ahead of the player, on solid ground
                Vector3 f = pl.transform.forward; f.y = 0f; f.Normalize();
                Vector3 p = pl.transform.position + Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * f * Random.Range(14f, 22f);
                RaycastHit hit;
                if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out hit, 40f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 1f || hit.point.y < -0.3f) return;
                p = hit.point;
                victim = MakePerson(p, new Color(0.9f, 0.4f, 0.6f), "Victim");
                thief = MakePerson(p + Vector3.right * 1.2f, new Color(0.15f, 0.15f, 0.18f), "Thief");
                thiefDir = (p - pl.transform.position); thiefDir.y = 0f; thiefDir.Normalize();
                marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(marker.GetComponent<Collider>());
                marker.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
                marker.GetComponent<Renderer>().material.color = new Color(1f, 0.15f, 0.15f);
                snatchT = 0f; caught = false;
                Subtitles.Say("Kadın", "Hırsız! Çantamı çaldı! Biri durdursun şunu!", new Color(1f, 0.55f, 0.75f));
                PadSupport.Rumble(0.2f, 0.4f, 0.15f);
                return;
            }

            snatchT += Time.deltaTime;
            Transform tt = thief.transform.parent;
            if (marker != null) { marker.transform.position = tt.position + Vector3.up * 2.6f; marker.transform.Rotate(0f, 180f * Time.deltaTime, 0f); }
            if (victim != null) { victim.anim.SetMove(0f, true); Vector3 lv = tt.position - victim.transform.parent.position; lv.y = 0f; if (lv.sqrMagnitude > 0.01f) victim.transform.parent.rotation = Quaternion.LookRotation(lv); }

            if (!caught)
            {
                // run, turning away from walls; ground-follow by raycast
                RaycastHit wall;
                if (Physics.Raycast(tt.position + Vector3.up, thiefDir, out wall, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                    thiefDir = Quaternion.Euler(0f, Random.value < 0.5f ? 90f : -90f, 0f) * thiefDir;
                Vector3 np = tt.position + thiefDir * 6.4f * Time.deltaTime;
                RaycastHit g;
                if (Physics.Raycast(np + Vector3.up * 2f, Vector3.down, out g, 4f, ~0, QueryTriggerInteraction.Ignore) && g.point.y > -0.3f) np.y = g.point.y;
                else thiefDir = -thiefDir;
                tt.position = np;
                tt.rotation = Quaternion.LookRotation(thiefDir);
                thief.anim.SetMove(6.4f, true);

                float d = Vector3.Distance(tt.position, pl.transform.position);
                if (d < 2.3f && pl.CurrentVehicle == null)
                {
                    caught = true; snatchT = 0f;
                    thief.anim.SetMove(0f, true, true);
                    int reward = Random.Range(90, 180);
                    GameManager.I.AddMoney(reward, true);
                    Subtitles.Say("Hırsız", "Tamam tamam! Al çantayı, vurma!", new Color(0.8f, 0.8f, 0.8f));
                    GameManager.I.Notify("Çantayı geri aldın: +" + UIFactory.Money(reward), UITheme.Good);
                    PadSupport.Rumble(0.4f, 0.5f, 0.2f);
                }
                else if (snatchT > 30f || d > 120f)
                {
                    GameManager.I.Notify("Hırsız kaçtı.", UITheme.Muted);
                    EndSnatch();
                }
            }
            else
            {
                if (snatchT > 2.5f && snatchT < 2.6f) Subtitles.Say("Kadın", "Çok teşekkür ederim! Sen olmasan…", new Color(1f, 0.55f, 0.75f));
                if (snatchT > 9f) EndSnatch();
            }
        }

        void EndSnatch()
        {
            if (thief != null) Destroy(thief.transform.parent.gameObject);
            if (victim != null) Destroy(victim.transform.parent.gameObject);
            if (marker != null) Destroy(marker);
            thief = victim = null; marker = null;
        }

        void Update()
        {
            if (GameManager.I == null || GameManager.I.Player == null || GameManager.I.Phase != GamePhase.Playing) return;
            UpdateAmbulance();
            UpdateSnatch();
        }
    }
}
