namespace TransformerXR;

using UnityEngine;

public sealed class DemoCameraDirector : MonoBehaviour
{
    public static DemoCameraDirector Instance { get; private set; }

    [SerializeField] private Camera _targetCamera;
    [SerializeField] private AudioNarrator _narrator;
    [SerializeField] private bool _isActive = true;
    [SerializeField] private bool _autoPlayDemoMode = false;

    private Vector3 _targetPosition = TransformerModuleCatalog.OverviewCameraPos;
    private Vector3 _posVelocity;
    private float _smoothTime = 0.85f;

    public bool IsActive
    {
        get => _isActive;
        set => _isActive = value;
    }

    public bool AutoPlayDemoMode
    {
        get => _autoPlayDemoMode;
        set => _autoPlayDemoMode = value;
    }

    private static bool IsXrActive()
    {
#if !UNITY_WEBGL
        return UnityEngine.XR.XRSettings.isDeviceActive;
#else
        return false;
#endif
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        if (IsXrActive())
        {
            _isActive = false;
            enabled = false;
            return;
        }
        if (_targetCamera == null) _targetCamera = Camera.main;
        if (_narrator == null) _narrator = FindAnyObjectByType<AudioNarrator>();
        _targetPosition = TransformerModuleCatalog.OverviewCameraPos;
    }

    private void Start()
    {
        if (IsXrActive()) return;
        if (_targetCamera != null)
        {
            _targetCamera.transform.position = _targetPosition;
            _targetCamera.transform.rotation = Quaternion.identity;
        }
    }

    private void Update()
    {
        if (IsXrActive()) return;
        if (!_isActive || _targetCamera == null) return;

        if (_autoPlayDemoMode)
        {
            int clipIndex = _narrator != null ? _narrator.CurrentClipIndex : 1;
            _targetPosition = GetClipPosition(clipIndex);
        }

        // Strict Front-View Rule: Lock rotation to Quaternion.Euler(0, 0, 0)
        Quaternion targetRot = Quaternion.identity;

        _targetCamera.transform.position = Vector3.SmoothDamp(_targetCamera.transform.position, _targetPosition, ref _posVelocity, _smoothTime);
        _targetCamera.transform.rotation = Quaternion.Slerp(_targetCamera.transform.rotation, targetRot, Time.deltaTime * 6.0f);
    }

    public void MoveToPosition(Vector3 targetPos)
    {
        _targetPosition = targetPos;
        _isActive = true;
    }

    public static Vector3 GetClipPosition(int clipIndex)
    {
        if (clipIndex >= 1 && clipIndex <= TransformerModuleCatalog.Count)
        {
            return TransformerModuleCatalog.GetModule(clipIndex).CameraPosition;
        }
        return TransformerModuleCatalog.OverviewCameraPos;
    }
}
