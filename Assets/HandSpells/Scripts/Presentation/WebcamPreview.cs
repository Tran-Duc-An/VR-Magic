using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Debug overlay for the webcam source: camera image (mirrored, like a selfie) in a corner,
    /// the 21-point skeleton of each detected hand, and status (device, rate, presence).
    /// </summary>
    public class WebcamPreview : MonoBehaviour
    {
        [Tooltip("Camera: WebcamCapture or MjpegCapture. Defaults to an enabled one on this GameObject.")]
        [SerializeField] private MonoBehaviour capture;
        [Tooltip("Component implementing IHandLandmarkProvider. Defaults to one on this GameObject.")]
        [SerializeField] private MonoBehaviour landmarkProvider;
        public bool show = true;
        [SerializeField] private float width = 320f;
        [SerializeField] private bool mirror = true;

        private static readonly int[] Bones =
        {
            0, 1, 1, 2, 2, 3, 3, 4,
            0, 5, 5, 6, 6, 7, 7, 8,
            5, 9, 9, 10, 10, 11, 11, 12,
            9, 13, 13, 14, 14, 15, 15, 16,
            13, 17, 0, 17, 17, 18, 18, 19, 19, 20,
        };

        private static readonly Color[] HandColors = { new Color(0.3f, 0.8f, 1f), new Color(1f, 0.6f, 0.2f) };

        private IHandLandmarkProvider provider;
        private Texture2D white;
        private GUIStyle label;
        private int lastFrame = -1;
        private float rate, rateTimer;
        private int rateFrames;

        private void Awake()
        {
            if (Cam == null) capture = CameraFrameSources.FindOn(gameObject) ?? capture;
            if (landmarkProvider is IHandLandmarkProvider p) provider = p;
            else
                foreach (var mb in GetComponents<MonoBehaviour>())
                    if (mb is IHandLandmarkProvider found) { provider = found; break; }
            white = Texture2D.whiteTexture;
        }

        private ICameraFrameSource Cam => capture != null && capture.isActiveAndEnabled ? capture as ICameraFrameSource : null;

        private void Update()
        {
            if (Cam == null) capture = CameraFrameSources.FindOn(gameObject) ?? capture;
            if (provider != null && provider.FrameId != lastFrame) { lastFrame = provider.FrameId; rateFrames++; }
            rateTimer += Time.unscaledDeltaTime;
            if (rateTimer >= 1f) { rate = rateFrames / rateTimer; rateFrames = 0; rateTimer = 0f; }
        }

        private void OnGUI()
        {
            if (!show) return;
            label ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12, richText = true };

            float aspect = provider != null ? provider.ImageAspect : 4f / 3f;
            var rect = new Rect(Screen.width - width - 10f, 10f, width, width / aspect);

            var cam = Cam;
            if (cam != null && cam.PreviewTexture != null && cam.IsRunning)
            {
                // Flip horizontally for the selfie view; undo the platform's vertical flip if any.
                bool vflip = cam.PreviewFlippedVertically;
                Rect uv = new Rect(mirror ? 1f : 0f, vflip ? 1f : 0f, mirror ? -1f : 1f, vflip ? -1f : 1f);
                GUI.DrawTextureWithTexCoords(rect, cam.PreviewTexture, uv);
            }
            else
            {
                GUI.Box(rect, "No camera");
            }

            int hands = provider != null ? provider.HandCount : 0;
            float presence = 0f;
            for (int h = 0; h < hands; h++)
            {
                var f = provider.GetHand(h);
                if (f == null) continue;
                presence = Mathf.Max(presence, f.Presence);
                DrawSkeleton(rect, f, HandColors[h % HandColors.Length]);
            }

            string device = Cam != null ? Cam.DeviceName : "-";
            string models = provider == null ? "<color=red>no landmark provider</color>" : provider.ProviderName;
            GUI.Box(new Rect(rect.x, rect.yMax + 4f, rect.width, 58f),
                $"<b>Webcam</b> {device}\n{models}\nhands {hands}  presence {presence:0.00}  {rate:0} Hz", label);
        }

        private void DrawSkeleton(Rect rect, HandLandmarkFrame f, Color color)
        {
            Vector2 P(int i)
            {
                Vector2 n = f.Image[i];
                if (mirror) n.x = 1f - n.x;
                return new Vector2(rect.x + n.x * rect.width, rect.y + n.y * rect.height);
            }

            Color old = GUI.color;
            GUI.color = color;
            for (int b = 0; b < Bones.Length; b += 2) Line(P(Bones[b]), P(Bones[b + 1]), 2f);
            for (int i = 0; i < HandLandmarkFrame.Count; i++)
            {
                Vector2 p = P(i);
                GUI.DrawTexture(new Rect(p.x - 2.5f, p.y - 2.5f, 5f, 5f), white);
            }
            GUI.color = old;
        }

        private void Line(Vector2 a, Vector2 b, float thickness)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), white);
            GUI.matrix = m;
        }
    }
}
