using UnityEngine;

namespace BlockOut.Logic
{
    public enum BlockColor
    {
        Red = 0,
        Blue = 1,
        Green = 2,
        Yellow = 3,
        Purple = 4,
        Orange = 5,
        Cyan = 6,
        Pink = 7
    }

    public enum GateDirection
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3
    }

    public static class GateDirectionExtensions
    {
        public static Vector2Int ToOutwardStep(this GateDirection direction)
        {
            switch (direction)
            {
                case GateDirection.Up:
                    return new Vector2Int(0, 1);
                case GateDirection.Down:
                    return new Vector2Int(0, -1);
                case GateDirection.Left:
                    return new Vector2Int(-1, 0);
                case GateDirection.Right:
                    return new Vector2Int(1, 0);
                default:
                    return Vector2Int.zero;
            }
        }

        public static Vector2Int ToSpanStep(this GateDirection direction)
        {
            switch (direction)
            {
                case GateDirection.Up:
                case GateDirection.Down:
                    return new Vector2Int(1, 0);
                case GateDirection.Left:
                case GateDirection.Right:
                    return new Vector2Int(0, 1);
                default:
                    return Vector2Int.zero;
            }
        }

        public static bool IsVerticalGate(this GateDirection direction)
        {
            return direction == GateDirection.Up || direction == GateDirection.Down;
        }
    }
}
