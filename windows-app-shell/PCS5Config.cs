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
    public string? ThemeAudio { get; set; }
    public string? PreviewVideo { get; set; }
    public string? Profile { get; set; }
    public int? Upscale { get; set; }
    public string? Renderer { get; set; }
    public bool? Widescreen { get; set; }
    public bool? NoInterlacing { get; set; }
    public bool? Cheats { get; set; }
    public int? Anisotropy { get; set; }
    public string? Shader { get; set; }
}

public sealed class ActivityCardEntry
{
    public string Id { get; set; } = "";
    public string GamePath { get; set; } = "";
    public string Serial { get; set; } = "";
    public string Title { get; set; } = "";
    public int Slot { get; set; }
    public string? ThumbnailPath { get; set; }
    public long CreatedAt { get; set; }
}

public sealed class ProfileLinkEntry
{
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class ProfileConfig
{
    public string DisplayName { get; set; } = "AN0N";
    public string Handle { get; set; } = "an0n.ps2";
    public string Tag { get; set; } = "#PCS5";
    public string Pronouns { get; set; } = "PS2 Legend";
    public string ClanTag { get; set; } = "PCS5";
    public string ClanIcon { get; set; } = "💎";
    public string Bio { get; set; } = "Explorando clássicos do PlayStation 2 em 4K no PCS5.";
    public string PrivateNote { get; set; } = "";
    public string StatusMode { get; set; } = "online"; // online | playing | idle | dnd
    public string CustomStatus { get; set; } = "Jogando no PCS5 (Vulkan)";
    public string BannerImage { get; set; } = "";
    public string BannerGradient { get; set; } = "linear-gradient(135deg, #003791 0%, #0070d1 50%, #38bdf8 100%)";
    public string PrimaryColor { get; set; } = "#111626";
    public string AccentColor { get; set; } = "#58c4ff";
    public string AvatarDecoration { get; set; } = "ps5-ring"; // none | ps5-ring | sakura | gold-aura | cyber-flame | glitch | holographic | emerald-plasma | crimson-rose | frost-crystal
    public string NameStyle { get; set; } = "default"; // default | cyber | neon | gold | sakura | bold-tech | rainbow | crimson | ice
    public string Nameplate { get; set; } = "none"; // none | ps5-wave | sakura-bloom | gold-foil | cyber-grid | crimson-ember
    public string CardStyle { get; set; } = "glass"; // glass | solid | neon-border | minimal
    public string ProfileEffect { get; set; } = "ps5-dust"; // none | sakura | ps5-dust | cyber-rain | stars | embers | snow | aurora | matrix
    public string CustomBadge { get; set; } = "";
    public List<ProfileLinkEntry> SocialLinks { get; set; } = new();
    public string FavoriteGameId { get; set; } = "";
    public string FavoriteGameNote { get; set; } = "Obra-prima do PlayStation 2";
    public List<string> FavoriteGameTags { get; set; } = new() { "Clássico 10/10", "Rodando em 4K", "Nostalgia Pura" };
    public string JoinedAt { get; set; } = DateTime.Now.ToString("MMM yyyy");
}

public sealed class UserSettingsSnapshot
{
    public bool HasSnapshot { get; set; }
    public string Language { get; set; } = "pt-BR";
    public string Renderer { get; set; } = "Vulkan";
    public int Upscale { get; set; } = 3;
    public bool Widescreen { get; set; } = true;
    public bool LinearFilter { get; set; } = true;
    public bool FrameLimiter { get; set; } = true;
    public double SpeedMultiplier { get; set; } = 1.0;
    public bool Vsync { get; set; } = true;
    public int Anisotropy { get; set; } = 16;
    public bool NoInterlacing { get; set; } = false;
    public bool ShowFps { get; set; } = true;
    public bool ShowResolution { get; set; } = true;
    public int EmuVolume { get; set; } = 100;
    public bool FastBoot { get; set; } = true;
    public bool Cheats { get; set; } = false;
    public bool UiAudio { get; set; } = true;
    public bool ObsGameCaptureMode { get; set; } = false;
    public bool RewindEnabled { get; set; } = false;
    public string ControllerLayout { get; set; } = "auto";
    public bool SwapConfirmCancel { get; set; }
    public string PerformanceProfile { get; set; } = "balanced";
    public string RaUsername { get; set; } = "";
    public string RaToken { get; set; } = "";
    public string RaApiKey { get; set; } = "";
    public int RaScore { get; set; }
    public int RaSoftcoreScore { get; set; }
    public string Ps3Renderer { get; set; } = "Vulkan";
    public int Ps3ResolutionScale { get; set; } = 150;
    public string Ps3AspectRatio { get; set; } = "16:9";
    public int Ps3Anisotropy { get; set; } = 16;
    public bool Ps3Vsync { get; set; } = true;
    public string Ps3FrameLimit { get; set; } = "Auto";
    public bool Ps3WriteColorBuffers { get; set; } = false;
    public bool Ps3ReadColorBuffers { get; set; } = false;
    public bool Ps3StrictRendering { get; set; } = false;
    public string Ps3ShaderMode { get; set; } = "Async Shader Recompiler";
    public string Ps3SpuBlockSize { get; set; } = "Safe";
    public int Ps3SpuThreads { get; set; } = 0;
    public int Ps3AudioVolume { get; set; } = 100;
    public bool Ps3TimeStretching { get; set; } = true;
    public string Ps3ConsoleLanguage { get; set; } = "Portuguese (Brazil)";
    public string Ps3PadHandler { get; set; } = "XInput";
    public bool Ps3ShowFps { get; set; } = true;
    public CustomizationConfig Customization { get; set; } = new();
    public List<ActivityCardEntry> ActivityCards { get; set; } = new();
}

public sealed class UserAccountEntry
{
    public string Id { get; set; } = "default";
    public string DisplayName { get; set; } = "AN0N";
    public string AvatarImage { get; set; } = "";
    public string AvatarGradient { get; set; } = "linear-gradient(135deg, #0070d1 0%, #38bdf8 100%)";
    public string MemcardSlot1 { get; set; } = "Mcd001.ps2";
    public List<string> Favorites { get; set; } = new();
    public Dictionary<string, int> PlayTimes { get; set; } = new();
    public List<RecentGameEntry> RecentGames { get; set; } = new();
    public ProfileConfig Profile { get; set; } = new();
    public UserSettingsSnapshot Settings { get; set; } = new();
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
    public string Renderer { get; set; } = "Vulkan";
    public int Upscale { get; set; } = 3;
    public bool Widescreen { get; set; } = true;
    public bool LinearFilter { get; set; } = true;
    public bool FrameLimiter { get; set; } = true;
    public double SpeedMultiplier { get; set; } = 1.0;
    public bool Vsync { get; set; } = true;
    public int Anisotropy { get; set; } = 16;
    public bool NoInterlacing { get; set; } = false;
    public bool ShowFps { get; set; } = true;
    public bool ShowResolution { get; set; } = true;
    public int EmuVolume { get; set; } = 100;
    public bool Fullscreen { get; set; } = true;
    public bool FastBoot { get; set; } = true;
    public bool Cheats { get; set; } = false;
    public bool SharedMemoryCards { get; set; } = true;
    public string RaUsername { get; set; } = "";
    public string RaToken { get; set; } = "";
    public long RaLoginTimestamp { get; set; }
    public int RaScore { get; set; }
    public int RaSoftcoreScore { get; set; }
    public string RaApiKey { get; set; } = "";
    public bool DiscordRpcEnabled { get; set; } = true;
    public string DiscordClientId { get; set; } = "";
    public bool ObsGameCaptureMode { get; set; } = false;
    public bool MinimizeToTrayOnClose { get; set; } = false;
    public bool TrophyPopupsEnabled { get; set; } = true;
    public bool ClipRecorderEnabled { get; set; } = true;
    public bool RewindEnabled { get; set; } = false;
    public string CloudSyncDir { get; set; } = "";
    public bool CloudAutoSync { get; set; } = false;
    public string ActiveUserId { get; set; } = "default";
    public bool ShowUserSelectOnBoot { get; set; } = true;
    public List<UserAccountEntry> Users { get; set; } = new();
    public bool UiAudio { get; set; } = true;
    public bool ShowShowcaseWhenEmpty { get; set; } = true;
    public string ControllerLayout { get; set; } = "auto";
    public bool SwapConfirmCancel { get; set; }
    public string PerformanceProfile { get; set; } = "balanced";
    public List<string> Favorites { get; set; } = new();
    public Dictionary<string, int> PlayTimes { get; set; } = new();
    public List<RecentGameEntry> RecentGames { get; set; } = new();
    public Dictionary<string, GameOverrideEntry> GameOverrides { get; set; } = new();
    public List<ActivityCardEntry> ActivityCards { get; set; } = new();
    public string UpdateRepo { get; set; } = "Silxyst/PCS5";
    public bool AutoUpdateCheck { get; set; } = true;
    public bool AutoUpdateDownload { get; set; } = true;
    public bool AutoUpdateInstall { get; set; } = true;
    public List<string> Ps3GamesDirs { get; set; } = new();
    public string Ps3Renderer { get; set; } = "Vulkan";
    public int Ps3ResolutionScale { get; set; } = 150;
    public string Ps3AspectRatio { get; set; } = "16:9";
    public int Ps3Anisotropy { get; set; } = 16;
    public bool Ps3Vsync { get; set; } = true;
    public string Ps3FrameLimit { get; set; } = "Auto";
    public bool Ps3WriteColorBuffers { get; set; } = false;
    public bool Ps3ReadColorBuffers { get; set; } = false;
    public bool Ps3StrictRendering { get; set; } = false;
    public string Ps3ShaderMode { get; set; } = "Async Shader Recompiler";
    public string Ps3SpuBlockSize { get; set; } = "Safe";
    public int Ps3SpuThreads { get; set; } = 0;
    public int Ps3AudioVolume { get; set; } = 100;
    public bool Ps3TimeStretching { get; set; } = true;
    public string Ps3ConsoleLanguage { get; set; } = "Portuguese (Brazil)";
    public string Ps3PadHandler { get; set; } = "XInput";
    public bool Ps3ShowFps { get; set; } = true;
    public CustomizationConfig Customization { get; set; } = new();
    public ProfileConfig Profile { get; set; } = new();
}

public sealed class BiosScanResult
{
    public string Dir { get; init; } = "";
    public bool Exists { get; init; }
    public int Count { get; init; }
    public int ValidCount { get; init; }
    public List<object> Files { get; init; } = new();
}

public sealed class MemcardListResult
{
    public string Dir { get; init; } = "";
    public bool Slot1Enable { get; init; }
    public string Slot1Filename { get; init; } = "";
    public bool Slot2Enable { get; init; }
    public string Slot2Filename { get; init; } = "";
    public List<object> Cards { get; init; } = new();
}

public sealed class CaptureListResult
{
    public string SnapsDir { get; init; } = "";
    public string VideosDir { get; init; } = "";
    public List<Dictionary<string, object>> Items { get; init; } = new();
}

public sealed partial class PCS5Storage : IDisposable
{
    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly string[] GameExts = [".iso", ".elf", ".bin", ".chd", ".cso"];
    private static readonly string[] BiosExts = [".bin", ".rom", ".rom1", ".rom2", ".erom"];
    private static readonly string[] CoverExts = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly string _repoRoot;
    private readonly string _dataDir;
    private readonly string _configPath;
    private readonly object _cfgLock = new();
    private string? _cachedConfigJson;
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
        foreach (string sub in new[] { "bios", "covers", "snaps", "sstates", "memcards", "videos", "media", "logs" })
        {
            Directory.CreateDirectory(Path.Combine(_dataDir, sub));
        }
        Directory.CreateDirectory(Path.Combine(_repoRoot, "Games"));
    }

