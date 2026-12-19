using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// One hand, one camera frame, in MediaPipe's 21-landmark layout. Source-independent:
    /// produced by the in-Unity model, a phone app over UDP, or a replay.
    ///
    /// Coordinates use the camera convention (OpenCV / MediaPipe): +x right, +y DOWN, +z away from the camera.
    ///  - Image: normalized 0..1 over the UNMIRRORED camera image; z unused.
    ///  - World: meters, origin near the hand's center, axes aligned with the camera.
    /// </summary>
    public class HandLandmarkFrame
    {
        public const int Count = 21;

        public const int Wrist = 0;
        public const int ThumbCmc = 1, ThumbMcp = 2, ThumbIp = 3, ThumbTip = 4;
        public const int IndexMcp = 5, IndexPip = 6, IndexDip = 7, IndexTip = 8;
        public const int MiddleMcp = 9, MiddlePip = 10, MiddleDip = 11, MiddleTip = 12;
        public const int RingMcp = 13, RingPip = 14, RingDip = 15, RingTip = 16;
        public const int PinkyMcp = 17, PinkyPip = 18, PinkyDip = 19, PinkyTip = 20;

        /// <summary>
        /// Joint chains per finger (Thumb..Pinky), used for curl. Same joints XRHandsSource bends over:
        /// thumb from CMC (2 bends), fingers from the wrist (3 bends: MCP, PIP, DIP).
        /// </summary>
        public static readonly int[][] FingerChains =
        {
            new[] { ThumbCmc, ThumbMcp, ThumbIp, ThumbTip },
            new[] { Wrist, IndexMcp, IndexPip, IndexDip, IndexTip },
            new[] { Wrist, MiddleMcp, MiddlePip, MiddleDip, MiddleTip },
            new[] { Wrist, RingMcp, RingPip, RingDip, RingTip },
            new[] { Wrist, PinkyMcp, PinkyPip, PinkyDip, PinkyTip },
        };

        public readonly Vector2[] Image = new Vector2[Count];
        public readonly Vector3[] World = new Vector3[Count];

        /// <summary>0..1, how sure the model is a hand is present.</summary>
        public float Presence;
        /// <summary>0..1, model's belief this is the user's RIGHT hand. Not trusted alone (see WebcamHandSource).</summary>
        public float RightHandedness = 0.5f;
        public double Time;

        public void CopyFrom(HandLandmarkFrame other)
        {
            System.Array.Copy(other.Image, Image, Count);
            System.Array.Copy(other.World, World, Count);
            Presence = other.Presence;
            RightHandedness = other.RightHandedness;
            Time = other.Time;
        }
    }

    /// <summary>Anything that produces hand landmarks from a camera: in-Unity model, phone app, replay.</summary>
    public interface IHandLandmarkProvider
    {
        string ProviderName { get; }

        /// <summary>Horizontal field of view (degrees) of the camera the image coordinates come from.</summary>
        float HorizontalFov { get; }

        /// <summary>Image aspect (width / height).</summary>
        float ImageAspect { get; }

        /// <summary>Frame counter; changes whenever new landmarks are available.</summary>
        int FrameId { get; }

        /// <summary>Hands found in the latest frame (0..2). Valid until the next FrameId.</summary>
        int HandCount { get; }

        HandLandmarkFrame GetHand(int index);
    }
}
