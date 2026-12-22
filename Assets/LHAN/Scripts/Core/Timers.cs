using System;
using UnityEngine;

namespace LHAN.Core
{
    public sealed class Timer
    {
        public float Duration;
        public float Elapsed;
        public bool Running;
        public bool Looped;

        public float Normalized => Duration > 0f ? Mathf.Clamp01(Elapsed / Duration) : 1f;
        public bool IsDone => Running && Elapsed >= Duration;

        public void Start(float duration, bool looped = false)
        {
            Duration = duration;
            Looped = looped;
            Elapsed = 0f;
            Running = true;
        }

        public void Stop()
        {
            Running = false;
        }

        public void Reset()
        {
            Elapsed = 0f;
        }

        public bool Tick(float dt)
        {
            if (!Running) return false;
            Elapsed += dt;
            if (Elapsed >= Duration)
            {
                if (Looped)
                {
                    Elapsed -= Duration;
                    return true;
                }
                Running = false;
                return true;
            }
            return false;
        }
    }

    public sealed class Countdown
    {
        public float Remaining;
        public bool Running;

        public void Start(float seconds)
        {
            Remaining = seconds;
            Running = true;
        }

        public void Stop()
        {
            Running = false;
        }

        public bool Tick(float dt)
        {
            if (!Running || Remaining <= 0f) return false;
            Remaining -= dt;
            if (Remaining <= 0f)
            {
                Remaining = 0f;
                Running = false;
                return true;
            }
            return false;
        }
    }
}
