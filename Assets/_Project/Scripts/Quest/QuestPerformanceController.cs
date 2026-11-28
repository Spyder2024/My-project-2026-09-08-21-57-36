namespace TransformerXR;

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public sealed class QuestPerformanceController : MonoBehaviour
{
    [SerializeField] private float _foveatedRenderingLevel = 0.75f;
    [SerializeField] private int _targetFrameRate = 72;

    public float FoveatedRenderingLevel => _foveatedRenderingLevel;
    public int TargetFrameRate => _targetFrameRate;

    private void Awake()
    {
#if !UNITY_WEBGL
        Application.targetFrameRate = _targetFrameRate;
        QualitySettings.vSyncCount = 0;
#endif
    }

    private void Start()
    {
        ApplyPerformanceSettings();
    }

    public void ApplyPerformanceSettings()
    {
#if !UNITY_WEBGL
        var displaySubsystems = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displaySubsystems);

        string deviceName = SystemInfo.deviceModel;
        string stereoMode = XRSettings.stereoRenderingMode.ToString();
        bool foveationApplied = false;

        foreach (var display in displaySubsystems)
        {
            if (display != null)
            {
                display.foveatedRenderingLevel = _foveatedRenderingLevel;
                foveationApplied = true;
            }
        }

        Debug.Log($"[QuestPerformanceController] Device: '{deviceName}', Stereo Mode: {stereoMode}, Target FPS: {_targetFrameRate}, Foveation Level: {_foveatedRenderingLevel} (Subsystems: {displaySubsystems.Count}, Applied: {foveationApplied})");
#else
        Debug.Log("[QuestPerformanceController] Running in WebGL mode — XR performance overrides skipped.");
#endif
    }
}
