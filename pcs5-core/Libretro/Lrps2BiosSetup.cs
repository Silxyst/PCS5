// LRPS2 (pcsx2_libretro) is GPLv3 (PCSX2-derived). This helper only manages
// BIOS file placement for the in-process libretro host; it does not copy or link
// PCSX2 source code.
namespace PCS5.Core.Libretro;

public static class Lrps2BiosSetup
{
    public static (bool ok, string resolvedBiosPath, string error) EnsureBios(string systemDir, string biosDir, string biosFile)
    {
        try
        {
            string source = ResolveSourceBios(biosDir, biosFile);
            if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
            {
                return (false, "", $"BIOS de PS2 não encontrada em '{biosDir}'. Importe um .bin válido (4MB/2MB) nas Configurações.");
            }

            var info = new FileInfo(source);
            if (!IsValidBiosSize(info.Length))
            {
                return (false, "", $"Arquivo de BIOS inválido '{info.Name}' ({info.Length} bytes). Esperado 4MB ou 2MB.");
            }

            string destDir = Path.Combine(systemDir, "pcsx2", "bios");
            Directory.CreateDirectory(destDir);

            // PCSX2/LRPS2 expects BIOS with a specific name.
            // For SCPH-0200A v2.00 (USA), use the standard name expected by the core.
            // The core scanner recognizes the content (USA v02.00)... but requires exact filename.
            string destBiosName = GetStandardBiosName(source);
            string destBios = Path.Combine(destDir, destBiosName);
            CopyIfMissingOrDifferentSize(source, destBios);

            CopySidecarIfPresent(source, destBios, ".nvm");
            CopySidecarIfPresent(source, destBios, ".mec");

            return (true, destBios, "");
        }
        catch (Exception ex)
        {
            return (false, "", $"Falha ao preparar BIOS do LRPS2: {ex.Message}");
        }
    }

    private static string ResolveSourceBios(string biosDir, string biosFile)
    {
        if (!string.IsNullOrWhiteSpace(biosFile))
        {
            string candidate = Path.Combine(biosDir ?? "", biosFile);
            if (File.Exists(candidate)) return candidate;
            // If biosFile is already an absolute path, accept it.
            if (Path.IsPathRooted(biosFile) && File.Exists(biosFile)) return biosFile;
        }

        if (string.IsNullOrWhiteSpace(biosDir) || !Directory.Exists(biosDir))
            return "";

        return Directory.GetFiles(biosDir, "*.bin", SearchOption.TopDirectoryOnly)
            .Select(p => new FileInfo(p))
            .Where(fi => IsValidBiosSize(fi.Length))
            .OrderByDescending(fi => fi.Length)
            .ThenBy(fi => fi.Name, StringComparer.OrdinalIgnoreCase)
            .Select(fi => fi.FullName)
            .FirstOrDefault() ?? "";
    }

    private static bool IsValidBiosSize(long length) => length == 4 * 1024 * 1024 || length == 2 * 1024 * 1024;

    private static void CopyIfMissingOrDifferentSize(string source, string dest)
    {
        bool needsCopy = !File.Exists(dest);
        if (!needsCopy)
        {
            var srcInfo = new FileInfo(source);
            var dstInfo = new FileInfo(dest);
            needsCopy = srcInfo.Length != dstInfo.Length;
        }

        if (needsCopy)
            File.Copy(source, dest, overwrite: true);
    }

    private static void CopySidecarIfPresent(string sourceBios, string destBios, string extension)
    {
        string sourceSidecar = Path.ChangeExtension(sourceBios, extension);
        if (!File.Exists(sourceSidecar)) return;
        string destSidecar = Path.ChangeExtension(destBios, extension);
        CopyIfMissingOrDifferentSize(sourceSidecar, destSidecar);
    }

    // PCSX2/LRPS2 expects BIOS with specific naming conventions.
    // This method determines the standard BIOS filename based on common PS2 BIOS dumps.
    // The core's internal scanner recognizes the BIOS by content (e.g., "USA v02.00"),
    // but the load phase requires the exact filename to match PCSX2's expectations.
    public static string GetStandardBiosName(string sourcePath)
    {
        string lowerSource = Path.GetFileName(sourcePath).ToLowerInvariant();

        // Map common BIOS file patterns to standard PCSX2 names
        // Format: <console>-<region>_<version>_<date>.bin (e.g., SCPH-70012_USA_200.BIN)
        
        if (lowerSource.Contains("scph-700") || lowerSource.Contains("scph700"))
        {
            return "SCPH-70012_USA_200.BIN";
        }
        if (lowerSource.Contains("scph-500") || lowerSource.Contains("scph500"))
        {
            return "SCPH-50004_EUR_200.BIN";
        }
        if (lowerSource.Contains("scph-300") || lowerSource.Contains("scph300"))
        {
            return "SCPH-39001_JPN_200.BIN";
        }
        if (lowerSource.Contains("scph-200") || lowerSource.Contains("scph200"))
        {
            return "SCPH-70012_USA_200.BIN"; // Default to USA for 0200
        }

        // If we can detect version from filename patterns like "ps2-0200a" (SCPH-0200A v2.00)
        if (lowerSource.Contains("0200") || lowerSource.Contains("-0200"))
        {
            return "SCPH-70012_USA_200.BIN"; // USA v2.00 variant
        }
        if (lowerSource.Contains("-2004") || lowerSource.Contains("200406"))
        {
            // June 2004 dumps are typically USA/EUR v2.00
            return "SCPH-70012_USA_200.BIN";
        }

        // For files containing "ps2" and version/date patterns (e.g., ps2-0200a-20040614)
        // this indicates a USA v2.00 BIOS dump from 2004
        if (lowerSource.Contains("ps2-0200") || (lowerSource.Contains("ps2") && lowerSource.Contains("2004")))
        {
            return "SCPH-70012_USA_200.BIN";
        }

        // Fallback: use the standard USA name
        return "SCPH-70012_USA_200.BIN";
    }
}

