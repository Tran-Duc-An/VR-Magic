using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LHAN.Core;
using LHAN.Tracking;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace LHAN.EditorTools
{
    /// <summary>
    /// Plays the real game from a small text script, for automated keyboard-and-mouse checks. Commands, one per ';':
    /// key Enter 0.15 | keys W+E 1 | mouse Left 0.5 0.5 0.5 (button, x, y, seconds) | drag Left 0.5 0.5 0.7 0.5 0.4 | look 300 0 0.5 (mouse counts right, up, seconds) | wait 1 | shot name | state text.
    /// Results go to Logs/playtest/log.txt and Logs/playtest/*.png.
    /// </summary>
    public static class PlaytestScript
    {
        public const string Folder = "Logs/playtest";
        private static readonly Queue<string> commands = new Queue<string>();
        private static double resumeAt;
        private static Action release;
        private static bool listening;

        public static bool Busy => commands.Count > 0 || release != null;

        public static void Run(string script)
        {
            Directory.CreateDirectory(Folder);
            if (!listening)
            {
                listening = true;
                EditorApplication.update += Tick;
                Application.logMessageReceived += OnLog;
            }
            var input = InputSystem.settings;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            foreach (var c in script.Split(';'))
                if (c.Trim().Length > 0) commands.Enqueue(c.Trim());
        }

        public static void Log(string line) => File.AppendAllText(Folder + "/log.txt", line + "\n");

        private static void OnLog(string message, string stack, LogType type)
        {
            if (Application.isPlaying && type != LogType.Log)
                Log("CONSOLE " + type + " " + message + " | " + stack.Split('\n')[0]);
        }

        private static void Tick()
        {
            if (!Application.isPlaying) { commands.Clear(); release = null; return; }
            if (EditorApplication.timeSinceStartup < resumeAt) return;
            if (release != null) { release(); release = null; Pause(0.12); return; }
            if (commands.Count == 0) return;
            var p = commands.Dequeue().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            switch (p[0])
            {
                case "key":
                case "keys":
                    var keys = Array.ConvertAll(p[1].Split('+'), k => (Key)Enum.Parse(typeof(Key), k, true));
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
                    release = () => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                    Pause(p.Length > 2 ? Number(p[2]) : 0.15);
                    break;
                case "mouse":
                    var at = At(p[2], p[3]);
                    var state = new MouseState { position = at };
                    if (p[1] != "None") state = state.WithButton((MouseButton)Enum.Parse(typeof(MouseButton), p[1]));
                    InputSystem.QueueStateEvent(Mouse.current, state);
                    release = () => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
                    Pause(Number(p[4]));
                    break;
                case "drag": // button, from x y, to x y, seconds
                    var button = (MouseButton)Enum.Parse(typeof(MouseButton), p[1]);
                    Vector2 a = At(p[2], p[3]), b = At(p[4], p[5]);
                    double start = EditorApplication.timeSinceStartup, length = Number(p[6]);
                    void Step()
                    {
                        float t = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - start) / length));
                        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = Vector2.Lerp(a, b, t) }.WithButton(button));
                        if (t >= 1f || !Application.isPlaying) EditorApplication.update -= Step;
                    }
                    EditorApplication.update += Step;
                    release = () => InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = b });
                    Pause(length + 0.1);
                    break;
                case "look":
                    var counts = new Vector2((float)Number(p[1]), (float)Number(p[2]));
                    double from = EditorApplication.timeSinceStartup, lasts = Number(p[3]);
                    float sent = 0f;
                    void Move()
                    {
                        float t = Mathf.Clamp01((float)((EditorApplication.timeSinceStartup - from) / lasts));
                        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = Mouse.current.position.ReadValue(), delta = counts * (t - sent) });
                        sent = t;
                        if (t >= 1f || !Application.isPlaying) EditorApplication.update -= Move;
                    }
                    EditorApplication.update += Move;
                    release = () => { }; // busy until the movement is over
                    Pause(lasts + 0.1);
                    break;
                case "shot":
                    ScreenCapture.CaptureScreenshot(Folder + "/" + p[1] + ".png");
                    Pause(0.3);
                    break;
                case "state":
                    Log((p.Length > 1 ? p[1] + " " : "") + "state=" + (RunManager.Instance != null ? RunManager.Instance.State.ToString() : "none"));
                    break;
                case "keyboardonly":
                    TrackingInputHub.Instance.SetProfile(AssetDatabase.LoadAssetAtPath<TrackingProfile>(
                        "Assets/LHAN/ScriptableObjects/Tracking/Profile_KeyboardOnly.asset"));
                    break;
                default: Pause(p.Length > 1 ? Number(p[1]) : 0.5); break;
            }
        }

        /// <summary>Fractions of the Game view from its bottom left. Screen.width would be the editor window's here.</summary>
        private static Vector2 At(string x, string y) => Vector2.Scale(new Vector2((float)Number(x), (float)Number(y)), Handles.GetMainGameViewSize());

        public static bool Filming;

        /// <summary>Writes numbered JPGs and their times to a folder until Filming is false. ffmpeg turns them into a video.</summary>
        public static void Film(string folder, float interval = 0.1f)
        {
            Directory.CreateDirectory(folder);
            Filming = true;
            RunManager.Instance.StartCoroutine(FilmFrames(folder, interval));
        }

        private static System.Collections.IEnumerator FilmFrames(string folder, float interval)
        {
            var end = new WaitForEndOfFrame();
            float start = Time.realtimeSinceStartup, next = 0f;
            for (int count = 0; Filming;)
            {
                yield return end;
                float now = Time.realtimeSinceStartup;
                if (now < next) continue;
                next = now + interval;
                var shot = ScreenCapture.CaptureScreenshotAsTexture(Screen.width < 1200 ? 2 : 1);
                string name = "f" + (count++).ToString("00000") + ".jpg";
                File.WriteAllBytes(folder + "/" + name, shot.EncodeToJPG(85));
                UnityEngine.Object.Destroy(shot);
                File.AppendAllText(folder + "/times.txt", name + " " + (now - start).ToString("0.000", CultureInfo.InvariantCulture) + "\n");
            }
        }

        private static double Number(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        private static void Pause(double seconds) => resumeAt = EditorApplication.timeSinceStartup + seconds;
    }
}
