// language: C#, file: windows-app-shell/PCS5Config.cs, target: PCS5 Native Emulator Host
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using PCS5.Core.Kernel;

namespace PCS5;

public sealed class CustomizationConfig
{
    public string Preset { get; set; } = "ps5-classic";
    public string AccentColor { get; set; } = "#58c4ff";
    public string FocusRingColor { get; set; } = "#ffffff";
    public string BgMode { get; set; } = "dynamic";
    public string CustomWallpaper { get; set; } = "";
    public string AvatarImage { get; set; } = "";
    public string AvatarGradient { get; set; } = "linear-gradient(135deg, #0070d1 0%, #38bdf8 100%)";
    public int TileScale { get; set; } = 100;
    public int GlassBlur { get; set; } = 26;
    public int VignetteOpacity { get; set; } = 92;
    public bool ShowWaves { get; set; } = true;
    public bool ShowDust { get; set; } = true;
    public bool ShowTrophyWidget { get; set; } = true;
    public bool ShowFooterHints { get; set; } = true;
    public bool ShowBootSplash { get; set; } = true;
    public int AmbientVolume { get; set; } = 100;
    public int SfxVolume { get; set; } = 100;
}

public sealed class RecentGameEntry
{
    public string Path { get; set; } = "";
    public string Title { get; set; } = "";
    public string Serial { get; set; } = "";
    public string? CoverUrl { get; set; }
    public long LastPlayedAt { get; set; }
}

public sealed class GameOverrideEntry
{
    public string? Title { get; set; }
    public string? CustomCover { get; set; }
    public string? Profile { get; set; }
    public int? Upscale { get; set; }
    public string? Renderer { get; set; }
    public bool? Widescreen { get; set; }
}

public sealed class PCS5ConfigData
{
    public string Username { get; set; } = "AN0N";
    public List<string> IsoDirs { get; set; } = new();
    public List<string> ExcludedPaths { get; set; } = new();
    public string CoversDir { get; set; } = "";
    public string BiosDir { get; set; } = "";
    public string BiosFile { get; set; } = "";
    public string MemcardsDir { get; set; } = "";
    public string SavestatesDir { get; set; } = "";
    public string SnapshotsDir { get; set; } = "";
    public string VideosDir { get; set; } = "";
    public string MemcardSlot1 { get; set; } = "Mcd001.ps2";
    public string MemcardSlot2 { get; set; } = "Mcd002.ps2";
    public bool MemcardSlot1Enable { get; set; } = true;
    public bool MemcardSlot2Enable { get; set; } = true;
    public bool SetupWizardDone { get; set; } = true;
    public string Language { get; set; } = "pt-BR";
    public string Renderer { get; set; } = "Software";
    public int Upscale { get; set; } = 2;
    public bool Widescreen { get; set; } = true;
    public bool LinearFilter { get; set; } = true;
    public bool FrameLimiter { get; set; } = true;
    public double SpeedMultiplier { get; set; } = 1.0;
    public bool Vsync { get; set; } = true;
    public bool ShowFps { get; set; } = true;
    public bool ShowResolution { get; set; } = true;
    public int EmuVolume { get; set; } = 100;
    public bool Fullscreen { get; set; } = true;
    public bool FastBoot { get; set; } = true;
    public bool UiAudio { get; set; } = true;
    public bool ShowShowcaseWhenEmpty { get; set; } = true;
    public string ControllerLayout { get; set; } = "auto";
    public bool SwapConfirmCancel { get; set; }
    public string PerformanceProfile { get; set; } = "balanced";
    public List<string> Favorites { get; set; } = new();
    public Dictionary<string, int> PlayTimes { get; set; } = new();
    public List<RecentGameEntry> RecentGames { get; set; } = new();
    public Dictionary<string, GameOverrideEntry> GameOverrides { get; set; } = new();
    public CustomizationConfig Customization { get; set; } = new();
}

public sealed partial class PCS5Storage
{
    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly string[] GameExts = [".iso", ".elf", ".bin"];
    private static readonly string[] BiosExts = [".bin", ".rom", ".rom1", ".rom2", ".erom"];
    private static readonly string[] CoverExts = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly string _repoRoot;
    private readonly string _dataDir;
    private readonly string _configPath;
    private readonly ConcurrentDictionary<string, string?> _serialCache = new();
    private readonly ConcurrentDictionary<string, bool> _coverAttempted = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public string RepoRoot => _repoRoot;
    public string DataDir => _dataDir;

    public PCS5Storage(string repoRoot)
    {
        _repoRoot = repoRoot;
        _dataDir = Path.Combine(repoRoot, "data");
        _configPath = Path.Combine(_dataDir, "pcs5-config.json");
        EnsureDirectories();
    }

