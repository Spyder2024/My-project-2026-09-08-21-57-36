namespace TransformerXR;

using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TheaterConsoleUI : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private GoldenFixtureLoader _fixtureLoader;
    [SerializeField] private TcpTraceClient _tcpClient;

    [SerializeField] private Transform _sliderTrack;
    [SerializeField] private Transform _sliderKnob;
    [SerializeField] private TextMesh _statusLabel;
    [SerializeField] private TextMesh _playPauseButtonLabel;

    private const float TrackWidth = 2.0f;
    private bool _isDraggingSlider = false;
    private Camera _mainCamera;
    private ConsoleButtonTrigger _currentlyHoveredBtn;

    private void Awake()
    {
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
        if (_fixtureLoader == null) _fixtureLoader = FindAnyObjectByType<GoldenFixtureLoader>();
        if (_tcpClient == null) _tcpClient = FindAnyObjectByType<TcpTraceClient>();
        _mainCamera = Camera.main;

        BuildConsoleMesh();
    }

    private void Start()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged += HandleCursorChanged;
            UpdateStatusLabel(_timeline.CursorIndex, _timeline.CurrentEvent);
        }
    }

    private void OnDestroy()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged -= HandleCursorChanged;
        }
    }

    public void BuildConsoleMesh()
    {
        // Clear any existing children to prevent duplication
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        // 1. Console Desk (Matte dark-slate finish)
        var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
        desk.name = "ConsoleDesk";
        desk.transform.SetParent(transform, false);
        desk.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        desk.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
        desk.transform.localScale = new Vector3(2.8f, 0.12f, 1.4f);

        // Desk bezel styling
        var deskRenderer = desk.GetComponent<MeshRenderer>();
        var deskMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        deskMat.SetColor("_BaseColor", new Color(0.08f, 0.11f, 0.16f, 1f));
        deskRenderer.sharedMaterial = deskMat;

        // 2. High-Contrast Status Display Panel
        var statusPanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        statusPanel.name = "StatusDisplayPanel";
        statusPanel.transform.SetParent(desk.transform, false);
        statusPanel.transform.localPosition = new Vector3(0f, 0.065f, 0.42f);
        statusPanel.transform.localScale = new Vector3(2.4f, 0.02f, 0.35f);
        var panelRenderer = statusPanel.GetComponent<MeshRenderer>();
        var panelMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        panelMat.SetColor("_BaseColor", new Color(0.04f, 0.06f, 0.10f, 1f));
        panelRenderer.sharedMaterial = panelMat;

        var statusObj = new GameObject("StatusReadout");
        statusObj.transform.SetParent(statusPanel.transform, false);
        statusObj.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        statusObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var tm = statusObj.AddComponent<TextMesh>();
        tm.characterSize = 0.045f;
        tm.fontSize = 24;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.9f, 0.95f, 1f, 1f);
        _statusLabel = tm;

        // 3. Ergonomic Scrub Slider Track & Ribbon
        var trackObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trackObj.name = "ScrubTrack";
        trackObj.transform.SetParent(desk.transform, false);
        trackObj.transform.localPosition = new Vector3(0f, 0.08f, 0.12f);
        trackObj.transform.localScale = new Vector3(TrackWidth, 0.025f, 0.08f);
        var trackRenderer = trackObj.GetComponent<MeshRenderer>();
        var trackMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        trackMat.SetColor("_BaseColor", new Color(0.15f, 0.20f, 0.28f, 1f));
        trackRenderer.sharedMaterial = trackMat;
        _sliderTrack = trackObj.transform;

        // Scrub Knob (Glow cyan)
        var knobObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        knobObj.name = "ScrubKnob";
        knobObj.transform.SetParent(_sliderTrack, false);
        knobObj.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        knobObj.transform.localScale = new Vector3(0.08f, 1.6f, 0.08f);
        var knobRenderer = knobObj.GetComponent<MeshRenderer>();
        var knobMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        knobMat.SetColor("_BaseColor", new Color(0.1f, 0.8f, 1f, 1f));
        knobMat.SetColor("_EmissionColor", new Color(0.05f, 0.4f, 0.8f, 1f));
        knobRenderer.sharedMaterial = knobMat;
        _sliderKnob = knobObj.transform;

        // 4. Primary Playback Buttons (Row 1)
        CreateConsoleButton(desk.transform, new Vector3(-0.75f, 0.09f, -0.15f), "PlayPauseBtn", "Play/Pause", () => OnPlayPauseClicked());
        CreateConsoleButton(desk.transform, new Vector3(-0.30f, 0.09f, -0.15f), "StepBackBtn", "◀ Step Back", () => OnStepBackClicked());
        CreateConsoleButton(desk.transform, new Vector3(0.15f, 0.09f, -0.15f), "StepFwdBtn", "Step Fwd ▶", () => OnStepFwdClicked());
        CreateConsoleButton(desk.transform, new Vector3(0.60f, 0.09f, -0.15f), "ReloadBtn", "↺ Reload Fixture", () => OnReloadClicked());
        CreateConsoleButton(desk.transform, new Vector3(1.05f, 0.09f, -0.15f), "VignetteBtn", "◐ Vignette", () => OnVignetteClicked());

        // 5. Preset Prompts & Speed Buttons (Row 2 - Hardened Ergonomics)
        CreateConsoleButton(desk.transform, new Vector3(-0.75f, 0.09f, -0.42f), "Prompt1Btn", "\"To be...\"", () => SendPresetPrompt("To be, or not to be", 25));
        CreateConsoleButton(desk.transform, new Vector3(-0.30f, 0.09f, -0.42f), "Prompt2Btn", "\"Shall I compare...\"", () => SendPresetPrompt("Shall I compare thee to a summer's day?", 25));
        CreateConsoleButton(desk.transform, new Vector3(0.15f, 0.09f, -0.42f), "Prompt3Btn", "\"O Romeo...\"", () => SendPresetPrompt("O Romeo, Romeo! wherefore art thou Romeo?", 25));
        CreateConsoleButton(desk.transform, new Vector3(0.60f, 0.09f, -0.42f), "SpeedDownBtn", "Speed 0.5x", () => ChangeSpeed(0.5f));
        CreateConsoleButton(desk.transform, new Vector3(1.05f, 0.09f, -0.42f), "SpeedUpBtn", "Speed 2.0x", () => ChangeSpeed(2.0f));
    }

    private void CreateConsoleButton(Transform parent, Vector3 localPos, string name, string labelText, System.Action onClick)
    {
        var btn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        btn.name = name;
        btn.transform.SetParent(parent, false);
        btn.transform.localPosition = localPos;
        btn.transform.localScale = new Vector3(0.38f, 0.08f, 0.20f);

        var mr = btn.GetComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.26f, 1f));
        mr.sharedMaterial = mat;

        var lblObj = new GameObject("Label");
        lblObj.transform.SetParent(btn.transform, false);
        lblObj.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        lblObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var tm = lblObj.AddComponent<TextMesh>();
        tm.characterSize = 0.038f;
        tm.fontSize = 20;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = new Color(0.3f, 0.85f, 1f, 1f);
        tm.text = labelText;

        if (name == "PlayPauseBtn") _playPauseButtonLabel = tm;

        var trigger = btn.AddComponent<ConsoleButtonTrigger>();
        trigger.Init(onClick, new Color(0.14f, 0.18f, 0.26f, 1f), new Color(0.18f, 0.40f, 0.65f, 1f));
    }

    public void OnPlayPauseClicked()
    {
        if (_timeline != null)
        {
            _timeline.TogglePlay();
            UpdateStatusLabel(_timeline.CursorIndex, _timeline.CurrentEvent);
        }
    }

    public void OnStepBackClicked()
    {
        if (_timeline != null) _timeline.StepBackward();
    }

    public void OnStepFwdClicked()
    {
        if (_timeline != null) _timeline.StepForward();
    }

    public void OnReloadClicked()
    {
        if (_fixtureLoader != null) _fixtureLoader.LoadFixture();
    }

    public void OnVignetteClicked()
    {
        var vignette = FindAnyObjectByType<ComfortVignetteController>();
        if (vignette != null) vignette.ToggleVignette();
    }

    public void SendPresetPrompt(string prompt, int maxTokens)
    {
        if (_tcpClient != null)
        {
            _tcpClient.SendRun(prompt, maxTokens, 0f, null, 42);
        }
    }

    public void ChangeSpeed(float multiplier)
    {
        if (_timeline != null)
        {
            _timeline.PlaybackSpeed = Mathf.Clamp(_timeline.PlaybackSpeed * multiplier, 0.25f, 8.0f);
            UpdateStatusLabel(_timeline.CursorIndex, _timeline.CurrentEvent);
        }
    }

    private void HandleCursorChanged(int cursorIndex, TraceEvent currentEvent)
    {
        UpdateStatusLabel(cursorIndex, currentEvent);
        UpdateKnobPosition(cursorIndex);
    }

    private void UpdateStatusLabel(int cursorIndex, TraceEvent currentEvent)
    {
        if (_statusLabel == null || _timeline == null) return;

        string state = _timeline.IsPlaying ? "<color=#22C55E>● PLAYING</color>" : "<color=#EAB308>❚❚ PAUSED</color>";
        string evName = currentEvent != null ? currentEvent.EventName : "None";
        int total = _timeline.Count;
        int current = Mathf.Clamp(cursorIndex + 1, 0, total);

        _statusLabel.text = $"TransformerXR Theater | {state} | [{current}/{total}]\nCurrent Event: <b>{evName}</b> | Speed: {_timeline.PlaybackSpeed:F1}x";

        if (_playPauseButtonLabel != null)
        {
            _playPauseButtonLabel.text = _timeline.IsPlaying ? "Pause ❚❚" : "Play ▶";
        }
    }

    private void UpdateKnobPosition(int cursorIndex)
    {
        if (_sliderKnob == null || _timeline == null || _timeline.Count <= 1) return;
        float t = (float)cursorIndex / (_timeline.Count - 1);
        float localX = Mathf.Lerp(-0.5f, 0.5f, t);
        _sliderKnob.localPosition = new Vector3(localX, 0.6f, 0f);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && _timeline != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame) OnPlayPauseClicked();
            if (keyboard.rightArrowKey.wasPressedThisFrame) OnStepFwdClicked();
            if (keyboard.leftArrowKey.wasPressedThisFrame) OnStepBackClicked();
            if (keyboard.rKey.wasPressedThisFrame) OnReloadClicked();
            if (keyboard.vKey.wasPressedThisFrame) OnVignetteClicked();
            if (keyboard.digit1Key.wasPressedThisFrame) SendPresetPrompt("To be, or not to be", 25);
            if (keyboard.digit2Key.wasPressedThisFrame) SendPresetPrompt("Shall I compare thee to a summer's day?", 25);
            if (keyboard.digit3Key.wasPressedThisFrame) SendPresetPrompt("O Romeo, Romeo! wherefore art thou Romeo?", 25);
        }

        // Mouse hover and interaction on Desktop
        var mouse = Mouse.current;
        if (mouse != null && _sliderTrack != null)
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera != null)
            {
                Ray ray = _mainCamera.ScreenPointToRay(mouse.position.ReadValue());
                bool hitSomething = Physics.Raycast(ray, out RaycastHit hit);

                // Update Button Hover State
                ConsoleButtonTrigger hoveredBtn = hitSomething ? hit.collider.GetComponent<ConsoleButtonTrigger>() : null;
                if (hoveredBtn != _currentlyHoveredBtn)
                {
                    if (_currentlyHoveredBtn != null) _currentlyHoveredBtn.SetHover(false);
                    _currentlyHoveredBtn = hoveredBtn;
                    if (_currentlyHoveredBtn != null) _currentlyHoveredBtn.SetHover(true);
                }

                // Handle Click & Drag
                if (mouse.leftButton.wasPressedThisFrame && hitSomething)
                {
                    if (hoveredBtn != null) hoveredBtn.ExecuteClick();

                    if (hit.collider.transform == _sliderTrack || hit.collider.transform == _sliderKnob)
                    {
                        _isDraggingSlider = true;
                    }
                }
                else if (mouse.leftButton.wasReleasedThisFrame)
                {
                    _isDraggingSlider = false;
                }

                if (_isDraggingSlider && _timeline != null && _timeline.Count > 0)
                {
                    Plane trackPlane = new Plane(_sliderTrack.up, _sliderTrack.position);
                    if (trackPlane.Raycast(ray, out float enter))
                    {
                        Vector3 hitPoint = ray.GetPoint(enter);
                        Vector3 localPoint = _sliderTrack.InverseTransformPoint(hitPoint);
                        float normalizedT = Mathf.Clamp01(localPoint.x + 0.5f);
                        _timeline.ScrubNormalized(normalizedT);
                    }
                }
            }
        }
    }
}

