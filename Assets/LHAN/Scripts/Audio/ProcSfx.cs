using System;
using System.Collections.Generic;
using LHAN.Combat;
using UnityEngine;

namespace LHAN.Audio
{
    public enum SfxWave { Sine, Square, Saw, Triangle, Noise }
    public enum SfxPattern { Single, CoinNotes, ChestArpeggio, EnemyRattle }

    public readonly struct SfxRecipe
    {
        public readonly SfxWave Wave;
        public readonly SfxPattern Pattern;
        public readonly float StartFrequency, EndFrequency, Duration;
        public readonly float Attack, Decay, NoiseMix;
        public readonly float LowPassStart, LowPassEnd;
        public readonly float Volume, PitchVariation;
        public readonly bool Loop;

        public SfxRecipe(SfxWave wave, float startFrequency, float endFrequency, float duration,
            float attack, float decay, float noiseMix, float lowPassStart, float lowPassEnd,
            float volume, float pitchVariation, SfxPattern pattern = SfxPattern.Single, bool loop = false)
        {
            Wave = wave;
            Pattern = pattern;
            StartFrequency = startFrequency;
            EndFrequency = endFrequency;
            Duration = duration;
            Attack = attack;
            Decay = decay;
            NoiseMix = noiseMix;
            LowPassStart = lowPassStart;
            LowPassEnd = lowPassEnd;
            Volume = volume;
            PitchVariation = pitchVariation;
            Loop = loop;
        }
    }

    public sealed class ProcSfx : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
        private static readonly Dictionary<SfxId, SfxRecipe> Recipes = CreateRecipes();

