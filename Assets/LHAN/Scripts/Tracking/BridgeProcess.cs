using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace LHAN.Tracking
{
    public sealed class BridgeProcess : IDisposable
    {
        private static Process sharedProcess;
        private Process ownedProcess;
        private int controlPort;
        private bool attachedToExisting;
        private bool disposed;

        static BridgeProcess()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += StopShared;
#endif
            Application.quitting += StopShared;
        }

        public bool Start(int dataPort, int controlPort, int previewPort, string videoPath = null, bool loop = true)
        {
            if (disposed) throw new ObjectDisposedException(nameof(BridgeProcess));
            if (IsAlive(sharedProcess))
            {
                if (TryPing(controlPort))
                {
                    ownedProcess = sharedProcess;
                    this.controlPort = controlPort;
                    return true;
                }
                StopShared();
            }
            if (TryPing(controlPort))
            {
                attachedToExisting = true;
                this.controlPort = controlPort;
                return true;
            }
            var root = Path.Combine(Application.dataPath, "LHAN/Native~/LHANVision");
            var executable = Path.Combine(root, ".build/lhan-vision");
            var source = Path.Combine(root, "main.swift");
            if (!File.Exists(executable) || (File.Exists(source) && File.GetLastWriteTimeUtc(executable) < File.GetLastWriteTimeUtc(source)))
            {
                var build = StartChild("/bin/bash", Quote(Path.Combine(root, "build.sh")), root, true);
                if (build == null || !build.WaitForExit(60000) || build.ExitCode != 0) return false;
            }
            if (!File.Exists(executable)) return false;
            var arguments = "--port " + dataPort + " --control " + controlPort + " --preview " + previewPort;
            if (!string.IsNullOrEmpty(videoPath)) arguments += " --video " + Quote(Path.GetFullPath(videoPath)) + (loop ? " --loop" : "");
            sharedProcess = StartChild(executable, arguments, root, false);
            this.controlPort = controlPort;
            ownedProcess = sharedProcess;
            return sharedProcess != null;
        }

        public bool IsRunning => IsAlive(ownedProcess) || (attachedToExisting && TryPing(controlPort));
        public void Stop()
        {
            if (attachedToExisting) { attachedToExisting = false; return; }
            if (ownedProcess == null) return;
            if (ownedProcess == sharedProcess) StopShared();
            else Kill(ownedProcess);
            ownedProcess = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            Stop();
            disposed = true;
        }

        private static Process StartChild(string file, string arguments, string workingDirectory, bool waitForExit)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = file,
                        Arguments = arguments,
                        WorkingDirectory = workingDirectory,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = waitForExit,
                        RedirectStandardError = waitForExit
                    }
                };
                return process.Start() ? process : null;
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("LHAN tracking bridge could not start: " + exception.Message);
                return null;
            }
        }

        private static bool TryPing(int port)
        {
            try
            {
                using (var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                {
                    udp.Client.ReceiveTimeout = 150;
                    var ping = BridgeProtocol.Build(new BridgeControlPacket { Command = BridgeCommand.Ping });
                    udp.Send(ping, ping.Length, new IPEndPoint(IPAddress.Loopback, port));
                    var endpoint = new IPEndPoint(IPAddress.Any, 0);
                    var reply = udp.Receive(ref endpoint);
                    return reply.Length >= 4 && Encoding.ASCII.GetString(reply, 0, 4) == "LHS1";
                }
            }
            catch { return false; }
        }

        private static void StopShared()
        {
            if (IsAlive(sharedProcess)) Kill(sharedProcess);
            sharedProcess = null;
        }

        private static bool IsAlive(Process process)
        {
            try { return process != null && !process.HasExited; }
            catch { return false; }
        }

        private static void Kill(Process process)
        {
            try
            {
                if (process != null && !process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(1000);
                }
            }
            catch { }
            finally { process?.Dispose(); }
        }

        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
    }
}
