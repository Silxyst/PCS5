// language: C#, file: pcs5-core/Hardware/SifRpcHle.cs, target: PCS5 Clean-Room PS2 Emulator
// SIF RPC (Remote Procedure Call) HLE for IOP

namespace PCS5.Core.Hardware;

/// <summary>
/// SIF RPC HLE (High-Level Emulation) for IOP communication.
/// Handles RPC calls between EE and IOP for various subsystems:
/// - FILEIO (file operations)
/// - CDVDFSV (CD/DVD drive)
/// - PADMAN (pad manager)
/// - LOADFILE (game loading)
/// - MCMAN (memory card manager)
/// - LIBSD (libcd)
/// - SDRDRV (subsystem driver)
/// </summary>
public sealed class SifRpcHle : IDisposable
{
    // RPC function codes
    private enum RpcFunc : uint
    {
        // FILEIO
        FIO_INIT = 0x00000001,
        FIO_OPEN = 0x00000002,
        FIO_READ = 0x00000003,
        FIO_WRITE = 0x00000004,
        FIO_LSEEK = 0x00000005,
        FIO_CLOSE = 0x00000006,
        FIO_Create = 0x00000007,
        FIO_Unlink = 0x00000008,
        FIO_Rmdir = 0x00000009,
        FIO_Mkdir = 0x0000000A,
        FIO_DirOpen = 0x0000000B,
        FIO_DirRead = 0x0000000C,
        FIO_DirClose = 0x0000000D,
        FIO_GetDir = 0x0000000E,

        // CDVDFSV
        CDVD_INIT = 0x00010001,
        CDVD_TEST = 0x00010002,
        CDVD_READ = 0x00010003,
        CDVD_READ_GT = 0x00010004,
        CDVD_EJECT = 0x00010005,
        CDVD_START = 0x00010006,
        CDVD_STOP = 0x00010007,

        // PADMAN
        PAD_INIT = 0x00020001,
        PAD_STATUS = 0x00020002,
        PAD_GetInfo = 0x00020003,
        P_PAD_READ = 0x00020004,

        // LOADFILE
        LOAD_ELF = 0x00030001,
        LOAD_XML = 0x00030002,

        // MCMAN
        MC_CHECK = 0x00040001,
        MC_INIT = 0x00040002,
        MC_READ = 0x00040003,
        MC_WRITE = 0x00040004,

        // LIBSD
        LIBCdInitialize = 0x00050001,
        LIBCdControl = 0x00050002,

        // SDRDRV
        SDR_INIT = 0x00060001,
    }

    // RPC request structure
#pragma warning disable CS0649
    private sealed class RpcRequest
    {
        public uint Function;
        public uint Args0;
        public uint Args1;
        public uint Args2;
        public uint Args3;
        public uint RetAddr;
        public uint Status;
    }

    // RPC response structure
    private sealed class RpcResponse
    {
        public uint Function;
        public uint RetVal0;
        public uint RetVal1;
        public uint RetVal2;
        public uint RetVal3;
        public uint Status;
    }
#pragma warning restore CS0649

    // RPC mailbox for EE <-> IOP communication
    private readonly byte[][] _rpcMboxes = new byte[8][];
    private readonly int[] _rpcMboxLevel = new int[8];

    // RPC state per channel
    private bool[] _rpcBusy;
    private byte _rpcChannel;

    // Game/file system state
    private readonly FileSystem _fileSystem;
    private readonly CdvdEmulator _cdvd;
    private readonly PadManager _padManager;
    private readonly MemoryCardManager _memCardMgr;

    // RPC register bank
    private readonly uint[] _rpcRegisters = new uint[16];

    public SifRpcHle()
    {
        // Initialize RPC mailboxes
        for (int i = 0; i < 8; i++)
        {
            _rpcMboxes[i] = new byte[1024];
            _rpcMboxLevel[i] = 0;
        }

        // Initialize subsystems
        _fileSystem = new FileSystem();
        _cdvd = new CdvdEmulator();
        _padManager = new PadManager();
        _memCardMgr = new MemoryCardManager();

        // Initialize RPC state
        _rpcBusy = new bool[8];
        Array.Clear(_rpcBusy, 0, _rpcBusy.Length);

        // Clear RPC registers
        Array.Clear(_rpcRegisters, 0, _rpcRegisters.Length);
    }

