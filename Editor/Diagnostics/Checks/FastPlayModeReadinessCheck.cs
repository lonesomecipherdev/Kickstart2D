using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public sealed class FastPlayModeReadinessCheck : IDiagnosticCheck
    {
        public const string CheckId = "D2D-CODE-005";

        public sealed class StaticStateIssue
        {
            public Type TargetType;
            public MonoScript Script;
            public string AssetPath;
            public string DisplayFileName;
            public int LineNumber;
            public List<string> MemberNames = new List<string>();
        }

        public string Id => CheckId;
        public string Title => "Fast Play Mode (Domain Reload) Readiness";
        public string Category => ScanContext.CategoryCodeAndAssets;
        public Severity Severity => Severity.Info;
        public Confidence Confidence => Confidence.Deterministic;
        public bool DefaultEnabled => false;

        public IEnumerable<Finding> Run(ScanContext ctx)
        {
            var results = new List<Finding>();
            if (ctx == null || !ctx.HasValidTarget || ctx.Scope == ScanScope.OpenPrefab) return results;

            List<StaticStateIssue> issues = FindUnguardedStaticTypes();
            Finding grouped = BuildGroupedFinding(issues);
            if (grouped != null)
            {
                results.Add(grouped);
            }

            return results;
        }

        public static Finding BuildGroupedFinding(IReadOnlyList<StaticStateIssue> issues)
        {
            if (issues == null || issues.Count == 0) return null;

            int previewScriptCount = Mathf.Min(3, issues.Count);
            var previewScripts = new List<string>(previewScriptCount);
            var locations = new List<ScriptLocation>(issues.Count);

            for (int i = 0; i < issues.Count; i++)
            {
                StaticStateIssue issue = issues[i];
                if (issue == null) continue;

                if (previewScripts.Count < 3)
                {
                    previewScripts.Add($"{issue.DisplayFileName} ({issue.MemberNames.Count})");
                }

                int memberPreviewCount = Mathf.Min(3, issue.MemberNames.Count);
                var memberPreview = new List<string>(memberPreviewCount);
                for (int m = 0; m < memberPreviewCount; m++)
                {
                    memberPreview.Add(issue.MemberNames[m]);
                }
                string memberMore = issue.MemberNames.Count > 3 ? $" (+{issue.MemberNames.Count - 3} more)" : string.Empty;

                locations.Add(new ScriptLocation
                {
                    AssetPath = issue.AssetPath ?? string.Empty,
                    LineNumber = Mathf.Max(1, issue.LineNumber),
                    DisplayText = $"{issue.DisplayFileName} ({issue.MemberNames.Count}): {string.Join(", ", memberPreview)}{memberMore}",
                    TargetObject = issue.Script
                });
            }

            if (locations.Count == 0) return null;

            int extraScripts = issues.Count - previewScripts.Count;
            string extraSuffix = extraScripts > 0 ? $" + {extraScripts} more" : string.Empty;
            StaticStateIssue first = issues[0];
            const string groupedKey = "Project::FastPlayModeStaticGrouped";

            return new Finding
            {
                Id = $"{CheckId}::{groupedKey}",
                CheckId = CheckId,
                Title = $"Static State May Persist Across Fast Play Mode ({issues.Count} script{(issues.Count == 1 ? "" : "s")})",
                Category = ScanContext.CategoryCodeAndAssets,
                Severity = Severity.Info,
                Confidence = Confidence.Deterministic,
                Evidence = $"{string.Join(", ", previewScripts)}{extraSuffix} contain mutable static fields/events without a SubsystemRegistration reset.",
                HowToFix = "Tip: Reset these static fields/events inside a [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] method so you can safely disable Domain Reload for instant Play Mode.",
                TargetObject = first.Script,
                AssetPath = first.AssetPath ?? string.Empty,
                LineNumber = Mathf.Max(1, first.LineNumber),
                IgnoreKey = groupedKey,
                ActionLabel = !string.IsNullOrEmpty(first.AssetPath) ? "Locate Script" : string.Empty,
                RelatedLocations = locations,
                Fix = null
            };
        }

        public static List<StaticStateIssue> FindUnguardedStaticTypes()
        {
            var scriptByType = BuildUserRuntimeScriptLookup();
            var candidateTypes = new List<Type>(64);

            CollectUserTypes(TypeCache.GetTypesDerivedFrom<MonoBehaviour>(), scriptByType, candidateTypes);
            CollectUserTypes(TypeCache.GetTypesDerivedFrom<ScriptableObject>(), scriptByType, candidateTypes);

            return EvaluateTypes(
                candidateTypes,
                t => scriptByType.TryGetValue(t, out var info) ? (info.script, info.path) : (null, string.Empty));
        }

        public static List<StaticStateIssue> EvaluateTypes(
            IEnumerable<Type> types,
            Func<Type, (MonoScript script, string path)> scriptResolver = null)
        {
            var issues = new List<StaticStateIssue>();
            if (types == null) return issues;

            var seenTypes = new HashSet<Type>();
            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || type.IsGenericTypeDefinition) continue;
                if (!seenTypes.Add(type)) continue;
                if (HasSubsystemRegistrationReset(type)) continue;

                List<string> mutableMembers = CollectMutableStaticMemberNames(type);
                if (mutableMembers.Count == 0) continue;

                MonoScript ms = null;
                string path = string.Empty;
                if (scriptResolver != null)
                {
                    var resolved = scriptResolver(type);
                    ms = resolved.script;
                    path = resolved.path ?? string.Empty;
                }

                string fileName = !string.IsNullOrEmpty(path) ? Path.GetFileName(path) : $"{type.Name}.cs";
                int line = ms != null ? FindFirstStaticLine(ms.text, mutableMembers[0]) : 1;

                issues.Add(new StaticStateIssue
                {
                    TargetType = type,
                    Script = ms,
                    AssetPath = path,
                    DisplayFileName = fileName,
                    LineNumber = line,
                    MemberNames = mutableMembers
                });
            }

            issues.Sort((a, b) => string.Compare(a.DisplayFileName, b.DisplayFileName, StringComparison.OrdinalIgnoreCase));
            return issues;
        }

        private static Dictionary<Type, (MonoScript script, string path)> BuildUserRuntimeScriptLookup()
        {
            var map = new Dictionary<Type, (MonoScript script, string path)>();
            string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsEditorAssetPath(path)) continue;

                MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (ms == null) continue;
                Type t = ms.GetClass();
                if (t == null) continue;
                if (!IsUserRuntimeAssembly(t.Assembly)) continue;

                if (!map.ContainsKey(t))
                {
                    map.Add(t, (ms, path));
                }
            }
            return map;
        }

        private static void CollectUserTypes(
            TypeCache.TypeCollection collection,
            Dictionary<Type, (MonoScript script, string path)> userScripts,
            List<Type> dest)
        {
            for (int i = 0; i < collection.Count; i++)
            {
                Type t = collection[i];
                if (t == null || t.IsAbstract || t.IsGenericTypeDefinition) continue;
                if (!userScripts.ContainsKey(t)) continue;
                dest.Add(t);
            }
        }

        private static bool IsUserRuntimeAssembly(Assembly asm)
        {
            if (asm == null || asm.IsDynamic) return false;
            string name = asm.GetName().Name ?? string.Empty;
            if (string.IsNullOrEmpty(name)) return false;

            if (name.StartsWith("Unity", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("System", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Mono", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("TMPro", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("NUnit", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("LonesomeCipher.Kickstart2D", StringComparison.OrdinalIgnoreCase) ||
                name.IndexOf("Editor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Tests", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return true;
        }

        private static bool IsEditorAssetPath(string assetPath)
        {
            string norm = (assetPath ?? string.Empty).Replace('\\', '/');
            return norm.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   norm.IndexOf("/Tests/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool HasSubsystemRegistrationReset(Type type)
        {
            const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            MethodInfo[] methods = type.GetMethods(Flags);
            for (int i = 0; i < methods.Length; i++)
            {
                var attrs = methods[i].GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false);
                for (int a = 0; a < attrs.Length; a++)
                {
                    if (attrs[a] is RuntimeInitializeOnLoadMethodAttribute initAttr &&
                        initAttr.loadType == RuntimeInitializeLoadType.SubsystemRegistration)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static List<string> CollectMutableStaticMemberNames(Type type)
        {
            const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            EventInfo[] events = type.GetEvents(Flags);
            var eventNames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < events.Length; i++)
            {
                eventNames.Add(events[i].Name);
                if (seen.Add(events[i].Name))
                {
                    result.Add(events[i].Name);
                }
            }

            FieldInfo[] fields = type.GetFields(Flags);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.IsLiteral || field.IsInitOnly) continue; // const or static readonly

                string name = field.Name;
                if (eventNames.Contains(name)) continue; // Avoid double-counting event backing field

                bool isCompilerGenerated = Attribute.IsDefined(field, typeof(CompilerGeneratedAttribute));
                if (isCompilerGenerated)
                {
                    // Convert auto-property "<Score>k__BackingField" cleanly to "Score"; skip closure/cache fields
                    if (name.StartsWith("<", StringComparison.Ordinal) && name.EndsWith(">k__BackingField", StringComparison.Ordinal))
                    {
                        int closeIdx = name.IndexOf('>');
                        string propName = closeIdx > 1 ? name.Substring(1, closeIdx - 1) : string.Empty;
                        if (!string.IsNullOrEmpty(propName) && seen.Add(propName))
                        {
                            result.Add(propName);
                        }
                    }
                    continue;
                }

                if (seen.Add(name))
                {
                    result.Add(name);
                }
            }

            return result;
        }

        private static int FindFirstStaticLine(string scriptText, string memberName)
        {
            if (string.IsNullOrEmpty(scriptText) || string.IsNullOrEmpty(memberName)) return 1;
            string[] lines = scriptText.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf("static", StringComparison.Ordinal) >= 0 &&
                    lines[i].IndexOf(memberName, StringComparison.Ordinal) >= 0)
                {
                    return i + 1;
                }
            }
            return 1;
        }
    }
}
