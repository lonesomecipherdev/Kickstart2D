using UnityEditor;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Zero-dependency public automation facade for Kickstart2D v1.0.0.
    /// Allows external tools or optional Unity MCP extensions to trigger diagnostics,
    /// auto-fixes, SceneView 2D modes, and Playtest camera positioning without coupling to UI internals.
    /// </summary>
    public static class Kickstart2DAPI
    {
        public static int RunDiagnostics()
        {
            var prefs = Kickstart2DUserPrefs.instance;
            var result = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                prefs != null && prefs.IncludeExperimental,
                prefs != null ? prefs.ResolveSpawnCheckPlayer() : null);

            if (EditorWindow.HasOpenInstances<Kickstart2DWindow>())
            {
                Kickstart2DWindow.SyncWithActiveScene();
            }
            return result != null ? result.Findings.Count : 0;
        }

        public static int AutoResolveAllIssues()
        {
            var prefs = Kickstart2DUserPrefs.instance;
            var report = DiagnosticRunner.ApplySafeFixes(
                ScanScope.ActiveScene,
                prefs != null && prefs.IncludeExperimental,
                prefs != null ? prefs.ResolveSpawnCheckPlayer() : null);

            if (EditorWindow.HasOpenInstances<Kickstart2DWindow>())
            {
                Kickstart2DWindow.SyncWithActiveScene();
            }
            return report.AppliedCount;
        }

        public static bool Set2DSceneMode(string mode)
        {
            if (string.IsNullOrWhiteSpace(mode)) return false;

            string key = mode.Trim().ToLowerInvariant();
            KickstartEnvironmentBuilder.WorkspacePreset preset;
            if (key == "tilegrid" || key == "tile" || key == "grid" || key == "1.0")
            {
                preset = KickstartEnvironmentBuilder.WorkspacePreset.TileGrid;
            }
            else if (key == "finedetail" || key == "fine" || key == "0.25")
            {
                preset = KickstartEnvironmentBuilder.WorkspacePreset.FineDetail;
            }
            else if (key == "freehand" || key == "freehandart" || key == "art")
            {
                preset = KickstartEnvironmentBuilder.WorkspacePreset.FreehandArt;
            }
            else
            {
                return false;
            }

            KickstartEnvironmentBuilder.ApplyWorkspacePreset(preset);
            SceneView.RepaintAll();
            return true;
        }

        public static bool MovePlayerToSceneCamera()
        {
            GameObject player = KickstartActionLinker.FindScenePlayer();
            if (player == null) return false;

            SceneView sv = SceneView.lastActiveSceneView;
            Vector3 targetPos = sv != null ? sv.pivot : Vector3.zero;
            targetPos.z = 0f;

            Undo.RecordObject(player.transform, "Move Player to Scene Camera");
            player.transform.position = targetPos;
            Physics2D.SyncTransforms();
            EditorUtility.SetDirty(player);
            SceneView.RepaintAll();
            return true;
        }
    }
}
