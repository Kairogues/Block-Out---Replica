using System.Collections.Generic;
using BlockOut.Logic;
using UnityEngine;

namespace BlockOut.Unity
{
    public sealed class BoardView : MonoBehaviour
    {
        public const float BlockHeight = 0.65f;
        public const float WallHeight = 0.65f;
        public const float WallVisualInset = 0.05f;
        public const float OuterWallThickness = 0.45f;
        private const float FloorDepth = 0.25f;

        [SerializeField] private Material baseLitMaterial;

        private readonly Dictionary<int, BlockView> _blockViews = new Dictionary<int, BlockView>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly Dictionary<BlockColor, Material> _blockColorMaterials = new Dictionary<BlockColor, Material>();

        private GameSession _session;
        private ColorPalette _palette;
        private Transform _staticRoot;
        private Transform _blocksRoot;
        private Bounds _framingBounds;

        public Bounds FramingBounds => _framingBounds;

        public void BindSession(GameSession session, ColorPalette palette)
        {
            UnsubscribeSession();
            ClearVisuals();

            _session = session;
            _palette = palette;

            if (_session == null)
            {
                return;
            }

            EnsureContainers();
            BuildMaterials();
            BuildStaticBoard();
            BuildBlocks();
            ComputeFramingBounds();

            _session.BlockExited += HandleBlockExited;
            _session.SessionReset += HandleSessionReset;
        }

        public bool TryGetBlockView(int blockId, out BlockView blockView)
        {
            return _blockViews.TryGetValue(blockId, out blockView);
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
            DisposeRuntimeMaterials();
        }

        private void UnsubscribeSession()
        {
            if (_session == null)
            {
                return;
            }

            _session.BlockExited -= HandleBlockExited;
            _session.SessionReset -= HandleSessionReset;
            _session = null;
        }

        private void HandleBlockExited(int blockId, int gateIndex, Vector2Int exitAnchor)
        {
            if (_blockViews.TryGetValue(blockId, out BlockView view) && view != null)
            {
                view.MarkExited();
            }
        }

        private void HandleSessionReset()
        {
            if (_session == null)
            {
                return;
            }

            ClearChildren(_blocksRoot);
            _blockViews.Clear();
            BuildBlocks();
        }

        private void EnsureContainers()
        {
            if (_staticRoot == null)
            {
                GameObject staticGo = new GameObject("BoardStatic");
                staticGo.transform.SetParent(transform, false);
                _staticRoot = staticGo.transform;
            }

            if (_blocksRoot == null)
            {
                GameObject blocksGo = new GameObject("Blocks");
                blocksGo.transform.SetParent(transform, false);
                _blocksRoot = blocksGo.transform;
            }
        }

        private void ClearVisuals()
        {
            if (_staticRoot != null)
            {
                ClearChildren(_staticRoot);
            }

            if (_blocksRoot != null)
            {
                ClearChildren(_blocksRoot);
            }

            _blockViews.Clear();
            _blockColorMaterials.Clear();
            DisposeRuntimeMaterials();
        }

        private void BuildMaterials()
        {
            Material template = ResolveBaseMaterial();

            foreach (BlockColor blockColor in System.Enum.GetValues(typeof(BlockColor)))
            {
                Material overrideMat = _palette != null ? _palette.GetMaterialOverride(blockColor) : null;
                if (overrideMat != null)
                {
                    _blockColorMaterials[blockColor] = overrideMat;
                }
                else
                {
                    Color c = _palette != null ? _palette.GetColor(blockColor) : Color.white;
                    _blockColorMaterials[blockColor] = CreateRuntimeMaterial(template, c, smoothness: 0.35f);
                }
            }
        }

