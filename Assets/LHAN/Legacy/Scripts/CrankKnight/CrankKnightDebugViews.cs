using System;
using System.IO;
using System.Net.Sockets;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Debug windows + simulator bar for LHAN (Sprout Lands pixel UI). The three debug views are separate
    /// macOS windows owned by the Vision bridge (scripts/vision_hand): HAND POSE, HEAD, EYES. Toggle buttons
    /// send "VCW1" on 127.0.0.1:5068: byte window (0 hand pose, 1 head, 2 eyes), byte show (1/0). The SIM
    /// button opens a small pixel panel listing the simulator clips (hand / arm / head / eye recordings in
    /// scripts/vision_hand/test_videos + a custom video) and LIVE CAMERA; picking one swaps the bridge.
    /// Hidden on the title screen and closed when Play stops.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CrankKnightDebugViews : MonoBehaviour
    {
        [SerializeField] private int commandPort = 5068;

        public bool showHands;
        public bool showHead;
        public bool showEyes;
        public bool showSim;
        [SerializeField] private bool menuVisible = true;
        private bool menuOpen;

        public bool MenuVisible
        {
            get => menuVisible;
            set { menuVisible = value; PlayerPrefs.SetInt("LHAN.DebugMenuVisible", value ? 1 : 0); }
        }

        private UdpClient udp;
        private bool warned;
        private CrankKnightGame game;

        private void Awake()
        {
            if (game == null) game = FindAnyObjectByType<CrankKnightGame>();
        }

        private void OnEnable()
        {
            if (game == null) game = FindAnyObjectByType<CrankKnightGame>();
            showHands = showHead = showEyes = showSim = false;
            menuVisible = PlayerPrefs.GetInt("LHAN.DebugMenuVisible", 1) != 0;
            // Close windows that may be left open from an earlier run.
            Send(0, false);
            Send(1, false);
            Send(2, false);
        }

        private void OnDisable()
        {
            Send(0, false);
            Send(1, false);
            Send(2, false);
            CloseSocket();
            showHands = showHead = showEyes = showSim = false;
            LHANSimulator.Shutdown();
        }

        private void OnDestroy() => CloseSocket();

        private void CloseSocket()
        {
            try { udp?.Close(); }
            catch (Exception) { /* already closed */ }
            udp = null;
        }

        private void Send(int window, bool show)
        {
            try
            {
                if (udp == null) udp = new UdpClient();
                var packet = new byte[] { (byte)'V', (byte)'C', (byte)'W', (byte)'1', (byte)window, (byte)(show ? 1 : 0) };
                udp.Send(packet, packet.Length, "127.0.0.1", commandPort);
            }
            catch (Exception e)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning($"[LHAN] Debug window command to udp {commandPort} failed: {e.Message}");
                }
            }
        }

        private void OnGUI()
        {
            if (game != null && game.State == CrankGameState.Title) return;
            float S(float v) => SproutUI.S(v);
            float w = Screen.width, h = Screen.height;
            float margin = S(14f);

            if (!menuVisible) return;

            // Compact desktop-style VIEW menu; the menu can be hidden from the title settings.
            float padM = S(8f), btnH = S(32f), barH = S(44f);
            float[] btnW = { S(76f) };
            float barW = padM * 2f + btnW[0];
            float leftCardRight = margin + S(372f);
            float rightCardLeft = w - margin - S(448f);
            float stripTop = h - margin - (S(24f) * 3f + S(20f));
            float barX, barY;
            if (rightCardLeft - leftCardRight >= barW + S(16f)) // free space between the two HUD cards
            {
                barX = (w - barW) * 0.5f;
                barY = margin;
            }
            else // narrow window: sit just above the controls strip
            {
                barX = (w - barW) * 0.5f;
                barY = stripTop - S(8f) - barH;
            }
            barX = Mathf.Clamp(barX, margin, Mathf.Max(margin, w - margin - barW));
            var bar = new Rect(Mathf.Round(barX), Mathf.Round(barY), barW, barH);
            SproutUI.WoodStrip(bar);

            float bx = bar.x + padM;
            float by = bar.y + (barH - btnH) * 0.5f;
            if (SproutUI.Button(new Rect(bx, by, btnW[0], btnH), "VIEW", menuOpen)) menuOpen = !menuOpen;

            if (menuOpen)
            {
                float rowH = S(34f), menuW = S(190f);
                var menu = new Rect(bar.x, bar.y + bar.height + S(4f), menuW, rowH * 5 + S(12f));
                SproutUI.Panel(menu, false);
                float mx = menu.x + S(6f), my = menu.y + S(6f), mw = menu.width - S(12f);
                if (SproutUI.Button(new Rect(mx, my, mw, rowH), "HAND POSE", showHands)) { showHands = !showHands; Send(0, showHands); }
                my += rowH;
                if (SproutUI.Button(new Rect(mx, my, mw, rowH), "HEAD TRACKING", showHead)) { showHead = !showHead; Send(1, showHead); }
                my += rowH;
                if (SproutUI.Button(new Rect(mx, my, mw, rowH), "EYES + GAZE", showEyes)) { showEyes = !showEyes; Send(2, showEyes); }
                my += rowH;
                if (SproutUI.Button(new Rect(mx, my, mw, rowH), "SIMULATOR", showSim)) showSim = !showSim;
                my += rowH;
                if (SproutUI.Button(new Rect(mx, my, mw, rowH), "CALIBRATE LOOK", false))
                {
                    var c = FindAnyObjectByType<CrankFaceController>();
                    if (c != null) c.CalibrateNeutral();
                }
            }

            if (showSim) DrawSimPanel(bar, w, h, margin);
        }

        private void DrawSimPanel(Rect bar, float w, float h, float margin)
        {
            float S(float v) => SproutUI.S(v);
            string[] clips = LHANSimulator.Clips();
            float pad = S(16f), gap = S(6f), rowH = S(34f), gapRow = S(6f);
            float panelW = Mathf.Min(w - margin * 2f, S(560f));
            float innerW = panelW - pad * 2f;
            float headerH = S(30f);
            int rows = 1 + clips.Length + 1; // live camera, clips, custom video
            float panelH = pad + headerH + gap + rows * rowH + (rows - 1) * gapRow + pad;
            float px = Mathf.Round((w - panelW) * 0.5f);
            float py = bar.y + bar.height + S(8f);
            float maxY = h - margin - panelH;
            if (py > maxY) py = Mathf.Max(margin, maxY);
            var panel = new Rect(px, py, panelW, panelH);
            SproutUI.Panel(panel, false);

            float x = panel.x + pad, y = panel.y + pad;
            SproutUI.Label(new Rect(x, y, innerW - S(180f), headerH), "SIMULATOR", 2, TextAnchor.MiddleLeft, SproutUI.Ink);
            string status = LHANSimulator.Status;
            float sw = Mathf.Min(innerW * 0.55f, SproutUI.Measure(status, 1).x + S(18f));
            var sr = new Rect(x + innerW - sw, y + S(1f), sw, S(28f));
            SproutUI.Chip(sr, LHANSimulator.Simulating ? SproutUI.Sky : SproutUI.Mint, false);
            SproutUI.Label(sr, Ellipsis(status, 1, sr.width - S(16f)), 1, TextAnchor.MiddleCenter, SproutUI.Ink);
            y += headerH + gap;

            if (SproutUI.Button(new Rect(x, y, innerW, rowH), "LIVE CAMERA (MAC CAMERA)", !LHANSimulator.Simulating))
            {
                LHANSimulator.PlayLiveCamera();
                showHands = showHead = showEyes = false;
            }
            y += rowH + gapRow;

            foreach (string path in clips)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                bool active = LHANSimulator.CurrentClip == name;
                string label = Ellipsis(name.ToUpperInvariant(), 1, innerW - S(24f));
                if (SproutUI.Button(new Rect(x, y, innerW, rowH), label, active))
                {
                    LHANSimulator.PlayClip(path);
                    showHands = showHead = showEyes = true; // --show-debug opens all three windows
                }
                y += rowH + gapRow;
            }

            if (SproutUI.Button(new Rect(x, y, innerW, rowH), "PLAY CUSTOM VIDEO...", false))
            {
                string picked = PickVideoFile();
                if (!string.IsNullOrEmpty(picked))
                {
                    LHANSimulator.PlayClip(picked);
                    showHands = showHead = showEyes = true;
                }
            }
        }

        private static string Ellipsis(string text, int sizeMul, float maxWidth)
        {
            if (SproutUI.Measure(text, sizeMul).x <= maxWidth) return text;
            string t = text;
            while (t.Length > 3 && SproutUI.Measure(t + "...", sizeMul).x > maxWidth)
                t = t.Substring(0, t.Length - 1);
            return t + "...";
        }

        private static string PickVideoFile()
        {
#if UNITY_EDITOR
            string start = Path.Combine(LHANSimulator.Root, LHANSimulator.VideoFolder);
            return UnityEditor.EditorUtility.OpenFilePanel("Simulator video", Directory.Exists(start) ? start : LHANSimulator.Root, "mp4,mov,m4v");
#else
            Debug.LogWarning("[LHAN] Simulator: custom video picker is available in the Editor; put clips in scripts/vision_hand/test_videos.");
            return null;
#endif
        }
    }
}
