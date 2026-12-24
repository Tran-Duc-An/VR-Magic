using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>A filled outline or a line, given as points in its own rect.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapShape : MaskableGraphic
    {
        private Vector2[] points = new Vector2[0];
        private float width;

        /// <summary>Width 0 fills the closed outline; any other width draws an open line.</summary>
        public void Set(Vector2[] value, float lineWidth, Color tint)
        {
            points = value;
            width = lineWidth;
            color = tint;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (width <= 0f)
            {
                foreach (var p in points) vh.AddVert(p, color, Vector2.zero);
                var order = Triangles(points);
                for (int i = 0; i < order.Count; i += 3) vh.AddTriangle(order[i], order[i + 1], order[i + 2]);
                return;
            }
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector2 along = (points[i + 1] - points[i]).normalized * (width * 0.5f), side = new Vector2(-along.y, along.x);
                int n = vh.currentVertCount;
                vh.AddVert(points[i] - along * 0.5f + side, color, Vector2.zero);
                vh.AddVert(points[i + 1] + along * 0.5f + side, color, Vector2.zero);
                vh.AddVert(points[i + 1] + along * 0.5f - side, color, Vector2.zero);
                vh.AddVert(points[i] - along * 0.5f - side, color, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }

        /// <summary>Ear clipping, for a simple outline in either direction.</summary>
        public static List<int> Triangles(IReadOnlyList<Vector2> shape)
        {
            var left = new List<int>();
            float area = 0f;
            for (int i = 0; i < shape.Count; i++) { left.Add(i); area += Cross(shape[i], shape[(i + 1) % shape.Count]); }
            if (area < 0f) left.Reverse();
            var result = new List<int>();
            for (int guard = shape.Count * shape.Count; left.Count > 2 && guard > 0; guard--)
                for (int i = 0; i < left.Count; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Cross(shape[b] - shape[a], shape[c] - shape[b]) <= 0f) continue;
                    bool ear = true;
                    foreach (int k in left)
                        if (k != a && k != b && k != c && Inside(shape[k], shape[a], shape[b], shape[c])) { ear = false; break; }
                    if (!ear) continue;
                    result.Add(a); result.Add(b); result.Add(c);
                    left.RemoveAt(i);
                    break;
                }
            return result;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            => Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;
    }
}
