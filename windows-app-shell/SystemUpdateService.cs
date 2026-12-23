// language: C#, file: windows-app-shell/SystemUpdateService.cs, target: PCS5 Console-Grade Automatic System Software Updater (GitHub Releases + Unattended Apply)
using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace PCS5;

public sealed class SystemUpdateService : IDisposable
{
    public const string CurrentVersion = "1.5.0";

    private readonly HttpClient _apiHttp;
    private readonly HttpClient _dlHttp;
    private readonly string _cacheDir;
    private readonly object _gate = new();

    private CancellationTokenSource? _dlCts;
    private string _state = "idle"; // idle | checking | up_to_date | available | downloading | verifying | ready | installing | error
    private int _progress;
    private double _downloadedMB;
    private double _totalMB;
    private double _speedMBps;
    private int _etaSeconds;
    private string _statusMessage = $"Sistema atualizado (PCS5 v{CurrentVersion}).";
    private string _errorMessage = "";

    private string _latestVersion = CurrentVersion;
    private string _releaseTitle = "";
    private string _releaseNotes = "";
    private string _publishedAt = "";
    private string _downloadUrl = "";
    private long _expectedSize;
    private string _expectedSha256 = "";
    private bool _isDirectExe;
    private string _readyInstallerPath = "";
    private bool _autoApplyWhenReady;
    private string? _justUpdatedVersion;
    private Action? _pendingExitAction;
    private string _pendingRepoRoot = "";

    public SystemUpdateService(string? justUpdatedVersion = null)
    {
        _justUpdatedVersion = string.IsNullOrWhiteSpace(justUpdatedVersion)
            ? null
            : justUpdatedVersion.Trim().TrimStart('v', 'V');

        _apiHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _apiHttp.DefaultRequestHeaders.UserAgent.ParseAdd($"PCS5-SystemUpdater/{CurrentVersion}");
        _apiHttp.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        _dlHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        _dlHttp.DefaultRequestHeaders.UserAgent.ParseAdd($"PCS5-SystemUpdater/{CurrentVersion}");

        _cacheDir = Path.Combine(Path.GetTempPath(), "PCS5-Updates");
        try { Directory.CreateDirectory(_cacheDir); } catch { }
        CleanupObsoleteCachedInstallers();
    }

    public void DismissJustUpdated()
    {
        lock (_gate) _justUpdatedVersion = null;
    }

    public object GetDownloadStatus()
    {
        lock (_gate)
        {
            return new
            {
                ok = true,
                state = _state,
                currentVersion = CurrentVersion,
                latestVersion = _latestVersion,
                updateAvailable = IsNewerVersion(_latestVersion, CurrentVersion),
                downloading = _state is "downloading" or "verifying",
                ready = _state == "ready" && !string.IsNullOrEmpty(_readyInstallerPath) && File.Exists(_readyInstallerPath),
                progress = _progress,
                downloadedMB = Math.Round(_downloadedMB, 1),
                totalMB = Math.Round(_totalMB, 1),
                speedMBps = Math.Round(_speedMBps, 1),
                etaSeconds = _etaSeconds,
                releaseTitle = _releaseTitle,
                releaseNotes = _releaseNotes,
                publishedAt = _publishedAt,
                downloadUrl = _downloadUrl,
                isDirectExe = _isDirectExe,
                readyInstallerPath = _readyInstallerPath,
                justUpdatedVersion = _justUpdatedVersion,
                message = _statusMessage,
                error = _errorMessage,
            };
        }
    }

