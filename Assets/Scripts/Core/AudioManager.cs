using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace ViceCity
{
    public enum Sfx
    {
        Click, Hover, Cash, Footstep, GunPistol, GunRifle, GunSMG, GunShotgun, GunSniper, GunHeavy,
        Explosion, Impact, Reload, Hit, Pickup, Fail, Success, Siren, EngineStart, Phone, Door, Splash, Thunder,
        Horn, CarCrash, MetalPing, Ricochet, GlassBreak, Seagull, Bird, DogBark, DogWhine, Meow, Scream, PedHurt,
        CarDoor, Land, FootstepGrass, FootstepSand, Pump, Whiz, RadioTune, DistantSiren
    }

    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I;

        // Only the player's own stations (files in StreamingAssets/Radio). The old synthesized stations are gone;
        // their generator still makes the menu music.
        public const int StationCount = 5;
        /// <summary>The stations to choose from, in the order of the wheel. The numbers are sent online, so a removed station leaves a gap (0 and 2 are gone).
        /// CRUSH and TR POP have their songs only on some computers (Media/Radio, never downloaded); elsewhere they are not shown.</summary>
        public static List<int> Stations { get { List<int> l = new List<int>(); for (int i = 0; i < StationCount; i++) if (Has(i)) l.Add(i); return l; } }
        static bool Has(int s) { return RadioFiles[s] != null && (s == Manifest || MediaPack.HasLocal(RadioFiles[s])); }
        const int Manifest = 1;
        public static readonly string[] StationNames = { "", "MANIFEST RADIO", "", "CRUSH RADIO", "TR POP RADIO" };
        public static readonly string[] StationGenres = { "", "Manifest", "", "CRUSH", "Metronom Akademi" };
        public static readonly Color[] StationColors = { new Color(0.4f, 1f, 0.55f), new Color(1f, 0.45f, 0.85f), new Color(1f, 0.75f, 0.2f), new Color(1f, 0.32f, 0.34f), new Color(0.35f, 0.8f, 1f) };
        static readonly string[] RadioFiles = { null, "manifest.mp3", null, "crush.mp3", "trpop.mp3" };

        private AudioSource musicA, musicB, engine, siren, ocean, rain, city, ui, skid, crowd, crickets;
        private AudioSource[] pool;
        private int poolIndex;
        AudioSource live;
        float MusicLoud { get { return GameSettings.MusicVolume * musicVolumeTarget * (currentStation >= 0 ? GameSettings.RadioVolume * Score.Duck : 1f); } }
        public bool RadioOn { get { return currentStation >= 0 && musicRequested; } }
        private Coroutine musicRoutine;
        private int currentStation = -1;
        private bool musicRequested;
        private float musicVolumeTarget = 0.7f;

        private AudioClip[] gunPistol, gunRifle, gunSmg, gunShotgun, gunSniper, gunHeavy;
        private AudioClip click, hover, cash, footstep, explosion, impact, reload, hit, pickup, fail, success, sirenClip, engineClip, oceanClip, rainClip, cityClip, phoneClip, doorClip, splashClip, thunderClip;
        // second sound bank (see SfxSynth)
        private AudioClip horn, carCrash, metalPing, ricochet, glassBreak, seagull, dogBark, dogWhine, meow, carDoor, land, stepGrass, stepSand, stepHard, pump, whiz, radioTune, distantSiren, engineStartClip;
        private AudioClip[] birds, screams, hurts;
        private readonly Dictionary<int, AudioClip> tracks = new Dictionary<int, AudioClip>();
        private System.Random rng = new System.Random(20261030);

        void Awake()
        {
            I = this;
            name = "AudioManager";
            CreateSources();
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            BuildSfx();
            Debug.Log("[Audio] sound bank synthesised in " + sw.ElapsedMilliseconds + " ms");
            ApplyVolumes();
            StartCoroutine(LoadOwn());
        }

        void CreateSources()
        {
            musicA = NewSource("MusicA", true, 0f);
            musicB = NewSource("MusicB", true, 0f);
            engine = NewSource("Engine", true, 0f);
            siren = NewSource("Siren", true, 0f);
            ocean = NewSource("Ocean", true, 0f);
            rain = NewSource("Rain", true, 0f);
            city = NewSource("City", true, 0f);
            ui = NewSource("UI", false, 0f);
            skid = NewSource("Skid", true, 0f);
            crowd = NewSource("Crowd", true, 0f);
            crickets = NewSource("Crickets", true, 0f);
            pool = new AudioSource[26];
            for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Sfx" + i, false, 1f);
        }

        AudioSource NewSource(string n, bool loop, float spatial)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = spatial;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 3f;
            s.maxDistance = 95f;
            s.dopplerLevel = 0.2f;
            return s;
        }

        void ApplyVolumes()
        {
            AudioListener.volume = GameSettings.MasterVolume;
            // only the source that is really playing: the other one is silent on purpose
            if (live != null && live.isPlaying) live.volume = MusicLoud;
        }

        void BuildSfx()
        {
            click = Make("ui_click", 0.07f, 1f, t => Mathf.Sin(2f * Mathf.PI * 1350f * t) * Mathf.Exp(-t * 60f) * 0.45f);
            hover = Make("ui_hover", 0.05f, 0.5f, t => Mathf.Sin(2f * Mathf.PI * 720f * t) * Mathf.Exp(-t * 50f) * 0.2f);
            cash = Make("cash", 0.62f, 1f, t =>
            {
                float v = 0;
                float[] notes = { 880f, 1174.7f, 1568f, 2093f };
                for (int i = 0; i < notes.Length; i++)
                {
                    float st = i * 0.09f;
                    if (t > st) v += Mathf.Sin(2f * Mathf.PI * notes[i] * (t - st)) * Mathf.Exp(-(t - st) * 9f) * 0.16f;
                }
                return v;
            });
            footstep = Make("footstep", 0.16f, 1f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * Mathf.Exp(-t * 38f) * 0.32f + Mathf.Sin(2f * Mathf.PI * 80f * t) * Mathf.Exp(-t * 30f) * 0.18f;
            });
            gunPistol = MakeGunSet("pistol", 0.28f, 110f, 24f, 0.65f);
            gunRifle = MakeGunSet("rifle", 0.36f, 75f, 17f, 0.9f);
            gunSmg = MakeGunSet("smg", 0.18f, 160f, 34f, 0.5f);
            gunShotgun = MakeGunSet("shotgun", 0.5f, 58f, 12f, 1.1f);
            gunSniper = MakeGunSet("sniper", 0.6f, 46f, 8f, 1.2f);
            gunHeavy = MakeGunSet("heavy", 0.7f, 38f, 6f, 1.35f);
            explosion = Make("explosion", 1.7f, 1f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * Mathf.Exp(-t * 5.5f) * 0.8f + Mathf.Sin(2f * Mathf.PI * (46f - 12f * t) * t) * Mathf.Exp(-t * 3.2f) * 0.65f;
            });
            impact = Make("impact", 0.22f, 1f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * Mathf.Exp(-t * 44f) * 0.4f + Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 28f) * 0.2f;
            });
            reload = Make("reload", 0.55f, 1f, t =>
            {
                float v = 0;
                if (t < 0.12f) v += Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 50f) * 0.25f;
                if (t > 0.28f && t < 0.45f) v += Mathf.Sin(2f * Mathf.PI * 900f * (t - 0.28f)) * Mathf.Exp(-(t - 0.28f) * 40f) * 0.22f;
                return v;
            });
            hit = Make("hit", 0.16f, 1f, t => Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 28f) * 0.4f);
            pickup = Make("pickup", 0.24f, 1f, t => Mathf.Sin(2f * Mathf.PI * (600f + 900f * t) * t) * Mathf.Exp(-t * 13f) * 0.28f);
            fail = Make("fail", 0.8f, 1f, t => Mathf.Sin(2f * Mathf.PI * (220f - 120f * t) * t) * Mathf.Exp(-t * 4f) * 0.3f);
            success = Make("success", 0.9f, 1f, t =>
            {
                float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f };
                float v = 0;
                for (int i = 0; i < n.Length; i++) { float st = i * 0.13f; if (t > st) v += Mathf.Sin(2f * Mathf.PI * n[i] * (t - st)) * Mathf.Exp(-(t - st) * 5f) * 0.14f; }
                return v;
            });
            phoneClip = Make("phone", 0.5f, 1f, t => Mathf.Sin(2f * Mathf.PI * (880f + 440f * Mathf.Sin(2f * Mathf.PI * 8f * t)) * t) * Mathf.Exp(-t * 7f) * 0.25f);
            doorClip = Make("door", 0.35f, 1f, t => Mathf.Sin(2f * Mathf.PI * 120f * t) * Mathf.Exp(-t * 24f) * 0.3f + (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 35f) * 0.12f);
            splashClip = Make("splash", 0.5f, 1f, t => (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 14f) * 0.28f);
            thunderClip = Make("thunder", 2.4f, 1f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * Mathf.Exp(-t * 1.8f) * 0.5f + Mathf.Sin(2f * Mathf.PI * 38f * t) * Mathf.Exp(-t * 2.2f) * 0.4f;
            });
            sirenClip = MakeLoop("siren", 2f, t =>
            {
                float f = Mathf.Sin(2f * Mathf.PI * 0.5f * t) > 0 ? 880f : 660f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * 0.2f;
            });
            engineClip = MakeLoop("engine", 1f, t =>
            {
                float saw = 2f * (t * 62f - Mathf.Floor(t * 62f + 0.5f));
                return saw * 0.14f + (float)(rng.NextDouble() * 2 - 1) * 0.03f;
            });
            oceanClip = MakeLoop("ocean", 5f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.13f * t);
                return n * 0.09f * mod + Mathf.Sin(2f * Mathf.PI * 0.21f * t) * 0.02f;
            });
            rainClip = MakeLoop("rain", 4f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * 0.1f + Mathf.Sin(2f * Mathf.PI * 0.07f * t) * 0.01f;
            });
            cityClip = MakeLoop("city", 5f, t =>
            {
                float n = (float)(rng.NextDouble() * 2 - 1);
                return n * 0.035f + Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.012f;
            });
            // ---- richer bank: vehicles, voices, animals, surfaces, weapons ----
            horn = SfxSynth.Horn();
            carCrash = SfxSynth.CarCrash();
            metalPing = SfxSynth.MetalPing();
            ricochet = SfxSynth.Ricochet();
            glassBreak = SfxSynth.GlassBreak();
            seagull = SfxSynth.Seagull();
            birds = new[] { SfxSynth.Bird(0), SfxSynth.Bird(1) };
            dogBark = SfxSynth.DogBark();
            dogWhine = SfxSynth.DogWhine();
            meow = SfxSynth.Meow();
            screams = new[] { SfxSynth.Scream(520f), SfxSynth.Scream(300f), SfxSynth.Scream(430f) };
            hurts = new[] { SfxSynth.PedHurt(210f), SfxSynth.PedHurt(150f), SfxSynth.PedHurt(260f) };
            carDoor = SfxSynth.CarDoor();
            engineStartClip = SfxSynth.EngineStart();
            land = SfxSynth.Land();
            stepGrass = SfxSynth.FootstepSoft(1500f, 0.7f);
            stepSand = SfxSynth.FootstepSoft(700f, 1f);
            stepHard = SfxSynth.FootstepHard();
            pump = SfxSynth.Pump();
            whiz = SfxSynth.Whiz();
            radioTune = SfxSynth.RadioTune();
            distantSiren = SfxSynth.DistantSiren();
            // better loops replace the plain-noise ones
            cityClip = SfxSynth.City();
            engineClip = SfxSynth.EngineLoop();
            skid.clip = SfxSynth.Skid(); skid.volume = 0f; skid.Play();
            crowd.clip = SfxSynth.Crowd(); crowd.volume = 0f; crowd.Play();
            crickets.clip = SfxSynth.Crickets(); crickets.volume = 0f; crickets.Play();

            ocean.clip = oceanClip; ocean.Play();
            city.clip = cityClip; city.Play();
            rain.clip = rainClip; rain.volume = 0f; rain.Play();
            siren.clip = sirenClip; siren.volume = 0f; siren.Play();
            engine.clip = engineClip; engine.volume = 0f; engine.Play();
        }

        AudioClip[] MakeGunSet(string n, float seconds, float low, float decay, float gain)
        {
            AudioClip[] arr = new AudioClip[3];
            for (int i = 0; i < arr.Length; i++)
            {
                int seed = rng.Next();
                arr[i] = Make(n + "_" + i, seconds, 1f, t =>
                {
                    System.Random r = new System.Random(seed);
                    float noise = (float)(r.NextDouble() * 2 - 1);
                    float crack = noise * Mathf.Exp(-t * decay) * gain;
                    float body = Mathf.Sin(2f * Mathf.PI * (low - low * 0.45f * t) * t) * Mathf.Exp(-t * 12f) * gain * 0.55f;
                    return Mathf.Clamp(crack + body, -1f, 1f);
                });
            }
            return arr;
        }

        AudioClip Make(string name, float seconds, float gain, Func<float, float> sample)
        {
            int rate = 22050;
            int count = Mathf.Max(8, Mathf.CeilToInt(seconds * rate));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                data[i] = Mathf.Clamp(sample(t) * gain, -1f, 1f);
            }
            AudioClip c = AudioClip.Create(name, count, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        AudioClip MakeLoop(string name, float seconds, Func<float, float> sample)
        {
            int rate = 22050;
            int count = Mathf.CeilToInt(seconds * rate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                data[i] = Mathf.Clamp(sample(t), -1f, 1f);
            }
            // Crossfade the tail into the head for a seamless loop.
            int fade = Mathf.Min(rate / 8, count / 4);
            for (int i = 0; i < fade; i++)
            {
                float f = (float)i / fade;
                data[i] = Mathf.Lerp(data[count - fade + i], data[i], f);
            }
            AudioClip c = AudioClip.Create(name, count, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        AudioClip MakeMusic(int index)
        {
            AudioClip cached;
            if (tracks.TryGetValue(index, out cached)) return cached;

            int rate = 22050;
            float bpm = index == 2 ? 108f : index == 1 ? 112f : index == 4 ? 88f : 96f;
            int bars = 8;
            float beat = 60f / bpm;
            float total = bars * 4f * beat;
            int count = Mathf.CeilToInt(total * rate);
            float[] data = new float[count * 2];
            int[][] chords = new int[][]
            {
                new[] { 57, 60, 64, 67 },   // Am7
                new[] { 53, 57, 60, 64 },   // Fmaj7
                new[] { 48, 52, 55, 59 },   // Cmaj7
                new[] { 55, 59, 62, 65 },   // G7
            };
            if (index == 1) chords = new[] { new[] { 50, 53, 57, 60 }, new[] { 46, 50, 53, 57 }, new[] { 53, 57, 60, 64 }, new[] { 48, 52, 55, 59 } };
            if (index == 2) chords = new[] { new[] { 57, 60, 64, 67 }, new[] { 55, 59, 62, 65 }, new[] { 53, 57, 60, 64 }, new[] { 52, 56, 59, 62 } };
            if (index == 4) chords = new[] { new[] { 50, 53, 57, 60 }, new[] { 46, 50, 53, 57 }, new[] { 43, 46, 50, 53 }, new[] { 45, 49, 52, 55 } };

            float[] bassPat = { 0, 0, 7, 0, 0, 3, 7, 10 };
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float beatPos = t / beat;
                int bar = Mathf.FloorToInt(beatPos / 4f) % 4;
                int[] chord = chords[bar];
                float vL = 0f, vR = 0f;

                // pad
                for (int k = 0; k < chord.Length; k++)
                {
                    float f = 440f * Mathf.Pow(2f, (chord[k] - 69) / 12f);
                    float env = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.06f * t + k);
                    vL += Mathf.Sin(2f * Mathf.PI * f * t) * 0.022f * env;
                    vR += Mathf.Sin(2f * Mathf.PI * f * 1.003f * t + 0.4f) * 0.022f * env;
                }

                // bass eighth-note pulse
                float eighth = beat * 0.5f;
                int step = Mathf.FloorToInt(t / eighth);
                float st = t - step * eighth;
                int note = chord[0] - 12 + Mathf.RoundToInt(bassPat[step % bassPat.Length]);
                float bf = 440f * Mathf.Pow(2f, (note - 69) / 12f);
                float bassEnv = Mathf.Exp(-st * (index == 2 ? 7f : 5f));
                float bass = (Mathf.Sin(2f * Mathf.PI * bf * t) * 0.8f + Mathf.Sin(2f * Mathf.PI * bf * 2f * t) * 0.15f) * bassEnv * 0.10f;
                vL += bass; vR += bass;

                // arpeggio lead
                if (index != 3 || step % 2 == 0)
                {
                    float arp = chord[(step / 1) % chord.Length] + 12 + (index == 4 ? 12 : 0);
                    float af = 440f * Mathf.Pow(2f, (arp - 69) / 12f);
                    float arpEnv = Mathf.Exp(-st * 12f);
                    float lead = Mathf.Sin(2f * Mathf.PI * af * t + Mathf.Sin(2f * Mathf.PI * 5f * t) * 0.2f) * arpEnv * (index == 3 ? 0.018f : 0.030f);
                    vL += lead * 0.8f; vR += lead;
                }

                // kick
                float beatFrac = beatPos - Mathf.Floor(beatPos);
                float kt = beatFrac * beat;
                if (beatPos - Mathf.Floor(beatPos) < 0.28f)
                {
                    float kick = Mathf.Sin(2f * Mathf.PI * (52f - 26f * kt) * kt) * Mathf.Exp(-kt * 30f) * 0.22f;
                    vL += kick; vR += kick;
                }

                // snare on 2 & 4
                int beatInt = Mathf.FloorToInt(beatPos) % 4;
                if ((beatInt == 1 || beatInt == 3) && kt < 0.12f)
                {
                    float sn = ((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-kt * 38f) * 0.13f;
                    vL += sn; vR += sn * 0.9f;
                }

                // hats
                if (beatFrac < 0.035f)
                {
                    float hh = ((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-beatFrac * 90f) * 0.035f;
                    vL += hh; vR += hh;
                }

                data[i * 2] = Mathf.Clamp(vL, -1f, 1f);
                data[i * 2 + 1] = Mathf.Clamp(vR, -1f, 1f);
            }
            // trim to 16-bit-friendly peak and ensure loop seam is quiet-ish
            int fadeN = rate / 10;
            for (int i = 0; i < fadeN; i++)
            {
                float f = (float)i / fadeN;
                data[i * 2] *= f; data[i * 2 + 1] *= f;
                int j = count - 1 - i;
                data[j * 2] *= f; data[j * 2 + 1] *= f;
            }
            AudioClip clip = AudioClip.Create("track_" + index, count, 2, rate, false);
            clip.SetData(data, 0);
            tracks[index] = clip;
            return clip;
        }

        public void PlaySfx(Sfx sfx, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = ClipFor(sfx);
            if (clip == null) return;
            AudioSource s = pool[poolIndex];
            poolIndex = (poolIndex + 1) % pool.Length;
            s.transform.position = position;
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * GameSettings.SfxVolume);
            s.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
            s.spatialBlend = position == Vector3.zero ? 0f : 0.85f;
            s.Play();
        }

        public void PlaySfx2D(Sfx sfx, float volume = 1f, float pitch = 1f)
        {
            PlaySfx(sfx, Vector3.zero, volume, pitch);
        }

        // ------------------------------------------------------------------ Taha's own sounds: a mission is done, the player died
        AudioSource own; readonly AudioClip[] ownClips = new AudioClip[2]; static readonly string[] OwnFiles = { "gorev_bitti.mp3", "olum.mp3" };
        IEnumerator LoadOwn()
        {
            for (int i = 0; i < OwnFiles.Length; i++)
            {
                string p = System.IO.Path.Combine(Application.streamingAssetsPath, "Sesler/" + OwnFiles[i]).Replace('\\', '/'), url = p.Contains("://") ? p : new System.Uri(p).AbsoluteUri;
                using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) ownClips[i] = DownloadHandlerAudioClip.GetContent(req); else Debug.LogWarning("[Audio] " + OwnFiles[i] + ": " + req.error);
                }
            }
            Debug.Log("[Audio] kendi sesleri: gorev=" + (ownClips[0] != null) + " olum=" + (ownClips[1] != null));
        }
        void PlayOwn(int i, Sfx instead, float vol)
        {
            if (ownClips[i] == null) { PlaySfx2D(instead, vol); return; }
            if (own == null) own = NewSource("KendiSesi", false, 0f);
            own.Stop(); own.clip = ownClips[i]; own.volume = GameSettings.SfxVolume; own.Play(); Debug.Log("[Audio] caldi: " + OwnFiles[i]);
        }
        public void MissionDone() { PlayOwn(0, Sfx.Success, 0.8f); }
        public void Died() { PlayOwn(1, Sfx.Fail, 0.8f); }

        public void UiClick() { PlaySfx2D(Sfx.Click, 0.55f); }
        public void UiHover() { PlaySfx2D(Sfx.Hover, 0.35f); }

        // 5.0: recorded sound files (CC0, Resources/Audio/Sfx/<Sfx>_N) replace the synthesized ones when present
        System.Collections.Generic.Dictionary<Sfx, AudioClip[]> recorded;
        AudioClip Recorded(Sfx sfx)
        {
            if (recorded == null)
            {
                recorded = new System.Collections.Generic.Dictionary<Sfx, AudioClip[]>();
                // stored as raw .wav bytes: Unity's audio importer (FMOD) fails on this project's non-ASCII path
                var all = new System.Collections.Generic.List<AudioClip>();
                foreach (TextAsset t in Resources.LoadAll<TextAsset>("Audio/Sfx")) { AudioClip w = WavToClip(t.name, t.bytes); if (w != null) all.Add(w); }
                foreach (Sfx s in System.Enum.GetValues(typeof(Sfx)))
                {
                    var list = new System.Collections.Generic.List<AudioClip>();
                    foreach (AudioClip c in all) if (c.name == s.ToString() || c.name.StartsWith(s.ToString() + "_")) list.Add(c);
                    if (list.Count > 0) recorded[s] = list.ToArray();
                }
                Debug.Log("[Audio] recorded sfx: " + recorded.Count + " kinds, " + all.Count + " files");
            }
            AudioClip[] arr;
            return recorded.TryGetValue(sfx, out arr) ? arr[rng.Next(arr.Length)] : null;
        }

        static AudioClip WavToClip(string name, byte[] b)
        {
            if (b == null || b.Length < 44 || b[0] != (byte)'R' || b[8] != (byte)'W') return null;
            int ch = 1, rate = 44100, bits = 16, p = 12;
            while (p + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, p, 4); int size = System.BitConverter.ToInt32(b, p + 4);
                if (id == "fmt ") { ch = System.BitConverter.ToInt16(b, p + 10); rate = System.BitConverter.ToInt32(b, p + 12); bits = System.BitConverter.ToInt16(b, p + 22); }
                else if (id == "data")
                {
                    if (bits != 16) return null;
                    size = Mathf.Min(size, b.Length - p - 8);
                    int frames = size / 2 / ch; float[] data = new float[frames];
                    for (int i = 0; i < frames; i++) { float s = 0f; for (int c = 0; c < ch; c++) s += System.BitConverter.ToInt16(b, p + 8 + (i * ch + c) * 2) / 32768f; data[i] = s / ch; }
                    AudioClip clip = AudioClip.Create(name, Mathf.Max(1, frames), 1, rate, false); clip.SetData(data, 0); return clip;
                }
                p += 8 + size + (size & 1);
            }
            return null;
        }

        AudioClip ClipFor(Sfx sfx)
        {
            AudioClip rec = Mods.Clip(sfx) ?? Recorded(sfx);
            if (rec != null) return rec;
            switch (sfx)
            {
                case Sfx.Click: return click;
                case Sfx.Hover: return hover;
                case Sfx.Cash: return cash;
                case Sfx.Footstep: return footstep;
                case Sfx.GunPistol: return gunPistol[rng.Next(gunPistol.Length)];
                case Sfx.GunRifle: return gunRifle[rng.Next(gunRifle.Length)];
                case Sfx.GunSMG: return gunSmg[rng.Next(gunSmg.Length)];
                case Sfx.GunShotgun: return gunShotgun[rng.Next(gunShotgun.Length)];
                case Sfx.GunSniper: return gunSniper[rng.Next(gunSniper.Length)];
                case Sfx.GunHeavy: return gunHeavy[rng.Next(gunHeavy.Length)];
                case Sfx.Explosion: return explosion;
                case Sfx.Impact: return impact;
                case Sfx.Reload: return reload;
                case Sfx.Hit: return hit;
                case Sfx.Pickup: return pickup;
                case Sfx.Fail: return fail;
                case Sfx.Success: return success;
                case Sfx.Phone: return phoneClip;
                case Sfx.Door: return doorClip;
                case Sfx.Splash: return splashClip;
                case Sfx.Thunder: return thunderClip;
                case Sfx.Siren:
                case Sfx.Horn: return horn;
                case Sfx.EngineStart: return engineStartClip;
                case Sfx.CarCrash: return carCrash;
                case Sfx.MetalPing: return metalPing;
                case Sfx.Ricochet: return ricochet;
                case Sfx.GlassBreak: return glassBreak;
                case Sfx.Seagull: return seagull;
                case Sfx.Bird: return birds[rng.Next(birds.Length)];
                case Sfx.DogBark: return dogBark;
                case Sfx.DogWhine: return dogWhine;
                case Sfx.Meow: return meow;
                case Sfx.Scream: return screams[rng.Next(screams.Length)];
                case Sfx.PedHurt: return hurts[rng.Next(hurts.Length)];
                case Sfx.CarDoor: return carDoor;
                case Sfx.Land: return land;
                case Sfx.FootstepGrass: return stepGrass;
                case Sfx.FootstepSand: return stepSand;
                case Sfx.Pump: return pump;
                case Sfx.Whiz: return whiz;
                case Sfx.RadioTune: return radioTune;
                case Sfx.DistantSiren: return distantSiren;
            }
            return null;
        }

        public void PlayGun(WeaponClass cls)
        {
            switch (cls)
            {
                case WeaponClass.Pistol: PlaySfx2D(Sfx.GunPistol, 0.75f, UnityEngine.Random.Range(0.94f, 1.05f)); break;
                case WeaponClass.Rifle: PlaySfx2D(Sfx.GunRifle, 0.8f, UnityEngine.Random.Range(0.95f, 1.04f)); break;
                case WeaponClass.SMG: PlaySfx2D(Sfx.GunSMG, 0.7f, UnityEngine.Random.Range(0.96f, 1.05f)); break;
                case WeaponClass.Shotgun: PlaySfx2D(Sfx.GunShotgun, 0.9f, UnityEngine.Random.Range(0.94f, 1.04f)); break;
                case WeaponClass.Sniper: PlaySfx2D(Sfx.GunSniper, 0.95f, UnityEngine.Random.Range(0.96f, 1.02f)); break;
                case WeaponClass.Heavy: PlaySfx2D(Sfx.GunHeavy, 1f, UnityEngine.Random.Range(0.93f, 1.02f)); break;
                case WeaponClass.Melee: PlaySfx2D(Sfx.Impact, 0.5f, 1.2f); break;
                default: PlaySfx2D(Sfx.GunPistol, 0.6f); break;
            }
        }

        public void PlayFootstep(bool run)
        {
            // surface by location: sand on the beaches, grass in the parks, hard concrete everywhere else
            Sfx s = Sfx.Footstep;
            if (GameManager.I != null && GameManager.I.Player != null)
            {
                Vector3 p = GameManager.I.Player.transform.position;
                if (p.x > 530f || p.z < -528f) s = Sfx.FootstepSand;
            }
            if (s == Sfx.Footstep) { PlayClip(stepHard, run ? 0.5f : 0.32f, UnityEngine.Random.Range(0.85f, 1.15f)); return; }
            PlaySfx2D(s, run ? 0.5f : 0.32f, UnityEngine.Random.Range(0.85f, 1.15f));
        }

        void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource s = pool[poolIndex];
            poolIndex = (poolIndex + 1) % pool.Length;
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * GameSettings.SfxVolume);
            s.pitch = pitch;
            s.spatialBlend = 0f;
            s.Play();
        }

        // ------------------------------------------------------------------ menu music (synth, not a radio station)

        public bool MenuMusicOn { get; private set; }

        public void PlayMenuMusic()
        {
            if (MenuMusicOn) return;
            MenuMusicOn = true;
            currentStation = -1;
            musicRequested = true;
            musicVolumeTarget = 0.55f;
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(PlayTheme());
        }

        AudioClip theme;
        /// <summary>7.11: the composed theme of the main menu (Sesler/tema.ogg); the old synth tune if it cannot be read.</summary>
        IEnumerator PlayTheme()
        {
            if (theme == null)
            {
                string p = System.IO.Path.Combine(Application.streamingAssetsPath, "Sesler/tema.ogg").Replace('\\', '/'), url = p.Contains("://") ? p : new System.Uri(p).AbsoluteUri;
                using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.OGGVORBIS))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) theme = DownloadHandlerAudioClip.GetContent(req); else Debug.LogWarning("[Audio] tema: " + req.error);
                }
                Debug.Log("[Audio] tema=" + (theme != null ? theme.length.ToString("0.0") : "yok"));
            }
            if (MenuMusicOn) yield return CrossfadeMusic(theme != null ? theme : MakeMusic(3));
        }

        public void StopMenuMusic(float fade = 0.6f)
        {
            if (!MenuMusicOn) return;
            MenuMusicOn = false;
            StopMusic(fade);
        }

        /// <summary>Old entry point (menus / loading screen): plays the menu music.</summary>
        public void StartMusic(int station, float volume = 0.7f) { PlayMenuMusic(); }

        public void StopMusic(float fade = 0.6f)
        {
            musicRequested = false;
            currentStation = -1;
            MenuMusicOn = false;
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(FadeOutMusic(fade));
        }

        // ------------------------------------------------------------------ radio

        public int CurrentStation { get { return currentStation; } }
        public bool MusicRequested { get { return musicRequested; } }
        /// <summary>The station last chosen by the player (it plays again in the next vehicle).</summary>
        public int LastStation;
        /// <summary>The radio is off until the player picks a station (and after they switch it off).</summary>
        public bool RadioMuted = true;

        /// <summary>
        /// Shared "broadcast" clock: every station is a live channel whose position is this clock modulo the track
        /// length, so getting into another car resumes where it was, and in an online game (server time) every
        /// player (driver and passengers) hears the same moment.
        /// </summary>
        public static System.Func<double> RadioClock;
        static double Clock() { return RadioClock != null ? RadioClock() : Time.realtimeSinceStartupAsDouble; }

        /// <summary>Kept for old callers: the vehicle / passenger radio is driven by GameManager every frame.</summary>
        public void CarRadioOn() { }
        public void CarRadioOff() { }

        /// <summary>The player picked a station (or switched the radio off with station &lt; 0).</summary>
        public void ChooseStation(int station)
        {
            if (station < 0 || station >= StationCount) { RadioMuted = true; SetRadio(-1); return; }
            RadioMuted = false;
            LastStation = station;
            SetRadio(station);
        }

        /// <summary>Radio off (the wheel's first slot).</summary>
        public void RadioOff() { RadioMuted = true; SetRadio(-1); }

        /// <summary>Plays this station (live position) or stops the radio (-1). Cheap to call every frame.</summary>
        public void SetRadio(int station)
        {
            if (station >= StationCount) station = -1;
            if (MenuMusicOn && station < 0) return;
            if (station == currentStation && (station < 0 || musicRequested)) return;
            MenuMusicOn = false;
            if (station < 0) { if (musicRequested) StopMusic(0.5f); currentStation = -1; return; }
            currentStation = station;
            musicRequested = true;
            musicVolumeTarget = 0.7f;
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(PlayStation(station));
        }

        private readonly Dictionary<int, AudioClip> radioClips = new Dictionary<int, AudioClip>();

        /// <summary>Loads the station's track from StreamingAssets/Radio and loops it from the live position.</summary>
        IEnumerator PlayStation(int station)
        {
            if (!Has(station)) { musicB.Stop(); yield break; }   // a passenger without the song: silence
            if (station == Manifest && !MediaPack.Ready(MediaPack.Pack.Radio))
            {
                // 4.12: the songs are an optional download — pause and ask
                musicRequested = false;
                MediaPack.Ask(MediaPack.Pack.Radio, () => ChooseStation(station));
                yield break;
            }
            AudioClip clip;
            if (!radioClips.TryGetValue(station, out clip))
            {
                // StreamingAssets/Radio/<file> (inside the APK on Android)
                string url = MediaPack.Url(MediaPack.Pack.Radio, RadioFiles[station]);   // downloaded copy, else the shipped one
                using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
                {
                    DownloadHandlerAudioClip dh = req.downloadHandler as DownloadHandlerAudioClip;
                    // compressed in memory, not streamed: a streamed clip cannot jump to the live position
                    if (dh != null) { dh.streamAudio = false; dh.compressed = true; }
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && dh != null) clip = dh.audioClip;
                    else Debug.LogWarning("[Radio] cannot load " + url + ": " + req.error);
                }
                if (clip != null) radioClips[station] = clip;
            }
            if (currentStation != station) yield break;
            if (clip == null || clip.length < 1f) { musicRoutine = null; yield break; }
            AudioSource src = musicB;
            src.Stop();
            src.clip = clip; src.volume = 0f; src.loop = true;
            src.Play();
            src.time = (float)(Clock() % clip.length);   // seek after Play: before it the position does not stick
            Debug.Log("[Radio] " + StationNames[station] + " at " + src.time.ToString("0.0") + "s / " + clip.length.ToString("0") + "s");
            musicA.Stop();
            live = src;
            float resync = 0f;
            while (currentStation == station)
            {
                src.volume = Mathf.Lerp(src.volume, MusicLoud, Time.unscaledDeltaTime * 4f);
                // stay on the broadcast clock (hitches, another player's clock in an online game)
                resync += Time.unscaledDeltaTime;
                if (resync > 2f)
                {
                    resync = 0f;
                    float want = (float)(Clock() % clip.length);
                    float diff = Mathf.Abs(src.time - want);
                    if (diff > 0.6f && diff < clip.length - 0.6f) src.time = want;
                }
                yield return null;
            }
        }


        IEnumerator CrossfadeMusic(AudioClip clip)
        {
            AudioSource from = live == musicB ? musicB : musicA;
            AudioSource to = from == musicA ? musicB : musicA; live = to;
            to.clip = clip; to.volume = 0; to.loop = true; to.Play();
            float t = 0;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime * 1.8f;
                from.volume = Mathf.Lerp(from.volume, 0f, Time.unscaledDeltaTime * 4f);
                to.volume = Mathf.Lerp(to.volume, MusicLoud, Time.unscaledDeltaTime * 4f);
                yield return null;
            }
            from.Stop();
        }

        IEnumerator FadeOutMusic(float duration)
        {
            live = null; float a = musicA.volume, b = musicB.volume;
            float t = 0;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                musicA.volume = Mathf.Lerp(a, 0f, t / duration);
                musicB.volume = Mathf.Lerp(b, 0f, t / duration);
                yield return null;
            }
            musicA.Stop(); musicB.Stop();
        }

        private float enginePitch = 1f;

        /// <summary>
        /// Engine note follows a six-gear "rev" model: pitch climbs through each gear and drops on the shift,
        /// which sells speed far better than one smooth rising tone.
        /// </summary>
        /// <summary>7.7: exhaust from the workshop: 0 stock, 1 sport, 2 race, 3 silent; -1 = no engine (bicycle, scooter).</summary>
        public static int Pipe; float pop;
        public void SetEngine(bool active, float speed01, float throttle = 1f, float rev = -1f)
        {
            if (engine == null) return;
            if (!active) { engine.volume = 0f; engine.pitch = 1f; enginePitch = 1f; return; }
            float x = Mathf.Clamp01(speed01) * 5.9f;
            float inGear = x - Mathf.Floor(x);
            float rpm = 0.22f + 0.78f * inGear;
            if (speed01 < 0.02f) rpm = 0.2f + 0.15f * Mathf.Clamp01(throttle);   // idle (blips with throttle)
            if (rev >= 0f) rpm = 0.16f + 0.84f * rev;   // shifting by hand
            float target = Mathf.Lerp(0.62f, 2.0f, rpm);
            enginePitch = Mathf.Lerp(enginePitch, target, Time.unscaledDeltaTime * 14f);
            engine.pitch = enginePitch;
            engine.volume = Mathf.Lerp(0.1f, 0.4f, Mathf.Clamp01(speed01 * 0.6f + rpm * 0.4f)) * GameSettings.SfxVolume;
            if (Pipe == 0) return; if (Pipe < 0) { engine.volume = 0f; return; }
            engine.pitch *= Pipe == 1 ? 0.84f : Pipe == 2 ? 0.72f : 1.06f; engine.volume *= Pipe == 1 ? 1.4f : Pipe == 2 ? 1.75f : 0.4f;
            if (Pipe == 2 && throttle < 0.05f && speed01 > 0.22f && rpm > 0.4f && Time.unscaledTime > pop) { pop = Time.unscaledTime + UnityEngine.Random.Range(0.07f, 0.34f); PlaySfx2D(Sfx.Impact, 0.3f, UnityEngine.Random.Range(1.5f, 2.1f)); }
        }

        /// <summary>Tyre squeal: slip01 is how sideways the car is travelling (0..1).</summary>
        public void SetSkid(float slip01)
        {
            if (skid == null) return;
            skid.volume = Mathf.MoveTowards(skid.volume, Mathf.Clamp01(slip01) * 0.5f * GameSettings.SfxVolume, Time.unscaledDeltaTime * 4f);
            skid.pitch = 0.9f + slip01 * 0.35f;
        }

        // ---------------------------------------------------------------- living-city ambience

        private float ambTimer = 4f;
        private float crowdTimer;
        private float crowdLevel;
        private float coastSmooth;

        void Update()
        {
            Score.Ensure();
            if (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing || GameManager.I.Player == null)
            {
                // menus / loading: no sea, wind or rain behind the music
                foreach (AudioSource s in new[] { ocean, city, rain }) if (s != null && s.volume > 0f) s.volume = Mathf.MoveTowards(s.volume, 0f, Time.unscaledDeltaTime);
                if (crowd != null && crowd.volume > 0f) crowd.volume = Mathf.MoveTowards(crowd.volume, 0f, Time.unscaledDeltaTime);
                if (crickets != null && crickets.volume > 0f) crickets.volume = Mathf.MoveTowards(crickets.volume, 0f, Time.unscaledDeltaTime);
                if (skid != null && skid.volume > 0f) skid.volume = 0f;
                return;
            }

            float dt = Time.deltaTime;
            Vector3 pp = GameManager.I.Player.transform.position;
            float night = GameManager.I.DayNight != null ? GameManager.I.DayNight.NightAmount : 0f;
            float rainAmount = WeatherSystem.I != null ? WeatherSystem.I.RainIntensity : 0f;

            // distance to the sea decides how loud the waves are
            float coast = Mathf.Max(Mathf.Clamp01((pp.x - 380f) / 170f), Mathf.Clamp01((-pp.z - 380f) / 160f));
            coastSmooth = Mathf.Lerp(coastSmooth, coast, dt * 1.5f);
            if (ocean != null) ocean.volume = GameSettings.SfxVolume * Mathf.Lerp(0.04f, 0.34f, coastSmooth);
            if (city != null) city.volume = GameSettings.SfxVolume * Mathf.Lerp(0.2f, 0.06f, coastSmooth) * (GameManager.I.InVehicle ? 0.6f : 1f);

            // a murmur that swells with the number of people nearby
            crowdTimer -= dt;
            if (crowdTimer <= 0f)
            {
                crowdTimer = 1f;
                int n = 0;
                if (NpcManager.I != null)
                    for (int i = 0; i < NpcManager.I.pedestrians.Count; i++)
                    {
                        Pedestrian p = NpcManager.I.pedestrians[i];
                        if (p != null && !p.IsDead && (p.transform.position - pp).sqrMagnitude < 30f * 30f) n++;
                    }
                crowdLevel = Mathf.Clamp01(n / 14f);
            }
            if (crowd != null)
                crowd.volume = Mathf.MoveTowards(crowd.volume, GameSettings.SfxVolume * 0.12f * crowdLevel * (GameManager.I.InVehicle ? 0.3f : 1f), dt * 0.15f);
            if (crickets != null)
                crickets.volume = Mathf.MoveTowards(crickets.volume, GameSettings.SfxVolume * 0.1f * night * (1f - rainAmount) * (1f - coastSmooth * 0.7f), dt * 0.1f);

            // random one-shots from around the player
            ambTimer -= dt;
            if (ambTimer <= 0f)
            {
                ambTimer = UnityEngine.Random.Range(2.5f, 7f);
                float a = UnityEngine.Random.value * Mathf.PI * 2f;
                float r = UnityEngine.Random.Range(25f, 70f);
                Vector3 pos = pp + new Vector3(Mathf.Cos(a) * r, 2f, Mathf.Sin(a) * r);
                float roll = UnityEngine.Random.value;
                if (coastSmooth > 0.3f && roll < 0.35f) PlaySfx(Sfx.Seagull, pos + Vector3.up * 20f, 0.7f, UnityEngine.Random.Range(0.9f, 1.15f));
                else if (night < 0.45f && rainAmount < 0.3f && roll < 0.6f) PlaySfx(Sfx.Bird, pos + Vector3.up * 5f, 0.55f, UnityEngine.Random.Range(0.85f, 1.15f));
                else if (night > 0.5f && roll < 0.45f) PlaySfx(Sfx.DogBark, pos, 0.4f, UnityEngine.Random.Range(0.8f, 1.1f));
                else if (roll > 0.93f && GameManager.I.Wanted == 0) PlaySfx(Sfx.DistantSiren, pp + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 90f, 0.5f);
                else if (roll > 0.82f) PlaySfx(Sfx.Horn, pos, 0.3f, UnityEngine.Random.Range(0.9f, 1.2f));
            }
        }

        public void SetSiren(bool active, float closeness = 1f)
        {
            if (siren == null) return;
            siren.volume = active ? Mathf.Lerp(0f, 0.22f, closeness) * GameSettings.SfxVolume : 0f;
        }

        public void SetRain(bool active, float intensity = 1f)
        {
            if (rain == null) return;
            rain.volume = active ? 0.22f * intensity * GameSettings.SfxVolume : 0f;
        }

        public void Thunder()
        {
            PlaySfx2D(Sfx.Thunder, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f));
        }

        public void SetVolumes()
        {
            ApplyVolumes();
            if (musicRequested && currentStation >= 0)
            {
                musicVolumeTarget = 0.7f;
            }
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }
    }
}
