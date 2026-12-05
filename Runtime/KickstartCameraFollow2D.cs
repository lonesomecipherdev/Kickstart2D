using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Smooth, showcase-grade 2D Camera Follow for Kickstart2D.
    /// Provides smooth target tracking, horizontal look-ahead, vertical deadzone,
    /// and scene bounds clamping so the ground remains anchored at the bottom third of the screen.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("Kickstart2D/Kickstart Camera Follow 2D")]
    [RequireComponent(typeof(Camera))]
    public class KickstartCameraFollow2D : MonoBehaviour
    {
        [Header("Target Tracking")]
        [Tooltip("Target transform to follow (usually the Player).")]
        public Transform target;

        [Tooltip("Positional offset relative to the target (Y offset anchors ground in lower third).")]
        public Vector2 offset = new Vector2(1.5f, 2.2f);

        [Tooltip("Tracking responsiveness (higher = snappier, lower = smoother).")]
        [Range(1f, 30f)] public float smoothSpeed = 8f;

        [Header("Look-Ahead & Deadzone")]
        [Tooltip("Extra horizontal distance to lead in the direction of movement.")]
        public float lookAheadDistance = 2.0f;

        [Tooltip("Vertical window (units) where minor jumps or small hops do not displace the camera.")]
        public float verticalDeadzone = 1.2f;

        [Header("Bounds Clamping")]
        [Tooltip("Enable viewport position clamping.")]
        public bool clampBounds = true;

        [Tooltip("Minimum (bottom-left) camera viewport center coordinates.")]
        public Vector2 minBounds = new Vector2(-5f, 2.0f);

        [Tooltip("Maximum (top-right) camera viewport center coordinates.")]
        public Vector2 maxBounds = new Vector2(65f, 15f);

        [Header("Level Edge Clamping")]
        [Tooltip("If true, dynamically computes horizontal viewport clamping bounds from levelMinX/levelMaxX and current camera aspect ratio so no empty void is ever revealed.")]
        public bool useLevelEdgeBounds = true;

        [Tooltip("Far-left world coordinate of the level geometry.")]
        public float levelMinX = -2.0f;

        [Tooltip("Far-right world coordinate of the level geometry.")]
        public float levelMaxX = 92.0f;

        private float _targetY;
        private float _currentLookAhead;
        private Camera _cam;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (target != null)
            {
                _targetY = target.position.y + offset.y;
            }
        }

        /// <summary>
        /// Explicitly update horizontal bounds from level geometry platform limits.
        /// </summary>
        public void SetLevelEdgeBounds(float floorMinX, float floorMaxX)
        {
            useLevelEdgeBounds = true;
            levelMinX = floorMinX;
            levelMaxX = floorMaxX;
            UpdateBoundsFromLevelEdges();
        }

        /// <summary>
        /// Recalculates minBounds.x and maxBounds.x using current camera aspect and level edges.
        /// </summary>
        public void UpdateBoundsFromLevelEdges()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_cam == null) return;

            float aspect = (_cam.aspect > 0.01f) ? _cam.aspect : (16f / 9f);
            float cameraHalfWidth = _cam.orthographic ? (_cam.orthographicSize * aspect) : 10f;
            minBounds.x = levelMinX + cameraHalfWidth;
            maxBounds.x = levelMaxX - cameraHalfWidth;

            if (minBounds.x > maxBounds.x)
            {
                float mid = (levelMinX + levelMaxX) * 0.5f;
                minBounds.x = mid;
                maxBounds.x = mid;
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            // Horizontal Look-Ahead based on target movement
            float targetMoveX = 0f;
            var rb = target.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                targetMoveX = Mathf.Sign(rb.linearVelocity.x);
                if (Mathf.Abs(rb.linearVelocity.x) < 0.2f) targetMoveX = 0f;
#else
                targetMoveX = Mathf.Sign(rb.velocity.x);
                if (Mathf.Abs(rb.velocity.x) < 0.2f) targetMoveX = 0f;
#endif
            }

            float desiredLookAhead = targetMoveX * lookAheadDistance;
            _currentLookAhead = Mathf.Lerp(_currentLookAhead, desiredLookAhead, Time.deltaTime * 3f);

            // Vertical Deadzone (anchors the ground firmly at the bottom third)
            float desiredTargetY = target.position.y + offset.y;
            if (Mathf.Abs(desiredTargetY - _targetY) > verticalDeadzone)
            {
                if (desiredTargetY > _targetY)
                {
                    _targetY = desiredTargetY - verticalDeadzone;
                }
                else
                {
                    _targetY = desiredTargetY + verticalDeadzone;
                }
            }

            Vector3 desiredPosition = new Vector3(
                target.position.x + offset.x + _currentLookAhead,
                _targetY,
                transform.position.z
            );

            if (clampBounds)
            {
                float minX = minBounds.x;
                float maxX = maxBounds.x;

                if (useLevelEdgeBounds)
                {
                    if (_cam == null) _cam = GetComponent<Camera>();
                    if (_cam != null)
                    {
                        float aspect = (_cam.aspect > 0.01f) ? _cam.aspect : (16f / 9f);
                        float cameraHalfWidth = _cam.orthographic ? (_cam.orthographicSize * aspect) : 10f;
                        minX = levelMinX + cameraHalfWidth;
                        maxX = levelMaxX - cameraHalfWidth;
                        if (minX > maxX) minX = maxX = (levelMinX + levelMaxX) * 0.5f;
                    }
                }

                desiredPosition.x = Mathf.Clamp(desiredPosition.x, minX, maxX);
                desiredPosition.y = Mathf.Clamp(desiredPosition.y, minBounds.y, maxBounds.y);
            }

            if (Application.isPlaying)
            {
                transform.position = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);
            }
            else
            {
                transform.position = desiredPosition;
            }
        }
    }
}
