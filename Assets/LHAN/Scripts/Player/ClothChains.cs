using System;
using UnityEngine;

namespace LHAN.Player
{
    /// <summary>
    /// GDD §4.3: hanging clothes. A ring of short bone chains hangs from the waist (or a row of them from the shoulders for a
    /// cape). Every layer of the outfit is skinned to the same chains, so layers swing together and cannot cross. The chains
    /// fall, lag behind the body, and are kept outside the legs. Runs after the animator and the arm poses.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ClothChains : MonoBehaviour
    {
        [Serializable]
        public struct Limb { public Transform A, B; public float RadiusA, RadiusB; }

        /// <summary>Chains × (Segments + 1) nodes, chain by chain, top first. The last node of a chain is only an end point.</summary>
        public Transform[] Nodes = Array.Empty<Transform>();
        public int Segments;
        /// <summary>The last chain is next to the first: a skirt. Off for a cape.</summary>
        public bool Ring;
        public Transform Anchor;
        public Vector3[] Rest = Array.Empty<Vector3>();
        /// <summary>How far the innermost layer lies inside each node.</summary>
        public float[] Depth = Array.Empty<float>();
        public Limb[] Limbs = Array.Empty<Limb>();
        /// <summary>Per node and limb: the way out of that limb in the limb's own space.</summary>
        public Vector3[] RestSides = Array.Empty<Vector3>();
        [Range(0f, 1f)] public float Stiffness = 0.22f;

        private const float Step = 1f / 60f, Gravity = 9.81f, Drag = 0.06f, TeleportDistance = 1f, MaxLift = 0.45f;
        private const int Iterations = 3, MaxSteps = 4;
        private Vector3[] now, before;
        private Quaternion[] restRotation;
        private float[] across, down;
        private Vector3 lastAnchor;
        private float left;
        private Animator animator;

        public int Chains => Segments > 0 ? Nodes.Length / (Segments + 1) : 0;
        private int At(int chain, int node) => chain * (Segments + 1) + node;

        private void OnEnable()
        {
            if (Chains == 0 || Anchor == null) { enabled = false; return; }
            animator = GetComponentInParent<Animator>();
            Prepare();
            Settle();
        }

        private void Prepare()
        {
            int count = Nodes.Length;
            now = new Vector3[count];
            before = new Vector3[count];
            down = new float[count];
            across = new float[count];
            if (restRotation == null)
            {
                restRotation = new Quaternion[count];
                for (int i = 0; i < count; i++) restRotation[i] = Quaternion.Inverse(Anchor.rotation) * Nodes[i].rotation;
            }
            float scale = Anchor.lossyScale.x;
            for (int c = 0; c < Chains; c++)
                for (int n = 0; n <= Segments; n++)
                {
                    int i = At(c, n), beside = At((c + 1) % Chains, n);
                    if (n > 0) down[i] = Vector3.Distance(Rest[i], Rest[i - 1]) * scale;
                    across[i] = Ring || c + 1 < Chains ? Vector3.Distance(Rest[i], Rest[beside]) * scale : 0f;
                }
        }

        /// <summary>Lets the cloth come to rest on a frozen pose, for pictures and tests outside play mode.</summary>
        public void HangFor(int steps)
        {
            Prepare();
            Settle();
            for (int i = 0; i < steps; i++) Simulate();
            Pose();
        }

        /// <summary>Hangs still at once, for a spawn or a teleport.</summary>
        public void Settle()
        {
            for (int i = 0; i < now.Length; i++) now[i] = before[i] = Anchor.TransformPoint(Rest[i]);
            lastAnchor = Anchor.position;
            left = 0f;
        }

        private void LateUpdate()
        {
            bool unscaled = animator != null && animator.updateMode == AnimatorUpdateMode.UnscaledTime;
            float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            if ((Anchor.position - lastAnchor).sqrMagnitude > TeleportDistance * TeleportDistance) Settle();
            Vector3 from = lastAnchor, to = Anchor.position;
            lastAnchor = to;
            left = Mathf.Min(left + dt, Step * MaxSteps);
            int steps = Mathf.FloorToInt(left / Step);
            left -= steps * Step;
            for (int s = 1; s <= steps; s++) Simulate();
            if (steps == 0) for (int i = 0; i < now.Length; i++) { now[i] += to - from; before[i] += to - from; } // rides along between steps
            Solve();
            Pose();
        }

        private void Simulate()
        {
            for (int c = 0; c < Chains; c++)
                for (int n = 1; n <= Segments; n++)
                {
                    int i = At(c, n);
                    Vector3 moved = (now[i] - before[i]) * (1f - Drag);
                    before[i] = now[i];
                    now[i] += moved + Vector3.down * (Gravity * Step * Step);
                    // Cloth keeps some of its cut: firm at the waist, loose at the hem.
                    now[i] = Vector3.Lerp(now[i], Anchor.TransformPoint(Rest[i]), Stiffness * Mathf.Lerp(1.8f, 0.75f, (float)n / Segments));
                }
            Solve();
        }

        private void Solve()
        {
            for (int c = 0; c < Chains; c++) now[At(c, 0)] = Anchor.TransformPoint(Rest[At(c, 0)]);
            for (int pass = 0; pass < Iterations; pass++)
            {
                for (int c = 0; c < Chains; c++)
                    for (int n = 1; n <= Segments; n++)
                    {
                        int i = At(c, n);
                        if (across[i] > 0f)
                        {
                            // Neighbours may fold closer together, but the weave does not stretch.
                            int j = At((c + 1) % Chains, n);
                            Vector3 gap = now[j] - now[i];
                            float length = gap.magnitude, want = Mathf.Clamp(length, across[i] * 0.55f, across[i] * 1.12f);
                            if (length > 0.0001f && !Mathf.Approximately(length, want))
                            {
                                Vector3 fix = gap * ((length - want) / length * 0.5f);
                                now[i] += fix;
                                now[j] -= fix;
                            }
                        }
                    }
                for (int c = 0; c < Chains; c++)
                    for (int n = 1; n <= Segments; n++)
                    {
                        int i = At(c, n);
                        now[i] = Outside(now[i], i);
                        Vector3 link = now[i] - now[i - 1];
                        now[i] = now[i - 1] + link.normalized * down[i];
                    }
            }
        }

        /// <summary>
        /// Keeps a node on its own side of every leg. The side is fixed to the leg: cloth in front of a thigh stays on the
        /// front of it, so a raised knee lifts the cloth instead of passing through.
        /// </summary>
        private Vector3 Outside(Vector3 point, int node)
        {
            for (int l = 0; l < Limbs.Length; l++)
            {
                var limb = Limbs[l];
                Vector3 a = limb.A.position, axis = limb.B.position - a;
                float length = axis.magnitude;
                axis /= Mathf.Max(0.0001f, length);
                float along = Vector3.Dot(point - a, axis), t = Mathf.Clamp01(along / length);
                float reach = Mathf.Lerp(limb.RadiusA, limb.RadiusB, t) + Depth[node];
                float past = Mathf.Max(0f, Mathf.Max(-along, along - length));
                if (past >= reach) continue;
                reach = Mathf.Sqrt(reach * reach - past * past);
                Vector3 outward = limb.A.rotation * RestSides[node * Limbs.Length + l];
                Vector3 away = point - (a + axis * along);
                float height = Vector3.Dot(away, outward), beside = (away - outward * height).magnitude;
                if (beside >= reach) continue;
                float need = Mathf.Sqrt(reach * reach - beside * beside);
                if (height < need && height > -MaxLift) point += outward * (need - height);
            }
            float floor = transform.position.y + 0.012f;
            if (point.y < floor) point.y = floor;
            return point;
        }

        private void Pose()
        {
            for (int c = 0; c < Chains; c++)
                for (int n = 0; n < Segments; n++)
                {
                    int i = At(c, n);
                    Vector3 rest = Anchor.rotation * (Rest[i + 1] - Rest[i]), dir = now[i + 1] - now[i];
                    Nodes[i].SetPositionAndRotation(now[i], Quaternion.FromToRotation(rest, dir) * (Anchor.rotation * restRotation[i]));
                }
        }

        /// <summary>For tests: how deep the worst node sits inside a leg, in metres.</summary>
        public float WorstDepthInLegs()
        {
            float worst = 0f;
            for (int c = 0; c < Chains; c++)
                for (int n = 1; n <= Segments; n++)
                    foreach (var limb in Limbs)
                    {
                        Vector3 p = now[At(c, n)], a = limb.A.position, axis = limb.B.position - a;
                        float t = Vector3.Dot(p - a, axis) / Mathf.Max(0.0001f, axis.sqrMagnitude);
                        if (t < 0f || t > 1f) continue;
                        worst = Mathf.Max(worst, Mathf.Lerp(limb.RadiusA, limb.RadiusB, t) - Vector3.Distance(p, a + axis * t));
                    }
            return worst;
        }
    }
}
