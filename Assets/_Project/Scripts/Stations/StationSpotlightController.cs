namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;

public sealed class StationSpotlightController : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private Light _spotlightStation1;
    [SerializeField] private Light _spotlightStation2;
    [SerializeField] private Light _spotlightStation3;
    [SerializeField] private Light _spotlightStation4;
    [SerializeField] private Light _spotlightStation5;
    [SerializeField] private Light _spotlightStation6;
    [SerializeField] private Light _spotlightStation7;

    private const float BaseIntensity = 0.4f;
    private const float ActiveIntensity = 2.4f;
    private const float LerpSpeed = 6.0f;

    private float _target1 = BaseIntensity;
    private float _target2 = BaseIntensity;
    private float _target3 = BaseIntensity;
    private float _target4 = BaseIntensity;
    private float _target5 = BaseIntensity;
    private float _target6 = BaseIntensity;
    private float _target7 = BaseIntensity;

    private void Awake()
    {
        if (_timeline == null) _timeline = FindAnyObjectByType<TraceTimeline>();
    }

    private void Start()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged += HandleCursorChanged;
        }
    }

    private void OnDestroy()
    {
        if (_timeline != null)
        {
            _timeline.OnCursorChanged -= HandleCursorChanged;
        }
    }

    private void HandleCursorChanged(int cursorIndex, TraceEvent currentEvent)
    {
        if (currentEvent == null)
        {
            _target1 = _target2 = _target3 = _target4 = _target5 = _target6 = _target7 = BaseIntensity;
            return;
        }

        _target1 = _target2 = _target3 = _target4 = _target5 = _target6 = _target7 = BaseIntensity;

        switch (currentEvent)
        {
            case TokenizeEvent:
                _target1 = ActiveIntensity;
                break;

            case EmbeddingsEvent:
                _target2 = ActiveIntensity;
                break;

            case QkvEvent qkv:
                if (qkv.Layer == 0) _target3 = ActiveIntensity;
                else _target5 = ActiveIntensity;
                break;

            case AttnRowEvent attn:
                if (attn.Layer == 0) _target3 = ActiveIntensity;
                else _target5 = ActiveIntensity;
                break;

            case MlpHiddenEvent mlp:
                if (mlp.Layer == 0) _target4 = ActiveIntensity;
                else _target5 = ActiveIntensity;
                break;

            case ResidualEvent res:
                _target7 = ActiveIntensity; // Highway
                break;

            case LogitsEvent:
                _target6 = ActiveIntensity;
                break;

            case SampledEvent:
                _target6 = ActiveIntensity;
                _target7 = ActiveIntensity; // Flying to output
                break;

            case ContextShiftEvent:
                _target7 = ActiveIntensity;
                _target1 = ActiveIntensity;
                break;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime * LerpSpeed;
        if (_spotlightStation1 != null) _spotlightStation1.intensity = Mathf.Lerp(_spotlightStation1.intensity, _target1, dt);
        if (_spotlightStation2 != null) _spotlightStation2.intensity = Mathf.Lerp(_spotlightStation2.intensity, _target2, dt);
        if (_spotlightStation3 != null) _spotlightStation3.intensity = Mathf.Lerp(_spotlightStation3.intensity, _target3, dt);
        if (_spotlightStation4 != null) _spotlightStation4.intensity = Mathf.Lerp(_spotlightStation4.intensity, _target4, dt);
        if (_spotlightStation5 != null) _spotlightStation5.intensity = Mathf.Lerp(_spotlightStation5.intensity, _target5, dt);
        if (_spotlightStation6 != null) _spotlightStation6.intensity = Mathf.Lerp(_spotlightStation6.intensity, _target6, dt);
        if (_spotlightStation7 != null) _spotlightStation7.intensity = Mathf.Lerp(_spotlightStation7.intensity, _target7, dt);
    }
}
