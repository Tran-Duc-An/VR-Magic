using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Starts the Python MediaPipe bridge (scripts/hand_bridge/run.sh) when Play starts and stops it when
    /// Play stops. If a bridge is already sending packets (e.g. started by hand in a terminal), it is used
    /// as is and left running. Only the process this component started is ever killed.
    /// Linux / macOS only (run.sh is a bash script).
    /// </summary>
    [RequireComponent(typeof(UdpHandLandmarkProvider))]
    public class HandBridgeLauncher : MonoBehaviour
    {
        [SerializeField] private bool autoLaunch = true;
        [Tooltip("Script path, relative to the project folder (the folder that holds Assets/).")]
        [SerializeField] private string script = "scripts/hand_bridge/run.sh";
        [Tooltip("Arguments for bridge.py, e.g. --show (preview window), --url <camera>, --fov 65.")]
        [SerializeField] private string arguments = "--show";
        [Tooltip("Wait this long (s) for an already running bridge before starting one.")]
        [SerializeField] private float waitForExisting = 1f;
        [Tooltip("Forward the bridge's [bridge] status lines and errors to the Unity console.")]
        [SerializeField] private bool logOutput = true;

        private UdpHandLandmarkProvider provider;
        private Process process;

        public bool Running => process != null && !process.HasExited;

        private void Awake() => provider = GetComponent<UdpHandLandmarkProvider>();

        private IEnumerator Start()
        {
            if (!autoLaunch) yield break;
            float until = Time.unscaledTime + waitForExisting;
            while (Time.unscaledTime < until)
            {
                if (provider != null && provider.Connected)
                {
                    Debug.Log("[HandSpells] Bridge already running; using it (not started by Unity).");
                    yield break;
                }
                yield return null;
            }
            Launch();
        }

        private void Launch()
        {
            if (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer)
            {
                Debug.LogWarning("[HandSpells] HandBridgeLauncher: run.sh needs bash; start the bridge by hand on Windows.");
                return;
            }
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string path = Path.Combine(root, script);
            if (!File.Exists(path))
            {
                Debug.LogError($"[HandSpells] HandBridgeLauncher: bridge script not found: {path}");
                return;
            }

            var info = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"\"{path}\" {arguments}",
                WorkingDirectory = root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            info.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            try
            {
                process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.OutputDataReceived += (_, e) => Forward(e.Data);
                process.ErrorDataReceived += (_, e) => Forward(e.Data);
                process.Exited += (_, __) => Debug.Log("[HandSpells] Bridge process exited.");
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                Debug.Log($"[HandSpells] Started bridge (pid {process.Id}): {script} {arguments}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[HandSpells] HandBridgeLauncher: could not start bridge: {e.Message}");
                process = null;
            }
        }

        // Called from reader threads; Debug.Log is thread-safe. MediaPipe's own W0000/I0000 lines are dropped.
        private void Forward(string line)
        {
            if (!logOutput || string.IsNullOrEmpty(line)) return;
            if (line.StartsWith("[bridge]")) Debug.Log("[HandSpells] " + line);
            else if (line.Contains("Error") || line.Contains("Traceback") || line.StartsWith("  File "))
                Debug.LogWarning("[HandSpells] bridge: " + line);
        }

        private void OnDisable() => Stop();
        private void OnApplicationQuit() => Stop();

        private void Stop()
        {
            if (process == null) return;
            try
            {
                // run.sh execs python, so this pid is the bridge itself.
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(2000);
                    Debug.Log("[HandSpells] Stopped bridge.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[HandSpells] HandBridgeLauncher: stopping bridge failed: {e.Message}");
            }
            finally
            {
                process.Dispose();
                process = null;
            }
        }
    }
}