        private void BuildStaticBoard()
        {
            BoardState board = _session.Board;
            LevelData level = _session.Level;
            int width = board.Width;
            int height = board.Height;

            Material template = ResolveBaseMaterial();
            Color floorColor = _palette != null ? _palette.BoardFloorColor : new Color(0.12f, 0.14f, 0.18f, 1f);
            Color cellColor = _palette != null ? _palette.CellSurfaceColor : new Color(0.16f, 0.19f, 0.24f, 1f);
            Color wallColor = _palette != null ? _palette.WallColor : new Color(0.32f, 0.36f, 0.44f, 1f);
            Color arrowColor = _palette != null ? _palette.GateArrowColor : Color.white;

            Material floorMat = CreateRuntimeMaterial(template, floorColor, smoothness: 0.1f);
            Material cellMat = CreateRuntimeMaterial(template, cellColor, smoothness: 0.15f);
            Material wallMat = CreateRuntimeMaterial(template, wallColor, smoothness: 0.2f);
            Material arrowMat = CreateRuntimeMaterial(template, arrowColor, smoothness: 0.1f);

            // Recessed floor base
            float floorSpanX = width + (OuterWallThickness + WallVisualInset) * 2f;
            float floorSpanZ = height + (OuterWallThickness + WallVisualInset) * 2f;
            CreateStaticBox(
                "FloorBase",
                new Vector3(width * 0.5f, -FloorDepth * 0.5f, height * 0.5f),
                new Vector3(floorSpanX, FloorDepth, floorSpanZ),
                floorMat);

            // Playable open Cells & sparse interior Walls
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (board.IsWall(x, y))
                    {
                        if (HasAdjacentOpenCell(board, x, y))
                        {
                            float wallSize = 1f - WallVisualInset * 2f;
                            CreateStaticBox(
                                $"Wall_{x}_{y}",
                                new Vector3(x + 0.5f, WallHeight * 0.5f, y + 0.5f),
                                new Vector3(wallSize, WallHeight, wallSize),
                                wallMat);
                        }
                    }
                    else
                    {
                        CreateStaticBox(
                            $"Cell_{x}_{y}",
                            new Vector3(x + 0.5f, 0.005f, y + 0.5f),
                            new Vector3(0.92f, 0.01f, 0.92f),
                            cellMat);
                    }
                }
            }

            // Outer perimeter border Walls (inset outward by WallVisualInset so dragged Blocks kiss flush)
            float halfThick = OuterWallThickness * 0.5f;
            float outerExtentX = width + (OuterWallThickness + WallVisualInset) * 2f;
            float innerSpanZ = height + WallVisualInset * 2f;

            // Top border (+Z)
            CreateStaticBox(
                "BorderWall_Top",
                new Vector3(width * 0.5f, WallHeight * 0.5f, height + WallVisualInset + halfThick),
                new Vector3(outerExtentX, WallHeight, OuterWallThickness),
                wallMat);

            // Bottom border (-Z)
            CreateStaticBox(
                "BorderWall_Bottom",
                new Vector3(width * 0.5f, WallHeight * 0.5f, -WallVisualInset - halfThick),
                new Vector3(outerExtentX, WallHeight, OuterWallThickness),
                wallMat);

            // Left border (-X)
            CreateStaticBox(
                "BorderWall_Left",
                new Vector3(-WallVisualInset - halfThick, WallHeight * 0.5f, height * 0.5f),
                new Vector3(OuterWallThickness, WallHeight, innerSpanZ),
                wallMat);

            // Right border (+X)
            CreateStaticBox(
                "BorderWall_Right",
                new Vector3(width + WallVisualInset + halfThick, WallHeight * 0.5f, height * 0.5f),
                new Vector3(OuterWallThickness, WallHeight, innerSpanZ),
                wallMat);

