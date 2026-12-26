using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.11 NPC brain upgrades:
    /// - Fighters and police remember where they last saw the player, walk there and search around when they lose
    ///   sight (hiding behind a building now works) instead of always homing in through walls.
    /// - They approach from the side (flanking) rather than in a straight line, and hurt thugs run away.
    /// - Walkers keep a little distance from each other instead of walking through people.
    /// - People remember who hit or bumped them; meeting the player again soon after, they react (shout, run, or fight).
    /// - Winter: careful steps on snow, hurrying in a blizzard.
    /// </summary>
    public partial class Pedestrian
    {
        Vector3 lastSeenPos;
        float lastSeenTime = -99f, sightTimer, searchUntil;
        bool sightCache;
        Vector3 searchPoint;
        float flankSide;
        float grudgeUntil = -1f, grudgeHeat;
        bool grudgeUsed;
        float sepTimer;
        Vector3 sepPush;

        // ------------------------------------------------------------------ sight memory
        /// <summary>Line-of-sight check, cached for a short moment (raycasts are the expensive part).</summary>
        bool SightCheck(Vector3 playerPos, float dt)
        {
            sightTimer -= dt;
            if (sightTimer <= 0f)
            {
                sightTimer = 0.2f + (float)rng.NextDouble() * 0.1f;
                sightCache = CanSee(playerPos);
            }
            if (sightCache) { lastSeenPos = playerPos; lastSeenTime = Time.time; searchUntil = 0f; }
            return sightCache;
        }

        /// <summary>A point beside the player, so a group spreads out and comes from different angles.</summary>
        Vector3 FlankPoint(Vector3 playerPos)
        {
            if (flankSide == 0f) flankSide = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 to = playerPos - transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d < 12f || d < 0.1f) return playerPos;
            Vector3 side = Vector3.Cross(Vector3.up, to / d) * flankSide;
            return playerPos + side * Mathf.Min(9f, d * 0.35f);
        }

        void SearchLastSeen(float spd, float dt)
        {
            if (Time.time - lastSeenTime > 25f)
            {
                // lost the trail long ago: give up and patrol
                Wander(dt, lastSeenPos);
                return;
            }
            Vector3 flat = lastSeenPos - transform.position; flat.y = 0f;
            if (searchUntil <= 0f && flat.magnitude > 2.5f)
            {
                Vector3 dir = FreeDirection(flat.normalized);
                if (dir.sqrMagnitude > 0.01f) { Move(dir, spd, dt); rig.anim.SetMove(spd, true); }
                else rig.anim.SetMove(0f, true);
                return;
            }
            // at the spot: look around a few nearby points
            if (searchUntil <= 0f) searchUntil = Time.time + 8f;
            if ((searchPoint - transform.position).sqrMagnitude < 2f || searchPoint == Vector3.zero)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                searchPoint = lastSeenPos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (4f + (float)rng.NextDouble() * 8f);
            }
            Vector3 sd = searchPoint - transform.position; sd.y = 0f;
            if (sd.sqrMagnitude > 0.2f) { Vector3 dir = FreeDirection(sd.normalized); if (dir.sqrMagnitude > 0.01f) Move(dir, spd * 0.6f, dt); }
            rig.anim.SetMove(spd * 0.6f, true);
            rig.anim.SetAiming(false);
        }

        // ------------------------------------------------------------------ personal space
        /// <summary>Steers a walker around other people just ahead (checked a few times a second).</summary>
        Vector3 Separate(Vector3 dir)
        {
            sepTimer -= Time.deltaTime;
            if (sepTimer <= 0f)
            {
                sepTimer = 0.3f + (float)rng.NextDouble() * 0.15f;
                sepPush = Vector3.zero;
                Collider[] near = Physics.OverlapSphere(transform.position + dir * 0.8f + Vector3.up * 0.9f, 0.9f, 1 << PedestrianLayer, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < near.Length; i++)
                {
                    if (near[i].transform == transform || near[i].transform.IsChildOf(transform)) continue;
                    Vector3 away = transform.position - near[i].transform.position; away.y = 0f;
                    float d = away.magnitude;
                    if (d < 0.05f) away = Vector3.Cross(Vector3.up, dir);
                    // keep to the right, like on a real pavement
                    sepPush += away.normalized * (1.6f - Mathf.Min(1.6f, d)) + Vector3.Cross(Vector3.up, dir) * 0.35f;
                }
            }
            if (sepPush.sqrMagnitude < 0.0001f) return dir;
            Vector3 r = dir + sepPush; r.y = 0f;
            return r.sqrMagnitude > 0.01f ? r.normalized : dir;
        }

        // ------------------------------------------------------------------ memory of the player
        /// <summary>The player hit, shoved or insulted this person: they remember it for a few minutes.</summary>
        public void Remember(float heat)
        {
            grudgeHeat = Mathf.Min(3f, grudgeHeat + heat);
            grudgeUntil = Time.time + 900f;
            grudgeUsed = false;
        }

        static readonly string[] GrudgeLines = { "Yine mi sen?!", "Seni tanıdım, az önce bana vuran sendin!", "Bak yine geldi bu...", "Uzak dur benden!" };

        /// <summary>Called from Awareness: meeting the player again some time after an incident.</summary>
        bool GrudgeCheck(Vector3 playerPos, float dist)
        {
            if (grudgeUsed || Time.time > grudgeUntil || dist > 14f) return false;
            if (Time.time > grudgeUntil - 890f && CanSee(playerPos))   // at least 10 s after the incident
            {
                grudgeUsed = true;
                Say(GrudgeLines[rng.Next(GrudgeLines.Length)], null, 16f, true);
                if (grudgeHeat >= 0.8f && !Hothead && rng.Next(3) > 0) OnGunshot(playerPos);   // 7.7: whoever was beaten up runs away on sight
                else if (Hothead || grudgeHeat > 2f) StartBrawl("Şimdi görürsün!");
                else if (grudgeHeat > 1f) { Anim("angry_shout"); Provoke(1.2f, true); }
                else OnGunshot(playerPos);   // just walks off quickly
                return true;
            }
            return false;
        }

        bool profileReacted;
        static readonly string[] BadProfileLines = { "Bu o haberlerdeki adam değil mi?", "Uzak dur, bu tehlikeli biri!", "Eyvah, bu o psikopat!" };
        static readonly string[] GoodProfileLines = { "Aa, sizi tanıdım! İyi günler!", "Selam! Mahallenin iyisi!", "Hey, nasılsın?" };

        /// <summary>The player's profile (reputation) changes how strangers react the first time they notice them.</summary>
        bool ProfileReaction(Vector3 playerPos)
        {
            if (profileReacted) return false;
            profileReacted = true;
            int lvl = Justice.ProfileLevel;
            if (lvl <= 1 && rng.NextDouble() < (lvl == 0 ? 0.55 : 0.25))
            {
                Say(BadProfileLines[rng.Next(BadProfileLines.Length)], UITheme.Amber, 14f, true);
                OnGunshot(playerPos);   // backs away fast
                return true;
            }
            if (lvl >= 3 && rng.NextDouble() < (lvl == 4 ? 0.25 : 0.1))
            {
                Anim("wave");
                Say(GoodProfileLines[rng.Next(GoodProfileLines.Length)], null, 12f, true);
                return true;
            }
            return false;
        }

        /// <summary>Ends the conversation: the person walks off briskly in that direction.</summary>
        void WalkAway(Vector3 toward)
        {
            Vector3 d = toward - transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = transform.forward;
            destination = transform.position + d.normalized * 20f;
            speed = 3.4f;
            stateTimer = 8f;
        }

        // ------------------------------------------------------------------ winter
        float WinterPace()
        {
            WeatherSystem w = WeatherSystem.I;
            if (w == null || !WeatherSystem.Winter) return 1f;
            if (w.Current == WeatherType.Blizzard) return 1.35f;
            return 0.88f;
        }
    }
}
