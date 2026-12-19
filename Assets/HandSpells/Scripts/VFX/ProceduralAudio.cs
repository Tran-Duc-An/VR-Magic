using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum SfxKind { Thump, Whoosh, Ready, Crackle, Zap, Rumble, Splash, Chime }

    /// <summary>
    /// Placeholder sound design synthesized at runtime (no audio assets needed).
    /// Each spell layers: low THUMP (weight) + element texture + high detail.
    /// Replace with authored clips later by mapping SfxKind to AudioClips.
    /// </summary>
    public static class ProceduralAudio
    {
        private const int Rate = 22050;
        private static readonly Dictionary<SfxKind, AudioClip> Cache = new Dictionary<SfxKind, AudioClip>();
        private static readonly System.Random Rng = new System.Random(1234);

        public static SfxKind FromElement(ElementSound s)
        {
            switch (s)
            {
                case ElementSound.Whoosh: return SfxKind.Whoosh;
                case ElementSound.Zap: return SfxKind.Zap;
                case ElementSound.Rumble: return SfxKind.Rumble;
                case ElementSound.Splash: return SfxKind.Splash;
                case ElementSound.Chime: return SfxKind.Chime;
                default: return SfxKind.Crackle;
            }
        }

        public static void Play(SfxKind kind, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            var clip = Get(kind);
            var go = new GameObject("SFX " + kind);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
            src.spatialBlend = 0.85f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2f;
            src.maxDistance = 45f;
            src.dopplerLevel = 0f;
            src.Play();
            UnityEngine.Object.Destroy(go, clip.length / src.pitch + 0.2f);
        }

        public static AudioClip Get(SfxKind kind)
        {
            if (Cache.TryGetValue(kind, out var c) && c != null) return c;
            c = Build(kind);
            Cache[kind] = c;
            return c;
        }

        private static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);

        private static AudioClip Build(SfxKind kind)
        {
            switch (kind)
            {
                case SfxKind.Thump: return Make("Thump", 0.6f, Thump);
                case SfxKind.Whoosh: return Make("Whoosh", 0.55f, Whoosh());
                case SfxKind.Ready: return Make("Ready", 0.25f, (t, d) => Mathf.Sin(2f * Mathf.PI * (660f * t + 700f * t * t)) * Mathf.Exp(-t * 10f) * Mathf.Min(1f, t * 200f));
                case SfxKind.Crackle: return Make("Crackle", 0.9f, Crackle());
                case SfxKind.Zap: return Make("Zap", 0.55f, Zap());
                case SfxKind.Rumble: return Make("Rumble", 1.2f, Rumble());
                case SfxKind.Splash: return Make("Splash", 0.8f, Splash());
                default: return Make("Chime", 1.2f, Chime);
            }
        }

        private static AudioClip Make(string name, float seconds, Func<float, float, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float peak = 1e-4f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = sample(t, seconds);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float gain = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] *= gain;
            // 5 ms fade-out to avoid a click at the end.
            int fade = Mathf.Min(n, Rate / 200);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;

            var clip = AudioClip.Create("HS_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Thump(float t, float d)
        {
            // Pitch sweeps 120 Hz -> 35 Hz (integrated phase of 35 + 85·e^(-18t)).
            float phase = 2f * Mathf.PI * (35f * t + 85f / 18f * (1f - Mathf.Exp(-t * 18f)));
            float body = Mathf.Sin(phase) * Mathf.Exp(-t * 7f);
            float click = t < 0.012f ? Noise() * (1f - t / 0.012f) : 0f;
            return body + 0.4f * click;
        }

        private static Func<float, float, float> Whoosh()
        {
            float lp = 0f, lp2 = 0f;
            return (t, d) =>
            {
                float u = t / d;
                float a = Mathf.Lerp(0.03f, 0.35f, Mathf.Sin(Mathf.PI * u)); // filter opens then closes
                lp += a * (Noise() - lp);
                lp2 += 0.02f * (lp - lp2);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)), 2f);
                return (lp - lp2) * env;
            };
        }

        private static Func<float, float, float> Crackle()
        {
            float lp = 0f;
            return (t, d) =>
            {
                lp += 0.05f * (Noise() - lp);
                float pops = Rng.NextDouble() < 0.004 ? Noise() * 3f : 0f;
                float env = Mathf.Exp(-t * 3.5f) * Mathf.Min(1f, t * 80f);
                return (lp * 1.5f + pops) * env;
            };
        }

        private static Func<float, float, float> Zap()
        {
            float f = 90f, ph = 0f;
            return (t, d) =>
            {
                if (Rng.NextDouble() < 0.002) f = 60f + (float)Rng.NextDouble() * 400f;
                ph += f / Rate;
                float saw = 2f * (ph - Mathf.Floor(ph + 0.5f));
                float hiss = Noise() * 0.6f;
                float env = Mathf.Exp(-t * 6f) * (0.6f + 0.4f * Mathf.Sin(t * 180f));
                return (saw + hiss) * env;
            };
        }

        private static Func<float, float, float> Rumble()
        {
            float lp = 0f, lp2 = 0f;
            return (t, d) =>
            {
                lp += 0.02f * (Noise() - lp);
                lp2 += 0.05f * (lp - lp2);
                float env = Mathf.Exp(-t * 2.5f) * Mathf.Min(1f, t * 30f);
                return (lp2 * 8f + Mathf.Sin(2f * Mathf.PI * 45f * t) * 0.3f) * env;
            };
        }

        private static Func<float, float, float> Splash()
        {
            float lp = 0f;
            float bubbleF = 500f, bubbleT = 0f;
            return (t, d) =>
            {
                lp += 0.4f * (Noise() - lp);
                float hiss = (Noise() - lp) * Mathf.Exp(-t * 5f);
                if (Rng.NextDouble() < 0.0015) { bubbleF = 350f + (float)Rng.NextDouble() * 700f; bubbleT = t; }
                float bt = t - bubbleT;
                float bubble = Mathf.Sin(2f * Mathf.PI * bubbleF * (1f + bt * 3f) * bt) * Mathf.Exp(-bt * 40f);
                return hiss + 0.5f * bubble;
            };
        }

        private static float Chime(float t, float d)
        {
            float e = Mathf.Exp(-t * 3f) * Mathf.Min(1f, t * 300f);
            return e * (Mathf.Sin(2f * Mathf.PI * 880f * t) +
                        0.6f * Mathf.Sin(2f * Mathf.PI * 1322f * t) +
                        0.4f * Mathf.Sin(2f * Mathf.PI * 1764f * t) * Mathf.Exp(-t * 2f) +
                        0.3f * Mathf.Sin(2f * Mathf.PI * 2637f * t) * Mathf.Exp(-t * 5f));
        }
    }
}