    /// <summary>
    /// Reset RPC state
    /// </summary>
    public void Reset()
    {
        Array.Clear(_rpcMboxes, 0, _rpcMboxes.Length);
        Array.Clear(_rpcMboxLevel, 0, _rpcMboxLevel.Length);
        Array.Clear(_rpcRegisters, 0, _rpcRegisters.Length);
        Array.Clear(_rpcBusy, 0, _rpcBusy.Length);

        // Reset subsystems
        _fileSystem.Reset();
        _cdvd.Reset();
        _padManager.Reset();
        _memCardMgr.Reset();
    }

    /// <summary>
    /// Process an RPC call from EE to IOP
    /// </summary>
    /// <param name="channel">SIF channel</param>
    /// <param name="function">RPC function code</param>
    /// <param args">Argument registers (up to 4)</param>
    /// <returns>RPC response status (register 0)</returns>
    public uint Call(uint channel, uint function, uint arg0, uint arg1, uint arg2, uint arg3)
    {
        if (channel >= 8) return 0xFFFFFFFF; // Error

        _rpcBusy[channel] = true;
        _rpcChannel = (byte)channel;

        try
        {
            // Store arguments
            _rpcRegisters[1] = arg0;
            _rpcRegisters[2] = arg1;
            _rpcRegisters[3] = arg2;
            _rpcRegisters[4] = arg3;

            uint result = 0;
            switch (function)
            {
                case (uint)RpcFunc.FIO_INIT:
                    result = FioInit();
                    break;
                case (uint)RpcFunc.FIO_OPEN:
                    result = FioOpen(arg0, arg1);
                    break;
                case (uint)RpcFunc.FIO_READ:
                    result = FioRead(arg0, arg1, arg2);
                    break;
                case (uint)RpcFunc.FIO_WRITE:
                    result = FioWrite(arg0, arg1, arg2);
                    break;
                case (uint)RpcFunc.FIO_LSEEK:
                    result = FioLseek(arg0, arg1);
                    break;
                case (uint)RpcFunc.FIO_CLOSE:
                    result = FioClose(arg0);
                    break;
                case (uint)RpcFunc.FIO_Create:
                    result = FioCreate(arg0, arg1);
                    break;
                case (uint)RpcFunc.FIO_Unlink:
                    result = FioUnlink(arg0);
                    break;
                case (uint)RpcFunc.FIO_Rmdir:
                    result = FioRmdir(arg0);
                    break;
                case (uint)RpcFunc.FIO_Mkdir:
                    result = FioMkdir(arg0);
                    break;
                case (uint)RpcFunc.FIO_DirOpen:
                    result = FioDirOpen(arg0);
                    break;
                case (uint)RpcFunc.FIO_DirRead:
                    result = FioDirRead(arg0);
                    break;
                case (uint)RpcFunc.FIO_DirClose:
                    result = FioDirClose(arg0);
                    break;
                case (uint)RpcFunc.FIO_GetDir:
                    result = FioGetDir(arg0);
                    break;

                case (uint)RpcFunc.CDVD_INIT:
                    result = CdvdInit();
                    break;
                case (uint)RpcFunc.CDVD_TEST:
                    result = CdvdTest();
                    break;
                case (uint)RpcFunc.CDVD_READ:
                    result = CdvdRead(arg0, arg1);
                    break;
                case (uint)RpcFunc.CDVD_READ_GT:
                    result = CdvdReadGt(arg0, arg1);
                    break;
                case (uint)RpcFunc.CDVD_EJECT:
                    result = CdvdEject();
                    break;
                case (uint)RpcFunc.CDVD_START:
                    result = CdvdStart(arg0, arg1);
                    break;
                case (uint)RpcFunc.CDVD_STOP:
                    result = CdvdStop();
                    break;

                case (uint)RpcFunc.PAD_INIT:
                    result = PadInit(arg0);
                    break;
                case (uint)RpcFunc.PAD_STATUS:
                    result = PadStatus(arg0);
                    break;
                case (uint)RpcFunc.PAD_GetInfo:
                    result = PadGetInfo(arg0);
                    break;
                case (uint)RpcFunc.P_PAD_READ:
                    result = PadRead(arg0);
                    break;

                case (uint)RpcFunc.LOAD_ELF:
                    result = LoadElf(arg0, arg1);
                    break;
                case (uint)RpcFunc.LOAD_XML:
                    result = LoadXml(arg0);
                    break;

                case (uint)RpcFunc.MC_CHECK:
                    result = McCheck(arg0);
                    break;
                case (uint)RpcFunc.MC_INIT:
                    result = McInit();
                    break;
                case (uint)RpcFunc.MC_READ:
                    result = McRead(arg0, arg1, arg2);
                    break;
                case (uint)RpcFunc.MC_WRITE:
                    result = McWrite(arg0, arg1, arg2);
                    break;

                case (uint)RpcFunc.LIBCdInitialize:
                    result = LibCdInitialize();
                    break;
                case (uint)RpcFunc.LIBCdControl:
                    result = LibCdControl(arg0, arg1);
                    break;

                case (uint)RpcFunc.SDR_INIT:
                    result = SdrInit();
                    break;

                default:
                    // Unknown RPC - return error
                    result = 0x80010006; // RPC error
                    break;
            }

            // Store result in RPC register 0
            _rpcRegisters[0] = result;
            return result;
        }
        finally
        {
            _rpcBusy[channel] = false;
        }
    }

