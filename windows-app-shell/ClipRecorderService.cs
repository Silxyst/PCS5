// language: C#, file: windows-app-shell/ClipRecorderService.cs, target: PCS5 30-Second Rolling Clip Recorder (PS5 Create / Share Button -> H.264 MP4)
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PCS5;

public sealed class ClipRecorderService : IDisposable
{
    private const int TargetWidth = 1280;
    private const int TargetHeight = 720;
    private const int TargetFps = 15;
    private const int MaxBufferSeconds = 30;
    private const int MaxFrames = TargetFps * MaxBufferSeconds; // 450 frames (~18 MB RAM as JPEG)

    private readonly object _bufGate = new();
    private readonly Queue<byte[]> _ring = new(MaxFrames + 2);
    private readonly Func<Rectangle?> _captureRectProvider;
    private CancellationTokenSource? _cts;
    private volatile bool _enabled = true;
    private volatile bool _capturing;
    private volatile bool _saving;
    private volatile bool _disposed;
    private readonly ImageCodecInfo? _jpegCodec;
    private readonly EncoderParameters _jpegParams;
    private readonly object _captureBmpGate = new();
    private Bitmap? _srcBmp;
    private readonly Bitmap _scaledBmp = new(TargetWidth, TargetHeight, PixelFormat.Format32bppRgb);
    private readonly MemoryStream _frameMs = new(64 * 1024);

    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    public ClipRecorderService(Func<Rectangle?> captureRectProvider)
    {
        _captureRectProvider = captureRectProvider;
        _jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
        _jpegParams = new EncoderParameters(1);
        _jpegParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
    }

