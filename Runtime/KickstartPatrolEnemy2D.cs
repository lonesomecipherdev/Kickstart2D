using System.Collections;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Autonomous 2D Patrol Enemy for Kickstart2D.
    /// Features clean edge/ledge detection via downward raycasting, directional turning,
    /// hit-reaction white flash, horizontal knockback physics, and clean 2-hit destruction.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Patrol Enemy 2D")]
    public class KickstartPatrolEnemy2D : MonoBehaviour
    {
        [Header("Patrol Locomotion")]
        [Tooltip("Horizontal movement speed in units per second.")]
        [SerializeField] private float moveSpeed = 2.2f;

        [Tooltip("Initial movement direction (1 = right, -1 = left).")]
        [SerializeField] private float initialDirection = 1f;

        [Tooltip("Layers considered solid ground or platforms for ledge checking.")]
        [SerializeField] private LayerMask groundLayers = ~0;

        [Tooltip("Distance downwards to test for ledges/cliffs.")]
        [SerializeField] private float ledgeCheckDistance = 1.0f;

        [Tooltip("Horizontal forward offset for the ledge-check raycast.")]
        [SerializeField] private float ledgeForwardOffset = 0.5f;

        [Tooltip("Distance forward to check for solid obstacles or walls.")]
        [SerializeField] private float wallCheckDistance = 0.4f;

        [Header("Patrol Constraints")]
        [Tooltip("If true, patrol motion is bounded between minX and maxX in addition to ledge detection.")]
        public bool limitPatrolRange = false;
        public float minX = -9999f;
        public float maxX = 9999f;

        public void SetPatrolBounds(float min, float max)
        {
            limitPatrolRange = true;
            minX = min;
            maxX = max;
        }

        [Header("Combat & Hit Reactions")]
        [Tooltip("Maximum health hits required to destroy.")]
        [SerializeField] private int maxHealth = 2;

        [Tooltip("Duration of white flash on taking damage (seconds).")]
        [SerializeField] private float flashDuration = 0.12f;

        [Tooltip("Flash color applied when struck.")]
        [SerializeField] private Color hitFlashColor = Color.white;

        [Header("Custom Visuals Protection")]
        [Tooltip("When enabled, your custom SpriteRenderer sprite is preserved cleanly without procedural replacement.")]
        [SerializeField] private bool lockCustomSprite = false;

        [Tooltip("Optional custom sprite override preserved at runtime.")]
        [SerializeField] private Sprite customSpriteOverride;

        [Tooltip("When enabled, your custom AnimatorController runs freely instead of locking a static custom sprite.")]
        [SerializeField] private bool useCustomAnimator = false;

        public bool LockCustomSprite => lockCustomSprite;

        public void SetCustomSprite(Sprite customSprite)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            useCustomAnimator = false;
            customSpriteOverride = customSprite;
            lockCustomSprite = customSprite != null;
            if (_spriteRenderer != null && customSprite != null)
            {
                _spriteRenderer.sprite = customSprite;
            }
        }

        public void SetCustomAnimator(RuntimeAnimatorController customController, Sprite initialIdleSprite = null)
        {
            if (_spriteRenderer == null) _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            var anim = GetComponent<Animator>();
            useCustomAnimator = customController != null;
            lockCustomSprite = false;
            customSpriteOverride = initialIdleSprite;
            if (_spriteRenderer != null && initialIdleSprite != null)
            {
                _spriteRenderer.sprite = initialIdleSprite;
            }
            if (anim != null && customController != null)
            {
                anim.runtimeAnimatorController = customController;
                anim.enabled = true;
            }
        }

        public void TriggerAttackAnimation()
        {
            if (_animDriver == null) _animDriver = GetComponent<KickstartCharacterAnimatorDriver>();
            if (_animDriver != null) _animDriver.TriggerAttack();
        }

        // Components & State
        private Rigidbody2D _rb;
        private Collider2D _collider;
        private SpriteRenderer _spriteRenderer;
        private KickstartCharacterAnimatorDriver _animDriver;
        private Color _originalSpriteColor = Color.white;
        private int _currentHealth;
        private float _facingDirection = 1f;
        private bool _isKnockedBack = false;
        private float _knockbackTimer = 0f;
        private Coroutine _flashRoutine;

        public int CurrentHealth => _currentHealth;
        public float FacingDirection => _facingDirection;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            _animDriver = GetComponent<KickstartCharacterAnimatorDriver>();

            if (_spriteRenderer != null)
            {
                if (!useCustomAnimator && lockCustomSprite && customSpriteOverride != null)
                {
                    _spriteRenderer.sprite = customSpriteOverride;
                }
                _originalSpriteColor = _spriteRenderer.color;
            }

            _currentHealth = maxHealth;
            _facingDirection = (initialDirection < 0f) ? -1f : 1f;

            ConfigurePhysicsDefaults();
        }

        private void ConfigurePhysicsDefaults()
        {
            if (_rb != null)
            {
                _rb.bodyType = RigidbodyType2D.Dynamic;
                _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                _rb.freezeRotation = true;
                if (_rb.gravityScale < 1f) _rb.gravityScale = 3.5f;
            }

            int enemyLayer = gameObject.layer;
            if (groundLayers == ~0 && enemyLayer != 0)
            {
                groundLayers = ~(1 << enemyLayer);
            }
        }

        private void Update()
        {
            if (_knockbackTimer > 0f)
            {
                _knockbackTimer -= Time.deltaTime;
                if (_knockbackTimer <= 0f)
                {
                    _isKnockedBack = false;
                }
            }
        }

        private void FixedUpdate()
        {
            if (_isKnockedBack) return;

            PatrolStep();
        }

        private void LateUpdate()
        {
            if (!useCustomAnimator && lockCustomSprite && customSpriteOverride != null && _spriteRenderer != null)
            {
                if (_spriteRenderer.sprite != customSpriteOverride)
                {
                    _spriteRenderer.sprite = customSpriteOverride;
                }
            }
        }

        private void PatrolStep()
        {
            if (_collider == null || _rb == null) return;

            Bounds bounds = _collider.bounds;

            // 1. Check for range constraints if enabled
            if (limitPatrolRange)
            {
                if (_facingDirection > 0f && transform.position.x >= maxX)
                {
                    TurnAround();
                    return;
                }
                else if (_facingDirection < 0f && transform.position.x <= minX)
                {
                    TurnAround();
                    return;
                }
            }

            // 2. Check for wall directly ahead
            Vector2 forwardOrigin = new Vector2(bounds.center.x, bounds.center.y);
            RaycastHit2D wallHit = Physics2D.Raycast(forwardOrigin, Vector2.right * _facingDirection, wallCheckDistance, groundLayers);
            if (wallHit.collider != null && wallHit.collider != _collider && !wallHit.collider.isTrigger)
            {
                TurnAround();
                return;
            }

            // 3. Check for ground/ledge ahead
            Vector2 ledgeOrigin = new Vector2(bounds.center.x + (_facingDirection * ledgeForwardOffset), bounds.min.y + 0.1f);
            RaycastHit2D groundHit = Physics2D.Raycast(ledgeOrigin, Vector2.down, ledgeCheckDistance, groundLayers);
            if (groundHit.collider == null || groundHit.collider.isTrigger)
            {
                TurnAround();
                return;
            }

            // 3. Apply horizontal patrol velocity
            Vector2 vel = GetVelocity();
            SetVelocity(new Vector2(_facingDirection * moveSpeed, vel.y));
        }

        public void TurnAround()
        {
            _facingDirection = -_facingDirection;
            if (_spriteRenderer != null)
            {
                _spriteRenderer.flipX = _facingDirection < 0f;
            }
            Vector2 vel = GetVelocity();
            SetVelocity(new Vector2(_facingDirection * moveSpeed, vel.y));
        }

        /// <summary>
        /// Applies damage, triggers hit flash, and applies horizontal knockback physics.
        /// </summary>
        public void TakeDamage(int damage, float knockbackX)
        {
            _currentHealth -= damage;
            KickstartRetroAudio2D.PlayEnemyHit();

            // Trigger hit flash
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(HitFlashRoutine());

            // Apply horizontal knockback impulse
            _isKnockedBack = true;
            _knockbackTimer = 0.22f;
            SetVelocity(new Vector2(knockbackX, 3.2f));

            if (_currentHealth <= 0)
            {
                Die();
            }
        }

        private IEnumerator HitFlashRoutine()
        {
            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = hitFlashColor;
                yield return new WaitForSeconds(flashDuration);
                if (_spriteRenderer != null)
                {
                    _spriteRenderer.color = _originalSpriteColor;
                }
            }
        }

        private void Die()
        {
            // Spawn subtle pixel burst fragments
            SpawnDeathFragments();

            Debug.Log($"<color=#8FAD95><b>[Kickstart2D]</b> Patrol Enemy '{name}' defeated!</color>");
            Destroy(gameObject);
        }

        private void SpawnDeathFragments()
        {
            // Create 4-6 lightweight visual debris pieces
            Vector3 pos = transform.position;
            for (int i = 0; i < 5; i++)
            {
                var fragGo = new GameObject("FX_EnemyFragment");
                fragGo.transform.position = pos + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.1f, 0.3f), 0f);
                var sr = fragGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 10;
                sr.color = new Color(0.18f, 0.24f, 0.20f, 1f); // Dark sentinel fragment

                // Mini square 4x4 sprite
                Texture2D miniTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                miniTex.filterMode = FilterMode.Point;
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                        miniTex.SetPixel(x, y, (x == 0 || y == 0) ? new Color(0.42f, 0.56f, 0.45f) : new Color(0.18f, 0.24f, 0.20f));
                miniTex.Apply();
                sr.sprite = Sprite.Create(miniTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);

                var rb = fragGo.AddComponent<Rigidbody2D>();
                rb.gravityScale = 3f;
                float angle = Random.Range(30f, 150f) * Mathf.Deg2Rad;
                float speed = Random.Range(3.5f, 6.0f);
                Vector2 force = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = force;
