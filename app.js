(function () {
  'use strict';

  /* =====================================================================
     1. AUTO-SWAP REAL UNITY SCREENSHOTS (CACHE-SAFE)
     ===================================================================== */
  const realShots = document.querySelectorAll('.real-shot');
  realShots.forEach(img => {
    const fallback = img.nextElementSibling;
    const showReal = () => {
      img.classList.remove('hidden');
      if (fallback) fallback.classList.add('hidden');
    };
    const showFallback = () => {
      img.classList.add('hidden');
      if (fallback) fallback.classList.remove('hidden');
    };
    if (img.complete && img.naturalWidth > 0) {
      showReal();
    } else {
      img.addEventListener('load', showReal);
      img.addEventListener('error', showFallback);
    }
  });

  /* =====================================================================
     2. FEATURE SHOWCASE SWITCHER
     ===================================================================== */
  const featureData = {
    overview: {
      tag: 'Live Telemetry • Honest Scoring',
      title: 'Instant setup health & live 2D scene metrics',
      desc: "See your project's real technical health at a glance—backed by 26 deterministic Unity 6 checks, transparent ignored-issue tracking, and live scene telemetry.",
      frameLabel: 'Kickstart2D — Overview',
      bullets: [
        ['Honest Setup & Code Health:', 'Breaks down core checks across Physics, Rendering, Code & Assets, and Scene Setup—never hiding muted findings behind a fake 100%.'],
        ['Live Scene Metrics:', 'Tracks active SpriteRenderers, Dynamic Rigidbody2Ds vs. Colliders, unique sprite materials, and scene texture memory (or live FPS in Play Mode).'],
        ['1-Click Quick Jumps:', 'Jump straight into 2D Doctor, Asset Studio, Play-Mode Tweaks, or the Starter 4-Zone Playground.']
      ]
    },
    doctor: {
      tag: '26 Deterministic Checks • Read-Only on .cs',
      title: 'Catch 26 real Unity 6 2D bugs without noise',
      desc: 'Deterministic scene, prefab, project, and read-only C# diagnostics with 1-click Undo-safe fixes, inline How to fix hints, and clean Markdown reports.',
      frameLabel: 'Kickstart2D — 2D Doctor',
      bullets: [
        ['Real Unity 6 2D Catches:', 'Catches silently blocked OnMouse* and legacy Input calls, GetKeyDown inside FixedUpdate(), 2D Animator 0.25s blend lag, Tilemap MSAA seams, and URP Sprite-Lit without Light2D.'],
        ['Read-Only on Code:', 'Never edits .cs files or opens external editors—Locate Script highlights the exact file in Unity with line numbers and clear fix guidance.'],
        ['1-Click Copy Report:', 'Exports a clean, relative-path Markdown summary for debugging, AI tools, or GitHub bug reports in one click.']
      ]
    },
    assets: {
      tag: 'SpriteID-Preserving • Lossless In-Place',
      title: 'Import, key, slice & animate characters in-place',
      desc: 'Turn raw PNG/JPG sprite sheets into properly scaled Unity animations without breaking SpriteIDs, clip GUIDs, or existing Animator transitions.',
      frameLabel: 'Kickstart2D — Asset Studio',
      bullets: [
        ['Smart Import & BG Removal:', 'Imports sheets cleanly with optional corner flood-fill removal for flat white/black backgrounds and hero-height PPU scaling.'],
        ['SpriteID-Preserving Re-Slice:', "Uses Unity's ISpriteEditorDataProvider (5×5, 4×4, 6×1, or custom grids) so re-slicing never breaks existing clip references."],
        ['Lossless Animation Builder:', 'Rebuilds only the m_Sprite curve in-place for Idle, Run, Attack, and Jump while preserving GUIDs, loopTime, AnimationEvents, and trailing frame hold.']
      ]
    },
    tweaks: {
      tag: 'GlobalObjectId • Fast Play Mode',
      title: 'Keep Play-Mode tweaks & skip Domain Reloads',
      desc: 'Tune movement live while playing, test anywhere without dirtying your scene, inspect exact Box2D jump arcs, and toggle Fast Play Mode safely.',
      frameLabel: 'Kickstart2D — Play-Mode Tweaks',
      bullets: [
        ['GlobalObjectId Tweaks Saver:', 'Saves Play-Mode edits to SessionState and applies them back in Edit Mode with proper Prefab Instance overrides and full Undo.'],
        ['Non-Dirtying Test at Camera:', 'Places your player at the captured Scene View pivot on Play Mode entry without ever moving or dirtying your saved scene.'],
        ['Box2D Jump Arc & Fast Play Mode:', 'Simulates fixed-timestep reach and apex, and toggles Skip Domain Reload alongside a live static-field safety readout.']
      ]
    },
    utilities: {
      tag: 'Native Hierarchy Menus • UPM Sample',
      title: 'Right-click scene utilities & an opt-in playground',
      desc: 'No floating overlay boxes blocking your Scene View. Daily 2D utilities live cleanly under the GameObject → Kickstart2D menu, paired with an opt-in 4-Zone Starter Playground.',
      frameLabel: 'Kickstart2D — Quick Guide & Utilities',
      bullets: [
        ['Explicit Placement Utilities:', 'Drop to Ground, Fit Collider to Sprite (without isReadable), Flatten 2D Drift, Snap to Grid, and Multi-Align for 2+ selected objects.'],
        ['UI-Safe 2D Recipes & Tilemaps:', 'Create Snag-Free Composite Tilemaps or apply Solid Ground, One-Way Ledge, Hero, and Trigger recipes with full Undo.'],
        ['Starter 4-Zone Playground:', 'Opt-in UPM sample with Open Starter Playground and 1-click Reset to Clean Default whenever you want a fresh test scene.']
      ]
    }
  };

  const pills = document.querySelectorAll('.feature-pill');
  const shotPanels = document.querySelectorAll('.shot-panel');
  const featTag = document.getElementById('feat-tag');
  const featTitle = document.getElementById('feat-title');
  const featDesc = document.getElementById('feat-desc');
  const featBullets = document.getElementById('feat-bullets');
  const featFrameLabel = document.getElementById('feat-frame-label');

  function selectFeature(key) {
    const data = featureData[key];
    if (!data) return;

    pills.forEach(p => {
      const isMatch = p.dataset.feature === key;
      p.classList.toggle('active', isMatch);
      p.setAttribute('aria-selected', String(isMatch));
    });
    shotPanels.forEach(panel => {
      panel.classList.toggle('hidden', panel.id !== 'shot-' + key);
    });

    featTag.textContent = data.tag;
    featTitle.textContent = data.title;
    featDesc.textContent = data.desc;
    featFrameLabel.textContent = data.frameLabel;
    featBullets.innerHTML = data.bullets.map(([head, body]) => (
      `<li class="flex items-start gap-2.5">
        <span class="text-sage-light font-bold mt-0.5">✓</span>
        <span><strong class="text-white font-semibold">${head}</strong> ${body}</span>
      </li>`
    )).join('');
  }

  pills.forEach(btn => {
    btn.addEventListener('click', () => selectFeature(btn.dataset.feature));
  });

  /* =====================================================================
     3. COLLAPSIBLE FAQ ACCORDION
     ===================================================================== */
  const faqItems = document.querySelectorAll('.faq-item');
  faqItems.forEach(item => {
    const trigger = item.querySelector('.faq-trigger');
    if (!trigger) return;
    trigger.addEventListener('click', () => {
      const isOpen = item.classList.contains('open');
      faqItems.forEach(other => {
        other.classList.remove('open');
        const otherBtn = other.querySelector('.faq-trigger');
        if (otherBtn) otherBtn.setAttribute('aria-expanded', 'false');
      });
      if (!isOpen) {
        item.classList.add('open');
        trigger.setAttribute('aria-expanded', 'true');
      }
    });
  });

  /* =====================================================================
     4. COPY UPM GIT URL / OPENUPM CLI SWITCHER
     ===================================================================== */
  const installMethods = {
    git: {
      steps: [
        'Open <strong class="text-white">Window → Package Manager</strong> inside your Unity 6 project.',
        'Click <strong class="text-white">+ → Install package from git URL…</strong> in the top-left corner.',
        'Paste the URL below, then open <strong class="text-white">Tools → Kickstart2D</strong>.'
      ],
      command: 'https://github.com/lonesomecipherdev/Kickstart2D.git',
      btnLabel: 'Copy Git URL',
      copiedText: '✓ Copied UPM Git URL to clipboard'
    },
    openupm: {
      steps: [
        'Open a terminal inside your <strong class="text-white">Unity 6 project root</strong> folder.',
        'Run the <strong class="text-white">OpenUPM CLI</strong> command below to add the scoped registry.',
        'Let Unity import the package, then open <strong class="text-white">Tools → Kickstart2D</strong>.'
      ],
      command: 'openupm add com.lonesomecipherdev.kickstart2d',
      btnLabel: 'Copy Command',
      copiedText: '✓ Copied OpenUPM command to clipboard'
    }
  };

  let activeInstallMethod = 'git';
  const installToggle = document.getElementById('install-toggle');
  const installTabs = document.querySelectorAll('.install-tab');
  const installStepEls = [
    document.getElementById('install-step-1'),
    document.getElementById('install-step-2'),
    document.getElementById('install-step-3')
  ];
  const copyBtn = document.getElementById('btn-copy-upm');
  const copyFeedback = document.getElementById('copy-feedback');
  const installHint = document.getElementById('install-hint');
  const upmUrlEl = document.getElementById('upm-git-url');
  let copyTimer = null;

  function fallbackCopy(text) {
    const helper = document.createElement('textarea');
    helper.value = text;
    helper.setAttribute('readonly', '');
    helper.style.position = 'fixed';
    helper.style.opacity = '0';
    document.body.appendChild(helper);
    helper.select();
    try { document.execCommand('copy'); } catch (err) {}
    document.body.removeChild(helper);
  }

  function resetCopyFeedback() {
    clearTimeout(copyTimer);
    if (copyBtn) copyBtn.textContent = installMethods[activeInstallMethod].btnLabel;
    if (copyFeedback) copyFeedback.classList.add('hidden');
    if (installHint) installHint.classList.remove('hidden');
  }

  function selectInstallMethod(key) {
    const data = installMethods[key];
    if (!data) return;
    activeInstallMethod = key;

    if (installToggle) installToggle.dataset.active = key;
    installTabs.forEach(tab => {
      const isMatch = tab.dataset.install === key;
      tab.classList.toggle('active', isMatch);
      tab.setAttribute('aria-selected', String(isMatch));
    });

    installStepEls.forEach((el, idx) => {
      if (el && data.steps[idx]) el.innerHTML = data.steps[idx];
    });
    if (upmUrlEl) upmUrlEl.textContent = data.command;
    resetCopyFeedback();
  }

  installTabs.forEach(tab => {
    tab.addEventListener('click', () => selectInstallMethod(tab.dataset.install));
  });

  if (copyBtn && upmUrlEl) {
    copyBtn.addEventListener('click', () => {
      const text = upmUrlEl.textContent.trim();
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(() => fallbackCopy(text));
      } else {
        fallbackCopy(text);
      }

      copyBtn.textContent = 'Copied ✓';
      if (installHint) installHint.classList.add('hidden');
      if (copyFeedback) {
        copyFeedback.textContent = installMethods[activeInstallMethod].copiedText;
        copyFeedback.classList.remove('hidden');
      }
      clearTimeout(copyTimer);
      copyTimer = setTimeout(resetCopyFeedback, 2200);
    });
  }

  /* =====================================================================
     5. NAV ACTIVE HIGHLIGHT ON SCROLL
     ===================================================================== */
  const navLinks = document.querySelectorAll('.nav-link');
  const navSections = ['features', 'install', 'faq'].map(id => document.getElementById(id)).filter(Boolean);
  window.addEventListener('scroll', () => {
    let activeId = 'features';
    const scrollPos = window.scrollY + 220;
    navSections.forEach(sec => {
      if (scrollPos >= sec.offsetTop) activeId = sec.id;
    });
    navLinks.forEach(link => {
      link.classList.toggle('active', link.dataset.nav === activeId);
    });
  }, { passive: true });
})();
