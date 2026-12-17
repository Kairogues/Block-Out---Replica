using System;
using System.Collections.Generic;
using BlockOut.Unity;
using UnityEngine;

namespace BlockOut.Logic
{
    public sealed class BoardState
    {
        public const int EmptyCell = -1;
        public const int WallCell = -2;

        private readonly bool[] _walls;
        private readonly int[] _occupancy;
        private readonly Vector2Int[] _blockAnchors;
        private readonly bool[] _blockExited;
        private readonly Vector2Int[][] _blockOffsets;
        private readonly BlockColor[] _blockColors;
        private readonly int[] _initialFreezeCounts;

        public LevelData Level { get; }
        public int Width { get; }
        public int Height { get; }
        public int BlockCount { get; }
        public int ExitedCount { get; private set; }
        public int RemainingBlockCount => BlockCount - ExitedCount;

        public BoardState(LevelData level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            if (level.Width <= 0 || level.Height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(level), "Level dimensions must be positive.");
            }

            Level = level;
            Width = level.Width;
            Height = level.Height;

            int cellCount = Width * Height;
            _walls = new bool[cellCount];
            _occupancy = new int[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                _occupancy[i] = EmptyCell;
            }

            IReadOnlyList<Vector2Int> wallList = level.Walls;
            if (wallList != null)
            {
                for (int i = 0; i < wallList.Count; i++)
                {
                    Vector2Int wall = wallList[i];
                    if (IsInBounds(wall.x, wall.y))
                    {
                        int idx = ToIndex(wall.x, wall.y);
                        _walls[idx] = true;
                        _occupancy[idx] = WallCell;
                    }
                }
            }

            IReadOnlyList<BlockEntry> blockList = level.Blocks;
            BlockCount = blockList != null ? blockList.Count : 0;
            _blockAnchors = new Vector2Int[BlockCount];
            _blockExited = new bool[BlockCount];
            _blockOffsets = new Vector2Int[BlockCount][];
            _blockColors = new BlockColor[BlockCount];
            _initialFreezeCounts = new int[BlockCount];

            for (int blockId = 0; blockId < BlockCount; blockId++)
            {
                BlockEntry entry = blockList[blockId];
                _blockAnchors[blockId] = entry.Anchor;
                _blockColors[blockId] = entry.Color;
                _initialFreezeCounts[blockId] = Math.Max(0, entry.FreezeCount);

                IReadOnlyList<Vector2Int> srcOffsets = entry.Offsets;
                if (srcOffsets != null && srcOffsets.Count > 0)
                {
                    Vector2Int[] copy = new Vector2Int[srcOffsets.Count];
                    for (int j = 0; j < srcOffsets.Count; j++)
                    {
                        copy[j] = srcOffsets[j];
                    }
                    _blockOffsets[blockId] = copy;
                }
                else
                {
                    _blockOffsets[blockId] = new[] { Vector2Int.zero };
                }

                StampBlock(blockId, _blockAnchors[blockId]);
            }
        }

        private BoardState(BoardState source)
        {
            Level = source.Level;
            Width = source.Width;
            Height = source.Height;
            BlockCount = source.BlockCount;
            ExitedCount = source.ExitedCount;

            _walls = source._walls; // Static per LevelData
            _blockOffsets = source._blockOffsets; // Static per LevelData
            _blockColors = source._blockColors; // Static per LevelData
            _initialFreezeCounts = source._initialFreezeCounts; // Static per LevelData

            _occupancy = (int[])source._occupancy.Clone();
            _blockAnchors = (Vector2Int[])source._blockAnchors.Clone();
            _blockExited = (bool[])source._blockExited.Clone();
        }

        public BoardState Clone()
        {
            return new BoardState(this);
        }

        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        public bool IsInBounds(Vector2Int cell)
        {
            return IsInBounds(cell.x, cell.y);
        }

        public bool IsWall(int x, int y)
        {
            return !IsInBounds(x, y) || _walls[ToIndex(x, y)];
        }

        public bool IsWall(Vector2Int cell)
        {
            return IsWall(cell.x, cell.y);
        }

        public int GetOccupant(int x, int y)
        {
            if (!IsInBounds(x, y))
            {
                return WallCell;
            }

            return _occupancy[ToIndex(x, y)];
        }

        public int GetOccupant(Vector2Int cell)
        {
            return GetOccupant(cell.x, cell.y);
        }

