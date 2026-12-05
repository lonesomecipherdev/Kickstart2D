using UnityEngine;
using UnityEngine.Events;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Interactive Tilted Lowering Drawbridge for Kickstart2D.
    /// Hinged at its left cliff pivot: starts tilted upward (+48° by default) with its walkable BoxCollider2D
    /// disabled until triggered, then smoothly eases down to 0° over 0.45s and enables its solid walkable collider.
    /// </summary>
    [AddComponentMenu("Kickstart2D/Kickstart Switch Bridge 2D")]
    public class KickstartSwitchBridge2D : MonoBehaviour
    {
        [Header("Bridge Pivot & Collider")]
        [Tooltip("Hinge Transform rotated when lowering (defaults to this Transform if unassigned).")]
        [SerializeField] private Transform bridgeTransform;

        [Tooltip("Solid walkable BoxCollider2D disabled while tilted and enabled once lowered flat.")]
        [SerializeField] private BoxCollider2D bridgeCollider;

        [Header("Rotation & Timing")]
        [Tooltip("Initial tilted angle around Z in degrees when locked/unactivated (+48 deg).")]
        [SerializeField] private float tiltedAngleZ = 48f;

        [Tooltip("Final flat walkable angle around Z in degrees when lowered (0 deg).")]
        [SerializeField] private float loweredAngleZ = 0f;

        [Tooltip("Duration in seconds for the ease-out lowering animation.")]
        [SerializeField] private float lowerDuration = 0.45f;

        [Header("Audio & Events")]
        [Tooltip("Optional custom audio clip played when the bridge lowers.")]
        [SerializeField] private AudioClip customBridgeSound;

        [Tooltip("Optional event invoked when the bridge finishes lowering.")]
        public UnityEvent onBridgeLowered;

        private bool _isTriggered;
        private bool _isLowered;
        private float _elapsed;

        public bool IsTriggered => _isTriggered;
        public bool IsLowered => _isLowered;

        public void Configure(
            Transform pivotTransform,
            BoxCollider2D walkableCollider,
            float startTiltZ = 48f,
            float flatAngleZ = 0f,
            float duration = 0.45f)
        {
            bridgeTransform = pivotTransform != null ? pivotTransform : transform;
            bridgeCollider = walkableCollider != null ? walkableCollider : bridgeTransform.GetComponent<BoxCollider2D>();
            tiltedAngleZ = startTiltZ;
            loweredAngleZ = flatAngleZ;
            lowerDuration = Mathf.Max(0.05f, duration);
            ApplyInitialTiltedState();
        }

        private void Awake()
        {
            if (bridgeTransform == null) bridgeTransform = transform;
            if (bridgeCollider == null) bridgeCollider = bridgeTransform.GetComponent<BoxCollider2D>();
            ApplyInitialTiltedState();
        }

        private void ApplyInitialTiltedState()
        {
            _isTriggered = false;
            _isLowered = false;
            _elapsed = 0f;

            if (bridgeTransform != null)
            {
                bridgeTransform.localRotation = Quaternion.Euler(0f, 0f, tiltedAngleZ);
            }

            if (bridgeCollider != null)
            {
                bridgeCollider.enabled = false;
            }
        }

        private void Update()
        {
            if (!_isTriggered || _isLowered || bridgeTransform == null) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, lowerDuration));
            // Smooth cubic ease-out
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float currentZ = Mathf.LerpAngle(tiltedAngleZ, loweredAngleZ, eased);
            bridgeTransform.localRotation = Quaternion.Euler(0f, 0f, currentZ);

            if (t >= 1f)
            {
                _isLowered = true;
                bridgeTransform.localRotation = Quaternion.Euler(0f, 0f, loweredAngleZ);
                Physics2D.SyncTransforms();

                if (bridgeCollider != null)
                {
                    bridgeCollider.enabled = true;
                }

                onBridgeLowered?.Invoke();
            }
        }

        public void LowerBridge()
        {
            if (_isTriggered) return;
            _isTriggered = true;
            _elapsed = 0f;

            KickstartRetroAudio2D.PlaySwitchGate(customBridgeSound);
        }

        public void ResetBridge()
        {
            ApplyInitialTiltedState();
        }
    }
}
