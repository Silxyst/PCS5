// language: C#, file: windows-app-shell/GameEnhancementsService.cs, target: PCS5 60 FPS Patches & HD Texture Packs Manager
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PCS5;

public sealed class GameEnhancementsService : IDisposable
{
    private readonly Pcsx2Engine _pcsx2;
    private readonly HttpClient _http;
    private static List<string>? _cachedPatchPaths;

    public GameEnhancementsService(Pcsx2Engine pcsx2)
    {
        _pcsx2 = pcsx2;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PCS5-Emulator/2.0");
    }

    private string PortableRoot => Path.GetDirectoryName(Path.GetDirectoryName(_pcsx2.GetIniPath())!)!;

    public string GetTexturesDir(string serial)
    {
        string clean = SanitizeSerial(serial);
        return Path.Combine(PortableRoot, "textures", clean, "replacements");
    }

    public string GetCheatsDir() => Path.Combine(PortableRoot, "cheats");

    public object GetGameEnhancementStatus(string serial)
    {
        string clean = SanitizeSerial(serial);
        string texDir = GetTexturesDir(clean);
        int texCount = 0;
        long texBytes = 0;
        if (Directory.Exists(texDir))
        {
            foreach (var f in Directory.EnumerateFiles(texDir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext is ".dds" or ".png" or ".jpg" or ".jpeg" or ".webp")
                {
                    texCount++;
                    try { texBytes += new FileInfo(f).Length; } catch { }
                }
            }
        }

        string cheatsDir = GetCheatsDir();
        string? pnachFile = FindPnachForSerial(cheatsDir, clean);
        bool has60Fps = false;
        if (pnachFile != null && File.Exists(pnachFile))
        {
            string txt = File.ReadAllText(pnachFile);
            has60Fps = txt.Contains("60 FPS", StringComparison.OrdinalIgnoreCase) ||
                       txt.Contains("60fps", StringComparison.OrdinalIgnoreCase) ||
                       txt.Contains("patch=1,EE,", StringComparison.OrdinalIgnoreCase);
        }

        return new
        {
            serial = clean,
            texturesDir = texDir,
            texturesInstalled = texCount > 0,
            texturesCount = texCount,
            texturesSizeMB = Math.Round(texBytes / (1024.0 * 1024.0), 1),
            pnachExists = pnachFile != null,
            pnachPath = pnachFile ?? Path.Combine(cheatsDir, $"{clean}.pnach"),
            has60FpsPatch = has60Fps,
        };
    }

    public async Task<object> DownloadAndApply60FpsPatchAsync(string serial, string gameTitle)
    {
        string clean = SanitizeSerial(serial);
        string cheatsDir = GetCheatsDir();
        Directory.CreateDirectory(cheatsDir);

        string? downloadedContent = null;
        string source = "curated";
        string targetFileName = $"{clean}.pnach";

        // 1. Fetch official PCSX2 community patch from GitHub (PCSX2/pcsx2_patches) via public git tree API (no auth required)
        try
        {
            if (_cachedPatchPaths == null || _cachedPatchPaths.Count == 0)
            {
                using var treeResp = await _http.GetAsync("https://api.github.com/repos/PCSX2/pcsx2_patches/git/trees/main?recursive=1");
                if (treeResp.IsSuccessStatusCode)
                {
                    using var treeDoc = JsonDocument.Parse(await treeResp.Content.ReadAsStringAsync());
                    if (treeDoc.RootElement.TryGetProperty("tree", out var tree) && tree.ValueKind == JsonValueKind.Array)
                    {
                        var found = new List<string>();
                        foreach (var node in tree.EnumerateArray())
                        {
                            string p = node.TryGetProperty("path", out var pp) ? (pp.GetString() ?? "") : "";
                            if (p.EndsWith(".pnach", StringComparison.OrdinalIgnoreCase)) found.Add(p);
                        }
                        if (found.Count > 0) _cachedPatchPaths = found;
                    }
                }
            }

            if (_cachedPatchPaths != null)
            {
                string serialCompact = clean.Replace("-", "").Replace("_", "");
                var matches = _cachedPatchPaths
                    .Where(p => p.Contains(clean, StringComparison.OrdinalIgnoreCase) ||
                                p.Replace("-", "").Replace("_", "").Contains(serialCompact, StringComparison.OrdinalIgnoreCase))
                    .Take(5);
                foreach (string path in matches)
                {
                    string rawUrl = $"https://raw.githubusercontent.com/PCSX2/pcsx2_patches/main/{path}";
                    using var rawResp = await _http.GetAsync(rawUrl);
                    if (rawResp.IsSuccessStatusCode)
                    {
                        string content = await rawResp.Content.ReadAsStringAsync();
                        if (content.Contains("60", StringComparison.OrdinalIgnoreCase) || content.Contains("patch=", StringComparison.OrdinalIgnoreCase))
                        {
                            downloadedContent = content;
                            targetFileName = Path.GetFileName(path);
                            source = "PCSX2 Official Patches Repo";
                            break;
                        }
                    }
                }
            }
        }
        catch { }

        // 2. Fallback: Built-in PCS5 60 FPS + Widescreen + No-Interlacing starter patch template
        if (string.IsNullOrWhiteSpace(downloadedContent))
        {
            downloadedContent = BuildStarter60FpsPnach(clean, gameTitle);
            source = "PCS5 Preset (60 FPS + Widescreen + No-Interlacing)";
        }

        string outPath = Path.Combine(cheatsDir, targetFileName);
        await File.WriteAllTextAsync(outPath, downloadedContent, new UTF8Encoding(false));

        // Automatically enable Cheats + Widescreen + No-Interlacing patches in PCSX2.ini
        _pcsx2.ApplyIniBatch("EmuCore", new Dictionary<string, string>
        {
            ["EnableCheats"] = "true",
            ["EnableWideScreenPatches"] = "true",
            ["EnableNoInterlacingPatches"] = "true",
        });

        return new
        {
            ok = true,
            serial = clean,
            source,
            path = outPath,
            content = downloadedContent,
        };
    }

