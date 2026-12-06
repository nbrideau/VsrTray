# RtxVideo

A .NET library for reading and changing NVIDIA **RTX Video Super Resolution (VSR)** and **RTX HDR** from your own code. It is the core of [RtxVideoTray](https://github.com/nbrideau/RtxVideoTray).

> **Unofficial and undocumented.** This library calls exports in the NVIDIA app's `NvCpl.dll`, found by reverse engineering. NVIDIA does not document or support them. An NVIDIA app update can change the setting IDs, and then a write can change something else. This project is not affiliated with NVIDIA. Use it at your own risk; it is provided as is, with no warranty (BSD 3-Clause).

## Requirements

- Windows, x64 process (`NvCpl.dll` is 64-bit only), .NET 10
- An NVIDIA RTX GPU and the **NVIDIA app** installed. The library loads the app's `NvCpl\NvCpl.dll`, not `System32\nvcpl.dll`, which lacks these settings.

## Usage

```csharp
using RtxVideo;

string dll = NvCplApi.ResolvePath();          // the NVIDIA app's NvCpl.dll
using var api = new NvCplApi(dll, log: Console.WriteLine);

// Reading is safe.
VsrState vsr = api.GetVsr();
HdrState hdr = api.GetHdr();
Console.WriteLine($"VSR {(vsr.Enabled ? $"on, level {vsr.Value}" : "off")}; RTX HDR {(hdr.Enabled ? "on" : "off")}");

// Before writing, check that this NVIDIA build is one the IDs were checked on,
// and that the settings still read back in the known layouts.
NvidiaVersions versions = NvidiaVersions.Collect(dll);
IReadOnlyList<string> problems = api.SelfTest();
if (problems.Count == 0 && TestedBuilds.IsTestedNvCpl(versions.NvCplHash))
{
    SettingsSnapshot before = api.Snapshot();  // keep this to undo your changes later

    api.SetVsr(NvCplApi.VsrAuto);              // 0 off, 1-4 quality, 5 auto
    api.SetHdr(true);                          // keeps the slider values
    api.SetHdrLevels(hdr.Levels with { MiddleGray = 50 });

    api.Restore(before);
}
```

Every setter applies its change immediately, as clicking Apply in the NVIDIA app does.

## What to know

- **Not thread-safe.** Use one `NvCplApi` from one thread at a time, or serialize calls yourself.
- **Errors** throw `NvCplException`. After a failed call the API re-initializes on the next one, which covers a driver or service restart.
- **HDR writes keep the other fields.** `SetHdr` keeps the sliders and `SetHdrLevels` keeps on/off. Slider values are clamped to the NVIDIA app's own limits (`MiddleGrayMin`/`Max`, `PercentMin`/`Max`, and the display's `PeakMin`/`PeakMax`).
- **Status indicators** (`SetVsrIndicator`, `SetHdrIndicator`) change only their own bit of setting `0x330`.
- **Logging.** The optional `log` callback gets every write with its before and after values, and each Init/Execute/Close, *before* the native call runs. If you flush each line, the log shows the last call even when `NvCpl.dll` crashes the process. Reads are not logged.
- **Untested NVIDIA builds.** `TestedBuilds` lists the `NvCpl.dll` hashes and drivers the IDs were checked on. On anything else, ask the user before writing. `SelfTest` checks only layouts that were observed; an empty result means they look right, not that the IDs are certain.
- **Partly inferred field.** `HdrState.ErrorCode`: 0 (no error) and 2 (Windows HDR off) are observed; 1 (no HDR display) and 3 (Surround on) are read from the NVIDIA app's UI and not confirmed. The status fields are observed: `VsrState.Status` is 0 while VSR is not processing video, otherwise the quality level in use (under Auto, the level Auto picked); `HdrState.Status` is 1 while RTX HDR is processing video, else 0.

The setting IDs, layouts and how they were found are in [docs/NVCPL-API.md](https://github.com/nbrideau/RtxVideoTray/blob/main/docs/NVCPL-API.md) and [docs/REVERSE-ENGINEERING.md](https://github.com/nbrideau/RtxVideoTray/blob/main/docs/REVERSE-ENGINEERING.md).
