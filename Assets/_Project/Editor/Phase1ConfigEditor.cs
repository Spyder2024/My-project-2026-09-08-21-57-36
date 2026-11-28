#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

public static class Phase1ConfigEditor
{
    [MenuItem("TransformerXR/Configure/Phase 1")]
    public static void ConfigurePhase1()
    {
        int passCount = 0;
        int failCount = 0;

        Debug.Log("=== TransformerXR Phase 1 Configuration Audit Started ===");

        // 1. Active Build Target / Profile: Switch active build target to BuildTarget.Android (BuildTargetGroup.Android)
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
        EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
        bool pass1 = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
        LogCheck("1/8", "Active Build Target / Profile", pass1, "BuildTarget.Android (BuildTargetGroup.Android)", ref passCount, ref failCount);

        // 2. Scripting Backend: Set Android Scripting Backend to ScriptingImplementation.IL2CPP
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        bool pass2 = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP;
        LogCheck("2/8", "Scripting Backend", pass2, "ScriptingImplementation.IL2CPP", ref passCount, ref failCount);

        // 3. Target Architecture: Set Android target architectures to AndroidArchitecture.ARM64 only
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        bool pass3 = PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64;
        LogCheck("3/8", "Target Architecture", pass3, "AndroidArchitecture.ARM64 only", ref passCount, ref failCount);

        // 4. Minimum API Level: Set Android minSdkVersion to AndroidSdkVersions.AndroidApiLevel29 (API 29)
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        bool pass4 = PlayerSettings.Android.minSdkVersion == AndroidSdkVersions.AndroidApiLevel29;
        LogCheck("4/8", "Minimum API Level", pass4, "AndroidSdkVersions.AndroidApiLevel29 (API 29)", ref passCount, ref failCount);

        // 5. Graphics API (Android): Disable automatic graphics API for Android and set GraphicsDeviceType.OpenGLES3 only (remove Vulkan)
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool pass5 = !PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android) &&
                     apis.Length == 1 && apis[0] == GraphicsDeviceType.OpenGLES3;
        LogCheck("5/8", "Graphics API (Android)", pass5, "GraphicsDeviceType.OpenGLES3 only (remove Vulkan)", ref passCount, ref failCount);

        // 6. Stereo Rendering Mode: Set PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing (Single Pass Instanced)
        PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
        bool pass6 = PlayerSettings.stereoRenderingPath == StereoRenderingPath.Instancing;
        LogCheck("6/8", "Stereo Rendering Mode", pass6, "StereoRenderingPath.Instancing (Single Pass Instanced)", ref passCount, ref failCount);

        // 7. Internet Access: Set PlayerSettings.Android.forceInternetPermission = true (Required)
        PlayerSettings.Android.forceInternetPermission = true;
        bool pass7 = PlayerSettings.Android.forceInternetPermission;
        LogCheck("7/8", "Internet Access", pass7, "PlayerSettings.Android.forceInternetPermission = true (Required)", ref passCount, ref failCount);

        // 8. XR Plug-in Management (OpenXR) & 9. Input System Backend
        bool pass8_xr = ConfigureOpenXR();
        bool pass9_input = ConfigureInputSystem();
        bool pass8 = pass8_xr && pass9_input;
        LogCheck("8/8", "XR Plug-in Management (OpenXR) & Input System Backend", pass8, 
            $"OpenXRLoader Enabled for Android & Standalone: {pass8_xr}, Active Input Handling (New Input System): {pass9_input}", ref passCount, ref failCount);

        AssetDatabase.SaveAssets();

        Debug.Log($"=== TransformerXR Phase 1 Configuration Audit Completed: {passCount}/8 PASS, {failCount} FAIL ===");
    }

    private static bool ConfigureOpenXR()
    {
        try
        {
            var getOrCreateMethod = typeof(UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget)
                .GetMethod("GetOrCreate", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (getOrCreateMethod == null) return false;

            var buildTargetSettings = getOrCreateMethod.Invoke(null, null) as UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget;
            if (buildTargetSettings == null) return false;

            string openXRLoaderType = typeof(UnityEngine.XR.OpenXR.OpenXRLoader).FullName;
            var groups = new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone };

            foreach (var group in groups)
            {
                if (!buildTargetSettings.HasSettingsForBuildTarget(group))
                    buildTargetSettings.CreateDefaultSettingsForBuildTarget(group);

                if (!buildTargetSettings.HasManagerSettingsForBuildTarget(group))
                    buildTargetSettings.CreateDefaultManagerSettingsForBuildTarget(group);

                var mgr = buildTargetSettings.ManagerSettingsForBuildTarget(group);
                if (mgr != null)
                {
                    UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(mgr, openXRLoaderType, group);
                }
            }

            EditorUtility.SetDirty(buildTargetSettings);

            bool androidAssigned = UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.IsLoaderAssigned(openXRLoaderType, BuildTargetGroup.Android);
            bool standaloneAssigned = UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.IsLoaderAssigned(openXRLoaderType, BuildTargetGroup.Standalone);

            return androidAssigned && standaloneAssigned;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Phase1ConfigEditor] XR OpenXR Configuration exception: {ex.Message}");
            return false;
        }
    }

    private static bool ConfigureInputSystem()
    {
        try
        {
            var playerSettingsObj = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            var so = new SerializedObject(playerSettingsObj);
            var sp = so.FindProperty("activeInputHandler");
            if (sp != null)
            {
                if (sp.intValue != 1)
                {
                    sp.intValue = 1;
                    so.ApplyModifiedProperties();
                }
                return sp.intValue == 1;
            }
            return false;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Phase1ConfigEditor] Input System Configuration exception: {ex.Message}");
            return false;
        }
    }

    private static void LogCheck(string checkNum, string checkName, bool passed, string detail, ref int passCount, ref int failCount)
    {
        if (passed)
        {
            passCount++;
            Debug.Log($"[PASS] {checkNum}: {checkName} -> {detail}");
        }
        else
        {
            failCount++;
            Debug.LogError($"[FAIL] {checkNum}: {checkName} -> {detail}");
        }
    }
}
#endif
