using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LHAN.Combat;
using LHAN.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>GDD intro: people fight with steel, wood and their legs.</summary>
    public sealed class NoMagicTests
    {
        private static readonly Regex Magic = new Regex(@"\b(spells?|magic(al)?|wands?|staffs?|mana|energy|burns?|frost|chill|freeze|frozen|shock|wizard|mage|hexer|fireball)\b", RegexOptions.IgnoreCase);

        [Test]
        public void NothingInTheGameDataIsMagic()
        {
            string data = File.ReadAllText("Assets/LHAN/Editor/Import/lhan_data_manifest.json");
            // Texts the player reads; icon paths of the bought icon pack may keep their names.
            var texts = Regex.Matches(data, "\"(displayName|flavor|effectDescription|attackDescription|nameLine|quipLine|description|tagline)\":\\s*\"([^\"]*)\"").Cast<Match>().Select(m => m.Groups[2].Value).ToList();
            Assert.That(texts.Count, Is.GreaterThan(50));
            CollectionAssert.IsEmpty(texts.Where(t => Magic.IsMatch(t)));
        }

        [Test]
        public void NoTextInTheGameMentionsMagic()
        {
            var texts = typeof(LHAN.UI.Strings).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue());
            CollectionAssert.IsEmpty(texts.Where(t => Magic.IsMatch(t)));
            CollectionAssert.IsEmpty(LHAN.UI.KeyGuide.Keys.Values.Where(k => Magic.IsMatch(k.action)));
        }

        [Test]
        public void EveryRangedShotCostsStaminaAndEveryHeroCarriesBothKinds()
        {
            var weapons = AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects" }).Select(g => AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            Assert.That(weapons.Count, Is.EqualTo(11));
            foreach (var weapon in weapons)
                Assert.That(weapon.staminaCost, weapon.kind == WeaponKind.Ranged ? Is.InRange(5f, 30f) : Is.EqualTo(0f), weapon.id);
            var heroes = AssetDatabase.FindAssets("t:HeroDef", new[] { "Assets/LHAN/ScriptableObjects" }).Select(g => AssetDatabase.LoadAssetAtPath<HeroDef>(AssetDatabase.GUIDToAssetPath(g))).ToList();
            Assert.That(heroes.Count, Is.EqualTo(4));
            foreach (var hero in heroes) Assert.That(hero.activeWeapon.kind, Is.Not.EqualTo(hero.secondaryWeapon.kind), hero.id);
        }
    }
}
