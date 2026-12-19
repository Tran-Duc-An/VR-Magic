using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Single entry point for hand data. Today: picks the most confident tracked source per hand.
    /// Later: this is where HandFusion (Quest + phone camera, per-joint weighting, calibration) goes.
    /// Also owns the "simulate tracking loss" switch used to test fallbacks, and the per-hand
    /// HandContinuity filter (coasts over short gaps, rejects position glitches).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HandTrackingHub : MonoBehaviour
    {
        [Tooltip("Components implementing IHandSource, in priority order (first wins ties).")]
        [SerializeField] private List<MonoBehaviour> sources = new List<MonoBehaviour>();

        [Tooltip("Head / camera transform. Defines the body frame. Defaults to Camera.main.")]
        [SerializeField] private Transform head;

        [Header("Continuity")]
        [Tooltip("Coasting over short tracking gaps + glitch rejection. See HandContinuity.")]
        [SerializeField] private HandContinuitySettings continuity = new HandContinuitySettings();

        [Header("Display")]
        [Tooltip("Render-rate smoothing for visuals only (GetDisplay). Gestures read Get. See HandDisplaySmoother.")]
        [SerializeField] private HandDisplaySettings display = new HandDisplaySettings();

        [Header("Hands")]
        [Tooltip("Only the right hand exists: the left hand is always reported untracked, so no left-hand seals " +
                 "and no two-hand moves. Webcam sources map every detected hand to the right hand.")]
        [SerializeField] private bool rightHandOnly = true;
        public bool RightHandOnly => rightHandOnly;

        [Header("Testing")]
        public bool simulateLossLeft;
        public bool simulateLossRight;

        private readonly HandSample[] current = new HandSample[2];
        private readonly List<IHandSource> resolved = new List<IHandSource>();
        private readonly HandContinuity[] filters = { new HandContinuity(), new HandContinuity() };
        private readonly HandSample[] shown = new HandSample[2];
        private readonly HandDisplaySmoother[] smoothers = { new HandDisplaySmoother(), new HandDisplaySmoother() };

        public Transform Head => head;
        public BodyFrame Body { get; private set; }

        /// <summary>Hand for gesture logic: real samples (plus continuity coasting).</summary>
        public HandSample Get(HandSide side) => current[(int)side];
        /// <summary>Hand for visuals: interpolated / predicted at the render rate. Do not use for gestures.</summary>
        public HandSample GetDisplay(HandSide side) => shown[(int)side];
        public HandDisplaySettings Display => display;
        public HandContinuitySettings Continuity => continuity;
        public bool IsCoasting(HandSide side) => filters[(int)side].Coasting;

        public void AddSource(MonoBehaviour source)
        {
            if (source is IHandSource && !sources.Contains(source)) sources.Add(source);
            ResolveSources();
        }

        private void Awake()
        {
            if (head == null && Camera.main != null) head = Camera.main.transform;
            ResolveSources();
            current[0] = HandSample.Untracked("none");
            current[1] = HandSample.Untracked("none");
            shown[0] = current[0];
            shown[1] = current[1];
        }

        private void ResolveSources()
        {
            resolved.Clear();
            foreach (var mb in sources)
                if (mb is IHandSource src && mb.isActiveAndEnabled) resolved.Add(src);
        }

        private void Update()
        {
            if (head == null && Camera.main != null) head = Camera.main.transform;
            Body = BodyFrame.FromHead(head);
            ResolveSources();

            for (int s = 0; s < 2; s++)
            {
                var side = (HandSide)s;
                HandSample best = HandSample.Untracked("none");
                foreach (var src in resolved)
                {
                    if (src.TryGetHand(side, out var sample) && sample.Tracked &&
                        (!best.Tracked || sample.Confidence > best.Confidence))
                        best = sample;
                }

                bool forcedLoss = side == HandSide.Left ? simulateLossLeft || rightHandOnly : simulateLossRight;
                if (forcedLoss)
                {
                    best.Tracked = false;
                    best.Confidence = 0f;
                }
                current[s] = filters[s].Process(best, Time.unscaledTimeAsDouble, continuity);
                shown[s] = smoothers[s].Process(current[s], filters[s].Velocity, Time.unscaledTimeAsDouble,
                    Time.unscaledDeltaTime, display);
            }
        }
    }
}
