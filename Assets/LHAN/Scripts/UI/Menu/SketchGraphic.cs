using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LHAN.UI
{
    /// <summary>Lines and dots drawn in one mesh, for skeletons, dials and boxes. Points are in the graphic's own space, centre origin.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SketchGraphic : MaskableGraphic
    {
        private static readonly (int a, int b)[] Bones =
        {
            (0, 1), (1, 2), (2, 3), (3, 4), (0, 5), (5, 6), (6, 7), (7, 8), (5, 9), (9, 10), (10, 11), (11, 12),
            (9, 13), (13, 14), (14, 15), (15, 16), (13, 17), (0, 17), (17, 18), (18, 19), (19, 20)
        };
        private struct Mark { public Vector2 A, B; public float Size; public Color32 Color; public bool Dot; }
        private readonly List<Mark> marks = new List<Mark>();

        public static SketchGraphic Create(Transform parent, string name, Rect rect)
        {
            var t = UiFactory.Rect(parent, name, rect.size, rect.position);
            t.pivot = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = new Vector2(rect.center.x, -rect.center.y);
            var sketch = t.gameObject.AddComponent<SketchGraphic>();
            sketch.raycastTarget = false;
            return sketch;
        }

        public void Clear() { marks.Clear(); SetVerticesDirty(); }
        public void Line(Vector2 a, Vector2 b, float width, Color color) => marks.Add(new Mark { A = a, B = b, Size = width * 0.5f, Color = color });
        public void Dot(Vector2 at, float radius, Color color) => marks.Add(new Mark { A = at, Size = radius, Color = color, Dot = true });

        public void Circle(Vector2 at, float radius, float width, Color color)
        {
            const int steps = 40;
            for (int i = 0; i < steps; i++) Line(at + Round(i, steps) * radius, at + Round(i + 1, steps) * radius, width, color);
        }

        public void Box(Rect r, float width, Color color)
        {
            Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), width, color);
            Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), width, color);
            Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), width, color);
            Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), width, color);
        }

        /// <summary>The 21 joints of a hand, already placed.</summary>
        public void Hand(IReadOnlyList<Vector2> joints, float scale, Color color)
        {
            foreach (var (a, b) in Bones) Line(joints[a], joints[b], 3f * scale, color);
            for (int i = 0; i < joints.Count; i++) Dot(joints[i], (i % 4 == 0 && i > 0 ? 5f : 3.5f) * scale, i % 4 == 0 && i > 0 ? UiTheme.Ink : color);
        }

        private static Vector2 Round(int i, int steps)
        {
            float angle = i * Mathf.PI * 2f / steps;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (var mark in marks)
            {
                int start = mesh.currentVertCount;
                if (mark.Dot)
                {
                    mesh.AddVert(mark.A, mark.Color, Vector2.zero);
                    for (int i = 0; i < 12; i++) mesh.AddVert(mark.A + Round(i, 12) * mark.Size, mark.Color, Vector2.zero);
                    for (int i = 0; i < 12; i++) mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 12);
                    continue;
                }
                var along = (mark.B - mark.A).normalized;
                var side = new Vector2(-along.y, along.x) * mark.Size;
                mesh.AddVert(mark.A - side, mark.Color, Vector2.zero);
                mesh.AddVert(mark.A + side, mark.Color, Vector2.zero);
                mesh.AddVert(mark.B + side, mark.Color, Vector2.zero);
                mesh.AddVert(mark.B - side, mark.Color, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
