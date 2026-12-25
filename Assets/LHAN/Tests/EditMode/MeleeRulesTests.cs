using System.Linq;
using LHAN.Combat;
using LHAN.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>GDD §2.21: each attack type against each answer, at the distance where fights happen.</summary>
    public sealed class MeleeRulesTests
    {
        private const float Reach = 2f;
        // One dash, as in PlayerController.
        private const float Dash = PlayerController.DodgeDistance;

        private static HitOutcome Against(AttackType type, Vector3 position, bool duck = false, bool jump = false, bool block = false,
            float stamina = 100f, bool heavy = false, float facing = 180f)
            => MeleeRules.Resolve(type, heavy, Reach, Vector3.zero, Vector3.forward, new Stance
            {
                Position = position, Forward = Quaternion.Euler(0f, facing, 0f) * Vector3.forward,
                Ducking = duck, Airborne = jump, Blocking = block, Stamina = stamina
            });

        private static readonly Vector3 InFront = new Vector3(0f, 0f, 1.5f);

        [TestCase(AttackType.Slash)]
        [TestCase(AttackType.Overhead)]
        [TestCase(AttackType.Thrust)]
        [TestCase(AttackType.Sweep)]
        public void StandingStillIsAlwaysHit(AttackType type) => Assert.That(Against(type, InFront), Is.EqualTo(HitOutcome.Hit));

        //        type                 duck   jump   side   back
        [TestCase(AttackType.Slash,    true,  false, false, true)]
        [TestCase(AttackType.Overhead, false, false, true,  true)]
        [TestCase(AttackType.Thrust,   false, false, true,  true)]
        [TestCase(AttackType.Sweep,    false, true,  false, true)]
        public void OnlyTheRightAnswersWork(AttackType type, bool duck, bool jump, bool side, bool back)
        {
            HitOutcome Expected(bool safe) => safe ? HitOutcome.Miss : HitOutcome.Hit;
            Assert.That(Against(type, InFront, duck: true), Is.EqualTo(Expected(duck)), "duck");
            Assert.That(Against(type, InFront, jump: true), Is.EqualTo(Expected(jump)), "jump");
            // A small step off the line, not a full dash: what a well-timed side step has covered when the blow lands.
            Assert.That(Against(type, InFront + Vector3.right * 0.7f), Is.EqualTo(Expected(side)), "side step right");
            Assert.That(Against(type, InFront + Vector3.left * 0.7f), Is.EqualTo(Expected(side)), "side step left");
            Assert.That(Against(type, InFront + Vector3.forward * Dash), Is.EqualTo(Expected(back)), "dash back");
        }

        [Test]
        public void AThrustChasesAShortStepBackFurtherThanASlash()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons/w_rusty_sword.asset");
            Assert.That(sword.Attack(AttackType.Thrust).reach, Is.GreaterThan(sword.Attack(AttackType.Slash).reach));
        }

        [Test]
        public void BlockWorksFromTheFrontOnlyAndCostsMoreForHeavyBlows()
        {
            foreach (AttackType type in System.Enum.GetValues(typeof(AttackType)))
            {
                Assert.That(Against(type, InFront, block: true), Is.EqualTo(HitOutcome.Blocked), type + " from the front");
                Assert.That(Against(type, InFront, block: true, facing: 0f), Is.EqualTo(HitOutcome.Hit), type + " in the back");
            }
            Assert.That(MeleeRules.BlockCost(true), Is.GreaterThan(MeleeRules.BlockCost(false)));
            Assert.That(Against(AttackType.Slash, InFront, block: true, stamina: MeleeRules.LightBlockCost - 1f), Is.EqualTo(HitOutcome.GuardBroken));
            Assert.That(Against(AttackType.Slash, InFront, block: true, stamina: MeleeRules.LightBlockCost, heavy: true), Is.EqualTo(HitOutcome.GuardBroken));
        }

        [Test]
        public void BlockingEverythingRunsOutOfStamina()
        {
            // Turtling is not a plan: four light blows, or two heavy ones, use up a full bar.
            Assert.That(Mathf.FloorToInt(PlayerDefense.MaxStamina / MeleeRules.LightBlockCost), Is.EqualTo(4));
            Assert.That(Mathf.FloorToInt(PlayerDefense.MaxStamina / MeleeRules.HeavyBlockCost), Is.EqualTo(2));
        }

        [Test]
        public void EveryEnemyBlowCanBeRead()
        {
            var enemies = AssetDatabase.FindAssets("t:EnemyDef", new[] { "Assets/LHAN/ScriptableObjects/Enemies" })
                .Select(g => AssetDatabase.LoadAssetAtPath<EnemyDef>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            Assert.That(enemies.Length, Is.EqualTo(7));
            foreach (var enemy in enemies)
            {
                foreach (var attack in enemy.melee)
                {
                    // §2.14: 0.6-0.9 s light, 1.0-1.3 s heavy, champions included.
                    foreach (bool champion in new[] { false, true })
                    {
                        float windup = EnemyBrain.WindupSeconds(attack, champion);
                        if (attack.heavy) Assert.That(windup, Is.InRange(1.0f, 1.3f), enemy.id + " " + attack.type);
                        else Assert.That(windup, Is.InRange(0.6f, 0.9f), enemy.id + " " + attack.type);
                    }
                }
                if (enemy.melee.Length == 0) Assert.That(enemy.telegraph, Is.GreaterThanOrEqualTo(EnemyBrain.MinWindup), enemy.id);
            }
        }

        [Test]
        public void PlayerSwingsAreSlowerForHeavierWeapons()
        {
            WeaponDef Load(string id) => AssetDatabase.LoadAssetAtPath<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons/" + id + ".asset");
            float dagger = Load("w_twin_daggers").Attack(AttackType.Slash).Total, sword = Load("w_rusty_sword").Attack(AttackType.Slash).Total,
                halberd = Load("w_halberd").Attack(AttackType.Slash).Total, axe = Load("w_greataxe").Attack(AttackType.Slash).Total;
            Assert.That(dagger, Is.LessThan(sword));
            Assert.That(sword, Is.LessThan(halberd));
            Assert.That(halberd, Is.LessThan(axe));
            Assert.That(sword, Is.InRange(1.0f, 1.3f), "about one sword blow per second");
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects/Weapons" }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon.kind != WeaponKind.Melee) continue;
                Assert.That(weapon.attacks.Select(a => a.type), Is.EquivalentTo(new[] { AttackType.Slash, AttackType.Overhead, AttackType.Thrust }), weapon.id);
                Assert.That(weapon.attacks.Min(a => a.windup), Is.GreaterThanOrEqualTo(0.25f), weapon.id);
            }
        }

        [Test]
        public void ADashStopsArrowsButNotBlades()
        {
            var go = new GameObject("Dash");
            try
            {
                var health = go.AddComponent<Health>();
                health.Configure(Team.Player, 6);
                health.GrantDashProtection(10f);
                DamageInfo Hit(DamageKind kind) => new DamageInfo(1, Team.Enemy, kind, Vector3.zero, Vector3.forward, 0f, null, false);
                health.ApplyDamage(Hit(DamageKind.Projectile));
                Assert.That(health.Current, Is.EqualTo(6));
                health.ApplyDamage(Hit(DamageKind.Melee));
                Assert.That(health.Current, Is.EqualTo(5));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(0.80f, AttackType.Overhead)]
        [TestCase(0.55f, AttackType.Slash)]
        [TestCase(0.30f, AttackType.Thrust)]
        public void TheHeightOfTheFistPicksTheSwing(float wristY, AttackType expected)
            => Assert.That(GestureRouter.FistType(wristY, 0.72f, 0.2f), Is.EqualTo(expected));

        [Test]
        public void EveryAnimatorStateTheCodeAsksForExists()
        {
            var clips = AssetDatabase.LoadAssetAtPath<FighterClips>("Assets/LHAN/Resources/LHAN/FighterClips.asset");
            var wanted = new[] { "Hurt", "Death", "Spawn", "Stagger", "Jump", "Roar", "Throw", "Dash_L", "Dash_R", "Dash_B", "Dash_F",
                "Block_1H", "Block_2H", "BlockHit_1H", "BlockHit_2H", "Duck_1H", "Duck_2H", "Cast", "Cast_Hold", "Cast_Raise" }.ToList();
            foreach (AttackType type in System.Enum.GetValues(typeof(AttackType)))
                foreach (var grip in new[] { "_1H", "_2H" })
                    foreach (var part in new[] { "_Windup", "_Strike", "_Recover" }) wanted.Add(type + grip + part);
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects/Weapons" }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (!string.IsNullOrEmpty(weapon.animClip)) wanted.Add(weapon.animClip);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyDef", new[] { "Assets/LHAN/ScriptableObjects/Enemies" }))
            {
                var enemy = AssetDatabase.LoadAssetAtPath<EnemyDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (enemy.melee.Length > 0) continue;
                wanted.Add(enemy.windupState);
                wanted.Add(enemy.strikeState);
            }
            Assert.That(wanted.Distinct().Where(state => clips.Length(state) <= 0f), Is.Empty);
        }
    }
}
