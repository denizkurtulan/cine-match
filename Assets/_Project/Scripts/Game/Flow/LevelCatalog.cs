using System.Collections.Generic;
using UnityEngine;

namespace Match3.Game
{
    [CreateAssetMenu(menuName = "Match3/Level Catalog", fileName = "LevelCatalog")]
    public sealed class LevelCatalog : ScriptableObject
    {
        public List<LevelAsset> levels = new List<LevelAsset>();
    }
}
