using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Unity
{
    [Serializable]
    public struct ColorSwatch
    {
        [SerializeField] private BlockColor blockColor;
        [SerializeField] private Color color;
        [SerializeField] private Material materialOverride;

        public BlockColor BlockColor => blockColor;
        public Color Color => color;
        public Material MaterialOverride => materialOverride;

        public ColorSwatch(BlockColor blockColor, Color color, Material materialOverride = null)
        {
            this.blockColor = blockColor;
            this.color = color;
            this.materialOverride = materialOverride;
        }
    }

    [CreateAssetMenu(fileName = "ColorPalette", menuName = "Block Out/Color Palette", order = 2)]
    public class ColorPalette : ScriptableObject
    {
        [SerializeField] private List<ColorSwatch> swatches = new List<ColorSwatch>
        {
            new ColorSwatch(BlockColor.Red, new Color(0.92f, 0.25f, 0.25f, 1f)),
            new ColorSwatch(BlockColor.Blue, new Color(0.20f, 0.52f, 0.96f, 1f)),
            new ColorSwatch(BlockColor.Green, new Color(0.20f, 0.78f, 0.40f, 1f)),
            new ColorSwatch(BlockColor.Yellow, new Color(0.96f, 0.80f, 0.18f, 1f)),
            new ColorSwatch(BlockColor.Purple, new Color(0.62f, 0.32f, 0.90f, 1f)),
            new ColorSwatch(BlockColor.Orange, new Color(0.96f, 0.52f, 0.16f, 1f)),
            new ColorSwatch(BlockColor.Cyan, new Color(0.16f, 0.82f, 0.88f, 1f)),
            new ColorSwatch(BlockColor.Pink, new Color(0.95f, 0.40f, 0.70f, 1f))
        };

        [SerializeField] private Color boardFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f);
        [SerializeField] private Color cellSurfaceColor = new Color(0.16f, 0.19f, 0.24f, 1f);
        [SerializeField] private Color wallColor = new Color(0.32f, 0.36f, 0.44f, 1f);
        [SerializeField] private Color gateArrowColor = new Color(0.98f, 0.98f, 0.98f, 1f);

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

        public Material GetMaterialOverride(BlockColor blockColor)
        {
            if (swatches != null)
            {
                for (int i = 0; i < swatches.Count; i++)
                {
                    if (swatches[i].BlockColor == blockColor)
                    {
                        return swatches[i].MaterialOverride;
                    }
                }
            }

            return null;
        }

        private static Color GetFallbackColor(BlockColor blockColor)
        {
            switch (blockColor)
            {
                case BlockColor.Red: return new Color(0.92f, 0.25f, 0.25f, 1f);
                case BlockColor.Blue: return new Color(0.20f, 0.52f, 0.96f, 1f);
                case BlockColor.Green: return new Color(0.20f, 0.78f, 0.40f, 1f);
                case BlockColor.Yellow: return new Color(0.96f, 0.80f, 0.18f, 1f);
                case BlockColor.Purple: return new Color(0.62f, 0.32f, 0.90f, 1f);
                case BlockColor.Orange: return new Color(0.96f, 0.52f, 0.16f, 1f);
                case BlockColor.Cyan: return new Color(0.16f, 0.82f, 0.88f, 1f);
                case BlockColor.Pink: return new Color(0.95f, 0.40f, 0.70f, 1f);
                default: return Color.white;
            }
        }
    }
}
