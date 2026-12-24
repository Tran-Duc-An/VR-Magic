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
