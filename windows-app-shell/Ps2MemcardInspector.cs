// language: C#, file: windows-app-shell/Ps2MemcardInspector.cs, target: Real PS2 Memory Card (.ps2/.mcd) Binary Filesystem Browser
using System.Buffers.Binary;
using System.Text;

namespace PCS5;

public static class Ps2MemcardInspector
{
    private const int PageLen = 512;
    private const int SpareLen = 16;

    public static object InspectMemoryCard(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return new { ok = false, error = "Cartão de Memória não encontrado." };

        try
        {
            byte[] data = File.ReadAllBytes(filePath);
            if (data.Length < 1024)
                return new { ok = false, error = "Arquivo de Memory Card muito pequeno ou vazio." };

            string magic = Encoding.ASCII.GetString(data, 0, Math.Min(28, data.Length));
            bool validMagic = magic.StartsWith("Sony PS2 Memory Card Format", StringComparison.Ordinal);
            if (!validMagic)
                return new { ok = false, error = "Cabeçalho PS2 Memory Card não reconhecido (cartão não formatado)." };

            int pageLen = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x28, 2));
            int pagesPerCluster = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x2A, 2));
            int pagesPerBlock = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(0x2C, 2));
            uint clustersPerCard = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x30, 4));
            uint allocOffset = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x34, 4));
            uint allocEnd = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x38, 4));
            uint rootDirCluster = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0x3C, 4));

            if (pageLen <= 0) pageLen = PageLen;
            if (pagesPerCluster <= 0) pagesPerCluster = 2;

            // Detect whether card includes 16-byte ECC spare area per page (standard 8,650,752 bytes)
            bool hasEcc = data.Length >= (long)clustersPerCard * pagesPerCluster * (pageLen + SpareLen);
            int rawPageStride = hasEcc ? pageLen + SpareLen : pageLen;
            int clusterDataBytes = pageLen * pagesPerCluster;

            byte[] ReadCluster(uint logicalCluster)
            {
                uint physCluster = allocOffset + logicalCluster;
                byte[] outBuf = new byte[clusterDataBytes];
                for (int p = 0; p < pagesPerCluster; p++)
                {
                    long pageOffset = ((long)physCluster * pagesPerCluster + p) * rawPageStride;
                    if (pageOffset < 0 || pageOffset + pageLen > data.Length) break;
                    Buffer.BlockCopy(data, (int)pageOffset, outBuf, p * pageLen, pageLen);
                }
                return outBuf;
            }

            // Read root directory entries (512 bytes each: 2 entries per 1024-byte cluster)
            var saves = new List<object>();
            // Scan first 32 clusters starting at rootDirCluster for valid directory entries (standard PS2 root dir)
            uint rootLen = 2;
            byte[] firstCluster = ReadCluster(rootDirCluster);
            if (firstCluster.Length >= 8)
            {
                uint declaredLen = BinaryPrimitives.ReadUInt32LittleEndian(firstCluster.AsSpan(4, 4));
                if (declaredLen > 0 && declaredLen < 128) rootLen = declaredLen;
            }

            int totalEntriesToScan = (int)Math.Min(rootLen, 64);
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int idx = 0; idx < totalEntriesToScan; idx++)
            {
                uint clusOffset = (uint)(idx / 2);
                int entryInClus = idx % 2;
                byte[] clus = ReadCluster(rootDirCluster + clusOffset);
                int off = entryInClus * 512;
                if (off + 96 > clus.Length) continue;

                ushort mode = BinaryPrimitives.ReadUInt16LittleEndian(clus.AsSpan(off, 2));
                bool exists = (mode & 0x8000) != 0;
                bool isDir = (mode & 0x0020) != 0;
                if (!exists || !isDir) continue;

                uint lengthEntries = BinaryPrimitives.ReadUInt32LittleEndian(clus.AsSpan(off + 4, 4));
                int nameEnd = off + 64;
                while (nameEnd < off + 96 && clus[nameEnd] != 0) nameEnd++;
                string name = Encoding.ASCII.GetString(clus, off + 64, nameEnd - (off + 64)).Trim();
                if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || !seenNames.Add(name)) continue;

                // Extract modification timestamp (bytes off+24..off+31: sec, min, hr, day, mon, yearLE)
                string modified = "";
                try
                {
                    int sec = clus[off + 25];
                    int min = clus[off + 26];
                    int hr = clus[off + 27];
                    int day = clus[off + 28];
                    int mon = clus[off + 29];
                    int yr = BinaryPrimitives.ReadUInt16LittleEndian(clus.AsSpan(off + 30, 2));
                    if (yr >= 1999 && yr <= 2100 && mon is >= 1 and <= 12 && day is >= 1 and <= 31)
                        modified = $"{day:00}/{mon:00}/{yr} {hr:00}:{min:00}";
                }
                catch { }

                string serial = ExtractSerialFromSaveName(name);
                saves.Add(new
                {
                    name,
                    serial,
                    filesCount = Math.Max(0, (int)lengthEntries - 2),
                    estimatedKB = Math.Max(16, (int)lengthEntries * 32),
                    modified,
                });
            }

            return new
            {
                ok = true,
                fileName = Path.GetFileName(filePath),
                sizeMB = Math.Round(data.Length / (1024.0 * 1024.0), 2),
                hasEcc,
                totalClusters = clustersPerCard,
                freeClustersApprox = Math.Max(0, (int)allocEnd - saves.Count * 64),
                saveCount = saves.Count,
                saves,
            };
        }
        catch (Exception ex)
        {
            return new { ok = false, error = $"Erro ao inspecionar Memory Card: {ex.Message}" };
        }
    }

    private static string ExtractSerialFromSaveName(string name)
    {
        var m = System.Text.RegularExpressions.Regex.Match(name, @"([A-Z]{4})[-_]?(\d{5})");
        return m.Success ? $"{m.Groups[1].Value}-{m.Groups[2].Value}" : "PS2-SAVE";
    }
}
