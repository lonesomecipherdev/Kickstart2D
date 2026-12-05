using System;
using System.IO;
using LonesomeCipher.Kickstart2D.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LonesomeCipher.Kickstart2D.Editor.Tests
{
    public class Kickstart2DPass2Tests
    {
        private const string TempAssetFolder = "Assets/__Kickstart2DPass2TestTemp";

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            KickstartKinematicsCalculator.ClearSavedTweaks();
            KickstartKinematicsCalculator.ClearCapturedScenePivot();
            KickstartKinematicsCalculator.TestAtSceneCameraOnPlay = false;
        }

        [TearDown]
        public void TearDown()
        {
            KickstartKinematicsCalculator.ClearSavedTweaks();
            KickstartKinematicsCalculator.ClearCapturedScenePivot();
            KickstartKinematicsCalculator.TestAtSceneCameraOnPlay = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            if (AssetDatabase.IsValidFolder(TempAssetFolder))
            {
                AssetDatabase.DeleteAsset(TempAssetFolder);
                AssetDatabase.Refresh();
            }
        }

        private void EnsureTempFolder()
        {
            if (!AssetDatabase.IsValidFolder(TempAssetFolder))
            {
                AssetDatabase.CreateFolder("Assets", "__Kickstart2DPass2TestTemp");
            }
        }

        private Texture2D CreateTempSpriteSheet(string fileName, int cols, int rows, int cellPx, out Sprite[] sprites)
        {
            EnsureTempFolder();
            string path = $"{TempAssetFolder}/{fileName}";
            int w = cols * cellPx;
            int h = rows * cellPx;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var fill = new Color32[w * h];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(120, 200, 140, 255);
            tex.SetPixels32(fill);
            tex.Apply();

            string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", path);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var opts = new KickstartAssetStudio.ImportOptions
            {
                IsSingleSprite = false,
                Columns = cols,
                Rows = rows,
                AutoRemoveSolidBg = false,
                AutoScaleHeroHeight = false,
                ManualPpu = 32
            };
            var res = KickstartAssetStudio.ConfigureAndSliceAsset(path, opts);
            Assert.IsTrue(res.Success, res.Message);
            sprites = res.Frames;
            return res.Texture;
        }

        [Test]
        public void AssetStudio_LosslessInPlaceClipRebuild_PreservesGuidLoopTimeEventsAndTrailingKey()
        {
            Texture2D sheet = CreateTempSpriteSheet("TestSheet.png", 4, 1, 32, out Sprite[] frames);
            Assert.AreEqual(4, frames.Length);

            var specs = new[]
            {
                new KickstartAssetStudio.AnimationStateSpec
                {
                    StateName = "Idle",
                    Enabled = true,
                    SheetOverride = sheet,
                    StartFrame = 0,
                    EndFrame = 3,
                    Fps = 10,
                    Speed = 1f,
                    Loop = true
                }
            };

            var firstBuild = KickstartAssetStudio.BuildCharacterAnimatorAndClips("Pass2Hero", sheet, specs);
            Assert.IsTrue(firstBuild.Success, firstBuild.Message);

            // Clean up generated folder under Assets/Kickstart2D_Assets in finally
            string generatedFolder = firstBuild.FolderPath;
            try
            {
                AnimatorState idleState = firstBuild.Controller.layers[0].stateMachine.states[0].state;
                var clip = idleState.motion as AnimationClip;
                Assert.NotNull(clip);

                string clipPath = AssetDatabase.GetAssetPath(clip);
                string origGuid = AssetDatabase.AssetPathToGUID(clipPath);
                string ctrlGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(firstBuild.Controller));

                // Customize loopTime = false and add an AnimationEvent
                AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                clipSettings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
                AnimationUtility.SetAnimationEvents(clip, new[]
                {
                    new AnimationEvent { functionName = "OnFootstep", time = 0.1f }
                });

                // Check trailing keyframe at frameCount / fps (4 / 10 = 0.4s)
                EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
                ObjectReferenceKeyframe[] keysBefore = AnimationUtility.GetObjectReferenceCurve(clip, spriteBinding);
                Assert.AreEqual(5, keysBefore.Length);
                Assert.AreEqual(0.4f, keysBefore[4].time, 0.001f);

                // Rebuild in-place with 2 frames at 20 fps
                specs[0].EndFrame = 1;
                specs[0].Fps = 20;
                specs[0].Loop = true; // Should NOT overwrite customized loopTime = false on existing clip
                var secondBuild = KickstartAssetStudio.BuildCharacterAnimatorAndClips("Pass2Hero", sheet, specs, firstBuild.Controller);
                Assert.IsTrue(secondBuild.Success, secondBuild.Message);

                Assert.AreEqual(ctrlGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(secondBuild.Controller)));
                Assert.AreEqual(origGuid, AssetDatabase.AssetPathToGUID(clipPath));

                AnimationClipSettings afterSettings = AnimationUtility.GetAnimationClipSettings(clip);
                Assert.IsFalse(afterSettings.loopTime, "Existing loopTime should be preserved on in-place rebuild.");

                AnimationEvent[] afterEvents = AnimationUtility.GetAnimationEvents(clip);
                Assert.AreEqual(1, afterEvents.Length);
                Assert.AreEqual("OnFootstep", afterEvents[0].functionName);

                ObjectReferenceKeyframe[] keysAfter = AnimationUtility.GetObjectReferenceCurve(clip, spriteBinding);
                Assert.AreEqual(3, keysAfter.Length);
                Assert.AreEqual(2f / 20f, keysAfter[2].time, 0.001f);
            }
            finally
            {
                if (!string.IsNullOrEmpty(generatedFolder) && AssetDatabase.IsValidFolder(generatedFolder))
                {
                    AssetDatabase.DeleteAsset(generatedFolder);
                    AssetDatabase.Refresh();
                }
            }
        }

        [Test]
        public void PlayModeTweaks_GlobalObjectIdRoundTrip_PersistsPrefabInstanceOverridesAndUndoes()
        {
            EnsureTempFolder();

            // Create and save a Prefab asset
            var srcGo = new GameObject("HeroPrefab");
            var srcRb = srcGo.AddComponent<Rigidbody2D>();
            srcRb.gravityScale = 3.0f;
            srcRb.linearDamping = 0.1f;
            string prefabPath = $"{TempAssetFolder}/HeroPrefab.prefab";
            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(srcGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(srcGo);

            // Save a scene containing a Prefab instance
            string scenePath = $"{TempAssetFolder}/TweaksTestScene.unity";
            var instance = PrefabUtility.InstantiatePrefab(prefabAsset) as GameObject;
            Assert.NotNull(instance);
            Assert.IsTrue(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scenePath));

            // Also create a runtime-spawned (non-saved) object without GlobalObjectId
            var runtimeOnly = new GameObject("RuntimeEnemy");
            runtimeOnly.hideFlags = HideFlags.DontSave;
            runtimeOnly.AddComponent<Rigidbody2D>();

            // Simulate Play-Mode tweaks directly on the scene Prefab instance
            var instRb = instance.GetComponent<Rigidbody2D>();
            instRb.gravityScale = 5.25f;
            instRb.linearDamping = 1.4f;

            bool captured = KickstartKinematicsCalculator.CapturePlayModeTweaks(
                new[] { instance, runtimeOnly },
                out int capturedCount,
                out int skippedCount,
                out string capMsg);

            Assert.IsTrue(captured, capMsg);
            Assert.AreEqual(1, capturedCount);
            Assert.AreEqual(1, skippedCount);

            // Reset Edit-Mode values back to original prefab values
            instRb.gravityScale = 3.0f;
            instRb.linearDamping = 0.1f;

            var bundle = KickstartKinematicsCalculator.GetSavedTweaksBundle();
            Assert.NotNull(bundle);
            var diffs = KickstartKinematicsCalculator.BuildBeforeAfterDiffLines(bundle);
            Assert.IsTrue(diffs.Exists(d => d.Contains("GravityScale")));

            bool applied = KickstartKinematicsCalculator.ApplyPlayModeTweaks(out int appliedCount, out string applyMsg);
            Assert.IsTrue(applied, applyMsg);
            Assert.AreEqual(1, appliedCount);
            Assert.AreEqual(5.25f, instRb.gravityScale, 0.001f);
            Assert.AreEqual(1.4f, instRb.linearDamping, 0.001f);

            PropertyModification[] mods = PrefabUtility.GetPropertyModifications(instRb);
            Assert.IsTrue(Array.Exists(mods, m => m.propertyPath == "m_GravityScale"), "Expected Prefab instance override for gravityScale.");

            Undo.PerformUndo();
            Assert.AreEqual(3.0f, instRb.gravityScale, 0.001f);
        }

        [Test]
        public void JumpArcFixedStep_AccountsForLinearDamping_AndTestAtCameraDoesNotDirtyScene()
        {
            var noDamp = KickstartKinematicsCalculator.SimulateJumpArcFixedStep(8f, 12f, 3f, 0f);
            var withDamp = KickstartKinematicsCalculator.SimulateJumpArcFixedStep(8f, 12f, 3f, 2.5f);

            Assert.Greater(noDamp.ApexHeight, withDamp.ApexHeight);
            Assert.Greater(noDamp.HorizontalReach, withDamp.HorizontalReach);
            Assert.Greater(noDamp.Points.Length, 4);

            EnsureTempFolder();
            string scenePath = $"{TempAssetFolder}/CleanPivotScene.unity";
            Assert.IsTrue(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scenePath));
            Assert.IsFalse(SceneManager.GetActiveScene().isDirty);

            KickstartKinematicsCalculator.TestAtSceneCameraOnPlay = true;
            if (SceneView.lastActiveSceneView != null)
            {
                Assert.IsTrue(KickstartKinematicsCalculator.CaptureScenePivot(out _));
                Assert.IsFalse(SceneManager.GetActiveScene().isDirty, "Capturing Scene Pivot must never dirty the Edit-Mode scene.");
            }
        }

        [Test]
        public void SceneOverlayRecipesAndFitCollider_WorkOnPrefabInstancesWithoutPixelScanning()
        {
            Texture2D sheet = CreateTempSpriteSheet("BlockSprite.png", 1, 1, 64, out Sprite[] frames);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sheet));
            Assert.IsFalse(importer.isReadable, "Sprite texture must remain non-readable.");

            var go = new GameObject("Platform");
            go.AddComponent<SpriteRenderer>().sprite = frames[0];

            string msg = KickstartEnvironmentBuilder.ApplyComponentRecipe(go, KickstartEnvironmentBuilder.ComponentRecipeType.OneWayPlatform);
            StringAssert.Contains("One-Way Platform", msg);
            var box = go.GetComponent<BoxCollider2D>();
            var eff = go.GetComponent<PlatformEffector2D>();
            Assert.NotNull(box);
            Assert.NotNull(eff);
            Assert.IsTrue(box.usedByEffector);

            int fitted = KickstartEnvironmentBuilder.AutoFitSelectionCollider2D(new[] { go }, out _);
            Assert.AreEqual(1, fitted);
            Assert.IsFalse(importer.isReadable, "Fit Collider must never enable TextureImporter.isReadable.");
        }

        [Test]
        public void GameObjectMenus_RecipesSkipUiCanvas_CreateAtViewCenter_AndMultiAlignValidatesSelection()
        {
            // 1. Confirm floating Scene View Overlay was removed cleanly
            Assert.IsNull(
                typeof(Kickstart2DWindow).Assembly.GetType("LonesomeCipher.Kickstart2D.Editor.Kickstart2DSceneOverlay"),
                "Floating Kickstart2DSceneOverlay must be deleted.");

            // 2. 0 selection spawns a clean 2D GameObject with SolidGround + Undo removes it
            Selection.objects = Array.Empty<UnityEngine.Object>();
            GameObject created = Kickstart2DMenus.ApplyOrSpawnRecipe(
                KickstartEnvironmentBuilder.ComponentRecipeType.SolidGround,
                "Solid Ground");
            Assert.NotNull(created);
            Assert.AreEqual("Solid Ground", created.name);
            Assert.NotNull(created.GetComponent<BoxCollider2D>());

            Undo.PerformUndo();
            Assert.IsTrue(created == null || Selection.activeGameObject != created);

            // 3. UI Canvas / RectTransform objects must NEVER receive BoxCollider2D physics recipes
            var canvasGo = new GameObject("HUD_Canvas", typeof(Canvas), typeof(RectTransform));
            Selection.activeGameObject = canvasGo;
            Kickstart2DMenus.ApplyOrSpawnRecipe(
                KickstartEnvironmentBuilder.ComponentRecipeType.SolidGround,
                "Solid Ground");
            Assert.IsNull(canvasGo.GetComponent<BoxCollider2D>(), "Physics recipe must skip Canvas / RectTransform UI objects.");

            // 4. Multi-Align validator requires >= 2 objects
            Assert.IsFalse(Kickstart2DMenus.ValidateMultiAlignSelection());
            var a = new GameObject("AlignA");
            var b = new GameObject("AlignB");
            Selection.objects = new UnityEngine.Object[] { a, b };
            Assert.IsTrue(Kickstart2DMenus.ValidateMultiAlignSelection());
        }
    }
}
