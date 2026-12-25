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
            Assert.That(enemies.Length, Is.EqualTo(6));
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
            Assert.That(sword, Is.InRange(1.3f, 1.5f), "a single sword blow, or a miss, leaves you open for a while");
            var slash = Load("w_rusty_sword").Attack(AttackType.Slash);
            Assert.That(slash.combo + slash.strike, Is.InRange(0.6f, 0.75f), "after a clean hit the next sword blow follows quickly");
            Assert.That(slash.strike, Is.GreaterThan(slash.windup), "quick to start, long in the swing");
            foreach (var guid in AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects/Weapons" }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon.kind != WeaponKind.Melee) continue;
                Assert.That(weapon.attacks.Select(a => a.type), Is.EquivalentTo(new[] { AttackType.Slash, AttackType.Overhead, AttackType.Thrust }), weapon.id);
                Assert.That(weapon.attacks.Min(a => a.windup), Is.GreaterThanOrEqualTo(0.25f), weapon.id);
            }
        }

        /// <summary>Plays a strike in steps, turning all the while. Returns how far through it (0-1) the blade met the target, or -1.</summary>
        private static float MeetsAt(AttackType type, Vector3 target, float framesPerSecond = 60f, float turnPerSecond = 0f, bool allRound = false,
            float strike = 0.425f)
        {
            float met = -1f, yaw = 0f, step = 1f / (framesPerSecond * strike);
            for (float done = 0f; done < 1f;)
            {
                float before = done, turned = turnPerSecond / framesPerSecond;
                done = Mathf.Min(1f, done + step);
                yaw += turned;
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                if (met < 0f && MeleeRules.Reaches(type, Reach, Vector3.zero, allRound ? target : forward, target)
                    && MeleeRules.BladeTouches(type, before, done, turned, allRound, Reach, Vector3.zero, forward, target)) met = done;
            }
            return met;
        }

        [Test]
        public void TheBladeMissesNobodyInReachAtAnyFrameRate()
        {
            foreach (var type in new[] { AttackType.Slash, AttackType.Overhead, AttackType.Thrust })
                foreach (float fps in new[] { 5f, 15f, 30f, 60f, 144f })
                    for (float angle = -170f; angle <= 170f; angle += 5f)
                        for (float distance = 0.6f; distance <= 2.2f; distance += 0.4f)
                        {
                            Vector3 target = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                            bool inside = MeleeRules.Reaches(type, Reach, Vector3.zero, Vector3.forward, target);
                            Assert.That(MeetsAt(type, target, fps) > 0f, Is.EqualTo(inside), $"{type} at {fps} fps, {angle} degrees, {distance} m");
                            if (type == AttackType.Slash)
                                Assert.That(MeetsAt(type, target, fps, allRound: true), Is.GreaterThan(0f), $"all round at {fps} fps, {angle} degrees");
                        }
        }

        [Test]
        public void ASlashCrossesFromRightToLeft()
        {
            Vector3 At(float angle) => Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.5f;
            float right = MeetsAt(AttackType.Slash, At(60f), 240f), front = MeetsAt(AttackType.Slash, At(0f), 240f), left = MeetsAt(AttackType.Slash, At(-60f), 240f);
            Assert.That(right, Is.LessThan(front));
            Assert.That(front, Is.LessThan(left));
            Assert.That(front, Is.InRange(0.2f, 0.35f), "when the blade is seen to cross the front, not halfway through the strike");
        }

        [Test]
        public void TurningIntoTheSwingLandsSooner()
        {
            Vector3 left = Quaternion.Euler(0f, -40f, 0f) * Vector3.forward * 1.5f;
            float still = MeetsAt(AttackType.Slash, left, 240f), into = MeetsAt(AttackType.Slash, left, 240f, -180f), away = MeetsAt(AttackType.Slash, left, 240f, 60f);
            Assert.That(into, Is.InRange(0f, still - 0.001f));
            Assert.That(away, Is.GreaterThan(still));
            Assert.That(MeetsAt(AttackType.Slash, left, 240f, 180f), Is.LessThan(0f), "turned so far away that the blade never gets there");
        }

        [Test]
        public void AThrustNeedsLongerToReachFurther()
            => Assert.That(MeetsAt(AttackType.Thrust, Vector3.forward * 1.2f, 240f), Is.LessThan(MeetsAt(AttackType.Thrust, Vector3.forward * 2.2f, 240f)));

        [Test]
        public void TurningIsHeavierDuringASwing()
        {
            Assert.That(MeleeRules.SwingTurn(1f, 0.02f, false, false), Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(MeleeRules.SwingTurn(-1f, 0.02f, true, true), Is.EqualTo(-0.525f).Within(0.001f));
            Assert.That(MeleeRules.SwingTurn(60f, 0.02f, false, true), Is.EqualTo(3.6f).Within(0.001f), "no spinning during the strike");
        }

        [Test]
        public void TheBladeInTheRulesIsTheBladeOnScreen()
        {
            var hero = AssetDatabase.LoadAssetAtPath<HeroDef>("Assets/LHAN/ScriptableObjects/Heroes/h_knight.asset");
            var sword = AssetDatabase.LoadAssetAtPath<WeaponDef>("Assets/LHAN/ScriptableObjects/Weapons/w_rusty_sword.asset");
            var clip = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/LHAN" }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>().First(c => c.name == "Slash_1H_Strike");
            var model = Object.Instantiate(hero.modelPrefab);
            try
            {
                var hand = HeroRig.Find(model.transform, HeroRig.RightSlot);
                var mesh = Object.Instantiate(sword.heldPrefab, hand, false).GetComponentInChildren<MeshFilter>();
                foreach (float done in new[] { 0f, 0.167f, 0.25f, 0.333f, 0.5f, 1f })
                {
                    clip.SampleAnimation(model.GetComponentInChildren<Animator>().gameObject, clip.length * done);
                    Vector3 tip = mesh.sharedMesh.vertices.Select(mesh.transform.TransformPoint).OrderByDescending(v => (v - hand.position).sqrMagnitude).First();
                    tip = model.transform.InverseTransformPoint(tip);
                    Assert.That(Mathf.Atan2(tip.x, tip.z) * Mathf.Rad2Deg, Is.EqualTo(MeleeRules.BladeYaw(done)).Within(6f), "at " + done);
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        [Test]
        public void OneSwingHurtsEachEnemyOnce()
        {
            var attacker = new GameObject("Attacker");
            Health Enemy(float angle)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.localScale = new Vector3(0.6f, 1f, 0.6f);
                go.transform.position = new Vector3(500f, 0f, 500f) + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 1.5f;
                var health = go.AddComponent<Health>();
                health.Configure(Team.Enemy, 100);
                return health;
            }
            attacker.transform.position = new Vector3(500f, 0f, 500f);
            var enemies = new[] { Enemy(50f), Enemy(0f), Enemy(-50f), Enemy(180f) };
            try
            {
                Physics.SyncTransforms();
                var hitbox = attacker.AddComponent<MeleeHitbox>();
                var attack = new MeleeAttack { type = AttackType.Slash, reach = 2f, damage = 9, strike = 0.425f };
                foreach (int expected in new[] { 91, 82 })
                {
                    hitbox.BeginSwing();
                    int touched = 0;
                    for (int i = 0; i < 25; i++) touched = hitbox.Sweep(null, attack, Team.Player, 9, false, i / 25f, (i + 1) / 25f, 0f);
                    Assert.That(touched, Is.EqualTo(3));
                    Assert.That(hitbox.Landed, Is.EqualTo(3));
                    Assert.That(enemies.Select(e => e.Current), Is.EqualTo(new[] { expected, expected, expected, 100 }));
                }
            }
            finally
            {
                foreach (var enemy in enemies) Object.DestroyImmediate(enemy.gameObject);
                Object.DestroyImmediate(attacker);
            }
        }

        [Test]
        public void EveryMeleeWeaponCombosAndHeavierOnesTakeLonger()
        {
            var weapons = AssetDatabase.FindAssets("t:WeaponDef", new[] { "Assets/LHAN/ScriptableObjects/Weapons" })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponDef>(AssetDatabase.GUIDToAssetPath(g))).Where(w => w.kind == WeaponKind.Melee).ToArray();
            Assert.That(weapons.Length, Is.EqualTo(8));
            var sword = weapons.First(w => w.id == "w_rusty_sword").Attack(AttackType.Slash);
            Assert.That(MeleeRules.ComboStamina(sword), Is.EqualTo(MeleeRules.ComboCost).Within(0.01f));
            foreach (var weapon in weapons)
                foreach (var a in weapon.attacks)
                {
                    string which = weapon.id + " " + a.type;
                    Assert.That(a.combo, Is.InRange(0.1f, a.windup), which + ": a combo is never slower than a fresh swing");
                    Assert.That(a.recovery, Is.GreaterThan(a.strike), which + ": a miss leaves you open");
                    Assert.That(a.strike, Is.InRange(0.25f, 0.6f), which);
                    if (a.type != AttackType.Slash) continue;
                    // Damage per second in a combo stays near the sword's: a weapon is a style, not a rank.
                    float share = a.damage / (a.combo + a.strike) / (sword.damage / (sword.combo + sword.strike));
                    Assert.That(share, Is.InRange(0.75f, 1.45f), which);
                }
        }

        // ---- riposte and counter
        private static HitOutcome Answer(AttackType blow, AttackType answer, bool countering, bool warded, float facing = 180f, float stamina = 0f)
            => MeleeRules.Resolve(blow, true, Reach, Vector3.zero, Vector3.forward, new Stance
            {
                Position = InFront, Forward = Quaternion.Euler(0f, facing, 0f) * Vector3.forward, Stamina = stamina,
                Countering = countering, CounterType = answer, Warded = warded
            });

        [Test]
        public void ACounterNeedsTheSameAttackAndTheRightSide()
        {
            foreach (var blow in new[] { AttackType.Slash, AttackType.Overhead, AttackType.Thrust })
                foreach (var answer in new[] { AttackType.Slash, AttackType.Overhead, AttackType.Thrust })
                    Assert.That(Answer(blow, answer, true, false), Is.EqualTo(blow == answer ? HitOutcome.Countered : HitOutcome.Hit), blow + " against " + answer);
            Assert.That(Answer(AttackType.Slash, AttackType.Slash, true, false, facing: 0f), Is.EqualTo(HitOutcome.Hit), "not in the back");
            Assert.That(Answer(AttackType.Slash, AttackType.Slash, false, true), Is.EqualTo(HitOutcome.Blocked), "guarded without stamina");
            Assert.That(Answer(AttackType.Slash, AttackType.Slash, false, true, facing: 0f), Is.EqualTo(HitOutcome.Hit), "guarded in front only");
        }

        [Test]
        public void ARiposteFollowsAStoppedBlowAndOnlyForAMoment()
        {
            var parry = new Parry();
            Assert.That(parry.Attack(AttackType.Slash, false, 1f), Is.False, "nothing to answer");
            Assert.That(parry.Stopped(HitOutcome.Blocked, true, 2f), Is.False, "a plain block is paid for");
            Assert.That(parry.CanRiposte(2.4f), Is.True);
            Assert.That(parry.CanRiposte(2.6f), Is.False);
            Assert.That(parry.Attack(AttackType.Slash, true, 2.3f), Is.True);
            Assert.That(parry.Warded(2.7f), Is.True);
            Assert.That(parry.Warded(2.9f), Is.False);
            Assert.That(parry.Attack(AttackType.Slash, false, 2.4f), Is.False, "one riposte for each block");
            Assert.That(parry.Stopped(HitOutcome.Blocked, false, 2.5f), Is.True, "a second attacker is held off for free");
        }

        [Test]
        public void ACounterHasAWindowAndAMistakeIsForgivenAtTheLastMoment()
        {
            var parry = new Parry();
            parry.Attack(AttackType.Overhead, false, 1f);
            Assert.That(parry.Countering(1f), Is.False, "only out of a block");
            parry.Attack(AttackType.Overhead, true, 2f);
            Assert.That(parry.Countering(2.3f), Is.True);
            Assert.That(parry.Countering(2.4f), Is.False);
            Assert.That(parry.StillUp(2.05f), Is.True);
            Assert.That(parry.StillUp(2.15f), Is.False);
            Assert.That(parry.Stopped(HitOutcome.Countered, false, 2.3f), Is.True, "costs nothing");
            Assert.That(parry.Warded(2.7f), Is.True);
        }

        // ---- the blades of others
        [Test]
        public void AnEnemyBladeLandsWhenItGetsThereAndNotAfterwards()
        {
            float First(AttackType type, Vector3 target)
            {
                for (int i = 0; i < 100; i++)
                    if (MeleeRules.Meets(type, i / 100f, (i + 1) / 100f, Reach, Vector3.zero, Vector3.forward, target)) return i / 100f;
                return -1f;
            }
            foreach (AttackType type in System.Enum.GetValues(typeof(AttackType)))
                Assert.That(First(type, InFront), Is.InRange(0.15f, 0.4f), type.ToString());
            Assert.That(First(AttackType.Slash, Quaternion.Euler(0f, 60f, 0f) * InFront), Is.LessThan(First(AttackType.Slash, Quaternion.Euler(0f, -60f, 0f) * InFront)));
            foreach (AttackType type in System.Enum.GetValues(typeof(AttackType)))
                Assert.That(MeleeRules.Meets(type, 0.62f, 0.7f, Reach, Vector3.zero, Vector3.forward, InFront), Is.False, type + ": the blade is down");
        }

        // ---- being struck
        [Test]
        public void ABodyBendsTheWayItWasStruck()
        {
            // The attacker stands to the south and looks north; the struck one faces him.
            Vector3 north = Vector3.forward, south = Vector3.back;
            Vector3 Swing(AttackType type) => MeleeRules.SwingDirection(type, north);
            Assert.That(Swing(AttackType.Slash).x, Is.EqualTo(-1f).Within(0.001f), "right to left, like the clip");
            Flinch.Read(north, Swing(AttackType.Slash), south, out var push, out float turn);
            Assert.That(push.x, Is.LessThan(-0.5f), "carried along with the blade");
            Assert.That(Mathf.Abs(turn), Is.EqualTo(1f).Within(0.01f));
            // The side that was hit, the south one, moves west with the blade.
            Assert.That((Quaternion.AngleAxis(turn * 10f, Vector3.up) * south).x, Is.LessThan(0f));
            Flinch.Read(north, Swing(AttackType.Overhead), south, out push, out turn);
            Assert.That(push, Is.EqualTo(south), "folds over");
            Assert.That(turn, Is.EqualTo(0f));
            Flinch.Read(north, Swing(AttackType.Thrust), south, out push, out turn);
            Assert.That(push.z, Is.EqualTo(1f).Within(0.001f), "pushed back");
            Assert.That(Flinch.Shape(Flinch.PeakSeconds), Is.EqualTo(1f).Within(0.001f));
            Assert.That(Flinch.Shape(0.4f), Is.LessThan(0.06f));
        }

        [Test]
        public void FoldedBody_LeavesItsArmsBehind()
        {
            var bones = new Transform[4];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject("bone").transform;
                if (i > 0) bones[i].SetParent(bones[i - 1], false);
            }
            Flinch.Bend(new[] { bones[0], bones[1], bones[2] }, new[] { bones[3], null }, Vector3.right, 20f, 0f);
            float back = Vector3.Angle(Vector3.up, bones[2].up), arm = Vector3.Angle(Vector3.up, bones[3].up);
            Object.DestroyImmediate(bones[0].gameObject);
            Assert.That(back, Is.EqualTo(20f).Within(0.1f), "the back takes the whole fold");
            Assert.That(arm, Is.LessThan(5f), "arms carried along are driven into the hips");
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
                DamageInfo Hit(DamageKind kind) => new DamageInfo(1, Team.Enemy, kind, Vector3.zero, Vector3.forward, 0f, false);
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
                "Block_1H", "Block_2H", "BlockHit_1H", "BlockHit_2H", "Duck_1H", "Duck_2H", "Raise", "Aim", "Shoot", "Bow" }.ToList();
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
