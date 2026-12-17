using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Logic
{
    public static class BoardRules
    {
        private static readonly Vector2Int[] OrthogonalDirs =
        {
            new Vector2Int(0, 1),
            new Vector2Int(0, -1),
            new Vector2Int(-1, 0),
            new Vector2Int(1, 0)
        };

        public static bool CanPlaceBlockAt(BoardState state, int blockId, Vector2Int candidateAnchor)
        {
            if (state == null || !state.IsValidBlockId(blockId) || state.IsBlockExited(blockId))
            {
                return false;
            }

            int offsetCount = state.GetBlockOffsetCount(blockId);
            for (int i = 0; i < offsetCount; i++)
            {
                Vector2Int offset = state.GetBlockOffset(blockId, i);
                int cx = candidateAnchor.x + offset.x;
                int cy = candidateAnchor.y + offset.y;

                if (!state.IsInBounds(cx, cy) || state.IsSolidForBlock(cx, cy, blockId))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool TryFindMatchingGateExit(
            BoardState state,
            int blockId,
            Vector2Int anchor,
            out int gateIndex)
        {
            gateIndex = -1;
            if (state == null || !state.IsValidBlockId(blockId) || !state.CanBlockMove(blockId))
            {
                return false;
            }

            // Condition (1): Valid unoccupied integer placement
            if (!CanPlaceBlockAt(state, blockId, anchor))
            {
                return false;
            }

            IReadOnlyList<GateEntry> gates = state.Level.Gates;
            if (gates == null || gates.Count == 0)
            {
                return false;
            }

            BlockColor blockColor = state.GetBlockColor(blockId);
            int offsetCount = state.GetBlockOffsetCount(blockId);

            for (int i = 0; i < gates.Count; i++)
            {
                GateEntry gate = gates[i];
                if (gate == null || gate.Span < 1)
                {
                    continue;
                }

                // Condition (2): Color matches Gate
                if (gate.Color != blockColor)
                {
                    continue;
                }

                if (MatchesGateGeometryAndClearPath(state, blockId, anchor, offsetCount, gate))
                {
                    gateIndex = i;
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesGateGeometryAndClearPath(
            BoardState state,
            int blockId,
            Vector2Int anchor,
            int offsetCount,
            GateEntry gate)
        {
            bool isVerticalGate = gate.OutwardDirection.IsVerticalGate();
            Vector2Int outwardStep = gate.OutwardDirection.ToOutwardStep();
            int outwardSign = isVerticalGate ? outwardStep.y : outwardStep.x;
            int gateEdgeCoord = isVerticalGate ? gate.AnchorCell.y : gate.AnchorCell.x;
            int spanMin = isVerticalGate ? gate.AnchorCell.x : gate.AnchorCell.y;
            int spanMax = spanMin + gate.Span - 1;

            bool hasFlushCell = false;

            for (int i = 0; i < offsetCount; i++)
            {
                Vector2Int cell = anchor + state.GetBlockOffset(blockId, i);
                int perpCoord = isVerticalGate ? cell.x : cell.y;
                int parallelCoord = isVerticalGate ? cell.y : cell.x;

                // Condition (4): Entire perpendicular footprint lies within Gate span
                if (perpCoord < spanMin || perpCoord > spanMax)
                {
                    return false;
                }

                // Guard: No Cell may lie strictly past the Gate edge in outwardDirection
                if ((parallelCoord - gateEdgeCoord) * outwardSign > 0)
                {
                    return false;
                }

                // Condition (3): At least one Cell is flush with the Gate edge
                if (parallelCoord == gateEdgeCoord)
                {
                    hasFlushCell = true;
                }
            }

            if (!hasFlushCell)
            {
                return false;
            }

            // Condition (5): Every Cell has an unobstructed straight-line path along outwardDirection to the Gate
            for (int i = 0; i < offsetCount; i++)
            {
                Vector2Int cell = anchor + state.GetBlockOffset(blockId, i);
                int parallelCoord = isVerticalGate ? cell.y : cell.x;

                for (int step = parallelCoord + outwardSign;
                     outwardSign > 0 ? step <= gateEdgeCoord : step >= gateEdgeCoord;
                     step += outwardSign)
                {
                    int checkX = isVerticalGate ? cell.x : step;
                    int checkY = isVerticalGate ? step : cell.y;

                    if (!state.IsInBounds(checkX, checkY) || state.IsSolidForBlock(checkX, checkY, blockId))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static bool TryFindShortestPath(
            BoardState state,
            int blockId,
            Vector2Int targetAnchor,
            List<Vector2Int> outPath)
        {
            if (outPath == null)
            {
                throw new ArgumentNullException(nameof(outPath));
            }

            outPath.Clear();

            if (state == null || !state.IsValidBlockId(blockId) || !state.CanBlockMove(blockId))
            {
                return false;
            }

            if (!CanPlaceBlockAt(state, blockId, targetAnchor))
            {
                return false;
            }

            Vector2Int startAnchor = state.GetBlockAnchor(blockId);
            if (targetAnchor == startAnchor)
            {
                outPath.Add(startAnchor);
                return true;
            }

            int manhattan = Math.Abs(targetAnchor.x - startAnchor.x) + Math.Abs(targetAnchor.y - startAnchor.y);
            if (manhattan == 1)
            {
                outPath.Add(startAnchor);
                outPath.Add(targetAnchor);
                return true;
            }

            int width = state.Width;
            int height = state.Height;
            int cellCount = width * height;
            if (!state.IsInBounds(startAnchor) || !state.IsInBounds(targetAnchor))
            {
                return false;
            }

            int startIdx = startAnchor.y * width + startAnchor.x;
            int targetIdx = targetAnchor.y * width + targetAnchor.x;

            int[] parents = new int[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                parents[i] = -1;
            }

            Queue<int> queue = new Queue<int>();
            parents[startIdx] = startIdx;
            queue.Enqueue(startIdx);

            bool found = false;
            while (queue.Count > 0)
            {
                int currentIdx = queue.Dequeue();
                int cx = currentIdx % width;
                int cy = currentIdx / width;

                for (int d = 0; d < OrthogonalDirs.Length; d++)
                {
                    int nx = cx + OrthogonalDirs[d].x;
                    int ny = cy + OrthogonalDirs[d].y;
                    if (!state.IsInBounds(nx, ny))
                    {
                        continue;
                    }

                    int nextIdx = ny * width + nx;
                    if (parents[nextIdx] != -1)
                    {
                        continue;
                    }

                    Vector2Int candidate = new Vector2Int(nx, ny);
                    if (!CanPlaceBlockAt(state, blockId, candidate))
                    {
                        continue;
                    }

                    parents[nextIdx] = currentIdx;
                    if (nextIdx == targetIdx)
                    {
                        found = true;
                        break;
                    }

                    queue.Enqueue(nextIdx);
                }

                if (found)
                {
                    break;
                }
            }

            if (!found)
            {
                return false;
            }

            int trace = targetIdx;
            while (true)
            {
                outPath.Add(new Vector2Int(trace % width, trace / width));
                if (trace == startIdx)
                {
                    break;
                }

                trace = parents[trace];
            }

            outPath.Reverse();
            return true;
        }
    }
}
