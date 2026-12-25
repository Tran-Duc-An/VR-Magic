using System.Reflection;
using LHAN.Player;
using NUnit.Framework;
using UnityEngine;

namespace LHAN.Tests
{
    public sealed class ThirdPersonCameraRigTests
    {
        private GameObject targetObject;
        private GameObject cameraObject;

        /// <summary>The mouse's tilt outlives a play session in the editor.</summary>
        [SetUp]
        public void SetUp() => LHAN.Core.MouseLook.Level();

        [TearDown]
        public void TearDown()
        {
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
            if (targetObject != null) Object.DestroyImmediate(targetObject);
        }

        [Test]
        public void FirstTickUsesConfiguredFollowOffsetAndClipPlanes()
        {
            ThirdPersonCameraRig rig = CreateRig();
            targetObject.transform.position = new Vector3(2f, 0.5f, -3f);
            targetObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            rig.Tick(1f / 60f);

            Vector3 expected = ThirdPersonCameraRig.CalculateDesiredPosition(
                targetObject.transform.position, 90f, ThirdPersonCameraRig.BasePitch,
                ThirdPersonCameraRig.NormalDistance, ThirdPersonCameraRig.ShoulderOffset);
            Assert.That(Vector3.Distance(rig.transform.position, expected), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(rig.transform.rotation, Quaternion.Euler(ThirdPersonCameraRig.BasePitch, 90f, 0f)),
                Is.LessThan(0.001f));
            Assert.That(rig.AttachedCamera.nearClipPlane, Is.EqualTo(0.1f));
            Assert.That(rig.AttachedCamera.farClipPlane, Is.EqualTo(ThirdPersonCameraRig.FarClip));
            Assert.That(rig.AttachedCamera.fieldOfView, Is.EqualTo(ThirdPersonCameraRig.BaseFov));
        }

        [Test]
        public void SprintFovWidensAndReturnsOverThreeTenths()
        {
            ThirdPersonCameraRig rig = CreateRig(withPlayer: true);
            rig.Tick(1f / 60f);
            SetPlayerState(PlayerState.Sprinting);

            rig.Tick(0.15f);
            Assert.That(rig.AttachedCamera.fieldOfView, Is.EqualTo((ThirdPersonCameraRig.BaseFov + ThirdPersonCameraRig.SprintFov) * 0.5f).Within(0.01f));
            rig.Tick(0.15f);
            Assert.That(rig.AttachedCamera.fieldOfView, Is.EqualTo(ThirdPersonCameraRig.SprintFov).Within(0.01f));

            SetPlayerState(PlayerState.Idle);
            rig.Tick(0.3f);
            Assert.That(rig.AttachedCamera.fieldOfView, Is.EqualTo(ThirdPersonCameraRig.BaseFov).Within(0.01f));
        }

        [Test]
        public void SphereCastShortensCameraAndClearingObstacleRecoversAtFourMetresPerSecond()
        {
            ThirdPersonCameraRig rig = CreateRig();
            rig.CollisionMask = 1 << 0;
            Vector3 pivot = targetObject.transform.position + Vector3.up * ThirdPersonCameraRig.FollowHeight;
            Vector3 direction = (ThirdPersonCameraRig.CalculateDesiredPosition(Vector3.zero, 0f, ThirdPersonCameraRig.BasePitch,
                ThirdPersonCameraRig.NormalDistance, ThirdPersonCameraRig.ShoulderOffset) - Vector3.up * ThirdPersonCameraRig.FollowHeight).normalized;
            var wall = new GameObject("Test Wall");
            var collider = wall.AddComponent<BoxCollider>();
            wall.transform.position = pivot + direction * 3.5f;
            collider.size = new Vector3(4f, 4f, 0.5f);
            Physics.SyncTransforms();

            rig.Tick(1f / 60f);

            float obstructedDistance = rig.CurrentOrbitDistance;
            Assert.That(obstructedDistance, Is.GreaterThanOrEqualTo(ThirdPersonCameraRig.MinimumDistance));
            Assert.That(obstructedDistance, Is.LessThan(ThirdPersonCameraRig.NormalDistance));
            Assert.That(Vector3.Distance(rig.transform.position, pivot),
                Is.LessThan(ThirdPersonCameraRig.NormalDistance + 0.1f));

            Object.DestroyImmediate(wall);
            rig.Tick(0.25f);
            Assert.That(rig.CurrentOrbitDistance,
                Is.EqualTo(obstructedDistance + ThirdPersonCameraRig.CollisionRecoverySpeed * 0.25f).Within(0.02f));
        }

        private ThirdPersonCameraRig CreateRig(bool withPlayer = false)
        {
            targetObject = new GameObject("Camera Target");
            if (withPlayer)
                targetObject.AddComponent<PlayerController>();
            cameraObject = new GameObject("Test Camera");
            cameraObject.AddComponent<Camera>();
            ThirdPersonCameraRig rig = cameraObject.AddComponent<ThirdPersonCameraRig>();
            rig.Target = targetObject.transform;
            return rig;
        }

        private void SetPlayerState(PlayerState state)
        {
            PropertyInfo stateProperty = typeof(PlayerController).GetProperty(nameof(PlayerController.State));
            stateProperty.GetSetMethod(true).Invoke(targetObject.GetComponent<PlayerController>(), new object[] { state });
        }
    }
}
