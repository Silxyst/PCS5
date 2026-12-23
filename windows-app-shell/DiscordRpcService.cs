// language: C#, file: windows-app-shell/DiscordRpcService.cs, target: PCS5 Native Discord Rich Presence (3D Covers + PCS5 HD Icon + Clickable Buttons)
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace PCS5;

public sealed class DiscordRpcService : IDisposable
{
    private const string DefaultClientId = "1585138790148866091";
    private const string Pcs5IconUrl = "https://silxyst.github.io/PCS5/assets/pcs5-icon.png";
    private const string Pcs5SiteUrl = "https://silxyst.github.io/PCS5/";
    private const string Pcs5DownloadUrl = "https://github.com/Silxyst/PCS5/releases/latest";

    private readonly object _gate = new();
    private NamedPipeClientStream? _pipe;
    private bool _connected;
    private bool _enabled = true;
    private string _clientId = DefaultClientId;
    private string _currentDetails = "No Menu PS5 — PCS5 Console OS";
    private string _currentState = "Navegando na biblioteca de PS2";
    private string _currentLargeImage = Pcs5IconUrl;
    private string _currentLargeText = "PCS5 — PlayStation 2 Emulator";
    private string _currentSmallImage = Pcs5IconUrl;
    private string _currentSmallText = "PCS5 Console OS • Vulkan 1.3";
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

    public void ConfigureClientId(string? clientId)
    {
        string clean = (clientId ?? "").Trim();
        if (string.IsNullOrEmpty(clean)) clean = DefaultClientId;
        bool changed;
        lock (_gate)
        {
            changed = !string.Equals(_clientId, clean, StringComparison.Ordinal);
            _clientId = clean;
        }
        if (changed)
        {
            ClearAndDisconnect();
            if (Enabled)
                Task.Run(PushCurrentActivity);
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
                hasClientId = !string.IsNullOrWhiteSpace(_clientId),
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
            _currentDetails = "No Menu PS5 — PCS5 Console OS";
            _currentState = "Explorando biblioteca PlayStation 2";
            _currentLargeImage = Pcs5IconUrl;
            _currentLargeText = "PCS5 — PlayStation 2 Emulator";
            _currentSmallImage = Pcs5IconUrl;
            _currentSmallText = "Vulkan 1.3 • Console OS";
            _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        Task.Run(PushCurrentActivity);
    }

    public void SetPlayingPresence(string title, string serial, string renderer, int upscale)
    {
        string cleanTitle = string.IsNullOrWhiteSpace(title) ? "Jogo PlayStation 2" : title.Trim();
        string ren = string.IsNullOrWhiteSpace(renderer) ? "Vulkan 1.3" : renderer;
        string resLabel = upscale switch
        {
            1 => "480p",
            2 => "720p HD",
            3 => "1080p Full HD",
            4 => "1440p QHD",
            5 => "1800p",
            6 => "4K UHD",
            >= 7 => "5K Ultra",
            _ => $"{upscale}x",
        };

        string cleanSerial = (serial ?? "").Trim().ToUpperInvariant();
        string coverUrl = !string.IsNullOrEmpty(cleanSerial) && cleanSerial.Contains('-') && !cleanSerial.StartsWith("PCS5")
            ? $"https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/default/{cleanSerial}.jpg"
            : Pcs5IconUrl;

        lock (_gate)
        {
            _currentDetails = cleanTitle;
            _currentState = $"{ren} • {upscale}x ({resLabel})";
            _currentLargeImage = coverUrl;
            _currentLargeText = string.IsNullOrEmpty(cleanSerial) ? $"{cleanTitle} no PCS5" : $"{cleanTitle} ({cleanSerial})";
            _currentSmallImage = Pcs5IconUrl;
            _currentSmallText = "PCS5 Console OS";
            _startTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        Task.Run(PushCurrentActivity);
    }

    private void PushCurrentActivity()
    {
        lock (_gate)
        {
            if (!_enabled) return;
            if (string.IsNullOrWhiteSpace(_clientId))
            {
                _lastError = "Configure o Discord App ID em Configurações → Interface para exibir capa 3D e botões do PCS5.";
                return;
            }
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
                            type = 0, // Playing
                            details = _currentDetails,
                            state = _currentState,
                            timestamps = new { start = _startTimestamp },
                            assets = new
                            {
                                large_image = _currentLargeImage,
                                large_text = _currentLargeText,
                                small_image = _currentSmallImage,
                                small_text = _currentSmallText,
                            },
                            buttons = new[]
                            {
                                new { label = "Site Oficial PCS5", url = Pcs5SiteUrl },
                                new { label = "Baixar PCS5", url = Pcs5DownloadUrl },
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
                string reply = ReadHandshakeReplyLocked();
                if (reply.Contains("\"code\":4000", StringComparison.OrdinalIgnoreCase) ||
                    reply.Contains("Invalid Client ID", StringComparison.OrdinalIgnoreCase))
                {
                    _lastError = "Discord App ID inválido. Crie um App chamado PCS5 em discord.com/developers/applications.";
                    DisconnectLocked();
                    return false;
                }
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
        _lastError = "Discord desktop não está aberto.";
        return false;
    }

    private string ReadHandshakeReplyLocked()
    {
        if (_pipe == null || !_pipe.IsConnected) return "";
        try
        {
            byte[] hdr = new byte[8];
            using var cts = new CancellationTokenSource(350);
            int r = _pipe.ReadAsync(hdr, 0, 8, cts.Token).GetAwaiter().GetResult();
            if (r < 8) return "";
            int len = BitConverter.ToInt32(hdr, 4);
            if (len <= 0 || len > 16384) return "";
            byte[] body = new byte[len];
            int br = _pipe.ReadAsync(body, 0, len, cts.Token).GetAwaiter().GetResult();
            return Encoding.UTF8.GetString(body, 0, br);
        }
        catch { return ""; }
    }

    private void SendFrameLocked(int opcode, string json)
    {
        if (_pipe == null || !_pipe.IsConnected) return;
        byte[] payload = Encoding.UTF8.GetBytes(json);
        byte[] frame = new byte[8 + payload.Length];
        BitConverter.GetBytes(opcode).CopyTo(frame, 0);
        BitConverter.GetBytes(payload.Length).CopyTo(frame, 4);
        payload.CopyTo(frame, 8);
        _pipe.Write(frame, 0, frame.Length);
        _pipe.Flush();
    }

    private void DrainResponseNonBlockingLocked()
    {
        if (_pipe == null || !_pipe.IsConnected) return;
        try
        {
            byte[] buf = new byte[1024];
            using var cts = new CancellationTokenSource(80);
            _ = _pipe.ReadAsync(buf, 0, buf.Length, cts.Token).GetAwaiter().GetResult();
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
