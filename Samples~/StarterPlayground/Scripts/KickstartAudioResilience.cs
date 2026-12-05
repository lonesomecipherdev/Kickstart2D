using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Runtime
{
    /// <summary>
    /// Protects active AudioSources from stalling or throwing output-stream warnings
    /// when earphones, USB headsets, Bluetooth devices, or HDMI displays connect/disconnect
    /// mid-Play Mode via AudioSettings.OnAudioConfigurationChanged.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Kickstart2D/Kickstart Audio Resilience")]
    public class KickstartAudioResilience : MonoBehaviour
    {
        private readonly List<AudioSource> _pausedSources = new List<AudioSource>(16);
        private Coroutine _resumeCoroutine;
        private bool _isResettingAudio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            // No static state retained across Domain Reload Disabled sessions.
        }

        private void OnEnable()
        {
            AudioSettings.OnAudioConfigurationChanged += HandleAudioConfigurationChanged;
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= HandleAudioConfigurationChanged;
            if (_resumeCoroutine != null)
            {
                StopCoroutine(_resumeCoroutine);
                _resumeCoroutine = null;
            }
            _pausedSources.Clear();
            _isResettingAudio = false;
        }

        private void HandleAudioConfigurationChanged(bool deviceWasChanged)
        {
            if (!deviceWasChanged || !Application.isPlaying || !isActiveAndEnabled) return;
            if (_isResettingAudio) return;

            _isResettingAudio = true;
            _pausedSources.Clear();

#if UNITY_6000_0_OR_NEWER
            AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude);
#else
            AudioSource[] sources = FindObjectsOfType<AudioSource>();
#endif
            for (int i = 0; i < sources.Length; i++)
            {
                AudioSource src = sources[i];
                if (src != null && src.enabled && src.isPlaying)
                {
                    src.Pause();
                    _pausedSources.Add(src);
                }
            }

            if (_resumeCoroutine != null)
            {
                StopCoroutine(_resumeCoroutine);
            }
            _resumeCoroutine = StartCoroutine(ResumeAfterDeviceReset());
        }

        private IEnumerator ResumeAfterDeviceReset()
        {
            // Yield one frame to let Unity finish reinitializing the new audio endpoint DSP
            yield return null;

            for (int i = 0; i < _pausedSources.Count; i++)
            {
                AudioSource src = _pausedSources[i];
                if (src != null && src.enabled && src.gameObject.activeInHierarchy)
                {
                    src.UnPause();
                }
            }

            _pausedSources.Clear();
            _resumeCoroutine = null;
            _isResettingAudio = false;
        }
    }
}
