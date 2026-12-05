using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Multi-layer Parallax Controller for Kickstart2D.
    /// Drives smooth foreground and background depth effects relative to camera motion
    /// with seamless horizontal tiling support.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(50)]
    [AddComponentMenu("Kickstart2D/Kickstart Parallax Layer")]
    public class KickstartParallaxLayer : MonoBehaviour
    {
        [Tooltip("Camera tracked for parallax displacement (defaults to Camera.main).")]
        [SerializeField] private Camera targetCamera;

        [Header("Parallax Motion Factors")]
        [Tooltip("Horizontal parallax scalar (0 = anchored in world space, 1 = locked to camera).")]
        [Range(0f, 1.5f)] public float parallaxFactorX = 0.15f;

        [Tooltip("Vertical parallax scalar (0 = anchored vertically).")]
        [Range(0f, 1.5f)] public float parallaxFactorY = 0.12f;

        [Header("Seamless Tiling & Looping")]
        [Tooltip("Enable horizontal position wrapping for endless looping sprites (disable for full-span clamped landscapes).")]
        public bool infiniteHorizontalScroll = false;

        [Tooltip("Width of the tileable sprite in world units before wrapping.")]
        public float textureUnitSizeX = 20f;

        [Header("Autonomous Wind & Drift")]
        [Tooltip("Continuous horizontal drift speed in world units per second (e.g. for clouds).")]
        public float driftSpeed = 0f;

        [SerializeField, HideInInspector] private Vector3 _startPosition;
        [SerializeField, HideInInspector] private Vector3 _startCameraPosition;
        [SerializeField, HideInInspector] private bool _hasAnchor;
        private float _driftOffset = 0f;

        private void OnEnable()
        {
            if (!_hasAnchor)
            {
                InitializeAnchor();
            }
        }

        private void Start()
        {
            if (!_hasAnchor)
            {
                InitializeAnchor();
            }
        }

        public void InitializeAnchor()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            _startPosition = transform.position;
            if (targetCamera != null)
            {
                _startCameraPosition = targetCamera.transform.position;
                _hasAnchor = true;
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
                if (!_hasAnchor) InitializeAnchor();
            }

            if (!_hasAnchor)
            {
                InitializeAnchor();
            }

            Vector3 cameraDelta = targetCamera.transform.position - _startCameraPosition;

            if (driftSpeed != 0f && Application.isPlaying)
            {
                _driftOffset += driftSpeed * Time.deltaTime;
            }

            float newX = _startPosition.x + _driftOffset + (cameraDelta.x * parallaxFactorX);
            float newY = _startPosition.y + (cameraDelta.y * parallaxFactorY);

            if (infiniteHorizontalScroll && textureUnitSizeX > 0.1f)
            {
                float relativeCameraDist = targetCamera.transform.position.x * (1f - parallaxFactorX);
                if (relativeCameraDist > _startPosition.x + (textureUnitSizeX * 0.5f))
                {
                    _startPosition.x += textureUnitSizeX;
                }
                else if (relativeCameraDist < _startPosition.x - (textureUnitSizeX * 0.5f))
                {
                    _startPosition.x -= textureUnitSizeX;
                }
            }

            transform.position = new Vector3(newX, newY, transform.position.z);
        }
    }
}
