using System;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Procedural sound-effect recipes. Everything is synthesised at start-up (no audio files):
    /// filtered noise, formant "voices" for animals and pedestrians, inharmonic metal rings and so on.
    /// 44.1 kHz for one-shots, 22.05 kHz for the long ambience loops.
    /// </summary>
    public static class SfxSynth
    {
        public const int Rate = 44100;
        const float Pi2 = 6.2831853f;
        static readonly System.Random rng = new System.Random(88123);

        // ------------------------------------------------------------------ helpers

        static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }
        static float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        /// <summary>One-pole low-pass filter.</summary>
        class Lp
        {
            float y, a;
            public Lp(float cutoff, int rate) { a = 1f - Mathf.Exp(-Pi2 * cutoff / rate); }
            public float Do(float x) { y += a * (x - y); return y; }
        }

        /// <summary>Band-pass built from two one-pole filters (cheap, but fine for noise textures).</summary>
        class Bp
        {
            Lp lo, hi;
            public Bp(float low, float high, int rate) { lo = new Lp(high, rate); hi = new Lp(low, rate); }
            public float Do(float x) { return lo.Do(x) - hi.Do(x); }
        }

        static float Env(float t, float attack, float length, float release)
        {
            if (t < 0f || t > length) return 0f;
            float a = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            float r = release > 0f ? Mathf.Clamp01((length - t) / release) : 1f;
            return a * r;
        }

        static AudioClip Clip(string name, float seconds, Func<float, float> f, int rate = Rate, float gain = 1f)
        {
            int n = Mathf.Max(16, Mathf.CeilToInt(seconds * rate));
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f((float)i / rate) * gain, -1f, 1f);
            int fade = Mathf.Min(n / 8, rate / 150);   // 6 ms de-click on both ends
            for (int i = 0; i < fade; i++) { float k = (float)i / fade; d[i] *= k; d[n - 1 - i] *= k; }
            AudioClip c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Loop(string name, float seconds, Func<float, float> f, int rate = 22050, float gain = 1f)
        {
            int n = Mathf.CeilToInt(seconds * rate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = f((float)i / rate) * gain;
            int fade = Mathf.Min(rate / 4, n / 4);
            for (int i = 0; i < fade; i++) d[i] = Mathf.Lerp(d[n - fade + i], d[i], (float)i / fade);   // seamless seam
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
            AudioClip c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
        /// <summary>Vowel-like voice: harmonic stack shaped by two formant peaks.</summary>
        static float Voice(float f0, float t, float f1, float f2, float breath, int maxHarm = 14)
        {
            float s = 0f;
            int top = Mathf.Min(maxHarm, Mathf.FloorToInt(8000f / Mathf.Max(60f, f0)));
            float w1 = 1f / (f1 * 0.45f + 120f), w2 = 1f / (f2 * 0.4f + 150f);
            for (int h = 1; h <= top; h++)
            {
                float fh = f0 * h;
                float a = (fh - f1) * w1, b = (fh - f2) * w2;
                float w = Mathf.Exp(-a * a) + 0.55f * Mathf.Exp(-b * b) + 0.05f / h;
                s += w * Mathf.Sin(Pi2 * fh * t + h * 0.7f);
            }
            return s * 0.16f + breath * Noise() * 0.08f;
        }
        // ------------------------------------------------------------------ vehicles

        public static AudioClip Horn()
        {
            Lp lp = new Lp(3200, Rate);
            return Clip("horn", 0.85f, t =>
            {
                float s = 0f;
                float[] f = { 392f, 494f };
                for (int i = 0; i < 2; i++)
                    s += Mathf.Sin(Pi2 * f[i] * t) + 0.5f * Mathf.Sin(Pi2 * f[i] * 2f * t) + 0.3f * Mathf.Sin(Pi2 * f[i] * 3f * t) + 0.12f * Mathf.Sin(Pi2 * f[i] * 5f * t);
                return lp.Do(s) * 0.17f * Env(t, 0.012f, 0.85f, 0.09f);
            });
        }

        public static AudioClip CarCrash()
        {
            Lp lp = new Lp(2600, Rate);
            Lp lp2 = new Lp(600, Rate);
            float[] ring = { 210f, 347f, 589f, 933f, 1480f, 2210f };
            float[] ph = new float[ring.Length];
            for (int i = 0; i < ph.Length; i++) ph[i] = Rand(0f, Pi2);
            // glass/debris tinkles
            float[] tt = new float[10], tf = new float[10];
            for (int i = 0; i < 10; i++) { tt[i] = Rand(0.04f, 0.6f); tf[i] = Rand(2800f, 7000f); }
            return Clip("crash", 1.2f, t =>
            {
                float n = Noise();
                float s = lp.Do(n) * Mathf.Exp(-t * 6.5f) * 0.9f;
                s += Mathf.Sin(Pi2 * (75f - 25f * t) * t) * Mathf.Exp(-t * 9f) * 0.8f;
                s += lp2.Do(n) * Mathf.Exp(-t * 16f) * 1.2f;
                for (int i = 0; i < ring.Length; i++) s += Mathf.Sin(Pi2 * ring[i] * t + ph[i]) * Mathf.Exp(-t * (5f + i * 2.4f)) * 0.1f;
                for (int i = 0; i < 10; i++) if (t > tt[i]) s += Mathf.Sin(Pi2 * tf[i] * (t - tt[i])) * Mathf.Exp(-(t - tt[i]) * 38f) * 0.06f;
                return s * 0.8f;
            });
        }

        public static AudioClip MetalPing()
        {
            return Clip("metalping", 0.45f, t =>
                Mathf.Sin(Pi2 * 1850f * t) * Mathf.Exp(-t * 20f) * 0.2f + Mathf.Sin(Pi2 * 2740f * t) * Mathf.Exp(-t * 28f) * 0.16f
                + Mathf.Sin(Pi2 * 3910f * t) * Mathf.Exp(-t * 36f) * 0.1f + Noise() * Mathf.Exp(-t * 180f) * 0.5f + Mathf.Sin(Pi2 * 240f * t) * Mathf.Exp(-t * 30f) * 0.2f);
        }

        public static AudioClip Ricochet()
        {
            Lp hp = new Lp(1500, Rate);
            return Clip("ricochet", 0.5f, t =>
            {
                float f = 3400f * Mathf.Exp(-t * 3.2f) + 500f;
                float noise = Noise(); noise -= hp.Do(noise);
                return Mathf.Sin(Pi2 * f * t) * Mathf.Exp(-t * 7f) * 0.2f + noise * Mathf.Exp(-t * 40f) * 0.18f;
            });
        }

        public static AudioClip GlassBreak()
        {
            Lp lp = new Lp(2500, Rate);
            float[] tt = new float[18], tf = new float[18];
            for (int i = 0; i < 18; i++) { tt[i] = Rand(0.02f, 0.8f); tf[i] = Rand(2400f, 7800f); }
            return Clip("glass", 1.1f, t =>
            {
                float n = Noise(); float hi = n - lp.Do(n);
                float s = hi * Mathf.Exp(-t * 20f) * 0.6f;
                for (int i = 0; i < 18; i++) if (t > tt[i]) s += Mathf.Sin(Pi2 * tf[i] * (t - tt[i])) * Mathf.Exp(-(t - tt[i]) * 30f) * 0.07f;
                return s;
            });
        }

        public static AudioClip Skid()
        {
            Bp bp = new Bp(850f, 2900f, 22050);
            return Loop("skid", 1f, t =>
            {
                float wob = 0.75f + 0.25f * Mathf.Sin(Pi2 * 6f * t);
                return bp.Do(Noise()) * 1.3f * wob + Mathf.Sin(Pi2 * 520f * t) * 0.03f + Mathf.Sin(Pi2 * 1040f * t) * 0.02f;
            });
        }

        public static AudioClip CarDoor()
        {
            Lp lp = new Lp(900, Rate);
            return Clip("cardoor", 0.45f, t =>
            {
                float n = Noise();
                float s = Mathf.Sin(Pi2 * 95f * t) * Mathf.Exp(-t * 26f) * 0.55f + lp.Do(n) * Mathf.Exp(-t * 36f) * 0.7f;
                if (t > 0.13f) { float u = t - 0.13f; s += n * Mathf.Exp(-u * 260f) * 0.3f + Mathf.Sin(Pi2 * 1700f * u) * Mathf.Exp(-u * 90f) * 0.14f; }
                return s;
            });
        }

        public static AudioClip EngineStart()
        {
            Lp lp = new Lp(500, Rate);
            return Clip("enginestart", 1.5f, t =>
            {
                float s = 0f;
                if (t < 0.62f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Pi2 * 13f * t);   // cranking
                    float saw = 2f * (t * 46f - Mathf.Floor(t * 46f + 0.5f));
                    s += lp.Do(saw) * pulse * 0.6f * Env(t, 0.04f, 0.62f, 0.05f) + Mathf.Sin(Pi2 * 410f * t) * 0.02f * pulse;
                }
                if (t > 0.5f)
                {
                    float u = t - 0.5f;
                    float f = Mathf.Lerp(30f, 44f, 1f - Mathf.Exp(-u * 3.5f));
                    float rumble = 0f;
                    for (int h = 1; h <= 9; h++) rumble += Mathf.Sin(Pi2 * f * h * t + h) / h;
                    s += rumble * 0.22f * Mathf.Clamp01(u * 5f) * (0.5f + 0.5f * Mathf.Exp(-u * 1.2f)) + Noise() * 0.03f * Mathf.Clamp01(u * 4f);
                }
                return s;
            });
        }

        /// <summary>Looping engine: a stack of harmonics of an exact-cycle base tone, with combustion roughness.</summary>
        public static AudioClip EngineLoop()
        {
            Lp lp = new Lp(1800, 22050);
            return Loop("engine", 1f, t =>
            {
                float s = 0f;
                for (int h = 1; h <= 14; h++)
                {
                    float a = 1f / (1f + h * 0.55f);
                    s += Mathf.Sin(Pi2 * 40f * h * t + Mathf.Sin(Pi2 * 8f * t) * 0.35f) * a;
                }
                float pulse = 0.78f + 0.22f * Mathf.Sin(Pi2 * 20f * t);   // firing pulses
                return lp.Do(s * pulse * 0.34f + Noise() * 0.045f);
            });
        }

        public static AudioClip RadioTune()
        {
            Lp lp = new Lp(5200, Rate);
            return Clip("radiotune", 0.55f, t =>
            {
                float f = 500f + 1400f * Mathf.Abs(Mathf.Sin(Pi2 * 1.6f * t));
                float s = Noise() * 0.16f * (0.6f + 0.4f * Mathf.Sin(Pi2 * 31f * t)) + Mathf.Sin(Pi2 * f * t) * 0.07f;
                if (t > 0.18f && t < 0.3f) s += Mathf.Sin(Pi2 * 880f * t) * 0.06f;
                return lp.Do(s) * Env(t, 0.01f, 0.55f, 0.15f);
            });
        }

        // ------------------------------------------------------------------ people and animals

        public static AudioClip Scream(float baseHz)
        {
            return Clip("scream", 1.1f, t =>
            {
                float u = t / 1.1f;
                float f0 = baseHz + 330f * Mathf.Pow(Mathf.Clamp01(u * 2.2f), 0.6f) - 120f * Mathf.Clamp01((u - 0.7f) * 3f);
                f0 += Mathf.Sin(Pi2 * 6.5f * t) * 22f;
                float env = Env(t, 0.03f, 1.1f, 0.25f) * (0.75f + 0.25f * Mathf.Sin(Pi2 * 3f * t));
                return Voice(f0, t, 900f, 2500f, 0.4f) * env;
            });
        }

        public static AudioClip PedHurt(float baseHz)
        {
            return Clip("hurt", 0.34f, t =>
            {
                float f0 = baseHz * Mathf.Lerp(1.1f, 0.75f, t / 0.34f);
                return Voice(f0, t, 520f, 1150f, 0.25f) * Env(t, 0.01f, 0.34f, 0.12f) * 1.2f;
            });
        }

        public static AudioClip DogBark()
        {
            return Clip("dogbark", 0.62f, t =>
            {
                float s = 0f;
                float[] starts = { 0f, 0.27f };
                for (int b = 0; b < 2; b++)
                {
                    float u = t - starts[b];
                    if (u < 0f || u > 0.2f) continue;
                    float f0 = (b == 0 ? 340f : 310f) * (1f - 0.4f * u / 0.2f);
                    s += Voice(f0, u, 750f, 1700f, 0.7f) * Mathf.Exp(-u * 14f) * Mathf.Clamp01(u * 140f);
                }
                return s * 1.6f;
            });
        }

        public static AudioClip DogWhine()
        {
            return Clip("dogwhine", 0.7f, t =>
            {
                float u = t / 0.7f;
                float f0 = 650f + 450f * Mathf.Sin(Mathf.PI * u) + Mathf.Sin(Pi2 * 9f * t) * 25f;
                return Voice(f0, t, 1100f, 2300f, 0.1f) * Env(t, 0.06f, 0.7f, 0.2f) * 1.2f;
            });
        }

        public static AudioClip Meow()
        {
            return Clip("meow", 0.75f, t =>
            {
                float u = t / 0.75f;
                float f0 = 430f + 420f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)) + Mathf.Sin(Pi2 * 7f * t) * 12f;
                float vowel = Mathf.Lerp(900f, 1700f, Mathf.Sin(Mathf.PI * u));   // "mee-ow": the mouth opens then closes
                return Voice(f0, t, vowel, 2600f, 0.15f) * Env(t, 0.05f, 0.75f, 0.2f) * 1.1f;
            });
        }

        public static AudioClip Seagull()
        {
            return Clip("seagull", 1.0f, t =>
            {
                float s = 0f;
                float[] st = { 0f, 0.4f, 0.7f };
                float[] len = { 0.33f, 0.28f, 0.28f };
                float[] pitch = { 1f, 0.88f, 0.8f };
                for (int c = 0; c < 3; c++)
                {
                    float u = (t - st[c]) / len[c];
                    if (u < 0f || u > 1f) continue;
                    float f = (1250f + 650f * Mathf.Sin(Mathf.PI * u)) * pitch[c] + Mathf.Sin(Pi2 * 30f * t) * 70f;
                    float e = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.6f);
                    s += (Mathf.Sin(Pi2 * f * t) + 0.5f * Mathf.Sin(Pi2 * f * 2f * t) + 0.25f * Mathf.Sin(Pi2 * f * 3f * t)) * e * 0.16f;
                }
                return s;
            });
        }

        public static AudioClip Bird(int variant)
        {
            float[] times = variant == 0 ? new[] { 0f, 0.11f, 0.22f, 0.5f, 0.61f } : new[] { 0f, 0.16f, 0.5f };
            float baseF = variant == 0 ? 3000f : 2300f;
            return Clip("bird" + variant, 0.85f, t =>
            {
                float s = 0f;
                for (int i = 0; i < times.Length; i++)
                {
                    float u = (t - times[i]) / 0.085f;
                    if (u < 0f || u > 1f) continue;
                    float f = baseF + 1300f * u * (i % 2 == 0 ? 1f : -0.6f) + Mathf.Sin(Pi2 * 45f * t) * 120f;
                    s += Mathf.Sin(Pi2 * f * t) * Mathf.Sin(Mathf.PI * u) * 0.15f;
                }
                return s;
            });
        }

        // ------------------------------------------------------------------ player / weapons

        public static AudioClip Land()
        {
            Lp lp = new Lp(700, Rate);
            return Clip("land", 0.3f, t => lp.Do(Noise()) * Mathf.Exp(-t * 28f) * 0.9f + Mathf.Sin(Pi2 * 58f * t) * Mathf.Exp(-t * 22f) * 0.45f);
        }

        public static AudioClip FootstepSoft(float cutoff, float level)
        {
            Lp lp = new Lp(cutoff, Rate);
            return Clip("stepsoft", 0.2f, t => lp.Do(Noise()) * Mathf.Exp(-t * 26f) * level * (0.6f + 0.4f * Mathf.Sin(Pi2 * 9f * t)));
        }

        public static AudioClip FootstepHard()
        {
            Lp lp = new Lp(1400, Rate);
            return Clip("stephard", 0.18f, t =>
            {
                float n = Noise();
                return (n - lp.Do(n) * 0.5f) * Mathf.Exp(-t * 90f) * 0.35f + Mathf.Sin(Pi2 * 95f * t) * Mathf.Exp(-t * 34f) * 0.3f + lp.Do(n) * Mathf.Exp(-t * 40f) * 0.25f;
            });
        }

        public static AudioClip Pump()
        {
            Lp hp = new Lp(900, Rate);
            return Clip("pump", 0.6f, t =>
            {
                float s = 0f;
                float[] times = { 0.02f, 0.3f };
                for (int i = 0; i < 2; i++)
                {
                    float u = t - times[i];
                    if (u < 0f) continue;
                    float n = Noise(); n -= hp.Do(n);
                    s += n * Mathf.Exp(-u * 85f) * 0.5f + Mathf.Sin(Pi2 * (i == 0 ? 1250f : 1900f) * u) * Mathf.Exp(-u * 55f) * 0.2f + Mathf.Sin(Pi2 * 160f * u) * Mathf.Exp(-u * 40f) * 0.25f;
                }
                return s;
            });
        }

        public static AudioClip Whiz()
        {
            Lp lp = new Lp(6000, Rate);
            float phase = 0f;
            return Clip("whiz", 0.32f, t =>
            {
                float u = t / 0.32f;
                float f = Mathf.Lerp(4200f, 1300f, u);
                phase += Pi2 * f / Rate;
                return (Mathf.Sin(phase) * 0.12f + lp.Do(Noise()) * 0.1f) * Mathf.Sin(Mathf.PI * u);
            });
        }

        // ------------------------------------------------------------------ ambience loops (22.05 kHz)

        public static AudioClip City()
        {
            Lp lp = new Lp(380, 22050);
            Lp lp2 = new Lp(160, 22050);
            return Loop("city", 6f, t =>
            {
                float n = Noise();
                return lp.Do(n) * 0.5f * (0.7f + 0.3f * Mathf.Sin(Pi2 * 0.5f * t)) + lp2.Do(n) * 0.9f + Mathf.Sin(Pi2 * 50f * t) * 0.014f;
            });
        }

        public static AudioClip Crowd()
        {
            // eight murmuring "voices" with slow syllable-like amplitude changes
            int voices = 5;
            float[] f0 = new float[voices], rate = new float[voices], ph = new float[voices], fm = new float[voices];
            for (int i = 0; i < voices; i++) { f0[i] = Rand(105f, 250f); rate[i] = Rand(0.25f, 0.9f); ph[i] = Rand(0f, 6f); fm[i] = Rand(500f, 900f); }
            return Loop("crowd", 6f, t =>
            {
                float s = 0f;
                for (int i = 0; i < voices; i++)
                {
                    float syl = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Pi2 * rate[i] * 3f * t + ph[i])), 1.6f) * (0.5f + 0.5f * Mathf.Sin(Pi2 * rate[i] * 0.5f * t + ph[i] * 2f));
                    float f = f0[i] * (1f + 0.06f * Mathf.Sin(Pi2 * rate[i] * 2f * t + ph[i]));
                    s += Voice(f, t, fm[i] + 250f * Mathf.Sin(Pi2 * rate[i] * t), 1700f, 0.5f, 9) * syl;
                }
                return s * 0.26f;
            }, 11025);
        }

        public static AudioClip Crickets()
        {
            return Loop("crickets", 2f, t =>
            {
                float burst = Mathf.Max(0f, Mathf.Sin(Pi2 * 1f * t)) > 0.2f ? 1f : 0f;
                float chirp = (Mathf.Sin(Pi2 * 26f * t) > 0f ? 1f : 0.2f);
                float s = Mathf.Sin(Pi2 * 4300f * t) * chirp * burst * 0.08f + Mathf.Sin(Pi2 * 5200f * t) * (Mathf.Sin(Pi2 * 19f * t + 1f) > 0f ? 1f : 0.1f) * (Mathf.Sin(Pi2 * 0.5f * t + 2f) > 0f ? 1f : 0f) * 0.05f;
                return s;
            });
        }

        public static AudioClip DistantSiren()
        {
            float phase = 0f;
            Lp lp = new Lp(2200, Rate);
            return Clip("distantsiren", 6f, t =>
            {
                float f = 780f + 380f * Mathf.Sin(Pi2 * 0.22f * t - 1.2f);
                phase += Pi2 * f / Rate;
                float env = Mathf.Sin(Mathf.PI * t / 6f);
                return lp.Do(Mathf.Sin(phase) + 0.4f * Mathf.Sin(phase * 2f) + 0.2f * Mathf.Sin(phase * 3f)) * 0.17f * env;
            });
        }
    }
}
