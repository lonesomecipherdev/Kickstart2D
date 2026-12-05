using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Summit Goal Arch interactive trigger for Kickstart2D.
    /// Fires on course completion at the summit of Stage 3, activating celebration visuals and banner.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Goal Arch 2D")]
    public class KickstartGoalArch2D : MonoBehaviour
    {
        [Header("Celebration Targets")]
        [Tooltip("Optional celebration banner GameObject to show upon reaching the summit.")]
        public GameObject celebrationBanner;

        [Tooltip("Optional celebratory particle burst when reaching the summit.")]
        public ParticleSystem celebrationParticles;

        [Tooltip("Optional arch runes SpriteRenderer that illuminates on arrival.")]
        public SpriteRenderer runeRenderer;

        [Tooltip("Color of illuminated summit runes.")]
        public Color illuminatedColor = new Color(0.56f, 0.68f, 0.58f, 1f); // #8FAD95

        [Tooltip("Has the summit goal been reached?")]
        public bool isCleared = false;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isCleared) return;

            var player = other.GetComponent<KickstartPlayerController2D>();
            if (player == null) player = other.GetComponentInParent<KickstartPlayerController2D>();

            if (player != null || other.CompareTag("Player"))
            {
                TriggerSummitArrival();
            }
        }

        public void TriggerSummitArrival()
        {
            isCleared = true;

            if (runeRenderer != null)
            {
                runeRenderer.color = illuminatedColor;
            }

            if (celebrationBanner != null)
            {
                celebrationBanner.SetActive(true);
            }

            if (celebrationParticles != null)
            {
                celebrationParticles.Play();
            }

            Debug.Log("<color=#8FAD95><b>[Kickstart2D]</b> SUMMIT REACHED! 3-Stage Course Cleared Successfully!</color>");
        }
    }
}
