using BlockOut.Logic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace BlockOut.Unity
{
    public sealed class BlockDragController : MonoBehaviour
    {
        [Header("Drag Tuning (ADR-0001)")]
        [SerializeField] private float dragThresholdPixels = 7f;
        [SerializeField] private float maxSpeedCellsPerSec = BoardDragSweep.DefaultMaxSpeedCellsPerSec;
        [SerializeField] private float maxSubStepCells = BoardDragSweep.DefaultMaxSubStepCells;
        [SerializeField] private float draggedHitboxSize = BoardDragSweep.DefaultHitboxSize;
        [SerializeField] private float releaseSettleSeconds = 0.10f;

        private Camera _camera;
        private GameSession _session;
        private BoardView _boardView;

        private bool _trackingMouse;
        private int _activeTouchId = -1;
        private int _candidateBlockId = -1;
        private BlockView _candidateBlockView;
        private bool _isDragEngaged;
        private Vector2 _pressScreenPos;
        private float _grabPlaneY;
        private Vector2 _grabOffsetBoard;

        public void Initialize(Camera gameplayCamera, GameSession session, BoardView boardView)
        {
            CancelTracking(settleBlock: false);

            _camera = gameplayCamera;
            _session = session;
            _boardView = boardView;
        }

        private void Update()
        {
            if (_session == null || _boardView == null || _camera == null)
            {
                return;
            }

            if (_session.IsInputLocked)
            {
                if (_trackingMouse || _activeTouchId >= 0)
                {
                    ReleaseActiveDrag();
                }

                return;
            }

            if (_activeTouchId >= 0)
            {
                UpdateActiveTouch();
                return;
            }

            if (_trackingMouse)
            {
                UpdateActiveMouse();
                return;
            }

            TryBeginPointerCapture();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ReleaseActiveDrag();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                ReleaseActiveDrag();
            }
        }

        private void TryBeginPointerCapture()
        {
            // Enforce single-finger touch: ignore secondary touches even if finger 1 is on empty space or UI
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                var touches = touchscreen.touches;
                int activeTouchCount = 0;
                TouchControl beganTouch = null;

                for (int i = 0; i < touches.Count; i++)
                {
                    TouchControl touch = touches[i];
                    TouchPhase phase = touch.phase.ReadValue();
                    if (phase == TouchPhase.Began || phase == TouchPhase.Moved || phase == TouchPhase.Stationary)
                    {
                        activeTouchCount++;
                        if (phase == TouchPhase.Began)
                        {
                            beganTouch = touch;
                        }
                    }
                }

                if (activeTouchCount > 0)
                {
                    if (activeTouchCount == 1 && beganTouch != null)
                    {
                        int touchId = beganTouch.touchId.ReadValue();
                        Vector2 screenPos = beganTouch.position.ReadValue();

                        if (!IsPointerOverUi(touchId) && TryCaptureCandidateBlock(screenPos))
                        {
                            _activeTouchId = touchId;
                        }
                    }

                    return;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                if (IsPointerOverUi(pointerId: -1))
                {
                    return;
                }

                if (TryCaptureCandidateBlock(screenPos))
                {
                    _trackingMouse = true;
                }
            }
        }

        private void UpdateActiveTouch()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen == null)
            {
                ReleaseActiveDrag();
                return;
            }

            TouchControl activeTouch = null;
            var touches = touchscreen.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].touchId.ReadValue() == _activeTouchId)
                {
                    activeTouch = touches[i];
                    break;
                }
            }

            if (activeTouch == null)
            {
                ReleaseActiveDrag();
                return;
            }

            TouchPhase phase = activeTouch.phase.ReadValue();
            if (phase == TouchPhase.Ended || phase == TouchPhase.Canceled || phase == TouchPhase.None)
            {
                ReleaseActiveDrag();
                return;
            }

            ProcessHeldPointer(activeTouch.position.ReadValue());
        }

        private void UpdateActiveMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
            {
                ReleaseActiveDrag();
                return;
            }

            ProcessHeldPointer(mouse.position.ReadValue());
        }

        private bool TryCaptureCandidateBlock(Vector2 screenPos)
        {
            Ray ray = _camera.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                return false;
            }

            BlockView blockView = hit.collider.GetComponentInParent<BlockView>();
            if (blockView == null || blockView.IsExited)
            {
                return false;
            }

            Vector3 localHit = _boardView.transform.InverseTransformPoint(hit.point);
            _candidateBlockId = blockView.BlockId;
            _candidateBlockView = blockView;
            _isDragEngaged = false;
            _pressScreenPos = screenPos;
            _grabPlaneY = hit.point.y;
            _grabOffsetBoard = new Vector2(localHit.x, localHit.z) - blockView.CurrentBoardPosition;
            return true;
        }

        private void ProcessHeldPointer(Vector2 screenPos)
        {
            if (_candidateBlockView == null || _candidateBlockView.IsExited)
            {
                CancelTracking(settleBlock: false);
                return;
            }

            if (!_isDragEngaged)
            {
                float thresholdSq = dragThresholdPixels * dragThresholdPixels;
                if ((screenPos - _pressScreenPos).sqrMagnitude < thresholdSq)
                {
                    return;
                }

                if (!_session.TryBeginDrag(_candidateBlockId))
                {
                    CancelTracking(settleBlock: false);
                    return;
                }

                _isDragEngaged = true;
                _candidateBlockView.SetBoardPositionImmediate(_candidateBlockView.CurrentBoardPosition);
                _candidateBlockView.SetPickupHighlighted(true);
            }

            if (!_session.IsDragging || _session.ActiveDragBlockId != _candidateBlockId)
            {
                CancelTracking(settleBlock: true);
                return;
            }

            if (!TryProjectScreenToBoardPlane(screenPos, out Vector2 pointerBoardPos))
            {
                return;
            }

            Vector2 targetBoardPos = pointerBoardPos - _grabOffsetBoard;
            Vector2 currentBoardPos = _candidateBlockView.CurrentBoardPosition;
            DragSweepConfig sweepConfig = new DragSweepConfig(maxSpeedCellsPerSec, maxSubStepCells, draggedHitboxSize);

            Vector2 nextBoardPos = BoardDragSweep.SweepTowardTarget(
                _session.Board,
                _candidateBlockId,
                currentBoardPos,
                targetBoardPos,
                Time.deltaTime,
                sweepConfig,
                OnSubStepSnapped,
                ShouldContinueSweep);

            if (!_session.IsDragging || _candidateBlockView == null || _candidateBlockView.IsExited)
            {
                CancelTracking(settleBlock: false);
                return;
            }

            _candidateBlockView.SetBoardPositionImmediate(nextBoardPos);
        }

        private void OnSubStepSnapped(Vector2Int snappedAnchor)
        {
            if (_session != null && _session.IsDragging)
            {
                _session.UpdateDragAnchor(snappedAnchor);
            }
        }

        private bool ShouldContinueSweep()
        {
            return _session != null &&
                   _session.IsDragging &&
                   _session.ActiveDragBlockId == _candidateBlockId &&
                   _candidateBlockView != null &&
                   !_candidateBlockView.IsExited;
        }

        public void ReleaseActiveDrag()
        {
            CancelTracking(settleBlock: true);
        }

        private void CancelTracking(bool settleBlock)
        {
            int blockId = _candidateBlockId;
            if (_candidateBlockView != null)
            {
                _candidateBlockView.SetPickupHighlighted(false);
            }

            if (_isDragEngaged && _session != null)
            {
                _session.EndDrag();

                if (settleBlock &&
                    blockId >= 0 &&
                    _session.TryGetActiveBlockAnchor(blockId, out Vector2Int validAnchor) &&
                    _boardView != null &&
                    _boardView.TryGetBlockView(blockId, out BlockView view) &&
                    view != null &&
                    !view.IsExited)
                {
                    view.SettleToAnchor(validAnchor, releaseSettleSeconds);
                }
            }

            _trackingMouse = false;
            _activeTouchId = -1;
            _candidateBlockId = -1;
            _candidateBlockView = null;
            _isDragEngaged = false;
        }

        private bool TryProjectScreenToBoardPlane(Vector2 screenPos, out Vector2 boardPos)
        {
            Ray ray = _camera.ScreenPointToRay(screenPos);
            Plane dragPlane = new Plane(Vector3.up, new Vector3(0f, _grabPlaneY, 0f));

            if (dragPlane.Raycast(ray, out float enter))
            {
                Vector3 worldHit = ray.GetPoint(enter);
                Vector3 localHit = _boardView.transform.InverseTransformPoint(worldHit);
                boardPos = new Vector2(localHit.x, localHit.z);
                return true;
            }

            boardPos = Vector2.zero;
            return false;
        }

        private static bool IsPointerOverUi(int pointerId)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (pointerId >= 0)
            {
                return eventSystem.IsPointerOverGameObject(pointerId);
            }

            return eventSystem.IsPointerOverGameObject();
        }
    }
}
