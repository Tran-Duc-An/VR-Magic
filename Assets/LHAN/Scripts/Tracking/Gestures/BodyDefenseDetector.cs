using System;
using UnityEngine;

namespace LHAN.Tracking
{
    public enum BodyDefense { Duck, Jump }

    /// <summary>
    /// GDD §2.5: a quick head drop ducks, a quick head rise jumps, both hands raised to the face blocks.
    /// Heights are measured in face heights, so distance to the camera does not matter.
    /// </summary>
    public sealed class BodyDefenseDetector
    {
        public const float MoveFaces = 0.35f;
        public const float WindowSeconds = 0.25f;
        public const float Refractory = 0.6f;
        private const int Samples = 32;
        private readonly double[] times = new double[Samples];
        private readonly float[] heights = new float[Samples];
        private int count, next;
        private double lastFired = double.NegativeInfinity, handsUpSince = double.NaN, handsLastUp = double.NegativeInfinity;

        public event Action<BodyDefense> Requested;
        public bool BlockHeld { get; private set; }

        public void Tick(TrackingSnapshot snapshot, double now, bool simulated, bool headMoves = true)
        {
            if (snapshot == null) return;
            var head = snapshot.Head;
            if (simulated || !head.Valid || head.FaceSize.y <= 0.01f) { count = 0; BlockHeld = false; return; }
            float y = head.FaceCenter.y;
            if (headMoves && now - lastFired >= Refractory)
            {
                // Compare with where the head was up to a quarter second ago: slow leaning never counts.
                for (int i = 0; i < count; i++)
                {
                    if (now - times[i] > WindowSeconds) continue;
                    float moved = (y - heights[i]) / head.FaceSize.y;
                    if (Mathf.Abs(moved) < MoveFaces) continue;
                    lastFired = now;
                    count = 0;
                    Requested?.Invoke(moved < 0f ? BodyDefense.Duck : BodyDefense.Jump);
                    break;
                }
            }
            times[next] = now;
            heights[next] = y;
            next = (next + 1) % Samples;
            count = Mathf.Min(count + 1, Samples);

            float line = y - head.FaceSize.y * 0.6f;
            bool up = Raised(snapshot.Left, line) && Raised(snapshot.Right, line);
            if (up)
            {
                if (double.IsNaN(handsUpSince)) handsUpSince = now;
                handsLastUp = now;
            }
            else if (now - handsLastUp > 0.15) handsUpSince = double.NaN;
            BlockHeld = !double.IsNaN(handsUpSince) && now - handsUpSince >= 0.10;
        }

        private static bool Raised(HandPoseFrame hand, float line)
            => hand.Valid && hand.Confidence >= 0.5f && hand.Points[0].y >= line;
    }
}
