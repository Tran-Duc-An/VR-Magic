using System.Linq;
using LHAN.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>Hanging clothes: every domestic skin has them, all layers share the bones, and they stay out of the legs.</summary>
    public sealed class ClothTests
    {
        private static readonly string[] Skins = AssetDatabase.FindAssets("v_ t:Prefab", new[] { "Assets/LHAN/Prefabs/Heroes" })
            .Select(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))).Where(n => n.StartsWith("v_")).OrderBy(n => n).ToArray();

        private static GameObject Spawn(string id) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LHAN/Prefabs/Heroes/" + id + ".prefab"));

        [TestCaseSource(nameof(Skins))]
        public void SkirtStaysOutsideTheLegsWhileStandingAndStepping(string id)
        {
            var body = Spawn(id);
            try
            {
                var cloth = body.GetComponentInChildren<ClothChains>();
                Assert.NotNull(cloth, "no hanging clothes");
                Assert.AreEqual(cloth.Nodes.Length * cloth.Limbs.Length, cloth.RestSides.Length);
                cloth.HangFor(120);
                Assert.Less(cloth.WorstDepthInLegs(), 0.02f, "standing");
                cloth.Limbs[0].A.Rotate(body.transform.right, -40f, Space.World);
                cloth.HangFor(120);
                Assert.Less(cloth.WorstDepthInLegs(), 0.03f, "one knee raised");
                Assert.IsTrue(cloth.Nodes.All(n => n.position.y > body.transform.position.y - 0.01f && n.position.y < 1.6f), "no node flies away");
            }
            finally { Object.DestroyImmediate(body); }
        }

        [TestCaseSource(nameof(Skins))]
        public void EveryVertexHasFullWeightOnRealBones(string id)
        {
            var body = Spawn(id);
            try
            {
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.AreEqual(skin.bones.Length, skin.sharedMesh.bindposes.Length);
                Assert.IsTrue(skin.bones.All(b => b != null));
                foreach (var w in skin.sharedMesh.boneWeights)
                    if (Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > 0.02f || Mathf.Max(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3) >= skin.bones.Length) Assert.Fail("bad weight");
            }
            finally { Object.DestroyImmediate(body); }
        }

        /// <summary>Cloth used to tremble on a figure standing still whenever the frame rate wavered: 5 to 9 mm from frame to frame.</summary>
        [TestCaseSource(nameof(Skins))]
        public void HangsStillWhenTheFrameRateIsUneven(string id) =>
            Assert.Less(LHAN.EditorTools.OutfitLab.Shake("Assets/LHAN/Prefabs/Heroes/" + id + ".prefab", "idle", 110f, true)[1], 2f, "mm of shake in the worst hundredth of the frames");

        /// <summary>A hem that jumps on every stride read 75 to 124 mm before the solver was rewritten; the foot itself reads 35 to 44.</summary>
        [TestCase("v_ly"), TestCase("v_dinh"), TestCase("v_le_mace"), TestCase("v_trinh_lord")]
        public void DoesNotJumpWhileRunning(string id) =>
            Assert.Less(LHAN.EditorTools.OutfitLab.Shake("Assets/LHAN/Prefabs/Heroes/" + id + ".prefab", "run", 60f, false)[1], 65f, "mm of shake in the worst hundredth of the frames");

        /// <summary>Skirts used to climb 40 to 70 cm on a run, all around, and stay at the waist: the ring of cloth could not open for the stride.</summary>
        [TestCaseSource(nameof(Skins))]
        public void HemComesDownAgainWhileRunning(string id)
        {
            var ride = LHAN.EditorTools.OutfitLab.RideUp("Assets/LHAN/Prefabs/Heroes/" + id + ".prefab").Skip(12).ToArray();
            Assert.IsNotEmpty(ride);
            Assert.Less(ride.Average(r => (r.x + r.y + r.z) / 3f), 36f, "cm above where the hem hangs at rest, mean over two seconds of running");
        }

        [Test]
        public void BreastplateIsStiffAndTrousersAreNotPartOfTheGreaves()
        {
            var body = Spawn("v_ly");
            try
            {
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                var weights = skin.sharedMesh.boneWeights;
                BoneWeight[] Of(string material) => skin.sharedMesh.GetIndices(System.Array.FindIndex(skin.sharedMaterials, m => m.name.StartsWith(material))).Distinct().Select(i => weights[i]).ToArray();
                var plate = Of("P_metal_6E261C");
                Assert.IsNotEmpty(plate);
                Assert.IsTrue(plate.All(w => w.weight0 > 0.99f && skin.bones[w.boneIndex0].name == "spine_03"), "the breastplate bends");
                var legs = Of("P_cloth_CDBB98").Select(w => skin.bones[w.boneIndex0].name).Distinct().ToArray();
                Assert.Contains("thigh_l", legs);
                Assert.Contains("calf_r", legs);
            }
            finally { Object.DestroyImmediate(body); }
        }

        [Test]
        public void NoSkinCanBeSeenThrough()
        {
            var prefabs = System.IO.Directory.GetFiles("Assets/LHAN/Prefabs/Heroes", "v_*.prefab").Select(p => p.Replace('\\', '/')).ToArray();
            var holes = LHAN.EditorTools.CharacterSheet.Holes(prefabs, new[] { "Guard_1H@0.2:0:0", "Guard_1H@0.3:0:3.6", "Duck_1H@0.5" }, 160);
            Assert.AreEqual(prefabs.Length, holes.Count);
            foreach (var skin in holes) Assert.Less(skin.Value, 0.6f, skin.Key + " shows the inside of its clothes, percent of the figure"); // the Bau with a missing shoulder had 1.1
        }
    }
}
