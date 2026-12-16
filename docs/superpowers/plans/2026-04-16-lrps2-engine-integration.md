# LRPS2 (PCSX2) Engine Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Embed the PCSX2/libretro core (`pcsx2_libretro.dll`, LRPS2) as an in-process engine inside PCS5 so real PS2 ISOs/ELFs/BIOS boot inside the existing PCS5 UI, with no external emulator process.

**Architecture:** Add a small `IEmulatorEngine` abstraction over the surface PCS5Server already uses. Make `PS2System` implement it (demo/native path unchanged). Add `pcs5-core/Libretro/` (`LibretroNative` P/Invoke, `LibretroCore` callback host, `Lrps2Engine` facade running `retro_run` on a dedicated thread, producing RGBA frames). `PCS5Server` routes demo->native, real games->LRPS2 when the DLL is present, with clear errors when DLL/BIOS is missing.

**Tech Stack:** C# / .NET 10 (`net10.0-windows`), WinForms+WebView2 shell, P/Invoke (`CallingConvention.Cdecl`), libretro C ABI (LRPS2 `pcsx2_libretro.dll`), existing PCS5 HTTP server + web UI.

**Spec:** `docs/specs/2026-04-16-lrps2-engine-integration-design.md`

## Global Constraints

- No external emulator process/window (no RetroArch/PCSX2 launch). Engine runs in-process inside PCS5.
- PCS5 UI/experience remains ours; LRPS2 is an internal motor, not the product identity.
- Do not break the native demo/ELF path (`PS2System` + `--selftest`).
- libretro callbacks/delegates must be kept alive (stored in fields) to prevent GC.
- All `retro_*` calls happen on a single dedicated emulation thread (except init/load done under the same serialized lifecycle). Frame buffer swap uses a short lock.
- BIOS source confirmed by user: `C:\Users\fabya\Downloads\BIOS PS2` (`ps2-0200a-20040614-100909.bin`, 4MB). LRPS2 system dir must resolve to `<data>/libretro/system/pcsx2/bios/`.
- Native DLL expected at `pcs5-core/native/win-x64/pcsx2_libretro.dll` (gitignored); fetch via `scripts/fetch-lrps2.ps1`.
- License: LRPS2/PCSX2 is GPLv3; document this (do not present as proprietary clean-room engine).
- Pixel format: request `RETRO_PIXEL_FORMAT_XRGB8888` (1) and convert to RGBA for the existing `/api/emu/frame` endpoint.

## Review Focus

- `retro_load_game` / frame callbacks called from wrong thread or re-entered concurrently -> crash or corrupted frame; expect serialized single-thread core access.
- BIOS missing or not placed at `<system>/pcsx2/bios/` -> load fails; expect a clear error naming the missing BIOS/path, no crash.
- `pcsx2_libretro.dll` missing -> launch real game; expect clear error telling user to run `scripts/fetch-lrps2.ps1`, demo still works.
- Delegate GC / wrong P/Invoke signature (cdecl/struct layout) -> access violation; expect delegates stored as fields and smoke test that loads DLL + reads system info.
- XRGB8888->RGBA conversion / pitch handling wrong -> garbled colors or stride corruption; expect per-pixel conversion using `pitch` bytes per row.

---

### Task 1: Engine abstraction (no behavior change)

**Files:**
- Create: `pcs5-core/IEmulatorEngine.cs`
- Modify: `pcs5-core/PS2System.cs`
- Modify: `windows-app-shell/PCS5Server.cs`
- Modify: `windows-app-shell/Program.cs`

