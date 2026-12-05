using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Global configuration asset for Kickstart2D.
    /// Standalone and fully decoupled for UPM package distribution across any project.
    /// </summary>
    public class Kickstart2DSettings : ScriptableObject
    {
        public const string ResourceSettingsName = "Kickstart2DSettings";
        public const string DefaultAssetPath = "Assets/Settings/Kickstart2DSettings.asset";

        [Header("Player Archetype Defaults")]
        [Tooltip("Tag assigned to the generated Player Archetype.")]
        public string playerTag = "Player";

        [Tooltip("Default horizontal movement speed (units/sec).")]
        [Range(1f, 30f)] public float defaultMoveSpeed = 7.8f;

        [Tooltip("Default estimated horizontal jump distance (units).")]
        [Range(1f, 20f)] public float defaultJumpDistance = 6.0f;

        [Tooltip("Default vertical jump impulse velocity.")]
        [Range(1f, 40f)] public float defaultJumpForce = 13.58f;

        [Tooltip("Default gravity scale applied to character Rigidbody2D.")]
        [Range(0.5f, 10f)] public float defaultGravityScale = 3.6f;

        [Header("Environment Scaffolding")]
        [Tooltip("Physics layer name assigned to solid ground platforms.")]
        public string groundLayerName = "Ground";

        [Tooltip("Physics layer name assigned to one-way pass-through platforms.")]
        public string oneWayLayerName = "OneWayPlatform";

        [Tooltip("Tag assigned to hazards and kill zones.")]
        public string hazardTag = "Hazard";

        [Tooltip("Optional user-defined custom platform prefab.")]
        public GameObject customPlatformPrefab;

        [Tooltip("Optional user-defined custom hazard prefab.")]
        public GameObject customHazardPrefab;

        [Tooltip("Frictionless 2D physics material applied to platforms to prevent wall-snagging.")]
        public PhysicsMaterial2D frictionlessPhysicsMaterial;

        /// <summary>
        /// Retrieves the cached zero-friction PhysicsMaterial2D or auto-provisions a new asset on demand.
        /// </summary>
        public PhysicsMaterial2D GetOrCreateFrictionlessMaterial()
        {
            if (frictionlessPhysicsMaterial != null) return frictionlessPhysicsMaterial;

#if UNITY_EDITOR
            string[] guids = AssetDatabase.FindAssets("Kickstart_Frictionless2D t:PhysicsMaterial2D");
            if (guids.Length > 0)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[0]);
                frictionlessPhysicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(p);
                if (frictionlessPhysicsMaterial != null) return frictionlessPhysicsMaterial;
            }

            try
            {
                string dir = "Assets/Settings";
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string matPath = Path.Combine(dir, "Kickstart_Frictionless2D.physicsMaterial2D");

                frictionlessPhysicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(matPath);
                if (frictionlessPhysicsMaterial == null)
                {
                    var mat = new PhysicsMaterial2D("Kickstart_Frictionless2D")
                    {
                        friction = 0f,
                        bounciness = 0f
                    };
                    AssetDatabase.CreateAsset(mat, matPath);
                    AssetDatabase.SaveAssets();
                    frictionlessPhysicsMaterial = mat;
                }
                EditorUtility.SetDirty(this);
            }
            catch
            {
                var fallbackMat = new PhysicsMaterial2D("Kickstart_Frictionless2D_Runtime")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                frictionlessPhysicsMaterial = fallbackMat;
            }
#else
            if (frictionlessPhysicsMaterial == null)
            {
                frictionlessPhysicsMaterial = new PhysicsMaterial2D("Kickstart_Frictionless2D_Runtime")
                {
                    friction = 0f,
                    bounciness = 0f
                };
            }
#endif
            return frictionlessPhysicsMaterial;
        }

        [Header("Sprite Optimization Defaults")]
        [Tooltip("Default Pixels Per Unit (PPU) applied by the Sprite Optimization Engine.")]
        public int defaultPixelsPerUnit = 32;

        [Tooltip("Default filter mode (Point recommended for crisp pixel art).")]
        public FilterMode defaultFilterMode = FilterMode.Point;

        [Header("Playground & Parallax Environment")]
        [Tooltip("Optional custom cloud sprite asset. If null, procedural organic multi-puff cumulus clusters are generated automatically.")]
        public Sprite customCloudSprite;

#if UNITY_EDITOR
        private static Kickstart2DSettings _cachedInstance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _cachedInstance = null;
        }

        public static Kickstart2DSettings GetOrCreateSettings()
        {
            if (_cachedInstance != null) return _cachedInstance;

            // 1. Attempt loading from Resources
            _cachedInstance = Resources.Load<Kickstart2DSettings>(ResourceSettingsName);
            if (_cachedInstance != null) return _cachedInstance;

            // 2. Search project asset database
            string[] guids = AssetDatabase.FindAssets("t:Kickstart2DSettings");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                _cachedInstance = AssetDatabase.LoadAssetAtPath<Kickstart2DSettings>(path);
                if (_cachedInstance != null) return _cachedInstance;
            }

            // 3. Create fallback in-memory or save to project
            _cachedInstance = CreateInstance<Kickstart2DSettings>();

            try
            {
                string dir = Path.GetDirectoryName(DefaultAssetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                AssetDatabase.CreateAsset(_cachedInstance, DefaultAssetPath);
                AssetDatabase.SaveAssets();
            }
            catch
            {
                // In headless, test, or restricted environments, in-memory instance is safely used
            }

            if (_cachedInstance != null && _cachedInstance.frictionlessPhysicsMaterial == null)
            {
                _cachedInstance.GetOrCreateFrictionlessMaterial();
            }

            return _cachedInstance;
        }
#endif
    }
}
