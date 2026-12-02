#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using TransformerXR;

[InitializeOnLoad]
public static class RecordDemoEditor
{
    private const string SessionKeySubmission = "TransformerXR_RecordActive";
    private const string SessionKeyInteractive = "TransformerXR_RecordInteractiveActive";
    private const string SessionKeyFullSubmission = "TransformerXR_RecordFullSubmissionActive";
    private const string ScenePath = "Assets/_Project/Scenes/02_TransformerTheater.unity";
    private static RecorderController s_RecorderController;

    static RecordDemoEditor()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("TransformerXR/Record/Record Full Submission Video")]
    public static void RecordFullSubmissionVideo()
    {
        Debug.Log("[RecordDemoEditor] Initializing FULL Uncut Submission Video recording (EditorPrefs)...");

        string buildsDir = Path.Combine(Application.dataPath, "_Project/Builds");
        if (!Directory.Exists(buildsDir))
        {
            Directory.CreateDirectory(buildsDir);
        }

        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var runtimeObj = GameObject.Find("[ClientRuntime]");
        if (runtimeObj != null)
        {
            var driver = runtimeObj.GetComponent<AutomatedDemoDriver>();
            if (driver != null) driver.AutoRunOnStart = false;

            var expUI = runtimeObj.GetComponent<ExplorerUIController>();
            if (expUI != null) expUI.AutoPlayDemoMode = false;

            var camDir = runtimeObj.GetComponent<DemoCameraDirector>();
            if (camDir != null) camDir.AutoPlayDemoMode = false;

            EditorUtility.SetDirty(runtimeObj);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        SessionState.SetBool(SessionKeyInteractive, false);
        SessionState.SetBool(SessionKeySubmission, false);
        EditorPrefs.SetBool("TransformerXR_RecordFullDemo", true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("TransformerXR/Record/Record Interactive Verification")]
    public static void RecordInteractiveVerification()
    {
        Debug.Log("[RecordDemoEditor] Initializing automated interactive explorer verification recording...");

        string buildsDir = Path.Combine(Application.dataPath, "_Project/Builds");
        if (!Directory.Exists(buildsDir))
        {
            Directory.CreateDirectory(buildsDir);
        }

        // 1. Ensure Theater Scene is open
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // 2. Ensure AutomatedDemoDriver exists in scene
        var runtimeObj = GameObject.Find("[ClientRuntime]");
        if (runtimeObj != null)
        {
            var driver = runtimeObj.GetComponent<AutomatedDemoDriver>();
            if (driver == null)
            {
                driver = runtimeObj.AddComponent<AutomatedDemoDriver>();
            }
            driver.AutoRunOnStart = false; // Triggered programmatically on play mode enter

            var expUI = runtimeObj.GetComponent<ExplorerUIController>();
            if (expUI != null) expUI.AutoPlayDemoMode = false;

            var camDir = runtimeObj.GetComponent<DemoCameraDirector>();
            if (camDir != null) camDir.AutoPlayDemoMode = false;

            EditorUtility.SetDirty(runtimeObj);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        // 3. Mark session active and enter Play Mode
        SessionState.SetBool(SessionKeyInteractive, true);
        Debug.Log("[RecordDemoEditor] Transitioning into Play Mode with Unity Recorder enabled for Interactive Verification...");
        EditorApplication.isPlaying = true;
    }

    [MenuItem("TransformerXR/Record/Play And Record Demo")]
    public static void PlayAndRecordDemo()
    {
        Debug.Log("[RecordDemoEditor] Initializing automated submission demo recording...");

        string buildsDir = Path.Combine(Application.dataPath, "_Project/Builds");
        if (!Directory.Exists(buildsDir))
        {
            Directory.CreateDirectory(buildsDir);
        }

        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var runtimeObj = GameObject.Find("[ClientRuntime]");
        if (runtimeObj != null)
        {
            var driver = runtimeObj.GetComponent<AutomatedDemoDriver>();
            if (driver == null)
            {
                driver = runtimeObj.AddComponent<AutomatedDemoDriver>();
            }
            EditorUtility.SetDirty(runtimeObj);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }

        SessionState.SetBool(SessionKeySubmission, true);
        Debug.Log("[RecordDemoEditor] Transitioning into Play Mode with Unity Recorder enabled...");
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            bool isInteractive = SessionState.GetBool(SessionKeyInteractive, false);
            bool isSubmission = SessionState.GetBool(SessionKeySubmission, false);

            if (isInteractive || isSubmission)
            {
                string outputName = isInteractive
                    ? "TransformerXR_InteractiveExplorer_Verify_v2"
                    : "TransformerXR_SubmissionDemo";

                StartRecordingInPlayMode(outputName, isInteractive, false);
            }
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            if (s_RecorderController != null && s_RecorderController.IsRecording())
            {
                s_RecorderController.StopRecording();
                Debug.Log("[RecordDemoEditor] Recorder stopped on exiting Play Mode.");
            }
            s_RecorderController = null;
            SessionState.SetBool(SessionKeyFullSubmission, false);
            SessionState.SetBool(SessionKeyInteractive, false);
            SessionState.SetBool(SessionKeySubmission, false);

            // Guarantee interactive mode flags are restored
            var runtimeObj = GameObject.Find("[ClientRuntime]");
            if (runtimeObj != null)
            {
                var driver = runtimeObj.GetComponent<AutomatedDemoDriver>();
                if (driver != null) driver.AutoRunOnStart = false;

                var expUI = runtimeObj.GetComponent<ExplorerUIController>();
                if (expUI != null) expUI.AutoPlayDemoMode = false;

                var camDir = runtimeObj.GetComponent<DemoCameraDirector>();
                if (camDir != null) camDir.AutoPlayDemoMode = false;
            }
        }
    }

    private static void StartRecordingInPlayMode(string outputFileName, bool isInteractive, bool isFull = false)
    {
        Debug.Log($"[RecordDemoEditor] Entered Play Mode — Configuring MovieRecorderSettings for {outputFileName}...");

        try
        {
            var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            controllerSettings.SetRecordModeToManual();
            controllerSettings.FrameRate = 30.0f;
            controllerSettings.FrameRatePlayback = FrameRatePlayback.Variable;

            var movieSettings = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movieSettings.name = "TransformerXR_MovieRecorder";
            movieSettings.Enabled = true;

            // 1920x1080 FHD resolution
            movieSettings.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = 1920,
                OutputHeight = 1080
            };
            movieSettings.CaptureAudio = true;

            string outputPath = Path.Combine(Application.dataPath, $"_Project/Builds/{outputFileName}");
            movieSettings.OutputFile = outputPath;

            controllerSettings.AddRecorderSettings(movieSettings);

            s_RecorderController = new RecorderController(controllerSettings);
            s_RecorderController.PrepareRecording();
            bool started = s_RecorderController.StartRecording();

            Debug.Log($"[RecordDemoEditor] Unity Recorder StartRecording result: {started}. Output path: {outputPath}.mp4");

            // Hook driver completion to stop recording and exit playmode
            AutomatedDemoDriver.OnDemoFinished += HandleDemoFinished;
            EditorApplication.update += PollDriverCompletion;

            if (isFull)
            {
                // Handled cleanly in AutomatedDemoDriver.Start() after Awake() & GoldenFixtureLoader.Start()
            }
            else if (isInteractive)
            {
                var driver = UnityEngine.Object.FindAnyObjectByType<AutomatedDemoDriver>();
                if (driver != null)
                {
                    driver.TriggerInteractiveVerification();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[RecordDemoEditor] Exception setting up recorder: {ex.Message}\n{ex.StackTrace}");
        }
    }

    private static void PollDriverCompletion()
    {
        var driver = UnityEngine.Object.FindAnyObjectByType<AutomatedDemoDriver>();
        if (driver != null && driver.IsFinished)
        {
            EditorApplication.update -= PollDriverCompletion;
            HandleDemoFinished();
        }
    }

    private static void HandleDemoFinished()
    {
        AutomatedDemoDriver.OnDemoFinished -= HandleDemoFinished;
        EditorApplication.update -= PollDriverCompletion;

        Debug.Log("[RecordDemoEditor] Demo sequence completed. Stopping recording and exiting Play Mode...");

        if (s_RecorderController != null && s_RecorderController.IsRecording())
        {
            s_RecorderController.StopRecording();
            Debug.Log("[RecordDemoEditor] Recorder successfully stopped.");
        }

        SessionState.SetBool(SessionKeyFullSubmission, false);
        SessionState.SetBool(SessionKeyInteractive, false);
        SessionState.SetBool(SessionKeySubmission, false);

        // Exit play mode automatically
        EditorApplication.isPlaying = false;

        string finalVideoPath = Path.Combine(Application.dataPath, "_Project/Builds/TransformerXR_InteractiveExplorer_Verify_v2.mp4");
        Debug.Log($"[DEMO RECORDING COMPLETE] Final video expected at: {finalVideoPath}");
    }
}
#endif
