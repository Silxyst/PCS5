// language: C#, file: pcs5-core/Hardware/IopSif.cs, target: PCS5 Clean-Room PS2 Emulator
// SIF (Serial Interface) for IOP-EE communication

namespace PCS5.Core.Hardware;

/// <summary>
/// SIF (Serial Interface) implementation for IOP communication with EE.
/// Handles mailbox-based communication, pad reading, and SIF RPC handling.
/// Based on PCSX2 SIF implementation.
/// </summary>
public sealed class IopSif : IDisposable
{
    // SIF register addresses
    private const int SIF_DIV = 0x00;   // SIF divisor
    private const int SIF_MOD = 0x04;   // SIF mode
    private const int SIF_TFL = 0x08;   // SIF transmit FIFO level
    private const int SIF_RFL = 0x0C;   // SIF receive FIFO level
    private const int SIF_TB = 0x10;    // SIF transmit buffer
    private const int SIF_RB = 0x14;    // SIF receive buffer
    private const int SIF_ST = 0x18;    // SIF status
    private const int SIF_IE = 0x1C;    // SIF interrupt enable
    private const int SIF_CH = 0x20;    // SIF channel
    private const int SIF_ADEL = 0x24;  // SIF address error low
    private const int SIF_ADEH = 0x28;  // SIF address error high
    private const int SIF_ASE = 0x2C;   // SIF async set enable

    // SIF channel definitions
    public const int CH_PAD = 0;   // Player 1 pad
    public const int CH_MOUSE = 1; // Mouse
    public const int CH_MEM = 2;   // Memory card
    public const int CH_SM = 3;    // Smartmedia
    public const int CH_BUS = 4;   // Bus master
    public const int CH_GIF = 5;   // GIF
    public const int CH_SMOWN = 6; // Smartmedia own
    public const int CH_PS2 = 7;   // PS2 controller

    // SIF status flags
    private const uint SIF_ST_BUSY = 0x0001; // SIF busy
    private const uint SIF_ST_RFUL = 0x0002; // Receive FIFO full
    private const uint SIF_ST_TEMT = 0x0004; // Transmit empty
    private const uint SIF_ST_RERR = 0x0008; // Receive error
    private const uint SIF_ST_TERR = 0x0010; // Transmit error
    private const uint SIF_ST_CH = 0x00E0;   // Channel mask
    private const uint SIF_ST_GIF = 0x0100;  // GIF channel
    private const uint SIF_ST_EIRQ = 0x0200; // EE interrupt request
    private const uint SIF_ST_IIRQ = 0x0400; // IOP interrupt request

    // SIF mode
    private const uint SIF_MODE_ASYNC = 0x0001; // Async mode
    private const uint SIF_MODE_RST = 0x0002;   // Reset
    private const uint SIF_MODE_IE = 0x0004;   // Interrupt enable

    // SIF data buffers (mailbox style)
    private readonly byte[][] _txFifo = new byte[8][]; // Transmit FIFO per channel
    private readonly byte[][] _rxFifo = new byte[8][]; // Receive FIFO per channel
    private readonly int[] _txFifoLevel = new int[8];  // Transmit FIFO level
    private readonly int[] _rxFifoLevel = new int[8];  // Receive FIFO level

    // SIF channel state
    private bool _sifBusy;      // SIF busy flag
    private byte _sifChannel;   // Current channel
    private byte _sifMode;      // Current mode (async/rst)
    private bool _sifInterrupt; // SIF interrupt request
#pragma warning disable CS0414
    private bool _sifError;     // SIF error flag
#pragma warning restore CS0414

    // Per-channel data
    private readonly PadState[] _padStates;
    private readonly MemoryCard _memCard;

    // Register storage
    private readonly uint[] _registers = new uint[0x30]; // SIF registers

    public IopSif()
    {
        // Initialize FIFOs
        for (int i = 0; i < 8; i++)
        {
            _txFifo[i] = new byte[256];
            _rxFifo[i] = new byte[256];
            _txFifoLevel[i] = 0;
            _rxFifoLevel[i] = 0;
        }

        // Initialize pad states
        _padStates = new PadState[4];
        for (int i = 0; i < 4; i++)
        {
            _padStates[i] = new PadState();
        }

        // Initialize memory card
        _memCard = new MemoryCard();

        // Clear registers
        Array.Clear(_registers, 0, _registers.Length);
    }

    /// <summary>
    /// Reset SIF
    /// </summary>
    public void Reset()
    {
        Array.Clear(_registers, 0, _registers.Length);
        Array.Clear(_txFifo, 0, _txFifo.Length);
        Array.Clear(_rxFifo, 0, _rxFifo.Length);
        _txFifoLevel[0] = 0;
        _rxFifoLevel[0] = 0;
        _sifBusy = false;
        _sifChannel = 0;
        _sifMode = (byte)SIF_MODE_ASYNC;
        _sifInterrupt = false;
        _sifError = false;

        // Reset all channel FIFOs
        for (int i = 0; i < 8; i++)
        {
            _txFifoLevel[i] = 0;
            _rxFifoLevel[i] = 0;
        }
    }

