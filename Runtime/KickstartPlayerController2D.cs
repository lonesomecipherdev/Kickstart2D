using UnityEngine;
using UnityEngine.SceneManagement;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Premium, zero-configuration 2D Platformer Character Controller for Kickstart2D.
    /// Features responsive acceleration, coyote time, jump buffering, wall-snag prevention,
    /// variable jump height, automatic SpriteRenderer.flipX facing, and compile-time guarded
    /// dual input support (New Input System + Legacy Input Manager).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Player Controller 2D")]
    public class KickstartPlayerController2D : MonoBehaviour, IKickstartPlayer
    {
        [Header("Locomotion Tuning")]
        [Tooltip("Horizontal movement speed in units per second.")]
        [SerializeField] private float moveSpeed = 8.5f;

        [Tooltip("Target horizontal jump clearance distance in units.")]
        [SerializeField] private float jumpDistance = 5.5f;

        [Tooltip("Vertical impulse velocity applied when jumping.")]
        [SerializeField] private float jumpForce = 14.5f;

        [Header("Dash & Evasion")]
        [Tooltip("Horizontal dash clearance distance in units.")]
        [SerializeField] private float dashDistance = 3.5f;

        [Tooltip("Duration of active dash impulse (seconds).")]
        [SerializeField] private float dashDuration = 0.14f;

        [Tooltip("Cooldown period between successive dashes (seconds).")]
        [SerializeField] private float dashCooldown = 0.5f;

        [Tooltip("Acceleration responsiveness (higher = snappier direction change).")]
        [SerializeField] private float acceleration = 60f;

        [Tooltip("Deceleration when no horizontal input is applied.")]
        [SerializeField] private float deceleration = 50f;

        [Header("Platforming Feel")]
        [Tooltip("Time (seconds) after walking off an edge during which jumping is still registered.")]
        [SerializeField] private float coyoteTime = 0.12f;

        [Tooltip("Time (seconds) before landing during which pressing jump buffers the action.")]
        [SerializeField] private float jumpBufferTime = 0.12f;

        [Tooltip("Multiplier applied to gravity when releasing the jump button early for short hops.")]
        [SerializeField] private float jumpCutMultiplier = 2.5f;

        [Header("Melee Combat")]
        [Tooltip("Snappy duration of the melee attack in seconds.")]
        [SerializeField] private float attackDuration = 0.18f;

        [Tooltip("Cooldown period between successive attacks.")]
        [SerializeField] private float attackCooldown = 0.25f;

        [Tooltip("Damage dealt to enemies per melee slash.")]
        [SerializeField] private int attackDamage = 1;

        [Tooltip("Horizontal knockback force applied to enemies.")]
        [SerializeField] private float attackKnockback = 8.5f;

        [Tooltip("Offset relative to player center where attack hitbox checks for targets.")]
        [SerializeField] private Vector2 attackOffset = new Vector2(0.9f, 0f);

        [Tooltip("Size of attack hitbox.")]
        [SerializeField] private Vector2 attackBoxSize = new Vector2(1.4f, 1.1f);

        [Tooltip("Layers checked for damageable entities.")]
        [SerializeField] private LayerMask enemyLayers = ~0;

        [Tooltip("Optional visual slash arc GameObject (e.g. child crescent sprite).")]
        [SerializeField] private GameObject slashVisualObject;

        [Tooltip("Optional slash sprite if visual object is auto-generated.")]
        [SerializeField] private Sprite slashSprite;

        [Tooltip("Optional procedural sword child transform (sheathed on back until attacking).")]
        [SerializeField] private Transform proceduralSwordTransform;

        [Header("Custom Visuals Protection")]
        [Tooltip("When enabled, procedural animators will not overwrite your custom SpriteRenderer sprite.")]
        [SerializeField] private bool lockCustomSprite = false;

        [Tooltip("Optional custom sprite override preserved across Edit Mode and Play Mode.")]
        [SerializeField] private Sprite customSpriteOverride;

        [Tooltip("When enabled, your custom AnimatorController runs freely while the procedural back-sword stays hidden.")]
        [SerializeField] private bool useCustomAnimator = false;

        [Tooltip("Effective attack clip duration (clip.length / attackStateSpeed) used for responsive cooldown timing when a custom Animator is assigned.")]
        [SerializeField] private float customAttackEffectiveDuration = 0f;

        [Header("Ground Detection")]
        [Tooltip("LayerMask specifying what geometry is considered solid ground.")]
        [SerializeField] private LayerMask groundLayers = ~0;

        [Tooltip("Small skin thickness beneath feet to test for ground contacts.")]
        [SerializeField] private float groundCheckDistance = 0.08f;

        [Header("Health & Damage")]
        [Tooltip("Maximum player hit points before respawning.")]
        [SerializeField] private int maxHealth = 3;

        [Tooltip("Invulnerability time after taking a hit (seconds).")]
        [SerializeField] private float invulnerabilityDuration = 0.8f;

        [Tooltip("Horizontal knockback force applied away from damage source.")]
        [SerializeField] private float damageKnockback = 6.5f;

#pragma warning disable 0414
        [Header("Action Linker Bindings (Legacy Fallback)")]
        [Tooltip("Input axis name queried for horizontal movement.")]
        [SerializeField] private string horizontalAxis = "Horizontal";

        [Tooltip("Input button name queried for jumping.")]
        [SerializeField] private string jumpButton = "Jump";
#pragma warning restore 0414

#if ENABLE_INPUT_SYSTEM
        [Header("Optional Input System Actions (Rebindable / Gamepad)")]
        [SerializeField] private UnityEngine.InputSystem.InputActionReference moveAction;
        [SerializeField] private UnityEngine.InputSystem.InputActionReference jumpAction;
        [SerializeField] private UnityEngine.InputSystem.InputActionReference dashAction;
        [SerializeField] private UnityEngine.InputSystem.InputActionReference attackAction;
#endif

        // References
        private Rigidbody2D _rb;
        private Collider2D _collider;
        private SpriteRenderer _spriteRenderer;
        private Animator _animator;
        private KickstartCharacterAnimatorDriver _animDriver;
        private SpriteRenderer _swordRenderer;
        private float _prevSwordFacing = 1f;

        // State
        private float _horizontalInput;
        private bool _jumpHeld;
        private bool _isGrounded;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _attackTimer;
        private float _attackCooldownTimer;
        private float _facingDirection = 1f;
        private float _dropThroughTimer;
        private int _currentHealth = 3;
        private float _invulnerableTimer;
        private bool _isKnockedBack;
        private float _knockbackTimer;
        private Vector3 _initialSpawnPoint;
        private Vector3 _activeRespawnPoint;
        private bool _hasRespawnPoint;

        // Animator Parameter Cache (zero per-frame allocations & zero missing-parameter warnings)
        private RuntimeAnimatorController _cachedAnimController;
        private bool _hasParamIsMoving;
        private bool _hasParamSpeed;
        private bool _hasParamIsGrounded;
        private bool _hasParamVerticalVelocity;
        private bool _hasParamJump;
        private bool _hasParamAttack;

        // Health Events
        public System.Action<int, int> OnHealthChanged;

        // IKickstartPlayer Contract
        public float MoveSpeed => moveSpeed;
        public float JumpForce => jumpForce;
        public float JumpDistance => jumpDistance;
        public float DashDistance => dashDistance;
        public bool IsGrounded => _isGrounded;
        public int CurrentHealth => _currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsInvulnerable => _invulnerableTimer > 0f;
        public Vector3 ActiveRespawnPoint => _hasRespawnPoint ? _activeRespawnPoint : _initialSpawnPoint;

        public void SetRespawnPoint(Vector3 respawnPosition)
        {
            _activeRespawnPoint = respawnPosition;
            _hasRespawnPoint = true;
        }

        public bool LockCustomSprite
        {
            get => lockCustomSprite;
            set => lockCustomSprite = value;
        }

        public void SetProceduralSword(Transform swordTransform)
        {
            proceduralSwordTransform = swordTransform;
            _swordRenderer = swordTransform != null ? swordTransform.GetComponent<SpriteRenderer>() : null;
            UpdateProceduralSwordPose(true);
        }

        public void SetCustomSprite(Sprite customSprite)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_animator == null) _animator = GetComponent<Animator>();

            useCustomAnimator = false;
            customSpriteOverride = customSprite;
            lockCustomSprite = customSprite != null;

            if (_spriteRenderer != null && customSprite != null)
            {
                _spriteRenderer.sprite = customSprite;
            }

            if (lockCustomSprite && _animator != null && IsProceduralHeroController(_animator.runtimeAnimatorController))
            {
                _animator.enabled = false;
            }

            HideOrShowProceduralSword(!lockCustomSprite);
        }

        public void SetCustomAnimator(RuntimeAnimatorController customController, Sprite initialIdleSprite = null, float effectiveAttackDuration = 0f)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_animator == null) _animator = GetComponent<Animator>();

            useCustomAnimator = customController != null;
            lockCustomSprite = false;
            customSpriteOverride = initialIdleSprite;

