using LHAN.Combat;
using LHAN.Core;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCameraRig : MonoBehaviour
    {
        public const float FollowHeight = 1.45f;
        public const float PositionSmoothTime = 0.08f;
        public const float YawSmoothTime = 0.18f;
        public const float PitchSmoothTime = 0.20f;
        public const float MouseSmoothTime = 0.03f;
        public const float NormalDistance = 4.4f;
        public const float BossDistance = 5.2f;
        public const float ShoulderOffset = 0.65f;
        public const float BasePitch = 16f;
        public const float BaseFov = 58f;
        public const float SprintFov = 64f;
        public const float FovTransitionTime = 0.3f;
        public const float CollisionRadius = 0.3f;
        public const float CollisionBuffer = 0.2f;
        public const float MinimumDistance = 1.4f;
        public const float CollisionRecoverySpeed = 4f;
        public const float NearClip = 0.1f;
        public const float FarClip = 260f;
        public const float ShakeFrequency = 25f;
        public const float ExplosionRadius = 6f;

        public readonly struct ShakePreset
        {
            public readonly float Amplitude;
            public readonly float Duration;

            public ShakePreset(float amplitude, float duration)
            {
                Amplitude = amplitude;
                Duration = duration;
            }
        }

        public static readonly ShakePreset PlayerHitShake = new ShakePreset(0.15f, 0.20f);
        public static readonly ShakePreset BossSlamShake = new ShakePreset(0.30f, 0.35f);
        public static readonly ShakePreset ExplosionShake = new ShakePreset(0.20f, 0.25f);

        [SerializeField] private Transform target;
        [SerializeField] private LayerMask collisionMask;
        [SerializeField] private bool bossRoom;
        [SerializeField] private float farClip = FarClip;

        private Camera attachedCamera;
        private PlayerController player;
        private Vector3 pivot;
        private Vector3 pivotVelocity;
        private float yaw;
        private float yawVelocity;
        private float pitch;
        private float pitchVelocity;
        private float orbitDistance;
        private float shakeElapsed;
        private float shakeTime;
        private float shakeAmplitude;
        private bool initialized;
        private bool cameraConfigured;
        private float fovStart;
        private float fovTarget = BaseFov;
        private float fovElapsed;
        private float noiseOffset;

        public Transform Target
        {
            get => target;
            set
            {
                target = value;
                player = target != null ? target.GetComponent<PlayerController>() : null;
                initialized = false;
            }
        }

        public Camera AttachedCamera => attachedCamera != null ? attachedCamera : GetComponent<Camera>();
        public LayerMask CollisionMask { get => collisionMask; set => collisionMask = value; }
        public bool BossRoom { get => bossRoom; set => bossRoom = value; }
        public float CurrentOrbitDistance => orbitDistance;

        private Vector3 glanceAt;
        private float glanceUntil = -1f;
        public bool Glancing => Time.time < glanceUntil;

        /// <summary>Looks at one big event for a moment, then back. Only the camera turns, never the player.</summary>
        public void Glance(Vector3 point, float seconds)
        {
            glanceAt = point;
            glanceUntil = Time.time + seconds;
        }

        private void Awake()
        {
            attachedCamera = GetComponent<Camera>();
            ConfigureCamera();
            if (target != null) player = target.GetComponent<PlayerController>();
        }

        private void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (target == null) return;
            if (attachedCamera == null) attachedCamera = GetComponent<Camera>();
            if (attachedCamera == null) return;
            ConfigureCamera();

            float dt = Mathf.Max(0f, deltaTime);
            if (RunManager.Instance != null && RunManager.Instance.State == RunState.Loadout)
            {
                // Fitting room: from the front, with the fighter in the free right half of the screen.
                transform.position = target.position + target.forward * 3.4f + Vector3.up * 1.25f + target.right * 0.95f;
                transform.rotation = Quaternion.LookRotation(-target.forward - Vector3.up * 0.06f, Vector3.up);
                attachedCamera.fieldOfView = 45f;
                FittingLight(true);
                initialized = false;
                return;
            }
            if (!initialized) attachedCamera.fieldOfView = BaseFov;
            FittingLight(false);
            Vector3 targetPivot = target.position + Vector3.up * FollowHeight;
            if (Glancing) targetPivot += Vector3.up * 1.7f; // over walls, gates and heads
            GetTrackingOffsets(out float gazeX, out float pitchRelative);

            float targetYaw = target.eulerAngles.y + 12f * gazeX;
            float targetPitch = BasePitch + Mathf.Clamp(pitchRelative, -15f, 15f) * 0.6f + MouseLook.Pitch;
            if (Glancing)
            {
                Vector3 to = glanceAt - targetPivot;
                targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                targetPitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg + 4f, -14f, 25f);
            }
            bool useBossDistance = bossRoom ||
                (RunManager.Instance != null &&
                 (RunManager.Instance.State == RunState.BossIntro || RunManager.Instance.State == RunState.BossFight));
            float distance = useBossDistance ? BossDistance : NormalDistance;
            Vector3 localOffset = new Vector3(ShoulderOffset, 0f, -distance);
            Vector3 desiredOffset = Quaternion.Euler(targetPitch, targetYaw, 0f) * localOffset;
            float desiredOrbitDistance = desiredOffset.magnitude;

            if (!initialized)
            {
                pivot = targetPivot;
                yaw = targetYaw;
                pitch = targetPitch;
                orbitDistance = desiredOrbitDistance;
                fovStart = attachedCamera.fieldOfView;
                initialized = true;
            }
            else
            {
                // Keep up during a dodge so a back dash does not throw the hero into the lens.
                bool mouse = MouseLook.Captured || MouseLook.TurnedLately; // a hand on the mouse expects no lag
                bool dodging = player != null && player.State == PlayerState.Dodging;
                pivot = Vector3.SmoothDamp(pivot, targetPivot, ref pivotVelocity,
                    dodging ? 0.03f : PositionSmoothTime, Mathf.Infinity, dt);
                // Swing slowly to and from a glance; otherwise a hand on the mouse expects no lag.
                yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity,
                    Time.time < glanceUntil + 0.6f ? 0.28f : mouse ? MouseSmoothTime : YawSmoothTime,
                    Mathf.Infinity, dt);
                pitch = Mathf.SmoothDampAngle(pitch, targetPitch, ref pitchVelocity, mouse ? MouseSmoothTime : PitchSmoothTime,
                    Mathf.Infinity, dt);
            }

            Vector3 cameraOffset = Quaternion.Euler(pitch, yaw, 0f) * localOffset;
            Vector3 direction = cameraOffset.normalized;
            float currentDesiredDistance = cameraOffset.magnitude;
            bool blocked = Physics.SphereCast(pivot, CollisionRadius, direction, out RaycastHit hit,
                currentDesiredDistance, collisionMask, QueryTriggerInteraction.Ignore);
            if (blocked)
            {
                float safeDistance = Mathf.Max(MinimumDistance, hit.distance - CollisionBuffer);
                orbitDistance = Mathf.Min(orbitDistance, safeDistance);
            }
            else
            {
                orbitDistance = Mathf.MoveTowards(orbitDistance, currentDesiredDistance,
                    CollisionRecoverySpeed * dt);
            }

            Vector3 cameraPosition = pivot + direction * orbitDistance;
            Vector3 shakeOffset = GetShakeOffset(dt);
            cameraPosition += shakeOffset;
            if (shakeOffset.sqrMagnitude > 0f &&
                Physics.SphereCast(pivot, CollisionRadius, (cameraPosition - pivot).normalized,
                    out RaycastHit shakeHit, Vector3.Distance(pivot, cameraPosition), collisionMask,
                    QueryTriggerInteraction.Ignore))
            {
                float safeDistance = Mathf.Max(MinimumDistance, shakeHit.distance - CollisionBuffer);
                cameraPosition = pivot + (cameraPosition - pivot).normalized * safeDistance;
            }

            transform.position = cameraPosition;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f) * Kick(dt);
            UpdateFov(dt);
        }

        private Light fittingLight;

        private void FittingLight(bool on)
        {
            if (fittingLight == null)
            {
                if (!on) return;
                fittingLight = new GameObject("FittingLight").AddComponent<Light>();
                fittingLight.transform.SetParent(transform, false);
                fittingLight.transform.localPosition = new Vector3(-1.2f, 0.9f, 0.4f);
                fittingLight.type = LightType.Point;
                fittingLight.color = new Color(1f, 0.93f, 0.82f);
                fittingLight.range = 9f;
                fittingLight.intensity = 14f;
            }
            if (fittingLight.enabled != on) fittingLight.enabled = on;
        }

        public void Shake(ShakePreset preset)
        {
            if (preset.Amplitude <= 0f || preset.Duration <= 0f) return;
            shakeAmplitude = preset.Amplitude;
            shakeTime = preset.Duration;
            shakeElapsed = 0f;
        }

        /// <summary>
        /// A short jolt the way the blade goes when it lands; back again when it is stopped. Only the picture moves: aim and
        /// steering never see it.
        /// </summary>
        public void KickSwing(AttackType type, bool heavy, bool stopped)
        {
            Vector3 way = type == AttackType.Overhead ? new Vector3(1.5f, 0f, 0.3f)
                : type == AttackType.Thrust ? new Vector3(-0.7f, 0f, 0f) : new Vector3(0.2f, -1.3f, 1.1f);
            kick = way * ((stopped ? -0.7f : 1f) * (heavy ? 1.5f : 1f));
            kickAge = 0f;
        }

        private Vector3 kick;
        private float kickAge = KickSeconds;
        public const float KickSeconds = 0.2f;

        private Quaternion Kick(float dt)
        {
            if (kickAge >= KickSeconds) return Quaternion.identity;
            kickAge += dt;
            float x = Mathf.Clamp01(kickAge / KickSeconds);
            // Quick in (a fifth of the time), slower out.
            return Quaternion.Euler(kick * (x < 0.2f ? x / 0.2f : Mathf.SmoothStep(1f, 0f, (x - 0.2f) / 0.8f)));
        }

        public void ShakePlayerHit() => Shake(PlayerHitShake);

        public void ShakeBossSlam() => Shake(BossSlamShake);

        public bool ShakeExplosion(Vector3 position)
        {
            if (target == null || Vector3.Distance(target.position, position) > ExplosionRadius) return false;
            Shake(ExplosionShake);
            return true;
        }

        public static Vector3 CalculateDesiredPosition(Vector3 playerPosition, float playerYaw,
            float cameraPitch, float distance, float shoulderOffset)
        {
            Vector3 pivotPosition = playerPosition + Vector3.up * FollowHeight;
            Vector3 localOffset = new Vector3(shoulderOffset, 0f, -distance);
            return pivotPosition + Quaternion.Euler(cameraPitch, playerYaw, 0f) * localOffset;
        }

        private void GetTrackingOffsets(out float gazeX, out float pitchRelative)
        {
            gazeX = 0f;
            pitchRelative = 0f;
            TrackingInputHub hub = TrackingInputHub.Instance;
            if (hub == null) return;

            TrackingSnapshot snapshot = hub.Current;
            double ageNow = TrackingInputHub.Now;
            if (snapshot.Eyes.Valid && IsFresh(snapshot.Eyes.Timestamp, ageNow))
                gazeX = Mathf.Clamp(hub.HeadGestures.GazeSmoothed.x, -1f, 1f);
            if (snapshot.Head.Valid && IsFresh(snapshot.Head.Timestamp, ageNow))
                pitchRelative = snapshot.Head.PitchDeg - hub.ActiveCalibration.Pitch0;
        }

        private void UpdateFov(float dt)
        {
            float nextTarget = player != null && player.State == PlayerState.Sprinting ? SprintFov : BaseFov;
            if (!Mathf.Approximately(nextTarget, fovTarget))
            {
                fovStart = attachedCamera.fieldOfView;
                fovTarget = nextTarget;
                fovElapsed = 0f;
            }

            if (Mathf.Approximately(attachedCamera.fieldOfView, fovTarget)) return;
            fovElapsed += dt;
            attachedCamera.fieldOfView = Mathf.Lerp(fovStart, fovTarget,
                Mathf.Clamp01(fovElapsed / FovTransitionTime));
        }

        private void ConfigureCamera()
        {
            if (attachedCamera == null || cameraConfigured) return;
            attachedCamera.nearClipPlane = NearClip;
            attachedCamera.farClipPlane = farClip;
            attachedCamera.fieldOfView = BaseFov;
            if (collisionMask.value == 0)
            {
                collisionMask = LayerMask.GetMask("Wall", "Cover", "LHAN_Wall", "LHAN_Cover");
                if (collisionMask.value == 0)
                    // The generated LHAN room currently has no dedicated wall layers.
                    collisionMask = ~0;
            }
            noiseOffset = (GetInstanceID() & 0x7fff) * 0.0137f;
            cameraConfigured = true;
        }

        private Vector3 GetShakeOffset(float dt)
        {
            if (shakeElapsed >= shakeTime || shakeAmplitude <= 0f) return Vector3.zero;
            shakeElapsed += dt;
            float remaining = Mathf.Clamp01(1f - shakeElapsed / shakeTime);
            float time = shakeElapsed * ShakeFrequency;
            float x = (Mathf.PerlinNoise(noiseOffset, time) * 2f - 1f) * shakeAmplitude * remaining;
            float y = (Mathf.PerlinNoise(noiseOffset + 17.31f, time) * 2f - 1f) * shakeAmplitude * remaining;
            return transform.right * x + transform.up * y;
        }

        private static bool IsFresh(double timestamp, double now)
        {
            double age = now - timestamp;
            return age >= -0.05 && age <= 0.5;
        }
    }
}
