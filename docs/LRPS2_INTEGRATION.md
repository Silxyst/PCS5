# LRPS2 Engine Integration (PCS5)

## Status
- **Integration state:** implemented in-process (no external emulator process/window).
- **Native demo/ELF path:** preserved (native PS2System).
- **Real commercial ISO boot (LRPS2):** NOT proven in this task. See "Known issue" below.

## What is embedded
PCS5 embeds **LRPS2 / pcsx2_libretro** (PCSX2-derived libretro core, **GPLv3**) as an internal engine loaded in-process via the libretro C ABI.

- DLL path: `pcs5-core/native/win-x64/pcsx2_libretro.dll` (copied to build output as `native/win-x64/pcsx2_libretro.dll`).
- Host: `pcs5-core/Libretro/LibretroNative.cs`, `LibretroCore.cs`, `Lrps2Engine.cs`, `Lrps2BiosSetup.cs`.
- Server routing: `windows-app-shell/PCS5Server.cs` selects LRPS2 for real ISO/BIOS (and ELF when appropriate) when DLL is available; native demo stays on native engine.

## How to fetch the DLL (Windows x64)
```powershell
powershell -ExecutionPolicy Bypass -File scripts/fetch-lrps2.ps1
```
This downloads/extracts the pinned LRPS2 build into `pcs5-core/native/win-x64/pcsx2_libretro.dll`.

## BIOS location
- Source BIOS (user-provided): configure/import into `data/bios/` (PCS5 config `BiosDir`/`BiosFile`).
- Runtime location used by LRPS2: `<data>/libretro/system/pcsx2/bios/`.
- PCS5 copies a valid PS2 BIOS (`.bin`, 4MB or 2MB) into the runtime location before LRPS2 boot (`Lrps2BiosSetup.EnsureBios`). Sidecars `.nvm/.mec` are copied when present.

## Savestates
- LRPS2 savestates use libretro serialize/unserialize (`retro_serialize_size/serialize/unserialize`).
- Slot files are written to the configured PCS5 savestates dir as `SERIAL.SS.pcs5s` (same slot naming pattern as native), guarded to run on the LRPS2 emulator thread.
- Native engine savestates remain `.pcs5s` via `SaveStateManager`.

## Hardening / error behavior
- Missing DLL: launch returns a clear message instructing `scripts/fetch-lrps2.ps1`.
- Missing/invalid BIOS: BIOS setup returns a clear error (missing file / invalid size).
- `retro_load_game` failure: returns error including `system_dir`, `bios_dir`, and BIOS files found.
- No frame before first video callback: framebuffer snapshot returns a black frame of reported size.

## Known issue (unresolved)
**Real commercial ISO boot (Need for Speed Underground 2) via LRPS2 is NOT proven.** Prior evidence (from task context): real ISO launch routed to LRPS2 but `retro_load_game` returned false; core logs showed BIOS found then "Could not find any valid PS2 BIOS File..." while BIOS preflight/copy was OK. This task did **not** reproduce/fix that real-ISO boot because no real ISO boot proof was executed here.

Evidence / what to check next:
- Confirm the copied BIOS filename/region is accepted by the LRPS2 build (try the known-good US BIOS in `data/libretro/system/pcsx2/bios/`).
- Confirm `retro_get_system_directory` is returning the expected system dir (PCS5 passes `<data>/libretro/system`).
- Capture libretro log output (RETRO_ENVIRONMENT_GET_LOG_INTERFACE) for the failing load to see the exact BIOS path LRPS2 probes.
- Re-test with: launch real ISO via server, then `GET /api/emu/status` and confirm `activeEngine=lrps2`, `running=true`, and frame count advances.

## Legal / license note
LRPS2 / PCSX2 is licensed under **GPLv3**. PCS5's integration is an in-process libretro frontend/host that uses the public libretro ABI; it does not copy PCSX2 source code into this repository. The DLL is distributed/fetched separately and must comply with GPLv3 requirements.

## Validation performed (this task)
- `dotnet build windows-app-shell/PCS5.csproj -c Debug` (PASS)
- `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --selftest` (PASS, native)
- `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --selftest-lrps2` (PASS, loads core)
