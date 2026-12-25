using System.Reflection;
using System.Linq;
using LHAN.Audio;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LHAN.Tests
{
    public sealed class MusicDirectorTests
    {
        [Test]
        public void EventsResolveToDocumentedTracksAndFades()
        {
            AssertDirective(MusicEvent.EnterHub, "Music_Hub", 1.5f, 1.5f);
            AssertDirective(MusicEvent.BoonScreen, "Music_Boon", 0.8f, 0.8f);
            AssertDirective(MusicEvent.FloorExplore, "Music_F2_Explore", 1.5f, 1.5f, 2);
            AssertDirective(MusicEvent.CombatStarted, "Music_F1_Combat", 0.75f, 0.75f);
            AssertDirective(MusicEvent.RoomCleared, "Music_F3_Explore", 2f, 2f, 3);
            AssertDirective(MusicEvent.ShopEntered, "Music_Shop", 1f, 1f);
            AssertDirective(MusicEvent.SpecialRoomEntered, "Music_Special", 1f, 1f);
            AssertDirective(MusicEvent.RoomLeft, "Music_F2_Explore", 1f, 1f, 2);
            AssertDirective(MusicEvent.BossIntro, "Music_Boss_Rattlebones", 0.3f, 0f);
            AssertDirective(MusicEvent.BossIntro, "Music_Boss_Rattlebones", 0.3f, 0f, 3);
            AssertDirective(MusicEvent.BossIntro, "Music_Boss_Custom", 0.3f, 0f, 2, "Music_Boss_Custom");
            AssertDirective(MusicEvent.Death, "Music_Death", 0.5f, 1f);

            var victory = MusicDirector.Resolve(MusicEvent.Victory);
            Assert.That(victory.TrackKey, Is.EqualTo("Music_Victory"));
            Assert.That(victory.IsVictory, Is.True);
            Assert.That(victory.FadeInSeconds, Is.EqualTo(1f));

            var pause = MusicDirector.Resolve(MusicEvent.Pause);
            Assert.That(pause.IsPause, Is.True);
            Assert.That(pause.FadeInSeconds, Is.EqualTo(0.3f));
            Assert.That(MusicDirector.Resolve(MusicEvent.Resume).IsResume, Is.True);
        }

        [Test]
        public void EnterHubDoesNotCreateFallbackAudioAndUsesOnlyOneMusicSource()
        {
            bool soundWasEnabled = AudioManager.SoundEnabled;
            AudioManager.SoundEnabled = true;
            try
            {
            var instanceField = typeof(AudioManager).GetField("<Instance>k__BackingField",
                BindingFlags.Static | BindingFlags.NonPublic);
            var previousInstance = instanceField.GetValue(null);
            instanceField.SetValue(null, null);
            var go = new GameObject("MusicDirectorTests");
            try
            {
                // Imported music may be present; the clip is the real imported asset, never a generated fallback.
                var imported = Resources.Load<AudioClip>("LHAN/Music/Music_Hub");
                var audio = go.AddComponent<AudioManager>();
                if (imported == null)
                    LogAssert.Expect(LogType.Warning, "[LHAN] Music asset missing at Resources/LHAN/Music/Music_Hub; continuing silently.");
                typeof(AudioManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(audio, null);

                audio.HandleMusicEvent(MusicEvent.EnterHub);
                audio.HandleMusicEvent(MusicEvent.EnterHub);

                var sources = go.GetComponentsInChildren<AudioSource>();
                if (imported == null)
                {
                    Assert.That(audio.CurrentMusic, Is.Null);
                    Assert.That(sources.Count(source => source.clip != null), Is.EqualTo(0));
                }
                else
                {
                    Assert.That(audio.CurrentMusic, Is.Not.Null);
                    Assert.That(sources.Count(source => source.clip == imported), Is.EqualTo(1), "Only one music source plays Music_Hub.");
                    Assert.That(sources.Count(source => source.clip != null && source.clip != imported), Is.EqualTo(0), "No fallback or duplicate audio.");
                }
                Assert.That(sources.Length, Is.EqualTo(31));
                Assert.That(sources.Count(source => source.spatialBlend >= 0.8f), Is.EqualTo(24),
                    "The 24 spatial SFX sources include the reserved loop source.");
                Assert.That(sources.Count(source => source.spatialBlend == 0f), Is.EqualTo(7),
                    "Two music sources, one sting source, and four UI sources.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                instanceField.SetValue(null, previousInstance);
            }
            }
            finally { AudioManager.SoundEnabled = soundWasEnabled; }
        }

        private static void AssertDirective(MusicEvent eventType, string expectedTrack, float fadeOut, float fadeIn,
            int floorIndex = 1, string bossTrack = null)
        {
            var directive = MusicDirector.Resolve(eventType, floorIndex, bossTrack);
            Assert.That(directive.TrackKey, Is.EqualTo(expectedTrack), eventType.ToString());
            Assert.That(directive.FadeOutSeconds, Is.EqualTo(fadeOut), eventType.ToString());
            Assert.That(directive.FadeInSeconds, Is.EqualTo(fadeIn), eventType.ToString());
        }
    }
}
