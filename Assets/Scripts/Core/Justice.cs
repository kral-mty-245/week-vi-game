using System.Collections;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// 4.11 law and reputation:
    /// - A profile per character (Kaan / Elif), -100 (psychopath) .. +100 (model citizen). Good deeds raise it, crimes
    ///   lower it. It changes how people look at you, how hard the police come down and how big the punishment is.
    /// - Police memory: what the police saw while chasing you — your outfit, your car (and its colour) and your face.
    ///   A cop who sees a remembered outfit / car / face recognises you. Change clothes, respray the car or put on the
    ///   mask (K, unlimited) and that memory is useless.
    /// - Provoking a cop: 1 star, guns drawn, "Teslim ol / Kaç". Surrender: cuffs, police car, the station, sign the
    ///   statement, free (a fine). Run: they shoot. A second time: no talk, they tackle you and you spend a night in a cell.
    /// - At 1-3 stars cops try to arrest (taser), only at 4-5 stars (or after you ran) do they shoot to kill.
    /// </summary>
    public class Justice : MonoBehaviour
    {
        public static Justice I;

        // ------------------------------------------------------------------ profile
        static int Ch { get { return NetSession.Common ? 0 : CharacterSwitch.ActiveIndex; } }
        /// <summary>7.11, online: the personality that counts for everybody.</summary>
        public static void SetShared(float v) { int before = ProfileLevel; SlotPrefs.SetFloat("vcProf" + Ch, Mathf.Clamp(v, -100f, 100f)); if (ProfileLevel != before && GameManager.I != null) GameManager.I.Notify("Ortak kişilik: " + ProfileName, ProfileColor); }
        public static float ProfileValue { get { return SlotPrefs.GetFloat("vcProf" + Ch, 0f); } }
        public static void AddProfile(float delta, string why)
        {
            if (Mathf.Abs(delta) < 0.001f) return;
            if (delta > 0f) Kindness.Add(1, "", true);
            int before = ProfileLevel;
            SlotPrefs.SetFloat("vcProf" + Ch, Mathf.Clamp(ProfileValue + delta, -100f, 100f));
            int after = ProfileLevel;
            if (GameManager.I != null)
            {
                if (!string.IsNullOrEmpty(why)) GameManager.I.Notify(why, delta > 0 ? UITheme.Good : UITheme.Bad);
                if (after != before) GameManager.I.Notify(CharacterSwitch.ActiveName + " profili: " + ProfileName, ProfileColor);
            }
        }
        /// <summary>4.15: clears the personality (and police memory counters) of one character, or all when ch < 0.</summary>
        public static void ResetProfile(int ch = -1)
        {
            for (int i = 0; i < 2; i++)
            {
                if (ch >= 0 && i != ch) continue;
                SlotPrefs.DeleteKey("vcProf" + i); SlotPrefs.DeleteKey("vcArrests" + i); SlotPrefs.DeleteKey("vcProvoke" + i);
            }
        }

        /// <summary>0 psychopath, 1 dangerous, 2 normal, 3 respected, 4 model citizen.</summary>
        public static int ProfileLevel
        {
            get { float v = ProfileValue; return v <= -60f ? 0 : v <= -20f ? 1 : v < 10f ? 2 : v < 40f ? 3 : 4; }
        }
        public static string ProfileName { get { return new[] { "PSİKOPAT", "TEHLİKELİ", "NORMAL", "SAYGIN", "ÖRNEK VATANDAŞ" }[ProfileLevel]; } }
        public static Color ProfileColor
        {
            get { return new[] { new Color(1f, 0.15f, 0.2f), new Color(1f, 0.55f, 0.15f), new Color(0.85f, 0.88f, 0.95f), new Color(0.55f, 0.95f, 0.5f), new Color(0.3f, 1f, 0.55f) }[ProfileLevel]; }
        }
        static int Arrests { get { return SlotPrefs.GetInt("vcArrests" + Ch, 0); } set { SlotPrefs.SetInt("vcArrests" + Ch, value); } }
        static int Provocations { get { return SlotPrefs.GetInt("vcProvoke" + Ch, 0); } set { SlotPrefs.SetInt("vcProvoke" + Ch, value); } }

        // ------------------------------------------------------------------ police memory (per character)
        readonly bool[] memClothes = new bool[2], memCar = new bool[2], memFace = new bool[2];
        readonly string[] clothesSig = new string[2];
        readonly Vehicle[] memVehicle = new Vehicle[2];
        readonly Color[] memVehicleColor = new Color[2];
        public bool MemClothes { get { return memClothes[Ch]; } }
        public bool MemCar { get { return memCar[Ch]; } }
        public bool MemFace { get { return memFace[Ch]; } }
        public static bool Masked;
        GameObject maskObj;

        // ------------------------------------------------------------------ police behaviour
        bool fled;
        /// <summary>Police shoot to kill: 4-5 stars, after the player chose "Kaç", or a psychopath at 3+ stars.</summary>
        public static bool Lethal
        {
            get
            {
                GameManager g = GameManager.I;
                if (g == null) return true;
                return g.Wanted >= 4 || (I != null && I.fled) || (g.Wanted >= 3 && ProfileLevel == 0);
            }
        }
        static float lockUntil;
        static bool arresting;
        /// <summary>Tasered or handcuffed: the player can't move.</summary>
        /// <summary>No control for a while (thrown out of a car, getting up).</summary>
        public static void Lock(float seconds) { lockUntil = Time.time + seconds; }
        public static bool PlayerLocked { get { return arresting || Time.time < lockUntil; } }

        float recognizeTimer, recognizeCooldown, patrolTimer = 25f, provokeCooldown;

        // overlay
        float fade;
        string bigText, smallText;
        bool paperOpen; int haggle; string haggleLine;
        /// <summary>7.7: a lawyer hired in the bank app: half the fine, half the night.</summary>
        public static int Lawyer { get { return SlotPrefs.GetInt("avukat"); } set { SlotPrefs.SetInt("avukat", value); } }
        public const float LawyerPrice = 2500f;
        void Haggle()
        {
            if (haggle > 0) return; haggle = 1; float good = 0.45f + Mathf.Clamp(ProfileValue, -50f, 50f) * 0.006f;
            if (Random.value < good) { fineAmount = Mathf.RoundToInt(fineAmount * 0.6f / 10f) * 10; haggleLine = "Komiser: \"Tamam, bu seferlik indiriyorum.\""; }
            else { fineAmount = Mathf.RoundToInt(fineAmount * 1.25f / 10f) * 10; haggleLine = "Komiser: \"Pazar mı burası? Zamlandı!\""; }
            paperBody = Paper(); if (AudioManager.I != null) AudioManager.I.UiClick(); Debug.Log("[Justice] pazarlik " + fineAmount);
        }
        int paperWanted;
        string Paper() { return "İFADE TUTANAĞI\n\nAd: " + CharacterSwitch.ActiveName + "\nSuç: " + CrimeName(paperWanted) + "\nProfil: " + ProfileName + "\n\nPara cezası: $" + fineAmount + (lawyerHere ? "  (avukatın yarıya indirdi)" : "") + "\n\n" + (haggleLine ?? "Bu tutanağı okudum, imzalıyorum."); }
        bool lawyerHere;
        string paperBody;
        int fineAmount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("Justice");
            DontDestroyOnLoad(go);
            I = go.AddComponent<Justice>();
        }

        // ================================================================== update
        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            PlayerController pl = g.Player;
            int ch = Ch;
            if (g.Wanted <= 0) fled = false;

            // the mask (unlimited, K on the keyboard, MASKE on a phone)
            if (GInput.GetKeyDown(KeyCode.K) && g.CanControl) ToggleMask();
            UpdateMaskVisual(pl);

            // what the police see while they chase you goes into their memory
            if (g.PoliceSeesPlayer)
            {
                if (!memClothes[ch] || clothesSig[ch] != OutfitSig(pl)) { memClothes[ch] = true; clothesSig[ch] = OutfitSig(pl); }
                if (!Masked) memFace[ch] = true;
                if (pl.CurrentVehicle != null) { memCar[ch] = true; memVehicle[ch] = pl.CurrentVehicle; memVehicleColor[ch] = pl.CurrentVehicle.PaintColor; }
            }
            // and becomes useless once it no longer matches
            if (memClothes[ch] && clothesSig[ch] != OutfitSig(pl) && !g.PoliceSeesPlayer) { memClothes[ch] = false; g.Disguised(); g.Notify("Kıyafetin değişti: polis seni bu kıyafetle tanımıyor.", UITheme.Good); }
            if (memCar[ch] && (memVehicle[ch] == null || !memVehicle[ch].IsAlive || memVehicle[ch].PaintColor != memVehicleColor[ch]) && !g.PoliceSeesPlayer)
            {
                bool painted = memVehicle[ch] != null && memVehicle[ch].IsAlive;
                memCar[ch] = false; memVehicle[ch] = null;
                if (painted) g.Disguised();
                if (painted) g.Notify("Araba boyandı: polis artık bu arabayı aramıyor.", UITheme.Good);
            }

            UpdatePatrols(g, pl);
            UpdateProvocation(g, pl);
            UpdateRecognition(g, pl);
        }

        static string OutfitSig(PlayerController pl)
        {
            if (pl == null || pl.Avatar == null) return "";
            CharacterRig r = pl.Avatar;
            string s = r.shirtRenderer != null && r.shirtRenderer.sharedMaterial != null ? r.shirtRenderer.sharedMaterial.GetColor("_BaseColor").ToString() : "";
            string p = r.pantsRenderer != null && r.pantsRenderer.sharedMaterial != null ? r.pantsRenderer.sharedMaterial.GetColor("_BaseColor").ToString() : "";
            return CharacterSwitch.ActiveIndex + s + p;
        }

        public void ToggleMask()
        {
            Masked = !Masked;
            if (GameManager.I != null) GameManager.I.Notify(Masked ? "Maskeyi taktın: yüzün görünmüyor." : "Maskeyi çıkardın.", UITheme.Muted);
        }

        void UpdateMaskVisual(PlayerController pl)
        {
            Transform head = pl.Avatar != null ? pl.Avatar.head : null;
            if (maskObj != null && (maskObj.transform.parent != head || !Masked)) { Destroy(maskObj); maskObj = null; }
            if (Masked && maskObj == null && head != null)
            {
                maskObj = MeshFactory.Box(head, "Mask", new Vector3(0f, 0.15f, 0.005f), new Vector3(0.27f, 0.26f, 0.27f), MaterialLibrary.Cloth(new Color(0.06f, 0.06f, 0.07f)), false);
                MeshFactory.Box(maskObj.transform, "EyeL", new Vector3(-0.055f, 0.04f, 0.13f), new Vector3(0.05f, 0.025f, 0.02f), MaterialLibrary.Cloth(new Color(0.85f, 0.85f, 0.85f)), false);
                MeshFactory.Box(maskObj.transform, "EyeR", new Vector3(0.055f, 0.04f, 0.13f), new Vector3(0.05f, 0.025f, 0.02f), MaterialLibrary.Cloth(new Color(0.85f, 0.85f, 0.85f)), false);
            }
        }

        // ------------------------------------------------------------------ foot patrols
        void UpdatePatrols(GameManager g, PlayerController pl)
        {
            if (g.Npcs == null || g.Wanted > 0 || WeatherSystem.PlayerIndoors || g.OnlineMode) return;
            patrolTimer -= Time.deltaTime;
            if (patrolTimer > 0f) return;
            patrolTimer = Random.Range(50f, 90f);
            int near = 0;
            foreach (Pedestrian c in g.Npcs.police) if (c != null && !c.IsDead && (c.transform.position - pl.transform.position).sqrMagnitude < 70f * 70f) near++;
            if (near >= 2) return;
            var lamps = MeshFactory.StreetLamps;
            for (int tries = 0; tries < 20 && lamps.Count > 0; tries++)
            {
                Vector3 l = lamps[Random.Range(0, lamps.Count)];
                float d = Vector3.Distance(l, pl.transform.position);
                if (d < 28f || d > 55f) continue;
                Vector3 pos = l + new Vector3(1.2f, 0.2f, 1.2f);
                g.Npcs.SpawnHostile(pos, true);
                if (Random.value < 0.6f) g.Npcs.SpawnHostile(pos + new Vector3(0.9f, 0f, 0.6f), true);
                break;
            }
        }

        // ------------------------------------------------------------------ provoking the police
        void UpdateProvocation(GameManager g, PlayerController pl)
        {
            provokeCooldown -= Time.deltaTime;
            if (g.Wanted > 0 || g.Npcs == null || provokeCooldown > 0f || pl.CurrentVehicle != null) return;
            Vector3 p = pl.transform.position;
            foreach (Pedestrian c in g.Npcs.police)
            {
                if (c == null || c.IsDead) continue;
                Vector3 to = c.transform.position - p; to.y = 0f;
                float d = to.magnitude;
                bool shove = d < 1.1f && (pl.IsSprinting || GInput.GetMouseButtonDown(0));
                bool aimAt = d < 16f && pl.IsAiming && pl.Combat != null && pl.Combat.HasGunInHand && Vector3.Dot(pl.Cam != null ? pl.Cam.LookDirection : pl.transform.forward, to.normalized) > 0.95f;
                if (shove || aimAt) { OnCopProvoked(c, aimAt); return; }
            }
            if (PoliceCheckpoint.Cop != null && pl.IsAiming && pl.Combat != null && pl.Combat.HasGunInHand)
            {
                Vector3 to = PoliceCheckpoint.Cop.transform.position - p;
                if (to.magnitude < 16f && Vector3.Dot(pl.Cam != null ? pl.Cam.LookDirection : pl.transform.forward, to.normalized) > 0.95f) Confront(PoliceCheckpoint.Cop, "Silahı indir!");
            }
        }

        public void OnCopProvoked(Pedestrian cop, bool serious)
        {
            GameManager g = GameManager.I;
            if (g == null || g.Wanted > 0 || arresting || provokeCooldown > 0f) return;
            Confront(cop != null ? cop.gameObject : null, serious ? "Silahı indir! Eller yukarı!" : "Ne yapıyorsun sen? Dur orada!");
        }

        /// <summary>A cop stops the player: 1 star, guns out, and the choice to surrender or run.</summary>
        public void Confront(GameObject cop, string line)
        {
            GameManager g = GameManager.I;
            if (g == null || arresting || Cheats.NeverWanted) return;
            provokeCooldown = 8f;
            AddProfile(-3f, null);
            if (Provocations >= 1)
            {
                // second time: no talking, the cop tackles you and you go to a cell
                Provocations = Provocations + 1;
                Subtitles.Say("Polis", "Yine mi sen?! Yere yat!", UITheme.Bad);
                Tase(cop != null ? cop.transform.position : g.Player.transform.position, 3f, true);
                StartCoroutine(TackleThenArrest());
                return;
            }
            Provocations = 1;
            g.SetWanted(Mathf.Max(1, g.Wanted), false);
            g.PoliceEta = Time.time;   // they are right here
            Subtitles.Say("Polis", line, UITheme.Bad);
            ReplyPrompt.Offer(cop != null ? (Object)cop : g.Player, "Teslim ol", "Kaç", null, pick =>
            {
                if (pick == 0) { AddProfile(2f, null); BeginArrest(ShouldJail(GameManager.I.Wanted)); }
                else { fled = true; GameManager.I.Notify("Kaçıyorsun: polis ateş edecek!", UITheme.Bad); GameManager.I.SetWanted(Mathf.Max(2, GameManager.I.Wanted)); }
            }, 9f);
        }

        IEnumerator TackleThenArrest()
        {
            yield return new WaitForSeconds(1.4f);
            BeginArrest(true);
        }

        // ------------------------------------------------------------------ recognition by memory
        /// <summary>Does anything the police remember match the player right now?</summary>
        public bool MemoryMatches(out string what)
        {
            int ch = Ch;
            PlayerController pl = GameManager.I != null ? GameManager.I.Player : null;
            what = null;
            if (pl == null) return false;
            if (memCar[ch] && pl.CurrentVehicle != null && pl.CurrentVehicle == memVehicle[ch] && pl.CurrentVehicle.PaintColor == memVehicleColor[ch]) { what = "araba"; return true; }
            if (memFace[ch] && !Masked) { what = "yüz"; return true; }
            if (memClothes[ch] && clothesSig[ch] == OutfitSig(pl)) { what = "kıyafet"; return true; }
            return false;
        }

        void UpdateRecognition(GameManager g, PlayerController pl)
        {
            recognizeCooldown -= Time.deltaTime;
            if (Cheats.NeverWanted || g.Wanted > 0 || recognizeCooldown > 0f || g.Npcs == null || arresting) { recognizeTimer = 0f; return; }
            string what;
            if (!MemoryMatches(out what)) { recognizeTimer = 0f; return; }
            bool seen = false;
            foreach (Pedestrian c in g.Npcs.police)
            {
                if (c == null || c.IsDead) continue;
                float d = Vector3.Distance(c.transform.position, pl.transform.position);
                if (d < (what == "yüz" ? 9f : what == "araba" ? 30f : 18f)) { seen = true; break; }
            }
            recognizeTimer = seen ? recognizeTimer + Time.deltaTime : Mathf.Max(0f, recognizeTimer - Time.deltaTime);
            if (recognizeTimer > 2.5f)
            {
                recognizeTimer = 0f;
                recognizeCooldown = 60f;
                g.SetWanted(1, false);
                g.PoliceEta = Time.time;
                g.Notify("Polis seni tanıdı! (" + what + ")", UITheme.Bad);
            }
        }

        /// <summary>A robbery on camera: the outfit is always on tape, the face only without a mask.</summary>
        public void Witnessed()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) return;
            int ch = Ch;
            memClothes[ch] = true; clothesSig[ch] = OutfitSig(g.Player);
            if (!Masked) { memFace[ch] = true; g.Notify("Güvenlik kamerası yüzünü kaydetti!", UITheme.Bad); }
            else g.Notify("Maskeliydin: kamera yüzünü göremedi.", UITheme.Good);
            SocialFeed.AboutPlayer(Masked ? "Maskeli biri dükkânı soydu! Kamera kaydı dolaşıyor" : "Soygun kamerada! Yüzü net görünüyor, tanıyan var mı?");
            AddProfile(-3f, null);
        }

        public void ForgetAll()
        {
            int ch = Ch;
            memClothes[ch] = memCar[ch] = memFace[ch] = false;
            memVehicle[ch] = null;
        }

        // ------------------------------------------------------------------ taser
        /// <summary>A cop's taser hits the player: down for a moment, no control.</summary>
        public void Tase(Vector3 from, float seconds = 2.4f, bool silent = false)
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) return;
            PlayerController pl = g.Player;
            if (pl.CurrentVehicle != null || arresting) return;   // a second shock during the ride left the body (and the camera) behind
            lockUntil = Time.time + seconds;
            Vector3 to = pl.transform.position + Vector3.up * 1.1f;
            VFX.Tracer(from + Vector3.up * 1.3f, to, new Color(0.4f, 0.8f, 1f));
            if (AudioManager.I != null) AudioManager.I.PlaySfx(Sfx.Hit, to, 0.9f, 1.8f);
            if (!silent) g.Notify("Elektroşok yedin!", UITheme.Bad);
            if (pl.Avatar != null)
            {
                Ragdoll rd = Ragdoll.Of(pl.Avatar);
                if (rd != null && !rd.Active) { rd.Activate((pl.transform.position - from).normalized * 1.5f + Vector3.up, Random.insideUnitSphere); StartCoroutine(StandUp(seconds)); }
            }
        }

        IEnumerator StandUp(float after)
        {
            yield return new WaitForSeconds(after);
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Player.Avatar == null || g.Phase == GamePhase.Dead) yield break;
            Ragdoll rd = g.Player.Avatar.GetComponent<Ragdoll>();
            if (rd != null && rd.Active && g.Health > 0) rd.Deactivate(g.Player.transform);
        }

        // ================================================================== arrest
        public void QaSign() { paperOpen = false; }
        public void QaHaggle() { Haggle(); }
        public bool ShouldJail(int wanted) { return Arrests >= 1 || wanted >= 3 || ProfileLevel == 0; }

        int FineFor(int wanted)
        {
            float k = 1f + Mathf.Max(0f, -ProfileValue) / 50f;   // a bad profile doubles / triples it
            return Mathf.RoundToInt(150f * Mathf.Max(1, wanted) * k / 10f) * 10;
        }

        public void BeginArrest(bool jail)
        {
            SocialFeed.AboutPlayer(jail ? "Polis {N}'i kelepçeleyip götürdü. Bu sefer hapis kokuyor" : "{N} polise teslim oldu, karakola götürüyorlar");
            if (arresting) return;
            StartCoroutine(ArrestRoutine(jail));
        }

        IEnumerator ArrestRoutine(bool jail)
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) yield break;
            arresting = true;
            ReplyPrompt.Close();
            int wanted = Mathf.Max(1, g.Wanted);
            fineAmount = FineFor(wanted); paperWanted = wanted; haggle = 0; haggleLine = null; lawyerHere = Lawyer > 0; if (lawyerHere) { Lawyer = Lawyer - 1; fineAmount = Mathf.RoundToInt(fineAmount * 0.5f / 10f) * 10; }
            PlayerController pl = g.Player;
            if (pl.CurrentVehicle != null) pl.ExitCurrentVehicle(true);
            g.SwitchOpen = true;   // no control, no menus
            g.UpdateCursor();
            bigText = "KELEPÇELENDİN"; smallText = "Polis seni arabaya bindiriyor...";
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Pump, 0.7f);
            yield return new WaitForSeconds(1.6f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { fade = t; yield return null; }
            fade = 1f;
            g.ClearWanted();
            fled = false;
            // the ride to the station
            bigText = "KARAKOLA GÖTÜRÜLÜYORSUN"; smallText = "";
            if (AudioManager.I != null) AudioManager.I.SetSiren(true, 0.4f);
            yield return new WaitForSecondsRealtime(2.2f);
            if (AudioManager.I != null) AudioManager.I.SetSiren(false, 0f);
            Ragdoll rd = pl.Avatar != null ? pl.Avatar.GetComponent<Ragdoll>() : null;
            if (rd != null && rd.Active) rd.Deactivate(pl.transform);
            if (InteriorManager.I != null) InteriorManager.I.ForceLeave();
            Vector3 station = StationDoor(); bool broke = false;   // in the city the player was caught in

            if (jail)
            {
                // a night in the cell: the camera looks out through the barred window, night falls and the sun rises
                bigText = null;
                GameObject cell = BuildCell(out Vector3 camPos, out Vector3 lookAt);
                pl.TeleportTo(CellBase + new Vector3(0f, 0.1f, -1.2f), 0f);
                CameraRig rig = CameraRig.Instance;
                if (rig != null) rig.SetCinematic(true);
                Camera cam = rig != null ? rig.Cam : Camera.main;
                if (cam != null) { cam.transform.position = camPos; cam.transform.rotation = Quaternion.LookRotation(lookAt - camPos); }
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { fade = 1f - t; yield return null; }
                fade = 0f;
                if (!lawyerHere) { yield return JailBreak.Offer(); broke = JailBreak.Escaped; }
                smallText = broke ? "" : "HAPİSTESİN · " + (Arrests + 1) + ". suç kaydı" + (lawyerHere ? "\nAvukatın geldi: bu gece çıkıyorsun" : "");
                DayNightCycle dn = g.DayNight;
                float start = dn != null ? dn.TimeOfDay : 20f;
                float end = start < 8f ? 8f : 32f;   // the next morning at 08:00
                if (lawyerHere || broke) end = start + 2f;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / (broke ? 1.2f : lawyerHere ? 3f : 7f))
                {
                    if (dn != null) { float h = Mathf.Lerp(start, end, t); dn.SetTime(h % 24f); }
                    yield return null;
                }
                if (dn != null) dn.SetTime(end % 24f);
                smallText = null;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f) { fade = t; yield return null; }
                fade = 1f;
                Destroy(cell);
                if (rig != null) rig.SetCinematic(false);
                if (broke) { Vector3 o; float oy; if (StreetSpot.Find(station, 90f, 220f, false, out o, out oy)) station = o + Vector3.up * 0.2f; }
                bigText = broke ? "KAÇTIN!" : lawyerHere ? "SERBESTSİN" : "SABAH OLDU"; smallText = broke ? "Polis yokluğunu fark etmek üzere" : lawyerHere ? "Avukatın seni iki saatte çıkardı" : "Karakoldan serbest bırakıldın";
                yield return new WaitForSecondsRealtime(1.4f);
            }
            else
            {
                // the statement: sign it and you are free (with a fine)
                bigText = null;
                paperBody = Paper();
                paperOpen = true;
                while (paperOpen)
                {
                    if (GInput.GetKeyDown(KeyCode.E) || GInput.GetKeyDown(KeyCode.Return) || ReplyPrompt.PadPressed(0)) paperOpen = false;
                    if (GInput.GetKeyDown(KeyCode.G) || ReplyPrompt.PadPressed(1)) Haggle();
                    yield return null;
                }
                if (AudioManager.I != null) AudioManager.I.UiClick();
            }
            if (!broke) g.AddMoney(-Mathf.Min(fineAmount, Mathf.Max(0f, g.Money)), true);
            Arrests = Arrests + 1;
            ForgetAll();   // the case is closed
            rd = pl.Avatar != null ? pl.Avatar.GetComponent<Ragdoll>() : null;
            if (rd != null && rd.Active) rd.Deactivate(pl.transform);
            pl.SetScripted(false);
            pl.Teleport(station, 180f);
            if (pl.Avatar != null) { pl.Avatar.gameObject.SetActive(true); pl.Avatar.transform.localPosition = Vector3.zero; pl.Avatar.transform.localRotation = Quaternion.identity; }
            CameraRig cr = CameraRig.Instance;
            if (cr != null) { cr.enabled = true; cr.SetCinematic(false); cr.SetVehicle(null); cr.SetTarget(pl.transform, false); cr.SnapBehind(); }
            Debug.Log("[Justice] released at " + station + " player=" + pl.transform.position);
            bigText = null; smallText = null;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { fade = 1f - t; yield return null; }
            fade = 0f;
            arresting = false;
            g.SwitchOpen = false;
            g.UpdateCursor();
            if (broke) { g.SetWanted(3, false); g.Notify("HAPİSTEN KAÇTIN! Polis peşinde, saklan.", UITheme.Pink); } else g.Notify("Serbestsin. Ceza: $" + fineAmount + (jail ? " · 1 gece hapis" : ""), UITheme.Amber);
        }

        static string CrimeName(int wanted)
        {
            return wanted >= 4 ? "Silahlı saldırı" : wanted == 3 ? "Ağır suç" : wanted == 2 ? "Polise direnme" : "Polisi taciz, kamu düzenini bozma";
        }

        static Vector3 StationDoor()
        {
            GameManager g = GameManager.I;
            if (NomiCity.On) return NomiCity.Spawn;
            if (OrtakoyMap.GameMode || OrtakoyMap.PlayerInside)
            {
                foreach (ShopInstance o in OrtakoyMap.I.shops) if (o.kind == ShopKind.Police) return WorldGuard.SafeSpot(o.entrance + Vector3.up * 0.1f);
                return OrtakoyMap.SpawnPoint;
            }
            ShopInstance s = g != null && g.City != null ? g.City.ShopOfKind(ShopKind.Police) : null;
            if (s != null) return s.entrance + (s.entrance - s.center).normalized * 2f + Vector3.up * 0.1f;
            return g != null ? g.LastSafePosition : Vector3.up;
        }

        static readonly Vector3 CellBase = new Vector3(2600f, 0f, 3800f);

        /// <summary>A small cell: concrete walls, a bunk and a barred window to watch the sky through.</summary>
        static GameObject BuildCell(out Vector3 camPos, out Vector3 lookAt)
        {
            GameObject root = new GameObject("JailCell");
            Transform t = root.transform;
            Vector3 b = CellBase;
            Material wall = MaterialLibrary.Concrete, bar = MaterialLibrary.Metal;
            MeshFactory.Box(t, "Floor", b + new Vector3(0f, -0.05f, 0f), new Vector3(4f, 0.1f, 4f), wall, true);
            MeshFactory.Box(t, "Ceil", b + new Vector3(0f, 3f, 0f), new Vector3(4f, 0.1f, 4f), wall, true);
            MeshFactory.Box(t, "WallL", b + new Vector3(-2f, 1.5f, 0f), new Vector3(0.2f, 3f, 4f), wall, true);
            MeshFactory.Box(t, "WallR", b + new Vector3(2f, 1.5f, 0f), new Vector3(0.2f, 3f, 4f), wall, true);
            MeshFactory.Box(t, "WallB", b + new Vector3(0f, 1.5f, -2f), new Vector3(4f, 3f, 0.2f), wall, true);
            // front wall with a window hole (the sky is behind it)
            MeshFactory.Box(t, "WinBelow", b + new Vector3(0f, 0.75f, 2f), new Vector3(4f, 1.5f, 0.2f), wall, true);
            MeshFactory.Box(t, "WinAbove", b + new Vector3(0f, 2.7f, 2f), new Vector3(4f, 0.6f, 0.2f), wall, true);
            MeshFactory.Box(t, "WinL", b + new Vector3(-1.4f, 1.95f, 2f), new Vector3(1.2f, 0.9f, 0.2f), wall, true);
            MeshFactory.Box(t, "WinR", b + new Vector3(1.4f, 1.95f, 2f), new Vector3(1.2f, 0.9f, 0.2f), wall, true);
            for (int i = 0; i < 6; i++) MeshFactory.Box(t, "Bar", b + new Vector3(-0.7f + i * 0.28f, 1.95f, 2f), new Vector3(0.05f, 0.9f, 0.05f), bar, false);
            MeshFactory.Box(t, "Bunk", b + new Vector3(-1.4f, 0.4f, -0.6f), new Vector3(0.9f, 0.15f, 2f), MaterialLibrary.Wood, true);
            camPos = b + new Vector3(0f, 1.75f, 0.6f);
            lookAt = b + new Vector3(0f, 2.15f, 3f);
            return root;
        }

        // ================================================================== overlay
        GUIStyle big, small, paper, btn;
        void OnGUI()
        {
            UITheme.GuiFont();
            if (fade <= 0.001f && bigText == null && smallText == null && !paperOpen) return;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                paper = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
                btn = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            }
            int fs = Mathf.Max(16, Mathf.RoundToInt(Screen.height * 0.045f));
            big.fontSize = fs; small.fontSize = Mathf.RoundToInt(fs * 0.5f); paper.fontSize = Mathf.RoundToInt(fs * 0.48f); btn.fontSize = Mathf.RoundToInt(fs * 0.55f);
            Color old = GUI.color;
            if (fade > 0.001f) { GUI.color = new Color(0f, 0f, 0f, fade); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); }
            GUI.color = Color.white;
            big.normal.textColor = new Color(1f, 0.3f, 0.3f);
            small.normal.textColor = Color.white;
            if (bigText != null) GUI.Label(new Rect(0, Screen.height * 0.38f, Screen.width, fs * 1.5f), bigText, big);
            if (smallText != null) GUI.Label(new Rect(0, Screen.height * (bigText != null ? 0.47f : 0.85f), Screen.width, fs), smallText, small);
            if (paperOpen)
            {
                float w = Mathf.Min(Screen.width * 0.6f, fs * 14f), h = fs * 11f;
                Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                GUI.color = new Color(0.96f, 0.94f, 0.88f, 1f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                paper.normal.textColor = new Color(0.1f, 0.1f, 0.12f);
                GUI.Label(new Rect(r.x + fs * 0.7f, r.y + fs * 0.6f, w - fs * 1.4f, h - fs * 3f), paperBody, paper);
                string pad = (GInput.PadConnected || WheelSupport.On) && !GInput.Mobile ? "  (" + ReplyPrompt.PadGlyph(0) + ")" : GInput.Mobile ? "" : "  [E]";
                bool ask = haggle == 0; string pad2 = (GInput.PadConnected || WheelSupport.On) && !GInput.Mobile ? "  (" + ReplyPrompt.PadGlyph(1) + ")" : GInput.Mobile ? "" : "  [G]";
                if (ReplyPrompt.TapButton(new Rect(r.x + w * (ask ? 0.52f : 0.25f), r.yMax - fs * 1.8f, w * (ask ? 0.43f : 0.5f), fs * 1.3f), new GUIContent("İMZALA" + pad), btn)) paperOpen = false;
                if (ask && ReplyPrompt.TapButton(new Rect(r.x + w * 0.05f, r.yMax - fs * 1.8f, w * 0.43f, fs * 1.3f), new GUIContent("PAZARLIK ET" + pad2), btn)) Haggle();
            }
            GUI.color = old;
        }
    }

    /// <summary>
    /// Now and then the police set up a stop on the road ahead: two cruisers and an officer. Slow down and stop next to
    /// the officer: they check you against what the police remember (car, face, outfit). Drive through and you are wanted.
    /// </summary>
    public class PoliceCheckpoint : MonoBehaviour
    {
        static PoliceCheckpoint I;
        public static GameObject Cop { get { return I != null ? I.cop : null; } }
        public static bool Active(out Vector3 pos) { pos = I != null && I.root != null ? I.center : Vector3.zero; return I != null && I.root != null; }

        GameObject root, cop;
        Vehicle carA, carB;
        Vector3 center, axis;
        float timer = 120f, checkTime;
        int state;   // 0 none, 1 waiting, 2 checking, 3 done
        float passedFrom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            GameObject go = new GameObject("PoliceCheckpoint");
            DontDestroyOnLoad(go);
            I = go.AddComponent<PoliceCheckpoint>();
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-vcCheckpoint") I.timer = 8f;
        }

        void Update()
        {
            GameManager g = GameManager.I;
            if (g == null || g.Player == null || g.Phase != GamePhase.Playing) return;
            PlayerController pl = g.Player;
            if (root == null)
            {
                if (g.Wanted > 0 || pl.CurrentVehicle == null || g.OnlineMode || (OrtakoyMap.PlayerInside || NomiCity.On)) return;
                timer -= Time.deltaTime;
                if (timer > 0f) return;
                timer = Random.Range(160f, 300f);
                TrySpawn(pl);
                return;
            }
            Vector3 p = pl.transform.position;
            float along = Vector3.Dot(p - center, axis);       // negative: before the stop
            float dist = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(center.x, 0f, center.z));
            if (dist > 260f || (state == 3 && dist > 70f)) { Clear(); return; }
            Vehicle v = pl.CurrentVehicle;
            if (state == 1)
            {
                if (dist < 45f && along < 0f && g.Hud != null) g.Hud.SetPrompt("ÇEVİRME: yavaşla ve polisin yanında dur");
                if (v != null && dist < 11f && v.SpeedKmh < 6f) { state = 2; checkTime = 0f; Subtitles.Say("Polis", "İyi günler, rutin kontrol. Ehliyet ruhsat lütfen.", UITheme.Cyan); }
                else if (along > 6f && passedFrom < 0f && dist < 30f)
                {
                    // drove through
                    state = 3;
                    g.SetWanted(Mathf.Max(1, g.Wanted));
                    g.PoliceEta = Time.time + 3f;
                    g.Notify("Çevirmeden kaçtın!", UITheme.Bad);
                    Justice.AddProfile(-4f, null);
                }
                passedFrom = along;
            }
            else if (state == 2)
            {
                if (g.Hud != null) g.Hud.SetPrompt("Kontrol ediliyor...");
                checkTime += Time.deltaTime;
                if (v == null || v.SpeedKmh > 12f) { state = 1; return; }   // left mid-check: treated as driving through next frame
                if (checkTime > 3.2f)
                {
                    state = 3;
                    string what;
                    if (Justice.I != null && Justice.I.MemoryMatches(out what))
                    {
                        g.Notify("Polis seni tanıdı! (" + what + ")", UITheme.Bad);
                        Justice.I.Confront(cop, "Sen aranan kişisin! İn arabadan, eller yukarı!");
                    }
                    else
                    {
                        Subtitles.Say("Polis", "Her şey yolunda, iyi yolculuklar.", UITheme.Good);
                        Justice.AddProfile(1f, null);
                    }
                    if (g.Hud != null) g.Hud.SetPrompt("");
                }
            }
        }

        void TrySpawn(PlayerController pl)
        {
            Vector3 p = pl.transform.position;
            Vector3 f = pl.CurrentVehicle != null ? pl.CurrentVehicle.transform.forward : pl.transform.forward;
            if (CityGenerator.UsingNew)
            {
                // 4.15: curved streets: the player must be on a street; the block goes on the street 150 m ahead
                int r0, i0, r1, i1; Vector3 rp, rt, ap, at;
                if (!CityGenerator.NearestRoadPoint(p, out r0, out i0, out rp, out rt)) return;
                if (new Vector2(rp.x - p.x, rp.z - p.z).magnitude > 8f || !CityGenerator.InNorth(p)) return;
                f.y = 0f;
                if (!CityGenerator.NearestRoadPoint(p + f.normalized * 150f, out r1, out i1, out ap, out at)) return;
                axis = Vector3.Dot(at, f) >= 0f ? at : -at;
                center = new Vector3(ap.x, 0f, ap.z);
            }
            else
            {
            bool zRoad = Mathf.Abs(f.z) > Mathf.Abs(f.x);
            float lineX = Mathf.Round(p.x / 60f) * 60f, lineZ = Mathf.Round(p.z / 60f) * 60f;
            // only on the city grid, when the player is actually driving on a road
            if (p.x < -480f || p.x > 540f || p.z < -480f || p.z > GameData.CityMaxZ) return;
            if (zRoad && Mathf.Abs(p.x - lineX) > 8f) return;
            if (!zRoad && Mathf.Abs(p.z - lineZ) > 8f) return;
            float s = zRoad ? Mathf.Sign(f.z) : Mathf.Sign(f.x);
            axis = zRoad ? new Vector3(0f, 0f, s) : new Vector3(s, 0f, 0f);
            float ahead = (zRoad ? p.z : p.x) + s * 150f;
            float mid = Mathf.Floor(ahead / 60f) * 60f + 30f;   // middle of a block, away from crossings
            center = zRoad ? new Vector3(lineX, 0f, mid) : new Vector3(mid, 0f, lineZ);
            }
            RaycastHit hit;
            if (Physics.Raycast(center + Vector3.up * 40f, Vector3.down, out hit, 80f, ~((1 << 2) | (1 << Pedestrian.PedestrianLayer) | (1 << Pedestrian.VehicleLayer)), QueryTriggerInteraction.Ignore)) center.y = hit.point.y;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            float yaw = Quaternion.LookRotation(axis).eulerAngles.y;
            root = new GameObject("Checkpoint");
            carA = VehicleFactory.Spawn("police", center + side * 5.2f + axis * 2f + Vector3.up * 0.4f, yaw + 35f, true, false);
            carB = VehicleFactory.Spawn("police", center - side * 5.2f - axis * 2f + Vector3.up * 0.4f, yaw - 145f, true, false);
            if (carA != null) carA.claimed = true;
            if (carB != null) carB.claimed = true;
            cop = new GameObject("CheckpointCop");
            cop.transform.position = center - side * 2.2f + Vector3.up * 0.05f;
            cop.transform.rotation = Quaternion.LookRotation(-axis);
            CharacterBuilder.Build(cop.transform, CharacterBuilder.RandomStyle(new System.Random(Random.Range(0, 9999)), false, true), true, "Cop");
            for (int i = -1; i <= 1; i += 2)
            {
                GameObject cone = MeshFactory.Box(root.transform, "Cone", center + side * (i * 3.6f) - axis * 6f + Vector3.up * 0.35f, new Vector3(0.35f, 0.7f, 0.35f), MaterialLibrary.CarPaint(new Color(1f, 0.45f, 0.05f)), false);
                cone.transform.SetParent(root.transform, true);
            }
            state = 1;
            passedFrom = -999f;
            if (GameManager.I != null) GameManager.I.Notify("İleride polis çevirmesi var.", UITheme.Amber);
        }

        void Clear()
        {
            if (root != null) Destroy(root);
            if (cop != null) Destroy(cop);
            if (carA != null && GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle != carA) Destroy(carA.gameObject);
            if (carB != null && GameManager.I != null && GameManager.I.Player != null && GameManager.I.Player.CurrentVehicle != carB) Destroy(carB.gameObject);
            root = null; cop = null; carA = carB = null; state = 0;
        }
    }
}
