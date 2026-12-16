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
- `retro_load_game` failure: returns error including `system_dir`, `bios_dir`, BIOS files found (names+sizes), and tail of captured libretro core log.
- No frame before first video callback: framebuffer snapshot returns a black frame of reported size.
- Libretro log interface wired (`RETRO_ENVIRONMENT_GET_LOG_INTERFACE`, cmd 27). Core log lines are captured to `<data>/libretro/saves/lrps2-core.log` and surfaced in boot diagnostics / `--boot-iso` smoke output.

## Known issue (unresolved)
**Real commercial ISO boot (Need for Speed Underground 2) via LRPS2 is NOT proven.** A real ISO smoke was attempted with the new log capture (see Validation). `retro_load_game` returned false.

Concrete diagnosis from captured core log (2026-12-16 smoke):
- BIOS preflight copied BIOS to `data/libretro/system/pcsx2/bios/ps2-0200a-20040614-100909.bin` (4194304b) plus `.mec/.nvm`.
- Core reported: `Bios Found: USA     v02.00(14/06/2004)  Console 20040614-100909` (BIOS scan recognized the file).
- Core then failed with: `Could not find any valid PS2 BIOS File in "C:\Users\fabya\Documents\PS5-UI-Kit\data\libretro\system/pcsx2/bios".`
- Host-reported system_dir was `C:\Users\fabya\Documents\PS5-UI-Kit\data\libretro\system` (matches what PCS5 returns for `RETRO_ENVIRONMENT_GET_SYSTEM_DIRECTORY`).
- So the BIOS is present and initially recognized, but the core rejects it during the later load/init phase. This is **not** a missing-file or missing-copy issue.

What to check next:
- Confirm the bundled pcsx2_libretro build's expected BIOS naming/layout/region requirements (the scan sees the BIOS but load rejects it).
- Try renaming/copying BIOS to the standard PCSX2 name expected by this core build (e.g. `SCPH-70012_USA_200.BIN`) in `data/libretro/system/pcsx2/bios/`.
- Check if the core needs additional BIOS sidecar/config files or a specific core option to select BIOS.
- Capture a fuller core log by improving varargs formatting (multi-arg messages like Fastmem `%p - %p` are currently logged as raw format only) if deeper diagnosis is needed.
- Re-test with: `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --boot-iso "<iso>" --bios-dir "<bios dir>"` and confirm frames advance.

## Legal / license note
LRPS2 / PCSX2 is licensed under **GPLv3**. PCS5's integration is an in-process libretro frontend/host that uses the public libretro ABI; it does not copy PCSX2 source code into this repository. The DLL is distributed/fetched separately and must comply with GPLv3 requirements.

## Validation performed (this task)
- `dotnet build windows-app-shell/PCS5.csproj -c Debug` — PASS (0 errors; warnings pre-existing OpenTK/MSB3277).
- `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --selftest` — PASS (`PCS5 SELFTEST PASS: insns=6644 gif=31 draws=120 frame=640x448 litPixels=145500 pngBytes=60230`).
- `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --selftest-lrps2` — PASS (`LRPS2 SELFTEST PASS: ParaLLEl PS2 v2.0.0-34418afa`).
- Real ISO smoke (diagnostic, **NOT PASS**): `dotnet run --project windows-app-shell/PCS5.csproj -c Debug -- --boot-iso "C:\Users\fabya\Downloads\Need for Speed - Underground 2 (USA)\Need for Speed - Underground 2 (USA).iso" --bios-dir "C:\Users\fabya\Downloads\BIOS PS2"`  
  Result: `boot ok=False`, `retro_load_game retornou false`. Core log captured BIOS found then rejected (`Could not find any valid PS2 BIOS File in ".../pcsx2/bios"`). No frames observed. See Known issue.
