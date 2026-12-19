using System;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Reads a phone camera streamed as MJPEG over WiFi (Android "IP Webcam": http://PHONE:8080/video,
    /// or any multipart JPEG stream). No virtual-camera driver needed, on Windows, Linux or macOS.
    ///
    /// A background thread splits the stream into JPEG frames (SOI 0xFFD8 .. EOI 0xFFD9) and keeps only the
    /// newest; the main thread decodes it. Pixels are delivered top row first, unmirrored.
    /// </summary>
    [DefaultExecutionOrder(-130)]
    public class MjpegCapture : MonoBehaviour, ICameraFrameSource
    {
        [Tooltip("MJPEG stream URL. IP Webcam: http://<phone-ip>:8080/video")]
        [SerializeField] private string url = "http://192.168.1.2:8080/video";
        [Tooltip("Horizontal field of view (degrees) of the streamed image. Phone main cameras ~65-75.")]
        [SerializeField] private float horizontalFov = 65f;
        [Tooltip("Seconds without a frame before reconnecting.")]
        [SerializeField] private float stallTimeout = 3f;

        private Thread thread;
        private volatile bool running;
        private readonly object gate = new object();
        private byte[] latestJpeg;
        private int latestSeq, consumedSeq;
        private volatile string status = "idle";
        private HttpWebResponse response;

        private Texture2D texture;
        private Color32[] pixels;
        private int frameId;
        private float lastFrameTime;

        public string Url { get => url; set { url = value; if (isActiveAndEnabled) { StopStream(); StartStream(); } } }
        public bool IsRunning => texture != null && frameId > 0 && Time.unscaledTime - lastFrameTime < stallTimeout;
        public int Width => texture != null ? texture.width : 0;
        public int Height => texture != null ? texture.height : 0;
        public int FrameId => frameId;
        public Color32[] Pixels => pixels;
        public float HorizontalFov { get => horizontalFov; set => horizontalFov = Mathf.Clamp(value, 20f, 160f); }
        public string DeviceName => $"{url} ({status})";
        public Texture PreviewTexture => texture;
        public bool PreviewFlippedVertically => false;

        private void OnEnable() => StartStream();

        private void OnDisable() => StopStream();

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }

        private void StartStream()
        {
            if (string.IsNullOrWhiteSpace(url)) { status = "no URL"; return; }
            running = true;
            string target = url.Trim();
            thread = new Thread(() => ReadLoop(target)) { IsBackground = true, Name = "MjpegCapture" };
            thread.Start();
        }

        private void StopStream()
        {
            running = false;
            try { response?.Close(); } catch (Exception) { /* closing an aborted stream */ }
            if (thread != null && !thread.Join(1000)) Debug.LogWarning("[HandSpells] MjpegCapture: reader thread did not stop in time.");
            thread = null;
            status = "stopped";
        }

        private void ReadLoop(string target)
        {
            var buffer = new byte[1 << 20];
            var chunk = new byte[64 * 1024];
            while (running)
            {
                try
                {
                    status = "connecting";
                    var request = (HttpWebRequest)WebRequest.Create(target);
                    request.Timeout = 5000;
                    request.ReadWriteTimeout = (int)(stallTimeout * 1000);
                    request.KeepAlive = true;
                    using (response = (HttpWebResponse)request.GetResponse())
                    using (Stream stream = response.GetResponseStream())
                    {
                        status = "streaming";
                        int count = 0, start = -1, scan = 0;
                        while (running)
                        {
                            int read = stream.Read(chunk, 0, chunk.Length);
                            if (read <= 0) break;
                            if (count + read > buffer.Length)
                            {
                                if (start > 0)
                                {
                                    // Drop everything before the current frame start.
                                    Buffer.BlockCopy(buffer, start, buffer, 0, count - start);
                                    count -= start; scan -= start; start = 0;
                                }
                                if (count + read > buffer.Length) Array.Resize(ref buffer, Math.Max(buffer.Length * 2, count + read));
                            }
                            Buffer.BlockCopy(chunk, 0, buffer, count, read);
                            count += read;

                            for (int i = Math.Max(scan, 1); i < count; i++)
                            {
                                if (buffer[i - 1] != 0xFF) continue;
                                if (buffer[i] == 0xD8 && start < 0) start = i - 1;
                                else if (buffer[i] == 0xD9 && start >= 0)
                                {
                                    var jpeg = new byte[i + 1 - start];
                                    Buffer.BlockCopy(buffer, start, jpeg, 0, jpeg.Length);
                                    lock (gate) { latestJpeg = jpeg; latestSeq++; }
                                    // Keep the tail (next frame's headers) and restart scanning.
                                    int tail = count - (i + 1);
                                    Buffer.BlockCopy(buffer, i + 1, buffer, 0, tail);
                                    count = tail; start = -1; i = 0;
                                }
                            }
                            scan = count;
                            if (start < 0 && count > 4096)
                            {
                                // No frame start in sight: keep only the last byte (could be 0xFF of a marker).
                                buffer[0] = buffer[count - 1];
                                count = 1; scan = 1;
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    if (running) status = "error: " + e.Message;
                }
                finally
                {
                    response = null;
                }
                if (running) Thread.Sleep(1000);
            }
        }

        private void Update()
        {
            byte[] jpeg = null;
            lock (gate)
            {
                if (latestSeq != consumedSeq) { jpeg = latestJpeg; consumedSeq = latestSeq; }
            }
            if (jpeg == null) return;

            if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "MjpegCapture" };
            if (!texture.LoadImage(jpeg, false)) return;

            int w = texture.width, h = texture.height;
            Color32[] raw = texture.GetPixels32();
            if (pixels == null || pixels.Length != raw.Length) pixels = new Color32[raw.Length];
            // Texture2D rows go bottom-up; deliver top row first.
            for (int y = 0; y < h; y++) Array.Copy(raw, (h - 1 - y) * w, pixels, y * w, w);
            frameId++;
            lastFrameTime = Time.unscaledTime;
        }
    }
}
