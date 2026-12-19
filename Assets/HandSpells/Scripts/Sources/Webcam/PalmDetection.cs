using System.Collections.Generic;
using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>A rotated square region of the camera image, in image pixels (y down).</summary>
    public struct HandRoi
    {
        public Vector2 Center;
        public float Size;
        /// <summary>Radians. Rotates ROI-local (x right, y down) into the image.</summary>
        public float Rotation;

        /// <summary>ROI-normalized point (0..1, y down) to image pixels.</summary>
        public Vector2 ToImage(float u, float v)
        {
            float lx = (u - 0.5f) * Size, ly = (v - 0.5f) * Size;
            float c = Mathf.Cos(Rotation), s = Mathf.Sin(Rotation);
            return new Vector2(Center.x + lx * c - ly * s, Center.y + lx * s + ly * c);
        }

        /// <summary>Rotate a ROI-frame vector (x right, y down, z) into the image frame.</summary>
        public Vector3 RotateToImage(Vector3 v)
        {
            float c = Mathf.Cos(Rotation), s = Mathf.Sin(Rotation);
            return new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, v.z);
        }
    }

    /// <summary>
    /// MediaPipe palm detector post-processing (SSD anchors, box decode, NMS, detection -> hand ROI).
    /// Pure math, no inference dependency.
    /// </summary>
    public static class PalmDetection
    {
        public struct Palm
        {
            public float Score;
            /// <summary>Box in letterboxed input pixels: center and size.</summary>
            public Vector2 Center, BoxSize;
            /// <summary>7 keypoints in letterboxed input pixels. 0 = wrist, 2 = middle-finger MCP.</summary>
            public Vector2[] Keypoints;
        }

        /// <summary>
        /// SSD anchors for the palm detector, as MediaPipe's SsdAnchorsCalculator builds them:
        /// strides 8,16,16,16, 2 anchors per layer per cell, same-stride layers merged. Normalized centers.
        /// 192 input -> 2016 anchors.
        /// </summary>
        public static Vector2[] BuildAnchors(int inputSize)
        {
            int[] strides = { 8, 16, 16, 16 };
            var anchors = new List<Vector2>();
            int layer = 0;
            while (layer < strides.Length)
            {
                int count = 0;
                int last = layer;
                while (last < strides.Length && strides[last] == strides[layer]) { count += 2; last++; }
                int fm = Mathf.CeilToInt((float)inputSize / strides[layer]);
                for (int y = 0; y < fm; y++)
                for (int x = 0; x < fm; x++)
                for (int a = 0; a < count; a++)
                    anchors.Add(new Vector2((x + 0.5f) / fm, (y + 0.5f) / fm));
                layer = last;
            }
            return anchors.ToArray();
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-Mathf.Clamp(x, -100f, 100f)));

        /// <summary>
        /// Decode raw outputs. boxes: [anchors * stride] (stride >= 18: cx, cy, w, h, 7 * (x, y)),
        /// scores: [anchors] logits. Coordinates in input pixels.
        /// </summary>
        public static List<Palm> Decode(float[] boxes, float[] scores, Vector2[] anchors, int inputSize,
            float minScore, List<Palm> into = null)
        {
            into ??= new List<Palm>();
            into.Clear();
            int stride = anchors.Length > 0 ? boxes.Length / anchors.Length : 0;
            if (stride < 18 || scores.Length < anchors.Length) return into;

            for (int i = 0; i < anchors.Length; i++)
            {
                float score = Sigmoid(scores[i]);
                if (score < minScore) continue;
                int o = i * stride;
                Vector2 anchor = anchors[i] * inputSize;
                var palm = new Palm
                {
                    Score = score,
                    Center = new Vector2(boxes[o] + anchor.x, boxes[o + 1] + anchor.y),
                    BoxSize = new Vector2(boxes[o + 2], boxes[o + 3]),
                    Keypoints = new Vector2[7]
                };
                for (int k = 0; k < 7; k++)
                    palm.Keypoints[k] = new Vector2(boxes[o + 4 + 2 * k] + anchor.x, boxes[o + 5 + 2 * k] + anchor.y);
                into.Add(palm);
            }
            return into;
        }

        public static float IoU(in Palm a, in Palm b)
        {
            Vector2 aMin = a.Center - a.BoxSize * 0.5f, aMax = a.Center + a.BoxSize * 0.5f;
            Vector2 bMin = b.Center - b.BoxSize * 0.5f, bMax = b.Center + b.BoxSize * 0.5f;
            float iw = Mathf.Max(0f, Mathf.Min(aMax.x, bMax.x) - Mathf.Max(aMin.x, bMin.x));
            float ih = Mathf.Max(0f, Mathf.Min(aMax.y, bMax.y) - Mathf.Max(aMin.y, bMin.y));
            float inter = iw * ih;
            float union = a.BoxSize.x * a.BoxSize.y + b.BoxSize.x * b.BoxSize.y - inter;
            return union > 0f ? inter / union : 0f;
        }

        /// <summary>Greedy NMS, best first, keeps at most maxCount.</summary>
        public static List<Palm> Suppress(List<Palm> palms, float iouThreshold, int maxCount)
        {
            palms.Sort((x, y) => y.Score.CompareTo(x.Score));
            var kept = new List<Palm>();
            foreach (var p in palms)
            {
                bool overlap = false;
                foreach (var k in kept)
                    if (IoU(p, k) > iouThreshold) { overlap = true; break; }
                if (overlap) continue;
                kept.Add(p);
                if (kept.Count >= maxCount) break;
            }
            return kept;
        }

        /// <summary>
        /// Letterbox mapping: input pixel -> image pixel. The image (w x h) is scaled to fit inputSize
        /// and centered.
        /// </summary>
        public static void Letterbox(int imageW, int imageH, int inputSize, out float scale, out Vector2 offset)
        {
            scale = (float)inputSize / Mathf.Max(imageW, imageH);
            offset = new Vector2((inputSize - imageW * scale) * 0.5f, (inputSize - imageH * scale) * 0.5f);
        }

        /// <summary>
        /// Palm detection -> hand ROI in image pixels (MediaPipe: rotate wrist->middle MCP to vertical,
        /// square on the long side, scale 2.6, shift -0.5 toward the fingers).
        /// </summary>
        public static HandRoi ToRoi(in Palm palm, float scale, Vector2 offset, float roiScale = 2.6f, float shiftY = -0.5f)
        {
            Vector2 ToImg(Vector2 p) => (p - offset) / scale;
            Vector2 center = ToImg(palm.Center);
            Vector2 size = palm.BoxSize / scale;
            Vector2 k0 = ToImg(palm.Keypoints[0]);
            Vector2 k2 = ToImg(palm.Keypoints[2]);
            float rotation = NormalizeRadians(Mathf.PI * 0.5f - Mathf.Atan2(-(k2.y - k0.y), k2.x - k0.x));
            return FromBox(center, size, rotation, roiScale, shiftY);
        }

        /// <summary>
        /// Hand ROI for the next frame from this frame's landmarks (image pixels), MediaPipe style:
        /// rotation wrist -> middle MCP, box around all points in the rotated frame, scale 2.0, shift -0.1.
        /// </summary>
        public static HandRoi FromLandmarks(Vector2[] imagePx, float roiScale = 2.0f, float shiftY = -0.1f)
        {
            Vector2 w = imagePx[HandLandmarkFrame.Wrist], m = imagePx[HandLandmarkFrame.MiddleMcp];
            float rotation = NormalizeRadians(Mathf.PI * 0.5f - Mathf.Atan2(-(m.y - w.y), m.x - w.x));
            float c = Mathf.Cos(-rotation), s = Mathf.Sin(-rotation);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = -min;
            foreach (var p in imagePx)
            {
                var r = new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
                min = Vector2.Min(min, r);
                max = Vector2.Max(max, r);
            }
            Vector2 rc = (min + max) * 0.5f;
            float cb = Mathf.Cos(rotation), sb = Mathf.Sin(rotation);
            Vector2 center = new Vector2(rc.x * cb - rc.y * sb, rc.x * sb + rc.y * cb);
            return FromBox(center, max - min, rotation, roiScale, shiftY);
        }

        private static HandRoi FromBox(Vector2 center, Vector2 size, float rotation, float roiScale, float shiftY)
        {
            float c = Mathf.Cos(rotation), s = Mathf.Sin(rotation);
            float yShift = size.y * shiftY;
            center += new Vector2(-yShift * s, yShift * c);
            return new HandRoi { Center = center, Size = Mathf.Max(size.x, size.y) * roiScale, Rotation = rotation };
        }

        public static float NormalizeRadians(float a) => a - 2f * Mathf.PI * Mathf.Floor((a + Mathf.PI) / (2f * Mathf.PI));
    }
}
