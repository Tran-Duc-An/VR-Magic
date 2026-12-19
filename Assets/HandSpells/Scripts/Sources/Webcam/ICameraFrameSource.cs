using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// A camera that gives CPU pixels: a local webcam (WebcamCapture) or a phone streaming MJPEG over WiFi
    /// (MjpegCapture). Pixels are in image convention (row 0 = top), unmirrored.
    /// </summary>
    public interface ICameraFrameSource
    {
        bool IsRunning { get; }
        int Width { get; }
        int Height { get; }

        /// <summary>Increments when a new frame has been read into Pixels.</summary>
        int FrameId { get; }

        /// <summary>Latest frame, row 0 = TOP. Length = Width * Height.</summary>
        Color32[] Pixels { get; }

        /// <summary>Horizontal field of view (degrees) of the image as delivered.</summary>
        float HorizontalFov { get; }

        string DeviceName { get; }

        /// <summary>Texture for on-screen preview (may be null).</summary>
        Texture PreviewTexture { get; }

        /// <summary>True if PreviewTexture is stored top row first (needs a vertical flip when drawn).</summary>
        bool PreviewFlippedVertically { get; }
    }

    public static class CameraFrameSources
    {
        /// <summary>First enabled ICameraFrameSource component on the GameObject, or null.</summary>
        public static MonoBehaviour FindOn(GameObject go)
        {
            if (go == null) return null;
            foreach (var mb in go.GetComponents<MonoBehaviour>())
                if (mb is ICameraFrameSource && mb.isActiveAndEnabled) return mb;
            return null;
        }
    }
}
