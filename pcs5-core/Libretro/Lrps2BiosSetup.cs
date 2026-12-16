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

            string destBios = Path.Combine(destDir, Path.GetFileName(source));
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
}

