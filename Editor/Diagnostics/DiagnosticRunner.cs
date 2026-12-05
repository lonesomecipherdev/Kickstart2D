using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class ScanResult
    {
        public ScanScope Scope;
        public bool HasValidTarget;
        public string StatusNotice;
        public DateTime CompletedAt;
        public readonly List<Finding> Findings = new List<Finding>();
        public readonly List<IDiagnosticCheck> ChecksRun = new List<IDiagnosticCheck>();
        public readonly List<IDiagnosticCheck> PassedChecks = new List<IDiagnosticCheck>();
        public int IgnoredCount;

        public int ErrorCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Findings.Count; i++)
                {
                    if (Findings[i].Severity == Severity.Error) count++;
                }
                return count;
            }
        }

        public int WarningCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Findings.Count; i++)
                {
                    if (Findings[i].Severity == Severity.Warning) count++;
                }
                return count;
            }
        }

        public int InfoCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Findings.Count; i++)
                {
                    if (Findings[i].Severity == Severity.Info) count++;
                }
                return count;
            }
        }

        public int SafeFixCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Findings.Count; i++)
                {
                    Finding f = Findings[i];
                    if (f.Fix != null && f.Fix.Safety == FixSafety.Safe && !f.FixFailed)
                    {
                        count++;
                    }
                }
                return count;
            }
        }
    }

    public struct ApplyBatchReport
    {
        public bool Blocked;
        public string Message;
        public int AppliedCount;
        public int FailedCount;
        public int PassesExecuted;
        public ScanResult UpdatedResult;
    }

    public static class DiagnosticRunner
    {
        private static readonly IDiagnosticCheck[] DefaultChecks =
        {
            new MissingScriptsCheck(),
            new BrokenSerializedReferencesCheck(),
            new Obsolete2DApiCheck(),
            new LifecycleCapitalizationTypoCheck(),
            new FixedUpdateInputLossCheck(),
            new FastPlayModeReadinessCheck(),
            new MainCamera2DCheck(),
            new RendererBehindCameraCheck(),
            new InvertedSortingLayerOrderCheck(),
            new Urp2DBlackSpritesCheck(),
            new TilemapCameraMsaaCheck(),
            new PlatformEffectorColliderCheck(),
            new CharacterRigidbodyNotSimulatedCheck(),
            new Mixed2DAnd3DPhysicsCheck(),
            new Physics2DScriptSimulationModeCheck(),
            new PlayerInterpolationWithCameraFollowCheck(),
            new PlayerMovementAxisFrozenCheck(),
            new PlayModeTimeScaleFrozenCheck(),
            new DynamicRigidbodyAnimatorConflictCheck(),
            new PlayerSpawnTrapCheck(),
            new BuriedTriggerColliderCheck(),
            new InteractiveCanvasWithoutEventSystemCheck(),
            new InputHandlingMismatchCheck(),
            new BrokenPlayerInputOrDisabledControllerCheck(),
            new AnimatorSetupCheck(),
            new Animator2DBlendDurationCheck(),
            new SpriteAssetSettingsCheck(),
            new OptInSpawnDistanceCheck(),
            new StretchedSpriteScaleTipCheck(),
            new SpriteSameOrderOverlapHintCheck(),
            new ZDriftHintCheck(),
            new AnimatorConditionalExitTimeHintCheck(),
            new RigidbodyConstraintsAndCollisionHintCheck(),
            new AudioAndSceneSetupHintsCheck(),
            new TilemapCompositeColliderHintCheck()
        };

        public static ScanResult LastResult { get; private set; }
        public static bool HasScannedAtLeastOnce => LastResult != null;
        public static bool IsInternalScanActive { get; private set; }

        public static IReadOnlyList<IDiagnosticCheck> GetAllChecks() => DefaultChecks;

        public static List<IDiagnosticCheck> SelectChecks(bool includeExperimental, IReadOnlyList<IDiagnosticCheck> customChecks = null)
        {
            IReadOnlyList<IDiagnosticCheck> source = customChecks ?? DefaultChecks;
            var selected = new List<IDiagnosticCheck>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                IDiagnosticCheck check = source[i];
                if (check == null) continue;
                if (check.DefaultEnabled || includeExperimental)
                {
                    selected.Add(check);
                }
            }
            return selected;
        }

        public static ScanResult RunScan(
            ScanScope scope,
            bool includeExperimental,
            GameObject spawnCheckPlayer = null,
            IReadOnlyList<IDiagnosticCheck> customChecks = null,
            IReadOnlyList<CompilerMessageRecord> overrideCompilerMessages = null,
            bool recordAsLast = true)
        {
            IsInternalScanActive = true;
            try
            {
                ScanContext ctx = ScanContext.Build(scope, includeExperimental, spawnCheckPlayer, overrideCompilerMessages);
                List<IDiagnosticCheck> checks = SelectChecks(includeExperimental, customChecks);
                var result = new ScanResult
                {
                    Scope = scope,
                    HasValidTarget = ctx.HasValidTarget,
                    StatusNotice = ctx.StatusNotice,
                    CompletedAt = DateTime.Now
                };

                if (ctx.HasValidTarget)
                {
                    for (int i = 0; i < checks.Count; i++)
                    {
                        RunSingleCheckIntoResult(checks[i], ctx, result);
                    }
                    SortFindings(result.Findings);
                }

                if (recordAsLast)
                {
                    LastResult = result;
                }
                return result;
            }
            finally
            {
                IsInternalScanActive = false;
            }
        }

        public sealed class TimeSlicedScanJob
        {
            public readonly ScanContext Context;
            public readonly List<IDiagnosticCheck> Checks;
            public readonly ScanResult Result;
            private int _nextIndex;

            public bool IsCompleted => _nextIndex >= Checks.Count || !Context.HasValidTarget;

            public TimeSlicedScanJob(ScanScope scope, bool includeExperimental, GameObject spawnCheckPlayer)
            {
                IsInternalScanActive = true;
                try
                {
                    Context = ScanContext.Build(scope, includeExperimental, spawnCheckPlayer);
                    Checks = SelectChecks(includeExperimental);
                    Result = new ScanResult
                    {
                        Scope = scope,
                        HasValidTarget = Context.HasValidTarget,
                        StatusNotice = Context.StatusNotice
                    };
                }
                finally
                {
                    IsInternalScanActive = false;
                }
            }

            public bool Step(double budgetMs = 4.0)
            {
                if (IsCompleted)
                {
                    Result.CompletedAt = DateTime.Now;
                    LastResult = Result;
                    return true;
                }

                IsInternalScanActive = true;
                try
                {
                    var sw = Stopwatch.StartNew();
                    while (_nextIndex < Checks.Count)
                    {
                        RunSingleCheckIntoResult(Checks[_nextIndex], Context, Result);
                        _nextIndex++;
                        if (sw.Elapsed.TotalMilliseconds >= budgetMs)
                        {
                            break;
                        }
                    }

                    if (IsCompleted)
                    {
                        SortFindings(Result.Findings);
                        Result.CompletedAt = DateTime.Now;
                        LastResult = Result;
                        return true;
                    }
                    return false;
                }
                finally
                {
                    IsInternalScanActive = false;
                }
            }
        }

        private static void RunSingleCheckIntoResult(IDiagnosticCheck check, ScanContext ctx, ScanResult result)
        {
            if (check == null) return;
            result.ChecksRun.Add(check);

            int activeFoundForCheck = 0;
            IEnumerable<Finding> produced = check.Run(ctx);
            if (produced != null)
            {
                foreach (Finding f in produced)
                {
                    if (f == null) continue;
                    if (DiagnosticIgnoreStore.IsIgnored(f))
                    {
                        result.IgnoredCount++;
                        continue;
                    }
                    result.Findings.Add(f);
                    activeFoundForCheck++;
                }
            }

            if (activeFoundForCheck == 0)
            {
                result.PassedChecks.Add(check);
            }
        }

        public static void SortFindings(List<Finding> findings)
        {
            if (findings == null || findings.Count <= 1) return;
            findings.Sort(CompareFindings);
        }

        private static int CompareFindings(Finding a, Finding b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            // 1. Severity: Error -> Warning -> Info
            int sevCmp = GetSeverityRank(a.Severity).CompareTo(GetSeverityRank(b.Severity));
            if (sevCmp != 0) return sevCmp;

            // 2. Category (within same severity): Physics -> Rendering -> Code & Assets
            int catCmp = GetCategoryRank(a.Category).CompareTo(GetCategoryRank(b.Category));
            if (catCmp != 0) return catCmp;

            // 3. Actionability: 1-click fixable before manual/tip findings
            int actCmp = GetActionabilityRank(a).CompareTo(GetActionabilityRank(b));
            if (actCmp != 0) return actCmp;

            int safetyCmp = ((int)a.FixSafety).CompareTo((int)b.FixSafety);
            if (safetyCmp != 0) return safetyCmp;

            int titleCmp = string.Compare(a.Title ?? string.Empty, b.Title ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            if (titleCmp != 0) return titleCmp;

            return string.Compare(a.Id ?? string.Empty, b.Id ?? string.Empty, StringComparison.Ordinal);
        }

        private static int GetSeverityRank(Severity severity)
        {
            switch (severity)
            {
                case Severity.Error: return 0;
                case Severity.Warning: return 1;
                default: return 2;
            }
        }

        private static int GetCategoryRank(string category)
        {
            if (string.Equals(category, ScanContext.CategoryPhysics, StringComparison.Ordinal)) return 0;
            if (string.Equals(category, ScanContext.CategoryRendering, StringComparison.Ordinal)) return 1;
            if (string.Equals(category, ScanContext.CategoryCodeAndAssets, StringComparison.Ordinal)) return 2;
            return 3;
        }

        private static int GetActionabilityRank(Finding f)
        {
            return f != null && f.Fix != null && !f.FixFailed ? 0 : 1;
        }

        public static ApplyBatchReport ApplySafeFixes(
            ScanScope scope,
            bool includeExperimental,
            GameObject spawnCheckPlayer = null,
            IReadOnlyList<IDiagnosticCheck> customChecks = null,
            IReadOnlyList<CompilerMessageRecord> overrideCompilerMessages = null,
            bool recordAsLast = true)
        {
            if (Application.isPlaying)
            {
                return new ApplyBatchReport
                {
                    Blocked = true,
                    Message = "Refused: cannot apply Safe fixes while in Play Mode."
                };
            }

            if (scope == ScanScope.ActiveScene)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (scene.IsValid() && !string.IsNullOrEmpty(scene.path))
                {
                    if (scene.path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                    {
                        return new ApplyBatchReport
                        {
                            Blocked = true,
                            Message = $"Refused: scene '{scene.path}' is inside read-only Packages/."
                        };
                    }
                    if (!AssetDatabase.IsOpenForEdit(scene.path))
                    {
                        return new ApplyBatchReport
                        {
                            Blocked = true,
                            Message = $"Refused: scene '{scene.path}' is locked or read-only."
                        };
                    }
                }
            }
            else if (scope == ScanScope.OpenPrefab)
            {
                var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
                if (stage != null && !string.IsNullOrEmpty(stage.assetPath))
                {
                    if (stage.assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                    {
                        return new ApplyBatchReport
                        {
                            Blocked = true,
                            Message = $"Refused: prefab '{stage.assetPath}' is inside read-only Packages/."
                        };
                    }
                    if (!AssetDatabase.IsOpenForEdit(stage.assetPath))
                    {
                        return new ApplyBatchReport
                        {
                            Blocked = true,
                            Message = $"Refused: prefab '{stage.assetPath}' is locked or read-only."
                        };
                    }
                }
            }

            ScanResult current = RunScan(
                scope,
                includeExperimental,
                spawnCheckPlayer,
                customChecks,
                overrideCompilerMessages,
                recordAsLast: false);

            var checkLookup = new Dictionary<string, IDiagnosticCheck>(StringComparer.Ordinal);
            IReadOnlyList<IDiagnosticCheck> allSource = customChecks ?? DefaultChecks;
            for (int i = 0; i < allSource.Count; i++)
            {
                if (allSource[i] != null) checkLookup[allSource[i].Id] = allSource[i];
            }

            int totalApplied = 0;
            int passes = 0;
            var failedFindingIds = new HashSet<string>(StringComparer.Ordinal);
            var touchedCheckIds = new HashSet<string>(StringComparer.Ordinal);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Kickstart2D: Apply Safe Fixes");

            try
            {
                for (int pass = 1; pass <= 2; pass++)
                {
                    var safeCandidates = new List<Finding>();
                    for (int i = 0; i < current.Findings.Count; i++)
                    {
                        Finding f = current.Findings[i];
                        if (f.Fix != null && f.Fix.Safety == FixSafety.Safe && !failedFindingIds.Contains(f.Id))
                        {
                            safeCandidates.Add(f);
                        }
                    }

                    if (safeCandidates.Count == 0) break;
                    passes = pass;

                    int appliedThisPass = 0;
                    var affectedCheckIdsThisPass = new HashSet<string>(StringComparer.Ordinal);

                    for (int i = 0; i < safeCandidates.Count; i++)
                    {
                        Finding f = safeCandidates[i];
                        if (f.TargetObject != null && !ScanContext.IsTargetEditable(f.TargetObject, out _))
                        {
                            failedFindingIds.Add(f.Id);
                            continue;
                        }

                        bool ok = false;
                        try
                        {
                            ok = f.Fix.Apply(f);
                        }
                        catch
                        {
                            ok = false;
                        }

                        if (ok)
                        {
                            appliedThisPass++;
                            totalApplied++;
                            affectedCheckIdsThisPass.Add(f.CheckId);
                            touchedCheckIds.Add(f.CheckId);
                        }
                        else
                        {
                            failedFindingIds.Add(f.Id);
                        }
                    }

                    if (appliedThisPass == 0) break;

                    // Re-run each affected check to verify resolution
                    ScanContext verifyCtx = ScanContext.Build(scope, includeExperimental, spawnCheckPlayer, overrideCompilerMessages);
                    var remainingSafeIdsAfterVerify = new HashSet<string>(StringComparer.Ordinal);

                    foreach (string checkId in affectedCheckIdsThisPass)
                    {
                        if (!checkLookup.TryGetValue(checkId, out IDiagnosticCheck check)) continue;
                        IEnumerable<Finding> recheck = check.Run(verifyCtx);
                        if (recheck == null) continue;
                        foreach (Finding rf in recheck)
                        {
                            if (rf == null || DiagnosticIgnoreStore.IsIgnored(rf)) continue;
                            remainingSafeIdsAfterVerify.Add(rf.Id);
                        }
                    }

                    if (pass == 2)
                    {
                        foreach (string id in remainingSafeIdsAfterVerify)
                        {
                            failedFindingIds.Add(id);
                        }
                    }

                    current = RunScan(
                        scope,
                        includeExperimental,
                        spawnCheckPlayer,
                        customChecks,
                        overrideCompilerMessages,
                        recordAsLast: false);

                    if (remainingSafeIdsAfterVerify.Count == 0)
                    {
                        break;
                    }
                }
            }
            finally
            {
                Undo.CollapseUndoOperations(undoGroup);
            }

            ScanResult finalResult = RunScan(
                scope,
                includeExperimental,
                spawnCheckPlayer,
                customChecks,
                overrideCompilerMessages,
                recordAsLast: false);

            int failedCount = 0;
            for (int i = 0; i < finalResult.Findings.Count; i++)
            {
                Finding f = finalResult.Findings[i];
                bool wasAttempted = failedFindingIds.Contains(f.Id) ||
                    (touchedCheckIds.Contains(f.CheckId) && f.Fix != null && f.Fix.Safety == FixSafety.Safe);
                if (wasAttempted && f.Fix != null && f.Fix.Safety == FixSafety.Safe)
                {
                    f.FixFailed = true;
                    f.FixFailureReason = "fix failed";
                    failedCount++;
                }
            }

            if (recordAsLast)
            {
                LastResult = finalResult;
            }

            string msg = failedCount > 0
                ? $"Applied {totalApplied} safe fix(es) in {passes} pass(es); {failedCount} marked 'fix failed'."
                : $"Applied {totalApplied} safe fix(es) in {Mathf.Max(1, passes)} pass(es).";

            return new ApplyBatchReport
            {
                Blocked = false,
                Message = msg,
                AppliedCount = totalApplied,
                FailedCount = failedCount,
                PassesExecuted = passes,
                UpdatedResult = finalResult
            };
        }

        public static bool ApplySingleFix(
            Finding finding,
            ScanScope scope,
            bool includeExperimental,
            GameObject spawnCheckPlayer,
            out string statusMessage,
            out ScanResult updatedResult)
        {
            updatedResult = LastResult;
            if (finding == null || finding.Fix == null)
            {
                statusMessage = "No automated fix available for this finding.";
                return false;
            }

            bool isRuntimeSafeFix = string.Equals(finding.CheckId, PlayModeTimeScaleFrozenCheck.CheckId, StringComparison.Ordinal);
            if (Application.isPlaying && !isRuntimeSafeFix)
            {
                statusMessage = "Cannot apply fixes while in Play Mode.";
                return false;
            }

            if (finding.TargetObject != null && !ScanContext.IsTargetEditable(finding.TargetObject, out string editReason))
            {
                statusMessage = editReason;
                return false;
            }

            int undoGroup = -1;
            if (!Application.isPlaying)
            {
                Undo.IncrementCurrentGroup();
                undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName($"Kickstart2D: {finding.Title}");
            }

            bool applied;
            try
            {
                applied = finding.Fix.Apply(finding);
            }
            catch (Exception ex)
            {
                statusMessage = $"Fix threw exception: {ex.Message}";
                if (undoGroup >= 0) Undo.CollapseUndoOperations(undoGroup);
                return false;
            }

            if (undoGroup >= 0) Undo.CollapseUndoOperations(undoGroup);

            updatedResult = RunScan(scope, includeExperimental, spawnCheckPlayer);
            if (!applied)
            {
                MarkFindingFailedInResult(updatedResult, finding.Id);
                statusMessage = "Fix failed to apply.";
                return false;
            }

            for (int i = 0; i < updatedResult.Findings.Count; i++)
            {
                if (string.Equals(updatedResult.Findings[i].Id, finding.Id, StringComparison.Ordinal))
                {
                    updatedResult.Findings[i].FixFailed = true;
                    updatedResult.Findings[i].FixFailureReason = "fix failed";
                    statusMessage = "Fix applied, but the issue still persists (fix failed).";
                    return false;
                }
            }

            statusMessage = $"Applied fix for '{finding.Title}'.";
            return true;
        }

        private static void MarkFindingFailedInResult(ScanResult result, string findingId)
        {
            if (result == null) return;
            for (int i = 0; i < result.Findings.Count; i++)
            {
                if (string.Equals(result.Findings[i].Id, findingId, StringComparison.Ordinal))
                {
                    result.Findings[i].FixFailed = true;
                    result.Findings[i].FixFailureReason = "fix failed";
                }
            }
        }

        public struct HealthSummary
        {
            public bool HasScanData;
            public int OverallPercent;
            public string StatusLabel;
            public string SummaryText;
            public int IgnoredCount;
            public int PhysicsPercent;
            public int RenderingPercent;
            public int CodeAssetsPercent;
            public int SceneSetupPercent;
        }

        public struct SceneResourceSnapshot
        {
            public int SpritesCount;
            public int DynamicRigidbodiesCount;
            public int Colliders2DCount;
            public int UniqueMaterialsCount;
            public float TextureMemoryMb;
        }

        public static HealthSummary CalculateHealthSummary(ScanResult result)
        {
            if (result == null || !result.HasValidTarget)
            {
                return new HealthSummary
                {
                    HasScanData = false,
                    OverallPercent = 100,
                    StatusLabel = "Ready",
                    SummaryText = "Scan your active scene or project to view live health.",
                    IgnoredCount = 0,
                    PhysicsPercent = 100,
                    RenderingPercent = 100,
                    CodeAssetsPercent = 100,
                    SceneSetupPercent = 100
                };
            }

            int errors = result.ErrorCount;
            int warnings = result.WarningCount;
            int activeIssues = errors + warnings;
            int ignoredCount = Mathf.Max(0, result.IgnoredCount);

            int coreChecksRun = 0;
            for (int i = 0; i < result.ChecksRun.Count; i++)
            {
                if (result.ChecksRun[i] != null && result.ChecksRun[i].DefaultEnabled)
                {
                    coreChecksRun++;
                }
            }

            int coreChecksPassed = 0;
            for (int i = 0; i < result.PassedChecks.Count; i++)
            {
                if (result.PassedChecks[i] != null && result.PassedChecks[i].DefaultEnabled)
                {
                    coreChecksPassed++;
                }
            }

            // Fallback cleanly when unit tests run custom Tip/Experimental checks only
            if (coreChecksRun == 0 && result.ChecksRun.Count > 0)
            {
                coreChecksRun = result.ChecksRun.Count;
                coreChecksPassed = result.PassedChecks.Count;
            }

            int overall;
            if (activeIssues == 0)
            {
                overall = 100;
            }
            else
            {
                int raw = 100 - (errors * 14) - (warnings * 6);
                overall = Mathf.Clamp(raw, 5, 95);
            }

            string status;
            if (errors > 0)
            {
                status = "Action Required";
            }
            else if (warnings > 0)
            {
                status = "Needs Attention";
            }
            else if (ignoredCount > 0)
            {
                status = $"Healthy ({ignoredCount} Ignored)";
            }
            else
            {
                status = "Healthy";
            }

            string summary;
            if (activeIssues == 0 && ignoredCount > 0)
            {
                summary = $"{coreChecksPassed} of {coreChecksRun} core checks run \u2022 {ignoredCount} ignored in 2D Doctor";
            }
            else if (activeIssues == 0)
            {
                summary = $"{coreChecksPassed} of {coreChecksRun} core checks passed \u2022 0 issues to fix";
            }
            else
            {
                string ignoredNote = ignoredCount > 0 ? $" \u2022 {ignoredCount} ignored" : string.Empty;
                summary = $"{coreChecksPassed} of {coreChecksRun} core checks passed \u2022 {activeIssues} issue{(activeIssues == 1 ? "" : "s")} to fix{ignoredNote}";
            }

            return new HealthSummary
            {
                HasScanData = true,
                OverallPercent = overall,
                StatusLabel = status,
                SummaryText = summary,
                IgnoredCount = ignoredCount,
                PhysicsPercent = ComputeCategoryPercent(result, ScanContext.CategoryPhysics),
                RenderingPercent = ComputeCategoryPercent(result, ScanContext.CategoryRendering),
                CodeAssetsPercent = ComputeCategoryPercent(result, ScanContext.CategoryCodeAndAssets),
                SceneSetupPercent = ComputeSceneSetupPercent(result)
            };
        }

        private static int ComputeCategoryPercent(ScanResult result, string category)
        {
            int coreChecksInCategory = 0;
            int allChecksInCategory = 0;
            for (int i = 0; i < result.ChecksRun.Count; i++)
            {
                IDiagnosticCheck check = result.ChecksRun[i];
                if (check == null || !string.Equals(check.Category, category, StringComparison.Ordinal)) continue;
                allChecksInCategory++;
                if (check.DefaultEnabled)
                {
                    coreChecksInCategory++;
                }
            }
            int checksInCategory = coreChecksInCategory > 0 ? coreChecksInCategory : allChecksInCategory;

            int errors = 0;
            int warnings = 0;
            var failedCheckIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < result.Findings.Count; i++)
            {
                Finding f = result.Findings[i];
                if (!string.Equals(f.Category, category, StringComparison.Ordinal)) continue;
                if (f.Severity == Severity.Error)
                {
                    errors++;
                    failedCheckIds.Add(f.CheckId);
                }
                else if (f.Severity == Severity.Warning)
                {
                    warnings++;
                    failedCheckIds.Add(f.CheckId);
                }
            }

            if (errors == 0 && warnings == 0) return 100;
            int total = Mathf.Max(1, checksInCategory);
            int passRatio = Mathf.RoundToInt(((total - Mathf.Min(total, failedCheckIds.Count)) / (float)total) * 100f);
            int penaltyScore = 100 - (errors * 16) - (warnings * 8);
            return Mathf.Clamp(Mathf.Min(passRatio, penaltyScore), 10, 95);
        }

        private static int ComputeSceneSetupPercent(ScanResult result)
        {
            int setupIssues = 0;
            for (int i = 0; i < result.Findings.Count; i++)
            {
                Finding f = result.Findings[i];
                if (f.Severity == Severity.Info) continue;
                if (f.CheckId == MainCamera2DCheck.CheckId ||
                    f.CheckId == InvertedSortingLayerOrderCheck.CheckId ||
                    f.CheckId == TilemapCameraMsaaCheck.CheckId ||
                    f.CheckId == Physics2DScriptSimulationModeCheck.CheckId ||
                    f.CheckId == InteractiveCanvasWithoutEventSystemCheck.CheckId ||
                    f.CheckId == InputHandlingMismatchCheck.CheckId ||
                    f.CheckId == PlayerMovementAxisFrozenCheck.CheckId ||
                    f.CheckId == PlayModeTimeScaleFrozenCheck.CheckId ||
                    f.CheckId == BrokenPlayerInputOrDisabledControllerCheck.CheckId ||
                    f.CheckId == PlayerSpawnTrapCheck.CheckId ||
                    f.CheckId == BuriedTriggerColliderCheck.CheckId)
                {
                    setupIssues++;
                }
            }

            if (setupIssues == 0) return 100;
            return Mathf.Clamp(100 - setupIssues * 20, 20, 95);
        }

        public static SceneResourceSnapshot CollectSceneResourceSnapshot()
        {
            Scene active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded)
            {
                return default;
            }

            int spritesCount = 0;
            int dynamicRb = 0;
            int colliders = 0;
            var uniqueMaterials = new HashSet<Material>();
            var uniqueTextures = new HashSet<Texture>();

            GameObject[] roots = active.GetRootGameObjects();
            var srList = new List<SpriteRenderer>(64);
            var trList = new List<TilemapRenderer>(8);
            var rbList = new List<Rigidbody2D>(16);
            var colList = new List<Collider2D>(64);

            for (int r = 0; r < roots.Length; r++)
            {
                GameObject root = roots[r];
                if (root == null) continue;

                srList.Clear();
                root.GetComponentsInChildren(false, srList);
                for (int i = 0; i < srList.Count; i++)
                {
                    SpriteRenderer sr = srList[i];
                    if (sr == null || !sr.enabled) continue;
                    spritesCount++;
                    if (sr.sharedMaterial != null) uniqueMaterials.Add(sr.sharedMaterial);
                    if (sr.sprite != null && sr.sprite.texture != null) uniqueTextures.Add(sr.sprite.texture);
                }

                trList.Clear();
                root.GetComponentsInChildren(false, trList);
                for (int i = 0; i < trList.Count; i++)
                {
                    TilemapRenderer tr = trList[i];
                    if (tr == null || !tr.enabled) continue;
                    spritesCount++;
                    if (tr.sharedMaterial != null) uniqueMaterials.Add(tr.sharedMaterial);
                }

                rbList.Clear();
                root.GetComponentsInChildren(false, rbList);
                for (int i = 0; i < rbList.Count; i++)
                {
                    if (rbList[i] != null && rbList[i].bodyType == RigidbodyType2D.Dynamic)
                    {
                        dynamicRb++;
                    }
                }

                colList.Clear();
                root.GetComponentsInChildren(false, colList);
                for (int i = 0; i < colList.Count; i++)
                {
                    if (colList[i] != null && colList[i].enabled)
                    {
                        colliders++;
                    }
                }
            }

            long totalTexBytes = 0;
            foreach (Texture tex in uniqueTextures)
            {
                if (tex != null)
                {
                    totalTexBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                }
            }

            return new SceneResourceSnapshot
            {
                SpritesCount = spritesCount,
                DynamicRigidbodiesCount = dynamicRb,
                Colliders2DCount = colliders,
                UniqueMaterialsCount = uniqueMaterials.Count,
                TextureMemoryMb = totalTexBytes / (1024f * 1024f)
            };
        }

        public static bool IsFastPlayModeEnabled()
        {
            return EditorSettings.enterPlayModeOptionsEnabled &&
                   (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) != 0;
        }

        public static void SetFastPlayModeEnabled(bool enabled)
        {
            if (Application.isPlaying) return;

            if (enabled)
            {
                EditorSettings.enterPlayModeOptionsEnabled = true;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            }
            else
            {
                EditorSettings.enterPlayModeOptionsEnabled = false;
            }
        }

        public static string DetectRenderPipelineName()
        {
            RenderPipelineAsset asset = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
            if (asset == null) return "Built-in";

            string typeName = asset.GetType().Name;
            if (typeName.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0) return "URP";
            if (typeName.IndexOf("HD", StringComparison.OrdinalIgnoreCase) >= 0) return "HDRP";
            return typeName;
        }

        public static string BuildMarkdownReport(ScanResult result)
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine("# Kickstart2D Diagnostic Report");
            sb.AppendLine();

            string scopeLabel = result == null
                ? "Active Scene"
                : (result.Scope == ScanScope.OpenPrefab ? "Open Prefab" : (result.Scope == ScanScope.Project ? "Project" : "Active Scene"));
            string fastPlayLabel = IsFastPlayModeEnabled() ? "Domain Reload Disabled" : "Domain Reload Enabled";

            sb.Append("- **Environment:** Unity ");
            sb.Append(Application.unityVersion);
            sb.Append(" | Pipeline: ");
            sb.Append(DetectRenderPipelineName());
            sb.Append(" | Input: ");
            sb.Append(InputHandlingMismatchCheck.GetActiveInputHandlingLabel());
            sb.Append(" | Fast Play Mode: ");
            sb.AppendLine(fastPlayLabel);

            if (result == null)
            {
                sb.AppendLine($"- **Scope:** {scopeLabel} | **Summary:** No scan has been run yet.");
                return sb.ToString();
            }

            if (!result.HasValidTarget)
            {
                sb.AppendLine($"- **Scope:** {scopeLabel} | **Summary:** {SanitizeRelativeText(result.StatusNotice ?? "No valid scan target.")}");
                return sb.ToString();
            }

            string tipsPart = result.InfoCount > 0 ? $" · {result.InfoCount} Tip{(result.InfoCount == 1 ? "" : "s")}" : string.Empty;
            sb.AppendLine($"- **Scope:** {scopeLabel} | **Summary:** {result.ErrorCount} Errors · {result.WarningCount} Warnings{tipsPart} · {result.PassedChecks.Count} Passed");
            sb.AppendLine();

            if (result.Findings.Count == 0)
            {
                sb.AppendLine($"All {result.ChecksRun.Count} deterministic checks passed cleanly.");
                return sb.ToString();
            }

            sb.AppendLine($"## Active Findings ({result.Findings.Count})");
            for (int i = 0; i < result.Findings.Count; i++)
            {
                Finding f = result.Findings[i];
                string sev = f.Severity == Severity.Error ? "Error" : (f.Severity == Severity.Warning ? "Warning" : "Tip");
                sb.AppendLine();
                sb.AppendLine($"### {i + 1}. [{sev}] {SanitizeRelativeText(f.Title)} ({f.Category})");

                string evidence = SanitizeRelativeText(f.Evidence);
                if (!string.IsNullOrEmpty(f.AssetPath))
                {
                    string relPath = SanitizeRelativePath(f.AssetPath);
                    string lineNote = f.LineNumber > 1 ? $" (Line {f.LineNumber})" : string.Empty;
                    if (!string.IsNullOrEmpty(relPath) && evidence.IndexOf(relPath, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        sb.AppendLine($"- **Location:** `{relPath}`{lineNote}");
                    }
                }

                if (!string.IsNullOrEmpty(evidence))
                {
                    sb.AppendLine($"- **Details:** {evidence}");
                }

                if (!string.IsNullOrEmpty(f.HowToFix))
                {
                    sb.AppendLine($"- **{SanitizeRelativeText(f.HowToFix)}**");
                }
            }

            return sb.ToString();
        }

        private static string SanitizeRelativePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string norm = path.Replace('\\', '/');

            string projectRoot = Path.GetDirectoryName(Application.dataPath)?.Replace('\\', '/').TrimEnd('/');
            if (!string.IsNullOrEmpty(projectRoot) && norm.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
            {
                return norm.Substring(projectRoot.Length + 1);
            }

            int assetsIdx = norm.IndexOf("Assets/", StringComparison.OrdinalIgnoreCase);
            if (assetsIdx >= 0) return norm.Substring(assetsIdx);

            int pkgIdx = norm.IndexOf("Packages/", StringComparison.OrdinalIgnoreCase);
            if (pkgIdx >= 0) return norm.Substring(pkgIdx);

            return Path.GetFileName(norm);
        }

        private static string SanitizeRelativeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string result = text.Replace('\\', '/');

            string projectRoot = Path.GetDirectoryName(Application.dataPath)?.Replace('\\', '/').TrimEnd('/');
            if (!string.IsNullOrEmpty(projectRoot))
            {
                result = result.Replace(projectRoot + "/", string.Empty);
                result = result.Replace(projectRoot, string.Empty);
            }

            string dataPath = (Application.dataPath ?? string.Empty).Replace('\\', '/').TrimEnd('/');
            if (!string.IsNullOrEmpty(dataPath))
            {
                result = result.Replace(dataPath + "/", "Assets/");
            }

            return result;
        }
    }
}
