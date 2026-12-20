using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CyclingToWalking.HandSpells.EditorTools
{
    /// <summary>
    /// Menu to run the Mac hand simulator: the Vision bridge plays a video file instead of the live camera,
    /// so hand seals / swings and head-eye look can be tested with the same clip every time.
    /// The clip plays in the bridge's own windows (HAND TRACKING + LOOK CAM) with the tracking drawn on top.
    /// Press Play in CrankKnight.unity after starting the simulator; the bridge launcher then reuses it.
    /// </summary>
    public static class HandSimulatorMenu
    {
        private const string VideoFolder = "scripts/vision_hand/test_videos";
        private const string RunScript = "scripts/vision_hand/run.sh";

        [MenuItem("Tools/Hand Spells/Hand Simulator/Play Test Video (gestures)")]
        public static void PlayFirstVideo()
        {
            string path = FirstVideo();
            if (path == null) { Debug.LogWarning("[HandSpells] No test video found in " + VideoFolder); return; }
            Launch(path);
        }

        [MenuItem("Tools/Hand Spells/Hand Simulator/Play Other Test Video...")]
        public static void PlayOtherVideo()
        {
            var items = new List<string>(Videos());
            if (items.Count == 0) { Debug.LogWarning("[HandSpells] No test video found in " + VideoFolder); return; }
            var menu = new GenericMenu();
            foreach (string v in items)
            {
                string p = v;
                menu.AddItem(new GUIContent(Path.GetFileNameWithoutExtension(p)), false, () => Launch(p));
            }
            menu.ShowAsContext();
        }

        [MenuItem("Tools/Hand Spells/Hand Simulator/Play Custom Video File...")]
        public static void PlayCustomVideo()
        {
            string start = Path.Combine(Root, VideoFolder);
            string path = EditorUtility.OpenFilePanel("Hand simulator video", Directory.Exists(start) ? start : Root, "mp4,mov,m4v");
            if (string.IsNullOrEmpty(path)) return;
            Launch(path);
        }

        [MenuItem("Tools/Hand Spells/Hand Simulator/Stop Simulator")]
        public static void StopSimulator()
        {
            int killed = 0;
            foreach (var p in Process.GetProcessesByName("vision_hands"))
            {
                try { p.Kill(); killed++; }
                catch (Exception e) { Debug.LogWarning("[HandSpells] Could not stop simulator: " + e.Message); }
            }
            Debug.Log(killed > 0 ? "[HandSpells] Simulator stopped." : "[HandSpells] Simulator was not running.");
        }

        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private static IEnumerable<string> Videos()
        {
            string dir = Path.Combine(Root, VideoFolder);
            if (!Directory.Exists(dir)) yield break;
            var files = Directory.GetFiles(dir);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".mp4" || ext == ".mov" || ext == ".m4v") yield return f;
            }
        }

        private static string FirstVideo()
        {
            foreach (string v in Videos()) return v;
            return null;
        }

        private static void Launch(string videoPath)
        {
            string root = Root;
            string script = Path.Combine(root, RunScript);
            if (!File.Exists(script))
            {
                Debug.LogError("[HandSpells] Hand simulator: missing " + RunScript);
                return;
            }
            if (!File.Exists(videoPath))
            {
                Debug.LogError("[HandSpells] Hand simulator: missing video " + videoPath);
                return;
            }

            var info = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"\"{script}\" --video \"{videoPath}\" --loop --show-debug",
                WorkingDirectory = root,
                UseShellExecute = true,
                CreateNoWindow = false,
            };
            try
            {
                var p = Process.Start(info);
                Debug.Log($"[HandSpells] Hand simulator started ({Path.GetFileName(videoPath)}). The HAND TRACKING and LOOK CAM windows play the clip. Stop it with Tools/Hand Spells/Hand Simulator/Stop Simulator.");
                p?.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogError("[HandSpells] Hand simulator could not start: " + e.Message);
            }
        }
    }
}
