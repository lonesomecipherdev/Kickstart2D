using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public static class KickstartSampleLauncher
    {
        public const string PackageId = "com.lonesomecipherdev.kickstart2d";

        public static bool TryFindStarterSample(out Sample sample)
        {
            sample = default;
            try
            {
                IEnumerable<Sample> samples = Sample.FindByPackage(PackageId, null);
                if (samples == null) return false;

                foreach (Sample s in samples)
                {
                    sample = s;
                    return true;
                }
            }
            catch
            {
                // Fall back gracefully when package/sample is not yet registered in PackageManager
            }
            return false;
        }

        public static bool IsStarterPlaygroundImported()
        {
            return TryFindStarterSample(out Sample sample) && sample.isImported;
        }

        [MenuItem("Tools/Kickstart2D/Open Starter Playground", priority = 50)]
        public static void OpenStarterPlaygroundMenu()
        {
            OpenStarterPlayground(out _);
        }

        [MenuItem("Tools/Kickstart2D/Reset Starter Playground to Clean Default", priority = 51)]
        public static void ResetStarterPlaygroundMenu()
        {
            ResetStarterPlaygroundToCleanDefault(out _, confirmWithDialog: true);
        }

        public static bool ResetStarterPlaygroundToCleanDefault(out string statusMessage, bool confirmWithDialog = true)
        {
            if (Application.isPlaying)
            {
                statusMessage = "Exit Play Mode before resetting the Starter Playground.";
                Debug.LogWarning($"[Kickstart2D] {statusMessage}");
                return false;
            }

            if (!TryFindStarterSample(out Sample sample))
            {
                statusMessage = "Starter Playground sample is not registered yet. Opening Package Manager for Kickstart2D.";
                UnityEditor.PackageManager.UI.Window.Open(PackageId);
                return false;
            }

            if (confirmWithDialog && !Application.isBatchMode)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Reset Starter Playground to Clean Default?",
                    "Re-import a fresh copy of Starter Playground? This resets local edits inside Assets/Samples/Kickstart2D/.../Starter 4-Zone 2D Playground.",
                    "Reset to Clean Default",
                    "Cancel");
                if (!confirmed)
                {
                    statusMessage = "Cancelled resetting Starter Playground.";
                    return false;
                }
            }

            try
            {
                if (!sample.Import(Sample.ImportOptions.OverridePreviousImports))
                {
                    statusMessage = "Sample re-import did not complete. Opening Package Manager for Kickstart2D.";
                    UnityEditor.PackageManager.UI.Window.Open(PackageId);
                    return false;
                }
                AssetDatabase.Refresh();

                string scenePath = FindSceneInImportPath(sample.importPath);
                if (string.IsNullOrEmpty(scenePath))
                {
                    statusMessage = $"No .unity scene found inside '{sample.importPath}'. Opening Package Manager.";
                    UnityEditor.PackageManager.UI.Window.Open(PackageId);
                    return false;
                }

                var active = EditorSceneManager.GetActiveScene();
                string normalizedImport = (sample.importPath ?? string.Empty).Replace('\\', '/');
                bool activeIsSampleScene = active.IsValid() && !string.IsNullOrEmpty(active.path) &&
                    (string.Equals(active.path, scenePath, StringComparison.OrdinalIgnoreCase) ||
                     (!string.IsNullOrEmpty(normalizedImport) && active.path.Replace('\\', '/').IndexOf("Starter 4-Zone 2D Playground", StringComparison.OrdinalIgnoreCase) >= 0));

                if (!activeIsSampleScene && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    statusMessage = "Re-imported Starter Playground, but kept current unsaved scene open.";
                    return false;
                }

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                statusMessage = $"Re-initialized clean Starter Playground: {scenePath}";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Could not reset Starter Playground ({ex.Message}). Opening Package Manager.";
                UnityEditor.PackageManager.UI.Window.Open(PackageId);
                return false;
            }
        }

        public static bool OpenStarterPlayground(out string statusMessage)
        {
            if (Application.isPlaying)
            {
                statusMessage = "Exit Play Mode before opening the Starter Playground.";
                Debug.LogWarning($"[Kickstart2D] {statusMessage}");
                return false;
            }

            if (!TryFindStarterSample(out Sample sample))
            {
                statusMessage = "Starter Playground sample is not registered yet. Opening Package Manager for Kickstart2D.";
                UnityEditor.PackageManager.UI.Window.Open(PackageId);
                return false;
            }

            try
            {
                if (!sample.isImported)
                {
                    if (!sample.Import(Sample.ImportOptions.None))
                    {
                        statusMessage = "Sample import did not complete. Opening Package Manager for Kickstart2D.";
                        UnityEditor.PackageManager.UI.Window.Open(PackageId);
                        return false;
                    }
                    AssetDatabase.Refresh();
                }

                string scenePath = FindSceneInImportPath(sample.importPath);
                if (string.IsNullOrEmpty(scenePath))
                {
                    statusMessage = $"No .unity scene found inside '{sample.importPath}'. Opening Package Manager.";
                    UnityEditor.PackageManager.UI.Window.Open(PackageId);
                    return false;
                }

                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    statusMessage = "Cancelled opening Starter Playground to preserve unsaved scene changes.";
                    return false;
                }

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                statusMessage = $"Opened Starter Playground: {scenePath}";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Could not open Starter Playground ({ex.Message}). Opening Package Manager.";
                UnityEditor.PackageManager.UI.Window.Open(PackageId);
                return false;
            }
        }

        private static string FindSceneInImportPath(string importPath)
        {
            if (string.IsNullOrEmpty(importPath)) return string.Empty;

            string normalized = importPath.Replace('\\', '/');
            int assetsIdx = normalized.IndexOf("Assets/", StringComparison.OrdinalIgnoreCase);
            string searchRoot = assetsIdx >= 0 ? normalized.Substring(assetsIdx) : normalized;

            if (!AssetDatabase.IsValidFolder(searchRoot)) return string.Empty;

            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { searchRoot });
            if (sceneGuids == null || sceneGuids.Length == 0) return string.Empty;

            return AssetDatabase.GUIDToAssetPath(sceneGuids[0]);
        }
    }
}
