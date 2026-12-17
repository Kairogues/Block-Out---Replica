using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Logic
{
    [Serializable]
    public class BlockEntry
    {
        [SerializeField] private BlockColor color = BlockColor.Red;
        [SerializeField] private Vector2Int anchor;
        [SerializeField] private List<Vector2Int> offsets = new List<Vector2Int> { Vector2Int.zero };
        [SerializeField] private int freezeCount;

        public BlockColor Color => color;
        public Vector2Int Anchor => anchor;
        public IReadOnlyList<Vector2Int> Offsets => offsets;
        public int FreezeCount => freezeCount;
    }

    [Serializable]
    public class GateEntry
    {
        [SerializeField] private BlockColor color = BlockColor.Red;
        [SerializeField] private Vector2Int anchorCell;
        [SerializeField] private GateDirection outwardDirection = GateDirection.Up;
        [SerializeField] private int span = 1;

        public BlockColor Color => color;
        public Vector2Int AnchorCell => anchorCell;
        public GateDirection OutwardDirection => outwardDirection;
        public int Span => span;
    }

    [CreateAssetMenu(fileName = "Level_01", menuName = "Block Out/Level Data", order = 0)]
    public class LevelData : ScriptableObject
    {
        [SerializeField] private string levelName = "Level 1";
        [SerializeField] private int width = 5;
        [SerializeField] private int height = 5;
        [SerializeField] private float timerSeconds = 120f;
        [SerializeField] private List<Vector2Int> walls = new List<Vector2Int>();
        [SerializeField] private List<BlockEntry> blocks = new List<BlockEntry>();
        [SerializeField] private List<GateEntry> gates = new List<GateEntry>();

        public string LevelName => levelName;
        public string DisplayName => string.IsNullOrWhiteSpace(levelName) ? name : levelName;
        public int Width => width;
        public int Height => height;
        public float TimerSeconds => timerSeconds;
        public IReadOnlyList<Vector2Int> Walls => walls;
        public IReadOnlyList<BlockEntry> Blocks => blocks;
        public IReadOnlyList<GateEntry> Gates => gates;
    }
}
