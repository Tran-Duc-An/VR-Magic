using NUnit.Framework;
using UnityEngine;

namespace CyclingToWalking.HandSpells.Tests
{
    public class WebcamLandmarkTests
    {
        /// <summary>
        /// A flat, open right hand in Unity camera-local space: palm facing -Y (down), fingers +Z,
        /// pinky toward +X. Returned in camera convention (y down), metric, centered near the palm.
        /// </summary>
        private static Vector3[] FlatRightHandCv(float curlBendDeg = 0f)
        {
            var local = new Vector3[HandLandmarkFrame.Count];
            local[HandLandmarkFrame.Wrist] = new Vector3(0f, 0f, -0.04f);
            float[] baseX = { -0.035f, -0.025f, 0f, 0.02f, 0.04f };
            float[] len = { 0.03f, 0.04f, 0.045f, 0.04f, 0.03f };
            for (int f = 0; f < 5; f++)
            {
                int[] chain = HandLandmarkFrame.FingerChains[f];
                int start = f == 0 ? 0 : 1; // finger chains start at the wrist, the thumb at CMC
                Vector3 p = new Vector3(baseX[f], 0f, f == 0 ? -0.02f : 0.04f);
                // Fingers continue the wrist -> MCP line, so a straight finger has no bend at the MCP.
                Vector3 dir = f == 0 ? Vector3.forward : (p - local[HandLandmarkFrame.Wrist]).normalized;
                for (int j = start; j < chain.Length; j++)
                {
                    local[chain[j]] = p;
                    dir = Quaternion.AngleAxis(curlBendDeg, Vector3.right) * dir; // bend toward the palm (-Y)
                    p += dir * len[f] * 0.5f;
                }
            }
            var cv = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++) cv[i] = new Vector3(local[i].x, -local[i].y, local[i].z);
            return cv;
        }

        [Test]
        public void SolveTranslation_RecoversKnownOffset()
        {
            Vector3[] world = FlatRightHandCv();
            // Tilt the hand toward the camera so depth varies across landmarks.
            for (int i = 0; i < world.Length; i++) world[i] = Quaternion.Euler(-60f, 20f, 0f) * world[i];

            Vector3 truth = new Vector3(0.07f, 0.03f, 0.55f);
            Vector2 focal = LandmarkHandConverter.NormalizedFocal(65f, 4f / 3f);
            var image = new Vector2[world.Length];
            for (int i = 0; i < world.Length; i++)
            {
                Vector3 p = world[i] + truth;
                image[i] = new Vector2(0.5f + focal.x * p.x / p.z, 0.5f + focal.y * p.y / p.z);
            }

            Assert.IsTrue(LandmarkHandConverter.SolveTranslation(image, world, focal, out Vector3 t));
            Assert.That(Vector3.Distance(t, truth), Is.LessThan(0.005f), $"got {t}");
        }

        [Test]
        public void PalmRotation_FlatRightHandPalmDown_IsIdentity()
        {
            Quaternion q = LandmarkHandConverter.PalmRotationLocal(FlatRightHandCv(), isRight: true);
            Assert.That(Quaternion.Angle(q, Quaternion.identity), Is.LessThan(2f), $"got {q.eulerAngles}");
        }

        [Test]
        public void PalmRotation_MirroredLeftHand_PalmStillDown()
        {
            Vector3[] right = FlatRightHandCv();
            var left = new Vector3[right.Length];
            for (int i = 0; i < right.Length; i++) left[i] = new Vector3(-right[i].x, right[i].y, right[i].z);
            Quaternion q = LandmarkHandConverter.PalmRotationLocal(left, isRight: false);
            Assert.That(Vector3.Angle(q * Vector3.down, Vector3.down), Is.LessThan(2f));
            Assert.That(Vector3.Angle(q * Vector3.forward, Vector3.forward), Is.LessThan(2f));
        }

        [Test]
        public void Curls_StraightIsZero_BentIsHigh()
        {
            var curls = new float[5];
            LandmarkHandConverter.ComputeCurls(FlatRightHandCv(), curls);
            for (int f = 0; f < 5; f++) Assert.That(curls[f], Is.LessThan(0.05f), $"finger {f} straight");

            LandmarkHandConverter.ComputeCurls(FlatRightHandCv(70f), curls);
            for (int f = 1; f < 5; f++) Assert.That(curls[f], Is.GreaterThan(0.75f), $"finger {f} curled"); // splayed fingers bend < 70 deg about +X
        }

        [Test]
        public void TryConvert_PlacesHandInFrontOfCamera()
        {
            Vector3[] world = FlatRightHandCv();
            var frame = new HandLandmarkFrame { Presence = 0.9f };
            Vector3 truth = new Vector3(0f, 0f, 0.5f);
            Vector2 focal = LandmarkHandConverter.NormalizedFocal(65f, 4f / 3f);
            for (int i = 0; i < world.Length; i++)
            {
                frame.World[i] = world[i];
                Vector3 p = world[i] + truth;
                frame.Image[i] = new Vector2(0.5f + focal.x * p.x / p.z, 0.5f + focal.y * p.y / p.z);
            }

            // Camera at the origin looking down world -Z (toward a player standing at -Z).
            Quaternion camRot = Quaternion.Euler(0f, 180f, 0f);
            Assert.IsTrue(LandmarkHandConverter.TryConvert(frame, true, 65f, 4f / 3f, Vector3.zero, camRot, 1f,
                out HandSample s, "test"));
            Assert.IsTrue(s.Tracked);
            Assert.That(s.PalmPosition.z, Is.LessThan(-0.4f).And.GreaterThan(-0.6f), $"got {s.PalmPosition}");
            Assert.That(s.Confidence, Is.EqualTo(0.9f).Within(1e-4f));
        }

        [Test]
        public void PalmAnchors_192_Has2016()
        {
            Assert.AreEqual(2016, PalmDetection.BuildAnchors(192).Length);
        }

        [Test]
        public void Roi_UprightHand_HasZeroRotation_AndShiftsTowardFingers()
        {
            var palm = new PalmDetection.Palm
            {
                Score = 0.9f,
                Center = new Vector2(96f, 96f),
                BoxSize = new Vector2(40f, 40f),
                Keypoints = new Vector2[7]
            };
            palm.Keypoints[0] = new Vector2(96f, 116f); // wrist below
            palm.Keypoints[2] = new Vector2(96f, 76f);  // middle MCP above (y down)

            HandRoi roi = PalmDetection.ToRoi(palm, 1f, Vector2.zero);
            Assert.That(Mathf.Abs(roi.Rotation), Is.LessThan(1e-4f));
            Assert.That(roi.Center.y, Is.LessThan(96f));
            Assert.That(roi.Size, Is.EqualTo(40f * 2.6f).Within(1e-3f));

            // Hand pointing right: ROI "up" must map to image +x.
            palm.Keypoints[2] = new Vector2(136f, 116f);
            roi = PalmDetection.ToRoi(palm, 1f, Vector2.zero);
            Vector2 upInImage = roi.ToImage(0.5f, 0f) - roi.ToImage(0.5f, 0.5f);
            Assert.That(upInImage.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(upInImage.y), Is.LessThan(1e-3f));
        }

        [Test]
        public void OneEuro_ConvergesOnStillInput()
        {
            var f = new OneEuroFilter();
            Vector3 v = Vector3.zero;
            f.Filter(Vector3.zero, 0.0);
            for (int i = 1; i <= 60; i++) v = f.Filter(Vector3.one, i / 30.0);
            Assert.That(Vector3.Distance(v, Vector3.one), Is.LessThan(0.01f));
        }
    }
}