    public PCS5ConfigData LoadConfig()
    {
        lock (_cfgLock)
        {
            if (_cachedConfigJson != null)
            {
                return JsonSerializer.Deserialize<PCS5ConfigData>(_cachedConfigJson, JsonOpts) ?? new PCS5ConfigData();
            }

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
            string lrps2MemcardsDir = Path.Combine(_dataDir, "libretro", "system", "pcsx2", "memcards");
            Directory.CreateDirectory(lrps2MemcardsDir);
            string legacyMemcardsDir = Path.Combine(_dataDir, "memcards");
            if (string.IsNullOrWhiteSpace(cfg.MemcardsDir) || !Directory.Exists(cfg.MemcardsDir) ||
                string.Equals(Path.GetFullPath(cfg.MemcardsDir), Path.GetFullPath(legacyMemcardsDir), StringComparison.OrdinalIgnoreCase))
            {
                cfg.MemcardsDir = lrps2MemcardsDir;
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(cfg.SavestatesDir) || !Directory.Exists(cfg.SavestatesDir)) { cfg.SavestatesDir = Path.Combine(_dataDir, "sstates"); dirty = true; }
            if (string.IsNullOrWhiteSpace(cfg.SnapshotsDir) || !Directory.Exists(cfg.SnapshotsDir)) { cfg.SnapshotsDir = Path.Combine(_dataDir, "snaps"); dirty = true; }
            if (string.IsNullOrWhiteSpace(cfg.VideosDir) || !Directory.Exists(cfg.VideosDir)) { cfg.VideosDir = Path.Combine(_dataDir, "videos"); dirty = true; }

            string defaultGamesDir = Path.Combine(_repoRoot, "Games");
            if (cfg.IsoDirs.Count == 0 && Directory.Exists(defaultGamesDir))
            {
                cfg.IsoDirs.Add(defaultGamesDir);
                dirty = true;
            }

            if (dirty || !File.Exists(_configPath))
            {
                SaveConfigLocked(cfg);
            }
            else
            {
                _cachedConfigJson = JsonSerializer.Serialize(cfg, JsonOpts);
            }
            return cfg;
        }
    }

