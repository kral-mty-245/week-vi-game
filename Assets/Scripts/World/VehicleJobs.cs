using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Sandbox side jobs that start by themselves when the player drives the right vehicle:
    /// taxi (pick up a fare, drive them across town) and ambulance (pick up a patient, rush them to the nearest hospital).
    /// Getting out ends the shift.
    /// </summary>
    public class VehicleJobs : MonoBehaviour
    {
        public static VehicleJobs I;
        public static void Ensure() { if (I == null) I = new GameObject("VehicleJobs").AddComponent<VehicleJobs>(); }

        enum Job { None, Taxi, Ambulance }
        Job job;
        Vehicle car;
        int stage;              // 0 = going to the pickup, 1 = carrying them to the drop-off
        Vector3 pickup, drop;
        CharacterRig client;
        float timer, startDist;
        int doneCount;
        float sitT;

        static readonly string[] TaxiHello = { "Merhaba, beni şu adrese götürür müsün?", "Acelem var kanka, bas gaza!", "Sahile gidiyoruz, yavaş sür lütfen.", "Hızlı ol, toplantıya geç kaldım!" };
        static readonly string[] TaxiBye = { "Eline sağlık, üstü kalsın!", "Teşekkürler, iyi günler!", "Az daha kalbim duruyordu ama geldik.", "Süper sürüş, bir dahakine yine seni çağırırım." };

        static Vector3 RoadPoint(Vector3 from, float minD, float maxD)
        {
            Vector3 at; float yw; for (int i = 0; i < 6; i++) if (StreetSpot.Find(from, minD, maxD, false, out at, out yw)) return at;   // 7.7: a real street in all three cities
            if (NomiCity.On || OrtakoyMap.PlayerInside) for (float r = maxD; r > 20f; r *= 0.7f) if (StreetSpot.Find(from, 15f, r, false, out at, out yw)) return at;
            for (int tries = 0; tries < 20; tries++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(minD, maxD);
                Vector3 p = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                // snap to a street (multiples of 60 m) and step to the kerb
                if (CityGenerator.UsingNew) { Vector3 k; float ky; if (!CityGenerator.KerbNear(p, out k, out ky)) continue; p = k; }
                else if (Random.value < 0.5f) p.x = Mathf.Round(p.x / 60f) * 60f + 7f; else p.z = Mathf.Round(p.z / 60f) * 60f + 7f;
                RaycastHit hit;
                if (!Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y < -0.2f || hit.point.y > 1.2f) continue;
                p.y = hit.point.y;
                return p;
            }
            return from + Vector3.forward * minD;
        }

        Vector3 NearestHospital(Vector3 from)
        {
            Vector3 best = Vector3.zero; float bd = float.MaxValue;
            if (NomiCity.On) foreach (ShopInstance s in NomiCity.MapPlaces) if (s.kind == ShopKind.Hospital) { Vector3 k; float ky; for (float r = 40f; r < 170f; r += 40f) if (StreetSpot.Find(s.entrance, 0f, r, false, out k, out ky)) return k; return s.entrance; }
            if (GameManager.I.City != null)
                foreach (ShopInstance s in GameManager.I.City.Shops)
                {
                    if (s.kind != ShopKind.Hospital) continue;
                    float d = (s.entrance - from).sqrMagnitude;
                    if (d < bd) { bd = d; best = s.entrance; }
                }
            return bd < float.MaxValue ? best : RoadPoint(from, 300f, 500f);
        }

        void Begin(Job j, Vehicle v)
        {
            job = j; car = v; doneCount = 0;
            Debug.Log("[Jobs] start " + j);
            GameManager.I.Notify(j == Job.Taxi ? "TAKSİ İŞİ BAŞLADI  ·  Müşteriyi al, adrese götür. İnince iş biter." : "AMBULANS İŞİ BAŞLADI  ·  Hastayı al, hastaneye yetiştir.", UITheme.Amber);
            NextCall();
        }

        void NextCall()
        {
            Vector3 p = GameManager.I.Player.transform.position;
            pickup = RoadPoint(p, 120f, 320f);
            stage = 0;
            ClearClient();
            client = MakePerson(pickup);
            if (job == Job.Ambulance) client.anim.SetMove(0f, true, true);   // kneeling / hurt
            Waypoint.Set(pickup);
            timer = 0f;
        }

        static CharacterRig MakePerson(Vector3 pos)
        {
            GameObject go = new GameObject("JobClient");
            go.transform.position = pos;
            CharacterStyle st = CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 99999)));
            CharacterRig r = CharacterBuilder.Build(go.transform, st, false, "JobClient");
            r.transform.localPosition = Vector3.zero;
            return r;
        }

        void ClearClient()
        {
            if (client != null) Destroy(client.transform.parent != null ? client.transform.parent.gameObject : client.gameObject);
            client = null;
        }

        void End(string why)
        {
            if (job == Job.None) return;
            ClearClient();
            Waypoint.Clear();
            GameManager.I.Notify((job == Job.Taxi ? "Taksi" : "Ambulans") + " işi bitti" + (doneCount > 0 ? "  ·  " + doneCount + " iş tamamlandı" : "") + (why != null ? "  ·  " + why : ""), UITheme.Muted);
            job = Job.None; car = null;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            Vehicle v = g.Player.CurrentVehicle;

            if (job == Job.None)
            {
                if (v == null || v.def == null || (v.def.id != "taxi" && v.def.id != "ambulance")) { sitT = 0f; return; }
                sitT += Time.deltaTime;
                if (sitT > 2.5f) { sitT = 0f; Begin(v.def.id == "taxi" ? Job.Taxi : Job.Ambulance, v); }
                return;
            }
            if (v != car) { End(null); return; }

            timer += Time.deltaTime;
            Vector3 cp = car.transform.position;
            float speed = car.GetComponent<Rigidbody>() != null ? car.GetComponent<Rigidbody>().linearVelocity.magnitude : 0f;
            if (stage == 0)
            {
                if (client != null)
                {
                    Transform ct = client.transform.parent;
                    Vector3 look = cp - ct.position; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f && job == Job.Taxi) { ct.rotation = Quaternion.LookRotation(look); client.anim.SetMove(0f, true); }
                }
                if ((cp - pickup).sqrMagnitude < 11f * 11f && speed < 4f)
                {
                    ClearClient();
                    drop = job == Job.Ambulance ? NearestHospital(cp) : RoadPoint(cp, 300f, 750f);
                    startDist = Vector3.Distance(cp, drop);
                    stage = 1; timer = 0f;
                    Waypoint.Set(drop);
                    if (job == Job.Taxi) Subtitles.Say("Müşteri", TaxiHello[Random.Range(0, TaxiHello.Length)], new Color(1f, 0.85f, 0.4f));
                    else Subtitles.Say("Hasta", "Ah… göğsüm… çabuk hastaneye…", new Color(1f, 0.5f, 0.5f));
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Door, 0.5f);
                }
                else if (timer > 150f) { GameManager.I.Notify("Müşteri beklemekten sıkıldı, yeni çağrı geldi.", UITheme.Muted); NextCall(); }
            }
            else
            {
                float limit = 25f + startDist / (job == Job.Ambulance ? 11f : 9f);
                if ((cp - drop).sqrMagnitude < 14f * 14f && speed < 5f)
                {
                    bool fast = timer < limit;
                    int pay = Mathf.RoundToInt((job == Job.Ambulance ? 120f : 50f) + startDist * (job == Job.Ambulance ? 0.4f : 0.3f));
                    if (fast) pay = Mathf.RoundToInt(pay * 1.4f);
                    pay += doneCount * 10;
                    g.AddMoney(pay, true);
                    doneCount++;
                    g.Notify((job == Job.Taxi ? "YOLCULUK TAMAM" : "HASTA YETİŞTİ") + ": +" + UIFactory.Money(pay) + (fast ? "  ·  hız bonusu" : ""), UITheme.Good);
                    if (job == Job.Taxi) Subtitles.Say("Müşteri", TaxiBye[Random.Range(0, TaxiBye.Length)], new Color(1f, 0.85f, 0.4f));
                    else Subtitles.Say("Doktor", fast ? "Tam zamanında getirdin, kurtaracağız!" : "Geç kaldınız ama elimizden geleni yapacağız.", new Color(0.5f, 0.9f, 1f));
                    if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Cash, 0.8f);
                    NextCall();
                }
                else if (job == Job.Ambulance && timer > limit * 2f)
                {
                    g.Notify("Hasta yolda kaybedildi…", UITheme.Bad);
                    NextCall();
                }
            }
        }
    }
}
