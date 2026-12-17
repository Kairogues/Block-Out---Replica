using System;
using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
    public readonly struct DragSweepConfig
    {
        public float MaxSpeedCellsPerSec { get; }
        public float MaxSubStepCells { get; }
        public float HitboxSize { get; }

        public DragSweepConfig(float maxSpeedCellsPerSec, float maxSubStepCells, float hitboxSize)
        {
            MaxSpeedCellsPerSec = Mathf.Max(0f, maxSpeedCellsPerSec);
            MaxSubStepCells = Mathf.Max(0.01f, maxSubStepCells);
            HitboxSize = Mathf.Clamp(hitboxSize, 0.55f, 0.99f);
        }

        public static DragSweepConfig Default => new DragSweepConfig(
            BoardDragSweep.DefaultMaxSpeedCellsPerSec,
            BoardDragSweep.DefaultMaxSubStepCells,
            BoardDragSweep.DefaultHitboxSize);
    }

    /// <summary>
    /// Pure-math axis-separated continuous drag sweep directly against BoardState integer occupancy (ADR-0001).
    /// Zero Rigidbody or Unity Physics solver involvement.
    /// </summary>
    public static class BoardDragSweep
    {
        public const float DefaultHitboxSize = 0.80f;
        public const float DefaultMaxSpeedCellsPerSec = 32f;
        public const float DefaultMaxSubStepCells = 0.25f;
        private const float ContactEpsilon = 1e-4f;
        private const float BlockedProbeStep = 0.01f;

        public static Vector2 SweepTowardTarget(
            BoardState board,
            int blockId,
            Vector2 currentPos,
            Vector2 targetPos,
            float deltaTime,
            DragSweepConfig config,
            Action<Vector2Int> onSubStepSnapped,
            Func<bool> shouldContinue)
        {
            if (board == null || !board.IsValidBlockId(blockId) || !board.CanBlockMove(blockId))
            {
                return currentPos;
            }

            float clampedDt = Mathf.Clamp(deltaTime, 0f, 0.1f);
            float maxMove = config.MaxSpeedCellsPerSec * clampedDt;
            float margin = (1f - config.HitboxSize) * 0.5f;

            Vector2 effectiveDelta = targetPos - currentPos;

            // Zero out any axis currently flush-blocked against an obstacle before clamping Euclidean speed,
            // so pushing past a Wall never steals speed from sliding along the unobstructed axis
            // while keeping diagonal free-space speed strictly <= MaxSpeedCellsPerSec.
            if (Mathf.Abs(effectiveDelta.x) > ContactEpsilon)
            {
                float probeX = SweepAxis(board, blockId, currentPos.x, currentPos.y, Mathf.Sign(effectiveDelta.x) * BlockedProbeStep, margin, isX: true);
                if (Mathf.Abs(probeX - currentPos.x) <= ContactEpsilon * 0.5f)
                {
                    effectiveDelta.x = 0f;
                }
            }

            if (Mathf.Abs(effectiveDelta.y) > ContactEpsilon)
            {
                float probeY = SweepAxis(board, blockId, currentPos.x, currentPos.y, Mathf.Sign(effectiveDelta.y) * BlockedProbeStep, margin, isX: false);
                if (Mathf.Abs(probeY - currentPos.y) <= ContactEpsilon * 0.5f)
                {
                    effectiveDelta.y = 0f;
                }
            }

            Vector2 totalDelta = maxMove > 0f
                ? Vector2.ClampMagnitude(effectiveDelta, maxMove)
                : Vector2.zero;

            float dist = totalDelta.magnitude;
            int subSteps = Mathf.Max(1, Mathf.CeilToInt(dist / config.MaxSubStepCells));
            Vector2 stepDelta = totalDelta / subSteps;
            Vector2 pos = currentPos;

            for (int i = 0; i < subSteps; i++)
            {
                pos = StepSingle(board, blockId, pos, stepDelta, config.HitboxSize);

                Vector2Int snapped = new Vector2Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y));
                onSubStepSnapped?.Invoke(snapped);

                if (shouldContinue != null && !shouldContinue())
                {
                    break;
                }
            }

            return pos;
        }

        public static Vector2 StepSingle(
            BoardState board,
            int blockId,
            Vector2 currentPos,
            Vector2 delta,
            float hitboxSize = DefaultHitboxSize)
        {
            if (board == null || !board.IsValidBlockId(blockId) || !board.CanBlockMove(blockId))
            {
                return currentPos;
            }

            float margin = (1f - Mathf.Clamp(hitboxSize, 0.55f, 0.99f)) * 0.5f;
            float px = currentPos.x;
            float py = currentPos.y;

            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
            {
                px = SweepAxis(board, blockId, px, py, delta.x, margin, isX: true);
                py = SweepAxis(board, blockId, px, py, delta.y, margin, isX: false);
            }
            else
            {
                py = SweepAxis(board, blockId, px, py, delta.y, margin, isX: false);
                px = SweepAxis(board, blockId, px, py, delta.x, margin, isX: true);
            }

            return new Vector2(px, py);
        }

        private static float SweepAxis(
            BoardState board,
            int blockId,
            float px,
            float py,
            float delta,
            float margin,
            bool isX)
        {
            float startPos = isX ? px : py;
            if (Mathf.Abs(delta) < 1e-6f)
            {
                return startPos;
            }

            float perpPos = isX ? py : px;
            float targetPos = startPos + delta;
            int offsetCount = board.GetBlockOffsetCount(blockId);

            if (delta > 0f)
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int moveOffset = isX ? offset.x : offset.y;
                    int perpOffset = isX ? offset.y : offset.x;

                    int minPerp = Mathf.FloorToInt(perpPos + perpOffset + margin + ContactEpsilon);
                    int maxPerp = Mathf.FloorToInt(perpPos + perpOffset + 1f - margin - ContactEpsilon);

                    float startLead = startPos + moveOffset + 1f - margin;
                    float endLead = targetPos + moveOffset + 1f - margin;
                    int minCell = Mathf.FloorToInt(startLead - ContactEpsilon);
                    int maxCell = Mathf.FloorToInt(endLead);

                    for (int perpCell = minPerp; perpCell <= maxPerp; perpCell++)
                    {
                        for (int moveCell = minCell; moveCell <= maxCell; moveCell++)
                        {
                            if (moveCell < startLead - ContactEpsilon || moveCell >= endLead)
                            {
                                continue;
                            }

                            int cx = isX ? moveCell : perpCell;
                            int cy = isX ? perpCell : moveCell;
                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limit = moveCell - moveOffset - (1f - margin);
                                if (limit < targetPos)
                                {
                                    targetPos = limit;
                                    endLead = targetPos + moveOffset + 1f - margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetPos < startPos)
                {
                    targetPos = startPos;
                }
            }
            else
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int moveOffset = isX ? offset.x : offset.y;
                    int perpOffset = isX ? offset.y : offset.x;

                    int minPerp = Mathf.FloorToInt(perpPos + perpOffset + margin + ContactEpsilon);
                    int maxPerp = Mathf.FloorToInt(perpPos + perpOffset + 1f - margin - ContactEpsilon);

                    float startLead = startPos + moveOffset + margin;
                    float endLead = targetPos + moveOffset + margin;
                    int maxCell = Mathf.FloorToInt(startLead + ContactEpsilon) - 1;
                    int minCell = Mathf.FloorToInt(endLead);

                    for (int perpCell = minPerp; perpCell <= maxPerp; perpCell++)
                    {
                        for (int moveCell = maxCell; moveCell >= minCell; moveCell--)
                        {
                            float solidUpperFace = moveCell + 1f;
                            if (solidUpperFace > startLead + ContactEpsilon || solidUpperFace <= endLead)
                            {
                                continue;
                            }

                            int cx = isX ? moveCell : perpCell;
                            int cy = isX ? perpCell : moveCell;
                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limit = solidUpperFace - moveOffset - margin;
                                if (limit > targetPos)
                                {
                                    targetPos = limit;
                                    endLead = targetPos + moveOffset + margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetPos > startPos)
                {
                    targetPos = startPos;
                }
            }

            return targetPos;
        }
    }
}
