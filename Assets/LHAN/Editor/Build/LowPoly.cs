using System.Collections.Generic;
using UnityEngine;

namespace LHAN.EditorTools
{
    /// <summary>Flat-shaded low-poly shapes for campaign scenes (docs/CAMPAIGN_MODE.md §9.1).</summary>
    public sealed class LowPoly
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<List<int>> parts = new List<List<int>>();

        private List<int> Part(int index)
        {
            while (parts.Count <= index) parts.Add(new List<int>());
            return parts[index];
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, int part = 0)
        {
            var list = Part(part);
            foreach (var v in new[] { a, b, c }) { list.Add(vertices.Count); vertices.Add(v); }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int part = 0) { Triangle(a, b, c, part); Triangle(a, c, d, part); }

        /// <summary>Joins rings from the bottom up. Rings run clockwise seen from above.</summary>
        public void Loft(Vector3[][] rings, int part = 0, bool capTop = true)
        {
            int sides = rings[0].Length;
            for (int r = 0; r + 1 < rings.Length; r++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Quad(rings[r][j], rings[r + 1][j], rings[r + 1][i], rings[r][i], part);
                }
            if (!capTop) return;
            var top = rings[rings.Length - 1];
            for (int i = 1; i + 1 < sides; i++) Triangle(top[0], top[i], top[i + 1], part);
        }

