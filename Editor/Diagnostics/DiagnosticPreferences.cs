using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    [FilePath("UserSettings/Kickstart2DPrefs.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class Kickstart2DUserPrefs : ScriptableSingleton<Kickstart2DUserPrefs>
    {
        [SerializeField] private bool _includeExperimental;
        [SerializeField] private ScanScope _lastScope = ScanScope.ActiveScene;
        [SerializeField] private string _spawnCheckPlayerGlobalId = string.Empty;

        public bool IncludeExperimental
        {
            get => _includeExperimental;
            set
            {
                if (_includeExperimental == value) return;
                _includeExperimental = value;
                Save(true);
            }
        }

        public ScanScope LastScope
        {
            get => _lastScope;
            set
            {
                if (_lastScope == value) return;
                _lastScope = value;
                Save(true);
            }
        }

        public string SpawnCheckPlayerGlobalId
        {
            get => _spawnCheckPlayerGlobalId;
            set
            {
                string next = value ?? string.Empty;
                if (string.Equals(_spawnCheckPlayerGlobalId, next, StringComparison.Ordinal)) return;
                _spawnCheckPlayerGlobalId = next;
                Save(true);
            }
        }

        public GameObject ResolveSpawnCheckPlayer()
        {
            if (string.IsNullOrEmpty(_spawnCheckPlayerGlobalId)) return null;
            if (!GlobalObjectId.TryParse(_spawnCheckPlayerGlobalId, out GlobalObjectId gid)) return null;
            return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as GameObject;
        }

        public void SetSpawnCheckPlayer(GameObject go)
        {
            if (go == null)
            {
                SpawnCheckPlayerGlobalId = string.Empty;
                return;
            }
            GlobalObjectId gid = GlobalObjectId.GetGlobalObjectIdSlow(go);
            SpawnCheckPlayerGlobalId = gid.ToString();
        }
    }

    public static class DiagnosticIgnoreStore
    {
        public const string DefaultRelativePath = "ProjectSettings/Kickstart2DIgnores.json";

        [Serializable]
        public struct IgnoreEntry
        {
            public string CheckId;
            public string IgnoreKey;
            public string Title;
        }

        [Serializable]
        private sealed class IgnoreDocument
        {
            public int Version = 1;
            public List<IgnoreEntry> Entries = new List<IgnoreEntry>();
        }

        private static string _overridePathForTests;
        private static IgnoreDocument _cached;
        private static readonly HashSet<string> _lookup = new HashSet<string>(StringComparer.Ordinal);

        public static void SetOverridePathForTests(string projectRelativeOrTestPath)
        {
            _overridePathForTests = projectRelativeOrTestPath;
            _cached = null;
            _lookup.Clear();
        }

        private static string GetStorePath()
        {
            if (!string.IsNullOrEmpty(_overridePathForTests)) return _overridePathForTests;
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? ".";
            return Path.Combine(projectRoot, DefaultRelativePath);
        }

        private static void EnsureLoaded()
        {
            if (_cached != null) return;
            _cached = new IgnoreDocument();
            _lookup.Clear();

            string path = GetStorePath();
            if (!File.Exists(path)) return;

            try
            {
                string json = File.ReadAllText(path);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var doc = JsonUtility.FromJson<IgnoreDocument>(json);
                    if (doc != null && doc.Entries != null)
                    {
                        _cached = doc;
                    }
                }
            }
            catch
            {
                _cached = new IgnoreDocument();
            }

            for (int i = 0; i < _cached.Entries.Count; i++)
            {
                var entry = _cached.Entries[i];
                _lookup.Add(BuildCompositeKey(entry.CheckId, entry.IgnoreKey));
            }
        }

        private static string BuildCompositeKey(string checkId, string ignoreKey)
        {
            return $"{checkId ?? string.Empty}||{ignoreKey ?? string.Empty}";
        }

        public static bool IsIgnored(Finding finding)
        {
            if (finding == null) return false;
            return IsIgnored(finding.CheckId, finding.IgnoreKey);
        }

        public static bool IsIgnored(string checkId, string ignoreKey)
        {
            if (string.IsNullOrEmpty(checkId) || string.IsNullOrEmpty(ignoreKey)) return false;
            EnsureLoaded();
            return _lookup.Contains(BuildCompositeKey(checkId, ignoreKey));
        }

        public static IReadOnlyList<IgnoreEntry> GetEntries()
        {
            EnsureLoaded();
            return _cached.Entries;
        }

        public static int Count
        {
            get
            {
                EnsureLoaded();
                return _cached.Entries.Count;
            }
        }

        public static void AddIgnore(Finding finding)
        {
            if (finding == null || string.IsNullOrEmpty(finding.CheckId) || string.IsNullOrEmpty(finding.IgnoreKey))
            {
                return;
            }

            EnsureLoaded();
            string composite = BuildCompositeKey(finding.CheckId, finding.IgnoreKey);
            if (_lookup.Contains(composite)) return;

            _lookup.Add(composite);
            _cached.Entries.Add(new IgnoreEntry
            {
                CheckId = finding.CheckId,
                IgnoreKey = SanitizeKey(finding.IgnoreKey),
                Title = finding.Title ?? finding.CheckId
            });
            Save();
        }

        public static void RemoveIgnore(string checkId, string ignoreKey)
        {
            EnsureLoaded();
            string composite = BuildCompositeKey(checkId, ignoreKey);
            if (!_lookup.Remove(composite)) return;

            for (int i = _cached.Entries.Count - 1; i >= 0; i--)
            {
                var e = _cached.Entries[i];
                if (string.Equals(e.CheckId, checkId, StringComparison.Ordinal) &&
                    string.Equals(e.IgnoreKey, ignoreKey, StringComparison.Ordinal))
                {
                    _cached.Entries.RemoveAt(i);
                }
            }
            Save();
        }

        public static void ClearAll()
        {
            _cached = new IgnoreDocument();
            _lookup.Clear();

            string path = GetStorePath();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static string SanitizeKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string normalized = raw.Replace('\\', '/');
            string projectRoot = (Path.GetDirectoryName(Application.dataPath) ?? string.Empty).Replace('\\', '/');
            if (!string.IsNullOrEmpty(projectRoot) && normalized.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(projectRoot.Length).TrimStart('/');
            }
            return normalized;
        }

        private static void Save()
        {
            string path = GetStorePath();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonUtility.ToJson(_cached, true);
            File.WriteAllText(path, json);
        }
    }
}
