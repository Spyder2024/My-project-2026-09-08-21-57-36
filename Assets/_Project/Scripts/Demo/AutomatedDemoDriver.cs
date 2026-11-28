namespace TransformerXR;

using System;
using System.Collections;
using UnityEngine;

public sealed class AutomatedDemoDriver : MonoBehaviour
{
    public static event Action OnDemoFinished;
    public bool IsFinished { get; private set; } = false;

    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private GoldenFixtureLoader _fixtureLoader;
    [SerializeField] private AudioNarrator _narrator;
    [SerializeField] private DemoCameraDirector _cameraDirector;
    [SerializeField] private ExplorerUIController _explorerUI;
    [SerializeField] private bool _autoRunOnStart = false; // Interactive by default!

    public bool AutoRunOnStart
    {
        get => _autoRunOnStart;
        set => _autoRunOnStart = value;
    }

    private void Awake()
    {
#if !UNITY_EDITOR
        _autoRunOnStart = false;
        enabled = false;
        return;
#endif
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
        if (_fixtureLoader == null) _fixtureLoader = FindAnyObjectByType<GoldenFixtureLoader>();
        if (_narrator == null) _narrator = FindAnyObjectByType<AudioNarrator>();
        if (_cameraDirector == null) _cameraDirector = FindAnyObjectByType<DemoCameraDirector>();
        if (_explorerUI == null) _explorerUI = FindAnyObjectByType<ExplorerUIController>();
    }

    private void Start()
    {
        if (_autoRunOnStart)
        {
            StartCoroutine(RunInteractiveVerificationSequence());
        }
    }

    public void TriggerInteractiveVerification()
    {
        StopAllCoroutines();
        StartCoroutine(RunInteractiveVerificationSequence());
    }

    private IEnumerator RunInteractiveVerificationSequence()
    {
        Debug.Log("[AutomatedDemoDriver] Starting Interactive 10-Module Explorer Verification sequence...");

        // Ensure fixture is loaded
        if (_fixtureLoader != null && (_timeline == null || _timeline.Count == 0))
        {
            _fixtureLoader.FixtureRelativePath = "../server/fixtures/golden_trace_long.jsonl";
            _fixtureLoader.LoadFixture();
        }

        if (_timeline == null || _timeline.Count == 0)
        {
            Debug.LogError("[AutomatedDemoDriver] Failed to load golden trace fixture!");
            yield break;
        }

        // a) Start on Wide Overview (proving the app waits and does NOT auto-advance), hold 3s
        Debug.Log("[AutomatedDemoDriver] 1/4: Holding on Wide Overview for 3.0s (Interactive default verification)...");
        if (_explorerUI != null) _explorerUI.SetOverview();
        if (_timeline != null) _timeline.Pause();
        yield return new WaitForSeconds(3.0f);

        // b) Simulate clicking Next > through Modules 1 -> 10 (~4-5s per module)
        for (int m = 1; m <= 10; m++)
        {
            Debug.Log($"[AutomatedDemoDriver] 2/4: Simulating Next > -> Selecting Module {m}...");
            if (_explorerUI != null)
            {
                _explorerUI.SelectModule(m);
            }

            // Start timeline playback for active visuals
            if (_timeline != null)
            {
                _timeline.PlaybackSpeed = 2.0f;
                _timeline.Play();
            }

            // c) Mid-way check: at Module 4 (Attention), simulate Pause for 2s, then resume
            if (m == 4)
            {
                yield return new WaitForSeconds(2.0f);
                Debug.Log("[AutomatedDemoDriver] Simulating PAUSE on Module 4 for 2.0s (freeze test)...");
                if (_explorerUI != null) _explorerUI.TogglePlayPause();
                yield return new WaitForSeconds(2.0f);
                Debug.Log("[AutomatedDemoDriver] Simulating PLAY on Module 4 (resume)...");
                if (_explorerUI != null) _explorerUI.TogglePlayPause();
            }

            // Let narration audio clip play cleanly to completion without abruptly cutting mid-word
            float elapsed = 0f;
            float maxClipWait = 25f;
            while (_narrator != null && _narrator.IsAudioPlaying && elapsed < maxClipWait)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.6f);
        }

        // d) Click Overview at the end to return to the full theater view
        Debug.Log("[AutomatedDemoDriver] 4/4: Simulating Overview click -> Full Theater view return...");
        if (_explorerUI != null)
        {
            _explorerUI.SetOverview();
        }
        if (_timeline != null)
        {
            _timeline.Pause();
        }
        yield return new WaitForSeconds(3.0f);

        IsFinished = true;
        Debug.Log("[AutomatedDemoDriver] Interactive 10-Module Explorer Verification sequence COMPLETE!");
        OnDemoFinished?.Invoke();
    }
}
