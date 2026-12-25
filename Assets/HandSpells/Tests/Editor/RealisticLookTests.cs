using NUnit.Framework;
using UnityEngine;

namespace CyclingToWalking.HandSpells.Tests
{
    public class RealisticLookTests
    {
        private VfxLibrary previous, normal, realistic;
        private Material haze;

        [SetUp]
        public void SetUp()
        {
            previous = VfxArt.Lib;
            normal = ScriptableObject.CreateInstance<VfxLibrary>();
            realistic = ScriptableObject.CreateInstance<VfxLibrary>();
            realistic.realistic = true;
            haze = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            realistic.heatHazeMaterial = haze;
        }

        [TearDown]
        public void TearDown()
        {
            VfxArt.Lib = previous;
            Object.DestroyImmediate(normal);
            Object.DestroyImmediate(realistic);
            Object.DestroyImmediate(haze);
        }

        [Test]
        public void Realistic_IsFalse_WhenLibraryMissing()
        {
            VfxArt.Lib = null;
            Assert.IsFalse(VfxArt.Realistic);
            Assert.IsTrue(VfxArt.ShowDamageNumbers);
        }

        [Test]
        public void SmokeMat_IsLit_WhenRealistic()
        {
            VfxArt.Lib = realistic;
            StringAssert.Contains("Simple Lit", VfxArt.SmokeMat.shader.name);
        }

        [Test]
        public void SmokeMat_Rebuilds_WhenLibraryChanges()
        {
            VfxArt.Lib = normal;
            var before = VfxArt.SmokeMat;
            VfxArt.Lib = realistic;
            var after = VfxArt.SmokeMat;
            Assert.AreNotSame(before, after);
            StringAssert.Contains("Unlit", before.shader.name);
            StringAssert.Contains("Simple Lit", after.shader.name);
        }

        [Test]
        public void Haze_Skipped_WithoutOpaqueTexture()
        {
            VfxArt.Lib = realistic;
            Assert.IsNull(VfxArt.HazeMaterial(false));
            Assert.AreSame(haze, VfxArt.HazeMaterial(true));
        }
    }
}