    #region FILEIO RPC handlers

    private uint FioInit()
    {
        // Initialize FILEIO system
        _fileSystem.Initialized = true;
        return 0;
    }

    private uint FioOpen(uint arg0, uint arg1)
    {
        // Open file
        // arg0: mode, arg1: file name address (simulated)
        string? path = ExtractPathFromArg(arg1);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2); // Error: no path

        int handle = _fileSystem.Open(path, FileMode.Open, FileAccess.Read);
        if (handle < 0) return unchecked((uint)handle);
        return (uint)handle;
    }

    private uint FioRead(uint arg0, uint arg1, uint arg2)
    {
        // Read from file
        // arg0: handle, arg1: buffer address, arg2: size
        if (!_fileSystem.IsValidHandle((int)arg0)) return unchecked((uint)-1);

        int bytesRead = _fileSystem.Read((int)arg0, (int)arg2);
        if (bytesRead < 0) return unchecked((uint)bytesRead);

        return (uint)bytesRead;
    }

    private uint FioWrite(uint arg0, uint arg1, uint arg2)
    {
        // Write to file
        // arg0: handle, arg1: buffer address, arg2: size
        if (!_fileSystem.IsValidHandle((int)arg0)) return unchecked((uint)-1);

        _fileSystem.Flush();
        return arg2;
    }

    private uint FioLseek(uint arg0, uint arg1)
    {
        // Seek in file
        // arg0: handle, arg1: position
        if (!_fileSystem.IsValidHandle((int)arg0)) return unchecked((uint)-1);

        return (uint)_fileSystem.Seek((int)arg0, (long)arg1);
    }

    private uint FioClose(uint arg0)
    {
        // Close file
        if (!_fileSystem.IsValidHandle((int)arg0)) return unchecked((uint)-1);

        _fileSystem.Close((int)arg0);
        return 0;
    }

    private uint FioCreate(uint arg0, uint arg1)
    {
        // Create file
        // arg0: mode, arg1: file name
        string? path = ExtractPathFromArg(arg1);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        try
        {
            _fileSystem.Create(path);
            return 0;
        }
        catch
        {
            return unchecked((uint)-3); // Error
        }
    }

    private uint FioUnlink(uint arg0)
    {
        // Delete file
        // arg0: file name
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        _fileSystem.Delete(path);
        return 0;
    }

    private uint FioRmdir(uint arg0)
    {
        // Remove directory
        // arg0: directory name
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        _fileSystem.DeleteDirectory(path);
        return 0;
    }

    private uint FioMkdir(uint arg0)
    {
        // Make directory
        // arg0: directory name
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        _fileSystem.CreateDirectory(path);
        return 0;
    }

    private uint FioDirOpen(uint arg0)
    {
        // Open directory
        // arg0: directory name
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        return _fileSystem.OpenDirectory(path) ? 0u : unchecked((uint)-1);
    }

    private uint FioDirRead(uint arg0)
    {
        // Read directory entry
        // arg0: directory handle
        if (!_fileSystem.IsValidDirHandle((int)arg0)) return unchecked((uint)-1);

        var entry = _fileSystem.ReadDirectoryEntry();
        if (entry == null) return 0; // No more entries

        // Copy entry to buffer (simulated)
        CopyDirEntryToBuffer(entry);
        return 1;
    }

    private uint FioDirClose(uint arg0)
    {
        // Close directory
        if (!_fileSystem.IsValidDirHandle((int)arg0)) return unchecked((uint)-1);

        _fileSystem.CloseDirectory();
        return 0;
    }

    private uint FioGetDir(uint arg0)
    {
        // Get directory information
        // arg0: directory handle
        if (!_fileSystem.IsValidDirHandle((int)arg0)) return unchecked((uint)-1);

        return 0;
    }

    private string? ExtractPathFromArg(uint arg)
    {
        // In real implementation, would read string from EE memory via args[1]
        // For HLE, return a default path based on the argument
        int length = (int)(arg & 0xFFFF);
        return length > 0 ? $"elf_{length}" : null;
    }

    private void CopyDirEntryToBuffer(DirectoryEntry entry)
    {
        // In HLE, create a simulated directory entry response
        // This would contain: filename, filesize, attribute, etc.
        // For now, just acknowledge the read
    }

    #endregion

    #region CDVDFSV RPC handlers

    private uint CdvdInit()
    {
        // Initialize CDVD subsystem
        _cdvd.Initialized = true;
        return 0;
    }

    private uint CdvdTest()
    {
        // Test if CDVD is ready
        // Returns: 1 if disc ready, 0 otherwise
        return _cdvd.DiscPresent ? 1u : 0u;
    }

    private uint CdvdRead(uint arg0, uint arg1)
    {
        // Read from CDVD
        // arg0: LBA start, arg1: size (sectors)
        if (_cdvd.DiscPresent)
        {
            // Read sectors from ISO
            // In HLE, simulate reading
            return arg1; // Return number of sectors read
        }
        return 0;
    }

    private uint CdvdReadGt(uint arg0, uint arg1)
    {
        // Read with geometry transfer
        // arg0: LBA start, arg1: size
        // arg2: buffer, arg3: geometry structure address
        return arg1;
    }

    private uint CdvdEject()
    {
        // Eject disc
        _cdvd.DiscPresent = false;
        return 0;
    }

    private uint CdvdStart(uint arg0, uint arg1)
    {
        // Start CDVD read
        // arg0: mode (1 = audio, 2 = data)
        // arg1: LBA start
        _cdvd.DiscPresent = true;
        _cdvd.CurrentLba = arg1;
        _cdvd.CurrentSize = arg0;
        return 0;
    }

    private uint CdvdStop()
    {
        // Stop CDVD read
        _cdvd.DiscPresent = false;
        return 0;
    }

    #endregion

    #region PADMAN RPC handlers

    private uint PadInit(uint arg0)
    {
        // Initialize pad manager
        // arg0: num controllers
        int numControllers = (int)arg0;
        _padManager.Initialize(numControllers);
        return 0;
    }

    private uint PadStatus(uint arg0)
    {
        // Get pad status
        // arg0: port
        uint[] buttons = new uint[1];

        if (arg0 < 4 && _padManager.Pads.TryGetValue(arg0, out var pad))
        {
            buttons[0] = pad.Buttons;
        }

        // Return buttons value
        return buttons[0];
    }

    private uint PadGetInfo(uint arg0)
    {
        // Get pad info
        // arg0: port
        // Returns: pad type info
        uint port = arg0;
        return port < 4 ? (uint)PadType.MemoryCard : 0;
    }

    private uint PadRead(uint arg0)
    {
        // Read pad state
        // arg0: port
        if (arg0 < 4 && _padManager.Pads.TryGetValue(arg0, out var pad))
        {
            // Return current button state
            return pad.Buttons;
        }

        return 0xFFFF; // No buttons pressed
    }

    #endregion

    #region LOADFILE RPC handlers

    private uint LoadElf(uint arg0, uint arg1)
    {
        // Load ELF executable
        // arg0: ELF file path (simulated), arg1: load address
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        // In HLE, simulate ELF loading
        // Real implementation would parse ELF headers and load segments
        return 0; // Success
    }

    private uint LoadXml(uint arg0)
    {
        // Load XML configuration
        // arg0: XML file path
        string? path = ExtractPathFromArg(arg0);
        if (string.IsNullOrEmpty(path)) return unchecked((uint)-2);

        // Simplified - just acknowledge
        return 0;
    }

    #endregion

    #region MCMAN RPC handlers

    private uint McCheck(uint arg0)
    {
        // Check memory card
        // arg0: slot
        return arg0 < 2 ? 1u : 0u; // Slot 0 and 1 exist
    }

    private uint McInit()
    {
        // Initialize memory card
        _memCardMgr.Initialized = true;
        return 0;
    }

    private uint McRead(uint arg0, uint arg1, uint arg2)
    {
        // Read from memory card
        // arg0: slot, arg1: address, arg2: size
        uint slot = arg0;
        uint addr = arg1;
        uint size = arg2;

        if (slot < 2)
        {
            // Read from EEPROM
            var data = _memCardMgr.ReadEeprom(addr, (int)size);
            // Return success (bytes read)
            return (uint)data.Length;
        }

        return 0;
    }

    private uint McWrite(uint arg0, uint arg1, uint arg2)
    {
        // Write to memory card
        // arg0: slot, arg1: address, arg2: size
        uint slot = arg0;
        uint addr = arg1;
        uint size = arg2;

        if (slot < 2)
        {
            // Write to EEPROM
            // In HLE, just acknowledge
            return size;
        }

        return 0;
    }

    #endregion

    #region LIBSD RPC handlers

    private uint LibCdInitialize()
    {
        // Initialize libcd (CD-ROM library)
        _cdvd.Initialized = true;
        return 0;
    }

    private uint LibCdControl(uint arg0, uint arg1)
    {
        // Control CD-ROM operations
        // arg0: command, arg1: value
        uint command = arg0;
        uint value = arg1;

        switch (command)
        {
            case 0x00: // READ
                // Read sector
                return value;
            case 0x01: // GET_STATUS
                // Return CDVD status
                return _cdvd.DiscPresent ? 1u : 0u;
            default:
                return 0;
        }
    }

    #endregion

    #region SDRDRV RPC handlers

    private uint SdrInit()
    {
        // Initialize subsystem driver
        return 0;
    }

    #endregion

    /// <summary>
    /// Process a SIF1 packet from EE to IOP
    /// </summary>
    /// <param name="srcAddr">Source address in EE memory</param>
    /// <param name="size">Packet size in bytes</param>
    public void ProcessSif1Packet(uint srcAddr, uint size)
    {
        // In HLE mode, process SIF1 RPC packets
        // This simulates receiving packets from EE and dispatching to appropriate RPC handlers
        // srcAddr would point to the RPC call structure in EE memory
        // size indicates the packet size

        // For HLE, we process this as a simplified RPC dispatch
        // Real implementation would read packet from EE memory and parse RPC calls

        // If we had access to Bus, we would read:
        // - Packet header with RPC function code
        // - Arguments for the RPC call

        // Simplified: acknowledge the packet for now
        // The actual RPC processing happens via Call() method
    }

    /// <summary>
    /// Called on VBlank interrupt - processes pending RPC operations
    /// </summary>
    public void OnVBlank()
    {
        // Process any pending SIF1 packets during VBlank
        // This simulates IOP processing during vertical blank period
        
        // In a full implementation, this would:
        // - Process mailbox queues
        // - Handle pending RPC calls
        // - Update IOP state
        
        // For HLE, we process pending RPC operations
        // that may have been queued during the frame
        if (_rpcChannel != 0)
        {
            // Process any pending RPC for the current channel
            // This is a simplified implementation
        }
    }

    public void Dispose()
    {
        // Clean up resources
    }
}

