using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Zero-bloat procedural retro 8-bit/16-bit audio synthesizer for Kickstart2D.
    /// Generates all platformer SFX at runtime via AudioClip.Create(...) with zero external audio assets,
    /// while cleanly yielding to any custom AudioClips dragged into Inspector slots.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("Kickstart2D/Kickstart Retro Audio 2D")]
    public class KickstartRetroAudio2D : MonoBehaviour
    {
        public static KickstartRetroAudio2D Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private const int SampleRate = 22050;

        [Header("Mixer Controls")]
        [Tooltip("Master output volume for retro procedural SFX and custom clips.")]
        [Range(0f, 1f)]
        [SerializeField] private float masterVolume = 0.45f;

        [Tooltip("Mute all Kickstart2D retro audio (toggled at runtime with M key).")]
        [SerializeField] private bool isMuted = false;

#pragma warning disable 0414
        [Tooltip("Keyboard key to mute/unmute audio during Play Mode (Legacy Input Manager).")]
        [SerializeField] private KeyCode muteToggleKey = KeyCode.M;
#pragma warning restore 0414

        [Header("Optional Custom Audio Overrides (Leave Empty for Procedural Synth)")]
        [SerializeField] private AudioClip customJumpClip;
        [SerializeField] private AudioClip customSlashClip;
        [SerializeField] private AudioClip customEnemyHitClip;
        [SerializeField] private AudioClip customCheckpointClip;
        [SerializeField] private AudioClip customSwitchGateClip;
        [SerializeField] private AudioClip customHurtRespawnClip;

        private AudioSource _audioSource;

        // Cached procedural PCM clips
        private AudioClip _procJumpClip;
        private AudioClip _procSlashClip;
        private AudioClip _procEnemyHitClip;
        private AudioClip _procCheckpointClip;
        private AudioClip _procSwitchGateClip;
        private AudioClip _procHurtRespawnClip;

        public float MasterVolume
        {
            get => masterVolume;
            set => masterVolume = Mathf.Clamp01(value);
        }

        public bool IsMuted
        {
            get => isMuted;
            set => isMuted = value;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource != null)
            {
                _audioSource.playOnAwake = false;
                _audioSource.spatialBlend = 0f;
            }

            SynthesizeAllClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            bool togglePressed = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                togglePressed = true;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            togglePressed = Input.GetKeyDown(muteToggleKey);
#endif

            if (togglePressed)
            {
                isMuted = !isMuted;
                Debug.Log($"<color=#8FAD95><b>[Kickstart2D]</b> Audio {(isMuted ? "Muted" : "Unmuted")}.</color>");
            }
        }

        private static KickstartRetroAudio2D ResolveInstance()
        {
            if (Instance != null) return Instance;
#if UNITY_6000_0_OR_NEWER
            Instance = Object.FindAnyObjectByType<KickstartRetroAudio2D>();
#else
            Instance = Object.FindObjectOfType<KickstartRetroAudio2D>();
#endif
            return Instance;
        }

        public static void PlayJump(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customJumpClip, inst._procJumpClip, 0.9f);
        }

        public static void PlaySlash(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customSlashClip, inst._procSlashClip, 0.95f);
        }

        public static void PlayEnemyHit(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customEnemyHitClip, inst._procEnemyHitClip, 1.0f);
        }

        public static void PlayCheckpoint(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customCheckpointClip, inst._procCheckpointClip, 0.95f);
        }

        public static void PlaySwitchGate(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customSwitchGateClip, inst._procSwitchGateClip, 1.0f);
        }

        public static void PlayHurtRespawn(AudioClip clipOverride = null)
        {
            var inst = ResolveInstance();
            if (inst != null) inst.PlayClip(clipOverride ?? inst.customHurtRespawnClip, inst._procHurtRespawnClip, 1.0f);
        }

        private void PlayClip(AudioClip customClip, AudioClip proceduralClip, float scale)
        {
            if (isMuted || masterVolume <= 0.001f || _audioSource == null) return;
            AudioClip selected = customClip != null ? customClip : proceduralClip;
            if (selected != null)
            {
                _audioSource.PlayOneShot(selected, Mathf.Clamp01(masterVolume * scale));
            }
        }

        private void SynthesizeAllClips()
        {
            _procJumpClip = BuildJumpChirp();
            _procSlashClip = BuildSlashWhoosh();
            _procEnemyHitClip = BuildEnemyImpact();
            _procCheckpointClip = BuildCheckpointChime();
            _procSwitchGateClip = BuildSwitchGateRumble();
            _procHurtRespawnClip = BuildHurtThud();
        }

        // 1. Jump: Rising frequency square/triangle chirp (180Hz -> 460Hz, 0.11s)
        private AudioClip BuildJumpChirp()
        {
            const float duration = 0.11f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float tNorm = (float)i / (count - 1);
                float freq = Mathf.Lerp(180f, 460f, Mathf.Pow(tNorm, 0.85f));
                phase += (freq / SampleRate);
                float frac = phase - Mathf.Floor(phase);

                float tri = 1f - 4f * Mathf.Abs(frac - 0.5f);
                float sq = (frac < 0.5f) ? 1f : -1f;
                float env = Mathf.Min(1f, tNorm * 14f) * Mathf.Pow(1f - tNorm, 0.75f);

                data[i] = ((tri * 0.65f) + (sq * 0.35f)) * env * 0.6f;
            }

            return CreateClip("SFX_Proc_Jump", data);
        }

        // 2. Sword Slash: Filtered white-noise whoosh + low punch (0.09s)
        private AudioClip BuildSlashWhoosh()
        {
            const float duration = 0.09f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint rng = 0x13579BDFu;
            float lp = 0f;
            float punchPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float tNorm = (float)i / (count - 1);
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFF) / 32768f) - 1f;

                float alpha = Mathf.Lerp(0.55f, 0.14f, tNorm);
                lp += alpha * (white - lp);

                float punchFreq = Mathf.Lerp(145f, 55f, tNorm);
                punchPhase += punchFreq / SampleRate;
                float punch = Mathf.Sin(punchPhase * Mathf.PI * 2f) * Mathf.Exp(-tNorm * 10f);

                float env = Mathf.Min(1f, tNorm * 18f) * Mathf.Pow(1f - tNorm, 1.2f);
                data[i] = ((lp * 0.85f) + (punch * 0.5f)) * env * 0.75f;
            }

            return CreateClip("SFX_Proc_Slash", data);
        }

        // 3. Enemy Hit / Defeat: Crunchy descending saw/noise impact (0.14s)
        private AudioClip BuildEnemyImpact()
        {
            const float duration = 0.14f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint rng = 0x2468ACE1u;
            float phase = 0f;
            float heldNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float tNorm = (float)i / (count - 1);
                float freq = Mathf.Lerp(230f, 58f, tNorm);
                phase += freq / SampleRate;
                float saw = 2f * (phase - Mathf.Floor(phase)) - 1f;

                if (i % 6 == 0)
                {
                    rng = rng * 1664525u + 1013904223u;
                    heldNoise = ((rng & 0xFFFF) / 32768f) - 1f;
                }

                float env = Mathf.Exp(-tNorm * 6.5f) * Mathf.Min(1f, tNorm * 25f);
                data[i] = ((saw * 0.55f) + (heldNoise * 0.45f)) * env * 0.7f;
            }

            return CreateClip("SFX_Proc_EnemyHit", data);
        }

        // 4. Checkpoint Activated: Two-note ascending harmonic chime (E5 -> B5, 0.22s)
        private AudioClip BuildCheckpointChime()
        {
            const float duration = 0.22f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            const float freqE5 = 659.25f;
            const float freqB5 = 987.77f;
            int splitSample = count / 2;

            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < count; i++)
            {
                bool secondNote = i >= splitSample;
                float freq = secondNote ? freqB5 : freqE5;
                float localT = secondNote
                    ? (float)(i - splitSample) / Mathf.Max(1, count - splitSample - 1)
                    : (float)i / Mathf.Max(1, splitSample - 1);

                p1 += freq / SampleRate;
                p2 += (freq * 2f) / SampleRate;

                float fundamental = Mathf.Sin(p1 * Mathf.PI * 2f);
                float harmonic = Mathf.Sin(p2 * Mathf.PI * 2f) * 0.30f;
                float tri = (1f - 4f * Mathf.Abs((p1 - Mathf.Floor(p1)) - 0.5f)) * 0.25f;

                float env = Mathf.Min(1f, localT * 24f) * Mathf.Exp(-localT * (secondNote ? 3.8f : 4.5f));
                data[i] = (fundamental + harmonic + tri) * env * 0.48f;
            }

            return CreateClip("SFX_Proc_Checkpoint", data);
        }

        // 5. Switch / Gate Open: Low mechanical stone rumble + lock click (0.25s)
        private AudioClip BuildSwitchGateRumble()
        {
            const float duration = 0.25f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint rng = 0x9E3779B9u;
            float lp = 0f;
            float rumblePhase = 0f;
            float clickPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float tNorm = (float)i / (count - 1);

                // Initial metallic switch click in first 0.025s
                float clickSample = 0f;
                if (tNorm < 0.12f)
                {
                    clickPhase += 920f / SampleRate;
                    float sq = (clickPhase - Mathf.Floor(clickPhase)) < 0.5f ? 1f : -1f;
                    clickSample = sq * Mathf.Exp(-tNorm * 38f) * 0.55f;
                }

                // Deep mechanical stone rumble
                rng = rng * 1664525u + 1013904223u;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += 0.09f * (noise - lp);

                float rumbleFreq = Mathf.Lerp(78f, 46f, tNorm);
                rumblePhase += rumbleFreq / SampleRate;
                float rumbleWave = Mathf.Sin(rumblePhase * Mathf.PI * 2f) * 0.5f;

                float env = Mathf.Min(1f, tNorm * 16f) * Mathf.Pow(1f - tNorm, 0.7f);
                data[i] = (clickSample + ((lp * 0.65f + rumbleWave * 0.55f) * env)) * 0.72f;
            }

            return CreateClip("SFX_Proc_SwitchGate", data);
        }

        // 6. Player Hurt / Respawn: Descending low-pass thud (0.18s)
        private AudioClip BuildHurtThud()
        {
            const float duration = 0.18f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint rng = 0xCAFEBABEu;
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float tNorm = (float)i / (count - 1);
                float freq = Mathf.Lerp(190f, 42f, Mathf.Pow(tNorm, 0.7f));
                phase += freq / SampleRate;
                float tone = Mathf.Sin(phase * Mathf.PI * 2f);

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng & 0xFFFF) / 32768f) - 1f;
                lp += 0.12f * (white - lp);

                float env = Mathf.Min(1f, tNorm * 22f) * Mathf.Exp(-tNorm * 5.2f);
                data[i] = ((tone * 0.70f) + (lp * 0.45f)) * env * 0.75f;
            }

            return CreateClip("SFX_Proc_HurtRespawn", data);
        }

        private static AudioClip CreateClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