#else
                rb.velocity = force;
#endif
                Destroy(fragGo, 0.65f);
            }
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

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // If bumping into another patrol enemy or obstacle, turn around
            if (collision.gameObject.GetComponent<KickstartPatrolEnemy2D>() != null)
            {
                TurnAround();
            }

            TryDamagePlayer(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamagePlayer(collision.collider);
        }

        private void TryDamagePlayer(Collider2D col)
        {
            if (_currentHealth <= 0 || _isKnockedBack) return;
            var player = col.GetComponent<KickstartPlayerController2D>() ?? col.GetComponentInParent<KickstartPlayerController2D>();
            if (player != null)
            {
                player.TakeDamage(1, transform.position);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (_collider == null) _collider = GetComponent<Collider2D>();
            if (_collider == null) return;

            Bounds bounds = _collider.bounds;
            Vector2 ledgeOrigin = new Vector2(bounds.center.x + (_facingDirection * ledgeForwardOffset), bounds.min.y + 0.1f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(ledgeOrigin, ledgeOrigin + (Vector2.down * ledgeCheckDistance));

            Vector2 forwardOrigin = new Vector2(bounds.center.x, bounds.center.y);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(forwardOrigin, forwardOrigin + (Vector2.right * _facingDirection * wallCheckDistance));
        }
    }
}