**Interfaces:**
- Produces: `PCS5.Core.IEmulatorEngine` with:
  - `void Configure(string saveStatesDir, int upscale, bool frameLimiter, double speedMultiplier = 1.0);`
  - `(bool ok, string error) BootBuiltinDemo();`
  - `(bool ok, string error) BootElf(string path, string? title = null, string? serial = null);`
  - `(bool ok, string error) BootIso(string path, string? forcedSerial = null, string? title = null);`
  - `(bool ok, string error) BootBios(string path);`
  - `void Pause(); void Resume(); void Reset(); void Stop();`
  - `TelemetrySnapshot GetTelemetrySnapshot();`
  - `(int Width, int Height, byte[] Rgba) SnapshotFramebuffer();`
  - `byte[] ExportPng();`
  - `void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry);`
  - `string GetSaveStatePath(int slot, string? serialOverride = null);`
  - `(bool ok, string path, string error) SaveState(int slot);`
  - `(bool ok, string error) LoadState(int slot);`
  - `bool IsRunning { get; } bool IsPaused { get; } string ActiveTitle { get; } string ActiveSerial { get; } string ActivePath { get; }`
- Consumes: existing `TelemetrySnapshot` record in `PS2System.cs`.

- [ ] **Step 1: Write the failing compile-time contract (interface)**
  Create `pcs5-core/IEmulatorEngine.cs` declaring the interface above (namespace `PCS5.Core`). Do not implement yet.

- [ ] **Step 2: Make `PS2System` implement `IEmulatorEngine`**
  In `pcs5-core/PS2System.cs` change `public sealed class PS2System : IDisposable` to `public sealed class PS2System : IDisposable, IEmulatorEngine` and add:
  ```csharp
  public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer() => Gs.SnapshotFramebuffer();
  public byte[] ExportPng() => Gs.ExportPng();
  public void SetPadState(ushort mask, byte lx, byte ly, byte rx, byte ry) => SifPad.SetPadState(mask, lx, ly, rx, ry);
  ```
  (All other members already match the interface.)

- [ ] **Step 3: Point PCS5Server at the interface**
  In `windows-app-shell/PCS5Server.cs`:
  - change field `private readonly PS2System _emu;` to `private readonly IEmulatorEngine _emu;`
  - change constructor to `public PCS5Server(int port, string repoRoot, IEmulatorEngine emu)`
  - replace `_emu.Gs.SnapshotFramebuffer()` with `_emu.SnapshotFramebuffer()`
  - replace `_emu.Gs.ExportPng()` with `_emu.ExportPng()`
  - replace `_emu.SifPad.SetPadState(...)` with `_emu.SetPadState(...)`
  (Leave routing logic unchanged; it still calls the same methods.)

- [ ] **Step 4: Build to verify no behavior change**
  Run: `dotnet build "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug`
  Expected: Build succeeded, 0 errors.

- [ ] **Step 5: Run native selftest**
  Run: `dotnet run --project "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug -- --selftest`
  Expected: output contains `PCS5 SELFTEST PASS` and exit code 0.

- [ ] **Step 6: Commit**
  ```bash
  git add pcs5-core/IEmulatorEngine.cs pcs5-core/PS2System.cs windows-app-shell/PCS5Server.cs
  git commit -m "refactor: introduce IEmulatorEngine abstraction for pluggable backends"
  ```

### Task 2: Libretro P/Invoke + DLL loader + fetch script

**Files:**
- Create: `pcs5-core/Libretro/LibretroNative.cs`
- Create: `pcs5-core/Libretro/LibretroCore.cs`
- Create: `scripts/fetch-lrps2.ps1`
- Modify: `.gitignore`

**Interfaces:**
- Produces: `PCS5.Core.Libretro.LibretroNative` (constants + structs + delegate types) and `PCS5.Core.Libretro.LibretroCore : IDisposable` with:
  - `LibretroCore(string dllPath)` loads DLL, resolves delegates, throws `FileNotFoundException`/`InvalidOperationException` on failure.
  - `retro_system_info GetSystemInfo()` (calls `retro_get_system_info`).
  - `string LibraryName { get; } string LibraryVersion { get; }` (from GetSystemInfo).
  - Exposes delegate properties for the core functions needed by Task 3: `retro_init/deinit/api_version/set_environment/set_video_refresh/set_audio_sample/set_audio_sample_batch/set_input_poll/set_input_state/get_system_av_info/load_game/unload_game/run/reset/serialize_size/serialize/unserialize`.
