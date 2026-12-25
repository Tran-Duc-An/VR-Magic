using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using LHAN.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>GDD §2.24: any skin, one melee and one ranged weapon, kept between sessions and worn in the run.</summary>
    public sealed class LoadoutTests
    {
        private static readonly string[] Keys = { "Test." + Loadout.KeySkin, "Test." + Loadout.KeyMelee, "Test." + Loadout.KeyRanged };

        [SetUp] public void SaveUnderTestNames() => Loadout.KeyPrefix = "Test.";

        [TearDown]
        public void Clean()
        {
            foreach (var key in Keys) PlayerPrefs.DeleteKey(key);
            Loadout.KeyPrefix = string.Empty;
        }

        private static T[] All<T>(string folder) where T : ScriptableObject
            => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/LHAN/ScriptableObjects/" + folder })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).ToArray();

        private static Loadout New() => new Loadout(All<SkinDef>("Skins"), All<WeaponDef>("Weapons"));
        private static HeroDef Hero(string id) => All<HeroDef>("Heroes").First(h => h.id == id);

        [Test]
        public void OffersEverySkinAndEveryWeapon()
        {
            var loadout = New();
            Assert.That(loadout.Skins.Count, Is.EqualTo(29));
            Assert.That(loadout.Skins.Select(s => s.id), Is.SupersetOf(new[] { "v_ly", "v_tran", "v_letrunghung", "v_trinh", "v_nguyen", "v_bau" }));
            Assert.That(loadout.MeleeWeapons.Count, Is.EqualTo(8));
            Assert.That(loadout.RangedWeapons.Count, Is.EqualTo(3));
            foreach (var skin in loadout.Skins)
            {
                Assert.That(skin.modelPrefab, Is.Not.Null, skin.id);
                var animator = skin.modelPrefab.GetComponentInChildren<Animator>();
                Assert.That(animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid, Is.True, skin.id + " humanoid");
                Assert.That(HeroRig.Find(skin.modelPrefab.transform, HeroRig.RightSlot), Is.Not.Null, skin.id + " can hold a weapon");
            }
            foreach (var weapon in loadout.MeleeWeapons.Concat(loadout.RangedWeapons)) Assert.That(weapon.heldPrefab, Is.Not.Null, weapon.id);
        }

        [Test]
        public void SteppingGoesThroughAllOfThemAndAround()
        {
            var loadout = New();
            loadout.UseDefaults(Hero("h_knight"));
            var first = loadout.Skin;
            var seen = Enumerable.Range(0, loadout.Skins.Count).Select(_ => { loadout.StepSkin(1); return loadout.Skin; }).Distinct().Count();
            Assert.That(seen, Is.EqualTo(loadout.Skins.Count));
            Assert.That(loadout.Skin, Is.EqualTo(first));
            loadout.StepSkin(-1);
            loadout.StepSkin(1);
            Assert.That(loadout.Skin, Is.EqualTo(first));
        }

        [Test]
        public void TheChoiceSurvivesARestart()
        {
            var loadout = New();
            loadout.UseDefaults(Hero("h_knight"));
            while (loadout.Skin.id != "v_trinh") loadout.StepSkin(1);
            while (loadout.Melee.id != "w_truong_dao") loadout.StepMelee(1);
            while (loadout.Ranged.id != "w_longbow") loadout.StepRanged(1);
            loadout.Save();

            var next = New();
            next.Load(Hero("h_knight"));
            Assert.That((next.Skin.id, next.Melee.id, next.Ranged.id), Is.EqualTo(("v_trinh", "w_truong_dao", "w_longbow")));
        }

        [Test]
        public void UnknownSavedIdsFallBackToTheHero()
        {
            foreach (var key in Keys) PlayerPrefs.SetString(key, "gone");
            var loadout = New();
            loadout.Load(Hero("h_ranger"));
            Assert.That((loadout.Skin.id, loadout.Melee.id, loadout.Ranged.id), Is.EqualTo(("h_ranger", "w_rusty_sword", "w_crossbow")));
        }

        [Test]
        public void RangedHeroesStartWithTheRangedWeaponInHand()
        {
            var loadout = New();
            loadout.UseDefaults(Hero("h_ranger"));
            Assert.That(loadout.Active(Hero("h_ranger")).kind, Is.EqualTo(WeaponKind.Ranged));
            Assert.That(loadout.Active(Hero("h_knight")).kind, Is.EqualTo(WeaponKind.Melee));
            Assert.That(loadout.Secondary(Hero("h_knight")).kind, Is.EqualTo(WeaponKind.Ranged));
        }

        [Test]
        public void ASavedWandFallsBackToARealWeapon()
        {
            PlayerPrefs.SetString(Keys[2], "w_appr_wand"); // removed with the magic
            var loadout = New();
            loadout.Load(Hero("h_knight"));
            Assert.That(loadout.Ranged.id, Is.EqualTo("w_crossbow"));
        }

        [Test]
        public void ShootAndSlashDrawTheWeaponTheyNeed()
        {
            var go = new GameObject("DrawTest");
            try
            {
                var inventory = go.AddComponent<Inventory>();
                var loadout = New();
                loadout.UseDefaults(Hero("h_knight"));
                inventory.SetWeapons(loadout.Melee, loadout.Ranged);
                inventory.Hold(WeaponKind.Ranged);
                Assert.That(inventory.ActiveWeapon, Is.EqualTo(loadout.Ranged));
                inventory.Hold(WeaponKind.Ranged);
                Assert.That(inventory.ActiveWeapon, Is.EqualTo(loadout.Ranged), "already in hand");
                inventory.Hold(WeaponKind.Melee);
                Assert.That(inventory.ActiveWeapon, Is.EqualTo(loadout.Melee));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThePlayerCarriesTheChosenWeapons()
        {
            var go = new GameObject("LoadoutPlayer");
            try
            {
                var inventory = go.AddComponent<Inventory>();
                var loadout = New();
                loadout.UseDefaults(Hero("h_knight"));
                while (loadout.Melee.id != "w_spear") loadout.StepMelee(1);
                while (loadout.Ranged.id != "w_longbow") loadout.StepRanged(1);
                inventory.SetStartLoadout(loadout.Active(Hero("h_knight")), loadout.Secondary(Hero("h_knight")), 4);
                inventory.ResetForNewRun();
                Assert.That((inventory.ActiveWeapon.id, inventory.SecondaryWeapon.id), Is.EqualTo(("w_spear", "w_longbow")));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
