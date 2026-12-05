using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LonesomeCipher.Kickstart2D.Runtime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public partial class Kickstart2DWindow
    {
        // =========================================================================
        // Tab 1: Overview Dashboard
        // =========================================================================

        private void RefreshOverviewTab()
        {
            ScanResult res = DiagnosticRunner.LastResult;
            DiagnosticRunner.HealthSummary health = DiagnosticRunner.CalculateHealthSummary(res);

            if (_overviewHealthScore != null)
            {
                _overviewHealthScore.text = $"{health.OverallPercent}%";
                if (health.OverallPercent >= 90 && (res == null || (res.ErrorCount + res.WarningCount) == 0))
                {
                    _overviewHealthScore.style.color = health.IgnoredCount > 0
                        ? new Color(0.839f, 0.714f, 0.463f, 1f) // Muted amber/sage when findings are ignored
                        : new Color(0.561f, 0.678f, 0.584f, 1f);
                }
                else if (res != null && res.ErrorCount > 0)
                {
                    _overviewHealthScore.style.color = new Color(0.973f, 0.443f, 0.443f, 1f);
                }
                else
                {
                    _overviewHealthScore.style.color = new Color(0.984f, 0.749f, 0.141f, 1f);
                }
            }

            if (_overviewHealthBadge != null)
            {
                _overviewHealthBadge.text = health.StatusLabel;
                _overviewHealthBadge.RemoveFromClassList("issue-badge-success");
                _overviewHealthBadge.RemoveFromClassList("issue-badge-warning");
                _overviewHealthBadge.RemoveFromClassList("issue-badge-danger");
                _overviewHealthBadge.RemoveFromClassList("issue-badge-ignored");
                if (res != null && res.ErrorCount > 0)
                {
                    _overviewHealthBadge.AddToClassList("issue-badge-danger");
                }
                else if (res != null && res.WarningCount > 0)
                {
                    _overviewHealthBadge.AddToClassList("issue-badge-warning");
                }
                else if (health.IgnoredCount > 0)
                {
                    _overviewHealthBadge.AddToClassList("issue-badge-ignored");
                }
                else
                {
                    _overviewHealthBadge.AddToClassList("issue-badge-success");
                }
            }

            if (_overviewHealthSummary != null)
            {
                _overviewHealthSummary.text = health.SummaryText;
            }

            UpdateOverviewCategoryBar(_overviewBarValPhysics, _overviewBarFillPhysics, health.PhysicsPercent);
            UpdateOverviewCategoryBar(_overviewBarValRendering, _overviewBarFillRendering, health.RenderingPercent);
            UpdateOverviewCategoryBar(_overviewBarValCode, _overviewBarFillCode, health.CodeAssetsPercent);
            UpdateOverviewCategoryBar(_overviewBarValSetup, _overviewBarFillSetup, health.SceneSetupPercent);

            int activeIssues = res != null ? (res.ErrorCount + res.WarningCount) : 0;
            if (_overviewBtnOpenDoctor != null)
            {
                _overviewBtnOpenDoctor.RemoveFromClassList("btn-primary");
                _overviewBtnOpenDoctor.RemoveFromClassList("btn-secondary");
                _overviewBtnOpenDoctor.AddToClassList(activeIssues > 0 ? "btn-primary" : "btn-secondary");
            }

            DiagnosticRunner.SceneResourceSnapshot snap = DiagnosticRunner.CollectSceneResourceSnapshot();
            if (_overviewMetricSprites != null) _overviewMetricSprites.text = snap.SpritesCount.ToString();
            if (_overviewMetricSpritesSub != null) _overviewMetricSpritesSub.text = "Active sprite renderers";
            if (_overviewMetricPhysics != null) _overviewMetricPhysics.text = $"{snap.DynamicRigidbodiesCount} / {snap.Colliders2DCount}";
            if (_overviewMetricPhysicsSub != null) _overviewMetricPhysicsSub.text = "Dynamic RB / Colliders";
            if (_overviewMetricMaterials != null) _overviewMetricMaterials.text = snap.UniqueMaterialsCount.ToString();
            if (_overviewMetricMaterialsSub != null) _overviewMetricMaterialsSub.text = "Unique sprite materials";

            if (Application.isPlaying)
            {
                UpdateOverviewPlayModeTelemetry();
            }
            else
            {
                if (_overviewMetricTexturesTitle != null) _overviewMetricTexturesTitle.text = "TEXTURES";
                if (_overviewMetricTextures != null) _overviewMetricTextures.text = $"{snap.TextureMemoryMb:0.0} MB";
                if (_overviewMetricTexturesSub != null) _overviewMetricTexturesSub.text = "Scene sprite texture memory";
            }

            RefreshQuickGuidePlaygroundButton();
        }

        private void UpdateOverviewPlayModeTelemetry()
        {
            if (_overviewMetricTexturesTitle != null) _overviewMetricTexturesTitle.text = "LIVE FPS";
            if (_overviewMetricTextures != null) _overviewMetricTextures.text = $"{Mathf.RoundToInt(_smoothedPlayModeFps)} FPS";
            if (_overviewMetricTexturesSub != null) _overviewMetricTexturesSub.text = "Play Mode frame rate";
        }

        private static void UpdateOverviewCategoryBar(Label valLabel, VisualElement fillEl, int percent)
        {
            int clamped = Mathf.Clamp(percent, 0, 100);
            if (valLabel != null)
            {
                valLabel.text = $"{clamped}%";
                valLabel.style.color = clamped >= 90
                    ? new Color(0.561f, 0.678f, 0.584f, 1f)
                    : (clamped >= 60
                        ? new Color(0.984f, 0.749f, 0.141f, 1f)
                        : new Color(0.973f, 0.443f, 0.443f, 1f));
            }
            if (fillEl != null)
            {
                fillEl.style.width = Length.Percent(clamped);
                fillEl.style.backgroundColor = clamped >= 90
                    ? new Color(0.561f, 0.678f, 0.584f, 1f)
                    : (clamped >= 60
                        ? new Color(0.984f, 0.749f, 0.141f, 1f)
                        : new Color(0.863f, 0.149f, 0.149f, 1f));
            }
        }

        // =========================================================================
        // Quick Guide & 1-Click Starter Playground Launcher
        // =========================================================================

        private void RefreshQuickGuidePlaygroundButton()
        {
            bool imported = KickstartSampleLauncher.IsStarterPlaygroundImported();
            string label = imported
                ? "Open Starter Playground"
                : "Import & Open Starter Playground";
            if (_guideBtnStarterPlayground != null) _guideBtnStarterPlayground.text = label;
            if (_overviewQuickPlayground != null) _overviewQuickPlayground.text = label;
            if (_guideBtnResetPlayground != null)
            {
                _guideBtnResetPlayground.style.display = imported ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void LaunchStarterPlaygroundAction()
        {
            bool ok = KickstartSampleLauncher.OpenStarterPlayground(out string status);
            UpdatePlaygroundStatusLabel(status, ok);
            RefreshQuickGuidePlaygroundButton();
            ShowActionToast(status);
        }

        private void ResetStarterPlaygroundAction()
        {
            bool ok = KickstartSampleLauncher.ResetStarterPlaygroundToCleanDefault(out string status, confirmWithDialog: true);
            UpdatePlaygroundStatusLabel(status, ok);
            RefreshQuickGuidePlaygroundButton();
            if (ok)
            {
                RunDoctorScanInternal(showToast: false);
                SyncWithActiveScene();
            }
            ShowActionToast(status);
        }

        private void UpdatePlaygroundStatusLabel(string status, bool ok)
        {
            if (_guideLblPlaygroundStatus != null)
            {
                _guideLblPlaygroundStatus.text = status;
                _guideLblPlaygroundStatus.style.display = string.IsNullOrEmpty(status) ? DisplayStyle.None : DisplayStyle.Flex;
                _guideLblPlaygroundStatus.style.color = ok
                    ? new Color(0.561f, 0.678f, 0.584f, 1f)
                    : new Color(0.984f, 0.749f, 0.141f, 1f);
            }
        }

    }
}
