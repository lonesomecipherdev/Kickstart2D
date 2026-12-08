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
        // Tab 1: 2D Doctor (Deterministic Diagnostics)
        // =========================================================================

        private static string ScopeToLabel(ScanScope scope)
        {
            switch (scope)
            {
                case ScanScope.OpenPrefab: return "Open Prefab";
                case ScanScope.Project: return "Project";
                default: return "Active Scene";
            }
        }

        private static ScanScope LabelToScope(string label)
        {
            if (string.Equals(label, "Open Prefab", StringComparison.Ordinal)) return ScanScope.OpenPrefab;
            if (string.Equals(label, "Project", StringComparison.Ordinal)) return ScanScope.Project;
            return ScanScope.ActiveScene;
        }

        private void RunDoctorScanInternal(bool showToast)
        {
            var prefs = Kickstart2DUserPrefs.instance;
            bool includeExp = prefs != null && prefs.IncludeExperimental;
            GameObject spawnPlayer = prefs != null ? prefs.ResolveSpawnCheckPlayer() : null;

            ScanResult res = DiagnosticRunner.RunScan(_activeDoctorScope, includeExp, spawnPlayer);
            RefreshDoctorTab();
            RefreshOverviewTab();
            UpdateDoctorBadge();
            UpdateSyncTimestampLabel();

            if (showToast && res != null)
            {
                int issues = res.ErrorCount + res.WarningCount;
                ShowActionToast(issues == 0
                    ? $"\u2713 2D Doctor ({ScopeToLabel(_activeDoctorScope)}): 0 issues ({res.ChecksRun.Count} checks passed)"
                    : $"\u2713 2D Doctor ({ScopeToLabel(_activeDoctorScope)}): {res.ErrorCount} error(s), {res.WarningCount} warning(s)");
            }
        }

        private void RunDiagnosticsAction()
        {
            RunDoctorScanInternal(showToast: true);
            SceneView.RepaintAll();
        }

        private void ResolveAllAction()
        {
            var prefs = Kickstart2DUserPrefs.instance;
            bool includeExp = prefs != null && prefs.IncludeExperimental;
            GameObject spawnPlayer = prefs != null ? prefs.ResolveSpawnCheckPlayer() : null;

            ApplyBatchReport report = DiagnosticRunner.ApplySafeFixes(_activeDoctorScope, includeExp, spawnPlayer);
            RefreshDoctorTab();
            RefreshOverviewTab();
            UpdateDoctorBadge();
            SyncWithActiveScene();
            ShowActionToast(report.Message);
        }

        private void CopyDiagnosticReportAction()
        {
            ScanResult res = DiagnosticRunner.LastResult;
            if (res == null && _activeDoctorScope != ScanScope.Project && !Application.isPlaying)
            {
                var prefs = Kickstart2DUserPrefs.instance;
                res = DiagnosticRunner.RunScan(
                    _activeDoctorScope,
                    prefs != null && prefs.IncludeExperimental,
                    prefs != null ? prefs.ResolveSpawnCheckPlayer() : null);
                RefreshDoctorTab();
                RefreshOverviewTab();
                UpdateDoctorBadge();
            }

            EditorGUIUtility.systemCopyBuffer = DiagnosticRunner.BuildMarkdownReport(res);
            ShowActionToast("Copied PII-free diagnostic report to clipboard");
        }

        private void SetDoctorFilter(string category)
        {
            _activeDoctorCategory = string.IsNullOrEmpty(category) ? "All" : category;
            UpdateDoctorFilterPillStyles();
            RenderDoctorIssues();
        }

        private void RefreshDoctorTab()
        {
            UpdateDoctorFilterPillStyles();
            RenderDoctorSummaryAndControls();
            RenderDoctorIssues();
            RenderPassedChecksFoldout();
        }

        private void UpdateDoctorFilterPillStyles()
        {
            ScanResult res = DiagnosticRunner.LastResult;
            int total = 0, physics = 0, rendering = 0, codeAssets = 0;
            if (res != null)
            {
                for (int i = 0; i < res.Findings.Count; i++)
                {
                    Finding f = res.Findings[i];
                    total++;
                    if (string.Equals(f.Category, ScanContext.CategoryPhysics, StringComparison.Ordinal)) physics++;
                    else if (string.Equals(f.Category, ScanContext.CategoryRendering, StringComparison.Ordinal)) rendering++;
                    else if (string.Equals(f.Category, ScanContext.CategoryCodeAndAssets, StringComparison.Ordinal)) codeAssets++;
                }
            }

            SetFilterPillState(_doctorFilterAll, _activeDoctorCategory == "All", "All", total);
            SetFilterPillState(_doctorFilterPhysics, _activeDoctorCategory == ScanContext.CategoryPhysics, "Physics", physics);
            SetFilterPillState(_doctorFilterRendering, _activeDoctorCategory == ScanContext.CategoryRendering, "Rendering", rendering);
            SetFilterPillState(_doctorFilterCode, _activeDoctorCategory == ScanContext.CategoryCodeAndAssets, "Code & Assets", codeAssets);
        }

        private static void SetFilterPillState(Button btn, bool active, string label, int count)
        {
            if (btn == null) return;
            btn.text = count > 0 ? $"{label} ({count})" : label;
            if (active) btn.AddToClassList("doctor-filter-pill-active");
            else btn.RemoveFromClassList("doctor-filter-pill-active");
        }

        private void RenderDoctorSummaryAndControls()
        {
            ScanResult res = DiagnosticRunner.LastResult;
            int safeCount = res != null ? res.SafeFixCount : 0;

            if (_btnResolveAll != null)
            {
                _btnResolveAll.text = $"Fix Safe Issues ({safeCount})";
                _btnResolveAll.SetEnabled(safeCount > 0 && !Application.isPlaying);
            }

            if (_lblDoctorStatus != null)
            {
                if (res == null)
                {
                    _lblDoctorStatus.text = _activeDoctorScope == ScanScope.Project
                        ? "Project scope runs on-demand. Click 'Scan Now' to check all prefabs and saved scenes."
                        : "0 Errors \u00b7 0 Warnings | 0 checks run \u00b7 0 passed";
                }
                else if (!res.HasValidTarget)
                {
                    _lblDoctorStatus.text = res.StatusNotice ?? "No valid scan target.";
                }
                else
                {
                    string tipsPart = res.InfoCount > 0 ? $" \u00b7 {res.InfoCount} Tip{(res.InfoCount == 1 ? "" : "s")}" : string.Empty;
                    _lblDoctorStatus.text =
                        $"{res.ErrorCount} Error{(res.ErrorCount == 1 ? "" : "s")} \u00b7 {res.WarningCount} Warning{(res.WarningCount == 1 ? "" : "s")}{tipsPart} | {res.ChecksRun.Count} checks run \u00b7 {res.PassedChecks.Count} passed";
                }
            }

            int ignoredTotal = res != null && res.IgnoredCount > 0
                ? Mathf.Max(res.IgnoredCount, DiagnosticIgnoreStore.Count)
                : DiagnosticIgnoreStore.Count;

            if (_doctorBtnClearIgnores != null)
            {
                _doctorBtnClearIgnores.style.display = ignoredTotal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                _doctorBtnClearIgnores.text = $"Ignored ({ignoredTotal}) \u00b7 Clear";
            }

            if (_doctorIgnoredBanner != null)
            {
                _doctorIgnoredBanner.style.display = ignoredTotal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_doctorIgnoredBannerLabel != null && ignoredTotal > 0)
            {
                _doctorIgnoredBannerLabel.text = $"{ignoredTotal} finding(s) are currently ignored and hidden from scans.";
            }
        }

        private void RenderDoctorIssues()
        {
            if (_containerDoctorIssues == null) return;
            _containerDoctorIssues.Clear();

            ScanResult res = DiagnosticRunner.LastResult;
            if (res == null)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var lbl1 = new Label(_activeDoctorScope == ScanScope.Project ? "Project scan is on-demand" : "Ready to scan");
                lbl1.AddToClassList("empty-state-text");
                var lbl2 = new Label(_activeDoctorScope == ScanScope.Project
                    ? "Click 'Scan Now' to audit prefabs and saved scenes in Assets/ for missing scripts and broken references."
                    : "Click 'Scan Now' to run deterministic 2D checks.");
                lbl2.AddToClassList("empty-state-sub");
                empty.Add(lbl1);
                empty.Add(lbl2);
                _containerDoctorIssues.Add(empty);
                return;
            }

            if (!res.HasValidTarget)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var lbl1 = new Label(res.StatusNotice ?? "No active target");
                lbl1.AddToClassList("empty-state-text");
                var lbl2 = new Label("Switch scope or open a valid scene/prefab, then click 'Scan Now'.");
                lbl2.AddToClassList("empty-state-sub");
                empty.Add(lbl1);
                empty.Add(lbl2);
                _containerDoctorIssues.Add(empty);
                return;
            }

            if (res.Findings.Count == 0)
            {
                var empty = new VisualElement();
                empty.AddToClassList("empty-state");
                var lbl1 = new Label("\u2713 Zero findings detected");
                lbl1.AddToClassList("empty-state-text");
                var lbl2 = new Label($"All {res.ChecksRun.Count} checks passed cleanly.");
                lbl2.AddToClassList("empty-state-sub");
                empty.Add(lbl1);
                empty.Add(lbl2);
                _containerDoctorIssues.Add(empty);
                return;
            }

            int shown = 0;
            for (int i = 0; i < res.Findings.Count; i++)
            {
                Finding f = res.Findings[i];
                if (_activeDoctorCategory != "All" && !string.Equals(f.Category, _activeDoctorCategory, StringComparison.Ordinal))
                {
                    continue;
                }
                shown++;
                try
                {
                    _containerDoctorIssues.Add(BuildFindingCard(f));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Kickstart2D] Failed to render finding '{f?.Title}': {ex.Message}");
                }
            }

            if (shown == 0)
            {
                var emptyFiltered = new VisualElement();
                emptyFiltered.AddToClassList("empty-state");
                var lbl1 = new Label($"\u2713 No {_activeDoctorCategory} findings");
                lbl1.AddToClassList("empty-state-text");
                var lbl2 = new Label("Switch filter to 'All' to view other categories.");
                lbl2.AddToClassList("empty-state-sub");
                emptyFiltered.Add(lbl1);
                emptyFiltered.Add(lbl2);
                _containerDoctorIssues.Add(emptyFiltered);
            }
        }

        private VisualElement BuildFindingCard(Finding f)
        {
            var card = new VisualElement();
            card.AddToClassList("issue-item");

            // Top Row: Severity Pill + Clean Category Label + Right-Aligned Actions (Zero IDs/Linter Tags)
            var topRow = new VisualElement();
            topRow.AddToClassList("doctor-card-top");

            var leftMeta = new VisualElement();
            leftMeta.AddToClassList("doctor-card-left-meta");

            string sevText = f.Severity == Severity.Error
                ? "Error"
                : (f.Severity == Severity.Warning ? "Warning" : "Tip");
            var sevBadge = new Label(sevText);
            sevBadge.AddToClassList("issue-badge");
            if (f.Severity == Severity.Error) sevBadge.AddToClassList("issue-badge-danger");
            else if (f.Severity == Severity.Warning) sevBadge.AddToClassList("issue-badge-warning");
            else sevBadge.AddToClassList("doctor-badge-info");
            leftMeta.Add(sevBadge);

            var catLbl = new Label(f.Category);
            catLbl.AddToClassList("doctor-category-text");
            leftMeta.Add(catLbl);

            if (f.FixFailed)
            {
                var failBadge = new Label("Fix failed");
                failBadge.AddToClassList("doctor-meta-badge");
                failBadge.AddToClassList("doctor-badge-failed");
                leftMeta.Add(failBadge);
            }

            topRow.Add(leftMeta);

            var actions = new VisualElement();
            actions.AddToClassList("issue-actions");
            actions.style.marginTop = 0;

            if (!string.IsNullOrEmpty(f.AssetPath) && (f.ActionLabel == "Locate Script" || f.ActionLabel == "Open Line" || f.ActionLabel == "Open Script"))
            {
                string capturedPath = f.AssetPath;
                int capturedLine = Mathf.Max(1, f.LineNumber);
                var locateBtn = new Button(() =>
                {
                    UnityEngine.Object asset = f.TargetObject != null
                        ? f.TargetObject
                        : AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(capturedPath);
                    if (asset != null)
                    {
                        EditorGUIUtility.PingObject(asset);
                        Selection.activeObject = asset;
                        string fileName = Path.GetFileName(capturedPath);
                        ShowActionToast($"Located {fileName} (Line {capturedLine}) in Project window");
                    }
                }) { text = "Locate Script" };
                locateBtn.AddToClassList("btn-ping");
                actions.Add(locateBtn);
            }
            else if (f.TargetObjects != null && f.TargetObjects.Length > 1)
            {
                UnityEngine.Object[] capturedTargets = f.TargetObjects;
                var selectAllBtn = new Button(() =>
                {
                    Selection.objects = capturedTargets;
                    if (capturedTargets[0] != null) EditorGUIUtility.PingObject(capturedTargets[0]);
                    ShowActionToast($"\u2713 Selected {capturedTargets.Length} object(s)");
                }) { text = "Select" };
                selectAllBtn.AddToClassList("btn-ping");
                actions.Add(selectAllBtn);
            }
            else if (f.TargetObject != null)
            {
                UnityEngine.Object capturedTarget = f.TargetObject;
                var selectBtn = new Button(() =>
                {
                    EditorGUIUtility.PingObject(capturedTarget);
                    Selection.activeObject = capturedTarget;
                    ShowActionToast($"\u2713 Selected '{capturedTarget.name}'");
                }) { text = "Select" };
                selectBtn.AddToClassList("btn-ping");
                actions.Add(selectBtn);
            }

            if (!string.IsNullOrEmpty(f.SecondaryActionLabel) && f.SecondaryAction != null)
            {
                Action capturedSecondary = f.SecondaryAction;
                string capturedLabel = f.SecondaryActionLabel;
                var secondaryBtn = new Button(() =>
                {
                    capturedSecondary();
                    ShowActionToast($"\u2713 {capturedLabel}");
                }) { text = f.SecondaryActionLabel };
                secondaryBtn.AddToClassList("btn-ping");
                actions.Add(secondaryBtn);
            }

            VisualElement previewBox = null;
            if (f.Fix != null)
            {
                previewBox = new VisualElement();
                previewBox.AddToClassList("doctor-preview-box");
                previewBox.style.display = _expandedPreviewFindingIds.Contains(f.Id) ? DisplayStyle.Flex : DisplayStyle.None;
                string previewText;
                try
                {
                    previewText = f.Fix.Preview(f);
                }
                catch (Exception ex)
                {
                    previewText = $"Preview unavailable ({ex.GetType().Name}).";
                }
                previewBox.Add(new Label(previewText) { style = { whiteSpace = WhiteSpace.Normal } });

                var previewBtn = new Button(() =>
                {
                    if (_expandedPreviewFindingIds.Contains(f.Id))
                    {
                        _expandedPreviewFindingIds.Remove(f.Id);
                        previewBox.style.display = DisplayStyle.None;
                    }
                    else
                    {
                        _expandedPreviewFindingIds.Add(f.Id);
                        previewBox.style.display = DisplayStyle.Flex;
                    }
                }) { text = "Preview" };
                previewBtn.AddToClassList("btn-ping");
                actions.Add(previewBtn);

                string fixLabel = !string.IsNullOrEmpty(f.PrimaryFixButtonText) ? f.PrimaryFixButtonText : "Fix";
                var applyBtn = new Button(() =>
                {
                    var prefs = Kickstart2DUserPrefs.instance;
                    DiagnosticRunner.ApplySingleFix(
                        f,
                        _activeDoctorScope,
                        prefs != null && prefs.IncludeExperimental,
                        prefs != null ? prefs.ResolveSpawnCheckPlayer() : null,
                        out string msg,
                        out _);
                    RefreshDoctorTab();
                    RefreshOverviewTab();
                    UpdateDoctorBadge();
                    SyncWithActiveScene();
                    ShowActionToast(msg);
                }) { text = fixLabel };
                bool allowApplyNow = !Application.isPlaying || string.Equals(f.CheckId, PlayModeTimeScaleFrozenCheck.CheckId, StringComparison.Ordinal);
                applyBtn.SetEnabled(allowApplyNow);
                applyBtn.AddToClassList("btn-autofix");
                applyBtn.style.marginRight = 6;
                actions.Add(applyBtn);
            }

            if (!string.IsNullOrEmpty(f.IgnoreKey))
            {
                var ignoreBtn = new Button(() =>
                {
                    DiagnosticIgnoreStore.AddIgnore(f);
                    RunDoctorScanInternal(showToast: false);
                    ShowActionToast($"\u2713 Ignored '{f.Title}'");
                }) { text = "Ignore" };
                ignoreBtn.AddToClassList("btn-ping");
                ignoreBtn.style.marginRight = 0;
                actions.Add(ignoreBtn);
            }

            topRow.Add(actions);
            card.Add(topRow);

            var title = new Label(f.Title);
            title.AddToClassList("issue-title");
            title.style.marginLeft = 0;
            title.style.marginBottom = 3;
            card.Add(title);

            var evidenceLbl = new Label(f.Evidence);
            evidenceLbl.AddToClassList("issue-desc");
            card.Add(evidenceLbl);

            if (!string.IsNullOrEmpty(f.HowToFix))
            {
                var howToFixLbl = new Label(FormatExplanationText(f));
                howToFixLbl.AddToClassList("issue-why");
                card.Add(howToFixLbl);
            }

            if (f.RelatedLocations != null && f.RelatedLocations.Count > 1)
            {
                var locationsFoldout = new Foldout
                {
                    text = $"Affected Script Locations ({f.RelatedLocations.Count})",
                    value = false
                };
                locationsFoldout.AddToClassList("doctor-locations-foldout");

                for (int i = 0; i < f.RelatedLocations.Count; i++)
                {
                    ScriptLocation loc = f.RelatedLocations[i];
                    var row = new VisualElement();
                    row.AddToClassList("doctor-location-row");

                    var lbl = new Label(loc.DisplayText);
                    lbl.AddToClassList("doctor-location-label");
                    row.Add(lbl);

                    string capPath = loc.AssetPath;
                    int capLine = Mathf.Max(1, loc.LineNumber);
                    UnityEngine.Object capObj = loc.TargetObject;
                    var locateLocBtn = new Button(() =>
                    {
                        UnityEngine.Object asset = capObj != null
                            ? capObj
                            : AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(capPath);
                        if (asset != null)
                        {
                            EditorGUIUtility.PingObject(asset);
                            Selection.activeObject = asset;
                            string fileName = Path.GetFileName(capPath);
                            ShowActionToast($"Located {fileName} (Line {capLine}) in Project window");
                        }
                    }) { text = "Locate Script" };
                    locateLocBtn.AddToClassList("btn-ping");
                    locateLocBtn.style.marginRight = 0;
                    locateLocBtn.style.paddingTop = 2;
                    locateLocBtn.style.paddingBottom = 2;
                    row.Add(locateLocBtn);

                    locationsFoldout.Add(row);
                }

                card.Add(locationsFoldout);
            }

            if (previewBox != null)
            {
                card.Add(previewBox);
            }

            return card;
        }

        private static string FormatExplanationText(Finding f)
        {
            if (f == null || string.IsNullOrWhiteSpace(f.HowToFix)) return string.Empty;
            string trimmed = f.HowToFix.Trim();

            if (f.Severity == Severity.Info)
            {
                if (trimmed.StartsWith("Tip:", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Why & what to do:", StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed;
                }
                if (trimmed.StartsWith("How to fix:", StringComparison.OrdinalIgnoreCase))
                {
                    trimmed = trimmed.Substring("How to fix:".Length).TrimStart();
                }
                return $"Tip: {trimmed}";
            }

            if (trimmed.StartsWith("How to fix:", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed;
            }
            return $"How to fix: {trimmed}";
        }

        private void RenderPassedChecksFoldout()
        {
            if (_doctorPassedFoldout == null || _doctorPassedList == null) return;
            _doctorPassedList.Clear();

            ScanResult res = DiagnosticRunner.LastResult;
            int passedCount = res != null ? res.PassedChecks.Count : 0;
            _doctorPassedFoldout.text = $"Passed Checks ({passedCount})";

            if (res == null || res.PassedChecks.Count == 0) return;

            for (int i = 0; i < res.PassedChecks.Count; i++)
            {
                IDiagnosticCheck check = res.PassedChecks[i];
                var row = new VisualElement();
                row.AddToClassList("doctor-passed-row");

                var checkLbl = new Label("\u2713");
                checkLbl.AddToClassList("doctor-passed-check-icon");
                row.Add(checkLbl);

                var titleLbl = new Label(check.Title);
                titleLbl.AddToClassList("doctor-passed-title");
                row.Add(titleLbl);

                var catLbl = new Label(check.Category);
                catLbl.AddToClassList("doctor-passed-cat");
                row.Add(catLbl);

                _doctorPassedList.Add(row);
            }
        }

        private void UpdateDoctorBadge()
        {
            if (_tabBadgeDoctor == null || _tabBadgeDoctorText == null) return;

            ScanResult res = DiagnosticRunner.LastResult;
            int badgeCount = res != null ? (res.ErrorCount + res.WarningCount) : 0;
            if (res != null && badgeCount > 0)
            {
                _tabBadgeDoctor.style.display = DisplayStyle.Flex;
                _tabBadgeDoctorText.text = badgeCount.ToString();
            }
            else
            {
                _tabBadgeDoctor.style.display = DisplayStyle.None;
            }
        }

    }
}
