using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Runtime
{
    /// <summary>Steppe colours and cached flat materials, so low-poly props need no asset files.</summary>
    public static class Palette
    {
        public static readonly Color Sand = new Color(0.86f, 0.68f, 0.45f);
        public static readonly Color SandDark = new Color(0.74f, 0.55f, 0.34f);
        public static readonly Color Rust = new Color(0.78f, 0.36f, 0.16f);
        public static readonly Color Clay = new Color(0.69f, 0.42f, 0.27f);
        public static readonly Color Adobe = new Color(0.91f, 0.78f, 0.6f);
        public static readonly Color Stone = new Color(0.55f, 0.5f, 0.46f);
        public static readonly Color Rock = new Color(0.47f, 0.38f, 0.32f);
        public static readonly Color Iron = new Color(0.17f, 0.17f, 0.19f);
        public static readonly Color Brass = new Color(0.85f, 0.65f, 0.25f);
        public static readonly Color Wood = new Color(0.45f, 0.29f, 0.17f);
        public static readonly Color Cactus = new Color(0.38f, 0.52f, 0.3f);
        public static readonly Color Cream = new Color(0.96f, 0.91f, 0.8f);
        public static readonly Color Ok = new Color(0.35f, 0.85f, 0.45f);
        public static readonly Color Bad = new Color(0.95f, 0.3f, 0.25f);

        public static Color GoodColor(Good good)
        {
            switch (good)
            {
                case Good.Coal: return new Color(0.12f, 0.12f, 0.13f);
                case Good.Grain: return new Color(0.93f, 0.78f, 0.3f);
                case Good.Cotton: return new Color(0.97f, 0.96f, 0.93f);
                default: return new Color(0.82f, 0.86f, 0.9f);
            }
        }

        private static readonly Dictionary<Color, Material> Cache = new Dictionary<Color, Material>();
        private static Shader _lit;

        public static Material Mat(Color color)
        {
            if (Cache.TryGetValue(color, out var m) && m != null) return m;

            m = new Material(LitShader()) { color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            Cache[color] = m;
            return m;
        }

        public static Shader LitShader()
        {
            if (_lit != null) return _lit;
            _lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_lit == null) _lit = Shader.Find("Standard");
            return _lit;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color, string name = null, Quaternion? rotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            return go;
        }

        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }

    public static class UIInput
    {
        public static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