    public void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => CaptureLoopAsync(_cts.Token));
    }

    public object GetStatus()
    {
        int count;
        lock (_bufGate) count = _ring.Count;
        return new
        {
            enabled = _enabled,
            capturing = _capturing,
            saving = _saving,
            bufferedSeconds = Math.Round(count / (double)TargetFps, 1),
            maxSeconds = MaxBufferSeconds,
            fps = TargetFps,
        };
    }

    public void ClearBuffer()
    {
        lock (_bufGate) _ring.Clear();
    }

    private async Task CaptureLoopAsync(CancellationToken ct)
    {
        int frameDelayMs = 1000 / TargetFps;
        while (!ct.IsCancellationRequested)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                if (_enabled && !_saving)
                {
                    Rectangle? rect = _captureRectProvider();
                    if (rect.HasValue && rect.Value.Width >= 160 && rect.Value.Height >= 120)
                    {
                        _capturing = true;
                        byte[]? jpeg = CaptureRectAsJpeg(rect.Value);
                        if (jpeg != null)
                        {
                            lock (_bufGate)
                            {
                                _ring.Enqueue(jpeg);
                                while (_ring.Count > MaxFrames) _ring.Dequeue();
                            }
                        }
                    }
                    else
                    {
                        _capturing = false;
                    }
                }
            }
            catch
            {
                _capturing = false;
            }

            int sleep = Math.Max(10, frameDelayMs - (int)sw.ElapsedMilliseconds);
            try { await Task.Delay(sleep, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private byte[]? CaptureRectAsJpeg(Rectangle srcRect)
    {
        lock (_captureBmpGate)
        {
            if (_disposed) return null;
            if (_srcBmp == null || _srcBmp.Width != srcRect.Width || _srcBmp.Height != srcRect.Height)
            {
                _srcBmp?.Dispose();
                _srcBmp = new Bitmap(srcRect.Width, srcRect.Height, PixelFormat.Format32bppRgb);
            }

            using (var g = Graphics.FromImage(_srcBmp))
            {
                g.CopyFromScreen(srcRect.Location, Point.Empty, srcRect.Size, CopyPixelOperation.SourceCopy);
            }

            using (var g = Graphics.FromImage(_scaledBmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.DrawImage(_srcBmp, 0, 0, TargetWidth, TargetHeight);
            }

            _frameMs.SetLength(0);
            if (_jpegCodec != null)
                _scaledBmp.Save(_frameMs, _jpegCodec, _jpegParams);
            else
                _scaledBmp.Save(_frameMs, ImageFormat.Jpeg);
            return _frameMs.ToArray();
        }
    }

    public async Task<object> SaveLast30SecondsClipAsync(string videosDir, string serial)
    {
        if (_saving) return new { ok = false, error = "Já existe um clipe sendo salvo..." };
        _saving = true;
        try
        {
            byte[][] frames;
            lock (_bufGate)
            {
                frames = _ring.ToArray();
            }

            // If buffer has < 2 frames (e.g. user clicked Create right after opening), capture 1 immediate frame
            if (frames.Length == 0)
            {
                Rectangle? rect = _captureRectProvider();
                if (rect.HasValue && rect.Value.Width >= 160 && rect.Value.Height >= 120)
                {
                    byte[]? single = CaptureRectAsJpeg(rect.Value);
                    if (single != null) frames = Enumerable.Repeat(single, TargetFps * 2).ToArray();
                }
            }

            if (frames.Length == 0)
                return new { ok = false, error = "Nenhum vídeo no buffer ainda. Inicie um jogo e jogue alguns segundos!" };

            Directory.CreateDirectory(videosDir);
            string rawSerial = string.IsNullOrWhiteSpace(serial) ? "PCS5" : serial.Trim();
            string cleanSerial = string.Concat(rawSerial.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            if (string.IsNullOrWhiteSpace(cleanSerial)) cleanSerial = "PCS5";
            string fileName = $"{cleanSerial}_clip_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
            string outPath = Path.Combine(videosDir, fileName);

            await Task.Run(() => MediaFoundationMp4Writer.EncodeJpegFramesToMp4(outPath, frames, TargetWidth, TargetHeight, TargetFps));

            double duration = Math.Round(frames.Length / (double)TargetFps, 1);
            double sizeMb = File.Exists(outPath) ? Math.Round(new FileInfo(outPath).Length / (1024.0 * 1024.0), 2) : 0;
            return new
            {
                ok = true,
                fileName,
                filePath = outPath,
                durationSec = duration,
                frameCount = frames.Length,
                sizeMB = sizeMb,
            };
        }
        catch (Exception ex)
        {
            return new { ok = false, error = $"Falha ao gravar clipe MP4: {ex.Message}" };
        }
        finally
        {
            _saving = false;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        try { _cts?.Cancel(); } catch { }
        try { _cts?.Dispose(); } catch { }
        lock (_captureBmpGate)
        {
            try { _jpegParams.Dispose(); } catch { }
            try { _srcBmp?.Dispose(); } catch { }
            _srcBmp = null;
            try { _scaledBmp.Dispose(); } catch { }
            try { _frameMs.Dispose(); } catch { }
        }
    }
}

/// <summary>
/// Native Windows Media Foundation H.264 MP4 SinkWriter — zero external dependencies,
/// produces standard H.264 .mp4 files directly playable in HTML5 &lt;video&gt;, Windows &amp; Discord.
/// </summary>
internal static class MediaFoundationMp4Writer
{
    private const uint MF_VERSION = 0x00020070;
    private const uint MFSTARTUP_NOSOCKET = 1;

    private static readonly Guid MF_MT_MAJOR_TYPE = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid MF_MT_SUBTYPE = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    private static readonly Guid MF_MT_AVG_BITRATE = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    private static readonly Guid MF_MT_INTERLACE_MODE = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    private static readonly Guid MF_MT_FRAME_SIZE = new("1652c33d-d6b2-4012-b834-72030849a37d");
    private static readonly Guid MF_MT_FRAME_RATE = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    private static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");

    private static readonly Guid MFMediaType_Video = new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_H264 = new("34363248-0000-0010-8000-00AA00389B71");
    private static readonly Guid MFVideoFormat_RGB32 = new("00000016-0000-0010-8000-00AA00389B71");

    public static void EncodeJpegFramesToMp4(string outputPath, byte[][] jpegFrames, int width, int height, int fps)
    {
        int hr = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);

        IMFSinkWriter? writer = null;
        IMFMediaType? outType = null;
        IMFMediaType? inType = null;
        try
        {
            hr = MFCreateSinkWriterFromURL(outputPath, IntPtr.Zero, IntPtr.Zero, out writer);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            // Configure H.264 Output Stream
            Marshal.ThrowExceptionForHR(MFCreateMediaType(out outType));
            Marshal.ThrowExceptionForHR(outType.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
            Marshal.ThrowExceptionForHR(outType.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_H264));
            Marshal.ThrowExceptionForHR(outType.SetUINT32(MF_MT_AVG_BITRATE, 4_500_000));
            Marshal.ThrowExceptionForHR(outType.SetUINT32(MF_MT_INTERLACE_MODE, 2)); // Progressive
            Marshal.ThrowExceptionForHR(outType.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)width, (uint)height)));
            Marshal.ThrowExceptionForHR(outType.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)fps, 1)));
            Marshal.ThrowExceptionForHR(outType.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1, 1)));

            Marshal.ThrowExceptionForHR(writer.AddStream(outType, out uint streamIndex));

            // Configure RGB32 Input Stream (top-down / bottom-up handled via FlipY)
            Marshal.ThrowExceptionForHR(MFCreateMediaType(out inType));
            Marshal.ThrowExceptionForHR(inType.SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
            Marshal.ThrowExceptionForHR(inType.SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32));
            Marshal.ThrowExceptionForHR(inType.SetUINT32(MF_MT_INTERLACE_MODE, 2));
            Marshal.ThrowExceptionForHR(inType.SetUINT64(MF_MT_FRAME_SIZE, PackUInt64((uint)width, (uint)height)));
            Marshal.ThrowExceptionForHR(inType.SetUINT64(MF_MT_FRAME_RATE, PackUInt64((uint)fps, 1)));
            Marshal.ThrowExceptionForHR(inType.SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, PackUInt64(1, 1)));

            Marshal.ThrowExceptionForHR(writer.SetInputMediaType(streamIndex, inType, IntPtr.Zero));
            Marshal.ThrowExceptionForHR(writer.BeginWriting());

            long frameDuration = 10_000_000L / fps; // 100-ns units
            long timestamp = 0;
            uint cbFrame = (uint)(width * height * 4);
            byte[] rowBuf = new byte[width * 4];

            foreach (var jpg in jpegFrames)
            {
                using var ms = new MemoryStream(jpg);
                using var bmp = new Bitmap(ms);
                bmp.RotateFlip(RotateFlipType.RotateNoneFlipY); // MF RGB32 expects bottom-up DIB

                var bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                IMFMediaBuffer? buffer = null;
                IMFSample? sample = null;
                try
                {
                    Marshal.ThrowExceptionForHR(MFCreateMemoryBuffer(cbFrame, out buffer));
                    Marshal.ThrowExceptionForHR(buffer.Lock(out IntPtr dstPtr, out _, out _));
                    try
                    {
                        int stride = width * 4;
                        for (int y = 0; y < height; y++)
                        {
                            Marshal.Copy(IntPtr.Add(bd.Scan0, y * bd.Stride), rowBuf, 0, stride);
                            Marshal.Copy(rowBuf, 0, IntPtr.Add(dstPtr, y * stride), stride);
                        }
                    }
                    finally
                    {
                        buffer.Unlock();
                    }
                    Marshal.ThrowExceptionForHR(buffer.SetCurrentLength(cbFrame));
                    Marshal.ThrowExceptionForHR(MFCreateSample(out sample));
                    Marshal.ThrowExceptionForHR(sample.AddBuffer(buffer));
                    Marshal.ThrowExceptionForHR(sample.SetSampleTime(timestamp));
                    Marshal.ThrowExceptionForHR(sample.SetSampleDuration(frameDuration));
                    Marshal.ThrowExceptionForHR(writer.WriteSample(streamIndex, sample));
                    timestamp += frameDuration;
                }
                finally
                {
                    bmp.UnlockBits(bd);
                    if (sample != null) Marshal.ReleaseComObject(sample);
                    if (buffer != null) Marshal.ReleaseComObject(buffer);
                }
            }

            Marshal.ThrowExceptionForHR(writer.FinalizeWriting());
        }
        finally
        {
            if (inType != null) Marshal.ReleaseComObject(inType);
            if (outType != null) Marshal.ReleaseComObject(outType);
            if (writer != null) Marshal.ReleaseComObject(writer);
            MFShutdown();
        }
    }

    private static ulong PackUInt64(uint high, uint low) => ((ulong)high << 32) | low;

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IMFMediaType ppMFType);
    [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint cbMaxLength, out IMFMediaBuffer ppBuffer);
    [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IMFSample ppIMFSample);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
    private static extern int MFCreateSinkWriterFromURL(string pwszOutputURL, IntPtr pByteStream, IntPtr pAttributes, out IMFSinkWriter ppSinkWriter);

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFAttributes
    {
        [PreserveSig] int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] int GetString(in Guid guidKey, [Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] int DeleteItem(in Guid guidKey);
        [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] int LockStore();
        [PreserveSig] int UnlockStore();
        [PreserveSig] int GetCount(out uint pcItems);
        [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] int CopyAllItems(IMFAttributes pDest);
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFMediaType : IMFAttributes
    {
        [PreserveSig] new int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] new int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] new int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] new int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] new int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] new int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] new int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] new int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] new int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] new int GetString(in Guid guidKey, [Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] new int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] new int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] new int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] new int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] new int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] new int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] new int DeleteItem(in Guid guidKey);
        [PreserveSig] new int DeleteAllItems();
        [PreserveSig] new int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] new int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] new int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] new int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] new int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] new int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] new int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] new int LockStore();
        [PreserveSig] new int UnlockStore();
        [PreserveSig] new int GetCount(out uint pcItems);
        [PreserveSig] new int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] new int CopyAllItems(IMFAttributes pDest);
    }

    [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFMediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
        [PreserveSig] int Unlock();
        [PreserveSig] int GetCurrentLength(out uint pcbCurrentLength);
        [PreserveSig] int SetCurrentLength(uint cbCurrentLength);
        [PreserveSig] int GetMaxLength(out uint pcbMaxLength);
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSample : IMFAttributes
    {
        [PreserveSig] new int GetItem(in Guid guidKey, IntPtr pValue);
        [PreserveSig] new int GetItemType(in Guid guidKey, out int pType);
        [PreserveSig] new int CompareItem(in Guid guidKey, IntPtr value, out bool pbResult);
        [PreserveSig] new int Compare(IMFAttributes pTheirs, int matchType, out bool pbResult);
        [PreserveSig] new int GetUINT32(in Guid guidKey, out uint punValue);
        [PreserveSig] new int GetUINT64(in Guid guidKey, out ulong punValue);
        [PreserveSig] new int GetDouble(in Guid guidKey, out double pfValue);
        [PreserveSig] new int GetGUID(in Guid guidKey, out Guid pguidValue);
        [PreserveSig] new int GetStringLength(in Guid guidKey, out uint pcchLength);
        [PreserveSig] new int GetString(in Guid guidKey, [Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pwszValue, uint cchBufSize, out uint pcchLength);
        [PreserveSig] new int GetAllocatedString(in Guid guidKey, out IntPtr ppwszValue, out uint pcchLength);
        [PreserveSig] new int GetBlobSize(in Guid guidKey, out uint pcbBlobSize);
        [PreserveSig] new int GetBlob(in Guid guidKey, [Out] byte[] pBuf, uint cbBufSize, out uint pcbBlobSize);
        [PreserveSig] new int GetAllocatedBlob(in Guid guidKey, out IntPtr ppBuf, out uint pcbSize);
        [PreserveSig] new int GetUnknown(in Guid guidKey, in Guid riid, out IntPtr ppv);
        [PreserveSig] new int SetItem(in Guid guidKey, IntPtr value);
        [PreserveSig] new int DeleteItem(in Guid guidKey);
        [PreserveSig] new int DeleteAllItems();
        [PreserveSig] new int SetUINT32(in Guid guidKey, uint unValue);
        [PreserveSig] new int SetUINT64(in Guid guidKey, ulong unValue);
        [PreserveSig] new int SetDouble(in Guid guidKey, double fValue);
        [PreserveSig] new int SetGUID(in Guid guidKey, in Guid guidValue);
        [PreserveSig] new int SetString(in Guid guidKey, [MarshalAs(UnmanagedType.LPWStr)] string wszValue);
        [PreserveSig] new int SetBlob(in Guid guidKey, byte[] pBuf, uint cbBufSize);
        [PreserveSig] new int SetUnknown(in Guid guidKey, [MarshalAs(UnmanagedType.IUnknown)] object pUnknown);
        [PreserveSig] new int LockStore();
        [PreserveSig] new int UnlockStore();
        [PreserveSig] new int GetCount(out uint pcItems);
        [PreserveSig] new int GetItemByIndex(uint unIndex, out Guid pguidKey, IntPtr pValue);
        [PreserveSig] new int CopyAllItems(IMFAttributes pDest);
        [PreserveSig] int GetSampleFlags(out uint pdwSampleFlags);
        [PreserveSig] int SetSampleFlags(uint dwSampleFlags);
        [PreserveSig] int GetSampleTime(out long phnsSampleTime);
        [PreserveSig] int SetSampleTime(long hnsSampleTime);
        [PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
        [PreserveSig] int SetSampleDuration(long hnsSampleDuration);
        [PreserveSig] int GetBufferCount(out uint pdwBufferCount);
        [PreserveSig] int GetBufferByIndex(uint dwIndex, out IMFMediaBuffer ppBuffer);
        [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
        [PreserveSig] int AddBuffer(IMFMediaBuffer pBuffer);
        [PreserveSig] int RemoveBufferByIndex(uint dwIndex);
        [PreserveSig] int RemoveAllBuffers();
        [PreserveSig] int GetTotalLength(out uint pcbTotalLength);
        [PreserveSig] int CopyToBuffer(IMFMediaBuffer pBuffer);
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMFSinkWriter
    {
        [PreserveSig] int AddStream(IMFMediaType pTargetMediaType, out uint pdwStreamIndex);
        [PreserveSig] int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IntPtr pEncodingParameters);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(uint dwStreamIndex, IMFSample pSample);
        [PreserveSig] int SendStreamTick(uint dwStreamIndex, long llTimestamp);
        [PreserveSig] int PlaceMarker(uint dwStreamIndex, IntPtr pvContext);
        [PreserveSig] int NotifyEndOfSegment(uint dwStreamIndex);
        [PreserveSig] int Flush(uint dwStreamIndex);
        [PreserveSig] int FinalizeWriting();
        [PreserveSig] int GetServiceForStream(uint dwStreamIndex, in Guid guidService, in Guid riid, out IntPtr ppvObject);
        [PreserveSig] int GetStatistics(uint dwStreamIndex, IntPtr pStats);
    }
}
