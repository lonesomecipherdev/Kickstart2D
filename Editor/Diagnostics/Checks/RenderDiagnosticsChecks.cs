using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class MainCamera2DCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-001";

        public string Id => CheckId;
        public string Title => "2D Main Camera Projection & Clip Planes";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            Camera cam = ctx.MainCamera;
            if (cam == null) return results;

            bool isPerspective = !cam.orthographic;
            float zDist = GetZZeroDistanceAlongForward(cam);
            bool excludesZZero = zDist < cam.nearClipPlane || zDist > cam.farClipPlane;

            if (!isPerspective && !excludesZZero) return results;

            string reason = isPerspective
                ? $"Main Camera '{cam.name}' is set to Perspective projection instead of Orthographic."
                : $"Main Camera '{cam.name}' clip planes ({cam.nearClipPlane:0.##} to {cam.farClipPlane:0.##}) exclude z = 0 (plane distance {zDist:0.##}).";

            string key = ScanContext.GetStableObjectKey(cam);
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = isPerspective ? "Main Camera Not Orthographic" : "Main Camera Clips Z = 0",
                Category = ScanContext.CategoryRendering,
                Severity = Severity.Error,
                Confidence = Confidence.Deterministic,
                Evidence = reason,
                HowToFix = "How to fix: Switch Main Camera to Orthographic projection with clip planes framing z = 0 (e.g. near = 0.1, far = 100, camera Z = -10).",
                TargetObject = cam.gameObject,
                IgnoreKey = key,
                Fix = new DelegateFix(
                    FixSafety.Safe,
                    f =>
                    {
                        float d = GetZZeroDistanceAlongForward(cam);
                        bool needsZShift = d < 0.1f || d > 100f;
                        return needsZShift
                            ? $"Set '{cam.name}' to Orthographic, nearClipPlane = 0.1, farClipPlane = 100, and Z = -10."
                            : $"Set '{cam.name}' to Orthographic with nearClipPlane = 0.1 and farClipPlane = 100.";
                    },
                    f =>
                    {
                        if (cam == null || !ScanContext.IsTargetEditable(cam.gameObject, out _)) return false;

                        Undo.RecordObject(cam, "Configure 2D Orthographic Main Camera");
                        cam.orthographic = true;
                        cam.nearClipPlane = 0.1f;
                        cam.farClipPlane = 100f;
                        EditorUtility.SetDirty(cam);

                        float d = GetZZeroDistanceAlongForward(cam);
                        if (d < 0.1f || d > 100f)
                        {
                            Undo.RecordObject(cam.transform, "Move 2D Camera Z to -10");
                            Vector3 p = cam.transform.position;
                            cam.transform.position = new Vector3(p.x, p.y, -10f);
                            EditorUtility.SetDirty(cam.transform);
                        }
                        return true;
                    })
            });

            return results;
        }

        private static float GetZZeroDistanceAlongForward(Camera cam)
        {
            Vector3 p = cam.transform.position;
            Vector3 zZeroTarget = new Vector3(p.x, p.y, 0f);
            return Vector3.Dot(zZeroTarget - p, cam.transform.forward);
        }
    }

    public sealed class RendererBehindCameraCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-002";

        public string Id => CheckId;
        public string Title => "2D Renderer At or Behind Main Camera";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            Camera cam = ctx.MainCamera;
            if (cam == null) return results;

            Vector3 camPos = cam.transform.position;
            Vector3 camForward = cam.transform.forward;

            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

                float dist = Vector3.Dot(sr.transform.position - camPos, camForward);
                if (dist <= 0.001f)
                {
                    bool spriteOnly = IsSpriteOnlyObject(sr.gameObject);
                    results.Add(CreateFinding(sr, cam, spriteOnly));
                }
            }

            for (int i = 0; i < ctx.TilemapRenderers.Count; i++)
            {
                TilemapRenderer tr = ctx.TilemapRenderers[i];
                if (tr == null || !tr.enabled || !tr.gameObject.activeInHierarchy) continue;

                float dist = Vector3.Dot(tr.transform.position - camPos, camForward);
                if (dist <= 0.001f)
                {
                    results.Add(CreateFinding(tr, cam, spriteOnly: false));
                }
            }

            return results;
        }

        private static bool IsSpriteOnlyObject(GameObject go)
        {
            if (go.GetComponent<Collider2D>() != null) return false;
            if (go.GetComponent<Rigidbody2D>() != null) return false;
            if (go.GetComponent<TilemapRenderer>() != null) return false;
            if (go.GetComponent<MonoBehaviour>() != null) return false;
            return go.transform.childCount == 0;
        }

        private static Finding CreateFinding(Renderer renderer, Camera cam, bool spriteOnly)
        {
            GameObject go = renderer.gameObject;
            string key = ScanContext.GetStableObjectKey(renderer);
            FixSafety safety = spriteOnly ? FixSafety.Safe : FixSafety.Review;

            return new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Renderer At or Behind Main Camera",
                Category = ScanContext.CategoryRendering,
                Severity = Severity.Error,
                Confidence = Confidence.Deterministic,
                Evidence = $"{renderer.GetType().Name} on '{go.name}' is at Z={go.transform.position.z:0.##}, which is at or behind Main Camera Z={cam.transform.position.z:0.##}.",
                HowToFix = "How to fix: Move the renderer to Z = 0 in front of the Main Camera so it renders visibly.",
                TargetObject = go,
                IgnoreKey = key,
                Fix = new DelegateFix(
                    safety,
                    f => $"Set '{go.name}' world Z = 0 and rotation X/Y = 0.",
                    f =>
                    {
                        if (go == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                        Undo.RecordObject(go.transform, "Flatten 2D Renderer Z & Rotation");
                        Vector3 pos = go.transform.position;
                        go.transform.position = new Vector3(pos.x, pos.y, 0f);
                        Vector3 euler = go.transform.eulerAngles;
                        go.transform.eulerAngles = new Vector3(0f, 0f, euler.z);
                        EditorUtility.SetDirty(go.transform);
                        return true;
                    })
            };
        }
    }

    public sealed class InvertedSortingLayerOrderCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-003";

        private static readonly string[] CanonicalOrder = { "Background", "Gameplay", "Foreground" };

        public string Id => CheckId;
        public string Title => "TagManager Sorting Layer Order";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            SortingLayer[] layers = SortingLayer.layers;
            if (layers == null || layers.Length < 2) return results;

            int idxBg = FindLayerIndex(layers, CanonicalOrder[0]);
            int idxGp = FindLayerIndex(layers, CanonicalOrder[1]);
            int idxFg = FindLayerIndex(layers, CanonicalOrder[2]);

            bool inverted =
                (idxBg >= 0 && idxGp >= 0 && idxBg > idxGp) ||
                (idxGp >= 0 && idxFg >= 0 && idxGp > idxFg) ||
                (idxBg >= 0 && idxFg >= 0 && idxBg > idxFg);

            if (!inverted) return results;

            var present = new List<string>(3);
            for (int i = 0; i < layers.Length; i++)
            {
                if (GetCanonicalRank(layers[i].name) >= 0)
                {
                    present.Add($"{layers[i].name} (#{i})");
                }
            }

            const string key = "TagManager::SortingLayersOrder";
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Inverted Sorting Layer Order",
                Category = ScanContext.CategoryRendering,
                Severity = Severity.Warning,
                Confidence = Confidence.Deterministic,
                Evidence = $"TagManager Sorting Layers are inverted ({string.Join(" -> ", present)}); expected Background -> Gameplay -> Foreground.",
                HowToFix = "How to fix: Reorder TagManager Sorting Layers so Background draws first, Gameplay in the middle, and Foreground on top.",
                TargetObject = LoadTagManagerAsset(),
                IgnoreKey = key,
                Fix = new DelegateFix(
                    FixSafety.Review,
                    f => "Reorder TagManager Sorting Layers so Background renders before Gameplay, and Gameplay before Foreground.",
                    f => ReorderCanonicalSortingLayers())
            });

            return results;
        }

        private static UnityEngine.Object LoadTagManagerAsset()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            return assets != null && assets.Length > 0 ? assets[0] : null;
        }

        private static int FindLayerIndex(SortingLayer[] layers, string targetName)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                if (string.Equals(layers[i].name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static int GetCanonicalRank(string layerName)
        {
            for (int i = 0; i < CanonicalOrder.Length; i++)
            {
                if (string.Equals(layerName, CanonicalOrder[i], StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool ReorderCanonicalSortingLayers()
        {
            if (Application.isPlaying) return false;
            UnityEngine.Object tagManager = LoadTagManagerAsset();
            if (tagManager == null) return false;

            using (var so = new SerializedObject(tagManager))
            {
                SerializedProperty sortingLayers = so.FindProperty("m_SortingLayers");
                if (sortingLayers == null || !sortingLayers.isArray) return false;

                var slots = new List<int>();
                var entries = new List<(int rank, string name, int uniqueId, bool locked)>();

                for (int i = 0; i < sortingLayers.arraySize; i++)
                {
                    SerializedProperty elem = sortingLayers.GetArrayElementAtIndex(i);
                    SerializedProperty nameProp = elem.FindPropertyRelative("name");
                    if (nameProp == null) continue;

                    int rank = GetCanonicalRank(nameProp.stringValue);
                    if (rank < 0) continue;

                    SerializedProperty idProp = elem.FindPropertyRelative("uniqueID");
                    SerializedProperty lockedProp = elem.FindPropertyRelative("locked");
                    slots.Add(i);
                    entries.Add((
                        rank,
                        nameProp.stringValue,
                        idProp != null ? idProp.intValue : 0,
                        lockedProp != null && lockedProp.boolValue));
                }

                if (slots.Count < 2) return false;

                entries.Sort((a, b) => a.rank.CompareTo(b.rank));

                Undo.RecordObject(tagManager, "Reorder Sorting Layers");
                for (int i = 0; i < slots.Count; i++)
                {
                    SerializedProperty elem = sortingLayers.GetArrayElementAtIndex(slots[i]);
                    SerializedProperty nameProp = elem.FindPropertyRelative("name");
                    SerializedProperty idProp = elem.FindPropertyRelative("uniqueID");
                    SerializedProperty lockedProp = elem.FindPropertyRelative("locked");

                    if (nameProp != null) nameProp.stringValue = entries[i].name;
                    if (idProp != null) idProp.intValue = entries[i].uniqueId;
                    if (lockedProp != null) lockedProp.boolValue = entries[i].locked;
                }

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(tagManager);
                AssetDatabase.SaveAssets();
                return true;
            }
        }
    }

    public sealed class Urp2DBlackSpritesCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-004";

        public string Id => CheckId;
        public string Title => "URP 2D Sprite-Lit Without Light2D";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            if (HasAnyActiveLight2D(ctx)) return results;

            var affected = new List<SpriteRenderer>(16);
            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) continue;

                Material mat = sr.sharedMaterial;
                if (mat == null) continue;

                bool usesSpriteLit =
                    mat.name.IndexOf("Sprite-Lit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (mat.shader != null && mat.shader.name.IndexOf("Sprite-Lit", StringComparison.OrdinalIgnoreCase) >= 0);

                if (usesSpriteLit)
                {
                    affected.Add(sr);
                }
            }

            if (affected.Count == 1)
            {
                SpriteRenderer sr = affected[0];
                Material mat = sr.sharedMaterial;
                string key = ScanContext.GetStableObjectKey(sr);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "URP 2D Black Sprite (No Light2D)",
                    Category = ScanContext.CategoryRendering,
                    Severity = Severity.Error,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"'{sr.name}' uses '{mat.name}', which renders completely black because this scene has no active Light2D.",
                    HowToFix = "How to fix: Switch sprites to an Unlit material or add a Global Light 2D to the scene.",
                    TargetObject = sr.gameObject,
                    IgnoreKey = key,
                    PrimaryFixButtonText = "Switch to Sprite-Unlit",
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Switch '{sr.name}' material to Sprite-Unlit / Sprites-Default so it renders visibly without a Light2D.",
                        f => SwitchRenderersToUnlit(affected))
                });
            }
            else if (affected.Count >= 2)
            {
                var previewNames = new List<string>(3);
                for (int i = 0; i < affected.Count && i < 3; i++)
                {
                    previewNames.Add($"'{affected[i].name}'");
                }
                int extra = affected.Count - previewNames.Count;
                string extraText = extra > 0 ? $" (+{extra} more)" : string.Empty;
                const string groupedKey = "ActiveScene::GroupedSpriteLit";

                var affectedObjects = new UnityEngine.Object[affected.Count];
                for (int i = 0; i < affected.Count; i++)
                {
                    affectedObjects[i] = affected[i].gameObject;
                }

                results.Add(new Finding
                {
                    Id = $"{CheckId}::{groupedKey}",
                    CheckId = CheckId,
                    Title = $"URP 2D Black Sprites ({affected.Count} renderers with no Light2D)",
                    Category = ScanContext.CategoryRendering,
                    Severity = Severity.Error,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"{string.Join(", ", previewNames)}{extraText} use 'Sprite-Lit' while the scene has 0 active Light2D components, so they will render black.",
                    HowToFix = "How to fix: Click \"Switch All to Sprite-Unlit\" or add a Global Light 2D to the scene.",
                    TargetObject = affected[0].gameObject,
                    IgnoreKey = groupedKey,
                    PrimaryFixButtonText = $"Switch All ({affected.Count}) to Sprite-Unlit",
                    SecondaryActionLabel = "Select All",
                    SecondaryAction = () => Selection.objects = affectedObjects,
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Switch all {affected.Count} SpriteRenderer(s) to Sprite-Unlit / Sprites-Default in one Undo step.",
                        f => SwitchRenderersToUnlit(affected))
                });
            }

            return results;
        }

        private static bool SwitchRenderersToUnlit(List<SpriteRenderer> renderers)
        {
            if (renderers == null || renderers.Count == 0) return false;

            Material unlitMat = ResolveSpriteUnlitMaterial();
            if (unlitMat == null) return false;

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Switch Sprites to Sprite-Unlit");

            int switched = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                SpriteRenderer sr = renderers[i];
                if (sr == null || !ScanContext.IsTargetEditable(sr.gameObject, out _)) continue;
                Undo.RecordObject(sr, "Switch SpriteRenderer to Sprite-Unlit");
                sr.sharedMaterial = unlitMat;
                EditorUtility.SetDirty(sr);
                if (PrefabUtility.IsPartOfPrefabInstance(sr))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
                }
                switched++;
            }

            Undo.CollapseUndoOperations(grp);
            return switched > 0;
        }

        private static Material ResolveSpriteUnlitMaterial()
        {
            Material urpUnlit = AssetDatabase.LoadAssetAtPath<Material>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            if (urpUnlit != null) return urpUnlit;

            Material builtIn = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            if (builtIn != null) return builtIn;

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            return shader != null ? new Material(shader) { name = "Sprites-Default" } : null;
        }

        private static bool HasAnyActiveLight2D(ScanContext ctx)
        {
            var behaviours = new List<Behaviour>(16);
            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;

                behaviours.Clear();
                go.GetComponents(behaviours);
                for (int b = 0; b < behaviours.Count; b++)
                {
                    Behaviour beh = behaviours[b];
                    if (beh == null || !beh.enabled) continue;
                    Type t = beh.GetType();
                    if (string.Equals(t.Name, "Light2D", StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    public sealed class TilemapCameraMsaaCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-005";

        public string Id => CheckId;
        public string Title => "Tilemap Camera MSAA Seam Risk";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            bool hasActiveTilemap = false;
            for (int i = 0; i < ctx.TilemapRenderers.Count; i++)
            {
                TilemapRenderer tr = ctx.TilemapRenderers[i];
                if (tr != null && tr.enabled && tr.gameObject.activeInHierarchy)
                {
                    hasActiveTilemap = true;
                    break;
                }
            }
            if (!hasActiveTilemap) return results;

            var checkedCams = new HashSet<Camera>();
            if (ctx.MainCamera != null && ctx.MainCamera.enabled && ctx.MainCamera.gameObject.activeInHierarchy)
            {
                CheckCamera(ctx.MainCamera, checkedCams, results);
            }

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;
                Camera cam = go.GetComponent<Camera>();
                if (cam == null || !cam.enabled || !cam.orthographic) continue;
                CheckCamera(cam, checkedCams, results);
            }

            return results;
        }

        private static void CheckCamera(Camera cam, HashSet<Camera> checkedCams, List<Finding> results)
        {
            if (cam == null || !checkedCams.Add(cam)) return;
            if (!cam.allowMSAA) return;

            string key = ScanContext.GetStableObjectKey(cam);
            Camera capturedCam = cam;
            results.Add(new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Tilemap Camera Has MSAA Enabled",
                Category = ScanContext.CategoryRendering,
                Severity = Severity.Warning,
                Confidence = Confidence.Deterministic,
                Evidence = $"Camera '{cam.name}' has allowMSAA enabled while rendering TilemapRenderer(s), which causes flickering tile seams.",
                HowToFix = "How to fix: Disable MSAA on 2D Tilemap cameras (and pack Tilemap sprites into a padded SpriteAtlas if sub-pixel seams remain).",
                TargetObject = cam.gameObject,
                IgnoreKey = key,
                PrimaryFixButtonText = "Disable Camera MSAA",
                Fix = new DelegateFix(
                    FixSafety.Safe,
                    f => $"Set '{capturedCam.name}' Camera.allowMSAA = false.",
                    f =>
                    {
                        if (capturedCam == null || !ScanContext.IsTargetEditable(capturedCam.gameObject, out _)) return false;
                        Undo.RecordObject(capturedCam, "Disable Tilemap Camera MSAA");
                        capturedCam.allowMSAA = false;
                        EditorUtility.SetDirty(capturedCam);
                        return true;
                    })
            });
        }
    }

    public sealed class StretchedSpriteScaleTipCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-RENDER-006";

        public string Id => CheckId;
        public string Title => "Severely Stretched Sprite Scale";
        public string Category => ScanContext.CategoryRendering;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Heuristic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !sr.gameObject.activeInHierarchy) continue;
                if (sr.drawMode != SpriteDrawMode.Simple) continue;

                Texture2D tex = sr.sprite.texture;
                if (tex == null || tex.width <= 8 || tex.height <= 8) continue;

                Vector3 ls = sr.transform.lossyScale;
                float ax = Mathf.Abs(ls.x);
                float ay = Mathf.Abs(ls.y);
                if (ax <= 0.0001f || ay <= 0.0001f) continue;

                float aspectRatio = Mathf.Max(ax / ay, ay / ax);
                if (aspectRatio <= 1.75f) continue;

                string key = ScanContext.GetStableObjectKey(sr);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Severely Stretched Sprite Scale",
                    Category = ScanContext.CategoryRendering,
                    Severity = Severity.Info,
                    Confidence = Confidence.Heuristic,
                    Evidence = $"'{sr.name}' uses Simple draw mode with {aspectRatio:0.0#}x scale distortion ({ax:0.##}, {ay:0.##}).",
                    HowToFix = "Tip: Heavy non-uniform scaling stretches pixel/sprite proportions. Reset Transform scale to uniform proportions, or switch Draw Mode to Sliced/Tiled if stretching is intentional.",
                    TargetObject = sr.gameObject,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            return results;
        }
    }
}