/// <summary>
/// File system state for FILEIO HLE
/// </summary>
public sealed class FileSystem
{
    public bool Initialized;
    private readonly Dictionary<string, FileHandle> _openFiles = new();
    private readonly Dictionary<string, DirectoryEntry> _directories = new();
    private int _nextHandle = 1;

    public FileSystem() { }

    public void Reset()
    {
        _openFiles.Clear();
        _directories.Clear();
        _nextHandle = 1;
        Initialized = false;
    }

    public int Open(string path, FileMode mode, FileAccess access)
    {
        if (!Initialized) return -1;

        // Normalize path
        path = path.Replace('\\', '/');

        // Check if file exists
        bool exists = _directories.ContainsKey(path);

        int handle;
        if (exists && (mode & FileMode.Append) != 0)
        {
            // Append to existing file
            handle = _nextHandle++;
            _openFiles[handle.ToString()] = new FileHandle(path, true);
            return handle;
        }
        else if (!exists && (mode & FileMode.Create) != 0)
        {
            // Create new file
            handle = _nextHandle++;
            _openFiles[handle.ToString()] = new FileHandle(path, false);
            _directories[path] = new DirectoryEntry(path, 0, FileAttributes.Normal);
            return handle;
        }
        else if (exists)
        {
            // Open existing
            handle = _nextHandle++;
            _openFiles[handle.ToString()] = new FileHandle(path, false);
            return handle;
        }
        else
        {
            return -2; // File not found
        }
    }

