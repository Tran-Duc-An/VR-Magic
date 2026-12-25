using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// Bends a body the way it was struck, on top of whatever it is playing: a slash twists the shoulders along with the blade, an
    /// overhead blow folds the body over, a thrust pushes it back. Bones only; stagger and interruption stay with the rules.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class Flinch : MonoBehaviour
    {
        public const float Tilt = 13f, Twist = 16f, PeakSeconds = 0.07f, Seconds = 0.5f;
        /// <summary>Most of the bend sits high in the back: at the waist it would open a gap between the coat and the belt.</summary>
        private static readonly float[] Share = { 0.1f, 0.35f, 0.55f };
        /// <summary>How much of the fold the arms stay behind. Carried along in full, the forearms would be driven into the hips.</summary>
        private const float ArmLag = 0.8f;
        private readonly Transform[] spine = new Transform[3], arms = new Transform[2];
        private Animator bound;
        private Vector3 axis;
        private float tilt, twist, age = Seconds;

        /// <param name="direction">From the attacker to this body.</param>
        /// <param name="swing">Where the blade was going; zero for arrows and blasts.</param>
        public void Hit(Animator animator, Vector3 direction, Vector3 swing, float strength)
        {
            if (animator == null || !animator.isHuman) return;
            if (bound != animator)
            {
                bound = animator;
                spine[0] = animator.GetBoneTransform(HumanBodyBones.Spine);
                spine[1] = animator.GetBoneTransform(HumanBodyBones.Chest);
                spine[2] = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                arms[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                arms[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
            Read(direction, swing, transform.forward, out Vector3 push, out float turn);
            axis = Vector3.Cross(Vector3.up, push);
            tilt = Tilt * strength;
            twist = Twist * turn * strength;
            age = 0f;
            enabled = true;
        }

        /// <summary>Where the upper body goes, and which way the shoulders turn (-1 to 1, right is positive).</summary>
        public static void Read(Vector3 direction, Vector3 swing, Vector3 facing, out Vector3 push, out float turn)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : -facing;
            var flat = new Vector3(swing.x, 0f, swing.z);
            push = swing.y < -0.5f ? facing : (direction * 0.6f + flat).normalized;
            // The blade meets the side turned to the attacker and drags it along.
            turn = Mathf.Clamp(Vector3.Dot(Vector3.Cross(-direction, flat), Vector3.up), -1f, 1f);
        }

        /// <summary>Snaps in and eases out. 1 at the peak.</summary>
        public static float Shape(float age) => age <= 0f || age >= Seconds ? 0f : age / PeakSeconds * Mathf.Exp(1f - age / PeakSeconds);

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return; // no new frame of animation: bending again would add up
            age += Time.deltaTime;
            if (age >= Seconds || bound == null) { enabled = false; return; }
            float shape = Shape(age);
            Bend(spine, arms, axis, tilt * shape, twist * shape);
        }

        /// <summary>Folds a back around an axis (degrees), turns its shoulders, and lets the arms lag behind the fold.</summary>
        public static void Bend(Transform[] spine, Transform[] arms, Vector3 axis, float tilt, float twist)
        {
            for (int i = 0; i < spine.Length; i++)
                if (spine[i] != null)
                    spine[i].rotation = Quaternion.AngleAxis(tilt * Share[i], axis) * Quaternion.AngleAxis(twist * Share[i], Vector3.up) * spine[i].rotation;
            foreach (var arm in arms)
                if (arm != null)
                    arm.rotation = Quaternion.AngleAxis(-tilt * ArmLag, axis) * arm.rotation;
        }
    }
}
