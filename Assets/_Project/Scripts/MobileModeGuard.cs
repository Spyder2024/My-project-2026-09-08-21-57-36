namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

/// <summary>
/// Detects non-VR flat-screen execution (Android phones, tablets, desktop) when no XR display
/// subsystem is active. Ensures DemoCameraDirector handles front-view module framing, disables
/// TrackedPoseDriver, and provides touch drag-pan + pinch-to-zoom in Overview mode.
/// </summary>
public sealed class MobileModeGuard : MonoBehaviour
{
    [SerializeField] private DemoCameraDirector _cameraDirector;
    [SerializeField] private ExplorerUIController _explorerUI;

    private Vector3 _overviewOffset = Vector3.zero;
    private float _prevPinchDist = -1f;
    private bool _wasDragging = false;
    private bool _touchStartedInViewport = false;
    private bool _mobileModeInitialized = false;

    public bool IsMobileFlatScreenMode { get; private set; }
    public bool IsGestureActive => _wasDragging;

    private static readonly List<XRDisplaySubsystem> _xrDisplays = new List<XRDisplaySubsystem>();

    private void Awake()
    {
        if (_cameraDirector == null) _cameraDirector = FindAnyObjectByType<DemoCameraDirector>();
        if (_explorerUI == null) _explorerUI = FindAnyObjectByType<ExplorerUIController>();
    }

    private void Start()
    {
        EvaluateAndApplyMode();
    }

    public void EvaluateAndApplyMode()
    {
        bool xrActive = IsXrDisplayActive();
        IsMobileFlatScreenMode = !xrActive;

        if (IsMobileFlatScreenMode)
        {
            if (Camera.main != null)
            {
                var tpd = Camera.main.GetComponent<TrackedPoseDriver>();
                if (tpd != null)
                {
                    tpd.enabled = false;
                }
            }

            if (_cameraDirector != null)
            {
                _cameraDirector.enabled = true;
                _cameraDirector.IsActive = true;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
            if (!_mobileModeInitialized)
            {
                _mobileModeInitialized = true;
                Debug.Log("[MobileModeGuard] No active XR display detected. Flat-screen mobile/desktop mode enabled.");
            }
        }
    }

    private static bool IsXrDisplayActive()
    {
#if !UNITY_WEBGL
        if (XRSettings.isDeviceActive) return true;

        _xrDisplays.Clear();
        SubsystemManager.GetSubsystems(_xrDisplays);
        for (int i = 0; i < _xrDisplays.Count; i++)
        {
            if (_xrDisplays[i].running) return true;
        }
#endif
        return false;
    }

    private void Update()
    {
        if (!IsMobileFlatScreenMode) return;
        if (_explorerUI == null || _cameraDirector == null) return;

        if (!_explorerUI.IsOverview)
        {
            _overviewOffset = Vector3.zero;
            _prevPinchDist = -1f;
            _wasDragging = false;
            _touchStartedInViewport = false;
            return;
        }

        HandleTouchOverviewNavigation();
    }

    private void HandleTouchOverviewNavigation()
    {
        var touchscreen = Touchscreen.current;
        if (touchscreen == null) return;

        int activeCount = 0;
        Vector2 pos0 = Vector2.zero;
        Vector2 delta0 = Vector2.zero;
        Vector2 pos1 = Vector2.zero;
        bool began0 = false;

        var touches = touchscreen.touches;
        for (int i = 0; i < touches.Count; i++)
        {
            var t = touches[i];
            if (!t.press.isPressed) continue;

            if (activeCount == 0)
            {
                pos0 = t.position.ReadValue();
                delta0 = t.delta.ReadValue();
                began0 = t.press.wasPressedThisFrame;
                activeCount++;
            }
            else if (activeCount == 1)
            {
                pos1 = t.position.ReadValue();
                activeCount++;
                break;
            }
        }

        if (activeCount == 0)
        {
            _prevPinchDist = -1f;
            _wasDragging = false;
            _touchStartedInViewport = false;
            return;
        }

        if (began0)
        {
            _touchStartedInViewport = !IsInHudArea(pos0);
            _wasDragging = false;
        }

        if (!_touchStartedInViewport) return;

        if (activeCount >= 2)
        {
            float dist = Vector2.Distance(pos0, pos1);
            if (_prevPinchDist > 0f)
            {
                float diff = dist - _prevPinchDist;
                if (Mathf.Abs(diff) > 1.0f)
                {
                    _wasDragging = true;
                    float zoomDelta = (diff / Mathf.Max(1f, Screen.height)) * 18.0f;
                    _overviewOffset.z = Mathf.Clamp(_overviewOffset.z + zoomDelta, -6.0f, 8.5f);
                    ApplyOverviewTarget();
                }
            }
            _prevPinchDist = dist;
        }
        else
        {
            _prevPinchDist = -1f;
            if (delta0.sqrMagnitude > 4.0f)
            {
                _wasDragging = true;
                float panScale = 22.0f / Mathf.Max(1f, Screen.width);
                _overviewOffset.x = Mathf.Clamp(_overviewOffset.x - delta0.x * panScale, -12.0f, 12.0f);
                _overviewOffset.y = Mathf.Clamp(_overviewOffset.y - delta0.y * panScale * 0.5f, -1.5f, 3.0f);
                ApplyOverviewTarget();
            }
        }
    }

    private void ApplyOverviewTarget()
    {
        Vector3 basePos = TransformerModuleCatalog.OverviewCameraPos;
        Vector3 target = new Vector3(
            Mathf.Clamp(basePos.x + _overviewOffset.x, -12.0f, 12.0f),
            Mathf.Clamp(basePos.y + _overviewOffset.y, 1.5f, 7.0f),
            Mathf.Clamp(basePos.z + _overviewOffset.z, -18.5f, -4.5f)
        );
        _cameraDirector.MoveToPosition(target);
    }

    private bool IsInHudArea(Vector2 screenPos)
    {
        float nativeW = 1920f;
        float nativeH = 1080f;
        float scaleX = (float)Screen.width / nativeW;
        float scaleY = (float)Screen.height / nativeH;
        float scale = Mathf.Pow(scaleX, 0.5f) * Mathf.Pow(scaleY, 0.5f);
        float offsetX = (Screen.width - nativeW * scale) * 0.5f;
        float offsetY = (Screen.height - nativeH * scale) * 0.5f;

        float virtualX = (screenPos.x - offsetX) / scale;
        float virtualY = ((Screen.height - screenPos.y) - offsetY) / scale;

        if (virtualY >= 880f) return true;
        if (_explorerUI != null && _explorerUI.ShowInspector && !_explorerUI.IsOverview && virtualX >= 1410f && virtualY <= 600f) return true;
        return false;
    }
}
