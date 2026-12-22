using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Crank source: reads the live CrankLink feed (CrankFeedClient, http://localhost:8765/latest)
    /// and exposes it as a LegCrankFrame. Keyboard W/S is a fallback so the game is playable
    /// without the physical crank.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class LegCrankSource : MonoBehaviour, ILegCrankSource
    {
        [SerializeField] private CrankFeedClient feed;
        [Tooltip("Keyboard fallback cadence (rpm) when W/S held and no live feed.")]
        [SerializeField] private float keyboardCadence = 75f;
        [Tooltip("Seconds after which the feed counts as offline.")]
        [SerializeField] private float staleAfter = 1.5f;

        public string Name => "Leg Crank";
        public bool Enabled { get; set; } = true;
        public bool Connected => feed != null && feed.Connected;
        public bool Tracked => Connected && crank.Tracked;
        public float StaleSeconds => feed != null ? Mathf.Max(0f, (float)(System.Diagnostics.Stopwatch.GetTimestamp() - lastOk) / System.Diagnostics.Stopwatch.Frequency) : 999f;

        private LegCrankFrame crank;
        public bool HasFrame => crank.Tracked;
        public LegCrankFrame CrankFrame => crank;

        private long lastOk;
        private bool everOk;

        private void OnEnable()
        {
            if (feed == null) feed = FindAnyObjectByType<CrankFeedClient>();
        }

        public void Update()
        {
            crank = new LegCrankFrame { Tracked = false, Connected = false };
            if (!Enabled || feed == null) return;

            bool connected = feed.Connected;
            crank.Connected = connected;
            if (connected)
            {
                crank.Tracked = true;
                crank.Rpm = feed.Rpm;
                crank.Phase = feed.Phase;
                crank.Revs = feed.Revs;
                crank.Device = feed.Device;
                crank.Time = Time.unscaledTimeAsDouble;
                lastOk = System.Diagnostics.Stopwatch.GetTimestamp();
                everOk = true;
            }
            else
            {
                // Keyboard fallback: W forward, S backward.
                float kb = 0f;
                if (UnityEngine.Input.GetKey(KeyCode.W) || UnityEngine.Input.GetKey(KeyCode.UpArrow)) kb = keyboardCadence;
                else if (UnityEngine.Input.GetKey(KeyCode.S) || UnityEngine.Input.GetKey(KeyCode.DownArrow)) kb = -keyboardCadence;
                if (Mathf.Abs(kb) > 1f)
                {
                    crank.Tracked = true;
                    crank.Rpm = kb;
                    crank.Device = "Keyboard";
                    crank.Time = Time.unscaledTimeAsDouble;
                }
            }
        }
    }
}
