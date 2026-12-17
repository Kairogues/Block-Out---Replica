using System.Collections.Generic;
using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
    [CreateAssetMenu(fileName = "LevelCatalog", menuName = "Block Out/Level Catalog", order = 1)]
    public class LevelCatalog : ScriptableObject
    {
        [SerializeField] private List<LevelData> levels = new List<LevelData>();

        public IReadOnlyList<LevelData> Levels => levels;
        public int Count => levels != null ? levels.Count : 0;

        public LevelData GetLevel(int index)
        {
            if (levels == null || index < 0 || index >= levels.Count)
            {
                return null;
            }

            return levels[index];
        }
    }
}