    public int Read(int handle, int count)
    {
        var handleObj = _openFiles.FirstOrDefault(kvp => int.TryParse(kvp.Key, out int h) && h == handle);
        if (handleObj.Key == null) return -1;

        var fileHandle = (FileHandle)handleObj.Value;
        return fileHandle.Read(count);
    }

    public void Flush() { }

    public long Seek(int handle, long pos)
    {
        var handleObj = _openFiles.FirstOrDefault(kvp => int.TryParse(kvp.Key, out int h) && h == handle);
        if (handleObj.Key == null) return -1;

        var fileHandle = (FileHandle)handleObj.Value;
        return fileHandle.Seek(pos);
    }

    public void Close(int handle)
    {
        var handleObj = _openFiles.FirstOrDefault(kvp => int.TryParse(kvp.Key, out int h) && h == handle);
        if (handleObj.Key != null)
        {
            _openFiles.Remove(handleObj.Key);
        }
    }

    public bool OpenDirectory(string path)
    {
        path = path.Replace('\\', '/');
        return _directories.ContainsKey(path);
    }

    public void CloseDirectory() { }

    public DirectoryEntry? ReadDirectoryEntry()
    {
        // Return simulated directory entry
        if (_directories.Count > 0)
        {
            var firstKey = _directories.Keys.First();
            var entry = _directories[firstKey];
            _directories.Remove(firstKey);
            return entry;
        }
        return null;
    }

