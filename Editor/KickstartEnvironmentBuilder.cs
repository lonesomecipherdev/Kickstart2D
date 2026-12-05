using System;
using System.Collections.Generic;
using LonesomeCipher.Kickstart2D.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Environment Scaffolding engine for Kickstart2D.
    /// Provides 1-click generation of physics-configured platforms, static hazards,
    /// one-way ledges, and scene hierarchy architecture with proper static flags and layers.
    /// </summary>
    public static class KickstartEnvironmentBuilder
    {
        public static Vector3 GetSceneSpawnCenter()
        {
            Vector3 pos = Vector3.zero;
            if (SceneView.lastActiveSceneView != null)
            {
                pos = SceneView.lastActiveSceneView.pivot;
                Vector3 step = EditorSnapSettings.move;
                float stepX = step.x > 0.0001f ? step.x : 0.5f;
                float stepY = step.y > 0.0001f ? step.y : 0.5f;
                pos.x = Mathf.Round(pos.x / stepX) * stepX;
                pos.y = Mathf.Round(pos.y / stepY) * stepY;
                pos.z = 0f;
            }
            return pos;
        }

        // =========================================================================
        // Section 1: 1-Click 2D Workspace Cockpit & Transform Hygiene
        // =========================================================================

        public enum WorkspacePreset
        {
            TileGrid,
            FineDetail,
            FreehandArt,
            Custom
        }

        public static void ApplyWorkspacePreset(WorkspacePreset preset)
        {
            SceneView sv = SceneView.lastActiveSceneView;
            switch (preset)
            {
                case WorkspacePreset.TileGrid:
                    EditorSnapSettings.move = Vector3.one;
                    EditorSnapSettings.gridSnapEnabled = true;
                    Tools.pivotMode = PivotMode.Pivot;
                    Tools.pivotRotation = PivotRotation.Local;
                    if (sv != null)
                    {
                        sv.in2DMode = true;
                        sv.showGrid = true;
                        sv.Repaint();
                    }
                    break;

                case WorkspacePreset.FineDetail:
                    EditorSnapSettings.move = new Vector3(0.25f, 0.25f, 0.25f);
                    EditorSnapSettings.rotate = 15f;
                    EditorSnapSettings.gridSnapEnabled = true;
                    if (sv != null)
                    {
                        sv.in2DMode = true;
                        sv.showGrid = true;
                        sv.Repaint();
                    }
                    break;

                case WorkspacePreset.FreehandArt:
                    EditorSnapSettings.gridSnapEnabled = false;
                    if (sv != null)
                    {
                        sv.in2DMode = true;
                        sv.showGrid = false;
                        sv.Repaint();
                    }
                    break;
            }
            SceneView.RepaintAll();
        }

        public static WorkspacePreset GetCurrentWorkspacePreset()
        {
            SceneView sv = SceneView.lastActiveSceneView;
            bool in2D = sv == null || sv.in2DMode;
            if (!in2D) return WorkspacePreset.Custom;

            if (!EditorSnapSettings.gridSnapEnabled && (sv == null || !sv.showGrid))
            {
                return WorkspacePreset.FreehandArt;
            }

            if (EditorSnapSettings.gridSnapEnabled)
            {
                Vector3 mv = EditorSnapSettings.move;
                if (Mathf.Approximately(mv.x, 1f) && Mathf.Approximately(mv.y, 1f))
                    return WorkspacePreset.TileGrid;
                if (Mathf.Approximately(mv.x, 0.25f) && Mathf.Approximately(mv.y, 0.25f))
                    return WorkspacePreset.FineDetail;
            }

            return WorkspacePreset.Custom;
        }

        public static int Flatten2DDrift(GameObject[] targets)
        {
            if (targets == null || targets.Length == 0) return 0;
            int changed = 0;
            foreach (var go in targets)
            {
                if (go == null || EditorUtility.IsPersistent(go)) continue;
                Transform t = go.transform;
                Undo.RecordObject(t, "Flatten 2D Drift");
                Vector3 euler = t.eulerAngles;
                t.eulerAngles = new Vector3(0f, 0f, euler.z);
                Vector3 pos = t.position;
                t.position = new Vector3(pos.x, pos.y, 0f);
                EditorUtility.SetDirty(t);
                changed++;
            }
            return changed;
        }

        public static int FixNegativeScaleToFlipX(GameObject[] targets)
        {
            if (targets == null || targets.Length == 0) return 0;
            int changed = 0;
            foreach (var go in targets)
            {
                if (go == null || EditorUtility.IsPersistent(go)) continue;
                Transform t = go.transform;
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
                if (t.localScale.x < 0f && sr != null)
                {
                    Undo.RecordObject(t, "Fix Negative Scale -> flipX");
                    Undo.RecordObject(sr, "Fix Negative Scale -> flipX");
                    Vector3 s = t.localScale;
                    s.x = Mathf.Abs(s.x);
                    t.localScale = s;
                    sr.flipX = !sr.flipX;
                    EditorUtility.SetDirty(t);
                    EditorUtility.SetDirty(sr);
                    changed++;
                }
            }
            return changed;
        }

        public static int SnapSelectionToActiveGrid(GameObject[] targets)
        {
            if (targets == null || targets.Length == 0) return 0;
            Vector3 step = EditorSnapSettings.move;
            float stepX = step.x > 0.0001f ? step.x : 1f;
            float stepY = step.y > 0.0001f ? step.y : 1f;
            int changed = 0;
            foreach (var go in targets)
            {
                if (go == null || EditorUtility.IsPersistent(go)) continue;
                Transform t = go.transform;
                Undo.RecordObject(t, "Snap to Active Grid");
                Vector3 pos = t.position;
                pos.x = Mathf.Round(pos.x / stepX) * stepX;
                pos.y = Mathf.Round(pos.y / stepY) * stepY;
                t.position = pos;
                EditorUtility.SetDirty(t);
                changed++;
            }
            return changed;
        }

        public static bool IsCharacterEntity(GameObject go)
        {
            if (go == null) return false;
            if (go.GetComponent<Rigidbody2D>() != null) return true;
            if (go.GetComponent<KickstartPlayerController2D>() != null ||
                go.GetComponent<KickstartPatrolEnemy2D>() != null) return true;
            try
            {
                if (go.CompareTag("Player")) return true;
            }
            catch
            {
                // Ignore undefined tag exceptions
            }
            return false;
        }

        /// <summary>
        /// Raises a character collider's bottom edge by 4% of the sprite height
        /// (shrinks size.y by 4% and shifts offset.y up by 2%) so boots plant cleanly onto floor tiles.
        /// </summary>
        public static void ApplyCharacterBootPlantInset(ref Vector2 size, ref Vector2 offset, float spriteHeight)
        {
            if (spriteHeight <= 0.001f) return;
            float trim = spriteHeight * 0.04f;
            size.y = Mathf.Max(0.05f, size.y - trim);
            offset.y += spriteHeight * 0.02f;
        }

        public static int AutoFitSelectionCollider2D(GameObject[] targets)
        {
            return AutoFitSelectionCollider2D(targets, out _);
        }

        public static int AutoFitSelectionCollider2D(GameObject[] targets, out string summaryText)
        {
            summaryText = string.Empty;
            if (targets == null || targets.Length == 0) return 0;
            int changed = 0;
            foreach (var rawGo in targets)
            {
                if (rawGo == null) continue;

                if (EditorUtility.IsPersistent(rawGo))
                {
                    string assetPath = AssetDatabase.GetAssetPath(rawGo);
                    if (!string.IsNullOrEmpty(assetPath) &&
                        assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                        !assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                    {
                        GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
                        try
                        {
                            if (FitSingleColliderInternal(contents, recordUndo: false, out string prefabMsg))
                            {
                                PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
                                changed++;
                                summaryText = prefabMsg;
                            }
                        }
                        finally
                        {
                            PrefabUtility.UnloadPrefabContents(contents);
                        }
                    }
                    continue;
                }

                if (FitSingleColliderInternal(rawGo, recordUndo: true, out string msg))
                {
                    changed++;
                    summaryText = msg;
                }
            }

            if (changed > 0)
            {
                Physics2D.SyncTransforms();
                SceneView.RepaintAll();
                if (changed > 1) summaryText = $"Tight-fitted Collider2D on {changed} selected objects";
            }
            return changed;
        }

        private static bool FitSingleColliderInternal(GameObject go, bool recordUndo, out string summaryText)
        {
            summaryText = string.Empty;
            if (go == null) return false;

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return false;

            Bounds tight = KickstartSpriteTools.ComputeSpriteGeometryBounds(sr.sprite);
            Vector2 localOffset = sr.transform == go.transform
                ? Vector2.zero
                : (Vector2)go.transform.InverseTransformPoint(sr.transform.position);
            Vector2 spriteSize = tight.size;
            Vector2 spriteCenter = (Vector2)tight.center + localOffset;

            if (IsCharacterEntity(go))
            {
                ApplyCharacterBootPlantInset(ref spriteSize, ref spriteCenter, tight.size.y);
            }

            bool isPrefabInstance = recordUndo && PrefabUtility.IsPartOfPrefabInstance(go);

            CapsuleCollider2D cap = go.GetComponent<CapsuleCollider2D>();
            if (cap != null)
            {
                Physics2D.SyncTransforms();
                float prevBottomY = cap.bounds.min.y;
                if (recordUndo) Undo.RecordObject(cap, "Auto-Fit Collider2D");
                cap.size = spriteSize;
                cap.offset = spriteCenter;
                EditorUtility.SetDirty(cap);
                if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(cap);

                Physics2D.SyncTransforms();
                float newBottomY = cap.bounds.min.y;
                if (Mathf.Abs(prevBottomY - newBottomY) > 0.001f)
                {
                    if (recordUndo) Undo.RecordObject(go.transform, "Preserve Boot Contact Position");
                    go.transform.position += new Vector3(0f, prevBottomY - newBottomY, 0f);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
                summaryText = $"Fitted CapsuleCollider2D on {go.name} ({spriteSize.x:F2} \u00d7 {spriteSize.y:F2})";
                return true;
            }

            BoxCollider2D box = go.GetComponent<BoxCollider2D>();
            bool hadBox = box != null;
            float prevBoxBottomY = 0f;
            if (!hadBox)
            {
                box = recordUndo ? Undo.AddComponent<BoxCollider2D>(go) : go.AddComponent<BoxCollider2D>();
            }
            else
            {
                Physics2D.SyncTransforms();
                prevBoxBottomY = box.bounds.min.y;
                if (recordUndo) Undo.RecordObject(box, "Auto-Fit Collider2D");
            }

            float inset = box.edgeRadius * 2f;
            box.size = new Vector2(Mathf.Max(0.05f, spriteSize.x - inset), Mathf.Max(0.05f, spriteSize.y - inset));
            box.offset = spriteCenter;
            EditorUtility.SetDirty(box);
            if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(box);

            if (hadBox)
            {
                Physics2D.SyncTransforms();
                float newBoxBottomY = box.bounds.min.y;
                if (Mathf.Abs(prevBoxBottomY - newBoxBottomY) > 0.001f)
                {
                    if (recordUndo) Undo.RecordObject(go.transform, "Preserve Boot Contact Position");
                    go.transform.position += new Vector3(0f, prevBoxBottomY - newBoxBottomY, 0f);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }
            }
            summaryText = $"Fitted BoxCollider2D on {go.name} ({spriteSize.x:F2} \u00d7 {spriteSize.y:F2})";
            return true;
        }

        public enum MultiAlignMode
        {
            Bottom,
            Left,
            CenterX,
            DistributeH
        }

        public static int AlignSelection(GameObject[] targets, MultiAlignMode mode)
        {
            if (targets == null || targets.Length < 2) return 0;

            var valid = new List<GameObject>();
            foreach (var go in targets)
            {
                if (go != null && !EditorUtility.IsPersistent(go)) valid.Add(go);
            }
            if (valid.Count < 2) return 0;

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Align {valid.Count} Objects ({mode})");

            Bounds[] boundsList = new Bounds[valid.Count];
            float minBottom = float.MaxValue;
            float minLeft = float.MaxValue;
            float avgCenterX = 0f;

            for (int i = 0; i < valid.Count; i++)
            {
                boundsList[i] = ComputeObjectWorldBounds(valid[i]);
                minBottom = Mathf.Min(minBottom, boundsList[i].min.y);
                minLeft = Mathf.Min(minLeft, boundsList[i].min.x);
                avgCenterX += boundsList[i].center.x;
            }
            avgCenterX /= valid.Count;

            if (mode == MultiAlignMode.DistributeH && valid.Count >= 3)
            {
                var order = new List<int>(valid.Count);
                for (int i = 0; i < valid.Count; i++) order.Add(i);
                order.Sort((a, b) => boundsList[a].center.x.CompareTo(boundsList[b].center.x));

                float startX = boundsList[order[0]].center.x;
                float endX = boundsList[order[order.Count - 1]].center.x;
                float step = (endX - startX) / (order.Count - 1);
                for (int i = 1; i < order.Count - 1; i++)
                {
                    int idx = order[i];
                    float targetX = startX + i * step;
                    float dx = targetX - boundsList[idx].center.x;
                    Undo.RecordObject(valid[idx].transform, "Distribute Horizontally");
                    valid[idx].transform.position += new Vector3(dx, 0f, 0f);
                    EditorUtility.SetDirty(valid[idx].transform);
                }
            }
            else
            {
                for (int i = 0; i < valid.Count; i++)
                {
                    Transform t = valid[i].transform;
                    Undo.RecordObject(t, $"Align {mode}");
                    Vector3 delta = Vector3.zero;
                    switch (mode)
                    {
                        case MultiAlignMode.Bottom:
                            delta.y = minBottom - boundsList[i].min.y;
                            break;
                        case MultiAlignMode.Left:
                            delta.x = minLeft - boundsList[i].min.x;
                            break;
                        case MultiAlignMode.CenterX:
                            delta.x = avgCenterX - boundsList[i].center.x;
                            break;
                    }
                    t.position += delta;
                    EditorUtility.SetDirty(t);
                }
            }

            Undo.CollapseUndoOperations(grp);
            Physics2D.SyncTransforms();
            SceneView.RepaintAll();
            return valid.Count;
        }

        private static Bounds ComputeObjectWorldBounds(GameObject go)
        {
            var col = go.GetComponent<Collider2D>();
            if (col != null) return col.bounds;
            var rend = go.GetComponent<Renderer>();
            if (rend == null) rend = go.GetComponentInChildren<Renderer>();
            if (rend != null) return rend.bounds;
            return new Bounds(go.transform.position, Vector3.zero);
        }

        // =========================================================================
        // Section 3 (Workspace): "6-Steps-in-1-Click" 2D Component Recipes
        // =========================================================================

        public enum ComponentRecipeType
        {
            SolidGround,
            OneWayPlatform,
            PlayableHero,
            TriggerZone
        }

        private static T GetOrAddComponentUndo<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp != null) return comp;
            return Undo.AddComponent<T>(go);
        }

        public static string ApplyComponentRecipe(GameObject go, ComponentRecipeType recipe)
        {
            if (go == null) return string.Empty;

            SetupStandard2DLayersAndTags();

            if (EditorUtility.IsPersistent(go))
            {
                string assetPath = AssetDatabase.GetAssetPath(go);
                if (string.IsNullOrEmpty(assetPath) ||
                    !assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                    assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                {
                    return string.Empty;
                }

                GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
                try
                {
                    string prefabResult = ApplyComponentRecipeInternal(contents, recipe, recordUndo: false);
                    PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
                    return prefabResult;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            return ApplyComponentRecipeInternal(go, recipe, recordUndo: true);
        }

        private static string ApplyComponentRecipeInternal(GameObject go, ComponentRecipeType recipe, bool recordUndo)
        {
            Kickstart2DSettings settings = Kickstart2DSettings.GetOrCreateSettings();
            bool isPrefabInstance = recordUndo && PrefabUtility.IsPartOfPrefabInstance(go);

            int grp = -1;
            if (recordUndo)
            {
                Undo.IncrementCurrentGroup();
                grp = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Recipe: {recipe}");
            }

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
            Bounds tightBounds = (sr != null && sr.sprite != null)
                ? KickstartSpriteTools.ComputeSpriteGeometryBounds(sr.sprite)
                : new Bounds(Vector3.zero, Vector3.one);
            Vector2 localOffset = (sr != null && sr.transform != go.transform)
                ? (Vector2)go.transform.InverseTransformPoint(sr.transform.position)
                : Vector2.zero;
            Vector2 tightCenter = (Vector2)tightBounds.center + localOffset;
            Vector2 tightSize = tightBounds.size;

            string resultMsg = string.Empty;
            switch (recipe)
            {
                case ComponentRecipeType.SolidGround:
                {
                    if (recordUndo) Undo.RecordObject(go, "Make Solid Ground");
                    int layerId = LayerMask.NameToLayer(!string.IsNullOrEmpty(settings.groundLayerName) ? settings.groundLayerName : "Ground");
                    if (layerId != -1) go.layer = layerId;
                    if (sr != null)
                    {
                        if (recordUndo) Undo.RecordObject(sr, "Make Solid Ground");
                        sr.sortingLayerName = "Gameplay";
                        EditorUtility.SetDirty(sr);
                        if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
                    }
                    if (recordUndo) Undo.RecordObject(go.transform, "Flatten 2D Drift");
                    Vector3 p = go.transform.position;
                    go.transform.position = new Vector3(p.x, p.y, 0f);
                    Vector3 e = go.transform.eulerAngles;
                    go.transform.eulerAngles = new Vector3(0f, 0f, e.z);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);

                    BoxCollider2D box = recordUndo ? GetOrAddComponentUndo<BoxCollider2D>(go) : (go.GetComponent<BoxCollider2D>() ?? go.AddComponent<BoxCollider2D>());
                    if (recordUndo) Undo.RecordObject(box, "Make Solid Ground");
                    box.isTrigger = false;
                    box.usedByEffector = false;
                    box.sharedMaterial = settings.GetOrCreateFrictionlessMaterial();
                    float inset = box.edgeRadius * 2f;
                    box.size = new Vector2(Mathf.Max(0.05f, tightSize.x - inset), Mathf.Max(0.05f, tightSize.y - inset));
                    box.offset = tightCenter;
                    EditorUtility.SetDirty(box);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                    resultMsg = $"\u2713 Converted '{go.name}' to Solid Ground ({tightSize.x:F2} \u00d7 {tightSize.y:F2})";
                    break;
                }

                case ComponentRecipeType.OneWayPlatform:
                {
                    if (recordUndo) Undo.RecordObject(go, "Make One-Way Platform");
                    int layerId = LayerMask.NameToLayer(!string.IsNullOrEmpty(settings.oneWayLayerName) ? settings.oneWayLayerName : "OneWayPlatform");
                    if (layerId != -1) go.layer = layerId;
                    BoxCollider2D box = recordUndo ? GetOrAddComponentUndo<BoxCollider2D>(go) : (go.GetComponent<BoxCollider2D>() ?? go.AddComponent<BoxCollider2D>());
                    if (recordUndo) Undo.RecordObject(box, "Make One-Way Platform");
                    box.isTrigger = false;
                    box.usedByEffector = true;
                    box.sharedMaterial = settings.GetOrCreateFrictionlessMaterial();
                    float inset = box.edgeRadius * 2f;
                    box.size = new Vector2(Mathf.Max(0.05f, tightSize.x - inset), Mathf.Max(0.05f, tightSize.y - inset));
                    box.offset = tightCenter;
                    EditorUtility.SetDirty(box);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(box);

                    PlatformEffector2D eff = recordUndo ? GetOrAddComponentUndo<PlatformEffector2D>(go) : (go.GetComponent<PlatformEffector2D>() ?? go.AddComponent<PlatformEffector2D>());
                    if (recordUndo) Undo.RecordObject(eff, "Make One-Way Platform");
                    eff.useOneWay = true;
                    eff.useOneWayGrouping = true;
                    eff.surfaceArc = 160f;
                    EditorUtility.SetDirty(eff);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(eff);
                    resultMsg = $"\u2713 Configured '{go.name}' as One-Way Platform (160\u00b0 arc)";
                    break;
                }

                case ComponentRecipeType.PlayableHero:
                {
                    if (recordUndo) Undo.RecordObject(go, "Make Playable Hero");
                    string pTag = !string.IsNullOrEmpty(settings.playerTag) ? settings.playerTag : "Player";
                    try { go.tag = pTag; } catch { }
                    if (sr != null)
                    {
                        if (recordUndo) Undo.RecordObject(sr, "Make Playable Hero");
                        sr.sortingLayerName = "Gameplay";
                        EditorUtility.SetDirty(sr);
                        if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
                    }
                    Rigidbody2D rb = recordUndo ? GetOrAddComponentUndo<Rigidbody2D>(go) : (go.GetComponent<Rigidbody2D>() ?? go.AddComponent<Rigidbody2D>());
                    if (recordUndo) Undo.RecordObject(rb, "Make Playable Hero");
                    rb.bodyType = RigidbodyType2D.Dynamic;
                    rb.freezeRotation = true;
                    rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                    rb.gravityScale = 3.6f;
                    EditorUtility.SetDirty(rb);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(rb);

                    CapsuleCollider2D cap = recordUndo ? GetOrAddComponentUndo<CapsuleCollider2D>(go) : (go.GetComponent<CapsuleCollider2D>() ?? go.AddComponent<CapsuleCollider2D>());
                    if (recordUndo) Undo.RecordObject(cap, "Make Playable Hero");
                    cap.direction = CapsuleDirection2D.Vertical;
                    cap.size = tightSize;
                    cap.offset = tightCenter;
                    cap.sharedMaterial = settings.GetOrCreateFrictionlessMaterial();
                    EditorUtility.SetDirty(cap);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(cap);
                    resultMsg = $"\u2713 Made '{go.name}' Playable Hero (RB2D + Capsule {tightSize.x:F2} \u00d7 {tightSize.y:F2})";
                    break;
                }

                case ComponentRecipeType.TriggerZone:
                {
                    BoxCollider2D box = recordUndo ? GetOrAddComponentUndo<BoxCollider2D>(go) : (go.GetComponent<BoxCollider2D>() ?? go.AddComponent<BoxCollider2D>());
                    if (recordUndo) Undo.RecordObject(box, "Make Trigger Zone");
                    box.isTrigger = true;
                    float inset = box.edgeRadius * 2f;
                    box.size = new Vector2(Mathf.Max(0.1f, tightSize.x - inset), Mathf.Max(0.1f, tightSize.y - inset));
                    box.offset = tightCenter;
                    EditorUtility.SetDirty(box);
                    if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                    resultMsg = $"\u2713 Set '{go.name}' as Trigger Zone ({tightSize.x:F2} \u00d7 {tightSize.y:F2})";
                    break;
                }
            }

            if (recordUndo && grp >= 0)
            {
                Undo.CollapseUndoOperations(grp);
            }
            EditorUtility.SetDirty(go);
            if (isPrefabInstance) PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            Physics2D.SyncTransforms();
            SceneView.RepaintAll();
            return resultMsg;
        }

        // =========================================================================
        // Section 4 (Quick Create): 1-Click 2D Foundations
        // =========================================================================

        public static GameObject CreateSnagFreeTilemapGrid()
        {
            SetupStandard2DLayersAndTags();
            Kickstart2DSettings settings = Kickstart2DSettings.GetOrCreateSettings();

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create Snag-Free Tilemap Grid");

            GameObject gridGo = new GameObject("Grid_2D");
            gridGo.transform.position = Vector3.zero;
            gridGo.AddComponent<Grid>();

            GameObject tilemapGo = new GameObject("Tilemap_Ground");
            tilemapGo.transform.SetParent(gridGo.transform);
            tilemapGo.transform.localPosition = Vector3.zero;
            int groundLayer = LayerMask.NameToLayer(!string.IsNullOrEmpty(settings.groundLayerName) ? settings.groundLayerName : "Ground");
            if (groundLayer != -1) tilemapGo.layer = groundLayer;

            tilemapGo.AddComponent<Tilemap>();
            var tr = tilemapGo.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "Gameplay";
            tr.sortingOrder = 0;

            var tCol = tilemapGo.AddComponent<TilemapCollider2D>();
#if UNITY_6000_0_OR_NEWER
            tCol.compositeOperation = Collider2D.CompositeOperation.Merge;
#else
            tCol.usedByComposite = true;
#endif
            var rb = tilemapGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;

            var comp = tilemapGo.AddComponent<CompositeCollider2D>();
            comp.sharedMaterial = settings.GetOrCreateFrictionlessMaterial();
            comp.GenerateGeometry();

            Undo.RegisterCreatedObjectUndo(gridGo, "Create Snag-Free Tilemap Grid");
            Undo.CollapseUndoOperations(grp);

            Selection.activeGameObject = tilemapGo;
            EditorGUIUtility.PingObject(tilemapGo);
            Physics2D.SyncTransforms();
            return tilemapGo;
        }


        /// <summary>
        /// Registers recommended 2D project layers ('Ground', 'OneWayPlatform'), tags ('Player', 'Hazard'),
        /// and sorting layers ('Background', 'Gameplay', 'Foreground') cleanly into ProjectSettings/TagManager.asset.
        /// </summary>
        public static bool SetupStandard2DLayersAndTags()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return false;

            using (SerializedObject tagManager = new SerializedObject(assets[0]))
            {
                bool changed = false;

                SerializedProperty tagsProp = tagManager.FindProperty("tags");
                changed |= AddTagIfNotExists(tagsProp, "Player");
                changed |= AddTagIfNotExists(tagsProp, "Hazard");

                SerializedProperty layersProp = tagManager.FindProperty("layers");
                changed |= AddLayerIfNotExists(layersProp, "Ground", 8);
                changed |= AddLayerIfNotExists(layersProp, "OneWayPlatform", 9);

                SerializedProperty sortingLayersProp = tagManager.FindProperty("m_SortingLayers");
                if (sortingLayersProp != null)
                {
                    changed |= AddSortingLayerIfNotExists(sortingLayersProp, "Background");
                    changed |= AddSortingLayerIfNotExists(sortingLayersProp, "Gameplay");
                    changed |= AddSortingLayerIfNotExists(sortingLayersProp, "Foreground");
                }

                if (!changed)
                {
                    return true;
                }

                Undo.RecordObject(assets[0], "Setup Standard 2D Layers & Tags");
                tagManager.ApplyModifiedProperties();
                EditorUtility.SetDirty(assets[0]);
                AssetDatabase.SaveAssets();
            }

            Debug.Log("<color=#8FAD95><b>[Kickstart2D]</b> Standard 2D Layers ('Ground', 'OneWayPlatform'), Tags ('Player', 'Hazard'), and Sorting Layers ('Background', 'Gameplay', 'Foreground') registered successfully.</color>");
            return true;
        }

        private static bool AddTagIfNotExists(SerializedProperty tagsProp, string tagName)
        {
            if (tagsProp == null) return false;
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                var elem = tagsProp.GetArrayElementAtIndex(i);
                if (string.Equals(elem.stringValue, tagName, System.StringComparison.OrdinalIgnoreCase)) return false;
            }
            tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
            tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tagName;
            return true;
        }

        private static bool AddLayerIfNotExists(SerializedProperty layersProp, string layerName, int preferredIndex = 8)
        {
            if (layersProp == null) return false;
            for (int i = 0; i < layersProp.arraySize; i++)
            {
                var elem = layersProp.GetArrayElementAtIndex(i);
                if (string.Equals(elem.stringValue, layerName, System.StringComparison.OrdinalIgnoreCase)) return false;
            }

            if (preferredIndex >= 8 && preferredIndex < layersProp.arraySize)
            {
                var prefElem = layersProp.GetArrayElementAtIndex(preferredIndex);
                if (string.IsNullOrEmpty(prefElem.stringValue))
                {
                    prefElem.stringValue = layerName;
                    return true;
                }
            }

            for (int i = 8; i < layersProp.arraySize && i < 32; i++)
            {
                var elem = layersProp.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(elem.stringValue))
                {
                    elem.stringValue = layerName;
                    return true;
                }
            }
            return false;
        }

        private static bool AddSortingLayerIfNotExists(SerializedProperty sortingLayersProp, string layerName)
        {
            for (int i = 0; i < sortingLayersProp.arraySize; i++)
            {
                var elem = sortingLayersProp.GetArrayElementAtIndex(i);
                var nameProp = elem.FindPropertyRelative("name");
                if (nameProp != null && string.Equals(nameProp.stringValue, layerName, System.StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            int newIndex = sortingLayersProp.arraySize;
            sortingLayersProp.InsertArrayElementAtIndex(newIndex);
            var newElem = sortingLayersProp.GetArrayElementAtIndex(newIndex);
            var newNameProp = newElem.FindPropertyRelative("name");
            var newIdProp = newElem.FindPropertyRelative("uniqueID");
            if (newNameProp != null) newNameProp.stringValue = layerName;
            if (newIdProp != null) newIdProp.intValue = UnityEngine.Random.Range(1000, 999999);
            return true;
        }

        public static string DropSelectionToGround(GameObject[] targets)
        {
            if (Application.isPlaying)
            {
                return "Exit Play Mode before using Drop to Ground.";
            }

            if (targets == null || targets.Length == 0)
            {
                return "Select at least one non-UI GameObject to drop to ground.";
            }

            Physics2D.SyncTransforms();

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Drop to Ground");

            int droppedCount = 0;
            string lastGroundName = string.Empty;
            string lastMissingName = string.Empty;

            for (int i = 0; i < targets.Length; i++)
            {
                GameObject go = targets[i];
                if (go == null || EditorUtility.IsPersistent(go)) continue;
                if (go.GetComponent<Canvas>() != null || go.GetComponent<RectTransform>() != null) continue;

                if (!TryGetObjectBounds2D(go, out Bounds objBounds)) continue;

                float originY = objBounds.min.y + 0.07f;
                Vector2 castOrigin = new Vector2(objBounds.center.x, originY);
                Vector2 castSize = new Vector2(Mathf.Max(0.08f, objBounds.size.x * 0.8f), 0.02f);

                RaycastHit2D[] hits = Physics2D.BoxCastAll(castOrigin, castSize, 0f, Vector2.down, 100f);
                bool foundHit = false;
                RaycastHit2D bestHit = default;
                float bestY = float.NegativeInfinity;

                for (int h = 0; h < hits.Length; h++)
                {
                    RaycastHit2D hit = hits[h];
                    if (hit.collider == null || !hit.collider.enabled || hit.collider.isTrigger) continue;
                    if (hit.collider.transform.IsChildOf(go.transform) || go.transform.IsChildOf(hit.collider.transform)) continue;
                    if (hit.distance <= 0f) continue;
                    if (hit.point.y > objBounds.min.y + 0.05f) continue;

                    if (!foundHit || hit.point.y > bestY)
                    {
                        foundHit = true;
                        bestHit = hit;
                        bestY = hit.point.y;
                    }
                }

                if (!foundHit)
                {
                    lastMissingName = go.name;
                    continue;
                }

                float deltaY = bestHit.point.y - objBounds.min.y;
                Undo.RecordObject(go.transform, "Drop to Ground");
                Vector3 pos = go.transform.position;
                go.transform.position = new Vector3(pos.x, pos.y + deltaY, pos.z);
                EditorUtility.SetDirty(go.transform);
                if (PrefabUtility.IsPartOfPrefabInstance(go.transform))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                }

                lastGroundName = bestHit.collider.name;
                droppedCount++;
            }

            Undo.CollapseUndoOperations(grp);
            Physics2D.SyncTransforms();

            string status = droppedCount > 0
                ? (droppedCount == 1
                    ? $"Dropped 1 object onto '{lastGroundName}'"
                    : $"Dropped {droppedCount} objects to ground")
                : (!string.IsNullOrEmpty(lastMissingName)
                    ? $"No solid ground found beneath '{lastMissingName}'"
                    : "No eligible non-UI scene objects with Collider2D or SpriteRenderer found.");

            if (!Application.isBatchMode && SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.ShowNotification(new GUIContent(status));
            }
            return status;
        }

        private static bool TryGetObjectBounds2D(GameObject go, out Bounds bounds)
        {
            var cols = go.GetComponentsInChildren<Collider2D>(false);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].enabled && !cols[i].isTrigger)
                {
                    bounds = cols[i].bounds;
                    return true;
                }
            }

            var sr = go.GetComponentInChildren<SpriteRenderer>(false);
            if (sr != null && sr.enabled)
            {
                bounds = sr.bounds;
                return true;
            }

            bounds = default;
            return false;
        }

    }
}
