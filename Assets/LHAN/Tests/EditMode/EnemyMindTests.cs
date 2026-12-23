using System;
using System.Collections.Generic;
using System.Linq;
using LHAN.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    /// <summary>GDD §2.23, one test per promise. Everything is seeded, so a failure repeats.</summary>
    public sealed class EnemyMindTests
    {
        private const float Step = 0.05f;

        private static MeleeAttack Blow(AttackType type, float windup = 0.7f, bool heavy = false)
            => new MeleeAttack { type = type, windup = windup, heavy = heavy, strike = 0.28f, recovery = 0.8f, reach = 1.8f, damage = 1, weight = 1f };

        private static EnemyTraits Soldier(bool block = false, bool elite = false, float feint = 0f) => new EnemyTraits
        {
            sight = 16f, hearing = 1f, walkSpeed = 1.4f, runSpeed = 3f, canBlock = block, elite = elite, feintChance = feint,
            attacks = new[] { Blow(AttackType.Slash), Blow(AttackType.Overhead, 0.8f), Blow(AttackType.Thrust, 0.65f), Blow(AttackType.Sweep, 1.0f, true) }
        };

        private static MindSenses At(float now, Vector3 player, bool turn = false) => new MindSenses
        {
            Now = now, Self = Vector3.zero, Forward = Vector3.forward, Player = player, PlayerForward = Vector3.back,
            LineOfSight = true, Health = 1f, Allies = 1, StartingAllies = 1, HasTurn = turn
        };

        /// <summary>A mind that has seen the player for two seconds, five metres ahead.</summary>
        private static EnemyMind Awake(EnemyTraits traits, int seed, PlayerHabits habits, out float now)
        {
            var mind = new EnemyMind(traits, seed, habits);
            for (now = 0f; now < 2f; now += Step) mind.Think(At(now, new Vector3(0f, 0f, 5f)));
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Fight));
            return mind;
        }

        [Test]
        public void ReactsLikeAHumanNotInstantly()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var mind = new EnemyMind(Soldier(), seed, null);
                Assert.That(mind.Reaction, Is.InRange(0.25f, 0.40f));
                float now = 0f;
                while (mind.Mode != MindMode.Fight && now < 1f) { mind.Think(At(now, new Vector3(0f, 0f, 5f))); now += 0.01f; }
                Assert.That(now, Is.InRange(0.25f, 0.45f), "seed " + seed);
            }
        }

        [Test]
        public void SeesOnlyWhatIsInFrontAndHearsTheRest()
        {
            var mind = new EnemyMind(Soldier(), 1, null);
            var behind = new Vector3(0f, 0f, -8f);
            for (float t = 0f; t < 1f; t += Step) mind.Think(At(t, behind));
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Unaware), "nobody has eyes in the back of the head");
            mind.HearNoise(behind, 9f, Vector3.zero, 1f);
            mind.Think(At(1f + mind.Reaction * 0.5f, behind));
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Unaware), "not before the reaction delay");
            var order = mind.Think(At(1.5f, behind));
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Search));
            Assert.That(Vector3.Distance(order.Destination, behind), Is.LessThan(0.1f), "goes to the noise");
        }

        [Test]
        public void IgnoresNoiseOutOfEarshotAndPlayersBehindWalls()
        {
            var mind = new EnemyMind(Soldier(), 2, null);
            mind.HearNoise(new Vector3(0f, 0f, -12f), 9f, Vector3.zero, 0f);
            for (float t = 0f; t < 1f; t += Step)
            {
                var s = At(t, new Vector3(0f, 0f, 5f));
                s.LineOfSight = false;
                mind.Think(s);
            }
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Unaware));
        }

        [Test]
        public void RemembersTheLastPlaceAndSearchesThere()
        {
            var mind = Awake(Soldier(), 3, null, out float now);
            var last = new Vector3(0f, 0f, 5f);
            MindOrder order = default;
            for (float end = now + 1f; now < end; now += Step)
            {
                var s = At(now, new Vector3(9f, 0f, -9f)); // the player has moved on, unseen
                s.LineOfSight = false;
                order = mind.Think(s);
            }
            Assert.That(mind.Mode, Is.EqualTo(MindMode.Search));
            Assert.That(Vector3.Distance(mind.LastSeen, last), Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(order.Destination, last), Is.LessThan(0.01f), "looks where the player was, not where the player is");
        }

        [Test]
        public void ALockedRoomNeverStalls()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var mind = new EnemyMind(Soldier(), seed, null);
                var self = Vector3.zero;
                var forward = Vector3.back;
                var player = new Vector3(10f, 0f, 10f);
                float now = 0f;
                for (; now < 40f && mind.Mode != MindMode.Fight; now += Step)
                {
                    var s = At(now, player);
                    s.Self = self;
                    s.Forward = forward;
                    s.LineOfSight = Vector3.Distance(self, player) < 6f;
                    var order = mind.Think(s);
                    var delta = order.Destination - self;
                    if (delta.magnitude > 0.05f && order.Speed > 0f) { forward = delta.normalized; self += forward * order.Speed * Step; }
                }
                Assert.That(mind.Mode, Is.EqualTo(MindMode.Fight), "seed " + seed);
            }
        }

        [Test]
        public void WaitsForATurnAtWeaponDistanceAndCircles()
        {
            var mind = Awake(Soldier(), 4, null, out float now);
            var self = Vector3.zero;
            var player = new Vector3(0f, 0f, 5f);
            float turned = 0f, closest = 99f;
            for (float end = now + 12f; now < end; now += Step)
            {
                var s = At(now, player);
                s.Self = self;
                s.Forward = (player - self).normalized;
                var order = mind.Think(s);
                Assert.That(order.Act, Is.Not.EqualTo(MindAct.Attack), "no turn, no attack");
                var before = self - player;
                var delta = order.Destination - self;
                self += Vector3.ClampMagnitude(delta, order.Speed * Step);
                turned += Vector3.Angle(before, self - player);
                closest = Mathf.Min(closest, Vector3.Distance(self, player));
            }
            Assert.That(closest, Is.GreaterThan(1.8f), "keeps out of reach");
            Assert.That(turned, Is.GreaterThan(90f), "moves around the player");
        }

        [Test]
        public void AttacksWhenItsTurnComesAndInReach()
        {
            var mind = Awake(Soldier(), 5, null, out float now);
            bool attacked = false;
            for (float end = now + 3f; now < end && !attacked; now += Step)
                attacked = mind.Think(At(now, new Vector3(0f, 0f, 1.4f), turn: true)).Act == MindAct.Attack;
            Assert.That(attacked, Is.True);
        }

        [Test]
        public void AtMostTwoAttackAtOnce()
        {
            var director = new AttackDirector();
            Assert.That(director.Request(1, 0f), Is.True);
            Assert.That(director.Request(2, 0f), Is.True);
            Assert.That(director.Request(3, 0f), Is.False);
            Assert.That(director.Request(3, 0f, urgent: true), Is.False, "not even an urgent one");
            director.Release(1, 1f);
            Assert.That(director.Request(1, 1.1f), Is.False, "lets the others have a turn");
            Assert.That(director.Request(3, 1.1f), Is.True);
            Assert.That(director.Attacking, Is.EqualTo(2));
        }

        private static float Share(PlayerHabits habits, AttackType type)
        {
            var mind = new EnemyMind(Soldier(), 6, habits);
            int n = 0;
            for (int i = 0; i < 2000; i++) if (Soldier().attacks[mind.ChooseAttack()].type == type) n++;
            return n / 2000f;
        }

        [TestCase(PlayerAnswer.Duck, AttackType.Overhead, AttackType.Slash)]
        [TestCase(PlayerAnswer.SideStep, AttackType.Slash, AttackType.Overhead)]
        [TestCase(PlayerAnswer.StepBack, AttackType.Thrust, AttackType.Slash)]
        [TestCase(PlayerAnswer.Jump, AttackType.Overhead, AttackType.Sweep)]
        [TestCase(PlayerAnswer.Block, AttackType.Sweep, AttackType.Slash)] // the sweep is this soldier's heavy blow
        public void LearnsWhatThePlayerAlwaysDoes(PlayerAnswer habit, AttackType grows, AttackType shrinks)
        {
            var habits = new PlayerHabits();
            float growBefore = Share(habits, grows), shrinkBefore = Share(habits, shrinks);
            for (int i = 0; i < PlayerHabits.Memory; i++) habits.NoteAnswer(habit);
            Assert.That(Share(habits, grows), Is.GreaterThan(growBefore + 0.08f), grows + " grows");
            Assert.That(Share(habits, shrinks), Is.LessThan(shrinkBefore - 0.05f), shrinks + " shrinks");
            habits.Reset();
            Assert.That(Share(habits, grows), Is.EqualTo(growBefore).Within(0.001f), "a new run starts fresh");
        }

        private static float BlockRate(int repeats)
        {
            int blocks = 0;
            const int runs = 400;
            for (int seed = 0; seed < runs; seed++)
            {
                var habits = new PlayerHabits();
                for (int i = 0; i < repeats; i++) habits.NoteSwing(AttackType.Slash);
                var mind = Awake(Soldier(block: true), seed, habits, out float now);
                mind.SeePlayerWindup(now);
                Assert.That(mind.Think(At(now + mind.Reaction * 0.5f, new Vector3(0f, 0f, 2.4f))).Act, Is.Not.EqualTo(MindAct.Block), "reacts, does not predict");
                if (mind.Think(At(now + 0.42f, new Vector3(0f, 0f, 2.4f))).Act == MindAct.Block) blocks++;
            }
            return blocks / (float)runs;
        }

        [Test]
        public void BlocksMoreWhenTheSameSwingKeepsComing()
        {
            float first = BlockRate(1), fourth = BlockRate(4);
            Assert.That(first, Is.EqualTo(0.35f).Within(0.08f));
            Assert.That(fourth, Is.EqualTo(0.80f).Within(0.08f));
        }

        [Test]
        public void PunishesAMissWithItsQuickestBlow()
        {
            int punished = 0;
            const int runs = 300;
            for (int seed = 0; seed < runs; seed++)
            {
                var mind = Awake(Soldier(), seed, null, out float now);
                mind.NoteAttackFinished(now, 10f); // would otherwise rest for a long time
                mind.SeePlayerMiss(now);
                Assert.That(mind.Think(At(now + 0.1f, new Vector3(0f, 0f, 1.4f), turn: true)).Act, Is.Not.EqualTo(MindAct.Attack), "not before it could react");
                var order = mind.Think(At(now + 0.42f, new Vector3(0f, 0f, 1.4f), turn: true));
                if (order.Act != MindAct.Attack) continue;
                punished++;
                Assert.That(Soldier().attacks[order.Attack].type, Is.EqualTo(AttackType.Thrust), "the quickest one");
            }
            Assert.That(punished / (float)runs, Is.EqualTo(EnemyMind.PunishChance).Within(0.08f));
        }

        [Test]
        public void SometimesFeintsAndThenDoesSomethingElse()
        {
            int feints = 0;
            const int runs = 400;
            for (int seed = 0; seed < runs; seed++)
            {
                var mind = Awake(Soldier(feint: 0.25f), seed, null, out float now);
                MindOrder order = default;
                for (float end = now + 2f; now < end && order.Act != MindAct.Attack; now += Step) order = mind.Think(At(now, new Vector3(0f, 0f, 1.4f), turn: true));
                if (!order.Feint) continue;
                feints++;
                mind.NoteFeintFinished(order.Attack, now);
                var next = mind.Think(At(now + Step, new Vector3(0f, 0f, 1.2f), turn: true));
                Assert.That(next.Act, Is.EqualTo(MindAct.Attack));
                Assert.That(next.Attack, Is.Not.EqualTo(order.Attack));
                Assert.That(next.Feint, Is.False, "never two feints in a row");
            }
            Assert.That(feints / (float)runs, Is.EqualTo(0.25f).Within(0.07f));
        }

        [Test]
        public void SoldiersBackOffWhenHurtOrAloneButElitesDoNot()
        {
            foreach (bool elite in new[] { false, true })
            {
                var hurt = Awake(Soldier(elite: elite), 7, null, out float now);
                var s = At(now, new Vector3(0f, 0f, 2.5f));
                s.Health = 0.2f;
                var order = hurt.Think(s);
                Assert.That(hurt.Mode == MindMode.BackOff, Is.EqualTo(!elite), "hurt, elite " + elite);
                if (!elite) Assert.That(order.Destination.z, Is.LessThan(0f), "away from the player");

                var alone = Awake(Soldier(elite: elite), 8, null, out now);
                s = At(now, new Vector3(0f, 0f, 2.5f));
                s.StartingAllies = 4;
                alone.Think(s);
                Assert.That(alone.Mode == MindMode.BackOff, Is.EqualTo(!elite), "alone, elite " + elite);
                if (elite) continue;
                s.Now = now + 3.5f;
                alone.Think(s);
                Assert.That(alone.Mode, Is.EqualTo(MindMode.Fight), "comes back");
            }
        }

        [Test]
        public void ArchersKeepTheirDistance()
        {
            var traits = new EnemyTraits { sight = 16f, hearing = 1f, walkSpeed = 1.5f, runSpeed = 2.8f, ranged = true, preferredMin = 7f, preferredMax = 11f, attacks = new MeleeAttack[0] };
            var mind = Awake(traits, 9, null, out float now);
            var order = mind.Think(At(now, new Vector3(0f, 0f, 3f)));
            Assert.That(order.Destination.z, Is.LessThan(-1f), "steps away when crowded");
            Assert.That(order.Speed, Is.EqualTo(2.8f), "and hurries");
        }

        [Test]
        public void TheSameSeedThinksTheSameThoughts()
        {
            List<string> Trace(int seed)
            {
                var mind = new EnemyMind(Soldier(true, false, 0.2f), seed, new PlayerHabits());
                var log = new List<string>();
                for (float t = 0f; t < 8f; t += Step)
                {
                    var o = mind.Think(At(t, new Vector3(0f, 0f, 2f), turn: true));
                    log.Add($"{o.Act}{o.Attack}{o.Feint}{o.Destination:0.000}");
                }
                return log;
            }
            Assert.That(Trace(42), Is.EqualTo(Trace(42)));
            Assert.That(Trace(42), Is.Not.EqualTo(Trace(43)));
        }
    }
}