        public static ProcSfx Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildAll();
        }

        private void BuildAll()
        {
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                clips[id] = Build(id);
        }

        public AudioClip Get(SfxId id)
        {
            if (clips.TryGetValue(id, out var clip) && clip != null) return clip;
            clip = Build(id);
            clips[id] = clip;
            return clip;
        }

        public static SfxRecipe GetRecipe(SfxId id)
        {
            if (!Recipes.TryGetValue(id, out var recipe))
                throw new ArgumentOutOfRangeException(nameof(id), id, "No procedural SFX recipe is defined.");
            return recipe;
        }

        public static float GetPitchVariation(SfxId id) => GetRecipe(id).PitchVariation;

        private static Dictionary<SfxId, SfxRecipe> CreateRecipes()
        {
            var recipes = new Dictionary<SfxId, SfxRecipe>
            {
                [SfxId.Swing] = new SfxRecipe(SfxWave.Noise, 0f, 0f, 0.18f, 0.01f, 0.17f, 1f, 2500f, 600f, 0.5f, 0.10f),
                [SfxId.HitBone] = new SfxRecipe(SfxWave.Square, 420f, 180f, 0.12f, 0f, 0.12f, 0.4f, 3000f, 3000f, 0.6f, 0.12f),
                [SfxId.HitPlayer] = new SfxRecipe(SfxWave.Saw, 220f, 90f, 0.25f, 0f, 0.25f, 0.3f, 1800f, 1800f, 0.8f, 0.05f),
                [SfxId.ShotWand] = new SfxRecipe(SfxWave.Sine, 1400f, 700f, 0.10f, 0f, 0.10f, 0f, 6000f, 6000f, 0.4f, 0.08f),
                [SfxId.ShotBow] = new SfxRecipe(SfxWave.Triangle, 300f, 120f, 0.14f, 0f, 0.14f, 0.6f, 2000f, 2000f, 0.5f, 0.08f),
                [SfxId.Fireball] = new SfxRecipe(SfxWave.Noise, 0f, 0f, 0.35f, 0.02f, 0.33f, 1f, 900f, 900f, 0.6f, 0.06f),
                [SfxId.Explosion] = new SfxRecipe(SfxWave.Noise, 0f, 0f, 0.70f, 0f, 0.70f, 1f, 1200f, 200f, 0.9f, 0.05f),
                [SfxId.FrostCast] = new SfxRecipe(SfxWave.Triangle, 1800f, 2600f, 0.40f, 0.05f, 0.35f, 0.3f, 8000f, 8000f, 0.5f, 0.05f),
                [SfxId.Zap] = new SfxRecipe(SfxWave.Square, 900f, 2400f, 0.20f, 0f, 0.20f, 0.5f, 9000f, 9000f, 0.5f, 0.10f),
                [SfxId.ChargeLoop] = new SfxRecipe(SfxWave.Sine, 220f, 440f, 1f, 0f, 0f, 0.1f, 3000f, 3000f, 0.35f, 0f, loop: true),
                [SfxId.Coin] = new SfxRecipe(SfxWave.Square, 1320f, 1760f, 0.12f, 0f, 0.06f, 0f, 8000f, 8000f, 0.4f, 0.03f, SfxPattern.CoinNotes),
                [SfxId.Orb] = new SfxRecipe(SfxWave.Sine, 880f, 1320f, 0.15f, 0f, 0.15f, 0f, 8000f, 8000f, 0.35f, 0.05f),
                [SfxId.DoorClose] = new SfxRecipe(SfxWave.Square, 80f, 50f, 0.50f, 0f, 0.50f, 0.7f, 600f, 600f, 0.8f, 0.03f),
                [SfxId.DoorOpen] = new SfxRecipe(SfxWave.Noise, 0f, 0f, 0.40f, 0.05f, 0.35f, 1f, 800f, 800f, 0.5f, 0.03f),
                [SfxId.ChestOpen] = new SfxRecipe(SfxWave.Square, 523f, 1047f, 0.21f, 0f, 0.07f, 0f, 6000f, 6000f, 0.5f, 0f, SfxPattern.ChestArpeggio),
                [SfxId.Dodge] = new SfxRecipe(SfxWave.Noise, 0f, 0f, 0.20f, 0.02f, 0.18f, 1f, 4000f, 1000f, 0.45f, 0.08f),
                [SfxId.EnemySpawn] = new SfxRecipe(SfxWave.Saw, 60f, 180f, 0.80f, 0.3f, 0.5f, 0.5f, 900f, 900f, 0.5f, 0.05f),
                [SfxId.EnemyDie] = new SfxRecipe(SfxWave.Square, 600f, 600f, 0.40f, 0f, 0.4f, 0.8f, 3500f, 3500f, 0.55f, 0.10f, SfxPattern.EnemyRattle),
                [SfxId.BossRoar] = new SfxRecipe(SfxWave.Saw, 110f, 55f, 1.40f, 0.1f, 1.3f, 0.6f, 1200f, 1200f, 1f, 0f),
                [SfxId.UiTick] = new SfxRecipe(SfxWave.Square, 1200f, 1200f, 0.03f, 0f, 0.03f, 0f, 8000f, 8000f, 0.25f, 0f),
                [SfxId.UiConfirm] = new SfxRecipe(SfxWave.Square, 660f, 990f, 0.12f, 0f, 0.12f, 0f, 8000f, 8000f, 0.35f, 0f),
                [SfxId.SkillRally] = new SfxRecipe(SfxWave.Saw, 330f, 660f, 0.60f, 0.05f, 0.55f, 0.2f, 5000f, 5000f, 0.6f, 0f),
                [SfxId.Heal] = new SfxRecipe(SfxWave.Sine, 523f, 1047f, 0.50f, 0.05f, 0.45f, 0f, 8000f, 8000f, 0.45f, 0f)
            };
            return recipes;
        }

        private static AudioClip Build(SfxId id)
        {
            SfxRecipe recipe = GetRecipe(id);
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(recipe.Duration * SampleRate));
            var samples = new float[sampleCount];
            var random = new System.Random((int)id * 7919 + 17);
            float phase = 0f;
            float filtered = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float time = i / (float)SampleRate;
                float normalized = i / (float)Mathf.Max(1, sampleCount - 1);
                float frequency = FrequencyAt(recipe, time, normalized);
                phase += Mathf.PI * 2f * frequency / SampleRate;
                float tone = WaveValue(recipe.Wave, phase);
                float noise = (float)(random.NextDouble() * 2d - 1d);
                float noiseMix = recipe.Wave == SfxWave.Noise ? 1f : recipe.NoiseMix;
                float sample = tone * (1f - noiseMix) + noise * noiseMix;
                sample *= PatternEnvelope(recipe, time);

                float cutoff = InterpolatePositive(recipe.LowPassStart, recipe.LowPassEnd, normalized);
                float coefficient = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                filtered += coefficient * (sample - filtered);
                samples[i] = filtered * Envelope(recipe, time) * recipe.Volume;
            }

            var clip = AudioClip.Create("Proc_" + id, sampleCount, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float FrequencyAt(SfxRecipe recipe, float time, float normalized)
        {
            switch (recipe.Pattern)
            {
                case SfxPattern.CoinNotes:
                    return time < 0.06f ? 1320f : 1760f;
                case SfxPattern.ChestArpeggio:
                    return time < 0.07f ? 523f : time < 0.14f ? 784f : 1047f;
                case SfxPattern.EnemyRattle:
                    return 600f;
                default:
                    return InterpolatePositive(recipe.StartFrequency, recipe.EndFrequency, normalized);
            }
        }

        private static float PatternEnvelope(SfxRecipe recipe, float time)
        {
            if (recipe.Pattern == SfxPattern.CoinNotes)
            {
                float noteTime = time % 0.06f;
                return recipe.Decay <= 0f ? 1f : Mathf.Clamp01((0.06f - noteTime) / recipe.Decay);
            }
            if (recipe.Pattern == SfxPattern.ChestArpeggio)
            {
                float noteTime = time % 0.07f;
                return Mathf.Clamp01((0.07f - noteTime) / 0.07f);
            }
            if (recipe.Pattern == SfxPattern.EnemyRattle)
            {
                const float interval = 0.4f / 12f;
                float clickTime = time % interval;
                return clickTime < 0.012f ? Mathf.Clamp01((0.012f - clickTime) / 0.012f) : 0f;
            }
            return 1f;
        }

        private static float Envelope(SfxRecipe recipe, float time)
        {
            float attack = recipe.Attack <= 0f ? 1f : Mathf.Clamp01(time / recipe.Attack);
            float decay = recipe.Decay <= 0f ? 1f : Mathf.Clamp01((recipe.Duration - time) / recipe.Decay);
            if (recipe.Pattern == SfxPattern.CoinNotes) decay = 1f;
            if (recipe.Pattern == SfxPattern.ChestArpeggio || recipe.Pattern == SfxPattern.EnemyRattle) decay = 1f;
            return Mathf.Min(attack, decay);
        }

        private static float InterpolatePositive(float start, float end, float t)
        {
            if (start <= 0f || end <= 0f) return Mathf.Max(start, end);
            return start * Mathf.Pow(end / start, Mathf.Clamp01(t));
        }

        private static float WaveValue(SfxWave wave, float phase)
        {
            float cycle = Mathf.Repeat(phase / (Mathf.PI * 2f), 1f);
            switch (wave)
            {
                case SfxWave.Sine: return Mathf.Sin(phase);
                case SfxWave.Square: return Mathf.Sin(phase) >= 0f ? 1f : -1f;
                case SfxWave.Saw: return cycle * 2f - 1f;
                case SfxWave.Triangle: return 1f - 4f * Mathf.Abs(cycle - 0.5f);
                case SfxWave.Noise: return 0f;
                default: return 0f;
            }
        }

        private void OnDestroy()
        {
            foreach (var clip in clips.Values)
            {
                if (clip == null) continue;
                if (Application.isPlaying) Destroy(clip);
                else DestroyImmediate(clip);
            }
            clips.Clear();
            if (Instance == this) Instance = null;
        }
    }
}
