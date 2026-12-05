using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class InteractiveCanvasWithoutEventSystemCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-UI-001";

        public string Id => CheckId;
        public string Title => "Interactive Canvas Without EventSystem";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope != ScanScope.ActiveScene) return results;

            if (HasActiveEventSystem(ctx)) return results;

            for (int i = 0; i < ctx.Canvases.Count; i++)
            {
                Canvas canvas = ctx.Canvases[i];
                if (canvas == null || !canvas.enabled || !canvas.gameObject.activeInHierarchy) continue;

                var selectables = canvas.GetComponentsInChildren<Selectable>(false);
                bool hasInteractiveSelectable = false;
                for (int s = 0; s < selectables.Length; s++)
                {
                    if (selectables[s] != null && selectables[s].enabled && selectables[s].interactable)
                    {
                        hasInteractiveSelectable = true;
                        break;
                    }
                }

                if (!hasInteractiveSelectable) continue;

                string key = ScanContext.GetStableObjectKey(canvas);
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Interactive Canvas Missing EventSystem",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Error,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"Canvas '{canvas.name}' has interactive UI controls, but the scene has no active EventSystem so clicks will not register.",
                    HowToFix = "How to fix: Click Create EventSystem to add an EventSystem with the matching Input Module to the scene.",
                    TargetObject = canvas.gameObject,
                    IgnoreKey = key,
                    PrimaryFixButtonText = "Create EventSystem",
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => "Create an EventSystem GameObject with the matching UI Input Module.",
                        f => CreateEventSystem())
                });
                break;
            }

            return results;
        }

        private static bool HasActiveEventSystem(ScanContext ctx)
        {
            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;
                var es = go.GetComponent<EventSystem>();
                if (es != null && es.enabled) return true;
            }
            return false;
        }

        private static bool CreateEventSystem()
        {
            if (Application.isPlaying) return false;
            var go = new GameObject("EventSystem");
            Undo.RegisterCreatedObjectUndo(go, "Create EventSystem");
            Undo.AddComponent<EventSystem>(go);

            Type inputSystemModule = InputHandlingMismatchCheck.ResolveInputSystemUIModuleType();
            if (InputHandlingMismatchCheck.IsNewInputSystemOnly() && inputSystemModule != null)
            {
                Undo.AddComponent(go, inputSystemModule);
            }
            else
            {
                Undo.AddComponent<StandaloneInputModule>(go);
            }
            EditorUtility.SetDirty(go);
            return true;
        }
    }

    public sealed class InputHandlingMismatchCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-UI-002";

        private static readonly Regex LegacyInputUsageRegex = new Regex(
            @"(?:UnityEngine\.Input\.|\bInput\.(?:GetKey|GetKeyDown|GetKeyUp|GetButton|GetButtonDown|GetButtonUp|GetAxis|GetAxisRaw|GetMouseButton|GetMouseButtonDown|GetMouseButtonUp|mousePosition|anyKey|anyKeyDown|touches|touchCount)\b)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> LegacyOnMouseMethodNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "OnMouseDown",
            "OnMouseUp",
            "OnMouseEnter",
            "OnMouseExit",
            "OnMouseOver",
            "OnMouseDrag",
            "OnMouseUpAsButton"
        };

        public string Id => CheckId;
        public string Title => "Input Handling Mismatch";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public static bool IsNewInputSystemOnly()
        {
            return GetActiveInputHandlerValue() == 1;
        }

        public static string GetActiveInputHandlingLabel()
        {
            switch (GetActiveInputHandlerValue())
            {
                case 0: return "Legacy";
                case 1: return "New Input System";
                case 2: return "Both";
                default: return "Unknown";
            }
        }

        private static int GetActiveInputHandlerValue()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                using (var so = new SerializedObject(assets[0]))
                {
                    SerializedProperty prop = so.FindProperty("activeInputHandler");
                    if (prop != null)
                    {
                        return prop.intValue;
                    }
                }
            }

#if ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
            return 2;
#elif ENABLE_INPUT_SYSTEM
            return 1;
#else
            return 0;
