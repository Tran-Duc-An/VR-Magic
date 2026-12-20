using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>One reading from the CrankLink feed (docs/feed.md in bike-crank-imu).</summary>
    [Serializable]
    public class CrankReading
    {
        public float rpm;
        public float cadence;
        public int revs;
        public float phase;
        public bool backward;
        public string device;
        public double time;
    }

    /// <summary>
    /// Reads live crank readings from the CrankLink Mac app while it is open: HTTP GET on
    /// http://localhost:8765/latest (about 10 readings a second). Every program on the Mac can
    /// read this address, so the game never talks to the board. A background thread fetches the
    /// JSON; Update parses it and smooths the cadence.
    /// </summary>
    public class CrankFeedClient : MonoBehaviour
    {
        [Tooltip("CrankLink HTTP feed (Settings > Sharing in CrankLink).")]
        [SerializeField] private string latestUrl = "http://localhost:8765/latest";
        [Tooltip("Seconds between polls (the board sends 10 readings a second).")]
        [SerializeField] private float pollSeconds = 0.08f;
        [SerializeField] private float requestTimeoutSeconds = 0.4f;
        [Tooltip("Age (s) after which the feed counts as offline.")]
        [SerializeField] private float staleAfter = 1.5f;
        [SerializeField] private float cadenceSmoothSeconds = 0.22f;
        public bool logStats = false;

        private Thread thread;
        private volatile bool running;
        private readonly object gate = new object();
        private string latestJson;

        private long lastOkTicks;
        private bool everOk;
        private float rawRpm, rawPhase;
        private int rawRevs;
        private string device = "";
        private float smoothRpm;
        private float statStart, statOk, statTries;

        public string Url => latestUrl;
        /// <summary>Smoothed rpm: negative = pedalling backward.</summary>
        public float Rpm => smoothRpm;
        public float Cadence => Mathf.Abs(smoothRpm);
        public float Phase => rawPhase;
        public int Revs => rawRevs;
        public string Device => device;
        public bool Connected =>
            everOk && (System.Diagnostics.Stopwatch.GetTimestamp() - lastOkTicks) <
            (long)(staleAfter * System.Diagnostics.Stopwatch.Frequency);

        private void OnEnable()
        {
            running = true;
            statStart = Time.unscaledTime;
            thread = new Thread(FetchLoop) { IsBackground = true, Name = "CrankFeed" };
            thread.Start();
        }

        private void OnDisable()
        {
            running = false;
            if (thread != null && !thread.Join(600)) thread.Interrupt();
            thread = null;
        }

        private void FetchLoop()
        {
            int timeoutMs = Mathf.Max(50, Mathf.RoundToInt(requestTimeoutSeconds * 1000f));
            while (running)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(latestUrl);
                    req.Method = "GET";
                    req.Proxy = null;
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.KeepAlive = false;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string body = reader.ReadToEnd();
                        if (!string.IsNullOrEmpty(body) && body.Length < 512 && body.TrimStart() != "null")
                        {
                            lock (gate) { latestJson = body; }
                        }
                    }
                }
                catch (WebException) { /* CrankLink closed or not sharing: try again */ }
                catch (Exception) { }
                Thread.Sleep(Mathf.Max(10, Mathf.RoundToInt(pollSeconds * 1000f)));
            }
        }

        private void Update()
        {
            string json = null;
            lock (gate)
            {
                if (latestJson != null) { json = latestJson; latestJson = null; }
            }
            if (json != null)
            {
                statTries++;
                try
                {
                    var r = JsonUtility.FromJson<CrankReading>(json);
                    if (r != null)
                    {
                        rawRpm = r.rpm;
                        rawPhase = r.phase;
                        rawRevs = r.revs;
                        device = string.IsNullOrEmpty(r.device) ? "CrankIMU" : r.device;
                        lastOkTicks = System.Diagnostics.Stopwatch.GetTimestamp();
                        everOk = true;
                        statOk++;
                    }
                }
                catch (Exception) { /* malformed line: ignore */ }
            }

            float target = Connected ? rawRpm : 0f;
            float dt = Time.unscaledDeltaTime;
            float a = 1f - Mathf.Exp(-dt / Mathf.Max(cadenceSmoothSeconds, 0.01f));
            smoothRpm = Mathf.Lerp(smoothRpm, target, a);
            if (Mathf.Abs(target) < 0.2f && Mathf.Abs(smoothRpm) < 0.4f) smoothRpm = 0f;

            if (!logStats) return;
            if (statStart <= 0f) statStart = Time.unscaledTime;
            if (Time.unscaledTime - statStart >= 5f)
            {
                float span = Time.unscaledTime - statStart;
                Debug.Log($"[CrankKnight] Crank feed {latestUrl}: {(Connected ? "LIVE" : "offline")} " +
                          $"({statOk:0}/{statTries:0} reads in {span:0.0}s), rpm {rawRpm:0.0}, revs {rawRevs}, phase {rawPhase:0}°");
                statStart = Time.unscaledTime;
                statOk = statTries = 0f;
            }
        }
    }
}
