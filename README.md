# RtxVideoTray

> [!WARNING]
> **This project uses undocumented, unreleased NVIDIA features. NVIDIA does not publish, document or support the functions it calls. They were found by reverse engineering the NVIDIA app, and any NVIDIA app or driver update can change or remove them without notice, which may make this app stop working or behave unpredictably.**
>
> **RtxVideoTray is unofficial and is not affiliated with, endorsed by or supported by NVIDIA. It is provided "as is", without warranty of any kind. You use it entirely at your own risk; the author accepts no liability for any damage to your computer, GPU, display, drivers, settings or data. See [Disclaimer](#disclaimer).**

A small Windows system-tray app for NVIDIA **RTX Video Super Resolution (VSR)** and **RTX HDR**, the two settings under *System → Video → RTX Video Enhancements* in the NVIDIA app. It shows their state in the tray and lets you turn them on and off, pick the VSR quality, adjust the RTX HDR sliders and switch the on-video status indicators, without opening the NVIDIA app.

NVIDIA doesn't publish an API for these settings. RtxVideoTray calls the same internal `NvCpl.dll` functions the NVIDIA app uses. Those were found by reverse engineering; see [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md).

<p align="center">
  <img src="docs/images/settings.png" width="640" alt="The RtxVideoTray settings window: Super Resolution on Auto and active, RTX HDR on with its four sliders">
</p>

## Features

- **Tray icon showing both states.** The left half is **V** (Super Resolution) and the right half is **H** (RTX HDR). Each half is green when on and grey when off. Both halves turn red when the NVIDIA API can't be reached.

  <img src="docs/images/icons.png" width="560" alt="Tray icon states: both on, Super Resolution only, RTX HDR only, both off, and red when the NVIDIA API is unavailable">

- **Hover tooltip** with the current state, for example `Super Resolution: On (Auto)` / `RTX HDR: Off`.
- **Settings window (left-click the icon):** a flyout above the tray with two panels side by side, laid out like the NVIDIA app's Video page.
  - **Super Resolution**: on/off switch, quality level (Auto, 1 Very low, 2 Low, 3 Medium, 4 High), "Show status indicator of video" and status.
  - **RTX HDR**: on/off switch, peak brightness, middle grey, contrast and saturation sliders, "Show status indicator of video" and status. As in the NVIDIA app, the sliders are greyed out while RTX HDR is off or the driver reports a problem (for example Windows HDR is off), and peak brightness is hidden if the display reports 400 nits or less.
  - Changes apply as soon as you click a switch, button or checkbox, or let go of a slider. Click elsewhere or press Esc to close it.
- **Menu (right-click):**

  <img src="docs/images/menu.png" width="240" alt="The tray menu">

  - **Super Resolution**: toggles on/off. Turning it back on restores the last quality level (Auto by default), also after a restart.
  - **RTX HDR**: toggles on/off. Peak brightness, middle grey, contrast and saturation are kept.
  - **Settings…**, **Refresh**, **Start with Windows** (per-user `HKCU\...\Run` entry, no admin needed).
  - **Restore original settings…**: puts back Super Resolution, RTX HDR and the status indicators as they were before RtxVideoTray first changed anything. RtxVideoTray saves them just before its first change.
  - **Copy diagnostics**: copies the versions, the raw setting values and the end of the log, for a bug report.
  - **Check for updates**: asks GitHub for the latest release and opens its download page if it is newer.
  - **Check for updates automatically** (on by default): see the update check below.
  - **Exit**.
- **Log** of every change RtxVideoTray makes (each setting's value before and after), its startup checks and any errors, in `%LOCALAPPDATA%\RtxVideoTray\RtxVideoTray.log` (kept under about 2 MB).
- **Startup safety check.** Before it changes anything, RtxVideoTray checks the NVIDIA driver version, the NVIDIA app version and the `NvCpl.dll` build against the versions it was tested on. It also runs a read-only self-test of the settings it uses, and checks again if the driver is updated while it runs.
  - Tested NVIDIA app, but the driver or app changed since the last run: a notification says what changed, and changes stay allowed.
  - Untested NVIDIA app build: RtxVideoTray goes **read-only** and shows a warning. You can allow changes at your own risk; it asks again when the NVIDIA software changes.

    <img src="docs/images/settings-readonly.png" width="480" alt="The settings window in read-only mode, with every control greyed out and a notice that this NVIDIA version is untested">

  - Self-test fails: RtxVideoTray stays **read-only** and explains why. Use the NVIDIA app instead until RtxVideoTray is updated.
- **Update check.** Once a day, and right away when the startup safety check finds an untested or changed-looking NVIDIA version, RtxVideoTray asks GitHub whether a newer release exists. If one does, it shows a notification and an **Update available** menu item that opens the release page. It never downloads or installs anything. The only request is to `api.github.com` for this repository's latest release; GitHub sees your IP address and the RtxVideoTray version. Untick **Check for updates automatically** in the tray menu to turn it off.
- **Stays in sync** with changes made in the NVIDIA app: it re-reads the state every 3 seconds and whenever the menu or settings window opens.

## Requirements

- Windows 10/11 x64 with an NVIDIA RTX GPU that supports RTX Video
- **NVIDIA app** installed. RtxVideoTray uses the app's own `C:\Program Files\NVIDIA Corporation\NVIDIA app\NvCpl\NvCpl.dll`.
- NVIDIA's display service running (it is by default with the driver)
- Nothing else for the release `RtxVideoTray.exe`: it is self-contained. Building from source needs the .NET 10 SDK.

Developed against **NVIDIA app 11.0.9.585**.

## Install

Download `RtxVideoTray.exe` from [Releases](https://github.com/nbrideau/RtxVideoTray/releases) and run it. There is no installer; put the exe wherever you like and use **Start with Windows** in its menu to start it at login.

Each release lists the exe's SHA-256, and links to the GitHub Actions run that built it from the tagged source. Check the download in PowerShell with `Get-FileHash .\RtxVideoTray.exe -Algorithm SHA256`. The exe isn't code-signed, so Windows SmartScreen may warn the first time you run it.

Only one instance runs at a time.

## Build from source

Needs the .NET 10 SDK.

```powershell
dotnet build -c Release
.\src\RtxVideoTray\bin\Release\net10.0-windows\win-x64\RtxVideoTray.exe
```

The release exe (self-contained, single file, about 50 MB):

```powershell
dotnet publish src/RtxVideoTray -c Release -p:PublishProfile=win-x64    # writes bin\publish\RtxVideoTray.exe
```

## Use it from your own code

The NVIDIA calls are in a separate class library, `RtxVideo` ([src/RtxVideo](src/RtxVideo)), for anyone who wants VSR and RTX HDR control without the tray app: a script, a game launcher, a different UI. Its [README](src/RtxVideo/README.md) shows how to use it and what to check before writing. Reference the project, or build a NuGet package with `dotnet pack src/RtxVideo -c Release`.

## NVIDIA app updates

RtxVideoTray only allows changes on `NvCpl.dll` builds that have been checked (see the startup safety check above). When the NVIDIA app updates, RtxVideoTray shows the state but stays read-only until a new RtxVideoTray release lists the new build, or until you allow changes yourself at your own risk.

Checking a new build is done by hand, as time allows; there is no guaranteed turnaround. If an update has made RtxVideoTray read-only for you, open an issue with the "Broken after an NVIDIA update" template, unless one is already open for that version.

## Uninstall

1. Optional: right-click the tray icon and choose **Restore original settings…** to put your NVIDIA settings back as they were before RtxVideoTray changed them.
2. Untick **Start with Windows**, then choose **Exit**.
3. Delete `RtxVideoTray.exe`.
4. Delete the folder `%LOCALAPPDATA%\RtxVideoTray` (the log) and the registry key `HKEY_CURRENT_USER\Software\RtxVideoTray` (saved versions, your answer to the untested-version warning, the original settings, the update-check state).

RtxVideoTray installs nothing else. Settings it changed stay as they are, the same as if you had changed them in the NVIDIA app.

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
| Icon is red; menu and settings window say `NvCpl.dll not found` | NVIDIA app not installed. RtxVideoTray finds it through the NVIDIA app's registry entry, then the default folder under Program Files |
| Icon is red; `NvCplApiInit failed` | NVIDIA display service not running |
| Menu or settings window says `not supported` | The GPU or driver doesn't offer that feature (RTX HDR also needs Windows HDR on) |
| Peak brightness max is lower than before, in this app and the NVIDIA app | The driver takes the max from the peak luminance Windows reports for the display. Windows can change that on its own, so run the Windows HDR Calibration app again |
| Switches greyed out; menu shows "⚠ Changes disabled: untested NVIDIA version" | The NVIDIA app was updated to a build RtxVideoTray hasn't been tested on. Click that menu item to review the versions and allow changes at your own risk |
| Menu shows "⚠ Changes disabled: compatibility check failed" | The settings no longer read back the way RtxVideoTray expects, so it won't write to them. Use the NVIDIA app and check for an RtxVideoTray update |
| Settings stop working after an NVIDIA app update | Setting IDs or layouts changed. See [NVIDIA app updates](#nvidia-app-updates); developers can redo the capture in [docs/REVERSE-ENGINEERING.md](docs/REVERSE-ENGINEERING.md) |
| Super Resolution is on but never shows "active" | VSR only processes video between 360p and 1440p, in a supported browser with hardware acceleration on. Try a 720p or 1080p video full screen in Edge or Chrome |
| RtxVideoTray closed or showed "unexpected error" | Details are in `%LOCALAPPDATA%\RtxVideoTray\RtxVideoTray.log`. Please report it with **Copy diagnostics** |

## Repository layout

| Path | Contents |
| --- | --- |
| `src/RtxVideo/` | The reusable library |
| `src/RtxVideo/NvCplApi.cs` | P/Invoke wrapper over `NvCpl.dll`: read and change VSR and RTX HDR, the read-only self-test |
| `src/RtxVideo/NvidiaVersions.cs`, `TestedBuilds.cs` | Driver / NVIDIA app / `NvCpl.dll` versions, and the builds the IDs were checked on |
| `src/RtxVideoTray/` | The tray app |
| `src/RtxVideoTray/Program.cs`, `TrayApp.cs` | Entry point, tray icon and menu, polling, startup entry |
| `src/RtxVideoTray/SettingsForm.cs` | The settings flyout |
| `src/RtxVideoTray/Ui/` | Dark-theme controls used by the flyout: switch, slider, checkbox, colours |
| `src/RtxVideoTray/CompatibilityCheck.cs` | Startup check: compares versions with the tested list and the last run, runs the self-test |
| `src/RtxVideoTray/SettingsBackup.cs` | The settings saved before the first change, for "Restore original settings" |
| `src/RtxVideoTray/Log.cs`, `Diagnostics.cs` | The log file and the "Copy diagnostics" text |
| `src/RtxVideoTray/Properties/PublishProfiles/` | The single-file release build |
| `.github/` | Build and release workflows, issue templates |
| `docs/` | API reference, the reverse-engineering write-up, and the README images (`docs/images/`) |
| `research/` | Frida hooks, probes, helper scripts and the raw captures behind the docs |
| `TODO.md`, `CHANGELOG.md`, `CLAUDE.md` | Open items, history, notes for AI-assisted sessions |

## Disclaimer

**THIS SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NON-INFRINGEMENT.**

RtxVideoTray changes live display settings by calling undocumented, unsupported functions inside NVIDIA's software. NVIDIA has not documented, released or approved these functions for use by third parties, and their behaviour may change at any time.

By using this software you accept that you do so entirely at your own risk. In no event shall the author or contributors be liable for any claim, damages or other liability, including but not limited to damage to your computer, GPU, display or other hardware, corruption of drivers, settings or data, system instability, or loss of use, whether in contract, tort or otherwise, arising from or in connection with the software or its use.

NVIDIA, RTX and the NVIDIA app are trademarks of NVIDIA Corporation. This project is not affiliated with, endorsed by or supported by NVIDIA.

## License

BSD 3-Clause. See [LICENSE](LICENSE), which includes the same no-warranty and no-liability terms.
