using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class AimResolver : MonoBehaviour
    {
        [SerializeField] private Transform origin;
        [SerializeField] private LayerMask obstructionMask = ~0;
        [SerializeField] private float aimYawOffset;
        [SerializeField] private Vector2 gaze;
        private IAimTarget candidate;
        private float candidateSince, outsideSince;

        public IAimTarget LockedTarget { get; private set; }
        public IAimTarget Candidate => candidate;
        public Vector3 AimDirection
        {
            get
            {
                float yaw = transform.eulerAngles.y + aimYawOffset + 20f * Mathf.Clamp(gaze.x, -1f, 1f);
                return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            }
        }

        public void Configure(Transform aimOrigin, LayerMask lineOfSightMask)
        {
            origin = aimOrigin;
            obstructionMask = lineOfSightMask;
        }

        public void SetAim(float yawOffsetDegrees, Vector2 gazeInput)
        {
            aimYawOffset = yawOffsetDegrees;
            gaze = Vector2.ClampMagnitude(gazeInput, 1f);
        }

        public IAimTarget Resolve(float range)
        {
            Vector3 from = origin != null ? origin.position : transform.position;
            Vector3 forward = AimDirection;
            IAimTarget best = null;
            float bestScore = float.MaxValue;
            IReadOnlyList<IAimTarget> all = AimTargets.All;
            for (int i = 0; i < all.Count; i++)
            {
                var target = all[i];
                if (!target.IsAlive || target.AimPoint == null) continue;
                Vector3 delta = target.AimPoint.position - from;
                float distance = delta.magnitude;
                if (distance > range || distance < 0.001f) continue;
                Vector3 horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
                float angle = Vector3.Angle(forward, horizontal);
                if (angle > 30f || !HasLineOfSight(from, target.AimPoint.position, target)) continue;
                float score = angle / 30f + 0.5f * distance / Mathf.Max(0.01f, range);
                if (score < bestScore)
                {
                    best = target;
                    bestScore = score;
                }
            }

            if (LockedTarget != null)
            {
                bool valid = LockedTarget.IsAlive && LockedTarget.AimPoint != null;
                if (valid)
                {
                    Vector3 delta = LockedTarget.AimPoint.position - from;
                    float angle = Vector3.Angle(forward, Vector3.ProjectOnPlane(delta, Vector3.up));
                    if (delta.magnitude > range * 1.2f)
                        valid = false;
                    else if (angle > 30f)
                    {
                        if (outsideSince <= 0f) outsideSince = Time.time;
                        if (Time.time - outsideSince >= 1f) valid = false;
                    }
                    else outsideSince = 0f;
                }
                if (!valid) ClearLock();
                else return LockedTarget;
            }

            if (best != candidate)
            {
                candidate = best;
                candidateSince = Time.time;
            }
            if (best != null && Time.time - candidateSince >= 0.5f)
            {
                LockedTarget = best;
                outsideSince = 0f;
            }
            return best;
        }

        public Vector3 DirectionTo(float range, out IAimTarget target)
        {
            target = Resolve(range);
            return target != null && target.AimPoint != null
                ? (target.AimPoint.position - (origin != null ? origin.position : transform.position)).normalized
                : AimDirection;
        }

        public void ClearLock()
        {
            LockedTarget = null;
            outsideSince = 0f;
        }

        private bool HasLineOfSight(Vector3 from, Vector3 to, IAimTarget target)
        {
            Vector3 delta = to - from;
            if (!Physics.Raycast(from, delta.normalized, out RaycastHit hit, delta.magnitude, obstructionMask,
                    QueryTriggerInteraction.Ignore))
                return true;
            return target is Component component
                && hit.collider.GetComponentInParent(component.GetType()) == component;
        }
    }
}
