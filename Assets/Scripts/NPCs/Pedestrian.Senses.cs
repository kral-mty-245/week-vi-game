using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.12 NPC brain upgrades:
    /// - Witnesses: some people who hear shots from a safe distance stop and call the police. If the player isn't
    ///   wanted yet when the call ends, the police come (aim at the caller to scare them off the phone).
    /// - Errands: walkers sometimes head into a nearby shop and disappear through the door; others come out of shops.
    /// - Indoors (the big walk-in buildings): people stay inside and wander their floor instead of walking to the street.
    /// </summary>
    public partial class Pedestrian
    {
        float callTimer; bool callStarted;
        bool errand; float errandAge;

        static readonly string[] CallLines =
        {
            "Alo, polis mi? Silah sesleri var, hemen gelin!",
            "Alo 155? Burada biri ateş ediyor!",
            "Polis lazım, acil! Silahlı biri var!",
            "Alo? Evet, silah sesi... adresi söylüyorum..."
        };

        /// <summary>Hears a shot: from a safe distance, a cautious person may call the police.</summary>
        void MaybeWitnessCall(Vector3 shotPos)
        {
            if (hostile || isPolice || dead || callTimer > 0f) return;
            float d = Vector3.Distance(transform.position, shotPos);
            if (d < 16f || d > 45f) return;
            if (rng.NextDouble() > 0.3) return;
            callTimer = 7.5f; callStarted = false;
        }

        /// <summary>Drives the phone call (true while the call is in progress).</summary>
        bool UpdateWitnessCall(Vector3 playerPos, float dt)
        {
            if (callTimer <= 0f) return false;
            callTimer -= dt;
            if (callTimer > 5.5f) return false;   // first get a few steps away
            if (!callStarted)
            {
                callStarted = true;
                if (activity != Act.None) EndActivity(true);
                ShowPhone(true);
                Anim("phone_out");
                Loop("phone_talk");
                Say(Pick(CallLines), UITheme.Amber, 40f, true);
            }
            rig.anim.SetMove(0f, true);
            rig.anim.SetAiming(false);
            Face(playerPos);
            if (callTimer <= 0f)
            {
                EndCall();
                GameManager g = GameManager.I;
                if (g != null && g.Wanted == 0 && (playerPos - transform.position).sqrMagnitude < 110f * 110f)
                    g.ReportCrime(1, "Bir tanık polisi aradı");
                fleeTimer = 0f;
                stateTimer = 0f;
            }
            return true;
        }

        void EndCall()
        {
            callTimer = 0f;
            if (!callStarted) return;
            callStarted = false;
            Loop(null);
            Anim("phone_away");
            ShowPhone(false);
        }

        /// <summary>Head into a shop close by (it is an errand: the person goes through the door and is gone).</summary>
        bool TryStartErrand()
        {
            if (GameManager.I == null || GameManager.I.City == null || (OrtakoyMap.PlayerInside || NomiCity.On)) return false;
            ShopInstance s = GameManager.I.City.NearestShop(transform.position, 34f);
            if (s == null || s.entrance == Vector3.zero) return false;
            errand = true; errandAge = 0f;
            destination = new Vector3(s.entrance.x, Home.y, s.entrance.z);
            speed = 2.3f + (float)rng.NextDouble() * 0.5f;
            stateTimer = 30f;
            return true;
        }

        /// <summary>At the door: open it and go in.</summary>
        bool ErrandArrived()
        {
            if (!errand) return false;
            errandAge += Time.deltaTime;
            Vector3 d = destination - transform.position; d.y = 0f;
            if (d.magnitude > 3.2f && errandAge < 30f) return false;
            errand = false;
            Anim("open_door");
            dead = true;   // stop all logic; the manager drops the destroyed object from its lists
            Destroy(gameObject, 0.55f);
            return true;
        }

        /// <summary>Inside a big building: a random spot on the same floor of that building.</summary>
        Vector3 IndoorWalkTarget(int zone)
        {
            Bounds b = BigBuildingZones.Zones[zone];
            float x = Random.Range(b.min.x + 3f, b.max.x - 3f), z = Random.Range(b.min.z + 3f, b.max.z - 3f);
            Vector3 p = transform.position;
            Vector3 t = new Vector3(x, Home.y, z);
            // short hops so people move from room to room through the doorways instead of into walls
            Vector3 hop = t - p; hop.y = 0f;
            if (hop.magnitude > 14f) t = p + hop.normalized * 14f;
            t.y = Home.y;
            return t;
        }
    }
}
