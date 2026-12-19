using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Opens a camera through WebCamTexture: a PC webcam, or a phone exposed as a virtual webcam
    /// (Phone Link, Continuity Camera, DroidCam, Iriun...). Gives CPU pixels in image convention
    /// (row 0 = top), unmirrored.
    /// </summary>
    [DefaultExecutionOrder(-130)]
    public class WebcamCapture : MonoBehaviour, ICameraFrameSource
    {
        [Tooltip("Part of the device name to pick (case-insensitive). Empty = first device.")]
        [SerializeField] private string deviceNameContains = "";
        [SerializeField] private int requestedWidth = 640;
        [SerializeField] private int requestedHeight = 480;
        [SerializeField] private int requestedFps = 30;
        [Tooltip("Horizontal field of view of the camera (degrees). Laptop webcams ~60-70, phones ~65-75.")]
        [SerializeField] private float horizontalFov = 65f;

        private WebCamTexture texture;
        private Color32[] pixels;
        private int frameId;

        public WebCamTexture Texture => texture;
        public bool IsRunning => texture != null && texture.isPlaying && texture.width > 16;
        public int Width => texture != null ? texture.width : 0;
        public int Height => texture != null ? texture.height : 0;
        public float HorizontalFov { get => horizontalFov; set => horizontalFov = Mathf.Clamp(value, 20f, 160f); }
        public string DeviceName => texture != null ? texture.deviceName : "";
        public Texture PreviewTexture => texture;
        public bool PreviewFlippedVertically => texture != null && texture.videoVerticallyMirrored;

        /// <summary>Increments when a new camera frame has been read into Pixels.</summary>
        public int FrameId => frameId;

        /// <summary>Pixels of the latest frame, row 0 = TOP of the image. Length = Width * Height.</summary>
        public Color32[] Pixels => pixels;

        public static string[] DeviceNames()
        {
            var devices = WebCamTexture.devices;
            var names = new string[devices.Length];
            for (int i = 0; i < devices.Length; i++) names[i] = devices[i].name;
            return names;
        }

        private void OnEnable() => Open(deviceNameContains);

        private void OnDisable() => Close();

        public void Open(string nameContains)
        {
            Close();
            deviceNameContains = nameContains ?? "";
            var devices = WebCamTexture.devices;
            if (devices.Length == 0)
            {
                Debug.LogWarning("[HandSpells] WebcamCapture: no camera found.");
                return;
            }

            string pick = devices[0].name;
            if (!string.IsNullOrEmpty(deviceNameContains))
                foreach (var d in devices)
                    if (d.name.IndexOf(deviceNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0) { pick = d.name; break; }

            texture = new WebCamTexture(pick, requestedWidth, requestedHeight, requestedFps);
            texture.Play();
        }

        public void Close()
        {
            if (texture == null) return;
            texture.Stop();
            Destroy(texture);
            texture = null;
        }

        private void Update()
        {
            if (!IsRunning || !texture.didUpdateThisFrame) return;

            int w = texture.width, h = texture.height;
            Color32[] raw = texture.GetPixels32();
            if (pixels == null || pixels.Length != raw.Length) pixels = new Color32[raw.Length];

            // WebCamTexture rows go bottom-up unless the platform already flipped them.
            if (texture.videoVerticallyMirrored)
            {
                System.Array.Copy(raw, pixels, raw.Length);
            }
            else
            {
                for (int y = 0; y < h; y++)
                    System.Array.Copy(raw, (h - 1 - y) * w, pixels, y * w, w);
            }
            frameId++;
        }
    }
}
