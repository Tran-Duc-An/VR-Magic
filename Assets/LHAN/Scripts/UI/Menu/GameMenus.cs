using System;
using LHAN.Core;
using LHAN.Tracking;
using UnityEngine;

namespace LHAN.UI
{
    /// <summary>Every menu command in one place. A new tool window is one entry here and one in GameMenuBar.windows.</summary>
    public static class GameMenus
    {
        private static RunManager Run => RunManager.Instance;
        private static bool In(params RunState[] states) => Run != null && Array.IndexOf(states, Run.State) >= 0;
        private static bool Playing => In(RunState.FloorPlay, RunState.RoomCombat, RunState.BossIntro, RunState.BossFight);
        private static bool Paused => In(RunState.Paused);
        private static bool InHub => In(RunState.Hub) || Run != null && Run.PausedInHub;
        private static bool InRun => Playing || Paused && !InHub;
        private static bool InWar => Run != null && Run.Context.War != null;

        public static GameMenuItem[] Build(GameMenuBar bar) => new[]
        {
            GameMenuItem.Menu("Relic Run",
                GameMenuItem.Command("Quit Relic Run", () => Ask(bar, InRun, "Quit Relic Run?", "This run ends and its progress is lost.", "Quit", Quit))),
            GameMenuItem.Menu("Game",
                GameMenuItem.Toggle(() => Paused ? "Resume" : "Pause", () => { if (Paused) Run.Resume(); else Run.RequestPause(); }, "Esc", () => InRun || InHub),
                GameMenuItem.Line(),
                GameMenuItem.Toggle(() => InWar ? "Back to Last Checkpoint…" : "Restart Run…", () => Ask(bar, true, InWar ? "Go back to the last checkpoint?" : "Restart this run?",
                    InWar ? "You fight again from the last banner you raised." : "You start again on floor 1 and lose this run's progress.", InWar ? "Go Back" : "Restart", () => Run.RestartRun()), "", () => InRun),
                GameMenuItem.Toggle(() => InWar ? "Return to Campaign Map…" : "Return to Hub…", () => Ask(bar, true, InWar ? "Return to the campaign map?" : "Return to the hub?",
                    InWar ? "This battle ends and its progress is lost." : "This run ends and its progress is lost.", "Return", () => Run.BackToHub()), "", () => InRun),
                GameMenuItem.Command("Return to Main Menu…", () => Ask(bar, InRun, "Return to the main menu?", InWar ? "This battle ends and its progress is lost." : "This run ends and its progress is lost.", "Return",
                    () => Run.ReturnToTitle()), "", () => Run != null && Run.State != RunState.Title && !SceneFlow.Busy),
                GameMenuItem.Line(),
                GameMenuItem.Menu("Mouse Speed", MouseSpeed("Slow", 0.5f), MouseSpeed("Normal", 1f), MouseSpeed("Fast", 1.6f), MouseSpeed("Very Fast", 2.4f)),
                GameMenuItem.Command("Play with Webcam", () => TrackingInputHub.Instance.WebcamOn = !TrackingInputHub.Instance.WebcamOn, "",
                    () => TrackingInputHub.Instance != null && TrackingInputHub.Instance.ProfileHasWebcam, () => TrackingInputHub.Instance != null && TrackingInputHub.Instance.WebcamOn),
                GameMenuItem.Command("Move with Head", () => TrackingInputHub.Instance.MoveWithHead = !TrackingInputHub.Instance.MoveWithHead, "",
                    () => TrackingInputHub.Instance != null && TrackingInputHub.Instance.Webcam != null, () => TrackingInputHub.Instance != null && TrackingInputHub.Instance.MoveWithHead),
                GameMenuItem.Command("Recalibrate Tracking", Recalibrate, "0", () => TrackingInputHub.Instance != null && TrackingInputHub.Instance.MoveWithHead)),
            GameMenuItem.Menu("View",
                Show<CrankWindow>(bar, "Crank Control"),
                GameMenuItem.Line(),
                Show<HandPoseWindow>(bar, "Hand Pose"),
                Show<HeadPoseWindow>(bar, "Head Pose"),
                Show<EyePoseWindow>(bar, "Eye Pose"),
                GameMenuItem.Line(),
                GameMenuItem.Toggle(() => HudController.HudHidden ? "Show HUD" : "Hide HUD", () => HudController.HudHidden = !HudController.HudHidden),
                GameMenuItem.Command("Always Show Menu Bar", () => bar.Pinned = !bar.Pinned, "", null, () => bar.Pinned),
                GameMenuItem.Line(),
                GameMenuItem.Toggle(() => Screen.fullScreen && !Application.isEditor ? "Exit Full Screen" : "Enter Full Screen",
                    () => Screen.fullScreen = !Screen.fullScreen, "", () => !Application.isEditor)),
            GameMenuItem.Menu("Window",
                Show<WebcamWindow>(bar, "Webcam"),
                GameMenuItem.Command("Domestic Skins", () => bar.Window<DomesticSkinsWindow>().Toggle(), "F4", null, () => bar.Window<DomesticSkinsWindow>().Visible),
                GameMenuItem.Menu("Debug",
                    GameMenuItem.Command("View Keyboard Control", () => bar.Window<KeyboardWindow>().Toggle(), "F3", null, () => bar.Window<KeyboardWindow>().Visible)),
                GameMenuItem.Line(),
                Separate(bar),
                GameMenuItem.Command("Reset Window Positions", () => bar.ResetWindows())),
            GameMenuItem.Menu("Help",
                GameMenuItem.Toggle(() => HowToPlay.Running ? "Stop How to Play" : "How to Play", () =>
                {
                    if (HowToPlay.Running) HowToPlay.Stop();
                    else Ask(bar, InRun, "Watch how to play?", "This run ends and its progress is lost.", "Watch", HowToPlay.Begin);
                }),
                GameMenuItem.Line(),
                GameMenuItem.Toggle(() => HudController.HelpPinned ? "Hide Controls" : "Show Controls", () => HudController.HelpPinned = !HudController.HelpPinned, "Hold F1"))
        };

        private static GameMenuItem MouseSpeed(string name, float value)
            => GameMenuItem.Command(name, () => MouseLook.Speed = value, "", null, () => Mathf.Approximately(MouseLook.Speed, value));

        private static GameMenuItem Show<T>(GameMenuBar bar, string name) where T : GameWindow
            => GameMenuItem.Toggle(() => (bar.Window<T>().Visible ? "Hide " : "Show ") + name, () => bar.Window<T>().Toggle(), bar != null ? bar.Window<T>().Shortcut.ToString() : "");

        /// <summary>One check per window: on is a real macOS window, off is a window inside the game.</summary>
        private static GameMenuItem Separate(GameMenuBar bar)
        {
            var items = new System.Collections.Generic.List<GameMenuItem>();
            foreach (var window in bar != null ? bar.Windows : Array.Empty<GameWindow>())
                items.Add(GameMenuItem.Command(window.Name, () => window.Separate = !window.Separate, "", null, () => window.Separate));
            var menu = GameMenuItem.Menu("Separate Windows", items.ToArray());
            menu.Enabled = () => NativeWindow.Supported;
            return menu;
        }

        private static void Ask(GameMenuBar bar, bool needed, string question, string consequence, string verb, Action action)
        {
            if (needed) bar.Alert.Ask(question, consequence, verb, action);
            else action();
        }

        private static void Recalibrate()
        {
            Toasts.Show(TrackingInputHub.Instance.Recalibrate() ? Strings.Recalibrated : Strings.RecalibrateFailed);
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
