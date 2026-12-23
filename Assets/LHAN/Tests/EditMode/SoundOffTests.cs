using System;
using System.Linq;
using System.Reflection;
using LHAN.Audio;
using LHAN.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>FR-AUD-03: no sound of any kind until the owner starts the sound stage.</summary>
    public sealed class SoundOffTests
    {
        private static int StartEverything(bool enabled)
        {
            bool was = AudioManager.SoundEnabled;
            var instance = typeof(AudioManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
            object previous = instance.GetValue(null);
            instance.SetValue(null, null);
            AudioManager.SoundEnabled = enabled;
            var go = new GameObject("SoundOffTests");
            try
            {
                var audio = go.AddComponent<AudioManager>();
                typeof(AudioManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(audio, null);
                if (!enabled)
                    foreach (MusicEvent e in Enum.GetValues(typeof(MusicEvent)))
                        if (e != MusicEvent.Victory && e != MusicEvent.Pause && e != MusicEvent.Resume) // these start coroutines
                            audio.HandleMusicEvent(e);
                foreach (SfxId id in Enum.GetValues(typeof(SfxId))) audio.Play(id);
                audio.PlayLoop(SfxId.ChargeLoop);
                audio.PlayUi(AudioClip.Create("ui", 441, 1, 44100, false));
                if (!enabled)
                    Assert.That(go.GetComponentsInChildren<AudioSource>().Any(s => s.isPlaying || s.clip != null), Is.False);
                return audio.StartedCount;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                instance.SetValue(null, previous);
                AudioManager.SoundEnabled = was;
            }
        }

        [Test] public void SoundIsOffByDefault() => Assert.That(AudioManager.SoundEnabled, Is.False);
        [Test] public void NothingPlaysWhileSoundIsOff() => Assert.That(StartEverything(false), Is.Zero);
        [Test] public void TheSameCallsPlayOnceSoundIsOn() =>
            Assert.That(StartEverything(true), Is.GreaterThan(Enum.GetValues(typeof(SfxId)).Length));
    }
}
