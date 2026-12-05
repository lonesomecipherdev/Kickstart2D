using UnityEngine;
using UnityEngine.Events;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Reusable Stone Portcullis Gate or Lowering Timber Drawbridge controlled by KickstartPressureSwitch2D.
    /// Smoothly interpolates toward openOffset (and optional openEulerAngles) with easing when activated.
    /// </summary>
    [AddComponentMenu("Kickstart2D/Kickstart Switch Gate 2D")]
    public class KickstartSwitchGate2D : MonoBehaviour
    {
        [Header("Gate / Drawbridge Target")]
        [Tooltip("Gate or bridge Transform to slide/rotate when opened (defaults to this Transform if unassigned).")]
        [SerializeField] private Transform targetGateOrBridge;

        [Tooltip("Local offset applied when opened (e.g. (0, 3.6, 0) to lift a stone gate upward).")]
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 3.6f, 0f);

        [Tooltip("Speed multiplier for the easing open transition.")]
        [SerializeField] private float openSpeed = 3.5f;

        [Header("Optional Drawbridge Rotation & Audio")]
        [Tooltip("Optional local Euler angle delta when opened (e.g. (0, 0, -90) for a lowering drawbridge).")]
        [SerializeField] private Vector3 openEulerAngles = Vector3.zero;

        [Tooltip("Optional solid collider enabled only while closed (for gates) or enabled only when open (for drawbridges).")]
        [SerializeField] private Collider2D gateBlockingCollider;

        [Tooltip("Optional custom sound played when the gate/bridge opens.")]
        [SerializeField] private AudioClip customOpenSound;

        [Tooltip("Optional UnityEvent dispatched when this gate opens.")]
        public UnityEvent onGateOpened;

        private Vector3 _closedLocalPos;
        private Quaternion _closedLocalRot;
        private bool _initialized;
        private bool _isOpen;
        private float _progress;

        public bool IsOpen => _isOpen;

        public void Configure(Transform gateTransform, Vector3 targetOpenOffset, float speed = 3.5f, Collider2D blockingCollider = null)
        {
            targetGateOrBridge = gateTransform != null ? gateTransform : transform;
            openOffset = targetOpenOffset;
            openSpeed = Mathf.Max(0.1f, speed);
            gateBlockingCollider = blockingCollider != null ? blockingCollider : targetGateOrBridge.GetComponent<Collider2D>();
            CacheClosedPose();
        }

        private void Awake()
        {
            if (targetGateOrBridge == null) targetGateOrBridge = transform;
            if (gateBlockingCollider == null) gateBlockingCollider = targetGateOrBridge.GetComponent<Collider2D>();
            CacheClosedPose();
        }

        private void CacheClosedPose()
        {
            if (_initialized || targetGateOrBridge == null) return;
            _closedLocalPos = targetGateOrBridge.localPosition;
            _closedLocalRot = targetGateOrBridge.localRotation;
            _initialized = true;
        }

        private void Update()
        {
            if (targetGateOrBridge == null) return;

            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_progress, target)) return;

            _progress = Mathf.MoveTowards(_progress, target, Mathf.Max(0.1f, openSpeed) * Time.deltaTime * 0.45f);
            float eased = Mathf.SmoothStep(0f, 1f, _progress);

            targetGateOrBridge.localPosition = _closedLocalPos + (openOffset * eased);
            if (openEulerAngles != Vector3.zero)
            {
                targetGateOrBridge.localRotation = _closedLocalRot * Quaternion.Euler(openEulerAngles * eased);
            }
        }

        public void OpenGate()
        {
            CacheClosedPose();
            if (_isOpen) return;

            _isOpen = true;
            KickstartRetroAudio2D.PlaySwitchGate(customOpenSound);
            onGateOpened?.Invoke();
        }

        public void ResetGate()
        {
            CacheClosedPose();
            _isOpen = false;
            _progress = 0f;
            if (targetGateOrBridge != null)
            {
                targetGateOrBridge.localPosition = _closedLocalPos;
                targetGateOrBridge.localRotation = _closedLocalRot;
            }
        }
    }
}