#endif
        }

        public static Type ResolveInputSystemUIModuleType()
        {
            return Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        }

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            if (!IsNewInputSystemOnly()) return results;

            Type inputSystemModuleType = ResolveInputSystemUIModuleType();

            if (ctx.Scope == ScanScope.ActiveScene)
            {
                for (int i = 0; i < ctx.GameObjects.Count; i++)
                {
                    GameObject go = ctx.GameObjects[i];
                    if (go == null || !go.activeInHierarchy) continue;

                    var standalone = go.GetComponent<StandaloneInputModule>();
                    if (standalone == null || !standalone.enabled) continue;

                    string key = ScanContext.GetStableObjectKey(standalone);
                    IFix fix = inputSystemModuleType != null
                        ? new DelegateFix(
                            FixSafety.Review,
                            f => $"Replace StandaloneInputModule on '{go.name}' with InputSystemUIInputModule.",
                            f =>
                            {
                                if (standalone == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                                Undo.IncrementCurrentGroup();
                                int grp = Undo.GetCurrentGroup();
                                Undo.SetCurrentGroupName("Swap to InputSystemUIInputModule");
                                Undo.DestroyObjectImmediate(standalone);
                                if (go.GetComponent(inputSystemModuleType) == null)
                                {
                                    Undo.AddComponent(go, inputSystemModuleType);
                                }
                                Undo.CollapseUndoOperations(grp);
                                EditorUtility.SetDirty(go);
                                return true;
                            })
                        : null;

                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Legacy StandaloneInputModule Under New Input System",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Error,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"'{go.name}' uses legacy StandaloneInputModule while Active Input Handling is set to Input System Package (New) only.",
                        HowToFix = "How to fix: Replace StandaloneInputModule with InputSystemUIInputModule so UI clicks and navigation work under the New Input System.",
                        TargetObject = go,
                        IgnoreKey = key,
                        Fix = fix
                    });
                }
            }

            var scripts = ctx.GetUserMonoScripts();
            var sources = new List<(string path, string text, UnityEngine.Object target)>(scripts.Count);
            var scriptByType = new Dictionary<Type, (string path, string text, UnityEngine.Object target)>();
            for (int i = 0; i < scripts.Count; i++)
            {
                MonoScript ms = scripts[i];
                if (ms == null) continue;
                string path = AssetDatabase.GetAssetPath(ms);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                sources.Add((path, ms.text, ms));

                Type scriptType = ms.GetClass();
                if (scriptType != null && !scriptByType.ContainsKey(scriptType) && IsUserMonoBehaviourType(scriptType, path))
                {
                    scriptByType.Add(scriptType, (path, ms.text, ms));
                }
            }

            var mouseTypes = new List<(Type type, string path, string text, UnityEngine.Object target)>();
            var derivedTypes = TypeCache.GetTypesDerivedFrom<MonoBehaviour>();
            for (int i = 0; i < derivedTypes.Count; i++)
            {
                Type t = derivedTypes[i];
                if (t == null || t.IsAbstract || t.IsGenericTypeDefinition) continue;
                if (scriptByType.TryGetValue(t, out var info))
                {
                    mouseTypes.Add((t, info.path, info.text, info.target));
                }
            }

            Finding groupedFinding = EvaluateScriptSourcesAndTypes(sources, mouseTypes);
            if (groupedFinding != null)
            {
                results.Add(groupedFinding);
            }

            return results;
        }

        private static bool IsUserMonoBehaviourType(Type type, string assetPath)
        {
            if (type == null || !typeof(MonoBehaviour).IsAssignableFrom(type)) return false;
            string normPath = (assetPath ?? string.Empty).Replace('\\', '/');
            if (normPath.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normPath.IndexOf("/Tests/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            string asmName = type.Assembly != null ? (type.Assembly.GetName().Name ?? string.Empty) : string.Empty;
            return !asmName.StartsWith("Unity", StringComparison.OrdinalIgnoreCase) &&
                   !asmName.StartsWith("LonesomeCipher.Kickstart2D", StringComparison.OrdinalIgnoreCase) &&
                   asmName.IndexOf("Editor", StringComparison.OrdinalIgnoreCase) < 0 &&
                   asmName.IndexOf("Tests", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static Finding EvaluateScriptSources(IReadOnlyList<(string path, string text, UnityEngine.Object target)> sources)
        {
            return EvaluateScriptSourcesAndTypes(sources, null);
        }

        public static Finding EvaluateScriptSourcesAndTypes(
            IReadOnlyList<(string path, string text, UnityEngine.Object target)> sources,
            IReadOnlyList<(Type type, string path, string text, UnityEngine.Object target)> mouseTypes)
        {
            var allLocations = new List<ScriptLocation>();
            var uniqueScripts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int legacyInputCount = 0;
            int onMouseCount = 0;

            if (sources != null)
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    string path = sources[i].path;
                    string text = sources[i].text;
                    if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(text)) continue;

                    List<(int lineNumber, string matchText)> matches = FindLegacyInputLines(text);
                    if (matches.Count == 0) continue;

                    uniqueScripts.Add(path);
                    string fileName = Path.GetFileName(path);
                    for (int m = 0; m < matches.Count; m++)
                    {
                        legacyInputCount++;
                        allLocations.Add(new ScriptLocation
                        {
                            AssetPath = path,
                            LineNumber = matches[m].lineNumber,
                            DisplayText = $"{fileName} (Line {matches[m].lineNumber}) \u2022 {matches[m].matchText}",
                            TargetObject = sources[i].target
                        });
                    }
                }
            }

            if (mouseTypes != null)
            {
                var seenMouseMethodKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < mouseTypes.Count; i++)
                {
                    Type type = mouseTypes[i].type;
                    string path = mouseTypes[i].path;
                    string text = mouseTypes[i].text;
                    if (type == null || string.IsNullOrEmpty(path)) continue;

                    MethodInfo[] methods = type.GetMethods(
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    string fileName = Path.GetFileName(path);

                    for (int m = 0; m < methods.Length; m++)
                    {
                        MethodInfo method = methods[m];
                        if (method == null || !LegacyOnMouseMethodNames.Contains(method.Name)) continue;

                        string dedupe = $"{path}::{method.Name}";
                        if (!seenMouseMethodKeys.Add(dedupe)) continue;

                        int line = FindMethodLine(text, method.Name);
                        uniqueScripts.Add(path);
                        onMouseCount++;
                        allLocations.Add(new ScriptLocation
                        {
                            AssetPath = path,
                            LineNumber = line,
                            DisplayText = $"{fileName} (Line {line}) \u2022 {method.Name}()",
                            TargetObject = mouseTypes[i].target
                        });
                    }
                }
            }

            if (allLocations.Count == 0) return null;

            int totalCalls = allLocations.Count;
            int scriptCount = uniqueScripts.Count;

            var previewParts = new List<string>(3);
            var previewScripts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allLocations.Count && previewParts.Count < 3; i++)
            {
                ScriptLocation loc = allLocations[i];
                if (!previewScripts.Add(loc.AssetPath) && allLocations.Count > 3) continue;
                previewParts.Add($"{Path.GetFileName(loc.AssetPath)} (Line {loc.LineNumber})");
            }

            int remainingCount = Mathf.Max(0, scriptCount - previewParts.Count);
            string suffix = remainingCount > 0 ? $" (+{remainingCount} more)" : string.Empty;
            ScriptLocation first = allLocations[0];
            const string groupedKey = "Project::GroupedLegacyInput";

            string titlePrefix = onMouseCount > 0
                ? "Legacy Input & OnMouse* Blocked by Project Settings"
                : "Legacy Input Blocked by Project Settings";

            string howToFix = onMouseCount > 0
                ? "How to fix: Click \"Enable 'Both' Input Modes\" to unblock legacy Input.* and OnMouse* callbacks immediately, or migrate to UnityEngine.InputSystem."
                : "How to fix: Click \"Enable 'Both' Input Modes\" to unblock legacy Input immediately, or migrate these calls to UnityEngine.InputSystem.";

            return new Finding
            {
                Id = $"{CheckId}::{groupedKey}",
                CheckId = CheckId,
                Title = $"{titlePrefix} ({totalCalls} call{(totalCalls == 1 ? "" : "s")} in {scriptCount} script{(scriptCount == 1 ? "" : "s")})",
                Category = ScanContext.CategoryCodeAndAssets,
                Severity = Severity.Error,
                Confidence = Confidence.Deterministic,
                Evidence = $"{string.Join(", ", previewParts)}{suffix}.",
                HowToFix = howToFix,
                TargetObject = first.TargetObject,
                AssetPath = first.AssetPath,
                LineNumber = first.LineNumber,
                IgnoreKey = groupedKey,
                ActionLabel = "Locate Script",
                PrimaryFixButtonText = "Enable 'Both' Input Modes",
                SecondaryActionLabel = "Open Player Settings",
                SecondaryAction = () => SettingsService.OpenProjectSettings("Project/Player"),
                RelatedLocations = allLocations,
                Fix = new DelegateFix(
                    FixSafety.Review,
                    f => "Set ProjectSettings Active Input Handling to 'Both' so legacy Input.* scripts and the New Input System work together.",
                    f => EnableBothInputModesWithPrompt(confirmWithDialog: true))
            };
        }

        private static int FindMethodLine(string scriptText, string methodName)
        {
            if (string.IsNullOrEmpty(scriptText) || string.IsNullOrEmpty(methodName)) return 1;
            string[] lines = scriptText.Split('\n');
            string needle = methodName + "(";
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(needle, StringComparison.Ordinal) >= 0)
                {
                    return i + 1;
                }
            }
            return 1;
        }

        public static bool EnableBothInputModesWithPrompt(bool confirmWithDialog)
        {
            if (Application.isPlaying) return false;

            if (confirmWithDialog && !Application.isBatchMode)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "Enable 'Both' Input Modes?",
                    "Switch Unity's Active Input Handling to 'Both'? This allows legacy Input.* scripts and the New Input System to work together immediately without modifying your C# files. (Unity may prompt to restart.)",
                    "Enable 'Both'",
                    "Cancel");
                if (!confirmed) return false;
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return false;

            using (var so = new SerializedObject(assets[0]))
            {
                SerializedProperty prop = so.FindProperty("activeInputHandler");
                if (prop == null) return false;
                prop.intValue = 2; // Both
                so.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(assets[0]);
            AssetDatabase.SaveAssets();
            return true;
        }

        public static List<(int lineNumber, string matchText)> FindLegacyInputLines(string text)
        {
            var matches = new List<(int lineNumber, string matchText)>();
            if (string.IsNullOrEmpty(text)) return matches;

            string[] lines = text.Split('\n');
            bool inBlockComment = false;
            // Track preprocessor guards for ENABLE_LEGACY_INPUT_MANAGER (state: 0 = neutral, 1 = inside active guard, -1 = negated guard)
            var guardStack = new Stack<int>();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();

                if (inBlockComment)
                {
                    int endIdx = trimmed.IndexOf("*/", StringComparison.Ordinal);
                    if (endIdx >= 0)
                    {
                        inBlockComment = false;
                        trimmed = trimmed.Substring(endIdx + 2).TrimStart();
                    }
                    else
                    {
                        continue;
                    }
                }

                if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;
                if (trimmed.StartsWith("/*", StringComparison.Ordinal))
                {
                    if (trimmed.IndexOf("*/", 2, StringComparison.Ordinal) < 0)
                    {
                        inBlockComment = true;
                    }
                    continue;
                }

                if (trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    UpdateLegacyInputGuardStack(trimmed, guardStack);
                    continue;
                }

                if (IsGuardedForLegacyInput(guardStack))
                {
                    continue;
                }

                int lineComment = trimmed.IndexOf("//", StringComparison.Ordinal);
                string codePart = lineComment >= 0 ? trimmed.Substring(0, lineComment) : trimmed;

                Match m = LegacyInputUsageRegex.Match(codePart);
                if (m.Success)
                {
                    matches.Add((i + 1, m.Value));
                }
            }

            return matches;
        }

        private static void UpdateLegacyInputGuardStack(string directive, Stack<int> guardStack)
        {
            if (directive.StartsWith("#if", StringComparison.Ordinal))
            {
                bool hasPositive = directive.IndexOf("ENABLE_LEGACY_INPUT_MANAGER", StringComparison.Ordinal) >= 0 &&
                                   directive.IndexOf("!ENABLE_LEGACY_INPUT_MANAGER", StringComparison.Ordinal) < 0;
                guardStack.Push(hasPositive ? 1 : 0);
            }
            else if (directive.StartsWith("#elif", StringComparison.Ordinal))
            {
                if (guardStack.Count > 0) guardStack.Pop();
                bool hasPositive = directive.IndexOf("ENABLE_LEGACY_INPUT_MANAGER", StringComparison.Ordinal) >= 0 &&
                                   directive.IndexOf("!ENABLE_LEGACY_INPUT_MANAGER", StringComparison.Ordinal) < 0;
                guardStack.Push(hasPositive ? 1 : 0);
            }
            else if (directive.StartsWith("#else", StringComparison.Ordinal))
            {
                if (guardStack.Count > 0)
                {
                    int prev = guardStack.Pop();
                    guardStack.Push(prev == 1 ? -1 : 0);
                }
            }
            else if (directive.StartsWith("#endif", StringComparison.Ordinal))
            {
                if (guardStack.Count > 0) guardStack.Pop();
            }
        }

        private static bool IsGuardedForLegacyInput(Stack<int> guardStack)
        {
            foreach (int state in guardStack)
            {
                if (state == 1) return true;
            }
            return false;
        }
    }

    public sealed class AnimatorSetupCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-ANIM-001";

        public string Id => CheckId;
        public string Title => "Animator Controller & Parameter Integrity";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            var checkedControllers = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < ctx.Animators.Count; i++)
            {
                Animator anim = ctx.Animators[i];
                if (anim == null || !anim.enabled) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !anim.gameObject.activeInHierarchy) continue;

                if (anim.runtimeAnimatorController == null)
                {
                    string key = ScanContext.GetStableObjectKey(anim);
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}::NullController",
                        CheckId = CheckId,
                        Title = "Enabled Animator With Null Controller",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Warning,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"Enabled Animator on '{anim.name}' has no RuntimeAnimatorController assigned.",
                        HowToFix = $"How to fix: Assign an AnimatorController asset to '{anim.name}' or disable the empty Animator component.",
                        TargetObject = anim.gameObject,
                        IgnoreKey = $"{key}::NullController",
                        Fix = new DelegateFix(
                            FixSafety.Review,
                            f => $"Disable Animator component on '{anim.name}'.",
                            f =>
                            {
                                if (anim == null || !ScanContext.IsTargetEditable(anim.gameObject, out _)) return false;
                                Undo.RecordObject(anim, "Disable Empty Animator");
                                anim.enabled = false;
                                EditorUtility.SetDirty(anim);
                                return true;
                            })
                    });
                    continue;
                }

                AnimatorController controller = UnwrapAnimatorController(anim.runtimeAnimatorController);
                if (controller == null) continue;

                string ctrlKey = ScanContext.GetStableObjectKey(controller);
                if (!checkedControllers.Add(ctrlKey)) continue;

                InspectControllerParameters(controller, ctrlKey, results);
            }

            return results;
        }

        private static AnimatorController UnwrapAnimatorController(RuntimeAnimatorController runtimeCtrl)
        {
            if (runtimeCtrl is AnimatorController direct) return direct;
            if (runtimeCtrl is AnimatorOverrideController over) return over.runtimeAnimatorController as AnimatorController;
            return null;
        }

        private static void InspectControllerParameters(
            AnimatorController controller,
            string ctrlKey,
            List<Finding> results)
        {
            var definedParams = new HashSet<string>(StringComparer.Ordinal);
            AnimatorControllerParameter[] parameters = controller.parameters;
            for (int p = 0; p < parameters.Length; p++)
            {
                definedParams.Add(parameters[p].name);
            }

            var reportedMissing = new HashSet<string>(StringComparer.Ordinal);
            AnimatorControllerLayer[] layers = controller.layers;
            for (int l = 0; l < layers.Length; l++)
            {
                if (layers[l].stateMachine == null) continue;
                InspectStateMachine(controller, ctrlKey, layers[l].stateMachine, definedParams, reportedMissing, results);
            }
        }

        private static void InspectStateMachine(
            AnimatorController controller,
            string ctrlKey,
            AnimatorStateMachine sm,
            HashSet<string> definedParams,
            HashSet<string> reportedMissing,
            List<Finding> results)
        {
            CheckTransitions(controller, ctrlKey, sm.name, sm.anyStateTransitions, definedParams, reportedMissing, results);
            CheckTransitions(controller, ctrlKey, sm.name, sm.entryTransitions, definedParams, reportedMissing, results);

            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                AnimatorState state = states[i].state;
                if (state == null) continue;
                CheckTransitions(controller, ctrlKey, state.name, state.transitions, definedParams, reportedMissing, results);
            }

            ChildAnimatorStateMachine[] subMachines = sm.stateMachines;
            for (int i = 0; i < subMachines.Length; i++)
            {
                if (subMachines[i].stateMachine != null)
                {
                    InspectStateMachine(controller, ctrlKey, subMachines[i].stateMachine, definedParams, reportedMissing, results);
                }
            }
        }

        private static void CheckTransitions(
            AnimatorController controller,
            string ctrlKey,
            string ownerName,
            AnimatorTransitionBase[] transitions,
            HashSet<string> definedParams,
            HashSet<string> reportedMissing,
            List<Finding> results)
        {
            if (transitions == null) return;
            for (int t = 0; t < transitions.Length; t++)
            {
                AnimatorTransitionBase tr = transitions[t];
                if (tr == null) continue;
                AnimatorCondition[] conditions = tr.conditions;
                if (conditions == null) continue;

                for (int c = 0; c < conditions.Length; c++)
                {
                    string param = conditions[c].parameter;
                    if (string.IsNullOrEmpty(param) || definedParams.Contains(param)) continue;
                    if (!reportedMissing.Add(param)) continue;

                    string key = $"{ctrlKey}::MissingParam::{param}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = $"Missing Animator Parameter '{param}'",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Warning,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"AnimatorController '{controller.name}' has a transition from '{ownerName}' referencing missing parameter '{param}'.",
                        HowToFix = $"How to fix: Open the Animator Controller's Parameters tab and add '{param}' (or update the transition condition).",
                        TargetObject = controller,
                        AssetPath = AssetDatabase.GetAssetPath(controller),
                        IgnoreKey = key,
                        Fix = null
                    });
                }
            }
        }
    }

    public sealed class Animator2DBlendDurationCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-ANIM-002";

        public string Id => CheckId;
        public string Title => "2D Animator Transitions Use 3D Blend Lag";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            var checkedControllers = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ctx.Animators.Count; i++)
            {
                Animator anim = ctx.Animators[i];
                if (anim == null || !anim.enabled) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !anim.gameObject.activeInHierarchy) continue;

                AnimatorController controller = anim.runtimeAnimatorController as AnimatorController;
                if (controller == null && anim.runtimeAnimatorController is AnimatorOverrideController over)
                {
                    controller = over.runtimeAnimatorController as AnimatorController;
                }
                if (controller == null) continue;

                string ctrlKey = ScanContext.GetStableObjectKey(controller);
                if (!checkedControllers.Add(ctrlKey)) continue;

                if (!Is2DSpriteAnimatorController(controller)) continue;

                var lagTransitions = new List<AnimatorStateTransition>();
                float maxDuration = 0f;
                CollectNonZeroBlendTransitions(controller, lagTransitions, ref maxDuration);
                if (lagTransitions.Count == 0) continue;

                string key = $"{ctrlKey}::BlendLag";
                AnimatorController capturedController = controller;
                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "2D Sprite Animator Using Blend Duration > 0",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"AnimatorController '{controller.name}' has {lagTransitions.Count} 2D sprite transition(s) with non-zero blend duration (up to {maxDuration:0.##}s), causing transition lag.",
                    HowToFix = "How to fix: Set Transition Duration to 0 on 2D sprite transitions so frames switch crisply without blend lag.",
                    TargetObject = controller,
                    AssetPath = AssetDatabase.GetAssetPath(controller),
                    IgnoreKey = key,
                    PrimaryFixButtonText = "Zero 2D Blend Durations",
                    Fix = new DelegateFix(
                        FixSafety.Review,
                        f => $"Set duration = 0f on {lagTransitions.Count} transition(s) in '{capturedController.name}'.",
                        f => ZeroBlendDurations(capturedController))
                });
            }

            return results;
        }

        public static bool Is2DSpriteAnimatorController(AnimatorController controller)
        {
            if (controller == null) return false;
            AnimatorControllerLayer[] layers = controller.layers;
            if (layers == null) return false;

            for (int l = 0; l < layers.Length; l++)
            {
                if (layers[l].stateMachine != null && StateMachineUsesSpriteMotion(layers[l].stateMachine))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool StateMachineUsesSpriteMotion(AnimatorStateMachine sm)
        {
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                AnimatorState st = states[i].state;
                if (st != null && MotionHasSpriteCurve(st.motion)) return true;
            }

            ChildAnimatorStateMachine[] subMachines = sm.stateMachines;
            for (int i = 0; i < subMachines.Length; i++)
            {
                if (subMachines[i].stateMachine != null && StateMachineUsesSpriteMotion(subMachines[i].stateMachine))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool MotionHasSpriteCurve(Motion motion)
        {
            if (motion == null) return false;
            if (motion is AnimationClip clip)
            {
                var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                for (int i = 0; i < bindings.Length; i++)
                {
                    if (bindings[i].type == typeof(SpriteRenderer) &&
                        string.Equals(bindings[i].propertyName, "m_Sprite", StringComparison.Ordinal))
                    {
                        var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[i]);
                        if (keys != null && keys.Length > 0) return true;
                    }
                }
                return false;
            }

            if (motion is BlendTree tree)
            {
                var children = tree.children;
                for (int i = 0; i < children.Length; i++)
                {
                    if (MotionHasSpriteCurve(children[i].motion)) return true;
                }
            }
            return false;
        }

        private static void CollectNonZeroBlendTransitions(
            AnimatorController controller,
            List<AnimatorStateTransition> dest,
            ref float maxDuration)
        {
            AnimatorControllerLayer[] layers = controller.layers;
            if (layers == null) return;

            for (int l = 0; l < layers.Length; l++)
            {
                if (layers[l].stateMachine != null)
                {
                    CollectInStateMachine(layers[l].stateMachine, dest, ref maxDuration);
                }
            }
        }

        private static void CollectInStateMachine(
            AnimatorStateMachine sm,
            List<AnimatorStateTransition> dest,
            ref float maxDuration)
        {
            AnimatorStateTransition[] anyTransitions = sm.anyStateTransitions;
            if (anyTransitions != null)
            {
                for (int i = 0; i < anyTransitions.Length; i++)
                {
                    AnimatorStateTransition tr = anyTransitions[i];
                    if (tr != null && tr.duration > 0.001f)
                    {
                        dest.Add(tr);
                        if (tr.duration > maxDuration) maxDuration = tr.duration;
                    }
                }
            }

            ChildAnimatorState[] states = sm.states;
            for (int s = 0; s < states.Length; s++)
            {
                AnimatorState st = states[s].state;
                if (st == null || st.transitions == null) continue;
                for (int t = 0; t < st.transitions.Length; t++)
                {
                    AnimatorStateTransition tr = st.transitions[t];
                    if (tr != null && tr.duration > 0.001f)
                    {
                        dest.Add(tr);
                        if (tr.duration > maxDuration) maxDuration = tr.duration;
                    }
                }
            }

            ChildAnimatorStateMachine[] subMachines = sm.stateMachines;
            for (int i = 0; i < subMachines.Length; i++)
            {
                if (subMachines[i].stateMachine != null)
                {
                    CollectInStateMachine(subMachines[i].stateMachine, dest, ref maxDuration);
                }
            }
        }

        private static bool ZeroBlendDurations(AnimatorController controller)
        {
            if (controller == null || !ScanContext.IsTargetEditable(controller, out _)) return false;

            var transitions = new List<AnimatorStateTransition>();
            float unused = 0f;
            CollectNonZeroBlendTransitions(controller, transitions, ref unused);
            if (transitions.Count == 0) return false;

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Zero 2D Animator Blend Durations");

            for (int i = 0; i < transitions.Count; i++)
            {
                AnimatorStateTransition tr = transitions[i];
                if (tr == null) continue;
                Undo.RecordObject(tr, "Zero 2D Animator Blend Duration");
                tr.duration = 0f;
                EditorUtility.SetDirty(tr);
            }

            Undo.RecordObject(controller, "Zero 2D Animator Blend Durations");
            EditorUtility.SetDirty(controller);
            Undo.CollapseUndoOperations(grp);
            return true;
        }
    }

    public sealed class SpriteAssetSettingsCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-ASSET-001";

        public string Id => CheckId;
        public string Title => "2D Sprite Mipmaps & Mixed PPU";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            var checkedTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ppuGroups = new SortedDictionary<float, string>();

            for (int i = 0; i < ctx.SpriteRenderers.Count; i++)
            {
                SpriteRenderer sr = ctx.SpriteRenderers[i];
                if (sr == null || !sr.enabled || sr.sprite == null) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !sr.gameObject.activeInHierarchy) continue;

                Sprite sprite = sr.sprite;
                Texture2D tex = sprite.texture;
                if (tex == null) continue;

                string texPath = AssetDatabase.GetAssetPath(tex);
                if (string.IsNullOrEmpty(texPath) || !texPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                float roundedPpu = Mathf.Round(sprite.pixelsPerUnit * 100f) / 100f;
                if (!ppuGroups.ContainsKey(roundedPpu))
                {
                    ppuGroups.Add(roundedPpu, sprite.name);
                }

                if (!checkedTextures.Add(texPath)) continue;

                if (AssetImporter.GetAtPath(texPath) is TextureImporter importer && importer.mipmapEnabled)
                {
                    string key = $"Mipmaps::{AssetDatabase.AssetPathToGUID(texPath)}";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Mipmaps Enabled on 2D Sprite Texture",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Warning,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"Sprite texture '{Path.GetFileName(texPath)}' has Generate Mip Maps enabled, which wastes memory and blurs zoomed 2D sprites.",
                        HowToFix = $"How to fix: Uncheck Generate Mip Maps in '{Path.GetFileName(texPath)}' Texture Import Settings (or click Disable Mipmaps).",
                        TargetObject = tex,
                        AssetPath = texPath,
                        IgnoreKey = key,
                        PrimaryFixButtonText = "Disable Mipmaps",
                        Fix = new DelegateFix(
                            FixSafety.Review,
                            f => $"Disable mipmapEnabled on '{Path.GetFileName(texPath)}' (keeps FilterMode unchanged).",
                            f =>
                            {
                                if (Application.isPlaying) return false;
                                if (!AssetDatabase.IsOpenForEdit(texPath)) return false;
                                if (!(AssetImporter.GetAtPath(texPath) is TextureImporter ti)) return false;
                                ti.mipmapEnabled = false;
                                ti.SaveAndReimport();
                                return true;
                            })
                    });
                }
            }

            if (ppuGroups.Count >= 2)
            {
                var summary = new List<string>(ppuGroups.Count);
                foreach (var kvp in ppuGroups)
                {
                    summary.Add($"{kvp.Key:0.##} ({kvp.Value})");
                }

                string scopeKey = ctx.Scope == ScanScope.OpenPrefab && ctx.OpenPrefabStage != null
                    ? ctx.OpenPrefabStage.assetPath
                    : "ActiveScene";
                string key = $"MixedPPU::{scopeKey}";

                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = "Mixed Pixels-Per-Unit Across Sprites",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"Scene sprites in Assets/ mix {ppuGroups.Count} different Pixels Per Unit settings: {string.Join(", ", summary)}.",
                    HowToFix = "How to fix: Standardize Pixels Per Unit across your 2D sprites (e.g. 100, 32, or 16 PPU) so physics forces and tile sizes scale consistently.",
                    TargetObject = null,
                    IgnoreKey = key,
                    Fix = null
                });
            }

            return results;
        }
    }

    public sealed class BrokenPlayerInputOrDisabledControllerCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-UI-003";

        private static readonly string[] ControllerNameTokens =
        {
            "Player",
            "Movement",
            "Controller",
            "Motor"
        };

        public string Id => CheckId;
        public string Title => "Broken Player Input / Disabled Controller";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.Project) return results;

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null) continue;
                if (ctx.Scope == ScanScope.ActiveScene && !go.activeInHierarchy) continue;
                if (!go.CompareTag("Player")) continue;

                MonoBehaviour[] behaviours = go.GetComponents<MonoBehaviour>();
                for (int b = 0; b < behaviours.Length; b++)
                {
                    MonoBehaviour beh = behaviours[b];
                    if (beh == null) continue;

                    Type t = beh.GetType();
                    if (string.Equals(t.FullName, "UnityEngine.InputSystem.PlayerInput", StringComparison.Ordinal))
                    {
                        PropertyInfo actionsProp = t.GetProperty("actions", BindingFlags.Instance | BindingFlags.Public);
                        if (actionsProp != null)
                        {
                            object actionsVal = actionsProp.GetValue(beh, null);
                            bool isNull = actionsVal == null || (actionsVal is UnityEngine.Object uo && uo == null);
                            if (isNull)
                            {
                                string piKey = $"{ScanContext.GetStableObjectKey(beh)}::MissingActions";
                                results.Add(new Finding
                                {
                                    Id = $"{CheckId}::{piKey}",
                                    CheckId = CheckId,
                                    Title = "PlayerInput Missing Actions Asset",
                                    Category = ScanContext.CategoryCodeAndAssets,
                                    Severity = Severity.Error,
                                    Confidence = Confidence.Deterministic,
                                    Evidence = $"'PlayerInput' on '{go.name}' has actions = null, so movement inputs will not register.",
                                    HowToFix = "How to fix: Assign an InputActionAsset to the PlayerInput component so movement inputs register.",
                                    TargetObject = go,
                                    IgnoreKey = piKey,
                                    Fix = null
                                });
                            }
                        }
                        continue;
                    }

                    if (beh.enabled) continue;
                    if (IsEngineOrPackageFrameworkType(t)) continue;
                    if (!ContainsControllerNameToken(t.Name)) continue;

                    MonoBehaviour capturedBeh = beh;
                    string typeName = t.Name;
                    string key = $"{ScanContext.GetStableObjectKey(beh)}::DisabledController";
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = $"Player Controller Script Disabled: '{typeName}'",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Error,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"'{typeName}' on '{go.name}' is disabled (enabled = false), preventing player controls from running.",
                        HowToFix = $"How to fix: Re-enable '{typeName}' on '{go.name}' or click Enable Script.",
                        TargetObject = go,
                        IgnoreKey = key,
                        PrimaryFixButtonText = "Enable Script",
                        Fix = new DelegateFix(
                            FixSafety.Review,
                            f => $"Enable '{typeName}' on '{go.name}'.",
                            f =>
                            {
                                if (capturedBeh == null || !ScanContext.IsTargetEditable(go, out _)) return false;
                                Undo.RecordObject(capturedBeh, $"Enable {typeName}");
                                capturedBeh.enabled = true;
                                EditorUtility.SetDirty(capturedBeh);
                                if (PrefabUtility.IsPartOfPrefabInstance(capturedBeh))
                                {
                                    PrefabUtility.RecordPrefabInstancePropertyModifications(capturedBeh);
                                }
                                return true;
                            })
                    });
                }
            }

            return results;
        }

        private static bool ContainsControllerNameToken(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return false;
            for (int i = 0; i < ControllerNameTokens.Length; i++)
            {
                if (typeName.IndexOf(ControllerNameTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsEngineOrPackageFrameworkType(Type t)
        {
            if (t == null) return true;
            string ns = t.Namespace ?? string.Empty;
            if (ns.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                ns.StartsWith("UnityEditor", StringComparison.Ordinal) ||
                ns.StartsWith("Unity.", StringComparison.Ordinal) ||
                ns.StartsWith("TMPro", StringComparison.Ordinal))
            {
                return true;
            }

            string asmName = t.Assembly != null ? (t.Assembly.GetName().Name ?? string.Empty) : string.Empty;
            return asmName.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                   asmName.StartsWith("UnityEditor", StringComparison.Ordinal) ||
                   asmName.StartsWith("Unity.", StringComparison.Ordinal) ||
                   asmName.StartsWith("TMPro", StringComparison.Ordinal);
        }
    }
}
