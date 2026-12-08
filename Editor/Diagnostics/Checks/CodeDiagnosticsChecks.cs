using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LonesomeCipher.Kickstart2D.Editor
{
    [InitializeOnLoad]
    public static class CompilerMessageCollector
    {
        private const string SessionKey = "Kickstart2D.Doctor.CompilerMessages.v1";

        [Serializable]
        private sealed class StoredMessageList
        {
            public List<CompilerMessageRecord> Items = new List<CompilerMessageRecord>();
        }

        private static readonly Regex ObsoleteTokenRegex = new Regex(
            @"\b(velocity|drag|angularDrag|isKinematic|usedByComposite|FindObjectOfType)\b",
            RegexOptions.Compiled);

        static CompilerMessageCollector()
        {
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompilationFinished;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompilationFinished;
        }

        private static void OnAssemblyCompilationFinished(string assemblyPath, CompilerMessage[] messages)
        {
            string normalizedAssembly = NormalizeAssemblyKey(assemblyPath);
            if (IsPackageAssemblyPath(normalizedAssembly)) return;

            var stored = LoadStored();
            stored.Items.RemoveAll(m => string.Equals(m.AssemblyPath, normalizedAssembly, StringComparison.Ordinal));

            if (messages != null)
            {
                for (int i = 0; i < messages.Length; i++)
                {
                    CompilerMessage msg = messages[i];
                    if (msg.type != CompilerMessageType.Warning) continue;

                    string relFile = ToProjectRelativeAssetPath(msg.file);
                    if (string.IsNullOrEmpty(relFile)) continue; // Skips Packages/ and non-Assets files

                    if (!ObsoleteTokenRegex.IsMatch(msg.message ?? string.Empty)) continue;

                    stored.Items.Add(new CompilerMessageRecord
                    {
                        AssemblyPath = normalizedAssembly,
                        File = relFile,
                        Line = Mathf.Max(1, msg.line),
                        Message = msg.message ?? string.Empty,
                        IsWarning = true
                    });
                }
            }

            SaveStored(stored);
        }

        public static IReadOnlyList<CompilerMessageRecord> GetMessages()
        {
            return LoadStored().Items;
        }

        public static string MatchObsoleteToken(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            Match m = ObsoleteTokenRegex.Match(message);
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        public static string ToProjectRelativeAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string norm = path.Replace('\\', '/');
            if (norm.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)) return string.Empty;

            if (norm.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return norm;
            }

            string dataPath = (Application.dataPath ?? string.Empty).Replace('\\', '/').TrimEnd('/');
            if (!string.IsNullOrEmpty(dataPath) && norm.StartsWith(dataPath + "/", StringComparison.OrdinalIgnoreCase))
            {
                return "Assets/" + norm.Substring(dataPath.Length + 1);
            }

            return string.Empty;
        }

        private static string NormalizeAssemblyKey(string assemblyPath)
        {
            return string.IsNullOrEmpty(assemblyPath)
                ? string.Empty
                : Path.GetFileName(assemblyPath.Replace('\\', '/'));
        }

        private static bool IsPackageAssemblyPath(string assemblyFileName)
        {
            if (string.IsNullOrEmpty(assemblyFileName)) return false;
            return assemblyFileName.StartsWith("Unity.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyFileName.StartsWith("UnityEngine.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyFileName.StartsWith("UnityEditor.", StringComparison.OrdinalIgnoreCase) ||
                   assemblyFileName.StartsWith("LonesomeCipher.Kickstart2D", StringComparison.OrdinalIgnoreCase);
        }

        private static StoredMessageList LoadStored()
        {
            string json = SessionState.GetString(SessionKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return new StoredMessageList();
            try
            {
                return JsonUtility.FromJson<StoredMessageList>(json) ?? new StoredMessageList();
            }
            catch
            {
                return new StoredMessageList();
            }
        }

        private static void SaveStored(StoredMessageList stored)
        {
            SessionState.SetString(SessionKey, JsonUtility.ToJson(stored));
        }
    }

    public sealed class MissingScriptsCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-001";

        public string Id => CheckId;
        public string Title => "Missing Script Components";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget) return results;

            if (ctx.Scope == ScanScope.Project)
            {
                ScanProjectAssets(results);
                return results;
            }

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null) continue;
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (count > 0)
                {
                    results.Add(BuildFinding(go, count, null));
                }
            }

            return results;
        }

        private static void ScanProjectAssets(List<Finding> results)
        {
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;

                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;

                var transforms = root.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < transforms.Length; t++)
                {
                    GameObject go = transforms[t].gameObject;
                    int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (count > 0)
                    {
                        results.Add(BuildFinding(go, count, path));
                    }
                }
            }

            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            for (int i = 0; i < sceneGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;

                Scene existing = SceneManager.GetSceneByPath(path);
                bool openedHere = false;
                Scene targetScene = existing;

                if (!existing.isLoaded && !Application.isPlaying)
                {
                    targetScene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    openedHere = targetScene.IsValid() && targetScene.isLoaded;
                }

                try
                {
                    if (!targetScene.IsValid() || !targetScene.isLoaded) continue;
                    var roots = targetScene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        var transforms = roots[r].GetComponentsInChildren<Transform>(true);
                        for (int t = 0; t < transforms.Length; t++)
                        {
                            GameObject go = transforms[t].gameObject;
                            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                            if (count > 0)
                            {
                                results.Add(BuildFinding(go, count, path));
                            }
                        }
                    }
                }
                finally
                {
                    if (openedHere)
                    {
                        EditorSceneManager.CloseScene(targetScene, true);
                    }
                }
            }
        }

        private static Finding BuildFinding(GameObject go, int count, string assetPath)
        {
            string goName = go != null ? go.name : "<Object>";
            string relSubPath = go != null ? ScanContext.GetTransformPath(go.transform) : string.Empty;
            string key = string.IsNullOrEmpty(assetPath)
                ? ScanContext.GetStableObjectKey(go)
                : $"{assetPath}::{relSubPath}";

            string where = string.IsNullOrEmpty(assetPath)
                ? $"GameObject '{goName}'"
                : $"'{goName}' in '{assetPath}'";

            return new Finding
            {
                Id = $"{CheckId}::{key}",
                CheckId = CheckId,
                Title = "Missing Script Component",
                Category = ScanContext.CategoryCodeAndAssets,
                Severity = Severity.Error,
                Confidence = Confidence.Deterministic,
                Evidence = $"{where} has {count} missing MonoBehaviour script reference(s).",
                HowToFix = "How to fix: Re-assign the missing script component or click Fix to remove the broken component slot.",
                TargetObject = string.IsNullOrEmpty(assetPath) ? go : AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath),
                AssetPath = assetPath ?? string.Empty,
                IgnoreKey = key,
                Fix = new DelegateFix(
                    FixSafety.Review,
                    f => $"Remove {count} missing script component(s) from '{goName}'.",
                    f =>
                    {
                        if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!ScanContext.IsTargetEditable(AssetDatabase.LoadAssetAtPath<GameObject>(assetPath), out _))
                            {
                                return false;
                            }
                            GameObject contents = PrefabUtility.LoadPrefabContents(assetPath);
                            try
                            {
                                Transform targetT = FindTransformByPath(contents.transform, relSubPath);
                                if (targetT == null) return false;
                                int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(targetT.gameObject);
                                if (removed <= 0) return false;
                                PrefabUtility.SaveAsPrefabAsset(contents, assetPath);
                                return true;
                            }
                            finally
                            {
                                PrefabUtility.UnloadPrefabContents(contents);
                            }
                        }

                        if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                        {
                            Scene existing = SceneManager.GetSceneByPath(assetPath);
                            bool openedHere = false;
                            Scene targetScene = existing;
                            if (!existing.isLoaded && !Application.isPlaying)
                            {
                                targetScene = EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Additive);
                                openedHere = targetScene.IsValid() && targetScene.isLoaded;
                            }
                            try
                            {
                                if (!targetScene.IsValid() || !targetScene.isLoaded) return false;
                                GameObject targetGo = FindGameObjectInSceneByPath(targetScene, relSubPath);
                                if (targetGo == null || !ScanContext.IsTargetEditable(targetGo, out _)) return false;
                                if (!openedHere) Undo.RegisterCompleteObjectUndo(targetGo, "Remove Missing Scripts");
                                int removedInScene = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(targetGo);
                                if (removedInScene <= 0) return false;
                                if (openedHere)
                                {
                                    EditorSceneManager.MarkSceneDirty(targetScene);
                                    EditorSceneManager.SaveScene(targetScene);
                                }
                                else
                                {
                                    EditorUtility.SetDirty(targetGo);
                                }
                                return true;
                            }
                            finally
                            {
                                if (openedHere)
                                {
                                    EditorSceneManager.CloseScene(targetScene, true);
                                }
                            }
                        }

                        if (go == null) return false;
                        if (!ScanContext.IsTargetEditable(go, out _)) return false;
                        Undo.RegisterCompleteObjectUndo(go, "Remove Missing Scripts");
                        int removedCount = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                        if (removedCount > 0)
                        {
                            EditorUtility.SetDirty(go);
                            return true;
                        }
                        return false;
                    })
            };
        }

        private static Transform FindTransformByPath(Transform root, string transformPath)
        {
            if (root == null) return null;
            if (string.IsNullOrEmpty(transformPath)) return root;
            int slash = transformPath.IndexOf('/');
            return slash >= 0 ? root.Find(transformPath.Substring(slash + 1)) : root;
        }

        private static GameObject FindGameObjectInSceneByPath(Scene scene, string transformPath)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(transformPath)) return null;
            var roots = scene.GetRootGameObjects();
            int slash = transformPath.IndexOf('/');
            string rootName = slash >= 0 ? transformPath.Substring(0, slash) : transformPath;
            string subPath = slash >= 0 ? transformPath.Substring(slash + 1) : string.Empty;

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject r = roots[i];
                if (r == null || !string.Equals(r.name, rootName, StringComparison.Ordinal)) continue;
                if (string.IsNullOrEmpty(subPath)) return r;
                Transform found = r.transform.Find(subPath);
                if (found != null) return found.gameObject;
            }
            return null;
        }
    }

    public sealed class BrokenSerializedReferencesCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-002";

        public string Id => CheckId;
        public string Title => "Broken Serialized References";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget) return results;

            if (ctx.Scope == ScanScope.Project)
            {
                ScanProjectAssets(results);
                return results;
            }

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                InspectGameObject(ctx.GameObjects[i], null, results);
            }

            return results;
        }

        private static void ScanProjectAssets(List<Finding> results)
        {
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;

                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;

                var transforms = root.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < transforms.Length; t++)
                {
                    InspectGameObject(transforms[t].gameObject, path, results);
                }
            }

            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            for (int i = 0; i < sceneGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(sceneGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;

                Scene existing = SceneManager.GetSceneByPath(path);
                bool openedHere = false;
                Scene targetScene = existing;

                if (!existing.isLoaded && !Application.isPlaying)
                {
                    targetScene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    openedHere = targetScene.IsValid() && targetScene.isLoaded;
                }

                try
                {
                    if (!targetScene.IsValid() || !targetScene.isLoaded) continue;
                    var roots = targetScene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        var transforms = roots[r].GetComponentsInChildren<Transform>(true);
                        for (int t = 0; t < transforms.Length; t++)
                        {
                            InspectGameObject(transforms[t].gameObject, path, results);
                        }
                    }
                }
                finally
                {
                    if (openedHere)
                    {
                        EditorSceneManager.CloseScene(targetScene, true);
                    }
                }
            }

            string[] scriptableGuids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" });
            for (int i = 0; i < scriptableGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(scriptableGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                ScriptableObject assetObj = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (assetObj == null) continue;

                InspectSerializedObject(
                    assetObj,
                    $"'{assetObj.name}' ({path})",
                    $"{path}::{assetObj.GetType().Name}",
                    assetObj,
                    path,
                    results);
            }
        }

        private static void InspectGameObject(GameObject go, string assetPath, List<Finding> results)
        {
            if (go == null) return;
            Component[] comps = go.GetComponents<Component>();
            for (int c = 0; c < comps.Length; c++)
            {
                Component comp = comps[c];
                if (comp == null) continue; // Missing script covered by D2D-CODE-001

                string baseKey = string.IsNullOrEmpty(assetPath)
                    ? ScanContext.GetStableObjectKey(comp)
                    : $"{assetPath}::{ScanContext.GetTransformPath(go.transform)}#{comp.GetType().Name}";
                string where = string.IsNullOrEmpty(assetPath)
                    ? $"'{go.name}'"
                    : $"'{go.name}' ({assetPath})";
                UnityEngine.Object targetObj = string.IsNullOrEmpty(assetPath)
                    ? (UnityEngine.Object)go
                    : AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);

                InspectSerializedObject(comp, where, baseKey, targetObj, assetPath ?? string.Empty, results);
            }
        }

        private static void InspectSerializedObject(
            UnityEngine.Object inspectedObject,
            string where,
            string baseKey,
            UnityEngine.Object findingTarget,
            string assetPath,
            List<Finding> results)
        {
            using (var so = new SerializedObject(inspectedObject))
            {
                SerializedProperty prop = so.GetIterator();
                bool enterChildren = true;
                while (prop.NextVisible(enterChildren))
                {
                    enterChildren = true;
                    if (prop.propertyPath == "m_Script") continue;
                    if (prop.propertyType != SerializedPropertyType.ObjectReference) continue;

#if UNITY_6000_3_OR_NEWER
                    bool isBrokenRef = prop.objectReferenceValue == null && prop.objectReferenceEntityIdValue != EntityId.None;
                    string missingIdText = prop.objectReferenceEntityIdValue.ToString();
#else
                    bool isBrokenRef = prop.objectReferenceValue == null && prop.objectReferenceInstanceIDValue != 0;
                    string missingIdText = prop.objectReferenceInstanceIDValue.ToString();
#endif

                    if (isBrokenRef)
                    {
                        string key = $"{baseKey}::{prop.propertyPath}";
                        results.Add(new Finding
                        {
                            Id = $"{CheckId}::{key}",
                            CheckId = CheckId,
                            Title = "Broken Serialized Reference",
                            Category = ScanContext.CategoryCodeAndAssets,
                            Severity = Severity.Error,
                            Confidence = Confidence.Deterministic,
                            Evidence = $"{inspectedObject.GetType().Name}.{prop.displayName} on {where} references a deleted or missing object (ID {missingIdText}).",
                            HowToFix = "How to fix: Click Select, then re-assign or clear the missing reference in the Inspector.",
                            TargetObject = findingTarget,
                            AssetPath = assetPath ?? string.Empty,
                            IgnoreKey = key,
                            Fix = null
                        });
                    }
                }
            }
        }
    }

    public sealed class Obsolete2DApiCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-003";

        public string Id => CheckId;
        public string Title => "Obsolete 2D API Usage";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            var messages = ctx.CompilerMessages;
            if (messages == null || messages.Count == 0) return results;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < messages.Count; i++)
            {
                CompilerMessageRecord msg = messages[i];
                if (!msg.IsWarning) continue;

                string relPath = CompilerMessageCollector.ToProjectRelativeAssetPath(msg.File);
                if (string.IsNullOrEmpty(relPath)) continue;

                string token = CompilerMessageCollector.MatchObsoleteToken(msg.Message);
                if (string.IsNullOrEmpty(token)) continue;

                string dedupeKey = $"{relPath}:{msg.Line}:{token}";
                if (!seen.Add(dedupeKey)) continue;

                string fileName = Path.GetFileName(relPath);
                MonoScript scriptAsset = AssetDatabase.LoadAssetAtPath<MonoScript>(relPath);
                string replacementHint = BuildReplacementHint(token);
                string howToFix = BuildObsoleteHowToFix(token);

                results.Add(new Finding
                {
                    Id = $"{CheckId}::{dedupeKey}",
                    CheckId = CheckId,
                    Title = $"Obsolete 2D API ({token})",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = $"{fileName} (Line {msg.Line}) uses obsolete '{token}'.",
                    HowToFix = howToFix,
                    TargetObject = scriptAsset,
                    AssetPath = relPath,
                    LineNumber = Mathf.Max(1, msg.Line),
                    IgnoreKey = dedupeKey,
                    ActionLabel = "Locate Script",
                    SecondaryActionLabel = "Copy Hint",
                    SecondaryAction = () =>
                    {
                        EditorGUIUtility.systemCopyBuffer = replacementHint;
                        Debug.Log($"[Kickstart2D] Copied Unity 6 replacement hint for '{token}': {replacementHint}");
                    },
                    Fix = null
                });
            }

            return results;
        }

        private static string BuildObsoleteHowToFix(string token)
        {
            switch (token)
            {
                case "velocity":
                    return "How to fix: Replace '.velocity' with '.linearVelocity' (or run Assets -> Run API Updater).";
                case "drag":
                case "angularDrag":
                    return "How to fix: Replace '.drag' with '.linearDamping' / '.angularDrag' with '.angularDamping'.";
                case "isKinematic":
                    return "How to fix: Replace '.isKinematic = true' with '.bodyType = RigidbodyType2D.Kinematic'.";
                case "usedByComposite":
                    return "How to fix: Replace '.usedByComposite = true' with '.compositeOperation = Collider2D.CompositeOperation.Merge'.";
                case "FindObjectOfType":
                    return "How to fix: Replace 'FindObjectOfType<T>()' with 'FindFirstObjectByType<T>()'.";
                default:
                    return $"How to fix: Replace obsolete '{token}' with its Unity 6 API equivalent (or run Assets -> Run API Updater).";
            }
        }

        private static string BuildReplacementHint(string token)
        {
            switch (token)
            {
                case "velocity":
                    return "linearVelocity";
                case "drag":
                    return "linearDamping";
                case "angularDrag":
                    return "angularDamping";
                case "isKinematic":
                    return "bodyType = RigidbodyType2D.Kinematic";
                case "usedByComposite":
                    return "compositeOperation = Collider2D.CompositeOperation.Merge";
                case "FindObjectOfType":
                    return "FindFirstObjectByType<T>()";
                default:
                    return token;
            }
        }
    }

    public sealed class LifecycleCapitalizationTypoCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-004";

        private static readonly string[] CanonicalMethods =
        {
            "Awake",
            "Start",
            "Update",
            "FixedUpdate",
            "LateUpdate",
            "OnEnable",
            "OnDisable",
            "OnDestroy",
            "OnTriggerEnter2D",
            "OnTriggerStay2D",
            "OnTriggerExit2D",
            "OnCollisionEnter2D",
            "OnCollisionStay2D",
            "OnCollisionExit2D"
        };

        public string Id => CheckId;
        public string Title => "Lifecycle Method Capitalization Typo";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Error;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            var userScripts = ctx.GetUserMonoScripts();
            if (userScripts.Count == 0) return results;

            var scriptByType = new Dictionary<Type, (MonoScript script, string path)>();
            for (int i = 0; i < userScripts.Count; i++)
            {
                MonoScript ms = userScripts[i];
                if (ms == null) continue;
                Type t = ms.GetClass();
                if (t == null || !typeof(MonoBehaviour).IsAssignableFrom(t)) continue;
                string path = AssetDatabase.GetAssetPath(ms);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (!scriptByType.ContainsKey(t))
                {
                    scriptByType.Add(t, (ms, path));
                }
            }

            var derivedTypes = TypeCache.GetTypesDerivedFrom<MonoBehaviour>();
            for (int i = 0; i < derivedTypes.Count; i++)
            {
                Type type = derivedTypes[i];
                if (type == null || type.IsAbstract || type.IsGenericTypeDefinition) continue;
                if (!scriptByType.TryGetValue(type, out var scriptInfo)) continue;

                MethodInfo[] methods = type.GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

                for (int m = 0; m < methods.Length; m++)
                {
                    MethodInfo method = methods[m];
                    if (method.IsSpecialName) continue;
                    if (method.Name.IndexOf('<') >= 0 || Attribute.IsDefined(method, typeof(CompilerGeneratedAttribute)))
                    {
                        continue;
                    }

                    string canonical = FindMatchingCanonicalLifecycle(method.Name);
                    if (canonical == null || string.Equals(method.Name, canonical, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string key = $"{scriptInfo.path}::{type.FullName}.{method.Name}";
                    int methodLine = FindMethodDeclarationLine(scriptInfo.script != null ? scriptInfo.script.text : string.Empty, method.Name);
                    string fileName = Path.GetFileName(scriptInfo.path);
                    results.Add(new Finding
                    {
                        Id = $"{CheckId}::{key}",
                        CheckId = CheckId,
                        Title = "Unity Lifecycle Method Typo",
                        Category = ScanContext.CategoryCodeAndAssets,
                        Severity = Severity.Error,
                        Confidence = Confidence.Deterministic,
                        Evidence = $"{fileName} (Line {methodLine}) defines '{type.Name}.{method.Name}()', which Unity will not invoke automatically.",
                        HowToFix = $"How to fix: Rename '{method.Name}()' to '{canonical}()' so Unity calls it automatically.",
                        TargetObject = scriptInfo.script,
                        AssetPath = scriptInfo.path,
                        LineNumber = methodLine,
                        IgnoreKey = key,
                        ActionLabel = "Locate Script",
                        Fix = null
                    });
                }
            }

            return results;
        }

        private static int FindMethodDeclarationLine(string scriptText, string methodName)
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

        private static string FindMatchingCanonicalLifecycle(string methodName)
        {
            for (int i = 0; i < CanonicalMethods.Length; i++)
            {
                if (string.Equals(methodName, CanonicalMethods[i], StringComparison.OrdinalIgnoreCase))
                {
                    return CanonicalMethods[i];
                }
            }
            return null;
        }
    }

    public sealed class FixedUpdateInputLossCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-006";

        private static readonly Regex FixedUpdateDeclRegex = new Regex(
            @"\bvoid\s+FixedUpdate\s*\(\s*\)",
            RegexOptions.Compiled);

        private static readonly Regex FrameEdgeInputRegex = new Regex(
            @"\b(GetKeyDown|GetKeyUp|GetButtonDown|GetButtonUp|GetMouseButtonDown|WasPressedThisFrame|WasReleasedThisFrame)\s*\(",
            RegexOptions.Compiled);

        public string Id => CheckId;
        public string Title => "Frame-Edge Input Inside FixedUpdate()";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Warning;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => true;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            var scripts = ctx.GetUserMonoScripts();
            var sources = new List<(string path, string text, UnityEngine.Object target)>(scripts.Count);
            for (int i = 0; i < scripts.Count; i++)
            {
                MonoScript ms = scripts[i];
                if (ms == null) continue;
                string path = AssetDatabase.GetAssetPath(ms);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsEditorOrTestAssetPath(path)) continue;
                sources.Add((path, ms.text, ms));
            }

            return EvaluateScriptSources(sources);
        }

        private static bool IsEditorOrTestAssetPath(string assetPath)
        {
            string norm = (assetPath ?? string.Empty).Replace('\\', '/');
            return norm.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   norm.IndexOf("/Tests/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static List<Finding> EvaluateScriptSources(
            IReadOnlyList<(string path, string text, UnityEngine.Object target)> sources)
        {
            var results = new List<Finding>();
            if (sources == null || sources.Count == 0) return results;

            for (int i = 0; i < sources.Count; i++)
            {
                string path = sources[i].path;
                string text = sources[i].text;
                if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(text)) continue;
                if (IsEditorOrTestAssetPath(path)) continue;

                List<(int lineNumber, string token)> matches = FindFixedUpdateEdgeInputLines(text);
                if (matches.Count == 0) continue;

                string fileName = Path.GetFileName(path);
                var locations = new List<ScriptLocation>(matches.Count);
                for (int m = 0; m < matches.Count; m++)
                {
                    locations.Add(new ScriptLocation
                    {
                        AssetPath = path,
                        LineNumber = matches[m].lineNumber,
                        DisplayText = $"{fileName} (Line {matches[m].lineNumber}) \u2022 {matches[m].token}()",
                        TargetObject = sources[i].target
                    });
                }

                (int firstLine, string firstToken) = matches[0];
                string key = $"{path}::FixedUpdateInput";
                string evidence = matches.Count == 1
                    ? $"{fileName} (Line {firstLine}) calls '{firstToken}()' inside FixedUpdate(), which drops button presses on skipped frames."
                    : $"{fileName} (Line {firstLine}) calls '{firstToken}()' (+{matches.Count - 1} more) inside FixedUpdate(), which drops button presses on skipped frames.";

                results.Add(new Finding
                {
                    Id = $"{CheckId}::{key}",
                    CheckId = CheckId,
                    Title = $"Frame-Edge Input in FixedUpdate() ({fileName})",
                    Category = ScanContext.CategoryCodeAndAssets,
                    Severity = Severity.Warning,
                    Confidence = Confidence.Deterministic,
                    Evidence = evidence,
                    HowToFix = "How to fix: Read press-this-frame input inside Update() into a bool buffer, then consume and clear it inside FixedUpdate() so jumps and attacks are never dropped.",
                    TargetObject = sources[i].target,
                    AssetPath = path,
                    LineNumber = firstLine,
                    IgnoreKey = key,
                    ActionLabel = "Locate Script",
                    RelatedLocations = locations.Count > 1 ? locations : null,
                    Fix = null
                });
            }

            return results;
        }

        public static List<(int lineNumber, string token)> FindFixedUpdateEdgeInputLines(string sourceText)
        {
            var hits = new List<(int lineNumber, string token)>();
            if (string.IsNullOrEmpty(sourceText)) return hits;

            string codeOnly = StripCommentsAndStringsPreservingLines(sourceText);
            MatchCollection decls = FixedUpdateDeclRegex.Matches(codeOnly);
            if (decls.Count == 0) return hits;

            for (int d = 0; d < decls.Count; d++)
            {
                Match decl = decls[d];
                int idx = decl.Index + decl.Length;
                while (idx < codeOnly.Length && char.IsWhiteSpace(codeOnly[idx])) idx++;
                if (idx >= codeOnly.Length || codeOnly[idx] != '{') continue;

                int bodyStart = idx + 1;
                int depth = 1;
                int cursor = bodyStart;
                while (cursor < codeOnly.Length && depth > 0)
                {
                    char c = codeOnly[cursor];
                    if (c == '{') depth++;
                    else if (c == '}') depth--;
                    cursor++;
                }

                if (depth != 0) continue;

                int bodyEnd = cursor - 1;
                string body = codeOnly.Substring(bodyStart, Mathf.Max(0, bodyEnd - bodyStart));
                int startLine = CountLineNumberAtIndex(codeOnly, bodyStart);

                string[] bodyLines = body.Split('\n');
                for (int l = 0; l < bodyLines.Length; l++)
                {
                    MatchCollection calls = FrameEdgeInputRegex.Matches(bodyLines[l]);
                    for (int c = 0; c < calls.Count; c++)
                    {
                        hits.Add((startLine + l, calls[c].Groups[1].Value));
                    }
                }
            }

            return hits;
        }

        private static int CountLineNumberAtIndex(string text, int index)
        {
            int line = 1;
            int limit = Mathf.Min(index, text.Length);
            for (int i = 0; i < limit; i++)
            {
                if (text[i] == '\n') line++;
            }
            return line;
        }

        private static string StripCommentsAndStringsPreservingLines(string src)
        {
            var sb = new System.Text.StringBuilder(src.Length);
            int len = src.Length;
            int i = 0;
            while (i < len)
            {
                char c = src[i];
                char next = i + 1 < len ? src[i + 1] : '\0';

                // Line comment
                if (c == '/' && next == '/')
                {
                    sb.Append("  ");
                    i += 2;
                    while (i < len && src[i] != '\n')
                    {
                        sb.Append(' ');
                        i++;
                    }
                    continue;
                }

                // Block comment
                if (c == '/' && next == '*')
                {
                    sb.Append("  ");
                    i += 2;
                    while (i < len)
                    {
                        if (src[i] == '*' && i + 1 < len && src[i + 1] == '/')
                        {
                            sb.Append("  ");
                            i += 2;
                            break;
                        }
                        sb.Append(src[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    continue;
                }

                // Verbatim string literal @"..."
                if (c == '@' && next == '"')
                {
                    sb.Append("  ");
                    i += 2;
                    while (i < len)
                    {
                        if (src[i] == '"')
                        {
                            if (i + 1 < len && src[i + 1] == '"')
                            {
                                sb.Append("  ");
                                i += 2;
                                continue;
                            }
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        sb.Append(src[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    continue;
                }

                // Normal string literal "..."
                if (c == '"')
                {
                    sb.Append(' ');
                    i++;
                    while (i < len)
                    {
                        if (src[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(src[i + 1] == '\n' ? '\n' : ' ');
                            i += 2;
                            continue;
                        }
                        if (src[i] == '"')
                        {
                            sb.Append(' ');
                            i++;
                            break;
                        }
                        sb.Append(src[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }
    }
}
