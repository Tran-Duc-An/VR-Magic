#if HANDSPELLS_XR_HANDS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Real hand tracking through com.unity.xr.hands (Meta Quest via OpenXR, or the XRI Device
    /// Simulator's simulated hands). Converts the 26-joint skeleton into a HandSample:
    /// palm pose + per-finger curl.
    ///
    /// XR Hands joint poses are in tracking (session) space, the same space as the HMD camera's
    /// local pose, so they are transformed by the camera's parent ("Camera Offset") unless
    /// trackingSpace is set explicitly.
    /// </summary>
    public class XRHandsSource : MonoBehaviour, IHandSource
    {
        [Tooltip("Transform that XR Hands poses are relative to. Defaults to Camera.main's parent.")]
        [SerializeField] private Transform trackingSpace;

        [Tooltip("Total bend (degrees) across a finger's joints that counts as fully curled.")]
        [SerializeField] private float fingerFullCurlDegrees = 220f;
        [SerializeField] private float thumbFullCurlDegrees = 100f;

        private XRHandSubsystem subsystem;
        private static readonly List<XRHandSubsystem> Found = new List<XRHandSubsystem>();

        private static readonly XRHandJointID[][] FingerChains =
        {
            new[] { XRHandJointID.ThumbMetacarpal, XRHandJointID.ThumbProximal, XRHandJointID.ThumbDistal, XRHandJointID.ThumbTip },
            new[] { XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, XRHandJointID.IndexTip },
            new[] { XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip },
            new[] { XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, XRHandJointID.RingTip },
            new[] { XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, XRHandJointID.LittleTip },
        };

        private readonly Vector3[] chain = new Vector3[5];

        public string SourceName => "XR Hands";

        private void Update()
        {
            if (subsystem != null && subsystem.running) return;
            subsystem = null;
            Found.Clear();
            SubsystemManager.GetSubsystems(Found);
            foreach (var s in Found)
                if (s.running) { subsystem = s; break; }
        }

        public bool TryGetHand(HandSide side, out HandSample sample)
        {
            sample = HandSample.Untracked(SourceName);
            if (!isActiveAndEnabled || subsystem == null || !subsystem.running) return false;

            XRHand hand = side == HandSide.Left ? subsystem.leftHand : subsystem.rightHand;
            if (!hand.isTracked) return false;
            if (!hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm)) return false;

            Transform space = ResolveSpace();
            Vector3 ToWorld(Vector3 p) => space != null ? space.TransformPoint(p) : p;

            sample.Tracked = true;
            sample.Confidence = 1f; // XR Hands exposes no per-hand confidence; fusion refines this later.
            sample.Time = Time.unscaledTimeAsDouble;
            sample.PalmPosition = ToWorld(palm.position);
            sample.PalmRotation = space != null ? space.rotation * palm.rotation : palm.rotation;

            for (int f = 0; f < 5; f++)
            {
                var ids = FingerChains[f];
                bool ok = true;
                for (int j = 0; j < ids.Length; j++)
                {
                    if (!hand.GetJoint(ids[j]).TryGetPose(out Pose jp)) { ok = false; break; }
                    chain[j] = jp.position; // curl is rotation-invariant, so tracking space is fine
                }
                if (!ok) continue;

                float bend = 0f;
                for (int j = 0; j < ids.Length - 2; j++)
                {
                    Vector3 a = chain[j + 1] - chain[j];
                    Vector3 b = chain[j + 2] - chain[j + 1];
                    bend += Vector3.Angle(a, b);
                }
                float full = f == 0 ? thumbFullCurlDegrees : fingerFullCurlDegrees;
                sample.SetCurl(f, bend / full);
            }
            return true;
        }

        private Transform ResolveSpace()
        {
            if (trackingSpace != null) return trackingSpace;
            var cam = Camera.main;
            return cam != null ? cam.transform.parent : null;
        }
    }
}
#endif