- Consumes: nothing (leaf).

- [ ] **Step 1: Add P/Invoke types**
  Create `pcs5-core/Libretro/LibretroNative.cs` (namespace `PCS5.Core.Libretro`) containing:
  - constants: `RETRO_API_VERSION=1`, `RETRO_ENVIRONMENT_GET_CAN_DUPE=3`, `RETRO_ENVIRONMENT_GET_SYSTEM_DIRECTORY=9`, `RETRO_ENVIRONMENT_SET_PIXEL_FORMAT=10`, `RETRO_ENVIRONMENT_GET_SAVE_DIRECTORY=31`, `RETRO_ENVIRONMENT_GET_LOG_INTERFACE=27`, `RETRO_PIXEL_FORMAT_XRGB8888=1`, `RETRO_DEVICE_JOYPAD=1`, joypad ids `B=0,Y=1,SELECT=2,START=3,UP=4,DOWN=5,LEFT=6,RIGHT=7,A=8,X=9,L=10,R=11,L2=12,R2=13,L3=14,R3=15`.
  - structs (sequential): `retro_system_info { IntPtr library_name; IntPtr library_version; IntPtr valid_extensions; [MarshalAs(UnmanagedType.I1)] bool need_fullpath; [MarshalAs(UnmanagedType.I1)] bool block_extract; }`, `retro_game_geometry { uint base_width,base_height,max_width,max_height; float aspect_ratio; }`, `retro_system_timing { double fps,sample_rate; }`, `retro_system_av_info { retro_game_geometry geometry; retro_system_timing timing; }`, `retro_game_info { IntPtr path; IntPtr data; nuint size; IntPtr meta; }`.
  - delegates `[UnmanagedFunctionPointer(CallingConvention.Cdecl)]`: `retro_environment_t(bool)(uint cmd, IntPtr data)`, `retro_video_refresh_t(void)(IntPtr data, uint width, uint height, nuint pitch)`, `retro_audio_sample_t(void)(short left, short right)`, `retro_audio_sample_batch_t(nuint)(IntPtr data, nuint frames)`, `retro_input_poll_t(void)()`, `retro_input_state_t(short)(uint port, uint device, uint index, uint id)`. Also delegates for core funcs: `retro_init_t(void)()`, `retro_deinit_t(void)()`, `retro_api_version_t(uint)()`, `retro_get_system_info_t(void)(ref retro_system_info info)`, `retro_get_system_av_info_t(void)(out retro_system_av_info info)`, `retro_set_environment_t(void)(retro_environment_t cb)`, `retro_set_video_refresh_t(void)(retro_video_refresh_t cb)`, `retro_set_audio_sample_t(void)(retro_audio_sample_t cb)`, `retro_set_audio_sample_batch_t(void)(retro_audio_sample_batch_t cb)`, `retro_set_input_poll_t(void)(retro_input_poll_t cb)`, `retro_set_input_state_t(void)(retro_input_state_t cb)`, `retro_load_game_t(bool)(ref retro_game_info game)`, `retro_unload_game_t(void)()`, `retro_run_t(void)()`, `retro_reset_t(void)()`, `retro_serialize_size_t(nuint)()`, `retro_serialize_t(bool)(IntPtr data, nuint size)`, `retro_unserialize_t(bool)(IntPtr data, nuint size)`.

- [ ] **Step 2: Add LibretroCore loader**
  Create `pcs5-core/Libretro/LibretroCore.cs`:
  - `DllImport("kernel32.dll") LoadLibrary/FreeLibrary/GetProcAddress` (or `NativeLibrary.Load/TryGetExport`).
  - Constructor takes `dllPath`; throws if missing. Loads library handle, resolves each delegate via `Marshal.GetDelegateForFunctionPointer`. Stores handle + all delegates.
  - Validates `retro_api_version() == 1` else throws.
  - `GetSystemInfo()` allocates `retro_system_info`, calls delegate, marshals `library_name/library_version` with `Marshal.PtrToStringAnsi`.
  - `Dispose()` frees library handle (only after `retro_deinit` has been called by owner; document that owner must deinit before dispose).

