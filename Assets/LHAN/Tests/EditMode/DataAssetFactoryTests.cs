using System.IO;
using LHAN.Combat;
using LHAN.Dungeon;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class DataAssetFactoryTests
    {
        private const string Root = "Assets/LHAN/ScriptableObjects";
        private const string RebuildMenu = "LHAN/Build/Rebuild Data Assets";

        [Test]
        public void RebuildCreatesTypedPersistentAssetsAndPreservesExistingGuid()
        {
            string weaponPath = Root + "/Weapons/w_rusty_sword.asset";
            Assert.That(EditorApplication.ExecuteMenuItem(RebuildMenu), Is.True);

            string guidBefore = AssetDatabase.AssetPathToGUID(weaponPath);
            Assert.That(EditorApplication.ExecuteMenuItem(RebuildMenu), Is.True);
            string guidAfter = AssetDatabase.AssetPathToGUID(weaponPath);
            Assert.That(guidAfter, Is.Not.Empty);
            Assert.That(guidAfter, Is.EqualTo(guidBefore));

            AssertTypedAssets<WeaponDef>("Weapons", 15);
            AssertTypedAssets<SkinDef>("Skins", 11);
            AssertTypedAssets<SpellDef>("Spells", 6);
            AssertTypedAssets<HeroSkillDef>("Skills", 10);
            AssertTypedAssets<ConsumableDef>("Consumables", 3);
            AssertTypedAssets<EnemyDef>("Enemies", 7);
            AssertTypedAssets<BossDef>("Bosses", 2);
            AssertTypedAssets<BoonDef>("Boons", 20);
            AssertTypedAssets<SpecialEventDef>("Events", 7);
            AssertTypedAssets<LootTable>("LootTables", 9);
            AssertTypedAssets<FloorRecipe>("Floors", 3);
        }

        [Test]
        public void ManifestValuesSurviveAssetDatabaseReload()
        {
            Assert.That(EditorApplication.ExecuteMenuItem(RebuildMenu), Is.True);

            WeaponDef hammer = AssetDatabase.LoadAssetAtPath<WeaponDef>(Root + "/Weapons/w_bonk_hammer.asset");
            Assert.That(hammer.damage, Is.EqualTo(18));
            Assert.That(hammer.alwaysStagger, Is.True);

            SpellDef chain = AssetDatabase.LoadAssetAtPath<SpellDef>(Root + "/Spells/s_chain_zap.asset");
            Assert.That(chain.chainCount, Is.EqualTo(4));
            Assert.That(chain.status, Is.EqualTo(StatusKind.Shock));

            ConsumableDef greenPotion = AssetDatabase.LoadAssetAtPath<ConsumableDef>(Root + "/Consumables/c_green_potion.asset");
            Assert.That(greenPotion.fillArmorToMax, Is.True);
            Assert.That(greenPotion.tempDuration, Is.EqualTo(10f));

            EnemyDef brute = AssetDatabase.LoadAssetAtPath<EnemyDef>(Root + "/Enemies/e_bone_brute.asset");
            Assert.That(brute.maxPerWave, Is.EqualTo(1));
            Assert.That(brute.dropGoldMultiplier, Is.EqualTo(3f));

            BossDef rattlebones = AssetDatabase.LoadAssetAtPath<BossDef>(Root + "/Bosses/b_rattlebones.asset");
            Assert.That(rattlebones.hp, Is.EqualTo(300));
            Assert.That(rattlebones.movesetJson, Does.Contain("Chop + Cut"));

            BoonDef thickBones = AssetDatabase.LoadAssetAtPath<BoonDef>(Root + "/Boons/b_thick_bones.asset");
            Assert.That(thickBones.maxStacks, Is.EqualTo(3));
            Assert.That(thickBones.effect, Is.EqualTo(BoonEffect.MaxHp));

            SpecialEventDef altar = AssetDatabase.LoadAssetAtPath<SpecialEventDef>(Root + "/Events/ev_blood_altar.asset");
            Assert.That(altar.weight, Is.EqualTo(15));
            Assert.That(altar.interaction, Is.EqualTo("Pinch tap"));

            LootTable chest = AssetDatabase.LoadAssetAtPath<LootTable>(Root + "/LootTables/lt_small_chest.asset");
            Assert.That(chest.entries.Length, Is.EqualTo(3));
            Assert.That(chest.entries[0].weight, Is.EqualTo(45));

            FloorRecipe floor = AssetDatabase.LoadAssetAtPath<FloorRecipe>(Root + "/Floors/floor_1.asset");
            Assert.That(floor.waveBudgets, Is.EqualTo(new[] { 4, 5 }));
            Assert.That(floor.enemyPool.Length, Is.EqualTo(4));
        }

        private static void AssertTypedAssets<T>(string folder, int expectedCount) where T : ScriptableObject
        {
            string path = Root + "/" + folder;
            string[] files = Directory.GetFiles(path, "*.asset");
            Assert.That(files.Length, Is.EqualTo(expectedCount), folder);

            foreach (string file in files)
            {
                string assetPath = file.Replace('\\', '/');
                T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
                Assert.That(asset, Is.Not.Null, assetPath);

                MonoScript script = MonoScript.FromScriptableObject(asset);
                Assert.That(script, Is.Not.Null, assetPath);
                Assert.That(script.GetClass(), Is.EqualTo(typeof(T)), assetPath);

                var serialized = new SerializedObject(asset);
                SerializedProperty scriptProperty = serialized.FindProperty("m_Script");
                Assert.That(scriptProperty, Is.Not.Null, assetPath);
                Assert.That(scriptProperty.objectReferenceValue, Is.EqualTo(script), assetPath);
            }
        }
    }
}
