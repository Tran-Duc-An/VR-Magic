using System;
using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    public enum HandGestureState { Idle, Charging, Charged, Cooldown }

    /// <summary>Recognition state of one hand.</summary>
    public class HandChannel
    {
        public HandSide Side;
        public HandGestureState State;
        public HandPoseDef Pose;          // armed seal (charging / charged)
        public HandPoseDef BestPose;      // best matching seal this frame (debug)
        public float BestScore;
        public float SecondScore;          // runner-up seal score: arming needs a clear winner
        /// <summary>Seal the hand was in when its last cast's cooldown ended: it must be left before it can arm
        /// again, so the shape a cast ends in (e.g. the hand opening after Arrow) does not arm a new seal.</summary>
        public HandPoseDef BlockedPose;
        public float BlockLeftAt = -1f;
        public float StateStart;
        public float ChargeProgress;      // 0..1 while charging, 1 when charged
        public float ChargedAt;
        public float LostSince = -1f;
        public float PoseLostSince = -1f;
        /// <summary>Last time the charged seal's own shape was not clearly held (Hold waits for a clean hold).</summary>
        public float ShapeOffAt = -1f;
        /// <summary>Accumulated hold time of the charged seal (s). Survives short jitter; see holdBreakGrace.</summary>
        public float HoldTime;
        public float HoldBreak;
        public Vector3 HoldAnchor;
        public bool HoldAnchored;
        /// <summary>Best transition target seen while charged (diagnostics).</summary>
        public HandPoseDef TransitionBest;
        public float TransitionBestScore;
        public float ReacquiredAt = -1f;  // last time real tracking came back after a gap / prediction
        public float TimeoutPause;        // charge-timeout time spent without real tracking

        // Diagnostics: real sample rate of the source, and the best stroke attempt of the current swing.
        public float SampleRate;
        internal double LastSampleTime = -1;
        internal int PredictedFrames;
        internal bool Swinging;
        internal string MissLabel;
        internal MotionResult MissResult;
        internal string MissNote;
        public HandFeatures Features;
        public readonly MotionHistory History = new MotionHistory();

        // Token trackers.
        public float CircleDegrees;       // signed, accumulated in the frontal plane
        public float StillSince = -1f;
        internal Vector2 LastVelDir;
        internal bool HasVelDir;
        internal float SlowSince = -1f;

        internal Vector3 LastPosBody;
        internal bool HasLast;
        /// <summary>Time stamp of the last sample used for velocity (source clock), to skip repeated samples.</summary>
        internal double LastRawTime = double.NaN;
        /// <summary>Monotonic timeline of the velocity / history samples (never goes back).</summary>
        internal double LastPosTime;
        /// <summary>Engine time when the last new sample arrived.</summary>
        internal float LastFreshAt = -1f;
        /// <summary>A new source sample arrived this frame.</summary>
        internal bool NewSample;

        /// <summary>Tracked only through HandContinuity extrapolation: motion is usable, shape is stale.</summary>
        public bool Predicted => Features.Tracked && Features.Sample.Predicted;
        public bool IsCharged => State == HandGestureState.Charged;
        public bool IsArming => State == HandGestureState.Charging || State == HandGestureState.Charged;
    }

    /// <summary>
    /// Gesture grammar: a hand ARMS a seal (holds it briefly), then the seal's abilities listen for
    /// their trigger token — Stroke, Contact (hands meet), Transition (shape change), Circle, Hold.
    ///
    ///  - Seals own their one-hand moveset (HandPoseDef.abilities); two-hand moves are in the SpellBook.
    ///  - All constraints are soft scores (0..1) × tracking confidence. Fire threshold, then
    ///    specificity (two-hand > one-hand, more constraints first), then score.
    ///  - While a hand moves fast the seal need not hold (shape blurs or changes mid-swing), so
    ///    "palms up → clap" and "fist → open" work.
    ///  - A one-hand stroke is ignored while the other armed hand is also moving fast: that is
    ///    almost always the start of a two-hand move.
    ///  - Runs on unscaled time so hit-stop never breaks recognition.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GestureEngine : MonoBehaviour
    {
        public struct Candidate
        {
            public string Label;
            public float Score;
            public int Specificity;
            public AbilityDef Ability;
            public int HandCount;
            public HandSide Side;       // acting / primary hand
            public float Strength;
            public float PeakSpeed;
            public float Along;
            public Vector3 DirectionBody;
        }

        [SerializeField] private HandTrackingHub hub;
        [SerializeField] private SpellBook spellBook;
        [Tooltip("Armable seals.")]
        public List<HandPoseDef> poses = new List<HandPoseDef>();
        public List<BimanualRelationDef> relations = new List<BimanualRelationDef>();

        [Tooltip("Primary hand for two-hand moves when both hands are symmetric.")]
        public HandSide dominantHand = HandSide.Right;

        [Header("Thresholds")]
        [SerializeField] private float poseEnterScore = 0.75f;
        [SerializeField] private float poseExitScore = 0.55f;
        [SerializeField] private float fireScore = 0.8f;
        [SerializeField] private float chargeTimeout = 6f;
        [SerializeField] private float poseLossGrace = 0.35f;
        [Header("Shape transitions")]
        [Tooltip("Charged seal that has Transition moves survives this long (s) with its shape gone, so a slow " +
                 "finger change still reaches the target shape.")]
        [SerializeField] private float transitionGrace = 0.7f;
        [Header("Hold (robust to webcam jitter)")]
        [Tooltip("Hand counts as held while its palm stays within this radius (m) of where the hold started. " +
                 "Depth (camera axis) drift counts half: webcam depth is noisy.")]
        [SerializeField] private float holdRadius = 0.12f;
        [Tooltip("Seal shape counts as held while its score stays above this (lower than arming, shapes jitter).")]
        [SerializeField] private float holdShapeScore = 0.45f;
        [Tooltip("A break in the hold (moved / shape lost) shorter than this (s) does not reset the hold bar.")]
        [SerializeField] private float holdBreakGrace = 0.3f;
        [Tooltip("Target shape must score this much above the charged seal's own shape to fire.")]
        [SerializeField] private float transitionMargin = 0.15f;
        [SerializeField] private bool logTransitionMisses = true;
        [Tooltip("Charged seal survives this long (s) with the hand fully lost (after HandContinuity stops coasting).")]
        [SerializeField] private float trackingLossGrace = 1.2f;
        [Tooltip("Charging (seal held, not yet armed) survives this long (s) with the hand lost; progress is frozen.")]
        [SerializeField] private float chargingLossGrace = 0.35f;
        [Tooltip("After tracking comes back, the armed seal shape is not checked for this long (s) (shape settles).")]
        [SerializeField] private float reacquirePoseGrace = 0.3f;
        [Tooltip("Velocity clamp (m/s): reacquire jumps do not become fake flicks.")]
        [SerializeField] private float maxHandSpeed = 8f;
        [Tooltip("Time constant (s) of the palm velocity average. Velocity is measured between source samples " +
                 "(not render frames), so it does not depend on the render rate vs camera rate.")]
        [SerializeField] private float velocitySmoothing = 0.02f;
        [Tooltip("No new sample for this long (s): velocity decays to zero with this time constant.")]
        [SerializeField] private float staleVelocityTime = 0.1f;
        [SerializeField] private float cooldown = 0.6f;
        [Tooltip("A seal arms only when it beats the runner-up seal by this much (no arming on ambiguous shapes).")]
        [SerializeField] private float armMargin = 0.2f;
        [SerializeField] private float otherHandStillSpeed = 0.6f;
        [SerializeField] private float relationSnapshotMaxSpeed = 0.5f;
        [Tooltip("Above this hand speed the armed seal is not required to hold.")]
        [SerializeField] private float movingSpeed = 0.7f;
        [SerializeField] private float stillSpeed = 0.25f;
        [SerializeField] private float contactDistance = 0.11f;

        [Header("Diagnostics")]
        [Tooltip("Log the best stroke attempt of every swing that did not fire: direction / distance / speed scores.")]
        public bool logStrokeMisses = true;

        public event Action<HandSide, HandPoseDef> ChargeStarted;
        public event Action<HandSide, HandPoseDef> Charged;
        public event Action<HandSide> Fizzled;
        public event Action<GestureEvent> GestureRecognized;

        private readonly HandChannel[] channels =
        {
            new HandChannel { Side = HandSide.Left },
            new HandChannel { Side = HandSide.Right }
        };

        private readonly MotionHistory midHistory = new MotionHistory();
        private readonly MotionHistory sepHistory = new MotionHistory();
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<Candidate> debugCandidates = new List<Candidate>();

        public HandChannel Get(HandSide side) => channels[(int)side];
        public BimanualFeatures Both { get; private set; }
        public BimanualRelationDef CurrentRelation { get; private set; }
        public IReadOnlyList<Candidate> DebugCandidates => debugCandidates;
        public GestureEvent? LastEvent { get; private set; }
        public HandTrackingHub Hub => hub;
        public SpellBook Book => spellBook;

        private void Awake()
        {
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();
        }

        private void Update()
        {
            if (hub == null) return;
            float now = Time.unscaledTime;
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            BodyFrame body = hub.Body;

            foreach (var ch in channels) UpdateFeatures(ch, hub.Get(ch.Side), body, now, dt);
            UpdateBimanual(body, now);
            foreach (var ch in channels)
            {
                UpdateState(ch, now, dt);
                UpdateTrackers(ch, now);
            }
            DetectRelease(now, body);
        }

        #region Features

        private void UpdateFeatures(HandChannel ch, HandSample s, BodyFrame body, float now, float dt)
        {
            var f = new HandFeatures { Side = ch.Side, Tracked = s.Tracked, Confidence = s.Confidence, Sample = s };
            ch.NewSample = false;
            bool wasReal = ch.Features.Tracked && !ch.Features.Sample.Predicted;
            if (s.Tracked && !s.Predicted && s.Time != ch.LastSampleTime)
            {
                if (ch.LastSampleTime > 0 && s.Time - ch.LastSampleTime < 0.5)
                    ch.SampleRate = Mathf.Lerp(ch.SampleRate, 1f / Mathf.Max((float)(s.Time - ch.LastSampleTime), 1e-3f), 0.1f);
                ch.LastSampleTime = s.Time;
            }
            if (s.Tracked && s.Predicted && ch.IsCharged) ch.PredictedFrames++;
            if (s.Tracked && !s.Predicted && !wasReal) ch.ReacquiredAt = now;
            if (s.Tracked)
            {
                f.PalmPosWorld = s.PalmPosition;
                f.PalmPosBody = body.ToBodyPoint(s.PalmPosition);
                f.PalmNormalBody = body.ToBodyDir(s.PalmNormal);
                // Velocity and history advance only on a NEW source sample, over the time between samples.
                // Per render frame, a 30 Hz camera gives 0, 0, 3v, 0, 0, 3v...: speed then crosses the
                // still / moving thresholds inside one swing and stroke peak speed scales with the frame rate.
                double st = s.Time > 0 ? s.Time : now;
                bool fresh = !ch.HasLast || st != ch.LastRawTime;
                f.PalmVelBody = ch.Features.PalmVelBody;
                if (fresh)
                {
                    double t = ch.HasLast ? Math.Max(st, ch.LastPosTime + 1e-3) : st;
                    if (ch.HasLast)
                    {
                        float sdt = (float)(t - ch.LastPosTime);
                        if (sdt < 0.25f)
                        {
                            Vector3 raw = Vector3.ClampMagnitude((f.PalmPosBody - ch.LastPosBody) / sdt, maxHandSpeed);
                            float a = 1f - Mathf.Exp(-sdt / Mathf.Max(velocitySmoothing, 1e-3f));
                            f.PalmVelBody = Vector3.Lerp(ch.Features.PalmVelBody, raw, a);
                        }
                        else f.PalmVelBody = Vector3.zero;
                    }
                    ch.LastRawTime = st;
                    ch.LastPosTime = t;
                    ch.LastPosBody = f.PalmPosBody;
                    ch.LastFreshAt = now;
                    ch.HasLast = true;
                    ch.NewSample = true;
                    ch.History.Add((float)t, f.PalmPosBody);
                }
                else if (now - ch.LastFreshAt > staleVelocityTime)
                    f.PalmVelBody *= Mathf.Exp(-dt / Mathf.Max(staleVelocityTime, 1e-3f));
                ch.LostSince = -1f;
            }
            else
            {
                f.PalmPosWorld = ch.Features.PalmPosWorld; // keep last known for visuals
                f.PalmPosBody = ch.Features.PalmPosBody;
                f.PalmNormalBody = ch.Features.PalmNormalBody;
                f.PalmVelBody = ch.Features.PalmVelBody * 0.5f; // decays; reused if the hand comes back
                f.Sample.PalmPosition = ch.Features.Sample.PalmPosition;
                f.Sample.PalmRotation = ch.Features.Sample.PalmRotation == default ? Quaternion.identity : ch.Features.Sample.PalmRotation;
                ch.HasLast = false;
                if (ch.LostSince < 0f) ch.LostSince = now;
            }
            ch.Features = f;
        }

        private void UpdateBimanual(BodyFrame body, float now)
        {
            var l = channels[0].Features;
            var r = channels[1].Features;
            var b = new BimanualFeatures { Tracked = l.Tracked && r.Tracked };
            if (b.Tracked)
            {
                Vector3 lr = r.PalmPosWorld - l.PalmPosWorld;
                b.Distance = lr.magnitude;
                Vector3 n = lr.sqrMagnitude > 1e-6f ? lr.normalized : Vector3.right;
                b.PalmsFacing = 0.5f * (Vector3.Dot(l.Sample.PalmNormal, n) + Vector3.Dot(r.Sample.PalmNormal, -n));
                b.MidpointWorld = (l.PalmPosWorld + r.PalmPosWorld) * 0.5f;
                b.MidpointBody = body.ToBodyPoint(b.MidpointWorld);
                if (channels[0].NewSample || channels[1].NewSample)
                {
                    midHistory.Add(now, b.MidpointBody);
                    sepHistory.Add(now, new Vector3(b.Distance, 0f, 0f));
                }
            }
            Both = b;

            // Relation is snapshotted while both hands arm and are still, so the move itself
            // (pulling apart, clapping) does not change what "joined" meant.
            if (!(channels[0].IsArming && channels[1].IsArming))
            {
                CurrentRelation = null;
            }
            else if (b.Tracked && l.Speed < relationSnapshotMaxSpeed && r.Speed < relationSnapshotMaxSpeed)
            {
                BimanualRelationDef best = null;
                float bestScore = 0.5f;
                foreach (var rel in relations)
                {
                    if (rel == null) continue;
                    float s = rel.Score(b);
                    if (s > bestScore) { best = rel; bestScore = s; }
                }
                CurrentRelation = best;
            }
        }

        private void UpdateTrackers(HandChannel ch, float now)
        {
            var f = ch.Features;
            if (!f.Tracked) { ch.StillSince = -1f; ch.HasVelDir = false; ch.CircleDegrees = 0f; return; }

            if (f.Speed < stillSpeed) { if (ch.StillSince < 0f) ch.StillSince = now; }
            else ch.StillSince = -1f;

            // Circle: accumulate the turning of the velocity direction in the frontal plane.
            var v = new Vector2(f.PalmVelBody.x, f.PalmVelBody.y);
            if (v.magnitude > 0.5f)
            {
                Vector2 d = v.normalized;
                if (ch.HasVelDir)
                {
                    float a = Vector2.SignedAngle(ch.LastVelDir, d);
                    if (Mathf.Abs(a) < 90f) ch.CircleDegrees += a;
                }
                ch.LastVelDir = d;
                ch.HasVelDir = true;
                ch.SlowSince = -1f;
            }
            else
            {
                if (ch.SlowSince < 0f) ch.SlowSince = now;
                else if (now - ch.SlowSince > 0.2f) { ch.CircleDegrees = 0f; ch.HasVelDir = false; }
            }
        }

        #endregion

        #region Seal state machine

        private void UpdateState(HandChannel ch, float now, float dt)
        {
            var f = ch.Features;
            bool real = f.Tracked && !f.Sample.Predicted;
            bool settling = real && ch.ReacquiredAt >= 0f && now - ch.ReacquiredAt < reacquirePoseGrace;

            ch.BestPose = null;
            ch.BestScore = 0f;
            ch.SecondScore = 0f;
            if (real)
            {
                foreach (var p in poses)
                {
                    if (p == null || !p.armable) continue;
                    float s = p.Score(f) * f.Confidence;
                    if (s > ch.BestScore) { ch.SecondScore = ch.BestScore; ch.BestScore = s; ch.BestPose = p; }
                    else if (s > ch.SecondScore) ch.SecondScore = s;
                }
            }

            switch (ch.State)
            {
                case HandGestureState.Idle:
                    if (ch.BlockedPose != null)
                    {
                        bool stillIn = ch.BestPose == ch.BlockedPose && ch.BestScore >= poseExitScore;
                        if (stillIn || !real) ch.BlockLeftAt = -1f;
                        else if (ch.BlockLeftAt < 0f) ch.BlockLeftAt = now;
                        else if (now - ch.BlockLeftAt > 0.15f) ch.BlockedPose = null;
                    }
                    if (ClearSeal(ch) && ch.BestPose != ch.BlockedPose) BeginCharge(ch, ch.BestPose, now);
                    break;

                case HandGestureState.Charging:
                {
                    if (!real)
                    {
                        // Short gap: freeze progress instead of dropping the charge.
                        bool expired = !f.Tracked && ch.LostSince >= 0f && now - ch.LostSince > chargingLossGrace;
                        if (expired) SetState(ch, HandGestureState.Idle, now);
                        else ch.StateStart += dt;
                        break;
                    }
                    if (settling) { ch.StateStart += dt; break; }
                    float s = ch.Pose.Score(f) * f.Confidence;
                    if (s < poseExitScore)
                    {
                        if (ClearSeal(ch)) BeginCharge(ch, ch.BestPose, now);
                        else SetState(ch, HandGestureState.Idle, now);
                        break;
                    }
                    ch.ChargeProgress = Mathf.Clamp01((now - ch.StateStart) / Mathf.Max(ch.Pose.holdTime, 0.01f));
                    if (ch.ChargeProgress >= 1f)
                    {
                        SetState(ch, HandGestureState.Charged, now);
                        ch.ChargedAt = now;
                        ch.ChargeProgress = 1f;
                        ch.CircleDegrees = 0f;
                        Charged?.Invoke(ch.Side, ch.Pose);
                    }
                    break;
                }

                case HandGestureState.Charged:
                {
                    if (!real) ch.TimeoutPause += dt;
                    bool fizzle = now - ch.ChargedAt - ch.TimeoutPause > chargeTimeout;
                    if (!f.Tracked)
                    {
                        if (ch.LostSince >= 0f && now - ch.LostSince > trackingLossGrace) fizzle = true;
                    }
                    else if (!real || settling)
                    {
                        ch.PoseLostSince = -1f; // shape is stale or settling: do not judge it
                    }
                    else
                    {
                        float s = ch.Pose.Score(f) * f.Confidence;
                        if (s < poseEnterScore) ch.ShapeOffAt = now;
                        bool hasTransition = ch.Pose.abilities.Exists(x => x != null && x.trigger == TriggerKind.Transition);
                        if (hasTransition) TrackTransitionTarget(ch, f);
                        UpdateHold(ch, f, s, dt);
                        float grace = hasTransition ? Mathf.Max(poseLossGrace, transitionGrace) : poseLossGrace;
                        if (s >= poseExitScore || f.Speed > movingSpeed) ch.PoseLostSince = -1f;
                        else if (ch.PoseLostSince < 0f) ch.PoseLostSince = now;
                        else if (now - ch.PoseLostSince > grace)
                        {
                            fizzle = true;
                            if (hasTransition && logTransitionMisses)
                                Debug.Log($"[HandSpells] Transition miss {ch.Side} {ch.Pose.name}: best target " +
                                          $"{(ch.TransitionBest != null ? ch.TransitionBest.name : "-")} {ch.TransitionBestScore:0.00}/{fireScore:0.00}, " +
                                          $"shape now looks like {(ch.BestPose != null ? ch.BestPose.name : "nothing")} {ch.BestScore:0.00}, confidence {f.Confidence:0.00}");
                        }
                    }
                    if (fizzle)
                    {
                        if (ch.Swinging && logStrokeMisses) LogMiss(ch, f.Tracked ? " (seal fizzled: shape lost)" : " (seal fizzled: tracking lost)");
                        SetState(ch, HandGestureState.Idle, now);
                        Fizzled?.Invoke(ch.Side);
                    }
                    break;
                }

                case HandGestureState.Cooldown:
                    // Remember the latest shape the hand passes through after the cast; it is blocked in Idle.
                    if (real && ch.BestPose != null && ch.BestScore >= poseExitScore) ch.BlockedPose = ch.BestPose;
                    if (now - ch.StateStart > cooldown)
                    {
                        ch.BlockLeftAt = -1f;
                        SetState(ch, HandGestureState.Idle, now);
                    }
                    break;
            }
        }

        private bool ClearSeal(HandChannel ch) =>
            ch.BestPose != null && ch.BestScore >= poseEnterScore && ch.BestScore - ch.SecondScore >= armMargin;

        private void BeginCharge(HandChannel ch, HandPoseDef pose, float now)
        {
            ch.Pose = pose;
            ch.ChargeProgress = 0f;
            SetState(ch, HandGestureState.Charging, now);
            ChargeStarted?.Invoke(ch.Side, pose);
        }

        private static void SetState(HandChannel ch, HandGestureState state, float now)
        {
            ch.State = state;
            ch.StateStart = now;
            ch.PoseLostSince = -1f;
            ch.TimeoutPause = 0f;
            ch.TransitionBest = null;
            ch.TransitionBestScore = 0f;
            ch.HoldTime = 0f;
            ch.HoldBreak = 0f;
            ch.HoldAnchored = false;
            if (state == HandGestureState.Idle || state == HandGestureState.Cooldown)
            {
                ch.ChargeProgress = 0f;
                ch.CircleDegrees = 0f;
                if (state == HandGestureState.Idle) ch.Pose = null;
            }
        }

        #endregion

        #region Ability detection

        private void DetectRelease(float now, BodyFrame body)
        {
            candidates.Clear();
            var L = channels[0];
            var R = channels[1];
            foreach (var ch in channels) TrackSwing(ch, now);

            foreach (var ch in channels)
                if (ch.IsCharged && ch.Features.Tracked)
                    OneHandCandidates(ch, channels[1 - (int)ch.Side], now);

            if (spellBook != null && L.IsCharged && R.IsCharged && L.Features.Tracked && R.Features.Tracked && Both.Tracked)
                foreach (var a in spellBook.twoHandAbilities)
                    if (a != null && a.twoHanded) TwoHandCandidate(a, now);

            debugCandidates.Clear();
            debugCandidates.AddRange(candidates);
            debugCandidates.Sort((a, b) => b.Score.CompareTo(a.Score));
            if (debugCandidates.Count > 5) debugCandidates.RemoveRange(5, debugCandidates.Count - 5);

            Candidate? best = null;
            foreach (var c in candidates)
            {
                if (c.Score < fireScore) continue;
                if (best == null || c.Specificity > best.Value.Specificity ||
                    (c.Specificity == best.Value.Specificity && c.Score > best.Value.Score))
                    best = c;
            }
            if (best != null) Fire(best.Value, now, body);
        }

        private void OneHandCandidates(HandChannel ch, HandChannel other, float now)
        {
            if (ch.Pose == null) return;
            bool otherMoving = other.IsCharged && other.Features.Tracked && other.Features.Speed > otherHandStillSpeed;
            var f = ch.Features;
            // A circle contains up/down/side strokes: once a seal that knows a circle move is
            // clearly circling, its strokes are ignored.
            bool circling = Mathf.Abs(ch.CircleDegrees) > 40f && ch.Pose.abilities.Exists(x => x != null && x.trigger == TriggerKind.Circle);

            foreach (var a in ch.Pose.abilities)
            {
                if (a == null || a.twoHanded || a.technique == null) continue;
                var c = new Candidate
                {
                    Label = $"{ch.Side} {a.displayName}", Ability = a, HandCount = 1, Side = ch.Side,
                    Specificity = a.Specificity, Strength = 1f, DirectionBody = Vector3.forward
                };

                switch (a.trigger)
                {
                    case TriggerKind.Stroke:
                    {
                        if (a.stroke == null || a.stroke.subject != MotionSubject.Hand) continue;
                        if (otherMoving || circling)
                        {
                            if (ch.Swinging) ch.MissNote = otherMoving ? "blocked: other armed hand moving" : "blocked: circling";
                            continue;
                        }
                        var res = ch.History.Evaluate(now, ch.ChargedAt, a.stroke, a.stroke.direction);
                        if (ch.MissLabel == null || res.Score > ch.MissResult.Score)
                        {
                            ch.MissLabel = a.displayName;
                            ch.MissResult = res;
                        }
                        c.Score = res.Score;
                        c.Strength = res.Strength;
                        c.PeakSpeed = res.PeakSpeed;
                        c.Along = res.Along;
                        c.DirectionBody = res.Direction;
                        break;
                    }
                    case TriggerKind.Transition:
                        if (a.transitionTo == null || now - ch.ChargedAt < 0.05f) continue;
                        // Shape is held while predicted, and noisy for a moment after reacquire.
                        if (ch.Predicted || (ch.ReacquiredAt >= 0f && now - ch.ReacquiredAt < 0.1f)) continue;
                        {
                            var ff = f;
                            float target = a.transitionTo.Score(ff) * f.Confidence;
                            float own = ch.Pose.Score(ff) * f.Confidence;
                            // The hand must have left the seal for the target, not just overlap both shapes.
                            c.Score = target >= own + transitionMargin ? target : Mathf.Min(target, fireScore - 0.01f);
                        }
                        c.Strength = 1.3f;
                        break;

                    case TriggerKind.Circle:
                        if (otherMoving) continue;
                        c.Score = Mathf.Clamp01(Mathf.Abs(ch.CircleDegrees) / Mathf.Max(a.circleDegrees, 1f));
                        c.Strength = Mathf.Clamp(0.8f + Mathf.Abs(ch.CircleDegrees) / 600f, 0.8f, 2f);
                        break;

                    case TriggerKind.Hold:
                    {
                        if (other.IsArming) continue; // holding still is how two-hand moves start
                        if (ch.Predicted) continue;
                        // Only a clean hold of the seal's own shape counts: a slow shape change keeps the palm
                        // still but must not fire the Hold move halfway.
                        c.Score = ch.HoldTime >= a.holdTime ? 1f : Mathf.Clamp01(ch.HoldTime / a.holdTime) * 0.7f;
                        break;
                    }

                    default: continue;
                }
                candidates.Add(c);
            }
        }

        private static bool SealOk(HandPoseDef required, HandPoseDef armed) => required == null || required == armed;

        private void TwoHandCandidate(AbilityDef a, float now)
        {
            if (a.technique == null) return;
            var primary = channels[(int)dominantHand];
            var secondary = channels[1 - (int)dominantHand];
            if (!(SealOk(a.seal, primary.Pose) && SealOk(a.secondSeal, secondary.Pose)))
            {
                (primary, secondary) = (secondary, primary);
                if (!(SealOk(a.seal, primary.Pose) && SealOk(a.secondSeal, secondary.Pose))) return;
            }
            if (a.relation != null && CurrentRelation != a.relation) return;

            float since = Mathf.Max(primary.ChargedAt, secondary.ChargedAt);
            var c = new Candidate
            {
                Label = $"2H {a.displayName}", Ability = a, HandCount = 2, Side = primary.Side,
                Specificity = a.Specificity, Strength = 1f, DirectionBody = Vector3.forward
            };

            switch (a.trigger)
            {
                case TriggerKind.Stroke:
                {
                    if (a.stroke == null) return;
                    MotionResult res;
                    if (a.anchorOtherHand)
                    {
                        // One hand draws, the other stays put (bow). Either hand may draw.
                        res = default;
                        float bestScore = -1f;
                        foreach (var mover in channels)
                        {
                            var anchor = channels[1 - (int)mover.Side];
                            var r = mover.History.Evaluate(now, since, a.stroke, a.stroke.direction);
                            float still = anchor.Features.Speed < 0.4f ? 1f : Mathf.Exp(-Mathf.Pow((anchor.Features.Speed - 0.4f) / 0.3f, 2f));
                            r.Score *= still;
                            if (r.Score > bestScore) { bestScore = r.Score; res = r; c.Side = anchor.Side; }
                        }
                    }
                    else if (a.stroke.subject == MotionSubject.Separation)
                    {
                        float sign = Mathf.Sign(a.stroke.direction.x == 0f ? 1f : a.stroke.direction.x);
                        res = sepHistory.Evaluate(now, since, a.stroke, new Vector3(sign, 0f, 0f));
                        res.Direction = Vector3.forward;
                    }
                    else res = midHistory.Evaluate(now, since, a.stroke, a.stroke.direction);

                    c.Score = res.Score;
                    c.Strength = res.Strength;
                    c.PeakSpeed = res.PeakSpeed;
                    c.Along = res.Along;
                    c.DirectionBody = res.Direction.sqrMagnitude > 0f ? res.Direction : Vector3.forward;
                    break;
                }
                case TriggerKind.Contact:
                {
                    if (a.stroke == null) return;
                    var res = sepHistory.Evaluate(now, since, a.stroke, Vector3.left);
                    float over = Mathf.Max(0f, Both.Distance - contactDistance);
                    c.Score = res.Score * Mathf.Exp(-(over / 0.05f) * (over / 0.05f));
                    c.Strength = res.Strength;
                    c.PeakSpeed = res.PeakSpeed;
                    c.Along = res.Along;
                    break;
                }
                case TriggerKind.Circle:
                {
                    float deg = Mathf.Min(Mathf.Abs(primary.CircleDegrees), Mathf.Abs(secondary.CircleDegrees));
                    c.Score = Mathf.Clamp01(deg / Mathf.Max(a.circleDegrees, 1f));
                    c.Strength = Mathf.Clamp(0.8f + deg / 600f, 0.8f, 2f);
                    break;
                }
                default: return; // Transition / Hold are one-hand only for now
            }
            candidates.Add(c);
        }

        private void Fire(Candidate c, float now, BodyFrame body)
        {
            var a = c.Ability;
            var e = new GestureEvent
            {
                Ability = a,
                HandCount = c.HandCount,
                PrimarySide = c.Side,
                Strength = c.Strength,
                Score = c.Score,
                PeakSpeed = c.PeakSpeed,
                Distance = c.Along,
                Time = Time.unscaledTimeAsDouble,
            };

            var primary = channels[(int)c.Side];
            var secondary = channels[1 - (int)c.Side];
            e.PrimaryPose = primary.Pose;
            if (c.HandCount == 2)
            {
                e.SecondaryPose = secondary.Pose;
                e.Relation = CurrentRelation;
                e.OriginWorld = a.anchorOtherHand ? primary.Features.PalmPosWorld : Both.MidpointWorld;
                Finish(primary, now);
                Finish(secondary, now);
            }
            else
            {
                e.OriginWorld = primary.Features.PalmPosWorld;
                Finish(primary, now);
            }

            e.DirectionWorld = a.aim == AimMode.Stroke ? body.ToWorldDir(c.DirectionBody) : GazeDirection(body);
            midHistory.Clear();
            sepHistory.Clear();

            LastEvent = e;
            GestureRecognized?.Invoke(e);
        }

        /// <summary>
        /// A swing starts when a charged hand passes movingSpeed and ends when it slows below stillSpeed.
        /// A swing that ends without firing logs its best stroke attempt.
        /// </summary>
        private void TrackSwing(HandChannel ch, float now)
        {
            if (!ch.IsCharged) { ResetSwing(ch); return; }
            float speed = ch.Features.Speed;
            if (!ch.Swinging)
            {
                if (ch.Features.Tracked && speed > movingSpeed)
                {
                    ResetSwing(ch);
                    ch.Swinging = true;
                }
                return;
            }
            bool ended = !ch.Features.Tracked || speed < stillSpeed;
            if (!ended) return;
            if (logStrokeMisses) LogMiss(ch, ch.Features.Tracked ? "" : " (ended by tracking loss)");
            ResetSwing(ch);
        }

        /// <summary>
        /// Hold progress: accumulates while the palm stays near the hold anchor and the seal shape is roughly
        /// kept. Short breaks (jitter, a missed frame) only pause it; a break longer than holdBreakGrace resets it
        /// and re-anchors. Predicted / settling frames are skipped by the caller (progress frozen).
        /// </summary>
        private void UpdateHold(HandChannel ch, HandFeatures f, float sealScore, float dt)
        {
            if (!ch.HoldAnchored) { ch.HoldAnchor = f.PalmPosBody; ch.HoldAnchored = true; }
            Vector3 d = f.PalmPosBody - ch.HoldAnchor;
            d.z *= 0.5f;
            bool still = d.magnitude <= holdRadius;
            bool shape = sealScore >= holdShapeScore;
            if (still && shape)
            {
                ch.HoldTime += dt;
                ch.HoldBreak = 0f;
                // Let the anchor follow slow drift so a hold is not lost to gradual sag.
                ch.HoldAnchor = Vector3.Lerp(ch.HoldAnchor, f.PalmPosBody, Mathf.Clamp01(dt * 0.5f));
                return;
            }
            ch.HoldBreak += dt;
            if (ch.HoldBreak > holdBreakGrace)
            {
                ch.HoldTime = 0f;
                ch.HoldBreak = 0f;
                ch.HoldAnchor = f.PalmPosBody;
            }
        }

        private void TrackTransitionTarget(HandChannel ch, HandFeatures f)
        {
            foreach (var a in ch.Pose.abilities)
            {
                if (a == null || a.trigger != TriggerKind.Transition || a.transitionTo == null) continue;
                float sc = a.transitionTo.Score(f) * f.Confidence;
                if (sc > ch.TransitionBestScore) { ch.TransitionBestScore = sc; ch.TransitionBest = a.transitionTo; }
            }
        }

        private void LogMiss(HandChannel ch, string extra)
        {
            var r = ch.MissResult;
            string pose = ch.Pose != null ? ch.Pose.displayName : "?";
            string head = $"[HandSpells] Swing miss {ch.Side} {pose}: ";
            string body = ch.MissLabel == null
                ? "no stroke evaluated"
                : $"best {ch.MissLabel} score {r.Score:0.00}/{fireScore:0.00} = dir {r.DirScore:0.00} (angle {r.Angle:0}°) " +
                  $"x dist {r.DistScore:0.00} ({r.Along:0.00} m) x speed {r.SpeedScore:0.00} (peak {r.PeakSpeed:0.0} m/s)";
            Debug.Log($"{head}{body}; source {ch.SampleRate:0} Hz, predicted frames {ch.PredictedFrames}" +
                      (ch.MissNote != null ? $", {ch.MissNote}" : "") + extra);
        }

        private static void ResetSwing(HandChannel ch)
        {
            ch.Swinging = false;
            ch.MissLabel = null;
            ch.MissResult = default;
            ch.MissNote = null;
            ch.PredictedFrames = 0;
        }

        private void Finish(HandChannel ch, float now)
        {
            ResetSwing(ch);
            ch.BlockedPose = null;
            SetState(ch, HandGestureState.Cooldown, now);
            ch.History.Clear();
        }

        /// <summary>Head forward, pitch limited so a slightly lowered head still shoots ahead.</summary>
        private Vector3 GazeDirection(BodyFrame body)
        {
            Vector3 g = hub.Head != null ? hub.Head.forward : body.ToWorldDir(Vector3.forward);
            g.y = Mathf.Clamp(g.y, -0.1f, 0.45f);
            return g.normalized;
        }

        #endregion
    }
}