- [ ] **Step 3: Add fetch script + gitignore**
  Create `scripts/fetch-lrps2.ps1` that downloads `https://buildbot.libretro.com/nightly/windows/x86_64/latest/pcsx2_libretro.dll.zip` to a temp file, extracts `pcsx2_libretro.dll` into `pcs5-core/native/win-x64/`, and prints the destination path. Idempotent (skip if DLL exists unless `-Force`).
  Add to `.gitignore`: `pcs5-core/native/win-x64/pcsx2_libretro.dll` and `pcs5-core/native/win-x64/*.dll`.

- [ ] **Step 4: Build**
  Run: `dotnet build "C:\Users\fabya\Documents\PS5-UI-Kit\pcs5-core\PCS5.Core.csproj" -c Debug`
  Expected: 0 errors.

- [ ] **Step 5: Smoke test the real DLL (manual/optional but recommended)**
  Run: `powershell -ExecutionPolicy Bypass -File "C:\Users\fabya\Documents\PS5-UI-Kit\scripts\fetch-lrps2.ps1"`
  Then run a quick ad-hoc check:
  `dotnet-script` not available; instead add a temporary check via `dotnet run --project ... -- --selftest-lrps2` in Task 3 OR do a one-off inline test with a small throwaway console app under temp. Minimal acceptable check: script downloads DLL and file exists with size > 1MB.
  Run: `powershell -ExecutionPolicy Bypass -File "C:\Users\fabya\Documents\PS5-UI-Kit\scripts\fetch-lrps2.ps1"; (Get-Item "C:\Users\fabya\Documents\PS5-UI-Kit\pcs5-core\native\win-x64\pcsx2_libretro.dll").Length`
  Expected: length > 1000000.

- [ ] **Step 6: Commit**
  ```bash
  git add pcs5-core/Libretro/LibretroNative.cs pcs5-core/Libretro/LibretroCore.cs scripts/fetch-lrps2.ps1 .gitignore
  git commit -m "feat: add libretro P/Invoke host and LRPS2 fetch script"
  ```

### Task 3: Lrps2Engine (boot/run/frame/input)

**Files:**
- Create: `pcs5-core/Libretro/Lrps2Engine.cs`
- Modify: `windows-app-shell/PCS5.csproj` (copy native dll to output) OR `pcs5-core/PCS5.Core.csproj` (Content copy)
- Modify: `windows-app-shell/Program.cs` (wire engine; add `--selftest-lrps2` smoke)

**Interfaces:**
- Produces: `PCS5.Core.Libretro.Lrps2Engine : IDisposable, IEmulatorEngine`.
  - `Lrps2Engine(string dllPath, string systemDir, string saveDir)` stores paths; does not init core until boot.
  - `bool IsAvailable => File.Exists(dllPath)`.
  - Implements `IEmulatorEngine`. `BootIso/BootElf/BootBios` load game via `retro_load_game` with `need_fullpath=true` (pass path, no data buffer). `BootBuiltinDemo` returns `(false, "Demo nativa: use o motor nativo.")` (server will route demo to native).
  - Frame: video callback converts XRGB8888 (`0x00RRGGBB` little-endian in memory as B,G,R,X) to RGBA buffer; exposed via `SnapshotFramebuffer()`.
  - Input: `SetPadState` stores atomic/locked mask/axes; `input_state` callback maps to RETRO_DEVICE_JOYPAD ids (UP/DOWN/LEFT/RIGHT/A/B/X/Y/L/R/L2/R2/L3/R3/START/SELECT).
  - `ExportPng()` renders current RGBA buffer to PNG (reuse `System.Drawing` like GsRenderer.ExportPng).

