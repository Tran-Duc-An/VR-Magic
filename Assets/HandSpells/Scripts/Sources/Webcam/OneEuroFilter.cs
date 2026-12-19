using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// One Euro filter (Casiez et al. 2012): heavy smoothing when still, little lag when moving fast.
    /// Camera landmarks jitter; fast strokes must still come through for gesture triggers.
    /// </summary>
    public class OneEuroFilter
    {
        public float MinCutoff;
        public float Beta;
        public float DerivativeCutoff;

        private bool initialized;
        private Vector3 value, derivative;
        private double lastTime;

        public OneEuroFilter(float minCutoff = 1.5f, float beta = 0.6f, float derivativeCutoff = 1f)
        {
            MinCutoff = minCutoff;
            Beta = beta;
            DerivativeCutoff = derivativeCutoff;
        }

        public void Reset() => initialized = false;

        public Vector3 Filter(Vector3 x, double time)
        {
            if (!initialized)
            {
                initialized = true;
                value = x;
                derivative = Vector3.zero;
                lastTime = time;
                return x;
            }

            float dt = (float)(time - lastTime);
            if (dt <= 1e-5f) return value;
            lastTime = time;

            Vector3 dx = (x - value) / dt;
            derivative = Vector3.Lerp(derivative, dx, Alpha(DerivativeCutoff, dt));
            float cutoff = MinCutoff + Beta * derivative.magnitude;
            value = Vector3.Lerp(value, x, Alpha(cutoff, dt));
            return value;
        }

        private static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * Mathf.Max(cutoff, 1e-3f));
            return 1f / (1f + tau / dt);
        }
    }
}
