using System;
using UnityEngine;

namespace LHAN.Player
{
    /// <summary>
    /// GDD §4.3: hanging clothes. A ring of short bone chains hangs from the waist (or a row of them from the shoulders for a
    /// cape). Every layer of the outfit is skinned to the same chains, so layers swing together and cannot cross. The chains
    /// swing back to the cut of the cloth, trail behind the body, and are kept outside the legs. Runs after the animator and the arm poses.
    /// </summary>
    /// <remarks>Pull: how fast it returns to its cut, in radians per second. Fold: how close two neighbouring chains may come, 1 = not at all.
    /// Carry: the share of the body's movement it takes along at once; the rest trails behind. Even: how much a dent spreads sideways.</remarks>
    [DefaultExecutionOrder(200)]
    public sealed class ClothChains : MonoBehaviour
    {
        /// <summary>From soft to hard. The order matters: where layers lie on each other, the hardest one decides.</summary>
        public enum Stuff { Cloth, Fur, Leather, Mail, Scale, Lamellar, Plate }

        private readonly struct Nature
        {
            public readonly float Pull, Fold, Carry, Even;
            public Nature(float pull, float fold, float carry, float even) { Pull = pull; Fold = fold; Carry = carry; Even = even; }
        }

        private static readonly Nature[] Natures =
        {
            new Nature(13.5f, 0.55f, 0.90f, 0.15f),    // cloth: light, trails, folds
            new Nature(16.5f, 0.70f, 0.93f, 0.20f),   // fur: thick, folds little
            new Nature(21f, 0.80f, 0.95f, 0.25f),   // leather: springs back, bends in wide curves
            new Nature(18f, 0.60f, 0.965f, 0.20f),  // mail: folds like cloth, but its weight keeps it hanging straight down
            new Nature(24f, 0.85f, 0.97f, 0.30f),   // scales sewn on a backing: the plates block most folds
            new Nature(28.5f, 0.92f, 0.98f, 0.35f),   // laced lamellar: moves as a stiff sheet
            new Nature(39f, 0.98f, 0.99f, 0.40f)    // plate: hardly bends at all
        };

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
        /// <summary>World down in the anchor's own space while the body stands upright.</summary>
        public Vector3 Down;
        /// <summary>What the hardest layer at each node is made of.</summary>
        public Stuff[] Made = Array.Empty<Stuff>();
        /// <summary>A cape hangs from its top edge only, so it swings more freely than a skirt around the hips.</summary>
        public float Freedom = 1f;
        /// <summary>Clothes this one hangs over: a cape over a skirt.</summary>
        public ClothChains Under;

        private const float Step = 1f / 90f, TeleportDistance = 1f, MaxSpeed = 3f, Damping = 1f, Upright = 0.7f, UnderGap = 0.035f, Ease = 0.01f, Settling = 0.012f, Slack = 1.6f, KneeRoom = 0.045f, KneeBlend = 0.05f, Unfold = 0.6f;
        private const int Iterations = 3, MaxSteps = 6;
        private Vector3[] now, before, speed, target, restWay, shown; // shown is in the anchor's own space
        private bool[] touched;
        private Quaternion[] restRotation;
        private float[] across, down;
        private int[] above, below; // the limb that joins on at the top and at the bottom, or -1
        private Nature[] nature;
        private float size = 1f, bodySize = 1f; // of the anchor bone, whose units may be centimetres, and of the whole figure
        private Vector3 anchorAt;
        private Quaternion anchorTurn;
        private Animator animator;