- [ ] **Step 1: Add native DLL copy rule**
  In `pcs5-core/PCS5.Core.csproj` add:
  ```xml
  <ItemGroup>
    <None Include="native\win-x64\pcsx2_libretro.dll" Condition="Exists('native\win-x64\pcsx2_libretro.dll')">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <Link>native\win-x64\pcsx2_libretro.dll</Link>
    </None>
  </ItemGroup>
  ```
  (Keeps demo/build working when DLL absent.)

- [ ] **Step 2: Implement Lrps2Engine core lifecycle**
  Create `Lrps2Engine.cs` implementing `IEmulatorEngine, IDisposable`. Key behavior:
  - fields: `_core?`, `_dllPath,_systemDir,_saveDir,_saveStatesDir`, `_thread`, `_running,_paused`, `_frameLock`, `_frameRgba`, `_width,_height`, `_frameCount`, `_fps`, `_title,_serial,_path,_mode`.
  - Keep delegate instances as private readonly fields: `_envCb`, `_videoCb`, `_audioBatchCb`, `_audioSampleCb`, `_inputPollCb`, `_inputStateCb` (critical: prevent GC).
  - `Configure` stores saveStatesDir/upscale/limiter/speed.
  - `EnsureCoreInitialized()`: if core null, create `LibretroCore(_dllPath)`, call `retro_set_environment(_envCb)`, set video/audio/input callbacks, call `retro_init()`. `retro_deinit()` on dispose.
  - Environment callback handles: `SET_PIXEL_FORMAT` -> accept only XRGB8888 (return true) else false; `GET_SYSTEM_DIRECTORY` / `GET_SAVE_DIRECTORY` -> write UTF-8 string pointer (pinned) into `*(IntPtr*)data` (use a pinned `GCHandle`/static byte buffer kept alive); `GET_CAN_DUPE` -> write false; default return false.
  - `BootGame(string path, string mode, string title, string serial)`: Stop previous; `EnsureCoreInitialized()`; ensure BIOS present in system dir (copy from configured bios source passed in or resolved; see Task 4); build `retro_game_info` with `path` = UTF8 pointer, `data=0,size=0,meta=0`; call `retro_load_game`; on false throw/return error "LRPS2 não conseguiu carregar o jogo (verifique BIOS em system/pcsx2/bios)"; call `retro_get_system_av_info` to capture geometry; set `_width/_height`; start thread running `RunLoop()`.
  - `RunLoop()`: while running { if paused {sleep 16; continue;} `retro_run()`; fps accounting; optional frame limiter by av_info.timing.fps. }
  - `Stop()`: set running false, join thread, if loaded call `retro_unload_game()`.
  - `Pause/Resume/Reset` map to flags / `retro_reset()` (reset on emu thread or guarded).

- [ ] **Step 3: Implement video/input/snapshot**
  - Video callback: if data==IntPtr.Zero return. Copy row by row using `pitch` (bytes/row). XRGB8888 pixel is uint32 0x00RRGGBB; convert to RGBA bytes (R,G,B,255). Store into `_frameRgba` under lock; set `_width/_height`.
  - `SnapshotFramebuffer()`: lock, if frame null return black frame of current size (or 640x480 default) with rgba length w*h*4; else return copy.
  - `ExportPng()`: same Bitmap/LockBits/PNG encoding as `GsRenderer.ExportPng()` but over the snapshot buffer.
  - Input: `SetPadState` stores mask+axes. `input_poll_cb` no-op. `input_state_cb` returns 1/0 per id; map mask bits (match existing mask used by UI/server) to RETRO_DEVICE_ID_JOYPAD_*.
  - `GetTelemetrySnapshot()`: return record with Title/Serial/Path/Mode/IsRunning/IsPaused/FrameCount/CurrentFps/Width/Height set; core-specific counters (instructions/cycles/pc) = 0.

