using UnityEngine;
using UnityEngine.Events;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Interactive Stone Pressure Switch / Crystal Lever for Kickstart2D.
    /// Depresses with a glowing #8FAD95 sage rune when stepped on or struck with a sword,
    /// triggering linked KickstartSwitchGate2D gates or drawbridges.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Pressure Switch 2D")]
    public class KickstartPressureSwitch2D : MonoBehaviour
    {
        [Header("Gate / Bridge Links")]
        [Tooltip("Target KickstartSwitchGate2D opened when this switch is activated.")]
        [SerializeField] private KickstartSwitchGate2D targetGate;

        [Tooltip("Target KickstartSwitchBridge2D lowered when this switch is activated.")]
        [SerializeField] private KickstartSwitchBridge2D targetBridge;

        [Header("Switch Visuals")]
        [Tooltip("Optional top plate or crystal Transform that depresses upon activation.")]
        [SerializeField] private Transform movablePlate;

        [Tooltip("SpriteRenderer whose rune/tint shifts to active sage glow on press.")]
        [SerializeField] private SpriteRenderer runeRenderer;

        [Tooltip("Color before activation.")]
        [SerializeField] private Color idleColor = new Color(0.95f, 0.65f, 0.20f, 1f);

        [Tooltip("Glowing sage color when activated (#8FAD95).")]
        [SerializeField] private Color activeColor = new Color(0.561f, 0.678f, 0.584f, 1f); // #8FAD95

        [Tooltip("Local depress offset applied to movablePlate when triggered.")]
        [SerializeField] private Vector3 depressOffset = new Vector3(0f, -0.09f, 0f);

        [Tooltip("Optional event dispatched when activated.")]
        public UnityEvent onSwitchActivated;

        private Vector3 _initialPlatePos;
        private bool _hasCachedPlatePos;
        private bool _isActivated;

        public bool IsActivated => _isActivated;

        public void Configure(KickstartSwitchGate2D gate, SpriteRenderer rune = null, Transform plate = null)
        {
            targetGate = gate;
            if (rune != null) runeRenderer = rune;
            if (plate != null) movablePlate = plate;
            CacheInitialPlate();
            ApplyVisuals();
        }

        public void ConfigureBridge(KickstartSwitchBridge2D bridge, SpriteRenderer rune = null, Transform plate = null)
        {
            targetBridge = bridge;
            if (rune != null) runeRenderer = rune;
            if (plate != null) movablePlate = plate;
            CacheInitialPlate();
            ApplyVisuals();
        }

        private void Awake()
        {
            if (runeRenderer == null) runeRenderer = GetComponentInChildren<SpriteRenderer>();
            if (movablePlate == null)
            {
                var plateChild = transform.Find("Switch_Plate");
                if (plateChild != null) movablePlate = plateChild;
            }

            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;

            CacheInitialPlate();
            ApplyVisuals();
        }

        private void CacheInitialPlate()
        {
            if (_hasCachedPlatePos || movablePlate == null) return;
            _initialPlatePos = movablePlate.localPosition;
            _hasCachedPlatePos = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_isActivated) return;

            var player = other.GetComponent<KickstartPlayerController2D>() ?? other.GetComponentInParent<KickstartPlayerController2D>();
            if (player != null || other.CompareTag("Player"))
            {
                Activate();
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (_isActivated) return;

            var player = collision.gameObject.GetComponent<KickstartPlayerController2D>() ?? collision.gameObject.GetComponentInParent<KickstartPlayerController2D>();
            if (player != null || collision.gameObject.CompareTag("Player"))
            {
                Activate();
            }
        }

        public void Activate()
        {
            if (_isActivated) return;
            _isActivated = true;

            CacheInitialPlate();
            ApplyVisuals();

            KickstartSlashVFX2D.SpawnHitSparks(transform.position + Vector3.up * 0.25f, 1f, 5, "Foreground", 12);

            if (targetBridge != null)
            {
                targetBridge.LowerBridge();
            }
            if (targetGate != null)
            {
                targetGate.OpenGate();
            }
            if (targetBridge == null && targetGate == null)
            {
                KickstartRetroAudio2D.PlaySwitchGate();
            }

            onSwitchActivated?.Invoke();
            Debug.Log($"<color=#8FAD95><b>[Kickstart2D]</b> Pressure Switch '{name}' activated!</color>");
        }

        public void ResetSwitch()
        {
            _isActivated = false;
            ApplyVisuals();
            if (targetBridge != null)
            {
                targetBridge.ResetBridge();
            }
            if (targetGate != null)
            {
                targetGate.ResetGate();
            }
        }

        private void ApplyVisuals()
        {
            if (runeRenderer != null)
            {
                runeRenderer.color = _isActivated ? activeColor : idleColor;
            }

            if (movablePlate != null && _hasCachedPlatePos)
            {
                movablePlate.localPosition = _isActivated ? (_initialPlatePos + depressOffset) : _initialPlatePos;
            }
        }
    }
}
