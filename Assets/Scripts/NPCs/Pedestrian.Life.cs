using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.10 street life for civilians: a personality, reactions to the player (they stop, turn, look at you and react
    /// when bumped or stared at; a few hotheads fight back with punches and kicks), a daily routine (phone, leaning on a
    /// wall, waiting at the bus stop, sitting on a bench, chatting, window shopping) and, very rarely, a crime
    /// (stealing a parked car or robbing a shop), see StreetCrime.
    /// </summary>
    public partial class Pedestrian
    {
        public enum Act { None, Phone, LeanWall, BusWait, BenchSit, Chat, Window, Idle, Watch }
        public enum Crime { None, CarTheft, Robbery }

        // ---- personality (from the seed: the same person behaves the same way)
        float temper, curiosity, phoneLove, social;
        public bool Hothead { get { return temper > 0.8f; } }
        public float Temper { get { return temper; } set { temper = value; } }

        // ---- routine
        public Act activity = Act.None;
        int actStage; float actTimer, actGiveUp, actVary; Vector3 actPos, actFace;
        StreetSpots.Spot actSpot; int actSeat = -1; bool actStanding;
        Pedestrian partner; bool chatTalker;
        GameObject phone;
        CubeAnimator cube;
        public static bool Verbose;   // QA logging
        public static int ActiveCount;
        static float nextLineAt;

        // ---- reactions
        float reactTimer, reactAge; int reactKind; bool reactPlayed;
        float lastBump, personalSpace, glanceCheck;
        int bumpCount;

        // ---- fighting
        float nextAttack, pendingHit, pendingDmg; string pendingKind;
        public bool Brawling { get { return brawlTimer > 0f; } }
        public bool Reacting { get { return reactTimer > 0f; } }
        public int ActStage { get { return actStage; } }
        public Vector3 ActTarget { get { return actPos; } }
        public Vector3 ActFace { get { return actFace; } }

        // ---- crime
        public Crime crime = Crime.None;
        public bool IsCriminal { get { return crime != Crime.None; } }
        public int CrimeStage { get { return crimeStage; } }
        Vehicle crimeCar; ShopInstance crimeShop; int crimeStage; float crimeT, alarmT; bool crimeCaught;
        // 4.10: the thief goes for the player's own (last) car; a failed one is marked on the maps until gone
        bool ownCar, ownSucceeds; Vector3 sneakDir;
        public static Pedestrian MarkedThief;
        public bool OwnCarThief { get { return ownCar; } }
        GameObject loot;

        static readonly string[] BumpLines = { "Ne oluyor ya?", "Kardeşim önüne baksana!", "Hop hop, nereye?", "Yavaş be!", "Pardon da diyebilirsin.", "Ne itiyon?", "Ayıp oluyor ama!", "Gözün nerede senin?", "Bu ne acele?" };
        static readonly string[] TimidLines = { "Pardon, pardon...", "Özür dilerim.", "Ay, korkuttun beni!", "Kusura bakma..." };
        static readonly string[] AngryLines = { "Ne çarpıyon lan?", "Bir daha çarp da gör!", "Sorun mu var kardeşim?", "Kafana göre dolaşma lan!", "Gözünü açsana be adam!" };
        static readonly string[] FightLines = { "Gel lan buraya!", "Sen istedin!", "Hadi bakalım, gel!", "Şimdi görürsün!" };
        static readonly string[] GiveUpLines = { "Tamam tamam, yeter!", "Tamam abi, pes!", "Dur dur, anladık!", "Yeter, gidiyorum!" };
        static readonly string[] WinLines = { "Bir daha bulaşma!", "Kaç kaç!", "Hah, gördün mü?" };
        static readonly string[] StareLines = { "Bir şey mi lazım?", "Ne bakıyon?", "Tanışıyor muyuz?", "Hayırdır?", "Yüzümde bir şey mi var?" };
        static readonly string[] WatchLines = { "Kavga var!", "Ayırın şunları!", "Vay vay vay...", "Biri polisi arasın!", "Çekin çekin, videoya al!" };
        static readonly string[] PhoneLines = { "Alo? Duyamıyorum seni...", "Annecim akşama geliyorum, tamam.", "Abi maç kaç kaç oldu?", "Yok ya, ben öyle demedim ki.", "Tamam, beş dakikaya oradayım.", "Kanka şarjım bitiyor, sonra ararım." };
        static readonly string[] ChatLines = { "Geçen gün ne oldu biliyor musun...", "Yok artık!", "Ciddi misin ya?", "Bu sıcakta dışarı çıkılmaz.", "Akşam halı saha var, geliyon mu?", "Hahaha, aynen öyle!", "Kira yine artmış ya." };
        static readonly string[] HornLines = { "Ne korna çalıyon be!", "Tamam be, görüyorum!", "Sabır, sabır..." };

        CubeAnimator Cube { get { if (cube == null && rig != null) cube = rig.GetComponent<CubeAnimator>(); return cube; } }
        void Anim(string clip, float rate = 1f) { if (Cube != null) Cube.Play(clip, rate); }
        static readonly string[] SnowLines = { "Aa! Kar topu mu bu?", "Hahaha, tamam sen istedin!", "Yakalarsam görürsün!", "Üşüdüm be!", "Enseme girdi, enseme!", "Güzel atıştı, hakkını vereyim!", "Kaç yaşındasın sen ya?" };
        static readonly string[] SnowCopLines = { "Memura kar topu mu atılır?", "Bir daha atarsan ceza yazarım.", "Hadi bakalım, son uyarı!" };
        int snowHits;
        /// <summary>A snowball of the player: most people laugh or throw one back, a hothead gets angry, a policeman only warns twice.</summary>
        public void OnSnowball()
        {
            if (dead || Ragdolled || hostile || crime != Crime.None || GameManager.I == null || GameManager.I.Player == null) return; snowHits++; if (Cube != null) Cube.LookAt(PlayerHead, 4f);
            if (isPolice) { Anim("angry_shout"); Say(SnowCopLines[Mathf.Min(snowHits - 1, 2)], UITheme.Bad, 26f, true); if (snowHits > 3 && GameManager.I.Wanted == 0) GameManager.I.SetWanted(1); return; }
            if (brawlTimer > 0f) return; if (activity != Act.None) EndActivity(true); if (Hothead && snowHits > 1 && rng.NextDouble() < 0.5) { StartBrawl("Yeter artık be!"); return; }
            Vector3 f = PlayerHead != null ? PlayerHead.position - transform.position : transform.forward; f.y = 0f; if (f.sqrMagnitude > 0.1f) transform.rotation = Quaternion.LookRotation(f); destination = transform.position; stateTimer = 3.5f; double r = rng.NextDouble();
            if (r < 0.62) { Anim("laugh"); StartCoroutine(SnowBack(rng.NextDouble() < 0.35 ? 2 : 1)); } else if (r < 0.85) Anim("brush_off"); else Anim("shake_head"); Say(Pick(SnowLines), UITheme.Cyan, 26f, true);
        }
        static readonly string[] PaintLines = { "Gömleğim! Daha yeni yıkamıştım!", "Hahaha, renkli oldum!", "Bu ne be, boya mı?", "Anneme ne diyeceğim ben şimdi?", "Tam da bu renk bana yakışmıştı!", "Dur dur, telefonuma gelmesin!" };
        /// <summary>7.10: a paint ball of the player. Nobody is hurt.</summary>
        public void OnPaint(Color c)
        {
            if (dead || Ragdolled) return; VFX.Impact(transform.position + Vector3.up * 1.2f, Vector3.up, c); if (rig != null && rig.shirtRenderer != null) rig.shirtRenderer.material.SetColor("_BaseColor", c); if (hostile || crime != Crime.None || brawlTimer > 0f) return;
            if (activity != Act.None) EndActivity(true); if (Cube != null) Cube.LookAt(PlayerHead, 4f); destination = transform.position; stateTimer = 3f; Anim(rng.NextDouble() < 0.6 ? "laugh" : "shake_head"); Say(Pick(PaintLines), UITheme.Cyan, 26f, false);
        }
        /// <summary>7.10: runs away from something big; nobody calls the police for it.</summary>
        public void RunFrom(Vector3 from)
        {
            if (dead || Ragdolled || hostile || isPolice) return; if (activity != Act.None) EndActivity(true); if (brawlTimer > 0f) { brawlTimer = 0f; Loop(null); } fleeTimer = 5f; reactTimer = 0f;
        }
        /// <summary>7.10: stops and films what is there with the phone. False when this one has no time.</summary>
        public bool FilmThat(Vector3 at)
        {
            if (dead || Ragdolled || hostile || isPolice || crime != Crime.None || brawlTimer > 0f || fleeTimer > 0f || activity == Act.Watch || activity == Act.BenchSit || activity == Act.BusWait) return false; if (activity != Act.None) EndActivity(true);
            StartWatch(at, 6f + (float)rng.NextDouble() * 4f); ShowPhone(true); Loop("phone_text"); return true;
        }
        System.Collections.IEnumerator SnowBack(int n)
        {
            yield return new WaitForSeconds(1.1f + (float)rng.NextDouble() * 0.7f);
            for (int i = 0; i < n; i++)
            {
                if (dead || Ragdolled || WinterFun.I == null || PlayerHead == null) yield break; Vector3 from = transform.position + Vector3.up * 1.6f + transform.forward * 0.5f, to = PlayerHead.position + Vector3.down * 0.3f; float d = Vector3.Distance(from, to); if (d > 34f) yield break; Vector3 f = to - from; f.y = 0f; transform.rotation = Quaternion.LookRotation(f);
                Anim("shove_back", 1.4f); float sp = 17f; to += UnityEngine.Random.insideUnitSphere * (0.25f + d * 0.035f); WinterFun.I.Throw(from, (to - from).normalized * sp + Vector3.up * (d / sp * 9.81f * 0.5f), false, this); yield return new WaitForSeconds(1.2f);
            }
        }

        void Loop(string clip) { if (Cube != null) Cube.BaseOverride = clip; }
        static Transform PlayerHead
        {
            get
            {
                PlayerController p = GameManager.I != null ? GameManager.I.Player : null;
                if (p == null) return null;
                return p.Avatar != null && p.Avatar.head != null ? p.Avatar.head : p.transform;
            }
        }

        bool CanAct { get { return !hostile && !isPolice && !dead && crime == Crime.None; } }

        void InitLife(int seed)
        {
            System.Random r = new System.Random(seed ^ 0x2c1b3c6d);
            temper = r.NextDouble() < 0.08 ? 0.82f + (float)r.NextDouble() * 0.18f : 0.12f + (float)r.NextDouble() * 0.55f;
            if (OrtakoyMap.GameMode) temper *= 0.25f;   // the quarter: everybody is somebody's neighbour, nobody looks for a fight
            curiosity = (float)r.NextDouble();
            phoneLove = (float)r.NextDouble();
            social = (float)r.NextDouble();
            glanceCheck = (float)r.NextDouble() * 2f;
        }

        /// <summary>Speaks a line if the player is close enough to hear it (one line at a time across the whole crowd).</summary>
        bool Say(string text, Color? c = null, float range = 16f, bool force = false)
        {
            if (!Cheats.NpcTalk || GameManager.I == null || GameManager.I.Player == null) return false;
            if ((transform.position - GameManager.I.Player.transform.position).sqrMagnitude > range * range) return false;
            if (!force && Time.time < nextLineAt) return false;
            nextLineAt = Time.time + (force ? 1.2f : 3.5f);
            Subtitles.Say("Yaya", text, c);
            return true;
        }

        string Pick(string[] a) { return a[rng.Next(a.Length)]; }

        void ShowPhone(bool on)
        {
            if (on && phone == null && rig != null && rig.handR != null)
            {
                phone = MeshFactory.Box(rig.handR, "Phone", new Vector3(0f, -0.12f, 0.06f), new Vector3(0.075f, 0.15f, 0.014f), MaterialLibrary.DarkGlass, false);
                phone.layer = PedestrianLayer;
            }
            if (phone != null) phone.SetActive(on);
        }

        // =====================================================================================================
        // awareness: people notice the player and look at them
        // =====================================================================================================

        void Awareness(Vector3 playerPos, float dist, float dt)
        {
            if (dist <= 14f && GrudgeCheck(playerPos, dist)) return;
            if (dist <= 10f && ProfileReaction(playerPos)) return;
            if (Cube == null || dist > 14f) return;
            glanceCheck -= dt;
            if (glanceCheck > 0f) return;
            glanceCheck = 1.2f + (float)rng.NextDouble() * 1.5f;
            PlayerController pl = GameManager.I.Player;
            float chance = curiosity * 0.45f;
            if (pl.CurrentVehicle != null) chance = pl.CurrentVehicle.SpeedKmh > 50f && dist < 12f ? 0.7f : 0.1f;
            else if (pl.IsSprinting) chance += 0.35f;
            if (dist < 4f) chance += 0.3f;
            if (dist > 8f) chance *= 0.4f;
            if (rng.NextDouble() < chance) { Cube.LookAt(PlayerHead, 1.5f + (float)rng.NextDouble() * 2.5f); MaybeGreet(dist); }
        }

        // =====================================================================================================
        // bumping into people
        // =====================================================================================================

        void BumpReaction(PlayerController pl, Vector3 playerPos)
        {
            bumpCount = Time.time - lastBump < 9f ? bumpCount + 1 : 1;
            lastBump = Time.time;
            Remember(0.4f);
            if (activity != Act.None) EndActivity(true);
            Vector3 push = transform.position - playerPos; push.y = 0f;
            if (push.sqrMagnitude < 0.001f) push = transform.forward;
            push.Normalize();
            if (!Cheats.NpcTalk && !isPolice && !hostile && !isGang)
            {
                // dialogue switched off: a shove and they run, nothing else
                Vector3 sp = transform.position + push * 0.35f;
                if (!Physics.CheckSphere(sp + Vector3.up * 0.9f, 0.25f, WallMask, QueryTriggerInteraction.Ignore)) transform.position = sp;
                EndCall();
                provoke = 0f; reactTimer = 0f;
                OnGunshot(playerPos);
                return;
            }
            if (pl.IsSprinting && rng.NextDouble() < 0.3)
            {
                Knockdown(push * 3.5f + Vector3.up * 1.4f, UnityEngine.Random.insideUnitSphere * 2f);
                Provoke(1.5f);
                PlayerStumble(pl);
                return;
            }
            Vector3 np = transform.position + push * (pl.IsSprinting ? 0.5f : 0.25f);
            if (!Physics.CheckSphere(np + Vector3.up * 0.9f, 0.25f, WallMask, QueryTriggerInteraction.Ignore)) transform.position = np;
            Anim(pl.IsSprinting ? "stagger_back" : "shove_back");
            if (pl.IsSprinting && rng.NextDouble() < 0.5) PlayerStumble(pl);
            if (Cube != null) Cube.LookAt(PlayerHead, 6f);

            float anger = temper + (bumpCount - 1) * 0.35f + (pl.IsSprinting ? 0.2f : 0f);
            if ((Hothead && bumpCount >= 2) || anger > 1.3f) { StartBrawl(Pick(FightLines)); return; }
            reactTimer = 2.6f + (float)rng.NextDouble() * 1.4f;
            reactAge = 0f; reactPlayed = false;
            if (anger > 0.72f) { reactKind = 2; provoke += 0.6f; }
            else if (temper < 0.3f && rng.NextDouble() < 0.5) reactKind = 0;
            else reactKind = 1;
        }

        void PlayerStumble(PlayerController pl)
        {
            if (pl.Avatar == null) return;
            CubeAnimator pc = pl.Avatar.GetComponent<CubeAnimator>();
            if (pc != null && !pc.Busy) pc.Play("stumble");
        }

        /// <summary>Stopped after a bump or a stare: turn to the player, look at them, gesture, say something.</summary>
        bool UpdateReact(Vector3 playerPos, float dist, float dt)
        {
            if (reactTimer <= 0f) return false;
            reactTimer -= dt;
            reactAge += dt;
            Vector3 f = playerPos - transform.position; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), dt * 6f);
            rig.anim.SetMove(0f, true);
            rig.anim.SetAiming(false);
            if (Cube != null) Cube.LookAt(PlayerHead, 2.5f);
            if (!reactPlayed && reactAge > 0.4f)
            {
                reactPlayed = true;
                switch (reactKind)
                {
                    case 0: Anim("brush_off"); Say(Pick(TimidLines), null, 12f, true); break;
                    case 1:
                        double r = rng.NextDouble();
                        Anim(r < 0.55 ? "what_gesture" : r < 0.8 ? "hands_on_hips" : "shrug");
                        Say(Pick(BumpLines), null, 14f, true);
                        break;
                    case 2: Anim("angry_shout"); Say(Pick(AngryLines), UITheme.Bad, 16f, true); break;
                    case 3: Anim(rng.NextDouble() < 0.6 ? "what_gesture" : "shake_head"); Say(Pick(StareLines), null, 10f, true); break;
                    case 4: Anim("wave"); Say(Pick(OrtakoyMap.GameMode ? NeighbourLines : GreetLines), null, 8f, true); break;
                }
                OfferReplies();
            }
            if (replyPick >= 0 && Time.time >= replyAt) AnswerReply();
            if (dist > 10f) reactTimer = Mathf.Min(reactTimer, 0.2f);
            if (reactTimer <= 0f)
            {
                // keep an eye on the player for a bit while walking on; the timid ones hurry away
                if (Cube != null) Cube.LookAt(PlayerHead, 2f + curiosity * 3f);
                stateTimer = 0f;
                if (reactKind == 0) { destination = FleeTarget(playerPos); speed = 3.2f; stateTimer = 4f; }
            }
            return true;
        }

        // ---- answering people (3 optional replies: friendly / hostile / ignore)
        int replyPick = -1; float replyAt;
        static float nextGreetAt;
        static readonly string[] NeighbourLines = { "Selamünaleyküm komşu, nasılsın?", "Günaydın evladım, hayırlı işler!", "Oo kolay gelsin, bir çaya bekleriz!", "Merhaba kardeşim, ailen nasıl?", "Bir şeye ihtiyacın olursa kapımız açık.", "Maşallah, ne güzel gülüyorsun öyle!", "Ekmek yeni çıktı, kaçırma!" };
        static readonly string[] GreetLines = { "Selam!", "Merhaba, iyi günler!", "Naber kanka?", "Hava güzel bugün, ha?" };
        static readonly string[][] PlayerFriendly = {
            new[] { "Sorun değil.", "Önemli değil, boş ver." },
            new[] { "Pardon kanka, görmedim.", "Kusura bakma, dalmışım." },
            new[] { "Tamam abi, sakin ol.", "Tamam tamam, kusura bakma." },
            new[] { "Pardon, birine benzettim.", "Yok bir şey, kusura bakma." },
            new[] { "Selam!", "İyidir, sen nasılsın?" } };
        static readonly string[][] PlayerHostile = {
            new[] { "Dikkat etsene be!", "Gözünü aç biraz!" },
            new[] { "Sana ne lan!", "Çekil önümden!" },
            new[] { "Ne var lan, gel!", "Sen kime bağırıyorsun?" },
            new[] { "Bakarım, ne olacak?", "Sana ne lan?" },
            new[] { "Ne selamı lan?", "Seni tanıyor muyum?" } };
        static readonly string[] CalmLines = { "Tamam, sorun yok.", "Olur öyle, dikkat et.", "Peki, iyi günler." };
        static readonly string[] FriendlyLines = { "Sağ ol, iyi günler!", "Hadi kolay gelsin!", "İyiyim, sağ ol!" };
        static readonly string[] IgnoredLines = { "Kaba herif...", "Peh, cevap da vermiyor.", "Neyse, sana mı kaldım." };
        static readonly string[] ComebackLines = { "Sen ne diyorsun be?", "Terbiyesiz!", "Ayıp ayıp...", "Polisi arıyorum bak!" };
        static readonly string[] TimidRunLines = { "Tamam tamam, gidiyorum...", "Bir şey demedim ki!" };

        void OfferReplies()
        {
            if (!Cheats.NpcTalk || GameManager.I == null || GameManager.I.Player == null || GameManager.I.Player.CurrentVehicle != null) return;
            // one choice per person: after it they either walk off or pick a fight, they never ask again
            if (repliedOnce || isPolice || hostile || isGang) return;
            repliedOnce = true;
            int k = Mathf.Clamp(reactKind, 0, 4);
            string a = k == 4 ? "Selam ver" : k == 2 ? "Sakinleştir" : "Özür dile";
            string b = k == 4 || k == 3 ? "Sataş" : "İt, sataş";
            reactTimer = Mathf.Max(reactTimer, 6f);   // waits for an answer, looking at the player
            ReplyPrompt.Offer(this, a, b, "Umursama", pick =>
            {
                if (this == null || dead) return;
                replyPick = pick;
                replyAt = Time.time + 1.1f;
                reactTimer = Mathf.Max(reactTimer, 2.5f);
                PlayerController pl = GameManager.I.Player;
                if (pick == 0) Subtitles.Say("Sen", PlayerFriendly[k][rng.Next(2)], UITheme.Cyan);
                else if (pick == 1)
                {
                    Subtitles.Say("Sen", PlayerHostile[k][rng.Next(2)], UITheme.Cyan);
                    // "it": the player shoves them
                    if (k != 4 && k != 3 && pl != null && pl.Avatar != null && (pl.transform.position - transform.position).sqrMagnitude < 3.5f * 3.5f)
                    {
                        CubeAnimator pc = pl.Avatar.GetComponent<CubeAnimator>();
                        if (pc != null) pc.Play("push");
                        Anim("shove_back");
                        Vector3 push = transform.position - pl.transform.position; push.y = 0f;
                        if (push.sqrMagnitude > 0.01f) { Vector3 np = transform.position + push.normalized * 0.4f; if (!Physics.CheckSphere(np + Vector3.up * 0.9f, 0.25f, WallMask, QueryTriggerInteraction.Ignore)) transform.position = np; }
                    }
                }
                else { replyAt = Time.time + 1.6f; }   // the silence takes a moment to sink in
            });
        }

        bool repliedOnce;

        void AnswerReply()
        {
            int pick = replyPick;
            replyPick = -1;
            int k = Mathf.Clamp(reactKind, 0, 4);
            Justice.AddProfile(pick == 0 ? 0.6f : pick == 1 ? -1.2f : 0f, null);
            if (pick == 0)
            {
                if (k == 2 && Hothead && rng.NextDouble() < 0.35) { StartBrawl("Sakin mi? Gel bakalım!"); return; }
                provoke = 0f;
                Anim(k == 4 ? "wave" : rng.NextDouble() < 0.5 ? "shrug" : "laugh");
                Say(k == 4 ? Pick(FriendlyLines) : Pick(CalmLines), null, 12f, true);
                reactTimer = 1.4f;
                WalkAway(transform.position - (GameManager.I.Player.transform.position - transform.position));
                return;
            }
            else if (pick == 1)
            {
                if (Hothead || (temper > 0.55f && rng.NextDouble() < 0.35 + temper * 0.4)) { StartBrawl(Pick(FightLines)); return; }
                // after a jab there are only two outcomes: they run, or they come at you
                if (temper < 0.45f) { Say(Pick(TimidRunLines), UITheme.Amber, 12f, true); reactTimer = 0f; fleeTimer = 4f; OnGunshot(GameManager.I.Player.transform.position); return; }
                StartBrawl(Pick(FightLines));
            }
            else
            {
                Anim(rng.NextDouble() < 0.5 ? "shake_head" : "shrug");
                Say(Pick(IgnoredLines), null, 12f, true);
                reactTimer = 1f;
                WalkAway(transform.position - (GameManager.I.Player.transform.position - transform.position));
            }
        }

        /// <summary>Now and then someone walking past says hello (with the reply options).</summary>
        void MaybeGreet(float dist)
        {
            if (!Cheats.NpcTalk || activity != Act.None || reactTimer > 0f || brawlTimer > 0f || dist > 4.5f || ReplyPrompt.Open || Time.time < nextGreetAt) return;
            PlayerController pl = GameManager.I.Player;
            if (pl.CurrentVehicle != null || pl.IsSprinting) return;
            bool home = OrtakoyMap.GameMode;
            if (rng.NextDouble() > (home ? 0.7 : 0.3) * (1f - temper)) return;
            nextGreetAt = Time.time + (home ? 18f : 30f) + (float)rng.NextDouble() * 30f;
            reactTimer = 3f; reactAge = 0f; reactPlayed = false; reactKind = 4;
        }

        /// <summary>The player stands right in front of this person, staring: after a moment they ask what is up.</summary>
        void PersonalSpace(PlayerController pl, Vector3 playerPos, float dist, float dt)
        {
            if (!Cheats.NpcTalk) return;
            if (pl.CurrentVehicle != null) { personalSpace = Mathf.Min(personalSpace, 0f); return; }
            Vector3 toMe = transform.position - playerPos; toMe.y = 0f;
            bool staring = dist < 1.6f && toMe.sqrMagnitude > 0.01f && Vector3.Dot(pl.transform.forward, toMe.normalized) > 0.6f && !pl.IsSprinting;
            if (staring) personalSpace += dt; else personalSpace = Mathf.Max(personalSpace - dt, Mathf.Min(personalSpace, 0f) + dt);
            if (personalSpace > 1.7f)
            {
                personalSpace = -8f;
                if (activity != Act.None && activity != Act.BenchSit && activity != Act.BusWait) EndActivity(true);
                if (activity == Act.BenchSit || activity == Act.BusWait)
                {
                    if (Cube != null) Cube.LookAt(PlayerHead, 4f);
                    Say(Pick(StareLines), null, 8f, true);
                    return;
                }
                reactTimer = 2.4f; reactAge = 0f; reactPlayed = false; reactKind = 3;
            }
        }

        // =====================================================================================================
        // fighting back
        // =====================================================================================================

        // ---- 7.7: orders for people with a role (bailiffs, an angry driver)
        float stayFor; Vector3 stayAt;
        /// <summary>Go to that place and wait there; 0 seconds ends it.</summary>
        public void Stay(float seconds, Vector3 at) { if (dead) return; if (brawlTimer > 0f) EndBrawl(false); if (activity != Act.None) EndActivity(true); stayFor = seconds; stayAt = at; stateTimer = 0f; }
        public void Shout(string line) { if (!dead) { Anim("angry_shout"); Say(line, UITheme.Bad, 30f, true); } }
        public void Attack(string line) { if (!dead) { stayFor = 0f; StartBrawl(line); } }
        bool Staying(Vector3 playerPos, float dt)
        {
            if (stayFor <= 0f) return false; stayFor -= dt; Vector3 d = stayAt - transform.position; d.y = 0f; rig.anim.SetAiming(false);
            if (d.magnitude > 1.7f) { Move(d.normalized, 2.6f, dt); rig.anim.SetMove(2.6f, true); } else { rig.anim.SetMove(0f, true); Face(playerPos); }
            return true;
        }

        void StartBrawl(string line)
        {
            if (activity != Act.None) EndActivity(true);
            if (Calm.On) { Anim("taunt"); Say(line ?? Pick(FightLines), UITheme.Bad, 18f, true); return; }   // big words only
            ReplyPrompt.Close(this);
            reactTimer = 0f;
            brawlTimer = 22f;
            nextAttack = Time.time + 0.7f + (float)rng.NextDouble() * 0.5f;
            pendingHit = 0f;
            fleeTimer = 0f;
            Loop("fight_stance");
            if (rng.NextDouble() < 0.4) Anim("taunt");
            Say(line ?? Pick(FightLines), UITheme.Bad, 18f, true);
            AlertBystanders(transform.position, 16f, this, false);
        }

        void EndBrawl(bool won)
        {
            brawlTimer = 0f;
            pendingHit = 0f;
            Loop(null);
            if (won) { Anim(rng.NextDouble() < 0.5 ? "taunt" : "victory"); Say(Pick(WinLines), UITheme.Bad, 25f, true); }
            stateTimer = 0f;
        }

        bool UpdateBrawl(PlayerController pl, Vector3 playerPos, float dist, float dt)
        {
            if (brawlTimer <= 0f) return false;
            brawlTimer -= dt;
            if (health < maxHealth * 0.32f)
            {
                // beaten: give up and run
                EndBrawl(false);
                Say(Pick(GiveUpLines), UITheme.Amber, 20f, true);
                Anim("hands_up");
                fleeTimer = 7f;
                return false;
            }
            if (pl.CurrentVehicle != null || GameManager.I.Health <= 0) { EndBrawl(false); return false; }
            if (dist > 20f || brawlTimer <= 0f) { EndBrawl(dist > 20f); return false; }

            Vector3 f = playerPos - transform.position; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), dt * 9f);
            if (Cube != null) Cube.LookAt(PlayerHead, 0.6f);
            rig.anim.SetAiming(false);
            Loop("fight_stance");
            if (dist > 1.45f)
            {
                Vector3 d = FreeDirection(f.normalized);
                if (d.sqrMagnitude > 0.01f) { Move(d, dist > 4f ? 4.6f : 2.4f, dt); rig.anim.SetMove(dist > 4f ? 4.6f : 2.4f, true); }
                else rig.anim.SetMove(0f, true);
            }
            else
            {
                rig.anim.SetMove(0f, true);
                if (dist < 0.85f) Move(-f.normalized, 1.2f, dt);   // a little room to swing
                if (Time.time > nextAttack && Cube != null && !Cube.Busy)
                {
                    double r = rng.NextDouble();
                    float delay;
                    if (r < 0.45) { Cube.PlayPunch(); pendingKind = "yumruk"; pendingDmg = 3f + (float)rng.NextDouble() * 2.5f; delay = 0.16f; }
                    else if (r < 0.63) { Anim("kick_front"); pendingKind = "tekme"; pendingDmg = 5f + (float)rng.NextDouble() * 2f; delay = 0.32f; }
                    else if (r < 0.75) { Anim("roundhouse"); pendingKind = "tekme"; pendingDmg = 7f + (float)rng.NextDouble() * 2f; delay = 0.42f; }
                    else if (r < 0.86 && dist < 1.2f) { Anim("knee_strike"); pendingKind = "diz"; pendingDmg = 5f + (float)rng.NextDouble() * 2f; delay = 0.26f; }
                    else { Anim(rng.NextDouble() < 0.5 ? "dodge_left" : "dodge_right"); pendingKind = null; delay = 0f; }
                    pendingHit = pendingKind != null ? Time.time + delay : 0f;
                    nextAttack = Time.time + 1.0f + (float)rng.NextDouble() * 1.0f;
                }
            }
            if (pendingHit > 0f && Time.time >= pendingHit)
            {
                pendingHit = 0f;
                float reach = pendingKind == "tekme" ? 2.0f : 1.65f;
                if (dist < reach && Vector3.Dot(transform.forward, f.normalized) > 0.55f && !Brawl.Blocks(this, pendingDmg))
                {
                    GameManager.I.DamagePlayer(pendingDmg, pendingKind);
                    if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, playerPos + Vector3.up * 1.3f, 0.7f, UnityEngine.Random.Range(0.85f, 1.1f));
                    if (pl.Avatar != null)
                    {
                        CubeAnimator pc = pl.Avatar.GetComponent<CubeAnimator>();
                        if (pc != null) pc.Play(pendingDmg >= 7f ? "stagger_back" : pendingKind == "yumruk" ? "hit_head" : "hit_gut");
                    }
                    Debug.Log("[NpcLife] hit player " + pendingKind + " dmg=" + pendingDmg.ToString("0.0"));
                }
            }
            return true;
        }

        /// <summary>The player punched this person. Returns true when they fight back (no running away).</summary>
        bool OnMeleeHit(ref float amount)
        {
            if (!CanAct) return false;
            if (activity != Act.None) EndActivity(true);
            reactTimer = 0f;
            if (brawlTimer > 0f)
            {
                double r = rng.NextDouble();
                if (r < 0.2) { Anim("block"); amount *= 0.25f; }
                else if (r < 0.3) { Anim(rng.NextDouble() < 0.5 ? "dodge_left" : "dodge_right"); amount = 0f; }
                else Anim(rng.NextDouble() < 0.5 ? "hit_head" : "hit_gut");
                brawlTimer = Mathf.Max(brawlTimer, 12f);
                return true;
            }
            Anim(rng.NextDouble() < 0.5 ? "hit_head" : "hit_gut");
            float fightBack = temper > 0.8f ? 0.9f : temper > 0.55f ? 0.3f : 0.05f;
            if (health - amount > maxHealth * 0.45f && rng.NextDouble() < fightBack) { StartBrawl(Pick(FightLines)); return true; }
            return false;
        }

        /// <summary>A fight / crime nearby: some people stop and watch (or film it), some run, the rest glance over.</summary>
        public static void AlertBystanders(Vector3 pos, float radius, Pedestrian except, bool crimeScene)
        {
            if (NpcManager.I == null) return;
            List<Pedestrian> all = NpcManager.I.pedestrians;
            bool spoke = false;
            for (int i = 0; i < all.Count; i++)
            {
                Pedestrian p = all[i];
                if (p == null || p == except || !p.CanAct || p.Brawling || p.reactTimer > 0f || p.Ragdolled) continue;
                if ((p.transform.position - pos).sqrMagnitude > radius * radius) continue;
                double r = p.rng.NextDouble();
                if (r < 0.4 + p.curiosity * 0.2)
                {
                    if (p.activity != Act.None) p.EndActivity(true);
                    p.StartWatch(pos, 7f + (float)p.rng.NextDouble() * 6f);
                    if (!spoke) spoke = p.Say(crimeScene ? (p.rng.NextDouble() < 0.5 ? "Hırsız var! Tutun şunu!" : "Polisi arayın!") : WatchLines[p.rng.Next(WatchLines.Length)], UITheme.Amber, 22f);
                }
                else if (r < 0.65) { if (p.activity != Act.None && p.activity != Act.Watch) p.EndActivity(true); p.fleeTimer = 5f; }
                else if (p.Cube != null) p.Cube.LookAt(pos + Vector3.up * 1.4f, 3f);
            }
        }

        /// <summary>The player honked: people nearby turn around, some shout back.</summary>
        public static void OnHorn(Vector3 pos)
        {
            if (NpcManager.I == null) return;
            List<Pedestrian> all = NpcManager.I.pedestrians;
            bool spoke = false;
            for (int i = 0; i < all.Count; i++)
            {
                Pedestrian p = all[i];
                if (p == null || !p.CanAct || p.Brawling || p.Ragdolled) continue;
                float d2 = (p.transform.position - pos).sqrMagnitude;
                if (d2 > 16f * 16f) continue;
                if (p.Cube != null) p.Cube.LookAt(pos + Vector3.up * 1.2f, 2.5f);
                if (!spoke && d2 < 10f * 10f && p.rng.NextDouble() < 0.3 + p.temper * 0.5)
                {
                    spoke = p.Say(HornLines[p.rng.Next(HornLines.Length)], null, 18f);
                    if (spoke && p.activity != Act.BenchSit && p.activity != Act.BusWait) p.Anim(p.temper > 0.6f ? "angry_shout" : "what_gesture");
                }
            }
        }

        // =====================================================================================================
        // daily routine
        // =====================================================================================================

        /// <summary>Called when a civilian picks a new walk target: sometimes they stop to do something instead.</summary>
        bool TryStartActivity()
        {
            if (onRoad || NorthNet.Clear(transform.position, -1) < 0.2f && CityGenerator.InNorth(transform.position) && !OrtakoyMap.PlayerInside) return false;   // not in the middle of the street
            if (!CanAct || activity != Act.None || NpcManager.I == null) return false;
            if (ActiveCount > NpcManager.I.pedestrians.Count * 0.35f) return false;
            float hour = GameManager.I.DayNight != null ? GameManager.I.DayNight.TimeOfDay : 14f;
            bool night = hour < 6.5f || hour > 21.5f;
            bool rain = WeatherSystem.I != null && WeatherSystem.I.RainIntensity > 0.3f;
            if (rain) return rng.NextDouble() < 0.6 && StartBusStop(70f);
            if (OrtakoyMap.PlayerInside) return rng.NextDouble() < 0.12 && StartPhone();

            float wPhone = 0.04f + phoneLove * 0.05f, wLean = 0.045f, wBench = night ? 0.025f : 0.08f, wBus = 0.07f;
            float wChat = night ? 0.015f : 0.02f + social * 0.035f, wWindow = night ? 0.008f : 0.035f, wIdle = 0.025f;
            float r = (float)rng.NextDouble();
            if ((r -= wPhone) < 0f) return StartPhone();
            if ((r -= wLean) < 0f) return StartLean();
            if ((r -= wBench) < 0f) return StartBench(35f);
            if ((r -= wBus) < 0f) return StartBusStop(40f);
            if ((r -= wChat) < 0f) return StartChat();
            if ((r -= wWindow) < 0f) return StartWindow();
            if ((r -= wIdle) < 0f) return StartIdle();
            return false;
        }

        void BeginAct(Act a, Vector3 pos, Vector3 face, float duration)
        {
            if (activity != Act.None) EndActivity(true);
            activity = a;
            actStage = 0;
            actPos = pos;
            face.y = 0f;
            actFace = face.sqrMagnitude > 0.01f ? face.normalized : transform.forward;
            actTimer = duration;
            actGiveUp = 16f;
            actVary = 3f + (float)rng.NextDouble() * 4f;
            ActiveCount++;
            crossStage = crossStage == 3 ? 3 : 0;
        }

        public bool StartPhone()
        {
            BeginAct(Act.Phone, transform.position, transform.forward, 14f + (float)rng.NextDouble() * 26f);
            return true;
        }

        public bool StartIdle()
        {
            BeginAct(Act.Idle, transform.position, transform.forward, 8f + (float)rng.NextDouble() * 12f);
            return true;
        }

        public bool StartLean()
        {
            // the nearest wall towards the block (the building side of the pavement)
            Vector3 o = transform.position + Vector3.up * 1.2f;
            float cx = 30f + Mathf.Round((transform.position.x - 30f) / 60f) * 60f, cz = 30f + Mathf.Round((transform.position.z - 30f) / 60f) * 60f;
            Vector3 toBlock = new Vector3(cx, transform.position.y, cz) - transform.position; toBlock.y = 0f;
            Vector3[] dirs = { toBlock.sqrMagnitude > 1f ? toBlock.normalized : transform.right, transform.right, -transform.right };
            for (int i = 0; i < dirs.Length; i++)
            {
                RaycastHit hit;
                if (!Physics.Raycast(o, dirs[i], out hit, 5f, WallMask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.3f || hit.collider.GetComponentInParent<Vehicle>() != null) continue;
                Vector3 n = hit.normal; n.y = 0f; n.Normalize();
                // a real wall, not a lamp post or a palm: it must continue half a metre to both sides
                Vector3 tan = Vector3.Cross(Vector3.up, n);
                RaycastHit sa, sb;
                if (!Physics.Raycast(o + tan * 0.45f, dirs[i], out sa, hit.distance + 0.4f, WallMask, QueryTriggerInteraction.Ignore) || Vector3.Dot(sa.normal, hit.normal) < 0.9f) continue;
                if (!Physics.Raycast(o - tan * 0.45f, dirs[i], out sb, hit.distance + 0.4f, WallMask, QueryTriggerInteraction.Ignore) || Vector3.Dot(sb.normal, hit.normal) < 0.9f) continue;
                // a wall at least as tall as a person, not a low planter
                if (!Physics.Raycast(hit.point + n * 0.1f + Vector3.up * 0.8f, -n, 0.4f, WallMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 p = hit.point + n * 0.46f; p.y = transform.position.y;
                // nothing low (bench, planter, bin) in the way or in the spot
                if (hit.distance > 0.9f && Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.3f, dirs[i], out RaycastHit low, hit.distance - 0.7f, WallMask, QueryTriggerInteraction.Ignore)) continue;
                if (Crowded(p, 1.0f)) continue;
                if (Verbose) Debug.Log("[NpcLife] lean on " + hit.collider.name + " dist=" + hit.distance.ToString("0.0") + " from=" + transform.position.ToString("0.0") + " hit=" + hit.point.ToString("0.0") + " n=" + n.ToString("0.0"));
                BeginAct(Act.LeanWall, p, n, 22f + (float)rng.NextDouble() * 35f);
                return true;
            }
            return false;
        }

        public bool StartBench(float range)
        {
            int seat;
            StreetSpots.Spot s = StreetSpots.FindFree(StreetSpots.Kind.Bench, transform.position, range, out seat);
            if (s == null || !SeatExists(s, seat)) return false;
            s.sitters[seat] = this;
            actSpot = s; actSeat = seat; actStanding = false;
            BeginAct(Act.BenchSit, s.seats[seat] + s.Forward * 0.6f, s.Forward, 35f + (float)rng.NextDouble() * 50f);
            return true;
        }

        public bool StartBusStop(float range)
        {
            int seat;
            StreetSpots.Spot s = StreetSpots.FindFree(StreetSpots.Kind.BusStop, transform.position, range, out seat);
            bool standing = false;
            if (s != null && !SeatExists(s, seat)) s = null;
            if (s == null || rng.NextDouble() < 0.35)
            {
                int slot;
                StreetSpots.Spot w = StreetSpots.FindFree(StreetSpots.Kind.BusStop, transform.position, range, out slot, true);
                if (w != null) { s = w; seat = slot; standing = true; }
            }
            if (s == null) return false;
            actSpot = s; actSeat = seat; actStanding = standing;
            if (standing) s.waiters[seat] = this; else s.sitters[seat] = this;
            Vector3 target = standing ? StreetSpots.WaitPoint(s, seat) : s.seats[seat] + s.Forward * 0.6f;
            BeginAct(Act.BusWait, target, s.Forward, 25f + (float)rng.NextDouble() * 45f);
            return true;
        }

        bool SeatExists(StreetSpots.Spot s, int seat)
        {
            // the bench may have been smashed (or belongs to a map that is not loaded)
            Vector3 p = s.seats[seat];
            RaycastHit hit;
            return Physics.Raycast(p + Vector3.up * 1.4f, Vector3.down, out hit, 1.3f, WallMask, QueryTriggerInteraction.Ignore) && hit.point.y > s.pos.y + 0.35f;
        }

        public bool StartChat()
        {
            if (NpcManager.I == null) return false;
            List<Pedestrian> all = NpcManager.I.pedestrians;
            Pedestrian best = null; float bd = 12f * 12f;
            for (int i = 0; i < all.Count; i++)
            {
                Pedestrian p = all[i];
                if (p == null || p == this || !p.CanAct || p.activity != Act.None || p.brawlTimer > 0f || p.reactTimer > 0f || p.fleeTimer > 0f || p.crossStage != 0 || p.Ragdolled) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = p; }
            }
            if (best == null) return false;
            Vector3 mid = (transform.position + best.transform.position) * 0.5f;
            Vector3 ab = best.transform.position - transform.position; ab.y = 0f;
            if (ab.sqrMagnitude < 0.01f) ab = transform.forward;
            ab.Normalize();
            float dur = 20f + (float)rng.NextDouble() * 25f;
            BeginAct(Act.Chat, mid - ab * 0.6f, ab, dur);
            best.BeginAct(Act.Chat, mid + ab * 0.6f, -ab, dur);
            partner = best; best.partner = this;
            chatTalker = true; best.chatTalker = false;
            return true;
        }

        public bool StartWindow()
        {
            if (GameManager.I.City == null) return false;
            List<ShopInstance> shops = GameManager.I.City.Shops;
            ShopInstance best = null; float bd = 30f * 30f;
            for (int i = 0; i < shops.Count; i++)
            {
                float d = (shops[i].entrance - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = shops[i]; }
            }
            if (best == null) return false;
            // the shop window runs along the front: stand in front of it, a few metres beside the door
            Vector3 p = best.entrance + new Vector3((float)(rng.NextDouble() * 6.0 - 3.0), 0f, 1.4f);
            p.y = transform.position.y;
            if (Crowded(p, 0.9f)) return false;
            BeginAct(Act.Window, p, Vector3.forward, 10f + (float)rng.NextDouble() * 18f);
            return true;
        }

        void StartWatch(Vector3 pos, float secs)
        {
            Vector3 f = pos - transform.position; f.y = 0f;
            BeginAct(Act.Watch, transform.position, f, secs);
            actStage = 1;
            rig.anim.SetMove(0f, true);
            bool film = rng.NextDouble() < 0.35 + phoneLove * 0.2;
            ShowPhone(film);
            Loop(film ? "phone_text" : rng.NextDouble() < 0.5 ? "arms_crossed" : null);
            actPos = pos;   // what they are watching
            if (Cube != null) Cube.LookAt(pos + Vector3.up * 1.3f, secs);
        }

        bool Crowded(Vector3 p, float r)
        {
            if (NpcManager.I == null) return false;
            List<Pedestrian> all = NpcManager.I.pedestrians;
            for (int i = 0; i < all.Count; i++)
            {
                Pedestrian o = all[i];
                if (o == null || o == this || o.activity == Act.None) continue;
                if ((o.actPos - p).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        bool SkipGroundSnap { get { return activity != Act.None && actStage == 1 && (activity == Act.BenchSit || (activity == Act.BusWait && !actStanding)); } }

        public void EndActivity(bool interrupted)
        {
            if (activity == Act.None) return;
            Act was = activity;
            bool seated = rig != null && rig.anim != null && rig.anim.Seated;
            activity = Act.None;
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            if (actSpot != null)
            {
                if (actStanding) { if (actSeat >= 0 && actSeat < actSpot.waiters.Length && actSpot.waiters[actSeat] == this) actSpot.waiters[actSeat] = null; }
                else if (actSeat >= 0 && actSeat < actSpot.sitters.Length && actSpot.sitters[actSeat] == this) actSpot.sitters[actSeat] = null;
            }
            if (seated)
            {
                rig.anim.SetSeated(false);
                // step off the bench
                Vector3 p = actSpot != null ? actSpot.seats[Mathf.Max(0, actSeat)] + actSpot.Forward * 0.6f : transform.position + transform.forward * 0.6f;
                RaycastHit gh;
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out gh, 3f, WallMask, QueryTriggerInteraction.Ignore)) p.y = gh.point.y + 0.04f;
                transform.position = p;
                if (!interrupted) Anim("stand_up");
            }
            actSpot = null; actSeat = -1;
            Loop(null);
            if (phone != null && phone.activeSelf) { if (!interrupted && !seated) Anim("phone_away"); ShowPhone(false); }
            if (was == Act.Chat && partner != null)
            {
                Pedestrian p = partner;
                partner = null;
                if (p.partner == this) { p.partner = null; p.EndActivity(interrupted); }
            }
            partner = null;
            stateTimer = 0f;
        }

        /// <summary>Drives the current activity. Returns false when there is none.</summary>
        bool UpdateActivity(Vector3 playerPos, float dist, float dt)
        {
            if (activity == Act.None) return false;
            if (actStage == 0)
            {
                actGiveUp -= dt;
                Vector3 d = actPos - transform.position; d.y = 0f;
                bool here = activity == Act.Phone || activity == Act.Idle || d.magnitude < 0.45f;
                if (here) Arrive();
                else if (actGiveUp <= 0f) { EndActivity(true); return false; }
                else
                {
                    float sp = d.magnitude < 2f ? 1.4f : 2.3f;
                    Move(d.normalized, sp, dt);
                    rig.anim.SetMove(sp, true);
                    rig.anim.SetAiming(false);
                }
                return true;
            }

            actTimer -= dt;
            rig.anim.SetMove(0f, true);
            rig.anim.SetAiming(false);
            bool seated = rig.anim.Seated;
            if (seated)
            {
                // sitting: locked to the seat
                transform.position = Vector3.Lerp(transform.position, actSpot != null ? actSpot.seats[actSeat] : transform.position, dt * 8f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(actFace), dt * 8f);
            }
            else
            {
                if (activity == Act.LeanWall || activity == Act.BusWait || activity == Act.Window)
                    transform.position = Vector3.MoveTowards(transform.position, new Vector3(actPos.x, transform.position.y, actPos.z), dt * 1.5f);
                Vector3 face = activity == Act.Watch ? actPos - transform.position : actFace;
                face.y = 0f;
                if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), dt * 5f);
            }

            actVary -= dt;
            if (actVary <= 0f)
            {
                actVary = 4f + (float)rng.NextDouble() * 6f;
                Vary(playerPos, dist, seated);
            }
            if (activity == Act.Chat && (partner == null || partner.activity != Act.Chat)) { EndActivity(true); return false; }
            if (activity != Act.Watch && activity != Act.Chat) Awareness(playerPos, dist, dt);
            if (actTimer <= 0f) EndActivity(false);
            return true;
        }

        void Arrive()
        {
            actStage = 1;
            rig.anim.SetMove(0f, true);
            switch (activity)
            {
                case Act.Phone:
                    ShowPhone(true);
                    Anim("phone_out");
                    Loop(rng.NextDouble() < 0.65 ? "phone_text" : "phone_talk");
                    break;
                case Act.Idle:
                    Loop(rng.NextDouble() < 0.5 ? "arms_crossed" : "wait_idle");
                    break;
                case Act.LeanWall:
                    bool ph = phoneLove > 0.45f;
                    ShowPhone(ph);
                    Loop(ph ? "lean_phone" : "lean_wall");
                    break;
                case Act.BenchSit:
                case Act.BusWait:
                    if (activity == Act.BusWait && actStanding)
                    {
                        double r = rng.NextDouble();
                        bool ph2 = r < phoneLove * 0.6;
                        ShowPhone(ph2);
                        Loop(ph2 ? "phone_text" : r < 0.75 ? "wait_idle" : "arms_crossed");
                        break;
                    }
                    transform.position = actSpot.seats[actSeat];
                    transform.rotation = Quaternion.LookRotation(actFace);
                    rig.anim.SetSeated(true);
                    Anim("sit_down");
                    double s = rng.NextDouble();
                    bool ph3 = s < phoneLove * 0.7;
                    ShowPhone(ph3);
                    Loop(ph3 ? "sit_phone" : s < 0.75 ? "sit_relax" : null);
                    break;
                case Act.Chat:
                    Loop(chatTalker ? "talk_loop" : "listen_loop");
                    break;
                case Act.Window:
                    Loop("window_look");
                    break;
            }
        }

        /// <summary>Small changes every few seconds so a routine never looks frozen.</summary>
        void Vary(Vector3 playerPos, float dist, bool seated)
        {
            double r = rng.NextDouble();
            switch (activity)
            {
                case Act.Phone:
                    if (r < 0.3) Loop(Cube != null && Cube.BaseOverride == "phone_text" ? "phone_talk" : "phone_text");
                    else if (r < 0.4) Anim("laugh");
                    if (Cube != null && Cube.BaseOverride == "phone_talk" && dist < 6f) Say(Pick(PhoneLines), null, 7f);
                    break;
                case Act.BusWait:
                    // look down the road for the bus
                    if (actSpot != null && Cube != null && r < 0.6) Cube.LookAt(actSpot.pos + actSpot.rot * new Vector3(r < 0.3 ? 25f : -25f, 1.5f, -6f), 2.5f);
                    else if (!seated && r < 0.75) Anim("check_watch");
                    break;
                case Act.BenchSit:
                    if (Cube != null && r < 0.5) Cube.LookAt(transform.position + Quaternion.Euler(0f, (float)(rng.NextDouble() * 140.0 - 70.0), 0f) * actFace * 10f + Vector3.up * 1.2f, 3f);
                    break;
                case Act.Chat:
                    // take turns talking
                    if (chatTalker && partner != null && r < 0.55)
                    {
                        chatTalker = false; partner.chatTalker = true;
                        Loop("listen_loop"); partner.Loop("talk_loop");
                        if (r < 0.15) Anim("laugh");
                    }
                    if (dist < 6f && chatTalker) Say(Pick(ChatLines), null, 7f);
                    break;
                case Act.Window:
                    if (r < 0.35) { actPos += new Vector3(rng.NextDouble() < 0.5 ? -1.2f : 1.2f, 0f, 0f); }
                    break;
                case Act.LeanWall:
                case Act.Idle:
                    if (!seated && r < 0.15 && activity == Act.Idle) Anim("stretch");
                    break;
            }
        }

        // =====================================================================================================
        // crime (rare; one at a time, started by StreetCrime)
        // =====================================================================================================

        public void BeginCarTheft(Vehicle v, bool playerCar = false, bool succeeds = false)
        {
            if (activity != Act.None) EndActivity(true);
            crime = Crime.CarTheft; crimeCar = v; crimeStage = 0; crimeT = 0f; crimeCaught = false;
            ownCar = playerCar; ownSucceeds = succeeds;
            v.claimed = true;
            Debug.Log("[NpcLife] car theft started" + (playerCar ? " (PLAYER CAR, " + (succeeds ? "will succeed" : "will fail") + ")" : "") + " " + v.def.id + " at " + v.transform.position.ToString("0"));
        }

        public void BeginRobbery(ShopInstance s)
        {
            if (activity != Act.None) EndActivity(true);
            crime = Crime.Robbery; crimeShop = s; crimeStage = 0; crimeT = 0f; crimeCaught = false;
            Debug.Log("[NpcLife] robbery started " + s.name + " at " + s.entrance.ToString("0"));
        }

        void HideBody(bool hide)
        {
            if (rig != null) rig.gameObject.SetActive(!hide);
            Collider c = GetComponent<Collider>();
            if (c != null) c.enabled = !hide;
        }

        /// <summary>The attempt on the player's car failed (lock held, or the player walked up): alarm, notice, map marker.</summary>
        void MarkOwnFail(Vehicle v, bool alarm)
        {
            if (v != null) v.claimed = true;
            MarkedThief = this;
            GameManager.I.Notify("Biri arabanızı çalmaya çalıştı! Hırsızın konumu haritada gösteriliyor.", UITheme.Amber);
            if (alarm && v != null) v.Horn();
            Debug.Log("[NpcLife] own-car theft FAILED, thief marked" + (alarm ? " (alarm)" : " (busted)"));
        }

        void Escape(string note)
        {
            if (MarkedThief == this) MarkedThief = null;
            if (note != null && GameManager.I != null) GameManager.I.Notify(note, UITheme.Muted);
            Debug.Log("[NpcLife] criminal escaped (" + crime + ")");
            crime = Crime.None;
            Destroy(gameObject);
        }

        /// <summary>The player stopped the criminal: hands up, loot back, reward.</summary>
        void Caught(bool speak = true)
        {
            if (crimeCaught) return;
            crimeCaught = true;
            Justice.AddProfile(6f, "Hırsızı yakaladın: profilin iyileşti");
            if (MarkedThief == this) MarkedThief = null;
            int reward = crime == Crime.Robbery ? UnityEngine.Random.Range(180, 360) : UnityEngine.Random.Range(90, 170);
            GameManager.I.AddMoney(reward, true);
            GameManager.I.Notify((crime == Crime.Robbery ? "Soyguncuyu durdurdun: +" : "Araba hırsızını durdurdun: +") + UIFactory.Money(reward), UITheme.Good);
            if (speak) Say(crime == Crime.Robbery ? "Tamam tamam! Al hepsi senin, vurma!" : "Tamam abi, bir şey yapmadım ki!", UITheme.Amber, 30f, true);
            Debug.Log("[NpcLife] criminal caught (" + crime + ") reward=" + reward);
            if (loot != null) Destroy(loot);
            if (weapon != null && crime == Crime.Robbery) weapon.SetActive(false);
            crimeStage = 9; crimeT = 0f;
        }

        bool UpdateCrime(Vector3 playerPos, float dist, float dt)
        {
            if (crime == Crime.None) return false;
            crimeT += dt;
            PlayerController pl = GameManager.I.Player;
            if (crimeStage == 9)
            {
                // caught: kneel with the hands up, then walk off
                rig.anim.SetMove(0f, true, crimeT < 6f);
                rig.anim.PlayGesture(CharacterAnimator.Gesture.Panic, 0.3f);
                if (crimeT > 8f) { crime = Crime.None; fleeTimer = 6f; despawnTimer = 25f; }
                return true;
            }
            if (crime == Crime.CarTheft) return UpdateCarTheft(pl, playerPos, dist, dt);
            return UpdateRobbery(pl, playerPos, dist, dt);
        }

        bool UpdateCarTheft(PlayerController pl, Vector3 playerPos, float dist, float dt)
        {
            Vehicle v = crimeCar;
            if (crimeStage < 3 && (v == null || !v.IsAlive || (v.driver != null) || (pl.CurrentVehicle == v)))
            {
                // the car is gone: forget it
                Loop(null); crime = Crime.None; stateTimer = 0f; return false;
            }
            if (crimeStage == 0)
            {
                Vector3 door = v.transform.position - v.transform.right * (v.def.width * 0.5f + 0.55f);
                Vector3 d = door - transform.position; d.y = 0f;
                if (d.magnitude < 0.5f || (crimeT > 25f && d.magnitude < 2.5f)) { crimeStage = 1; crimeT = 0f; Loop("lockpick"); Debug.Log("[NpcLife] thief at the door, miss=" + d.magnitude.ToString("0.0")); }
                else if (crimeT > 25f) { Debug.Log("[NpcLife] thief could not reach the car (" + d.magnitude.ToString("0.0") + " m), gives up"); if (!ownCar) v.claimed = false; crime = Crime.None; stateTimer = 0f; return false; }
                else { Vector3 fd = FreeDirection(d.normalized); Move(fd.sqrMagnitude > 0.01f ? fd : d.normalized, 2.6f, dt); rig.anim.SetMove(2.6f, true); }
                if (Cube != null && rng.NextDouble() < dt * 0.5) Cube.LookAt(transform.position + Quaternion.Euler(0f, (float)(rng.NextDouble() * 240.0 - 120.0), 0f) * transform.forward * 8f + Vector3.up * 1.5f, 1.2f);
                return true;
            }
            if (crimeStage == 1)
            {
                rig.anim.SetMove(0f, true);
                Vector3 f = v.transform.right; f.y = 0f;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), dt * 6f);
                // nervous glances over the shoulder
                if (Cube != null && !Cube.Looking && rng.NextDouble() < dt * 0.8) Cube.LookAt(transform.position - transform.forward * 6f + transform.right * (rng.NextDouble() < 0.5 ? 4f : -4f) + Vector3.up * 1.5f, 1f);
                if (dist < 7f && pl.CurrentVehicle == null)
                {
                    Say("Eyvah! Kaçtım ben!", UITheme.Bad, 15f, true);
                    Loop(null); crimeStage = 5; crimeT = 0f; fleeTimer = 0f;
                    AlertBystanders(transform.position, 12f, this, true);
                    if (ownCar) MarkOwnFail(v, false);
                    return true;
                }
                if (ownCar && crimeT > 7.5f && !ownSucceeds)
                {
                    // the lock holds: the alarm goes off, the thief slinks away acting innocent
                    Loop(null);
                    Anim("shake_head");
                    MarkOwnFail(v, true);
                    crimeStage = 6; crimeT = 0f; alarmT = 0f;
                    sneakDir = transform.position - v.transform.position; sneakDir.y = 0f;
                    if (sneakDir.sqrMagnitude < 0.1f) sneakDir = -v.transform.right;
                    sneakDir.Normalize();
                    return true;
                }
                if (crimeT > 7.5f)
                {
                    crimeStage = 2; crimeT = 0f; alarmT = 0f;
                    Loop(null);
                    Anim("open_door");
                    if (!ownCar) AlertBystanders(transform.position, 14f, this, true);
                    if (dist < 90f && !ownCar) GameManager.I.Notify("Biri park halindeki bir arabayı çalıyor!", UITheme.Amber);
                }
                return true;
            }
            if (crimeStage == 2)
            {
                rig.anim.SetMove(0f, true);
                alarmT -= dt;
                if (alarmT <= 0f && !ownCar) { alarmT = 0.45f; v.Horn(); }   // the player's car: unlocked quietly
                if (crimeT > 1.1f)
                {
                    if (ownCar)
                    {
                        GameManager.I.Notify("Biri arabanızı çaldı!", UITheme.Bad);
                        if (Vehicle.LastPlayerCar == v) Vehicle.LastPlayerCar = null;
                    }
                    // in and away
                    HideBody(true);
                    v.parked = false; v.isAI = true; v.roadChase = true; v.cruise = false; v.aiSpeed = 19f;
                    Vector3 away = v.transform.position - playerPos; away.y = 0f;
                    if (away.sqrMagnitude < 1f) away = v.transform.forward;
                    v.aiTarget = v.transform.position + away.normalized * 320f;
                    if (TrafficSystem.I != null) TrafficSystem.I.parked.Remove(v);
                    crimeStage = 3; crimeT = 0f;
                    Debug.Log("[NpcLife] car stolen, driving off");
                }
                return true;
            }
            if (crimeStage == 3)
            {
                if (v != null) transform.position = v.transform.position;
                if (v == null || !v.IsAlive || (v.driver != null) || pl.CurrentVehicle == v)
                {
                    // the car got wrecked or the player took it: the thief jumps out and runs
                    if (v != null) { transform.position = v.transform.position - v.transform.right * (v.def.width * 0.5f + 0.8f); v.isAI = false; }
                    HideBody(false);
                    Say("Lan! Bırak beni!", UITheme.Bad, 20f, true);
                    crimeStage = 5; crimeT = 0f;
                    return true;
                }
                // reroute when it gets close to its target, give up when far away
                if ((v.aiTarget - v.transform.position).sqrMagnitude < 30f * 30f) v.aiTarget = v.transform.position + v.transform.forward * 300f;
                if (crimeT > 80f || (v.transform.position - playerPos).sqrMagnitude > 230f * 230f)
                {
                    if (v.isAI && !(v.driver != null)) Destroy(v.gameObject);
                    Escape(null);
                }
                return true;
            }
            if (crimeStage == 6)
            {
                // failed on the player's car: the alarm wails a while, the thief walks off casually (marked on the maps)
                if (v != null && v.IsAlive && v.driver == null && crimeT < 9f)
                {
                    alarmT -= dt;
                    if (alarmT <= 0f) { alarmT = 0.5f; v.Horn(); }
                }
                if (crimeT > 1.2f)
                {
                    Vector3 fd = FreeDirection(sneakDir);
                    if (fd.sqrMagnitude > 0.01f) sneakDir = Vector3.Slerp(sneakDir, fd, dt * 2f).normalized;
                    Move(sneakDir, 1.5f, dt); rig.anim.SetMove(1.5f, true);
                    if (Cube != null && !Cube.Looking && rng.NextDouble() < dt * 0.6) Cube.LookAt(transform.position - transform.forward * 6f + Vector3.up * 1.5f, 0.8f);
                }
                else rig.anim.SetMove(0f, true);
                // the player spots them: they bolt
                if (pl.CurrentVehicle == null && (dist < 9f || (dist < 26f && CanSee(playerPos))))
                {
                    Say(rng.NextDouble() < 0.5 ? "Eyvah, gördü beni!" : "Ben bir şey yapmadım!", UITheme.Bad, 18f, true);
                    crimeStage = 5; crimeT = 0f; fleeTimer = 0f;
                    Debug.Log("[NpcLife] own-car thief spotted by the player, runs");
                    return true;
                }
                if (crimeT > 150f || dist > 260f) Escape(null);
                return true;
            }
            // 5: busted, running away
            Flee(playerPos, dt);
            fleeTimer = 2f;
            if (crimeT > 22f || dist > 120f) Escape(dist < 120f ? "Hırsız kaçtı." : null);
            return true;
        }

        bool UpdateRobbery(PlayerController pl, Vector3 playerPos, float dist, float dt)
        {
            if (crimeStage == 0)
            {
                Vector3 d = crimeShop.entrance - transform.position; d.y = 0f;
                if (d.magnitude < 1.1f || crimeT > 30f)
                {
                    HideBody(true);
                    crimeStage = 1; crimeT = 0f;
                }
                else { Vector3 fd = FreeDirection(d.normalized); Move(fd.sqrMagnitude > 0.01f ? fd : d.normalized, 2.5f, dt); rig.anim.SetMove(2.5f, true); }
                return true;
            }
            if (crimeStage == 1)
            {
                if (dist > 150f) { Escape(null); return true; }
                if (crimeT < 7f) return true;
                // out of the door with a gun and a bag
                Vector3 outP = crimeShop.entrance + new Vector3(0f, 0f, -1.2f);
                RaycastHit gh;
                if (Physics.Raycast(outP + Vector3.up * 2f, Vector3.down, out gh, 4f, WallMask, QueryTriggerInteraction.Ignore)) outP.y = gh.point.y + 0.04f;
                transform.position = outP;
                HideBody(false);
                if (weapon == null) weapon = WeaponModelFactory.BuildGun(GameData.Weapon("pistol"), rig.handR);
                if (loot == null && rig.torso != null) loot = MeshFactory.Box(rig.torso, "Loot", new Vector3(0f, 0.25f, -0.2f), new Vector3(0.34f, 0.4f, 0.18f), MaterialLibrary.Cloth(new Color(0.12f, 0.12f, 0.14f)), false);
                if (AudioManager.I != null)
                {
                    AudioManager.I.PlaySfx(Sfx.GlassBreak, outP + Vector3.up, 0.8f);
                    AudioManager.I.PlaySfx(Sfx.Siren, outP + Vector3.up * 2f, 0.35f, 1.6f);
                }
                Subtitles.Say("Dükkan sahibi", "Soygun var! Yardım edin, tutun şunu!", UITheme.Bad);
                if (dist < 140f) GameManager.I.Notify("Dükkan soyuldu! Soyguncuyu durdurana ödül var.", UITheme.Amber);
                AlertBystanders(outP, 16f, this, true);
                crimeStage = 2; crimeT = 0f; shootTimer = 2f;
                health = Mathf.Min(health, 60f);
                return true;
            }
            // 2: running with the loot; now and then shoots back at a chaser
            if (health < maxHealth * 0.35f || (dist < 1.4f && pl.CurrentVehicle == null && pl.IsAiming)) { Caught(); return true; }
            if (dist < 16f && pl.CurrentVehicle == null && temper > 0.5f)
            {
                shootTimer -= dt;
                if (shootTimer <= 0f && CanSee(playerPos))
                {
                    shootTimer = 1.6f + (float)rng.NextDouble();
                    Face(playerPos);
                    rig.anim.SetAiming(true);
                    Shoot(playerPos);
                    return true;
                }
            }
            rig.anim.SetAiming(false);
            Flee(playerPos, dt);
            fleeTimer = 2f;
            if (crimeT > 50f || dist > 150f) Escape(dist < 150f ? "Soyguncu kaçtı." : null);
            return true;
        }
    }
}
