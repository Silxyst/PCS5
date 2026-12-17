namespace PCS5.Core;

public interface IEmulatorEngine
{
    void Configure(string saveStatesDir, int upscale, bool frameLimiter, double speedMultiplier = 1.0, string? renderer = "Software");
    (bool ok, string error) BootBuiltinDemo();
    (bool ok, string error) BootElf(string path, string? title = null, string? serial = null);
    (bool ok, string error) BootIso(string path, string? forcedSerial = null, string? title = null);
    (bool ok, string error) BootBios(string path);
    void Pause();
    void Resume();
    void Reset();
    void Stop();
    TelemetrySnapshot GetTelemetrySnapshot();
    (int Width, int Height, byte[] Rgba) SnapshotFramebuffer();
    byte[] ExportPng();
    void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry);
    string GetSaveStatePath(int slot, string? serialOverride = null);
    (bool ok, string path, string error) SaveState(int slot);
    (bool ok, string error) LoadState(int slot);
    bool IsRunning { get; }
    bool IsPaused { get; }
    string ActiveTitle { get; }
    string ActiveSerial { get; }
    string ActivePath { get; }
}
