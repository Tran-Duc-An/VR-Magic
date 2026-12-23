using LHAN.Combat;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.Player
{
    /// <summary>
    /// GDD §5.6: the hero's arms follow the player's tracked arms. Bones are only rotated, never moved, so a human arm keeps
    /// its length. Keyboard hands and swings leave the arms to the animation.
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class ArmMirror : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        private const float FadeIn = 0.15f, FadeOut = 0.30f;
        private readonly OneEuroFilter rightFilter = new OneEuroFilter(1.2f, 0.02f, 1f), leftFilter = new OneEuroFilter(1.2f, 0.02f, 1f);
        private WeaponRunner weapon;
        private PlayerDefense defense;

        public float RightIkWeight { get; private set; }
        public float LeftIkWeight { get; private set; }

        public void Bind(Animator value, Transform model) => animator = value;

        private void Awake()
        {
            weapon = GetComponent<WeaponRunner>();
            defense = GetComponent<PlayerDefense>();
        }

        private void LateUpdate()
        {
            var hub = TrackingInputHub.Instance;
            if (hub == null || animator == null || !animator.isHuman) return;
            bool camera = !(hub.OwnerOf(TrackingChannels.Hands) is KeyboardMouseSource);
            bool free = camera && (weapon == null || weapon.Phase == WeaponRunner.SwingPhase.None) &&
                (defense == null || !defense.Blocking && !defense.Ducking && !defense.Staggered);
            RightIkWeight = Follow(hub, hub.Current.Right, rightFilter, RightIkWeight, free, 1f,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            LeftIkWeight = Follow(hub, hub.Current.Left, leftFilter, LeftIkWeight, free, -1f,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
        }

        private float Follow(TrackingInputHub hub, HandPoseFrame frame, OneEuroFilter filter, float weight, bool free, float side,
            HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone)
        {
            double now = TrackingInputHub.Now;
            bool tracked = free && frame.Valid && frame.Confidence >= 0.5f && now - frame.Timestamp <= 0.25;
            weight = Mathf.MoveTowards(weight, tracked ? 0.85f : 0f, Time.deltaTime / (tracked ? FadeIn : FadeOut));
            if (weight <= 0f || !tracked) return weight;
            Transform upper = animator.GetBoneTransform(upperBone), lower = animator.GetBoneTransform(lowerBone),
                hand = animator.GetBoneTransform(handBone);
            if (upper == null || lower == null || hand == null) return weight;

            var head = hub.Current.Head;
            Vector2 face = head.Valid && head.FaceSize.x > 0f ? head.FaceCenter : new Vector2(0.5f, 0.72f);
            float faceWidth = head.Valid && head.FaceSize.x > 0f ? head.FaceSize.x : 0.12f;
            float upperLength = Vector3.Distance(upper.position, lower.position), lowerLength = Vector3.Distance(lower.position, hand.position);
            float reach = upperLength + lowerLength;
            float x = Mathf.Clamp((frame.Points[0].x - face.x) / (2.2f * faceWidth), -1f, 1f);
            float y = Mathf.Clamp((frame.Points[0].y - face.y) / (2.2f * faceWidth), -1f, 1f);
            Vector3 target = upper.position + reach * (0.9f * x * transform.right + 0.9f * y * transform.up + 0.55f * transform.forward);
            target = filter.Filter(target, now);
            Vector3 pole = upper.position + reach * (side * 0.5f * transform.right - 0.6f * transform.up - 0.3f * transform.forward);
            Vector3 toTarget = Vector3.ClampMagnitude(target - upper.position, reach * 0.98f);
            float d = Mathf.Max(0.05f, toTarget.magnitude);
            float along = (upperLength * upperLength - lowerLength * lowerLength + d * d) / (2f * d);
            float out2 = Mathf.Max(0f, upperLength * upperLength - along * along);
            Vector3 axis = toTarget / d;
            Vector3 bend = Vector3.ProjectOnPlane(pole - upper.position, axis).normalized;
            Vector3 elbow = upper.position + axis * along + bend * Mathf.Sqrt(out2);
            Turn(upper, lower.position, elbow, weight);
            Turn(lower, hand.position, upper.position + toTarget, weight);
            return weight;
        }

        private static void Turn(Transform bone, Vector3 child, Vector3 wanted, float weight)
        {
            var turn = Quaternion.FromToRotation(child - bone.position, wanted - bone.position);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }
}