        private struct LimbPose { public Vector3 A, B; public Quaternion Turn; }
        private LimbPose[] limbBefore, limbNow, limb, limbLast;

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
            if (now == null || now.Length != count)
            {
                now = new Vector3[count];
                before = new Vector3[count];
                speed = new Vector3[count];
                shown = new Vector3[count];
                target = new Vector3[count];
                touched = new bool[count];
                down = new float[count];
                across = new float[count];
                restWay = new Vector3[count];
                limbBefore = new LimbPose[Limbs.Length];
                limbNow = new LimbPose[Limbs.Length];
                limb = new LimbPose[Limbs.Length];
                limbLast = new LimbPose[Limbs.Length];
                above = new int[Limbs.Length];
                below = new int[Limbs.Length];
                for (int l = 0; l < Limbs.Length; l++)
                {
                    above[l] = Array.FindIndex(Limbs, o => o.B == Limbs[l].A);
                    below[l] = Array.FindIndex(Limbs, o => o.A == Limbs[l].B);
                }
            }
            if (restRotation == null)
            {
                restRotation = new Quaternion[count];
                for (int i = 0; i < count; i++) restRotation[i] = Quaternion.Inverse(Anchor.rotation) * Nodes[i].rotation;
            }
            if (Down == Vector3.zero) Down = Quaternion.Inverse(Anchor.rotation) * Vector3.down;
            size = Anchor.lossyScale.x;
            bodySize = transform.lossyScale.x;
            nature = new Nature[count];
            for (int i = 0; i < count; i++) nature[i] = Natures[i < Made.Length ? (int)Made[i] : 0];
            for (int c = 0; c < Chains; c++)
                for (int n = 0; n <= Segments; n++)
                {
                    int i = At(c, n), beside = At((c + 1) % Chains, n);
                    if (n > 0) down[i] = Vector3.Distance(Rest[i], Rest[i - 1]) * size;
                    if (n < Segments) restWay[i] = Rest[i + 1] - Rest[i];
                    across[i] = Ring || c + 1 < Chains ? Vector3.Distance(Rest[i], Rest[beside]) * size : 0f;
                }
        }

        /// <summary>Lets the cloth come to rest on a frozen pose, for pictures and tests outside play mode.</summary>
        public void HangFor(int steps)
        {
            Prepare();
            Settle();
            for (int i = 0; i < steps; i++) { Aim(anchorAt, anchorTurn); Simulate(1f / 60f); }
            Pose(1f);
        }

        /// <summary>Hangs still at once, for a spawn or a teleport.</summary>
        public void Settle()
        {
            anchorAt = Anchor.position;
            anchorTurn = Anchor.rotation;
            ReadLimbs(limbNow);
            Array.Copy(limbNow, limb, limb.Length);
            Array.Copy(limb, limbLast, limb.Length);
            Aim(anchorAt, anchorTurn);
            for (int i = 0; i < now.Length; i++) { now[i] = target[i]; speed[i] = Vector3.zero; shown[i] = Anchor.InverseTransformPoint(now[i]); }
        }

        private void LateUpdate()
        {
            bool unscaled = animator != null && animator.updateMode == AnimatorUpdateMode.UnscaledTime;
            Advance(unscaled ? Time.unscaledDeltaTime : Time.deltaTime);
        }