    public void Delete(string path) { }

    public void DeleteDirectory(string path) { }

    public void CreateDirectory(string path) { }

    public void Create(string path) { }

    public bool IsValidHandle(int handle) => _openFiles.ContainsKey(handle.ToString());

    public bool IsValidDirHandle(int handle) => _openFiles.ContainsKey(handle.ToString());
}

/// <summary>
/// File handle for FILEIO emulation
/// </summary>
public sealed class FileHandle
{
    private readonly string _path;
    private readonly bool _isAppend;
    private long _position;
    private long _length;

    public FileHandle(string path, bool isAppend)
    {
        _path = path;
        _isAppend = isAppend;
        _position = isAppend ? 0 : -1;
        _length = 0;
    }

    public int Read(int count)
    {
        if (_position < 0) return 0; // File not open for reading

        int bytesToRead = Math.Min(count, (int)(_length - _position));
        _position += bytesToRead;
        return bytesToRead;
    }

    public long Seek(long pos)
    {
        _position = pos;
        return _position;
    }
}

/// <summary>
/// Directory entry information
/// </summary>
public sealed class DirectoryEntry
{
    public string Name;
    public long Size;
    public FileAttributes Attributes;

    public DirectoryEntry(string name, long size, FileAttributes attributes)
    {
        Name = name;
        Size = size;
        Attributes = attributes;
    }
}