    public void EnsureDirectories()
    {
        foreach (string sub in new[] { "bios", "covers", "snaps", "sstates", "memcards", "videos", "logs" })
        {
            Directory.CreateDirectory(Path.Combine(_dataDir, sub));
        }
        Directory.CreateDirectory(Path.Combine(_repoRoot, "Games"));
    }

    public PCS5ConfigData LoadConfig()
    {
        PCS5ConfigData cfg;
        try
        {
            if (File.Exists(_configPath))
            {
                string json = File.ReadAllText(_configPath, Encoding.UTF8);
                cfg = JsonSerializer.Deserialize<PCS5ConfigData>(json, JsonOpts) ?? new PCS5ConfigData();
            }
            else
            {
                cfg = new PCS5ConfigData();
            }
        }
        catch
        {
            cfg = new PCS5ConfigData();
        }

        bool dirty = false;
        if (string.IsNullOrWhiteSpace(cfg.BiosDir) || !Directory.Exists(cfg.BiosDir)) { cfg.BiosDir = Path.Combine(_dataDir, "bios"); dirty = true; }
        if (string.IsNullOrWhiteSpace(cfg.CoversDir) || !Directory.Exists(cfg.CoversDir)) { cfg.CoversDir = Path.Combine(_dataDir, "covers"); dirty = true; }
        if (string.IsNullOrWhiteSpace(cfg.MemcardsDir) || !Directory.Exists(cfg.MemcardsDir)) { cfg.MemcardsDir = Path.Combine(_dataDir, "memcards"); dirty = true; }
        if (string.IsNullOrWhiteSpace(cfg.SavestatesDir) || !Directory.Exists(cfg.SavestatesDir)) { cfg.SavestatesDir = Path.Combine(_dataDir, "sstates"); dirty = true; }
        if (string.IsNullOrWhiteSpace(cfg.SnapshotsDir) || !Directory.Exists(cfg.SnapshotsDir)) { cfg.SnapshotsDir = Path.Combine(_dataDir, "snaps"); dirty = true; }
        if (string.IsNullOrWhiteSpace(cfg.VideosDir) || !Directory.Exists(cfg.VideosDir)) { cfg.VideosDir = Path.Combine(_dataDir, "videos"); dirty = true; }

        string defaultGamesDir = Path.Combine(_repoRoot, "Games");
        if (cfg.IsoDirs.Count == 0 && Directory.Exists(defaultGamesDir))
        {
            cfg.IsoDirs.Add(defaultGamesDir);
            dirty = true;
        }

        if (dirty || !File.Exists(_configPath)) SaveConfig(cfg);
        return cfg;
    }

    public void SaveConfig(PCS5ConfigData cfg)
    {
        Directory.CreateDirectory(_dataDir);
        File.WriteAllText(_configPath, JsonSerializer.Serialize(cfg, JsonOpts), new UTF8Encoding(false));
    }

    public string? FindCoverUrl(string? title, string? serial, string coversDir)
    {
        if (string.IsNullOrEmpty(coversDir) || !Directory.Exists(coversDir)) return null;
        foreach (string? b in new[] { serial, title })
        {
            if (string.IsNullOrWhiteSpace(b)) continue;
            foreach (string ext in CoverExts)
            {
                string cand = Path.Combine(coversDir, $"{b}{ext}");
                if (File.Exists(cand)) return $"/api/cover?file={Uri.EscapeDataString(cand)}";
            }
        }
        return null;
    }

