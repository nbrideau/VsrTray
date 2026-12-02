# RtxVideoTray

A small Windows system-tray app for NVIDIA **RTX Video Super Resolution (VSR)** and **RTX HDR**, the two settings under *System → Video → RTX Video Enhancements* in the NVIDIA app. It shows their state in the tray and lets you turn them on and off, pick the VSR quality, adjust the RTX HDR sliders and switch the on-video status indicators, without opening the NVIDIA app.

NVIDIA doesn't publish an API for these settings. RtxVideoTray calls the same internal `NvCpl.dll` functions the NVIDIA app uses. Those were found by reverse engineering; see [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md).

> Unofficial. Not affiliated with or supported by NVIDIA. It relies on undocumented internals that an NVIDIA app update can change.

## Features

- **Tray icon showing both states.** The left half is **V** (Super Resolution) and the right half is **H** (RTX HDR). Each half is green when on and grey when off. Both halves turn red when the NVIDIA API can't be reached.
- **Hover tooltip** with the current state, for example `Super Resolution: On (Auto)` / `RTX HDR: Off`.
- **Settings window (left-click the icon):** a flyout above the tray with two panels side by side, laid out like the NVIDIA app's Video page.
  - **Super Resolution**: on/off switch, quality level (Auto, 1 Very low, 2 Low, 3 Medium, 4 High), "Show status indicator of video" and status.
  - **RTX HDR**: on/off switch, peak brightness, middle grey, contrast and saturation sliders, "Show status indicator of video" and status. As in the NVIDIA app, the sliders are greyed out while RTX HDR is off or the driver reports a problem (for example Windows HDR is off), and peak brightness is hidden if the display reports 400 nits or less.
  - Changes apply as soon as you click a switch, button or checkbox, or let go of a slider. Click elsewhere or press Esc to close it.
- **Menu (right-click):**
  - **Super Resolution**: toggles on/off. Turning it back on restores the last quality level (Auto by default).
  - **RTX HDR**: toggles on/off. Peak brightness, middle grey, contrast and saturation are kept.
  - **Settings…**, **Refresh**, **Start with Windows** (per-user `HKCU\...\Run` entry, no admin needed), **Exit**.
- **Stays in sync** with changes made in the NVIDIA app: it re-reads the state every 3 seconds and whenever the menu or settings window opens.

## Requirements

- Windows 10/11 x64 with an NVIDIA RTX GPU that supports RTX Video
- **NVIDIA app** installed. RtxVideoTray uses the app's own `C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl\NvCpl.dll`.
- NVIDIA's display service running (it is by default with the driver)
- .NET 9 Desktop Runtime, or the .NET 9 SDK to build

Developed against **NVIDIA app 11.0.9.585**.

## Build and run

```powershell
dotnet build -c Release
.\bin\Release\net9.0-windows\win-x64\RtxVideoTray.exe
```

For a single self-contained `.exe`:

```powershell
dotnet publish -c Release -p:PublishSingleFile=true --self-contained
```

Only one instance runs at a time.

## How it works

```c
NvCplApiInit(0, 0, &buf64, 0)
NvCplApiSetSetting(1, &target0, 0x317, &value, 4)       // VSR: 0 = off, 1-4 = quality, 5 = auto
NvCplApiSetSetting(1, &target0, 0x318, &hdr48, 48)      // HDR: dword[1] = enabled, plus slider values
NvCplApiSetSetting(1, &target0, 0x330, &flags, 4)       // status indicators: 0x100 = VSR, 0x001 = HDR
NvCplApiExecute(0x10000, 0, 0xFFFFFFFF, 0x181)          // commit ("Apply")
NvCplApiGetSetting(1, &target0, id, &buf, size)         // read back
NvCplApiClose(0)
```

`target0` is a block of zero bytes, meaning the global (all displays) target. Writes to `0x318` and `0x330` read the current value first and change only the fields being set. The full reference is in [docs/NVCPL-API.md](docs/NVCPL-API.md).

## Troubleshooting

| Symptom | Likely cause |
| --- | --- |
| Icon is red; menu and settings window say `NvCpl.dll not found` | NVIDIA app not installed, or installed somewhere other than the default path |
| Icon is red; `NvCplApiInit failed` | NVIDIA display service not running |
| Menu or settings window says `not supported` | The GPU or driver doesn't offer that feature (RTX HDR also needs Windows HDR on) |
| Peak brightness max is lower than before, in this app and the NVIDIA app | The driver takes the max from the peak luminance Windows reports for the display. Windows can change that on its own, so run the Windows HDR Calibration app again |
| Settings stop working after an NVIDIA app update | Setting IDs or layouts changed. Redo the capture in [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md) |

## Repository layout

| Path | Contents |
| --- | --- |
| `Program.cs`, `TrayApp.cs` | Entry point, tray icon and menu, polling, startup entry |
| `SettingsForm.cs` | The settings flyout |
| `Ui/` | Dark-theme controls used by the flyout: switch, slider, checkbox, colours |
| `NvCplApi.cs` | P/Invoke wrapper over `NvCpl.dll` |
| `docs/` | API reference and the reverse-engineering write-up |
| `research/` | Frida hooks, probes, helper scripts and the raw captures behind the docs |
| `TODO.md`, `CHANGELOG.md`, `CLAUDE.md` | Open items, history, notes for AI-assisted sessions |

## License

BSD 3-Clause. See [LICENSE](LICENSE).
