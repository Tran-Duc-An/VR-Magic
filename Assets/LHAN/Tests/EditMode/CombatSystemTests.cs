using System;
using LHAN.Audio;
using LHAN.Combat;
using LHAN.Combat.Loot;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class CombatSystemTests
    {
        [Test]
        public void DamageConsumesArmorBeforeHealthAndRaisesDamageEvent()
        {
            var go = new GameObject("HealthTest");
            try
            {
                var health = go.AddComponent<Health>();
                health.Configure(Team.Player, 6, 1, 180);
                int damageEvents = 0;
                health.Damaged += _ => damageEvents++;
                var damage = new DamageInfo(2, Team.Enemy, DamageKind.Melee, Vector3.zero,
                    Vector3.forward, 0f, null, false);

                health.ApplyDamage(damage);

                Assert.That(health.Armor, Is.Zero);
                Assert.That(health.Current, Is.EqualTo(5));
                Assert.That(damageEvents, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void LootTableRollUsesConfiguredWeightsWithinTwoPercent()
        {
            var table = ScriptableObject.CreateInstance<LootTable>();
            try
            {
                table.entries = new[]
                {
                    new LootTable.Entry { kind = LootKind.Gold, weight = 45 },
                    new LootTable.Entry { kind = LootKind.Orb, weight = 30 },
                    new LootTable.Entry { kind = LootKind.Potion, weight = 25 }
                };
                var random = new System.Random(8128);
                int gold = 0, orb = 0, potion = 0;
                for (int i = 0; i < 10000; i++)
                {
                    switch (LootResolver.Roll(table, random))
                    {
                        case LootKind.Gold: gold++; break;
                        case LootKind.Orb: orb++; break;
                        case LootKind.Potion: potion++; break;
                    }
                }

                Assert.That(gold / 10000f, Is.EqualTo(0.45f).Within(0.02f));
                Assert.That(orb / 10000f, Is.EqualTo(0.30f).Within(0.02f));
                Assert.That(potion / 10000f, Is.EqualTo(0.25f).Within(0.02f));
            }
            finally { UnityEngine.Object.DestroyImmediate(table); }
        }

        [Test]
        public void ProceduralAudioBuildsTheDocumentedWandShot()
        {
            var go = new GameObject("ProcSfxTest");
            try
            {
                var sfx = go.AddComponent<ProcSfx>();
                var clip = sfx.Get(SfxId.ShotWand);
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.frequency, Is.EqualTo(44100));
                Assert.That(clip.length, Is.EqualTo(0.10f).Within(0.001f));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
