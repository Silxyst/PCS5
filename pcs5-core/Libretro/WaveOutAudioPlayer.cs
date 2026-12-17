// language: C#, file: pcs5-core/Libretro/WaveOutAudioPlayer.cs, target: PCS5 Glitch-Free Ring-Buffered Windows PCM Audio
using System.Runtime.InteropServices;

namespace PCS5.Core.Libretro;

/// <summary>
/// Glitch-free Windows winmm.dll waveOut 16-bit stereo PCM player.
/// Accumulates arbitrary-sized libretro audio batches into a lock-protected
/// ring buffer on the emulator thread (non-blocking, zero Win32 calls), while
/// a high-priority feeder thread streams fixed 512-frame chunks to 8 waveOut
/// buffers. Eliminates crackling, robotic drops, and audio-induced FPS stalls.
/// </summary>
public sealed class WaveOutAudioPlayer : IDisposable
{
    private const int ChunkFrames = 512;              // ~10.67 ms @ 48 kHz
    private const int ChunkSamples = ChunkFrames * 2; // stereo 16-bit
    private const int ChunkBytes = ChunkSamples * 2;
    private const int WaveBufferCount = 8;            // ~85 ms output queue
    private const int RingCapacityFrames = 8192;      // ~170 ms ring buffer
    private const int RingCapacitySamples = RingCapacityFrames * 2;
    private const int TargetBufferFrames = 1536;      // ~32 ms ideal cushion
    private const int MaxLatencyFrames = 3072;        // ~64 ms max lag before trim

    private const uint WAVE_MAPPER = 0xFFFFFFFF;
    private const ushort WAVE_FORMAT_PCM = 1;
    private const uint WHDR_DONE = 0x00000001;
    private const uint WHDR_PREPARED = 0x00000002;

    private readonly object _deviceLock = new();
    private readonly object _ringLock = new();
    private readonly short[] _ring = new short[RingCapacitySamples];
    private int _ringRead;
    private int _ringWrite;
    private int _ringCount; // in shorts (2 per stereo frame)
    private double _resampleRatio = 1.0;
    private volatile bool _turboMode;

    private IntPtr _hWaveOut;
    private readonly IntPtr[] _hdrPtrs = new IntPtr[WaveBufferCount];
    private readonly IntPtr[] _dataPtrs = new IntPtr[WaveBufferCount];
    private Thread? _feederThread;
    private volatile bool _running;
    private volatile bool _opened;
    private bool _disposed;
    private volatile float _volume = 1.0f;
    private volatile bool _muted;
    private int _sampleRate;
    private long _framesPlayed;

    public bool IsOpened => _opened;
    public int SampleRate => _sampleRate;
    public long FramesPlayed => Interlocked.Read(ref _framesPlayed);

