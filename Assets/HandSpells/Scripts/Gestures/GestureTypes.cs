using UnityEngine;

namespace CyclingToWalking.HandSpells
{
    /// <summary>Per-hand features computed once per frame and shared by every detector.</summary>
    public struct HandFeatures
    {
        public HandSide Side;
        public bool Tracked;
        public float Confidence;
        public HandSample Sample;

        public Vector3 PalmPosWorld;
        public Vector3 PalmPosBody;
        public Vector3 PalmNormalBody;
        public Vector3 PalmVelBody;

        public float Speed => PalmVelBody.magnitude;
    }

    /// <summary>Two-hand features: distance, palms facing each other, midpoint.</summary>
    public struct BimanualFeatures
    {
        public bool Tracked;
        public float Distance;
        [Tooltip("-1..1: 1 = palms face each other.")]
        public float PalmsFacing;
        public Vector3 MidpointBody;
        public Vector3 MidpointWorld;
    }

    /// <summary>Output of recognition: which ability the player performed, and how hard.</summary>
    public struct GestureEvent
    {
        public AbilityDef Ability;
        public int HandCount;
        public HandSide PrimarySide;
        public HandPoseDef PrimaryPose;
        public HandPoseDef SecondaryPose;
        public BimanualRelationDef Relation;
        [Tooltip("~0.5..2.5 from stroke distance and speed. Also a rehab amplitude metric.")]
        public float Strength;
        public float Score;
        public float PeakSpeed;
        public float Distance;
        public Vector3 OriginWorld;
        public Vector3 DirectionWorld;
        public double Time;

        public override string ToString()
        {
            string poses = HandCount == 2
                ? $"{Name(PrimaryPose)} + {Name(SecondaryPose)}"
                : $"{PrimarySide}: {Name(PrimaryPose)}";
            string rel = Relation != null ? $" [{Relation.displayName}]" : "";
            string ab = Ability != null ? $"{Ability.displayName} ({Ability.trigger})" : "?";
            return $"{poses}{rel} → {ab} (str {Strength:0.00}, {PeakSpeed:0.0} m/s)";
        }

        private static string Name(HandPoseDef p) => p != null ? p.displayName : "?";
    }

    public struct MotionResult
    {
        public float Score;
        public float Strength;
        public float Along;
        public float PeakSpeed;
        public Vector3 Direction; // body frame, the axis actually matched (sign resolved)
        // Components of Score, for diagnostics.
        public float DirScore, DistScore, SpeedScore;
        public float Angle;
    }

    /// <summary>Fixed-size ring buffer of timestamped body-frame positions.</summary>
    public class MotionHistory
    {
        private readonly float[] times;
        private readonly Vector3[] points;
        private int head;   // next write index
        private int count;

        public MotionHistory(int capacity = 90)
        {
            times = new float[capacity];
            points = new Vector3[capacity];
        }

        public int Count => count;

        public void Clear() => count = 0;

        public void Add(float time, Vector3 p)
        {
            times[head] = time;
            points[head] = p;
            head = (head + 1) % times.Length;
            if (count < times.Length) count++;
        }

        private int Index(int i) => (head - count + i + times.Length) % times.Length; // i = 0 oldest

        /// <summary>
        /// Scores a stroke along dir over samples newer than max(now - window, since).
        /// 1D motions (separation) pass a pure X direction and X-only points.
        /// </summary>
        public MotionResult Evaluate(float now, float since, MotionDef m, Vector3 dir)
        {
            var r = new MotionResult();
            float from = Mathf.Max(now - m.window, since);

            int first = -1;
            for (int i = 0; i < count; i++)
                if (times[Index(i)] >= from) { first = i; break; }
            if (first < 0 || count - first < 3) return r;

            Vector3 oldest = points[Index(first)];
            Vector3 latest = points[Index(count - 1)];
            Vector3 d = latest - oldest;
            if (d.sqrMagnitude < 1e-6f) return r;

            dir = dir.normalized;
            if (m.bidirectional && Vector3.Dot(d, dir) < 0f) dir = -dir;

            float along = Vector3.Dot(d, dir);
            if (along <= 0f) return r;

            float peak = 0f;
            for (int i = first + 1; i < count; i++)
            {
                int a = Index(i - 1), b = Index(i);
                float dt = times[b] - times[a];
                if (dt < 1e-4f) continue;
                peak = Mathf.Max(peak, Vector3.Dot(points[b] - points[a], dir) / dt);
            }

            float angle = Vector3.Angle(d, dir);
            float dirScore = angle <= m.angleTolerance ? 1f : Mathf.Clamp01(1f - (angle - m.angleTolerance) / 30f);
            float distScore = Mathf.Clamp01(along / m.minDistance);
            float speedScore = Mathf.Clamp01(peak / m.minSpeed);

            r.Score = dirScore * distScore * speedScore;
            r.DirScore = dirScore;
            r.DistScore = distScore;
            r.SpeedScore = speedScore;
            r.Angle = angle;
            // sqrt on speed: a fast flick should feel stronger, but not saturate instantly.
            r.Strength = Mathf.Clamp(0.5f * (along / m.minDistance) + 0.5f * Mathf.Sqrt(peak / m.minSpeed), 0.5f, 2.5f);
            r.Along = along;
            r.PeakSpeed = peak;
            r.Direction = dir;
            return r;
        }
    }
}
