<p align="center">
  <a href="https://lonesomecipherdev.github.io/Kickstart2D/">
    <img src="https://raw.githubusercontent.com/lonesomecipherdev/Kickstart2D/gh-pages/assets/cover.png" alt="Kickstart2D" width="600" />
  </a>
</p>

<p align="center">
  A lightweight Unity 6 2D toolkit with 2D Doctor diagnostics &amp; Markdown reports, Fast Play Mode readiness, Asset Studio slicing &amp; lossless animations, persistent Play-Mode tweaks, and native 2D menus.
</p>

<p align="center">
  <a href="https://openupm.com/packages/com.lonesomecipherdev.kickstart2d/"><img src="https://img.shields.io/npm/v/com.lonesomecipherdev.kickstart2d?label=openupm&registry_uri=https://package.openupm.com" alt="OpenUPM" /></a>
  <img src="https://img.shields.io/badge/Unity-6000.0%2B-111111?logo=unity" alt="Unity 6" />
  <a href="LICENSE.md"><img src="https://img.shields.io/badge/License-MIT-6b8f71" alt="MIT License" /></a>
</p>

<p align="center">
  <a href="https://lonesomecipherdev.github.io/Kickstart2D/">Website</a> &middot;
  <a href="https://openupm.com/packages/com.lonesomecipherdev.kickstart2d/">OpenUPM</a> &middot;
  <a href="CHANGELOG.md">Changelog</a> &middot;
  <a href="https://github.com/lonesomecipherdev/Kickstart2D/issues">Issues</a>
</p>

---
---

## Install via Unity Package Manager (UPM)

1. Open **Window → Package Manager** in your Unity 6 project.
2. Click **`+`** in the top-left corner and choose **Install package from git URL…**
3. Paste:

```text
https://github.com/lonesomecipherdev/Kickstart2D.git
```

4. Open the toolkit via **Tools → Kickstart2D**.

> **Optional Starter Playground:** The authored 4-zone 2D test scene stays tucked inside `Samples~/` so installing the package never clutters your `Assets/` folder. Import or reset it anytime from **? Quick Guide** or **Tools → Kickstart2D → Open Starter Playground**.

---

## What's Included

### 1. Overview
- **Setup & Code Health:** Truthful core check score across *Physics*, *Rendering*, *Code & Assets*, and *Scene Setup*—explicitly surfacing ignored findings instead of hiding them behind a fake `100%`.
- **Live Scene & Resource Metrics:** Active SpriteRenderers, Dynamic `Rigidbody2D` vs. `Collider2D` counts, unique sprite materials, and scene sprite texture memory (or live FPS in Play Mode).

### 2. 2D Doctor (26 Deterministic Checks)
- **Unity 6 2D Pitfalls:** Catches silently blocked `OnMouse*` and legacy `Input.*` calls under New Input System Only (with 1-click **Enable 'Both' Input Modes**), `GetKeyDown` / `WasPressedThisFrame` dropped inside `FixedUpdate()`, 2D sprite Animator `0.25s` blend lag, Tilemap camera MSAA seam risk, URP `Sprite-Lit` without `Light2D`, `PlatformEffector2D` missing `usedByEffector`, frozen player axes, disabled controllers, obsolete Unity 6 APIs, lifecycle typos, and buried trigger hazards.
- **Strictly Read-Only on `.cs` Files:** Never modifies your scripts or hijacks your external IDE. **Locate Script** highlights the script inside Unity's Project window alongside exact line numbers and inline **How to fix** guidance.
- **1-Click `Copy Report`:** Copies a clean, PII-free Markdown diagnostic report (project-relative paths only) ready to paste into AI coding tools or GitHub Issues.
- **Experimental & Tips:** Opt-in hints (`Fast Play Mode` static-state readiness, spawn clearance, off-plane Z drift, stretched sprites) kept cleanly out of default scans and never auto-modified.

### 3. Asset Studio
- **Import & Background Keying:** Imports PNG/JPG sprites or sheets into your project with optional corner flood-fill removal for flat white/black backgrounds and hero-height PPU auto-scaling.
- **SpriteID-Preserving Re-Slice:** Uses `ISpriteEditorDataProvider` (`5×5`, `4×4`, `6×1`, or custom grids) so re-slicing never breaks existing clip references.
- **Lossless In-Place Animation Builder:** Rebuilds only the `m_Sprite` curve for `Idle`, `Run`, `Attack`, and `Jump` clips while preserving asset GUIDs, `loopTime`, `AnimationEvents`, and trailing frame hold.

### 4. Play-Mode Tweaks
- **Play-Mode Tweaks Saver:** Keyed by Unity's `GlobalObjectId` and stored in `SessionState`, applying live Play-Mode adjustments back in Edit Mode with proper Prefab Instance overrides and full Undo.
- **Non-Dirtying Test at Camera:** Places the player at your captured Scene View pivot on Play Mode entry without ever moving or dirtying your saved scene.
- **Box2D Jump Arc & Fast Play Mode:** Fixed-timestep (`Time.fixedDeltaTime`) reach/apex preview plus a 1-click **Fast Play Mode (Skip Domain Reload)** toggle paired with a live static-field safety readout.

### 5. Native Right-Click Menus (`GameObject → Kickstart2D`)
Zero floating Scene View clutter—daily 2D utilities live directly in Unity's Hierarchy/Context menus with full `Ctrl+Z` / `Cmd+Z` Undo:
- **Utilities:** `Drop to Ground`, `Fit Collider to Sprite` (no `isReadable` required), `Flatten 2D Drift`, `Snap to Grid`
- **Multi-Align (2+ objects):** `Align Bottom`, `Align Left`, `Align Center X`, `Distribute Horizontally`
- **2D Foundations & Recipes:** `Snag-Free Tilemap Grid (Composite)` and UI-safe `Solid Ground`, `One-Way Ledge`, `Hero`, and `Trigger Zone` recipes

---

## Safety & Architecture Guarantees

- **0 KB Build Overhead:** All windows, diagnostics, and menus compile strictly inside an `Editor`-only `.asmdef` and strip out automatically on build.
- **Read-Only on Code:** Zero writes to user `.cs` files and zero auto-moving of level art.
- **Full Undo Support:** Every 1-click scene fix and utility uses Unity's native `Undo` stack.
- **Zero Telemetry & Zero Dependencies:** Runs 100% locally with no network calls and no external packages beyond Unity's built-in 2D Sprite module.

---

## Contributing & Feedback

Found a Unity 6 2D edge case or false positive? Open an issue on GitHub—you can paste the output of **2D Doctor → Copy Report** directly into your bug report for quick reproduction.

## License

Released under the [MIT License](LICENSE.md).
