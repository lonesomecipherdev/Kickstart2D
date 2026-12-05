using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Tilemaps;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class OptInSpawnDistanceCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-SPAWN-001";

        public string Id => CheckId;
        public string Title => "Opt-In Spawn Clearance Check";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            GameObject player = ctx.SpawnCheckPlayer;
            if (player == null || !player.activeInHierarchy || player.scene != ctx.ActiveScene)
            {
                return results;
            }

            Physics2D.SyncTransforms();
            for (int i = 0; i < ctx.Colliders2D.Count; i++)
            {
                if (ctx.Colliders2D[i] is CompositeCollider2D comp && comp.enabled && comp.gameObject.activeInHierarchy)
                {
                    comp.GenerateGeometry();
                }
            }

            Collider2D playerCol = null;
            var playerCols = player.GetComponentsInChildren<Collider2D>(false);
            for (int i = 0; i < playerCols.Length; i++)
            {
                if (playerCols[i] != null && playerCols[i].enabled && !playerCols[i].isTrigger)
                {
                    playerCol = playerCols[i];
                    break;
                }
            }

            Vector2 rayOrigin;
            float bestGap = float.PositiveInfinity;
            Collider2D nearestBelow = null;
            Collider2D overlapping = null;

            if (playerCol != null)
            {
                Bounds pb = playerCol.bounds;
                rayOrigin = new Vector2(pb.center.x, pb.min.y);

                for (int i = 0; i < ctx.Colliders2D.Count; i++)
                {
                    Collider2D other = ctx.Colliders2D[i];
                    if (other == null || !other.enabled || other.isTrigger || !other.gameObject.activeInHierarchy) continue;
                    if (other.transform.IsChildOf(player.transform) || player.transform.IsChildOf(other.transform)) continue;

                    Bounds ob = other.bounds;
                    if (ob.max.x < pb.min.x || ob.min.x > pb.max.x) continue;

                    if (ob.Intersects(pb))
                    {
                        overlapping = other;
                        break;
                    }

                    if (ob.max.y <= pb.min.y + 0.001f)
                    {
                        float gap = Mathf.Max(0f, pb.min.y - ob.max.y);
                        if (gap < bestGap)
                        {
                            bestGap = gap;
                            nearestBelow = other;
                        }
                    }
                }
            }
            else
            {
                rayOrigin = player.transform.position;
                RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 250f);
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider2D hitCol = hits[i].collider;
                    if (hitCol == null || hitCol.isTrigger) continue;
                    if (hitCol.transform.IsChildOf(player.transform)) continue;
                    bestGap = hits[i].distance;
                    nearestBelow = hitCol;
                    break;
                }
            }

            string evidence;
            string howToFix;
            if (overlapping != null)
            {
                evidence = $"'{player.name}' slightly overlaps solid collider '{overlapping.name}' at spawn.";
                howToFix = "Tip: Starting embedded inside a floor collider can cause a sudden upward physics pop on frame 1. Select the player and run GameObject -> Kickstart2D -> Utilities -> Drop to Ground (or nudge Y up slightly) to seat them flush.";
            }
            else if (nearestBelow != null)
            {
                evidence = $"'{player.name}' starts {bestGap:F2}u above '{nearestBelow.name}'.";
                howToFix = "Tip: The player will fall slightly on frame 1 before touching ground. Run GameObject -> Kickstart2D -> Utilities -> Drop to Ground if you want them standing flush at spawn, or Ignore if a drop-in start is intentional.";
            }
            else
            {
                evidence = $"No solid ground collider was found directly below '{player.name}'.";
                howToFix = "Tip: Place a Collider2D floor beneath the player spawn point or move the player over solid terrain so they do not fall forever.";
            }

            string key = ScanContext.GetStableObjectKey(player);
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Spawn Clearance Measurement",
                Category = ScanContext.CategoryPhysics,
                Severity = Severity.Info,
                Confidence = Confidence.Heuristic,
                Evidence = evidence,
                HowToFix = howToFix,
                TargetObject = player,
                IgnoreKey = key,
                Fix = null
            });

            return results;
        }
    }

    public sealed class SpriteSameOrderOverlapHintCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-001";

        public string Id => CheckId;
        public string Title => "Same-Layer & Order Sprite Overlaps";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            var active = new List<SpriteRenderer>(ctx.SpriteRenderers.Count);
            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr != null && sr.enabled && sr.sprite != null && sr.gameObject.activeInHierarchy)
                {
                    active.Add(sr);
                }
            }

            int reported = 0;
            for (int i = 0; i < active.Count && reported < 25; i++)
            {
                SpriteRenderer a = active[i];
                Bounds ba = a.bounds;
                for (int j = i + 1; j < active.Count; j++)
                {
                    SpriteRenderer b = active[j];
                    if (a.sortingLayerID != b.sortingLayerID || a.sortingOrder != b.sortingOrder) continue;

                    Bounds bb = b.bounds;
                    bool overlapX = ba.min.x < bb.max.x - 0.01f && ba.max.x > bb.min.x + 0.01f;
                    bool overlapY = ba.min.y < bb.max.y - 0.01f && ba.max.y > bb.min.y + 0.01f;
                    if (!overlapX || !overlapY) continue;

                    string key = $"{ScanContext.GetStableObjectKey(a)}|{ScanContext.GetStableObjectKey(b)}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Overlapping Sprites Share Sorting Order",
                        Category = ScanContext.CategoryRendering,
                        Severity = Severity.Info,
                        Confidence = Confidence.Heuristic,
                        Evidence = $"'{a.name}' and '{b.name}' overlap on Sorting Layer '{a.sortingLayerName}' with identical Order {a.sortingOrder}.",
                        HowToFix = "Tip: Overlapping sprites with the exact same Sorting Layer and Order in Layer can flicker or swap draw order unpredictably. Change Order in Layer by +1 or -1 on one sprite.",
                        TargetObject = a.gameObject,
                        IgnoreKey = key,
                        Fix = null
                    });
                    reported++;
                    break;
                }
            }

            return results;
        }
    }

    public sealed class ZDriftHintCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-002";

        public string Id => CheckId;
        public string Title => "Non-Zero 2D Z Position";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            var seen = new HashSet<GameObject>();
            var offPlaneObjects = new List<GameObject>();
            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                if (Mathf.Abs(sr.transform.position.z) <= 0.01f) continue;
                if (!seen.Add(sr.gameObject)) continue;
                offPlaneObjects.Add(sr.gameObject);
            }

            if (offPlaneObjects.Count == 0) return results;

            int previewCount = Mathf.Min(3, offPlaneObjects.Count);
            var previewParts = new List<string>(previewCount);
            var targetObjs = new UnityEngine.Object[offPlaneObjects.Count];
            for (int i = 0; i < offPlaneObjects.Count; i++)
            {
                GameObject go = offPlaneObjects[i];
                targetObjs[i] = go;
                if (i < previewCount)
                {
                    previewParts.Add($"'{go.name}' (Z = {go.transform.position.z:0.##})");
                }
            }

            int extra = offPlaneObjects.Count - previewCount;
            string extraSuffix = extra > 0 ? $" (+{extra} more)" : string.Empty;
            string title = offPlaneObjects.Count == 1
                ? "2D Object Off the Z = 0 Plane (1 object)"
                : $"2D Objects Off the Z = 0 Plane ({offPlaneObjects.Count} objects)";
            string evidence = $"{string.Join(", ", previewParts)}{extraSuffix}.";
            const string groupedKey = "ActiveScene::GroupedZDrift";

            results.Add(new Finding
            {
                Id = $"{CheckId}::{groupedKey}",
                CheckId = CheckId,
                Title = title,
                Category = ScanContext.CategoryRendering,
                Severity = Severity.Info,
                Confidence = Confidence.Heuristic,
                Evidence = evidence,
                HowToFix = "Tip: In 2D games, draw order is usually controlled with Sorting Layer and Order in Layer rather than Z depth\u2014off-plane Z values can cause lighting, shadow, or camera-clipping surprises. Use GameObject -> Kickstart2D -> Utilities -> Flatten 2D Drift if unintentional, or click Ignore if you use Z for parallax.",
                TargetObject = offPlaneObjects[0],
                TargetObjects = targetObjs,
                IgnoreKey = groupedKey,
                Fix = null
            });

            return results;
        }
    }

    public sealed class AnimatorConditionalExitTimeHintCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-003";

        public string Id => CheckId;
        public string Title => "Animator HasExitTime on Conditional Transitions";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            var checkedControllers = new HashSet<AnimatorController>();
            for (int i = 0; i < ctx.Animators.Count; i++)
            {
                Animator anim = ctx.Animators[i];
                if (anim == null || !anim.enabled) continue;
                if (!(anim.runtimeAnimatorController is AnimatorController ctrl)) continue;
                if (!checkedControllers.Add(ctrl)) continue;

                for (int l = 0; l < ctrl.layers.Length; l++)
                {
                    var sm = ctrl.layers[l].stateMachine;
                    if (sm == null) continue;
                    ScanStateMachine(ctrl, sm, results);
                }
            }

            return results;
        }

        private static void ScanStateMachine(AnimatorController ctrl, AnimatorStateMachine sm, List<Finding> results)
        {
            foreach (var childState in sm.states)
            {
                AnimatorState st = childState.state;
                if (st == null) continue;
                foreach (var tr in st.transitions)
                {
                    if (tr != null && tr.hasExitTime && tr.conditions != null && tr.conditions.Length > 0)
                    {
                        string dest = tr.destinationState != null ? tr.destinationState.name : "Exit";
                        string key = $"{ScanContext.GetStableObjectKey(ctrl)}::{st.name}->{dest}";
                        results.Add(new Finding
                        {
                            Id = $"{CheckId}::{key}",
                            CheckId = CheckId,
                            Title = "Has Exit Time on Conditional Transition",
                            Category = ScanContext.CategoryCodeAndAssets,
                            Severity = Severity.Info,
                            Confidence = Confidence.Heuristic,
                            Evidence = $"Transition '{st.name} -> {dest}' in '{ctrl.name}' uses hasExitTime=true alongside {tr.conditions.Length} condition(s).",
                            HowToFix = "Tip: Has Exit Time waits for the current animation clip to finish before switching states, causing noticeable input lag. Uncheck Has Exit Time on responsive transitions like Idle -> Jump.",
                            TargetObject = ctrl,
                            AssetPath = AssetDatabase.GetAssetPath(ctrl),
                            IgnoreKey = key,
                            Fix = null
                        });
                    }
                }
            }

            foreach (var sub in sm.stateMachines)
            {
                if (sub.stateMachine != null) ScanStateMachine(ctrl, sub.stateMachine, results);
            }
        }
    }

    public sealed class RigidbodyConstraintsAndCollisionHintCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-004";

        public string Id => CheckId;
        public string Title => "Dynamic Rigidbody2D Constraints & Collision Mode";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.Rigidbodies2D.Count; i++)
            {
                Rigidbody2D rb = ctx.Rigidbodies2D[i];
                if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !rb.gameObject.activeInHierarchy) continue;

                bool missingFreezeZ = (rb.constraints & RigidbodyConstraints2D.FreezeRotation) == 0;
                bool isDiscrete = rb.collisionDetectionMode == CollisionDetectionMode2D.Discrete;
                if (!missingFreezeZ && !isDiscrete) continue;

                string key = ScanContext.GetStableObjectKey(rb);
                string detail = missingFreezeZ && isDiscrete
                    ? "does not freeze Z rotation and uses Discrete collision detection"
                    : (missingFreezeZ ? "does not freeze Z rotation" : "uses Discrete collision detection");

                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Dynamic Rigidbody2D Physics Hint",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Info,
                    Confidence = Confidence.Heuristic,
                    Evidence = $"Dynamic Rigidbody2D on '{rb.name}' {detail}.",
                    HowToFix = "Tip: Without Freeze Rotation Z, 2D characters can tip over on ledges; Discrete detection lets fast bodies tunnel through thin walls. Enable Freeze Rotation Z and Continuous collision on fast Dynamic characters.",
                    TargetObject = rb.gameObject,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            return results;
        }
    }

    public sealed class AudioAndSceneSetupHintsCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-005";

        public string Id => CheckId;
        public string Title => "Audio, Build Settings & Texture Size Hints";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            // spatialBlend > 0.01
            for (int i = 0; i < ctx.AudioSources.Count; i++)
            {
                AudioSource src = ctx.AudioSources[i];
                if (src == null || !src.enabled || !src.gameObject.activeInHierarchy) continue;
                if (src.spatialBlend > 0.01f)
                {
                    string key = ScanContext.GetStableObjectKey(src);
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::Spatial::{key}",
                        CheckId = CheckId,
                        Title = "AudioSource Spatial Blend > 0",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Info,
                        Confidence = Confidence.Heuristic,
                        Evidence = $"AudioSource on '{src.name}' has spatialBlend={src.spatialBlend:0.##}, which can attenuate volume along Z in 2D.",
                        HowToFix = "Tip: A Spatial Blend above 0 treats sound as 3D, making 2D SFX fade or vanish based on camera Z distance. Set Spatial Blend to 0 (2D) unless positional audio is intentional.",
                        TargetObject = src.gameObject,
                        IgnoreKey = $"Spatial::{key}",
                        Fix = null
                    });
                }
            }

            // AudioListener count
            int activeListeners = 0;
            AudioListener firstListener = null;
            for (int i = 0; i < ctx.AudioListeners.Count; i++)
            {
                AudioListener al = ctx.AudioListeners[i];
                if (al != null && al.enabled && al.gameObject.activeInHierarchy)
                {
                    activeListeners++;
                    if (firstListener == null) firstListener = al;
                }
            }
            if (activeListeners != 1)
            {
                string key = "Scene::AudioListenerCount";
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "AudioListener Count Hint",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Info,
                    Confidence = Confidence.Heuristic,
                    Evidence = $"Active scene has {activeListeners} enabled AudioListener(s) (expected 1).",
                    HowToFix = "Tip: 0 AudioListeners means silent audio; multiple active listeners spam Console warnings every frame. Keep exactly one active AudioListener (usually on Main Camera).",
                    TargetObject = firstListener != null ? firstListener.gameObject : null,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            // Scene missing from Build Settings
            string scenePath = ctx.ActiveScene.path;
            if (!string.IsNullOrEmpty(scenePath) && scenePath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                bool inBuild = false;
                var buildScenes = EditorBuildSettings.scenes;
                for (int i = 0; i < buildScenes.Length; i++)
                {
                    if (buildScenes[i].enabled && string.Equals(buildScenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        inBuild = true;
                        break;
                    }
                }

                if (!inBuild)
                {
                    string key = $"BuildSettings::{scenePath}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Scene Missing From Build Settings",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Info,
                        Confidence = Confidence.Heuristic,
                        Evidence = $"Scene '{Path.GetFileName(scenePath)}' is not enabled in Editor Build Settings.",
                        HowToFix = "Tip: Saved scenes not listed in Build Profiles cannot be loaded in exported builds. Open File -> Build Profiles and add the active scene.",
                        TargetObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath),
                        AssetPath = scenePath,
                        IgnoreKey = key,
                        Fix = null
                    });
                }
            }

            // isReadable / > 8 MB textures & negative localScale
            var checkedTex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

                Vector3 ls = sr.transform.localScale;
                if (ls.x < 0f || ls.y < 0f || ls.z < 0f)
                {
                    string key = $"NegScale::{ScanContext.GetStableObjectKey(sr.gameObject)}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Negative Transform Scale on Sprite",
                        Category = ScanContext.CategoryRendering,
                        Severity = Severity.Info,
                        Confidence = Confidence.Heuristic,
                        Evidence = $"'{sr.name}' uses negative localScale ({ls.x:0.##}, {ls.y:0.##}, {ls.z:0.##}).",
                        HowToFix = "Tip: Negative X/Y scales can invert 2D collider or effector behavior. Keep Transform scale positive and use SpriteRenderer Flip X / Flip Y instead.",
                        TargetObject = sr.gameObject,
                        IgnoreKey = key,
                        Fix = null
                    });
                }

                if (sr.sprite == null || sr.sprite.texture == null) continue;
                Texture2D tex = sr.sprite.texture;
                string texPath = AssetDatabase.GetAssetPath(tex);
                if (string.IsNullOrEmpty(texPath) || !texPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (!checkedTex.Add(texPath)) continue;

                bool readable = AssetImporter.GetAtPath(texPath) is TextureImporter ti && ti.isReadable;
                long bytes = Profiler.GetRuntimeMemorySizeLong(tex);
                const long EightMb = 8L * 1024L * 1024L;
                if (readable || bytes > EightMb)
                {
                    string key = $"Texture::{AssetDatabase.AssetPathToGUID(texPath)}";
                    float mb = bytes / (1024f * 1024f);
                    string why = readable && bytes > EightMb
                        ? $"has Read/Write Enabled and uses {mb:0.1} MB"
                        : (readable ? "has Read/Write Enabled (doubles texture memory)" : $"uses {mb:0.1} MB (> 8 MB)");

                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Sprite Texture Memory Hint",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Info,
                        Confidence = Confidence.Heuristic,
                        Evidence = $"Texture '{Path.GetFileName(texPath)}' {why}.",
                        HowToFix = "Tip: Large textures or unnecessary Read/Write flags increase memory usage. Disable Read/Write unless a script reads pixels at runtime, or lower Max Texture Size.",
                        TargetObject = tex,
                        AssetPath = texPath,
                        IgnoreKey = key,
                        Fix = null
                    });
                }
            }

            return results;
        }
    }

    public sealed class TilemapCompositeColliderHintCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-HINT-006";

        public string Id => CheckId;
        public string Title => "TilemapCollider2D Without CompositeCollider2D";
        public string Category => ScanContext.CategoryPhysics;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.Colliders2D.Count; i++)
            {
                if (!(ctx.Colliders2D[i] is TilemapCollider2D tileCol) || !tileCol.enabled) continue;
                GameObject go = tileCol.gameObject;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;

                if (go.GetComponent<CompositeCollider2D>() != null) continue;

                string key = ScanContext.GetStableObjectKey(tileCol);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "TilemapCollider2D Not Composited",
                    Category = ScanContext.CategoryPhysics,
                    Severity = Severity.Info,
                    Confidence = Confidence.Heuristic,
                    Evidence = $"TilemapCollider2D on '{go.name}' has no CompositeCollider2D, which can catch characters on internal tile seams.",
                    HowToFix = "Tip: Per-tile collider edges can snag sliding characters on flat floors. Add a CompositeCollider2D (with Static Rigidbody2D and Composite Operation = Merge) for smooth seams.",
                    TargetObject = go,
                    IgnoreKey = key,
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Add Static Rigidbody2D + CompositeCollider2D to '{go.name}' and set compositeOperation = Merge.",
                        f =>
                        {
                            if (tileCol == null || !ScanContext.IsTargetEditable(go, out _)) return false;

                            Undo.IncrementCurrentGroup();
                            int grp = Undo.GetCurrentGroup();
                            Undo.SetCurrentGroupName("Add CompositeCollider2D to Tilemap");

                            Rigidbody2D rb = go.GetComponent<Rigidbody2D>();
                            if (rb == null)
                            {
                                rb = Undo.AddComponent<Rigidbody2D>(go);
                            }
                            Undo.RecordObject(rb, "Set Tilemap Rigidbody2D Static");
                            rb.bodyType = RigidbodyType2D.Static;
                            EditorUtility.SetDirty(rb);

                            CompositeCollider2D comp = go.GetComponent<CompositeCollider2D>();
                            if (comp == null)
                            {
                                comp = Undo.AddComponent<CompositeCollider2D>(go);
                            }

                            Undo.RecordObject(tileCol, "Set TilemapCollider2D Composite Merge");
                            tileCol.compositeOperation = Collider2D.CompositeOperation.Merge;
                            EditorUtility.SetDirty(tileCol);

                            comp.GenerateGeometry();
                            EditorUtility.SetDirty(comp);

                            Undo.CollapseUndoOperations(grp);
                            return true;
                        })
                });
            }

            return results;
        }
    }
}