        /// <summary>
        /// The whole frame is cut into equal steps, so the cloth is always exactly at the time of the picture. A fixed step would do
        /// a different number of steps in each frame, and the cloth would tremble. The body moves evenly through the steps.
        /// </summary>
        public void Advance(float dt)
        {
            Vector3 to = Anchor.position;
            if ((to - anchorAt).sqrMagnitude > TeleportDistance * TeleportDistance) Settle();
            if (dt > 0.00001f)
            {
                Vector3 from = anchorAt;
                Quaternion fromTurn = anchorTurn, toTurn = Anchor.rotation;
                Array.Copy(limbNow, limbBefore, limbNow.Length);
                ReadLimbs(limbNow);
                dt = Mathf.Min(dt, 0.1f);
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt / Step), 1, MaxSteps);
                for (int s = 1; s <= steps; s++)
                {
                    float k = (float)s / steps;
                    Vector3 at = Vector3.Lerp(from, to, k);
                    Quaternion turn = Quaternion.Slerp(fromTurn, toTurn, k), turned = turn * Quaternion.Inverse(anchorTurn);
                    for (int i = 0; i < now.Length; i++)
                    {
                        now[i] = Vector3.LerpUnclamped(now[i], at + turned * (now[i] - anchorAt), 1f - (1f - nature[i].Carry) * Freedom);
                        speed[i] = turned * speed[i];
                    }
                    Array.Copy(limb, limbLast, limb.Length);
                    for (int l = 0; l < limb.Length; l++)
                        limb[l] = new LimbPose { A = Vector3.Lerp(limbBefore[l].A, limbNow[l].A, k), B = Vector3.Lerp(limbBefore[l].B, limbNow[l].B, k), Turn = Quaternion.Slerp(limbBefore[l].Turn, limbNow[l].Turn, k) };
                    anchorAt = at;
                    anchorTurn = turn;
                    Aim(at, turn);
                    Simulate(dt / steps);
                }
            }
            Pose(1f - Mathf.Exp(-dt / Settling));
        }

        private void ReadLimbs(LimbPose[] into)
        {
            for (int l = 0; l < Limbs.Length; l++) into[l] = new LimbPose { A = Limbs[l].A.position, B = Limbs[l].B.position, Turn = Limbs[l].A.rotation };
        }

        /// <summary>Where the cut of the cloth wants each node. When the body bends over, the hem still hangs down.</summary>
        private void Aim(Vector3 at, Quaternion turn)
        {
            Quaternion plumb = Quaternion.FromToRotation(turn * Down, Vector3.down);
            for (int n = 0; n <= Segments; n++)
            {
                Quaternion row = Quaternion.Slerp(Quaternion.identity, plumb, Upright * n / Segments) * turn;
                for (int c = 0; c < Chains; c++)
                {
                    int i = At(c, n);
                    target[i] = n == 0 ? at + turn * (Rest[i] * size) : target[i - 1] + row * ((Rest[i] - Rest[i - 1]) * size);
                }
            }
        }

        private void Simulate(float h)
        {
            int chains = Chains;
            for (int c = 0; c < chains; c++) now[At(c, 0)] = target[At(c, 0)];
            for (int n = 1; n <= Segments; n++)
            {
                float row = Mathf.Lerp(1.4f, 0.75f, (float)n / Segments) / Freedom; // firm at the waist, loose at the hem
                for (int c = 0; c < chains; c++)
                {
                    int i = At(c, n);
                    float pull = nature[i].Pull * row, soft = 1f / (1f + 2f * Damping * pull * h + pull * pull * h * h);
                    // Implicit and critically damped: goes back to the cut without swinging past it, at any frame rate.
                    speed[i] = Vector3.ClampMagnitude((speed[i] + (target[i] - now[i]) * (pull * pull * h)) * soft, MaxSpeed);
                    before[i] = now[i];
                    now[i] += speed[i] * h;
                    touched[i] = false;
                }
            }
            for (int pass = 0; pass < Iterations; pass++)
            {
                if (pass == 0) SmoothAcross();
                KeepWidth();
                for (int c = 0; c < chains; c++)
                    for (int n = 1; n <= Segments; n++)
                    {
                        int i = At(c, n);
                        if (n > 1)
                        {
                            // No strip folds back on itself. Without this the front of a skirt bunches up on a raised thigh instead of lying along it.
                            Vector3 span = now[i] - now[i - 2];
                            float open = (down[i] + down[i - 1]) * Mathf.Lerp(0.45f, 0.98f, nature[i].Fold), length = span.magnitude;
                            if (length > 0.0001f && length < open) now[i] += span * ((open / length - 1f) * Unfold);
                        }
                        Vector3 link = now[i] - now[i - 1];
                        now[i] = now[i - 1] + link.normalized * down[i];
                        now[i] = Outside(now[i], i);
                    }
            }
            for (int i = 0; i < now.Length; i++)
            {
                if (i % (Segments + 1) == 0) continue;
                Vector3 moved = (now[i] - before[i]) / h;
                // A leg moves the cloth aside but does not throw it.
                speed[i] = Vector3.ClampMagnitude(touched[i] ? Vector3.Lerp(speed[i], moved, 0.25f) : moved, MaxSpeed);
            }
        }

        /// <summary>A knee lifts a wide fold, not a single spike: each node takes over a little of what its neighbours do.</summary>
        private void SmoothAcross()
        {
            int chains = Chains;
            for (int n = 1; n <= Segments; n++)
            {
                Vector3 first = now[At(0, n)] - target[At(0, n)], left = Ring ? now[At(chains - 1, n)] - target[At(chains - 1, n)] : first, own = first;
                for (int c = 0; c < chains; c++)
                {
                    int i = At(c, n);
                    Vector3 right = c + 1 < chains ? now[At(c + 1, n)] - target[At(c + 1, n)] : Ring ? first : own;
                    now[i] += ((left + right) * 0.5f - own) * nature[i].Even;
                    left = own;
                    own = right;
                }
            }
        }

        /// <summary>
        /// Neighbours may fold closer together, and may part by as much as the slits and the spare width of a skirt allow. A ring that
        /// cannot open has only one way to make room for a long stride: the whole skirt climbs to the waist and stays there.
        /// </summary>
        private void KeepWidth()
        {
            int chains = Chains;
            for (int c = 0; c < chains; c++)
                for (int n = 1; n <= Segments; n++)
                {
                    int i = At(c, n);
                    if (across[i] <= 0f) continue;
                    int j = At((c + 1) % chains, n);
                    Vector3 gap = now[j] - now[i];
                    float length = gap.magnitude, want = Mathf.Clamp(length, across[i] * Mathf.Max(nature[i].Fold, nature[j].Fold), across[i] * Slack);
                    if (length < 0.0001f || Mathf.Approximately(length, want)) continue;
                    Vector3 fix = gap * ((length - want) / length * 0.5f);
                    now[i] += fix;
                    now[j] -= fix;
                }
        }

        /// <summary>
        /// Keeps a node on its own side of every leg. The side is fixed to the leg: cloth in front of a thigh stays on the front of it,
        /// so a raised knee lifts the cloth instead of passing through. Only cloth that touches the leg is moved. Around a bent knee the
        /// sides of thigh and shin flow into each other; otherwise the two would throw the cloth back and forth.
        /// </summary>
        private Vector3 Outside(Vector3 point, int node)
        {
            for (int l = 0; l < limb.Length; l++)
            {
                Vector3 a = limb[l].A, axis = limb[l].B - a;
                float length = axis.magnitude;
                axis /= Mathf.Max(0.0001f, length);
                float along = Vector3.Dot(point - a, axis), t = Mathf.Clamp01(along / length);
                float reach = (Mathf.Lerp(Limbs[l].RadiusA, Limbs[l].RadiusB, t) + Depth[node]) * bodySize;
                // Between two bones the cloth runs straight, so over the round of a bent knee it needs more room than on a long thigh.
                int joint = along > length * 0.5f ? below[l] : above[l];
                if (joint >= 0)
                {
                    // Each half of a leg minds its own side of the knee. The shin used to grab cloth lying on the thigh and throw it over the knee.
                    Vector3 on = limb[joint].B - limb[joint].A;
                    bool low = joint == below[l];
                    float over = Vector3.Dot(point - (low ? limb[l].B : a), (axis * on.magnitude + on).normalized) * (low ? 1f : -1f);
                    if (over > KneeBlend * bodySize) continue;
                    reach *= 1f - Mathf.Max(0f, over) / (KneeBlend * bodySize);
                    float bend = Mathf.Clamp01(1f - Vector3.Dot(axis, on) / Mathf.Max(0.0001f, on.magnitude));
                    reach += KneeRoom * bodySize * bend * Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(along), Mathf.Abs(length - along)) / (length * 0.45f));
                }
                float past = Mathf.Max(0f, Mathf.Max(-along, along - length));
                if (past >= reach) continue;
                reach = Mathf.Sqrt(reach * reach - past * past);
                Vector3 away = point - (a + axis * along);
                float distance = away.magnitude;
                if (distance >= reach) continue;
                Vector3 outward = limb[l].Turn * RestSides[node * Limbs.Length + l];
                if (joint >= 0)
                {
                    float near = Mathf.Clamp01(1f - Mathf.Min(Mathf.Abs(along), Mathf.Abs(length - along)) / (length * 0.45f));
                    outward = Vector3.ProjectOnPlane(outward + limb[joint].Turn * RestSides[node * Limbs.Length + joint] * near, axis).normalized;
                }
                // On its own side already: the shortest way out. On the wrong side: around to its own.
                float right = Mathf.Clamp01(Vector3.Dot(away, outward) / reach);
                Vector3 way = (outward + away / Mathf.Max(0.0001f, distance) * (right * 3f)).normalized;
                if (way == Vector3.zero) continue;
                float side = Vector3.Dot(away, way), push = -side + Mathf.Sqrt(side * side + reach * reach - distance * distance);
                // The cloth keeps up with the leg, and anything more is made good over a few steps.
                float moved = Mathf.Lerp((limb[l].A - limbLast[l].A).magnitude, (limb[l].B - limbLast[l].B).magnitude, t);
                point += way * Mathf.Min(push, Mathf.Max(0f, Vector3.Dot(before[node] - point, way) + moved + Ease * bodySize));
                touched[node] = true;
            }
            if (Under != null && Under.now != null) point = Over(point, node);
            float floor = transform.position.y + 0.012f;
            if (point.y < floor) point.y = floor;
            return point;
        }

        /// <summary>Stays on the outer side of the clothes underneath, measured against the nearest part of them.</summary>
        private Vector3 Over(Vector3 point, int node)
        {
            Vector3 centre = Under.anchorAt, sum = Vector3.zero, way = Vector3.zero;
            float total = 0f;
            for (int i = 0; i < Under.now.Length; i++)
            {
                Vector3 there = Under.now[i];
                float weight = Mathf.Exp(-(point - there).sqrMagnitude / 0.0128f);
                if (weight < 0.0005f) continue;
                sum += there * weight;
                way += new Vector3(there.x - centre.x, 0f, there.z - centre.z).normalized * weight;
                total += weight;
            }
            if (total < 0.02f) return point;
            way.Normalize();
            float gap = UnderGap * bodySize - Vector3.Dot(point - sum / total, way);
            if (gap <= 0f) return point;
            touched[node] = true;
            return point + way * (gap * Mathf.Clamp01(total));
        }

        /// <summary>The bones follow within a hundredth of a second, which takes the edge off a knee hitting the cloth. The gap to the legs is wide enough for that.</summary>
        private void Pose(float share)
        {
            Quaternion turn = Anchor.rotation;
            for (int i = 0; i < now.Length; i++)
            {
                shown[i] = Vector3.Lerp(shown[i], Anchor.InverseTransformPoint(now[i]), share);
                before[i] = Anchor.TransformPoint(shown[i]);
            }
            for (int c = 0; c < Chains; c++)
                for (int n = 0; n < Segments; n++)
                {
                    int i = At(c, n);
                    Vector3 rest = turn * restWay[i], dir = before[i + 1] - before[i];
                    Nodes[i].SetPositionAndRotation(before[i], Quaternion.FromToRotation(rest, dir) * (turn * restRotation[i]));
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
                        Vector3 p = Anchor.TransformPoint(shown[At(c, n)]), a = limb.A.position, axis = limb.B.position - a;
                        float t = Vector3.Dot(p - a, axis) / Mathf.Max(0.0001f, axis.sqrMagnitude);
                        if (t < 0f || t > 1f) continue;
                        worst = Mathf.Max(worst, Mathf.Lerp(limb.RadiusA, limb.RadiusB, t) * bodySize - Vector3.Distance(p, a + axis * t));
                    }
            return worst;
        }
    }
}