    public void QueueCoverDownload(string serial, string coversDir)
    {
        if (string.IsNullOrWhiteSpace(serial) || serial is "PS2-DISC" or "PCS5-DEMO" or "PS2-ELF") return;
        if (!_coverAttempted.TryAdd(serial, true)) return;
        foreach (string ext in CoverExts)
        {
            if (File.Exists(Path.Combine(coversDir, $"{serial}{ext}"))) return;
        }
        _ = Task.Run(async () =>
        {
            try
            {
                Directory.CreateDirectory(coversDir);
                string url = $"https://raw.githubusercontent.com/xlenore/ps2-covers/main/covers/default/{serial}.jpg";
                using var resp = await _http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) return;
                byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
                await File.WriteAllBytesAsync(Path.Combine(coversDir, $"{serial}.jpg"), bytes);
            }
            catch { }
        });
    }

    [GeneratedRegex(@"\b([A-Z]{4}[-_]\d{5})\b", RegexOptions.IgnoreCase)]
    private static partial Regex FilenameSerialRegex();

    public List<object> ScanGames(PCS5ConfigData cfg)
    {
        var results = new List<Dictionary<string, object?>>();
        var favSet = new HashSet<string>(cfg.Favorites, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var excluded = cfg.ExcludedPaths.Select(p => Path.GetFullPath(p).ToLowerInvariant()).ToList();

        bool IsExcluded(string target)
        {
            string norm = Path.GetFullPath(target).ToLowerInvariant();
            return excluded.Any(ex => norm == ex || norm.StartsWith(ex + Path.DirectorySeparatorChar));
        }

        void Walk(string dir, int depth)
        {
            if (depth > 3 || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir) || IsExcluded(dir)) return;
            try
            {
                foreach (string sub in Directory.GetDirectories(dir)) Walk(sub, depth + 1);
                foreach (string fullPath in Directory.GetFiles(dir))
                {
                    if (IsExcluded(fullPath) || !seen.Add(fullPath)) continue;
                    string ext = Path.GetExtension(fullPath).ToLowerInvariant();
                    if (!GameExts.Contains(ext)) continue;

                    string baseName = Path.GetFileNameWithoutExtension(fullPath);
                    var m = FilenameSerialRegex().Match(baseName);
                    string? serial = m.Success ? m.Groups[1].Value.ToUpperInvariant().Replace('_', '-') : null;
                    if (serial == null && ext == ".iso")
                    {
                        string cacheKey = $"{fullPath}|{File.GetLastWriteTimeUtc(fullPath).Ticks}";
                        serial = _serialCache.GetOrAdd(cacheKey, _ => IsoElfLoader.ExtractSerialFromIso(fullPath));
                    }
                    serial ??= ext == ".elf" ? "PS2-ELF" : "PS2-DISC";

                    QueueCoverDownload(serial, cfg.CoversDir);

                    string cleanTitle = Regex.Replace(baseName, @"\s*\([^)]*\)|\s*\[[^\]]*\]", "").Replace('_', ' ').Trim();
                    if (string.IsNullOrEmpty(cleanTitle)) cleanTitle = baseName;

                    string region = "NTSC-U";
                    if (Regex.IsMatch(baseName, @"\(Europe\)|\(PAL\)|SLES|SCES", RegexOptions.IgnoreCase) || serial.StartsWith("SLES") || serial.StartsWith("SCES"))
                        region = "PAL";
                    else if (Regex.IsMatch(baseName, @"\(Japan\)|SLPM|SLPS|SCPS", RegexOptions.IgnoreCase) || serial.StartsWith("SLPM") || serial.StartsWith("SLPS") || serial.StartsWith("SCPS"))
                        region = "NTSC-J";

                    string gameId = Convert.ToBase64String(Encoding.UTF8.GetBytes(fullPath)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
                    cfg.GameOverrides.TryGetValue(fullPath, out var ov);
                    string finalTitle = !string.IsNullOrWhiteSpace(ov?.Title) ? ov!.Title! : cleanTitle;
                    string? coverUrl = (!string.IsNullOrWhiteSpace(ov?.CustomCover) && File.Exists(ov!.CustomCover))
                        ? $"/api/cover?file={Uri.EscapeDataString(ov.CustomCover)}"
                        : FindCoverUrl(finalTitle, serial, cfg.CoversDir) ?? FindCoverUrl(cleanTitle, serial, cfg.CoversDir);

                    int effUpscale = ov?.Upscale ?? cfg.Upscale;
                    results.Add(new Dictionary<string, object?>
                    {
                        ["id"] = gameId,
                        ["title"] = finalTitle,
                        ["path"] = fullPath,
                        ["serial"] = serial,
                        ["region"] = region,
                        ["format"] = ext[1..].ToUpperInvariant(),
                        ["genre"] = "PlayStation 2",
                        ["description"] = $"Arquivo local pronto para execução direta no núcleo PCS5 Core v1.0 ({effUpscale}x GS Rasterizer).",
                        ["coverUrl"] = coverUrl,
                        ["accent"] = "#58c4ff",
                        ["gradient"] = new[] { "#0d2238", "#1f4e5f", "#070d19" },
                        ["favorite"] = favSet.Contains(fullPath),
                        ["playTimeMinutes"] = cfg.PlayTimes.GetValueOrDefault(fullPath, 0),
                        ["override"] = ov,
                        ["trophies"] = new { earned = 0, total = 0 },
                        ["showcase"] = false,
                        ["playable"] = true,
                    });
                }
            }
            catch { }
        }

        foreach (string d in cfg.IsoDirs) Walk(d, 0);

        // Always include the playable Built-in MIPS R5900 Tech Demo first if no local games (or if showcase enabled)
        if (results.Count == 0 || cfg.ShowShowcaseWhenEmpty)
        {
            results.Insert(0, new Dictionary<string, object?>
            {
                ["id"] = "pcs5-tech-demo",
                ["title"] = "PCS5 Tech Demo (MIPS R5900)",
                ["path"] = "builtin://pcs5-tech-demo",
                ["serial"] = "PCS5-DEMO",
                ["region"] = "NTSC-U",
                ["format"] = "ELF",
                ["genre"] = "Hardware Demo PS2",
                ["description"] = "Executável PS2 MIPS R5900 real rodando no núcleo próprio do PCS5: DMAC Canal 2 -> GIFtag -> GS Gouraud + controle DualShock 2 em tempo real.",
                ["coverUrl"] = null,
                ["accent"] = "#58c4ff",
                ["gradient"] = new[] { "#0b1f44", "#0070d1", "#050914" },
                ["favorite"] = favSet.Contains("builtin://pcs5-tech-demo"),
                ["playTimeMinutes"] = cfg.PlayTimes.GetValueOrDefault("builtin://pcs5-tech-demo", 0),
                ["trophies"] = new { earned = 1, total = 1 },
                ["showcase"] = false,
                ["playable"] = true,
                ["isBuiltinDemo"] = true,
            });
        }

        return results.Cast<object>().ToList();
    }

    public object ScanBios(string biosDir)
    {
        var files = new List<object>();
        bool exists = !string.IsNullOrWhiteSpace(biosDir) && Directory.Exists(biosDir);
        int validCount = 0;

        if (exists)
        {
            foreach (string full in Directory.GetFiles(biosDir, "*.*", SearchOption.TopDirectoryOnly))
            {
                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (!BiosExts.Contains(ext)) continue;
                var fi = new FileInfo(full);
                bool valid = fi.Length == 4194304 || fi.Length == 2097152;
                if (valid) validCount++;
                files.Add(new
                {
                    name = fi.Name,
                    fullPath = full,
                    sizeBytes = fi.Length,
                    sizeMB = (fi.Length / (1024.0 * 1024.0)).ToString("0.00"),
                    validSize = valid,
                    version = "PS2 BIOS",
                    region = fi.Name.Contains("e", StringComparison.OrdinalIgnoreCase) ? "EUR/PS2" : "PS2",
                    date = "",
                });
            }
        }

        return new
        {
            dir = biosDir,
            exists,
            count = files.Count,
            validCount,
            files,
        };
    }

    public object ListMemcards(PCS5ConfigData cfg)
    {
        Directory.CreateDirectory(cfg.MemcardsDir);
        var cards = Directory.GetFiles(cfg.MemcardsDir)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ps2" or ".mcd")
            .Select(f =>
            {
                var fi = new FileInfo(f);
                double mb = Math.Round(fi.Length / (1024.0 * 1024.0), 1);
                return new
                {
                    name = fi.Name,
                    fullPath = f,
                    sizeBytes = fi.Length,
                    sizeMB = mb,
                    type = fi.Length > 0 ? $"PS2 ({mb} MB)" : "Vazio",
                    formatted = fi.Length >= 8 * 1024 * 1024 ? "Sim / Pronto" : "Verificar",
                    modifiedAt = fi.LastWriteTimeUtc.ToString("O"),
                };
            })
            .OrderBy(c => c.name)
            .ToList();

        return new
        {
            dir = cfg.MemcardsDir,
            slot1Enable = cfg.MemcardSlot1Enable,
            slot1Filename = cfg.MemcardSlot1,
            slot2Enable = cfg.MemcardSlot2Enable,
            slot2Filename = cfg.MemcardSlot2,
            cards,
        };
    }

    public object ListCaptures(PCS5ConfigData cfg)
    {
        var items = new List<Dictionary<string, object>>();
        void Scan(string dir, string kind, string[] exts)
        {
            if (!Directory.Exists(dir)) return;
            foreach (string full in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(full).ToLowerInvariant();
                if (!exts.Contains(ext)) continue;
                var fi = new FileInfo(full);
                items.Add(new Dictionary<string, object>
                {
                    ["name"] = fi.Name,
                    ["path"] = full,
                    ["kind"] = kind,
                    ["ext"] = ext[1..].ToUpperInvariant(),
                    ["sizeBytes"] = fi.Length,
                    ["modifiedAt"] = fi.LastWriteTimeUtc.ToString("O"),
                    ["ticks"] = fi.LastWriteTimeUtc.Ticks,
                    ["url"] = $"/api/cover?file={Uri.EscapeDataString(full)}",
                });
            }
        }
        Scan(cfg.SnapshotsDir, "image", CoverExts);
        Scan(cfg.VideosDir, "video", [".mp4", ".webm", ".mkv", ".avi"]);
        items.Sort((a, b) => ((long)b["ticks"]).CompareTo((long)a["ticks"]));
        return new { snapsDir = cfg.SnapshotsDir, videosDir = cfg.VideosDir, items };
    }
}
