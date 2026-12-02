namespace TransformerXR;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class AudioNarrator : MonoBehaviour
{
    public static AudioNarrator Instance { get; private set; }

    public event Action<string, string> OnSubtitleChanged; // badge, subtitle

    [System.Serializable]
    public class NarrationStep
    {
        public string StepId;
        public string StageBadge;
        public AudioClip Clip;
        [TextArea(2, 5)]
        public string SubtitleText;
        public float PlaybackSpeed = 2.0f;
        public Vector3 CameraPosition = new Vector3(0f, 1.45f, 0f);
        public Vector3 CameraRotation = new Vector3(10f, 0f, 0f);
        public float PreWaitSeconds = 0.5f;
        public float PostWaitSeconds = 0.8f;
    }

    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private List<NarrationStep> _steps = new List<NarrationStep>();
    [SerializeField] private bool _isMuted = false;

    public string CurrentBadge { get; private set; } = "ARCHITECTURE OVERVIEW";
    public string CurrentSubtitle { get; private set; } = "TransformerXR Interactive Explorer. Select any module (1-10) below or click a station.";
    public bool IsNarrating { get; private set; } = false;
    public bool IsAudioPlaying => _audioSource != null && _audioSource.isPlaying;
    public float CurrentClipLength => (_audioSource != null && _audioSource.clip != null) ? _audioSource.clip.length : 0f;
    public int CurrentStepIndex { get; private set; } = -1;
    public int CurrentClipIndex => Mathf.Max(1, CurrentStepIndex + 1);

    private readonly Dictionary<string, AudioClip> _clipCache = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
    private AudioClip _lastPlayedClip;
    private float _lastPlayTime = -10f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f; // 2D clean voiceover
            _audioSource.volume = 1.0f;
        }
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
    }

    public void RegisterSteps(List<NarrationStep> steps)
    {
        _steps = steps;
        if (_steps != null)
        {
            foreach (var step in _steps)
            {
                if (step.Clip != null && !_clipCache.ContainsKey(step.Clip.name))
                {
                    _clipCache[step.Clip.name] = step.Clip;
                    _clipCache[step.Clip.name + ".wav"] = step.Clip;
                }
            }
        }
    }

    public void PlayAudioClip(string clipFileName, string badge, string subtitle)
    {
        SetSubtitle(badge, subtitle);

        if (_isMuted || _audioSource == null) return;

        AudioClip clip = null;
        string baseName = System.IO.Path.GetFileNameWithoutExtension(clipFileName);
        if (!_clipCache.TryGetValue(baseName, out clip))
        {
            // Runtime builds (WebGL, Android Phone, Quest 3): load from Assets/_Project/Resources/Narration/
            clip = Resources.Load<AudioClip>($"Narration/{baseName}");

#if UNITY_EDITOR
            if (clip == null)
            {
                string pathMp3 = $"Assets/_Project/Audio/Narration/{baseName}.mp3";
                string pathWav = $"Assets/_Project/Audio/Narration/{baseName}.wav";
                clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(pathMp3)
                    ?? UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(pathWav);
            }
#endif
            if (clip != null)
            {
                _clipCache[baseName] = clip;
                _clipCache[clipFileName] = clip;
            }
            else
            {
                Debug.LogWarning($"[AudioNarrator] Could not load AudioClip 'Narration/{baseName}' from Resources.");
            }
        }

        if (clip != null)
        {
            if (clip == _lastPlayedClip && Time.unscaledTime - _lastPlayTime < 0.2f)
            {
                return;
            }
            _lastPlayedClip = clip;
            _lastPlayTime = Time.unscaledTime;

            _audioSource.Stop();
            _audioSource.clip = clip;
            _audioSource.Play();
            IsNarrating = true;
        }
    }

    public void SetSubtitle(string badge, string subtitle)
    {
        CurrentBadge = badge;
        CurrentSubtitle = subtitle;
        OnSubtitleChanged?.Invoke(CurrentBadge, CurrentSubtitle);
    }

    public void PauseAudio()
    {
        if (_audioSource != null && _audioSource.isPlaying)
        {
            _audioSource.Pause();
        }
    }

    public void ResumeAudio()
    {
        if (_audioSource != null && !_audioSource.isPlaying && _audioSource.clip != null && !_isMuted)
        {
            _audioSource.UnPause();
        }
    }

    public void StopAudio()
    {
        if (_audioSource != null)
        {
            _audioSource.Stop();
            IsNarrating = false;
        }
    }

    public void ToggleMute()
    {
        _isMuted = !_isMuted;
        if (_audioSource != null)
        {
            _audioSource.mute = _isMuted;
        }
    }

    public IEnumerator PlayAllNarrationSteps(Action onComplete = null)
    {
        IsNarrating = true;

        for (int i = 0; i < _steps.Count; i++)
        {
            CurrentStepIndex = i;
            var step = _steps[i];

            CurrentBadge = step.StageBadge;
            CurrentSubtitle = step.SubtitleText;
            OnSubtitleChanged?.Invoke(CurrentBadge, CurrentSubtitle);

            Debug.Log($"[AudioNarrator] Starting Step {i + 1}/{_steps.Count}: {step.StageBadge}");

            if (step.PreWaitSeconds > 0)
            {
                yield return new WaitForSeconds(step.PreWaitSeconds);
            }

            if (_timeline != null && step.PlaybackSpeed > 0)
            {
                _timeline.PlaybackSpeed = step.PlaybackSpeed;
            }

            if (step.Clip != null && _audioSource != null && !_isMuted)
            {
                _audioSource.clip = step.Clip;
                _audioSource.Play();

                while (_audioSource.isPlaying)
                {
                    yield return null;
                }
            }
            else
            {
                yield return new WaitForSeconds(6.0f);
            }

            if (step.PostWaitSeconds > 0)
            {
                yield return new WaitForSeconds(step.PostWaitSeconds);
            }
        }

        IsNarrating = false;
        CurrentBadge = "SIMULATION COMPLETE";
        CurrentSubtitle = "Transformer inference telemetry playback finished.";
        OnSubtitleChanged?.Invoke(CurrentBadge, CurrentSubtitle);

        Debug.Log("[AudioNarrator] All narration steps completed.");
        onComplete?.Invoke();
    }

    public void StopNarration()
    {
        StopAllCoroutines();
        StopAudio();
    }
}
