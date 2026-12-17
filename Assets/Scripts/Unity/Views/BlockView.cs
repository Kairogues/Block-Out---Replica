using System;
using System.Collections.Generic;
using BlockOut.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockOut.Unity
{
    public sealed class BlockView : MonoBehaviour
    {
        public const float OuterInset = 0.06f;
        public const float CellVisualSize = 1f - OuterInset * 2f;
        public const float OutlineExpansion = 0.045f;
        public const float BaseExitSlideDuration = 0.22f;
        private const float ExitSlidePerExtraCell = 0.04f;
        private const float ExitUnderGateDropY = -0.015f;

        private static readonly int ClipEnabledId = Shader.PropertyToID("_ClipEnabled");
        private static readonly int ClipPlaneId = Shader.PropertyToID("_ClipPlane");

        private readonly List<Collider> _colliders = new List<Collider>();

        private Mesh _bodyMesh;
        private Mesh _topMaskMesh;
        private Mesh _outlineRimMesh;
        private Material _exitClipMaterial;
        private MeshRenderer _bodyRenderer;
        private GameObject _pickupStencilMaskGo;
        private GameObject _pickupOutlineRimGo;

        private Vector2Int _minOffset;
        private Vector2Int _maxOffset;

        private bool _isSettling;
        private Vector2 _settleStartPos;
        private Vector2 _settleTargetPos;
        private float _settleElapsed;
        private float _settleDuration;

        private bool _isExitAnimating;
        private Vector2 _exitStartPos;
        private Vector2 _exitAlignedAnchor;
        private Vector2 _exitOutwardDir2D;
        private float _exitSlideDistance;
        private float _exitElapsed;
        private float _exitDuration;
        private Action<BlockView> _onExitAnimationComplete;

        public int BlockId { get; private set; } = -1;
        public BlockColor BlockColor { get; private set; }
        public Vector2 CurrentBoardPosition { get; private set; }
        public bool IsExited { get; private set; }
        public bool IsExitAnimating => _isExitAnimating;
        public bool IsPickupHighlighted { get; private set; }

        public void Initialize(
            int blockId,
            BlockEntry entry,
            Material blockMaterial,
            Material stencilMaskMaterial,
            Material pickupOutlineMaterial,
            float blockHeight)
        {
            CleanupExitClipMaterial();
            CleanupMeshes();
            CleanupExistingVisualsAndColliders();

            BlockId = blockId;
            BlockColor = entry.Color;
            IsExited = false;
            _isExitAnimating = false;
            _isSettling = false;
            IsPickupHighlighted = false;
            _onExitAnimationComplete = null;

            IReadOnlyList<Vector2Int> offsets = entry.Offsets;
            HashSet<Vector2Int> offsetSet = new HashSet<Vector2Int>();
            if (offsets != null && offsets.Count > 0)
            {
                for (int i = 0; i < offsets.Count; i++)
                {
                    offsetSet.Add(offsets[i]);
                }
            }
            else
            {
                offsetSet.Add(Vector2Int.zero);
            }

            _minOffset = new Vector2Int(int.MaxValue, int.MaxValue);
            _maxOffset = new Vector2Int(int.MinValue, int.MinValue);
            foreach (Vector2Int offset in offsetSet)
            {
                if (offset.x < _minOffset.x) _minOffset.x = offset.x;
                if (offset.y < _minOffset.y) _minOffset.y = offset.y;
                if (offset.x > _maxOffset.x) _maxOffset.x = offset.x;
                if (offset.y > _maxOffset.y) _maxOffset.y = offset.y;
            }

            ProceduralBoardMeshes.CreateFusedBlockMeshes(
                offsets,
                OuterInset,
                blockHeight,
                OutlineExpansion,
                out _bodyMesh,
                out _topMaskMesh,
                out _outlineRimMesh);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            MeshFilter bodyFilter = bodyGo.AddComponent<MeshFilter>();
            bodyFilter.sharedMesh = _bodyMesh;
            _bodyRenderer = bodyGo.AddComponent<MeshRenderer>();
            _bodyRenderer.sharedMaterial = blockMaterial;

            _pickupStencilMaskGo = new GameObject("PickupStencilMask");
            _pickupStencilMaskGo.transform.SetParent(transform, false);
            MeshFilter maskFilter = _pickupStencilMaskGo.AddComponent<MeshFilter>();
            maskFilter.sharedMesh = _topMaskMesh;
            MeshRenderer maskRenderer = _pickupStencilMaskGo.AddComponent<MeshRenderer>();
            maskRenderer.sharedMaterial = stencilMaskMaterial;
            maskRenderer.shadowCastingMode = ShadowCastingMode.Off;
            maskRenderer.receiveShadows = false;
            _pickupStencilMaskGo.SetActive(false);

            _pickupOutlineRimGo = new GameObject("PickupOutlineRim");
            _pickupOutlineRimGo.transform.SetParent(transform, false);
            MeshFilter outlineFilter = _pickupOutlineRimGo.AddComponent<MeshFilter>();
            outlineFilter.sharedMesh = _outlineRimMesh;
            MeshRenderer outlineRenderer = _pickupOutlineRimGo.AddComponent<MeshRenderer>();
            outlineRenderer.sharedMaterial = pickupOutlineMaterial;
            outlineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            outlineRenderer.receiveShadows = false;
            _pickupOutlineRimGo.SetActive(false);

            BuildPickColliders(offsetSet, blockHeight);
            SetBoardPositionImmediate(new Vector2(entry.Anchor.x, entry.Anchor.y));
        }

        public void SetPickupHighlighted(bool highlighted)
        {
            bool effective = highlighted && !IsExited;
            if (IsPickupHighlighted == effective)
            {
                return;
            }

            IsPickupHighlighted = effective;
            if (_pickupStencilMaskGo != null)
            {
                _pickupStencilMaskGo.SetActive(effective);
            }

            if (_pickupOutlineRimGo != null)
            {
                _pickupOutlineRimGo.SetActive(effective);
            }
        }

        public void SetBoardPositionImmediate(Vector2 boardPos)
        {
            _isSettling = false;
            CurrentBoardPosition = boardPos;
            transform.localPosition = new Vector3(boardPos.x, 0f, boardPos.y);
        }

        public void SettleToAnchor(Vector2Int targetAnchor, float durationSeconds = 0.10f)
        {
            if (IsExited)
            {
                return;
            }

            Vector2 target = new Vector2(targetAnchor.x, targetAnchor.y);
            if (durationSeconds <= 0.001f || (target - CurrentBoardPosition).sqrMagnitude < 1e-6f)
            {
                SetBoardPositionImmediate(target);
                return;
            }

            _settleStartPos = CurrentBoardPosition;
            _settleTargetPos = target;
            _settleElapsed = 0f;
            _settleDuration = durationSeconds;
            _isSettling = true;
        }

        public void BeginGateExit(
            GateView gate,
            Vector2Int exitAnchor,
            Transform boardTransform,
            float wallVisualInset,
            float outerWallThickness,
            Action<BlockView> onComplete)
        {
            if (IsExited)
            {
                return;
            }

            IsExited = true;
            _isSettling = false;
            SetPickupHighlighted(false);
            DisableColliders();

            if (gate == null || boardTransform == null)
            {
                _isExitAnimating = false;
                gameObject.SetActive(false);
                onComplete?.Invoke(this);
                return;
            }

            Vector2Int outwardStep = gate.OutwardDirection.ToOutwardStep();
            _exitOutwardDir2D = new Vector2(outwardStep.x, outwardStep.y).normalized;
            _exitStartPos = CurrentBoardPosition;
            _exitAlignedAnchor = new Vector2(exitAnchor.x, exitAnchor.y);

            bool isVerticalGate = gate.OutwardDirection.IsVerticalGate();
            int depthCells = isVerticalGate
                ? (_maxOffset.y - _minOffset.y + 1)
                : (_maxOffset.x - _minOffset.x + 1);

            _exitSlideDistance = depthCells + wallVisualInset + outerWallThickness + 0.12f;
            _exitDuration = BaseExitSlideDuration + Mathf.Max(0, depthCells - 1) * ExitSlidePerExtraCell;
            _exitElapsed = 0f;
            _isExitAnimating = true;
            _onExitAnimationComplete = onComplete;

            ApplyExitClipPlane(gate, boardTransform);
        }

        public void CancelExitAnimation()
        {
            _isSettling = false;
            _isExitAnimating = false;
            _onExitAnimationComplete = null;
            SetPickupHighlighted(false);
            CleanupExitClipMaterial();
        }

        public Vector3 GetExitBurstCenterLocal(GateView gate, Vector2Int exitAnchor, float boardWallHeight)
        {
            if (gate == null)
            {
                return new Vector3(exitAnchor.x + 0.5f, boardWallHeight * 0.5f, exitAnchor.y + 0.5f);
            }

            bool isVerticalGate = gate.OutwardDirection.IsVerticalGate();
            float blockSpanMid = isVerticalGate
                ? exitAnchor.x + (_minOffset.x + _maxOffset.x + 1) * 0.5f
                : exitAnchor.y + (_minOffset.y + _maxOffset.y + 1) * 0.5f;

            Vector3 entryCenter = gate.InnerEntryCenterLocal;
            return isVerticalGate
                ? new Vector3(blockSpanMid, boardWallHeight * 0.55f, entryCenter.z)
                : new Vector3(entryCenter.x, boardWallHeight * 0.55f, blockSpanMid);
        }

        public float GetSpanAlongGate(GateDirection direction)
        {
            return direction.IsVerticalGate()
                ? (_maxOffset.x - _minOffset.x + 1)
                : (_maxOffset.y - _minOffset.y + 1);
        }

        private void Update()
        {
            if (_isExitAnimating)
            {
                UpdateExitSlide();
                return;
            }

            if (!_isSettling || IsExited)
            {
                return;
            }

            _settleElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_settleElapsed / _settleDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            CurrentBoardPosition = Vector2.LerpUnclamped(_settleStartPos, _settleTargetPos, eased);
            transform.localPosition = new Vector3(CurrentBoardPosition.x, 0f, CurrentBoardPosition.y);

            if (t >= 1f)
            {
                SetBoardPositionImmediate(_settleTargetPos);
            }
        }

        private void OnDestroy()
        {
            CleanupExitClipMaterial();
            CleanupMeshes();
        }

        private void UpdateExitSlide()
        {
            _exitElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_exitElapsed / _exitDuration);

            // Quickly align perpendicular drift toward exact Gate alignment while accelerating outward
            float alignT = Mathf.Clamp01(t / 0.25f);
            float alignEased = 1f - (1f - alignT) * (1f - alignT);
            float slideEased = t * (0.35f + 0.65f * t);

            Vector2 basePos = Vector2.Lerp(_exitStartPos, _exitAlignedAnchor, alignEased);
            Vector2 boardPos = basePos + _exitOutwardDir2D * (_exitSlideDistance * slideEased);

            float dropT = Mathf.Clamp01(t / 0.15f);
            float localY = Mathf.Lerp(0f, ExitUnderGateDropY, dropT);

            CurrentBoardPosition = boardPos;
            transform.localPosition = new Vector3(boardPos.x, localY, boardPos.y);

            if (t >= 1f)
            {
                _isExitAnimating = false;
                gameObject.SetActive(false);
                CleanupExitClipMaterial();

                Action<BlockView> callback = _onExitAnimationComplete;
                _onExitAnimationComplete = null;
                callback?.Invoke(this);
            }
        }

        private void ApplyExitClipPlane(GateView gate, Transform boardTransform)
        {
            if (_bodyRenderer == null || _bodyRenderer.sharedMaterial == null)
            {
                return;
            }

            Vector3 worldOutward = boardTransform.TransformDirection(gate.OutwardLocalDir).normalized;
            Vector3 worldClipPoint = boardTransform.TransformPoint(gate.OuterClipPointLocal);

            // Keep fragments where dot(positionWS, -worldOutward) + dot(worldClipPoint, worldOutward) >= 0
            Vector4 clipPlane = new Vector4(
                -worldOutward.x,
                -worldOutward.y,
                -worldOutward.z,
                Vector3.Dot(worldClipPoint, worldOutward));

            CleanupExitClipMaterial();
            _exitClipMaterial = new Material(_bodyRenderer.sharedMaterial);
            _exitClipMaterial.SetFloat(ClipEnabledId, 1f);
            _exitClipMaterial.SetVector(ClipPlaneId, clipPlane);
            _bodyRenderer.sharedMaterial = _exitClipMaterial;
        }

        private void CleanupExitClipMaterial()
        {
            if (_exitClipMaterial != null)
            {
                Destroy(_exitClipMaterial);
                _exitClipMaterial = null;
            }
        }

        private void BuildPickColliders(HashSet<Vector2Int> offsetSet, float blockHeight)
        {
            float bridgeWidth = OuterInset * 2f;

            foreach (Vector2Int offset in offsetSet)
            {
                AddBoxCollider(
                    new Vector3(offset.x + 0.5f, blockHeight * 0.5f, offset.y + 0.5f),
                    new Vector3(CellVisualSize, blockHeight, CellVisualSize));

                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                {
                    AddBoxCollider(
                        new Vector3(offset.x + 1f, blockHeight * 0.5f, offset.y + 0.5f),
                        new Vector3(bridgeWidth, blockHeight, CellVisualSize));
                }

                if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                {
                    AddBoxCollider(
                        new Vector3(offset.x + 0.5f, blockHeight * 0.5f, offset.y + 1f),
                        new Vector3(CellVisualSize, blockHeight, bridgeWidth));
                }
            }
        }

        private void AddBoxCollider(Vector3 center, Vector3 size)
        {
            BoxCollider col = gameObject.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
            _colliders.Add(col);
        }

        private void DisableColliders()
        {
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i] != null)
                {
                    _colliders[i].enabled = false;
                }
            }
        }

        private void CleanupExistingVisualsAndColliders()
        {
            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i] != null)
                {
                    Destroy(_colliders[i]);
                }
            }

            _colliders.Clear();

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            _bodyRenderer = null;
            _pickupStencilMaskGo = null;
            _pickupOutlineRimGo = null;
        }

        private void CleanupMeshes()
        {
            if (_bodyMesh != null)
            {
                Destroy(_bodyMesh);
                _bodyMesh = null;
            }

            if (_topMaskMesh != null)
            {
                Destroy(_topMaskMesh);
                _topMaskMesh = null;
            }

            if (_outlineRimMesh != null)
            {
                Destroy(_outlineRimMesh);
                _outlineRimMesh = null;
            }
        }
    }
}
