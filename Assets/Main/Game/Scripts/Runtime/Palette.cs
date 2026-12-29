using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Runtime
{
    /// <summary>
    /// Steppe colours. Every colour a model asks for becomes one texel of a shared texture, so the
    /// whole world draws with a handful of materials.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Sand = Hex(0xE0B27A);
        public static readonly Color SandDark = Hex(0xC8945C);
        public static readonly Color Rust = Hex(0xB5482A);
        public static readonly Color RustDark = Hex(0x8A3420);
        public static readonly Color Clay = Hex(0xB06A45);
        public static readonly Color Adobe = Hex(0xE8CDA2);
        public static readonly Color Stone = Hex(0x9A8D80);
        public static readonly Color StoneDark = Hex(0x6F665E);
        public static readonly Color Rock = Hex(0x8C5F45);
        public static readonly Color Iron = Hex(0x2B2D33);
        public static readonly Color Steel = Hex(0x8E949C);
        public static readonly Color Brass = Hex(0xD9A441);
        public static readonly Color Wood = Hex(0x7A4E2F);
        public static readonly Color WoodDark = Hex(0x55351F);
        public static readonly Color Plank = Hex(0xA87648);
        public static readonly Color Cream = Hex(0xF5E8CC);
        public static readonly Color Leaf = Hex(0x6F8145);
        public static readonly Color LeafDark = Hex(0x55683A);
        public static readonly Color Grass = Hex(0xB9A150);
        public static readonly Color Teal = Hex(0x2F6B66);
        public static readonly Color Navy = Hex(0x2C4058);
        public static readonly Color Ok = new Color(0.35f, 0.85f, 0.45f);
        public static readonly Color Bad = new Color(0.95f, 0.3f, 0.25f);

        public static Color GoodColor(Good good)
        {
            switch (good)
            {
                case Good.Coal: return Hex(0x26262B);
                case Good.Grain: return Hex(0xEBC04A);
                case Good.Cotton: return Hex(0xF7F3EA);
                case Good.Salt: return Hex(0xBFE0EA);
                case Good.Iron: return Hex(0xA4664A);
                default: return Hex(0xA82A3C);
            }
        }

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        private const int Size = 32;
        private static readonly Dictionary<Color32, Vector2> Slots = new Dictionary<Color32, Vector2>();
        private static Texture2D _texture;
        private static bool _dirty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Slots.Clear();
            _texture = null;
            _dirty = false;
        }

        public static Texture2D Texture
        {
            get
            {
                if (_texture == null)
                {
                    _texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Palette" };
                    Slots.Clear();
                }
                return _texture;
            }
        }

        public static Vector2 Uv(Color color)
        {
            Color32 key = color;
            key.a = 255;
            var texture = Texture;
            if (Slots.TryGetValue(key, out var uv)) return uv;

            int i = Mathf.Min(Slots.Count, Size * Size - 1);
            texture.SetPixel(i % Size, i / Size, key);
            uv = new Vector2((i % Size + 0.5f) / Size, (i / Size + 0.5f) / Size);
            Slots[key] = uv;
            _dirty = true;
            return uv;
        }

        /// <summary>Uploads colours added since the last call.</summary>
        public static void Flush()
        {
            if (!_dirty) return;
            _texture.Apply(false);
            _dirty = false;
        }

        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }

    public static class UIInput
    {
        public static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
