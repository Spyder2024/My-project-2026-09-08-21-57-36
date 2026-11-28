namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class SamplingOutputStation : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private Transform _outputBoardRoot;
    [SerializeField] private Transform _evictionAlertTransform;
    [SerializeField] private TextMesh _headerTextMesh;
    [SerializeField] private TextMesh _promptTextMesh;
    [SerializeField] private TextMesh _generatedTextMesh;
    [SerializeField] private TextMesh _winningTokenLabel;
    [SerializeField] private TextMesh _evictionAlertLabel;
    [SerializeField] private MeshRenderer _frameRenderer;

    private string _lastDisplayedText = string.Empty;
    private float _flashTimer = 0f;
    private MaterialPropertyBlock _mpb;
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
        BuildVisualPool();
    }

    private void Start()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged += HandleCursorChanged;
            if (_timeline.CursorIndex >= 0)
            {
                HandleCursorChanged(_timeline.CursorIndex, _timeline.CurrentEvent);
            }
        }
    }

    private void OnDestroy()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged -= HandleCursorChanged;
        }
    }

    public void BuildVisualPool()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(transform.GetChild(i).gameObject);
        }

        // 1. Opaque Dark Charcoal Glass Backing Board (9.0m x 1.2m, #16181F)
        var boardObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        boardObj.name = "OutputBoard";
        boardObj.transform.SetParent(transform, false);
        boardObj.transform.localPosition = Vector3.zero;
        boardObj.transform.localScale = new Vector3(9.0f, 1.20f, 0.08f);
        _outputBoardRoot = boardObj.transform;

        var mr = boardObj.GetComponent<MeshRenderer>();
        var glassMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        glassMat.SetColor("_BaseColor", new Color(22f / 255f, 24f / 255f, 31f / 255f, 0.92f)); // #16181F
        glassMat.SetFloat("_Surface", 1); // Transparent
        glassMat.SetFloat("_Blend", 0);
        glassMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        glassMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        glassMat.SetInt("_ZWrite", 0);
        glassMat.renderQueue = 3000;
        mr.sharedMaterial = glassMat;

        // Thin Brushed Silver Emissive Border Frame (#E2E8F0)
        var frameObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        frameObj.name = "BoardFrame";
        frameObj.transform.SetParent(transform, false);
        frameObj.transform.localPosition = new Vector3(0f, 0f, 0.04f);
        frameObj.transform.localScale = new Vector3(9.08f, 1.28f, 0.03f);
        _frameRenderer = frameObj.GetComponent<MeshRenderer>();
        var frameMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        frameMat.SetColor("_BaseColor", new Color(0.88f, 0.91f, 0.94f)); // #E2E8F0
        _frameRenderer.sharedMaterial = frameMat;

        // 2. Text Container (Unscaled child to preserve crisp font aspect ratio, local z = -0.15)
        var trObj = new GameObject("TextCanvas");
        trObj.transform.SetParent(transform, false);
        trObj.transform.localPosition = new Vector3(0f, 0f, -0.15f);
        trObj.transform.localRotation = Quaternion.identity;
        trObj.transform.localScale = Vector3.one;

        // Header (Brushed Silver)
        var hGo = new GameObject("Header");
        hGo.transform.SetParent(trObj.transform, false);
        hGo.transform.localPosition = new Vector3(-4.2f, 0.40f, 0f);
        hGo.transform.localRotation = Quaternion.identity;
        hGo.transform.localScale = Vector3.one;
        _headerTextMesh = hGo.AddComponent<TextMesh>();
        _headerTextMesh.characterSize = 0.05f;
        _headerTextMesh.fontSize = 26;
        _headerTextMesh.color = new Color(0.88f, 0.91f, 0.94f); // #E2E8F0
        _headerTextMesh.anchor = TextAnchor.UpperLeft;
        _headerTextMesh.text = "5. LIVE OUTPUT CONSOLE";

        // Prompt (Slate Silver #CBD5E1)
        var pGo = new GameObject("PromptText");
        pGo.transform.SetParent(trObj.transform, false);
        pGo.transform.localPosition = new Vector3(-4.2f, 0.14f, 0f);
        pGo.transform.localRotation = Quaternion.identity;
        pGo.transform.localScale = Vector3.one;
        _promptTextMesh = pGo.AddComponent<TextMesh>();
        _promptTextMesh.characterSize = 0.055f;
        _promptTextMesh.fontSize = 28;
        _promptTextMesh.color = new Color(0.80f, 0.84f, 0.88f); // #CBD5E1
        _promptTextMesh.anchor = TextAnchor.UpperLeft;
        _promptTextMesh.text = "PROMPT: \"To be\"";

        // Generated Text (Bright Emerald #34D399)
        var gGo = new GameObject("GeneratedText");
        gGo.transform.SetParent(trObj.transform, false);
        gGo.transform.localPosition = new Vector3(-4.2f, -0.14f, 0f);
        gGo.transform.localRotation = Quaternion.identity;
        gGo.transform.localScale = Vector3.one;
        _generatedTextMesh = gGo.AddComponent<TextMesh>();
        _generatedTextMesh.characterSize = 0.06f;
        _generatedTextMesh.fontSize = 30;
        _generatedTextMesh.color = new Color(0.20f, 0.83f, 0.60f); // #34D399 Bright Emerald
        _generatedTextMesh.anchor = TextAnchor.UpperLeft;
        _generatedTextMesh.text = string.Empty;

        // 3. Winner Plate (Sleek sub-panel directly under board left: x = -2.2m, y = -0.72m, z = -0.05m)
        var plateHolder = new GameObject("WinnerPlateHolder");
        plateHolder.transform.SetParent(transform, false);
        plateHolder.transform.localPosition = new Vector3(-2.2f, -0.72f, -0.05f);
        plateHolder.transform.localRotation = Quaternion.identity;
        plateHolder.transform.localScale = Vector3.one;

        var plateMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plateMesh.name = "WinnerPlateMesh";
        plateMesh.transform.SetParent(plateHolder.transform, false);
        plateMesh.transform.localPosition = Vector3.zero;
        plateMesh.transform.localScale = new Vector3(4.2f, 0.30f, 0.06f);

        var plMr = plateMesh.GetComponent<MeshRenderer>();
        var plMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        plMat.SetColor("_BaseColor", new Color(0.08f, 0.10f, 0.14f));
        plMr.sharedMaterial = plMat;

        var lblObj = new GameObject("WinnerLabel");
        lblObj.transform.SetParent(plateHolder.transform, false);
        lblObj.transform.localPosition = new Vector3(0f, 0f, -0.05f);
        lblObj.transform.localRotation = Quaternion.identity;
        lblObj.transform.localScale = Vector3.one;
        var tm = lblObj.AddComponent<TextMesh>();
        tm.characterSize = 0.045f;
        tm.fontSize = 24;
        tm.color = new Color(0.20f, 0.83f, 0.60f); // #34D399 Bright Emerald
        tm.anchor = TextAnchor.MiddleCenter;
        tm.text = "SAMPLING ACTIVE";
        _winningTokenLabel = tm;

        // 4. Eviction Alert (Sleek sub-panel directly under board right: x = +2.2m, y = -0.72m, z = -0.05m)
        var alertHolder = new GameObject("EvictionIndicator");
        alertHolder.transform.SetParent(transform, false);
        alertHolder.transform.localPosition = new Vector3(2.2f, -0.72f, -0.05f);
        alertHolder.transform.localRotation = Quaternion.identity;
        alertHolder.transform.localScale = Vector3.one;

        var alertMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        alertMesh.name = "AlertMesh";
        alertMesh.transform.SetParent(alertHolder.transform, false);
        alertMesh.transform.localPosition = Vector3.zero;
        alertMesh.transform.localScale = new Vector3(3.2f, 0.30f, 0.06f);
        var aMr = alertMesh.GetComponent<MeshRenderer>();
        var aMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        aMat.SetColor("_BaseColor", new Color(0.14f, 0.10f, 0.08f));
        aMr.sharedMaterial = aMat;
        _evictionAlertTransform = alertHolder.transform;

        var aLblObj = new GameObject("EvictionLabel");
        aLblObj.transform.SetParent(alertHolder.transform, false);
        aLblObj.transform.localPosition = new Vector3(0f, 0f, -0.05f);
        aLblObj.transform.localRotation = Quaternion.identity;
        aLblObj.transform.localScale = Vector3.one;
        var aTm = aLblObj.AddComponent<TextMesh>();
        aTm.characterSize = 0.042f;
        aTm.fontSize = 22;
        aTm.color = new Color(0.96f, 0.62f, 0.04f); // #F59E0B Warm Amber
        aTm.anchor = TextAnchor.MiddleCenter;
        aTm.text = "EVICTION: STANDBY";
        _evictionAlertLabel = aTm;
    }

    private void Update()
    {
        // Smoothly fade border flash after sampling
        if (_flashTimer > 0f)
        {
            _flashTimer -= Time.deltaTime * 2.5f;
            float t = Mathf.Clamp01(_flashTimer);
            if (_frameRenderer != null)
            {
                Color c = Color.Lerp(new Color(0f, 0.4f, 0.8f), new Color(0f, 1f, 0.5f), t);
                _mpb.SetColor(EmissionColorId, c);
                _frameRenderer.SetPropertyBlock(_mpb);
            }
        }
    }

    private void HandleCursorChanged(int cursorIndex, TraceEvent currentEvent)
    {
        if (_timeline == null || _timeline.Events == null || cursorIndex < 0 || cursorIndex >= _timeline.Events.Count)
        {
            ResetVisuals();
            return;
        }

        string prompt = string.Empty;
        var generatedChars = new List<string>();
        SampledEvent latestSampled = null;
        ContextShiftEvent latestEvict = null;

        for (int i = 0; i <= cursorIndex; i++)
        {
            var ev = _timeline.Events[i];
            if (ev is TokenizeEvent tok)
            {
                prompt = tok.Prompt ?? string.Empty;
                generatedChars.Clear();
            }
            else if (ev is SampledEvent smp)
            {
                generatedChars.Add(smp.Character);
                latestSampled = smp;
            }
            else if (ev is ContextShiftEvent cs)
            {
                latestEvict = cs;
            }
        }

        // 1. Update Prompt Text
        if (_promptTextMesh != null)
        {
            _promptTextMesh.text = $"PROMPT: \"{prompt}\"";
        }

        // 2. Update Generated Text
        string genStr = string.Join("", generatedChars);
        if (_generatedTextMesh != null)
        {
            _generatedTextMesh.text = $"GENERATED: {genStr}";
        }

        // 3. Winning Token Plate & Frame Flash on Sampled
        if (latestSampled != null && _winningTokenLabel != null)
        {
            string ch = latestSampled.Character;
            string displayChar = ch == " " ? "␣ (space)" : (ch == "\n" ? "\\n (newline)" : $"'{ch}'");
            _winningTokenLabel.text = $"NEXT TOKEN: {displayChar}  [P = {latestSampled.Probability:P1}]";

            if (currentEvent is SampledEvent)
            {
                _flashTimer = 1.0f; // trigger flash
            }
        }

        // 4. Eviction Alert
        if (latestEvict != null && _evictionAlertLabel != null)
        {
            string evCh = latestEvict.EvictedChar;
            string disp = evCh == " " ? "␣" : (evCh == "\n" ? "\\n" : evCh);
            _evictionAlertLabel.text = $"EVICTED: '{disp}'";
        }
    }

    private void ResetVisuals()
    {
        if (_promptTextMesh != null) _promptTextMesh.text = "PROMPT: \"To be\"";
        if (_generatedTextMesh != null) _generatedTextMesh.text = string.Empty;
        if (_winningTokenLabel != null) _winningTokenLabel.text = "SAMPLING ACTIVE";
        if (_evictionAlertLabel != null) _evictionAlertLabel.text = "EVICTION: STANDBY";
    }
}
