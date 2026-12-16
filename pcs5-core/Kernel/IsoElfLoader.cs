// language: C#, file: pcs5-core/Kernel/IsoElfLoader.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;
using PCS5.Core.Hardware;
using PCS5.Core.Memory;

namespace PCS5.Core.Kernel;

public sealed class ElfLoadResult
{
    public bool Ok { get; init; }
    public string Error { get; init; } = "";
    public uint EntryPoint { get; init; }
    public uint LowestAddr { get; init; }
    public uint HighestAddr { get; init; }
    public int SegmentsLoaded { get; init; }
}

public static partial class IsoElfLoader
{
    [GeneratedRegex(@"BOOT2\s*=\s*cdrom0:\\([^;\s\r\n]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Boot2Regex();

    [GeneratedRegex(@"([A-Z]{4})_(\d{3})\.(\d{2})", RegexOptions.IgnoreCase)]
    private static partial Regex SerialRegex();

    public static ElfLoadResult LoadElf(byte[] elfBytes, PS2Bus bus)
    {
        if (elfBytes.Length < 52)
            return new ElfLoadResult { Ok = false, Error = "Arquivo ELF muito pequeno." };

        if (elfBytes[0] != 0x7F || elfBytes[1] != (byte)'E' || elfBytes[2] != (byte)'L' || elfBytes[3] != (byte)'F')
            return new ElfLoadResult { Ok = false, Error = "Cabeçalho mágico ELF inválido." };

        if (elfBytes[4] != 1 || elfBytes[5] != 1)
            return new ElfLoadResult { Ok = false, Error = "Apenas ELF32 Little-Endian (MIPS PS2) é suportado." };

        ushort machine = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes.AsSpan(18, 2));
        if (machine != 8)
            return new ElfLoadResult { Ok = false, Error = $"Arquitetura ELF inesperada ({machine}), esperado MIPS (8)." };

        uint entry = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(24, 4));
        uint phoff = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(28, 4));
        ushort phentsize = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes.AsSpan(42, 2));
        ushort phnum = BinaryPrimitives.ReadUInt16LittleEndian(elfBytes.AsSpan(44, 2));

        uint lowest = uint.MaxValue;
        uint highest = 0;
        int loaded = 0;

        for (int i = 0; i < phnum; i++)
        {
            int off = (int)(phoff + i * phentsize);
            if (off + 32 > elfBytes.Length) break;

            uint pType = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(off, 4));
            if (pType != 1) continue; // PT_LOAD

            uint pOffset = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(off + 4, 4));
            uint pVaddr = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(off + 8, 4));
            uint pFilesz = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(off + 16, 4));
            uint pMemsz = BinaryPrimitives.ReadUInt32LittleEndian(elfBytes.AsSpan(off + 20, 4));

            uint phys = PS2Bus.TranslateVirtualToPhysical(pVaddr);
            if (phys >= PS2Bus.RamSize) continue;

            uint memCopy = Math.Min(pMemsz, (uint)(PS2Bus.RamSize - phys));
            Array.Clear(bus.Ram, (int)phys, (int)memCopy);

            uint fileCopy = Math.Min(pFilesz, memCopy);
            if (pOffset + fileCopy <= elfBytes.Length && fileCopy > 0)
            {
                Buffer.BlockCopy(elfBytes, (int)pOffset, bus.Ram, (int)phys, (int)fileCopy);
            }

            if (pVaddr < lowest) lowest = pVaddr;
            if (pVaddr + memCopy > highest) highest = pVaddr + memCopy;
            loaded++;
        }

        if (loaded == 0)
            return new ElfLoadResult { Ok = false, Error = "Nenhum segmento PT_LOAD carregável encontrado no ELF." };

        return new ElfLoadResult
        {
            Ok = true,
            EntryPoint = entry,
            LowestAddr = lowest,
            HighestAddr = highest,
            SegmentsLoaded = loaded,
        };
    }

    public static string? ExtractSerialFromIso(string isoPath)
    {
        try
        {
            using var cd = new CdvdDrive();
            if (!cd.Mount(isoPath)) return null;
            var (found, lba, size) = cd.SearchFile("SYSTEM.CNF");
            if (!found) return null;
            byte[] cnfBytes = cd.ReadBytesAtLba(lba, Math.Min(size, 4096));
            string text = Encoding.Latin1.GetString(cnfBytes);
            var m = SerialRegex().Match(text);
            return m.Success ? $"{m.Groups[1].Value.ToUpperInvariant()}-{m.Groups[2].Value}{m.Groups[3].Value}" : null;
        }
        catch
        {
            return null;
        }
    }

    public static (bool ok, string serial, string bootPath, byte[]? elfBytes, string error) ExtractBootElfFromDisc(CdvdDrive cd)
    {
        var (cnfFound, cnfLba, cnfSize) = cd.SearchFile("SYSTEM.CNF");
        if (!cnfFound)
            return (false, "PS2-DISC", "", null, "SYSTEM.CNF não encontrado no disco ISO9660.");

        string cnfText = Encoding.Latin1.GetString(cd.ReadBytesAtLba(cnfLba, Math.Min(cnfSize, 4096)));
        var mBoot = Boot2Regex().Match(cnfText);
        if (!mBoot.Success)
            return (false, "PS2-DISC", "", null, "Entrada BOOT2 ausente em SYSTEM.CNF.");

        string bootPath = mBoot.Groups[1].Value.Trim();
        var mSerial = SerialRegex().Match(bootPath);
        string serial = mSerial.Success
            ? $"{mSerial.Groups[1].Value.ToUpperInvariant()}-{mSerial.Groups[2].Value}{mSerial.Groups[3].Value}"
            : "PS2-DISC";

        var (elfFound, elfLba, elfSize) = cd.SearchFile(bootPath);
        if (!elfFound || elfSize == 0)
            return (false, serial, bootPath, null, $"Executável {bootPath} não encontrado dentro do disco.");

        byte[] elf = cd.ReadBytesAtLba(elfLba, Math.Min(elfSize, 64 * 1024 * 1024));
        return (true, serial, bootPath, elf, "");
    }

    public static (bool ok, string serial, string bootPath, byte[]? elfBytes, string error) ExtractBootElfFromIso(string isoPath)
    {
        try
        {
            using var cd = new CdvdDrive();
            if (!cd.Mount(isoPath))
                return (false, "", "", null, "Falha ao montar imagem ISO.");

            return ExtractBootElfFromDisc(cd);
        }
        catch (Exception ex)
        {
            return (false, "", "", null, $"Erro ao extrair ELF do ISO: {ex.Message}");
        }
    }
}
