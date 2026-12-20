using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// In-game hand simulator control for LHAN: replaces the running Vision bridge with one playing a
    /// recorded clip (scripts/vision_hand/test_videos, or a custom video) or restarts the live camera.
    /// Only a bridge process this helper started is ever shut down.
    /// </summary>
    public static class LHANSimulator
    {
        public const string VideoFolder = "scripts/vision_hand/test_videos";
        public const string RunScript = "scripts/vision_hand/run.sh";

        private static Process process;
        private static bool managed;

        public static string CurrentClip { get; private set; } = "";
        public static bool Simulating => !string.IsNullOrEmpty(CurrentClip);
        public static string Status => Simulating ? "CLIP " + CurrentClip : "LIVE CAMERA";

        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string[] Clips()
        {
            string dir = Path.Combine(Root, VideoFolder);
            if (!Directory.Exists(dir)) return new string[0];
            var files = Directory.GetFiles(dir);
            var list = new System.Collections.Generic.List<string>();
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".mp4" || ext == ".mov" || ext == ".m4v") list.Add(f);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        public static void PlayClip(string videoPath)
        {
            if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
            {
                Debug.LogWarning("[LHAN] Simulator: video not found: " + videoPath);
                return;
            }
            KillAllBridges();
            CurrentClip = Path.GetFileNameWithoutExtension(videoPath);
            string args = "--video \"" + videoPath + "\" --loop --show-debug";
            if (!Launch(args)) { CurrentClip = ""; return; }
            managed = true;
            Debug.Log("[LHAN] Simulator playing clip " + CurrentClip + " (debug windows open)");
        }

        public static void PlayLiveCamera()
        {
            KillAllBridges();
            CurrentClip = "";
            if (!Launch(""))
            {
                managed = false;
                return;
            }
            managed = true;
            Debug.Log("[LHAN] Simulator stopped; live camera bridge restarted.");
        }

        /// <summary>Stops a bridge started by this helper (e.g. on leaving Play mode).</summary>
        public static void Shutdown()
        {
            if (process != null)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(1500);
                        Debug.Log("[LHAN] Simulator bridge stopped.");
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[LHAN] Simulator: could not stop bridge: " + e.Message);
                }
                try { process.Dispose(); }
                catch (Exception) { /* already disposed */ }
                process = null;
            }
            managed = false;
            CurrentClip = "";
        }

        private static void KillAllBridges()
        {
            foreach (var p in Process.GetProcessesByName("vision_hands"))
            {
                try
                {
                    if (!p.HasExited) { p.Kill(); p.WaitForExit(1000); }
                }
                catch (Exception) { /* already gone */ }
            }
            // Let the UDP ports be released before the replacement binds them.
            System.Threading.Thread.Sleep(200);
            if (process != null)
            {
                try { if (!process.HasExited) process.WaitForExit(800); }
                catch (Exception) { /* ignore */ }
                try { process.Dispose(); }
                catch (Exception) { /* ignore */ }
                process = null;
            }
        }

        private static bool Launch(string arguments)
        {
            if (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer)
            {
                Debug.LogWarning("[LHAN] Simulator: run.sh needs bash on macOS/Linux.");
                return false;
            }
            string root = Root;
            string script = Path.Combine(root, RunScript);
            if (!File.Exists(script))
            {
                Debug.LogError("[LHAN] Simulator: missing " + RunScript);
                return false;
            }
            var info = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = "\"" + script + "\"" + (string.IsNullOrEmpty(arguments) ? "" : " " + arguments),
                WorkingDirectory = root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try
            {
                process = new Process { StartInfo = info };
                process.OutputDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data) && e.Data.StartsWith("[bridge]"))
                        Debug.Log("[LHAN] bridge: " + e.Data);
                };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Debug.LogWarning("[LHAN] bridge: " + e.Data);
                };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[LHAN] Simulator could not start bridge: " + e.Message);
                process = null;
                return false;
            }
        }

        internal static bool Managed => managed;
    }
}
