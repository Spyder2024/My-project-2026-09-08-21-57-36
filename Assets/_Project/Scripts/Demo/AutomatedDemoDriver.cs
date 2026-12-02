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
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool("TransformerXR_RecordFullSubmissionActive", false))
        {
            UnityEditor.SessionState.SetBool("TransformerXR_RecordFullSubmissionActive", false);
            TriggerFullSubmissionWalkthrough();
            return;
        }
#endif
        if (_autoRunOnStart)
        {
            StartCoroutine(RunInteractiveVerificationSequence());
        }
    }

    public void TriggerInteractiveVerification()
    {
        StopAllCoroutines();
        IsFinished = false;
        StartCoroutine(RunInteractiveVerificationSequence());
    }

    public void TriggerFullSubmissionWalkthrough()
    {
        StopAllCoroutines();
        IsFinished = false;
        StartCoroutine(RunFullSubmissionWalkthroughSequence());
    }

    private IEnumerator RunFullSubmissionWalkthroughSequence()
    {
        Debug.Log("[AutomatedDemoDriver] Starting FULL Uncut Submission Video Walkthrough (Bright AI Lab Classroom + 10 Modules)...");

        // Wait up to 6s (30 x 0.2s real-time) for GoldenFixtureLoader.Start() to load bundled Resources/golden_trace_long
        for (int f = 0; f < 30 && (_timeline == null || _timeline.Count == 0); f++)
        {
            if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
            if (_explorerUI == null) _explorerUI = FindAnyObjectByType<ExplorerUIController>();
            if (_narrator == null) _narrator = FindAnyObjectByType<AudioNarrator>();
            if (_cameraDirector == null) _cameraDirector = FindAnyObjectByType<DemoCameraDirector>();
            if (_timeline != null && _timeline.Count == 0)
            {
                var fl = FindAnyObjectByType<GoldenFixtureLoader>();
                if (fl != null) fl.LoadFixture();
            }
            yield return new WaitForSecondsRealtime(0.2f);
        }

        if (_timeline == null || _timeline.Count == 0)
        {
            Debug.LogError("[AutomatedDemoDriver] Failed to load golden trace fixture!");
            IsFinished = true;
            OnDemoFinished?.Invoke();
            yield break;
        }

        // 1. Wide Overview inside Bright AI Lab Classroom (hold 3.5s while trace plays)
        if (_explorerUI != null) _explorerUI.SetOverview();
        _timeline.PlaybackSpeed = 2.0f;
        _timeline.Play();
        yield return new WaitForSeconds(3.5f);

        // 2. Iterate through ALL 10 Modules (1 -> 10), waiting for full narration clip + 1.5s
        for (int m = 1; m <= 10; m++)
        {
            Debug.Log($"[AutomatedDemoDriver] Full Walkthrough -> Module {m}/10");
            if (_explorerUI != null) _explorerUI.SelectModule(m);
            _timeline.PlaybackSpeed = 2.0f;
            _timeline.Play();

            // Allow 1-2 frames for AudioSource.Play() to register isPlaying = true
            yield return new WaitForSeconds(0.3f);

            float elapsed = 0f;
            while (_narrator != null && _narrator.IsAudioPlaying && elapsed < 35f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            // 1.5s breathing room to read live telemetry & inspect 3D station
            yield return new WaitForSeconds(1.5f);

            // 3. On Module 4 (after its clip finishes), briefly demonstrate Pause (2s) -> Play
            if (m == 4 && _explorerUI != null)
            {
                Debug.Log("[AutomatedDemoDriver] Demonstrating Pause (2s) -> Play on Module 4...");
                _explorerUI.TogglePlayPause();
                yield return new WaitForSeconds(2.0f);
                _explorerUI.TogglePlayPause();
                yield return new WaitForSeconds(0.5f);
            }
        }

        // 4. After Module 10 finishes, click Overview and demonstrate backward & forward scrubbing (~5s)
        Debug.Log("[AutomatedDemoDriver] Returning to Overview & demonstrating backward/forward scrubbing...");
        if (_explorerUI != null) _explorerUI.SetOverview();
        _timeline.Pause();
        yield return new WaitForSeconds(1.0f);

        for (int i = 0; i < 12; i++)
        {
            _timeline.StepBackward();
            yield return new WaitForSeconds(0.18f);
        }
        for (int i = 0; i < 12; i++)
        {
            _timeline.StepForward();
            yield return new WaitForSeconds(0.18f);
        }

        yield return new WaitForSeconds(2.0f);

        IsFinished = true;
        Debug.Log("[AutomatedDemoDriver] FULL Uncut Submission Video Walkthrough COMPLETE!");
        OnDemoFinished?.Invoke();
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
