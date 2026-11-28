#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

public static class WebGLBuildEditor
{
    [MenuItem("TransformerXR/Build/WebGL Website")]
    public static void BuildWebGLWebsite()
    {
        Debug.Log("=== TransformerXR WebGL Website Build Started ===");

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            Debug.LogError("[BUILD FAILED] WebGL Build Support module is NOT installed for this Unity Editor! Please install WebGL Build Support in Unity Hub.");
            return;
        }

        string[] scenes = new[]
        {
            "Assets/_Project/Scenes/02_TransformerTheater.unity"
        };

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string webRoot = Path.Combine(projectRoot, "web");
        string outputDir = Path.Combine(webRoot, "unity-build");
        if (!Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        BuildTarget prevTarget = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup prevGroup = BuildPipeline.GetBuildTargetGroup(prevTarget);

        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            }

            // Configure WebGL 2.0 + Gzip with decompression fallback (works on GitHub Pages, Vercel, and http.server)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null)
            {
                Debug.LogError("[BUILD FAILED] WebGL BuildPipeline.BuildPlayer returned null report.");
                return;
            }

            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                long totalBytes = 0;
                string buildSubdir = Path.Combine(outputDir, "Build");
                if (Directory.Exists(buildSubdir))
                {
                    foreach (var file in Directory.GetFiles(buildSubdir))
                    {
                        totalBytes += new FileInfo(file).Length;
                    }
                }
                double mb = totalBytes / (1024.0 * 1024.0);
                Debug.Log($"[BUILD SUCCESS] WebGL Website build generated at: {outputDir} (Build/ total: {totalBytes} bytes, {mb:F2} MB, Time: {summary.totalTime.TotalSeconds:F1}s)");
            }
            else
            {
                Debug.LogError($"[BUILD FAILED] WebGL build ended with result: {summary.result}. Total errors: {summary.totalErrors}");
            }
        }
        finally
        {
            // Restore previous active build target (e.g., Android for Quest 3)
            if (EditorUserBuildSettings.activeBuildTarget != prevTarget)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(prevGroup, prevTarget);
                Debug.Log($"[WebGLBuildEditor] Restored active build target to {prevTarget} ({prevGroup}).");
            }
        }
    }
}
#endif
