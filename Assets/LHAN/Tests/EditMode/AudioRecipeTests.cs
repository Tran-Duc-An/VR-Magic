using System;
using LHAN.Audio;
using LHAN.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class AudioRecipeTests
    {
        [Test]
        public void EverySfxIdHasAnExplicitRecipeAndCachedClip()
        {
            var go = new GameObject("AudioRecipeTests");
            try
            {
                var procSfx = go.AddComponent<ProcSfx>();
                foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                {
                    var recipe = ProcSfx.GetRecipe(id);
                    var clip = procSfx.Get(id);
                    Assert.That(recipe.Duration, Is.GreaterThan(0f), id.ToString());
                    Assert.That(recipe.NoiseMix, Is.InRange(0f, 1f), id.ToString());
                    Assert.That(recipe.Volume, Is.InRange(0f, 1f), id.ToString());
                    Assert.That(recipe.PitchVariation, Is.InRange(0f, 1f), id.ToString());
                    Assert.That(clip, Is.Not.Null, id.ToString());
                    Assert.That(clip.frequency, Is.EqualTo(44100), id.ToString());
                    Assert.That(clip.samples, Is.GreaterThan(0), id.ToString());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void SpecialRecipesMatchDocumentedLoopAndNotePatterns()
        {
            var charge = ProcSfx.GetRecipe(SfxId.ChargeLoop);
            Assert.That(charge.Loop, Is.True);
            Assert.That(charge.Duration, Is.EqualTo(1f));
            Assert.That(charge.StartFrequency, Is.EqualTo(220f));
            Assert.That(charge.EndFrequency, Is.EqualTo(440f));

            Assert.That(ProcSfx.GetRecipe(SfxId.Coin).Pattern, Is.EqualTo(SfxPattern.CoinNotes));
            Assert.That(ProcSfx.GetRecipe(SfxId.ChestOpen).Pattern, Is.EqualTo(SfxPattern.ChestArpeggio));
            Assert.That(ProcSfx.GetRecipe(SfxId.EnemyDie).Pattern, Is.EqualTo(SfxPattern.EnemyRattle));
        }

        [Test]
        public void RepresentativeGeneratedEffectsContainAudibleSignal()
        {
            var go = new GameObject("AudioSignalTests");
            try
            {
                var procSfx = go.AddComponent<ProcSfx>();
                foreach (var id in new[] { SfxId.Swing, SfxId.Coin, SfxId.ChestOpen, SfxId.EnemyDie, SfxId.UiTick })
                {
                    var clip = procSfx.Get(id);
                    var data = new float[clip.samples];
                    Assert.That(clip.GetData(data, 0), Is.True, id.ToString());
                    float peak = 0f;
                    foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
                    Assert.That(peak, Is.GreaterThan(0.001f), id.ToString());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
