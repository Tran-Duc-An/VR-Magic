using System;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Small offline DSP toolbox used by ProceduralAudio to bake clips (44.1 kHz mono):
    /// biquad filters, pitch-dropping sub sines, enveloped noise, Freeverb-style reverb, soft limiter.
    /// Everything works on whole float[] buffers; nothing here runs per frame.
    /// </summary>
    internal static class AudioDsp
    {
        public const int Rate = 44100;
        public const float TwoPi = 6.2831853f;

        public static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        public static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        public static float[] Alloc(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];
        public static float Sin(float x) => (float)Math.Sin(x);
        public static float Exp(float x) => (float)Math.Exp(x);

        public enum FilterType { Low, High, Band }

        /// <summary>RBJ cookbook biquad. Band = constant 0 dB peak band-pass.</summary>
        public sealed class Biquad
        {
            private float b0, b1, b2, a1, a2, z1, z2;

            public Biquad(FilterType type, float freq, float q = 0.707f) { Set(type, freq, q); }

            public void Set(FilterType type, float freq, float q = 0.707f)
            {
                freq = Mathf.Clamp(freq, 20f, Rate * 0.45f);
                q = Mathf.Max(0.1f, q);
                float w = TwoPi * freq / Rate;
                float c = (float)Math.Cos(w), s = Sin(w), alpha = s / (2f * q);
                float a0 = 1f + alpha;
                switch (type)
                {
                    case FilterType.Low: b0 = (1f - c) * 0.5f; b1 = 1f - c; b2 = b0; break;
                    case FilterType.High: b0 = (1f + c) * 0.5f; b1 = -(1f + c); b2 = b0; break;
                    default: b0 = alpha; b1 = 0f; b2 = -alpha; break;
                }
                a1 = -2f * c; a2 = 1f - alpha;
                b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            }

            public float Process(float x)
            {
                float y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }
        }

        /// <summary>Decaying sine whose pitch drops (or rises) from f0 to f1 with time constant tau. Added into b.</summary>
        public static void Sub(float[] b, int start, float f0, float f1, float tau, float decay, float amp, float attack = 0.003f)
        {
            float ph = 0f;
            for (int i = 0; start + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Exp(-t * decay);
                if (env < 0.0004f) break;
                float f = f1 + (f0 - f1) * Exp(-t / tau);
                ph += TwoPi * f / Rate;
                b[start + i] += Sin(ph) * env * Mathf.Min(1f, t / attack) * amp;
            }
        }

        /// <summary>Fixed-frequency decaying sine (bell partial / ping).</summary>
        public static void Ping(float[] b, int start, float freq, float decay, float amp, float attack = 0.002f)
        {
            Sub(b, start, freq, freq, 1f, decay, amp, attack);
        }

        /// <summary>Enveloped noise through up to two filters, added into b.</summary>
        public static void NoiseBurst(float[] b, int start, System.Random r, Biquad f1, Biquad f2,
                                      float decay, float amp, float attack = 0.002f)
        {
            for (int i = 0; start + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Exp(-t * decay);
                if (env < 0.0004f) break;
                float x = Noise(r);
                if (f1 != null) x = f1.Process(x);
                if (f2 != null) x = f2.Process(x);
                b[start + i] += x * env * Mathf.Min(1f, t / attack) * amp;
            }
        }

        /// <summary>
        /// Freeverb-style mono reverb (8 damped combs + 4 allpasses, with pre-delay) mixed in place.
        /// wet is the reverb RMS relative to the dry RMS (0.3 = clearly audible tail).
        /// </summary>
        public static void Reverb(float[] buf, float wet, float room, float damp, float preDelayMs, int variant)
        {
            int[] combT = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
            int[] apT = { 556, 441, 341, 225 };
            float spread = 1f + 0.017f * variant;
            int n = buf.Length;
            var wetBuf = new float[n];

            var combs = new float[8][];
            var combIdx = new int[8];
            var combLp = new float[8];
            for (int k = 0; k < 8; k++) combs[k] = new float[Mathf.RoundToInt(combT[k] * spread)];
            var aps = new float[4][];
            var apIdx = new int[4];
            for (int k = 0; k < 4; k++) aps[k] = new float[Mathf.RoundToInt(apT[k] * spread)];

            int pre = Mathf.RoundToInt(preDelayMs * 0.001f * Rate);
            for (int i = 0; i < n; i++)
            {
                float x = (i - pre >= 0 ? buf[i - pre] : 0f) * 0.15f;
                float sum = 0f;
                for (int k = 0; k < 8; k++)
                {
                    var cb = combs[k];
                    float o = cb[combIdx[k]];
                    combLp[k] = o * (1f - damp) + combLp[k] * damp;
                    cb[combIdx[k]] = x + combLp[k] * room;
                    if (++combIdx[k] >= cb.Length) combIdx[k] = 0;
                    sum += o;
                }
                for (int k = 0; k < 4; k++)
                {
                    var ab = aps[k];
                    float bo = ab[apIdx[k]];
                    float inp = sum;
                    sum = bo - inp;
                    ab[apIdx[k]] = inp + bo * 0.5f;
                    if (++apIdx[k] >= ab.Length) apIdx[k] = 0;
                }
                wetBuf[i] = sum;
            }

            double dryE = 0, wetE = 0;
            for (int i = 0; i < n; i++) { dryE += buf[i] * buf[i]; wetE += wetBuf[i] * wetBuf[i]; }
            if (wetE < 1e-12) return;
            float scale = wet * (float)Math.Sqrt(dryE / wetE);
            for (int i = 0; i < n; i++) buf[i] += wetBuf[i] * scale;
        }

        /// <summary>Remove DC, normalise, soft-limit (tanh) to peak = ceiling, optional end fade.</summary>
        public static void Master(float[] b, float ceiling, bool loop)
        {
            int n = b.Length;
            if (!loop)
            {
                float xm = 0f, ym = 0f;
                for (int i = 0; i < n; i++) { float x = b[i]; ym = x - xm + 0.995f * ym; xm = x; b[i] = ym; }
            }
            float peak = 1e-5f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(b[i]));
            float g = 1f / peak;
            float norm = 1f / (float)Math.Tanh(1.6);
            for (int i = 0; i < n; i++) b[i] = (float)Math.Tanh(1.6 * b[i] * g) * norm * ceiling;
            if (!loop)
            {
                int fade = Mathf.Min(n, Rate / 20);
                for (int i = 0; i < fade; i++)
                {
                    float w = i / (float)fade;
                    b[n - 1 - i] *= w * w;
                }
                int fin = Mathf.Min(n, 64);
                for (int i = 0; i < fin; i++) b[i] *= i / (float)fin;
            }
        }
    }
}
