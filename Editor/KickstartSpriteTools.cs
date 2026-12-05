using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Sprite & Animation Optimization Engine for Kickstart2D.
    /// Powers the Sprite &amp; Anim Lab suite:
    /// - Uniform pixel-art PPU standardization, Point filtering, and uncompressed texture profiles.
    /// - Animator Exit-Time Lag auditor and one-click transition un-lagging.
    /// - Procedural multi-sprite AnimationClip synthesis.
    /// </summary>
    public static class KickstartSpriteTools
    {
        public static int OptimizeTexture(string path, int ppu, SpriteAlignment pivot, FilterMode filter, TextureImporterCompression compression)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return 0;

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = filter;
            importer.textureCompression = compression;

            TextureImporterSettings texSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(texSettings);
            texSettings.spriteAlignment = (int)pivot;
            texSettings.spriteGenerateFallbackPhysicsShape = true;
            importer.SetTextureSettings(texSettings);

            TextureImporterPlatformSettings plat = importer.GetDefaultPlatformTextureSettings();
            plat.textureCompression = compression;
            importer.SetPlatformTextureSettings(plat);

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            return 1;
        }

        public static int BatchOptimizeFolder(string folderPath, int ppu, SpriteAlignment pivot, FilterMode filter, TextureImporterCompression compression)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
            int processed = 0;

            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    EditorUtility.DisplayProgressBar("Optimizing Sprites", Path.GetFileName(path), (float)i / guids.Length);
                    processed += OptimizeTexture(path, ppu, pivot, filter, compression);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            return processed;
        }

        /// <summary>
        /// Standardizes selected assets/folders or all project sprites to Point filter, Uncompressed texture, and specified PPU.
        /// Supports selecting Texture2D, Sprite sub-assets, or folders in the Project browser.
        /// </summary>
        public static int StandardizePixelArt(int ppu, bool selectedOnly = false)
        {
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (selectedOnly && Selection.objects != null && Selection.objects.Length > 0)
            {
                foreach (var obj in Selection.objects)
                {
                    if (obj == null) continue;
                    string assetPath = AssetDatabase.GetAssetPath(obj);
                    if (string.IsNullOrEmpty(assetPath)) continue;

                    if (Directory.Exists(assetPath))
                    {
                        string[] subGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { assetPath });
                        foreach (var g in subGuids) uniquePaths.Add(AssetDatabase.GUIDToAssetPath(g));
                    }
                    else if (obj is Texture2D || obj is Sprite)
                    {
                        uniquePaths.Add(assetPath);
                    }
                }
            }
            else if (!selectedOnly)
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
                foreach (var g in guids) uniquePaths.Add(AssetDatabase.GUIDToAssetPath(g));
            }

            var pathsToProcess = new List<string>(uniquePaths);
            int count = 0;
            try
            {
                for (int i = 0; i < pathsToProcess.Count; i++)
                {
                    string p = pathsToProcess[i];
                    if (p.Contains("/Editor/") || p.Contains("/Packages/")) continue;

                    TextureImporter importer = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (importer != null && importer.textureType == TextureImporterType.Sprite)
                    {
                        EditorUtility.DisplayProgressBar("Standardizing Pixel Art", Path.GetFileName(p), (float)i / Mathf.Max(1, pathsToProcess.Count));
                        count += OptimizeTexture(p, ppu, SpriteAlignment.Center, FilterMode.Point, TextureImporterCompression.Uncompressed);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            Debug.Log($"<color=#10b981><b>[Kickstart2D]</b> Standardized {count} pixel-art sprites to {ppu} PPU (Point Filter, Uncompressed).</color>");
            return count;
        }

        /// <summary>
        /// Computes tight local bounds strictly from Sprite physics shape or mesh vertices.
        /// Never scans pixels or touches TextureImporter.isReadable.
        /// </summary>
        public static Bounds ComputeSpriteGeometryBounds(Sprite sprite)
        {
            if (sprite == null) return new Bounds(Vector3.zero, Vector3.one);

            int shapeCount = sprite.GetPhysicsShapeCount();
            if (shapeCount > 0)
            {
                var pts = new List<Vector2>();
                Vector2 vMin = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 vMax = new Vector2(float.MinValue, float.MinValue);
                bool any = false;
                for (int s = 0; s < shapeCount; s++)
                {
                    pts.Clear();
                    sprite.GetPhysicsShape(s, pts);
                    for (int i = 0; i < pts.Count; i++)
                    {
                        any = true;
                        vMin = Vector2.Min(vMin, pts[i]);
                        vMax = Vector2.Max(vMax, pts[i]);
                    }
                }
                if (any && vMax.x > vMin.x && vMax.y > vMin.y)
                {
                    return new Bounds((vMin + vMax) * 0.5f, vMax - vMin);
                }
            }

            Vector2[] verts = sprite.vertices;
            if (verts != null && verts.Length > 0)
            {
                Vector2 vMin = verts[0];
                Vector2 vMax = verts[0];
                for (int i = 1; i < verts.Length; i++)
                {
                    vMin = Vector2.Min(vMin, verts[i]);
                    vMax = Vector2.Max(vMax, verts[i]);
                }
                if (vMax.x > vMin.x && vMax.y > vMin.y)
                {
                    return new Bounds((vMin + vMax) * 0.5f, vMax - vMin);
                }
            }

            return sprite.bounds;
        }

        public static Bounds ComputeTightSpriteBounds(Sprite sprite)
        {
            return ComputeSpriteGeometryBounds(sprite);
        }

        public class PixelArtScopePreview
        {
            public bool HasValidTarget;
            public string ScopeLabel = "None";
            public int TotalSpriteTextures;
            public readonly List<string> BlurryPaths = new List<string>();
        }

        public static PixelArtScopePreview InspectPixelArtScope(UnityEngine.Object targetObj, int targetPpu)
        {
            var preview = new PixelArtScopePreview();
            if (targetObj == null) return preview;

            string rootPath = AssetDatabase.GetAssetPath(targetObj);
            if (string.IsNullOrEmpty(rootPath) || !rootPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(rootPath, "Assets", StringComparison.OrdinalIgnoreCase))
                    return preview;
            }

            preview.HasValidTarget = true;
            preview.ScopeLabel = rootPath;

            var candidatePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (AssetDatabase.IsValidFolder(rootPath) || Directory.Exists(rootPath))
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { rootPath });
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (!string.IsNullOrEmpty(p)) candidatePaths.Add(p);
                }
            }
            else if (targetObj is Texture2D || targetObj is Sprite)
            {
                candidatePaths.Add(rootPath);
            }
            else
            {
                preview.HasValidTarget = false;
                return preview;
            }

            foreach (string p in candidatePaths)
            {
                if (!p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (p.Contains("/Editor/") || p.Contains("/Packages/") || p.Contains("/PackageCache/")) continue;

                TextureImporter importer = AssetImporter.GetAtPath(p) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite) continue;

                preview.TotalSpriteTextures++;
                bool needsPoint = importer.filterMode != FilterMode.Point;
                bool needsUncompressed = importer.textureCompression != TextureImporterCompression.Uncompressed;
                bool needsPpu = Mathf.RoundToInt(importer.spritePixelsPerUnit) != targetPpu;

                if (needsPoint || needsUncompressed || needsPpu)
                {
                    preview.BlurryPaths.Add(p);
                }
            }

            return preview;
        }

        public static int StandardizePixelArtPaths(List<string> paths, int ppu)
        {
            if (paths == null || paths.Count == 0) return 0;
            int count = 0;
            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string p = paths[i];
                    if (string.IsNullOrEmpty(p) || !p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (p.Contains("/Editor/") || p.Contains("/Packages/") || p.Contains("/PackageCache/")) continue;

                    TextureImporter importer = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (importer != null && importer.textureType == TextureImporterType.Sprite)
                    {
                        EditorUtility.DisplayProgressBar("Standardizing Pixel Art", Path.GetFileName(p), (float)i / Mathf.Max(1, paths.Count));
                        count += OptimizeTexture(p, ppu, SpriteAlignment.Center, FilterMode.Point, TextureImporterCompression.Uncompressed);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }

            Debug.Log($"<color=#10b981><b>[Kickstart2D]</b> Sharpened {count} scoped sprite texture(s) to {ppu} PPU (Point Filter, Uncompressed).</color>");
            return count;
        }

        public class AnimatorTransitionIssue
        {
            public string LayerName;
            public string FromStateName;
            public string ToStateName;
            public AnimatorStateTransition Transition;
        }

        public class AnimatorInspectionResult
        {
            public AnimatorController Controller;
            public readonly List<AnimatorTransitionIssue> LaggyTransitions = new List<AnimatorTransitionIssue>();
            public int ProtectedUnconditionalCount;
        }

        public static AnimatorInspectionResult InspectAnimatorTransitions(AnimatorController controller)
        {
            var result = new AnimatorInspectionResult { Controller = controller };
            if (controller == null) return result;

            foreach (var layer in controller.layers)
            {
                if (layer.stateMachine == null) continue;
                string layerName = string.IsNullOrEmpty(layer.name) ? "Base Layer" : layer.name;

                foreach (var childState in layer.stateMachine.states)
                {
                    if (childState.state == null) continue;
                    foreach (var trans in childState.state.transitions)
                    {
                        if (trans == null || !trans.hasExitTime) continue;
                        if (trans.conditions != null && trans.conditions.Length > 0)
                        {
                            result.LaggyTransitions.Add(new AnimatorTransitionIssue
                            {
                                LayerName = layerName,
                                FromStateName = childState.state.name,
                                ToStateName = trans.destinationState != null ? trans.destinationState.name : "Exit",
                                Transition = trans
                            });
                        }
                        else
                        {
                            result.ProtectedUnconditionalCount++;
                        }
                    }
                }

                foreach (var trans in layer.stateMachine.anyStateTransitions)
                {
                    if (trans == null || !trans.hasExitTime) continue;
                    if (trans.conditions != null && trans.conditions.Length > 0)
                    {
                        result.LaggyTransitions.Add(new AnimatorTransitionIssue
                        {
                            LayerName = layerName,
                            FromStateName = "Any State",
                            ToStateName = trans.destinationState != null ? trans.destinationState.name : "Exit",
                            Transition = trans
                        });
                    }
                    else
                    {
                        result.ProtectedUnconditionalCount++;
                    }
                }
            }

            return result;
        }

        public static bool FixSingleTransitionExitTime(AnimatorController controller, AnimatorStateTransition trans)
        {
            if (controller == null || trans == null || !trans.hasExitTime) return false;
            if (trans.conditions == null || trans.conditions.Length == 0) return false;

            Undo.RecordObject(controller, "Remove Transition Exit Time");
            trans.hasExitTime = false;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return true;
        }

        public static int FixAllLaggyTransitions(AnimatorController controller)
        {
            if (controller == null) return 0;
            var inspection = InspectAnimatorTransitions(controller);
            int count = 0;
            if (inspection.LaggyTransitions.Count == 0) return 0;

            Undo.RecordObject(controller, "Fix All Laggy Animator Transitions");
            foreach (var item in inspection.LaggyTransitions)
            {
                if (item.Transition != null && item.Transition.hasExitTime && item.Transition.conditions.Length > 0)
                {
                    item.Transition.hasExitTime = false;
                    count++;
                }
            }

            if (count > 0)
            {
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
            }
            return count;
        }

        public static List<AnimatorController> GetSelectedAnimatorControllers()
        {
            var result = new List<AnimatorController>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Selection.objects == null) return result;

            foreach (var obj in Selection.objects)
            {
                if (obj is AnimatorController ac)
                {
                    string path = AssetDatabase.GetAssetPath(ac);
                    if (!string.IsNullOrEmpty(path) && seen.Add(path)) result.Add(ac);
                }
                else if (obj is GameObject go)
                {
                    var anim = go.GetComponent<Animator>();
                    if (anim != null && anim.runtimeAnimatorController is AnimatorController goAc)
                    {
                        string path = AssetDatabase.GetAssetPath(goAc);
                        if (!string.IsNullOrEmpty(path) && seen.Add(path)) result.Add(goAc);
                    }
                }
            }
            return result;
        }

        public static int CountExitTimeLag(AnimatorController controller)
        {
            if (controller == null) return 0;
            int laggyCount = 0;
            foreach (var layer in controller.layers)
            {
                if (layer.stateMachine == null) continue;
                foreach (var state in layer.stateMachine.states)
                {
                    foreach (var trans in state.state.transitions)
                    {
                        if (trans.hasExitTime && trans.conditions.Length > 0) laggyCount++;
                    }
                }
                foreach (var trans in layer.stateMachine.anyStateTransitions)
                {
                    if (trans.hasExitTime && trans.conditions.Length > 0) laggyCount++;
                }
            }
            return laggyCount;
        }

        /// <summary>
        /// Scans all project AnimatorControllers (or only selected ones when requested) for conditional transitions with hasExitTime = true.
        /// </summary>
        public static (int scannedControllers, int laggyTransitions) AuditAnimatorExitTimeLag(bool selectedOnly = false)
        {
            var controllers = new List<AnimatorController>();
            if (selectedOnly)
            {
                controllers = GetSelectedAnimatorControllers();
            }
            else
            {
                string[] guids = AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets" });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.Contains("/PackageCache/")) continue;
                    var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                    if (ac != null) controllers.Add(ac);
                }
            }

            int laggyCount = 0;
            foreach (var controller in controllers)
            {
                laggyCount += CountExitTimeLag(controller);
            }

            return (controllers.Count, laggyCount);
        }

        /// <summary>
        /// 1-click batch auto-fixer: sets hasExitTime = false on conditional transitions across project or selected AnimatorControllers.
        /// </summary>
        public static int StripAllExitTimeLag(bool selectedOnly = false)
        {
            var controllers = new List<AnimatorController>();
            if (selectedOnly)
            {
                controllers = GetSelectedAnimatorControllers();
            }
            else
            {
                string[] guids = AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets" });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.Contains("/PackageCache/")) continue;
                    var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                    if (ac != null) controllers.Add(ac);
                }
            }

            int fixedTransitions = 0;
            foreach (var controller in controllers)
            {
                if (controller == null) continue;
                bool modified = false;
                foreach (var layer in controller.layers)
                {
                    if (layer.stateMachine == null) continue;
                    foreach (var state in layer.stateMachine.states)
                    {
                        foreach (var trans in state.state.transitions)
                        {
                            if (trans.hasExitTime && trans.conditions.Length > 0)
                            {
                                Undo.RecordObject(controller, "Strip Animator Exit-Time Lag");
                                trans.hasExitTime = false;
                                modified = true;
                                fixedTransitions++;
                            }
                        }
                    }
                    foreach (var trans in layer.stateMachine.anyStateTransitions)
                    {
                        if (trans.hasExitTime && trans.conditions.Length > 0)
                        {
                            Undo.RecordObject(controller, "Strip Animator Exit-Time Lag");
                            trans.hasExitTime = false;
                            modified = true;
                            fixedTransitions++;
                        }
                    }
                }

                if (modified)
                {
                    EditorUtility.SetDirty(controller);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"<color=#10b981><b>[Kickstart2D]</b> Successfully stripped exit-time input lag from {fixedTransitions} animation transitions.</color>");
            return fixedTransitions;
        }

        public static bool TryInspectSelectedTexture(UnityEngine.Object obj, out string assetPath, out string texName, out FilterMode filter, out int ppu)
        {
            assetPath = null;
            texName = null;
            filter = FilterMode.Bilinear;
            ppu = 100;
            if (!(obj is Texture2D || obj is Sprite)) return false;

            assetPath = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(assetPath)) return false;

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;

            texName = obj.name;
            filter = importer.filterMode;
            ppu = Mathf.RoundToInt(importer.spritePixelsPerUnit);
            return true;
        }

        public static AnimationClip SynthesizeAnimationClip(List<Sprite> sprites, int frameRate, string savePath)
        {
            if (sprites == null || sprites.Count == 0 || string.IsNullOrEmpty(savePath)) return null;

            AnimationClip clip = new AnimationClip { frameRate = frameRate };
            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            ObjectReferenceKeyframe[] keyframes = new ObjectReferenceKeyframe[sprites.Count];
            float frameDuration = 1f / frameRate;
            for (int i = 0; i < sprites.Count; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i * frameDuration,
                    value = sprites[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            AssetDatabase.CreateAsset(clip, savePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return clip;
        }
    }
}