#if UNITY_EDITOR
            if (effectiveAttackDuration <= 0f && customController is UnityEditor.Animations.AnimatorController editorAc &&
                editorAc.layers != null && editorAc.layers.Length > 0 && editorAc.layers[0].stateMachine != null)
            {
                var states = editorAc.layers[0].stateMachine.states;
                for (int i = 0; i < states.Length; i++)
                {
                    var st = states[i].state;
                    if (st != null && st.name == "Attack" && st.motion is AnimationClip clip)
                    {
                        float spd = Mathf.Clamp(Mathf.Abs(st.speed), 0.25f, 4.0f);
                        effectiveAttackDuration = clip.length / spd;
                        break;
                    }
                }
            }
#endif
            customAttackEffectiveDuration = Mathf.Max(0f, effectiveAttackDuration);

            if (_spriteRenderer != null && initialIdleSprite != null)
            {
                _spriteRenderer.sprite = initialIdleSprite;
            }

            if (_animator != null && customController != null)
            {
                _animator.runtimeAnimatorController = customController;
                _animator.enabled = true;
                EnsureAnimatorParameterCache();
            }

            HideOrShowProceduralSword(!useCustomAnimator);
        }

        private void HideOrShowProceduralSword(bool visible)
        {
            if (proceduralSwordTransform == null)
            {
                Transform found = transform.Find("Sword_TorsoPivot/Sword_Procedural") ?? transform.Find("Sword_Procedural");
                if (found != null) proceduralSwordTransform = found;
            }
            if (proceduralSwordTransform != null)
            {
                proceduralSwordTransform.gameObject.SetActive(visible);
            }
        }

        private static bool IsProceduralHeroController(RuntimeAnimatorController controller)
        {
            return controller == null || controller.name.IndexOf("Hero_Ranger", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void SetSlashSprite(Sprite sprite)
        {
            slashSprite = sprite;
        }

        public void SetKinematics(float speed, float force, float distance)
        {
            moveSpeed = speed;
            jumpForce = force;
            jumpDistance = distance;
        }

        public static float CalculateJumpForceFromDistance(float targetDistance, float speed, float gravityScale)
        {
            float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.1f, gravityScale);
            float s = Mathf.Max(0.1f, speed);
            float hangtime = targetDistance / s;
            float tApex = hangtime * 0.5f;
            return g * tApex;
        }

        public static float CalculateJumpDistanceFromForce(float force, float speed, float gravityScale)
        {
            float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.1f, gravityScale);
            float s = Mathf.Max(0.1f, speed);
            float tApex = force / g;
            float hangtime = tApex * 2f;
            return s * hangtime;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            _animator = GetComponent<Animator>();
            _animDriver = GetComponent<KickstartCharacterAnimatorDriver>();
            if (useCustomAnimator)
            {
                if (_animator != null) _animator.enabled = true;
                HideOrShowProceduralSword(false);
            }
            else if (lockCustomSprite && customSpriteOverride != null)
            {
                if (_spriteRenderer != null) _spriteRenderer.sprite = customSpriteOverride;
                if (_animator != null && IsProceduralHeroController(_animator.runtimeAnimatorController))
                {
                    _animator.enabled = false;
                }
                HideOrShowProceduralSword(false);
            }
            _currentHealth = maxHealth;
            _initialSpawnPoint = transform.position;
            _activeRespawnPoint = transform.position;
            _hasRespawnPoint = true;
            ConfigurePhysicsDefaults();
            UpdateProceduralSwordPose(true);
        }

        private void OnEnable()
        {
            if (_currentHealth <= 0) _currentHealth = maxHealth;
#if ENABLE_INPUT_SYSTEM
            moveAction?.action?.Enable();
            jumpAction?.action?.Enable();
            dashAction?.action?.Enable();
            attackAction?.action?.Enable();
#endif
        }

        private void Start()
        {
            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
        }

        public void ConfigurePhysicsDefaults()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_rb != null)
            {
                _rb.bodyType = RigidbodyType2D.Dynamic;
                _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                _rb.freezeRotation = true;
                if (_rb.gravityScale < 1f) _rb.gravityScale = 3.5f;
            }

            int playerLayer = gameObject.layer;
            if (groundLayers == ~0 && playerLayer != 0)
            {
                groundLayers = ~(1 << playerLayer);
            }
        }

        private void Update()
        {
            float moveX = 0f;
            bool jumpPressed = false;
            bool jumpHeld = false;
            bool dashPressed = false;
            bool dropDownPressed = false;
            bool attackPressed = false;
            bool restartPressed = false;

#if ENABLE_INPUT_SYSTEM
            if (moveAction != null && moveAction.action != null)
            {
                if (string.Equals(moveAction.action.expectedControlType, "Axis", System.StringComparison.OrdinalIgnoreCase))
                {
                    moveX = Mathf.Clamp(moveAction.action.ReadValue<float>(), -1f, 1f);
                }
                else
                {
                    moveX = Mathf.Clamp(moveAction.action.ReadValue<Vector2>().x, -1f, 1f);
                }
            }
            if (jumpAction != null && jumpAction.action != null)
            {
                if (jumpAction.action.WasPressedThisFrame()) jumpPressed = true;
                if (jumpAction.action.IsPressed()) jumpHeld = true;
            }
            if (dashAction != null && dashAction.action != null && dashAction.action.WasPressedThisFrame())
            {
                dashPressed = true;
            }
            if (attackAction != null && attackAction.action != null && attackAction.action.WasPressedThisFrame())
            {
                attackPressed = true;
            }

            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                float kbMove = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kbMove -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kbMove += 1f;
                if (Mathf.Abs(kbMove) > Mathf.Abs(moveX)) moveX = kbMove;

                if (kb.spaceKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) jumpPressed = true;
                if (kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed) jumpHeld = true;
                if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) dashPressed = true;
                if ((kb.sKey.isPressed || kb.downArrowKey.isPressed) && jumpPressed) dropDownPressed = true;
                if (kb.jKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame) attackPressed = true;
                restartPressed = kb.rKey.wasPressedThisFrame;
            }
            var gamepad = UnityEngine.InputSystem.Gamepad.current;
            if (gamepad != null)
            {
                float padX = gamepad.leftStick.x.ReadValue();
                if (Mathf.Abs(padX) < 0.2f) padX = gamepad.dpad.x.ReadValue();
                if (Mathf.Abs(padX) > Mathf.Abs(moveX)) moveX = Mathf.Clamp(padX, -1f, 1f);

                if (gamepad.buttonSouth.wasPressedThisFrame) jumpPressed = true;
                if (gamepad.buttonSouth.isPressed) jumpHeld = true;
                if (gamepad.buttonEast.wasPressedThisFrame || gamepad.rightShoulder.wasPressedThisFrame) dashPressed = true;
                if (gamepad.buttonWest.wasPressedThisFrame) attackPressed = true;
                if (gamepad.leftStick.y.ReadValue() < -0.5f && jumpPressed) dropDownPressed = true;
            }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                attackPressed = true;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                moveX = Input.GetAxisRaw(horizontalAxis);
                jumpPressed = Input.GetButtonDown(jumpButton) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
                jumpHeld = Input.GetButton(jumpButton) || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
                dashPressed = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
                dropDownPressed = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) && (Input.GetButtonDown(jumpButton) || Input.GetKeyDown(KeyCode.Space));
                attackPressed = Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Z) || Input.GetMouseButtonDown(0);
                restartPressed = Input.GetKeyDown(KeyCode.R);
            }
            catch
            {
                moveX = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) -
                        (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                jumpPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
                jumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
                dashPressed = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
                dropDownPressed = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) && Input.GetKeyDown(KeyCode.Space);
                attackPressed = Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Z) || Input.GetMouseButtonDown(0);
                restartPressed = Input.GetKeyDown(KeyCode.R);
            }
