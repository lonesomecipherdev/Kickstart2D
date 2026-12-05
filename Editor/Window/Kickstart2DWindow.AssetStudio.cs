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
        // Tab 2: Asset Studio Pipeline
        // =========================================================================

        private void SetStudioGridPreset(int cols, int rows, bool singleMode, string label)
        {
            _studioIsSingleMode = singleMode;
            _studioCols = Mathf.Clamp(cols, 1, 64);
            _studioRows = Mathf.Clamp(rows, 1, 64);
            _studioGridCols?.SetValueWithoutNotify(_studioCols);
            _studioGridRows?.SetValueWithoutNotify(_studioRows);
            UpdateStudioImportControlsUI();
            ShowActionToast($"\u2713 Grid Slicer preset: {label}");
        }

        private void SetStudioManualPpu(int ppu)
        {
            _studioManualPpu = ppu;
            _studioAutoScaleHero = false;
            _studioToggleAutoScale?.SetValueWithoutNotify(false);
            UpdateStudioImportControlsUI();
            ShowActionToast($"\u2713 Manual PPU set to {ppu}");
        }

        private KickstartAssetStudio.ImportOptions BuildStudioImportOptions()
        {
            return new KickstartAssetStudio.ImportOptions
            {
                IsSingleSprite = _studioIsSingleMode,
                Columns = Mathf.Clamp(_studioCols, 1, 64),
                Rows = Mathf.Clamp(_studioRows, 1, 64),
                AutoRemoveSolidBg = _studioRemoveBg,
                BgTolerance = KickstartAssetStudio.DefaultBgKeyTolerance,
                AutoScaleHeroHeight = _studioAutoScaleHero,
                ManualPpu = _studioManualPpu
            };
        }

        private void UpdateStudioImportControlsUI()
        {
            SetPresetPillActive(_studioPreset5x5, !_studioIsSingleMode && _studioCols == 5 && _studioRows == 5);
            SetPresetPillActive(_studioPreset4x4, !_studioIsSingleMode && _studioCols == 4 && _studioRows == 4);
            SetPresetPillActive(_studioPreset6x1, !_studioIsSingleMode && _studioCols == 6 && _studioRows == 1);
            SetPresetPillActive(_studioPresetSingle, _studioIsSingleMode);

            if (_studioSliceControls != null)
            {
                _studioSliceControls.style.display = _studioIsSingleMode ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (_studioManualPpuRow != null)
            {
                bool showManualPpu = _studioIsSingleMode || !_studioAutoScaleHero;
                _studioManualPpuRow.style.display = showManualPpu ? DisplayStyle.Flex : DisplayStyle.None;
            }

            SetPresetPillActive(_studioPpu16, _studioManualPpu == 16);
            SetPresetPillActive(_studioPpu32, _studioManualPpu == 32);
            SetPresetPillActive(_studioPpu48, _studioManualPpu == 48);
            SetPresetPillActive(_studioPpu64, _studioManualPpu == 64);
        }

        private void RefreshAssetStudioFromObject(UnityEngine.Object assetObj)
        {
            if (assetObj == null)
            {
                _studioActiveAssetPath = string.Empty;
                _studioActiveFrames = Array.Empty<Sprite>();
                _studioIdleFirstSprite = null;
                UpdateStudioSummaryPill();
                RefreshStudioControllerUIState();
                return;
            }

            _studioActiveFrames = KickstartAssetStudio.LoadOrderedSpritesFromObject(assetObj, out _studioActiveAssetPath);
            if (_studioActiveFrames.Length == 0 && assetObj is Sprite sp)
            {
                _studioActiveFrames = new[] { sp };
            }
            if (_studioActiveFrames.Length > 0)
            {
                _studioIdleFirstSprite = _studioActiveFrames[0];
            }

            ApplyDefaultRangesFromMainSheet(_studioActiveFrames.Length);
            UpdateStudioSummaryPill();
            RefreshStudioControllerUIState();
        }

        private static void RegisterStudioSpeedClamp(FloatField speedField)
        {
            speedField?.RegisterValueChangedCallback(evt =>
            {
                float clamped = Mathf.Clamp(evt.newValue, 0.25f, 4.0f);
                if (!Mathf.Approximately(clamped, evt.newValue))
                {
                    speedField.SetValueWithoutNotify(clamped);
                }
            });
        }

        private void ApplyDefaultRangesFromMainSheet(int frameCount)
        {
            if (frameCount <= 0) return;

            int endIdx = frameCount - 1;
            int defaultFps = KickstartAssetStudio.RecommendedFpsForFrameCount(frameCount);

            if (_studioIdleSheet == null || _studioIdleSheet.value == null)
            {
                _studioIdleStart?.SetValueWithoutNotify(0);
                _studioIdleEnd?.SetValueWithoutNotify(endIdx);
                _studioIdleFps?.SetValueWithoutNotify(defaultFps);
            }
            if (_studioRunSheet == null || _studioRunSheet.value == null)
            {
                _studioRunStart?.SetValueWithoutNotify(0);
                _studioRunEnd?.SetValueWithoutNotify(endIdx);
                _studioRunFps?.SetValueWithoutNotify(defaultFps);
            }
            if (_studioAttackSheet == null || _studioAttackSheet.value == null)
            {
                _studioAttackStart?.SetValueWithoutNotify(0);
                _studioAttackEnd?.SetValueWithoutNotify(endIdx);
                _studioAttackFps?.SetValueWithoutNotify(defaultFps);
            }
            if (_studioJumpSheet == null || _studioJumpSheet.value == null)
            {
                _studioJumpStart?.SetValueWithoutNotify(0);
                _studioJumpEnd?.SetValueWithoutNotify(endIdx);
                _studioJumpFps?.SetValueWithoutNotify(defaultFps);
            }
        }

        private void UpdateStudioSummaryPill()
        {
            if (_studioAnimSummaryPill == null) return;

            int totalFrames = 0;
            int sheetCount = 0;
            if (_studioIdleEnabled != null && _studioIdleEnabled.value)
            {
                int n = CountFramesForRow(_studioIdleSheet, _studioActiveFrames);
                if (n > 0) { totalFrames += n; sheetCount++; }
            }
            if (_studioRunEnabled != null && _studioRunEnabled.value)
            {
                int n = CountFramesForRow(_studioRunSheet, _studioActiveFrames);
                if (n > 0) { totalFrames += n; sheetCount++; }
            }
            if (_studioAttackEnabled != null && _studioAttackEnabled.value)
            {
                int n = CountFramesForRow(_studioAttackSheet, _studioActiveFrames);
                if (n > 0) { totalFrames += n; sheetCount++; }
            }
            if (_studioJumpEnabled != null && _studioJumpEnabled.value)
            {
                int n = CountFramesForRow(_studioJumpSheet, _studioActiveFrames);
                if (n > 0) { totalFrames += n; sheetCount++; }
            }

            _studioAnimSummaryPill.text = sheetCount > 0
                ? $"{sheetCount} state{(sheetCount == 1 ? "" : "s")} \u2022 {totalFrames} frames ready"
                : $"{(_studioActiveFrames != null ? _studioActiveFrames.Length : 0)} frames ready";
        }

        private static int CountFramesForRow(ObjectField rowField, Sprite[] fallback)
        {
            if (rowField != null && rowField.value is Texture2D tex)
            {
                return KickstartAssetStudio.LoadOrderedSpritesFromObject(tex, out _).Length;
            }
            return fallback != null ? fallback.Length : 0;
        }

        private void OnStudioStateSheetChanged(string stateName, Texture2D tex, Toggle toggle, IntegerField startF, IntegerField endF, IntegerField fpsF, FloatField speedF)
        {
            if (tex == null)
            {
                UpdateStudioSummaryPill();
                return;
            }

            Sprite[] frames = KickstartAssetStudio.LoadOrderedSpritesFromObject(tex, out string path);
            if (frames.Length > 0)
            {
                toggle?.SetValueWithoutNotify(true);
                startF?.SetValueWithoutNotify(0);
                endF?.SetValueWithoutNotify(frames.Length - 1);
                fpsF?.SetValueWithoutNotify(KickstartAssetStudio.RecommendedFpsForFrameCount(frames.Length));
                speedF?.SetValueWithoutNotify(KickstartAssetStudio.RecommendedSpeedForState(stateName, frames.Length));

                if (stateName == "Idle")
                {
                    _studioIdleFirstSprite = frames[0];
                    if (string.IsNullOrEmpty(_studioActiveAssetPath))
                    {
                        _studioActiveAssetPath = path;
                        _studioActiveFrames = frames;
                        _studioFieldActiveAsset?.SetValueWithoutNotify(tex);
                    }
                }
            }
            UpdateStudioSummaryPill();
        }

        private void ImportStateSheetIntoRow(string stateName, ObjectField targetField, Toggle toggle, IntegerField startF, IntegerField endF, IntegerField fpsF, FloatField speedF)
        {
            string filePath = EditorUtility.OpenFilePanel($"Import {stateName} Sprite Sheet", "", "png,jpg,jpeg");
            if (string.IsNullOrEmpty(filePath))
            {
                ShowActionToast($"{stateName} sheet import cancelled");
                return;
            }

            var opts = BuildStudioImportOptions();
            opts.IsSingleSprite = false;
            var res = KickstartAssetStudio.ImportExternalFile(filePath, opts);
            if (!res.Success)
            {
                ShowActionToast($"! {res.Message}");
                return;
            }

            targetField?.SetValueWithoutNotify(res.Texture);
            toggle?.SetValueWithoutNotify(true);
            int count = res.Frames != null ? res.Frames.Length : 0;
            startF?.SetValueWithoutNotify(0);
            endF?.SetValueWithoutNotify(Mathf.Max(0, count - 1));
            fpsF?.SetValueWithoutNotify(KickstartAssetStudio.RecommendedFpsForFrameCount(count));
            speedF?.SetValueWithoutNotify(KickstartAssetStudio.RecommendedSpeedForState(stateName, count));

            if (stateName == "Idle" || string.IsNullOrEmpty(_studioActiveAssetPath))
            {
                _studioActiveAssetPath = res.AssetPath;
                _studioActiveFrames = res.Frames ?? Array.Empty<Sprite>();
                _studioFieldActiveAsset?.SetValueWithoutNotify(res.Texture);
                if (stateName == "Idle" && res.MainSprite != null) _studioIdleFirstSprite = res.MainSprite;
                if (_studioCharName != null && (string.IsNullOrWhiteSpace(_studioCharName.value) || _studioCharName.value == "Cipher"))
                {
                    string inferred = KickstartAssetStudio.InferCharacterNameFromAssetName(Path.GetFileNameWithoutExtension(res.AssetPath));
                    if (!string.IsNullOrEmpty(inferred)) _studioCharName.SetValueWithoutNotify(inferred);
                }
            }

            UpdateStudioSummaryPill();
            ShowActionToast($"\u2713 {stateName}: {res.Message}");
        }

        private void ImportFileIntoAssetStudioAction()
        {
            string filePath = EditorUtility.OpenFilePanel("Select 2D Sprite or Sprite Sheet", "", "png,jpg,jpeg");
            if (string.IsNullOrEmpty(filePath))
            {
                ShowActionToast("Asset Studio import cancelled");
                return;
            }

            var result = KickstartAssetStudio.ImportExternalFile(filePath, BuildStudioImportOptions());
            ApplyStudioImportResult(result);
        }

        private void ApplySliceAndPpuActiveAssetAction()
        {
            UnityEngine.Object currentObj = _studioFieldActiveAsset != null ? _studioFieldActiveAsset.value : null;
            if (currentObj == null && !string.IsNullOrEmpty(_studioActiveAssetPath))
            {
                currentObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(_studioActiveAssetPath);
            }

            var result = KickstartAssetStudio.ConfigureAndSliceExistingObject(currentObj, BuildStudioImportOptions());
            ApplyStudioImportResult(result);
        }

        private void ApplyStudioImportResult(KickstartAssetStudio.ImportResult result)
        {
            if (!result.Success)
            {
                ShowActionToast($"! {result.Message}");
                return;
            }

            _studioActiveAssetPath = result.AssetPath;
            _studioActiveFrames = result.Frames ?? Array.Empty<Sprite>();
            _studioGeneratedController = null;
            _isLoadingControllerIntoStudio = true;
            _studioFieldGeneratedCtrl?.SetValueWithoutNotify(null);
            _isLoadingControllerIntoStudio = false;
            if (_studioActiveFrames.Length > 0) _studioIdleFirstSprite = _studioActiveFrames[0];

            UnityEngine.Object fieldObj = !_studioIsSingleMode
                ? (UnityEngine.Object)result.Texture ?? result.MainSprite
                : (UnityEngine.Object)result.MainSprite ?? result.Texture;
            _studioFieldActiveAsset?.SetValueWithoutNotify(fieldObj);

            if (_studioIdleSheet != null && _studioIdleSheet.value == null && result.Texture != null)
            {
                _studioIdleSheet.SetValueWithoutNotify(result.Texture);
                _studioIdleEnabled?.SetValueWithoutNotify(true);
            }

            if (_studioCharName != null && (string.IsNullOrWhiteSpace(_studioCharName.value) || _studioCharName.value == "Cipher"))
            {
                string inferred = KickstartAssetStudio.InferCharacterNameFromAssetName(Path.GetFileNameWithoutExtension(result.AssetPath));
                if (!string.IsNullOrEmpty(inferred)) _studioCharName.SetValueWithoutNotify(inferred);
            }

            ApplyDefaultRangesFromMainSheet(_studioActiveFrames.Length);
            RefreshStudioControllerUIState();
            UpdateStudioSummaryPill();
            ShowActionToast(result.Message);
        }

        private void OnStudioActiveControllerChanged(RuntimeAnimatorController ctrl)
        {
            if (_isLoadingControllerIntoStudio) return;

            if (ctrl == null)
            {
                _studioGeneratedController = null;
                RefreshStudioControllerUIState();
                UpdateStudioSummaryPill();
                return;
            }

            _studioGeneratedController = ctrl as AnimatorController;
            _studioCharName?.SetValueWithoutNotify(ctrl.name);

            var infos = KickstartAssetStudio.InspectAnimatorController(ctrl);
            var loadedStates = new List<string>(4);
            Sprite recoveredIdleSprite = null;
            Texture2D recoveredIdleTex = null;

            for (int i = 0; i < infos.Count; i++)
            {
                var info = infos[i];
                if (info.Exists)
                {
                    loadedStates.Add(info.StateName);
                    if (recoveredIdleSprite == null || info.StateName == "Idle")
                    {
                        if (info.FirstSprite != null) recoveredIdleSprite = info.FirstSprite;
                        if (info.SourceSheet != null) recoveredIdleTex = info.SourceSheet;
                    }
                }

                switch (info.StateName)
                {
                    case "Idle":
                        ApplyInspectedStateToRow(info, _studioIdleEnabled, _studioIdleSheet, _studioIdleStart, _studioIdleEnd, _studioIdleFps, _studioIdleSpeed);
                        break;
                    case "Run":
                        ApplyInspectedStateToRow(info, _studioRunEnabled, _studioRunSheet, _studioRunStart, _studioRunEnd, _studioRunFps, _studioRunSpeed);
                        break;
                    case "Attack":
                        ApplyInspectedStateToRow(info, _studioAttackEnabled, _studioAttackSheet, _studioAttackStart, _studioAttackEnd, _studioAttackFps, _studioAttackSpeed);
                        break;
                    case "Jump":
                        ApplyInspectedStateToRow(info, _studioJumpEnabled, _studioJumpSheet, _studioJumpStart, _studioJumpEnd, _studioJumpFps, _studioJumpSpeed);
                        break;
                }
            }

            if (recoveredIdleSprite != null) _studioIdleFirstSprite = recoveredIdleSprite;
            if (recoveredIdleTex != null)
            {
                _studioActiveFrames = KickstartAssetStudio.LoadOrderedSpritesFromObject(recoveredIdleTex, out _studioActiveAssetPath);
                _studioFieldActiveAsset?.SetValueWithoutNotify(recoveredIdleTex);
            }

            if (_studioAnimSummaryPill != null)
            {
                _studioAnimSummaryPill.text = loadedStates.Count > 0
                    ? $"Loaded: {ctrl.name} ({string.Join(" \u2022 ", loadedStates)})"
                    : $"Loaded: {ctrl.name} (Empty)";
            }

            RefreshStudioControllerUIState();
            ShowActionToast($"\u2713 Loaded '{ctrl.name}' for editing");
        }

        private static void ApplyInspectedStateToRow(
            KickstartAssetStudio.InspectedStateInfo info,
            Toggle toggle,
            ObjectField sheetField,
            IntegerField startF,
            IntegerField endF,
            IntegerField fpsF,
            FloatField speedF)
        {
            toggle?.SetValueWithoutNotify(info.Exists);
            sheetField?.SetValueWithoutNotify(info.Exists ? info.SourceSheet : null);
            startF?.SetValueWithoutNotify(info.StartFrame);
            endF?.SetValueWithoutNotify(info.EndFrame);
            fpsF?.SetValueWithoutNotify(info.Fps);
            speedF?.SetValueWithoutNotify(info.Speed);
        }

        private void ClearStudioActiveControllerAction()
        {
            _isLoadingControllerIntoStudio = true;
            _studioFieldGeneratedCtrl?.SetValueWithoutNotify(null);
            _isLoadingControllerIntoStudio = false;
            _studioGeneratedController = null;
            RefreshStudioControllerUIState();
            UpdateStudioSummaryPill();
            ShowActionToast("Cleared Active Controller \u2014 ready to build a new AnimatorController");
        }

        private RuntimeAnimatorController GetActiveStudioController()
        {
            RuntimeAnimatorController ctrl = _studioFieldGeneratedCtrl != null
                ? _studioFieldGeneratedCtrl.value as RuntimeAnimatorController
                : null;
            if (ctrl == null) ctrl = _studioGeneratedController;
            return ctrl;
        }

        public void RefreshStudioControllerUIState()
        {
            RuntimeAnimatorController activeCtrl = GetActiveStudioController();
            bool hasCtrl = activeCtrl != null;

            if (_studioBtnGenerateAnims != null)
            {
                _studioBtnGenerateAnims.text = hasCtrl ? "Update Controller & Clips" : "Build / Update Animator & Clips";
            }
            _studioBtnClearCtrl?.SetEnabled(hasCtrl);

            GameObject selGo = Selection.activeGameObject;
            bool hasSceneSel = selGo != null && !EditorUtility.IsPersistent(selGo);
            if (_studioBtnApplySelected != null)
            {
                _studioBtnApplySelected.text = hasSceneSel
                    ? $"Apply to '{selGo.name}'"
                    : "Apply to '<Selected>'";
                _studioBtnApplySelected.SetEnabled(hasSceneSel && (hasCtrl || GetStudioPrimarySprite() != null));
            }
            _studioBtnSavePrefab?.SetEnabled(hasCtrl || GetStudioPrimarySprite() != null);
        }

        private void GenerateStudioAnimationsAction()
        {
            Texture2D fallbackTex = _studioFieldActiveAsset != null ? _studioFieldActiveAsset.value as Texture2D : null;
            if (fallbackTex == null && _studioFieldActiveAsset != null && _studioFieldActiveAsset.value is Sprite sp)
            {
                string spPath = AssetDatabase.GetAssetPath(sp);
                if (!string.IsNullOrEmpty(spPath)) fallbackTex = AssetDatabase.LoadAssetAtPath<Texture2D>(spPath);
            }
            if (fallbackTex == null && !string.IsNullOrEmpty(_studioActiveAssetPath))
            {
                fallbackTex = AssetDatabase.LoadAssetAtPath<Texture2D>(_studioActiveAssetPath);
            }

            var specs = new[]
            {
                new KickstartAssetStudio.AnimationStateSpec
                {
                    StateName = "Idle",
                    Enabled = _studioIdleEnabled != null && _studioIdleEnabled.value,
                    SheetOverride = _studioIdleSheet != null ? _studioIdleSheet.value as Texture2D : null,
                    StartFrame = _studioIdleStart != null ? _studioIdleStart.value : 0,
                    EndFrame = _studioIdleEnd != null ? _studioIdleEnd.value : 0,
                    Fps = _studioIdleFps != null ? _studioIdleFps.value : 24,
                    Speed = Mathf.Clamp(_studioIdleSpeed != null ? _studioIdleSpeed.value : 1.0f, 0.25f, 4.0f),
                    Loop = true
                },
                new KickstartAssetStudio.AnimationStateSpec
                {
                    StateName = "Run",
                    Enabled = _studioRunEnabled != null && _studioRunEnabled.value,
                    SheetOverride = _studioRunSheet != null ? _studioRunSheet.value as Texture2D : null,
                    StartFrame = _studioRunStart != null ? _studioRunStart.value : 0,
                    EndFrame = _studioRunEnd != null ? _studioRunEnd.value : 0,
                    Fps = _studioRunFps != null ? _studioRunFps.value : 24,
                    Speed = Mathf.Clamp(_studioRunSpeed != null ? _studioRunSpeed.value : 1.2f, 0.25f, 4.0f),
                    Loop = true
                },
                new KickstartAssetStudio.AnimationStateSpec
                {
                    StateName = "Attack",
                    Enabled = _studioAttackEnabled != null && _studioAttackEnabled.value,
                    SheetOverride = _studioAttackSheet != null ? _studioAttackSheet.value as Texture2D : null,
                    StartFrame = _studioAttackStart != null ? _studioAttackStart.value : 0,
                    EndFrame = _studioAttackEnd != null ? _studioAttackEnd.value : 0,
                    Fps = _studioAttackFps != null ? _studioAttackFps.value : 24,
                    Speed = Mathf.Clamp(_studioAttackSpeed != null ? _studioAttackSpeed.value : 2.0f, 0.25f, 4.0f),
                    Loop = false
                },
                new KickstartAssetStudio.AnimationStateSpec
                {
                    StateName = "Jump",
                    Enabled = _studioJumpEnabled != null && _studioJumpEnabled.value,
                    SheetOverride = _studioJumpSheet != null ? _studioJumpSheet.value as Texture2D : null,
                    StartFrame = _studioJumpStart != null ? _studioJumpStart.value : 0,
                    EndFrame = _studioJumpEnd != null ? _studioJumpEnd.value : 0,
                    Fps = _studioJumpFps != null ? _studioJumpFps.value : 24,
                    Speed = Mathf.Clamp(_studioJumpSpeed != null ? _studioJumpSpeed.value : 1.0f, 0.25f, 4.0f),
                    Loop = false
                }
            };

            string charName = !string.IsNullOrWhiteSpace(_studioCharName?.value)
                ? _studioCharName.value.Trim()
                : (!string.IsNullOrEmpty(_studioActiveAssetPath)
                    ? KickstartAssetStudio.InferCharacterNameFromAssetName(Path.GetFileNameWithoutExtension(_studioActiveAssetPath))
                    : "CustomCharacter");

            AnimatorController existingTarget = GetActiveStudioController() as AnimatorController;
            var res = KickstartAssetStudio.BuildCharacterAnimatorAndClips(charName, fallbackTex, specs, existingTarget);
            if (!res.Success)
            {
                ShowActionToast($"! {res.Message}");
                return;
            }

            _studioGeneratedController = res.Controller;
            if (res.FirstIdleSprite != null) _studioIdleFirstSprite = res.FirstIdleSprite;

            _isLoadingControllerIntoStudio = true;
            _studioFieldGeneratedCtrl?.SetValueWithoutNotify(res.Controller);
            _isLoadingControllerIntoStudio = false;

            if (res.Controller != null)
            {
#if UNITY_6000_0_OR_NEWER
                var players = UnityEngine.Object.FindObjectsByType<KickstartPlayerController2D>(FindObjectsInactive.Exclude);
#else
                var players = UnityEngine.Object.FindObjectsOfType<KickstartPlayerController2D>();
#endif
                float effAttack = KickstartAssetStudio.ComputeEffectiveStateDuration(res.Controller, "Attack");
                for (int i = 0; i < players.Length; i++)
                {
                    var kpc = players[i];
                    if (kpc == null) continue;
                    var anim = kpc.GetComponent<Animator>();
                    if (anim != null && anim.runtimeAnimatorController == res.Controller)
                    {
                        Undo.RecordObject(kpc, "Sync Updated Animator Speed");
                        kpc.SetCustomAnimator(res.Controller, res.FirstIdleSprite, effAttack);
                        EditorUtility.SetDirty(kpc);
                    }
                }
            }

            if (_studioAnimSummaryPill != null && res.Controller != null)
            {
                var activeNames = new List<string>(4);
                foreach (var s in specs)
                {
                    if (s.Enabled) activeNames.Add(s.StateName);
                }
                _studioAnimSummaryPill.text = activeNames.Count > 0
                    ? $"Loaded: {res.Controller.name} ({string.Join(" \u2022 ", activeNames)})"
                    : $"Loaded: {res.Controller.name}";
            }

            RefreshStudioControllerUIState();
            if (res.Controller != null) EditorGUIUtility.PingObject(res.Controller);
            ShowActionToast(res.Message);
        }

        private Sprite GetStudioPrimarySprite()
        {
            if (_studioIdleFirstSprite != null) return _studioIdleFirstSprite;
            RuntimeAnimatorController activeCtrl = GetActiveStudioController();
            if (activeCtrl != null)
            {
                Sprite fromCtrl = KickstartAssetStudio.ExtractIdleSpriteFromController(activeCtrl);
                if (fromCtrl != null) return fromCtrl;
            }
            if (_studioIdleSheet != null && _studioIdleSheet.value is Texture2D idleTex)
            {
                Sprite[] idleFrames = KickstartAssetStudio.LoadOrderedSpritesFromObject(idleTex, out _);
                if (idleFrames.Length > 0) return idleFrames[0];
            }
            if (_studioActiveFrames != null && _studioActiveFrames.Length > 0 && _studioActiveFrames[0] != null)
            {
                return _studioActiveFrames[0];
            }
            if (_studioFieldActiveAsset != null && _studioFieldActiveAsset.value != null)
            {
                if (_studioFieldActiveAsset.value is Sprite sp) return sp;
                Sprite[] loaded = KickstartAssetStudio.LoadOrderedSpritesFromObject(_studioFieldActiveAsset.value, out string _);
                if (loaded.Length > 0) return loaded[0];
            }
            return null;
        }

        private void SaveStudioCharacterPrefabAction()
        {
            Sprite idleSprite = GetStudioPrimarySprite();
            RuntimeAnimatorController ctrl = GetActiveStudioController();
            if (idleSprite == null && ctrl == null)
            {
                ShowActionToast("! Import a Sprite or build an AnimatorController first");
                return;
            }

            string charName = !string.IsNullOrWhiteSpace(_studioCharName?.value)
                ? _studioCharName.value.Trim()
                : (idleSprite != null ? idleSprite.name : "CustomHero");

            GameObject prefab = KickstartAssetStudio.SaveCharacterPrefab(charName, idleSprite, ctrl, out string prefabPath);
            if (prefab == null)
            {
                ShowActionToast("! Failed to save Character Prefab");
                return;
            }

            EditorGUIUtility.PingObject(prefab);
            ShowActionToast($"\u2713 Saved Prefab at {prefabPath}");
        }

        private void ApplyStudioAssetToSelectedSceneObjectAction()
        {
            Sprite sprite = GetStudioPrimarySprite();
            if (sprite == null)
            {
                ShowActionToast("! Import or assign a Sprite in Card 1 first");
                return;
            }

            GameObject go = Selection.activeGameObject;
            if (go == null || EditorUtility.IsPersistent(go))
            {
                ShowActionToast("Select a GameObject in the Hierarchy first");
                return;
            }

            RuntimeAnimatorController ctrl = GetActiveStudioController();

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Apply Asset Studio Sprite to {go.name}");

            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(go);
            Undo.RecordObject(sr, "Assign Asset Studio Sprite");
            sr.sprite = sprite;
            EditorUtility.SetDirty(sr);

            if (ctrl != null)
            {
                Animator anim = go.GetComponent<Animator>();
                if (anim == null) anim = Undo.AddComponent<Animator>(go);
                Undo.RecordObject(anim, "Assign Asset Studio AnimatorController");
                anim.runtimeAnimatorController = ctrl;
                anim.enabled = true;
                EditorUtility.SetDirty(anim);
            }

            var kpc = go.GetComponent<KickstartPlayerController2D>();
            if (kpc != null)
            {
                Undo.RecordObject(kpc, "Enable Custom Hero Visuals");
                if (ctrl != null) kpc.SetCustomAnimator(ctrl, sprite);
                else kpc.SetCustomSprite(sprite);
                EditorUtility.SetDirty(kpc);
            }

            var enemy = go.GetComponent<KickstartPatrolEnemy2D>();
            if (enemy != null)
            {
                Undo.RecordObject(enemy, "Protect Custom Enemy Visuals");
                enemy.SetCustomSprite(sprite);
                EditorUtility.SetDirty(enemy);
            }

            KickstartEnvironmentBuilder.AutoFitSelectionCollider2D(new[] { go }, out _);
            Undo.CollapseUndoOperations(grp);

            SceneView.RepaintAll();
            ShowActionToast(ctrl != null
                ? $"\u2713 Applied '{sprite.name}' + '{ctrl.name}' & fitted collider on '{go.name}'"
                : $"\u2713 Applied '{sprite.name}' & fitted collider on '{go.name}'");
        }
    }
}
