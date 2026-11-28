#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class QuestBuildEditor
{
    [MenuItem("TransformerXR/Build/Quest APK")]
    public static void BuildQuestApk()
    {
        Debug.Log("=== TransformerXR Quest 3 APK Build Started ===");

        string[] scenes = new[]
        {
            "Assets/_Project/Scenes/02_TransformerTheater.unity",
            "Assets/_Project/Scenes/01_DesktopDebug.unity"
        };

        // Unity disallows building directly inside Assets/. Build to Builds/ at project root.
        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string rootBuildDir = Path.Combine(projectRoot, "Builds");
        if (!Directory.Exists(rootBuildDir))
        {
            Directory.CreateDirectory(rootBuildDir);
        }

        string rootApkPath = Path.Combine(rootBuildDir, "TransformerXR-dev.apk");

        // Enforce Android build settings
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
        PlayerSettings.Android.forceInternetPermission = true;

        // Ensure 02_TransformerTheater.unity is at index 0 (enabled) in EditorBuildSettings
        var sceneList = new System.Collections.Generic.List<EditorBuildSettingsScene>();
        sceneList.Add(new EditorBuildSettingsScene("Assets/_Project/Scenes/02_TransformerTheater.unity", true));
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path != "Assets/_Project/Scenes/02_TransformerTheater.unity")
            {
                sceneList.Add(s);
            }
        }
        EditorBuildSettings.scenes = sceneList.ToArray();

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

            // Also mirror to Assets/_Project/Builds/ for repository requirements
            string assetsBuildDir = Path.Combine(Application.dataPath, "_Project", "Builds");
            if (!Directory.Exists(assetsBuildDir))
            {
                Directory.CreateDirectory(assetsBuildDir);
            }
            string assetsApkPath = Path.Combine(assetsBuildDir, "TransformerXR-dev.apk");
            try
            {
                File.Copy(rootApkPath, assetsApkPath, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[QuestBuildEditor] Notice mirroring APK to Assets: {ex.Message}");
            }

            Debug.Log($"[BUILD SUCCESS] Quest 3 APK generated at: {rootApkPath} and mirrored to {assetsApkPath} ({bytes} bytes, {mb:F2} MB)");
        }
        else
        {
            Debug.LogError($"[BUILD FAILED] Quest 3 APK build ended with result: {summary.result}. Total errors: {summary.totalErrors}");
        }
    }
}
#endif
