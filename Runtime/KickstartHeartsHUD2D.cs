using UnityEngine;
using UnityEngine.UI;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Lightweight top-right Hearts HUD controller for Kickstart2D.
    /// Subscribes to KickstartPlayerController2D.OnHealthChanged to display sage-mint hearts (♥ ♥ ♥ / ♡).
    /// Supports both pixel-art UI Images and optional UI Text display.
    /// </summary>
    [AddComponentMenu("Kickstart2D/Kickstart Hearts HUD 2D")]
    public class KickstartHeartsHUD2D : MonoBehaviour
    {
        [Header("Player Link")]
        [Tooltip("Target player controller (auto-discovered if unassigned).")]
        [SerializeField] private KickstartPlayerController2D targetPlayer;

        [Header("Visual Targets")]
        [Tooltip("Optional pixel-art heart Image slots ordered left to right.")]
        [SerializeField] private Image[] heartImages;

        [Tooltip("Sprite shown for filled health hearts.")]
        [SerializeField] private Sprite fullHeartSprite;

        [Tooltip("Sprite shown for lost/empty health hearts.")]
        [SerializeField] private Sprite emptyHeartSprite;

        [Tooltip("Optional fallback Text label rendering '♥ ♥ ♥ / ♡' if heartImages is unused.")]
        [SerializeField] private Text heartsText;

        [SerializeField] private Color fullHeartTint = new Color(0.561f, 0.678f, 0.584f, 1f);  // #8FAD95 sage-mint
        [SerializeField] private Color emptyHeartTint = new Color(0.32f, 0.40f, 0.35f, 0.55f);

        private bool _isSubscribed;

        public void Configure(
            KickstartPlayerController2D player,
            Image[] slots,
            Sprite fullSprite,
            Sprite emptySprite,
            Text fallbackText = null)
        {
            targetPlayer = player;
            heartImages = slots;
            fullHeartSprite = fullSprite;
            emptyHeartSprite = emptySprite;
            heartsText = fallbackText;

            if (player != null)
            {
                UpdateHearts(player.CurrentHealth, player.MaxHealth);
            }
        }

        private void OnEnable()
        {
            TryBindPlayer();
        }

        private void Start()
        {
            TryBindPlayer();
        }

        private void OnDisable()
        {
            UnbindPlayer();
        }

        private void TryBindPlayer()
        {
            if (targetPlayer == null)
            {
#if UNITY_6000_0_OR_NEWER
                targetPlayer = Object.FindAnyObjectByType<KickstartPlayerController2D>();
#else
                targetPlayer = Object.FindObjectOfType<KickstartPlayerController2D>();
#endif
            }

            if (targetPlayer != null && !_isSubscribed)
            {
                targetPlayer.OnHealthChanged += UpdateHearts;
                _isSubscribed = true;
                UpdateHearts(targetPlayer.CurrentHealth, targetPlayer.MaxHealth);
            }
        }

        private void UnbindPlayer()
        {
            if (targetPlayer != null && _isSubscribed)
            {
                targetPlayer.OnHealthChanged -= UpdateHearts;
            }
            _isSubscribed = false;
        }

        public void UpdateHearts(int currentHealth, int maxHealth)
        {
            int clampedMax = Mathf.Max(1, maxHealth);
            int clampedCur = Mathf.Clamp(currentHealth, 0, clampedMax);

            if (heartImages != null && heartImages.Length > 0)
            {
                for (int i = 0; i < heartImages.Length; i++)
                {
                    Image img = heartImages[i];
                    if (img == null) continue;

                    bool activeSlot = i < clampedMax;
                    img.gameObject.SetActive(activeSlot);
                    if (!activeSlot) continue;

                    bool isFull = i < clampedCur;
                    if (fullHeartSprite != null && emptyHeartSprite != null)
                    {
                        img.sprite = isFull ? fullHeartSprite : emptyHeartSprite;
                        img.color = Color.white;
                    }
                    else
                    {
                        img.color = isFull ? fullHeartTint : emptyHeartTint;
                    }
                }
            }

            if (heartsText != null)
            {
                var sb = new System.Text.StringBuilder(clampedMax * 2);
                for (int i = 0; i < clampedMax; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(i < clampedCur ? '♥' : '♡');
                }
                heartsText.text = sb.ToString();
            }
        }
    }
}
