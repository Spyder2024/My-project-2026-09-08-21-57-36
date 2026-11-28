namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class ResidualLogitsStation : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private Transform _conduitRoot;
    [SerializeField] private Transform _ringRoot;
    [SerializeField] private Material _conduitMaterial;
    [SerializeField] private Material _ringMaterial;
    [SerializeField] private SamplingOutputStation _outputStation;

    private const int VocabSize = 65;
    private const float RingRadius = 1.20f;

    // Straight horizontal residual rail at Y = 0.25, Z = -0.35 running from X = -8.4 to X = +8.4
    private LineRenderer _conduitLine;
    private const int NumEnergyPackets = 10;
    private readonly Transform[] _energyPackets = new Transform[NumEnergyPackets];
    private readonly MeshRenderer[] _packetRenderers = new MeshRenderer[NumEnergyPackets];
    private float[] _packetProgress = new float[NumEnergyPackets];
    private bool _packetsActive = false;

    // Logits Ring (Left half, facing straight toward -Z, radius 1.05m)
    private readonly Transform[] _logitsBars = new Transform[VocabSize];
    private readonly MeshRenderer[] _logitsRenderers = new MeshRenderer[VocabSize];
    private readonly TextMesh[] _logitsLabels = new TextMesh[VocabSize];
    private readonly float[] _currentLengths = new float[VocabSize];
    private readonly float[] _targetLengths = new float[VocabSize];
    private readonly Color[] _currentColors = new Color[VocabSize];
    private readonly Color[] _targetColors = new Color[VocabSize];

    // Top-5 Probability Bars (Right half)
    private Transform _topKRoot;
    private const int TopKCount = 5;
    private readonly Transform[] _topKBars = new Transform[TopKCount];
    private readonly TextMesh[] _topKRankLabels = new TextMesh[TopKCount];
    private readonly TextMesh[] _topKProbLabels = new TextMesh[TopKCount];
    private readonly MeshRenderer[] _topKBarRenderers = new MeshRenderer[TopKCount];

    // Flight Arc (Pooled tile flying from winning logit to Output Board)
    private Transform _flightTile;
    private TextMesh _flightLabel;
    private bool _isFlying = false;
    private float _flightTimer = 0f;
    private const float FlightDuration = 0.75f;
    private Vector3 _flightP0;
    private Vector3 _flightP1;
    private Vector3 _flightP2;

    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Palette: Slate (#334155), Amber (#F59E0B), Bright Emerald (#34D399), Gold (#FDE047)
    private static readonly Color SlateColor = new Color(51f / 255f, 65f / 255f, 85f / 255f);
    private static readonly Color AmberColor = new Color(245f / 255f, 158f / 255f, 11f / 255f);
    private static readonly Color BrightEmerald = new Color(52f / 255f, 211f / 255f, 153f / 255f);
    private static readonly Color WarmGoldSpark = new Color(253f / 255f, 224f / 255f, 71f / 255f);

    public Transform GetLogitBarTransform(int tokenIndex)
    {
        if (tokenIndex >= 0 && tokenIndex < VocabSize) return _logitsBars[tokenIndex];
        return null;
    }

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
        if (_outputStation == null) _outputStation = FindAnyObjectByType<SamplingOutputStation>();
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

        // 1. Straight horizontal residual rail at Y = 0.25, Z = -0.35 from X = -8.4 to X = +8.4
        if (_conduitRoot == null)
        {
            var cObj = new GameObject("ResidualConduit");
            cObj.transform.SetParent(transform, false);
            cObj.transform.localPosition = Vector3.zero;
            _conduitRoot = cObj.transform;
        }

        for (int i = _conduitRoot.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(_conduitRoot.GetChild(i).gameObject);
        }

        // Straight horizontal LineRenderer in world space
        var trackObj = new GameObject("ConduitTrack");
        trackObj.transform.SetParent(_conduitRoot, false);
        _conduitLine = trackObj.AddComponent<LineRenderer>();
        _conduitLine.useWorldSpace = true;
        _conduitLine.startWidth = 0.05f;
        _conduitLine.endWidth = 0.05f;
        _conduitLine.positionCount = 2;
        _conduitLine.SetPosition(0, new Vector3(-8.4f, 0.25f, -0.35f));
        _conduitLine.SetPosition(1, new Vector3(8.4f, 0.25f, -0.35f));

        if (_conduitMaterial != null) _conduitLine.sharedMaterial = _conduitMaterial;

        // Traveling spark pulses: Warm Gold (#FDE047), scale = 0.14m
        var goldMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        goldMat.SetColor("_BaseColor", WarmGoldSpark);

        for (int p = 0; p < NumEnergyPackets; p++)
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = $"Packet_{p}";
            orb.transform.SetParent(_conduitRoot, false);
            orb.transform.localScale = Vector3.one * 0.14f;
            var mr = orb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = goldMat;
            _energyPackets[p] = orb.transform;
            _packetRenderers[p] = mr;
            _packetProgress[p] = (float)p / NumEnergyPackets;
            orb.SetActive(false);
        }

        // 2. 65-Segment Logits Ring on Left Half (X = -1.05m, Radius 0.95m)
        if (_ringRoot == null)
        {
            var rObj = new GameObject("LogitsRing");
            rObj.transform.SetParent(transform, false);
            rObj.transform.localPosition = new Vector3(-1.05f, 0f, -0.25f);
            rObj.transform.localRotation = Quaternion.identity;
            _ringRoot = rObj.transform;
        }
        else
        {
            _ringRoot.localPosition = new Vector3(-1.05f, 0f, -0.25f);
            _ringRoot.localRotation = Quaternion.identity;
        }

        for (int i = _ringRoot.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(_ringRoot.GetChild(i).gameObject);
        }

        // Header for Logits Ring
        var ringHdrObj = new GameObject("RingHeader");
        ringHdrObj.transform.SetParent(_ringRoot, false);
        ringHdrObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        var ringHdrTm = ringHdrObj.AddComponent<TextMesh>();
        ringHdrTm.text = "LOGITS RING (64 -> 65)";
        ringHdrTm.fontSize = 20;
        ringHdrTm.characterSize = 0.035f;
        ringHdrTm.anchor = TextAnchor.MiddleCenter;
        ringHdrTm.color = BrightEmerald;

        float actualRadius = 0.92f;
        float angleStep = (2f * Mathf.PI) / VocabSize;

        for (int i = 0; i < VocabSize; i++)
        {
            float angle = i * angleStep;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = $"Logit_{i}";
            bar.transform.SetParent(_ringRoot, false);
            bar.transform.localPosition = new Vector3(cos * actualRadius, sin * actualRadius, 0f);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f);
            bar.transform.localScale = new Vector3(0.040f, 0.08f, 0.040f);

            var mr = bar.GetComponent<MeshRenderer>();
            if (_ringMaterial != null) mr.sharedMaterial = _ringMaterial;
            _logitsBars[i] = bar.transform;
            _logitsRenderers[i] = mr;
            _currentLengths[i] = 0.08f;
            _targetLengths[i] = 0.08f;
            _currentColors[i] = SlateColor;
            _targetColors[i] = _currentColors[i];

            // Upright unscaled label around rim
            var lblObj = new GameObject($"Char_{i}");
            lblObj.transform.SetParent(_ringRoot, false);
            lblObj.transform.localPosition = new Vector3(cos * (actualRadius + 0.25f), sin * (actualRadius + 0.25f), -0.02f);
            lblObj.transform.localRotation = Quaternion.identity;
            lblObj.transform.localScale = Vector3.one;

            var tm = lblObj.AddComponent<TextMesh>();
            tm.characterSize = 0.040f;
            tm.fontSize = 22;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.text = GetVocabChar(i);
            _logitsLabels[i] = tm;
            lblObj.SetActive(false);
        }

        // 3. Top-5 Probability Bars on Right Half (X = +1.05m)
        if (_topKRoot == null)
        {
            var tkObj = new GameObject("TopK_SamplerDeck");
            tkObj.transform.SetParent(transform, false);
            tkObj.transform.localPosition = new Vector3(1.05f, 0f, -0.25f);
            tkObj.transform.localRotation = Quaternion.identity;
            _topKRoot = tkObj.transform;
        }
        else
        {
            _topKRoot.localPosition = new Vector3(1.05f, 0f, -0.25f);
            _topKRoot.localRotation = Quaternion.identity;
        }

        for (int i = _topKRoot.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(_topKRoot.GetChild(i).gameObject);
        }

        // Header for Top-K
        var tkHdrObj = new GameObject("TopKHeader");
        tkHdrObj.transform.SetParent(_topKRoot, false);
        tkHdrObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        var tkHdrTm = tkHdrObj.AddComponent<TextMesh>();
        tkHdrTm.text = "SOFTMAX SAMPLER (T=0.8, Top-5)";
        tkHdrTm.fontSize = 20;
        tkHdrTm.characterSize = 0.035f;
        tkHdrTm.anchor = TextAnchor.MiddleCenter;
        tkHdrTm.color = BrightEmerald;

        for (int k = 0; k < TopKCount; k++)
        {
            float barY = 0.50f - k * 0.24f;

            // Rank label on left
            var rkObj = new GameObject($"Rank_{k}");
            rkObj.transform.SetParent(_topKRoot, false);
            rkObj.transform.localPosition = new Vector3(-0.75f, barY, 0f);
            var rkTm = rkObj.AddComponent<TextMesh>();
            rkTm.text = $"#{k + 1}: -";
            rkTm.fontSize = 22;
            rkTm.characterSize = 0.040f;
            rkTm.anchor = TextAnchor.MiddleLeft;
            rkTm.color = Color.white;
            _topKRankLabels[k] = rkTm;

            // Bar mesh
            var bObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bObj.name = $"Bar_{k}";
            bObj.transform.SetParent(_topKRoot, false);
            bObj.transform.localPosition = new Vector3(-0.15f + 0.25f, barY, 0f);
            bObj.transform.localScale = new Vector3(0.50f, 0.12f, 0.05f);
            var bMr = bObj.GetComponent<MeshRenderer>();
            var bMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            bMat.SetColor("_BaseColor", BrightEmerald);
            bMr.sharedMaterial = bMat;
            _topKBars[k] = bObj.transform;
            _topKBarRenderers[k] = bMr;

            // Percentage label on right
            var pbObj = new GameObject($"Prob_{k}");
            pbObj.transform.SetParent(_topKRoot, false);
            pbObj.transform.localPosition = new Vector3(0.65f, barY, 0f);
            var pbTm = pbObj.AddComponent<TextMesh>();
            pbTm.text = "0.0%";
            pbTm.fontSize = 20;
            pbTm.characterSize = 0.035f;
            pbTm.anchor = TextAnchor.MiddleLeft;
            pbTm.color = Color.white;
            _topKProbLabels[k] = pbTm;
        }

        // 4. Pooled Flight Badge: Bright Emerald (#34D399)
        var flightObj = new GameObject("FlightTile");
        flightObj.transform.SetParent(transform, false);
        flightObj.transform.localScale = Vector3.one;

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Body";
        cube.transform.SetParent(flightObj.transform, false);
        cube.transform.localPosition = Vector3.zero;
        cube.transform.localScale = new Vector3(0.32f, 0.18f, 0.32f);
        var fmr = cube.GetComponent<MeshRenderer>();
        var fMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        fMat.SetColor("_BaseColor", BrightEmerald);
        fmr.sharedMaterial = fMat;

        var fLblObj = new GameObject("Label");
        fLblObj.transform.SetParent(flightObj.transform, false);
        fLblObj.transform.localPosition = new Vector3(0f, 0.20f, 0f);
        fLblObj.transform.localRotation = Quaternion.identity;
        fLblObj.transform.localScale = Vector3.one;

        _flightLabel = fLblObj.AddComponent<TextMesh>();
        _flightLabel.characterSize = 0.055f;
        _flightLabel.fontSize = 28;
        _flightLabel.anchor = TextAnchor.MiddleCenter;
        _flightLabel.color = Color.black;

        _flightTile = flightObj.transform;
        flightObj.SetActive(false);
    }

    private void Update()
    {
        float dt = Time.deltaTime * 12.0f;

        // 1. Interpolate logit bars (Capped to max 0.55m)
        for (int i = 0; i < VocabSize; i++)
        {
            if (_logitsBars[i] == null) continue;
            float curL = _currentLengths[i];
            float targetL = _targetLengths[i];
            if (Mathf.Abs(curL - targetL) > 0.002f)
            {
                curL = Mathf.Lerp(curL, targetL, dt);
                _currentLengths[i] = curL;
                _logitsBars[i].localScale = new Vector3(_logitsBars[i].localScale.x, curL, _logitsBars[i].localScale.z);
            }

            _currentColors[i] = Color.Lerp(_currentColors[i], _targetColors[i], dt);
            if (_logitsRenderers[i] != null)
            {
                _mpb.SetColor(BaseColorId, _currentColors[i]);
                _mpb.SetColor(EmissionColorId, _currentColors[i] * 1.5f);
                _logitsRenderers[i].SetPropertyBlock(_mpb);
            }
        }

        // 2. Animate traveling gold sparks along the horizontal rail
        if (_packetsActive)
        {
            for (int p = 0; p < NumEnergyPackets; p++)
            {
                _packetProgress[p] += Time.deltaTime * 0.65f;
                if (_packetProgress[p] > 1f) _packetProgress[p] -= 1f;

                float xPos = Mathf.Lerp(-8.4f, 8.4f, _packetProgress[p]);
                if (_energyPackets[p] != null)
                {
                    _energyPackets[p].position = new Vector3(xPos, 0.25f, -0.35f);
                }
            }
        }

        // 3. Animate flight arc (Bezier curve P0 -> P1 -> P2)
        if (_isFlying && _flightTile != null)
        {
            _flightTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_flightTimer / FlightDuration);

            float u = 1f - t;
            Vector3 pos = u * u * _flightP0 + 2f * u * t * _flightP1 + t * t * _flightP2;
            _flightTile.position = pos;
            _flightTile.Rotate(0f, Time.deltaTime * 360f, 0f, Space.World);

            if (t >= 1f)
            {
                _isFlying = false;
                _flightTile.gameObject.SetActive(false);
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

        ResidualEvent latestResidual = null;
        LogitsEvent latestLogits = null;
        SampledEvent latestSampled = null;

        for (int i = 0; i <= cursorIndex; i++)
        {
            var ev = _timeline.Events[i];
            if (ev is ResidualEvent res) latestResidual = res;
            else if (ev is LogitsEvent log) latestLogits = log;
            else if (ev is SampledEvent smp) latestSampled = smp;
        }

        // 1. Residual Conduit activation
        if (latestResidual != null)
        {
            _packetsActive = true;
            for (int p = 0; p < NumEnergyPackets; p++)
            {
                if (_energyPackets[p] != null) _energyPackets[p].gameObject.SetActive(true);
            }
        }

        // 2. Logits Ring
        if (latestLogits != null && latestLogits.Logits != null)
        {
            int count = Mathf.Min(latestLogits.Logits.Count, VocabSize);

            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                float v = latestLogits.Logits[i];
                if (v < min) min = v;
                if (v > max) max = v;
            }
            float range = Mathf.Max(max - min, 1e-4f);

            int winnerId = latestSampled != null ? latestSampled.TokenId : -1;
            var top5 = GetTop5Indices(latestLogits.Logits);

            for (int i = 0; i < count; i++)
            {
                if (_logitsBars[i] == null) continue;
                float raw = latestLogits.Logits[i];
                float norm = (raw - min) / range;
                float length = Mathf.Lerp(0.08f, 0.45f, norm);

                bool isWinner = (i == winnerId);
                bool isTop5 = top5.Contains(i);

                if (isWinner)
                {
                    _targetColors[i] = BrightEmerald;
                    _targetLengths[i] = Mathf.Min(0.55f, length * 1.35f);
                }
                else if (isTop5)
                {
                    _targetColors[i] = Color.Lerp(SlateColor, AmberColor, norm);
                    _targetLengths[i] = length;
                }
                else
                {
                    _targetColors[i] = SlateColor;
                    _targetLengths[i] = length;
                }

                if (_logitsLabels[i] != null)
                {
                    _logitsLabels[i].gameObject.SetActive(isTop5 || isWinner);
                    _logitsLabels[i].color = isWinner ? BrightEmerald : (isTop5 ? AmberColor : Color.gray);
                }
            }
        }

        // 3. Top-5 Probability Bars Update (Softmax Sampler on Right Half)
        if (latestSampled != null && latestSampled.TopK != null && latestSampled.TopK.Count > 0)
        {
            for (int k = 0; k < TopKCount; k++)
            {
                if (k < latestSampled.TopK.Count)
                {
                    var cand = latestSampled.TopK[k];
                    string ch = cand.Char == " " ? "␣" : (cand.Char == "\n" ? "\\n" : cand.Char);
                    if (_topKRankLabels[k] != null)
                    {
                        _topKRankLabels[k].text = $"#{k + 1} '{ch}'";
                        _topKRankLabels[k].color = (k == 0) ? BrightEmerald : Color.white;
                    }
                    if (_topKProbLabels[k] != null)
                    {
                        _topKProbLabels[k].text = $"{cand.Prob:P1}";
                        _topKProbLabels[k].color = (k == 0) ? BrightEmerald : new Color(0.85f, 0.88f, 0.92f);
                    }
                    if (_topKBars[k] != null)
                    {
                        float barWidth = Mathf.Clamp(cand.Prob * 1.5f, 0.04f, 1.5f);
                        _topKBars[k].localScale = new Vector3(barWidth, 0.12f, 0.05f);
                        _topKBars[k].localPosition = new Vector3(-0.15f + barWidth * 0.5f, 0.50f - k * 0.24f, 0f);
                    }
                    if (_topKBarRenderers[k] != null)
                    {
                        Color barCol = (k == 0) ? BrightEmerald : Color.Lerp(AmberColor, SlateColor, k / 4f);
                        _mpb.SetColor(BaseColorId, barCol);
                        _mpb.SetColor(EmissionColorId, (k == 0) ? BrightEmerald * 0.6f : Color.black);
                        _topKBarRenderers[k].SetPropertyBlock(_mpb);
                    }
                }
            }
        }

        // 4. Trigger flight arc on new SampledEvent
        if (currentEvent is SampledEvent curSampled)
        {
            TriggerFlightArc(curSampled.TokenId, curSampled.Character);
        }
    }

    private void TriggerFlightArc(int winnerTokenId, string character)
    {
        if (_flightTile == null) return;

        Vector3 startPos = transform.position;
        if (winnerTokenId >= 0 && winnerTokenId < VocabSize && _logitsBars[winnerTokenId] != null)
        {
            startPos = _logitsBars[winnerTokenId].position;
        }

        _flightP0 = startPos;
        _flightP1 = new Vector3(startPos.x * 0.4f, 6.2f, -0.2f);
        _flightP2 = _outputStation != null ? _outputStation.transform.position : new Vector3(0f, 5.7f, 0f);

        _flightTimer = 0f;
        _isFlying = true;
        _flightTile.position = _flightP0;
        if (_flightLabel != null)
        {
            _flightLabel.text = character == " " ? "␣" : (character == "\n" ? "\\n" : character);
        }
        _flightTile.gameObject.SetActive(true);
    }

    private HashSet<int> GetTop5Indices(List<float> values)
    {
        var set = new HashSet<int>();
        if (values == null || values.Count == 0) return set;

        for (int rank = 0; rank < 5; rank++)
        {
            int bestIdx = -1;
            float bestVal = float.MinValue;
            for (int i = 0; i < values.Count; i++)
            {
                if (set.Contains(i)) continue;
                if (values[i] > bestVal)
                {
                    bestVal = values[i];
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0) set.Add(bestIdx);
        }
        return set;
    }

    private static string GetVocabChar(int index)
    {
        if (index == 0) return "\\n";
        if (index == 1) return "␣";
        if (index >= 2 && index <= 27) return ((char)('a' + (index - 2))).ToString();
        if (index >= 28 && index <= 53) return ((char)('A' + (index - 28))).ToString();
        return index.ToString();
    }

    private void ResetVisuals()
    {
        for (int i = 0; i < VocabSize; i++)
        {
            _targetLengths[i] = 0.10f;
            _currentLengths[i] = 0.10f;
            _targetColors[i] = SlateColor;
            _currentColors[i] = _targetColors[i];
            if (_logitsBars[i] != null)
            {
                _logitsBars[i].localScale = new Vector3(0.045f, 0.10f, 0.045f);
            }
            if (_logitsLabels[i] != null)
            {
                _logitsLabels[i].gameObject.SetActive(false);
            }
        }

        _packetsActive = false;
        for (int p = 0; p < NumEnergyPackets; p++)
        {
            if (_energyPackets[p] != null) _energyPackets[p].gameObject.SetActive(false);
        }

        _isFlying = false;
        if (_flightTile != null) _flightTile.gameObject.SetActive(false);
    }
}
