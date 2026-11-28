namespace TransformerXR;

using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlaybackDebugController : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private GoldenFixtureLoader _fixtureLoader;
    [SerializeField] private TcpTraceClient _tcpClient;
    [SerializeField] private AudioNarrator _narrator;
    [SerializeField] private bool _showOverlay = true;

    private Texture2D _bgTex;
    private Texture2D _progressBgTex;
    private Texture2D _progressFillTex;
    private GUIStyle _panelStyle;
    private GUIStyle _badgeStyle;
    private GUIStyle _subtitleStyle;
    private GUIStyle _infoStyle;
    private GUIStyle _hotkeyStyle;

    private void Awake()
    {
        if (_timeline == null) _timeline = GetComponent<TraceTimeline>() ?? FindAnyObjectByType<TraceTimeline>();
        if (_fixtureLoader == null) _fixtureLoader = GetComponent<GoldenFixtureLoader>() ?? FindAnyObjectByType<GoldenFixtureLoader>();
        if (_tcpClient == null) _tcpClient = GetComponent<TcpTraceClient>() ?? FindAnyObjectByType<TcpTraceClient>();
        if (_narrator == null) _narrator = GetComponent<AudioNarrator>() ?? FindAnyObjectByType<AudioNarrator>();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.hKey.wasPressedThisFrame)
        {
            _showOverlay = !_showOverlay;
        }

        if (_timeline != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                _timeline.TogglePlay();
            }

            if (keyboard.rightArrowKey.wasPressedThisFrame)
            {
                _timeline.StepForward();
            }

            if (keyboard.leftArrowKey.wasPressedThisFrame)
            {
                _timeline.StepBackward();
            }
        }

        if (_fixtureLoader != null && keyboard.rKey.wasPressedThisFrame)
        {
            _fixtureLoader.LoadFixture();
        }

        if (_tcpClient != null && keyboard.lKey.wasPressedThisFrame)
        {
            _tcpClient.SendRun("To be", 3, 0f, null, 42);
        }
    }

    private void InitStyles()
    {
        if (_bgTex == null)
        {
            _bgTex = MakeTex(2, 2, new Color(17f / 255f, 18f / 255f, 22f / 255f, 0.92f)); // #111216 Neutral dark charcoal
            _progressBgTex = MakeTex(2, 2, new Color(26f / 255f, 29f / 255f, 36f / 255f, 0.9f));
            _progressFillTex = MakeTex(2, 2, new Color(245f / 255f, 158f / 255f, 11f / 255f, 1f)); // #F59E0B Warm Amber

            _panelStyle = new GUIStyle
            {
                normal = { background = _bgTex },
                padding = new RectOffset(16, 16, 10, 10)
            };

            _badgeStyle = new GUIStyle
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.96f, 0.62f, 0.04f) } // #F59E0B Warm Amber
            };

            _subtitleStyle = new GUIStyle
            {
                fontSize = 15,
                fontStyle = FontStyle.Normal,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            _infoStyle = new GUIStyle
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.70f, 0.74f, 0.80f) } // #94A3B8 Neutral slate
            };

            _hotkeyStyle = new GUIStyle
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                normal = { textColor = new Color(0.50f, 0.55f, 0.62f) } // #64748B
            };
        }
    }

    private void OnGUI()
    {
        if (!_showOverlay || _timeline == null) return;
        InitStyles();

        float barWidth = Mathf.Min(980f, Screen.width - 40f);
        float barHeight = 108f;
        float x = (Screen.width - barWidth) * 0.5f;
        float y = Screen.height - barHeight - 14f;

        Rect barRect = new Rect(x, y, barWidth, barHeight);
        GUI.Box(barRect, GUIContent.none, _panelStyle);

        // Thin Warm Amber border line on top of HUD (#F59E0B)
        GUI.color = new Color(0.96f, 0.62f, 0.04f, 0.8f);
        GUI.DrawTexture(new Rect(x, y, barWidth, 2f), _progressFillTex);
        GUI.color = Color.white;

        // Stage Badge & Playback Status
        string badge = GetCurrentStageBadge();
        string stateStr = _timeline.IsPlaying ? $"PLAYING ({_timeline.PlaybackSpeed:F1}x)" : "PAUSED (Scrub Mode)";
        string countStr = $"Events: {_timeline.CursorIndex + 1} / {_timeline.Count}";

        GUI.Label(new Rect(x + 16f, y + 8f, 400f, 20f), badge, _badgeStyle);
        GUI.Label(new Rect(x + barWidth - 416f, y + 8f, 400f, 20f), $"{stateStr} | {countStr}", _infoStyle);

        // Live Narration Subtitle (Clean padding, 2 lines max, never overlapping progress bar)
        string subtitle = _narrator != null && !string.IsNullOrEmpty(_narrator.CurrentSubtitle)
            ? _narrator.CurrentSubtitle
            : GetFallbackEventSubtitle();
        GUI.Label(new Rect(x + 16f, y + 30f, barWidth - 32f, 38f), subtitle, _subtitleStyle);

        // Progress Bar
        float progressY = y + 74f;
        float progressWidth = barWidth - 32f;
        float progressHeight = 5f;
        GUI.DrawTexture(new Rect(x + 16f, progressY, progressWidth, progressHeight), _progressBgTex);

        float pct = _timeline.Count > 0 ? (float)(_timeline.CursorIndex + 1) / _timeline.Count : 0f;
        if (pct > 0f)
        {
            GUI.DrawTexture(new Rect(x + 16f, progressY, progressWidth * pct, progressHeight), _progressFillTex);
        }

        // Hotkeys legend
        GUI.Label(new Rect(x + 16f, y + 84f, barWidth - 32f, 18f),
            "[Space] Play/Pause  |  [Right/Left] Step  |  [R] Reload Fixture  |  [L] Live TCP  |  [H] Toggle HUD", _hotkeyStyle);
    }

    private string GetCurrentStageBadge()
    {
        var cur = _timeline != null ? _timeline.CurrentEvent : null;
        if (cur == null)
        {
            return _narrator != null && !string.IsNullOrEmpty(_narrator.CurrentBadge)
                ? $"[{_narrator.CurrentBadge}]"
                : "[INFERENCE TELEMETRY]";
        }

        return cur switch
        {
            TokenizeEvent => "[TOKENIZE — Input Characters]",
            EmbeddingsEvent => "[EMBEDDINGS — 64-D Vectors]",
            QkvEvent qkv => $"[QKV PROJECTION — Layer {qkv.Layer}, Head {qkv.Head}]",
            AttnRowEvent attn => $"[ATTN ROW — Layer {attn.Layer}, Head {attn.Head}]",
            MlpHiddenEvent mlp => $"[MLP ACTIVATIONS — Layer {mlp.Layer}, 256 Neurons]",
            ResidualEvent res => $"[RESIDUAL STREAM — Layer {res.Layer}]",
            LogitsEvent => "[LOGITS — 65 Vocabulary Scores]",
            SampledEvent smp => $"[SAMPLED TOKEN — Winner: '{smp.Character}']",
            ContextShiftEvent cs => $"[CONTEXT SHIFT — Evicted: '{cs.EvictedChar}']",
            _ => $"[{cur.EventType}]"
        };
    }

    private string GetFallbackEventSubtitle()
    {
        var cur = _timeline.CurrentEvent;
        if (cur == null) return "Ready. Press Space to play inference telemetry.";
        if (cur is SampledEvent smp) return $"Next character sampled: '{smp.Character}' (P = {smp.Probability:P1})";
        if (cur is ContextShiftEvent cs) return $"Context shift evicted token '{cs.EvictedChar}', maintaining 16-token window.";
        return $"Simulating {cur.EventType} ({cur.EventName}).";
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

    private void OnDestroy()
    {
        if (_bgTex != null) Destroy(_bgTex);
        if (_progressBgTex != null) Destroy(_progressBgTex);
        if (_progressFillTex != null) Destroy(_progressFillTex);
    }
}