- [ ] **Step 4: Add `--selftest-lrps2` smoke mode**
  In `windows-app-shell/Program.cs`, if args contains `--selftest-lrps2`:
  - resolve dll path `Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll")` (also probe repo `pcs5-core/native/win-x64/...`).
  - if missing: print `SKIP: pcsx2_libretro.dll not found` and exit 2.
  - load `LibretroCore`, print name/version, assert api_version==1, dispose. Print `LRPS2 SELFTEST PASS: <name> <version>` exit 0.

- [ ] **Step 5: Build**
  Run: `dotnet build "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug`
  Expected: 0 errors.

- [ ] **Step 6: Run smoke (after fetch)**
  Run: `powershell -ExecutionPolicy Bypass -File scripts/fetch-lrps2.ps1` then `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --selftest-lrps2`
  Expected: `LRPS2 SELFTEST PASS:` and exit 0 (or SKIP with clear message if DLL absent).

- [ ] **Step 7: Commit**
  ```bash
  git add pcs5-core/Libretro/Lrps2Engine.cs pcs5-core/PCS5.Core.csproj windows-app-shell/Program.cs
  git commit -m "feat: add Lrps2Engine libretro host (video/input/run loop)"
  ```

### Task 4: Wire server routing + BIOS setup + status

**Files:**
- Modify: `windows-app-shell/PCS5Server.cs`
- Modify: `windows-app-shell/Program.cs`
- Modify: `windows-app-shell/PCS5Config.cs` (only if needed for BIOS copy helper location; prefer no schema break)
- Create: `pcs5-core/Libretro/Lrps2BiosSetup.cs` (small helper)

**Interfaces:**
- Produces: `PCS5.Core.Libretro.Lrps2BiosSetup.EnsureBios(string systemDir, string biosDir, string biosFile)` returns `(bool ok, string resolvedBiosPath, string error)`; copies selected BIOS (+ .nvm/.mec sidecars) into `<systemDir>/pcsx2/bios/`.
- Server holds `_native: PS2System`, `_lrps2: Lrps2Engine?`, `_active: IEmulatorEngine`. Routes: demo -> native; iso/elf/bios -> lrps2 when available else native for elf only, else clear error.

- [ ] **Step 1: BIOS setup helper**
  Create `Lrps2BiosSetup.cs` with `EnsureBios(systemDir,biosDir,biosFile)`:
  - resolve source bios: if biosFile set use Path.Combine(biosDir,biosFile) else first `*.bin` in biosDir with length 4MB or 2MB.
  - validate exists.
  - dest dir `<systemDir>/pcsx2/bios/`; copy bios if missing or size differs; copy sidecars same basename `.nvm`, `.mec` if present.
  - return ok + dest path.

- [ ] **Step 2: Wire Program.cs**
  Construct both engines:
  ```csharp
  using var native = new PS2System();
  var dllPath = Path.Combine(AppContext.BaseDirectory, "native", "win-x64", "pcsx2_libretro.dll");
  var dataDir = Path.Combine(repoRoot, "data");
  var lrps2 = new Lrps2Engine(dllPath,
      systemDir: Path.Combine(dataDir, "libretro", "system"),
      saveDir: Path.Combine(dataDir, "libretro", "saves"));
  using var server = new PCS5Server(port, repoRoot, native, lrps2);
  ```
  Dispose `lrps2` on exit. Keep `--selftest` using native only.

