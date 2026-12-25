using UnityEngine;

namespace LHAN.Player
{
    /// <summary>
    /// Weight for the player's walk. The velocity belongs to the world, not to the body: turning does not carry it round, so a
    /// runner swings wide and has to push off again. Starts and stops are short, only the run builds up slowly.
    /// </summary>
    public sealed class Momentum
    {
        /// <summary>Metres per second squared: pushing off, stopping, and planting a foot to go the other way.</summary>
        public const float Start = 17f, Stop = 20f, Pivot = 27f;
        /// <summary>The same at a full run: the feet cannot throw a running body round, so a sharp bend goes wide and costs speed.</summary>
        public const float RunGrip = 11f;
        /// <summary>A run begins here and takes this long to reach full speed.</summary>
        public const float RunFrom = 3.8f, RunBuildSeconds = 1.6f;

        public Vector3 Velocity { get; private set; }
        private float runLimit = RunFrom;

        public void Clear()
        {
            Velocity = Vector3.zero;
            runLimit = RunFrom;
        }

        /// <param name="keys">Wanted velocity from the keys, in the world.</param>
        /// <param name="pedals">Speed from the crank, already smooth. It has its own build-up.</param>
        public Vector3 Step(Vector3 keys, bool running, Vector3 pedals, float fastest, float dt)
        {
            float build = (PlayerController.RunSpeed - RunFrom) / RunBuildSeconds;
            // Anything that costs speed, a wall or a sharp turn, also costs the run it was built on.
            runLimit = running ? Mathf.Clamp(Mathf.Min(runLimit, Velocity.magnitude + 0.6f) + build * dt, RunFrom, PlayerController.RunSpeed) : RunFrom;
            if (running) keys = Vector3.ClampMagnitude(keys, runLimit);
            Vector3 wanted = Vector3.ClampMagnitude(keys + pedals, fastest);
            Velocity = Vector3.MoveTowards(Velocity, wanted, Rate(Velocity, wanted) * dt);
            return Velocity;
        }

        public static float Rate(Vector3 velocity, Vector3 wanted)
        {
            if (wanted.sqrMagnitude < 0.0001f) return Stop;
            float against = velocity.sqrMagnitude < 0.01f ? 0f : -Vector3.Dot(velocity.normalized, wanted.normalized);
            float grip = Mathf.Lerp(Start, RunGrip, Mathf.InverseLerp(PlayerController.WalkSpeed, PlayerController.RunSpeed, velocity.magnitude));
            return Mathf.Lerp(grip, Pivot, against);
        }

        /// <summary>What the walls left of it. Nobody runs on the spot against a wall.</summary>
        public void Blocked(Vector3 moved)
        {
            float speed = Velocity.magnitude;
            if (speed < 0.1f) return;
            float along = Mathf.Max(0f, Vector3.Dot(moved, Velocity / speed));
            if (along < speed - 0.3f) Velocity = moved.magnitude > along + 0.1f ? Vector3.ClampMagnitude(moved, speed) : Velocity * (along / speed);
        }
    }
}
