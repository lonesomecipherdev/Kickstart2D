using System;
using System.Collections.Generic;
using LonesomeCipher.Kickstart2D.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Kinematic Clearance Calculator, GlobalObjectId-keyed Play-Mode Tweaks Saver,
    /// non-dirtying Test-at-Camera hook, and exact Time.fixedDeltaTime Box2D Jump Arc simulator.
    /// </summary>
    [InitializeOnLoad]
    public static class KickstartKinematicsCalculator
    {
        private const string SessionTweaksKey = "Kickstart2D_PendingPlayTweaks_v2";
        private const string SessionTestAtCamEnabledKey = "Kickstart2D_TestAtCam_Enabled";
        private const string SessionTestAtCamPivotXKey = "Kickstart2D_TestAtCam_PivotX";
        private const string SessionTestAtCamPivotYKey = "Kickstart2D_TestAtCam_PivotY";
        private const string SessionTestAtCamHasPivotKey = "Kickstart2D_TestAtCam_HasPivot";

        static KickstartKinematicsCalculator()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChangedForTestAtCamera;
            EditorApplication.playModeStateChanged += OnPlayModeStateChangedForTestAtCamera;
        }

        public class CharacterTraversalData
        {
            public bool FoundPlayer;
            public GameObject PlayerGameObject;
            public Rigidbody2D PlayerRigidbody2D;
            public string PlayerName = "None";
            public string DetectionSource = "None";

            public float GravityScale = 3.5f;
            public float LinearDamping = 0f;
            public float MoveSpeed = 8.5f;
            public float JumpForce = 14.5f;
            public float JumpDistance = 5.5f;
            public float DashDistance = 0f;

            public float JumpApexHeight;
            public float HangtimeDuration;
            public float MaxJumpDistance;
            public float TotalReachWithDash;
        }

        public struct JumpArcSimulationResult
        {
            public Vector2[] Points;
            public float ApexHeight;
            public float HangtimeSeconds;
            public float HorizontalReach;
            public float FixedDeltaTime;
        }

        [Serializable]
        public class CustomFloatFieldSnapshot
        {
            public string PropertyPath;
            public string DisplayName;
            public float Value;
        }

        [Serializable]
        public class CustomComponentSnapshot
        {
            public string TypeAssemblyQualifiedName;
            public string TypeName;
            public string ComponentGlobalIdString;
            public List<CustomFloatFieldSnapshot> FloatFields = new List<CustomFloatFieldSnapshot>();
        }

        [Serializable]
        public class CapturedObjectTweaks
        {
            public string TargetGlobalIdString;
            public string TargetName;
            public bool HasRigidbody2D;
            public string RigidbodyGlobalIdString;
            public float Mass;
            public float GravityScale;
            public float LinearDamping;
            public RigidbodyType2D BodyType;
            public bool HasKinematics;
            public string KickstartControllerGlobalIdString;
            public float MoveSpeed;
            public float JumpDistance;
            public float JumpForce;
            public List<CustomComponentSnapshot> CustomComponents = new List<CustomComponentSnapshot>();
        }

        [Serializable]
        public class PlayModeTweaksBundle
        {
            public string ScenePath;
            public string CapturedAtLocal;
            public int SkippedRuntimeCount;
            public List<CapturedObjectTweaks> Objects = new List<CapturedObjectTweaks>();
        }

        public static CharacterTraversalData CurrentTraversal { get; private set; } = new CharacterTraversalData();

        // =========================================================================
        // Non-Dirtying Test at Camera (SessionState + EnteredPlayMode)
        // =========================================================================

        public static bool TestAtSceneCameraOnPlay
        {
            get => SessionState.GetBool(SessionTestAtCamEnabledKey, false);
            set => SessionState.SetBool(SessionTestAtCamEnabledKey, value);
        }

        public static bool HasCapturedScenePivot => SessionState.GetBool(SessionTestAtCamHasPivotKey, false);

        public static Vector3 CapturedScenePivot => new Vector3(
            SessionState.GetFloat(SessionTestAtCamPivotXKey, 0f),
            SessionState.GetFloat(SessionTestAtCamPivotYKey, 0f),
            0f);

        public static bool CaptureScenePivot(out Vector3 pivot)
        {
            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null)
            {
                pivot = Vector3.zero;
                return false;
            }

            Vector3 p = sv.pivot;
            p.z = 0f;
            SessionState.SetFloat(SessionTestAtCamPivotXKey, p.x);
            SessionState.SetFloat(SessionTestAtCamPivotYKey, p.y);
            SessionState.SetBool(SessionTestAtCamHasPivotKey, true);
            pivot = p;
            return true;
        }

        public static void ClearCapturedScenePivot()
        {
            SessionState.EraseBool(SessionTestAtCamHasPivotKey);
            SessionState.EraseFloat(SessionTestAtCamPivotXKey);
            SessionState.EraseFloat(SessionTestAtCamPivotYKey);
        }

        private static void OnPlayModeStateChangedForTestAtCamera(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!TestAtSceneCameraOnPlay || !HasCapturedScenePivot) return;

            GameObject player = KickstartActionLinker.FindScenePlayer();
            if (player == null) return;

            Vector3 target = CapturedScenePivot;
            target.z = 0f;
            player.transform.position = target;
            Physics2D.SyncTransforms();
        }

        // =========================================================================
        // Exact Time.fixedDeltaTime Box2D Jump Arc Simulator
        // =========================================================================

        public static JumpArcSimulationResult SimulateJumpArcFixedStep(
            float moveSpeed,
            float jumpVelocityY,
            float gravityScale,
            float linearDamping,
            int maxSteps = 300)
        {
            float dt = Mathf.Max(0.001f, Time.fixedDeltaTime);
            float gY = Physics2D.gravity.y * Mathf.Max(0.05f, gravityScale);
            if (gY >= -0.01f) gY = -9.81f * Mathf.Max(0.5f, gravityScale);

            float dampingFactor = Mathf.Clamp01(1f - Mathf.Max(0f, linearDamping) * dt);
            Vector2 pos = Vector2.zero;
            Vector2 vel = new Vector2(Mathf.Max(0f, moveSpeed), Mathf.Max(0.1f, jumpVelocityY));

            var pts = new List<Vector2>(64) { pos };
            float apex = 0f;
            float elapsed = 0f;

            for (int step = 0; step < maxSteps; step++)
            {
                Vector2 prevPos = pos;
                vel.y += gY * dt;
                vel *= dampingFactor;
                pos += vel * dt;
                elapsed += dt;

                if (pos.y > apex) apex = pos.y;

                if (step > 0 && pos.y <= 0f)
                {
                    float frac = Mathf.Approximately(prevPos.y, pos.y)
                        ? 1f
                        : Mathf.Clamp01(prevPos.y / (prevPos.y - pos.y));
                    Vector2 groundPt = Vector2.Lerp(prevPos, pos, frac);
                    groundPt.y = 0f;
                    pts.Add(groundPt);
                    elapsed = (elapsed - dt) + (dt * frac);
                    break;
                }

                pts.Add(pos);
            }

            return new JumpArcSimulationResult
            {
                Points = pts.ToArray(),
                ApexHeight = apex,
                HangtimeSeconds = elapsed,
                HorizontalReach = pts.Count > 0 ? pts[pts.Count - 1].x : 0f,
                FixedDeltaTime = dt
            };
        }

        // =========================================================================
        // Character Kinematics Audit
        // =========================================================================

        public static void AuditCharacterKinematics()
        {
            CharacterTraversalData trav = new CharacterTraversalData();
            Kickstart2DSettings settings = Kickstart2DSettings.GetOrCreateSettings();

            GameObject playerGo = null;
            IKickstartPlayer kickstartPlayer = null;

            // 1. Selected scene object with Rigidbody2D or IKickstartPlayer
            if (Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid() && Selection.activeGameObject.scene.isLoaded)
            {
                GameObject selGo = Selection.activeGameObject;
                kickstartPlayer = selGo.GetComponent<IKickstartPlayer>() ?? selGo.GetComponentInParent<IKickstartPlayer>();
                if (kickstartPlayer != null)
                {
                    playerGo = (kickstartPlayer as Component)?.gameObject ?? selGo;
                    trav.DetectionSource = $"Selected ({kickstartPlayer.GetType().Name})";
                }
                else
                {
                    Rigidbody2D selRb = selGo.GetComponent<Rigidbody2D>();
                    if (selRb != null)
                    {
                        playerGo = selGo;
                        trav.DetectionSource = "Selected (Rigidbody2D)";
                    }
                }
            }

            // 2. Tagged Player
            if (playerGo == null)
            {
                string tag = settings != null && !string.IsNullOrEmpty(settings.playerTag) ? settings.playerTag : "Player";
                try
                {
                    playerGo = GameObject.FindWithTag(tag);
                    if (playerGo != null)
                    {
                        kickstartPlayer = playerGo.GetComponent<IKickstartPlayer>();
                        trav.DetectionSource = $"Tagged '{tag}'";
                    }
                }
                catch { }
            }

            // 3. Native KickstartPlayerController2D
            if (playerGo == null)
            {
#if UNITY_6000_0_OR_NEWER
                var kpc = UnityEngine.Object.FindAnyObjectByType<KickstartPlayerController2D>(FindObjectsInactive.Include);
#else
                var kpc = UnityEngine.Object.FindObjectOfType<KickstartPlayerController2D>();
#endif
                if (kpc != null)
                {
                    kickstartPlayer = kpc;
                    playerGo = kpc.gameObject;
                    trav.DetectionSource = "Scene (KickstartPlayerController2D)";
                }
            }

            // 4. Fallback scan for custom IKickstartPlayer
            if (playerGo == null)
            {
#if UNITY_6000_0_OR_NEWER
                var monoBehaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude);
#else
                var monoBehaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
#endif
                foreach (var mb in monoBehaviours)
                {
                    if (mb != null && mb is IKickstartPlayer kp)
                    {
                        kickstartPlayer = kp;
                        playerGo = mb.gameObject;
                        trav.DetectionSource = $"Scene ({mb.GetType().Name})";
                        break;
                    }
                }
            }

            if (playerGo != null)
            {
                trav.FoundPlayer = true;
                trav.PlayerGameObject = playerGo;
                trav.PlayerName = playerGo.name;

                Rigidbody2D rb = playerGo.GetComponent<Rigidbody2D>();
                trav.PlayerRigidbody2D = rb;
                if (rb != null)
                {
                    trav.GravityScale = rb.gravityScale > 0.05f ? rb.gravityScale : (settings != null ? settings.defaultGravityScale : 3.5f);
#if UNITY_6000_0_OR_NEWER
                    trav.LinearDamping = rb.linearDamping;
#else
                    trav.LinearDamping = rb.drag;
#endif
                }
                else
                {
                    trav.GravityScale = settings != null ? settings.defaultGravityScale : 3.5f;
                }

                if (kickstartPlayer != null)
                {
                    trav.MoveSpeed = Mathf.Max(0.5f, kickstartPlayer.MoveSpeed);
                    trav.JumpDistance = Mathf.Max(0.5f, kickstartPlayer.JumpDistance);
                    trav.JumpForce = kickstartPlayer.JumpForce > 0.1f
                        ? kickstartPlayer.JumpForce
                        : KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, trav.GravityScale);
                    trav.DashDistance = kickstartPlayer.DashDistance;
                }
                else
                {
                    trav.MoveSpeed = settings != null ? settings.defaultMoveSpeed : 8.5f;
                    trav.JumpDistance = settings != null ? settings.defaultJumpDistance : 5.5f;
                    trav.JumpForce = KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, trav.GravityScale);
                    ReadCustomControllerFields(playerGo, trav);
                }
            }
            else
            {
                trav.MoveSpeed = settings != null ? settings.defaultMoveSpeed : 8.5f;
                trav.JumpDistance = settings != null ? settings.defaultJumpDistance : 5.5f;
                trav.GravityScale = settings != null ? settings.defaultGravityScale : 3.5f;
                trav.JumpForce = KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, trav.GravityScale);
                trav.DetectionSource = "Settings Defaults (No Scene Rigidbody2D)";
            }

            var sim = SimulateJumpArcFixedStep(trav.MoveSpeed, trav.JumpForce, trav.GravityScale, trav.LinearDamping);
            trav.JumpApexHeight = sim.ApexHeight;
            trav.HangtimeDuration = sim.HangtimeSeconds;
            trav.MaxJumpDistance = sim.HorizontalReach;
            trav.TotalReachWithDash = trav.MaxJumpDistance + trav.DashDistance;

            CurrentTraversal = trav;
        }

        private static void ReadCustomControllerFields(GameObject playerGo, CharacterTraversalData trav)
        {
            var monoBehaviours = playerGo.GetComponents<MonoBehaviour>();
            foreach (var mb in monoBehaviours)
            {
                if (mb == null) continue;
                var type = mb.GetType();
                var speedF = type.GetField("moveSpeed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase);
                var distF = type.GetField("jumpDistance", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase);
                var forceF = type.GetField("jumpForce", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase);

                if (speedF != null)
                {
                    trav.MoveSpeed = Mathf.Max(0.5f, Convert.ToSingle(speedF.GetValue(mb)));
                }
                if (distF != null || forceF != null)
                {
                    if (distF != null) trav.JumpDistance = Mathf.Max(0.5f, Convert.ToSingle(distF.GetValue(mb)));
                    trav.JumpForce = forceF != null
                        ? Convert.ToSingle(forceF.GetValue(mb))
                        : KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, trav.GravityScale);
                    trav.DetectionSource += $" [{type.Name}]";
                    return;
                }
            }
        }

        // =========================================================================
        // GlobalObjectId-Keyed Play-Mode Tweaks Saver
        // =========================================================================

        private static readonly string[] CustomFloatPropertyNames =
        {
            "moveSpeed", "speed", "maxSpeed", "runSpeed",
            "jumpForce", "jumpHeight", "jumpDistance",
            "fallMultiplier", "gravityMultiplier", "lowJumpMultiplier"
        };

        public static bool IsActiveSceneSavedForTweaks(out string reason)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                reason = "Save the current scene before capturing Play-Mode tweaks so GlobalObjectIds remain valid.";
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public static bool HasSavedTweaks()
        {
            return !string.IsNullOrEmpty(SessionState.GetString(SessionTweaksKey, string.Empty));
        }

        public static PlayModeTweaksBundle GetSavedTweaksBundle()
        {
            string json = SessionState.GetString(SessionTweaksKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<PlayModeTweaksBundle>(json); }
            catch { return null; }
        }

        public static void ClearSavedTweaks()
        {
            SessionState.EraseString(SessionTweaksKey);
        }

        public static bool IsValidPersistedGlobalObjectId(UnityEngine.Object obj, out GlobalObjectId gid)
        {
            gid = default;
            if (obj == null) return false;
            gid = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            if (gid.identifierType == 0) return false;
            string s = gid.ToString();
            return !string.IsNullOrEmpty(s) && !s.EndsWith("-0-0", StringComparison.Ordinal);
        }

        public static bool CapturePlayModeTweaks(
            GameObject[] candidates,
            out int capturedCount,
            out int skippedRuntimeCount,
            out string statusMessage)
        {
            capturedCount = 0;
            skippedRuntimeCount = 0;

            if (!IsActiveSceneSavedForTweaks(out string unsavedReason))
            {
                statusMessage = unsavedReason;
                return false;
            }

            var targetList = new List<GameObject>();
            var seenSet = new HashSet<GameObject>();

            if (candidates != null)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (candidates[i] != null && seenSet.Add(candidates[i]))
                    {
                        targetList.Add(candidates[i]);
                    }
                }
            }

            if (targetList.Count == 0)
            {
                AuditCharacterKinematics();
                if (CurrentTraversal.PlayerGameObject != null && seenSet.Add(CurrentTraversal.PlayerGameObject))
                {
                    targetList.Add(CurrentTraversal.PlayerGameObject);
                }
            }

            if (targetList.Count == 0)
            {
                statusMessage = "Select a scene object (or link a Player) before capturing Play-Mode tweaks.";
                return false;
            }

            var bundle = new PlayModeTweaksBundle
            {
                ScenePath = SceneManager.GetActiveScene().path,
                CapturedAtLocal = DateTime.Now.ToString("HH:mm:ss")
            };

            for (int i = 0; i < targetList.Count; i++)
            {
                GameObject go = targetList[i];
                if (!IsValidPersistedGlobalObjectId(go, out GlobalObjectId goGid))
                {
                    skippedRuntimeCount++;
                    continue;
                }

                var entry = new CapturedObjectTweaks
                {
                    TargetGlobalIdString = goGid.ToString(),
                    TargetName = go.name
                };

                Rigidbody2D rb = go.GetComponent<Rigidbody2D>();
                if (rb != null && IsValidPersistedGlobalObjectId(rb, out GlobalObjectId rbGid))
                {
                    entry.HasRigidbody2D = true;
                    entry.RigidbodyGlobalIdString = rbGid.ToString();
                    entry.Mass = rb.mass;
                    entry.GravityScale = rb.gravityScale;
#if UNITY_6000_0_OR_NEWER
                    entry.LinearDamping = rb.linearDamping;
#else
                    entry.LinearDamping = rb.drag;
#endif
                    entry.BodyType = rb.bodyType;
                }

                var kpc = go.GetComponent<KickstartPlayerController2D>();
                if (kpc != null && IsValidPersistedGlobalObjectId(kpc, out GlobalObjectId kpcGid))
                {
                    entry.HasKinematics = true;
                    entry.KickstartControllerGlobalIdString = kpcGid.ToString();
                    entry.MoveSpeed = kpc.MoveSpeed;
                    entry.JumpDistance = kpc.JumpDistance;
                    entry.JumpForce = kpc.JumpForce;
                }

                MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
                for (int m = 0; m < mbs.Length; m++)
                {
                    MonoBehaviour mb = mbs[m];
                    if (mb == null || mb is KickstartPlayerController2D) continue;
                    if (!IsValidPersistedGlobalObjectId(mb, out GlobalObjectId mbGid)) continue;

                    var cc = new CustomComponentSnapshot
                    {
                        TypeAssemblyQualifiedName = mb.GetType().AssemblyQualifiedName,
                        TypeName = mb.GetType().Name,
                        ComponentGlobalIdString = mbGid.ToString()
                    };

                    using (var so = new SerializedObject(mb))
                    {
                        SerializedProperty prop = so.GetIterator();
                        bool enterChildren = true;
                        while (prop.NextVisible(enterChildren))
                        {
                            enterChildren = false;
                            if (prop.propertyType != SerializedPropertyType.Float) continue;
                            for (int n = 0; n < CustomFloatPropertyNames.Length; n++)
                            {
                                if (string.Equals(prop.name, CustomFloatPropertyNames[n], StringComparison.OrdinalIgnoreCase))
                                {
                                    cc.FloatFields.Add(new CustomFloatFieldSnapshot
                                    {
                                        PropertyPath = prop.propertyPath,
                                        DisplayName = prop.displayName,
                                        Value = prop.floatValue
                                    });
                                    break;
                                }
                            }
                        }
                    }

                    if (cc.FloatFields.Count > 0)
                    {
                        entry.CustomComponents.Add(cc);
                    }
                }

                if (!entry.HasRigidbody2D && !entry.HasKinematics && entry.CustomComponents.Count == 0)
                {
                    continue;
                }

                bundle.Objects.Add(entry);
                capturedCount++;
            }

            bundle.SkippedRuntimeCount = skippedRuntimeCount;

            if (capturedCount == 0)
            {
                statusMessage = skippedRuntimeCount > 0
                    ? $"Skipped {skippedRuntimeCount} runtime-spawned object(s); no persisted scene tweaks captured."
                    : "No tweakable Rigidbody2D or controller properties found on selection.";
                return false;
            }

            SessionState.SetString(SessionTweaksKey, JsonUtility.ToJson(bundle, true));
            statusMessage = skippedRuntimeCount > 0
                ? $"Captured {capturedCount} object(s) in SessionState; skipped {skippedRuntimeCount} runtime-spawned object(s)."
                : $"Captured {capturedCount} object(s) in SessionState (clears when Unity closes).";
            return true;
        }

        public static List<string> BuildBeforeAfterDiffLines(PlayModeTweaksBundle bundle)
        {
            var lines = new List<string>();
            if (bundle == null || bundle.Objects == null) return lines;

            for (int i = 0; i < bundle.Objects.Count; i++)
            {
                CapturedObjectTweaks entry = bundle.Objects[i];
                GameObject go = ResolveByGlobalObjectId<GameObject>(entry.TargetGlobalIdString);
                if (go == null)
                {
                    lines.Add($"{entry.TargetName}: target not found in active scene");
                    continue;
                }

                if (entry.HasRigidbody2D)
                {
                    Rigidbody2D rb = ResolveByGlobalObjectId<Rigidbody2D>(entry.RigidbodyGlobalIdString) ?? go.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
                        if (!Mathf.Approximately(rb.gravityScale, entry.GravityScale))
                            lines.Add($"{go.name}.GravityScale: {rb.gravityScale:0.###} \u2192 {entry.GravityScale:0.###}");
#if UNITY_6000_0_OR_NEWER
                        float curDamp = rb.linearDamping;
#else
                        float curDamp = rb.drag;
#endif
                        if (!Mathf.Approximately(curDamp, entry.LinearDamping))
                            lines.Add($"{go.name}.LinearDamping: {curDamp:0.###} \u2192 {entry.LinearDamping:0.###}");
                        if (!Mathf.Approximately(rb.mass, entry.Mass))
                            lines.Add($"{go.name}.Mass: {rb.mass:0.###} \u2192 {entry.Mass:0.###}");
                    }
                }

                if (entry.HasKinematics)
                {
                    var kpc = ResolveByGlobalObjectId<KickstartPlayerController2D>(entry.KickstartControllerGlobalIdString)
                        ?? go.GetComponent<KickstartPlayerController2D>();
                    if (kpc != null)
                    {
                        if (!Mathf.Approximately(kpc.MoveSpeed, entry.MoveSpeed))
                            lines.Add($"{go.name}.MoveSpeed: {kpc.MoveSpeed:0.###} \u2192 {entry.MoveSpeed:0.###}");
                        if (!Mathf.Approximately(kpc.JumpDistance, entry.JumpDistance))
                            lines.Add($"{go.name}.JumpDistance: {kpc.JumpDistance:0.###} \u2192 {entry.JumpDistance:0.###}");
                    }
                }

                if (entry.CustomComponents != null)
                {
                    for (int c = 0; c < entry.CustomComponents.Count; c++)
                    {
                        var cc = entry.CustomComponents[c];
                        MonoBehaviour mb = ResolveByGlobalObjectId<MonoBehaviour>(cc.ComponentGlobalIdString);
                        if (mb == null) continue;

                        using (var so = new SerializedObject(mb))
                        {
                            for (int f = 0; f < cc.FloatFields.Count; f++)
                            {
                                var fld = cc.FloatFields[f];
                                SerializedProperty sp = so.FindProperty(fld.PropertyPath);
                                if (sp != null && sp.propertyType == SerializedPropertyType.Float &&
                                    !Mathf.Approximately(sp.floatValue, fld.Value))
                                {
                                    lines.Add($"{go.name}.{cc.TypeName}.{fld.DisplayName}: {sp.floatValue:0.###} \u2192 {fld.Value:0.###}");
                                }
                            }
                        }
                    }
                }
            }

            if (lines.Count == 0 && bundle.Objects.Count > 0)
            {
                lines.Add("All captured properties already match current Edit-Mode values.");
            }
            return lines;
        }

        public static bool ApplyPlayModeTweaks(out int appliedObjects, out string statusMessage)
        {
            appliedObjects = 0;
            if (Application.isPlaying)
            {
                statusMessage = "Exit Play Mode before applying saved tweaks.";
                return false;
            }

            PlayModeTweaksBundle bundle = GetSavedTweaksBundle();
            if (bundle == null || bundle.Objects == null || bundle.Objects.Count == 0)
            {
                statusMessage = "No saved Play-Mode tweaks found in SessionState.";
                return false;
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Kickstart2D: Apply Play-Mode Tweaks");

            for (int i = 0; i < bundle.Objects.Count; i++)
            {
                CapturedObjectTweaks entry = bundle.Objects[i];
                GameObject go = ResolveByGlobalObjectId<GameObject>(entry.TargetGlobalIdString);
                if (go == null) continue;

                bool touchedObject = false;

                if (entry.HasRigidbody2D)
                {
                    Rigidbody2D rb = ResolveByGlobalObjectId<Rigidbody2D>(entry.RigidbodyGlobalIdString) ?? go.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
                        Undo.RecordObject(rb, "Apply Rigidbody2D Play-Mode Tweaks");
                        using (var so = new SerializedObject(rb))
                        {
                            SetFloatPropertyIfPresent(so, "m_Mass", entry.Mass);
                            SetFloatPropertyIfPresent(so, "m_GravityScale", entry.GravityScale);
                            SetFloatPropertyIfPresent(so, "m_LinearDamping", entry.LinearDamping);
                            SetFloatPropertyIfPresent(so, "m_Drag", entry.LinearDamping);
                            SerializedProperty bodyProp = so.FindProperty("m_BodyType");
                            if (bodyProp != null) bodyProp.intValue = (int)entry.BodyType;
                            so.ApplyModifiedProperties();
                        }
                        EditorUtility.SetDirty(rb);
                        if (PrefabUtility.IsPartOfPrefabInstance(rb))
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(rb);
                        }
                        touchedObject = true;
                    }
                }

                if (entry.HasKinematics)
                {
                    var kpc = ResolveByGlobalObjectId<KickstartPlayerController2D>(entry.KickstartControllerGlobalIdString)
                        ?? go.GetComponent<KickstartPlayerController2D>();
                    if (kpc != null)
                    {
                        Undo.RecordObject(kpc, "Apply KickstartPlayerController2D Tweaks");
                        using (var so = new SerializedObject(kpc))
                        {
                            SetFloatPropertyIfPresent(so, "moveSpeed", entry.MoveSpeed);
                            SetFloatPropertyIfPresent(so, "jumpDistance", entry.JumpDistance);
                            SetFloatPropertyIfPresent(so, "jumpForce", entry.JumpForce);
                            so.ApplyModifiedProperties();
                        }
                        kpc.SetKinematics(entry.MoveSpeed, entry.JumpForce, entry.JumpDistance);
                        EditorUtility.SetDirty(kpc);
                        if (PrefabUtility.IsPartOfPrefabInstance(kpc))
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(kpc);
                        }
                        touchedObject = true;
                    }
                }

                if (entry.CustomComponents != null)
                {
                    for (int c = 0; c < entry.CustomComponents.Count; c++)
                    {
                        var cc = entry.CustomComponents[c];
                        MonoBehaviour mb = ResolveByGlobalObjectId<MonoBehaviour>(cc.ComponentGlobalIdString);
                        if (mb == null || cc.FloatFields == null || cc.FloatFields.Count == 0) continue;

                        Undo.RecordObject(mb, "Apply Custom Script Play-Mode Tweaks");
                        using (var so = new SerializedObject(mb))
                        {
                            for (int f = 0; f < cc.FloatFields.Count; f++)
                            {
                                SerializedProperty sp = so.FindProperty(cc.FloatFields[f].PropertyPath);
                                if (sp != null && sp.propertyType == SerializedPropertyType.Float)
                                {
                                    sp.floatValue = cc.FloatFields[f].Value;
                                }
                            }
                            so.ApplyModifiedProperties();
                        }
                        EditorUtility.SetDirty(mb);
                        if (PrefabUtility.IsPartOfPrefabInstance(mb))
                        {
                            PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                        }
                        touchedObject = true;
                    }
                }

                if (touchedObject)
                {
                    EditorUtility.SetDirty(go);
                    if (PrefabUtility.IsPartOfPrefabInstance(go))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                    }
                    appliedObjects++;
                }
            }

            Undo.CollapseUndoOperations(undoGroup);
            ClearSavedTweaks();

            statusMessage = appliedObjects > 0
                ? $"Applied Play-Mode tweaks to {appliedObjects} object(s) (Undo-safe, Prefab overrides recorded)."
                : "No matching objects could be resolved in the current scene.";
            return appliedObjects > 0;
        }

        private static void SetFloatPropertyIfPresent(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
            }
        }

        private static T ResolveByGlobalObjectId<T>(string gidStr) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(gidStr)) return null;
            if (!GlobalObjectId.TryParse(gidStr, out GlobalObjectId gid)) return null;
            return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as T;
        }

        // Backward-compatible wrappers for existing internal callers if any
        public static bool TakeSnapshot(GameObject target)
        {
            return CapturePlayModeTweaks(target != null ? new[] { target } : null, out _, out _, out _);
        }

        public static bool HasSavedSnapshot() => HasSavedTweaks();
        public static void ClearSavedSnapshot() => ClearSavedTweaks();
    }
}