    public float Volume
    {
        get => _volume;
        set => _volume = Math.Clamp(value, 0f, 1f);
    }

    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (value) ClearRing();
        }
    }

    public bool TurboMode
    {
        get => _turboMode;
        set => _turboMode = value;
    }

    public bool Open(int sampleRate = 48000)
    {
        lock (_deviceLock)
        {
            if (_disposed) return false;
            int sr = sampleRate > 8000 ? sampleRate : 48000;
            if (_opened && _sampleRate == sr) return true;
            CloseUnlocked();

            _sampleRate = sr;
            var fmt = new WAVEFORMATEX
            {
                wFormatTag = WAVE_FORMAT_PCM,
                nChannels = 2,
                nSamplesPerSec = (uint)sr,
                wBitsPerSample = 16,
                nBlockAlign = 4,
                nAvgBytesPerSec = (uint)(sr * 4),
                cbSize = 0
            };

            uint res = waveOutOpen(out _hWaveOut, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
            if (res != 0 || _hWaveOut == IntPtr.Zero)
            {
                _hWaveOut = IntPtr.Zero;
                return false;
            }

            int hdrSize = Marshal.SizeOf<WAVEHDR>();
            for (int i = 0; i < WaveBufferCount; i++)
            {
                _dataPtrs[i] = Marshal.AllocHGlobal(ChunkBytes);
                _hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                var hdr = new WAVEHDR
                {
                    lpData = _dataPtrs[i],
                    dwBufferLength = (uint)ChunkBytes,
                    dwFlags = WHDR_DONE
                };
                Marshal.StructureToPtr(hdr, _hdrPtrs[i], false);
            }

            ClearRing();
            _opened = true;
            _running = true;
            _feederThread = new Thread(FeederLoop)
            {
                IsBackground = true,
                Priority = ThreadPriority.AboveNormal,
                Name = "PCS5-Audio"
            };
            _feederThread.Start();
            return true;
        }
    }

    public unsafe void WriteFrames(IntPtr interleavedStereo16, int frames)
    {
        if (!_opened || _disposed || interleavedStereo16 == IntPtr.Zero || frames <= 0)
            return;

        float vol = _muted ? 0f : _volume;
        int samples = frames * 2;
        short* src = (short*)interleavedStereo16;

        lock (_ringLock)
        {
            // Keep latency bounded: if ring exceeds max latency, advance read pointer.
            int maxSamples = MaxLatencyFrames * 2;
            if (_ringCount + samples > RingCapacitySamples)
            {
                int drop = (_ringCount + samples) - maxSamples;
                if (drop > 0)
                {
                    drop = Math.Min(drop, _ringCount) & ~1; // keep L/R stereo alignment!
                    _ringRead = (_ringRead + drop) % RingCapacitySamples;
                    _ringCount -= drop;
                }
            }

            int toWrite = Math.Min(samples, RingCapacitySamples - _ringCount) & ~1;
            if (vol <= 0.001f)
            {
                for (int i = 0; i < toWrite; i++)
                {
                    _ring[_ringWrite] = 0;
                    _ringWrite++;
                    if (_ringWrite == RingCapacitySamples) _ringWrite = 0;
                }
            }
            else if (vol >= 0.999f)
            {
                int firstPart = Math.Min(toWrite, RingCapacitySamples - _ringWrite);
                Marshal.Copy((IntPtr)src, _ring, _ringWrite, firstPart);
                _ringWrite = (_ringWrite + firstPart) % RingCapacitySamples;
                int rem = toWrite - firstPart;
                if (rem > 0)
                {
                    Marshal.Copy((IntPtr)(src + firstPart), _ring, 0, rem);
                    _ringWrite = rem;
                }
            }
            else
            {
                for (int i = 0; i < toWrite; i++)
                {
                    _ring[_ringWrite] = (short)(src[i] * vol);
                    _ringWrite++;
                    if (_ringWrite == RingCapacitySamples) _ringWrite = 0;
                }
            }
            _ringCount += toWrite;
        }
    }

    private void FeederLoop()
    {
        int hdrSize = Marshal.SizeOf<WAVEHDR>();
        int flagsOffset = (int)Marshal.OffsetOf<WAVEHDR>(nameof(WAVEHDR.dwFlags));
        short[] chunk = new short[ChunkSamples];
        short[] srcScratch = new short[ChunkSamples * 2];
        int nextBuf = 0;

        while (_running && _opened)
        {
            IntPtr hOut = _hWaveOut;
            if (hOut == IntPtr.Zero) break;

            IntPtr hdrPtr = _hdrPtrs[nextBuf];
            uint flags = (uint)Marshal.ReadInt32(hdrPtr, flagsOffset);

            if ((flags & WHDR_PREPARED) != 0 && (flags & WHDR_DONE) == 0)
            {
                Thread.Sleep(2);
                continue;
            }

            // Adaptive dynamic rate control (smoothly stretches/compresses ±4.5% when FPS dips/rises
            // so the sound card never underruns or crackles during loading/shader compiles).
            int availFrames;
            lock (_ringLock) { availFrames = _ringCount / 2; }

            if (availFrames < 128)
            {
                Thread.Sleep(2);
                continue;
            }

            double error = (availFrames - TargetBufferFrames) / (double)TargetBufferFrames;
            double maxSkew = _turboMode ? 0.15 : 0.045;
            double targetRatio = Math.Clamp(1.0 + error * 0.06, 1.0 - maxSkew, 1.0 + maxSkew);
            _resampleRatio = _resampleRatio * 0.85 + targetRatio * 0.15;

            int needSrcFrames = Math.Clamp((int)Math.Round(ChunkFrames * _resampleRatio), 128, ChunkFrames * 2 - 2);
            int needSrcSamples = needSrcFrames * 2;
            int gotSamples = 0;

            lock (_ringLock)
            {
                if (_ringCount < needSrcSamples)
                {
                    needSrcFrames = Math.Min(_ringCount / 2, ChunkFrames);
                    needSrcSamples = needSrcFrames * 2;
                }
                if (needSrcSamples >= 256)
                {
                    int firstPart = Math.Min(needSrcSamples, RingCapacitySamples - _ringRead);
                    Array.Copy(_ring, _ringRead, srcScratch, 0, firstPart);
                    int rem = needSrcSamples - firstPart;
                    if (rem > 0)
                        Array.Copy(_ring, 0, srcScratch, firstPart, rem);
                    _ringRead = (_ringRead + needSrcSamples) % RingCapacitySamples;
                    _ringCount -= needSrcSamples;
                    gotSamples = needSrcSamples;
                }
            }

            if (gotSamples < 256)
            {
                Thread.Sleep(2);
                continue;
            }

            int gotFrames = gotSamples / 2;
            if (gotFrames == ChunkFrames)
            {
                Array.Copy(srcScratch, 0, chunk, 0, ChunkSamples);
            }
            else
            {
                double step = (gotFrames - 1) / (double)Math.Max(1, ChunkFrames - 1);
                for (int i = 0; i < ChunkFrames; i++)
                {
                    double pos = i * step;
                    int idx0 = (int)pos;
                    int idx1 = Math.Min(idx0 + 1, gotFrames - 1);
                    double frac = pos - idx0;
                    int s0 = idx0 * 2;
                    int s1 = idx1 * 2;
                    chunk[i * 2] = (short)(srcScratch[s0] + (srcScratch[s1] - srcScratch[s0]) * frac);
                    chunk[i * 2 + 1] = (short)(srcScratch[s0 + 1] + (srcScratch[s1 + 1] - srcScratch[s0 + 1]) * frac);
                }
            }

            if ((flags & WHDR_PREPARED) != 0)
                waveOutUnprepareHeader(hOut, hdrPtr, (uint)hdrSize);

            Marshal.Copy(chunk, 0, _dataPtrs[nextBuf], ChunkSamples);
            Marshal.WriteInt32(hdrPtr, flagsOffset, 0);

            if (waveOutPrepareHeader(hOut, hdrPtr, (uint)hdrSize) == 0)
            {
                if (waveOutWrite(hOut, hdrPtr, (uint)hdrSize) == 0)
                    Interlocked.Add(ref _framesPlayed, ChunkFrames);
            }

            nextBuf = (nextBuf + 1) % WaveBufferCount;
        }
    }

    private void ClearRing()
    {
        lock (_ringLock)
        {
            _ringRead = 0;
            _ringWrite = 0;
            _ringCount = 0;
        }
    }

    public void Reset()
    {
        ClearRing();
        lock (_deviceLock)
        {
            if (_opened && _hWaveOut != IntPtr.Zero)
                waveOutReset(_hWaveOut);
        }
    }

    private void CloseUnlocked()
    {
        _running = false;
        _opened = false;
        if (_hWaveOut != IntPtr.Zero)
        {
            try { waveOutReset(_hWaveOut); } catch { }
        }

        if (_feederThread != null && _feederThread.IsAlive && Thread.CurrentThread != _feederThread)
        {
            try { _feederThread.Join(500); } catch { }
        }
        _feederThread = null;

        if (_hWaveOut != IntPtr.Zero)
        {
            int hdrSize = Marshal.SizeOf<WAVEHDR>();
            for (int i = 0; i < WaveBufferCount; i++)
            {
                if (_hdrPtrs[i] != IntPtr.Zero)
                {
                    waveOutUnprepareHeader(_hWaveOut, _hdrPtrs[i], (uint)hdrSize);
                    Marshal.FreeHGlobal(_hdrPtrs[i]);
                    _hdrPtrs[i] = IntPtr.Zero;
                }
                if (_dataPtrs[i] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_dataPtrs[i]);
                    _dataPtrs[i] = IntPtr.Zero;
                }
            }
            waveOutClose(_hWaveOut);
            _hWaveOut = IntPtr.Zero;
        }
        ClearRing();
    }

    public void Dispose()
    {
        lock (_deviceLock)
        {
            if (_disposed) return;
            _disposed = true;
            CloseUnlocked();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [DllImport("winmm.dll")]
    private static extern uint waveOutOpen(out IntPtr hWaveOut, uint uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

    [DllImport("winmm.dll")]
    private static extern uint waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

    [DllImport("winmm.dll")]
    private static extern uint waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

    [DllImport("winmm.dll")]
    private static extern uint waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, uint uSize);

    [DllImport("winmm.dll")]
    private static extern uint waveOutReset(IntPtr hWaveOut);

    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr hWaveOut);
}
