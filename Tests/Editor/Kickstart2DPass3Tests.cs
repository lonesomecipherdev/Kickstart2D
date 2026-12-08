using System;
using System.IO;
using System.Linq;
using System.Reflection;
using LonesomeCipher.Kickstart2D.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LonesomeCipher.Kickstart2D.Editor.Tests
{
    public class Kickstart2DPass3Tests
    {
        private string _previousScenePath;

        [SetUp]
        public void SetUp()
        {
            _previousScenePath = SceneManager.GetActiveScene().path;
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_previousScenePath) && File.Exists(_previousScenePath))
            {
                EditorSceneManager.OpenScene(_previousScenePath, OpenSceneMode.Single);
            }
            else
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void RuntimeAndEditorAssemblies_EnforcePlatformAndDependencyHygiene()
        {
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.lonesomecipherdev.kickstart2d/package.json");
            Assert.IsNotNull(pkg);

            string runtimeAsmdefPath = Path.Combine(pkg.resolvedPath, "Runtime", "LonesomeCipher.Kickstart2D.Runtime.asmdef");
            string editorAsmdefPath = Path.Combine(pkg.resolvedPath, "Editor", "LonesomeCipher.Kickstart2D.Editor.asmdef");
            Assert.IsTrue(File.Exists(runtimeAsmdefPath), "Runtime asmdef missing.");
            Assert.IsTrue(File.Exists(editorAsmdefPath), "Editor asmdef missing.");

            string runtimeJson = File.ReadAllText(runtimeAsmdefPath);
            string editorJson = File.ReadAllText(editorAsmdefPath);

            Assert.IsFalse(
                runtimeJson.IndexOf("UnityEditor", StringComparison.OrdinalIgnoreCase) >= 0,
                "Runtime asmdef must never reference any UnityEditor assembly.");
            Assert.IsFalse(
                runtimeJson.Contains("\"Editor\""),
                "Runtime asmdef must not restrict includePlatforms to Editor.");
            Assert.IsTrue(
                editorJson.Contains("\"Editor\""),
                "Editor asmdef must restrict includePlatforms to Editor.");

            Assembly runtimeAssembly = typeof(KickstartPlayerController2D).Assembly;
            Assert.IsNull(
                runtimeAssembly.GetType("LonesomeCipher.Kickstart2D.Runtime.KickstartAudioResilience"),
                "KickstartAudioResilience must live in Samples~/StarterPlayground rather than Runtime/.");
        }

        [Test]
        public void PackageManifest_DeclaresSampleLicenseAndDependencies()
        {
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.lonesomecipherdev.kickstart2d/package.json");
            Assert.IsNotNull(pkg, "PackageInfo for com.lonesomecipherdev.kickstart2d must resolve.");
            Assert.AreEqual("1.0.1", pkg.version);

            string jsonPath = Path.Combine(pkg.resolvedPath, "package.json");
            Assert.IsTrue(File.Exists(jsonPath));
            string json = File.ReadAllText(jsonPath);

            Assert.IsTrue(json.Contains("\"license\": \"MIT\""), "package.json must declare license.");
            Assert.IsTrue(json.Contains("\"documentationUrl\":"), "package.json must declare documentationUrl.");
            Assert.IsTrue(json.Contains("\"changelogUrl\":"), "package.json must declare changelogUrl.");
            Assert.IsTrue(json.Contains("\"com.unity.2d.tilemap\""), "package.json must declare com.unity.2d.tilemap dependency.");
            Assert.IsTrue(json.Contains("\"com.unity.2d.sprite\""), "package.json must declare com.unity.2d.sprite dependency.");
            Assert.IsTrue(json.Contains("\"path\": \"Samples~/StarterPlayground\""), "package.json must expose StarterPlayground sample.");

            Assert.IsTrue(
                KickstartSampleLauncher.TryFindStarterSample(out Sample sample),
                "Sample.FindByPackage must find StarterPlayground sample.");
            Assert.IsFalse(string.IsNullOrEmpty(sample.displayName));
        }

        [Test]
        public void StarterPlayground_ImportsCleanlyWithZeroSceneOrAssetFindings()
        {
            Assert.IsTrue(KickstartSampleLauncher.OpenStarterPlayground(out string statusMessage), statusMessage);
            Assert.IsTrue(KickstartSampleLauncher.IsStarterPlaygroundImported());

            Scene scene = SceneManager.GetActiveScene();
            Assert.IsTrue(scene.IsValid() && scene.isLoaded);
            Assert.IsTrue(scene.path.EndsWith("StarterPlayground.unity", StringComparison.OrdinalIgnoreCase), scene.path);

            int missingScripts = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                }
            }
            Assert.AreEqual(0, missingScripts, "StarterPlayground.unity must have zero missing scripts.");

            ScanResult result = DiagnosticRunner.RunScan(ScanScope.ActiveScene, false);
            var sampleFindings = result.Findings
                .Where(f => string.IsNullOrEmpty(f.AssetPath) || f.AssetPath.StartsWith("Assets/Samples/", StringComparison.OrdinalIgnoreCase))
                .ToList();

            Assert.AreEqual(
                0,
                sampleFindings.Count,
                "StarterPlayground must produce 0 default-on 2D Doctor scene/sample-asset findings. Found: " +
                string.Join("; ", sampleFindings.Select(f => $"[{f.CheckId}] {f.Title}: {f.Evidence}")));
        }

        [Test]
        public void ResetStarterPlaygroundToCleanDefault_ReimportsPristineSampleAndClearsSceneFindings()
        {
            Assert.IsTrue(KickstartSampleLauncher.OpenStarterPlayground(out _));
            if (Camera.main != null)
            {
                Camera.main.orthographic = false;
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }

            Assert.IsTrue(
                KickstartSampleLauncher.ResetStarterPlaygroundToCleanDefault(out string resetStatus, confirmWithDialog: false),
                resetStatus);
            StringAssert.Contains("Re-initialized clean Starter Playground:", resetStatus);

            Scene resetScene = SceneManager.GetActiveScene();
            Assert.IsTrue(resetScene.IsValid() && resetScene.isLoaded);
            Assert.IsTrue(resetScene.path.EndsWith("StarterPlayground.unity", StringComparison.OrdinalIgnoreCase), resetScene.path);
            Assert.IsNotNull(Camera.main);
            Assert.IsTrue(Camera.main.orthographic, "Reset Starter Playground must restore Orthographic Main Camera.");

            var playerTagged = GameObject.FindGameObjectsWithTag("Player");
            Assert.AreEqual(1, playerTagged.Length, "Pristine Starter Playground must have only Player_HoodedRanger tagged Player.");
            Assert.AreEqual("Player_HoodedRanger", playerTagged[0].name);

            ScanResult res = DiagnosticRunner.RunScan(ScanScope.ActiveScene, false);
            var sampleFindings = res.Findings
                .Where(f => string.IsNullOrEmpty(f.AssetPath) || f.AssetPath.StartsWith("Assets/Samples/", StringComparison.OrdinalIgnoreCase))
                .ToList();
            Assert.AreEqual(0, sampleFindings.Count);
        }
    }
}
