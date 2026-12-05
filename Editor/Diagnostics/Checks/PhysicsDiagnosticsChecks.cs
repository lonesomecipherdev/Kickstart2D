using System;
using System.Collections.Generic;
using LonesomeCipher.Kickstart2D.Runtime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class PlatformEffectorColliderCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-001";

        public string Id => CheckId;
        public string Title => "PlatformEffector2D Not Used By Collider2D";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;

                var effector = go.GetComponent<PlatformEffector2D>();
                if (effector == null || !effector.enabled) continue;

                Collider2D[] cols = go.GetComponents<Collider2D>();
                if (cols.Length == 0) continue;

                bool hasAnyUsedByEffector = false;
                Collider2D firstNonTrigger = null;
                for (int c = 0; c < cols.Length; c++)
                {
                    Collider2D col = cols[c];
                    if (col == null || !col.enabled) continue;
                    if (col.usedByEffector)
                    {
                        hasAnyUsedByEffector = true;
                        break;
                    }
                    if (!col.isTrigger && firstNonTrigger == null)
                    {
                        firstNonTrigger = col;
                    }
                }

                if (hasAnyUsedByEffector || firstNonTrigger == null) continue;

                Collider2D targetCol = firstNonTrigger;
                string key = ScanContext.GetStableObjectKey(targetCol);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "PlatformEffector2D Ignored by Collider2D",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Error,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"PlatformEffector2D on '{go.name}' has no effect because {targetCol.GetType().Name}.usedByEffector is false.",
                    HowToFix = $"How to fix: Enable Used By Effector on {targetCol.GetType().Name} ('{go.name}') so one-way platform behavior activates.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = new DelegateFix(
                        FixSafety.Safe,
                        f => $"Enable usedByEffector on {targetCol.GetType().Name} ('{go.name}').",
                        f =>
                        {
                            if (targetCol == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                            Undo.RecordObject(targetCol, "Enable Collider2D usedByEffector");
                            targetCol.usedByEffector = true;
                            EditorUtility.SetDirty(targetCol);
                            return true;
                        })
                });
            }

            return results;
        }
    }

    public sealed class CharacterRigidbodyNotSimulatedCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-002";

        public string Id => CheckId;
        public string Title => "Character Rigidbody2D Not Simulated";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.Rigidbodies2D.Count; i++)
            {
                Rigidbody2D rb = ctx.Rigidbodies2D[i];
                if (rb == null || rb.simulated) continue;
                GameObject go = rb.gameObject;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;

                if (!IsCharacterObject(go, rb)) continue;

                string key = ScanContext.GetStableObjectKey(rb);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Character Rigidbody2D Simulated Disabled",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"Character '{go.name}' has Rigidbody2D.simulated = false, so gravity and 2D collisions will not run.",
                    HowToFix = $"How to fix: Enable Simulated on '{go.name}' Rigidbody2D so physics movement and collisions run.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Enable Rigidbody2D.simulated on '{go.name}'.",
                        f =>
                        {
                            if (rb == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                            Undo.RecordObject(rb, "Enable Rigidbody2D Simulated");
                            rb.simulated = true;
                            EditorUtility.SetDirty(rb);
                            return true;
                        })
                });
            }

            return results;
        }

        private static bool IsCharacterObject(GameObject go, Rigidbody2D rb)
        {
            if (go.CompareTag("Player")) return true;
            if (go.GetComponent<IKickstartPlayer>() != null) return true;
            if (go.GetComponent<KickstartPatrolEnemy2D>() != null) return true;
            return rb.bodyType == RigidbodyType2D.Dynamic &&
                   go.GetComponent<Animator>() != null &&
                   go.GetComponent<Collider2D>() != null;
        }
    }

    public sealed class Mixed2DAnd3DPhysicsCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-003";

        public string Id => CheckId;
        public string Title => "Mixed 2D and 3D Physics Components";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null) continue;

                bool has2DOnSelf = go.GetComponent<Collider2D>() != null || go.GetComponent<Rigidbody2D>() != null;
                Collider col3D = go.GetComponent<Collider>();
                Rigidbody rb3D = go.GetComponent<Rigidbody>();
                bool has3DOnSelf = col3D != null || rb3D != null;

                bool sameGoMismatch = has2DOnSelf && has3DOnSelf;
                bool child3DUnderRb2D = !sameGoMismatch && col3D != null && go.GetComponentInParent<Rigidbody2D>(true) != null;
                bool child2DUnderRb3D = !sameGoMismatch && go.GetComponent<Collider2D>() != null && go.GetComponentInParent<Rigidbody>(true) != null;

                if (!sameGoMismatch && !child3DUnderRb2D && !child2DUnderRb3D) continue;

                string evidence;
                if (sameGoMismatch)
                {
                    string comp3DName = col3D != null && rb3D != null
                        ? $"{col3D.GetType().Name} and Rigidbody"
                        : (col3D != null ? col3D.GetType().Name : "Rigidbody");
                    evidence = $"'{go.name}' mixes 3D {comp3DName} with 2D physics components, which never interact in Physics2D.";
                }
                else if (child3DUnderRb2D)
                {
                    evidence = $"'{go.name}' has 3D {col3D.GetType().Name} beneath a parent Rigidbody2D, which will not interact in Physics2D.";
                }
                else
                {
                    evidence = $"'{go.name}' has a 2D Collider2D beneath a parent 3D Rigidbody, which will not interact in Physics2D.";
                }

                string key = ScanContext.GetStableObjectKey(go);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "3D Physics on 2D Object",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Error,
                    Confidence = Confidence.Deterministic,
                    Evidence = evidence,
                    HowToFix = "How to fix: Remove the 3D Collider/Rigidbody so 2D physics callbacks and collisions work reliably.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            return results;
        }
    }

    public sealed class Physics2DScriptSimulationModeCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-004";

        public string Id => CheckId;
        public string Title => "Physics2D Script Simulation Mode Without Simulate Call";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            if (Physics2D.simulationMode != SimulationMode2D.Script) return results;

            var scripts = ctx.GetUserMonoScripts();
            for (int i = 0; i < scripts.Count; i++)
            {
                MonoScript ms = scripts[i];
                if (ms == null) continue;
                string text = ms.text;
                if (!string.IsNullOrEmpty(text) && text.IndexOf("Physics2D.Simulate", StringComparison.Ordinal) >= 0)
                {
                    return results;
                }
            }

            const string key = "ProjectSettings::Physics2D.SimulationMode";
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Physics2D Simulation Mode Is Script",
                Category = ScanContext.CategoryPhysics,
                Severity = Severity.Error,
                Confidence = Confidence.Deterministic,
                Evidence = "Physics2D.simulationMode is set to Script, but no script in Assets/ calls Physics2D.Simulate(), freezing all 2D physics.",
                HowToFix = "How to fix: Switch Project Settings -> Physics 2D -> Simulation Mode back to Fixed Update so physics advances automatically.",
                TargetObject = LoadPhysics2DSettingsAsset(),
                IgnoreKey = key,
                Fix = new DelegateFix(
                    FixSafety.Review,
                    f => "Set Physics2D.simulationMode to SimulationMode2D.FixedUpdate.",
                    f =>
                    {
                        if (Application.isPlaying) return false;
                        UnityEngine.Object settingsAsset = LoadPhysics2DSettingsAsset();
                        if (settingsAsset != null)
                        {
                            Undo.RecordObject(settingsAsset, "Set Physics2D Simulation Mode to FixedUpdate");
                        }
                        Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
                        if (settingsAsset != null)
                        {
                            EditorUtility.SetDirty(settingsAsset);
                        }
                        return true;
                    })
            });

            return results;
        }

        private static UnityEngine.Object LoadPhysics2DSettingsAsset()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset");
            return assets != null && assets.Length > 0 ? assets[0] : null;
        }
    }

    public sealed class PlayerInterpolationWithCameraFollowCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-005";

        public string Id => CheckId;
        public string Title => "Player Rigidbody2D Missing Interpolation";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            for (int i = 0; i < ctx.Rigidbodies2D.Count; i++)
            {
                Rigidbody2D rb = ctx.Rigidbodies2D[i];
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;
                if (rb.bodyType != RigidbodyType2D.Dynamic || rb.interpolation != RigidbodyInterpolation2D.None) continue;

                GameObject go = rb.gameObject;
                if (!go.CompareTag("Player") && go.GetComponent<IKickstartPlayer>() == null) continue;

                if (!IsFollowedByCamera(ctx, go)) continue;

                string key = ScanContext.GetStableObjectKey(rb);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Player Rigidbody2D Interpolation Is None",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"Dynamic player '{go.name}' has Rigidbody2D.interpolation = None while followed by a camera, causing sub-step jitter.",
                    HowToFix = $"How to fix: Set Rigidbody2D -> Interpolate to Interpolate on '{go.name}' for smooth motion between physics steps.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Set '{go.name}' Rigidbody2D.interpolation to Interpolate.",
                        f =>
                        {
                            if (rb == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                            Undo.RecordObject(rb, "Set Player Rigidbody2D Interpolate");
                            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                            EditorUtility.SetDirty(rb);
                            return true;
                        })
                });
            }

            return results;
        }

        private static bool IsFollowedByCamera(ScanContext ctx, GameObject player)
        {
            if (ctx.MainCamera != null && ctx.MainCamera.transform.IsChildOf(player.transform))
            {
                return true;
            }

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;

                var follow2D = go.GetComponent<KickstartCameraFollow2D>();
                if (follow2D != null && follow2D.enabled)
                {
                    return true;
                }

                if (go.GetComponent<Camera>() == null &&
                    go.GetComponent("CinemachineCamera") == null &&
                    go.GetComponent("CinemachineVirtualCamera") == null)
                {
                    continue;
                }

                var behaviours = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviours.Length; b++)
                {
                    MonoBehaviour beh = behaviours[b];
                    if (beh == null || !beh.enabled) continue;
                    using (var so = new SerializedObject(beh))
                    {
                        SerializedProperty prop = so.GetIterator();
                        bool enter = true;
                        while (prop.NextVisible(enter))
                        {
                            enter = true;
                            if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;
                            UnityEngine.Object refObj = prop.objectReferenceValue;
                            if (refObj == player || refObj == player.transform)
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }
    }

    public sealed class PlayerMovementAxisFrozenCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-006";

        public string Id => CheckId;
        public string Title => "Player Movement Axis Frozen";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.Rigidbodies2D.Count; i++)
            {
                Rigidbody2D rb = ctx.Rigidbodies2D[i];
                if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) continue;

                GameObject go = rb.gameObject;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;
                if (!go.CompareTag("Player") && go.GetComponent<KickstartPlayerController2D>() == null) continue;
                if ((rb.constraints & RigidbodyConstraints2D.FreezePositionX) == 0) continue;

                string key = ScanContext.GetStableObjectKey(rb);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Player Movement Axis Frozen",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"'{go.name}' Rigidbody2D has Freeze Position X enabled, preventing horizontal movement.",
                    HowToFix = "How to fix: Uncheck Freeze Position X under Rigidbody2D -> Constraints.",
                    TargetObject = go,
                    IgnoreKey = key,
                    PrimaryFixButtonText = "Unfreeze X",
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Clear FreezePositionX constraint on '{go.name}' while preserving FreezeRotation.",
                        f =>
                        {
                            if (rb == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                            Undo.RecordObject(rb, "Unfreeze Player Rigidbody2D X");
                            rb.constraints &= ~RigidbodyConstraints2D.FreezePositionX;
                            EditorUtility.SetDirty(rb);
                            if (PrefabUtility.IsPartOfPrefabInstance(rb))
                            {
                                PrefabUtility.RecordPrefabInstancePropertyModifications(rb);
                            }
                            return true;
                        })
                });
            }

            return results;
        }
    }

    public sealed class PlayModeTimeScaleFrozenCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-007";

        public string Id => CheckId;
        public string Title => "Play Mode Time Scale Frozen";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            return EvaluateTimeScale(EditorApplication.isPlaying, Time.timeScale);
        }

        public static List<Finding> EvaluateTimeScale(bool isPlaying, float timeScale)
        {
            var results = new List<Finding>();
            if (!isPlaying || !Mathf.Approximately(timeScale, 0f)) return results;

            const string key = "PlayMode::TimeScaleZero";
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Play Mode Time Scale Is 0 (Paused)",
                Category = ScanContext.CategoryPhysics,
                Severity = Severity.Warning,
                Confidence = Confidence.Deterministic,
                Evidence = "Time.timeScale is 0, so physics and movement will not advance.",
                HowToFix = "How to fix: Click Reset to 1.0x or check scripts setting Time.timeScale = 0f.",
                TargetObject = null,
                IgnoreKey = key,
                PrimaryFixButtonText = "Reset to 1.0x",
                Fix = new DelegateFix(
                    FixSafety.Safe,
                    f => "Reset Time.timeScale to 1.0f.",
                    f =>
                    {
                        Time.timeScale = 1.0f;
                        return true;
                    })
            });

            return results;
        }
    }

    public sealed class DynamicRigidbodyAnimatorConflictCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-008";

        public string Id => CheckId;
        public string Title => "Dynamic Rigidbody2D Driven by Animator";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.Rigidbodies2D.Count; i++)
            {
                Rigidbody2D rb = ctx.Rigidbodies2D[i];
                if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) continue;

                GameObject go = rb.gameObject;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;

                Animator anim = go.GetComponent<Animator>();
                if (anim == null || !anim.enabled || anim.runtimeAnimatorController == null) continue;

                if (!ControllerAnimatesRootTransform(anim.runtimeAnimatorController, out string clipName)) continue;

                string key = ScanContext.GetStableObjectKey(rb);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Dynamic Rigidbody2D Fighting Animator",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"Dynamic Rigidbody2D on '{go.name}' is paired with Animator clip '{clipName}' animating root Transform position/rotation every frame.",
                    HowToFix = "How to fix: Set Rigidbody2D to Kinematic (with Animator Update Mode = Fixed) for animated platforms/bosses, or drive motion via Rigidbody2D.linearVelocity instead of keyframing Transform position.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            return results;
        }

        private static bool ControllerAnimatesRootTransform(RuntimeAnimatorController runtimeCtrl, out string offendingClipName)
        {
            offendingClipName = string.Empty;
            if (runtimeCtrl == null) return false;

            AnimationClip[] clips = runtimeCtrl.animationClips;
            if (clips == null) return false;

            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                for (int b = 0; b < bindings.Length; b++)
                {
                    EditorCurveBinding binding = bindings[b];
                    if (!string.IsNullOrEmpty(binding.path)) continue;
                    if (binding.type != typeof(Transform)) continue;

                    if (binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal) ||
                        binding.propertyName.StartsWith("localEulerAnglesRaw", StringComparison.Ordinal))
                    {
                        offendingClipName = clip.name;
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public sealed class PlayerSpawnTrapCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-009";

        public string Id => CheckId;
        public string Title => "Player Spawn Embedded or Over Void";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            GameObject player = ResolvePlayerTarget(ctx);
            if (player == null || !player.activeInHierarchy || player.scene != ctx.ActiveScene) return results;

            Collider2D playerCol = GetFirstSolidCollider(player);
            if (playerCol == null) return results;

            Physics2D.SyncTransforms();

            // 1. Embedded inside static/kinematic solid wall or floor
            for (int i = 0; i < ctx.Colliders2D.Count; i++)
            {
                Collider2D solid = ctx.Colliders2D[i];
                if (!IsValidSolidObstacle(solid, player.transform)) continue;

                ColliderDistance2D dist = playerCol.Distance(solid);
                if (dist.isValid && dist.isOverlapped && dist.distance < -0.05f)
                {
                    string embedKey = $"{ScanContext.GetStableObjectKey(player)}::Embedded::{ScanContext.GetStableObjectKey(solid)}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{embedKey}",
                        CheckId = CheckId,
                        Title = $"Player Spawn Embedded Inside '{solid.name}'",
                        Category = ScanContext.CategoryPhysics,
                        Severity = Severity.Warning,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"'{player.name}' Collider2D overlaps '{solid.name}' by {-dist.distance:0.00}u at spawn and may get stuck.",
                        HowToFix = $"How to fix: Move '{player.name}' clear of '{solid.name}' (or use GameObject -> Kickstart2D -> Utilities -> Drop to Ground).",
                        TargetObject = player,
                        IgnoreKey = embedKey,
                        Fix = null
                    });
                    break;
                }
            }

            // 2. Over infinite void (no solid ground anywhere within 100u below)
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic && rb.gravityScale > 0f)
            {
                Bounds pb = playerCol.bounds;
                Vector2 castOrigin = new Vector2(pb.center.x, pb.min.y + 0.02f);
                Vector2 castSize = new Vector2(Mathf.Max(0.1f, pb.size.x * 0.8f), 0.05f);
                RaycastHit2D[] hits = Physics2D.BoxCastAll(castOrigin, castSize, 0f, Vector2.down, 100f);

                bool hasGroundBelow = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider2D hitCol = hits[i].collider;
                    if (hitCol == null || !hitCol.enabled || hitCol.isTrigger) continue;
                    if (hitCol.transform.IsChildOf(player.transform) || player.transform.IsChildOf(hitCol.transform)) continue;
                    hasGroundBelow = true;
                    break;
                }

                if (!hasGroundBelow)
                {
                    string voidKey = $"{ScanContext.GetStableObjectKey(player)}::Void";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{voidKey}",
                        CheckId = CheckId,
                        Title = $"No Ground Beneath '{player.name}' (Will Fall Forever)",
                        Category = ScanContext.CategoryPhysics,
                        Severity = Severity.Warning,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"Dynamic player '{player.name}' has gravityScale={rb.gravityScale:0.##} and zero solid colliders within 100u below.",
                        HowToFix = $"How to fix: Place a ground collider beneath '{player.name}' or move '{player.name}' over solid terrain.",
                        TargetObject = player,
                        IgnoreKey = voidKey,
                        Fix = null
                    });
                }
            }

            return results;
        }

        private static GameObject ResolvePlayerTarget(ScanContext ctx)
        {
            if (ctx.SpawnCheckPlayer != null && ctx.SpawnCheckPlayer.activeInHierarchy && ctx.SpawnCheckPlayer.scene == ctx.ActiveScene)
            {
                return ctx.SpawnCheckPlayer;
            }

            GameObject fallbackTagged = null;
            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;

                if (go.GetComponent<IKickstartPlayer>() != null && go.CompareTag("Player"))
                {
                    return go;
                }

                if (fallbackTagged == null && go.CompareTag("Player") && GetFirstSolidCollider(go) != null && go.GetComponent<Canvas>() == null)
                {
                    fallbackTagged = go;
                }
            }
            return fallbackTagged;
        }

        private static Collider2D GetFirstSolidCollider(GameObject go)
        {
            if (go == null) return null;
            var cols = go.GetComponentsInChildren<Collider2D>(false);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                {
                    return cols[i];
                }
            }
            return null;
        }

        internal static bool IsValidSolidObstacle(Collider2D col, Transform ignoreRootHierarchy)
        {
            if (col == null || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy) return false;
            if (ignoreRootHierarchy != null && (col.transform.IsChildOf(ignoreRootHierarchy) || ignoreRootHierarchy.IsChildOf(col.transform)))
            {
                return false;
            }
            if (col.GetComponent<PlatformEffector2D>() != null) return false;
            if (col is TilemapCollider2D tc &&
#if UNITY_6000_0_OR_NEWER
                tc.compositeOperation != Collider2D.CompositeOperation.None &&
#else
                tc.usedByComposite &&
#endif
                tc.GetComponent<CompositeCollider2D>() != null)
            {
                return false;
            }

            Rigidbody2D attached = col.attachedRigidbody;
            return attached == null || attached.bodyType != RigidbodyType2D.Dynamic;
        }
    }

    public sealed class BuriedTriggerColliderCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-PHYS-010";

        public string Id => CheckId;
        public string Title => "Trigger Buried Inside Solid Collider";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            Physics2D.SyncTransforms();

            var triggers = new List<Collider2D>();
            var solids = new List<Collider2D>();
            for (int i = 0; i < ctx.Colliders2D.Count; i++)
            {
                Collider2D col = ctx.Colliders2D[i];
                if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

                if (col.isTrigger)
                {
                    triggers.Add(col);
                }
                else if (PlayerSpawnTrapCheck.IsValidSolidObstacle(col, null))
                {
                    solids.Add(col);
                }
            }

            if (triggers.Count == 0 || solids.Count == 0) return results;

            for (int t = 0; t < triggers.Count; t++)
            {
                Collider2D trigger = triggers[t];
                Bounds tb = trigger.bounds;
                Vector3 tMin = new Vector3(tb.min.x, tb.min.y, 0f);
                Vector3 tMax = new Vector3(tb.max.x, tb.max.y, 0f);

                for (int s = 0; s < solids.Count; s++)
                {
                    Collider2D solid = solids[s];
                    if (trigger.transform.root == solid.transform.root) continue;

                    Bounds sb = solid.bounds;
                    Bounds flatSolid = new Bounds(
                        new Vector3(sb.center.x, sb.center.y, 0f),
                        new Vector3(Mathf.Max(0f, sb.size.x - 0.02f), Mathf.Max(0f, sb.size.y - 0.02f), 1f));

                    if (flatSolid.Contains(tMin) && flatSolid.Contains(tMax))
                    {
                        string key = $"{ScanContext.GetStableObjectKey(trigger)}::Buried::{ScanContext.GetStableObjectKey(solid)}";
                        results.Add(new Finding
                        {
                            Id = $"{CheckId}::{key}",
                            CheckId = CheckId,
                            Title = $"Trigger Buried Inside '{solid.name}'",
                            Category = ScanContext.CategoryPhysics,
                            Severity = Severity.Warning,
                            Confidence = Confidence.Deterministic,
                            Evidence = $"Trigger '{trigger.name}' is completely buried inside solid collider '{solid.name}' and cannot be reached.",
                            HowToFix = $"How to fix: Move '{trigger.name}' outside '{solid.name}' or adjust the solid collider so players can reach it.",
                            TargetObject = trigger.gameObject,
                            IgnoreKey = key,
                            Fix = null
                        });
                        break;
                    }
                }
            }

            return results;
        }
    }
}
