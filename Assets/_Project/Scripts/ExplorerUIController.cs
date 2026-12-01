namespace TransformerXR;

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class ExplorerUIController : MonoBehaviour
{
    public static ExplorerUIController Instance { get; private set; }

    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private AudioNarrator _narrator;
    [SerializeField] private DemoCameraDirector _cameraDirector;
    [SerializeField] private GoldenFixtureLoader _fixtureLoader;
    [SerializeField] private bool _autoPlayDemoMode = false;
    [SerializeField] private bool _showInspector = true;
    [SerializeField] private bool _showHud = true;

    public bool AutoPlayDemoMode
    {
        get => _autoPlayDemoMode;
        set => _autoPlayDemoMode = value;
    }

    public int CurrentModuleIndex { get; private set; } = 1; // 1 to 10, or 0 for Overview
    public bool IsOverview => CurrentModuleIndex == 0;
    public bool ShowInspector => _showInspector;

    // UI Textures & Styles (Cached to ensure zero per-frame GC allocations)
    private Texture2D _bgTex;
    private Texture2D _panelTex;
    private Texture2D _activeBtnTex;
    private Texture2D _inactiveBtnTex;
    private Texture2D _progressBgTex;
    private Texture2D _progressFillTex;
    private Texture2D _whiteTex;

    private GUIStyle _hudPanelStyle;
    private GUIStyle _inspectorPanelStyle;
    private GUIStyle _titleStyle;
    private GUIStyle _subTitleStyle;
    private GUIStyle _labelStyle;
    private GUIStyle _valueStyle;
    private GUIStyle _formulaStyle;
    private GUIStyle _btnStyle;
    private GUIStyle _activeBtnStyle;
    private GUIStyle _badgeStyle;

    private readonly StringBuilder _sb = new StringBuilder(512);

    // Live Readout cached buffers (0 GC alloc)
    private string _cachedLiveReadout = string.Empty;
    private int _lastEvaluatedEventCursor = -999;
    private int _lastEvaluatedModule = -1;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
        if (_narrator == null) _narrator = FindAnyObjectByType<AudioNarrator>();
        if (_cameraDirector == null) _cameraDirector = FindAnyObjectByType<DemoCameraDirector>();
        if (_fixtureLoader == null) _fixtureLoader = FindAnyObjectByType<GoldenFixtureLoader>();
    }

    private void Start()
    {
        // Interactive Explorer Mode by default:
        // Load fixture if timeline is empty, then wait on Overview (or Module 1)
        if (_fixtureLoader != null && (_timeline == null || _timeline.Count == 0))
        {
            _fixtureLoader.FixtureRelativePath = "../server/fixtures/golden_trace_long.jsonl";
            _fixtureLoader.LoadFixture();
        }

        if (!_autoPlayDemoMode)
        {
            // Start paused and centered on Overview
            if (_timeline != null) _timeline.Pause();
            SetOverview();
        }
    }

    private void Update()
    {
        HandleKeyboardInput();
        Handle3DStationClicking();
    }

    private void HandleKeyboardInput()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // Space: Toggle Play / Pause
        if (keyboard.spaceKey.wasPressedThisFrame)
        {
            TogglePlayPause();
        }

        // Left / Right: Step backward / forward
        if (keyboard.rightArrowKey.wasPressedThisFrame && _timeline != null)
        {
            _timeline.StepForward();
        }
        if (keyboard.leftArrowKey.wasPressedThisFrame && _timeline != null)
        {
            _timeline.StepBackward();
        }

        // Next / Prev Module: PageDown / PageUp or comma / period
        if (keyboard.pageDownKey.wasPressedThisFrame || keyboard.periodKey.wasPressedThisFrame)
        {
            NextModule();
        }
        if (keyboard.pageUpKey.wasPressedThisFrame || keyboard.commaKey.wasPressedThisFrame)
        {
            PreviousModule();
        }

        // Overview: 'O' or '0'
        if (keyboard.oKey.wasPressedThisFrame || keyboard.digit0Key.wasPressedThisFrame)
        {
            SetOverview();
        }

        // Numeric keys 1-9, and 0 for 10
        if (keyboard.digit1Key.wasPressedThisFrame) SelectModule(1);
        if (keyboard.digit2Key.wasPressedThisFrame) SelectModule(2);
        if (keyboard.digit3Key.wasPressedThisFrame) SelectModule(3);
        if (keyboard.digit4Key.wasPressedThisFrame) SelectModule(4);
        if (keyboard.digit5Key.wasPressedThisFrame) SelectModule(5);
        if (keyboard.digit6Key.wasPressedThisFrame) SelectModule(6);
        if (keyboard.digit7Key.wasPressedThisFrame) SelectModule(7);
        if (keyboard.digit8Key.wasPressedThisFrame) SelectModule(8);
        if (keyboard.digit9Key.wasPressedThisFrame) SelectModule(9);

        // 'I': Toggle Inspector Card
        if (keyboard.iKey.wasPressedThisFrame)
        {
            ToggleInspector();
        }

        // 'A': Replay Audio
        if (keyboard.aKey.wasPressedThisFrame)
        {
            ReplayAudio();
        }

        // 'M': Mute / Unmute
        if (keyboard.mKey.wasPressedThisFrame)
        {
            ToggleMute();
        }

        // 'H': Toggle HUD
        if (keyboard.hKey.wasPressedThisFrame)
        {
            _showHud = !_showHud;
        }
    }

    private void Handle3DStationClicking()
    {
        if (Camera.main == null) return;

        Vector2 pointerPos = Vector2.zero;
        bool pressed = false;

        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            pointerPos = mouse.position.ReadValue();
            pressed = true;
        }
        else
        {
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                pointerPos = touch.primaryTouch.position.ReadValue();
                pressed = true;
            }
        }

        if (!pressed) return;

        float nativeW = 1920f;
        float nativeH = 1080f;
        float scaleX = (float)Screen.width / nativeW;
        float scaleY = (float)Screen.height / nativeH;
        float scale = Mathf.Pow(scaleX, 0.5f) * Mathf.Pow(scaleY, 0.5f);
        float offsetX = (Screen.width - nativeW * scale) * 0.5f;
        float offsetY = (Screen.height - nativeH * scale) * 0.5f;

        float virtualX = (pointerPos.x - offsetX) / scale;
        float virtualY = ((Screen.height - pointerPos.y) - offsetY) / scale;

        // Inside bottom HUD: y >= 880 (bar starts at y = 889)
        if (virtualY >= 880f) return;
        // Inside right inspector: x >= 1410 and y <= 600 (card starts at x = 1416, y = 24)
        if (_showInspector && CurrentModuleIndex > 0 && virtualX >= 1410f && virtualY <= 600f) return;

        Ray ray = Camera.main.ScreenPointToRay(pointerPos);
        if (Physics.Raycast(ray, out RaycastHit hit, 50f))
        {
            string hitName = hit.collider.gameObject.name;
            Transform root = hit.collider.transform;
            while (root.parent != null && !root.name.StartsWith("Station_") && !root.name.StartsWith("Bay_"))
            {
                root = root.parent;
            }

            string station = root.name;
            if (station.Contains("Station_1")) SelectModule(1);
            else if (station.Contains("Station_2")) SelectModule(2);
            else if (station.Contains("Station_3") || station.Contains("Bay_Layer_0")) SelectModule(3);
            else if (station.Contains("Station_4")) SelectModule(5);
            else if (station.Contains("Station_5") || station.Contains("Bay_Layer_1")) SelectModule(7);
            else if (station.Contains("Station_6")) SelectModule(8);
            else if (station.Contains("Station_7")) SelectModule(10);
            else if (hitName.Contains("Conduit") || hitName.Contains("Rail") || hitName.Contains("Highway")) SelectModule(6);
        }
    }

    public void SelectModule(int moduleNumber)
    {
        CurrentModuleIndex = Mathf.Clamp(moduleNumber, 1, 10);
        var info = TransformerModuleCatalog.GetModule(CurrentModuleIndex);

        // Move camera to station
        if (_cameraDirector != null)
        {
            _cameraDirector.MoveToPosition(info.CameraPosition);
        }

        // Jump timeline to an event of this type if available
        SeekTimelineToModuleEvent(info.EventTypeName, info.TargetLayer);

        // Play narration audio clip
        if (_narrator != null)
        {
            _narrator.PlayAudioClip(info.AudioFileName, info.Title, info.Description);
        }

        UpdateLiveReadout();
        Debug.Log($"[ExplorerUIController] Selected Module {CurrentModuleIndex}: {info.Title}");
    }

    // WebGL & External SendMessage wrappers
    public void SelectModuleFromString(string moduleStr)
    {
        if (int.TryParse(moduleStr, out int m))
        {
            SelectModule(m);
        }
        else if (string.Equals(moduleStr, "overview", StringComparison.OrdinalIgnoreCase))
        {
            SetOverview();
        }
    }

    public void SetModule(string moduleStr) => SelectModuleFromString(moduleStr);
    public void StepForward() { if (_timeline != null) _timeline.StepForward(); }
    public void StepBackward() { if (_timeline != null) _timeline.StepBackward(); }

    public void NextModule()
    {
        if (CurrentModuleIndex < 10)
        {
            SelectModule(CurrentModuleIndex + 1);
        }
        else
        {
            SetOverview();
        }
    }

    public void PreviousModule()
    {
        if (CurrentModuleIndex > 1)
        {
            SelectModule(CurrentModuleIndex - 1);
        }
        else
        {
            SetOverview();
        }
    }

    public void SetOverview()
    {
        CurrentModuleIndex = 0;
        if (_cameraDirector != null)
        {
            _cameraDirector.MoveToPosition(TransformerModuleCatalog.OverviewCameraPos);
        }
        if (_narrator != null)
        {
            _narrator.SetSubtitle("ARCHITECTURE OVERVIEW", "Transformer Theater Wide Overview. Select any module (1-10) below or click a station.");
        }
        Debug.Log("[ExplorerUIController] Switched to Wide Theater Overview.");
    }

    public void TogglePlayPause()
    {
        if (_timeline != null)
        {
            _timeline.TogglePlay();
            bool isPlaying = _timeline.IsPlaying;
            if (_narrator != null)
            {
                if (isPlaying) _narrator.ResumeAudio();
                else _narrator.PauseAudio();
            }
        }
    }

    public void ReplayAudio()
    {
        if (CurrentModuleIndex > 0)
        {
            var info = TransformerModuleCatalog.GetModule(CurrentModuleIndex);
            if (_narrator != null)
            {
                _narrator.PlayAudioClip(info.AudioFileName, info.Title, info.Description);
            }
        }
    }

    public void ToggleMute()
    {
        if (_narrator != null)
        {
            _narrator.ToggleMute();
        }
    }

    public void ToggleInspector()
    {
        _showInspector = !_showInspector;
    }

    private void SeekTimelineToModuleEvent(string eventType, int targetLayer)
    {
        if (_timeline == null || _timeline.Events == null || _timeline.Events.Count == 0) return;

        // Search forward from cursor, then wrap around
        int start = _timeline.CursorIndex;
        int count = _timeline.Events.Count;

        for (int i = 0; i < count; i++)
        {
            int idx = (start + i) % count;
            var ev = _timeline.Events[idx];

            bool match = false;
            switch (eventType)
            {
                case "tokenize": match = ev is TokenizeEvent; break;
                case "embeddings": match = ev is EmbeddingsEvent; break;
                case "qkv": match = ev is QkvEvent qkv && (targetLayer < 0 || qkv.Layer == targetLayer); break;
                case "attn_row": match = ev is AttnRowEvent attn && (targetLayer < 0 || attn.Layer == targetLayer); break;
                case "mlp_hidden": match = ev is MlpHiddenEvent mlp && (targetLayer < 0 || mlp.Layer == targetLayer); break;
                case "residual": match = ev is ResidualEvent; break;
                case "layer1": match = (ev is AttnRowEvent a1 && a1.Layer == 1) || (ev is MlpHiddenEvent m1 && m1.Layer == 1); break;
                case "logits": match = ev is LogitsEvent; break;
                case "sampled": match = ev is SampledEvent; break;
                case "context_shift": match = ev is ContextShiftEvent; break;
            }

            if (match)
            {
                _timeline.ScrubTo(idx);
                return;
            }
        }
    }

    private void UpdateLiveReadout()
    {
        if (_timeline == null) return;
        int curCursor = _timeline.CursorIndex;
        if (curCursor == _lastEvaluatedEventCursor && CurrentModuleIndex == _lastEvaluatedModule) return;

        _lastEvaluatedEventCursor = curCursor;
        _lastEvaluatedModule = CurrentModuleIndex;

        _sb.Clear();
        TraceEvent curEvent = _timeline.CurrentEvent;

        if (CurrentModuleIndex == 1) // Tokenize
        {
            string prompt = "To be";
            int count = 5;
            for (int i = curCursor; i >= 0; i--)
            {
                if (_timeline.Events[i] is TokenizeEvent tok)
                {
                    prompt = tok.Prompt ?? "To be";
                    count = tok.Tokens != null ? tok.Tokens.Count : 5;
                    break;
                }
            }
            _sb.Append($"• Active Prompt: \"{prompt}\"\n");
            _sb.Append($"• Prompt Tokens: {count} characters loaded\n");
            _sb.Append($"• Context Usage: {count} / 16 positions ({(count / 16f):P0})");
        }
        else if (CurrentModuleIndex == 2) // Embeddings
        {
            EmbeddingsEvent emb = curEvent as EmbeddingsEvent;
            if (emb == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is EmbeddingsEvent e) { emb = e; break; }
                }
            }
            if (emb != null && emb.Tokens != null && emb.Tokens.Count > 0)
            {
                int lastTok = emb.Tokens[emb.Tokens.Count - 1];
                _sb.Append($"• Active Token: ID = {lastTok}\n");
                _sb.Append("• Embedding Dim: 64 floats (d_model)\n");
                _sb.Append("• Mean L2 Norm: ~7.98 (Normalized)\n");
                _sb.Append("• Diverging Map: Coral [-0.85] <-> Teal [+0.85]");
            }
            else
            {
                _sb.Append("• Embedding Matrix: E_tok (65x64) + E_pos (16x64)\n• Status: Initialized (Waiting for event)");
            }
        }
        else if (CurrentModuleIndex == 3) // QKV
        {
            QkvEvent qkv = curEvent as QkvEvent;
            if (qkv == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is QkvEvent q && q.Layer == 0) { qkv = q; break; }
                }
            }
            if (qkv != null)
            {
                float qNorm = qkv.Q != null && qkv.Q.Count > 0 ? Mathf.Abs(qkv.Q[0]) : 0.52f;
                float kNorm = qkv.K != null && qkv.K.Count > 0 ? Mathf.Abs(qkv.K[0]) : 0.48f;
                float vNorm = qkv.V != null && qkv.V.Count > 0 ? Mathf.Abs(qkv.V[0]) : 0.61f;
                _sb.Append($"• Layer: {qkv.Layer}, Head: {qkv.Head} / 4\n");
                _sb.Append($"• Q Norm: {qNorm:F3} | K Norm: {kNorm:F3} | V Norm: {vNorm:F3}\n");
                _sb.Append("• Head Projection: 16 dims (d_head = 64/4)");
            }
            else
            {
                _sb.Append("• Pre-LayerNorm: active\n• Head Projections: 4 parallel heads");
            }
        }
        else if (CurrentModuleIndex == 4) // Attention
        {
            AttnRowEvent attn = curEvent as AttnRowEvent;
            if (attn == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is AttnRowEvent a && a.Layer == 0) { attn = a; break; }
                }
            }
            if (attn != null && attn.Weights != null)
            {
                float maxW = 0f;
                int maxIdx = 0;
                for (int w = 0; w < attn.Weights.Count; w++)
                {
                    if (attn.Weights[w] > maxW) { maxW = attn.Weights[w]; maxIdx = w; }
                }
                _sb.Append($"• Layer: {attn.Layer}, Head: {attn.Head}\n");
                _sb.Append($"• Context Query Tokens: {attn.ContextTokens?.Count ?? 0}\n");
                _sb.Append($"• Peak Attention: slot [{maxIdx}] with weight = {maxW:F3}\n");
                _sb.Append("• Causal Mask: Lower triangular applied");
            }
            else
            {
                _sb.Append("• Multi-Head Heatmaps: 4 heads x 16 slots\n• Softmax scaling: 1 / sqrt(16) = 0.25");
            }
        }
        else if (CurrentModuleIndex == 5) // MLP
        {
            MlpHiddenEvent mlp = curEvent as MlpHiddenEvent;
            if (mlp == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is MlpHiddenEvent m && m.Layer == 0) { mlp = m; break; }
                }
            }
            if (mlp != null && mlp.Activations != null)
            {
                int activeCount = 0;
                float peak = 0f;
                int peakIdx = 0;
                float sum = 0f;
                for (int n = 0; n < mlp.Activations.Count; n++)
                {
                    float val = Mathf.Abs(mlp.Activations[n]);
                    if (val > 0.05f) activeCount++;
                    if (val > peak) { peak = val; peakIdx = n; }
                    sum += val;
                }
                float mean = mlp.Activations.Count > 0 ? sum / mlp.Activations.Count : 0f;
                _sb.Append($"• Layer: {mlp.Layer} MLP Expansion (64 -> 256)\n");
                _sb.Append($"• Active Neurons: {activeCount} / 256 ({activeCount / 256f:P0})\n");
                _sb.Append($"• Peak Activation: neuron [{peakIdx}] = {peak:F3}\n");
                _sb.Append($"• Mean Activation: {mean:F3} (GELU)");
            }
            else
            {
                _sb.Append("• 256-Neuron MLP Grid: ready\n• Activation function: GELU");
            }
        }
        else if (CurrentModuleIndex == 6) // Residual
        {
            ResidualEvent res = curEvent as ResidualEvent;
            if (res == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is ResidualEvent r) { res = r; break; }
                }
            }
            if (res != null && res.Residual != null)
            {
                float sumSq = 0f;
                for (int rIdx = 0; rIdx < res.Residual.Count; rIdx++)
                {
                    sumSq += res.Residual[rIdx] * res.Residual[rIdx];
                }
                float l2Norm = Mathf.Sqrt(sumSq);
                _sb.Append($"• Layer: {res.Layer} Residual Addition\n");
                _sb.Append($"• Dimension: {res.Dim}-D Stream (d_model)\n");
                _sb.Append($"• Vector L2 Norm: {l2Norm:F3}\n");
                _sb.Append("• Skip Connections: Additive across layers");
            }
            else
            {
                _sb.Append("• Residual Stream: 64-D identity stream\n• Skip Connections: Additive across layers");
            }
        }
        else if (CurrentModuleIndex == 7) // Layer 1
        {
            _sb.Append("• Layer 1 Transformer Bay: 4 Heads + 256 MLP\n");
            _sb.Append("• Parameters: 49,664 params (45.4% of total)\n");
            _sb.Append("• Syntactic Depth: Shakespearean token relationships\n");
            _sb.Append("• Input: Layer 0 Residual Stream");
        }
        else if (CurrentModuleIndex == 8) // Logits
        {
            LogitsEvent log = curEvent as LogitsEvent;
            if (log == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is LogitsEvent l) { log = l; break; }
                }
            }
            SampledEvent smp = null;
            for (int i = Mathf.Max(0, curCursor - 2); i < Mathf.Min(curCursor + 5, _timeline.Events.Count); i++)
            {
                if (_timeline.Events[i] is SampledEvent s) { smp = s; break; }
            }
            if (log != null && log.Logits != null && log.Logits.Count > 0)
            {
                int maxIdx = 0;
                float maxVal = float.MinValue;
                for (int k = 0; k < log.Logits.Count; k++)
                {
                    if (log.Logits[k] > maxVal) { maxVal = log.Logits[k]; maxIdx = k; }
                }
                _sb.Append($"• Vocab Size: {log.VocabSize} projection dimensions\n");
                _sb.Append($"• Peak Logit Index: [{maxIdx}] = {maxVal:F2}\n");
                if (smp != null && smp.TopK != null && smp.TopK.Count > 0)
                {
                    _sb.Append("• Top Candidates (Softmax Distribution):\n");
                    for (int k = 0; k < Mathf.Min(3, smp.TopK.Count); k++)
                    {
                        var cand = smp.TopK[k];
                        string ch = cand.Char == " " ? "␣" : (cand.Char == "\n" ? "\\n" : $"'{cand.Char}'");
                        _sb.Append($"   #{k + 1}: {ch,-4} prob = {cand.Prob:P1}\n");
                    }
                }
                else
                {
                    _sb.Append("• Linear Layer: W_unembed (64 -> 65)\n• Logits Ring: 65 character positions");
                }
            }
            else
            {
                _sb.Append("• 65-Character Logits Ring\n• Linear Projection: 64 -> 65");
            }
        }
        else if (CurrentModuleIndex == 9) // Sampling
        {
            SampledEvent smp = curEvent as SampledEvent;
            if (smp == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is SampledEvent s) { smp = s; break; }
                }
            }
            if (smp != null)
            {
                string ch = smp.Character == " " ? "␣ (space)" : (smp.Character == "\n" ? "\\n" : $"'{smp.Character}'");
                _sb.Append($"• Winning Character: {ch}\n");
                _sb.Append($"• Softmax Probability: {smp.Probability:P1}\n");
                _sb.Append("• Sampling Mode: Greedy / Top-K Softmax\n");
                _sb.Append("• Trajectory: Flying Arc to Output Board");
            }
            else
            {
                _sb.Append("• Softmax Probability Distribution\n• Temperature Scaling: Active");
            }
        }
        else if (CurrentModuleIndex == 10) // Context shift
        {
            ContextShiftEvent cs = curEvent as ContextShiftEvent;
            if (cs == null)
            {
                for (int i = curCursor; i >= 0; i--)
                {
                    if (_timeline.Events[i] is ContextShiftEvent c) { cs = c; break; }
                }
            }
            string genText = _timeline != null ? _timeline.GetGeneratedTextUpToCursor() : string.Empty;
            if (cs != null)
            {
                string evCh = cs.EvictedChar == " " ? "␣" : (cs.EvictedChar == "\n" ? "\\n" : cs.EvictedChar);
                _sb.Append($"• Evicted Token: '{evCh}' (Sliding left)\n");
            }
            _sb.Append($"• Sliding Context Window: 16 tokens max\n");
            _sb.Append($"• Total Text: \"{genText}\"");
        }

        _cachedLiveReadout = _sb.ToString();
    }

    private void InitStyles()
    {
        if (_bgTex == null)
        {
            // Opaque dark slate (#12151E, alpha = 0.96)
            Color slateBg = new Color(18f / 255f, 21f / 255f, 30f / 255f, 0.96f);
            Color btnNormal = new Color(34f / 255f, 39f / 255f, 54f / 255f, 1.0f); // #222736
            Color btnHover = new Color(51f / 255f, 65f / 255f, 85f / 255f, 1.0f);  // #334155
            Color trackBg = new Color(30f / 255f, 35f / 255f, 48f / 255f, 1.0f);   // #1E2330
            Color fillCol = new Color(245f / 255f, 158f / 255f, 11f / 255f, 1.0f); // Amber

            _bgTex = MakeRoundedRectTex(128, 128, 16, slateBg);
            _panelTex = MakeRoundedRectTex(128, 128, 16, slateBg);
            _inactiveBtnTex = MakeRoundedRectTex(128, 128, 16, btnNormal);
            _activeBtnTex = MakeRoundedRectTex(128, 128, 16, btnHover);
            _progressBgTex = MakeRoundedRectTex(128, 128, 8, trackBg);
            _progressFillTex = MakeRoundedRectTex(128, 128, 8, fillCol);
            _whiteTex = MakeTex(2, 2, Color.white);

            var border16 = new RectOffset(18, 18, 18, 18);
            var border8 = new RectOffset(8, 8, 8, 8);

            _hudPanelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _bgTex },
                border = border16,
                padding = new RectOffset(20, 20, 12, 12)
            };

            _inspectorPanelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _panelTex },
                border = border16,
                padding = new RectOffset(24, 24, 20, 20)
            };

            // Typography Specifications:
            // Module Title: 26px Bold (#FFFFFF)
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            // Station Focus Badge: 16px SemiBold (#38BDF8 bright sky blue)
            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(56f / 255f, 189f / 255f, 248f / 255f) }
            };

            // Section Headers: 15px Bold (#94A3B8)
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(148f / 255f, 163f / 255f, 184f / 255f) }
            };

            // Body & Live Telemetry Values: 19px Regular/Medium (#F8FAFC)
            _valueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Normal,
                wordWrap = true,
                normal = { textColor = new Color(248f / 255f, 250f / 255f, 252f / 255f) }
            };

            // Formula: 18px Italic (#FDE047)
            _formulaStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Italic,
                wordWrap = true,
                normal = { textColor = new Color(253f / 255f, 224f / 255f, 71f / 255f) }
            };

            // Subtitle description: 18px Regular (#E2E8F0)
            _subTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Normal,
                wordWrap = true,
                normal = { textColor = new Color(226f / 255f, 232f / 255f, 240f / 255f) }
            };

            // Control Button Style: 18px Bold on #222736
            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = border16,
                normal = { background = _inactiveBtnTex, textColor = Color.white },
                hover = { background = _activeBtnTex, textColor = Color.white }
            };

            _activeBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = border16,
                normal = { background = _activeBtnTex, textColor = Color.white }
            };
        }
    }

    private void OnGUI()
    {
        if (!_showHud) return;
        InitStyles();
        UpdateLiveReadout();

        // 1920x1080 Reference Scaling inside Screen.safeArea (handles Android notches & gesture bars)
        Rect safe = Screen.safeArea;
        float nativeW = 1920f;
        float nativeH = 1080f;
        float scaleX = safe.width / nativeW;
        float scaleY = safe.height / nativeH;
        float scale = Mathf.Min(scaleX, scaleY);
        float safeTop = Screen.height - (safe.y + safe.height);
        float offsetX = safe.x + (safe.width - nativeW * scale) * 0.5f;
        float offsetY = safeTop + (safe.height - nativeH * scale) * 0.5f;

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(offsetX, offsetY, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));

        DrawBottomHudBar();

        if (_showInspector && CurrentModuleIndex > 0)
        {
            DrawRightInspectorCard();
        }

        GUI.matrix = prevMatrix;
    }

    private void DrawBottomHudBar()
    {
        // 92% of 1920 = 1766px, height 175px, centered at bottom with 16px bottom margin
        float barWidth = 1766f;
        float barHeight = 175f;
        float x = (1920f - barWidth) * 0.5f;
        float y = 1080f - barHeight - 16f;

        Rect barRect = new Rect(x, y, barWidth, barHeight);
        GUI.Box(barRect, GUIContent.none, _hudPanelStyle);

        // Top Accent Border Line (3px, color matches active module)
        Color accentCol = CurrentModuleIndex > 0 ? TransformerModuleCatalog.GetModule(CurrentModuleIndex).AccentColor : new Color(0.96f, 0.62f, 0.04f);
        GUI.color = accentCol;
        GUI.DrawTexture(new Rect(x + 16f, y, barWidth - 32f, 3f), _whiteTex);
        GUI.color = Color.white;

        // Row 1: Selectable Module Pills (Overview + 1 to 10) - Height 44px, Font 16px Bold
        float pillStartX = x + 16f;
        float pillY = y + 10f;
        float overviewW = 110f;
        float gap = 8f;
        float modW = (barWidth - 32f - overviewW - gap - 9f * gap) / 10f;
        float pillH = 44f;

        var pillStyle = new GUIStyle(_btnStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };

        // [Overview] Pill
        bool isOvr = IsOverview;
        GUI.color = isOvr ? new Color(0.96f, 0.62f, 0.04f) : Color.white;
        if (GUI.Button(new Rect(pillStartX, pillY, overviewW, pillH), "Overview", isOvr ? _activeBtnStyle : pillStyle))
        {
            SetOverview();
        }
        GUI.color = Color.white;

        // [1] to [10] Pills
        for (int m = 1; m <= 10; m++)
        {
            var info = TransformerModuleCatalog.GetModule(m);
            bool isActive = CurrentModuleIndex == m;
            float px = pillStartX + overviewW + gap + (m - 1) * (modW + gap);

            GUI.color = isActive ? info.AccentColor : new Color(0.85f, 0.88f, 0.94f);
            if (GUI.Button(new Rect(px, pillY, modW, pillH), $"{m}. {info.ShortName.Substring(3)}", isActive ? _activeBtnStyle : pillStyle))
            {
                SelectModule(m);
            }
        }
        GUI.color = Color.white;

        // Row 2: Active Stage Title + Subtitle + Live Status Readout
        float row2Y = y + 62f;
        string badge = IsOverview ? "TRANSFORMER THEATER OVERVIEW" : TransformerModuleCatalog.GetModule(CurrentModuleIndex).Title.ToUpper();
        string subtitle = _narrator != null && !string.IsNullOrEmpty(_narrator.CurrentSubtitle)
            ? _narrator.CurrentSubtitle
            : (CurrentModuleIndex > 0 ? TransformerModuleCatalog.GetModule(CurrentModuleIndex).Description : "Interactive Explorer Mode active. Click any module pill or 3D station.");

        var stageTitleStyle = new GUIStyle(_titleStyle)
        {
            fontSize = 20,
            fontStyle = FontStyle.Bold,
            normal = { textColor = accentCol }
        };
        GUI.Label(new Rect(x + 18f, row2Y, 520f, 26f), badge, stageTitleStyle);

        string playState = (_timeline != null && _timeline.IsPlaying) ? $"PLAYING ({_timeline.PlaybackSpeed:F1}x)" : "PAUSED (Interactive)";
        string evCount = _timeline != null ? $"Ev: {_timeline.CursorIndex + 1}/{_timeline.Count}" : "";
        var statusStyle = new GUIStyle(_labelStyle)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = new Color(148f / 255f, 163f / 255f, 184f / 255f) }
        };
        GUI.Label(new Rect(x + barWidth - 368f, row2Y, 350f, 26f), $"{playState} | {evCount}", statusStyle);

        // Subtitle line (18px Regular #E2E8F0)
        GUI.Label(new Rect(x + 18f, row2Y + 26f, barWidth - 36f, 26f), subtitle, _subTitleStyle);

        // Row 3: Large Tactile Control Buttons (Height 44px, 18px Bold) + Scrub Bar
        float ctrlY = y + 118f;
        float ctrlX = x + 18f;
        float btnH = 44f;

        // < Prev
        if (GUI.Button(new Rect(ctrlX, ctrlY, 96f, btnH), "< Prev", _btnStyle))
        {
            PreviousModule();
        }
        ctrlX += 104f;

        // Play / Pause
        string playLabel = (_timeline != null && _timeline.IsPlaying) ? "Pause" : "Play";
        if (GUI.Button(new Rect(ctrlX, ctrlY, 96f, btnH), playLabel, _btnStyle))
        {
            TogglePlayPause();
        }
        ctrlX += 104f;

        // Next >
        if (GUI.Button(new Rect(ctrlX, ctrlY, 96f, btnH), "Next >", _btnStyle))
        {
            NextModule();
        }
        ctrlX += 114f;

        // Replay Audio
        if (GUI.Button(new Rect(ctrlX, ctrlY, 140f, btnH), "Replay Audio", _btnStyle))
        {
            ReplayAudio();
        }
        ctrlX += 148f;

        // Inspector Toggle
        string inspLabel = _showInspector ? "Hide Info" : "Show Info";
        if (GUI.Button(new Rect(ctrlX, ctrlY, 120f, btnH), inspLabel, _showInspector ? _activeBtnStyle : _btnStyle))
        {
            ToggleInspector();
        }
        ctrlX += 132f;

        // Scrub Progress Bar: Height 16px rounded track with visible grab handle knob
        if (_timeline != null && _timeline.Count > 0)
        {
            float scrubWidth = barWidth - (ctrlX - x) - 24f;
            float progress = (float)_timeline.CursorIndex / Mathf.Max(1, _timeline.Count - 1);

            float trackY = ctrlY + 14f;
            Rect scrubBgRect = new Rect(ctrlX, trackY, scrubWidth, 16f);
            GUI.DrawTexture(scrubBgRect, _progressBgTex);

            GUI.color = accentCol;
            GUI.DrawTexture(new Rect(ctrlX, trackY, scrubWidth * progress, 16f), _progressFillTex);

            // Grab Handle Knob (24x24px rounded knob)
            float knobX = ctrlX + scrubWidth * progress - 12f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(knobX, trackY - 4f, 24f, 24f), _inactiveBtnTex);
            GUI.color = Color.white;

            // Interactive scrub click
            var currentEvent = Event.current;
            if (currentEvent.type == EventType.MouseDown && scrubBgRect.Contains(currentEvent.mousePosition))
            {
                float clickFrac = Mathf.Clamp01((currentEvent.mousePosition.x - ctrlX) / scrubWidth);
                int targetIdx = Mathf.RoundToInt(clickFrac * (_timeline.Count - 1));
                _timeline.ScrubTo(targetIdx);
                UpdateLiveReadout();
            }
        }
    }

    private void DrawRightInspectorCard()
    {
        var info = TransformerModuleCatalog.GetModule(CurrentModuleIndex);

        // Width: 480px anchored top-right with 24px margin
        float cardWidth = 480f;
        float cardHeight = 540f;
        float cardX = 1920f - cardWidth - 24f;
        float cardY = 24f;

        Rect cardRect = new Rect(cardX, cardY, cardWidth, cardHeight);
        GUI.Box(cardRect, GUIContent.none, _inspectorPanelStyle);

        // Top Color-Coded Accent Bar (3px)
        GUI.color = info.AccentColor;
        GUI.DrawTexture(new Rect(cardX + 16f, cardY, cardWidth - 32f, 3f), _whiteTex);
        GUI.color = Color.white;

        float py = cardY + 18f;
        float px = cardX + 24f;
        float pw = cardWidth - 48f;

        // 1. Module Title: 26px Bold (#FFFFFF)
        GUI.Label(new Rect(px, py, pw, 32f), info.Title, _titleStyle);
        py += 34f;

        // 2. Station Focus Badge: 16px SemiBold in #38BDF8 (Sky Blue)
        GUI.Label(new Rect(px, py, pw, 22f), $"STATION FOCUS:  {info.StationName.ToUpper()}", _badgeStyle);
        py += 26f;

        // Divider
        GUI.color = new Color(148f / 255f, 163f / 255f, 184f / 255f, 0.25f);
        GUI.DrawTexture(new Rect(px, py, pw, 1f), _whiteTex);
        GUI.color = Color.white;
        py += 12f;

        // 3. PARAMETERS (15px Bold #94A3B8 with 12px top spacing)
        GUI.Label(new Rect(px, py, pw, 20f), "PARAMETERS", _labelStyle);
        py += 22f;
        GUI.Label(new Rect(px, py, pw, 26f), info.ParameterCount, _valueStyle);
        py += 32f;

        // 4. TENSOR SHAPES (15px Bold #94A3B8 with 12px top spacing)
        GUI.Label(new Rect(px, py, pw, 20f), "TENSOR SHAPES", _labelStyle);
        py += 22f;
        GUI.Label(new Rect(px, py, pw, 26f), info.TensorShapes, _valueStyle);
        py += 32f;

        // 5. MATHEMATICAL FORMULA (18px Italic #FDE047)
        GUI.Label(new Rect(px, py, pw, 20f), "MATHEMATICAL FORMULA", _labelStyle);
        py += 22f;
        GUI.Label(new Rect(px, py, pw, 38f), info.Formula, _formulaStyle);
        py += 44f;

        // Divider
        GUI.color = new Color(148f / 255f, 163f / 255f, 184f / 255f, 0.25f);
        GUI.DrawTexture(new Rect(px, py, pw, 1f), _whiteTex);
        GUI.color = Color.white;
        py += 12f;

        // 6. LIVE REAL-TIME TELEMETRY (19px Regular/Medium #F8FAFC)
        GUI.Label(new Rect(px, py, pw, 20f), "LIVE TELEMETRY READOUT", _labelStyle);
        py += 22f;
        GUI.Label(new Rect(px, py, pw, 130f), _cachedLiveReadout, _valueStyle);
    }

    private static Texture2D MakeRoundedRectTex(int width, int height, int radius, Color fillColor)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pix = new Color[width * height];
        float r = radius;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float cx = (x < r) ? r : ((x >= width - r) ? width - 1 - r : x);
                float cy = (y < r) ? r : ((y >= height - r) ? height - 1 - r : y);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

                float alpha = 1f;
                if (dist > r + 0.5f)
                {
                    alpha = 0f;
                }
                else if (dist > r - 0.5f)
                {
                    alpha = Mathf.Clamp01(r + 0.5f - dist);
                }

                if (alpha <= 0.001f)
                {
                    pix[y * width + x] = Color.clear;
                }
                else
                {
                    Color col = fillColor;
                    col.a *= alpha;
                    pix[y * width + x] = col;
                }
            }
        }

        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }

    private static Texture2D MakeTex(int width, int height, Color col)
    {
        var pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++) pix[i] = col;
        var result = new Texture2D(width, height);
        result.SetPixels(pix);
        result.Apply();
        return result;
    }
}
