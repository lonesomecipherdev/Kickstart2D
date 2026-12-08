# Changelog

All notable changes to **Kickstart2D** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.1] - 2026-12-08

### Fixed
- **2D Doctor (Project Scope):** Fixed a `MissingReferenceException` in `MissingScriptsCheck` (`Fix.Preview`) when scanning unloaded `.unity` scenes, which previously aborted `RenderDoctorIssues()` and hid Project-scope findings while keeping the `Passed Checks` foldout stale.
- **2D Doctor (Project Scope Fixes & UI Resilience):** Added safe unloaded-scene path resolution for `MissingScriptsCheck` fixes and guarded `BuildFindingCard` / `Fix.Preview` rendering so one faulty finding cannot blank the diagnostics list.

## [1.0.0] - 2026-12-05

### Added
- **Overview Tab:** Honest `Setup & Code Health` summary across Physics, Rendering, Code & Assets, and Scene Setup, live scene resource telemetry, and quick-jump actions.
- **2D Doctor Tab:** 26 deterministic Unity 6 2D checks covering legacy Input & `OnMouse*` blocking, `FixedUpdate()` frame-edge input loss, 2D Animator blend duration lag, Tilemap camera MSAA seams, URP `Sprite-Lit` without `Light2D`, `PlatformEffector2D`, frozen/disabled player controllers, obsolete 2D APIs, lifecycle typos, and buried triggers—plus Undo-safe 1-click fixes, read-only `Locate Script`, inline `How to fix` hints, PII-free `Copy Report`, and opt-in `Experimental & Tips`.
- **Asset Studio Tab:** PNG/JPG sprite & sheet importer with optional flat-background flood-fill removal, `ISpriteEditorDataProvider` re-slicing preserving `SpriteRect.spriteID`, and lossless in-place `AnimationClip` / `AnimatorController` builder.
- **Play-Mode Tweaks Tab:** `GlobalObjectId`-keyed Play-Mode tweak saver with Prefab Instance override support, non-dirtying `Test at Camera`, fixed-timestep Box2D Jump Arc preview, and 1-click `Fast Play Mode (Skip Domain Reload)` toggle with static-state readiness check.
- **Native Right-Click Menus:** `GameObject -> Kickstart2D` utilities (`Drop to Ground`, `Fit Collider to Sprite`, `Flatten 2D Drift`, `Snap to Grid`, `Multi-Align`, `Snag-Free Tilemap Grid`, and UI-safe 2D recipes).
- **Starter 4-Zone Playground (UPM Sample):** Opt-in `Samples~/StarterPlayground` with 1-click `Open Starter Playground` and `Reset to Clean Default`.
- **EditMode Test Suite:** Automated unit tests verifying deterministic checks, Undo-safe fixes, report sanitization, and clean sample pass rates.