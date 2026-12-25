using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Draws both hands from HandSample data (palm pose + curls) with simple primitives.
    /// Source-agnostic: shows exactly what the recognizer sees, whether it came from the
    /// simulator, XR Hands or (later) the phone camera. Hidden while a hand is untracked.
    /// </summary>
    public class HandVisualizer : MonoBehaviour
    {
        [SerializeField] private HandTrackingHub hub;
        [SerializeField] private GestureEngine engine;
        [SerializeField] private Color skin = new Color(0.55f, 0.6f, 0.68f);

        private static readonly float[] SegmentLength = { 0.042f, 0.026f, 0.021f };
        private static readonly float[] JointCurlDeg = { 75f, 95f, 65f };

        private class HandRig
        {
            public Transform Root;
            public Transform[][] Joints; // [finger][segment]
            public Renderer[] Renderers;
        }

        private readonly HandRig[] rigs = new HandRig[2];
        private Material material;
        private MaterialPropertyBlock mpb;

        private void Awake()
        {
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
            if (engine == null) engine = FindAnyObjectByType<GestureEngine>();
            material = VfxKit.MakeLit(skin, Color.black, 0.3f);
            mpb = new MaterialPropertyBlock();
            rigs[0] = Build(HandSide.Left);
            rigs[1] = Build(HandSide.Right);
        }

        private HandRig Build(HandSide side)
        {
            float s = side == HandSide.Right ? 1f : -1f; // thumb side is -X for the right hand
            var rig = new HandRig { Root = new GameObject("Hand " + side).transform, Joints = new Transform[5][] };
            rig.Root.SetParent(transform, false);

            // Palm slab: centered slightly toward the fingers.
            Box(rig.Root, new Vector3(0f, 0f, 0.0f), new Vector3(0.082f, 0.024f, 0.09f));

            Vector3[] bases =
            {
                new Vector3(-0.038f * s, -0.006f, -0.015f), // thumb
                new Vector3(-0.028f * s, 0f, 0.045f),
                new Vector3(-0.009f * s, 0f, 0.048f),
                new Vector3(0.010f * s, 0f, 0.045f),
                new Vector3(0.028f * s, 0f, 0.040f),
            };

            for (int f = 0; f < 5; f++)
            {
                rig.Joints[f] = new Transform[3];
                Transform parent = rig.Root;
                Vector3 local = bases[f];
                float lengthScale = f == 4 ? 0.8f : (f == 0 ? 0.9f : 1f);
                for (int j = 0; j < 3; j++)
                {
                    var joint = new GameObject($"F{f}J{j}").transform;
                    joint.SetParent(parent, false);
                    joint.localPosition = local;
                    if (f == 0 && j == 0) joint.localRotation = Quaternion.Euler(0f, -45f * s, 0f);
                    float len = SegmentLength[j] * lengthScale;
                    Box(joint, new Vector3(0f, 0f, len * 0.5f), new Vector3(0.017f, 0.016f, len));
                    rig.Joints[f][j] = joint;
                    parent = joint;
                    local = new Vector3(0f, 0f, len);
                }
            }
            rig.Renderers = rig.Root.GetComponentsInChildren<Renderer>();
            return rig;
        }

        /// <summary>World positions of the five fingertips of a shown hand (thumb first).</summary>
        public bool TryFingertips(HandSide side, Vector3[] tips)
        {
            var rig = rigs[(int)side];
            if (rig == null || !rig.Root.gameObject.activeInHierarchy) return false;
            for (int f = 0; f < 5; f++)
            {
                float length = SegmentLength[2] * (f == 4 ? 0.8f : (f == 0 ? 0.9f : 1f));
                tips[f] = rig.Joints[f][2].TransformPoint(0f, 0f, length);
            }
            return true;
        }

        private void Box(Transform parent, Vector3 center, Vector3 size)
        {
            // Finger segments are capsules along local Z; the palm is a flattened sphere.
            bool segment = size.z > size.x * 1.5f;
            var go = GameObject.CreatePrimitive(segment ? PrimitiveType.Capsule : PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            if (segment)
            {
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // Capsule is 2 units tall along Y: overlap neighbours slightly so joints look round.
                go.transform.localScale = new Vector3(size.x, (size.z + size.x) * 0.5f, size.y);
            }
            else go.transform.localScale = new Vector3(size.x * 1.15f, size.y, size.z * 1.15f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void LateUpdate()
        {
            if (hub == null) return;
            for (int i = 0; i < 2; i++)
            {
                var side = (HandSide)i;
                var rig = rigs[i];
                var sample = hub.GetDisplay(side);
                rig.Root.gameObject.SetActive(sample.Tracked);
                if (!sample.Tracked) continue;

                rig.Root.SetPositionAndRotation(sample.PalmPosition, sample.PalmRotation);
                float s = side == HandSide.Right ? 1f : -1f;
                for (int f = 0; f < 5; f++)
                {
                    float c = sample.GetCurl(f);
                    for (int j = 0; j < 3; j++)
                    {
                        if (f == 0)
                        {
                            // Thumb folds across the palm.
                            Quaternion baseRot = j == 0 ? Quaternion.Euler(0f, -45f * s, 0f) : Quaternion.identity;
                            rig.Joints[f][j].localRotation = baseRot * Quaternion.Euler(c * 35f, c * 40f * s, 0f);
                        }
                        else
                        {
                            rig.Joints[f][j].localRotation = Quaternion.Euler(c * JointCurlDeg[j], 0f, 0f);
                        }
                    }
                }

                // Tint by the seal being charged.
                Color emission = Color.black;
                if (engine != null)
                {
                    var ch = engine.Get(side);
                    if (loadout == null) loadout = FindAnyObjectByType<HandLoadout>();
                    var el = loadout != null ? loadout.Get(side) : null;
                    if (el != null)
                    {
                        bool arming = ch.Pose != null &&
                                      (ch.State == HandGestureState.Charging || ch.State == HandGestureState.Charged);
                        // Faint idle tint shows which element the hand carries.
                        // Realistic: only a warm breath on the skin, so fingers and shading stay readable
                        // (the HDR glow color at full strength bleaches the hand once bloom hits it).
                        emission = VfxArt.Realistic
                            ? VfxKit.Ldr(el.glow) * (arming ? 0.01f + 0.035f * ch.ChargeProgress : 0.004f)
                            : el.glow * (arming ? 0.15f + 0.6f * ch.ChargeProgress : 0.04f);
                    }
                }
                foreach (var r in rig.Renderers)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", emission);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        private HandLoadout loadout;

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
