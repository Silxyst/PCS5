// language: C#, file: pcs5-core/Hardware/GsRenderer.cs, target: PCS5 Clean-Room PS2 Emulator
using System.Drawing;
using System.Drawing.Imaging;

namespace PCS5.Core.Hardware;

/// <summary>
/// Graphics Synthesizer (GS) renderer for PS2 emulation.
/// Supports multiple backends: Software, OpenGL, Vulkan (clean-room implementation using PCSX2 as reference).
/// </summary>
public enum GsRendererType
{
    Auto = -1,
    DX11 = 3,    // Direct3D 11 (Windows only) - future implementation
    DX12 = 15,   // Direct3D 12 (Windows only) - future implementation
    OGL = 12,    // OpenGL
    VK = 14,     // Vulkan
    SW = 13,     // Software (CPU)
    Null = 11    // Null device (for headless)
}

public sealed class GsRenderer : IDisposable
{
    // Renderer type selection
    public GsRendererType Type { get; private set; } = GsRendererType.SW;
    private IGpuRenderer? _gpuRenderer;
    
    public const int VramSizeBytes = 4 * 1024 * 1024;
    public readonly byte[] Vram = new byte[VramSizeBytes];

    // Privileged GS registers (0x12000000)
    public ulong Pmode;
    public ulong Smode2;
    public ulong DispFb1;
    public ulong Display1;
    public ulong DispFb2;
    public ulong Display2;
    public ulong BgColor;
    public ulong Csr = 0x55; // Revision + status
    public ulong Imr;

    // Context 1 / Context 2 internal GS registers
    public ulong Frame1;
    public ulong Zbuf1;
    public ulong XyOffset1;
    public ulong Scissor1;
    public ulong Tex0_1;
    public ulong Test1;
    public ulong Alpha1;
    public ulong Clamp1;

    public ulong Frame2;
    public ulong Zbuf2;
    public ulong XyOffset2;
    public ulong Scissor2;
    public ulong Tex0_2;
    public ulong Test2;
    public ulong Alpha2;

    public ulong Prim;
    public ulong Rgbaq;
    public ulong St;
    public ulong Uv;
    public ulong Fog;
    public ulong TexFlush;
    public ulong PrModeCont = 1;
    public ulong PrMode;

    // Host <-> Local texture transfer state
    public ulong BitBltBuf;
    public ulong TrxPos;
    public ulong TrxReg;
    public ulong TrxDir;
    private int _trxX;
    private int _trxY;

    // Internal framebuffer (upscaled software rasterizer target)
    private int _scale = 1;
    private int _fbWidth = 640;
    private int _fbHeight = 448;
    private byte[] _rgba = new byte[640 * 448 * 4];
    private uint[] _zbuf = new uint[640 * 448];
    private readonly object _fbLock = new();

    // Vertex queue for GS primitive assembly
    private struct GsVertex
    {
        public float X, Y;
        public uint Z;
        public byte R, G, B, A;
        public float U, V, S, T, Q;
        public byte Fog;
    }

    private readonly GsVertex[] _vtxQueue = new GsVertex[4];
    private int _vtxCount;
    private int _triStripParity;

    // Telemetry
    public long DrawCallCount { get; private set; }
    public long PrimitivesDrawn { get; private set; }
    public long PixelsShaded { get; private set; }
    public int FrameWidth => _fbWidth;
    public int FrameHeight => _fbHeight;
    public int UpscaleFactor => _scale;
    
    /// <summary>
    /// Initializes or reconfigures the renderer with the specified type.
    /// </summary>
    public void Initialize(GsRendererType type, int width = 640, int height = 448, int upscale = 1)
    {
        Type = type;

        if (type == GsRendererType.OGL)
        {
            try
            {
                _gpuRenderer = new OpenGLRenderer();
                _gpuRenderer.Initialize(width, height, upscale);
            }
            catch
            {
                try { _gpuRenderer?.Dispose(); } catch { }
                _gpuRenderer = null;
                Type = GsRendererType.SW;
            }
        }
        else if (type == GsRendererType.VK)
        {
            try
            {
                _gpuRenderer = new VulkanRenderer();
                _gpuRenderer.Initialize(width, height, upscale);
            }
            catch
            {
                try { _gpuRenderer?.Dispose(); } catch { }
                _gpuRenderer = null;
                Type = GsRendererType.SW;
            }
        }
        else
        {
            _gpuRenderer = null;
        }

        SetInternalResolution(width, height, upscale);
    }
    
    /// <summary>
    /// Returns the active renderer name.
    /// </summary>
    public string GetRendererName()
    {
        if (_gpuRenderer != null)
            return _gpuRenderer.Name;
        return "Software";
    }

