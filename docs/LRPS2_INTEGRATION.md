# LRPS2 Engine Integration (PCS5)

## Status
- **Integration state:** fully implemented (in-process, no external emulator process/window).
- **Native demo/ELF path:** preserved (native PS2System).
- **Real commercial ISO boot (LRPS2):** **RESOLVED.** Root cause was the host not answering the core's `pcsx2_bios` core-option query (`RETRO_ENVIRONMENT_GET_VARIABLE`); see "Known issue (resolved)" below.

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
- PCS5 copies a valid PS2 BIOS (`.bin`, 4MB or 2MB) into the runtime location before LRPS2 boot (`Lrps2BiosSetup.EnsureBios`, with a fallback in `Lrps2Engine.EnsureBiosPresent`). Files are given standard PCSX2 names (e.g. `SCPH-70012_USA_200.BIN`) for consistency; the LRPS2 DLL itself detects BIOS by content, so the name is only used for the `pcsx2_bios` variable answer below. Sidecars `.nvm/.mec` are copied when present.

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

## Known issue (resolved)
**Symptom:** Real commercial ISO boot via LRPS2 failed with `[ERROR] Could not find any valid PS2 BIOS File in ".../pcsx2/bios"`, even though the core log showed `Bios Found: USA v02.00(14/06/2004) ...`.

**Root cause (confirmed against LRPS2 DLL v2.0.0-34418afa / upstream `main.c`):**
- The core discovers the BIOS *by content* during `retro_init()` and scans `<systemDir>/pcsx2/bios`, logging `Bios Found: ...` and populating the `pcsx2_bios` core-option value list with the BIOS basename. This is why content detection succeeded and misled earlier diagnosis.
- At boot, `check_variables()` only fills `setting_bios` when the host answers `RETRO_ENVIRONMENT_GET_VARIABLE` (cmd 15) for key `pcsx2_bios`. `retro_load_game()` then rejects the load if `setting_bios` is empty.
- The C# host's `EnvironmentCallback` previously handled only 5 environment commands (GET_CAN_DUPE, SET_PIXEL_FORMAT, GET_SYSTEM_DIRECTORY, GET_SAVE_DIRECTORY, GET_LOG_INTERFACE) and returned `false` for everything else — including `GET_VARIABLE`. So `setting_bios`/`BaseFilenames.Bios` stayed empty and boot was rejected before `LoadBIOS()`'s own content-based fallback could run.

**Fix applied:**
- `LibretroNative.cs`: added `RETRO_ENVIRONMENT_GET_VARIABLE = 15` and the `retro_variable` struct (`key`/`value` pointers).
- `Lrps2Engine.cs`: `EnsureBiosPresent()` records the chosen BIOS basename in `_biosFileName`; `PinDirectoryStrings()` pins it as a null-terminated ANSI string; `FreePinnedDirectoryStrings()` releases it; `EnvironmentCallback` answers `pcsx2_bios` with that pointer (all other keys return `false`, letting the core use defaults). Pinning happens on the emu thread before `retro_init()`, after the field is set by the caller thread — safe via `Thread.Start()` happens-before.

Note: the earlier standard-name renaming in `GetStandardBiosName()` is retained but is not required for detection; it simply keeps the file name and the variable value consistent.

## Technical details

## Legal / license note
LRPS2 / PCSX2 is licensed under **GPLv3**. PCS5's integration is an in-process libretro frontend/host that uses the public libretro ABI; it does not copy PCSX2 source code into this repository. The DLL is distributed/fetched separately and must comply with GPLv3 requirements.

## Known issue (resolved — input)
**Symptom:** Emulated PS2 game booted and rendered, but controller/keyboard inputs had no effect in LRPS2 mode.

**Root causes:**
1. `Lrps2Engine.InputStateCallback` misrouted `RETRO_DEVICE_ANALOG` (`device=5`): it treated `index <= 3` as 4 scalar axes instead of `index=0/1` (`LEFT`/`RIGHT` stick) with `id=0/1` (`X`/`Y`), so `index=2` (`RETRO_DEVICE_INDEX_ANALOG_BUTTON`) fell into the stick branch and returned 0.
2. Stick scaling divided by 128 (`(raw - 128) * 257 / 128`), clamping stick values to `-257..255` instead of `-32768..32767`, and analog button pressure returned `1` instead of `short.MaxValue` (`32767`), with swapped IDs (`0=Select`, `1=Cross`, `2=Square`) and `L3`/`R3` hardcoded to `0`.
3. `web-ps5-ui/public/app.js` hardcoded `lx/ly/rx/ry = 128` in `sendEmuInput()` and intercepted gamepad button 8 (`SELECT`) for the Control Center during gameplay.

**Fix applied:**
- `Lrps2Engine.cs`: fixed `RETRO_DEVICE_ANALOG` handling for `LEFT`/`RIGHT` sticks (`-32768..32767`) and `ANALOG_BUTTON` (`0`/`32767`) via a shared `IsJoypadIdPressed()` helper covering all 16 buttons including `L3`/`R3`; also replaced per-byte `Marshal.ReadByte` in `VideoRefreshCallback` with an `unsafe` pointer loop and guarded `EnsureBiosPresent()` against missing `data/bios`.
- `web-ps5-ui/public/app.js`: reads real gamepad analog axes (`axes[0..3]`) + `L3`/`R3`, stops hijacking `SELECT` (button 8) during gameplay, adds `emuFrameInFlight` guard, `blur` key release, input deduplication, and auto-attaches viewport if a game is already running.

## Validation performed
- `dotnet publish windows-app-shell/PCS5.csproj -c Release -o PCS5-App` — PASS (0 errors).
- `node --check` on `app.js`, `audio.js`, `pcs5-settings.js` — PASS.
- `PCS5-App/PCS5.exe --selftest` — PASS.
- `PCS5-App/PCS5.exe --selftest-lrps2` — PASS (`ParaLLEl PS2 v2.0.0-34418afa`).
- `PCS5-App/PCS5.exe --boot-iso "Need for Speed - Underground 2 (USA).iso"` — PASS.
