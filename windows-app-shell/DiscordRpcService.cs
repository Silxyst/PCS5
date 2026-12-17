// language: C#, file: windows-app-shell/DiscordRpcService.cs, target: PCS5 Native Discord Rich Presence (IPC Named Pipe)
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace PCS5;

public sealed class DiscordRpcService : IDisposable
{
    private const string DefaultClientId = "1336426227262132274";

    private readonly object _gate = new();
    private NamedPipeClientStream? _pipe;
    private bool _connected;
    private bool _enabled = true;
    private string _clientId = DefaultClientId;
    private string _currentDetails = "No Menu PS5 (PCS5)";
    private string _currentState = "Emulador de PlayStation 2";
    private string _currentLargeText = "PCS5 — PlayStation 5 OS";
    private long _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private string _lastError = "";

    public bool Enabled
    {
        get { lock (_gate) return _enabled; }
        set
        {
            bool changed;
            lock (_gate)
            {
                changed = _enabled != value;
                _enabled = value;
            }
            if (changed)
            {
                if (!value) ClearAndDisconnect();
                else Task.Run(PushCurrentActivity);
            }
        }
    }

    public object GetStatus()
    {
        lock (_gate)
        {
            return new
            {
                enabled = _enabled,
                connected = _connected,
                details = _currentDetails,
                state = _currentState,
                error = _lastError,
            };
        }
    }

    public void SetMenuPresence()
    {
        lock (_gate)
        {
            _currentDetails = "No Menu PS5 (PCS5)";
            _currentState = "Navegando na biblioteca de PS2";
            _currentLargeText = "PCS5 — PlayStation 2 Emulator";
            _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        Task.Run(PushCurrentActivity);
    }

    public void SetPlayingPresence(string title, string serial, string renderer, int upscale)
    {
        string cleanTitle = string.IsNullOrWhiteSpace(title) ? "Jogo PlayStation 2" : title.Trim();
        string ren = string.IsNullOrWhiteSpace(renderer) ? "Vulkan" : renderer;
        lock (_gate)
        {
            _currentDetails = $"Jogando {cleanTitle}";
            _currentState = $"no PCS5 ({ren} {upscale}x)";
            _currentLargeText = string.IsNullOrWhiteSpace(serial) ? cleanTitle : $"{cleanTitle} ({serial})";
            _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        Task.Run(PushCurrentActivity);
    }

    private void PushCurrentActivity()
    {
        lock (_gate)
        {
            if (!_enabled) return;
            try
            {
                if (!EnsureConnectedLocked()) return;

                var payload = new
                {
                    cmd = "SET_ACTIVITY",
                    args = new
                    {
                        pid = Environment.ProcessId,
                        activity = new
                        {
                            details = _currentDetails,
                            state = _currentState,
                            timestamps = new { start = _startTimestamp },
                            assets = new
                            {
                                large_image = "pcs5_logo",
                                large_text = _currentLargeText,
                                small_image = "ps2_disc",
                                small_text = "PlayStation 2",
                            },
                        },
                    },
                    nonce = Guid.NewGuid().ToString("N"),
                };
                SendFrameLocked(1, JsonSerializer.Serialize(payload));
                DrainResponseNonBlockingLocked();
                _lastError = "";
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                DisconnectLocked();
            }
        }
    }

    public void ClearAndDisconnect()
    {
        lock (_gate)
        {
            try
            {
                if (_connected && _pipe != null && _pipe.IsConnected)
                {
                    var clear = new
                    {
                        cmd = "SET_ACTIVITY",
                        args = new { pid = Environment.ProcessId, activity = (object?)null },
                        nonce = Guid.NewGuid().ToString("N"),
                    };
                    SendFrameLocked(1, JsonSerializer.Serialize(clear));
                }
            }
            catch { }
            DisconnectLocked();
        }
    }

    private bool EnsureConnectedLocked()
    {
        if (_connected && _pipe != null && _pipe.IsConnected) return true;
        DisconnectLocked();

        for (int i = 0; i < 10; i++)
        {
            NamedPipeClientStream? candidate = null;
            try
            {
                candidate = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
                candidate.Connect(120);
                _pipe = candidate;
                string handshake = JsonSerializer.Serialize(new { v = 1, client_id = _clientId });
                SendFrameLocked(0, handshake);
                DrainResponseNonBlockingLocked();
                _connected = true;
                _lastError = "";
                return true;
            }
            catch
            {
                try { candidate?.Dispose(); } catch { }
                _pipe = null;
            }
        }

        _lastError = "Discord não está aberto no PC";
        return false;
    }

    private void SendFrameLocked(int opcode, string json)
    {
        if (_pipe == null || !_pipe.IsConnected) throw new IOException("Discord IPC pipe closed");
        byte[] data = Encoding.UTF8.GetBytes(json);
        byte[] header = new byte[8];
        BitConverter.GetBytes(opcode).CopyTo(header, 0);
        BitConverter.GetBytes(data.Length).CopyTo(header, 4);
        _pipe.Write(header, 0, 8);
        _pipe.Write(data, 0, data.Length);
        _pipe.Flush();
    }

    private void DrainResponseNonBlockingLocked()
    {
        if (_pipe == null || !_pipe.IsConnected) return;
        try
        {
            // Read response frame header with short async timeout so we never block UI
            byte[] header = new byte[8];
            using var cts = new CancellationTokenSource(250);
            int read = _pipe.ReadAsync(header, 0, 8, cts.Token).GetAwaiter().GetResult();
            if (read == 8)
            {
                int len = BitConverter.ToInt32(header, 4);
                if (len > 0 && len < 65536)
                {
                    byte[] body = new byte[len];
                    _pipe.ReadAsync(body, 0, len, cts.Token).GetAwaiter().GetResult();
                }
            }
        }
        catch { }
    }

    private void DisconnectLocked()
    {
        _connected = false;
        try { _pipe?.Dispose(); } catch { }
        _pipe = null;
    }

    public void Dispose()
    {
        ClearAndDisconnect();
    }
}
