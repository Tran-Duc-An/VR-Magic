using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class OneEuroFilter
    {
        private readonly float minCutoff, beta, derivativeCutoff;
        private bool initialized;
        private double lastTime;
        private Vector3 lastValue, lastDerivative;

        public OneEuroFilter(float minCutoff, float beta, float dCutoff)
        {
            this.minCutoff = Mathf.Max(0.0001f, minCutoff);
            this.beta = Mathf.Max(0, beta);
            derivativeCutoff = Mathf.Max(0.0001f, dCutoff);
        }

        public Vector3 Filter(Vector3 value, double time)
        {
            if (!initialized || time <= lastTime)
            {
                initialized = true;
                lastTime = time;
                lastValue = value;
                lastDerivative = Vector3.zero;
                return value;
            }
            var dt = Mathf.Max(0.0001f, (float)(time - lastTime));
            var derivative = (value - lastValue) / dt;
            var filteredDerivative = Lerp(lastDerivative, derivative, Alpha(derivativeCutoff, dt));
            var cutoff = minCutoff + beta * filteredDerivative.magnitude;
            var filtered = Lerp(lastValue, value, Alpha(cutoff, dt));
            lastValue = filtered;
            lastDerivative = filteredDerivative;
            lastTime = time;
            return filtered;
        }

        public void Reset()
        {
            initialized = false;
            lastValue = lastDerivative = Vector3.zero;
            lastTime = 0;
        }

        private static float Alpha(float cutoff, float dt)
        {
            var tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }

        private static Vector3 Lerp(Vector3 a, Vector3 b, float alpha)
            => a + Mathf.Clamp01(alpha) * (b - a);
    }
}
