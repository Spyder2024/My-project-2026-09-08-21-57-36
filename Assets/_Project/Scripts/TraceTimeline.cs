namespace TransformerXR;

using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TraceTimeline : MonoBehaviour
{
    [SerializeField] private float _playbackSpeed = 10f; // events per second
    [SerializeField] private bool _autoPlayOnLoad = false;

    private readonly List<TraceEvent> _events = new();
    private int _cursorIndex = -1;
    private bool _isPlaying = false;
    private float _playbackTimer = 0f;

    public int Count => _events.Count;
    public int CursorIndex => _cursorIndex;
    public bool IsPlaying => _isPlaying;
    public float PlaybackSpeed
    {
        get => _playbackSpeed;
        set => _playbackSpeed = Mathf.Max(0.1f, value);
    }

    public TraceEvent CurrentEvent => (_cursorIndex >= 0 && _cursorIndex < _events.Count) ? _events[_cursorIndex] : null;
    public IReadOnlyList<TraceEvent> Events => _events;

    public event Action<int, TraceEvent> OnCursorChanged;
    public event Action<int> OnTimelineLoaded;

    public void Clear()
    {
        _isPlaying = false;
        _playbackTimer = 0f;
        _events.Clear();
        _cursorIndex = -1;
        OnCursorChanged?.Invoke(_cursorIndex, null);
    }

    public void AddEvent(TraceEvent ev)
    {
        if (ev == null) return;
        _events.Add(ev);
        if (_cursorIndex == -1)
        {
            _cursorIndex = 0;
            OnCursorChanged?.Invoke(_cursorIndex, _events[0]);
        }
    }

    public void SetEvents(IEnumerable<TraceEvent> newEvents)
    {
        Clear();
        if (newEvents != null)
        {
            _events.AddRange(newEvents);
        }

        if (_events.Count > 0)
        {
            _cursorIndex = 0;
            OnCursorChanged?.Invoke(_cursorIndex, _events[0]);
            if (_autoPlayOnLoad)
            {
                Play();
            }
        }

        OnTimelineLoaded?.Invoke(_events.Count);
    }

    public void Play()
    {
        if (_events.Count == 0) return;
        if (_cursorIndex >= _events.Count - 1)
        {
            _cursorIndex = 0;
            OnCursorChanged?.Invoke(_cursorIndex, CurrentEvent);
        }
        _isPlaying = true;
        _playbackTimer = 0f;
    }

    public void Pause()
    {
        _isPlaying = false;
        _playbackTimer = 0f;
    }

    public void TogglePlay()
    {
        if (_isPlaying) Pause();
        else Play();
    }

    public void StepForward()
    {
        if (_events.Count == 0) return;
        if (_cursorIndex < _events.Count - 1)
        {
            _cursorIndex++;
            OnCursorChanged?.Invoke(_cursorIndex, CurrentEvent);
        }
        else
        {
            Pause();
        }
    }

    public void StepBackward()
    {
        if (_events.Count == 0) return;
        if (_cursorIndex > 0)
        {
            _cursorIndex--;
            OnCursorChanged?.Invoke(_cursorIndex, CurrentEvent);
        }
    }

    public void ScrubTo(int targetIndex)
    {
        if (_events.Count == 0) return;
        int clamped = Mathf.Clamp(targetIndex, 0, _events.Count - 1);
        if (clamped != _cursorIndex)
        {
            _cursorIndex = clamped;
            OnCursorChanged?.Invoke(_cursorIndex, CurrentEvent);
        }
    }

    public void ScrubNormalized(float t)
    {
        if (_events.Count == 0) return;
        int target = Mathf.RoundToInt(Mathf.Clamp01(t) * (_events.Count - 1));
        ScrubTo(target);
    }

    public string GetGeneratedTextUpToCursor()
    {
        if (_events.Count == 0 || _cursorIndex < 0) return string.Empty;

        string prompt = string.Empty;
        var chars = new System.Text.StringBuilder();

        for (int i = 0; i <= _cursorIndex && i < _events.Count; i++)
        {
            if (_events[i] is HelloEvent hello && string.IsNullOrEmpty(prompt))
            {
                prompt = hello.Prompt;
            }
            else if (_events[i] is SampledEvent sampled)
            {
                chars.Append(sampled.Character);
            }
        }

        return prompt + chars.ToString();
    }

    private void Update()
    {
        if (!_isPlaying || _events.Count == 0) return;

        _playbackTimer += Time.deltaTime * _playbackSpeed;
        while (_playbackTimer >= 1f)
        {
            _playbackTimer -= 1f;
            if (_cursorIndex < _events.Count - 1)
            {
                _cursorIndex++;
                OnCursorChanged?.Invoke(_cursorIndex, CurrentEvent);
            }
            else
            {
                Pause();
                break;
            }
        }
    }
}