#endif

            if (restartPressed)
            {
                RestartLevel();
                return;
            }

            _horizontalInput = moveX;
            _jumpHeld = jumpHeld;

            // Invulnerability and knockback timers
            if (_invulnerableTimer > 0f) _invulnerableTimer -= Time.deltaTime;
            if (_knockbackTimer > 0f)
            {
                _knockbackTimer -= Time.deltaTime;
                if (_knockbackTimer <= 0f) _isKnockedBack = false;
            }

            // Sprite blink when invulnerable
            if (_spriteRenderer != null)
            {
                if (_invulnerableTimer > 0f)
                {
                    float blink = (Mathf.PingPong(Time.time * 14f, 1f) > 0.5f) ? 0.35f : 1f;
                    Color col = _spriteRenderer.color;
                    col.a = blink;
                    _spriteRenderer.color = col;
                }
                else if (_spriteRenderer.color.a < 0.99f)
                {
                    Color col = _spriteRenderer.color;
                    col.a = 1f;
                    _spriteRenderer.color = col;
                }
            }

            // Combat timers and attack trigger
            if (_attackCooldownTimer > 0f) _attackCooldownTimer -= Time.deltaTime;
            if (_attackTimer > 0f)
            {
                _attackTimer -= Time.deltaTime;
                if (_attackTimer <= 0f && slashVisualObject != null)
                {
                    slashVisualObject.SetActive(false);
                }
            }

            if (attackPressed && _attackCooldownTimer <= 0f)
            {
                ExecuteAttack();
            }

            // One-way platform drop through
            if (dropDownPressed)
            {
                _dropThroughTimer = 0.25f;
            }
            if (_dropThroughTimer > 0f)
            {
                _dropThroughTimer -= Time.deltaTime;
            }

            // Dash Trigger
            if (dashPressed && _dashCooldownTimer <= 0f && dashDistance > 0f)
            {
                _dashTimer = dashDuration;
                _dashCooldownTimer = dashCooldown;
            }

            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= Time.deltaTime;
            if (_dashTimer > 0f) _dashTimer -= Time.deltaTime;

            // Facing Direction & Crisp Sprite Flip
            if (_horizontalInput > 0.05f)
            {
                _facingDirection = 1f;
                if (_spriteRenderer != null) _spriteRenderer.flipX = false;
            }
            else if (_horizontalInput < -0.05f)
            {
                _facingDirection = -1f;
                if (_spriteRenderer != null) _spriteRenderer.flipX = true;
            }

            // Ground test
            CheckGround();

            // Coyote Time countdown
            if (_isGrounded)
            {
                _coyoteTimer = coyoteTime;
            }
            else
            {
                _coyoteTimer -= Time.deltaTime;
            }

            // Jump Buffer countdown
            if (jumpPressed && !dropDownPressed)
            {
                _jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                _jumpBufferTimer -= Time.deltaTime;
            }

            // Execute jump if buffered and coyote timer is active
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f)
            {
                ExecuteJump();
            }

            // Sync Animator parameters if present and enabled (respecting user-assigned custom AnimatorControllers)
            if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureAnimatorParameterCache();
                if (_hasParamIsMoving) _animator.SetBool("IsMoving", Mathf.Abs(_horizontalInput) > 0.05f);
                if (_hasParamSpeed) _animator.SetFloat("Speed", Mathf.Abs(_horizontalInput) * moveSpeed);
                if (_hasParamIsGrounded) _animator.SetBool("IsGrounded", _isGrounded);
                if (_hasParamVerticalVelocity) _animator.SetFloat("VerticalVelocity", GetVelocity().y);
            }

            UpdateProceduralSwordPose(false);
        }

        private void EnsureAnimatorParameterCache()
        {
            if (_animator == null) return;
            var ctrl = _animator.runtimeAnimatorController;
            if (ctrl == _cachedAnimController) return;
            _cachedAnimController = ctrl;
            _hasParamIsMoving = false;
            _hasParamSpeed = false;
            _hasParamIsGrounded = false;
            _hasParamVerticalVelocity = false;
            _hasParamJump = false;
            _hasParamAttack = false;
            if (ctrl == null) return;

            foreach (var p in _animator.parameters)
            {
                switch (p.name)
                {
                    case "IsMoving": _hasParamIsMoving = true; break;
                    case "Speed": _hasParamSpeed = true; break;
                    case "IsGrounded": _hasParamIsGrounded = true; break;
                    case "VerticalVelocity": _hasParamVerticalVelocity = true; break;
                    case "Jump": _hasParamJump = true; break;
                    case "Attack": _hasParamAttack = true; break;
                }
            }
        }

        private void UpdateProceduralSwordPose(bool instant)
        {
            if (proceduralSwordTransform == null)
            {
                Transform found = transform.Find("Sword_TorsoPivot/Sword_Procedural") ?? transform.Find("Sword_Procedural");
                if (found != null) proceduralSwordTransform = found;
            }
            if (proceduralSwordTransform == null) return;

            bool hasCustomVisuals = useCustomAnimator || lockCustomSprite || customSpriteOverride != null ||
                                    (_animator != null && _animator.runtimeAnimatorController != null && !IsProceduralHeroController(_animator.runtimeAnimatorController));
            if (hasCustomVisuals) return;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_swordRenderer == null) _swordRenderer = proceduralSwordTransform.GetComponent<SpriteRenderer>();

            int playerSortOrder = _spriteRenderer != null ? _spriteRenderer.sortingOrder : 10;
            if (_swordRenderer != null && _spriteRenderer != null)
            {
                _swordRenderer.sortingLayerID = _spriteRenderer.sortingLayerID;
            }

            bool dirChanged = !Mathf.Approximately(_facingDirection, _prevSwordFacing);
            _prevSwordFacing = _facingDirection;

            if (_attackTimer > 0f)
            {
                if (_swordRenderer != null)
                {
                    _swordRenderer.sortingOrder = playerSortOrder + 1;
                    _swordRenderer.flipX = _facingDirection < 0f;
                }
                proceduralSwordTransform.localPosition = new Vector3(0.45f * _facingDirection, -0.05f, 0f);
                proceduralSwordTransform.localEulerAngles = Vector3.zero;
            }
            else
            {
                if (_swordRenderer != null)
                {
                    _swordRenderer.sortingOrder = playerSortOrder - 1;
                    _swordRenderer.flipX = _facingDirection > 0f;
                }

                Vector3 targetPos = new Vector3(-0.18f * _facingDirection, 0.08f, 0f);
                Quaternion targetRot = Quaternion.Euler(0f, 0f, _facingDirection > 0f ? 132f : -132f);

                if (instant || dirChanged || !Application.isPlaying)
                {
                    proceduralSwordTransform.localPosition = targetPos;
                    proceduralSwordTransform.localRotation = targetRot;
                }
                else
                {
                    float t = Mathf.Clamp01(Time.deltaTime * 20f);
                    proceduralSwordTransform.localPosition = Vector3.Lerp(proceduralSwordTransform.localPosition, targetPos, t);
                    proceduralSwordTransform.localRotation = Quaternion.Slerp(proceduralSwordTransform.localRotation, targetRot, t);
                }
            }
        }

        private void LateUpdate()
        {
            if (lockCustomSprite && customSpriteOverride != null && _spriteRenderer != null)
            {
                if (_animator == null || !_animator.enabled || IsProceduralHeroController(_animator.runtimeAnimatorController))
                {
                    if (_animator != null && _animator.enabled) _animator.enabled = false;
                    if (_spriteRenderer.sprite != customSpriteOverride) _spriteRenderer.sprite = customSpriteOverride;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_dashTimer > 0f)
            {
                float dashSpeed = dashDistance / Mathf.Max(0.01f, dashDuration);
                SetVelocity(new Vector2(_facingDirection * dashSpeed, 0f));
            }
            else
            {
                ApplyHorizontalMovement();
                ApplyJumpCut();
            }
        }

        private void CheckGround()
        {
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_collider == null) return;

            Bounds bounds = _collider.bounds;
            Vector2 boxCenter = new Vector2(bounds.center.x, bounds.min.y - (groundCheckDistance * 0.5f));
            Vector2 boxSize = new Vector2(Mathf.Max(0.08f, bounds.size.x * 0.80f), groundCheckDistance);

            // If dropping through one-way platform, exclude one-way platform layers
            int mask = groundLayers;
            if (_dropThroughTimer > 0f)
            {
                int oneWayLayer = LayerMask.NameToLayer("OneWayPlatform");
                if (oneWayLayer != -1)
                {
                    mask &= ~(1 << oneWayLayer);
                }
            }

            Collider2D hit = Physics2D.OverlapBox(boxCenter, boxSize, 0f, mask);
            _isGrounded = hit != null && hit.gameObject != gameObject;
        }

        private Vector2 GetVelocity()
        {
#if UNITY_6000_0_OR_NEWER
            return _rb.linearVelocity;
#else
            return _rb.velocity;
#endif
        }

        private void SetVelocity(Vector2 vel)
        {
#if UNITY_6000_0_OR_NEWER
            _rb.linearVelocity = vel;
#else
            _rb.velocity = vel;
#endif
        }

        private void ApplyHorizontalMovement()
        {
            if (_isKnockedBack) return;

            Vector2 currentVel = GetVelocity();
            float targetVelocityX = _horizontalInput * moveSpeed;
            float speedDiff = targetVelocityX - currentVel.x;
            float accelRate = (Mathf.Abs(targetVelocityX) > 0.01f) ? acceleration : deceleration;
            float movement = speedDiff * accelRate * Time.fixedDeltaTime;

            SetVelocity(new Vector2(currentVel.x + movement, currentVel.y));
        }

        private void ExecuteJump()
        {
            Vector2 currentVel = GetVelocity();
            SetVelocity(new Vector2(currentVel.x, jumpForce));
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            if (_animDriver != null)
            {
                _animDriver.TriggerJump();
            }
            else if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureAnimatorParameterCache();
                if (_hasParamJump) _animator.SetTrigger("Jump");
            }
            KickstartRetroAudio2D.PlayJump();
        }

        private void ApplyJumpCut()
        {
            Vector2 currentVel = GetVelocity();
            if (currentVel.y > 0f && !_jumpHeld)
            {
                SetVelocity(currentVel + (Vector2.up * (Physics2D.gravity.y * (jumpCutMultiplier - 1f) * Time.fixedDeltaTime)));
            }
        }

        private void ExecuteAttack()
        {
            bool hasCustomAttackDuration = useCustomAnimator && customAttackEffectiveDuration > 0f;
            _attackTimer = hasCustomAttackDuration ? customAttackEffectiveDuration : attackDuration;
            _attackCooldownTimer = hasCustomAttackDuration ? Mathf.Max(0.08f, customAttackEffectiveDuration) : attackCooldown;

            if (_animDriver != null)
            {
                _animDriver.TriggerAttack();
            }
            else if (_animator != null && _animator.enabled && _animator.runtimeAnimatorController != null)
            {
                EnsureAnimatorParameterCache();
                if (_hasParamAttack) _animator.SetTrigger("Attack");
            }

            KickstartRetroAudio2D.PlaySlash();

            Vector2 originCenter = (_collider != null) ? (Vector2)_collider.bounds.center : ((Vector2)transform.position + Vector2.up * 0.65f);
            Vector3 vfxPos = (Vector3)(originCenter + new Vector2(_facingDirection * attackOffset.x * 0.85f, attackOffset.y));
            string sortLayer = _spriteRenderer != null ? _spriteRenderer.sortingLayerName : "Gameplay";
            int sortOrder = _spriteRenderer != null ? _spriteRenderer.sortingOrder + 1 : 12;

            KickstartSlashVFX2D.Spawn(vfxPos, _facingDirection, slashSprite, sortOrder, sortLayer);

            // Hit detection (hits patrol enemies & crystal/pressure switches)
            Vector2 boxCenter = originCenter + new Vector2(_facingDirection * attackOffset.x, attackOffset.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, attackBoxSize, 0f, enemyLayers);

            foreach (var hit in hits)
            {
                if (hit == null || hit.gameObject == gameObject) continue;

                var enemy = hit.GetComponent<KickstartPatrolEnemy2D>() ?? hit.GetComponentInParent<KickstartPatrolEnemy2D>();
                if (enemy != null)
                {
                    enemy.TakeDamage(attackDamage, _facingDirection * attackKnockback);
                    KickstartSlashVFX2D.SpawnHitSparks(hit.bounds.center, _facingDirection, 5, sortLayer, sortOrder + 1);
                    continue;
                }

                var pressSwitch = hit.GetComponent<KickstartPressureSwitch2D>() ?? hit.GetComponentInParent<KickstartPressureSwitch2D>();
                if (pressSwitch != null && !pressSwitch.IsActivated)
                {
                    pressSwitch.Activate();
                }
            }
        }

        /// <summary>
        /// Deals damage to the player, triggering invulnerability frames, horizontal knockback, and respawn if defeated.
        /// </summary>
        public void TakeDamage(int damage, Vector3 attackerPos)
        {
            if (_invulnerableTimer > 0f || _currentHealth <= 0) return;

            _currentHealth = Mathf.Max(0, _currentHealth - damage);
            _invulnerableTimer = invulnerabilityDuration;

            float knockDir = Mathf.Sign(transform.position.x - attackerPos.x);
            if (Mathf.Abs(transform.position.x - attackerPos.x) < 0.05f)
            {
                knockDir = -_facingDirection;
            }

            if (_rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                _rb.linearVelocity = new Vector2(knockDir * damageKnockback, 3.8f);
#else
                _rb.velocity = new Vector2(knockDir * damageKnockback, 3.8f);
#endif
                _isKnockedBack = true;
                _knockbackTimer = 0.22f;
            }

            if (_currentHealth <= 0)
            {
                OnHealthChanged?.Invoke(_currentHealth, maxHealth);
                RespawnAtCheckpoint();
            }
            else
            {
                OnHealthChanged?.Invoke(_currentHealth, maxHealth);
                KickstartRetroAudio2D.PlayHurtRespawn();
            }
        }

        /// <summary>
        /// Teleports the player cleanly back to activeRespawnPoint, zeroes velocity, and restores full health
        /// without resetting activeRespawnPoint back to initial spawn.
        /// </summary>
        public void RespawnAtCheckpoint()
        {
            _currentHealth = maxHealth;
            _invulnerableTimer = invulnerabilityDuration * 1.5f;
            _isKnockedBack = false;
            _knockbackTimer = 0f;
            _dashTimer = 0f;
            _dropThroughTimer = 0f;

            Vector3 targetPos = _hasRespawnPoint ? _activeRespawnPoint : _initialSpawnPoint;
            transform.position = targetPos;

            if (_rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                _rb.linearVelocity = Vector2.zero;
#else
                _rb.velocity = Vector2.zero;
#endif
                _rb.angularVelocity = 0f;
            }

            OnHealthChanged?.Invoke(_currentHealth, maxHealth);
            KickstartRetroAudio2D.PlayHurtRespawn();
        }

        public void DieAndRespawn()
        {
            RespawnAtCheckpoint();
        }

        /// <summary>
        /// Full level restart triggered by [R]: reloads the scene if in Build Settings or resets spawn, checkpoints, and switch gates.
        /// </summary>
        public void RestartLevel()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
                return;
            }

            _activeRespawnPoint = _initialSpawnPoint;
            _hasRespawnPoint = true;