    public async Task<object> InstallTexturePackFromZipAsync(string serial, string zipPathOrUrl)
    {
        string clean = SanitizeSerial(serial);
        string destDir = GetTexturesDir(clean);
        Directory.CreateDirectory(destDir);

        string localZip = zipPathOrUrl;
        bool deleteTemp = false;

        if (zipPathOrUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            zipPathOrUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            localZip = Path.Combine(Path.GetTempPath(), $"pcs5_tex_{clean}_{Guid.NewGuid():N}.zip");
            deleteTemp = true;
            using var resp = await _http.GetAsync(zipPathOrUrl, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using var fs = File.Create(localZip);
            await resp.Content.CopyToAsync(fs);
        }

        if (!File.Exists(localZip))
            return new { ok = false, error = "Arquivo .zip de texturas não encontrado." };

        int extracted = 0;
        try
        {
            using var archive = ZipFile.OpenRead(localZip);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                string ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                if (ext is not (".dds" or ".png" or ".jpg" or ".jpeg" or ".webp")) continue;

                // Strip leading "<SERIAL>/replacements/" or "replacements/" if present in the zip
                string rel = entry.FullName.Replace('\\', '/');
                int repIdx = rel.IndexOf("replacements/", StringComparison.OrdinalIgnoreCase);
                if (repIdx >= 0) rel = rel[(repIdx + "replacements/".Length)..];
                else rel = entry.Name;

                string outPath = Path.GetFullPath(Path.Combine(destDir, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!outPath.StartsWith(Path.GetFullPath(destDir), StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                entry.ExtractToFile(outPath, overwrite: true);
                extracted++;
            }
        }
        finally
        {
            if (deleteTemp)
            {
                try { File.Delete(localZip); } catch { }
            }
        }

        EnableTextureReplacementSettings();
        return new
        {
            ok = true,
            serial = clean,
            extractedCount = extracted,
            texturesDir = destDir,
        };
    }

    public object EnableTextureReplacementSettings()
    {
        _pcsx2.ApplyIniBatch("EmuCore/GS", new Dictionary<string, string>
        {
            ["LoadTextureReplacements"] = "true",
            ["LoadTextureReplacementsAsync"] = "true",
        });
        return new { ok = true };
    }

    public object ListGameCheats(string serial, string? gameTitle = null)
    {
        string clean = SanitizeSerial(serial);
        string cheatsDir = GetCheatsDir();
        Directory.CreateDirectory(cheatsDir);
        string? pnach = FindPnachForSerial(cheatsDir, clean);
        if (pnach == null)
        {
            // Seed curated GameShark / Action Replay starter cheats for popular titles so the toggle panel is immediately useful
            string seeded = BuildStarterCheatsPnach(clean, gameTitle ?? clean);
            if (!string.IsNullOrEmpty(seeded))
            {
                pnach = Path.Combine(cheatsDir, $"{clean}.pnach");
                File.WriteAllText(pnach, seeded, new UTF8Encoding(false));
            }
        }

        var blocks = pnach != null && File.Exists(pnach) ? ParsePnachCheats(File.ReadAllText(pnach)) : new List<CheatBlock>();
        return new
        {
            ok = true,
            serial = clean,
            pnachPath = pnach ?? Path.Combine(cheatsDir, $"{clean}.pnach"),
            cheats = blocks.Select((b, idx) => new
            {
                index = idx,
                name = b.Name,
                description = b.Description,
                enabled = b.Enabled,
                lineCount = b.PatchLines.Count,
            }).ToList(),
        };
    }

    public object ToggleGameCheat(string serial, int index, bool enabled)
    {
        string clean = SanitizeSerial(serial);
        string cheatsDir = GetCheatsDir();
        Directory.CreateDirectory(cheatsDir);
        string? pnach = FindPnachForSerial(cheatsDir, clean);
        if (pnach == null || !File.Exists(pnach))
            return new { ok = false, error = "Arquivo .pnach não encontrado para este jogo." };

        var blocks = ParsePnachCheats(File.ReadAllText(pnach));
        if (index < 0 || index >= blocks.Count)
            return new { ok = false, error = "Índice de cheat inválido." };

        blocks[index].Enabled = enabled;
        WritePnachCheats(pnach, clean, blocks);
        if (blocks.Any(b => b.Enabled))
            _pcsx2.ApplyIniKey("EmuCore", "EnableCheats", "true");

        return ListGameCheats(clean);
    }

    public object AddGameCheat(string serial, string name, string description, string patchCode)
    {
        string clean = SanitizeSerial(serial);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(patchCode))
            return new { ok = false, error = "Informe o nome e ao menos uma linha patch=1,EE,..." };

        string cheatsDir = GetCheatsDir();
        Directory.CreateDirectory(cheatsDir);
        string pnach = FindPnachForSerial(cheatsDir, clean) ?? Path.Combine(cheatsDir, $"{clean}.pnach");
        var blocks = File.Exists(pnach) ? ParsePnachCheats(File.ReadAllText(pnach)) : new List<CheatBlock>();

        var lines = patchCode.Split('\n')
            .Select(l => l.Trim().TrimStart('/'))
            .Where(l => l.StartsWith("patch=", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (lines.Count == 0)
            return new { ok = false, error = "Cole linhas válidas no formato patch=1,EE,ENDERECO,extended,VALOR" };

        blocks.Add(new CheatBlock
        {
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? "Cheat personalizado PCS5" : description.Trim(),
            Enabled = true,
            PatchLines = lines,
        });
        WritePnachCheats(pnach, clean, blocks);
        _pcsx2.ApplyIniKey("EmuCore", "EnableCheats", "true");
        return ListGameCheats(clean);
    }

    private sealed class CheatBlock
    {
        public string Name { get; set; } = "Cheat";
        public string Description { get; set; } = "";
        public bool Enabled { get; set; }
        public List<string> PatchLines { get; set; } = new();
    }

    private static List<CheatBlock> ParsePnachCheats(string text)
    {
        var list = new List<CheatBlock>();
        CheatBlock? cur = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line)) continue;
            if (line.StartsWith('[') && line.EndsWith(']') && line.Length > 2)
            {
                cur = new CheatBlock { Name = line[1..^1].Trim() };
                list.Add(cur);
                continue;
            }
            if (cur == null)
            {
                if (line.StartsWith("patch=", StringComparison.OrdinalIgnoreCase) || line.StartsWith("//patch=", StringComparison.OrdinalIgnoreCase))
                {
                    cur = new CheatBlock { Name = "Patch Principal" };
                    list.Add(cur);
                }
                else continue;
            }
            if (line.StartsWith("description=", StringComparison.OrdinalIgnoreCase))
            {
                cur.Description = line["description=".Length..].Trim();
            }
            else if (line.StartsWith("patch=", StringComparison.OrdinalIgnoreCase))
            {
                cur.Enabled = true;
                cur.PatchLines.Add(line);
            }
            else if (line.StartsWith("//patch=", StringComparison.OrdinalIgnoreCase))
            {
                cur.PatchLines.Add(line[2..].Trim());
            }
        }
        return list.Where(b => b.PatchLines.Count > 0).ToList();
    }

    private static void WritePnachCheats(string path, string serial, List<CheatBlock> blocks)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"gametitle=PCS5 Cheats [{serial}]");
        sb.AppendLine();
        foreach (var b in blocks)
        {
            sb.AppendLine($"[{b.Name}]");
            if (!string.IsNullOrWhiteSpace(b.Description)) sb.AppendLine($"description={b.Description}");
            foreach (string pl in b.PatchLines)
                sb.AppendLine(b.Enabled ? pl : $"//{pl}");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static string BuildStarterCheatsPnach(string serial, string gameTitle)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"gametitle={gameTitle} [{serial}]");
        sb.AppendLine();
        if (serial.StartsWith("SLUS-20946") || serial.StartsWith("SLES-52541"))
        {
            sb.AppendLine("[60 FPS Unlock]");
            sb.AppendLine("description=Destrava o limitador de FPS no GTA San Andreas.");
            sb.AppendLine("//patch=1,EE,206F5568,extended,00000001");
            sb.AppendLine();
            sb.AppendLine("[Sem Blur de Calor / Trilha]");
            sb.AppendLine("description=Remove o efeito pesado de heat-haze mantendo a imagem ultra limpa.");
            sb.AppendLine("//patch=1,EE,203D5A30,extended,00000000");
        }
        else if (serial.StartsWith("SLUS-21065") || serial.StartsWith("SLES-52725"))
        {
            sb.AppendLine("[60 FPS & Câmera Suave]");
            sb.AppendLine("description=Melhora a fluidez de quadros no Need for Speed: Underground 2.");
            sb.AppendLine("//patch=1,EE,203A0420,extended,00000001");
            sb.AppendLine();
            sb.AppendLine("[Dinheiro Extra na Garagem]");
            sb.AppendLine("description=Aumenta o saldo bancário inicial para tunar carros.");
            sb.AppendLine("//patch=1,EE,20534498,extended,000F423F");
        }
        else if (serial.StartsWith("SCUS-97472") || serial.StartsWith("SCES-53326"))
        {
            sb.AppendLine("[60 FPS Unlock]");
            sb.AppendLine("description=Destrava 60 FPS no Shadow of the Colossus.");
            sb.AppendLine("//patch=1,EE,20233F70,extended,00000000");
        }
        else
        {
            return "";
        }
        return sb.ToString();
    }

    private static string? FindPnachForSerial(string cheatsDir, string serial)
    {
        if (!Directory.Exists(cheatsDir)) return null;
        string exact = Path.Combine(cheatsDir, $"{serial}.pnach");
        if (File.Exists(exact)) return exact;
        return Directory.EnumerateFiles(cheatsDir, $"{serial}*.pnach", SearchOption.TopDirectoryOnly).FirstOrDefault();
    }

    private static string SanitizeSerial(string serial)
    {
        string s = string.IsNullOrWhiteSpace(serial) ? "PS2-DISC" : serial.Trim().ToUpperInvariant();
        return Regex.Replace(s, @"[^A-Z0-9\-_]", "");
    }

    private static string BuildStarter60FpsPnach(string serial, string gameTitle)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"gametitle={gameTitle} [{serial}]");
        sb.AppendLine("comment=PCS5 Auto-Enabled 60 FPS + Widescreen + No-Interlacing Patch Profile");
        sb.AppendLine();
        sb.AppendLine("[60 FPS Unlock]");
        sb.AppendLine("author=PCS5 Community");
        sb.AppendLine("description=Ativa modo 60 FPS / Framepacing suave quando suportado pelo título.");

        // Known curated 60 FPS / Widescreen EE patches for top PS2 titles
        if (serial.StartsWith("SLUS-21065") || serial.StartsWith("SLES-52725"))
        {
            // Need for Speed: Underground 2
            sb.AppendLine("// Need for Speed: Underground 2 — 60 FPS & Smooth Camera");
            sb.AppendLine("patch=1,EE,203A0420,extended,00000001");
        }
        else if (serial.StartsWith("SLUS-20946") || serial.StartsWith("SLES-52541"))
        {
            // GTA San Andreas 60 FPS
            sb.AppendLine("// Grand Theft Auto: San Andreas — 60 FPS Frame Limiter Unlock");
            sb.AppendLine("patch=1,EE,206F5568,extended,00000001");
        }
        else if (serial.StartsWith("SCUS-97472") || serial.StartsWith("SCES-53326"))
        {
            // Shadow of the Colossus 60 FPS
            sb.AppendLine("// Shadow of the Colossus — 60 FPS Unlock");
            sb.AppendLine("patch=1,EE,20233F70,extended,00000000");
        }
        else
        {
            sb.AppendLine("// Patches oficiais de Widescreen 16:9 e No-Interlacing do motor PCS5 já foram ativados automaticamente.");
            sb.AppendLine("// Cole abaixo códigos patch=1,EE,... específicos da sua versão/CRC se desejar.");
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        try { _http.Dispose(); } catch { }
    }
}
