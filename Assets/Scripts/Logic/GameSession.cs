using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Logic
{
    public enum GameStatus
    {
        Ready = 0,
        Playing = 1,
        Won = 2,
        Lost = 3
    }

    public sealed class GameSession
    {
        private readonly List<Vector2Int> _pathBuffer = new List<Vector2Int>(32);

        public BoardState Board { get; private set; }
        public LevelData Level => Board.Level;
        public GameStatus Status { get; private set; }
        public float RemainingSeconds { get; private set; }
        public int ActiveDragBlockId { get; private set; } = -1;
        public bool IsDragging => ActiveDragBlockId >= 0;
        public bool IsInputLocked => Status == GameStatus.Won || Status == GameStatus.Lost;

        public event Action<int, Vector2Int, Vector2Int> BlockMoved;
        public event Action<int, int, Vector2Int> BlockExited;
        public event Action FrozenCountsChanged;
        public event Action<float> TimerChanged;
        public event Action<GameStatus> StatusChanged;
        public event Action SessionReset;

        public GameSession(LevelData level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            Board = new BoardState(level);
            RemainingSeconds = Math.Max(0f, level.TimerSeconds);
            Status = GameStatus.Ready;
            ActiveDragBlockId = -1;
        }

        public bool TryBeginDrag(int blockId)
        {
            if (IsInputLocked || IsDragging)
            {
                return false;
            }

            if (!Board.IsValidBlockId(blockId) || !Board.CanBlockMove(blockId))
            {
                return false;
            }

            ActiveDragBlockId = blockId;

            if (Status == GameStatus.Ready)
            {
                Status = GameStatus.Playing;
                StatusChanged?.Invoke(Status);
            }

            return true;
        }

        public bool UpdateDragAnchor(Vector2Int candidateAnchor)
        {
            if (!IsDragging || Status != GameStatus.Playing)
            {
                return false;
            }

            int blockId = ActiveDragBlockId;
            if (!BoardRules.TryFindShortestPath(Board, blockId, candidateAnchor, _pathBuffer))
            {
                return false;
            }

            Vector2Int originalAnchor = Board.GetBlockAnchor(blockId);

            for (int i = 0; i < _pathBuffer.Count; i++)
            {
                Vector2Int stepAnchor = _pathBuffer[i];
                if (BoardRules.TryFindMatchingGateExit(Board, blockId, stepAnchor, out int gateIndex))
                {
                    if (stepAnchor != originalAnchor)
                    {
                        Board.SetBlockAnchor(blockId, stepAnchor);
                        BlockMoved?.Invoke(blockId, originalAnchor, stepAnchor);
                    }

                    HandleBlockExit(blockId, gateIndex, stepAnchor);
                    return true;
                }
            }

            if (candidateAnchor != originalAnchor)
            {
                Board.SetBlockAnchor(blockId, candidateAnchor);
                BlockMoved?.Invoke(blockId, originalAnchor, candidateAnchor);
            }

            return true;
        }

        public void EndDrag()
        {
            ActiveDragBlockId = -1;
        }

        public bool TryGetActiveBlockAnchor(int blockId, out Vector2Int anchor)
        {
            if (Board.IsValidBlockId(blockId) && !Board.IsBlockExited(blockId))
            {
                anchor = Board.GetBlockAnchor(blockId);
                return true;
            }

            anchor = Vector2Int.zero;
            return false;
        }

        public void Tick(float deltaTime)
        {
            if (Status != GameStatus.Playing || deltaTime <= 0f)
            {
                return;
            }

            float nextSeconds = RemainingSeconds - deltaTime;
            if (nextSeconds < 0f)
            {
                nextSeconds = 0f;
            }

            RemainingSeconds = nextSeconds;
            TimerChanged?.Invoke(RemainingSeconds);

            if (RemainingSeconds <= 0f && Board.RemainingBlockCount > 0)
            {
                ActiveDragBlockId = -1;
                Status = GameStatus.Lost;
                StatusChanged?.Invoke(Status);
            }
        }

        public void Restart()
        {
            LevelData level = Level;
            Board = new BoardState(level);
            ActiveDragBlockId = -1;
            RemainingSeconds = Math.Max(0f, level.TimerSeconds);
            Status = GameStatus.Ready;

            SessionReset?.Invoke();
            TimerChanged?.Invoke(RemainingSeconds);
            StatusChanged?.Invoke(Status);
        }

        private void HandleBlockExit(int blockId, int gateIndex, Vector2Int exitAnchor)
        {
            Board.MarkBlockExited(blockId);
            ActiveDragBlockId = -1;

            BlockExited?.Invoke(blockId, gateIndex, exitAnchor);

            if (DidAnyFrozenCountChange())
            {
                FrozenCountsChanged?.Invoke();
            }

            if (Board.RemainingBlockCount == 0 && Status == GameStatus.Playing)
            {
                Status = GameStatus.Won;
                StatusChanged?.Invoke(Status);
            }
        }

        private bool DidAnyFrozenCountChange()
        {
            int newExitedCount = Board.ExitedCount;
            for (int i = 0; i < Board.BlockCount; i++)
            {
                if (Board.IsBlockExited(i))
                {
                    continue;
                }

                int initialFreeze = Board.GetInitialFreezeCount(i);
                if (initialFreeze > 0 && initialFreeze >= newExitedCount)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
