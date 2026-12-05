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
        // Tab 3: Play-Mode Tweaks, Test at Camera & Exact Box2D Jump Arc
        // =========================================================================

        private void UpdateKinematicReadouts()
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            Kickstart2DSettings settings = Kickstart2DSettings.GetOrCreateSettings();
            float speed = _sliderTuneSpeed?.value ?? (settings != null ? settings.defaultMoveSpeed : 7.8f);
            float dist = _sliderTuneJump?.value ?? (settings != null ? settings.defaultJumpDistance : 6.0f);
            float grav = _sliderTuneGravity?.value ?? (settings != null ? settings.defaultGravityScale : 3.6f);
            float damping = trav != null ? trav.LinearDamping : 0f;

            RecalculateKinematics(speed, dist, grav, damping);
        }

        private void RecalculateKinematics(float speed, float dist, float grav, float linearDamping = 0f)
        {
            float safeGrav = Mathf.Max(0.5f, grav);
            float safeSpeed = Mathf.Max(0.5f, speed);
            float impulse = KickstartPlayerController2D.CalculateJumpForceFromDistance(dist, safeSpeed, safeGrav);

            _cachedSpeed = safeSpeed;
            _cachedForce = impulse;
            _cachedGravScale = safeGrav;
            _cachedLinearDamping = Mathf.Max(0f, linearDamping);
            _cachedSim = KickstartKinematicsCalculator.SimulateJumpArcFixedStep(
                _cachedSpeed,
                _cachedForce,
                _cachedGravScale,
                _cachedLinearDamping);

            if (_lblReadoutImpulse != null) _lblReadoutImpulse.text = $"{impulse:F1} u/s launch";
            if (_lblReadoutApex != null) _lblReadoutApex.text = $"{_cachedSim.ApexHeight:F2} m";
            if (_lblReadoutHangtime != null) _lblReadoutHangtime.text = $"{_cachedSim.HangtimeSeconds:F2} s hangtime";
            if (_matrixValDash != null) _matrixValDash.text = $"{_cachedSim.HorizontalReach:F1} tiles";
            if (_matrixValHurdle != null) _matrixValHurdle.text = $"{_cachedSim.ApexHeight:F1} tiles high";
            if (_lblJumpArcSimMeta != null)
            {
                _lblJumpArcSimMeta.text =
                    $"Box2D fixed step ({_cachedSim.FixedDeltaTime:0.####}s) \u2022 linearDamping {_cachedLinearDamping:0.##} \u2022 gravityScale {_cachedGravScale:0.##}";
            }

            _trajectoryCanvas?.MarkDirtyRepaint();
        }

        private static void SetPresetPillActive(Button btn, bool active)
        {
            if (btn == null) return;
            if (active) btn.AddToClassList("btn-preset-pill-active");
            else btn.RemoveFromClassList("btn-preset-pill-active");
        }

        private void RefreshKinematicsTab()
        {
            KickstartKinematicsCalculator.AuditCharacterKinematics();
            var trav = KickstartKinematicsCalculator.CurrentTraversal;

            if (_lblPlayerLinkedStatus != null)
            {
                if (trav.FoundPlayer && trav.PlayerGameObject != null)
                {
                    string mode = Application.isPlaying ? "[LIVE PLAY MODE]" : "[Edit Mode]";
                    _lblPlayerLinkedStatus.text = $"Linked: {trav.PlayerName} {mode}";
                    _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-off");
                    if (Application.isPlaying) _statusPlayerIndicator?.AddToClassList("status-indicator-dot-play");
                    else _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-play");
                }
                else
                {
                    _lblPlayerLinkedStatus.text = "No Rigidbody2D Linked (Select a Rigidbody2D or Player)";
                    _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-play");
                    _statusPlayerIndicator?.AddToClassList("status-indicator-dot-off");
                }
            }

            if (_lblKinTarget != null)
            {
                _lblKinTarget.text = $"Target: '{trav.PlayerName}' ({trav.DetectionSource}) \u2022 Keyed by GlobalObjectId.";
            }

            if (_sliderTuneGravity != null) _sliderTuneGravity.SetValueWithoutNotify(trav.GravityScale);
            if (_sliderTuneSpeed != null) _sliderTuneSpeed.SetValueWithoutNotify(trav.MoveSpeed);
            if (_sliderTuneJump != null) _sliderTuneJump.SetValueWithoutNotify(trav.JumpDistance);

            RefreshSnapshotControlsState();
            RefreshTestAtCameraUI();
            RefreshFastPlayModeUI();
            RecalculateKinematics(trav.MoveSpeed, trav.JumpDistance, trav.GravityScale, trav.LinearDamping);
        }

        public void RefreshFastPlayModeUI()
        {
            bool fastEnabled = DiagnosticRunner.IsFastPlayModeEnabled();
            if (_lblFastPlayStatus != null)
            {
                _lblFastPlayStatus.text = fastEnabled ? "Instant Play Mode" : "Standard Reload";
                _lblFastPlayStatus.RemoveFromClassList("issue-badge-success");
                _lblFastPlayStatus.RemoveFromClassList("issue-badge-warning");
                _lblFastPlayStatus.AddToClassList(fastEnabled ? "issue-badge-success" : "issue-badge-warning");
            }

            if (_btnToggleFastPlay != null)
            {
                _btnToggleFastPlay.text = fastEnabled ? "Restore Standard Reload" : "Enable Fast Play Mode";
                _btnToggleFastPlay.SetEnabled(!Application.isPlaying);
            }

            if (_lblFastPlaySafety != null)
            {
                var unguarded = FastPlayModeReadinessCheck.FindUnguardedStaticTypes();
                if (unguarded.Count == 0)
                {
                    _lblFastPlaySafety.text = "\u2713 Ready \u2014 0 unguarded static fields detected in your runtime scripts.";
                    _lblFastPlaySafety.style.color = new Color(0.561f, 0.678f, 0.584f, 1f);
                }
                else
                {
                    _lblFastPlaySafety.text =
                        $"\u26a0 {unguarded.Count} script(s) use static fields that won't auto-reset without Domain Reload \u2014 enable \"Experimental & Tips\" in 2D Doctor to locate them.";
                    _lblFastPlaySafety.style.color = new Color(0.984f, 0.749f, 0.141f, 1f);
                }
            }
        }

        private void ToggleFastPlayModeAction()
        {
            if (Application.isPlaying) return;
            bool nextState = !DiagnosticRunner.IsFastPlayModeEnabled();
            DiagnosticRunner.SetFastPlayModeEnabled(nextState);
            RefreshFastPlayModeUI();
            ShowActionToast(nextState
                ? "\u2713 Fast Play Mode enabled (Domain Reload disabled)"
                : "Restored Standard Reload on Play Mode entry");
        }

        public void RefreshSnapshotControlsState()
        {
            bool isPlaying = Application.isPlaying;
            bool sceneSaved = KickstartKinematicsCalculator.IsActiveSceneSavedForTweaks(out _);
            bool hasTweaks = KickstartKinematicsCalculator.HasSavedTweaks();
            var bundle = hasTweaks ? KickstartKinematicsCalculator.GetSavedTweaksBundle() : null;

            if (_tweaksUnsavedBanner != null)
            {
                _tweaksUnsavedBanner.style.display = sceneSaved ? DisplayStyle.None : DisplayStyle.Flex;
            }

            if (_btnCaptureSnapshot != null)
            {
                _btnCaptureSnapshot.SetEnabled(isPlaying && sceneSaved);
            }

            if (_btnRestoreSnapshot != null)
            {
                _btnRestoreSnapshot.SetEnabled(!isPlaying && hasTweaks && bundle != null && bundle.Objects.Count > 0);
            }

            if (_btnDiscardSnapshot != null)
            {
                _btnDiscardSnapshot.style.display = hasTweaks ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_tweaksDiffList != null)
            {
                _tweaksDiffList.Clear();
                if (hasTweaks && bundle != null)
                {
                    List<string> diffLines = KickstartKinematicsCalculator.BuildBeforeAfterDiffLines(bundle);
                    _tweaksDiffList.style.display = diffLines.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    for (int i = 0; i < diffLines.Count; i++)
                    {
                        var lbl = new Label(diffLines[i]);
                        lbl.AddToClassList("doctor-passed-title");
                        lbl.style.paddingTop = 2;
                        lbl.style.paddingBottom = 2;
                        _tweaksDiffList.Add(lbl);
                    }
                }
                else
                {
                    _tweaksDiffList.style.display = DisplayStyle.None;
                }
            }

            if (_lblSnapshotInfo != null)
            {
                if (!sceneSaved)
                {
                    _lblSnapshotInfo.text = "Scene must be saved before capturing tweaks. Stored in SessionState (clears when Unity closes).";
                }
                else if (hasTweaks && bundle != null)
                {
                    string skippedNote = bundle.SkippedRuntimeCount > 0
                        ? $" \u2022 Skipped {bundle.SkippedRuntimeCount} runtime-spawned object(s)"
                        : string.Empty;
                    _lblSnapshotInfo.text =
                        $"Captured {bundle.Objects.Count} object(s) at {bundle.CapturedAtLocal}{skippedNote}. Stored in SessionState (clears when Unity closes).";
                }
                else if (isPlaying)
                {
                    _lblSnapshotInfo.text = "Play Mode active \u2014 tweak objects, then click Save Current Tweaks. Stored in SessionState (clears when Unity closes).";
                }
                else
                {
                    _lblSnapshotInfo.text = "Enter Play Mode, adjust values, and click Save Current Tweaks. Stored in SessionState (clears when Unity closes).";
                }
            }
        }

        private void RefreshTestAtCameraUI()
        {
            if (_lblCapturedPivot == null) return;
            if (KickstartKinematicsCalculator.HasCapturedScenePivot)
            {
                Vector3 p = KickstartKinematicsCalculator.CapturedScenePivot;
                _lblCapturedPivot.text = $"Captured Pivot: ({p.x:F2}, {p.y:F2}, 0) \u2022 Placed on EnteredPlayMode only (scene never dirtied).";
            }
            else
            {
                _lblCapturedPivot.text = "No Scene Pivot captured yet. Click 'Capture Scene Pivot' without moving any scene object.";
            }
        }

        private void CaptureScenePivotAction()
        {
            if (KickstartKinematicsCalculator.CaptureScenePivot(out Vector3 pivot))
            {
                RefreshTestAtCameraUI();
                ShowActionToast($"\u2713 Captured Scene Pivot ({pivot.x:F2}, {pivot.y:F2}, 0) without dirtying scene");
            }
            else
            {
                ShowActionToast("! Open a Scene View first to capture its pivot");
            }
        }

        public void DiscardSavedSnapshotAction()
        {
            KickstartKinematicsCalculator.ClearSavedTweaks();
            RefreshSnapshotControlsState();
            ShowActionToast("\u2713 Discarded saved Play-Mode tweaks");
        }

        public void CapturePlayModeSnapshotAction()
        {
            var candidates = new List<GameObject>();
            GameObject[] sel = Selection.gameObjects;
            if (sel != null)
            {
                for (int i = 0; i < sel.Length; i++)
                {
                    if (sel[i] != null) candidates.Add(sel[i]);
                }
            }
            KickstartKinematicsCalculator.AuditCharacterKinematics();
            if (KickstartKinematicsCalculator.CurrentTraversal?.PlayerGameObject != null)
            {
                candidates.Add(KickstartKinematicsCalculator.CurrentTraversal.PlayerGameObject);
            }

            KickstartKinematicsCalculator.CapturePlayModeTweaks(
                candidates.ToArray(),
                out _,
                out _,
                out string message);
            RefreshSnapshotControlsState();
            ShowActionToast(message);
        }

        public bool ApplySavedSnapshotAction()
        {
            if (Application.isPlaying) return false;
            bool ok = KickstartKinematicsCalculator.ApplyPlayModeTweaks(out _, out string message);
            RefreshKinematicsTab();
            SyncWithActiveScene();
            if (ok) ShowNotification(new GUIContent(message));
            ShowActionToast(message);
            return ok;
        }

        public void PingActivePlayer(bool showDialogIfNotFound = true)
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            if (trav.PlayerGameObject == null)
            {
                KickstartKinematicsCalculator.AuditCharacterKinematics();
                trav = KickstartKinematicsCalculator.CurrentTraversal;
            }

            if (trav.PlayerGameObject != null)
            {
                Selection.activeGameObject = trav.PlayerGameObject;
                EditorGUIUtility.PingObject(trav.PlayerGameObject);
                ShowActionToast($"\u2713 Selected & pinged '{trav.PlayerGameObject.name}'");
            }
            else if (showDialogIfNotFound)
            {
                ShowActionToast("No Player or Rigidbody2D GameObject found in active scene");
            }
        }

        private void ApplyLiveGravity(float gravityScale)
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            trav.GravityScale = gravityScale;
            float updatedJumpForce = KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, gravityScale);
            trav.JumpForce = updatedJumpForce;

            if (trav.PlayerGameObject != null)
            {
                var rb = trav.PlayerGameObject.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    if (!Application.isPlaying) Undo.RecordObject(rb, "Tune Player Gravity");
                    rb.gravityScale = gravityScale;
                    EditorUtility.SetDirty(rb);
                }

                SetPlayerParameter(trav.PlayerGameObject, "jumpForce", updatedJumpForce);
            }
            RecalculateKinematics(trav.MoveSpeed, trav.JumpDistance, gravityScale, trav.LinearDamping);
            SceneView.RepaintAll();
        }

        private void ApplyLiveSpeed(float speed)
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            trav.MoveSpeed = speed;
            float updatedJumpForce = KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, speed, trav.GravityScale);
            trav.JumpForce = updatedJumpForce;

            if (trav.PlayerGameObject != null)
            {
                SetPlayerParameter(trav.PlayerGameObject, "moveSpeed", speed);
                SetPlayerParameter(trav.PlayerGameObject, "jumpForce", updatedJumpForce);
            }
            RecalculateKinematics(speed, trav.JumpDistance, trav.GravityScale, trav.LinearDamping);
            SceneView.RepaintAll();
        }

        private void ApplyLiveJump(float jumpDistance)
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            trav.JumpDistance = jumpDistance;
            float jumpForce = KickstartPlayerController2D.CalculateJumpForceFromDistance(jumpDistance, trav.MoveSpeed, trav.GravityScale);
            trav.JumpForce = jumpForce;

            if (trav.PlayerGameObject != null)
            {
                SetPlayerParameter(trav.PlayerGameObject, "jumpDistance", jumpDistance);
                SetPlayerParameter(trav.PlayerGameObject, "jumpForce", jumpForce);
            }
            RecalculateKinematics(trav.MoveSpeed, jumpDistance, trav.GravityScale, trav.LinearDamping);
            SceneView.RepaintAll();
        }

        private void SetPlayerParameter(GameObject go, string paramName, float val)
        {
            if (go == null) return;
            var kpc = go.GetComponent<KickstartPlayerController2D>();
            if (kpc != null)
            {
                Undo.RecordObject(kpc, "Tune Player Parameter");
                var f = typeof(KickstartPlayerController2D).GetField(paramName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.IgnoreCase);
                if (f != null) f.SetValue(kpc, val);
                EditorUtility.SetDirty(kpc);
                return;
            }

            var monoBehaviours = go.GetComponents<MonoBehaviour>();
            foreach (var mb in monoBehaviours)
            {
                if (mb == null) continue;
                using (var so = new SerializedObject(mb))
                {
                    var prop = so.GetIterator();
                    bool enterChildren = true;
                    while (prop.NextVisible(enterChildren))
                    {
                        enterChildren = false;
                        if (prop.propertyType == SerializedPropertyType.Float &&
                            string.Equals(prop.name, paramName, StringComparison.OrdinalIgnoreCase))
                        {
                            Undo.RecordObject(mb, "Tune Player Parameter");
                            prop.floatValue = val;
                            so.ApplyModifiedProperties();
                            EditorUtility.SetDirty(mb);
                            return;
                        }
                    }
                }

                var t = mb.GetType();
                var f = t.GetField(paramName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.IgnoreCase);
                if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
                {
                    Undo.RecordObject(mb, "Tune Player Parameter");
                    f.SetValue(mb, f.FieldType == typeof(float) ? val : (int)val);
                    EditorUtility.SetDirty(mb);
                    return;
                }
            }
        }

        private void OnGenerateTrajectoryVisualContent(MeshGenerationContext mgc)
        {
            if (_trajectoryCanvas == null) return;
            Rect r = _trajectoryCanvas.contentRect;
            float w = r.width > 10f ? r.width : _trajectoryCanvas.resolvedStyle.width;
            float h = r.height > 10f ? r.height : _trajectoryCanvas.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 10f || h < 10f) return;

            var painter = mgc.painter2D;
            painter.fillColor = new Color(0.08f, 0.08f, 0.08f, 1f);
            painter.BeginPath();
            painter.MoveTo(new Vector2(0, 0));
            painter.LineTo(new Vector2(w, 0));
            painter.LineTo(new Vector2(w, h));
            painter.LineTo(new Vector2(0, h));
            painter.ClosePath();
            painter.Fill();

            const float maxTilesX = 14f;
            const float maxTilesY = 6f;
            float padL = 22f;
            float padR = 14f;
            float padT = 14f;
            float padB = 20f;
            float plotW = Mathf.Max(20f, w - padL - padR);
            float plotH = Mathf.Max(20f, h - padT - padB);
            float groundY = padT + plotH;

            painter.strokeColor = new Color(0.20f, 0.22f, 0.21f, 0.6f);
            painter.lineWidth = 1f;
            for (int tx = 0; tx <= (int)maxTilesX; tx += 2)
            {
                float x = padL + (tx / maxTilesX) * plotW;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, padT));
                painter.LineTo(new Vector2(x, groundY));
                painter.Stroke();
            }
            for (int ty = 1; ty <= (int)maxTilesY; ty++)
            {
                float y = groundY - (ty / maxTilesY) * plotH;
                painter.BeginPath();
                painter.MoveTo(new Vector2(padL, y));
                painter.LineTo(new Vector2(padL + plotW, y));
                painter.Stroke();
            }

            painter.strokeColor = new Color(0.29f, 0.41f, 0.32f, 1f);
            painter.lineWidth = 2f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(padL - 4f, groundY));
            painter.LineTo(new Vector2(padL + plotW + 4f, groundY));
            painter.Stroke();

            Vector2[] pts = _cachedSim.Points;
            if (pts == null || pts.Length < 2) return;

            float endNormX = Mathf.Clamp(_cachedSim.HorizontalReach / maxTilesX, 0f, 1.0f);
            float endX = padL + (endNormX * plotW);
            painter.strokeColor = new Color(0.56f, 0.68f, 0.58f, 0.75f);
            painter.lineWidth = 2.5f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(padL, groundY));
            painter.LineTo(new Vector2(endX, groundY));
            painter.Stroke();

            painter.strokeColor = new Color(0.56f, 0.68f, 0.58f, 1f);
            painter.lineWidth = 2.5f;
            painter.BeginPath();

            Vector2 apexPlot = Vector2.zero;
            float bestPhysY = -1f;

            for (int i = 0; i < pts.Length; i++)
            {
                float normX = Mathf.Clamp(pts[i].x / maxTilesX, 0f, 1.02f);
                float normY = Mathf.Clamp(pts[i].y / maxTilesY, 0f, 1.02f);
                Vector2 plotPt = new Vector2(padL + (normX * plotW), groundY - (normY * plotH));

                if (i == 0) painter.MoveTo(plotPt);
                else painter.LineTo(plotPt);

                if (pts[i].y > bestPhysY)
                {
                    bestPhysY = pts[i].y;
                    apexPlot = plotPt;
                }
            }
            painter.Stroke();

            if (bestPhysY > 0f)
            {
                painter.strokeColor = new Color(0.56f, 0.68f, 0.58f, 0.4f);
                painter.lineWidth = 1f;
                painter.BeginPath();
                painter.MoveTo(apexPlot);
                painter.LineTo(new Vector2(apexPlot.x, groundY));
                painter.Stroke();

                painter.fillColor = new Color(0.64f, 0.76f, 0.66f, 1f);
                painter.BeginPath();
                painter.Arc(apexPlot, 4.5f, 0, 360f);
                painter.Fill();
            }

            painter.fillColor = new Color(0.56f, 0.68f, 0.58f, 1f);
            painter.BeginPath();
            painter.Arc(new Vector2(endX, groundY), 4.0f, 0, 360f);
            painter.Fill();
        }

        private void SyncKinematicsWithSceneSelection()
        {
            KickstartKinematicsCalculator.AuditCharacterKinematics();
            var trav = KickstartKinematicsCalculator.CurrentTraversal;

            if (_sliderTuneSpeed != null) _sliderTuneSpeed.SetValueWithoutNotify(trav.MoveSpeed);
            if (_sliderTuneJump != null) _sliderTuneJump.SetValueWithoutNotify(trav.JumpDistance);
            if (_sliderTuneGravity != null) _sliderTuneGravity.SetValueWithoutNotify(trav.GravityScale);

            if (_lblPlayerLinkedStatus != null)
            {
                if (trav.FoundPlayer && trav.PlayerGameObject != null)
                {
                    string mode = Application.isPlaying ? "[LIVE PLAY MODE]" : "[Edit Mode]";
                    _lblPlayerLinkedStatus.text = $"Linked: {trav.PlayerName} {mode}";
                    _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-off");
                    if (Application.isPlaying) _statusPlayerIndicator?.AddToClassList("status-indicator-dot-play");
                    else _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-play");
                }
                else
                {
                    _lblPlayerLinkedStatus.text = "No Rigidbody2D Linked (Select a Rigidbody2D or Player)";
                    _statusPlayerIndicator?.RemoveFromClassList("status-indicator-dot-play");
                    _statusPlayerIndicator?.AddToClassList("status-indicator-dot-off");
                }
            }

            if (_lblKinTarget != null)
            {
                _lblKinTarget.text = $"Target: '{trav.PlayerName}' ({trav.DetectionSource}) \u2022 Keyed by GlobalObjectId.";
            }

            RecalculateKinematics(trav.MoveSpeed, trav.JumpDistance, trav.GravityScale, trav.LinearDamping);
        }

        private void OnWindowSceneGUI(SceneView sceneView)
        {
            var trav = KickstartKinematicsCalculator.CurrentTraversal;
            if (trav == null || trav.PlayerGameObject == null) return;

            bool isSelectedTarget = Selection.activeGameObject == trav.PlayerGameObject;
            if (_activeTab != TabIndex.PlayModeTweaks && !isSelectedTarget) return;

            GameObject targetGo = trav.PlayerGameObject;
            Collider2D col = targetGo.GetComponent<Collider2D>();
            Vector3 startPos = col != null
                ? new Vector3(col.bounds.center.x, col.bounds.min.y, targetGo.transform.position.z)
                : targetGo.transform.position;

            var sim = KickstartKinematicsCalculator.SimulateJumpArcFixedStep(
                trav.MoveSpeed,
                KickstartPlayerController2D.CalculateJumpForceFromDistance(trav.JumpDistance, trav.MoveSpeed, trav.GravityScale),
                trav.GravityScale,
                trav.LinearDamping);

            if (sim.Points == null || sim.Points.Length < 2) return;

            Vector3[] forwardArc = new Vector3[sim.Points.Length];
            Vector3[] backwardArc = new Vector3[sim.Points.Length];
            Vector3 apexWorld = startPos;
            float maxY = -1f;

            for (int i = 0; i < sim.Points.Length; i++)
            {
                forwardArc[i] = startPos + new Vector3(sim.Points[i].x, sim.Points[i].y, 0f);
                backwardArc[i] = startPos + new Vector3(-sim.Points[i].x, sim.Points[i].y, 0f);
                if (sim.Points[i].y > maxY)
                {
                    maxY = sim.Points[i].y;
                    apexWorld = forwardArc[i];
                }
            }

            Color prevCol = Handles.color;
            Handles.color = new Color(0.56f, 0.68f, 0.58f, 0.32f);
            Handles.DrawAAPolyLine(2.2f, backwardArc);

            Handles.color = new Color(0.56f, 0.68f, 0.58f, 0.92f);
            Handles.DrawAAPolyLine(3.2f, forwardArc);

            Vector3 landingRight = forwardArc[forwardArc.Length - 1];
            Handles.color = new Color(0.42f, 0.56f, 0.45f, 0.45f);
            Handles.DrawDottedLine(startPos, landingRight, 4f);
            Handles.DrawSolidDisc(landingRight, Vector3.forward, 0.14f);

            Handles.color = new Color(0.96f, 0.62f, 0.04f, 0.95f);
            Handles.DrawSolidDisc(apexWorld, Vector3.forward, 0.12f);

            GUIStyle style = new GUIStyle(EditorStyles.boldLabel);
            style.normal.textColor = new Color(0.85f, 0.94f, 0.87f, 1f);
            style.fontSize = 11;
            Handles.Label(apexWorld + Vector3.up * 0.35f, $"Jump Arc: {sim.ApexHeight:F2}m high \u2022 {sim.HorizontalReach:F1}u reach", style);

            Handles.color = prevCol;
        }

    }
}