        public bool IsSolidForBlock(int x, int y, int movingBlockId)
        {
            int occupant = GetOccupant(x, y);
            return occupant != EmptyCell && occupant != movingBlockId;
        }

        public bool IsValidBlockId(int blockId)
        {
            return blockId >= 0 && blockId < BlockCount;
        }

        public Vector2Int GetBlockAnchor(int blockId)
        {
            ValidateBlockId(blockId);
            return _blockAnchors[blockId];
        }

        public int GetBlockOffsetCount(int blockId)
        {
            ValidateBlockId(blockId);
            return _blockOffsets[blockId].Length;
        }

        public Vector2Int GetBlockOffset(int blockId, int offsetIndex)
        {
            ValidateBlockId(blockId);
            return _blockOffsets[blockId][offsetIndex];
        }

        public BlockColor GetBlockColor(int blockId)
        {
            ValidateBlockId(blockId);
            return _blockColors[blockId];
        }

        public int GetInitialFreezeCount(int blockId)
        {
            ValidateBlockId(blockId);
            return _initialFreezeCounts[blockId];
        }

        public int GetRemainingFreezeCount(int blockId)
        {
            ValidateBlockId(blockId);
            int initial = _initialFreezeCounts[blockId];
            if (initial <= 0)
            {
                return 0;
            }

            int remaining = initial - ExitedCount;
            return remaining > 0 ? remaining : 0;
        }

        public bool IsBlockExited(int blockId)
        {
            ValidateBlockId(blockId);
            return _blockExited[blockId];
        }

        public bool IsBlockFrozen(int blockId)
        {
            ValidateBlockId(blockId);
            return !_blockExited[blockId] && GetRemainingFreezeCount(blockId) > 0;
        }

        public bool CanBlockMove(int blockId)
        {
            ValidateBlockId(blockId);
            return !_blockExited[blockId] && GetRemainingFreezeCount(blockId) == 0;
        }

        public bool HasRemainingBlocksOfColor(BlockColor color)
        {
            for (int blockId = 0; blockId < BlockCount; blockId++)
            {
                if (!_blockExited[blockId] && _blockColors[blockId] == color)
                {
                    return true;
                }
            }

            return false;
        }

        public void SetBlockAnchor(int blockId, Vector2Int newAnchor)
        {
            ValidateBlockId(blockId);
            if (_blockExited[blockId])
            {
                throw new InvalidOperationException($"Cannot move exited Block {blockId}.");
            }

            if (_blockAnchors[blockId] == newAnchor)
            {
                return;
            }

            ClearBlock(blockId, _blockAnchors[blockId]);
            _blockAnchors[blockId] = newAnchor;
            StampBlock(blockId, newAnchor);
        }

        public void MarkBlockExited(int blockId)
        {
            ValidateBlockId(blockId);
            if (_blockExited[blockId])
            {
                return;
            }

            ClearBlock(blockId, _blockAnchors[blockId]);
            _blockExited[blockId] = true;
            ExitedCount++;
        }

        private void ClearBlock(int blockId, Vector2Int anchor)
        {
            Vector2Int[] offsets = _blockOffsets[blockId];
            for (int i = 0; i < offsets.Length; i++)
            {
                int x = anchor.x + offsets[i].x;
                int y = anchor.y + offsets[i].y;
                if (IsInBounds(x, y))
                {
                    int idx = ToIndex(x, y);
                    if (_occupancy[idx] == blockId)
                    {
                        _occupancy[idx] = _walls[idx] ? WallCell : EmptyCell;
                    }
                }
            }
        }

        private void StampBlock(int blockId, Vector2Int anchor)
        {
            Vector2Int[] offsets = _blockOffsets[blockId];
            for (int i = 0; i < offsets.Length; i++)
            {
                int x = anchor.x + offsets[i].x;
                int y = anchor.y + offsets[i].y;
                if (IsInBounds(x, y))
                {
                    int idx = ToIndex(x, y);
                    if (!_walls[idx])
                    {
                        _occupancy[idx] = blockId;
                    }
                }
            }
        }

        private int ToIndex(int x, int y)
        {
            return y * Width + x;
        }

        private void ValidateBlockId(int blockId)
        {
            if (blockId < 0 || blockId >= BlockCount)
            {
                throw new ArgumentOutOfRangeException(nameof(blockId), $"Invalid Block ID {blockId}.");
            }
        }
    }
}