/// <summary>
/// Pad manager for PADMAN HLE
/// </summary>
public sealed class PadManager
{
    public bool Initialized;
    public readonly Dictionary<uint, IopSif.PadState> Pads = new();

    public PadManager()
    {
        // Initialize 4 pad ports
        for (int i = 0; i < 4; i++)
        {
            Pads[(uint)i] = new IopSif.PadState();
        }
    }

    public void Reset()
    {
        Initialized = false;
        foreach (var pad in Pads)
        {
            pad.Value.Buttons = 0xFFFF;
        }
    }

    public void Initialize(int numControllers)
    {
        Initialized = true;
        // Reset all pads
        foreach (var pad in Pads)
        {
            pad.Value.Buttons = 0xFFFF;
        }
    }
}

/// <summary>
/// Memory card manager for MCMAN HLE
/// </summary>
public sealed class MemoryCardManager
{
    public bool Initialized;
    private readonly byte[] _eeprom0 = new byte[16 * 1024]; // 16KB slot 0
    private readonly byte[] _eeprom1 = new byte[16 * 1024]; // 16KB slot 1

    public MemoryCardManager() { }

    public void Reset()
    {
        Initialized = false;
        Array.Clear(_eeprom0, 0, _eeprom0.Length);
        Array.Clear(_eeprom1, 0, _eeprom1.Length);
    }

    public byte[] ReadEeprom(uint address, int length)
    {
        if (address + length > _eeprom0.Length)
            length = _eeprom0.Length - (int)address;

        var data = new byte[length];
        Array.Copy(_eeprom0, (int)address, data, 0, length);
        return data;
    }

    public void WriteEeprom(uint address, byte[] data, int length)
    {
        if (address + length > _eeprom0.Length)
            length = _eeprom0.Length - (int)address;

        Array.Copy(data, 0, _eeprom0, (int)address, length);
    }

    public byte[] ReadEepromSlot1(uint address, int length)
    {
        if (address + length > _eeprom1.Length)
            length = _eeprom1.Length - (int)address;

        var data = new byte[length];
        Array.Copy(_eeprom1, (int)address, data, 0, length);
        return data;
    }

    public void WriteEepromSlot1(uint address, byte[] data, int length)
    {
        if (address + length > _eeprom1.Length)
            length = _eeprom1.Length - (int)address;

        Array.Copy(data, 0, _eeprom1, (int)address, length);
    }

    public void Initialize() => Initialized = true;
}

/// <summary>
/// CDVD emulator for CDVDFSV HLE
/// </summary>
public sealed class CdvdEmulator
{
    public bool Initialized;
    public bool DiscPresent;
    public uint CurrentLba;
    public uint CurrentSize;

    public CdvdEmulator() { }

    public void Reset()
    {
        Initialized = false;
        DiscPresent = false;
        CurrentLba = 0;
        CurrentSize = 0;
    }
}

/// <summary>
/// Pad type enumeration
/// </summary>
public enum PadType : uint
{
    Unknown = 0,
    Controller = 1,
    MemoryCard = 2,
    SubController = 3,
}