    /// <summary>
    /// Read a full 32-bit SIF control register by index
    /// </summary>
    public uint ReadControlRegister(int regIndex)
    {
        if (regIndex >= 0 && regIndex < _registers.Length)
            return _registers[regIndex];
        return 0;
    }

    /// <summary>
    /// Write a full 32-bit SIF control register by index
    /// </summary>
    public void WriteControlRegister(int regIndex, uint value)
    {
        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            _registers[regIndex] = value;
            HandleControlRegisterWrite(regIndex, value);
        }
    }

    /// <summary>
    /// Read from SIF register (byte access via offset)
    /// </summary>
    public byte ReadRegister8(int offset)
    {
        int regIndex = offset / 4;
        int byteIndex = offset % 4;

        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            uint value = _registers[regIndex];
            return (byte)((value >> (byteIndex * 8)) & 0xFF);
        }

        return 0;
    }

    /// <summary>
    /// Write to SIF register (byte access via offset)
    /// </summary>
    public void WriteRegister8(int offset, byte value)
    {
        int regIndex = offset / 4;
        int byteIndex = offset % 4;

        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            // Read-modify-write: preserve other bytes
            _registers[regIndex] = (_registers[regIndex] & ~(0xFFu << (byteIndex * 8))) | ((uint)value << (byteIndex * 8));
        }

        // Handle specific register writes for byte writes too
        HandleRegisterWrite(regIndex, _registers[regIndex]);
    }

    /// <summary>
    /// Read from SIF register (word access via offset - returns byte)
    /// </summary>
    public uint ReadRegister(int offset)
    {
        int regIndex = offset / 4;
        int byteIndex = offset % 4;

        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            uint value = _registers[regIndex];
            return (value >> (byteIndex * 8)) & 0xFFu;
        }

        return 0;
    }

    /// <summary>
    /// Write to SIF register (word access via offset)
    /// </summary>
    public void WriteRegister(int offset, uint value)
    {
        int regIndex = offset / 4;
        int byteIndex = offset % 4;

        if (regIndex >= 0 && regIndex < _registers.Length)
        {
            // Read-modify-write for partial registers - write at the correct byte position
            _registers[regIndex] = (_registers[regIndex] & ~(0xFFu << (byteIndex * 8))) | ((value & 0xFFu) << (byteIndex * 8));
        }

        // Handle specific register writes
        HandleRegisterWrite(regIndex, value);
    }

    /// <summary>
    /// Handle SIF register writes (offset-based)
    /// </summary>
    private void HandleRegisterWrite(int regIndex, uint value)
    {
        switch (regIndex)
        {
            case SIF_DIV: // SIF divisor
                // Set SIF clock divisor
                break;
            case SIF_MOD: // SIF mode
                _sifMode = (byte)value;
                if ((value & SIF_MODE_RST) != 0)
                {
                    Reset();
                }
                break;
            case SIF_ST: // SIF status - clear flags
                // Write 1 to clear status flags
                if ((value & SIF_ST_BUSY) != 0) _sifBusy = false;
                if ((value & SIF_ST_RERR) != 0) _sifError = false;
                if ((value & SIF_ST_TERR) != 0) _sifError = false;
                break;
            case SIF_IE: // SIF interrupt enable
                // Enable/disable SIF interrupts
                break;
        }
    }

    /// <summary>
    /// Handle SIF control register writes (full register)
    /// </summary>
    private void HandleControlRegisterWrite(int regIndex, uint value)
    {
        switch (regIndex)
        {
            case SIF_DIV: // SIF divisor
                // Set SIF clock divisor
                break;
            case SIF_MOD: // SIF mode
                _sifMode = (byte)value;
                if ((value & SIF_MODE_RST) != 0)
                {
                    Reset();
                }
                break;
            case SIF_ST: // SIF status - clear flags
                // Write 1 to clear status flags
                if ((value & SIF_ST_BUSY) != 0) _sifBusy = false;
                if ((value & SIF_ST_RERR) != 0) _sifError = false;
                if ((value & SIF_ST_TERR) != 0) _sifError = false;
                break;
            case SIF_IE: // SIF interrupt enable
                // Enable/disable SIF interrupts
                break;
        }
    }

    /// <summary>
    /// Write to SIF transmit buffer
    /// </summary>
    public void WriteBuffer(int channel, byte[] data, int length)
    {
        if (channel < 0 || channel >= 8) return;
        if (length > 256) length = 256;

        // Copy data to transmit FIFO
        for (int i = 0; i < length; i++)
        {
            _txFifo[channel][i] = data[i];
        }
        _txFifoLevel[channel] = length;

        // Mark SIF as busy if not already
        if (!_sifBusy) _sifBusy = true;
    }

    /// <summary>
    /// Read from SIF receive buffer
    /// </summary>
    public byte[] ReadBuffer(int channel, int maxLength)
    {
        if (channel < 0 || channel >= 8) return Array.Empty<byte>();
        if (maxLength > 256) maxLength = 256;

        var data = new byte[_rxFifoLevel[channel]];
        Array.Copy(_rxFifo[channel], data, data.Length);
        _rxFifoLevel[channel] = 0;

        return data;
    }

    /// <summary>
    /// Process SIF communication cycle
    /// </summary>
    /// <param name="cycles">Number of cycles to simulate</param>
    public void ProcessCycles(int cycles)
    {
        // Process SIF state machine for each cycle
        // This handles the serial protocol timing

        for (int i = 0; i < cycles; i++)
        {
            Tick();
        }
    }

    /// <summary>
    /// Single SIF tick (one serial clock cycle)
    /// </summary>
    private void Tick()
    {
        // SIF protocol:
        // - 11-bit serial data (1 start + 8 data + 1 parity + 1 stop)
        // - Clock rate determined by SIF_DIV register
        // - Channel selected by SIF_CH register
        // - Busy flag prevents concurrent access

        if (_sifBusy) return; // Already busy with other channel

        // Try to start SIF transaction on channel 0 (pads)
        // In real hardware, the EE initiates SIF transactions
        // IOP responds to SIF requests from EE

        // Check if there's data to transmit on this channel
        if (_txFifoLevel[0] > 0)
        {
            // Transmit data from FIFO
            // This is simplified - real SIF has complex timing
            _txFifoLevel[0]--;
            _rxFifoLevel[0]++; // Echo or receive data

            // After enough ticks, mark transaction complete
            if (_txFifoLevel[0] <= 0)
            {
                _sifBusy = false;
                // Generate SIF completion interrupt
                _sifInterrupt = true;
                _registers[SIF_IE] |= _sifInterrupt ? 1u : 0u;
            }
        }
    }

    /// <summary>
    /// Read from SIF mailbox (EE -> IOP)
    /// </summary>
    /// <param name="mailboxIndex">Mailbox index (0-7)</param>
    /// <returns>Data received</returns>
    public byte[] ReadMailbox(int mailboxIndex)
    {
        if (mailboxIndex < 0 || mailboxIndex > 7) return Array.Empty<byte>();
        return ReadBuffer(mailboxIndex, 256);
    }

    /// <summary>
    /// Write to SIF mailbox (IOP -> EE)
    /// </summary>
    /// <param name="mailboxIndex">Mailbox index (0-7)</param>
    /// <param name="data">Data to send</param>
    /// <param name="length">Length of data</param>
    public void WriteMailbox(int mailboxIndex, byte[] data, int length)
    {
        if (mailboxIndex < 0 || mailboxIndex > 7) return;
        WriteBuffer(mailboxIndex, data, length);
    }

    /// <summary>
    /// Get SIF status
    /// </summary>
    public bool IsBusy => _sifBusy;

    /// <summary>
    /// Get current SIF channel
    /// </summary>
    public byte GetChannel => _sifChannel;

    /// <summary>
    /// Pad state structure
    /// </summary>
    public sealed class PadState
    {
        public ushort Buttons { get; set; } = 0xFFFF;
        public byte Lx { get; set; } = 128;
        public byte Ly { get; set; } = 128;
        public byte Rx { get; set; } = 128;
        public byte Ry { get; set; } = 128;
    }

    /// <summary>
    /// Memory card state
    /// </summary>
    public sealed class MemoryCard
    {
        // Memory card emulation (16KB or 32KB EEPROM)
        private readonly byte[] _eeprom = new byte[32 * 1024]; // 32KB

        public MemoryCard() { }

        /// <summary>
        /// Read from memory card EEPROM
        /// </summary>
        /// <param name="address">EEPROM address</param>
        /// <param name="length">Number of bytes to read</param>
        /// <returns>Data read</returns>
        public byte[] ReadEeprom(uint address, int length)
        {
            if (address + length > _eeprom.Length) length = (int)(_eeprom.Length - address);
            var data = new byte[length];
            Array.Copy(_eeprom, (int)address, data, 0, length);
            return data;
        }

        /// <summary>
        /// Write to memory card EEPROM
        /// </summary>
        /// <param name="address">EEPROM address</param>
        /// <param name="data">Data to write</param>
        /// <param name="length">Number of bytes to write</param>
        public void WriteEeprom(uint address, byte[] data, int length)
        {
            if (address + length > _eeprom.Length) length = (int)(_eeprom.Length - address);
            Array.Copy(data, 0, _eeprom, (int)address, length);
        }
    }

    public void Dispose()
    {
        // Clean up resources
    }
}