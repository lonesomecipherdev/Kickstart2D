using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Lightweight runtime 2D Animator driver attached automatically by Kickstart2D
    /// when rigging a 4-Action (Idle / Run / Jump / Attack) Sprite Sheet character.
    /// Drives Speed, IsGrounded, Attack, Jump, and SpriteRenderer.flipX with zero allocations.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Kickstart2D/Kickstart Character Animator Driver")]
    public class KickstartCharacterAnimatorDriver : MonoBehaviour
    {
        [Header("Locomotion & Direction")]
        [Tooltip("Automatically flip SpriteRenderer.flipX when moving left/right while keeping localScale.x positive.")]
        [SerializeField] private bool enableFlipX = true;

        [Tooltip("Minimum horizontal speed before switching FlipX or Run state.")]
        [SerializeField] private float moveThreshold = 0.05f;

        [Header("Ground & Combat Sensing")]
        [Tooltip("Layers considered solid ground for standalone / non-controller characters.")]
        [SerializeField] private LayerMask groundLayers = ~0;

        [Tooltip("Probe depth beneath collider bottom to check grounded state.")]
        [SerializeField] private float groundCheckDistance = 0.08f;

        [Tooltip("Listen for J key or Left Mouse Button to fire the Attack trigger when playing as Hero.")]
        [SerializeField] private bool listenPlayerAttackInput = true;

        private Rigidbody2D _rb;
        private SpriteRenderer _spriteRenderer;
        private Animator _animator;
        private Collider2D _collider;
        private KickstartPlayerController2D _playerController;
        private KickstartPatrolEnemy2D _patrolEnemy;

        private RuntimeAnimatorController _cachedCtrl;
        private bool _hasSpeed;
        private bool _hasIsMoving;
        private bool _hasIsGrounded;
        private bool _hasVerticalVelocity;
        private bool _hasAttack;
        private bool _hasJump;
        private int _lastAttackFrame = -1;
        private int _lastJumpFrame = -1;
        private bool _wasGrounded = true;

        public bool ListenPlayerAttackInput
        {
            get => listenPlayerAttackInput;
            set => listenPlayerAttackInput = value;
        }

        public void Configure(bool isPlayerControlled)
        {
            listenPlayerAttackInput = isPlayerControlled;
        }

        private void Awake()
        {
            CacheComponents();
            EnsureParameterCache();
        }

        private void CacheComponents()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_playerController == null) _playerController = GetComponent<KickstartPlayerController2D>();
            if (_patrolEnemy == null) _patrolEnemy = GetComponent<KickstartPatrolEnemy2D>();

            if (groundLayers == ~0 && gameObject.layer != 0)
            {
                groundLayers = ~(1 << gameObject.layer);
            }
        }

        private void EnsureParameterCache()
        {
            if (_animator == null) return;
            RuntimeAnimatorController ctrl = _animator.runtimeAnimatorController;
            if (ctrl == _cachedCtrl) return;

            _cachedCtrl = ctrl;
            _hasSpeed = false;
            _hasIsMoving = false;
            _hasIsGrounded = false;
            _hasVerticalVelocity = false;
            _hasAttack = false;
            _hasJump = false;

            if (ctrl == null) return;

            foreach (AnimatorControllerParameter param in _animator.parameters)
            {
                switch (param.name)
                {
                    case "Speed": _hasSpeed = true; break;
                    case "IsMoving": _hasIsMoving = true; break;
                    case "IsGrounded": _hasIsGrounded = true; break;
                    case "VerticalVelocity": _hasVerticalVelocity = true; break;
                    case "Attack": _hasAttack = true; break;
                    case "Jump": _hasJump = true; break;
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (_animator == null || _rb == null || _spriteRenderer == null)
            {
                CacheComponents();
            }

            Vector2 vel = GetVelocity();
            float vx = vel.x;
            float vy = vel.y;
            float absVx = Mathf.Abs(vx);

            // Clean SpriteRenderer.flipX while preserving positive transform.localScale.x
            if (enableFlipX && _spriteRenderer != null)
            {
                if (vx < -moveThreshold) _spriteRenderer.flipX = true;
                else if (vx > moveThreshold) _spriteRenderer.flipX = false;

                if (transform.localScale.x < 0f)
                {
                    Vector3 s = transform.localScale;
                    transform.localScale = new Vector3(Mathf.Abs(s.x), s.y, s.z);
                }
            }

            bool isGrounded = _playerController != null
                ? _playerController.IsGrounded
                : EvaluateStandaloneGrounded();

            if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureParameterCache();

                if (_hasSpeed) _animator.SetFloat("Speed", absVx);
                if (_hasIsMoving) _animator.SetBool("IsMoving", absVx > moveThreshold);
                if (_hasIsGrounded) _animator.SetBool("IsGrounded", isGrounded);
                if (_hasVerticalVelocity) _animator.SetFloat("VerticalVelocity", vy);

                if (_wasGrounded && !isGrounded && vy > 0.1f)
                {
                    TriggerJump();
                }

                if (listenPlayerAttackInput && WasAttackPressedThisFrame())
                {
                    TriggerAttack();
                }
            }

            _wasGrounded = isGrounded;
        }

        public void TriggerAttack()
        {
            if (_lastAttackFrame == Time.frameCount) return;
            _lastAttackFrame = Time.frameCount;

            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureParameterCache();
                if (_hasAttack) _animator.SetTrigger("Attack");
            }
        }

        public void TriggerJump()
        {
            if (_lastJumpFrame == Time.frameCount) return;
            _lastJumpFrame = Time.frameCount;

            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureParameterCache();
                if (_hasJump) _animator.SetTrigger("Jump");
            }
        }

        private bool EvaluateStandaloneGrounded()
        {
            if (_collider == null) return true;
            Bounds bounds = _collider.bounds;
            Vector2 boxCenter = new Vector2(bounds.center.x, bounds.min.y - (groundCheckDistance * 0.5f));
            Vector2 boxSize = new Vector2(Mathf.Max(0.1f, bounds.size.x * 0.85f), groundCheckDistance);
            Collider2D hit = Physics2D.OverlapBox(boxCenter, boxSize, 0f, groundLayers);
            return hit != null && hit.gameObject != gameObject;
        }

        private Vector2 GetVelocity()
        {
            if (_rb == null) return Vector2.zero;
#if UNITY_6000_0_OR_NEWER
            return _rb.linearVelocity;
#else
            return _rb.velocity;
#endif
        }

        private static bool WasAttackPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            bool pressed = false;
            var kb = Keyboard.current;
            if (kb != null && kb.jKey.wasPressedThisFrame) pressed = true;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) pressed = true;
            return pressed;
#else
            return Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0);
#endif
        }
    }
}
