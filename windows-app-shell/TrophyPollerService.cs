// language: C#, file: windows-app-shell/TrophyPollerService.cs, target: PCS5 Live RetroAchievements PS5 Trophy Pop-up Poller
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;

namespace PCS5;

public sealed class TrophyNotification
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string GameTitle { get; init; } = "";
    public int Points { get; init; }
    public string Tier { get; init; } = "bronze"; // bronze | silver | gold | platinum
    public string BadgeUrl { get; init; } = "";
    public long UnlockedAt { get; init; }
}

public sealed class TrophyPollerService : IDisposable
{
    private readonly PCS5Storage _storage;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly ConcurrentQueue<TrophyNotification> _pending = new();
    private readonly HashSet<string> _seenIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _seenGate = new();
    private CancellationTokenSource? _cts;
    private bool _primed;

    public TrophyPollerService(PCS5Storage storage)
    {
        _storage = storage;
    }

    public void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    public List<TrophyNotification> DrainPending()
    {
        var list = new List<TrophyNotification>();
        while (_pending.TryDequeue(out var item))
            list.Add(item);
        return list;
    }

    public TrophyNotification EnqueueTestTrophy(string? gameTitle = null, string? tier = null)
    {
        string chosenTier = string.IsNullOrWhiteSpace(tier) ? "gold" : tier.ToLowerInvariant();
        int pts = chosenTier switch { "platinum" => 100, "gold" => 50, "silver" => 25, _ => 10 };
        string title = chosenTier switch
        {
            "platinum" => "Lenda do PlayStation 2",
            "gold" => "Campeão das Ruas",
            "silver" => "Piloto Veterano",
            _ => "Primeira Vitória",
        };
        var n = new TrophyNotification
        {
            Id = $"test-{Guid.NewGuid():N}",
            Title = title,
            Description = "Troféu RetroAchievements desbloqueado ao vivo no PCS5!",
            GameTitle = string.IsNullOrWhiteSpace(gameTitle) ? "PCS5 PlayStation 2" : gameTitle,
            Points = pts,
            Tier = chosenTier,
            BadgeUrl = "",
            UnlockedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        _pending.Enqueue(n);
        return n;
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var cfg = _storage.LoadConfig();
                if (!string.IsNullOrWhiteSpace(cfg.RaUsername) && !string.IsNullOrWhiteSpace(cfg.RaApiKey))
                {
                    await PollOnceAsync(cfg.RaUsername, cfg.RaApiKey, ct);
                }
            }
            catch { }

            try { await Task.Delay(TimeSpan.FromSeconds(12), ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task PollOnceAsync(string user, string apiKey, CancellationToken ct)
    {
        string url = $"https://retroachievements.org/API/API_GetUserRecentAchievements.php?u={Uri.EscapeDataString(user)}&y={Uri.EscapeDataString(apiKey)}&m=5";
        using var resp = await _http.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode) return;

        string json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return;

        foreach (var el in doc.RootElement.EnumerateArray())
        {
            string achId = el.TryGetProperty("AchievementID", out var idP) ? idP.ToString() : "";
            string dateStr = el.TryGetProperty("Date", out var dtP) ? (dtP.GetString() ?? "") : "";
            if (string.IsNullOrEmpty(achId)) continue;
            string key = $"{achId}:{dateStr}";

            bool isNew;
            lock (_seenGate)
            {
                isNew = _seenIds.Add(key);
            }
            if (!isNew || !_primed) continue;

            int pts = el.TryGetProperty("Points", out var ptP) && ptP.ValueKind == JsonValueKind.Number ? ptP.GetInt32() : 10;
            string title = el.TryGetProperty("Title", out var tP) ? (tP.GetString() ?? "Troféu Desbloqueado") : "Troféu Desbloqueado";
            string desc = el.TryGetProperty("Description", out var dP) ? (dP.GetString() ?? "") : "";
            string game = el.TryGetProperty("GameTitle", out var gP) ? (gP.GetString() ?? "PlayStation 2") : "PlayStation 2";
            string badge = el.TryGetProperty("BadgeURL", out var bP) ? (bP.GetString() ?? "") : "";
            if (!string.IsNullOrEmpty(badge) && badge.StartsWith("/"))
                badge = "https://media.retroachievements.org" + badge;

            string tier = pts >= 50 ? "gold" : pts >= 25 ? "silver" : "bronze";
            _pending.Enqueue(new TrophyNotification
            {
                Id = key,
                Title = title,
                Description = desc,
                GameTitle = game,
                Points = pts,
                Tier = tier,
                BadgeUrl = badge,
                UnlockedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            });
        }
        _primed = true;
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
        try { _http.Dispose(); } catch { }
    }
}
