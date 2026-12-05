using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Automatic hazard respawn and fall-threshold checkpoint recovery system for Kickstart2D.
    /// Resets player position, velocity, and kinematics upon contact or boundary breach.
    /// </summary>
    [AddComponentMenu("Kickstart2D/Kickstart Respawn Zone 2D")]
    public class KickstartRespawnZone2D : MonoBehaviour
    {
        [Tooltip("Target player transform (auto-discovered if null).")]
        public Transform playerTarget;

        [Tooltip("Active respawn checkpoint position.")]
        public Vector3 respawnPoint = Vector3.zero;

        [Tooltip("Vertical Y coordinate beneath which automatic fall-recovery triggers.")]
        public float fallThresholdY = -8f;

        [Tooltip("Visual particle effect or sound cue on respawn.")]
        public bool resetVelocityOnRespawn = true;

        private void Start()
        {
            if (playerTarget == null)
            {
#if UNITY_6000_0_OR_NEWER
                var pc = Object.FindAnyObjectByType<KickstartPlayerController2D>();
#else
                var pc = Object.FindObjectOfType<KickstartPlayerController2D>();
#endif
                if (pc != null) playerTarget = pc.transform;
            }

            if (playerTarget != null && respawnPoint == Vector3.zero)
            {
                respawnPoint = playerTarget.position;
            }
        }

        private void Update()
        {
            if (playerTarget != null && playerTarget.position.y < fallThresholdY)
            {
                ExecuteRespawn();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (playerTarget != null && other.transform == playerTarget)
            {
                ExecuteRespawn();
            }
            else if (other.GetComponent<KickstartPlayerController2D>() != null)
            {
                playerTarget = other.transform;
                ExecuteRespawn();
            }
        }

        public void ExecuteRespawn()
        {
            if (playerTarget == null) return;

            var player = playerTarget.GetComponent<KickstartPlayerController2D>();
            if (player != null)
            {
                player.RespawnAtCheckpoint();
                return;
            }

            playerTarget.position = respawnPoint;

            if (resetVelocityOnRespawn)
            {
                var rb = playerTarget.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                    rb.angularVelocity = 0f;
                }
            }

            KickstartRetroAudio2D.PlayHurtRespawn();
            Debug.Log($"<color=#38bdf8><b>[Kickstart2D]</b> Player respawned at checkpoint {respawnPoint}.</color>");
        }
    }
}
