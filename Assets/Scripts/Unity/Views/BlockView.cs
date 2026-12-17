using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Unity
{
    public sealed class BlockView : MonoBehaviour
    {
        private const float CellVisualSize = 0.90f;
        private const float CellHalfInset = (1f - CellVisualSize) * 0.5f;

        private readonly List<Collider> _colliders = new List<Collider>();
        private bool _isSettling;
        private Vector2 _settleStartPos;
        private Vector2 _settleTargetPos;
        private float _settleElapsed;
        private float _settleDuration;

        public int BlockId { get; private set; } = -1;
        public BlockColor BlockColor { get; private set; }
        public Vector2 CurrentBoardPosition { get; private set; }
        public bool IsExited { get; private set; }

        public void Initialize(int blockId, BlockEntry entry, Material blockMaterial, float blockHeight)
        {
            BlockId = blockId;
            BlockColor = entry.Color;
            IsExited = false;
            _isSettling = false;
            _colliders.Clear();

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

            foreach (Vector2Int offset in offsetSet)
            {
                CreateSegment(
                    $"Cell_{offset.x}_{offset.y}",
                    new Vector3(offset.x + 0.5f, blockHeight * 0.5f, offset.y + 0.5f),
                    new Vector3(CellVisualSize, blockHeight, CellVisualSize),
                    blockMaterial,
                    addCollider: true);

                // Fuse interior horizontal seam between adjacent cells of the same Block
                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                {
                    CreateSegment(
                        $"BridgeX_{offset.x}_{offset.y}",
                        new Vector3(offset.x + 1f, blockHeight * 0.5f, offset.y + 0.5f),
                        new Vector3(CellHalfInset * 2.1f, blockHeight, CellVisualSize),
                        blockMaterial,
                        addCollider: true);
                }

                // Fuse interior vertical seam between adjacent cells of the same Block
                if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                {
                    CreateSegment(
                        $"BridgeZ_{offset.x}_{offset.y}",
                        new Vector3(offset.x + 0.5f, blockHeight * 0.5f, offset.y + 1f),
                        new Vector3(CellVisualSize, blockHeight, CellHalfInset * 2.1f),
                        blockMaterial,
                        addCollider: true);
                }

                // Fill 2x2 interior corner if all 4 surrounding cells belong to this Block
                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)) &&
                    offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)) &&
                    offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y + 1)))
                {
                    CreateSegment(
                        $"BridgeCorner_{offset.x}_{offset.y}",
                        new Vector3(offset.x + 1f, blockHeight * 0.5f, offset.y + 1f),
                        new Vector3(CellHalfInset * 2.1f, blockHeight, CellHalfInset * 2.1f),
                        blockMaterial,
                        addCollider: false);
                }
            }

            SetBoardPositionImmediate(new Vector2(entry.Anchor.x, entry.Anchor.y));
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

        public void MarkExited()
        {
            if (IsExited)
            {
                return;
            }

            IsExited = true;
            _isSettling = false;

            for (int i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i] != null)
                {
                    _colliders[i].enabled = false;
                }
            }

            gameObject.SetActive(false);
        }

        private void Update()
        {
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

        private void CreateSegment(
            string partName,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool addCollider)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = partName;
            cube.transform.SetParent(transform, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = localScale;

            MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            Collider col = cube.GetComponent<Collider>();
            if (addCollider)
            {
                if (col != null)
                {
                    _colliders.Add(col);
                }
            }
            else if (col != null)
            {
                Destroy(col);
            }
        }
    }
}
