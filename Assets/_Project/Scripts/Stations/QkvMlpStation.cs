namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class QkvMlpStation : MonoBehaviour
{
    public enum QkvMlpMode
    {
        Combined,
        QkvOnly,
        MlpOnly
    }

    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private int _targetLayer = 0;
    [SerializeField] private QkvMlpMode _mode = QkvMlpMode.Combined;
    [SerializeField] private Transform _qkvRoot;
    [SerializeField] private Transform _mlpRoot;
    [SerializeField] private Material _qkvMaterial;
    [SerializeField] private Material _mlpMaterial;

    public QkvMlpMode Mode
    {
        get => _mode;
        set => _mode = value;
    }

    private const int NumHeads = 4;
    private const int MlpDim = 256;
    private const int MlpGridSize = 16; // 16x16 grid

    // QKV indicators: [head][0=Q, 1=K, 2=V]
    private readonly Transform[][] _qkvBars = new Transform[NumHeads][];
    private readonly MeshRenderer[][] _qkvRenderers = new MeshRenderer[NumHeads][];

    // MLP bars: 256 bars in 16x16 grid
    private readonly Transform[] _mlpBars = new Transform[MlpDim];
    private readonly MeshRenderer[] _mlpRenderers = new MeshRenderer[MlpDim];
    private readonly float[] _currentHeights = new float[MlpDim];
    private readonly float[] _targetHeights = new float[MlpDim];
    private readonly Color[] _currentColor = new Color[MlpDim];
    private readonly Color[] _targetColor = new Color[MlpDim];

    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Palette: Layer 0 Magenta (#EC4899), Layer 1 Rose-Gold (#FB7185)
    private static readonly Color MagentaColor = new Color(236f / 255f, 72f / 255f, 153f / 255f);
    private static readonly Color RoseGoldColor = new Color(251f / 255f, 113f / 255f, 133f / 255f);
    private static readonly Color DarkBase = new Color(25f / 255f, 24f / 255f, 36f / 255f);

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

        // 1. QKV Indicators (Shown in QkvOnly or Combined)
        if (_mode != QkvMlpMode.MlpOnly)
        {
            float qkvY = (_mode == QkvMlpMode.QkvOnly) ? 0.0f : -0.20f;
            if (_qkvRoot == null)
            {
                var qkvObj = new GameObject("QKV_Bays");
                qkvObj.transform.SetParent(transform, false);
                qkvObj.transform.localPosition = new Vector3(0f, qkvY, -0.25f);
                _qkvRoot = qkvObj.transform;
            }
            else
            {
                _qkvRoot.localPosition = new Vector3(0f, qkvY, -0.25f);
                _qkvRoot.localRotation = Quaternion.identity;
            }

            for (int i = _qkvRoot.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(_qkvRoot.GetChild(i).gameObject);
            }

            float qkvSpacingX = (_mode == QkvMlpMode.QkvOnly) ? 0.75f : 0.50f;
            for (int h = 0; h < NumHeads; h++)
            {
                _qkvBars[h] = new Transform[3];
                _qkvRenderers[h] = new MeshRenderer[3];

                var headGroup = new GameObject($"HeadGroup_{h}");
                headGroup.transform.SetParent(_qkvRoot, false);
                headGroup.transform.localPosition = new Vector3((h - 1.5f) * qkvSpacingX, 0f, 0f);

                string[] names = { "Q", "K", "V" };
                Color[] colors = { new Color(0.95f, 0.35f, 0.45f), new Color(0.35f, 0.95f, 0.65f), new Color(0.45f, 0.65f, 0.98f) };

                for (int k = 0; k < 3; k++)
                {
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bar.name = names[k];
                    bar.transform.SetParent(headGroup.transform, false);
                    bar.transform.localPosition = new Vector3((k - 1) * 0.13f, 0f, 0f);
                    bar.transform.localScale = new Vector3(0.08f, 0.18f, 0.08f);

                    var mr = bar.GetComponent<MeshRenderer>();
                    if (_qkvMaterial != null) mr.sharedMaterial = _qkvMaterial;
                    _qkvBars[h][k] = bar.transform;
                    _qkvRenderers[h][k] = mr;

                    _mpb.SetColor(BaseColorId, colors[k] * 0.5f);
                    _mpb.SetColor(EmissionColorId, colors[k] * 0.3f);
                    mr.SetPropertyBlock(_mpb);
                }
            }
        }

        // 2. 16x16 MLP Grid (Shown in MlpOnly or Combined)
        if (_mode != QkvMlpMode.QkvOnly)
        {
            float mlpY = (_mode == QkvMlpMode.MlpOnly) ? -0.30f : -1.35f;
            if (_mlpRoot == null)
            {
                var mlpObj = new GameObject("MLP_Grid");
                mlpObj.transform.SetParent(transform, false);
                mlpObj.transform.localPosition = new Vector3(0f, mlpY, -0.25f);
                mlpObj.transform.localRotation = Quaternion.identity;
                _mlpRoot = mlpObj.transform;
            }
            else
            {
                _mlpRoot.localPosition = new Vector3(0f, mlpY, -0.25f);
                _mlpRoot.localRotation = Quaternion.identity;
            }

            for (int i = _mlpRoot.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(_mlpRoot.GetChild(i).gameObject);
            }

            // Pedestal base
            float pedW = (_mode == QkvMlpMode.MlpOnly) ? 3.0f : 2.5f;
            var pedObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pedObj.name = "MLP_Pedestal";
            pedObj.transform.SetParent(_mlpRoot, false);
            pedObj.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            pedObj.transform.localScale = new Vector3(pedW, 0.06f, pedW);
            var pedMr = pedObj.GetComponent<MeshRenderer>();
            var pedMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            pedMat.SetColor("_BaseColor", new Color(0.08f, 0.09f, 0.12f));
            pedMr.sharedMaterial = pedMat;

            // Upright unscaled label
            Color barColor = _targetLayer == 0 ? MagentaColor : RoseGoldColor;
            var pedLbl = new GameObject("PedestalLabel");
            pedLbl.transform.SetParent(_mlpRoot, false);
            pedLbl.transform.localPosition = new Vector3(0f, 0.06f, -(pedW * 0.5f + 0.08f));
            pedLbl.transform.localRotation = Quaternion.identity;
            pedLbl.transform.localScale = Vector3.one;
            var tm = pedLbl.AddComponent<TextMesh>();
            tm.characterSize = 0.045f;
            tm.fontSize = 24;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = barColor;
            tm.text = $"L{_targetLayer} MLP (256-D HIDDEN ACTIVATIONS)";

            float mlpSpacing = (_mode == QkvMlpMode.MlpOnly) ? 0.155f : 0.125f;
            float mlpStart = -(MlpGridSize * mlpSpacing) * 0.5f + (mlpSpacing * 0.5f);

            for (int i = 0; i < MlpDim; i++)
            {
                int row = i / MlpGridSize;
                int col = i % MlpGridSize;

                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"Mlp_{i}";
                bar.transform.SetParent(_mlpRoot, false);
                bar.transform.localPosition = new Vector3(mlpStart + col * mlpSpacing, 0.03f, mlpStart + row * mlpSpacing);
                float barW = (_mode == QkvMlpMode.MlpOnly) ? 0.10f : 0.085f;
                bar.transform.localScale = new Vector3(barW, 0.06f, barW);

                var mr = bar.GetComponent<MeshRenderer>();
                if (_mlpMaterial != null) mr.sharedMaterial = _mlpMaterial;
                _mlpBars[i] = bar.transform;
                _mlpRenderers[i] = mr;
                _currentHeights[i] = 0.06f;
                _targetHeights[i] = 0.06f;
                _currentColor[i] = DarkBase;
                _targetColor[i] = _currentColor[i];

                _mpb.SetColor(BaseColorId, _currentColor[i]);
                _mpb.SetColor(EmissionColorId, Color.black);
                mr.SetPropertyBlock(_mpb);
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime * 12.0f;
        for (int i = 0; i < MlpDim; i++)
        {
            if (_mlpBars[i] == null) continue;

            float curH = _currentHeights[i];
            float targetH = _targetHeights[i];
            if (Mathf.Abs(curH - targetH) > 0.001f)
            {
                curH = Mathf.Lerp(curH, targetH, dt);
                _currentHeights[i] = curH;
                _mlpBars[i].localScale = new Vector3(0.085f, curH, 0.085f);
                _mlpBars[i].localPosition = new Vector3(_mlpBars[i].localPosition.x, curH * 0.5f, _mlpBars[i].localPosition.z);
            }

            _currentColor[i] = Color.Lerp(_currentColor[i], _targetColor[i], dt);
            if (_mlpRenderers[i] != null)
            {
                _mpb.SetColor(BaseColorId, _currentColor[i]);
                _mpb.SetColor(EmissionColorId, _currentColor[i] * 1.5f);
                _mlpRenderers[i].SetPropertyBlock(_mpb);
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

        QkvEvent latestQkv = null;
        MlpHiddenEvent latestMlp = null;

        for (int i = 0; i <= cursorIndex; i++)
        {
            var ev = _timeline.Events[i];
            if (ev is QkvEvent qkv && qkv.Layer == _targetLayer) latestQkv = qkv;
            else if (ev is MlpHiddenEvent mlp && mlp.Layer == _targetLayer) latestMlp = mlp;
        }

        // 1. QKV indicators
        if (latestQkv != null)
        {
            int h = Mathf.Clamp(latestQkv.Head, 0, NumHeads - 1);
            if (_qkvBars[h] != null)
            {
                float qNorm = latestQkv.Q != null && latestQkv.Q.Count > 0 ? Mathf.Abs(latestQkv.Q[0]) : 0.5f;
                float kNorm = latestQkv.K != null && latestQkv.K.Count > 0 ? Mathf.Abs(latestQkv.K[0]) : 0.5f;
                float vNorm = latestQkv.V != null && latestQkv.V.Count > 0 ? Mathf.Abs(latestQkv.V[0]) : 0.5f;

                float[] norms = { qNorm, kNorm, vNorm };
                for (int k = 0; k < 3; k++)
                {
                    if (_qkvBars[h][k] != null)
                    {
                        float hgt = Mathf.Clamp(0.08f + norms[k] * 0.35f, 0.08f, 0.5f);
                        _qkvBars[h][k].localScale = new Vector3(0.07f, hgt, 0.07f);
                    }
                }
            }
        }

        // 2. 16x16 MLP Grid with STRICT 0.85m Height Cap (Never overlaps heatmaps!)
        Color activeBarColor = _targetLayer == 0 ? MagentaColor : RoseGoldColor;

        if (latestMlp != null && latestMlp.Activations != null)
        {
            int count = Mathf.Min(latestMlp.Activations.Count, MlpDim);
            for (int i = 0; i < count; i++)
            {
                float act = latestMlp.Activations[i];
                float absAct = Mathf.Abs(act);
                // Strict height cap at 0.85m
                _targetHeights[i] = Mathf.Clamp(0.06f + absAct * 0.70f, 0.06f, 0.85f);

                _targetColor[i] = Color.Lerp(DarkBase, activeBarColor, Mathf.Clamp01(absAct * 1.6f));
            }
        }
        else
        {
            for (int i = 0; i < MlpDim; i++)
            {
                _targetHeights[i] = 0.06f;
                _targetColor[i] = DarkBase;
            }
        }
    }

    private void ResetVisuals()
    {
        for (int i = 0; i < MlpDim; i++)
        {
            _targetHeights[i] = 0.06f;
            _currentHeights[i] = 0.06f;
            _targetColor[i] = DarkBase;
            _currentColor[i] = _targetColor[i];
            if (_mlpBars[i] != null)
            {
                _mlpBars[i].localScale = new Vector3(0.085f, 0.06f, 0.085f);
                _mlpBars[i].localPosition = new Vector3(_mlpBars[i].localPosition.x, 0.03f, _mlpBars[i].localPosition.z);
            }
        }
    }
}