        public static Vector3[] Ring(int sides, float radius, float y, Vector2 shift = default)
        {
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = -Mathf.PI * 2f * i / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * radius + shift.x, y, Mathf.Sin(a) * radius + shift.y);
            }
            return ring;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, subMeshCount = parts.Count };
            mesh.SetVertices(vertices);
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Wood pole (part 0) with an iron point (part 1), base at the origin.</summary>
        public static Mesh Stake()
        {
            var m = new LowPoly();
            m.Loft(new[] { Ring(6, 0.11f, -0.6f), Ring(6, 0.09f, 0.34f) }, 0, false);
            m.Loft(new[] { Ring(6, 0.115f, 0.31f), Ring(6, 0.085f, 0.40f), Ring(6, 0.002f, 0.76f) }, 1, false);
            return m.Build("Stake");
        }

        /// <summary>Boat hull along +Z with raised ends. Part 0 is the hull, part 1 the deck.</summary>
        public static Mesh Hull(string name, float length, float beam, float height, float sheer, float deckDrop)
        {
            const int n = 10;
            var m = new LowPoly();
            var rail = new Vector3[2, n + 1];
            var keel = new Vector3[2, n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n * 2f - 1f;
                float w = beam * 0.5f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(t), 3.2f) * (t > 0f ? 0.97f : 0.55f)), 0.7f);
                float top = height + sheer * Mathf.Pow(Mathf.Abs(t), 2.4f);
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? -1f : 1f;
                    rail[side, i] = new Vector3(s * w, top, t * length * 0.5f);
                    keel[side, i] = new Vector3(s * w * 0.45f, 0f, t * length * 0.42f);
                }
            }
            Vector3 drop = Vector3.down * deckDrop;
            for (int i = 0; i < n; i++)
            {
                m.Quad(keel[0, i], keel[0, i + 1], rail[0, i + 1], rail[0, i]);
                m.Quad(keel[1, i + 1], keel[1, i], rail[1, i], rail[1, i + 1]);
                m.Quad(rail[0, i], rail[0, i + 1], rail[0, i + 1] + drop, rail[0, i] + drop);
                m.Quad(rail[1, i + 1], rail[1, i], rail[1, i] + drop, rail[1, i + 1] + drop);
                m.Quad(rail[0, i] + drop, rail[0, i + 1] + drop, rail[1, i + 1] + drop, rail[1, i] + drop, 1);
            }
            m.Quad(keel[1, 0], keel[0, 0], rail[0, 0], rail[1, 0]);
            m.Quad(keel[0, n], keel[1, n], rail[1, n], rail[0, n]);
            return m.Build(name);
        }

        /// <summary>Battened sail in the XY plane, visible from both sides, bottom at the origin.</summary>
        public static Mesh Sail(float width, float height)
        {
            const int rows = 6;
            var m = new LowPoly();
            for (int i = 0; i < rows; i++)
            {
                float a = i / (float)rows, b = (i + 1f) / rows;
                Vector3 At(float t, float side, float z) => new Vector3(side * width * 0.5f * Mathf.Lerp(1f, 0.62f, t) + t * width * 0.08f, t * height, z);
                float za = i % 2 == 0 ? 0f : 0.35f, zb = i % 2 == 0 ? 0.35f : 0f;
                m.Quad(At(a, -1f, za), At(b, -1f, zb), At(b, 1f, zb), At(a, 1f, za));
                m.Quad(At(a, 1f, za), At(b, 1f, zb), At(b, -1f, zb), At(a, -1f, za));
            }
            return m.Build("Sail");
        }

        /// <summary>A steep limestone tower, like the hills around Ha Long.</summary>
        public static Mesh Hill(int seed)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            const int sides = 11;
            float[] height = { 0f, 0.28f, 0.6f, 0.85f, 1f }, width = { 0.5f, 0.45f, 0.36f, 0.22f, 0.07f };
            var side = new float[sides];
            for (int i = 0; i < sides; i++) side[i] = R(0.75f, 1.25f);
            var rings = new Vector3[height.Length][];
            for (int r = 0; r < height.Length; r++)
            {
                rings[r] = Ring(sides, width[r], height[r], new Vector2(R(-0.05f, 0.05f), R(-0.05f, 0.05f)) * r);
                for (int i = 0; i < sides; i++)
                {
                    float k = side[i] * R(0.88f, 1.12f);
                    rings[r][i] = new Vector3(rings[r][i].x * k, rings[r][i].y + (r == 0 ? 0f : R(-0.04f, 0.04f)), rings[r][i].z * k);
                }
            }
            var m = new LowPoly();
            m.Loft(rings);
            return m.Build("Hill" + seed);
        }

        /// <summary>Rough rock or mud mound, one unit wide, base at the origin.</summary>
        public static Mesh Mound(string name, int seed, float top)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var rings = new[] { Ring(8, 0.5f, -0.2f), Ring(8, 0.47f, top * 0.5f), Ring(8, 0.28f, top) };
            foreach (var ring in rings)
                for (int i = 0; i < ring.Length; i++) ring[i] = new Vector3(ring[i].x * R(0.85f, 1.1f), ring[i].y * R(0.9f, 1.1f), ring[i].z * R(0.85f, 1.1f));
            var m = new LowPoly();
            m.Loft(rings);
            return m.Build(name);
        }

        /// <summary>A box with its base at the origin.</summary>
        public void Block(Vector3 at, Vector3 size, int part = 0)
        {
            Vector3 h = new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            Vector3[] Flat(float y) => new[] { at + new Vector3(h.x, y, h.z), at + new Vector3(h.x, y, -h.z), at + new Vector3(-h.x, y, -h.z), at + new Vector3(-h.x, y, h.z) };
            Loft(new[] { Flat(0f), Flat(size.y) }, part);
        }

        /// <summary>Tiled roof, one unit wide (x) and deep (z), ridge along x, corners turned up.</summary>
        public static Mesh Roof()
        {
            var m = new LowPoly();
            Vector3 a = new Vector3(-0.32f, 1f, 0f), b = new Vector3(0.32f, 1f, 0f);
            foreach (float s in new[] { 1f, -1f })
            {
                // Middle of the eaves hangs lower than the corners.
                Vector3 l = new Vector3(-0.5f, 0.14f, 0.5f * s), r = new Vector3(0.5f, 0.14f, 0.5f * s), ml = new Vector3(-0.3f, 0f, 0.5f * s), mr = new Vector3(0.3f, 0f, 0.5f * s);
                foreach (var t in new[] { (l, ml, a), (ml, mr, a), (mr, b, a), (mr, r, b) })
                    if (s > 0f) { m.Triangle(t.Item1, t.Item2, t.Item3); m.Triangle(t.Item3, t.Item2, t.Item1); }
                    else { m.Triangle(t.Item3, t.Item2, t.Item1); m.Triangle(t.Item1, t.Item2, t.Item3); }
            }
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 top = s > 0f ? b : a, f = new Vector3(0.5f * s, 0.14f, 0.5f), k = new Vector3(0.5f * s, 0.14f, -0.5f);
                m.Triangle(f, k, top); m.Triangle(top, k, f);
            }
            return m.Build("Roof");
        }

        /// <summary>Cloth tent, one unit wide, open ridge along z.</summary>
        public static Mesh Tent()
        {
            var m = new LowPoly();
            Vector3 a = new Vector3(0f, 1f, -0.5f), b = new Vector3(0f, 1f, 0.5f);
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 k = new Vector3(0.5f * s, 0f, -0.5f), f = new Vector3(0.5f * s, 0f, 0.5f), mk = new Vector3(0.27f * s, 0.42f, -0.5f), mf = new Vector3(0.27f * s, 0.42f, 0.5f);
                m.Quad(k, mk, mf, f); m.Quad(f, mf, mk, k); m.Quad(mk, a, b, mf); m.Quad(mf, b, a, mk);
            }
            Vector3 p = new Vector3(0.5f, 0f, -0.5f), q = new Vector3(-0.5f, 0f, -0.5f);
            m.Triangle(p, q, a); m.Triangle(a, q, p);
            return m.Build("Tent");
        }

        /// <summary>One tongue of fire, one unit tall.</summary>
        public static Mesh Flame()
        {
            var m = new LowPoly();
            m.Loft(new[] { Ring(5, 0.2f, 0f), Ring(5, 0.34f, 0.28f, new Vector2(0.03f, 0f)), Ring(5, 0.2f, 0.62f, new Vector2(-0.05f, 0.04f)), Ring(5, 0.01f, 1f, new Vector2(0.06f, -0.03f)) });
            return m.Build("Flame");
        }

        /// <summary>Flat ring (part 0) with a filled inside (part 1), radius one: the warning before something falls.</summary>
        public static Mesh Mark()
        {
            var m = new LowPoly();
            const int n = 28;
            var outer = Ring(n, 1f, 0f);
            var inner = Ring(n, 0.88f, 0f);
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; m.Quad(inner[i], outer[i], outer[j], inner[j]); m.Quad(inner[j], outer[j], outer[i], inner[i]); }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; m.Quad(Vector3.zero, inner[i], inner[j], Vector3.zero, 1); m.Quad(Vector3.zero, inner[j], inner[i], Vector3.zero, 1); }
            return m.Build("Mark");
        }

        /// <summary>Distant soldier: 0 clothes, 1 skin and shaft, 2 iron. Faces +Z.</summary>
        public static Mesh Soldier()
        {
            var m = new LowPoly();
            m.Loft(new[] { Ring(6, 0.27f, 0f), Ring(6, 0.2f, 0.95f), Ring(6, 0.25f, 1.38f), Ring(6, 0.1f, 1.48f) });
            m.Loft(new[] { Ring(6, 0.09f, 1.46f), Ring(6, 0.12f, 1.58f), Ring(6, 0.1f, 1.68f) }, 1);
            m.Block(new Vector3(0.36f, 0f, 0.12f), new Vector3(0.05f, 2.2f, 0.05f), 1);
            m.Loft(new[] { Ring(4, 0.07f, 2.2f, new Vector2(0.36f, 0.12f)), Ring(4, 0.005f, 2.52f, new Vector2(0.36f, 0.12f)) }, 2);
            m.Loft(new[] { Ring(8, 0.22f, 1.66f), Ring(8, 0.13f, 1.76f), Ring(8, 0.02f, 1.9f) }, 2);
            return m.Build("Soldier");
        }

        /// <summary>Mangrove or valley tree: 0 wood, 1 leaves. Stilts are the arched roots.</summary>
        public static Mesh Tree(int seed, bool stilts)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var m = new LowPoly();
            float foot = stilts ? 1.1f : 0f;
            m.Loft(new[] { Ring(6, 0.2f, foot), Ring(6, 0.15f, 2.2f, new Vector2(0.15f, 0f)), Ring(6, 0.09f, 3.6f, new Vector2(R(-0.2f, 0.4f), 0.1f)) });
            if (stilts)
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 1.05f + R(-0.2f, 0.2f), far = R(0.7f, 1.2f);
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    m.Loft(new[] { Ring(4, 0.06f, -0.6f, dir * far), Ring(4, 0.07f, 0.6f, dir * far * 0.75f), Ring(4, 0.09f, 1.35f) }, 0, false);
                }
            for (int i = 0; i < 4; i++)
            {
                var c = new Vector2(R(-0.9f, 0.9f), R(-0.9f, 0.9f));
                float y = R(2.4f, 3.6f), w = R(0.9f, 1.4f);
                m.Loft(new[] { Ring(7, w * 0.35f, y - 0.35f, c), Ring(7, w, y, c), Ring(7, w * 0.8f, y + 0.5f, c), Ring(7, w * 0.15f, y + 0.95f, c) }, 1);
            }
            return m.Build((stilts ? "Mangrove" : "Tree") + seed);
        }

        /// <summary>Bamboo clump: 0 canes, 1 leaves.</summary>
        public static Mesh Bamboo(int seed)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var m = new LowPoly();
            for (int i = 0; i < 9; i++)
            {
                Vector2 foot = new Vector2(R(-0.7f, 0.7f), R(-0.7f, 0.7f)), top = foot * R(1.8f, 3f);
                float h = R(5f, 8f);
                m.Loft(new[] { Ring(4, 0.06f, 0f, foot), Ring(4, 0.05f, h * 0.55f, Vector2.Lerp(foot, top, 0.3f)), Ring(4, 0.02f, h, top) }, 0, false);
                for (int k = 0; k < 2; k++)
                {
                    float t = R(0.55f, 0.95f);
                    m.Loft(new[] { Ring(5, 0.1f, h * t - 0.5f, Vector2.Lerp(foot, top, t)), Ring(5, 0.55f, h * t, Vector2.Lerp(foot, top, t)), Ring(5, 0.05f, h * t + 0.8f, Vector2.Lerp(foot, top, t) * 1.05f) }, 1);
                }
            }
            return m.Build("Bamboo" + seed);
        }

        /// <summary>Helmets, one per army: 0 iron or cloth, 1 trim. The brow is at the origin.</summary>
        public static Mesh Hat(string army)
        {
            var m = new LowPoly();
            switch (army)
            {
                case "Song": // tall, with a neck guard
                    m.Loft(new[] { Ring(10, 0.168f, 0.015f), Ring(10, 0.16f, 0.07f), Ring(10, 0.11f, 0.14f), Ring(10, 0.03f, 0.18f), Ring(10, 0.01f, 0.25f) });

                    m.Loft(new[] { Ring(10, 0.178f, 0.01f), Ring(10, 0.174f, 0.04f) }, 1);
                    break;
                case "Yuan": // round, side flaps, short plume
                    m.Loft(new[] { Ring(10, 0.175f, 0f), Ring(10, 0.165f, 0.09f), Ring(10, 0.11f, 0.17f), Ring(10, 0.02f, 0.21f) });
                    foreach (float s in new[] { -1f, 1f }) m.Block(new Vector3(0.14f * s, -0.11f, -0.09f), new Vector3(0.015f, 0.12f, 0.07f), 1);
                    m.Block(new Vector3(0f, -0.17f, -0.17f), new Vector3(0.24f, 0.2f, 0.03f), 1);
                    m.Loft(new[] { Ring(5, 0.02f, 0.22f), Ring(5, 0.045f, 0.3f), Ring(5, 0.005f, 0.4f) }, 1);
                    break;
                case "Ming": // wide brim and a tall plume
                    m.Loft(new[] { Ring(12, 0.235f, 0f), Ring(12, 0.175f, 0.03f), Ring(12, 0.155f, 0.11f), Ring(12, 0.06f, 0.2f) });
                    m.Loft(new[] { Ring(5, 0.015f, 0.2f), Ring(5, 0.05f, 0.34f, new Vector2(0f, -0.03f)), Ring(5, 0.005f, 0.52f, new Vector2(0f, -0.12f)) }, 1);
                    break;
                default: // Mac: a wound head cloth with a knot
                    m.Loft(new[] { Ring(9, 0.165f, 0f), Ring(9, 0.18f, 0.05f), Ring(9, 0.165f, 0.11f), Ring(9, 0.09f, 0.16f) });
                    m.Block(new Vector3(0f, -0.1f, -0.19f), new Vector3(0.09f, 0.18f, 0.03f), 1);
                    break;
            }
            return m.Build("Hat" + army);
        }
    }
}
