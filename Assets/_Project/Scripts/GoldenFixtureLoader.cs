namespace TransformerXR;

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class GoldenFixtureLoader : MonoBehaviour
{
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private TextAsset _fixtureTextAsset;
    [SerializeField] private string _fixtureRelativePath = "../server/fixtures/golden_trace_long.jsonl";
    [SerializeField] private bool _autoLoadOnStart = true;

    public string FixtureRelativePath
    {
        get => _fixtureRelativePath;
        set => _fixtureRelativePath = value;
    }

    public TextAsset FixtureTextAsset
    {
        get => _fixtureTextAsset;
        set => _fixtureTextAsset = value;
    }

    private void Awake()
    {
        if (_timeline == null)
        {
            _timeline = GetComponent<TraceTimeline>();
        }
    }

    private void Start()
    {
        if (_autoLoadOnStart)
        {
            LoadFixture();
        }
    }

    public bool LoadFixture(string relativePath = null)
    {
        if (_timeline == null)
        {
            _timeline = GetComponent<TraceTimeline>();
        }

        // 1. Try embedded TextAsset first (ideal for standalone Android APK)
        if (_fixtureTextAsset != null && !string.IsNullOrEmpty(_fixtureTextAsset.text))
        {
            return LoadFromRawText(_fixtureTextAsset.text, _fixtureTextAsset.name);
        }

        // 1b. Try Resources.Load<TextAsset> ("golden_trace_long" under Assets/_Project/Resources/)
        string resName = string.IsNullOrEmpty(relativePath) ? "golden_trace_long" : Path.GetFileNameWithoutExtension(relativePath);
        TextAsset resAsset = Resources.Load<TextAsset>(resName);
        if (resAsset == null && resName != "golden_trace_long")
        {
            resAsset = Resources.Load<TextAsset>("golden_trace_long");
        }
        if (resAsset != null && !string.IsNullOrEmpty(resAsset.text))
        {
            _fixtureTextAsset = resAsset;
            Debug.Log($"[GoldenFixtureLoader] Loaded bundled Resources TextAsset '{resAsset.name}'.");
            return LoadFromRawText(resAsset.text, resAsset.name);
        }

        // 2. Try file system paths (Desktop debug / persistentDataPath / StreamingAssets)
        string targetRel = string.IsNullOrEmpty(relativePath) ? _fixtureRelativePath : relativePath;
        string fileName = Path.GetFileName(targetRel);

        string[] candidatePaths = new[]
        {
            Path.GetFullPath(Path.Combine(Application.dataPath, targetRel)),
            Path.Combine(Application.persistentDataPath, fileName),
            Path.Combine(Application.streamingAssetsPath, fileName),
            Path.Combine(Application.streamingAssetsPath, targetRel)
        };

        foreach (var fullPath in candidatePaths)
        {
            if (File.Exists(fullPath))
            {
                try
                {
                    string content = File.ReadAllText(fullPath);
                    return LoadFromRawText(content, Path.GetFileName(fullPath));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[GoldenFixtureLoader] Could not read candidate {fullPath}: {ex.Message}");
                }
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        string androidStreamingPath = Path.Combine(Application.streamingAssetsPath, fileName);
        try
        {
            using var uwr = UnityEngine.Networking.UnityWebRequest.Get(androidStreamingPath);
            uwr.SendWebRequest();
            while (!uwr.isDone) { }
            if (uwr.result == UnityEngine.Networking.UnityWebRequest.Result.Success && !string.IsNullOrEmpty(uwr.downloadHandler.text))
            {
                Debug.Log($"[GoldenFixtureLoader] Successfully loaded {fileName} via UnityWebRequest on Android.");
                return LoadFromRawText(uwr.downloadHandler.text, fileName);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[GoldenFixtureLoader] UnityWebRequest failed for {androidStreamingPath}: {ex.Message}");
        }
#endif

        Debug.LogError($"[GoldenFixtureLoader] Fixture file not found in candidates for target: {targetRel}");
        return false;
    }

    public bool LoadFromRawText(string rawText, string sourceName)
    {
        var events = new List<TraceEvent>();
        int lineIndex = 0;

        try
        {
            using var reader = new StringReader(rawText);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                lineIndex++;
                if (string.IsNullOrWhiteSpace(line)) continue;

                var ev = TraceEventParser.Parse(line);
                if (ev != null)
                {
                    events.Add(ev);
                }
                else
                {
                    Debug.LogWarning($"[GoldenFixtureLoader] Failed to parse line {lineIndex} in {sourceName}");
                }
            }

            if (_timeline != null)
            {
                _timeline.SetEvents(events);
            }

            Debug.Log($"[GoldenFixtureLoader] Successfully loaded {events.Count} events from {sourceName} into TraceTimeline (Zero Server Running).");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[GoldenFixtureLoader] Error parsing text from {sourceName}: {ex.Message}");
            return false;
        }
    }
}
