using NUnit.Framework;
using UnityEngine;

namespace CyclingToWalking.HandSpells.Tests
{
    public class RecordedAudioTests
    {
        private VfxLibrary previous, library;
        private ElementDef fire, water;
        private AudioClip fireClip, sharedClip;

        [SetUp]
        public void SetUp()
        {
            previous = VfxArt.Lib;
            library = ScriptableObject.CreateInstance<VfxLibrary>();
            fire = ScriptableObject.CreateInstance<ElementDef>();
            water = ScriptableObject.CreateInstance<ElementDef>();
            fireClip = AudioClip.Create("fire", 64, 1, 44100, false);
            sharedClip = AudioClip.Create("shared", 64, 1, 44100, false);
            VfxArt.Lib = library;
        }

        [TearDown]
        public void TearDown()
        {
            VfxArt.Lib = previous;
            foreach (var o in new Object[] { library, fire, water, fireClip, sharedClip }) Object.DestroyImmediate(o);
        }

        private static SfxClips Entry(SfxKind kind, ElementDef element, params AudioClip[] clips) =>
            new SfxClips { kind = kind, element = element, clips = clips };

        [Test]
        public void Find_PrefersTheElementsOwnEntry()
        {
            library.sounds = new[] { Entry(SfxKind.Whoosh, null, sharedClip), Entry(SfxKind.Whoosh, fire, fireClip) };
            Assert.AreSame(fireClip, ProceduralAudio.Find(SfxKind.Whoosh, fire).clips[0]);
            Assert.AreSame(sharedClip, ProceduralAudio.Find(SfxKind.Whoosh, water).clips[0]);
        }

        [Test]
        public void Find_IsNull_ForAnotherElementOrKind()
        {
            library.sounds = new[] { Entry(SfxKind.Whoosh, fire, fireClip) };
            Assert.IsNull(ProceduralAudio.Find(SfxKind.Whoosh, water));
            Assert.IsNull(ProceduralAudio.Find(SfxKind.Whoosh, null));
            Assert.IsNull(ProceduralAudio.Find(SfxKind.Thump, fire));
        }

        [Test]
        public void Find_IgnoresMissingClipsAndMissingLibrary()
        {
            library.sounds = new[] { Entry(SfxKind.Whoosh, fire), Entry(SfxKind.Whoosh, fire, (AudioClip)null), null };
            Assert.IsNull(ProceduralAudio.Find(SfxKind.Whoosh, fire));
            VfxArt.Lib = null;
            Assert.IsNull(ProceduralAudio.Find(SfxKind.Whoosh, fire));
        }

        [Test]
        public void StartLoop_IsSilent_WhenRecordedOnlyKindHasNoClip()
        {
            Assert.IsNull(ProceduralAudio.StartLoop(SfxKind.Travel, null, 1f, 1f, fire));
        }
    }
}
