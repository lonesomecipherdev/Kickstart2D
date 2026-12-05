using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Interactive Checkpoint Beacon for Kickstart2D.
    /// Features an amber lantern that transitions to glowing sage green upon player contact,
    /// dynamically updating the active respawn recovery point.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    [AddComponentMenu("Kickstart2D/Kickstart Checkpoint 2D")]
    public class KickstartCheckpoint2D : MonoBehaviour
    {
        [Header("Lantern Visuals")]
        [Tooltip("SpriteRenderer displaying the beacon lantern or crystal.")]
        public SpriteRenderer beaconRenderer;

        [Tooltip("Color of the beacon before activation (Warm Amber #F59E0B).")]
        public Color idleColor = new Color(0.961f, 0.620f, 0.043f, 1f); // #F59E0B

        [Tooltip("Color of the beacon after activation (Glowing Sage-Mint #8FAD95).")]
        public Color activeColor = new Color(0.561f, 0.678f, 0.584f, 1f); // #8FAD95

        [Tooltip("Has this checkpoint been activated by the player?")]
        public bool isActivated = false;

        private void Awake()
        {
            if (beaconRenderer == null) beaconRenderer = GetComponentInChildren<SpriteRenderer>();

            var box = GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.isTrigger = true;
                if (box.size.x < 1.8f || box.size.y < 2.5f)
                {
                    box.size = new Vector2(Mathf.Max(box.size.x, 1.8f), Mathf.Max(box.size.y, 2.5f));
                    box.offset = new Vector2(box.offset.x, box.size.y * 0.5f);
                }
            }

            UpdateBeaconVisual();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isActivated) return;

            var player = other.GetComponent<KickstartPlayerController2D>() ?? other.GetComponentInParent<KickstartPlayerController2D>();
            if (player != null || other.CompareTag("Player"))
            {
                if (player == null)
                {
                    player = other.GetComponentInParent<KickstartPlayerController2D>();
                }
                ActivateCheckpoint(player);
            }
        }

        public void ActivateCheckpoint(KickstartPlayerController2D player = null)
        {
            if (isActivated) return;

            isActivated = true;
            UpdateBeaconVisual();

            Vector3 newRespawn = transform.position + (Vector3.up * 0.5f);

            if (player == null)
            {
#if UNITY_6000_0_OR_NEWER
                player = Object.FindAnyObjectByType<KickstartPlayerController2D>();
#else
                player = Object.FindObjectOfType<KickstartPlayerController2D>();
#endif
            }

            if (player != null)
            {
                player.SetRespawnPoint(newRespawn);
            }

            // Keep KickstartRespawnZone2D in sync if present
#if UNITY_6000_0_OR_NEWER
            var respawner = Object.FindAnyObjectByType<KickstartRespawnZone2D>();
#else
            var respawner = Object.FindObjectOfType<KickstartRespawnZone2D>();
#endif
            if (respawner != null)
            {
                respawner.respawnPoint = newRespawn;
            }

            SpawnActivationChimeBurst();
            KickstartRetroAudio2D.PlayCheckpoint();

            Debug.Log($"<color=#8FAD95><b>[Kickstart2D]</b> Checkpoint '{name}' activated! Respawn point updated to {newRespawn}.</color>");
        }

        public void ResetCheckpoint()
        {
            isActivated = false;
            UpdateBeaconVisual();
        }

        private void SpawnActivationChimeBurst()
        {
            Vector3 origin = transform.position + (Vector3.up * 1.15f);
            for (int i = 0; i < 6; i++)
            {
                var mote = new GameObject("FX_CheckpointChime");
                mote.transform.position = origin + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(-0.1f, 0.1f), 0f);

                var sr = mote.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = beaconRenderer != null ? beaconRenderer.sortingLayerName : "Gameplay";
                sr.sortingOrder = (beaconRenderer != null ? beaconRenderer.sortingOrder : 3) + 2;
                sr.color = (i % 2 == 0)
                    ? activeColor
                    : new Color(0.902f, 0.949f, 0.918f, 1f); // #E6F2EA highlight

                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                        tex.SetPixel(x, y, Color.white);
                tex.Apply();
                sr.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 32f);

                var mover = mote.AddComponent<CheckpointChimeSpark>();
                mover.Init(sr, new Vector2(Random.Range(-0.45f, 0.45f), Random.Range(1.4f, 2.5f)), 0.45f);
            }
        }

        private void UpdateBeaconVisual()
        {
            if (beaconRenderer != null)
            {
                beaconRenderer.color = isActivated ? activeColor : idleColor;
            }
        }

        private sealed class CheckpointChimeSpark : MonoBehaviour
        {
            private SpriteRenderer _sr;
            private Vector2 _vel;
            private float _lifetime;
            private float _elapsed;
            private Color _col;

            public void Init(SpriteRenderer sr, Vector2 vel, float lifetime)
            {
                _sr = sr;
                _vel = vel;
                _lifetime = Mathf.Max(0.1f, lifetime);
                _col = sr != null ? sr.color : Color.white;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _lifetime);
                transform.position += (Vector3)(_vel * Time.deltaTime);

                if (_sr != null)
                {
                    Color c = _col;
                    c.a = 1f - t;
                    _sr.color = c;
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}
