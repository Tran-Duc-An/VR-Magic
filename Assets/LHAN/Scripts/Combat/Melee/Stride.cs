using UnityEngine;

namespace LHAN.Combat
{
    /// <summary>
    /// Matches the walking clips to the speed on the ground, so planted feet stay where they are. The clip speeds are measured
    /// from the animation (StrideTests); the blend tree has every clip at its own speed.
    /// </summary>
    public static class Stride
    {
        /// <summary>Metres per second each clip covers at normal speed: guard step (all four ways), relaxed walk, jog, sprint.</summary>
        public const float Step = 1.46f, Walk = 1.02f, Jog = 6.3f, Sprint = 9.4f;
        /// <summary>Steps come a little faster as the speed goes up, instead of only getting longer.</summary>
        public const float QuickestForward = 1.25f, QuickestSideways = 1.6f, LongestStretch = 1.25f;

        public struct Pace
        {
            /// <summary>Position in the blend tree, playback speed of the clips, and how much longer the steps have to be made.</summary>
            public Vector2 Blend;
            public float Rate, Stretch;
        }

        /// <param name="velocity">Metres per second to the right (x) and forward (y) of the hips.</param>
        /// <param name="canStretch">True if something can lengthen the steps (Footwork). Otherwise only the pace changes.</param>
        public static Pace For(Vector2 velocity, bool canStretch)
        {
            float speed = velocity.magnitude;
            if (speed < 0.05f) return new Pace { Blend = velocity, Rate = 1f, Stretch = 1f };
            Vector2 way = velocity / speed;
            // Only the forward clips go faster than a step. Sideways and back there is one clip, played quicker and wider.
            float fastest = Mathf.Lerp(Step, Sprint, Mathf.InverseLerp(0.5f, 0.95f, way.y));
            float rate = Mathf.Lerp(1f, QuickestForward, Mathf.InverseLerp(Step, 5f, speed));
            float clip = speed / rate, stretch = 1f;
            if (clip > fastest)
            {
                float needed = speed / fastest;
                rate = Mathf.Min(canStretch ? Mathf.Pow(needed, 0.85f) : needed, QuickestSideways);
                if (canStretch) stretch = Mathf.Clamp(needed / rate, 1f, LongestStretch);
                clip = fastest;
            }
            // Below a full step the tree mixes with standing, which shortens the steps and slows them down at once.
            if (clip < Step) clip = Step * Mathf.Pow(clip / Step, 0.55f);
            return new Pace { Blend = way * clip, Rate = rate, Stretch = stretch };
        }

        /// <summary>
        /// Degrees the hips turn towards a diagonal step (x right, y forward), so the legs walk straight ahead or straight back
        /// under a chest that keeps facing the enemy. Pure side steps keep the hips square. Relaxed walkers turn all the way.
        /// </summary>
        public static float HipTurn(Vector2 velocity, bool relaxed)
        {
            if (velocity.sqrMagnitude < 0.09f) return 0f;
            float angle = Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg, size = Mathf.Abs(angle);
            if (size <= (relaxed ? 100f : 60f)) return angle;
            return size >= 120f ? angle - 180f * Mathf.Sign(angle) : 0f;
        }
    }
}
