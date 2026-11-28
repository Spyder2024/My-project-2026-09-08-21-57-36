namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class AttentionStation : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private int _targetLayer = 0;
    [SerializeField] private Transform _headsRoot;
    [SerializeField] private Transform _beamsRoot;
    [SerializeField] private Material _cellMaterial;
    [SerializeField] private Material _beamMaterial;
    [SerializeField] private Transform _queryAnchor;

    private const int NumHeads = 4;
    private const int ContextLength = 16;
    private const float CellSpacingX = 0.20f;
    private const float HeadSpacingY = 0.38f;

    private readonly GameObject[][] _cells = new GameObject[NumHeads][];
    private readonly MeshRenderer[][] _cellRenderers = new MeshRenderer[NumHeads][];
    private readonly float[][] _currentEmissions = new float[NumHeads][];
    private readonly float[][] _targetEmissions = new float[NumHeads][];
    private readonly LineRenderer[] _beams = new LineRenderer[ContextLength];
    private readonly float[] _beamWeights = new float[ContextLength];

    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Magma gradient (Layer 0): #1E1B2E -> #E11D48 -> #FBBF24
    private static readonly Color MagmaDark = new Color(30f / 255f, 27f / 255f, 46f / 255f);
    private static readonly Color MagmaMid = new Color(225f / 255f, 29f / 255f, 72f / 255f);
    private static readonly Color MagmaBright = new Color(251f / 255f, 191f / 255f, 36f / 255f);

    // Ember gradient (Layer 1): #231915 -> #F97316 -> #FEF3C7
    private static readonly Color EmberDark = new Color(35f / 255f, 25f / 255f, 21f / 255f);
    private static readonly Color EmberMid = new Color(249f / 255f, 115f / 255f, 22f / 255f);
    private static readonly Color EmberBright = new Color(254f / 255f, 243f / 255f, 199f / 255f);

    private void Awake()
    {
        _mpb = new MaterialPropertyBlock();
        for (int h = 0; h < NumHeads; h++)
        {
            _cells[h] = new GameObject[ContextLength];
            _cellRenderers[h] = new MeshRenderer[ContextLength];
            _currentEmissions[h] = new float[ContextLength];
            _targetEmissions[h] = new float[ContextLength];
        }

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
        if (_headsRoot == null) _headsRoot = transform;

        for (int h = 0; h < NumHeads; h++)
        {
            if (_cells[h] == null) _cells[h] = new GameObject[ContextLength];
            if (_cellRenderers[h] == null) _cellRenderers[h] = new MeshRenderer[ContextLength];
            if (_currentEmissions[h] == null) _currentEmissions[h] = new float[ContextLength];
            if (_targetEmissions[h] == null) _targetEmissions[h] = new float[ContextLength];
        }

        float startX = -(ContextLength * CellSpacingX) * 0.5f + (CellSpacingX * 0.5f);

        for (int i = _headsRoot.childCount - 1; i >= 0; i--)
        {
            var ch = _headsRoot.GetChild(i);
            if (ch.name.StartsWith("Head_")) DestroyImmediate(ch.gameObject);
        }

        Color labelColor = _targetLayer == 0 ? new Color(0.68f, 0.55f, 0.98f) : new Color(0.99f, 0.73f, 0.45f);

        for (int h = 0; h < NumHeads; h++)
        {
            // Sits strictly in front of backplate at Z = -0.25
            var headObj = new GameObject($"Head_{h}");
            headObj.transform.SetParent(_headsRoot, false);
            headObj.transform.localPosition = new Vector3(0f, (h - 1.5f) * HeadSpacingY, -0.25f);
            headObj.transform.localRotation = Quaternion.identity;
            headObj.transform.localScale = Vector3.one;

            // Margin label inside backplate
            var lblObj = new GameObject("Label");
            lblObj.transform.SetParent(headObj.transform, false);
            lblObj.transform.localPosition = new Vector3(startX - 0.32f, 0f, -0.02f);
            lblObj.transform.localRotation = Quaternion.identity;
            lblObj.transform.localScale = Vector3.one;

            var tm = lblObj.AddComponent<TextMesh>();
            tm.characterSize = 0.045f;
            tm.fontSize = 24;
            tm.anchor = TextAnchor.MiddleRight;
            tm.alignment = TextAlignment.Right;
            tm.text = $"L{_targetLayer}:H{h}";
            tm.color = labelColor;

            for (int c = 0; c < ContextLength; c++)
            {
                var cell = GameObject.CreatePrimitive(PrimitiveType.Quad);
                cell.name = $"Cell_{c}";
                cell.transform.SetParent(headObj.transform, false);
                cell.transform.localPosition = new Vector3(startX + c * CellSpacingX, 0f, 0f);
                cell.transform.localScale = new Vector3(0.18f, 0.32f, 1f);

                var mr = cell.GetComponent<MeshRenderer>();
                if (_cellMaterial != null) mr.sharedMaterial = _cellMaterial;
                _cells[h][c] = cell;
                _cellRenderers[h][c] = mr;
                _currentEmissions[h][c] = 0f;
                _targetEmissions[h][c] = 0f;

                Color baseCol = _targetLayer == 0 ? MagmaDark : EmberDark;
                _mpb.SetColor(BaseColorId, baseCol);
                _mpb.SetColor(EmissionColorId, Color.black);
                mr.SetPropertyBlock(_mpb);
            }
        }

        // Attention Beams
        if (_beamsRoot == null)
        {
            var bObj = new GameObject("Beams");
            bObj.transform.SetParent(transform, false);
            bObj.transform.localPosition = new Vector3(0f, -0.1f, -0.28f);
            _beamsRoot = bObj.transform;
        }

        for (int i = _beamsRoot.childCount - 1; i >= 0; i--)
        {
            DestroyImmediate(_beamsRoot.GetChild(i).gameObject);
        }

        for (int c = 0; c < ContextLength; c++)
        {
            var beamObj = new GameObject($"Beam_{c}");
            beamObj.transform.SetParent(_beamsRoot, false);
            var lr = beamObj.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.02f;
            lr.endWidth = 0.01f;
            lr.useWorldSpace = false;
            if (_beamMaterial != null) lr.sharedMaterial = _beamMaterial;
            lr.enabled = false;
            _beams[c] = lr;
            _beamWeights[c] = 0f;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime * 10.0f;
        for (int h = 0; h < NumHeads; h++)
        {
            for (int c = 0; c < ContextLength; c++)
            {
                if (_cellRenderers[h] == null || _cellRenderers[h][c] == null) continue;

                float cur = _currentEmissions[h][c];
                float tgt = _targetEmissions[h][c];
                if (Mathf.Abs(cur - tgt) > 0.005f)
                {
                    cur = Mathf.Lerp(cur, tgt, dt);
                    _currentEmissions[h][c] = cur;

                    Color activeColor = EvaluateGradient(cur, _targetLayer);
                    _mpb.SetColor(BaseColorId, activeColor);
                    _mpb.SetColor(EmissionColorId, activeColor * (cur * 1.5f));
                    _cellRenderers[h][c].SetPropertyBlock(_mpb);
                }
            }
        }
    }

    private static Color EvaluateGradient(float weight, int layer)
    {
        if (layer == 0)
        {
            // Magma: Dark -> Crimson -> Bright Gold
            if (weight < 0.45f)
                return Color.Lerp(MagmaDark, MagmaMid, weight / 0.45f);
            else
                return Color.Lerp(MagmaMid, MagmaBright, (weight - 0.45f) / 0.55f);
        }
        else
        {
            // Ember: Dark -> Orange -> Warm White
            if (weight < 0.5f)
                return Color.Lerp(EmberDark, EmberMid, weight / 0.5f);
            else
                return Color.Lerp(EmberMid, EmberBright, (weight - 0.5f) / 0.5f);
        }
    }

    private void HandleCursorChanged(int cursorIndex, TraceEvent currentEvent)
    {
        if (_timeline == null || _timeline.Events == null || cursorIndex < 0 || cursorIndex >= _timeline.Events.Count)
        {
            ResetVisuals();
            return;
        }

        AttnRowEvent latestAttn = null;
        for (int i = 0; i <= cursorIndex; i++)
        {
            var ev = _timeline.Events[i];
            if (ev is AttnRowEvent attn && attn.Layer == _targetLayer)
            {
                latestAttn = attn;
            }
        }

        if (latestAttn != null && latestAttn.Weights != null)
        {
            int h = Mathf.Clamp(latestAttn.Head, 0, NumHeads - 1);
            int count = Mathf.Min(latestAttn.Weights.Count, ContextLength);

            for (int c = 0; c < ContextLength; c++)
            {
                float w = c < count ? latestAttn.Weights[c] : 0f;
                _targetEmissions[h][c] = w;

                // Update dynamic beam rays
                if (_beams[c] != null)
                {
                    if (w > 0.08f && count > 0)
                    {
                        _beams[c].enabled = true;
                        float startX = -(ContextLength * CellSpacingX) * 0.5f + (CellSpacingX * 0.5f);
                        Vector3 cellPos = new Vector3(startX + c * CellSpacingX, (h - 1.5f) * HeadSpacingY, 0f);
                        Vector3 queryPos = new Vector3(startX + (count - 1) * CellSpacingX, -0.6f, 0f);
                        _beams[c].SetPosition(0, queryPos);
                        _beams[c].SetPosition(1, cellPos);
                        _beams[c].startWidth = Mathf.Clamp(w * 0.04f, 0.01f, 0.035f);
                        _beams[c].endWidth = 0.005f;
                    }
                    else
                    {
                        _beams[c].enabled = false;
                    }
                }
            }
        }
        else
        {
            ResetVisuals();
        }
    }

    private void ResetVisuals()
    {
        for (int h = 0; h < NumHeads; h++)
        {
            for (int c = 0; c < ContextLength; c++)
            {
                _targetEmissions[h][c] = 0f;
                _currentEmissions[h][c] = 0f;
                if (_cellRenderers[h] != null && _cellRenderers[h][c] != null)
                {
                    Color baseCol = _targetLayer == 0 ? MagmaDark : EmberDark;
                    _mpb.SetColor(BaseColorId, baseCol);
                    _mpb.SetColor(EmissionColorId, Color.black);
                    _cellRenderers[h][c].SetPropertyBlock(_mpb);
                }
            }
        }

        for (int c = 0; c < ContextLength; c++)
        {
            if (_beams[c] != null) _beams[c].enabled = false;
        }
    }
}
