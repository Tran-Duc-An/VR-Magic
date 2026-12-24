using System;
using System.Net;
using System.Net.Sockets;
using LHAN.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>Shared parts of the windows that show what the trackers see. They only read, so opening one never changes the game.</summary>
    public abstract class TrackingWindow : GameWindow
    {
        protected static readonly Color Good = new Color32(0x6F, 0xD0, 0x6A, 0xFF), Faint = new Color(1f, 1f, 1f, 0.16f);
        protected static TrackingInputHub Hub => TrackingInputHub.Instance;

        protected static TMP_Text Line(Transform parent, string name, Vector2 at, float width, int size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var text = UiFactory.Text(parent, name, "", new Vector2(width, 28f), at, size, color, align);
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        protected static Image Well(Transform parent, Rect rect) => UiFactory.Image(parent, "Well", rect.size, rect.position, null, new Color(0.055f, 0.05f, 0.055f, 1f));
        protected static void Set(TMP_Text text, string value) { if (text.text != value) text.text = value; }

        /// <summary>Who drives this channel now.</summary>
        protected static string From(TrackingChannels channel)
        {
            var source = Hub != null ? Hub.OwnerOf(channel) : null;
            return source == null ? "Nothing tracked" : source is KeyboardMouseSource ? "From: keyboard and mouse" : source is VisionBridgeSource ? "From: webcam" : "From: " + source.DisplayName;
        }

        /// <summary>Why there is no camera picture, in words that say what to do. Empty when there is one.</summary>
        protected static string WebcamProblem(float waited)
        {
            if (Hub == null) return "Tracking has not started.";
            if (!Hub.ProfileHasWebcam && Hub.Webcam == null) return "This tracking profile has no webcam.";
            if (!Hub.WebcamOn && Hub.Webcam == null) return "The webcam is off. Turn it on with Game > Play with Webcam.";
            var camera = Hub.Webcam;
            if (camera == null) return "The webcam has not started.";
            if (camera.Status == SourceStatus.Failed) return "The webcam helper stopped. " + camera.StatusDetail;
            string error = camera.LatestStatus?.Error;
            if (!string.IsNullOrEmpty(error)) return error;
            if (camera.HasPicture) return "";
            return waited < 8f ? $"Starting the webcam, {waited:0} s"
                : "No picture yet. Allow the camera for Unity in System Settings > Privacy & Security > Camera, then press Play again.";
        }
    }

    /// <summary>Window ▸ Show Webcam: the mirrored picture with the hands, face and gaze the game found in it.</summary>
    public sealed class WebcamWindow : TrackingWindow
    {
        private const float Width = 640f, Height = 360f;
        private readonly Vector2[] joints = new Vector2[HandPoseFrame.JointCount];
        private RawImage picture;
        private SketchGraphic sketch;
        private TMP_Text message, status;
        private Texture2D texture;
        private UdpClient receiver;
        private float openedAt, pictureAt = -10f;
        private int pictures;
        private float rateFrom;
        private string rate = "";

        protected override string Id => "Webcam";
        protected override string Title => "Webcam";
        public override Key Shortcut => Key.F5;
        protected override Vector2 Size => new Vector2(Width + Edge * 2f, TitleHeight + Edge * 2f + Height + 34f);
        protected override Vector2 Home => new Vector2(452f, 44f);
        public bool HasPicture => Time.unscaledTime - pictureAt < 1f;

        protected override void Build(RectTransform content)
        {
            var area = new Rect(0f, 0f, Width, Height);
            Well(content, area);
            picture = UiFactory.Rect(content, "Picture", area.size, Vector2.zero).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.uvRect = new Rect(1f, 0f, -1f, 1f); // like a mirror, as the tracked points are
            sketch = SketchGraphic.Create(content, "Overlay", area);
            message = UiFactory.Wrapped(UiFactory.Text(content, "Message", "", new Vector2(Width - 80f, 120f), new Vector2(40f, Height * 0.5f - 60f), 22, UiTheme.Ink, TextAlignmentOptions.Center));
            status = Line(content, "Status", new Vector2(0f, Height + 6f), Width, 18, UiTheme.Muted);
        }

        private void OnEnable() { openedAt = rateFrom = Time.unscaledTime; pictures = 0; }

        private void OnDisable()
        {
            receiver?.Close();
            receiver = null;
        }

        private void OnDestroy() { if (texture != null) Destroy(texture); }

        private void Update()
        {
            Receive();
            string problem = WebcamProblem(Time.unscaledTime - openedAt);
            if (problem.Length == 0 && !HasPicture) problem = "Waiting for the picture…";
            Set(message, problem);
            picture.enabled = HasPicture;
            sketch.Clear();
            var seen = Hub != null ? Hub.WebcamSample : null;
            if (seen == null || problem.Length > 0) { Set(status, ""); return; }
            if (Hub.Webcam.Status != SourceStatus.Running) { Set(status, "The camera stopped sending."); return; }
            if (seen.Head.Valid)
            {
                var size = Vector2.Scale(seen.Head.FaceSize, new Vector2(Width, Height));
                var centre = Place(seen.Head.FaceCenter);
                sketch.Box(new Rect(centre - size * 0.5f, size), 2f, UiTheme.Gold);
                if (seen.Eyes.Valid) sketch.Line(centre, centre + seen.Eyes.Gaze * 70f, 4f, UiTheme.Energy);
            }
            Draw(seen.Left, UiTheme.Energy);
            Draw(seen.Right, Good);
            Set(status, (seen.Head.Valid ? "Face" : "No face") + "  ·  " + (seen.Right.Valid ? "Right hand" : "No right hand") + (seen.Left.Valid ? "  ·  Left hand" : "") + rate);
        }

        private static Vector2 Place(Vector2 p) => new Vector2((p.x - 0.5f) * Width, (p.y - 0.5f) * Height);

        private void Draw(HandPoseFrame hand, Color color)
        {
            if (!hand.Valid) return;
            for (int i = 0; i < joints.Length; i++) joints[i] = Place(hand.Points[i]);
            sketch.Hand(joints, 1f, color);
        }

        private void Receive()
        {
            var camera = Hub != null ? Hub.Webcam : null;
            if (camera == null) return;
            try
            {
                if (receiver == null) receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, camera.PreviewPort));
                byte[] newest = null;
                var from = new IPEndPoint(IPAddress.Loopback, 0);
                while (receiver.Available > 0) newest = receiver.Receive(ref from);
                if (newest == null || !BridgeProtocol.TryParsePreview(newest, newest.Length, out var packet)) return;
                if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!texture.LoadImage(packet.Jpeg)) return;
                picture.texture = texture;
                pictureAt = Time.unscaledTime;
                pictures++;
                if (pictureAt - rateFrom < 2f) return;
                rate = $"  ·  picture {pictures / (pictureAt - rateFrom):0} per s";
                pictures = 0;
                rateFrom = pictureAt;
            }
            catch (SocketException e) { Set(status, "The picture port is busy: " + e.Message); }
        }
    }

    /// <summary>View ▸ Show Crank Control: pedal speed, where it comes from, and a bar to pedal without a crank.</summary>
    public sealed class CrankWindow : TrackingWindow
    {
        private const float Wide = 400f, Dial = 200f, MaxRpm = 140f, TestMax = 120f;
        private SketchGraphic dial, bar;
        private TMP_Text rpm, speed, source, feed, test;
        private float angle;

        protected override string Id => "Crank";
        protected override string Title => "Crank Control";
        public override Key Shortcut => Key.F6;
        protected override bool NeedsPointer => true;
        protected override Vector2 Size => new Vector2(Wide + Edge * 2f, TitleHeight + Edge * 2f + 400f);
        protected override Vector2 Home => new Vector2(12f, 44f);

        protected override void Build(RectTransform content)
        {
            Well(content, new Rect(0f, 0f, Wide, Dial + 10f));
            dial = SketchGraphic.Create(content, "Dial", new Rect(0f, 5f, Dial, Dial));
            rpm = Line(content, "Rpm", new Vector2(Dial + 10f, 52f), Wide - Dial - 20f, 42, UiTheme.Gold);
            speed = Line(content, "Speed", new Vector2(Dial + 10f, 116f), Wide - Dial - 20f, 22, UiTheme.Ink);
            source = Line(content, "Source", new Vector2(0f, Dial + 20f), Wide, 20, UiTheme.Ink);
            feed = UiFactory.Wrapped(Line(content, "Feed", new Vector2(0f, Dial + 48f), Wide, 18, UiTheme.Muted));
            feed.rectTransform.sizeDelta = new Vector2(Wide, 52f);
            test = Line(content, "Test", new Vector2(0f, Dial + 108f), Wide, 20, UiTheme.Ink);
            var track = Well(content, new Rect(0f, Dial + 140f, Wide - 100f, 40f));
            track.raycastTarget = true;
            bar = SketchGraphic.Create(content, "Bar", new Rect(0f, Dial + 140f, Wide - 100f, 40f));
            var drag = track.gameObject.AddComponent<SlideSurface>();
            drag.Changed = value => { if (Hub != null && Hub.Keys != null) Hub.Keys.TestRpm = Mathf.Round(value * TestMax / 5f) * 5f; };
            MakeButton(content, "Stop", "Stop", new Vector2(88f, 44f), new Vector2(Wide - 88f, Dial + 138f), 20, StopTest);
        }

        private void StopTest() { if (Hub != null && Hub.Keys != null) Hub.Keys.TestRpm = 0f; }
        private void OnDisable() => StopTest(); // never walk on with the control out of sight

        private void Update()
        {
            if (Hub == null) return;
            float now = Hub.Current.Crank.Valid ? Hub.Current.Crank.Rpm : 0f, wanted = Hub.Keys != null ? Hub.Keys.TestRpm : 0f;
            angle = Mathf.Repeat(angle + now * 6f * Time.unscaledDeltaTime, 360f);
            dial.Clear();
            dial.Circle(Vector2.zero, 84f, 3f, Faint);
            for (int i = 0; i <= 14; i++)
            {
                var tick = Turn(225f - i * 270f / 14f);
                dial.Line(tick * 72f, tick * 82f, i % 2 == 0 ? 3f : 1.5f, i >= 10 ? UiTheme.Ember : UiTheme.Muted);
            }
            dial.Line(Vector2.zero, Turn(225f - Mathf.Clamp01(now / MaxRpm) * 270f) * 66f, 5f, UiTheme.Ember);
            var pedal = Turn(-angle);
            dial.Line(-pedal * 30f, pedal * 30f, 4f, UiTheme.Muted);
            dial.Dot(pedal * 30f, 7f, Good);
            dial.Dot(-pedal * 30f, 7f, Good);
            dial.Dot(Vector2.zero, 7f, UiTheme.Ink);
            Set(rpm, $"{now:0} RPM");
            var player = FindPlayer();
            Set(speed, player != null ? $"{player.Speed:0.0} m/s" : "");
            Set(source, From(TrackingChannels.Crank));
            var crank = Hub.CrankFeed;
            Set(feed, crank == null ? "This tracking profile has no crank." : crank.Connected ? "CrankLink is connected."
                : "CrankLink is not answering at " + crank.Url + ". Start the CrankLink app and connect the crank.");
            feed.color = crank != null && crank.Connected ? Good : UiTheme.Muted;
            Set(test, wanted > 0f ? $"Pedalling for you at {wanted:0} RPM" : "No crank? Drag here to pedal:");
            bar.Clear();
            float full = Wide - 116f, x = -full * 0.5f + full * wanted / TestMax;
            bar.Line(new Vector2(-full * 0.5f, 0f), new Vector2(full * 0.5f, 0f), 6f, Faint);
            if (wanted > 0f) bar.Line(new Vector2(-full * 0.5f, 0f), new Vector2(x, 0f), 6f, UiTheme.Ember);
            bar.Dot(new Vector2(x, 0f), 11f, UiTheme.Gold);
        }

        private LHAN.Player.PlayerController player;
        private LHAN.Player.PlayerController FindPlayer() => player != null ? player : player = FindFirstObjectByType<LHAN.Player.PlayerController>();

        private static Vector2 Turn(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
    }

    /// <summary>View ▸ Show Hand Pose: both hands, the pose the game reads and what that pose does.</summary>
    public sealed class HandPoseWindow : TrackingWindow
    {
        private const float Box = 230f;
        private readonly Vector2[] joints = new Vector2[HandPoseFrame.JointCount];
        private readonly SketchGraphic[] hands = new SketchGraphic[2];
        private readonly TMP_Text[] names = new TMP_Text[2], sure = new TMP_Text[2];
        private TMP_Text source;

        protected override string Id => "HandPose";
        protected override string Title => "Hand Pose";
        public override Key Shortcut => Key.F7;
        protected override Vector2 Size => new Vector2(Box * 2f + 12f + Edge * 2f, TitleHeight + Edge * 2f + Box + 98f);
        protected override Vector2 Home => new Vector2(452f, 518f);

        /// <summary>The same list the gesture recogniser acts on (GDD §2.3).</summary>
        public static string Does(HandPose pose)
        {
            switch (pose)
            {
                case HandPose.Fist: return "Sword attack";
                case HandPose.Point: return "Shoot";
                case HandPose.OpenPalm: return "Charge a spell";
                case HandPose.Pinch: return "Use, hold to confirm";
                case HandPose.Victory: return "Swap weapon";
                case HandPose.ThumbsUp: return "Drink potion";
                case HandPose.Horns: return "Hero skill";
                default: return "No action";
            }
        }

        protected override void Build(RectTransform content)
        {
            for (int i = 0; i < 2; i++)
            {
                float x = i * (Box + 12f);
                Well(content, new Rect(x, 0f, Box, Box));
                hands[i] = SketchGraphic.Create(content, i == 0 ? "Left" : "Right", new Rect(x, 0f, Box, Box));
                names[i] = Line(content, "Name", new Vector2(x, Box + 4f), Box, 21, UiTheme.Gold, TextAlignmentOptions.Center);
                sure[i] = Line(content, "Sure", new Vector2(x, Box + 34f), Box, 18, UiTheme.Ink, TextAlignmentOptions.Center);
            }
            source = Line(content, "Source", new Vector2(0f, Box + 66f), Box * 2f, 18, UiTheme.Muted);
        }

        private void Update()
        {
            if (Hub == null) return;
            Show(0, Hub.Current.Left, Hub.Gestures.Left.StablePose, "Left hand");
            Show(1, Hub.Current.Right, Hub.Gestures.Right.StablePose, "Right hand");
            Set(source, From(TrackingChannels.Hands));
        }

        private void Show(int side, HandPoseFrame hand, HandPose pose, string label)
        {
            hands[side].Clear();
            if (!hand.Valid) { Set(names[side], label); Set(sure[side], "Not seen"); return; }
            Vector2 min = hand.Points[0], max = min;
            float aspect = Hub.Current.FrameSize.y > 0 ? (float)Hub.Current.FrameSize.x / Hub.Current.FrameSize.y : 1f;
            foreach (var p in hand.Points) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            var stretch = new Vector2(aspect, 1f);
            var span = Vector2.Scale(max - min, stretch);
            float scale = (Box - 50f) / Mathf.Max(0.001f, Mathf.Max(span.x, span.y));
            for (int i = 0; i < joints.Length; i++) joints[i] = Vector2.Scale(hand.Points[i] - (min + max) * 0.5f, stretch) * scale;
            hands[side].Hand(joints, 1.3f, side == 0 ? UiTheme.Energy : Good);
            Set(names[side], label + ": " + (pose == HandPose.None ? "no pose" : pose == HandPose.OpenPalm ? "Open palm" : pose == HandPose.ThumbsUp ? "Thumbs up" : pose.ToString()));
            Set(sure[side], $"{Does(pose)}  ·  {hand.Confidence * 100f:0}% sure");
        }
    }

    /// <summary>View ▸ Show Head Pose: turn, nod and tilt against straight ahead, and the turning they cause.</summary>
    public sealed class HeadPoseWindow : TrackingWindow
    {
        private const float Box = 240f, Reach = 90f, FullTurn = 25f;
        private SketchGraphic face;
        private TMP_Text angles, effect, source;

        protected override string Id => "HeadPose";
        protected override string Title => "Head Pose";
        public override Key Shortcut => Key.F8;
        protected override Vector2 Size => new Vector2(380f + Edge * 2f, TitleHeight + Edge * 2f + Box + 98f);
        protected override Vector2 Home => new Vector2(964f, 518f);

        protected override void Build(RectTransform content)
        {
            Well(content, new Rect(0f, 0f, 380f, Box));
            face = SketchGraphic.Create(content, "Face", new Rect(70f, 0f, Box, Box));
            angles = Line(content, "Angles", new Vector2(0f, Box + 4f), 380f, 20, UiTheme.Gold, TextAlignmentOptions.Center);
            effect = Line(content, "Effect", new Vector2(0f, Box + 34f), 380f, 18, UiTheme.Ink, TextAlignmentOptions.Center);
            source = Line(content, "Source", new Vector2(0f, Box + 66f), 380f, 18, UiTheme.Muted);
        }

        private void Update()
        {
            face.Clear();
            if (Hub == null) return;
            Set(source, From(TrackingChannels.Head));
            face.Circle(Vector2.zero, Reach, 2f, Faint);
            face.Line(new Vector2(0f, -Reach), new Vector2(0f, Reach), 1f, Faint);
            face.Line(new Vector2(-Reach, 0f), new Vector2(Reach, 0f), 1f, Faint);
            var seen = Hub.WebcamSample;
            bool camera = seen != null && seen.Head.Valid;
            var head = camera ? seen.Head : Hub.Current.Head;
            bool shownOnly = camera && !Hub.MoveWithHead && Hub.Webcam.Kind == TrackingSourceKind.VisionCamera;
            if (!head.Valid) { Set(angles, "No face"); Set(effect, ""); return; }
            var zero = Hub.ActiveCalibration;
            float yaw = head.YawDeg - zero.Yaw0, pitch = head.PitchDeg - zero.Pitch0, roll = head.RollDeg - zero.Roll0;
            var tilt = Quaternion.Euler(0f, 0f, -roll);
            Vector2 At(float x, float y) => tilt * new Vector2(x, y);
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16f, b = (i + 1) * Mathf.PI / 16f;
                face.Line(At(Mathf.Cos(a) * 58f, Mathf.Sin(a) * 76f), At(Mathf.Cos(b) * 58f, Mathf.Sin(b) * 76f), 4f, UiTheme.Gold);
            }
            var look = new Vector2(Mathf.Clamp(yaw / FullTurn, -1f, 1f) * 34f, Mathf.Clamp(pitch / FullTurn, -1f, 1f) * 30f);
            face.Dot(At(look.x - 22f, look.y + 18f), 6f, UiTheme.Ink);
            face.Dot(At(look.x + 22f, look.y + 18f), 6f, UiTheme.Ink);
            face.Line(At(look.x, look.y + 8f), At(look.x * 1.5f, look.y - 12f), 5f, UiTheme.Ember);
            face.Line(At(look.x - 16f, look.y - 34f), At(look.x + 16f, look.y - 34f), 4f, UiTheme.Ink);
            float turning = Hub.HeadGestures.SteeringTurnRate;
            Set(angles, $"Turn {yaw:0}°   ·   Nod {pitch:0}°   ·   Tilt {roll:0}°");
            Set(effect, shownOnly ? "Shown only. Game > Move with Head lets it steer." : Mathf.Abs(turning) < 0.5f ? "Straight ahead" : $"Turning {(turning > 0f ? "right" : "left")} at {Mathf.Abs(turning):0}° per second");
        }
    }

    /// <summary>View ▸ Show Eye Pose: where the eyes look and how open they are.</summary>
    public sealed class EyePoseWindow : TrackingWindow
    {
        private const float Wide = 420f, Tall = 170f;
        private SketchGraphic eyes;
        private TMP_Text looking, open, source;

        protected override string Id => "EyePose";
        protected override string Title => "Eye Pose";
        public override Key Shortcut => Key.F9;
        protected override Vector2 Size => new Vector2(Wide + Edge * 2f, TitleHeight + Edge * 2f + Tall + 98f);
        protected override Vector2 Home => new Vector2(1132f, 44f);

        protected override void Build(RectTransform content)
        {
            Well(content, new Rect(0f, 0f, Wide, Tall));
            eyes = SketchGraphic.Create(content, "Eyes", new Rect(0f, 0f, Wide, Tall));
            looking = Line(content, "Looking", new Vector2(0f, Tall + 4f), Wide, 20, UiTheme.Gold, TextAlignmentOptions.Center);
            open = Line(content, "Open", new Vector2(0f, Tall + 34f), Wide, 18, UiTheme.Ink, TextAlignmentOptions.Center);
            source = Line(content, "Source", new Vector2(0f, Tall + 66f), Wide, 18, UiTheme.Muted);
        }

        private void Update()
        {
            eyes.Clear();
            if (Hub == null) return;
            Set(source, From(TrackingChannels.Eyes));
            var seen = Hub.WebcamSample;
            var now = seen != null && seen.Eyes.Valid ? seen.Eyes : Hub.Current.Eyes;
            if (!now.Valid) { Set(looking, "No eyes"); Set(open, ""); return; }
            var gaze = now.Gaze - Hub.ActiveCalibration.Gaze0;
            gaze = new Vector2(Mathf.Clamp(gaze.x, -1f, 1f), Mathf.Clamp(gaze.y, -1f, 1f));
            // The picture is a mirror, so the player's left eye is on the left.
            Eye(new Vector2(-100f, 0f), now.LeftOpen, gaze);
            Eye(new Vector2(100f, 0f), now.RightOpen, gaze);
            string side = gaze.x < -0.25f ? "left" : gaze.x > 0.25f ? "right" : "", height = gaze.y > 0.25f ? "up" : gaze.y < -0.25f ? "down" : "";
            Set(looking, "Looking " + (side + height == "" ? "ahead" : (height + " " + side).Trim()));
            Set(open, $"Left {now.LeftOpen * 100f:0}% open   ·   Right {now.RightOpen * 100f:0}% open");
        }

        private void Eye(Vector2 centre, float open, Vector2 gaze)
        {
            float lid = Mathf.Max(2f, Mathf.Clamp01(open) * 40f);
            for (int i = 0; i < 24; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = i / 24f, b = (i + 1) / 24f;
                    eyes.Line(centre + new Vector2(a * 140f - 70f, side * lid * Mathf.Sin(a * Mathf.PI)), centre + new Vector2(b * 140f - 70f, side * lid * Mathf.Sin(b * Mathf.PI)), 3.5f, UiTheme.Gold);
                }
            if (open < 0.25f) return;
            var pupil = centre + new Vector2(gaze.x * 38f, gaze.y * lid * 0.45f);
            eyes.Dot(pupil, Mathf.Min(17f, lid * 0.8f), UiTheme.Energy);
            eyes.Dot(pupil, Mathf.Min(8f, lid * 0.4f), UiTheme.InkDark);
        }
    }
}
