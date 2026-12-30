using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The campaign as an asset: maps, prices and star times can be tuned without touching code.</summary>
    [CreateAssetMenu(menuName = "Steppe Rails/Level Catalog")]
    public sealed class LevelCatalogAsset : ScriptableObject
    {
        [SerializeField] private LevelSource[] levels;

        private static LevelSource[] _loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _loaded = null;

        public static LevelSource[] Levels
        {
            get
            {
                if (_loaded != null) return _loaded;
                var asset = Resources.Load<LevelCatalogAsset>("Levels");
                _loaded = asset != null && asset.levels != null && asset.levels.Length > 0 ? asset.levels : LevelCatalog.All();
                return _loaded;
            }
        }

        public void Fill(LevelSource[] source) => levels = source;
    }
}