    /// <summary>
    /// Changes the active renderer type (reinitializes the GPU backend if needed).
    /// </summary>
    public void SetRenderer(GsRendererType type, int width = 640, int height = 448, int upscale = 1)
    {
        // Dispose existing GPU renderer if any
        try { _gpuRenderer?.Dispose(); } catch { }
        _gpuRenderer = null;

        Initialize(type, width, height, upscale);
    }

    public static GsRendererType ParseType(string? name)
    {
        return (name ?? "Software").Trim() switch
        {
            "OpenGL" or "OGL" => GsRendererType.OGL,
            "Vulkan" or "VK" => GsRendererType.VK,
            "Software" or "SW" => GsRendererType.SW,
            "Null" => GsRendererType.Null,
            _ => GsRendererType.SW,
        };
    }

    public void Reset()
    {
        Array.Clear(Vram);
        Pmode = Smode2 = DispFb1 = Display1 = DispFb2 = Display2 = BgColor = Imr = 0;
        Csr = 0x55;
        Frame1 = Zbuf1 = XyOffset1 = Scissor1 = Tex0_1 = Test1 = Alpha1 = Clamp1 = 0;
        Frame2 = Zbuf2 = XyOffset2 = Scissor2 = Tex0_2 = Test2 = Alpha2 = 0;
        Prim = Rgbaq = St = Uv = Fog = TexFlush = PrMode = 0;
        PrModeCont = 1;
        BitBltBuf = TrxPos = TrxReg = TrxDir = 0;
        _trxX = _trxY = 0;
        _vtxCount = 0;
        _triStripParity = 0;
        DrawCallCount = PrimitivesDrawn = PixelsShaded = 0;
        ClearFramebuffer(4, 7, 16, 255);
    }

    public void SetInternalResolution(int baseWidth, int baseHeight, int scale)
    {
        int clampedScale = Math.Clamp(scale, 1, 4);
        int w = Math.Clamp(baseWidth * clampedScale, 320, 2560);
        int h = Math.Clamp(baseHeight * clampedScale, 224, 1792);
        lock (_fbLock)
        {
            if (w == _fbWidth && h == _fbHeight && clampedScale == _scale) return;
            _scale = clampedScale;
            _fbWidth = w;
            _fbHeight = h;
            _rgba = new byte[w * h * 4];
            _zbuf = new uint[w * h];
            ClearFramebufferUnlocked(4, 7, 16, 255);
        }
    }

    public void ClearFramebuffer(byte r, byte g, byte b, byte a)
    {
        lock (_fbLock) ClearFramebufferUnlocked(r, g, b, a);
    }

    private void ClearFramebufferUnlocked(byte r, byte g, byte b, byte a)
    {
        for (int i = 0; i < _rgba.Length; i += 4)
        {
            _rgba[i] = r;
            _rgba[i + 1] = g;
            _rgba[i + 2] = b;
            _rgba[i + 3] = a;
        }
        Array.Fill(_zbuf, 0xFFFFFFFFu);
    }

    public void BeginVBlank()
    {
        Csr |= 1u << 3; // VSINT
    }

    public byte[] GetFramebufferBytes()
    {
        // GPU path (if available)
        if (_gpuRenderer != null)
        {
            return _gpuRenderer.GetFramebufferBytes();
        }
        
        // Software fallback
        lock (_fbLock)
        {
            byte[] copy = new byte[_rgba.Length];
            Buffer.BlockCopy(_rgba, 0, copy, 0, _rgba.Length);
            return copy;
        }
    }

