using UnityEditor;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public static class Kickstart2DMenus
    {
        public static bool IsUiObject(GameObject go)
        {
            if (go == null) return false;
            return go.GetComponent<Canvas>() != null || go.GetComponent<RectTransform>() != null;
        }

        public static GameObject ApplyOrSpawnRecipe(KickstartEnvironmentBuilder.ComponentRecipeType recipe, string displayLabel)
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                SceneView sv = SceneView.lastActiveSceneView;
                Vector3 spawnPos = sv != null
                    ? new Vector3(sv.pivot.x, sv.pivot.y, 0f)
                    : KickstartEnvironmentBuilder.GetSceneSpawnCenter();

                Undo.IncrementCurrentGroup();
                int grp = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Create {displayLabel}");

                var created = new GameObject(displayLabel);
                Undo.RegisterCreatedObjectUndo(created, $"Create {displayLabel}");
                created.transform.position = spawnPos;

                var sr = Undo.AddComponent<SpriteRenderer>(created);
                sr.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                Sprite defaultSquare = LoadDefaultSquareSprite();
                if (defaultSquare != null) sr.sprite = defaultSquare;

                if (recipe == KickstartEnvironmentBuilder.ComponentRecipeType.SolidGround)
                {
                    created.transform.localScale = new Vector3(4f, 1f, 1f);
                }
                else if (recipe == KickstartEnvironmentBuilder.ComponentRecipeType.OneWayPlatform)
                {
                    created.transform.localScale = new Vector3(3f, 0.4f, 1f);
                }
                else if (recipe == KickstartEnvironmentBuilder.ComponentRecipeType.PlayableHero)
                {
                    sr.color = new Color(0.561f, 0.678f, 0.584f, 1f);
                }
                else if (recipe == KickstartEnvironmentBuilder.ComponentRecipeType.TriggerZone)
                {
                    sr.color = new Color(0.984f, 0.749f, 0.141f, 0.25f);
                }

                KickstartEnvironmentBuilder.ApplyComponentRecipe(created, recipe);
                Undo.CollapseUndoOperations(grp);

                Selection.activeGameObject = created;
                EditorGUIUtility.PingObject(created);
                return created;
            }

            Undo.IncrementCurrentGroup();
            int applyGrp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Apply {displayLabel}");

            int appliedCount = 0;
            int skippedUiCount = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                GameObject go = selected[i];
                if (go == null) continue;
                if (IsUiObject(go))
                {
                    skippedUiCount++;
                    continue;
                }

                KickstartEnvironmentBuilder.ApplyComponentRecipe(go, recipe);
                appliedCount++;
            }

            Undo.CollapseUndoOperations(applyGrp);

            if (skippedUiCount > 0 && appliedCount == 0)
            {
                Debug.LogWarning("[Kickstart2D] Skipped Canvas/RectTransform UI selection: 2D Physics Recipes apply only to non-UI GameObjects.");
            }

            return null;
        }

        private static Sprite LoadDefaultSquareSprite()
        {
            Sprite pkgSquare = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png");
            if (pkgSquare != null) return pkgSquare;
            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        }

        // =========================================================================
        // GameObject Creation & Recipes
        // =========================================================================

        [MenuItem("GameObject/Kickstart2D/Snag-Free Tilemap Grid (Composite)", false, 10)]
        private static void MenuCreateSnagFreeTilemapGrid()
        {
            KickstartEnvironmentBuilder.CreateSnagFreeTilemapGrid();
        }

        [MenuItem("GameObject/Kickstart2D/Recipes/Solid Ground", false, 20)]
        private static void MenuRecipeSolidGround() =>
            ApplyOrSpawnRecipe(KickstartEnvironmentBuilder.ComponentRecipeType.SolidGround, "Solid Ground");

        [MenuItem("GameObject/Kickstart2D/Recipes/One-Way Ledge", false, 21)]
        private static void MenuRecipeOneWayLedge() =>
            ApplyOrSpawnRecipe(KickstartEnvironmentBuilder.ComponentRecipeType.OneWayPlatform, "One-Way Ledge");

        [MenuItem("GameObject/Kickstart2D/Recipes/Hero", false, 22)]
        private static void MenuRecipeHero() =>
            ApplyOrSpawnRecipe(KickstartEnvironmentBuilder.ComponentRecipeType.PlayableHero, "Hero");

        [MenuItem("GameObject/Kickstart2D/Recipes/Trigger Zone", false, 23)]
        private static void MenuRecipeTriggerZone() =>
            ApplyOrSpawnRecipe(KickstartEnvironmentBuilder.ComponentRecipeType.TriggerZone, "Trigger Zone");

        [MenuItem("GameObject/Kickstart2D/Recipes/Solid Ground", true)]
        [MenuItem("GameObject/Kickstart2D/Recipes/One-Way Ledge", true)]
        [MenuItem("GameObject/Kickstart2D/Recipes/Hero", true)]
        [MenuItem("GameObject/Kickstart2D/Recipes/Trigger Zone", true)]
        private static bool ValidateRecipeSelection()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0) return true; // 0 selection spawns at View Center

            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] != null && !IsUiObject(selected[i]))
                {
                    return true;
                }
            }
            return false;
        }

        // =========================================================================
        // GameObject 2D Utilities & Context Actions
        // =========================================================================

        [MenuItem("GameObject/Kickstart2D/Utilities/Drop to Ground", false, 25)]
        private static void MenuDropToGround()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0) return;
            KickstartEnvironmentBuilder.DropSelectionToGround(selected);
        }

        [MenuItem("GameObject/Kickstart2D/Utilities/Drop to Ground", true, 25)]
        private static bool ValidateDropToGround()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length < 1) return false;
            for (int i = 0; i < selected.Length; i++)
            {
                GameObject go = selected[i];
                if (go != null && !IsUiObject(go) && !EditorUtility.IsPersistent(go))
                {
                    return true;
                }
            }
            return false;
        }

        [MenuItem("GameObject/Kickstart2D/Utilities/Fit Collider to Sprite", false, 40)]
        private static void MenuFitColliderToSprite()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0) return;
            KickstartEnvironmentBuilder.AutoFitSelectionCollider2D(selected, out _);
        }

        [MenuItem("GameObject/Kickstart2D/Utilities/Flatten 2D Drift", false, 41)]
        private static void MenuFlatten2DDrift()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0) return;
            KickstartEnvironmentBuilder.Flatten2DDrift(selected);
        }

        [MenuItem("GameObject/Kickstart2D/Utilities/Snap to Grid", false, 42)]
        private static void MenuSnapToGrid()
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0) return;
            KickstartEnvironmentBuilder.SnapSelectionToActiveGrid(selected);
        }

        [MenuItem("GameObject/Kickstart2D/Utilities/Fit Collider to Sprite", true)]
        [MenuItem("GameObject/Kickstart2D/Utilities/Flatten 2D Drift", true)]
        [MenuItem("GameObject/Kickstart2D/Utilities/Snap to Grid", true)]
        public static bool ValidateHasAtLeastOneSelection()
        {
            return Selection.gameObjects != null && Selection.gameObjects.Length >= 1;
        }

        // =========================================================================
        // GameObject Multi-Align (>= 2 Objects Required)
        // =========================================================================

        [MenuItem("GameObject/Kickstart2D/Align/Align Bottom", false, 60)]
        private static void MenuAlignBottom() => AlignSelected(KickstartEnvironmentBuilder.MultiAlignMode.Bottom);

        [MenuItem("GameObject/Kickstart2D/Align/Align Left", false, 61)]
        private static void MenuAlignLeft() => AlignSelected(KickstartEnvironmentBuilder.MultiAlignMode.Left);

        [MenuItem("GameObject/Kickstart2D/Align/Align Center X", false, 62)]
        private static void MenuAlignCenterX() => AlignSelected(KickstartEnvironmentBuilder.MultiAlignMode.CenterX);

        [MenuItem("GameObject/Kickstart2D/Align/Distribute Horizontally", false, 63)]
        private static void MenuDistributeHorizontally() => AlignSelected(KickstartEnvironmentBuilder.MultiAlignMode.DistributeH);

        [MenuItem("GameObject/Kickstart2D/Align/Align Bottom", true)]
        [MenuItem("GameObject/Kickstart2D/Align/Align Left", true)]
        [MenuItem("GameObject/Kickstart2D/Align/Align Center X", true)]
        [MenuItem("GameObject/Kickstart2D/Align/Distribute Horizontally", true)]
        public static bool ValidateMultiAlignSelection()
        {
            return Selection.gameObjects != null && Selection.gameObjects.Length >= 2;
        }

        private static void AlignSelected(KickstartEnvironmentBuilder.MultiAlignMode mode)
        {
            GameObject[] selected = Selection.gameObjects;
            if (selected == null || selected.Length < 2) return;
            KickstartEnvironmentBuilder.AlignSelection(selected, mode);
        }

        [MenuItem("CONTEXT/SpriteRenderer/Kickstart2D: Fit Collider2D", false, 100)]
        private static void ContextFitCollider2D(MenuCommand command)
        {
            if (command.context is SpriteRenderer sr && sr != null)
            {
                KickstartEnvironmentBuilder.AutoFitSelectionCollider2D(new[] { sr.gameObject }, out _);
            }
        }
    }
}
