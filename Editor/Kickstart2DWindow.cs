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
    /// <summary>
    /// Master UI Toolkit Window for Kickstart2D (Overview, 2D Doctor, Asset Studio, Play-Mode Tweaks + ? Quick Guide).
    /// Lands cleanly on Overview with live deterministic diagnostics and quick workflow jumps.
    /// </summary>
    public partial class Kickstart2DWindow : EditorWindow
    {
        public enum TabIndex
        {
            Overview = 0,
            Doctor = 1,
            AssetStudio = 2,
            PlayModeTweaks = 3,
            QuickGuide = 4
        }

        private TabIndex _activeTab = TabIndex.Overview;

        // Navigation Elements & Icons (4 Focused Tabs + Quick Guide)
        private Button _tabBtnOverview;
        private Button _tabBtnDoctor;
        private Button _tabBtnAssetStudio;
        private Button _tabBtnKinematics;
        private Button _tabBtnGuide;
        private KickstartIcon _tabIconOverview;
        private KickstartIcon _tabIconDoctor;
        private KickstartIcon _tabIconAssetStudio;
        private KickstartIcon _tabIconKinematics;
        private VisualElement _tabBadgeDoctor;
        private Label _tabBadgeDoctorText;

        // Content Header & Bottom Toast Bar
        private Label _headerTitle;
        private Label _headerSubtitle;
        private Label _lblLastSynced;
        private Button _btnRefresh;
        private VisualElement _toastDot;
        private Label _toastMessage;
        private Label _toastSyncTime;
        private double _toastExpireTime = -1d;

        // Tab Content Panes
        private VisualElement _paneOverview;
        private VisualElement _paneDoctor;
        private VisualElement _paneAssetStudio;
        private VisualElement _paneKinematics;
        private VisualElement _paneGuide;

        // Overview Elements & State
        private Label _overviewHealthScore;
        private Label _overviewHealthBadge;
        private Label _overviewHealthSummary;
        private Label _overviewBarValPhysics;
        private VisualElement _overviewBarFillPhysics;
        private Label _overviewBarValRendering;
        private VisualElement _overviewBarFillRendering;
        private Label _overviewBarValCode;
        private VisualElement _overviewBarFillCode;
        private Label _overviewBarValSetup;
        private VisualElement _overviewBarFillSetup;
        private Button _overviewBtnOpenDoctor;
        private Button _overviewBtnRescan;
        private Label _overviewMetricSprites;
        private Label _overviewMetricSpritesSub;
        private Label _overviewMetricPhysics;
        private Label _overviewMetricPhysicsSub;
        private Label _overviewMetricMaterials;
        private Label _overviewMetricMaterialsSub;
        private Label _overviewMetricTexturesTitle;
        private Label _overviewMetricTextures;
        private Label _overviewMetricTexturesSub;
        private Button _overviewQuickDoctor;
        private Button _overviewQuickStudio;
        private Button _overviewQuickTweaks;
        private Button _overviewQuickPlayground;
        private double _nextPlayModeFpsTick = -1d;
        private float _smoothedPlayModeFps = 60f;

        // Quick Guide Elements
        private Button _guideBtnDoctorA;
        private Button _guideBtnStudio;
        private Button _guideBtnPhysics;
        private Button _guideBtnStarterPlayground;
        private Button _guideBtnResetPlayground;
        private Label _guideLblPlaygroundStatus;

        // Asset Studio Elements & State
        private ObjectField _studioFieldActiveAsset;
        private Button _studioBtnImportFile;
        private Button _studioPreset5x5;
        private Button _studioPreset4x4;
        private Button _studioPreset6x1;
        private Button _studioPresetSingle;
        private Toggle _studioToggleRemoveBg;
        private Toggle _studioToggleAutoScale;
        private VisualElement _studioSliceControls;
        private IntegerField _studioGridCols;
        private IntegerField _studioGridRows;
        private Button _studioBtnApplySlice;
        private VisualElement _studioManualPpuRow;
        private Button _studioPpu16;
        private Button _studioPpu32;
        private Button _studioPpu48;
        private Button _studioPpu64;
        private Label _studioAnimSummaryPill;
        private TextField _studioCharName;
        private Toggle _studioIdleEnabled;
        private ObjectField _studioIdleSheet;
        private Button _studioIdleImport;
        private IntegerField _studioIdleStart;
        private IntegerField _studioIdleEnd;
        private IntegerField _studioIdleFps;
        private FloatField _studioIdleSpeed;
        private Toggle _studioRunEnabled;
        private ObjectField _studioRunSheet;
        private Button _studioRunImport;
        private IntegerField _studioRunStart;
        private IntegerField _studioRunEnd;
        private IntegerField _studioRunFps;
        private FloatField _studioRunSpeed;
        private Toggle _studioAttackEnabled;
        private ObjectField _studioAttackSheet;
        private Button _studioAttackImport;
        private IntegerField _studioAttackStart;
        private IntegerField _studioAttackEnd;
        private IntegerField _studioAttackFps;
        private FloatField _studioAttackSpeed;
        private Toggle _studioJumpEnabled;
        private ObjectField _studioJumpSheet;
        private Button _studioJumpImport;
        private IntegerField _studioJumpStart;
        private IntegerField _studioJumpEnd;
        private IntegerField _studioJumpFps;
        private FloatField _studioJumpSpeed;
        private Button _studioBtnGenerateAnims;
        private ObjectField _studioFieldGeneratedCtrl;
        private Button _studioBtnClearCtrl;
        private Button _studioBtnApplySelected;
        private Button _studioBtnSavePrefab;
        private bool _isLoadingControllerIntoStudio;

        private bool _studioIsSingleMode = false;
        private int _studioCols = 5;
        private int _studioRows = 5;
        private int _studioManualPpu = 32;
        private bool _studioRemoveBg = true;
        private bool _studioAutoScaleHero = true;
        private string _studioActiveAssetPath = string.Empty;
        private Sprite[] _studioActiveFrames = Array.Empty<Sprite>();
        private AnimatorController _studioGeneratedController;
        private Sprite _studioIdleFirstSprite;

        // Play-Mode Tweaks Elements & State
        private VisualElement _statusPlayerIndicator;
        private Label _lblPlayerLinkedStatus;
        private Button _btnPingPlayer;
        private VisualElement _tweaksUnsavedBanner;
        private Slider _sliderTuneGravity;
        private Slider _sliderTuneSpeed;
        private Slider _sliderTuneJump;
        private Label _lblKinTarget;
        private Button _btnCaptureSnapshot;
        private Button _btnRestoreSnapshot;
        private Button _btnDiscardSnapshot;
        private Label _lblSnapshotInfo;
        private VisualElement _tweaksDiffList;
        private Toggle _toggleTestAtCamera;
        private Button _btnCaptureScenePivot;
        private Label _lblCapturedPivot;
        private Label _lblJumpArcSimMeta;
        private VisualElement _trajectoryCanvas;
        private Label _lblReadoutImpulse;
        private Label _lblReadoutApex;
        private Label _lblReadoutHangtime;
        private Label _matrixValDash;
        private Label _matrixValHurdle;
        private Label _lblFastPlayStatus;
        private Button _btnToggleFastPlay;
        private Label _lblFastPlaySafety;

        // 2D Doctor Elements
        private DropdownField _doctorScopeDropdown;
        private Button _btnRunDiagnostics;
        private Button _btnResolveAll;
        private Button _btnCopyReport;
        private Label _lblDoctorStatus;
        private Button _doctorBtnClearIgnores;
        private VisualElement _doctorIgnoredBanner;
        private Label _doctorIgnoredBannerLabel;
        private Button _doctorBtnRestoreIgnored;
        private Button _doctorFilterAll;
        private Button _doctorFilterPhysics;
        private Button _doctorFilterRendering;
        private Button _doctorFilterCode;
        private Toggle _doctorToggleExperimental;
        private VisualElement _doctorExperimentalDrawer;
        private ObjectField _doctorSpawnPlayerField;
        private VisualElement _containerDoctorIssues;
        private Foldout _doctorPassedFoldout;
        private VisualElement _doctorPassedList;

        private string _activeDoctorCategory = "All";
        private ScanScope _activeDoctorScope = ScanScope.ActiveScene;
        private readonly HashSet<string> _expandedPreviewFindingIds = new HashSet<string>(StringComparer.Ordinal);
        private bool _doctorEventsSubscribed;
        private bool _doctorRescanPending;
        private double _doctorRescanDueTime = -1d;
        private DiagnosticRunner.TimeSlicedScanJob _doctorActiveJob;
        private bool _spawnCheckPlayerManuallyCleared;

        // Traversal Telemetry Cache (Fixed-Timestep Box2D Simulation)
        private float _cachedSpeed = 8.5f;
        private float _cachedForce = 14.2f;
        private float _cachedGravScale = 3.6f;
        private float _cachedLinearDamping = 0f;
        private KickstartKinematicsCalculator.JumpArcSimulationResult _cachedSim;

        private bool _syncScheduled = false;
        private double _pendingSyncTime = -1;

        [MenuItem("Tools/Kickstart2D/Kickstart2D %#k", priority = 0)]
        [MenuItem("Window/Kickstart2D/Kickstart2D", priority = 2050)]
        public static void Open()
        {
            Kickstart2DWindow window = GetWindow<Kickstart2DWindow>("Kickstart2D");
            window.minSize = new Vector2(760f, 560f);
            window.Show();
        }

        private void OnEnable()
        {
            minSize = new Vector2(760f, 560f);
            SceneView.duringSceneGui += OnWindowSceneGUI;
            SubscribeWindowEvents();
            ScheduleDebouncedSync();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnWindowSceneGUI;
            UnsubscribeWindowEvents();
        }

        private void SubscribeWindowEvents()
        {
            if (_doctorEventsSubscribed) return;
            _doctorEventsSubscribed = true;

            Selection.selectionChanged += OnSelectionChanged;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
            Undo.postprocessModifications += OnUndoPostprocessModifications;
            ObjectChangeEvents.changesPublished += OnObjectChangesPublished;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChangedInEditMode;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += OnEditorUpdateTick;
        }

        private void UnsubscribeWindowEvents()
        {
            if (!_doctorEventsSubscribed) return;
            _doctorEventsSubscribed = false;

            Selection.selectionChanged -= OnSelectionChanged;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            Undo.postprocessModifications -= OnUndoPostprocessModifications;
            ObjectChangeEvents.changesPublished -= OnObjectChangesPublished;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChangedInEditMode;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.update -= OnEditorUpdateTick;
        }

        private void OnObjectChangesPublished(ref ObjectChangeEventStream stream)
        {
            if (DiagnosticRunner.IsInternalScanActive || Application.isPlaying) return;
            ScheduleDoctorRescan();
        }

        private UndoPropertyModification[] OnUndoPostprocessModifications(UndoPropertyModification[] modifications)
        {
            if (!DiagnosticRunner.IsInternalScanActive && !Application.isPlaying)
            {
                ScheduleDoctorRescan();
            }
            return modifications;
        }

        private void ScheduleDoctorRescan()
        {
            if (Application.isPlaying || _activeDoctorScope == ScanScope.Project) return;
            _doctorRescanPending = true;
            _doctorRescanDueTime = EditorApplication.timeSinceStartup + 0.25d;
        }

        private void OnSelectionChanged()
        {
            if (rootVisualElement == null) return;
            RefreshStudioControllerUIState();
            SyncKinematicsWithSceneSelection();
            ScheduleDebouncedSync();
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnUndoRedoPerformed()
        {
            if (rootVisualElement == null) return;
            ScheduleDebouncedSync();
            ScheduleDoctorRescan();
            SceneView.RepaintAll();
        }

        private void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            if (DiagnosticRunner.IsInternalScanActive) return;
            _spawnCheckPlayerManuallyCleared = false;
            TryAutoBindSpawnCheckPlayer();
            ScheduleDoctorRescan();
            ScheduleDebouncedSync();
        }

        private void OnActiveSceneChangedInEditMode(Scene current, Scene next)
        {
            if (DiagnosticRunner.IsInternalScanActive) return;
            _spawnCheckPlayerManuallyCleared = false;
            TryAutoBindSpawnCheckPlayer();
            ScheduleDoctorRescan();
            ScheduleDebouncedSync();
        }

        private void OnHierarchyChanged()
        {
            if (DiagnosticRunner.IsInternalScanActive) return;
            ScheduleDoctorRescan();
            ScheduleDebouncedSync();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _doctorRescanPending = false;
                _doctorActiveJob = null;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
            {
                ScheduleDoctorRescan();
            }

            SyncWithActiveScene();
            if (_activeTab == TabIndex.PlayModeTweaks) RefreshKinematicsTab();
        }

        public void ScheduleDebouncedSync()
        {
            _syncScheduled = true;
            _pendingSyncTime = EditorApplication.timeSinceStartup + 0.20d;
        }

        private void OnEditorUpdateTick()
        {
            if (this == null || rootVisualElement == null) return;

            double now = EditorApplication.timeSinceStartup;

            if (_toastExpireTime > 0d && now >= _toastExpireTime)
            {
                _toastExpireTime = -1d;
                _toastDot?.RemoveFromClassList("toast-dot-active");
                if (_toastMessage != null) _toastMessage.text = "Ready \u2022 Hover any control for details";
            }

            // Event-driven debounced + time-sliced 2D Doctor scan (paused in Play Mode, waits for mouse-up)
            if (!Application.isPlaying && _activeDoctorScope != ScanScope.Project)
            {
                if (_doctorActiveJob != null)
                {
                    if (_doctorActiveJob.Step(4.0))
                    {
                        _doctorActiveJob = null;
                        RefreshDoctorTab();
                        if (_activeTab == TabIndex.Overview) RefreshOverviewTab();
                        UpdateDoctorBadge();
                        Repaint();
                    }
                }
                else if (_doctorRescanPending && now >= _doctorRescanDueTime && GUIUtility.hotControl == 0)
                {
                    _doctorRescanPending = false;
                    var prefs = Kickstart2DUserPrefs.instance;
                    _doctorActiveJob = new DiagnosticRunner.TimeSlicedScanJob(
                        _activeDoctorScope,
                        prefs != null && prefs.IncludeExperimental,
                        prefs != null ? prefs.ResolveSpawnCheckPlayer() : null);
                }
            }

            if (Application.isPlaying && _activeTab == TabIndex.Overview && now >= _nextPlayModeFpsTick)
            {
                _nextPlayModeFpsTick = now + 0.25d;
                float dt = Time.unscaledDeltaTime;
                if (dt > 0.0001f)
                {
                    float instFps = Mathf.Clamp(1f / dt, 1f, 999f);
                    _smoothedPlayModeFps = Mathf.Lerp(_smoothedPlayModeFps, instFps, 0.35f);
                }
                UpdateOverviewPlayModeTelemetry();
            }

            if (_syncScheduled && now >= _pendingSyncTime)
            {
                _syncScheduled = false;
                _pendingSyncTime = -1;
                SyncWithActiveScene();
            }
        }

        public void SyncWithActiveScene(bool pingPlayer = false)
        {
            KickstartKinematicsCalculator.AuditCharacterKinematics();
            var trav = KickstartKinematicsCalculator.CurrentTraversal;

            if (_sliderTuneSpeed != null) _sliderTuneSpeed.SetValueWithoutNotify(trav.MoveSpeed);
            if (_sliderTuneJump != null) _sliderTuneJump.SetValueWithoutNotify(trav.JumpDistance);
            if (_sliderTuneGravity != null) _sliderTuneGravity.SetValueWithoutNotify(trav.GravityScale);

            if (_lblKinTarget != null)
            {
                _lblKinTarget.text = $"Target: '{trav.PlayerName}' ({trav.DetectionSource}) \u2022 Keyed by GlobalObjectId.";
            }

            UpdateKinematicReadouts();
            if (_activeTab == TabIndex.Overview)
            {
                RefreshOverviewTab();
            }
            if (_activeTab == TabIndex.PlayModeTweaks)
            {
                RefreshKinematicsTab();
            }
            if (_activeTab == TabIndex.QuickGuide)
            {
                RefreshQuickGuidePlaygroundButton();
            }

            UpdateDoctorBadge();
            UpdateSyncTimestampLabel();
            _trajectoryCanvas?.MarkDirtyRepaint();
            SceneView.RepaintAll();
        }

        public void ShowActionToast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toastExpireTime = EditorApplication.timeSinceStartup + 3.0d;
            _toastDot?.AddToClassList("toast-dot-active");
            if (_toastMessage != null) _toastMessage.text = message;
            UpdateSyncTimestampLabel();
        }

        private void UpdateSyncTimestampLabel()
        {
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            if (_lblLastSynced != null) _lblLastSynced.text = $"Last synced {stamp}";
            if (_toastSyncTime != null) _toastSyncTime.text = stamp;
        }

        public static void SyncWithActiveScene() => SyncActiveWindow();

        public static void SyncActiveWindow()
        {
            if (HasOpenInstances<Kickstart2DWindow>())
            {
                var win = GetWindow<Kickstart2DWindow>(null, false);
                if (win != null)
                {
                    win.SyncWithActiveScene();
                }
            }
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.Clear();

            VisualTreeAsset uxml = FindVisualTreeAsset();
            if (uxml == null)
            {
                Label errLbl = new Label("Fatal Error: Could not locate KickstartWindow.uxml in project or package.");
                errLbl.style.color = Color.red;
                errLbl.style.marginTop = 20;
                errLbl.style.marginLeft = 20;
                root.Add(errLbl);
                return;
            }

            uxml.CloneTree(root);

            StyleSheet uss = FindStyleSheet();
            if (uss != null)
            {
                root.styleSheets.Add(uss);
            }

            root.EnableInClassList("compact", position.width > 10f && position.width < 700f);
            root.UnregisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);
            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometryChanged);

            QueryElements(root);
            SetupNavigationIcons();
            SetupButtonIcons();
            RegisterCallbacks();
            root.RegisterCallback<DetachFromPanelEvent>(_ => UnsubscribeWindowEvents());

            if (_trajectoryCanvas != null)
            {
                _trajectoryCanvas.generateVisualContent += OnGenerateTrajectoryVisualContent;
                _trajectoryCanvas.RegisterCallback<GeometryChangedEvent>(_ => _trajectoryCanvas.MarkDirtyRepaint());
            }

            Kickstart2DSettings settings = Kickstart2DSettings.GetOrCreateSettings();
            if (settings != null)
            {
                if (_sliderTuneSpeed != null) _sliderTuneSpeed.SetValueWithoutNotify(settings.defaultMoveSpeed);
                if (_sliderTuneJump != null) _sliderTuneJump.SetValueWithoutNotify(settings.defaultJumpDistance);
                if (_sliderTuneGravity != null) _sliderTuneGravity.SetValueWithoutNotify(settings.defaultGravityScale);
            }

            if (!Application.isPlaying && _activeDoctorScope != ScanScope.Project)
            {
                TryAutoBindSpawnCheckPlayer();
                RunDoctorScanInternal(showToast: false);
            }
            SwitchTab(_activeTab);
            SyncWithActiveScene();
        }

        private VisualTreeAsset FindVisualTreeAsset()
        {
            string path = "Packages/com.lonesomecipherdev.kickstart2d/Editor/UI/KickstartWindow.uxml";
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            if (asset != null) return asset;

            string[] guids = AssetDatabase.FindAssets("KickstartWindow t:VisualTreeAsset");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return null;
        }

        private StyleSheet FindStyleSheet()
        {
            string path = "Packages/com.lonesomecipherdev.kickstart2d/Editor/UI/KickstartStyles.uss";
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            if (style != null) return style;

            string[] guids = AssetDatabase.FindAssets("KickstartStyles t:StyleSheet");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return null;
        }

        private void OnRootGeometryChanged(GeometryChangedEvent evt)
        {
            if (rootVisualElement == null || evt.newRect.width <= 10f) return;
            rootVisualElement.EnableInClassList("compact", evt.newRect.width < 700f);
        }

        private void QueryElements(VisualElement root)
        {
            var contentScroll = root.Q<ScrollView>("content-scroll");
            if (contentScroll != null)
            {
                contentScroll.mode = ScrollViewMode.Vertical;
                contentScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            }
            if (contentScroll != null && contentScroll.verticalScroller != null)
            {
                var vs = contentScroll.verticalScroller;
                HideScrollButton(vs.lowButton);
                HideScrollButton(vs.highButton);
                HideScrollButton(vs.Q("unity-low-button"));
                HideScrollButton(vs.Q("unity-high-button"));
            }

            // Navigation (4 Focused Tabs + Quick Guide)
            _tabBtnOverview = root.Q<Button>("tab-btn-overview");
            _tabBtnDoctor = root.Q<Button>("tab-btn-doctor");
            _tabBtnAssetStudio = root.Q<Button>("tab-btn-assetstudio");
            _tabBtnKinematics = root.Q<Button>("tab-btn-kinematics");
            _tabBtnGuide = root.Q<Button>("tab-btn-guide");
            _tabBadgeDoctor = root.Q<VisualElement>("tab-badge-doctor");
            _tabBadgeDoctorText = root.Q<Label>("tab-badge-doctor-text");

            // Header & Toast
            _headerTitle = root.Q<Label>("header-title");
            _headerSubtitle = root.Q<Label>("header-subtitle");
            _lblLastSynced = root.Q<Label>("lbl-last-synced");
            _btnRefresh = root.Q<Button>("btn-refresh");
            _toastDot = root.Q<VisualElement>("toast-dot");
            _toastMessage = root.Q<Label>("toast-message");
            _toastSyncTime = root.Q<Label>("toast-sync-time");

            // Panes
            _paneOverview = root.Q<VisualElement>("pane-overview");
            _paneDoctor = root.Q<VisualElement>("pane-doctor");
            _paneAssetStudio = root.Q<VisualElement>("pane-assetstudio");
            _paneKinematics = root.Q<VisualElement>("pane-kinematics");
            _paneGuide = root.Q<VisualElement>("pane-guide");

            // Overview Elements
            _overviewHealthScore = root.Q<Label>("overview-health-score");
            _overviewHealthBadge = root.Q<Label>("overview-health-badge");
            _overviewHealthSummary = root.Q<Label>("overview-health-summary");
            _overviewBarValPhysics = root.Q<Label>("overview-bar-val-physics");
            _overviewBarFillPhysics = root.Q<VisualElement>("overview-bar-fill-physics");
            _overviewBarValRendering = root.Q<Label>("overview-bar-val-rendering");
            _overviewBarFillRendering = root.Q<VisualElement>("overview-bar-fill-rendering");
            _overviewBarValCode = root.Q<Label>("overview-bar-val-code");
            _overviewBarFillCode = root.Q<VisualElement>("overview-bar-fill-code");
            _overviewBarValSetup = root.Q<Label>("overview-bar-val-setup");
            _overviewBarFillSetup = root.Q<VisualElement>("overview-bar-fill-setup");
            _overviewBtnOpenDoctor = root.Q<Button>("overview-btn-open-doctor");
            _overviewBtnRescan = root.Q<Button>("overview-btn-rescan");
            _overviewMetricSprites = root.Q<Label>("overview-metric-sprites");
            _overviewMetricSpritesSub = root.Q<Label>("overview-metric-sprites-sub");
            _overviewMetricPhysics = root.Q<Label>("overview-metric-physics");
            _overviewMetricPhysicsSub = root.Q<Label>("overview-metric-physics-sub");
            _overviewMetricMaterials = root.Q<Label>("overview-metric-materials");
            _overviewMetricMaterialsSub = root.Q<Label>("overview-metric-materials-sub");
            _overviewMetricTexturesTitle = root.Q<Label>("overview-metric-textures-title");
            _overviewMetricTextures = root.Q<Label>("overview-metric-textures");
            _overviewMetricTexturesSub = root.Q<Label>("overview-metric-textures-sub");
            _overviewQuickDoctor = root.Q<Button>("overview-quick-doctor");
            _overviewQuickStudio = root.Q<Button>("overview-quick-studio");
            _overviewQuickTweaks = root.Q<Button>("overview-quick-tweaks");
            _overviewQuickPlayground = root.Q<Button>("overview-quick-playground");

            // Quick Guide
            _guideBtnDoctorA = root.Q<Button>("guide-btn-doctor-a");
            _guideBtnStudio = root.Q<Button>("guide-btn-studio");
            _guideBtnPhysics = root.Q<Button>("guide-btn-physics");
            _guideBtnStarterPlayground = root.Q<Button>("guide-btn-starter-playground");
            _guideBtnResetPlayground = root.Q<Button>("guide-btn-reset-playground");
            _guideLblPlaygroundStatus = root.Q<Label>("guide-label-playground-status");
            RefreshQuickGuidePlaygroundButton();

            // Asset Studio Elements
            _studioFieldActiveAsset = ConfigureSpriteObjectField(root, "studio-field-active-asset", typeof(UnityEngine.Object));
            _studioBtnImportFile = root.Q<Button>("studio-btn-import-file");
            _studioPreset5x5 = root.Q<Button>("studio-preset-5x5");
            _studioPreset4x4 = root.Q<Button>("studio-preset-4x4");
            _studioPreset6x1 = root.Q<Button>("studio-preset-6x1");
            _studioPresetSingle = root.Q<Button>("studio-preset-single");
            _studioToggleRemoveBg = root.Q<Toggle>("studio-toggle-remove-bg");
            _studioToggleAutoScale = root.Q<Toggle>("studio-toggle-auto-scale");
            _studioSliceControls = root.Q<VisualElement>("studio-slice-controls");
            _studioGridCols = root.Q<IntegerField>("studio-grid-cols");
            _studioGridRows = root.Q<IntegerField>("studio-grid-rows");
            _studioBtnApplySlice = root.Q<Button>("studio-btn-apply-slice");
            _studioManualPpuRow = root.Q<VisualElement>("studio-manual-ppu-row");
            _studioPpu16 = root.Q<Button>("studio-ppu-16");
            _studioPpu32 = root.Q<Button>("studio-ppu-32");
            _studioPpu48 = root.Q<Button>("studio-ppu-48");
            _studioPpu64 = root.Q<Button>("studio-ppu-64");
            _studioAnimSummaryPill = root.Q<Label>("studio-anim-summary-pill");
            _studioCharName = root.Q<TextField>("studio-char-name");

            _studioIdleEnabled = root.Q<Toggle>("studio-anim-idle-enabled");
            _studioIdleSheet = ConfigureSpriteObjectField(root, "studio-anim-idle-sheet", typeof(Texture2D));
            _studioIdleImport = root.Q<Button>("studio-anim-idle-import");
            _studioIdleStart = root.Q<IntegerField>("studio-anim-idle-start");
            _studioIdleEnd = root.Q<IntegerField>("studio-anim-idle-end");
            _studioIdleFps = root.Q<IntegerField>("studio-anim-idle-fps");
            _studioIdleSpeed = root.Q<FloatField>("studio-anim-idle-speed");

            _studioRunEnabled = root.Q<Toggle>("studio-anim-run-enabled");
            _studioRunSheet = ConfigureSpriteObjectField(root, "studio-anim-run-sheet", typeof(Texture2D));
            _studioRunImport = root.Q<Button>("studio-anim-run-import");
            _studioRunStart = root.Q<IntegerField>("studio-anim-run-start");
            _studioRunEnd = root.Q<IntegerField>("studio-anim-run-end");
            _studioRunFps = root.Q<IntegerField>("studio-anim-run-fps");
            _studioRunSpeed = root.Q<FloatField>("studio-anim-run-speed");

            _studioAttackEnabled = root.Q<Toggle>("studio-anim-attack-enabled");
            _studioAttackSheet = ConfigureSpriteObjectField(root, "studio-anim-attack-sheet", typeof(Texture2D));
            _studioAttackImport = root.Q<Button>("studio-anim-attack-import");
            _studioAttackStart = root.Q<IntegerField>("studio-anim-attack-start");
            _studioAttackEnd = root.Q<IntegerField>("studio-anim-attack-end");
            _studioAttackFps = root.Q<IntegerField>("studio-anim-attack-fps");
            _studioAttackSpeed = root.Q<FloatField>("studio-anim-attack-speed");

            _studioJumpEnabled = root.Q<Toggle>("studio-anim-jump-enabled");
            _studioJumpSheet = ConfigureSpriteObjectField(root, "studio-anim-jump-sheet", typeof(Texture2D));
            _studioJumpImport = root.Q<Button>("studio-anim-jump-import");
            _studioJumpStart = root.Q<IntegerField>("studio-anim-jump-start");
            _studioJumpEnd = root.Q<IntegerField>("studio-anim-jump-end");
            _studioJumpFps = root.Q<IntegerField>("studio-anim-jump-fps");
            _studioJumpSpeed = root.Q<FloatField>("studio-anim-jump-speed");

            _studioBtnGenerateAnims = root.Q<Button>("studio-btn-generate-anims");
            _studioFieldGeneratedCtrl = ConfigureSpriteObjectField(root, "studio-field-generated-ctrl", typeof(RuntimeAnimatorController));
            _studioBtnClearCtrl = root.Q<Button>("studio-btn-clear-ctrl");
            _studioBtnApplySelected = root.Q<Button>("studio-btn-apply-selected");
            _studioBtnSavePrefab = root.Q<Button>("studio-btn-save-prefab");
            UpdateStudioImportControlsUI();
            RefreshStudioControllerUIState();

            // Play-Mode Tweaks Elements
            _statusPlayerIndicator = root.Q<VisualElement>("status-player-indicator");
            _lblPlayerLinkedStatus = root.Q<Label>("label-player-linked-status");
            _btnPingPlayer = root.Q<Button>("btn-ping-player");
            _tweaksUnsavedBanner = root.Q<VisualElement>("tweaks-unsaved-banner");
            _sliderTuneGravity = root.Q<Slider>("slider-tune-gravity");
            _sliderTuneSpeed = root.Q<Slider>("slider-tune-speed");
            _sliderTuneJump = root.Q<Slider>("slider-tune-jump");
            _lblKinTarget = root.Q<Label>("label-kinematics-target");
            _btnCaptureSnapshot = root.Q<Button>("btn-capture-snapshot");
            _btnRestoreSnapshot = root.Q<Button>("btn-restore-snapshot");
            _btnDiscardSnapshot = root.Q<Button>("btn-discard-snapshot");
            _lblSnapshotInfo = root.Q<Label>("label-snapshot-info");
            _tweaksDiffList = root.Q<VisualElement>("tweaks-diff-list");
            _toggleTestAtCamera = root.Q<Toggle>("toggle-test-at-camera");
            _btnCaptureScenePivot = root.Q<Button>("btn-capture-scene-pivot");
            _lblCapturedPivot = root.Q<Label>("label-captured-pivot");
            _lblJumpArcSimMeta = root.Q<Label>("label-jump-arc-sim-meta");
            _trajectoryCanvas = root.Q<VisualElement>("trajectory-canvas");
            _lblReadoutImpulse = root.Q<Label>("readout-impulse");
            _lblReadoutApex = root.Q<Label>("readout-apex");
            _lblReadoutHangtime = root.Q<Label>("readout-hangtime");
            _matrixValDash = root.Q<Label>("matrix-val-dash");
            _matrixValHurdle = root.Q<Label>("matrix-val-hurdle");
            _lblFastPlayStatus = root.Q<Label>("lbl-fast-play-status");
            _btnToggleFastPlay = root.Q<Button>("btn-toggle-fast-play");
            _lblFastPlaySafety = root.Q<Label>("lbl-fast-play-safety");

            if (_toggleTestAtCamera != null)
            {
                _toggleTestAtCamera.SetValueWithoutNotify(KickstartKinematicsCalculator.TestAtSceneCameraOnPlay);
            }
            RefreshTestAtCameraUI();
            RefreshFastPlayModeUI();

            // 2D Doctor Elements
            _doctorScopeDropdown = root.Q<DropdownField>("doctor-scope-dropdown");
            _btnRunDiagnostics = root.Q<Button>("btn-run-diagnostics");
            _btnResolveAll = root.Q<Button>("btn-resolve-all");
            _btnCopyReport = root.Q<Button>("btn-copy-report");
            _lblDoctorStatus = root.Q<Label>("label-doctor-status");
            _doctorBtnClearIgnores = root.Q<Button>("doctor-btn-clear-ignores");
            _doctorIgnoredBanner = root.Q<VisualElement>("doctor-ignored-banner");
            _doctorIgnoredBannerLabel = root.Q<Label>("doctor-ignored-banner-label");
            _doctorBtnRestoreIgnored = root.Q<Button>("doctor-btn-restore-ignored");
            _doctorFilterAll = root.Q<Button>("doctor-filter-all");
            _doctorFilterPhysics = root.Q<Button>("doctor-filter-physics");
            _doctorFilterRendering = root.Q<Button>("doctor-filter-rendering");
            _doctorFilterCode = root.Q<Button>("doctor-filter-code");
            _doctorToggleExperimental = root.Q<Toggle>("doctor-toggle-experimental");
            _doctorExperimentalDrawer = root.Q<VisualElement>("doctor-experimental-drawer");
            _doctorSpawnPlayerField = root.Q<ObjectField>("doctor-spawn-player-field");
            _containerDoctorIssues = root.Q<VisualElement>("container-doctor-issues");
            _doctorPassedFoldout = root.Q<Foldout>("doctor-passed-foldout");
            _doctorPassedList = root.Q<VisualElement>("doctor-passed-list");

            var prefs = Kickstart2DUserPrefs.instance;
            _activeDoctorScope = prefs != null ? prefs.LastScope : ScanScope.ActiveScene;
            if (_doctorScopeDropdown != null)
            {
                _doctorScopeDropdown.choices = new List<string> { "Active Scene", "Open Prefab", "Project" };
                _doctorScopeDropdown.SetValueWithoutNotify(ScopeToLabel(_activeDoctorScope));
            }
            if (_doctorToggleExperimental != null)
            {
                bool exp = prefs != null && prefs.IncludeExperimental;
                _doctorToggleExperimental.SetValueWithoutNotify(exp);
                if (_doctorExperimentalDrawer != null)
                {
                    _doctorExperimentalDrawer.style.display = exp ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            if (_doctorSpawnPlayerField != null)
            {
                _doctorSpawnPlayerField.objectType = typeof(GameObject);
                _doctorSpawnPlayerField.allowSceneObjects = true;
                TryAutoBindSpawnCheckPlayer();
                _doctorSpawnPlayerField.SetValueWithoutNotify(prefs != null ? prefs.ResolveSpawnCheckPlayer() : null);
            }
        }

        private void TryAutoBindSpawnCheckPlayer()
        {
            if (Application.isPlaying || _spawnCheckPlayerManuallyCleared) return;

            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid() || !active.isLoaded) return;

            var prefs = Kickstart2DUserPrefs.instance;
            if (prefs == null) return;

            GameObject existing = prefs.ResolveSpawnCheckPlayer();
            if (existing != null && existing.scene == active)
            {
                if (_doctorSpawnPlayerField != null && _doctorSpawnPlayerField.value != existing)
                {
                    _doctorSpawnPlayerField.SetValueWithoutNotify(existing);
                }
                return;
            }

            GameObject candidate = FindActiveScenePlayerCandidate(active);
            if (candidate == null) return;

            prefs.SetSpawnCheckPlayer(candidate);
            if (_doctorSpawnPlayerField != null)
            {
                _doctorSpawnPlayerField.SetValueWithoutNotify(candidate);
            }
        }

        private static GameObject FindActiveScenePlayerCandidate(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;

            GameObject[] roots = scene.GetRootGameObjects();
            var transforms = new List<Transform>(32);
            GameObject fallbackRigidbodyPlayer = null;
            GameObject fallbackTaggedPlayer = null;

            for (int r = 0; r < roots.Length; r++)
            {
                GameObject root = roots[r];
                if (root == null) continue;

                transforms.Clear();
                root.GetComponentsInChildren(false, transforms);
                for (int i = 0; i < transforms.Count; i++)
                {
                    GameObject go = transforms[i].gameObject;
                    if (go == null || !go.activeInHierarchy || !go.CompareTag("Player")) continue;

                    if (go.GetComponent<IKickstartPlayer>() != null)
                    {
                        return go;
                    }

                    if (fallbackRigidbodyPlayer == null && go.GetComponent<Rigidbody2D>() != null && go.GetComponent<Canvas>() == null)
                    {
                        fallbackRigidbodyPlayer = go;
                    }

                    if (fallbackTaggedPlayer == null)
                    {
                        fallbackTaggedPlayer = go;
                    }
                }
            }

            return fallbackRigidbodyPlayer ?? fallbackTaggedPlayer;
        }

        private static void HideScrollButton(VisualElement btn)
        {
            if (btn == null) return;
            btn.style.display = DisplayStyle.None;
            btn.style.visibility = Visibility.Hidden;
            btn.style.width = 0;
            btn.style.height = 0;
        }

        private void SetupNavigationIcons()
        {
            ReplaceNavTabIcon(_tabBtnOverview, ref _tabIconOverview, IconType.Overview);
            ReplaceNavTabIcon(_tabBtnDoctor, ref _tabIconDoctor, IconType.Doctor2D);
            ReplaceNavTabIcon(_tabBtnAssetStudio, ref _tabIconAssetStudio, IconType.SpriteAnimLab);
            ReplaceNavTabIcon(_tabBtnKinematics, ref _tabIconKinematics, IconType.KinematicsLab);
            UpdateTabIconTints();
        }

        private void ReplaceNavTabIcon(Button tabBtn, ref KickstartIcon iconField, IconType iconType)
        {
            if (tabBtn == null) return;
            var leftGroup = tabBtn.Q<VisualElement>(className: "tab-left-group");
            if (leftGroup == null) return;

            var oldImg = leftGroup.Q<Image>();
            if (oldImg != null) leftGroup.Remove(oldImg);

            var existingIcon = leftGroup.Q<KickstartIcon>();
            if (existingIcon != null) leftGroup.Remove(existingIcon);

            iconField = new KickstartIcon(iconType, new Color(0.612f, 0.639f, 0.686f, 1f));
            iconField.AddToClassList("tab-vector-icon");
            iconField.pickingMode = PickingMode.Ignore;
            leftGroup.Insert(0, iconField);

            var capturedIcon = iconField;
            tabBtn.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (tabBtn.ClassListContains("tab-button-active")) return;
                if (capturedIcon != null) capturedIcon.TintColor = Color.white;
            });
            tabBtn.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (tabBtn.ClassListContains("tab-button-active")) return;
                if (capturedIcon != null) capturedIcon.TintColor = new Color(0.612f, 0.639f, 0.686f, 1f);
            });
        }

        private void SetupButtonIcons()
        {
            Color sageTint = new Color(0.561f, 0.678f, 0.584f, 1f);
            ConfigureButtonWithVectorIcon(_btnRefresh, IconType.Refresh, "Refresh", sageTint);
        }

        private void ConfigureButtonWithVectorIcon(Button btn, IconType iconType, string labelText, Color iconTint)
        {
            if (btn == null) return;
            btn.text = string.Empty;
            btn.Clear();

            var icon = new KickstartIcon(iconType, iconTint);
            icon.AddToClassList("btn-vector-icon");
            icon.pickingMode = PickingMode.Ignore;

            var label = new Label(labelText);
            label.AddToClassList("btn-label");
            label.pickingMode = PickingMode.Ignore;

            btn.Add(icon);
            btn.Add(label);
        }

        private void UpdateTabIconTints()
        {
            Color inactive = new Color(0.612f, 0.639f, 0.686f, 1f);
            Color active = new Color(0.561f, 0.678f, 0.584f, 1f);

            if (_tabIconOverview != null) _tabIconOverview.TintColor = (_activeTab == TabIndex.Overview) ? active : inactive;
            if (_tabIconDoctor != null) _tabIconDoctor.TintColor = (_activeTab == TabIndex.Doctor) ? active : inactive;
            if (_tabIconAssetStudio != null) _tabIconAssetStudio.TintColor = (_activeTab == TabIndex.AssetStudio) ? active : inactive;
            if (_tabIconKinematics != null) _tabIconKinematics.TintColor = (_activeTab == TabIndex.PlayModeTweaks) ? active : inactive;
        }

        private static ObjectField ConfigureSpriteObjectField(VisualElement root, string name, Type objectType)
        {
            var field = root.Q<ObjectField>(name);
            if (field == null) return null;
            field.objectType = objectType;
            field.allowSceneObjects = false;
            return field;
        }

        private void RegisterCallbacks()
        {
            _tabBtnOverview?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.Overview));
            _tabBtnDoctor?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.Doctor));
            _tabBtnAssetStudio?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.AssetStudio));
            _tabBtnKinematics?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.PlayModeTweaks));
            _tabBtnGuide?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.QuickGuide));
            _btnRefresh?.RegisterCallback<ClickEvent>(_ => RefreshAuditAction());

            // Overview Callbacks
            _overviewBtnOpenDoctor?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.Doctor));
            _overviewBtnRescan?.RegisterCallback<ClickEvent>(_ => RunDoctorScanInternal(showToast: true));
            _overviewQuickDoctor?.RegisterCallback<ClickEvent>(_ =>
            {
                SwitchTab(TabIndex.Doctor);
                RunDoctorScanInternal(showToast: true);
            });
            _overviewQuickStudio?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.AssetStudio));
            _overviewQuickTweaks?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.PlayModeTweaks));
            _overviewQuickPlayground?.RegisterCallback<ClickEvent>(_ => LaunchStarterPlaygroundAction());

            // Quick Guide Callbacks
            _guideBtnDoctorA?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.Doctor));
            _guideBtnStudio?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.AssetStudio));
            _guideBtnPhysics?.RegisterCallback<ClickEvent>(_ => SwitchTab(TabIndex.PlayModeTweaks));
            _guideBtnStarterPlayground?.RegisterCallback<ClickEvent>(_ => LaunchStarterPlaygroundAction());
            _guideBtnResetPlayground?.RegisterCallback<ClickEvent>(_ => ResetStarterPlaygroundAction());

            // Asset Studio Callbacks
            _studioFieldActiveAsset?.RegisterValueChangedCallback(evt => RefreshAssetStudioFromObject(evt.newValue));
            _studioBtnImportFile?.RegisterCallback<ClickEvent>(_ => ImportFileIntoAssetStudioAction());
            _studioPreset5x5?.RegisterCallback<ClickEvent>(_ => SetStudioGridPreset(5, 5, false, "5\u00d75 (25 frames)"));
            _studioPreset4x4?.RegisterCallback<ClickEvent>(_ => SetStudioGridPreset(4, 4, false, "4\u00d74 (16 frames)"));
            _studioPreset6x1?.RegisterCallback<ClickEvent>(_ => SetStudioGridPreset(6, 1, false, "6\u00d71 (6 frames)"));
            _studioPresetSingle?.RegisterCallback<ClickEvent>(_ => SetStudioGridPreset(1, 1, true, "Single Sprite"));
            _studioToggleRemoveBg?.RegisterValueChangedCallback(evt => { _studioRemoveBg = evt.newValue; ShowActionToast(_studioRemoveBg ? "\u2713 Auto-Remove Solid Background enabled" : "Auto-Remove Solid Background disabled"); });
            _studioToggleAutoScale?.RegisterValueChangedCallback(evt => { _studioAutoScaleHero = evt.newValue; UpdateStudioImportControlsUI(); ShowActionToast(_studioAutoScaleHero ? "\u2713 Auto-Scale Hero Height (1.6u) enabled" : "Manual PPU scaling active"); });
            _studioGridCols?.RegisterValueChangedCallback(evt => { _studioCols = Mathf.Clamp(evt.newValue, 1, 64); _studioIsSingleMode = false; UpdateStudioImportControlsUI(); });
            _studioGridRows?.RegisterValueChangedCallback(evt => { _studioRows = Mathf.Clamp(evt.newValue, 1, 64); _studioIsSingleMode = false; UpdateStudioImportControlsUI(); });
            _studioPpu16?.RegisterCallback<ClickEvent>(_ => SetStudioManualPpu(16));
            _studioPpu32?.RegisterCallback<ClickEvent>(_ => SetStudioManualPpu(32));
            _studioPpu48?.RegisterCallback<ClickEvent>(_ => SetStudioManualPpu(48));
            _studioPpu64?.RegisterCallback<ClickEvent>(_ => SetStudioManualPpu(64));
            _studioBtnApplySlice?.RegisterCallback<ClickEvent>(_ => ApplySliceAndPpuActiveAssetAction());

            _studioIdleSheet?.RegisterValueChangedCallback(evt => OnStudioStateSheetChanged("Idle", evt.newValue as Texture2D, _studioIdleEnabled, _studioIdleStart, _studioIdleEnd, _studioIdleFps, _studioIdleSpeed));
            _studioRunSheet?.RegisterValueChangedCallback(evt => OnStudioStateSheetChanged("Run", evt.newValue as Texture2D, _studioRunEnabled, _studioRunStart, _studioRunEnd, _studioRunFps, _studioRunSpeed));
            _studioAttackSheet?.RegisterValueChangedCallback(evt => OnStudioStateSheetChanged("Attack", evt.newValue as Texture2D, _studioAttackEnabled, _studioAttackStart, _studioAttackEnd, _studioAttackFps, _studioAttackSpeed));
            _studioJumpSheet?.RegisterValueChangedCallback(evt => OnStudioStateSheetChanged("Jump", evt.newValue as Texture2D, _studioJumpEnabled, _studioJumpStart, _studioJumpEnd, _studioJumpFps, _studioJumpSpeed));

            _studioIdleImport?.RegisterCallback<ClickEvent>(_ => ImportStateSheetIntoRow("Idle", _studioIdleSheet, _studioIdleEnabled, _studioIdleStart, _studioIdleEnd, _studioIdleFps, _studioIdleSpeed));
            _studioRunImport?.RegisterCallback<ClickEvent>(_ => ImportStateSheetIntoRow("Run", _studioRunSheet, _studioRunEnabled, _studioRunStart, _studioRunEnd, _studioRunFps, _studioRunSpeed));
            _studioAttackImport?.RegisterCallback<ClickEvent>(_ => ImportStateSheetIntoRow("Attack", _studioAttackSheet, _studioAttackEnabled, _studioAttackStart, _studioAttackEnd, _studioAttackFps, _studioAttackSpeed));
            _studioJumpImport?.RegisterCallback<ClickEvent>(_ => ImportStateSheetIntoRow("Jump", _studioJumpSheet, _studioJumpEnabled, _studioJumpStart, _studioJumpEnd, _studioJumpFps, _studioJumpSpeed));

            RegisterStudioSpeedClamp(_studioIdleSpeed);
            RegisterStudioSpeedClamp(_studioRunSpeed);
            RegisterStudioSpeedClamp(_studioAttackSpeed);
            RegisterStudioSpeedClamp(_studioJumpSpeed);

            _studioBtnGenerateAnims?.RegisterCallback<ClickEvent>(_ => GenerateStudioAnimationsAction());
            _studioFieldGeneratedCtrl?.RegisterValueChangedCallback(evt => OnStudioActiveControllerChanged(evt.newValue as RuntimeAnimatorController));
            _studioBtnClearCtrl?.RegisterCallback<ClickEvent>(_ => ClearStudioActiveControllerAction());
            _studioBtnApplySelected?.RegisterCallback<ClickEvent>(_ => ApplyStudioAssetToSelectedSceneObjectAction());
            _studioBtnSavePrefab?.RegisterCallback<ClickEvent>(_ => SaveStudioCharacterPrefabAction());

            // Play-Mode Tweaks Callbacks
            _btnPingPlayer?.RegisterCallback<ClickEvent>(_ => PingActivePlayer(true));
            _sliderTuneSpeed?.RegisterValueChangedCallback(evt => ApplyLiveSpeed(evt.newValue));
            _sliderTuneJump?.RegisterValueChangedCallback(evt => ApplyLiveJump(evt.newValue));
            _sliderTuneGravity?.RegisterValueChangedCallback(evt => ApplyLiveGravity(evt.newValue));

            _btnCaptureSnapshot?.RegisterCallback<ClickEvent>(_ => CapturePlayModeSnapshotAction());
            _btnRestoreSnapshot?.RegisterCallback<ClickEvent>(_ => ApplySavedSnapshotAction());
            _btnDiscardSnapshot?.RegisterCallback<ClickEvent>(_ => DiscardSavedSnapshotAction());

            _toggleTestAtCamera?.RegisterValueChangedCallback(evt =>
            {
                KickstartKinematicsCalculator.TestAtSceneCameraOnPlay = evt.newValue;
                RefreshTestAtCameraUI();
                ShowActionToast(evt.newValue ? "\u2713 Test at Scene Camera on Play enabled (non-dirtying)" : "Test at Scene Camera on Play disabled");
            });
            _btnCaptureScenePivot?.RegisterCallback<ClickEvent>(_ => CaptureScenePivotAction());
            _btnToggleFastPlay?.RegisterCallback<ClickEvent>(_ => ToggleFastPlayModeAction());

            // 2D Doctor Callbacks
            _doctorScopeDropdown?.RegisterValueChangedCallback(evt =>
            {
                _activeDoctorScope = LabelToScope(evt.newValue);
                Kickstart2DUserPrefs.instance.LastScope = _activeDoctorScope;
                if (_activeDoctorScope != ScanScope.Project)
                {
                    RunDoctorScanInternal(showToast: false);
                }
                else
                {
                    RefreshDoctorTab();
                }
            });
            _btnRunDiagnostics?.RegisterCallback<ClickEvent>(_ => RunDiagnosticsAction());
            _btnResolveAll?.RegisterCallback<ClickEvent>(_ => ResolveAllAction());
            _btnCopyReport?.RegisterCallback<ClickEvent>(_ => CopyDiagnosticReportAction());
            _doctorBtnClearIgnores?.RegisterCallback<ClickEvent>(_ =>
            {
                DiagnosticIgnoreStore.ClearAll();
                RunDoctorScanInternal(showToast: false);
                ShowActionToast("\u2713 Cleared ignored findings");
            });
            _doctorBtnRestoreIgnored?.RegisterCallback<ClickEvent>(_ =>
            {
                DiagnosticIgnoreStore.ClearAll();
                RunDoctorScanInternal(showToast: false);
                ShowActionToast("\u2713 Restored all ignored findings");
            });
            _doctorFilterAll?.RegisterCallback<ClickEvent>(_ => SetDoctorFilter("All"));
            _doctorFilterPhysics?.RegisterCallback<ClickEvent>(_ => SetDoctorFilter(ScanContext.CategoryPhysics));
            _doctorFilterRendering?.RegisterCallback<ClickEvent>(_ => SetDoctorFilter(ScanContext.CategoryRendering));
            _doctorFilterCode?.RegisterCallback<ClickEvent>(_ => SetDoctorFilter(ScanContext.CategoryCodeAndAssets));
            _doctorToggleExperimental?.RegisterValueChangedCallback(evt =>
            {
                Kickstart2DUserPrefs.instance.IncludeExperimental = evt.newValue;
                if (evt.newValue)
                {
                    TryAutoBindSpawnCheckPlayer();
                }
                if (_doctorExperimentalDrawer != null)
                {
                    _doctorExperimentalDrawer.style.display = evt.newValue ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (_activeDoctorScope != ScanScope.Project)
                {
                    RunDoctorScanInternal(showToast: false);
                }
            });
            _doctorSpawnPlayerField?.RegisterValueChangedCallback(evt =>
            {
                var chosen = evt.newValue as GameObject;
                _spawnCheckPlayerManuallyCleared = chosen == null;
                Kickstart2DUserPrefs.instance.SetSpawnCheckPlayer(chosen);
                if (Kickstart2DUserPrefs.instance.IncludeExperimental && _activeDoctorScope == ScanScope.ActiveScene)
                {
                    RunDoctorScanInternal(showToast: false);
                }
            });
        }

        public void SwitchTab(TabIndex tab)
        {
            _activeTab = tab;

            _tabBtnOverview?.RemoveFromClassList("tab-button-active");
            _tabBtnDoctor?.RemoveFromClassList("tab-button-active");
            _tabBtnAssetStudio?.RemoveFromClassList("tab-button-active");
            _tabBtnKinematics?.RemoveFromClassList("tab-button-active");
            _tabBtnGuide?.RemoveFromClassList("tab-button-active");

            _paneOverview?.AddToClassList("tab-pane-hidden");
            _paneDoctor?.AddToClassList("tab-pane-hidden");
            _paneAssetStudio?.AddToClassList("tab-pane-hidden");
            _paneKinematics?.AddToClassList("tab-pane-hidden");
            _paneGuide?.AddToClassList("tab-pane-hidden");

            switch (tab)
            {
                case TabIndex.Overview:
                    _tabBtnOverview?.AddToClassList("tab-button-active");
                    _paneOverview?.RemoveFromClassList("tab-pane-hidden");
                    if (_headerTitle != null) _headerTitle.text = "Overview";
                    if (_headerSubtitle != null) _headerSubtitle.text = "Live project health, active 2D scene metrics, and quick jump workflows.";
                    if (!DiagnosticRunner.HasScannedAtLeastOnce && !Application.isPlaying && _activeDoctorScope != ScanScope.Project)
                    {
                        RunDoctorScanInternal(showToast: false);
                    }
                    RefreshOverviewTab();
                    break;

                case TabIndex.Doctor:
                    _tabBtnDoctor?.AddToClassList("tab-button-active");
                    _paneDoctor?.RemoveFromClassList("tab-pane-hidden");
                    if (_headerTitle != null) _headerTitle.text = "2D Doctor";
                    if (_headerSubtitle != null) _headerSubtitle.text = "Catch and fix common Unity 6 2D scene, input, physics, and script issues.";
                    if (!DiagnosticRunner.HasScannedAtLeastOnce && !Application.isPlaying && _activeDoctorScope != ScanScope.Project)
                    {
                        RunDoctorScanInternal(showToast: false);
                    }
                    else
                    {
                        RefreshDoctorTab();
                    }
                    break;

                case TabIndex.AssetStudio:
                    _tabBtnAssetStudio?.AddToClassList("tab-button-active");
                    _paneAssetStudio?.RemoveFromClassList("tab-pane-hidden");
                    if (_headerTitle != null) _headerTitle.text = "Asset Studio";
                    if (_headerSubtitle != null) _headerSubtitle.text = "Import sprites or sheets, remove solid backgrounds, and edit character animations in-place.";
                    UpdateStudioImportControlsUI();
                    RefreshStudioControllerUIState();
                    break;

                case TabIndex.PlayModeTweaks:
                    _tabBtnKinematics?.AddToClassList("tab-button-active");
                    _paneKinematics?.RemoveFromClassList("tab-pane-hidden");
                    if (_headerTitle != null) _headerTitle.text = "Play-Mode Tweaks";
                    if (_headerSubtitle != null) _headerSubtitle.text = "GlobalObjectId-keyed tweak saver, non-dirtying Test at Camera, and exact Box2D Jump Arc.";
                    RefreshKinematicsTab();
                    _trajectoryCanvas?.MarkDirtyRepaint();
                    break;

                case TabIndex.QuickGuide:
                    _tabBtnGuide?.AddToClassList("tab-button-active");
                    _paneGuide?.RemoveFromClassList("tab-pane-hidden");
                    if (_headerTitle != null) _headerTitle.text = "Quick Guide";
                    if (_headerSubtitle != null) _headerSubtitle.text = "Overview of Kickstart2D tabs, GameObject right-click utilities, and the Starter Playground sample.";
                    RefreshQuickGuidePlaygroundButton();
                    break;
            }

            UpdateDoctorBadge();
            UpdateTabIconTints();
            SceneView.RepaintAll();
        }

        public void RefreshAuditAction()
        {
            RunDoctorScanInternal(showToast: false);
            SyncWithActiveScene();
            RefreshCurrentTab();
            UpdateSyncTimestampLabel();

            var res = DiagnosticRunner.LastResult;
            int issues = res != null ? (res.ErrorCount + res.WarningCount) : 0;
            ShowActionToast($"\u2713 Refreshed: {issues} error/warning finding{(issues == 1 ? "" : "s")} ({DateTime.Now:HH:mm:ss})");
        }

        private void RefreshCurrentTab()
        {
            switch (_activeTab)
            {
                case TabIndex.Overview:
                    RefreshOverviewTab();
                    break;
                case TabIndex.Doctor:
                    RefreshDoctorTab();
                    break;
                case TabIndex.AssetStudio:
                    UpdateStudioImportControlsUI();
                    RefreshStudioControllerUIState();
                    break;
                case TabIndex.PlayModeTweaks:
                    RefreshKinematicsTab();
                    break;
                case TabIndex.QuickGuide:
                    RefreshQuickGuidePlaygroundButton();
                    break;
            }
            UpdateDoctorBadge();
            UpdateTabIconTints();
            SceneView.RepaintAll();
        }

    }
}
