using System;
using System.Collections.Generic;
using System.IO;
using LonesomeCipher.Kickstart2D.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace LonesomeCipher.Kickstart2D.Editor.Tests
{
    public class Kickstart2DDoctorTests
    {
        private const string TempAssetFolder = "Assets/__Kickstart2DDoctorTestTemp";

        private string _tempIgnorePath;
        private SimulationMode2D _origSimulationMode;

        private sealed class TypoSampleBehaviour : MonoBehaviour
        {
            private void update() { }
            private void onTriggerEnter2D(Collider2D other) { }
            private void Awake() { }
        }

        private sealed class DummyPlayerMovementScript : MonoBehaviour
        {
        }

        private sealed class DummyOnMouseBehaviour : MonoBehaviour
        {
            private void OnMouseDown() { }
        }

        private sealed class FakePersistentSafeCheck : IDiagnosticCheck
        {
            public string Id => "D2D-TEST-FAILSAFE";
            public string Title => "Test Persistent Safe Check";
            public string Category => ScanContext.CategoryPhysics;
            public Severity Severity => Severity.Error;
            public Confidence Confidence => Confidence.Deterministic;
            public bool DefaultEnabled => true;

            public int ApplyCalls { get; private set; }

            public IEnumerable<Finding> Run(ScanContext ctx)
            {
                yield return new Finding
                {
                    Id = "D2D-TEST-FAILSAFE::item",
                    CheckId = Id,
                    Title = Title,
                    Category = Category,
                    Severity = Severity,
                    Confidence = Confidence,
                    Evidence = "Intentional unresolvable finding for loop-guard test.",
                    IgnoreKey = "D2D-TEST-FAILSAFE::item",
                    Fix = new DelegateFix(
                        FixSafety.Safe,
                        f => "No-op fix that fails to clear finding.",
                        f =>
                        {
                            ApplyCalls++;
                            return true;
                        })
                };
            }
        }

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            _tempIgnorePath = Path.Combine(Path.GetTempPath(), $"kickstart2d_ignores_{Guid.NewGuid():N}.json");
            DiagnosticIgnoreStore.SetOverridePathForTests(_tempIgnorePath);
            _origSimulationMode = Physics2D.simulationMode;
        }

        [TearDown]
        public void TearDown()
        {
            Physics2D.simulationMode = _origSimulationMode;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            DiagnosticIgnoreStore.SetOverridePathForTests(null);
            if (!string.IsNullOrEmpty(_tempIgnorePath) && File.Exists(_tempIgnorePath))
            {
                File.Delete(_tempIgnorePath);
            }

            if (AssetDatabase.IsValidFolder(TempAssetFolder))
            {
                AssetDatabase.DeleteAsset(TempAssetFolder);
                AssetDatabase.Refresh();
            }
        }

        private void EnsureTempFolder()
        {
            if (!AssetDatabase.IsValidFolder(TempAssetFolder))
            {
                AssetDatabase.CreateFolder("Assets", "__Kickstart2DDoctorTestTemp");
            }
        }

        private GameObject CreateClean2DSceneSetup()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            var groundGo = new GameObject("Ground");
            groundGo.transform.position = Vector3.zero;
            var box = groundGo.AddComponent<BoxCollider2D>();
            box.size = new Vector2(10f, 1f);

            var playerGo = new GameObject("Player");
            playerGo.tag = "Player";
            playerGo.transform.position = new Vector3(0f, 1.5f, 0f);
            var rb = playerGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.simulated = true;
            playerGo.AddComponent<BoxCollider2D>();

            return playerGo;
        }

        [Test]
        public void Clean2DScene_YieldsZeroDefaultOnFindings()
        {
            CreateClean2DSceneSetup();

            ScanResult res = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            var sceneSpecificFindings = new List<Finding>();
            foreach (var f in res.Findings)
            {
                // Ignore any pre-existing user scripts in host project Assets/ during clean scene check
                if (f.CheckId == Obsolete2DApiCheck.CheckId ||
                    f.CheckId == LifecycleCapitalizationTypoCheck.CheckId ||
                    f.CheckId == InputHandlingMismatchCheck.CheckId && !string.IsNullOrEmpty(f.AssetPath))
                {
                    continue;
                }
                sceneSpecificFindings.Add(f);
            }

            Assert.IsEmpty(sceneSpecificFindings,
                "Expected 0 scene findings on a clean 2D setup, got: " +
                string.Join(", ", sceneSpecificFindings.ConvertAll(f => $"{f.CheckId}: {f.Evidence}")));
            Assert.GreaterOrEqual(res.ChecksRun.Count, 17);
        }

        [Test]
        public void CameraProjectionAndBehindCamera_FireAndSafeFixRevertsInOneUndo()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;

            var spriteGo = new GameObject("BackgroundSprite");
            spriteGo.AddComponent<SpriteRenderer>();
            spriteGo.transform.position = new Vector3(0f, 0f, -15f);
            spriteGo.transform.eulerAngles = new Vector3(20f, 15f, 45f);

            var effectorGo = new GameObject("OneWayPlatform");
            var effectorCol = effectorGo.AddComponent<BoxCollider2D>();
            effectorCol.usedByEffector = false;
            effectorGo.AddComponent<PlatformEffector2D>();

            // Also add a Review finding to confirm ApplySafeFixes leaves Review untouched
            var reviewGo = new GameObject("DisabledChar");
            reviewGo.tag = "Player";
            var reviewRb = reviewGo.AddComponent<Rigidbody2D>();
            reviewRb.simulated = false;

            ScanResult before = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.IsTrue(before.Findings.Exists(f => f.CheckId == MainCamera2DCheck.CheckId && f.FixSafety == FixSafety.Safe));
            Assert.IsTrue(before.Findings.Exists(f => f.CheckId == RendererBehindCameraCheck.CheckId && f.FixSafety == FixSafety.Safe));
            Assert.IsTrue(before.Findings.Exists(f => f.CheckId == PlatformEffectorColliderCheck.CheckId && f.FixSafety == FixSafety.Safe));
            Assert.IsTrue(before.Findings.Exists(f => f.CheckId == CharacterRigidbodyNotSimulatedCheck.CheckId && f.FixSafety == FixSafety.Review));

            ApplyBatchReport report = DiagnosticRunner.ApplySafeFixes(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.IsFalse(report.Blocked);
            Assert.LessOrEqual(report.PassesExecuted, 2);
            Assert.AreEqual(0, report.FailedCount);
            Assert.IsTrue(cam.orthographic);
            Assert.AreEqual(0.1f, cam.nearClipPlane, 0.001f);
            Assert.AreEqual(100f, cam.farClipPlane, 0.001f);
            Assert.AreEqual(0f, spriteGo.transform.position.z, 0.001f);
            Assert.AreEqual(0f, spriteGo.transform.eulerAngles.x, 0.1f);
            Assert.AreEqual(0f, spriteGo.transform.eulerAngles.y, 0.1f);
            Assert.AreEqual(45f, spriteGo.transform.eulerAngles.z, 0.1f);
            Assert.IsTrue(effectorCol.usedByEffector);

            // Review check must remain untouched
            Assert.IsFalse(reviewRb.simulated);
            Assert.IsTrue(report.UpdatedResult.Findings.Exists(f => f.CheckId == CharacterRigidbodyNotSimulatedCheck.CheckId));

            // Single Undo reverts the entire batch
            Undo.PerformUndo();
            Assert.IsFalse(cam.orthographic);
            Assert.AreEqual(-15f, spriteGo.transform.position.z, 0.001f);
            Assert.IsFalse(effectorCol.usedByEffector);
        }

        [Test]
        public void ApplySafeFixes_FlagsFixFailedWithoutLooping()
        {
            var persistentCheck = new FakePersistentSafeCheck();
            var checks = new IDiagnosticCheck[] { persistentCheck };

            ApplyBatchReport report = DiagnosticRunner.ApplySafeFixes(
                ScanScope.ActiveScene,
                includeExperimental: false,
                customChecks: checks,
                recordAsLast: false);

            Assert.IsFalse(report.Blocked);
            Assert.AreEqual(2, report.PassesExecuted);
            Assert.AreEqual(2, persistentCheck.ApplyCalls);
            Assert.AreEqual(1, report.FailedCount);
            Assert.AreEqual(1, report.UpdatedResult.Findings.Count);
            Assert.IsTrue(report.UpdatedResult.Findings[0].FixFailed);
            Assert.AreEqual("fix failed", report.UpdatedResult.Findings[0].FixFailureReason);
        }

        [Test]
        public void CodeChecks_MissingScript_BrokenRef_ObsoleteApi_AndLifecycleTypo_Fire()
        {
            EnsureTempFolder();

            // 1. Missing Script prefab
            string missingPrefabPath = $"{TempAssetFolder}/MissingScriptTest.prefab";
            string fullPrefabPath = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", missingPrefabPath);
            File.WriteAllText(fullPrefabPath,
@"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &100000
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: 400000}
  - component: {fileID: 11400000}
  m_Layer: 0
  m_Name: MissingScriptObj
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &400000
Transform:
  m_ObjectHideFlags: 0
  m_GameObject: {fileID: 100000}
  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}
  m_LocalPosition: {x: 0, y: 0, z: 0}
  m_LocalScale: {x: 1, y: 1, z: 1}
  m_Children: []
  m_Father: {fileID: 0}
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_GameObject: {fileID: 100000}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 0000000000000000000000000000dead, type: 3}
  m_Name:
  m_EditorClassIdentifier:
");
            AssetDatabase.ImportAsset(missingPrefabPath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(missingPrefabPath);
            Assert.NotNull(prefabAsset);
            PrefabUtility.InstantiatePrefab(prefabAsset, SceneManager.GetActiveScene());

            // 2. Broken serialized reference (create sprite asset, assign, delete asset)
            string texPath = $"{TempAssetFolder}/TempDeletedSprite.png";
            var tex = new Texture2D(16, 16);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", texPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.SaveAndReimport();
            Sprite loadedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(texPath);

            var brokenRefGo = new GameObject("BrokenRefSprite");
            var sr = brokenRefGo.AddComponent<SpriteRenderer>();
            sr.sprite = loadedSprite;
            AssetDatabase.DeleteAsset(texPath);

            // 3. Obsolete 2D API compiler message fixture
            var compilerMessages = new[]
            {
                new CompilerMessageRecord
                {
                    AssemblyPath = "Assembly-CSharp.dll",
                    File = "Assets/Scripts/FakeLegacyMover.cs",
                    Line = 42,
                    Message = "warning CS0618: 'Rigidbody2D.velocity' is obsolete: 'Use Rigidbody2D.linearVelocity instead.'",
                    IsWarning = true
                },
                new CompilerMessageRecord
                {
                    AssemblyPath = "Unity.Package.dll",
                    File = "Packages/com.some.pkg/Ignored.cs",
                    Line = 10,
                    Message = "warning CS0618: 'Rigidbody2D.velocity' is obsolete",
                    IsWarning = true
                }
            };

            ScanResult res = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: compilerMessages,
                recordAsLast: false);

            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == MissingScriptsCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == BrokenSerializedReferencesCheck.CheckId));

            var obsoleteFindings = res.Findings.FindAll(f => f.CheckId == Obsolete2DApiCheck.CheckId);
            Assert.AreEqual(1, obsoleteFindings.Count);
            Assert.AreEqual(42, obsoleteFindings[0].LineNumber);
            Assert.AreEqual("Assets/Scripts/FakeLegacyMover.cs", obsoleteFindings[0].AssetPath);
            Assert.AreEqual("Locate Script", obsoleteFindings[0].ActionLabel);
            StringAssert.Contains("(Line 42)", obsoleteFindings[0].Evidence);
            StringAssert.Contains("linearVelocity", obsoleteFindings[0].HowToFix);

            // 4. Lifecycle typo reflection verification
            var methods = typeof(TypoSampleBehaviour).GetMethods(
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.DeclaredOnly);
            var typoNames = new List<string>();
            foreach (var m in methods)
            {
                if (string.Equals(m.Name, "Update", StringComparison.OrdinalIgnoreCase) && !string.Equals(m.Name, "Update", StringComparison.Ordinal))
                    typoNames.Add(m.Name);
                if (string.Equals(m.Name, "OnTriggerEnter2D", StringComparison.OrdinalIgnoreCase) && !string.Equals(m.Name, "OnTriggerEnter2D", StringComparison.Ordinal))
                    typoNames.Add(m.Name);
            }
            CollectionAssert.AreEquivalent(new[] { "update", "onTriggerEnter2D" }, typoNames);
        }

        [Test]
        public void PhysicsUiAnimAndAssetChecks_FireOnKnownBadFixtures()
        {
            EnsureTempFolder();

            // D2D-PHYS-003: Mixed 2D & 3D (parent Rigidbody2D with child 3D BoxCollider)
            var mixedGo = new GameObject("MixedPhysics");
            mixedGo.AddComponent<Rigidbody2D>();
            var mixedChild = new GameObject("MixedChild3D");
            mixedChild.transform.SetParent(mixedGo.transform);
            mixedChild.AddComponent<BoxCollider>();

            // D2D-PHYS-004: Script simulation mode
            Physics2D.simulationMode = SimulationMode2D.Script;

            // D2D-PHYS-005: Player interpolation == None with Camera follow
            var playerGo = new GameObject("Hero");
            playerGo.tag = "Player";
            var rb = playerGo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.interpolation = RigidbodyInterpolation2D.None;
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<KickstartCameraFollow2D>();

            // D2D-RENDER-004: URP Sprite-Lit without Light2D
            var litGo = new GameObject("LitSprite");
            var litSr = litGo.AddComponent<SpriteRenderer>();
            Shader spriteLitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default") ?? Shader.Find("Sprites/Default");
            var litMat = new Material(spriteLitShader) { name = "Sprite-Lit-Test" };
            litSr.sharedMaterial = litMat;

            // D2D-UI-001: Interactive Canvas without EventSystem
            var canvasGo = new GameObject("Canvas");
            canvasGo.AddComponent<Canvas>();
            var btnGo = new GameObject("Button");
            btnGo.transform.SetParent(canvasGo.transform);
            btnGo.AddComponent<UnityEngine.UI.Button>();

            // D2D-ANIM-001: Null controller + missing parameter
            var nullAnimGo = new GameObject("EmptyAnimator");
            nullAnimGo.AddComponent<Animator>();

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath($"{TempAssetFolder}/TestCtrl.controller");
            var sm = ctrl.layers[0].stateMachine;
            var s1 = sm.AddState("Idle");
            var s2 = sm.AddState("Run");
            var tr = s1.AddTransition(s2);
            tr.AddCondition(AnimatorConditionMode.If, 0f, "MissingSpeedParam");

            var paramAnimGo = new GameObject("ParamAnimator");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("MissingSpeedParam"));
            paramAnimGo.AddComponent<Animator>().runtimeAnimatorController = ctrl;

            // D2D-ASSET-001: Mipmaps + mixed PPU
            string p1 = $"{TempAssetFolder}/Sprite16.png";
            string p2 = $"{TempAssetFolder}/Sprite100.png";
            var t1 = new Texture2D(16, 16);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", p1), t1.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", p2), t1.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t1);
            AssetDatabase.ImportAsset(p1);
            AssetDatabase.ImportAsset(p2);

            var imp1 = (TextureImporter)AssetImporter.GetAtPath(p1);
            imp1.textureType = TextureImporterType.Sprite;
            imp1.spritePixelsPerUnit = 16f;
            imp1.mipmapEnabled = true;
            imp1.SaveAndReimport();

            var imp2 = (TextureImporter)AssetImporter.GetAtPath(p2);
            imp2.textureType = TextureImporterType.Sprite;
            imp2.spritePixelsPerUnit = 100f;
            imp2.mipmapEnabled = false;
            imp2.SaveAndReimport();

            var sGo1 = new GameObject("S16");
            sGo1.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(p1);
            var sGo2 = new GameObject("S100");
            sGo2.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(p2);

            ScanResult res = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == Mixed2DAnd3DPhysicsCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == Physics2DScriptSimulationModeCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == PlayerInterpolationWithCameraFollowCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == Urp2DBlackSpritesCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == InteractiveCanvasWithoutEventSystemCheck.CheckId));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == AnimatorSetupCheck.CheckId && f.FixSafety == FixSafety.Review));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == AnimatorSetupCheck.CheckId && f.FixSafety == FixSafety.Manual));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == SpriteAssetSettingsCheck.CheckId && f.FixSafety == FixSafety.Review));
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == SpriteAssetSettingsCheck.CheckId && f.FixSafety == FixSafety.Manual));

            UnityEngine.Object.DestroyImmediate(litMat);
        }

        [Test]
        public void ExperimentalSpawnCheck_OptInOnly_AndIgnoreStoreSuppressesFindings()
        {
            var playerGo = CreateClean2DSceneSetup();

            // Off by default
            ScanResult defaultRes = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                spawnCheckPlayer: playerGo,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);
            Assert.IsFalse(defaultRes.Findings.Exists(f => f.CheckId == OptInSpawnDistanceCheck.CheckId));

            // Enabled with player assigned -> Info distance line
            ScanResult expRes = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: true,
                spawnCheckPlayer: playerGo,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Finding spawnFinding = expRes.Findings.Find(f => f.CheckId == OptInSpawnDistanceCheck.CheckId);
            Assert.NotNull(spawnFinding);
            Assert.AreEqual(Severity.Info, spawnFinding.Severity);
            Assert.AreEqual(Confidence.Heuristic, spawnFinding.Confidence);
            Assert.AreEqual(FixSafety.Manual, spawnFinding.FixSafety);
            StringAssert.Contains("starts 0.50u above 'Ground'", spawnFinding.Evidence);
            Assert.IsFalse(string.IsNullOrWhiteSpace(spawnFinding.HowToFix));

            // Ignore store suppresses finding cleanly
            DiagnosticIgnoreStore.AddIgnore(spawnFinding);
            ScanResult afterIgnore = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: true,
                spawnCheckPlayer: playerGo,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);
            Assert.IsFalse(afterIgnore.Findings.Exists(f => f.CheckId == OptInSpawnDistanceCheck.CheckId));
            Assert.GreaterOrEqual(afterIgnore.IgnoredCount, 1);
        }

        [Test]
        public void LegacyInputDirectiveSkip_UrpUnlitFix_AndHealthScoreCalculation_WorkCleanly()
        {
            // 1. Preprocessor guard check for #if ENABLE_LEGACY_INPUT_MANAGER
            const string sampleCode = @"
using UnityEngine;
public class SampleInputGuard : MonoBehaviour
{
    void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        float x = Input.GetAxisRaw(""Horizontal"");
#else
        var kb = UnityEngine.InputSystem.Keyboard.current;
#endif
        if (Input.GetKeyDown(KeyCode.Space)) { }
    }
}";
            var matches = InputHandlingMismatchCheck.FindLegacyInputLines(sampleCode);
            Assert.AreEqual(1, matches.Count, "Guarded #if ENABLE_LEGACY_INPUT_MANAGER Input call must be ignored.");
            StringAssert.Contains("Input.GetKeyDown", matches[0].matchText);

            // 2. URP 2D Sprite-Lit black sprite fix switches to Unlit/Sprites-Default with Undo
            CreateClean2DSceneSetup();
            var litGo = new GameObject("LitSpriteFixTest");
            var litSr = litGo.AddComponent<SpriteRenderer>();
            Shader litShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default") ?? Shader.Find("Sprites/Default");
            var litMat = new Material(litShader) { name = "Sprite-Lit-Test" };
            litSr.sharedMaterial = litMat;

            ScanResult scanBefore = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Finding litFinding = scanBefore.Findings.Find(f => f.CheckId == Urp2DBlackSpritesCheck.CheckId && f.TargetObject == litGo);
            Assert.NotNull(litFinding);
            Assert.NotNull(litFinding.Fix);
            Assert.AreEqual("Switch to Sprite-Unlit", litFinding.PrimaryFixButtonText);

            DiagnosticRunner.HealthSummary dirtyHealth = DiagnosticRunner.CalculateHealthSummary(scanBefore);
            Assert.LessOrEqual(dirtyHealth.OverallPercent, 95, "Health score must cap <= 95% whenever any active issue exists.");

            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(
                litFinding,
                ScanScope.ActiveScene,
                false,
                null,
                out _,
                out ScanResult scanAfter));

            Assert.AreNotEqual(litMat, litSr.sharedMaterial);
            Assert.IsFalse(scanAfter.Findings.Exists(f => f.CheckId == Urp2DBlackSpritesCheck.CheckId && f.TargetObject == litGo));

            Undo.PerformUndo();
            Assert.AreEqual(litMat, litSr.sharedMaterial);

            UnityEngine.Object.DestroyImmediate(litMat);
        }

        [Test]
        public void GroupedLegacyInputAndDeJargonedWindowUI_RenderCleanlyWithZeroSerialCodes()
        {
            var grouped = InputHandlingMismatchCheck.EvaluateScriptSources(new (string path, string text, UnityEngine.Object target)[]
            {
                ("Assets/Scripts/UnguardedA.cs",
                 "void Update() {\n  float x = Input.GetAxisRaw(\"Horizontal\");\n  if (Input.GetKeyDown(KeyCode.Space)) {}\n}",
                 null),
                ("Assets/Scripts/UnguardedB.cs",
                 "void Update() {\n  if (Input.GetMouseButtonDown(0)) {}\n}",
                 null),
                ("Assets/Scripts/GuardedC.cs",
                 "void Update() {\n#if ENABLE_LEGACY_INPUT_MANAGER\n  float y = Input.GetAxisRaw(\"Vertical\");\n#endif\n}",
                 null)
            });

            Assert.NotNull(grouped);
            Assert.AreEqual("Legacy Input Blocked by Project Settings (3 calls in 2 scripts)", grouped.Title);
            Assert.AreEqual("Locate Script", grouped.ActionLabel);
            StringAssert.Contains("How to fix:", grouped.HowToFix);
            Assert.AreEqual("Enable 'Both' Input Modes", grouped.PrimaryFixButtonText);
            Assert.AreEqual("Open Player Settings", grouped.SecondaryActionLabel);
            Assert.NotNull(grouped.RelatedLocations);
            Assert.AreEqual(3, grouped.RelatedLocations.Count);
            Assert.IsFalse(grouped.RelatedLocations.Exists(l => l.AssetPath.EndsWith("GuardedC.cs")));

            // Trigger real active-scene errors to inspect Overview + de-jargoned 2D Doctor window UI
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = false;

            var win = EditorWindow.GetWindow<Kickstart2DWindow>("Kickstart2D");
            try
            {
                win.position = new Rect(100f, 100f, 760f, 560f);
                DiagnosticRunner.RunScan(
                    ScanScope.ActiveScene,
                    includeExperimental: false,
                    overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                    recordAsLast: true);

                win.SwitchTab(Kickstart2DWindow.TabIndex.Overview);
                var root = win.rootVisualElement;
                var scoreLbl = root.Q<UnityEngine.UIElements.Label>("overview-health-score");
                var badgeLbl = root.Q<UnityEngine.UIElements.Label>("overview-health-badge");
                Assert.NotNull(scoreLbl);
                Assert.AreNotEqual("100%", scoreLbl.text);
                Assert.AreEqual("Action Required", badgeLbl.text);

                win.SwitchTab(Kickstart2DWindow.TabIndex.Doctor);
                var doctorPane = root.Q<UnityEngine.UIElements.VisualElement>("pane-doctor");
                foreach (var te in doctorPane.Query<UnityEngine.UIElements.TextElement>().ToList())
                {
                    string txt = te.text ?? string.Empty;
                    Assert.IsFalse(txt.Contains("D2D-"), $"UI leaked serial code: '{txt}'");
                    Assert.AreNotEqual("Deterministic", txt);
                    Assert.AreNotEqual("Heuristic", txt);
                    Assert.AreNotEqual("Manual", txt);
                }
            }
            finally
            {
                win.Close();
            }
        }

        [Test]
        public void MultipleUrpBlackSprites_GroupIntoOneCard_AndBatchSwitchUndoesCleanly()
        {
            CreateClean2DSceneSetup();
            Shader litShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default") ?? Shader.Find("Sprites/Default");
            var litMat = new Material(litShader) { name = "Sprite-Lit-BatchTest" };

            var goA = new GameObject("LitSpriteA");
            var srA = goA.AddComponent<SpriteRenderer>();
            srA.sharedMaterial = litMat;

            var goB = new GameObject("LitSpriteB");
            var srB = goB.AddComponent<SpriteRenderer>();
            srB.sharedMaterial = litMat;

            ScanResult before = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            var litFindings = before.Findings.FindAll(f => f.CheckId == Urp2DBlackSpritesCheck.CheckId);
            Assert.AreEqual(1, litFindings.Count, "2+ Sprite-Lit renderers without Light2D must group into ONE card.");
            Assert.AreEqual("Switch All (2) to Sprite-Unlit", litFindings[0].PrimaryFixButtonText);
            Assert.AreEqual("Select All", litFindings[0].SecondaryActionLabel);

            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(
                litFindings[0],
                ScanScope.ActiveScene,
                false,
                null,
                out _,
                out ScanResult after));

            Assert.IsFalse(after.Findings.Exists(f => f.CheckId == Urp2DBlackSpritesCheck.CheckId));
            Assert.AreNotEqual(litMat, srA.sharedMaterial);
            Assert.AreNotEqual(litMat, srB.sharedMaterial);

            Undo.PerformUndo();
            Assert.AreEqual(litMat, srA.sharedMaterial);
            Assert.AreEqual(litMat, srB.sharedMaterial);

            UnityEngine.Object.DestroyImmediate(litMat);
        }

        private sealed class UnguardedStaticSampleBehaviour : MonoBehaviour
        {
            public static int Score;
            public static event Action OnPlayerDied;
            public const int ConstantValue = 42;
            public static readonly int ReadOnlyValue = 7;

            public static void InvokeDied() => OnPlayerDied?.Invoke();
        }

        private sealed class GuardedStaticSampleBehaviour : MonoBehaviour
        {
            public static int CachedLives;

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            private static void ResetStaticState()
            {
                CachedLives = 0;
            }
        }

        [Test]
        public void CopyReport_OutputsPiiFreeMarkdown_AndFastPlayModeReadinessDetectsUnguardedStaticState()
        {
            // 1. Copy Report Markdown (Clean & Findings modes, zero absolute paths)
            CreateClean2DSceneSetup();
            ScanResult cleanScan = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            string cleanReport = DiagnosticRunner.BuildMarkdownReport(cleanScan);
            StringAssert.Contains("# Kickstart2D Diagnostic Report", cleanReport);
            StringAssert.Contains($"All {cleanScan.ChecksRun.Count} deterministic checks passed cleanly.", cleanReport);
            Assert.IsFalse(cleanReport.Contains("/Users/"));
            Assert.IsFalse(cleanReport.Contains("C:\\"));

            // With an active finding
            var compilerMessages = new[]
            {
                new CompilerMessageRecord
                {
                    AssemblyPath = "Assembly-CSharp.dll",
                    File = "Assets/Scripts/ReportFixture.cs",
                    Line = 19,
                    Message = "warning CS0618: 'Rigidbody2D.velocity' is obsolete",
                    IsWarning = true
                }
            };
            ScanResult dirtyScan = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: compilerMessages,
                recordAsLast: false);

            string dirtyReport = DiagnosticRunner.BuildMarkdownReport(dirtyScan);
            StringAssert.Contains("Obsolete 2D API (velocity)", dirtyReport);
            StringAssert.Contains("How to fix:", dirtyReport);
            Assert.IsFalse(dirtyReport.Contains("/Users/"));
            Assert.IsFalse(dirtyReport.Contains("C:\\"));

            // 2. D2D-CODE-005 Fast Play Mode Readiness check
            var check = new FastPlayModeReadinessCheck();
            Assert.AreEqual(FastPlayModeReadinessCheck.CheckId, check.Id);
            Assert.AreEqual(Severity.Info, check.Severity);
            Assert.IsFalse(check.DefaultEnabled, "D2D-CODE-005 must live opt-in under Experimental & Tips.");

            List<FastPlayModeReadinessCheck.StaticStateIssue> staticIssues = FastPlayModeReadinessCheck.EvaluateTypes(
                new[] { typeof(UnguardedStaticSampleBehaviour), typeof(GuardedStaticSampleBehaviour) },
                t => (null, $"Assets/Scripts/{t.Name}.cs"));

            Assert.AreEqual(1, staticIssues.Count);
            Assert.AreEqual(typeof(UnguardedStaticSampleBehaviour), staticIssues[0].TargetType);
            CollectionAssert.Contains(staticIssues[0].MemberNames, "Score");
            CollectionAssert.Contains(staticIssues[0].MemberNames, "OnPlayerDied");
            Assert.IsFalse(staticIssues[0].MemberNames.Contains("ConstantValue"));
            Assert.IsFalse(staticIssues[0].MemberNames.Contains("ReadOnlyValue"));

            // 3. Fast Play Mode toggle cleanly updates EditorSettings and restores
            bool origEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            EnterPlayModeOptions origOptions = EditorSettings.enterPlayModeOptions;
            try
            {
                DiagnosticRunner.SetFastPlayModeEnabled(true);
                Assert.IsTrue(DiagnosticRunner.IsFastPlayModeEnabled());
                DiagnosticRunner.SetFastPlayModeEnabled(false);
                Assert.IsFalse(DiagnosticRunner.IsFastPlayModeEnabled());
            }
            finally
            {
                EditorSettings.enterPlayModeOptionsEnabled = origEnabled;
                EditorSettings.enterPlayModeOptions = origOptions;
            }
        }

        [Test]
        public void MovementBlockerChecks_FreezeX_DisabledController_AndTimeScale_DetectAndFixCleanly()
        {
            var playerGo = CreateClean2DSceneSetup();
            var rb = playerGo.GetComponent<Rigidbody2D>();
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;

            var disabledController = playerGo.AddComponent<DummyPlayerMovementScript>();
            disabledController.enabled = false;

            Type playerInputType = Type.GetType("UnityEngine.InputSystem.PlayerInput, Unity.InputSystem");
            if (playerInputType != null)
            {
                Component piComp = playerGo.AddComponent(playerInputType);
                var actionsProp = playerInputType.GetProperty("actions");
                actionsProp?.SetValue(piComp, null, null);
            }

            ScanResult before = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Finding freezeFinding = before.Findings.Find(f => f.CheckId == PlayerMovementAxisFrozenCheck.CheckId && f.TargetObject == playerGo);
            Assert.NotNull(freezeFinding);
            Assert.AreEqual(Severity.Warning, freezeFinding.Severity);
            Assert.AreEqual("Unfreeze X", freezeFinding.PrimaryFixButtonText);
            StringAssert.Contains("Freeze Position X", freezeFinding.Evidence);
            StringAssert.Contains("How to fix:", freezeFinding.HowToFix);

            Finding disabledFinding = before.Findings.Find(
                f => f.CheckId == BrokenPlayerInputOrDisabledControllerCheck.CheckId &&
                     f.TargetObject == playerGo &&
                     f.Title.Contains("DummyPlayerMovementScript"));
            Assert.NotNull(disabledFinding);
            Assert.AreEqual(Severity.Error, disabledFinding.Severity);
            Assert.AreEqual("Enable Script", disabledFinding.PrimaryFixButtonText);

            if (playerInputType != null)
            {
                Finding playerInputFinding = before.Findings.Find(
                    f => f.CheckId == BrokenPlayerInputOrDisabledControllerCheck.CheckId &&
                         f.TargetObject == playerGo &&
                         f.Title == "PlayerInput Missing Actions Asset");
                Assert.NotNull(playerInputFinding);
                Assert.AreEqual(Severity.Error, playerInputFinding.Severity);
                Assert.AreEqual(FixSafety.Manual, playerInputFinding.FixSafety);
                StringAssert.Contains("InputActionAsset", playerInputFinding.HowToFix);
            }

            // Fix FreezePositionX and verify FreezeRotation is preserved + Undo works
            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(freezeFinding, ScanScope.ActiveScene, false, null, out _, out ScanResult afterUnfreeze));
            Assert.IsFalse(afterUnfreeze.Findings.Exists(f => f.CheckId == PlayerMovementAxisFrozenCheck.CheckId));
            Assert.IsTrue((rb.constraints & RigidbodyConstraints2D.FreezePositionX) == 0);
            Assert.IsTrue((rb.constraints & RigidbodyConstraints2D.FreezeRotation) != 0);

            Undo.PerformUndo();
            Assert.IsTrue((rb.constraints & RigidbodyConstraints2D.FreezePositionX) != 0);

            // Re-fetch and fix disabled controller with Undo verification
            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(disabledFinding, ScanScope.ActiveScene, false, null, out _, out ScanResult afterEnable));
            Assert.IsFalse(afterEnable.Findings.Exists(f => f.CheckId == BrokenPlayerInputOrDisabledControllerCheck.CheckId && f.Title.Contains("DummyPlayerMovementScript")));
            Assert.IsTrue(disabledController.enabled);

            Undo.PerformUndo();
            Assert.IsFalse(disabledController.enabled);

            // D2D-PHYS-007 Play Mode TimeScale = 0 evaluation helper
            float origTimeScale = Time.timeScale;
            try
            {
                Assert.IsEmpty(PlayModeTimeScaleFrozenCheck.EvaluateTimeScale(isPlaying: false, timeScale: 0f));
                Assert.IsEmpty(PlayModeTimeScaleFrozenCheck.EvaluateTimeScale(isPlaying: true, timeScale: 1f));
                List<Finding> pausedFindings = PlayModeTimeScaleFrozenCheck.EvaluateTimeScale(isPlaying: true, timeScale: 0f);
                Assert.AreEqual(1, pausedFindings.Count);
                Assert.AreEqual(PlayModeTimeScaleFrozenCheck.CheckId, pausedFindings[0].CheckId);
                Assert.AreEqual("Reset to 1.0x", pausedFindings[0].PrimaryFixButtonText);

                Time.timeScale = 0f;
                Assert.IsTrue(pausedFindings[0].Fix.Apply(pausedFindings[0]));
                Assert.AreEqual(1.0f, Time.timeScale, 0.001f);
            }
            finally
            {
                Time.timeScale = origTimeScale;
            }
        }

        [Test]
        public void FastPlayGroupedCard_StrictSortOrder_AndHonestHealthSummary_WorkCleanly()
        {
            // 1. D2D-CODE-005 groups multiple static scripts into ONE card
            List<FastPlayModeReadinessCheck.StaticStateIssue> staticIssues = FastPlayModeReadinessCheck.EvaluateTypes(
                new[] { typeof(UnguardedStaticSampleBehaviour), typeof(GuardedStaticSampleBehaviour) },
                t => (null, $"Assets/Scripts/{t.Name}.cs"));

            // Duplicate a second static entry to test multi-script grouping summary formatting
            staticIssues.Add(new FastPlayModeReadinessCheck.StaticStateIssue
            {
                TargetType = typeof(GuardedStaticSampleBehaviour),
                AssetPath = "Assets/Scripts/AnotherStaticHelper.cs",
                DisplayFileName = "AnotherStaticHelper.cs",
                LineNumber = 12,
                MemberNames = new List<string> { "Instance", "State" }
            });

            Finding groupedFastPlay = FastPlayModeReadinessCheck.BuildGroupedFinding(staticIssues);
            Assert.NotNull(groupedFastPlay);
            Assert.AreEqual("Static State May Persist Across Fast Play Mode (2 scripts)", groupedFastPlay.Title);
            StringAssert.Contains("UnguardedStaticSampleBehaviour.cs (2)", groupedFastPlay.Evidence);
            StringAssert.Contains("AnotherStaticHelper.cs (2)", groupedFastPlay.Evidence);
            StringAssert.Contains("SubsystemRegistration", groupedFastPlay.HowToFix);
            Assert.NotNull(groupedFastPlay.RelatedLocations);
            Assert.AreEqual(2, groupedFastPlay.RelatedLocations.Count);

            // 2. Strict finding sort order: Error -> Warning -> Info, Physics -> Rendering -> Code & Assets, Fixable -> Manual
            var unsorted = new List<Finding>
            {
                new Finding { Id = "tip", Severity = Severity.Info, Category = ScanContext.CategoryCodeAndAssets, Title = "Tip" },
                new Finding { Id = "code-err", Severity = Severity.Error, Category = ScanContext.CategoryCodeAndAssets, Title = "Code Error" },
                new Finding { Id = "phys-warn-man", Severity = Severity.Warning, Category = ScanContext.CategoryPhysics, Title = "Phys Warn Manual" },
                new Finding { Id = "phys-warn-fix", Severity = Severity.Warning, Category = ScanContext.CategoryPhysics, Title = "Phys Warn Fix", Fix = new DelegateFix(FixSafety.Safe, _ => "", _ => true) },
                new Finding { Id = "rend-err", Severity = Severity.Error, Category = ScanContext.CategoryRendering, Title = "Render Error" },
                new Finding { Id = "phys-err", Severity = Severity.Error, Category = ScanContext.CategoryPhysics, Title = "Phys Error" }
            };
            DiagnosticRunner.SortFindings(unsorted);
            CollectionAssert.AreEqual(
                new[] { "phys-err", "rend-err", "code-err", "phys-warn-fix", "phys-warn-man", "tip" },
                unsorted.ConvertAll(f => f.Id));

            // 3. Honest HealthSummary when ignoredCount > 0 and 0 active core errors/warnings
            var scanWithIgnores = new ScanResult { HasValidTarget = true, IgnoredCount = 3 };
            var coreCheck = new PlatformEffectorColliderCheck();
            var tipCheck = new ZDriftHintCheck();
            scanWithIgnores.ChecksRun.Add(coreCheck);
            scanWithIgnores.ChecksRun.Add(tipCheck);
            scanWithIgnores.PassedChecks.Add(coreCheck);

            DiagnosticRunner.HealthSummary ignoredSummary = DiagnosticRunner.CalculateHealthSummary(scanWithIgnores);
            Assert.AreEqual(100, ignoredSummary.OverallPercent);
            Assert.AreEqual("Healthy (3 Ignored)", ignoredSummary.StatusLabel);
            Assert.AreEqual("1 of 1 core checks run \u2022 3 ignored in 2D Doctor", ignoredSummary.SummaryText);
            Assert.AreEqual(3, ignoredSummary.IgnoredCount);

            // 4. Verify Refresh button & ignored banner at minimum 760x560 across all 4 tabs
            CreateClean2DSceneSetup();
            DiagnosticIgnoreStore.AddIgnore(new Finding
            {
                CheckId = "D2D-TEST",
                IgnoreKey = "TestKey",
                Title = "Test Ignore"
            });

            var win = EditorWindow.GetWindow<Kickstart2DWindow>("Kickstart2D");
            try
            {
                win.position = new Rect(100f, 100f, 760f, 560f);
                var tabs = new[]
                {
                    Kickstart2DWindow.TabIndex.Overview,
                    Kickstart2DWindow.TabIndex.Doctor,
                    Kickstart2DWindow.TabIndex.AssetStudio,
                    Kickstart2DWindow.TabIndex.PlayModeTweaks,
                    Kickstart2DWindow.TabIndex.QuickGuide
                };
                foreach (var tab in tabs)
                {
                    win.SwitchTab(tab);
                    var refreshBtn = win.rootVisualElement.Q<UnityEngine.UIElements.Button>("btn-refresh");
                    Assert.NotNull(refreshBtn);
                    Assert.AreEqual(DisplayStyle.Flex, refreshBtn.resolvedStyle.display);
                }

                win.SwitchTab(Kickstart2DWindow.TabIndex.Overview);
                Assert.IsTrue(
                    win.rootVisualElement.Query<UnityEngine.UIElements.Label>().ToList().Exists(l => l.text == "Setup & Code Health"),
                    "Overview hero card header must read 'Setup & Code Health'.");

                win.SwitchTab(Kickstart2DWindow.TabIndex.Doctor);
                var banner = win.rootVisualElement.Q<UnityEngine.UIElements.VisualElement>("doctor-ignored-banner");
                var bannerLbl = win.rootVisualElement.Q<UnityEngine.UIElements.Label>("doctor-ignored-banner-label");
                Assert.NotNull(banner);
                Assert.AreEqual(DisplayStyle.Flex, banner.resolvedStyle.display);
                StringAssert.Contains("currently ignored and hidden from scans.", bannerLbl.text);
            }
            finally
            {
                win.Close();
            }
        }

        [Test]
        public void ShipPassDiagnostics_OnMouse_AnimatorBlend_TilemapMsaa_AndFixedUpdateInput_WorkCleanly()
        {
            EnsureTempFolder();

            // 1. D2D-UI-002 OnMouseDown detection combined cleanly into grouped card
            Finding mouseCombined = InputHandlingMismatchCheck.EvaluateScriptSourcesAndTypes(
                Array.Empty<(string, string, UnityEngine.Object)>(),
                new (Type, string, string, UnityEngine.Object)[]
                {
                    (typeof(DummyOnMouseBehaviour),
                     "Assets/Scripts/ClickableTarget.cs",
                     "using UnityEngine;\npublic class DummyOnMouseBehaviour : MonoBehaviour {\n  private void OnMouseDown() { }\n}",
                     null)
                });
            Assert.NotNull(mouseCombined);
            StringAssert.Contains("Legacy Input & OnMouse* Blocked by Project Settings", mouseCombined.Title);
            Assert.AreEqual("Enable 'Both' Input Modes", mouseCombined.PrimaryFixButtonText);
            Assert.AreEqual(3, mouseCombined.LineNumber);

            // 2. D2D-CODE-006 FixedUpdate GetKeyDown detection (ignores Update() and comments)
            const string fixedUpdateSample = @"
using UnityEngine;
public class FixedInputSample : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) { }
    }

    private void FixedUpdate()
    {
        // Input.GetButtonDown(""Fire1"");
        /* if (Input.GetMouseButtonDown(0)) {} */
        if (Input.GetKeyDown(KeyCode.J)) { }
    }
}";
            List<Finding> fixedHits = FixedUpdateInputLossCheck.EvaluateScriptSources(new (string, string, UnityEngine.Object)[]
            {
                ("Assets/Scripts/FixedInputSample.cs", fixedUpdateSample, null)
            });
            Assert.AreEqual(1, fixedHits.Count);
            Assert.AreEqual(FixedUpdateInputLossCheck.CheckId, fixedHits[0].CheckId);
            Assert.AreEqual(14, fixedHits[0].LineNumber);
            StringAssert.Contains("GetKeyDown", fixedHits[0].Evidence);

            // 3. D2D-ANIM-002 2D sprite Animator non-zero blend duration detection + Undoable fix
            string spriteTexPath = $"{TempAssetFolder}/AnimSprite2D.png";
            var animTex = new Texture2D(16, 16);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", spriteTexPath), animTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(animTex);
            AssetDatabase.ImportAsset(spriteTexPath);
            var texImp = (TextureImporter)AssetImporter.GetAtPath(spriteTexPath);
            texImp.textureType = TextureImporterType.Sprite;
            texImp.SaveAndReimport();
            Sprite sp2D = AssetDatabase.LoadAssetAtPath<Sprite>(spriteTexPath);

            var spriteClip = new AnimationClip { name = "SpriteIdle" };
            var spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(
                spriteClip,
                spriteBinding,
                new[] { new ObjectReferenceKeyframe { time = 0f, value = sp2D } });
            AssetDatabase.CreateAsset(spriteClip, $"{TempAssetFolder}/SpriteIdle.anim");

            var ac = AnimatorController.CreateAnimatorControllerAtPath($"{TempAssetFolder}/Sprite2DCtrl.controller");
            var sm = ac.layers[0].stateMachine;
            var stA = sm.AddState("Idle");
            stA.motion = spriteClip;
            var stB = sm.AddState("Attack");
            stB.motion = spriteClip;
            AnimatorStateTransition trAB = stA.AddTransition(stB);
            trAB.hasExitTime = true;
            trAB.duration = 0.25f;

            var animGo = new GameObject("AnimatedSprite2D");
            animGo.AddComponent<SpriteRenderer>().sprite = sp2D;
            animGo.AddComponent<Animator>().runtimeAnimatorController = ac;

            // 4. D2D-RENDER-005 Tilemap Camera MSAA check + Undoable Safe fix
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.allowMSAA = true;

            var gridGo = new GameObject("Grid");
            var tileGo = new GameObject("Tilemap");
            tileGo.transform.SetParent(gridGo.transform);
            tileGo.AddComponent<UnityEngine.Tilemaps.Tilemap>();
            tileGo.AddComponent<UnityEngine.Tilemaps.TilemapRenderer>();

            ScanResult res = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Finding blendFinding = res.Findings.Find(f => f.CheckId == Animator2DBlendDurationCheck.CheckId && f.TargetObject == ac);
            Assert.NotNull(blendFinding);
            Assert.AreEqual("Zero 2D Blend Durations", blendFinding.PrimaryFixButtonText);

            Finding msaaFinding = res.Findings.Find(f => f.CheckId == TilemapCameraMsaaCheck.CheckId && f.TargetObject == camGo);
            Assert.NotNull(msaaFinding);
            Assert.AreEqual("Disable Camera MSAA", msaaFinding.PrimaryFixButtonText);
            Assert.AreEqual(FixSafety.Safe, msaaFinding.FixSafety);

            // Apply blend fix and verify duration == 0 while hasExitTime is preserved + Undo works
            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(blendFinding, ScanScope.ActiveScene, false, null, out _, out ScanResult afterBlendFix));
            Assert.AreEqual(0f, trAB.duration, 0.0001f);
            Assert.IsTrue(trAB.hasExitTime, "hasExitTime must remain untouched by Zero 2D Blend Durations.");
            Assert.IsFalse(afterBlendFix.Findings.Exists(f => f.CheckId == Animator2DBlendDurationCheck.CheckId && f.TargetObject == ac));

            Undo.PerformUndo();
            Assert.AreEqual(0.25f, trAB.duration, 0.001f);

            // Apply MSAA fix and verify Undo
            Assert.IsTrue(DiagnosticRunner.ApplySingleFix(msaaFinding, ScanScope.ActiveScene, false, null, out _, out ScanResult afterMsaaFix));
            Assert.IsFalse(cam.allowMSAA);
            Assert.IsFalse(afterMsaaFix.Findings.Exists(f => f.CheckId == TilemapCameraMsaaCheck.CheckId));

            Undo.PerformUndo();
            Assert.IsTrue(cam.allowMSAA);
        }

        [Test]
        public void PlayableLayoutTraps_Embedded_Void_BuriedTrigger_StretchedTip_AndDropToGround_WorkCleanly()
        {
            EnsureTempFolder();

            // 1. D2D-PHYS-009: Embedded player + Player over void
            var wallGo = new GameObject("SolidWall");
            wallGo.transform.position = Vector3.zero;
            var wallCol = wallGo.AddComponent<BoxCollider2D>();
            wallCol.size = new Vector2(4f, 4f);

            var embeddedPlayer = CreateClean2DSceneSetup();
            embeddedPlayer.name = "EmbeddedHero";
            embeddedPlayer.transform.position = Vector3.zero; // Embedded inside SolidWall!

            // D2D-PHYS-010: Trigger buried 100% inside SolidWall
            var buriedTriggerGo = new GameObject("BuriedSpikeTrigger");
            buriedTriggerGo.transform.position = Vector3.zero;
            var trigCol = buriedTriggerGo.AddComponent<BoxCollider2D>();
            trigCol.size = new Vector2(1f, 1f);
            trigCol.isTrigger = true;

            // D2D-PHYS-008: Dynamic RB2D fighting root Transform Animator clip
            var rootMoveClip = new AnimationClip { name = "RootMoveClip" };
            var curve = AnimationCurve.Linear(0f, 0f, 1f, 5f);
            rootMoveClip.SetCurve(string.Empty, typeof(Transform), "m_LocalPosition.x", curve);
            var rbAnimCtrl = AnimatorController.CreateAnimatorControllerAtPath($"{TempAssetFolder}/RbConflict.controller");
            rbAnimCtrl.layers[0].stateMachine.AddState("Move").motion = rootMoveClip;
            var conflictGo = new GameObject("AnimatedDynamicBody");
            conflictGo.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
            conflictGo.AddComponent<Animator>().runtimeAnimatorController = rbAnimCtrl;

            // D2D-RENDER-006 (Opt-In Tip): Stretched sprite > 16x16 vs 4x4 block ignored
            string bigTexPath = $"{TempAssetFolder}/BigSprite32.png";
            var bigTex = new Texture2D(32, 32);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", bigTexPath), bigTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(bigTex);
            AssetDatabase.ImportAsset(bigTexPath);
            var bigImp = (TextureImporter)AssetImporter.GetAtPath(bigTexPath);
            bigImp.textureType = TextureImporterType.Sprite;
            bigImp.SaveAndReimport();

            string tinyTexPath = $"{TempAssetFolder}/TinyBlock4.png";
            var tinyTex = new Texture2D(4, 4);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", tinyTexPath), tinyTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tinyTex);
            AssetDatabase.ImportAsset(tinyTexPath);
            var tinyImp = (TextureImporter)AssetImporter.GetAtPath(tinyTexPath);
            tinyImp.textureType = TextureImporterType.Sprite;
            tinyImp.SaveAndReimport();

            var stretchedBigGo = new GameObject("StretchedArtSprite");
            stretchedBigGo.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(bigTexPath);
            stretchedBigGo.transform.localScale = new Vector3(4f, 1f, 1f);

            var stretchedTinyGo = new GameObject("SolidBlock4x4");
            stretchedTinyGo.AddComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(tinyTexPath);
            stretchedTinyGo.transform.localScale = new Vector3(10f, 1f, 1f);

            ScanResult res = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: true,
                spawnCheckPlayer: embeddedPlayer,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == PlayerSpawnTrapCheck.CheckId && f.Title.Contains("Embedded")),
                "Expected D2D-PHYS-009 embedded player finding.");
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == BuriedTriggerColliderCheck.CheckId && f.TargetObject == buriedTriggerGo),
                "Expected D2D-PHYS-010 buried trigger finding.");
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == DynamicRigidbodyAnimatorConflictCheck.CheckId && f.TargetObject == conflictGo),
                "Expected D2D-PHYS-008 dynamic RB fighting Animator finding.");
            Assert.IsTrue(res.Findings.Exists(f => f.CheckId == StretchedSpriteScaleTipCheck.CheckId && f.TargetObject == stretchedBigGo),
                "Expected D2D-RENDER-006 stretched sprite finding on >8x8 sprite.");
            Assert.IsFalse(res.Findings.Exists(f => f.CheckId == StretchedSpriteScaleTipCheck.CheckId && f.TargetObject == stretchedTinyGo),
                "Expected D2D-RENDER-006 to skip <=8x8 solid-color block sprites.");

            // Test Void detection cleanly when embeddedPlayer moves far over void
            embeddedPlayer.transform.position = new Vector3(250f, 10f, 0f);
            Physics2D.SyncTransforms();
            ScanResult voidRes = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: false,
                spawnCheckPlayer: embeddedPlayer,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);
            Assert.IsTrue(voidRes.Findings.Exists(f => f.CheckId == PlayerSpawnTrapCheck.CheckId && f.Title.Contains("No Ground Beneath")),
                "Expected D2D-PHYS-009 over infinite void finding.");

            // Test Drop to Ground utility + 1-step Undo
            var floorGo = new GameObject("DropFloor");
            floorGo.transform.position = new Vector3(50f, 0f, 0f);
            var floorCol = floorGo.AddComponent<BoxCollider2D>();
            floorCol.size = new Vector2(10f, 2f); // Top edge is y = 1.0

            var floatingCrate = new GameObject("FloatingCrate");
            floatingCrate.transform.position = new Vector3(50f, 8f, 0f);
            var crateCol = floatingCrate.AddComponent<BoxCollider2D>();
            crateCol.size = new Vector2(1f, 2f); // Half-height = 1 -> center sits at y = 2.0 when flush on floor y = 1.0

            string dropStatus = KickstartEnvironmentBuilder.DropSelectionToGround(new[] { floatingCrate });
            StringAssert.Contains("Dropped 1 object onto 'DropFloor'", dropStatus);
            Assert.AreEqual(1.0f, crateCol.bounds.min.y, 0.005f, "Dropped object bottom bounds must rest flush on floor top.");
            Assert.AreEqual(2.0f, floatingCrate.transform.position.y, 0.005f);

            Undo.PerformUndo();
            Assert.AreEqual(8.0f, floatingCrate.transform.position.y, 0.005f, "Single Undo must restore Drop to Ground elevation.");
        }

        [Test]
        public void AllDefaultAndExperimentalFindings_ProvidePlainEnglishHints_AndZDriftGroupsCleanly()
        {
            var playerGo = CreateClean2DSceneSetup();

            var cloudA = new GameObject("Cloud_Cumulus_0");
            cloudA.AddComponent<SpriteRenderer>();
            cloudA.transform.position = new Vector3(0f, 3f, 3f);

            var cloudB = new GameObject("Cloud_Cumulus_2");
            cloudB.AddComponent<SpriteRenderer>();
            cloudB.transform.position = new Vector3(5f, 3f, -2f);

            // Re-run on dirty fixture set to verify every emitted finding across Default + Experimental has a non-empty hint
            var camGo = GameObject.Find("Main Camera");
            camGo.GetComponent<Camera>().orthographic = false;

            ScanResult expRes = DiagnosticRunner.RunScan(
                ScanScope.ActiveScene,
                includeExperimental: true,
                spawnCheckPlayer: playerGo,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.Greater(expRes.Findings.Count, 0);
            foreach (Finding f in expRes.Findings)
            {
                Assert.IsFalse(
                    string.IsNullOrWhiteSpace(f.HowToFix),
                    $"Finding [{f.CheckId}] '{f.Title}' is missing a plain-English HowToFix/Tip explanation.");
            }

            List<Finding> zFindings = expRes.Findings.FindAll(f => f.CheckId == ZDriftHintCheck.CheckId);
            Assert.AreEqual(1, zFindings.Count, "Multiple off-plane Z objects must group into ONE Z Drift tip card.");
            Assert.AreEqual("2D Objects Off the Z = 0 Plane (2 objects)", zFindings[0].Title);
            StringAssert.Contains("'Cloud_Cumulus_0' (Z = 3)", zFindings[0].Evidence);
            StringAssert.Contains("'Cloud_Cumulus_2' (Z = -2)", zFindings[0].Evidence);
            Assert.IsFalse(zFindings[0].Evidence.Contains("|z|"), "Raw math jargon (|z| > 0.01) must not appear.");
            Assert.NotNull(zFindings[0].TargetObjects);
            Assert.AreEqual(2, zFindings[0].TargetObjects.Length);
            StringAssert.StartsWith("Tip:", zFindings[0].HowToFix);
        }

        [Test]
        public void ProjectScope_FixPreviews_DoNotThrow_WhenSceneObjectsAreUnloaded()
        {
            ScanResult projectScan = DiagnosticRunner.RunScan(
                ScanScope.Project,
                includeExperimental: true,
                overrideCompilerMessages: Array.Empty<CompilerMessageRecord>(),
                recordAsLast: false);

            Assert.IsNotNull(projectScan);
            Assert.IsTrue(projectScan.HasValidTarget);
            foreach (Finding f in projectScan.Findings)
            {
                if (f.Fix != null)
                {
                    Assert.DoesNotThrow(
                        () => _ = f.Fix.Preview(f),
                        $"Fix.Preview threw for finding [{f.CheckId}] '{f.Title}'.");
                }
            }
        }
    }
}