- [ ] **Step 3: Wire PCS5Server routing**
  - Change fields/ctor to accept `(PS2System native, Lrps2Engine lrps2)`. Set `_active = _native`. Keep `_emu` name as `_active` or refactor carefully.
  - Add helper `IEmulatorEngine SelectEngine(string mode, string path)`:
    - if mode == "demo" return native.
    - if lrps2.IsAvailable return lrps2.
    - if mode == "elf" return native (fallback).
    - throw/return error "Motor LRPS2 não encontrado. Rode scripts/fetch-lrps2.ps1 para baixar pcsx2_libretro.dll."
  - In `LaunchTitle`: select engine, stop the other engine if running, set active, configure BOTH engines (or active) with cfg.SavestatesDir. Before LRPS2 boot, call `Lrps2BiosSetup.EnsureBios(lrps2.SystemDir, cfg.BiosDir, cfg.BiosFile)` and surface clear error if missing.
  - For status/frame/input/save/load/screenshot endpoints use `_active`.
  - `BuildSystemStatus()`: add `lrps2Available`/`lrps2Dll`/`lrps2Ready` info (dll exists + bios present).

- [ ] **Step 4: Build + native selftest**
  Run: `dotnet build "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug`
  Expected: 0 errors.
  Run: `dotnet run --project "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug -- --selftest`
  Expected: `PCS5 SELFTEST PASS`.

- [ ] **Step 5: Manual smoke (real game)**
  With DLL fetched and BIOS at `C:\Users\fabya\Downloads\BIOS PS2`:
  - run server-only: `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --server-only --port 5252`
  - POST `/api/config` or ensure config points BiosDir to the BIOS folder (or pre-copy bios into data/libretro/system/pcsx2/bios).
  - POST `/api/launch` with a real ISO path; poll `/api/emu/status` until frameCount increases; fetch `/api/emu/frame` and confirm non-empty.
  Expected: status running, frameCount grows, frame endpoint returns RGBA payload, no external process.

- [ ] **Step 6: Commit**
  ```bash
  git add pcs5-core/Libretro/Lrps2BiosSetup.cs windows-app-shell/PCS5Server.cs windows-app-shell/Program.cs windows-app-shell/PCS5Config.cs
  git commit -m "feat: route real PS2 games through embedded LRPS2 engine"
  ```

### Task 5: Savestates, hardening, docs

**Files:**
- Modify: `pcs5-core/Libretro/Lrps2Engine.cs`
- Modify: `README.md` (or project README if present)
- Modify: `docs/specs/2026-04-16-lrps2-engine-integration-design.md` (mark implemented)

**Interfaces:**
- Produces: working `SaveState/LoadState` for LRPS2 via `retro_serialize_size/serialize/unserialize` writing to existing slot path (`.pcs5s` or `.lrstate` — pick one and be consistent; prefer `.pcs5s` in same SavestatesDir).

- [ ] **Step 1: Implement serialize/unserialize**
  In `Lrps2Engine.SaveState`: ensure running; get size `retro_serialize_size()`; allocate byte[]; pin and call `retro_serialize`; write file. `LoadState`: read file, pin, call `retro_unserialize`. Guard with lock so it doesn't race `retro_run`.

- [ ] **Step 2: Harden error paths**
  - Missing DLL: `IsAvailable` false => launch returns clear message.
  - Missing BIOS: `EnsureBios` error surfaced.
  - `retro_load_game` false: return clear message including BIOS/system dir.
  - Null frame before first video callback: black frame (already required).

- [ ] **Step 3: Build + selftests**
  Run: `dotnet build "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug`
  Run: `dotnet run --project "C:\Users\fabya\Documents\PS5-UI-Kit\windows-app-shell\PCS5.csproj" -c Debug -- --selftest`
  Expected: both pass.

- [ ] **Step 4: Docs**
  Update README (or create `docs/LRPS2_ENGINE.md`) stating: PCS5 embeds LRPS2/PCSX2 (GPLv3) as internal engine; how to fetch DLL; BIOS location; legal note. Mark design doc status Implemented.

- [ ] **Step 5: Commit**
  ```bash
  git add pcs5-core/Libretro/Lrps2Engine.cs README.md docs/specs/2026-04-16-lrps2-engine-integration-design.md docs/LRPS2_ENGINE.md
  git commit -m "feat: LRPS2 savestates + docs + hardening"
  ```
