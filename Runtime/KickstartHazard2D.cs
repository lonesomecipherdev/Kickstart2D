using UnityEngine;
using UnityEngine.Events;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Static Hazard component for Kickstart2D.
    /// Triggers when the player contacts the hazard collider, automatically handling
    /// defeat/respawn logic or custom event dispatches.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Hazard 2D")]
    public class KickstartHazard2D : MonoBehaviour
    {
        [Tooltip("If true, resets the player's position to their initial spawn point upon contact.")]
        [SerializeField] private bool respawnOnContact = true;

        [Tooltip("Optional custom respawn location. If null, player will reset to where they started.")]
        [SerializeField] private Transform customRespawnPoint;

        [Tooltip("Optional event dispatched when the player contacts this hazard.")]
        public UnityEvent onHazardContact;

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandlePlayerContact(other.gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandlePlayerContact(collision.gameObject);
        }

        private void HandlePlayerContact(GameObject go)
        {
            bool isPlayer = go.CompareTag("Player") || go.GetComponent<IKickstartPlayer>() != null;
            if (!isPlayer) return;

            Debug.Log($"[Kickstart2D] Hazard '{gameObject.name}' contacted player '{go.name}'.");
            onHazardContact?.Invoke();

            if (respawnOnContact)
            {
                if (customRespawnPoint != null)
                {
                    var rb = go.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
#if UNITY_6000_0_OR_NEWER
                        rb.linearVelocity = Vector2.zero;
#else
                        rb.velocity = Vector2.zero;
#endif
                    }
                    go.transform.position = customRespawnPoint.position;
                    KickstartRetroAudio2D.PlayHurtRespawn();
                    return;
                }

                var player = go.GetComponent<KickstartPlayerController2D>() ?? go.GetComponentInParent<KickstartPlayerController2D>();
                if (player != null)
                {
                    player.RespawnAtCheckpoint();
                    return;
                }

#if UNITY_6000_0_OR_NEWER
                var respawner = Object.FindAnyObjectByType<KickstartRespawnZone2D>();
#else
                var respawner = Object.FindObjectOfType<KickstartRespawnZone2D>();
#endif
                if (respawner != null)
                {
                    respawner.ExecuteRespawn();
                }
            }
        }
    }
}
