namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class TokenizerEmbeddingStation : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private Transform _slotsRoot;
    [SerializeField] private Material _tileMaterial;
    [SerializeField] private Material _segmentMaterial;

    public enum StationMode
    {
        Combined,
        TokenizerOnly,
        EmbeddingOnly
    }

    [SerializeField] private StationMode _stationMode = StationMode.Combined;
    public StationMode Mode
    {
        get => _stationMode;
        set => _stationMode = value;
    }

    private const int MaxTokens = 16;
    private const int EmbeddingDim = 64;
    private const float TokenSpacing = 0.20f;

    private readonly GameObject[] _tokenTiles = new GameObject[MaxTokens];
    private readonly TextMesh[] _tokenLabels = new TextMesh[MaxTokens];
    private readonly TextMesh[] _tokenIds = new TextMesh[MaxTokens];
    private readonly MeshRenderer[] _tileRenderers = new MeshRenderer[MaxTokens];
    private readonly Transform[][] _embeddingSegments = new Transform[MaxTokens][];
    private readonly MeshRenderer[][] _segmentRenderers = new MeshRenderer[MaxTokens][];
    private readonly Transform[] _posWaves = new Transform[MaxTokens];
    private readonly Vector3[] _targetLocalPos = new Vector3[MaxTokens];

    private MaterialPropertyBlock _mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Coral (#EF4444) <-> Teal (#14B8A6) diverging colormap
    private static readonly Color CoralColor = new Color(239f / 255f, 68f / 255f, 68f / 255f);
    private static readonly Color TealColor = new Color(20f / 255f, 184f / 255f, 166f / 255f);
    private static readonly Color GraphiteBase = new Color(31f / 255f, 36f / 255f, 48f / 255f);
    private static readonly Color AmberQuery = new Color(245f / 255f, 158f / 255f, 11f / 255f);

    private readonly List<string> _tempChars = new(MaxTokens);
    private readonly List<int> _tempTokens = new(MaxTokens);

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
        if (_slotsRoot == null) _slotsRoot = transform;

        for (int i = _slotsRoot.childCount - 1; i >= 0; i--)
        {
            var ch = _slotsRoot.GetChild(i);
            if (ch.name.StartsWith("TokenSlot_")) DestroyImmediate(ch.gameObject);
        }

        float startX = -(MaxTokens * TokenSpacing) * 0.5f + (TokenSpacing * 0.5f);

        for (int t = 0; t < MaxTokens; t++)
        {
            var slotObj = new GameObject($"TokenSlot_{t}");
            slotObj.transform.SetParent(_slotsRoot, false);
            Vector3 localPos = new Vector3(startX + t * TokenSpacing, 0f, -0.22f);
            slotObj.transform.localPosition = localPos;
            slotObj.transform.localRotation = Quaternion.identity;
            slotObj.transform.localScale = Vector3.one;

            _targetLocalPos[t] = localPos;

            // 1. Tile body (shown in TokenizerOnly or Combined)
            if (_stationMode != StationMode.EmbeddingOnly)
            {
                var tileBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tileBody.name = "TileBody";
                tileBody.transform.SetParent(slotObj.transform, false);
                tileBody.transform.localPosition = Vector3.zero;
                tileBody.transform.localScale = new Vector3(0.18f, 0.16f, 0.16f);

                var mr = tileBody.GetComponent<MeshRenderer>();
                if (_tileMaterial != null) mr.sharedMaterial = _tileMaterial;
                _tileRenderers[t] = mr;
            }

            _tokenTiles[t] = slotObj;

            // 2. Character Label
            var labelObj = new GameObject($"Label_{t}");
            labelObj.transform.SetParent(slotObj.transform, false);
            labelObj.transform.localPosition = _stationMode == StationMode.EmbeddingOnly 
                ? new Vector3(0f, 0.42f, -0.02f) 
                : new Vector3(0f, 0.16f, -0.02f);
            labelObj.transform.localRotation = Quaternion.identity;
            labelObj.transform.localScale = Vector3.one;

            var tm = labelObj.AddComponent<TextMesh>();
            tm.characterSize = 0.045f;
            tm.fontSize = 26;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.text = string.Empty;
            _tokenLabels[t] = tm;

            // 3. Integer Token ID (Shown in TokenizerOnly or Combined)
            if (_stationMode != StationMode.EmbeddingOnly)
            {
                var idObj = new GameObject($"Id_{t}");
                idObj.transform.SetParent(slotObj.transform, false);
                idObj.transform.localPosition = new Vector3(0f, -0.16f, -0.02f);
                idObj.transform.localRotation = Quaternion.identity;
                idObj.transform.localScale = Vector3.one;

                var idTm = idObj.AddComponent<TextMesh>();
                idTm.characterSize = 0.035f;
                idTm.fontSize = 20;
                idTm.anchor = TextAnchor.MiddleCenter;
                idTm.alignment = TextAlignment.Center;
                idTm.color = new Color(0.96f, 0.62f, 0.04f); // Amber
                idTm.text = string.Empty;
                _tokenIds[t] = idTm;
            }

            // 4. Positional Wave + 64-segment embedding strip (Shown in EmbeddingOnly or Combined)
            if (_stationMode != StationMode.TokenizerOnly)
            {
                // Sinusoidal positional wave indicator bar above embedding strip
                float waveVal = Mathf.Sin(t * 0.45f) * 0.15f + 0.18f;
                var waveObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                waveObj.name = $"PosWave_{t}";
                waveObj.transform.SetParent(slotObj.transform, false);
                waveObj.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                waveObj.transform.localScale = new Vector3(0.08f, waveVal, 0.04f);
                var wMr = waveObj.GetComponent<MeshRenderer>();
                var wMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
                wMat.SetColor("_BaseColor", TealColor);
                wMr.sharedMaterial = wMat;
                _posWaves[t] = waveObj.transform;

                // 64-segment embedding strip (Coral <-> Teal)
                _embeddingSegments[t] = new Transform[EmbeddingDim];
                _segmentRenderers[t] = new MeshRenderer[EmbeddingDim];

                var stripRoot = new GameObject("EmbedStrip");
                stripRoot.transform.SetParent(slotObj.transform, false);
                float stripY = _stationMode == StationMode.EmbeddingOnly ? 0.0f : -0.15f;
                stripRoot.transform.localPosition = new Vector3(0f, stripY, 0f);
                stripRoot.transform.localRotation = Quaternion.identity;
                stripRoot.transform.localScale = Vector3.one;

                for (int e = 0; e < EmbeddingDim; e++)
                {
                    int row = e / 8;
                    int col = e % 8;
                    var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seg.name = $"Seg_{e}";
                    seg.transform.SetParent(stripRoot.transform, false);
                    seg.transform.localPosition = new Vector3((col - 3.5f) * 0.021f, -(row * 0.021f), 0f);
                    seg.transform.localScale = new Vector3(0.017f, 0.017f, 0.017f);

                    var smr = seg.GetComponent<MeshRenderer>();
                    if (_segmentMaterial != null) smr.sharedMaterial = _segmentMaterial;
                    _embeddingSegments[t][e] = seg.transform;
                    _segmentRenderers[t][e] = smr;
                }
            }

            slotObj.SetActive(false);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime * 12.0f;
        for (int t = 0; t < MaxTokens; t++)
        {
            if (_tokenTiles[t] == null || !_tokenTiles[t].activeSelf) continue;
            _tokenTiles[t].transform.localPosition = Vector3.Lerp(_tokenTiles[t].transform.localPosition, _targetLocalPos[t], dt);
        }
    }

    private void HandleCursorChanged(int cursorIndex, TraceEvent currentEvent)
    {
        if (_timeline == null || _timeline.Events == null || cursorIndex < 0 || cursorIndex >= _timeline.Events.Count)
        {
            ResetVisuals();
            return;
        }

        _tempChars.Clear();
        _tempTokens.Clear();
        EmbeddingsEvent latestEmbeddings = null;

        for (int i = 0; i <= cursorIndex; i++)
        {
            var ev = _timeline.Events[i];
            if (ev is TokenizeEvent tok)
            {
                _tempChars.Clear();
                _tempTokens.Clear();
                int take = Mathf.Min(tok.Tokens.Count, MaxTokens);
                for (int k = 0; k < take; k++)
                {
                    _tempTokens.Add(tok.Tokens[k]);
                    _tempChars.Add(k < tok.Characters.Count ? tok.Characters[k] : GetVocabChar(tok.Tokens[k]));
                }
            }
            else if (ev is ContextShiftEvent cs)
            {
                if (cs.ContextTokens != null && cs.ContextTokens.Count > 0)
                {
                    _tempTokens.Clear();
                    _tempChars.Clear();
                    int start = Mathf.Max(0, cs.ContextTokens.Count - MaxTokens);
                    for (int k = start; k < cs.ContextTokens.Count; k++)
                    {
                        _tempTokens.Add(cs.ContextTokens[k]);
                        if (!string.IsNullOrEmpty(cs.ContextChars) && k < cs.ContextChars.Length)
                        {
                            _tempChars.Add(cs.ContextChars[k].ToString());
                        }
                        else
                        {
                            _tempChars.Add(GetVocabChar(cs.ContextTokens[k]));
                        }
                    }
                }
                else if (_tempTokens.Count > 0)
                {
                    _tempTokens.RemoveAt(0);
                    if (_tempChars.Count > 0) _tempChars.RemoveAt(0);
                }
            }
            else if (ev is EmbeddingsEvent emb)
            {
                latestEmbeddings = emb;
                if (emb.Tokens != null && emb.Tokens.Count > 0)
                {
                    _tempTokens.Clear();
                    _tempChars.Clear();
                    int start = Mathf.Max(0, emb.Tokens.Count - MaxTokens);
                    for (int k = start; k < emb.Tokens.Count; k++)
                    {
                        _tempTokens.Add(emb.Tokens[k]);
                        _tempChars.Add(GetVocabChar(emb.Tokens[k]));
                    }
                }
            }
            else if (ev is SampledEvent smp)
            {
                _tempTokens.Add(smp.TokenId);
                _tempChars.Add(smp.Character);
                while (_tempTokens.Count > MaxTokens)
                {
                    _tempTokens.RemoveAt(0);
                    if (_tempChars.Count > 0) _tempChars.RemoveAt(0);
                }
            }
        }

        int activeCount = _tempChars.Count;
        float startX = -(activeCount * TokenSpacing) * 0.5f + (TokenSpacing * 0.5f);

        for (int t = 0; t < MaxTokens; t++)
        {
            if (_tokenTiles[t] == null) continue;

            if (t < activeCount)
            {
                _tokenTiles[t].SetActive(true);
                _targetLocalPos[t] = new Vector3(startX + t * TokenSpacing, 0f, -0.22f);

                string ch = _tempChars[t];
                if (_tokenLabels[t] != null)
                {
                    _tokenLabels[t].text = ch == " " ? "␣" : (ch == "\n" ? "\\n" : ch);
                }

                if (_tokenIds != null && t < _tokenIds.Length && _tokenIds[t] != null)
                {
                    int idVal = (t < _tempTokens.Count) ? _tempTokens[t] : 0;
                    _tokenIds[t].text = $"ID:{idVal}";
                }

                bool isQuery = (t == activeCount - 1);
                _mpb.SetColor(BaseColorId, isQuery ? AmberQuery : GraphiteBase);
                _mpb.SetColor(EmissionColorId, isQuery ? AmberQuery * 0.85f : Color.black);
                if (_tileRenderers[t] != null) _tileRenderers[t].SetPropertyBlock(_mpb);

                if (latestEmbeddings != null && latestEmbeddings.Embeddings != null && t < latestEmbeddings.Embeddings.Count)
                {
                    var vec = latestEmbeddings.Embeddings[t];
                    int dimCount = Mathf.Min(vec.Count, EmbeddingDim);
                    for (int e = 0; e < dimCount; e++)
                    {
                        if (_segmentRenderers[t] == null || _segmentRenderers[t][e] == null) continue;
                        float val = vec[e];
                        // Diverging Coral (#EF4444) <-> Teal (#14B8A6)
                        Color col = val >= 0f
                            ? Color.Lerp(new Color(0.12f, 0.14f, 0.18f), CoralColor, Mathf.Clamp01(val * 1.5f))
                            : Color.Lerp(new Color(0.12f, 0.14f, 0.18f), TealColor, Mathf.Clamp01(-val * 1.5f));

                        _mpb.SetColor(BaseColorId, col);
                        _mpb.SetColor(EmissionColorId, col * 0.8f);
                        _segmentRenderers[t][e].SetPropertyBlock(_mpb);
                    }
                }
            }
            else
            {
                _tokenTiles[t].SetActive(false);
            }
        }
    }

    private static string GetVocabChar(int index)
    {
        if (index == 0) return "\n";
        if (index == 1) return " ";
        if (index >= 2 && index <= 27) return ((char)('a' + (index - 2))).ToString();
        if (index >= 28 && index <= 53) return ((char)('A' + (index - 28))).ToString();
        return index.ToString();
    }

    private void ResetVisuals()
    {
        for (int t = 0; t < MaxTokens; t++)
        {
            if (_tokenTiles[t] != null) _tokenTiles[t].SetActive(false);
        }
    }
}
