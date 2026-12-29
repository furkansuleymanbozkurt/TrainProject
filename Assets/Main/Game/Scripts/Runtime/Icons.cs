using System;
using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>UI pictures drawn from simple shapes at start-up, sharp at any size the HUD uses.</summary>
    public static class Icons
    {
        private const int Size = 96;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Color[] Pixels = new Color[Size * Size];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        public static Sprite Of(Good good) => Get(good.ToString());

        public static Sprite Get(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            Array.Clear(Pixels, 0, Pixels.Length);
            Draw(name);
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name };
            texture.SetPixels(Pixels);
            texture.Apply(true, true);
            s = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            Cache[name] = s;
            return s;
        }

        /// <summary>White rounded box for nine-slicing; <paramref name="border"/> above zero leaves only a frame.</summary>
        public static Sprite Rounded(int radius, float border = 0f)
        {
            string key = $"round{radius}/{border}";
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            int size = radius * 2 + 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = key };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f), qy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                    if (qx == 0f || qy == 0f) d = Mathf.Max(Mathf.Abs(x + 0.5f - half), Mathf.Abs(y + 0.5f - half)) - half;
                    float a = Mathf.Clamp01(-d + 0.5f);
                    if (border > 0f) a *= Mathf.Clamp01(d + border + 0.5f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            texture.Apply(false, true);
            s = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * (radius + 1));
            Cache[key] = s;
            return s;
        }

        // Coordinates run from -1 to 1; a shape is its signed distance, negative inside.
        private static void Layer(Color color, Func<float, float, float> shape)
        {
            const float edge = Size * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float a = Mathf.Clamp01(0.5f - shape((x + 0.5f) / edge - 1f, (y + 0.5f) / edge - 1f) * edge) * color.a;
                    if (a <= 0f) continue;
                    ref Color p = ref Pixels[y * Size + x];
                    float total = a + p.a * (1f - a);
                    p = new Color((color.r * a + p.r * p.a * (1f - a)) / total, (color.g * a + p.g * p.a * (1f - a)) / total, (color.b * a + p.b * p.a * (1f - a)) / total, total);
                }
        }

        private static float Disc(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        private static float Oval(float x, float y, float cx, float cy, float rx, float ry)
        {
            float k = Mathf.Sqrt((x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry));
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        private static float Rect(float x, float y, float cx, float cy, float hw, float hh, float round = 0f, float angle = 0f)
        {
            float dx = x - cx, dy = y - cy;
            if (angle != 0f)
            {
                float c = Mathf.Cos(angle * Mathf.Deg2Rad), s = Mathf.Sin(angle * Mathf.Deg2Rad);
                (dx, dy) = (dx * c + dy * s, -dx * s + dy * c);
            }
            float qx = Mathf.Abs(dx) - hw + round, qy = Mathf.Abs(dy) - hh + round;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - round;
        }

        private static float Poly(float x, float y, params float[] p)
        {
            int n = p.Length / 2;
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = p[j * 2], ay = p[j * 2 + 1], bx = p[i * 2], by = p[i * 2 + 1];
                float ex = bx - ax, ey = by - ay;
                float t = Mathf.Clamp01(((x - ax) * ex + (y - ay) * ey) / (ex * ex + ey * ey));
                float dx = x - ax - ex * t, dy = y - ay - ey * t;
                best = Mathf.Min(best, dx * dx + dy * dy);
                if (ay > y != by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
            }
            return Mathf.Sqrt(best) * (inside ? -1f : 1f);
        }

        private static readonly float[] StarPoints = MakeStar();

        private static float[] MakeStar()
        {
            var p = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * (0.5f + i * 0.2f), r = i % 2 == 0 ? 0.92f : 0.42f;
                p[i * 2] = Mathf.Cos(a) * r;
                p[i * 2 + 1] = Mathf.Sin(a) * r - 0.05f;
            }
            return p;
        }

        private static void Draw(string name)
        {
            Color ink = Palette.Hex(0x2B1D14), white = Palette.Hex(0xFFF6E2), brass = Palette.Hex(0xF2B53A), wood = Palette.Hex(0x9A6236);
            switch (name)
            {
                case "Coal":
                    Layer(ink, (x, y) => Poly(x, y, -0.8f, -0.55f, -0.62f, 0.2f, -0.15f, 0.68f, 0.45f, 0.5f, 0.82f, -0.05f, 0.62f, -0.65f));
                    Layer(Palette.Hex(0x4A4A55), (x, y) => Poly(x, y, -0.5f, 0.12f, -0.12f, 0.52f, 0.1f, 0.08f, -0.2f, -0.2f));
                    Layer(Palette.Hex(0x6B6B78), (x, y) => Poly(x, y, 0.2f, 0.12f, 0.42f, 0.38f, 0.66f, -0.04f, 0.4f, -0.22f));
                    break;
                case "Grain":
                    Layer(Palette.Hex(0xB5802A), (x, y) => Rect(x, y, 0f, -0.3f, 0.05f, 0.62f));
                    for (int i = 0; i < 3; i++)
                    {
                        float cy = -0.12f + i * 0.32f;
                        Layer(Palette.Hex(0xF3C64B), (x, y) => Oval((x - 0.24f) * 0.8f + (y - cy) * 0.6f, -(x - 0.24f) * 0.6f + (y - cy) * 0.8f, 0f, 0f, 0.27f, 0.14f));
                        Layer(Palette.Hex(0xE5AF35), (x, y) => Oval((x + 0.24f) * 0.8f - (y - cy) * 0.6f, (x + 0.24f) * 0.6f + (y - cy) * 0.8f, 0f, 0f, 0.27f, 0.14f));
                    }
                    Layer(Palette.Hex(0xF3C64B), (x, y) => Oval(x, y, 0f, 0.78f, 0.13f, 0.2f));
                    break;
                case "Cotton":
                    Layer(Palette.Hex(0x7A5434), (x, y) => Poly(x, y, -0.6f, -0.35f, 0f, -0.9f, 0.6f, -0.35f, 0f, -0.1f));
                    Layer(Palette.Hex(0xE4DDCB), (x, y) => Mathf.Min(Disc(x, y, -0.38f, 0f, 0.42f), Disc(x, y, 0.38f, 0f, 0.42f)));
                    Layer(Color.white, (x, y) => Mathf.Min(Disc(x, y, 0f, 0.36f, 0.46f), Disc(x, y, 0f, -0.12f, 0.36f)));
                    break;
                case "Salt":
                    Layer(Palette.Hex(0x8CC4D6), (x, y) => Rect(x, y, 0f, 0f, 0.6f, 0.6f, 0.08f, 20f));
                    Layer(Palette.Hex(0xD6F0F7), (x, y) => Rect(x, y, -0.08f, 0.1f, 0.42f, 0.4f, 0.06f, 20f));
                    Layer(Color.white, (x, y) => Rect(x, y, -0.2f, 0.25f, 0.14f, 0.12f, 0.04f, 20f));
                    break;
                case "Iron":
                    Layer(Palette.Hex(0x8A4A34), (x, y) => Poly(x, y, -0.9f, -0.5f, -0.6f, 0.1f, 0.6f, 0.1f, 0.9f, -0.5f));
                    Layer(Palette.Hex(0xC97B59), (x, y) => Poly(x, y, -0.55f, 0.06f, -0.3f, 0.6f, 0.3f, 0.6f, 0.55f, 0.06f));
                    Layer(Palette.Hex(0xE6A582), (x, y) => Rect(x, y, 0f, 0.48f, 0.26f, 0.07f));
                    break;
                case "Carpet":
                    Layer(brass, (x, y) => Rect(x, y, 0f, 0f, 0.62f, 0.88f, 0.03f));
                    Layer(Palette.Hex(0xB0283C), (x, y) => Rect(x, y, 0f, 0f, 0.62f, 0.72f, 0.02f));
                    Layer(white, (x, y) => Mathf.Abs(Rect(x, y, 0f, 0f, 0.46f, 0.56f)) - 0.035f);
                    Layer(brass, (x, y) => Rect(x, y, 0f, 0f, 0.26f, 0.26f, 0f, 45f));
                    Layer(Palette.Teal, (x, y) => Rect(x, y, 0f, 0f, 0.14f, 0.14f, 0f, 45f));
                    break;
                case "coin":
                    Layer(Palette.Hex(0xB97A1C), (x, y) => Disc(x, y, 0f, 0f, 0.88f));
                    Layer(brass, (x, y) => Disc(x, y, 0f, 0.05f, 0.8f));
                    Layer(Palette.Hex(0xFFDA7A), (x, y) => Mathf.Abs(Disc(x, y, 0f, 0.05f, 0.62f)) - 0.05f);
                    Layer(Palette.Hex(0xB97A1C), (x, y) => Rect(x, y, 0f, 0.05f, 0.26f, 0.26f, 0f, 45f));
                    break;
                case "star": Layer(Color.white, (x, y) => Poly(x, y, StarPoints)); break;
                case "person":
                    Layer(Color.white, (x, y) => Disc(x, y, 0f, 0.42f, 0.32f));
                    Layer(Color.white, (x, y) => Mathf.Max(Oval(x, y, 0f, -0.75f, 0.68f, 0.78f), -0.8f - y));
                    break;
                case "town":
                    Layer(Color.white, (x, y) => Rect(x, y, 0f, -0.32f, 0.62f, 0.48f, 0.03f));
                    Layer(Color.white, (x, y) => Poly(x, y, -0.88f, 0.08f, 0f, 0.82f, 0.88f, 0.08f));
                    Layer(ink, (x, y) => Rect(x, y, 0f, -0.5f, 0.16f, 0.3f, 0.03f));
                    break;
                case "clock":
                    Layer(Color.white, (x, y) => Mathf.Abs(Disc(x, y, 0f, 0f, 0.72f)) - 0.1f);
                    Layer(Color.white, (x, y) => Mathf.Min(Rect(x, y, 0f, 0.2f, 0.07f, 0.27f, 0.05f), Rect(x, y, 0.16f, 0f, 0.22f, 0.07f, 0.05f)));
                    break;
                case "rail":
                    for (int i = -2; i <= 2; i++)
                    {
                        float cy = i * 0.36f;
                        Layer(wood, (x, y) => Rect(x, y, 0f, cy, 0.78f, 0.1f, 0.03f));
                    }
                    Layer(Palette.Hex(0xE3E7EC), (x, y) => Rect(Mathf.Abs(x), y, 0.42f, 0f, 0.08f, 0.94f, 0.02f));
                    break;
                case "bulldoze":
                    Layer(wood, (x, y) => Rect(x, y, -0.05f, -0.15f, 0.09f, 0.85f, 0.04f, -45f));
                    Layer(Palette.Hex(0xE3E7EC), (x, y) => Mathf.Max(Mathf.Abs(Disc(x, y, -0.35f, -0.35f, 1.1f)) - 0.12f, 0.02f - Mathf.Min(x + 0.12f, y + 0.12f)));
                    break;
                case "undo":
                case "redo":
                    float m = name == "undo" ? 1f : -1f;
                    Layer(Color.white, (x, y) => Mathf.Max(Mathf.Abs(Disc(x, y, 0.05f * m, -0.1f, 0.55f)) - 0.1f, Mathf.Min(-0.1f - y, x * m) - 0.02f));
                    Layer(Color.white, (x, y) => Poly(x * m, y, -0.9f, 0.45f, -0.05f, 0.95f, -0.05f, -0.05f));
                    break;
                case "lock":
                    Layer(Color.white, (x, y) => Mathf.Max(Mathf.Abs(Disc(x, y, 0f, 0.2f, 0.4f)) - 0.1f, 0.1f - y));
                    Layer(Color.white, (x, y) => Rect(x, y, 0f, -0.32f, 0.62f, 0.46f, 0.1f));
                    Layer(ink, (x, y) => Mathf.Min(Disc(x, y, 0f, -0.22f, 0.13f), Rect(x, y, 0f, -0.42f, 0.05f, 0.18f)));
                    break;
                case "pause": Layer(Color.white, (x, y) => Rect(Mathf.Abs(x), y, 0.32f, 0f, 0.15f, 0.6f, 0.05f)); break;
                case "speed":
                    Layer(Color.white, (x, y) => Poly(x, y, -0.8f, -0.6f, 0f, 0f, -0.8f, 0.6f));
                    Layer(Color.white, (x, y) => Poly(x, y, 0f, -0.6f, 0.8f, 0f, 0f, 0.6f));
                    break;
                case "turn":
                    Layer(Color.white, (x, y) => Mathf.Min(Rect(x, y, -0.1f, 0.35f, 0.5f, 0.1f), Poly(x, y, 0.3f, 0.75f, 0.9f, 0.35f, 0.3f, -0.05f)));
                    Layer(Color.white, (x, y) => Mathf.Min(Rect(x, y, 0.1f, -0.35f, 0.5f, 0.1f), Poly(x, y, -0.3f, 0.05f, -0.9f, -0.35f, -0.3f, -0.75f)));
                    break;
                case "eye":
                    Layer(Color.white, (x, y) => Mathf.Max(Disc(x, y, 0f, -0.5f, 1.02f), Disc(x, y, 0f, 0.5f, 1.02f)));
                    Layer(ink, (x, y) => Disc(x, y, 0f, 0f, 0.32f));
                    Layer(Color.white, (x, y) => Disc(x, y, 0.1f, 0.1f, 0.11f));
                    break;
                case "Cargo":
                    Layer(wood, (x, y) => Rect(x, y, 0f, 0.05f, 0.88f, 0.36f, 0.04f));
                    Layer(Palette.Hex(0xC48A52), (x, y) => Rect(x, y, 0f, 0.05f, 0.88f, 0.05f));
                    Layer(ink, (x, y) => Disc(Mathf.Abs(x), y, 0.48f, -0.48f, 0.24f));
                    break;
                case "Passenger":
                    Layer(Palette.Hex(0x3E5B7C), (x, y) => Rect(x, y, 0f, 0.1f, 0.9f, 0.5f, 0.06f));
                    Layer(Palette.Hex(0xFFE2A0), (x, y) => Mathf.Min(Rect(x, y, 0f, 0.24f, 0.17f, 0.19f, 0.03f), Rect(Mathf.Abs(x), y, 0.52f, 0.24f, 0.17f, 0.19f, 0.03f)));
                    Layer(white, (x, y) => Rect(x, y, 0f, 0.64f, 0.96f, 0.08f, 0.04f));
                    Layer(ink, (x, y) => Disc(Mathf.Abs(x), y, 0.48f, -0.48f, 0.24f));
                    break;
                case "Engine":
                    Layer(brass, (x, y) => Mathf.Max(Mathf.Abs(Disc(x, y, 0f, -0.25f, 0.75f)) - 0.12f, -0.3f - y));
                    Layer(Palette.Hex(0xE2573A), (x, y) => Rect(x, y, 0.2f, 0f, 0.07f, 0.45f, 0.04f, -40f));
                    Layer(white, (x, y) => Disc(x, y, 0f, -0.25f, 0.15f));
                    break;
                case "Boiler":
                    Layer(Palette.Hex(0xE2573A), (x, y) => Poly(x, y, -0.55f, -0.4f, -0.45f, 0.2f, -0.15f, 0.05f, 0.05f, 0.9f, 0.5f, 0.15f, 0.55f, -0.4f, 0.2f, -0.85f, -0.25f, -0.85f));
                    Layer(brass, (x, y) => Poly(x, y, -0.25f, -0.5f, 0f, 0.2f, 0.27f, -0.45f, 0.08f, -0.8f, -0.1f, -0.8f));
                    break;
                case "Hopper":
                    Layer(wood, (x, y) => Rect(x, y, 0f, -0.1f, 0.65f, 0.6f, 0.05f));
                    Layer(Palette.Hex(0xD69C62), (x, y) => Mathf.Min(Mathf.Abs(Rect(x, y, 0f, -0.1f, 0.55f, 0.5f)) - 0.07f, Rect(x, y, 0f, -0.1f, 0.07f, 0.65f, 0f, 45f)));
                    break;
                case "Comfort":
                    Layer(Palette.Hex(0xB0283C), (x, y) => Mathf.Min(Rect(x, y, 0f, 0.25f, 0.55f, 0.5f, 0.2f), Rect(x, y, 0f, -0.4f, 0.8f, 0.3f, 0.12f)));
                    Layer(Palette.Hex(0xD9566A), (x, y) => Rect(x, y, 0f, -0.2f, 0.5f, 0.16f, 0.08f));
                    Layer(wood, (x, y) => Rect(Mathf.Abs(x), y, 0.55f, -0.8f, 0.08f, 0.13f));
                    break;
                case "check": Layer(Color.white, (x, y) => Mathf.Min(Rect(x, y, -0.4f, -0.2f, 0.12f, 0.42f, 0.05f, 45f), Rect(x, y, 0.2f, 0.05f, 0.12f, 0.78f, 0.05f, -40f))); break;
                case "disc": Layer(Color.white, (x, y) => Disc(x, y, 0f, 0f, 0.95f)); break;
                case "arrow": Layer(Color.white, (x, y) => Poly(x, y, -0.7f, 0.5f, 0f, -0.75f, 0.7f, 0.5f)); break;
                default: Layer(Color.magenta, (x, y) => Rect(x, y, 0f, 0f, 0.8f, 0.8f)); break;
            }
        }
    }
}