public sealed class ConsoleButtonTrigger : MonoBehaviour
{
    private System.Action _onClick;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Color _normalColor = new Color(0.14f, 0.18f, 0.26f, 1f);
    private Color _hoverColor = new Color(0.18f, 0.40f, 0.65f, 1f);
    private Color _pressedColor = new Color(0.95f, 0.65f, 0.15f, 1f);
    private Color _disabledColor = new Color(0.08f, 0.10f, 0.14f, 1f);

    private bool _isHovered = false;
    private bool _isPressed = false;
    private bool _isEnabled = true;

    public void Init(System.Action onClick, Color? normalColor = null, Color? hoverColor = null)
    {
        _onClick = onClick;
        _renderer = GetComponent<MeshRenderer>();
        _mpb = new MaterialPropertyBlock();
        if (normalColor.HasValue) _normalColor = normalColor.Value;
        if (hoverColor.HasValue) _hoverColor = hoverColor.Value;
        ApplyVisualState();
    }

    public void SetHover(bool hover)
    {
        if (_isHovered == hover) return;
        _isHovered = hover;
        ApplyVisualState();
    }

    public void SetPressed(bool pressed)
    {
        if (_isPressed == pressed) return;
        _isPressed = pressed;
        ApplyVisualState();
    }

    public void SetEnabled(bool enabled)
    {
        _isEnabled = enabled;
        ApplyVisualState();
    }

    private void ApplyVisualState()
    {
        if (_renderer == null) _renderer = GetComponent<MeshRenderer>();
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        Color col = !_isEnabled ? _disabledColor : (_isPressed ? _pressedColor : (_isHovered ? _hoverColor : _normalColor));
        Color emission = !_isEnabled ? Color.black : (_isPressed ? _pressedColor * 0.8f : (_isHovered ? _hoverColor * 0.5f : Color.black));

        _mpb.SetColor(BaseColorId, col);
        _mpb.SetColor(EmissionColorId, emission);
        _renderer.SetPropertyBlock(_mpb);
    }

    public void ExecuteClick()
    {
        if (!_isEnabled) return;
        StartCoroutine(ClickPulse());
        _onClick?.Invoke();
    }

    private System.Collections.IEnumerator ClickPulse()
    {
        SetPressed(true);
        yield return new WaitForSeconds(0.12f);
        SetPressed(false);
    }
}