    public async Task<object> CheckForUpdateAsync(string? repoSlug, bool autoDownload = false)
    {
        string repo = string.IsNullOrWhiteSpace(repoSlug) ? "Silxyst/PCS5" : repoSlug.Trim();
        lock (_gate)
        {
            if (_state is "downloading" or "verifying" or "installing")
                return GetDownloadStatus();
            _state = "checking";
            _errorMessage = "";
            _statusMessage = "Verificando atualizações do Software do Sistema PCS5...";
        }

        try
        {
            string url = $"https://api.github.com/repos/{repo}/releases/latest";
            using var resp = await _apiHttp.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
            {
                lock (_gate)
                {
                    _state = "up_to_date";
                    _latestVersion = CurrentVersion;
                    _statusMessage = $"Sistema atualizado (PCS5 v{CurrentVersion}).";
                }
                return GetDownloadStatus();
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string tag = (root.TryGetProperty("tag_name", out var tp) ? tp.GetString() : CurrentVersion) ?? CurrentVersion;
            string cleanLatest = tag.Trim().TrimStart('v', 'V');
            string title = root.TryGetProperty("name", out var np0) ? (np0.GetString() ?? "") : "";
            string notes = root.TryGetProperty("body", out var bp) ? (bp.GetString() ?? "") : "";
            string published = root.TryGetProperty("published_at", out var pubP) ? (pubP.GetString() ?? "") : "";
            string htmlUrl = root.TryGetProperty("html_url", out var hp) ? (hp.GetString() ?? "") : "";

            string setupUrl = "";
            long assetSize = 0;
            string assetSha256 = "";

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    string name = a.TryGetProperty("name", out var np) ? (np.GetString() ?? "") : "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = a.TryGetProperty("browser_download_url", out var dp) ? (dp.GetString() ?? "") : "";
                        assetSize = a.TryGetProperty("size", out var sp) && sp.ValueKind == JsonValueKind.Number ? sp.GetInt64() : 0;
                        if (a.TryGetProperty("digest", out var digP) && digP.ValueKind == JsonValueKind.String)
                        {
                            string rawDig = digP.GetString() ?? "";
                            if (rawDig.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                                assetSha256 = rawDig.Substring(7).Trim().ToLowerInvariant();
                        }
                        break;
                    }
                }
            }

            bool newer = IsNewerVersion(cleanLatest, CurrentVersion);
            string cachedPath = GetCachedInstallerPath(cleanLatest);
            bool alreadyCached = newer && !string.IsNullOrEmpty(setupUrl) && IsCachedFileValid(cachedPath, assetSize, assetSha256);

            lock (_gate)
            {
                _latestVersion = cleanLatest;
                _releaseTitle = string.IsNullOrWhiteSpace(title) ? $"PCS5 v{cleanLatest}" : title;
                _releaseNotes = string.IsNullOrWhiteSpace(notes) ? "Melhorias de desempenho Vulkan 1.3 e experiência PS5 Console OS." : notes;
                _publishedAt = published;
                _downloadUrl = !string.IsNullOrEmpty(setupUrl) ? setupUrl : htmlUrl;
                _expectedSize = assetSize;
                _expectedSha256 = assetSha256;
                _isDirectExe = !string.IsNullOrEmpty(setupUrl);
                _totalMB = assetSize > 0 ? assetSize / (1024.0 * 1024.0) : 0;

                if (!newer)
                {
                    _state = "up_to_date";
                    _progress = 0;
                    _readyInstallerPath = "";
                    _statusMessage = $"Sistema atualizado (PCS5 v{CurrentVersion}).";
                }
                else if (alreadyCached)
                {
                    _state = "ready";
                    _progress = 100;
                    _downloadedMB = _totalMB;
                    _readyInstallerPath = cachedPath;
                    _statusMessage = $"PCS5 v{cleanLatest} baixado e pronto para instalar!";
                }
                else
                {
                    _state = "available";
                    _progress = 0;
                    _readyInstallerPath = "";
                    _statusMessage = $"Nova versão disponível: PCS5 v{cleanLatest}";
                }
            }

            if (newer && autoDownload && !alreadyCached && !string.IsNullOrEmpty(setupUrl))
            {
                StartBackgroundDownload(setupUrl, autoApply: false, repoRoot: "", exitAction: null);
            }

            return GetDownloadStatus();
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _state = "error";
                _errorMessage = ex.Message;
                _statusMessage = $"Não foi possível verificar atualizações: {ex.Message}";
            }
            return GetDownloadStatus();
        }
    }

    public object StartBackgroundDownload(string? downloadUrl, bool autoApply, string repoRoot, Action? exitAction)
    {
        string url;
        string targetVer;
        long expectedSize;
        string expectedSha;

        lock (_gate)
        {
            url = !string.IsNullOrWhiteSpace(downloadUrl) ? downloadUrl.Trim() : _downloadUrl;
            targetVer = _latestVersion;
            expectedSize = _expectedSize;
            expectedSha = _expectedSha256;

            if (autoApply)
            {
                _autoApplyWhenReady = true;
                if (!string.IsNullOrWhiteSpace(repoRoot)) _pendingRepoRoot = repoRoot;
                if (exitAction != null) _pendingExitAction = exitAction;
            }

            if (string.IsNullOrWhiteSpace(url) ||
                (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                 !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            {
                return new { ok = false, error = "URL de atualização inválida. Clique em Verificar Atualização primeiro." };
            }

            if (!url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
                return new { ok = true, openedBrowser = true, message = "Página da atualização aberta no navegador." };
            }

            // Already verified in cache?
            if (_state == "ready" && !string.IsNullOrEmpty(_readyInstallerPath) && File.Exists(_readyInstallerPath))
            {
                if (autoApply)
                {
                    var applyRes = ApplyUpdateAndRestartInternal(repoRoot, exitAction);
                    return applyRes;
                }
                return GetDownloadStatus();
            }

            if (_state is "downloading" or "verifying")
                return GetDownloadStatus();

            _dlCts?.Cancel();
            _dlCts?.Dispose();
            _dlCts = new CancellationTokenSource();
            _state = "downloading";
            _progress = 0;
            _downloadedMB = 0;
            _speedMBps = 0;
            _etaSeconds = 0;
            _errorMessage = "";
            _statusMessage = $"Baixando PCS5 v{targetVer} em segundo plano...";
        }

        var token = _dlCts.Token;
        _ = Task.Run(() => DownloadWorkerAsync(url, targetVer, expectedSize, expectedSha, token), token);
        return GetDownloadStatus();
    }

    private async Task DownloadWorkerAsync(string url, string targetVer, long expectedSize, string expectedSha256, CancellationToken ct)
    {
        Directory.CreateDirectory(_cacheDir);
        string finalPath = GetCachedInstallerPath(targetVer);
        string partPath = finalPath + ".part";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var resp = await _dlHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? expectedSize;
            await using (var src = await resp.Content.ReadAsStreamAsync(ct))
            await using (var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true))
            {
                byte[] buf = new byte[131072];
                long readTotal = 0;
                var sw = Stopwatch.StartNew();
                long lastSampleMs = 0;
                long lastSampleBytes = 0;

                int n;
                while ((n = await src.ReadAsync(buf.AsMemory(0, buf.Length), ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    readTotal += n;

                    long nowMs = sw.ElapsedMilliseconds;
                    if (nowMs - lastSampleMs >= 180 || (totalBytes > 0 && readTotal >= totalBytes))
                    {
                        double dtSec = Math.Max(0.05, (nowMs - lastSampleMs) / 1000.0);
                        double instSpeed = (readTotal - lastSampleBytes) / (1024.0 * 1024.0) / dtSec;
                        double avgSpeed = sw.Elapsed.TotalSeconds > 0.4
                            ? readTotal / (1024.0 * 1024.0) / sw.Elapsed.TotalSeconds
                            : instSpeed;
                        double speed = instSpeed * 0.45 + avgSpeed * 0.55;

                        int pct = totalBytes > 0 ? Math.Clamp((int)(readTotal * 100L / totalBytes), 0, 99) : 0;
                        double dlMb = readTotal / (1024.0 * 1024.0);
                        double totMb = totalBytes > 0 ? totalBytes / (1024.0 * 1024.0) : dlMb;
                        int eta = (totalBytes > 0 && speed > 0.05)
                            ? Math.Max(1, (int)Math.Round((totMb - dlMb) / speed))
                            : 0;

                        lock (_gate)
                        {
                            _progress = pct;
                            _downloadedMB = dlMb;
                            _totalMB = totMb;
                            _speedMBps = speed;
                            _etaSeconds = eta;
                            _statusMessage = $"Baixando PCS5 v{targetVer} • {pct}% ({dlMb:0.0} / {totMb:0.0} MB • {speed:0.1} MB/s)";
                        }
                        lastSampleMs = nowMs;
                        lastSampleBytes = readTotal;
                    }
                }
            }

            // Integrity verification (exact byte size + optional SHA256 digest from GitHub Releases API)
            lock (_gate)
            {
                _state = "verifying";
                _progress = 99;
                _statusMessage = $"Verificando integridade do pacote PCS5 v{targetVer}...";
            }

            var fi = new FileInfo(partPath);
            if (!fi.Exists || fi.Length < 1024 * 1024)
                throw new InvalidOperationException("Arquivo baixado está incompleto ou corrompido.");
            if (expectedSize > 0 && fi.Length != expectedSize)
                throw new InvalidOperationException($"Tamanho divergente ({fi.Length} vs {expectedSize} bytes).");
            if (!string.IsNullOrEmpty(expectedSha256))
            {
                string actualSha = await ComputeSha256Async(partPath, ct);
                if (!string.Equals(actualSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Assinatura SHA-256 não confere. Download descartado por segurança.");
            }

            if (File.Exists(finalPath)) File.Delete(finalPath);
            File.Move(partPath, finalPath);

            bool shouldAutoApply;
            string pendingRoot;
            Action? pendingExit;
            lock (_gate)
            {
                _state = "ready";
                _progress = 100;
                _downloadedMB = fi.Length / (1024.0 * 1024.0);
                _totalMB = _downloadedMB;
                _speedMBps = 0;
                _etaSeconds = 0;
                _readyInstallerPath = finalPath;
                _statusMessage = $"PCS5 v{targetVer} verificado e pronto para instalar!";
                shouldAutoApply = _autoApplyWhenReady;
                pendingRoot = _pendingRepoRoot;
                pendingExit = _pendingExitAction;
            }

            if (shouldAutoApply)
            {
                ApplyUpdateAndRestartInternal(pendingRoot, pendingExit);
            }
        }
        catch (OperationCanceledException)
        {
            TryDeleteQuiet(partPath);
            lock (_gate)
            {
                _state = "available";
                _progress = 0;
                _speedMBps = 0;
                _etaSeconds = 0;
                _autoApplyWhenReady = false;
                _statusMessage = $"Download cancelado. PCS5 v{targetVer} continua disponível.";
            }
        }
        catch (Exception ex)
        {
            TryDeleteQuiet(partPath);
            lock (_gate)
            {
                _state = "error";
                _speedMBps = 0;
                _etaSeconds = 0;
                _autoApplyWhenReady = false;
                _errorMessage = ex.Message;
                _statusMessage = $"Falha ao baixar atualização: {ex.Message}";
            }
        }
    }

    public object CancelDownload()
    {
        lock (_gate)
        {
            _autoApplyWhenReady = false;
            try { _dlCts?.Cancel(); } catch { }
        }
        return GetDownloadStatus();
    }

    public object ApplyUpdateAndRestart(string repoRoot, Action? requestAppExit)
    {
        lock (_gate)
        {
            return ApplyUpdateAndRestartInternal(repoRoot, requestAppExit);
        }
    }

    private object ApplyUpdateAndRestartInternal(string repoRoot, Action? requestAppExit)
    {
        if (string.IsNullOrEmpty(_readyInstallerPath) || !File.Exists(_readyInstallerPath))
            return new { ok = false, error = "Pacote de atualização ainda não foi baixado." };

        string targetDir = ResolveTargetInstallDirectory(repoRoot);
        string ver = _latestVersion;
        int myPid = Environment.ProcessId;

        _state = "installing";
        _statusMessage = $"Reiniciando para instalar PCS5 v{ver}...";

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _readyInstallerPath,
                Arguments = $"--auto-update --dir \"{targetDir}\" --wait-pid {myPid} --version \"{ver}\"",
                UseShellExecute = true,
            };
            Process.Start(psi);

            // Exit current PCS5 instance cleanly right after sending HTTP response
            if (requestAppExit != null)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(350);
                    try { requestAppExit(); } catch { }
                });
            }

            return new
            {
                ok = true,
                restarting = true,
                targetDir,
                version = ver,
                message = $"Reiniciando console para aplicar PCS5 v{ver} automaticamente...",
            };
        }
        catch (Exception ex)
        {
            _state = "error";
            _errorMessage = ex.Message;
            _statusMessage = $"Erro ao iniciar instalador automático: {ex.Message}";
            return new { ok = false, error = ex.Message };
        }
    }

    private static string ResolveTargetInstallDirectory(string repoRoot)
    {
        // Installed / portable layout has web-ps5-ui\public right next to PCS5.exe
        string baseDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
        if (File.Exists(Path.Combine(baseDir, "web-ps5-ui", "public", "index.html")))
            return baseDir;

        // If running inside a source git repo (PCS5-App\PCS5.exe), install to standard user location
        // instead of overwriting source control files
        if (!string.IsNullOrWhiteSpace(repoRoot) && Directory.Exists(Path.Combine(repoRoot, "windows-app-shell")))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PCS5");
        }

        return baseDir;
    }

    private string GetCachedInstallerPath(string version)
    {
        string safe = new string((version ?? "latest").Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '-').ToArray());
        if (string.IsNullOrWhiteSpace(safe)) safe = "latest";
        return Path.Combine(_cacheDir, $"PCS5-Setup-v{safe}.exe");
    }

    private static bool IsCachedFileValid(string path, long expectedSize, string expectedSha256)
    {
        try
        {
            if (!File.Exists(path)) return false;
            var fi = new FileInfo(path);
            if (fi.Length < 1024 * 1024) return false;
            if (expectedSize > 0 && fi.Length != expectedSize) return false;
            if (!string.IsNullOrEmpty(expectedSha256))
            {
                using var fs = File.OpenRead(path);
                string hash = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
                if (!string.Equals(hash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }
        catch { return false; }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken ct)
    {
        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 131072, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(fs, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private void CleanupObsoleteCachedInstallers()
    {
        try
        {
            if (!Directory.Exists(_cacheDir)) return;
            foreach (var file in Directory.GetFiles(_cacheDir, "PCS5-Setup-v*.exe*"))
            {
                string name = Path.GetFileName(file);
                if (name.EndsWith(".part", StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteQuiet(file);
                    continue;
                }
                string stem = Path.GetFileNameWithoutExtension(name);
                if (stem.StartsWith("PCS5-Setup-v", StringComparison.OrdinalIgnoreCase))
                {
                    string ver = stem.Substring("PCS5-Setup-v".Length);
                    if (!IsNewerVersion(ver, CurrentVersion))
                        TryDeleteQuiet(file);
                }
            }
        }
        catch { }
    }

    private static void TryDeleteQuiet(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static bool IsNewerVersion(string candidate, string current)
    {
        if (Version.TryParse(candidate, out var vCand) && Version.TryParse(current, out var vCur))
            return vCand > vCur;
        return !string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        try { _dlCts?.Cancel(); _dlCts?.Dispose(); } catch { }
        try { _apiHttp.Dispose(); } catch { }
        try { _dlHttp.Dispose(); } catch { }
    }
}
