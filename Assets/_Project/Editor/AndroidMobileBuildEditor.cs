#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;

public static class AndroidMobileBuildEditor
{
    [MenuItem("TransformerXR/Build/Android Phone APK")]
    public static void BuildAndroidPhoneApk()
    {
        Debug.Log("=== TransformerXR Android Phone (Non-VR Mobile) APK Build Started ===");

        string[] scenes = new[]
        {
            "Assets/_Project/Scenes/02_TransformerTheater.unity"
        };

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string rootBuildDir = Path.Combine(projectRoot, "Builds");
        if (!Directory.Exists(rootBuildDir))
        {
            Directory.CreateDirectory(rootBuildDir);
        }

        string rootApkPath = Path.Combine(rootBuildDir, "TransformerXR-Phone.apk");
        string openXRLoaderType = typeof(UnityEngine.XR.OpenXR.OpenXRLoader).FullName;

        // 1. Save current Quest XR & orientation state
        XRGeneralSettingsPerBuildTarget buildTargetSettings = GetXrBuildTargetSettings();
        bool wasOpenXrAssigned = XRPackageMetadataStore.IsLoaderAssigned(openXRLoaderType, BuildTargetGroup.Android);
        UIOrientation prevOrientation = PlayerSettings.defaultInterfaceOrientation;
        bool prevAutoLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft;
        bool prevAutoLandscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
        bool prevAutoPortrait = PlayerSettings.allowedAutorotateToPortrait;
        bool prevAutoPortraitUpsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;

        Debug.Log($"[AndroidMobileBuildEditor] Saved state: Android OpenXR assigned={wasOpenXrAssigned}, Orientation={prevOrientation}");

        try
        {
            // 2. Temporarily configure for standard non-VR Android phones
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            if (buildTargetSettings != null && wasOpenXrAssigned)
            {
                var mgr = buildTargetSettings.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
                if (mgr != null)
                {
                    bool removed = XRPackageMetadataStore.RemoveLoader(mgr, openXRLoaderType, BuildTargetGroup.Android);
                    EditorUtility.SetDirty(buildTargetSettings);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[AndroidMobileBuildEditor] Temporarily disabled OpenXRLoader for Android Phone build (removed={removed}).");
                }
            }

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Keep Quest-compatible baseline settings for ARM64 phones
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.forceInternetPermission = true;

            BuildPlayerOptions buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = rootApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            if (report == null)
            {
                Debug.LogError("[BUILD FAILED] BuildPipeline.BuildPlayer returned null report.");
                return;
            }

            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                FileInfo fileInfo = new FileInfo(rootApkPath);
                long bytes = fileInfo.Exists ? fileInfo.Length : 0;
                double mb = bytes / (1024.0 * 1024.0);

                string assetsBuildDir = Path.Combine(Application.dataPath, "_Project", "Builds");
                if (!Directory.Exists(assetsBuildDir))
                {
                    Directory.CreateDirectory(assetsBuildDir);
                }
                string assetsApkPath = Path.Combine(assetsBuildDir, "TransformerXR-Phone.apk");
                File.Copy(rootApkPath, assetsApkPath, true);

                Debug.Log($"[BUILD SUCCESS] Android Phone APK generated at: {rootApkPath} and mirrored to {assetsApkPath} ({bytes} bytes, {mb:F2} MB)");
            }
            else
            {
                Debug.LogError($"[BUILD FAILED] Android Phone APK build ended with result: {summary.result}. Total errors: {summary.totalErrors}");
            }
        }
        finally
        {
            // 3. CRITICAL: Restore Quest 3 OpenXR state & orientation settings
            if (buildTargetSettings != null && wasOpenXrAssigned)
            {
                var mgr = buildTargetSettings.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
                if (mgr != null)
                {
                    XRPackageMetadataStore.AssignLoader(mgr, openXRLoaderType, BuildTargetGroup.Android);
                    EditorUtility.SetDirty(buildTargetSettings);
                }
            }

            PlayerSettings.defaultInterfaceOrientation = prevOrientation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = prevAutoLandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeRight = prevAutoLandscapeRight;
            PlayerSettings.allowedAutorotateToPortrait = prevAutoPortrait;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = prevAutoPortraitUpsideDown;
            AssetDatabase.SaveAssets();

            bool restored = XRPackageMetadataStore.IsLoaderAssigned(openXRLoaderType, BuildTargetGroup.Android);
            Debug.Log($"[AndroidMobileBuildEditor] Restored Quest 3 state: Android OpenXR assigned={restored} (expected={wasOpenXrAssigned}).");
        }
    }

    private static XRGeneralSettingsPerBuildTarget GetXrBuildTargetSettings()
    {
        var getOrCreateMethod = typeof(XRGeneralSettingsPerBuildTarget)
            .GetMethod("GetOrCreate", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        return getOrCreateMethod?.Invoke(null, null) as XRGeneralSettingsPerBuildTarget;
    }
}
#endif
