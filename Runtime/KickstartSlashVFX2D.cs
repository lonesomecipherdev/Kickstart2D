using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Crisp procedural 16-bit crescent sword-slash visual effect for Kickstart2D.
    /// Spawns a temporary crescent energy arc (#8FAD95 sage core, #E6F2EA white leading edge)
    /// that scale-pops, thrusts forward, fades cleanly over 0.14s, and emits hit sparks on contact.
    /// </summary>
    [AddComponentMenu("Kickstart2D/Kickstart Slash VFX 2D")]
    public class KickstartSlashVFX2D : MonoBehaviour
    {
        private const float DefaultDuration = 0.14f;
        private const float StartScale = 0.6f;
        private const float EndScale = 1.15f;
        private const float ForwardThrust = 0.35f;

        private static Sprite _cachedCrescentSprite;
        private static Sprite _cachedSparkSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _cachedCrescentSprite = null;
            _cachedSparkSprite = null;
        }

        private SpriteRenderer _sr;
        private Vector3 _startPos;
        private float _facingDir = 1f;
        private float _elapsed;
        private float _duration = DefaultDuration;
        private Color _baseColor = Color.white;

        public static KickstartSlashVFX2D Spawn(
            Vector3 spawnPos,
            float facingDirection,
            Sprite customSprite = null,
            int sortingOrder = 12,
            string sortingLayerName = "Gameplay")
        {
            GameObject go = new GameObject("FX_SwordSlash_Arc");
            go.transform.position = spawnPos;

            float dir = (facingDirection < 0f) ? -1f : 1f;
            go.transform.localScale = new Vector3(dir * StartScale, StartScale, 1f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = customSprite != null ? customSprite : GetOrCreateProceduralCrescentSprite();
            sr.sortingLayerName = !string.IsNullOrEmpty(sortingLayerName) ? sortingLayerName : "Gameplay";
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;

            KickstartSlashVFX2D vfx = go.AddComponent<KickstartSlashVFX2D>();
            vfx._sr = sr;
            vfx._startPos = spawnPos;
            vfx._facingDir = dir;
            vfx._duration = DefaultDuration;
            vfx._baseColor = sr.color;

            return vfx;
        }

        public static void SpawnHitSparks(
            Vector3 hitPosition,
            float facingDirection,
            int sparkCount = 5,
            string sortingLayerName = "Gameplay",
            int sortingOrder = 13)
        {
            int count = Mathf.Clamp(sparkCount, 4, 6);
            Sprite sparkSprite = GetOrCreateSparkSprite();
            float dir = (facingDirection < 0f) ? -1f : 1f;

            for (int i = 0; i < count; i++)
            {
                GameObject sparkGo = new GameObject("FX_SlashSpark");
                sparkGo.transform.position = hitPosition + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.18f, 0.18f), 0f);

                SpriteRenderer sr = sparkGo.AddComponent<SpriteRenderer>();
                sr.sprite = sparkSprite;
                sr.sortingLayerName = !string.IsNullOrEmpty(sortingLayerName) ? sortingLayerName : "Gameplay";
                sr.sortingOrder = sortingOrder;
                sr.color = (i % 2 == 0)
                    ? new Color(0.561f, 0.678f, 0.584f, 1f)  // #8FAD95 sage core
                    : new Color(0.902f, 0.949f, 0.918f, 1f); // #E6F2EA crisp highlight

                var spark = sparkGo.AddComponent<SlashSparkRunner>();
                Vector2 velocity = new Vector2(
                    dir * Random.Range(2.2f, 4.8f),
                    Random.Range(-1.2f, 3.2f)
                );
                spark.Initialize(sr, velocity, Random.Range(0.18f, 0.28f));
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _duration));

            // Smooth EaseOut scale pop (0.6x -> 1.15x) & slight forward thrust
            float eased = 1f - ((1f - t) * (1f - t));
            float scaleMag = Mathf.Lerp(StartScale, EndScale, eased);
            transform.localScale = new Vector3(_facingDir * scaleMag, scaleMag, 1f);
            transform.position = _startPos + new Vector3(_facingDir * ForwardThrust * eased, 0f, 0f);

            if (_sr != null)
            {
                float alpha = (t < 0.35f) ? 1f : Mathf.Clamp01(1f - ((t - 0.35f) / 0.65f));
                Color c = _baseColor;
                c.a = alpha;
                _sr.color = c;
            }

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }

        private static Sprite GetOrCreateProceduralCrescentSprite()
        {
            if (_cachedCrescentSprite != null) return _cachedCrescentSprite;

            const int w = 48;
            const int h = 48;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color sageCore = new Color(0.561f, 0.678f, 0.584f, 0.95f);     // #8FAD95
            Color whiteEdge = new Color(0.902f, 0.949f, 0.918f, 1f);       // #E6F2EA
            Color sageTrail = new Color(0.290f, 0.412f, 0.322f, 0.72f);    // #4A6952

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - 14f;
                    float dy = y - 24f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

                    if (angle >= -58f && angle <= 58f && r >= 13f && r <= 29f)
                    {
                        float angleNorm = 1f - (Mathf.Abs(angle) / 58f);
                        float midR = 20.5f;
                        float outerDist = 29f - r;
                        float innerDist = r - 13f;

                        if (outerDist <= 2.2f && angleNorm > 0.25f)
                        {
                            tex.SetPixel(x, y, whiteEdge);
                        }
                        else if (Mathf.Abs(r - midR) <= 4.2f && angleNorm > 0.15f)
                        {
                            tex.SetPixel(x, y, sageCore);
                        }
                        else if (innerDist >= 0f && angleNorm > 0.08f)
                        {
                            tex.SetPixel(x, y, sageTrail);
                        }
                        else
                        {
                            tex.SetPixel(x, y, clear);
                        }
                    }
                    else
                    {
                        tex.SetPixel(x, y, clear);
                    }
                }
            }

            tex.Apply();
            _cachedCrescentSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
            _cachedCrescentSprite.name = "Proc_SlashCrescent";
            return _cachedCrescentSprite;
        }

        private static Sprite GetOrCreateSparkSprite()
        {
            if (_cachedSparkSprite != null) return _cachedSparkSprite;

            const int size = 4;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color c = Color.white;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, c);

            tex.Apply();
            _cachedSparkSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
            _cachedSparkSprite.name = "Proc_SlashSpark";
            return _cachedSparkSprite;
        }

        private sealed class SlashSparkRunner : MonoBehaviour
        {
            private SpriteRenderer _sr;
            private Vector2 _velocity;
            private float _lifetime;
            private float _elapsed;
            private Color _initialColor;

            public void Initialize(SpriteRenderer sr, Vector2 velocity, float lifetime)
            {
                _sr = sr;
                _velocity = velocity;
                _lifetime = Mathf.Max(0.05f, lifetime);
                _initialColor = sr != null ? sr.color : Color.white;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _lifetime);

                _velocity.y -= 9.5f * Time.deltaTime;
                transform.position += (Vector3)(_velocity * Time.deltaTime);

                if (_sr != null)
                {
                    Color c = _initialColor;
                    c.a = 1f - t;
                    _sr.color = c;
                }

                if (t >= 1f)
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
