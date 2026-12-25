using System;
using System.Collections.Generic;
using UnityEngine;
using static CyclingToWalking.HandSpells.AudioDsp;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Original 8 kinds keep their meaning. Added (append-only):
    /// CircleHum     looping detuned choir-pad drone for magic-circle / charge (use with StartLoop; seamless 3 s loop, no reverb).
    /// CircleRelease circle completes: reversed swell, deep sub hit, bell cluster, shimmer; long reverb.
    /// RuneWhisper   breathy, syllabic whispered "incantation" noise; quiet, airy.
    /// Shimmer       glassy high inharmonic partials with sparkle pings (glintstone feel).
    /// Recorded only, silent without clips in <see cref="VfxLibrary.sounds"/>: Travel (projectile in flight, loop),
    /// Stream (beam or cone, loop), Burning (fire left on the ground, loop). Break (target falls apart) falls back to Thump.
    /// </summary>
    public enum SfxKind { Thump, Whoosh, Ready, Crackle, Zap, Rumble, Splash, Chime, CircleHum, CircleRelease, RuneWhisper, Shimmer, Travel, Stream, Burning, Break }

    /// <summary>
    /// Procedurally baked sound design (44.1 kHz mono, no audio assets). Each kind is built lazily on first use
    /// (or all at once via Warmup) as 3 variants (1 for loops) with a baked Schroeder/Freeverb tail.
    /// Layers: sub-bass body (pitch drop) + transient crack + mid body + element texture + inharmonic high partials.
    /// Play() adds random pitch/volume variation (+-4%) and picks a random variant; one-shots reuse pooled AudioSources.
    /// </summary>
    public static partial class ProceduralAudio
    {
        private const int Variants = 3;
        private static readonly Dictionary<SfxKind, AudioClip[]> Cache = new Dictionary<SfxKind, AudioClip[]>();
        private static readonly System.Random Pick = new System.Random(4242);
        private static readonly List<AudioSource> Pool = new List<AudioSource>();
        private static Transform root;

        // Final peak per kind (after soft limit), relative loudness trim.
        private static float Trim(SfxKind k)
        {
            switch (k)
            {
                case SfxKind.Whoosh: return 0.7f;
                case SfxKind.Ready: return 0.55f;
                case SfxKind.Chime: return 0.75f;
                case SfxKind.CircleHum: return 0.45f;
                case SfxKind.CircleRelease: return 0.9f;
                case SfxKind.RuneWhisper: return 0.4f;
                case SfxKind.Shimmer: return 0.5f;
                case SfxKind.Splash: return 0.8f;
                default: return 1f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Cache.Clear(); Pool.Clear(); root = null; }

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

        /// <summary>Build every kind now (about a second total on desktop) to avoid a hitch on first cast.</summary>
        public static void Warmup()
        {
            foreach (SfxKind k in Enum.GetValues(typeof(SfxKind)))
                if (k < SfxKind.Travel) Variant(k, 0);
        }

        // -------------------------------------------------------------- playback

        public static void Play(SfxKind kind, Vector3 position, float volume = 1f, float pitch = 1f, ElementDef element = null)
        {
            var authored = Find(kind, element);
            if (authored == null)
            {
                if (kind == SfxKind.Break) kind = SfxKind.Thump;
                if (!IsRecordedOnly(kind)) PlayClip(Get(kind), position, volume, pitch);
                return;
            }
            // Recordings turn unnatural when shifted far, so only follow the pitch request part of the way.
            pitch = Mathf.Lerp(1f, pitch, 0.35f);
            volume *= authored.volume;
            if (!authored.layered) PlayClip(PickClip(authored), position, volume, pitch);
            else
                foreach (var c in authored.clips)
                    if (c != null) PlayClip(c, position, volume, pitch);
        }

        private static void PlayClip(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            var src = Acquire();
            float pv = 1f + ((float)Pick.NextDouble() * 2f - 1f) * 0.04f;
            float vv = 1f + ((float)Pick.NextDouble() * 2f - 1f) * 0.04f;
            src.transform.position = position;
            src.clip = clip;
            src.loop = false;
            src.volume = Mathf.Clamp01(volume * vv);
            src.pitch = Mathf.Clamp(pitch * pv, 0.3f, 3f);
            Spatialize(src, 1f);
            src.Play();
        }

        /// <summary>Random pre-baked variant of the kind.</summary>
        public static AudioClip Get(SfxKind kind)
        {
            var arr = Ensure(kind);
            return arr[arr.Length == 1 ? 0 : Pick.Next(arr.Length)];
        }

        public static int VariantCount(SfxKind kind) => Ensure(kind).Length;
        public static AudioClip Variant(SfxKind kind, int i) { var a = Ensure(kind); return a[Mathf.Clamp(i, 0, a.Length - 1)]; }

        private static AudioClip[] Ensure(SfxKind kind)
        {
            if (Cache.TryGetValue(kind, out var arr) && arr != null && arr.Length > 0 && arr[0] != null) return arr;
            int count = kind == SfxKind.CircleHum ? 1 : Variants;
            arr = new AudioClip[count];
            for (int v = 0; v < count; v++) arr[v] = Bake(kind, v);
            Cache[kind] = arr;
            return arr;
        }

        private static void Spatialize(AudioSource src, float blend)
        {
            src.spatialBlend = blend;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = 60f;
            src.dopplerLevel = 0f;
        }

        private static Transform Root()
        {
            if (root != null) return root;
            var go = new GameObject("ProceduralAudio");
            UnityEngine.Object.DontDestroyOnLoad(go);
            root = go.transform;
            return root;
        }

        private static AudioSource Acquire()
        {
            for (int i = 0; i < Pool.Count; i++)
                if (Pool[i] != null && !Pool[i].isPlaying) return Pool[i];
            Pool.RemoveAll(s => s == null);
            var go = new GameObject("SFX");
            go.transform.SetParent(Root(), false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            Pool.Add(src);
            return src;
        }

        // -------------------------------------------------------------- loops

        /// <summary>
        /// Start a looped sound that follows a transform (null = stays at world origin; set position via handle.transform).
        /// Fades in over ~0.15 s. Intended kind: CircleHum. Control with SetVolume / SetPitch / Stop(fade).
        /// </summary>
        /// <returns>Null when the kind has neither a recording nor a procedural version.</returns>
        public static AudioLoop StartLoop(SfxKind kind, Transform follow, float volume = 1f, float pitch = 1f, ElementDef element = null)
        {
            var authored = Find(kind, element);
            if (authored == null && IsRecordedOnly(kind)) return null;
            var clip = authored != null ? PickClip(authored) : Variant(kind, 0);
            if (authored != null) volume *= authored.volume;
            var go = new GameObject("Loop " + kind);
            go.transform.SetParent(Root(), false);
            if (follow != null) go.transform.position = follow.position;
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.loop = true;
            src.volume = 0f;
            src.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
            Spatialize(src, 1f);
            var h = go.AddComponent<AudioLoop>();
            h.Init(src, follow, Mathf.Clamp01(volume));
            src.Play();
            return h;
        }

        // -------------------------------------------------------------- baking

        private static AudioClip Bake(SfxKind kind, int v)
        {
            var r = new System.Random((int)kind * 7919 + v * 104729 + 17);
            float ps = 1f + (v - 1) * 0.07f;      // variant pitch offset
            float[] b;
            bool loop = false;
            switch (kind)
            {
                case SfxKind.Thump: b = BuildThump(r, ps, v); break;
                case SfxKind.Whoosh: b = BuildWhoosh(r, ps, v); break;
                case SfxKind.Ready: b = BuildReady(r, ps, v); break;
                case SfxKind.Crackle: b = BuildFire(r, ps, v); break;
                case SfxKind.Zap: b = BuildZap(r, ps, v); break;
                case SfxKind.Rumble: b = BuildRumble(r, ps, v); break;
                case SfxKind.Splash: b = BuildSplash(r, ps, v); break;
                case SfxKind.Chime: b = BuildChime(r, ps, v); break;
                case SfxKind.CircleHum: b = BuildHum(r); loop = true; break;
                case SfxKind.CircleRelease: b = BuildRelease(r, ps, v); break;
                case SfxKind.RuneWhisper: b = BuildWhisper(r, v); break;
                default: b = BuildShimmer(r, ps, v); break;
            }
            Master(b, 0.9f * Trim(kind), loop);
            var clip = AudioClip.Create("HS_" + kind + "_" + v, b.Length, 1, Rate, false);
            clip.SetData(b, 0);
            return clip;
        }

        private static int S(float sec) => Mathf.RoundToInt(sec * Rate);

        private static float[] BuildThump(System.Random r, float ps, int v)
        {
            var b = Alloc(2.2f);
            Sub(b, 0, 82f * ps, 36f * ps, 0.055f, 4.5f, 1.0f);                // sub body
            Sub(b, 0, 175f * ps, 95f * ps, 0.02f, 15f, 0.5f);                 // mid body
            NoiseBurst(b, 0, r, new Biquad(FilterType.Low, 450f), new Biquad(FilterType.Low, 450f), 13f, 1.6f);   // low thud
            NoiseBurst(b, 0, r, new Biquad(FilterType.High, 1500f), new Biquad(FilterType.Low, 7000f), 95f, 0.6f, 0.0005f); // crack
            Reverb(b, 0.35f, 0.84f, 0.5f, 12f, v);
            return b;
        }

        private static float[] BuildWhoosh(System.Random r, float ps, int v)
        {
            var b = Alloc(1.3f);
            int n = S(0.65f);
            var bp = new Biquad(FilterType.Band, 300f, 1.3f);
            var bp2 = new Biquad(FilterType.Band, 300f, 1.3f);
            var low = new Biquad(FilterType.Low, 200f);
            var air = new Biquad(FilterType.High, 3500f);
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float sweep = Sin(Mathf.PI * Mathf.Pow(u, 0.8f));
                float f = 280f * ps * Mathf.Pow(9f, sweep);
                bp.Set(FilterType.Band, f, 1.3f); bp2.Set(FilterType.Band, f * 1.7f, 2f);
                float env = Mathf.Pow(Sin(Mathf.PI * Mathf.Pow(u, 0.65f)), 2f);
                float x = Noise(r);
                b[i] = (bp.Process(x) * 1.0f + bp2.Process(Noise(r)) * 0.5f + low.Process(Noise(r)) * 1.5f * sweep
                       + air.Process(Noise(r)) * 0.25f * sweep) * env;
            }
            Reverb(b, 0.28f, 0.78f, 0.55f, 8f, v);
            return b;
        }

        private static float[] BuildReady(System.Random r, float ps, int v)
        {
            var b = Alloc(0.95f);
            int n = S(0.4f);
            float[] det = { -7f, 0f, 9f };
            for (int vo = 0; vo < 3; vo++)
            {
                float ratio = Mathf.Pow(2f, det[vo] / 1200f);
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = (330f + 165f * Mathf.Min(1f, t / 0.22f)) * ps * ratio * (1f + 0.004f * Sin(TwoPi * 5.5f * t + vo));
                    ph += TwoPi * f / Rate;
                    float s = 0f;
                    for (int h = 1; h <= 5; h++) s += Sin(ph * h) / h;
                    b[i] += s * Exp(-t * 6f) * Mathf.Min(1f, t / 0.03f) * 0.4f;
                }
            }
            Ping(b, 0, 1980f * ps, 9f, 0.18f, 0.01f);
            Ping(b, 0, 2970f * ps, 12f, 0.1f, 0.01f);
            NoiseBurst(b, 0, r, new Biquad(FilterType.Band, 5000f, 2f), null, 12f, 0.1f, 0.02f);
            Reverb(b, 0.45f, 0.85f, 0.45f, 18f, v);
            return b;
        }

        private static float[] BuildFire(System.Random r, float ps, int v)
        {
            var b = Alloc(2.0f);
            int n = S(1.4f);
            var lp1 = new Biquad(FilterType.Low, 1000f * ps, 0.6f);
            var lp2 = new Biquad(FilterType.Band, 380f, 0.7f);
            float mod = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                mod += 0.0012f * (Noise(r) - mod);                   // slow random flutter (~8 Hz)
                float flick = Mathf.Clamp(1f + mod * 90f, 0.3f, 1.8f);
                float env = Exp(-t * 2.3f) * Mathf.Min(1f, t / 0.05f);
                float x = Noise(r);
                b[i] += (lp1.Process(x) * 1.2f + lp2.Process(Noise(r)) * 2.0f) * env * flick;
            }
            Sub(b, 0, 70f, 45f, 0.1f, 3.5f, 0.6f, 0.01f);
            NoiseBurst(b, 0, r, new Biquad(FilterType.Low, 320f), null, 11f, 1.0f, 0.004f);     // ignition whump
            // crackle pops
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float rate = 70f * Exp(-t * 1.4f) + 8f;
                if (r.NextDouble() < rate / Rate)
                {
                    float amp = Rand(r, 0.15f, 0.8f), dec = Rand(r, 500f, 1800f);
                    float f = Rand(r, 1500f, 5000f), ph = 0f;
                    for (int k = 0; k < 600 && i + k < b.Length; k++)
                    {
                        float tk = k / (float)Rate;
                        ph += TwoPi * f / Rate;
                        b[i + k] += (Noise(r) * 0.6f + Sin(ph) * 0.4f) * amp * Exp(-tk * dec);
                    }
                }
            }
            Reverb(b, 0.25f, 0.8f, 0.5f, 10f, v);
            return b;
        }

        private static float[] BuildZap(System.Random r, float ps, int v)
        {
            var b = Alloc(1.6f);
            NoiseBurst(b, 0, r, null, null, 130f, 1.6f, 0.0003f);                                         // broadband crack
            NoiseBurst(b, 0, r, new Biquad(FilterType.High, 2200f), null, 28f, 0.9f, 0.0005f);
            // jagged buzz: saw whose pitch jitters in steps
            var lp = new Biquad(FilterType.Low, 3200f);
            float f = 120f * ps, ph = 0f;
            int n = S(0.8f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (r.NextDouble() < 0.0012) f = Rand(r, 70f, 480f) * ps;
                ph += f / Rate; ph -= Mathf.Floor(ph);
                float saw = 2f * ph - 1f;
                b[i] += lp.Process(saw) * Exp(-t * 7f) * 0.3f;
            }
            // sizzle: gated high noise
            var hp = new Biquad(FilterType.High, 4000f);
            float gate = 0f, gTarget = 1f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (i % 150 == 0) gTarget = r.NextDouble() < 0.55 ? 1f : 0.1f;
                gate += 0.02f * (gTarget - gate);
                b[i] += hp.Process(Noise(r)) * gate * Exp(-t * 4f) * 0.55f;
            }
            Sub(b, 0, 70f, 38f, 0.12f, 4.5f, 0.7f, 0.002f);                                               // thunder sub
            Ping(b, 0, 100f * ps, 7f, 0.15f);
            Reverb(b, 0.3f, 0.82f, 0.4f, 6f, v);
            return b;
        }

        private static float[] BuildRumble(System.Random r, float ps, int v)
        {
            var b = Alloc(3.2f);
            int n = S(2.4f);
            var l1 = new Biquad(FilterType.Low, 95f * ps, 0.8f);
            var l2 = new Biquad(FilterType.Low, 190f * ps, 0.7f);
            float mod = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                mod += 0.0004f * (Noise(r) - mod);
                float env = Exp(-t * 1.25f) * Mathf.Min(1f, t / 0.12f) * Mathf.Clamp(1f + mod * 150f, 0.4f, 1.6f);
                b[i] += (l1.Process(Noise(r)) * 5f + l2.Process(Noise(r)) * 2f) * env;
            }
            Sub(b, 0, 52f * ps, 31f * ps, 0.4f, 1.5f, 1.3f, 0.02f);
            Sub(b, 0, 110f * ps, 60f * ps, 0.05f, 9f, 0.6f, 0.004f);
            // debris clatter
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float rate = 38f * Exp(-t * 1.5f) + 3f;
                if (r.NextDouble() < rate / Rate)
                {
                    bool knock = r.NextDouble() < 0.4;
                    float f = knock ? Rand(r, 110f, 260f) : Rand(r, 700f, 3800f);
                    Ping(b, i, f, knock ? Rand(r, 40f, 90f) : Rand(r, 150f, 450f), Rand(r, 0.1f, 0.45f), 0.0005f);
                }
            }
            Reverb(b, 0.3f, 0.82f, 0.55f, 14f, v);
            return b;
        }

        private static float[] BuildSplash(System.Random r, float ps, int v)
        {
            var b = Alloc(1.9f);
            NoiseBurst(b, 0, r, new Biquad(FilterType.Band, 1600f * ps, 0.5f), new Biquad(FilterType.Low, 7000f), 6.5f, 1.4f, 0.004f);
            NoiseBurst(b, 0, r, new Biquad(FilterType.High, 4500f), null, 11f, 0.5f, 0.003f);
            Sub(b, 0, 130f, 65f, 0.04f, 13f, 0.7f);
            int n = S(1.2f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float rate = 55f * Exp(-t * 2.6f) + 2f;
                if (r.NextDouble() < rate / Rate)
                {
                    float f = Rand(r, 1400f, 4200f);
                    if (r.NextDouble() < 0.35) Sub(b, i, f * 0.25f, f * 0.55f, 0.03f, Rand(r, 45f, 90f), Rand(r, 0.08f, 0.25f), 0.0008f); // bubble
                    else Sub(b, i, f, f * 1.7f, 0.012f, Rand(r, 90f, 220f), Rand(r, 0.08f, 0.3f), 0.0005f);                                // drip tick
                }
            }
            Reverb(b, 0.28f, 0.78f, 0.45f, 8f, v);
            return b;
        }

        private static float[] BuildChime(System.Random r, float ps, int v)
        {
            var b = Alloc(3.6f);
            float f0 = 784f * ps;
            float[] ratio = { 0.5f, 1f, 2.01f, 2.76f, 3.99f, 5.40f, 6.80f, 8.93f };
            float[] amp = { 0.35f, 1f, 0.6f, 0.5f, 0.3f, 0.22f, 0.12f, 0.08f };
            float[] dec = { 1.2f, 1.5f, 2.1f, 2.8f, 3.8f, 5f, 6.5f, 8f };
            for (int k = 0; k < ratio.Length; k++)
            {
                float f = f0 * ratio[k] * (1f + Rand(r, -0.003f, 0.003f));
                Ping(b, 0, f, dec[k], amp[k]);
                if (k == 1 || k == 2) Ping(b, 0, f + 1.4f + k, dec[k] * 1.1f, amp[k] * 0.7f);  // beating pair
            }
            NoiseBurst(b, 0, r, new Biquad(FilterType.Band, 4200f, 1.2f), null, 180f, 0.5f, 0.0004f);       // strike
            // shimmer: glassy high partials with tremolo
            for (int k = 0; k < 4; k++)
            {
                float f = Rand(r, 3000f, 7500f), rate = Rand(r, 4f, 9f), dec2 = Rand(r, 2.2f, 4f);
                for (int i = 0; i < b.Length; i++)
                {
                    float t = i / (float)Rate;
                    float e = Exp(-t * dec2);
                    if (e < 0.0005f) break;
                    b[i] += Sin(TwoPi * f * t) * e * (0.5f + 0.5f * Sin(TwoPi * rate * t)) * 0.07f * Mathf.Min(1f, t / 0.02f);
                }
            }
            Reverb(b, 0.5f, 0.88f, 0.35f, 20f, v);
            return b;
        }

        private static float[] BuildHum(System.Random r)
        {
            const float Len = 3f;                       // all frequencies on a 1/3 Hz grid => seamless loop
            int n = S(Len);
            var b = new float[n];
            float[] roots = { 110f, 220f, 330f };
            float[] vamp = { 1f, 0.8f, 0.5f };
            float[] off = { -2f / 3f, 2f / 3f };
            for (int vo = 0; vo < 3; vo++)
            for (int c = 0; c < 2; c++)
            {
                float f0 = roots[vo] + off[c];
                float vibPh = vo * 1.3f + c * 2.1f;
                int lfo = 1 + vo + c;                    // cycles per loop
                var hw = new float[7];
                for (int h = 1; h <= 6; h++)
                {
                    float fh = f0 * h;
                    float form = 1f + 2f * Exp(-Mathf.Pow((fh - 700f) / 260f, 2f)) + 1.5f * Exp(-Mathf.Pow((fh - 1150f) / 320f, 2f));
                    hw[h] = form / h;
                }
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float ph = TwoPi * f0 * t + 0.18f * Sin(TwoPi * 5f * t + vibPh);
                    float s = 0f;
                    for (int h = 1; h <= 6; h++) s += Sin(ph * h) * hw[h];
                    b[i] += s * vamp[vo] * (1f + 0.25f * Sin(TwoPi * lfo / Len * t)) * 0.2f;
                }
            }
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                b[i] += Sin(TwoPi * 55f * t) * (0.8f + 0.2f * Sin(TwoPi * t / Len)) * 0.5f;
                b[i] += (Sin(TwoPi * 1760f * t) * 0.03f + Sin(TwoPi * 2640f * t) * 0.02f) * (0.5f + 0.5f * Sin(TwoPi * 2f * t));
            }
            // breath noise, crossfaded so the loop point is seamless
            int xf = S(0.25f);
            var nz = new float[n + xf];
            var bp = new Biquad(FilterType.Band, 1300f, 0.8f);
            for (int i = 0; i < nz.Length; i++) nz[i] = bp.Process(Noise(r));
            for (int i = 0; i < n; i++)
            {
                float x = nz[i];
                if (i < xf) { float w = i / (float)xf; x = nz[i] * w + nz[n + i] * (1f - w); }
                b[i] += x * 0.12f;
            }
            return b;
        }

        private static float[] BuildRelease(System.Random r, float ps, int v)
        {
            var b = Alloc(3.2f);
            int swell = S(0.28f);
            var bp = new Biquad(FilterType.Band, 400f, 1.5f);
            for (int i = 0; i < swell; i++)                                   // reversed bloom
            {
                float u = i / (float)swell;
                bp.Set(FilterType.Band, 400f * Mathf.Pow(12f, u), 1.4f);
                b[i] += bp.Process(Noise(r)) * u * u * 0.9f;
                b[i] += Sin(TwoPi * 523f * ps * (i / (float)Rate)) * u * u * u * 0.15f;
            }
            int hit = swell;
            Sub(b, hit, 70f * ps, 33f * ps, 0.08f, 3.2f, 1.1f, 0.002f);
            NoiseBurst(b, hit, r, new Biquad(FilterType.Low, 600f), null, 10f, 1.0f, 0.002f);
            NoiseBurst(b, hit, r, new Biquad(FilterType.High, 2500f), null, 60f, 0.5f, 0.0004f);
            float f0 = 523f * ps;
            float[] ratio = { 1f, 2.01f, 2.76f, 3.99f, 5.4f };
            for (int k = 0; k < ratio.Length; k++) Ping(b, hit, f0 * ratio[k], 1.8f + k * 1.2f, 0.45f / (1f + k * 0.5f), 0.001f);
            for (int k = 0; k < 4; k++)
            {
                float f = Rand(r, 2500f, 6500f), dec = Rand(r, 2f, 3.5f);
                Ping(b, hit, f, dec, 0.07f, 0.03f);
            }
            Reverb(b, 0.5f, 0.9f, 0.4f, 22f, v);
            return b;
        }

        private static float[] BuildWhisper(System.Random r, int v)
        {
            var b = Alloc(2.3f);
            int total = S(1.5f);
            var f1 = new Biquad(FilterType.Band, 600f, 5f);
            var f2 = new Biquad(FilterType.Band, 1800f, 5f);
            var f3 = new Biquad(FilterType.Band, 3500f, 4f);
            var hiss = new Biquad(FilterType.High, 5500f);
            int pos = 0;
            while (pos < total)
            {
                int len = S(Rand(r, 0.09f, 0.2f));
                float a = Rand(r, 0.5f, 1f);
                bool sibil = r.NextDouble() < 0.35;
                f1.Set(FilterType.Band, Rand(r, 400f, 900f), 5f);
                f2.Set(FilterType.Band, Rand(r, 1200f, 2400f), 5f);
                f3.Set(FilterType.Band, Rand(r, 2800f, 4200f), 4f);
                for (int i = 0; i < len && pos + i < total; i++)
                {
                    float u = i / (float)len;
                    float env = Sin(Mathf.PI * u); env *= env;
                    float x = Noise(r);
                    float s = f1.Process(x) * 1.2f + f2.Process(x) * 1.0f + f3.Process(x) * 0.7f;
                    if (sibil) s += hiss.Process(Noise(r)) * 0.5f;
                    float g = Sin(Mathf.PI * (pos + i) / total);
                    b[pos + i] += s * env * a * g;
                }
                pos += len + S(Rand(r, 0.0f, 0.07f));
            }
            Reverb(b, 0.55f, 0.86f, 0.5f, 25f, v);
            return b;
        }

        private static float[] BuildShimmer(System.Random r, float ps, int v)
        {
            var b = Alloc(2.8f);
            for (int k = 0; k < 10; k++)
            {
                float f = Rand(r, 1800f, 7000f) * ps, rate = Rand(r, 3f, 9f), dec = Rand(r, 1.5f, 3.2f), a = Rand(r, 0.08f, 0.2f);
                float ph0 = Rand(r, 0f, 6.28f);
                for (int i = 0; i < b.Length; i++)
                {
                    float t = i / (float)Rate;
                    float e = Exp(-t * dec);
                    if (e < 0.0005f) break;
                    b[i] += Sin(TwoPi * f * t) * e * Mathf.Min(1f, t / 0.12f) * (0.55f + 0.45f * Sin(TwoPi * rate * t + ph0)) * a;
                }
            }
            int n = S(1.6f);
            for (int i = 0; i < n; i++)                                       // sparkle pings
            {
                float t = i / (float)Rate;
                if (r.NextDouble() < 14f * Exp(-t * 1.2f) / Rate)
                    Ping(b, i, Rand(r, 3000f, 8500f), Rand(r, 12f, 30f), Rand(r, 0.1f, 0.35f), 0.0008f);
            }
            Ping(b, 0, 1320f * ps, 2.5f, 0.12f, 0.08f);
            Reverb(b, 0.5f, 0.88f, 0.3f, 15f, v);
            return b;
        }
    }

    /// <summary>
    /// Handle for a looped sound from ProceduralAudio.StartLoop. Follows a transform, fades volume smoothly,
    /// self-destroys after Stop(fade) or when the followed transform is destroyed.
    /// </summary>
    public sealed class AudioLoop : MonoBehaviour
    {
        private AudioSource src;
        private Transform follow;
        private bool hadFollow, stopping;
        private float target, current, stopRate;

        internal void Init(AudioSource s, Transform f, float vol)
        {
            src = s; follow = f; hadFollow = f != null; target = vol;
        }

        public bool IsPlaying => src != null && !stopping;

        public void SetVolume(float v) { if (!stopping) target = Mathf.Clamp01(v); }
        public void SetPitch(float p) { if (src != null) src.pitch = Mathf.Clamp(p, 0.3f, 3f); }
        public void SetFollow(Transform t) { follow = t; hadFollow = t != null; }

        /// <summary>Fade to silence over fadeSeconds, then destroy.</summary>
        public void Stop(float fadeSeconds = 0.3f)
        {
            if (stopping) return;
            if (fadeSeconds <= 0.001f || src == null) { Destroy(gameObject); stopping = true; return; }
            stopping = true;
            stopRate = Mathf.Max(current, 0.01f) / fadeSeconds;
        }

        private void LateUpdate()
        {
            if (src == null) { Destroy(gameObject); return; }
            if (follow != null) transform.position = follow.position;
            else if (hadFollow && !stopping) Stop(0.25f);
            float dt = Time.unscaledDeltaTime;
            if (stopping)
            {
                current = Mathf.MoveTowards(current, 0f, stopRate * dt);
                if (current <= 0f) { Destroy(gameObject); return; }
            }
            else current = Mathf.MoveTowards(current, target, dt / 0.15f);
            src.volume = current;
        }
    }
}