            // Gates rendered flush on boundary edges with crisp white outward indicator arrows
            IReadOnlyList<GateEntry> gates = level.Gates;
            if (gates != null)
            {
                for (int i = 0; i < gates.Count; i++)
                {
                    BuildGateVisual(i, gates[i], arrowMat);
                }
            }
        }

        private void BuildGateVisual(int gateIndex, GateEntry gate, Material arrowMat)
        {
            if (gate == null || gate.Span < 1)
            {
                return;
            }

            Material gateMat = _blockColorMaterials.TryGetValue(gate.Color, out Material mat) ? mat : null;
            float gateHeight = WallHeight + 0.01f;
            float gateThickness = OuterWallThickness + 0.02f;
            float gateLength = gate.Span - 0.04f;
            float offsetFromEdge = WallVisualInset + OuterWallThickness * 0.5f;

            Vector3 center;
            Vector3 scale;
            Vector3 arrowForward;

            switch (gate.OutwardDirection)
            {
                case GateDirection.Up:
                    center = new Vector3(
                        gate.AnchorCell.x + gate.Span * 0.5f,
                        gateHeight * 0.5f,
                        gate.AnchorCell.y + 1f + offsetFromEdge);
                    scale = new Vector3(gateLength, gateHeight, gateThickness);
                    arrowForward = Vector3.forward;
                    break;

                case GateDirection.Down:
                    center = new Vector3(
                        gate.AnchorCell.x + gate.Span * 0.5f,
                        gateHeight * 0.5f,
                        gate.AnchorCell.y - offsetFromEdge);
                    scale = new Vector3(gateLength, gateHeight, gateThickness);
                    arrowForward = Vector3.back;
                    break;

                case GateDirection.Left:
                    center = new Vector3(
                        gate.AnchorCell.x - offsetFromEdge,
                        gateHeight * 0.5f,
                        gate.AnchorCell.y + gate.Span * 0.5f);
                    scale = new Vector3(gateThickness, gateHeight, gateLength);
                    arrowForward = Vector3.left;
                    break;

                case GateDirection.Right:
                    center = new Vector3(
                        gate.AnchorCell.x + 1f + offsetFromEdge,
                        gateHeight * 0.5f,
                        gate.AnchorCell.y + gate.Span * 0.5f);
                    scale = new Vector3(gateThickness, gateHeight, gateLength);
                    arrowForward = Vector3.right;
                    break;

                default:
                    return;
            }

            CreateStaticBox($"Gate_{gateIndex}_{gate.Color}", center, scale, gateMat);

            // Outward white chevron marker on top face of the Gate (parented to unscaled _staticRoot to avoid non-uniform distortion)
            GameObject arrowRoot = new GameObject($"GateArrow_{gateIndex}");
            arrowRoot.transform.SetParent(_staticRoot, false);
            arrowRoot.transform.localPosition = new Vector3(center.x, gateHeight + 0.01f, center.z);
            arrowRoot.transform.localRotation = Quaternion.LookRotation(arrowForward, Vector3.up);

            CreateChevronArm(arrowRoot.transform, "WingL", new Vector3(-0.06f, 0f, 0f), -45f, arrowMat);
            CreateChevronArm(arrowRoot.transform, "WingR", new Vector3(0.06f, 0f, 0f), 45f, arrowMat);
        }

        private void CreateChevronArm(Transform parent, string armName, Vector3 localPos, float yAngle, Material mat)
        {
            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = armName;
            arm.transform.SetParent(parent, false);
            arm.transform.localPosition = localPos;
            arm.transform.localRotation = Quaternion.Euler(0f, yAngle, 0f);
            arm.transform.localScale = new Vector3(0.22f, 0.02f, 0.06f);

            Collider col = arm.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer renderer = arm.GetComponent<MeshRenderer>();
            if (renderer != null && mat != null)
            {
                renderer.sharedMaterial = mat;
            }
        }

        private void BuildBlocks()
        {
            IReadOnlyList<BlockEntry> blocks = _session.Level.Blocks;
            if (blocks == null)
            {
                return;
            }

            for (int blockId = 0; blockId < blocks.Count; blockId++)
            {
                BlockEntry entry = blocks[blockId];
                GameObject blockGo = new GameObject($"Block_{blockId}_{entry.Color}");
                blockGo.transform.SetParent(_blocksRoot, false);

                BlockView view = blockGo.AddComponent<BlockView>();
                Material mat = _blockColorMaterials.TryGetValue(entry.Color, out Material found) ? found : null;
                view.Initialize(blockId, entry, mat, BlockHeight);
                _blockViews[blockId] = view;
            }
        }

        private void ComputeFramingBounds()
        {
            BoardState board = _session.Board;
            float pad = OuterWallThickness + WallVisualInset;
            Vector3 min = new Vector3(-pad, -FloorDepth, -pad);
            Vector3 max = new Vector3(board.Width + pad, WallHeight, board.Height + pad);
            Vector3 center = (min + max) * 0.5f;
            Vector3 size = max - min;
            _framingBounds = new Bounds(transform.TransformPoint(center), size);
        }

        private static bool HasAdjacentOpenCell(BoardState board, int x, int y)
        {
            return (board.IsInBounds(x + 1, y) && !board.IsWall(x + 1, y)) ||
                   (board.IsInBounds(x - 1, y) && !board.IsWall(x - 1, y)) ||
                   (board.IsInBounds(x, y + 1) && !board.IsWall(x, y + 1)) ||
                   (board.IsInBounds(x, y - 1) && !board.IsWall(x, y - 1));
        }

        private GameObject CreateStaticBox(string objName, Vector3 localPos, Vector3 localScale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = objName;
            box.transform.SetParent(_staticRoot, false);
            box.transform.localPosition = localPos;
            box.transform.localScale = localScale;

            Collider col = box.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer renderer = box.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return box;
        }

        private Material ResolveBaseMaterial()
        {
            if (baseLitMaterial != null)
            {
                return baseLitMaterial;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }

            Material mat = new Material(urpLit);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material CreateRuntimeMaterial(Material template, Color color, float smoothness)
        {
            Material mat = new Material(template);
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            _runtimeMaterials.Add(mat);
            return mat;
        }

        private void DisposeRuntimeMaterials()
        {
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                {
                    Destroy(_runtimeMaterials[i]);
                }
            }

            _runtimeMaterials.Clear();
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
