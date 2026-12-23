// language: C#, file: windows-app-shell/SystemUpdateService.cs, target: PCS5 Console System Software Auto-Updater (GitHub Releases)
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace PCS5;

public sealed class SystemUpdateService : IDisposable
{
    public const string CurrentVersion = "1.4.0";
    private readonly HttpClient _http;
    private volatile bool _downloading;
    private volatile int _downloadPct;
    private string _statusMessage = "Sistema atualizado.";

    public SystemUpdateService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"PCS5-SystemUpdater/{CurrentVersion}");
    }

    public object GetDownloadStatus() => new
    {
        currentVersion = CurrentVersion,
        downloading = _downloading,
        progress = _downloadPct,
        message = _statusMessage,
    };

    public async Task<object> CheckForUpdateAsync(string? repoSlug)
    {
        string repo = string.IsNullOrWhiteSpace(repoSlug) ? "Silxyst/PCS5" : repoSlug.Trim();
        try
        {
            string url = $"https://api.github.com/repos/{repo}/releases/latest";
            using var resp = await _http.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
            {
                return new
                {
                    ok = true,
                    currentVersion = CurrentVersion,
                    latestVersion = CurrentVersion,
                    updateAvailable = false,
                    repo,
                    releaseNotes = "Você já está rodando a versão mais recente do PCS5 System Software.",
                    downloadUrl = "",
                };
            }

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            string tag = (root.TryGetProperty("tag_name", out var tp) ? tp.GetString() : CurrentVersion) ?? CurrentVersion;
            string cleanLatest = tag.TrimStart('v', 'V');
            string notes = root.TryGetProperty("body", out var bp) ? (bp.GetString() ?? "") : "";
            string htmlUrl = root.TryGetProperty("html_url", out var hp) ? (hp.GetString() ?? "") : "";
            string setupUrl = "";

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    string name = a.TryGetProperty("name", out var np) ? (np.GetString() ?? "") : "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = a.TryGetProperty("browser_download_url", out var dp) ? (dp.GetString() ?? "") : "";
                        break;
                    }
                }
            }

            bool newer = IsNewerVersion(cleanLatest, CurrentVersion);
            return new
            {
                ok = true,
                currentVersion = CurrentVersion,
                latestVersion = cleanLatest,
                updateAvailable = newer,
                repo,
                releaseNotes = string.IsNullOrWhiteSpace(notes) ? "Melhorias de desempenho Vulkan e interface PS5." : notes,
                downloadUrl = !string.IsNullOrEmpty(setupUrl) ? setupUrl : htmlUrl,
                isDirectExe = !string.IsNullOrEmpty(setupUrl),
            };
        }
        catch (Exception ex)
        {
            return new
            {
                ok = false,
                currentVersion = CurrentVersion,
                latestVersion = CurrentVersion,
                updateAvailable = false,
                error = $"Não foi possível verificar atualizações: {ex.Message}",
            };
        }
    }

    public async Task<object> DownloadAndLaunchUpdateAsync(string downloadUrl)
    {
        if (_downloading) return new { ok = false, error = "Download de atualização já em andamento." };
        if (string.IsNullOrWhiteSpace(downloadUrl) ||
            (!downloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
             !downloadUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
        {
            return new { ok = false, error = "URL de atualização inválida." };
        }

        if (!downloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            try { Process.Start(new ProcessStartInfo { FileName = downloadUrl, UseShellExecute = true }); } catch { }
            return new { ok = true, openedBrowser = true, message = "Página de atualização aberta no navegador." };
        }

        _downloading = true;
        _downloadPct = 0;
        _statusMessage = "Baixando nova versão do PCS5...";
        try
        {
            string tempExe = Path.Combine(Path.GetTempPath(), $"PCS5-Setup-Update-{DateTime.Now:yyyyMMddHHmmss}.exe");
            using var resp = await _http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(tempExe);
            byte[] buf = new byte[64 * 1024];
            long readTotal = 0;
            int n;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                readTotal += n;
                if (total > 0) _downloadPct = Math.Clamp((int)(readTotal * 100 / total), 0, 99);
            }
            _downloadPct = 100;
            _statusMessage = "Iniciando instalador da atualização...";
            Process.Start(new ProcessStartInfo { FileName = tempExe, UseShellExecute = true });
            return new { ok = true, path = tempExe, message = "Atualização baixada! O instalador foi aberto." };
        }
        catch (Exception ex)
        {
            _statusMessage = $"Erro: {ex.Message}";
            return new { ok = false, error = ex.Message };
        }
        finally
        {
            _downloading = false;
        }
    }

    private static bool IsNewerVersion(string candidate, string current)
    {
        if (Version.TryParse(candidate, out var vCand) && Version.TryParse(current, out var vCur))
            return vCand > vCur;
        return !string.Equals(candidate, current, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        try { _http.Dispose(); } catch { }
    }
}
