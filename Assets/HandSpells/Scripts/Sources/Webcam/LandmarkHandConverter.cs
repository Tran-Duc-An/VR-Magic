using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>
    /// Pure math: MediaPipe landmarks (camera convention, +y down) -> HandSample pieces.
    /// No MonoBehaviour state, so it is unit-tested directly.
    ///
    /// "Camera local" below means Unity's convention in the camera's own frame: +x right, +y UP, +z away
    /// from the camera, i.e. OpenCV (x, y, z) -> (x, -y, z).
    /// </summary>
    public static class LandmarkHandConverter
    {
        public const float DefaultFingerFullCurlDegrees = 220f;
        public const float DefaultThumbFullCurlDegrees = 100f;
        public const float MinDepth = 0.12f;

        public static Vector3 ToCameraLocal(Vector3 cv) => new Vector3(cv.x, -cv.y, cv.z);

        /// <summary>Curl per finger (0 straight .. 1 fully curled) from world landmarks; rotation-invariant.</summary>
        public static void ComputeCurls(Vector3[] world, float[] curls,
            float fingerFullCurlDegrees = DefaultFingerFullCurlDegrees,
            float thumbFullCurlDegrees = DefaultThumbFullCurlDegrees)
        {
            for (int f = 0; f < 5; f++)
            {
                int[] ids = HandLandmarkFrame.FingerChains[f];
                float bend = 0f;
                for (int j = 0; j < ids.Length - 2; j++)
                {
                    Vector3 a = world[ids[j + 1]] - world[ids[j]];
                    Vector3 b = world[ids[j + 2]] - world[ids[j + 1]];
                    bend += Vector3.Angle(a, b);
                }
                float full = f == 0 ? thumbFullCurlDegrees : fingerFullCurlDegrees;
                curls[f] = Mathf.Clamp01(bend / full);
            }
        }

        /// <summary>
        /// Palm rotation in camera-local space, HandSample convention: +Z wrist -> fingers,
        /// +Y out of the back of the hand (palm normal is -Y).
        /// </summary>
        public static Quaternion PalmRotationLocal(Vector3[] world, bool isRight)
        {
            Vector3 wrist = ToCameraLocal(world[HandLandmarkFrame.Wrist]);
            Vector3 fwd = ToCameraLocal(world[HandLandmarkFrame.MiddleMcp]) - wrist;
            Vector3 indexToPinky = ToCameraLocal(world[HandLandmarkFrame.PinkyMcp]) -
                                   ToCameraLocal(world[HandLandmarkFrame.IndexMcp]);
            if (fwd.sqrMagnitude < 1e-8f || indexToPinky.sqrMagnitude < 1e-8f) return Quaternion.identity;

            // Right hand, palm down, fingers +Z: pinky is on +X, back of hand +Y = Cross(+Z, +X).
            Vector3 up = Vector3.Cross(fwd, isRight ? indexToPinky : -indexToPinky);
            if (up.sqrMagnitude < 1e-8f) return Quaternion.LookRotation(fwd);
            return Quaternion.LookRotation(fwd, up);
        }

        /// <summary>
        /// Focal lengths in normalized image units: fx relative to image width, fy relative to height.
        /// </summary>
        public static Vector2 NormalizedFocal(float horizontalFovDeg, float aspect)
        {
            float fx = 0.5f / Mathf.Tan(Mathf.Clamp(horizontalFovDeg, 10f, 170f) * 0.5f * Mathf.Deg2Rad);
            return new Vector2(fx, fx * Mathf.Max(aspect, 0.01f));
        }

        /// <summary>
        /// Translation T (camera convention, meters) such that world[i] + T projects onto image[i] through a
        /// pinhole camera centered in the image. Linear least squares over all landmarks: robust to
        /// foreshortening, unlike measuring one bone. Returns false if the system is degenerate.
        /// </summary>
        public static bool SolveTranslation(Vector2[] image, Vector3[] world, Vector2 focal, out Vector3 t)
        {
            // Unknowns (tx, ty, tz). Per landmark:  tx - a*tz = a*Z - X   and   ty - b*tz = b*Z - Y,
            // with a = (u - 0.5)/fx, b = (v - 0.5)/fy.
            double sAA = 0, sBB = 0, sA = 0, sB = 0, n = 0;
            double rX = 0, rY = 0, rZ = 0;
            for (int i = 0; i < HandLandmarkFrame.Count; i++)
            {
                double a = (image[i].x - 0.5) / focal.x;
                double b = (image[i].y - 0.5) / focal.y;
                double ex = a * world[i].z - world[i].x;
                double ey = b * world[i].z - world[i].y;
                n += 1;
                sA += a; sB += b;
                sAA += a * a; sBB += b * b;
                rX += ex; rY += ey;
                rZ += -a * ex - b * ey;
            }

            // Normal equations M * T = r:
            // | n    0    -sA        |
            // | 0    n    -sB        |
            // | -sA  -sB  sAA + sBB  |
            // Eliminate tx, ty: tx = (rX + sA*tz)/n, ty = (rY + sB*tz)/n. The tz coefficient is the spread
            // of the projected rays; zero means every landmark sits on one ray (degenerate).
            double denom = sAA + sBB - (sA * sA + sB * sB) / n;
            if (denom < 1e-9)
            {
                t = Vector3.zero;
                return false;
            }
            double tz = (rZ + (sA * rX + sB * rY) / n) / denom;
            double tx = (rX + sA * tz) / n;
            double ty = (rY + sB * tz) / n;
            t = new Vector3((float)tx, (float)ty, Mathf.Max((float)tz, MinDepth));
            return !double.IsNaN(tz);
        }

        /// <summary>Palm center (camera convention, relative to the world-landmark origin).</summary>
        public static Vector3 PalmCenterWorld(Vector3[] world) =>
            (world[HandLandmarkFrame.Wrist] + world[HandLandmarkFrame.IndexMcp] +
             world[HandLandmarkFrame.MiddleMcp] + world[HandLandmarkFrame.PinkyMcp]) * 0.25f;

        /// <summary>
        /// Full conversion. cameraPosition/cameraRotation is the real camera's pose in Unity world space
        /// (forward = viewing direction). Returns false if the frame cannot be placed.
        /// </summary>
        public static bool TryConvert(HandLandmarkFrame frame, bool isRight, float horizontalFovDeg, float aspect,
            Vector3 cameraPosition, Quaternion cameraRotation, float depthScale, out HandSample sample,
            string sourceName, float fingerFullCurlDegrees = DefaultFingerFullCurlDegrees,
            float thumbFullCurlDegrees = DefaultThumbFullCurlDegrees)
        {
            sample = HandSample.Untracked(sourceName);
            if (frame == null) return false;
            if (!SolveTranslation(frame.Image, frame.World, NormalizedFocal(horizontalFovDeg, aspect), out Vector3 t))
                return false;

            Vector3 palmCv = PalmCenterWorld(frame.World) + t;
            palmCv *= depthScale; // uniform scale along the view ray: corrects for the user's real hand size
            Vector3 palmLocal = ToCameraLocal(palmCv);

            sample.Tracked = true;
            sample.Confidence = Mathf.Clamp01(frame.Presence);
            sample.Time = frame.Time;
            sample.PalmPosition = cameraPosition + cameraRotation * palmLocal;
            sample.PalmRotation = cameraRotation * PalmRotationLocal(frame.World, isRight);

            var curls = new float[5];
            ComputeCurls(frame.World, curls, fingerFullCurlDegrees, thumbFullCurlDegrees);
            for (int f = 0; f < 5; f++) sample.SetCurl(f, curls[f]);
            return true;
        }
    }
}
