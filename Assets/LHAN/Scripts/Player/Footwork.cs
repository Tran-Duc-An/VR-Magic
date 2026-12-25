using LHAN.Combat;
using UnityEngine;

namespace LHAN.Player
{
    /// <summary>
    /// The player's legs and weight on top of the animation. Moving: the hips turn into diagonal steps and long steps are made
    /// longer. Standing: the feet stay on the ground while the body turns, then step after it one at a time. Always: the body
    /// leans into starts, stops and bends. Bones only, so hits and the camera do not change.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class Footwork : MonoBehaviour
    {
        /// <summary>Degrees the body turns before a foot follows, and the share of that the hips stay behind.</summary>
        public const float StepAngle = 55f, HipShare = 0.6f, MostTwist = 100f;
        private const float StepDistance = 0.24f, SettleAfter = 0.25f, SettleAngle = 12f, SettleDistance = 0.05f, Lift = 0.07f;
        private const float MostPull = 0.2f, LeanPerAcceleration = 0.42f, MostLean = 9f, MostDrop = 0.14f;
        /// <summary>Where the guard step swings each foot around, in the body's space.</summary>
        private static readonly Vector2 LeftHome = new Vector2(-0.155f, 0.02f), RightHome = new Vector2(0.175f, -0.19f);

        private sealed class Foot
        {
            public HumanBodyBones upperBone, lowerBone, footBone, toeBone;
            public Vector2 home;
            public Transform upper, lower, foot, toe;
            public Vector3 raw, rawToe, target, last, plant, from, offset, tip;
            public Quaternion rawTurn;
            public float yaw, fromYaw, turn, step = 1f, seconds, low;
            public bool gripped;
            public bool Stepping => step < 1f;
        }

        private readonly Foot[] feet =
        {
            new Foot { upperBone = HumanBodyBones.LeftUpperLeg, lowerBone = HumanBodyBones.LeftLowerLeg, footBone = HumanBodyBones.LeftFoot, toeBone = HumanBodyBones.LeftToes, home = LeftHome },
            new Foot { upperBone = HumanBodyBones.RightUpperLeg, lowerBone = HumanBodyBones.RightLowerLeg, footBone = HumanBodyBones.RightFoot, toeBone = HumanBodyBones.RightToes, home = RightHome }
        };
        private readonly Transform[] spine = new Transform[3];
        private FighterAnimator fighter;
        private Animator bound;
        private Transform hips;
        private Vector3 velocity, lastVelocity, acceleration, lastPosition;
        private Vector2 lean;
        private float hipYaw, weight, lastYaw, quietFor, turnSpeed, drop;
        private int lastFoot;
        private bool standing, placed;

        /// <summary>For tests and tuning.</summary>
        public float HipYaw => hipYaw;
        public Vector2 Lean => lean;
        public int Steps { get; private set; }

        /// <summary>How the body moves over the ground this frame, in the world.</summary>
        public void Move(Vector3 worldVelocity)
        {
            velocity = worldVelocity;
            velocity.y = 0f;
        }

        private void OnDisable()
        {
            placed = false;
            if (fighter != null) fighter.HipTurn = 0f;
        }

        private bool Bind()
        {
            if (fighter == null) fighter = GetComponent<FighterAnimator>();
            var animator = fighter != null ? fighter.Animator : null;
            if (animator == null || !animator.isActiveAndEnabled || !animator.isHuman) return false;
            if (animator == bound) return true;
            bound = animator;
            placed = false;
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine[0] = animator.GetBoneTransform(HumanBodyBones.Spine);
            spine[1] = animator.GetBoneTransform(HumanBodyBones.Chest);
            spine[2] = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            foreach (var foot in feet)
            {
                foot.upper = animator.GetBoneTransform(foot.upperBone);
                foot.lower = animator.GetBoneTransform(foot.lowerBone);
                foot.foot = animator.GetBoneTransform(foot.footBone);
                foot.toe = animator.GetBoneTransform(foot.toeBone);
            }
            return true;
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            // Without a new frame of animation the bones still hold the last result, and bending them again would add up.
            if (dt <= 0f || !Bind()) return;
            Vector3 position = transform.position;
            float yaw = transform.eulerAngles.y;
            foreach (var foot in feet)
            {
                foot.raw = foot.foot.position;
                foot.rawToe = foot.toe != null ? foot.toe.position : foot.raw;
                foot.rawTurn = foot.foot.rotation;
            }
            if (!placed || (position - lastPosition).sqrMagnitude > 2f) Place(position, yaw);

            bool free = !fighter.Busy && !fighter.Dead;
            weight = Mathf.MoveTowards(weight, free ? 1f : 0f, dt * 9f);
            turnSpeed = Mathf.Lerp(turnSpeed, Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt, 1f - Mathf.Exp(-12f * dt));
            Vector3 carried = position - lastPosition;
            lastPosition = position;
            lastYaw = yaw;

            bool stand = velocity.magnitude < 0.35f;
            if (stand && (!standing || !free)) Plant(yaw);
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * velocity;
            var move = new Vector2(local.x, local.z);
            float wanted = stand ? -0.5f * (feet[0].turn + feet[1].turn) * HipShare : Stride.HipTurn(move, fighter.Relaxed);
            hipYaw = Mathf.Lerp(hipYaw, free ? wanted : 0f, 1f - Mathf.Exp(-(stand ? 18f : 13f) * dt));
            fighter.HipTurn = stand ? 0f : hipYaw;

            if (stand) Stand(position, yaw, carried, dt);
            else Walk(position, yaw, move);
            // Whatever changes, standing to walking or back, the feet get there smoothly.
            foreach (var foot in feet)
            {
                if (standing != stand) foot.offset = Vector3.ClampMagnitude(foot.last + carried - foot.target, 0.5f);
                if (stand || !Grip(foot, position, dt)) foot.offset *= Mathf.Exp(-13f * dt);
                foot.target += foot.offset;
                foot.tip = foot.target + Quaternion.AngleAxis(stand ? -foot.turn : hipYaw, Vector3.up) * (foot.rawToe - foot.raw);
            }
            if (stand) feet[0].gripped = feet[1].gripped = false;
            standing = stand;

            Balance(dt);
            Pose(position, dt);
            foreach (var foot in feet) foot.last = foot.target;
        }

        /// <summary>While the toes are down in a step they stay on their spot. The clips do not push back evenly, this evens it out.</summary>
        private bool Grip(Foot foot, Vector3 position, float dt)
        {
            float height = foot.rawToe.y - position.y;
            foot.low = Mathf.Min(foot.low + 0.03f * dt, height);
            bool down = height < foot.low + 0.022f;
            bool held = down && foot.gripped;
            foot.gripped = down;
            if (!held) return false;
            Vector3 tip = foot.target + Quaternion.AngleAxis(hipYaw, Vector3.up) * (foot.rawToe - foot.raw), pull = foot.tip - tip;
            pull.y = 0f;
            foot.offset = Vector3.ClampMagnitude(pull, MostPull);
            return true;
        }

        private void Place(Vector3 position, float yaw)
        {
            placed = true;
            lastPosition = position;
            lastYaw = yaw;
            hipYaw = drop = 0f;
            lean = Vector2.zero;
            acceleration = Vector3.zero;
            lastVelocity = velocity;
            foreach (var foot in feet)
            {
                foot.plant = foot.target = foot.from = foot.last = foot.raw;
                foot.yaw = yaw;
                foot.turn = 0f;
                foot.step = 1f;
                foot.offset = Vector3.zero;
                foot.tip = foot.rawToe;
                foot.low = foot.rawToe.y - position.y;
                foot.gripped = false;
            }
        }

        /// <summary>The feet stay where the last step put them.</summary>
        private void Plant(float yaw)
        {
            foreach (var foot in feet)
            {
                foot.plant = standing ? foot.raw : foot.target;
                foot.yaw = yaw + (standing ? 0f : hipYaw);
                foot.turn = Mathf.DeltaAngle(foot.yaw, yaw);
                foot.step = 1f;
                foot.offset = Vector3.zero;
            }
            quietFor = 0f;
        }

        private void Walk(Vector3 position, float yaw, Vector2 move)
        {
            float stretch = Stride.For(Turned(move, -hipYaw), true).Stretch;
            Vector2 way = move.normalized;
            var turn = Quaternion.AngleAxis(hipYaw, Vector3.up);
            var body = Quaternion.Euler(0f, yaw, 0f);
            foreach (var foot in feet)
            {
                Vector3 p = turn * (Quaternion.Inverse(body) * (foot.raw - position));
                float along = Vector2.Dot(new Vector2(p.x, p.z) - Turned(foot.home, hipYaw), way) * (stretch - 1f);
                p += new Vector3(way.x, 0f, way.y) * along;
                foot.target = position + body * p;
                foot.turn = 0f;
                foot.yaw = yaw + hipYaw;
                foot.step = 1f;
            }
        }

        private void Stand(Vector3 position, float yaw, Vector3 carried, float dt)
        {
            quietFor = turnSpeed < 25f ? quietFor + dt : 0f;
            Foot next = null;
            float worst = 1f;
            for (int i = 0; i < 2; i++)
            {
                var foot = feet[i];
                foot.plant += carried; // boats, shoves and the last bit of a stop
                foot.from += carried;
                foot.turn = Mathf.DeltaAngle(foot.yaw, yaw);
                if (Mathf.Abs(foot.turn) > MostTwist) // a spin faster than any step drags the foot along
                {
                    float over = foot.turn - Mathf.Sign(foot.turn) * MostTwist;
                    foot.yaw += over;
                    foot.turn -= over;
                    foot.plant = position + Quaternion.AngleAxis(over, Vector3.up) * (foot.plant - position);
                }
                if (foot.Stepping) continue;
                Vector3 off = foot.raw - foot.plant;
                off.y = 0f;
                bool settle = quietFor > SettleAfter;
                float need = Mathf.Max(Mathf.Abs(foot.turn) / (settle ? SettleAngle : StepAngle), off.magnitude / (settle ? SettleDistance : StepDistance));
                if (i == lastFoot) need *= 0.7f; // the other foot first
                if (need > worst) { worst = need; next = foot; }
            }
            // One foot on the ground at all times.
            if (next != null && !feet[0].Stepping && !feet[1].Stepping)
            {
                next.step = 0f;
                next.from = next.plant;
                next.fromYaw = next.yaw;
                next.seconds = Mathf.Lerp(0.26f, 0.15f, turnSpeed / 300f);
                lastFoot = next == feet[0] ? 0 : 1;
                Steps++;
            }
            foreach (var foot in feet)
            {
                float lift = 0f;
                if (foot.Stepping)
                {
                    foot.step = Mathf.Min(1f, foot.step + dt / foot.seconds);
                    float s = foot.step * foot.step * (3f - 2f * foot.step);
                    foot.plant = Vector3.Lerp(foot.from, foot.raw, s);
                    foot.yaw = foot.fromYaw + Mathf.DeltaAngle(foot.fromYaw, yaw) * s;
                    foot.turn = Mathf.DeltaAngle(foot.yaw, yaw);
                    lift = Lift * Mathf.Sin(Mathf.PI * foot.step);
                }
                foot.target = new Vector3(foot.plant.x, foot.raw.y + lift, foot.plant.z);
            }
        }

        /// <summary>Leans into the push: forward to start, back to stop, inwards in a bend. The run clips lean forward on their own.</summary>
        private void Balance(float dt)
        {
            acceleration = Vector3.Lerp(acceleration, (velocity - lastVelocity) / dt, 1f - Mathf.Exp(-20f * dt));
            lastVelocity = velocity;
            Vector3 to = Vector3.ClampMagnitude(acceleration * LeanPerAcceleration, MostLean);
            lean = Vector2.Lerp(lean, new Vector2(to.x, to.z), 1f - Mathf.Exp(-14f * dt));
        }

        private void Pose(Vector3 position, float dt)
        {
            if (weight <= 0f) return;
            var turn = Quaternion.AngleAxis(hipYaw * weight, Vector3.up);
            var tilt = Quaternion.AngleAxis(lean.magnitude * weight, new Vector3(lean.y, 0f, -lean.x));
            Vector3 pelvis = position + tilt * (hips.position - position);
            hips.SetPositionAndRotation(pelvis, tilt * turn * hips.rotation);

            // Lower the hips until both feet reach the ground.
            float need = 0f;
            foreach (var foot in feet)
            {
                foot.target = Vector3.Lerp(foot.raw, foot.target, weight);
                float leg = (Vector3.Distance(foot.upper.position, foot.lower.position) + Vector3.Distance(foot.lower.position, foot.foot.position)) * 0.99f;
                Vector3 to = foot.target - foot.upper.position;
                float side = to.x * to.x + to.z * to.z;
                if (side < leg * leg) need = Mathf.Max(need, -to.y - Mathf.Sqrt(leg * leg - side));
            }
            drop = Mathf.Lerp(drop, Mathf.Min(need, MostDrop), 1f - Mathf.Exp(-22f * dt));
            hips.position += Vector3.down * drop;

            // The chest, arms and head keep facing where the player looks.
            float back = -hipYaw * weight * (fighter.Relaxed && !standing ? 0.5f : 1f) / 3f;
            foreach (var bone in spine)
                if (bone != null) bone.rotation = Quaternion.AngleAxis(back, Vector3.up) * bone.rotation;

            foreach (var foot in feet)
            {
                Reach(foot.upper, foot.lower, foot.foot, foot.target);
                float footYaw = standing ? -foot.turn : hipYaw;
                foot.foot.rotation = Quaternion.AngleAxis(footYaw * weight, Vector3.up) * foot.rawTurn;
            }
        }

        private static Vector2 Turned(Vector2 v, float degrees)
        {
            Vector3 r = Quaternion.AngleAxis(degrees, Vector3.up) * new Vector3(v.x, 0f, v.y);
            return new Vector2(r.x, r.z);
        }

        /// <summary>Bends a leg so the ankle gets to the target. The knee keeps pointing where the animation has it.</summary>
        public static void Reach(Transform upper, Transform lower, Transform end, Vector3 target)
        {
            Vector3 a = upper.position, b = lower.position, c = end.position;
            float thigh = Vector3.Distance(a, b), shin = Vector3.Distance(b, c);
            Vector3 to = target - a;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(thigh - shin) + 0.01f, (thigh + shin) * 0.998f);
            Vector3 axis = to.normalized;
            var swing = Quaternion.FromToRotation(c - a, to);
            Vector3 bend = Vector3.ProjectOnPlane(swing * (b - a), axis);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(upper.root.forward, axis);
            float along = (thigh * thigh - shin * shin + d * d) / (2f * d);
            Vector3 knee = a + axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0f, thigh * thigh - along * along));
            upper.rotation = Quaternion.FromToRotation(b - a, knee - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, a + axis * d - lower.position) * lower.rotation;
        }
    }
}
