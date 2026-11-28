namespace TransformerXR;

using System;
using System.IO;
using System.Text;
#if !UNITY_WEBGL
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
#endif
using Newtonsoft.Json;
using UnityEngine;

public sealed class TcpTraceClient : MonoBehaviour
{
    [System.Serializable]
    public class ServerConfig
    {
        public string host = "192.168.1.4";
        public int port = 5555;
        public bool autoFallbackToFixture = true;
    }

    [SerializeField] private string _host = "192.168.1.4";
    [SerializeField] private int _port = 5555;
    [SerializeField] private bool _autoFallbackToFixture = true;
    [SerializeField] private TraceTimeline _timeline;
    [SerializeField] private int _maxDrainedPerFrame = 100;

#if !UNITY_WEBGL
    private readonly ConcurrentQueue<TraceEvent> _inboundQueue = new();
    private readonly ConcurrentQueue<string> _outboundQueue = new();

    private Thread _workerThread;
    private CancellationTokenSource _cts;
    private TcpClient _tcpClient;
    private bool _wasConnected = false;
    private bool _hasFallenBack = false;
    private int _connectionFailures = 0;

    public bool IsConnected => _tcpClient != null && _tcpClient.Connected;
#else
    public bool IsConnected => false;
#endif
    public string Host => _host;
    public int Port => _port;

    public event Action<bool> OnConnectionStateChanged;

    private void Awake()
    {
        if (_timeline == null)
        {
            _timeline = GetComponent<TraceTimeline>();
        }

#if !UNITY_WEBGL
        LoadServerConfig();
#endif
    }

    private void Start()
    {
#if UNITY_WEBGL
        // WebGL browsers disallow raw TCP sockets; load bundled golden trace automatically
        if (_timeline != null && _timeline.Count == 0)
        {
            var fixtureLoader = FindAnyObjectByType<GoldenFixtureLoader>();
            if (fixtureLoader != null)
            {
                Debug.Log("[TcpTraceClient] WebGL mode active. Loading bundled golden_trace_long TextAsset.");
                fixtureLoader.LoadFixture();
            }
        }
#else
        StartClientThread();
#endif
    }

#if !UNITY_WEBGL

    private void LoadServerConfig()
    {
        try
        {
            string configPath = Path.Combine(Application.persistentDataPath, "server_config.json");
            if (File.Exists(configPath))
            {
                string json = File.ReadAllText(configPath);
                var config = JsonConvert.DeserializeObject<ServerConfig>(json);
                if (config != null)
                {
                    if (!string.IsNullOrEmpty(config.host)) _host = config.host;
                    if (config.port > 0) _port = config.port;
                    _autoFallbackToFixture = config.autoFallbackToFixture;
                    Debug.Log($"[TcpTraceClient] Loaded server config from persistentDataPath: {_host}:{_port}");
                    return;
                }
            }
            else
            {
                // Write template config for sideloading/editing
                var template = new ServerConfig { host = _host, port = _port, autoFallbackToFixture = _autoFallbackToFixture };
                File.WriteAllText(configPath, JsonConvert.SerializeObject(template, Formatting.Indented));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[TcpTraceClient] Notice loading server_config.json: {ex.Message}");
        }
    }

    public void StartClientThread()
    {
        StopClientThread();

        _cts = new CancellationTokenSource();
        _workerThread = new Thread(NetworkWorkerLoop)
        {
            IsBackground = true,
            Name = "TransformerXR_TcpWorker"
        };
        _workerThread.Start();
    }

    public void StopClientThread()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            try { _tcpClient?.Close(); } catch { }
            if (_workerThread != null && _workerThread.IsAlive)
            {
                _workerThread.Join(500);
            }
            _cts.Dispose();
            _cts = null;
        }
    }

    public void SendRun(string prompt, int maxTokens = 20, float temperature = 0f, int? topK = null, int seed = 42)
    {
        var runCmd = new
        {
            type = "run",
            prompt = prompt,
            max_tokens = maxTokens,
            temperature = temperature,
            top_k = topK,
            seed = seed
        };
        string json = JsonConvert.SerializeObject(runCmd);
        _outboundQueue.Enqueue(json);
    }

    public void SendStop()
    {
        var stopCmd = new { type = "stop" };
        string json = JsonConvert.SerializeObject(stopCmd);
        _outboundQueue.Enqueue(json);
    }

    private void NetworkWorkerLoop()
    {
        var token = _cts.Token;

        while (!token.IsCancellationRequested)
        {
            try
            {
                using var client = new TcpClient();
                _tcpClient = client;

                var connectTask = client.ConnectAsync(_host, _port);
                connectTask.Wait(2000, token);

                if (!client.Connected)
                {
                    Interlocked.Increment(ref _connectionFailures);
                    Thread.Sleep(1000);
                    continue;
                }

                _connectionFailures = 0;

                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

                while (!token.IsCancellationRequested && client.Connected)
                {
                    // Send queued commands
                    while (_outboundQueue.TryDequeue(out var cmd))
                    {
                        writer.WriteLine(cmd);
                    }

                    // Read incoming lines if available
                    if (stream.DataAvailable)
                    {
                        string line = reader.ReadLine();
                        if (line != null)
                        {
                            var ev = TraceEventParser.Parse(line);
                            if (ev != null)
                            {
                                _inboundQueue.Enqueue(ev);
                            }
                        }
                    }
                    else
                    {
                        Thread.Sleep(5);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception)
            {
                Interlocked.Increment(ref _connectionFailures);
                Thread.Sleep(1500);
            }
            finally
            {
                try { _tcpClient?.Close(); } catch { }
                _tcpClient = null;
            }
        }
    }

    private void Update()
    {
        bool connected = IsConnected;
        if (connected != _wasConnected)
        {
            _wasConnected = connected;
            OnConnectionStateChanged?.Invoke(_wasConnected);
        }

        // Check offline fallback if server is unreachable
        if (!_wasConnected && _autoFallbackToFixture && !_hasFallenBack && _connectionFailures >= 2)
        {
            if (_timeline != null && _timeline.Count == 0)
            {
                _hasFallenBack = true;
                var fixtureLoader = FindAnyObjectByType<GoldenFixtureLoader>();
                if (fixtureLoader != null)
                {
                    Debug.Log($"[TcpTraceClient] PC server at {_host}:{_port} unreachable. Falling back to GoldenFixtureLoader offline playback.");
                    fixtureLoader.LoadFixture();
                }
            }
        }

        int drained = 0;
        while (drained < _maxDrainedPerFrame && _inboundQueue.TryDequeue(out var ev))
        {
            drained++;
            if (_timeline != null)
            {
                if (ev is HelloEvent)
                {
                    _timeline.Clear();
                }
                _timeline.AddEvent(ev);
            }

            if (ev is ErrorEvent err)
            {
                Debug.LogError($"[TcpTraceClient] Server Error ({err.Code}): {err.Message}");
            }
        }
    }

    private void OnDestroy()
    {
        StopClientThread();
    }

    private void OnDisable()
    {
        StopClientThread();
    }

    private void OnApplicationQuit()
    {
        StopClientThread();
    }
#else
    public void StartClientThread() { }
    public void StopClientThread() { }
    public void SendRun(string prompt, int maxTokens = 20, float temperature = 0f, int? topK = null, int seed = 42)
    {
        Debug.Log("[TcpTraceClient] WebGL mode: live TCP server disabled; using bundled offline trace.");
    }
    public void SendStop() { }
#endif
}