#if UNITY_6000_0_OR_NEWER
            foreach (var cp in Object.FindObjectsByType<KickstartCheckpoint2D>(FindObjectsInactive.Include))
                if (cp != null) cp.ResetCheckpoint();
            foreach (var sw in Object.FindObjectsByType<KickstartPressureSwitch2D>(FindObjectsInactive.Include))
                if (sw != null) sw.ResetSwitch();
            var respawner = Object.FindAnyObjectByType<KickstartRespawnZone2D>();
#else
            foreach (var cp in Object.FindObjectsOfType<KickstartCheckpoint2D>())
                if (cp != null) cp.ResetCheckpoint();
            foreach (var sw in Object.FindObjectsOfType<KickstartPressureSwitch2D>())
                if (sw != null) sw.ResetSwitch();
            var respawner = Object.FindObjectOfType<KickstartRespawnZone2D>();
#endif
            if (respawner != null)
            {
                respawner.respawnPoint = _initialSpawnPoint;
            }

            RespawnAtCheckpoint();
        }

        private void OnDrawGizmosSelected()
        {
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_collider == null) return;

            Bounds bounds = _collider.bounds;
            Vector2 boxCenter = new Vector2(bounds.center.x, bounds.min.y - (groundCheckDistance * 0.5f));
            Vector2 boxSize = new Vector2(Mathf.Max(0.08f, bounds.size.x * 0.80f), groundCheckDistance);

            Gizmos.color = _isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireCube(boxCenter, boxSize);

            // Attack Hitbox Gizmo
            Gizmos.color = new Color(0.56f, 0.68f, 0.58f, 0.85f); // Sage mint
            Vector2 attackCenter = (Vector2)bounds.center + new Vector2(_facingDirection * attackOffset.x, attackOffset.y);
            Gizmos.DrawWireCube(attackCenter, attackBoxSize);
        }
    }
}
