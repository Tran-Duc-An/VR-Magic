using UnityEngine;
using UnityEngine.Rendering;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Poses the knight's right arm and hand from the tracked hand (HandTrackingHub):
    /// the arm turns with the palm direction, the wrist turns with the palm rotation and every
    /// finger bends to the tracked curl - so the knight repeats your hand gesture.
    /// No tracked hand: the arm rests at the side with a soft fist.
    /// </summary>
    public class CrankKnightHandRig : MonoBehaviour
    {
        [SerializeField] private HandTrackingHub hub;
        [Tooltip("0 = arm stays at the side, 1 = arm points where the fingers point.")]
        [Range(0f, 1f)][SerializeField] private float aimFollow = 1f;
        [Tooltip("Largest wrist turn away from the forearm, in degrees.")]
        [SerializeField] private float maxWristDegrees = 150f;
        [SerializeField] private float followSharpness = 16f;
        [Tooltip("How much the elbow bends as the arm comes up (0 = straight arm).")]
        [SerializeField] private float forearmBend = 0.35f;
        [Tooltip("Arm raise limits: lowest and highest finger pitch (degrees, negative = pointing down).")]
        [SerializeField] private float minArmPitch = -80f;
        [SerializeField] private float maxArmPitch = 80f;
        [Tooltip("Arm left/right limits (degrees).")]
        [SerializeField] private float maxArmYaw = 105f;

        private static readonly float[] SegmentLength = { 0.054f, 0.037f, 0.029f };
        private static readonly float[] JointCurlDeg = { 75f, 95f, 65f };
        private static readonly Vector3 RestWrist = new Vector3(90f, 0f, 0f);

        private Transform arm, forearm, hand;
        private CrankKnightPlayer player;
        private Transform visualRoot;
        private HandVisualizer firstPersonHands;
        private Transform[][] joints;
        private readonly float[] curl = { 0.25f, 0.25f, 0.25f, 0.25f, 0.25f };

        /// <summary>The knight's right hand (finger origin, +Z along the fingers, +Y out of the back of the hand).</summary>
        public Transform HandTransform => hand;

        public void BindHub(HandTrackingHub trackingHub) => hub = trackingHub;
        public void BindPlayer(CrankKnightPlayer owner) => player = owner;
        public void BindFirstPersonHands(HandVisualizer visualizer) => firstPersonHands = visualizer;

        /// <summary>Builds the right arm, wrist and four-jointed fingers under the knight visual.</summary>
        public void Build(Material armor, Material accent)
        {
            armor = armor != null ? armor : Fallback;
            accent = accent != null ? accent : armor;

            arm = new GameObject("Arm R").transform;
            arm.SetParent(transform, false);
            arm.localPosition = new Vector3(0.42f, 1.50f, 0f);
            visualRoot = transform;

            Part(arm, PrimitiveType.Capsule, "UpperArm", new Vector3(0f, -0.17f, 0f), new Vector3(0.13f, 0.17f, 0.13f), armor);

            forearm = new GameObject("Forearm R").transform;
            forearm.SetParent(arm, false);
            forearm.localPosition = new Vector3(0f, -0.34f, 0f);
            Part(forearm, PrimitiveType.Sphere, "Elbow", Vector3.zero, new Vector3(0.15f, 0.14f, 0.15f), accent);
            Part(forearm, PrimitiveType.Capsule, "Forearm", new Vector3(0f, -0.14f, 0f), new Vector3(0.115f, 0.14f, 0.115f), armor);

            hand = new GameObject("Hand R").transform;
            hand.SetParent(forearm, false);
            hand.localPosition = new Vector3(0f, -0.30f, 0f);
            hand.localRotation = Quaternion.Euler(RestWrist);
            BuildHand(accent);
        }

        private void BuildHand(Material mat)
        {
            // Fingers point along +Z, the back of the hand faces +Y (same as HandVisualizer).
            Part(hand, PrimitiveType.Sphere, "Palm", new Vector3(0f, 0f, 0.045f), new Vector3(0.095f, 0.03f, 0.105f), mat);

            Vector3[] bases =
            {
                new Vector3(-0.062f, -0.005f, -0.020f), // thumb
                new Vector3(-0.042f, 0f, 0.070f),
                new Vector3(-0.014f, 0f, 0.074f),
                new Vector3(0.014f, 0f, 0.070f),
                new Vector3(0.040f, 0f, 0.062f),
            };

            joints = new Transform[5][];
            for (int f = 0; f < 5; f++)
            {
                joints[f] = new Transform[3];
                Transform parent = hand;
                Vector3 local = bases[f];
                float lengthScale = f == 4 ? 0.8f : (f == 0 ? 0.9f : 1f);
                for (int j = 0; j < 3; j++)
                {
                    var joint = new GameObject($"F{f}J{j}").transform;
                    joint.SetParent(parent, false);
                    joint.localPosition = local;
                    if (f == 0 && j == 0) joint.localRotation = Quaternion.Euler(0f, -45f, 0f);
                    float len = SegmentLength[j] * lengthScale;
                    Part(joint, PrimitiveType.Capsule, "Segment", new Vector3(0f, 0f, len * 0.5f),
                        new Vector3(0.026f, (len + 0.026f) * 0.5f, 0.024f), mat, rotX: 90f);
                    joints[f][j] = joint;
                    parent = joint;
                    local = new Vector3(0f, 0f, len);
                }
            }
        }

        private static Material fallback;
        private static Material Fallback
        {
            get
            {
                if (fallback == null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit");
                    fallback = new Material(sh != null ? sh : Shader.Find("Standard"));
                }
                return fallback;
            }
        }

        private Transform Part(Transform parent, PrimitiveType type, string name, Vector3 localPos,
            Vector3 localScale, Material mat, float rotX = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.Euler(rotX, 0f, 0f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (arm == null) return;
            bool firstPerson = player != null && player.FirstPerson;
            // Bring the modeled hand into the lower-right of the first-person view.
            // The default third-person shoulder sits behind the eye camera and is fully occluded.
            arm.localPosition = firstPerson ? new Vector3(0.38f, 2.10f, 1.10f) : new Vector3(0.42f, 1.50f, 0f);
            arm.localScale = firstPerson ? Vector3.one * 0.75f : Vector3.one;
            SetBodyVisible(!firstPerson);
            SetArmVisible(!firstPerson);
            if (firstPersonHands != null && firstPersonHands.gameObject.activeSelf != firstPerson)
                firstPersonHands.gameObject.SetActive(firstPerson);
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
            var sample = hub != null ? hub.GetDisplay(HandSide.Right) : HandSample.Untracked("none");
            bool tracked = sample.Tracked;

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            float a = 1f - Mathf.Exp(-followSharpness * dt);

            // Arm aim in the knight's own frame, clamped so the arm never folds through the body.
            Vector3 aim = Vector3.down;
            if (tracked)
            {
                Vector3 worldAim = Vector3.Slerp(transform.rotation * Vector3.down, sample.FingerDirection, aimFollow);
                Vector3 local = transform.InverseTransformDirection(worldAim);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxArmYaw, maxArmYaw);
                float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, minArmPitch, maxArmPitch);
                aim = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
            }
            arm.localRotation = Quaternion.Slerp(arm.localRotation,
                Quaternion.FromToRotation(Vector3.down, aim), a);

            // Elbow bends a little as the arm comes forward.
            float open = Vector3.Angle(Vector3.down, aim);
            forearm.localRotation = Quaternion.Slerp(forearm.localRotation,
                Quaternion.Euler(open * forearmBend, 0f, 0f), a);

            // Wrist: the tracked palm rotation in the knight's frame, limited to maxWristDegrees from the rest pose.
            Quaternion rest = Quaternion.Euler(RestWrist);
            Quaternion target = rest;
            if (tracked)
            {
                Quaternion raw = Quaternion.Inverse(forearm.rotation) * sample.PalmRotation;
                target = Quaternion.RotateTowards(rest, raw, maxWristDegrees);
            }
            hand.localRotation = Quaternion.Slerp(hand.localRotation, target, a);

            // Fingers follow the tracked curl (soft fist when the hand is not tracked).
            if (joints == null) return;
            for (int f = 0; f < 5; f++)
            {
                curl[f] = Mathf.MoveTowards(curl[f], tracked ? sample.GetCurl(f) : 0.25f, 6f * dt);
                float c = curl[f];
                for (int j = 0; j < 3; j++)
                {
                    if (f == 0)
                    {
                        Quaternion baseRot = j == 0 ? Quaternion.Euler(0f, -45f, 0f) : Quaternion.identity;
                        joints[f][j].localRotation = baseRot * Quaternion.Euler(c * 35f, c * 40f, 0f);
                    }
                    else
                    {
                        joints[f][j].localRotation = Quaternion.Euler(c * JointCurlDeg[j], 0f, 0f);
                    }
                }
            }
        }

        private void SetBodyVisible(bool visible)
        {
            if (visualRoot == null) return;
            foreach (var r in visualRoot.GetComponentsInChildren<Renderer>())
                if (r.transform != arm && !r.transform.IsChildOf(arm)) r.enabled = visible;
        }

        private void SetArmVisible(bool visible)
        {
            if (arm == null) return;
            foreach (var r in arm.GetComponentsInChildren<Renderer>()) r.enabled = visible;
        }
    }
}
