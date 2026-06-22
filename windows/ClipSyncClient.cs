using System.Net.Sockets;
using System.Text;

namespace ClipSyncTray;

/// <summary>
/// Connects to the phone's TCP server (the phone is the server because it
/// has the stable, known hotspot gateway IP). Maintains a persistent
/// connection, auto-reconnecting on a timer if the phone isn't reachable yet
/// or the connection drops - this matters because the laptop will often try
/// to connect before the hotspot is fully up, or the phone app gets killed
/// and restarted.
/// </summary>
public class ClipSyncClient : IDisposable
{
    public event Action? Connected;
    public event Action? Disconnected;
    public event Action<ClipMessage>? MessageReceived;
    public event Action<string>? StatusMessage;

    private readonly string _host;
    private readonly int _port;
    private readonly TimeSpan _reconnectDelay = TimeSpan.FromSeconds(3);

    private TcpClient? _tcpClient;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private volatile bool _running;
    private readonly object _writeLock = new();

    public bool IsConnected => _tcpClient?.Connected == true;

    public ClipSyncClient(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public void Start()
    {
        if (_running) return;
        _running = true;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ConnectLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        _running = false;
        _cts?.Cancel();
        CloseConnection();
    }

    /// <summary>Send clipboard content to the phone. Returns true if sent successfully.</summary>
    public bool Send(ClipMessage message)
    {
        lock (_writeLock)
        {
            if (_writer == null) return false;
            try
            {
                _writer.WriteLine(message.ToJson());
                _writer.Flush();
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
        }
    }

    private async Task ConnectLoopAsync(CancellationToken token)
    {
        while (_running && !token.IsCancellationRequested)
        {
            try
            {
                StatusMessage?.Invoke($"Connecting to {_host}:{_port}...");
                var client = new TcpClient();
                await client.ConnectAsync(_host, _port, token);

                _tcpClient = client;
                var stream = client.GetStream();
                lock (_writeLock)
                {
                    _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
                }

                Connected?.Invoke();
                StatusMessage?.Invoke("Connected");
                FileLogger.Log($"ConnectLoopAsync: entering ReadLoopAsync");

                await ReadLoopAsync(stream, token);

                FileLogger.Log($"ConnectLoopAsync: ReadLoopAsync returned normally (no exception)");
            }
            catch (OperationCanceledException)
            {
                FileLogger.Log($"ConnectLoopAsync: OperationCanceledException - breaking loop");
                break;
            }
            catch (SocketException ex)
            {
                FileLogger.Log($"ConnectLoopAsync: SocketException - {ex.SocketErrorCode} - {ex.Message}");
                StatusMessage?.Invoke($"Not reachable ({ex.SocketErrorCode}), retrying...");
            }
            catch (Exception ex)
            {
                FileLogger.Log($"ConnectLoopAsync: {ex.GetType().Name} - {ex.Message}");
                FileLogger.Log(ex.StackTrace ?? "(no stack trace)");
                StatusMessage?.Invoke($"Connection error: {ex.Message}");
            }

            FileLogger.Log($"ConnectLoopAsync: closing connection and firing Disconnected");
            CloseConnection();
            Disconnected?.Invoke();

            if (!_running) break;

            try
            {
                await Task.Delay(_reconnectDelay, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ReadLoopAsync(NetworkStream stream, CancellationToken token)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (_running && !token.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(token);
            if (line == null)
            {
                FileLogger.Log($"ReadLoopAsync: ReadLineAsync returned null - remote closed the connection");
                break;
            }
            if (string.IsNullOrWhiteSpace(line)) continue;

            FileLogger.Log($"ReadLoopAsync: received line: \"{line}\"");

            var message = ClipMessage.FromJson(line);
            if (message == null)
            {
                FileLogger.Log($"ReadLoopAsync: FromJson returned null, skipping");
                continue;
            }

            if (message.Type == "pong")
            {
                continue;
            }
            if (message.Type == "clip")
            {
                FileLogger.Log($"ReadLoopAsync: dispatching MessageReceived");
                MessageReceived?.Invoke(message);
                FileLogger.Log($"ReadLoopAsync: MessageReceived dispatch returned, continuing loop");
            }
        }
    }

    private void CloseConnection()
    {
        lock (_writeLock)
        {
            try { _writer?.Dispose(); } catch { /* ignore */ }
            _writer = null;
        }
        try { _tcpClient?.Close(); } catch { /* ignore */ }
        _tcpClient = null;
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
