using BlockOut.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockOut.Unity
{
    /// <summary>
    /// Visual representation of a single boundary Gate: Wall-flush colored border segment,
    /// crisp outward white triangles/arrows, and smooth outward shutter retraction back into
    /// the continuous neutral Wall once all Blocks of its Color finish exiting.
    /// </summary>
    public sealed class GateView : MonoBehaviour
    {
        public const float DefaultRetractDuration = 0.20f;
        private const float GateHeightOffset = 0.004f;
        private const float GateThicknessOverlap = 0.004f;
        private const float ArrowHeightOffset = 0.004f;

        private Transform _bodyTransform;
        private Transform _arrowsRoot;
        private Vector3 _initialBodyScale;
        private Vector3 _initialBodyLocalPos;
        private Vector3 _outerEdgeAnchorLocalPos;
        private bool _isVerticalGate;

        private bool _isRetracting;
        private float _retractElapsed;
        private float _retractDuration;

        public int GateIndex { get; private set; } = -1;
        public BlockColor GateColor { get; private set; }
        public GateDirection OutwardDirection { get; private set; }
        public Vector2Int AnchorCell { get; private set; }
        public int Span { get; private set; }
        public bool IsRetracting => _isRetracting;
        public bool IsRetracted { get; private set; }

        /// <summary>BoardView-local normalized outward exit vector.</summary>
        public Vector3 OutwardLocalDir { get; private set; }

        /// <summary>BoardView-local point on the Gate's outer edge where exiting Blocks are clipped.</summary>
        public Vector3 OuterClipPointLocal { get; private set; }

        /// <summary>BoardView-local point on the Gate's inner entrance edge for VFX spawning.</summary>
        public Vector3 InnerEntryCenterLocal { get; private set; }

        public void Initialize(
            int gateIndex,
            GateEntry gate,
            float wallHeight,
            float wallVisualInset,
            float outerWallThickness,
            Material gateMaterial,
            Mesh arrowMesh,
            Material arrowMaterial)
        {
            GateIndex = gateIndex;
            GateColor = gate.Color;
            OutwardDirection = gate.OutwardDirection;
            AnchorCell = gate.AnchorCell;
            Span = Mathf.Max(1, gate.Span);
            IsRetracted = false;
            _isRetracting = false;

            Vector2Int outwardStep = gate.OutwardDirection.ToOutwardStep();
            Vector2Int spanStep = gate.OutwardDirection.ToSpanStep();
            _isVerticalGate = gate.OutwardDirection.IsVerticalGate();

            float gateHeight = wallHeight + GateHeightOffset;
            float gateThickness = outerWallThickness + GateThicknessOverlap;
            float gateLength = Span - 0.04f;
            float innerEdgeDist = 0.5f + wallVisualInset;
            float outwardCenterDist = innerEdgeDist + outerWallThickness * 0.5f;
            float outerClipDist = innerEdgeDist + outerWallThickness;

            Vector2 anchorCenter = new Vector2(gate.AnchorCell.x + 0.5f, gate.AnchorCell.y + 0.5f);
            Vector2 spanMidpoint = anchorCenter + new Vector2(spanStep.x, spanStep.y) * ((Span - 1) * 0.5f);
            Vector2 gateCenter2D = spanMidpoint + new Vector2(outwardStep.x, outwardStep.y) * outwardCenterDist;
            Vector2 innerEntry2D = spanMidpoint + new Vector2(outwardStep.x, outwardStep.y) * innerEdgeDist;
            Vector2 outerClip2D = spanMidpoint + new Vector2(outwardStep.x, outwardStep.y) * outerClipDist;

            OutwardLocalDir = new Vector3(outwardStep.x, 0f, outwardStep.y).normalized;
            InnerEntryCenterLocal = new Vector3(innerEntry2D.x, wallHeight * 0.5f, innerEntry2D.y);
            OuterClipPointLocal = new Vector3(outerClip2D.x, 0f, outerClip2D.y);

            transform.localPosition = new Vector3(gateCenter2D.x, 0f, gateCenter2D.y);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            _initialBodyScale = _isVerticalGate
                ? new Vector3(gateLength, gateHeight, gateThickness)
                : new Vector3(gateThickness, gateHeight, gateLength);
            _initialBodyLocalPos = new Vector3(0f, gateHeight * 0.5f, 0f);
            _outerEdgeAnchorLocalPos = _initialBodyLocalPos + OutwardLocalDir * (gateThickness * 0.5f);

            GameObject bodyGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyGo.name = "GateBody";
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = _initialBodyLocalPos;
            bodyGo.transform.localScale = _initialBodyScale;
            _bodyTransform = bodyGo.transform;

            Collider col = bodyGo.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            MeshRenderer bodyRenderer = bodyGo.GetComponent<MeshRenderer>();
            if (bodyRenderer != null && gateMaterial != null)
            {
                bodyRenderer.sharedMaterial = gateMaterial;
            }

            GameObject arrowsGo = new GameObject("GateArrows");
            arrowsGo.transform.SetParent(transform, false);
            arrowsGo.transform.localPosition = new Vector3(0f, gateHeight + ArrowHeightOffset, 0f);
            _arrowsRoot = arrowsGo.transform;

            Quaternion arrowRot = Quaternion.LookRotation(OutwardLocalDir, Vector3.up);
            Vector3 spanDirLocal = new Vector3(spanStep.x, 0f, spanStep.y);
            float halfSpanOffset = (Span - 1) * 0.5f;

            for (int i = 0; i < Span; i++)
            {
                float alongSpan = i - halfSpanOffset;
                GameObject arrowGo = new GameObject($"Arrow_{i}");
                arrowGo.transform.SetParent(_arrowsRoot, false);
                arrowGo.transform.localPosition = spanDirLocal * alongSpan;
                arrowGo.transform.localRotation = arrowRot;
                arrowGo.transform.localScale = Vector3.one;

                MeshFilter mf = arrowGo.AddComponent<MeshFilter>();
                mf.sharedMesh = arrowMesh;

                MeshRenderer mr = arrowGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = arrowMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        public void BeginRetract(float durationSeconds = DefaultRetractDuration)
        {
            if (IsRetracted || _isRetracting)
            {
                return;
            }

            if (durationSeconds <= 0.001f)
            {
                CompleteRetract();
                return;
            }

            _isRetracting = true;
            _retractElapsed = 0f;
            _retractDuration = durationSeconds;
        }

        public void ResetVisualImmediate()
        {
            _isRetracting = false;
            IsRetracted = false;
            _retractElapsed = 0f;

            if (_bodyTransform != null)
            {
                _bodyTransform.localScale = _initialBodyScale;
                _bodyTransform.localPosition = _initialBodyLocalPos;
            }

            if (_arrowsRoot != null)
            {
                _arrowsRoot.localScale = Vector3.one;
                _arrowsRoot.gameObject.SetActive(true);
            }

            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (!_isRetracting || IsRetracted)
            {
                return;
            }

            _retractElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_retractElapsed / _retractDuration);
            float smooth = t * t * (3f - 2f * t);

            if (_arrowsRoot != null)
            {
                float arrowScale = Mathf.Clamp01(1f - smooth / 0.45f);
                _arrowsRoot.localScale = Vector3.one * arrowScale;
                if (arrowScale <= 0.001f && _arrowsRoot.gameObject.activeSelf)
                {
                    _arrowsRoot.gameObject.SetActive(false);
                }
            }

            if (_bodyTransform != null)
            {
                // Retract smoothly outward into the outer perimeter over the full 0.2s duration,
                // progressively revealing the continuous neutral Wall underneath from inner edge outward.
                float remainingFrac = Mathf.Max(0.001f, 1f - smooth);
                Vector3 scale = _initialBodyScale;
                if (_isVerticalGate)
                {
                    scale.z = _initialBodyScale.z * remainingFrac;
                }
                else
                {
                    scale.x = _initialBodyScale.x * remainingFrac;
                }

                float halfRemainingThickness = (_isVerticalGate ? scale.z : scale.x) * 0.5f;
                _bodyTransform.localScale = scale;
                _bodyTransform.localPosition = _outerEdgeAnchorLocalPos - OutwardLocalDir * halfRemainingThickness;
            }

            if (t >= 1f)
            {
                CompleteRetract();
            }
        }

        private void CompleteRetract()
        {
            _isRetracting = false;
            IsRetracted = true;
            gameObject.SetActive(false);
        }
    }
}
