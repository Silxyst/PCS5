// language: C#, file: pcs5-core/Hardware/CdvdDrive.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Buffers.Binary;
using System.Text;

namespace PCS5.Core.Hardware;

public sealed class CdvdDrive : IDisposable
{
    private FileStream? _stream;
    private int _sectorSize = 2048;
    private int _dataOffset = 0;

    private sealed class OpenFileEntry
    {
        public uint Lba;
        public uint Size;
        public uint Pos;
    }

    private readonly Dictionary<int, OpenFileEntry> _handles = new();
    private int _nextFd = 3;

    public bool IsMounted => _stream != null;
    public string MountedPath { get; private set; } = "";
    public long SectorsRead { get; private set; }

    /// <summary>
    /// CDVD mode register (tracks current drive mode)
    /// </summary>
    private uint _mode = 0;

    /// <summary>
    /// Reset CDVD drive (unmount)
    /// </summary>
    public void Reset() => Unmount();

    /// <summary>
    /// Get current CDVD mode
    /// </summary>
    public uint GetMode() => _mode;

    /// <summary>
    /// CDVD register map (IOP -> EE)
    /// Based on PCSX2 implementation
    /// </summary>
    private readonly uint[] _registers = new uint[32];

    /// <summary>
    /// Read from CDVD register (IOP -> EE communication)
    /// </summary>
    public uint ReadRegister(int offset)
    {
        int regIndex = offset / 4;
        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            return _registers[regIndex];
        }
        return 0;
    }

    /// <summary>
    /// Write to CDVD register
    /// </summary>
    public void WriteRegister(int offset, uint value)
    {
        int regIndex = offset / 4;
        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            _registers[regIndex] = value;
        }
    }

    public bool Mount(string discPath)
    {
        Unmount();
        if (!File.Exists(discPath)) return false;

        try
        {
            var fs = new FileStream(discPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] probe = new byte[2048];

            // Standard ISO (2048 bytes/sector)
            if (fs.Length >= 17 * 2048)
            {
                fs.Position = 16 * 2048;
                if (fs.Read(probe, 0, 6) == 6 && probe[0] == 1 && Encoding.ASCII.GetString(probe, 1, 5) == "CD001")
                {
                    _stream = fs;
                    _sectorSize = 2048;
                    _dataOffset = 0;
                    MountedPath = discPath;
                    return true;
                }
            }

            // Raw Mode 2 CD BIN (2352 bytes/sector, data at +24)
            if (fs.Length >= 17 * 2352)
            {
                fs.Position = 16 * 2352 + 24;
                if (fs.Read(probe, 0, 6) == 6 && probe[0] == 1 && Encoding.ASCII.GetString(probe, 1, 5) == "CD001")
                {
                    _stream = fs;
                    _sectorSize = 2352;
                    _dataOffset = 24;
                    MountedPath = discPath;
                    return true;
                }
            }

            // Fallback Mode 1 BIN (2352 bytes/sector, data at +16)
            if (fs.Length >= 17 * 2352)
            {
                fs.Position = 16 * 2352 + 16;
                if (fs.Read(probe, 0, 6) == 6 && probe[0] == 1 && Encoding.ASCII.GetString(probe, 1, 5) == "CD001")
                {
                    _stream = fs;
                    _sectorSize = 2352;
                    _dataOffset = 16;
                    MountedPath = discPath;
                    return true;
                }
            }

            fs.Dispose();
            return false;
        }
        catch
        {
            return false;
        }
    }

    public void Unmount()
    {
        _handles.Clear();
        _nextFd = 3;
        _stream?.Dispose();
        _stream = null;
        MountedPath = "";
        SectorsRead = 0;
    }

    public byte[] ReadSector(uint lba)
    {
        byte[] buf = new byte[2048];
        if (_stream == null) return buf;
        long pos = (long)lba * _sectorSize + _dataOffset;
        if (pos < 0 || pos >= _stream.Length) return buf;
        lock (_stream)
        {
            _stream.Position = pos;
            int total = 0;
            while (total < 2048)
            {
                int r = _stream.Read(buf, total, 2048 - total);
                if (r <= 0) break;
                total += r;
            }
        }
        SectorsRead++;
        return buf;
    }

    public byte[] ReadBytesAtLba(uint lba, uint byteCount)
    {
        byte[] outBuf = new byte[byteCount];
        uint copied = 0;
        uint curLba = lba;
        while (copied < byteCount)
        {
            byte[] sec = ReadSector(curLba++);
            int toCopy = (int)Math.Min(2048, byteCount - copied);
            Buffer.BlockCopy(sec, 0, outBuf, (int)copied, toCopy);
            copied += (uint)toCopy;
        }
        return outBuf;
    }

    public (bool found, uint lba, uint size) SearchFile(string rawPath)
    {
        if (_stream == null || string.IsNullOrWhiteSpace(rawPath)) return (false, 0, 0);

        string clean = rawPath.Replace("cdrom0:", "", StringComparison.OrdinalIgnoreCase)
                              .Replace("cdrom:", "", StringComparison.OrdinalIgnoreCase)
                              .TrimStart('\\', '/');
        int semi = clean.IndexOf(';');
        if (semi >= 0) clean = clean[..semi];

        byte[] pvd = ReadSector(16);
        if (pvd[0] != 1 || Encoding.ASCII.GetString(pvd, 1, 5) != "CD001") return (false, 0, 0);

        uint dirLba = BinaryPrimitives.ReadUInt32LittleEndian(pvd.AsSpan(156 + 2, 4));
        uint dirSize = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(pvd.AsSpan(156 + 10, 4)), 512 * 1024);

        string[] parts = clean.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
        for (int p = 0; p < parts.Length; p++)
        {
            string target = parts[p].ToUpperInvariant();
            bool isLast = p == parts.Length - 1;
            byte[] dir = ReadBytesAtLba(dirLba, dirSize);
            int pos = 0;
            bool found = false;

            while (pos < dir.Length)
            {
                byte recLen = dir[pos];
                if (recLen == 0)
                {
                    pos = ((pos >> 11) + 1) << 11;
                    continue;
                }
                byte nameLen = dir[pos + 32];
                if (nameLen > 0 && pos + 33 + nameLen <= dir.Length)
                {
                    string name = Encoding.ASCII.GetString(dir, pos + 33, nameLen).ToUpperInvariant();
                    int s = name.IndexOf(';');
                    if (s >= 0) name = name[..s];

                    if (name == target)
                    {
                        uint lba = BinaryPrimitives.ReadUInt32LittleEndian(dir.AsSpan(pos + 2, 4));
                        uint size = BinaryPrimitives.ReadUInt32LittleEndian(dir.AsSpan(pos + 10, 4));
                        if (isLast) return (true, lba, size);
                        dirLba = lba;
                        dirSize = Math.Min(size, 512 * 1024);
                        found = true;
                        break;
                    }
                }
                pos += recLen;
            }
            if (!found) return (false, 0, 0);
        }
        return (false, 0, 0);
    }

    public int OpenFile(string path)
    {
        var (found, lba, size) = SearchFile(path);
        if (!found) return -1;
        int fd = _nextFd++;
        _handles[fd] = new OpenFileEntry { Lba = lba, Size = size, Pos = 0 };
        return fd;
    }

    public byte[] ReadFile(int fd, int size)
    {
        if (!_handles.TryGetValue(fd, out var e) || size <= 0) return Array.Empty<byte>();
        uint remain = e.Pos < e.Size ? e.Size - e.Pos : 0;
        uint toRead = (uint)Math.Min(size, remain);
        if (toRead == 0) return Array.Empty<byte>();

        byte[] result = new byte[toRead];
        uint copied = 0;
        while (copied < toRead)
        {
            uint sectorIdx = e.Lba + (e.Pos / 2048);
            int sectorOff = (int)(e.Pos % 2048);
            byte[] sec = ReadSector(sectorIdx);
            int chunk = (int)Math.Min(2048 - sectorOff, toRead - copied);
            Buffer.BlockCopy(sec, sectorOff, result, (int)copied, chunk);
            e.Pos += (uint)chunk;
            copied += (uint)chunk;
        }
        return result;
    }

    public int SeekFile(int fd, int offset, int whence)
    {
        if (!_handles.TryGetValue(fd, out var e)) return -1;
        long next = whence switch
        {
            0 => offset,
            1 => (long)e.Pos + offset,
            2 => (long)e.Size + offset,
            _ => e.Pos,
        };
        e.Pos = (uint)Math.Clamp(next, 0, e.Size);
        return (int)e.Pos;
    }

    public void CloseFile(int fd) => _handles.Remove(fd);

    public void Dispose() => Unmount();
}
