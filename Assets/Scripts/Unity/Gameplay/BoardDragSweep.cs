using System;
using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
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

        public static Vector2 SweepTowardTarget(
            BoardState board,
            int blockId,
            Vector2 currentPos,
            Vector2 targetPos,
            float deltaTime,
            float maxSpeedCellsPerSec,
            float maxSubStepCells,
            float hitboxSize,
            Action<Vector2Int> onSubStepSnapped,
            Func<bool> shouldContinue)
        {
            if (board == null || !board.IsValidBlockId(blockId) || !board.CanBlockMove(blockId))
            {
                return currentPos;
            }

            float clampedDt = Mathf.Clamp(deltaTime, 0f, 0.1f);
            float maxStepDist = Mathf.Max(0.01f, maxSubStepCells);
            float clampedHitbox = Mathf.Clamp(hitboxSize, 0.55f, 0.99f);

            Vector2 totalDelta = targetPos - currentPos;
            float maxMove = Mathf.Max(0f, maxSpeedCellsPerSec) * clampedDt;

            if (maxMove > 0f)
            {
                // Clamp each axis independently so pushing past a Wall on one axis
                // never steals speed budget from sliding smoothly along the unobstructed axis.
                totalDelta.x = Mathf.Clamp(totalDelta.x, -maxMove, maxMove);
                totalDelta.y = Mathf.Clamp(totalDelta.y, -maxMove, maxMove);
            }
            else
            {
                totalDelta = Vector2.zero;
            }

            float maxAxisDist = Mathf.Max(Mathf.Abs(totalDelta.x), Mathf.Abs(totalDelta.y));
            int subSteps = Mathf.Max(1, Mathf.CeilToInt(maxAxisDist / maxStepDist));
            Vector2 stepDelta = totalDelta / subSteps;
            Vector2 pos = currentPos;

            for (int i = 0; i < subSteps; i++)
            {
                pos = StepSingle(board, blockId, pos, stepDelta, clampedHitbox);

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
                px = SweepAxisX(board, blockId, px, py, delta.x, margin);
                py = SweepAxisY(board, blockId, px, py, delta.y, margin);
            }
            else
            {
                py = SweepAxisY(board, blockId, px, py, delta.y, margin);
                px = SweepAxisX(board, blockId, px, py, delta.x, margin);
            }

            return new Vector2(px, py);
        }

        private static float SweepAxisX(
            BoardState board,
            int blockId,
            float px,
            float py,
            float dx,
            float margin)
        {
            if (Mathf.Abs(dx) < 1e-6f)
            {
                return px;
            }

            float targetX = px + dx;
            int offsetCount = board.GetBlockOffsetCount(blockId);

            if (dx > 0f)
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int minCy = Mathf.FloorToInt(py + offset.y + margin + ContactEpsilon);
                    int maxCy = Mathf.FloorToInt(py + offset.y + 1f - margin - ContactEpsilon);

                    float startRight = px + offset.x + 1f - margin;
                    float endRight = targetX + offset.x + 1f - margin;
                    int minCx = Mathf.FloorToInt(startRight - ContactEpsilon);
                    int maxCx = Mathf.FloorToInt(endRight);

                    for (int cy = minCy; cy <= maxCy; cy++)
                    {
                        for (int cx = minCx; cx <= maxCx; cx++)
                        {
                            if (cx < startRight - ContactEpsilon || cx >= endRight)
                            {
                                continue;
                            }

                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limitX = cx - offset.x - (1f - margin);
                                if (limitX < targetX)
                                {
                                    targetX = limitX;
                                    endRight = targetX + offset.x + 1f - margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetX < px)
                {
                    targetX = px;
                }
            }
            else
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int minCy = Mathf.FloorToInt(py + offset.y + margin + ContactEpsilon);
                    int maxCy = Mathf.FloorToInt(py + offset.y + 1f - margin - ContactEpsilon);

                    float startLeft = px + offset.x + margin;
                    float endLeft = targetX + offset.x + margin;
                    int maxCx = Mathf.FloorToInt(startLeft + ContactEpsilon) - 1;
                    int minCx = Mathf.FloorToInt(endLeft);

                    for (int cy = minCy; cy <= maxCy; cy++)
                    {
                        for (int cx = maxCx; cx >= minCx; cx--)
                        {
                            float solidRight = cx + 1f;
                            if (solidRight > startLeft + ContactEpsilon || solidRight <= endLeft)
                            {
                                continue;
                            }

                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limitX = solidRight - offset.x - margin;
                                if (limitX > targetX)
                                {
                                    targetX = limitX;
                                    endLeft = targetX + offset.x + margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetX > px)
                {
                    targetX = px;
                }
            }

            return targetX;
        }

        private static float SweepAxisY(
            BoardState board,
            int blockId,
            float px,
            float py,
            float dy,
            float margin)
        {
            if (Mathf.Abs(dy) < 1e-6f)
            {
                return py;
            }

            float targetY = py + dy;
            int offsetCount = board.GetBlockOffsetCount(blockId);

            if (dy > 0f)
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int minCx = Mathf.FloorToInt(px + offset.x + margin + ContactEpsilon);
                    int maxCx = Mathf.FloorToInt(px + offset.x + 1f - margin - ContactEpsilon);

                    float startTop = py + offset.y + 1f - margin;
                    float endTop = targetY + offset.y + 1f - margin;
                    int minCy = Mathf.FloorToInt(startTop - ContactEpsilon);
                    int maxCy = Mathf.FloorToInt(endTop);

                    for (int cx = minCx; cx <= maxCx; cx++)
                    {
                        for (int cy = minCy; cy <= maxCy; cy++)
                        {
                            if (cy < startTop - ContactEpsilon || cy >= endTop)
                            {
                                continue;
                            }

                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limitY = cy - offset.y - (1f - margin);
                                if (limitY < targetY)
                                {
                                    targetY = limitY;
                                    endTop = targetY + offset.y + 1f - margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetY < py)
                {
                    targetY = py;
                }
            }
            else
            {
                for (int i = 0; i < offsetCount; i++)
                {
                    Vector2Int offset = board.GetBlockOffset(blockId, i);
                    int minCx = Mathf.FloorToInt(px + offset.x + margin + ContactEpsilon);
                    int maxCx = Mathf.FloorToInt(px + offset.x + 1f - margin - ContactEpsilon);

                    float startBottom = py + offset.y + margin;
                    float endBottom = targetY + offset.y + margin;
                    int maxCy = Mathf.FloorToInt(startBottom + ContactEpsilon) - 1;
                    int minCy = Mathf.FloorToInt(endBottom);

                    for (int cx = minCx; cx <= maxCx; cx++)
                    {
                        for (int cy = maxCy; cy >= minCy; cy--)
                        {
                            float solidTop = cy + 1f;
                            if (solidTop > startBottom + ContactEpsilon || solidTop <= endBottom)
                            {
                                continue;
                            }

                            if (board.IsSolidForBlock(cx, cy, blockId))
                            {
                                float limitY = solidTop - offset.y - margin;
                                if (limitY > targetY)
                                {
                                    targetY = limitY;
                                    endBottom = targetY + offset.y + margin;
                                }
                                break;
                            }
                        }
                    }
                }

                if (targetY > py)
                {
                    targetY = py;
                }
            }

            return targetY;
        }
    }
}
