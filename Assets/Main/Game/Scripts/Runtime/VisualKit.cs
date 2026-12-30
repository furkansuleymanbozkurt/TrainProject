using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// Materials and fonts the generated world and UI draw with. Real assets, so a build keeps their
    /// shader variants. Lives in Resources; made by the menu Steppe Rails/Build Scene.
    /// </summary>
    public sealed class VisualKit : ScriptableObject
    {
        public Material matte;
        public Material metal;
        public Material glow;
        public Material water;
        public Material overlay;
        public Material smoke;
        public Font titleFont;
        public Font bodyFont;
        public Font boldFont;

        private static VisualKit _instance;

        public static VisualKit Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<VisualKit>("VisualKit");
                return _instance;
            }
        }

        /// <summary>Points the shared materials at this run's palette texture.</summary>
        public void Prepare()
        {
            foreach (var m in new[] { matte, metal, glow, overlay })
            {
                m.SetTexture("_BaseMap", Palette.Texture);
                if (m == glow) m.SetTexture("_EmissionMap", Palette.Texture);
            }
        }
    }
}
