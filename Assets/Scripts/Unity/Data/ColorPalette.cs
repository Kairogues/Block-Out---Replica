using System;
using System.Collections.Generic;
using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
    [Serializable]
    public struct ColorSwatch
    {
        [SerializeField] private BlockColor blockColor;
        [SerializeField] private Color color;

        public BlockColor BlockColor => blockColor;
        public Color Color => color;

        public ColorSwatch(BlockColor blockColor, Color color)
        {
            this.blockColor = blockColor;
            this.color = color;
        }
    }

    [CreateAssetMenu(fileName = "ColorPalette", menuName = "Block Out/Color Palette", order = 2)]
    public class ColorPalette : ScriptableObject
    {
        public static readonly Color DefaultBoardFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f);
        public static readonly Color DefaultCellSurfaceColor = new Color(0.16f, 0.19f, 0.24f, 1f);
        public static readonly Color DefaultWallColor = new Color(0.32f, 0.36f, 0.44f, 1f);
        public static readonly Color DefaultGateArrowColor = new Color(0.98f, 0.98f, 0.98f, 1f);

        private static readonly Color[] DefaultBlockColors =
        {
            new Color(0.92f, 0.25f, 0.25f, 1f), // Red
            new Color(0.20f, 0.52f, 0.96f, 1f), // Blue
            new Color(0.20f, 0.78f, 0.40f, 1f), // Green
            new Color(0.96f, 0.80f, 0.18f, 1f), // Yellow
            new Color(0.62f, 0.32f, 0.90f, 1f), // Purple
            new Color(0.96f, 0.52f, 0.16f, 1f), // Orange
            new Color(0.16f, 0.82f, 0.88f, 1f), // Cyan
            new Color(0.95f, 0.40f, 0.70f, 1f)  // Pink
        };

        [SerializeField] private List<ColorSwatch> swatches = CreateDefaultSwatches();
        [SerializeField] private Color boardFloorColor = DefaultBoardFloorColor;
        [SerializeField] private Color cellSurfaceColor = DefaultCellSurfaceColor;
        [SerializeField] private Color wallColor = DefaultWallColor;
        [SerializeField] private Color gateArrowColor = DefaultGateArrowColor;

        public IReadOnlyList<ColorSwatch> Swatches => swatches;
        public Color BoardFloorColor => boardFloorColor;
        public Color CellSurfaceColor => cellSurfaceColor;
        public Color WallColor => wallColor;
        public Color GateArrowColor => gateArrowColor;

        public Color GetColor(BlockColor blockColor)
        {
            if (swatches != null)
            {
                for (int i = 0; i < swatches.Count; i++)
                {
                    if (swatches[i].BlockColor == blockColor)
                    {
                        return swatches[i].Color;
                    }
                }
            }

            return GetFallbackColor(blockColor);
        }

        public static Color GetFallbackColor(BlockColor blockColor)
        {
            int idx = (int)blockColor;
            if (idx >= 0 && idx < DefaultBlockColors.Length)
            {
                return DefaultBlockColors[idx];
            }

            return Color.white;
        }

        private static List<ColorSwatch> CreateDefaultSwatches()
        {
            var list = new List<ColorSwatch>(DefaultBlockColors.Length);
            for (int i = 0; i < DefaultBlockColors.Length; i++)
            {
                list.Add(new ColorSwatch((BlockColor)i, DefaultBlockColors[i]));
            }

            return list;
        }
    }
}
