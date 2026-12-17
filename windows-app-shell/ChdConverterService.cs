// language: C#, file: windows-app-shell/ChdConverterService.cs, target: PCS5 Built-in ISO -> CHD Compressor (40-60% Disk Space Savings)
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace PCS5;

public sealed class ChdConverterService : IDisposable
{
    private readonly string _toolsDir;
    private readonly HttpClient _http;
    private volatile bool _running;
    private volatile int _progress;
    private string _currentFile = "";
    private string _message = "Pronto para converter .ISO em .CHD (economiza 40%–60% de espaço).";
    private string _lastOutputPath = "";

    public ChdConverterService(string repoRoot)
    {
        _toolsDir = Path.Combine(repoRoot, "runtime", "tools");
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PCS5-ChdConverter/1.0");
    }

    public object GetStatus() => new
    {
        running = _running,
        progress = _progress,
        currentFile = _currentFile,
        message = _message,
        lastOutputPath = _lastOutputPath,
        chdmanInstalled = File.Exists(Path.Combine(_toolsDir, "chdman.exe")),
    };

    public async Task<object> ConvertIsoToChdAsync(string isoPath, bool deleteOriginalIso = false)
    {
        if (_running) return new { ok = false, error = "Já existe uma conversão .ISO → .CHD em andamento." };
        if (string.IsNullOrWhiteSpace(isoPath) || !File.Exists(isoPath))
            return new { ok = false, error = "Arquivo .ISO não encontrado." };
        if (!isoPath.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
            return new { ok = false, error = "Apenas arquivos .ISO podem ser compactados para .CHD." };

        string chdPath = Path.ChangeExtension(isoPath, ".chd");
        _running = true;
        _progress = 1;
        _currentFile = Path.GetFileName(isoPath);
        _lastOutputPath = "";
        _message = "Verificando chdman.exe...";

        try
        {
            string chdman = await EnsureChdmanAsync();
            if (string.IsNullOrEmpty(chdman) || !File.Exists(chdman))
                return new { ok = false, error = "Não foi possível obter o chdman.exe automaticamente. Coloque chdman.exe em runtime\\tools\\." };

            _message = $"Compactando {_currentFile} para .CHD...";
            long origBytes = new FileInfo(isoPath).Length;

            var psi = new ProcessStartInfo
            {
                FileName = chdman,
                Arguments = $"createdvd -i \"{isoPath}\" -o \"{chdPath}\" --force",
                WorkingDirectory = Path.GetDirectoryName(isoPath)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Falha ao iniciar chdman.exe");
            var pctRegex = new Regex(@"(\d+(?:\.\d+)?)%", RegexOptions.Compiled);

            async Task DrainAsync(StreamReader reader)
            {
                char[] buf = new char[256];
                int n;
                while ((n = await reader.ReadAsync(buf, 0, buf.Length)) > 0)
                {
                    string chunk = new string(buf, 0, n);
                    var m = pctRegex.Match(chunk);
                    if (m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out double pct))
                    {
                        _progress = Math.Clamp((int)Math.Round(pct), 1, 99);
                        _message = $"Compactando {_currentFile}: {_progress}%";
                    }
                }
            }

            await Task.WhenAll(DrainAsync(proc.StandardOutput), DrainAsync(proc.StandardError), proc.WaitForExitAsync());

            if (proc.ExitCode != 0 || !File.Exists(chdPath) || new FileInfo(chdPath).Length < 1024 * 1024)
            {
                if (File.Exists(chdPath)) try { File.Delete(chdPath); } catch { }
                _message = "Falha na compactação .CHD.";
                return new { ok = false, error = $"chdman retornou código {proc.ExitCode}." };
            }

            long chdBytes = new FileInfo(chdPath).Length;
            double savedMb = Math.Round((origBytes - chdBytes) / (1024.0 * 1024.0), 1);
            double savedPct = origBytes > 0 ? Math.Round((1.0 - (chdBytes / (double)origBytes)) * 100.0, 1) : 0;

            if (deleteOriginalIso && File.Exists(isoPath))
            {
                try { File.Delete(isoPath); } catch { }
            }

            _progress = 100;
            _lastOutputPath = chdPath;
            _message = $"Concluído! Economizou {savedMb} MB ({savedPct}%).";
            return new
            {
                ok = true,
                outputPath = chdPath,
                originalMB = Math.Round(origBytes / (1024.0 * 1024.0), 1),
                chdMB = Math.Round(chdBytes / (1024.0 * 1024.0), 1),
                savedMB = savedMb,
                savedPercent = savedPct,
                deletedOriginal = deleteOriginalIso,
            };
        }
        catch (Exception ex)
        {
            _message = $"Erro: {ex.Message}";
            return new { ok = false, error = ex.Message };
        }
        finally
        {
            _running = false;
        }
    }

    private async Task<string> EnsureChdmanAsync()
    {
        Directory.CreateDirectory(_toolsDir);
        string localExe = Path.Combine(_toolsDir, "chdman.exe");
        if (File.Exists(localExe)) return localExe;

        // Try downloading portable chdman.exe from community release mirror
        string[] urls =
        {
            "https://github.com/CharlesThobe/chdman/releases/latest/download/chdman.exe",
            "https://wiki.recalbox.com/tutorials/utilities/rom-conversion/chdman/chdman.zip",
        };

        foreach (string url in urls)
        {
            try
            {
                _message = "Baixando utilitário chdman.exe (primeira vez)...";
                using var resp = await _http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) continue;
                byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
                if (bytes.Length < 50_000) continue;

                if (url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    using var ms = new MemoryStream(bytes);
                    using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
                    var entry = zip.Entries.FirstOrDefault(e => e.Name.Equals("chdman.exe", StringComparison.OrdinalIgnoreCase));
                    if (entry != null)
                    {
                        entry.ExtractToFile(localExe, overwrite: true);
                        return localExe;
                    }
                }
                else
                {
                    await File.WriteAllBytesAsync(localExe, bytes);
                    return localExe;
                }
            }
            catch { }
        }
        return "";
    }

    public void Dispose()
    {
        try { _http.Dispose(); } catch { }
    }
}
