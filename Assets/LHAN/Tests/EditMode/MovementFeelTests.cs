using System.Linq;
using LHAN.Combat;
using LHAN.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class MovementFeelTests
    {
        private const float Dt = 1f / 60f;
        private GameObject body;

        [TearDown]
        public void TearDown()
        {
            if (body != null) Object.DestroyImmediate(body);
        }

        private Animator Knight()
        {
            var hero = AssetDatabase.LoadAssetAtPath<HeroDef>("Assets/LHAN/ScriptableObjects/Heroes/h_knight.asset");
            body = new GameObject("Player");
            var animator = Object.Instantiate(hero.modelPrefab, body.transform, false).GetComponentInChildren<Animator>();
            animator.Rebind();
            return animator;
        }

        private static float Seconds(Momentum m, Vector3 keys, bool run, System.Func<Vector3, bool> done)
        {
            for (int i = 1; i < 600; i++)
                if (done(m.Step(keys, run, Vector3.zero, PlayerController.RunSpeed, Dt))) return i * Dt;
            return 99f;
        }

        // ---- weight
        [Test]
        public void WalkingStartsAndStopsQuicklyButNotAtOnce()
        {
            var m = new Momentum();
            Assert.That(Seconds(m, Vector3.forward * PlayerController.WalkSpeed, false, v => v.z >= PlayerController.WalkSpeed * 0.95f), Is.InRange(0.12f, 0.25f));
            Assert.That(Seconds(m, Vector3.zero, false, v => v == Vector3.zero), Is.InRange(0.1f, 0.22f));
        }

        [Test]
        public void ARunBuildsUp()
        {
            var m = new Momentum();
            var run = Vector3.forward * PlayerController.RunSpeed;
            Assert.That(Seconds(m, run, true, v => v.z >= PlayerController.WalkSpeed), Is.LessThan(0.25f), "the first step answers at once");
            Assert.That(Seconds(m, run, true, v => v.z >= PlayerController.RunSpeed - 0.05f), Is.InRange(1f, 1.8f));
        }

        [Test]
        public void ARunnerSwingsWideInASharpTurn()
        {
            var m = new Momentum();
            for (int i = 0; i < 180; i++) m.Step(Vector3.forward * PlayerController.RunSpeed, true, Vector3.zero, PlayerController.RunSpeed, Dt);
            m.Step(Vector3.right * PlayerController.RunSpeed, true, Vector3.zero, PlayerController.RunSpeed, Dt);
            Assert.That(Vector3.Angle(m.Velocity, Vector3.forward), Is.LessThan(10f), "turning the body does not turn the run");
            float slowest = 9f;
            for (int i = 0; i < 60; i++) slowest = Mathf.Min(slowest, m.Step(Vector3.right * PlayerController.RunSpeed, true, Vector3.zero, PlayerController.RunSpeed, Dt).magnitude);
            Assert.That(slowest, Is.LessThan(PlayerController.WalkSpeed + 0.8f), "a sharp turn costs speed");
            Assert.That(Vector3.Angle(m.Velocity, Vector3.right), Is.LessThan(1f));
        }

        [Test]
        public void AWallStopsTheRunAndSlidingAlongItDoesNot()
        {
            var m = new Momentum();
            for (int i = 0; i < 120; i++) m.Step(Vector3.forward * 5f, true, Vector3.zero, PlayerController.RunSpeed, Dt);
            m.Blocked(Vector3.zero);
            Assert.That(m.Velocity.magnitude, Is.LessThan(0.01f));
            for (int i = 0; i < 120; i++) m.Step(new Vector3(2f, 0f, 2f), false, Vector3.zero, PlayerController.RunSpeed, Dt);
            m.Blocked(new Vector3(2f, 0f, 0f));
            Assert.That(m.Velocity.x, Is.EqualTo(2f).Within(0.01f));
            Assert.That(m.Velocity.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void ThePedalsAreNotSmoothedTwice()
        {
            var m = new Momentum();
            float pedals = 0f;
            for (int i = 0; i < 40; i++)
            {
                pedals = Mathf.MoveTowards(pedals, 6.5f, PlayerController.Accel * Dt);
                m.Step(Vector3.zero, false, Vector3.forward * pedals, 6.5f, Dt);
            }
            Assert.That(m.Velocity.z, Is.EqualTo(pedals).Within(0.01f));
        }

        // ---- legs
        [TestCase(0f, 0f)] [TestCase(45f, 45f)] [TestCase(-45f, -45f)] [TestCase(90f, 0f)] [TestCase(-90f, 0f)]
        [TestCase(135f, -45f)] [TestCase(-135f, 45f)] [TestCase(180f, 0f)]
        public void HipsTurnIntoDiagonalSteps(float way, float hips)
        {
            var v = new Vector2(Mathf.Sin(way * Mathf.Deg2Rad), Mathf.Cos(way * Mathf.Deg2Rad)) * 3f;
            Assert.That(Mathf.Repeat(Stride.HipTurn(v, false) + 1f, 180f) - 1f, Is.EqualTo(Mathf.Repeat(hips + 1f, 180f) - 1f).Within(0.01f));
        }

        [TestCase(0f, 1.4f)] [TestCase(0f, 3.2f)] [TestCase(0f, 5.3f)] [TestCase(2.48f, 0f)] [TestCase(-2.48f, 0f)] [TestCase(0f, -1.84f)]
        public void TheClipsWalkAtTheSpeedOfTheGround(float right, float forward)
        {
            var animator = Knight();
            var velocity = new Vector2(right, forward);
            var pace = Stride.For(velocity, true);
            animator.SetFloat("MoveX", pace.Blend.x);
            animator.SetFloat("MoveZ", pace.Blend.y);
            animator.SetFloat("MoveRate", pace.Rate);
            animator.Play("Guard_1H", 0, 0f);
            animator.Update(0f);
            float sum = 0f;
            int count = 0;
            foreach (var bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                var toe = animator.GetBoneTransform(bone);
                var at = Enumerable.Range(0, 480).Select(_ => { animator.Update(1f / 240f); return toe.position; }).ToArray();
                float low = at.Min(p => p.y);
                for (int i = 1; i < at.Length; i++)
                    if (at[i].y < low + 0.015f)
                    {
                        sum -= Vector2.Dot(new Vector2(at[i].x - at[i - 1].x, at[i].z - at[i - 1].z) * 240f, velocity.normalized);
                        count++;
                    }
            }
            Assert.That(sum / count * pace.Stretch, Is.EqualTo(velocity.magnitude).Within(velocity.magnitude * 0.2f));
            Assert.That(pace.Rate, Is.LessThanOrEqualTo(Stride.QuickestSideways));
        }

        [TestCase(60f)] [TestCase(180f)] [TestCase(500f)]
        public void TurningOnTheSpotTakesStepsWithOneFootDown(float degreesPerSecond)
        {
            var animator = Knight();
            var fighter = body.AddComponent<FighterAnimator>();
            fighter.Bind(animator);
            var legs = body.AddComponent<Footwork>();
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot), right = animator.GetBoneTransform(HumanBodyBones.RightFoot),
                chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            float yaw = 0f, chestStart = 0f, mostHips = 0f;
            Vector3 l = Vector3.zero, r = Vector3.zero;
            for (int i = 0; i < 200; i++)
            {
                if (i >= 30) yaw = Mathf.MoveTowards(yaw, 90f, degreesPerSecond * Dt);
                body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                animator.Update(Dt);
                legs.Move(Vector3.zero);
                legs.Tick(Dt);
                if (i == 29) chestStart = chest.eulerAngles.y;
                if (i > 30)
                {
                    float still = Mathf.Min((left.position - l).magnitude, (right.position - r).magnitude);
                    Assert.That(still, Is.LessThan(0.006f), "one foot stays down, frame " + i);
                    Assert.That(Mathf.Abs(Mathf.DeltaAngle(chest.eulerAngles.y - chestStart, yaw)), Is.LessThan(3f), "the chest turns at once");
                }
                mostHips = Mathf.Max(mostHips, Mathf.Abs(legs.HipYaw));
                l = left.position;
                r = right.position;
            }
            Assert.That(legs.Steps, Is.InRange(2, 5));
            Assert.That(mostHips, Is.InRange(5f, Footwork.StepAngle));
            Assert.That(Mathf.Abs(legs.HipYaw), Is.LessThan(4f), "square again at the end, within what a foot tolerates");
        }

        [Test]
        public void NothingAddsUpWhileTheGameIsPaused()
        {
            var animator = Knight();
            body.AddComponent<FighterAnimator>().Bind(animator);
            var legs = body.AddComponent<Footwork>();
            animator.Update(Dt);
            legs.Tick(Dt);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            for (int i = 0; i < 20; i++) legs.Tick(0f);
            Assert.That(animator.GetBoneTransform(HumanBodyBones.Hips).position, Is.EqualTo(hips));
        }
    }
}
