using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LonesomeCipher.Kickstart2D.Editor
{
    public enum Severity
    {
        Error,
        Warning,
        Info
    }

    public enum Confidence
    {
        Deterministic,
        Heuristic
    }

    public enum FixSafety
    {
        Safe,
        Review,
        Manual
    }

    public enum ScanScope
    {
        ActiveScene,
        OpenPrefab,
        Project
    }

    public interface IDiagnosticCheck
    {
        string Id { get; }
        string Title { get; }
        string Category { get; }
        Severity Severity { get; }
        Confidence Confidence { get; }
        bool DefaultEnabled { get; }
        IEnumerable<Finding> Run(ScanContext ctx);
    }

    public interface IFix
    {
        FixSafety Safety { get; }
        string Preview(Finding f);
        bool Apply(Finding f);
    }

    public sealed class DelegateFix : IFix
    {
        private readonly Func<Finding, string> _preview;
        private readonly Func<Finding, bool> _apply;

        public FixSafety Safety { get; }

        public DelegateFix(FixSafety safety, Func<Finding, string> preview, Func<Finding, bool> apply)
        {
            Safety = safety;
            _preview = preview;
            _apply = apply;
        }

        public string Preview(Finding f) => _preview != null ? _preview(f) : string.Empty;
        public bool Apply(Finding f) => _apply != null && _apply(f);
    }

    public sealed class ScriptLocation
    {
        public string AssetPath;
        public int LineNumber;
        public string DisplayText;
        public UnityEngine.Object TargetObject;
    }

    public sealed class Finding
    {
        public string Id;
        public string CheckId;
        public string Title;
        public string Category;
        public Severity Severity;
        public Confidence Confidence;
        public string Evidence;
        public string HowToFix;
        public UnityEngine.Object TargetObject;
        public UnityEngine.Object[] TargetObjects;
        public string AssetPath;
        public int LineNumber;
        public string IgnoreKey;
        public string ActionLabel;
        public string PrimaryFixButtonText;
        public string SecondaryActionLabel;
        public Action SecondaryAction;
        public List<ScriptLocation> RelatedLocations;
        public IFix Fix;
        public bool FixFailed;
        public string FixFailureReason;

        public FixSafety FixSafety => Fix != null ? Fix.Safety : FixSafety.Manual;
    }

    [Serializable]
    public struct CompilerMessageRecord
    {
        public string AssemblyPath;
        public string File;
        public int Line;
        public string Message;
        public bool IsWarning;
    }

    public sealed class ScanContext
    {
        public const string CategoryPhysics = "Physics";
        public const string CategoryRendering = "Rendering";
        public const string CategoryCodeAndAssets = "Code & Assets";

        public ScanScope Scope { get; private set; }
        public Scene ActiveScene { get; private set; }
        public PrefabStage OpenPrefabStage { get; private set; }
        public bool HasValidTarget { get; private set; }
        public string StatusNotice { get; private set; }
        public bool IncludeExperimental { get; private set; }
        public GameObject SpawnCheckPlayer { get; private set; }

        public readonly List<GameObject> RootObjects = new List<GameObject>();
        public readonly List<GameObject> GameObjects = new List<GameObject>();
        public readonly List<SpriteRenderer> SpriteRenderers = new List<SpriteRenderer>();
        public readonly List<TilemapRenderer> TilemapRenderers = new List<TilemapRenderer>();
        public readonly List<Collider2D> Colliders2D = new List<Collider2D>();
        public readonly List<Rigidbody2D> Rigidbodies2D = new List<Rigidbody2D>();
        public readonly List<Animator> Animators = new List<Animator>();
        public readonly List<AudioSource> AudioSources = new List<AudioSource>();
        public readonly List<AudioListener> AudioListeners = new List<AudioListener>();
        public readonly List<Canvas> Canvases = new List<Canvas>();
        public Camera MainCamera { get; private set; }

        public IReadOnlyList<CompilerMessageRecord> CompilerMessages { get; private set; }

        private List<MonoScript> _cachedUserMonoScripts;

        public IReadOnlyList<MonoScript> GetUserMonoScripts()
        {
            if (_cachedUserMonoScripts != null) return _cachedUserMonoScripts;

            _cachedUserMonoScripts = new List<MonoScript>();
            string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                MonoScript ms = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (ms != null)
                {
                    _cachedUserMonoScripts.Add(ms);
                }
            }
            return _cachedUserMonoScripts;
        }

        public static ScanContext Build(
            ScanScope scope,
            bool includeExperimental,
            GameObject spawnCheckPlayer = null,
            IReadOnlyList<CompilerMessageRecord> overrideCompilerMessages = null)
        {
            var ctx = new ScanContext
            {
                Scope = scope,
                IncludeExperimental = includeExperimental,
                SpawnCheckPlayer = spawnCheckPlayer,
                CompilerMessages = overrideCompilerMessages ?? CompilerMessageCollector.GetMessages()
            };

            if (scope == ScanScope.ActiveScene)
            {
                Scene scene = SceneManager.GetActiveScene();
                ctx.ActiveScene = scene;
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    ctx.HasValidTarget = false;
                    ctx.StatusNotice = "No loaded active scene.";
                    return ctx;
                }

                ctx.HasValidTarget = true;
                scene.GetRootGameObjects(ctx.RootObjects);
                CollectHierarchy(ctx);
                ctx.MainCamera = FindMainCameraInScene(ctx);
            }
            else if (scope == ScanScope.OpenPrefab)
            {
                PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
                ctx.OpenPrefabStage = stage;
                if (stage == null || stage.prefabContentsRoot == null)
                {
                    ctx.HasValidTarget = false;
                    ctx.StatusNotice = "Open a Prefab in Prefab Mode to scan it.";
                    return ctx;
                }

                ctx.HasValidTarget = true;
                ctx.RootObjects.Add(stage.prefabContentsRoot);
                CollectHierarchy(ctx);
            }
            else
            {
                ctx.HasValidTarget = true;
            }

            return ctx;
        }

        private static void CollectHierarchy(ScanContext ctx)
        {
            var tempTransforms = new List<Transform>(64);
            for (int r = 0; r < ctx.RootObjects.Count; r++)
            {
                GameObject root = ctx.RootObjects[r];
                if (root == null) continue;

                tempTransforms.Clear();
                root.GetComponentsInChildren(true, tempTransforms);
                for (int i = 0; i < tempTransforms.Count; i++)
                {
                    GameObject go = tempTransforms[i].gameObject;
                    ctx.GameObjects.Add(go);

                    var sr = go.GetComponent<SpriteRenderer>();
                    if (sr != null) ctx.SpriteRenderers.Add(sr);

                    var tr = go.GetComponent<TilemapRenderer>();
                    if (tr != null) ctx.TilemapRenderers.Add(tr);

                    var cols = go.GetComponents<Collider2D>();
                    for (int c = 0; c < cols.Length; c++)
                    {
                        if (cols[c] != null) ctx.Colliders2D.Add(cols[c]);
                    }

                    var rb = go.GetComponent<Rigidbody2D>();
                    if (rb != null) ctx.Rigidbodies2D.Add(rb);

                    var anim = go.GetComponent<Animator>();
                    if (anim != null) ctx.Animators.Add(anim);

                    var aud = go.GetComponents<AudioSource>();
                    for (int a = 0; a < aud.Length; a++)
                    {
                        if (aud[a] != null) ctx.AudioSources.Add(aud[a]);
                    }

                    var listener = go.GetComponent<AudioListener>();
                    if (listener != null) ctx.AudioListeners.Add(listener);

                    var canvas = go.GetComponent<Canvas>();
                    if (canvas != null) ctx.Canvases.Add(canvas);
                }
            }
        }

        private static Camera FindMainCameraInScene(ScanContext ctx)
        {
            if (Camera.main != null && Camera.main.gameObject.scene == ctx.ActiveScene)
            {
                return Camera.main;
            }

            for (int i = 0; i < ctx.GameObjects.Count; i++)
            {
                GameObject go = ctx.GameObjects[i];
                if (go == null || !go.activeInHierarchy) continue;
                var cam = go.GetComponent<Camera>();
                if (cam != null && cam.enabled && go.CompareTag("MainCamera"))
                {
                    return cam;
                }
            }

            return null;
        }

        public static string GetStableObjectKey(UnityEngine.Object obj)
        {
            if (obj == null) return "null";

            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(assetPath))
            {
                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                if (!string.IsNullOrEmpty(guid))
                {
                    return $"{guid}:{obj.GetType().Name}:{obj.name}";
                }
                return $"{assetPath}:{obj.GetType().Name}:{obj.name}";
            }

            GlobalObjectId gid = GlobalObjectId.GetGlobalObjectIdSlow(obj);
            string gidStr = gid.ToString();
            if (!string.IsNullOrEmpty(gidStr) && !gidStr.EndsWith("-0-0", StringComparison.Ordinal))
            {
                return gidStr;
            }

            if (obj is Component comp)
            {
                return $"{GetTransformPath(comp.transform)}#{comp.GetType().Name}";
            }
            if (obj is GameObject go)
            {
                return GetTransformPath(go.transform);
            }
            return $"{obj.GetType().Name}:{obj.name}";
        }

        public static string GetTransformPath(Transform t)
        {
            if (t == null) return string.Empty;
            var stack = new Stack<string>();
            Transform cur = t;
            while (cur != null)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }

        public static bool IsTargetEditable(UnityEngine.Object obj, out string reason)
        {
            if (Application.isPlaying)
            {
                reason = "Cannot modify objects or apply fixes in Play Mode.";
                return false;
            }

            if (obj == null)
            {
                reason = "Target object no longer exists.";
                return false;
            }

            if ((obj.hideFlags & HideFlags.NotEditable) != 0)
            {
                reason = $"'{obj.name}' is marked non-editable.";
                return false;
            }

            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(assetPath))
            {
                if (assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                {
                    reason = $"Cannot modify read-only package asset '{assetPath}'.";
                    return false;
                }

                if (!AssetDatabase.IsOpenForEdit(assetPath))
                {
                    reason = $"Asset '{assetPath}' is locked or read-only.";
                    return false;
                }
            }
            else
            {
                GameObject go = obj as GameObject ?? (obj as Component)?.gameObject;
                if (go != null && go.scene.IsValid() && !string.IsNullOrEmpty(go.scene.path))
                {
                    if (go.scene.path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                    {
                        reason = $"Cannot modify package scene '{go.scene.path}'.";
                        return false;
                    }
                    if (!AssetDatabase.IsOpenForEdit(go.scene.path))
                    {
                        reason = $"Scene '{go.scene.path}' is locked or read-only.";
                        return false;
                    }
                }
            }

            reason = null;
            return true;
        }
    }
}
