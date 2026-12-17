using System.Collections.Generic;
using BlockOut.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockOut.Unity
{
    public sealed class BoardView : MonoBehaviour
    {
        public const float BlockHeight = 0.65f;
        public const float WallHeight = 0.65f;
        public const float WallVisualInset = 0.05f;
        public const float OuterWallThickness = 0.45f;
        private const float FloorDepth = 0.25f;

        [Header("Materials")]
        [SerializeField] private Material baseLitMaterial;
        [SerializeField] private Material blockLitMaterial;
        [SerializeField] private Material pickupStencilMaskMaterial;
        [SerializeField] private Material pickupOutlineMaterial;
        [SerializeField] private Material gateArrowMaterial;

        private readonly Dictionary<int, BlockView> _blockViews = new Dictionary<int, BlockView>();
        private readonly Dictionary<int, GateView> _gateViews = new Dictionary<int, GateView>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly Dictionary<BlockColor, Material> _blockColorMaterials = new Dictionary<BlockColor, Material>();
        private readonly Dictionary<BlockColor, Material> _gateColorMaterials = new Dictionary<BlockColor, Material>();

        private Material _resolvedBaseMaterial;
        private Material _resolvedStencilMaskMaterial;
        private Material _resolvedPickupOutlineMaterial;
        private Material _resolvedGateArrowMaterial;

        private Mesh _beveledCellMesh;
        private Mesh _gateArrowMesh;
        private Mesh _particleCubeMesh;

        private GameSession _session;
        private ColorPalette _palette;
        private Transform _staticRoot;
        private Transform _gatesRoot;
        private Transform _blocksRoot;
        private Transform _vfxRoot;
        private Bounds _framingBounds;

        public Bounds FramingBounds => _framingBounds;
        public int GateViewCount => _gateViews.Count;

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
            EnsureSharedMeshes();
            BuildMaterials();
            BuildStaticBoard();
            BuildGates();
            BuildBlocks();
            ComputeFramingBounds();

            _session.BlockExited += HandleBlockExited;
            _session.SessionReset += HandleSessionReset;
        }

        public bool TryGetBlockView(int blockId, out BlockView blockView)
        {
            return _blockViews.TryGetValue(blockId, out blockView);
        }

        public bool TryGetGateView(int gateIndex, out GateView gateView)
        {
            return _gateViews.TryGetValue(gateIndex, out gateView);
        }

        private void OnDestroy()
        {
            UnsubscribeSession();
            DisposeRuntimeMaterials();
            DisposeSharedMeshes();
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
            if (!_blockViews.TryGetValue(blockId, out BlockView blockView) || blockView == null)
            {
                return;
            }

            _gateViews.TryGetValue(gateIndex, out GateView gateView);
            SpawnGateExitCubeBurst(gateView, blockView, exitAnchor);

            blockView.BeginGateExit(
                gateView,
                exitAnchor,
                transform,
                WallVisualInset,
                OuterWallThickness,
                HandleBlockExitAnimationComplete);
        }

        private void HandleBlockExitAnimationComplete(BlockView exitedBlockView)
        {
            if (exitedBlockView == null || _session == null)
            {
                return;
            }

            TryRetractClearedColorGates(exitedBlockView.BlockColor);
        }

        private void TryRetractClearedColorGates(BlockColor color)
        {
            BoardState board = _session.Board;
            for (int i = 0; i < board.BlockCount; i++)
            {
                if (!board.IsBlockExited(i) && board.GetBlockColor(i) == color)
                {
                    return;
                }
            }

            foreach (KeyValuePair<int, BlockView> kvp in _blockViews)
            {
                BlockView view = kvp.Value;
                if (view != null && view.BlockColor == color && view.IsExitAnimating)
                {
                    return;
                }
            }

            foreach (KeyValuePair<int, GateView> kvp in _gateViews)
            {
                GateView gate = kvp.Value;
                if (gate != null && gate.GateColor == color && !gate.IsRetracted && !gate.IsRetracting)
                {
                    gate.BeginRetract(GateView.DefaultRetractDuration);
                }
            }
        }

        private void HandleSessionReset()
        {
            if (_session == null)
            {
                return;
            }

            if (_vfxRoot != null)
            {
                ClearChildren(_vfxRoot);
            }

            CancelActiveBlockViews();
            if (_blocksRoot != null)
            {
                ClearChildren(_blocksRoot);
            }

            _blockViews.Clear();

            foreach (KeyValuePair<int, GateView> kvp in _gateViews)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.ResetVisualImmediate();
                }
            }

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

            if (_gatesRoot == null)
            {
                GameObject gatesGo = new GameObject("Gates");
                gatesGo.transform.SetParent(transform, false);
                _gatesRoot = gatesGo.transform;
            }

            if (_blocksRoot == null)
            {
                GameObject blocksGo = new GameObject("Blocks");
                blocksGo.transform.SetParent(transform, false);
                _blocksRoot = blocksGo.transform;
            }

            if (_vfxRoot == null)
            {
                GameObject vfxGo = new GameObject("Vfx");
                vfxGo.transform.SetParent(transform, false);
                _vfxRoot = vfxGo.transform;
            }
        }

        private void EnsureSharedMeshes()
        {
            if (_beveledCellMesh == null)
            {
                _beveledCellMesh = ProceduralBoardMeshes.CreateBeveledCellMesh();
            }

            if (_gateArrowMesh == null)
            {
                _gateArrowMesh = ProceduralBoardMeshes.CreateGateArrowMesh();
            }

            if (_particleCubeMesh == null)
            {
                _particleCubeMesh = ProceduralBoardMeshes.CreateUnitCubeMesh();
            }
        }

        private void ClearVisuals()
        {
            CancelActiveBlockViews();

            if (_staticRoot != null)
            {
                ClearChildren(_staticRoot);
            }

            if (_gatesRoot != null)
            {
                ClearChildren(_gatesRoot);
            }

            if (_blocksRoot != null)
            {
                ClearChildren(_blocksRoot);
            }

            if (_vfxRoot != null)
            {
                ClearChildren(_vfxRoot);
            }

            _blockViews.Clear();
            _gateViews.Clear();
            _blockColorMaterials.Clear();
            _gateColorMaterials.Clear();
            _resolvedBaseMaterial = null;
            _resolvedStencilMaskMaterial = null;
            _resolvedPickupOutlineMaterial = null;
            _resolvedGateArrowMaterial = null;
            DisposeRuntimeMaterials();
        }

        private void CancelActiveBlockViews()
        {
            foreach (KeyValuePair<int, BlockView> kvp in _blockViews)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.CancelExitAnimation();
                }
            }
        }

        private void BuildMaterials()
        {
            _resolvedBaseMaterial = ResolveBaseMaterial();
            Material blockTemplate = ResolveBlockMaterial(_resolvedBaseMaterial);

            foreach (BlockColor blockColor in System.Enum.GetValues(typeof(BlockColor)))
            {
                Color c = _palette != null ? _palette.GetColor(blockColor) : ColorPalette.GetFallbackColor(blockColor);
                _blockColorMaterials[blockColor] = CreateRuntimeMaterial(blockTemplate, c, smoothness: 0.35f);
                _gateColorMaterials[blockColor] = CreateRuntimeMaterial(_resolvedBaseMaterial, c, smoothness: 0.30f);
            }

            _resolvedStencilMaskMaterial = ResolveOptionalShaderMaterial(
                pickupStencilMaskMaterial,
                "BlockOut/PickupStencilMask",
                Color.white);

            _resolvedPickupOutlineMaterial = ResolveOptionalShaderMaterial(
                pickupOutlineMaterial,
                "BlockOut/PickupOutline",
                Color.white);

            Color arrowColor = _palette != null ? _palette.GateArrowColor : ColorPalette.DefaultGateArrowColor;
            _resolvedGateArrowMaterial = CreateUnlitMaterial(gateArrowMaterial, arrowColor);
        }

        private void BuildStaticBoard()
        {
            BoardState board = _session.Board;
            int width = board.Width;
            int height = board.Height;

            Material template = _resolvedBaseMaterial != null ? _resolvedBaseMaterial : ResolveBaseMaterial();
            Color floorColor = _palette != null ? _palette.BoardFloorColor : ColorPalette.DefaultBoardFloorColor;
            Color cellColor = _palette != null ? _palette.CellSurfaceColor : ColorPalette.DefaultCellSurfaceColor;
            Color wallColor = _palette != null ? _palette.WallColor : ColorPalette.DefaultWallColor;

            Material floorMat = CreateRuntimeMaterial(template, floorColor, smoothness: 0.08f);
            Material cellMat = CreateRuntimeMaterial(template, cellColor, smoothness: 0.16f);
            Material wallMat = CreateRuntimeMaterial(template, wallColor, smoothness: 0.20f);

            float floorSpanX = width + (OuterWallThickness + WallVisualInset) * 2f;
            float floorSpanZ = height + (OuterWallThickness + WallVisualInset) * 2f;
            CreateStaticBox(
                "FloorBase",
                new Vector3(width * 0.5f, -FloorDepth * 0.5f, height * 0.5f),
                new Vector3(floorSpanX, FloorDepth, floorSpanZ),
                floorMat);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (board.IsWall(x, y))
                    {
                        float wallSize = 1f - WallVisualInset * 2f;
                        CreateStaticBox(
                            $"Wall_{x}_{y}",
                            new Vector3(x + 0.5f, WallHeight * 0.5f, y + 0.5f),
                            new Vector3(wallSize, WallHeight, wallSize),
                            wallMat);
                    }
                    else
                    {
                        CreateBeveledCell(x, y, cellMat);
                    }
                }
            }

            float halfThick = OuterWallThickness * 0.5f;
            float outerExtentX = width + (OuterWallThickness + WallVisualInset) * 2f;
            float innerSpanZ = height + WallVisualInset * 2f;

            CreateStaticBox(
                "BorderWall_Top",
                new Vector3(width * 0.5f, WallHeight * 0.5f, height + WallVisualInset + halfThick),
                new Vector3(outerExtentX, WallHeight, OuterWallThickness),
                wallMat);

            CreateStaticBox(
                "BorderWall_Bottom",
                new Vector3(width * 0.5f, WallHeight * 0.5f, -WallVisualInset - halfThick),
                new Vector3(outerExtentX, WallHeight, OuterWallThickness),
                wallMat);

            CreateStaticBox(
                "BorderWall_Left",
                new Vector3(-WallVisualInset - halfThick, WallHeight * 0.5f, height * 0.5f),
                new Vector3(OuterWallThickness, WallHeight, innerSpanZ),
                wallMat);

            CreateStaticBox(
                "BorderWall_Right",
                new Vector3(width + WallVisualInset + halfThick, WallHeight * 0.5f, height * 0.5f),
                new Vector3(OuterWallThickness, WallHeight, innerSpanZ),
                wallMat);
        }

        private void BuildGates()
        {
            IReadOnlyList<GateEntry> gates = _session.Level.Gates;
            if (gates == null)
            {
                return;
            }

            for (int i = 0; i < gates.Count; i++)
            {
                GateEntry gate = gates[i];
                if (gate == null || gate.Span < 1)
                {
                    continue;
                }

                GameObject gateGo = new GameObject($"Gate_{i}_{gate.Color}");
                gateGo.transform.SetParent(_gatesRoot, false);

                GateView view = gateGo.AddComponent<GateView>();
                Material gateMat = _gateColorMaterials.TryGetValue(gate.Color, out Material mat) ? mat : null;
                view.Initialize(
                    i,
                    gate,
                    WallHeight,
                    WallVisualInset,
                    OuterWallThickness,
                    gateMat,
                    _gateArrowMesh,
                    _resolvedGateArrowMaterial);

                _gateViews[i] = view;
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
                view.Initialize(
                    blockId,
                    entry,
                    mat,
                    _resolvedStencilMaskMaterial,
                    _resolvedPickupOutlineMaterial,
                    BlockHeight);

                _blockViews[blockId] = view;
            }
        }

        private void SpawnGateExitCubeBurst(GateView gateView, BlockView blockView, Vector2Int exitAnchor)
        {
            if (gateView == null || blockView == null || _vfxRoot == null)
            {
                return;
            }

            Vector3 burstLocalPos = blockView.GetExitBurstCenterLocal(gateView, exitAnchor, WallHeight);
            float spanCells = Mathf.Max(1f, blockView.GetSpanAlongGate(gateView.OutwardDirection));
            int burstCount = Mathf.Clamp(Mathf.RoundToInt(14 + spanCells * 6f), 16, 30);

            GameObject burstGo = new GameObject($"ExitBurst_{blockView.BlockId}_{blockView.BlockColor}");
            burstGo.transform.SetParent(_vfxRoot, false);
            burstGo.transform.localPosition = burstLocalPos;
            burstGo.transform.localRotation = Quaternion.LookRotation(gateView.OutwardLocalDir, Vector3.up);

            ParticleSystem ps = burstGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.085f, 0.165f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.45f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)burstCount)
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spanCells * 0.78f, BlockHeight * 0.45f, 0.12f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.separateAxes = true;
            rotOverLife.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rotOverLife.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve shrinkCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.55f, 0.85f),
                new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, shrinkCurve);

            ParticleSystemRenderer psr = burstGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = _particleCubeMesh;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (_gateColorMaterials.TryGetValue(blockView.BlockColor, out Material colorMat))
            {
                psr.sharedMaterial = colorMat;
            }

            ps.Play();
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

        private void CreateBeveledCell(int x, int y, Material cellMat)
        {
            GameObject cellGo = new GameObject($"Cell_{x}_{y}");
            cellGo.transform.SetParent(_staticRoot, false);
            cellGo.transform.localPosition = new Vector3(x + 0.5f, 0f, y + 0.5f);

            MeshFilter mf = cellGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _beveledCellMesh;

            MeshRenderer mr = cellGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = cellMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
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

            if (urpLit == null)
            {
                return null;
            }

            Material mat = new Material(urpLit);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material ResolveBlockMaterial(Material fallbackTemplate)
        {
            if (blockLitMaterial != null)
            {
                return blockLitMaterial;
            }

            Shader blockShader = Shader.Find("BlockOut/BlockLit");
            if (blockShader != null)
            {
                Material mat = new Material(blockShader);
                _runtimeMaterials.Add(mat);
                return mat;
            }

            return fallbackTemplate;
        }

        private Material ResolveOptionalShaderMaterial(Material serializedMat, string shaderName, Color tint)
        {
            if (serializedMat != null)
            {
                return serializedMat;
            }

            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (shader == null)
            {
                return _resolvedBaseMaterial;
            }

            Material mat = new Material(shader);
            ApplyColorProperty(mat, tint);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material CreateUnlitMaterial(Material template, Color color)
        {
            Material mat;
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit == null)
                {
                    unlit = Shader.Find("Unlit/Color");
                }

                if (unlit == null)
                {
                    return _resolvedBaseMaterial;
                }

                mat = new Material(unlit);
            }

            ApplyColorProperty(mat, color);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material CreateRuntimeMaterial(Material template, Color color, float smoothness)
        {
            if (template == null)
            {
                return null;
            }

            Material mat = new Material(template);
            ApplyColorProperty(mat, color);

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            _runtimeMaterials.Add(mat);
            return mat;
        }

        private static void ApplyColorProperty(Material mat, Color color)
        {
            if (mat == null)
            {
                return;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            else if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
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

        private void DisposeSharedMeshes()
        {
            if (_beveledCellMesh != null)
            {
                Destroy(_beveledCellMesh);
                _beveledCellMesh = null;
            }

            if (_gateArrowMesh != null)
            {
                Destroy(_gateArrowMesh);
                _gateArrowMesh = null;
            }

            if (_particleCubeMesh != null)
            {
                Destroy(_particleCubeMesh);
                _particleCubeMesh = null;
            }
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
