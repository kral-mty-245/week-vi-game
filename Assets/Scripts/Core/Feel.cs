using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.10: how the game feels: difficulty, screen shake, the phone's vibration, ringing ears after a blast, looking at the weapon (J) and graphics that tune themselves.</summary>
    public class Feel : MonoBehaviour
    {
        static Feel I; static GameManager G { get { return GameManager.I; } }
        public static float HurtMul { get { if (G == null || G.OnlineMode) return 1f; int i = GraphicsOptions.Hard.Index; return i == 1 ? 0.5f : i == 2 ? 1.6f : 1f; } }
        public static float ShakeMul { get { int i = GraphicsOptions.ShakeAmount.Index; return i == 1 ? 0.4f : i == 2 ? 0f : 1f; } }
        void Awake() { I = this; } void OnDestroy() { if (I == this) I = null; }

        // ------------------------------------------------------------------ vibration (Android)
        static float buzzAt;
        public static void Buzz(int ms)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (GraphicsOptions.Buzz.Index != 0 || Time.unscaledTime < buzzAt) return; buzzAt = Time.unscaledTime + 0.15f + ms * 0.001f;
            try { if (vibrator == null) using (AndroidJavaClass c = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (AndroidJavaObject a = c.GetStatic<AndroidJavaObject>("currentActivity")) vibrator = a.Call<AndroidJavaObject>("getSystemService", "vibrator"); if (vibrator != null) vibrator.Call("vibrate", (long)ms); } catch (Exception) { buzzAt = float.MaxValue; }
#else
            buzzAt = Time.unscaledTime;
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator;
        /// <summary>Only named so that Unity asks for the permission to vibrate.</summary>
        public static void Permission() { Handheld.Vibrate(); }
#endif

        // ------------------------------------------------------------------ ringing ears
        static float ring; AudioLowPassFilter low; AudioSource tone;
        public static void Blast(Vector3 at, float radius)
        {
            if (G == null || G.Player == null || G.Phase != GamePhase.Playing) return; float d = (at - G.Player.transform.position).magnitude, near = Mathf.InverseLerp(9f + radius, 3f, d); if (d < 40f) Buzz(d < 15f ? 260 : 90); if (near > 0.05f) ring = Mathf.Max(ring, near * 4.5f);
        }
        void Ears(float dt)
        {
            if (ring <= 0f && low == null) return; if (low == null) { AudioListener l = FindAnyObjectByType<AudioListener>(); if (l == null) { ring = 0f; return; } low = l.gameObject.AddComponent<AudioLowPassFilter>(); low.cutoffFrequency = 22000f; tone = gameObject.AddComponent<AudioSource>(); tone.clip = Tone(); tone.loop = true; tone.spatialBlend = 0f; tone.playOnAwake = false; tone.bypassListenerEffects = true; }
            ring = G.Phase != GamePhase.Playing ? 0f : Mathf.Max(0f, ring - dt); float k = Mathf.Clamp01(ring / 2.5f); low.enabled = k > 0f; low.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(k)); tone.volume = k * 0.10f * GameSettings.SfxVolume; if (k > 0f && !tone.isPlaying) tone.Play(); else if (k <= 0f && tone.isPlaying) tone.Stop();
        }
        static AudioClip Tone() { const int R = 44100; float[] s = new float[R]; for (int i = 0; i < R; i++) s[i] = Mathf.Sin(i * Mathf.PI * 2f * 4200f / R) * 0.8f + Mathf.Sin(i * Mathf.PI * 2f * 4207f / R) * 0.2f; AudioClip c = AudioClip.Create("Cinlama", R, 1, R, false); c.SetData(s, 0); return c; }

        // ------------------------------------------------------------------ looking at the weapon
        static float look = -1f; const float LookFor = 3.4f;
        /// <summary>Turns the weapon in front of the eyes; called when its place is known.</summary>
        public static void Inspect(ref Vector3 pos, ref Quaternion rot)
        {
            if (look < 0f) return; float t = look / LookFor, k = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) * 5f), a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.5f, t)), b = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, t));
            pos = Vector3.Lerp(pos, new Vector3(0.02f, -0.10f, 0.42f), k); rot = Quaternion.Slerp(rot, Quaternion.Euler(-12f + 20f * b, Mathf.Lerp(-62f, 58f, a) * (1f - b * 0.5f), Mathf.Lerp(18f, -34f, a)), k);
        }
        void Looking(float dt)
        {
            PlayerCombat c = G.Player.Combat; bool can = G.CanControl && !G.IsModalOpen && !G.InVehicle && c != null && c.HasGunInHand && !c.IsReloading && !FunModes.IsAnimal; if (!can || GInput.GetMouseButton(0) || GInput.GetMouseButton(1)) { look = -1f; if (!can) return; }
            if (look >= 0f) { look += dt; if (look >= LookFor) look = -1f; } else if (GInput.GetKeyDown(KeyCode.J)) { if (!FpView.Active) { G.TipOnce("incele", "Silahını incelemek için önce birinci şahıs görüşe geç, sonra J'ye bas."); return; } look = 0f; if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Click, 0.35f, 0.8f); }
        }

        // ------------------------------------------------------------------ self tuning graphics
        float sum, wait = 12f; int frames, calm;
        void TuneSelf()
        {
            if (GraphicsOptions.SelfTune.Index == 0 || Dlss.On) { if (DeviceProfile.Auto < 1f) DeviceProfile.Tune(1f); return; } float dt = Time.unscaledDeltaTime; if (dt > 0.4f || G.IsModalOpen) return; sum += dt; frames++; if (sum < 4f) return; float fps = frames / sum; sum = 0f; frames = 0; if ((wait -= 4f) > 0f) return;
            int aim = Application.targetFrameRate > 0 ? Mathf.Min(60, Application.targetFrameRate) : 60; float k = DeviceProfile.Auto; if (fps < aim * 0.82f && k > 0.62f) { DeviceProfile.Tune(Mathf.Max(0.6f, k - (fps < aim * 0.55f ? 0.2f : 0.1f))); calm = 0; wait = 4f; } else if (fps > aim * 0.97f && k < 1f) { if (++calm >= 6) { DeviceProfile.Tune(Mathf.Min(1f, k + 0.1f)); calm = 0; wait = 8f; } } else calm = 0;
        }

        // ------------------------------------------------------------------ dust and leaves
        static ParticleSystem puff; static Material puffMat;
        static ParticleSystem Puff
        {
            get
            {
                if (puff != null) return puff; GameObject g = new GameObject("Toz"); if (I != null) g.transform.SetParent(I.transform, false); puff = g.AddComponent<ParticleSystem>(); puff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var m = puff.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 420; m.playOnAwake = false; m.loop = true; var e = puff.emission; e.enabled = false; var s = puff.shape; s.enabled = false; var c = puff.colorOverLifetime; c.enabled = true; Gradient q = new Gradient(); q.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) }); c.color = q; var r7 = puff.rotationOverLifetime; r7.enabled = true; r7.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f); var n = puff.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.4f;
                ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>(); Shader sh = Resources.Load<Shader>("Fx/Puf"); puffMat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Toz" }; r.sharedMaterial = puffMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; puff.Play(); return puff;
            }
        }
        public static void Grain(Vector3 at, Vector3 vel, float size, float life, Color c) { ParticleSystem.EmitParams p = new ParticleSystem.EmitParams { position = at, velocity = vel, startSize = size, startLifetime = life, startColor = c, rotation = UnityEngine.Random.value * 360f }; Puff.Emit(p, 1); }
        public static void Dust(Vector3 at, float big) { for (int i = 0; i < 14; i++) { float a = i * 0.449f; Vector3 d = new Vector3(Mathf.Cos(a), 0.18f, Mathf.Sin(a)); Grain(at + d * big * 0.6f, d * big * 2.4f, big * UnityEngine.Random.Range(0.6f, 1.2f), 1.3f, new Color(0.62f, 0.57f, 0.5f, 0.34f)); } }

        void Update() { if (G == null || G.Player == null) return; float dt = Time.deltaTime; Ears(dt); if (G.Phase != GamePhase.Playing) return; Looking(dt); TuneSelf(); }
    }

    /// <summary>7.10: the news of the city (phone > Haberler). Things the player really did come first.</summary>
    public class News : MonoBehaviour
    {
        public struct Item { public string text; public float at; public bool hot; }
        public static readonly List<Item> All = new List<Item>(); static News I; float next = 90f; int turn; WeatherType was; bool first = true; static float quiet;
        void Awake() { I = this; All.Clear(); turn = UnityEngine.Random.Range(0, Quiet.Length); } void OnDestroy() { if (I == this) I = null; }
        /// <summary>Breaking news about something that just happened.</summary>
        public static void Now(string s) { if (GameManager.I == null || GameManager.I.OnlineMode) return; Put(s, true); if (Time.unscaledTime < quiet) return; quiet = Time.unscaledTime + 25f; GameManager.I.Notify("HABER  ·  " + s, UITheme.Amber); }
        static void Put(string s, bool hot) { All.Insert(0, new Item { text = s, at = Time.unscaledTime, hot = hot }); if (All.Count > 14) All.RemoveAt(All.Count - 1); }
        static readonly string[] Quiet =
        {
            "Belediye uyardı: Kaldırımda bisiklet sürenler yayalara dikkat etsin.", "Mahallenin kedisi Pamuk üç gün sonra eve döndü. Yatağında uyuyakalmış.", "Gençler sahilde çöp topladı: 40 torba çöp, 1 tane de kayıp anahtar bulundu.", "Uzmanlar açıkladı: Günde bir tabak meyve yiyenler daha az hasta oluyor.",
            "Halı saha turnuvasında final heyecanı! Kaleci son dakikada gol attı.", "Kütüphane gece yarısına kadar açık olacak. Öğrenciler sevindi.", "Simit fiyatı yerinde saydı, martılar mutlu.", "Trafikte yeni rekor: Bir sürücü üç ışıkta üst üste yeşil yakaladı.",
            "Sokak hayvanları için yeni mama kapları kondu.", "Metroda yer veren gence yolcular alkış tuttu.", "Bir vatandaş 20 yıl önce kaybettiği topu ağaçta buldu.", "Hava tahmincisi: Yağmur yağabilir de yağmayabilir de."
        };
        void Update()
        {
            GameManager g = GameManager.I; if (g == null || g.Phase != GamePhase.Playing || g.OnlineMode) return; WeatherSystem w = WeatherSystem.I; if (w != null && (first || w.Current != was)) { if (!first && w.RainIntensity < 0.2f) Put("HAVA: Şimdi " + w.CurrentName.ToLowerInvariant() + ". Dışarı çıkarken ona göre giyin.", false); first = false; was = w.Current; }
            next -= Time.deltaTime; if (next > 0f) return; next = 210f; Put(Quiet[turn++ % Quiet.Length], false);
        }
    }
}
