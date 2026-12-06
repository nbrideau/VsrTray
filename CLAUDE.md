# CLAUDE.md

Notes for AI coding sessions in this repository.

## What this is

A C# WinForms (.NET 10, x64) tray app that toggles NVIDIA RTX Video Super Resolution and RTX HDR, plus the class library it is built on (`RtxVideo`, for reuse by others). The library calls undocumented exports in the NVIDIA app's `NvCpl.dll`. The API was found by reverse engineering. Treat [docs/NVCPL-API.md](docs/NVCPL-API.md) as the source of truth for IDs and layouts, and [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md) for how to re-derive them.

## Commands

```powershell
dotnet build -c Release                      # build the solution (RtxVideoTray.slnx)
.\src\RtxVideoTray\bin\Release\net10.0-windows\win-x64\RtxVideoTray.exe
dotnet publish src/RtxVideoTray -c Release -p:PublishProfile=win-x64   # release exe: bin\publish\RtxVideoTray.exe
dotnet pack src/RtxVideo -c Release          # library NuGet package
python research\probes\probe.py              # read-only API check: the quickest test that the IDs still work
```

There are no unit tests. The API needs real NVIDIA hardware and the NVIDIA app, so verify by running `probe.py` and the tray app.

## Code map

`src/RtxVideo/` is the public library (namespace `RtxVideo`, AnyCPU, XML docs required: the build uses `-warnaserror`, so a public member without a doc comment fails CI). It must not depend on WinForms or on anything in the app, and it keeps no state of its own (no registry, no files).

- `src/RtxVideo/NvCplApi.cs`: the only file that touches `NvCpl.dll`. Setting IDs are constants at the top. Logs through the optional `Action<string>` passed to the constructor (the app passes `Log.Info`). Not thread-safe; `TrayApp` serializes calls with `_apiGate`.
- `src/RtxVideo/NvidiaVersions.cs`: driver version (registry), NVIDIA app version and `NvCpl.dll` SHA-256.
- `src/RtxVideo/TestedBuilds.cs`: the `NvCpl.dll` hashes and drivers the IDs were checked on.
- `src/RtxVideo/README.md`: the library's user guide, also packed into the NuGet package. Keep it in step with the public API.

`src/RtxVideoTray/` is the app (it has a global `using RtxVideo;`):

- `CompatibilityCheck.cs`: startup defence. Compares `NvidiaVersions` with `TestedBuilds` and with the last run (`HKCU\Software\RtxVideoTray`), and runs `NvCplApi.SelfTest` (read-only layout checks). `TrayApp` blocks all writes until it passes, or until the user accepts an untested `NvCpl.dll`. A self-test failure always blocks writes.
- `TrayApp.cs`: `ApplicationContext` with the `NotifyIcon`, menu, 3 s poll timer, icon drawing and the startup Run-key entry. Owns the state and the remembered VSR quality (saved as `VsrQuality` in `HKCU\Software\RtxVideoTray`), and passes both to the settings flyout; every write goes through `ChangeAsync`.
- `SettingsForm.cs`: the settings flyout opened by left-clicking the icon. It never calls `NvCplApi` directly; it gets callbacks from `TrayApp`. `ShowState` skips a section while the user is changing it (busy counters, `FlatSlider.IsInteracting`) so the poll doesn't undo an edit.
- `Ui/`: owner-drawn dark-theme controls (`ToggleSwitch`, `FlatSlider`, `FlatCheckBox`) and the `Theme` palette. Sections use a fixed-width `Percent` column: rows docked to fill report their current width as preferred, so an auto-sized column only grows.
- `Program.cs`: single-instance mutex, entry point, and the unhandled-exception handlers (log + dialog).
- `Log.cs`: the log in `%LOCALAPPDATA%\RtxVideoTray`. `NvCplApi` logs every write (before and after values) and Init/Execute/Close before making the call, so a native crash leaves the last call in the log. Don't log the regular 3 s reads.
- `SettingsBackup.cs`: the user's settings saved once, just before RtxVideoTray's first write (`TrayApp.ChangeAsync`), for "Restore original settings". Never overwritten.
- `UpdateCheck.cs`: notify-only update check against the GitHub Releases API (`/releases/latest`, so drafts and prereleases are ignored), with its state in `HKCU\Software\RtxVideoTray`. `TrayApp` runs it daily and right after the compatibility check finds an untested or failed build. It never downloads anything; in-place updating is a TODO under "Possible features".
- `DebugSwitches.cs`: command-line switches that fake failures for test plan part 8 (untested hash, self-test failure, missing `NvCpl.dll`, an exception in the poll). Debug builds only; Release ignores the command line.
- `Diagnostics.cs`: the "Copy diagnostics" text. Keep personal data out of it (no user-profile paths).
- `research/`: reverse-engineering scripts and raw captures. Not part of the build. Public by decision.
- `.github/`: build workflow, release workflow (tag `v*` → draft release with the exe and its SHA-256), issue templates.

## Rules

- **Load the NVIDIA app's `NvCpl\NvCpl.dll`, never `System32\nvcpl.dll`.** The System32 copy lacks the RTX Video settings.
- **Keep HDR writes non-destructive.** Read `0x318` first and carry over dwords 4–7 (the slider values).
- **Keep "observed" and "inferred" separate in the docs.** Don't promote an inference (for example the meaning of `0x315` dword 2 or the `0x318` error code) without a capture or a test showing it.
- **Ask the user before running anything that changes their settings.** `settest_vsr.py`, `write_test.py`, `stage_test.py`, the menu toggles (including "Restore original settings") and every control in the settings flyout change live display settings; `probe.py` and `watch_flags.py` only read.
- **Frida work:**
  - Attach to the main `NVIDIA App.exe` (the one with `NvCplDisplayPlugin.dll` loaded).
  - Run Python without `-I` (Frida lives in user site-packages).
  - Launch spawned apps from a scratch directory, because Chromium writes `debug.log` to the working directory.
  - The user must flip the toggles in the NVIDIA app during a capture.
- If an NVIDIA app update breaks things, follow "Re-deriving after an NVIDIA app update" in `docs/REVERSE-ENGINEERING.md`, then update `NvCplApi.cs`, `docs/NVCPL-API.md` and `CHANGELOG.md` together (and the library README if the public API changes). Add a new build's `NvCpl.dll` hash to `TestedBuilds` only after its IDs have been checked on hardware.
- `SelfTest` checks only **observed** facts. Don't add a check based on an inferred meaning: a false failure locks the user out of changes.