    public byte[] ExportPng()
    {
        // GPU path (if available)
        if (_gpuRenderer != null)
        {
            return _gpuRenderer.ExportPng();
        }
        
        // Software fallback
        var (w, h, rgba) = SnapshotFramebuffer();
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte[] bgra = new byte[rgba.Length];
            for (int i = 0; i < rgba.Length; i += 4)
            {
                bgra[i] = rgba[i + 2];     // B
                bgra[i + 1] = rgba[i + 1]; // G
                bgra[i + 2] = rgba[i];     // R
                bgra[i + 3] = rgba[i + 3]; // A
            }
            System.Runtime.InteropServices.Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// Returns the current framebuffer as a tuple (width, height, rgba).
    /// This method is maintained for backward compatibility.
    /// </summary>
    public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer()
    {
        if (_gpuRenderer != null)
        {
            byte[] rgba = GetFramebufferBytes();
            return (_gpuRenderer.GetFramebufferWidth(), _gpuRenderer.GetFramebufferHeight(), rgba);
        }
        
        lock (_fbLock)
        {
            byte[] copy = new byte[_rgba.Length];
            Buffer.BlockCopy(_rgba, 0, copy, 0, _rgba.Length);
            return (_fbWidth, _fbHeight, copy);
        }
    }

    public ulong ReadPrivileged(uint physAddr)
    {
        return (physAddr & 0xFFFF) switch
        {
            0x0000 => Pmode,
            0x0020 => Smode2,
            0x0070 => DispFb1,
            0x0080 => Display1,
            0x0090 => DispFb2,
            0x00A0 => Display2,
            0x00E0 => BgColor,
            0x1000 => Csr,
            0x1010 => Imr,
            _ => 0,
        };
    }

    public void WritePrivileged(uint physAddr, ulong value)
    {
        switch (physAddr & 0xFFFF)
        {
            case 0x0000: Pmode = value; break;
            case 0x0020: Smode2 = value; break;
            case 0x0070: DispFb1 = value; break;
            case 0x0080: Display1 = value; break;
            case 0x0090: DispFb2 = value; break;
            case 0x00A0: Display2 = value; break;
            case 0x00E0: BgColor = value; break;
            case 0x1000:
                // Writing 1 clears interrupt status bits in CSR[0..4]
                Csr &= ~(value & 0x1Ful);
                if ((value & (1ul << 9)) != 0) Reset(); // Reset bit
                break;
            case 0x1010: Imr = value; break;
        }
    }

    public void WriteInternalRegister(byte reg, ulong val)
    {
        switch (reg)
        {
            case 0x00: // PRIM
                Prim = val;
                _vtxCount = 0;
                _triStripParity = 0;
                break;
            case 0x01: // RGBAQ
                Rgbaq = val;
                break;
            case 0x02: // ST
                St = val;
                break;
            case 0x03: // UV
                Uv = val;
                break;
            case 0x04: // XYZF2 (kick)
                PushVertex(val, hasFog: true, kick: true);
                break;
            case 0x05: // XYZ2 (kick)
                PushVertex(val, hasFog: false, kick: true);
                break;
            case 0x06: Tex0_1 = val; break;
            case 0x07: Tex0_2 = val; break;
            case 0x08: Clamp1 = val; break;
            case 0x0A: Fog = val; break;
            case 0x0C: // XYZF3 (no kick)
                PushVertex(val, hasFog: true, kick: false);
                break;
            case 0x0D: // XYZ3 (no kick)
                PushVertex(val, hasFog: false, kick: false);
                break;
            case 0x18: XyOffset1 = val; break;
            case 0x19: XyOffset2 = val; break;
            case 0x1A: PrModeCont = val; break;
            case 0x1B: PrMode = val; break;
            case 0x3F: TexFlush = val; break;
            case 0x40: Scissor1 = val; break;
            case 0x41: Scissor2 = val; break;
            case 0x42: Alpha1 = val; break;
            case 0x43: Alpha2 = val; break;
            case 0x47: Test1 = val; break;
            case 0x48: Test2 = val; break;
            case 0x4C: Frame1 = val; break;
            case 0x4D: Frame2 = val; break;
            case 0x4E: Zbuf1 = val; break;
            case 0x4F: Zbuf2 = val; break;
            case 0x50: BitBltBuf = val; break;
            case 0x51: TrxPos = val; break;
            case 0x52: TrxReg = val; break;
            case 0x53:
                TrxDir = val;
                _trxX = 0;
                _trxY = 0;
                break;
            case 0x54: // HWREG
                WriteHwReg(val);
                break;
        }
    }

    public void WriteImageQword(ulong lo, ulong hi)
    {
        WriteHwReg(lo);
        WriteHwReg(hi);
    }

    private void WriteHwReg(ulong val)
    {
        if ((TrxDir & 0x3) != 0) return; // 0 = Host -> Local
        int dbpWords = (int)((BitBltBuf >> 32) & 0x3FFF);
        int dbp = dbpWords * 256;
        int dbw = Math.Max(1, (int)((BitBltBuf >> 48) & 0x3F) * 64);
        int dpsm = (int)((BitBltBuf >> 56) & 0x3F);

        int dsax = (int)((TrxPos >> 32) & 0x7FF);
        int dsay = (int)((TrxPos >> 48) & 0x7FF);
        int rrw = Math.Max(1, (int)(TrxReg & 0xFFF));
        int rrh = Math.Max(1, (int)((TrxReg >> 32) & 0xFFF));

        int dispFbp1 = (int)(DispFb1 & 0x1FF) * 32; // DISPFB1 FBP is in 2048-word blocks; DBP is 64-word blocks (32x)
        int frameFbp1 = (int)(Frame1 & 0x1FF) * 32;
        bool scanToDisplay = dbpWords == dispFbp1 || dbpWords == frameFbp1 || dbpWords == 0;

        if (dpsm == 0) // PSMCT32: 2 pixels per 64-bit word
        {
            for (int i = 0; i < 2; i++)
            {
                if (_trxY >= rrh) break;
                int px = dsax + _trxX;
                int py = dsay + _trxY;
                int addr = (dbp + (py * dbw + px) * 4) & (VramSizeBytes - 4);
                uint pixel = (uint)((val >> (i * 32)) & 0xFFFFFFFF);
                byte r = (byte)(pixel & 0xFF);
                byte g = (byte)((pixel >> 8) & 0xFF);
                byte b = (byte)((pixel >> 16) & 0xFF);
                byte a = (byte)((pixel >> 24) & 0xFF);
                Vram[addr] = r;
                Vram[addr + 1] = g;
                Vram[addr + 2] = b;
                Vram[addr + 3] = a;

                if (scanToDisplay && (uint)px < 640u && (uint)py < 512u)
                {
                    BlitVramPixelToFramebuffer(px, py, r, g, b);
                }

                _trxX++;
                if (_trxX >= rrw) { _trxX = 0; _trxY++; }
            }
        }
        else if (dpsm == 2 || dpsm == 10) // PSMCT16 / PSMCT16S: 4 pixels per 64-bit word
        {
            for (int i = 0; i < 4; i++)
            {
                if (_trxY >= rrh) break;
                int px = dsax + _trxX;
                int py = dsay + _trxY;
                int addr = (dbp + (py * dbw + px) * 2) & (VramSizeBytes - 2);
                ushort p16 = (ushort)((val >> (i * 16)) & 0xFFFF);
                Vram[addr] = (byte)(p16 & 0xFF);
                Vram[addr + 1] = (byte)(p16 >> 8);

                if (scanToDisplay && (uint)px < 640u && (uint)py < 512u)
                {
                    byte r = (byte)(((p16 & 0x1F) * 255) / 31);
                    byte g = (byte)((((p16 >> 5) & 0x1F) * 255) / 31);
                    byte b = (byte)((((p16 >> 10) & 0x1F) * 255) / 31);
                    BlitVramPixelToFramebuffer(px, py, r, g, b);
                }

                _trxX++;
                if (_trxX >= rrw) { _trxX = 0; _trxY++; }
            }
        }
        else if (dpsm == 19) // PSMT8 (8-bit indexed): 8 pixels per 64-bit word
        {
            for (int i = 0; i < 8; i++)
            {
                if (_trxY >= rrh) break;
                int px = dsax + _trxX;
                int py = dsay + _trxY;
                int addr = (dbp + py * dbw + px) & (VramSizeBytes - 1);
                Vram[addr] = (byte)((val >> (i * 8)) & 0xFF);
                _trxX++;
                if (_trxX >= rrw) { _trxX = 0; _trxY++; }
            }
        }
    }

    private void BlitVramPixelToFramebuffer(int px, int py, byte r, byte g, byte b)
    {
        DrawCallCount++;
        lock (_fbLock)
        {
            for (int sy = 0; sy < _scale; sy++)
            {
                int y = py * _scale + sy;
                if ((uint)y >= (uint)_fbHeight) continue;
                for (int sx = 0; sx < _scale; sx++)
                {
                    int x = px * _scale + sx;
                    if ((uint)x >= (uint)_fbWidth) continue;
                    int idx = (y * _fbWidth + x) * 4;
                    _rgba[idx] = r;
                    _rgba[idx + 1] = g;
                    _rgba[idx + 2] = b;
                    _rgba[idx + 3] = 255;
                }
            }
        }
    }

    private void PushVertex(ulong xyzVal, bool hasFog, bool kick)
    {
        ulong modeWord = (PrModeCont & 1) != 0 ? Prim : PrMode;
        int ctxt = (int)((modeWord >> 9) & 1);
        ulong xyOff = ctxt == 0 ? XyOffset1 : XyOffset2;
        float offX = ((xyOff & 0xFFFF) / 16.0f);
        float offY = (((xyOff >> 32) & 0xFFFF) / 16.0f);

        float x = ((xyzVal & 0xFFFF) / 16.0f) - offX;
        float y = (((xyzVal >> 16) & 0xFFFF) / 16.0f) - offY;
        uint z = hasFog ? (uint)((xyzVal >> 32) & 0xFFFFFF) : (uint)((xyzVal >> 32) & 0xFFFFFFFF);
        byte fog = hasFog ? (byte)((xyzVal >> 56) & 0xFF) : (byte)((Fog >> 56) & 0xFF);

        float q = BitConverter.UInt32BitsToSingle((uint)((Rgbaq >> 32) & 0xFFFFFFFF));
        if (q == 0f || float.IsNaN(q)) q = 1f;

        var v = new GsVertex
        {
            X = x,
            Y = y,
            Z = z,
            R = (byte)(Rgbaq & 0xFF),
            G = (byte)((Rgbaq >> 8) & 0xFF),
            B = (byte)((Rgbaq >> 16) & 0xFF),
            A = (byte)((Rgbaq >> 24) & 0xFF),
            U = (Uv & 0x3FFF) / 16.0f,
            V = ((Uv >> 16) & 0x3FFF) / 16.0f,
            S = BitConverter.UInt32BitsToSingle((uint)(St & 0xFFFFFFFF)),
            T = BitConverter.UInt32BitsToSingle((uint)((St >> 32) & 0xFFFFFFFF)),
            Q = q,
            Fog = fog,
        };

        int primType = (int)(modeWord & 0x7);

        if (_vtxCount < 4)
        {
            _vtxQueue[_vtxCount++] = v;
        }
        else
        {
            _vtxQueue[0] = _vtxQueue[1];
            _vtxQueue[1] = _vtxQueue[2];
            _vtxQueue[2] = v;
        }

        if (!kick) return;

        switch (primType)
        {
            case 0: // Point
                RasterPoint(_vtxQueue[_vtxCount - 1], modeWord);
                _vtxCount = 0;
                break;
            case 1: // Line
                if (_vtxCount >= 2)
                {
                    RasterLine(_vtxQueue[0], _vtxQueue[1], modeWord);
                    _vtxCount = 0;
                }
                break;
            case 2: // LineStrip
                if (_vtxCount >= 2)
                {
                    RasterLine(_vtxQueue[0], _vtxQueue[1], modeWord);
                    _vtxQueue[0] = _vtxQueue[1];
                    _vtxCount = 1;
                }
                break;
            case 3: // Triangle
                if (_vtxCount >= 3)
                {
                    RasterTriangle(_vtxQueue[0], _vtxQueue[1], _vtxQueue[2], modeWord);
                    _vtxCount = 0;
                }
                break;
            case 4: // TriangleStrip
                if (_vtxCount >= 3)
                {
                    if ((_triStripParity & 1) == 0)
                        RasterTriangle(_vtxQueue[0], _vtxQueue[1], _vtxQueue[2], modeWord);
                    else
                        RasterTriangle(_vtxQueue[1], _vtxQueue[0], _vtxQueue[2], modeWord);
                    _triStripParity++;
                    _vtxQueue[0] = _vtxQueue[1];
                    _vtxQueue[1] = _vtxQueue[2];
                    _vtxCount = 2;
                }
                break;
            case 5: // TriangleFan
                if (_vtxCount >= 3)
                {
                    RasterTriangle(_vtxQueue[0], _vtxQueue[1], _vtxQueue[2], modeWord);
                    _vtxQueue[1] = _vtxQueue[2];
                    _vtxCount = 2;
                }
                break;
            case 6: // Sprite
                if (_vtxCount >= 2)
                {
                    RasterSprite(_vtxQueue[0], _vtxQueue[1], modeWord);
                    _vtxCount = 0;
                }
                break;
        }
    }

    private (int minX, int minY, int maxX, int maxY) GetScissorBounds(int ctxt)
    {
        ulong sc = ctxt == 0 ? Scissor1 : Scissor2;
        if (sc == 0) return (0, 0, _fbWidth - 1, _fbHeight - 1);
        int x0 = (int)(sc & 0x7FF) * _scale;
        int x1 = (int)((sc >> 16) & 0x7FF) * _scale;
        int y0 = (int)((sc >> 32) & 0x7FF) * _scale;
        int y1 = (int)((sc >> 48) & 0x7FF) * _scale;
        return (
            Math.Clamp(x0, 0, _fbWidth - 1),
            Math.Clamp(y0, 0, _fbHeight - 1),
            Math.Clamp(x1, 0, _fbWidth - 1),
            Math.Clamp(y1, 0, _fbHeight - 1)
        );
    }

    private void PlotPixelUnlocked(int x, int y, uint z, byte r, byte g, byte b, byte a, bool useAlpha, bool useZTest, bool zWrite)
    {
        if ((uint)x >= (uint)_fbWidth || (uint)y >= (uint)_fbHeight) return;
        int idx = y * _fbWidth + x;

        if (useZTest && z > _zbuf[idx]) return;
        if (zWrite) _zbuf[idx] = z;

        int p = idx * 4;
        if (useAlpha && a < 128)
        {
            // PS2 GS standard alpha scale: 0..128 (0x80 = 100%)
            float srcAlpha = Math.Clamp(a / 128.0f, 0f, 1f);
            float invAlpha = 1f - srcAlpha;
            _rgba[p] = (byte)Math.Clamp(r * srcAlpha + _rgba[p] * invAlpha, 0, 255);
            _rgba[p + 1] = (byte)Math.Clamp(g * srcAlpha + _rgba[p + 1] * invAlpha, 0, 255);
            _rgba[p + 2] = (byte)Math.Clamp(b * srcAlpha + _rgba[p + 2] * invAlpha, 0, 255);
            _rgba[p + 3] = 255;
        }
        else
        {
            _rgba[p] = r;
            _rgba[p + 1] = g;
            _rgba[p + 2] = b;
            _rgba[p + 3] = 255;
        }
        PixelsShaded++;
    }

    private (byte r, byte g, byte b, byte a) SampleTexture(ulong tex0, float u, float v)
    {
        int tbp = (int)(tex0 & 0x3FFF) * 256;
        int tbw = Math.Max(1, (int)((tex0 >> 14) & 0x3F) * 64);
        int psm = (int)((tex0 >> 20) & 0x3F);
        int tw = 1 << Math.Clamp((int)((tex0 >> 26) & 0xF), 0, 10);
        int th = 1 << Math.Clamp((int)((tex0 >> 30) & 0xF), 0, 10);
        int cbp = (int)((tex0 >> 37) & 0x3FFF) * 256;
        int cpsm = (int)((tex0 >> 51) & 0xF);

        int tx = Math.Clamp((int)u & (tw - 1), 0, tw - 1);
        int ty = Math.Clamp((int)v & (th - 1), 0, th - 1);

        if (psm == 0) // PSMCT32
        {
            int addr = (tbp + (ty * tbw + tx) * 4) & (VramSizeBytes - 4);
            return (Vram[addr], Vram[addr + 1], Vram[addr + 2], Vram[addr + 3]);
        }
        if (psm == 1) // PSMCT24
        {
            int addr = (tbp + (ty * tbw + tx) * 4) & (VramSizeBytes - 4);
            return (Vram[addr], Vram[addr + 1], Vram[addr + 2], 128);
        }
        if (psm == 2 || psm == 10) // PSMCT16
        {
            int addr = (tbp + (ty * tbw + tx) * 2) & (VramSizeBytes - 2);
            ushort p16 = (ushort)(Vram[addr] | (Vram[addr + 1] << 8));
            return Decode16(p16);
        }
        if (psm == 19) // PSMT8 (8-bit CLUT)
        {
            byte idx = Vram[(tbp + ty * tbw + tx) & (VramSizeBytes - 1)];
            return SampleClut(cbp, cpsm, idx);
        }
        if (psm == 20) // PSMT4 (4-bit CLUT)
        {
            int byteAddr = (tbp + (ty * tbw + tx) / 2) & (VramSizeBytes - 1);
            byte raw = Vram[byteAddr];
            int idx = ((tx & 1) == 0) ? (raw & 0xF) : (raw >> 4);
            return SampleClut(cbp, cpsm, idx);
        }
        return (255, 255, 255, 128);
    }

    private static (byte r, byte g, byte b, byte a) Decode16(ushort p16)
    {
        byte r = (byte)(((p16 & 0x1F) * 255) / 31);
        byte g = (byte)((((p16 >> 5) & 0x1F) * 255) / 31);
        byte b = (byte)((((p16 >> 10) & 0x1F) * 255) / 31);
        byte a = (byte)((p16 & 0x8000) != 0 ? 128 : 0);
        return (r, g, b, a);
    }

    private (byte r, byte g, byte b, byte a) SampleClut(int cbp, int cpsm, int idx)
    {
        if (cpsm == 0) // PSMCT32 palette
        {
            int addr = (cbp + idx * 4) & (VramSizeBytes - 4);
            return (Vram[addr], Vram[addr + 1], Vram[addr + 2], Vram[addr + 3]);
        }
        int addr16 = (cbp + idx * 2) & (VramSizeBytes - 2);
        ushort p16 = (ushort)(Vram[addr16] | (Vram[addr16 + 1] << 8));
        return Decode16(p16);
    }

    private void RasterPoint(GsVertex v, ulong modeWord)
    {
        DrawCallCount++;
        PrimitivesDrawn++;
        int ctxt = (int)((modeWord >> 9) & 1);
        bool abe = ((modeWord >> 6) & 1) != 0;
        var (minX, minY, maxX, maxY) = GetScissorBounds(ctxt);
        int px = (int)MathF.Round(v.X * _scale);
        int py = (int)MathF.Round(v.Y * _scale);
        lock (_fbLock)
        {
            for (int dy = 0; dy < _scale; dy++)
            {
                for (int dx = 0; dx < _scale; dx++)
                {
                    int x = px + dx;
                    int y = py + dy;
                    if (x >= minX && x <= maxX && y >= minY && y <= maxY)
                        PlotPixelUnlocked(x, y, v.Z, v.R, v.G, v.B, v.A, abe, false, false);
                }
            }
        }
    }

    private void RasterLine(GsVertex v0, GsVertex v1, ulong modeWord)
    {
        DrawCallCount++;
        PrimitivesDrawn++;
        int ctxt = (int)((modeWord >> 9) & 1);
        bool iip = ((modeWord >> 3) & 1) != 0;
        bool abe = ((modeWord >> 6) & 1) != 0;
        var (minX, minY, maxX, maxY) = GetScissorBounds(ctxt);

        float x0 = v0.X * _scale, y0 = v0.Y * _scale;
        float x1 = v1.X * _scale, y1 = v1.Y * _scale;
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0))));

        lock (_fbLock)
        {
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                int x = (int)MathF.Round(x0 + (x1 - x0) * t);
                int y = (int)MathF.Round(y0 + (y1 - y0) * t);
                if (x < minX || x > maxX || y < minY || y > maxY) continue;
                byte r = iip ? (byte)(v0.R + (v1.R - v0.R) * t) : v1.R;
                byte g = iip ? (byte)(v0.G + (v1.G - v0.G) * t) : v1.G;
                byte b = iip ? (byte)(v0.B + (v1.B - v0.B) * t) : v1.B;
                byte a = iip ? (byte)(v0.A + (v1.A - v0.A) * t) : v1.A;
                uint z = (uint)(v0.Z + ((double)v1.Z - v0.Z) * t);
                PlotPixelUnlocked(x, y, z, r, g, b, a, abe, false, false);
            }
        }
    }

    private void RasterSprite(GsVertex v0, GsVertex v1, ulong modeWord)
    {
        DrawCallCount++;
        PrimitivesDrawn++;
        int ctxt = (int)((modeWord >> 9) & 1);
        bool tme = ((modeWord >> 4) & 1) != 0;
        bool fst = ((modeWord >> 8) & 1) != 0;
        bool abe = ((modeWord >> 6) & 1) != 0;
        ulong tex0 = ctxt == 0 ? Tex0_1 : Tex0_2;
        int tw = 1 << Math.Clamp((int)((tex0 >> 26) & 0xF), 0, 10);
        int th = 1 << Math.Clamp((int)((tex0 >> 30) & 0xF), 0, 10);

        var (sMinX, sMinY, sMaxX, sMaxY) = GetScissorBounds(ctxt);
        int x0 = (int)MathF.Floor(MathF.Min(v0.X, v1.X) * _scale);
        int x1 = (int)MathF.Ceiling(MathF.Max(v0.X, v1.X) * _scale);
        int y0 = (int)MathF.Floor(MathF.Min(v0.Y, v1.Y) * _scale);
        int y1 = (int)MathF.Ceiling(MathF.Max(v0.Y, v1.Y) * _scale);

        int rx0 = Math.Max(x0, sMinX);
        int rx1 = Math.Min(x1 - 1, sMaxX);
        int ry0 = Math.Max(y0, sMinY);
        int ry1 = Math.Min(y1 - 1, sMaxY);
        if (rx0 > rx1 || ry0 > ry1) return;

        float spanX = Math.Max(1f, x1 - x0);
        float spanY = Math.Max(1f, y1 - y0);

        lock (_fbLock)
        {
            for (int y = ry0; y <= ry1; y++)
            {
                float fy = (y - y0) / spanY;
                for (int x = rx0; x <= rx1; x++)
                {
                    byte r = v1.R, g = v1.G, b = v1.B, a = v1.A;
                    if (tme)
                    {
                        float fx = (x - x0) / spanX;
                        float u = fst ? v0.U + (v1.U - v0.U) * fx : (v0.S + (v1.S - v0.S) * fx) * tw;
                        float v = fst ? v0.V + (v1.V - v0.V) * fy : (v0.T + (v1.T - v0.T) * fy) * th;
                        var tex = SampleTexture(tex0, u, v);
                        r = (byte)Math.Min(255, (r * tex.r) >> 7);
                        g = (byte)Math.Min(255, (g * tex.g) >> 7);
                        b = (byte)Math.Min(255, (b * tex.b) >> 7);
                        a = tex.a;
                    }
                    PlotPixelUnlocked(x, y, v1.Z, r, g, b, a, abe, false, false);
                }
            }
        }
    }

    private void RasterTriangle(GsVertex v0, GsVertex v1, GsVertex v2, ulong modeWord)
    {
        DrawCallCount++;
        PrimitivesDrawn++;
        int ctxt = (int)((modeWord >> 9) & 1);
        bool iip = ((modeWord >> 3) & 1) != 0;
        bool tme = ((modeWord >> 4) & 1) != 0;
        bool abe = ((modeWord >> 6) & 1) != 0;
        bool fst = ((modeWord >> 8) & 1) != 0;

        ulong testReg = ctxt == 0 ? Test1 : Test2;
        bool zte = ((testReg >> 16) & 1) != 0;
        int ztst = (int)((testReg >> 17) & 3);
        bool useZTest = zte && ztst >= 2;
        ulong zbufReg = ctxt == 0 ? Zbuf1 : Zbuf2;
        bool zWrite = ((zbufReg >> 32) & 1) == 0 && zte;

        ulong tex0 = ctxt == 0 ? Tex0_1 : Tex0_2;
        int tw = 1 << Math.Clamp((int)((tex0 >> 26) & 0xF), 0, 10);
        int th = 1 << Math.Clamp((int)((tex0 >> 30) & 0xF), 0, 10);

        float x0 = v0.X * _scale, y0 = v0.Y * _scale;
        float x1 = v1.X * _scale, y1 = v1.Y * _scale;
        float x2 = v2.X * _scale, y2 = v2.Y * _scale;

        float area = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0);
        if (MathF.Abs(area) < 0.001f) return;

        var (sMinX, sMinY, sMaxX, sMaxY) = GetScissorBounds(ctxt);
        int minX = Math.Max((int)MathF.Floor(MathF.Min(x0, MathF.Min(x1, x2))), sMinX);
        int maxX = Math.Min((int)MathF.Ceiling(MathF.Max(x0, MathF.Max(x1, x2))), sMaxX);
        int minY = Math.Max((int)MathF.Floor(MathF.Min(y0, MathF.Min(y1, y2))), sMinY);
        int maxY = Math.Min((int)MathF.Ceiling(MathF.Max(y0, MathF.Max(y1, y2))), sMaxY);
        if (minX > maxX || minY > maxY) return;

        float invArea = 1.0f / area;

        lock (_fbLock)
        {
            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f;
                    float w0 = ((x1 - px) * (y2 - py) - (y1 - py) * (x2 - px)) * invArea;
                    float w1 = ((x2 - px) * (y0 - py) - (y2 - py) * (x0 - px)) * invArea;
                    float w2 = 1.0f - w0 - w1;
                    if (w0 < 0f || w1 < 0f || w2 < 0f) continue;

                    byte r, g, b, a;
                    if (iip)
                    {
                        r = (byte)Math.Clamp(w0 * v0.R + w1 * v1.R + w2 * v2.R, 0, 255);
                        g = (byte)Math.Clamp(w0 * v0.G + w1 * v1.G + w2 * v2.G, 0, 255);
                        b = (byte)Math.Clamp(w0 * v0.B + w1 * v1.B + w2 * v2.B, 0, 255);
                        a = (byte)Math.Clamp(w0 * v0.A + w1 * v1.A + w2 * v2.A, 0, 255);
                    }
                    else
                    {
                        r = v2.R; g = v2.G; b = v2.B; a = v2.A;
                    }

                    if (tme)
                    {
                        float u = fst ? (w0 * v0.U + w1 * v1.U + w2 * v2.U) : (w0 * v0.S + w1 * v1.S + w2 * v2.S) * tw;
                        float v = fst ? (w0 * v0.V + w1 * v1.V + w2 * v2.V) : (w0 * v0.T + w1 * v1.T + w2 * v2.T) * th;
                        var tex = SampleTexture(tex0, u, v);
                        r = (byte)Math.Min(255, (r * tex.r) >> 7);
                        g = (byte)Math.Min(255, (g * tex.g) >> 7);
                        b = (byte)Math.Min(255, (b * tex.b) >> 7);
                        a = tex.a;
                    }

                    uint z = (uint)Math.Clamp(w0 * v0.Z + w1 * v1.Z + w2 * v2.Z, 0, uint.MaxValue);
                    PlotPixelUnlocked(x, y, z, r, g, b, a, abe, useZTest, zWrite);
                }
            }
        }
    }
    
    /// <summary>
    /// Releases resources used by the renderer.
    /// </summary>
    public void Dispose()
    {
        try { _gpuRenderer?.Dispose(); } catch { }
        _gpuRenderer = null;
    }
}