    public void SaveConfig(PCS5ConfigData cfg)
    {
        lock (_cfgLock)
        {
            SaveConfigLocked(cfg);
        }
    }

    private void SaveConfigLocked(PCS5ConfigData cfg)
    {
        Directory.CreateDirectory(_dataDir);
        string serialized = JsonSerializer.Serialize(cfg, JsonOpts);
        string tmpPath = _configPath + ".tmp";
        File.WriteAllText(tmpPath, serialized, new UTF8Encoding(false));
        File.Move(tmpPath, _configPath, overwrite: true);
        _cachedConfigJson = serialized;
    }

    public void Dispose()
    {
        try { _http.Dispose(); } catch { }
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

    private string? FindGameMediaUrl(string serial, string[] exts)
    {
        if (string.IsNullOrWhiteSpace(serial) || serial is "PS2-DISC" or "PS2-ELF") return null;
        string mediaDir = Path.Combine(_dataDir, "media", serial);
        if (!Directory.Exists(mediaDir)) return null;
        foreach (string f in Directory.EnumerateFiles(mediaDir))
        {
            if (exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                return $"/api/cover?file={Uri.EscapeDataString(f)}";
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
        var excluded = cfg.ExcludedPaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.GetFullPath(p).ToLowerInvariant())
            .ToList();
        excluded.Add(Path.GetFullPath(Path.Combine(_repoRoot, "Games", "PS3")).ToLowerInvariant());
        foreach (var ps3Dir in cfg.Ps3GamesDirs)
        {
            if (!string.IsNullOrWhiteSpace(ps3Dir))
                excluded.Add(Path.GetFullPath(ps3Dir).ToLowerInvariant());
        }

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

                    string? themeAudioUrl = (!string.IsNullOrWhiteSpace(ov?.ThemeAudio) && File.Exists(ov!.ThemeAudio))
                        ? $"/api/cover?file={Uri.EscapeDataString(ov.ThemeAudio)}"
                        : FindGameMediaUrl(serial, new[] { ".mp3", ".ogg", ".wav", ".m4a", ".flac" });
                    string? previewVideoUrl = (!string.IsNullOrWhiteSpace(ov?.PreviewVideo) && File.Exists(ov!.PreviewVideo))
                        ? $"/api/cover?file={Uri.EscapeDataString(ov.PreviewVideo)}"
                        : FindGameMediaUrl(serial, new[] { ".mp4", ".webm" });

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
                        ["themeAudioUrl"] = themeAudioUrl,
                        ["previewVideoUrl"] = previewVideoUrl,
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

    private static (string regionCode, string regionLabel, string version, string date) InspectBiosMetadata(string fullPath, string fileName)
    {
        string regionCode = "";
        string version = "PS2 BIOS";
        string date = "";

        try
        {
            // Read ROMVER signature (e.g. "0160AC20020207" / "0200EC20040614" / "0100JC20000117") from the BIOS ROM
            using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            int toRead = (int)Math.Min(fs.Length, 512 * 1024); // ROMVER sits in the first ~512 KB
            byte[] buf = new byte[toRead];
            int n = fs.Read(buf, 0, toRead);
            string ascii = Encoding.ASCII.GetString(buf, 0, n);
            var m = Regex.Match(ascii, @"(\d{4})([AEJCHTX])C(\d{4})(\d{2})(\d{2})");
            if (m.Success)
            {
                string verRaw = m.Groups[1].Value;
                version = $"v{verRaw[..2]}.{verRaw[2..]}";
                date = $"{m.Groups[3].Value}-{m.Groups[4].Value}-{m.Groups[5].Value}";
                regionCode = m.Groups[2].Value switch
                {
                    "A" or "X" => "US",
                    "E" => "EU",
                    "J" => "JP",
                    "C" => "CN",
                    "H" or "T" => "HK",
                    _ => "",
                };
            }
        }
        catch { }

        if (string.IsNullOrEmpty(regionCode))
        {
            string u = fileName.ToUpperInvariant();
            if (u.Contains("USA") || u.Contains("NTSC-U") || u.Contains("39001") || u.Contains("70012") || u.Contains("77001") || u.Contains("90001") || u.Contains("0200A"))
                regionCode = "US";
            else if (u.Contains("PAL") || u.Contains("EUR") || u.Contains("30004") || u.Contains("70004") || u.Contains("75004") || u.Contains("90004") || u.Contains("0200E"))
                regionCode = "EU";
            else if (u.Contains("JAP") || u.Contains("JPN") || u.Contains("10000") || u.Contains("30000") || u.Contains("50000") || u.Contains("70000") || u.Contains("0200J"))
                regionCode = "JP";
            else if (u.Contains("CHN") || u.Contains("CHINA") || u.Contains("50009"))
                regionCode = "CN";
            else if (u.Contains("HK") || u.Contains("ASIA") || u.Contains("0200H"))
                regionCode = "HK";
            else
                regionCode = "GLOBAL";
        }

        string regionLabel = regionCode switch
        {
            "US" => "USA (NTSC-U)",
            "EU" => "Europa (PAL)",
            "JP" => "Japão (NTSC-J)",
            "CN" => "China (NTSC-C)",
            "HK" => "Ásia / HK (NTSC-J)",
            _ => "PS2 Global",
        };
        return (regionCode, regionLabel, version, date);
    }

    public BiosScanResult ScanBios(string biosDir)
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
                var (regionCode, regionLabel, version, date) = InspectBiosMetadata(full, fi.Name);
                files.Add(new
                {
                    name = fi.Name,
                    fullPath = full,
                    sizeBytes = fi.Length,
                    sizeMB = (fi.Length / (1024.0 * 1024.0)).ToString("0.00"),
                    validSize = valid,
                    version,
                    region = regionLabel,
                    regionCode,
                    date,
                });
            }
        }

        return new BiosScanResult
        {
            Dir = biosDir,
            Exists = exists,
            Count = files.Count,
            ValidCount = validCount,
            Files = files,
        };
    }

    public MemcardListResult ListMemcards(PCS5ConfigData cfg)
    {
        Directory.CreateDirectory(cfg.MemcardsDir);
        var cards = Directory.GetFiles(cfg.MemcardsDir)
            .Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ps2" or ".mcd")
            .Select(f =>
            {
                var fi = new FileInfo(f);
                double mb = Math.Round(fi.Length / (1024.0 * 1024.0), 1);
                return (object)new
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
            .ToList();

        return new MemcardListResult
        {
            Dir = cfg.MemcardsDir,
            Slot1Enable = cfg.MemcardSlot1Enable,
            Slot1Filename = cfg.MemcardSlot1,
            Slot2Enable = cfg.MemcardSlot2Enable,
            Slot2Filename = cfg.MemcardSlot2,
            Cards = cards,
        };
    }

    public CaptureListResult ListCaptures(PCS5ConfigData cfg)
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
        return new CaptureListResult { SnapsDir = cfg.SnapshotsDir, VideosDir = cfg.VideosDir, Items = items };
    }
}
