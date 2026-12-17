using UnityEngine;

namespace BlockOut.Unity
{
    [RequireComponent(typeof(Camera))]
    public sealed class BoardCameraController : MonoBehaviour
    {
        [Header("Tilted Orthographic Framing")]
        [SerializeField, Range(68f, 78f)] private float pitchDegrees = 72f;
        [SerializeField, Range(0f, 0.35f)] private float topHudSafeMargin = 0.14f;
        [SerializeField, Range(0f, 0.25f)] private float bottomSafeMargin = 0.06f;
        [SerializeField, Range(0f, 0.25f)] private float horizontalSafeMargin = 0.06f;
        [SerializeField] private float cameraDistance = 20f;

        private Camera _camera;
        private Bounds _framedBounds;
        private bool _hasBounds;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private Rect _lastSafeArea;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        public void FrameBounds(Bounds worldBounds)
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            _framedBounds = worldBounds;
            _hasBounds = true;
            ApplyFraming();
        }

        private void LateUpdate()
        {
            if (!_hasBounds)
            {
                return;
            }

            if (Screen.width != _lastScreenWidth ||
                Screen.height != _lastScreenHeight ||
                Screen.safeArea != _lastSafeArea)
            {
                ApplyFraming();
            }
        }

        public void ApplyFraming()
        {
            if (_camera == null || !_hasBounds)
            {
                return;
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _lastSafeArea = Screen.safeArea;

            float aspect = _lastScreenHeight > 0
                ? (float)_lastScreenWidth / _lastScreenHeight
                : (_camera.aspect > 0f ? _camera.aspect : 9f / 16f);

            // Factor hardware Screen.safeArea insets (notches/cutouts) into viewport margins
            float safeLeft = _lastScreenWidth > 0 ? _lastSafeArea.xMin / _lastScreenWidth : 0f;
            float safeRight = _lastScreenWidth > 0 ? (_lastScreenWidth - _lastSafeArea.xMax) / _lastScreenWidth : 0f;
            float safeBottom = _lastScreenHeight > 0 ? _lastSafeArea.yMin / _lastScreenHeight : 0f;
            float safeTop = _lastScreenHeight > 0 ? (_lastScreenHeight - _lastSafeArea.yMax) / _lastScreenHeight : 0f;

            float effectiveTop = Mathf.Clamp(safeTop + topHudSafeMargin, 0f, 0.45f);
            float effectiveBottom = Mathf.Clamp(Mathf.Max(safeBottom, bottomSafeMargin), 0f, 0.30f);
            float effectiveLeft = Mathf.Clamp(Mathf.Max(safeLeft, horizontalSafeMargin), 0f, 0.30f);
            float effectiveRight = Mathf.Clamp(Mathf.Max(safeRight, horizontalSafeMargin), 0f, 0.30f);

            _camera.orthographic = true;
            Quaternion rotation = Quaternion.Euler(pitchDegrees, 0f, 0f);
            transform.rotation = rotation;

            Vector3 camRight = rotation * Vector3.right;
            Vector3 camUp = rotation * Vector3.up;
            Vector3 camForward = rotation * Vector3.forward;

            // Project all 8 corners of the Board+Walls+Gates bounds onto camera Right and Up axes
            Vector3 min = _framedBounds.min;
            Vector3 max = _framedBounds.max;

            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            for (int ix = 0; ix < 2; ix++)
            {
                float x = ix == 0 ? min.x : max.x;
                for (int iy = 0; iy < 2; iy++)
                {
                    float y = iy == 0 ? min.y : max.y;
                    for (int iz = 0; iz < 2; iz++)
                    {
                        float z = iz == 0 ? min.z : max.z;
                        Vector3 corner = new Vector3(x, y, z);

                        float px = Vector3.Dot(corner, camRight);
                        float py = Vector3.Dot(corner, camUp);

                        if (px < minX) minX = px;
                        if (px > maxX) maxX = px;
                        if (py < minY) minY = py;
                        if (py > maxY) maxY = py;
                    }
                }
            }

            float spanX = Mathf.Max(0.1f, maxX - minX);
            float spanY = Mathf.Max(0.1f, maxY - minY);

            float usableVertical = Mathf.Clamp(1f - effectiveTop - effectiveBottom, 0.2f, 1f);
            float usableHorizontal = Mathf.Clamp(1f - effectiveLeft - effectiveRight, 0.2f, 1f);

            float sizeForVertical = (spanY * 0.5f) / usableVertical;
            float sizeForHorizontal = (spanX * 0.5f) / (Mathf.Max(0.1f, aspect) * usableHorizontal);
            float orthoSize = Mathf.Max(sizeForVertical, sizeForHorizontal);

            _camera.orthographicSize = orthoSize;

            float centerX = (minX + maxX) * 0.5f;
            float centerY = (minY + maxY) * 0.5f;
            float horizontalShift = (effectiveRight - effectiveLeft) * orthoSize * aspect;
            float verticalShift = (effectiveTop - effectiveBottom) * orthoSize;

            float centerForward = Vector3.Dot(_framedBounds.center, camForward);
            Vector3 cameraPos =
                camRight * (centerX + horizontalShift) +
                camUp * (centerY + verticalShift) +
                camForward * (centerForward - cameraDistance);

            transform.position = cameraPos;
        }
    }
}
