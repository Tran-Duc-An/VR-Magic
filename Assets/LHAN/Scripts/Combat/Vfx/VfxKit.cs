using System.Collections.Generic;
using UnityEngine;

namespace LHAN.Combat.Vfx
{
    public static class VfxKit
    {
        private static Texture2D _softCircle;
        private static Texture2D _ring;
        private static Texture2D _spark;
        private static Texture2D _smoke;
        private static Texture2D _rune;

        public static Texture2D SoftCircle => GetOrCreate(ref _softCircle, MakeSoftCircle);
        public static Texture2D Ring => GetOrCreate(ref _ring, MakeRing);
        public static Texture2D Spark => GetOrCreate(ref _spark, MakeSpark);
        public static Texture2D Smoke => GetOrCreate(ref _smoke, MakeSmoke);
        public static Texture2D Rune => GetOrCreate(ref _rune, MakeRune);

        private static Texture2D GetOrCreate(ref Texture2D texture, System.Func<Texture2D> maker)
        {
            if (texture == null) texture = maker();
            return texture;
        }

        private static Texture2D MakeSoftCircle()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = size * 0.5f;
            var radius = size * 0.45f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
                    var a = Mathf.Max(0f, 1f - d * d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRing()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = size * 0.5f;
            var inner = size * 0.35f;
            var outer = size * 0.45f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    var t = (d - inner) / (outer - inner);
                    var a = Mathf.Clamp01(1f - t * t);
                    pixels[y * size + x] = new Color(1f, 0.8f, 0.4f, a);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeSpark()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = size * 0.5f;
            var radius = size * 0.4f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
                    var a = Mathf.Max(0f, 1f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 0.6f, a * a);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeSmoke()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = size * 0.5f;
            var radius = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
                    var perlin = Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                    var a = Mathf.Max(0f, perlin - d * 0.7f);
                    pixels[y * size + x] = new Color(0.8f, 0.8f, 0.9f, a * 0.6f);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeRune()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var center = size * 0.5f;
            var radius = size * 0.35f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / radius;
                    var angle = Mathf.Atan2(y - center, x - center);
                    var rune = Mathf.Abs(Mathf.Sin(angle * 6f + d * 8f));
                    var a = rune * (1f - d);
                    pixels[y * size + x] = new Color(0.6f, 0.8f, 1f, a);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        public static void ClearCache()
        {
            _softCircle = null;
            _ring = null;
            _spark = null;
            _smoke = null;
            _rune = null;
        }
    }
}