using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if HANDSPELLS_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Fake two-hand source for testing the whole spell pipeline without a headset.
    /// Produces HandSample exactly like a real source would: palm pose in front of the camera,
    /// finger curls blending between preset seals, and fast scripted swings for motions.
    ///
    /// Keyboard (Input System):
    ///   Q / E      toggle which hand(s) the next command drives (left / right)
    ///   0..9       seal: 0 Relaxed, 1 Fist, 2 Open Palm, 3 Sword, 4 Palm Up, 5 Palm Down, 6 Pinch,
    ///              7 Claw, 8 Gun, 9 Open Hand (transition target)
    ///   F push forward · U swing up · J sweep left · L sweep right · G slam down · B pull back
    ///   O separate hands · P bring hands together (clap) · C circle · V press down slowly · H flick up
    ///   K toggle joined hands
    ///   T toggle tracking loss on selected hands · Space run auto demo
    /// An on-screen panel offers the same controls.
    /// </summary>
    public class SimulatedHandSource : MonoBehaviour, IHandSource
    {
        public enum SimPalm { Inward, Forward, Up, Down }

        public enum SimMotion
        {
            PushForward, SwingUp, SweepLeft, SweepRight, SlamDown, PullBack, SeparateApart, BringTogether,
            Circle, PressDown, Flick,
            /// <summary>Change to the Open Hand shape (fist → open, pinch → open).</summary>
            OpenHand,
            /// <summary>Turn the palm down while slamming (palm up → quake).</summary>
            FlipSlam,
            /// <summary>Right hand draws back, left stays (bow).</summary>
            Bow,
            /// <summary>Do nothing: keep holding the seal.</summary>
            Hold
        }

        [Serializable]
        public class SimPose
        {
            public string name;
            public float[] curls = new float[5];
            public SimPalm palm;

            public SimPose(string name, SimPalm palm, params float[] curls)
            {
                this.name = name;
                this.palm = palm;
                this.curls = curls;
            }
        }

        private class SimHand
        {
            public readonly float[] curls = new float[5];
            public readonly float[] targetCurls = new float[5];
            public Quaternion palmBody = Quaternion.identity;
            public Quaternion targetPalmBody = Quaternion.identity;
            public Vector3 motionOffset;
            public float restX;
            public Coroutine motion;
            public int poseIndex;
            public bool selected;
        }

        [SerializeField] private Transform head;
        [SerializeField] private HandTrackingHub hub;
        [Tooltip("Right-hand rest position relative to the head (body frame). Left is mirrored.")]
        [SerializeField] private Vector3 restOffsetRight = new Vector3(0.22f, -0.3f, 0.38f);
        [SerializeField] private float joinedHalfWidth = 0.06f;
        [SerializeField] private float poseLerpSpeed = 14f;
        [SerializeField] private float motionOutTime = 0.22f;
        [SerializeField] private float motionHoldTime = 0.2f;
        [SerializeField] private float motionReturnTime = 0.55f;
        [SerializeField] private bool enableKeyboard = true;
        [Tooltip("Report no hands until a simulator key/button is used, so this can stay enabled next to a webcam or " +
                 "headset source without overriding it (it always reports confidence 1). Backquote (`) hands control back.")]
        [SerializeField] private bool waitForInput = true;
        private bool engaged;
        public bool Engaged => engaged || !waitForInput;
        public bool showControlPanel = true;

        [SerializeField] private List<SimPose> poses = new List<SimPose>();

        private readonly SimHand[] hands = { new SimHand(), new SimHand() };
        private Coroutine demo;

        public string SourceName => "Simulator";
        public bool HandsJoined { get; set; }
        public IReadOnlyList<SimPose> Poses => poses;
        public bool IsSelected(HandSide side) => hands[(int)side].selected;
        public int PoseIndexOf(HandSide side) => hands[(int)side].poseIndex;
        public bool DemoRunning => demo != null;

        private void Reset() => poses = DefaultPoses();

        private void Awake()
        {
            if (poses == null || poses.Count < DefaultPoses().Count) poses = DefaultPoses();
            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (hub == null) hub = FindAnyObjectByType<HandTrackingHub>();

            hands[(int)HandSide.Right].selected = true;
            for (int s = 0; s < 2; s++)
            {
                hands[s].restX = RestX((HandSide)s);
                ApplyPose((HandSide)s, 0, instant: true);
            }
        }

        public static List<SimPose> DefaultPoses() => new List<SimPose>
        {
            //                                     Thumb Index Middle Ring Pinky
            new SimPose("Relaxed",   SimPalm.Inward,  0.30f, 0.70f, 0.40f, 0.45f, 0.50f), // scores < 0.4 on every seal (0.45/0.5/0.55 read as Gun)
            new SimPose("Fist",      SimPalm.Inward,  0.80f, 0.95f, 0.95f, 0.95f, 0.95f),
            new SimPose("Open Palm", SimPalm.Forward, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f),
            new SimPose("Sword",     SimPalm.Inward,  0.85f, 0.05f, 0.05f, 0.95f, 0.95f),
            new SimPose("Palm Up",   SimPalm.Up,      0.05f, 0.05f, 0.05f, 0.05f, 0.05f),
            new SimPose("Palm Down", SimPalm.Down,    0.05f, 0.05f, 0.05f, 0.05f, 0.05f),
            new SimPose("Pinch",     SimPalm.Inward,  0.60f, 0.60f, 0.10f, 0.10f, 0.10f),
            new SimPose("Claw",      SimPalm.Forward, 0.50f, 0.55f, 0.55f, 0.55f, 0.55f),
            new SimPose("Gun",       SimPalm.Inward,  0.05f, 0.05f, 0.95f, 0.95f, 0.95f),
            new SimPose("Open Hand", SimPalm.Inward,  0.00f, 0.00f, 0.00f, 0.00f, 0.00f),
        };

        public const int OpenHandPose = 9, PalmDownPose = 5;

        #region IHandSource

        public bool TryGetHand(HandSide side, out HandSample sample)
        {
            if (!isActiveAndEnabled || !Engaged)
            {
                sample = HandSample.Untracked(SourceName);
                return false;
            }

            var body = BodyFrame.FromHead(head);
            var h = hands[(int)side];
            Vector3 rest = new Vector3(h.restX, restOffsetRight.y, restOffsetRight.z);

            sample = new HandSample
            {
                Tracked = true,
                Confidence = 1f,
                Time = Time.unscaledTimeAsDouble,
                PalmPosition = body.ToWorldPoint(rest + h.motionOffset),
                PalmRotation = body.Rotation * h.palmBody,
                SourceName = SourceName
            };
            for (int f = 0; f < 5; f++) sample.SetCurl(f, h.curls[f]);
            return true;
        }

        #endregion

        #region Public control API (keyboard, GUI, demo and editor tooling all go through here)

        public void SetSelected(HandSide side, bool selected) => hands[(int)side].selected = selected;

        public void SetPoseOnSelected(int poseIndex)
        {
            engaged = true;
            for (int s = 0; s < 2; s++)
                if (hands[s].selected) ApplyPose((HandSide)s, poseIndex, false);
        }

        public void ApplyPose(HandSide side, int poseIndex, bool instant)
        {
            poseIndex = Mathf.Clamp(poseIndex, 0, poses.Count - 1);
            var h = hands[(int)side];
            var p = poses[poseIndex];
            h.poseIndex = poseIndex;
            for (int f = 0; f < 5; f++) h.targetCurls[f] = p.curls[f];
            h.targetPalmBody = PalmRotationFor(p.palm, side);
            if (instant)
            {
                for (int f = 0; f < 5; f++) h.curls[f] = h.targetCurls[f];
                h.palmBody = h.targetPalmBody;
            }
        }

        public void PlayMotionOnSelected(SimMotion motion)
        {
            engaged = true;
            bool twoHandMotion = motion == SimMotion.SeparateApart || motion == SimMotion.BringTogether;
            if (motion == SimMotion.Bow) { PlayMotion(HandSide.Right, SimMotion.PullBack); return; }
            for (int s = 0; s < 2; s++)
            {
                if (!hands[s].selected && !twoHandMotion) continue;
                PlayMotion((HandSide)s, motion);
            }
        }

        public void PlayMotion(HandSide side, SimMotion motion)
        {
            var h = hands[(int)side];
            switch (motion)
            {
                case SimMotion.Hold: return;
                case SimMotion.OpenHand: ApplyPose(side, OpenHandPose, false); return;
                case SimMotion.FlipSlam: ApplyPose(side, PalmDownPose, false); break;
            }
            if (h.motion != null) StopCoroutine(h.motion);
            if (motion == SimMotion.Circle) { h.motion = StartCoroutine(CircleRoutine(h, side)); return; }
            float outTime = motion == SimMotion.PressDown ? 0.65f : motion == SimMotion.Flick ? 0.11f : motionOutTime;
            h.motion = StartCoroutine(MotionRoutine(h, MotionTarget(side, motion), MotionBulge(motion), outTime));
        }

        public void ToggleLossOnSelected()
        {
            if (hub == null) return;
            if (hands[0].selected) hub.simulateLossLeft = !hub.simulateLossLeft;
            if (hands[1].selected) hub.simulateLossRight = !hub.simulateLossRight;
        }

        /// <summary>Hold seals long enough to charge, then perform the motion. Pose index -1 = hand not used.</summary>
        public void CastCombo(int poseLeft, int poseRight, SimMotion motion, bool joined = false)
        {
            engaged = true;
            StartCoroutine(CastRoutine(poseLeft, poseRight, motion, joined));
        }

        /// <summary>Same, but first sets the hands' elements by display name (null = keep).</summary>
        public void CastCombo(int poseLeft, int poseRight, SimMotion motion, bool joined, string elementLeft, string elementRight)
        {
            engaged = true;
            SetElements(elementLeft, elementRight);
            StartCoroutine(CastRoutine(poseLeft, poseRight, motion, joined));
        }

        public void SetElements(string left, string right)
        {
            var loadout = FindAnyObjectByType<HandLoadout>();
            if (loadout == null) return;
            if (!string.IsNullOrEmpty(left)) { var e = loadout.Find(left); if (e != null) loadout.Set(HandSide.Left, e); }
            if (!string.IsNullOrEmpty(right)) { var e = loadout.Find(right); if (e != null) loadout.Set(HandSide.Right, e); }
        }

        public void StartDemo()
        {
            engaged = true;
            if (demo != null) StopCoroutine(demo);
            demo = StartCoroutine(DemoRoutine());
        }

        public void StopDemo()
        {
            if (demo != null) StopCoroutine(demo);
            demo = null;
        }

        #endregion

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-poseLerpSpeed * dt);
            for (int s = 0; s < 2; s++)
            {
                var h = hands[s];
                for (int f = 0; f < 5; f++) h.curls[f] = Mathf.Lerp(h.curls[f], h.targetCurls[f], k);
                h.palmBody = Quaternion.Slerp(h.palmBody, h.targetPalmBody, k);
                h.restX = Mathf.Lerp(h.restX, RestX((HandSide)s), k);
            }

            if (enableKeyboard) HandleKeyboard();
        }

        private float RestX(HandSide side)
        {
            float x = HandsJoined ? joinedHalfWidth : restOffsetRight.x;
            return side == HandSide.Left ? -x : x;
        }

        private static Quaternion PalmRotationFor(SimPalm palm, HandSide side)
        {
            // Palm normal = rotation * down (see HandSample conventions).
            switch (palm)
            {
                case SimPalm.Forward: return Quaternion.LookRotation(Vector3.up, Vector3.back);
                case SimPalm.Up: return Quaternion.LookRotation(Vector3.forward, Vector3.down);
                case SimPalm.Down: return Quaternion.LookRotation(Vector3.forward, Vector3.up);
                default: // Inward: palm faces the body midline
                    return Quaternion.LookRotation(Vector3.forward, side == HandSide.Left ? Vector3.left : Vector3.right);
            }
        }

        private Vector3 MotionTarget(HandSide side, SimMotion motion)
        {
            float sign = side == HandSide.Left ? -1f : 1f;
            switch (motion)
            {
                case SimMotion.PushForward: return new Vector3(0f, 0.05f, 0.45f);
                case SimMotion.SwingUp: return new Vector3(0f, 0.6f, 0.05f);
                case SimMotion.SweepLeft: return new Vector3(-0.65f, 0f, 0.05f);
                case SimMotion.SweepRight: return new Vector3(0.65f, 0f, 0.05f);
                case SimMotion.SlamDown:
                case SimMotion.FlipSlam: return new Vector3(0f, -0.45f, 0.1f);
                case SimMotion.PressDown: return new Vector3(0f, -0.3f, 0.03f);
                case SimMotion.Flick: return new Vector3(0f, 0.28f, 0.06f);
                case SimMotion.PullBack: return new Vector3(0f, 0f, -0.3f);
                case SimMotion.SeparateApart: return new Vector3(0.32f * sign, 0.02f, 0f);
                case SimMotion.BringTogether:
                    return new Vector3(-(Mathf.Abs(hands[(int)side].restX) - 0.04f) * sign, 0f, 0f);
                default: return Vector3.zero;
            }
        }

        private static Vector3 MotionBulge(SimMotion motion)
        {
            switch (motion)
            {
                case SimMotion.SweepLeft:
                case SimMotion.SweepRight: return new Vector3(0f, 0.02f, 0.15f);
                case SimMotion.SwingUp: return new Vector3(0f, 0f, 0.12f);
                default: return Vector3.zero;
            }
        }

        private IEnumerator CircleRoutine(SimHand h, HandSide side)
        {
            // ~1.3 turns in the frontal plane, radius 15 cm, mirrored for the left hand.
            const float radius = 0.15f, turns = 1.3f, duration = 0.75f;
            float dirSign = side == HandSide.Left ? -1f : 1f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float a = t / duration * turns * Mathf.PI * 2f;
                h.motionOffset = new Vector3((1f - Mathf.Cos(a)) * radius * dirSign, Mathf.Sin(a) * radius, 0f);
                yield return null;
            }
            for (float t = 0f; t < motionReturnTime; t += Time.unscaledDeltaTime)
            {
                h.motionOffset = Vector3.Lerp(h.motionOffset, Vector3.zero, t / motionReturnTime);
                yield return null;
            }
            h.motionOffset = Vector3.zero;
            h.motion = null;
        }

        private IEnumerator MotionRoutine(SimHand h, Vector3 target, Vector3 bulge, float outTime)
        {
            Vector3 start = h.motionOffset;
            for (float t = 0f; t < outTime; t += Time.unscaledDeltaTime)
            {
                float u = t / outTime;
                float e = 1f - Mathf.Pow(1f - u, 3f); // ease-out: fast start like a real swing
                h.motionOffset = Vector3.LerpUnclamped(start, target, e) + bulge * Mathf.Sin(Mathf.PI * e);
                yield return null;
            }
            h.motionOffset = target;

            yield return new WaitForSecondsRealtime(motionHoldTime);

            for (float t = 0f; t < motionReturnTime; t += Time.unscaledDeltaTime)
            {
                float u = t / motionReturnTime;
                h.motionOffset = Vector3.Lerp(target, Vector3.zero, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }
            h.motionOffset = Vector3.zero;
            h.motion = null;
        }

        private IEnumerator CastRoutine(int poseLeft, int poseRight, SimMotion motion, bool joined)
        {
            hands[0].selected = poseLeft >= 0;
            hands[1].selected = poseRight >= 0;
            HandsJoined = joined;
            if (poseLeft >= 0) ApplyPose(HandSide.Left, poseLeft, false);
            if (poseRight >= 0) ApplyPose(HandSide.Right, poseRight, false);

            yield return new WaitForSecondsRealtime(1.0f); // hold the seal until it arms (circle complete); earlier motion is ignored
            PlayMotionOnSelected(motion);
            float wait = motion == SimMotion.Hold ? 2.4f
                : motion == SimMotion.Circle ? 0.9f
                : motion == SimMotion.PressDown ? 0.9f
                : motionOutTime + motionHoldTime + 0.2f;
            yield return new WaitForSecondsRealtime(wait);

            ApplyPose(HandSide.Left, 0, false);
            ApplyPose(HandSide.Right, 0, false);
            HandsJoined = false;
        }

        private IEnumerator DemoRoutine()
        {
            // Same seal + motion, different elements → different behavior; same element on both
            // hands → amplified; different → fusion.
            var steps = new (int l, int r, SimMotion m, bool joined, string el, string er)[]
            {
                (-1, 1, SimMotion.PushForward, false, null, "Fire"),      // Fire Bolt (explodes, burns)
                (-1, 1, SimMotion.PushForward, false, null, "Water"),     // Water Bolt (arcs, wets)
                (-1, 3, SimMotion.PushForward, false, null, "Lightning"), // Lightning Lance (chains, shocks wet target)
                (-1, 3, SimMotion.SweepLeft, false, null, "Wind"),        // Wind Blade
                (-1, 4, SimMotion.SwingUp, false, null, "Earth"),         // Earth Rise (rock wall)
                (-1, 5, SimMotion.Circle, false, null, "Water"),          // Water Vortex
                (-1, 6, SimMotion.PullBack, false, null, "Light"),        // Light Arrow (homing)
                (-1, 1, SimMotion.OpenHand, false, null, "Fire"),         // Fire Nova
                (1, 1, SimMotion.BringTogether, false, "Fire", "Fire"),   // Fire Detonate II
                (4, 4, SimMotion.BringTogether, false, "Earth", "Earth"),  // Earth Crush II
                (2, 2, SimMotion.PushForward, true, "Fire", "Water"),     // Steam Beam (fusion)
                (5, 5, SimMotion.Circle, false, "Wind", "Lightning"),     // Tempest Storm (fusion)
                (2, 2, SimMotion.SeparateApart, false, "Light", "Light"), // Light Dome II
            };

            foreach (var s in steps)
            {
                SetElements(s.el, s.er);
                yield return CastRoutine(s.l, s.r, s.m, s.joined);
                yield return new WaitForSecondsRealtime(1.8f);
            }
            demo = null;
        }

        private void HandleKeyboard()
        {
#if HANDSPELLS_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.backquoteKey.wasPressedThisFrame && waitForInput) { engaged = false; StopDemo(); }
            if (kb.qKey.wasPressedThisFrame) hands[0].selected = !hands[0].selected;
            if (kb.eKey.wasPressedThisFrame) hands[1].selected = !hands[1].selected;

            Key[] digits = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < Mathf.Min(digits.Length, poses.Count); i++)
                if (kb[digits[i]].wasPressedThisFrame) SetPoseOnSelected(i);

            if (kb.fKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.PushForward);
            if (kb.uKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.SwingUp);
            if (kb.jKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.SweepLeft);
            if (kb.lKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.SweepRight);
            if (kb.gKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.SlamDown);
            if (kb.bKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.PullBack);
            if (kb.oKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.SeparateApart);
            if (kb.pKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.BringTogether);
            if (kb.cKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.Circle);
            if (kb.vKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.PressDown);
            if (kb.hKey.wasPressedThisFrame) PlayMotionOnSelected(SimMotion.Flick);
            if (kb.kKey.wasPressedThisFrame) HandsJoined = !HandsJoined;
            if (kb.tKey.wasPressedThisFrame) ToggleLossOnSelected();
            if (kb.spaceKey.wasPressedThisFrame)
            {
                if (demo != null) StopDemo(); else StartDemo();
            }
#endif
        }

        #region On-screen control panel

        private Vector2 scroll;

        private void OnGUI()
        {
            if (!showControlPanel) return;

            const float w = 250f;
            GUILayout.BeginArea(new Rect(Screen.width - w - 10f, 10f, w, Screen.height - 20f), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("<b>Hand Simulator</b>", Rich());
            GUILayout.Label(Engaged ? "Driving the hands (` = give back)" : "Idle: press a seal key (1-9) to take over", Rich());

            GUILayout.BeginHorizontal();
            hands[0].selected = GUILayout.Toggle(hands[0].selected, " Left (Q)");
            hands[1].selected = GUILayout.Toggle(hands[1].selected, " Right (E)");
            GUILayout.EndHorizontal();

            GUILayout.Label("Seal (0-9)");
            for (int i = 0; i < poses.Count; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(i + 2, poses.Count); j++)
                    if (GUILayout.Button($"{j} {poses[j].name}")) SetPoseOnSelected(j);
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("Motion");
            MotionRow(("F Push", SimMotion.PushForward), ("U Up", SimMotion.SwingUp));
            MotionRow(("J Sweep L", SimMotion.SweepLeft), ("L Sweep R", SimMotion.SweepRight));
            MotionRow(("G Slam", SimMotion.SlamDown), ("B Pull", SimMotion.PullBack));
            MotionRow(("O Apart", SimMotion.SeparateApart), ("P Clap", SimMotion.BringTogether));
            MotionRow(("C Circle", SimMotion.Circle), ("V Press", SimMotion.PressDown));
            MotionRow(("H Flick", SimMotion.Flick), ("Flip+Slam", SimMotion.FlipSlam));
            MotionRow(("Open hand", SimMotion.OpenHand), ("Bow (R draws)", SimMotion.Bow));

            HandsJoined = GUILayout.Toggle(HandsJoined, " Hands joined (K)");
            if (hub != null)
            {
                hub.simulateLossLeft = GUILayout.Toggle(hub.simulateLossLeft, " Lose tracking: Left");
                hub.simulateLossRight = GUILayout.Toggle(hub.simulateLossRight, " Lose tracking: Right");
            }

            if (GUILayout.Button(demo != null ? "Stop demo (Space)" : "Run demo (Space)"))
            {
                if (demo != null) StopDemo(); else StartDemo();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void MotionRow((string label, SimMotion m) a, (string label, SimMotion m) b)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(a.label)) PlayMotionOnSelected(a.m);
            if (GUILayout.Button(b.label)) PlayMotionOnSelected(b.m);
            GUILayout.EndHorizontal();
        }

        private static GUIStyle richStyle;

        internal static GUIStyle Rich()
        {
            if (richStyle == null) richStyle = new GUIStyle(GUI.skin.label) { richText = true };
            return richStyle;
        }

        #endregion
    }
}
